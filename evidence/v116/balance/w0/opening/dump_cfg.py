import json, sys
from pathlib import Path
sys.stdout.reconfigure(encoding="utf-8")
cfg = json.loads(Path(r"E:\agent_workspace\gpt\game2\DicePrototype\Assets\Game\Data\P0Config.json").read_text(encoding="utf-8-sig"))
print(sorted(cfg.keys()))
for h in cfg["handDefinitions"]:
    print({k: h[k] for k in h if k in ("id", "baseMult100", "incrementPerLevel100", "structuralPriority", "minSubmittedDice")})
print(cfg["colorDefinitions"])
print(cfg["redRewards"])
for k in cfg:
    v = cfg[k]
    if isinstance(v, (int, float, str, bool)):
        print(k, v)
for c in cfg["controllers"]:
    if c["id"] in ("C29", "C83", "C103"):
        print(c["id"], c.get("displayName"), c["parameters"])
for d in cfg["difficulties"]:
    print(d["id"], d["normalTargets"][:4])
print([ (s.get("kind"), s.get("stageKind"), {k: s[k] for k in s if k not in ("rewards",)}) for s in cfg["stages"][:4]])
print(cfg.get("diceDefinition"))
print(cfg.get("faceOpposites"))
