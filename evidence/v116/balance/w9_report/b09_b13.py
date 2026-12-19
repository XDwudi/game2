"""Recount W6's D3 confirmation logs. No simulator is run, and no input file is modified."""
from collections import Counter
import argparse
from hashlib import sha256
import json
from pathlib import Path


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
CACHE = ROOT / "artifacts/cache/v116/w6"
SUMMARY = ROOT / "evidence/v116/balance/w6/b01_summary.json"
CONFIG = ROOT / "DicePrototype/Assets/Game/Data/P0Config.json"
PREVIOUS = ROOT / "evidence/v115/balance/w6_d3stats.py"
R2 = CACHE / "v116_r2.json"


def require(condition, message):
    if not condition:
        raise ValueError(message)


def digest(path):
    return sha256(path.read_bytes()).hexdigest()


def mainline_config():
    old, current = (json.loads(p.read_bytes()) for p in (R2, CONFIG))
    for data in (old, current):
        data["startingSets"] = {s["id"]: s for s in data["startingSets"]}
        for unused_set in ("red", "crowd"):
            del data["startingSets"][unused_set]
        for field in ("growth100", "growthStep100"):
            del data["endless"][field]
    require(old == current, "Main-line inputs changed since the W6 calibration")
    return old


def origins(run):
    """Trace each surviving diamond back to its receipt, including which third-copy source triggered a merge."""
    made = {}
    for event in run["merges"]:
        key = event["instanceId"]
        require(key and key not in made and event["by"] in ("shelf", "loot"), "Bad merge receipt")
        made[key] = (event["id"], "merge_" + event["by"])
    for event in run["diamondLoot"]:
        if event["pick"] == "GOLD":
            continue
        key = event["instanceId"]
        require(key and key not in made and event["pick"] in event["offered"], "Bad upgrade receipt")
        made[key] = (event["pick"], "upgrade")
    final = {d["instanceId"]: d["id"] for d in run["finalBuild"] if d["diamond"]}
    require(len(final) == len(run["diamondsFinal"]), "Diamond inventory differs from terminal snapshot")
    kept = Counter()
    for card in run["diamondsFinal"]:
        key = card["instanceId"]
        cid, source = made[key]
        require(card["id"] == final.pop(key) == cid and card["origin"] == source.split("_")[0],
                f"Origin mismatch in run {run['seed']}")
        kept[source] += 1
    return Counter(source for _, source in made.values()), kept


def analyse_chunk(data, names):
    counts = {"all": Counter(), "wins": Counter()}
    exposure, offers, buys, held = Counter(), Counter(), Counter(), Counter()
    for run in data["logs"]:
        require(run["difficulty"] == "D3" and not run.get("persona"), "Unexpected difficulty or strategy")
        made, kept = origins(run)
        require(Counter(card["id"] for card in run["finalBuild"]) == run["finalCopies"], "Final copies differ")
        if run["won"]:
            held.update(set(run["finalCopies"]))
        for stage in run["stages"]:
            exposure.update(set(stage["offered"]))  # V115-B10 counts a card at most once per shop.
            offers.update(stage["offered"])
            for item in stage["bought"]:
                cid = item.split(":")[0].split("(")[0]
                if cid.startswith("C"):
                    buys[cid] += 1
        for group in (["all", "wins"] if run["won"] else ["all"]):
            c = counts[group]
            c.update(runs=1, runsWithMerge=int(bool(run["merges"])),
                     cashOuts=sum(e["pick"] == "GOLD" for e in run["diamondLoot"]))
            for event, rows in (("made", made), ("kept", kept)):
                c.update({event + "_" + k: v for k, v in rows.items()})

    require(set(offers) == set(names) and set(buys) <= set(names) and set(held) <= set(names), "Unknown or unseen card")
    # Compare the recount with the simulator's own tabulations, without using its rounded percentages for thresholds.
    summary = data["v116"]
    for group, field in (("all", "diamondOriginsAllRuns"), ("wins", "diamondOriginsInWonRuns")):
        c = counts[group]
        require(summary[field] == {"merge": c["kept_merge_shelf"] + c["kept_merge_loot"], "upgrade": c["kept_upgrade"]},
                "Simulator and terminal inventory disagree")
    c = counts["all"]
    require(summary["mergesBy"] == +Counter(shelf=c["made_merge_shelf"], loot=c["made_merge_loot"])
            and summary["diamondLootDecisions"] == c["made_upgrade"] + c["cashOuts"]
            and summary["diamondLootGold"] == c["cashOuts"], "Acquisition counts differ")
    return counts, (exposure, offers, buys, held)


def composition(c):
    def report(kind):
        shelf, loot, upgrades = [c[kind + "_" + k] for k in ("merge_shelf", "merge_loot", "upgrade")]
        total = shelf + loot + upgrades
        return dict(total=total, mergeShelf=shelf, mergeLoot=loot, upgrades=upgrades,
                    mergePct=round(100 * (shelf + loot) / total, 3), upgradePct=round(100 * upgrades / total, 3))
    return dict(runs=c["runs"], runsWithMerge=c["runsWithMerge"],
                mergeRunPct=round(100 * c["runsWithMerge"] / c["runs"], 3),
                cashOuts=c["cashOuts"], acquired=report("made"), terminal=report("kept"))


def cold_cards(names, inputs, wins):
    shops, offers, bought, held = inputs
    # Compare exact integer ratios; "held" counts wins, independent of number of copies or stars.
    def matches(counts):
        return [dict(id=cid, name=names[cid], bought=bought[cid], shops=shops[cid], shelfOffers=offers[cid],
                     wonHolding=held[cid], boughtPct=round(100 * bought[cid] / counts[cid], 3),
                     wonHoldingPct=round(100 * held[cid] / wins, 3))
                for cid in names if 20 * bought[cid] <= counts[cid] and 100 * held[cid] <= wins]
    cards = matches(shops)
    return dict(wins=wins, count=len(cards), atMost20=len(cards) <= 20, cards=cards,
                countingEveryShelfOfferInstead=[r["id"] for r in matches(offers)])


def analyse():
    cfg = mainline_config()
    names = {row["id"]: row["displayName"] for row in cfg["controllers"]}
    require(len(names) == 153, "Incomplete card table")
    summary = json.loads(SUMMARY.read_bytes())["D3"]
    targets = next(d["normalTargets"] for d in cfg["difficulties"] if d["id"] == "D3")
    hashes = {p.relative_to(ROOT).as_posix(): digest(p) for p in (SUMMARY, PREVIOUS, R2, CONFIG, Path(__file__).resolve())}
    chunks = []
    require(len(summary["files"]) == 5, "Missing batch")
    for first, record in zip(range(5000, 6500, 300), summary["files"]):
        name = "r2_D3" if first == 5000 else f"c_D3_{first}"
        path = CACHE / "out" / (name + ".json")
        raw = path.read_bytes()
        hashes[path.relative_to(ROOT).as_posix()] = sha256(raw).hexdigest()
        data = json.loads(raw)
        require(record == [name, R2.name, data["configSha256"][:12], first, 300, data["wins"], 0, 0, 0, 0]
                and data["configSha256"] == hashes[R2.relative_to(ROOT).as_posix()]
                and data["summary"]["targets"] == targets and data["difficulty"] == "D3"
                and data["bot"] == "planner" and not data["grant"] and not data["v116"]["noDiamondPick"]
                and data["errors"] == data["plannerSelfCheck"]["mispredicted"] == data["rejectedOptionalCommands"]
                == data["rejectedShopCommands"] == data["quoteMismatches"] == 0
                and data["runs"] == data["seeds"] == 300 and data["firstSeed"] == first
                and sorted(r["seed"] for r in data["logs"]) == list(range(first, first + 300))
                and sum(r["won"] for r in data["logs"]) == data["wins"], "Wrong W6 confirmation batch: " + name)
        chunks.append(analyse_chunk(data, names))
        del data, raw
    totals = {k: sum((c[k] for c, _ in chunks), Counter()) for k in ("all", "wins")}
    all_cards = [sum(part, Counter()) for part in zip(*(cards for _, cards in chunks))]
    for key, count, pct in (("wins", "wins", "wonWithMergePct"), ("all", "runs", "mergedRunsPct")):
        c = totals[key]
        require(c["runs"] == summary[count] and 100 * c["runsWithMerge"] / c["runs"] == summary[pct],
                "Run totals differ from B01")
    return dict(inputSha256=hashes, B09={k: composition(c) for k, c in totals.items()},
                B13={"D3_5000_5299": cold_cards(names, chunks[0][1], chunks[0][0]["wins"]["runs"]),
                     "D3_5000_6499": cold_cards(names, all_cards, totals["wins"]["runs"])})


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="Write the report. Default: verify the existing report.")
    target = HERE / "b09_b13.json"
    write = parser.parse_args().write
    result = analyse()
    if write:
        target.write_text(json.dumps(result, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    else:
        require(result == json.loads(target.read_bytes()), "Report or source changed")
    print("Wrote" if write else "Verified", target, result["B09"], {k: v["count"] for k, v in result["B13"].items()})
