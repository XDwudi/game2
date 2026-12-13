"""Contracts of tools/v115_config.py: the active p1.1.5 files, the signed card text, the rule delta against p1.1.4
and the difficulty-curve checks (docs/specs/v115/RULES_DELTA.md, UPDATE_PLAN.md V115-R01, V115-D07, V115-T01).

Since V1.1.5 this file, not tests/test_v114_full_copy.py, binds the active P0Config.json and CardText114.json.
Since V1.1.6 (docs/specs/v116/TEST_CHANGES.md section 4, M1A) the active files are p1.1.6's and tests/test_v116_config.py
binds them; this file keeps the p1.1.5 generator bound to the configuration that shipped as p1.1.5.
"""
from copy import deepcopy
import hashlib
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
import v113_config
import v114_config
import v115_config as build
import v116_config


class V115ConfigTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.old, cls.old_catalog = build.baseline()
        cls.cfg, cls.catalog = build.build()
        cls.texts, cls.difficulty_text = build.text_table()

    # ---- the active files ----

    def test_generator_still_reproduces_the_shipped_p115_configuration(self):
        # V1.1.6 (RULES_DELTA v116 1; TEST_CHANGES section 4): the game files moved on to p1.1.6, so the p1.1.5 generator
        # is compared with the SHA-256 of the configuration that shipped (the base of tools/v116_config.py), no longer
        # with the active files. Was: test_active_files_are_the_generator_output.
        self.assertEqual(v116_config.BASE_SHA, hashlib.sha256(v113_config.render(self.cfg).encode("utf-8")).hexdigest())
        self.assertEqual(("p1.1.5", 11), (self.cfg["configVersion"], self.cfg["saveSchemaVersion"]))
        self.assertEqual("3f9df7c1842c2140c9869ee7290f5ed03fca8772122b2e67d9ac3ce48bbe3650", v116_config.BASE_SHA)

    def test_text_change_record_is_current(self):
        self.assertEqual(build.text_changes(self.old, self.cfg), (build.SPEC / "TEXT_CHANGES.md").read_text(encoding="utf-8"))

    # ---- V115-T01: card faces ----

    def test_every_card_face_matches_the_catalog_and_the_signed_table(self):
        cards = {c["id"]: c for c in self.catalog["cards"]}
        self.assertEqual(153, len(cards))
        self.assertEqual([c["id"] for c in self.cfg["controllers"]], list(cards))
        # 50 changed cards, 3 new cards and C43 (its rule text follows the scatter change, RULES_DELTA 2.4).
        self.assertEqual(set(build.CARDS) | set(build.NEW_CARDS), set(self.texts))
        self.assertEqual(54, len(self.texts))
        old = {c["id"]: c for c in self.old["controllers"]}
        old_records = {r["id"]: r for r in self.old_catalog["cards"]}
        for card in self.cfg["controllers"]:
            cid, record = card["id"], cards[card["id"]]
            with self.subTest(card=cid):
                self.assertTrue(0 < len(card["faceText"]) <= 16)
                self.assertTrue(card["faceValue"])
                self.assertEqual((record["faceText"], record["faceValue"]), (card["faceText"], card["faceValue"]))
                self.assertEqual("；".join(record["tips"] + record["more"]), card["details"])
                self.assertLessEqual(len(record["tips"]), 3)
                self.assertTrue(all(0 < len(s) <= 28 for s in record["tips"] + record["more"]))
                if cid in self.texts:
                    t = self.texts[cid]
                    self.assertEqual((t["faceValue"], t["faceText"], t["effect"], t["tips"], t["more"]),
                                     (record["faceValue"], record["faceText"], record["effect"], record["tips"], record["more"]))
                    self.assertEqual(t["effect"], card["shortText"])
                    self.assertEqual(t["name"], card["displayName"])
                else:
                    # A card the table does not list keeps every p1.1.4 text field and its catalog record.
                    self.assertEqual(old_records[cid], record)
                    self.assertEqual({f: old[cid].get(f) for f in build.TEXT_FIELDS}, {f: card.get(f) for f in build.TEXT_FIELDS})
        self.assertEqual(self.old_catalog["menuOnly"], self.catalog["menuOnly"])
        bosses = {b["id"]: b for b in self.cfg["bossModifiers"]}
        for bid, text in build.BOSS_TEXT.items():
            self.assertEqual((text, text), (bosses[bid]["description"], bosses[bid]["shortText"]))

    def test_the_text_checks_refuse_overlong_or_incomplete_rows(self):
        good = dict(effect="有顺子时得分×1.5。", faceText="有顺子", faceValue="×1.5", tips=[], more=[])
        build.check_text("C159", good)
        for edit, why in ((dict(faceText="一" * 17), "1-16"), (dict(faceValue=""), "1-16"), (dict(effect="没有句号"), "28"),
                          (dict(effect="一" * 28 + "。"), "28"), (dict(tips=["一", "二", "三", "四"]), "three"),
                          (dict(more=["一" * 29]), "1-28")):
            with self.subTest(edit=edit), self.assertRaisesRegex(ValueError, why):
                build.check_text("C159", dict(good, **edit))

    # ---- V115-R01: the non-text delta is exactly what RULES_DELTA declares ----

    def test_rule_delta_is_exactly_the_declared_changes(self):
        touched = {}
        for path, _, _ in build.rule_diff(self.old, self.cfg):
            by_id = path[0] in ("controllers", "handDefinitions", "colorDefinitions", "bossModifiers")
            touched.setdefault(path[0], set()).add(path[1:2] if by_id else path[1:])
        self.assertEqual({"activeContentCount", "colorDefinitions", "controllers", "difficulties", "handDefinitions", "presentation",
                          "saveSchemaVersion", "shop", "stages"}, set(touched))
        # Every declared card change really changes the card, and no other card changes.
        self.assertEqual({(c,) for c in set(build.CARDS) | set(build.NEW_CARDS)}, touched["controllers"])
        self.assertEqual({(h,) for h in set(build.HANDS) | {"scatter"}}, touched["handDefinitions"])
        self.assertEqual({(c,) for c in build.COLORS}, touched["colorDefinitions"])
        self.assertEqual({("uniqueControllerIds",)}, touched["shop"])
        self.assertEqual({("contentIconCount",)}, touched["presentation"])
        # The stage list only loses its targets: the difficulties are their only home (RULES_DELTA 8.2).
        self.assertEqual({(i, k) for i in range(24) for k in ("normalTarget", "riskTarget")}, touched["stages"])
        self.assertTrue(all("normalTarget" not in s and "riskTarget" not in s for s in self.cfg["stages"]))
        self.assertEqual(self.old["shop"]["uniqueControllerIds"] + ["C159"], self.cfg["shop"]["uniqueControllerIds"])
        self.assertEqual((187, 187), (self.cfg["activeContentCount"], self.cfg["presentation"]["contentIconCount"]))
        # Each listed parameter has the value the generator declares, each dropped one is gone.
        cards = {c["id"]: c for c in self.cfg["controllers"]}
        for cid, (put, drop, trigger) in build.CARDS.items():
            with self.subTest(card=cid):
                self.assertEqual(put, {k: cards[cid]["parameters"][k] for k in put})
                self.assertFalse(set(drop) & set(cards[cid]["parameters"]))
                if trigger:
                    self.assertEqual(trigger, cards[cid]["trigger"])
        for cid, spec in build.NEW_CARDS.items():
            card = cards[cid]
            self.assertEqual((spec["rarity"], build.RARITY[spec["rarity"]], spec["buyPrice"], spec["trigger"], spec["parameters"]),
                             (card["rarity"], card["offerWeight"], card["buyPrice"], card["trigger"], card["parameters"]))

    # ---- V115-D07: difficulty curves ----

    def test_difficulties_are_the_declared_curves(self):
        self.assertEqual(["D1", "D2", "D3", "D4", "D5"], [d["id"] for d in self.cfg["difficulties"]])
        for d in self.cfg["difficulties"]:
            self.assertEqual([str(t) for t in build.DIFFICULTY_TARGETS[d["id"]]], d["normalTargets"])
            self.assertEqual((self.difficulty_text[d["id"]]["displayName"], self.difficulty_text[d["id"]]["shortText"]),
                             (d["displayName"], d["shortText"]))
            self.assertTrue(0 < len(d["shortText"]) <= 28)

    def test_difficulty_check_rejects_each_broken_curve(self):
        build.check_difficulties(self.cfg)

        def broken(edit, why):
            cfg = deepcopy(self.cfg)
            edit(cfg)
            with self.assertRaisesRegex(ValueError, why):
                build.check_difficulties(cfg)

        tier = lambda cfg, i: cfg["difficulties"][i]["normalTargets"]  # noqa: E731
        broken(lambda c: c["difficulties"].pop(), "D1-D5")
        broken(lambda c: c["difficulties"].reverse(), "D1-D5")
        broken(lambda c: tier(c, 0).pop(), "24 positive even")
        broken(lambda c: tier(c, 0).__setitem__(0, "121"), "24 positive even")
        broken(lambda c: tier(c, 0).__setitem__(0, "0"), "24 positive even")
        # Stage 3 is a boss stage; 160 % and 250 % bosses need a multiple of 20 for an even target. 404 is even, not that.
        self.assertEqual("boss", self.cfg["stages"][2]["stageKind"])
        broken(lambda c: tier(c, 0).__setitem__(2, "404"), "D1 stage 3: TargetPercent")
        broken(lambda c: tier(c, 0).__setitem__(1, "124"), r"D1 stage 2: step 1\.03")
        broken(lambda c: tier(c, 0).__setitem__(1, "340"), r"D1 stage 2: step 2\.83")
        # Two valid curves in the wrong tiers: the column check notices the lower curve above.
        broken(lambda c: (c["difficulties"][0].__setitem__("normalTargets", tier(self.cfg, 1)),
                          c["difficulties"][1].__setitem__("normalTargets", tier(self.cfg, 0))), "stage 1: targets fall with the tier")


if __name__ == "__main__":
    unittest.main()
