# W0F: whole-run checks of 留白 C151 (granted at the start, or natural). usage: python analyze_grant151.py <run.json> [...]
# Per run file: win rate (and on the first N seeds of a baseline, for pairing by hand), failures before stage 8, how long the
# bot keeps C151, how many slots it leaves empty while holding it, and how often the shelf offers / sells it.
import json, sys, statistics as st

MARKS = (1, 4, 8, 12, 16, 20, 24)


def empties(stage):
    used = sum(1 for c in stage["build"] if not c.get("slotFree"))
    return stage["slots"] - used


for path in sys.argv[1:]:
    d = json.load(open(path, encoding="utf-8")); logs = d["logs"]; n = len(logs)
    wins = sum(1 for l in logs if l["won"]); early = sum(1 for l in logs if not l["won"] and l["failStage"] and l["failStage"] < 8)
    print(f"\n== {path.split('/')[-1].split(chr(92))[-1]}: runs {n}, errors {d['errors']}, grant {d.get('grant')}, config {d.get('configPath')}")
    print(f"   wins {wins} = {wins / n:.1%}; failed before stage 8: {early} = {early / n:.1%}")
    held_at, alive_at, emp_at, ctrl_at = {m: 0 for m in MARKS}, {m: 0 for m in MARKS}, {m: [] for m in MARKS}, {m: [] for m in MARKS}
    last_held, ever, offered, bought, final_w, wins_held_any = [], 0, 0, 0, 0, 0
    for l in logs:
        last = 0; had = False
        for s in l["stages"]:
            has = any(c["id"] == "C151" for c in s["build"])
            if has: last = s["stage"]; had = True
            if s["stage"] in MARKS:
                alive_at[s["stage"]] += 1; ctrl_at[s["stage"]].append(len(s["build"]))
                if has: held_at[s["stage"]] += 1; emp_at[s["stage"]].append(empties(s))
            offered += sum(1 for o in (s.get("shelf") or []) if o.get("id") == "C151")
            bought += sum(1 for b in (s.get("bought") or []) if (b.get("id") if isinstance(b, dict) else b) == "C151")
        if had: ever += 1; last_held.append(last)
        if l["won"]:
            if any(c["id"] == "C151" for c in l["finalBuild"]): final_w += 1
            if had: wins_held_any += 1
    print(f"   runs that ever held C151: {ever}; shelf offers of C151 seen: {offered}; bought: {bought}")
    if last_held:
        print(f"   last stage entered while holding it: median {st.median(last_held)}, p25 {sorted(last_held)[len(last_held) // 4]}, p75 {sorted(last_held)[3 * len(last_held) // 4]}")
    print(f"   winners holding it at the end: {final_w} of {wins}; winners that ever held it: {wins_held_any}")
    print("   stage:   " + "  ".join(f"{m:>5}" for m in MARKS))
    print("   alive:   " + "  ".join(f"{alive_at[m]:>5}" for m in MARKS))
    print("   holding: " + "  ".join(f"{held_at[m]:>5}" for m in MARKS))
    print("   empties: " + "  ".join(f"{(st.median(emp_at[m]) if emp_at[m] else float('nan')):>5.1f}" for m in MARKS) + "   (median empty slots while holding)")
    print("   cards:   " + "  ".join(f"{(st.median(ctrl_at[m]) if ctrl_at[m] else float('nan')):>5.1f}" for m in MARKS) + "   (median cards held, all runs)")
