"""p1.1.2 balance candidates for the W6 calibration (docs/specs/v112/RULES_DELTA.md sections 2 and 6).

Input is the game configuration written by tools/v112_config.py; the outputs are simulation inputs only.

    python tools/balance_sim/v112_candidates.py matrix --out tools/balance_sim/candidates/v112_matrix.json
        every regular modifier gets the window 1-7, so the modifier lab measures each of them in every cycle (BY-01/02)
    python tools/balance_sim/v112_candidates.py targets --set 6=4000,9=20000,24=11500000 --out PATH [--matrix]
        boss-stage normal targets replaced (stage number = value); --matrix also opens every window
"""
import argparse
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"


def load():
    cfg = json.loads(SOURCE.read_text(encoding="utf-8-sig"))
    if cfg["configVersion"] != "p1.1.2":
        raise SystemExit("the game config is not p1.1.2")
    return cfg


def open_windows(cfg):
    for m in cfg["bossModifiers"]:
        if m["minCycle"] < 8:
            m["minCycle"], m["maxCycle"], m["tier"] = 1, 7, 1


def set_targets(cfg, spec):
    percents = sorted({m["amount"] for m in cfg["bossModifiers"] if "TargetPercent" in m["effects"]})
    wanted = {int(k): int(v) for k, v in (p.split("=") for p in spec.split(",") if p)}
    for stage in cfg["stages"]:
        index = int(stage["stageId"].split("_")[1])
        if index not in wanted:
            continue
        if stage["stageKind"] != "boss":
            raise SystemExit(f"stage {index} is not a boss stage")
        value = wanted[index]
        for p in percents:
            if value * p % 200:
                raise SystemExit(f"stage {index} target {value} x {p}% is not an even integer")
        stage["normalTarget"] = str(value)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["matrix", "targets"])
    parser.add_argument("--set", default="")
    parser.add_argument("--matrix", action="store_true")
    parser.add_argument("--out", required=True)
    args = parser.parse_args()
    cfg = load()
    if args.mode == "matrix" or args.matrix:
        open_windows(cfg)
    if args.mode == "targets":
        set_targets(cfg, args.set)
    Path(args.out).write_text(json.dumps(cfg, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print("wrote", args.out)


if __name__ == "__main__":
    main()
