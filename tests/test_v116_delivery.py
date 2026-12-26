import io
import json
from pathlib import Path
import subprocess
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch
import zipfile

from tools import package_v116 as package
from tools import publish_v116_release as publish
from tools import replay_v116 as replay
from tools import v116_release_evidence as evidence

# V1.1.7 (package P1; docs/specs/v117/TEST_CHANGES.md): the project files carry the identity of p1.1.7 now. What the V1.1.6 tools
# are compared with is the project they shipped, read from that commit; the assertions are unchanged.
SHIPPED = "fc8c471b0f37635d8a60faafab8164af33099dbf"  # p1.1.6-rc.1


def shipped_text(name):
    return subprocess.check_output(["git", "show", SHIPPED + ":DicePrototype/" + name], cwd=package.ROOT).decode("utf-8-sig")


class Version116DeliveryTests(unittest.TestCase):
    def test_tools_share_one_version_and_immutable_rc_target(self):
        self.assertIs(replay.pack, package)
        self.assertIs(publish.pack, package)
        self.assertEqual(publish.TAG, "p1.1.6-rc.1")
        self.assertEqual(package.VERSION, "p1.1.6")
        self.assertEqual(package.delivery.ART_VERSION, "art1.1.6")
        self.assertEqual(package.delivery.GOLDEN.rsplit("/", 1)[1], "GoldenScoresV116.json")
        self.assertEqual(len(set(package.PLAYER_THEMES)), 6)
        native = shipped_text("Assets/Game/Editor/PrototypeBuild.cs")
        for required in ('ReleaseVersion="p1.1.6"', "Builds/v116/Windows", "Builds/v116/macOS", "evidence/v116/unity/",
                         "v116-build-gate-1", "v116-player-build-1", "GoldenScoresV116.json", "identity.saveSchemaVersion!=12"):
            self.assertIn(required, native)
        self.assertNotIn("Builds/v115/", native)
        self.assertEqual(package.GATE, "evidence/v116/unity/build-gate.json")
        self.assertEqual(package.README, "docs/PLAYER_README_V116.txt")
        self.assertEqual(package.V10_SIZE_BASELINE["release"], "p1.0.0-rc.1")

        self.assertIn("bundleVersion: 1.1.6", shipped_text("ProjectSettings/ProjectSettings.asset"))
        self.assertIn('ArtVersion="art1.1.6"', shipped_text("Assets/Game/UI/GameApp.Art07.cs"))
        for name in ("V072BatchTests.cs", "TestEvidence.cs"):
            script = shipped_text("Assets/Game/Editor/" + name)
            self.assertIn("evidence/v116/unity", script)
            self.assertNotIn("evidence/v115/unity", script)

    def test_frozen_inputs_and_wrong_save_schema(self):
        delivery = package.delivery
        # V1.1.7 (package S1; docs/specs/v117/TEST_CHANGES.md): the game files moved on to tools/v117_config.py, so the audit
        # runs on the files of the commit that shipped as p1.1.6-rc.1. Package R1 (R1_TEST_CHANGES.md, T-110): the live
        # configuration is p1.1.7 with save schema 13 and must be refused; the wrong schema is written into the shipped one.
        shipped = subprocess.check_output(["git", "archive", "--format=zip", "fc8c471b0f37635d8a60faafab8164af33099dbf", "tools",
                                           "docs/specs", "DicePrototype/Assets/Game/Data", "DicePrototype/Assets/Resources/Data",
                                           "evidence/v116/rules", delivery.GOLDEN], cwd=package.ROOT)
        with tempfile.TemporaryDirectory() as directory:
            zipfile.ZipFile(io.BytesIO(shipped)).extractall(directory)
            evidence.check_content(Path(directory), delivery.CONFIG, delivery.GOLDEN)
            config = evidence.load(Path(directory, delivery.CONFIG))
        self.assertEqual(("p1.1.6", 12), (config["configVersion"], config["saveSchemaVersion"]))
        with self.assertRaisesRegex(ValueError, "V1.1.6 requires all 153 card text records and save schema 12"):
            evidence.check_content(package.ROOT, delivery.CONFIG, delivery.GOLDEN)
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            config["saveSchemaVersion"] = 11
            (root / "config.json").write_text(json.dumps(config), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "save schema 12"):
                evidence.check_content(root, "config.json", "missing.json")

    def test_signed_cp1_matches_historical_blobs_and_rejects_missing_or_changed_files(self):
        root = package.ROOT
        folder = root / evidence.CP1_FOLDER
        cp = dict(authority="user", status="approved", at="2026-12-19",
                  decision=evidence.ref(root, folder / "CP1_DECISION.md"),
                  reviewPack=evidence.ref(root, folder / "CP1_REVIEW.md"),
                  evidenceIndex=evidence.ref(root, folder / "CP1_INDEX.json"))
        snapshot = evidence.cp1_snapshot(root)
        self.assertEqual(len(snapshot), 97)
        signed = evidence.load(root / cp["evidenceIndex"]["path"])
        files = signed["files"]
        with patch.object(evidence, "cp1_snapshot", return_value=snapshot):
            evidence.verify_cp1(root, cp)
            for changed in (dict(signed, files=files[:-1]), dict(signed, files=files + files[:1]),
                            dict(signed, files=[dict(files[0], sha256="0"*64), *files[1:]]),
                            dict(signed, issues=["open"]), dict(signed, sourceCommit="0"*40)):
                with patch.object(evidence, "load", return_value=changed), self.assertRaises(ValueError):
                    evidence.verify_cp1(root, cp)
        for invalid in (dict(cp, authority="agent"), dict(cp, status="pending"),
                        dict(cp, decision=cp["reviewPack"]), dict(cp, at="2026-12-18")):
            with self.assertRaises(ValueError):
                evidence.verify_cp1(root, invalid)

    def test_read_only_reviewer_must_pass_both_verdicts_on_frozen_code(self):
        with tempfile.TemporaryDirectory() as directory, patch.object(evidence, "verify_cp1"):
            root = Path(directory)
            review, approvals = root / "review.md", root / "approvals.json"
            review.write_text("Synthetic review", "utf-8")
            ref = evidence.ref(root, review)
            gate = {"sourceCommit": "a" * 40}
            row = dict(reviewer="Reviewer", implementers=["Author"], independent=True, readOnly=True,
                       sourceCommit=gate["sourceCommit"], specification="passed", productionQuality="passed", report=ref)

            def verify(record):
                approvals.write_text(json.dumps(dict(version="p1.1.6", cp1={}, independentReview=record)), "utf-8")
                return evidence.approvals(root, approvals, gate, review)

            self.assertEqual(verify(row), evidence.ref(root, approvals))
            for change in (dict(reviewer=" AUTHOR "), dict(implementers=[]), dict(independent=False),
                           dict(readOnly=False), dict(sourceCommit="b"*40), dict(specification="defects"),
                           dict(productionQuality="defects"), dict(report=dict(ref, sha256="0"*64))):
                with self.subTest(change=change), self.assertRaises(ValueError):
                    verify(dict(row, **change))

    def test_frozen_discovery_and_execution_use_the_same_loaded_assemblies(self):
        delivery = package.delivery
        assemblies = [dict(name=name, mvid=f"00000000-0000-0000-0000-{i:012x}", dllSha256=f"{i:064x}")
                      for i, name in enumerate(sorted(delivery.ASSEMBLIES), 1)]
        inventory = {"assemblies": assemblies}
        delivery.verify_discovery_assemblies(inventory, list(reversed(assemblies)))
        for changed in (assemblies[:-1], [*assemblies[:-1], assemblies[0]],
                        [*assemblies[:-1], dict(assemblies[-1], mvid="10000000-0000-0000-0000-000000000000")],
                        [*assemblies[:-1], dict(assemblies[-1], dllSha256="f" * 64)]):
            with self.subTest(measured=changed), self.assertRaisesRegex(ValueError, "assemblies differ"):
                delivery.verify_discovery_assemblies(inventory, changed)
        with self.assertRaisesRegex(ValueError, "assemblies differ"):
            delivery.verify_discovery_assemblies({}, assemblies)

    def test_four_host_logs_require_actual_tests_and_zero_failures_or_skips(self):
        for kind in ("rules", "session"):
            self.assertEqual(evidence.host_count(kind, "TOTAL 41 PASSED 41 FAILED 0\n"), 41)
        self.assertEqual(evidence.host_count("presentation", "Total 17, passed 17, failed 0; report.json\n"), 17)
        self.assertEqual(evidence.host_count("python", "Ran 39 tests in 1.23s\n\nOK\n"), 39)
        for kind, text in [("python","Ran 0 tests in 0s\n\nOK"), ("python","Ran 6 tests in 1s\n\nOK (skipped=1)"),
                           ("rules","TOTAL 2 PASSED 1 FAILED 1"), ("rules",""), ("session","TOTAL 0 PASSED 0 FAILED 0")]:
            with self.subTest(kind=kind, log=text), self.assertRaises(ValueError):
                evidence.host_count(kind, text)

    def test_host_manifest_cannot_reuse_prior_commit(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            path = root / "hosts.json"
            path.write_text('{"sourceCommit":"prior","runs":{}}', encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "host evidence"):
                evidence.verify_hosts(root, path, "frozen")

    def test_paths_cannot_escape_release_workspace(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            with self.assertRaises(ValueError):
                evidence.inside(root, "../prior-version/report.xml")

    def test_rollout_rejects_missing_themes_and_a_reused_default_report(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            report = root / "report.json"
            report.write_text(json.dumps({"theme": "default"}), encoding="utf-8")
            index = root / "themes.json"
            refs = {"default": evidence.ref(root, report)}
            index.write_text(json.dumps({"schema": "v114-theme-matrices-1", "reports": refs}), encoding="utf-8")
            with self.assertRaisesRegex(ValueError, "six named"):
                evidence.verify_theme_matrices(root, index, "commit", "config", [], [], None)
            for theme in ("swiss", "sancai", "comic", "deco", "glass"):
                refs[theme] = refs["default"]
            index.write_text(json.dumps({"schema": "v114-theme-matrices-1", "reports": refs}), encoding="utf-8")
            with patch.object(evidence, "verify_matrix", return_value=[]), self.assertRaisesRegex(ValueError, "different theme"):
                evidence.verify_theme_matrices(root, index, "commit", "config", [], [], None)

    def test_filtered_matrix_requires_all_sizes_and_recomputes_measured_limits(self):
        sizes = ["1280x720", "1920x1080"]
        probe = SimpleNamespace(SIZES=sizes, summarize=lambda *a, **k: {"status": "FINDINGS"})
        with tempfile.TemporaryDirectory() as directory, patch("tools.v114_resolution", probe, create=True):
            root = Path(directory)
            path = root / "report.json"
            report = dict(status="PASS", complete_matrix=True, integrity=[], findings=[], scope=sizes,
                          measurements=dict.fromkeys(sizes, {}), resolved={}, sampling_policy="freeze", pending_content=[])
            path.write_text(json.dumps(report), "utf-8")
            launches = root / "launches.json"
            launches.write_text(json.dumps({sizes[0]: {}}), "utf-8")
            with self.assertRaisesRegex(ValueError, "eleven-size"):
                evidence.verify_matrix(root, path, "frozen", "config", [], [], None)
            launches.write_text(json.dumps(dict.fromkeys(sizes, {})), "utf-8")
            with self.assertRaisesRegex(ValueError, "raw measurements"):
                evidence.verify_matrix(root, path, "frozen", "config", [], [], None)

    def test_release_ends_if_unity_gate_is_absent(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            def git(_root, *args):
                return {("remote","get-url","origin"): publish.previous.REMOTE,
                        ("branch","--show-current"): "codex/v1.1.6", ("rev-parse","HEAD"): "a"*40}[args]
            with patch.object(publish, "git", git), self.assertRaises(FileNotFoundError):
                (root / publish.NOTES).parent.mkdir(parents=True)
                (root / publish.NOTES).write_text("Fixture release notes", encoding="utf-8")
                publish.plan_release(root)
            with patch.object(publish, "git", side_effect=AssertionError("missing notes must fail first")):
                (root / publish.NOTES).unlink()
                with self.assertRaises(FileNotFoundError):
                    publish.plan_release(root)
