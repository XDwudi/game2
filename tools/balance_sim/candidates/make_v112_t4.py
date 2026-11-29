"""W6 round t4 candidate (simulation input only): t3 plus normal and pressure targets moved, written from P0Config.json.

Reason (docs/specs/v112/W6_CALIBRATION.md, round t3): lowering boss targets alone did not bring the boss share of
failures under 50% - easier early bosses only moved the deaths to later bosses - while the normal and pressure stages
16-23 were cleared 97-98% of the time at 4-8x power over target. RULES_DELTA section 6 allows W6 to move normal and
pressure targets with a recorded reason. Pressure stages keep their 1.5x challenge target.
"""
import json
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
SOURCE = ROOT / "DicePrototype" / "Assets" / "Game" / "Data" / "P0Config.json"
OUT = Path(__file__).resolve().parent / "v112_t4.json"
TARGETS = {9: 21000, 10: 44000, 11: 64000, 12: 80000, 13: 160000, 14: 220000, 15: 300000, 16: 520000, 17: 700000,
           19: 1700000, 20: 2400000, 21: 3800000, 22: 5600000, 23: 7600000}

cfg = json.loads(SOURCE.read_text(encoding="utf-8-sig"))
assert cfg["configVersion"] == "p1.1.2"
percents = sorted({m["amount"] for m in cfg["bossModifiers"] if "TargetPercent" in m["effects"]})
for stage in cfg["stages"]:
    index = int(stage["stageId"].split("_")[1])
    if index not in TARGETS:
        continue
    value = TARGETS[index]
    if stage["stageKind"] == "boss":
        assert all(value * p % 200 == 0 for p in percents), (index, value)
    if stage["stageKind"] == "pressure":
        old_normal, old_risk = int(stage["normalTarget"]), int(stage["riskTarget"])
        assert old_risk * 2 == old_normal * 3, (index, old_normal, old_risk)
        assert value % 2 == 0
        stage["riskTarget"] = str(value * 3 // 2)
    stage["normalTarget"] = str(value)
OUT.write_text(json.dumps(cfg, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
print("wrote", OUT)
