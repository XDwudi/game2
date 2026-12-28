"""The release tools of p1.1.9 are the V1.1.8 ones with the names of this release (docs/specs/v119/DELIVERY.md)."""
import hashlib
import json
import re
import tempfile
import unittest
from pathlib import Path

from tools import package_v118, publish_v118_release, replay_v118, v118_delivery, v118_release_evidence
from tools import package_v119 as package
from tools import publish_v119_release as publish
from tools import replay_v119 as replay
from tools import v119_delivery as delivery
from tools import v119_player_texts as texts
from tools import v119_record_traces as recorder
from tools import v119_release_evidence as evidence

ROOT = Path(__file__).resolve().parents[1]


class V119NamesTests(unittest.TestCase):
    def test_the_release_is_new_and_the_rules_are_not(self):
        self.assertEqual(("p1.1.9", "p1.1.7", "art1.1.9", 13), (delivery.RELEASE, delivery.VERSION, delivery.ART_VERSION, delivery.SAVE_SCHEMA))
        self.assertEqual(("codex/v1.1.9", "p1.1.9-rc.1", "DicePrototype-p1.1.9"), (publish.BRANCH, publish.TAG, package.TOP))
        self.assertEqual("DicePrototype-p1.1.9-win-x64.zip", replay.WINDOWS)
        scripts = (ROOT / "DicePrototype/Assets/Game").rglob("*.cs")
        named = [m[1] for p in scripts if "Tests" not in p.parts for m in re.finditer(r'\bArtVersion\s*=\s*"(art[^"]+)"', p.read_text(encoding="utf-8-sig"))]
        self.assertEqual({delivery.ART_VERSION}, set(named))
        settings = (ROOT / "DicePrototype/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8-sig")
        self.assertRegex(settings, r"(?m)^  bundleVersion: 1\.1\.9$")

    def test_every_path_is_of_this_release(self):
        named = [delivery.UNITY_EVIDENCE, delivery.GATE, delivery.GATE_SCHEMA, package.BUILDS, package.PACKAGES, package.BUILD_SCHEMA,
                 package.PACKAGE_SCHEMA, package.README, package.GATE, replay.BALANCE.as_posix(), replay.CACHE, replay.INDEX_SCHEMA,
                 replay.DIFF.as_posix(), *(p.as_posix() for p in replay.RELEASE_TRACES), recorder.WORK, recorder.TOOL, publish.NOTES,
                 publish.REPLAYS, publish.REVIEW, publish.APPROVALS, publish.RECEIPT, publish.PLAN_SCHEMA, texts.GUIDE, texts.NOTES,
                 evidence.CP1_PAGE]
        for value in named:
            self.assertRegex(value, r"(?i)v119|v1\.1\.9", value)
            self.assertNotRegex(value, "(?i)v11[78]", value)
        self.assertEqual(v118_delivery.GOLDEN, delivery.GOLDEN)

    def test_the_tools_of_v118_keep_their_names(self):
        self.assertEqual(("p1.1.8", "p1.1.7", "art1.1.8"), (v118_delivery.RELEASE, v118_delivery.VERSION, v118_delivery.ART_VERSION))
        self.assertEqual(("codex/v1.1.8", "p1.1.8-rc.1", "evidence/v118/balance"),
                         (publish_v118_release.BRANCH, publish_v118_release.TAG, replay_v118.BALANCE.as_posix()))
        self.assertIs(package_v118.delivery, v118_delivery)
        self.assertIs(v118_delivery.evidence, v118_release_evidence)
        self.assertIs(package.delivery, delivery)
        self.assertIs(replay.pack, package)
        self.assertIs(recorder.replay, replay)
        self.assertIs(delivery.evidence, evidence)
        self.assertNotEqual(replay_v118.DRIVERS, replay.DRIVERS)

    def test_every_script_of_a_replay_and_of_the_release_exists(self):
        for name in (*replay.DRIVERS, *(p.removeprefix("tools/") for p in publish.RELEASE_TOOLS)):
            self.assertTrue((ROOT / "tools" / name).is_file(), name)
        ours = {p.name for p in (ROOT / "tools").glob("*v119*.py")} | {"release_again.py"}
        self.assertEqual(ours, {Path(p).name for p in publish.RELEASE_TOOLS if "v119" in p or "release_again" in p})

    def test_the_build_code_writes_and_reads_the_same_names(self):
        build = (ROOT / "DicePrototype/Assets/Game/Editor/PrototypeBuild.cs").read_text(encoding="utf-8-sig")
        for text in (f'ReleaseVersion="{delivery.RELEASE}"', f'ContentVersion="{delivery.VERSION}"', f'"{delivery.UNITY_EVIDENCE}/"',
                     f'{package.BUILDS}/Windows/', f'"{delivery.GATE_SCHEMA}"', f'schema="{package.BUILD_SCHEMA}"'):
            self.assertIn(text, build)


class V119IdentityTests(unittest.TestCase):
    def test_the_identity_names_both_versions(self):
        value = delivery.build_identity(ROOT, "a" * 40)
        self.assertEqual(("p1.1.9", "p1.1.7", "art1.1.9"), (value["releaseVersion"], value["contentConfigVersion"], value["artVersion"]))
        delivery.check_identity(value)
        for key, wrong in (("releaseVersion", "p1.1.8"), ("contentConfigVersion", "p1.1.9"), ("artVersion", "art1.1.8")):
            with self.subTest(key), self.assertRaises(ValueError):
                delivery.check_identity({**value, key: wrong})

    def test_player_texts_follow_the_configuration(self):
        texts.check(ROOT)

    def test_the_configuration_is_the_one_p118_shipped(self):
        self.assertEqual([], replay.config_diff(ROOT)["changes"])
        live = hashlib.sha256((ROOT / delivery.CONFIG).read_bytes()).hexdigest()
        self.assertEqual(replay.BASE_SHA256, live)

    def test_the_nine_recordings_are_those_of_p118(self):
        names = sorted(p.name for p in (ROOT / replay_v118.BALANCE).glob("p117_*main.json")) + sorted(p.name for p in (ROOT / replay_v118.BALANCE).glob("p117_*-three.json")) + ["p117_D1_std_endless.json"]
        self.assertEqual(9, len(names), names)
        for name in names:
            with self.subTest(name):
                self.assertEqual((ROOT / replay_v118.BALANCE / name).read_bytes(), (ROOT / replay.BALANCE / name).read_bytes())


class V119AuthorizationTests(unittest.TestCase):
    QUOTE = "游戏内内容尽量直观、美观，做的更美观一些"

    def record(self, root, row):
        (root / "docs/specs/v119").mkdir(parents=True)
        (root / evidence.CP1_PAGE).write_text("plan", encoding="utf-8")
        (root / evidence.CP1_STATE).write_text("| 项 | 记录 |\n" + row + "\n", encoding="utf-8")
        return {"status": "requested", "authority": "user", "at": "2026-12-28", "quote": self.QUOTE,
                "decision": {"path": evidence.CP1_STATE, "row": row}, "reviewPack": evidence.ref(root, root / evidence.CP1_PAGE)}

    def test_the_request_is_quoted_from_the_state_document(self):
        row = f"| V1.1.9 授权 | 用户 2026-12-28 原话：“{self.QUOTE}” |"
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            value = self.record(root, row)
            evidence.verify_cp1(root, value)
            for key, wrong in (("status", "approved"), ("authority", "agent"), ("at", "2026-12-27"), ("quote", "都很好"), ("quote", ""),
                               ("decision", {"path": evidence.CP1_STATE, "row": row + " "})):
                with self.subTest(key=key, wrong=wrong), self.assertRaises(ValueError):
                    evidence.verify_cp1(root, {**value, key: wrong})

    def test_the_state_document_has_the_row(self):
        row = evidence.cp1_row(ROOT)
        self.assertIn("用户", row)
        self.assertTrue(re.search("“[^”]+”", row))
        template = evidence.approvals_template(ROOT, {}, ROOT / evidence.CP1_PAGE)
        self.assertEqual(("p1.1.9", row, ""), (template["version"], template["cp1"]["decision"]["row"], template["cp1"]["status"]))
        json.dumps(template)


if __name__ == "__main__":
    unittest.main()
