"""Independent p1.1.2 reference scorer, pure rule functions and golden vectors (docs/specs/v112/RULES_DELTA.md).

Written from the rules text and the configuration data only. It never reads or runs the game's C# code, its
tests or the balance simulator. It starts from tools/v111_golden.py (the previous reference, written the same
way): the ten scoring steps and everything p1.1.2 keeps are unchanged from there; the boss-modifier changes of
RULES_DELTA v112 sections 2-5 and the configuration contract of section 7.2 are re-derived from the text.

    python tools/v112_golden.py verify   # config contract, spec examples, build + coverage
    python tools/v112_golden.py write    # verify, then write GoldenScoresV112.json and the provenance file
    python tools/v112_golden.py check    # verify, then fail if the files on disk differ from `write`

GoldenScoresV111.json is read for its INPUTS only (frozen submissions). Its expected values were produced under
p1.1.1 and are never consulted.

Points where the rules text is silent or ambiguous are listed in docs/specs/v112/W4_OPEN_READINGS.md; the
reading used here is summarised in OPEN_READINGS below and copied into the vector file header.
"""
import copy
import hashlib
import json
import sys
from collections import Counter
from fractions import Fraction
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "DicePrototype" / "Assets" / "Game" / "Data"
# p1.1.3 (W8): the game's config moved on to p1.1.3, so the p1.1.2 vectors are rebuilt from the frozen copy of the
# shipped p1.1.2 config (byte-identical to the file they were built from, SHA-256 879f1cac...).
CONFIG = ROOT / "tools" / "balance_sim" / "baseline" / "P0Config.p1.1.2.json"
GOLDEN = DATA / "GoldenScoresV112.json"
SOURCE_VECTORS = ROOT / "tools" / "balance_sim" / "baseline" / "GoldenScoresV111.p1.1.1.json"
EVIDENCE = ROOT / "evidence" / "v112" / "rules" / "golden-provenance.json"
OPEN_READINGS_DOC = "docs/specs/v112/W4_OPEN_READINGS.md"
SCHEMA = "v112-golden-1"
CONFIG_VERSION = "p1.1.2"
RULES = [ROOT / p for p in (
    "docs/specs/v112/RULES_DELTA.md", "docs/specs/v112/UPDATE_PROPOSAL.md", "docs/specs/v111/RULES_DELTA.md",
    "docs/specs/v11/RULES_DELTA.md", "docs/specs/v10/RULES_SPEC.md", "docs/specs/v09/RULES_SPEC.md",
    "docs/specs/v08/RULES_DELTA.md", "docs/specs/P0_v0.6.md")]

LIFETIME_PERMANENT = "permanent"
LIFETIME_TEMPORARY = "stage_temporary"
ITEM_FACTOR_ID = "I09"
GOLD_ABILITY_ID = "U06"
MULT_ENCHANT_ID = "mult2"
BASE_ENCHANT_ID = "base10"
FACE_IDS = [f"F0{i}" for i in range(1, 7)]


def ids(text):
    return set(text.split())


def ordered(values):
    return sorted(values, key=lambda c: int(c[1:]))


# ---- card classes (unchanged in p1.1.2: "计分公式、卡牌……都不变", RULES_DELTA v112 §1) ----
REMOVED = ids("C04 C16 C23 C90 C128 C145")
ADD_FIXED = ids("C06 C08 C11 C14 C18 C28 C30 C32 C40 C46 C74 C75 C77 C81 C82 C83 C86 C88 C91 C102 C104 C105 C106 C144 C149 C153 C156")
ADD_COUNTED = ids("C19 C47 C49 C63 C137 C139 C141 C147 C148 C150 C151 C152")
ADD_GROWTH = ids("C51 C56 C57 C60 C61 C129 C132 C134")
MULT_FIXED = ids("C02 C09 C31 C33 C42 C101 C130 C138")
MULT_OTHER = ids("C53 C71 C87 C89 C103 C155")
MULT_GROWTH = ids("C54 C58 C100 C125")
BASE_GROWTH = ids("C55 C59 C62")
PER_DIE = ids("C10 C13 C17 C20 C39 C45 C92 C93 C94 C107")
BASE_HAND = ids("C27 C44 C48 C50 C70 C72 C76 C80 C108 C135")
HAND_ADD = ids("C84 C85 C142")
RETRIGGER = ids("C64 C65 C66 C67 C68 C69 C109 C143")
SWITCHES = ids("C03 C12 C24 C25 C29 C73 C146")
PLAN_ONLY = ids("C01 C07 C15 C26 C36 C37 C38 C43 C117 C118 C119 C122 C123 C124 C126 C127")
FACE_CARDS = ("C117", "C118", "C119", "C122", "C123", "C124", "C126", "C127")
GROWTH = ADD_GROWTH | MULT_GROWTH | BASE_GROWTH
SCORING = (ADD_FIXED | ADD_COUNTED | ADD_GROWTH | MULT_FIXED | MULT_OTHER | MULT_GROWTH | BASE_GROWTH | PER_DIE
           | BASE_HAND | HAND_ADD | RETRIGGER | SWITCHES | PLAN_ONLY | {"C41"})
ALWAYS = (ids("C01 C03 C09 C38 C42 C45 C46 C47 C49 C50 C53 C63 C64 C94 C101 C108 C117 C118 C119 C122 C123 C124 C141")
          | GROWTH)
CONDITIONAL = SCORING - ALWAYS - {"C41"}
CATEGORY = {"additive": ADD_FIXED | ADD_COUNTED, "multiplier": MULT_FIXED | MULT_OTHER,
            "base": (PER_DIE | BASE_HAND), "growth": GROWTH}

SMALL_HANDS = ("pair", "two_pair", "trips")
# RULES_DELTA v112 §3.5 / §5 / §7.2: the effect-code whitelist after the 14 deletions and 8 additions.
SCORING_EFFECTS = ("SealOdd", "SealHigh", "SealRed", "SealAlternate", "SealHighest", "SmallHandsOnly", "NoRepeatHand", "HandHalf",
                   "ZeroLevels", "LevelsDown", "NoRed", "NoBlue", "FirstHalf", "LaterHalf", "GrowthHalf", "EnchantSilence",
                   "MultiplierHalf", "BaseAddHalf", "PipFlip")
# BestHandOnly (B34 独木桥, second version, §4.6) acts after scoring, when the stage score is updated (§5 "计分外"): it never
# changes the score of one hand, so it is a session rule here and frozen B34 submissions score like a plain stage.
SESSION_EFFECTS = ("RollsDelta", "RollsFixed", "SubmissionsDelta", "CapacityDelta", "TargetPercent", "NoItems",
                   "TollPerRoll", "DisableRandomPerHand", "BestHandOnly")
RETIRED_EFFECTS = ("MustFill", "TaxPerDie", "NoReward", "GrowthFreeze", "NoStraight", "SealEven", "SealLow", "SealBlue", "SealFirst",
                   "LoseHalfGold", "HandDowngrade", "DisableLeftmost", "DisableRarity", "PipsOnly")
# §7.2. ShrinkingSubmissions (the first B34 design) was deleted with the W6 redesign (§3.5 "独木桥第二版") and is not a code any more.
NEW_EFFECTS = ("SealHighest", "TollPerRoll", "LevelsDown", "DisableRandomPerHand", "MultiplierHalf", "BestHandOnly", "BaseAddHalf", "PipFlip")
# The new effects that live inside the pure scorer (RULES_DELTA v112 §5); the other three are session rules (functions below).
NEW_SCORING_EFFECTS = ("SealHighest", "LevelsDown", "MultiplierHalf", "BaseAddHalf", "PipFlip")
RETIRED_MODIFIERS = ("B01", "B03", "B04", "B07", "B08", "B14", "B15", "B18", "B23")
ACTIVE_MODIFIERS = ("B02 B05 B06 B09 B10 B11 B12 B13 B16 B17 B19 B20 B21 B22 B24 B25 B26 B27 B28 B29 B30 B31 B32 B33 B34 B35 "
                    "B36 B37 B38 B39 B40").split()

# Readings chosen where the rules text is silent; the full text is in docs/specs/v112/W4_OPEN_READINGS.md.
OPEN_READINGS = {
    "W4-01": "旧输入（GoldenScoresV111.json）凡减益已退役的一律剔除；其余输入原样保留，不改写。disabledControllerIds 按冻结的“本关 ∪ 本手”名单原样计分；"
             "其中缴械的两张名单、万籁俱寂的两张名单与凡人的一张名单在 p1.1.2 正式局里不会出现（万籁俱寂第二版与凡人都不再失效卡牌；只能来自调试入口的本关名单），孤掷、独木桥等预算也按旧数值冻结。"
             "这些“正式局不会产生”的地方逐条写在 derivedFrom.notes，计分照常。",
    "W4-02": "釜底抽薪的逐骰加值“每一条”按“每个来源在这颗骰上的一次加值”算：同一颗骰上两张少就是多各 +15，分别减半为 +7、+7（合计 14，不是 15）。表里如一的对面点数加值同样减半。",
    "W4-03": "釜底抽薪的四类整手加值“各为一条”按“每一类一条”算：对穿肠、有钱真好、有也不交、稳稳分数各自先把所有来源相加，再减半取整（两张有也不交、空 1 格：30 → 15，不是 7 + 7）。"
             "controllerBaseAdds 每一项、每个触发的基础分附魔各自一条。",
    "W4-04": "釜底抽薪“封印骰仍为 0”在单减益的快照里无法构造（一关只有一个减益，B39 不带封印效果），没有出样例。",
    "W4-05": "方案与规格不一致处按 RULES_DELTA：釜底抽薪“合计减半、精确分数”→ 逐条向下取整（§4.7、A04）；过路费方案表“第 2、3 次投掷”→ 第 2 次起每次（§4.2）；"
             "乾坤颠倒方案表“牌型不变”理解为换算是一一对应、牌型结构不变，牌型照 §4.8 读换算后的点数。",
    "W4-06": "样例的 expected 沿用 v111-golden-1 的字段，没有 effectivePips、pairBaseAdd 等 ScoreBreakdown 字段；乾坤颠倒的换算由 pipContributions、redGroupKey、"
             "primaryHandId、触发名单等字段间接核对，四类整手加值由 baseTotal 核对。",
    "W4-07": "削级 / 返璞归真的降级量取减益的 amount（B24、B35 都是 3）；B35 的 amount 只作用于 LevelsDown（成长减半没有数量）。"
             "每手失效（只有 B25 缴械）只按 amount = 1 建模（规格没有定义多于 1 件时怎样不放回抽取）。"
             "万籁俱寂第二版（EnchantSilence + SealHighest，2026-11-29）的两个效果都没有数量，§3.3 不写 amount，不核对配置里的值。",
    "W4-08": "缴械的新样例：冻结名单恰有 min(1, 卡数) 张；校验时本手投掷次数按冻结名单计算，提交栏容量与本关提交次数按入关时（本关失效名单为空）计算（§4.4、A03）。"
             "万籁俱寂第二版不再每手失效，它的新样例名单为空。",
    "W4-09": "首领关目标的整除约束对所有 stageKind=boss 的关（含第 3 关 500）与配置里出现的每个 TargetPercent（160、250）检查，不按减益窗口筛选。",
    "W4-10": "纯函数与钥匙串模型的字段名、拒绝原因类别（not_rolled、not_locked、no_items、no_source）、命令 newHand / newStage 都是本文件自定的；"
             "撤回的判定顺序为：未掷 → 目标不是已锁骰 → 选择来源。windowCandidates 放宽到“用所有还没有的常规减益”时 relaxDistance 写 null。",
    "W4-11": "配置的 hint 文字与 §3 表“应对”列的措辞有差异（多处为同义改写），§7.2 只要求非空，本文件只检查非空。",
    "W4-12": "p1.1.1 的读法（docs/specs/v111/W4_OPEN_READINGS.md W4-01–W4-16）对未改动的计分部分继续适用；W4-17（凡人按稀有度失效）不再相关。",
    "W4-13": "已由规格采纳（§7.2）：displayName、description、shortText、hint 非空，details 可以为空串。",
    "W4-14": "W6 改窗口后（窄门 1–1、打回原形 3–5、乾坤颠倒 2–2），除窗口含 7 的 5 个外没有常规减益的窗口到达第 6 周期，"
             "所以第 7 周期放宽到 d = 1 永远不增加候选；交接包要的“第 7 周期放宽到 d = 1”无法构造，以 §2 新例（d = 1 不够、d = 2 补到 5 个）代替。第 6 周期的 d = 1 仍有两条样例。",
}

FIELD_NOTES = {
    "input": "沿用 v111-golden-1 的提交快照结构（RULES_DELTA v112 §7.3：快照不新增字段）。modifierId 为冻结的有效减益（已被破咒符或替罪羊解除时为空串、stageKind 仍为 boss）；"
             "乾坤颠倒、削级、凡人、釜底抽薪、出头鸟都从它读取。disabledControllerIds 是冻结的“本关 ∪ 本手”失效名单（本关在前，按卡列）。其余字段说明见 v111-golden-1。",
    "expected": "沿用 v111-golden-1 的计分明细字段，不增减。pipContributions、sealedDice、totalHandMult100、colorAdd100、multiplierFactors、controllerBaseAdds、"
                "enchantBaseAdd、baseTotal 等是 p1.1.2 规则下的值（凡人、釜底抽薪为减半后的值）。",
    "cases[].tags": "覆盖标签（自定）：§9 条目、§4 的“例”、以及“效果:effect / none / stack / mimic”（生效、不生效、同名叠加、百变模仿）。",
    "cases[].derivedFrom": "旧输入的来源：file、id、v111Source（该输入在 GoldenScoresV111.json 里的 source）、origin（v111 记录的更早来源，可空）、rewrites（恒为空：输入没有改写）、"
                           "notes（p1.1.2 正式局不会产生这份快照的原因；空数组表示可以产生）。",
    "functions.windowCandidates": "input {cycle 1–8, usedModifierIds}；expected {candidates（Ordinal 升序）, ticketCount（NextIndex 的参数）, relaxDistance（0 未放宽，1–6 放宽距离 d，"
                                  "null 为用所有还没有的常规减益）, allRemaining}。O09 重抽即 usedModifierIds 为整局计划的 8 个。",
    "functions.handDisableCandidates": "input {controllers [{instanceId, alive}]（卡列顺序）, stageDisabledIds, active（减益生效且未解除）, ticket（NextIndex 结果，不抽时为 null）}；"
                                       "expected {candidates, ticketCount（0 表示不抽票）, handDisabledIds}。",
    "functions.stageScoreAfter": "input {before（提交前的本关得分）, hand（这一手的得分）, active（独木桥生效且未解除）}；expected {score（这次有效提交后的本关得分）}。"
                                 "三个分数都是十进制整数串（不限位数，精确比较与相加）。",
    "functions.rollToll": "input {rollsUsed（本手已投次数）, active, amount, wallet}；expected {toll（下一次投掷的费用）, rejected, walletAfter（拒绝时不变）}。",
    "unlock": "input {state {lockedDieIds（锁定顺序）, rolled, freeUnlockUsed, unlockCardSourceId（最左的有效回心转意来源，无则 null）, keychains [{instanceId, usesRemaining}]（库存顺序）, noItems}, "
              "commands [{op:'unlock', dieId} | {op:'newHand'|'newStage', lockedDieIds, rolled, unlockCardSourceId, noItems}]}；expected {results [每条命令一项："
              "op, dieId, accepted, reason（接受时为空串）, source（{sourceId:'C154'|'I13', instanceId, usesBefore, usesAfter}，拒绝或换手时为 null）, lockedDieIds, keychains, "
              "keychainLeftInventory, freeUnlockUsed]}。",
    "selfNamed": "沿用 v111 的自定字段（redGroupKey、redMemberIndices、chosenGroupId、enchantBaseAdd、triggeredSourceIds、triggeredControllerIds、input.bindings、input.debug、"
                 "randomChoices[].ticket），以及本文件新增的 tags、derivedFrom.notes、functions 与 unlock 的全部字段名和拒绝原因类别。",
    "handChecked": "true 表示生成器里写有手算期望值并已与参考实现核对一致（handChecks 列出这些值）。",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


# p1.1.3 (W8): the frozen copy stands for the config the vectors were built from; headers keep that file's place, so
# GoldenScoresV112.json stays byte-identical (the p1.1.3 reference cites it).
CONFIG_RECORDED = "DicePrototype/Assets/Game/Data/P0Config.json"


def rel(path):
    if Path(path).resolve() == CONFIG.resolve():
        return CONFIG_RECORDED
    return Path(path).resolve().relative_to(ROOT).as_posix()


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def has_straight(values, length):
    run, last = 0, None
    for v in sorted(set(values)):
        run = run + 1 if last is not None and v == last + 1 else 1
        if run >= length:
            return True
        last = v
    return False


def modifier_of(cfg, modifier_id):
    """The configured modifier. Retired ids (RULES_DELTA v112 §3.5) are illegal input, as are retired effect codes."""
    if not modifier_id:
        return None
    require(modifier_id not in set(cfg.get("removedBossModifierIds", [])) and modifier_id not in RETIRED_MODIFIERS,
            f"retired boss modifier {modifier_id!r} (RULES_DELTA v112 §3.5): illegal input")
    found = [m for m in cfg["bossModifiers"] if m["id"] == modifier_id]
    require(len(found) == 1, f"unknown boss modifier {modifier_id!r}")
    unknown = set(found[0]["effects"]) - set(SCORING_EFFECTS) - set(SESSION_EFFECTS)
    require(not unknown, f"{modifier_id}: effect codes not covered by the rules text: {sorted(unknown)}")
    return found[0]


def effects_of(cfg, modifier_id):
    modifier = modifier_of(cfg, modifier_id)
    return set(modifier["effects"]) if modifier else set()


def final_score(base_total, hand_mult100, red_mult100, additive_total100, controller=Fraction(1), outside=Fraction(1)):
    """v111 §2: floor(B x H x R x (1 + A) x M x G), one floor at the very end. Returns (score, exact fraction)."""
    exact = (Fraction(base_total) * Fraction(hand_mult100, 100) * Fraction(red_mult100, 100)
             * Fraction(100 + additive_total100, 100) * Fraction(controller) * Fraction(outside))
    return exact.numerator // exact.denominator, exact


def halve_hand_mult(hand_mult100):
    """v111 §2 step 8: HandHalf divides the percent-unit multiplier with integer division, floor x1."""
    return max(100, hand_mult100 // 2)


def halve_factor(factor):
    """RULES_DELTA v112 §4.5: a controller-side factor f = p / q > 1 becomes 1 + (f - 1) / 2 = (p + q) / (2q); f <= 1 stays."""
    f = Fraction(factor)
    return Fraction(f.numerator + f.denominator, 2 * f.denominator) if f > 1 else f


def level_after(level, amount):
    """RULES_DELTA v112 §4.3: LevelsDown reads max(0, actual level - amount)."""
    return max(0, level - amount)


def flip_pip(pip):
    """RULES_DELTA v112 §4.8: PipFlip reads 7 - x (1<->6, 2<->5, 3<->4)."""
    return 7 - pip


def halve_add(amount):
    """RULES_DELTA v112 §4.7: BaseAddHalf halves one entry and floors it."""
    return amount // 2


def resolve_sources(instances, bindings, disabled):
    """Step 4: one source per alive instance, left to right. A mimic follows its frozen binding (the right
    neighbour when bindings is None) to the real owner; a disabled mimic or a disabled target has no ability."""
    by_id = {c["instanceId"]: c for c in instances}
    order = [c["instanceId"] for c in instances]

    def target_of(instance_id):
        if bindings is not None:
            return bindings.get(instance_id)
        at = order.index(instance_id)
        return order[at + 1] if at + 1 < len(order) else None

    sources = []
    for emitter in instances:
        owner, seen = emitter, set()
        dead = emitter["instanceId"] in disabled
        while owner is not None and owner["definitionId"] == "C41":
            require(owner["instanceId"] not in seen, "mimic cycle")
            seen.add(owner["instanceId"])
            owner = by_id.get(target_of(owner["instanceId"]))
            if owner is not None and owner["instanceId"] in disabled:
                dead = True
        if dead:
            owner = None
        sources.append({"emitter": emitter["instanceId"], "ability": owner["definitionId"] if owner else None,
                        "owner": owner["instanceId"] if owner else None, "state": owner or {},
                        "enchant": emitter["enchantmentId"]})
    return sources


def score(inp, cfg, drop_effect=None):
    """Score one frozen submission (public v112-golden-1 input). Returns (expected, info).

    `drop_effect` removes one effect code of the modifier; it exists for coverage analysis only."""
    ctl = {c["id"]: c for c in cfg["controllers"]}
    par = lambda cid: ctl[cid]["parameters"]  # noqa: E731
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

    sources = resolve_sources(instances, inp.get("bindings"), disabled)
    count = Counter(s["ability"] for s in sources if s["ability"])
    has = lambda cid: count[cid] > 0  # noqa: E731

    def growth_value(s):
        """v111 §5 / §5.1: start + catch-up + event growth; GrowthHalf halves only the event part."""
        grown = int(s["state"]["growth"])
        if "GrowthHalf" in fx:
            grown //= 2
        return par(s["ability"])["growthStart"] + int(s["state"]["growthCatchup"]) + grown

    # Submitted dice. A synthetic snapshot without six-face data carries the colour and gold of the face that is up.
    opposite = cfg["faceOpposites"]
    dice = []
    for d in inp["dice"]:
        faces = {f["faceId"]: f for f in d["faces"]}
        up = faces.get(d["faceId"])
        require(d["lifetime"] in (LIFETIME_PERMANENT, LIFETIME_TEMPORARY), f"unknown die lifetime {d['lifetime']!r}")
        dice.append({"p": d["pip"], "c": up["color"] if up else d["color"], "gold": up["gold"] if up else d["gold"],
                     "glass": d["glass"], "mono_color": bool(faces) and len({f["color"] for f in d["faces"]}) == 1,
                     "mono_pip": bool(faces) and len({f["pip"] for f in d["faces"]}) == 1,
                     "opposite": faces[opposite[d["faceId"]]]["pip"] if up else 0,
                     "die_id": d["dieId"], "face_id": d["faceId"], "faces": d["faces"], "up": up})
    n = len(dice)
    require(n >= 1, "empty submission")

    # Step 1 (v112 §4.8): PipFlip first, on submitted and pool dice; then the pip-changing cards. Faces keep their print.
    flip = "PipFlip" in fx
    pips = [flip_pip(d["p"]) if flip else d["p"] for d in dice]
    cols = [d["c"] for d in dice]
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

    # Step 2: same-pip hands, straight, structural primary hand, colour. LevelsDown / ZeroLevels change the levels read here.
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
    need = par("C29")["minimumStraightLength"] if has("C29") else cfg["minStraightLength"]
    straight_hit = has_straight(pips, need)
    straight = mult("straight") if straight_hit else 0
    structural = matched + (["straight"] if straight_hit else [])
    primary = max(structural, key=lambda h: hands[h]["structuralPriority"]) if structural else "scatter"
    color_id = "all_red" if red_n == n else "all_blue" if red_n == 0 else None
    color_add = 0
    if color_id:
        color_add = colors_def[color_id]["baseAdd100"] + colors_def[color_id]["addPerLevel100"] * color_level(color_id)
    if (color_id == "all_red" and "NoRed" in fx) or (color_id == "all_blue" and "NoBlue" in fx):
        color_add = 0
    spread = [i for i in range(1, n - 1) if cols[i] == "blue" and cols[i - 1] == "red" and cols[i + 1] == "red"]

    cap = inp["capacity"]
    pool = inp["pool"]
    pool_n = len(pool)
    pool_pips = [flip_pip(d["pip"]) if flip else d["pip"] for d in pool]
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
    red_bonus = 1 if has("C146") and red_members else 0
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

    # Held cards (v111 §4.2 C47 / C151 / C152, §6 "栏位"). Every instance in the snapshot is alive.
    held = len(instances)
    slotless = sum(1 for c in instances if c["enchantmentId"] == "slotless")
    free_cultivation = any(ctl[c["definitionId"]]["isCultivation"] and c["enchantmentId"] != "slotless" for c in instances)
    occupied = held - slotless - (1 if free_cultivation else 0)
    empty_slots = max(0, inp["ordinaryControllerSlots"] - occupied)
    common_n = sum(1 for c in instances if ctl[c["definitionId"]]["rarity"] == par("C152")["rarity"])
    fives = counts.get(5, 0)
    gold_dice = [i for i in range(n) if dice[i]["gold"]]
    zigzag = n >= par("C91")["minDice"] and all(pips[i] != pips[i + 1] for i in range(n - 1)) and all(
        (pips[i + 1] > pips[i]) != (pips[i + 2] > pips[i + 1]) for i in range(n - 2))

    def star_matches(s):
        star = int(s["state"].get("starPip") or 0)
        return sum(1 for v in pips if v == star)

    # C138: sources are judged left to right against the frozen wallet, each hit reserves the cost.
    gold_hit, budget = set(), wallet
    for s in sources:
        if s["ability"] == "C138" and budget >= par("C138")["goldCost"]:
            gold_hit.add(s["emitter"])
            budget -= par("C138")["goldCost"]

    def hit(s):
        cid = s["ability"]
        p = par(cid)
        if cid in ALWAYS: return True
        if cid == "C02": return red_n == 0
        if cid == "C06": return len(counts) >= p["minDistinct"]
        if cid == "C07": return ordinal == p["submissionOrdinal"] and n == p["requiredDice"] and pips[p["sourceIndex"]] != pips[p["targetIndex"]]
        if cid in ("C08", "C48"): return n < cap
        if cid == "C10": return p["pip"] in counts
        if cid == "C11": return counts.get(2, 0) >= p["requiredCounts"]["2"] and counts.get(3, 0) >= p["requiredCounts"]["3"]
        if cid == "C12": return changed_odd
        if cid == "C13": return any(v % 2 for v in pips)
        if cid == "C14": return all(v % 2 for v in pips)
        if cid == "C15": return bool(spread)
        if cid == "C17": return any(v in p["pips"] for v in pips)
        if cid == "C18": return red_n == n - red_n
        if cid == "C19": return min(pips) in (1, 2)
        if cid == "C20": return n == cap and pips[n - 1] == p["lastActualCapacitySlotPip"]
        if cid == "C24": return any(cols[i] == "red" and pips[i] == p["redGroupKeyFrom"] for i in range(n))
        if cid == "C25": return red_n > 0
        if cid == "C26": return n == p["requiredDice"]
        if cid == "C27": return pair_kinds > 0
        if cid == "C28": return pair_kinds >= p["minDistinctPairs"]
        if cid == "C29": return has_straight(pips, p["minimumStraightLength"])
        if cid in ("C30", "C31"): return max_same >= p["minSamePip"]
        if cid == "C32": return len(counts) == p["distinctPips"]
        if cid == "C33": return n >= p["minDice"] and pips[0] - pips[1] >= p["firstMinusSecondAtLeast"]
        if cid in ("C36", "C37"): return p["minDice"] <= n < cap
        if cid == "C39": return p["effectiveColor"] in cols
        if cid == "C40": return n >= 3 and pips[1] > pips[0] and pips[2] - pips[1] == pips[1] - pips[0]
        if cid == "C43": return primary != "scatter" and primary == previous
        if cid == "C44": return wallet > 0
        if cid == "C65": return n == cap
        if cid in ("C66", "C67"): return any(v in p["pips"] for v in pips)
        if cid in ("C68", "C102"): return chances == 1
        if cid == "C69": return red_n > 0
        if cid in ("C70", "C72", "C126", "C147"): return pool_n > 0
        if cid == "C71": return p["pip"] in pool_pips
        if cid == "C73": return red_n > 0 and pool_red > 0
        if cid == "C74": return pool_n >= n
        if cid == "C75": return rolls_used == p["maxRollsUsed"]
        if cid == "C76": return rolls_used >= 2
        if cid == "C77": return rolls_left == 0
        if cid == "C80": return sum_pairs(p["pairSum"]) > 0
        if cid == "C81": return primary == "scatter"
        if cid in ("C82", "C86"): return any(h in matched for h in p["handIds"])
        if cid in ("C83", "C142"): return straight_hit
        if cid in ("C84", "C85", "C87"): return max_same >= p["minSamePip"]
        if cid == "C88": return n >= p["minDice"] and len(counts) == n
        if cid == "C89": return bool(gold_dice)
        if cid == "C91": return zigzag
        if cid == "C92": return any(d["mono_color"] for d in dice)
        if cid == "C93": return any(d["mono_pip"] for d in dice)
        if cid == "C103": return permanent <= p["maxOwnedPermanentDice"]
        if cid == "C104": return n >= p["minDice"] and all(cols[i] != cols[i + 1] for i in range(n - 1))
        if cid == "C105": return 0 < red_n < n and all(c == "red" for c in cols[:red_n])
        if cid == "C106": return n >= p["minDice"] and pips == pips[::-1]
        if cid == "C107": return any(pips[i] == pips[i - 1] + 1 for i in range(1, n))
        if cid == "C109": return n % 2 == 1 and n >= p["minDice"]
        if cid == "C127": return n >= p["minDice"]
        if cid == "C130": return stage_kind == "boss"
        if cid == "C135": return inventory > 0
        if cid == "C137": return star_matches(s) > 0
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
    # BaseAddHalf (v112 §4.7): every per-die add of every source, every whole-hand kind, every base entry and every
    # base enchantment is halved and floored on its own. Pips, retriggers and the unused-roll bonus are not.
    cut = halve_add if "BaseAddHalf" in fx else (lambda a: a)

    # Step 5: per-die contribution = effective pip -> per-die adds -> C45 x3 -> C93 x3 per source -> glass x3.
    contributions = []
    for i in range(n):
        v = pips[i]
        for s in sources:
            a = s["ability"]
            if a == "C10" and pips[i] == par(a)["pip"]: v += cut(par(a)["perDieAdd"])
            elif a == "C13" and pips[i] % 2: v += cut(par(a)["oddPerDieAdd"])
            elif a == "C17" and pips[i] in par(a)["pips"]: v += cut(par(a)["perDieAdd"])
            elif a == "C20" and n == cap and i == n - 1 and pips[i] == par(a)["lastActualCapacitySlotPip"]: v += cut(par(a)["perDieAdd"])
            elif a == "C39" and cols[i] == par(a)["effectiveColor"]: v += cut(par(a)["perDieAdd"])
            elif a == "C92" and dice[i]["mono_color"]: v += cut(par(a)["perDieAdd"])
            elif a == "C94": v += cut(dice[i]["opposite"])
            elif a == "C107" and i >= 1 and pips[i] == pips[i - 1] + 1: v += cut(par(a)["perDieAdd"])
        for s in sources:
            if s["ability"] == "C45" and s["state"].get("activeColor") == cols[i]:
                v *= par("C45")["matchingDieContributionMultiplier"]
        for s in sources:
            if s["ability"] == "C93" and dice[i]["mono_pip"]:
                v *= par("C93")["dieContributionMultiplier"]
        if dice[i]["glass"]:
            v *= cfg["glassContributionMultiplier"]
        contributions.append(0 if sealed[i] else v)

    # Step 6: retriggers. A sealed die still records its count.
    retriggers = [0] * n
    for s in sources:
        a = s["ability"]
        if a == "C64":
            if par(a)["index"] < n: retriggers[par(a)["index"]] += par(a)["retriggers"]
        elif a == "C65":
            if n == cap: retriggers[n - 1] += par(a)["retriggers"]
        elif a in ("C66", "C67"):
            for i in range(n):
                if pips[i] in par(a)["pips"]: retriggers[i] += par(a)["retriggers"]
        elif a == "C68":
            if chances == 1:
                for i in range(n): retriggers[i] += par(a)["retriggers"]
        elif a == "C69":
            for i in red_members: retriggers[i] += par(a)["retriggers"]
        elif a == "C109":
            if n % 2 == 1 and n >= par(a)["minDice"]: retriggers[(n - 1) // 2] += par(a)["retriggers"]
        elif a == "C143":
            for i in range(n):
                if counts[pips[i]] == par(a)["requiredDice"]: retriggers[i] += par(a)["retriggers"]
    pip_sum = sum(contributions[i] * (1 + retriggers[i]) for i in range(n))

    # Step 7: base total. The four whole-hand kinds are one entry each (W4-03); base entries and enchantments one each.
    kinds = {"C27": hits["C27"] * pair_kinds * par("C27")["baseAddPerDistinctPairedPip"],
             "C44": hits["C44"] * wallet * par("C44")["baseAddPerFrozenGold"],
             "C48": hits["C48"] * (cap - n) * par("C48")["baseAddPerEmptySubmitSlot"],
             "C50": hits["C50"] * par("C50")["baseAdd"]}
    whole_adds = sum(cut(v) for v in kinds.values())
    base_adds = []
    for s in triggered:
        a, value = s["ability"], 0
        if a in BASE_GROWTH: value = growth_value(s)
        elif a == "C70": value = pool_n * par(a)["baseAddPerPoolDie"]
        elif a == "C72": value = sum(pool_pips) * par(a)["poolPipSumMultiplier"]
        elif a == "C76": value = (rolls_used - 1) * par(a)["baseAddPerExtraRoll"]
        elif a == "C80": value = sum_pairs(par(a)["pairSum"]) * par(a)["baseAddPerPair"]
        elif a == "C108": value = pips[par(a)["index"]] * par(a)["baseAddPerPip"]
        elif a == "C135": value = inventory * par(a)["baseAddPerItem"]
        value = cut(value)
        if value:
            base_adds.append({"emitterId": s["emitter"], "abilityId": a, "amount": str(value)})
    base_enchants = 0 if silent else sum(1 for s in triggered if s["enchant"] == BASE_ENCHANT_ID)
    enchant_base_add = base_enchants * cut(cfg["enchantRules"]["baseAdd"])
    base_total = (pip_sum + cfg["bonusPerUnusedRoll"] * rolls_left + whole_adds
                  + sum(int(e["amount"]) for e in base_adds) + enchant_base_add)

    # Step 8: hand multiplier, then NoRepeatHand, then HandHalf (integer division of the percent units).
    hand_add = sum(par(s["ability"])["handMultAdd100"] for s in triggered if s["ability"] in HAND_ADD)
    hand_before = max(100, group + straight + hand_add)
    hand = hand_before
    if "NoRepeatHand" in fx and primary != "scatter" and primary in inp["stageHandsUsed"]:
        hand = 100
    if "HandHalf" in fx:
        hand = halve_hand_mult(hand)

    # Step 9: the additive zone. Colour, each submitted gold face, base abilities, multiplier enchantments.
    def additive_amount(s):
        a = s["ability"]
        p = par(a)
        if a in ADD_FIXED: return p["additiveBonus100"]
        if a in ADD_GROWTH: return growth_value(s)
        if a == "C19": return p["minOneAdd100"] if min(pips) == 1 else p["minTwoAdd100"]
        if a == "C47": return held * p["additivePerController100"]
        if a == "C49": return fives * p["additivePerFive100"]
        if a == "C63": return permanent * p["additivePerPermanentDie100"]
        if a == "C137": return star_matches(s) * p["additivePerMatch100"]
        if a == "C139": return (wallet // p["goldPerStep"]) * p["additivePerGoldStep100"]
        if a == "C141": return p["initialAdditive100"] - p["decayPerClear100"] * int(s["state"]["growth"])
        if a == "C147": return pool_n * p["additivePerPoolDie100"]
        if a == "C148": return rolls_left * p["additivePerUnusedRoll100"]
        if a == "C150": return ordinal * p["additivePerPreviousSubmit100"]
        if a == "C151": return empty_slots * p["additivePerEmptyOrdinarySlot100"]
        if a == "C152": return common_n * p["additivePerCommon100"]
        return 0

    entry = lambda kind, ability, emitter, owner, die_index, value: {  # noqa: E731
        "kind": kind, "abilityId": ability, "emitterId": emitter, "stateOwnerId": owner, "dieIndex": die_index, "amount100": value}
    entries = []
    if color_add:
        entries.append(entry("color", color_id, None, None, -1, color_add))
    for i in gold_dice:
        entries.append(entry("gold", GOLD_ABILITY_ID, None, None, i, cfg["goldAdd100"]))
    for s in triggered:
        value = additive_amount(s)
        require(value >= 0, f"negative additive from {s['ability']}")
        if value:
            entries.append(entry("controller", s["ability"], s["emitter"], s["owner"], -1, value))
    enchant_adds = 0
    for s in triggered:
        if s["enchant"] == MULT_ENCHANT_ID and not silent:
            entries.append(entry("enchantment", MULT_ENCHANT_ID, s["emitter"], s["owner"], -1, cfg["enchantRules"]["scoreAdd100"]))
            enchant_adds += 1
    additive_total = sum(e["amount100"] for e in entries)

    # Controller-side factors, left to right. MultiplierHalf (v112 §4.5) halves each factor > 1 once, powers as a whole.
    random_units = {e["ownerInstanceId"]: e["units2"] for e in inp["randomChoices"]}

    def factor_of(s):
        a = s["ability"]
        p = par(a)
        if a in MULT_FIXED: return Fraction(p["scoreMultiplier100"], 100)
        if a in MULT_GROWTH: return Fraction(growth_value(s), 100)
        if a == "C49": return None if fives else Fraction(p["noFiveMultiplier100"], 100)
        if a == "C53": return Fraction(random_units[s["owner"]], 2)
        if a == "C71": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** pool_pips.count(p["pip"])
        if a == "C87": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** (max_same - p["minSamePip"] + 1)
        if a == "C89": return Fraction(p["stepNumerator"], p["stepDenominator"]) ** len(gold_dice)
        if a == "C103": return Fraction(p["strictScoreMultiplier100"] if permanent <= p["strictMaxOwnedPermanentDice"] else p["scoreMultiplier100"], 100)
        if a == "C155": return Fraction(p["enhancedScoreMultiplier100"] if counts.get(1, 0) >= p["minOnes"] else p["scoreMultiplier100"], 100)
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

    # Step 10: the part of the after-score plan that the frozen snapshot already decides.
    growth_changes = []
    for c in instances:
        if c["instanceId"] in disabled:
            continue
        d = c["definitionId"]
        change = lambda delta, halve=False: growth_changes.append(  # noqa: E731
            {"ownerInstanceId": c["instanceId"], "abilityId": d, "delta": delta, "reset": False, "halve": halve})
        if d == "C54" and previous:
            if primary == previous: change(par(d)["growthEvent"])
            else: change(0, True)
        elif d == "C55" or (d == "C56" and red_n == 0) or (d == "C57" and red_count >= par(d)["minRedGroup"]):
            change(par(d)["growthEvent"])

    # Face changes read the printed faces of the frozen dice, so PipFlip never changes them (v112 §4.8).
    face_changes = []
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
            p = par(a)
            if a == "C117":
                for i in ends:
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "gold", 1)
            elif a == "C118":
                for i in range(n):
                    change_face(s, dice[i]["die_id"], opposite[up[i]["faceId"]], "color", 0, up[i]["color"])
            elif a == "C119":
                for i in ends:
                    others = [f for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]) if f["pip"] != up[i]["pip"]]
                    for f in others[:p["facesPerDie"]]:
                        change_face(s, dice[i]["die_id"], f["faceId"], "pipSet", up[i]["pip"])
            elif a == "C122":
                for i in range(n):
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "pipSet", p["pip"])
            elif a == "C123":
                for i in range(n):
                    if up[i]["pip"] < min(p["pips"]):
                        change_face(s, dice[i]["die_id"], up[i]["faceId"], "pipDelta", p["lowPipDelta"])
                    elif up[i]["pip"] > max(p["pips"]):
                        change_face(s, dice[i]["die_id"], up[i]["faceId"], "pipDelta", p["highPipDelta"])
            elif a == "C124":
                for i in range(n):
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "weightDelta", p["delta"])
            elif a == "C126":
                for d in pool:
                    change_face(s, d["dieId"], d["faceId"], "pipDelta", p["delta"])
            elif a == "C127":
                src, die_id, face_id = up[p["sourceIndex"]], dice[n - 1]["die_id"], up[n - 1]["faceId"]
                change_face(s, die_id, face_id, "pipSet", src["pip"])
                change_face(s, die_id, face_id, "color", 0, src["color"])
                change_face(s, die_id, face_id, "texture", 0, src["texture"])
                change_face(s, die_id, face_id, "gold", 1 if src["gold"] else 0)

    # v111 §12.2 cultivationSourceBindings: old permanent-rewrite order C07 -> C26 -> C36/C37 -> C15 -> C38.
    binding = lambda s: {"abilityId": s["ability"], "emitterId": s["emitter"], "stateOwnerId": s["owner"]}  # noqa: E731
    cultivation = []
    for group_ids, every in ((("C07",), False), (("C26",), False), (("C36", "C37"), True), (("C15",), False), (("C38",), False)):
        found = [s for s in triggered if s["ability"] in group_ids]
        cultivation.extend(binding(s) for s in (found if every else found[:1]))

    # C43 requests clamp on the ACTUAL level (v112 §4.3), whatever LevelsDown or ZeroLevels read for scoring.
    requested = hits["C43"] * par("C43")["levelAddPerSource"]
    level_cap = cfg["debug"]["maxHandLevel"] if inp.get("debug") else cfg["maxHandLevel"]
    real = lambda d: [c["instanceId"] for c in instances if c["instanceId"] not in disabled and c["definitionId"] == d]  # noqa: E731
    grow_indices = [i for i in par("C36")["indices"] if i < n]
    plan = {
        "earnedGold": hits["C01"] * par("C01")["goldPerValidSubmission"],
        "goldSpent": par("C138")["goldCost"] * len(gold_hit),
        "copyFirstToSecond": hits["C07"] > 0,
        "dyeAllFacesRed": hits["C26"] > 0,
        "growthNetDelta": hits["C36"] * par("C36")["delta"] + hits["C37"] * par("C37")["delta"],
        "growthIndices": grow_indices if hits["C36"] + hits["C37"] > 0 else [],
        "redSpreadIndices": spread if hits["C15"] > 0 else [],
        "blueSpreadIndices": ([0] if n == 1 else [0, n - 1]) if hits["C38"] > 0 else [],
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
    }
    expected = {
        "score": str(total),
        "scoreNumerator": str(exact.numerator),
        "scoreDenominator": str(exact.denominator),
        "baseTotal": str(base_total),
        "pipSum": str(pip_sum),
        "pipContributions": contributions,
        "pipRetriggers": retriggers,
        "sealedDice": sealed,
        "controllerBaseAdds": base_adds,
        "enchantBaseAdd": enchant_base_add,
        "primaryHandId": primary,
        "chosenGroupId": chosen or "",
        "handMultAdd100": hand_add,
        "handMultBeforeModifier100": hand_before,
        "totalHandMult100": hand,
        "colorId": color_id or "",
        "colorAdd100": color_add,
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
    }
    info = {"sources": [[s["emitter"], s["ability"]] for s in sources], "triggered": [s["emitter"] for s in triggered],
            "kinds": {s["emitter"]: s["ability"] for s in sources}}
    return expected, info


# ---- pure rule functions (RULES_DELTA v112 §2, §4.2, §4.4, §4.6) ---------------------------------------------------

def is_final(m):
    return m["minCycle"] == 8 and m["maxCycle"] == 8


def window_candidates(cfg, cycle, used):
    """§2 steps 1-4 (and step 5 for O09 with `used` = the whole plan). Candidates in Ordinal order, equal chance."""
    mods = {m["id"]: m for m in cfg["bossModifiers"]}
    require(isinstance(cycle, int) and 1 <= cycle <= 8, f"cycle {cycle!r}")
    require(len(set(used)) == len(used), "duplicate used modifier ids")
    require(set(used) <= set(mods), f"used ids that are not current modifiers: {sorted(set(used) - set(mods))}")
    taken = set(used)
    relax, every = 0, False
    if cycle == 8:
        found = [i for i, m in mods.items() if is_final(m) and i not in taken]
    else:
        regular = [i for i, m in mods.items() if not is_final(m) and i not in taken]
        found = [i for i in regular if mods[i]["minCycle"] <= cycle <= mods[i]["maxCycle"]]
        if len(found) < 3:
            relax = None
            for d in range(1, 7):
                wider = [i for i in regular if mods[i]["minCycle"] <= cycle + d and mods[i]["maxCycle"] >= cycle - d]
                if len(wider) >= 3:
                    found, relax = wider, d
                    break
            if relax is None:
                found, every = regular, True
    found = sorted(found)  # Ordinal: str comparison of "Bnn"
    return {"candidates": found, "ticketCount": len(found), "relaxDistance": relax, "allRemaining": every}


def hand_disable_candidates(controllers, stage_disabled, active, ticket):
    """§4.4: alive cards not on the stage list, in card order; one effect-stream ticket NextIndex(count) picks the card."""
    stage = set(stage_disabled)
    require(len({c["instanceId"] for c in controllers}) == len(controllers), "duplicate instance ids")
    require(stage <= {c["instanceId"] for c in controllers}, "stage list must name cards of the card list")
    candidates = [c["instanceId"] for c in controllers if c["alive"] and c["instanceId"] not in stage]
    draws = bool(active) and bool(candidates)
    if draws:
        require(isinstance(ticket, int) and 0 <= ticket < len(candidates), f"ticket {ticket!r} outside NextIndex({len(candidates)})")
    else:
        require(ticket is None, "no ticket is drawn when there are no candidates or the modifier is not active")
    return {"candidates": candidates, "ticketCount": len(candidates) if draws else 0,
            "handDisabledIds": [candidates[ticket]] if draws else []}


def canonical_score(value, name):
    """A stage or hand score: a non-negative integer written as a canonical decimal string (ASCII digits, no sign, no
    leading zero). Python integers are unbounded, so comparison and addition are exact at any size (§4.6 "整数比较")."""
    require(isinstance(value, str) and value != "" and all(ch in "0123456789" for ch in value) and (value == "0" or value[0] != "0"),
            f"{name} must be a canonical non-negative decimal integer string, got {value!r}")
    return int(value)


def stage_score_after(before, hand, active):
    """§4.6: after a valid submission the stage score becomes max(stage score, this hand's score) while BestHandOnly is
    effective; otherwise (no B34, or lifted by the talisman or the scapegoat) the hand is added as usual."""
    b, h = canonical_score(before, "before"), canonical_score(hand, "hand")
    require(isinstance(active, bool), "active must be a boolean")
    return {"score": str(max(b, h) if active else b + h)}


def stage_chain(hands, active):
    """The stage score after each of `hands` in turn, starting from 0 when the stage starts (§4.6)."""
    score, seen = "0", []
    for hand in hands:
        score = stage_score_after(score, hand, active)["score"]
        seen.append(score)
    return seen


def roll_toll(rolls_used, active, toll_amount, wallet):
    """§4.2: the first roll of a hand is free; afterwards every roll costs `amount`; a wallet below it refuses the roll."""
    require(rolls_used >= 0 and toll_amount >= 1 and wallet >= 0, "rollToll input")
    toll = toll_amount if active and rolls_used >= 1 else 0
    rejected = toll > 0 and wallet < toll_amount
    return {"toll": toll, "rejected": rejected, "walletAfter": wallet if rejected else wallet - toll}


def run_unlock(state, commands):
    """v111 §8 UnlockDie (unchanged in p1.1.2), reduced to taking a locked die back. Returns one result per command."""
    st = copy.deepcopy(state)

    def check_state(s):
        require(len(set(s["lockedDieIds"])) == len(s["lockedDieIds"]), "duplicate locked dice")
        require(s["rolled"] or not s["lockedDieIds"], "a die can only be locked after the hand has rolled")
        require(all(1 <= k["usesRemaining"] <= 3 for k in s["keychains"]), "a keychain in the inventory has 1-3 uses")
        require(len({k["instanceId"] for k in s["keychains"]}) == len(s["keychains"]), "duplicate keychains")

    check_state(st)
    results = []
    for cmd in commands:
        result = {"op": cmd["op"], "dieId": cmd.get("dieId", ""), "accepted": True, "reason": "", "source": None, "keychainLeftInventory": False}
        if cmd["op"] in ("newHand", "newStage"):
            require(set(cmd) == {"op", "lockedDieIds", "rolled", "unlockCardSourceId", "noItems"}, f"{cmd['op']} fields")
            st.update(lockedDieIds=list(cmd["lockedDieIds"]), rolled=cmd["rolled"], freeUnlockUsed=False,
                      unlockCardSourceId=cmd["unlockCardSourceId"], noItems=cmd["noItems"])
            check_state(st)
        else:
            require(cmd["op"] == "unlock" and set(cmd) == {"op", "dieId"}, f"unknown command {cmd}")
            target = cmd["dieId"]
            usable = [k for k in st["keychains"] if k["usesRemaining"] > 0]
            if not st["rolled"]:
                result.update(accepted=False, reason="not_rolled")
            elif target not in st["lockedDieIds"]:
                result.update(accepted=False, reason="not_locked")
            elif st["unlockCardSourceId"] is not None and not st["freeUnlockUsed"]:
                st["freeUnlockUsed"] = True
                result["source"] = {"sourceId": "C154", "instanceId": st["unlockCardSourceId"], "usesBefore": None, "usesAfter": None}
            elif usable and not st["noItems"]:
                key = usable[0]
                before = key["usesRemaining"]
                key["usesRemaining"] -= 1
                result["source"] = {"sourceId": "I13", "instanceId": key["instanceId"], "usesBefore": before, "usesAfter": before - 1}
                if key["usesRemaining"] == 0:
                    st["keychains"] = [k for k in st["keychains"] if k is not key]
                    result["keychainLeftInventory"] = True
            elif usable:
                result.update(accepted=False, reason="no_items")
            else:
                result.update(accepted=False, reason="no_source")
            if result["accepted"]:
                st["lockedDieIds"] = [d for d in st["lockedDieIds"] if d != target]
        result.update(lockedDieIds=list(st["lockedDieIds"]), keychains=[dict(k) for k in st["keychains"]], freeUnlockUsed=st["freeUnlockUsed"])
        results.append(result)
    return {"results": results}


FUNCTIONS = {
    "windowCandidates": lambda cfg, i: window_candidates(cfg, i["cycle"], i["usedModifierIds"]),
    "handDisableCandidates": lambda cfg, i: hand_disable_candidates(i["controllers"], i["stageDisabledIds"], i["active"], i["ticket"]),
    "stageScoreAfter": lambda cfg, i: stage_score_after(i["before"], i["hand"], i["active"]),
    "rollToll": lambda cfg, i: roll_toll(i["rollsUsed"], i["active"], i["amount"], i["wallet"]),
}


# ---- legality of a frozen submission -------------------------------------------------------------------------------

def stage_budgets(cfg, controllers, bindings, modifier_id, hand_disabled, stage_disabled):
    """Rolls per hand use the cards enabled for this hand (stage list and hand list, v112 §4.4 "预算"); the submit
    capacity and the stage's submissions are fixed when the stage starts and only see the stage list (A03)."""
    par = {c["id"]: c["parameters"] for c in cfg["controllers"]}
    modifier = modifier_of(cfg, modifier_id)
    fx = set(modifier["effects"]) if modifier else set()
    amount = modifier["amount"] if modifier else 0
    every = set(hand_disabled) | set(stage_disabled)

    def abilities(off):
        return Counter(s["ability"] for s in resolve_sources(controllers, bindings, off) if s["ability"])

    def enchants(e, off):
        return 0 if "EnchantSilence" in fx else sum(1 for c in controllers if c["instanceId"] not in off and c["enchantmentId"] == e)

    hand_abilities, stage_abilities = abilities(every), abilities(set(stage_disabled))
    if "RollsFixed" in fx:
        rolls = amount
    else:
        rolls = max(1, cfg["totalRollsPerHand"] + enchants("roll1", every) + hand_abilities["C78"] + (amount if "RollsDelta" in fx else 0))
    chances = max(1, cfg["submissionsPerStage"] + enchants("submit1", set(stage_disabled)) + stage_abilities["C79"] - stage_abilities["C101"]
                  + (amount if "SubmissionsDelta" in fx else 0))
    delta = sum(stage_abilities[d] * par[d]["capacityDelta"] for d in ("C09", "C21", "C22"))
    capacity = min(cfg["maxSubmitCapacity"], max(1, cfg["initialSubmitCapacity"] + delta + (amount if "CapacityDelta" in fx else 0)))
    pinned = any(stage_abilities[d] for d in ("C09", "C21", "C22")) or "CapacityDelta" in fx
    return rolls, chances, capacity, pinned


INPUT_KEYS = {"dice", "pool", "capacity", "rollsRemaining", "rollsUsed", "submissionsRemainingBefore", "permanentDiceCount",
              "submissionOrdinal", "wallet", "redWave", "blueWave", "previousPrimary", "controllers", "handLevels", "colorLevels",
              "randomChoices", "stageKind", "modifierId", "disabledControllerIds", "stageHandsUsed", "inventoryCount",
              "ordinaryControllerSlots", "scoreItemMultiplier", "stageScoreBefore", "stageTarget", "bindings", "debug"}
CONTROLLER_KEYS = {"instanceId", "definitionId", "enchantmentId", "growth", "growthCatchup", "turnoverUnits2", "activeColor", "starPip"}


def occupied_slots(cfg, controllers):
    """v111 §6 "栏位": alive cards - slotless enchantments - one free slot for the leftmost cultivation card."""
    definitions = {c["id"]: c for c in cfg["controllers"]}
    slotless = sum(1 for c in controllers if c["enchantmentId"] == "slotless")
    free = any(definitions[c["definitionId"]]["isCultivation"] and c["enchantmentId"] != "slotless" for c in controllers)
    return len(controllers) - slotless - (1 if free else 0)


def validate(case_id, inp, cfg, synthetic_disabled=False, remote_allowed=False, carried=False):
    """A legal p1.1.2 frozen submission. Structural problems always raise. Problems that only say "a formal p1.1.2
    game would not produce this snapshot" raise for new cases and are returned as notes for carried inputs (W4-01)."""
    notes = []

    def need(cond, why):
        if not cond:
            raise ValueError(f"{case_id}: illegal case: {why}")

    def formal(cond, why):
        if not cond:
            if carried:
                notes.append(why)
            else:
                raise ValueError(f"{case_id}: illegal case: {why}")

    definitions = {c["id"]: c for c in cfg["controllers"]}
    non_submit = set(cfg["enchantRules"]["nonSubmitControllerIds"])
    hand_ids = {h["id"] for h in cfg["handDefinitions"]}
    color_ids = {c["id"] for c in cfg["colorDefinitions"]}
    debug = inp["debug"]
    need(set(inp) == INPUT_KEYS, f"input fields {sorted(set(inp) ^ INPUT_KEYS)}")
    need(isinstance(debug, bool), "debug")
    n, pool_n = len(inp["dice"]), len(inp["pool"])
    max_cap = cfg["debug"]["maxSubmitCapacity"] if debug else cfg["maxSubmitCapacity"]
    need(1 <= inp["capacity"] <= max_cap and 1 <= n <= inp["capacity"], "dice count / capacity")
    die_ids = [d["dieId"] for d in inp["dice"]] + [d["dieId"] for d in inp["pool"]]
    need(len(die_ids) == len(set(die_ids)), "die ids")
    synthetic = any(not d["faces"] for d in inp["dice"])
    for d in inp["dice"]:
        need(1 <= d["pip"] <= 6 and isinstance(d["glass"], bool) and d["lifetime"] in (LIFETIME_PERMANENT, LIFETIME_TEMPORARY), "die pip / lifetime")
        if d["faces"]:
            need(set(d) == {"dieId", "faceId", "pip", "glass", "lifetime", "faces"}, "die fields")
            need([f["faceId"] for f in d["faces"]] == FACE_IDS and d["faceId"] in FACE_IDS, "faces")
            need(all(set(f) == {"faceId", "pip", "color", "texture", "gold"} for f in d["faces"]), "face fields")
            need(all(1 <= f["pip"] <= 6 and f["color"] in ("red", "blue") and f["texture"] in ("none", "smooth", "rough")
                     and isinstance(f["gold"], bool) for f in d["faces"]), "face data")
            need(remote_allowed or d["pip"] == d["faces"][int(d["faceId"][2]) - 1]["pip"], "current pip differs from the face pip")
        else:
            need(carried, "a new case carries six faces")
            need(set(d) == {"dieId", "faceId", "pip", "glass", "lifetime", "faces", "color", "gold"} and d["faceId"] == ""
                 and d["color"] in ("red", "blue") and isinstance(d["gold"], bool), "synthetic die fields")
    for d in inp["pool"]:
        need(set(d) == {"dieId", "faceId", "pip", "color"} and 1 <= d["pip"] <= 6 and d["color"] in ("red", "blue") and d["faceId"] in FACE_IDS, "pool die")
    ctl = inp["controllers"]
    need(len(ctl) <= (cfg["debug"]["maxControllerInstances"] if debug else cfg["maxControllerInstances"]), "controller count")
    need(len({c["instanceId"] for c in ctl}) == len(ctl), "duplicate controller instance")
    for c in ctl:
        d = c["definitionId"]
        need(set(c) == CONTROLLER_KEYS, "controller fields")
        need(d in definitions, f"unknown or removed controller {d}")
        need(c["enchantmentId"] in ("none", "slotless", "base10", "mult2", "submit1", "roll1"), "enchantment")
        need(not (c["enchantmentId"] in ("base10", "mult2") and d in non_submit), "score enchant on a non-scoring controller")
        need(isinstance(c["growth"], int) and c["growth"] >= 0 and isinstance(c["growthCatchup"], int) and c["growthCatchup"] >= 0, "growth state")
        need(c["growthCatchup"] == 0 or d in GROWTH, "catch-up on a card that is not a growth card")
        need(c["growth"] == 0 or d in GROWTH or d == "C141", "growth on a card without growth")
        need(d != "C141" or c["growth"] < definitions["C141"]["parameters"]["expireGrowth"], "C141 is removed at this count")
        need(c["turnoverUnits2"] == 3, "turnoverUnits2 is no longer read and stays at its initial value")
        need(c["activeColor"] in (("red", "blue") if d == "C45" else ("",)), "activeColor")
        need(c["starPip"] in (range(1, 7) if d == "C137" else (0,)), "starPip")
    bindings = inp["bindings"]
    need(bindings is None or set(bindings) == {c["instanceId"] for c in ctl if c["definitionId"] == "C41"}, "bindings cover exactly the mimics")
    need(inp["stageKind"] in ("normal", "pressure", "boss"), "stageKind")
    modifier = modifier_of(cfg, inp["modifierId"])
    fx = set(modifier["effects"]) if modifier else set()
    need(modifier is None or inp["stageKind"] == "boss", "a modifier needs a boss stage")
    disabled = inp["disabledControllerIds"]
    need(disabled == [c["instanceId"] for c in ctl if c["instanceId"] in set(disabled)], "disabled ids must be existing instances in controller order")
    if not synthetic_disabled:
        if "DisableRandomPerHand" in fx:
            want = min(modifier["amount"], len(ctl))
            formal(len(disabled) == want, f"{inp['modifierId']} 每手开始时只抽 {modifier['amount']} 件：正式局的冻结名单应有 {want} 张，这里有 {len(disabled)} 张")
        else:
            formal(not disabled, f"{inp['modifierId'] or '没有生效的减益'}：p1.1.2 正式局没有失效名单（本关失效名单恒空，§4.4），这里有 {len(disabled)} 张")
    need(isinstance(inp["redWave"], bool) and isinstance(inp["blueWave"], bool) and not (inp["redWave"] and inp["blueWave"]), "waves")
    need(inp["scoreItemMultiplier"] in (0, 2), "scoreItemMultiplier")
    need(inp["wallet"] >= 0 and inp["previousPrimary"] in ({""} | hand_ids | {"scatter"}), "wallet / previousPrimary")
    need(isinstance(inp["stageScoreBefore"], str) and isinstance(inp["stageTarget"], str)
         and int(inp["stageScoreBefore"]) >= 0 and int(inp["stageTarget"]) > 0, "stage score / target")
    need(str(int(inp["stageScoreBefore"])) == inp["stageScoreBefore"] and str(int(inp["stageTarget"])) == inp["stageTarget"], "canonical decimal strings")
    max_level = cfg["debug"]["maxHandLevel"] if debug else cfg["maxHandLevel"]
    max_color = cfg["debug"]["maxColorLevel"] if debug else cfg["maxColorLevel"]
    need(all(e["handId"] in hand_ids and 1 <= e["level"] <= max_level for e in inp["handLevels"]), "hand levels")
    need(all(e["handId"] in color_ids and 1 <= e["level"] <= max_color for e in inp["colorLevels"]), "colour levels")
    # One fixed result per real, enabled C53; a disabled C53 draws nothing (v112 §4.4: "被抽中的 C53 本手不抽倍率票").
    owners = sorted(c["instanceId"] for c in ctl if c["definitionId"] == "C53" and c["instanceId"] not in set(disabled))
    table = definitions["C53"]["parameters"]["factorUnits2"]
    need(sorted(e["ownerInstanceId"] for e in inp["randomChoices"]) == owners, "one random choice per real enabled C53")
    for e in inp["randomChoices"]:
        need(e["units2"] in table and ("ticket" not in e or table[e["ticket"]] == e["units2"]), "random choice outside the ticket table")
    used, ordinal = inp["stageHandsUsed"], inp["submissionOrdinal"]
    need(len(set(used)) == len(used) and set(used) <= hand_ids and len(used) <= ordinal, "stageHandsUsed")
    need(inp["rollsUsed"] >= 1 and inp["rollsRemaining"] >= 0 and inp["submissionsRemainingBefore"] >= 1 and ordinal >= 0, "budgets")
    need(inp["permanentDiceCount"] >= 0 and inp["inventoryCount"] >= 0, "counts")
    if synthetic:
        notes.append("合成快照（p0.8.0 格式，没有六面数据）：不按正式局的预算与栏位核对")
        return notes
    permanent = inp["permanentDiceCount"]
    temporary = n + pool_n - permanent
    submitted_temporary = sum(1 for d in inp["dice"] if d["lifetime"] == LIFETIME_TEMPORARY)
    formal(0 <= permanent <= cfg["maxPermanentDice"] and n + pool_n <= cfg["maxActiveDice"], "骰子总数超过正式上限")
    formal(0 <= temporary <= cfg["maxTemporaryDice"], "临时骰数超过正式上限")
    formal(submitted_temporary <= temporary and temporary - submitted_temporary <= pool_n, "临时骰数与 permanentDiceCount 不一致")
    stage_off = set(disabled) if synthetic_disabled else set()
    rolls, chances, capacity, pinned = stage_budgets(cfg, ctl, bindings, inp["modifierId"], set(disabled), stage_off)
    formal(not pinned or inp["capacity"] == capacity, f"提交栏容量 {inp['capacity']} 与 p1.1.2 入关时的容量 {capacity} 不一致")
    formal(pinned or inp["capacity"] >= capacity, f"提交栏容量 {inp['capacity']} 小于 p1.1.2 入关时的容量 {capacity}（关内只有扩容符能改容量）")
    formal(inp["rollsUsed"] + inp["rollsRemaining"] >= rolls, f"本手投掷预算 {inp['rollsUsed'] + inp['rollsRemaining']} 少于 p1.1.2 的每手投掷次数 {rolls}")
    formal(inp["submissionsRemainingBefore"] <= chances and ordinal == chances - inp["submissionsRemainingBefore"],
           f"提交次数与 p1.1.2 入关时的本关提交次数 {chances} 不一致")
    live = [c["definitionId"] for c in ctl if c["instanceId"] not in set(disabled)]
    formal("C131" not in live or inp["stageKind"] != "boss", "真实的替罪羊在首领关开始时自毁")
    formal("C136" not in live or temporary >= 1, "雇佣兵入关时给一颗临时骰")
    formal("NoItems" not in fx or not (inp["redWave"] or inp["blueWave"] or inp["scoreItemMultiplier"]), "徒手时不能用道具")
    formal(inp["inventoryCount"] <= cfg["maxConsumableSlots"], "道具数超过道具槽")
    slotless = sum(1 for c in ctl if c["enchantmentId"] == "slotless")
    free = any(definitions[c["definitionId"]]["isCultivation"] and c["enchantmentId"] != "slotless" for c in ctl)
    formal(cfg["initialControllerSlots"] <= inp["ordinaryControllerSlots"] <= cfg["maxOrdinaryControllerSlots"]
           and len(ctl) - slotless - (1 if free else 0) <= inp["ordinaryControllerSlots"], "普通栏位数超出正式范围")
    formal(ordinal == 0 or inp["previousPrimary"] == "scatter" or inp["previousPrimary"] in used, "上一主牌型与本关已用牌型不一致")
    return notes


# ---- the inputs of GoldenScoresV111.json, recomputed under p1.1.2 --------------------------------------------------

def carried_cases(cfg):
    """Every input of GoldenScoresV111.json whose modifier still exists, unchanged, scored under p1.1.2.
    Only `id`, `source`, `description`, `cardId`, `family`, `derivedFrom.file/id` and `input` are read."""
    content = load(SOURCE_VECTORS)
    require(content.get("schema") == "v111-golden-1" and content.get("configVersion") == "p1.1.1", "GoldenScoresV111.json header")
    retired = set(cfg["removedBossModifierIds"])
    cases, infos, excluded = [], [], []
    for old in content["cases"]:
        inp = copy.deepcopy(old["input"])
        modifier_id = inp["modifierId"]
        if modifier_id in retired:
            excluded.append({"file": rel(SOURCE_VECTORS), "id": old["id"], "v111Source": old["source"], "modifierId": modifier_id,
                             "reason": f"减益 {modifier_id} 已在 p1.1.2 删除（RULES_DELTA v112 §3.5），输入里出现即为非法",
                             "description": old["description"]})
            continue
        case_id = f"V111-{old['id']}"
        remote = any(d["faces"] and d["pip"] != next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]) for d in inp["dice"])
        notes = validate(case_id, inp, cfg, remote_allowed=remote, carried=True)
        expected, info = score(inp, cfg)
        origin = old.get("derivedFrom")
        case = {"id": case_id, "description": f"V111 样例 {old['id']} 的输入按 p1.1.2 重算（原说明按 p1.1.1 写成：{old['description']}）",
                "source": SOURCE_VECTORS.name}
        case.update({k: old[k] for k in ("cardId", "family") if k in old})
        case.update({"derivedFrom": {"file": rel(SOURCE_VECTORS), "id": old["id"], "v111Source": old["source"],
                                     "origin": {"file": origin["file"], "id": origin["id"]} if origin else None,
                                     "rewrites": [], "notes": notes},
                     "handChecked": False, "input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
    return cases, infos, excluded, len(content["cases"])


# ---- new scoring cases ---------------------------------------------------------------------------------------------

PAIR = "3b 3b 5b 4r 2b"    # 17 pips, one pair, mixed colours, one red, capacity 5 filled -> 34
BLUE = "3b 3b 5b 6b 2b"    # 19 pips, pair, all blue (+0.25)                                -> 47
RED3 = "4r 4r 4r 2b 6b"    # 20 pips, trips, red group 3 (x2)                               -> 160
STR = "1r 2b 3b 4r 5b"     # 15 pips, straight x10                                          -> 150
FULL = "3b 3b 3b 5b 5b"    # 19 pips, full house, all blue                                  -> 142
ALLR = "4r 4r 1r"          # 9 pips, pair, all red (+0.5), group 2                          -> 27

# RULES_DELTA v112 §9 rows that belong to the pure scorer, and the §4 examples. Every tag needs a case.
SPEC9_SCORING_TAGS = (
    ["出头鸟:唯一最大", "出头鸟:并列取最左", "出头鸟:单颗", "出头鸟:不要奇数", "出头鸟:黄金与再计",
     "削级:等级0-3", "削级:等级>3", "削级:颜色", "削级:同点组改选", "削级:C43实际等级上限", "返璞归真:成长与降级",
     "缴械:每手重抽", "缴械:候选为空", "缴械:模仿者失效", "缴械:被模仿者失效", "缴械:C53不抽票", "缴械:投掷附魔少算", "缴械:C78少算",
     "缴械:提交次数不变", "缴械:容量不变", "缴械:破咒符清空",
     # §9 万籁俱寂 row (second version, 2026-11-29): silence and SealHighest together, the leftmost of a tie, a gold face
     # and retriggers on the sealed die, a slotless enchantment that keeps working.
     "万籁俱寂:静默与封印同时", "万籁俱寂:并列取最左", "万籁俱寂:黄金面", "万籁俱寂:再计", "万籁俱寂:不占栏位照常",
     "凡人:固定倍率", "凡人:成长倍率", "凡人:次方因子", "凡人:×0.5不变", "凡人:模仿", "凡人:灵光一闪",
     "釜底抽薪:逐骰多条取整", "釜底抽薪:玻璃照乘", "釜底抽薪:始终如一照乘", "釜底抽薪:整手四类", "釜底抽薪:成长基础分",
     "釜底抽薪:附魔15→7", "釜底抽薪:再计",
     "乾坤颠倒:提交骰", "乾坤颠倒:留池骰", "乾坤颠倒:牌型", "乾坤颠倒:红组", "乾坤颠倒:明星点数", "乾坤颠倒:表里如一不变",
     "乾坤颠倒:始终如一不变", "乾坤颠倒:遥控骰子"]
    + ["§4.1例", "§4.3例", "§4.4例", "§4.5例×3", "§4.5例×2.5", "§4.5例次方", "§4.5例×0.5", "§4.7例", "§4.8例"])
INTERACTIONS = ("effect", "none", "stack", "mimic")


def build_new_cases(cfg):
    """Hand-written cases for RULES_DELTA v112 §4 examples and the scoring rows of §9."""
    std = cfg["diceDefinition"]["faces"]
    names = {"r": "red", "b": "blue"}
    definitions = {c["id"]: c for c in cfg["controllers"]}
    table53 = definitions["C53"]["parameters"]["factorUnits2"]
    cases, infos, mismatches = [], [], []
    counter = [0]

    def die(pip, color=None, face=None, pips=None, colors=None, tex=None, gold=(), glass=False, remote=False, temp=False):
        """One submitted die. `pip` is the current pip; `color` repaints the face that is up."""
        faces = [{"faceId": f["faceId"], "pip": f["pipValue"], "color": f["colorId"], "texture": f["texture"], "gold": f["isGold"]} for f in std]
        for i, v in enumerate(pips or []):
            faces[i]["pip"] = v
        for i, ch in enumerate(colors or ""):
            faces[i]["color"] = names[ch]
        if face is None:
            face = pip if faces[pip - 1]["pip"] == pip else 1 + [f["pip"] for f in faces].index(pip)
        if color:
            faces[face - 1]["color"] = names[color]
        for k, t in (tex or {}).items():
            faces[k - 1]["texture"] = t
        for k in gold:
            faces[k - 1]["gold"] = True
        return {"faceId": f"F0{face}", "pip": pip, "glass": glass, "faces": faces, "remote": remote, "temp": temp}

    def dice(text):
        """'6b:gold:glass 3r:mono' -> dice. Flags: smooth, rough, gold, glass, mono (six faces of this colour), same (six faces of this pip), temp."""
        out = []
        for token in text.split():
            head, *flags = token.split(":")
            pip, color = int(head[0]), head[1]
            require(set(flags) <= {"smooth", "rough", "gold", "glass", "mono", "same", "temp"}, token)
            out.append(die(pip, color, face=pip, pips=[pip] * 6 if "same" in flags else None, colors=color * 6 if "mono" in flags else None,
                           tex={pip: "smooth"} if "smooth" in flags else {pip: "rough"} if "rough" in flags else None,
                           gold=(pip,) if "gold" in flags else (), glass="glass" in flags, temp="temp" in flags))
        return out

    def cards(text):
        out = []
        for i, token in enumerate(text.split()):
            head, *mods = token.split(":")
            e = {"instanceId": f"ctl_{i + 1:02d}", "definitionId": head, "enchantmentId": "none", "growth": 0, "growthCatchup": 0,
                 "turnoverUnits2": 3, "activeColor": "", "starPip": 0}
            for m in mods:
                if m.startswith("g="): e["growth"] = int(m[2:])
                elif m.startswith("k="): e["growthCatchup"] = int(m[2:])
                elif m.startswith("s="): e["starPip"] = int(m[2:])
                elif m in ("red", "blue"): e["activeColor"] = m
                else: e["enchantmentId"] = m
            out.append(e)
        return out

    def add(desc, d, c="", p="", s=None, chk=None, plan=None, tag=(), cap=None, rr=0, ru=None, srb=None, ordinal=None,
            perm=None, wallet=0, wave=False, bwave=False, prev=None, lv=None, clv=None, rnd=(), kind=None, mod="", pick=None, dis=None,
            used=None, inv=0, slots=None, item=0, before="0", target="160", debug=False, bind=None):
        d = dice(d) if isinstance(d, str) else d
        controllers = cards(c)
        pool = [{"pip": int(t[0]), "color": names[t[1]]} for t in p.split()]
        n = len(d)
        counter[0] += 1
        case_id = f"Y{counter[0]:03d}"
        fx = effects_of(cfg, mod)
        if dis is not None:
            disabled = list(dis)
        elif "DisableRandomPerHand" in fx and controllers:
            drawn = hand_disable_candidates([{"instanceId": x["instanceId"], "alive": True} for x in controllers], [], True, pick)
            disabled = drawn["handDisabledIds"]
        else:
            require(pick is None, f"{case_id}: pick= only for a per-hand disable with cards")
            disabled = []
        rolls, chances, auto_cap, _ = stage_budgets(cfg, controllers, bind, mod, set(disabled), set(disabled) if dis is not None else set())
        cap = auto_cap if cap is None else cap
        if ordinal is not None:
            srb = chances - ordinal
        srb = chances if srb is None else srb
        ordinal = chances - srb
        if prev is None:
            prev = "" if ordinal == 0 else "scatter"
        if used is None:
            used = [] if ordinal == 0 or prev in ("", "scatter") else [prev]
        owners = [x["instanceId"] for x in controllers if x["definitionId"] == "C53" and x["instanceId"] not in set(disabled)]
        require(len(rnd) == len(owners), f"{case_id}: one C53 ticket per real enabled C53")
        occupied = occupied_slots(cfg, controllers)
        inp = {
            "dice": [{"dieId": f"D{i + 1:03d}", "faceId": x["faceId"], "pip": x["pip"], "glass": x["glass"],
                      "lifetime": LIFETIME_TEMPORARY if x["temp"] else LIFETIME_PERMANENT, "faces": x["faces"]} for i, x in enumerate(d)],
            "pool": [{"dieId": f"D{n + i + 1:03d}", "faceId": f"F0{x['pip']}", "pip": x["pip"], "color": x["color"]} for i, x in enumerate(pool)],
            "capacity": cap, "rollsRemaining": rr, "rollsUsed": rolls - rr if ru is None else ru,
            "submissionsRemainingBefore": srb,
            "permanentDiceCount": min(n + len(pool) - sum(1 for x in d if x["temp"]), cfg["maxPermanentDice"]) if perm is None else perm,
            "submissionOrdinal": ordinal, "wallet": wallet, "redWave": wave, "blueWave": bwave, "previousPrimary": prev,
            "controllers": controllers,
            "handLevels": [{"handId": k, "level": v} for k, v in (lv or {}).items()],
            "colorLevels": [{"handId": k, "level": v} for k, v in (clv or {}).items()],
            "randomChoices": [{"ownerInstanceId": o, "units2": table53[t], "ticket": t} for o, t in zip(owners, rnd)],
            "stageKind": kind or ("boss" if mod else "normal"), "modifierId": mod, "disabledControllerIds": disabled,
            "stageHandsUsed": list(used), "inventoryCount": inv,
            "ordinaryControllerSlots": max(cfg["initialControllerSlots"], min(cfg["maxOrdinaryControllerSlots"], occupied)) if slots is None else slots,
            "scoreItemMultiplier": item, "stageScoreBefore": before, "stageTarget": target, "bindings": bind, "debug": debug,
        }
        validate(case_id, inp, cfg, synthetic_disabled=dis is not None, remote_allowed=any(x["remote"] for x in d))
        expected, info = score(inp, cfg)
        pins = dict(chk or {}, **({"score": s} if s is not None else {}))
        for key, value in pins.items():
            if expected[key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed {key}={value!r}, reference gives {expected[key]!r}")
        for key, value in (plan or {}).items():
            if expected["afterScorePlan"][key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed plan {key}={value!r}, reference gives {expected['afterScorePlan'][key]!r}")
        tags = [tag] if isinstance(tag, str) else list(tag)
        case = {"id": case_id, "description": desc, "source": "new", "tags": tags, "handChecked": bool(pins or plan)}
        if pins or plan:
            case["handChecks"] = {"expected": pins, "afterScorePlan": plan or {}}
        case.update({"input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
        return case

    fac = lambda emitter, ability, num, den: {"emitterId": emitter, "abilityId": ability, "numerator": str(num), "denominator": str(den)}  # noqa: E731
    base = lambda emitter, ability, value: {"emitterId": emitter, "abilityId": ability, "amount": str(value)}  # noqa: E731
    one = lambda owner, ability, delta, halve=False: [{"ownerInstanceId": owner, "abilityId": ability, "delta": delta, "reset": False, "halve": halve}]  # noqa: E731
    fc = lambda source, emitter, die_id, face_id, kind, value=0, text="": {  # noqa: E731
        "sourceId": source, "emitterId": emitter, "stateOwnerId": emitter, "dieId": die_id, "faceId": face_id, "kind": kind, "amount": value, "text": text}

    # ---- §4.1 SealHighest (B05 出头鸟) ----
    add("§4.1 例 出头鸟：提交 6、3、6、2，第 1 颗 6 被封，点数部分 0+3+6+2=11：11×2×1.25=27.5", "6b 3b 6b 2b", mod="B05", s="27",
        chk={"sealedDice": [True, False, False, False], "pipContributions": [0, 3, 6, 2], "pipSum": "11", "primaryHandId": "pair"},
        tag=("§4.1例", "出头鸟:并列取最左", "SealHighest:effect"))
    add("出头鸟 唯一最大：3、5、2 封第 2 颗：5×1.25=6.25", "3b 5b 2b", mod="B05", s="6",
        chk={"sealedDice": [False, True, False], "pipContributions": [3, 0, 2]}, tag=("出头鸟:唯一最大", "SealHighest:effect"))
    add("出头鸟 并列在中间：2、5、5、1 只封最左的 5（第 2 颗）：8×2", "2b 5b 5r 1r", mod="B05", s="16",
        chk={"sealedDice": [False, True, False, False], "pipContributions": [2, 0, 5, 1], "redGroupKey": 5}, tag="出头鸟:并列取最左")
    add("出头鸟 单颗：唯一的骰子被封，得 0；全红加成与红组照常", "4r", mod="B05", s="0",
        chk={"sealedDice": [True], "pipContributions": [0], "colorAdd100": 50, "redCount": 1}, tag="出头鸟:单颗")
    add("出头鸟 与不要奇数：5、6、2 有效 6、6、2，并列取最左，封原来的 5：8×2×1.25", "5b 6b 2b", "C12", mod="B05", s="20",
        chk={"sealedDice": [True, False, False], "pipContributions": [0, 6, 2], "triggeredSourceIds": ["ctl_01"]}, tag="出头鸟:不要奇数")
    add("出头鸟 封印黄金骰并再计：贡献 0、再计次数照记、黄金 +0.5 照给：6×2×1.75", "6b:gold 3b 3b", "C64", mod="B05", s="21",
        chk={"sealedDice": [True, False, False], "pipRetriggers": [1, 0, 0], "pipSum": "6", "additiveTotal100": 75}, tag="出头鸟:黄金与再计")
    add("出头鸟 同名两张排头兵：首颗被封仍按有效点数 6 各 +36：(6+72)×2×1.25=195", "6b 3b 3b", "C108 C108", mod="B05", s="195",
        chk={"baseTotal": "78", "controllerBaseAdds": [base("ctl_01", "C108", 36), base("ctl_02", "C108", 36)]}, tag="SealHighest:stack")
    add("出头鸟 百变模仿复制排头兵：模仿与真实卡各 +36：(6+72)×2×1.25=195", "6b 3b 3b", "C41 C108", mod="B05", s="195",
        chk={"triggeredSourceIds": ["ctl_01", "ctl_02"], "sealedDice": [True, False, False]}, tag="SealHighest:mimic")
    add("出头鸟 已被破咒符解除（首领关、快照无减益）：不封印：17×2×1.25=42.5", "6b 3b 6b 2b", kind="boss", s="42",
        chk={"sealedDice": [False, False, False, False]}, tag="SealHighest:none")

    # ---- §4.3 LevelsDown (B24 削级, B35 返璞归真) ----
    add("§4.3 例 削级 三条实际 5 级按 2 级：20×(4+1.25×2)×2=260", RED3, lv={"trips": 5}, mod="B24", s="260",
        chk={"totalHandMult100": 650, "chosenGroupId": "trips"}, tag=("§4.3例", "削级:等级>3", "LevelsDown:effect"))
    add("§4.3 例 削级 一对实际 2 级按 0 级：17×2", PAIR, lv={"pair": 2}, mod="B24", s="34", chk={"totalHandMult100": 200},
        tag=("§4.3例", "削级:等级0-3", "LevelsDown:effect"))
    add("削级 一对实际 3 级按 0 级：17×2", PAIR, lv={"pair": 3}, mod="B24", s="34", chk={"totalHandMult100": 200}, tag="削级:等级0-3")
    add("削级 一对实际 1 级按 0 级：17×2", PAIR, lv={"pair": 1}, mod="B24", s="34", chk={"totalHandMult100": 200}, tag="削级:等级0-3")
    add("削级 0 级的一对不受影响（效果为零）：17×2", PAIR, mod="B24", s="34", chk={"totalHandMult100": 200}, tag=("削级:等级0-3", "LevelsDown:none"))
    add("削级 一对实际 4 级按 1 级：17×2.75=46.75", PAIR, lv={"pair": 4}, mod="B24", s="46", chk={"totalHandMult100": 275}, tag="削级:等级>3")
    add("削级 一对实际 12 级按 9 级：17×8.75=148.75", PAIR, lv={"pair": 12}, mod="B24", s="148", chk={"totalHandMult100": 875}, tag="削级:等级>3")
    add("削级 顺子实际 4 级按 1 级 ×13：15×13", STR, lv={"straight": 4}, mod="B24", s="195", chk={"totalHandMult100": 1300, "primaryHandId": "straight"},
        tag="削级:等级>3")
    add("削级 4 级全蓝按 1 级 +0.75：19×2×1.75=66.5", BLUE, clv={"all_blue": 4}, mod="B24", s="66", chk={"colorAdd100": 75}, tag="削级:颜色")
    add("削级 2 级全红按 0 级 +0.5：9×2×1.5", ALLR, clv={"all_red": 2}, mod="B24", s="27", chk={"colorAdd100": 50}, tag="削级:颜色")
    add("削级 改变同点得分组：一对 12 级、三条带一对 3 级，降级后一对 ×8.75 胜过三条带一对 ×6：19×8.75×1.25=207.8", FULL,
        lv={"pair": 12, "full_house": 3}, mod="B24", s="207", chk={"chosenGroupId": "pair", "primaryHandId": "full_house", "totalHandMult100": 875},
        tag="削级:同点组改选")
    add("削级 C43 上限仍按实际等级：实际 12 级的一对按 9 级计分，请求 1 次、实升 0", PAIR, "C43", lv={"pair": 12}, prev="pair", mod="B24", s="148",
        chk={"totalHandMult100": 875, "triggeredSourceIds": ["ctl_01"]}, plan={"upgradeHandId": "pair", "upgradeRequested": 1, "upgradeApplied": 0},
        tag="削级:C43实际等级上限")
    add("削级 同名两张 C43：实际 11 级按 8 级 ×8 计分，请求 2 次只实升 1 级：17×8", PAIR, "C43 C43", lv={"pair": 11}, prev="pair", mod="B24", s="136",
        chk={"totalHandMult100": 800}, plan={"upgradeRequested": 2, "upgradeApplied": 1}, tag=("削级:C43实际等级上限", "LevelsDown:stack"))
    add("削级 百变模仿复制 C43：实际 10 级按 7 级 ×7.25 计分，请求 2 次实升 2 级：17×7.25=123.25", PAIR, "C41 C43", lv={"pair": 10}, prev="pair",
        mod="B24", s="123", chk={"totalHandMult100": 725, "triggeredSourceIds": ["ctl_01", "ctl_02"]}, plan={"upgradeRequested": 2, "upgradeApplied": 2},
        tag="LevelsDown:mimic")
    add("返璞归真 积少成多已长 3 读 +13，一对实际 4 级按 1 级：(17+13)×2.75=82.5", PAIR, "C55:g=3", lv={"pair": 4}, mod="B35", s="82",
        chk={"controllerBaseAdds": [base("ctl_01", "C55", 13)], "totalHandMult100": 275}, plan={"growthChanges": one("ctl_01", "C55", 3)},
        tag=("返璞归真:成长与降级", "LevelsDown:effect"))
    add("返璞归真 5 级全红按 2 级 +1.5：9×2×2.5", ALLR, clv={"all_red": 5}, mod="B35", s="45", chk={"colorAdd100": 150}, tag="削级:颜色")

    # ---- §4.5 MultiplierHalf (B29 凡人) ----
    add("§4.5 例 凡人 ×3 → ×2：蓝色疯狂 19×2×1.25×2=95", BLUE, "C02", mod="B29", s="95", chk={"multiplierFactors": [fac("ctl_01", "C02", 2, 1)]},
        tag=("§4.5例×3", "凡人:固定倍率", "MultiplierHalf:effect"))
    add("§4.5 例 凡人 ×2.5 → ×1.75：简化提交 15×2×1.75=52.5", "3b 3b 5b 4r", "C09", mod="B29", s="52",
        chk={"multiplierFactors": [fac("ctl_01", "C09", 7, 4)]}, tag=("§4.5例×2.5", "凡人:固定倍率"))
    add("§4.5 例 凡人 ×1.5 的 2 次方 ×2.25 → ×1.625：幕后推手两颗留池 6，34×1.625=55.25", PAIR, "C71", p="6b 6r", mod="B29", s="55",
        chk={"multiplierFactors": [fac("ctl_01", "C71", 13, 8)]}, tag=("§4.5例次方", "凡人:次方因子"))
    add("§4.5 例 凡人 ×0.5 不变：千年老二无 5，8×2×1.25×0.5=10（效果为零）", "3b 3b 2b", "C49", mod="B29", s="10",
        chk={"multiplierFactors": [fac("ctl_01", "C49", 1, 2)]}, tag=("§4.5例×0.5", "凡人:×0.5不变", "MultiplierHalf:none"))
    add("凡人 错乱乘积票 0 的 ×0.5 与票 1 的 ×1 都不变：34×0.5×1=17", PAIR, "C53 C53", rnd=(0, 1), mod="B29", s="17",
        chk={"multiplierFactors": [fac("ctl_01", "C53", 1, 2), fac("ctl_02", "C53", 1, 1)]}, tag=("凡人:×0.5不变", "MultiplierHalf:none"))
    add("凡人 错乱乘积票 8 的 ×4 → ×2.5：34×2.5=85", PAIR, "C53", rnd=(8,), mod="B29", s="85", chk={"multiplierFactors": [fac("ctl_01", "C53", 5, 2)]},
        tag="凡人:固定倍率")
    add("凡人 乘法成长 连庄 ×1.75 → ×1.375：34×1.375=46.75", PAIR, "C54:g=30:k=20", prev="pair", mod="B29", s="46",
        chk={"multiplierFactors": [fac("ctl_01", "C54", 11, 8)]}, plan={"growthChanges": one("ctl_01", "C54", 10)}, tag="凡人:成长倍率")
    add("凡人 乘法成长 祭坛 ×2.15 → ×1.575：34×1.575=53.55", PAIR, "C100:g=90", mod="B29", s="53",
        chk={"multiplierFactors": [fac("ctl_01", "C100", 63, 40)]}, tag="凡人:成长倍率")
    add("凡人 金玉满堂两颗黄金 ×1.69 → ×1.345：12×2×2.25×1.345=72.63", "6b:gold 3b:gold 3b", "C89", mod="B29", s="72",
        chk={"multiplierFactors": [fac("ctl_01", "C89", 269, 200)], "additiveTotal100": 125}, tag="凡人:次方因子")
    add("凡人 得寸进尺五同 ×9/4 → ×13/8：15×12×1.25×1.625=365.6", "3b 3b 3b 3b 3b", "C87", mod="B29", s="365",
        chk={"multiplierFactors": [fac("ctl_01", "C87", 13, 8)]}, tag="凡人:次方因子")
    add("凡人 同名两张蓝色疯狂：各 ×3 → ×2，合计 ×4：19×2×1.25×4=190", BLUE, "C02 C02", mod="B29", s="190",
        chk={"controllerMultiplierNumerator": "4", "controllerMultiplierDenominator": "1"}, tag="MultiplierHalf:stack")
    add("凡人 百变模仿复制玻璃大炮：两份 ×4 都 → ×2.5：34×6.25=212.5", PAIR, "C41 C42", mod="B29", s="212",
        chk={"multiplierFactors": [fac("ctl_01", "C42", 5, 2), fac("ctl_02", "C42", 5, 2)]}, plan={"cannonRiskEmitterIds": ["ctl_01", "ctl_02"]},
        tag=("凡人:模仿", "MultiplierHalf:mimic"))
    add("凡人 百变模仿共用错乱乘积票 8：两份 ×4 都 → ×2.5", PAIR, "C41 C53", rnd=(8,), mod="B29", s="212",
        chk={"controllerMultiplierNumerator": "25", "controllerMultiplierDenominator": "4"}, plan={"randomFactorOwnerIds": ["ctl_02"]}, tag="凡人:模仿")
    add("凡人 与灵光一闪：双刃剑 ×3 → ×2，道具 ×2 不在控制器侧、不减半：34×2×2=136", PAIR, "C101", item=2, mod="B29", s="136",
        chk={"multiplierFactors": [fac("ctl_01", "C101", 2, 1)], "globalFactors": [{"emitterId": "ITEM", "abilityId": "I09", "numerator": "2", "denominator": "1"}]},
        tag="凡人:灵光一闪")
    add("凡人 没有乘法卡：加成卡不受影响（效果为零）：17×2×3", PAIR, "C46", mod="B29", s="102", chk={"multiplierFactors": []}, tag="MultiplierHalf:none")

    # ---- §4.7 BaseAddHalf (B39 釜底抽薪) ----
    add("§4.7 例 釜底抽薪：4 点骰带逐骰加值 +15、+9 与玻璃 (4+7+4)×3=45；对穿肠 +20→+10、基础分附魔 15→7：(45+8+10+7)×2×1.25=175",
        "4b:mono:glass 4b", "C92 C39 C27:base10", mod="B39", s="175",
        chk={"pipContributions": [45, 8], "baseTotal": "70", "enchantBaseAdd": 7}, plan={"glassRiskDieIds": ["D001"]},
        tag=("§4.7例", "釜底抽薪:逐骰多条取整", "釜底抽薪:玻璃照乘", "釜底抽薪:附魔15→7", "BaseAddHalf:effect"))
    add("釜底抽薪 一颗 1 点骰三条逐骰加值 +15、+8、+9 各自向下取整：1+7+4+4=16：16×1.5", "1r", "C10 C13 C17", mod="B39", s="24",
        chk={"pipContributions": [16]}, tag="釜底抽薪:逐骰多条取整")
    add("釜底抽薪 始终如一 ×3 照乘：(5+4)×3=27：27×1.25=33.75", "5b:same", "C39 C93", mod="B39", s="33", chk={"pipContributions": [27]},
        tag="釜底抽薪:始终如一照乘")
    add("釜底抽薪 整手四类加值各自减半：对穿肠 20→10、有钱真好 6→3、有也不交 15→7、稳稳分数 30→15：(13+35)×2×1.25=120", "3b 3b 5b 2b",
        "C27 C44 C48 C50", wallet=3, mod="B39", s="120", chk={"baseTotal": "48"}, tag="釜底抽薪:整手四类")
    add("釜底抽薪 成长基础分：积少成多已长 3 的 +15 → +7：(17+7)×2", PAIR, "C55:g=3", mod="B39", s="48",
        chk={"controllerBaseAdds": [base("ctl_01", "C55", 7)]}, plan={"growthChanges": one("ctl_01", "C55", 3)}, tag="釜底抽薪:成长基础分")
    add("釜底抽薪 基础分附魔 15 → 7：(17+15+7)×2", PAIR, "C50:base10", mod="B39", s="78", chk={"enchantBaseAdd": 7, "baseTotal": "39"},
        tag="釜底抽薪:附魔15→7")
    add("釜底抽薪 再计重复减半后的贡献：1 点骰 1+7=8 再计一次：8×2+3=19", "1r 3b", "C10 C64", mod="B39", s="19",
        chk={"pipContributions": [8, 3], "pipRetriggers": [1, 0], "pipSum": "19"}, tag="釜底抽薪:再计")
    add("釜底抽薪 未用投掷奖励不减半：剩 2 次 +6：(17+6+15)×2", PAIR, "C50", ru=1, rr=2, mod="B39", s="76", chk={"baseTotal": "38"})
    add("釜底抽薪 表里如一的对面点数加值也减半：2 点骰对面印 5 → +2：(2+2)×1.25", "2b", "C94", mod="B39", s="5", chk={"pipContributions": [4]})
    add("釜底抽薪 没有基础分加值（效果为零）：17×2×3", PAIR, "C46", mod="B39", s="102", chk={"baseTotal": "17"}, tag="BaseAddHalf:none")
    add("釜底抽薪 同名两张少就是多：1 点骰两条 +15 各自 → +7：1+7+7=15（W4-02）", "1r 3b", "C10 C10", mod="B39", s="18",
        chk={"pipContributions": [15, 3]}, tag="BaseAddHalf:stack")
    add("釜底抽薪 同名两张有也不交、空 1 格：同一类整手加值 30 合计后减半为 15（W4-03）：(13+15)×2×1.25=70", "3b 3b 5b 2b", "C48 C48", mod="B39", s="70",
        chk={"baseTotal": "28"}, tag="BaseAddHalf:stack")
    add("釜底抽薪 百变模仿复制板凳深度：两条 +9 各自 → +4：(17+8)×2", PAIR, "C41 C70", p="1r", mod="B39", s="50",
        chk={"controllerBaseAdds": [base("ctl_01", "C70", 4), base("ctl_02", "C70", 4)]}, tag="BaseAddHalf:mimic")

    # ---- §4.8 PipFlip (B40 乾坤颠倒) ----
    add("§4.8 例 乾坤颠倒：提交 1、1、6、2 有效 6、6、1、5，一对 6；偶数为王不触发：18×2", "1r 1r 6b 2b", "C144", mod="B40", s="36",
        chk={"pipContributions": [6, 6, 1, 5], "primaryHandId": "pair", "triggeredSourceIds": [], "redGroupKey": 6},
        tag=("§4.8例", "乾坤颠倒:提交骰", "乾坤颠倒:牌型", "PipFlip:effect"))
    add("乾坤颠倒 留池骰也换算：留池 1、1 读作 6、6，幕后推手 ×9/4：18×2×2.25=81", PAIR, "C71", p="1b 1r", mod="B40", s="81",
        chk={"pipContributions": [4, 4, 2, 3, 5], "multiplierFactors": [fac("ctl_01", "C71", 9, 4)]}, tag="乾坤颠倒:留池骰")
    add("乾坤颠倒 厚积薄发读换算后的留池点数：留池 1、2 读 6、5，+33：(18+33)×2", PAIR, "C72", p="1b 2b", mod="B40", s="102",
        chk={"controllerBaseAdds": [base("ctl_01", "C72", 33)]}, tag="乾坤颠倒:留池骰")
    add("乾坤颠倒 顺子仍是顺子：1–5 读 6–2，点数 20：20×10", STR, mod="B40", s="200", chk={"primaryHandId": "straight", "pipSum": "20"}, tag="乾坤颠倒:牌型")
    add("乾坤颠倒 红组按换算后的点数分组：红 6、6、6 读 1、1、1，我是状元把 1 并入键 4：8×4×2", "6r 6r 6r 2b", "C24", mod="B40", s="64",
        chk={"redGroupKey": 4, "redCount": 3, "chosenGroupId": "trips", "triggeredSourceIds": ["ctl_01"]}, tag=("乾坤颠倒:红组", "乾坤颠倒:牌型"))
    add("乾坤颠倒 红 1、1、5 读 6、6、2：没有有效 1，我是状元不触发，红组键 6：14×2×1.5", "1r 1r 5r", "C24", mod="B40", s="42",
        chk={"redGroupKey": 6, "redMemberIndices": [0, 1], "triggeredSourceIds": []}, tag="乾坤颠倒:红组")
    add("乾坤颠倒 客串明星读换算后的点数：明星 6，提交 1、1、3 读 6、6、4，+2：16×2×3", "1r 1r 3b", "C137:s=6", mod="B40", s="96",
        chk={"additiveTotal100": 200}, tag="乾坤颠倒:明星点数")
    add("乾坤颠倒 表里如一读印刷的对面点数：2 点骰有效 5、对面印 5，贡献 5+5：10×1.25", "2b", "C94", mod="B40", s="12",
        chk={"pipContributions": [10]}, tag="乾坤颠倒:表里如一不变")
    add("乾坤颠倒 始终如一按六面印刷点数相同判断：全 5 骰有效 2，×3 得 6：6×1.25", "5b:same", "C93", mod="B40", s="7",
        chk={"pipContributions": [6], "triggeredSourceIds": ["ctl_01"]}, tag="乾坤颠倒:始终如一不变")
    add("乾坤颠倒 遥控骰子：朝上面印 2、遥控为 6，有效点数 7−6=1，少就是多 +15：16×1.25", [die(6, face=2, remote=True)], "C10", mod="B40", s="20",
        chk={"pipContributions": [16], "triggeredSourceIds": ["ctl_01"]}, tag="乾坤颠倒:遥控骰子")
    add("乾坤颠倒 先换算再不要奇数：2、4 读 5、3，再变 6、4：10×1.25", "2b 4b", "C12", mod="B40", s="12",
        chk={"pipContributions": [6, 4], "triggeredSourceIds": ["ctl_01"]}, tag="乾坤颠倒:提交骰")
    add("乾坤颠倒 偶数为王对 1、3、5 触发：读 6、4、2，+4：12×5.25", "1b 3b 5b", "C144", mod="B40", s="63",
        chk={"triggeredSourceIds": ["ctl_01"]}, tag="乾坤颠倒:提交骰")
    add("乾坤颠倒 只要奇数对 2、4、6 触发：读 5、3、1，+4：9×5.25=47.25", "2b 4b 6b", "C14", mod="B40", s="47",
        chk={"triggeredSourceIds": ["ctl_01"]}, tag="乾坤颠倒:提交骰")
    add("乾坤颠倒 二三其德的改面计划按朝上面的印刷点数，不受换算影响", "1r 4r 5b 6b 2b", "C123", mod="B40", s="17",
        plan={"faceChanges": [fc("C123", "ctl_01", "D001", "F01", "pipDelta", 1), fc("C123", "ctl_01", "D002", "F04", "pipDelta", -2),
                              fc("C123", "ctl_01", "D003", "F05", "pipDelta", -2), fc("C123", "ctl_01", "D004", "F06", "pipDelta", -2)]})
    add("乾坤颠倒 对称的点数组合得分不变（效果为零）：3、4、4、3 读 4、3、3、4，两对：14×3×1.25=52.5", "3b 4b 4b 3b", mod="B40", s="52",
        chk={"pipContributions": [4, 3, 3, 4], "primaryHandId": "two_pair"}, tag="PipFlip:none")
    add("乾坤颠倒 同名两张少就是多：6 读 1，两条 +15：1+15+15=31，另一颗 3 读 4", "6r 3b", "C10 C10", mod="B40", s="35",
        chk={"pipContributions": [31, 4]}, tag="PipFlip:stack")
    add("乾坤颠倒 百变模仿复制表里如一：两份对面印刷点数 5：5+5+5=15，15×1.25", "2b", "C41 C94", mod="B40", s="18",
        chk={"pipContributions": [15], "triggeredSourceIds": ["ctl_01", "ctl_02"]}, tag="PipFlip:mimic")

    # ---- §4.4 DisableRandomPerHand (B25 缴械): the frozen per-hand list ----
    add("§4.4 例 缴械：卡列 A、B、C，第一手抽到 B，本手 B 没有技能：20×2×3", PAIR, "C46 C50 C64", mod="B25", pick=1, s="120",
        chk={"triggeredSourceIds": ["ctl_01", "ctl_03"]}, tag=("§4.4例", "缴械:每手重抽"))
    add("§4.4 例 续：第二手重抽又抽到 B：20×2×3", PAIR, "C46 C50 C64", mod="B25", pick=1, ordinal=1, prev="pair", s="120",
        chk={"triggeredSourceIds": ["ctl_01", "ctl_03"]}, tag=("§4.4例", "缴械:每手重抽"))
    add("§4.4 例 续：第二手重抽抽到 A，本手稳稳乘数没有技能：(20+30)×2", PAIR, "C46 C50 C64", mod="B25", pick=0, ordinal=1, prev="pair", s="100",
        chk={"triggeredSourceIds": ["ctl_02", "ctl_03"]}, tag="缴械:每手重抽")
    add("缴械 抽中被模仿的卡：模仿者也没有技能：20×2", PAIR, "C41 C46 C64", mod="B25", pick=1, s="40", chk={"triggeredSourceIds": ["ctl_03"]},
        tag="缴械:被模仿者失效")
    add("缴械 抽中百变模仿本身：被模仿的卡照常：20×2×3", PAIR, "C41 C46 C64", mod="B25", pick=0, s="120",
        chk={"triggeredSourceIds": ["ctl_02", "ctl_03"]}, tag="缴械:模仿者失效")
    add("缴械 抽中错乱乘积：本手不抽倍率票：34", PAIR, "C53", mod="B25", pick=0, s="34", chk={"multiplierFactors": []},
        plan={"randomFactorOwnerIds": []}, tag="缴械:C53不抽票")
    add("缴械 两张错乱乘积抽中左边一张：只有右边一张抽到票 8：34×4", PAIR, "C53 C53", mod="B25", pick=0, rnd=(8,), s="136",
        plan={"randomFactorOwnerIds": ["ctl_02"]}, tag="缴械:C53不抽票")
    add("缴械 抽中再给一次：本手投掷按 3 次计算（快照里已投 3、剩 0）：17×2×3", PAIR, "C78 C46", mod="B25", pick=0, s="102",
        chk={"triggeredSourceIds": ["ctl_02"]}, tag="缴械:C78少算")
    add("缴械 抽中带投掷附魔的卡：本手投掷按 3 次计算：47×2", PAIR, "C46:roll1 C50", mod="B25", pick=0, s="94",
        chk={"triggeredSourceIds": ["ctl_02"]}, tag="缴械:投掷附魔少算")
    add("缴械 抽中简化提交：提交栏仍是入关时的 4 格，本手没有 ×2.5：15×2×3", "3b 3b 5b 4r", "C09 C46", mod="B25", pick=0, s="90",
        chk={"triggeredSourceIds": ["ctl_02"], "multiplierFactors": []}, tag="缴械:容量不变")
    add("缴械 抽中双刃剑：本关提交次数仍是入关时的 2 次，本手没有 ×3：17×2×3", PAIR, "C101 C46", mod="B25", pick=0, s="102",
        chk={"triggeredSourceIds": ["ctl_02"]}, tag="缴械:提交次数不变")
    add("缴械 没有卡牌：候选为空，不抽票，名单为空：17×2", PAIR, mod="B25", s="34", tag="缴械:候选为空")
    add("缴械 已被破咒符解除：本手名单清空，A、B、C 都有技能：(20+30)×2×3", PAIR, "C46 C50 C64", kind="boss", s="300",
        chk={"triggeredSourceIds": ["ctl_01", "ctl_02", "ctl_03"]}, tag="缴械:破咒符清空")
    # Y084 ("万籁俱寂 附魔静默且本手抽中第 3 张", B37 with a per-hand list) is retired: the B37 second version (§3.3, §3.5
    # "万籁俱寂第二版", user 2026-11-29) no longer disables a card per hand. Its number is not reused, so the ids of the cases
    # after it stay as they were; the B37 cases of the second version are Y091 onwards (end of this function).
    counter[0] += 1

    # ---- session-only modifiers with changed numbers: the frozen snapshot still scores normally ----
    add("孤掷 每手只有 2 次投掷：快照里已投 2、剩 0：17×2", PAIR, mod="B32", s="34")
    add("§3.2 厚墙 ×1.6：第 6 关 4000 的有效目标 6400，累计 3199 触发绝地反击：34×6", PAIR, "C156", before="3199", target="6400", mod="B11", s="204")
    add("§3.2 厚墙 有效目标 6400、累计 3200 不触发（严格小于）", PAIR, "C156", before="3200", target="6400", mod="B11", s="34",
        chk={"triggeredSourceIds": []})
    add("§3.2 天堑 ×2.5：有效目标 43,000,000（17,200,000×2.5），累计 21,499,999 触发绝地反击", PAIR, "C156", before="21499999", target="43000000",
        mod="B31", s="204")
    add("过路费 只在投掷时收费，冻结的提交照常计分：17×2", PAIR, mod="B12", s="34")
    add("独木桥 只在提交后改本关得分的更新方式（取最高一手，§4.6），冻结的提交照常计分：17×2", PAIR, mod="B34", s="34")

    # ---- B37 万籁俱寂, second version (§3.3, §3.5 "万籁俱寂第二版", user 2026-11-29): EnchantSilence + SealHighest ----
    # The rules are §4.1 and the silence of B06 (v10 RULES_SPEC EnchantSilence: base and score enchantments do not fire,
    # submit / roll enchantments give nothing, slotless is not affected; v111 A21). No per-hand list. Y091 onwards.
    add("万籁俱寂 附魔静默与出头鸟同时生效：基础分附魔、加成附魔都不计，最大的 5 被封：(12+30)×2×3=252", PAIR, "C46:mult2 C50:base10", mod="B37", s="252",
        chk={"sealedDice": [False, False, True, False, False], "pipContributions": [3, 3, 0, 4, 2], "pipSum": "12", "baseTotal": "42",
             "enchantBaseAdd": 0, "enchantAdditiveCount": 0, "additiveTotal100": 200, "triggeredSourceIds": ["ctl_01", "ctl_02"]},
        tag=("万籁俱寂:静默与封印同时", "SealHighest:effect"))
    add("万籁俱寂 并列取最左：2、红 6、3、蓝 6，封左边的红 6；蓝色价值给蓝骰各 +9，右边的蓝 6 照算 15；加成附魔不计：(11+0+12+15)×2×3=228",
        "2b 6r 3b 6b", "C39 C46:mult2", mod="B37", s="228",
        chk={"sealedDice": [False, True, False, False], "pipContributions": [11, 0, 12, 15], "pipSum": "38", "redGroupKey": 6, "redCount": 1,
             "enchantAdditiveCount": 0, "additiveTotal100": 200},
        tag="万籁俱寂:并列取最左")
    add("万籁俱寂 封印黄金面骰：6 被封、贡献 0，黄金 +0.5 照给；加成附魔不计：8×2×(1+0.25+0.5+2)=60", "6b:gold 4b 4b", "C46:mult2", mod="B37", s="60",
        chk={"sealedDice": [True, False, False], "pipContributions": [0, 4, 4], "colorAdd100": 25, "additiveTotal100": 275, "enchantAdditiveCount": 0,
             "additiveEntries": [{"kind": "color", "abilityId": "all_blue", "emitterId": None, "stateOwnerId": None, "dieIndex": -1, "amount100": 25},
                                 {"kind": "gold", "abilityId": GOLD_ABILITY_ID, "emitterId": None, "stateOwnerId": None, "dieIndex": 0, "amount100": 50},
                                 {"kind": "controller", "abilityId": "C46", "emitterId": "ctl_01", "stateOwnerId": "ctl_01", "dieIndex": -1, "amount100": 200}]},
        tag="万籁俱寂:黄金面")
    add("万籁俱寂 再计：两颗 6 封左边那颗，一马当先的再计照记、贡献 0；小小回声让 1 点骰再计一次照算；基础分附魔不计：(0+6+1×2+3)×2×1.25=27.5",
        "6b 6b 1b 3b", "C64:base10 C66", mod="B37", s="27",
        chk={"sealedDice": [True, False, False, False], "pipRetriggers": [1, 0, 1, 0], "pipContributions": [0, 6, 1, 3], "pipSum": "11",
             "baseTotal": "11", "enchantBaseAdd": 0, "triggeredSourceIds": ["ctl_01", "ctl_02"]},
        tag=("万籁俱寂:再计", "万籁俱寂:并列取最左"))
    add("万籁俱寂 不占栏位附魔照常：带不占栏位的稳稳乘数仍不占普通栏位，5 格占 2、空 3，留白 +3.75；基础分附魔不计：(12+30)×2×(1+3.75+2)=567",
        PAIR, "C151 C46:slotless C50:base10", slots=5, mod="B37", s="567",
        chk={"sealedDice": [False, False, True, False, False], "baseTotal": "42", "enchantBaseAdd": 0, "additiveTotal100": 575,
             "triggeredSourceIds": ["ctl_01", "ctl_02", "ctl_03"]},
        tag="万籁俱寂:不占栏位照常")

    if mismatches:
        raise ValueError("hand-computed expectations disagree with the reference scorer:\n  " + "\n  ".join(mismatches))
    return cases, infos


# ---- function vectors and the keychain model -----------------------------------------------------------------------

REQUIRED_FUNCTION_TAGS = {
    "windowCandidates": [f"空列表c{c}" for c in range(1, 9)] + ["放宽d1-c6", "第7周期d1不足", "放宽d≥2", "全部剩余", "第8周期", "O09重抽", "§2例"],
    "handDisableCandidates": ["§4.4例", "存活筛选", "本关名单排除", "候选为空", "破咒符不抽"],
    # §9 独木桥 row: first hand, higher, equal, lower, accumulate when not effective, big numbers (beyond 64 bits); plus the
    # §4.6 example, a zero hand and the talisman / scapegoat lifting it.
    "stageScoreAfter": ["第一手", "更高", "相等", "更低", "零分", "不生效累加", "大数", "破咒符", "§4.6例"],
    "rollToll": ["首投免费", "第2投收费", "第3投收费", "钱不够拒绝", "额外投掷收费", "遥控骰子收费", "破咒符不收费", "§4.2例"],
}
REQUIRED_UNLOCK_TAGS = ["3→2→1→0离开库存", "跨关保留", "徒手禁用钥匙串", "徒手不禁免费", "免费先于钥匙串", "多把先用最早", "撤回后顺序",
                        "撤回最后一颗", "没掷过拒绝", "§8例"]


def build_functions(cfg):
    """Vectors of the four pure rule functions. Every expected value is written out by hand and compared."""
    out = {name: [] for name in FUNCTIONS}
    mismatches = []
    counters = Counter()
    prefix = {"windowCandidates": "WC", "handDisableCandidates": "HD", "stageScoreAfter": "SS", "rollToll": "RT"}

    def put(kind, desc, inp, want, tag=()):
        counters[kind] += 1
        case_id = f"{prefix[kind]}-{counters[kind]:02d}"
        got = FUNCTIONS[kind](cfg, inp)
        for key, value in want.items():
            if got[key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed {key}={value!r}, reference gives {got[key]!r}")
        out[kind].append({"id": case_id, "description": desc, "tags": [tag] if isinstance(tag, str) else list(tag),
                          "handChecked": bool(want), "input": inp, "expected": got})

    # windowCandidates (§2). Window lists are copied from the §3 tables.
    wc = lambda cycle, used: {"cycle": cycle, "usedModifierIds": list(used)}  # noqa: E731
    # Windows after the W6 ruling: B10 1-1, B28 3-5, B40 2-2. No regular window other than the five that hold 7 reaches
    # cycle 6, so at cycle 7 a relaxation to d = 1 never adds a candidate (W4-14); at cycle 6 it adds B24, B25, B28.
    basic = {1: "B02 B05 B10 B13 B17 B20 B21 B26", 2: "B02 B05 B09 B11 B12 B13 B16 B17 B20 B21 B22 B25 B26 B27 B40",
             3: "B06 B09 B11 B12 B16 B17 B21 B22 B24 B25 B26 B27 B28 B30", 4: "B06 B09 B11 B12 B22 B24 B25 B27 B28 B29 B30",
             5: "B06 B11 B19 B24 B25 B28 B29 B30", 6: "B06 B11 B19 B29 B30", 7: "B06 B11 B19 B29 B30",
             8: "B31 B32 B33 B34 B35 B36 B37 B38 B39"}
    for cycle, text in basic.items():
        put("windowCandidates", f"第 {cycle} 周期、本局还没有抽过减益：窗口包含 {cycle} 的{'终局' if cycle == 8 else '常规'}减益", wc(cycle, []),
            {"candidates": text.split(), "ticketCount": len(text.split()), "relaxDistance": 0, "allRemaining": False},
            (f"空列表c{cycle}",) + (("第8周期",) if cycle == 8 else ()))
    put("windowCandidates", "§2 例 第 7 周期：前面抽走了窗口含 7 的沉默、强弩之末、半吊子，只剩厚墙、凡人；d = 1 仍只有这 2 个，"
        "d = 2 加入打回原形、削级、缴械，候选 5 个，各 1/5",
        wc(7, "B02 B09 B06 B12 B30 B19".split()), {"candidates": ["B11", "B24", "B25", "B28", "B29"], "ticketCount": 5, "relaxDistance": 2, "allRemaining": False},
        ("§2例", "第7周期d1不足", "放宽d≥2"))
    put("windowCandidates", "第 6 周期：计划已有 B02、B11、B06、B28、B19，基本候选只剩凡人、强弩之末，放宽 d = 1 加入削级、缴械",
        wc(6, "B02 B11 B06 B28 B19".split()), {"candidates": ["B24", "B25", "B29", "B30"], "ticketCount": 4, "relaxDistance": 1}, "放宽d1-c6")
    put("windowCandidates", "第 6 周期：计划已有 B02、B11、B06、B29、B19，基本候选只剩强弩之末，放宽 d = 1 加入打回原形、削级、缴械",
        wc(6, "B02 B11 B06 B29 B19".split()), {"candidates": ["B24", "B25", "B28", "B30"], "ticketCount": 4, "relaxDistance": 1}, "放宽d1-c6")
    put("windowCandidates", "第 7 周期：窗口含 7 的 5 个都已抽走，d = 1 没有增加，放宽到 d = 2",
        wc(7, "B05 B11 B06 B29 B30 B19".split()), {"candidates": ["B24", "B25", "B28"], "ticketCount": 3, "relaxDistance": 2}, ("放宽d≥2", "第7周期d1不足"))
    put("windowCandidates", "第 7 周期（构造）：已用 B06、B11、B19、B28、B29、B30，d = 2 只有 2 个，放宽到 d = 3",
        wc(7, "B06 B11 B19 B28 B29 B30".split()), {"candidates": "B09 B12 B22 B24 B25 B27".split(), "relaxDistance": 3}, "放宽d≥2")
    put("windowCandidates", "第 1 周期（构造）：已用 6 个一档减益，放宽 d = 1 后窗口与 [0, 2] 相交",
        wc(1, "B02 B05 B10 B13 B17 B20".split()), {"candidates": "B09 B11 B12 B16 B21 B22 B25 B26 B27 B40".split(), "relaxDistance": 1})
    every_regular = [i for i in ACTIVE_MODIFIERS if int(i[1:]) < 31 or i == "B40"]
    put("windowCandidates", "第 4 周期（构造）：常规减益只剩出头鸟、徒手，放宽到 d = 6 仍不足 3 个，用所有还没有的常规减益",
        wc(4, [i for i in every_regular if i not in ("B02", "B05")]), {"candidates": ["B02", "B05"], "ticketCount": 2, "relaxDistance": None, "allRemaining": True},
        "全部剩余")
    put("windowCandidates", "第 3 周期（构造）：22 个常规减益都已用过，候选为空", wc(3, every_regular),
        {"candidates": [], "ticketCount": 0, "relaxDistance": None, "allRemaining": True}, "全部剩余")
    put("windowCandidates", "第 8 周期：前 7 个常规减益不影响终局候选", wc(8, "B02 B09 B06 B12 B30 B19 B11".split()),
        {"candidates": basic[8].split(), "ticketCount": 9}, "第8周期")
    plan = "B02 B09 B06 B24 B19 B29 B11 B35".split()
    put("windowCandidates", "O09 贿赂第 8 周期首领：排除整局计划的 8 个（含被替换的返璞归真）", wc(8, plan),
        {"candidates": "B31 B32 B33 B34 B36 B37 B38 B39".split(), "ticketCount": 8}, ("O09重抽", "第8周期"))
    put("windowCandidates", "O09 贿赂第 4 周期首领（削级）：排除整局计划的 8 个，窗口含 4 的还有 6 个", wc(4, plan),
        {"candidates": "B12 B22 B25 B27 B28 B30".split(), "ticketCount": 6, "relaxDistance": 0}, "O09重抽")
    plan7 = "B05 B11 B06 B28 B30 B19 B29 B36".split()
    put("windowCandidates", "O09 贿赂第 7 周期首领（凡人）：排除整局计划后基本候选为空，放宽到 d = 3", wc(7, plan7),
        {"candidates": "B09 B12 B22 B24 B25 B27".split(), "relaxDistance": 3}, ("O09重抽", "放宽d≥2"))
    put("windowCandidates", "O09（构造）：9 个终局减益都在已用列表里，候选为空，O09 不可用", wc(8, basic[8].split()),
        {"candidates": [], "ticketCount": 0}, "O09重抽")

    # handDisableCandidates (§4.4).
    abc = lambda *alive: [{"instanceId": f"ctl_{i + 1:02d}", "alive": a} for i, a in enumerate(alive)]  # noqa: E731
    hd = lambda controllers, stage=(), active=True, ticket=None: {"controllers": controllers, "stageDisabledIds": list(stage), "active": active, "ticket": ticket}  # noqa: E731
    put("handDisableCandidates", "§4.4 例 卡列 A、B、C，第一手票 1 抽到 B", hd(abc(True, True, True), ticket=1),
        {"candidates": ["ctl_01", "ctl_02", "ctl_03"], "ticketCount": 3, "handDisabledIds": ["ctl_02"]}, "§4.4例")
    put("handDisableCandidates", "§4.4 例 续：第二手重抽，票 1 又抽到 B", hd(abc(True, True, True), ticket=1), {"handDisabledIds": ["ctl_02"]}, "§4.4例")
    put("handDisableCandidates", "第二手重抽，票 0 抽到 A", hd(abc(True, True, True), ticket=0), {"handDisabledIds": ["ctl_01"]})
    put("handDisableCandidates", "已销毁的 B 不是候选：候选 A、C，票 1 抽到 C", hd(abc(True, False, True), ticket=1),
        {"candidates": ["ctl_01", "ctl_03"], "ticketCount": 2, "handDisabledIds": ["ctl_03"]}, "存活筛选")
    put("handDisableCandidates", "本关失效名单里的 A（调试入口）不是候选：候选 B、C，票 0 抽到 B", hd(abc(True, True, True), stage=["ctl_01"], ticket=0),
        {"candidates": ["ctl_02", "ctl_03"], "ticketCount": 2, "handDisabledIds": ["ctl_02"]}, "本关名单排除")
    put("handDisableCandidates", "没有卡牌：候选为空，不抽票", hd([]), {"candidates": [], "ticketCount": 0, "handDisabledIds": []}, "候选为空")
    put("handDisableCandidates", "唯一的卡已在本关名单里：候选为空，不抽票", hd(abc(True), stage=["ctl_01"]),
        {"candidates": [], "ticketCount": 0, "handDisabledIds": []}, "候选为空")
    put("handDisableCandidates", "已被破咒符解除：候选照列，不抽票，本手名单为空", hd(abc(True, True, True), active=False),
        {"candidates": ["ctl_01", "ctl_02", "ctl_03"], "ticketCount": 0, "handDisabledIds": []}, "破咒符不抽")
    put("handDisableCandidates", "只有一张卡：票 0 抽到它", hd(abc(True), ticket=0), {"candidates": ["ctl_01"], "ticketCount": 1, "handDisabledIds": ["ctl_01"]})

    # stageScoreAfter (§4.6, B34 独木桥 second version). `before` is the stage score before this valid submission (0 when the
    # stage starts), `hand` this hand's score. Big values: 2^63 = 9223372036854775808, 2^64 = 18446744073709551616.
    ss = lambda before, hand, active=True: {"before": before, "hand": hand, "active": active}  # noqa: E731
    put("stageScoreAfter", "§4.6 例 目标 1,000：入关时本关得分 0，第一手 400，本关得分 400", ss("0", "400"), {"score": "400"}, ("§4.6例", "第一手"))
    put("stageScoreAfter", "§4.6 例 续：第二手 900 高于 400，本关得分 900", ss("400", "900"), {"score": "900"}, ("§4.6例", "更高"))
    put("stageScoreAfter", "§4.6 例 续：第三手 600 低于 900，本关得分仍为 900（没有达标，提交用完后失败）", ss("900", "600"), {"score": "900"}, ("§4.6例", "更低"))
    put("stageScoreAfter", "§4.6 例 对照：照常累加时 400 + 900 = 1,300，第三手 600 后为 1,900（会过关）", ss("1300", "600", active=False),
        {"score": "1900"}, ("§4.6例", "不生效累加"))
    put("stageScoreAfter", "§4.6 例 另一种：第二手 1,000，本关得分 1,000，达标，可以结束本关", ss("400", "1000"), {"score": "1000"}, ("§4.6例", "更高"))
    put("stageScoreAfter", "相等的一手：900 与 900，本关得分仍为 900", ss("900", "900"), {"score": "900"}, "相等")
    put("stageScoreAfter", "零分的一手不降低本关得分：400 与 0 取 400", ss("400", "0"), {"score": "400"}, ("零分", "更低"))
    put("stageScoreAfter", "第一手 0 分：0 与 0 取 0", ss("0", "0"), {"score": "0"}, ("第一手", "零分", "相等"))
    put("stageScoreAfter", "按数值比较、不按字符：9 与 10 取 10（逐字比较会得 9）", ss("9", "10"), {"score": "10"}, "更高")
    put("stageScoreAfter", "不生效（不是独木桥）的第一手：0 + 34 = 34", ss("0", "34", active=False), {"score": "34"}, ("不生效累加", "第一手"))
    put("stageScoreAfter", "不生效时零分的一手：400 + 0 = 400", ss("400", "0", active=False), {"score": "400"}, ("不生效累加", "零分"))
    put("stageScoreAfter", "已被破咒符或替罪羊解除（解除在第一手首掷前，此时还没有提交）：第一手 0 + 400 = 400", ss("0", "400", active=False),
        {"score": "400"}, ("破咒符", "第一手"))
    put("stageScoreAfter", "已被破咒符解除后的第二手照常累加：400 + 900 = 1,300（不是取较大的 900）", ss("400", "900", active=False),
        {"score": "1300"}, ("破咒符", "不生效累加"))
    put("stageScoreAfter", "大数：2^63 − 1 与 2^63 取 2^63", ss("9223372036854775807", "9223372036854775808"), {"score": "9223372036854775808"}, ("大数", "更高"))
    put("stageScoreAfter", "大数：2^64 与 2^64 − 1 取 2^64", ss("18446744073709551616", "18446744073709551615"), {"score": "18446744073709551616"}, ("大数", "更低"))
    put("stageScoreAfter", "大数、位数不同：20 位的 10^20 − 1 与 21 位的 10^20 取 10^20（逐字比较会得前者）",
        ss("99999999999999999999", "100000000000000000000"), {"score": "100000000000000000000"}, ("大数", "更高"))
    put("stageScoreAfter", "大数相等：2^64 与 2^64 取 2^64", ss("18446744073709551616", "18446744073709551616"), {"score": "18446744073709551616"}, ("大数", "相等"))
    put("stageScoreAfter", "大数的第一手：0 与 2^63 取 2^63", ss("0", "9223372036854775808"), {"score": "9223372036854775808"}, ("大数", "第一手"))
    put("stageScoreAfter", "大数不生效累加：(2^63 − 1) + (2^63 − 1) = 2^64 − 2", ss("9223372036854775807", "9223372036854775807", active=False),
        {"score": "18446744073709551614"}, ("大数", "不生效累加"))
    put("stageScoreAfter", "大数不生效累加越过 2^64：(2^64 − 1) + 1 = 2^64", ss("18446744073709551615", "1", active=False),
        {"score": "18446744073709551616"}, ("大数", "不生效累加"))

    # rollToll (§4.2).
    rt = lambda used, wallet, active=True: {"rollsUsed": used, "active": active, "amount": 2, "wallet": wallet}  # noqa: E731
    put("rollToll", "§4.2 例 钱包 5：第 1 次投掷免费", rt(0, 5), {"toll": 0, "rejected": False, "walletAfter": 5}, ("§4.2例", "首投免费"))
    put("rollToll", "§4.2 例 续：第 2 次付 2，剩 3", rt(1, 5), {"toll": 2, "rejected": False, "walletAfter": 3}, ("§4.2例", "第2投收费"))
    put("rollToll", "§4.2 例 续：第 3 次付 2，剩 1", rt(2, 3), {"toll": 2, "rejected": False, "walletAfter": 1}, ("§4.2例", "第3投收费"))
    put("rollToll", "§4.2 例 续：下一手第 1 次免费", rt(0, 1), {"toll": 0, "rejected": False, "walletAfter": 1}, ("§4.2例", "首投免费"))
    put("rollToll", "§4.2 例 续：下一手第 2 次钱包 1 不足 2，被拒绝，不扣钱", rt(1, 1), {"toll": 2, "rejected": True, "walletAfter": 1}, ("§4.2例", "钱不够拒绝"))
    put("rollToll", "钱包恰为 2：可以投，投后为 0", rt(1, 2), {"toll": 2, "rejected": False, "walletAfter": 0}, "第2投收费")
    put("rollToll", "钱包 0 的第 3 次：拒绝", rt(2, 0), {"toll": 2, "rejected": True, "walletAfter": 0}, "钱不够拒绝")
    put("rollToll", "再给一次 / 增加投掷带来的第 4 次投掷同样收费", rt(3, 10), {"toll": 2, "rejected": False, "walletAfter": 8}, "额外投掷收费")
    put("rollToll", "投掷附魔带来的第 4 次投掷、钱包 1：拒绝", rt(3, 1), {"toll": 2, "rejected": True, "walletAfter": 1}, "额外投掷收费")
    put("rollToll", "遥控骰子的投掷也是本手的一次投掷：已投 2 次后付 2", rt(2, 4), {"toll": 2, "rejected": False, "walletAfter": 2}, "遥控骰子收费")
    put("rollToll", "已被破咒符解除：不收费、不拒绝", rt(2, 0, active=False), {"toll": 0, "rejected": False, "walletAfter": 0}, "破咒符不收费")
    put("rollToll", "钱包 0 的第 1 次投掷：免费，不拒绝", rt(0, 0), {"toll": 0, "rejected": False, "walletAfter": 0}, "首投免费")

    if mismatches:
        raise ValueError("hand-computed function expectations disagree with the reference:\n  " + "\n  ".join(mismatches))
    return out


def build_unlock():
    """Keychain / free-unlock vectors (legacy L6, v111 §8). Expected per-command results are written out by hand."""
    out, mismatches = [], []
    key = lambda *pairs: [{"instanceId": k, "usesRemaining": u} for k, u in pairs]  # noqa: E731

    def state(locked, card=None, keys=(), rolled=True, free_used=False, no_items=False):
        return {"lockedDieIds": list(locked), "rolled": rolled, "freeUnlockUsed": free_used, "unlockCardSourceId": card,
                "keychains": key(*keys), "noItems": no_items}

    def hand(op, locked, card=None, no_items=False, rolled=True):
        return {"op": op, "lockedDieIds": list(locked), "rolled": rolled, "unlockCardSourceId": card, "noItems": no_items}

    un = lambda die: {"op": "unlock", "dieId": die}  # noqa: E731
    i13 = lambda k, before: {"sourceId": "I13", "instanceId": k, "usesBefore": before, "usesAfter": before - 1}  # noqa: E731
    c154 = lambda emitter: {"sourceId": "C154", "instanceId": emitter, "usesBefore": None, "usesAfter": None}  # noqa: E731

    def put(desc, st, commands, want, tag=()):
        case_id = f"UK-{len(out) + 1:02d}"
        got = run_unlock(st, commands)
        require(len(want) == len(commands), f"{case_id}: one hand-written result per command")
        for k, (w, g) in enumerate(zip(want, got["results"])):
            for field, value in w.items():
                if g[field] != value:
                    mismatches.append(f"{case_id} {desc}: command {k + 1} hand-computed {field}={value!r}, reference gives {g[field]!r}")
        out.append({"id": case_id, "description": desc, "tags": [tag] if isinstance(tag, str) else list(tag), "handChecked": True,
                    "input": {"state": st, "commands": commands}, "expected": got})

    put("钥匙串 3 → 2 → 1 → 0：第三次用完离开库存，第四次没有来源被拒绝", state(["D001", "D002", "D003", "D004"], keys=[("I13_1", 3)]),
        [un("D001"), un("D002"), un("D003"), un("D004")],
        [{"accepted": True, "source": i13("I13_1", 3), "lockedDieIds": ["D002", "D003", "D004"], "keychains": key(("I13_1", 2))},
         {"accepted": True, "source": i13("I13_1", 2), "keychains": key(("I13_1", 1))},
         {"accepted": True, "source": i13("I13_1", 1), "keychains": [], "keychainLeftInventory": True, "lockedDieIds": ["D004"]},
         {"accepted": False, "reason": "no_source", "source": None, "lockedDieIds": ["D004"], "keychains": []}],
        "3→2→1→0离开库存")
    put("钥匙串跨手、跨关保留：本关用 1 次余 2；新一关同一钥匙串仍余 2，再用 1 次余 1；下一手再用一次用完离开库存",
        state(["D001", "D002"], keys=[("I13_1", 3)]),
        [un("D002"), hand("newStage", ["D003", "D001"]), un("D001"), hand("newHand", ["D002"]), un("D002")],
        [{"accepted": True, "keychains": key(("I13_1", 2)), "lockedDieIds": ["D001"]},
         {"accepted": True, "keychains": key(("I13_1", 2)), "lockedDieIds": ["D003", "D001"], "freeUnlockUsed": False},
         {"accepted": True, "source": i13("I13_1", 2), "keychains": key(("I13_1", 1)), "lockedDieIds": ["D003"]},
         {"accepted": True, "keychains": key(("I13_1", 1))},
         {"accepted": True, "source": i13("I13_1", 1), "keychains": [], "keychainLeftInventory": True, "lockedDieIds": []}],
        "跨关保留")
    put("徒手：免费撤回仍可用，之后钥匙串被禁用，撤回被拒绝且不耗次数", state(["D001", "D002"], card="ctl_02", keys=[("I13_1", 3)], no_items=True),
        [un("D001"), un("D002")],
        [{"accepted": True, "source": c154("ctl_02"), "lockedDieIds": ["D002"], "keychains": key(("I13_1", 3)), "freeUnlockUsed": True},
         {"accepted": False, "reason": "no_items", "lockedDieIds": ["D002"], "keychains": key(("I13_1", 3))}],
        ("徒手禁用钥匙串", "徒手不禁免费"))
    put("有回心转意时先用本手的免费撤回，再用钥匙串", state(["D001", "D002", "D003"], card="ctl_01", keys=[("I13_1", 3)]),
        [un("D002"), un("D001")],
        [{"accepted": True, "source": c154("ctl_01"), "lockedDieIds": ["D001", "D003"], "keychains": key(("I13_1", 3))},
         {"accepted": True, "source": i13("I13_1", 3), "lockedDieIds": ["D003"], "keychains": key(("I13_1", 2))}],
        "免费先于钥匙串")
    put("两把钥匙串先用库存最早的：先把余 1 的用完离开库存，再用余 3 的", state(["D001", "D002", "D003"], keys=[("I13_1", 1), ("I13_2", 3)]),
        [un("D003"), un("D001")],
        [{"accepted": True, "source": i13("I13_1", 1), "keychains": key(("I13_2", 3)), "keychainLeftInventory": True},
         {"accepted": True, "source": i13("I13_2", 3), "keychains": key(("I13_2", 2)), "lockedDieIds": ["D002"]}],
        "多把先用最早")
    put("两把钥匙串都有余次时也先用最早的", state(["D001", "D002"], keys=[("I13_1", 2), ("I13_2", 3)]), [un("D001")],
        [{"accepted": True, "source": i13("I13_1", 2), "keychains": key(("I13_1", 1), ("I13_2", 3))}], "多把先用最早")
    put("§8 例 锁序 D003、D001、D004，持回心转意与余 3 的钥匙串：撤 D001 免费，撤 D003 后钥匙串余 2，只剩 D004；下一手免费额度恢复、钥匙串仍余 2",
        state(["D003", "D001", "D004"], card="ctl_01", keys=[("I13_1", 3)]),
        [un("D001"), un("D003"), hand("newHand", ["D002", "D005"], card="ctl_01"), un("D005")],
        [{"accepted": True, "source": c154("ctl_01"), "lockedDieIds": ["D003", "D004"]},
         {"accepted": True, "source": i13("I13_1", 3), "lockedDieIds": ["D004"], "keychains": key(("I13_1", 2))},
         {"accepted": True, "freeUnlockUsed": False, "keychains": key(("I13_1", 2))},
         {"accepted": True, "source": c154("ctl_01"), "lockedDieIds": ["D002"], "keychains": key(("I13_1", 2))}],
        ("§8例", "撤回后顺序", "免费先于钥匙串"))
    put("撤回中间的骰子：其余骰子保持原锁定顺序", state(["D005", "D002", "D004", "D001"], keys=[("I13_1", 3)]), [un("D004"), un("D005")],
        [{"accepted": True, "lockedDieIds": ["D005", "D002", "D001"]}, {"accepted": True, "lockedDieIds": ["D002", "D001"]}], "撤回后顺序")
    put("撤回最后一颗已锁骰：允许，锁定列表为空", state(["D002"], keys=[("I13_1", 2)]), [un("D002")],
        [{"accepted": True, "lockedDieIds": [], "keychains": key(("I13_1", 1))}], "撤回最后一颗")
    put("本手还没掷过：拒绝，不耗免费额度和钥匙串", state([], card="ctl_01", keys=[("I13_1", 3)], rolled=False), [un("D001")],
        [{"accepted": False, "reason": "not_rolled", "source": None, "freeUnlockUsed": False, "keychains": key(("I13_1", 3))}], "没掷过拒绝")
    put("目标不是已锁的骰子：拒绝", state(["D001"], keys=[("I13_1", 3)]), [un("D002")],
        [{"accepted": False, "reason": "not_locked", "lockedDieIds": ["D001"], "keychains": key(("I13_1", 3))}])
    put("免费撤回已用、没有钥匙串：没有来源，拒绝", state(["D001"], card="ctl_01", free_used=True), [un("D001")],
        [{"accepted": False, "reason": "no_source", "lockedDieIds": ["D001"]}])
    put("§8 例 续：徒手且免费额度已用，撤骰失败，钥匙串不耗次", state(["D001"], card="ctl_01", keys=[("I13_1", 2)], free_used=True, no_items=True),
        [un("D001")], [{"accepted": False, "reason": "no_items", "keychains": key(("I13_1", 2)), "lockedDieIds": ["D001"]}], ("§8例", "徒手禁用钥匙串"))
    if mismatches:
        raise ValueError("hand-computed unlock expectations disagree with the reference:\n  " + "\n  ".join(mismatches))
    return out


# ---- assembly, coverage, artifacts ---------------------------------------------------------------------------------

def build_all(cfg):
    new_cases, new_infos = build_new_cases(cfg)
    old_cases, old_infos, excluded, seen = carried_cases(cfg)
    functions = build_functions(cfg)
    unlock = build_unlock()
    cases, infos = new_cases + old_cases, new_infos + old_infos
    require(len({c["id"] for c in cases}) == len(cases), "duplicate case ids")
    return {"cases": cases, "infos": infos, "excluded": excluded, "seen": seen, "functions": functions, "unlock": unlock}


def card_coverage(cases, infos):
    """Per-card trigger coverage over all cases (keeps the coverage of the carried inputs from shrinking)."""
    table = {card: Counter() for card in ordered(SCORING)}
    for case, info in zip(cases, infos):
        inp = case["input"]
        kind = {c["instanceId"]: c["definitionId"] for c in inp["controllers"]}
        disabled, fired = set(inp["disabledControllerIds"]), set(info["triggered"])
        flags = {}
        for emitter, ability in info["sources"]:
            for card in {ability, kind[emitter]} - {None}:
                if card not in table or (card == "C41" and kind[emitter] != "C41"):
                    continue
                f = flags.setdefault(card, Counter())
                if card == "C41" or ability == card:
                    f["hit" if emitter in fired else "miss"] += 1
                    if emitter in fired and kind[emitter] == card: f["real_hit"] += 1
                    if emitter in fired and kind[emitter] == "C41" and card != "C41": f["mimic_hit"] += 1
        for instance in disabled:
            flags.setdefault(kind[instance], Counter())["disabled"] += 1
        for card, f in flags.items():
            if card not in table:
                continue
            row = table[card]
            row["cases"] += 1
            for key in ("hit", "miss", "disabled"):
                row[key] += 1 if f[key] else 0
            row["duplicate"] += 1 if f["real_hit"] >= 2 else 0
            row["mimic"] += 1 if f["mimic_hit"] else 0
            if case["source"] == "new":
                row["new_cases"] += 1
    names = ("cases", "new_cases", "hit", "miss", "disabled", "duplicate", "mimic")
    return {card: {k: row[k] for k in names} for card, row in table.items()}


def effect_coverage(cfg, cases):
    """For each scoring effect code: in how many cases removing it changes the result, and the score."""
    out = {code: Counter() for code in SCORING_EFFECTS}
    for case in cases:
        for code in sorted(effects_of(cfg, case["input"]["modifierId"])):
            without, _ = score(case["input"], cfg, drop_effect=code)
            changed = without != case["expected"]
            require(code in SCORING_EFFECTS or not changed, f"{case['id']}: session-only effect {code} changed the score result")
            if code in SCORING_EFFECTS:
                out[code]["cases"] += 1
                out[code]["changesResult"] += 1 if changed else 0
                out[code]["changesScore"] += 1 if without["score"] != case["expected"]["score"] else 0
    return {code: {k: out[code][k] for k in ("cases", "changesResult", "changesScore")} for code in SCORING_EFFECTS}


def interaction_problems(cfg, cases, infos):
    """Every new scoring effect: an effective case, a zero / not-triggered case, a same-name stacking and a mimic case."""
    problems = []
    for effect in NEW_SCORING_EFFECTS:
        for kind in INTERACTIONS:
            tagged = [(c, i) for c, i in zip(cases, infos) if f"{effect}:{kind}" in c.get("tags", [])]
            good = []
            for c, info in tagged:
                fx = effects_of(cfg, c["input"]["modifierId"])
                if kind == "none" and not c["input"]["modifierId"]:
                    good.append(c["id"]) if c["input"]["stageKind"] == "boss" else None
                    continue
                if effect not in fx:
                    continue
                without, _ = score(c["input"], cfg, drop_effect=effect)
                if kind == "effect" and without["score"] != c["expected"]["score"]:
                    good.append(c["id"])
                elif kind == "none" and without["score"] == c["expected"]["score"]:
                    good.append(c["id"])
                elif kind == "stack":
                    fired = Counter(info["kinds"][e] for e in info["triggered"] if info["kinds"][e] and
                                    next(x["definitionId"] for x in c["input"]["controllers"] if x["instanceId"] == e) != "C41")
                    if fired and max(fired.values()) >= 2:
                        good.append(c["id"])
                elif kind == "mimic":
                    mimics = {x["instanceId"] for x in c["input"]["controllers"] if x["definitionId"] == "C41"}
                    if mimics & set(info["triggered"]):
                        good.append(c["id"])
            if not good:
                problems.append(f"{effect}: no {kind} case")
    return problems


def coverage(cfg, built):
    cases, infos = built["cases"], built["infos"]
    table = card_coverage(cases, infos)
    problems = []
    category = {card: name for name, members in CATEGORY.items() for card in members}
    for card, row in table.items():
        if not row["hit"]: problems.append(f"{card}: no triggering case")
        if card in CONDITIONAL and not row["miss"]: problems.append(f"{card}: no natural non-triggering case")
        if not row["disabled"]: problems.append(f"{card}: no disabled case")
        if card in category:
            if not row["duplicate"]: problems.append(f"{card} ({category[card]}): no same-name stacking case")
            if not row["mimic"]: problems.append(f"{card} ({category[card]}): no mimic case")
    effects = effect_coverage(cfg, cases)
    problems += [f"modifier effect {code}: no case where it changes the result" for code, row in effects.items() if not row["changesResult"]]
    problems += interaction_problems(cfg, cases, infos)
    tags = Counter(t for c in cases for t in c.get("tags", []))
    problems += [f"RULES_DELTA v112 §9 / §4 item without a scoring case: {t}" for t in SPEC9_SCORING_TAGS if not tags[t]]
    for name, wanted in REQUIRED_FUNCTION_TAGS.items():
        have = Counter(t for e in built["functions"][name] for t in e["tags"])
        problems += [f"{name}: no vector for {t}" for t in wanted if not have[t]]
    have = Counter(t for e in built["unlock"] for t in e["tags"])
    problems += [f"unlock: no vector for {t}" for t in REQUIRED_UNLOCK_TAGS if not have[t]]
    return {"cards": table, "effects": effects}, problems


# Numbers quoted in the rules text the configuration must agree with (v112 §3, §7.2; v111 §12.3 for the cards).
SPEC_TOP = {"configVersion": CONFIG_VERSION, "saveSchemaVersion": 9, "maxHandLevel": 12, "maxColorLevel": 12, "goldAdd100": 50,
            "glassContributionMultiplier": 3, "glassBreakPercent": 15, "maxFaceWeight": 5, "bonusPerUnusedRoll": 3}
# id -> (minCycle, maxCycle, tier, effects, amount or None when §3 does not state one). From the §3 tables and the §2 tier mapping.
SPEC_MODIFIERS = {
    "B02": (1, 2, 1, ["NoItems"], None), "B13": (1, 2, 1, ["SealOdd"], None), "B17": (1, 3, 1, ["SealRed"], None),
    "B26": (1, 3, 1, ["FirstHalf"], None), "B10": (1, 1, 1, ["CapacityDelta"], -1), "B20": (1, 2, 1, ["SmallHandsOnly"], None),
    "B21": (1, 3, 1, ["NoRepeatHand"], None), "B16": (2, 3, 2, ["SealHigh"], None), "B09": (2, 4, 2, ["RollsDelta"], -1),
    "B27": (2, 4, 2, ["SubmissionsDelta"], -1), "B22": (2, 4, 2, ["NoRed"], None), "B28": (3, 5, 2, ["ZeroLevels"], None),
    "B06": (3, 7, 2, ["EnchantSilence"], None), "B30": (3, 7, 2, ["LaterHalf"], None), "B19": (5, 7, 3, ["HandHalf"], None),
    "B33": (8, 8, 4, ["SubmissionsDelta"], -2), "B36": (8, 8, 4, ["NoRed", "NoBlue"], None), "B38": (8, 8, 4, ["SealAlternate", "HandHalf"], None),
    "B11": (2, 7, 2, ["TargetPercent"], 160), "B31": (8, 8, 4, ["TargetPercent"], 250), "B32": (8, 8, 4, ["RollsFixed"], 2),
    "B05": (1, 2, 1, ["SealHighest"], None), "B12": (2, 4, 2, ["TollPerRoll"], 2), "B24": (3, 5, 2, ["LevelsDown"], 3),
    "B25": (2, 5, 2, ["DisableRandomPerHand"], 1), "B29": (4, 7, 3, ["MultiplierHalf"], None), "B34": (8, 8, 4, ["BestHandOnly"], None),
    # B37 second version (§3.3, §3.5 "万籁俱寂第二版", user 2026-11-29): §3.3 states no amount for it, so none is checked.
    "B35": (8, 8, 4, ["GrowthHalf", "LevelsDown"], 3), "B37": (8, 8, 4, ["EnchantSilence", "SealHighest"], None),
    "B39": (8, 8, 4, ["BaseAddHalf"], None), "B40": (2, 2, 2, ["PipFlip"], None),
}
SPEC_PARAMS = {
    "C02": {"scoreMultiplier100": 300}, "C09": {"scoreMultiplier100": 250, "capacityDelta": -1}, "C31": {"scoreMultiplier100": 300, "minSamePip": 4},
    "C33": {"scoreMultiplier100": 300, "firstMinusSecondAtLeast": 3, "minDice": 2}, "C42": {"scoreMultiplier100": 400, "destroyChancePercentAfterValidSubmission": 15},
    "C53": {"factorUnits2": [1, 2, 2, 3, 4, 4, 6, 6, 8]}, "C71": {"pip": 6, "stepNumerator": 3, "stepDenominator": 2},
    "C87": {"minSamePip": 4, "stepNumerator": 3, "stepDenominator": 2}, "C89": {"stepNumerator": 13, "stepDenominator": 10},
    "C100": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 15}, "C101": {"scoreMultiplier100": 300, "submissionsDelta": -1},
    "C103": {"maxOwnedPermanentDice": 4, "strictMaxOwnedPermanentDice": 3, "scoreMultiplier100": 200, "strictScoreMultiplier100": 300},
    "C130": {"scoreMultiplier100": 300}, "C138": {"scoreMultiplier100": 250, "goldCost": 2},
    "C06": {"additiveBonus100": 300, "minDistinct": 3}, "C08": {"additiveBonus100": 200}, "C11": {"additiveBonus100": 800}, "C14": {"additiveBonus100": 400},
    "C18": {"additiveBonus100": 500}, "C28": {"additiveBonus100": 400, "minDistinctPairs": 2}, "C30": {"additiveBonus100": 250, "minSamePip": 3},
    "C32": {"additiveBonus100": 300}, "C40": {"additiveBonus100": 450}, "C46": {"additiveBonus100": 200}, "C47": {"additivePerController100": 60},
    "C49": {"additivePerFive100": 150, "noFiveMultiplier100": 50}, "C63": {"additivePerPermanentDie100": 50}, "C74": {"additiveBonus100": 400},
    "C75": {"additiveBonus100": 450, "maxRollsUsed": 1}, "C77": {"additiveBonus100": 250}, "C81": {"additiveBonus100": 800}, "C82": {"additiveBonus100": 450},
    "C83": {"additiveBonus100": 600}, "C86": {"additiveBonus100": 800}, "C88": {"additiveBonus100": 600, "minDice": 4}, "C102": {"additiveBonus100": 450},
    "C104": {"additiveBonus100": 450, "minDice": 3}, "C105": {"additiveBonus100": 300}, "C106": {"additiveBonus100": 250, "minDice": 3},
    "C139": {"goldPerStep": 10, "additivePerGoldStep100": 50}, "C141": {"initialAdditive100": 400, "decayPerClear100": 100, "expireGrowth": 4},
    "C144": {"additiveBonus100": 400}, "C147": {"additivePerPoolDie100": 60}, "C148": {"additivePerUnusedRoll100": 100},
    "C149": {"additiveBonus100": 800, "requiredDice": 1}, "C150": {"additivePerPreviousSubmit100": 200}, "C151": {"additivePerEmptyOrdinarySlot100": 125},
    "C152": {"additivePerCommon100": 60, "rarity": "common"}, "C153": {"additiveBonus100": 450, "submissionOrdinal": 0},
    "C10": {"pip": 1, "perDieAdd": 15}, "C13": {"oddPerDieAdd": 8}, "C17": {"pips": [1, 2, 3], "perDieAdd": 9}, "C20": {"lastActualCapacitySlotPip": 6, "perDieAdd": 24},
    "C27": {"baseAddPerDistinctPairedPip": 20}, "C39": {"effectiveColor": "blue", "perDieAdd": 9}, "C44": {"baseAddPerFrozenGold": 2},
    "C48": {"baseAddPerEmptySubmitSlot": 15}, "C50": {"baseAdd": 30}, "C70": {"baseAddPerPoolDie": 9}, "C72": {"poolPipSumMultiplier": 3},
    "C76": {"baseAddPerExtraRoll": 15}, "C80": {"pairSum": 7, "baseAddPerPair": 30}, "C92": {"perDieAdd": 15}, "C93": {"dieContributionMultiplier": 3},
    "C107": {"perDieAdd": 20}, "C108": {"baseAddPerPip": 6, "index": 0}, "C135": {"baseAddPerItem": 15}, "C29": {"minimumStraightLength": 4},
    "C43": {"levelAddPerSource": 1}, "C84": {"handMultAdd100": 200, "minSamePip": 2}, "C85": {"handMultAdd100": 400, "minSamePip": 3},
    "C143": {"retriggers": 2, "requiredDice": 2}, "C19": {"minOneAdd100": 250, "minTwoAdd100": 150}, "C91": {"minDice": 3, "additiveBonus100": 250},
    "C125": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 20}, "C137": {"additivePerMatch100": 100},
    "C155": {"minFours": 4, "minOnes": 2, "scoreMultiplier100": 200, "enhancedScoreMultiplier100": 400}, "C156": {"targetDivisor": 2, "additiveBonus100": 500},
    "C51": {"growthKind": "additive", "growthStart": 100, "growthEvent": 80}, "C54": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 10},
    "C55": {"growthKind": "base", "growthStart": 12, "growthEvent": 3}, "C56": {"growthKind": "additive", "growthStart": 100, "growthEvent": 40},
    "C57": {"growthKind": "additive", "growthStart": 100, "growthEvent": 80, "minRedGroup": 3}, "C58": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 15},
    "C59": {"growthKind": "base", "growthStart": 12, "growthEvent": 3}, "C60": {"growthKind": "additive", "growthStart": 100, "growthEvent": 50},
    "C61": {"growthKind": "additive", "growthStart": 100, "growthEvent": 50}, "C62": {"growthKind": "base", "growthStart": 12, "growthEvent": 1},
    "C129": {"growthKind": "additive", "growthStart": 100, "growthEvent": 250}, "C132": {"growthKind": "additive", "growthStart": 100, "growthEvent": 250},
    "C134": {"growthKind": "additive", "growthStart": 100, "growthEvent": 40}, "C36": {"indices": [0, 1, 2], "delta": 1}, "C37": {"indices": [0, 1, 2], "delta": -1},
    "C119": {"facesPerDie": 2}, "C122": {"pip": 5}, "C123": {"pips": [2, 3], "lowPipDelta": 1, "highPipDelta": -2, "highPipFloor": 3},
    "C124": {"delta": 2}, "C126": {"delta": 2}, "C127": {"minDice": 2, "sourceIndex": 0}, "C154": {"freeUnlocksPerHand": 1},
}
CULTIVATION = ids("C07 C15 C26 C36 C37 C38 C115 C117 C118 C119 C120 C121 C122 C123 C124 C126 C127")


def tier_for(min_cycle, max_cycle):
    """§2: window start 1 -> 1, 2-3 -> 2, 4-7 -> 3, final -> 4."""
    if min_cycle == 8 and max_cycle == 8:
        return 4
    return 1 if min_cycle == 1 else 2 if min_cycle <= 3 else 3


def check_config(cfg):
    """The configuration contract this reference relies on (RULES_DELTA v112 §7.2, v111 §12.3). Stops before any vector is built."""
    require(cfg.get("configVersion") == CONFIG_VERSION, f"P0Config.json is {cfg.get('configVersion')!r}, not {CONFIG_VERSION}; stop and report")
    problems = [f"{key}: config {cfg.get(key)!r}, rules text {value!r}" for key, value in SPEC_TOP.items() if cfg.get(key) != value]
    definitions = {c["id"]: c for c in cfg["controllers"]}
    for card, params in SPEC_PARAMS.items():
        for key, value in params.items():
            actual = definitions.get(card, {}).get("parameters", {}).get(key)
            if actual != value:
                problems.append(f"{card}.{key}: config {actual!r}, rules text {value!r}")
    colors = {c["id"]: (c.get("baseAdd100"), c.get("addPerLevel100")) for c in cfg["colorDefinitions"]}
    if colors != {"all_blue": (25, 50), "all_red": (50, 50)}: problems.append(f"colour adds {colors}")
    if [r["factor100"] for r in cfg["redRewards"]] != [100, 100, 100, 200, 300, 450, 600, 800, 1100]: problems.append("red group table")
    rules = cfg["enchantRules"]
    if (rules.get("baseAdd"), rules.get("scoreAdd100")) != (15, 150): problems.append("enchantment numbers")
    if cfg["growthCatchupPerCycle"] != {"additive": 50, "base": 6, "multiplier": 10}: problems.append("growthCatchupPerCycle")
    if set(definitions) & REMOVED: problems.append("removed cards are still defined")
    if set(definitions) - set(rules["nonSubmitControllerIds"]) != SCORING: problems.append("scoring card inventory")
    if {c for c, d in definitions.items() if "growthKind" in d["parameters"]} != GROWTH: problems.append("growth card inventory")
    if {c for c, d in definitions.items() if d["isCultivation"]} != CULTIVATION: problems.append("cultivation card inventory")
    rarities = Counter(d["rarity"] for d in definitions.values())
    if (rarities["common"], rarities["uncommon"], rarities["rare"]) != (29, 87, 34): problems.append(f"rarity counts {dict(rarities)}")

    # §7.2 boss modifiers.
    mods = cfg["bossModifiers"]
    got_ids = [m["id"] for m in mods]
    removed = cfg.get("removedBossModifierIds")
    if got_ids != sorted(got_ids): problems.append("bossModifiers are not in ascending id order")
    if got_ids != ACTIVE_MODIFIERS: problems.append(f"boss modifier ids {got_ids}")
    if removed != list(RETIRED_MODIFIERS): problems.append(f"removedBossModifierIds {removed!r}")
    if removed and (set(removed) & set(got_ids) or sorted(set(removed) | set(got_ids)) != [f"B{i:02d}" for i in range(1, 41)]):
        problems.append("removed and active modifier ids must be disjoint and together B01-B40")
    used_codes = {e for m in mods for e in m["effects"]}
    if used_codes & set(RETIRED_EFFECTS): problems.append(f"retired effect codes still used: {sorted(used_codes & set(RETIRED_EFFECTS))}")
    if used_codes - set(SCORING_EFFECTS) - set(SESSION_EFFECTS): problems.append(f"effect codes outside the whitelist: {sorted(used_codes - set(SCORING_EFFECTS) - set(SESSION_EFFECTS))}")
    if {"DisableLeftmost", "DisableRarity"} & (set(SCORING_EFFECTS) | set(SESSION_EFFECTS)): problems.append("BY-06 whitelist")
    if set(NEW_EFFECTS) - (set(SCORING_EFFECTS) | set(SESSION_EFFECTS)): problems.append("new effect codes missing from the whitelist")
    for m in mods:
        spec = SPEC_MODIFIERS.get(m["id"])
        if spec is None:
            continue
        lo, hi, tier, effects, amount = spec
        if (m.get("minCycle"), m.get("maxCycle")) != (lo, hi): problems.append(f"{m['id']} window {m.get('minCycle')}-{m.get('maxCycle')}, rules text {lo}-{hi}")
        if m.get("tier") != tier or m.get("tier") != tier_for(m.get("minCycle"), m.get("maxCycle")): problems.append(f"{m['id']} tier {m.get('tier')}, rules text {tier}")
        if sorted(m["effects"]) != sorted(effects): problems.append(f"{m['id']} effects {m['effects']}, rules text {effects}")
        if amount is not None and m.get("amount") != amount: problems.append(f"{m['id']} amount {m.get('amount')}, rules text {amount}")
        if not (1 <= m["minCycle"] <= m["maxCycle"] <= 7 and m["tier"] in (1, 2, 3)) and not (m["minCycle"] == m["maxCycle"] == 8 and m["tier"] == 4):
            problems.append(f"{m['id']} window / tier shape")
        for code in ("TollPerRoll", "LevelsDown", "DisableRandomPerHand"):
            if code in m["effects"] and not (isinstance(m["amount"], int) and m["amount"] > 0): problems.append(f"{m['id']} {code} amount must be a positive integer")
        if "TargetPercent" in m["effects"] and not m["amount"] > 100: problems.append(f"{m['id']} TargetPercent must be above 100")
        if {"ZeroLevels", "LevelsDown"} <= set(m["effects"]): problems.append(f"{m['id']} has both ZeroLevels and LevelsDown")
        # §7.2: these four are non-empty; `details` may be an empty string (W4-13, adopted by the rules text).
        for field in ("displayName", "description", "shortText", "hint"):
            if not (isinstance(m.get(field), str) and m[field].strip()): problems.append(f"{m['id']} {field} is empty")
        if not isinstance(m.get("details"), str): problems.append(f"{m['id']} details is not a string")
    regular = [m for m in mods if m["maxCycle"] <= 7]
    finals = [m for m in mods if m["minCycle"] == 8]
    if len(regular) < 8 or len(finals) < 2: problems.append("at least 8 regular and 2 final modifiers")
    for cycle in range(1, 8):
        if sum(1 for m in regular if m["minCycle"] <= cycle <= m["maxCycle"]) < 3: problems.append(f"cycle {cycle} has fewer than 3 basic candidates")
    # §6: every boss target x every TargetPercent / 100 is an even integer (W4-09).
    percents = sorted({m["amount"] for m in mods if "TargetPercent" in m["effects"]})
    for stage in cfg["stages"]:
        if stage["stageKind"] != "boss":
            continue
        target = int(stage["normalTarget"])
        for p in percents:
            if (target * p) % 100 or ((target * p) // 100) % 2:
                problems.append(f"{stage['stageId']} target {target} x {p}% is not an even integer")
    require(not problems, "configuration disagrees with the rules text:\n  " + "\n  ".join(problems))


def check_spec_examples(cfg):
    """Worked numbers of RULES_DELTA v112 (and the v111 formula examples it keeps) that are pure arithmetic."""
    examples = [
        ("v111 §2 1200", final_score(20, 300, 200, 700, Fraction(5, 2), Fraction(1, 2))[0], 1200),
        ("v111 §2 ×2.75 减半", halve_hand_mult(275), 137),
        ("v111 §14 3060", final_score(17, 800, 300, 150, Fraction(2) * Fraction(3, 2))[0], 3060),
        ("§4.1 0+3+6+2", sum([0, 3, 6, 2]), 11),
        ("§4.2 钱包 5 → 5、3、1", [roll_toll(u, True, 2, w)["walletAfter"] for u, w in ((0, 5), (1, 5), (2, 3))], [5, 3, 1]),
        ("§4.2 下一手", [(roll_toll(0, True, 2, 1)["toll"], roll_toll(1, True, 2, 1)["rejected"])], [(0, True)]),
        ("§4.3 5 级 → 2，2 级 → 0", [level_after(5, 3), level_after(2, 3)], [2, 0]),
        ("§4.5 ×3、×2.5、×2.25、×0.5", [halve_factor(Fraction(3)), halve_factor(Fraction(5, 2)), halve_factor(Fraction(3, 2) ** 2), halve_factor(Fraction(1, 2))],
         [Fraction(2), Fraction(7, 4), Fraction(13, 8), Fraction(1, 2)]),
        ("§4.6 目标 1,000，三手 400、900、600：400、900、900，没有达标", stage_chain(["400", "900", "600"], True), ["400", "900", "900"]),
        ("§4.6 照常累加是 1,900，会过关", (stage_chain(["400", "900", "600"], False)[-1], int(stage_chain(["400", "900", "600"], False)[-1]) >= 1000), ("1900", True)),
        ("§4.6 若第二手 1,000：本关得分 1,000，达标", (stage_chain(["400", "1000"], True), int(stage_chain(["400", "1000"], True)[-1]) >= 1000), (["400", "1000"], True)),
        ("§4.6 三手 400、900、600 没有达标", any(int(s) >= 1000 for s in stage_chain(["400", "900", "600"], True)), False),
        ("§4.7 (4+7+4)×3、20→10、15→7", [(4 + halve_add(15) + halve_add(9)) * 3, halve_add(20), halve_add(15)], [45, 10, 7]),
        ("§4.8 1、1、6、2", [flip_pip(x) for x in (1, 1, 6, 2)], [6, 6, 1, 5]),
        ("§6 厚墙要求 5 的倍数", [t for t in range(1, 41) if (t * 160) % 100 == 0 and (t * 160 // 100) % 2 == 0], list(range(5, 41, 5))),
        ("§6 天堑要求 4 的倍数", [t for t in range(1, 41) if (t * 250) % 100 == 0 and (t * 250 // 100) % 2 == 0], list(range(4, 41, 4))),
        ("§2 例 第 7 周期 d = 1 不增加", window_candidates(cfg, 7, "B02 B09 B06 B12 B30 B19".split())["relaxDistance"], 2),
        ("§2 例 第 7 周期放宽到 d = 2", window_candidates(cfg, 7, "B02 B09 B06 B12 B30 B19".split())["candidates"], ["B11", "B24", "B25", "B28", "B29"]),
    ]
    bad = [f"{name}: {actual!r} != {wanted!r}" for name, actual, wanted in examples if actual != wanted]
    require(not bad, "rules text examples do not follow from the rules:\n  " + "\n  ".join(bad))
    return len(examples)


def render(header, cases, functions, unlock):
    dump = lambda o: json.dumps(o, ensure_ascii=False, separators=(",", ":"))  # noqa: E731
    lines = ["{" + ",\n".join(f"{dump(k)}:{dump(v)}" for k, v in header.items()) + ',\n"cases":[']
    for i, c in enumerate(cases):
        meta = {k: v for k, v in c.items() if k not in ("input", "expected")}
        lines.append("{%s,\n \"input\":%s,\n \"expected\":%s}%s" % (dump(meta)[1:-1], dump(c["input"]), dump(c["expected"]), "," if i + 1 < len(cases) else ""))
    lines.append('],\n"functions":{')
    names = list(functions)
    for j, name in enumerate(names):
        lines.append(f"{dump(name)}:[")
        entries = functions[name]
        lines.extend(dump(e) + ("," if i + 1 < len(entries) else "") for i, e in enumerate(entries))
        lines.append("]" + ("," if j + 1 < len(names) else ""))
    lines.append('},\n"unlock":[')
    lines.extend(dump(e) + ("," if i + 1 < len(unlock) else "") for i, e in enumerate(unlock))
    lines.append("]}")
    return "\n".join(lines) + "\n"


def artifacts(cfg, built):
    cases, excluded = built["cases"], built["excluded"]
    table, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    by_source = dict(Counter(c["source"] for c in cases))
    spec_sha = {rel(p): digest(p) for p in RULES + [CONFIG]}
    header = {"schema": SCHEMA, "configVersion": cfg["configVersion"], "inputSha256": spec_sha, "caseCount": len(cases), "casesBySource": by_source,
              "functionCounts": {k: len(v) for k, v in built["functions"].items()}, "unlockCount": len(built["unlock"]),
              "fieldNotes": FIELD_NOTES, "openReadings": OPEN_READINGS, "openReadingsDoc": OPEN_READINGS_DOC}
    text = render(header, cases, built["functions"], built["unlock"])
    carried = [c for c in cases if c["source"] == SOURCE_VECTORS.name]
    by_v111_source = Counter(c["derivedFrom"]["v111Source"] for c in carried)
    excluded_by_source = Counter(e["v111Source"] for e in excluded)
    note_kinds = Counter(n.split("：")[0][:40] for c in carried for n in c["derivedFrom"]["notes"])
    by_modifier = Counter(c["input"]["modifierId"] or "(none)" for c in cases)
    tags = Counter(t for c in cases for t in c.get("tags", []))
    inputs = [Path(__file__).resolve(), CONFIG, ROOT / "tools" / "v112_config.py", SOURCE_VECTORS] + RULES
    provenance = {
        "generator": rel(__file__), "schema": SCHEMA, "configVersion": cfg["configVersion"],
        "derived_from_production_code": False,
        "independence": "期望值只来自规格文本与配置数据；没有读取或运行 DicePrototype/Assets/Game/Core、UI、Runtime、Tests，tools/balance_sim/*.cs，"
                        "也没有读取 docs/specs/v112/TEST_CHANGES.md。GoldenScoresV111.json 只取输入。",
        "input_sha256": {rel(p): digest(p) for p in inputs},
        "golden": rel(GOLDEN), "golden_sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(),
        "cases": len(cases), "cases_by_source": by_source,
        "carried_inputs": {"file": rel(SOURCE_VECTORS), "inputs": built["seen"], "kept": len(carried), "excluded": len(excluded),
                           "kept_by_v111_source": dict(sorted(by_v111_source.items())), "excluded_by_v111_source": dict(sorted(excluded_by_source.items())),
                           "kept_with_formal_notes": sum(1 for c in carried if c["derivedFrom"]["notes"]), "formal_note_kinds": dict(note_kinds.most_common())},
        "new_cases": by_source.get("new", 0),
        "hand_checked_cases": sum(1 for c in cases if c["handChecked"]),
        "functions": {k: len(v) for k, v in built["functions"].items()}, "unlock_vectors": len(built["unlock"]),
        "excluded_inputs": excluded,
        "cases_by_modifier": dict(sorted(by_modifier.items())),
        "modifier_effect_coverage": table["effects"],
        "new_effect_interactions": {e: {k: [c["id"] for c in cases if f"{e}:{k}" in c.get("tags", [])] for k in INTERACTIONS} for e in NEW_SCORING_EFFECTS},
        "spec9_scoring_tags": {t: [c["id"] for c in cases if t in c.get("tags", [])] for t in SPEC9_SCORING_TAGS},
        "function_tags": {name: {t: [e["id"] for e in built["functions"][name] if t in e["tags"]] for t in wanted} for name, wanted in REQUIRED_FUNCTION_TAGS.items()},
        "unlock_tags": {t: [e["id"] for e in built["unlock"] if t in e["tags"]] for t in REQUIRED_UNLOCK_TAGS},
        "coverage_by_card": table["cards"],
        "open_readings": OPEN_READINGS, "open_readings_doc": OPEN_READINGS_DOC,
        "production_comparison": "Not part of this script. The C# side compares its own results with GoldenScoresV112.json.",
    }
    return text, json.dumps(provenance, ensure_ascii=False, indent=2) + "\n"


def verify():
    cfg = load(CONFIG)
    check_config(cfg)
    examples = check_spec_examples(cfg)
    built = build_all(cfg)
    _, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    cases = built["cases"]
    by_source = Counter(c["source"] for c in cases)
    print(f"config {cfg['configVersion']}: contract ok, {examples} rules-text examples ok")
    print(f"cases {len(cases)}: " + ", ".join(f"{k} {v}" for k, v in by_source.items()) + f"; excluded inputs {len(built['excluded'])} of {built['seen']}")
    print("functions " + ", ".join(f"{k} {len(v)}" for k, v in built["functions"].items()) + f"; unlock {len(built['unlock'])}")
    print(f"hand-checked cases {sum(1 for c in cases if c['handChecked'])}; coverage ok for {len(SCORING)} scoring cards, "
          f"{len(NEW_SCORING_EFFECTS)} new scoring effects and {len(SPEC9_SCORING_TAGS)} section 9 / 4 items")
    return cfg, built


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "verify"
    require(mode in ("verify", "write", "check"), "usage: v112_golden.py verify|write|check")
    cfg, built = verify()
    if mode == "verify":
        return
    golden, provenance = artifacts(cfg, built)
    if mode == "write":
        EVIDENCE.parent.mkdir(parents=True, exist_ok=True)
        GOLDEN.write_text(golden, encoding="utf-8", newline="\n")
        EVIDENCE.write_text(provenance, encoding="utf-8", newline="\n")
        print(f"wrote {len(built['cases'])} cases to {rel(GOLDEN)} and {rel(EVIDENCE)}")
    else:
        for path, wanted in ((GOLDEN, golden), (EVIDENCE, provenance)):
            require(path.exists() and path.read_bytes().decode("utf-8") == wanted, f"{rel(path)} differs from the generator")
        print("golden and provenance match the generator exactly")


if __name__ == "__main__":
    main()
