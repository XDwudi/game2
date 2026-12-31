"""The release tools of p1.2.0 are those of V1.1.9 with new names, new rules and recordings of their own (docs/specs/v12/)."""
import json
import re
import tempfile
import unittest
from pathlib import Path

from tools import package_v12 as package
from tools import package_v119, publish_v119_release, replay_v117, replay_v119, v119_delivery, v119_release_evidence
from tools import publish_v12_release as publish
from tools import replay_v12 as replay
from tools import v12_delivery as delivery
from tools import v12_player_texts as texts
from tools import v12_record_traces as recorder
from tools import v12_release_evidence as evidence

ROOT = Path(__file__).resolve().parents[1]


class V12NamesTests(unittest.TestCase):
    def test_the_release_and_the_rules_are_new(self):
        self.assertEqual(("p1.2.0", "p1.2.0", "art1.2.0", 14), (delivery.RELEASE, delivery.VERSION, delivery.ART_VERSION, delivery.SAVE_SCHEMA))
        self.assertEqual(("codex/v1.2", "p1.2.0-rc.1", "DicePrototype-p1.2.0"), (publish.BRANCH, publish.TAG, package.TOP))
        self.assertEqual("DicePrototype-p1.2.0-win-x64.zip", replay.WINDOWS)
        scripts = (ROOT / "DicePrototype/Assets/Game").rglob("*.cs")
        named = [m[1] for p in scripts if "Tests" not in p.parts for m in re.finditer(r'\bArtVersion\s*=\s*"(art[^"]+)"', p.read_text(encoding="utf-8-sig"))]
        self.assertEqual({delivery.ART_VERSION}, set(named))
        settings = (ROOT / "DicePrototype/ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8-sig")
        self.assertRegex(settings, r"(?m)^  bundleVersion: 1\.2\.0$")

    def test_every_path_is_of_this_release(self):
        named = [delivery.UNITY_EVIDENCE, delivery.GATE, delivery.GATE_SCHEMA, delivery.GOLDEN, delivery.GOLDEN_FUNCTIONS, package.BUILDS,
                 package.PACKAGES, package.BUILD_SCHEMA, package.PACKAGE_SCHEMA, package.README, package.GATE, replay.BALANCE.as_posix(),
                 replay.CACHE, replay.INDEX_SCHEMA, replay.DIFF.as_posix(), *(p.as_posix() for p in replay.RELEASE_TRACES), recorder.WORK,
                 recorder.TOOL, publish.NOTES, publish.REPLAYS, publish.REVIEW, publish.APPROVALS, publish.RECEIPT, publish.PLAN_SCHEMA,
                 texts.GUIDE, texts.NOTES, evidence.CP1_PAGE]
        for value in named:
            self.assertRegex(value, r"(?i)v12(?!\d)|v1\.2(?!\d)", value)
            self.assertNotRegex(value, "(?i)v11", value)

    def test_the_recordings_carry_the_name_of_the_rules(self):
        self.assertEqual("p120", replay.PREFIX)
        self.assertEqual("p117", replay_v119.PREFIX)
        self.assertEqual(9, len(replay.RELEASE_TRACES))
        self.assertEqual([p.name.replace("p117_", "p120_") for p in replay_v119.RELEASE_TRACES], [p.name for p in replay.RELEASE_TRACES])

    def test_the_tools_of_v119_keep_their_names(self):
        self.assertEqual(("p1.1.9", "p1.1.7", "art1.1.9", 13),
                         (v119_delivery.RELEASE, v119_delivery.VERSION, v119_delivery.ART_VERSION, v119_delivery.SAVE_SCHEMA))
        self.assertEqual(("codex/v1.1.9", "p1.1.9-rc.1", "evidence/v119/balance"),
                         (publish_v119_release.BRANCH, publish_v119_release.TAG, replay_v119.BALANCE.as_posix()))
        self.assertEqual(("v117-golden-1", "v117-functions-1"), v119_release_evidence.GOLDEN_SCHEMAS)
        self.assertIs(package_v119.delivery, v119_delivery)
        self.assertIs(v119_delivery.evidence, v119_release_evidence)
        self.assertIs(package.delivery, delivery)
        self.assertIs(replay.pack, package)
        self.assertIs(recorder.replay, replay)
        self.assertIs(delivery.evidence, evidence)
        self.assertNotEqual(replay_v119.DRIVERS, replay.DRIVERS)
        self.assertEqual("fc8c471b0f37635d8a60faafab8164af33099dbf", replay_v117.BASE)

    def test_every_script_of_a_replay_and_of_the_release_exists(self):
        for name in (*replay.DRIVERS, *(p.removeprefix("tools/") for p in publish.RELEASE_TOOLS)):
            self.assertTrue((ROOT / "tools" / name).is_file(), name)
        ours = {p.name for p in (ROOT / "tools").glob("*v12_*.py")} | {p.name for p in (ROOT / "tools").glob("*_v12.py")} | {"release_again.py"}
        self.assertEqual(ours, {Path(p).name for p in publish.RELEASE_TOOLS if re.search(r"v12(?!\d)", p) or "release_again" in p})

    def test_the_build_code_writes_and_reads_the_same_names(self):
        build = (ROOT / "DicePrototype/Assets/Game/Editor/PrototypeBuild.cs").read_text(encoding="utf-8-sig")
        for text in (f'ReleaseVersion="{delivery.RELEASE}"', f'ContentVersion="{delivery.VERSION}"', f'"{delivery.UNITY_EVIDENCE}/"',
                     f'{package.BUILDS}/Windows/', f'{package.BUILDS}/macOS/', f'"{delivery.GATE_SCHEMA}"', f'schema="{package.BUILD_SCHEMA}"',
                     Path(delivery.GOLDEN).name, Path(delivery.GOLDEN_FUNCTIONS).name, f"identity.saveSchemaVersion!={delivery.SAVE_SCHEMA}"):
            self.assertIn(text, build)
        self.assertNotRegex(build, "v11[0-9]")
        for name in ("V072BatchTests.cs", "TestEvidence.cs"):
            script = (ROOT / "DicePrototype/Assets/Game/Editor" / name).read_text(encoding="utf-8-sig")
            self.assertIn(delivery.UNITY_EVIDENCE, script)
            self.assertNotRegex(script, "evidence/v11[0-9]/unity")


class V12IdentityTests(unittest.TestCase):
    def test_the_identity_names_one_version(self):
        value = delivery.build_identity(ROOT, "a" * 40)
        self.assertEqual(("p1.2.0", "p1.2.0", "art1.2.0", 14),
                         tuple(value[key] for key in ("releaseVersion", "contentConfigVersion", "artVersion", "saveSchemaVersion")))
        delivery.check_identity(value)
        for key, wrong in (("releaseVersion", "p1.1.9"), ("contentConfigVersion", "p1.1.7"), ("artVersion", "art1.1.9"), ("saveSchemaVersion", 13)):
            with self.subTest(key), self.assertRaises(ValueError):
                delivery.check_identity({**value, key: wrong})

    def test_player_texts_follow_the_configuration(self):
        texts.check(ROOT)

    def test_the_differences_are_those_of_the_plan(self):
        changes = replay.config_diff(ROOT)["changes"]
        config = evidence.load(ROOT / delivery.CONFIG)
        cards = {config["controllers"][int(row["path"].split("/")[2])]["id"] for row in changes if row["path"].startswith("/controllers/")}
        self.assertEqual("C06 C19 C27 C46 C49 C50 C57 C63 C69 C70 C76 C91 C102 C104 C105 C108 C135 C137 C142 C146 C148 C153 C161".split(),
                         sorted(cards, key=lambda cid: int(cid[1:])))
        others = {row["path"].split("/")[1] for row in changes} - {"controllers"}
        self.assertEqual({"configVersion", "saveSchemaVersion", "startingSets"}, others)

    def test_the_golden_files_are_the_new_ones(self):
        golden, functions = evidence.load(ROOT / delivery.GOLDEN), evidence.load(ROOT / delivery.GOLDEN_FUNCTIONS)
        self.assertEqual(evidence.GOLDEN_SCHEMAS, (golden["schema"], functions["schema"]))
        self.assertGreaterEqual(golden["caseCount"], evidence.GOLDEN_MINIMUM[0])
        self.assertGreaterEqual(sum(functions["counts"].values()), evidence.GOLDEN_MINIMUM[1])


class V12AuthorizationTests(unittest.TestCase):
    QUOTE = "6组骰组都改动，开始V1.2开发"

    def record(self, root, row):
        (root / "docs/specs/v12").mkdir(parents=True)
        (root / evidence.CP1_PAGE).write_text("plan", encoding="utf-8")
        (root / evidence.CP1_STATE).write_text("| 项 | 记录 |\n" + row + "\n", encoding="utf-8")
        return {"status": "requested", "authority": "user", "at": "2026-12-30", "quote": self.QUOTE,
                "decision": {"path": evidence.CP1_STATE, "row": row}, "reviewPack": evidence.ref(root, root / evidence.CP1_PAGE)}

    def test_the_request_is_quoted_from_the_state_document(self):
        row = f"| V1.2.0 授权 | 用户 2026-12-30 原话：“{self.QUOTE}” |"
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder).resolve()
            value = self.record(root, row)
            evidence.verify_cp1(root, value)
            for key, wrong in (("status", "approved"), ("authority", "agent"), ("at", "2026-12-29"), ("quote", "都很好"), ("quote", ""),
                               ("decision", {"path": evidence.CP1_STATE, "row": row + " "})):
                with self.subTest(key=key, wrong=wrong), self.assertRaises(ValueError):
                    evidence.verify_cp1(root, {**value, key: wrong})

    def test_the_state_document_has_the_row(self):
        row = evidence.cp1_row(ROOT)
        self.assertIn(self.QUOTE, row)
        self.assertIn("2026-12-30", row)
        template = evidence.approvals_template(ROOT, {}, ROOT / evidence.CP1_PAGE)
        self.assertEqual(("p1.2.0", row, ""), (template["version"], template["cp1"]["decision"]["row"], template["cp1"]["status"]))
        json.dumps(template)


if __name__ == "__main__":
    unittest.main()
