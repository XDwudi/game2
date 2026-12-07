"""The shipped p1.1.4 configuration (reproduced by tools/v114_config.py, SHA a8808ca5...) with its 24 stage targets replaced
by the final D3 curve (pressure x1.5), so the current rules can be run at the same difficulty as V115-B08's D3 groups."""
import hashlib
import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "tools"))
import v113_config
import v114_config
import v115_config

cfg, _ = v114_config.full_text(v114_config.baseline())
base = v113_config.render(cfg)
assert hashlib.sha256(base.encode()).hexdigest() == v115_config.BASE_SHA
out = ROOT / "artifacts/cache/v115/w6/p114_base.json"
out.write_text(base, encoding="utf-8", newline="\n")
d3 = v115_config.DIFFICULTY_TARGETS["D3"]
for i, stage in enumerate(cfg["stages"]):
    stage["normalTarget"] = str(d3[i])
    stage["riskTarget"] = str(d3[i] * 3 // 2) if stage["riskEnabled"] else None
out = ROOT / "artifacts/cache/v115/w6/p114_d3.json"
out.write_text(v113_config.render(cfg), encoding="utf-8", newline="\n")
print("wrote", out, "and p114_base.json")
