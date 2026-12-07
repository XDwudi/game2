"""Win % per 300-seed segment of pooled BalanceSim runs: python segments.py run1.json [run2.json ...]"""
import json
import sys

logs = [l for p in sys.argv[1:] for l in json.load(open(p, encoding="utf-8"))["logs"]]
first = min(l["seed"] for l in logs)
out = []
for start in range(first, first + len(logs), 300):
    seg = [l for l in logs if start <= l["seed"] < start + 300]
    out.append(f"{start}-{start + 299}: {100.0 * sum(l['won'] for l in seg) / len(seg):.1f}")
print(" / ".join(out))
