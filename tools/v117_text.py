"""Text changes of V1.1.7 to the p1.1.6 configuration (docs/specs/v117/DEV_PLAN.md 3, S1 brief: five new names).

One row per entry: every value is the full new text, and the old name is kept so that apply() fails if the base moved.
No numbers change. The card C21 is also called 增加提交 and keeps that name; the two boss hints below meant the item.
"""

# id: old name, new name, first sentence (at most 28 characters), the remaining rules
NAMES = {
    "O01": ("道具增加", "扩充道具栏", "道具栏多 1 格（最多 5 格）。", ["开局 2 格", "道具打折有效，最低 1 金币"]),
    "O05": ("增加控制", "卡牌多摆一张", "每家店多摆 1 张卡牌（最多 6 张）。", ["开局每店 4 张", "本店立刻多 1 张，已卖出的位置不补货"]),
    "O06": ("增加道具", "道具多摆一件", "每家店多摆 1 件道具（最多 5 件）。", ["开局每店 2 件", "本店立刻多 1 件", "随身道具栏照旧"]),
    "O08": ("扩充栏位", "扩充卡牌栏", "卡牌栏位多 1 个（最多 7 个）。", ["开局 5 个，不占栏位的卡另算", "所有卡牌合计最多 10 张", "道具打折有效，最低 1 金币"]),
    "I06": ("增加提交", "加赛一手", "本关多提交 1 次。", ["结算时，剩余提交次数照常换金币"]),
}

# id: old hint, new hint (both name the item I06)
BOSS_HINTS = {
    "B27": ("用增加提交补次数", "用加赛一手补次数"),
    "B33": ("用增加提交补次数", "用加赛一手补次数"),
}


def apply(data):
    entries = {e["id"]: e for group in ("consumables", "services") for e in data[group]}
    for cid, (old, new, first, rules) in NAMES.items():
        entry = entries[cid]
        if entry["displayName"] != old:
            raise ValueError(f"{cid}: expected the old name {old}")
        if not first.endswith("。") or not 0 < len(first) <= 28:
            raise ValueError(f"{cid}: first sentence must end with 。 and be at most 28 characters")
        entry["displayName"], entry["shortText"], entry["details"] = new, first, "；".join(rules)
        entry["description"] = first + "".join(r + "。" for r in rules)
    names = [e["displayName"] for e in entries.values()]
    if len(set(names)) != len(names):
        raise ValueError("two shop entries share a name")
    bosses = {b["id"]: b for b in data["bossModifiers"]}
    for bid, (old, new) in BOSS_HINTS.items():
        if bosses[bid]["hint"] != old:
            raise ValueError(f"{bid}: expected the hint {old}")
        bosses[bid]["hint"] = new
