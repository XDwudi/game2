import json
c = json.load(open(r"DicePrototype\Assets\Game\Data\P0Config.json", encoding="utf-8"))
cur = [int(x) for x in next(d for d in c["difficulties"] if d["id"] == "D3")["normalTargets"]]
new = [150,300,480,1300,3000,5200,14000,26000,43000,75000,100000,160000,340000,510000,710000,1600000,2700000,3800000,8600000,15000000,22000000,57000000,98000000,130000000]
print("stage current new ratio")
for i, (a, b) in enumerate(zip(cur, new), 1):
    print(i, a, b, "%.2f" % (b / a))
