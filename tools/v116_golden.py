"""Independent p1.1.6 reference scorer, pure rule functions, shop-shelf vectors and golden vectors
(docs/specs/v116/RULES_DELTA.md, DIAMOND_PARAMS.md).

Written from the rules text and the configuration data only. It never reads or runs the game's C# code, its tests or
the balance simulator, nor the trial copies of the rules (artifacts/cache/**, evidence/v116/balance/**) or the reports
written against the code (evidence/v116/w1/**). It starts from tools/v115_golden.py (the previous reference, written the
same way): the ten scoring steps and everything p1.1.6 keeps are unchanged from there. Re-derived from the text:
RULES_DELTA v116 section 2 (stars, diamond parameters, growth readings, boss halvings, the mimic and its chain, the C53
position table, sale prices), section 3 (merge results), section 6 (C158 cap, C151 values), section 7 with
DIAMOND_PARAMS (every diamond effect that acts while scoring, the cross-card rules of 7-d, the R10 comparison of 7-e),
section 10.2 (endless targets) and section 11 (several enchantments on one card).

    python tools/v116_golden.py verify   # config contract, spec examples, build + coverage + one-star zero-change check
    python tools/v116_golden.py write    # verify, then write GoldenScoresV116.json and the provenance file
    python tools/v116_golden.py check    # verify, then fail if the files on disk differ from `write`

The p1.1.6 configuration is tools/v116_config.build() (the game's P0Config.json is still p1.1.5 and is not read).
GoldenScoresV115.json is read for its INPUTS (cases, function vectors, shelf and keychain vectors). Its expected values
are read only to check afterwards that every one-star result is unchanged (RULES_DELTA v116 section 14-b); they never
feed an expected value of this file.

Points where the rules text is silent or ambiguous are listed in docs/specs/v116/W4_OPEN_READINGS.md (G- rows); the
reading used here is summarised in OPEN_READINGS below and copied into the vector file header.
"""
import copy
import hashlib
import json
import re
import sys
from collections import Counter
from fractions import Fraction
from pathlib import Path

sys.dont_write_bytecode = True

ROOT = Path(__file__).resolve().parents[1]
TOOLS = ROOT / "tools"
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
DATA = ROOT / "DicePrototype" / "Assets" / "Game" / "Data"
GOLDEN = DATA / "GoldenScoresV116.json"
# The p1.1.5 vectors whose inputs are carried. Only their inputs feed this file; their expected values are compared
# afterwards (one-star zero-change check, RULES_DELTA v116 14-b).
SOURCE = DATA / "GoldenScoresV115.json"
SOURCE_LABEL = "GoldenScoresV115.json"
SOURCE_SCHEMA = "v115-golden-1"
SOURCE_CONFIG_VERSION = "p1.1.5"
CONFIG_GENERATORS = [TOOLS / "v116_config.py", TOOLS / "v116_diamond.py"]
CONFIG_LABEL = "tools/v116_config.py:build()"
EVIDENCE = ROOT / "evidence" / "v116" / "rules" / "golden-provenance.json"
OPEN_READINGS_DOC = "docs/specs/v116/W4_OPEN_READINGS.md"
SCHEMA = "v116-golden-1"
CONFIG_VERSION = "p1.1.6"
DIAMOND_MD = ROOT / "docs" / "specs" / "v116" / "DIAMOND_PARAMS.md"
DIAMOND_JSON = ROOT / "docs" / "specs" / "v116" / "diamond_params.json"
RULES = [ROOT / p for p in (
    "docs/specs/v116/RULES_DELTA.md", "docs/specs/v116/DIAMOND_PARAMS.md", "docs/specs/v116/diamond_params.json",
    "docs/specs/v116/DEV_PLAN.md", "docs/specs/v116/W4_OPEN_READINGS.md",
    "docs/specs/v115/RULES_DELTA.md", "docs/specs/v115/UPDATE_PLAN.md", "docs/specs/v115/W4_OPEN_READINGS.md",
    "docs/specs/v113/RULES_DELTA.md", "docs/specs/v112/RULES_DELTA.md", "docs/specs/v111/RULES_DELTA.md",
    "docs/specs/v11/RULES_DELTA.md", "docs/specs/v10/RULES_SPEC.md", "docs/specs/v09/RULES_SPEC.md",
    "docs/specs/v08/RULES_DELTA.md", "docs/specs/P0_v0.6.md")]

LIFETIME_PERMANENT = "permanent"
LIFETIME_TEMPORARY = "stage_temporary"
ITEM_FACTOR_ID = "I09"
GOLD_ABILITY_ID = "U06"
MULT_ENCHANT_ID = "mult2"
BASE_ENCHANT_ID = "base10"
ENCHANT_IDS = ("slotless", "base10", "mult2", "submit1", "roll1")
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

# ---- p1.1.6 (RULES_DELTA v116 §2.2, §5, §7 and DIAMOND_PARAMS): stars and the four diamond classes, written from the text.
STARS = (1, 2)
# §5-a: the 25 unique cards of p1.1.5 plus 空城计 C74, 满堂彩 C82, 三三得九 C86, 单刀赴会 C149.
NEW_UNIQUE = ("C74", "C82", "C86", "C149")
UNIQUE_V116 = ordered(ids("C02 C09 C31 C33 C41 C42 C53 C54 C58 C71 C87 C89 C100 C101 C103 C125 C130 C138 C155 C157 C158 C142 C151 C47 C159")
                      | set(NEW_UNIQUE))
CLASS_U = set(UNIQUE_V116)
# DIAMOND_PARAMS "B 再计 ×4（15 张）" and "X 逐张设计（40 张）"; A is the rest (69, §2.2-b′).
CLASS_B = ids("C03 C20 C64 C65 C66 C67 C68 C69 C80 C92 C106 C109 C137 C143 C147")
CLASS_X = ids("C05 C07 C12 C15 C21 C22 C25 C26 C29 C36 C37 C38 C43 C45 C73 C93 C94 C98 C110 C111 C112 C113 C114 C115 C116 C117 "
              "C118 C119 C120 C121 C122 C123 C124 C126 C127 C131 C136 C140 C146 C154")
# Cards whose effect never acts while one submission is scored (shop, stage settlement, boss start, unlocking, rolling):
# their diamond is "计分无关" for the scoring vectors and is covered by pure functions or a provenance note.
SESSION_ONLY = ids("C05 C52 C95 C96 C97 C98 C99 C110 C111 C112 C113 C114 C115 C116 C120 C121 C131 C133 C136 C140 C154")
# DIAMOND_PARAMS: 增加提交 / 大量提交 score as diamonds only (每颗提交骰计分 +5 / +10); their one-star copy never triggers.
DIAMOND_ONLY_SCORING = ("C21", "C22")
# §7-e: the two per-die multiplier cards are the stated exception to R10 (P6).
R10_EXEMPT = ("C45", "C93")
# §7-e "只在附加条款上更强、共有的那一项与三张持平的卡": each needs a tied and a stronger case.
TIE_LIST = ("C29", "C124", "C126", "C36", "C37", "C110", "C136", "C116", "C21", "C22", "C34", "C35", "C43", "C114")
# §2.3-d: the unique growth multipliers.
UNIQUE_GROWTH = ("C54", "C58", "C100", "C125")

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

# Readings chosen where the rules text is silent; the full text is in docs/specs/v116/W4_OPEN_READINGS.md (G- rows).
OPEN_READINGS = {
    "earlier": "RULES_DELTA v116 §13.1 的 A1–A25 照办。docs/specs/v115/W4_OPEN_READINGS.md 的 O-01…O-06、G-01…G-09（已定）与更早的 W4 读法对 p1.1.6 "
               "没有改动的部分继续适用；O-01（四张整手乘法卡不是唯一卡）由 v116 §5-a 取代。",
    "G-01": "GoldenScoresV115.json 的 2,582 份输入全部原样收进，按 p1.1.6 重算，编号不变（N…、Z…、V112-…）；新样例编号 D001 起。source 记为 GoldenScoresV115.json，"
            "原 source、原覆盖标签、原 derivedFrom 放在 derivedFrom.v115Source / v115Tags / origin。旧输入没有 star、enchantmentIds 字段，按一星、单附魔读。",
    "G-02": "货架自检：p1.1.6 没有改价格、稀有度、权重、附魔表，向量不持有卡，所以 V115 的 8 组货架必须原样复现；另加 2 组持有新并入唯一卡的向量："
            "第 3 周期从种子 1 起找前两个货架上出现 C74 / C82 / C86 / C149 的种子，持有那张卡。",
    "G-03": "新输入字段（加字段、不改旧字段含义）：controllers[].star（1/2）、controllers[].enchantmentIds（有序列表）；enchantmentId 仍是第一个附魔或 none；"
            "dice[].upFaceWeight（朝上面提交前的权重，没有时按 1，只有钻石灌铅读）；randomChoices[].position（错乱乘积抽到的位置 0–8，units2 仍是一星表在这个位置的值；"
            "没有 position 时用 ticket，再没有时只能是一星来源，直接读 units2）。",
    "G-04": "“A、B、U 类各抽 10 张加做成长后、被首领减半两条”：B 类与 6 张非成长的 U 类卡没有成长状态，“成长后”不适用，只做“被首领减半”；"
            "A 类抽 10 张成长卡用返璞归真，B 类用釜底抽薪，U 类成长倍率卡用返璞归真、其余用凡人。",
    "G-05": "增加提交、大量提交一星在计分里不触发（triggeredSourceIds 与 p1.1.5 相同）；钻石每次提交都触发（每颗 +5 / +10，逐骰加分，会被再计重复）。",
    "G-06": "不断成长 / 缩小射线：计划里原有的 growthNetDelta、growthIndices 只记一星来源（与 p1.1.5 含义相同），新字段 pipDeltaByDie 记全部来源逐颗的净值（7-d）；"
            "钻石骰子复制、红色主义的目标在新字段 copyFirstToIndices、dyeAllFacesRedIndices；redSpreadIndices、blueSpreadIndices 是各来源目标的并集。",
    "G-07": "grantCount：一星参数里没有写数量的五张卡（滥竽充数、替罪羊、无心插柳、拔苗助长、大事化小）一星按卡面的 1 计；赏金猎人只比首领关金币一项。",
    "G-08": "R10 成对样例两边都是调试局（正式局里三张同名一星非唯一卡会自动合成，3-i）；同一手牌、同样的其余卡；客串明星三张取同一明星点数；"
            "附魔一组按合成后的钻石卡（三张各带一种，钻石带三种）。计分卡比得分；改计划的卡另比规格写的“比较口径”"
            "（被改写的骰面数、被染色的骰子数、骰子复制的骰子数、点数净变化、升级数、所需顺子长度、权重、留池点数）；"
            "不计分的持平清单卡用纯函数向量成对比较（标签 R10:卡号:持平 / 更强）。",
    "G-09": "钻石灌铅“计分时朝上那一面的权重（提交前的值）已是 5”：快照里原本没有骰面权重，加 dice[].upFaceWeight（G-03）。",
    "G-10": "卖价：持有回收大王时，卖它自己也按全价（它在卖出时仍被持有）；钻石回收大王另给的 3 金币按持有的“其他”钻石回收大王逐张给（7-d：各是一个来源），"
            "卖出它自己不给；本店取得的卡不给。合成当店的上限里三张各自的价格用同样的回收大王情况计算。",
    "G-11": "钻石表里同色“六个面都染成与朝上面同色”：计划列出其余五个面（朝上面本来就是这个颜色）；钻石潜移默化的 5 个面沿用一星的挑法（点数与朝上面不同的面，按面号）。",
    "G-12": "钻石红色扩散的触发条件是“至少有一颗符合的蓝骰”（与一星“有符合的中间骰”同理）。",
    "G-13": "钻石不要奇数的 +20 给“被这张卡改过点数的提交骰”：乾坤颠倒之后仍是奇数、被 +1 的那些骰子。",
    "G-14": "6.1-c 的计分明细：新字段 repeatedScores（实际次数）与 repeatedScoresCounted（计入的次数，最多 20）每条样例都给出；sourceStars 给出每个来源读的星级。"
            "一星零变化的核对只比 V115 里已有的字段。",
    "G-15": "无尽目标“第三位四舍五入（恰好是 5 时进位）”按精确值取两位有效数字、半数进位计算，与只看第三位等价；B(0) 取难度配置里第 24 关的目标。",
    "G-16": "大数致胜 / 小数出奇的概率一项（持平清单）用纯函数 biasShift 表示：概率以 100 点计，各来源点数相减，正的封顶于 1–3 点面的点数，负的封顶于 4–6 点面的点数。",
    "G-17": "合成结果的 readings 只给非唯一成长卡（钻石读数 = 4 × 合成后一星读数）；方案 §4.1 写“取三张里最高的一份（连同它的追赶值）”，以规则细则 3-d（两项分开取最大）为准。",
    "G-18": "持平清单里的养精蓄锐：共有的一项（留池骰点数同到 6）持平，但只要有留池骰，钻石的“每颗留池骰基础分 +10”就同时生效，所以没有“整体持平”的样例；"
            "成对样例逐项给出关系（点数持平、得分更强）。",
    "G-19": "“2.4 的三种减半各对 A、B、U 类”：减益没有作用对象时（A 类稳稳乘数遇凡人、B 类遇返璞归真与凡人、U 类空城计遇釜底抽薪），样例给出钻石不受影响的结果。",
    "G-20": "R10 的范围照交接包与 §7-e：124 张非唯一卡去掉 C45、C93，其中计分的 101 张有成对样例；21 张计分无关的卡在来源记录 session_only_cards "
            "列出对应的纯函数向量（方案 §9.2 写的是 124 张每张一组）。",
}

FIELD_NOTES = {
    "input": "沿用 v115-golden-1 的提交快照结构。v116-golden-1 加的可选字段：controllers[].star（1 或 2，没有时为 1）、controllers[].enchantmentIds"
             "（这张卡的附魔有序列表，每种至多一个；没有时按 enchantmentId 读，none 为空表；有时 enchantmentId 等于列表第一个或 none）、"
             "dice[].upFaceWeight（朝上面提交前的权重 1–5，没有时为 1）、randomChoices[].position（错乱乘积抽到的位置 0–8，units2 仍是一星表在该位置的值）。"
             "旧样例没有这些字段，按一星、单附魔读（G-01、G-03）。新样例的 controllers 总是写出 star 与 enchantmentIds。",
    "expected": "沿用 v115-golden-1 的全部计分明细字段，含义不变；钻石来源读钻石参数，数值直接反映在原有字段里（如 multiplierFactors、additiveEntries）。新增字段："
                "repeatedScores（回旋镖的重复计分次数 n）、repeatedScoresCounted（计入的次数 min(n, 20)，§6.1-c）、sourceStars（每个有技能的来源读的星级，§2.5）；"
                "afterScorePlan 新增 copyFirstToIndices（骰子复制改写的提交骰序号）、dyeAllFacesRedIndices（红色主义染红的提交骰序号）、"
                "pipDeltaByDie（不断成长 / 缩小射线逐颗的净变化，7-d）。growthNetDelta、growthIndices 只记一星来源（G-06）；faceChanges 新增 kind weightSet"
                "（钻石灌铅把权重设为 5）与钻石的各种目标。",
    "cases[].tags": "覆盖标签（新样例）：2.3-b…2.5-e、6.1:<次数>:<星级>、6.2:<空位>:<星级>、7-d…、11-b:…（规则细则条目）；钻石:卡号:hit / miss（钻石版触发 / 不触发或失效）；"
                    "抽样:类:成长后 / 减半、钻石成长后:卡号、钻石减半:卡号；R10:卡号、R10:三张 / R10:钻石；减益:<效果>。",
    "cases[].r10": "R10 成对样例（§7-e）：pair（成对编号）、role（three / diamond）、card、situation、metrics（[{metric, better, three, diamond, relation}]：得分与规格的比较口径）、"
                   "diamondAtLeastThree（钻石每一项都不低于三张）、relation（更强 / 持平 / 更弱）、threeCaseId、diamondCaseId。两边都是调试局（G-08）。",
    "cases[].crossChecks": "A、B 类钻石的触发样例：fourOneStarCopiesScore 是同一手牌下四张一星（调试局）的得分，与钻石得分相同（规则细则 A1：线性效果两种读法相同）。",
    "cases[].derivedFrom": "旧输入的来源（G-01）：file、id（在 GoldenScoresV115.json 里的编号，与本文件编号相同）、v115Source、v115Tags（V115 新样例的覆盖标签）、"
                           "origin（V115 记录的 derivedFrom 原样）、rewrites（恒为空）、notes（p1.1.6 正式局不会产生这份快照的原因）。cardId / family 原样保留。",
    "functions": "沿用 V115 的 9 类函数（输入、编号、说明、标签原样，期望按 p1.1.6 重算并核对与 V115 相同），handCapacity 的 controllers[] 可带 star，"
                 "altarGrowth 可带 soldStar，requiredStraightLength 可带 c29DiamondSources。新增：sellPrice（§2.6：input 卡的状态、otherRecycleKingStars、"
                 "mergedThisShopFrom；expected listPrice、recyclePrice、salePrice、mergedPartPrices、extraGold）、mergeResult（§3-d、3-e）、"
                 "endlessTargets（§10.2，十进制整数串）、freeUnlocksPerHand（7-d 回心转意）、grantCount（计分无关卡的数量）、mercenaryDice（雇佣兵）、"
                 "giftOffer（杂货郎、铁匠铺）、biasShift（大数致胜、小数出奇的概率点数，G-16）。",
    "shelf": "v111 §9.1 与 W3B2 §5 的抽法，p1.1.6 配置。input {seed, cycle, heldUniqueIds（可选，持有的唯一卡）}；expected {offers}。",
    "unlock": "同 v115-golden-1（输入原样，按 p1.1.6 重算，与 V115 相同；钻石回心转意的次数见 functions.freeUnlocksPerHand）。",
    "handChecked": "true 表示生成器里写有手算期望值并已与参考实现核对一致（handChecks 列出这些值）；沿用的函数与钥匙串向量保留 V115 的 handChecked，期望值与 V115 相同。",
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


_CONFIG_CACHE = {}


def load_config():
    """The p1.1.6 configuration: tools/v116_config.build() (W4 brief: the game's P0Config.json is still p1.1.5). Returns
    (cfg, sha256 of the rendered configuration text). The configuration is rebuilt once per process."""
    if "cfg" not in _CONFIG_CACHE:
        import v113_config
        import v116_config
        cfg, _ = v116_config.build()
        text = v113_config.render(cfg)
        _CONFIG_CACHE["cfg"] = json.loads(text)
        _CONFIG_CACHE["sha"] = hashlib.sha256(text.encode("utf-8")).hexdigest()
    return copy.deepcopy(_CONFIG_CACHE["cfg"]), _CONFIG_CACHE["sha"]


def card_params(cfg, card_id, star=1):
    """RULES_DELTA v116 §2.2-a / 7-a: a diamond source reads the card's diamondParameters; a parameter not listed there is
    the one-star value."""
    card = next(c for c in cfg["controllers"] if c["id"] == card_id)
    require(star in STARS, f"star {star!r}")
    out = dict(card["parameters"])
    if star == 2:
        out.update(card.get("diamondParameters", {}))
    return out


def star_of(instance):
    """§2.1-a: every card instance has a star, 1 or 2. Inputs of GoldenScoresV115.json have no `star` field: one star."""
    return instance.get("star", 1)


def enchants_of(instance):
    """§11-a: an ordered list of enchantments, each kind at most once, no "none". Inputs without `enchantmentIds` carry the
    single p1.1.5 `enchantmentId` ("none" = an empty list)."""
    if "enchantmentIds" in instance:
        return list(instance["enchantmentIds"])
    return [] if instance["enchantmentId"] == "none" else [instance["enchantmentId"]]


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


def required_length(cfg, sources, diamond_sources=0):
    """v115 §3.1 Lreq = max(C29.minimumStraightLength, minStraightLength - the summed lengthReductionPerSource of the
    effective C29 sources); a mimic copying C29 is one more source. p1.1.6 (DIAMOND_PARAMS C29): a diamond source reduces
    by its diamond value (3), the floor of 2 is unchanged."""
    for k in (sources, diamond_sources):
        require(isinstance(k, int) and not isinstance(k, bool) and k >= 0, "C29 source count")
    one, two = card_params(cfg, "C29", 1), card_params(cfg, "C29", 2)
    reduction = sources * one["lengthReductionPerSource"] + diamond_sources * two["lengthReductionPerSource"]
    return max(one["minimumStraightLength"], cfg["minStraightLength"] - reduction)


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
        # v116 §2.5-a–c: a chain read with one-star parameters as soon as one mimic on it is one-star; a chain of diamond
        # mimics reads the end target's actual star.
        one_star_mimic = False
        while owner is not None and owner["definitionId"] == "C41":
            require(owner["instanceId"] not in seen, "mimic cycle")
            seen.add(owner["instanceId"])
            one_star_mimic = one_star_mimic or star_of(owner) == 1
            owner = by_id.get(target_of(owner["instanceId"]))
            if owner is not None and owner["instanceId"] in disabled:
                dead = True
        if dead:
            owner = None
        star = (1 if one_star_mimic else star_of(owner)) if owner else star_of(emitter)
        enchants = enchants_of(emitter)
        sources.append({"emitter": emitter["instanceId"], "ability": owner["definitionId"] if owner else None,
                        "owner": owner["instanceId"] if owner else None, "state": owner or {},
                        "enchant": enchants[0] if enchants else "none", "enchants": enchants, "star": star})
    return sources


def score(inp, cfg, drop_effect=None):
    """Score one frozen submission (the v112 snapshot structure; v116-golden-1 adds the optional fields controllers[].star,
    controllers[].enchantmentIds, dice[].upFaceWeight and randomChoices[].position). Returns (expected, info).

    `drop_effect` removes one effect code of the modifier; it exists for coverage analysis only."""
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
                     "opposite_face": opposite[d["faceId"]] if up else "",
                     "weight": d.get("upFaceWeight", 1),
                     "die_id": d["dieId"], "face_id": d["faceId"], "faces": d["faces"], "up": up})
    n = len(dice)
    require(n >= 1, "empty submission")

    # Step 1 (v112 §4.8): PipFlip first, on submitted and pool dice; then the pip-changing cards. Faces keep their print.
    flip = "PipFlip" in fx
    pips = [flip_pip(d["p"]) if flip else d["p"] for d in dice]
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
        """v115 §4.5 C80 (R-09): for a = 1, 2, 3, m = min(#a, #(7 - a)); the leftmost m dice of pip a and of pip 7 - a."""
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
                        change_face(s, dice[i]["die_id"], opposite[up[i]["faceId"]], "color", 0, up[i]["color"])
            elif a == "C119":
                for i in ends:
                    others_ = [f for f in sorted(dice[i]["faces"], key=lambda f: f["faceId"]) if f["pip"] != up[i]["pip"]]
                    for f in others_[:p["facesPerDie"]]:
                        change_face(s, dice[i]["die_id"], f["faceId"], "pipSet", up[i]["pip"])
            elif a == "C122":
                for i in range(n):
                    change_face(s, dice[i]["die_id"], up[i]["faceId"], "pipSet", p["pip"])
                    if p.get("alsoOppositeFace"):
                        change_face(s, dice[i]["die_id"], opposite[up[i]["faceId"]], "pipSet", p["pip"])
            elif a == "C123":
                for i in range(n):
                    targets = [up[i]] + ([face_by_id(dice[i])[opposite[up[i]["faceId"]]]] if p.get("alsoOppositeFace") else [])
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
                for d in pool:
                    if p.get("pipToMax"):
                        change_face(s, d["dieId"], d["faceId"], "pipSet", cfg["maxPipValue"])
                    else:
                        change_face(s, d["dieId"], d["faceId"], "pipDelta", p["delta"])
            elif a == "C127":
                src = up[p["sourceIndex"]]
                for i in (range(1, n) if p.get("allOtherDice") else [n - 1]):
                    die_id, face_id = dice[i]["die_id"], up[i]["faceId"]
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
    # p1.1.6 (DIAMOND_PARAMS C21 / C22, A7): every source adds its own star's capacityDelta (+1 / +4, +2 / +8; 简化提交 -1
    # for both stars); the sum is clamped once to 1..8 (先求和再封顶, unchanged).
    delta = sum(card_params(cfg, s["ability"], s.get("star", 1))["capacityDelta"] for s in sources if s["ability"] in CAPACITY_CARDS)
    return min(cfg["maxSubmitCapacity"], max(1, cfg["initialSubmitCapacity"] + delta + (amount if "CapacityDelta" in fx else 0)))


def hand_capacity(cfg, controllers, bindings, stage_disabled, hand_disabled, modifier_id, item_bonus, debug):
    """v113 §2: capacity = min(上限, Capacity(card list, stage bindings, stage list ∪ hand list, boss rule) + itemCapacityBonus).
    Recomputed at every StartHand after 缴械 has drawn the hand list. Capacity itself stops at the ordinary 8 in every run
    (A07); the outer bound is the run's cap: 8, or debug.maxSubmitCapacity in a debug run, so only expansion items go past 8."""
    order = [c["instanceId"] for c in controllers]
    require(len(set(order)) == len(order), "duplicate instance ids")
    definitions = {c["id"] for c in cfg["controllers"]}
    for c in controllers:
        require({"instanceId", "definitionId", "alive"} <= set(c) <= {"instanceId", "definitionId", "alive", "star"}
                and isinstance(c["alive"], bool) and star_of(c) in STARS, "handCapacity controller fields")
        require(c["definitionId"] not in retired_controller_ids(cfg), f"retired controller {c['definitionId']!r} (RULES_DELTA v113 §6.1): illegal input")
        require(c["definitionId"] in definitions, f"unknown controller {c['definitionId']!r}")
    require(isinstance(debug, bool), "debug")
    alive = [c for c in controllers if c["alive"]]
    alive_ids = {c["instanceId"] for c in alive}
    require(len(alive) <= (cfg["debug"]["maxControllerInstances"] if debug else cfg["maxControllerInstances"]), "controller count")
    unique = set(cfg["shop"]["uniqueControllerIds"])
    held = Counter(c["definitionId"] for c in alive)
    require(debug or not [d for d in unique if held[d] > 1], "two alive copies of a unique card exist only in a debug run (v111 §9.3)")
    one_star = Counter(c["definitionId"] for c in alive if star_of(c) == 1 and c["definitionId"] not in unique)
    require(debug or max(one_star.values(), default=0) <= 2, "three alive one-star copies of a card exist only in a debug run (v116 3-i)")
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
    instances = [{"instanceId": c["instanceId"], "definitionId": c["definitionId"], "enchantmentId": "none", "star": star_of(c)} for c in alive]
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


def altar_growth(cfg, sold_id, enchantment_id, sold_star=1):
    """v113 §6.2: a sale that the altar takes adds the sold card's base buy price x growthEvent (percent units; 4 = x0.04).
    The enchantment premium is not counted. Selling the altar itself adds nothing (W4-10). v116 §2.6-b: a sold diamond's
    base price counts priceMultiplier (3) times."""
    definitions = {c["id"]: c for c in cfg["controllers"]}
    require(sold_id not in retired_controller_ids(cfg), f"retired controller {sold_id!r} (RULES_DELTA v113 §6.1): illegal input")
    require(sold_id in definitions, f"unknown controller {sold_id!r}")
    require(enchantment_id in {e["id"] for e in cfg["enchantments"]}, f"unknown enchantment {enchantment_id!r}")
    require(sold_star in STARS, "soldStar")
    if sold_id == "C100":
        return {"growthDelta": 0}
    base = definitions[sold_id]["buyPrice"] * (cfg["diamondRules"]["priceMultiplier"] if sold_star == 2 else 1)
    return {"growthDelta": base * definitions["C100"]["parameters"]["growthEvent"]}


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


# ---- pure rule functions new in p1.1.6 (RULES_DELTA v116 §2.6, §3-d / 3-e, §7-d, §10.2, DIAMOND_PARAMS) ------------

def definition(cfg, card_id):
    found = [c for c in cfg["controllers"] if c["id"] == card_id]
    require(len(found) == 1, f"unknown controller {card_id!r}")
    return found[0]


def check_enchant_list(cfg, card_id, enchant_ids):
    """§11-a: an ordered list, each kind at most once, no "none"; base10 / mult2 only on a scoring card (G-03 / §11-d)."""
    require(isinstance(enchant_ids, list) and len(set(enchant_ids)) == len(enchant_ids), "enchantmentIds: each kind at most once")
    require(all(e in ENCHANT_IDS for e in enchant_ids), f"enchantmentIds {enchant_ids!r}")
    if card_id in cfg["enchantRules"]["nonSubmitControllerIds"]:
        require(not {"base10", "mult2"} & set(enchant_ids), f"{card_id} cannot carry base10 / mult2")


SALE_KEYS = {"definitionId", "star", "enchantmentIds", "saleBonus", "fund", "cultivationFacesChanged", "acquiredThisShop", "paidPrice"}


def sell_price(cfg, card, kings, merged_from=None):
    """§2.6 (and v08 §1.1, v09 C99, v10 C140, v11 §1.1 item 9, v111 §6 养成): the list price is base x (3 for a diamond) +
    the premium of every enchantment (§2.6-a, 2.6-c); the recycle price is list // controllerSellDivisor, at least
    baseControllerSellPrice, or the full list price while a 回收大王 is held and the card was not acquired in this shop;
    then + the 聚宝盆 bonus, the 成长基金 fund and floor(cultivation faces / 4) (at most 6); a card bought in this shop is
    capped at what was paid (2.6-d). A diamond merged in this shop is capped at the sum of its three cards' prices, each by
    these rules (2.6-d). 2.6-e: each diamond 回收大王 held (other than the sold card) pays goldPerSale on top, outside the
    sale price, for a card not acquired in this shop. G-10: a held 回收大王 gives the full price to its own sale too."""
    require(set(card) == SALE_KEYS, f"sale card fields {sorted(set(card) ^ SALE_KEYS)}")
    d = definition(cfg, card["definitionId"])
    require(card["star"] in STARS, "star")
    check_enchant_list(cfg, card["definitionId"], card["enchantmentIds"])
    require(isinstance(card["saleBonus"], int) and card["saleBonus"] >= 0, "saleBonus")
    require(isinstance(card["fund"], int) and card["fund"] >= 0 and card["fund"] % 3 == 0 and (card["fund"] == 0 or card["definitionId"] in ("C52", "C41")),
            "fund: a multiple of 3, only on 成长基金 (or a mimic that copied it)")
    require(isinstance(card["cultivationFacesChanged"], int) and 0 <= card["cultivationFacesChanged"] <= 24
            and (card["cultivationFacesChanged"] == 0 or d["isCultivation"]), "cultivationFacesChanged")
    require(isinstance(card["acquiredThisShop"], bool), "acquiredThisShop")
    require(card["paidPrice"] is None or (card["acquiredThisShop"] and isinstance(card["paidPrice"], int) and card["paidPrice"] >= 0),
            "paidPrice only for a card bought in this shop")
    require(isinstance(kings, list) and all(k in STARS for k in kings), "otherRecycleKingStars")
    premium = {e["id"]: e["buyPremium"] for e in cfg["enchantments"]}
    multiplier = cfg["diamondRules"]["priceMultiplier"] if card["star"] == 2 else 1
    list_price = d["buyPrice"] * multiplier + sum(premium[e] for e in card["enchantmentIds"])
    king = bool(kings) or card["definitionId"] == "C140"
    if king and not card["acquiredThisShop"]:
        recycle = list_price
    else:
        recycle = max(cfg["baseControllerSellPrice"], list_price // cfg["controllerSellDivisor"])
    cultivation = min(cfg["cultivationMaxSaleBonus"], card["cultivationFacesChanged"] // cfg["cultivationFacesPerSaleBonus"])
    sale = recycle + card["saleBonus"] + card["fund"] + cultivation
    if card["paidPrice"] is not None:
        sale = min(sale, card["paidPrice"])
    parts = None
    if merged_from is not None:
        require(card["star"] == 2 and isinstance(merged_from, list) and len(merged_from) == cfg["diamondRules"]["mergeCopies"],
                "mergedThisShopFrom: the three one-star cards of a merge in this shop")
        require(all(m["star"] == 1 and m["definitionId"] == card["definitionId"] for m in merged_from), "merged cards")
        parts = [sell_price(cfg, m, kings)["salePrice"] for m in merged_from]
        sale = min(sale, sum(parts))
    bonus = card_params(cfg, "C140", 2)["goldPerSale"]
    extra = 0 if card["acquiredThisShop"] else bonus * sum(1 for k in kings if k == 2)
    return {"listPrice": list_price, "recyclePrice": recycle, "salePrice": sale, "mergedPartPrices": parts, "extraGold": extra}


MERGE_KEYS = {"instanceId", "definitionId", "star", "enchantmentIds", "growth", "growthCatchup", "saleBonus", "fund",
              "cultivationFacesChanged", "activeColor", "starPip"}


def merge_result(cfg, cards):
    """§3-c–3-e, 3-k: three alive one-star copies of a non-unique card (card-list order, left to right) become one diamond in
    the place of the leftmost, which keeps its instance id. State (3-d): growth cards take the largest growth and the
    largest catch-up separately (they may come from different cards); 昙花一现 the copy with the fewest stages cleared;
    every other state from the leftmost; sale bonuses and funds add up, the cultivation count is the largest. Enchantments
    (3-e): left to right, in each card in the order acquired, the first of each kind stays; each duplicate is cashed at
    premium // controllerSellDivisor (rounded down). The readings show 3-d's claim (the diamond reading 4 x g is at least the
    three one-star readings together, with and without 成长减半)."""
    require(isinstance(cards, list) and len(cards) == cfg["diamondRules"]["mergeCopies"], "three cards")
    for c in cards:
        require(set(c) == MERGE_KEYS, f"merge card fields {sorted(set(c) ^ MERGE_KEYS)}")
        check_enchant_list(cfg, c["definitionId"], c["enchantmentIds"])
    card_id = cards[0]["definitionId"]
    require(all(c["definitionId"] == card_id for c in cards), "three copies of the same card")
    require(len({c["instanceId"] for c in cards}) == 3, "three instances")
    require(all(c["star"] == 1 for c in cards), "only one-star cards merge (§3-a)")
    require(card_id not in cfg["shop"]["uniqueControllerIds"], "a unique card never merges (§5-c)")
    params = definition(cfg, card_id)["parameters"]
    has_growth = "growthStart" in params
    if card_id == "C141":
        pick = min(cards, key=lambda c: c["growth"])   # min() keeps the leftmost of equal values
        growth, growth_from, catchup, catchup_from = pick["growth"], pick["instanceId"], 0, cards[0]["instanceId"]
    elif has_growth:
        g = max(cards, key=lambda c: c["growth"])       # max() keeps the leftmost of equal values
        k = max(cards, key=lambda c: c["growthCatchup"])
        growth, growth_from, catchup, catchup_from = g["growth"], g["instanceId"], k["growthCatchup"], k["instanceId"]
    else:
        require(all(c["growth"] == 0 and c["growthCatchup"] == 0 for c in cards), "growth state on a card without growth")
        growth, growth_from, catchup, catchup_from = 0, cards[0]["instanceId"], 0, cards[0]["instanceId"]
    premium = {e["id"]: e["buyPremium"] for e in cfg["enchantments"]}
    kept, cash = [], []
    for c in cards:
        for e in c["enchantmentIds"]:
            if e in kept:
                cash.append({"enchantmentId": e, "fromInstanceId": c["instanceId"], "gold": premium[e] // cfg["controllerSellDivisor"]})
            else:
                kept.append(e)
    out = {"keptInstanceId": cards[0]["instanceId"], "removedInstanceIds": [c["instanceId"] for c in cards[1:]], "star": 2,
           "growth": growth, "growthFrom": growth_from, "growthCatchup": catchup, "growthCatchupFrom": catchup_from,
           "enchantmentIds": kept, "cashOut": cash, "cashOutGold": sum(e["gold"] for e in cash),
           "saleBonus": sum(c["saleBonus"] for c in cards), "fund": sum(c["fund"] for c in cards),
           "cultivationFacesChanged": max(c["cultivationFacesChanged"] for c in cards),
           "activeColor": cards[0]["activeColor"], "starPip": cards[0]["starPip"], "otherStateFrom": cards[0]["instanceId"],
           "readings": None}
    multiplier = definition(cfg, card_id).get("diamondParameters", {}).get("growthReadingMultiplier100")
    if has_growth and multiplier is not None:
        one = lambda c, half: params["growthStart"] + c["growthCatchup"] + (c["growth"] // 2 if half else c["growth"])  # noqa: E731
        merged = {"growth": growth, "growthCatchup": catchup}
        out["readings"] = {"diamond": one(merged, False) * multiplier // 100, "threeSum": sum(one(c, False) for c in cards),
                           "diamondHalved": one(merged, True) * multiplier // 100, "threeSumHalved": sum(one(c, True) for c in cards)}
    return out


def two_significant(x):
    """§10.2-d: two significant digits, the third rounded half up (exactly 5 goes up); used for values of at least 100."""
    x = Fraction(x)
    require(x >= 100, "endless targets are at least 100")
    digits = len(str(int(x)))
    unit = 10 ** (digits - 2)
    return int((x / unit + Fraction(1, 2)) // 1) * unit


def endless_targets(cfg, difficulty_id, group):
    """§10.2-b–d: B(c) = B(0) x g^c x q^(c(c-1)/2), exact, B(0) the stage 24 target of the difficulty; normal = B(c) x 0.40,
    pressure = B(c) x 0.75, boss = B(c); each rounded on its own (two significant digits); the pressure challenge x1.5."""
    tiers = {d["id"]: d for d in cfg["difficulties"]}
    require(difficulty_id in tiers, f"difficulty {difficulty_id!r}")
    require(isinstance(group, int) and not isinstance(group, bool) and group >= 1, "group counts from 1")
    e = cfg["endless"]
    b0 = int(tiers[difficulty_id]["normalTargets"][-1])
    b = Fraction(b0) * Fraction(e["growth100"], 100) ** group * Fraction(e["growthStep100"], 100) ** (group * (group - 1) // 2)
    normal = two_significant(b * Fraction(e["normalRatio100"], 100))
    pressure = two_significant(b * Fraction(e["pressureRatio100"], 100))
    boss = two_significant(b)
    challenge = Fraction(pressure * 3, 2)
    require(challenge.denominator == 1, "the pressure challenge target x1.5 is whole")
    return {"base": str(b0), "normalTarget": str(normal), "pressureTarget": str(pressure), "pressureChallengeTarget": str(int(challenge)),
            "bossTarget": str(boss)}


def with_stage24(cfg, difficulty_id, target):
    """A copy of cfg whose tier `difficulty_id` ends at `target` (for the worked example of §10.2-e, which is stated on a
    fixed B(0) and must not move when calibration changes the tier's curve)."""
    out = dict(cfg)
    out["difficulties"] = [dict(d, normalTargets=d["normalTargets"][:-1] + [str(target)]) if d["id"] == difficulty_id else d
                           for d in cfg["difficulties"]]
    return out


def held_sources(cfg, controllers, bindings, disabled):
    """Sources (with the star each reads, §2.5) of a card list given as [{instanceId, definitionId, star, alive}]."""
    alive = [c for c in controllers if c["alive"]]
    alive_ids = {c["instanceId"] for c in alive}
    for c in controllers:
        require({"instanceId", "definitionId", "alive"} <= set(c) <= {"instanceId", "definitionId", "alive", "star"} and star_of(c) in STARS,
                "controller fields")
        definition(cfg, c["definitionId"])
    instances = [{"instanceId": c["instanceId"], "definitionId": c["definitionId"], "enchantmentId": "none", "star": star_of(c)} for c in alive]
    mimics = {c["instanceId"] for c in alive if c["definitionId"] == "C41"}
    require(isinstance(bindings, dict) and set(bindings) == mimics, "bindings name exactly the alive mimics")
    require(set(disabled) <= alive_ids, "disabled ids are alive cards")
    return resolve_sources(instances, {m: (t if t in alive_ids else None) for m, t in bindings.items()}, set(disabled))


def free_unlocks(cfg, controllers, bindings, disabled):
    """§7-d 回心转意: free take-backs per hand = the largest freeUnlocksPerHand among the effective 回心转意 sources (one star 1,
    diamond 2); copies do not add up. No source: 0."""
    found = [(card_params(cfg, "C154", s["star"])["freeUnlocksPerHand"], s["emitter"]) for s in held_sources(cfg, controllers, bindings, disabled)
             if s["ability"] == "C154"]
    best = max((v for v, _ in found), default=0)
    return {"freeUnlocks": best, "sourceIds": [e for _, e in found]}


# card -> (parameter, the one-star amount when the one-star parameters do not name it (G-07: the card text's "1"), sign).
GRANT_KEYS = {"C05": ("rollGrant", None, 1), "C110": ("itemsPerStage", None, 1), "C114": ("enchantsPerBoss", None, 1),
              "C116": ("dicePerBoss", None, 1), "C52": ("sellPriceAddPerSuccessfulStageFinalize", None, 1), "C95": ("goldPerStage", None, 1),
              "C96": ("interestPrincipalAdd", None, 1), "C97": ("goldPerTrigger", None, 1), "C99": ("saleBonusPerStage", None, 1),
              "C133": ("goldPerBoss", None, 1), "C98": ("priceDelta", None, 1), "C112": ("cardsPerStage", 1, 1),
              "C131": ("uses", 1, 1), "C115": ("passes", 1, 1), "C120": ("passes", 1, 1), "C121": ("passes", 1, 1)}


def grant_count(cfg, card_id, stars, room):
    """DIAMOND_PARAMS, counted effects that act outside one submission's score: every held source of the card adds its own
    star's amount (再来三次 rollGrant per hand, 百宝袋 items, 点化 enchantments, 招兵买马 dice, 成长基金 fund per stage, 铁饭碗 /
    以战养战 / 赏金猎人 gold, 利滚利 principal, 聚宝盆 sale bonus per stage, 砍价高手 discount, 滥竽充数 cards, 替罪羊 uses,
    无心插柳 / 拔苗助长 / 大事化小 passes), limited by the room the rule names (道具栏空位, 可以附魔的其他卡, 8 − 永久骰, 标价 − 1 for
    the discount, ...; none: room null)."""
    require(card_id in GRANT_KEYS, f"grantCount card {card_id!r}")
    require(isinstance(stars, list) and stars and all(s in STARS for s in stars), "stars of the held sources")
    require(room is None or (isinstance(room, int) and room >= 0), "room")
    key, one_default, sign = GRANT_KEYS[card_id]
    amounts = []
    for s in stars:
        p = card_params(cfg, card_id, s)
        require(key in p or one_default is not None, f"{card_id} has no {key}")
        amounts.append(sign * p.get(key, one_default))
    asked = sum(amounts)
    return {"perSource": amounts, "asked": asked, "granted": asked if room is None else (min(asked, room) if asked >= 0 else -min(-asked, room))}


def bias_shift(cfg, c34_stars, c35_stars, low_points, high_points):
    """DIAMOND_PARAMS C34 / C35: the probability points of every effective source are netted (大数致胜 minus 小数出奇; one star
    25, diamond 100) and capped at the total probability of the non-target faces (points: low = faces 1-3, high = faces 4-6
    of the die, low + high = 100). Positive moves probability to 4-6."""
    for stars in (c34_stars, c35_stars):
        require(isinstance(stars, list) and all(s in STARS for s in stars), "stars")
    require(isinstance(low_points, int) and isinstance(high_points, int) and low_points >= 0 and high_points >= 0
            and low_points + high_points == 100, "face probability points")
    net = sum(card_params(cfg, "C34", s)["probabilityPointsPerSource"] for s in c34_stars) - sum(
        card_params(cfg, "C35", s)["probabilityPointsPerSource"] for s in c35_stars)
    shift = min(net, low_points) if net > 0 else -min(-net, high_points)
    return {"netPoints": net, "shiftPoints": shift}


def mercenary_dice(cfg, stars, temporary, active):
    """DIAMOND_PARAMS C136 雇佣兵: each held source gives dicePerStage temporary dice at stage start; the temporary-dice cap is 4
    while a diamond 雇佣兵 is held (otherwise maxTemporaryDice 3); the total of 10 dice stays."""
    require(isinstance(stars, list) and stars and all(s in STARS for s in stars), "stars")
    require(isinstance(temporary, int) and isinstance(active, int) and 0 <= temporary <= active <= cfg["maxActiveDice"], "dice counts")
    cap = max([card_params(cfg, "C136", s).get("temporaryDiceCap", cfg["maxTemporaryDice"]) for s in stars])
    asked = sum(card_params(cfg, "C136", s)["dicePerStage"] for s in stars)
    granted = max(0, min(asked, cap - temporary, cfg["maxActiveDice"] - active))
    return {"temporaryDiceCap": cap, "asked": asked, "granted": granted}


def gift_offer(cfg, card_id, stars, room):
    """DIAMOND_PARAMS C111 杂货郎 / C113 铁匠铺: candidates = the largest giftChoices among the held copies; picks = the summed
    giftPicks, at most the candidates; 杂货郎 also at most the empty item slots (room; 铁匠铺 room null)."""
    require(card_id in ("C111", "C113"), "giftOffer card")
    require(isinstance(stars, list) and stars and all(s in STARS for s in stars), "stars")
    require(room is None or (isinstance(room, int) and room >= 0), "room")
    choices = max(card_params(cfg, card_id, s)["giftChoices"] for s in stars)
    picks = min(choices, sum(card_params(cfg, card_id, s)["giftPicks"] for s in stars))
    return {"choices": choices, "picks": picks if room is None else min(picks, room)}


FUNCTIONS = {
    "windowCandidates": lambda cfg, i: window_candidates(cfg, i["cycle"], i["usedModifierIds"]),
    "handDisableCandidates": lambda cfg, i: hand_disable_candidates(i["controllers"], i["stageDisabledIds"], i["active"], i["ticket"]),
    "stageScoreAfter": lambda cfg, i: stage_score_after(i["before"], i["hand"], i["active"]),
    "rollToll": lambda cfg, i: roll_toll(i["rollsUsed"], i["active"], i["amount"], i["wallet"]),
    "handCapacity": lambda cfg, i: hand_capacity(cfg, i["controllers"], i["bindings"], i["stageDisabledIds"], i["handDisabledIds"],
                                                 i["modifierId"], i["itemCapacityBonus"], i["debug"]),
    "handUpgradeLegal": lambda cfg, i: hand_upgrade_legal(cfg, i["id"], i["level"], i["permanentDice"]),
    "altarGrowth": lambda cfg, i: altar_growth(cfg, i["soldDefinitionId"], i["enchantmentId"], i.get("soldStar", 1)),
    "specialDiePipRanks": lambda cfg, i: special_die_pip_ranks(cfg, i["permanentDice"]),
    "requiredStraightLength": lambda cfg, i: {"requiredLength": required_length(cfg, i["c29Sources"], i.get("c29DiamondSources", 0))},
    "sellPrice": lambda cfg, i: sell_price(cfg, {k: i[k] for k in SALE_KEYS}, i["otherRecycleKingStars"], i["mergedThisShopFrom"]),
    "mergeResult": lambda cfg, i: merge_result(cfg, i["cards"]),
    "endlessTargets": lambda cfg, i: endless_targets(cfg, i["difficultyId"], i["group"]),
    "freeUnlocksPerHand": lambda cfg, i: free_unlocks(cfg, i["controllers"], i["bindings"], i["disabledIds"]),
    "grantCount": lambda cfg, i: grant_count(cfg, i["cardId"], i["stars"], i["room"]),
    "mercenaryDice": lambda cfg, i: mercenary_dice(cfg, i["stars"], i["temporaryDice"], i["activeDice"]),
    "giftOffer": lambda cfg, i: gift_offer(cfg, i["cardId"], i["stars"], i["room"]),
    "biasShift": lambda cfg, i: bias_shift(cfg, i["c34Stars"], i["c35Stars"], i["lowFacePoints"], i["highFacePoints"]),
}
FUNCTION_INPUT_KEYS = {
    "windowCandidates": {"cycle", "usedModifierIds"}, "handDisableCandidates": {"controllers", "stageDisabledIds", "active", "ticket"},
    "stageScoreAfter": {"before", "hand", "active"}, "rollToll": {"rollsUsed", "active", "amount", "wallet"},
    "handCapacity": {"controllers", "bindings", "stageDisabledIds", "handDisabledIds", "modifierId", "itemCapacityBonus", "debug"},
    "handUpgradeLegal": {"id", "level", "permanentDice"}, "altarGrowth": {"soldDefinitionId", "enchantmentId"},
    "specialDiePipRanks": {"permanentDice"}, "requiredStraightLength": {"c29Sources"},
    "sellPrice": SALE_KEYS | {"otherRecycleKingStars", "mergedThisShopFrom"}, "mergeResult": {"cards"},
    "endlessTargets": {"difficultyId", "group"}, "freeUnlocksPerHand": {"controllers", "bindings", "disabledIds"},
    "grantCount": {"cardId", "stars", "room"}, "mercenaryDice": {"stars", "temporaryDice", "activeDice"},
    "giftOffer": {"cardId", "stars", "room"}, "biasShift": {"c34Stars", "c35Stars", "lowFacePoints", "highFacePoints"},
}
# Optional input fields added in v116-golden-1 to the p1.1.5 functions (absent: the p1.1.5 reading, one star).
FUNCTION_OPTIONAL_KEYS = {"altarGrowth": {"soldStar"}, "requiredStraightLength": {"c29DiamondSources"}}
FUNCTION_PREFIX = {"windowCandidates": "WC", "handDisableCandidates": "HD", "stageScoreAfter": "SS", "rollToll": "RT",
                   "handCapacity": "HC", "handUpgradeLegal": "HU", "altarGrowth": "AG", "specialDiePipRanks": "PR",
                   "requiredStraightLength": "SL", "sellPrice": "SP", "mergeResult": "MG", "endlessTargets": "ET",
                   "freeUnlocksPerHand": "FU", "grantCount": "GC", "mercenaryDice": "MD", "giftOffer": "GO", "biasShift": "BS"}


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
# The shelf self-check (G-02 of v115, carried as G-02 here): the procedure copied into tools/v115_golden.py reproduced the
# shelves of GoldenScoresV114.json; p1.1.6 changes no price, rarity, weight or enchantment table (RULES_DELTA v116 §4-e:
# shelf weights do not follow what is held) and the vectors hold nothing, so p1.1.6 must give the eight shelves of
# GoldenScoresV115.json unchanged. Two more vectors hold one of the four newly unique cards (§5-b).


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


def held_shelf_inputs(cfg):
    """§5-b: two vectors that hold a newly unique card the plain shelf would offer: the first two seeds (cycle 3, seeds
    counted from 1) whose plain shelf shows one of C74 / C82 / C86 / C149; the held card is that card."""
    out = []
    seed = 0
    while len(out) < 2:
        seed += 1
        offered = [o.split(":")[0] for o in shelf(cfg, seed, 3).split(",")]
        news = [c for c in offered if c in NEW_UNIQUE]
        if news and news[0] not in [h for _, h in out]:
            out.append((seed, news[0]))
    return out


def build_shelf(cfg, carried):
    """The eight GoldenScoresV115.json vectors (inputs carried, expected recomputed) and two held-card vectors."""
    out = []
    for old in carried:
        require(set(old["input"]) == {"seed", "cycle"}, "carried shelf input")
        out.append({"id": old["id"], "description": old["description"], "input": dict(old["input"]),
                    "expected": {"offers": shelf(cfg, old["input"]["seed"], old["input"]["cycle"])}})
    for seed, card in held_shelf_inputs(cfg):
        plain = shelf(cfg, seed, 3)
        out.append({"id": f"SH-{len(out) + 1:02d}",
                    "description": f"种子 {seed}、第 3 周期：持有新并入的唯一卡 {card}（§5-b），它不再上架、后面的抽取随之变化；不持有时货架是 {plain}",
                    "input": {"seed": seed, "cycle": 3, "heldUniqueIds": [card]}, "expected": {"offers": shelf(cfg, seed, 3, held=[card])}})
    return out


def check_shelf_procedure(cfg, carried, built):
    """G-02: the eight carried shelves must come out unchanged under p1.1.6 (no shop change for cards nobody holds); the
    held vectors must differ from the plain shelf and must not offer the held card."""
    by_id = {e["id"]: e for e in built}
    bad = [f"{o['id']}: {by_id[o['id']]['expected']['offers']} != {o['expected']['offers']}" for o in carried
           if by_id[o["id"]]["expected"]["offers"] != o["expected"]["offers"]]
    require(not bad, "p1.1.6 changes a shelf of GoldenScoresV115.json:\n  " + "\n  ".join(bad))
    for e in built[len(carried):]:
        held = e["input"]["heldUniqueIds"]
        offers = [o.split(":")[0] for o in e["expected"]["offers"].split(",")]
        require(not set(held) & set(offers) and e["expected"]["offers"] != shelf(cfg, e["input"]["seed"], e["input"]["cycle"]),
                f"{e['id']}: the held unique card is still offered or nothing changed")
    return len(carried)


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
        # v116 §11-b: submit1 / roll1 count per card that carries them; silenced they do not count.
        return 0 if "EnchantSilence" in fx else sum(1 for c in controllers if c["instanceId"] not in off and e in enchants_of(c))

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
# v116-golden-1 optional fields (fieldNotes): controllers[].star, controllers[].enchantmentIds, dice[].upFaceWeight,
# randomChoices[].position.
CONTROLLER_OPTIONAL_KEYS = {"star", "enchantmentIds"}


def occupied_slots(cfg, controllers):
    """v111 §6 "栏位": alive cards - slotless enchantments - one free slot for the leftmost cultivation card."""
    definitions = {c["id"]: c for c in cfg["controllers"]}
    slotless = sum(1 for c in controllers if "slotless" in enchants_of(c))
    free = any(definitions[c["definitionId"]]["isCultivation"] and "slotless" not in enchants_of(c) for c in controllers)
    return len(controllers) - slotless - (1 if free else 0)


def validate(case_id, inp, cfg, synthetic_disabled=False, remote_allowed=False, carried=False):
    """A legal p1.1.6 frozen submission. Structural problems always raise. Problems that only say "a formal p1.1.6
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
            need(set(d) - {"upFaceWeight"} == {"dieId", "faceId", "pip", "glass", "lifetime", "faces"}, "die fields")
            need("upFaceWeight" not in d or (isinstance(d["upFaceWeight"], int) and 1 <= d["upFaceWeight"] <= cfg["maxFaceWeight"]), "upFaceWeight")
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
        need(CONTROLLER_KEYS <= set(c) <= CONTROLLER_KEYS | CONTROLLER_OPTIONAL_KEYS, "controller fields")
        need(d not in retired_controller_ids(cfg), f"retired controller {d} (RULES_DELTA v113 §6.1)")
        need(d in definitions, f"unknown or removed controller {d}")
        need(star_of(c) in STARS, "star (RULES_DELTA v116 §2.1-c)")
        need(c["enchantmentId"] in ("none", "slotless", "base10", "mult2", "submit1", "roll1"), "enchantment")
        # v116 §11-a: enchantmentIds is the ordered list; enchantmentId keeps its p1.1.5 meaning (the first, or "none").
        ench = enchants_of(c)
        need(len(set(ench)) == len(ench) and all(e in ENCHANT_IDS for e in ench), "enchantmentIds: each kind at most once, no none")
        need(c["enchantmentId"] == (ench[0] if ench else "none"), "enchantmentId must be the first of enchantmentIds")
        need(not ({"base10", "mult2"} & set(ench) and d in non_submit), "score enchant on a non-scoring controller")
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
    formal(debug or not twice, f"同时持有两张同名唯一卡 {'、'.join(twice)}：p1.1.6 正式局不会出现（v111 §9.3、v113 §6.5、v115 §4.2、v116 §5-b），只有调试局可以")
    # v116 3-i: in a formal game at most two alive one-star copies of a non-unique card.
    one_star = Counter(c["definitionId"] for c in ctl if star_of(c) == 1 and c["definitionId"] not in set(cfg["shop"]["uniqueControllerIds"]))
    thrice = [d for d in ordered(one_star) if one_star[d] > 2]
    formal(debug or not thrice, f"同名一星非唯一卡 {'、'.join(thrice)} 有三张以上：p1.1.6 正式局里会自动合成（v116 3-i），只有调试局可以")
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
            formal(not disabled, f"{inp['modifierId'] or '没有生效的减益'}：p1.1.6 正式局没有失效名单（本关失效名单恒空，v112 §4.4），这里有 {len(disabled)} 张")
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
        # v116 §2.5-e: the drawn position 0-8; units2 stays the one-star table value at that position.
        need("position" not in e or (isinstance(e["position"], int) and 0 <= e["position"] < len(table) and table[e["position"]] == e["units2"]
                                     and e.get("ticket", e["position"]) == e["position"]), "random choice position")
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
    # DIAMOND_PARAMS C136: while a diamond 雇佣兵 is held the temporary-dice cap is 4.
    temp_cap = max([cfg["maxTemporaryDice"]] + [card_params(cfg, "C136", star_of(c)).get("temporaryDiceCap", 0) for c in ctl if c["definitionId"] == "C136"])
    formal(0 <= temporary <= temp_cap, "临时骰数超过正式上限")
    formal(submitted_temporary <= temporary and temporary - submitted_temporary <= pool_n, "临时骰数与 permanentDiceCount 不一致")
    stage_off = set(disabled) if synthetic_disabled else set()
    rolls, chances, capacity = stage_budgets(cfg, ctl, bindings, inp["modifierId"], set(disabled), stage_off, debug)
    # v113 §2: the per-hand capacity is min(cap, Capacity(this hand) + expansion items); the snapshot does not say how many
    # expansion items were used, so only "not below Capacity(this hand)" can be checked (W4-03).
    formal(inp["capacity"] >= capacity, f"提交栏 {inp['capacity']} 格少于 p1.1.6 本手的格数 {capacity}（v113 §2 按“本关 ∪ 本手”失效名单重算；只有扩容符能再加格）")
    formal(inp["rollsUsed"] + inp["rollsRemaining"] >= rolls, f"本手投掷预算 {inp['rollsUsed'] + inp['rollsRemaining']} 少于 p1.1.6 的每手投掷次数 {rolls}")
    formal(inp["submissionsRemainingBefore"] <= chances and ordinal == chances - inp["submissionsRemainingBefore"],
           f"提交次数与 p1.1.6 入关时的本关提交次数 {chances} 不一致")
    live = [c["definitionId"] for c in ctl if c["instanceId"] not in set(disabled)]
    formal("C131" not in live or inp["stageKind"] != "boss", "真实的替罪羊在首领关开始时自毁")
    formal("C136" not in live or temporary >= 1, "雇佣兵入关时给一颗临时骰")
    formal("NoItems" not in fx or not (inp["redWave"] or inp["blueWave"] or inp["scoreItemMultiplier"]), "徒手时不能用道具")
    formal(inp["inventoryCount"] <= cfg["maxConsumableSlots"], "道具数超过道具槽")
    slotless = sum(1 for c in ctl if "slotless" in enchants_of(c))
    free = any(definitions[c["definitionId"]]["isCultivation"] and "slotless" not in enchants_of(c) for c in ctl)
    formal(cfg["initialControllerSlots"] <= inp["ordinaryControllerSlots"] <= cfg["maxOrdinaryControllerSlots"]
           and len(ctl) - slotless - (1 if free else 0) <= inp["ordinaryControllerSlots"], "普通栏位数超出正式范围")
    formal(ordinal == 0 or inp["previousPrimary"] == "scatter" or inp["previousPrimary"] in used, "上一主牌型与本关已用牌型不一致")
    return notes


# ---- the inputs of GoldenScoresV115.json, recomputed under p1.1.6 --------------------------------------------------

def carried_cases(cfg, content):
    """Every input of GoldenScoresV115.json, unchanged, scored under p1.1.6 (G-01). An input that is illegal under the
    p1.1.6 configuration would be excluded and listed. Only `id`, `source`, `description`, `cardId`, `family`, `tags`,
    `derivedFrom` and `input` are read here; the old expected values are compared afterwards (one_star_changes)."""
    require(content.get("schema") == SOURCE_SCHEMA and content.get("configVersion") == SOURCE_CONFIG_VERSION, "GoldenScoresV115.json header")
    cases, infos, excluded = [], [], []
    for old in content["cases"]:
        inp = copy.deepcopy(old["input"])
        remote = any(d["faces"] and d["pip"] != next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]) for d in inp["dice"])
        try:
            notes = validate(old["id"], inp, cfg, remote_allowed=remote, carried=True)
        except ValueError as error:
            excluded.append({"file": rel(SOURCE), "id": old["id"], "v115Source": old["source"], "reason": str(error),
                             "description": old["description"], "v115Tags": list(old.get("tags", []))})
            continue
        expected, info = score(inp, cfg)
        case = {"id": old["id"], "description": f"V115 样例 {old['id']} 的输入按 p1.1.6 重算。原说明：{old['description']}", "source": SOURCE_LABEL}
        case.update({k: old[k] for k in ("cardId", "family") if k in old})
        case.update({"derivedFrom": {"file": rel(SOURCE), "id": old["id"], "v115Source": old["source"], "origin": old.get("derivedFrom"),
                                     "v115Tags": list(old.get("tags", [])), "rewrites": [], "notes": notes},
                     "handChecked": False, "input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
    return cases, infos, excluded, len(content["cases"])


def one_star_changes(content, cases, infos):
    """RULES_DELTA v116 §1 / 14-b: every carried one-star input keeps every V115 field, except (a) a 回旋镖 that counted more
    than 20 repeated scores and (b) a 留白 that triggered with empty slots. Returns (listed exceptions, unexpected changes).
    The V115 expected values are read only here, after the build."""
    old_by_id = {c["id"]: c for c in content["cases"]}
    listed, unexpected = [], []
    for case, info in zip(cases, infos):
        if case["source"] != SOURCE_LABEL:
            continue
        old = old_by_id[case["id"]]["expected"]
        new_ = dict(case["expected"])
        # the plan gained fields (G-06); its p1.1.5 fields are compared one by one
        new_["afterScorePlan"] = {k: v for k, v in new_["afterScorePlan"].items() if k in old["afterScorePlan"]}
        changed = [k for k in old if old[k] != new_.get(k)]
        if not changed:
            continue
        fired = {info["kinds"][e] for e in info["triggered"]}
        reasons = []
        if "C158" in fired and info["echoCount"] > 20:
            reasons.append(f"回旋镖重复计分 {info['echoCount']} 次，超过 20 次按 20 次计（§6.1）")
        if "C151" in fired and info["emptySlots"] > 0:
            reasons.append(f"留白有 {info['emptySlots']} 个空栏位，每格 +1.25/×1.25 改为 +1.5/×1.5（§6.2）")
        row = {"id": case["id"], "reasons": reasons, "changedFields": changed, "old": {k: old[k] for k in changed},
               "new": {k: new_.get(k) for k in changed}}
        (listed if reasons else unexpected).append(row)
    return listed, unexpected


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


# ---- new scoring cases (p1.1.6) ------------------------------------------------------------------------------------

# The trigger scenario of every card whose diamond acts while scoring: (dice, companion cards after it, card-token
# modifiers, add() keywords). Hands as above; a modifier "g=" is the grown value, "k=" the catch-up, "s=" the star pip.
SCEN = {
    # A class
    "C01": (PAIR, "", "", {}), "C06": (PAIR, "", "", {}), "C08": (FOUR, "", "g=60", {}), "C10": ("1r 3b 3b 5b", "", "", {}),
    "C11": (TWO, "", "g=100", {}), "C13": (PAIR, "", "", {}), "C14": ("1r 3b 5b", "", "g=20", {}), "C17": (PAIR, "", "", {}),
    "C18": ("4r 2b", "", "g=50", {}), "C19": (PAIR, "", "", {}), "C24": ("1r 1r 3b", "", "", {}), "C27": (PAIR, "", "", {}),
    "C28": (TWO, "", "g=30", {}), "C30": (TRIPS, "", "", {}), "C32": ("5b 5b", "", "", {}), "C34": (PAIR, "", "", {}),
    "C35": (PAIR, "", "", {}), "C39": (PAIR, "", "", {}), "C40": ("1r 3b 5b", "", "g=30", {}), "C44": (PAIR, "", "", {"wallet": 7}),
    "C46": (PAIR, "", "", {}), "C48": (FOUR, "", "", {}), "C49": (PAIR, "", "", {}), "C50": (PAIR, "", "", {}),
    "C51": (PAIR, "", "g=80:k=50", {}), "C55": (PAIR, "", "g=3:k=6", {}), "C56": (THREE, "", "g=40", {}), "C57": (PAIR, "", "g=80", {}),
    "C59": (PAIR, "", "g=3", {}), "C60": (PAIR, "", "g=50", {}), "C61": (PAIR, "", "g=50", {}), "C62": (PAIR, "", "g=1", {}),
    "C63": (PAIR, "", "", {}), "C70": (FOUR, "", "", {"p": "2b"}), "C72": (FOUR, "", "", {"p": "2b 6b"}),
    "C75": (PAIR, "", "g=30", {"rr": 2}), "C76": (PAIR, "", "", {}), "C77": (PAIR, "", "g=20", {}), "C81": (SCAT, "", "g=100", {}),
    "C83": (STR, "", "g=150", {}), "C84": (PAIR, "", "g=50", {}), "C85": (TRIPS, "", "g=50", {}), "C88": (SCAT, "", "", {}),
    "C91": ("1r 5b 2b 6b", "", "", {}), "C102": (PAIR, "", "g=50", {"ordinal": 2}), "C104": ("1r 2b 4r", "", "", {}),
    "C105": ("1r 4r 2b", "", "", {}), "C107": (STR, "", "", {}), "C108": (PAIR, "", "", {}), "C129": (PAIR, "", "g=250", {}),
    "C132": (PAIR, "", "g=250", {}), "C134": (PAIR, "", "g=40", {}), "C135": (PAIR, "", "g=10", {"inv": 2}),
    "C139": (PAIR, "", "", {"wallet": 25}), "C141": (PAIR, "", "g=1", {}), "C144": ("2b 4r 6b", "", "g=20", {}),
    "C148": (PAIR, "", "g=20", {"rr": 1}), "C150": (PAIR, "", "", {"ordinal": 1, "prev": "pair"}), "C152": (PAIR, "C10", "", {}),
    "C153": (PAIR, "", "g=50", {}), "C156": (PAIR, "", "g=30", {}), "C160": (PAIR, "C64", "", {}), "C161": (PAIR, "", "g=50", {}),
    # B class
    "C03": ("6b 3b 3b", "", "", {}), "C20": ("1r 6b", "", "", {}), "C64": (PAIR, "", "", {}), "C65": (FOUR, "", "", {}),
    "C66": (PAIR, "", "", {}), "C67": (PAIR, "", "", {}), "C68": (PAIR, "", "", {}), "C69": ("4r 4r 4r 2b", "", "", {}),
    "C80": ("6b 1r 6b 3b 4r", "", "", {}), "C92": ("6b:mono 1r", "", "", {}), "C106": ("3b 5b 3b", "", "", {}),
    "C109": (PAIR, "", "", {}), "C137": (PAIR, "", "s=3", {}), "C143": (PAIR, "", "", {}), "C147": ("6b 1r", "", "", {"p": "2b 5b 3b"}),
    # X class (the ones acting while scoring)
    "C07": ("6b 1r 2b", "", "", {}), "C12": (PAIR, "", "", {}), "C15": ("4r 2b 3b 1r", "", "", {}), "C21": (PAIR, "", "", {}),
    "C22": (PAIR, "", "", {}), "C25": ("4r 1r 3b 3b", "", "", {}), "C26": ("6b 1r", "", "", {}), "C29": ("1r 2b 4b", "", "", {}),
    "C36": (PAIR, "", "", {}), "C37": (PAIR, "", "", {}), "C38": (PAIR, "", "", {}), "C43": (PAIR, "", "", {"ordinal": 1, "prev": "pair"}),
    "C45": ("6b 1r 3b", "", "blue", {}), "C73": (PAIR, "", "", {"p": "4r"}), "C93": ("6b:same 1r", "", "", {}), "C94": ("4b 2b", "", "", {}),
    "C117": (PAIR, "", "", {}), "C118": (PAIR, "", "", {}), "C119": (PAIR, "", "", {}), "C122": (PAIR, "", "", {}),
    "C123": ("1r 6b 3b", "", "", {}), "C124": ("6b:w5 1r 3b", "", "", {}), "C126": (PAIR, "", "", {"p": "2b"}),
    "C127": ("6b 1r 3b", "", "", {}), "C146": ("4r 1r 3b", "", "", {}),
    # U class
    "C02": (THREE, "", "", {}), "C09": (FOUR, "", "", {}), "C31": (QUADS, "", "", {}), "C33": ("6b 2b", "", "", {}),
    "C41": (PAIR, "C46", "", {}), "C42": (PAIR, "", "", {}), "C47": (PAIR, "", "", {}), "C53": (PAIR, "", "", {"rnd": (0,)}),
    "C54": (PAIR, "", "g=30", {"ordinal": 1, "prev": "pair"}), "C58": (PAIR, "", "g=45", {}), "C71": (FOUR, "", "", {"p": "6b"}),
    "C74": ("6b 1r", "", "", {"p": "2b 5b"}), "C82": (FH, "", "", {}), "C86": (TWO, "", "", {}), "C87": (QUADS, "", "", {}),
    "C89": ("6b:gold 1r", "", "", {}), "C100": (PAIR, "", "g=40", {}), "C101": (PAIR, "", "", {}), "C103": (PAIR, "", "", {}),
    "C125": (PAIR, "", "g=60", {}), "C130": (PAIR, "", "", {"kind": "boss"}), "C138": (PAIR, "", "", {"wallet": 4}),
    "C142": (STR, "", "", {}), "C149": ("6b", "", "", {}), "C151": (PAIR, "", "", {"slots": 7}), "C155": ("4r 4r 4r 4r 1r", "", "", {}),
    "C157": (FOUR, "", "", {}), "C158": (PAIR, "C64", "", {}), "C159": (STR, "", "", {}),
}
# Hands tried, in order, for a natural non-triggering case of a conditional card (no keywords, same card token).
MISS_HANDS = ("6b", "6b 1r", PAIR, QUADS, "2b 4r", "1r 3b 5b", THREE, STR, "5b 5b", TWO)
# RULES_DELTA v116 7-e metrics for the R10 pairs: the score, and for the cards whose diamond acts in the after-score plan
# the quantity the table names ("比较口径"). (name, what is better).
R10_METRICS = {
    "C01": [("earnedGold", "higher")], "C07": [("copiedDice", "higher")], "C15": [("redSpreadDice", "higher")],
    "C26": [("dyedDice", "higher")], "C29": [("requiredLength", "lower")], "C36": [("pipChange", "higher")], "C37": [("pipChange", "higher")],
    "C38": [("blueSpreadDice", "higher")], "C43": [("upgradeApplied", "higher")], "C117": [("facesChanged", "higher")],
    "C118": [("facesChanged", "higher")], "C119": [("facesChanged", "higher")], "C122": [("facesChanged", "higher")],
    "C123": [("facesChanged", "higher")], "C124": [("upFaceWeightAfter", "higher")], "C126": [("poolPipAfter", "higher")],
    "C127": [("facesChanged", "higher")],
}
# Tie situations of 7-e for the scoring cards of the tie list (the shared item equal): (dice, keywords).
R10_TIES = {"C29": ("1r 3b 5b", {}), "C124": ("6b 1r 3b", {}), "C126": (FOUR, {"p": "5b"}), "C36": ("6b 1r 3b", {}),
            "C37": ("6b 1r 3b", {}), "C43": (PAIR, {"ordinal": 1, "prev": "pair", "lv": {"pair": 97}})}
# The tie-list items that are not part of one submission's score: they are compared in function vectors (tag "R10:卡号:持平"
# / "R10:卡号:更强"): 增加提交 / 大量提交 capacity, 百宝袋 / 招兵买马 / 点化 counts, 雇佣兵 dice, 大数致胜 / 小数出奇 bias points.
R10_FUNCTION_TIES = ("C21", "C22", "C110", "C116", "C114", "C136", "C34", "C35")
# §14-c / W4 brief: ten cards of each class get a "成长后" and a "被首领减半" case (G-04: B cards have no growth state).
SAMPLES = {"A": ("C08", "C11", "C18", "C51", "C55", "C57", "C83", "C135", "C148", "C161"),
           "B": ("C03", "C20", "C64", "C65", "C69", "C80", "C92", "C106", "C137", "C147"),
           "U": ("C54", "C58", "C100", "C125", "C02", "C31", "C82", "C86", "C103", "C159")}

# The items of RULES_DELTA v116 §14-c and the W4 brief that need a new scoring case (tag).
V116_SPEC_TAGS = (
    ["2.3-b", "2.3-c", "2.3-d", "2.3-f", "2.3-a成长计划照一星",
     "2.4-a:A", "2.4-a:B", "2.4-a:U", "2.4-b:A", "2.4-b:B", "2.4-b:U", "2.4-c:A", "2.4-c:B", "2.4-c:U", "2.4-d失效", "2.4-d沉默",
     "2.5-a对一星", "2.5-a对钻石", "2.5-b对一星", "2.5-b对钻石", "2.5-c模仿链一星", "2.5-c模仿链全钻石", "2.5-d共用状态", "2.5-e第一格",
     "2.5-e钻石模仿第一格", "2.5-e其他格"]
    + [f"6.1:{n}次:{s}" for n in (19, 20, 21, 40) for s in ("一星", "钻石")]
    + [f"6.2:{e}空位:{s}" for e in (0, 1, 6) for s in ("一星", "钻石")]
    + ["7-d红组加数:锦上添红取最大", "7-d红组加数:红运当头加锦上添红", "7-d红组加数:两张钻石红运当头", "7-d红组加数:两张都钻石",
       "7-d同名钻石与一星", "7-d同名钻石与一星:简单顺子", "7-d逐骰加分再计:增加提交", "7-d逐骰加分再计:大量提交", "7-d逐骰加分再计:不要奇数",
       "7-d逐骰加分再计:灌铅", "7-d表里如一4倍", "7-d表里如一回旋镖计数", "7-d表里如一不是再计", "7-d成长与射线净值",
       "11-b:2个附魔", "11-b:3个附魔", "11-b:4个附魔", "11-b:5个附魔", "11-b:沉默", "11-b:不计分卡3个附魔", "11-b:模仿不复制附魔",
       "11-b:一星5个附魔"])


def build_new_cases(cfg):
    """Hand-written and generated p1.1.6 cases (RULES_DELTA v116 §2, §6, §7, §11, §14-c; the W4 brief list). Ids D001
    onwards ("D": the ids N... and Z... / V112-... are the carried GoldenScoresV115.json inputs). A case with `s=` / `chk=` / `plan=` pins hand-computed values (build fails when the scorer disagrees); the
    generated per-card cases of the A and B classes are cross-checked against four one-star copies (RULES_DELTA v116 A1:
    for a linear effect "一个来源读 4 倍参数" and "四张一星" give the same score)."""
    std = cfg["diceDefinition"]["faces"]
    names = {"r": "red", "b": "blue"}
    definitions = {c["id"]: c for c in cfg["controllers"]}
    table53 = definitions["C53"]["parameters"]["factorUnits2"]
    cases, infos, mismatches = [], [], []
    counter = [0]
    r10 = []

    def die(pip, color=None, face=None, pips=None, colors=None, tex=None, gold=(), glass=False, temp=False, weight=None):
        faces = [{"faceId": f["faceId"], "pip": f["pipValue"], "color": f["colorId"], "texture": f["texture"], "gold": f["isGold"]} for f in std]
        for i, v in enumerate(pips or []):
            faces[i]["pip"] = v
        for i, ch in enumerate(colors or ""):
            faces[i]["color"] = names[ch]
        if face is None:
            face = pip
        if color:
            faces[face - 1]["color"] = names[color]
        for k, t in (tex or {}).items():
            faces[k - 1]["texture"] = t
        for k in gold:
            faces[k - 1]["gold"] = True
        return {"faceId": f"F0{face}", "pip": pip, "glass": glass, "faces": faces, "temp": temp, "weight": weight}

    def dice(text):
        """'6b:gold:glass 3r:mono' -> dice. Flags: smooth, rough, gold, glass, mono, same, temp, w5 (the face that is up has weight 5)."""
        out = []
        for token in text.split():
            head, *flags = token.split(":")
            pip, color = int(head[0]), head[1]
            require(set(flags) <= {"smooth", "rough", "gold", "glass", "mono", "same", "temp", "w5"}, token)
            out.append(die(pip, color, face=pip, pips=[pip] * 6 if "same" in flags else None, colors=color * 6 if "mono" in flags else None,
                           tex={pip: "smooth"} if "smooth" in flags else {pip: "rough"} if "rough" in flags else None,
                           gold=(pip,) if "gold" in flags else (), glass="glass" in flags, temp="temp" in flags,
                           weight=cfg["maxFaceWeight"] if "w5" in flags else None))
        return out

    def cards(text):
        """'C46:d:e=base10+mult2 C08:g=60' -> instances. d = diamond (star 2); e= the enchantment list; g= k= s= red blue as before."""
        out = []
        for i, token in enumerate(text.split()):
            head, *mods = token.split(":")
            e = {"instanceId": f"ctl_{i + 1:02d}", "definitionId": head, "enchantmentId": "none", "growth": 0, "growthCatchup": 0,
                 "turnoverUnits2": 3, "activeColor": "", "starPip": 0, "star": 1, "enchantmentIds": []}
            for m in mods:
                if not m: continue
                if m == "d": e["star"] = 2
                elif m.startswith("g="): e["growth"] = int(m[2:])
                elif m.startswith("k="): e["growthCatchup"] = int(m[2:])
                elif m.startswith("s="): e["starPip"] = int(m[2:])
                elif m.startswith("e="): e["enchantmentIds"] = m[2:].split("+")
                elif m in ("red", "blue"): e["activeColor"] = m
                else: e["enchantmentIds"] = [m]
            e["enchantmentId"] = e["enchantmentIds"][0] if e["enchantmentIds"] else "none"
            out.append(e)
        return out

    def snapshot(d, c="", p="", cap=None, rr=0, ru=None, srb=None, ordinal=None, perm=None, wallet=0, wave=False, bwave=False, prev=None,
                 lv=None, clv=None, rnd=(), kind=None, mod="", pick=None, dis=None, used=None, inv=0, slots=None, item=0, before="0",
                 target="160", debug=False, bind=None, case_id="?"):
        d = dice(d) if isinstance(d, str) else d
        controllers = cards(c)
        pool = [{"pip": int(t[0]), "color": names[t[1]]} for t in p.split()]
        n = len(d)
        fx = effects_of(cfg, mod)
        if dis is not None:
            disabled = list(dis)
        elif "DisableRandomPerHand" in fx and controllers:
            disabled = hand_disable_candidates([{"instanceId": x["instanceId"], "alive": True} for x in controllers], [], True, pick)["handDisabledIds"]
        else:
            require(pick is None, f"{case_id}: pick= only for a per-hand disable with cards")
            disabled = []
        rolls, chances, auto_cap = stage_budgets(cfg, controllers, bind, mod, set(disabled), set(disabled) if dis is not None else set(), debug)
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
        require(len(rnd) == len(owners), f"{case_id}: one C53 position per real enabled C53")
        occupied = occupied_slots(cfg, controllers)
        dice_out = []
        for i, x in enumerate(d):
            entry = {"dieId": f"D{i + 1:03d}", "faceId": x["faceId"], "pip": x["pip"], "glass": x["glass"],
                     "lifetime": LIFETIME_TEMPORARY if x["temp"] else LIFETIME_PERMANENT, "faces": x["faces"]}
            if x["weight"] is not None:
                entry["upFaceWeight"] = x["weight"]
            dice_out.append(entry)
        inp = {
            "dice": dice_out,
            "pool": [{"dieId": f"D{n + i + 1:03d}", "faceId": f"F0{x['pip']}", "pip": x["pip"], "color": x["color"]} for i, x in enumerate(pool)],
            "capacity": cap, "rollsRemaining": rr, "rollsUsed": rolls - rr if ru is None else ru,
            "submissionsRemainingBefore": srb,
            "permanentDiceCount": min(n + len(pool) - sum(1 for x in d if x["temp"]), cfg["maxPermanentDice"]) if perm is None else perm,
            "submissionOrdinal": ordinal, "wallet": wallet, "redWave": wave, "blueWave": bwave, "previousPrimary": prev,
            "controllers": controllers,
            "handLevels": [{"handId": k, "level": v} for k, v in (lv or {}).items()],
            "colorLevels": [{"handId": k, "level": v} for k, v in (clv or {}).items()],
            "randomChoices": [{"ownerInstanceId": o, "units2": table53[t], "ticket": t, "position": t} for o, t in zip(owners, rnd)],
            "stageKind": kind or ("boss" if mod else "normal"), "modifierId": mod, "disabledControllerIds": disabled,
            "stageHandsUsed": list(used), "inventoryCount": inv,
            "ordinaryControllerSlots": max(cfg["initialControllerSlots"], min(cfg["maxOrdinaryControllerSlots"], occupied)) if slots is None else slots,
            "scoreItemMultiplier": item, "stageScoreBefore": before, "stageTarget": target, "bindings": bind, "debug": debug,
        }
        validate(case_id, inp, cfg, synthetic_disabled=dis is not None)
        return inp

    def add(desc, d, c="", s=None, chk=None, plan=None, tag=(), meta=None, **kw):
        counter[0] += 1
        case_id = f"D{counter[0]:03d}"
        inp = snapshot(d, c, case_id=case_id, **kw)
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
            case["handChecks"] = {"expected": pins, "afterScorePlan": plan or {}, "capacityBeforeItems": None}
        case.update(meta or {})
        case.update({"input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
        return case, info

    fac = lambda emitter, ability, num, den: {"emitterId": emitter, "abilityId": ability, "numerator": str(num), "denominator": str(den)}  # noqa: E731
    gc = lambda owner, ability, delta, halve=False: {"ownerInstanceId": owner, "abilityId": ability, "delta": delta, "reset": False, "halve": halve}  # noqa: E731

    # ---- §2.3 growth readings (hand-computed) ----
    add("2.3-b 例 少数派 钻石：一星读数 +2.6（2 + 已成长 0.6），钻石 +10.4：FOUR 15×2.5×11.4=427.5，成长计划仍 +0.3", FOUR, "C08:d:g=60", s="427",
        chk={"additiveTotal100": 1040}, plan={"growthChanges": [gc("ctl_01", "C08", 30)]}, tag=("2.3-b", "2.3-a成长计划照一星", "钻石:C08:hit"))
    add("2.3-b 2233 钻石：一星读数 +5（4 + 已成长 1），钻石牌型倍率 +20：两对 ×4 + ×20 = ×24：18×24=432，计划 +1", TWO, "C11:d:g=100", s="432",
        chk={"handMultAdd100": 2000, "totalHandMult100": 2400}, plan={"growthChanges": [gc("ctl_01", "C11", 100)]}, tag=("2.3-b", "2.3-a成长计划照一星"))
    add("2.3-b 积少成多 钻石：一星读数 12 + 追赶 6 + 已成长 3 = 21，钻石基础分 +84：(17+84)×2.5=252.5，计划 +3", PAIR, "C55:d:g=3:k=6", s="252",
        chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C55", "amount": "84"}]}, plan={"growthChanges": [gc("ctl_01", "C55", 3)]},
        tag="2.3-b")
    add("2.3-c 昙花一现 钻石 已过 1 关：4×(4−1)=+12：42.5×13=552.5", PAIR, "C141:d:g=1", s="552", chk={"additiveTotal100": 1200}, tag="2.3-c")
    add("2.3-c 昙花一现 钻石 已过 3 关：4×(4−3)=+4：42.5×5=212.5", PAIR, "C141:d:g=3", s="212", chk={"additiveTotal100": 400}, tag="2.3-c")
    add("2.3-d 例 连庄 钻石：一星读数 g=160（1.25 + 已成长 0.35），钻石 (3×160−100)/200 = ×1.9：42.5×1.9=80.75", PAIR, "C54:d:g=35", s="80",
        chk={"multiplierFactors": [fac("ctl_01", "C54", 19, 10)]}, tag="2.3-d")
    add("2.3-d 抛光匠 钻石：g=200 → (600−100)/200 = ×2.5：42.5×2.5=106.25", PAIR, "C125:d:g=75", s="106",
        chk={"multiplierFactors": [fac("ctl_01", "C125", 5, 2)]}, tag="2.3-d")
    add("2.3-d 老当益壮 钻石 未成长：g=125 → (375−100)/200 = ×1.375：42.5×1.375=58.44", PAIR, "C58:d", s="58",
        chk={"multiplierFactors": [fac("ctl_01", "C58", 11, 8)]}, tag="2.3-d")
    add("2.3-f 见好就收 钻石 剩 1 次、已成长 0.2：1×4 + 4×0.2 = +4.8：(17+3)×2.5×5.8=290，计划 +0.1", PAIR, "C148:d:g=20", rr=1, s="290",
        chk={"additiveTotal100": 480}, plan={"growthChanges": [gc("ctl_01", "C148", 10)]}, tag="2.3-f")
    add("2.3-f 囤积居奇 钻石 2 个道具、已成长 10：2×(100 + 4×10) = 280：(17+280)×2.5=742.5", PAIR, "C135:d:g=10", inv=2, s="742",
        chk={"controllerBaseAdds": [{"emitterId": "ctl_01", "abilityId": "C135", "amount": "280"}]}, tag="2.3-f")

    # ---- §2.4 boss halvings on A, B, U diamonds (hand-computed) ----
    add("2.4-a A 少数派 钻石 返璞归真：已成长 61 先减半为 30，一星读数 230，钻石 +9.2（A3：先 ×4 再减半会是 +9.22）：15×2.5×10.2=382.5", FOUR,
        "C08:d:g=61", mod="B35", s="382", chk={"additiveTotal100": 920}, tag=("2.4-a:A", "减益:GrowthHalf"))
    add("2.4-a B 一马当先 钻石 返璞归真：没有成长，不受影响：首颗 3 再计 8 次：(27+14)×2.5=102.5", PAIR, "C64:d", mod="B35", s="102",
        chk={"pipRetriggers": [8, 0, 0, 0, 0]}, tag="2.4-a:B")
    add("2.4-a U 连庄 钻石 返璞归真：g = 125 + 35//2 = 142，钻石 (426−100)/200 = ×1.63：42.5×1.63=69.275", PAIR, "C54:d:g=35", mod="B35", s="69",
        chk={"multiplierFactors": [fac("ctl_01", "C54", 163, 100)]}, tag=("2.4-a:U", "减益:GrowthHalf"))
    add("2.4-b A 稳稳乘数 钻石 凡人：加成 +8 不是倍率，不受影响：42.5×9=382.5", PAIR, "C46:d", mod="B29", s="382", chk={"additiveTotal100": 800},
        tag="2.4-b:A")
    add("2.4-b B 好事成双 钻石 凡人：再计不受影响：两颗 3 各再计 8 次：(27+27+11)×2.5=162.5", PAIR, "C143:d", mod="B29", s="162",
        chk={"pipRetriggers": [8, 8, 0, 0, 0]}, tag="2.4-b:B")
    add("2.4-b U 满堂彩 钻石 凡人：×5.5 → 1 + 4.5/2 = ×3.25：19×6×3.25=370.5", FH, "C82:d", mod="B29", s="370",
        chk={"multiplierFactors": [fac("ctl_01", "C82", 13, 4)]}, tag=("2.4-b:U", "减益:MultiplierHalf"))
    add("2.4-c A 稳稳分数 钻石 釜底抽薪：+120 减半为 +60：(17+60)×2.5=192.5", PAIR, "C50:d", mod="B39", s="192", tag=("2.4-c:A", "减益:BaseAddHalf"))
    add("2.4-c B 66大顺 钻石 釜底抽薪：末颗 6 +120 减半 +60，再计 4 次：66×5 + 1 = 331，散点 ×1：331", "1r 6b", "C20:d", mod="B39", s="331",
        chk={"pipContributions": [1, 66], "pipRetriggers": [0, 4]}, tag=("2.4-c:B", "减益:BaseAddHalf"))
    add("2.4-c U 空城计 钻石 釜底抽薪：没有基础分，不受影响：加成 +6、×1.75：7×7×1.75=85.75", "6b 1r", "C74:d", p="2b 5b", mod="B39", s="85",
        chk={"additiveTotal100": 600, "multiplierFactors": [fac("ctl_01", "C74", 7, 4)]}, tag="2.4-c:U")
    add("2.4-d 缴械抽中钻石稳稳乘数：失效的钻石卡没有技能；稳稳分数照常：(17+30)×2.5=117.5", PAIR, "C46:d C50", mod="B25", pick=0, s="117",
        chk={"additiveTotal100": 0}, tag="2.4-d失效")
    add("2.4-d 沉默 钻石稳稳乘数带基础分、加成附魔：两种附魔都不算，钻石 +8 照常：42.5×9=382.5", PAIR, "C46:d:e=base10+mult2", mod="B06", s="382",
        chk={"enchantBaseAdd": 0, "enchantAdditiveCount": 0}, tag=("2.4-d沉默", "11-b:沉默"))

    # ---- §2.5 the mimic (hand-computed) ----
    add("2.5-a 一星百变模仿复制一星稳稳乘数：+2 +2：42.5×5=212.5", PAIR, "C41 C46", s="212", tag="2.5-a对一星")
    add("2.5-a 一星百变模仿复制钻石稳稳乘数：模仿读一星 +2，钻石 +8：42.5×11=467.5", PAIR, "C41 C46:d", s="467",
        chk={"sourceStars": [{"emitterId": "ctl_01", "abilityId": "C46", "star": 1}, {"emitterId": "ctl_02", "abilityId": "C46", "star": 2}]},
        tag="2.5-a对钻石")
    add("2.5-b 钻石百变模仿复制一星稳稳乘数：按目标实际星级 +2：42.5×5=212.5", PAIR, "C41:d C46", s="212", tag="2.5-b对一星")
    add("2.5-b 钻石百变模仿复制钻石稳稳乘数：+8 +8：42.5×17=722.5", PAIR, "C41:d C46:d", s="722", tag="2.5-b对钻石")
    add("2.5-c 模仿链 钻石模仿 → 一星模仿 → 钻石稳稳乘数（调试局两张模仿）：链上有一星，两条链都读 +2，钻石本身 +8：42.5×13=552.5", PAIR,
        "C41:d C41 C46:d", debug=True, s="552", tag="2.5-c模仿链一星")
    add("2.5-c 模仿链 全是钻石模仿（调试局）：按末端目标的星级读 +8，三份 +24：42.5×25=1062.5", PAIR, "C41:d C41:d C46:d", debug=True, s="1062",
        tag="2.5-c模仿链全钻石")
    add("2.5-d 钻石百变模仿复制一星少数派（已成长 0.6）：共用状态读 +2.6，只有真实卡成长：15×2.5×6.2=232.5", FOUR, "C41:d C08:g=60", s="232",
        chk={"additiveTotal100": 520}, plan={"growthChanges": [gc("ctl_02", "C08", 30)]}, tag="2.5-d共用状态")
    add("2.5-e 一星百变模仿复制钻石错乱乘积、抽到第一格：原卡钻石表 ×1、模仿一星表 ×0.5：42.5×0.5=21.25", PAIR, "C41 C53:d", rnd=(0,), s="21",
        chk={"multiplierFactors": [fac("ctl_01", "C53", 1, 2), fac("ctl_02", "C53", 1, 1)]}, tag="2.5-e第一格")
    add("2.5-e 钻石百变模仿复制钻石错乱乘积、第一格：两份 ×1：42.5", PAIR, "C41:d C53:d", rnd=(0,), s="42",
        chk={"multiplierFactors": [fac("ctl_01", "C53", 1, 1), fac("ctl_02", "C53", 1, 1)]}, tag="2.5-e钻石模仿第一格")
    add("2.5-e 一星百变模仿复制钻石错乱乘积、第二格（两表同为 ×1）与第九格（×4）：…第九格 42.5×16=680", PAIR, "C41 C53:d", rnd=(8,), s="680",
        chk={"multiplierFactors": [fac("ctl_01", "C53", 4, 1), fac("ctl_02", "C53", 4, 1)]}, tag="2.5-e其他格")
    add("2.5-e 一星错乱乘积第一格 ×0.5：42.5×0.5=21.25（位置 0，与 p1.1.5 相同）", PAIR, "C53", rnd=(0,), s="21", tag="2.5-e其他格")

    # ---- §6.1 C158: min(n, 20) repeats; one star x1.12, diamond x1.15 per repeat ----
    for n_, (desc_, built) in {19: ("压轴好戏钻石 12 + 一马当先 2 + 谢幕 5", "C65:d C64 C68"), 20: ("压轴好戏钻石 12 + 一马当先钻石 8", "C65:d C64:d"),
                               21: ("压轴好戏钻石 12 + 一马当先钻石 8 + 首当其冲 1", "C65:d C64:d C03"),
                               40: ("压轴好戏钻石 12 + 一马当先钻石 8 + 谢幕钻石 20", "C65:d C64:d C68:d")}.items():
        for star, label, step in ((1, "一星", (112, 100)), (2, "钻石", (115, 100))):
            counted = min(n_, 20)
            f = Fraction(*step) ** counted
            add(f"6.1 回旋镖{label}：重复计分 {n_} 次（{desc_}），按 {counted} 次计：×{step[0] / 100}^{counted}", PAIR,
                built + (" C158:d" if star == 2 else " C158"),
                chk={"repeatedScores": n_, "repeatedScoresCounted": counted, "retriggerEvents": n_,
                     "multiplierFactors": [fac(f"ctl_{len(built.split()) + 1:02d}", "C158", f.numerator, f.denominator)]},
                tag=f"6.1:{n_}次:{label}")

    # ---- §6.2 C151: each empty ordinary slot +1.5 / x1.5 (diamond +2.25 / x1.65) ----
    for empty, (built, slots_) in {0: ("C151 C14 C144 C40 C104", 5), 1: ("C151 C14 C144 C40", 5), 6: ("C151", 7)}.items():
        for star, label, add100, mult100 in ((1, "一星", 150, 150), (2, "钻石", 225, 165)):
            token = built.replace("C151", "C151:d") if star == 2 else built
            f = Fraction(mult100, 100) ** empty
            want = None
            if empty:
                exact = Fraction(85, 2) * Fraction(100 + add100 * empty, 100) * f
                want = str(exact.numerator // exact.denominator)
            add(f"6.2 留白{label}：{empty} 个空栏位：加成 +{add100 * empty / 100}，×{mult100 / 100}^{empty}" + (f"：{want}" if want else "（不触发）：42"),
                PAIR, token, slots=slots_, s=want or "42",
                chk={"multiplierFactors": [fac("ctl_01", "C151", f.numerator, f.denominator)] if empty else []}, tag=f"6.2:{empty}空位:{label}")

    # ---- §7-d cross-card rules (hand-computed) ----
    add("7-d 红组加数：一星与钻石锦上添红同时持有取最大 +2（不是 +3）：红 4 一颗 +2 = 3 颗 ×2：11×2.5×2=55", "4r 1r 3b 3b", "C146 C146:d", s="55",
        chk={"redBonusCount": 2, "redCount": 3, "redMult100": 200}, tag="7-d红组加数:锦上添红取最大")
    add("7-d 红组加数：钻石红运当头 +1 与一星锦上添红 +1 相加：红组 2 + 2 = 4 颗 ×3：11×2.5×3=82.5", "4r 1r 3b 3b", "C25:d C146", s="82",
        chk={"redBonusCount": 2, "redCount": 4, "redMult100": 300}, tag="7-d红组加数:红运当头加锦上添红")
    add("7-d 红组加数：两张钻石红运当头仍只多 1 颗：3 颗 ×2：55", "4r 1r 3b 3b", "C25:d C25:d", s="55", chk={"redBonusCount": 1, "redCount": 3},
        tag="7-d红组加数:两张钻石红运当头")
    add("7-d 红组加数：钻石红运当头 +1、钻石锦上添红 +2：5 颗 ×4.5：11×2.5×4.5=123.75", "4r 1r 3b 3b", "C25:d C146:d", s="123",
        chk={"redBonusCount": 3, "redCount": 5, "redMult100": 450}, tag="7-d红组加数:两张都钻石")
    add("7-d 同名钻石与一星各是一个来源：钻石稳稳乘数 +8、一星 +2：42.5×11=467.5", PAIR, "C46:d C46", s="467", tag="7-d同名钻石与一星")
    add("7-d 同名钻石与一星简单顺子：所需长度 5−3−1 取 2；2-3 成顺子，钻石 +3：11×10×4=440", RUN[2], "C29:d C29", s="440",
        chk={"straightRequiredLength": 2, "additiveTotal100": 300}, tag="7-d同名钻石与一星:简单顺子")
    add("7-d 逐骰加分再计：钻石增加提交每颗 +5，一马当先让首颗再计 2 次：(8×3 + 8 + 10 + 9 + 7)×2.5=145", PAIR, "C21:d C64", s="145",
        chk={"pipContributions": [8, 8, 10, 9, 7], "pipRetriggers": [2, 0, 0, 0, 0]}, tag="7-d逐骰加分再计:增加提交")
    add("7-d 逐骰加分再计：钻石大量提交每颗 +10，压轴好戏末颗再计 3 次：(13+13+15+14×4)×2.5=242.5", FOUR, "C22:d C65", s="242",
        chk={"pipContributions": [13, 13, 15, 14], "pipRetriggers": [0, 0, 0, 3]}, tag="7-d逐骰加分再计:大量提交")
    add("7-d 逐骰加分再计：钻石不要奇数把 3、3、5 改成 4、4、6 并各 +20，一马当先再计 2 次：(24×3+24+26+4+2)×三条 5=640", PAIR, "C12:d C64", s="640",
        chk={"pipContributions": [24, 24, 26, 4, 2], "chosenGroupId": "trips"}, tag="7-d逐骰加分再计:不要奇数")
    add("7-d 逐骰加分再计：钻石灌铅 朝上面权重已是 5 的 6 +10，一马当先再计 2 次：(16×3+1+3)×1=52", "6b:w5 1r 3b", "C124:d C64", s="52",
        chk={"pipContributions": [16, 1, 3]}, tag="7-d逐骰加分再计:灌铅")
    add("7-d 表里如一 钻石：每颗加对面点数的 4 倍：4+12、2+20 = 38，散点 + 全蓝 ×2：76", "4b 2b", "C94:d", s="76",
        chk={"pipContributions": [16, 22], "repeatedScores": 8, "retriggerEvents": 0}, tag="7-d表里如一4倍")
    f8 = Fraction(28, 25) ** 8
    add("7-d 表里如一 钻石给回旋镖每颗计 4 次：两颗 n=8：76×1.12^8=188.17", "4b 2b", "C94:d C158", s="188",
        chk={"repeatedScores": 8, "multiplierFactors": [fac("ctl_02", "C158", f8.numerator, f8.denominator)]}, tag="7-d表里如一回旋镖计数")
    add("7-d 表里如一 钻石不是再计：回音壁 E=0：76", "4b 2b", "C94:d C160", s="76", chk={"retriggerEvents": 0, "retriggerBaseAdd": 0},
        tag="7-d表里如一不是再计")
    add("7-d 不断成长钻石（所有提交骰 +3）与一星缩小射线（前三颗 −1）同时持有：逐颗净值 +2、+2、+2、+3、+3", PAIR, "C36:d C37", s="42",
        plan={"pipDeltaByDie": [2, 2, 2, 3, 3], "growthNetDelta": -1, "growthIndices": [0, 1, 2]}, tag="7-d成长与射线净值")
    add("7-d 一星不断成长与钻石缩小射线：逐颗 −2、−2、−2、−3、−3", PAIR, "C36 C37:d", s="42", plan={"pipDeltaByDie": [-2, -2, -2, -3, -3]},
        tag="7-d成长与射线净值")

    # ---- §11-b several enchantments on one card (hand-computed) ----
    add("11-b 钻石稳稳乘数带基础分、加成附魔：+15 基础分、+1.5 加成：32×2.5×10.5=840", PAIR, "C46:d:e=base10+mult2", s="840",
        chk={"enchantBaseAdd": 15, "enchantAdditiveCount": 1}, tag="11-b:2个附魔")
    add("11-b 钻石稳稳乘数带三个附魔（再加投掷）：得分同上，每手投掷 4 次：840", PAIR, "C46:d:e=base10+mult2+roll1", s="840",
        chk={"enchantBaseAdd": 15}, tag="11-b:3个附魔")
    add("11-b 钻石稳稳乘数带四个附魔（不占栏位、基础分、加成、提交）：840，本关 4 次提交", PAIR, "C46:d:e=slotless+base10+mult2+submit1", s="840",
        tag="11-b:4个附魔")
    add("11-b 钻石稳稳乘数带五个附魔：每种在这张卡上只算一次：840", PAIR, "C46:d:e=slotless+base10+mult2+submit1+roll1", s="840",
        tag="11-b:5个附魔")
    add("11-b 一星稳稳乘数带五个附魔（无尽）：(17+15)×2.5×(1+2+1.5)=360", PAIR, "C46:e=slotless+base10+mult2+submit1+roll1", s="360",
        tag="11-b:一星5个附魔")
    add("11-b 沉默：五个附魔里基础分、加成、提交、投掷都不算，不占栏位照常：42.5×9=382.5", PAIR, "C46:d:e=slotless+base10+mult2+submit1+roll1",
        mod="B06", s="382", chk={"enchantBaseAdd": 0, "enchantAdditiveCount": 0}, tag="11-b:沉默")
    add("11-b 不计分卡（再来三次）带三个附魔：不占栏位、提交、投掷；不计分：42.5，本关 4 次提交、每手 4 次投掷", PAIR, "C05:e=slotless+submit1+roll1",
        s="42", tag="11-b:不计分卡3个附魔")
    add("11-b 百变模仿不复制附魔：一星模仿复制带基础分、加成附魔的钻石稳稳乘数：模仿 +2，钻石 +8 与两种附魔各一次：32×2.5×12.5=1000", PAIR,
        "C41 C46:d:e=base10+mult2", s="1000", chk={"enchantBaseAdd": 15, "enchantAdditiveCount": 1}, tag="11-b:模仿不复制附魔")

    # ---- per card: the diamond triggering (and, for linear A / B cards, four one-star copies giving the same score) ----
    scoring = ordered(set(SCEN))
    for card in scoring:
        dice_text, companions, mods, kw = SCEN[card]
        token = f"{card}:d" + (f":{mods}" if mods else "")
        c_text = (token + " " + companions).strip()
        case, info = add(f"钻石 {card}：触发场景（{dice_text}{'，同场 ' + companions if companions else ''}）", dice_text, c_text,
                         tag=(f"钻石:{card}:hit",), **kw)
        if "ctl_01" not in info["triggered"]:
            mismatches.append(f"{case['id']}: the diamond {card} does not trigger in its scenario")
        if card not in CLASS_U | CLASS_X and card not in SESSION_ONLY:  # the A and B classes
            four = " ".join([f"{card}" + (f":{mods}" if mods else "")] * 4)
            four_inp = snapshot(dice_text, (four + " " + companions).strip(), debug=True, case_id=f"{case['id']}x4", **kw)
            four_score = score(four_inp, cfg)[0]["score"]
            case["crossChecks"] = {"fourOneStarCopiesScore": four_score}
            if four_score != case["expected"]["score"]:
                mismatches.append(f"{case['id']}: diamond {card} scores {case['expected']['score']}, four one-star copies {four_score} (A1)")
        # The non-triggering case: a natural miss (first hand of MISS_HANDS where the diamond does not trigger), else disabled.
        found = None
        if card not in ALWAYS and card not in DIAMOND_ONLY_SCORING and card != "C41":
            for hand in MISS_HANDS:
                try:
                    inp = snapshot(hand, token, case_id="probe")
                except ValueError:
                    continue
                if "ctl_01" not in score(inp, cfg)[1]["triggered"]:
                    found = hand
                    break
        if card == "C41":
            add("钻石 C41：没有右邻，没有可复制的技能", PAIR, "C46 C41:d", tag=(f"钻石:{card}:miss",))
        elif found:
            add(f"钻石 {card}：不触发（{found}）", found, token, tag=(f"钻石:{card}:miss",))
        else:
            add(f"钻石 {card}：被缴械抽中，本手没有技能", PAIR, token + " C46", mod="B25", pick=0, tag=(f"钻石:{card}:miss",))

    # ---- §14-c / brief: ten cards per class after growth and under a boss halving ----
    halving = {"A": "B35", "B": "B39", "U": "B29"}
    for cls, members in SAMPLES.items():
        for card in members:
            dice_text, companions, mods, kw = SCEN[card]
            c_rest = (" " + companions) if companions else ""
            growth_mods = {"C08": "g=90", "C11": "g=300", "C18": "g=150", "C51": "g=160:k=100", "C55": "g=9:k=12", "C57": "g=160",
                           "C83": "g=450", "C135": "g=25", "C148": "g=30", "C161": "g=125", "C54": "g=55:k=20", "C58": "g=75:k=10",
                           "C100": "g=21:k=10", "C125": "g=101"}
            if card in growth_mods:
                add(f"{cls} 类抽样 {card} 钻石 成长后（{growth_mods[card]}）", dice_text, f"{card}:d:{growth_mods[card]}{c_rest}",
                    tag=(f"抽样:{cls}:成长后", f"钻石成长后:{card}"), **kw)
            mod_ = halving[cls] if card not in UNIQUE_GROWTH else "B35"
            token = f"{card}:d:{growth_mods[card]}" if card in growth_mods else f"{card}:d" + (f":{mods}" if mods else "")
            kw2 = {k: v for k, v in kw.items() if k != "kind"}
            add(f"{cls} 类抽样 {card} 钻石 被首领减半（{mod_}）", dice_text, token + c_rest, mod=mod_, tag=(f"抽样:{cls}:减半", f"钻石减半:{card}"), **kw2)

    # ---- R10 (§7-e): one diamond against three one-star copies, same hand and the same other cards (debug runs) ----
    def metric(name, card, inp, exp):
        plan = exp["afterScorePlan"]
        mine = [f for f in plan["faceChanges"] if f["sourceId"] == card]
        if name == "score": return int(exp["score"])
        if name == "earnedGold": return plan["earnedGold"]
        if name == "copiedDice": return len(plan["copyFirstToIndices"])
        if name == "redSpreadDice": return len(plan["redSpreadIndices"])
        if name == "dyedDice": return len(plan["dyeAllFacesRedIndices"])
        if name == "requiredLength": return exp["straightRequiredLength"]
        if name == "pipChange": return sum(abs(v) for v in plan["pipDeltaByDie"])
        if name == "blueSpreadDice": return len(plan["blueSpreadIndices"])
        if name == "upgradeApplied": return plan["upgradeApplied"]
        if name == "facesChanged": return len({(f["dieId"], f["faceId"]) for f in mine})
        if name == "upFaceWeightAfter":
            total = 0
            for i, d in enumerate(inp["dice"]):
                w = d.get("upFaceWeight", 1)
                for f in mine:
                    if f["dieId"] == d["dieId"]:
                        w = cfg["maxFaceWeight"] if f["kind"] == "weightSet" else min(cfg["maxFaceWeight"], w + f["amount"])
                total += w
            return total
        if name == "poolPipAfter":
            total = 0
            for d in inp["pool"]:
                v = d["pip"]
                for f in mine:
                    if f["dieId"] == d["dieId"]:
                        v = cfg["maxPipValue"] if f["kind"] == "pipSet" else min(cfg["maxPipValue"], v + f["amount"])
                total += v
            return total
        raise ValueError(name)

    def pair(card, dice_text, companions, mods, kw, situation, number):
        token = card + (f":{mods}" if mods else "")
        rest = (" " + companions) if companions else ""
        pair_id = f"R10-{card}-{number}"
        three_case, _ = add(f"R10 {card} 三张一星（{situation}，{dice_text}）", dice_text, f"{token} {token} {token}{rest}", debug=True,
                            tag=(f"R10:{card}", "R10:三张"), meta={"r10": {"pair": pair_id, "role": "three"}}, **kw)
        diamond_case, _ = add(f"R10 {card} 一张钻石（{situation}，{dice_text}）", dice_text, f"{card}:d" + (f":{mods}" if mods else "") + rest,
                              debug=True, tag=(f"R10:{card}", "R10:钻石"), meta={"r10": {"pair": pair_id, "role": "diamond"}}, **kw)
        rows = []
        for name, better in [("score", "higher")] + R10_METRICS.get(card, []):
            t_ = metric(name, card, three_case["input"], three_case["expected"])
            d_ = metric(name, card, diamond_case["input"], diamond_case["expected"])
            if better == "higher":
                relation = "更强" if d_ > t_ else "持平" if d_ == t_ else "更弱"
            else:
                relation = "更强" if d_ < t_ else "持平" if d_ == t_ else "更弱"
            rows.append({"metric": name, "better": better, "three": t_, "diamond": d_, "relation": relation})
        holds = all(r["relation"] != "更弱" for r in rows)
        overall = "更弱" if not holds else "更强" if any(r["relation"] == "更强" for r in rows) else "持平"
        verdict = {"pair": pair_id, "card": card, "situation": situation, "metrics": rows, "diamondAtLeastThree": holds, "relation": overall,
                   "threeCaseId": three_case["id"], "diamondCaseId": diamond_case["id"]}
        for c_, role in ((three_case, "three"), (diamond_case, "diamond")):
            c_["r10"] = dict(verdict, role=role)
        r10.append(verdict)

    r10_cards = [c for c in ordered(set(SCEN)) if c not in CLASS_U and c not in R10_EXEMPT and c != "C41"]
    for card in r10_cards:
        dice_text, companions, mods, kw = SCEN[card]
        pair(card, dice_text, companions, mods, kw, "触发场景", 1)
        if card in R10_TIES:
            tie_dice, tie_kw = R10_TIES[card]
            pair(card, tie_dice, companions, mods, tie_kw, "持平场景", 2)
    # 7-e: enchantments count by the merged diamond (A18): three copies with base10, mult2, roll1 against a diamond with all three.
    pair("C46", PAIR, "", "", {}, "触发场景，附魔按合成后的钻石卡", 3)
    # the three copies carry one enchantment each (replace the plain tokens of the pair just built)
    three, diamond_ = cases[-2], cases[-1]
    for k, e in enumerate(("base10", "mult2", "roll1")):
        three["input"]["controllers"][k]["enchantmentIds"] = [e]
        three["input"]["controllers"][k]["enchantmentId"] = e
    diamond_["input"]["controllers"][0]["enchantmentIds"] = ["base10", "mult2", "roll1"]
    diamond_["input"]["controllers"][0]["enchantmentId"] = "base10"
    for c_ in (three, diamond_):
        c_["input"]["rollsUsed"] += 1   # the roll1 enchantment gives this hand a fourth roll; all four were used
        validate(c_["id"], c_["input"], cfg)
        c_["expected"], infos[cases.index(c_)] = score(c_["input"], cfg)
    rows = [{"metric": "score", "better": "higher", "three": int(three["expected"]["score"]), "diamond": int(diamond_["expected"]["score"])}]
    rows[0]["relation"] = "更强" if rows[0]["diamond"] > rows[0]["three"] else "持平" if rows[0]["diamond"] == rows[0]["three"] else "更弱"
    verdict = dict(r10[-1], metrics=rows, diamondAtLeastThree=rows[0]["relation"] != "更弱", relation=rows[0]["relation"])
    r10[-1] = verdict
    for c_, role in ((three, "three"), (diamond_, "diamond")):
        c_["r10"] = dict(verdict, role=role)
        c_["description"] += "：三张各带基础分、加成、投掷附魔之一；钻石带全部三个"

    if mismatches:
        raise ValueError("hand-computed expectations disagree with the reference scorer:\n  " + "\n  ".join(mismatches))
    return cases, infos, r10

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


V116_FUNCTION_TAGS = {
    "handCapacity": ["钻石增加提交", "钻石大量提交", "钻石配简化提交与窄门", "模仿钻石增加提交", "R10:C21:持平", "R10:C21:更强", "R10:C22:持平", "R10:C22:更强"],
    "requiredStraightLength": ["钻石", "混持", "R10:C29:持平"],
    "altarGrowth": ["钻石卖出"],
    "sellPrice": [f"{k}个附魔" for k in range(6)] + ["一星", "钻石", "回收大王一星", "回收大王钻石", "回收大王卖自己", "本店取得", "非本店取得",
                                                     "合成当店上限", "基金", "聚宝盆", "养成", "买进再卖出不赚"],
    "mergeResult": ["成长卡状态各异", "追赶与已成长分开取", "昙花一现", "附魔重复折现", "五种折现金额", "基金与卖价加成相加", "养成取最大", "其余取最左"],
    # W6 (2026-12-14): the "10.2-e例" cases left with the calibrated curve (D3 ends at 2.6 亿, the example is on 1.16 亿);
    # the example is checked in the spot checks below on a fixed B(0).
    "endlessTargets": [f"D{d}" for d in range(1, 6)],
    "freeUnlocksPerHand": ["没有", "一星", "钻石", "混持取最大", "两张一星不相加", "模仿", "失效"],
    "grantCount": [f"{c}:{s}" for c in GRANT_KEYS for s in ("一星", "钻石")]
                  + ["R10:C110:持平", "R10:C110:更强", "R10:C116:持平", "R10:C116:更强", "R10:C114:持平", "R10:C114:更强"],
    "mercenaryDice": ["一星", "钻石", "R10:C136:持平", "R10:C136:更强"],
    "giftOffer": ["C111:一星", "C111:钻石", "C113:一星", "C113:钻石", "混持", "道具栏限制"],
    "biasShift": ["R10:C34:持平", "R10:C34:更强", "R10:C35:持平", "R10:C35:更强", "净值"],
}


def carried_vectors(cfg, content):
    """The function and keychain vectors of GoldenScoresV115.json: inputs, ids, descriptions and tags carried, expected
    recomputed under p1.1.6 (the comparison with the V115 values is done in verify, like the cases)."""
    functions = {}
    for name, entries in content["functions"].items():
        require(name in FUNCTIONS, f"unknown carried function {name}")
        out = []
        for e in entries:
            require(set(e["input"]) == FUNCTION_INPUT_KEYS[name], f"{e['id']}: carried input fields")
            out.append({"id": e["id"], "description": f"V115 向量 {e['id']} 按 p1.1.6 重算。原说明：{e['description']}", "tags": list(e["tags"]),
                        "handChecked": e["handChecked"], "input": copy.deepcopy(e["input"]), "expected": FUNCTIONS[name](cfg, e["input"])})
        functions[name] = out
    unlock = [{"id": e["id"], "description": e["description"], "tags": list(e["tags"]), "handChecked": e["handChecked"],
               "input": copy.deepcopy(e["input"]), "expected": run_unlock(e["input"]["state"], e["input"]["commands"])} for e in content["unlock"]]
    return functions, unlock


def build_functions(cfg, content):
    """The carried p1.1.5 vectors and the new p1.1.6 ones. Every new expected value is written out by hand and compared."""
    out, unlock = carried_vectors(cfg, content)
    for name in FUNCTIONS:
        out.setdefault(name, [])
    mismatches = []
    counters = Counter({name: len(entries) for name, entries in out.items()})

    def put(kind, desc, inp, want, tag=()):
        counters[kind] += 1
        case_id = f"{FUNCTION_PREFIX[kind]}-{counters[kind]:02d}"
        require(FUNCTION_INPUT_KEYS[kind] <= set(inp) <= FUNCTION_INPUT_KEYS[kind] | FUNCTION_OPTIONAL_KEYS.get(kind, set()), f"{case_id}: input fields")
        got = FUNCTIONS[kind](cfg, inp)
        for key, value in want.items():
            if got[key] != value:
                mismatches.append(f"{case_id} {desc}: hand-computed {key}={value!r}, reference gives {got[key]!r}")
        out[kind].append({"id": case_id, "description": desc, "tags": [tag] if isinstance(tag, str) else list(tag),
                          "handChecked": bool(want), "input": inp, "expected": got})

    # handCapacity with stars (DIAMOND_PARAMS C21 / C22, A7): 5 + the summed deltas, clamped once to 1..8.
    def hcap(spec, mod="", items=0, debug=False):
        controllers = []
        for i, token in enumerate(spec.split()):
            head, *mods = token.split(":")
            controllers.append({"instanceId": f"ctl_{i + 1:02d}", "definitionId": head, "alive": True, "star": 2 if "d" in mods else 1})
        order = [c["instanceId"] for c in controllers]
        bind = {c["instanceId"]: (order[k + 1] if k + 1 < len(order) else None) for k, c in enumerate(controllers) if c["definitionId"] == "C41"}
        return {"controllers": controllers, "bindings": bind, "stageDisabledIds": [], "handDisabledIds": [], "modifierId": mod,
                "itemCapacityBonus": items, "debug": debug}

    cap = lambda before, after=None: {"beforeItems": before, "capacity": before if after is None else after}  # noqa: E731
    put("handCapacity", "钻石增加提交：5 + 4 = 9，上限 8 格", hcap("C21:d"), cap(8), "钻石增加提交")
    put("handCapacity", "钻石增加提交与简化提交：5 + 4 − 1 = 8 格", hcap("C21:d C09"), cap(8), ("钻石增加提交", "钻石配简化提交与窄门"))
    put("handCapacity", "钻石增加提交、简化提交、窄门：5 + 4 − 1 − 1 = 7 格（一星是 4 格）", hcap("C21:d C09", mod="B10"), cap(7),
        ("钻石增加提交", "钻石配简化提交与窄门"))
    put("handCapacity", "一星增加提交、简化提交、窄门：5 + 1 − 1 − 1 = 4 格", hcap("C21 C09", mod="B10"), cap(4), "钻石配简化提交与窄门")
    put("handCapacity", "钻石大量提交：5 + 8 = 13，上限 8 格", hcap("C22:d"), cap(8), "钻石大量提交")
    put("handCapacity", "钻石大量提交、简化提交、窄门：5 + 8 − 2 = 11，上限 8 格（一星是 5 格）", hcap("C22:d C09", mod="B10"), cap(8),
        ("钻石大量提交", "钻石配简化提交与窄门"))
    put("handCapacity", "一星大量提交、简化提交、窄门：5 + 2 − 2 = 5 格", hcap("C22 C09", mod="B10"), cap(5), "钻石配简化提交与窄门")
    put("handCapacity", "一星百变模仿复制钻石增加提交、窄门、简化提交：模仿 +1、钻石 +4：5 + 5 − 2 = 8 格", hcap("C41 C21:d C09", mod="B10"), cap(8),
        "模仿钻石增加提交")
    put("handCapacity", "钻石百变模仿复制一星增加提交、窄门、简化提交：按目标星级 +1：5 + 2 − 2 = 5 格", hcap("C41:d C21 C09", mod="B10"), cap(5),
        "模仿钻石增加提交")
    put("handCapacity", "R10 三张一星增加提交（调试局）：5 + 3 = 8 格", hcap("C21 C21 C21", debug=True), cap(8), "R10:C21:持平")
    put("handCapacity", "R10 一张钻石增加提交（调试局）：5 + 4 = 9 → 8 格，与三张持平", hcap("C21:d", debug=True), cap(8), "R10:C21:持平")
    put("handCapacity", "R10 三张一星增加提交、窄门（调试局）：5 + 3 − 1 = 7 格", hcap("C21 C21 C21", mod="B10", debug=True), cap(7), "R10:C21:更强")
    put("handCapacity", "R10 一张钻石增加提交、窄门（调试局）：5 + 4 − 1 = 8 格，强于三张", hcap("C21:d", mod="B10", debug=True), cap(8), "R10:C21:更强")
    put("handCapacity", "R10 三张一星大量提交（调试局）：5 + 6 = 11 → 8 格", hcap("C22 C22 C22", debug=True), cap(8), "R10:C22:持平")
    put("handCapacity", "R10 一张钻石大量提交（调试局）：13 → 8 格，与三张持平", hcap("C22:d", debug=True), cap(8), "R10:C22:持平")
    put("handCapacity", "R10 三张一星大量提交、五张简化提交（调试局）：5 + 6 − 5 = 6 格", hcap("C22 C22 C22 C09 C09 C09 C09 C09", debug=True), cap(6),
        "R10:C22:更强")
    put("handCapacity", "R10 一张钻石大量提交、五张简化提交（调试局）：5 + 8 − 5 = 8 格，强于三张", hcap("C22:d C09 C09 C09 C09 C09", debug=True), cap(8),
        "R10:C22:更强")

    # requiredStraightLength with a diamond: 5 - (k1 x 1 + k2 x 3), at least 2.
    sl = lambda k, d: {"c29Sources": k, "c29DiamondSources": d}  # noqa: E731
    put("requiredStraightLength", "一张钻石简单顺子：5 − 3 = 2", sl(0, 1), {"requiredLength": 2}, ("钻石", "R10:C29:持平"))
    put("requiredStraightLength", "三张一星简单顺子：5 − 3 = 2（与一张钻石持平）", sl(3, 0), {"requiredLength": 2}, "R10:C29:持平")
    put("requiredStraightLength", "钻石与一星简单顺子：5 − 3 − 1 = 1，最少 2", sl(1, 1), {"requiredLength": 2}, "混持")
    put("requiredStraightLength", "两张钻石：最少 2", sl(0, 2), {"requiredLength": 2}, "钻石")

    # altarGrowth (§2.6-b): a sold diamond's base price x3.
    ag = lambda card, enchant="none", star=2: {"soldDefinitionId": card, "enchantmentId": enchant, "soldStar": star}  # noqa: E731
    put("altarGrowth", "卖钻石少就是多（3 金 ×3 = 9）：+0.36", ag("C10"), {"growthDelta": 36}, "钻石卖出")
    put("altarGrowth", "卖带加成附魔的钻石稳稳乘数：5 × 3 = 15，附魔不计：+0.60", ag("C46", "mult2"), {"growthDelta": 60}, "钻石卖出")
    put("altarGrowth", "卖钻石祭坛本身：不增加", ag("C100"), {"growthDelta": 0}, "钻石卖出")
    put("altarGrowth", "卖一星少就是多（写明 soldStar 1）：+0.12", ag("C10", star=1), {"growthDelta": 12})

    # sellPrice (§2.6): list = base x (3 if diamond) + premiums; recycle = list // 2 (at least 1) or the full list with a 回收大王
    # for a card not acquired in this shop; + 聚宝盆 + fund + cultivation // 4; capped at the paid price / the merge sum.
    def sp(card, star=1, ench=(), bonus=0, fund=0, cult=0, here=False, paid=None, kings=(), merged=None):
        return {"definitionId": card, "star": star, "enchantmentIds": list(ench), "saleBonus": bonus, "fund": fund, "cultivationFacesChanged": cult,
                "acquiredThisShop": here, "paidPrice": paid, "otherRecycleKingStars": list(kings), "mergedThisShopFrom": merged}

    def part(card, ench=(), here=False, paid=None):
        return {"definitionId": card, "star": 1, "enchantmentIds": list(ench), "saleBonus": 0, "fund": 0, "cultivationFacesChanged": 0,
                "acquiredThisShop": here, "paidPrice": paid}

    sale = lambda listp, recycle, sale_, extra=0: {"listPrice": listp, "recyclePrice": recycle, "salePrice": sale_, "extraGold": extra}  # noqa: E731
    put("sellPrice", "一星稳稳乘数（5 金）：5 // 2 = 2", sp("C46"), sale(5, 2, 2), ("一星", "0个附魔", "非本店取得"))
    put("sellPrice", "钻石稳稳乘数：标价 3 × 5 = 15，回收 7", sp("C46", 2), sale(15, 7, 7), ("钻石", "0个附魔"))
    enchant_steps = [("slotless",), ("slotless", "base10"), ("slotless", "base10", "mult2"), ("slotless", "base10", "mult2", "submit1"),
                     ("slotless", "base10", "mult2", "submit1", "roll1")]
    lists = [9 + 5, 9 + 7, 9 + 12, 9 + 16, 9 + 19]
    for k, (ench, listp) in enumerate(zip(enchant_steps, lists), start=1):
        put("sellPrice", f"钻石少就是多带 {k} 个附魔：9 + 加价 = {listp}，回收 {listp // 2}", sp("C10", 2, ench), sale(listp, listp // 2, listp // 2),
            (f"{k}个附魔", "钻石"))
    put("sellPrice", "一星稳稳乘数带五个附魔（无尽）：5 + 19 = 24，回收 12", sp("C46", 1, enchant_steps[-1]), sale(24, 12, 12), ("5个附魔", "一星"))
    put("sellPrice", "一星回收大王在场：钻石稳稳乘数按全价 15，没有另给的金币", sp("C46", 2, kings=[1]), sale(15, 15, 15, 0), ("回收大王一星", "非本店取得"))
    put("sellPrice", "钻石回收大王在场：钻石稳稳乘数全价 15，另给 3 金币（不计入卖价）", sp("C46", 2, kings=[2]), sale(15, 15, 15, 3),
        ("回收大王钻石", "非本店取得"))
    put("sellPrice", "钻石回收大王在场、本店 3 金买进的少就是多：本店取得仍按半价 1，不高于实付 3，不另给金币", sp("C10", here=True, paid=3, kings=[2]),
        sale(3, 1, 1, 0), ("回收大王钻石", "本店取得", "买进再卖出不赚"))
    put("sellPrice", "砍价后本店 1 金买进的稳稳乘数、一星回收大王：半价 2 封顶为实付 1", sp("C46", here=True, paid=1, kings=[1]), sale(5, 2, 1, 0),
        ("本店取得", "买进再卖出不赚", "回收大王一星"))
    put("sellPrice", "卖钻石回收大王自己（4 金 ×3 = 12）：按全价 12（G-10），自己不给 3 金币", sp("C140", 2), sale(12, 12, 12, 0), "回收大王卖自己")
    put("sellPrice", "另有钻石回收大王时卖一星回收大王：全价 4，另给 3", sp("C140", 1, kings=[2]), sale(4, 4, 4, 3), ("回收大王卖自己", "回收大王钻石"))
    put("sellPrice", "两张钻石回收大王在场：各给 3，共 6", sp("C46", 1, kings=[2, 2]), sale(5, 5, 5, 6), "回收大王钻石")
    merged = [part("C10"), part("C10"), part("C10", here=True, paid=2)]
    put("sellPrice", "合成当店：两张旧的一星少就是多各 1、本店 2 金买的第三张 1，合计 3；钻石标价 9 回收 4，封顶为 3",
        sp("C10", 2, merged=merged), dict(sale(9, 4, 3), mergedPartPrices=[1, 1, 1]), ("合成当店上限", "买进再卖出不赚"))
    put("sellPrice", "合成当店、钻石回收大王在场：两张旧的全价 3、3，第三张本店取得半价 1，合计 7；钻石全价 9 封顶为 7，另给 3",
        sp("C10", 2, kings=[2], merged=merged), dict(sale(9, 9, 7, 3), mergedPartPrices=[3, 3, 1]), ("合成当店上限", "回收大王钻石"))
    put("sellPrice", "钻石成长基金过了 2 关（基金 24）：12 // 2 + 24 = 30", sp("C52", 2, fund=24), sale(12, 6, 30), ("基金", "钻石"))
    put("sellPrice", "一星成长基金过了 2 关（基金 6）：2 + 6 = 8", sp("C52", 1, fund=6), sale(4, 2, 8), ("基金", "一星"))
    put("sellPrice", "钻石稳稳乘数、聚宝盆累计 +4：7 + 4 = 11", sp("C46", 2, bonus=4), sale(15, 7, 11), "聚宝盆")
    price117 = definition(cfg, "C117")["buyPrice"]
    put("sellPrice", f"钻石点金手（养成卡，{price117} 金 ×3）、已改写 9 个面：{3 * price117 // 2} + 2", sp("C117", 2, cult=9),
        sale(3 * price117, 3 * price117 // 2, 3 * price117 // 2 + 2), "养成")

    # mergeResult (§3-d, 3-e).
    def mc(i, card="C08", g=0, k=0, ench=(), bonus=0, fund=0, cult=0, color="", star_pip=0):
        return {"instanceId": f"ctl_{i:02d}", "definitionId": card, "star": 1, "enchantmentIds": list(ench), "growth": g, "growthCatchup": k,
                "saleBonus": bonus, "fund": fund, "cultivationFacesChanged": cult, "activeColor": color, "starPip": star_pip}

    put("mergeResult", "少数派三张：已成长 0.6、0.3、0.9：取 0.9（第三张），钻石读数 4 × 2.9 = 11.6，三张合计 7.8；减半时 9.8 对 6.9",
        {"cards": [mc(1, g=60), mc(3, g=30), mc(4, g=90)]},
        {"keptInstanceId": "ctl_01", "removedInstanceIds": ["ctl_03", "ctl_04"], "growth": 90, "growthFrom": "ctl_04", "growthCatchup": 0,
         "readings": {"diamond": 1160, "threeSum": 780, "diamondHalved": 980, "threeSumHalved": 690}, "enchantmentIds": [], "cashOutGold": 0},
        ("成长卡状态各异", "其余取最左"))
    put("mergeResult", "人员流动三张：(成长 0.8, 追赶 0.5)、(1.6, 0)、(0, 1.0)：已成长取 1.6（第二张）、追赶取 1.0（第三张）；读数 4 × 3.6 = 14.4 对 6.9，"
        "减半 11.2 对 5.7", {"cards": [mc(2, "C51", 80, 50), mc(5, "C51", 160, 0), mc(6, "C51", 0, 100)]},
        {"growth": 160, "growthFrom": "ctl_05", "growthCatchup": 100, "growthCatchupFrom": "ctl_06",
         "readings": {"diamond": 1440, "threeSum": 690, "diamondHalved": 1120, "threeSumHalved": 570}}, ("追赶与已成长分开取", "成长卡状态各异"))
    put("mergeResult", "昙花一现三张：已过 2、1、3 关：取最少的 1（第二张）", {"cards": [mc(1, "C141", 2), mc(2, "C141", 1), mc(3, "C141", 3)]},
        {"growth": 1, "growthFrom": "ctl_02", "growthCatchup": 0, "readings": None}, "昙花一现")
    put("mergeResult", "附魔：基础分、基础分、加成：留基础分与加成，重复的基础分折 2 // 2 = 1 金币",
        {"cards": [mc(1, "C46", ench=["base10"]), mc(2, "C46", ench=["base10"]), mc(3, "C46", ench=["mult2"])]},
        {"enchantmentIds": ["base10", "mult2"], "cashOut": [{"enchantmentId": "base10", "fromInstanceId": "ctl_02", "gold": 1}], "cashOutGold": 1},
        "附魔重复折现")
    put("mergeResult", "附魔：三张都不占栏位：留一个，另两个各折 5 // 2 = 2，共 4", {"cards": [mc(1, "C46", ench=["slotless"]), mc(2, "C46", ench=["slotless"]),
                                                                                         mc(3, "C46", ench=["slotless"])]},
        {"enchantmentIds": ["slotless"], "cashOutGold": 4}, "附魔重复折现")
    every = ["slotless", "base10", "mult2", "submit1", "roll1"]
    put("mergeResult", "3-e 五种折现金额（无尽里两张各带五种）：不占栏位 2、基础分 1、加成 2、提交 2、投掷 1，共 8",
        {"cards": [mc(1, "C46", ench=every), mc(2, "C46", ench=every), mc(3, "C46")]},
        {"enchantmentIds": every, "cashOut": [{"enchantmentId": e, "fromInstanceId": "ctl_02", "gold": g} for e, g in zip(every, (2, 1, 2, 2, 1))],
         "cashOutGold": 8}, "五种折现金额")
    put("mergeResult", "附魔按获得顺序：投掷、提交 / 加成 / 提交、基础分：留投掷、提交、加成、基础分，重复的提交折 2",
        {"cards": [mc(1, "C46", ench=["roll1", "submit1"]), mc(2, "C46", ench=["mult2"]), mc(3, "C46", ench=["submit1", "base10"])]},
        {"enchantmentIds": ["roll1", "submit1", "mult2", "base10"], "cashOutGold": 2}, "附魔重复折现")
    put("mergeResult", "成长基金三张：基金 3、6、9 相加 18；聚宝盆累计 1、2、0 相加 3", {"cards": [mc(1, "C52", bonus=1, fund=3), mc(2, "C52", bonus=2, fund=6),
                                                                                       mc(3, "C52", fund=9)]},
        {"fund": 18, "saleBonus": 3}, "基金与卖价加成相加")
    put("mergeResult", "点金手三张（养成卡）：改写计数 4、8、2 取最大 8", {"cards": [mc(1, "C117", cult=4), mc(2, "C117", cult=8), mc(3, "C117", cult=2)]},
        {"cultivationFacesChanged": 8}, "养成取最大")
    put("mergeResult", "飘忽不定三张：当前颜色红、蓝、蓝：取最左的红", {"cards": [mc(1, "C45", color="red"), mc(2, "C45", color="blue"), mc(3, "C45", color="blue")]},
        {"activeColor": "red", "otherStateFrom": "ctl_01"}, "其余取最左")
    put("mergeResult", "客串明星三张：明星点数 5、2、6：取最左的 5", {"cards": [mc(1, "C137", star_pip=5), mc(2, "C137", star_pip=2), mc(3, "C137", star_pip=6)]},
        {"starPip": 5}, "其余取最左")
    put("mergeResult", "少数派三张已成长相同（0.3、0.3、0.3）：取最左", {"cards": [mc(1, g=30), mc(2, g=30), mc(3, g=30)]}, {"growthFrom": "ctl_01"}, "成长卡状态各异")

    # endlessTargets (§10.2): five tiers x the first 20 groups, B(0) from the configuration. The 10.2-e worked example
    # (B(0) = 116,000,000) is a spot check on a fixed B(0) since W6 moved the D3 curve (2026-12-14).
    for d in cfg["difficulties"]:
        for c in range(1, 21):
            want = {}
            tags = [d["id"]]
            put("endlessTargets", f"{d['id']} 无尽第 {c} 组：普通、高压（含 ×1.5 加码）、首领三关的目标", {"difficultyId": d["id"], "group": c}, want, tags)

    # freeUnlocksPerHand (7-d 回心转意): the largest of the effective sources (one star 1, diamond 2), copies do not add up.
    def fu(spec, disabled=()):
        controllers = []
        for i, token in enumerate(spec.split()):
            head, *mods = token.split(":")
            controllers.append({"instanceId": f"ctl_{i + 1:02d}", "definitionId": head, "alive": True, "star": 2 if "d" in mods else 1})
        order = [c["instanceId"] for c in controllers]
        bind = {c["instanceId"]: (order[k + 1] if k + 1 < len(order) else None) for k, c in enumerate(controllers) if c["definitionId"] == "C41"}
        return {"controllers": controllers, "bindings": bind, "disabledIds": list(disabled)}

    put("freeUnlocksPerHand", "没有回心转意：0", fu("C46"), {"freeUnlocks": 0}, "没有")
    put("freeUnlocksPerHand", "一星回心转意：每手 1 次", fu("C154"), {"freeUnlocks": 1}, "一星")
    put("freeUnlocksPerHand", "钻石回心转意：每手 2 次", fu("C154:d"), {"freeUnlocks": 2}, "钻石")
    put("freeUnlocksPerHand", "一星与钻石同时持有：取最大 2（不是 3）", fu("C154 C154:d"), {"freeUnlocks": 2, "sourceIds": ["ctl_01", "ctl_02"]}, "混持取最大")
    put("freeUnlocksPerHand", "两张一星：仍是 1", fu("C154 C154"), {"freeUnlocks": 1}, "两张一星不相加")
    put("freeUnlocksPerHand", "一星百变模仿复制钻石回心转意：模仿读 1，钻石 2，取 2", fu("C41 C154:d"), {"freeUnlocks": 2}, "模仿")
    put("freeUnlocksPerHand", "钻石回心转意被缴械抽中、另有一星：1", fu("C154:d C154", ["ctl_01"]), {"freeUnlocks": 1, "sourceIds": ["ctl_02"]}, "失效")

    # grantCount: each card one star and diamond; the R10 tie-list counts (three one-star copies against one diamond).
    gcv = lambda card, stars, room=None: {"cardId": card, "stars": list(stars), "room": room}  # noqa: E731
    one_star_values = {"C05": 3, "C110": 1, "C114": 1, "C116": 1, "C52": 3, "C95": 3, "C96": 25, "C97": 3, "C99": 1, "C133": 4, "C98": -1,
                       "C112": 1, "C131": 1, "C115": 1, "C120": 1, "C121": 1}
    diamond_values = {"C05": 12, "C110": 4, "C114": 4, "C116": 4, "C52": 12, "C95": 12, "C96": 100, "C97": 12, "C99": 4, "C133": 16, "C98": -4,
                      "C112": 4, "C131": 4, "C115": 4, "C120": 4, "C121": 4}
    for card in GRANT_KEYS:
        put("grantCount", f"{card} 一星：每个来源 {one_star_values[card]}", gcv(card, [1]), {"asked": one_star_values[card]}, f"{card}:一星")
        put("grantCount", f"{card} 钻石：{diamond_values[card]}", gcv(card, [2]), {"asked": diamond_values[card]}, f"{card}:钻石")
    for card, tie_room, more_room, label in (("C110", 3, 5, "道具栏空位"), ("C116", 2, 5, "8 − 永久骰"), ("C114", 2, 6, "可以附魔的其他卡")):
        put("grantCount", f"R10 {card} 三张一星、{label} {tie_room}：3 → {tie_room}", gcv(card, [1, 1, 1], tie_room), {"granted": tie_room}, f"R10:{card}:持平")
        put("grantCount", f"R10 {card} 一张钻石、{label} {tie_room}：4 → {tie_room}，与三张持平", gcv(card, [2], tie_room), {"granted": tie_room}, f"R10:{card}:持平")
        put("grantCount", f"R10 {card} 三张一星、{label} {more_room}：3", gcv(card, [1, 1, 1], more_room), {"granted": 3}, f"R10:{card}:更强")
        put("grantCount", f"R10 {card} 一张钻石、{label} {more_room}：4，强于三张", gcv(card, [2], more_room), {"granted": 4}, f"R10:{card}:更强")
    put("grantCount", "砍价高手：三张一星 −3、钻石 −4，标价 6 的卡最多降 5", gcv("C98", [2], 5), {"asked": -4})

    # mercenaryDice (DIAMOND_PARAMS C136): temporary cap 4 with a diamond (3 otherwise), total 10.
    md = lambda stars, temp, active: {"stars": list(stars), "temporaryDice": temp, "activeDice": active}  # noqa: E731
    put("mercenaryDice", "一星雇佣兵：入关 1 颗", md([1], 0, 5), {"temporaryDiceCap": 3, "granted": 1}, "一星")
    put("mercenaryDice", "钻石雇佣兵：4 颗，临时骰上限 4", md([2], 0, 5), {"temporaryDiceCap": 4, "granted": 4}, "钻石")
    put("mercenaryDice", "R10 三张一星雇佣兵（调试局）：3 颗（临时骰上限 3）", md([1, 1, 1], 0, 5), {"granted": 3}, "R10:C136:更强")
    put("mercenaryDice", "R10 一张钻石雇佣兵：4 颗，强于三张", md([2], 0, 5), {"granted": 4}, "R10:C136:更强")
    put("mercenaryDice", "R10 三张一星雇佣兵、已有 8 颗骰子：总数上限 10，只给 2", md([1, 1, 1], 0, 8), {"granted": 2}, "R10:C136:持平")
    put("mercenaryDice", "R10 一张钻石雇佣兵、已有 8 颗骰子：2，与三张持平", md([2], 0, 8), {"granted": 2}, "R10:C136:持平")

    # giftOffer (DIAMOND_PARAMS C111 / C113).
    go = lambda card, stars, room=None: {"cardId": card, "stars": list(stars), "room": room}  # noqa: E731
    put("giftOffer", "一星杂货郎：三选一", go("C111", [1], 3), {"choices": 3, "picks": 1}, "C111:一星")
    put("giftOffer", "钻石杂货郎：4 个全拿", go("C111", [2], 5), {"choices": 4, "picks": 4}, "C111:钻石")
    put("giftOffer", "钻石杂货郎、道具栏只空 2 格：拿 2", go("C111", [2], 2), {"choices": 4, "picks": 2}, ("C111:钻石", "道具栏限制"))
    put("giftOffer", "一星杂货郎与钻石同时持有：候选取最大 4，可领 1 + 4 = 5，不超过候选：4", go("C111", [1, 2], 5), {"choices": 4, "picks": 4}, "混持")
    put("giftOffer", "三张一星杂货郎：三选三", go("C111", [1, 1, 1], 5), {"choices": 3, "picks": 3}, "C111:一星")
    put("giftOffer", "一星铁匠铺：三选一", go("C113", [1]), {"choices": 3, "picks": 1}, "C113:一星")
    put("giftOffer", "钻石铁匠铺：4 项全拿", go("C113", [2]), {"choices": 4, "picks": 4}, "C113:钻石")

    # biasShift (DIAMOND_PARAMS C34 / C35): net points, capped at the non-target faces' probability.
    bs = lambda c34, c35, low, high: {"c34Stars": list(c34), "c35Stars": list(c35), "lowFacePoints": low, "highFacePoints": high}  # noqa: E731
    put("biasShift", "R10 标准骰（1–3、4–6 各 50 点）三张一星大数致胜：75 点封顶 50", bs([1, 1, 1], [], 50, 50), {"netPoints": 75, "shiftPoints": 50}, "R10:C34:持平")
    put("biasShift", "R10 标准骰一张钻石大数致胜：100 点封顶 50，与三张持平", bs([2], [], 50, 50), {"netPoints": 100, "shiftPoints": 50}, "R10:C34:持平")
    put("biasShift", "R10 1–3 占 83 点的骰子三张一星大数致胜：75", bs([1, 1, 1], [], 83, 17), {"shiftPoints": 75}, "R10:C34:更强")
    put("biasShift", "R10 1–3 占 83 点的骰子一张钻石大数致胜：83，强于三张", bs([2], [], 83, 17), {"shiftPoints": 83}, "R10:C34:更强")
    put("biasShift", "R10 标准骰三张一星小数出奇：−75 封顶 −50", bs([], [1, 1, 1], 50, 50), {"shiftPoints": -50}, "R10:C35:持平")
    put("biasShift", "R10 标准骰一张钻石小数出奇：−50，与三张持平", bs([], [2], 50, 50), {"shiftPoints": -50}, "R10:C35:持平")
    put("biasShift", "R10 4–6 占 83 点的骰子三张一星小数出奇：−75", bs([], [1, 1, 1], 17, 83), {"shiftPoints": -75}, "R10:C35:更强")
    put("biasShift", "R10 4–6 占 83 点的骰子一张钻石小数出奇：−83，强于三张", bs([], [2], 17, 83), {"shiftPoints": -83}, "R10:C35:更强")
    put("biasShift", "钻石大数致胜与一星小数出奇：净 75 点", bs([2], [1], 50, 50), {"netPoints": 75, "shiftPoints": 50}, "净值")

    if mismatches:
        raise ValueError("hand-computed function expectations disagree with the reference:\n  " + "\n  ".join(mismatches))
    return out, unlock


# ---- assembly, coverage, artifacts ---------------------------------------------------------------------------------

def build_all(cfg):
    content = load(SOURCE)
    new_cases, new_infos, r10 = build_new_cases(cfg)
    old_cases, old_infos, excluded, seen = carried_cases(cfg, content)
    functions, unlock = build_functions(cfg, content)
    shelf_vectors = build_shelf(cfg, content["shelf"])
    cases, infos = new_cases + old_cases, new_infos + old_infos
    require(len({c["id"] for c in cases}) == len(cases), "duplicate case ids")
    listed, unexpected = one_star_changes(content, cases, infos)
    vector_changes = [{"kind": name, "id": e["id"], "old": o["expected"], "new": e["expected"]}
                      for name, entries in content["functions"].items() for e, o in zip(functions[name], entries) if e["expected"] != o["expected"]]
    vector_changes += [{"kind": "unlock", "id": e["id"], "old": o["expected"], "new": e["expected"]}
                       for e, o in zip(unlock, content["unlock"]) if e["expected"] != o["expected"]]
    return {"cases": cases, "infos": infos, "excluded": excluded, "seen": seen, "functions": functions, "unlock": unlock,
            "shelf": shelf_vectors, "r10": r10, "oneStarChanges": listed, "unexpectedChanges": unexpected,
            "vectorChanges": vector_changes, "carriedShelf": content["shelf"]}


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


def v115_tags(case):
    """The tags a carried input had as a new case of GoldenScoresV115.json (the p1.1.5 coverage items)."""
    return list((case.get("derivedFrom") or {}).get("v115Tags", []))


def all_tags(case):
    """The tags of a case: its own (new cases), the V115 tags, and the tags its input carried in GoldenScoresV114.json."""
    origin = (case.get("derivedFrom") or {}).get("origin") or {}
    return list(case.get("tags", [])) + v115_tags(case) + list(origin.get("v114Tags", []))


def v112_tags_of(case):
    """The p1.1.2 coverage tags of an input that came through GoldenScoresV112.json -> V114 -> V115."""
    origin = (case.get("derivedFrom") or {}).get("origin") or {}
    deeper = origin.get("origin") or {}
    return list(deeper.get("v112Tags", []))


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
                if f"{card}:{kind}" not in v115_tags(c):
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
        tagged = [c for c in cases if f"减益:{tag}" in c.get("tags", []) + v115_tags(c)]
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
            out[card][kind] = [c["id"] for c in cases if f"{card}:{kind}" in v115_tags(c)]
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
                        "reason": "p1.1.6 规则下该卡的触发情况与 family 标签不符（输入保留，按 p1.1.6 计分）"})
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
    v115_items = Counter(t for c in cases for t in v115_tags(c))
    problems += [f"RULES_DELTA v115 item no longer carried: {t}" for t in V115_SPEC_TAGS if not v115_items[t]]
    carried_tags = Counter(t for c in cases for t in all_tags(c))
    problems += [f"p1.1.3 coverage item no longer carried: {t}" for t in SPEC11_SCORING_TAGS if not carried_tags[t]]
    old_tags = Counter(t for c in cases for t in v112_tags_of(c))
    problems += [f"p1.1.2 coverage item no longer carried: {t}" for t in V112_SPEC9_TAGS if not old_tags[t]]
    for name, wanted in REQUIRED_FUNCTION_TAGS.items():
        have = Counter(t for e in built["functions"][name] for t in e["tags"])
        problems += [f"{name}: no vector for {t}" for t in wanted if not have[t]]
    have = Counter(t for e in built["unlock"] for t in e["tags"])
    problems += [f"unlock: no vector for {t}" for t in REQUIRED_UNLOCK_TAGS if not have[t]]
    pairs = [(e["input"]["cycle"], e["input"]["seed"]) for e in built["shelf"] if "heldUniqueIds" not in e["input"]]
    if sorted(pairs) != sorted((c, s) for c in SHELF_CYCLES for s in SHELF_SEEDS): problems.append(f"shelf vectors {pairs}")
    if sum(1 for e in built["shelf"] if "heldUniqueIds" in e["input"]) != 2: problems.append("two held-unique shelf vectors")
    problems += v116_problems(cfg, built)
    return {"cards": table, "effects": effects}, problems


def diamond_card_rows(cfg, cases, infos):
    """For every card: the new cases that hold it as a diamond / as one star, and where the diamond triggers."""
    rows = {c["id"]: Counter() for c in cfg["controllers"]}
    for c, info in zip(cases, infos):
        kinds = {x["instanceId"]: x for x in c["input"]["controllers"]}
        fired = set(info["triggered"])
        for x in c["input"]["controllers"]:
            key = "diamond" if star_of(x) == 2 else "oneStar"
            rows[x["definitionId"]][key + "Cases"] += 1
            rows[x["definitionId"]][key + "NewCases"] += 1 if c["source"] == "new" else 0
            if x["instanceId"] in fired and info["kinds"][x["instanceId"]] == x["definitionId"]:
                rows[x["definitionId"]][key + "Triggered"] += 1
        del kinds
    names = ("oneStarCases", "oneStarNewCases", "oneStarTriggered", "diamondCases", "diamondNewCases", "diamondTriggered")
    return {card: {k: row[k] for k in names} for card, row in rows.items()}


def v116_problems(cfg, built):
    """RULES_DELTA v116 §14-c and the W4 brief: per-card diamond cases, class samples, the spec items, R10, functions."""
    cases, infos, problems = built["cases"], built["infos"], []
    new = [(c, i) for c, i in zip(cases, infos) if c["source"] == "new"]
    tags = Counter(t for c, _ in new for t in c["tags"])
    # 153 diamond cards: two cases each (triggering, and not triggering or disabled), or "计分无关" with function vectors.
    function_tags = Counter(t for entries in built["functions"].values() for e in entries for t in e["tags"])
    for card in ordered(c["id"] for c in cfg["controllers"]):
        if card in SESSION_ONLY:
            if not any(t.startswith(f"{card}:") or t.startswith(f"R10:{card}:") for t in function_tags) and card not in ("C140", "C154"):
                problems.append(f"{card}: session-only diamond without a function vector")
            continue
        for kind in ("hit", "miss"):
            good = []
            for c, info in new:
                if f"钻石:{card}:{kind}" not in c["tags"]:
                    continue
                diamonds = [x["instanceId"] for x in c["input"]["controllers"] if x["definitionId"] == card and star_of(x) == 2]
                fired = set(info["triggered"])
                if diamonds and (any(i in fired for i in diamonds) if kind == "hit" else not any(i in fired for i in diamonds)):
                    good.append(c["id"])
            if not good:
                problems.append(f"{card}: no diamond {kind} case")
    for cls, members in SAMPLES.items():
        for card in members:
            if not tags[f"钻石减半:{card}"]: problems.append(f"sample {cls} {card}: no boss-halving case")
            if (card not in CLASS_U | CLASS_B | CLASS_X or card in UNIQUE_GROWTH) and not tags[f"钻石成长后:{card}"]: problems.append(f"sample {cls} {card}: no after-growth case")
    problems += [f"RULES_DELTA v116 / W4 brief item without a new scoring case: {t}" for t in V116_SPEC_TAGS if not tags[t]]
    # R10: every scoring non-unique card except C45 / C93 has a pair; the tie-list cards a tied and a stronger situation.
    r10_cards = {v["card"] for v in built["r10"]}
    wanted = {c["id"] for c in cfg["controllers"]} - set(cfg["shop"]["uniqueControllerIds"]) - set(R10_EXEMPT) - SESSION_ONLY
    problems += [f"R10: {c} has no pair" for c in ordered(wanted - r10_cards)]
    for card in TIE_LIST:
        relations = {v["relation"] for v in built["r10"] if v["card"] == card}
        shared = {r["relation"] for v in built["r10"] if v["card"] == card for r in v["metrics"] if r["metric"] != "score" or card in ("C29", "C124")}
        if card in R10_FUNCTION_TIES:
            if not (function_tags[f"R10:{card}:持平"] and function_tags[f"R10:{card}:更强"]):
                problems.append(f"R10 tie list {card}: function vectors for 持平 and 更强")
        elif not ("更强" in relations and ("持平" in relations or "持平" in shared)):
            problems.append(f"R10 tie list {card}: needs a tied and a stronger situation, has {sorted(relations)} / {sorted(shared)}")
    for name, wanted_tags in V116_FUNCTION_TAGS.items():
        have = Counter(t for e in built["functions"][name] for t in e["tags"])
        problems += [f"{name}: no vector for {t}" for t in wanted_tags if not have[t]]
    return problems


# Numbers quoted in the rules text the configuration must agree with (v115 §2, §4, §5, §8.2, §9; v113 §6, §9; v112 §3, §7.2;
# v111 §12.3). activeContentCount: 153 cards + 13 items + 11 services + 10 die upgrades = 187.
SPEC_TOP = {"configVersion": CONFIG_VERSION, "saveSchemaVersion": 12, "maxHandLevel": 12, "maxColorLevel": 12, "goldAdd100": 50,
            "glassContributionMultiplier": 3, "glassBreakPercent": 15, "maxFaceWeight": 5, "bonusPerUnusedRoll": 3,
            "initialDiceCount": 5, "maxPermanentDice": 8, "initialSubmitCapacity": 5, "maxSubmitCapacity": 8, "activeContentCount": 187,
            "removedUpgradeIds": ["U07"], "minStraightLength": 5}
# id -> (rarity, price, unique): v113 §6 tables, v115 §5 the three new cards (C159 unique, O-01: C82 C86 C149 C74 are not).
SPEC_CARDS = {
    "C157": ("rare", 7, True), "C158": ("rare", 6, True), "C151": ("rare", 6, True), "C47": ("rare", 7, True), "C100": ("rare", 6, True),
    "C142": ("rare", 6, True), "C124": ("rare", 6, False), "C05": ("uncommon", 4, False), "C12": ("uncommon", 4, False),
    "C73": ("uncommon", 5, False), "C114": ("uncommon", 4, False), "C155": ("uncommon", 5, True),
    "C159": ("rare", 7, True), "C160": ("uncommon", 5, False), "C161": ("uncommon", 5, False),
    "C82": ("uncommon", 5, True), "C86": ("uncommon", 5, True), "C149": ("uncommon", 4, True), "C74": ("uncommon", 5, True),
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
SPEC_LOOT = {"L1": (30, 1), "L2": (20, 1), "L3": (20, 1), "L4": (10, 3), "L5": (10, 2), "L6": (10, 3), "L7": (15, 1)}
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
    "C151": {"additivePerEmptyOrdinarySlot100": 150, "multiplierPerEmptyOrdinarySlot100": 150},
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
    "C158": {"echoMultiplier100": 112, "maxRepeatedScores": 20}, "C142": {"scoreMultiplier100": 200, "retriggers": 1}, "C74": {"additiveBonus100": 400, "scoreMultiplier100": 150},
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


def parse_diamond_table(path=DIAMOND_MD):
    """DIAMOND_PARAMS.md, read as text: card -> (class, diamond parameters, one-star changes, one-star values quoted).
    `name: a → b` gives the diamond value b (and the one-star value a), 新参数 `name: v` a diamond-only parameter,
    "成长 ×4" growthReadingMultiplier100 400 (§2.3-b), "成长（唯一）" growthExcessMultiplier100 150 (§2.3-d: 1 + 1.5 × (g − 1)),
    本版一星改动 `{...}` the one-star change of this version."""
    out, cls = {}, None
    heads = {"## U ": "U", "## A ": "A", "## B ": "B", "## X ": "X"}
    for line in Path(path).read_text(encoding="utf-8-sig").splitlines():
        for prefix, name in heads.items():
            if line.startswith(prefix):
                cls = name
        m = re.match(r"\| (C\d+) [^|]*\| ([^|]*) \|", line)
        if not m or cls is None:
            continue
        card, cell = m.group(1), m.group(2)
        diamond, one_change, one_values = {}, {}, {}
        for new_flag, body in re.findall(r"(新参数 )?`([^`]*)`", cell):
            if body.startswith("{"):
                one_change.update(json.loads(body))
                continue
            key, rest = body.split(": ", 1)
            if "→" in rest:
                a, b = (json.loads(x.strip()) for x in rest.split("→"))
                one_values[key], diamond[key] = a, b
            else:
                require(new_flag, f"{card}: {body} is neither a change nor a new parameter")
                diamond[key] = json.loads(rest)
        if "成长 ×4" in cell:
            diamond["growthReadingMultiplier100"] = 400
        if "成长（唯一）" in cell:
            diamond["growthExcessMultiplier100"] = 150
        out[card] = (cls, diamond, one_change, one_values)
    return out


def v116_config_problems(cfg):
    """RULES_DELTA v116 §12-a, §5-a, §9, §10, §6 and DIAMOND_PARAMS: the parts of the p1.1.6 configuration this reference
    reads, checked against the text."""
    problems = []
    definitions = {c["id"]: c for c in cfg["controllers"]}
    table = parse_diamond_table()
    if set(table) != set(definitions): problems.append(f"DIAMOND_PARAMS rows {len(table)} != cards {len(definitions)}")
    classes = {k: {c for c, row in table.items() if row[0] == k} for k in "UABX"}
    if {k: len(v) for k, v in classes.items()} != {"U": 29, "A": 69, "B": 15, "X": 40}: problems.append(f"class sizes {({k: len(v) for k, v in classes.items()})}")
    if classes["U"] != CLASS_U or classes["B"] != CLASS_B or classes["X"] != CLASS_X: problems.append("DIAMOND_PARAMS classes differ from the lists here")
    for card, (cls, diamond, one_change, one_values) in table.items():
        d = definitions.get(card)
        if d is None:
            continue
        if "diamondParameters" not in d:
            problems.append(f"{card} has no diamondParameters (§12-a)")
            continue
        if d["diamondParameters"] != diamond: problems.append(f"{card} diamondParameters {d['diamondParameters']}, DIAMOND_PARAMS {diamond}")
        for key, value in dict(one_values, **one_change).items():
            if key in one_change:
                value = one_change[key]
            if d["parameters"].get(key) != value: problems.append(f"{card}.{key} one star {d['parameters'].get(key)!r}, DIAMOND_PARAMS {value!r}")
        # §2.2-b: A and B numbers x4; U fixed multipliers 100 + (m - 100) x 1.5, steps 1 + (s - 1) x 1.3, attached adds x1.5,
        # except the three values CP0 set (C47 x1.07, C158 x1.15, C53's table).
        for key, b in diamond.items():
            a = one_values.get(key)
            if a is None or not isinstance(a, int) or isinstance(a, bool):
                continue
            if cls in ("A", "B") and b != 4 * a: problems.append(f"{card}.{key}: {a} -> {b} is not x4 (§2.2-b)")
            if cls == "U" and key.endswith("Multiplier100") and card not in ("C47", "C158", "C151") and b != 100 + (a - 100) * 3 // 2:
                problems.append(f"{card}.{key}: {a} -> {b} is not 100 + (m - 100) x 1.5 (§2.2-b)")
        if cls == "U" and "stepNumerator" in diamond:
            one, two = Fraction(one_values["stepNumerator"], one_values["stepDenominator"]), Fraction(diamond["stepNumerator"], diamond["stepDenominator"])
            if two != 1 + (one - 1) * Fraction(13, 10): problems.append(f"{card} step {one} -> {two} is not 1 + (s - 1) x 1.3 (§2.2-b)")
    # §5-a: 29 unique cards; §4-a: L7; §2.6 / §3: the diamond rules; §6.1-b: the C158 cap.
    loot = cfg["lootKinds"]
    if [k["id"] for k in loot] != [f"L{i}" for i in range(1, 8)]: problems.append(f"lootKinds {[k['id'] for k in loot]} (§4-a: 7 kinds)")
    if cfg.get("diamondLoot") != {"kindId": "L7", "firstCycle": 3, "maxPerMainRun": 2, "guaranteeFirstCycle": 4, "guaranteeLastCycle": 7}:
        problems.append(f"diamondLoot {cfg.get('diamondLoot')} (§4-b, 4-c, 12-a)")
    if cfg.get("diamondRules") != {"mergeCopies": 3, "priceMultiplier": 3}: problems.append(f"diamondRules {cfg.get('diamondRules')} (§2.6-a, §3-a)")
    if definitions["C158"]["parameters"].get("maxRepeatedScores") != 20: problems.append("C158 maxRepeatedScores (§6.1-b)")
    # §9.2 and §12-b: six starting sets; the standard set equals diceDefinition x initialDiceCount.
    sets = {s["id"]: s for s in cfg.get("startingSets", [])}
    if list(sets) != ["std", "red", "blue", "ladder", "elite", "crowd"]: problems.append(f"startingSets {list(sets)} (§9.2: 6 sets)")
    else:
        std_die = [{"pipValue": f["pipValue"], "colorId": f["colorId"]} for f in cfg["diceDefinition"]["faces"]]
        face = lambda pips, reds: [{"pipValue": p, "colorId": "red" if p in reds else "blue"} for p in pips]  # noqa: E731
        want = {"std": [std_die] * cfg["initialDiceCount"], "red": [face(range(1, 7), {1, 2, 4})] * 5, "blue": [face(range(1, 7), set())] * 5,
                "ladder": [face(p, {1, 4}) for p in ([1, 1, 2, 2, 3, 3], [2, 2, 3, 3, 4, 4], [3, 3, 4, 4, 5, 5], [4, 4, 5, 5, 6, 6], range(1, 7))],
                "elite": [face(range(1, 7), {1, 4})] * 4, "crowd": [face(range(1, 7), {1, 4})] * 6}
        for sid, dice_ in want.items():
            if sets[sid]["dice"] != dice_: problems.append(f"startingSets {sid} dice (§9.2)")
        if face(range(1, 7), {1, 4}) != std_die: problems.append("the standard die is not 1-6 with 1 and 4 red (§9.2)")
        # red: all_red from level 2; crowd: 板凳深度 C70 at the start; both the user's decision of 2026-12-17 (§9.2, DEV_PLAN P14).
        extra = {"std": ([], {}, 0, 5, 7), "red": ([], {"all_red": 2}, 0, 5, 7), "blue": ([], {"all_blue": 2}, 0, 5, 7), "ladder": (["C83"], {}, 0, 5, 7),
                 "elite": ([], {}, 1, 5, 7), "crowd": (["C70"], {}, 0, 5, 6)}
        for sid, (start, levels, rolls, slots, top) in extra.items():
            s = sets[sid]
            if (s["startControllerIds"], s["colorLevels"], s["rollsPerHandDelta"], s["initialControllerSlots"], s["maxOrdinaryControllerSlots"]) != (start, levels, rolls, slots, top):
                problems.append(f"startingSets {sid} options (§9.2)")
    # §10.2, §10.3, §11-d: the endless fields.
    # g = 4, q = 1: the W6 calibration of 2026-12-18 (§10.2-b; the initial value was g = 2, q = 1.1).
    if cfg.get("endless") != {"growth100": 400, "growthStep100": 100, "normalRatio100": 40, "pressureRatio100": 75, "excludedModifierIds": ["B31"],
                              "diamondLootGuaranteeEvery": 3, "allEnchantmentsPerController": True}:
        problems.append(f"endless {cfg.get('endless')} (§10.2-b, 10.2-c, 10.3-a, 10.3-e, 11-d)")
    return problems


def check_config(cfg):
    """The configuration contract this reference relies on (RULES_DELTA v115 §2, §4, §5, §8.2, §9; v113 §9, v112 §7.2,
    v111 §12.3). Stops before any vector is built."""
    require(cfg.get("configVersion") == CONFIG_VERSION, f"the configuration is {cfg.get('configVersion')!r}, not {CONFIG_VERSION}; stop and report")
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
    # v116 §5-a: 29 unique cards (the 25 of p1.1.5 and C74, C82, C86, C149).
    unique_ids = cfg["shop"]["uniqueControllerIds"]
    if len(unique_ids) != 29 or set(unique_ids) != set(UNIQUE_V116): problems.append(f"shop.uniqueControllerIds {unique_ids}, rules text {UNIQUE_V116}")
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
    problems += v116_config_problems(cfg)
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

    def diamond_additive(inp, card):
        """(one-star additive, diamond additive) of the card in the snapshot."""
        out = []
        for star in (1, 2):
            inp["controllers"][0]["star"] = star
            out.append(sum(e["amount100"] for e in score(inp, cfg)[0]["additiveEntries"] if e["abilityId"] == card))
        return tuple(out)

    def diamond_factor(inp, card):
        out = []
        for star in (1, 2):
            inp["controllers"][0]["star"] = star
            out.append(next(Fraction(int(f["numerator"]), int(f["denominator"])) for f in score(inp, cfg)[0]["multiplierFactors"] if f["abilityId"] == card))
        return tuple(out)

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
        # ---- RULES_DELTA v116 ----
        # 2.3-b 例: 少数派一星读 +2.6 时钻石读 +10.4.
        ("v116 2.3-b 少数派 +2.6 → +10.4", diamond_additive(snapshot([3, 3, 5, 4], ["C08"], growth={"C08": 60}), "C08"), (260, 1040)),
        # 2.3-d 例: g = 160 时 ×1.9.
        ("v116 2.3-d g=160 → ×1.9", diamond_factor(snapshot([3, 3, 5, 4, 2], ["C54"], growth={"C54": 35}), "C54"), (Fraction(8, 5), Fraction(19, 10))),
        # 2.5-e: 一星表 ×0.5、1、1、1.5、2、2、3、3、4，钻石表把第一格换成 ×1.
        ("v116 2.5-e 错乱乘积两张表", [[Fraction(u, 2) for u in card_params(cfg, "C53", s)["factorUnits2"]] for s in (1, 2)],
         [[Fraction(1, 2), 1, 1, Fraction(3, 2), 2, 2, 3, 3, 4], [1, 1, 1, Fraction(3, 2), 2, 2, 3, 3, 4]]),
        # 6.1-b: 上限时一星约 ×9.65，钻石约 ×16.37.
        ("v116 6.1-b 上限 ×9.65、×16.37", [round(float(Fraction(card_params(cfg, "C158", s)["echoMultiplier100"], 100) ** card_params(cfg, "C158", s)["maxRepeatedScores"]), 2)
                                       for s in (1, 2)], [9.65, 16.37]),
        # 配置文字 C158 "最多按 20 次计，约 ×9.6"、C151 "空 2 格得分 ×2.25，空 4 格约 ×5.06".
        ("配置文字 回旋镖 20 次 ≈ ×9.6", round(float(Fraction(112, 100) ** 20), 1), 9.6),
        ("配置文字 留白 空 2 格 ×2.25、空 4 格 ≈ ×5.06", [Fraction(150, 100) ** 2, round(float(Fraction(150, 100) ** 4), 2)], [Fraction(9, 4), 5.06]),
        # 6.2-a / 6.2-b: +1.5 / ×1.5; diamond +2.25 / ×1.65.
        ("v116 6.2 留白数值", [card_params(cfg, "C151", s)[k] for s in (1, 2) for k in ("additivePerEmptyOrdinarySlot100", "multiplierPerEmptyOrdinarySlot100")],
         [150, 150, 225, 165]),
        # 10.2-e: B(0) = 1.16 亿（p1.1.5 的三档第 24 关；W6 之后三档是 2.6 亿，例子固定在 1.16 亿上）；g = 4、q = 1（W6，2026-12-18）：
        # 第 1 组 1.9 亿 / 3.5 亿 / 4.6 亿；第 2 组 7.4 亿 / 14 亿 / 19 亿；第 3 组 30 亿 / 56 亿 / 74 亿.
        # (With the initial g = 2, q = 1.1 it read 9,300 万 / 1.7 亿 / 2.3 亿; 2 亿 / 3.8 亿 / 5.1 亿; 4.9 亿 / 9.3 亿 / 12 亿.)
        ("v116 10.2-e 例的前三组", [[int(endless_targets(with_stage24(cfg, "D3", 116000000), "D3", c)[k]) for k in ("normalTarget", "pressureTarget", "bossTarget")] for c in (1, 2, 3)],
         [[190000000, 350000000, 460000000], [740000000, 1400000000, 1900000000], [3000000000, 5600000000, 7400000000]]),
        ("v116 10.2-e 例的 B(0)", endless_targets(with_stage24(cfg, "D3", 116000000), "D3", 1)["base"], "116000000"),
        # 3-e: 折现 不占栏位 2、基础分 1、加成 2、提交 2、投掷 1.
        ("v116 3-e 五个折现金额", [{e["id"]: e["buyPremium"] for e in cfg["enchantments"]}[k] // cfg["controllerSellDivisor"]
                              for k in ("slotless", "base10", "mult2", "submit1", "roll1")], [2, 1, 2, 2, 1]),
        # 2.2-b: C47 公式 1.065，CP0 定 ×1.07；C158 公式 1.156，CP0 定 ×1.15.
        ("v116 2.2-b 控制欲与回旋镖的公式值", [1 + (Fraction(105, 100) - 1) * Fraction(13, 10), 1 + (Fraction(112, 100) - 1) * Fraction(13, 10)],
         [Fraction(1065, 1000), Fraction(1156, 1000)]),
        # 7-d 红组加数（锦上添红最大的一个 + 钻石红运当头的 1）与回心转意（取最大）.
        ("v116 7-d 回心转意 一星 + 钻石 = 2", free_unlocks(cfg, [{"instanceId": "a", "definitionId": "C154", "alive": True},
                                                           {"instanceId": "b", "definitionId": "C154", "alive": True, "star": 2}], {}, [])["freeUnlocks"], 2),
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


def input_digests(config_sha):
    """SHA-256 of the rules texts, of the generated p1.1.6 configuration (rendered as tools/v116_config.py writes it) and of
    its two generators."""
    out = {rel(p): digest(p) for p in RULES}
    out[CONFIG_LABEL] = config_sha
    out.update({rel(p): digest(p) for p in CONFIG_GENERATORS})
    return out


def artifacts(cfg, built, config_sha):
    cases, infos, excluded = built["cases"], built["infos"], built["excluded"]
    table, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    by_source = dict(Counter(c["source"] for c in cases))
    header = {"schema": SCHEMA, "configVersion": cfg["configVersion"], "inputSha256": input_digests(config_sha), "caseCount": len(cases),
              "casesBySource": by_source, "functionCounts": {k: len(v) for k, v in built["functions"].items()}, "shelfCount": len(built["shelf"]),
              "unlockCount": len(built["unlock"]), "fieldNotes": FIELD_NOTES, "openReadings": OPEN_READINGS, "openReadingsDoc": OPEN_READINGS_DOC}
    text = render(header, cases, built["functions"], built["shelf"], built["unlock"])
    carried = [c for c in cases if c["source"] == SOURCE_LABEL]
    by_v115_source = Counter(c["derivedFrom"]["v115Source"] for c in carried)
    excluded_by_source = Counter(e["v115Source"] for e in excluded)
    note_kinds = Counter(n.split("：")[0][:40] for c in carried for n in c["derivedFrom"]["notes"])
    by_modifier = Counter(c["input"]["modifierId"] or "(none)" for c in cases)
    inputs = [Path(__file__).resolve(), SOURCE] + CONFIG_GENERATORS + RULES
    new_tags = lambda t: [c["id"] for c in cases if c["source"] == "new" and t in c["tags"]]  # noqa: E731
    v115_tagged = lambda t: [c["id"] for c in cases if t in v115_tags(c)]  # noqa: E731
    r10 = built["r10"]
    diamond_rows = diamond_card_rows(cfg, cases, infos)
    function_tags = Counter(t for entries in built["functions"].values() for e in entries for t in e["tags"])
    session_notes = {}
    for card in ordered(SESSION_ONLY):
        vectors = [f"{name}:{e['id']}" for name, entries in built["functions"].items() for e in entries
                   if any(t.startswith(f"{card}:") or t.startswith(f"R10:{card}:") for t in e["tags"]) or (name == "freeUnlocksPerHand" and card == "C154")
                   or (name == "sellPrice" and card == "C140" and any("回收大王" in t for t in e["tags"]))]
        session_notes[card] = {"scoring": "计分无关（效果在商店、关卡结算、首领关开始、投掷或撤回时发生，不在一次提交的计分里）", "functionVectors": vectors}
    provenance = {
        "generator": rel(__file__), "schema": SCHEMA, "configVersion": cfg["configVersion"],
        "derived_from_production_code": False,
        "independence": "期望值只来自规格文本与配置数据（tools/v116_config.py 的 build()）；没有读取、搜索或运行 DicePrototype/Assets/Game/Core、UI、Runtime、"
                        "Tests、Editor，tools/balance_sim/**，artifacts/cache/**，evidence/v116/balance/**，evidence/v116/w1/**，也没有读取 "
                        "docs/specs/v116/TEST_CHANGES.md、docs/specs/v115/TEST_CHANGES.md 或这些路径的 git 历史。GoldenScoresV115.json 取输入；"
                        "它的期望值只在生成之后用来核对一星零变化（§14-b），不进入本文件的任何期望值。",
        "input_sha256": dict({rel(p): digest(p) for p in inputs}, **{CONFIG_LABEL: config_sha}),
        "golden": rel(GOLDEN), "golden_sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(),
        "cases": len(cases), "cases_by_source": by_source,
        "carried_inputs": {"file": rel(SOURCE), "inputs": built["seen"], "kept": len(carried), "excluded": len(excluded),
                           "kept_by_v115_source": dict(sorted(by_v115_source.items())), "excluded_by_v115_source": dict(sorted(excluded_by_source.items())),
                           "kept_with_formal_notes": sum(1 for c in carried if c["derivedFrom"]["notes"]), "formal_note_kinds": dict(note_kinds.most_common())},
        "excluded_inputs": [{k: e[k] for k in ("id", "v115Source", "reason", "v115Tags", "description")} for e in excluded],
        "one_star_zero_change": {
            "rule": "RULES_DELTA v116 §1、§14-b：一星卡的计分与 p1.1.5 逐字段相同，例外只有持有回旋镖且重复计分超过 20 次、持有留白且有空栏位",
            "compared_fields": "GoldenScoresV115.json 每条样例 expected 里的全部字段（p1.1.6 新加的 repeatedScores、repeatedScoresCounted、sourceStars 与"
                               "计划里的 copyFirstToIndices、dyeAllFacesRedIndices、pipDeltaByDie 是新字段，不在比较之内）",
            "changed": len(built["oneStarChanges"]), "unexpected": len(built["unexpectedChanges"]),
            "by_reason": dict(Counter(("回旋镖" if any("回旋镖" in r for r in c["reasons"]) else "") + ("留白" if any("留白" in r for r in c["reasons"]) else "")
                                      for c in built["oneStarChanges"])),
            "list": built["oneStarChanges"], "unexpected_list": built["unexpectedChanges"],
            "vector_changes": built["vectorChanges"]},
        "new_cases": by_source.get("new", 0),
        "hand_checked_cases": sum(1 for c in cases if c["handChecked"]),
        "four_copy_cross_checked_cases": sum(1 for c in cases if "crossChecks" in c),
        "functions": {k: len(v) for k, v in built["functions"].items()},
        "shelf": {"vectors": [{"seed": e["input"]["seed"], "cycle": e["input"]["cycle"], "held": e["input"].get("heldUniqueIds", []),
                               "offers": e["expected"]["offers"]} for e in built["shelf"]],
                  "procedure_self_check": f"p1.1.6 配置逐字复现 GoldenScoresV115.json 的 {len(built['carriedShelf'])} 组货架（G-02）"},
        "unlock_vectors": len(built["unlock"]),
        "cases_by_modifier": dict(sorted(by_modifier.items())),
        "coverage_by_card_star": diamond_rows,
        "diamond_cases": {c["id"]: {"hit": new_tags(f"钻石:{c['id']}:hit"), "miss": new_tags(f"钻石:{c['id']}:miss")}
                          for c in cfg["controllers"] if c["id"] not in SESSION_ONLY},
        "session_only_cards": session_notes,
        "class_samples": {cls: {card: {"afterGrowth": new_tags(f"钻石成长后:{card}"), "bossHalving": new_tags(f"钻石减半:{card}")} for card in members}
                          for cls, members in SAMPLES.items()},
        "v116_spec_tags": {t: new_tags(t) for t in V116_SPEC_TAGS},
        "r10": {"pairs": len(r10), "cards": len({v["card"] for v in r10}),
                "weaker": [v for v in r10 if not v["diamondAtLeastThree"]],
                "by_relation": dict(Counter(v["relation"] for v in r10)),
                "pairs_list": [{k: v[k] for k in ("pair", "card", "situation", "relation", "diamondAtLeastThree", "threeCaseId", "diamondCaseId", "metrics")} for v in r10],
                "function_pairs": {card: {rel_: [f"{name}:{e['id']}" for name, entries in built["functions"].items() for e in entries if f"R10:{card}:{rel_}" in e["tags"]]
                                          for rel_ in ("持平", "更强")} for card in R10_FUNCTION_TIES},
                "not_compared": {"C45": "§7-e 例外（P6）", "C93": "§7-e 例外（P6）"}},
        "v115_card_coverage": v115_card_counts(cfg, cases, infos),
        "v115_spec_tags": {t: v115_tagged(t) for t in V115_SPEC_TAGS},
        "v115_debuff_tags": {t: v115_tagged(f"减益:{t}") for t in V115_DEBUFF_CODES},
        "carried_family_mismatches": family_mismatches(cases, infos),
        "v113_effect_coverage": v113_effect_counts(cfg, cases, infos),
        "v113_interactions": {e: {k: [c["id"] for c in cases if f"{e}:{k}" in all_tags(c)] for k in V113_INTERACTIONS + ("stack",)} for e in V113_EFFECTS},
        "spec11_scoring_tags_carried": {t: [c["id"] for c in cases if t in all_tags(c)] for t in SPEC11_SCORING_TAGS},
        "c69_consumer_tags": {t: [c["id"] for c in cases if t in all_tags(c)] for t in C69_CONSUMER_TAGS},
        "modifier_effect_coverage": table["effects"],
        "v112_coverage_tags_carried": {t: [c["id"] for c in cases if t in v112_tags_of(c)] for t in V112_SPEC9_TAGS},
        "function_tags": {name: {t: [e["id"] for e in built["functions"][name] if t in e["tags"]] for t in wanted}
                          for name, wanted in list(REQUIRED_FUNCTION_TAGS.items()) + list(V116_FUNCTION_TAGS.items())},
        "unlock_tags": {t: [e["id"] for e in built["unlock"] if t in e["tags"]] for t in REQUIRED_UNLOCK_TAGS},
        "coverage_by_card": table["cards"],
        "open_readings": OPEN_READINGS, "open_readings_doc": OPEN_READINGS_DOC,
        "production_comparison": "Not part of this script. The C# side compares its own results with GoldenScoresV116.json.",
    }
    del function_tags
    return text, json.dumps(provenance, ensure_ascii=False, indent=2) + "\n"


def verify():
    cfg, config_sha = load_config()
    check_config(cfg)
    examples = check_spec_examples(cfg)
    built = build_all(cfg)
    shelf_checks = check_shelf_procedure(cfg, built["carriedShelf"], built["shelf"])
    require(not built["unexpectedChanges"], "one-star results changed outside the two listed exceptions (RULES_DELTA v116 §14-b):\n  "
            + "\n  ".join(f"{c['id']}: {c['changedFields']}" for c in built["unexpectedChanges"]))
    require(not built["vectorChanges"], "carried function / keychain vectors changed: " + ", ".join(f"{c['kind']} {c['id']}" for c in built["vectorChanges"]))
    _, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    cases = built["cases"]
    by_source = Counter(c["source"] for c in cases)
    weaker = [v for v in built["r10"] if not v["diamondAtLeastThree"]]
    print(f"config {cfg['configVersion']} (sha256 {config_sha[:16]}…): contract ok, {examples} rules-text examples ok, "
          f"shelf procedure reproduces {shelf_checks} GoldenScoresV115 shelves")
    print(f"cases {len(cases)}: " + ", ".join(f"{k} {v}" for k, v in by_source.items()) + f"; excluded inputs {len(built['excluded'])} of {built['seen']}")
    print(f"one-star zero-change: {len(built['oneStarChanges'])} listed exceptions (C158 > 20 repeats / C151 with empty slots), 0 unexpected; "
          f"carried function and keychain vectors unchanged")
    print(f"R10: {len(built['r10'])} pairs over {len({v['card'] for v in built['r10']})} cards; diamond below three copies: {len(weaker)}"
          + ("".join(f"\n  WEAKER {v['pair']}: {v['metrics']}" for v in weaker)))
    print("functions " + ", ".join(f"{k} {len(v)}" for k, v in built["functions"].items()) + f"; shelf {len(built['shelf'])}; unlock {len(built['unlock'])}")
    print(f"hand-checked cases {sum(1 for c in cases if c['handChecked'])}; four-copy cross-checked {sum(1 for c in cases if 'crossChecks' in c)}")
    return cfg, built, config_sha


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "verify"
    require(mode in ("verify", "write", "check"), "usage: v116_golden.py verify|write|check")
    cfg, built, config_sha = verify()
    if mode == "verify":
        return
    golden, provenance = artifacts(cfg, built, config_sha)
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
