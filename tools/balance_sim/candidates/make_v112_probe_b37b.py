"""W6 probe 2 (simulation input only): 万籁俱寂 (B37) candidates beside the nine final modifiers.

Probe 1 (make_v112_probe_b37.py) showed that the off-stage valuation of DisableRandomPerHand only modelled one card
whatever the amount; Runner.PowerOfStateUncached now averages over the sets of `amount` cards, so amounts 2 and 3 are
measured again here. Candidates that keep the enchantment silence and add a lighter second effect:
    B91  DisableRandomPerHand amount 2 (no silence)
    B92  DisableRandomPerHand amount 3 (no silence)
    B94  EnchantSilence + SealHighest (出头鸟's seal)
    B95  EnchantSilence + LevelsDown amount 1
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
                                      ("B94", "万籁俱寂·出头鸟", ["EnchantSilence", "SealHighest"], 0),
                                      ("B95", "万籁俱寂·降一级", ["EnchantSilence", "LevelsDown"], 1)):
    m = copy.deepcopy(b37)
    m.update(id=new_id, displayName=name, effects=effects, amount=amount)
    cfg["bossModifiers"].append(m)
out = HERE / "v112_probe_b37b.json"
out.write_text(json.dumps(cfg, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
print("wrote", out, "from", base.name)
