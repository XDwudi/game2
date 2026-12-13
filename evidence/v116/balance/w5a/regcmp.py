"""W5A-2 (docs/specs/v116/briefs/W5A_SIMULATOR.md): two `run` outputs must agree run by run.

usage: python regcmp.py <before.json> <after.json>

Compared per seed: won, reached, failStage, fail; per stage: score, target, cleared, the purchases (`bought`), the loot
taken, the gifts, the cards held as the stage was entered (`controllers`), gold at the start and after the shop, and the
bot's power estimate. Both files must name the same configuration bytes and difficulty. Exit 0 = every run the same.
"""
import json
import sys


def load(path):
    with open(path, encoding="utf-8") as f:
        doc = json.load(f)
    return doc, {l["seed"]: l for l in doc["logs"]}


RUN_KEYS = ("won", "reached", "failStage", "fail", "highestHand", "finalCopies", "finalLevels", "predicted", "mispredicted")
STAGE_KEYS = ("stage", "kind", "score", "target", "cleared", "bought", "lootKind", "lootTaken", "gifts", "controllers", "goldStart", "goldAfterShop", "power", "safe", "modifier", "risk", "items", "offered")


def main():
    da, a = load(sys.argv[1])
    db, b = load(sys.argv[2])
    bad = 0
    for key in ("configSha256", "difficulty", "firstSeed", "seeds"):
        if da.get(key) != db.get(key):
            print(f"HEADER DIFF {key}: {da.get(key)} / {db.get(key)}")
            bad += 1
    print(f"config {da.get('config')} sha256 {str(da.get('configSha256'))[:16]}  difficulty {da.get('difficulty')}  bots: {da.get('bot')} / {db.get('bot')}")
    if sorted(a) != sorted(b):
        print("seed sets differ", sorted(a), sorted(b))
        bad += 1
    stages = merges = picks = diamonds = 0
    for seed in sorted(set(a) & set(b)):
        x, y = a[seed], b[seed]
        diffs = [k for k in RUN_KEYS if x.get(k) != y.get(k)]
        if len(x["stages"]) != len(y["stages"]):
            diffs.append("stage count")
        for sx, sy in zip(x["stages"], y["stages"]):
            for k in STAGE_KEYS:
                if sx.get(k) != sy.get(k):
                    diffs.append(f"stage {sx.get('stage')} {k}")
        stages += len(x["stages"])
        for run in (x, y):   # the p1.1.6 fields only exist in the newer simulator's output
            merges += len(run.get("merges") or [])
            picks += sum(1 for d in (run.get("diamondLoot") or []) if d.get("pick") != "GOLD")
            diamonds += len(run.get("diamondsFinal") or [])
        print(f"seed {seed}: won={x['won']} reached={x['reached']} stages={len(x['stages'])} -> {'SAME' if not diffs else 'DIFF ' + ', '.join(diffs[:8])}")
        bad += 1 if diffs else 0
    print(f"compare: {len(set(a) & set(b))} runs, {stages} stages, {bad} differing; wins {sum(1 for l in a.values() if l['won'])} / {sum(1 for l in b.values() if l['won'])}; "
          f"merges {merges}, diamond-upgrade picks {picks}, diamonds at the end {diamonds} (all three must be 0 for a no-diamond control)")
    sys.exit(1 if bad or merges or picks or diamonds else 0)


if __name__ == "__main__":
    main()
