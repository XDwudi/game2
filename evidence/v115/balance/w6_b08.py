"""V115-B08: the 17 granted-start groups (UPDATE_PLAN 3.3, 3.4), 40 runs each at D3 on the final curve.

python w6_b08.py <folder with ctrl.json ... ch_dice.json>
Per group: wins of 40; the plan's "现行规则" wins for the same grant where the plan has one (its trial ran the current rules
at the current targets, seeds 1000-1039, so it is not the same difficulty); the D3 control (two plain cards) of this run;
how many runs still hold each granted card at the end; the 4-stage blocks whose median "hand score / target" exceeds 8.
"""
import json
import os
import sys

GROUPS = [  # name, grant, label, the plan's 现行 wins (None = no current-rules group)
    ("ctrl", "C50,C46", "两张普通通用卡（对照）", 28), ("st_core", "C159,C29", "步步高升 + 简单顺子", None),
    ("st_c29x2", "C29,C29", "简单顺子 ×2", None), ("straight", "C83,C29", "简单顺子 + 顺水推舟", None),
    ("st_two", "C159,C142", "步步高升 + 一条龙", None), ("ch_forge2", "C60,C122", "千锤百炼 + 见五成群", 29),
    ("ch_tide", "C161,C55", "水涨船高 + 积少成多", None), ("ch_item", "C110,C135", "百宝袋 + 囤积居奇", 18),
    ("tm_bow", "C68,C158", "谢幕 + 回旋镖", 19), ("pl_aud", "C147,C158", "观众席 + 回旋镖", 19),
    ("pl_solo", "C149,C147", "单刀赴会 + 观众席", 27), ("ch_blue", "C38,C92", "蓝色扩散 + 纯色主义", 9),
    ("ch_red1", "C26,C92", "红色主义 + 纯色主义", 8), ("ch_sell", "C112,C100", "滥竽充数 + 祭坛", 29),
    ("ch_level", "C43,C61", "牌型提升 + 学无止境", 26), ("ch_roll", "C05,C76", "再来三次 + 越挫越勇", 26),
    ("ch_dice", "C116,C63", "招兵买马 + 收藏家", 27),
]
folder = sys.argv[1]
base = sys.argv[2] if len(sys.argv) > 2 else None   # p1.1.4 rules at the same D3 targets (run_grants_p114.ps1)
ctrl = None


def base_wins(name):
    path = os.path.join(base, name + ".json") if base else ""
    return json.load(open(path, encoding="utf-8"))["wins"] if base and os.path.exists(path) else None


print("| 组 | 送的卡 | 胜局 / 40 | p1.1.4 规则、同为三档目标 | 不少于现行（同难度） | 方案“现行”（旧目标） | 相对三档对照 | 终局仍持有 | 段中位数 > 8 |")
print("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
for name, grant, label, current in GROUPS:
    path = os.path.join(folder, name + ".json")
    if not os.path.exists(path):
        print(f"| {name} | {label} | (missing) | | | | | |")
        continue
    d = json.load(open(path, encoding="utf-8"))
    logs = d["logs"]
    wins = sum(1 for l in logs if l["won"])
    if name == "ctrl":
        ctrl = wins
    cards = grant.split(",")
    held = " / ".join(f"{c} {sum(1 for l in logs if any(x['id'] == c for x in l['finalBuild']))}" for c in dict.fromkeys(cards))
    blocks = [b.get("handMeanOverTargetMedian") for b in d["v111"]["blocks"]]
    high = ", ".join(f"{4 * i + 1}-{4 * i + 4}: {v:.1f}" for i, v in enumerate(blocks) if v is not None and v > 8) or "—"
    same = base_wins(name)
    ge = "—" if same is None else ("是" if wins >= same else "否")
    rel = "—" if ctrl is None or name == "ctrl" else f"{wins - ctrl:+d}"
    print(f"| {name} | {label} | {wins} | {'—' if same is None else same} | {ge} | {'—' if current is None else current} | {rel} | {held} | {high} |")
print(f"\nconfig {d.get('configSha256', '')[:12]} difficulty {d.get('difficulty')} seeds {d.get('firstSeed')}+{d.get('seeds')}")
