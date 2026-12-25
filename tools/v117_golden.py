"""Independent p1.1.7 reference scorer, probability and die-face functions, and golden vectors
(docs/specs/v117/RULES_DELTA.md; hand-over package docs/specs/v117/briefs/G1_GOLDEN.md).

Written from the rules text and the configuration data only. It never reads or runs the game's C# code, its tests or the
balance simulator, nor the reports written against them. It starts from tools/v116_golden.py (the previous reference,
written the same way). New here, from the p1.1.7 text:

* dice kinds (section 2): the kind of a die is the kind of its face ids (F01-F06 = d6, E01-E08 = d8); opposite faces, the
  largest pip, PipFlip, the diamond faces of C118 / C119 and the pip cap of C126 follow the kind;
* traits (section 3): one source `TRAIT`, left of every card, that no rule counting, copying or disabling cards can see;
* face probabilities (2.3), new dice and their price (2.5), special dice (2.5-e), the star pip range (2.4-b) and what the
  after-score plan does to the dice, the cross-kind copy of C07 included (2.2).

    python tools/v117_golden.py verify     # rules contract, old samples unchanged, build, hand checks, coverage
    python tools/v117_golden.py write      # verify, then write GoldenScoresV117.json and GoldenFunctionsV117.json
    python tools/v117_golden.py check      # verify, then fail if the files on disk differ from `write`
    python tools/v117_golden.py coverage   # print the RULES_DELTA 9.1 -> sample id table (docs/specs/v117/G1_NOTES.md)

The configuration is the game's data file P0Config.json (p1.1.7); no file under tools/balance_sim is needed. The 3,175
cases of GoldenScoresV116.json are not repeated in GoldenScoresV117.json: `verify` recomputes them with this scorer and
requires every expected field to be identical (RULES_DELTA 9, R-3).

Where the first rules text left room, the reading settled on 2026-12-25 is in SETTLED_READINGS (copied into the file headers, see
docs/specs/v117/G1_NOTES.md) and every sample that depends on one names it in `readings`.
"""
import copy
import hashlib
import json
import sys
from collections import Counter, OrderedDict
from fractions import Fraction
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))

import v116_golden as base  # noqa: E402  (the previous reference: helpers and the unchanged pure functions)
from v116_golden import (ALWAYS, BASE_ENCHANT_ID, BASE_GROWTH, COND_GROWTH, DIAMOND_ONLY_SCORING, FACE_CARDS, GOLD_ABILITY_ID,  # noqa: E402
                         ADD_FIXED, ADD_GROWTH, GROWTH, HAND_GROWTH, ITEM_FACTOR_ID, LIFETIME_PERMANENT, LIFETIME_TEMPORARY, MULT_ENCHANT_ID,
                         MULT_FIXED, MULT_GROWTH, NEW_GROWTH, PLAN_GROWTH, REMOVED, SCORING, SMALL_HANDS, STARS, card_params, enchants_of,
                         final_score, halve_add, halve_factor, halve_hand_mult, level_after, longest_run, modifier_of, occupied_slots,
                         ordered, required_length, resolve_sources, stage_budgets, star_of, straight_members)

DATA = ROOT / "DicePrototype" / "Assets" / "Game" / "Data"
CONFIG = DATA / "P0Config.json"
SCORES = DATA / "GoldenScoresV117.json"
FUNCTIONS_FILE = DATA / "GoldenFunctionsV117.json"
OLD = DATA / "GoldenScoresV116.json"
SCHEMA = "v117-golden-1"
FUNCTIONS_SCHEMA = "v117-functions-1"
CONFIG_VERSION = "p1.1.7"
OLD_CASES = 3175
RANDOM_CASES = 300
RANDOM_SEED = 20261225
RANDOM_PROBABILITY = 40

TRAIT_ID = "TRAIT"                                                  # 3-c: the fixed source id of the trait
TRAIT_CARDS = ("C25", "C81", "C83", "C86", "C89", "C103")           # section 4, the six traits
GROWING_TRAITS = ("C81", "C83")                                     # 3-e
# Section 4: which starting set a trait belongs to, and the slots of that set (start, most). The slot numbers are "待校准";
# they only bound the snapshots generated here and never enter a score, so they are not read from the configuration.
SET_OF_TRAIT = {None: ("std", 5, 7), "C25": ("red", 4, 6), "C103": ("elite", 4, 6), "C83": ("ladder", 5, 7), "C86": ("pairs", 5, 7),
                "C89": ("gold", 4, 6), "C81": ("oct", 4, 6)}

# The table of 2.1, 2.5-c and 2.5-d, written from the text; check_config compares it with the configuration's dieKinds.
KINDS = OrderedDict((
    ("d6", {"id": "d6", "faceIdPrefix": "F", "faceCount": 6, "maxPip": 6, "redPips": [1, 4], "pipRange": [1, 6], "lowRange": [1, 3],
            "highRange": [4, 6], "highSumThreshold": 24, "smallSumThreshold": 13, "maxRepeatThreshold": 3, "sameColorThreshold": 5}),
    ("d8", {"id": "d8", "faceIdPrefix": "E", "faceCount": 8, "maxPip": 8, "redPips": [1, 4, 7], "pipRange": [1, 8], "lowRange": [1, 4],
            "highRange": [5, 8], "highSumThreshold": 40, "smallSumThreshold": 22, "maxRepeatThreshold": 3, "sameColorThreshold": 6}),
))
KIND_OF_PREFIX = {k["faceIdPrefix"]: name for name, k in KINDS.items()}

SETTLED_READINGS = OrderedDict((
    ("O-01", "移花接木 C127 把 7、8 点写到六面骰：计分后计划里 pipSet 写压到上限之后的数（6）。上限看冻结时目标骰子的种类（v117 2.2-b，A15）。"),
    ("O-02", "跨种类骰子复制之后，同一次提交里后面的改面按执行时的新种类压上限；移花接木这时写来源的原点数（v117 2.2-c，A16）。"),
    ("O-03", "跨种类骰子复制时玻璃也照抄，和同种类复制一样（v117 2.2-c，A16）。"),
    ("O-04", "跨种类骰子复制与钻石红色主义 C26 同手：新骰子的全部面染红（v117 2.2-c，A16）。"),
    ("O-05", "没有永久骰可数时，特制骰子的名次仍只有 6，做成六面骰，八面骰组也一样（v117 2.5-e，A17）。"),
    ("O-06", "跨种类复制的第二颗是临时骰时，不带养成标记，也不加养成计数（v117 2.2-c，A16；v111 6.1）。"),
))

FIELD_NOTES = {
    "input": "沿用 v116-golden-1 的提交快照。新增 trait：null，或 {definitionId, growth}（成长值单位与同名卡相同，没有追赶值，恒一星、无附魔）。"
             "dice[].faces[].faceId 与 pool[].faceId 用 E01–E08 表示八面骰。faces 为空的简写骰写 faceId（E01 = 八面、F01 = 六面）与 color、gold。",
    "expected": "字段与 v116-golden-1 完全相同。特性的条目：来源编号固定为 TRAIT，排在全部卡牌来源之前（triggeredSourceIds、multiplierFactors、sourceStars）；"
                "特性成长记在 afterScorePlan.growthChanges 的第一项，ownerInstanceId 为 TRAIT。",
    "cases[].rules": "样例对应的规则编号（RULES_DELTA v117）。",
    "cases[].tags": "覆盖标签，供 9.1 对照表使用：如 2.4:C12:7、特性:C83:触发、mixed（提交骰里两种都有）、mixed-pool（提交骰与留池骰合起来两种都有）。",
    "cases[].readings": "这条样例的期望值依赖哪几条后来定下的读法（见 settledReadings）；没有这个字段就是不依赖。",
    "cases[].handChecks": "生成器里写死的手算值；生成时与参考实现逐项核对，不一致就报错。",
    "cases[].source": "new = 手写样例；random = 固定种子的随机样例。",
    "formality": "样例只检验计分。规则 7-c 要求正式对局里只有八面骰组能有八面骰，这里为了覆盖，八面骰也会与别的特性或没有特性一起出现。",
    "functions.probability": "input.faces 按面编号升序，每面 faceId、pip、color、texture（none / smooth / rough）、gold、weight（基础权重 1–5）；largeBuff = 大数多来 I04，"
                             "smallBuff = 小数多来 I05；c34Stars、c35Stars = 有效的大数致胜、小数出奇各来源的星级列表。expected.units 与 faces 同序，合计 1,000,000。",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def load_config():
    return load(CONFIG)


# ---- dice kinds (RULES_DELTA 2.1) ----------------------------------------------------------------------------------

def face_id(kind, number):
    require(1 <= number <= KINDS[kind]["faceCount"], f"{kind} has no face {number}")
    return f"{KINDS[kind]['faceIdPrefix']}{number:02d}"


def face_ids(kind):
    """2.1-d: the fixed face order."""
    return [face_id(kind, k) for k in range(1, KINDS[kind]["faceCount"] + 1)]


def kind_of_face(fid):
    """2.1-a: the kind is read from the face id."""
    kind = KIND_OF_PREFIX.get(fid[:1])
    require(kind is not None and fid in face_ids(kind), f"unknown face id {fid!r}")
    return kind


def kind_of_die(die):
    """2.1-a. A die with faces has exactly one whole set of ids. A shorthand die (no faces) is the kind of its faceId; the
    p0.8.0 snapshots carried by the old samples have an empty faceId and are d6."""
    if die.get("faces"):
        kind = kind_of_face(die["faces"][0]["faceId"])
        require(sorted(f["faceId"] for f in die["faces"]) == face_ids(kind), f"die {die.get('dieId')!r}: not one whole set of face ids")
        return kind
    return kind_of_face(die["faceId"]) if die["faceId"] else "d6"


def max_pip(kind):
    return KINDS[kind]["maxPip"]


def opposite_face(fid):
    """2.1-b: face k faces k' = n + 1 - k, by the id, never by the pip."""
    kind = kind_of_face(fid)
    return face_id(kind, KINDS[kind]["faceCount"] + 1 - int(fid[1:]))


def flip_pip(pip, kind):
    """2.4-a: PipFlip reads 7 - x on a d6 and 9 - x on a d8."""
    return max_pip(kind) + 1 - pip


def standard_faces(kind, weight=None):
    out = []
    for k in range(1, KINDS[kind]["faceCount"] + 1):
        f = {"faceId": face_id(kind, k), "pip": k, "color": "red" if k in KINDS[kind]["redPips"] else "blue", "texture": "none", "gold": False}
        if weight is not None:
            f["weight"] = weight
        out.append(f)
    return out


def trait_source(inp):
    """3-a…3-e: the trait is one one-star source of the named card, left of every card. It is not a card instance: the
    list of instances (counts, slots, rarity, mimic targets, per-hand disabling, C161) never contains it."""
    trait = inp.get("trait")
    if trait is None:
        return None
    require(set(trait) == {"definitionId", "growth"} and trait["definitionId"] in TRAIT_CARDS, f"trait {trait!r}")
    return {"emitter": TRAIT_ID, "ability": trait["definitionId"], "owner": TRAIT_ID, "state": {"growth": trait["growth"], "growthCatchup": 0},
            "enchant": "none", "enchants": [], "star": 1}


# ---- the scorer -----------------------------------------------------------------------------------------------------

def score(inp, cfg, drop_effect=None):
    """Score one frozen submission. The ten steps are those of tools/v116_golden.py; the p1.1.7 changes are marked "v117".
    Returns (expected, info). `drop_effect` removes one effect code of the modifier; it exists for coverage analysis only."""
    ctl = {c["id"]: c for c in cfg["controllers"]}
    retired_cards = set(cfg.get("removedControllerIds", [])) | REMOVED
    for c in inp["controllers"]:
        require(c["definitionId"] not in retired_cards, f"retired controller {c['definitionId']!r} (RULES_DELTA v113 §6.1): illegal input")
        require(c["definitionId"] in ctl, f"unknown controller {c['definitionId']!r}")
        require(star_of(c) in STARS, f"star {star_of(c)!r} (RULES_DELTA v116 §2.1-c)")
    par = lambda cid: ctl[cid]["parameters"]  # noqa: E731  (the one-star parameters)
    param_cache = {}

    def P(s):
        """v116 §2.2-a: the parameters this source reads (its diamondParameters when it reads two stars)."""
        key = (s["ability"], s["star"])
        if key not in param_cache:
            d = dict(ctl[key[0]]["parameters"])
            if key[1] == 2:
                d.update(ctl[key[0]].get("diamondParameters", {}))
            param_cache[key] = d
        return param_cache[key]
    hands = {h["id"]: h for h in cfg["handDefinitions"]}
    colors_def = {c["id"]: c for c in cfg["colorDefinitions"]}
    instances = inp["controllers"]
    modifier_id = inp["modifierId"] or ""
    modifier = modifier_of(cfg, modifier_id)
    fx = set(modifier["effects"]) if modifier else set()
    fx.discard(drop_effect)
    amount = modifier["amount"] if modifier else 0
    disabled = set(inp["disabledControllerIds"])
    item_mult = inp["scoreItemMultiplier"]
    require(item_mult in (0, 2), "scoreItemMultiplier must be 0 or 2")
    require(not (inp["redWave"] and inp["blueWave"]), "red wave and blue wave cannot both be active")

    # v117 3-c: the trait is the leftmost source. It is not an instance, so no mimic binding, count, slot, rarity or disabled
    # list below can see it.
    trait = trait_source(inp)
    require(TRAIT_ID not in {c["instanceId"] for c in instances} | disabled, "TRAIT is reserved for the trait (v117 3-c)")
    sources = ([trait] if trait else []) + resolve_sources(instances, inp.get("bindings"), disabled)
    count = Counter(s["ability"] for s in sources if s["ability"])
    has = lambda cid: count[cid] > 0  # noqa: E731

    def growth_value(s):
        """v111 §5 / §5.1, v115 §6.1: growthStart + catch-up (always 0 for the p1.1.5 categories) + event growth;
        GrowthHalf reads the event part halved (floored). A mimic reads the state of the card it copies."""
        grown = int(s["state"]["growth"])
        if "GrowthHalf" in fx:
            grown //= 2
        return par(s["ability"])["growthStart"] + int(s["state"]["growthCatchup"]) + grown

    def reading(s):
        """v116 §2.3-b / 2.3-f, 2.4-a: a diamond growth card reads growthReadingMultiplier100 / 100 (= 4) times the one-star
        reading, GrowthHalf already applied to the grown part of that one-star reading. One star: the reading itself."""
        g = growth_value(s)
        m = P(s).get("growthReadingMultiplier100")
        if s["star"] == 2 and m is not None:
            value = Fraction(g * m, 100)
            require(value.denominator == 1, "diamond growth reading is not whole")
            return int(value)
        return g

    # Submitted dice. A shorthand die without face data carries the colour and gold of the face that is up. v117 2.1: the kind
    # comes from the face ids, the opposite face from the kind.
    kinds_submitted = [kind_of_die(d) for d in inp["dice"]]
    kinds_pool = [kind_of_die(d) for d in inp["pool"]]
    dice = []
    for d in inp["dice"]:
        faces = {f["faceId"]: f for f in d["faces"]}
        up = faces.get(d["faceId"])
        require(d["lifetime"] in (LIFETIME_PERMANENT, LIFETIME_TEMPORARY), f"unknown die lifetime {d['lifetime']!r}")
        dice.append({"p": d["pip"], "c": up["color"] if up else d["color"], "gold": up["gold"] if up else d["gold"],
                     "glass": d["glass"], "mono_color": bool(faces) and len({f["color"] for f in d["faces"]}) == 1,
                     "mono_pip": bool(faces) and len({f["pip"] for f in d["faces"]}) == 1,
                     "opposite": faces[opposite_face(d["faceId"])]["pip"] if up else 0,
                     "weight": d.get("upFaceWeight", 1),
                     "die_id": d["dieId"], "face_id": d["faceId"], "faces": d["faces"], "up": up})
    n = len(dice)
    require(n >= 1, "empty submission")

    # Step 1 (v112 §4.8): PipFlip first, on submitted and pool dice; then the pip-changing cards. Faces keep their print.
    # v117 2.4-a: every die flips within its own kind.
    flip = "PipFlip" in fx
    pips = [flip_pip(d["p"], k) if flip else d["p"] for d, k in zip(dice, kinds_submitted)]
    cols = [d["c"] for d in dice]
    # DIAMOND_PARAMS C12: the dice 不要奇数 changes (odd after PipFlip) score +20 each per diamond source.
    odd_before = [p % 2 == 1 for p in pips]
    changed_odd = has("C12") and any(p % 2 for p in pips)
    if has("C12"):
        pips = [p + par("C12")["oddToEvenAdd"] if p % 2 else p for p in pips]
    if has("C03"):
        cols[par("C03")["index"]] = "red"
    if inp["redWave"]:
        cols = ["red"] * n
    if inp["blueWave"]:
        cols = ["blue"] * n
    red_n = cols.count("red")

    # Step 2: same-pip hands, straight, structural primary hand. LevelsDown / ZeroLevels change the levels read here,
    # scatter's level included (v115 §7).
    counts = Counter(pips)
    max_same = max(counts.values())
    pair_kinds = sum(1 for v in counts.values() if v >= 2)
    trip_kinds = sum(1 for v in counts.values() if v >= 3)
    matched = []
    if max_same >= 2: matched.append("pair")
    if pair_kinds >= 2: matched.append("two_pair")
    if max_same >= 3: matched.append("trips")
    if any(a >= 3 and any(kb != ka and b >= 2 for kb, b in counts.items()) for ka, a in counts.items()): matched.append("full_house")
    if pair_kinds >= 3: matched.append("three_pair")
    if max_same >= 4: matched.append("quads")
    if trip_kinds >= 2: matched.append("two_trips")
    if max_same >= 5: matched.append("five_kind")
    if pair_kinds >= 4: matched.append("four_pair")
    if max_same >= 6: matched.append("six_kind")
    if max_same >= 7: matched.append("seven_kind")
    if max_same >= 8: matched.append("eight_kind")
    if "SmallHandsOnly" in fx:
        matched = [h for h in matched if h in SMALL_HANDS]
    levels = {e["handId"]: e["level"] for e in inp["handLevels"]}
    color_levels = {e["handId"]: e["level"] for e in inp["colorLevels"]}
    zero = "ZeroLevels" in fx
    down = amount if "LevelsDown" in fx else 0
    level = lambda hid: 0 if zero else level_after(levels.get(hid, 0), down)  # noqa: E731
    color_level = lambda cid: 0 if zero else level_after(color_levels.get(cid, 0), down)  # noqa: E731
    mult = lambda hid: hands[hid]["baseMult100"] + hands[hid]["incrementPerLevel100"] * level(hid)  # noqa: E731
    chosen = max(matched, key=lambda h: (mult(h), hands[h]["structuralPriority"])) if matched else None
    group = mult(chosen) if chosen else 0
    # v115 §3.1: Lreq from the effective C29 sources, L the longest run of distinct effective pips (sealed dice included).
    # One judgement serves every reader: the primary hand, C29, C43, C83, C142, C159 and NoRepeatHand.
    c29_stars = Counter(s["star"] for s in sources if s["ability"] == "C29")
    need = required_length(cfg, c29_stars[1], c29_stars[2])
    run_length = longest_run(pips)
    straight_hit = run_length >= need
    straight = mult("straight") if straight_hit else 0
    structural = matched + (["straight"] if straight_hit else [])
    primary = max(structural, key=lambda h: hands[h]["structuralPriority"]) if structural else "scatter"
    # v115 §2.1: the scatter term is the scatter row at its level when the primary hand is scatter, otherwise 0.
    scatter_term = mult("scatter") if primary == "scatter" else 0
    # v115 §3.2 (R-03): the straight members C142 retriggers.
    straight_dice = straight_members(pips, need) if straight_hit else []
    color_id = "all_red" if red_n == n else "all_blue" if red_n == 0 else None

    def color_value(cid):
        """v115 §2.1 / §2.2: a colour's hand-multiplier term at its level; 0 when NoRed / NoBlue cancels it (§7)."""
        if (cid == "all_red" and "NoRed" in fx) or (cid == "all_blue" and "NoBlue" in fx):
            return 0
        return colors_def[cid]["baseAdd100"] + colors_def[cid]["addPerLevel100"] * color_level(cid)

    spread = [i for i in range(1, n - 1) if cols[i] == "blue" and cols[i - 1] == "red" and cols[i + 1] == "red"]

    cap = inp["capacity"]
    pool = inp["pool"]
    pool_n = len(pool)
    pool_pips = [flip_pip(d["pip"], k) if flip else d["pip"] for d, k in zip(pool, kinds_pool)]
    pool_red = sum(1 for d in pool if d["color"] == "red")
    rolls_used, rolls_left = inp["rollsUsed"], inp["rollsRemaining"]
    chances = inp["submissionsRemainingBefore"]
    permanent = inp["permanentDiceCount"]
    ordinal = inp["submissionOrdinal"]
    wallet = inp["wallet"]
    previous = inp["previousPrimary"] or None
    inventory = inp["inventoryCount"]
    stage_kind = inp["stageKind"] or "normal"
    score_before, target = int(inp["stageScoreBefore"]), int(inp["stageTarget"])
    require(target > 0 and score_before >= 0, "stage target / score before")

    # Step 3 (v111 §3.2): the red group. Members are the submitted effective reds of the chosen key.
    red_key = [None] * n
    for i in range(n):
        if cols[i] != "red":
            continue
        if has("C25"):
            red_key[i] = 0
        elif has("C24") and pips[i] == par("C24")["redGroupKeyFrom"]:
            red_key[i] = par("C24")["redGroupKeyTo"]
        else:
            red_key[i] = pips[i]
    red_groups = Counter(k for k in red_key if k is not None)
    best_key = max(red_groups, key=lambda k: (red_groups[k], k)) if red_groups else None
    red_members = [i for i in range(n) if red_key[i] is not None and red_key[i] == best_key]
    red_pool = pool_red if has("C73") and red_members else 0
    # v116 7-d 红组加数: the largest 锦上添红 bonus held (one star 1, diamond 2; copies do not add up) plus the 1 of a
    # diamond 红运当头 (two diamond copies still 1), when the submitted dice have a red group.
    c146_bonus = max((P(s).get("redGroupBonus", 1) for s in sources if s["ability"] == "C146"), default=0)
    c25_bonus = max((P(s).get("redGroupBonus", 0) for s in sources if s["ability"] == "C25"), default=0)
    red_bonus = c146_bonus + c25_bonus if red_members else 0
    red_count = len(red_members) + red_pool + red_bonus
    red_table = {r["count"]: r["factor100"] for r in cfg["redRewards"]}
    red_mult = 100 if "NoRed" in fx else red_table[min(red_count, max(red_table))]

    # Seals: only the per-die contribution is zeroed. SealHighest (v112 §4.1): the largest effective pip after step 1,
    # leftmost on a tie, one die only.
    highest = max(range(n), key=lambda i: (pips[i], -i)) if "SealHighest" in fx else None
    sealed = [("SealOdd" in fx and pips[i] % 2 == 1) or ("SealHigh" in fx and pips[i] >= 4)
              or ("SealRed" in fx and cols[i] == "red") or ("SealAlternate" in fx and i % 2 == 0) or i == highest
              for i in range(n)]

    def sum_pairs(total):
        pairs = 0
        for v in counts:
            w = total - v
            if v < w:
                pairs += min(counts[v], counts.get(w, 0))
            elif v == w:
                pairs += counts[v] // 2
        return pairs

    def seven_members(total):
        """v115 §4.5 C80 (R-09): for a = 1, 2, 3, m = min(#a, #(7 - a)); the leftmost m dice of pip a and of pip 7 - a.
        v117 2.4: the sum stays 7, so a 7 or an 8 has no partner."""
        members = []
        for a in range(1, (total + 1) // 2):
            m = min(counts.get(a, 0), counts.get(total - a, 0))
            for pip in (a, total - a):
                members += [i for i in range(n) if pips[i] == pip][:m]
        return sorted(members)

    # Held cards (v111 §4.2 C47 / C151 / C152, §6 "栏位"). Every instance in the snapshot is alive.
    # v116 §2.2-d: a diamond is one card everywhere cards are counted.
    held = len(instances)
    slotless = sum(1 for c in instances if "slotless" in enchants_of(c))
    free_cultivation = any(ctl[c["definitionId"]]["isCultivation"] and "slotless" not in enchants_of(c) for c in instances)
    # DIAMOND_PARAMS C15 diamond: every blue die with a red left or right neighbour, the two ends included.
    spread_wide = [i for i in range(n) if cols[i] == "blue" and ((i > 0 and cols[i - 1] == "red") or (i + 1 < n and cols[i + 1] == "red"))]
    occupied = held - slotless - (1 if free_cultivation else 0)
    empty_slots = max(0, inp["ordinaryControllerSlots"] - occupied)
    common_n = sum(1 for c in instances if ctl[c["definitionId"]]["rarity"] == par("C152")["rarity"])
    fives = counts.get(5, 0)
    gold_dice = [i for i in range(n) if dice[i]["gold"]]
    zigzag = n >= par("C91")["minDice"] and all(pips[i] != pips[i + 1] for i in range(n - 1)) and all(
        (pips[i + 1] > pips[i]) != (pips[i + 2] > pips[i + 1]) for i in range(n - 2))
    exactly = lambda k: any(v == k for v in counts.values())  # noqa: E731  (v115 §4.1, R-07)
    # v115 §4.5 C20 and §4.6 C36 / C37 read their configured capacity condition (both false in p1.1.5).
    c20_slot = lambda: not par("C20").get("requireFullCapacity", True) or n == cap  # noqa: E731
    grow_slot = lambda cid: not par(cid).get("requireEmptySlot", True) or n < cap  # noqa: E731
    first_or_last = (par("C68").get("alsoFirstSubmission", False) and ordinal == 0) or chances == 1

    def star_matches(s):
        star = int(s["state"].get("starPip") or 0)
        return [i for i in range(n) if pips[i] == star]

    # C138: sources are judged left to right against the frozen wallet, each hit reserves the cost.
    gold_hit, budget = set(), wallet
    for s in sources:
        if s["ability"] == "C138" and budget >= par("C138")["goldCost"]:
            gold_hit.add(s["emitter"])
            budget -= par("C138")["goldCost"]

    def hit(s):
        cid = s["ability"]
        p = P(s)
        diamond = s["star"] == 2
        if cid in ALWAYS: return True
        # DIAMOND_PARAMS C21 / C22: only the diamond scores (每颗提交骰计分 +5 / +10); a one-star copy never triggers.
        if cid in DIAMOND_ONLY_SCORING: return diamond and "perDieAdd" in p
        if cid == "C02": return red_n == 0
        # DIAMOND_PARAMS C07: the diamond needs 2 or more dice whose first two pips differ (one star: exactly 2).
        if cid == "C07":
            size_ok = n >= p["requiredDice"] if diamond else n == p["requiredDice"]
            return ordinal == p["submissionOrdinal"] and size_ok and pips[p["sourceIndex"]] != pips[p["targetIndex"]]
        if cid in ("C08", "C48"): return n < cap
        if cid == "C10": return p["pip"] in counts
        if cid in ("C11", "C86"): return pair_kinds >= p["minPairKinds"]
        if cid == "C12": return changed_odd
        if cid == "C13": return any(v % 2 for v in pips)
        if cid == "C14": return all(v % 2 for v in pips)
        if cid == "C15": return bool(spread_wide if diamond else spread)
        if cid == "C17": return any(v in p["pips"] for v in pips)
        if cid == "C18": return red_n == n - red_n
        if cid == "C19": return min(pips) in (1, 2)
        if cid == "C20": return c20_slot() and pips[n - 1] == p["lastActualCapacitySlotPip"]
        if cid == "C24": return any(cols[i] == "red" and pips[i] == p["redGroupKeyFrom"] for i in range(n))
        if cid == "C25": return red_n > 0
        # DIAMOND_PARAMS C26: the diamond triggers with 1 or 2 dice (maxRequiredDice), one star with exactly 1.
        if cid == "C26": return n <= p["maxRequiredDice"] if diamond else n == p["requiredDice"]
        if cid == "C27": return pair_kinds > 0
        if cid == "C28": return pair_kinds >= p["minDistinctPairs"]
        if cid in ("C29", "C83", "C142", "C159"): return straight_hit
        if cid in ("C30", "C31"): return max_same >= p["minSamePip"]
        if cid == "C32": return len(counts) == p["distinctPips"]
        if cid == "C33": return n >= p["minDice"] and pips[0] - pips[1] >= p["firstMinusSecondAtLeast"]
        if cid in ("C34", "C35"): return any(v in p["targetPips"] for v in pips)
        if cid in ("C36", "C37"): return n >= p["minDice"] and grow_slot(cid)
        if cid == "C39": return p["effectiveColor"] in cols
        if cid == "C40": return n >= 3 and pips[1] > pips[0] and pips[2] - pips[1] == pips[1] - pips[0]
        if cid == "C43": return primary == previous  # v115 §2.4: scatter included
        if cid == "C44": return wallet > 0
        if cid in ("C66", "C67"): return any(v in p["pips"] for v in pips)
        if cid == "C68": return first_or_last
        if cid == "C102": return chances == 1
        if cid == "C69": return red_count >= p["minRedGroup"]  # v113 §6.3: the red group of 红火, pool and virtual reds included
        if cid in ("C70", "C72", "C126", "C147"): return pool_n > 0
        if cid == "C71": return p["pip"] in pool_pips
        if cid == "C73": return red_n > 0 and pool_red > 0
        if cid == "C74": return pool_n >= n
        if cid == "C75": return rolls_used == p["maxRollsUsed"]
        if cid == "C76": return rolls_used >= 2
        if cid == "C77": return rolls_left == 0
        if cid == "C80": return sum_pairs(p["pairSum"]) > 0
        if cid == "C81": return len(counts) == n
        if cid == "C82": return any(h in matched for h in p["handIds"])
        if cid in ("C84", "C85"): return exactly(p["minSamePip"])
        if cid == "C87": return max_same >= p["minSamePip"]
        if cid == "C88": return n >= p["minDice"] and len(counts) == n
        if cid == "C89": return bool(gold_dice)
        if cid == "C91": return zigzag
        if cid == "C92": return any(d["mono_color"] for d in dice)
        if cid == "C93": return any(d["mono_pip"] for d in dice)
        if cid == "C103": return permanent <= p["looseMaxOwnedPermanentDice"]
        if cid == "C104": return n >= p["minDice"] and all(cols[i] != cols[i + 1] for i in range(n - 1))
        if cid == "C105": return 0 < red_n < n and all(c == "red" for c in cols[:red_n])
        if cid == "C106": return n >= p["minDice"] and pips == pips[::-1]
        if cid == "C107": return any(pips[i] == pips[i - 1] + 1 for i in range(1, n))
        if cid == "C127": return n >= p["minDice"]
        if cid == "C130": return stage_kind == "boss"
        if cid == "C135": return inventory > 0
        if cid == "C137": return bool(star_matches(s))
        if cid == "C138": return s["emitter"] in gold_hit
        if cid == "C139": return wallet >= p["goldPerStep"]
        if cid == "C143": return any(v == p["requiredDice"] for v in counts.values())
        if cid == "C144": return all(v % 2 == 0 for v in pips)
        if cid == "C146": return bool(red_members)
        if cid == "C148": return rolls_left >= 1
        if cid == "C149": return n == p["requiredDice"]
        if cid == "C150": return ordinal >= 1
        if cid == "C151": return empty_slots > 0
        if cid == "C152": return common_n >= 1
        if cid == "C153": return ordinal == p["submissionOrdinal"]
        if cid == "C155": return counts.get(4, 0) >= p["minFours"]
        if cid == "C156": return p["targetDivisor"] * score_before < target
        require(cid not in SCORING, f"{cid}: scoring card without a trigger rule")
        return False

    # Step 4: which sources trigger. EnchantSilence does not change this.
    triggered = [s for s in sources if s["ability"] and hit(s)]
    hits = Counter(s["ability"] for s in triggered)
    silent = "EnchantSilence" in fx
    # BaseAddHalf (v112 §4.7, v115 §4.7 / §7): every per-die add of every source, every whole-hand kind, every base entry
    # and every base enchantment is halved and floored on its own; C160's total once. Pips, retriggers and the unused-roll
    # bonus are not.
    cut = halve_add if "BaseAddHalf" in fx else (lambda a: a)

    # Step 5: per-die contribution = effective pip -> per-die adds -> C45 x3 -> C93 x3 per source -> glass x3. The p1.1.5
    # adds of C20, C24, C34, C35 are part of the die (v115 §4.7, R-08). p1.1.6 (7-d 逐骰加分): the diamond adds of
    # 增加提交 (+5), 大量提交 (+10), 不要奇数 (+20 on the dice it changed) and 灌铅 (+10 where the face that is up already
    # had weight 5 before the submission) are per-die adds too, so retriggers repeat them; 表里如一 adds
    # oppositePipMultiplier x the opposite pip (diamond 4, one star 1). Every source reads its own star's parameters.
    contributions = []
    for i in range(n):
        v = pips[i]
        for s in sources:
            a = s["ability"]
            if not a:
                continue
            p = P(s)
            if a == "C10" and pips[i] == p["pip"]: v += cut(p["perDieAdd"])
            elif a == "C13" and pips[i] % 2: v += cut(p["oddPerDieAdd"])
            elif a == "C17" and pips[i] in p["pips"]: v += cut(p["perDieAdd"])
            elif a == "C20" and c20_slot() and i == n - 1 and pips[i] == p["lastActualCapacitySlotPip"]: v += cut(p["perDieAdd"])
            elif a == "C24" and cols[i] == "red" and pips[i] == p["redGroupKeyFrom"]: v += cut(p["perDieAdd"])
            elif a in ("C34", "C35") and pips[i] in p["targetPips"]: v += cut(p["perDieAdd"])
            elif a == "C39" and cols[i] == p["effectiveColor"]: v += cut(p["perDieAdd"])
            elif a == "C92" and dice[i]["mono_color"]: v += cut(p["perDieAdd"])
            elif a == "C94": v += cut(p.get("oppositePipMultiplier", 1) * dice[i]["opposite"])
            elif a == "C107" and i >= 1 and pips[i] == pips[i - 1] + 1: v += cut(p["perDieAdd"])
            elif a == "C12" and "oddPerDieAdd" in p and odd_before[i]: v += cut(p["oddPerDieAdd"])
            elif a in DIAMOND_ONLY_SCORING and "perDieAdd" in p: v += cut(p["perDieAdd"])
            elif a == "C124" and "perDieAddAtCap" in p and dice[i]["weight"] >= cfg["maxFaceWeight"]: v += cut(p["perDieAddAtCap"])
        for s in sources:
            if s["ability"] == "C45" and s["state"].get("activeColor") == cols[i]:
                v *= P(s)["matchingDieContributionMultiplier"]
        for s in sources:
            if s["ability"] == "C93" and dice[i]["mono_pip"]:
                v *= P(s)["dieContributionMultiplier"]
        if dice[i]["glass"]:
            v *= cfg["glassContributionMultiplier"]
        contributions.append(0 if sealed[i] else v)

    # Step 6: retriggers, every source on its own (a mimic gives its own copy). A sealed die still records its count but
    # adds nothing (v115 §4.7). p1.1.5 riders: C03 the first die, C20 the last 6, C80 the 7-pairs, C92 the one-colour dice,
    # C106 the two ends, C109 the middle (two middles for an even count), C137 the star dice, C147 the first die
    # min(3, pool x 1) times; C65 3 times; C66 / C67 new pips; C68 also on the first submission. p1.1.6: every count is
    # the source's own star's parameter (B class x4; C147 min(12, 4 x pool) for a diamond).
    retriggers = [0] * n
    for s in sources:
        a = s["ability"]
        if not a:
            continue
        p = P(s)
        if a == "C03":
            retriggers[p["index"]] += p["retriggers"]
        elif a == "C20":
            if c20_slot() and pips[n - 1] == p["lastActualCapacitySlotPip"]: retriggers[n - 1] += p["retriggers"]
        elif a == "C64":
            if p["index"] < n: retriggers[p["index"]] += p["retriggers"]
        elif a == "C65":
            retriggers[n - 1] += p["retriggers"]
        elif a in ("C66", "C67"):
            for i in range(n):
                if pips[i] in p["pips"]: retriggers[i] += p["retriggers"]
        elif a == "C68":
            if first_or_last:
                for i in range(n): retriggers[i] += p["retriggers"]
        elif a == "C69":
            if red_count >= p["minRedGroup"]:
                for i in red_members: retriggers[i] += p["retriggers"]
        elif a == "C80":
            for i in seven_members(p["pairSum"]): retriggers[i] += p["retriggers"]
        elif a == "C92":
            for i in range(n):
                if dice[i]["mono_color"]: retriggers[i] += p["retriggers"]
        elif a == "C106":
            if n >= p["minDice"] and pips == pips[::-1]:
                retriggers[0] += p["retriggers"]
                retriggers[n - 1] += p["retriggers"]
        elif a == "C109":
            if n >= p["minDice"]:
                if n % 2 == 1:
                    retriggers[(n - 1) // 2] += p["retriggers"]
                else:
                    retriggers[n // 2 - 1] += p["evenRetriggers"]
                    retriggers[n // 2] += p["evenRetriggers"]
        elif a == "C137":
            for i in star_matches(s): retriggers[i] += p["retriggers"]
        elif a == "C142":
            for i in straight_dice: retriggers[i] += p["retriggers"]
        elif a == "C143":
            for i in range(n):
                if counts[pips[i]] == p["requiredDice"]: retriggers[i] += p["retriggers"]
        elif a == "C147":
            if pool_n > 0: retriggers[0] += min(p["maxRetriggers"], pool_n * p["retriggersPerPoolDie"])
    pip_sum = sum(contributions[i] * (1 + retriggers[i]) for i in range(n))
    # v115 §5 C160: the retrigger events E = the retriggers of the submitted dice that are not sealed (C94 is not one).
    retrigger_events = sum(retriggers[i] for i in range(n) if not sealed[i])
    # C158 回旋镖 (v113 §6.1, A03, A04): n = for every submitted die that is not sealed, its retrigger count plus what the
    # effective 表里如一 sources count for it (W4-04). v116 6.1-a / 7-d: a one-star 表里如一 counts 1 per unsealed submitted
    # die, a diamond 4 (oppositePipMultiplier); the factor reads min(n, maxRepeatedScores = 20).
    mirror_weight = sum(P(s).get("oppositePipMultiplier", 1) for s in sources if s["ability"] == "C94")
    echo_count = sum(retriggers[i] + mirror_weight for i in range(n) if not sealed[i])
    echo_cap = par("C158")["maxRepeatedScores"]
    echo_counted = min(echo_count, echo_cap)

    # Step 7: base total. The four whole-hand kinds are one entry each (W4-03); base entries and enchantments one each.
    # p1.1.5: C06 and C135 are per-source base entries (BaseAddHalf per source, §7); C160 is one total over its triggering
    # sources, halved once (§5, R-04), reported as retriggerBaseAdd. p1.1.6: each triggering source adds its own star's
    # value (one star x1, diamond x4), a whole-hand kind stays one entry halved once; 养精蓄锐's diamond base add per pool die.
    def kind_sum(cid, key):
        return sum(P(s)[key] for s in triggered if s["ability"] == cid)

    kinds = {"C27": pair_kinds * kind_sum("C27", "baseAddPerDistinctPairedPip"),
             "C44": wallet * kind_sum("C44", "baseAddPerFrozenGold"),
             "C48": (cap - n) * kind_sum("C48", "baseAddPerEmptySubmitSlot"),
             "C50": kind_sum("C50", "baseAdd")}
    whole_adds = sum(cut(v) for v in kinds.values())
    base_adds = []
    for s in triggered:
        a, value = s["ability"], 0
        p = P(s)
        if a in BASE_GROWTH: value = reading(s)
        elif a == "C06": value = len(counts) * p["baseAddPerDistinctPip"]
        elif a == "C70": value = pool_n * p["baseAddPerPoolDie"]
        elif a == "C72": value = sum(pool_pips) * p["poolPipSumMultiplier"]
        elif a == "C76": value = (rolls_used - 1) * p["baseAddPerExtraRoll"]
        elif a == "C80": value = sum_pairs(p["pairSum"]) * p["baseAddPerPair"]
        elif a == "C108": value = pips[p["index"]] * p["baseAddPerPip"]
        elif a == "C135": value = inventory * (p["baseAddPerItem"] + reading(s))
        elif a == "C126": value = pool_n * p.get("baseAddPerPoolDie", 0)
        value = cut(value)
        if value:
            base_adds.append({"emitterId": s["emitter"], "abilityId": a, "amount": str(value)})
    retrigger_base = cut(retrigger_events * kind_sum("C160", "baseAddPerRetrigger")) if hits["C160"] else 0
    # v116 §11-b: a base10 enchantment counts once for its card's source when that source triggers; silenced it is not.
    base_enchants = 0 if silent else sum(1 for s in triggered if BASE_ENCHANT_ID in s["enchants"])
    enchant_base_add = base_enchants * cut(cfg["enchantRules"]["baseAdd"])
    base_total = (pip_sum + cfg["bonusPerUnusedRoll"] * rolls_left + whole_adds
                  + sum(int(e["amount"]) for e in base_adds) + enchant_base_add + retrigger_base)


    # Step 8 (v115 §2.1): H = max(1, same-pip hand + straight + scatter + colour + the cards' hand-multiplier adds), then
    # NoRepeatHand (a primary that is not scatter and was used this stage: H = 1), then HandHalf (integer division).
    # The colour term: all red / all blue at its level; when C18 triggers (§4.3) both colours' terms, once.
    if color_id:
        color_term = color_value(color_id)
    elif hits["C18"]:
        color_term = color_value("all_red") + color_value("all_blue")
    else:
        color_term = 0
    hand_add = sum(reading(s) for s in triggered if s["ability"] in HAND_GROWTH)
    hand_before = max(100, group + straight + scatter_term + color_term + hand_add)
    hand = hand_before
    if "NoRepeatHand" in fx and primary != "scatter" and primary in inp["stageHandsUsed"]:
        hand = 100
    if "HandHalf" in fx:
        hand = halve_hand_mult(hand)

    # Step 9: the additive zone (v115 §2.1: no colour entry any more). Each submitted gold face, cards in card order,
    # multiplier enchantments.
    def additive_amount(s):
        a = s["ability"]
        p = P(s)
        if a in ADD_FIXED: return p["additiveBonus100"]
        if a in ADD_GROWTH: return reading(s)
        if a == "C148": return rolls_left * p["additivePerUnusedRoll100"] + reading(s)  # R-12; v116 2.3-f both parts x4
        if a in COND_GROWTH: return reading(s)
        if a == "C19": return p["minOneAdd100"] if min(pips) == 1 else p["minTwoAdd100"]
        if a == "C47": return held * p["additivePerController100"]
        if a == "C49": return fives * p["additivePerFive100"]
        if a == "C63": return permanent * p["additivePerPermanentDie100"]
        if a == "C137": return len(star_matches(s)) * p["additivePerMatch100"]
        if a == "C139": return (wallet // p["goldPerStep"]) * p["additivePerGoldStep100"]
        # v116 2.3-c: 昙花一现's diamond reads 4 x (start - clears x decay) through its diamond parameters.
        if a == "C141": return p["initialAdditive100"] - p["decayPerClear100"] * int(s["state"]["growth"])
        if a == "C147": return pool_n * p["additivePerPoolDie100"]
        if a == "C150": return ordinal * p["additivePerPreviousSubmit100"]
        if a == "C151": return empty_slots * p["additivePerEmptyOrdinarySlot100"]
        if a == "C152": return common_n * p["additivePerCommon100"]
        # DIAMOND_PARAMS C29: +3 when this submission has a straight (C29 triggers exactly then); one star 0.
        if a == "C29": return p.get("additiveBonus100", 0)
        # DIAMOND_PARAMS C73: +1 for every pool red it counted into the red group; one star 0.
        if a == "C73": return red_pool * p.get("additivePerPoolRed100", 0)
        return 0

    entry = lambda kind, ability, emitter, owner, die_index, value: {  # noqa: E731
        "kind": kind, "abilityId": ability, "emitterId": emitter, "stateOwnerId": owner, "dieIndex": die_index, "amount100": value}
    entries = []
    for i in gold_dice:
        entries.append(entry("gold", GOLD_ABILITY_ID, None, None, i, cfg["goldAdd100"]))
    for s in triggered:
        value = additive_amount(s)
        require(value >= 0, f"negative additive from {s['ability']}")
        if value:
            entries.append(entry("controller", s["ability"], s["emitter"], s["owner"], -1, value))
    enchant_adds = 0
    for s in triggered:
        # v116 §11-b: one mult2 entry for a triggering source whose card carries it (a mimic never copies enchantments).
        if MULT_ENCHANT_ID in s["enchants"] and not silent:
            entries.append(entry("enchantment", MULT_ENCHANT_ID, s["emitter"], s["owner"], -1, cfg["enchantRules"]["scoreAdd100"]))
            enchant_adds += 1
    additive_total = sum(e["amount100"] for e in entries)

    # Controller-side factors, left to right. MultiplierHalf (v112 §4.5) halves each factor > 1 once, powers as a whole.
    # v116 §2.5-e: 错乱乘积 draws a POSITION per real holder (randomChoices[].position; a p1.1.5 input without it carries
    # the one-star value units2, or the position as ticket); every source looks the position up in its own star's table.
    choice_of = {e["ownerInstanceId"]: e for e in inp["randomChoices"]}

    def c53_factor(s):
        e = choice_of[s["owner"]]
        position = e.get("position", e.get("ticket"))
        table = P(s)["factorUnits2"]
        if position is None:
            require(s["star"] == 1, "a diamond 错乱乘积 source needs the drawn position (RULES_DELTA v116 §2.5-e)")
            return Fraction(e["units2"], 2)
        return Fraction(table[position], 2)

    def factor_of(s):
        a = s["ability"]
        p = P(s)
        if a in MULT_FIXED: return Fraction(p["scoreMultiplier100"], 100)
        if a in MULT_GROWTH:
            g = Fraction(growth_value(s), 100)
            # v116 §2.3-d: diamond = 1 + 1.5 x (one-star reading - 1) = (3g - 100) / 200, exact.
            if s["star"] == 2 and "growthExcessMultiplier100" in p:
                return 1 + Fraction(p["growthExcessMultiplier100"], 100) * (g - 1)
            return g
        if a == "C49": return None if fives else Fraction(p["noFiveMultiplier100"], 100)
        if a == "C53": return c53_factor(s)
        if a == "C71": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** pool_pips.count(p["pip"])
        # v115 §4.2: x (step)^(pairKinds - 1), the whole power one factor.
        if a == "C86": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** (pair_kinds - 1)
        if a == "C87": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** (max_same - p["minSamePip"] + 1)
        if a == "C89": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** len(gold_dice)
        # v115 §4.2: <= 3 permanent dice x5, <= 4 x3, <= 5 x1.5; one tier only.
        if a == "C103":
            if permanent <= p["strictMaxOwnedPermanentDice"]: return Fraction(p["strictScoreMultiplier100"], 100)
            if permanent <= p["maxOwnedPermanentDice"]: return Fraction(p["scoreMultiplier100"], 100)
            return Fraction(p["looseScoreMultiplier100"], 100)
        if a == "C155": return Fraction(p["enhancedScoreMultiplier100"] if counts.get(1, 0) >= p["minOnes"] else p["scoreMultiplier100"], 100)
        # p1.1.3 (v113 §6.1, §6.2; "125^e / 100^e、105^k / 100^k（约分）", "f / 1"): one factor per triggered source.
        if a == "C47": return Fraction(p["multiplierPerController100"], 100) ** held
        if a == "C151": return Fraction(p["multiplierPerEmptyOrdinarySlot100"], 100) ** empty_slots
        if a == "C157":
            missing = max(0, cfg["initialDiceCount"] - permanent)
            return Fraction(min(p["maxScoreMultiplier100"], p["scoreMultiplier100"] + p["perMissingDie100"] * missing), 100)
        # v116 6.1-a: echo ^ min(n, 20); no factor when n = 0 (6.1-c).
        if a == "C158": return Fraction(p["echoMultiplier100"], 100) ** min(echo_count, p["maxRepeatedScores"]) if echo_count else None
        # v115 §5 C159 (R-02): (150 + 200 x (L - Lreq)) / 100 per triggering source (diamond 175 + 300 x ...).
        if a == "C159": return Fraction(p["baseMultiplier100"] + p["perExtraPip100"] * (run_length - need), 100)
        return None


    factors = []
    x = Fraction(1)
    for s in triggered:
        f = factor_of(s)
        if f is not None:
            if "MultiplierHalf" in fx:
                f = halve_factor(f)
            factors.append({"emitterId": s["emitter"], "abilityId": s["ability"], "numerator": str(f.numerator), "denominator": str(f.denominator)})
            x *= f

    # Factors outside the cards: the item, then the boss halving. Neither is controller-side.
    global_factors = []
    if item_mult:
        global_factors.append({"emitterId": "ITEM", "abilityId": ITEM_FACTOR_ID, "numerator": str(item_mult), "denominator": "1"})
    if ("FirstHalf" in fx and ordinal == 0) or ("LaterHalf" in fx and ordinal >= 1):
        global_factors.append({"emitterId": "BOSS", "abilityId": modifier_id, "numerator": "1", "denominator": "2"})
    g = Fraction(1)
    for f in global_factors:
        g *= Fraction(int(f["numerator"]), int(f["denominator"]))
    total, exact = final_score(base_total, hand, red_mult, additive_total, x, g)

    # Step 10: the part of the after-score plan that the frozen snapshot already decides. v115 §6.2: every real card of the
    # A and C groups that is not disabled grows once when its own source triggered (C148 by r x growthEvent, the others by
    # growthEvent); a mimic's copy never grows. §6.5: then every real, enabled C161 grows growthEvent x g, g = the other
    # card instances with a positive growth in this plan (halving entries and other C161 not counted). Card order.
    # v117 3-e / 3-b: a growing trait grows like its card, before the cards; C161 does not count that growth.
    fired = {s["emitter"] for s in triggered}
    slots_plan = []
    for c in instances:
        if c["instanceId"] in disabled:
            continue
        d = c["definitionId"]
        change = lambda delta, halve=False: {  # noqa: E731
            "ownerInstanceId": c["instanceId"], "abilityId": d, "delta": delta, "reset": False, "halve": halve}
        if d == "C54" and previous:
            slots_plan.append(change(par(d)["growthEvent"]) if primary == previous else change(0, True))
        elif d == "C55" or (d == "C56" and red_n == 0) or (d == "C57" and red_count >= par(d)["minRedGroup"]):
            slots_plan.append(change(par(d)["growthEvent"]))
        elif d == "C161":
            slots_plan.append(c)
        elif d in PLAN_GROWTH and c["instanceId"] in fired:
            slots_plan.append(change(rolls_left * par(d)["growthEvent"] if d == "C148" else par(d)["growthEvent"]))
    others = sum(1 for e in slots_plan if "delta" in e and e["delta"] > 0 and not e["halve"])
    growth_changes = []
    if trait and trait["ability"] in GROWING_TRAITS and TRAIT_ID in fired:
        growth_changes.append({"ownerInstanceId": TRAIT_ID, "abilityId": trait["ability"], "delta": par(trait["ability"])["growthEvent"],
                               "reset": False, "halve": False})
    for e in slots_plan:
        if "delta" in e:
            growth_changes.append(e)
        elif others > 0:
            growth_changes.append({"ownerInstanceId": e["instanceId"], "abilityId": "C161", "delta": par("C161")["growthEvent"] * others,
                                   "reset": False, "halve": False})

    # Face changes read the printed faces of the frozen dice, so PipFlip never changes them (v112 §4.8). p1.1.6 (7-d 改骰面的
    # 钻石卡): targets and amounts from DIAMOND_PARAMS, timing, frozen snapshot, order and bounds as for one star.
    face_changes = []
    face_by_id = lambda d: {f["faceId"]: f for f in d["faces"]}  # noqa: E731
    if all(d["up"] for d in dice):
        up = [d["up"] for d in dice]
        ends = [0] if n == 1 else [0, n - 1]

        def change_face(s, die_id, face_id, kind, value=0, text=""):
            face_changes.append({"sourceId": s["ability"], "emitterId": s["emitter"], "stateOwnerId": s["owner"], "dieId": die_id,
                                 "faceId": face_id, "kind": kind, "amount": value, "text": text})

        for s in triggered:
            a = s["ability"]
            if a not in FACE_CARDS:
                continue
            p = P(s)
            if a == "C117":
                # diamond (allSubmittedDice): every submitted die's face that is up is gilded; one star the two ends.
                for i in (range(n) if p.get("allSubmittedDice") else ends):
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "gold", 1)
            elif a == "C118":
                # diamond (allFaces): the five other faces take the colour of the face that is up; one star its opposite.
                for i in range(n):
                    if p.get("allFaces"):
                        for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]):
                            if f["faceId"] != up[i]["faceId"]:
                                change_face(s, dice[i]["die_id"], f["faceId"], "color", 0, up[i]["color"])
                    else:
                        change_face(s, dice[i]["die_id"], opposite_face(up[i]["faceId"]), "color", 0, up[i]["color"])
            elif a == "C119":
                # v117 2.2-d: one star still two faces of each end; the diamond every face but the one that is up (5 on a d6,
                # 7 on a d8), listed as before when its frozen pip differs (v116 G-11).
                for i in ends:
                    others_ = [f for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]) if f["pip"] != up[i]["pip"]]
                    for f in (others_ if s["star"] == 2 else others_[:p["facesPerDie"]]):
                        change_face(s, dice[i]["die_id"], f["faceId"], "pipSet", up[i]["pip"])
            elif a == "C122":
                for i in range(n):
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "pipSet", p["pip"])
                    if p.get("alsoOppositeFace"):
                        change_face(s, dice[i]["die_id"], opposite_face(up[i]["faceId"]), "pipSet", p["pip"])
            elif a == "C123":
                for i in range(n):
                    targets = [up[i]] + ([face_by_id(dice[i])[opposite_face(up[i]["faceId"])]] if p.get("alsoOppositeFace") else [])
                    for f in targets:
                        if f["pip"] < min(p["pips"]):
                            change_face(s, dice[i]["die_id"], f["faceId"], "pipDelta", p["lowPipDelta"])
                        elif f["pip"] > max(p["pips"]):
                            change_face(s, dice[i]["die_id"], f["faceId"], "pipDelta", p["highPipDelta"])
            elif a == "C124":
                for i in range(n):
                    if p.get("weightToCap"):
                        change_face(s, dice[i]["die_id"], up[i]["faceId"], "weightSet", cfg["maxFaceWeight"])
                    else:
                        change_face(s, dice[i]["die_id"], up[i]["faceId"], "weightDelta", p["delta"])
            elif a == "C126":
                # v117 2.2-a: the diamond sets the largest pip of each pool die's own kind; +2 is capped when executed.
                for d, k in zip(pool, kinds_pool):
                    if p.get("pipToMax"):
                        change_face(s, d["dieId"], d["faceId"], "pipSet", max_pip(k))
                    else:
                        change_face(s, d["dieId"], d["faceId"], "pipDelta", p["delta"])
            elif a == "C127":
                # The plan writes the frozen source pip held to the highest pip of the frozen target (v117 2.2-b, A15).
                src = up[p["sourceIndex"]]
                for i in (range(1, n) if p.get("allOtherDice") else [n - 1]):
                    die_id, face_id = dice[i]["die_id"], up[i]["faceId"]
                    change_face(s, die_id, face_id, "pipSet", min(src["pip"], max_pip(kind_of_die(dice[i]))))
                    change_face(s, die_id, face_id, "color", 0, src["color"])
                    change_face(s, die_id, face_id, "texture", 0, src["texture"])
                    change_face(s, die_id, face_id, "gold", 1 if src["gold"] else 0)

    # v111 §12.2 cultivationSourceBindings: old permanent-rewrite order C07 -> C26 -> C36/C37 -> C15 -> C38.
    binding = lambda s: {"abilityId": s["ability"], "emitterId": s["emitter"], "stateOwnerId": s["owner"]}  # noqa: E731
    cultivation = []
    for group_ids, every in ((("C07",), False), (("C26",), False), (("C36", "C37"), True), (("C15",), False), (("C38",), False)):
        found = [s for s in triggered if s["ability"] in group_ids]
        cultivation.extend(binding(s) for s in (found if every else found[:1]))

    # C43 requests clamp on the ACTUAL level (v112 §4.3), whatever LevelsDown or ZeroLevels read for scoring. v115 §2.4: the
    # target is this primary hand, scatter included. v116: each triggering source requests its own star's levelAddPerSource.
    requested = kind_sum("C43", "levelAddPerSource")
    level_cap = cfg["debug"]["maxHandLevel"] if inp.get("debug") else cfg["maxHandLevel"]
    real = lambda d: [c["instanceId"] for c in instances if c["instanceId"] not in disabled and c["definitionId"] == d]  # noqa: E731
    grow_indices = [i for i in par("C36")["indices"] if i < n]
    # The p1.1.5 plan fields keep their meaning for one-star sources; the new fields below carry every source.
    one = [s for s in triggered if s["star"] == 1]
    one_hits = Counter(s["ability"] for s in one)
    # 7-d 不断成长与缩小射线: per submitted die the summed change of every source acting on it (one star: the first three, +-1;
    # diamond: every submitted die, +-3), applied once.
    pip_delta = [0] * n
    for s in triggered:
        if s["ability"] in ("C36", "C37"):
            p = P(s)
            for i in (range(n) if p.get("allSubmittedDice") else [k for k in p["indices"] if k < n]):
                pip_delta[i] += p["delta"]
    copy_targets, dye_targets, red_spread, blue_spread = set(), set(), set(), set()
    for s in triggered:
        a, p, diamond = s["ability"], P(s), s["star"] == 2
        if a == "C07": copy_targets |= set(range(1, n)) if diamond else {p["targetIndex"]}
        elif a == "C26": dye_targets |= set(range(n))
        elif a == "C15": red_spread |= set(spread_wide if diamond else spread)
        elif a == "C38": blue_spread |= set(range(n)) if p.get("allSubmittedDice") else {0, n - 1}
    plan = {
        "earnedGold": kind_sum("C01", "goldPerValidSubmission"),
        "goldSpent": par("C138")["goldCost"] * len(gold_hit),
        "copyFirstToSecond": hits["C07"] > 0,
        "dyeAllFacesRed": hits["C26"] > 0,
        "growthNetDelta": one_hits["C36"] * par("C36")["delta"] + one_hits["C37"] * par("C37")["delta"],
        "growthIndices": grow_indices if one_hits["C36"] + one_hits["C37"] > 0 else [],
        "redSpreadIndices": sorted(red_spread),
        "blueSpreadIndices": sorted(blue_spread),
        "cultivationSourceBindings": cultivation,
        "faceChanges": face_changes,
        "growthChanges": growth_changes,
        "upgradeHandId": primary if requested > 0 else "",
        "upgradeRequested": requested,
        "upgradeApplied": max(0, min(requested, level_cap - levels.get(primary, 0))) if requested > 0 else 0,
        "nextPreviousPrimary": primary,
        "nextColorOwnerIds": real("C45"),
        "randomFactorOwnerIds": real("C53"),
        "cannonRiskEmitterIds": [s["emitter"] for s in triggered if s["ability"] == "C42"],
        "glassRiskDieIds": [d["die_id"] for d in dice if d["glass"]],
        # v116 additions (fieldNotes): the dice 骰子复制 overwrites with the first die, the dice 红色主义 dyes, the per-die
        # pip change of 不断成长 / 缩小射线.
        "copyFirstToIndices": sorted(copy_targets),
        "dyeAllFacesRedIndices": sorted(dye_targets),
        "pipDeltaByDie": pip_delta,
    }
    expected = {
        "score": str(total),
        "scoreNumerator": str(exact.numerator),
        "scoreDenominator": str(exact.denominator),
        "baseTotal": str(base_total),
        "pipSum": str(pip_sum),
        "pipContributions": contributions,
        "pipRetriggers": retriggers,
        "retriggerEvents": retrigger_events,
        "sealedDice": sealed,
        "controllerBaseAdds": base_adds,
        "enchantBaseAdd": enchant_base_add,
        "retriggerBaseAdd": retrigger_base,
        "primaryHandId": primary,
        "chosenGroupId": chosen or "",
        "straightRunLength": run_length,
        "straightRequiredLength": need,
        "handMultAdd100": hand_add,
        "scatterMult100": scatter_term,
        "colorHandMult100": color_term,
        "handMultBeforeModifier100": hand_before,
        "totalHandMult100": hand,
        "colorId": color_id or "",
        "colorAdd100": 0,
        "redGroupKey": best_key or 0,
        "redMemberIndices": red_members,
        "redCount": red_count,
        "redPoolCount": red_pool,
        "redBonusCount": red_bonus,
        "redMult100": red_mult,
        "additiveEntries": entries,
        "additiveTotal100": additive_total,
        "enchantAdditiveCount": enchant_adds,
        "multiplierFactors": factors,
        "triggeredMultiplierIds": [f["abilityId"] for f in factors],
        "controllerMultiplierNumerator": str(x.numerator),
        "controllerMultiplierDenominator": str(x.denominator),
        "globalFactors": global_factors,
        "triggeredSourceIds": [s["emitter"] for s in triggered],
        "triggeredControllerIds": sorted({s["ability"] for s in triggered}),
        "afterScorePlan": plan,
        # v116 additions (fieldNotes): 6.1-c the repeated scores counted and the actual count; the star each source reads.
        "repeatedScores": echo_count,
        "repeatedScoresCounted": echo_counted,
        "sourceStars": [{"emitterId": s["emitter"], "abilityId": s["ability"], "star": s["star"]} for s in sources if s["ability"]],
    }
    info = {"sources": [[s["emitter"], s["ability"]] for s in sources], "triggered": [s["emitter"] for s in triggered],
            "kinds": {s["emitter"]: s["ability"] for s in sources}, "echoCount": echo_count, "straightDice": straight_dice,
            "retriggerEvents": retrigger_events, "runLength": run_length, "need": need,
            "stars": {s["emitter"]: s["star"] for s in sources}, "emptySlots": empty_slots}
    return expected, info


# ---- the old samples (RULES_DELTA 9 R-3, G1-1) ---------------------------------------------------------------------

def canonical(value):
    """Exact text of a JSON value, key order included: two expected blocks are equal only if every field is."""
    return json.dumps(value, ensure_ascii=False, separators=(",", ":"))


def old_samples_check(cfg):
    """Recompute every vector of GoldenScoresV116.json under p1.1.7 and compare every expected field. Scoring cases with the
    scorer above; the pure functions and the keychain with the unchanged functions of tools/v116_golden.py on the p1.1.7
    configuration (specialDiePipRanks with the p1.1.7 one); the shelves with the unchanged shelf procedure."""
    content = load(OLD)
    require(content["configVersion"] == "p1.1.6" and content["caseCount"] == len(content["cases"]) == OLD_CASES, "GoldenScoresV116.json header")
    changed = []
    for c in content["cases"]:
        require("trait" not in c["input"] and all(kind_of_die(d) == "d6" for d in c["input"]["dice"] + c["input"]["pool"]), f"{c['id']}: not an old d6 case")
        got = score(c["input"], cfg)[0]
        if canonical(got) != canonical(c["expected"]):
            changed.append({"id": c["id"], "fields": sorted(k for k in set(got) | set(c["expected"]) if got.get(k) != c["expected"].get(k))})
    vectors = 0
    for name, entries in content["functions"].items():
        for e in entries:
            got = special_die_pip_ranks(cfg, e["input"]["permanentDice"]) if name == "specialDiePipRanks" else base.FUNCTIONS[name](cfg, e["input"])
            vectors += 1
            if canonical(got) != canonical(e["expected"]):
                changed.append({"id": f"{name}:{e['id']}", "fields": sorted(k for k in set(got) | set(e["expected"]) if got.get(k) != e["expected"].get(k))})
    for e in content["shelf"]:
        got = {"offers": base.shelf(cfg, e["input"]["seed"], e["input"]["cycle"], e["input"].get("heldUniqueIds", ()))}
        if canonical(got) != canonical(e["expected"]):
            changed.append({"id": f"shelf:{e['input']}", "fields": ["offers"]})
    for e in content["unlock"]:
        got = base.run_unlock(e["input"]["state"], e["input"]["commands"])
        if canonical(got) != canonical(e["expected"]):
            changed.append({"id": f"unlock:{e['id']}", "fields": ["*"]})
    return {"cases": len(content["cases"]), "functions": vectors, "shelf": len(content["shelf"]), "unlock": len(content["unlock"]), "changed": changed}


# ---- special dice (RULES_DELTA 2.5-e, v113 §7) ----------------------------------------------------------------------

def special_die_pip_ranks(cfg, permanent_dice):
    """v113 §7: every printed pip of the permanent dice, ranked by (count descending, pip descending). p1.1.7: a die has six
    faces of 1-6 or eight of 1-8. With no permanent die the ranking is [6] (A17)."""
    require(isinstance(permanent_dice, list) and len(permanent_dice) <= cfg["maxPermanentDice"], "at most 8 permanent dice")
    for die in permanent_dice:
        kind = {k["faceCount"]: name for name, k in KINDS.items()}.get(len(die))
        require(kind is not None and all(isinstance(p, int) and 1 <= p <= max_pip(kind) for p in die), "six pips 1-6 or eight pips 1-8 per die")
    counts = Counter(p for die in permanent_dice for p in die)
    if not counts:
        return {"ranks": [6], "counts": [{"pip": 6, "count": 0}]}
    ranked = sorted(counts, key=lambda p: (-counts[p], -p))
    return {"ranks": ranked, "counts": [{"pip": p, "count": counts[p]} for p in ranked]}


# ---- rolling (RULES_DELTA 2.3; P0_v0.5 "C34/C35的概率转移与量化") ----------------------------------------------------

def quantise(fractions_, units):
    """floor(p x units), the missing units one by one by remainder descending, face order ascending on a tie."""
    exact = [p * units for p in fractions_]
    out = [e.numerator // e.denominator for e in exact]
    missing = units - sum(out)
    order = sorted(range(len(exact)), key=lambda i: (-(exact[i] - out[i]), i))
    for i in order[:missing]:
        out[i] += 1
    require(sum(out) == units and all(v >= 0 for v in out), "probability units")
    return out


def exact_probabilities(cfg, faces, large, small, points):
    """2.3-a…e. Weight -> every texture -> I04 / I05 -> normalise -> move |points| percent points between the groups, exact
    fractions throughout. `points` > 0 moves from the other faces to the pips of C34 (4 and up), < 0 from the others to C35's
    (1-3); at most what the giving faces have; the receiving pips share it equally, faces of one pip by their probability."""
    kind = kind_of_die({"faces": faces})
    raw = []
    for f in faces:
        w = Fraction(f["weight"])
        for t in faces:
            if t["texture"] == "none":
                continue
            hit = opposite_face(t["faceId"]) == f["faceId"]
            w *= Fraction(cfg[t["texture"] + ("OppositeWeight100" if hit else "OtherWeight100")], 100)
        # 2.3-c: I04 looks at the largest pip of this die's kind; I05 at pip 1.
        if large and f["pip"] == max_pip(kind):
            w *= Fraction(cfg["temporaryPipBiasWeight100"], 100)
        if small and f["pip"] == 1:
            w *= Fraction(cfg["temporaryPipBiasWeight100"], 100)
        raw.append(w)
    total = sum(raw)
    p = [w / total for w in raw]
    if points:
        targets = set(card_params(cfg, "C34" if points > 0 else "C35")["targetPips"])
        into = [i for i, f in enumerate(faces) if f["pip"] in targets]
        out_of = [i for i in range(len(faces)) if i not in into]
        if into and out_of:
            donor = sum(p[i] for i in out_of)
            moved = min(Fraction(abs(points), 100), donor)
            pips = sorted({faces[i]["pip"] for i in into})
            new = list(p)
            for i in out_of:
                new[i] = p[i] * (donor - moved) / donor
            for v in pips:
                same = [i for i in into if faces[i]["pip"] == v]
                mass = sum(p[i] for i in same)
                for i in same:
                    new[i] = p[i] + moved / len(pips) * p[i] / mass
            p = new
    require(sum(p) == 1, "probabilities")
    return p


def probability(cfg, inp):
    require(set(inp) == {"faces", "largeBuff", "smallBuff", "c34Stars", "c35Stars"}, "probability input")
    faces = inp["faces"]
    kind = kind_of_die({"faces": faces})
    require([f["faceId"] for f in faces] == face_ids(kind), "faces in id order")
    require(all(1 <= f["pip"] <= max_pip(kind) and 1 <= f["weight"] <= cfg["maxFaceWeight"] for f in faces), "face pip / weight")
    points = (sum(card_params(cfg, "C34", s)["probabilityPointsPerSource"] for s in inp["c34Stars"])
              - sum(card_params(cfg, "C35", s)["probabilityPointsPerSource"] for s in inp["c35Stars"]))
    return {"units": quantise(exact_probabilities(cfg, faces, inp["largeBuff"], inp["smallBuff"], points), cfg["probabilityUnits"])}


# ---- new dice, prices, special dice, star pip, items (RULES_DELTA 2.3-c, 2.3-d, 2.4-b, 2.5) ---------------------------

def template_range(cfg, inp):
    """2.5-c: the pips a template of a kind can draw."""
    lo, hi = KINDS[inp["kind"]][{"random": "pipRange", "low": "lowRange", "high": "highRange"}[inp["templateId"]]]
    return {"minPip": lo, "maxPip": hi}


def die_quote(cfg, inp):
    """2.5-d: base 3, +1 for a high sum, a low sum, a repeated pip, one colour; at most 6. Each kind has its own thresholds."""
    faces, k, g = inp["faces"], KINDS[kind_of_die({"faces": inp["faces"]})], cfg["generation"]
    total = sum(f["pip"] for f in faces)
    repeat = max(Counter(f["pip"] for f in faces).values())
    colour = max(Counter(f["color"] for f in faces).values())
    premiums = {"highSum": g["highSumPremium"] if total >= k["highSumThreshold"] else 0, "smallSum": g["smallSumPremium"] if total <= k["smallSumThreshold"] else 0,
                "maxRepeat": g["maxRepeatPremium"] if repeat >= k["maxRepeatThreshold"] else 0,
                "sameColor": g["sameColorPremium"] if colour >= k["sameColorThreshold"] else 0}
    return {"kind": k["id"], "pipSum": total, "maxRepeat": repeat, "maxSameColor": colour, "premiums": premiums,
            "price": min(g["maxNewDieBasePrice"], g["newDieBasePrice"] + sum(premiums.values()))}


def new_die(cfg, inp):
    """2.5-a / 2.5-b: template ticket 0-99, then (only when the percentage is above 0) a kind ticket 1-100, then for each face
    in id order a pip ticket (index into the template's range) and a colour ticket 0-99 (below 40 = red)."""
    weights, percent = cfg["generation"]["newDieTemplateWeights"], inp["shopD8Percent"]
    require(0 <= inp["templateTicket"] < 100 and (inp["kindTicket"] is None) == (percent == 0), "tickets")
    template, left = None, inp["templateTicket"]
    for name in ("random", "low", "high"):
        if template is None:
            if left < weights[name]:
                template = name
            left -= weights[name]
    kind = "d8" if percent and inp["kindTicket"] <= percent else "d6"
    require(percent == 0 or 1 <= inp["kindTicket"] <= 100, "kind ticket")
    span = template_range(cfg, {"kind": kind, "templateId": template})
    require(len(inp["faceTickets"]) == KINDS[kind]["faceCount"], "one pair of tickets per face")
    faces = []
    for fid, (pip, colour) in zip(face_ids(kind), inp["faceTickets"]):
        require(0 <= pip <= span["maxPip"] - span["minPip"] and 0 <= colour < 100, "face ticket")
        faces.append({"faceId": fid, "pip": span["minPip"] + pip, "color": "red" if colour < cfg["generation"]["redFaceChancePercent"] else "blue",
                      "texture": "none", "gold": False, "weight": 1})
    return {"templateId": template, "kind": kind, "faces": faces, "price": die_quote(cfg, {"faces": faces})["price"],
            "randomDraws": 1 + (1 if percent else 0) + 2 * len(faces)}


SPECIAL_TEMPLATES = ("精铸骰", "朱红骰", "鎏金骰", "琉璃骰")


def special_dice(cfg, inp):
    """v113 §7 with 2.5-e. The k-th same-pip die (精铸, 朱红, 琉璃 in the order generated) takes the k-th ranked pip, the last
    one when there are fewer; 7 and 8 make it a d8, 1-6 a d6. 鎏金 stays the standard d6, all faces gold, and takes no rank."""
    ranks = special_die_pip_ranks(cfg, inp["permanentDice"])["ranks"]
    out, taken = [], 0
    for order in inp["dice"]:
        name = order["template"]
        require(name in SPECIAL_TEMPLATES, name)
        if name == "鎏金骰":
            faces, pip, rank = standard_faces("d6", weight=1), None, None
            kind = "d6"
            for f in faces:
                f["gold"], f["weight"] = True, 1 + cfg["gildedFaceWeightDelta"]
        else:
            taken += 1
            rank = min(taken, len(ranks))
            pip = ranks[rank - 1]
            kind = "d8" if pip > KINDS["d6"]["maxPip"] else "d6"
            faces = standard_faces(kind, weight=1)
            colours = order.get("colorTickets")
            require((colours is None) == (name == "朱红骰") and (colours is None or len(colours) == len(faces)), "colour tickets")
            for i, f in enumerate(faces):
                f["pip"] = pip
                f["color"] = "red" if colours is None or colours[i] < cfg["generation"]["redFaceChancePercent"] else "blue"
            if name == "精铸骰":
                left = list(range(len(faces)))
                for ticket in order["goldTickets"]:                      # first one of n faces, then one of the n - 1 left
                    f = faces[left.pop(ticket)]
                    f["gold"], f["weight"] = True, f["weight"] + cfg["gildedFaceWeightDelta"]
        out.append({"template": name, "rank": rank, "pip": pip, "kind": kind, "glass": name == "琉璃骰", "faces": faces})
    return {"ranks": ranks, "dice": out}


def star_pip(cfg, inp):
    """2.4-b: one of 1…the largest pip among the kinds held when the stage starts; ticket = NextIndex(that number)."""
    top = max(max_pip(k) for k in inp["heldDieKinds"])
    require(0 <= inp["ticket"] < top, "star ticket")
    return {"candidates": top, "starPip": inp["ticket"] + 1}


def remote_pip(cfg, inp):
    """2.3-d: I03 may name 1…the largest pip of the die it is used on."""
    return {"legal": 1 <= inp["pip"] <= max_pip(inp["kind"])}


def large_pip_item(cfg, inp):
    """2.3-c: I04 is usable when a pool die has a face with the largest pip of its own kind and the pool can still be rolled."""
    faces = [any(p == max_pip({6: "d6", 8: "d8"}[len(d)]) for p in d) for d in inp["poolDice"]]
    return {"legal": bool(inp["canRoll"]) and any(faces)}


# ---- changing faces (RULES_DELTA 2.2, v10 5.3, v111 6 and 7) ----------------------------------------------------------

FACE_FIELDS = ("pip", "color", "texture", "gold", "weight")
UPGRADES = ("U03", "U04", "U06", "U08", "U09")


def upgrade_legal(face, kind, upgrade):
    """2.2-a: a face at its kind's largest pip is not a target of U08."""
    return {"U03": face["color"] != "red", "U04": face["color"] != "blue", "U06": not face["gold"],
            "U08": face["pip"] < max_pip(kind), "U09": face["pip"] > 1}[upgrade]


def gild(cfg, face):
    if not face["gold"]:
        face["gold"] = True
        face["weight"] = min(cfg["maxFaceWeight"], face["weight"] + cfg["gildedFaceWeightDelta"])


def apply_upgrade(cfg, face, kind, upgrade):
    require(upgrade_legal(face, kind, upgrade), "illegal upgrade")
    if upgrade in ("U03", "U04"):
        face["color"] = "red" if upgrade == "U03" else "blue"
    elif upgrade == "U06":
        gild(cfg, face)
    else:
        face["pip"] += 1 if upgrade == "U08" else -1


def face_upgrade(cfg, inp):
    """U08 / U09 on one or two faces of a die (both must be legal, v111 7.1); U11 copies pip and colour to the opposite face
    (2.1-b, 2.2-e) and is legal when that changes something."""
    faces = copy.deepcopy(inp["faces"])
    kind, by_id = kind_of_die({"faces": faces}), {f["faceId"]: f for f in faces}
    targets = inp["targetFaceIds"]
    if inp["upgradeId"] == "U11":
        require(len(targets) == 1, "U11 takes one face")
        src, dst = by_id[targets[0]], by_id[opposite_face(targets[0])]
        legal = (src["pip"], src["color"]) != (dst["pip"], dst["color"])
        if legal:
            dst["pip"], dst["color"] = src["pip"], src["color"]
    else:
        legal = all(upgrade_legal(by_id[t], kind, inp["upgradeId"]) for t in targets)
        if legal:
            for t in sorted(targets):
                apply_upgrade(cfg, by_id[t], kind, inp["upgradeId"])
    return {"legal": legal, "faces": faces}


def snapshot_of(cfg, inp):
    """A plain first / later submission around the dice and cards of an afterScore vector."""
    strip = lambda f: {k: f[k] for k in ("faceId", "pip", "color", "texture", "gold")}  # noqa: E731
    dice = [{"dieId": d["dieId"], "faceId": d["faceId"], "pip": next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]), "glass": d["glass"],
             "lifetime": d["lifetime"], "faces": [strip(f) for f in d["faces"]],
             "upFaceWeight": next(f["weight"] for f in d["faces"] if f["faceId"] == d["faceId"])} for d in inp["dice"]]
    pool = [{"dieId": d["dieId"], "faceId": d["faceId"], **{k: next(f[k] for f in d["faces"] if f["faceId"] == d["faceId"]) for k in ("pip", "color")}}
            for d in inp["pool"]]
    cards = [{"instanceId": c["instanceId"], "definitionId": c["definitionId"], "enchantmentId": "none", "growth": 0, "growthCatchup": 0,
              "turnoverUnits2": 3, "activeColor": "", "starPip": 0, "star": c["star"], "enchantmentIds": []} for c in inp["controllers"]]
    ordinal = inp["submissionOrdinal"]
    return {"dice": dice, "pool": pool, "capacity": max(cfg["initialSubmitCapacity"], len(dice)), "rollsRemaining": 0, "rollsUsed": 3,
            "submissionsRemainingBefore": 3 - ordinal, "permanentDiceCount": sum(1 for d in dice if d["lifetime"] == LIFETIME_PERMANENT) + len(pool),
            "submissionOrdinal": ordinal, "wallet": 0, "redWave": False, "blueWave": False, "previousPrimary": "scatter" if ordinal else "",
            "controllers": cards, "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "normal", "modifierId": "",
            "disabledControllerIds": [], "stageHandsUsed": [], "inventoryCount": 0, "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0,
            "stageScoreBefore": "0", "stageTarget": "300", "bindings": None, "debug": False, "trait": None}


def mapped_face(old_face, old_up, new_up):
    """2.2-c, last item: after a cross-kind copy a change aimed at an old face goes to the face that is up / its opposite /
    the face of the same number; None = it falls through (no such face, or it is one of the first two)."""
    if old_face == old_up:
        return new_up
    if old_face == opposite_face(old_up):
        return opposite_face(new_up)
    kind, number = kind_of_face(new_up), int(old_face[1:])
    if number > KINDS[kind]["faceCount"] or face_id(kind, number) in (new_up, opposite_face(new_up)):
        return None
    return face_id(kind, number)


def after_score(cfg, inp):
    """What one valid submission does to the dice: C07 -> C26 -> C36 / C37 net -> C15 -> C38 -> the listed face changes in card
    order (v111 6.1). Caps read the die as it is when the change is executed. A face counts as rewritten once per source when
    any of its five permanent properties really changed; a cross-kind copy rewrites every new face (2.2-c). Temporary dice
    do not count."""
    plan = score(snapshot_of(cfg, inp), cfg)[0]["afterScorePlan"]
    dice, pool = copy.deepcopy(inp["dice"]), copy.deepcopy(inp["pool"])
    everything = {d["dieId"]: d for d in dice + pool}
    stars = {c["instanceId"]: c["star"] for c in inp["controllers"]}
    counted = Counter()
    rewritten = {d["dieId"]: set() for d in dice + pool}
    dropped, moved = [], {}
    freeze = lambda: {i: {f["faceId"]: tuple(f[k] for k in FACE_FIELDS) for f in d["faces"]} for i, d in everything.items()}  # noqa: E731
    face_of = lambda d, fid: next(f for f in d["faces"] if f["faceId"] == fid)  # noqa: E731

    def settle(before, owners_of, whole=()):
        """Compare with `before`; every changed face of a permanent die counts once for each owner acting on it."""
        after = freeze()
        for die_id, faces in after.items():
            if everything[die_id]["lifetime"] != LIFETIME_PERMANENT:
                continue
            for fid, value in faces.items():
                if die_id in whole or before[die_id].get(fid) != value:
                    rewritten[die_id].add(fid)
                    for owner in owners_of(die_id):
                        counted[owner] += 1

    owners = lambda *cards: [b["stateOwnerId"] for b in plan["cultivationSourceBindings"] if b["abilityId"] in cards]  # noqa: E731
    if plan["copyFirstToIndices"]:
        before, whole, source = freeze(), set(), copy.deepcopy(dice[0])
        for i in plan["copyFirstToIndices"]:
            d = dice[i]
            if kind_of_die(d) == kind_of_die(source):
                for f, g in zip(d["faces"], source["faces"]):
                    f.update({k: g[k] for k in FACE_FIELDS})
            else:
                moved[d["dieId"]] = (d["faceId"], source["faceId"])
                d["faces"], d["faceId"] = copy.deepcopy(source["faces"]), source["faceId"]
                rewritten[d["dieId"]] = set()
                whole.add(d["dieId"])
            d["glass"] = source["glass"]
        settle(before, lambda die_id: owners("C07"), whole)
    if plan["dyeAllFacesRedIndices"]:
        before = freeze()
        for i in plan["dyeAllFacesRedIndices"]:
            for f in dice[i]["faces"]:
                f["color"] = "red"
        settle(before, lambda die_id: owners("C26"))
    if any(plan["pipDeltaByDie"]):
        before = freeze()
        for d, delta in zip(dice, plan["pipDeltaByDie"]):
            f = face_of(d, d["faceId"])
            f["pip"] = max(1, min(max_pip(kind_of_die(d)), f["pip"] + delta))
        index = {d["dieId"]: i for i, d in enumerate(dice)}
        settle(before, lambda die_id: [o for o in owners("C36", "C37") if die_id in index and (stars[o] == 2 or index[die_id] < 3)])
    for key, card, colour in (("redSpreadIndices", "C15", "red"), ("blueSpreadIndices", "C38", "blue")):
        if plan[key]:
            before = freeze()
            for i in plan[key]:
                face_of(dice[i], dice[i]["faceId"])["color"] = colour
            settle(before, lambda die_id, card=card: owners(card))
    emitters = []
    for c in plan["faceChanges"]:
        if c["emitterId"] not in emitters:
            emitters.append(c["emitterId"])
    for emitter in emitters:
        before = freeze()
        group = [c for c in plan["faceChanges"] if c["emitterId"] == emitter]
        for c in group:
            d = everything[c["dieId"]]
            fid = c["faceId"] if c["dieId"] not in moved else mapped_face(c["faceId"], *moved[c["dieId"]])
            if fid is None:
                dropped.append({k: c[k] for k in ("sourceId", "dieId", "faceId", "kind", "amount", "text")})
                continue
            f, top = face_of(d, fid), max_pip(kind_of_die(d))
            if c["kind"] == "pipSet":
                # 2.2-c, A16: on a die C07 has just turned, C127 writes the source's own pip, held to the new kind only.
                f["pip"] = min(top, face_of(inp["dice"][0], inp["dice"][0]["faceId"])["pip"] if c["sourceId"] == "C127" and c["dieId"] in moved else c["amount"])
            elif c["kind"] == "pipDelta" and c["amount"] > 0:
                f["pip"] = min(top, f["pip"] + c["amount"])
            elif c["kind"] == "pipDelta":                                # only C123 lowers a face here; it stops at 3 (v111 6.1)
                f["pip"] = max(card_params(cfg, "C123")["highPipFloor"], f["pip"] + c["amount"]) if f["pip"] > 3 else f["pip"]
            elif c["kind"] == "color":
                f["color"] = c["text"]
            elif c["kind"] == "texture":
                f["texture"] = c["text"]
            elif c["kind"] == "gold":
                if c["amount"]:
                    gild(cfg, f)
                else:
                    f["gold"] = False
            elif c["kind"] == "weightDelta":
                f["weight"] = min(cfg["maxFaceWeight"], f["weight"] + c["amount"])
            elif c["kind"] == "weightSet":
                f["weight"] = c["amount"]
            else:
                raise ValueError(c["kind"])
        settle(before, lambda die_id, o=group[0]["stateOwnerId"]: [o])
    cap = cfg["cultivationFacesPerSaleBonus"] * cfg["cultivationMaxSaleBonus"]
    return {"dice": [dict(d, kind=kind_of_die(d)) for d in dice], "pool": [dict(d, kind=kind_of_die(d)) for d in pool],
            "rewrittenFaces": [{"dieId": i, "faceIds": sorted(v)} for i, v in rewritten.items() if v], "droppedChanges": dropped,
            "cultivationFacesChanged": [{"instanceId": c["instanceId"], "before": c["cultivationFacesChanged"],
                                         "after": min(cap, c["cultivationFacesChanged"] + counted[c["instanceId"]])} for c in inp["controllers"]]}


def stage_end_faces(cfg, inp):
    """v111 6.1 C120 / C121 with 2.2-a: first every C120, then every C121; each source changes, on every permanent die, the
    three smallest / largest faces that can still change (a tie to the lower face id) by +1 / -1; a diamond does it 4 times,
    choosing again each time."""
    dice, steps = copy.deepcopy(inp["dice"]), []
    for card in ("C120", "C121"):
        for source in (s for s in inp["sources"] if s["definitionId"] == card):
            p = card_params(cfg, card, source["star"])
            for _ in range(p.get("passes", 1)):
                for d in dice:
                    top = max_pip(kind_of_die(d))
                    free = [f for f in d["faces"] if (f["pip"] < top if p["delta"] > 0 else f["pip"] > 1)]
                    free.sort(key=lambda f: (f["pip"] if p["delta"] > 0 else -f["pip"], f["faceId"]))
                    chosen = sorted(f["faceId"] for f in free[:p["facesPerDie"]])
                    for f in d["faces"]:
                        if f["faceId"] in chosen:
                            f["pip"] += p["delta"]
                    steps.append({"instanceId": source["instanceId"], "dieId": d["dieId"], "faceIds": chosen})
    return {"dice": dice, "steps": steps}


def random_upgrades(cfg, inp):
    """v111 6.1 C115 with 2.2-a, one one-star source: up to 3 different faces. Each step lists, by die then face id, the faces
    this source has not changed and that have a legal upgrade, takes one by ticket, then one of its legal upgrades (by id) by
    ticket. No candidate left: it stops without a draw."""
    dice, done, steps = copy.deepcopy(inp["dice"]), set(), []
    allowed = card_params(cfg, "C115")["upgradeIds"]
    require(len(inp["tickets"]) <= card_params(cfg, "C115")["facesPerStage"], "at most 3 steps")
    for face_ticket, upgrade_ticket in inp["tickets"]:
        found = [(d, f) for d in dice for f in d["faces"]
                 if (d["dieId"], f["faceId"]) not in done and any(upgrade_legal(f, kind_of_die(d), u) for u in allowed)]
        d, f = found[face_ticket]
        legal = [u for u in sorted(allowed) if upgrade_legal(f, kind_of_die(d), u)]
        apply_upgrade(cfg, f, kind_of_die(d), legal[upgrade_ticket])
        done.add((d["dieId"], f["faceId"]))
        steps.append({"faceCandidates": len(found), "dieId": d["dieId"], "faceId": f["faceId"], "legalUpgradeIds": legal, "upgradeId": legal[upgrade_ticket]})
    return {"dice": dice, "steps": steps}


def trait_growth(cfg, inp):
    """3-e: a run of submissions. Each is scored with the growth from before it; the trait then grows once if it triggered."""
    p, growth, steps = card_params(cfg, inp["definitionId"]), inp["growth"], []
    require(inp["definitionId"] in GROWING_TRAITS, "only C81 and C83 grow")
    for pips in inp["hands"]:
        fired = len(set(pips)) == len(pips) if inp["definitionId"] == "C81" else longest_run(pips) >= cfg["minStraightLength"]
        reading = p["growthStart"] + (growth // 2 if inp["growthHalf"] else growth)
        growth += p["growthEvent"] if fired else 0
        steps.append({"triggered": fired, "handMultAdd100": reading if fired else 0, "growthAfter": growth})
    return {"steps": steps}


PURE = OrderedDict((
    ("templateRange", template_range), ("newDie", new_die), ("dieQuote", die_quote), ("specialDice", special_dice), ("starPip", star_pip),
    ("remotePip", remote_pip), ("largePipItem", large_pip_item), ("faceUpgrade", face_upgrade), ("afterScore", after_score),
    ("stageEndFaces", stage_end_faces), ("randomUpgrades", random_upgrades), ("traitGrowth", trait_growth)))
PURE_PREFIX = {"templateRange": "TR", "newDie": "ND", "dieQuote": "DQ", "specialDice": "SD", "starPip": "SP", "remotePip": "RP", "largePipItem": "LP",
               "faceUpgrade": "FU", "afterScore": "AS", "stageEndFaces": "SE", "randomUpgrades": "RU", "traitGrowth": "TG"}
FUNCTION_NOTES = {
    "通用": "每条：id、description、rules（规则编号）、tags、handChecked（true = 期望值里有写死的手算值并已核对）、input、expected，依赖后来定下的读法的另有 readings。"
          "骰子 dice[]：dieId、faceId（现在朝上的面）、lifetime、glass、faces[]（faceId、pip、color、texture、gold、weight），按骰子先后序号排列。票都是抽到的下标，从 0 起（种类票例外：1–100）。",
    "templateRange": "2.5-c。input kind（d6 / d8）、templateId（random / low / high）；expected 点数范围 minPip–maxPip。",
    "newDie": "2.5-a、2.5-b，商店加入骰子与招兵买马 C116 同一套。input shopD8Percent、templateTicket（0–99）、kindTicket（1–100；百分比为 0 时不抽，写 null）、"
              "faceTickets（按面编号，每面 [点数票, 颜色票 0–99]，点数票是模板范围里的下标）；expected templateId、kind、faces、price（未打折的报价）、randomDraws（一共抽几次随机数）。",
    "dieQuote": "2.5-d。input faces（faceId、pip、color）；expected kind、pipSum、maxRepeat、maxSameColor、premiums（四项各加多少）、price（基础 3，最高 6）。",
    "specialDice": "2.5-e 与 v113 §7。input permanentDice（每颗永久骰各面印的点数，按面编号）、dice[]（按生成顺序：template，colorTickets 每面一张颜色票，朱红骰与鎏金骰没有；"
                   "精铸骰的 goldTickets 两张：第一张在全部面里选，第二张在剩下的面里选，都按面编号）；expected ranks（点数名次）、dice[]（rank 取的名次、pip、kind、glass、faces 含权重）。",
    "starPip": "2.4-b。input heldDieKinds（开始一关时持有的骰子种类）、ticket；expected candidates（NextIndex 的参数）、starPip。",
    "remotePip": "2.3-d 遥控骰子 I03。input kind、pip；expected legal。",
    "largePipItem": "2.3-c 大数多来 I04 的使用条件。input poolDice（骰池里没锁定的骰子，各面点数）、canRoll（还能不能掷）；expected legal。",
    "faceUpgrade": "2.2-a、2.2-e。input upgradeId（U08 精雕、U09 削点、U11 镜像）、faces、targetFaceIds（U08 / U09 一或两面，U11 是来源面）；expected legal、faces（不合法时原样）。",
    "afterScore": "2.2 的提交后改面。input dice（提交骰）、pool（留池骰）、controllers（instanceId、definitionId、star、cultivationFacesChanged）、submissionOrdinal（0 = 本关第一次）；没有首领、特性、道具。"
                  "expected dice / pool（执行完整个计划之后，kind 是种类，faceId 是当前面）、rewrittenFaces（这次带上养成标记的永久骰面）、droppedChanges（跨种类复制后落空的改面，写计划里的旧面号）、"
                  "cultivationFacesChanged（每张卡的养成计数，上限 24）。",
    "stageEndFaces": "2.2-a 关末的 C120、C121。input dice（永久骰）、sources（按卡牌顺序）；expected dice、steps（逐来源、逐遍、逐骰改了哪些面）。",
    "randomUpgrades": "2.2-a 关末的 C115（一个一星来源）。input dice、tickets（每步 [面票, 改造票]）；expected steps（候选面数、抽到的面、它的合法改造、抽到的改造）、dice。",
    "traitGrowth": "3-e、3-f。input definitionId（C81 / C83）、growth（开始时）、growthHalf（成长减半的首领）、hands（依次提交的有效点数）；expected steps：triggered、handMultAdd100"
                   "（这一手计入牌型倍率的读数，未触发为 0）、growthAfter。",
}


# ---- building snapshots ---------------------------------------------------------------------------------------------

COLORS = {"r": "red", "b": "blue"}
INPUT_KEYS = base.INPUT_KEYS | {"trait"}


def die_of(token):
    """'E7b:gold' -> one die. [E]pip[color]: E = a d8; without a colour the standard one. The face that is up is the standard
    face of that number. Flags: smooth, rough, gold, glass, mono (every face this colour), same (every face this pip), temp,
    short (no face data), up=K (face number K is up), p=… (printed pips of all faces), c=… (colours of all faces), g=… (numbers
    of gold faces), w=N (weight of the face that is up)."""
    head, *flags = token.split(":")
    kind = "d8" if head[0] == "E" else "d6"
    head = head.lstrip("E")
    pip = int(head[0])
    opts = dict(f.split("=", 1) if "=" in f else (f, True) for f in flags)
    require(set(opts) <= {"smooth", "rough", "gold", "glass", "mono", "same", "temp", "short", "up", "p", "c", "g", "w"}, token)
    faces = standard_faces(kind)
    if "same" in opts:
        opts["p"] = str(pip) * len(faces)
    for f, v in zip(faces, opts.get("p", "")):
        f["pip"] = int(v)
    for f, v in zip(faces, opts.get("c", "")):
        f["color"] = COLORS[v]
    up = faces[int(opts.get("up", pip)) - 1]
    up["pip"] = pip
    if len(head) > 1:
        up["color"] = COLORS[head[1]]
    if "mono" in opts:
        for f in faces:
            f["color"] = up["color"]
    for t in ("smooth", "rough"):
        if t in opts:
            up["texture"] = t
    if "gold" in opts:
        up["gold"] = True
    for k in opts.get("g", ""):
        faces[int(k) - 1]["gold"] = True
    return {"kind": kind, "faceId": up["faceId"], "pip": pip, "color": up["color"], "gold": up["gold"], "glass": "glass" in opts,
            "temp": "temp" in opts, "short": "short" in opts, "faces": faces, "weight": int(opts["w"]) if "w" in opts else None}


def dice_of(text):
    return [die_of(t) for t in text.split()]


def cards_of(text):
    """'C46:d:e=base10+mult2 C08:g=60' -> instances. d = diamond; e= enchantments; g= growth; k= catch-up; s= star pip; red / blue."""
    out = []
    for i, token in enumerate(text.split()):
        head, *mods = token.split(":")
        e = {"instanceId": f"ctl_{i + 1:02d}", "definitionId": head, "enchantmentId": "none", "growth": 0, "growthCatchup": 0,
             "turnoverUnits2": 3, "activeColor": "", "starPip": 0, "star": 1, "enchantmentIds": []}
        for m in mods:
            if m == "d": e["star"] = 2
            elif m[:2] == "g=": e["growth"] = int(m[2:])
            elif m[:2] == "k=": e["growthCatchup"] = int(m[2:])
            elif m[:2] == "s=": e["starPip"] = int(m[2:])
            elif m[:2] == "e=": e["enchantmentIds"] = m[2:].split("+")
            elif m in ("red", "blue"): e["activeColor"] = m
            else: raise ValueError(token)
        e["enchantmentId"] = e["enchantmentIds"][0] if e["enchantmentIds"] else "none"
        out.append(e)
    return out


def trait_of(text):
    if not text:
        return None
    card, _, growth = text.partition(":g=")
    return {"definitionId": card, "growth": int(growth or 0)}


def snapshot(cfg, d, c="", t="", p="", cap=None, rr=0, ordinal=0, perm=None, wallet=0, wave=False, bwave=False, prev=None, lv=None, clv=None,
             rnd=(), kind=None, mod="", pick=None, used=None, inv=0, slots=None, item=0, before="0", target="300", bind=None, case_id="?"):
    d = dice_of(d) if isinstance(d, str) else d
    pool = dice_of(p) if isinstance(p, str) else p
    controllers = cards_of(c) if isinstance(c, str) else c
    trait = trait_of(t) if isinstance(t, str) else t
    disabled = []
    if "DisableRandomPerHand" in base.effects_of(cfg, mod) and controllers:
        disabled = base.hand_disable_candidates([{"instanceId": x["instanceId"], "alive": True} for x in controllers], [], True, pick)["handDisabledIds"]
    rolls, chances, auto_cap = stage_budgets(cfg, controllers, bind, mod, set(disabled), set())
    if prev is None:
        prev = "" if ordinal == 0 else "scatter"
    if used is None:
        used = [] if ordinal == 0 or prev in ("", "scatter") else [prev]
    owners = [x["instanceId"] for x in controllers if x["definitionId"] == "C53" and x["instanceId"] not in disabled]
    require(len(rnd) == len(owners), f"{case_id}: one C53 position per real enabled C53")
    table53 = card_params(cfg, "C53")["factorUnits2"]
    _, first_slots, most_slots = SET_OF_TRAIT[trait["definitionId"] if trait else None]
    out = []
    for i, x in enumerate(d):
        entry = {"dieId": f"D{i + 1:03d}", "faceId": x["faceId"], "pip": x["pip"], "glass": x["glass"],
                 "lifetime": LIFETIME_TEMPORARY if x["temp"] else LIFETIME_PERMANENT, "faces": [] if x["short"] else x["faces"]}
        if x["short"]:
            entry.update({"color": x["color"], "gold": x["gold"], "faceId": face_id(x["kind"], 1)})
        elif x["weight"] is not None:
            entry["upFaceWeight"] = x["weight"]
        out.append(entry)
    inp = {
        "dice": out,
        "pool": [{"dieId": f"D{len(d) + i + 1:03d}", "faceId": x["faceId"], "pip": x["pip"], "color": x["color"]} for i, x in enumerate(pool)],
        "capacity": max(auto_cap, len(d)) if cap is None else cap, "rollsRemaining": rr, "rollsUsed": rolls - rr,
        "submissionsRemainingBefore": chances - ordinal,
        "permanentDiceCount": min(len(d) + len(pool) - sum(1 for x in d if x["temp"]), cfg["maxPermanentDice"]) if perm is None else perm,
        "submissionOrdinal": ordinal, "wallet": wallet, "redWave": wave, "blueWave": bwave, "previousPrimary": prev, "controllers": controllers,
        "handLevels": [{"handId": k, "level": v} for k, v in (lv or {}).items()],
        "colorLevels": [{"handId": k, "level": v} for k, v in (clv or {}).items()],
        "randomChoices": [{"ownerInstanceId": o, "units2": table53[k], "ticket": k, "position": k} for o, k in zip(owners, rnd)],
        "stageKind": kind or ("boss" if mod else "normal"), "modifierId": mod, "disabledControllerIds": disabled, "stageHandsUsed": list(used),
        "inventoryCount": inv,
        "ordinaryControllerSlots": max(first_slots, min(most_slots, occupied_slots(cfg, controllers))) if slots is None else slots,
        "scoreItemMultiplier": item, "stageScoreBefore": before, "stageTarget": target, "bindings": bind, "debug": False, "trait": trait,
    }
    validate(cfg, case_id, inp)
    return inp


def validate(cfg, case_id, inp):
    """A legal p1.1.7 snapshot for the scorer: the p1.1.6 conditions, the dice kinds of 2.1 and the trait of section 3. 7-c's
    "only the oct set has d8 dice" is not required here (fieldNotes, formality)."""
    def need(cond, why):
        require(cond, f"{case_id}: illegal case: {why}")

    definitions = {c["id"]: c for c in cfg["controllers"]}
    unique, non_submit = set(cfg["shop"]["uniqueControllerIds"]), set(cfg["enchantRules"]["nonSubmitControllerIds"])
    hand_ids, color_ids = {h["id"] for h in cfg["handDefinitions"]}, {c["id"] for c in cfg["colorDefinitions"]}
    need(set(inp) == INPUT_KEYS and inp["debug"] is False, "input fields")
    dice, pool, ctl = inp["dice"], inp["pool"], inp["controllers"]
    n = len(dice)
    need(1 <= n <= inp["capacity"] <= cfg["maxSubmitCapacity"], "dice count / capacity")
    ids_ = [d["dieId"] for d in dice + pool]
    need(len(ids_) == len(set(ids_)), "die ids")
    for d in dice:
        kind = kind_of_die(d)
        need(1 <= d["pip"] <= max_pip(kind) and d["lifetime"] in (LIFETIME_PERMANENT, LIFETIME_TEMPORARY), "die pip / lifetime")
        if d["faces"]:
            need(set(d) - {"upFaceWeight"} == {"dieId", "faceId", "pip", "glass", "lifetime", "faces"}, "die fields")
            need([f["faceId"] for f in d["faces"]] == face_ids(kind), "faces in id order")
            need(all(set(f) == {"faceId", "pip", "color", "texture", "gold"} and 1 <= f["pip"] <= max_pip(kind) and f["color"] in ("red", "blue")
                     and f["texture"] in ("none", "smooth", "rough") for f in d["faces"]), "face data")
            need(d["pip"] == next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]), "the pip is the one of the face that is up")
            need(1 <= d.get("upFaceWeight", 1) <= cfg["maxFaceWeight"], "upFaceWeight")
        else:
            need(set(d) == {"dieId", "faceId", "pip", "glass", "lifetime", "faces", "color", "gold"}, "shorthand die fields")
        need(d["lifetime"] == LIFETIME_PERMANENT or kind == "d6", "temporary dice are d6 (2.5-f)")
    for d in pool:
        need(set(d) == {"dieId", "faceId", "pip", "color"} and 1 <= d["pip"] <= max_pip(kind_of_die(d)), "pool die")
    any_d8 = any(kind_of_die(d) == "d8" for d in dice + pool)
    trait = inp["trait"]
    trait_card = trait["definitionId"] if trait else None
    if trait:
        growing = trait_card in GROWING_TRAITS
        need(trait_card in TRAIT_CARDS and isinstance(trait["growth"], int) and trait["growth"] >= 0, "trait")
        need(trait["growth"] % definitions[trait_card]["parameters"]["growthEvent"] == 0 if growing else trait["growth"] == 0, "trait growth step (7-c)")
        need(all(c["definitionId"] != trait_card for c in ctl), "a card with the name of the trait never appears (3-d)")
    need(len(ctl) <= cfg["maxControllerInstances"] and len({c["instanceId"] for c in ctl}) == len(ctl), "controllers")
    for c in ctl:
        d = c["definitionId"]
        need(d in definitions and d not in REMOVED and star_of(c) in STARS and c["instanceId"] != TRAIT_ID, f"controller {d}")
        ench = enchants_of(c)
        need(len(set(ench)) == len(ench) and set(ench) <= set(base.ENCHANT_IDS) and c["enchantmentId"] == (ench[0] if ench else "none"), "enchantments")
        need(not ({"base10", "mult2"} & set(ench) and d in non_submit), "score enchant on a non-scoring card")
        need(c["growthCatchup"] == 0 or d in GROWTH, "catch-up")
        need(c["growth"] == 0 or d in GROWTH or d in NEW_GROWTH or (d == "C141" and c["growth"] < 4), "growth")
        need(c["activeColor"] in (("red", "blue") if d == "C45" else ("",)), "activeColor")
        # 2.4-b: 1-6 with d6 dice only, 1-8 as soon as one d8 is held.
        need(c["starPip"] in (range(1, 9 if any_d8 else 7) if d == "C137" else (0,)), "starPip")
    held = Counter(c["definitionId"] for c in ctl)
    singles = Counter(c["definitionId"] for c in ctl if star_of(c) == 1 and c["definitionId"] not in unique)
    need(all(held[d] <= 1 for d in unique) and max(singles.values(), default=0) <= 2, "copies of a card in a formal game")
    need(inp["bindings"] is None or set(inp["bindings"]) == {c["instanceId"] for c in ctl if c["definitionId"] == "C41"}, "bindings")
    modifier = modifier_of(cfg, inp["modifierId"])
    fx = set(modifier["effects"]) if modifier else set()
    need(inp["stageKind"] in ("normal", "pressure", "boss") and (modifier is None or inp["stageKind"] == "boss"), "stageKind")
    disabled = inp["disabledControllerIds"]
    need(set(disabled) <= {c["instanceId"] for c in ctl}, "3-f: the trait is never disabled")
    need(len(disabled) == (min(modifier["amount"], len(ctl)) if "DisableRandomPerHand" in fx else 0), "disabled cards")
    need(not (inp["redWave"] and inp["blueWave"]) and inp["scoreItemMultiplier"] in (0, 2), "items")
    need("NoItems" not in fx or not (inp["redWave"] or inp["blueWave"] or inp["scoreItemMultiplier"]), "B02 allows no items")
    need(inp["previousPrimary"] in ({""} | hand_ids | {"scatter"}) and set(inp["stageHandsUsed"]) <= hand_ids, "hands used")
    need(all(e["handId"] in hand_ids and 1 <= e["level"] <= cfg["maxHandLevel"] for e in inp["handLevels"])
         and all(e["handId"] in color_ids and 1 <= e["level"] <= cfg["maxColorLevel"] for e in inp["colorLevels"]), "levels")
    rolls, chances, capacity = stage_budgets(cfg, ctl, inp["bindings"], inp["modifierId"], set(disabled), set())
    ordinal = inp["submissionOrdinal"]
    need(inp["capacity"] >= capacity and inp["rollsUsed"] >= 1 and inp["rollsRemaining"] >= 0 and inp["rollsUsed"] + inp["rollsRemaining"] == rolls, "budgets")
    need(inp["submissionsRemainingBefore"] >= 1 and ordinal == chances - inp["submissionsRemainingBefore"] and len(inp["stageHandsUsed"]) <= ordinal, "submissions")
    need(ordinal == 0 or inp["previousPrimary"] == "scatter" or inp["previousPrimary"] in inp["stageHandsUsed"], "previous primary")
    temporary = n + len(pool) - inp["permanentDiceCount"]
    submitted_temporary = sum(1 for d in dice if d["lifetime"] == LIFETIME_TEMPORARY)
    need(0 <= inp["permanentDiceCount"] <= cfg["maxPermanentDice"] and n + len(pool) <= cfg["maxActiveDice"], "dice totals")
    need(submitted_temporary <= temporary <= submitted_temporary + len(pool) and temporary <= cfg["maxTemporaryDice"], "temporary dice")
    live = [c["definitionId"] for c in ctl if c["instanceId"] not in disabled]
    need("C131" not in live or inp["stageKind"] != "boss", "C131 is gone in a boss stage")
    need("C136" not in live or temporary >= 1, "C136 gives a temporary die")
    need(0 <= inp["inventoryCount"] <= cfg["maxConsumableSlots"] and inp["wallet"] >= 0, "inventory / wallet")
    _, _, most_slots = SET_OF_TRAIT[trait_card]
    need(occupied_slots(cfg, ctl) <= inp["ordinaryControllerSlots"] <= most_slots and inp["ordinaryControllerSlots"] >= SET_OF_TRAIT[trait_card][1], "slots")


def automatic_readings(inp, expected):
    """O-01: C127 brings a 7 or an 8 to a d6."""
    kinds = {d["dieId"]: kind_of_die(d) for d in inp["dice"] + inp["pool"]}
    first = inp["dice"][0]
    shown = next((f["pip"] for f in first["faces"] if f["faceId"] == first["faceId"]), first["pip"])
    if any(c["sourceId"] == "C127" and c["kind"] == "pipSet" and shown > max_pip(kinds[c["dieId"]]) for c in expected["afterScorePlan"]["faceChanges"]):
        return ["O-01"]
    return []


def automatic_tags(inp):
    submitted, every = {kind_of_die(d) for d in inp["dice"]}, {kind_of_die(d) for d in inp["dice"] + inp["pool"]}
    return (["mixed"] if len(submitted) == 2 else []) + (["mixed-pool"] if len(every) == 2 else []) + (["d8"] if "d8" in every else [])


class Rng:
    """SplitMix64, written out so the random samples do not depend on the Python version."""
    MASK = (1 << 64) - 1

    def __init__(self, seed):
        self.state = seed & self.MASK

    def next(self):
        self.state = (self.state + 0x9E3779B97F4A7C15) & self.MASK
        z = self.state
        z = ((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9) & self.MASK
        z = ((z ^ (z >> 27)) * 0x94D049BB133111EB) & self.MASK
        return z ^ (z >> 31)

    def below(self, n):
        return (self.next() >> 11) % n

    def percent(self, p):
        return self.below(100) < p

    def pick(self, items):
        return items[self.below(len(items))]

    def sample(self, items, k):
        items, out = list(items), []
        for _ in range(k):
            out.append(items.pop(self.below(len(items))))
        return out


def random_faces(rng, kind):
    faces = standard_faces(kind)
    if rng.percent(35):
        for f in rng.sample(faces, 1 + rng.below(3)):
            f["pip"] = 1 + rng.below(max_pip(kind))
    if rng.percent(25):
        for f in rng.sample(faces, 1 + rng.below(3)):
            f["color"] = rng.pick(("red", "blue"))
    if rng.percent(20):
        for f in rng.sample(faces, 1 + rng.below(2)):
            f["texture"] = rng.pick(("smooth", "rough"))
    if rng.percent(30):
        for f in rng.sample(faces, 1 + rng.below(3)):
            f["gold"] = True
    if rng.percent(8):
        colour = rng.pick(("red", "blue"))
        for f in faces:
            f["color"] = colour
    if rng.percent(8):
        pip = 1 + rng.below(max_pip(kind))
        for f in faces:
            f["pip"] = pip
    return faces


def random_snapshot(cfg, rng, case_id):
    """One random legal snapshot: dice kinds, pips, cards, trait, boss modifier and the rest of the hand state."""
    mode = rng.below(100)                                               # 15% d6 only, 30% d8 only, 55% mixed
    kind_draw = lambda: "d6" if mode < 15 else "d8" if mode < 45 else rng.pick(("d6", "d8"))  # noqa: E731
    n = 1 + rng.below(8)
    held = [{"kind": kind_draw(), "temp": False} for _ in range(n)]
    repeat = None
    for x in held:
        x["faces"] = random_faces(rng, x["kind"])
        up = rng.pick(x["faces"])
        if repeat is not None and rng.percent(35):                      # repeated pips, or hands above a pair would be rare
            same = [f for f in x["faces"] if f["pip"] == repeat]
            up = same[0] if same else up
        repeat = up["pip"]
        x.update({"faceId": up["faceId"], "pip": up["pip"], "color": up["color"], "gold": up["gold"], "glass": rng.percent(10), "short": False,
                  "weight": 1 + rng.below(cfg["maxFaceWeight"]) if rng.percent(25) else None})
    temps = 0
    for x in held:
        if x["kind"] == "d6" and temps < 2 and rng.percent(6):          # 2.5-f: a temporary die is the standard d6
            pip = 1 + rng.below(6)
            faces = standard_faces("d6")
            x.update({"faces": faces, "faceId": faces[pip - 1]["faceId"], "pip": pip, "color": faces[pip - 1]["color"], "gold": False, "glass": False,
                      "weight": None, "temp": True})
            temps += 1
    pool = []
    for _ in range(rng.below(min(4, cfg["maxPermanentDice"] - (n - temps)) + 1) if rng.percent(65) else 0):
        kind = kind_draw()
        faces = random_faces(rng, kind)
        up = rng.pick(faces)
        pool.append({"faceId": up["faceId"], "pip": up["pip"], "color": up["color"]})
    trait = rng.pick((None,) + TRAIT_CARDS)
    trait = {"definitionId": trait, "growth": rng.below(6) * card_params(cfg, trait)["growthEvent"] if trait in GROWING_TRAITS else 0} if trait else None
    any_d8 = any(x["kind"] == "d8" for x in held) or any(x["faceId"][0] == "E" for x in pool)
    unique = set(cfg["shop"]["uniqueControllerIds"])
    non_submit = set(cfg["enchantRules"]["nonSubmitControllerIds"])
    choices = [c["id"] for c in cfg["controllers"] if c["id"] in SCORING | set(DIAMOND_ONLY_SCORING) and c["id"] != (trait or {}).get("definitionId")]
    names = rng.sample(choices, rng.below(8))
    names += [d for d in names if d not in unique and rng.percent(6)]
    cards = []
    for i, d in enumerate(names):
        one = card_params(cfg, d)
        enchants = [e for e in base.ENCHANT_IDS if rng.percent(9) and not (e in ("base10", "mult2") and d in non_submit)]
        cards.append({"instanceId": f"ctl_{i + 1:02d}", "definitionId": d, "enchantmentId": enchants[0] if enchants else "none",
                      "growth": rng.below(4) if d == "C141" else rng.below(8) * one["growthEvent"] if d in GROWTH | NEW_GROWTH else 0,
                      "growthCatchup": rng.below(4) * cfg["growthCatchupPerCycle"][one["growthKind"]] if d in GROWTH else 0, "turnoverUnits2": 3,
                      "activeColor": rng.pick(("red", "blue")) if d == "C45" else "", "starPip": 1 + rng.below(8 if any_d8 else 6) if d == "C137" else 0,
                      "star": 2 if rng.percent(25) else 1, "enchantmentIds": enchants})
    mod = rng.pick(base.ACTIVE_MODIFIERS) if rng.percent(60) else ""
    items = mod != "B02" and rng.percent(20)
    pick = None
    if mod == "B25" and cards:
        pick = rng.below(len(cards))
    disabled = {cards[pick]["instanceId"]} if pick is not None else set()
    owners = sum(1 for c in cards if c["definitionId"] == "C53" and c["instanceId"] not in disabled)
    rolls, chances, auto_cap = stage_budgets(cfg, cards, None, mod, disabled, set())
    ordinal = rng.below(chances)
    hands = [h["id"] for h in cfg["handDefinitions"] if h["id"] != "scatter"]
    used = rng.sample(hands, min(ordinal, 1 + rng.below(2))) if ordinal else []
    wave = rng.below(3) if items else 0
    lo, hi = SET_OF_TRAIT[(trait or {}).get("definitionId")][1:]
    occupied = max(lo, occupied_slots(cfg, cards))
    require(occupied <= hi, "too many cards for the slots")
    target = 100 * (1 + rng.below(400))
    return snapshot(cfg, held, cards, trait, pool, cap=min(cfg["maxSubmitCapacity"], max(auto_cap, n) + (1 if rng.percent(10) else 0)), rr=rng.below(rolls),
                    ordinal=ordinal, wallet=rng.below(60), wave=wave == 1, bwave=wave == 2, prev=("scatter" if rng.percent(30) else used[-1]) if ordinal else "",
                    lv={h: 1 + rng.below(6) for h in rng.sample(hands + ["scatter"], rng.below(5))},
                    clv={c: 1 + rng.below(4) for c in ("all_blue", "all_red") if rng.percent(30)}, rnd=[rng.below(9) for _ in range(owners)],
                    kind="boss" if mod else rng.pick(("normal", "normal", "pressure", "boss")), mod=mod, pick=pick, used=used,
                    inv=rng.below(3), slots=occupied + rng.below(hi - occupied + 1), item=2 if items and rng.percent(50) else 0,
                    before=str(rng.below(target)), target=str(target), case_id=case_id)


# ---- the scoring samples --------------------------------------------------------------------------------------------

def build_cases(cfg):
    """Hand-written samples T001… with hand-computed values (s = score, chk = expected fields, plan = after-score plan
    fields), then the random samples R001…. The build fails when the scorer disagrees with a hand value."""
    cases, mismatches = [], []

    def add(desc, dice, cards="", rules=(), tags=(), s=None, chk=None, plan=None, open_=(), **kw):
        case_id = f"T{len(cases) + 1:03d}"
        inp = snapshot(cfg, dice, cards, case_id=case_id, **kw)
        expected, info = score(inp, cfg)
        pins = dict(chk or {}, **({"score": str(s)} if s is not None else {}))
        for key, value in pins.items():
            if expected[key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed {key}={value!r}, reference gives {expected[key]!r}")
        for key, value in (plan or {}).items():
            if expected["afterScorePlan"][key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed plan {key}={value!r}, reference gives {expected['afterScorePlan'][key]!r}")
        case = {"id": case_id, "description": desc, "source": "new", "rules": [rules] if isinstance(rules, str) else list(rules),
                "tags": ([tags] if isinstance(tags, str) else list(tags)) + automatic_tags(inp), "handChecked": bool(pins or plan)}
        if pins or plan:
            case["handChecks"] = {"expected": pins, "afterScorePlan": plan or {}}
        opened = sorted(set(open_) | set(automatic_readings(inp, expected)))
        if opened:
            case["readings"] = opened
        case.update({"input": inp, "expected": expected})
        cases.append(case)
        return expected, info

    fac = lambda emitter, ability, num, den=1: {"emitterId": emitter, "abilityId": ability, "numerator": str(num), "denominator": str(den)}  # noqa: E731
    grow = lambda owner, ability, delta: {"ownerInstanceId": owner, "abilityId": ability, "delta": delta, "reset": False, "halve": False}  # noqa: E731
    face = lambda card, die, fid, kind, amount=0, text="", emitter="ctl_01": {  # noqa: E731
        "sourceId": card, "emitterId": emitter, "stateOwnerId": emitter, "dieId": die, "faceId": fid, "kind": kind, "amount": amount, "text": text}

    # ---- 2.4, row by row: one sample with a 7, one with an 8 (and where useful the pip the card does name) ----
    r = "2.4"
    add("不要奇数：7 按 8 算，7、8、2 成为 8、8、2，一对 ×2.5：18×2.5=45", "E7b E8r 2b", "C12", r, "2.4:C12:7", 45, {"primaryHandId": "pair", "pipContributions": [8, 8, 2]})
    add("不要奇数：8 是偶数不变，3 按 4 算：(8+8+4)×2.5=50", "E8b E8r 3b", "C12", r, "2.4:C12:8", 50, {"pipContributions": [8, 8, 4]})
    add("钻石不要奇数：被改的 7 另加 20 分：(28+8+2)×2.5=95", "E7b E8r 2b", "C12:d", r, "2.4:C12:7", 95, {"pipContributions": [28, 8, 2]})
    add("不要奇数遇到只有偶数的 8、2：不触发", "E8b 2r", "C12", r, "2.4:C12:8", 10, {"triggeredSourceIds": []})
    add("就要奇数：7 是奇数 +8：15+2+4=21", "E7b 2r 4b", "C13", r, "2.4:C13:7", 21)
    add("就要奇数：8 不是奇数，只有 7 加 8：8+15+2=25", "E8b E7r 2b", "C13", r, ("2.4:C13:8", "2.4:C13:7"), 25, {"pipContributions": [8, 15, 2]})
    add("只要奇数：7、5、3 全是奇数，加成 +4：15×5=75，成长 +0.2", "E7b 5r 3b", "C14", r, "2.4:C14:7", 75, plan={"growthChanges": [grow("ctl_01", "C14", 20)]})
    add("只要奇数：有 8 不触发：16", "E8b 5r 3b", "C14", r, "2.4:C14:8", 16, {"triggeredSourceIds": []}, {"growthChanges": []})
    add("偶数为王：8、2、4 全是偶数，加成 +4：14×5=70", "E8b 2r 4b", "C144", r, "2.4:C144:8", 70)
    add("偶数为王：有 7 不触发：13", "E7b 2r 4b", "C144", r, "2.4:C144:7", 13, {"triggeredSourceIds": []})
    add("封奇：7 被封印，8、2 计分：10", "E7b E8r 2b", "", r, "2.4:B13:7", 10, {"sealedDice": [True, False, False]}, mod="B13")
    add("封奇：8 不封印：8+4=12", "E8b 4r", "", r, "2.4:B13:8", 12, {"sealedDice": [False, False]}, mod="B13")
    add("大数致胜：7 点 +5，3 点不加：12+3=15", "E7b 3r", "C34", r, "2.4:C34:7", 15)
    add("大数致胜：8 点 +5：13+3=16", "E8b 3r", "C34", r, "2.4:C34:8", 16)
    add("钻石大数致胜：8、7、4 各 +20：28+27+24+3=82", "E8b E7r 4b 3r", "C34:d", r, ("2.4:C34:7", "2.4:C34:8"), 82)
    add("封大：7 被封印，只剩 3", "E7b 3r", "", r, "2.4:B16:7", 3, {"sealedDice": [True, False]}, mod="B16")
    add("封大：8 被封印：3+2=5", "E8b 3r 2b", "", r, "2.4:B16:8", 5, {"sealedDice": [True, False, False]}, mod="B16")
    add("小鬼当家：7 不加，3 点 +9：7+12=19", "E7b 3r", "C17", r, "2.4:C17:7", 19)
    add("小鬼当家：8 不加，2 点 +9：8+11=19", "E8b 2r", "C17", r, "2.4:C17:8", 19)
    add("小鬼当家：只有 7、8 不触发", "E7b E8r", "C17", r, ("2.4:C17:7", "2.4:C17:8"), 15, {"triggeredSourceIds": []})
    add("小数出奇：7 不加，3 点 +5：7+8=15", "E7b 3r", "C35", r, "2.4:C35:7", 15)
    add("小数出奇：8 不加，1 点 +5：8+6=14", "E8b 1r", "C35", r, "2.4:C35:8", 14)
    add("小小回声：7 不再计，3 再计 1 次：7+6=13", "E7b 3r", "C66", r, "2.4:C66:7", 13, {"pipRetriggers": [0, 1]})
    add("小小回声：8 不再计，2 再计 1 次：8+4=12", "E8b 2r", "C66", r, "2.4:C66:8", 12, {"pipRetriggers": [0, 1]})
    add("掷地有声：8 不算（A1），4 再计 1 次：8+8=16", "E8b 4r", "C67", r, "2.4:C67:8", 16, {"pipRetriggers": [0, 1]})
    add("掷地有声：7 不算，6 再计 1 次：7+12=19", "E7b 6r", "C67", r, "2.4:C67:7", 19, {"pipRetriggers": [0, 1]})
    add("掷地有声：只有 7、8 不触发", "E7b E8r", "C67", r, ("2.4:C67:7", "2.4:C67:8"), 15, {"triggeredSourceIds": []})
    add("66大顺：最后一颗是 7，不触发：13", "6b E7r", "C20", r, "2.4:C20:7", 13, {"triggeredSourceIds": []})
    add("66大顺：最后一颗是 8，不触发：14", "6b E8r", "C20", r, "2.4:C20:8", 14, {"triggeredSourceIds": []})
    add("66大顺：最后一颗是八面骰的 6 点，触发：8+(6+30)×2=80", "E8b E6r", "C20", r, "2.4:C20:8", 80)
    add("幕后推手：留池 7 不算、6 算一颗 ×1.5：6×1.5=9", "2b 4r", "C71", r, "2.4:C71:7", 9, {"multiplierFactors": [fac("ctl_01", "C71", 3, 2)]}, p="E7b 6r")
    add("幕后推手：留池 8 不算、八面骰的 6 算一颗：9", "2b 4r", "C71", r, "2.4:C71:8", 9, p="E8b E6r")
    add("幕后推手：留池只有 7、8 不触发", "2b 4r", "C71", r, ("2.4:C71:7", "2.4:C71:8"), 6, {"triggeredSourceIds": []}, p="E7b E8r")
    add("千年老二：7 不算，一颗 5 加成 +1.5：12×2.5=30", "E7b 5r", "C49", r, "2.4:C49:7", 30)
    add("千年老二：8、3 没有 5，×0.5：5.5 取整 5", "E8b 3r", "C49", r, "2.4:C49:8", 5, {"scoreNumerator": "11", "scoreDenominator": "2"})
    add("状元插金花：四颗 4 点触发 ×2，7 不参与：23×8×2=368", "4r 4b E4b E4b E7b", "C155", r, "2.4:C155:7", 368, {"primaryHandId": "quads"})
    add("状元插金花：四颗 4 点 ×2，8 不参与：24×8×2=384", "4r 4b 4b E4b E8b", "C155", r, "2.4:C155:8", 384)
    add("状元插金花：四颗 4 点两颗 1 点（一颗在八面骰上）×4：18×8×4=576", "4r 4b 4b E4b E1b 1b", "C155", r, (), 576)
    add("天生一对：7 没有配对，5+2 一对：基础分 +30，两颗各再计：7+10+4+30=51", "E7b 5r 2b", "C80", r, "2.4:C80:7", 51, {"pipRetriggers": [0, 1, 1]})
    add("天生一对：8 没有配对，4+3 一对：8+8+6+30=52", "E8b 4r 3b", "C80", r, "2.4:C80:8", 52, {"pipRetriggers": [0, 1, 1]})
    add("天生一对：7、8、1 都没有配对，不触发：16", "E7b E8r 1b", "C80", r, ("2.4:C80:7", "2.4:C80:8"), 16, {"triggeredSourceIds": []})
    add("我是状元：红 1 点 +10 当红 4 点；红 7 自成一组。两组各 1 颗取点数大的 7：(7+7+11)×2.5=62.5", "E7r E7b 1r", "C24", r, "2.4:C24:7", 62, {"redGroupKey": 7, "redCount": 1})
    add("我是状元：红 1 与红 4 合成 2 颗，多过红 8：8+11+4+3=26", "E8r 1r 4r 3b", "C24", r, "2.4:C24:8", 26, {"redGroupKey": 4, "redCount": 2})
    add("纯色主义：八面全蓝的 7 点 +15 并再计：22×2+2=46", "E7b:mono 2r", "C92", r, "2.4:C92:7", 46)
    add("纯色主义：八面全红的 8 点：23×2+3=49", "E8r:mono 3b", "C92", r, "2.4:C92:8", 49)
    add("纯色主义：前六面全蓝、第 8 面红，不算纯色：7+2=9", "E7b:c=bbbbbbbr 2r", "C92", r, "2.4:C92:7", 9, {"triggeredSourceIds": []})
    add("始终如一：八面都是 7：7×3+2=23", "E7b:same 2r", "C93", r, "2.4:C93:7", 23)
    add("始终如一：八面都是 8：8×3+3=27", "E8b:same 3r", "C93", r, "2.4:C93:8", 27)
    add("始终如一：前七面是 7、第 8 面是 8，不算：9", "E7b:p=77777778 2r", "C93", r, "2.4:C93:7", 9, {"triggeredSourceIds": []})
    add("出头鸟：封印点数最大的 7：6+5=11", "E7b 6r 5b", "", r, "2.4:B05:7", 11, {"sealedDice": [True, False, False]}, mod="B05")
    add("出头鸟：两颗 8 封最左一颗：(8+6)×2.5=35", "E8b E8r 6b", "", r, "2.4:B05:8", 35, {"sealedDice": [True, False, False]}, mod="B05")
    add("排头兵：第一颗 7，基础分 +42：9+42=51", "E7b 2r", "C108", r, "2.4:C108:7", 51)
    add("排头兵：第一颗 8，基础分 +48：10+48=58", "E8b 2r", "C108", r, "2.4:C108:8", 58)
    add("厚积薄发：留池一颗 7，基础分 +21：27", "2b 4r", "C72", r, "2.4:C72:7", 27, p="E7b")
    add("厚积薄发：留池一颗 8，基础分 +24：30", "2b 4r", "C72", r, "2.4:C72:8", 30, p="E8r")
    add("厚积薄发：留池 7、8、3（混合），基础分 +54：60", "2b 4r", "C72", r, ("2.4:C72:7", "2.4:C72:8"), 60, p="E7b E8r 3b")
    add("大数开路：7−4=3 触发 ×3：11×3=33", "E7b 4r", "C33", r, "2.4:C33:7", 33)
    add("大数开路：7−5=2 不触发：12", "E7b 5r", "C33", r, "2.4:C33:7", 12, {"triggeredSourceIds": []})
    add("大数开路：8−5=3 触发 ×3：13×3=39", "E8b 5r", "C33", r, "2.4:C33:8", 39)
    add("大数开路：8−6=2 不触发：14", "E8b E6r", "C33", r, "2.4:C33:8", 14, {"triggeredSourceIds": []})

    # ---- 2.4-c red groups with red 7s ----
    add("红组：三颗红 7 自成一组 ×2；葫芦 ×6：29×6×2=348", "E7r E7r E7r 4r 4b", "", "2.4-c", "2.4-c:7", 348, {"redGroupKey": 7, "redCount": 3, "redMult100": 200})
    add("红组：红 7 两颗、红 4 两颗并列，取点数大的 7，两颗没有奖励：24×4=96", "E7r E7r 4r 4r E2b", "", "2.4-c", "2.4-c:7", 96, {"redGroupKey": 7, "redCount": 2})
    add("八颗红 7：八豹子 ×40 加全红 ×1.5，红组 8 颗 ×11：56×41.5×11=25564", " ".join(["E7r"] * 8), "", "2.4-c", "2.4-c:7", 25564)
    add("八颗蓝 8：八豹子 ×40 加全蓝 ×1：64×41=2624", " ".join(["E8b"] * 8), "", "2.4", (), 2624)
    add("红运当头（卡）：红 7、红 1、红 2 合成一组 ×2：13×2=26", "E7r 1r 2r 3b", "C25", "2.4-c", "2.4-c:7", 26, {"redGroupKey": 0, "redCount": 3})

    # ---- 2.4-a PipFlip on mixed dice, submitted and pool ----
    r = "2.4-a"
    add("乾坤颠倒 混合：提交 8→1、6→1、2→7；留池 7→2、5→2，厚积薄发 +12：(9+12)×2.5=52.5", "E8b 6r E2b", "C72", r, ("2.4-a:提交", "2.4-a:留池", "2.4-a:混合"), 52,
        {"pipContributions": [1, 1, 7], "primaryHandId": "pair"}, mod="B40", p="E7b 5r")
    add("乾坤颠倒 混合：八面 5→4、六面 3→4，大数致胜看颠倒后的点数各 +5：18×2.5=45", "E5b 3r", "C34", r, ("2.4-a:提交", "2.4-a:混合"), 45, {"pipContributions": [9, 9]}, mod="B40")
    add("乾坤颠倒 混合：1→8、1→6、4→5、4→3，没有相加为 7 的：22", "E1b 1r E4r 4b", "C80", r, ("2.4-a:提交", "2.4-a:混合"), 22, {"triggeredSourceIds": []}, mod="B40")
    add("乾坤颠倒 混合八颗：每对（八面 k+2、六面 k）颠倒后相同，四对 ×14：20×14=280", "E8b 6b E7r 5b E6b 4r E5r 3r", "", r, ("2.4-a:提交", "2.4-a:混合"), 280,
        {"primaryHandId": "four_pair", "pipContributions": [1, 1, 2, 2, 3, 3, 4, 4]}, mod="B40")
    add("乾坤颠倒 留池：八面 3→6、六面 1→6，幕后推手 ×1.5²；提交 7→2、2→5：7×2.25=15.75", "E7b 2r", "C71", r, ("2.4-a:提交", "2.4-a:留池", "2.4-a:混合"), 15,
        {"multiplierFactors": [fac("ctl_01", "C71", 9, 4)]}, mod="B40", p="E3b 1r")
    add("乾坤颠倒 表里如一：八面 8→1 加对面印的 1，六面 1→6 加对面印的 6：2+12=14", "E8b 1r", "C94", (r, "2.2-e"), ("2.4-a:提交", "2.4-a:混合"), 14, mod="B40")
    add("乾坤颠倒 简写骰：八面 7→2、六面 2→5：7", "E7b:short 2r:short", "", r, ("2.4-a:提交", "2.4-a:混合", "简写骰"), 7, mod="B40")
    add("乾坤颠倒 明星 8 点：八面 1→8 命中，加成 +2 并再计：(16+5)×3=63", "E1b 2r", "C137:s=8", (r, "2.4-b"), ("2.4-a:提交", "2.4-a:混合"), 63, mod="B40")
    add("乾坤颠倒 只有八面骰的五连：1–5 颠倒成 8–4，顺子 ×10：30×10=300", "E1b E2r E3b E4r E5b", "", r, "2.4-a:提交", 300, {"primaryHandId": "straight"}, mod="B40")

    # ---- 2.4-b the star pip ----
    add("明星 7 点：两颗 7 命中，加成 +4、各再计 1 次：(28+2)×2.5×5=375", "E7b E7r 2b", "C137:s=7", "2.4-b", "2.4-b:7", 375)
    add("明星 8 点：一颗 8 命中：(16+3)×3=57", "E8b 3r", "C137:s=8", "2.4-b", "2.4-b:8", 57)
    add("明星 7 点：提交里没有 7，不触发：19", "6b 5r E8b", "C137:s=7", "2.4-b", "2.4-b:7", 19, {"triggeredSourceIds": []})
    add("明星 6 点：八面骰与六面骰的 6 都算：(24+7)×2.5×5=387.5", "6b E6r E7b", "C137:s=6", "2.4-b", (), 387)

    # ---- shorthand d8 dice ----
    add("简写骰：八面 7、六面 2：9", "E7b:short 2r:short", "", "2.1", "简写骰", 9, plan={"faceChanges": []})
    add("简写骰：八面 8、8、六面 5 加黄金：21×2.5×1.5=78.75", "E8b:short E8r:short:gold 5b:short", "", "2.1", "简写骰", 78)
    add("简写骰没有面数据：表里同色不列改面，照样触发", "E7r:short 2b:short", "C118", "2.1", "简写骰", 9, {"triggeredSourceIds": ["ctl_01"]}, {"faceChanges": []})
    add("简写骰：八面骰组特性散兵游勇 7、8、2：17×6=102", "E7b:short E8r:short E2b:short", "", ("2.1", "3-a"), "简写骰", 102, t="C81")

    # ---- 2.2 the plan: which faces, which amounts ----
    add("不断成长：八面 8 与六面 6 都列 +1，执行时各按种类封顶", "E8b 6r", "C36", "2.2-a", "2.2-a", 14, plan={"pipDeltaByDie": [1, 1], "growthNetDelta": 1, "growthIndices": [0, 1]})
    add("钻石不断成长：八面、六面各 +3", "E7b 5r E2b", "C36:d", "2.2-a", "2.2-a", 14, plan={"pipDeltaByDie": [3, 3, 3]})
    add("养精蓄锐：留池八面 7、六面 5 各列 +2", "2b 4r", "C126", "2.2-a", "2.2-a", 6,
        plan={"faceChanges": [face("C126", "D003", "E07", "pipDelta", 2), face("C126", "D004", "F05", "pipDelta", 2)]}, p="E7b 5r")
    add("钻石养精蓄锐：留池八面设为 8、六面设为 6；每颗留池骰 +10：6+20=26", "2b 4r", "C126:d", "2.2-a", "2.2-a", 26,
        plan={"faceChanges": [face("C126", "D003", "E03", "pipSet", 8), face("C126", "D004", "F02", "pipSet", 6)]}, p="E3b 2r")
    copied = lambda die, fid, pip, colour, texture="none", gold=0: [face("C127", die, fid, "pipSet", pip), face("C127", die, fid, "color", 0, colour),  # noqa: E731
                                                                    face("C127", die, fid, "texture", 0, texture), face("C127", die, fid, "gold", gold)]
    add("移花接木 八面 8 写到六面 3 那一面：计划就写 6", "E8b 3r", "C127", "2.2-b", ("2.2-b", "2.2-b:d8→d6"), 11, plan={"faceChanges": copied("D002", "F03", 6, "blue")})
    add("移花接木 八面红 7 光滑镀金写到六面 5：点数、颜色、纹理、黄金四条", "E7r:gold:smooth 5b", "C127", "2.2-b", ("2.2-b", "2.2-b:d8→d6"), 18,
        plan={"faceChanges": copied("D002", "F05", 6, "red", "smooth", 1)})
    add("移花接木 六面 3 写到八面 8 那一面：点数 3", "3r E8b", "C127", "2.2-b", ("2.2-b", "2.2-b:d6→d8"), 11, plan={"faceChanges": copied("D002", "E08", 3, "red")})
    add("移花接木 八面到八面：8 点原样", "E8r E2b", "C127", "2.2-b", "2.2-b", 10, plan={"faceChanges": copied("D002", "E02", 8, "red")})
    add("钻石移花接木 八面 8 写到后面的六面和八面：两组", "E8b 3r E5b", "C127:d", "2.2-b", ("2.2-b", "2.2-b:d8→d6"), 16,
        plan={"faceChanges": copied("D002", "F03", 6, "blue") + copied("D003", "E05", 8, "blue")})
    for text, way in (("E7b 3r", "d8→d6"), ("3r E7b", "d6→d8"), ("E8b E3r", "同种类"), ("4r E1b", "d6→d8"), ("E5b 5r", "")):
        hits = way != ""
        add(f"骰子复制 {way or '两颗有效点数相同，不触发'}", text, "C07", "2.2-c", ("2.2-c", f"2.2-c:{way}") if hits else (), None, None,
            {"copyFirstToSecond": hits, "copyFirstToIndices": [1] if hits else []})
    add("钻石骰子复制 混合三颗：第 2、3 颗都变成第 1 颗", "E8b 3r E5b", "C07:d", "2.2-c", ("2.2-c", "2.2-c:d8→d6"), 16, plan={"copyFirstToIndices": [1, 2]})
    add("骰子复制 跨种类同手有见五成群：计划仍指旧骰子的 F03，执行时才换算", "E7b 3r", "C07 C122", "2.2-c", ("2.2-c", "2.2-c:d8→d6"), 10,
        plan={"copyFirstToIndices": [1], "faceChanges": [face("C122", "D001", "E07", "pipSet", 5, emitter="ctl_02"), face("C122", "D002", "F03", "pipSet", 5, emitter="ctl_02")]})
    seven = lambda die, pip, *numbers: [face("C119", die, f"E{k:02d}", "pipSet", pip) for k in numbers]  # noqa: E731
    six = lambda die, pip, *numbers: [face("C119", die, f"F{k:02d}", "pipSet", pip) for k in numbers]  # noqa: E731
    add("潜移默化 混合：八面 7 改 E01、E02，六面 3 改 F01、F02", "E7b 3r", "C119", "2.2-d", "2.2-d:C119", 10, plan={"faceChanges": seven("D001", 7, 1, 2) + six("D002", 3, 1, 2)})
    add("潜移默化 八面 1：编号最小的两个不同点数的面是 E02、E03", "E1r 5b E8b", "C119", "2.2-d", "2.2-d:C119", 14,
        plan={"faceChanges": seven("D001", 1, 2, 3) + seven("D003", 8, 1, 2)})
    add("钻石潜移默化 单颗八面 7：其余七面全改", "E7b", "C119:d", "2.2-d", "2.2-d:C119钻石", 14, plan={"faceChanges": seven("D001", 7, 1, 2, 3, 4, 5, 6, 8)})
    add("钻石潜移默化 混合：八面七面、六面五面", "E8b 3r", "C119:d", "2.2-d", "2.2-d:C119钻石", 11,
        plan={"faceChanges": seven("D001", 8, 1, 2, 3, 4, 5, 6, 7) + six("D002", 3, 1, 2, 4, 5, 6)})
    add("见五成群 混合：朝上面设为 5", "E7b 2r", "C122", "2.2-d", "2.2-d:C122", 9, plan={"faceChanges": [face("C122", "D001", "E07", "pipSet", 5), face("C122", "D002", "F02", "pipSet", 5)]})
    add("钻石见五成群：八面 E07 与对面 E02、六面 F02 与对面 F05", "E7b 2r", "C122:d", "2.2-d", "2.2-d:C122", 9,
        plan={"faceChanges": [face("C122", d, f, "pipSet", 5) for d, f in (("D001", "E07"), ("D001", "E02"), ("D002", "F02"), ("D002", "F05"))]})
    add("二三其德：7、8 各 −2，1 加 1，3 不动", "E7b E8r E1r E3b", "C123", "2.2-d", "2.2-d:C123", 19,
        plan={"faceChanges": [face("C123", "D001", "E07", "pipDelta", -2), face("C123", "D002", "E08", "pipDelta", -2), face("C123", "D003", "E01", "pipDelta", 1)]})
    add("钻石二三其德：E07 −2（对面 E02 是 2 点不动），E08 −2、对面 E01 +1", "E7b E8r", "C123:d", "2.2-d", "2.2-d:C123", 15,
        plan={"faceChanges": [face("C123", "D001", "E07", "pipDelta", -2), face("C123", "D002", "E08", "pipDelta", -2), face("C123", "D002", "E01", "pipDelta", 1)]})
    add("表里同色：E07 的对面是 E02，F02 的对面是 F05", "E7r 2b", "C118", "2.2-e", "2.2-e:C118", 9,
        plan={"faceChanges": [face("C118", "D001", "E02", "color", 0, "red"), face("C118", "D002", "F05", "color", 0, "blue")]})
    add("表里同色：E04 的对面是 E05", "E4r", "C118", "2.2-e", "2.2-e:C118", 10, plan={"faceChanges": [face("C118", "D001", "E05", "color", 0, "red")]})
    add("钻石表里同色 八面：其余七面都列", "E8b 1r", "C118:d", "2.2-e", "2.2-e:C118", 9,
        plan={"faceChanges": [face("C118", "D001", f"E{k:02d}", "color", 0, "blue") for k in range(1, 8)] + [face("C118", "D002", f"F{k:02d}", "color", 0, "red") for k in range(2, 7)]})
    add("表里如一：7 加对面 2，六面 2 加对面 5：9+7=16", "E7b 2r", "C94", "2.2-e", "2.2-e:C94", 16, {"pipContributions": [9, 7]})
    add("钻石表里如一：7 加 4×2，六面 2 加 4×5：15+22=37", "E7b 2r", "C94:d", "2.2-e", "2.2-e:C94", 37)
    add("表里如一 改过点数的八面骰：E08 朝上，对面 E01 印着 6：8+6=14，六面 3+4=7", "E8b:p=62345678 3r", "C94", "2.2-e", "2.2-e:C94", 21)

    # ---- straights of 5 to 8 with C142 and C159 ----
    r = ("2.4", "9.1")
    add("五连 4–8 配一条龙：五颗各再计 1 次，×10 再 ×2：60×20=1200", "E4r E5b E6b E7r E8b", "C142", r, ("run:5", "run:5:C142"), 1200, {"straightRunLength": 5, "pipRetriggers": [1] * 5})
    add("五连 3–7（混合）配步步高升 ×1.5：25×10×1.5=375", "3b 4r 5b E6b E7r", "C159", r, ("run:5", "run:5:C159"), 375)
    add("六连 3–8 配一条龙：66×20=1320", "E3b E4r E5b E6b E7r E8b", "C142", r, ("run:6", "run:6:C142"), 1320, {"straightRunLength": 6})
    add("六连 2–7（混合）配步步高升 ×3.5：27×10×3.5=945", "2b 3b 4r 5b 6b E7r", "C159", r, ("run:6", "run:6:C159"), 945)
    add("七连 1–7 配一条龙：56×20=1120", "E1r E2b E3b E4r E5b E6b E7r", "C142", r, ("run:7", "run:7:C142"), 1120, {"straightRunLength": 7})
    add("七连 2–8（混合）配步步高升 ×5.5：35×10×5.5=1925", "2b 3b 4r 5b 6b E7r E8b", "C159", r, ("run:7", "run:7:C159"), 1925)
    add("八连 1–8 配一条龙：72×20=1440", "E1r E2b E3b E4r E5b E6b E7r E8b", "C142", r, ("run:8", "run:8:C142"), 1440, {"straightRunLength": 8})
    add("八连 1–8（混合）配步步高升 ×7.5：36×10×7.5=2700", "1r 2b 3b 4r E5b E6b E7r E8b", "C159", r, ("run:8", "run:8:C159"), 2700)
    add("八连同时配一条龙与步步高升：72×10×2×7.5=10800", "E8b E7r E6b E5b E4r E3b E2b E1r", "C142 C159", r, ("run:8", "run:8:C142", "run:8:C159"), 10800)
    add("八连配钻石简单顺子与步步高升：需要 2 连，多 6 点 ×13.5，加成 +3：36×10×4×13.5=19440", "E1r E2b E3b E4r E5b E6b E7r E8b", "C29:d C159", r, ("run:8", "run:8:C159"), 19440,
        {"straightRequiredLength": 2})
    add("五连里有重复的 7：一条龙只再计最左的那颗 7：25×2+7=57，一对加顺子 ×12.5，再 ×2：1425", "E3b E4r E5b E6b E7r E7b", "C142", r, ("run:5", "run:5:C142"), 1425, {"pipRetriggers": [1, 1, 1, 1, 1, 0]})
    add("5、6 与 8 断开：没有顺子，一条龙、步步高升都不触发", "E4r E5b E6b E8b", "C142 C159", r, (), 23, {"triggeredSourceIds": []})

    # ---- section 3: traits ----
    hit, miss = (lambda c: ("3-a", f"特性:{c}:触发")), (lambda c: ("3-a", f"特性:{c}:不触发"))

    def trait(card, desc, dice, s, fires=True, cards="", more=(), rules=(), growth=0, **kw):
        tags = (f"特性:{card}:{'触发' if fires else '不触发'}",) + ((more,) if isinstance(more, str) else tuple(more))
        chk = dict(kw.pop("chk", {}) or {})
        if not cards:
            chk.setdefault("triggeredSourceIds", [TRAIT_ID] if fires else [])
        plan = dict(kw.pop("plan", {}) or {})
        if card in GROWING_TRAITS and not cards:
            plan.setdefault("growthChanges", [grow(TRAIT_ID, card, card_params(cfg, card)["growthEvent"])] if fires else [])
        return add(f"特性·{next(c['displayName'] for c in cfg['controllers'] if c['id'] == card)} {desc}", dice, cards, ("3-a", "3-c") + tuple(rules), tags, s, chk, plan,
                   t=f"{card}:g={growth}", **kw)

    red = "1r:c=rrbrbb"                                                 # a die of the set `red`: 1, 2 and 4 are red
    trait("C25", "红 7、红 4、红 2 合成一组 3 颗 ×2：16×2=32", "E7r 4r 2r 3b", 32, chk={"redGroupKey": 0, "redCount": 3})
    trait("C25", "赤红骰组 1、4、2 全红：散点 ×1 加全红 ×1.5，红组 3 颗 ×2：7×2.5×2=35", f"{red} 4r:c=rrbrbb 2r:c=rrbrbb", 35)
    trait("C25", "四颗红 ×3，两对 ×4：12×4×3=144", "1r 1r 4r 4r 2b", 144, chk={"redMult100": 300})
    trait("C25", "只有一颗红也触发，没有奖励：9", "4r 5b", 9)
    trait("C25", "没有红骰：全蓝 ×2：14×2=28", "5b 6b 3b", 28, False)
    trait("C25", "没有红骰（混合）：10×2=20", "E8b 2b", 20, False)
    trait("C25", "全蓝一对：12×3.5=42", "3b 3b 6b", 42, False)
    trait("C103", "3 颗永久骰 ×5：11×5=55", "4r 2b 5b", 55, chk={"multiplierFactors": [fac(TRAIT_ID, "C103", 5)]})
    trait("C103", "4 颗永久骰 ×3：17×3=51", "4r 2b 5b 6b", 51)
    trait("C103", "5 颗永久骰 ×1.5：17×2.5×1.5=63.75", "3b 3b 5b 4r 2b", 63)
    trait("C103", "2 颗永久骰（提交 1 颗、留池 1 颗）×5：6×2×5=60", "6b", 60, p="4r")
    trait("C103", "6 颗永久骰不触发", "3b 5b 2r", 10, False, p="1r 4r 6b")
    trait("C103", "7 颗永久骰不触发", "3b 5b 2r", 10, False, p="1r 4r 6b 6b")
    trait("C103", "8 颗永久骰不触发", "3b 5b 2r 6b", 16, False, p="1r 4r 6b 6b")
    for g, s in ((0, 450), (150, 472), (300, 495), (450, 517)):
        trait("C83", f"五连，已成长 {g // 150} 次：牌型倍率 10 + {20 + g / 100:g}，15 点", "1r 2b 3b 4r 5b", s, more="特性:C83:成长", rules=("3-e",), growth=g,
              chk={"handMultAdd100": 2000 + g})
    trait("C83", "八面骰六连 3–8：33×(10+20)=990", "E3b E4r E5b E6b E7r E8b", 990)
    trait("C83", "四连不触发：10", "1r 2b 3b 4r", 10, False)
    trait("C83", "一对不触发，已成长的数不变：42.5", "3b 3b 5b 4r 2b", 42, False, growth=300)
    trait("C83", "没有连号不触发：全蓝两颗 ×2", "3b 6b", 18, False)
    trait("C86", "两对 ×2：18×4×2=144", "3b 3b 5b 5b 2r", 144, chk={"multiplierFactors": [fac(TRAIT_ID, "C86", 2)]})
    trait("C86", "三对（混合，含两颗 7）×4：20×7×4=560", "1r 1b 2b 2b E7b E7r", 560)
    trait("C86", "四对（混合，含两颗 8）×8：28×14×8=3136", "1r 1b 2b 2b 3b 3b E8b E8r", 3136)
    trait("C86", "葫芦有两种成对的点数 ×2：19×6×2=228", "5b 5b 5b 2r 2b", 228)
    trait("C86", "只有一对不触发：42.5", "3b 3b 5b 4r 2b", 42, False)
    trait("C86", "三条不触发：16×5=80", "5b 5b 5b 1r", 80, False)
    trait("C86", "7、8 不成对，不触发", "E7b E8r", 15, False)
    trait("C89", "黄金 6 点一颗：9×1.5×1.3=17.55", "6b:gold 3r", 17, chk={"multiplierFactors": [fac(TRAIT_ID, "C89", 13, 10)]})
    trait("C89", "黄金两颗（六面与八面）：15×2.5×2×1.69=126.75", "6b:gold E6r:gold 3b", 126)
    trait("C89", "黄金三颗：19×5×2.5×2.197=521.7875", "6b:gold 6b:gold 6b:gold 1r", 521)
    trait("C89", "没有黄金面朝上不触发", "6b 3r", 9, False)
    trait("C89", "黄金面在骰子上但没有朝上，不触发", "5b:g=6 3r:g=6", 8, False)
    trait("C89", "八面骰没有黄金不触发", "E7b 2r E5b", 14, False)
    for g, s in ((0, 102), (100, 119), (200, 136), (300, 153)):
        trait("C81", f"7、8、2 全不相同，已成长 {g // 100} 次：牌型倍率 1 + {5 + g // 100}，17 点", "E7b E8r E2b", s, more="特性:C81:成长", rules=("3-e",), growth=g,
              chk={"handMultAdd100": 500 + g})
    trait("C81", "单颗也算全不相同：1×(1+1.5+5)=7.5", "1r", 7)
    trait("C81", "两颗 7 不触发：35", "E7b E7r", 35, False)
    trait("C81", "有一对不触发，成长值不变：42.5", "3b 3b 5b 4r 2b", 42, False, growth=200)
    trait("C81", "两颗 2（八面、六面）点数相同，不触发：12×2.5=30", "E8b E2r 2b", 30, False)

    r = "9.1"
    side = lambda c: f"特性:{c}:同类卡"  # noqa: E731
    trait("C83", "配简单顺子：四连也成顺：10×(10+20)=300", "1r 2b 3b 4r", 300, cards="C29", more=side("C83"), chk={"triggeredSourceIds": [TRAIT_ID, "ctl_01"]})
    trait("C83", "配一条龙与步步高升：30×30×2×1.5=2700", "1r 2b 3b 4r 5b", 2700, cards="C142 C159", more=(side("C83"), "特性:次序"),
          chk={"multiplierFactors": [fac("ctl_01", "C142", 2), fac("ctl_02", "C159", 3, 2)], "triggeredSourceIds": [TRAIT_ID, "ctl_01", "ctl_02"]})
    trait("C81", "配杂牌军（全不相同，至少 4 颗，加成 +6）：21×6×7=882", "E7b E8r 2b 4r", 882, cards="C88", more=side("C81"))
    trait("C86", "配 2233（两对，牌型倍率 +4）：18×8×2=288", "3b 3b 5b 5b 2r", 288, cards="C11", more=side("C86"))
    trait("C86", "配对对穿肠（两对，加成 +4）：18×4×5×2=720", "3b 3b 5b 5b 2r", 720, cards="C28", more=side("C86"))
    trait("C25", "配锦上添红：红组 2 颗按 3 颗算 ×2：7×2=14", "1r 4r 2b", 14, cards="C146", more=side("C25"), chk={"redCount": 3, "redBonusCount": 1})
    trait("C25", "配红色共鸣：合成一组 3 颗，各再计 2 次：21×2.5×2=105", "1r 4r 2r", 105, cards="C69", more=side("C25"))
    trait("C25", "配场外红人：两颗留池红骰（一颗八面）并进红组，共 4 颗 ×3：7×3=21", "1r 4r 2b", 21, cards="C73", more=side("C25"), p="E7r 4r 5b", chk={"redPoolCount": 2, "redCount": 4})
    trait("C103", "配宁缺毋滥：3 颗永久骰 ×5 再 ×4：11×20=220", "4r 2b 5b", 220, cards="C157", more=(side("C103"), "特性:次序"),
          chk={"multiplierFactors": [fac(TRAIT_ID, "C103", 5), fac("ctl_01", "C157", 4)]})
    trait("C89", "配点金手：黄金照计，首尾两面镀金：17.55", "6b:gold 3r", 17, cards="C117", more=side("C89"),
          plan={"faceChanges": [face("C117", "D001", "F06", "gold", 1), face("C117", "D002", "F03", "gold", 1)]})
    trait("C89", "配稳稳乘数：9×(1+0.5+2)×1.3=40.95", "6b:gold 3r", 40, cards="C46", more=side("C89"))
    trait("C86", "配满堂彩：明细里特性的倍率排在卡牌之前：19×6×2×4=912", "5b 5b 5b 2r 2b", 912, cards="C82", more="特性:次序",
          chk={"multiplierFactors": [fac(TRAIT_ID, "C86", 2), fac("ctl_01", "C82", 4)], "sourceStars": [{"emitterId": TRAIT_ID, "abilityId": "C86", "star": 1},
                                                                                                {"emitterId": "ctl_01", "abilityId": "C82", "star": 1}]})
    trait("C83", "与成双成对同时成长：特性的成长排第一", "2b 2r 3b 4r 5b 6b", None, cards="C84", more="特性:次序",
          plan={"growthChanges": [grow(TRAIT_ID, "C83", 150), grow("ctl_01", "C84", 50)]})

    # ---- 3-f boss modifiers on the trait ----
    trait("C81", "返璞归真：已成长 300 按 150 计，5+1.5：17×7.5=127.5", "E7b E8r 2b", 127, more="特性:成长减半", rules=("3-f",), growth=300, mod="B35")
    trait("C81", "返璞归真：已成长 100 按 50 计：17×6.5=110.5", "E7b E8r 2b", 110, more="特性:成长减半", rules=("3-f",), growth=100, mod="B35")
    trait("C83", "返璞归真：已成长 450 按 225 计：15×32.25=483.75", "1r 2b 3b 4r 5b", 483, more="特性:成长减半", rules=("3-f",), growth=450, mod="B35")
    trait("C83", "返璞归真：已成长 150 按 75 计：15×30.75=461.25", "1r 2b 3b 4r 5b", 461, more="特性:成长减半", rules=("3-f",), growth=150, mod="B35")
    trait("C86", "凡人：×2 变 ×1.5：18×4×1.5=108", "3b 3b 5b 5b 2r", 108, more="特性:倍率减半", rules=("3-f",), mod="B29")
    trait("C86", "凡人：×4 变 ×2.5：20×7×2.5=350", "1r 1b 2b 2b E7b E7r", 350, more="特性:倍率减半", rules=("3-f",), mod="B29")
    trait("C103", "凡人：×5 变 ×3：11×3=33", "4r 2b 5b", 33, more="特性:倍率减半", rules=("3-f",), mod="B29")
    trait("C103", "凡人：×1.5 变 ×1.25：42.5×1.25=53.125", "3b 3b 5b 4r 2b", 53, more="特性:倍率减半", rules=("3-f",), mod="B29")
    trait("C89", "凡人：×1.3 变 ×1.15：13.5×1.15=15.525", "6b:gold 3r", 15, more="特性:倍率减半", rules=("3-f",), mod="B29")
    trait("C89", "凡人：两颗 ×1.69 整体变 ×1.345：75×1.345=100.875", "6b:gold E6r:gold 3b", 100, more="特性:倍率减半", rules=("3-f",), mod="B29")
    trait("C83", "牌型倍率减半：30 变 15：15×15=225", "1r 2b 3b 4r 5b", 225, rules=("3-f",), mod="B19")
    trait("C86", "附魔沉默与特性无关：144", "3b 3b 5b 5b 2r", 144, rules=("3-f",), mod="B06")
    trait("C86", "缴械只能抽到卡牌：抽中 2233，特性照常：18×4×2=144", "3b 3b 5b 5b 2r", 144, cards="C11", rules=("3-f",), more="特性:缴械", mod="B25", pick=0,
          chk={"triggeredSourceIds": [TRAIT_ID]})
    trait("C83", "缴械：没有卡牌时不抽，特性不失效：450", "1r 2b 3b 4r 5b", 450, rules=("3-f",), more="特性:缴械", mod="B25")
    trait("C25", "红组奖励与全红取消：7", "1r 4r 2r", 7, rules=("3-f",), mod="B22")
    trait("C86", "只认小牌型：葫芦按三条 ×5，成对的点数仍是两种 ×2：19×5×2=190", "5b 5b 5b 2r 2b", 190, rules=("3-f",), mod="B20")
    trait("C83", "本关用过顺子时牌型倍率按 ×1：15", "1r 2b 3b 4r 5b", 15, rules=("3-f",), mod="B21", ordinal=1, prev="straight")

    # ---- 3-b cards that must not see the trait ----
    trait("C86", "百变模仿在最左、右边没有卡：复制不到特性，只算一次 ×2：144", "3b 3b 5b 5b 2r", 144, cards="C41", rules=("3-b",), more="看不到特性:C41",
          chk={"triggeredSourceIds": [TRAIT_ID], "sourceStars": [{"emitterId": TRAIT_ID, "abilityId": "C86", "star": 1}]})
    trait("C83", "百变模仿复制右边的稳稳乘数，不是特性：15×30×5=2250", "1r 2b 3b 4r 5b", 2250, cards="C41 C46", rules=("3-b",), more="看不到特性:C41")
    trait("C86", "控制欲只数到 1 张卡：18×4×1.6×2×1.05=241.92", "3b 3b 5b 5b 2r", 241, cards="C47", rules=("3-b",), more="看不到特性:C47", chk={"additiveTotal100": 60})
    trait("C81", "控制欲数到 2 张卡：17×6×(1+1.2+2)×1.1025=472.311", "E7b E8r 2b", 472, cards="C47 C46", rules=("3-b",), more="看不到特性:C47")
    trait("C86", "留白：5 个栏位只占 1 个，4 个空位：18×4×7×2×5.0625=5103", "3b 3b 5b 5b 2r", 5103, cards="C151", rules=("3-b",), more="看不到特性:C151", slots=5)
    trait("C81", "留白：4 个栏位占 1 个，3 个空位：17×6×5.5×3.375=1893.375", "E7b E8r 2b", 1893, cards="C151", rules=("3-b",), more="看不到特性:C151", slots=4)
    trait("C86", "草根逆袭只数到稳稳分数 1 张常见卡：(18+30)×4×2.2×2=844.8", "3b 3b 5b 5b 2r", 844, cards="C152 C50", rules=("3-b",), more="看不到特性:C152")
    trait("C83", "草根逆袭没有常见卡不触发：450", "1r 2b 3b 4r 5b", 450, cards="C152", rules=("3-b",), more="看不到特性:C152", chk={"triggeredSourceIds": [TRAIT_ID]})
    trait("C83", "水涨船高不数特性的成长：15×30×2=900，只有特性成长", "1r 2b 3b 4r 5b", 900, cards="C161", rules=("3-b",), more="看不到特性:C161",
          plan={"growthChanges": [grow(TRAIT_ID, "C83", 150)]})
    trait("C81", "水涨船高只数开门红一张：成长依次是特性、水涨船高 +0.25、开门红", "E7b E8r 2b", 918, cards="C161 C153", rules=("3-b",), more="看不到特性:C161",
          plan={"growthChanges": [grow(TRAIT_ID, "C81", 100), grow("ctl_01", "C161", 25), grow("ctl_02", "C153", 50)]})

    # ---- more mixed submissions through the unchanged rules ----
    r = ("2.1", "9.1")
    add("混合 一对（八面 5、六面 5）：12×2.5=30", "E5b 5r 2b", "", r, (), 30)
    add("混合 两对 含 8：26×4=104", "E8b E8r 4b 4r 2b", "", r, (), 104)
    add("混合 三条 含 7：全蓝：23×6=138", "E7b E7b E7b 2b", "", r, (), 138)
    add("混合 五连 4–8 无卡：30×10=300", "4r 5b 6b E7r E8b", "", r, (), 300)
    add("混合 数字多多：五种点数 +60：26+60=86", "E8b E7r 6b 3b 2b", "C06", r, (), 86)
    add("混合 对称美学 7、2、7：加成 +4，两端再计：(28+2)×2.5×5=375", "E7b 2r E7r", "C106", r, (), 375)
    add("混合 顺藤摸瓜 6、7、8：7 与 8 各 +20：6+27+28=61", "6b E7r E8b", "C107", r, (), 61)
    add("混合 不断增加 4、6、8 等差：18×(1+4.5)=99", "4r E6b E8b", "C40", r, (), 99)
    add("混合 红蓝相间 7红 5蓝 4红：加成 +7：16×8=128", "E7r 5b 4r", "C104", r, (), 128)
    add("混合 谢幕（本关第一次）：全部再计：(7+3)×2=20", "E7b 3r", "C68", r, (), 20)
    add("混合 一锤定音 只投一次：没用的 2 次投掷 +6，加成 +7：17×8=136", "E8b 3r", "C75", r, (), 136, rr=2)
    add("混合 玻璃八面 8：24+3=27", "E8b:glass 3r", "", r, (), 27)
    add("混合 余勇可贾 +12 与基础附魔 +15：10+12+15=37", "E8b 2r", "C59:e=base10", r, (), 37)
    add("混合 红色浪潮：7、3 全视为红 ×2.5：10×2.5=25", "E7b 3b", "", r, (), 25, wave=True)
    add("混合 灵光一闪 ×2：10×2=20", "E7b 3r", "", r, (), 20, item=2)
    if mismatches:
        raise ValueError("hand-computed expectations disagree with the reference:\n  " + "\n  ".join(mismatches))

    rng, count, tries = Rng(RANDOM_SEED), 0, 0
    while count < RANDOM_CASES:
        tries += 1
        require(tries < 40 * RANDOM_CASES, "too few legal random snapshots")
        try:
            inp = random_snapshot(cfg, rng, f"R{count + 1:03d}")
        except ValueError:
            continue
        count += 1
        expected, _ = score(inp, cfg)
        case = {"id": f"R{count:03d}", "description": f"随机样例 {count}（种子 {RANDOM_SEED}）", "source": "random", "rules": ["2", "3"], "tags": ["随机"] + automatic_tags(inp),
                "handChecked": False}
        opened = automatic_readings(inp, expected)
        if opened:
            case["readings"] = opened
        case.update({"input": inp, "expected": expected})
        cases.append(case)
    return cases


# ---- probability vectors (functions.probability) --------------------------------------------------------------------

def weighted_faces(kind, p="", w="", tex="", g=""):
    """p / w: pips and weights of all faces as digits; tex: 's' smooth, 'r' rough, '-' none per face; g: numbers of gold faces."""
    faces = standard_faces(kind, weight=1)
    for f, v in zip(faces, p):
        f["pip"] = int(v)
    for f, v in zip(faces, w):
        f["weight"] = int(v)
    for f, v in zip(faces, tex):
        f["texture"] = {"s": "smooth", "r": "rough", "-": "none"}[v]
    for v in g:
        faces[int(v) - 1]["gold"] = True
    return faces


def build_probability(cfg):
    out, mismatches = [], []

    def put(desc, faces, want=None, rules="2.3-b", tags=(), large=False, small=False, c34=(), c35=()):
        inp = {"faces": faces, "largeBuff": large, "smallBuff": small, "c34Stars": list(c34), "c35Stars": list(c35)}
        got = probability(cfg, inp)
        case_id = f"P{len(out) + 1:03d}"
        if want is not None and got["units"] != want:
            mismatches.append(f"{case_id} {desc}: hand-computed {want}, reference gives {got['units']}")
        kind = kind_of_die({"faces": faces})
        auto = [kind] + (["不等权重"] if len({f["weight"] for f in faces}) > 1 else []) + (["带纹理"] if any(f["texture"] != "none" for f in faces) else [])
        out.append({"id": case_id, "description": desc, "rules": [rules] if isinstance(rules, str) else list(rules), "tags": auto + list(tags),
                    "handChecked": want is not None, "input": inp, "expected": got})

    d8, d6 = (lambda **k: weighted_faces("d8", **k)), (lambda **k: weighted_faces("d6", **k))
    both = "两种偏向"
    put("标准八面骰：每面 12.5%", d8(), [125000] * 8, "2.3-a", ["标准八面骰"])
    put("标准六面骰", d6(), [166667] * 4 + [166666] * 2, "2.3-a")
    put("八面骰 E01 光滑：对面 E08 是 0.8/8.08，其余各 1.04/8.08", d8(tex="s-------"), [128713] * 6 + [128712, 99010], tags=["标准八面骰"])
    put("八面骰 E01 粗糙：对面 E08 是 1.2/7.92，其余各 0.96/7.92", d8(tex="r-------"), [121212] * 7 + [151516], tags=["标准八面骰"])
    put("八面骰 E05 光滑：对面是 E04", d8(tex="----s---"), [128713, 128713, 128713, 99010, 128713, 128713, 128713, 128712], tags=["标准八面骰"])
    put("六面骰 F01 光滑", d6(tex="s-----"), [173334] * 2 + [173333] * 3 + [133333])
    put("六面骰 F01 粗糙", d6(tex="r-----"), [160000] * 5 + [200000])
    put("八面骰一面光滑一面粗糙，互为对面", d8(tex="s------r"))
    put("八面骰两面光滑、两面粗糙", d8(tex="ss---r-r"))
    put("八面骰八面全光滑：每面各吃一次对面系数，仍相等", d8(tex="ssssssss"), [125000] * 8)
    put("八面骰 E07 权重 2：2/9 与 1/9", d8(w="11111121"), [111111] * 6 + [222223, 111111], "2.3-a")
    put("八面骰 E08 权重 5：5/12 与 1/12", d8(w="11111115"), [83334, 83334] + [83333] * 5 + [416667], "2.3-a")
    put("八面骰权重 1–5 混合，E03 粗糙", d8(w="12345123", tex="--r-----"), None, ("2.3-a", "2.3-b"))
    put("八面骰两面黄金（权重 2）", d8(w="21111112", g="18"), [200000] + [100000] * 6 + [200000], "2.3-a")

    put("大数多来 八面骰看 8 点面：1.5/8.5", d8(), [117647] * 7 + [176471], "2.3-c", ["标准八面骰", "I04"], large=True)
    put("小数多来 八面骰看 1 点面：1.5/8.5", d8(), [176471] + [117647] * 7, "2.3-c", ["标准八面骰", "I05"], small=True)
    put("大数多来与小数多来同时：两端各 1.5/9", d8(), [166667] + [111111] * 6 + [166667], "2.3-c", ["标准八面骰", both], large=True, small=True)
    put("大数多来 八面骰没有 8 点面：最大的 7 点不算，不变", d8(p="12345677"), [125000] * 8, "2.3-c", ["I04"], large=True)
    put("大数多来 八面骰两面 8 点都加权：各 1.5/9", d8(p="12345688"), [111111] * 6 + [166667] * 2, "2.3-c", ["I04"], large=True)
    put("大数多来 六面骰看 6 点面", d6(), [153846] * 5 + [230770], "2.3-c", ["I04"], large=True)
    put("大数多来与小数多来同时 六面骰", d6(), [214286] + [142857] * 4 + [214286], "2.3-c", [both], large=True, small=True)
    put("大数多来 八面骰 E01 光滑：对面正是 8 点面，0.8×1.5=1.2", d8(tex="s-------"), [122642] * 4 + [122641] * 3 + [141509], ("2.3-b", "2.3-c"), ["I04"], large=True)
    put("大数多来 八面骰不等权重", d8(w="11111123"), None, "2.3-c", ["I04"], large=True)
    put("大数多来与小数多来 不等权重带纹理", d8(w="31121114", tex="-r----s-"), None, ("2.3-b", "2.3-c"), [both], large=True, small=True)

    r = "2.3-e"
    put("大数致胜 标准八面骰：从 1–3 搬 25 点，平分给 4–8 五种点数，各 +5 点", d8(), [41667, 41667, 41666] + [175000] * 5, r, ["标准八面骰", "C34"], c34=[1])
    put("小数出奇 标准八面骰：从 4–8 搬 25 点，1–3 各 +8.33 点", d8(), [208334, 208333, 208333] + [75000] * 5, r, ["标准八面骰", "C35"], c35=[1])
    put("钻石大数致胜 标准八面骰：1–3 只有 37.5 点，全部搬走", d8(), [0, 0, 0] + [200000] * 5, r, ["标准八面骰", "C34"], c34=[2])
    put("钻石小数出奇 标准八面骰：4–8 的 62.5 点全部搬走", d8(), [333334, 333333, 333333] + [0] * 5, r, ["标准八面骰", "C35"], c35=[2])
    put("大数致胜与小数出奇同时：抵消", d8(), [125000] * 8, r, ["标准八面骰", both], c34=[1], c35=[1])
    put("钻石大数致胜与一星小数出奇：净 75 点，封顶 37.5", d8(), [0, 0, 0] + [200000] * 5, r, ["标准八面骰", both], c34=[2], c35=[1])
    put("两张大数致胜：50 点封顶 37.5", d8(), [0, 0, 0] + [200000] * 5, r, ["C34"], c34=[1, 1])
    put("大数致胜 六面骰：4、5、6 各 +8.33 点", d6(), [83334, 83333, 83333] + [250000] * 3, r, ["C34"], c34=[1])
    put("小数出奇 八面骰两面 1 点：按点数平分，1 点的份额两面再分", d8(p="11245678"), [187500, 187500, 250000] + [75000] * 5, r, ["C35"], c35=[1])
    put("大数致胜 八面骰全是 4 点以上：没有可搬的，不变", d8(p="44556678"), [125000] * 8, r, ["C34"], c34=[1])
    put("小数出奇 八面骰没有 1–3：没有目标，不变", d8(p="44556678"), [125000] * 8, r, ["C35"], c35=[1])
    put("大数致胜加大数多来 标准八面骰", d8(), [34314] * 3 + [167647] * 4 + [226470], ("2.3-c", r), ["标准八面骰", both, "C34"], large=True, c34=[1])
    put("大数致胜 不等权重带纹理", d8(w="13111211", tex="s----r--"), None, ("2.3-b", r), ["C34"], c34=[1])
    put("小数出奇加大数多来 不等权重带纹理", d8(w="21131114", tex="--rs----"), None, ("2.3-b", "2.3-c", r), [both, "C35"], large=True, c35=[1])
    put("大数致胜、小数出奇、大数多来、小数多来四个同时：卡抵消，只剩道具", d8(), [166667] + [111111] * 6 + [166667], ("2.3-c", r), [both], large=True, small=True, c34=[1], c35=[1])
    put("大数致胜 八面骰只有一种高点数 7：25 点全给它", d8(p="11223377"), [83334, 83334, 83333, 83333, 83333, 83333] + [250000] * 2, r, ["C34"], c34=[1])
    rng = Rng(RANDOM_SEED + 1)
    for k in range(RANDOM_PROBABILITY):
        kind = "d8" if rng.percent(75) else "d6"
        faces = standard_faces(kind, weight=1)
        for f in faces:
            if rng.percent(35): f["pip"] = 1 + rng.below(max_pip(kind))
            if rng.percent(30): f["weight"] = 1 + rng.below(cfg["maxFaceWeight"])
            if rng.percent(20): f["texture"] = rng.pick(("smooth", "rough"))
        c34, c35 = ([1 + rng.below(2) for _ in range(rng.below(3))] if rng.percent(55) else [] for _ in range(2))
        put(f"随机概率 {k + 1}（种子 {RANDOM_SEED + 1}）", faces, None, "2.3", ["随机"], large=rng.percent(40), small=rng.percent(40), c34=c34, c35=c35)
    if mismatches:
        raise ValueError("hand-computed probabilities disagree with the reference:\n  " + "\n  ".join(mismatches))
    return {"probability": out}


# ---- the pure-function samples (GoldenFunctionsV117.json) -------------------------------------------------------------

def full_die(token, die_id, weights=""):
    """One die with weights for the afterScore vectors: the DSL of die_of, `weights` = the weight of every face as digits."""
    x = die_of(token)
    faces = [dict(f, weight=int(weights[i]) if weights else 1) for i, f in enumerate(x["faces"])]
    if x["weight"] is not None:
        next(f for f in faces if f["faceId"] == x["faceId"])["weight"] = x["weight"]
    return {"dieId": die_id, "faceId": x["faceId"], "lifetime": LIFETIME_TEMPORARY if x["temp"] else LIFETIME_PERMANENT, "glass": x["glass"], "faces": faces}


def build_functions(cfg):
    out, mismatches = OrderedDict((name, []) for name in PURE), []

    def put(name, desc, inp, want=None, rules=(), tags=(), open_=()):
        """`want`: hand-computed values, compared field by field (callables check a derived value)."""
        got = PURE[name](cfg, copy.deepcopy(inp))
        entry_id = f"{PURE_PREFIX[name]}-{len(out[name]) + 1:02d}"
        for key, value in (want or {}).items():
            actual = value[0](got) if isinstance(value, tuple) else got[key]
            expected = value[1] if isinstance(value, tuple) else value
            if actual != expected:
                mismatches.append(f"{entry_id} {desc}: hand-computed {key}={expected!r}, reference gives {actual!r}")
        entry = {"id": entry_id, "description": desc, "rules": [rules] if isinstance(rules, str) else list(rules), "tags": [tags] if isinstance(tags, str) else list(tags),
                 "handChecked": bool(want)}
        if open_:
            entry["readings"] = list(open_)
        entry.update({"input": inp, "expected": got})
        out[name].append(entry)

    # 2.5-c
    for kind, ranges in (("d6", ((1, 6), (1, 3), (4, 6))), ("d8", ((1, 8), (1, 4), (5, 8)))):
        for template, (lo, hi) in zip(("random", "low", "high"), ranges):
            put("templateRange", f"{kind} {template}：{lo}–{hi}", {"kind": kind, "templateId": template}, {"minPip": lo, "maxPip": hi}, "2.5-c", f"模板:{kind}")

    # 2.5-a / 2.5-b
    pips = lambda got: "".join(str(f["pip"]) for f in got["faces"])  # noqa: E731
    colours = lambda got: "".join(f["color"][0] for f in got["faces"])  # noqa: E731
    nd = lambda percent, template, kind, tickets: {"shopD8Percent": percent, "templateTicket": template, "kindTicket": kind, "faceTickets": [list(t) for t in tickets]}  # noqa: E731
    climb = lambda n, span: [((k % span), 39 if k % 2 else 40) for k in range(n)]  # noqa: E731
    put("newDie", "百分比 0：不抽种类票，六面骰，共 13 次随机", nd(0, 0, None, climb(6, 6)), {"kind": "d6", "templateId": "random", "randomDraws": 13, "pips": (pips, "123456"), "c": (colours, "brbrbr")},
        ("2.5-a", "2.5-b"), "百分比0")
    put("newDie", "百分比 50、票 50：八面骰，共 18 次随机", nd(50, 49, 50, climb(8, 8)), {"kind": "d8", "templateId": "random", "randomDraws": 18, "pips": (pips, "12345678"), "c": (colours, "brbrbrbr")},
        ("2.5-a", "2.5-b"), "种类票边界")
    put("newDie", "百分比 50、票 51：六面骰，共 14 次随机", nd(50, 0, 51, climb(6, 6)), {"kind": "d6", "randomDraws": 14}, ("2.5-a", "2.5-b"), "种类票边界")
    put("newDie", "百分比 50、票 1：八面骰，低点模板 1–4", nd(50, 50, 1, climb(8, 4)), {"kind": "d8", "templateId": "low", "pips": (pips, "12341234")}, ("2.5-b", "2.5-c"), "低点模板")
    put("newDie", "百分比 50、票 100：六面骰，低点模板 1–3", nd(50, 74, 100, climb(6, 3)), {"kind": "d6", "templateId": "low", "pips": (pips, "123123")}, ("2.5-b", "2.5-c"), "低点模板")
    put("newDie", "八面骰高点模板 5–8，同点 2 面：和 52，加价 1", nd(50, 75, 7, climb(8, 4)), {"kind": "d8", "templateId": "high", "pips": (pips, "56785678"), "price": 4}, ("2.5-b", "2.5-c", "2.5-d"), "高点模板")
    put("newDie", "六面骰高点模板 4–6，同点 2 面：和 30，加价 1", nd(0, 99, None, climb(6, 3)), {"kind": "d6", "templateId": "high", "pips": (pips, "456456"), "price": 4}, ("2.5-b", "2.5-c"), "高点模板")
    put("newDie", "百分比 100：总是八面骰，种类票照抽", nd(100, 10, 100, climb(8, 8)), {"kind": "d8", "randomDraws": 18}, ("2.5-a", "2.5-b"), "百分比100")

    # 2.5-d
    def quote(desc, kind, p, reds, price, tag, premiums):
        faces = [{"faceId": f["faceId"], "pip": int(v), "color": "red" if i < reds else "blue"} for i, (f, v) in enumerate(zip(standard_faces(kind), p))]
        full = dict({"highSum": 0, "smallSum": 0, "maxRepeat": 0, "sameColor": 0}, **{k: 1 for k in premiums})
        put("dieQuote", desc, {"faces": faces}, {"price": price, "premiums": full, "pipSum": sum(int(v) for v in p)}, "2.5-d", tag)

    quote("八面 点数和 40：加 1", "d8", "12456688", 4, 4, "报价:高和", ["highSum"])
    quote("八面 点数和 39：不加", "d8", "12356688", 4, 3, "报价:高和", [])
    quote("八面 点数和 22：加 1", "d8", "11223346", 4, 4, "报价:低和", ["smallSum"])
    quote("八面 点数和 23：不加", "d8", "11223347", 4, 3, "报价:低和", [])
    quote("八面 同一点数 3 面：加 1", "d8", "22245678", 4, 4, "报价:重复", ["maxRepeat"])
    quote("八面 同一点数 2 面：不加", "d8", "22345678", 4, 3, "报价:重复", [])
    quote("八面 同色 6 面：加 1", "d8", "12345678", 6, 4, "报价:同色", ["sameColor"])
    quote("八面 同色 5 面：不加（标准八面骰 3 红 5 蓝也是 3 金）", "d8", "12345678", 5, 3, "报价:同色", [])
    quote("八面 同色 6 面蓝：加 1", "d8", "12345678", 2, 4, "报价:同色", ["sameColor"])
    quote("八面 高和、重复、同色都有：6", "d8", "88888877", 8, 6, "报价:上限", ["highSum", "maxRepeat", "sameColor"])
    quote("八面 低和、重复、同色都有：6", "d8", "11111111", 0, 6, "报价:上限", ["smallSum", "maxRepeat", "sameColor"])
    quote("六面 点数和 24：加 1", "d6", "234456", 3, 4, "报价:六面", ["highSum"])
    quote("六面 点数和 23：不加", "d6", "134456", 3, 3, "报价:六面", [])
    quote("六面 点数和 13：加 1", "d6", "112234", 3, 4, "报价:六面", ["smallSum"])
    quote("六面 点数和 14：不加", "d6", "112334", 3, 3, "报价:六面", [])
    quote("六面 同色 5 面：加 1", "d6", "123456", 5, 4, "报价:六面", ["sameColor"])

    # 2.5-e
    d8s, d6s = [1, 2, 3, 4, 5, 6, 7, 8], [1, 2, 3, 4, 5, 6]
    low, spread = [0] * 8, [0, 39, 40, 99, 0, 39, 40, 99]
    summary = lambda got: [(d["pip"], d["kind"], "".join(f["color"][0] for f in d["faces"]), "".join(str(f["weight"]) for f in d["faces"])) for d in got["dice"]]  # noqa: E731
    one = lambda name, colour=None, gold=None: dict({"template": name}, **({"colorTickets": colour} if colour is not None else {}), **({"goldTickets": gold} if gold is not None else {}))  # noqa: E731
    put("specialDice", "五颗标准八面骰：名次 8、7、6…；第 1 颗 8 点、第 2 颗 7 点是八面，第 3 颗 6 点是六面", {"permanentDice": [d8s] * 5, "dice": [one("精铸骰", spread, [0, 0]), one("朱红骰"), one("琉璃骰", spread[:6])]},
        {"ranks": [8, 7, 6, 5, 4, 3, 2, 1], "dice": (summary, [(8, "d8", "rrbbrrbb", "22111111"), (7, "d8", "rrrrrrrr", "11111111"), (6, "d6", "rrbbrr", "111111")])}, "2.5-e", ("名次:8", "名次:7", "名次:6"))
    put("specialDice", "五颗标准六面骰：名次 6、5、4，全是六面", {"permanentDice": [d6s] * 5, "dice": [one("朱红骰"), one("精铸骰", spread[:6], [5, 4]), one("琉璃骰", low[:6])]},
        {"dice": (summary, [(6, "d6", "rrrrrr", "111111"), (5, "d6", "rrbbrr", "111122"), (4, "d6", "rrrrrr", "111111")])}, "2.5-e", "名次:6")
    put("specialDice", "鎏金骰仍是标准六面骰，六面金，不占名次：后面的朱红骰取第 1 名 8 点", {"permanentDice": [d8s] * 2, "dice": [one("鎏金骰"), one("朱红骰"), one("精铸骰", low, [7, 6])]},
        {"dice": (summary, [(None, "d6", "rbbrbb", "222222"), (8, "d8", "rrrrrrrr", "11111111"), (7, "d8", "rrrrrrrr", "11111122")])}, "2.5-e", ("名次:8", "名次:7", "鎏金骰"))
    put("specialDice", "混合：两颗八面、三颗六面，1–6 各 5 次并列取大，6 排第一，做成六面；7、8 各 2 次排在后面", {"permanentDice": [d8s, d8s, d6s, d6s, d6s], "dice": [one("朱红骰")]},
        {"ranks": [6, 5, 4, 3, 2, 1, 8, 7], "dice": (summary, [(6, "d6", "rrrrrr", "111111")])}, "2.5-e", "名次:6")
    put("specialDice", "八面都是 7 的骰子：只有一名，三颗都取 7；精铸第一次 8 选 1 抽到 E03，第二次 7 选 1 的下标 2 是 E04", {"permanentDice": [[7] * 8], "dice": [one("精铸骰", low, [2, 2]), one("琉璃骰", spread), one("朱红骰")]},
        {"ranks": [7], "dice": (summary, [(7, "d8", "rrrrrrrr", "11221111"), (7, "d8", "rrbbrrbb", "11111111"), (7, "d8", "rrrrrrrr", "11111111")])}, "2.5-e", "名次:7")
    put("specialDice", "没有永久骰：名次只有 6，六面骰", {"permanentDice": [], "dice": [one("朱红骰")]}, {"ranks": [6]}, "2.5-e", "没有永久骰", ["O-05"])

    # 2.4-b
    for kinds, ticket, top in ((["d6"] * 5, 5, 6), (["d6"] * 5, 0, 6), (["d6"] * 4 + ["d8"], 7, 8), (["d6"] * 4 + ["d8"], 6, 8), (["d8"] * 5, 0, 8), (["d6"], 3, 6), (["d8", "d6", "d6"], 5, 8)):
        put("starPip", f"持有 {kinds.count('d6')} 颗六面、{kinds.count('d8')} 颗八面：1–{top} 抽一个，票 {ticket}", {"heldDieKinds": kinds, "ticket": ticket}, {"candidates": top, "starPip": ticket + 1}, "2.4-b",
            "明星:混有八面" if {"d6", "d8"} <= set(kinds) else "明星:只有六面" if "d6" in kinds else "明星:只有八面")

    # 2.3-d, 2.3-c
    for kind, pip, legal in (("d8", 7, True), ("d8", 8, True), ("d8", 9, False), ("d8", 0, False), ("d8", 1, True), ("d6", 6, True), ("d6", 7, False), ("d6", 8, False)):
        put("remotePip", f"遥控 {kind} 指定 {pip} 点：{'可以' if legal else '不可以'}", {"kind": kind, "pip": pip}, {"legal": legal}, "2.3-d", "遥控")
    seven8, seven6 = [1, 2, 3, 4, 5, 6, 7, 7], [1, 2, 3, 4, 5, 5]
    for desc, dice, can, legal in (("标准八面骰有 8 点面", [d8s], True, True), ("八面骰最大只有 7：不能用", [seven8], True, False), ("八面骰最大 7，另一颗六面骰有 6 点面", [seven8, d6s], True, True),
                                   ("六面骰最大 5，八面骰有 6 没有 8：不能用", [seven6, [6] * 8], True, False), ("有 8 点面但不能再掷", [d8s], False, False), ("骰池是空的", [], True, False)):
        put("largePipItem", f"大数多来：{desc}", {"poolDice": dice, "canRoll": can}, {"legal": legal}, "2.3-c", "I04条件")

    # 2.2-a, 2.2-e: upgrades
    def upgrade(desc, up, faces, targets, legal, after, rules="2.2-a", tag="U08"):
        put("faceUpgrade", desc, {"upgradeId": up, "faces": faces, "targetFaceIds": targets}, {"legal": legal, "pips": (pips, after)}, rules, tag)

    full8, full6 = weighted_faces("d8"), weighted_faces("d6")
    upgrade("精雕 八面 E07 的 7 点升到 8", "U08", full8, ["E07"], True, "12345688")
    upgrade("精雕 八面 E08 已是 8 点：不合法", "U08", full8, ["E08"], False, "12345678")
    upgrade("精雕 八面 E06 的 6 点升到 7（六面骰的上限不管它）", "U08", full8, ["E06"], True, "12345778")
    upgrade("精雕 八面两面 E01、E07", "U08", full8, ["E07", "E01"], True, "22345688")
    upgrade("精雕 八面两面里有一面已是 8 点：整笔不合法", "U08", full8, ["E07", "E08"], False, "12345678")
    upgrade("精雕 六面 F06 已是 6 点：不合法", "U08", full6, ["F06"], False, "123456")
    upgrade("精雕 六面 F05 升到 6", "U08", full6, ["F05"], True, "123466")
    upgrade("削点 八面 E08 降到 7", "U09", full8, ["E08"], True, "12345677", "2.1-c", "U09")
    upgrade("削点 八面 E01 已是 1 点：不合法", "U09", full8, ["E01"], False, "12345678", "2.1-c", "U09")
    upgrade("镜像 八面 E08 复制到对面 E01", "U11", full8, ["E08"], True, "82345678", "2.2-e", "U11")
    upgrade("镜像 八面 E03 复制到对面 E06", "U11", full8, ["E03"], True, "12345378", "2.2-e", "U11")
    upgrade("镜像 八面 E05 与对面 E04 点数颜色都一样：不合法", "U11", weighted_faces("d8", p="12355678")[:3] + [dict(weighted_faces("d8", p="12355678")[3], color="blue")] + weighted_faces("d8", p="12355678")[4:],
            ["E05"], False, "12355678", "2.2-e", "U11")
    upgrade("镜像 六面 F02 复制到对面 F05", "U11", full6, ["F02"], True, "123426", "2.2-e", "U11")

    # 2.2: after one submission
    def after(desc, dice, cards, want, rules, tags, pool="", weights=None, start=0, open_=(), ordinal=0):
        """want: die id -> (kind, current face, the pips of all faces in id order) plus optional 'colors', 'weights', 'glass', 'rewritten',
        'dropped', 'count' entries."""
        made = [full_die(t, f"D{i + 1:03d}", (weights or {}).get(i, "")) for i, t in enumerate(dice.split())]
        pooled = [full_die(t, f"D{len(made) + i + 1:03d}") for i, t in enumerate(pool.split())]
        held = [{"instanceId": f"ctl_{i + 1:02d}", "definitionId": c.split(":")[0], "star": 2 if c.endswith(":d") else 1, "cultivationFacesChanged": start} for i, c in enumerate(cards.split())]
        die = lambda got, i: next(d for d in got["dice"] + got["pool"] if d["dieId"] == i)  # noqa: E731
        checks = {}
        for key, value in want.items():
            if key[0] == "D":
                checks[key] = (lambda got, key=key: (die(got, key)["kind"], die(got, key)["faceId"], pips(die(got, key))), value)
            elif key.startswith("colors"):
                checks[key] = (lambda got, key=key: colours(die(got, key[6:])), value)
            elif key.startswith("weights"):
                checks[key] = (lambda got, key=key: "".join(str(f["weight"]) for f in die(got, key[7:])["faces"]), value)
            elif key == "rewritten":
                checks[key] = (lambda got: {e["dieId"]: " ".join(e["faceIds"]) for e in got["rewrittenFaces"]}, value)
            elif key == "dropped":
                checks[key] = (lambda got: [f"{e['dieId']}:{e['faceId']}" for e in got["droppedChanges"]], value)
            elif key == "count":
                checks[key] = (lambda got: [e["after"] for e in got["cultivationFacesChanged"]], value)
            elif key == "glass":
                checks[key] = (lambda got: [d["glass"] for d in got["dice"]], value)
            else:
                raise ValueError(key)
        put("afterScore", desc, {"dice": made, "pool": pooled, "controllers": held, "submissionOrdinal": ordinal}, checks, rules, tags, open_)

    std8, std6 = "12345678", "123456"
    eight, sixes = "E01 E02 E03 E04 E05 E06 E07 E08", "F01 F02 F03 F04 F05 F06"
    a = "2.2-a"
    after("不断成长：8 与 6 已到各自上限，只有八面 7 升到 8", "E8b 6r E7b", "C36", {"D001": ("d8", "E08", std8), "D002": ("d6", "F06", std6), "D003": ("d8", "E07", "12345688"), "rewritten": {"D003": "E07"}, "count": [1]}, a, "C36")
    after("钻石不断成长：八面 7→8、六面 5→6、八面 2→5", "E7b 5r E2b", "C36:d", {"D001": ("d8", "E07", "12345688"), "D002": ("d6", "F05", "123466"), "D003": ("d8", "E02", "15345678"), "count": [3]}, a, "C36")
    after("缩小射线：八面 8→7", "E8b 1r", "C37", {"D001": ("d8", "E08", "12345677"), "D002": ("d6", "F01", std6), "count": [1]}, "2.1-c", "C37")
    after("养精蓄锐：留池八面 7→8、六面 5→6，八面 8 不变", "2b 4r", "C126", {"D003": ("d8", "E07", "12345688"), "D004": ("d6", "F05", "123466"), "D005": ("d8", "E08", std8), "count": [2]}, a, "C126", pool="E7b 5r E8b")
    after("养精蓄锐：留池八面 5→7，越过六面骰的上限", "2b 4r", "C126", {"D003": ("d8", "E05", "12347678"), "count": [1]}, a, "C126", pool="E5b")
    after("钻石养精蓄锐：八面设为 8、六面设为 6", "2b 4r", "C126:d", {"D003": ("d8", "E03", "12845678"), "D004": ("d6", "F02", "163456"), "count": [2]}, a, "C126", pool="E3b 2r")
    b = "2.2-b"
    after("移花接木 八面 8 写到六面 F03：6 点", "E8b 3r", "C127", {"D002": ("d6", "F03", "126456"), "colorsD002": "rbbrbb", "rewritten": {"D002": "F03"}, "count": [1]}, b, "C127:d8→d6")
    after("移花接木 八面红 7 光滑镀金写到六面 F05（原权重 3）：6 点、红、权重 4；来源的权重 5 不抄", "E7r:gold:smooth 5b", "C127", {"D002": ("d6", "F05", "123466"), "colorsD002": "rbbrrb", "weightsD002": "111141", "count": [1]},
          b, "C127:d8→d6", weights={0: "11111151", 1: "111131"})
    after("移花接木 六面 6 写到八面 E02：6 点", "6b E2r", "C127", {"D002": ("d8", "E02", "16345678"), "colorsD002": "rbbrbbrb", "count": [1]}, b, "C127:d6→d8")
    after("移花接木 目标原来是金面、来源不是：黄金去掉，权重不减", "3r E8b:gold", "C127", {"D002": ("d8", "E08", "12345673"), "colorsD002": "rbbrbbrr", "weightsD002": "11111112", "count": [1]}, b, "C127:d6→d8", weights={1: "11111112"})
    after("钻石移花接木 八面 8 写到六面与八面：6 与 8", "E8b 3r E5b", "C127:d", {"D002": ("d6", "F03", "126456"), "D003": ("d8", "E05", "12348678"), "count": [2]}, b, "C127:d8→d6")
    c = "2.2-c"
    after("骰子复制 八面给六面：第二颗变成八面骰，当前面是 E07，八面都算改写", "E7b 3r", "C07", {"D002": ("d8", "E07", std8), "rewritten": {"D002": eight}, "count": [8], "colorsD002": "rbbrbbbb"}, c, "C07:d8→d6")
    after("骰子复制 六面给八面：第二颗变成六面骰，当前面是 F03，六面都算改写", "3r E7b", "C07", {"D002": ("d6", "F03", std6), "rewritten": {"D002": sixes}, "count": [6], "colorsD002": "rbrrbb"}, c, "C07:d6→d8")
    after("骰子复制 跨种类带权重、纹理、黄金", "E8b:gold:rough 1r", "C07", {"D002": ("d8", "E08", std8), "weightsD002": "11311112", "count": [8]}, c, "C07:d8→d6", weights={0: "11311112"})
    after("骰子复制 跨种类：养成计数 20 加 8，封顶 24", "E7b 3r", "C07", {"count": [24]}, c, "C07:d8→d6", start=20)
    after("骰子复制 同种类八面：逐面照抄，当前面仍是自己的 E03，只有颜色不同的 E03 算改写", "E8b E3r", "C07", {"D002": ("d8", "E03", std8), "rewritten": {"D002": "E03"}, "count": [1]}, c, "C07:同种类")
    after("骰子复制 同种类六面照旧", "4r:p=444456 1r", "C07", {"D002": ("d6", "F01", "444456"), "rewritten": {"D002": "F01 F02 F03"}, "count": [3]}, c, "C07:同种类")
    after("骰子复制 跨种类：来源是玻璃骰，复制品也是玻璃", "E7b:glass 3r", "C07", {"D002": ("d8", "E07", std8), "glass": [True, True]}, c, "C07:d8→d6", open_=["O-03"])
    after("骰子复制 八面给六面，后接见五成群：指着旧 F03（朝上）的改到新的 E07", "E7b 3r", "C07 C122", {"D001": ("d8", "E07", "12345658"), "D002": ("d8", "E07", "12345658"), "dropped": [], "count": [8, 2]}, c, ("C07:d8→d6", "换算:朝上"))
    after("骰子复制 六面给八面，后接钻石见五成群：旧 E07→F03（朝上），旧 E02→F04（对面）", "3r E7b", "C07 C122:d", {"D001": ("d6", "F03", "125556"), "D002": ("d6", "F03", "125556"), "dropped": [], "count": [6, 4]}, c,
          ("C07:d6→d8", "换算:朝上", "换算:对面"))
    after("骰子复制 八面给六面，后接表里同色：旧 F04（对面）→新 E02，染成旧朝上面冻结的蓝", "E7r 3b", "C07 C118", {"D002": ("d8", "E07", std8), "colorsD002": "rbbrbbrb", "count": [8, 1]}, c, ("C07:d8→d6", "换算:对面"))
    after("骰子复制 八面给六面，后接钻石潜移默化：F01→E01、F05→E05、F06→E06、F04（对面）→E02；F02 的同号面 E02 已是对面，落空", "E7b 3r", "C07 C119:d",
          {"D002": ("d8", "E07", "33343378"), "dropped": ["D002:F02"]}, c, ("C07:d8→d6", "换算:同号", "换算:落空"))
    after("骰子复制 六面给八面，后接钻石潜移默化（写 5 点）：E01→F01、E03→F03、E06→F06、E04（对面）→F05；E02 的同号面 F02 已是朝上面，E07、E08 没有同号面，都落空", "2r E5b", "C07 C119:d",
          {"D002": ("d6", "F02", "525455"), "dropped": ["D002:E02", "D002:E07", "D002:E08"]}, c, ("C07:d6→d8", "换算:同号", "换算:落空"))
    after("骰子复制 六面给八面，后接潜移默化：旧八面朝上 7 点写到六面骰上按 6 点", "3r E7b", "C07 C119", {"D002": ("d6", "F03", "623656")}, c, ("C07:d6→d8", "换算:夹取"), open_=["O-02"])
    after("骰子复制 八面给六面，后接移花接木：第二颗已是八面骰，8 点原样", "E8b 3r", "C07 C127", {"D002": ("d8", "E08", std8), "count": [8, 0]}, c, ("C07:d8→d6", "换算:夹取"), open_=["O-02"])
    after("骰子复制 八面给六面，后接不断成长：两颗的 E07 都升到 8", "E7b 3r", "C07 C36", {"D001": ("d8", "E07", "12345688"), "D002": ("d8", "E07", "12345688"), "count": [8, 2]}, c, ("C07:d8→d6", "换算:朝上"))
    after("骰子复制 六面给八面，后接不断成长：6 点在六面骰上不再升", "6b E3r", "C07 C36", {"D001": ("d6", "F06", std6), "D002": ("d6", "F06", std6), "count": [6, 0]}, c, ("C07:d6→d8", "换算:朝上"))
    after("钻石骰子复制与钻石红色主义：复制成八面骰后，八面全染红", "E7b 3r", "C07:d C26:d", {"D002": ("d8", "E07", std8), "colorsD001": "r" * 8, "colorsD002": "r" * 8}, c, "C07:d8→d6", open_=["O-04"])
    after("骰子复制 本关第二次提交不触发", "E7b 3r", "C07", {"D002": ("d6", "F03", std6), "rewritten": {}, "count": [0]}, c, "C07:不触发", ordinal=1)
    d = "2.2-d"
    after("潜移默化：八面 E01、E02 写 7，六面 F01、F02 写 3", "E7b 3r", "C119", {"D001": ("d8", "E07", "77345678"), "D002": ("d6", "F03", "333456"), "count": [4]}, d, "C119")
    after("钻石潜移默化：八面七面写 8，六面五面写 3", "E8b 3r", "C119:d", {"D001": ("d8", "E08", "88888888"), "D002": ("d6", "F03", "333333"), "count": [12]}, d, "C119钻石")
    after("见五成群：八面 8→5、六面 2→5", "E8b 2r", "C122", {"D001": ("d8", "E08", "12345675"), "D002": ("d6", "F02", "153456"), "count": [2]}, d, "C122")
    after("二三其德：7→5、8→6、1→2、4→3（最低到 3）", "E7b E8r E1r E4b", "C123", {"D001": ("d8", "E07", "12345658"), "D002": ("d8", "E08", "12345676"), "D003": ("d8", "E01", "22345678"), "D004": ("d8", "E04", "12335678"),
          "count": [4]}, d, "C123")
    after("钻石二三其德：8→6，对面 E01 的 1→2", "E8b", "C123:d", {"D001": ("d8", "E08", "22345676"), "count": [2]}, d, "C123")
    after("表里同色：八面 E07 红染 E02，六面 F02 蓝的对面 F05 本来就蓝，不算改写", "E7r 2b", "C118", {"colorsD001": "rrbrbbrb", "rewritten": {"D001": "E02"}, "count": [1]}, "2.2-e", "C118")
    after("钻石表里同色：八面全染蓝，只有原来红的 E01、E04、E07 算改写", "E8b", "C118:d", {"colorsD001": "b" * 8, "rewritten": {"D001": "E01 E04 E07"}, "count": [3]}, "2.2-e", "C118")

    # 2.2-a: stage end
    def ending(desc, dice, sources, results, tag):
        made = [full_die(t, f"D{i + 1:03d}") for i, t in enumerate(dice.split())]
        held = [{"instanceId": f"ctl_{i + 1:02d}", "definitionId": s.split(":")[0], "star": 2 if s.endswith(":d") else 1} for i, s in enumerate(sources.split())]
        put("stageEndFaces", desc, {"dice": made, "sources": held}, {"pips": (lambda got: [pips(d) for d in got["dice"]], results.split())}, a, tag)

    ending("拔苗助长 标准八面骰 1、2、3 各 +1；标准六面骰同", "E1r 1r", "C120", "23445678 234456", "C120")
    ending("拔苗助长 八面骰的 6、7 点还能升：八面全 6 时改前三面", "E6r:p=66666666 6r:p=666666", "C120", "77766666 666666", "C120")
    ending("拔苗助长 只剩 E08 的 7 点能升", "E8r:up=1:p=88888887", "C120", "88888888", "C120")
    ending("钻石拔苗助长 标准八面骰连做 4 遍", "E1r", "C120:d", "56655678", "C120")
    ending("大事化小 标准八面骰 8、7、6 各 −1；六面骰 6、5、4 各 −1", "E1r 1r", "C121", "12345567 123345", "C121")
    ending("先拔苗助长、再大事化小，与卡的左右无关", "E1r", "C121 C120", "23445567", "C120+C121")

    # 2.2-a: C115
    def random_up(desc, dice, tickets, want, tag):
        put("randomUpgrades", desc, {"dice": [full_die(t, f"D{i + 1:03d}") for i, t in enumerate(dice.split())], "tickets": tickets},
            {"steps": (lambda got: [(s["faceCandidates"], s["faceId"], " ".join(s["legalUpgradeIds"]), s["upgradeId"]) for s in got["steps"]], want)}, a, tag)

    random_up("八面 E07（7 点红）：可染蓝、镀金、精雕；抽到精雕", "E1r", [[6, 2], [6, 1]], [(8, "E07", "U04 U06 U08", "U08"), (7, "E08", "U03 U06", "U06")], "C115")
    random_up("八面 E08 已是 8 点：没有精雕；六面 F06 也没有", "E1r 1r", [[7, 0], [12, 1]], [(14, "E08", "U03 U06", "U03"), (13, "F06", "U03 U06", "U06")], "C115")
    random_up("八面 E06 的 6 点可以精雕到 7", "E1r", [[5, 2]], [(8, "E06", "U03 U06 U08", "U08")], "C115")

    # 3-e, 3-f
    def growing(desc, card, start, hands, want, half=False, rules=("3-e",)):
        put("traitGrowth", desc, {"definitionId": card, "growth": start, "growthHalf": half, "hands": [[int(v) for v in h] for h in hands.split()]},
            {"steps": (lambda got: [(s["handMultAdd100"], s["growthAfter"]) for s in got["steps"]], want)}, rules, f"成长:{card}")

    growing("散兵游勇：四次提交触发三次，每次按成长前的读数", "C81", 0, "782 77 1 38", [(500, 100), (0, 100), (600, 200), (700, 300)])
    growing("顺水推舟：五连、八面五连 4–8、四连（不触发）、八连", "C83", 0, "12345 45678 1234 12345678", [(2000, 150), (2150, 300), (0, 300), (2300, 450)])
    growing("散兵游勇 成长减半：读数减半，成长照常", "C81", 100, "12 34 56", [(550, 200), (600, 300), (650, 400)], True, ("3-e", "3-f"))
    growing("顺水推舟 成长减半：150 的一半是 75", "C83", 150, "12345 34567 23456", [(2075, 300), (2150, 450), (2225, 600)], True, ("3-e", "3-f"))
    if mismatches:
        raise ValueError("hand-computed function values disagree with the reference:\n  " + "\n  ".join(mismatches))
    return out


# ---- the rules contract (what this file relies on in P0Config.json) ---------------------------------------------------

def check_config(cfg):
    problems = []

    def want(cond, what):
        if not cond:
            problems.append(what)

    want(cfg["configVersion"] == CONFIG_VERSION, "configVersion")
    want([dict(k) for k in cfg["dieKinds"]] == list(KINDS.values()), "dieKinds (2.1, 2.5-c, 2.5-d)")
    g = cfg["generation"]
    want(g["newDieTemplateWeights"] == {"random": 50, "low": 25, "high": 25} and g["redFaceChancePercent"] == 40, "generation templates / colours (2.5)")
    want((g["newDieBasePrice"], g["maxNewDieBasePrice"], g["highSumPremium"], g["smallSumPremium"], g["maxRepeatPremium"], g["sameColorPremium"]) == (3, 6, 1, 1, 1, 1), "prices (2.5-d)")
    want(card_params(cfg, "C34")["targetPips"] == [4, 5, 6, 7, 8] and card_params(cfg, "C35")["targetPips"] == [1, 2, 3], "C34 / C35 target pips (2.3-e)")
    want([card_params(cfg, c, s)["probabilityPointsPerSource"] for c in ("C34", "C35") for s in STARS] == [25, 100, 25, 100], "C34 / C35 points")
    want((cfg["smoothOppositeWeight100"], cfg["smoothOtherWeight100"], cfg["roughOppositeWeight100"], cfg["roughOtherWeight100"], cfg["temporaryPipBiasWeight100"]) == (80, 104, 120, 96, 150),
         "texture and item weights (2.3-b, 2.3-c)")
    want(card_params(cfg, "C67")["pips"] == [2, 4, 6] and card_params(cfg, "C66")["pips"] == card_params(cfg, "C17")["pips"] == [1, 2, 3], "C66 / C67 / C17 pips (2.4)")
    want(card_params(cfg, "C80")["pairSum"] == 7 and card_params(cfg, "C20")["lastActualCapacitySlotPip"] == card_params(cfg, "C71")["pip"] == 6, "C80 / C20 / C71 (2.4)")
    want([(s["id"], s["traitControllerId"] or None) for s in cfg["startingSets"]]
         == [(set_id, trait) for trait, (set_id, _, _) in sorted(SET_OF_TRAIT.items(), key=lambda kv: ("std", "red", "elite", "ladder", "pairs", "gold", "oct").index(kv[1][0]))], "startingSets and traits (4)")
    want([(card_params(cfg, c)["growthStart"], card_params(cfg, c)["growthEvent"]) for c in GROWING_TRAITS] == [(500, 100), (2000, 150)], "C81 / C83 growth")
    require(not problems, "P0Config.json does not match the rules text: " + "; ".join(problems))


# ---- coverage (RULES_DELTA 9.1 and the brief) -------------------------------------------------------------------------

def coverage(built):
    """Rows (clause, item, minimum, sample ids). Every row must reach its minimum."""
    cases, functions = built["cases"], dict(built["functions"], probability=built["probability"]["probability"])
    hand = [c for c in cases if c["source"] == "new"]
    cs = lambda *tags: [c["id"] for c in hand if all(t in c["tags"] for t in tags)]  # noqa: E731
    fs = lambda name, *tags: [e["id"] for e in functions[name] if all(t in e["tags"] for t in tags)]  # noqa: E731
    by_rule = lambda rule: ([c["id"] for c in hand if rule in c["rules"]]  # noqa: E731
                            + [e["id"] for name, entries in functions.items() for e in entries if rule in e["rules"]])
    rows = []

    def row(clause, item, least, found):
        rows.append((clause, item, least, found))

    for rule, text in (("2.2-a", "加点的上限看种类"), ("2.2-b", "移花接木跨种类写点"), ("2.2-c", "骰子复制"), ("2.2-d", "潜移默化、见五成群、二三其德"), ("2.2-e", "对面")):
        row("9.1 第 1 条", f"{rule} {text}", 2, by_rule(rule))
    row("9.1 第 1 条", "跨种类复制 八面→六面", 2, cs("2.2-c:d8→d6") + fs("afterScore", "C07:d8→d6"))
    row("9.1 第 1 条", "跨种类复制 六面→八面", 2, cs("2.2-c:d6→d8") + fs("afterScore", "C07:d6→d8"))
    p_rule = lambda rule, *tags: [e["id"] for e in functions["probability"] if rule in e["rules"] and all(t in e["tags"] for t in tags)]  # noqa: E731
    for rule in ("2.3-b", "2.3-c", "2.3-e"):
        row("9.1 第 2 条", f"{rule} 标准八面骰", 1, p_rule(rule, "标准八面骰"))
        row("9.1 第 2 条", f"{rule} 不等权重", 1, p_rule(rule, "d8", "不等权重"))
        row("9.1 第 2 条", f"{rule} 带纹理", 1, p_rule(rule, "d8", "带纹理"))
    row("9.1 第 2 条", "两种偏向同时存在", 2, fs("probability", "d8", "两种偏向"))
    for key, text in (("C12", "不要奇数"), ("C13", "就要奇数"), ("C14", "只要奇数"), ("C144", "偶数为王"), ("B13", "封奇"), ("C34", "大数致胜"), ("B16", "封大"), ("C17", "小鬼当家"), ("C35", "小数出奇"),
                      ("C66", "小小回声"), ("C67", "掷地有声"), ("C20", "66大顺"), ("C71", "幕后推手"), ("C49", "千年老二"), ("C155", "状元插金花"), ("C80", "天生一对"), ("C24", "我是状元"),
                      ("C92", "纯色主义"), ("C93", "始终如一"), ("B05", "出头鸟"), ("C108", "排头兵"), ("C72", "厚积薄发"), ("C33", "大数开路")):
        row("9.1 第 3 条", f"{text} {key} 含 7", 1, cs(f"2.4:{key}:7"))
        row("9.1 第 3 条", f"{text} {key} 含 8", 1, cs(f"2.4:{key}:8"))
    has_pip = lambda c, pip: any(d["pip"] == pip for d in c["input"]["dice"])  # noqa: E731
    for card, text in (("C142", "一条龙"), ("C159", "步步高升")):
        for pip in (7, 8):
            row("9.1 第 3 条", f"顺子、{text} {card} 含 {pip}", 1, [c["id"] for c in hand if any(t.startswith("run:") and t.endswith(card) for t in c["tags"]) and has_pip(c, pip)])
    row("9.1 第 3 条", "混用两种骰子的提交（手写）", 30, cs("mixed"))
    row("9.1 第 3 条", "混用两种骰子的提交（随机）", 1, [c["id"] for c in cases if c["source"] == "random" and "mixed" in c["tags"]])
    row("9.1 第 4 条", "2.4-a 混合，提交骰", 2, cs("2.4-a:混合", "2.4-a:提交"))
    row("9.1 第 4 条", "2.4-a 混合，留池骰", 2, cs("2.4-a:混合", "2.4-a:留池"))
    names = {"C25": "红运当头", "C103": "精兵简政", "C83": "顺水推舟", "C86": "三三得九", "C89": "金玉满堂", "C81": "散兵游勇"}
    for card, text in names.items():
        row("9.1 第 5 条", f"特性·{text} 触发", 3, cs(f"特性:{card}:触发"))
        row("9.1 第 5 条", f"特性·{text} 不触发", 3, cs(f"特性:{card}:不触发"))
        row("9.1 第 5 条", f"特性·{text} 与同类卡并存", 1, cs(f"特性:{card}:同类卡"))
    for card in GROWING_TRAITS:
        row("9.1 第 5 条", f"{names[card]} 成长至少 3 次", 3, cs(f"特性:{card}:成长") + fs("traitGrowth", f"成长:{card}"))
    for card in GROWING_TRAITS:
        row("9.1 第 5 条", f"成长减半 {names[card]}", 2, cs(f"特性:{card}:触发", "特性:成长减半"))
    for card in ("C86", "C103", "C89"):
        row("9.1 第 5 条", f"倍率减半 {names[card]}", 2, cs(f"特性:{card}:触发", "特性:倍率减半"))
    for card, text in (("C41", "百变模仿"), ("C47", "控制欲"), ("C151", "留白"), ("C152", "草根逆袭"), ("C161", "水涨船高")):
        row("9.1 第 5 条", f"{text} {card} 看不到特性", 1, cs(f"看不到特性:{card}"))
    for k in (5, 6, 7, 8):
        row("9.1 第 6 条", f"{k} 连", 2, cs(f"run:{k}"))
        row("9.1 第 6 条", f"{k} 连配一条龙", 1, cs(f"run:{k}:C142"))
        row("9.1 第 6 条", f"{k} 连配步步高升", 1, cs(f"run:{k}:C159"))
    row("交接包", "特性排在最左：明细次序", 2, cs("特性:次序"))
    row("交接包", "八面骰的模板范围", 3, fs("templateRange", "模板:d8"))
    for key, text in (("高和", "40 / 39"), ("低和", "22 / 23"), ("重复", "3 / 2"), ("同色", "6 / 5")):
        row("交接包", f"报价门槛 {key} {text}", 2, fs("dieQuote", f"报价:{key}"))
    for pip in (7, 8, 6):
        row("交接包", f"特制骰子名次取到 {pip}", 1, fs("specialDice", f"名次:{pip}"))
    row("交接包", "明星点数范围：只有六面骰", 1, fs("starPip", "明星:只有六面"))
    row("交接包", "明星点数范围：混有一颗八面骰", 1, fs("starPip", "明星:混有八面"))
    row("交接包", "随机样例", RANDOM_CASES, [c["id"] for c in cases if c["source"] == "random"])
    short = [f"{clause} {item}: {len(found)} < {least}" for clause, item, least, found in rows if len(found) < least]
    require(not short, "coverage gaps:\n  " + "\n  ".join(short))
    return rows


def compress(found):
    """T001 T002 T003 T007 -> T001–T003、T007; FU-01 FU-02 FU-03 -> FU-01–FU-03."""
    split = lambda i: (i.rstrip("0123456789"), int(i[len(i.rstrip("0123456789")):]))  # noqa: E731
    runs = []
    for i in found:
        prefix, number = split(i)
        if runs and split(runs[-1][-1]) == (prefix, number - 1):
            runs[-1].append(i)
        else:
            runs.append([i])
    return "、".join("、".join(r) if len(r) < 3 else f"{r[0]}–{r[-1]}" for r in runs)


def coverage_table(built):
    lines = ["| 出处 | 要求 | 至少 | 实有 | 样例 |", "| --- | --- | --- | --- | --- |"]
    return "\n".join(lines + [f"| {clause} | {item} | {least} | {len(found)} | {compress(found)} |" for clause, item, least, found in coverage(built)])


# ---- files ----------------------------------------------------------------------------------------------------------

def build(cfg):
    return {"cases": build_cases(cfg), "probability": build_probability(cfg), "functions": build_functions(cfg)}


def artifacts(cfg, built, old):
    cases, prob, functions = built["cases"], built["probability"], built["functions"]
    require(len({c["id"] for c in cases}) == len(cases), "duplicate case ids")
    header = {"schema": SCHEMA, "configVersion": cfg["configVersion"], "generator": "tools/v117_golden.py", "caseCount": len(cases),
              "casesBySource": dict(Counter(c["source"] for c in cases)), "functionCounts": {k: len(v) for k, v in prob.items()}, "shelfCount": 0, "unlockCount": 0,
              "oldSamples": {"file": "GoldenScoresV116.json", "note": "旧样例不重复收在本文件里；生成时用本参考全部重算，期望值逐字段相同（R-3、G1-1）。",
                             "cases": old["cases"], "functions": old["functions"], "shelf": old["shelf"], "unlock": old["unlock"], "changed": len(old["changed"])},
              "fieldNotes": FIELD_NOTES, "settledReadings": SETTLED_READINGS, "readingsDoc": "docs/specs/v117/G1_NOTES.md"}
    scores = base.render(header, cases, prob, [], [])
    dump = lambda o: json.dumps(o, ensure_ascii=False, separators=(",", ":"))  # noqa: E731
    head = {"schema": FUNCTIONS_SCHEMA, "configVersion": cfg["configVersion"], "generator": "tools/v117_golden.py", "counts": {k: len(v) for k, v in functions.items()},
            "notes": FUNCTION_NOTES, "settledReadings": SETTLED_READINGS, "readingsDoc": "docs/specs/v117/G1_NOTES.md"}
    lines = ["{" + ",\n".join(f"{dump(k)}:{dump(v)}" for k, v in head.items()) + ',\n"functions":{']
    for j, (name, entries) in enumerate(functions.items()):
        lines.append(f"{dump(name)}:[")
        lines.extend(dump(e) + ("," if i + 1 < len(entries) else "") for i, e in enumerate(entries))
        lines.append("]" + ("," if j + 1 < len(functions) else ""))
    lines.append("}}")
    return scores, "\n".join(lines) + "\n"


def verify():
    cfg = load_config()
    check_config(cfg)
    old = old_samples_check(cfg)
    require(not old["changed"], "old samples changed (stop and report, RULES_DELTA 9 R-3): " + ", ".join(f"{c['id']} {c['fields']}" for c in old["changed"][:20]))
    print(f"old samples: {old['cases']} cases, {old['functions']} function vectors, {old['shelf']} shelves, {old['unlock']} keychain runs: 0 fields changed")
    built = build(cfg)
    rows = coverage(built)
    cases = built["cases"]
    print(f"cases {len(cases)} " + str(dict(Counter(c["source"] for c in cases))) + f"; hand-checked {sum(c['handChecked'] for c in cases)}; "
          f"mixed submissions {sum('mixed' in c['tags'] for c in cases)}; probability {len(built['probability']['probability'])}")
    print("functions " + ", ".join(f"{k} {len(v)}" for k, v in built["functions"].items()) + f" = {sum(len(v) for v in built['functions'].values())}")
    print(f"coverage: {len(rows)} rows, all reached; samples on settled readings: "
          + str(dict(Counter(o for e in cases + [e for v in built["functions"].values() for e in v] for o in e.get("readings", ())))))
    return cfg, built, old


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "verify"
    require(mode in ("verify", "write", "check", "coverage"), "usage: v117_golden.py verify|write|check|coverage")
    if mode == "coverage":
        print(coverage_table(build(load_config())))
        return
    cfg, built, old = verify()
    if mode == "verify":
        return
    for path, text in zip((SCORES, FUNCTIONS_FILE), artifacts(cfg, built, old)):
        if mode == "write":
            path.write_text(text, encoding="utf-8", newline="\n")
            print(f"wrote {path.name} ({len(text.encode('utf-8'))} bytes, sha256 {hashlib.sha256(text.encode('utf-8')).hexdigest()})")
        else:
            require(path.exists() and path.read_bytes().decode("utf-8") == text, f"{path.name} differs from the generator")
            print(f"{path.name} matches the generator exactly")


if __name__ == "__main__":
    main()
