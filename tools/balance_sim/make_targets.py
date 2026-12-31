"""Build a stage-target candidate for ONE difficulty tier (rules p1.1.5 to p1.2.0, docs/specs/v115/RULES_DELTA.md 8).

p1.1.5 keeps the 24 normal targets of each tier in `difficulties[i].normalTargets` (D1..D5); the stages carry no
targets any more and a pressure stage's challenge target is normal x 3/2 by rule. This script copies a p1.1.5
configuration, replaces the targets of the tier named by --difficulty (all 24, or stages --from..24) and leaves every
other value - the other four tiers included - unchanged. The output is a simulation input for
`BalanceSim run --config <file> --difficulty <tier>`; it is not loaded by the game.

    python tools/balance_sim/make_targets.py --difficulty D3 --name v115_d3_t1 --targets 150,300,480,...    (24 numbers)
    python tools/balance_sim/make_targets.py --difficulty D3 --name v115_d3_t1 --from 7 --targets 14000,... (stages 7..24)
    python tools/balance_sim/make_targets.py --difficulty D3 --name v115_d3_t2 --source tools/balance_sim/candidates/v115_d2_t1.json --from 7 --targets ...
    ... --keep-anchors 150,300,480   (fails when the first stages of the tier differ from these values)

The checks are those of ConfigValidation.ValidateDifficulties (and of the simulator's relaxed validation), applied to
the whole result: per tier 24 positive even decimal targets, each stage 1.10-2.80 times the one before, at every stage
a target that never falls as the tier rises (D1 <= D2 <= ... <= D5), and every boss target still even under every
TargetPercent boss modifier. --source starts from another p1.1.5 file (e.g. an earlier candidate), so several tiers can
be changed one after the other; the default is the shipped P0Config.json.
"""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"
# p1.1.6 to p1.2.0 keep the p1.1.5 target layout (docs/specs/v116/RULES_DELTA.md 1; p1.1.7 and p1.2.0 change no target), so
# all four are accepted as a source; the simulator itself only loads the version its rules core is built for (p1.2.0 now).
EXPECTED_VERSION = "p1.2.0"
ACCEPTED_VERSIONS = ("p1.1.5", "p1.1.6", "p1.1.7", "p1.2.0")
TIERS = ("D1", "D2", "D3", "D4", "D5")
RISK_NUM, RISK_DEN = 3, 2
STEP_MIN, STEP_MAX = 110, 280   # percent of the previous stage


def check(cfg):
    """Raise SystemExit with the first rule a p1.1.5 configuration's targets break (ValidateDifficulties)."""
    stages = cfg["stages"]
    tiers = cfg.get("difficulties") or []
    if [d.get("id") for d in tiers] != list(TIERS):
        raise SystemExit(f"difficulties must be {', '.join(TIERS)} in order, found {[d.get('id') for d in tiers]}")
    percents = [m["amount"] for m in cfg.get("bossModifiers", []) if "TargetPercent" in m["effects"]]
    for t, tier in enumerate(tiers):
        values = tier.get("normalTargets") or []
        if len(values) != len(stages):
            raise SystemExit(f"{tier['id']}: {len(values)} targets for {len(stages)} stages")
        for i, text in enumerate(values):
            if not isinstance(text, str) or not text.isdigit() or str(int(text)) != text:
                raise SystemExit(f"{tier['id']} stage {i + 1}: target {text!r} is not a plain decimal string")
            value = int(text)
            if value <= 0 or value % 2:
                raise SystemExit(f"{tier['id']} stage {i + 1}: {value} must be positive and even")
            if stages[i].get("riskEnabled") and value * RISK_NUM % RISK_DEN:
                raise SystemExit(f"{tier['id']} stage {i + 1}: pressure target {value} x {RISK_NUM}/{RISK_DEN} is not whole")
            if stages[i].get("stageKind") == "boss" and any(value * p % 200 for p in percents):
                raise SystemExit(f"{tier['id']} stage {i + 1}: boss target {value} is not even under the TargetPercent modifiers {percents}")
            if i > 0:
                before = int(values[i - 1])
                if not (value * 100 >= before * STEP_MIN and value * 100 <= before * STEP_MAX):
                    raise SystemExit(f"{tier['id']} stage {i + 1}: {value} is x{value / before:.3f} of stage {i} ({before}); allowed x1.10-x2.80")
            if t > 0 and value < int(tiers[t - 1]["normalTargets"][i]):
                raise SystemExit(f"stage {i + 1}: {tier['id']} target {value} is below {tiers[t - 1]['id']} ({tiers[t - 1]['normalTargets'][i]}); a target never falls as the tier rises")


def build(tier_id, targets, first_stage, anchors=(), source=SOURCE):
    cfg = json.loads(Path(source).read_text(encoding="utf-8-sig"))
    if cfg.get("configVersion") not in ACCEPTED_VERSIONS:
        raise SystemExit(f"{source} is {cfg.get('configVersion')}, this script writes {' / '.join(ACCEPTED_VERSIONS)} candidates")
    if any("normalTarget" in s or "riskTarget" in s for s in cfg["stages"]):
        raise SystemExit(f"{source}: stages still carry targets; p1.1.5 keeps them in difficulties only")
    if tier_id not in TIERS:
        raise SystemExit(f"--difficulty must be one of {', '.join(TIERS)}")
    check(cfg)   # the source itself must already be valid
    n = len(cfg["stages"])
    if first_stage < 1 or len(targets) != n - first_stage + 1:
        raise SystemExit(f"need {n - first_stage + 1} targets for stages {first_stage}..{n}, got {len(targets)}")
    tier = next(d for d in cfg["difficulties"] if d["id"] == tier_id)
    for offset, value in enumerate(targets):
        tier["normalTargets"][first_stage - 1 + offset] = str(int(value))
    check(cfg)
    for number, want in enumerate(anchors, 1):
        if int(tier["normalTargets"][number - 1]) != want:
            raise SystemExit(f"{tier_id} stage {number}: target {tier['normalTargets'][number - 1]} differs from the anchor {want}")
    return cfg


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--difficulty", required=True, choices=TIERS, help="the tier whose targets change (the others are copied unchanged)")
    ap.add_argument("--name", required=True, help="file name without extension, written to tools/balance_sim/candidates/")
    ap.add_argument("--targets", required=True, help="comma separated targets, one per stage from --from to the last stage")
    ap.add_argument("--from", dest="first", type=int, default=1, help="first stage the list applies to (default 1 = all stages)")
    ap.add_argument("--keep-anchors", default="", help="comma separated targets the first stages of the tier must still have")
    ap.add_argument("--source", default=str(SOURCE), help="p1.1.5 configuration to start from (default: the shipped P0Config.json)")
    args = ap.parse_args()
    targets = [int(x) for x in args.targets.replace("_", "").split(",")]
    anchors = [int(x) for x in args.keep_anchors.replace("_", "").split(",")] if args.keep_anchors else []
    cfg = build(args.difficulty, targets, args.first, anchors, args.source)
    out = ROOT / "tools" / "balance_sim" / "candidates" / (args.name + ".json")
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(json.dumps(cfg, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    tier = next(d for d in cfg["difficulties"] if d["id"] == args.difficulty)
    values = [int(t) for t in tier["normalTargets"]]
    steps = [values[i] / values[i - 1] for i in range(1, len(values))]
    print(out)
    print(f"{args.difficulty} targets 1..{len(values)}: " + ",".join(str(t) for t in values))
    print("pressure targets (x1.5): " + " ".join(f"{i + 1}:{values[i] * RISK_NUM // RISK_DEN}" for i, s in enumerate(cfg["stages"]) if s["riskEnabled"]))
    print(f"step factors 2..{len(values)}: " + " ".join(f"{x:.2f}" for x in steps))
    print("stage kinds: " + " ".join(s.get("stageKind", "?")[0].upper() for s in cfg["stages"]))
    print("run it with: BalanceSim run --config " + str(out.relative_to(ROOT)).replace("\\", "/") + " --difficulty " + args.difficulty)


if __name__ == "__main__":
    main()
