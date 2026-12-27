"""The release tools of p1.1.8 are the V1.1.7 ones with the names of this release (docs/specs/v118/DELIVERY.md)."""
import json
import re
import tempfile
import unittest
from pathlib import Path

from tools import package_v117, publish_v117_release, replay_v117, v117_delivery, v117_release_evidence
from tools import package_v118 as package
from tools import publish_v118_release as publish
from tools import replay_v118 as replay
from tools import v118_delivery as delivery
from tools import v118_player_texts as texts
from tools import v118_record_traces as recorder
from tools import v118_release_evidence as evidence

ROOT = Path(__file__).resolve().parents[1]


class V118NamesTests(unittest.TestCase):
    def test_the_release_is_new_and_the_rules_are_not(self):
        self.assertEqual(("p1.1.8", "p1.1.7", "art1.1.8", 13), (delivery.RELEASE, delivery.VERSION, delivery.ART_VERSION, delivery.SAVE_SCHEMA))
        self.assertEqual(("codex/v1.1.8", "p1.1.8-rc.1", "DicePrototype-p1.1.8"), (publish.BRANCH, publish.TAG, package.TOP))
        self.assertEqual("DicePrototype-p1.1.8-win-x64.zip", replay.WINDOWS)
        scripts = (ROOT / "DicePrototype/Assets/Game").rglob("*.cs")
        named = [m[1] for p in scripts if "Tests" not in p.parts for m in re.finditer(r'\bArtVersion\s*=\s*"(art[^"]+)"', p.read_text(encoding="utf-8-sig"))]
        self.assertEqual({delivery.ART_VERSION}, set(named))
        settings = (ROOT / "DicePrototype/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8-sig")
        self.assertRegex(settings, r"(?m)^  bundleVersion: 1\.1\.8$")

    def test_every_path_is_of_this_release(self):
        named = [delivery.UNITY_EVIDENCE, delivery.GATE, delivery.GATE_SCHEMA, package.BUILDS, package.PACKAGES, package.BUILD_SCHEMA,
                 package.PACKAGE_SCHEMA, package.README, package.GATE, replay.BALANCE.as_posix(), replay.CACHE, replay.INDEX_SCHEMA,
                 replay.DIFF.as_posix(), *(p.as_posix() for p in replay.RELEASE_TRACES), recorder.WORK, recorder.TOOL, publish.NOTES,
                 publish.REPLAYS, publish.REVIEW, publish.APPROVALS, publish.RECEIPT, publish.PLAN_SCHEMA, texts.GUIDE, texts.NOTES,
                 evidence.CP1_PAGE]
        for value in named:
            self.assertRegex(value, r"(?i)v118|v1\.1\.8", value)
            self.assertNotRegex(value, "(?i)v117", value)
        self.assertEqual(v117_delivery.GOLDEN, delivery.GOLDEN)

    def test_the_tools_of_v117_keep_their_names(self):
        self.assertEqual(("p1.1.7", "p1.1.7", "art1.1.7"), (v117_delivery.RELEASE, v117_delivery.VERSION, v117_delivery.ART_VERSION))
        self.assertEqual(("codex/v1.1.7", "p1.1.7-rc.1", "evidence/v117/balance"),
                         (publish_v117_release.BRANCH, publish_v117_release.TAG, replay_v117.BALANCE.as_posix()))
        self.assertIs(package_v117.delivery, v117_delivery)
        self.assertIs(v117_delivery.evidence, v117_release_evidence)
        self.assertIs(package.delivery, delivery)
        self.assertIs(replay.pack, package)
        self.assertIs(recorder.replay, replay)
        self.assertIs(delivery.evidence, evidence)
        self.assertNotEqual(replay_v117.DRIVERS, replay.DRIVERS)

    def test_every_script_of_a_replay_and_of_the_release_exists(self):
        for name in (*replay.DRIVERS, *(p.removeprefix("tools/") for p in publish.RELEASE_TOOLS)):
            self.assertTrue((ROOT / "tools" / name).is_file(), name)
        ours = {p.name for p in (ROOT / "tools").glob("*v118*.py")} | {"release_again.py"}
        self.assertEqual(ours, {Path(p).name for p in publish.RELEASE_TOOLS if "v118" in p or "release_again" in p})

    def test_the_build_code_writes_and_reads_the_same_names(self):
        build = (ROOT / "DicePrototype/Assets/Game/Editor/PrototypeBuild.cs").read_text(encoding="utf-8-sig")
        for text in (f'ReleaseVersion="{delivery.RELEASE}"', f'ContentVersion="{delivery.VERSION}"', f'"{delivery.UNITY_EVIDENCE}/"',
                     f'{package.BUILDS}/Windows/', f'"{delivery.GATE_SCHEMA}"', f'schema="{package.BUILD_SCHEMA}"'):
            self.assertIn(text, build)


class V118IdentityTests(unittest.TestCase):
    def test_the_identity_names_both_versions(self):
        value = delivery.build_identity(ROOT, "a" * 40)
        self.assertEqual(("p1.1.8", "p1.1.7", "art1.1.8"), (value["releaseVersion"], value["contentConfigVersion"], value["artVersion"]))
        delivery.check_identity(value)
        for key, wrong in (("releaseVersion", "p1.1.7"), ("contentConfigVersion", "p1.1.8"), ("artVersion", "art1.1.7")):
            with self.subTest(key), self.assertRaises(ValueError):
                delivery.check_identity({**value, key: wrong})

    def test_player_texts_follow_the_configuration(self):
        texts.check(ROOT)

    def test_only_words_of_the_configuration_changed_since_p117(self):
        changes = replay.config_diff(ROOT)["changes"]
        self.assertTrue(changes)
        for row in changes:
            self.assertIsInstance(row.get("before", ""), str, row["path"])
            self.assertIsInstance(row.get("after", ""), str, row["path"])
            self.assertNotRegex(row["path"], r"/(?:id|configVersion|contentId|kind|category)$")


class V118AuthorizationTests(unittest.TestCase):
    QUOTE = "你先检查反思现有方案的不足，提出优化方案，然后实施"

    def record(self, root, row):
        (root / "docs/specs/v118").mkdir(parents=True)
        (root / evidence.CP1_PAGE).write_text("plan", encoding="utf-8")
        (root / evidence.CP1_STATE).write_text("| 项 | 记录 |\n" + row + "\n", encoding="utf-8")
        return {"status": "requested", "authority": "user", "at": "2026-12-27", "quote": self.QUOTE,
                "decision": {"path": evidence.CP1_STATE, "row": row}, "reviewPack": evidence.ref(root, root / evidence.CP1_PAGE)}

    def test_the_request_is_quoted_from_the_state_document(self):
        row = f"| V1.1.8 授权 | 用户 2026-12-27 原话：“{self.QUOTE}” |"
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            value = self.record(root, row)
            evidence.verify_cp1(root, value)
            for key, wrong in (("status", "approved"), ("authority", "agent"), ("at", "2026-12-26"), ("quote", "都很好"), ("quote", ""),
                               ("decision", {"path": evidence.CP1_STATE, "row": row + " "})):
                with self.subTest(key=key, wrong=wrong), self.assertRaises(ValueError):
                    evidence.verify_cp1(root, {**value, key: wrong})

    def test_the_state_document_has_the_row(self):
        row = evidence.cp1_row(ROOT)
        self.assertIn("用户", row)
        self.assertTrue(re.search("“[^”]+”", row))
        template = evidence.approvals_template(ROOT, {}, ROOT / evidence.CP1_PAGE)
        self.assertEqual(("p1.1.8", row, ""), (template["version"], template["cp1"]["decision"]["row"], template["cp1"]["status"]))
        json.dumps(template)


if __name__ == "__main__":
    unittest.main()
