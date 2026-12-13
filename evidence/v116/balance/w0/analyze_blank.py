# W0F (CP0 follow-up): 留白 C151 candidates on the 167 winning builds (diamond --blank output).
# usage: python analyze_blank.py <F_blank.jsonl>
# Per state: noBlank[k] = power with the k least-missed cards taken out; cands[i].with1[k] / with2[k] = the same build plus a
# one-star / diamond C151 (null when it does not fit the slots). Ratios are against noBlank[0] (the full build without C151).
import json, sys, statistics as st
from collections import Counter

rows = [json.loads(l) for l in open(sys.argv[1], encoding="utf-8") if l.strip()]
ok = [r for r in rows if "error" not in r]
print(f"states {len(rows)}, usable {len(ok)}, errors {len(rows) - len(ok)}")
print("slots:", sorted(Counter(r["slots"] for r in ok).items()), " cards:", sorted(Counter(r["cards"] for r in ok).items()),
      " slot-using cards:", sorted(Counter(r["used"] for r in ok).items()), " already holding C151:", sum(r["hadBlank"] for r in ok))


def q(a, p):
    a = sorted(a)
    return a[min(len(a) - 1, int(len(a) * p))]


# how much the build loses when its k weakest cards leave (context for what an empty slot has to pay back)
print("\nbuild without its k least-missed cards (power / full build): k: p10 median p90")
for k in range(1, 8):
    v = [r["noBlank"][k] / r["noBlank"][0] for r in ok if len(r["noBlank"]) > k and r["noBlank"][0] > 0]
    print(f"  k={k}: {q(v, .1):.3f} {st.median(v):.3f} {q(v, .9):.3f}  (n={len(v)})")
# marginal factor of the k-th least-missed card = noBlank[k-1] / noBlank[k]
print("marginal factor of the k-th least-missed card: k: p10 median p90")
for k in range(1, 8):
    v = [r["noBlank"][k - 1] / r["noBlank"][k] for r in ok if len(r["noBlank"]) > k and r["noBlank"][k] > 0]
    print(f"  k={k}: {q(v, .1):.3f} {st.median(v):.3f} {q(v, .9):.3f}")

ncand = len(ok[0]["cands"])
for star, key in ((1, "with1"), (2, "with2")):
    print(f"\n=== C151 {'one-star' if star == 1 else 'diamond'}: best build with C151 / full build without it ===")
    print("cand(add:mult)   median  p10    p90    max    share>=1.0  share>=0.9  best k (cards taken out): histogram")
    for ci in range(ncand):
        best, bestk = [], []
        for r in ok:
            c = r["cands"][ci]; base = r["noBlank"][0]
            vals = [(v / base, k) for k, v in enumerate(c[key]) if v is not None]
            if not vals or base <= 0: continue
            b = max(vals); best.append(b[0]); bestk.append(b[1])
        c0 = ok[0]["cands"][ci]
        hist = " ".join(f"{k}:{n}" for k, n in sorted(Counter(bestk).items()))
        print(f"  {c0['add']:>3}:{c0['mult']:<3}        {st.median(best):.3f}  {q(best, .1):.3f}  {q(best, .9):.3f}  {max(best):.2f}   "
              f"{sum(b >= 1.0 for b in best) / len(best):6.1%}      {sum(b >= 0.9 for b in best) / len(best):6.1%}     {hist}")
    # fixed k: C151 in place of the k weakest cards
    print("  with C151 in place of the k least-missed cards (median ratio to the full build):")
    print("  cand        " + "  ".join(f"k={k}" for k in range(1, 8)))
    for ci in range(ncand):
        c0 = ok[0]["cands"][ci]; out = []
        for k in range(1, 8):
            v = [r["cands"][ci][key][k] / r["noBlank"][0] for r in ok if len(r["cands"][ci][key]) > k and r["cands"][ci][key][k] is not None and r["noBlank"][0] > 0]
            out.append(f"{st.median(v):.2f}" if v else " -  ")
        print(f"  {c0['add']:>3}:{c0['mult']:<3}     " + "  ".join(out))
