"""W5A-3 / W5A-4: the numbers of one or more `run` outputs that the W5A report quotes (never prints the big JSON).

usage: python runsum.py <run.json> [<run.json> ...]
"""
import json
import statistics
import sys


def pct(a, b):
    return 100.0 * a / b if b else float("nan")


def main():
    for path in sys.argv[1:]:
        with open(path, encoding="utf-8") as f:
            doc = json.load(f)
        logs = [l for l in doc["logs"] if not (l.get("fail") or "").startswith("ERROR")]
        won = [l for l in logs if l["won"]]
        n = len(logs)
        print(f"== {path}")
        print(f"config {doc.get('config')} sha256 {str(doc.get('configSha256'))[:16]} difficulty {doc.get('difficulty')} bot {doc.get('bot')} seeds {doc.get('firstSeed')}+{doc.get('seeds')}")
        print(f"runs {doc.get('runs')} errors {doc.get('errors')} wins {doc.get('wins')} ({pct(len(won), n):.1f}%)")
        sc = doc.get("plannerSelfCheck") or {}
        print(f"self-check predicted {sc.get('predicted')} mispredicted {sc.get('mispredicted')}; refused optional {doc.get('rejectedOptionalCommands')} shop {doc.get('rejectedShopCommands')}; quote mismatches {doc.get('quoteMismatches')}")
        s = doc.get("summary") or {}
        print(f"last stage power/target median (before the final modifier) {s.get('lastStagePowerOverTargetMedian')}; with it {s.get('lastStagePowerOverTargetWithModifierMedian')}")
        print(f"failed before stage 8: {pct(sum(1 for l in logs if not l['won'] and l['reached'] < 8), n):.1f}%")
        deaths = {}
        for l in logs:
            if not l["won"]:
                deaths[l["reached"]] = deaths.get(l["reached"], 0) + 1
        print("deaths by stage: " + " ".join(f"{k}:{v}" for k, v in sorted(deaths.items())))
        v = doc.get("v116")
        if not v:
            print("(no v116 block: written by the simulator before W5A)")
            continue
        print(f"runs with a merge {v['runsWithMergePct']:.1f}%; won runs with a merge {v['wonRunsWithMergePct']:.1f}%; merges per run {v['mergesPerRun']:.2f}, per won run {v['mergesPerWonRun']:.2f}; by {v['mergesBy']}; by block {v['mergesByStageBlock']}")
        merge_stages = sorted(m["stage"] for l in logs for m in l["merges"])
        if merge_stages:
            print(f"merge stage median {statistics.median(merge_stages)}; merged cards (top 12): " + " ".join(f"{k}x{c}" for k, c in list(v["mergedCards"].items())[:12]))
        print(f"L7 planned per run {v['diamondLootPlannedPerRun']:.2f}; decisions {v['diamondLootDecisions']}; gold {v['diamondLootGold']} (no card to upgrade {v['diamondLootGoldWithoutOptions']}); unique picks {v['diamondLootUniquePicks']} ({v['diamondLootUniquePickPct']:.1f}%); by cycle {v['diamondLootByCycle']}")
        print("L7 picks (top 20): " + " ".join(f"{k}x{c}" for k, c in list(v["diamondLootPicks"].items())[:20]))
        hist = {}
        for l in won:
            k = min(3, len(l["diamondsFinal"]))
            hist[k] = hist.get(k, 0) + 1
        print("diamonds held at the end of won runs: " + " ".join(f"{k}{'+' if k == 3 else ''}:{pct(c, len(won)):.0f}%" for k, c in sorted(hist.items()))
              + f"; origins in won runs {v['diamondOriginsInWonRuns']}; all runs {v['diamondOriginsAllRuns']}")
        print("diamond cards at the end of won runs (top 15): " + " ".join(f"{k}x{c}" for k, c in list(v["diamondsFinalInWonRuns"].items())[:15]) + f"; unique among them {v['diamondsFinalUniqueInWonRuns']}")
        print(f"win rate with a merge {v['winPctWithMerge']:.1f}% / without {v['winPctWithoutMerge']:.1f}%")
        secs = [l["seconds"] for l in logs]
        print(f"seconds per run mean {statistics.mean(secs):.0f} max {max(secs):.0f}")


if __name__ == "__main__":
    main()
