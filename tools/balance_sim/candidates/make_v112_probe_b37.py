"""W6 probe (simulation input only): 万籁俱寂 (B37) variants measured beside the nine final modifiers.

B37 measured 74-77% median loss in every round (t0, matrix, t2, t3), above the 40-70% (+5) final band of BY-03, and it
has no number left to turn down (amount is already 1). The modifier lab measures every final modifier for every run
that reaches cycle 8, so extra final entries are measured on the same builds:
    B91  DisableRandomPerHand amount 2 (no enchantment silence)
    B92  DisableRandomPerHand amount 3 (no enchantment silence)
    B93  EnchantSilence alone (the regular 沉默's effect, as a reference)
They are also drawn as the final boss in this probe's runs, so its win rate means nothing.
"""
import copy
import json
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
base = Path(sys.argv[1]) if len(sys.argv) > 1 else HERE / "v112_t4.json"
cfg = json.loads(base.read_text(encoding="utf-8-sig"))
b37 = next(m for m in cfg["bossModifiers"] if m["id"] == "B37")
for new_id, name, effects, amount in (("B91", "万籁俱寂·两件", ["DisableRandomPerHand"], 2),
                                      ("B92", "万籁俱寂·三件", ["DisableRandomPerHand"], 3),
                                      ("B93", "沉默·终局", ["EnchantSilence"], 0)):
    m = copy.deepcopy(b37)
    m.update(id=new_id, displayName=name, effects=effects, amount=amount)
    cfg["bossModifiers"].append(m)
out = HERE / "v112_probe_b37.json"
out.write_text(json.dumps(cfg, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
print("wrote", out, "from", base.name)
