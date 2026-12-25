"""W2T: the diamond card text in the card-copy catalog (docs/specs/v116/briefs/W2T_DIAMOND_TEXT.md section 4; acceptance
W2T-1 to W2T-4 and W2T-7).

The checks read the active catalog (DicePrototype/Assets/Resources/Data/CardText114.json) and recompute every number from
the active configuration: each card's diamondParameters over its one-star parameters (what the rules core reads through
ControllerDefinition.ParametersFor(2)) and the growth readings of RULES_DELTA 2.3. They do not take numbers from
tools/v116_diamond_text.py or from DIAMOND_TABLE.md.

How a number is located: a number written right after +, −, × or 再计 (one space allowed) is a value position; it must
carry the diamond value of the one-star value written there. Any other number (pips, counts, limits) must stay as it is,
except the few positions listed in UNSIGNED_VALUES. Examples marked 约 are compared after rounding to the written digits.
"""
import json
import re
import sys
import unittest
from collections import Counter
from fractions import Fraction as F
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
import v113_config  # noqa: E402
import v116_config  # noqa: E402
import v117_config  # noqa: E402
import v116_diamond  # noqa: E402
import v116_diamond_text as text  # noqa: E402

NUM = re.compile(r"\d+(?:\.\d+)?")
FIELDS = ("faceValue", "faceText", "effect", "tips", "more")


def h(v):
    return F(v, 100)


def keyed(row):
    """(field key, string) for the scalar fields and each detail row: faceValue ... tips[0] ... more[1]."""
    for f in FIELDS[:3]:
        yield f, row[f]
    for f in FIELDS[3:]:
        for i, s in enumerate(row[f]):
            yield f"{f}[{i}]", s


def mask(s):
    return NUM.sub("#", s)


def sign(s, start):
    i = start - 1
    if i >= 0 and s[i] == " ":
        i -= 1
    if i >= 0 and s[i] in "+−×":
        return s[i]
    if i >= 1 and s[i - 1:i + 1] == "再计":
        return "+"
    return None


def approximate(s, start):
    return "约" in s[max(0, start - 3):start]


def matches(written, value, approx):
    digits = len(written.split(".")[1]) if "." in written else 0
    return F(written) == value or (approx and abs(F(written) - value) <= F(5, 10 ** (digits + 1)))


class Q(dict):
    """Parameters of one star level, with the growth factor of its reading (RULES_DELTA 2.3-b)."""

    def __init__(self, params, growth):
        super().__init__(params)
        self.g = growth


# Numbers in the one-star details that are derived from a parameter (examples, sums); the same formula gives the diamond's.
DERIVED = {
    "C06": lambda q: [5 * q["baseAddPerDistinctPip"]],                                   # 5 种点数
    "C47": lambda q: [h(q["multiplierPerController100"]) ** n for n in (7, 10)],         # 7 张、10 张
    "C63": lambda q: [n * h(q["additivePerPermanentDie100"]) for n in (5, 8)],           # 5 颗、8 颗
    "C71": lambda q: [F(q["stepNumerator"], q["stepDenominator"]) ** 2],                 # 2 颗
    "C76": lambda q: [2 * q["baseAddPerExtraRoll"]],                                     # 掷 3 次
    "C86": lambda q: [F(q["stepNumerator"], q["stepDenominator"]) ** n for n in (2, 3)],  # 三种、四种
    "C87": lambda q: [F(q["stepNumerator"], q["stepDenominator"]) ** n for n in (2, 3, 5)],
    "C89": lambda q: [F(q["stepNumerator"], q["stepDenominator"]) ** 2],
    "C139": lambda q: [4 * h(q["additivePerGoldStep100"])],                              # 40 金币
    "C148": lambda q: [2 * h(q["additivePerUnusedRoll100"]), 2 * h(q["growthEvent"]) * q.g],   # 剩 2 次
    "C150": lambda q: [2 * h(q["additivePerPreviousSubmit100"])],                        # 第 3 次
    "C151": lambda q: [h(q["multiplierPerEmptyOrdinarySlot100"]) ** n for n in (2, 4)],  # 空 2 格、4 格
    "C157": lambda q: [min(h(q["maxScoreMultiplier100"]), h(q["scoreMultiplier100"]) + k * h(q["perMissingDie100"])) for k in (1, 2, 3)],
    "C158": lambda q: [h(q["echoMultiplier100"]) ** n for n in (8, 20)],
    "C159": lambda q: [h(q["baseMultiplier100"]) + h(q["perExtraPip100"])],              # 6 连
}
# Value positions without a sign in front: (card, field key) -> indexes of the numbers in that string.
UNSIGNED_VALUES = {
    ("C01", "effect"): [0], ("C95", "effect"): [0], ("C20", "tips[1]"): [0], ("C34", "tips[2]"): [0],
    ("C35", "tips[2]"): [0], ("C96", "tips[1]"): [0], ("C96", "more[0]"): [1],
}

# Class X: text that must hold the diamond number (mode "has"), text of the one-star number that must be gone from the
# diamond and present in the one-star row ("gone"), or both ("both"). Templates are filled from the parameters of the
# star level plus the configuration's global limits; cards without numbers name the scope that RULES_DELTA 7 widens.
CN = {1: "一", 2: "两", 3: "三", 4: "四", 5: "五"}
X_EXPECT = {
    "C05": [("faceValue", "投掷 +{rollGrant}", "both"), ("effect", "投掷次数+{rollGrant}", "both")],
    "C07": [("effect", "提交2颗以上", "has"), ("effect", "其余都复制第1颗", "has")],
    "C12": [("faceText", "每颗 +{oddPerDieAdd}", "has"), ("effect", "每颗计分+{oddPerDieAdd}", "has")],
    "C15": [("effect", "左边或右边是红骰", "has"), ("tips", "首尾也算", "has")],
    "C21": [("faceValue", "提交栏 +{capacityDelta}", "both"), ("effect", "提交栏+{capacityDelta}格", "both"),
            ("faceText", "每颗 +{perDieAdd}", "has"), ("effect", "每颗计分+{perDieAdd}", "has"), ("tips", "最多 {maxSubmitCapacity} 格", "has")],
    "C22": [("faceValue", "提交栏 +{capacityDelta}", "both"), ("effect", "提交栏+{capacityDelta}格", "both"),
            ("faceText", "每颗 +{perDieAdd}", "has"), ("effect", "每颗计分+{perDieAdd}", "has"), ("tips", "最多 {maxSubmitCapacity} 格", "has")],
    "C25": [("faceText", "数量 +{redGroupBonus}", "has"), ("effect", "红组多算{redGroupBonus}颗", "has")],
    "C26": [("faceText", "只交1~{maxRequiredDice}颗", "has"), ("effect", "只提交1颗或{maxRequiredDice}颗", "has")],
    "C29": [("faceText", "顺子只要{need}连", "both"), ("effect", "顺子只需{need}个连续点数", "both"),
            ("faceText", "加成+{bonus}", "has"), ("effect", "加成+{bonus}", "has")],
    "C36": [("faceText", "每颗朝上面 +{delta}", "has"), ("effect", "所有提交骰朝上的面永久+{delta}点", "has"), ("effect", "永久+{delta}点", "gone")],
    "C37": [("faceText", "每颗朝上面 −{down}", "has"), ("effect", "所有提交骰朝上的面永久−{down}点", "has"), ("effect", "永久−{down}点", "gone")],
    "C38": [("effect", "所有提交骰朝上的面永久染蓝", "has")],
    "C43": [("faceText", "该牌型 +{levelAddPerSource} 级", "both"), ("effect", "升{levelAddPerSource}级", "both")],
    "C45": [("faceValue", "每颗 ×{matchingDieContributionMultiplier}", "both"), ("effect", "计分×{matchingDieContributionMultiplier}", "both")],
    "C73": [("faceText", "每颗加成+{poolRed}", "has"), ("effect", "每颗加成+{poolRed}", "has")],
    "C93": [("faceValue", "每颗 ×{dieContributionMultiplier}", "both"), ("effect", "计分×{dieContributionMultiplier}", "both")],
    "C94": [("faceValue", "对面点数×{oppositePipMultiplier}", "has"), ("effect", "点数的{oppositePipMultiplier}倍", "has"),
            ("tips", "每颗算 {oppositePipMultiplier} 次", "has")],
    "C98": [("faceValue", "价格 −{cut}", "both"), ("effect", "价格−{cut}", "both")],
    "C110": [("faceText", "送{itemsPerStage}件", "both"), ("effect", "获得{itemsPerStage}件", "both")],
    "C111": [("faceText", "道具{giftPicks}件全拿", "has"), ("effect", "附赠{giftChoices}件道具，可以全拿", "has"),
             ("faceText", "{choices}选{picks}", "gone"), ("effect", "{choices}选{picks}", "gone")],
    "C112": [("faceText", "至多{cardsPerStage}张", "has"), ("effect", "至多{cardsPerStage}张", "has"), ("tips", "少于 {maxControllerInstances} 张", "has")],
    "C113": [("faceText", "改造{giftPicks}项全拿", "has"), ("effect", "附赠{giftChoices}项", "has"),
             ("faceText", "{choices}选{picks}", "gone"), ("effect", "{choices}选{picks}", "gone")],
    "C114": [("faceText", "随机{enchantsPerBoss}张", "both"), ("effect", "随机{enchantsPerBoss}张", "both")],
    "C115": [("faceText", "随机{facesPerStage}面改造，做{passes}遍", "has"), ("effect", "连做{passes}遍", "has")],
    "C116": [("faceText", "送{dicePerBoss}颗", "both"), ("effect", "获得{dicePerBoss}颗", "both"), ("effect", "未满{maxPermanentDice}颗", "has")],
    "C117": [("effect", "所有提交骰朝上的面永久镀金", "has")],
    "C118": [("effect", "六个面都染成", "has")],
    "C119": [("faceText", "{faces}面变成朝上点数", "both")],
    "C120": [("faceText", "做{passes}遍", "has"), ("effect", "连做{passes}遍", "has")],
    "C121": [("faceText", "做{passes}遍", "has"), ("effect", "连做{passes}遍", "has")],
    "C122": [("effect", "朝上的面和对面永久变成5点", "has")],
    "C123": [("effect", "改朝上面和对面", "has")],
    "C124": [("effect", "权重升到{maxFaceWeight}", "has"), ("effect", "计分+{perDieAddAtCap}", "has"), ("faceText", "每颗+{perDieAddAtCap}", "has")],
    "C126": [("effect", "永久变{maxPipValue}点", "has"), ("effect", "基础分+{baseAddPerPoolDie}", "has"), ("faceText", "每颗+{baseAddPerPoolDie}", "has")],
    "C127": [("effect", "复制给其余每一颗", "has")],
    "C131": [("faceText", "可用{uses}次", "has"), ("effect", "用满{uses}次", "has")],
    "C136": [("faceText", "送{dicePerStage}颗", "both"), ("effect", "获得{dicePerStage}颗", "both"),
             ("tips", "最多 {tempCap} 颗临时骰", "both"), ("tips", "合计最多 {maxActiveDice} 颗", "has")],
    "C140": [("faceText", "每张再+{goldPerSale}", "has"), ("effect", "每张再+{goldPerSale}金币", "has"), ("tips", "这 +{goldPerSale}", "has")],
    "C146": [("faceText", "红组数量 +{redGroupBonus}", "both"), ("effect", "多{redGroupBonus}颗", "both")],
    "C154": [("faceText", "撤回{freeUnlocksPerHand}颗", "both"), ("effect", "每手{free}次", "both"), ("tips", "每手最多 {freeUnlocksPerHand} 次", "has")],
}
# One-star values that the configuration does not hold as a parameter (RULES_DELTA 7-d, 12-f: constants in the code).
ONE_STAR_CONSTANTS = {"C146": {"redGroupBonus": 1}}


class DiamondTextTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cfg, cls.built = v116_config.build()
        cls.active = json.loads(v116_config.CATALOG.read_text(encoding="utf-8"))
        cls.config = json.loads(v116_config.CONFIG.read_text(encoding="utf-8"))
        base, _ = v116_config.baseline()
        cls.classes = {cid: rec["cls"] for cid, rec in v116_diamond.build(base)["cards"].items()}
        cls.cards = {c["id"]: c for c in cls.config["controllers"]}
        cls.rows = {r["id"]: r for r in cls.active["cards"]}

    # ---- W2T-1: every card, complete, from the generator ----

    def test_every_card_has_diamond_text_written_by_the_generator(self):
        # V1.1.7 (packages S1, S2; docs/specs/v117/TEST_CHANGES.md): tools/v117_config.py writes the active configuration and
        # catalog; the diamond text it starts from is still the one of tools/v116_diamond_text.py.
        config, catalog = v117_config.build()
        self.assertEqual(v113_config.render(catalog).encode("utf-8"), v116_config.CATALOG.read_bytes())
        self.assertEqual(v113_config.render(config).encode("utf-8"), v116_config.CONFIG.read_bytes())
        shipped = {r["id"]: r["diamond"] for r in self.built["cards"]}
        self.assertEqual(153, len(self.rows))
        self.assertEqual(list(self.cards), list(self.rows))
        self.assertEqual(set(self.rows), set(text.DIAMOND))
        self.assertEqual({"A": 69, "B": 15, "U": 29, "X": 40}, dict(Counter(self.classes.values())))
        self.assertNotIn("diamond", self.active["menuOnly"])
        for cid, row in self.rows.items():
            with self.subTest(card=cid):
                self.assertEqual(["id", *FIELDS, "diamond"], list(row))
                dia = row["diamond"]
                self.assertEqual(list(FIELDS), list(dia))
                for f in FIELDS[:3]:
                    self.assertIsInstance(dia[f], str)
                    self.assertTrue(dia[f])
                for f in FIELDS[3:]:
                    self.assertIsInstance(dia[f], list)
                    self.assertTrue(all(isinstance(s, str) and s for s in dia[f]))
                self.assertNotEqual({f: row[f] for f in FIELDS}, dia)
                self.assertEqual(text.DIAMOND[cid], shipped[cid])
                self.assertFalse([s for s in text.strings(dia) if "唯一" in s])

    def test_the_generator_refuses_rows_the_catalog_cannot_carry(self):
        one = {f: self.rows["C01"][f] for f in FIELDS}
        good = dict(text.DIAMOND["C01"])
        text.check("C01", one, good)
        for edit, why in ((dict(faceValue=""), "must be text"), (dict(faceText="一" * 17), "longer than 16"),
                          (dict(tips=["一", "二", "三", "四"]), "at most 3"), (dict(more=["一" * 29]), "1-28"),
                          (dict(one), "equals the one-star"), (dict(effect="唯一卡"), "唯一")):
            with self.subTest(edit=edit), self.assertRaisesRegex(ValueError, why):
                text.check("C01", one, dict(good, **edit))
        with self.assertRaisesRegex(ValueError, "exactly the fields"):
            text.check("C01", one, {k: v for k, v in good.items() if k != "more"})

    # ---- W2T-4: lengths ----

    def test_lengths(self):
        long = {}
        for cid, row in self.rows.items():
            dia = row["diamond"]
            with self.subTest(card=cid):
                self.assertLessEqual(len(dia["faceValue"]), 16)
                self.assertLessEqual(len(dia["faceText"]), 16)
                self.assertLessEqual(len(dia["tips"]), 3)
                self.assertTrue(all(len(s) <= 28 for s in dia["tips"] + dia["more"]))
                if abs(len(dia["effect"]) - len(row["effect"])) > 8:
                    long[cid] = len(dia["effect"]) - len(row["effect"])
        # Every first sentence more than 8 characters longer than the one-star one is listed, with an alternative that is not.
        self.assertEqual(set(text.LONG_EFFECT), set(long))
        for cid, alternative in text.LONG_EFFECT.items():
            self.assertLessEqual(abs(len(alternative) - len(self.rows[cid]["effect"])), 8, cid)
            self.assertEqual(self.rows[cid]["effect"].endswith("。"), alternative.endswith("。"), cid)

    def test_glossary_rules_find_nothing_in_the_diamond_text(self):
        # tools/v11_glossary_check.py scans the one-star catalog fields only; the same rules and allowlist are applied here
        # to every diamond string, so the new text adds no glossary entry.
        import v11_glossary_check as glossary
        data = glossary.load_rules()
        allow = glossary.load_allowlist(rule_ids={r["id"] for r in data["rules"]})
        texts = [glossary.PlayerText(glossary.CARDS, f"cards[{cid}].diamond.{key}", s)
                 for cid, row in self.rows.items() for key, s in keyed(row["diamond"])]
        self.assertGreaterEqual(len(texts), 3 * len(self.rows))
        violations, allowed = glossary.find_violations(texts, data["rules"], allow)
        self.assertEqual([], [(v["location"], v["rule"], v["match"]) for v in violations])
        self.assertEqual([], allowed)

    # ---- W2T-3: classes A, B, U keep the one-star sentences ----

    def excepted(self, cid, key):
        fields = text.PATTERN_EXCEPTIONS.get(cid, ((), ""))[0]
        return key in fields or key.split("[")[0] in fields

    def test_classes_a_b_u_differ_from_one_star_only_in_numbers(self):
        self.assertTrue(all(self.classes[cid] != "X" and reason for cid, (_, reason) in text.PATTERN_EXCEPTIONS.items()))
        for cid, row in self.rows.items():
            if self.classes[cid] == "X":
                continue
            dia = row["diamond"]
            with self.subTest(card=cid):
                for f in FIELDS[3:]:
                    if f not in text.PATTERN_EXCEPTIONS.get(cid, ((), ""))[0]:
                        self.assertEqual(len(row[f]), len(dia[f]), f)
                one, two = dict(keyed(row)), dict(keyed(dia))
                for key in sorted(set(one) | set(two)):
                    same = key in one and key in two and mask(one[key]) == mask(two[key])
                    if self.excepted(cid, key):
                        continue
                    self.assertTrue(same, f"{key}: {one.get(key)} / {two.get(key)}")
                # No stale exception: every excepted field really differs beyond its numbers.
                for key in text.PATTERN_EXCEPTIONS.get(cid, ((), ""))[0]:
                    if "[" in key:
                        self.assertNotEqual(mask(one.get(key, "")), mask(two.get(key, "")), key)
                    elif key in FIELDS[3:]:
                        self.assertNotEqual([mask(s) for s in row[key]], [mask(s) for s in dia[key]], key)
                    else:
                        self.assertNotEqual(mask(row[key]), mask(dia[key]), key)

    # ---- W2T-2: the numbers are the diamond values the rules core reads ----

    def pairs(self, cid):
        """(one-star value, diamond value, kind) from the configuration; kind '×' for multipliers, '+' otherwise."""
        card = self.cards[cid]
        p, dp = card["parameters"], card["diamondParameters"]
        d = {**p, **dp}
        out = []
        if "growthReadingMultiplier100" in dp:          # RULES_DELTA 2.3-b
            k = h(dp["growthReadingMultiplier100"])
            unit = 1 if card["trigger"] in ("GrowthBase", "BaseAdd") else F(1, 100)
            out += [(p[f] * unit, p[f] * unit * k, "+") for f in ("growthStart", "growthEvent", "cardChangeEvent") if p.get(f)]
        if "growthExcessMultiplier100" in dp:           # RULES_DELTA 2.3-d
            e, start, step = h(dp["growthExcessMultiplier100"]), h(p["growthStart"]), h(p["growthEvent"])
            out += [(start, 1 + (start - 1) * e, "×"), (step, step * e, "+")]
        for f, v in dp.items():
            if f in p and isinstance(v, int) and not isinstance(v, bool) and f not in ("stepNumerator", "stepDenominator"):
                a, b = (h(p[f]), h(v)) if f.endswith("100") else (F(p[f]), F(v))
                out.append((abs(a), abs(b), "×" if "ultiplier" in f else "+"))
        if "stepNumerator" in dp:
            out.append((F(p["stepNumerator"], p["stepDenominator"]), F(d["stepNumerator"], d["stepDenominator"]), "×"))
        if "factorUnits2" in dp:                        # RULES_DELTA 2.5-e: the table's lowest and highest cells
            one, two = [F(x, 2) for x in p["factorUnits2"]], [F(x, 2) for x in d["factorUnits2"]]
            out += [(min(one), min(two), "×"), (max(one), max(two), "×")]
        if cid == "C96":                                # interest cap = principal / divisor, on top of the base cap
            div, cap = self.config["interestDivisor"], F(self.config["maxInterestPrincipal"], self.config["interestDivisor"])
            out += [(F(p["interestPrincipalAdd"], div), F(d["interestPrincipalAdd"], div), "+"),
                    (cap + F(p["interestPrincipalAdd"], div), cap + F(d["interestPrincipalAdd"], div), "+")]
        if cid in DERIVED:
            g = h(dp["growthReadingMultiplier100"]) if "growthReadingMultiplier100" in dp else 1
            out += [(a, b, None) for a, b in zip(DERIVED[cid](Q(p, 1)), DERIVED[cid](Q(d, g)))]
        return out

    def candidates(self, pairs, written, kind, approx):
        found = [(b, k) for a, b, k in pairs if matches(written, a, approx)]
        if len({b for b, _ in found}) > 1:
            found = [(b, k) for b, k in found if k == ("×" if kind == "×" else "+")]
        values = {b for b, _ in found}
        self.assertLessEqual(len(values), 1, f"{written} is ambiguous")
        return [(a, b) for a, b, _ in pairs if matches(written, a, approx) and b in values]

    def test_classes_a_b_u_carry_the_configured_diamond_values(self):
        for cid, row in self.rows.items():
            if self.classes[cid] == "X":
                continue
            dia, pairs = row["diamond"], self.pairs(cid)
            with self.subTest(card=cid):
                if cid == "C41":                         # no parameter: copies by the target's star (RULES_DELTA 2.5)
                    self.assertFalse(pairs or NUM.search("".join(text.strings(dia))))
                    self.assertIn("星级", dia["effect"])
                    continue
                self.assertTrue(pairs)
                used = set()
                one, two = dict(keyed(row)), dict(keyed(dia))
                one_keys = {a for a, _, _ in pairs}
                one_values = {F(m.group()) for s in one.values() for m in NUM.finditer(s) if sign(s, m.start())}
                for key, s2 in two.items():
                    if self.excepted(cid, key):
                        # Wording differs: each signed number is a diamond value or a one-star constant, never an old value.
                        olds = {a for a, b, _ in pairs} - {b for a, b, _ in pairs}
                        for m in NUM.finditer(s2):
                            if not sign(s2, m.start()):
                                continue
                            w, approx = m.group(), approximate(s2, m.start())
                            hit = [(a, b) for a, b, _ in pairs if matches(w, b, approx)]
                            used |= set(hit)
                            self.assertTrue(hit or (F(w) in one_values - one_keys), f"{key}: {w} in {s2}")
                            self.assertFalse([a for a in olds if matches(w, a, False) and not hit], f"{key}: old value {w}")
                        continue
                    s1 = one[key]
                    t1, t2 = list(NUM.finditer(s1)), list(NUM.finditer(s2))
                    self.assertEqual(len(t1), len(t2), key)
                    for i, (m1, m2) in enumerate(zip(t1, t2)):
                        w1, w2 = m1.group(), m2.group()
                        kind = sign(s1, m1.start())
                        self.assertEqual(kind, sign(s2, m2.start()), f"{key}: sign of {w1}")
                        if not kind and i not in UNSIGNED_VALUES.get((cid, key), []):
                            self.assertEqual(w1, w2, f"{key}: constant {w1} in {s1}")
                            continue
                        approx = approximate(s1, m1.start())
                        self.assertEqual(approx, approximate(s2, m2.start()), f"{key}: 约")
                        hit = self.candidates(pairs, w1, kind, approx)
                        if not hit:
                            self.assertEqual(w1, w2, f"{key}: {w1} is not a parameter and must stay")
                            continue
                        used |= set(hit)
                        self.assertTrue(matches(w2, hit[0][1], approx), f"{key}: {w1} -> {w2}, expected {hit[0][1]}")
                        if not approx and F(w2) != hit[0][1]:
                            self.fail(f"{key}: {w2} is rounded without 约")
                # Every value written on the one-star card is carried over; the diamond changes at least one number.
                written = {(a, b) for a, b, _ in pairs
                           if any(matches(m.group(), a, approximate(s, m.start())) for s in one.values() for m in NUM.finditer(s)
                                  if sign(s, m.start()))}
                self.assertLessEqual(written, used | {(a, b) for a, b in written if a == b}, f"unused {written - used}")
                self.assertTrue(any(a != b for a, b in used))

    def test_rewritten_a_b_u_details_hold_the_configured_numbers(self):
        rows, cards = self.rows, self.cards
        # C53: the diamond table and its shares (RULES_DELTA 2.5-e).
        shares = Counter(F(x, 2) for x in cards["C53"]["diamondParameters"]["factorUnits2"])
        tips = "；".join(rows["C53"]["diamond"]["tips"])
        for value, count in shares.items():
            shown = str(value.numerator) if value.denominator == 1 else f"{float(value):g}"
            self.assertIn(f"×{shown}", tips)
        self.assertIn("×1 有 3 份", tips)
        self.assertEqual(3, shares[1])
        # C34 / C35: a diamond counts as diamond / one-star probability points copies.
        for cid in ("C34", "C35"):
            c = cards[cid]
            copies = F(c["diamondParameters"]["probabilityPointsPerSource"], c["parameters"]["probabilityPointsPerSource"])
            self.assertIn(f"钻石算 {copies} 张", rows[cid]["diamond"]["more"][1])
        # C158: a diamond 表里如一 counts each die oppositePipMultiplier times for the boomerang (RULES_DELTA 7-d, A17).
        self.assertIn(f"钻石 {cards['C94']['diamondParameters']['oppositePipMultiplier']} 次", rows["C158"]["diamond"]["more"][0])

    def test_class_x_numbers_and_scopes(self):
        x = {cid for cid, cls in self.classes.items() if cls == "X"}
        self.assertEqual(x, set(X_EXPECT))
        limits = {k: self.config[k] for k in ("maxSubmitCapacity", "maxPermanentDice", "maxControllerInstances", "maxFaceWeight",
                                              "maxPipValue", "maxActiveDice", "minStraightLength", "maxTemporaryDice")}
        for cid, spec in X_EXPECT.items():
            card = self.cards[cid]
            row, dia = self.rows[cid], self.rows[cid]["diamond"]
            with self.subTest(card=cid):
                for star, params in ((1, {**ONE_STAR_CONSTANTS.get(cid, {}), **card["parameters"]}),
                                     (2, {**card["parameters"], **card["diamondParameters"]})):
                    ctx = dict(limits, **params)
                    if "lengthReductionPerSource" in params:
                        ctx["need"] = max(params["minimumStraightLength"], limits["minStraightLength"] - params["lengthReductionPerSource"])
                    if "additiveBonus100" in params:
                        ctx["bonus"] = h(params["additiveBonus100"])
                    if "delta" in params:
                        ctx["down"] = -params["delta"]
                    if "priceDelta" in params:
                        ctx["cut"] = -params["priceDelta"]
                    if "additivePerPoolRed100" in params:
                        ctx["poolRed"] = h(params["additivePerPoolRed100"])
                    if "giftChoices" in params:
                        ctx["choices"], ctx["picks"] = CN[params["giftChoices"]], CN[params["giftPicks"]]
                    if "facesPerDie" in params:
                        ctx["faces"] = CN[params["facesPerDie"]]
                    if "freeUnlocksPerHand" in params:
                        ctx["free"] = CN[params["freeUnlocksPerHand"]]
                    ctx["tempCap"] = params.get("temporaryDiceCap", limits["maxTemporaryDice"])
                    for field, template, mode in spec:
                        target = "\n".join(dia[field]) if field in FIELDS[3:] else dia[field]
                        source = "\n".join(row[field]) if field in FIELDS[3:] else row[field]
                        if star == 2 and mode in ("has", "both"):
                            self.assertIn(template.format(**ctx), target, f"{field}: {template}")
                        if star == 1 and mode in ("gone", "both"):
                            old = template.format(**ctx)
                            self.assertIn(old, source, f"{field}: one-star {old}")
                            self.assertNotIn(old, target, f"{field}: one-star {old} still in the diamond text")

    # ---- W2T-7: the CP1 table ----

    def test_cp1_table_is_current(self):
        self.assertEqual(text.document(), text.DOC.read_text(encoding="utf-8"))


if __name__ == "__main__":
    unittest.main()
