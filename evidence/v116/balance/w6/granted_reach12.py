import json, statistics, sys
base_dir = "artifacts/cache/v116/w6/out/"

def load(name):
    r = json.load(open(base_dir + name + ".json", encoding="utf-8"))
    return r

base = load("r2_D3")
blogs = {l["seed"]: l for l in base["logs"] if 5000 <= l["seed"] <= 5199}
def gold12(logs):
    g = [l["stages"][11]["goldStart"] for l in logs if len(l["stages"]) > 11]
    return statistics.median(g) if g else float("nan"), len(g)
print("base r2_D3 seeds 5000-5199: wins", sum(l["won"] for l in blogs.values()), "of", len(blogs), "gold12", gold12(blogs.values()))
for card in sys.argv[1:]:
    r = load("g_" + card)
    logs = {l["seed"]: l for l in r["logs"]}
    assert set(logs) == set(blogs), (card, len(logs))
    wins = sum(l["won"] for l in logs.values())
    better = sum(1 for s in logs if logs[s]["won"] and not blogs[s]["won"])
    worse = sum(1 for s in logs if not logs[s]["won"] and blogs[s]["won"])
    held = sum(1 for l in logs.values() if l["won"] and any(c["id"] == card for c in l["finalBuild"]))
    held_d = sum(1 for l in logs.values() if l["won"] and any(c["id"] == card and c.get("diamond") for c in l["finalBuild"]))
    print(f"{card}: grant={r['grant']} runs={len(logs)} errors={r['errors']} wins={wins} ({100*wins/len(logs):.1f}%) +{better}/-{worse} held-at-end(won) {held} (diamond {held_d}) of {wins}; gold12 {gold12(logs.values())}; selfcheck {r['plannerSelfCheck']} rej {r['rejectedOptionalCommands']}/{r['rejectedShopCommands']} quote {r['quoteMismatches']}")
