"""Predict a tier's win rate for its current curve scaled by a factor from a given stage on (W6 candidate search).

python scale_predict.py RUN.json TIER FROM FACTOR [FACTOR ...]
Targets are rounded to two significant figures, even, and boss stages to a multiple of 20; the shape check of
tools/v115_config.check_difficulties is not applied here (make_targets.py applies it when the candidate is written).
"""
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
run, tier, first = sys.argv[1], sys.argv[2], int(sys.argv[3])
cfg = json.load(open(ROOT / "DicePrototype/Assets/Game/Data/P0Config.json", encoding="utf-8"))
base = [int(x) for x in next(d for d in cfg["difficulties"] if d["id"] == tier)["normalTargets"]]
kinds = [s["stageKind"] for s in cfg["stages"]]


def nice(x, boss):
    digits = len(str(int(x))) - 2
    unit = 10 ** max(0, digits)
    v = int(round(x / unit)) * unit
    step = 20 if boss else 2
    return max(step, int(round(v / step)) * step)


for f in [float(a) for a in sys.argv[4:]]:
    t = [b if i + 1 < first else nice(b * f, kinds[i] == "boss") for i, b in enumerate(base)]
    out = subprocess.run([sys.executable, str(ROOT / "tools/balance_sim/calibrate.py"), "predict", "--fit", run, "--base", run,
                          "--difficulty", tier, "--from", "1", "--targets", ",".join(map(str, t))],
                         capture_output=True, text=True, encoding="utf-8", errors="replace", cwd=ROOT)
    line = next((l for l in out.stdout.splitlines() if l.startswith("predicted win rate")), out.stderr.strip()[-200:])
    print(f"x{f:.3f} from stage {first}: {line} | {','.join(map(str, t))}")
