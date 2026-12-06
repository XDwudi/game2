"""Independent p1.1.5 reference scorer, pure rule functions, shop-shelf vectors and golden vectors
(docs/specs/v115/RULES_DELTA.md).

Written from the rules text and the configuration data only. It never reads or runs the game's C# code, its tests or
the balance simulator. It starts from tools/v113_golden.py (the previous reference, written the same way; p1.1.4 has the
p1.1.3 rules): the ten scoring steps and everything p1.1.5 keeps are unchanged from there. Re-derived from the text:
RULES_DELTA v115 section 2 (scatter as the 14th hand, the colour moved into the hand multiplier H, the hand table),
section 3 (the required straight length and the longest run L), sections 4 and 5 (50 changed cards, C159-C161),
section 6 (growth categories, scoring with the value before growth, the growth plan with C148 r x 10 and C161 25 x g,
retrigger events), section 7 (the boss effects on the new terms) and the configuration contract of section 9. The
shop shelf follows RULES_DELTA v111 section 9.1 as written down in tools/v08_session_vectors.py and
docs/specs/v111/W3B2_NOTES.md section 5.

    python tools/v115_golden.py verify   # config contract, spec examples, build + coverage
    python tools/v115_golden.py write    # verify, then write GoldenScoresV115.json and the provenance file
    python tools/v115_golden.py check    # verify, then fail if the files on disk differ from `write`

GoldenScoresV114.json is read for its INPUTS only (frozen submissions). Its expected values were produced under
p1.1.3 / p1.1.4 rules and are never consulted (the only values read from it are the eight shelf strings, used once to
re-check the copied shelf procedure, see W4_NOTES).

Points where the rules text is silent or ambiguous are listed in docs/specs/v115/W4_OPEN_READINGS.md (G- rows); the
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
CONFIG = DATA / "P0Config.json"
GOLDEN = DATA / "GoldenScoresV115.json"
# The p1.1.4 vectors whose inputs are carried (GoldenScoresV114.json = GoldenScoresV113.json with a new version header).
# Only the data folder is read: tools/balance_sim/** is outside what this reference may read (W4 brief).
SOURCE = DATA / "GoldenScoresV114.json"
SOURCE_LABEL = "GoldenScoresV114.json"
SOURCE_SCHEMA = "v113-golden-1"
SOURCE_CONFIG_VERSION = "p1.1.4"
SHELF_PROCEDURE = ROOT / "tools" / "v08_session_vectors.py"
EVIDENCE = ROOT / "evidence" / "v115" / "rules" / "golden-provenance.json"
OPEN_READINGS_DOC = "docs/specs/v115/W4_OPEN_READINGS.md"
SCHEMA = "v115-golden-1"
CONFIG_VERSION = "p1.1.5"
RULES = [ROOT / p for p in (
    "docs/specs/v115/RULES_DELTA.md", "docs/specs/v115/UPDATE_PLAN.md", "docs/specs/v115/W4_OPEN_READINGS.md",
    "docs/specs/v113/RULES_DELTA.md", "docs/specs/v113/UPDATE_PROPOSAL.md",
    "docs/specs/v112/RULES_DELTA.md", "docs/specs/v112/UPDATE_PROPOSAL.md", "docs/specs/v111/RULES_DELTA.md",
    "docs/specs/v111/W3B2_NOTES.md", "docs/specs/v11/RULES_DELTA.md", "docs/specs/v10/RULES_SPEC.md",
    "docs/specs/v09/RULES_SPEC.md", "docs/specs/v08/RULES_DELTA.md", "docs/specs/P0_v0.6.md")]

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


# ---- card classes. p1.1.5 (RULES_DELTA v115 §4, §5, §6.1) on top of the p1.1.3 classification (p1.1.4 = p1.1.3 rules):
# A group (§4.1) adds its growth value to the hand multiplier H; the C group (§4.3) and C161 add their growth value to the
# additive zone (C148 also r x 1); C135 reads 25 + growth per item; C82, C149, C74 gain a fixed factor, C86 and C159 a
# computed one; C06 and C160 become whole-hand base adds; C20, C24, C34, C35 add to the die; C03, C20, C80, C92, C106,
# C109, C137, C147 gain retriggers. C84 / C85 lose their fixed hand-multiplier add (HAND_ADD is gone).
RETIRED_CARDS = ("C78", "C79")
REMOVED = ids("C04 C16 C23 C90 C128 C145") | set(RETIRED_CARDS)
ADD_FIXED = ids("C30 C32 C46 C74 C88 C91 C104 C105 C106")
ADD_COUNTED = ids("C19 C47 C49 C63 C137 C139 C141 C147 C150 C151 C152")
ADD_GROWTH = ids("C51 C56 C57 C60 C61 C129 C132 C134")
MULT_FIXED = ids("C02 C09 C31 C33 C42 C74 C82 C101 C130 C138 C142 C149")
MULT_OTHER = ids("C53 C71 C86 C87 C89 C103 C155 C157 C158 C159")
MULT_GROWTH = ids("C54 C58 C100 C125")
BASE_GROWTH = ids("C55 C59 C62")
PER_DIE = ids("C10 C13 C17 C20 C24 C34 C35 C39 C45 C92 C93 C94 C107")
BASE_HAND = ids("C06 C27 C44 C48 C50 C70 C72 C76 C80 C108 C135 C160")
# §6.1 new growth categories: hand multiplier (A group), conditional additive (C group and C161), per-item base (C135).
HAND_GROWTH = ids("C11 C81 C83 C84 C85")
COND_GROWTH = ids("C08 C14 C18 C28 C40 C75 C77 C102 C144 C148 C153 C156 C161")
ITEM_GROWTH = ids("C135")
NEW_GROWTH = HAND_GROWTH | COND_GROWTH | ITEM_GROWTH
# Cards whose growth is planned at submission (§6.2, §6.5); C135 grows on item use (§6.4), a session event.
PLAN_GROWTH = HAND_GROWTH | COND_GROWTH
RETRIGGER = ids("C64 C65 C66 C67 C68 C69 C109 C143")
RETRIGGER_RIDERS = ids("C03 C20 C80 C92 C106 C137 C142 C147")
SWITCHES = ids("C03 C12 C24 C25 C29 C73 C146")
PLAN_ONLY = ids("C01 C07 C15 C26 C36 C37 C38 C43 C117 C118 C119 C122 C123 C124 C126 C127")
FACE_CARDS = ("C117", "C118", "C119", "C122", "C123", "C124", "C126", "C127")
# The p1.1.4 growth cards (growthKind in the configuration, with a shop catch-up value).
GROWTH = ADD_GROWTH | MULT_GROWTH | BASE_GROWTH
SCORING = (ADD_FIXED | ADD_COUNTED | ADD_GROWTH | MULT_FIXED | MULT_OTHER | MULT_GROWTH | BASE_GROWTH | PER_DIE
           | BASE_HAND | HAND_GROWTH | COND_GROWTH | RETRIGGER | RETRIGGER_RIDERS | SWITCHES | PLAN_ONLY | {"C41"})
# §4.4 C06 and §5 C160 / C161 "每次提交都触发"; §4.5 C109 "任何颗数都触发" (minDice 1).
ALWAYS = (ids("C01 C03 C06 C09 C38 C42 C45 C46 C47 C49 C50 C53 C63 C64 C65 C94 C101 C108 C109 C117 C118 C119 C122 C123 C124 C141 "
              "C157 C158 C160 C161") | GROWTH)
CONDITIONAL = SCORING - ALWAYS - {"C41"}
CATEGORY = {"additive": ADD_FIXED | ADD_COUNTED | COND_GROWTH, "multiplier": MULT_FIXED | MULT_OTHER,
            "base": (PER_DIE | BASE_HAND), "growth": GROWTH, "hand": HAND_GROWTH}
# The capacity cards of §2 (V1.0 / v0.6: 增加提交 +1, 大量提交 +2, 简化提交 -1).
CAPACITY_CARDS = ("C09", "C21", "C22")
# RULES_DELTA v115 §4: the 50 changed cards by group, and §5 the three new cards. Each needs a new case where a real copy
# triggers and one where a real copy is held and does not (for a card that always triggers: held but disabled), W4 brief.
V115_GROUPS = {
    "A": "C11 C83 C81 C84 C85", "B": "C82 C86 C149 C103 C158 C142 C74",
    "C": "C08 C14 C144 C40 C28 C153 C102 C156 C75 C77 C18 C148",
    "D": "C150 C139 C152 C104 C105 C06 C147 C137 C106 C135 C34 C35",
    "E": "C92 C80 C109 C20 C66 C67 C65 C68 C03 C29", "F": "C24 C36 C37 C60",
}
V115_CHANGED = tuple(c for g in V115_GROUPS.values() for c in g.split())
V115_NEW = ("C159", "C160", "C161")
V115_CARDS = V115_CHANGED + V115_NEW
# Cards with a threshold in their condition: one more case on the boundary (tag "卡号:edge").
V115_EDGE_CARDS = ("C08 C11 C18 C28 C29 C34 C35 C40 C68 C74 C75 C77 C81 C84 C85 C86 C102 C103 C104 C106 C109 C139 C147 C148 C149 "
                   "C150 C152 C156 C159 C160 C161 C20 C36 C37 C66 C67").split()
# The p1.1.3 card changes; their carried GoldenScoresV114.json cases keep their tags in derivedFrom.v114Tags. Where p1.1.5
# changed the card the old tag may no longer describe the case; a new case then carries the tag again.
V113_EFFECTS = ("C157", "C158", "C151", "C47", "C142", "C64", "C65", "C69", "C103")
V113_INTERACTIONS = ("effect", "none", "mimic", "mortal")

SMALL_HANDS = ("pair", "two_pair", "trips")
# RULES_DELTA v112 §3.5 / §5 / §7.2: the effect-code whitelist (unchanged in p1.1.3: "范围外 … 首领减益", v113 §1).
SCORING_EFFECTS = ("SealOdd", "SealHigh", "SealRed", "SealAlternate", "SealHighest", "SmallHandsOnly", "NoRepeatHand", "HandHalf",
                   "ZeroLevels", "LevelsDown", "NoRed", "NoBlue", "FirstHalf", "LaterHalf", "GrowthHalf", "EnchantSilence",
                   "MultiplierHalf", "BaseAddHalf", "PipFlip")
# BestHandOnly (B34 独木桥, v112 §4.6) acts after scoring, when the stage score is updated: it never changes the score of one
# hand, so it is a session rule here and frozen B34 submissions score like a plain stage.
SESSION_EFFECTS = ("RollsDelta", "RollsFixed", "SubmissionsDelta", "CapacityDelta", "TargetPercent", "NoItems",
                   "TollPerRoll", "DisableRandomPerHand", "BestHandOnly")
RETIRED_EFFECTS = ("MustFill", "TaxPerDie", "NoReward", "GrowthFreeze", "NoStraight", "SealEven", "SealLow", "SealBlue", "SealFirst",
                   "LoseHalfGold", "HandDowngrade", "DisableLeftmost", "DisableRarity", "PipsOnly")
NEW_EFFECTS = ("SealHighest", "TollPerRoll", "LevelsDown", "DisableRandomPerHand", "MultiplierHalf", "BestHandOnly", "BaseAddHalf", "PipFlip")
# The p1.1.2 scoring effects and the interactions their p1.1.2 cases were tagged with. Those cases are carried (with their
# p1.1.2 tags in derivedFrom.v112Tags); the coverage check keeps requiring them so the coverage cannot shrink.
V112_SCORING_EFFECTS = ("SealHighest", "LevelsDown", "MultiplierHalf", "BaseAddHalf", "PipFlip")
V112_INTERACTIONS = ("effect", "none", "stack", "mimic")
RETIRED_MODIFIERS = ("B01", "B03", "B04", "B07", "B08", "B14", "B15", "B18", "B23")
ACTIVE_MODIFIERS = ("B02 B05 B06 B09 B10 B11 B12 B13 B16 B17 B19 B20 B21 B22 B24 B25 B26 B27 B28 B29 B30 B31 B32 B33 B34 B35 "
                    "B36 B37 B38 B39 B40").split()

# Readings chosen where the rules text is silent; the full text is in docs/specs/v115/W4_OPEN_READINGS.md (G- rows).
OPEN_READINGS = {
    "v113": "docs/specs/v113/W4_OPEN_READINGS.md 的 W4-01–W4-19 与更早的读法对 p1.1.5 没有改动的部分继续适用；W4-01（旧输入）由 G-01 取代，"
            "W4-12 的“散点不可升级”由 RULES_DELTA v115 §2.3 取代，W4-14 的货架自检由 G-02 取代，W4-05 的“长度 ≥ 4 的连续段最多一段”由 v115 §3.2 取代"
            "（所需长度可到 2，多段时取最长、等长取点数较高）。",
    "G-01": "GoldenScoresV114.json 的 2,311 份输入全部原样收进来，按 p1.1.5 重算，编号不变（Z…、V112-…），source 记为 GoldenScoresV114.json，"
            "原 source 与覆盖标签放在 derivedFrom.v114Source / v114Tags，原 derivedFrom 整个放在 derivedFrom.origin。在 p1.1.5 配置下不合法的输入会被剔除并逐条列出"
            "（实际 0 份）。快照结构里没有配置版本字段，“配置版本改为 p1.1.5”落在文件头 configVersion 与每条说明“按 p1.1.5 重算”。"
            "p1.1.5 正式局不会产生的快照照常计分，原因写在 derivedFrom.notes。",
    "G-02": "货架自检：v113 用 tools/balance_sim/baseline 下的 p1.1.1 配置复现 W3B2 §5，那个目录不在本包可读范围。改为用去掉 C159–C161 的 p1.1.5 配置逐字复现"
            "GoldenScoresV114.json 的 8 组货架（方案 §4.9：其余卡的价格、稀有度、商店规则不变），再用完整的 p1.1.5 配置出 8 组新货架。",
    "G-03": "大数致胜 C34、小数出奇 C35 在 p1.1.5 有了提交时的逐骰加分（§4.4），但配置仍把它们列在 nonSubmitControllerIds、scoreEnchantEligible 为 false。"
            "照配置：它们不能带 base10 / mult2 附魔（输入里出现即非法），货架附魔按非提交卡的权重抽；计分时按计分卡处理。",
    "G-04": "牌型提升 C43 的配置参数 scatterCanUpgrade 仍为 false（p1.1.4 遗留），与 RULES_DELTA §2.4“散点也可被升级”及卡面文字相反。照 §2.4：主牌型是散点且与上一手相同"
            "时触发并升级散点；该参数不读。",
    "G-05": "回音壁 C160 的整手基础分写在新字段 retriggerBaseAdd（合计 E × 25 × 触发来源数，釜底抽薪下减半一次后的值），不进 controllerBaseAdds；"
            "baseTotal 含它。C160 每次提交都触发（E = 0 时也在 triggeredSourceIds 里，加 0）。retriggerEvents 是 E，任何样例都输出。",
    "G-06": "水涨船高的 g 数的是本次成长计划 growthChanges 里 delta > 0、halve 为 false、abilityId 不是 C161 的条目（每个真实实例至多一条）："
            "A、C 组卡与原有的 C54（+0.1）、C55、C56、C57。g = 0 时不写 C161 的条目；条目按卡列顺序排列，C161 在它自己的位置。被缴械抽中（本手失效）的卡不成长、不计入。",
    "G-07": "“50 张改动卡与 3 张新卡各至少一条触发与一条不触发”：每次提交都触发的卡（C03、C06、C60、C65、C109、C158、C160、C161）没有自然的不触发，"
            "它们的“不触发”样例是持有但被缴械抽中（失效）。“触发”样例还要求去掉这张卡后结果改变。",
    "G-08": "GoldenScoresV114.json 里按 p1.1.1 写的 family 标签（hit / miss / two_hit / mimic_hit / three_hit / disabled，cardId）原样保留；"
            "p1.1.5 规则下与标签不符的输入（例如数字多多改为每次都触发后的 miss 样例）列在来源记录 carried_family_mismatches，按标签取样例的一方需要改读。",
    "G-09": "交接包所说“RULES_DELTA v115 §4.3 C148 的例子”在 §4.3 里没有写出；采用方案 §4.7 第 12 条（= R-12）的例子：剩 2 次投掷加成 +2、成长 +0.2，"
            "再剩 1 次加成 +1.2、成长 +0.1。",
}

FIELD_NOTES = {
    "input": "沿用 v112-golden-1 的提交快照结构（p1.1.5 不加快照字段：谢幕的“第一次”读 submissionOrdinal = 0，见好就收读 rollsRemaining，囤积居奇读 inventoryCount）。"
             "handLevels 可含 scatter（v115 §2.3），stageHandsUsed 可含 scatter。capacity 是冻结的本手提交栏格数；disabledControllerIds 是冻结的“本关 ∪ 本手”失效名单。",
    "expected": "沿用 v113-golden-1 的计分明细字段，含义不变；colorAdd100 恒为 0，additiveEntries 不再有 kind = color 的条目（颜色进了牌型倍率）。新增字段："
                "retriggerEvents（E：未封印提交骰的再计次数之和）、retriggerBaseAdd（回音壁的整手基础分合计，减半后，含在 baseTotal 里）、"
                "straightRunLength（L：有效点数去重后最长连续段的长度）、straightRequiredLength（Lreq = max(2, 5 − 简单顺子来源数)）、"
                "scatterMult100（H 的散点项：主牌型是散点时散点这一行按等级的值，否则 0）、colorHandMult100（H 的颜色项，红蓝相当触发时为两色之和，被褪红 / 色盲取消的为 0）。"
                "handMultAdd100 是卡牌的牌型倍率加值（A 组 C11、C83、C81、C84、C85 各触发来源的成长值之和）；handMultBeforeModifier100 = max(100, 同点 + 顺子 + 散点 + 颜色 + 卡牌)。"
                "multiplierFactors 新增的来源：C82 ×4、C149 ×3、C74 ×1.5、C86 2^(pairKinds−1)、C103 三档、C142 ×2、C158 (28/25)^n、C159 (150 + 200 × (L − Lreq))/100。"
                "afterScorePlan.growthChanges 新增 A 组、C 组（C148 为 r × 10）与 C161（25 × g）的条目，格式同前。",
    "cases[].tags": "覆盖标签（自定，新样例）：散点各等级、颜色、简单顺子矩阵 k × L、观众席、回音壁、恰好、成长计划、§5 例、R-01…R-13、减益:<效果>，"
                    "以及“卡号:hit / miss / edge”（真实卡触发 / 真实卡在场但不触发或总是触发的卡被缴械 / 边界）与沿用 v113 的“卡号:effect / none / mimic / mortal / stack”。",
    "cases[].derivedFrom": "旧输入的来源（G-01）：file、id（在 GoldenScoresV114.json 里的编号，与本文件编号相同）、v114Source（该输入在 V114 里的 source）、"
                           "v114Tags（V114 新样例的覆盖标签）、origin（V114 记录的 derivedFrom 原样，内含 V112 / V111 的来历与 v112Tags，可空）、rewrites（恒为空：输入没有改写）、"
                           "notes（p1.1.5 正式局不会产生这份快照的原因；空数组表示可以产生）。cardId / family 原样保留（G-08）。",
    "functions.windowCandidates": "同 v112-golden-1：input {cycle 1–8, usedModifierIds}；expected {candidates（Ordinal 升序）, ticketCount, relaxDistance（0 / 1–6 / null）, allRemaining}。",
    "functions.handDisableCandidates": "同 v112-golden-1：input {controllers [{instanceId, alive}], stageDisabledIds, active, ticket}；expected {candidates, ticketCount, handDisabledIds}。",
    "functions.stageScoreAfter": "同 v112-golden-1：input {before, hand, active}；expected {score}。三个分数是十进制整数串。",
    "functions.rollToll": "同 v112-golden-1：input {rollsUsed, active, amount, wallet}；expected {toll, rejected, walletAfter}。",
    "functions.handCapacity": "同 v113-golden-1（v113 §2，p1.1.5 不变）。input {controllers [{instanceId, definitionId, alive}], bindings, stageDisabledIds, handDisabledIds, "
                              "modifierId, itemCapacityBonus, debug}；expected {beforeItems, capacity}。",
    "functions.handUpgradeLegal": "v113 §3 与 v115 §2.3。input {id（牌型或颜色编号，scatter 现在合法）, level（当前实际等级）, permanentDice（当前永久骰数）}；expected {legal}。",
    "functions.altarGrowth": "同 v113-golden-1（v113 §6.2）。input {soldDefinitionId, enchantmentId}；expected {growthDelta}。",
    "functions.specialDiePipRanks": "同 v113-golden-1（v113 §7）。input {permanentDice [[6 个印刷点数], …]}；expected {ranks, counts [{pip, count}]}。",
    "functions.requiredStraightLength": "v115 §3.1（新增）。input {c29Sources（生效的简单顺子来源数 k，百变模仿复制算一个）}；expected {requiredLength（max(2, 5 − k)）}。",
    "shelf": "v111 §9.1 与 W3B2 §5 的抽法，p1.1.5 配置（153 张卡）。input {seed（无符号 32 位）, cycle（1–8）}；expected {offers}：初始货架 4 张，“编号:附魔”逗号连接。",
    "unlock": "同 v112-golden-1（钥匙串与回心转意，v111 §8，p1.1.5 不变）。",
    "selfNamed": "沿用 v113 / v112 / v111 的自定字段（redGroupKey、redMemberIndices、chosenGroupId、enchantBaseAdd、triggeredSourceIds、triggeredControllerIds、input.bindings、"
                 "input.debug、randomChoices[].ticket），以及本文件新增的 tags、derivedFrom.v114Source / v114Tags / origin、functions、shelf 与 unlock 的全部字段名、"
                 "§9 规定的六个新计分字段之外没有新的计分字段。",
    "handChecked": "true 表示生成器里写有手算期望值并已与参考实现核对一致（handChecks 列出这些值）。",
}


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def rel(path):
    return Path(path).resolve().relative_to(ROOT).as_posix()


def digest(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def runs_of(values):
    """The runs of consecutive integers among the distinct values, ascending (6 and 1 are not adjacent)."""
    runs, run = [], []
    for v in sorted(set(values)):
        if run and v == run[-1] + 1:
            run.append(v)
        else:
            if run:
                runs.append(run)
            run = [v]
    if run:
        runs.append(run)
    return runs


def longest_run(values):
    """RULES_DELTA v115 §3.1 L: the length of the longest run of consecutive distinct effective pips (0 for no value)."""
    return max((len(r) for r in runs_of(values)), default=0)


def required_length(cfg, sources):
    """§3.1 Lreq = max(C29.minimumStraightLength, minStraightLength - k x C29.lengthReductionPerSource); k = the effective
    C29 sources (a mimic copying C29 is one more source)."""
    p = next(c for c in cfg["controllers"] if c["id"] == "C29")["parameters"]
    require(isinstance(sources, int) and not isinstance(sources, bool) and sources >= 0, "C29 source count")
    return max(p["minimumStraightLength"], cfg["minStraightLength"] - sources * p["lengthReductionPerSource"])


def straight_members(pips, need):
    """§3.2 StraightMembers(effective pips, Lreq): among the runs of length >= Lreq the longest, a tie to the higher pips;
    for each of its pips the leftmost submitted die. Indices in submission order; empty without a straight."""
    found = [r for r in runs_of(pips) if len(r) >= need]
    if not found:
        return []
    segment = max(found, key=lambda r: (len(r), r[-1]))
    return sorted(pips.index(v) for v in segment)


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
    """Score one frozen submission (public v115-golden-1 input = the v112 snapshot structure, no new snapshot field).
    Returns (expected, info).

    `drop_effect` removes one effect code of the modifier; it exists for coverage analysis only."""
    ctl = {c["id"]: c for c in cfg["controllers"]}
    retired_cards = set(cfg.get("removedControllerIds", [])) | REMOVED
    for c in inp["controllers"]:
        require(c["definitionId"] not in retired_cards, f"retired controller {c['definitionId']!r} (RULES_DELTA v113 §6.1): illegal input")
        require(c["definitionId"] in ctl, f"unknown controller {c['definitionId']!r}")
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
        """v111 §5 / §5.1, v115 §6.1: growthStart + catch-up (always 0 for the p1.1.5 categories) + event growth;
        GrowthHalf reads the event part halved (floored). A mimic reads the state of the card it copies."""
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
    need = required_length(cfg, count["C29"])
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

    def seven_members(total):
        """v115 §4.5 C80 (R-09): for a = 1, 2, 3, m = min(#a, #(7 - a)); the leftmost m dice of pip a and of pip 7 - a."""
        members = []
        for a in range(1, (total + 1) // 2):
            m = min(counts.get(a, 0), counts.get(total - a, 0))
            for pip in (a, total - a):
                members += [i for i in range(n) if pips[i] == pip][:m]
        return sorted(members)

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
        p = par(cid)
        if cid in ALWAYS: return True
        if cid == "C02": return red_n == 0
        if cid == "C07": return ordinal == p["submissionOrdinal"] and n == p["requiredDice"] and pips[p["sourceIndex"]] != pips[p["targetIndex"]]
        if cid in ("C08", "C48"): return n < cap
        if cid == "C10": return p["pip"] in counts
        if cid in ("C11", "C86"): return pair_kinds >= p["minPairKinds"]
        if cid == "C12": return changed_odd
        if cid == "C13": return any(v % 2 for v in pips)
        if cid == "C14": return all(v % 2 for v in pips)
        if cid == "C15": return bool(spread)
        if cid == "C17": return any(v in p["pips"] for v in pips)
        if cid == "C18": return red_n == n - red_n
        if cid == "C19": return min(pips) in (1, 2)
        if cid == "C20": return c20_slot() and pips[n - 1] == p["lastActualCapacitySlotPip"]
        if cid == "C24": return any(cols[i] == "red" and pips[i] == p["redGroupKeyFrom"] for i in range(n))
        if cid == "C25": return red_n > 0
        if cid == "C26": return n == p["requiredDice"]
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
    # adds of C20, C24, C34, C35 are part of the die (v115 §4.7, R-08).
    contributions = []
    for i in range(n):
        v = pips[i]
        for s in sources:
            a = s["ability"]
            if a == "C10" and pips[i] == par(a)["pip"]: v += cut(par(a)["perDieAdd"])
            elif a == "C13" and pips[i] % 2: v += cut(par(a)["oddPerDieAdd"])
            elif a == "C17" and pips[i] in par(a)["pips"]: v += cut(par(a)["perDieAdd"])
            elif a == "C20" and c20_slot() and i == n - 1 and pips[i] == par(a)["lastActualCapacitySlotPip"]: v += cut(par(a)["perDieAdd"])
            elif a == "C24" and cols[i] == "red" and pips[i] == par(a)["redGroupKeyFrom"]: v += cut(par(a)["perDieAdd"])
            elif a in ("C34", "C35") and pips[i] in par(a)["targetPips"]: v += cut(par(a)["perDieAdd"])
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

    # Step 6: retriggers, every source on its own (a mimic gives its own copy). A sealed die still records its count but
    # adds nothing (v115 §4.7). p1.1.5 riders: C03 the first die, C20 the last 6, C80 the 7-pairs, C92 the one-colour dice,
    # C106 the two ends, C109 the middle (two middles for an even count), C137 the star dice, C147 the first die
    # min(3, pool x 1) times; C65 3 times; C66 / C67 new pips; C68 also on the first submission.
    retriggers = [0] * n
    for s in sources:
        a = s["ability"]
        if not a:
            continue
        p = par(a)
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
    # C158 回旋镖 (v113 §6.1, A03, A04; unchanged in p1.1.5): n = for every submitted die that is not sealed, its retrigger
    # count plus the number of effective 表里如一 sources (each counts once per unsealed submitted die, whatever it adds; W4-04).
    mirror_sources = sum(1 for s in sources if s["ability"] == "C94")
    echo_count = sum(retriggers[i] + mirror_sources for i in range(n) if not sealed[i])

    # Step 7: base total. The four whole-hand kinds are one entry each (W4-03); base entries and enchantments one each.
    # p1.1.5: C06 and C135 are per-source base entries (BaseAddHalf per source, §7); C160 is one total over its triggering
    # sources, halved once (§5, R-04), reported as retriggerBaseAdd.
    kinds = {"C27": hits["C27"] * pair_kinds * par("C27")["baseAddPerDistinctPairedPip"],
             "C44": hits["C44"] * wallet * par("C44")["baseAddPerFrozenGold"],
             "C48": hits["C48"] * (cap - n) * par("C48")["baseAddPerEmptySubmitSlot"],
             "C50": hits["C50"] * par("C50")["baseAdd"]}
    whole_adds = sum(cut(v) for v in kinds.values())
    base_adds = []
    for s in triggered:
        a, value = s["ability"], 0
        if a in BASE_GROWTH: value = growth_value(s)
        elif a == "C06": value = len(counts) * par(a)["baseAddPerDistinctPip"]
        elif a == "C70": value = pool_n * par(a)["baseAddPerPoolDie"]
        elif a == "C72": value = sum(pool_pips) * par(a)["poolPipSumMultiplier"]
        elif a == "C76": value = (rolls_used - 1) * par(a)["baseAddPerExtraRoll"]
        elif a == "C80": value = sum_pairs(par(a)["pairSum"]) * par(a)["baseAddPerPair"]
        elif a == "C108": value = pips[par(a)["index"]] * par(a)["baseAddPerPip"]
        elif a == "C135": value = inventory * (par(a)["baseAddPerItem"] + growth_value(s))
        value = cut(value)
        if value:
            base_adds.append({"emitterId": s["emitter"], "abilityId": a, "amount": str(value)})
    retrigger_base = cut(retrigger_events * par("C160")["baseAddPerRetrigger"] * hits["C160"]) if hits["C160"] else 0
    base_enchants = 0 if silent else sum(1 for s in triggered if s["enchant"] == BASE_ENCHANT_ID)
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
    hand_add = sum(growth_value(s) for s in triggered if s["ability"] in HAND_GROWTH)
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
        p = par(a)
        if a in ADD_FIXED: return p["additiveBonus100"]
        if a in ADD_GROWTH: return growth_value(s)
        if a == "C148": return rolls_left * p["additivePerUnusedRoll100"] + growth_value(s)  # R-12
        if a in COND_GROWTH: return growth_value(s)
        if a == "C19": return p["minOneAdd100"] if min(pips) == 1 else p["minTwoAdd100"]
        if a == "C47": return held * p["additivePerController100"]
        if a == "C49": return fives * p["additivePerFive100"]
        if a == "C63": return permanent * p["additivePerPermanentDie100"]
        if a == "C137": return len(star_matches(s)) * p["additivePerMatch100"]
        if a == "C139": return (wallet // p["goldPerStep"]) * p["additivePerGoldStep100"]
        if a == "C141": return p["initialAdditive100"] - p["decayPerClear100"] * int(s["state"]["growth"])
        if a == "C147": return pool_n * p["additivePerPoolDie100"]
        if a == "C150": return ordinal * p["additivePerPreviousSubmit100"]
        if a == "C151": return empty_slots * p["additivePerEmptyOrdinarySlot100"]
        if a == "C152": return common_n * p["additivePerCommon100"]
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
        if a == "C158": return Fraction(p["echoMultiplier100"], 100) ** echo_count if echo_count else None
        # v115 §5 C159 (R-02): (150 + 200 x (L - Lreq)) / 100 per triggering source.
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
    for e in slots_plan:
        if "delta" in e:
            growth_changes.append(e)
        elif others > 0:
            growth_changes.append({"ownerInstanceId": e["instanceId"], "abilityId": "C161", "delta": par("C161")["growthEvent"] * others,
                                   "reset": False, "halve": False})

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
                    others_ = [f for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]) if f["pip"] != up[i]["pip"]]
                    for f in others_[:p["facesPerDie"]]:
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

    # C43 requests clamp on the ACTUAL level (v112 §4.3), whatever LevelsDown or ZeroLevels read for scoring. v115 §2.4: the
    # target is this primary hand, scatter included.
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
    }
    info = {"sources": [[s["emitter"], s["ability"]] for s in sources], "triggered": [s["emitter"] for s in triggered],
            "kinds": {s["emitter"]: s["ability"] for s in sources}, "echoCount": echo_count, "straightDice": straight_dice,
            "retriggerEvents": retrigger_events, "runLength": run_length, "need": need}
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
    """v111 §8 UnlockDie (unchanged in p1.1.2 and p1.1.3), reduced to taking a locked die back. Returns one result per command."""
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


# ---- pure rule functions new in p1.1.3 (RULES_DELTA v113 §2, §3, §6.2, §7) -----------------------------------------

def retired_controller_ids(cfg):
    return set(cfg.get("removedControllerIds", [])) | REMOVED


def capacity_core(cfg, sources, fx, amount):
    """v113 §2 `Capacity` (ruling A07): base 5, 增加提交 +1, 大量提交 +2, 简化提交 -1 per source (a mimic counts as the card it
    copies, a disabled card or a mimic of one gives nothing), 窄门 CapacityDelta; at least 1 and at most the ordinary cap
    maxSubmitCapacity (8) in EVERY run, debug runs included (as in p1.1.2). Only expansion items can go past 8, and only
    under a debug run's outer cap (hand_capacity). 窄门 is summed with the cards before the one clamp (W4-19)."""
    par = {c["id"]: c["parameters"] for c in cfg["controllers"]}
    delta = sum(par[s["ability"]]["capacityDelta"] for s in sources if s["ability"] in CAPACITY_CARDS)
    return min(cfg["maxSubmitCapacity"], max(1, cfg["initialSubmitCapacity"] + delta + (amount if "CapacityDelta" in fx else 0)))


def hand_capacity(cfg, controllers, bindings, stage_disabled, hand_disabled, modifier_id, item_bonus, debug):
    """v113 §2: capacity = min(上限, Capacity(card list, stage bindings, stage list ∪ hand list, boss rule) + itemCapacityBonus).
    Recomputed at every StartHand after 缴械 has drawn the hand list. Capacity itself stops at the ordinary 8 in every run
    (A07); the outer bound is the run's cap: 8, or debug.maxSubmitCapacity in a debug run, so only expansion items go past 8."""
    order = [c["instanceId"] for c in controllers]
    require(len(set(order)) == len(order), "duplicate instance ids")
    definitions = {c["id"] for c in cfg["controllers"]}
    for c in controllers:
        require(set(c) == {"instanceId", "definitionId", "alive"} and isinstance(c["alive"], bool), "handCapacity controller fields")
        require(c["definitionId"] not in retired_controller_ids(cfg), f"retired controller {c['definitionId']!r} (RULES_DELTA v113 §6.1): illegal input")
        require(c["definitionId"] in definitions, f"unknown controller {c['definitionId']!r}")
    require(isinstance(debug, bool), "debug")
    alive = [c for c in controllers if c["alive"]]
    alive_ids = {c["instanceId"] for c in alive}
    require(len(alive) <= (cfg["debug"]["maxControllerInstances"] if debug else cfg["maxControllerInstances"]), "controller count")
    unique = set(cfg["shop"]["uniqueControllerIds"])
    held = Counter(c["definitionId"] for c in alive)
    require(debug or not [d for d in unique if held[d] > 1], "two alive copies of a unique card exist only in a debug run (v111 §9.3)")
    mimics = {c["instanceId"] for c in alive if c["definitionId"] == "C41"}
    require(isinstance(bindings, dict) and set(bindings) == mimics, "bindings name exactly the alive mimics")
    require(all(t is None or t in order for t in bindings.values()), "a binding names a card of the list or null")
    stage, hand = list(stage_disabled), list(hand_disabled)
    require(len(set(stage)) == len(stage) and len(set(hand)) == len(hand), "duplicate disabled ids")
    require(set(stage) <= alive_ids and set(hand) <= alive_ids and not set(stage) & set(hand),
            "disabled ids are alive cards, and a card is on one list only (the hand draw excludes the stage list, v112 §4.4)")
    modifier = modifier_of(cfg, modifier_id)
    fx = set(modifier["effects"]) if modifier else set()
    amount = modifier["amount"] if modifier else 0
    if "DisableRandomPerHand" in fx:
        require(len(hand) <= amount, f"{modifier_id} disables {amount} card(s) per hand")
    else:
        require(not hand, "a per-hand list needs an effective DisableRandomPerHand modifier (v112 §4.4)")
    require(isinstance(item_bonus, int) and item_bonus >= 0, "itemCapacityBonus")
    instances = [{"instanceId": c["instanceId"], "definitionId": c["definitionId"], "enchantmentId": "none"} for c in alive]
    # A binding to a card that is no longer alive gives the mimic nothing (C41 retargetOnLossInStage = false).
    sources = resolve_sources(instances, {m: (t if t in alive_ids else None) for m, t in bindings.items()}, set(stage) | set(hand))
    before = capacity_core(cfg, sources, fx, amount)
    top = cfg["debug"]["maxSubmitCapacity"] if debug else cfg["maxSubmitCapacity"]
    return {"beforeItems": before, "capacity": min(top, before + item_bonus)}


def hand_upgrade_legal(cfg, hand_id, level, permanent):
    """v113 §3 IsHandLegal: a colour while level < 12; a hand while level < its maximum and the permanent dice reach its
    requirePermanentDice. The submit capacity is not compared. p1.1.5 (RULES_DELTA v115 §2.3): scatter is the 14th hand,
    upgradable like any other (maxLevel 12, requirePermanentDice 0)."""
    hands = {h["id"]: h for h in cfg["handDefinitions"]}
    colors = {c["id"]: c for c in cfg["colorDefinitions"]}
    require(hand_id in hands or hand_id in colors, f"{hand_id!r} is not an upgradable hand or colour")
    require(isinstance(level, int) and not isinstance(level, bool) and level >= 0, "level")
    require(isinstance(permanent, int) and not isinstance(permanent, bool) and 0 <= permanent <= cfg["maxPermanentDice"], "permanentDice")
    if hand_id in colors:
        top = colors[hand_id]["maxLevel"]
        require(level <= top, "level above the colour's maximum")
        return {"legal": level < top}
    top = hands[hand_id]["maxLevel"]
    require(level <= top, "level above the hand's maximum")
    return {"legal": level < top and permanent >= hands[hand_id]["requirePermanentDice"]}


def altar_growth(cfg, sold_id, enchantment_id):
    """v113 §6.2: a sale that the altar takes adds the sold card's base buy price x growthEvent (percent units; 4 = x0.04).
    The enchantment premium is not counted. Selling the altar itself adds nothing (W4-10)."""
    definitions = {c["id"]: c for c in cfg["controllers"]}
    require(sold_id not in retired_controller_ids(cfg), f"retired controller {sold_id!r} (RULES_DELTA v113 §6.1): illegal input")
    require(sold_id in definitions, f"unknown controller {sold_id!r}")
    require(enchantment_id in {e["id"] for e in cfg["enchantments"]}, f"unknown enchantment {enchantment_id!r}")
    if sold_id == "C100":
        return {"growthDelta": 0}
    return {"growthDelta": definitions[sold_id]["buyPrice"] * definitions["C100"]["parameters"]["growthEvent"]}


def special_die_pip_ranks(cfg, permanent_dice):
    """v113 §7: count the printed pips of all faces of the permanent dice; rank by (count descending, pip descending).
    A pip that does not appear is not ranked; with no permanent die the ranking is [6] (W4 brief; W4-11)."""
    require(isinstance(permanent_dice, list) and len(permanent_dice) <= cfg["maxPermanentDice"], "at most 8 permanent dice")
    for die in permanent_dice:
        require(isinstance(die, list) and len(die) == 6 and all(isinstance(p, int) and 1 <= p <= 6 for p in die), "six printed pips 1-6 per die")
    counts = Counter(p for die in permanent_dice for p in die)
    if not counts:
        return {"ranks": [6], "counts": [{"pip": 6, "count": 0}]}
    ranked = sorted(counts, key=lambda p: (-counts[p], -p))
    return {"ranks": ranked, "counts": [{"pip": p, "count": counts[p]} for p in ranked]}


FUNCTIONS = {
    "windowCandidates": lambda cfg, i: window_candidates(cfg, i["cycle"], i["usedModifierIds"]),
    "handDisableCandidates": lambda cfg, i: hand_disable_candidates(i["controllers"], i["stageDisabledIds"], i["active"], i["ticket"]),
    "stageScoreAfter": lambda cfg, i: stage_score_after(i["before"], i["hand"], i["active"]),
    "rollToll": lambda cfg, i: roll_toll(i["rollsUsed"], i["active"], i["amount"], i["wallet"]),
    "handCapacity": lambda cfg, i: hand_capacity(cfg, i["controllers"], i["bindings"], i["stageDisabledIds"], i["handDisabledIds"],
                                                 i["modifierId"], i["itemCapacityBonus"], i["debug"]),
    "handUpgradeLegal": lambda cfg, i: hand_upgrade_legal(cfg, i["id"], i["level"], i["permanentDice"]),
    "altarGrowth": lambda cfg, i: altar_growth(cfg, i["soldDefinitionId"], i["enchantmentId"]),
    "specialDiePipRanks": lambda cfg, i: special_die_pip_ranks(cfg, i["permanentDice"]),
    "requiredStraightLength": lambda cfg, i: {"requiredLength": required_length(cfg, i["c29Sources"])},
}
FUNCTION_INPUT_KEYS = {
    "windowCandidates": {"cycle", "usedModifierIds"}, "handDisableCandidates": {"controllers", "stageDisabledIds", "active", "ticket"},
    "stageScoreAfter": {"before", "hand", "active"}, "rollToll": {"rollsUsed", "active", "amount", "wallet"},
    "handCapacity": {"controllers", "bindings", "stageDisabledIds", "handDisabledIds", "modifierId", "itemCapacityBonus", "debug"},
    "handUpgradeLegal": {"id", "level", "permanentDice"}, "altarGrowth": {"soldDefinitionId", "enchantmentId"},
    "specialDiePipRanks": {"permanentDice"}, "requiredStraightLength": {"c29Sources"},
}


# ---- the shop shelf (RULES_DELTA v111 §9.1; procedure of tools/v08_session_vectors.py and W3B2_NOTES §5) -------------

MASK32 = 0xFFFFFFFF
# §9.1, copied from the text (not read from the configuration; the contract below checks the configuration agrees).
ENCHANT_ORDER = ("slotless", "base10", "mult2", "submit1", "roll1")  # after "none"
ENCHANT_WEIGHTS_SCORING = {"slotless": 18, "base10": 10, "mult2": 4, "submit1": 9, "roll1": 9}
ENCHANT_WEIGHTS_NON_SUBMIT = {"slotless": 50, "base10": 0, "mult2": 0, "submit1": 25, "roll1": 25}
ENCHANT_PERCENT_BY_CYCLE = (10, 20, 35, 45, 55, 60, 65, 65)
CHEAP_FIRST_OFFER_MAX_PRICE = 4   # "先尝试从基础价不高于 4 金的候选出首张"
SHELF_SEEDS = (1, 0, 20261030, 4294967295)
SHELF_CYCLES = (1, 3)
# The eight shelf strings of GoldenScoresV114.json (150 cards, the p1.1.3 / p1.1.4 card table; tools/v113_golden.py first
# reproduced W3B2_NOTES §5 with them). The frozen p1.1.1 configuration that self-check used lies under tools/balance_sim,
# which this reference may not read, so the procedure is re-checked here instead: the p1.1.5 configuration with the three
# new cards taken out (v115 §5; §1 and UPDATE_PLAN §4.9 keep every other price, rarity and shop rule) must give exactly
# these strings (G-02). They are compared with the file on disk as well.
V114_SHELVES = {
    (1, 1): "C39:none,C139:none,C81:none,C108:none", (1, 0): "C135:none,C52:none,C124:none,C151:slotless",
    (1, 20261030): "C137:none,C142:submit1,C127:roll1,C76:none", (1, 4294967295): "C126:none,C15:none,C13:none,C129:none",
    (3, 1): "C39:slotless,C111:slotless,C135:base10,C83:submit1", (3, 0): "C135:none,C137:none,C01:mult2,C114:slotless",
    (3, 20261030): "C137:mult2,C135:mult2,C129:none,C54:mult2", (3, 4294967295): "C126:none,C57:none,C156:base10,C35:none",
}


class ShopStream:
    """xorshift32 with rejection sampling (tools/v08_session_vectors.py). The initial state is seed ^ shopSeedXor, a zero
    state is replaced by zeroSeedReplacement."""

    def __init__(self, cfg, seed):
        require(isinstance(seed, int) and 0 <= seed <= MASK32, "seed is an unsigned 32-bit integer")
        self.state = (seed ^ cfg["rng"]["shopSeedXor"]) & MASK32 or cfg["rng"]["zeroSeedReplacement"]

    def next(self):
        x = self.state
        x ^= (x << 13) & MASK32
        x ^= x >> 17
        x ^= (x << 5) & MASK32
        self.state = x
        return x

    def index(self, count):
        require(count > 0, "NextIndex of an empty range")
        limit = (MASK32 // count) * count
        while True:
            u = (self.next() - 1) & MASK32
            if u < limit:
                return u % count


def shelf_enchant(cfg, stream, card_id, cycle):
    """§9.1: one shop-stream ticket NextIndex(100 x W); (100 - P) x W tickets are "none", then P x weight per enchantment."""
    weights = ENCHANT_WEIGHTS_NON_SUBMIT if card_id in cfg["enchantRules"]["nonSubmitControllerIds"] else ENCHANT_WEIGHTS_SCORING
    total = sum(weights.values())
    percent = ENCHANT_PERCENT_BY_CYCLE[cycle - 1]
    ticket = stream.index(100 * total)
    if ticket < (100 - percent) * total:
        return "none"
    ticket -= (100 - percent) * total
    for e in ENCHANT_ORDER:
        if ticket < percent * weights[e]:
            return e
        ticket -= percent * weights[e]
    raise AssertionError("enchantment ticket outside the table")


def shelf(cfg, seed, cycle, held=()):
    """The initial controller shelf of a fresh shop: shop.initialControllerOffers cards drawn without replacement by
    offerWeight from the cards sorted by id (Ordinal), the first from the cards of base price <= 4 (the cheap guarantee:
    no enchantment ticket in cycles 1-2), each followed by its enchantment ticket. Held unique cards are filtered (v111
    §9.3); the vectors hold nothing."""
    require(isinstance(cycle, int) and 1 <= cycle <= 8, "cycle 1-8")
    stream = ShopStream(cfg, seed)
    unique = set(cfg["shop"]["uniqueControllerIds"])
    choices = sorted((c for c in cfg["controllers"] if not (c["id"] in unique and c["id"] in set(held))), key=lambda c: c["id"])
    out = []
    for i in range(cfg["shop"]["initialControllerOffers"]):
        pool, guaranteed = choices, False
        if i == 0:
            cheap = [c for c in choices if c["buyPrice"] <= CHEAP_FIRST_OFFER_MAX_PRICE]
            if cheap:
                pool, guaranteed = cheap, True
        ticket = stream.index(sum(c["offerWeight"] for c in pool))
        picked = None
        for option in pool:
            ticket -= option["offerWeight"]
            if ticket < 0:
                picked = option
                break
        enchant = "none" if guaranteed and cycle <= 2 else shelf_enchant(cfg, stream, picked["id"], cycle)
        out.append(f"{picked['id']}:{enchant}")
        choices = [c for c in choices if c is not picked]
    return ",".join(out)


def build_shelf(cfg):
    out = []
    for cycle in SHELF_CYCLES:
        for seed in SHELF_SEEDS:
            out.append({"id": f"SH-{len(out) + 1:02d}", "description": f"种子 {seed}、第 {cycle} 周期第一家商店的初始货架（4 张，编号:附魔）",
                        "input": {"seed": seed, "cycle": cycle}, "expected": {"offers": shelf(cfg, seed, cycle)}})
    return out


def check_shelf_procedure(cfg):
    """Before the procedure is used with p1.1.5: the p1.1.5 card table without C159-C161 must give the eight shelves of
    GoldenScoresV114.json (V114_SHELVES, which also must equal the file on disk). A difference means either the copied
    procedure or an unannounced shop change (price, rarity, weight, enchantment table) of an existing card (G-02)."""
    on_disk = {(e["input"]["cycle"], e["input"]["seed"]): e["expected"]["offers"] for e in load(SOURCE)["shelf"]}
    require(on_disk == V114_SHELVES, "the shelf strings of GoldenScoresV114.json differ from the ones copied into V114_SHELVES")
    base = copy.deepcopy(cfg)
    base["controllers"] = [c for c in base["controllers"] if c["id"] not in V115_NEW]
    base["shop"]["uniqueControllerIds"] = [c for c in base["shop"]["uniqueControllerIds"] if c not in V115_NEW]
    bad = [f"cycle {c}, seed {s}: {shelf(base, s, c)} != {want}" for (c, s), want in V114_SHELVES.items() if shelf(base, s, c) != want]
    require(not bad, "the shelf procedure does not reproduce GoldenScoresV114.json without the three new cards:\n  " + "\n  ".join(bad))
    return len(V114_SHELVES)


# ---- legality of a frozen submission -------------------------------------------------------------------------------

def stage_budgets(cfg, controllers, bindings, modifier_id, hand_disabled, stage_disabled, debug=False):
    """Rolls per hand and the submit capacity use the cards enabled for this hand (stage list ∪ hand list: v112 §4.4
    "预算", v113 §2); the stage's submissions are fixed when the stage starts and only see the stage list (v113 §2
    "提交次数不变"). 再给一次 C78 and 多交一手 C79 are retired (v113 §6.1). The capacity is Capacity(this hand) before
    expansion items, which stops at the ordinary 8 in debug runs too (A07); `debug` no longer changes it."""
    modifier = modifier_of(cfg, modifier_id)
    fx = set(modifier["effects"]) if modifier else set()
    amount = modifier["amount"] if modifier else 0
    every = set(hand_disabled) | set(stage_disabled)

    def enchants(e, off):
        return 0 if "EnchantSilence" in fx else sum(1 for c in controllers if c["instanceId"] not in off and c["enchantmentId"] == e)

    stage_abilities = Counter(s["ability"] for s in resolve_sources(controllers, bindings, set(stage_disabled)) if s["ability"])
    if "RollsFixed" in fx:
        rolls = amount
    else:
        rolls = max(1, cfg["totalRollsPerHand"] + enchants("roll1", every) + (amount if "RollsDelta" in fx else 0))
    chances = max(1, cfg["submissionsPerStage"] + enchants("submit1", set(stage_disabled)) - stage_abilities["C101"]
                  + (amount if "SubmissionsDelta" in fx else 0))
    capacity = capacity_core(cfg, resolve_sources(controllers, bindings, every), fx, amount)
    return rolls, chances, capacity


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
    """A legal p1.1.5 frozen submission. Structural problems always raise. Problems that only say "a formal p1.1.5
    game would not produce this snapshot" raise for new cases and are returned as notes for carried inputs (G-01)."""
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
        need(d not in retired_controller_ids(cfg), f"retired controller {d} (RULES_DELTA v113 §6.1)")
        need(d in definitions, f"unknown or removed controller {d}")
        need(c["enchantmentId"] in ("none", "slotless", "base10", "mult2", "submit1", "roll1"), "enchantment")
        need(not (c["enchantmentId"] in ("base10", "mult2") and d in non_submit), "score enchant on a non-scoring controller")
        need(isinstance(c["growth"], int) and c["growth"] >= 0 and isinstance(c["growthCatchup"], int) and c["growthCatchup"] >= 0, "growth state")
        # v115 §6.1: the p1.1.5 growth categories have no shop catch-up value; their grown value is ordinary state.
        need(c["growthCatchup"] == 0 or d in GROWTH, "catch-up on a card that is not a p1.1.4 growth card")
        need(c["growth"] == 0 or d in GROWTH or d in NEW_GROWTH or d == "C141", "growth on a card without growth")
        need(d != "C141" or c["growth"] < definitions["C141"]["parameters"]["expireGrowth"], "C141 is removed at this count")
        need(c["turnoverUnits2"] == 3, "turnoverUnits2 is no longer read and stays at its initial value")
        need(c["activeColor"] in (("red", "blue") if d == "C45" else ("",)), "activeColor")
        need(c["starPip"] in (range(1, 7) if d == "C137" else (0,)), "starPip")
    # v111 §9.3 (unique list extended by v113 §6.5): a formal game never holds two copies of a unique card; debug may (W4-13).
    held = Counter(c["definitionId"] for c in ctl)
    twice = [d for d in ordered(set(cfg["shop"]["uniqueControllerIds"])) if held[d] > 1]
    formal(debug or not twice, f"同时持有两张同名唯一卡 {'、'.join(twice)}：p1.1.5 正式局不会出现（v111 §9.3、v113 §6.5、v115 §4.2），只有调试局可以")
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
            formal(not disabled, f"{inp['modifierId'] or '没有生效的减益'}：p1.1.5 正式局没有失效名单（本关失效名单恒空，v112 §4.4），这里有 {len(disabled)} 张")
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
    rolls, chances, capacity = stage_budgets(cfg, ctl, bindings, inp["modifierId"], set(disabled), stage_off, debug)
    # v113 §2: the per-hand capacity is min(cap, Capacity(this hand) + expansion items); the snapshot does not say how many
    # expansion items were used, so only "not below Capacity(this hand)" can be checked (W4-03).
    formal(inp["capacity"] >= capacity, f"提交栏 {inp['capacity']} 格少于 p1.1.5 本手的格数 {capacity}（v113 §2 按“本关 ∪ 本手”失效名单重算；只有扩容符能再加格）")
    formal(inp["rollsUsed"] + inp["rollsRemaining"] >= rolls, f"本手投掷预算 {inp['rollsUsed'] + inp['rollsRemaining']} 少于 p1.1.5 的每手投掷次数 {rolls}")
    formal(inp["submissionsRemainingBefore"] <= chances and ordinal == chances - inp["submissionsRemainingBefore"],
           f"提交次数与 p1.1.5 入关时的本关提交次数 {chances} 不一致")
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


# ---- the inputs of GoldenScoresV114.json, recomputed under p1.1.5 --------------------------------------------------

def carried_cases(cfg):
    """Every input of GoldenScoresV114.json, unchanged, scored under p1.1.5 (G-01). An input that is illegal under the
    p1.1.5 configuration would be excluded and listed; none is. Only `id`, `source`, `description`, `cardId`, `family`,
    `tags`, `derivedFrom` and `input` are read; the old expected values are never read."""
    content = load(SOURCE)
    require(content.get("schema") == SOURCE_SCHEMA and content.get("configVersion") == SOURCE_CONFIG_VERSION, "GoldenScoresV114.json header")
    cases, infos, excluded = [], [], []
    for old in content["cases"]:
        inp = copy.deepcopy(old["input"])
        remote = any(d["faces"] and d["pip"] != next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]) for d in inp["dice"])
        try:
            notes = validate(old["id"], inp, cfg, remote_allowed=remote, carried=True)
        except ValueError as error:
            excluded.append({"file": rel(SOURCE), "id": old["id"], "v114Source": old["source"], "reason": str(error),
                             "description": old["description"], "v114Tags": list(old.get("tags", []))})
            continue
        expected, info = score(inp, cfg)
        case = {"id": old["id"], "description": f"V114 样例 {old['id']} 的输入按 p1.1.5 重算。原说明：{old['description']}", "source": SOURCE_LABEL}
        case.update({k: old[k] for k in ("cardId", "family") if k in old})
        case.update({"derivedFrom": {"file": rel(SOURCE), "id": old["id"], "v114Source": old["source"], "origin": old.get("derivedFrom"),
                                     "v114Tags": list(old.get("tags", [])), "rewrites": [], "notes": notes},
                     "handChecked": False, "input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
    return cases, infos, excluded, len(content["cases"])


# ---- new scoring cases (p1.1.5) ------------------------------------------------------------------------------------

# Base submissions under p1.1.5 with no card and every level 0 (hand rows of RULES_DELTA v115 §2.3, colours §2.2):
PAIR = "3b 3b 5b 4r 2b"     # 17 pips, one pair x2.5, mixed colours, L = 4 (2-5), 5 dice fill the 5 slots   -> 42.5 -> 42
FOUR = "3b 3b 5b 4r"        # 15 pips, one pair x2.5, mixed, 4 permanent dice, one empty slot             -> 37.5 -> 37
THREE = "3b 3b 5b"          # 11 pips, one pair x2.5 + all blue x1 = x3.5, 3 permanent dice                -> 38.5 -> 38
SCAT = "1r 3b 5b 6b 2b"     # 17 pips, five distinct pips, L = 3 (1-3): scatter x1 at level 0, mixed        -> 17
STR = "1r 2b 3b 4r 5b"      # 15 pips, straight x10, mixed                                                  -> 150
STR6 = "1r 2b 3b 4r 5b 6b"  # 21 pips, six-run straight x10 (a 6-slot hand)                                  -> 210
TWO = "3b 3b 5b 5b 2r"      # 18 pips, two pair x4, pairKinds 2, mixed                                      -> 72
FH = "5b 5b 5b 2r 2b"       # 19 pips, full house x6 (three 5, two 2), mixed                                -> 114
QUADS = "5b 5b 5b 5b 2r"    # 22 pips, quads x8, pairKinds 1                                                -> 176
TRIPS = "4b 4b 4b 1r 2b"    # 15 pips, trips x5, mixed                                                      -> 75
# §3.1 longest runs L = 2 ... 6 with distinct pips and mixed colours (scatter x1 without a straight, straight x10 with).
RUN = {2: "2b 3r 6b", 3: "1r 2b 3b 6b", 4: "1r 2b 3b 4b 6b", 5: "1r 2b 3b 4b 5b", 6: "1r 2b 3b 4b 5b 6b"}

# The items of the W4 brief / UPDATE_PLAN §8.1 and RULES_DELTA v115 §2-§7, §12 that need a scoring case.
V115_SPEC_TAGS = (
    [f"散点:{lv}级" for lv in range(13)]
    + ["散点:非主牌型", "散点:带颜色", "§2.4C43散点", "§2.4C43散点满级",
       "颜色:全蓝H", "颜色:全红H", "颜色:全蓝等级", "颜色:全红等级", "颜色:褪红取消", "颜色:色盲取消蓝", "颜色:色盲取消红", "颜色:褪红不管蓝",
       "颜色:红色浪潮", "颜色:蓝色浪潮", "颜色:C18两项", "颜色:C18等级", "颜色:C18褪红", "颜色:C18色盲", "颜色:C18只算一次"]
    + [f"简单顺子:k={k},L={length}" for k in range(4) for length in range(2, 7)]
    + ["简单顺子:模仿", "步步高升:一条龙", "步步高升:回旋镖", "步步高升:一条龙回旋镖",
       "观众席:留池0", "观众席:留池2", "观众席:留池3", "观众席:留池7", "观众席:模仿", "观众席:模仿上限", "观众席:首颗被封",
       "回音壁:E=0", "回音壁:封印", "回音壁:釜底抽薪", "回音壁:多来源", "回音壁:表里如一不算",
       "恰好:葫芦", "恰好:四条", "恰好:四条带对",
       "成长:用成长前的值", "成长计划:A组", "成长计划:C组", "成长计划:模仿不成长", "成长计划:C161", "成长计划:C161不数减半与同名",
       "成长计划:C161数C54", "成长计划:C161不数模仿", "成长计划:C161数旧成长卡", "成长计划:失效不成长",
       "§5例:无简单顺子5连", "§5例:无简单顺子6连", "§5例:一张4连", "§5例:一张5连", "§5例:一张6连", "§5例:两张3连", "§5例:两张6连",
       "§4.3C148例"]
    + [f"R-{i:02d}" for i in range(1, 14)]
    + [f"减益:{code}" for code in ("NoRed", "NoBlue", "HandHalf", "NoRepeatHand", "ZeroLevels", "LevelsDown", "SmallHandsOnly",
                                   "BaseAddHalf", "MultiplierHalf", "GrowthHalf", "封印")])
# §7 tags whose effect code must change the result of the tagged case (the seal tag accepts any seal code).
V115_DEBUFF_CODES = {"NoRed": ("NoRed",), "NoBlue": ("NoBlue",), "HandHalf": ("HandHalf",), "NoRepeatHand": ("NoRepeatHand",),
                     "ZeroLevels": ("ZeroLevels",), "LevelsDown": ("LevelsDown",), "SmallHandsOnly": ("SmallHandsOnly",),
                     "BaseAddHalf": ("BaseAddHalf",), "MultiplierHalf": ("MultiplierHalf",), "GrowthHalf": ("GrowthHalf",),
                     "封印": ("SealOdd", "SealHigh", "SealRed", "SealAlternate", "SealHighest")}


def build_new_cases(cfg):
    """Hand-written p1.1.5 cases (RULES_DELTA v115 §2-§7, §12 R-01-R-13, the W4 brief list). Ids N001 onwards. Every case
    pins its hand-computed score and the fields the description works out; build fails when the scorer disagrees."""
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
            used=None, inv=0, slots=None, item=0, before="0", target="160", debug=False, bind=None, hc=None):
        """`hc` is the hand-computed v113 §2 capacity of this hand before expansion items (compared with stage_budgets)."""
        d = dice(d) if isinstance(d, str) else d
        controllers = cards(c)
        pool = [{"pip": int(t[0]), "color": names[t[1]]} for t in p.split()]
        n = len(d)
        counter[0] += 1
        case_id = f"N{counter[0]:03d}"
        fx = effects_of(cfg, mod)
        if dis is not None:
            disabled = list(dis)
        elif "DisableRandomPerHand" in fx and controllers:
            drawn = hand_disable_candidates([{"instanceId": x["instanceId"], "alive": True} for x in controllers], [], True, pick)
            disabled = drawn["handDisabledIds"]
        else:
            require(pick is None, f"{case_id}: pick= only for a per-hand disable with cards")
            disabled = []
        rolls, chances, auto_cap = stage_budgets(cfg, controllers, bind, mod, set(disabled), set(disabled) if dis is not None else set(), debug)
        if hc is not None and hc != auto_cap:
            mismatches.append(f"{case_id} {desc}: hand-computed capacity before items {hc}, reference gives {auto_cap}")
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
        case = {"id": case_id, "description": desc, "source": "new", "tags": tags, "handChecked": bool(pins or plan or hc is not None)}
        if pins or plan or hc is not None:
            case["handChecks"] = {"expected": pins, "afterScorePlan": plan or {}, "capacityBeforeItems": hc}
        case.update({"input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
        return case

    fac = lambda emitter, ability, num, den: {"emitterId": emitter, "abilityId": ability, "numerator": str(num), "denominator": str(den)}  # noqa: E731
    gc = lambda owner, ability, delta, halve=False: {"ownerInstanceId": owner, "abilityId": ability, "delta": delta, "reset": False, "halve": halve}  # noqa: E731
    T, F = True, False

    # ---- §2.1 / §2.3 scatter: the 14th hand; its term is the scatter row at its level when scatter is the primary hand ----
    scatter_scores = [17, 51, 85, 119, 153, 187, 221, 255, 289, 323, 357, 391, 425]  # 17 x (1 + 2 x level)
    for lv_, want in enumerate(scatter_scores):
        add(f"散点 {lv_} 级：五颗各不相同、最长连续 3（1-3），牌型倍率 = 1 + 2×{lv_}：17×{1 + 2 * lv_}={want}", SCAT,
            lv={"scatter": lv_} if lv_ else None, s=str(want),
            chk={"primaryHandId": "scatter", "scatterMult100": 100 + 200 * lv_, "totalHandMult100": 100 + 200 * lv_, "chosenGroupId": ""},
            tag=f"散点:{lv_}级")
    add("散点不是主牌型时散点项为 0：一对、散点 5 级：17×2.5=42.5", PAIR, lv={"scatter": 5}, s="42",
        chk={"scatterMult100": 0, "totalHandMult100": 250, "primaryHandId": "pair"}, tag="散点:非主牌型")
    add("散点带颜色：只交一颗蓝 6，散点 1 级 ×3 + 全蓝 ×1 = ×4：6×4=24", "6b", lv={"scatter": 1}, s="24",
        chk={"scatterMult100": 300, "colorHandMult100": 100, "totalHandMult100": 400}, tag="散点:带颜色")
    add("打回原形：散点 7 级按 0 级：17×1=17", SCAT, lv={"scatter": 7}, mod="B28", s="17",
        chk={"scatterMult100": 100}, tag=("减益:ZeroLevels", "散点:打回原形"))
    add("削级 3：散点 5 级读 2 级 ×5：17×5=85", SCAT, lv={"scatter": 5}, mod="B24", s="85",
        chk={"scatterMult100": 500}, tag=("减益:LevelsDown", "散点:削级"))
    add("半吊子：散点 2 级 ×5 → ×2.5：17×2.5=42.5", SCAT, lv={"scatter": 2}, mod="B19", s="42",
        chk={"handMultBeforeModifier100": 500, "totalHandMult100": 250}, tag=("减益:HandHalf", "散点:半吊子"))
    add("§2.4 牌型提升升级散点：上一手散点、本手散点 3 级（×7）：17×7=119，计划把散点升 1 级", SCAT, "C43", lv={"scatter": 3}, ordinal=1,
        prev="scatter", s="119", plan={"upgradeHandId": "scatter", "upgradeRequested": 1, "upgradeApplied": 1},
        chk={"triggeredSourceIds": ["ctl_01"]}, tag=("§2.4C43散点", "C43:scatter"))
    add("§2.4 牌型提升 散点已 12 级：请求 1 级、实际 0 级：17×25=425", SCAT, "C43", lv={"scatter": 12}, ordinal=1, prev="scatter", s="425",
        plan={"upgradeHandId": "scatter", "upgradeRequested": 1, "upgradeApplied": 0}, tag="§2.4C43散点满级")
    add("§2.4 百变模仿复制牌型提升：散点 3 级请求 2 级、实际 2 级：119", SCAT, "C41 C43", lv={"scatter": 3}, ordinal=1, prev="scatter", s="119",
        plan={"upgradeHandId": "scatter", "upgradeRequested": 2, "upgradeApplied": 2}, tag="§2.4C43散点模仿")
    add("牌型提升 上一手一对、本手散点：不触发：17×1=17", SCAT, "C43", ordinal=1, prev="pair", s="17",
        plan={"upgradeHandId": "", "upgradeRequested": 0}, chk={"triggeredSourceIds": []}, tag="§2.4C43散点不同")
    add("O-02 不重样 不管散点：本关已打过散点、本手又是散点 2 级 ×5：17×5=85", SCAT, lv={"scatter": 2}, mod="B21", ordinal=1, prev="scatter",
        used=["scatter"], s="85", chk={"totalHandMult100": 500}, tag="散点:不重样")

    # ---- §2.1 / §2.2 colours in H: all blue +1 (+1 a level), all red +1.5 (+1.5 a level); no colour entry in A ----
    add("全蓝 0 级进牌型倍率：一对 ×2.5 + 全蓝 ×1 = ×3.5：11×3.5=38.5", THREE, s="38",
        chk={"colorHandMult100": 100, "colorId": "all_blue", "colorAdd100": 0, "additiveTotal100": 0, "additiveEntries": [],
             "totalHandMult100": 350}, tag="颜色:全蓝H")
    add("全蓝 3 级 ×4：×2.5 + ×4 = ×6.5：11×6.5=71.5", THREE, clv={"all_blue": 3}, s="71", chk={"colorHandMult100": 400}, tag="颜色:全蓝等级")
    add("全红 0 级：4、4、1 全红，一对 ×2.5 + 全红 ×1.5 = ×4，红组 2 颗 ×1：9×4=36", "4r 4r 1r", s="36",
        chk={"colorHandMult100": 150, "colorId": "all_red", "redCount": 2, "redMult100": 100}, tag="颜色:全红H")
    add("全红 2 级 ×4.5：×2.5 + ×4.5 = ×7：9×7=63", "4r 4r 1r", clv={"all_red": 2}, s="63", chk={"colorHandMult100": 450}, tag="颜色:全红等级")
    add("褪红：全红的颜色项为 0：9×2.5=22.5", "4r 4r 1r", clv={"all_red": 2}, mod="B22", s="22",
        chk={"colorHandMult100": 0, "colorId": "all_red", "totalHandMult100": 250}, tag=("颜色:褪红取消", "减益:NoRed"))
    add("褪红不管全蓝：11×3.5=38.5", THREE, mod="B22", s="38", chk={"colorHandMult100": 100}, tag="颜色:褪红不管蓝")
    add("色盲：全蓝的颜色项为 0：11×2.5=27.5", THREE, clv={"all_blue": 2}, mod="B36", s="27",
        chk={"colorHandMult100": 0, "totalHandMult100": 250}, tag=("颜色:色盲取消蓝", "减益:NoBlue"))
    add("色盲：全红的颜色项也为 0：9×2.5=22.5", "4r 4r 1r", mod="B36", s="22", chk={"colorHandMult100": 0}, tag="颜色:色盲取消红")
    add("红色浪潮：一对的五颗全算红，全红 ×1.5：17×4=68", PAIR, wave=True, s="68",
        chk={"colorId": "all_red", "colorHandMult100": 150, "redCount": 2, "redMult100": 100}, tag="颜色:红色浪潮")
    add("蓝色浪潮：一对的五颗全算蓝，全蓝 ×1：17×3.5=59.5", PAIR, bwave=True, s="59", chk={"colorId": "all_blue", "colorHandMult100": 100},
        tag="颜色:蓝色浪潮")
    add("半吊子：一对 + 全蓝 ×3.5 整体减半为 ×1.75：11×1.75=19.25", THREE, mod="B19", s="19",
        chk={"handMultBeforeModifier100": 350, "totalHandMult100": 175}, tag="减益:HandHalf")
    add("削级 3：全蓝 5 级读 2 级 ×3：×2.5 + ×3 = ×5.5：11×5.5=60.5", THREE, clv={"all_blue": 5}, mod="B24", s="60",
        chk={"colorHandMult100": 300}, tag=("减益:LevelsDown", "颜色:削级"))
    add("打回原形：全蓝 3 级读 0 级：11×3.5=38.5", THREE, clv={"all_blue": 3}, mod="B28", s="38", chk={"colorHandMult100": 100},
        tag=("减益:ZeroLevels", "颜色:打回原形"))

    # ---- §4.3 C18 红蓝相当: equal red and blue counts (each >= 1); H gets both colour terms once, colorId stays empty ----
    add("R-10 红蓝相当：红 4、蓝 2 各一颗，散点 ×1 + 全红 ×1.5 + 全蓝 ×1 = ×3.5，加成 +5：6×3.5×6=126", "4r 2b", "C18", s="126",
        chk={"colorHandMult100": 250, "colorId": "", "additiveTotal100": 500, "totalHandMult100": 350},
        plan={"growthChanges": [gc("ctl_01", "C18", 50)]}, tag=("颜色:C18两项", "R-10", "C18:hit", "成长计划:C组"))
    add("红蓝相当 颜色有等级：全红 1 级 ×3、全蓝 2 级 ×3：×1 + ×6 = ×7：6×7×6=252", "4r 2b", "C18", clv={"all_red": 1, "all_blue": 2}, s="252",
        chk={"colorHandMult100": 600}, tag="颜色:C18等级")
    add("红蓝相当 褪红：只剩全蓝 ×1：×2：6×2×6=72", "4r 2b", "C18", mod="B22", s="72", chk={"colorHandMult100": 100},
        tag=("颜色:C18褪红", "减益:NoRed"))
    add("红蓝相当 色盲：两项都为 0：×1：6×1×6=36", "4r 2b", "C18", mod="B36", s="36", chk={"colorHandMult100": 0}, tag=("颜色:C18色盲", "减益:NoBlue"))
    add("两张红蓝相当：颜色项只算一次（×2.5），加成两份 +10：6×3.5×11=231", "4r 2b", "C18 C18", s="231",
        chk={"colorHandMult100": 250, "additiveTotal100": 1000}, plan={"growthChanges": [gc("ctl_01", "C18", 50), gc("ctl_02", "C18", 50)]},
        tag="颜色:C18只算一次")
    add("红蓝相当 红 1 蓝 2：不触发，散点 ×1：9×1=9", "4r 2b 3b", "C18", s="9", chk={"triggeredSourceIds": [], "colorHandMult100": 0},
        tag=("C18:miss", "R-10"))
    add("红蓝相当 红 2 蓝 2（4、1 红，2、3 蓝）：触发，最长连续 4 仍是散点：10×3.5×6=210", "4r 1r 2b 3b", "C18", s="210",
        chk={"colorHandMult100": 250, "primaryHandId": "scatter", "straightRunLength": 4}, tag="C18:edge")
    add("红蓝相当 已成长 +1（两次）：加成按成长前的 +6：6×3.5×7=147，之后再 +0.5", "4r 2b", "C18:g=100", s="147",
        chk={"additiveTotal100": 600}, plan={"growthChanges": [gc("ctl_01", "C18", 50)]}, tag="成长:用成长前的值")
    add("百变模仿复制红蓝相当：两份 +5、颜色项一次；只有真实卡成长：231", "4r 2b", "C41 C18", s="231",
        plan={"growthChanges": [gc("ctl_02", "C18", 50)]}, tag=("C18:mimic", "成长计划:模仿不成长"))

    # ---- §3.1 simple straights: Lreq = max(2, 5 - k); straight iff L >= Lreq; the straight row is always x10 ----
    run_scores = {0: {2: 11, 3: 12, 4: 16, 5: 150, 6: 210}, 1: {2: 11, 3: 12, 4: 160, 5: 150, 6: 210},
                  2: {2: 11, 3: 120, 4: 160, 5: 150, 6: 210}, 3: {2: 110, 3: 120, 4: 160, 5: 150, 6: 210}}
    run_sums = {2: 11, 3: 12, 4: 16, 5: 15, 6: 21}
    for k, row in run_scores.items():
        for length, want in row.items():
            need_ = max(2, 5 - k)
            hit_ = length >= need_
            card_text = " ".join(["C29"] * k)
            extra = []
            if k == 1 and length == 4: extra = ["C29:hit"]
            if k == 1 and length == 3: extra = ["C29:miss"]
            add(f"简单顺子 {k} 张、最长连续 {length}：所需 {need_}，{'成顺子 ×10' if hit_ else '不成顺子，散点 ×1'}：{run_sums[length]}×{10 if hit_ else 1}={want}",
                RUN[length], card_text, cap=6 if length == 6 else None, s=str(want),
                chk={"straightRunLength": length, "straightRequiredLength": need_, "primaryHandId": "straight" if hit_ else "scatter",
                     "triggeredSourceIds": [f"ctl_{i + 1:02d}" for i in range(k)] if hit_ else []},
                tag=[f"简单顺子:k={k},L={length}"] + extra)
    add("R-01 百变模仿复制简单顺子算一个来源：k=2 所需 3，1-2-3 成顺子：12×10=120", RUN[3], "C41 C29", s="120",
        chk={"straightRequiredLength": 3, "primaryHandId": "straight"}, tag=("简单顺子:模仿", "R-01", "C29:mimic"))
    add("R-01 所需长度最少 2：四张简单顺子 5−4=1 取 2，2-3 成顺子：11×10=110", RUN[2], "C29 C29 C29 C29", s="110",
        chk={"straightRequiredLength": 2, "primaryHandId": "straight"}, tag=("R-01", "C29:edge"))
    add("R-01 封印的骰子计入长度：出头鸟封住 5，1-5 仍是顺子：(1+2+3+4+0)×10=100", RUN[5], mod="B05", s="100",
        chk={"sealedDice": [F, F, F, F, T], "straightRunLength": 5, "primaryHandId": "straight"}, tag=("R-01", "减益:封印"))
    add("R-01 一处判断：简单顺子 1 张、1-4 四连，顺水推舟 +20、一条龙 ×2 再计 1-4、步步高升 ×1.5、牌型提升都按有顺子："
        "(2+4+6+8+6)×(10+20)×3=2340，计划升顺子 1 级、顺水推舟 +1.5", RUN[4], "C29 C83 C142 C159 C43", ordinal=1, prev="straight", s="2340",
        chk={"pipRetriggers": [1, 1, 1, 1, 0], "handMultAdd100": 2000, "totalHandMult100": 3000,
             "multiplierFactors": [fac("ctl_03", "C142", 2, 1), fac("ctl_04", "C159", 3, 2)]},
        plan={"upgradeHandId": "straight", "upgradeApplied": 1, "growthChanges": [gc("ctl_02", "C83", 150)]}, tag=("R-01", "C43:straight"))
    add("R-01 不重样 用同一判断：简单顺子 1 张、1-4 四连是顺子，本关打过顺子：×1：16×1=16", RUN[4], "C29", mod="B21", ordinal=1, prev="straight",
        s="16", chk={"primaryHandId": "straight", "totalHandMult100": 100}, tag=("R-01", "减益:NoRepeatHand"))

    # ---- §5 C159 步步高升: x(1.5 + 2 x (L - Lreq)) per triggering source ----
    add("§5 例 没有简单顺子、5 连 ×1.5：15×10×1.5=225", STR, "C159", s="225",
        chk={"multiplierFactors": [fac("ctl_01", "C159", 3, 2)], "straightRunLength": 5, "straightRequiredLength": 5},
        tag=("§5例:无简单顺子5连", "C159:hit", "C159:edge"))
    add("§5 例 没有简单顺子、6 连 ×3.5：21×10×3.5=735", STR6, "C159", cap=6, s="735", chk={"multiplierFactors": [fac("ctl_01", "C159", 7, 2)]},
        tag="§5例:无简单顺子6连")
    add("§5 例 一张简单顺子、4 连 ×1.5：16×10×1.5=240", RUN[4], "C29 C159", s="240", chk={"multiplierFactors": [fac("ctl_02", "C159", 3, 2)]},
        tag="§5例:一张4连")
    add("§5 例 一张简单顺子、5 连 ×3.5：15×10×3.5=525", STR, "C29 C159", s="525", chk={"multiplierFactors": [fac("ctl_02", "C159", 7, 2)]},
        tag="§5例:一张5连")
    add("§5 例 一张简单顺子、6 连 ×5.5：21×10×5.5=1155", STR6, "C29 C159", cap=6, s="1155",
        chk={"multiplierFactors": [fac("ctl_02", "C159", 11, 2)]}, tag="§5例:一张6连")
    add("方案 §4.5 例 两张简单顺子、3 连 ×1.5：12×10×1.5=180", RUN[3], "C29 C29 C159", s="180",
        chk={"multiplierFactors": [fac("ctl_03", "C159", 3, 2)]}, tag="§5例:两张3连")
    add("方案 §4.5 例 两张简单顺子、6 连 ×7.5：21×10×7.5=1575", STR6, "C29 C29 C159", cap=6, s="1575",
        chk={"multiplierFactors": [fac("ctl_03", "C159", 15, 2)]}, tag="§5例:两张6连")
    add("步步高升 没有顺子：不触发：17×2.5=42.5", PAIR, "C159", s="42", chk={"triggeredSourceIds": [], "multiplierFactors": []}, tag="C159:miss")
    add("R-02 顺子旁带对子也算：2-3-4-5 四连（一张简单顺子）带一对 5：(×2.5 + ×10)×1.5：19×12.5×1.5=356.25", "2b 3b 4r 5b 5b", "C29 C159",
        s="356", chk={"primaryHandId": "straight", "totalHandMult100": 1250, "multiplierFactors": [fac("ctl_02", "C159", 3, 2)]}, tag="R-02")
    add("R-02 每个来源一个因子：百变模仿复制步步高升，两份 ×1.5：15×10×2.25=337.5", STR, "C41 C159", s="337",
        chk={"multiplierFactors": [fac("ctl_01", "C159", 3, 2), fac("ctl_02", "C159", 3, 2)]}, tag=("R-02", "C159:mimic"))
    add("调试 同名两张步步高升（唯一卡只在调试局重复）：两份 ×1.5：337.5", STR, "C159 C159", debug=True, s="337", tag="C159:stack")
    add("缴械抽中步步高升：顺子 ×10，稳稳乘数 +2：15×10×3=450", STR, "C159 C46", mod="B25", pick=0, s="450", chk={"multiplierFactors": []},
        tag="C159:disabled")
    add("凡人 步步高升 6 连 ×3.5 → ×2.25：21×10×2.25=472.5", STR6, "C159", cap=6, mod="B29", s="472",
        chk={"multiplierFactors": [fac("ctl_01", "C159", 9, 4)]}, tag=("减益:MultiplierHalf", "C159:mortal"))
    add("步步高升配一条龙：五颗各再计 1 次，×2 与 ×1.5：30×10×3=900", STR, "C142 C159", s="900",
        chk={"pipRetriggers": [1, 1, 1, 1, 1], "multiplierFactors": [fac("ctl_01", "C142", 2, 1), fac("ctl_02", "C159", 3, 2)]},
        tag="步步高升:一条龙")
    add("步步高升配回旋镖：一马当先让 1 再计 2 次，n=2，×1.12^2：17×10×1.5×1.2544=319.87", STR, "C64 C158 C159", s="319",
        chk={"pipSum": "17", "multiplierFactors": [fac("ctl_02", "C158", 784, 625), fac("ctl_03", "C159", 3, 2)]}, tag="步步高升:回旋镖")
    add("步步高升、一条龙、回旋镖：五次再计 n=5：30×10×2×1.5×1.12^5=1586.1", STR, "C142 C158 C159", s="1586",
        chk={"multiplierFactors": [fac("ctl_01", "C142", 2, 1), fac("ctl_02", "C158", 17210368, 9765625), fac("ctl_03", "C159", 3, 2)]},
        tag="步步高升:一条龙回旋镖")

    # ---- §4.4 C147 观众席: +1.2 per pool die, the first die retriggers min(3, pool) per source (R-05) ----
    add("观众席 留池 0 颗：不触发：6、1 散点 7×1=7", "6b 1r", "C147", s="7", chk={"triggeredSourceIds": [], "pipRetriggers": [0, 0]},
        tag=("观众席:留池0", "C147:miss"))
    add("观众席 留池 2 颗：首颗 6 再计 2 次，加成 +2.4：(18+1)×1×3.4=64.6", "6b 1r", "C147", p="2b 5b", s="64",
        chk={"pipRetriggers": [2, 0], "additiveTotal100": 240, "retriggerEvents": 2}, tag=("观众席:留池2", "C147:hit"))
    add("观众席 留池 3 颗：再计 3 次（上限），加成 +3.6：(24+1)×4.6=115", "6b 1r", "C147", p="2b 5b 3b", s="115",
        chk={"pipRetriggers": [3, 0], "additiveTotal100": 360}, tag=("观众席:留池3", "C147:edge"))
    add("R-05 观众席 留池 7 颗：再计仍 3 次，加成按全部 7 颗 +8.4：(24+1)×9.4=235", "6b 1r", "C147", p="2b 5b 3b 4b 2b 5b 3b", s="235",
        chk={"pipRetriggers": [3, 0], "additiveTotal100": 840}, tag=("观众席:留池7", "R-05"))
    add("R-05 百变模仿复制观众席、留池 3 颗：两份各再计 3 次共 6 次，两份 +3.6：(42+1)×8.2=352.6", "6b 1r", "C41 C147", p="2b 5b 3b", s="352",
        chk={"pipRetriggers": [6, 0], "additiveTotal100": 720}, tag=("观众席:模仿", "C147:mimic", "R-05"))
    add("R-05 百变模仿复制观众席、留池 7 颗：每份 3 次共 6 次，两份 +8.4：(42+1)×17.8=765.4", "6b 1r", "C41 C147", p="2b 5b 3b 4b 2b 5b 3b",
        s="765", chk={"pipRetriggers": [6, 0], "additiveTotal100": 1680}, tag="观众席:模仿上限")
    add("观众席 首颗被出头鸟封印：再计照记 3 次、贡献 0，不算再计事件：1×4.6=4.6", "6b 1r", "C147", p="2b 5b 3b", mod="B05", s="4",
        chk={"sealedDice": [T, F], "pipRetriggers": [3, 0], "retriggerEvents": 0}, tag=("观众席:首颗被封", "减益:封印"))

    # ---- §5 C160 回音壁: E = retriggers of unsealed submitted dice; base + E x 25 x sources, one entry, halved once (R-04) ----
    add("回音壁 没有再计 E=0：基础分不加：17×2.5=42.5", PAIR, "C160", s="42",
        chk={"retriggerEvents": 0, "retriggerBaseAdd": 0, "triggeredSourceIds": ["ctl_01"]}, tag=("回音壁:E=0", "C160:edge"))
    add("回音壁 一马当先让首颗再计 2 次：E=2，基础分 +50：(17+6+50)×2.5=182.5", PAIR, "C64 C160", s="182",
        chk={"retriggerEvents": 2, "retriggerBaseAdd": 50, "baseTotal": "73", "controllerBaseAdds": []}, tag="C160:hit")
    add("R-04 回音壁与封印：出头鸟封住首颗 6，一马当先的 2 次不算，压轴好戏给末颗 3 次：E=3，+75：(0+3+12+75)×3.5=315", "6b 3b 3b",
        "C64 C65 C160", mod="B05", s="315",
        chk={"sealedDice": [T, F, F], "pipRetriggers": [2, 0, 3], "retriggerEvents": 3, "retriggerBaseAdd": 75, "baseTotal": "90"},
        tag=("回音壁:封印", "R-04", "减益:封印"))
    add("R-04 回音壁 釜底抽薪：三张回音壁 E=3：3×25×3=225 合计减半一次 112（逐张减半是 111）：(32+112)×3.5=504", "6b 6b 5b",
        "C65 C160 C160 C160", mod="B39", s="504", chk={"retriggerEvents": 3, "retriggerBaseAdd": 112, "baseTotal": "144"},
        tag=("回音壁:釜底抽薪", "R-04", "减益:BaseAddHalf"))
    add("回音壁 两张：E=3，+150：(32+150)×3.5=637", "6b 6b 5b", "C65 C160 C160", s="637", chk={"retriggerBaseAdd": 150},
        tag="回音壁:多来源")
    add("百变模仿复制回音壁：两个来源 +150：637", "6b 6b 5b", "C65 C41 C160", s="637", chk={"retriggerBaseAdd": 150}, tag="C160:mimic")
    add("R-04 回音壁不乘骰子倍率：玻璃 6 ×3 再计 2 次 =54，E=2 仍 +50：(54+2+5+50)×(1+1)=222", "6b:glass 2b 5b", "C64 C160", s="222",
        chk={"pipContributions": [18, 2, 5], "retriggerBaseAdd": 50, "baseTotal": "111"}, tag="R-04")
    add("回音壁 表里如一加对面点数不是再计：4+3、2+5，E=0：14×2=28", "4b 2b", "C94 C160", s="28",
        chk={"pipContributions": [7, 7], "retriggerEvents": 0, "retriggerBaseAdd": 0}, tag="回音壁:表里如一不算")
    add("缴械抽中回音壁：一马当先照常：(17+6)×2.5=57.5", PAIR, "C64 C160", mod="B25", pick=1, s="57",
        chk={"retriggerBaseAdd": 0, "triggeredSourceIds": ["ctl_01"]}, tag="C160:miss")

    # ---- §4.1 "exactly N" (R-07): full house triggers C84 and C85; quads neither ----
    add("R-07 葫芦（5×3、2×2）：成双成对 +3、三足鼎立 +4 都触发：×(6+3+4)：19×13=247", FH, "C84 C85", s="247",
        chk={"handMultAdd100": 700, "totalHandMult100": 1300},
        plan={"growthChanges": [gc("ctl_01", "C84", 50), gc("ctl_02", "C85", 50)]},
        tag=("恰好:葫芦", "R-07", "C84:hit", "C85:hit", "成长计划:A组"))
    add("R-07 四条：两张都不触发：22×8=176", QUADS, "C84 C85", s="176", chk={"handMultAdd100": 0, "triggeredSourceIds": []},
        tag=("恰好:四条", "R-07", "C84:miss", "C85:miss", "C85:edge"))
    add("R-07 四条带一对（5×4、2×2）：只有成双成对：×(8+3)：24×11=264", "5b 5b 5b 5b 2r 2b", "C84 C85", cap=6, s="264",
        chk={"handMultAdd100": 300, "triggeredSourceIds": ["ctl_01"]}, tag=("恰好:四条带对", "C84:edge"))
    add("三条：三足鼎立 +4：15×(5+4)=135", TRIPS, "C85", s="135", chk={"handMultAdd100": 400}, tag="C85:三条")
    add("三条：成双成对不触发（恰好 2 颗才算）：15×5=75", TRIPS, "C84", s="75", chk={"triggeredSourceIds": []}, tag="C84:三条")
    add("一对：成双成对 +3：17×5.5=93.5", PAIR, "C84", s="93", chk={"handMultAdd100": 300}, tag="C84:一对")
    add("一对：三足鼎立不触发：17×2.5=42.5", PAIR, "C85", s="42", chk={"triggeredSourceIds": []}, tag="C85:miss")
    add("成双成对 已成长 +1.5（三次）：按成长前 +4.5：17×(2.5+4.5)=119，之后再 +0.5", PAIR, "C84:g=150", s="119",
        chk={"handMultAdd100": 450}, plan={"growthChanges": [gc("ctl_01", "C84", 50)]}, tag="成长:用成长前的值")
    add("两对：成双成对 +3：18×7=126", TWO, "C84", s="126", chk={"handMultAdd100": 300}, tag="C84:两对")
    add("双三条（5×3、2×3）：三足鼎立 +4：21×14=294", "5b 5b 5b 2r 2b 2b", "C85", cap=6, s="294",
        chk={"chosenGroupId": "two_trips", "handMultAdd100": 400}, tag="C85:双三条")

    # ---- §4.1 A group: C11 (pairKinds >= 2), C83 (straight), C81 (distinct pips) ----
    add("2233 已成长 +3：两对 pairKinds 2，按成长前 +7：18×(4+7)=198，之后 +1", TWO, "C11:g=300", s="198",
        chk={"handMultAdd100": 700}, plan={"growthChanges": [gc("ctl_01", "C11", 100)]},
        tag=("成长:用成长前的值", "成长计划:A组", "C11:hit", "C11:edge"))
    add("返璞归真 2233 已成长 +3 按一半 +1.5：18×(4+5.5)=171，计划仍 +1", TWO, "C11:g=300", mod="B35", s="171",
        chk={"handMultAdd100": 550}, plan={"growthChanges": [gc("ctl_01", "C11", 100)]}, tag=("减益:GrowthHalf", "C11:返璞归真"))
    add("百变模仿复制 2233（已成长 +2）：两份 +6；只有真实卡成长：18×16=288", TWO, "C41 C11:g=200", s="288",
        chk={"handMultAdd100": 1200}, plan={"growthChanges": [gc("ctl_02", "C11", 100)]}, tag=("成长计划:模仿不成长", "C11:mimic"))
    add("2233 一对：不触发：42.5", PAIR, "C11", s="42", chk={"triggeredSourceIds": []}, plan={"growthChanges": []}, tag="C11:miss")
    add("2233 四条只算一种成对点数：不触发：176", QUADS, "C11", s="176", chk={"triggeredSourceIds": []}, tag="C11:edge")
    add("小打小闹 2233 按 pairKinds，不受同点过滤：葫芦读三条 ×5 + 4：19×9=171", FH, "C11", mod="B20", s="171",
        chk={"chosenGroupId": "trips", "handMultAdd100": 400}, tag=("减益:SmallHandsOnly", "C11:小打小闹"))
    add("顺水推舟 有顺子 +20：15×(10+20)=450，之后 +1.5", STR, "C83", s="450", chk={"handMultAdd100": 2000},
        plan={"growthChanges": [gc("ctl_01", "C83", 150)]}, tag="C83:hit")
    add("顺水推舟 没有顺子：42.5", PAIR, "C83", s="42", chk={"triggeredSourceIds": []}, tag="C83:miss")
    add("散兵游勇 五颗各不相同（散点）+5：17×6=102", SCAT, "C81", s="102", chk={"handMultAdd100": 500},
        plan={"growthChanges": [gc("ctl_01", "C81", 100)]}, tag="C81:hit")
    add("散兵游勇 只交一颗也算：6×(1+1+5)=42", "6b", "C81", s="42", chk={"handMultAdd100": 500}, tag="C81:edge")
    add("散兵游勇 不带对子的顺子也算：15×(10+5)=225", STR, "C81", s="225", chk={"handMultAdd100": 500}, tag="C81:顺子")
    add("散兵游勇 有一对：不触发：42.5", PAIR, "C81", s="42", chk={"triggeredSourceIds": []}, tag="C81:miss")

    # ---- §4.2 B group ----
    add("满堂彩 葫芦 ×4：19×6×4=456", FH, "C82", s="456", chk={"multiplierFactors": [fac("ctl_01", "C82", 4, 1)]}, tag="C82:hit")
    add("满堂彩 双三条也含葫芦候选：21×10×4=840", "5b 5b 5b 2r 2b 2b", "C82", cap=6, s="840", chk={"chosenGroupId": "two_trips"},
        tag="C82:双三条")
    add("满堂彩 一对：不触发：42.5", PAIR, "C82", s="42", chk={"multiplierFactors": []}, tag="C82:miss")
    add("小打小闹 满堂彩按同点候选：葫芦被滤掉，读三条 ×5，不触发：19×5=95", FH, "C82", mod="B20", s="95",
        chk={"chosenGroupId": "trips", "primaryHandId": "trips", "triggeredSourceIds": []}, tag=("减益:SmallHandsOnly", "C82:小打小闹"))
    add("凡人 满堂彩 ×4 → ×2.5：114×2.5=285", FH, "C82", mod="B29", s="285", chk={"multiplierFactors": [fac("ctl_01", "C82", 5, 2)]},
        tag=("减益:MultiplierHalf", "C82:mortal"))
    add("三三得九 两对 pairKinds 2：×2：18×4×2=144", TWO, "C86", s="144", chk={"multiplierFactors": [fac("ctl_01", "C86", 2, 1)]},
        tag=("C86:hit", "C86:edge"))
    add("三三得九 三对子 pairKinds 3：×4：20×7×4=560", "3b 3b 5b 5b 2r 2b", "C86", cap=6, s="560",
        chk={"chosenGroupId": "three_pair", "multiplierFactors": [fac("ctl_01", "C86", 4, 1)]}, tag="C86:三种")
    add("三三得九 四对子 pairKinds 4：×8：32×14×8=3584", "3b 3b 5b 5b 2r 2b 6b 6b", "C86", cap=8, s="3584",
        chk={"chosenGroupId": "four_pair", "multiplierFactors": [fac("ctl_01", "C86", 8, 1)]}, tag="C86:四种")
    add("三三得九 一对：不触发：42.5", PAIR, "C86", s="42", chk={"multiplierFactors": []}, tag="C86:miss")
    add("O-03 小打小闹 三三得九按 pairKinds 照样触发：葫芦读三条 ×5，×2：19×5×2=190", FH, "C86", mod="B20", s="190",
        chk={"chosenGroupId": "trips", "multiplierFactors": [fac("ctl_01", "C86", 2, 1)]}, tag=("减益:SmallHandsOnly", "C86:小打小闹"))
    add("凡人 三三得九 ×2 → ×1.5：18×4×1.5=108", TWO, "C86", mod="B29", s="108", chk={"multiplierFactors": [fac("ctl_01", "C86", 3, 2)]},
        tag=("减益:MultiplierHalf", "C86:mortal"))
    add("单刀赴会 只交一颗 ×3：6×2×3=36", "6b", "C149", s="36", chk={"multiplierFactors": [fac("ctl_01", "C149", 3, 1)]},
        tag=("C149:hit", "C149:edge"))
    add("单刀赴会 交两颗：不触发：7×1=7", "6b 1r", "C149", s="7", chk={"multiplierFactors": []}, tag="C149:miss")
    add("凡人 单刀赴会 ×3 → ×2：6×2×2=24", "6b", "C149", mod="B29", s="24", chk={"multiplierFactors": [fac("ctl_01", "C149", 2, 1)]},
        tag=("减益:MultiplierHalf", "C149:mortal"))
    add("精兵简政 5 颗永久骰 ×1.5（新档）：42.5×1.5=63.75", PAIR, "C103", s="63", chk={"multiplierFactors": [fac("ctl_01", "C103", 3, 2)]},
        tag=("C103:hit", "C103:edge"))
    add("精兵简政 4 颗 ×3：37.5×3=112.5", FOUR, "C103", s="112", chk={"multiplierFactors": [fac("ctl_01", "C103", 3, 1)]}, tag="C103:4颗")
    add("精兵简政 3 颗 ×5：38.5×5=192.5", THREE, "C103", s="192", chk={"multiplierFactors": [fac("ctl_01", "C103", 5, 1)]}, tag="C103:3颗")
    add("精兵简政 6 颗永久骰（5 颗提交、1 颗留池）：不触发：42.5", PAIR, "C103", p="6b", s="42", chk={"triggeredSourceIds": []},
        tag=("C103:miss", "C103:none"))
    add("凡人 精兵简政 ×1.5 → ×1.25：42.5×1.25=53.125", PAIR, "C103", mod="B29", s="53", chk={"multiplierFactors": [fac("ctl_01", "C103", 5, 4)]},
        tag=("减益:MultiplierHalf", "C103:mortal"))
    add("回旋镖 ×1.12：一马当先 n=2：(17+6)×2.5×1.2544=72.1", PAIR, "C64 C158", s="72",
        chk={"multiplierFactors": [fac("ctl_02", "C158", 784, 625)]}, tag=("C158:hit", "C158:effect"))
    add("缴械抽中回旋镖：57.5", PAIR, "C64 C158", mod="B25", pick=1, s="57", chk={"multiplierFactors": []}, tag="C158:miss")
    add("凡人 回旋镖 ×1.2544 → ×1.1272：57.5×1.1272=64.8", PAIR, "C64 C158", mod="B29", s="64",
        chk={"multiplierFactors": [fac("ctl_02", "C158", 1409, 1250)]}, tag=("减益:MultiplierHalf", "C158:mortal"))
    add("一条龙 5 连 ×2，五颗各再计：30×10×2=600", STR, "C142", s="600",
        chk={"pipRetriggers": [1, 1, 1, 1, 1], "multiplierFactors": [fac("ctl_01", "C142", 2, 1)]}, tag=("C142:hit", "C142:effect"))
    add("一条龙 没有顺子：42.5", PAIR, "C142", s="42", chk={"triggeredSourceIds": []}, tag=("C142:miss", "C142:none"))
    add("凡人 一条龙 ×2 → ×1.5：30×10×1.5=450", STR, "C142", mod="B29", s="450", chk={"multiplierFactors": [fac("ctl_01", "C142", 3, 2)]},
        tag=("减益:MultiplierHalf", "C142:mortal"))
    add("R-03 一条龙再计实际连续段：2-3-4-5（简单顺子）带第二颗 5，只取最左：(4+6+8+10+5)×12.5×2=825", "2b 3b 4r 5b 5b", "C29 C142", s="825",
        chk={"pipRetriggers": [1, 1, 1, 1, 0], "multiplierFactors": [fac("ctl_02", "C142", 2, 1)]}, tag="R-03")
    add("R-03 三张简单顺子（所需 2）：1-2 与 4-5-6 两段，取最长的 4-5-6：(1+2+8+10+12)×10×2=660", "1r 2b 4b 5b 6b", "C29 C29 C29 C142", s="660",
        chk={"pipRetriggers": [0, 0, 1, 1, 1]}, tag="R-03")
    add("R-03 等长两段 1-2 与 4-5：取点数较高的 4-5：(1+2+8+10)×10×2=420", "1r 2b 4b 5b", "C29 C29 C29 C142", s="420",
        chk={"pipRetriggers": [0, 0, 1, 1]}, tag="R-03")
    add("R-11 空城计 留池 2 颗 = 提交 2 颗：加成 +4 并 ×1.5：7×5×1.5=52.5", "6b 1r", "C74", p="2b 5b", s="52",
        chk={"additiveTotal100": 400, "multiplierFactors": [fac("ctl_01", "C74", 3, 2)]}, tag=("R-11", "C74:hit", "C74:edge"))
    add("R-11 空城计 留池 1 颗 < 提交 2 颗：加成与乘法都没有：7", "6b 1r", "C74", p="2b", s="7",
        chk={"additiveTotal100": 0, "multiplierFactors": []}, tag=("R-11", "C74:miss"))
    add("凡人 空城计 ×1.5 → ×1.25，加成不变：7×5×1.25=43.75", "6b 1r", "C74", p="2b 5b", mod="B29", s="43",
        chk={"additiveTotal100": 400, "multiplierFactors": [fac("ctl_01", "C74", 5, 4)]}, tag=("减益:MultiplierHalf", "C74:mortal"))

    # ---- §4.3 C group (growth value before growth; growth planned) and R-12 ----
    add("少数派 没放满 +2（已成长 +0.6）：+2.6：15×2.5×3.6=135，之后 +0.3", FOUR, "C08:g=60", s="135", chk={"additiveTotal100": 260},
        plan={"growthChanges": [gc("ctl_01", "C08", 30)]}, tag=("C08:hit", "C08:edge", "成长计划:C组", "成长:用成长前的值"))
    add("少数派 放满：不触发：42.5", PAIR, "C08", s="42", plan={"growthChanges": []}, tag="C08:miss")
    add("只要奇数 1、3、5 +4：9×1×5=45", "1r 3b 5b", "C14", s="45", plan={"growthChanges": [gc("ctl_01", "C14", 20)]}, tag="C14:hit")
    add("只要奇数 有偶数：42.5", PAIR, "C14", s="42", tag="C14:miss")
    add("偶数为王 2、4、6 +4：12×5=60", "2b 4r 6b", "C144", s="60", plan={"growthChanges": [gc("ctl_01", "C144", 20)]}, tag="C144:hit")
    add("偶数为王 有奇数：42.5", PAIR, "C144", s="42", tag="C144:miss")
    add("不断增加 恰好三颗 1-3-5 +4.5：9×5.5=49.5", "1r 3b 5b", "C40", s="49", plan={"growthChanges": [gc("ctl_01", "C40", 30)]},
        tag=("C40:hit", "C40:edge"))
    add("不断增加 3-1-5 不递增：9", "3b 1r 5b", "C40", s="9", tag="C40:miss")
    add("对对穿肠 两对 +4：18×4×5=360", TWO, "C28", s="360", plan={"growthChanges": [gc("ctl_01", "C28", 30)]}, tag=("C28:hit", "C28:edge"))
    add("对对穿肠 一对：42.5", PAIR, "C28", s="42", tag="C28:miss")
    add("对对穿肠 四条只算一种：176", QUADS, "C28", s="176", chk={"triggeredSourceIds": []}, tag="C28:四条")
    add("开门红 本关第一次 +7：42.5×8=340", PAIR, "C153", s="340", plan={"growthChanges": [gc("ctl_01", "C153", 50)]}, tag="C153:hit")
    add("开门红 第二次：42.5", PAIR, "C153", ordinal=1, prev="pair", s="42", tag="C153:miss")
    add("背水一战 最后一次 +9：42.5×10=425", PAIR, "C102", ordinal=2, s="425", plan={"growthChanges": [gc("ctl_01", "C102", 50)]},
        tag=("C102:hit", "C102:edge"))
    add("背水一战 第一次：42.5", PAIR, "C102", s="42", tag="C102:miss")
    add("绝地反击 本关 0 分 < 160 的一半 +7：340", PAIR, "C156", s="340", plan={"growthChanges": [gc("ctl_01", "C156", 30)]}, tag="C156:hit")
    add("绝地反击 本关 79 分：79×2=158 < 160，触发：340", PAIR, "C156", ordinal=1, before="79", s="340", tag="C156:edge")
    add("绝地反击 本关 80 分：80×2=160 不小于 160：42.5", PAIR, "C156", ordinal=1, before="80", s="42", tag="C156:miss")
    add("一锤定音 只掷 1 次（剩 2 次）+7：(17+6)×2.5×8=460", PAIR, "C75", rr=2, s="460", plan={"growthChanges": [gc("ctl_01", "C75", 30)]},
        tag=("C75:hit", "C75:edge"))
    add("一锤定音 掷了 3 次：42.5", PAIR, "C75", s="42", tag="C75:miss")
    add("孤注一掷 投掷用完 +4：42.5×5=212.5", PAIR, "C77", s="212", plan={"growthChanges": [gc("ctl_01", "C77", 20)]}, tag=("C77:hit", "C77:edge"))
    add("孤注一掷 剩 1 次：(17+3)×2.5=50", PAIR, "C77", rr=1, s="50", tag="C77:miss")
    add("R-12 例 见好就收 第一次剩 2 次投掷：加成 +2，计划成长 +0.2：(17+6)×2.5×3=172.5", PAIR, "C148", rr=2, s="172",
        chk={"additiveTotal100": 200}, plan={"growthChanges": [gc("ctl_01", "C148", 20)]}, tag=("R-12", "§4.3C148例", "C148:hit"))
    add("R-12 例 续：第二次剩 1 次、已成长 0.2：加成 +1.2，计划成长 +0.1：(17+3)×2.5×2.2=110", PAIR, "C148:g=20", rr=1, ordinal=1, prev="pair",
        s="110", chk={"additiveTotal100": 120}, plan={"growthChanges": [gc("ctl_01", "C148", 10)]}, tag=("R-12", "§4.3C148例", "C148:edge"))
    add("见好就收 投掷用完：不触发，不成长：42.5", PAIR, "C148:g=20", s="42", chk={"additiveTotal100": 0}, plan={"growthChanges": []},
        tag="C148:miss")
    add("百变模仿复制见好就收（已成长 0.2、剩 1 次）：两份 +1.2，只有真实卡成长 +0.1：20×2.5×3.4=170", PAIR, "C41 C148:g=20", rr=1, s="170",
        chk={"additiveTotal100": 240}, plan={"growthChanges": [gc("ctl_02", "C148", 10)]}, tag="C148:mimic")
    add("返璞归真 见好就收 已成长 0.3 按 0.15、剩 1 次：+1.15：20×2.5×2.15=107.5", PAIR, "C148:g=30", rr=1, mod="B35", s="107",
        chk={"additiveTotal100": 115}, plan={"growthChanges": [gc("ctl_01", "C148", 10)]}, tag=("减益:GrowthHalf", "C148:返璞归真"))

    # ---- §6.5 C161 水涨船高 and the growth plan ----
    add("水涨船高 本次另有 2233、少数派成长（g=2）：加成 +1、+2，H 两对 ×4 + 全蓝 ×1 + 2233 ×4 = ×9：16×9×4=576，"
        "计划水涨船高 +0.5、2233 +1、少数派 +0.3", "3b 3b 5b 5b", "C161 C11 C08", s="576",
        chk={"totalHandMult100": 900, "additiveTotal100": 300},
        plan={"growthChanges": [gc("ctl_01", "C161", 50), gc("ctl_02", "C11", 100), gc("ctl_03", "C08", 30)]},
        tag=("成长计划:C161", "C161:hit", "成长计划:A组", "成长计划:C组"))
    add("水涨船高 本次没有别的卡成长 g=0：不成长：17×2.5×2=85", PAIR, "C161", s="85", plan={"growthChanges": []}, tag=("C161:edge",))
    add("缴械抽中水涨船高：稳稳乘数 +2：42.5×3=127.5", PAIR, "C161 C46", mod="B25", pick=0, s="127", plan={"growthChanges": []}, tag="C161:miss")
    add("水涨船高不数连庄的减半项与另一张水涨船高：上一手两对、本手一对，连庄 ×1.25 并减半成长：17×2.5×3×1.25=159.4", PAIR, "C161 C161 C54",
        ordinal=1, prev="two_pair", s="159", plan={"growthChanges": [gc("ctl_03", "C54", 0, True)]}, tag="成长计划:C161不数减半与同名")
    add("水涨船高数连庄的成长：上一手一对、本手一对，连庄 +0.1，g=1，两张各 +0.25：159", PAIR, "C161 C161 C54", ordinal=1, prev="pair", s="159",
        plan={"growthChanges": [gc("ctl_01", "C161", 25), gc("ctl_02", "C161", 25), gc("ctl_03", "C54", 10)]}, tag="成长计划:C161数C54")
    add("水涨船高不数百变模仿：模仿复制 2233 不成长，g=1：H ×4 + ×1 + ×4 + ×4 = ×13：16×13×2=416", "3b 3b 5b 5b", "C161 C41 C11", s="416",
        chk={"handMultAdd100": 800}, plan={"growthChanges": [gc("ctl_01", "C161", 25), gc("ctl_03", "C11", 100)]}, tag="成长计划:C161不数模仿")
    add("百变模仿复制水涨船高：两份 +1，只有真实卡成长：16×9×3=432", "3b 3b 5b 5b", "C41 C161 C11", s="432",
        chk={"additiveTotal100": 200}, plan={"growthChanges": [gc("ctl_02", "C161", 25), gc("ctl_03", "C11", 100)]}, tag="C161:mimic")
    add("水涨船高 已成长 +0.5：加成 +1.5：17×2.5×2.5=106.25", PAIR, "C161:g=50", s="106", chk={"additiveTotal100": 150}, tag="C161:读值")
    add("水涨船高数原有成长卡：积少成多 +3 基础分并成长：(17+12)×2.5×2=145，计划 +0.25、+3", PAIR, "C161 C55", s="145",
        plan={"growthChanges": [gc("ctl_01", "C161", 25), gc("ctl_02", "C55", 3)]}, tag="成长计划:C161数旧成长卡")
    add("缴械抽中 2233：它不触发也不成长，水涨船高 g=0：16×(4+1)×2=160", "3b 3b 5b 5b", "C161 C11", mod="B25", pick=1, s="160",
        plan={"growthChanges": []}, tag="成长计划:失效不成长")

    # ---- §4.4 D group ----
    add("渐入佳境 第二次 +3：42.5×4=170", PAIR, "C150", ordinal=1, prev="pair", s="170", tag=("C150:hit", "C150:edge"))
    add("渐入佳境 第三次 +6：42.5×7=297.5", PAIR, "C150", ordinal=2, prev="pair", s="297", tag="C150:第三次")
    add("渐入佳境 第一次：42.5", PAIR, "C150", s="42", tag="C150:miss")
    add("富甲一方 10 金 +1：42.5×2=85", PAIR, "C139", wallet=10, s="85", tag=("C139:hit", "C139:edge"))
    add("富甲一方 25 金 +2：42.5×3=127.5", PAIR, "C139", wallet=25, s="127", tag="C139:25金")
    add("富甲一方 9 金：42.5", PAIR, "C139", wallet=9, s="42", tag="C139:miss")
    add("草根逆袭 一张常见卡（少就是多，没有 1 点不触发也算）+1.2：42.5×2.2=93.5", PAIR, "C152 C10", s="93", chk={"additiveTotal100": 120},
        tag=("C152:hit", "C152:edge"))
    add("草根逆袭 没有常见卡：42.5", PAIR, "C152", s="42", tag="C152:miss")
    add("红蓝相间 红蓝红 +7：7×8=56", "1r 2b 4r", "C104", s="56", tag=("C104:hit", "C104:edge"))
    add("红蓝相间 红红蓝：7", "1r 4r 2b", "C104", s="7", tag="C104:miss")
    add("泾渭分明 红红蓝 +5：7×6=42", "1r 4r 2b", "C105", s="42", tag="C105:hit")
    add("泾渭分明 红蓝红：7", "1r 2b 4r", "C105", s="7", tag="C105:miss")
    add("数字多多 四种点数 基础分 +48：(17+48)×2.5=162.5", PAIR, "C06", s="162",
        chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C06", "amount": "48"}]}, tag="C06:hit")
    add("数字多多 一颗也触发 +12：(6+12)×2=36", "6b", "C06", s="36", tag="C06:一种")
    add("缴械抽中数字多多：42.5×3=127.5", PAIR, "C06 C46", mod="B25", pick=0, s="127", tag="C06:miss")
    add("釜底抽薪 数字多多 +48 按来源减半 +24：(17+24)×2.5=102.5", PAIR, "C06", mod="B39", s="102",
        chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C06", "amount": "24"}]}, tag=("减益:BaseAddHalf", "C06:釜底抽薪"))
    add("客串明星 明星点数 3：两颗 3 各 +2 并各再计 1 次：(6+6+5+4+2)×2.5×5=287.5", PAIR, "C137:s=3", s="287",
        chk={"pipRetriggers": [1, 1, 0, 0, 0], "additiveTotal100": 400}, tag="C137:hit")
    add("客串明星 明星点数 6：没有，不触发：42.5", PAIR, "C137:s=6", s="42", chk={"pipRetriggers": [0, 0, 0, 0, 0]}, tag="C137:miss")
    add("百变模仿复制客串明星（共用明星点数 3）：两颗 3 各再计 2 次，+8：(9+9+5+4+2)×2.5×9=652.5", PAIR, "C41 C137:s=3", s="652",
        chk={"pipRetriggers": [2, 2, 0, 0, 0], "additiveTotal100": 800}, tag="C137:mimic")
    add("对称美学 3-5-3 +4，首尾各再计 1 次：(6+5+6)×3.5×5=297.5", "3b 5b 3b", "C106", s="297",
        chk={"pipRetriggers": [1, 0, 1], "additiveTotal100": 400}, tag=("C106:hit", "C106:edge"))
    add("对称美学 3-3-5 不对称：38.5", THREE, "C106", s="38", chk={"pipRetriggers": [0, 0, 0]}, tag="C106:miss")
    add("R-13 囤积居奇 2 个道具、已成长 +10：2×(25+10)=70：(17+70)×2.5=217.5；用道具成长不在计分计划里", PAIR, "C135:g=10", inv=2, s="217",
        chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C135", "amount": "70"}]}, plan={"growthChanges": []},
        tag=("R-13", "C135:hit"))
    add("R-13 釜底抽薪 两张囤积居奇、1 个道具：按来源各 25 减半为 12，共 24（合计 50 减半一次会是 25）：(17+24)×2.5=102.5", PAIR, "C135 C135", inv=1, mod="B39",
        s="102", chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C135", "amount": "12"},
                                             {"emitterId": "ctl_02", "abilityId": "C135", "amount": "12"}]},
        tag=("R-13", "减益:BaseAddHalf"))
    add("囤积居奇 1 个道具 +25：(17+25)×2.5=105", PAIR, "C135", inv=1, s="105", tag="C135:edge")
    add("囤积居奇 没有道具：42.5", PAIR, "C135:g=10", s="42", tag="C135:miss")
    add("返璞归真 囤积居奇 已成长 +10 按 +5：2×30=60：(17+60)×2.5=192.5", PAIR, "C135:g=10", inv=2, mod="B35", s="192",
        tag=("减益:GrowthHalf", "C135:返璞归真"))
    add("大数致胜 6 计分 +5：(11+1)×1=12", "6b 1r", "C34", s="12", chk={"pipContributions": [11, 1]}, tag="C34:hit")
    add("大数致胜 4 也算、3 不算：(9+3)×2=24", "4b 3b", "C34", s="24", chk={"pipContributions": [9, 3]}, tag="C34:edge")
    add("大数致胜 1、2、3：不触发：6", "1r 2b 3b", "C34", s="6", chk={"triggeredSourceIds": []}, tag="C34:miss")
    add("小数出奇 1 计分 +5：(6+6)×1=12", "6b 1r", "C35", s="12", chk={"pipContributions": [6, 6]}, tag="C35:hit")
    add("小数出奇 3 也算、4 不算：(8+4)×2=24", "3b 4b", "C35", s="24", chk={"pipContributions": [8, 4]}, tag="C35:edge")
    add("小数出奇 4、5、6：不触发：15×2=30", "4b 5b 6b", "C35", s="30", chk={"triggeredSourceIds": []}, tag="C35:miss")
    add("两张大数致胜：6 计分 +5 两份：(16+1)×1=17", "6b 1r", "C34 C34", s="17", chk={"pipContributions": [16, 1]}, tag="C34:stack")
    add("百变模仿复制大数致胜：两份 +5：17", "6b 1r", "C41 C34", s="17", chk={"pipContributions": [16, 1]}, tag="C34:mimic")
    add("缴械抽中大数致胜：稳稳乘数 +2：7×3=21", "6b 1r", "C34 C46", mod="B25", pick=0, s="21", chk={"pipContributions": [6, 1]},
        tag="C34:disabled")
    add("两张小数出奇：1 计分 +5 两份：(6+11)×1=17", "6b 1r", "C35 C35", s="17", chk={"pipContributions": [6, 11]}, tag="C35:stack")
    add("百变模仿复制小数出奇：两份 +5：17", "6b 1r", "C41 C35", s="17", chk={"pipContributions": [6, 11]}, tag="C35:mimic")
    add("缴械抽中小数出奇：稳稳乘数 +2：7×3=21", "6b 1r", "C35 C46", mod="B25", pick=0, s="21", chk={"pipContributions": [6, 1]},
        tag="C35:disabled")
    add("R-08 逐骰加分属于骰子：大数致胜 +5 后玻璃 ×3、一马当先再计 2 次：(6+5)×3×3=99，5+5=10：109×2=218", "6b:glass 5b", "C34 C64", s="218",
        chk={"pipContributions": [33, 10], "pipSum": "109"}, tag="R-08")
    add("R-08 釜底抽薪 我是状元每颗 +10 各自减半为 +5：(6+6+3)×2.5=37.5", "1r 1r 3b", "C24", mod="B39", s="37",
        chk={"pipContributions": [6, 6, 3]}, tag=("R-08", "减益:BaseAddHalf"))

    # ---- §4.5 E group ----
    add("纯色主义 六面同蓝的 6：+15 并再计 1 次：(21×2+1)×1=43", "6b:mono 1r", "C92", s="43", chk={"pipRetriggers": [1, 0]}, tag="C92:hit")
    add("纯色主义 没有六面同色：7", "6b 1r", "C92", s="7", tag="C92:miss")
    add("R-09 天生一对 6、1、6、3、4：1 配最左的 6、3 配 4，第二颗 6 不配；+60 并各再计 1 次：(12+2+6+6+8+60)×2.5=235", "6b 1r 6b 3b 4r", "C80",
        s="235", chk={"pipRetriggers": [1, 1, 0, 1, 1], "pipSum": "34", "baseTotal": "94"}, tag=("R-09", "C80:hit"))
    add("天生一对 6、6、3：没有相加为 7 的：15×3.5=52.5", "6b 6b 3b", "C80", s="52", tag="C80:miss")
    add("釜底抽薪 天生一对 +60 按来源减半 +30：(34+30)×2.5=160", "6b 1r 6b 3b 4r", "C80", mod="B39", s="160",
        chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C80", "amount": "30"}]}, tag=("减益:BaseAddHalf", "C80:釜底抽薪"))
    add("中流砥柱 只交一颗：这颗再计 2 次：6×3×2=36", "6b", "C109", s="36", chk={"pipRetriggers": [2]}, tag=("C109:hit", "C109:edge"))
    add("中流砥柱 两颗：中间两颗各再计 1 次：12+2=14", "6b 1r", "C109", s="14", chk={"pipRetriggers": [1, 1]}, tag="C109:两颗")
    add("中流砥柱 五颗：正中 5 再计 2 次：(17+10)×2.5=67.5", PAIR, "C109", s="67", chk={"pipRetriggers": [0, 0, 2, 0, 0]}, tag="C109:五颗")
    add("中流砥柱 四颗：中间 3、5 各再计 1 次：(15+8)×2.5=57.5", FOUR, "C109", s="57", chk={"pipRetriggers": [0, 1, 1, 0]}, tag="C109:四颗")
    add("缴械抽中中流砥柱：42.5×3=127.5", PAIR, "C109 C46", mod="B25", pick=0, s="127", tag="C109:miss")
    add("66大顺 不放满（2/5 格）末颗 6：+30 并再计 1 次：(36×2+1)=73", "1r 6b", "C20", s="73",
        chk={"pipContributions": [1, 36], "pipRetriggers": [0, 1]}, tag=("C20:hit", "C20:edge"))
    add("66大顺 末颗是 1：7", "6b 1r", "C20", s="7", tag="C20:miss")
    add("釜底抽薪 66大顺 +30 减半 +15：(21×2+1)=43", "1r 6b", "C20", mod="B39", s="43", chk={"pipContributions": [1, 21]},
        tag=("减益:BaseAddHalf", "C20:釜底抽薪"))
    add("小小回声 3 点也再计：3、6、1：6+6+2=14", "3b 6b 1r", "C66", s="14", chk={"pipRetriggers": [1, 0, 1]}, tag=("C66:hit", "C66:edge"))
    add("小小回声 4、6、5：15", "4r 6b 5b", "C66", s="15", tag="C66:miss")
    add("掷地有声 2 点也再计：2、5、1：4+5+1=10", "2b 5b 1r", "C67", s="10", chk={"pipRetriggers": [1, 0, 0]}, tag=("C67:hit", "C67:edge"))
    add("掷地有声 1、3、5：9", "1r 3b 5b", "C67", s="9", tag="C67:miss")
    add("压轴好戏 末颗再计 3 次：(3+3+5+16)×2.5=67.5", FOUR, "C65", s="67", chk={"pipRetriggers": [0, 0, 0, 3]}, tag="C65:hit")
    add("缴械抽中压轴好戏：37.5×3=112.5", FOUR, "C65 C46", mod="B25", pick=0, s="112", tag="C65:miss")
    add("R-06 谢幕 本关第一次（还没有提交过）：五颗各再计 1 次：34×2.5=85", PAIR, "C68", s="85", chk={"pipRetriggers": [1, 1, 1, 1, 1]},
        tag=("R-06", "C68:hit"))
    add("R-06 谢幕 第二次（不是第一次也不是最后一次）：42.5", PAIR, "C68", ordinal=1, prev="pair", s="42", chk={"pipRetriggers": [0, 0, 0, 0, 0]},
        tag=("R-06", "C68:miss"))
    add("R-06 谢幕 最后一次：85", PAIR, "C68", ordinal=2, prev="pair", s="85", chk={"pipRetriggers": [1, 1, 1, 1, 1]}, tag="R-06")
    add("R-06 谢幕 本关只有 1 次提交（终局首领提交次数 −2）：既是第一次也是最后一次，只触发一次：85", PAIR, "C68", mod="B33", s="85",
        chk={"pipRetriggers": [1, 1, 1, 1, 1]}, tag=("R-06", "C68:edge"))
    add("百变模仿复制谢幕 第一次：各再计 2 次：51×2.5=127.5", PAIR, "C41 C68", s="127", chk={"pipRetriggers": [2, 2, 2, 2, 2]}, tag="C68:mimic")
    add("首当其冲 首颗 6 算红（打破全蓝）并再计 1 次：(12+3+3)×2.5=45", "6b 3b 3b", "C03", s="45",
        chk={"colorId": "", "colorHandMult100": 0, "pipRetriggers": [1, 0, 0], "redMemberIndices": [0]}, tag=("C03:hit", "颜色:首当其冲"))
    add("百变模仿复制首当其冲：首颗再计 2 次：(18+3+3)×2.5=60", "6b 3b 3b", "C41 C03", s="60", chk={"pipRetriggers": [2, 0, 0]}, tag="C03:mimic")
    add("缴械抽中首当其冲：全蓝 ×3.5，稳稳乘数 +2：12×3.5×3=126", "6b 3b 3b", "C03 C46", mod="B25", pick=0, s="126", tag="C03:miss")

    # ---- §4.6 F group ----
    add("我是状元 红 1 每颗 +10：(11+11+3)×2.5=62.5", "1r 1r 3b", "C24", s="62", chk={"pipContributions": [11, 11, 3], "redCount": 2},
        tag="C24:hit")
    add("我是状元 蓝 1 不加：全蓝 5×3.5=17.5", "1b 1b 3b", "C24", s="17", chk={"triggeredSourceIds": []}, tag="C24:miss")
    add("不断成长 放满 5/5 格也触发：前三颗朝上面 +1", PAIR, "C36", s="42", plan={"growthNetDelta": 1, "growthIndices": [0, 1, 2]},
        tag="C36:hit")
    add("不断成长 恰好两颗：前两颗 +1", "6b 1r", "C36", s="7", plan={"growthNetDelta": 1, "growthIndices": [0, 1]}, tag="C36:edge")
    add("不断成长 只交一颗：不触发", "6b", "C36", s="12", plan={"growthNetDelta": 0, "growthIndices": []}, tag="C36:miss")
    add("缩小射线 放满也触发：前三颗朝上面 −1", PAIR, "C37", s="42", plan={"growthNetDelta": -1, "growthIndices": [0, 1, 2]}, tag="C37:hit")
    add("缩小射线 恰好两颗", "6b 1r", "C37", s="7", plan={"growthNetDelta": -1, "growthIndices": [0, 1]}, tag="C37:edge")
    add("缩小射线 只交一颗：不触发", "6b", "C37", s="12", plan={"growthNetDelta": 0}, tag="C37:miss")
    add("千锤百炼 加成 +1（卡牌改骰面的成长在会话里）：42.5×2=85", PAIR, "C60", s="85", tag="C60:hit")
    add("缴械抽中千锤百炼：42.5×3=127.5", PAIR, "C60 C46", mod="B25", pick=0, s="127", tag="C60:miss")

    # ---- §7 the remaining boss effects on the new terms ----
    add("不重样：一对 ×2.5 + 成双成对 ×3 整体回到 ×1：17×1=17", PAIR, "C84", mod="B21", ordinal=1, prev="pair", s="17",
        chk={"handMultBeforeModifier100": 550, "totalHandMult100": 100}, tag=("减益:NoRepeatHand", "C84:不重样"))
    add("半吊子：一对 ×2.5 + 成双成对 ×3 = ×5.5 减半 ×2.75：17×2.75=46.75", PAIR, "C84", mod="B19", s="46",
        chk={"totalHandMult100": 275}, tag=("减益:HandHalf", "C84:半吊子"))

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
    # v113 §2 and the W4 brief: no capacity card; 缴械 drawing 增加提交 / 大量提交 / 简化提交 / a mimic copying them; an expansion
    # item and a draw after it; 窄门 stacked; the cap of 8.
    "handCapacity": ["没有加格卡", "缴械抽中增加提交", "缴械抽中大量提交", "缴械抽中简化提交", "缴械抽中模仿", "缴械没抽中", "扩容符", "扩容符后再抽中",
                     "窄门叠加", "上限8", "调试上限", "最少1格", "存活筛选", "§2例"],
    # v113 §3 with v115 §2.3: the 14 hands (scatter included) and the 2 colours below and at their maximum level; 七豹子、八豹子、
    # 四对子、六豹子 with one permanent die short and with exactly enough.
    "handUpgradeLegal": ([f"{h}:{s}" for h in ("pair", "two_pair", "trips", "full_house", "three_pair", "quads", "two_trips", "five_kind",
                                               "four_pair", "six_kind", "seven_kind", "eight_kind", "straight", "scatter", "all_blue", "all_red")
                          for s in ("未满级", "满级")]
                         + [f"永久骰{s}:{h}" for h in ("seven_kind", "eight_kind", "four_pair", "six_kind") for s in ("不够", "刚好")]),
    "altarGrowth": ["普通", "罕见", "稀有", "改价卡", "附魔不计", "祭坛本身", "新卡"],
    "specialDiePipRanks": ["标准骰", "次数降序", "并列取大", "没出现不排名", "没有永久骰", "8颗"],
    # v115 §3.1: Lreq for k = 0-4 effective C29 sources (and a debug-sized k), the floor of 2.
    "requiredStraightLength": ["k=0", "k=1", "k=2", "k=3", "k=4", "下限2"],
}
REQUIRED_UNLOCK_TAGS = ["3→2→1→0离开库存", "跨关保留", "徒手禁用钥匙串", "徒手不禁免费", "免费先于钥匙串", "多把先用最早", "撤回后顺序",
                        "撤回最后一颗", "没掷过拒绝", "§8例"]


def build_functions(cfg):
    """Vectors of the pure rule functions. Every expected value is written out by hand and compared. The first four are
    the p1.1.2 functions (RULES_DELTA v112 §2, §4.2, §4.4, §4.6; unchanged since), the next four the p1.1.3 ones (v113 §2,
    §3, §6.2, §7; handUpgradeLegal now with scatter, v115 §2.3), the last one is new in p1.1.5 (v115 §3.1)."""
    out = {name: [] for name in FUNCTIONS}
    mismatches = []
    counters = Counter()
    prefix = {"windowCandidates": "WC", "handDisableCandidates": "HD", "stageScoreAfter": "SS", "rollToll": "RT",
              "handCapacity": "HC", "handUpgradeLegal": "HU", "altarGrowth": "AG", "specialDiePipRanks": "PR",
              "requiredStraightLength": "SL"}

    def put(kind, desc, inp, want, tag=()):
        counters[kind] += 1
        case_id = f"{prefix[kind]}-{counters[kind]:02d}"
        require(set(inp) == FUNCTION_INPUT_KEYS[kind], f"{case_id}: input fields")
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
    put("rollToll", "再来三次 / 增加投掷带来的第 4 次投掷同样收费", rt(3, 10), {"toll": 2, "rejected": False, "walletAfter": 8}, "额外投掷收费")
    put("rollToll", "投掷附魔带来的第 4 次投掷、钱包 1：拒绝", rt(3, 1), {"toll": 2, "rejected": True, "walletAfter": 1}, "额外投掷收费")
    put("rollToll", "遥控骰子的投掷也是本手的一次投掷：已投 2 次后付 2", rt(2, 4), {"toll": 2, "rejected": False, "walletAfter": 2}, "遥控骰子收费")
    put("rollToll", "已被破咒符解除：不收费、不拒绝", rt(2, 0, active=False), {"toll": 0, "rejected": False, "walletAfter": 0}, "破咒符不收费")
    put("rollToll", "钱包 0 的第 1 次投掷：免费，不拒绝", rt(0, 0), {"toll": 0, "rejected": False, "walletAfter": 0}, "首投免费")

    # handCapacity (v113 §2, A07). Base 5; 增加提交 +1, 大量提交 +2, 简化提交 -1; a mimic counts as the card it copies; 窄门 -1;
    # at least 1 and at most 8 (debug runs included) = beforeItems; then the expansion items; then min(8) (32 in a debug run).
    def hcap(cards, bind=None, stage=(), hand=(), mod="", items=0, debug=False, dead=()):
        controllers = [{"instanceId": f"ctl_{i + 1:02d}", "definitionId": d, "alive": f"ctl_{i + 1:02d}" not in dead}
                       for i, d in enumerate(cards.split())]
        order = [c["instanceId"] for c in controllers]
        if bind is None:  # the stage binding: each mimic copies its right neighbour at stage start
            bind = {c["instanceId"]: (order[k + 1] if k + 1 < len(order) else None)
                    for k, c in enumerate(controllers) if c["definitionId"] == "C41" and c["alive"]}
        return {"controllers": controllers, "bindings": bind, "stageDisabledIds": list(stage), "handDisabledIds": list(hand),
                "modifierId": mod, "itemCapacityBonus": items, "debug": debug}

    cap = lambda before, after=None: {"beforeItems": before, "capacity": before if after is None else after}  # noqa: E731
    put("handCapacity", "起手没有卡牌：5 格", hcap(""), cap(5), "没有加格卡")
    put("handCapacity", "没有加格卡（稳稳乘数、少数派）：5 格", hcap("C46 C08"), cap(5), "没有加格卡")
    put("handCapacity", "缴械抽中不改格数的稳稳乘数：仍 5 格", hcap("C46 C08", mod="B25", hand=["ctl_01"]), cap(5), ("没有加格卡", "缴械没抽中"))
    put("handCapacity", "缴械、没有卡牌：候选为空，5 格", hcap("", mod="B25"), cap(5), "没有加格卡")
    put("handCapacity", "增加提交：6 格", hcap("C21"), cap(6))
    put("handCapacity", "缴械抽中增加提交：本手 5 格", hcap("C21 C46", mod="B25", hand=["ctl_01"]), cap(5), "缴械抽中增加提交")
    put("handCapacity", "缴械抽中别的卡：增加提交照常，6 格", hcap("C21 C46", mod="B25", hand=["ctl_02"]), cap(6), "缴械没抽中")
    put("handCapacity", "大量提交：7 格", hcap("C22"), cap(7))
    put("handCapacity", "§2 例 第一手：卡列 大量提交、四平八稳，缴械抽到大量提交：本手 5 格", hcap("C22 C31", mod="B25", hand=["ctl_01"]), cap(5),
        ("§2例", "缴械抽中大量提交"))
    put("handCapacity", "§2 例 第二手：缴械抽到四平八稳：7 格", hcap("C22 C31", mod="B25", hand=["ctl_02"]), cap(7), ("§2例", "缴械没抽中"))
    put("handCapacity", "简化提交：4 格", hcap("C09"), cap(4))
    put("handCapacity", "缴械抽中简化提交：本手 5 格", hcap("C09 C46", mod="B25", hand=["ctl_01"]), cap(5), "缴械抽中简化提交")
    put("handCapacity", "百变模仿复制增加提交：5+1+1=7 格", hcap("C41 C21"), cap(7))
    put("handCapacity", "缴械抽中复制增加提交的百变模仿：6 格", hcap("C41 C21", mod="B25", hand=["ctl_01"]), cap(6), "缴械抽中模仿")
    put("handCapacity", "缴械抽中被复制的增加提交：模仿也没有它，5 格", hcap("C41 C21", mod="B25", hand=["ctl_02"]), cap(5),
        ("缴械抽中增加提交", "缴械抽中模仿"))
    put("handCapacity", "百变模仿复制大量提交：5+2+2=9，Capacity 截在上限 8 格", hcap("C41 C22"), cap(8), "上限8")
    put("handCapacity", "缴械抽中复制大量提交的百变模仿：7 格", hcap("C41 C22", mod="B25", hand=["ctl_01"]), cap(7), "缴械抽中模仿")
    put("handCapacity", "缴械抽中被复制的大量提交：模仿也没有它，5 格", hcap("C41 C22", mod="B25", hand=["ctl_02"]), cap(5),
        ("缴械抽中大量提交", "缴械抽中模仿"))
    put("handCapacity", "百变模仿复制简化提交：5−1−1=3 格", hcap("C41 C09"), cap(3))
    put("handCapacity", "缴械抽中复制简化提交的百变模仿：4 格", hcap("C41 C09", mod="B25", hand=["ctl_01"]), cap(4), "缴械抽中模仿")
    put("handCapacity", "缴械抽中被复制的简化提交：模仿也没有它，5 格", hcap("C41 C09", mod="B25", hand=["ctl_02"]), cap(5),
        ("缴械抽中简化提交", "缴械抽中模仿"))
    put("handCapacity", "扩容符 1 次：大量提交 7+1=8 格", hcap("C22", items=1), cap(7, 8), "扩容符")
    put("handCapacity", "扩容符 1 次后缴械抽中大量提交：5+1=6 格", hcap("C22 C46", mod="B25", hand=["ctl_01"], items=1), cap(5, 6),
        ("扩容符后再抽中", "缴械抽中大量提交"))
    put("handCapacity", "扩容符 2 次后缴械抽中简化提交：5+2=7 格", hcap("C09", mod="B25", hand=["ctl_01"], items=2), cap(5, 7),
        ("扩容符后再抽中", "缴械抽中简化提交"))
    put("handCapacity", "扩容符 1 次后缴械抽中别的卡：增加提交照常，6+1=7 格", hcap("C21 C46", mod="B25", hand=["ctl_02"], items=1), cap(6, 7),
        ("扩容符", "缴械没抽中"))
    put("handCapacity", "窄门：4 格", hcap("", mod="B10"), cap(4), "窄门叠加")
    put("handCapacity", "窄门与增加提交：5−1+1=5 格", hcap("C21", mod="B10"), cap(5), "窄门叠加")
    put("handCapacity", "窄门与简化提交：5−1−1=3 格", hcap("C09", mod="B10"), cap(3), "窄门叠加")
    put("handCapacity", "窄门与扩容符 1 次：4+1=5 格", hcap("", mod="B10", items=1), cap(4, 5), ("窄门叠加", "扩容符"))
    put("handCapacity", "窄门、大量提交与复制它的百变模仿：5−1+2+2=8 格", hcap("C41 C22", mod="B10"), cap(8), ("窄门叠加", "上限8"))
    put("handCapacity", "增加提交与大量提交：恰好 8 格", hcap("C21 C22"), cap(8), "上限8")
    put("handCapacity", "增加提交、大量提交与扩容符 2 次：8+2=10，按上限 8 格", hcap("C21 C22", items=2), cap(8, 8), "上限8")
    put("handCapacity", "调试局上限 32：四张大量提交 5+8=13，Capacity 照样截在常规 8 格（A07），扩容符 3 次再加到 11 格（调试局只有扩容符能超过 8 格）",
        hcap("C22 C22 C22 C22", items=3, debug=True), cap(8, 11), ("调试上限", "上限8"))
    put("handCapacity", "调试局：五张简化提交与窄门，5−5−1 取最少 1 格，再加扩容符 2 次：3 格", hcap("C09 C09 C09 C09 C09", mod="B10", items=2, debug=True),
        cap(1, 3), "最少1格")
    put("handCapacity", "已销毁的大量提交不算：5 格", hcap("C22", dead=["ctl_01"]), cap(5), "存活筛选")
    put("handCapacity", "百变模仿的目标已销毁：模仿没有技能，5 格", hcap("C41 C22", bind={"ctl_01": "ctl_02"}, dead=["ctl_02"]), cap(5), "存活筛选")
    put("handCapacity", "缴械已被破咒符解除：本手名单清空，大量提交 7 格", hcap("C22 C46"), cap(7), "破咒符")
    put("handCapacity", "本关失效名单（调试入口）里的大量提交不加格：5 格", hcap("C22", stage=["ctl_01"]), cap(5), "本关名单")

    # handUpgradeLegal (v113 §3): colour level < 12; hand level < 12 and permanent dice >= requirePermanentDice
    # (三对子、双三条、六豹子 6, 七豹子 7, 四对子、八豹子 8, the others 0; UPDATE_PROPOSAL §1.2). Capacity is not compared.
    # p1.1.5 (v115 §2.3): scatter is an ordinary hand, maxLevel 12, requirePermanentDice 0.
    hu = lambda hid, level, perm: {"id": hid, "level": level, "permanentDice": perm}  # noqa: E731
    names_hu = {"pair": "一对", "two_pair": "两对", "trips": "三条", "full_house": "三条带一对", "three_pair": "三对子", "quads": "四条",
                "two_trips": "双三条", "five_kind": "豹子", "four_pair": "四对子", "six_kind": "六豹子", "seven_kind": "七豹子", "eight_kind": "八豹子",
                "straight": "顺子", "scatter": "散点", "all_blue": "全蓝", "all_red": "全红"}
    for hid, below, perm in (("pair", 11, 5), ("two_pair", 11, 5), ("trips", 0, 5), ("full_house", 11, 5), ("three_pair", 11, 6), ("quads", 11, 4),
                             ("two_trips", 11, 6), ("five_kind", 11, 5), ("four_pair", 11, 8), ("six_kind", 11, 6), ("seven_kind", 11, 7),
                             ("eight_kind", 11, 8), ("straight", 11, 5), ("all_blue", 11, 5), ("all_red", 11, 0)):
        put("handUpgradeLegal", f"{names_hu[hid]} {below} 级、永久骰 {perm} 颗：可以升级", hu(hid, below, perm), {"legal": True}, f"{hid}:未满级")
        put("handUpgradeLegal", f"{names_hu[hid]} 12 级（满级）、永久骰 8 颗：不能升级", hu(hid, 12, 8), {"legal": False}, f"{hid}:满级")
    for hid, need_, level in (("seven_kind", 7, 0), ("eight_kind", 8, 5), ("four_pair", 8, 3), ("six_kind", 6, 0), ("three_pair", 6, 2), ("two_trips", 6, 2)):
        put("handUpgradeLegal", f"{names_hu[hid]} {level} 级、永久骰 {need_ - 1} 颗（要 {need_} 颗）：不能升级", hu(hid, level, need_ - 1), {"legal": False},
            f"永久骰不够:{hid}")
        put("handUpgradeLegal", f"{names_hu[hid]} {level} 级、永久骰恰好 {need_} 颗：可以升级", hu(hid, level, need_), {"legal": True}, f"永久骰刚好:{hid}")
    put("handUpgradeLegal", "七豹子 11 级但永久骰只有 6 颗：不能升级（等级没满也不行）", hu("seven_kind", 11, 6), {"legal": False}, "永久骰不够:seven_kind")
    put("handUpgradeLegal", "四条不要求永久骰：3 颗也可以升级（不再比较提交栏格数）", hu("quads", 0, 3), {"legal": True}, "不看提交栏")
    put("handUpgradeLegal", "顺子 4 颗永久骰：§3 合法（§10 只在升级行提示打不出，W4-12）", hu("straight", 0, 4), {"legal": True}, "不看提交栏")
    put("handUpgradeLegal", "全红不看永久骰：0 颗、0 级可以升级", hu("all_red", 0, 0), {"legal": True}, "all_red:未满级")
    # p1.1.5 scatter vectors are appended so that HU-01 ... HU-46 keep their GoldenScoresV114.json ids.
    put("handUpgradeLegal", "散点 11 级、永久骰 1 颗：可以升级（v115 §2.3，不再是非法输入）", hu("scatter", 11, 1), {"legal": True}, "scatter:未满级")
    put("handUpgradeLegal", "散点 12 级（满级）、永久骰 8 颗：不能升级", hu("scatter", 12, 8), {"legal": False}, "scatter:满级")
    put("handUpgradeLegal", "散点 0 级、永久骰 0 颗：可以升级（不要求永久骰）", hu("scatter", 0, 0), {"legal": True}, "scatter:未满级")

    # altarGrowth (v113 §6.2): base buy price x growthEvent 4 (percent units); enchantment premium ignored; the altar itself 0.
    ag = lambda card, enchant="none": {"soldDefinitionId": card, "enchantmentId": enchant}  # noqa: E731
    put("altarGrowth", "卖普通卡 少就是多（3 金）：+0.12", ag("C10"), {"growthDelta": 12}, "普通")
    put("altarGrowth", "卖普通卡 积少成多（4 金）：+0.16", ag("C55"), {"growthDelta": 16}, "普通")
    put("altarGrowth", "卖罕见卡 增加提交（4 金）：+0.16", ag("C21"), {"growthDelta": 16}, "罕见")
    put("altarGrowth", "卖罕见卡 稳稳乘数（5 金）：+0.20", ag("C46"), {"growthDelta": 20}, "罕见")
    put("altarGrowth", "卖稀有卡 百变模仿（8 金）：+0.32", ag("C41"), {"growthDelta": 32}, "稀有")
    put("altarGrowth", "卖稀有卡 宁缺毋滥（7 金）：+0.28", ag("C157"), {"growthDelta": 28}, "稀有")
    put("altarGrowth", "卖稀有卡 回旋镖（6 金）：+0.24", ag("C158"), {"growthDelta": 24}, "稀有")
    put("altarGrowth", "卖灌铅（U4：稀有，价格 5 → 6）：+0.24", ag("C124"), {"growthDelta": 24}, ("稀有", "改价卡"))
    put("altarGrowth", "卖一条龙（罕见 4 → 稀有 6）：+0.24", ag("C142"), {"growthDelta": 24}, ("稀有", "改价卡"))
    put("altarGrowth", "卖再来三次（稀有 6 → 罕见 4）：+0.16", ag("C05"), {"growthDelta": 16}, ("罕见", "改价卡"))
    put("altarGrowth", "卖不要奇数（稀有 5 → 罕见 4）：+0.16", ag("C12"), {"growthDelta": 16}, ("罕见", "改价卡"))
    put("altarGrowth", "卖场外红人（稀有 7 → 罕见 5）：+0.20", ag("C73"), {"growthDelta": 20}, ("罕见", "改价卡"))
    put("altarGrowth", "卖点化（稀有 6 → 罕见 4）：+0.16", ag("C114"), {"growthDelta": 16}, ("罕见", "改价卡"))
    put("altarGrowth", "卖状元插金花（稀有 7 → 罕见 5）：+0.20", ag("C155"), {"growthDelta": 20}, ("罕见", "改价卡"))
    put("altarGrowth", "卖带不占栏位附魔的少就是多：附魔加价不计，仍 +0.12", ag("C10", "slotless"), {"growthDelta": 12}, ("普通", "附魔不计"))
    put("altarGrowth", "卖带加成附魔的稳稳乘数：附魔加价不计，仍 +0.20", ag("C46", "mult2"), {"growthDelta": 20}, ("罕见", "附魔不计"))
    put("altarGrowth", "卖祭坛本身：不增加", ag("C100"), {"growthDelta": 0}, "祭坛本身")
    put("altarGrowth", "卖新卡 步步高升（稀有 7 金，v115 §5）：+0.28", ag("C159"), {"growthDelta": 28}, ("稀有", "新卡"))
    put("altarGrowth", "卖新卡 回音壁（罕见 5 金）：+0.20", ag("C160"), {"growthDelta": 20}, ("罕见", "新卡"))
    put("altarGrowth", "卖新卡 水涨船高（罕见 5 金）：+0.20", ag("C161"), {"growthDelta": 20}, ("罕见", "新卡"))

    # specialDiePipRanks (v113 §7): (count descending, pip descending) over all printed faces of the permanent dice.
    std = [1, 2, 3, 4, 5, 6]
    pr = lambda *dice_: {"permanentDice": [list(d) for d in dice_]}  # noqa: E731
    counts_of = lambda *pairs: [{"pip": p, "count": k} for p, k in pairs]  # noqa: E731
    put("specialDiePipRanks", "5 颗标准骰：每个点数 5 次，并列取大：6、5、4、3、2、1", pr(*[std] * 5),
        {"ranks": [6, 5, 4, 3, 2, 1], "counts": counts_of((6, 5), (5, 5), (4, 5), (3, 5), (2, 5), (1, 5))}, ("标准骰", "并列取大"))
    put("specialDiePipRanks", "1 颗标准骰：每个点数 1 次：6、5、4、3、2、1", pr(std), {"ranks": [6, 5, 4, 3, 2, 1]}, "标准骰")
    put("specialDiePipRanks", "4 颗标准骰 + 1 颗全 1 骰：1 出现 10 次排第一：1、6、5、4、3、2", pr(*[std] * 4, [1] * 6),
        {"ranks": [1, 6, 5, 4, 3, 2], "counts": counts_of((1, 10), (6, 4), (5, 4), (4, 4), (3, 4), (2, 4))}, "次数降序")
    put("specialDiePipRanks", "5 颗标准骰 + 1 颗全 6 骰：6 出现 11 次：6、5、4、3、2、1", pr(*[std] * 5, [6] * 6),
        {"ranks": [6, 5, 4, 3, 2, 1], "counts": counts_of((6, 11), (5, 5), (4, 5), (3, 5), (2, 5), (1, 5))}, ("次数降序", "并列取大"))
    put("specialDiePipRanks", "两颗全 3、一颗全 5：没出现的点数不排名：3、5", pr([3] * 6, [3] * 6, [5] * 6),
        {"ranks": [3, 5], "counts": counts_of((3, 12), (5, 6))}, ("没出现不排名", "次数降序"))
    put("specialDiePipRanks", "全 2 与全 4 各一颗：并列取大：4、2", pr([2] * 6, [4] * 6), {"ranks": [4, 2], "counts": counts_of((4, 6), (2, 6))},
        ("并列取大", "没出现不排名"))
    put("specialDiePipRanks", "没有永久骰：排名只有 6", pr(), {"ranks": [6], "counts": counts_of((6, 0))}, "没有永久骰")
    put("specialDiePipRanks", "8 颗：4 颗标准骰、2 颗全 6、改过的 3、2、3、3、3、3 与 2、3、4、4、5、6：6(17)、3(10)、4(6)、2(6)、5(5)、1(4)",
        pr(*[std] * 4, [6] * 6, [6] * 6, [3, 2, 3, 3, 3, 3], [2, 3, 4, 4, 5, 6]),
        {"ranks": [6, 3, 4, 2, 5, 1], "counts": counts_of((6, 17), (3, 10), (4, 6), (2, 6), (5, 5), (1, 4))}, ("8颗", "次数降序", "并列取大"))

    # requiredStraightLength (v115 §3.1): max(2, 5 - k), k the effective C29 sources (a mimic copying C29 is one).
    sl = lambda k: {"c29Sources": k}  # noqa: E731
    put("requiredStraightLength", "没有简单顺子：5 个连续点数", sl(0), {"requiredLength": 5}, "k=0")
    put("requiredStraightLength", "一张简单顺子：4", sl(1), {"requiredLength": 4}, "k=1")
    put("requiredStraightLength", "两个来源（两张，或一张加复制它的百变模仿）：3", sl(2), {"requiredLength": 3}, "k=2")
    put("requiredStraightLength", "三个来源：2", sl(3), {"requiredLength": 2}, ("k=3", "下限2"))
    put("requiredStraightLength", "四个来源：5−4=1，最少 2", sl(4), {"requiredLength": 2}, ("k=4", "下限2"))
    put("requiredStraightLength", "调试局八个来源：仍是 2", sl(8), {"requiredLength": 2}, "下限2")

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
    shelf_vectors = build_shelf(cfg)
    cases, infos = new_cases + old_cases, new_infos + old_infos
    require(len({c["id"] for c in cases}) == len(cases), "duplicate case ids")
    return {"cases": cases, "infos": infos, "excluded": excluded, "seen": seen, "functions": functions, "unlock": unlock,
            "shelf": shelf_vectors}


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


def all_tags(case):
    """The tags of a case: its own (new cases) and the tags its input carried in GoldenScoresV114.json."""
    return list(case.get("tags", [])) + list((case.get("derivedFrom") or {}).get("v114Tags", []))


def v112_tags_of(case):
    """The p1.1.2 coverage tags of an input that came through GoldenScoresV112.json -> GoldenScoresV114.json."""
    origin = (case.get("derivedFrom") or {}).get("origin") or {}
    return list(origin.get("v112Tags", []))


# The p1.1.2 coverage items (RULES_DELTA v112 §9 and §4 examples) carried with the p1.1.2 cases. "缴械:C78少算" left with
# its only input in p1.1.3 (V112 Y078 holds C78, excluded); every other item must still be present among the carried inputs.
V112_SPEC9_TAGS = (
    ["出头鸟:唯一最大", "出头鸟:并列取最左", "出头鸟:单颗", "出头鸟:不要奇数", "出头鸟:黄金与再计",
     "削级:等级0-3", "削级:等级>3", "削级:颜色", "削级:同点组改选", "削级:C43实际等级上限", "返璞归真:成长与降级",
     "缴械:每手重抽", "缴械:候选为空", "缴械:模仿者失效", "缴械:被模仿者失效", "缴械:C53不抽票", "缴械:投掷附魔少算",
     "缴械:提交次数不变", "缴械:容量不变", "缴械:破咒符清空",
     "万籁俱寂:静默与封印同时", "万籁俱寂:并列取最左", "万籁俱寂:黄金面", "万籁俱寂:再计", "万籁俱寂:不占栏位照常",
     "凡人:固定倍率", "凡人:成长倍率", "凡人:次方因子", "凡人:×0.5不变", "凡人:模仿", "凡人:灵光一闪",
     "釜底抽薪:逐骰多条取整", "釜底抽薪:玻璃照乘", "釜底抽薪:始终如一照乘", "釜底抽薪:整手四类", "釜底抽薪:成长基础分",
     "釜底抽薪:附魔15→7", "釜底抽薪:再计",
     "乾坤颠倒:提交骰", "乾坤颠倒:留池骰", "乾坤颠倒:牌型", "乾坤颠倒:红组", "乾坤颠倒:明星点数", "乾坤颠倒:表里如一不变",
     "乾坤颠倒:始终如一不变", "乾坤颠倒:遥控骰子"]
    + ["§4.1例", "§4.3例", "§4.4例", "§4.5例×3", "§4.5例×2.5", "§4.5例次方", "§4.5例×0.5", "§4.7例", "§4.8例"])
# The p1.1.3 coverage items (RULES_DELTA v113 §11 rows and the §2 / §6 examples) carried with the p1.1.3 cases in
# derivedFrom.v114Tags; every one must still be present (the values are p1.1.5 values now).
SPEC11_SCORING_TAGS = (
    ["宁缺毋滥:5颗", "宁缺毋滥:4颗", "宁缺毋滥:3颗", "宁缺毋滥:2颗", "宁缺毋滥:1颗", "宁缺毋滥:临时骰",
     "回旋镖:多张再计卡", "回旋镖:表里如一1张", "回旋镖:表里如一2张", "回旋镖:封印", "回旋镖:模仿", "回旋镖:凡人减半", "回旋镖:n=0",
     "留白:加成加乘法", "控制欲:加成加乘法",
     "一条龙:5连", "一条龙:6连", "一条龙:简单顺子", "一条龙:重复点数只取最左",
     "一马当先", "压轴好戏:没占满", "红色共鸣:红组2", "红色共鸣:红组3", "红色共鸣:红组4", "红色共鸣:场外红人", "红色共鸣:锦上添红", "精兵简政",
     "按手容量:缴械抽中增加提交", "按手容量:缴械抽中大量提交", "按手容量:缴械抽中简化提交", "按手容量:缴械抽中模仿", "按手容量:扩容符", "按手容量:窄门"]
    + ["§2例", "§6.1宁缺毋滥表", "§6.1例n=8", "§6.1例封印n=5"])
# Tags by which a consumer (the C# comparison) picks C69 红色共鸣 cases (minRedGroup 3, v113 §6.3; unchanged in p1.1.5):
# tag -> (real C69 instances, how many of them trigger, red group reaches minRedGroup). They are carried p1.1.3 inputs.
C69_CONSUMER_TAGS = {"C69:hit": (1, 1, True), "C69:two_hit": (2, 2, True), "C69:three_hit": (3, 3, True), "C69:mimic_hit": (1, 1, True),
                     "C69:disabled": (1, 0, True), "C69:miss": (1, 0, False), "C69:two_miss": (2, 0, False)}


def without_card(inp, card):
    """The same snapshot with every instance of `card` disabled: no ability (and no copy of it), but it still holds its slot
    and counts as held (v112 §4.4 "失效的含义"). Used to see whether a card adds anything to a case."""
    out = copy.deepcopy(inp)
    off = set(out["disabledControllerIds"]) | {c["instanceId"] for c in out["controllers"] if c["definitionId"] == card}
    out["disabledControllerIds"] = [c["instanceId"] for c in out["controllers"] if c["instanceId"] in off]
    out["randomChoices"] = [e for e in out["randomChoices"] if e["ownerInstanceId"] not in off]
    return out


def v115_card_problems(cfg, cases, infos):
    """W4 brief: each of the 50 changed and 3 new cards has a new case tagged "卡号:hit" where a real copy triggers and the
    card changes the result, one tagged "卡号:miss" where a real copy is held and does not trigger (a card that always
    triggers: a real copy held but disabled), and the threshold cards one tagged "卡号:edge" that holds a real copy."""
    problems = []
    for card in V115_CARDS:
        for kind in ("hit", "miss") + (("edge",) if card in V115_EDGE_CARDS else ()):
            good = []
            for c, info in zip(cases, infos):
                if c["source"] != "new" or f"{card}:{kind}" not in c["tags"]:
                    continue
                inp = c["input"]
                real = [x["instanceId"] for x in inp["controllers"] if x["definitionId"] == card]
                if not real:
                    continue
                off = set(inp["disabledControllerIds"])
                fired = set(info["triggered"])
                if kind == "hit":
                    if any(i in fired for i in real) and score(without_card(inp, card), cfg)[0] != c["expected"]:
                        good.append(c["id"])
                elif kind == "miss":
                    if card in ALWAYS:
                        if all(i in off for i in real):
                            good.append(c["id"])
                    elif not any(i in off or i in fired for i in real):
                        good.append(c["id"])
                else:
                    good.append(c["id"])
            if not good:
                problems.append(f"{card}: no {kind} case")
    return problems


def debuff_problems(cfg, cases):
    """RULES_DELTA v115 §7: every "减益:X" tag sits on a case whose modifier has the code(s) and where removing the code
    changes the result."""
    problems = []
    for tag, codes in V115_DEBUFF_CODES.items():
        tagged = [c for c in cases if f"减益:{tag}" in c.get("tags", [])]
        if not tagged:
            problems.append(f"减益:{tag}: no case")
        for c in tagged:
            fx = effects_of(cfg, c["input"]["modifierId"])
            if not any(code in fx and score(c["input"], cfg, drop_effect=code)[0] != c["expected"] for code in codes):
                problems.append(f"减益:{tag}: {c['id']} does not show the effect")
    return problems


def v113_interaction_problems(cfg, cases, infos):
    """Every p1.1.3 card change (V113_EFFECTS) keeps, under p1.1.5, a case where it changes the score, a case where the card
    is held but adds nothing, a mimic case and a case under B29 凡人 (tags of the carried p1.1.3 cases or of new cases)."""
    problems = []
    for card in V113_EFFECTS:
        for kind in V113_INTERACTIONS:
            good = []
            for c, info in zip(cases, infos):
                if f"{card}:{kind}" not in all_tags(c):
                    continue
                inp = c["input"]
                if not any(x["definitionId"] == card for x in inp["controllers"]):
                    continue
                fired = [e for e in info["triggered"] if info["kinds"][e] == card]
                if kind in ("effect", "none"):
                    changed = score(without_card(inp, card), cfg)[0]["score"] != c["expected"]["score"]
                    if (kind == "effect" and changed and fired) or (kind == "none" and not changed):
                        good.append(c["id"])
                elif kind == "mimic":
                    if {x["instanceId"] for x in inp["controllers"] if x["definitionId"] == "C41"} & set(fired):
                        good.append(c["id"])
                elif inp["modifierId"] == "B29" and fired:
                    good.append(c["id"])
            if not good:
                problems.append(f"{card}: no {kind} case")
    return problems


def v115_card_counts(cfg, cases, infos):
    """Provenance: for each changed or new card, the cases that hold it, where it triggers (really / through a mimic / under
    B29), where disabling it changes the score, and the tagged hit / miss / edge cases."""
    out = {}
    for card in V115_CARDS:
        row = Counter()
        for c, info in zip(cases, infos):
            inp = c["input"]
            if not any(x["definitionId"] == card for x in inp["controllers"]):
                continue
            kind = {x["instanceId"]: x["definitionId"] for x in inp["controllers"]}
            fired = [e for e in info["triggered"] if info["kinds"][e] == card]
            row["cases"] += 1
            row["newCases"] += 1 if c["source"] == "new" else 0
            row["carriedCases"] += 0 if c["source"] == "new" else 1
            row["triggered"] += 1 if fired else 0
            row["mimicTriggered"] += 1 if any(kind[e] == "C41" for e in fired) else 0
            row["triggeredUnderB29"] += 1 if fired and inp["modifierId"] == "B29" else 0
            row["changesScore"] += 1 if score(without_card(inp, card), cfg)[0]["score"] != c["expected"]["score"] else 0
        out[card] = {k: row[k] for k in ("cases", "newCases", "carriedCases", "triggered", "mimicTriggered", "triggeredUnderB29", "changesScore")}
        for kind in ("hit", "miss", "edge"):
            out[card][kind] = [c["id"] for c in cases if c["source"] == "new" and f"{card}:{kind}" in c["tags"]]
    return out


def v113_effect_counts(cfg, cases, infos):
    """Provenance: for each p1.1.3 card change, the cases that hold the card, where it triggers (really / through a mimic /
    under B29), and where disabling it changes the score."""
    out = {}
    for card in V113_EFFECTS:
        row = Counter()
        for c, info in zip(cases, infos):
            inp = c["input"]
            if not any(x["definitionId"] == card for x in inp["controllers"]):
                continue
            kind = {x["instanceId"]: x["definitionId"] for x in inp["controllers"]}
            fired = [e for e in info["triggered"] if info["kinds"][e] == card]
            row["cases"] += 1
            row["triggered"] += 1 if fired else 0
            row["mimicTriggered"] += 1 if any(kind[e] == "C41" for e in fired) else 0
            row["triggeredUnderB29"] += 1 if fired and inp["modifierId"] == "B29" else 0
            row["changesScore"] += 1 if score(without_card(inp, card), cfg)[0]["score"] != c["expected"]["score"] else 0
        out[card] = {k: row[k] for k in ("cases", "triggered", "mimicTriggered", "triggeredUnderB29", "changesScore")}
    return out


def c69_tag_problems(cfg, cases, infos):
    """Every C69 consumer tag has a case (carried p1.1.3 inputs keep the tags in derivedFrom.v114Tags), and every tagged case
    is a formal (non-debug) case that still shows what the tag says under p1.1.5: the number of real C69 and how many
    trigger, a red group of at least minRedGroup (hit / disabled) or of exactly minRedGroup - 1 (miss), the disabled list
    (only the C69 of a disabled case, empty otherwise), each red member retriggered `retriggers` times per triggering C69
    source, and for mimic_hit a C41 directly left of a real C69 (bindings null) whose copy triggers."""
    p = next(c for c in cfg["controllers"] if c["id"] == "C69")["parameters"]
    problems = []
    for tag, (reals, fire, reaches) in C69_CONSUMER_TAGS.items():
        tagged = [(c, info) for c, info in zip(cases, infos) if tag in all_tags(c)]
        if not tagged:
            problems.append(f"{tag}: no case")
        for c, info in tagged:
            inp, exp = c["input"], c["expected"]
            order = [x["instanceId"] for x in inp["controllers"]]
            kind = {x["instanceId"]: x["definitionId"] for x in inp["controllers"]}
            fired = set(info["triggered"])
            real = [i for i in order if kind[i] == "C69"]
            mimics = [i for i in order if kind[i] == "C41"]
            sources = [e for e in info["triggered"] if info["kinds"][e] == "C69"]
            red = exp["redCount"]
            ok = (not inp["debug"] and len(real) == reals and sum(1 for i in real if i in fired) == fire
                  and (red >= p["minRedGroup"] if reaches else red == p["minRedGroup"] - 1)
                  and all(exp["pipRetriggers"][i] == p["retriggers"] * len(sources) for i in exp["redMemberIndices"]))
            ok = ok and (set(inp["disabledControllerIds"]) == set(real) if tag == "C69:disabled" else not inp["disabledControllerIds"])
            if tag == "C69:mimic_hit":
                ok = ok and inp["bindings"] is None and any(
                    order.index(m) + 1 < len(order) and kind[order[order.index(m) + 1]] == "C69" and m in sources for m in mimics)
            else:
                ok = ok and not mimics
            if not ok:
                problems.append(f"{tag}: {c['id']} does not show what the tag says")
    return problems


def v112_interaction_problems(cfg, cases, infos):
    """The p1.1.2 scoring effects keep an effective case, a zero / not-triggered case, a same-name stacking and a mimic
    case among the carried p1.1.2 cases (their p1.1.2 tags), re-checked under p1.1.5."""
    problems = []
    for effect in V112_SCORING_EFFECTS:
        for kind in V112_INTERACTIONS:
            tagged = [(c, i) for c, i in zip(cases, infos) if f"{effect}:{kind}" in v112_tags_of(c)]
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


def family_mismatches(cases, infos):
    """Carried inputs labelled with a card and a family (V111 M-cases: hit / two_hit / three_hit / mimic_hit / miss /
    disabled) whose label no longer describes the p1.1.5 result. Reported in the provenance, not an error: the input is
    kept and scored under p1.1.5; a consumer that picks cases by family must re-read them."""
    out = []
    for c, info in zip(cases, infos):
        if c["source"] == "new" or "family" not in c or "cardId" not in c:
            continue
        card, family = c["cardId"], c["family"]
        inp = c["input"]
        kind = {x["instanceId"]: x["definitionId"] for x in inp["controllers"]}
        real = [i for i, d in kind.items() if d == card]
        fired = set(info["triggered"])
        real_fired = sum(1 for i in real if i in fired)
        mimic_fired = any(kind[e] == "C41" and info["kinds"][e] == card for e in fired)
        off = set(inp["disabledControllerIds"])
        ok = {"hit": real_fired >= 1, "two_hit": real_fired >= 2, "three_hit": real_fired >= 3, "mimic_hit": mimic_fired and real_fired >= 1,
              "miss": bool(real) and real_fired == 0 and not (set(real) & off),
              "disabled": bool(real) and set(real) <= off}.get(family, True)
        if not ok:
            out.append({"id": c["id"], "cardId": card, "family": family, "realTriggered": real_fired, "mimicTriggered": mimic_fired,
                        "reason": "p1.1.5 规则下该卡的触发情况与 family 标签不符（输入保留，按 p1.1.5 计分）"})
    return out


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
    problems += v112_interaction_problems(cfg, cases, infos)
    problems += v113_interaction_problems(cfg, cases, infos)
    problems += c69_tag_problems(cfg, cases, infos)
    problems += v115_card_problems(cfg, cases, infos)
    problems += debuff_problems(cfg, cases)
    new_tags = Counter(t for c in cases if c["source"] == "new" for t in c["tags"])
    problems += [f"RULES_DELTA v115 / W4 brief item without a new scoring case: {t}" for t in V115_SPEC_TAGS if not new_tags[t]]
    carried_tags = Counter(t for c in cases for t in all_tags(c))
    problems += [f"p1.1.3 coverage item no longer carried: {t}" for t in SPEC11_SCORING_TAGS if not carried_tags[t]]
    old_tags = Counter(t for c in cases for t in v112_tags_of(c))
    problems += [f"p1.1.2 coverage item no longer carried: {t}" for t in V112_SPEC9_TAGS if not old_tags[t]]
    for name, wanted in REQUIRED_FUNCTION_TAGS.items():
        have = Counter(t for e in built["functions"][name] for t in e["tags"])
        problems += [f"{name}: no vector for {t}" for t in wanted if not have[t]]
    have = Counter(t for e in built["unlock"] for t in e["tags"])
    problems += [f"unlock: no vector for {t}" for t in REQUIRED_UNLOCK_TAGS if not have[t]]
    pairs = [(e["input"]["cycle"], e["input"]["seed"]) for e in built["shelf"]]
    if sorted(pairs) != sorted((c, s) for c in SHELF_CYCLES for s in SHELF_SEEDS): problems.append(f"shelf vectors {pairs}")
    return {"cards": table, "effects": effects}, problems


# Numbers quoted in the rules text the configuration must agree with (v115 §2, §4, §5, §8.2, §9; v113 §6, §9; v112 §3, §7.2;
# v111 §12.3). activeContentCount: 153 cards + 13 items + 11 services + 10 die upgrades = 187.
SPEC_TOP = {"configVersion": CONFIG_VERSION, "saveSchemaVersion": 11, "maxHandLevel": 12, "maxColorLevel": 12, "goldAdd100": 50,
            "glassContributionMultiplier": 3, "glassBreakPercent": 15, "maxFaceWeight": 5, "bonusPerUnusedRoll": 3,
            "initialDiceCount": 5, "maxPermanentDice": 8, "initialSubmitCapacity": 5, "maxSubmitCapacity": 8, "activeContentCount": 187,
            "removedUpgradeIds": ["U07"], "minStraightLength": 5}
# id -> (rarity, price, unique): v113 §6 tables, v115 §5 the three new cards (C159 unique, O-01: C82 C86 C149 C74 are not).
SPEC_CARDS = {
    "C157": ("rare", 7, True), "C158": ("rare", 6, True), "C151": ("rare", 6, True), "C47": ("rare", 7, True), "C100": ("rare", 6, True),
    "C142": ("rare", 6, True), "C124": ("rare", 6, False), "C05": ("uncommon", 4, False), "C12": ("uncommon", 4, False),
    "C73": ("uncommon", 5, False), "C114": ("uncommon", 4, False), "C155": ("uncommon", 5, True),
    "C159": ("rare", 7, True), "C160": ("uncommon", 5, False), "C161": ("uncommon", 5, False),
    "C82": ("uncommon", 5, False), "C86": ("uncommon", 5, False), "C149": ("uncommon", 4, False), "C74": ("uncommon", 5, False),
}
SPEC_TRIGGERS = {"C157": "ScoreMultiply", "C158": "ScoreMultiply", "C159": "ScoreMultiply", "C160": "BaseAdd", "C161": "GrowthAdditive",
                 "C06": "BaseAdd"}
# v111 §9.3 (19 cards) + v113 §6.5 (C157, C158, C142, C151, C47) + v115 §4.2 / §5 (C159).
SPEC_UNIQUE = ordered(ids("C02 C09 C31 C33 C41 C42 C53 C54 C58 C71 C87 C89 C100 C101 C103 C125 C130 C138 C155") | ids("C157 C158 C142 C151 C47")
                      | ids("C159"))
# Cards whose whole parameter set the rules text fixes (no left-over key of an older version).
SPEC_EXACT_PARAMS = ("C142", "C157", "C158", "C64", "C65", "C69", "C103", "C159", "C160", "C161", "C11", "C83", "C81", "C84", "C85",
                     "C82", "C149", "C06", "C148", "C147", "C137", "C106", "C135", "C109", "C20", "C29")
# p1.1.4 rarity counts 29 / 90 / 31; C159 rare, C160 and C161 uncommon (v115 §5): 29 / 92 / 32.
SPEC_RARITY_COUNTS = (29, 92, 32)
# UPDATE_PROPOSAL v113 §1.2 (the requirePermanentDice the §3 rule reads); v115 §2.3 scatter 0.
SPEC_REQUIRE_PERMANENT = {"pair": 0, "two_pair": 0, "trips": 0, "full_house": 0, "three_pair": 6, "quads": 0, "two_trips": 6, "five_kind": 0,
                          "four_pair": 8, "six_kind": 6, "seven_kind": 7, "eight_kind": 8, "straight": 0, "scatter": 0}
# v115 §2.3 (baseMult100, incrementPerLevel100); quads and the five-of-a-kind rows "不变" (their p1.1.4 values).
SPEC_HANDS = {"pair": (250, 100), "two_pair": (400, 200), "trips": (500, 150), "full_house": (600, 350), "three_pair": (700, 450),
              "two_trips": (1000, 600), "straight": (1000, 600), "four_pair": (1400, 900), "scatter": (100, 200),
              "quads": (800, 250), "five_kind": (1200, 400), "six_kind": (1800, 600), "seven_kind": (2700, 900), "eight_kind": (4000, 1200)}
SPEC_SCATTER = {"id": "scatter", "displayName": "散点", "baseMult100": 100, "incrementPerLevel100": 200, "baseUpgradePrice": 2, "maxLevel": 12,
                "structuralPriority": 0, "minSubmittedDice": 1, "requirePermanentDice": 0}
# v115 §2.2.
SPEC_COLORS = {"all_blue": (100, 100), "all_red": (150, 150)}
# Loot weights stay (v113 A01); L5 gives two picks (§7).
SPEC_LOOT = {"L1": (30, 1), "L2": (20, 1), "L3": (20, 1), "L4": (10, 3), "L5": (10, 2), "L6": (10, 3)}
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
    "C100": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 4}, "C101": {"scoreMultiplier100": 300, "submissionsDelta": -1},
    "C157": {"scoreMultiplier100": 200, "perMissingDie100": 100, "maxScoreMultiplier100": 500},
    "C64": {"retriggers": 2, "index": 0}, "C69": {"retriggers": 2, "minRedGroup": 3},
    "C21": {"capacityDelta": 1}, "C22": {"capacityDelta": 2},
    "C130": {"scoreMultiplier100": 300}, "C138": {"scoreMultiplier100": 250, "goldCost": 2},
    "C30": {"additiveBonus100": 250, "minSamePip": 3}, "C32": {"additiveBonus100": 300}, "C46": {"additiveBonus100": 200},
    "C47": {"additivePerController100": 60, "multiplierPerController100": 105},
    "C49": {"additivePerFive100": 150, "noFiveMultiplier100": 50}, "C63": {"additivePerPermanentDie100": 50},
    "C88": {"additiveBonus100": 600, "minDice": 4},
    "C141": {"initialAdditive100": 400, "decayPerClear100": 100, "expireGrowth": 4},
    "C151": {"additivePerEmptyOrdinarySlot100": 125, "multiplierPerEmptyOrdinarySlot100": 125},
    "C10": {"pip": 1, "perDieAdd": 15}, "C13": {"oddPerDieAdd": 8}, "C17": {"pips": [1, 2, 3], "perDieAdd": 9},
    "C27": {"baseAddPerDistinctPairedPip": 20}, "C39": {"effectiveColor": "blue", "perDieAdd": 9}, "C44": {"baseAddPerFrozenGold": 2},
    "C48": {"baseAddPerEmptySubmitSlot": 15}, "C50": {"baseAdd": 30}, "C70": {"baseAddPerPoolDie": 9}, "C72": {"poolPipSumMultiplier": 3},
    "C76": {"baseAddPerExtraRoll": 15}, "C93": {"dieContributionMultiplier": 3},
    "C107": {"perDieAdd": 20}, "C108": {"baseAddPerPip": 6, "index": 0},
    "C43": {"levelAddPerSource": 1},
    "C143": {"retriggers": 2, "requiredDice": 2}, "C19": {"minOneAdd100": 250, "minTwoAdd100": 150}, "C91": {"minDice": 3, "additiveBonus100": 250},
    "C125": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 20},
    "C155": {"minFours": 4, "minOnes": 2, "scoreMultiplier100": 200, "enhancedScoreMultiplier100": 400},
    "C51": {"growthKind": "additive", "growthStart": 100, "growthEvent": 80}, "C54": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 10},
    "C55": {"growthKind": "base", "growthStart": 12, "growthEvent": 3}, "C56": {"growthKind": "additive", "growthStart": 100, "growthEvent": 40},
    "C57": {"growthKind": "additive", "growthStart": 100, "growthEvent": 80, "minRedGroup": 3}, "C58": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 15},
    "C59": {"growthKind": "base", "growthStart": 12, "growthEvent": 3}, "C61": {"growthKind": "additive", "growthStart": 100, "growthEvent": 50},
    "C62": {"growthKind": "base", "growthStart": 12, "growthEvent": 1},
    "C129": {"growthKind": "additive", "growthStart": 100, "growthEvent": 250}, "C132": {"growthKind": "additive", "growthStart": 100, "growthEvent": 250},
    "C134": {"growthKind": "additive", "growthStart": 100, "growthEvent": 40},
    "C119": {"facesPerDie": 2}, "C122": {"pip": 5}, "C123": {"pips": [2, 3], "lowPipDelta": 1, "highPipDelta": -2, "highPipFloor": 3},
    "C124": {"delta": 2}, "C126": {"delta": 2}, "C127": {"minDice": 2, "sourceIndex": 0}, "C154": {"freeUnlocksPerHand": 1},
    # ---- RULES_DELTA v115 §4.1 A group (growthStart / growthEvent; deleted keys in SPEC_DELETED) ----
    "C11": {"minPairKinds": 2, "growthStart": 400, "growthEvent": 100}, "C83": {"growthStart": 2000, "growthEvent": 150},
    "C81": {"growthStart": 500, "growthEvent": 100}, "C84": {"minSamePip": 2, "growthStart": 300, "growthEvent": 50},
    "C85": {"minSamePip": 3, "growthStart": 400, "growthEvent": 50},
    # §4.2 B group
    "C82": {"handIds": ["full_house"], "scoreMultiplier100": 400}, "C86": {"minPairKinds": 2}, "C149": {"requiredDice": 1, "scoreMultiplier100": 300},
    "C103": {"maxOwnedPermanentDice": 4, "strictMaxOwnedPermanentDice": 3, "scoreMultiplier100": 300, "strictScoreMultiplier100": 500,
             "looseMaxOwnedPermanentDice": 5, "looseScoreMultiplier100": 150},
    "C158": {"echoMultiplier100": 112}, "C142": {"scoreMultiplier100": 200, "retriggers": 1}, "C74": {"additiveBonus100": 400, "scoreMultiplier100": 150},
    # §4.3 C group
    "C08": {"growthStart": 200, "growthEvent": 30}, "C14": {"growthStart": 400, "growthEvent": 20}, "C144": {"growthStart": 400, "growthEvent": 20},
    "C40": {"growthStart": 450, "growthEvent": 30}, "C28": {"minDistinctPairs": 2, "growthStart": 400, "growthEvent": 30},
    "C153": {"submissionOrdinal": 0, "growthStart": 700, "growthEvent": 50}, "C102": {"growthStart": 900, "growthEvent": 50},
    "C156": {"targetDivisor": 2, "growthStart": 700, "growthEvent": 30}, "C75": {"maxRollsUsed": 1, "growthStart": 700, "growthEvent": 30},
    "C77": {"growthStart": 400, "growthEvent": 20}, "C18": {"growthStart": 500, "growthEvent": 50},
    "C148": {"additivePerUnusedRoll100": 100, "growthStart": 0, "growthEvent": 10},
    # §4.4 D group
    "C150": {"additivePerPreviousSubmit100": 300}, "C139": {"goldPerStep": 10, "additivePerGoldStep100": 100},
    "C152": {"additivePerCommon100": 120, "rarity": "common"}, "C104": {"additiveBonus100": 700, "minDice": 3}, "C105": {"additiveBonus100": 500},
    "C06": {"baseAddPerDistinctPip": 12}, "C147": {"additivePerPoolDie100": 120, "retriggersPerPoolDie": 1, "maxRetriggers": 3},
    "C137": {"additivePerMatch100": 200, "retriggers": 1}, "C106": {"additiveBonus100": 400, "minDice": 3, "retriggers": 1},
    "C135": {"baseAddPerItem": 25, "growthStart": 0, "growthEvent": 5},
    "C34": {"probabilityPointsPerSource": 25, "perDieAdd": 5, "targetPips": [4, 5, 6]},
    "C35": {"probabilityPointsPerSource": 25, "perDieAdd": 5, "targetPips": [1, 2, 3]},
    # §4.5 E group
    "C92": {"perDieAdd": 15, "retriggers": 1}, "C80": {"pairSum": 7, "baseAddPerPair": 30, "retriggers": 1},
    "C109": {"retriggers": 2, "minDice": 1, "evenRetriggers": 1},
    "C20": {"lastActualCapacitySlotPip": 6, "requireFullCapacity": False, "perDieAdd": 30, "retriggers": 1},
    "C66": {"pips": [1, 2, 3], "retriggers": 1}, "C67": {"pips": [2, 4, 6], "retriggers": 1},
    "C65": {"retriggers": 3, "requireFullCapacity": False}, "C68": {"retriggers": 1, "alsoFirstSubmission": True},
    "C03": {"index": 0, "retriggers": 1}, "C29": {"minimumStraightLength": 2, "lengthReductionPerSource": 1, "idempotent": False},
    # §4.6 F group
    "C24": {"redGroupKeyFrom": 1, "redGroupKeyTo": 4, "perDieAdd": 10},
    "C36": {"minDice": 2, "requireEmptySlot": False, "indices": [0, 1, 2], "delta": 1},
    "C37": {"minDice": 2, "requireEmptySlot": False, "indices": [0, 1, 2], "delta": -1},
    "C60": {"growthKind": "additive", "growthStart": 100, "growthEvent": 50, "cardChangeEvent": 30},
    # §5 new cards
    "C159": {"baseMultiplier100": 150, "perExtraPip100": 200}, "C160": {"baseAddPerRetrigger": 25}, "C161": {"growthStart": 100, "growthEvent": 25},
}
# v115 §4: keys the rules text deletes.
SPEC_DELETED = dict({"C11": ("requiredCounts", "additiveBonus100"), "C81": ("additiveBonus100",), "C83": ("additiveBonus100",),
                     "C84": ("handMultAdd100",), "C85": ("handMultAdd100",), "C82": ("additiveBonus100",), "C86": ("handIds", "additiveBonus100"),
                     "C149": ("additiveBonus100",), "C06": ("minDistinct", "additiveBonus100")},
                    **{c: ("additiveBonus100",) for c in "C08 C14 C144 C40 C28 C153 C102 C156 C75 C77 C18".split()})
CULTIVATION = ids("C07 C15 C26 C36 C37 C38 C115 C117 C118 C119 C120 C121 C122 C123 C124 C126 C127")


def tier_for(min_cycle, max_cycle):
    """§2: window start 1 -> 1, 2-3 -> 2, 4-7 -> 3, final -> 4."""
    if min_cycle == 8 and max_cycle == 8:
        return 4
    return 1 if min_cycle == 1 else 2 if min_cycle <= 3 else 3


def difficulty_problems(cfg):
    """RULES_DELTA v115 §8.2: D1-D5 in order; per tier 24 targets, positive even canonical decimal strings; a risk stage's
    target x 1.5 whole; every boss stage target x every TargetPercent / 100 an even integer; each stage 1.10-2.80 times
    the previous; per stage not falling with the tier; stages[] without target fields."""
    problems = []
    tiers = cfg.get("difficulties")
    stages = cfg["stages"]
    if not isinstance(tiers, list) or [d.get("id") for d in tiers] != ["D1", "D2", "D3", "D4", "D5"]:
        return [f"difficulties ids {[d.get('id') for d in tiers or []]}, rules text D1-D5 in order"]
    if len(stages) != 24: problems.append(f"{len(stages)} stages")
    for s in stages:
        if {"normalTarget", "riskTarget"} & set(s): problems.append(f"{s['stageId']} still carries a target field")
    percents = sorted({m["amount"] for m in cfg["bossModifiers"] if "TargetPercent" in m["effects"]})
    for d in tiers:
        texts = d.get("normalTargets", [])
        if not (isinstance(d.get("displayName"), str) and d["displayName"].strip() and isinstance(d.get("shortText"), str) and d["shortText"].strip()):
            problems.append(f"{d['id']} displayName / shortText")
        if len(texts) != len(stages):
            problems.append(f"{d['id']}: {len(texts)} targets")
            continue
        if not all(isinstance(t, str) and t.isdigit() and t[0] != "0" for t in texts):
            problems.append(f"{d['id']}: targets must be positive canonical decimal strings")
            continue
        values = [int(t) for t in texts]
        for i, (s, t) in enumerate(zip(stages, values)):
            if t % 2: problems.append(f"{d['id']} {s['stageId']} target {t} is odd")
            if s["riskEnabled"] and (t * 3) % 2: problems.append(f"{d['id']} {s['stageId']} risk target {t} x 1.5 is not whole")
            if s["stageKind"] == "boss":
                for p in percents:
                    if (t * p) % 100 or ((t * p) // 100) % 2: problems.append(f"{d['id']} {s['stageId']} target {t} x {p}% is not an even integer")
            if i and not Fraction(110, 100) <= Fraction(t, values[i - 1]) <= Fraction(280, 100):
                problems.append(f"{d['id']} {s['stageId']}: {t} is {float(Fraction(t, values[i - 1])):.3f} times the previous stage")
    for i, s in enumerate(stages):
        column = [int(d["normalTargets"][i]) for d in tiers if len(d.get("normalTargets", [])) == len(stages)]
        if column != sorted(column): problems.append(f"{s['stageId']}: targets fall with the tier {column}")
    return problems


def check_config(cfg):
    """The configuration contract this reference relies on (RULES_DELTA v115 §2, §4, §5, §8.2, §9; v113 §9, v112 §7.2,
    v111 §12.3). Stops before any vector is built."""
    require(cfg.get("configVersion") == CONFIG_VERSION, f"P0Config.json is {cfg.get('configVersion')!r}, not {CONFIG_VERSION}; stop and report")
    problems = [f"{key}: config {cfg.get(key)!r}, rules text {value!r}" for key, value in SPEC_TOP.items() if cfg.get(key) != value]
    definitions = {c["id"]: c for c in cfg["controllers"]}
    for card, params in SPEC_PARAMS.items():
        for key, value in params.items():
            actual = definitions.get(card, {}).get("parameters", {}).get(key)
            if actual != value or type(actual) is not type(value):
                problems.append(f"{card}.{key}: config {actual!r}, rules text {value!r}")
    for card in SPEC_EXACT_PARAMS:
        if definitions.get(card, {}).get("parameters") != SPEC_PARAMS[card]:
            problems.append(f"{card} parameters {definitions.get(card, {}).get('parameters')!r}, rules text {SPEC_PARAMS[card]!r}")
    for card, keys in SPEC_DELETED.items():
        left = [k for k in keys if k in definitions.get(card, {}).get("parameters", {})]
        if left: problems.append(f"{card} still has {left} (RULES_DELTA v115 §4 deletes them)")
    p86 = definitions.get("C86", {}).get("parameters", {})
    if Fraction(p86.get("stepNumerator", 0), p86.get("stepDenominator", 1)) != 2: problems.append("C86 step is not x2 (§4.2)")

    # v115 §5 / §9: 153 cards, C159-C161 new; rarities, prices, triggers and the unique list.
    order = [c["id"] for c in cfg["controllers"]]
    if len(order) != 153 or len(set(order)) != 153: problems.append(f"{len(order)} cards, rules text 153")
    removed_cards = cfg.get("removedControllerIds", [])
    if set(removed_cards) != REMOVED or len(removed_cards) != len(REMOVED): problems.append(f"removedControllerIds {removed_cards!r}")
    if set(order) & REMOVED: problems.append("retired cards are still defined")
    if not set(V115_NEW) <= set(order): problems.append("C159 / C160 / C161 are missing")
    if order != ordered(order): problems.append("cards are not in id order")
    for card, (rarity, price, unique) in SPEC_CARDS.items():
        d = definitions.get(card, {})
        if (d.get("rarity"), d.get("buyPrice")) != (rarity, price): problems.append(f"{card} {d.get('rarity')} {d.get('buyPrice')}, rules text {rarity} {price}")
        if (card in cfg["shop"]["uniqueControllerIds"]) != unique: problems.append(f"{card} unique flag, rules text {unique}")
    for card, trigger in SPEC_TRIGGERS.items():
        if definitions.get(card, {}).get("trigger") != trigger: problems.append(f"{card} trigger {definitions.get(card, {}).get('trigger')}, rules text {trigger}")
    if cfg["shop"]["uniqueControllerIds"] != SPEC_UNIQUE: problems.append(f"shop.uniqueControllerIds {cfg['shop']['uniqueControllerIds']}, rules text {SPEC_UNIQUE}")
    weights = {"common": 6, "uncommon": 4, "rare": 2}  # "出现权重随稀有度" (v113 §6.4)
    if cfg["shop"].get("controllerWeights") != weights: problems.append(f"shop.controllerWeights {cfg['shop'].get('controllerWeights')}")
    wrong_weight = [c for c, d in definitions.items() if d["offerWeight"] != weights.get(d["rarity"])]
    if wrong_weight: problems.append(f"offerWeight does not follow the rarity: {wrong_weight}")
    rarities = Counter(d["rarity"] for d in definitions.values())
    if (rarities["common"], rarities["uncommon"], rarities["rare"]) != SPEC_RARITY_COUNTS: problems.append(f"rarity counts {dict(rarities)}")
    non_submit = cfg["enchantRules"]["nonSubmitControllerIds"]
    if set(non_submit) & REMOVED: problems.append("retired cards in nonSubmitControllerIds")
    wrong_eligible = [c for c, d in definitions.items() if d["scoreEnchantEligible"] == (c in non_submit)]
    if wrong_eligible: problems.append(f"scoreEnchantEligible disagrees with nonSubmitControllerIds: {wrong_eligible}")
    # v113 §5 / §9: U07 removed everywhere; §4 two new-die offers every shop; §7 / A01 the loot table.
    upgrades = [u["id"] for u in cfg["diceUpgrades"]]
    if upgrades != [f"U{i:02d}" for i in range(1, 12) if i != 7]: problems.append(f"diceUpgrades {upgrades}")
    if "U07" in definitions["C115"]["parameters"].get("upgradeIds", []): problems.append("C115 draws U07")
    if cfg["presentation"]["contentIconCount"] != 187 or cfg["activeContentCount"] != len(order) + len(cfg["consumables"]) + len(cfg["services"]) + len(upgrades):
        problems.append("activeContentCount / contentIconCount")
    if cfg["presentation"].get("handbookHandRows") != 14: problems.append(f"presentation.handbookHandRows {cfg['presentation'].get('handbookHandRows')}, rules text 14")
    if cfg["shop"].get("newDiceOffers") != 2: problems.append("shop.newDiceOffers")
    loot = {k["id"]: (k["weight"], k["picks"]) for k in cfg["lootKinds"]}
    if loot != SPEC_LOOT: problems.append(f"lootKinds {loot}, rules text {SPEC_LOOT}")
    # v115 §2.3 the hand table (14 rows, scatter last), §2.2 the colours; v113 §3 maxima and permanent dice.
    hand_rows = cfg["handDefinitions"]
    for h in hand_rows:
        if h.get("maxLevel") != 12 or h.get("requirePermanentDice") != SPEC_REQUIRE_PERMANENT.get(h["id"]):
            problems.append(f"{h['id']} maxLevel {h.get('maxLevel')} requirePermanentDice {h.get('requirePermanentDice')}")
        if (h.get("baseMult100"), h.get("incrementPerLevel100")) != SPEC_HANDS.get(h["id"]):
            problems.append(f"{h['id']} {h.get('baseMult100')} / {h.get('incrementPerLevel100')}, rules text {SPEC_HANDS.get(h['id'])}")
    if [h["id"] for h in hand_rows].count("scatter") != 1 or hand_rows[-1]["id"] != "scatter": problems.append("scatter is not the last hand row")
    if len(hand_rows) != 14 or {h["id"] for h in hand_rows} != set(SPEC_REQUIRE_PERMANENT): problems.append("hand definitions (14 with scatter)")
    scatter_row = next((h for h in hand_rows if h["id"] == "scatter"), {})
    if {k: scatter_row.get(k) for k in SPEC_SCATTER} != SPEC_SCATTER: problems.append(f"scatter row {scatter_row}, rules text {SPEC_SCATTER}")
    if any(c.get("maxLevel") != 12 for c in cfg["colorDefinitions"]): problems.append("colour maxLevel")
    colors = {c["id"]: (c.get("baseAdd100"), c.get("addPerLevel100")) for c in cfg["colorDefinitions"]}
    if colors != SPEC_COLORS: problems.append(f"colour terms {colors}, rules text {SPEC_COLORS}")
    # v111 §9.1 shelf numbers, which the shelf procedure copies from the text.
    enchant_weights = {e["id"]: e["weight"] for e in cfg["enchantments"]}
    if {e: enchant_weights.get(e) for e in ENCHANT_ORDER} != ENCHANT_WEIGHTS_SCORING: problems.append(f"enchantment weights {enchant_weights}")
    special = cfg["enchantRules"]["nonSubmitDrawWeights"]
    if {e: special.get(e, 0) for e in ENCHANT_ORDER} != ENCHANT_WEIGHTS_NON_SUBMIT: problems.append(f"nonSubmitDrawWeights {special}")
    if cfg["enchantRules"]["rawDrawOrder"] != ["none", *ENCHANT_ORDER]: problems.append("rawDrawOrder")
    if tuple(cfg["enchantRules"]["shopChanceByCyclePercent"]) != ENCHANT_PERCENT_BY_CYCLE: problems.append("shopChanceByCyclePercent")
    if cfg["shop"]["firstControllerGuaranteeMaxBasePrice"] != CHEAP_FIRST_OFFER_MAX_PRICE or cfg["shop"]["initialControllerOffers"] != 4:
        problems.append("shelf guarantee / size")
    if (cfg["rng"]["shopSeedXor"], cfg["rng"]["zeroSeedReplacement"]) != (0xC8013EA4, 0x9E3779B9): problems.append("shop stream constants")
    if [r["factor100"] for r in cfg["redRewards"]] != [100, 100, 100, 200, 300, 450, 600, 800, 1100]: problems.append("red group table")
    rules = cfg["enchantRules"]
    if (rules.get("baseAdd"), rules.get("scoreAdd100")) != (15, 150): problems.append("enchantment numbers")
    if cfg["growthCatchupPerCycle"] != {"additive": 50, "base": 6, "multiplier": 10}: problems.append("growthCatchupPerCycle")
    # Card inventories. C34 / C35 score at submission now (§4.4) but stay in nonSubmitControllerIds (G-03).
    if not {"C34", "C35"} <= set(non_submit): problems.append("C34 / C35 left nonSubmitControllerIds (G-03 reading needs a look)")
    if (set(definitions) - set(non_submit)) | {"C34", "C35"} != SCORING: problems.append(
        f"scoring card inventory: {sorted((set(definitions) - set(non_submit)) ^ (SCORING - {'C34', 'C35'}))}")
    if {c for c, d in definitions.items() if "growthKind" in d["parameters"]} != GROWTH: problems.append("growth card inventory (p1.1.4 categories)")
    if {c for c, d in definitions.items() if "growthStart" in d["parameters"]} != GROWTH | NEW_GROWTH: problems.append(
        f"growth card inventory (§6.1): {sorted({c for c, d in definitions.items() if 'growthStart' in d['parameters']} ^ (GROWTH | NEW_GROWTH))}")
    if {c for c, d in definitions.items() if d["isCultivation"]} != CULTIVATION: problems.append("cultivation card inventory")

    # v112 §7.2 boss modifiers (unchanged in p1.1.5, v115 §1).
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
        for field in ("displayName", "description", "shortText", "hint"):
            if not (isinstance(m.get(field), str) and m[field].strip()): problems.append(f"{m['id']} {field} is empty")
        if not isinstance(m.get("details"), str): problems.append(f"{m['id']} details is not a string")
    regular = [m for m in mods if m["maxCycle"] <= 7]
    finals = [m for m in mods if m["minCycle"] == 8]
    if len(regular) < 8 or len(finals) < 2: problems.append("at least 8 regular and 2 final modifiers")
    for cycle in range(1, 8):
        if sum(1 for m in regular if m["minCycle"] <= cycle <= m["maxCycle"]) < 3: problems.append(f"cycle {cycle} has fewer than 3 basic candidates")
    # v115 §8.2 difficulties (the only home of the stage targets).
    problems += difficulty_problems(cfg)
    require(not problems, "configuration disagrees with the rules text:\n  " + "\n  ".join(problems))


def check_spec_examples(cfg):
    """Worked numbers of RULES_DELTA v115 (§3.1, §4.2, §4.3 / R-12, §5), UPDATE_PLAN §4.3 / §4.5 and the p1.1.5 card texts
    of the configuration, and those of v111-v113 that p1.1.5 keeps, recomputed from the rules alone (independent of
    build_new_cases). A difference is a spec error to report (G- row), never a reason to bend a vector."""
    std = [{"faceId": f["faceId"], "pip": f["pipValue"], "color": f["colorId"], "texture": f["texture"], "gold": f["isGold"]}
           for f in cfg["diceDefinition"]["faces"]]

    def snapshot(pips, card_ids, rolls_left=0, growth=(), modifier="", ordinal=0):
        dice_ = [{"dieId": f"D{k + 1:03d}", "faceId": f"F0{p}", "pip": p, "glass": False, "lifetime": LIFETIME_PERMANENT, "faces": copy.deepcopy(std)}
                 for k, p in enumerate(pips)]
        grown = dict(growth)
        cards_ = [{"instanceId": f"ctl_{k + 1:02d}", "definitionId": d, "enchantmentId": "none", "growth": grown.get(d, 0), "growthCatchup": 0,
                   "turnoverUnits2": 3, "activeColor": "", "starPip": 0} for k, d in enumerate(card_ids)]
        return {"dice": dice_, "pool": [], "capacity": max(5, len(pips)), "rollsRemaining": rolls_left, "rollsUsed": 3 - rolls_left,
                "submissionsRemainingBefore": 3 - ordinal, "permanentDiceCount": len(pips), "submissionOrdinal": ordinal, "wallet": 0,
                "redWave": False, "blueWave": False, "previousPrimary": "" if ordinal == 0 else "scatter", "controllers": cards_,
                "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "boss" if modifier else "normal", "modifierId": modifier,
                "disabledControllerIds": [], "stageHandsUsed": [], "inventoryCount": 0, "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0,
                "stageScoreBefore": "0", "stageTarget": "160", "bindings": None, "debug": False}

    def c159(pips, k):
        expected, _ = score(snapshot(pips, ["C29"] * k + ["C159"]), cfg)
        return [Fraction(int(f["numerator"]), int(f["denominator"])) for f in expected["multiplierFactors"] if f["abilityId"] == "C159"]

    def c148(rolls_left, growth, ordinal):
        expected, _ = score(snapshot([3, 3, 5, 4, 2], ["C148"], rolls_left, {"C148": growth}, ordinal=ordinal), cfg)
        entry = [e["amount100"] for e in expected["additiveEntries"] if e["abilityId"] == "C148"]
        return entry, [e["delta"] for e in expected["afterScorePlan"]["growthChanges"]]

    def echo(sealed_first):
        expected, info = score(snapshot([6, 6, 3, 2], ["C143", "C94", "C158"], modifier="B05" if sealed_first else ""), cfg)
        return info["echoCount"], [(f["numerator"], f["denominator"]) for f in expected["multiplierFactors"]]

    colors = {c["id"]: c for c in cfg["colorDefinitions"]}
    color_at = lambda cid, lv: colors[cid]["baseAdd100"] + colors[cid]["addPerLevel100"] * lv  # noqa: E731
    p86 = next(c for c in cfg["controllers"] if c["id"] == "C86")["parameters"]
    p103 = next(c for c in cfg["controllers"] if c["id"] == "C103")["parameters"]
    f157 = lambda p: Fraction(min(500, 200 + 100 * max(0, 5 - p)), 100)  # noqa: E731
    capacity = lambda cards, hand: hand_capacity(cfg, [{"instanceId": f"c{k}", "definitionId": d, "alive": True} for k, d in enumerate(cards)], {},  # noqa: E731
                                                  [], hand, "B25", 0, False)["capacity"]
    run = lambda n: list(range(1, n + 1))  # noqa: E731
    examples = [
        # v115 §3.1: Lreq = max(2, 5 - k).
        ("v115 §3.1 所需长度 k=0…4", [required_length(cfg, k) for k in range(5)], [5, 4, 3, 2, 2]),
        # v115 §5 C159 例: 没有简单顺子 5 连 ×1.5、6 连 ×3.5；一张 4 连 ×1.5、5 连 ×3.5、6 连 ×5.5.
        ("v115 §5 例 没有简单顺子 5 连、6 连", [c159(run(5), 0), c159(run(6), 0)], [[Fraction(3, 2)], [Fraction(7, 2)]]),
        ("v115 §5 例 一张简单顺子 4 连、5 连、6 连", [c159(run(4), 1), c159(run(5), 1), c159(run(6), 1)],
         [[Fraction(3, 2)], [Fraction(7, 2)], [Fraction(11, 2)]]),
        # UPDATE_PLAN §4.5: 两张 3 连 ×1.5 … 6 连 ×7.5.
        ("方案 §4.5 两张简单顺子 3 连、6 连", [c159(run(3), 2), c159(run(6), 2)], [[Fraction(3, 2)], [Fraction(15, 2)]]),
        # UPDATE_PLAN §4.7 #12 = RULES_DELTA R-12 / §4.3 C148: 剩 2 次 +2、成长 +0.2；剩 1 次 +1.2（成长 +0.1）.
        ("R-12 例 第一次剩 2 次", c148(2, 0, 0), ([200], [20])),
        ("R-12 例 第二次剩 1 次", c148(1, 20, 1), ([120], [10])),
        # UPDATE_PLAN §4.3: 全蓝 12 级 +13、全红 12 级 +19.5.
        ("方案 §4.3 全蓝 12 级 +13、全红 12 级 +19.5", [color_at("all_blue", 12), color_at("all_red", 12)], [1300, 1950]),
        # v115 §4.2 C86 = 配置文字: 两种 ×2、三种 ×4、四种 ×8.
        ("v115 §4.2 三三得九 ×2、×4、×8", [Fraction(p86["stepNumerator"], p86["stepDenominator"]) ** (k - 1) for k in (2, 3, 4)], [2, 4, 8]),
        # v115 §4.2 C103: ≤3 ×5, ≤4 ×3, ≤5 ×1.5.
        ("v115 §4.2 精兵简政三档", [p103["strictScoreMultiplier100"], p103["scoreMultiplier100"], p103["looseScoreMultiplier100"]], [500, 300, 150]),
        # 配置文字 C158 "8 次约 ×2.48"、C139 "40 金币时加成 +4"、C06 "5 种点数时基础分 +60".
        ("配置文字 回旋镖 8 次 ≈ ×2.48", round(float(Fraction(112, 100) ** 8), 2), 2.48),
        ("配置文字 富甲一方 40 金 +4", (40 // 10) * 100, 400),
        ("配置文字 数字多多 5 种 +60", 5 * 12, 60),
        # v113 §6.1 例 (n unchanged in p1.1.5; the factor is now 1.12 per repeat, v115 §4.2): n = 8; first 6 sealed: n = 5.
        ("v113 §6.1 例 n=8（p1.1.5 ×1.12）", echo(False), (8, [(str(28 ** 8), str(25 ** 8))])),
        ("v113 §6.1 例 封印后 n=5（p1.1.5 ×1.12）", echo(True), (5, [(str(28 ** 5), str(25 ** 5))])),
        ("v113 §2 例 第一手 5 格", capacity(("C22", "C31"), ["c0"]), 5),
        ("v113 §2 例 第二手 7 格", capacity(("C22", "C31"), ["c1"]), 7),
        ("v113 §6.1 宁缺毋滥 8/5/4/3/2/1 颗", [f157(p) for p in (8, 5, 4, 3, 2, 1)], [2, 2, 3, 4, 5, 5]),
        ("v113 §6.1 凡人 1.1^2 → 1.105（算法）", halve_factor(Fraction(11, 10) ** 2), Fraction(221, 200)),
        ("v111 §2 1200", final_score(20, 300, 200, 700, Fraction(5, 2), Fraction(1, 2))[0], 1200),
        ("v111 §2 ×2.75 减半", halve_hand_mult(275), 137),
        ("v111 §14 3060", final_score(17, 800, 300, 150, Fraction(2) * Fraction(3, 2))[0], 3060),
        ("§4.2 钱包 5 → 5、3、1", [roll_toll(u, True, 2, w)["walletAfter"] for u, w in ((0, 5), (1, 5), (2, 3))], [5, 3, 1]),
        ("§4.3 5 级 → 2，2 级 → 0", [level_after(5, 3), level_after(2, 3)], [2, 0]),
        ("§4.5 ×3、×2.5、×2.25、×0.5", [halve_factor(Fraction(3)), halve_factor(Fraction(5, 2)), halve_factor(Fraction(3, 2) ** 2), halve_factor(Fraction(1, 2))],
         [Fraction(2), Fraction(7, 4), Fraction(13, 8), Fraction(1, 2)]),
        ("§4.6 目标 1,000，三手 400、900、600：400、900、900", stage_chain(["400", "900", "600"], True), ["400", "900", "900"]),
        ("§4.7 (4+7+4)×3、20→10、15→7", [(4 + halve_add(15) + halve_add(9)) * 3, halve_add(20), halve_add(15)], [45, 10, 7]),
        ("§4.8 1、1、6、2", [flip_pip(x) for x in (1, 1, 6, 2)], [6, 6, 1, 5]),
        ("v112 §2 例 第 7 周期放宽到 d = 2", window_candidates(cfg, 7, "B02 B09 B06 B12 B30 B19".split())["candidates"], ["B11", "B24", "B25", "B28", "B29"]),
    ]
    bad = [f"{name}: {actual!r} != {wanted!r}" for name, actual, wanted in examples if actual != wanted]
    require(not bad, "rules text examples do not follow from the rules:\n  " + "\n  ".join(bad))
    return len(examples)


def render(header, cases, functions, shelf_vectors, unlock):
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
    lines.append('},\n"shelf":[')
    lines.extend(dump(e) + ("," if i + 1 < len(shelf_vectors) else "") for i, e in enumerate(shelf_vectors))
    lines.append('],\n"unlock":[')
    lines.extend(dump(e) + ("," if i + 1 < len(unlock) else "") for i, e in enumerate(unlock))
    lines.append("]}")
    return "\n".join(lines) + "\n"


def artifacts(cfg, built):
    cases, infos, excluded = built["cases"], built["infos"], built["excluded"]
    table, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    by_source = dict(Counter(c["source"] for c in cases))
    spec_sha = {rel(p): digest(p) for p in RULES + [CONFIG]}
    header = {"schema": SCHEMA, "configVersion": cfg["configVersion"], "inputSha256": spec_sha, "caseCount": len(cases), "casesBySource": by_source,
              "functionCounts": {k: len(v) for k, v in built["functions"].items()}, "shelfCount": len(built["shelf"]), "unlockCount": len(built["unlock"]),
              "fieldNotes": FIELD_NOTES, "openReadings": OPEN_READINGS, "openReadingsDoc": OPEN_READINGS_DOC}
    text = render(header, cases, built["functions"], built["shelf"], built["unlock"])
    carried = [c for c in cases if c["source"] == SOURCE_LABEL]
    by_v114_source = Counter(c["derivedFrom"]["v114Source"] for c in carried)
    excluded_by_source = Counter(e["v114Source"] for e in excluded)
    note_kinds = Counter(n.split("：")[0][:40] for c in carried for n in c["derivedFrom"]["notes"])
    by_modifier = Counter(c["input"]["modifierId"] or "(none)" for c in cases)
    inputs = [Path(__file__).resolve(), CONFIG, ROOT / "tools" / "v115_config.py", SOURCE, SHELF_PROCEDURE] + RULES
    new_tags = lambda t: [c["id"] for c in cases if c["source"] == "new" and t in c["tags"]]  # noqa: E731
    provenance = {
        "generator": rel(__file__), "schema": SCHEMA, "configVersion": cfg["configVersion"],
        "derived_from_production_code": False,
        "independence": "期望值只来自规格文本与配置数据；没有读取或运行 DicePrototype/Assets/Game/Core、UI、Runtime、Tests、Editor，tools/balance_sim/**，"
                        "artifacts/cache/v115/**，也没有读取 docs/specs/v115/TEST_CHANGES.md 或这些路径的 git 历史。GoldenScoresV114.json 只取输入"
                        "（以及 8 组货架字符串，只用来复核抄来的抽法），期望值没有读。货架抽法按 RULES_DELTA v111 §9.1、tools/v08_session_vectors.py 与 W3B2_NOTES §5。",
        "input_sha256": {rel(p): digest(p) for p in inputs},
        "golden": rel(GOLDEN), "golden_sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(),
        "cases": len(cases), "cases_by_source": by_source,
        "carried_inputs": {"file": rel(SOURCE), "inputs": built["seen"], "kept": len(carried), "excluded": len(excluded),
                           "kept_by_v114_source": dict(sorted(by_v114_source.items())), "excluded_by_v114_source": dict(sorted(excluded_by_source.items())),
                           "kept_with_formal_notes": sum(1 for c in carried if c["derivedFrom"]["notes"]), "formal_note_kinds": dict(note_kinds.most_common())},
        "excluded_inputs": [{k: e[k] for k in ("id", "v114Source", "reason", "v114Tags", "description")} for e in excluded],
        "new_cases": by_source.get("new", 0),
        "hand_checked_cases": sum(1 for c in cases if c["handChecked"]),
        "functions": {k: len(v) for k, v in built["functions"].items()},
        "shelf": {"vectors": [{"seed": e["input"]["seed"], "cycle": e["input"]["cycle"], "offers": e["expected"]["offers"]} for e in built["shelf"]],
                  "procedure_self_check": f"去掉 C159–C161 的 p1.1.5 配置逐字复现 GoldenScoresV114.json 的 {len(V114_SHELVES)} 组货架（G-02）"},
        "unlock_vectors": len(built["unlock"]),
        "cases_by_modifier": dict(sorted(by_modifier.items())),
        "v115_card_coverage": v115_card_counts(cfg, cases, infos),
        "v115_spec_tags": {t: new_tags(t) for t in V115_SPEC_TAGS},
        "v115_debuff_tags": {t: new_tags(f"减益:{t}") for t in V115_DEBUFF_CODES},
        "carried_family_mismatches": family_mismatches(cases, infos),
        "v113_effect_coverage": v113_effect_counts(cfg, cases, infos),
        "v113_interactions": {e: {k: [c["id"] for c in cases if f"{e}:{k}" in all_tags(c)] for k in V113_INTERACTIONS + ("stack",)} for e in V113_EFFECTS},
        "spec11_scoring_tags_carried": {t: [c["id"] for c in cases if t in all_tags(c)] for t in SPEC11_SCORING_TAGS},
        "c69_consumer_tags": {t: [c["id"] for c in cases if t in all_tags(c)] for t in C69_CONSUMER_TAGS},
        "modifier_effect_coverage": table["effects"],
        "v112_coverage_tags_carried": {t: [c["id"] for c in cases if t in v112_tags_of(c)] for t in V112_SPEC9_TAGS},
        "function_tags": {name: {t: [e["id"] for e in built["functions"][name] if t in e["tags"]] for t in wanted} for name, wanted in REQUIRED_FUNCTION_TAGS.items()},
        "unlock_tags": {t: [e["id"] for e in built["unlock"] if t in e["tags"]] for t in REQUIRED_UNLOCK_TAGS},
        "coverage_by_card": table["cards"],
        "open_readings": OPEN_READINGS, "open_readings_doc": OPEN_READINGS_DOC,
        "production_comparison": "Not part of this script. The C# side compares its own results with GoldenScoresV115.json.",
    }
    return text, json.dumps(provenance, ensure_ascii=False, indent=2) + "\n"


def verify():
    cfg = load(CONFIG)
    check_config(cfg)
    examples = check_spec_examples(cfg)
    shelf_checks = check_shelf_procedure(cfg)
    built = build_all(cfg)
    _, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    cases = built["cases"]
    by_source = Counter(c["source"] for c in cases)
    print(f"config {cfg['configVersion']}: contract ok, {examples} rules-text examples ok, shelf procedure reproduces {shelf_checks} GoldenScoresV114 shelves")
    print(f"cases {len(cases)}: " + ", ".join(f"{k} {v}" for k, v in by_source.items()) + f"; excluded inputs {len(built['excluded'])} of {built['seen']}")
    print("functions " + ", ".join(f"{k} {len(v)}" for k, v in built["functions"].items()) + f"; shelf {len(built['shelf'])}; unlock {len(built['unlock'])}")
    print(f"hand-checked cases {sum(1 for c in cases if c['handChecked'])}; coverage ok for {len(SCORING)} scoring cards, "
          f"{len(V115_CARDS)} p1.1.5 cards (hit / miss / edge), {len(V115_SPEC_TAGS)} p1.1.5 spec items, {len(V115_DEBUFF_CODES)} boss effects, "
          f"{len(V113_EFFECTS)} p1.1.3 card changes, {len(SPEC11_SCORING_TAGS)} carried p1.1.3 items, {len(C69_CONSUMER_TAGS)} C69 consumer tags "
          f"and {len(V112_SPEC9_TAGS)} carried p1.1.2 items")
    for e in built["shelf"]:
        print(f"shelf cycle {e['input']['cycle']} seed {e['input']['seed']}: {e['expected']['offers']}")
    return cfg, built


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "verify"
    require(mode in ("verify", "write", "check"), "usage: v115_golden.py verify|write|check")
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
