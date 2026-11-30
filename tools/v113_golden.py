"""Independent p1.1.3 reference scorer, pure rule functions, shop-shelf vectors and golden vectors
(docs/specs/v113/RULES_DELTA.md).

Written from the rules text and the configuration data only. It never reads or runs the game's C# code, its tests or
the balance simulator. It starts from tools/v112_golden.py (the previous reference, written the same way): the ten
scoring steps and everything p1.1.3 keeps are unchanged from there. Re-derived from the text: the card changes of
RULES_DELTA v113 section 6, the per-hand submit capacity of section 2, the upgrade legality of section 3, the altar
growth of section 6.2, the pip ranking of section 7 and the configuration contract of section 9. The shop shelf follows
RULES_DELTA v111 section 9.1 as written down in tools/v08_session_vectors.py and docs/specs/v111/W3B2_NOTES.md section 5.

    python tools/v113_golden.py verify   # config contract, spec examples, build + coverage
    python tools/v113_golden.py write    # verify, then write GoldenScoresV113.json and the provenance file
    python tools/v113_golden.py check    # verify, then fail if the files on disk differ from `write`

GoldenScoresV112.json is read for its INPUTS only (frozen submissions). Its expected values were produced under
p1.1.2 and are never consulted.

Points where the rules text is silent or ambiguous are listed in docs/specs/v113/W4_OPEN_READINGS.md; the reading
used here is summarised in OPEN_READINGS below and copied into the vector file header.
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
GOLDEN = DATA / "GoldenScoresV113.json"
# The p1.1.2 vectors whose inputs are carried. If the release step moves the file into the baseline folder (as happened
# to GoldenScoresV111.json), the second path is read; case ids and labels do not depend on the path.
SOURCE_CANDIDATES = (DATA / "GoldenScoresV112.json", ROOT / "tools" / "balance_sim" / "baseline" / "GoldenScoresV112.p1.1.2.json")
SOURCE_LABEL = "GoldenScoresV112.json"
# The frozen p1.1.1 configuration. The shelf procedure must reproduce the eight vectors printed in W3B2_NOTES §5 with it
# before it is trusted with the p1.1.3 configuration.
SHELF_BASELINE_CONFIG = ROOT / "tools" / "balance_sim" / "baseline" / "P0Config.p1.1.1.json"
SHELF_PROCEDURE = ROOT / "tools" / "v08_session_vectors.py"
EVIDENCE = ROOT / "evidence" / "v113" / "rules" / "golden-provenance.json"
OPEN_READINGS_DOC = "docs/specs/v113/W4_OPEN_READINGS.md"
SCHEMA = "v113-golden-1"
CONFIG_VERSION = "p1.1.3"
RULES = [ROOT / p for p in (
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


# ---- card classes. p1.1.3 (RULES_DELTA v113 §6): C78, C79 retired; C157, C158 new controller-side factors; C142 becomes
# a x3 factor plus a straight retrigger (its hand-multiplier add is deleted); C47, C151 keep their additive part and gain a
# factor; C64, C65, C69, C103 change numbers. Everything else is the p1.1.2 classification.
RETIRED_CARDS = ("C78", "C79")
REMOVED = ids("C04 C16 C23 C90 C128 C145") | set(RETIRED_CARDS)
ADD_FIXED = ids("C06 C08 C11 C14 C18 C28 C30 C32 C40 C46 C74 C75 C77 C81 C82 C83 C86 C88 C91 C102 C104 C105 C106 C144 C149 C153 C156")
ADD_COUNTED = ids("C19 C47 C49 C63 C137 C139 C141 C147 C148 C150 C151 C152")
ADD_GROWTH = ids("C51 C56 C57 C60 C61 C129 C132 C134")
MULT_FIXED = ids("C02 C09 C31 C33 C42 C101 C130 C138 C142")
MULT_OTHER = ids("C53 C71 C87 C89 C103 C155 C157 C158")
MULT_GROWTH = ids("C54 C58 C100 C125")
BASE_GROWTH = ids("C55 C59 C62")
PER_DIE = ids("C10 C13 C17 C20 C39 C45 C92 C93 C94 C107")
BASE_HAND = ids("C27 C44 C48 C50 C70 C72 C76 C80 C108 C135")
HAND_ADD = ids("C84 C85")
RETRIGGER = ids("C64 C65 C66 C67 C68 C69 C109 C143")
SWITCHES = ids("C03 C12 C24 C25 C29 C73 C146")
PLAN_ONLY = ids("C01 C07 C15 C26 C36 C37 C38 C43 C117 C118 C119 C122 C123 C124 C126 C127")
FACE_CARDS = ("C117", "C118", "C119", "C122", "C123", "C124", "C126", "C127")
GROWTH = ADD_GROWTH | MULT_GROWTH | BASE_GROWTH
SCORING = (ADD_FIXED | ADD_COUNTED | ADD_GROWTH | MULT_FIXED | MULT_OTHER | MULT_GROWTH | BASE_GROWTH | PER_DIE
           | BASE_HAND | HAND_ADD | RETRIGGER | SWITCHES | PLAN_ONLY | {"C41"})
# C65 lost its full-capacity condition (§6.3), C157 always gives at least x2 (§6.1), C158 "总是触发" (§6.1).
ALWAYS = (ids("C01 C03 C09 C38 C42 C45 C46 C47 C49 C50 C53 C63 C64 C65 C94 C101 C108 C117 C118 C119 C122 C123 C124 C141 C157 C158")
          | GROWTH)
CONDITIONAL = SCORING - ALWAYS - {"C41"}
CATEGORY = {"additive": ADD_FIXED | ADD_COUNTED, "multiplier": MULT_FIXED | MULT_OTHER,
            "base": (PER_DIE | BASE_HAND), "growth": GROWTH}
# The capacity cards of §2 (V1.0 / v0.6: 增加提交 +1, 大量提交 +2, 简化提交 -1).
CAPACITY_CARDS = ("C09", "C21", "C22")
# The scoring effects that change in p1.1.3 (RULES_DELTA v113 §6, §11). Each needs an effective case, a case where the card is
# present but adds nothing, a mimic case and a case under B29 凡人 (W4 brief, deliverable 2).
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

# Readings chosen where the rules text is silent; the full text is in docs/specs/v113/W4_OPEN_READINGS.md.
OPEN_READINGS = {
    "W4-01": "旧输入（GoldenScoresV112.json 的全部 2,219 份）凡含已退役卡 C78、C79 的一律剔除并逐条列出；其余原样保留、按 p1.1.3 重算，不改写。"
             "p1.1.3 正式局不会产生的快照（例如缴械抽中加减格卡时冻结的仍是入关容量、同时持有两张同名唯一卡）照常计分，原因写在 derivedFrom.notes。"
             "旧样例的覆盖标签放在 derivedFrom.v112Tags，覆盖检查继续要求 p1.1.2 的全部标签。",
    "W4-02": "§2 “读格数的地方（锁定上限、计分快照、有也不交、少数派、66大顺、压轴好戏、宁缺毋滥之外的一切）一律读这个按手的值”读作“这些地方以及其余一切都读按手的值”。"
             "按字面“……之外的一切”会把锁定上限和计分快照排除在外，与 §2 的目的相反。p1.1.3 的压轴好戏（§6.3 去掉占满条件）与宁缺毋滥（§6.1 读永久骰数）已不读格数。"
             "已由 RULES_DELTA §12 A08 采纳（§2 正文已改）。",
    "W4-03": "正式局的容量检查：冻结的 capacity ≥ min(上限, Capacity(本手))，多出的只能来自扩容符（快照里没有 itemCapacityBonus）。"
             "p1.1.2 生成器在有加减格卡时要求“恰好相等”，忽略了扩容符，本版改为不等式。",
    "W4-04": "回旋镖的 n 里，表里如一按“有效来源数 × 未封印的提交骰数”计，不看这颗骰实际加了多少：没有六面数据的合成骰（加 0）、釜底抽薪把对面点数 1 减半为 0 时都照算 1 次（A04 原文）。",
    "W4-05": "一条龙“组成顺子的骰子”取有效点数的最长连续段（长度 ≥ 顺子要求，含简单顺子放宽）。点数只有 1–6，长度 ≥ 4 的连续段最多一段，“多段时取最长、再取点数最大”在现行规则下不会发生。"
             "段内每个点数取提交顺序最左的一颗；被封印的顺子骰照记再计次数（步骤 6），但不进回旋镖的 n。",
    "W4-06": "红色共鸣“红组达到 3 颗”按红火的计数（实际成员 + 场外红人 + 锦上添红，§6.3）；不到 3 颗时不触发（附魔也不发）。褪红只把红组倍率定为 1，红色共鸣照常触发与再计。",
    "W4-07": "压轴好戏去掉占满条件后总是触发（ALWAYS），只交一颗时最后一颗也是第一颗。配置的 requireFullCapacity=false 由配置检查钉住；计分器按规格不读格数。",
    "W4-08": "留白、控制欲的乘法部分每个触发来源各记一条因子 (5/4)^e、(21/20)^k，e、k 与加成部分相同。留白只在 e > 0 时触发（v111 W4-04 的口径），e = 0 时加成与因子都没有；控制欲 k ≥ 1，总是触发。",
    "W4-09": "宁缺毋滥的 P 是冻结的 permanentDiceCount（临时骰不算）。P = 0（没有永久骰）在正式局里不会提交，样例只用 1–8 颗。",
    "W4-10": "altarGrowth 输入被卖卡编号与附魔，附魔不影响结果（不含附魔加价）。卖祭坛本身记 0（“卖掉祭坛本身不增加”；祭坛是唯一卡，正式局里卖掉后没有别的祭坛承接）。"
             "“每家店第一次”“卖出前后都持有”“不含自毁、被摧毁、替换骰子”属于会话，不在纯函数里。已由 RULES_DELTA §12 A10 采纳（卖祭坛本身成长 0，也不用掉本店那一次）。",
    "W4-11": "specialDiePipRanks 只输出排名（次数降序、点数降序，没出现的点数不排名；没有永久骰时排名只有 6）。已由 RULES_DELTA §12 A09 采纳并写进 §7；"
             "A09 另定“排名不足时取最后一名”，那是生成特制骰子（会话层）时的取法，函数只输出排名，不受影响。",
    "W4-12": "handUpgradeLegal 按 §3：颜色等级 < 12；牌型等级 < 该牌型 maxLevel 且永久骰数 ≥ requirePermanentDice。散点不可升级（v111 §3.1），作为非法输入；调试上限不建模。"
             "§10 升级行的“永久骰数不够……仍可购买”读作 requirePermanentDice 已满足、但永久骰少于 minSubmittedDice 的牌型（例如 4 颗永久骰时的顺子），只是显示提示，不改变 §3 的合法性。"
             "已由 RULES_DELTA §12 A11 采纳。",
    "W4-13": "唯一卡（shop.uniqueControllerIds）同名两张在正式局里不会同时持有（v111 §9.3）：旧输入照常计分并写 notes；新样例里为覆盖“同名两个来源”而持有两张的，一律标 debug = true（v111 §9.3“调试样例可保有重复以测来源”）。",
    "W4-14": "货架：卡牌按编号字符串 Ordinal 排序（与 tools/v08_session_vectors.py、W3B2 §5 相同，不是配置里的数字顺序）；第一家商店的货架卡是商店流的头几票；"
             "开局不持有卡牌，唯一卡过滤为空；第 3 周期的向量与 W3B2 一样从同一种子的新流开始。抽法先复现 W3B2 §5 的 8 组输出再用于 p1.1.3："
             "W3B2 是在 p1.1.1 校准把 C53 从罕见 4 上调为稀有 7 之前跑的，所以自检用冻结的 p1.1.1 配置并把 C53 还原为罕见 4 金、权重 4，8 组逐字相同。",
    "W4-15": "纯函数、货架与钥匙串模型的字段名、拒绝条件都是本文件自定的（见 fieldNotes）。handCapacity 的本手失效名单只在减益带 DisableRandomPerHand 时可以非空，元素数 ≤ amount；"
             "绑定显式给出（每个存活的百变模仿一个目标或 null），目标已不存活或失效时模仿没有技能。"
             "beforeItems 是 Capacity(…)：最少 1 格、最多常规 8 格，调试局也截在 8 格；capacity = min(本局上限, beforeItems + 扩容符次数)（RULES_DELTA §12 A07 裁定，原先读作 Capacity 不截上限）。",
    "W4-19": "Capacity 截在 8 格时，窄门的 −1 与卡牌加减格一起先求和再截（min(8, max(1, 5 + 卡牌 + 窄门))，与 p1.1.2 参考实现相同），不是先把卡牌之和截到 8 再减 1。"
             "两种读法只在卡牌之和超过 8 格且有窄门时不同（HC-30：百变模仿复制大量提交 + 窄门，本读法 8 格，另一读法 7 格）。A07 的“卡牌加减格之和”没说窄门在截断之前还是之后。",
    "W4-16": "交接包列出的纯函数是窗口候选、手失效候选、stageScoreAfter、rollToll；钥匙串（unlock）规则在 p1.1.3 没有变化，样例照旧保留在 unlock 段，没有用到时可以忽略。",
    "W4-17": "p1.1.2 的读法（docs/specs/v112/W4_OPEN_READINGS.md W4-01–W4-14）与 p1.1.1 的读法对未改动的部分继续适用；v112 W4-08“缴械时提交栏容量按入关时”被 v113 §2 取代。",
    "W4-18": "方案与规格不一致处按 RULES_DELTA 与“用户决定”：全局回响（方案 §3.2）不做（U3）；宁缺毋滥按 U2（×2 起、每少 1 颗永久骰 +1、最多 ×5），不是方案的“每空 1 格 ×1.5”；"
             "回旋镖按 U3 只有“每次重复计分 ×1.1”，没有首末再计；灌铅按 U4 保持稀有、价格 6；稀有卡 31 张（方案写 30 张时灌铅还在降级名单里）。",
}

FIELD_NOTES = {
    "input": "沿用 v112-golden-1 的提交快照结构（p1.1.3 不加快照字段）。capacity 是冻结的本手提交栏格数（§2：缴械抽完之后按“本关 ∪ 本手”失效名单重算，含扩容符）。"
             "disabledControllerIds 是冻结的“本关 ∪ 本手”失效名单（本关在前，按卡列）。其余字段说明见 v112-golden-1 / v111-golden-1。",
    "expected": "沿用 v112-golden-1 的计分明细字段，不增减。multiplierFactors 新增的来源：C142 ×3、C157 f/1、C158 (11/10)^n（n = 0 时不列）、C151 (5/4)^e、C47 (21/20)^k，"
                "凡人下为减半后的值；pipRetriggers 含一条龙的顺子再计与新的一马当先、压轴好戏、红色共鸣次数。",
    "cases[].tags": "覆盖标签（自定）：§11 条目、§2 / §6.1 的“例”、以及“卡号:effect / none / mimic / mortal / stack”（有效果、在场但不加分、百变模仿、凡人、同名两张）。"
                    "红色共鸣另有供对拍方按标签取用的 C69:hit / two_hit / three_hit / mimic_hit / disabled / miss / two_miss（1 / 2 / 3 张真实卡触发、"
                    "紧挨在它左边且 bindings 为 null 的百变模仿与真实卡都触发、被缴械抽中、红组恰好 2 颗时 1 / 2 张都不触发；都是正式局可以产生的快照）。",
    "cases[].derivedFrom": "旧输入的来源：file、id（在 GoldenScoresV112.json 里的编号）、v112Source（该输入在 V112 里的 source）、origin（V112 记录的更早来源，可空）、"
                           "v112Tags（V112 新样例的覆盖标签）、rewrites（恒为空：输入没有改写）、notes（p1.1.3 正式局不会产生这份快照的原因；空数组表示可以产生）。",
    "functions.windowCandidates": "同 v112-golden-1：input {cycle 1–8, usedModifierIds}；expected {candidates（Ordinal 升序）, ticketCount, relaxDistance（0 / 1–6 / null）, allRemaining}。",
    "functions.handDisableCandidates": "同 v112-golden-1：input {controllers [{instanceId, alive}], stageDisabledIds, active, ticket}；expected {candidates, ticketCount, handDisabledIds}。",
    "functions.stageScoreAfter": "同 v112-golden-1：input {before, hand, active}；expected {score}。三个分数是十进制整数串。",
    "functions.rollToll": "同 v112-golden-1：input {rollsUsed, active, amount, wallet}；expected {toll, rejected, walletAfter}。",
    "functions.handCapacity": "§2。input {controllers [{instanceId, definitionId, alive}]（卡列顺序）, bindings（每个存活的百变模仿 → 目标实例或 null）, stageDisabledIds, handDisabledIds, "
                              "modifierId（生效且未解除的减益，无则空串）, itemCapacityBonus（本关扩容符次数）, debug}；expected {beforeItems（Capacity(…)：基础 5 格加减卡牌与窄门，"
                              "最少 1 格、最多常规上限 8 格，调试局也截在 8 格，A07）, capacity（min(本局上限, beforeItems + itemCapacityBonus)，本局上限常规 8 格、调试局 debug.maxSubmitCapacity；"
                              "所以调试局只有扩容符能超过 8 格）}。",
    "functions.handUpgradeLegal": "§3。input {id（牌型或颜色编号）, level（当前实际等级）, permanentDice（当前永久骰数）}；expected {legal}。",
    "functions.altarGrowth": "§6.2。input {soldDefinitionId, enchantmentId}；expected {growthDelta}（百分单位：基础买入价 × growthEvent，附魔不计；卖祭坛本身为 0）。",
    "functions.specialDiePipRanks": "§7。input {permanentDice [[6 个印刷点数], …]}；expected {ranks（点数，按次数降序、点数降序；没出现的不列；没有永久骰时为 [6]）, counts [{pip, count}]（与 ranks 同序）}。",
    "shelf": "v111 §9.1 与 W3B2 §5 的抽法。input {seed（无符号 32 位）, cycle（1–8）}；expected {offers}：初始货架 4 张，“编号:附魔”逗号连接（附魔编号同配置，none 为无附魔）。",
    "unlock": "同 v112-golden-1（钥匙串与回心转意，v111 §8，p1.1.3 不变）。",
    "selfNamed": "沿用 v112 / v111 的自定字段（redGroupKey、redMemberIndices、chosenGroupId、enchantBaseAdd、triggeredSourceIds、triggeredControllerIds、input.bindings、input.debug、"
                 "randomChoices[].ticket），以及本文件新增的 tags、derivedFrom.v112Tags / notes、functions、shelf 与 unlock 的全部字段名。",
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
    """Score one frozen submission (public v113-golden-1 input, the v112 snapshot structure). Returns (expected, info).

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
    # C142 一条龙 (v113 §6.2 "组成顺子的骰子"): the run of consecutive effective pips the straight uses (C29's shorter
    # straight included; with several runs the longest, then the highest; W4-05), and for each of its pips the leftmost
    # submitted die whose effective pip equals it. Targets in submission order.
    straight_dice = []
    if straight_hit:
        runs, run = [], []
        for v in sorted(set(pips)):
            if run and v == run[-1] + 1:
                run.append(v)
            else:
                if run:
                    runs.append(run)
                run = [v]
        runs.append(run)
        segment = max((r for r in runs if len(r) >= need), key=lambda r: (len(r), r[-1]))
        straight_dice = sorted(pips.index(v) for v in segment)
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
        if cid in ("C66", "C67"): return any(v in p["pips"] for v in pips)
        if cid in ("C68", "C102"): return chances == 1
        if cid == "C69": return red_count >= p["minRedGroup"]  # v113 §6.3: the red group of 红火, pool and virtual reds included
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

    # Step 6: retriggers, by source order. A sealed die still records its count.
    # p1.1.3 (v113 §6.2, §6.3): C64 counts 2; C65 always retriggers the last die (no full-capacity condition); C69 only when
    # the red group reaches minRedGroup (3), 2 each; C142 retriggers each die of the straight once.
    retriggers = [0] * n
    for s in sources:
        a = s["ability"]
        if a == "C64":
            if par(a)["index"] < n: retriggers[par(a)["index"]] += par(a)["retriggers"]
        elif a == "C65":
            retriggers[n - 1] += par(a)["retriggers"]
        elif a in ("C66", "C67"):
            for i in range(n):
                if pips[i] in par(a)["pips"]: retriggers[i] += par(a)["retriggers"]
        elif a == "C68":
            if chances == 1:
                for i in range(n): retriggers[i] += par(a)["retriggers"]
        elif a == "C69":
            if red_count >= par(a)["minRedGroup"]:
                for i in red_members: retriggers[i] += par(a)["retriggers"]
        elif a == "C109":
            if n % 2 == 1 and n >= par(a)["minDice"]: retriggers[(n - 1) // 2] += par(a)["retriggers"]
        elif a == "C142":
            for i in straight_dice: retriggers[i] += par(a)["retriggers"]
        elif a == "C143":
            for i in range(n):
                if counts[pips[i]] == par(a)["requiredDice"]: retriggers[i] += par(a)["retriggers"]
    pip_sum = sum(contributions[i] * (1 + retriggers[i]) for i in range(n))
    # C158 回旋镖 (v113 §6.1, A03, A04): n = for every submitted die that is not sealed, its retrigger count plus the number
    # of effective 表里如一 sources (each counts once per unsealed submitted die, whatever it adds; W4-04).
    mirror_sources = sum(1 for s in sources if s["ability"] == "C94")
    echo_count = sum(retriggers[i] + mirror_sources for i in range(n) if not sealed[i])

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
        # p1.1.3 (v113 §6.1, §6.2; "125^e / 100^e、105^k / 100^k（约分）", "f / 1"): one factor per triggered source.
        if a == "C47": return Fraction(p["multiplierPerController100"], 100) ** held
        if a == "C151": return Fraction(p["multiplierPerEmptyOrdinarySlot100"], 100) ** empty_slots
        if a == "C157":
            missing = max(0, cfg["initialDiceCount"] - permanent)
            return Fraction(min(p["maxScoreMultiplier100"], p["scoreMultiplier100"] + p["perMissingDie100"] * missing), 100)
        if a == "C158": return Fraction(p["echoMultiplier100"], 100) ** echo_count if echo_count else None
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
            "kinds": {s["emitter"]: s["ability"] for s in sources}, "echoCount": echo_count, "straightDice": straight_dice}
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
    requirePermanentDice. The submit capacity is not compared any more. Scatter cannot be upgraded (v111 §3.1)."""
    hands = {h["id"]: h for h in cfg["handDefinitions"]}
    colors = {c["id"]: c for c in cfg["colorDefinitions"]}
    require(hand_id in hands or hand_id in colors, f"{hand_id!r} is not an upgradable hand or colour (散点不可升级, v111 §3.1)")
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
}
FUNCTION_INPUT_KEYS = {
    "windowCandidates": {"cycle", "usedModifierIds"}, "handDisableCandidates": {"controllers", "stageDisabledIds", "active", "ticket"},
    "stageScoreAfter": {"before", "hand", "active"}, "rollToll": {"rollsUsed", "active", "amount", "wallet"},
    "handCapacity": {"controllers", "bindings", "stageDisabledIds", "handDisabledIds", "modifierId", "itemCapacityBonus", "debug"},
    "handUpgradeLegal": {"id", "level", "permanentDice"}, "altarGrowth": {"soldDefinitionId", "enchantmentId"},
    "specialDiePipRanks": {"permanentDice"},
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
# W3B2_NOTES §5 output with the p1.1.1 configuration: the procedure below must reproduce it (self-check, W4-14).
W3B2_P111_SHELVES = {
    (1, 1): "C59:none,C105:none,C64:none,C153:none", (1, 0): "C48:none,C65:none,C31:none,C36:slotless",
    (1, 20261030): "C135:none,C30:submit1,C150:roll1,C74:none", (1, 4294967295): "C142:none,C42:none,C139:none,C13:none",
    (3, 1): "C59:slotless,C155:none,C05:none,C50:submit1", (3, 0): "C48:none,C126:none,C89:mult2,C49:none",
    (3, 20261030): "C135:mult2,C08:mult2,C36:none,C115:roll1", (3, 4294967295): "C142:none,C97:slotless,C138:base10,C141:base10",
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


def check_shelf_procedure():
    """Reproduce W3B2_NOTES §5 before the procedure is used with p1.1.3. W3B2 ran before the p1.1.1 calibration moved
    C53 错乱乘积 from 罕见 4 to 稀有 7 (v111 §4.1 "校准后由罕见 4 上调"; v111 W4_OPEN_READINGS "配置定稿后的重生成"), so the
    frozen final p1.1.1 configuration is taken with C53 put back to uncommon / 4 gold / weight 4 (W4-14)."""
    base = load(SHELF_BASELINE_CONFIG)
    require(base.get("configVersion") == "p1.1.1", "the shelf baseline configuration is not p1.1.1")
    c53 = next(c for c in base["controllers"] if c["id"] == "C53")
    require((c53["rarity"], c53["buyPrice"], c53["offerWeight"]) == ("rare", 7, 2), "C53 in the frozen p1.1.1 configuration")
    c53.update(rarity="uncommon", buyPrice=4, offerWeight=4)
    bad = [f"cycle {c}, seed {s}: {shelf(base, s, c)} != {want}" for (c, s), want in W3B2_P111_SHELVES.items() if shelf(base, s, c) != want]
    require(not bad, "the shelf procedure does not reproduce W3B2_NOTES §5:\n  " + "\n  ".join(bad))
    return len(W3B2_P111_SHELVES)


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
    """A legal p1.1.3 frozen submission. Structural problems always raise. Problems that only say "a formal p1.1.3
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
        need(d not in retired_controller_ids(cfg), f"retired controller {d} (RULES_DELTA v113 §6.1)")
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
    # v111 §9.3 (unique list extended by v113 §6.5): a formal game never holds two copies of a unique card; debug may (W4-13).
    held = Counter(c["definitionId"] for c in ctl)
    twice = [d for d in ordered(set(cfg["shop"]["uniqueControllerIds"])) if held[d] > 1]
    formal(debug or not twice, f"同时持有两张同名唯一卡 {'、'.join(twice)}：p1.1.3 正式局不会出现（v111 §9.3、v113 §6.5），只有调试局可以")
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
            formal(not disabled, f"{inp['modifierId'] or '没有生效的减益'}：p1.1.3 正式局没有失效名单（本关失效名单恒空，v112 §4.4），这里有 {len(disabled)} 张")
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
    formal(inp["capacity"] >= capacity, f"提交栏 {inp['capacity']} 格少于 p1.1.3 本手的格数 {capacity}（v113 §2 按“本关 ∪ 本手”失效名单重算；只有扩容符能再加格）")
    formal(inp["rollsUsed"] + inp["rollsRemaining"] >= rolls, f"本手投掷预算 {inp['rollsUsed'] + inp['rollsRemaining']} 少于 p1.1.3 的每手投掷次数 {rolls}")
    formal(inp["submissionsRemainingBefore"] <= chances and ordinal == chances - inp["submissionsRemainingBefore"],
           f"提交次数与 p1.1.3 入关时的本关提交次数 {chances} 不一致")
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


# ---- the inputs of GoldenScoresV112.json, recomputed under p1.1.3 --------------------------------------------------

def source_vectors():
    for path in SOURCE_CANDIDATES:
        if path.exists():
            return path
    raise ValueError("GoldenScoresV112.json not found at " + " or ".join(rel(p) for p in SOURCE_CANDIDATES))


def carried_cases(cfg):
    """Every input of GoldenScoresV112.json without a retired card, unchanged, scored under p1.1.3 (W4-01).
    Only `id`, `source`, `description`, `cardId`, `family`, `tags`, `derivedFrom.file/id` and `input` are read."""
    path = source_vectors()
    content = load(path)
    require(content.get("schema") == "v112-golden-1" and content.get("configVersion") == "p1.1.2", "GoldenScoresV112.json header")
    retired = set(RETIRED_CARDS)
    cases, infos, excluded = [], [], []
    for old in content["cases"]:
        inp = copy.deepcopy(old["input"])
        found = ordered({c["definitionId"] for c in inp["controllers"]} & retired)
        if found:
            excluded.append({"file": rel(path), "id": old["id"], "v112Source": old["source"], "cards": found,
                             "reason": f"含已退役的卡牌 {'、'.join(found)}（RULES_DELTA v113 §6.1：C78、C79 进入 removedControllerIds），输入里出现即为非法",
                             "description": old["description"], "v112Tags": list(old.get("tags", []))})
            continue
        case_id = f"V112-{old['id']}"
        remote = any(d["faces"] and d["pip"] != next(f["pip"] for f in d["faces"] if f["faceId"] == d["faceId"]) for d in inp["dice"])
        notes = validate(case_id, inp, cfg, remote_allowed=remote, carried=True)
        expected, info = score(inp, cfg)
        origin = old.get("derivedFrom")
        case = {"id": case_id, "description": f"V112 样例 {old['id']} 的输入按 p1.1.3 重算。原说明：{old['description']}", "source": SOURCE_LABEL}
        case.update({k: old[k] for k in ("cardId", "family") if k in old})
        case.update({"derivedFrom": {"file": rel(path), "id": old["id"], "v112Source": old["source"],
                                     "origin": {"file": origin["file"], "id": origin["id"]} if origin else None,
                                     "v112Tags": list(old.get("tags", [])), "rewrites": [], "notes": notes},
                     "handChecked": False, "input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
    return cases, infos, excluded, len(content["cases"])


# ---- new scoring cases ---------------------------------------------------------------------------------------------

PAIR = "3b 3b 5b 4r 2b"    # 17 pips, one pair, mixed colours, one red, capacity 5 filled          -> 34
FOUR = "3b 3b 5b 4r"       # 15 pips, one pair, mixed colours, 4 permanent dice, 1 empty submit slot -> 30
THREE = "3b 3b 5b"         # 11 pips, one pair, all blue (+0.25), 3 permanent dice                 -> 27.5
RED3 = "4r 4r 4r 2b 6b"    # 20 pips, trips, red group 3 (x2)                                        -> 160
STR = "1r 2b 3b 4r 5b"     # 15 pips, straight x10, mixed colours                                    -> 150

# RULES_DELTA v113 §11 scoring rows and the worked examples of §2 and §6. Every tag needs a case.
SPEC11_SCORING_TAGS = (
    ["宁缺毋滥:5颗", "宁缺毋滥:4颗", "宁缺毋滥:3颗", "宁缺毋滥:2颗", "宁缺毋滥:1颗", "宁缺毋滥:临时骰",
     "回旋镖:多张再计卡", "回旋镖:表里如一1张", "回旋镖:表里如一2张", "回旋镖:封印", "回旋镖:模仿", "回旋镖:凡人减半", "回旋镖:n=0",
     "留白:加成加乘法", "控制欲:加成加乘法",
     "一条龙:5连", "一条龙:6连", "一条龙:简单顺子", "一条龙:重复点数只取最左",
     "一马当先", "压轴好戏:没占满", "红色共鸣:红组2", "红色共鸣:红组3", "红色共鸣:红组4", "红色共鸣:场外红人", "红色共鸣:锦上添红", "精兵简政",
     "按手容量:缴械抽中增加提交", "按手容量:缴械抽中大量提交", "按手容量:缴械抽中简化提交", "按手容量:缴械抽中模仿", "按手容量:扩容符", "按手容量:窄门"]
    + ["§2例", "§6.1宁缺毋滥表", "§6.1例n=8", "§6.1例封印n=5"])
# Tags by which a consumer (the C# comparison) picks C69 红色共鸣 cases under the p1.1.3 threshold minRedGroup 3 (v113 §6.3):
# tag -> (real C69 instances, how many of them trigger, red group reaches minRedGroup). mimic_hit also has a C41 directly
# left of the real card with bindings null whose copy triggers; disabled has the real card on the disabled list.
C69_CONSUMER_TAGS = {"C69:hit": (1, 1, True), "C69:two_hit": (2, 2, True), "C69:three_hit": (3, 3, True), "C69:mimic_hit": (1, 1, True),
                     "C69:disabled": (1, 0, True), "C69:miss": (1, 0, False), "C69:two_miss": (2, 0, False)}


def build_new_cases(cfg):
    """Hand-written cases for the RULES_DELTA v113 §2 / §6 examples and the scoring rows of §11. Ids Z001 onwards."""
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
        case_id = f"Z{counter[0]:03d}"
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
            case["handChecks"] = {"expected": pins, "afterScorePlan": plan or {},
                                  "capacityBeforeItems": hc}
        case.update({"input": inp, "expected": expected})
        cases.append(case)
        infos.append(info)
        return case

    fac = lambda emitter, ability, num, den: {"emitterId": emitter, "abilityId": ability, "numerator": str(num), "denominator": str(den)}  # noqa: E731
    T, F = True, False

    # ---- §6.1 C157 宁缺毋滥: f = min(5, 2 + max(0, 5 - P)), P the frozen permanent dice (temporary dice do not count) ----
    add("§6.1 宁缺毋滥 5 颗永久骰 ×2：17×2×2=68", PAIR, "C157", s="68", chk={"multiplierFactors": [fac("ctl_01", "C157", 2, 1)]},
        tag=("宁缺毋滥:5颗", "§6.1宁缺毋滥表", "C157:effect"))
    add("§6.1 宁缺毋滥 4 颗 ×3：15×2×3=90", FOUR, "C157", s="90", chk={"multiplierFactors": [fac("ctl_01", "C157", 3, 1)]},
        tag=("宁缺毋滥:4颗", "§6.1宁缺毋滥表"))
    add("§6.1 宁缺毋滥 3 颗 ×4：11×2×1.25×4=110", THREE, "C157", s="110", chk={"multiplierFactors": [fac("ctl_01", "C157", 4, 1)]},
        tag=("宁缺毋滥:3颗", "§6.1宁缺毋滥表"))
    add("§6.1 宁缺毋滥 2 颗 ×5：6×2×1.25×5=75", "3b 3b", "C157", s="75", chk={"multiplierFactors": [fac("ctl_01", "C157", 5, 1)]},
        tag=("宁缺毋滥:2颗", "§6.1宁缺毋滥表"))
    add("宁缺毋滥 1 颗仍是 ×5（最多 ×5）：6×1.25×5=37.5", "6b", "C157", s="37", chk={"multiplierFactors": [fac("ctl_01", "C157", 5, 1)]},
        tag=("宁缺毋滥:1颗", "§6.1宁缺毋滥表"))
    add("宁缺毋滥 3 颗永久骰 + 2 颗临时骰：临时骰不算，×4：19×2×1.25×4=190", "3b 3b 5b 6b:temp 2b:temp", "C157", s="190",
        chk={"multiplierFactors": [fac("ctl_01", "C157", 4, 1)]}, tag="宁缺毋滥:临时骰")
    add("宁缺毋滥 8 颗永久骰（5 颗提交、3 颗留池）仍 ×2：34×2=68", PAIR, "C157", p="1b 2b 6b", s="68",
        chk={"multiplierFactors": [fac("ctl_01", "C157", 2, 1)]}, tag="宁缺毋滥:8颗")
    add("缴械抽中宁缺毋滥：本手没有因子，稳稳乘数照常：17×2×3=102", PAIR, "C157 C46", mod="B25", pick=0, s="102",
        chk={"multiplierFactors": [], "triggeredSourceIds": ["ctl_02"]}, tag="C157:none")
    add("百变模仿复制宁缺毋滥：4 颗两份 ×3 = ×9：15×2×9=270", FOUR, "C41 C157", s="270",
        chk={"multiplierFactors": [fac("ctl_01", "C157", 3, 1), fac("ctl_02", "C157", 3, 1)]}, tag="C157:mimic")
    add("凡人 宁缺毋滥 3 颗 ×4 → ×2.5：27.5×2.5=68.75", THREE, "C157", mod="B29", s="68", chk={"multiplierFactors": [fac("ctl_01", "C157", 5, 2)]},
        tag="C157:mortal")
    add("调试 同名两张宁缺毋滥 5 颗（唯一卡只在调试局重复）：×2×2：34×4=136", PAIR, "C157 C157", debug=True, s="136",
        chk={"controllerMultiplierNumerator": "4", "controllerMultiplierDenominator": "1"}, tag="C157:stack")
    add("精兵简政与宁缺毋滥 3 颗：×5×4=×20：27.5×20=550", THREE, "C103 C157", s="550",
        chk={"multiplierFactors": [fac("ctl_01", "C103", 5, 1), fac("ctl_02", "C157", 4, 1)]}, tag="精兵简政")

    # ---- §6.1 C158 回旋镖: (11/10)^n, n = Σ over unsealed submitted dice of (retriggers + effective 表里如一 sources) ----
    add("§6.1 例 回旋镖：提交 6、6、3、2，好事成双让两颗 6 各再计 2 次，一张表里如一：n=2+2+4=8：(7×3+7×3+7+7)×2×1.25×1.1^8=300.1",
        "6b 6b 3b 2b", "C143 C94 C158", s="300",
        chk={"pipRetriggers": [2, 2, 0, 0], "pipContributions": [7, 7, 7, 7], "pipSum": "56",
             "multiplierFactors": [fac("ctl_03", "C158", 214358881, 100000000)]},
        tag=("§6.1例n=8", "回旋镖:表里如一1张", "C158:effect"))
    add("§6.1 例 续：第一颗 6 被出头鸟封印：n=2+3=5：(0+7×3+7+7)×2×1.25×1.1^5=140.9", "6b 6b 3b 2b", "C143 C94 C158", mod="B05", s="140",
        chk={"sealedDice": [T, F, F, F], "pipRetriggers": [2, 2, 0, 0], "pipSum": "35", "multiplierFactors": [fac("ctl_03", "C158", 161051, 100000)]},
        tag=("§6.1例封印n=5", "回旋镖:封印"))
    add("回旋镖 多张再计卡：一马当先 2 次、压轴好戏 2 次、小小回声给 1、2 各 1 次：r=3,1,0,0,2，n=6：33×1.1^6=58.5", "1b 2b 3b 4r 6b",
        "C64 C65 C66 C158", s="58",
        chk={"pipRetriggers": [3, 1, 0, 0, 2], "pipSum": "33", "multiplierFactors": [fac("ctl_04", "C158", 1771561, 1000000)]},
        tag=("回旋镖:多张再计卡", "一马当先", "压轴好戏:占满"))
    add("回旋镖 两张表里如一：每颗未封印骰算 2 次，n=4：(4+3+3)+(2+5+5)=22：22×1.25×1.1^4=40.3", "4b 2b", "C94 C94 C158", s="40",
        chk={"pipContributions": [10, 12], "multiplierFactors": [fac("ctl_03", "C158", 14641, 10000)]}, tag="回旋镖:表里如一2张")
    add("回旋镖 百变模仿复制：一马当先让 6 再计 2 次，n=2，两份 ×1.21：24×2×1.25×1.4641=87.8", "6b 3b 3b", "C64 C41 C158", s="87",
        chk={"multiplierFactors": [fac("ctl_02", "C158", 121, 100), fac("ctl_03", "C158", 121, 100)]}, tag=("回旋镖:模仿", "C158:mimic"))
    add("凡人 回旋镖 ×1.21 → ×1.105：60×1.105=66.3", "6b 3b 3b", "C64 C158", mod="B29", s="66",
        chk={"multiplierFactors": [fac("ctl_02", "C158", 221, 200)]}, tag=("回旋镖:凡人减半", "C158:mortal"))
    add("回旋镖 n = 0：没有再计、没有表里如一，不记因子：17×2=34", PAIR, "C158", s="34",
        chk={"multiplierFactors": [], "triggeredSourceIds": ["ctl_01"]}, tag=("回旋镖:n=0", "C158:none"))
    add("回旋镖 n = 0 也总是触发：倍率附魔照给 +1.5：17×2×2.5=85", PAIR, "C158:mult2", s="85",
        chk={"multiplierFactors": [], "enchantAdditiveCount": 1, "triggeredSourceIds": ["ctl_01"]}, tag="回旋镖:n=0")
    add("缴械抽中回旋镖：本手没有因子，一马当先照常：(17+6)×2=46", PAIR, "C64 C158", mod="B25", pick=1, s="46",
        chk={"multiplierFactors": [], "triggeredSourceIds": ["ctl_01"]}, tag="回旋镖:缴械失效")
    add("回旋镖 釜底抽薪把表里如一的对面点数 1 减半为 0 仍算 1 次（W4-04）：6+0、3+2，n=2：11×1.25×1.21=16.6", "6b 3b", "C94 C158", mod="B39", s="16",
        chk={"pipContributions": [6, 5], "multiplierFactors": [fac("ctl_02", "C158", 121, 100)]}, tag="回旋镖:表里如一减半为0")
    add("调试 同名两张回旋镖：一马当先 n=2，两份 ×1.21：60×1.4641=87.8", "6b 3b 3b", "C64 C158 C158", debug=True, s="87",
        chk={"controllerMultiplierNumerator": "14641", "controllerMultiplierDenominator": "10000"}, tag="C158:stack")
    add("回旋镖 封印骰的再计不算（A03）：出头鸟封 6，一马当先的 2 次不进 n；小小回声让 1 再计 1 次：n=1：(0+3+1×2)×1.25×1.1=6.9", "6b 3b 1b",
        "C64 C66 C158", mod="B05", s="6",
        chk={"sealedDice": [T, F, F], "pipRetriggers": [2, 0, 1], "pipSum": "5", "multiplierFactors": [fac("ctl_03", "C158", 11, 10)]},
        tag="回旋镖:封印")

    # ---- §6.2 C142 一条龙: x3 on the controller side and one retrigger for each die of the straight ----
    add("一条龙 5 连：五颗各再计 1 次、×3：30×10×3=900", STR, "C142", s="900",
        chk={"pipRetriggers": [1, 1, 1, 1, 1], "pipSum": "30", "multiplierFactors": [fac("ctl_01", "C142", 3, 1)], "handMultAdd100": 0,
             "totalHandMult100": 1000}, tag=("一条龙:5连", "C142:effect"))
    add("一条龙 6 连（增加提交给 6 格）：六颗各再计 1 次：42×10×3=1260", "1r 2b 3b 4r 5b 6b", "C21 C142", s="1260", hc=6,
        chk={"pipRetriggers": [1, 1, 1, 1, 1, 1], "pipSum": "42"}, tag="一条龙:6连")
    add("一条龙 简单顺子：2、3、4、5、5 成四连顺子，2、3、4、5 各取最左一颗再计：(19+14)×12×3=1188", "2b 3b 4r 5b 5b", "C29 C142", s="1188",
        chk={"pipRetriggers": [1, 1, 1, 1, 0], "totalHandMult100": 1200, "primaryHandId": "straight"},
        tag=("一条龙:简单顺子", "一条龙:重复点数只取最左"))
    add("一条龙 重复点数只取最左：4、3、4、2、5 中第二颗 4 不再计：(18+14)×12×3=1152", "4r 3b 4b 2b 5b", "C29 C142", s="1152",
        chk={"pipRetriggers": [1, 1, 0, 1, 1]}, tag="一条龙:重复点数只取最左")
    add("一条龙 没有顺子：不触发（效果为零）：17×2=34", PAIR, "C142", s="34", chk={"triggeredSourceIds": [], "multiplierFactors": []},
        tag="C142:none")
    add("百变模仿复制一条龙：再计与因子各两份：45×10×9=4050", STR, "C41 C142", s="4050",
        chk={"pipRetriggers": [2, 2, 2, 2, 2], "controllerMultiplierNumerator": "9"}, tag="C142:mimic")
    add("凡人 一条龙 ×3 → ×2，再计不受影响：30×10×2=600", STR, "C142", mod="B29", s="600",
        chk={"multiplierFactors": [fac("ctl_01", "C142", 2, 1)], "pipRetriggers": [1, 1, 1, 1, 1]}, tag="C142:mortal")
    add("一条龙与回旋镖：5 次再计，n=5：900×1.1^5=1449.5", STR, "C142 C158", s="1449",
        chk={"multiplierFactors": [fac("ctl_01", "C142", 3, 1), fac("ctl_02", "C158", 161051, 100000)]}, tag="回旋镖:一条龙")
    add("一条龙 顺子骰被出头鸟封印：再计照记、贡献 0，回旋镖不算它：n=4：20×10×3×1.4641=878.5", STR, "C142 C158", mod="B05", s="878",
        chk={"sealedDice": [F, F, F, F, T], "pipRetriggers": [1, 1, 1, 1, 1], "pipSum": "20",
             "multiplierFactors": [fac("ctl_01", "C142", 3, 1), fac("ctl_02", "C158", 14641, 10000)]}, tag="回旋镖:封印")
    add("调试 同名两张一条龙：再计与因子各两份：45×10×9=4050", STR, "C142 C142", debug=True, s="4050",
        chk={"pipRetriggers": [2, 2, 2, 2, 2]}, tag="C142:stack")
    add("一条龙 乾坤颠倒：1–5 读 6–2 仍是顺子，五颗各再计：40×10×3=1200", STR, "C142", mod="B40", s="1200", chk={"pipSum": "40"},
        tag="一条龙:乾坤颠倒")
    add("一条龙 不要奇数把 1–5 变成 2、2、4、4、6：没有顺子，不触发：18×3=54", "1b 2b 3b 4r 5b", "C12 C142", s="54",
        chk={"triggeredSourceIds": ["ctl_01"], "primaryHandId": "two_pair"}, tag="一条龙:不要奇数")

    # ---- §6.2 C151 留白: +1.25 and x5/4 per empty ordinary card slot ----
    add("留白 5 栏占 1、空 4：加成 +5，×(5/4)^4=625/256：17×2×6×2.44=498.0", PAIR, "C151", s="498",
        chk={"additiveTotal100": 500, "multiplierFactors": [fac("ctl_01", "C151", 625, 256)]}, tag=("留白:加成加乘法", "C151:effect"))
    add("留白 5 栏全占：不触发，加成与因子都没有：17×2=34", PAIR, "C151 C02 C10 C14 C144", s="34",
        chk={"triggeredSourceIds": [], "multiplierFactors": [], "additiveTotal100": 0}, tag="C151:none")
    add("百变模仿复制留白：5 栏占 2、空 3，两份 +3.75、两份 ×(5/4)^3：17×2×8.5×(125/64)^2=1102.4", PAIR, "C41 C151", s="1102",
        chk={"additiveTotal100": 750, "multiplierFactors": [fac("ctl_01", "C151", 125, 64), fac("ctl_02", "C151", 125, 64)]}, tag="C151:mimic")
    add("凡人 留白 ×625/256 → ×881/512：17×2×6×1.7207=351.0", PAIR, "C151", mod="B29", s="351",
        chk={"multiplierFactors": [fac("ctl_01", "C151", 881, 512)], "additiveTotal100": 500}, tag="C151:mortal")
    add("留白 带不占栏位附魔的卡不占格：5 栏占 1、空 4，稳稳乘数 +2：17×2×8×625/256=664.1", PAIR, "C151 C46:slotless", s="664",
        chk={"additiveTotal100": 700, "multiplierFactors": [fac("ctl_01", "C151", 625, 256)]}, tag="留白:不占栏位")
    add("调试 同名两张留白：空 3，两份 +3.75、两份 ×(5/4)^3：1102", PAIR, "C151 C151", debug=True, s="1102",
        chk={"additiveTotal100": 750}, tag="C151:stack")
    add("留白 7 栏占 6、空 1：加成 +1.25、×1.25：17×2×2.25×1.25=95.6", PAIR, "C151 C02 C10 C14 C144 C32", slots=7, s="95",
        chk={"additiveTotal100": 125, "multiplierFactors": [fac("ctl_01", "C151", 5, 4)]}, tag="留白:空1")

    # ---- §6.2 C47 控制欲: +0.6 and x21/20 per held card (itself, slotless and disabled cards included; a mimic is one card) ----
    add("控制欲 只有自己（1 件）：加成 +0.6、×1.05：17×2×1.6×1.05=57.1", PAIR, "C47", s="57",
        chk={"additiveTotal100": 60, "multiplierFactors": [fac("ctl_01", "C47", 21, 20)]}, tag=("控制欲:加成加乘法", "C47:effect"))
    add("控制欲 7 件：加成 +4.2、×1.05^7：17×2×5.2×1.4071=248.8", PAIR, "C47 C10 C14 C144 C02 C32 C88", s="248",
        chk={"additiveTotal100": 420, "multiplierFactors": [fac("ctl_01", "C47", 1801088541, 1280000000)]}, tag="控制欲:7件")
    add("缴械抽中控制欲：本手没有加成与因子：17×2×3=102", PAIR, "C47 C46", mod="B25", pick=0, s="102",
        chk={"multiplierFactors": [], "additiveTotal100": 200}, tag="C47:none")
    add("百变模仿复制控制欲：2 件（模仿只算 1 件），两份 +1.2、两份 ×1.1025：17×2×3.4×1.2155=140.5", PAIR, "C41 C47", s="140",
        chk={"additiveTotal100": 240, "multiplierFactors": [fac("ctl_01", "C47", 441, 400), fac("ctl_02", "C47", 441, 400)]}, tag="C47:mimic")
    add("凡人 控制欲 3 件 ×1.157625 → ×1.0788125：17×2×2.8×1.0788=102.7", PAIR, "C47 C10 C14", mod="B29", s="102",
        chk={"multiplierFactors": [fac("ctl_01", "C47", 17261, 16000)]}, tag="C47:mortal")
    add("控制欲 缴械失效的卡也计入件数：3 件 +1.8、×1.157625；稳稳分数 +30：47×2×2.8×1.1576=304.7", PAIR, "C47 C46 C50", mod="B25", pick=1, s="304",
        chk={"additiveTotal100": 180, "multiplierFactors": [fac("ctl_01", "C47", 9261, 8000)], "baseTotal": "47"}, tag="控制欲:失效卡计入")
    add("调试 同名两张控制欲：2 件，两份 +1.2、两份 ×1.1025：140", PAIR, "C47 C47", debug=True, s="140", chk={"additiveTotal100": 240},
        tag="C47:stack")

    # ---- §6.3 C64 一马当先: the first submitted die retriggers twice ----
    add("一马当先 第一颗再计 2 次：(17+6)×2=46", PAIR, "C64", s="46", chk={"pipRetriggers": [2, 0, 0, 0, 0]}, tag=("一马当先", "C64:effect"))
    add("一马当先 第一颗被出头鸟封印：再计 2 次照记、贡献 0（效果为零）：6×2×1.25=15", "6b 3b 3b", "C64", mod="B05", s="15",
        chk={"pipRetriggers": [2, 0, 0], "sealedDice": [T, F, F]}, tag="C64:none")
    add("百变模仿复制一马当先：第一颗再计 4 次：(17+12)×2=58", PAIR, "C41 C64", s="58", chk={"pipRetriggers": [4, 0, 0, 0, 0]}, tag="C64:mimic")
    add("凡人 一马当先不受影响：(17+6)×2=46", PAIR, "C64", mod="B29", s="46", chk={"multiplierFactors": []}, tag="C64:mortal")

    # ---- §6.3 C65 压轴好戏: the last submitted die always retriggers twice (no full-capacity condition) ----
    add("压轴好戏 没占满（4/5 格）：最后一颗再计 2 次：(15+8)×2=46", FOUR, "C65", s="46", chk={"pipRetriggers": [0, 0, 0, 2]},
        tag=("压轴好戏:没占满", "C65:effect"))
    add("压轴好戏 占满照旧：最后一颗 2 再计 2 次：(17+4)×2=42", PAIR, "C65", s="42", chk={"pipRetriggers": [0, 0, 0, 0, 2]}, tag="压轴好戏:占满")
    add("压轴好戏 只交一颗：它就是最后一颗，与一马当先合计再计 4 次：6×5×1.25=37.5", "6b", "C64 C65", s="37", chk={"pipRetriggers": [4]},
        tag="压轴好戏:单颗")
    add("压轴好戏 最后一颗被出头鸟封印（效果为零）：6×2×1.25=15", "3b 3b 6b", "C65", mod="B05", s="15",
        chk={"pipRetriggers": [0, 0, 2], "sealedDice": [F, F, T]}, tag="C65:none")
    add("百变模仿复制压轴好戏：最后一颗再计 4 次：(15+16)×2=62", FOUR, "C41 C65", s="62", chk={"pipRetriggers": [0, 0, 0, 4]}, tag="C65:mimic")
    add("凡人 压轴好戏不受影响：(15+8)×2=46", FOUR, "C65", mod="B29", s="46", tag="C65:mortal")

    # ---- §6.3 C69 红色共鸣: from a red group of 3 (as 红火 counts it), each submitted member retriggers twice ----
    add("红色共鸣 红组 2 颗：不到 3 颗，不触发（效果为零）：10×2=20", "4r 4r 2b", "C69", s="20",
        chk={"redCount": 2, "pipRetriggers": [0, 0, 0], "triggeredSourceIds": []}, tag=("红色共鸣:红组2", "C69:none"))
    add("红色共鸣 红组 3 颗：三颗各再计 2 次：(20+24)×4×2=352", RED3, "C69", s="352", chk={"pipRetriggers": [2, 2, 2, 0, 0], "redMult100": 200},
        tag=("红色共鸣:红组3", "C69:effect"))
    add("红色共鸣 红组 4 颗：(18+32)×8×3=1200", "4r 4r 4r 4r 2b", "C69", s="1200", chk={"pipRetriggers": [2, 2, 2, 2, 0], "redMult100": 300},
        tag="红色共鸣:红组4")
    add("红色共鸣 场外红人把留池的红 1 计入：红组 3 颗，两颗提交成员各再计 2 次：(10+16)×2×2=104", "4r 4r 2b", "C73 C69", p="1r", s="104",
        chk={"redCount": 3, "redPoolCount": 1, "pipRetriggers": [2, 2, 0], "triggeredSourceIds": ["ctl_01", "ctl_02"]}, tag="红色共鸣:场外红人")
    add("红色共鸣 锦上添红的虚拟一颗计入：红组 3 颗：(10+16)×2×2=104", "4r 4r 2b", "C146 C69", s="104",
        chk={"redCount": 3, "redBonusCount": 1, "pipRetriggers": [2, 2, 0]}, tag="红色共鸣:锦上添红")
    add("百变模仿复制红色共鸣：三颗各再计 4 次：(20+48)×4×2=544", RED3, "C41 C69", s="544", chk={"pipRetriggers": [4, 4, 4, 0, 0]}, tag="C69:mimic")
    add("凡人 红色共鸣不受影响：352", RED3, "C69", mod="B29", s="352", tag="C69:mortal")
    add("褪红 红组倍率定为 1，红色共鸣照常触发与再计：44×4=176", RED3, "C69", mod="B22", s="176",
        chk={"redMult100": 100, "triggeredSourceIds": ["ctl_01"], "pipRetriggers": [2, 2, 2, 0, 0]}, tag="红色共鸣:褪红")

    # ---- §6.3 C103 精兵简政: <= 4 permanent dice x3, <= 3 x5 ----
    add("精兵简政 4 颗永久骰 ×3：15×2×3=90", FOUR, "C103", s="90", chk={"multiplierFactors": [fac("ctl_01", "C103", 3, 1)]},
        tag=("精兵简政", "C103:effect"))
    add("精兵简政 3 颗永久骰 ×5：11×2×1.25×5=137.5", THREE, "C103", s="137", chk={"multiplierFactors": [fac("ctl_01", "C103", 5, 1)]},
        tag="精兵简政:3颗")
    add("精兵简政 5 颗永久骰不触发（效果为零）：34", PAIR, "C103", s="34", chk={"triggeredSourceIds": []}, tag="C103:none")
    add("精兵简政 3 颗永久 + 1 颗临时骰：仍 ×5：17×2×1.25×5=212.5", "3b 3b 5b 6b:temp", "C103", s="212",
        chk={"multiplierFactors": [fac("ctl_01", "C103", 5, 1)]}, tag="精兵简政:临时骰")
    add("百变模仿复制精兵简政：4 颗两份 ×3：15×2×9=270", FOUR, "C41 C103", s="270", tag="C103:mimic")
    add("凡人 精兵简政 ×5 → ×3：27.5×3=82.5", THREE, "C103", mod="B29", s="82", chk={"multiplierFactors": [fac("ctl_01", "C103", 3, 1)]},
        tag="C103:mortal")

    # ---- §2 the per-hand submit capacity (B25 缴械 draws the hand list first; frozen capacity = this hand's) ----
    add("§2 例 第一手：卡列 大量提交、四平八稳，缴械抽到大量提交：本手 5 格，交满 5 颗：17×2=34", PAIR, "C22 C31", mod="B25", pick=0, s="34", hc=5,
        tag=("§2例", "按手容量:缴械抽中大量提交"))
    add("§2 例 第二手：缴械抽到四平八稳：本手 7 格，交 6 颗（两对 3、6）：27×3=81", "3b 3b 5b 4r 6b 6b", "C22 C31", mod="B25", pick=1, ordinal=1,
        prev="pair", s="81", hc=7, chk={"primaryHandId": "two_pair"}, tag="§2例")
    add("缴械抽中大量提交：本手 5 格，有也不交只数 1 个空格：(15+15)×2=60", FOUR, "C22 C48", mod="B25", pick=0, s="60", hc=5,
        chk={"baseTotal": "30"}, tag="按手容量:缴械抽中大量提交")
    add("缴械抽中别的卡：大量提交照常，本手 7 格，有也不交 +45：(15+45)×2=120", FOUR, "C22 C48 C46", mod="B25", pick=2, s="120", hc=7,
        chk={"baseTotal": "60"}, tag="按手容量:缴械没抽中")
    add("缴械抽中增加提交：本手 5 格，有也不交 +15：(15+15)×2=60", FOUR, "C21 C48", mod="B25", pick=0, s="60", hc=5,
        tag="按手容量:缴械抽中增加提交")
    add("缴械抽中别的卡：增加提交照常，本手 6 格，有也不交 +30：(15+30)×2=90", FOUR, "C21 C48 C46", mod="B25", pick=2, s="90", hc=6,
        tag="按手容量:缴械没抽中")
    add("缴械抽中简化提交：本手 5 格（不是入关的 4 格），交 5 颗，没有 ×2.5：17×2×3=102", PAIR, "C09 C46", mod="B25", pick=0, s="102", hc=5,
        chk={"multiplierFactors": []}, tag="按手容量:缴械抽中简化提交")
    add("缴械抽中复制大量提交的百变模仿：本手 7 格（只有真实的大量提交 +2），有也不交 +45：(15+45)×2=120", FOUR, "C41 C22 C48", mod="B25", pick=0,
        s="120", hc=7, tag="按手容量:缴械抽中模仿")
    add("缴械抽中被复制的大量提交：模仿也没有它，本手 5 格，有也不交 +15：60", FOUR, "C41 C22 C48", mod="B25", pick=1, s="60", hc=5,
        tag=("按手容量:缴械抽中大量提交", "按手容量:缴械抽中模仿"))
    add("缴械抽中有也不交：百变模仿复制大量提交，5+2+2=9 格按上限 8 格：15×2=30", FOUR, "C41 C22 C48", mod="B25", pick=2, s="30", hc=8,
        tag="按手容量:上限8")
    add("缴械抽中稳稳乘数：百变模仿复制大量提交，本手 9 格按上限 8 格，有也不交 +60：(15+60)×2=150", FOUR, "C41 C22 C48 C46", mod="B25", pick=3,
        s="150", hc=8, chk={"baseTotal": "75"}, tag="按手容量:上限8")
    add("缴械抽中复制简化提交的百变模仿：真实的简化提交 −1 与 ×2.5 照常，本手 4 格：15×2×3×2.5=225", FOUR, "C41 C09 C46", mod="B25", pick=0,
        s="225", hc=4, chk={"multiplierFactors": [fac("ctl_02", "C09", 5, 2)]}, tag="按手容量:缴械抽中模仿")
    add("扩容符：本关用过 1 次，5+1=6 格，有也不交 +30：(15+30)×2=90", FOUR, "C48", cap=6, s="90", hc=5, chk={"baseTotal": "45"},
        tag="按手容量:扩容符")
    add("扩容符后缴械抽中大量提交：5+1=6 格，有也不交 +30：90", FOUR, "C22 C48", mod="B25", pick=0, cap=6, s="90", hc=5,
        tag=("按手容量:扩容符", "按手容量:缴械抽中大量提交"))
    add("窄门与增加提交：5−1+1=5 格，有也不交 +15：60", FOUR, "C21 C48", mod="B10", s="60", hc=5, tag="按手容量:窄门")
    add("窄门与简化提交：5−1−1=3 格，交 3 颗：11×2×1.25×2.5=68.75", THREE, "C09", mod="B10", s="68", hc=3, tag="按手容量:窄门")
    add("缴械抽中大量提交时交满 5 格、末颗 6：66大顺 +24：(21+24)×2=90", "3b 3b 5b 4r 6b", "C22 C20", mod="B25", pick=0, s="90", hc=5,
        chk={"pipContributions": [3, 3, 5, 4, 30]}, tag="按手容量:66大顺")
    add("缴械抽中增加提交时交满 5 格：少数派不触发：17×2=34", PAIR, "C21 C08", mod="B25", pick=0, s="34", hc=5, chk={"triggeredSourceIds": []},
        tag="按手容量:少数派")
    add("对照：没有缴械时增加提交给 6 格，交 5 颗少数派 +2：17×2×3=102", PAIR, "C21 C08", s="102", hc=6, chk={"triggeredSourceIds": ["ctl_02"]},
        tag="按手容量:少数派")

    # ---- §6.2 C100 祭坛: the multiplier reads growth unchanged; only the growth event changed (functions.altarGrowth) ----
    add("祭坛 卖过一张 6 金卡（成长 +24）：×1.49：34×1.49=50.7", PAIR, "C100:g=24", s="50", chk={"multiplierFactors": [fac("ctl_01", "C100", 149, 100)]},
        tag="祭坛:成长读值")
    add("凡人 祭坛 ×1.49 → ×1.245：34×1.245=42.3", PAIR, "C100:g=24", mod="B29", s="42", chk={"multiplierFactors": [fac("ctl_01", "C100", 249, 200)]},
        tag="祭坛:成长读值")

    # ---- §6.3 C69 红色共鸣 for consumers that pick cases by tag (C69_CONSUMER_TAGS). Every carried input with several C69 has
    # a red group of 2, which no longer reaches minRedGroup 3. Formal snapshots; C69 is not a unique card, so copies are legal.
    add("红色共鸣 一张、红组 3 颗（5、5、5）：三颗各再计 2 次，三条 ×4、红组 ×2：(5×3×3+2)×4×2=47×8=376", "5r 5r 5r 2b", "C69", s="376",
        chk={"redCount": 3, "redMult100": 200, "pipRetriggers": [2, 2, 2, 0], "pipSum": "47", "triggeredSourceIds": ["ctl_01"]}, tag="C69:hit")
    add("红色共鸣 两张、红组 3 颗（6、6、6）：两张都触发，三颗各再计 4 次：(6×5×3+1+2)×4×2=93×8=744", "6r 6r 6r 1b 2b", "C69 C69", s="744",
        chk={"redCount": 3, "pipRetriggers": [4, 4, 4, 0, 0], "pipSum": "93", "triggeredSourceIds": ["ctl_01", "ctl_02"]}, tag="C69:two_hit")
    add("红色共鸣 三张、红组 4 颗（2、2、2、2）：三张都触发，四颗各再计 6 次，四条 ×8、红组 ×3：(2×7×4+5)×8×3=61×24=1464", "2r 2r 2r 2r 5b",
        "C69 C69 C69", s="1464",
        chk={"redCount": 4, "redMult100": 300, "pipRetriggers": [6, 6, 6, 6, 0], "pipSum": "61", "triggeredSourceIds": ["ctl_01", "ctl_02", "ctl_03"]},
        tag="C69:three_hit")
    add("红色共鸣 百变模仿紧挨在真实卡左边（bindings 为 null，复制右邻）、红组 3 颗（3、3、3）：两个来源都触发，三颗各再计 4 次：(3×5×3+5+6)×4×2=56×8=448",
        "3r 3r 3r 5b 6b", "C41 C69", s="448",
        chk={"redCount": 3, "pipRetriggers": [4, 4, 4, 0, 0], "pipSum": "56", "triggeredSourceIds": ["ctl_01", "ctl_02"]}, tag="C69:mimic_hit")
    add("红色共鸣 被缴械抽中：红组 3 颗（4、4、4）也不触发，红组 ×2 照常：20×4×2=160", RED3, "C69", mod="B25", pick=0, s="160",
        chk={"redCount": 3, "redMult100": 200, "pipRetriggers": [0, 0, 0, 0, 0], "triggeredSourceIds": []}, tag="C69:disabled")
    add("红色共鸣 一张、红组恰好 2 颗（6、6）：不到 3 颗，不触发，两对 ×3：23×3=69", "6r 6r 3b 3b 5b", "C69", s="69",
        chk={"redCount": 2, "redMult100": 100, "pipRetriggers": [0, 0, 0, 0, 0], "triggeredSourceIds": []}, tag="C69:miss")
    add("红色共鸣 两张、红组恰好 2 颗（3、3）：两张都不触发，一对 ×2：19×2=38", "3r 3r 6b 2b 5b", "C69 C69", s="38",
        chk={"redCount": 2, "redMult100": 100, "pipRetriggers": [0, 0, 0, 0, 0], "triggeredSourceIds": []}, tag="C69:two_miss")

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
    # v113 §3: the 13 hands and the 2 colours below and at their maximum level; 七豹子、八豹子、四对子、六豹子 with one permanent die
    # short and with exactly enough.
    "handUpgradeLegal": ([f"{h}:{s}" for h in ("pair", "two_pair", "trips", "full_house", "three_pair", "quads", "two_trips", "five_kind",
                                               "four_pair", "six_kind", "seven_kind", "eight_kind", "straight", "all_blue", "all_red")
                          for s in ("未满级", "满级")]
                         + [f"永久骰{s}:{h}" for h in ("seven_kind", "eight_kind", "four_pair", "six_kind") for s in ("不够", "刚好")]),
    "altarGrowth": ["普通", "罕见", "稀有", "改价卡", "附魔不计", "祭坛本身"],
    "specialDiePipRanks": ["标准骰", "次数降序", "并列取大", "没出现不排名", "没有永久骰", "8颗"],
}
REQUIRED_UNLOCK_TAGS = ["3→2→1→0离开库存", "跨关保留", "徒手禁用钥匙串", "徒手不禁免费", "免费先于钥匙串", "多把先用最早", "撤回后顺序",
                        "撤回最后一颗", "没掷过拒绝", "§8例"]


def build_functions(cfg):
    """Vectors of the pure rule functions. Every expected value is written out by hand and compared. The first four are
    the p1.1.2 functions (RULES_DELTA v112 §2, §4.2, §4.4, §4.6; unchanged in p1.1.3), the last four are new (v113 §2, §3,
    §6.2, §7)."""
    out = {name: [] for name in FUNCTIONS}
    mismatches = []
    counters = Counter()
    prefix = {"windowCandidates": "WC", "handDisableCandidates": "HD", "stageScoreAfter": "SS", "rollToll": "RT",
              "handCapacity": "HC", "handUpgradeLegal": "HU", "altarGrowth": "AG", "specialDiePipRanks": "PR"}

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
    hu = lambda hid, level, perm: {"id": hid, "level": level, "permanentDice": perm}  # noqa: E731
    names_hu = {"pair": "一对", "two_pair": "两对", "trips": "三条", "full_house": "三条带一对", "three_pair": "三对子", "quads": "四条",
                "two_trips": "双三条", "five_kind": "豹子", "four_pair": "四对子", "six_kind": "六豹子", "seven_kind": "七豹子", "eight_kind": "八豹子",
                "straight": "顺子", "all_blue": "全蓝", "all_red": "全红"}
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


def v112_tags_of(case):
    return list((case.get("derivedFrom") or {}).get("v112Tags", []))


# The p1.1.2 coverage items (RULES_DELTA v112 §9 and §4 examples) carried with the p1.1.2 cases. "缴械:C78少算" left with
# its only input (V112 Y078 holds C78, excluded); every other item must still be present among the carried inputs.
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
V112_LOST_TAGS = ("缴械:C78少算",)


def without_card(inp, card):
    """The same snapshot with every instance of `card` disabled: no ability (and no copy of it), but it still holds its slot
    and counts as held (v112 §4.4 "失效的含义"). Used to see whether a card adds anything to a case."""
    out = copy.deepcopy(inp)
    off = set(out["disabledControllerIds"]) | {c["instanceId"] for c in out["controllers"] if c["definitionId"] == card}
    out["disabledControllerIds"] = [c["instanceId"] for c in out["controllers"] if c["instanceId"] in off]
    out["randomChoices"] = [e for e in out["randomChoices"] if e["ownerInstanceId"] not in off]
    return out


def v113_interaction_problems(cfg, cases, infos):
    """Every p1.1.3 card change (V113_EFFECTS): a case where it changes the score, a case where the card is held but adds
    nothing, a case where a mimic copies it, and a case under B29 凡人 (W4 brief, deliverable 2)."""
    problems = []
    for card in V113_EFFECTS:
        for kind in V113_INTERACTIONS:
            good = []
            for c, info in zip(cases, infos):
                if f"{card}:{kind}" not in c.get("tags", []):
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
            row["newCases"] += 1 if c["source"] == "new" else 0
            row["carriedCases"] += 0 if c["source"] == "new" else 1
            row["triggered"] += 1 if fired else 0
            row["mimicTriggered"] += 1 if any(kind[e] == "C41" for e in fired) else 0
            row["triggeredUnderB29"] += 1 if fired and inp["modifierId"] == "B29" else 0
            row["changesScore"] += 1 if score(without_card(inp, card), cfg)[0]["score"] != c["expected"]["score"] else 0
        out[card] = {k: row[k] for k in ("cases", "newCases", "carriedCases", "triggered", "mimicTriggered", "triggeredUnderB29", "changesScore")}
    return out


def c69_tag_problems(cfg, cases, infos):
    """Every C69 consumer tag has a case, and every tagged case is a new formal (non-debug) case that shows what the tag
    says: the number of real C69 and how many trigger, a red group of at least minRedGroup (hit / disabled) or of exactly
    minRedGroup - 1 (miss), the disabled list (only the C69 of a disabled case, empty otherwise), each red member retriggered
    `retriggers` times per triggering source, and for mimic_hit a C41 directly left of a real C69 (bindings null) whose
    copy triggers."""
    p = next(c for c in cfg["controllers"] if c["id"] == "C69")["parameters"]
    problems = []
    for tag, (reals, fire, reaches) in C69_CONSUMER_TAGS.items():
        tagged = [(c, info) for c, info in zip(cases, infos) if tag in c.get("tags", [])]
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
            ok = (c["source"] == "new" and not inp["debug"] and len(real) == reals and sum(1 for i in real if i in fired) == fire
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
    case among the carried p1.1.2 cases (their p1.1.2 tags), re-checked under p1.1.3."""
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
    tags = Counter(t for c in cases for t in c.get("tags", []))
    problems += [f"RULES_DELTA v113 §11 / §2 / §6 item without a scoring case: {t}" for t in SPEC11_SCORING_TAGS if not tags[t]]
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


# Numbers quoted in the rules text the configuration must agree with (v113 §2, §6, §9; v112 §3, §7.2; v111 §12.3).
# activeContentCount: 150 cards + 13 items + 11 services + 10 die upgrades (U07 removed, v113 §5) = 184.
SPEC_TOP = {"configVersion": CONFIG_VERSION, "saveSchemaVersion": 10, "maxHandLevel": 12, "maxColorLevel": 12, "goldAdd100": 50,
            "glassContributionMultiplier": 3, "glassBreakPercent": 15, "maxFaceWeight": 5, "bonusPerUnusedRoll": 3,
            "initialDiceCount": 5, "maxPermanentDice": 8, "initialSubmitCapacity": 5, "maxSubmitCapacity": 8, "activeContentCount": 184,
            "removedUpgradeIds": ["U07"]}
# v113 §6 tables: id -> (rarity, price, unique). C142 罕见 4 -> 稀有 6; U4 demotions; 灌铅 stays rare at 6.
SPEC_CARDS = {
    "C157": ("rare", 7, True), "C158": ("rare", 6, True), "C151": ("rare", 6, True), "C47": ("rare", 7, True), "C100": ("rare", 6, True),
    "C142": ("rare", 6, True), "C124": ("rare", 6, False), "C05": ("uncommon", 4, False), "C12": ("uncommon", 4, False),
    "C73": ("uncommon", 5, False), "C114": ("uncommon", 4, False), "C155": ("uncommon", 5, True),
}
# v111 §9.3 (19 cards) + v113 §6.5 (C157, C158, C142, C151, C47).
SPEC_UNIQUE = ordered(ids("C02 C09 C31 C33 C41 C42 C53 C54 C58 C71 C87 C89 C100 C101 C103 C125 C130 C138 C155") | ids("C157 C158 C142 C151 C47"))
# Cards whose whole parameter set the rules text fixes (no left-over p1.1.2 key such as C142's handMultAdd100).
SPEC_EXACT_PARAMS = ("C142", "C157", "C158", "C64", "C65", "C69", "C103")
# p1.1.2 rarity counts 29 / 87 / 34; C78 (uncommon) and C79 (rare) retired; C157, C158 rare; C142 uncommon -> rare;
# C05, C12, C73, C114, C155 rare -> uncommon (U4). 29 / 87-1-1+5 / 34-1+2+1-5 = 29 / 90 / 31.
SPEC_RARITY_COUNTS = (29, 90, 31)
# UPDATE_PROPOSAL §1.2 (the requirePermanentDice the §3 rule reads): 三对子 / 双三条 / 六豹子 6, 七豹子 7, 八豹子与四对子 8.
SPEC_REQUIRE_PERMANENT = {"pair": 0, "two_pair": 0, "trips": 0, "full_house": 0, "three_pair": 6, "quads": 0, "two_trips": 6, "five_kind": 0,
                          "four_pair": 8, "six_kind": 6, "seven_kind": 7, "eight_kind": 8, "straight": 0}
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
    # v113 §6.2: 祭坛 grows by base price x 0.04 (growthEvent 4, percent units per gold).
    "C100": {"growthKind": "multiplier", "growthStart": 125, "growthEvent": 4}, "C101": {"scoreMultiplier100": 300, "submissionsDelta": -1},
    # v113 §6.3: 精兵简政 <= 4 x3, <= 3 x5.
    "C103": {"maxOwnedPermanentDice": 4, "strictMaxOwnedPermanentDice": 3, "scoreMultiplier100": 300, "strictScoreMultiplier100": 500},
    # v113 §6.1 / §6.2 / §6.3 new and changed cards.
    "C157": {"scoreMultiplier100": 200, "perMissingDie100": 100, "maxScoreMultiplier100": 500}, "C158": {"echoMultiplier100": 110},
    "C142": {"scoreMultiplier100": 300, "retriggers": 1}, "C64": {"retriggers": 2, "index": 0},
    "C65": {"retriggers": 2, "requireFullCapacity": False}, "C69": {"retriggers": 2, "minRedGroup": 3},
    "C21": {"capacityDelta": 1}, "C22": {"capacityDelta": 2},
    "C130": {"scoreMultiplier100": 300}, "C138": {"scoreMultiplier100": 250, "goldCost": 2},
    "C06": {"additiveBonus100": 300, "minDistinct": 3}, "C08": {"additiveBonus100": 200}, "C11": {"additiveBonus100": 800}, "C14": {"additiveBonus100": 400},
    "C18": {"additiveBonus100": 500}, "C28": {"additiveBonus100": 400, "minDistinctPairs": 2}, "C30": {"additiveBonus100": 250, "minSamePip": 3},
    "C32": {"additiveBonus100": 300}, "C40": {"additiveBonus100": 450}, "C46": {"additiveBonus100": 200},
    "C47": {"additivePerController100": 60, "multiplierPerController100": 105},
    "C49": {"additivePerFive100": 150, "noFiveMultiplier100": 50}, "C63": {"additivePerPermanentDie100": 50}, "C74": {"additiveBonus100": 400},
    "C75": {"additiveBonus100": 450, "maxRollsUsed": 1}, "C77": {"additiveBonus100": 250}, "C81": {"additiveBonus100": 800}, "C82": {"additiveBonus100": 450},
    "C83": {"additiveBonus100": 600}, "C86": {"additiveBonus100": 800}, "C88": {"additiveBonus100": 600, "minDice": 4}, "C102": {"additiveBonus100": 450},
    "C104": {"additiveBonus100": 450, "minDice": 3}, "C105": {"additiveBonus100": 300}, "C106": {"additiveBonus100": 250, "minDice": 3},
    "C139": {"goldPerStep": 10, "additivePerGoldStep100": 50}, "C141": {"initialAdditive100": 400, "decayPerClear100": 100, "expireGrowth": 4},
    "C144": {"additiveBonus100": 400}, "C147": {"additivePerPoolDie100": 60}, "C148": {"additivePerUnusedRoll100": 100},
    "C149": {"additiveBonus100": 800, "requiredDice": 1}, "C150": {"additivePerPreviousSubmit100": 200},
    "C151": {"additivePerEmptyOrdinarySlot100": 125, "multiplierPerEmptyOrdinarySlot100": 125},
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
    """The configuration contract this reference relies on (RULES_DELTA v113 §9, v112 §7.2, v111 §12.3). Stops before any vector is built."""
    require(cfg.get("configVersion") == CONFIG_VERSION, f"P0Config.json is {cfg.get('configVersion')!r}, not {CONFIG_VERSION}; stop and report")
    problems = [f"{key}: config {cfg.get(key)!r}, rules text {value!r}" for key, value in SPEC_TOP.items() if cfg.get(key) != value]
    definitions = {c["id"]: c for c in cfg["controllers"]}
    for card, params in SPEC_PARAMS.items():
        for key, value in params.items():
            actual = definitions.get(card, {}).get("parameters", {}).get(key)
            if actual != value:
                problems.append(f"{card}.{key}: config {actual!r}, rules text {value!r}")
    for card in SPEC_EXACT_PARAMS:
        if definitions.get(card, {}).get("parameters") != SPEC_PARAMS[card]:
            problems.append(f"{card} parameters {definitions.get(card, {}).get('parameters')!r}, rules text {SPEC_PARAMS[card]!r}")

    # v113 §6.1 / §9: 150 cards, C78 / C79 retired, C157 / C158 new; §6 rarities, prices and the unique list.
    order = [c["id"] for c in cfg["controllers"]]
    if len(order) != 150 or len(set(order)) != 150: problems.append(f"{len(order)} cards, rules text 150")
    removed_cards = cfg.get("removedControllerIds", [])
    if set(removed_cards) != REMOVED or len(removed_cards) != len(REMOVED): problems.append(f"removedControllerIds {removed_cards!r}")
    if set(order) & REMOVED: problems.append("retired cards are still defined")
    if not {"C157", "C158"} <= set(order): problems.append("C157 / C158 are missing")
    if order != ordered(order): problems.append("cards are not in id order")
    for card, (rarity, price, unique) in SPEC_CARDS.items():
        d = definitions.get(card, {})
        if (d.get("rarity"), d.get("buyPrice")) != (rarity, price): problems.append(f"{card} {d.get('rarity')} {d.get('buyPrice')}, rules text {rarity} {price}")
        if (card in cfg["shop"]["uniqueControllerIds"]) != unique: problems.append(f"{card} unique flag, rules text {unique}")
    if cfg["shop"]["uniqueControllerIds"] != SPEC_UNIQUE: problems.append(f"shop.uniqueControllerIds {cfg['shop']['uniqueControllerIds']}, rules text {SPEC_UNIQUE}")
    weights = {"common": 6, "uncommon": 4, "rare": 2}  # "出现权重随稀有度" (v113 §6.4)
    if cfg["shop"].get("controllerWeights") != weights: problems.append(f"shop.controllerWeights {cfg['shop'].get('controllerWeights')}")
    wrong_weight = [c for c, d in definitions.items() if d["offerWeight"] != weights.get(d["rarity"])]
    if wrong_weight: problems.append(f"offerWeight does not follow the rarity: {wrong_weight}")
    rarities = Counter(d["rarity"] for d in definitions.values())
    if (rarities["common"], rarities["uncommon"], rarities["rare"]) != SPEC_RARITY_COUNTS: problems.append(f"rarity counts {dict(rarities)}")
    if definitions.get("C157", {}).get("trigger") != "ScoreMultiply" or definitions.get("C158", {}).get("trigger") != "ScoreMultiply":
        problems.append("C157 / C158 trigger")
    non_submit = cfg["enchantRules"]["nonSubmitControllerIds"]
    if set(non_submit) & REMOVED: problems.append("retired cards in nonSubmitControllerIds")
    wrong_eligible = [c for c, d in definitions.items() if d["scoreEnchantEligible"] == (c in non_submit)]
    if wrong_eligible: problems.append(f"scoreEnchantEligible disagrees with nonSubmitControllerIds: {wrong_eligible}")
    # v113 §5 / §9: U07 removed everywhere; §4 two new-die offers every shop; §7 / A01 the loot table.
    upgrades = [u["id"] for u in cfg["diceUpgrades"]]
    if upgrades != [f"U{i:02d}" for i in range(1, 12) if i != 7]: problems.append(f"diceUpgrades {upgrades}")
    if "U07" in definitions["C115"]["parameters"].get("upgradeIds", []): problems.append("C115 draws U07")
    if cfg["presentation"]["contentIconCount"] != cfg["activeContentCount"] or cfg["activeContentCount"] != len(order) + len(cfg["consumables"]) + len(cfg["services"]) + len(upgrades):
        problems.append("activeContentCount / contentIconCount")
    if cfg["shop"].get("newDiceOffers") != 2: problems.append("shop.newDiceOffers")
    loot = {k["id"]: (k["weight"], k["picks"]) for k in cfg["lootKinds"]}
    if loot != SPEC_LOOT: problems.append(f"lootKinds {loot}, rules text {SPEC_LOOT}")
    # v113 §3: hand maxima and the permanent dice each hand needs.
    for h in cfg["handDefinitions"]:
        if h.get("maxLevel") != 12 or h.get("requirePermanentDice") != SPEC_REQUIRE_PERMANENT.get(h["id"]):
            problems.append(f"{h['id']} maxLevel {h.get('maxLevel')} requirePermanentDice {h.get('requirePermanentDice')}")
    if {h["id"] for h in cfg["handDefinitions"]} != set(SPEC_REQUIRE_PERMANENT): problems.append("hand definitions")
    if any(c.get("maxLevel") != 12 for c in cfg["colorDefinitions"]): problems.append("colour maxLevel")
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
    """Worked numbers of RULES_DELTA v113 §2 / §6.1 (and of v112 / v111 that p1.1.3 keeps) that follow from the rules alone.
    The §6.1 回旋镖 example is rescored from scratch here (independent of build_new_cases)."""
    def echo_example(sealed_first):
        std = [{"faceId": f["faceId"], "pip": f["pipValue"], "color": f["colorId"], "texture": f["texture"], "gold": f["isGold"]}
               for f in cfg["diceDefinition"]["faces"]]
        dice_ = [{"dieId": f"D{k + 1:03d}", "faceId": f"F0{p}", "pip": p, "glass": False, "lifetime": LIFETIME_PERMANENT, "faces": copy.deepcopy(std)}
                 for k, p in enumerate((6, 6, 3, 2))]
        cards_ = [{"instanceId": f"ctl_{k + 1:02d}", "definitionId": d, "enchantmentId": "none", "growth": 0, "growthCatchup": 0,
                   "turnoverUnits2": 3, "activeColor": "", "starPip": 0} for k, d in enumerate(("C143", "C94", "C158"))]
        inp = {"dice": dice_, "pool": [], "capacity": 5, "rollsRemaining": 0, "rollsUsed": 3, "submissionsRemainingBefore": 3,
               "permanentDiceCount": 4, "submissionOrdinal": 0, "wallet": 0, "redWave": False, "blueWave": False, "previousPrimary": "",
               "controllers": cards_, "handLevels": [], "colorLevels": [], "randomChoices": [], "stageKind": "boss" if sealed_first else "normal",
               "modifierId": "B05" if sealed_first else "", "disabledControllerIds": [], "stageHandsUsed": [], "inventoryCount": 0,
               "ordinaryControllerSlots": 5, "scoreItemMultiplier": 0, "stageScoreBefore": "0", "stageTarget": "160", "bindings": None, "debug": False}
        expected, info = score(inp, cfg)
        return info["echoCount"], [(f["numerator"], f["denominator"]) for f in expected["multiplierFactors"]]

    f157 = lambda p: Fraction(min(500, 200 + 100 * max(0, 5 - p)), 100)  # noqa: E731
    capacity = lambda cards, hand: hand_capacity(cfg, [{"instanceId": f"c{k}", "definitionId": d, "alive": True} for k, d in enumerate(cards)], {},  # noqa: E731
                                                  [], hand, "B25", 0, False)["capacity"]
    examples = [
        # v113 §2 例: 大量提交、四平八稳；缴械。第一手抽到大量提交 5 格，第二手抽到四平八稳 7 格。
        ("v113 §2 例 第一手 5 格", capacity(("C22", "C31"), ["c0"]), 5),
        ("v113 §2 例 第二手 7 格", capacity(("C22", "C31"), ["c1"]), 7),
        # v113 §6.1 宁缺毋滥: "5 颗及以上 ×2、4 颗 ×3、3 颗 ×4、2 颗及以下 ×5".
        ("v113 §6.1 宁缺毋滥 8/5/4/3/2/1 颗", [f157(p) for p in (8, 5, 4, 3, 2, 1)], [2, 2, 3, 4, 5, 5]),
        # v113 §6.1 例: n = 2 + 2 + 4 = 8, 1.1^8 ≈ ×2.14; the first 6 sealed by 出头鸟: n = 2 + 3 = 5.
        ("v113 §6.1 例 n=8", echo_example(False), (8, [(str(11 ** 8), str(10 ** 8))])),
        ("v113 §6.1 例 1.1^8 ≈ 2.14", round(float(Fraction(11, 10) ** 8), 2), 2.14),
        ("v113 §6.1 例 封印后 n=5", echo_example(True), (5, [(str(11 ** 5), str(10 ** 5))])),
        # v113 §6.1 凡人: 1 + (f - 1) / 2 on the whole factor.
        ("v113 §6.1 凡人 1.1^2 → 1.105", halve_factor(Fraction(11, 10) ** 2), Fraction(221, 200)),
        # Card texts of the configuration (W2), which quote the same rules: 留白 空 2 格 ×1.56、空 4 格 ×2.44; 控制欲 7 件 ×1.41、10 件 ×1.63.
        ("配置文字 留白 ×1.56、×2.44", [round(float(Fraction(5, 4) ** e), 2) for e in (2, 4)], [1.56, 2.44]),
        ("配置文字 控制欲 ×1.41、×1.63", [round(float(Fraction(21, 20) ** k), 2) for k in (7, 10)], [1.41, 1.63]),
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
        ("v112 §2 例 第 7 周期 d = 1 不增加", window_candidates(cfg, 7, "B02 B09 B06 B12 B30 B19".split())["relaxDistance"], 2),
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
    source = source_vectors()
    carried = [c for c in cases if c["source"] == SOURCE_LABEL]
    by_v112_source = Counter(c["derivedFrom"]["v112Source"] for c in carried)
    excluded_by_source = Counter(e["v112Source"] for e in excluded)
    note_kinds = Counter(n.split("：")[0][:40] for c in carried for n in c["derivedFrom"]["notes"])
    by_modifier = Counter(c["input"]["modifierId"] or "(none)" for c in cases)
    inputs = [Path(__file__).resolve(), CONFIG, ROOT / "tools" / "v113_config.py", source, SHELF_BASELINE_CONFIG, SHELF_PROCEDURE] + RULES
    provenance = {
        "generator": rel(__file__), "schema": SCHEMA, "configVersion": cfg["configVersion"],
        "derived_from_production_code": False,
        "independence": "期望值只来自规格文本与配置数据；没有读取或运行 DicePrototype/Assets/Game/Core、UI、Runtime、Tests，tools/balance_sim/*.cs，"
                        "也没有读取 docs/specs/v113/TEST_CHANGES.md 或这些路径的 git 历史。GoldenScoresV112.json 只取输入，期望值没有读。"
                        "货架抽法按 RULES_DELTA v111 §9.1、tools/v08_session_vectors.py 与 W3B2_NOTES §5，先用 p1.1.1 配置复现 W3B2 的 8 组输出。",
        "input_sha256": {rel(p): digest(p) for p in inputs},
        "golden": rel(GOLDEN), "golden_sha256": hashlib.sha256(text.encode("utf-8")).hexdigest(),
        "cases": len(cases), "cases_by_source": by_source,
        "carried_inputs": {"file": rel(source), "inputs": built["seen"], "kept": len(carried), "excluded": len(excluded),
                           "kept_by_v112_source": dict(sorted(by_v112_source.items())), "excluded_by_v112_source": dict(sorted(excluded_by_source.items())),
                           "kept_with_formal_notes": sum(1 for c in carried if c["derivedFrom"]["notes"]), "formal_note_kinds": dict(note_kinds.most_common())},
        "excluded_inputs": [{k: e[k] for k in ("id", "v112Source", "cards", "reason", "v112Tags", "description")} for e in excluded],
        "new_cases": by_source.get("new", 0),
        "hand_checked_cases": sum(1 for c in cases if c["handChecked"]),
        "functions": {k: len(v) for k, v in built["functions"].items()},
        "shelf": {"vectors": [{"seed": e["input"]["seed"], "cycle": e["input"]["cycle"], "offers": e["expected"]["offers"]} for e in built["shelf"]],
                  "procedure_self_check": f"W3B2_NOTES §5 的 {len(W3B2_P111_SHELVES)} 组 p1.1.1 输出逐字复现（{rel(SHELF_BASELINE_CONFIG)}）"},
        "unlock_vectors": len(built["unlock"]),
        "cases_by_modifier": dict(sorted(by_modifier.items())),
        "v113_effect_coverage": v113_effect_counts(cfg, cases, infos),
        "v113_interactions": {e: {k: [c["id"] for c in cases if f"{e}:{k}" in c.get("tags", [])] for k in V113_INTERACTIONS + ("stack",)} for e in V113_EFFECTS},
        "spec11_scoring_tags": {t: [c["id"] for c in cases if t in c.get("tags", [])] for t in SPEC11_SCORING_TAGS},
        "c69_consumer_tags": {t: [c["id"] for c in cases if t in c.get("tags", [])] for t in C69_CONSUMER_TAGS},
        "modifier_effect_coverage": table["effects"],
        "v112_coverage_tags_carried": {t: [c["id"] for c in cases if t in v112_tags_of(c)] for t in V112_SPEC9_TAGS},
        "v112_coverage_tags_lost": {t: [e["id"] for e in excluded if t in e["v112Tags"]] for t in V112_LOST_TAGS},
        "function_tags": {name: {t: [e["id"] for e in built["functions"][name] if t in e["tags"]] for t in wanted} for name, wanted in REQUIRED_FUNCTION_TAGS.items()},
        "unlock_tags": {t: [e["id"] for e in built["unlock"] if t in e["tags"]] for t in REQUIRED_UNLOCK_TAGS},
        "coverage_by_card": table["cards"],
        "open_readings": OPEN_READINGS, "open_readings_doc": OPEN_READINGS_DOC,
        "production_comparison": "Not part of this script. The C# side compares its own results with GoldenScoresV113.json.",
    }
    return text, json.dumps(provenance, ensure_ascii=False, indent=2) + "\n"


def verify():
    cfg = load(CONFIG)
    check_config(cfg)
    examples = check_spec_examples(cfg)
    shelf_checks = check_shelf_procedure()
    built = build_all(cfg)
    _, problems = coverage(cfg, built)
    require(not problems, "coverage gaps:\n  " + "\n  ".join(problems))
    cases = built["cases"]
    by_source = Counter(c["source"] for c in cases)
    print(f"config {cfg['configVersion']}: contract ok, {examples} rules-text examples ok, shelf procedure reproduces {shelf_checks} W3B2 vectors")
    print(f"cases {len(cases)}: " + ", ".join(f"{k} {v}" for k, v in by_source.items()) + f"; excluded inputs {len(built['excluded'])} of {built['seen']}")
    print("functions " + ", ".join(f"{k} {len(v)}" for k, v in built["functions"].items()) + f"; shelf {len(built['shelf'])}; unlock {len(built['unlock'])}")
    print(f"hand-checked cases {sum(1 for c in cases if c['handChecked'])}; coverage ok for {len(SCORING)} scoring cards, "
          f"{len(V113_EFFECTS)} p1.1.3 card changes, {len(SPEC11_SCORING_TAGS)} section 11 / 2 / 6 items, {len(C69_CONSUMER_TAGS)} C69 consumer tags "
          f"and {len(V112_SPEC9_TAGS)} carried p1.1.2 items")
    for e in built["shelf"]:
        print(f"shelf cycle {e['input']['cycle']} seed {e['input']['seed']}: {e['expected']['offers']}")
    return cfg, built


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "verify"
    require(mode in ("verify", "write", "check"), "usage: v113_golden.py verify|write|check")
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
