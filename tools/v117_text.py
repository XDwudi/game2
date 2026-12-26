"""Text changes of V1.1.7 to the p1.1.6 configuration and card-copy catalog.

S1 (docs/specs/v117/DEV_PLAN.md 3): five new names. S2 (docs/specs/v117/briefs/S2_FIXES.md F2-F4): text that did not match
the rules, the titles of the red groups, and 张 for cards / 件 for items. No numbers change.

Every row keeps the old text, so apply() fails if the base moved. A card's text has one source here: the first sentence of
the catalog is the configuration's shortText, and the configuration's details are the catalog's rows joined by ；.
The texts listed in RULES_DELTA.md section 5 belong to the rules package and are not touched here.
The card C21 is also called 增加提交 and keeps that name; the two boss hints below meant the item.
"""

FIRST_LIMIT, ROW_LIMIT, FACE_LIMIT, MAX_TIPS = 28, 28, 16, 3

# id: old name, new name, first sentence (at most 28 characters), the remaining rules
NAMES = {
    "O01": ("道具增加", "扩充道具栏", "道具栏多 1 格（最多 5 格）。", ["开局 2 格", "道具打折有效，最低 1 金币"]),
    "O05": ("增加控制", "卡牌多摆一张", "每家店多摆 1 张卡牌（最多 6 张）。", ["开局每店 4 张", "本店立刻多 1 张，已卖出的位置不补货"]),
    "O06": ("增加道具", "道具多摆一件", "每家店多摆 1 件道具（最多 5 件）。", ["开局每店 2 件", "本店立刻多 1 件", "随身道具栏照旧"]),
    "O08": ("扩充栏位", "扩充卡牌栏", "卡牌栏位多 1 个（上限看骰组）。", ["开局几个、最多几个都看骰组，不占栏位的卡另算", "所有卡牌合计最多 10 张", "道具打折有效，最低 1 金币"]),
    "I06": ("增加提交", "加赛一手", "本关多提交 1 次。", ["结算时，剩余提交次数照常换金币"]),
}

# id: old hint, new hint (both name the item I06)
BOSS_HINTS = {
    "B27": ("用增加提交补次数", "用加赛一手补次数"),
    "B33": ("用增加提交补次数", "用加赛一手补次数"),
}

# F3. The number of red fours: old title, new title. The factors stay.
RED_TITLES = {3: ("榜眼", "探花"), 4: ("探花", "榜眼")}

# F2, F4. (group, id): field: old text, new text.
ENTRIES = {
    # An enchantment that frees the slot keeps working (ControllerRules silence); worded like B06.
    ("bossModifiers", "B37"): {
        "shortText": ("附魔全部失效，点数最大的一颗提交骰子被封印。", "卡牌的附魔失效（不占栏位除外），点数最大的提交骰被封印。"),
        "description": ("附魔全部失效，点数最大的一颗提交骰子被封印。", "卡牌的附魔本关失效（不占栏位除外），点数最大的一颗提交骰子被封印。"),
        "details": ("不占栏位附魔仍然有效；同点只封最左边一颗，被封印仍算牌型", "同点只封最左边一颗，被封印仍算牌型"),
    },
    # Only the grown part is read at half (ControllerRules.GrowthValue).
    ("bossModifiers", "B35"): {
        "shortText": ("成长值减半，牌型、颜色按低3级计算。", "成长卡长出的部分减半，牌型、颜色按低3级计算。"),
        "details": ("成长卡从起步值往上长的部分减半；成长继续积累，实际等级也保留", "起步值不减；成长继续积累，实际等级也保留"),
    },
    # A wallet below the toll refuses the roll (GameSession.Roll).
    ("bossModifiers", "B12"): {
        "shortText": ("每手第2次掷骰起，每次付2金币。", "每手第2次掷骰起，每次付2金币，不够就不能重掷。"),
        "details": ("第 1 掷免费，同手重掷每次 2 金币；道具、附魔、再来三次给的额外投掷也要付费；遥控骰子也算一次投掷",
                    "第 1 掷免费；道具、附魔、再来三次给的额外投掷也要付费；遥控骰子也算一次投掷"),
    },
    ("bossModifiers", "B25"): {
        "shortText": ("每手随机1件卡牌本手失效。", "每手随机1张卡牌本手失效。"),
        "description": ("每一手开始时，随机1件卡牌本手失效。", "每一手开始时，随机1张卡牌本手失效。"),
    },
    # The eight-sided set starts with 3 slots and stops at 4 (CALIBRATION.md): one purchase there, two in the other sets.
    ("services", "O08"): {"priceRule": ("8+6×此前购买次数，最多2次", "8+6×此前购买次数，到骰组的上限为止")},
    ("services", "O11"): {"shortText": ("随机1件无附魔的卡牌获得随机附魔。", "随机1张无附魔的卡牌获得随机附魔。")},
    ("lootKinds", "L6"): {
        "shortText": ("3个道具，全部免费（受道具栏限制）。", "3件道具，全部免费（受道具栏限制）。"),
        "description": ("3个道具，全部免费（受道具栏限制）。", "3件道具，全部免费（受道具栏限制）。"),
    },
    ("controllers", "C47"): {
        "shortText": ("每持有1件卡牌：加成+0.6，得分×1.05。", "每持有1张卡牌：加成+0.6，得分×1.05。"),
        "description": ("每持有1件卡牌：加成+0.6，得分×1.05。自己、不占栏位的卡、本手失效的卡都算；7 张约 ×1.41，10 张约 ×1.63；百变模仿只算 1 张。",
                        "每持有1张卡牌：加成+0.6，得分×1.05。自己、不占栏位的卡、本手失效的卡都算；7 张约 ×1.41，10 张约 ×1.63；百变模仿只算 1 张。"),
    },
    ("controllers", "C51"): {
        "description": ("加成从+1起。每家商店第一次真实卖出一件卡牌后，仍持有的真实人员流动各+0.8，同一家商店之后的卖出不再成长；自毁不是卖出。",
                        "加成从+1起。每家商店第一次真实卖出一张卡牌后，仍持有的真实人员流动各+0.8，同一家商店之后的卖出不再成长；自毁不是卖出。"),
    },
    ("controllers", "C99"): {
        "shortText": ("每关结算时，持有的每件卡牌卖价+1。", "每关结算时，持有的每张卡牌卖价+1。"),
        "description": ("每关结算时，持有的每件卡牌卖价+1。", "每关结算时，持有的每张卡牌卖价+1。"),
    },
    ("controllers", "C110"): {
        "shortText": ("每关开始时，道具栏有空位则获得1个随机道具。", "每关开始时，道具栏有空位则获得1件随机道具。"),
        "description": ("每关开始时，道具栏有空位则获得1个随机道具。", "每关开始时，道具栏有空位则获得1件随机道具。"),
        "faceText": ("每关开始送1个随机道具", "每关开始送1件随机道具"),
    },
    ("controllers", "C114"): {"shortText": ("每通过一个首领关，随机1件无附魔的卡牌获得附魔。", "每通过一个首领关，随机1张无附魔的卡牌获得附魔。")},
    ("controllers", "C135"): {
        "shortText": ("道具栏每有1个道具，基础分+25；每用1次道具再+5。", "道具栏每有1件道具，基础分+25；每用1次道具再+5。"),
        "description": ("道具栏每有1个道具，基础分+25；每用1次道具再+5。钥匙串不管剩几次都只算 1 个道具。钥匙串每用 1 次都算。",
                        "道具栏每有1件道具，基础分+25；每用1次道具再+5。钥匙串不管剩几次都只算 1 件道具。钥匙串每用 1 次都算。"),
        "faceText": ("每有1个道具；用道具 +5", "每有1件道具；用道具 +5"),
    },
}

# F2. Rows of the card details, one star and diamond alike: id: [(old row, new row)]; "" deletes the row.
ROWS = {
    "C11": [("两对、葫芦、三对都算", "两对、三条带一对、三对子都算")],
    "C84": [("两对、葫芦也算；三条、四条不算", "两对、三条带一对也算；三条、四条不算")],
    "C85": [("葫芦、双三条也算；四条不算", "三条带一对、双三条也算；四条不算")],
    # The rewritten pips are the effective pips of the whole hand, the score of each die included (ScoreCalculator).
    "C12": [("牌型与卡牌条件都看改后的点数", "计分、牌型、卡牌条件都看改后的点数")],
    "C133": [("白干也照发这笔钱", "")],
    "C135": [("钥匙串不管剩几次都只算 1 个道具", "钥匙串不管剩几次都只算 1 件道具")],
}
DIAMOND_ROWS = {
    "C110": [("按空位逐个送，放满为止", "按空位逐件送，放满为止")],
    "C111": [("4 个道具各不相同，放得下几个领几个", "4 件道具各不相同，放得下几件领几件")],
}

# F2. A card bought (or taken as loot) in a later chapter starts higher (GameSession.CatchupFor): the cards of
# ControllerRules GrowthAdditives, GrowthMultipliers and GrowthBases. Three of them name the start in a row of their own.
LATER_START = "越靠后的章买到，起步越高"
LATER_START_CARDS = ("C51", "C54", "C55", "C56", "C57", "C58", "C59", "C60", "C61", "C62", "C100", "C125", "C129", "C132", "C134")
START_ROW = "得分倍率从 ×"

# F2, F4. The diamond's own fields: id: field: old text, new text. The first nine follow the one-star sentence, which is now
# the one printed on the card (shortText).
DIAMOND = {
    "C05": {"effect": ("每手1次：投掷次数用完且只剩1～2颗没锁，投掷次数+12", "投掷次数用完时，若只剩1~2颗没锁定，投掷次数+12。")},
    "C07": {"effect": ("本关首次提交2颗以上且前两颗点数不同，其余都复制第1颗", "本关首次提交2颗以上且前两颗点数不同，其余都复制第1颗。")},
    "C73": {"effect": ("提交里有红骰，留池红骰才算进最大红组，每颗加成+1", "提交里有红骰时，留池的红骰也算进最大红组，每颗加成+1。")},
    "C97": {"effect": ("一手打到本关目标的一半，+12金币，每关限2次", "一次提交得分达到本关目标一半时，+12金币。")},
    "C110": {"effect": ("每关开始时，道具栏有空位就送4个随机道具", "每关开始时，道具栏有空位则获得4件随机道具。"),
             "faceText": ("每关开始送4个随机道具", "每关开始送4件随机道具")},
    "C111": {"effect": ("每家店免费道具4个全拿，需要空的道具栏位", "每家商店附赠4件道具，可以全拿（免费，需要道具栏空位）。"),
             "faceText": ("每家店免费道具4个全拿", "每家店免费道具4件全拿")},
    "C116": {"effect": ("过首领关，永久骰未满8颗就送4颗随机骰", "每通过一个首领关，若永久骰未满8颗，获得4颗随机新骰。")},
    "C138": {"effect": ("提交时至少有2金币，才花2金币让得分×3.25", "提交时有2金币以上：得分×3.25，之后扣2金币。")},
    "C146": {"effect": ("提交里有红组，红组颗数才按多2颗算", "提交骰里有红组时，红组数量按多2颗计算。")},
    "C47": {"effect": ("每持有1件卡牌：加成+0.9，得分×1.07。", "每持有1张卡牌：加成+0.9，得分×1.07。")},
    "C99": {"effect": ("每关结算时，持有的每件卡牌卖价+4。", "每关结算时，持有的每张卡牌卖价+4。")},
    "C114": {"effect": ("每通过一个首领关，随机4件无附魔的卡牌获得附魔。", "每通过一个首领关，随机4张无附魔的卡牌获得附魔。")},
    "C135": {"effect": ("道具栏每有1个道具，基础分+100；每用1次道具再+20。", "道具栏每有1件道具，基础分+100；每用1次道具再+20。"),
             "faceText": ("每有1个道具；用道具 +20", "每有1件道具；用道具 +20")},
}


def replace_field(owner, entry, field, old, new):
    if entry[field] != old:
        raise ValueError(f"{owner}.{field}: expected {old}")
    entry[field] = new


def replace_rows(owner, copy, rows):
    for old, new in rows:
        found = [part for part in ("tips", "more") if old in copy[part]]
        if len(found) != 1:
            raise ValueError(f"{owner}: expected the row {old}")
        part = copy[found[0]]
        part[part.index(old):part.index(old) + 1] = [new] if new else []


def add_later_start(owner, copy):
    for part in ("tips", "more"):
        for i, row in enumerate(copy[part]):
            if row.startswith(START_ROW):
                copy[part][i] = row + "，" + LATER_START.replace("，", "")
                return
    copy["tips" if len(copy["tips"]) < MAX_TIPS else "more"].append(LATER_START)


def check_length(owner, text, limit):
    if not 0 < len(text) <= limit:
        raise ValueError(f"{owner}: {len(text)} characters, at most {limit}: {text}")


def apply_names(data):
    entries = {e["id"]: e for group in ("consumables", "services") for e in data[group]}
    for cid, (old, new, first, rules) in NAMES.items():
        entry = entries[cid]
        if entry["displayName"] != old:
            raise ValueError(f"{cid}: expected the old name {old}")
        if not first.endswith("。") or not 0 < len(first) <= FIRST_LIMIT:
            raise ValueError(f"{cid}: first sentence must end with 。 and be at most 28 characters")
        entry["displayName"], entry["shortText"], entry["details"] = new, first, "；".join(rules)
        entry["description"] = first + "".join(r + "。" for r in rules)
    names = [e["displayName"] for e in entries.values()]
    if len(set(names)) != len(names):
        raise ValueError("two shop entries share a name")
    bosses = {b["id"]: b for b in data["bossModifiers"]}
    for bid, (old, new) in BOSS_HINTS.items():
        replace_field(bid, bosses[bid], "hint", old, new)


def apply_fixes(data):
    for reward in data["redRewards"]:
        if reward["count"] in RED_TITLES:
            replace_field(f"redRewards[{reward['count']}]", reward, "title", *RED_TITLES[reward["count"]])
    for (group, cid), fields in ENTRIES.items():
        entry = next(e for e in data[group] if e["id"] == cid)
        for field, (old, new) in fields.items():
            replace_field(cid, entry, field, old, new)
            if field in ("shortText", "faceText"):
                check_length(f"{cid}.{field}", new, FIRST_LIMIT if field == "shortText" else FACE_LIMIT)


def apply_cards(data, catalog):
    """The card-copy catalog, and with it the details of the configuration's cards."""
    definitions = {c["id"]: c for c in data["controllers"]}
    for copy in catalog["cards"]:
        cid, card, diamond = copy["id"], definitions[copy["id"]], copy["diamond"]
        before = "；".join(copy["tips"] + copy["more"])
        joined = before == card["details"]
        copy["effect"], copy["faceText"] = card["shortText"], card["faceText"]
        for old, new in ROWS.get(cid, []):
            sentence = old + "。"
            if sentence in card["description"]:
                card["description"] = card["description"].replace(sentence, new + "。" if new else "")
        for owner, text in ((cid, copy), (cid + " diamond", diamond)):
            replace_rows(owner, text, ROWS.get(cid, []))
            if cid in LATER_START_CARDS:
                add_later_start(owner, text)
        replace_rows(cid + " diamond", diamond, DIAMOND_ROWS.get(cid, []))
        for field, (old, new) in DIAMOND.get(cid, {}).items():
            replace_field(cid + " diamond", diamond, field, old, new)
        if cid in LATER_START_CARDS:
            card["description"] += LATER_START + "。"
        for owner, text in ((cid, copy), (cid + " diamond", diamond)):
            for row in text["tips"] + text["more"]:
                check_length(owner, row, ROW_LIMIT)
            check_length(owner + ".faceText", text["faceText"], FACE_LIMIT)
        rows = "；".join(copy["tips"] + copy["more"])
        if rows != before:
            if not joined:
                raise ValueError(f"{cid}: the details no longer match the catalog's rows")
            card["details"] = rows


def apply(data, catalog):
    apply_names(data)
    apply_fixes(data)
    apply_cards(data, catalog)