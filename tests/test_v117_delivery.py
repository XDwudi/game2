"""Identity, evidence and gate of p1.1.7. Unity reports are synthetic here; the content checks run on the project files that shipped."""
import copy
import io
import json
import subprocess
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

from tools import package_v116, package_v117 as package
from tools import publish_v117_release as publish
from tools import replay_v117 as replay
from tools import v116_delivery, v116_release_evidence
from tools import v117_delivery as delivery
from tools import v117_release_evidence as evidence
from tools.quality_check import CheckError

ROOT = package.ROOT
# V1.1.8 (docs/specs/v118/TEST_CHANGES.md): the project files carry the identity and the texts of p1.1.8 now. What the V1.1.7
# tools are compared with is the project they shipped, read from that commit; the assertions are unchanged.
SHIPPED = "5ed382d3ca4c33901af4f5131d199c58a4a31d6c"  # p1.1.7-rc.1


def write(root, name, data):
    path = root / name
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, (dict, list)):
        data = json.dumps(data).encode()
    path.write_bytes(data)
    return path


def git(root, *args):
    return subprocess.run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "-c", "core.autocrlf=false",
                           "-c", "commit.gpgsign=false", *args], cwd=root, check=True, capture_output=True, text=True).stdout


class Version117Tests(unittest.TestCase):
    def test_tools_share_one_version_and_release_target(self):
        self.assertIs(replay.pack, package)
        self.assertIs(publish.pack, package)
        self.assertIs(package.delivery, delivery)
        self.assertEqual(("p1.1.7", "art1.1.7", 13), (package.VERSION, delivery.ART_VERSION, delivery.SAVE_SCHEMA))
        self.assertEqual(("codex/v1.1.7", "p1.1.7-rc.1"), (publish.BRANCH, publish.TAG))
        self.assertIn("v1.1.7", publish.TITLE)
        self.assertEqual(["GoldenScoresV117.json", "GoldenFunctionsV117.json"],
                         [Path(p).name for p in (delivery.GOLDEN, delivery.GOLDEN_FUNCTIONS)])
        self.assertEqual("evidence/v117/unity/build-gate.json", package.GATE)
        self.assertEqual("docs/PLAYER_README_V117.txt", package.README)
        self.assertEqual("docs/specs/v117/RELEASE_NOTES.md", publish.NOTES)

    def test_editor_code_and_project_settings_carry_the_same_identity(self):
        def shipped(name):
            return subprocess.check_output(["git", "show", SHIPPED + ":DicePrototype/" + name], cwd=ROOT).decode("utf-8-sig")

        native = shipped("Assets/Game/Editor/PrototypeBuild.cs")
        for required in ('ReleaseVersion="p1.1.7"', "Builds/v117/Windows", "Builds/v117/macOS", "evidence/v117/unity/", delivery.GATE_SCHEMA,
                         package.BUILD_SCHEMA, "GoldenScoresV117.json", "GoldenFunctionsV117.json", "identity.saveSchemaVersion!=13"):
            self.assertIn(required, native)
        self.assertNotIn("v116", native)
        self.assertIn("bundleVersion: 1.1.7\n", shipped("ProjectSettings/ProjectSettings.asset"))
        self.assertIn('ArtVersion="art1.1.7"', shipped("Assets/Game/UI/GameApp.Art07.cs"))
        for name in ("V072BatchTests.cs", "TestEvidence.cs"):
            script = shipped("Assets/Game/Editor/" + name)
            self.assertIn(delivery.UNITY_EVIDENCE, script)
            self.assertNotIn("evidence/v116/unity", script)

    def test_the_tools_of_the_previous_version_still_name_that_version(self):
        self.assertEqual(("p1.1.6", "art1.1.6"), (package_v116.VERSION, v116_delivery.ART_VERSION))
        self.assertEqual("evidence/v116/unity/build-gate.json", package_v116.GATE)
        self.assertEqual("docs/specs/v116/", v116_release_evidence.CP1_FOLDER)


# V1.2 (docs/specs/v12/TEST_CHANGES.md T-224): the live configuration is p1.2.0; these checks start from the one that shipped.
def shipped_config():
    return json.loads(subprocess.check_output(["git", "show", f"{SHIPPED}:{delivery.CONFIG}"], cwd=ROOT).decode("utf-8-sig"))


class Content117Tests(unittest.TestCase):
    def check(self, config=None, golden=None, functions=None, audits=()):
        with tempfile.TemporaryDirectory() as directory, patch.object(evidence, "AUDITS", audits):
            root = Path(directory)
            for name, value in ((delivery.CONFIG, config), (delivery.GOLDEN, golden), (delivery.GOLDEN_FUNCTIONS, functions)):
                write(root, name, value or (shipped_config() if name == delivery.CONFIG else evidence.load(ROOT / name)))
            evidence.check_content(root, delivery.CONFIG, delivery.GOLDEN, delivery.GOLDEN_FUNCTIONS)

    def test_the_project_content_passes_with_all_three_audits(self):
        self.assertEqual([("v117_config.py", "--check"), ("v116_diamond_text.py", "--check"), ("v117_golden.py", "check")], list(evidence.AUDITS))
        shipped = subprocess.check_output(["git", "archive", "--format=zip", SHIPPED, "tools", "docs/specs", "DicePrototype/Assets/Game/Data",
                                           "DicePrototype/Assets/Resources/Data", "evidence/v116/rules", delivery.GOLDEN, delivery.GOLDEN_FUNCTIONS], cwd=ROOT)
        with tempfile.TemporaryDirectory() as directory:
            zipfile.ZipFile(io.BytesIO(shipped)).extractall(directory)
            evidence.check_content(Path(directory), delivery.CONFIG, delivery.GOLDEN, delivery.GOLDEN_FUNCTIONS)

    def test_a_failed_audit_blocks(self):
        with self.assertRaisesRegex(ValueError, "missing_tool.py audit failed"):
            self.check(audits=(("missing_tool.py", "--check"),))

    def test_wrong_version_schema_sets_traits_dice_or_samples_are_refused(self):
        original = shipped_config()

        def changed(change):
            config = copy.deepcopy(original)
            change(config)
            return config

        for message, change in (
                ("save schema 13", lambda c: c.update(configVersion="p1.1.6")),
                ("save schema 13", lambda c: c.update(saveSchemaVersion=12)),
                ("save schema 13", lambda c: c["controllers"].pop()),
                ("seven starting sets", lambda c: c["startingSets"].pop(1)),
                ("seven starting sets", lambda c: c["startingSets"].reverse()),
                ("seven starting sets", lambda c: c["startingSets"][1].update(traitControllerId="C01")),
                ("seven starting sets", lambda c: c["startingSets"][0].update(traitControllerId="C25")),
                ("seven starting sets", lambda c: c["dieKinds"].pop()),
                ("seven starting sets", lambda c: c["lootKinds"].pop()),
                ("eight-sided set", lambda c: c["startingSets"][6].update(dice=c["startingSets"][0]["dice"]))):
            with self.subTest(message=message), self.assertRaisesRegex(ValueError, message):
                self.check(changed(change))
        # The card slots are being calibrated: any number of them passes here.
        self.check(changed(lambda c: c["startingSets"][3].update(initialControllerSlots=4, maxOrdinaryControllerSlots=6)))
        golden, functions = evidence.load(ROOT / delivery.GOLDEN), evidence.load(ROOT / delivery.GOLDEN_FUNCTIONS)
        for name, value in (("golden", dict(golden, configVersion="p1.1.6")), ("golden", dict(golden, cases=golden["cases"][1:])),
                            ("functions", dict(functions, schema="v117-golden-1")), ("functions", dict(functions, counts={}))):
            with self.subTest(name=name), self.assertRaisesRegex(ValueError, "both V1.1.7 golden files"):
                self.check(**{name: value})
        self.assertEqual(["d6", "d8"], [evidence.die_kind([""] * n) for n in (6, 8)])
        with self.assertRaisesRegex(ValueError, "7 faces"):
            evidence.die_kind([""] * 7)


class Approval117Tests(unittest.TestCase):
    def setUp(self):
        self.cp = {"status": "approved", "authority": "user", "at": "2026-12-26", "quote": "都行",
                   "decision": {"path": evidence.CP1_STATE, "row": evidence.cp1_row(ROOT)},
                   "reviewPack": {"path": evidence.CP1_PAGE, "sha256": evidence.cp1_page_digest(ROOT)}}

    def test_the_recorded_decision_and_the_page_the_user_saw_are_required(self):
        evidence.verify_cp1(ROOT, self.cp)
        for message, change in (
                ("recorded approval", {"authority": "agent"}), ("recorded approval", {"status": "pending"}),
                ("changed evidence", {"reviewPack": dict(self.cp["reviewPack"], sha256="0" * 64)}),
                ("Missing CP1 page", {"reviewPack": evidence.ref(ROOT, ROOT / evidence.CP1_STATE)}),
                ("not the CP1 row", {"decision": dict(self.cp["decision"], row="| CP1 | approved |")}),
                ("not the CP1 row", {"decision": dict(self.cp["decision"], path="docs/notes.md")}),
                ("date and words", {"quote": "很好"}), ("date and words", {"quote": ""}), ("date and words", {"at": "2026-12-25"})):
            with self.subTest(message=message, change=change), self.assertRaisesRegex(ValueError, message):
                evidence.verify_cp1(ROOT, {**self.cp, **change})
        with patch.object(evidence, "cp1_page_digest", return_value="0" * 64), self.assertRaisesRegex(ValueError, "the user looked at"):
            evidence.verify_cp1(ROOT, self.cp)

    def test_a_state_table_without_one_cp1_row_is_refused(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            for text in ("", (self.cp["decision"]["row"] + "\n") * 2):
                write(root, evidence.CP1_STATE, text.encode("utf-8"))
                with self.assertRaisesRegex(ValueError, "one CP1 row"):
                    evidence.cp1_row(root)

    def test_reviewer_must_be_independent_and_pass_both_verdicts_on_the_frozen_commit(self):
        with tempfile.TemporaryDirectory() as directory, patch.object(evidence, "verify_cp1") as cp1:
            root = Path(directory)
            report = "- 冻结提交：`" + "a" * 40 + "`\n- **规格符合性：通过。**\n2. 制作质量：通过\n上一轮看的是 " + "b" * 40 + "\n"
            review = write(root, "review.md", report.encode("utf-8"))
            gate = {"sourceCommit": "a" * 40}
            row = {"reviewer": "Reviewer", "implementers": ["Author"], "independent": True, "readOnly": True, "sourceCommit": gate["sourceCommit"],
                   "specification": "passed", "productionQuality": "passed", "report": evidence.ref(root, review)}

            def verify(record, version="p1.1.7"):
                path = write(root, "approvals.json", {"version": version, "cp1": {}, "independentReview": record})
                return evidence.approvals(root, path, gate, review)

            self.assertEqual("approvals.json", verify(row)["path"])
            cp1.assert_called_once()
            for change in ({"reviewer": " AUTHOR "}, {"reviewer": ""}, {"implementers": []}, {"independent": False}, {"independent": None},
                           {"readOnly": False}, {"sourceCommit": "b" * 40}, {"specification": "defects"}, {"specification": ""},
                           {"productionQuality": "defects"}, {"report": {**row["report"], "sha256": "0" * 64}}):
                with self.subTest(change=change), self.assertRaisesRegex(ValueError, "Independent read-only review"):
                    verify({**row, **change})
            with self.assertRaisesRegex(ValueError, "Wrong release version"):
                verify(row, "p1.1.6")
            # The row says "passed" each time; the report does not.
            commit = "does not name the frozen commit"
            for text, message in ((report.replace("a" * 40, "b" * 40), commit), (report.replace("a" * 40, "a" * 9), commit),
                                  (report.replace("冻结提交：", "没有看过 "), commit), (report + "冻结提交：" + "b" * 40 + "\n", commit),
                                  (report.replace("符合性：通过", "符合性：有缺陷"), "规格符合性 is 有缺陷"), (report.replace("制作质量：通过", "制作质量良好"), "制作质量 is not stated"),
                                  (report.replace("制作质量：通过", "制作质量：通过的前提是先修三处"), "制作质量 is 通过的前提是先修三处"),
                                  (report + "制作质量：未完成\n", "制作质量 is 通过、未完成"), (report + "3. 规格符合性：未通过\n", "规格符合性 is 通过、未通过"),
                                  (report + "| 制作质量 | 有缺陷 |\n", "another line says that 制作质量 did not pass"),
                                  ("```\n" + report + "```\n", commit), ("```\n" + report, commit), ("<!--\n" + report + "-->\n", commit),
                                  ("> " + report.replace("\n", "\n> "), commit), ("", commit)):
                write(root, "review.md", text.encode("utf-8") or b" ")
                with self.subTest(message=message), self.assertRaisesRegex(ValueError, message):
                    verify({**row, "report": evidence.ref(root, review)})

    def test_the_report_of_the_first_round_cannot_be_signed_off(self):
        text = (ROOT / "docs/specs/v117/Q1_REVIEW.md").read_text(encoding="utf-8-sig")
        self.assertTrue(evidence.review_problems(text, "a" * 40))

    def test_the_template_fills_in_references_and_no_verdict(self):
        review = ROOT / "docs/specs/v117/A2_NOTES.md"  # Any tracked file: only its reference is taken.
        gate = {"sourceCommit": "a" * 40}
        value = evidence.approvals_template(ROOT, gate, review)
        self.assertEqual(self.cp["decision"], value["cp1"]["decision"])
        self.assertEqual(self.cp["reviewPack"], value["cp1"]["reviewPack"])
        self.assertEqual("", value["independentReview"]["sourceCommit"])
        with self.assertRaisesRegex(ValueError, "recorded approval"):
            evidence.verify_cp1(ROOT, value["cp1"])
        with tempfile.TemporaryDirectory() as directory, patch.object(evidence, "verify_cp1"):
            path = write(Path(directory), "approvals.json", value)
            with self.assertRaisesRegex(ValueError, "Independent read-only review"):
                evidence.approvals(ROOT, path, gate, review)


class Gate117Tests(unittest.TestCase):
    """The gate of a small repository in which everything is there, and the refusal of each thing that is not."""

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        config = {"configVersion": "p1.1.7", "saveSchemaVersion": 13}
        write(self.root, delivery.CONFIG, config)
        write(self.root, delivery.GOLDEN, b"scores")
        write(self.root, delivery.GOLDEN_FUNCTIONS, b"functions")
        write(self.root, "DicePrototype/Packages/manifest.json", b"{}")
        write(self.root, "DicePrototype/ProjectSettings/ProjectSettings.asset", b"bundleVersion: 1.1.7\n")
        for name in delivery.ASSEMBLIES:
            write(self.root, f"DicePrototype/Assets/Game/{name}.cs", b"// " + name.encode())
        write(self.root, ".gitignore", b"BuildIdentity.json\nLibrary/\nevidence/\n")
        git(self.root, "init", "-q", "-b", "codex/v1.1.7")
        git(self.root, "add", ".")
        git(self.root, "commit", "-q", "-m", "Fixture")
        self.enterContext(patch.object(evidence, "check_content"))
        self.texts = self.enterContext(patch.object(delivery.texts, "check"))
        self.matrix = self.enterContext(patch.object(evidence, "verify_theme_matrices",
                                                     side_effect=lambda root, path, *_: [evidence.ref(root, path)]))
        self.head = git(self.root, "rev-parse", "HEAD").strip()
        delivery.identity(self.root)
        self.assemblies = []
        for i, name in enumerate(sorted(delivery.ASSEMBLIES), 1):
            hashes = {key: delivery.sha(write(self.root, f"{delivery.SCRIPT_ASSEMBLIES}/{name}.{suffix}", f"{name}.{suffix}".encode()))
                      for suffix, key in (("dll", "dllSha256"), ("pdb", "pdbSha256"))}
            self.assemblies.append({"name": name, "mvid": f"00000000-0000-0000-0000-{i:012x}", **hashes, "projectDocuments": 1, "pdbMatchesDll": True})
        self.pdb = {"mismatches": 0, "assemblies": self.assemblies, "documents": [
            {"source": f"Assets/Game/{a['name']}.cs", "assembly": a["name"], "matches": True,
             "expectedChecksum": delivery.sha(self.root / f"DicePrototype/Assets/Game/{a['name']}.cs")} for a in self.assemblies]}
        self.measured = [{key: a[key] for key in ("name", "mvid", "dllSha256")} for a in self.assemblies]
        self.write_runs()

    def write_runs(self, **resolutions):
        write(self.root, "evidence/pdb.json", self.pdb)
        write(self.root, "evidence/matrix.json", {})
        snapshot = {"assemblies": self.measured, "files": delivery.bound_sources(self.root)}
        for mode, resolution in (("EditMode", None), ("PlayMode", "1920x1080"), ("PlayMode", "1280x720")):
            count = delivery.HISTORICAL_MINIMUM[mode]
            names = [f"Fixture.{mode}{i}" for i in range(count - 1)] + [delivery.RESOLUTION_CASE if resolution else "Fixture.Last"]
            attrs = {"testcasecount": str(count), "total": str(count), "passed": str(count), "failed": "0", "skipped": "0",
                     "inconclusive": "0", "result": "Passed"}
            run = ET.Element("test-run", attrs)
            suite = ET.SubElement(run, "test-suite", attrs)
            ET.SubElement(ET.SubElement(suite, "properties"), "property", name="platform", value=mode)
            for name in names:
                case = ET.SubElement(suite, "test-case", fullname=name, result="Passed")
                if name == delivery.RESOLUTION_CASE:
                    size = resolutions.get("size", resolution)
                    ET.SubElement(case, "output").text = f"Card text measured at {size} using the standard text scale."
            write(self.root, delivery.discovery(mode), {"mode": mode, "unity": delivery.UNITY, "names": names, "assemblies": self.measured})
            report = write(self.root, f"evidence/{resolution or 'edit'}.xml", ET.tostring(run))
            write(self.root, f"evidence/{resolution or 'edit'}.binding.json",
                  {"schema": "v07-test-binding-1", "report": evidence.ref(self.root, report), "started": snapshot, "finished": snapshot})
        runs = {}
        for kind in (*evidence.HOST_PROJECTS, "python"):
            log = b"Ran 1 test in 0.01s\n\nOK\n" if kind == "python" else b"TOTAL 1 PASSED 1 FAILED 0\n"
            runs[kind] = {"log": evidence.ref(self.root, write(self.root, f"evidence/hosts/{kind}.log", log)), "passed": 1}
            if kind != "python":
                results = write(self.root, f"evidence/hosts/{kind}.json", {"passed": 1, "failed": 0, "results": [{"result": "Passed"}]})
                runs[kind]["results"] = evidence.ref(self.root, results)
        self.hosts = {"sourceCommit": self.head, "runs": runs}
        write(self.root, "evidence/hosts/hosts.json", self.hosts)

    def gate(self, **changes):
        args = {"edit": "evidence/edit.xml", "play_1080": "evidence/1920x1080.xml", "play_720": "evidence/1280x720.xml", "pdb": "evidence/pdb.json",
                "hosts": "evidence/hosts/hosts.json", "matrix": "evidence/matrix.json", "expect_edit_count": delivery.HISTORICAL_MINIMUM["EditMode"],
                "expect_play_count": delivery.HISTORICAL_MINIMUM["PlayMode"], **changes}
        return delivery.gate(SimpleNamespace(**args), self.root)

    def refuse(self, message, **changes):
        with self.assertRaisesRegex(ValueError, message):
            self.gate(**changes)
        self.assertFalse((self.root / delivery.GATE).exists())

    def test_complete_evidence_makes_a_gate_that_binds_both_golden_files(self):
        gate = self.gate()
        self.assertEqual(gate, delivery.read_json(self.root / delivery.GATE))
        files = {f["path"]: f["sha256"] for f in gate["files"]}
        identity = gate["identity"]
        self.assertEqual((delivery.GATE_SCHEMA, self.head, 797, 30), (gate["schema"], gate["sourceCommit"], gate["editModePassed"], gate["playModePassed"]))
        for path, key in ((delivery.CONFIG, "contentConfigSha256"), (delivery.GOLDEN, "goldenCaseSetSha256"),
                          (delivery.GOLDEN_FUNCTIONS, "goldenFunctionSetSha256")):
            self.assertEqual(files[path], identity[key])
        for path in (delivery.IDENTITY, "evidence/edit.xml", "evidence/1280x720.binding.json", "evidence/hosts/python.log", "evidence/matrix.json"):
            self.assertIn(path, files)

    def test_a_wrong_version_or_a_stale_identity_is_refused(self):
        path = self.root / delivery.IDENTITY
        good = delivery.read_json(path)
        for change in ({"releaseVersion": "p1.1.6"}, {"contentConfigVersion": "p1.1.6"}, {"artVersion": "art1.1.6"}, {"saveSchemaVersion": 12},
                       {"goldenFunctionSetSha256": None}, {"unityEditorVersion": "6000.6.6f1"}):
            evidence.write_json(path, {**good, **change})
            with self.subTest(change=change):
                self.refuse("Expected a frozen p1.1.7")
        for change, message in (({"sourceCommit": "0" * 40}, "stale"), ({"contentConfigSha256": "0" * 64}, "current config/cases"),
                                ({"goldenFunctionSetSha256": "0" * 64}, "current config/cases")):
            evidence.write_json(path, {**good, **change})
            with self.subTest(change=change):
                self.refuse(message)

    def test_a_config_of_another_version_gets_no_identity(self):
        write(self.root, delivery.CONFIG, {"configVersion": "p1.1.6", "saveSchemaVersion": 12})
        with self.assertRaisesRegex(ValueError, "Commit all project sources"):
            delivery.identity(self.root)
        git(self.root, "commit", "-q", "-am", "Old configuration")
        with self.assertRaisesRegex(ValueError, "Expected a frozen p1.1.7"):
            delivery.identity(self.root)

    def test_open_or_outdated_player_texts_give_no_identity(self):
        (self.root / delivery.IDENTITY).unlink()
        self.texts.side_effect = ValueError("player texts differ")
        with self.assertRaisesRegex(ValueError, "player texts differ"):
            delivery.identity(self.root)
        self.assertFalse((self.root / delivery.IDENTITY).exists())

    def test_local_changes_hidden_from_git_status_are_found(self):
        settings = "DicePrototype/ProjectSettings/ProjectSettings.asset"
        for flag in ("--skip-worktree", "--assume-unchanged"):
            git(self.root, "update-index", flag, settings)
            delivery.identity(self.root)
            write(self.root, settings, b"bundleVersion: 1.1.7\nproductName: local\n")
            self.assertEqual("", git(self.root, "status", "--porcelain", "--", *delivery.SCOPES))
            with self.subTest(flag=flag), self.assertRaisesRegex(ValueError, "hide local changes of " + settings):
                delivery.identity(self.root)
            write(self.root, settings, b"bundleVersion: 1.1.7\n")
            git(self.root, "update-index", "--no-skip-worktree", "--no-assume-unchanged", settings)

    def test_missing_failed_or_mismatched_test_runs_are_refused(self):
        self.refuse("count mismatch", expect_edit_count=798)
        self.refuse("did not run at 1280x720", play_720="evidence/1920x1080.xml")
        self.refuse("outside repository", edit="../edit.xml")
        with self.assertRaisesRegex(CheckError, "missing regular file"):
            self.gate(edit="evidence/none.xml")
        self.write_runs(size="1600x900")
        self.refuse("GameView dimensions")
        self.write_runs()
        inventory = delivery.read_json(self.root / delivery.discovery("EditMode"))
        write(self.root, delivery.discovery("EditMode"), {**inventory, "names": ["Fixture.Other", *inventory["names"][1:]]})
        self.refuse("complete discovered inventory")
        write(self.root, delivery.discovery("EditMode"), {**inventory, "assemblies": inventory["assemblies"][1:]})
        self.refuse("assemblies differ")

    def test_sources_changed_after_the_tests_are_refused(self):
        path = self.root / "evidence/edit.binding.json"
        good = delivery.read_json(path)
        old = [dict(f, sha256="0" * 64) if f["path"] == delivery.GOLDEN_FUNCTIONS else f for f in good["finished"]["files"]]
        write(self.root, "evidence/edit.binding.json", {**good, "finished": {**good["finished"], "files": old}})
        self.refuse("source snapshot differs")
        write(self.root, "evidence/edit.binding.json", {**good, "report": {**good["report"], "sha256": "0" * 64}})
        self.refuse("runtime binding")
        write(self.root, "evidence/edit.binding.json", good)
        write(self.root, "DicePrototype/Assets/Game/DiceCraft.Core.cs", b"// changed")
        self.refuse("Current source differs from compiled PDB")

    def test_an_incomplete_pdb_audit_is_refused(self):
        complete = copy.deepcopy(self.pdb)
        for message, change in (("missing or failed", lambda p: p.update(mismatches=1)), ("missing or failed", lambda p: p["assemblies"].pop()),
                                ("no project source", lambda p: p.update(documents=[])), ("Incomplete PDB", lambda p: p["documents"].pop()),
                                ("Recompiled", lambda p: p["assemblies"][0].update(dllSha256="0" * 64)),
                                ("does not match assembly", lambda p: p["assemblies"][0].update(pdbMatchesDll=False)),
                                ("Invalid or duplicate", lambda p: p["documents"].append(p["documents"][0]))):
            proof = copy.deepcopy(complete)
            change(proof)
            write(self.root, "evidence/pdb.json", proof)
            with self.subTest(message=message):
                self.refuse(message)

    def test_hosts_of_another_commit_and_a_refused_matrix_block(self):
        write(self.root, "evidence/hosts/hosts.json", {**self.hosts, "sourceCommit": "0" * 40})
        self.refuse("host evidence")
        write(self.root, "evidence/hosts/hosts.json", self.hosts)
        self.matrix.side_effect = ValueError("incomplete matrix")
        self.refuse("incomplete matrix")
        self.assertEqual((self.head, delivery.sha(self.root / delivery.CONFIG)), self.matrix.call_args.args[2:4])


class CommandLine117Tests(unittest.TestCase):
    def test_release_ends_if_the_unity_gate_or_the_notes_are_absent(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)

            def fake(_root, *args):
                return {("remote", "get-url", "origin"): publish.previous.REMOTE, ("branch", "--show-current"): publish.BRANCH,
                        ("rev-parse", "HEAD"): "a" * 40}[args]

            with patch.object(publish, "git", side_effect=AssertionError("missing notes must fail first")), self.assertRaises(FileNotFoundError):
                publish.plan_release(root)
            write(root, publish.NOTES, b"Fixture release notes")
            write(root, package.README, b"Fixture guide")
            with patch.object(publish, "git", fake), self.assertRaises(FileNotFoundError):
                publish.plan_release(root)

    def test_execute_needs_the_fingerprint_of_a_dry_run(self):
        with patch("sys.argv", ["publish", "--execute"]), patch.object(publish, "plan_release", side_effect=AssertionError("must stop before")), \
                patch("sys.stderr"), self.assertRaises(SystemExit):
            publish.main()

    def test_release_tools_exist_and_are_listed_once(self):
        self.assertEqual(len(set(publish.RELEASE_TOOLS)), len(publish.RELEASE_TOOLS))
        for name in publish.RELEASE_TOOLS:
            self.assertTrue((ROOT / name).is_file(), name)
        # Every tool module that a check of this release imports is in the list, so a change after the freeze is noticed.
        listed = {name for name in publish.RELEASE_TOOLS if name.endswith(".py")}
        pending, seen = list(listed), set()
        while pending:
            name = pending.pop()
            if name in seen:
                continue
            seen.add(name)
            for module in imported_modules(ROOT / name):
                pending.append(module)
        self.assertEqual(set(), seen - listed)


def imported_modules(path):
    import ast
    folder, found = path.parent, set()
    for node in ast.walk(ast.parse(path.read_text("utf-8-sig"))):
        names = []
        if isinstance(node, ast.Import):
            names = [a.name for a in node.names]
        elif isinstance(node, ast.ImportFrom):
            names = [node.module] if node.module else []
            names += [((node.module + ".") if node.module else "") + a.name for a in node.names]
        for name in names:
            candidate = folder / (name.replace(".", "/") + ".py")
            if candidate.is_file():
                found.add(candidate.relative_to(ROOT).as_posix())
    return found


if __name__ == "__main__":
    unittest.main()
