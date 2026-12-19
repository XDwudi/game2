import json
import subprocess
from pathlib import Path
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from tools import package_v115 as package
from tools import publish_v115_release as publish
from tools import replay_v114
from tools import replay_v115 as replay
from tools import v115_release_evidence as evidence


class Version115DeliveryTests(unittest.TestCase):
    def test_release_trace_preserves_both_shop_visits_for_current_simulator_output(self):
        steps = [dict(kind="NewRun", seed=5000), dict(kind="StartStage"), dict(kind="Roll"),
                 dict(kind="ConfirmLocks", dieIds=["D001"]), dict(kind="Submit"), dict(kind="Continue"), dict(kind="LeaveShop")]
        old = [*replay.MENU_PAGES, "HandReady-normal", "pause", "Selecting-normal", "play-pending", "play-locked",
               "play-scoring", "score-details", "score-steps", "StageSettlement-normal", "Shop-normal",
               "StagePreview-pressure", "HandReady-boss", "StageSettlement-boss", "Shop-boss", "loot",
               "RunFailed-boss", "final-RunFailed"]
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "trace.json"
            def store(version, pages):
                path.write_text(json.dumps(dict(configVersion=version, seed=5000, steps=steps,
                    terminalPhase="RunFailed", finalStage=12, captureLabels=pages)), "utf-8")
                return path
            shop = old.index("Shop-normal") + 1
            pickers = ["study114", "custom-upgrade114"]
            current = old[:shop] + pickers + old[shop:]
            self.assertEqual(replay_v114.validated_trace(store("p1.1.4", current))["captureLabels"], current)
            self.assertEqual(replay.validated_trace(store("p1.1.5", current))["captureLabels"], current)
            self.assertEqual(replay.validated_trace(store("p1.1.5", old))["captureLabels"], current)
            with self.assertRaises(ValueError):
                replay.validated_trace(store("p1.1.4", current))
            for pages in [pickers[:1], pickers[1:], pickers[::-1], pickers * 2, ["StagePreview-normal", *pickers],
                          [pickers[0], "StagePreview-normal", pickers[1]]]:
                with self.subTest(pages=pages), self.assertRaises(ValueError):
                    replay.validated_trace(store("p1.1.5", old[:shop] + pages + old[shop:]))

    def test_shop_replay_images_require_their_own_rendered_title_and_selection(self):
        def frame(name, title, detail):
            return dict(image=name, fields=[dict(path="ModalLayer/Dialog/DialogTitle", text=title),
                                            dict(path="ModalLayer/Dialog/" + detail, text="对子")])
        study = frame("15-study114.png", "指定升级 · 本店还剩 2 次", "StudyDetail114/StudyTitle114")
        custom = frame("16-custom-upgrade114.png", "自选改造 · 本店还剩 1 次", "CustomDetail114/CustomTitle114")
        def check(frames):
            return replay.check_frame_text(package.ROOT, {"textFrames": frames}, [f["image"] for f in frames], "default")
        self.assertEqual(check([study, custom]), 4)
        for wrong in [dict(image=study["image"], fields=custom["fields"]),
                      dict(image=custom["image"], fields=study["fields"]),
                      dict(image=study["image"], fields=study["fields"][:1]),
                      dict(image=study["image"], fields=[study["fields"][0],
                          dict(path="Screen/Shop/StudyDetail114/StudyTitle114", text="对子")]),
                      frame(custom["image"], "自选改造", "CustomDetail114/CustomTitle114")]:
            with self.subTest(frame=wrong), self.assertRaisesRegex(ValueError, "rendered shop picker"):
                check([wrong])

    def test_tools_share_one_version_and_immutable_rc_target(self):
        self.assertIs(replay.pack, package)
        self.assertIs(publish.pack, package)
        self.assertEqual(publish.TAG, "p1.1.5-rc.1")
        self.assertEqual(package.VERSION, "p1.1.5")
        self.assertEqual(package.delivery.ART_VERSION, "art1.1.5")
        self.assertEqual(package.delivery.GOLDEN.rsplit("/", 1)[1], "GoldenScoresV115.json")
        self.assertEqual(len(set(package.PLAYER_THEMES)), 6)
        # V1.1.6 W9: keep checking the native gate that shipped with the V1.1.5 tools.
        native = subprocess.check_output(["git", "show", "ad76e25c7:DicePrototype/Assets/Game/Editor/PrototypeBuild.cs"],
                                         cwd=package.ROOT).decode("utf-8-sig")
        for required in ('ReleaseVersion="p1.1.5"', "Builds/v115/Windows", "Builds/v115/macOS", "evidence/v115/unity/",
                         "v115-build-gate-1", "v115-player-build-1", "GoldenScoresV115.json", "identity.saveSchemaVersion!=11"):
            self.assertIn(required, native)
        self.assertNotIn("Builds/v114/", native)
        self.assertEqual(package.GATE, "evidence/v115/unity/build-gate.json")
        self.assertEqual(package.README, "docs/PLAYER_README_V115.txt")
        self.assertEqual(package.V10_SIZE_BASELINE["release"], "p1.0.0-rc.1")

    def test_content_check_refuses_the_tree_once_the_config_moved_on(self):
        # V1.1.6 (RULES_DELTA v116 1; docs/specs/v116/TEST_CHANGES.md section 4, M1A): the live configuration is p1.1.6
        # with save schema 12, so the V1.1.5 release check, which accepts p1.1.5 and schema 11 only, must refuse this
        # tree. Was: test_content_checks_current_config_and_golden (the check passed while the tree was p1.1.5).
        with self.assertRaisesRegex(ValueError, "V1.1.5 requires all 153 card text records and save schema 11"):
            evidence.check_content(package.ROOT, package.delivery.CONFIG, package.delivery.GOLDEN)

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

    def test_approvals_bind_authority_review_both_verdicts_and_files(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            review = root / "review.md"
            decision = root / "decision.txt"
            html = root / "index.html"
            for path in [review, decision, html]:
                path.write_text("fixture", encoding="utf-8")
            gate = {"sourceCommit": "a" * 40}
            index = root / "evidence-index.json"
            picture = root / "fixture.png"
            picture.write_bytes(b"picture")
            # V1.1.5's packet lists its signed files, the review page included (T-043; was V1.1.4's before/after pairs).
            index.write_text(json.dumps(dict(schema="v115-cp1-review-1", issues=[],
                files={evidence.digest(picture): {"asset": picture.name}, evidence.digest(html): {"asset": html.name}})), "utf-8")
            cp = dict(status="approved", authority="user", at="2026-12-01", decision=evidence.ref(root, decision),
                      reviewPack=evidence.ref(root, html), evidenceIndex=evidence.ref(root, index))
            final = dict(reviewer="Independent", implementers=["Author"], independent=True, readOnly=True,
                         sourceCommit=gate["sourceCommit"], specification="passed", productionQuality="passed",
                         report=evidence.ref(root, review))
            data = dict(version="p1.1.5", cp1=cp, independentReview=final)
            path = root / "approvals.json"
            def verify():
                path.write_text(json.dumps(data), encoding="utf-8")
                return evidence.approvals(root, path, gate, review)
            self.assertEqual(verify(), evidence.ref(root, path))
            for section, key, bad in [(cp,"authority","implementer"), (cp,"status","pending"),
                    (final,"reviewer","author"), (final,"readOnly",False), (final,"specification","failed"),
                    (final,"productionQuality","pending"), (final,"sourceCommit","b"*40)]:
                saved = section[key]
                section[key] = bad
                with self.subTest(key=key), self.assertRaises(ValueError):
                    verify()
                section[key] = saved
            decision.write_text("different", encoding="utf-8")
            with self.assertRaises(ValueError):
                verify()
            decision.write_text("fixture", encoding="utf-8")
            picture.write_bytes(b"missing original")
            with self.assertRaisesRegex(ValueError, "CP1 image"):
                verify()
            picture.write_bytes(b"picture")
            self.assertEqual(verify(), evidence.ref(root, path))
            for files in ({evidence.digest(picture): {"asset": picture.name}}, {}):
                with self.subTest(files=files):
                    index.write_text(json.dumps(dict(schema="v115-cp1-review-1", issues=[], files=files)), "utf-8")
                    cp["evidenceIndex"] = evidence.ref(root, index)
                    with self.assertRaisesRegex(ValueError, "CP1 packet is incomplete"):
                        verify()

    def test_signed_resolution_findings_require_all_frozen_reports(self):
        from tools.v114_resolution import THEMES
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            def write(name, content):
                file = root / name
                file.parent.mkdir(parents=True, exist_ok=True)
                file.write_text(json.dumps(content), "utf-8")
                return evidence.ref(root, file)
            path = "artifacts/cache/v115/resolution/after/cp1-v3/report.json"
            issue = path + " 的样例巡检仍有未处理项"
            signed = dict(issues=[issue], resolution_runs={"sample": "cp1-v3"})
            old = dict(status="FINDINGS", integrity=[], complete_matrix=True,
                       findings=["1280x720/01-new-run/RES02 ink", "1600x900/02-stage-select/RES06 edge"])
            follow = dict(sampleReport=write(path, old), sourceCommit="frozen")
            reports = {t: write(t + ".json", dict(status="PASS", theme=t, complete_matrix=True,
                       sampling_policy="freeze", integrity=[], findings=[], pending_content=[])) for t in THEMES}
            matrix = write("matrices.json", dict(schema="v114-theme-matrices-1", reports=reports))
            follow["matrix"] = matrix
            gate = dict(sourceCommit="frozen", matrix=matrix, files=[matrix, *reports.values()])
            evidence.verify_cp1_followup(root, signed, follow, gate)
            for change in ({"issues": [issue, "missing screenshot"]}, {"issues": ["different"]}):
                with self.assertRaises(ValueError):
                    evidence.verify_cp1_followup(root, {**signed, **change}, follow, gate)
            with self.assertRaises(ValueError):
                evidence.verify_cp1_followup(root, signed, follow, {**gate, "files": [matrix]})
            with self.assertRaises(ValueError):
                evidence.verify_cp1_followup(root, signed, None, gate)
            with self.assertRaises(ValueError):
                evidence.verify_cp1_followup(root, signed, {**follow, "sourceCommit": "older"}, gate)
            old["findings"].append("1280x720/03-play-ready/RES04 pointer missed")
            with self.assertRaises(ValueError):
                evidence.verify_cp1_followup(root, signed, {**follow, "sampleReport": write(path, old)}, gate)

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
                          measurements=dict.fromkeys(sizes, {}), resolved={})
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
                        ("branch","--show-current"): "codex/v1.1.5", ("rev-parse","HEAD"): "a"*40}[args]
            with patch.object(publish, "git", git), self.assertRaises(FileNotFoundError):
                (root / publish.NOTES).parent.mkdir(parents=True)
                (root / publish.NOTES).write_text("Fixture release notes", encoding="utf-8")
                publish.plan_release(root)
            with patch.object(publish, "git", side_effect=AssertionError("missing notes must fail first")):
                (root / publish.NOTES).unlink()
                with self.assertRaises(FileNotFoundError):
                    publish.plan_release(root)
