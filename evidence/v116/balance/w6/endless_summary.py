"""W6 endless calibration: B10 and B11 from the per-run records of `endless --states` / `run --endless` outputs.

Computed here from logs[].endless, not copied from the simulator's summary (that is printed beside it as a cross-check).
B10 (DEV_PLAN section 10): groups cleared, median 3 +- 1; 90th percentile <= 8; max <= 15; endless group 1 pass >= 60%.
     Median: the usual one (mean of the two middle values when n is even); p90: nearest rank (ceil(0.9 n)-th value).
B11: per-card enchantment counts at the stop; the enchantments' power share (1 - bare/full) at the won state and at the
     stop, and its gain (reported, no threshold of its own; "handle it if multi-enchant pushes B10's p90 out").
Usage: endless_summary.py <out dir> <tag> [<tag> ...] [--json <file>]
"""
import collections, json, math, statistics, sys
from pathlib import Path


def pct(k, n):
    return round(100 * k / n, 1) if n else None


def summarise(path):
    r = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    logs = [l for l in r["logs"] if l.get("endless")]
    ent = [l for l in logs if l["endless"].get("entered")]
    errors = [l["seed"] for l in logs if l["endless"].get("error") or l["endless"].get("badNumbers") or l["endless"].get("targetMismatch")]
    capped = [l["seed"] for l in ent if l["endless"].get("endlessCapped")]
    g = sorted(l["endless"]["endlessGroupsCleared"] for l in ent)
    n = len(g)
    p90 = g[math.ceil(0.9 * n) - 1] if n else None
    by_group = []
    for c in range(1, (max(g) if g else 0) + 2):
        reached = sum(1 for x in g if x >= c - 1); passed = sum(1 for x in g if x >= c)
        if reached:
            by_group.append({"group": c, "reached": reached, "passed": passed, "passPct": pct(passed, reached)})
    win_r = [l["endless"]["b11"]["wonRatio"] for l in ent]
    stop_r = [l["endless"]["b11"]["stopRatio"] for l in ent]
    gain = [w - s for w, s in zip(win_r, stop_r)]  # (1 - stop) - (1 - win)
    ench = collections.Counter(e for l in ent for e in l["endless"]["enchantsAtStop"])
    ench_win = collections.Counter(e for l in ent for e in l["endless"]["enchantsAtWin"])
    out = {
        "file": Path(path).name, "difficulty": r["difficulty"], "config": Path(r["configPath"]).name, "configSha256": r["configSha256"][:12],
        "endlessCfg": None, "runs": len(logs), "entered": len(ent), "errors": errors, "capped": capped,
        "groupsCleared": {"median": statistics.median(g) if g else None, "p90": p90, "max": max(g) if g else None,
                          "histogram": dict(sorted(collections.Counter(g).items()))},
        "group1PassPct": pct(sum(1 for x in g if x >= 1), n), "byGroup": by_group,
        "B10": None,
        "b11": {"enchantShareAtWinMedian": round(1 - statistics.median(win_r), 3) if win_r else None,
                "enchantShareAtStopMedian": round(1 - statistics.median(stop_r), 3) if stop_r else None,
                "shareGainMedian": round(statistics.median(gain), 3) if gain else None,
                "enchantsPerCardAtStop": dict(sorted(ench.items())), "enchantsPerCardAtWin": dict(sorted(ench_win.items()))},
        "simulatorSummary": {k: r.get("endless", {}).get(k) for k in ("groupsCleared", "group1PassPct", "errors", "capped")},
    }
    gc = out["groupsCleared"]
    out["B10"] = {"median3pm1": gc["median"] is not None and abs(gc["median"] - 3) <= 1, "p90le8": p90 is not None and p90 <= 8,
                  "maxle15": gc["max"] is not None and gc["max"] <= 15, "group1ge60": (out["group1PassPct"] or 0) >= 60,
                  "noErrorsNoCap": not errors and not capped}
    return out


def main():
    args = sys.argv[1:]
    jpath = None
    if "--json" in args:
        i = args.index("--json"); jpath = args[i + 1]; args = args[:i] + args[i + 2:]
    d, tags = Path(args[0]), args[1:]
    res = []
    for t in tags:
        s = summarise(d / (t + ".json")); s["tag"] = t; res.append(s)
        gc, b = s["groupsCleared"], s["b11"]
        flags = " ".join(f"{k}={'ok' if v else 'FAIL'}" for k, v in s["B10"].items())
        print(f"{t:22s} {s['difficulty']} entered {s['entered']}: groups median {gc['median']} p90 {gc['p90']} max {gc['max']} g1 {s['group1PassPct']}%  {flags}")
        print(f"{'':22s} hist {gc['histogram']}")
        print(f"{'':22s} pass by group {[(x['group'], x['passPct']) for x in s['byGroup']]}")
        print(f"{'':22s} B11 share win {b['enchantShareAtWinMedian']} stop {b['enchantShareAtStopMedian']} gain {b['shareGainMedian']}; enchants/card at stop {b['enchantsPerCardAtStop']}")
        print(f"{'':22s} simulator: {s['simulatorSummary']['groupsCleared']}, g1 {s['simulatorSummary']['group1PassPct']}")
    if jpath:
        Path(jpath).write_text(json.dumps(res, ensure_ascii=False, indent=1), encoding="utf-8")


main()
