"""Predicted win rate and per-stage clear % (last N stages) for explicit target lists (W6 candidate search).

python predict_tail.py RUN.json TIER N "t1,...,t24" ["t1,...,t24" ...]
"""
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
run, tier, n = sys.argv[1], sys.argv[2], int(sys.argv[3])
for targets in sys.argv[4:]:
    out = subprocess.run([sys.executable, str(ROOT / "tools/balance_sim/calibrate.py"), "predict", "--fit", run, "--base", run,
                          "--difficulty", tier, "--from", "1", "--targets", targets],
                         capture_output=True, text=True, encoding="utf-8", errors="replace", cwd=ROOT)
    lines = out.stdout.splitlines()
    rows = [l for l in lines if l.strip()[:2].strip().isdigit() and ("normal" in l or "pressure" in l or "boss" in l)]
    print(next((l for l in lines if l.startswith("predicted win rate")), out.stderr[-300:]), "|", targets)
    for r in rows[-n:]:
        print("   ", r)
