"""V115-B05, B06, B07, B10 from a D3 BalanceSim run (UPDATE_PLAN section 11).

python w6_d3stats.py RUN.json
B05: main line of the winning runs = the hand or colour with the highest final level, grouped as the plan's trial did
     (artifacts/cache/v115/sim115r4/src/ab_look.py): straight / scatter / full_house / colour / pairs / same-pip. two_trips
     falls in same-pip there; its count is printed so a reviewer can move it to 葫芦类.
B06: share of hand-level upgrades that went to a colour (shelf and loot "up:<id>", 指定升级 "study:<id>").
B07: cards held at the end by more than 40% of the winning runs.
B10: cards with purchase rate <= 5% (bought / shown in a shop) and held at the end by <= 1% of winning runs, on the 300
     runs of seeds 5000-5299 (the plan's sample).
"""
import collections
import json
import sys

GROUP = {"straight": "straight", "scatter": "scatter", "full_house": "full_house", "all_red": "colour", "all_blue": "colour",
         "pair": "pairs", "two_pair": "pairs", "three_pair": "pairs", "four_pair": "pairs"}
d = json.load(open(sys.argv[1], encoding="utf-8"))
logs = d["logs"]
names = {c["id"]: c["name"] for c in d["cards"]}
wins = [l for l in logs if l["won"]]

lines, top_hands = collections.Counter(), collections.Counter()
for l in wins:
    lv = l.get("finalLevels") or {}
    if not lv:
        lines["none"] += 1
        continue
    top = max(lv.items(), key=lambda kv: kv[1])[0]
    top_hands[top] += 1
    lines[GROUP.get(top, "same-pip")] += 1
n = len(wins)
print(f"B05 main line of {n} winning runs (of {len(logs)}):")
for k, v in lines.most_common():
    print(f"   {k:10s} {v:4d}  {100.0 * v / n:5.1f}%")
other = n - lines["same-pip"]
print(f"   same-pip {100.0 * lines['same-pip'] / n:.1f}% (limit 65); all others {100.0 * other / n:.1f}% (floor 35);"
      f" two_trips on top in {top_hands['two_trips']} wins")
big = [k for k in ("full_house", "pairs", "scatter", "colour") if 100.0 * lines[k] / n >= 5]
print(f"   of 葫芦类/对子类/散点/颜色 at >= 5%: {big} (need at least two)")

ups = collections.Counter()
for l in logs:
    for s in l["stages"]:
        for x in s["bought"] + [str(t) for t in s["lootTaken"]]:
            for prefix in ("up:", "study:"):
                if x.startswith(prefix):
                    ups[x[len(prefix):].split("(")[0]] += 1
total = sum(ups.values())
colour = ups["all_red"] + ups["all_blue"]
print(f"B06 hand-level upgrades {total}: colour {colour} = {100.0 * colour / max(total, 1):.1f}% (limit 20);"
      f" top: {', '.join(f'{k} {v}' for k, v in ups.most_common(8))}")

held = collections.Counter()
for l in wins:
    for cid in {c["id"] for c in l["finalBuild"]}:
        held[cid] += 1
print("B07 cards held at the end by more than 40% of the winning runs:")
for cid, k in held.most_common():
    if 100.0 * k / n > 40:
        print(f"   {cid} {names.get(cid, cid)} {100.0 * k / n:.1f}%")

sample = [l for l in logs if 5000 <= l["seed"] <= 5299]
swins = [l for l in sample if l["won"]]
shown, bought, sheld = collections.Counter(), collections.Counter(), collections.Counter()
for l in sample:
    for s in l["stages"]:
        for cid in set(s["offered"]):
            shown[cid] += 1
        for x in s["bought"]:
            cid = x.split(":")[0].split("(")[0]
            if cid.startswith("C"):
                bought[cid] += 1
for l in swins:
    for cid in {c["id"] for c in l["finalBuild"]}:
        sheld[cid] += 1
unused = []
for c in d["cards"]:
    cid = c["id"]
    rate = 100.0 * bought[cid] / shown[cid] if shown[cid] else 0.0
    hold = 100.0 * sheld[cid] / max(len(swins), 1)
    if rate <= 5 and hold <= 1:
        unused.append((cid, c["name"], rate, shown[cid], hold))
print(f"B10 unused cards on seeds 5000-5299 ({len(sample)} runs, {len(swins)} wins): {len(unused)} (limit 20)")
for cid, name, rate, sh, hold in sorted(unused, key=lambda x: x[2]):
    print(f"   {cid} {name}: bought {rate:.1f}% of {sh} showings, held by {hold:.1f}% of wins")
