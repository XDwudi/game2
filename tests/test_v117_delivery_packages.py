"""Packaging and release plan of p1.1.7 on synthetic builds. Nothing here reads a real player, starts one or uses the network."""
import hashlib
import io
import json
import plistlib
import struct
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
from contextlib import redirect_stdout
from pathlib import Path
from unittest.mock import Mock, call, patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
import test_v116_delivery_packages as earlier  # noqa: E402  (its fixtures for fonts, illustrations and signatures)

from tools import package_v117 as pack  # noqa: E402
from tools import publish_v117_release as publish  # noqa: E402
from tools import replay_v117 as replay  # noqa: E402

write = earlier.write
evidence = pack.delivery.evidence
D8_FILES = (pack.D8_MODEL, pack.D8_BODY, pack.D8_NUMERALS, pack.D8_SHADER)
ARCHIVES = {platform: f"{pack.TOP}-{row[-1]}.zip" for platform, row in pack.TARGET.items()}


def fixture_d8(root):
    """The real model with its real GUIDs; the meshes and the shader need no real bytes."""
    packed = set()
    for path in D8_FILES:
        source = pack.ROOT / "DicePrototype" / path
        write(root, "DicePrototype/" + path, source.read_bytes() if path == pack.D8_MODEL else b"fixture source")
        write(root, "DicePrototype/" + path + ".meta", Path(str(source) + ".meta").read_bytes())
        packed.add((path, pack.asset_guid(source)))
    return packed


def fixture_data(root):
    write(root, pack.delivery.CONFIG, {"configVersion": pack.VERSION, "saveSchemaVersion": pack.delivery.SAVE_SCHEMA, "handDefinitions": [{"id": "pair"}],
                                       "colorDefinitions": [{"id": "all_red"}], "enchantments": [{"id": "none"}]})
    for name in ("P0Config.json", "GoldenScoresV117.json", "GoldenFunctionsV117.json", "GoldenScoresV116.json", "GoldenScoresV072.csv"):
        path = pack.delivery.DATA + "/" + name
        if name != "P0Config.json":
            write(root, path, ("Fixture of " + name).encode())
        write(root, path + ".meta", ("guid: " + hashlib.md5(name.encode()).hexdigest() + "\n").encode())
    return {(pack.delivery.CONFIG.removeprefix("DicePrototype/"), hashlib.md5(b"P0Config.json").hexdigest())}


def fixture_project(root):
    manifest, packed = earlier.fixture_fonts(root)
    art, d8 = earlier.fixture_release_art(root), fixture_d8(root)
    write(root, pack.README, "玩家说明".encode("utf-8"))
    return manifest, art, d8, packed | art | d8 | fixture_data(root)


def fixture_gate(root, commit="a" * 40):
    delivery = pack.delivery
    assemblies = [dict(name=name, mvid=f"00000000-0000-0000-0000-{i:012x}", dllSha256=f"{i:064x}")
                  for i, name in enumerate(sorted(delivery.ASSEMBLIES), 1)]
    tests, files = [], []
    for mode, resolution in [("EditMode", None), *(("PlayMode", r) for r in delivery.RESOLUTIONS)]:
        count = delivery.HISTORICAL_MINIMUM[mode]
        attrs = {"testcasecount": str(count), "total": str(count), "passed": str(count), "failed": "0", "skipped": "0",
                 "inconclusive": "0", "result": "Passed"}
        xml = ET.Element("test-run", attrs)
        suite = ET.SubElement(xml, "test-suite", attrs)
        ET.SubElement(ET.SubElement(suite, "properties"), "property", name="platform", value=mode)
        names = [f"Fixture.{mode}{i}" for i in range(count)]
        if resolution:
            names[-1] = delivery.RESOLUTION_CASE
        for name in names:
            case = ET.SubElement(suite, "test-case", fullname=name, result="Passed")
            if name == delivery.RESOLUTION_CASE:
                ET.SubElement(case, "output").text = f"Card text measured at {resolution} using the standard text scale."
        if resolution != delivery.RESOLUTIONS[1]:
            files.append(evidence.ref(root, write(root, delivery.discovery(mode), dict(mode=mode, unity=delivery.UNITY, names=names,
                                                                                       assemblies=assemblies))))
        name = f"{delivery.UNITY_EVIDENCE}/{resolution or 'edit'}"
        report = evidence.ref(root, write(root, name + ".xml", ET.tostring(xml)))
        binding = evidence.ref(root, write(root, name + ".binding.json", {"report": report, "finished": {"assemblies": assemblies, "files": []}}))
        tests.append({"mode": mode, "resolution": resolution, "names": names, "passed": count, "report": report, "binding": binding})
        files += [report, binding]
    runs = {}
    for kind in (*evidence.HOST_PROJECTS, "python"):
        log = b"Ran 1 test in 0.01s\n\nOK\n" if kind == "python" else b"TOTAL 1 PASSED 1 FAILED 0\n"
        runs[kind] = {"log": evidence.ref(root, write(root, f"evidence/v117/hosts/{kind}.log", log)), "passed": 1}
        files.append(runs[kind]["log"])
        if kind != "python":
            runs[kind]["results"] = evidence.ref(root, write(root, f"evidence/v117/hosts/{kind}.json",
                                                             {"passed": 1, "failed": 0, "results": [{"result": "Passed"}]}))
            files.append(runs[kind]["results"])
    hosts = evidence.ref(root, write(root, "evidence/v117/hosts/hosts.json", dict(sourceCommit=commit, runs=runs)))
    matrix = evidence.ref(root, write(root, "evidence/v117/review/matrices.json", {}))
    pdb = evidence.ref(root, write(root, delivery.UNITY_EVIDENCE + "/pdb.json", {}))
    files += [hosts, matrix, pdb, *(evidence.ref(root, root / p) for p in (pack.MANIFEST, delivery.CONFIG, delivery.GOLDEN, delivery.GOLDEN_FUNCTIONS))]
    gate = {"schema": delivery.GATE_SCHEMA, "identity": delivery.build_identity(root, commit), "sourceCommit": commit,
            "expectedCounts": delivery.HISTORICAL_MINIMUM, "editModePassed": 797, "playModePassed": 30,
            "files": files, "tests": tests, "hosts": hosts, "matrix": matrix, "pdbAudit": pdb}
    write(root, pack.GATE, gate)
    return gate


def build(root, platform, packed, identity, bundle_version="1.1.7"):
    rel, target, native_target, profile, _ = pack.TARGET[platform]
    output = root / pack.BUILDS / rel
    if platform == "macos":
        write(output, "Contents/Info.plist", plistlib.dumps({"CFBundleExecutable": "DiceCraft P0", "CFBundleIdentifier": "test.app",
                                                             "CFBundleShortVersionString": bundle_version}))
        write(output, "Contents/Resources/Data/data.unity3d", b"test data")
        earlier.fixture_sign(output, None)
        files = sorted(p for p in output.rglob("*") if p.is_file())
    else:
        exe = bytearray(70)
        exe[:2] = b"MZ"
        struct.pack_into("<I", exe, 60, 64)
        exe[64:] = b"PE\0\0\x64\x86"
        files = [write(output.parent, output.name, exe), write(output.parent, "DicePrototype_Data/data.unity3d", b"test data")]
    guid = "a" * 32
    report = {"schema": pack.BUILD_SCHEMA, "buildGuid": guid, "result": "Succeeded", "platform": target,
              "profile": f"Assets/Settings/BuildProfiles/{profile}.asset", "errors": 0, "output": str(output),
              "bytes": sum(p.stat().st_size for p in files), "identity": json.dumps(identity), "unity": pack.delivery.UNITY,
              "gateSha256": pack.delivery.sha(root / pack.GATE),
              "playerFiles": [{"path": p.relative_to(output.parent).as_posix(), "sha256": pack.delivery.sha(p)} for p in files]}
    data = {"buildGUID": guid, "buildResult": "1", "totalErrors": "0", "outputPath": str(output), "totalSize": str(report["bytes"]),
            "buildProfilePath": report["profile"], "platformName": native_target, "assets": set(packed),
            "packedBytesByAsset": {asset: 31 for asset in packed}, "files": {str(p): p.stat().st_size for p in files},
            "packedObjects": len(packed), "packedGroups": 1}
    native_file = f"{pack.delivery.UNITY_EVIDENCE}/test-{platform}.buildreport"
    report["nativeBuildReport"] = evidence.ref(root, write(root, native_file, b"test input for the mocked binary2text boundary"))
    return write(root, native_file + ".json", report), data, files


def with_assets(data, packed):
    return dict(data, assets=set(packed), packedBytesByAsset={asset: 31 for asset in packed})


def mock_resolution_matrix(case):
    case.enterContext(patch.object(evidence, "verify_theme_matrices", side_effect=lambda root, path, *_: [evidence.ref(root, path)]))


class Package117Tests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        self.manifest, self.art, self.d8, self.assets = fixture_project(self.root)
        mock_resolution_matrix(self)
        self.gate = fixture_gate(self.root)
        self.enterContext(patch.object(pack.subprocess, "run"))
        self.enterContext(patch.object(pack.mac_seal, "sign_bundle", side_effect=earlier.fixture_sign))

    def package(self, platform, report, data):
        with patch.object(pack, "read_native", return_value=data):
            return pack.package(self.root, platform, report, "mock")

    def refuse(self, message, platform, report, data, error=ValueError):
        with self.assertRaisesRegex(error, message):
            self.package(platform, report, data)

    def assert_nothing_written(self):
        self.assertFalse(list((self.root / "Releases").rglob("*.zip")))
        self.assertFalse(list((self.root / pack.PACKAGES).glob("*.json")))

    def test_both_platforms_are_packed_read_back_and_reproducible(self):
        for platform in pack.TARGET:
            with self.subTest(platform=platform):
                report, data, _ = build(self.root, platform, self.assets, self.gate["identity"])
                proof = self.package(platform, report, data)
                self.assertEqual((pack.PACKAGE_SCHEMA, ARCHIVES[platform]), (proof["schema"], proof["package"]))
                self.assertEqual(dict(self.art), proof["requiredArtPathGuids"])
                self.assertEqual(54, len(proof["requiredArtPathGuids"]))
                self.assertEqual(dict(self.d8), proof["requiredEightSidedPathGuids"])
                self.assertEqual(["GoldenFunctionsV117.json", "GoldenScoresV072.csv", "GoldenScoresV116.json", "GoldenScoresV117.json"],
                                 proof["excludedSampleFiles"])
                path = self.root / "Releases/p1.1.7" / ARCHIVES[platform]
                with zipfile.ZipFile(path) as archive:
                    names = archive.namelist()
                    self.assertEqual(proof["members"], len(names))
                    self.assertEqual("玩家说明", archive.read(pack.TOP + "/开始游玩.txt").decode("utf-8"))
                    for name in pack.REQUIRED_LICENSES | {"README.txt"}:
                        self.assertIn(f"{pack.TOP}/Licenses/{name}", names)
                    if platform == "macos":
                        info = archive.getinfo(f"{pack.TOP}/DicePrototype.app/Contents/MacOS/DiceCraft P0")
                        self.assertEqual(0o100755, info.external_attr >> 16)
                receipt = self.root / pack.PACKAGES / (path.name + ".json")
                receipt.unlink()  # Interrupted between the two files: the archive is built again and only the receipt is added.
                self.assertEqual(proof, self.package(platform, report, data))
                self.assertEqual(proof, pack.delivery.read_json(receipt))
                path.write_bytes(b"unrelated archive")
                self.refuse("Existing player archive differs", platform, report, data, FileExistsError)
                self.assertEqual(b"unrelated archive", path.read_bytes())

    def test_every_part_of_the_eight_sided_die_must_be_packed_under_its_path_and_guid(self):
        report, data, _ = build(self.root, "windows", self.assets, self.gate["identity"])
        for path, guid in sorted(self.d8):
            for wrong in (set(), {(path, "1" * 32)}, {("Assets/Moved.asset", guid)}):
                with self.subTest(path=path, wrong=wrong):
                    self.refuse("lacks the eight-sided die, path and GUID: " + path, "windows", report,
                                with_assets(data, self.assets - {(path, guid)} | wrong))
            empty = {**data["packedBytesByAsset"], (path, guid): 0}
            self.refuse("Zero packed bytes for the eight-sided die: " + path, "windows", report, dict(data, packedBytesByAsset=empty))
        # The model itself: another body, a missing numeral, a missing file.
        source = self.root / "DicePrototype" / pack.D8_MODEL
        original = source.read_text("utf-8")
        guids = dict(self.d8)
        for changed in (original.replace(guids[pack.D8_BODY], "2" * 32), original.replace(guids[pack.D8_NUMERALS], "3" * 32, 1)):
            source.write_text(changed, "utf-8", newline="\n")
            self.refuse("listed body and eight numerals", "windows", report, data)
        source.unlink()
        self.refuse("Missing eight-sided die source", "windows", report, data)
        self.assert_nothing_written()

    def test_the_list_of_parts_is_what_the_project_loads(self):
        packed = {(path, pack.asset_guid(pack.ROOT / "DicePrototype" / path)): 1 for path in D8_FILES}
        self.assertEqual({path: guid for path, guid in packed}, pack.required_d8_inventory(pack.ROOT, packed))
        code = next((pack.ROOT / "DicePrototype/Assets/Game").rglob("DieModel117.cs")).read_text("utf-8-sig")
        self.assertIn(f'ResourceName = "{Path(pack.D8_MODEL).stem}"', code)
        self.assertIn("Resources.Load<DieModel117>(ResourceName)", code)

    def test_no_sample_file_may_be_in_the_player(self):
        report, data, _ = build(self.root, "windows", self.assets, self.gate["identity"])
        for name in ("GoldenFunctionsV117.json", "GoldenScoresV117.json", "GoldenScoresV116.json", "GoldenScoresV072.csv"):
            guid = hashlib.md5(name.encode()).hexdigest()
            for asset in ((f"Assets/Game/Data/{name}", guid), ("Assets/Resources/renamed.json", guid), (f"Assets/Resources/{name}", "4" * 32)):
                with self.subTest(asset=asset):
                    self.refuse("contains a sample file: " + name, "windows", report, with_assets(data, self.assets | {asset}))
        self.assert_nothing_written()
        sample = self.root / pack.delivery.GOLDEN_FUNCTIONS
        for loose in ({"DicePrototype_Data/StreamingAssets/GoldenFunctionsV117.json": "0" * 64},
                      {"DicePrototype_Data/StreamingAssets/other.bin": pack.delivery.sha(sample)}):
            with self.subTest(loose=loose), self.assertRaisesRegex(ValueError, "contains a sample file"):
                pack.check_samples_excluded(self.root, self.assets, loose)
        sample.unlink()
        with self.assertRaisesRegex(ValueError, "must be there to be excluded"):
            pack.check_samples_excluded(self.root, self.assets, {})

    def test_a_build_of_another_version_or_with_other_golden_files_is_refused(self):
        path, data, _ = build(self.root, "windows", self.assets, self.gate["identity"])
        proof = pack.delivery.read_json(path)
        for change in ({"releaseVersion": "p1.1.6"}, {"contentConfigVersion": "p1.1.6"}, {"artVersion": "art1.1.6"}, {"saveSchemaVersion": 12}):
            identity = {**self.gate["identity"], **change}
            with self.subTest(change=change):
                with self.assertRaisesRegex(ValueError, "does not match the frozen p1.1.7"):
                    pack.verify_gate(self.root, self.gate, {**proof, "identity": json.dumps(identity)})
                with self.assertRaisesRegex(ValueError, "Expected a frozen p1.1.7"):
                    pack.verify_gate(self.root, {**self.gate, "identity": identity}, {**proof, "identity": json.dumps(identity)})
        with self.assertRaisesRegex(ValueError, "does not match the frozen p1.1.7"):
            pack.verify_gate(self.root, {**self.gate, "schema": "v116-build-gate-1"}, proof)
        write(self.root, path.relative_to(self.root), {**proof, "schema": "v116-player-build-1"})
        self.refuse("Native BuildReport does not match", "windows", path, data)
        write(self.root, path.relative_to(self.root), proof)
        for name in (pack.delivery.CONFIG, pack.delivery.GOLDEN, pack.delivery.GOLDEN_FUNCTIONS):
            source = self.root / name
            original = source.read_bytes()
            source.write_bytes(original + b" ")
            with self.subTest(changed=name):
                self.refuse("Configuration or golden file differs from the frozen build: " + name, "windows", path, data)
            source.write_bytes(original)
        self.assert_nothing_written()

    def test_the_gate_evidence_is_read_again(self):
        path, _, _ = build(self.root, "windows", self.assets, self.gate["identity"])
        proof = pack.delivery.read_json(path)
        gate = json.loads(json.dumps(self.gate))
        gate["tests"][2]["resolution"] = "1920x1080"
        with self.assertRaisesRegex(ValueError, "both PlayMode"):
            pack.verify_gate(self.root, gate, proof)
        gate["tests"][2]["resolution"] = "1280x720"
        gate["tests"][2]["report"] = gate["tests"][1]["report"]
        with self.assertRaisesRegex(ValueError, "resolution differs"):
            pack.verify_gate(self.root, gate, proof)
        write(self.root, self.gate["tests"][0]["report"]["path"], b"stale")
        with self.assertRaisesRegex(ValueError, "Stale test"):
            pack.verify_gate(self.root, self.gate, proof)

    def test_changed_player_files_wrong_architecture_and_unknown_files_are_refused(self):
        path, data, files = build(self.root, "windows", self.assets, self.gate["identity"])
        proof = pack.delivery.read_json(path)
        with self.assertRaisesRegex(ValueError, "Native BuildReport"):
            pack.build_inputs(self.root, "windows", proof, dict(data, buildGUID="b" * 32))
        stray = write(files[0].parent, "stale.data", b"stray")
        with self.assertRaisesRegex(ValueError, "inventory"):
            pack.build_inputs(self.root, "windows", proof, data)
        stray.unlink()
        files[-1].write_bytes(b"bad bytes")
        self.refuse("build-time hash", "windows", path, data)
        self.assert_nothing_written()
        files[0].write_bytes(b"MZ" + b"\0" * 68)
        with self.assertRaisesRegex(ValueError, "not x64"):
            pack.build_inputs(self.root, "windows", proof, data)

    def test_mac_bundle_must_name_this_version(self):
        report, data, _ = build(self.root, "macos", self.assets, self.gate["identity"], bundle_version="1.1.6")
        self.refuse("bundle version 1.1.6 is not 1.1.7", "macos", report, data)
        self.assert_nothing_written()

    def test_a_guide_with_open_numbers_is_not_packed(self):
        report, data, _ = build(self.root, "windows", self.assets, self.gate["identity"])
        for text in ("卡槽 待定稿", " \n"):
            write(self.root, pack.README, text.encode("utf-8"))
            self.refuse("empty or still has numbers", "windows", report, data)
        self.assert_nothing_written()


class Publication117Tests(unittest.TestCase):
    REVIEW = "evidence/v117/review/final.md"

    @staticmethod
    def report(commit, title="Independent review fixture"):
        return f"{title}\n冻结提交：{commit}\n规格符合性：通过\n制作质量：通过\n".encode("utf-8")

    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        mock_resolution_matrix(self)
        _, _, _, assets = fixture_project(self.root)
        write(self.root, publish.NOTES, "发布说明".encode("utf-8"))
        for name in publish.RELEASE_TOOLS:
            write(self.root, name, b"fixture tool source")
        for name in publish.REPLAY_INPUTS:
            write(self.root, name, ("Fixture of " + name).encode())
        for name in (evidence.CP1_PAGE, evidence.CP1_STATE):
            write(self.root, name, (pack.ROOT / name).read_bytes())
        self.enterContext(patch.object(evidence, "cp1_page_digest", return_value=pack.delivery.sha(pack.ROOT / evidence.CP1_PAGE)))
        self.git("init", "-q", "-b", publish.BRANCH)
        self.git("config", "--local", "core.autocrlf", "false")
        self.git("remote", "add", "origin", publish.previous.REMOTE)
        self.git("add", "DicePrototype", "docs", "tools", evidence.CP1_PAGE, *publish.REPLAY_INPUTS)
        self.git("commit", "--quiet", "-m", "Synthetic fixture only")
        commit = self.frozen = publish.git(self.root, "rev-parse", "HEAD")
        write(self.root, self.REVIEW, self.report(commit))
        gate = fixture_gate(self.root, commit)
        self.approvals = {
            "version": pack.VERSION,
            "cp1": {"status": "approved", "authority": "user", "at": "2026-12-26", "quote": "都行",
                    "decision": {"path": evidence.CP1_STATE, "row": evidence.cp1_row(self.root)},
                    "reviewPack": evidence.ref(self.root, self.root / evidence.CP1_PAGE)},
            "independentReview": {"reviewer": "Reviewer", "implementers": ["Author"], "independent": True, "readOnly": True, "sourceCommit": commit,
                                  "specification": "passed", "productionQuality": "passed", "report": evidence.ref(self.root, self.root / self.REVIEW)}}
        write(self.root, publish.APPROVALS, self.approvals)
        self.git("add", publish.APPROVALS, self.REVIEW)
        self.git("commit", "--quiet", "-m", "Bind synthetic approvals")
        self.natives = {}
        for platform in pack.TARGET:
            report, data, _ = build(self.root, platform, assets, gate["identity"])
            self.natives[self.root / pack.delivery.read_json(report)["nativeBuildReport"]["path"]] = data
            with patch.object(pack, "read_native", return_value=data), patch.object(pack.mac_seal, "sign_bundle", side_effect=earlier.fixture_sign):
                pack.package(self.root, platform, report, "mock")
        self.enterContext(patch.object(pack, "read_native", side_effect=lambda path, _: self.natives[path]))
        self.texts = self.enterContext(patch.object(pack.delivery.texts, "check"))  # checked by test_v117_player_texts
        # The index itself is checked by test_replay_v117. Here a refusal must block the release.
        self.replay_check = self.enterContext(patch.object(replay, "verify_index", return_value={"fixture": True}))

    def git(self, *args):
        pack.subprocess.run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid", "-c", "core.autocrlf=false",
                             "-c", "commit.gpgsign=false", *args], cwd=self.root, check=True, capture_output=True)

    def refuse(self, message, **options):
        with self.assertRaisesRegex(ValueError, message):
            publish.plan_release(self.root, **options)

    def receipt(self, platform="windows"):
        return self.root / pack.PACKAGES / (ARCHIVES[platform] + ".json")

    def test_dry_run_reads_everything_locally_and_its_fingerprint_follows_the_notes(self):
        with (patch.object(publish, "ROOT", self.root), patch.object(publish.previous, "token", side_effect=AssertionError("credentials")),
              patch.object(publish, "remote_refs", side_effect=AssertionError("network")),
              patch.object(publish, "GitHub", side_effect=AssertionError("network")),
              patch.object(sys, "argv", ["publish"]), redirect_stdout(io.StringIO()) as output):
            publish.main()
        plan = json.loads(output.getvalue())
        self.assertTrue(plan["dryRun"] and plan["prerelease"])
        self.assertEqual(("p1.1.7-rc.1", "codex/v1.1.7"), (plan["tag"], plan["branch"]))
        self.assertEqual(sorted(ARCHIVES.values()), sorted(a["name"] for a in plan["assets"]))
        self.assertEqual({"release": True}, self.replay_check.call_args.kwargs)
        write(self.root, publish.NOTES, "新的说明".encode("utf-8"))
        self.refuse("release target commit")
        self.git("commit", "-am", "Updated release notes")
        after, _ = publish.plan_release(self.root)
        self.assertNotEqual(plan["planSha256"], publish.plan_digest(after))
        with (patch.object(publish, "ROOT", self.root), patch.object(sys, "argv", ["publish", "--expect-plan-sha256", plan["planSha256"]]),
              self.assertRaisesRegex(ValueError, "plan changed")):
            publish.main()
        self.texts.side_effect = ValueError("player texts differ")
        self.refuse("player texts differ")

    def test_another_branch_or_remote_is_refused(self):
        self.git("checkout", "-q", "-b", "main")
        self.refuse("Expected the release branch codex/v1.1.7")
        self.git("checkout", "-q", publish.BRANCH)
        self.git("remote", "set-url", "origin", "https://example.invalid/other.git")
        self.refuse("Unexpected origin")

    def test_a_missing_replay_blocks_the_release(self):
        self.replay_check.side_effect = ValueError("missing replay route")
        self.refuse("missing replay route")

    def test_recordings_differences_and_list_are_bound_to_the_frozen_source(self):
        self.assertEqual(11, len(set(publish.REPLAY_INPUTS)))
        self.assertEqual(["evidence/v117/balance/p117_config_diff.json", "evidence/v117/balance/p117_traces.json"], list(publish.REPLAY_INPUTS[-2:]))
        for name in publish.REPLAY_INPUTS:
            path = self.root / name
            original = path.read_bytes()
            path.write_bytes(original + b" ")
            with self.subTest(local=name):
                self.refuse("release target commit")
            path.write_bytes(original)
        for name in (publish.REPLAY_INPUTS[0], publish.REPLAY_INPUTS[-2], publish.RELEASE_TOOLS[0], evidence.CP1_PAGE):
            path = self.root / name
            original = path.read_bytes()
            path.write_bytes(original + b" ")
            self.git("commit", "-am", "Changed fixture input")
            with self.subTest(committed=name):
                self.refuse("changed after freeze")
            path.write_bytes(original)
            self.git("commit", "-am", "Restored fixture input")
        self.git("rm", "-q", "--cached", "--", publish.REPLAY_INPUTS[1])
        self.refuse("release target commit")
        self.replay_check.assert_not_called()

    def test_missing_or_changed_approvals_are_refused(self):
        path = self.root / publish.APPROVALS
        path.unlink()
        with self.assertRaises(FileNotFoundError):
            publish.plan_release(self.root)
        good, final = self.approvals, self.approvals["independentReview"]
        for message, value in (
                ("recorded approval", {**good, "cp1": {**good["cp1"], "status": ""}}),
                ("changed evidence", {**good, "cp1": {**good["cp1"], "reviewPack": {**good["cp1"]["reviewPack"], "sha256": "0" * 64}}}),
                ("not the CP1 row", {**good, "cp1": {**good["cp1"], "decision": {**good["cp1"]["decision"], "row": ""}}}),
                ("Independent read-only review", {**good, "independentReview": {**final, "sourceCommit": "0" * 40}}),
                ("Independent read-only review", {**good, "independentReview": {**final, "report": {**final["report"], "sha256": "0" * 64}}}),
                ("Independent read-only review", {**good, "independentReview": {**final, "productionQuality": ""}}),
                ("Wrong release version", {**good, "version": "p1.1.6"})):
            write(self.root, publish.APPROVALS, value)
            with self.subTest(message=message):
                self.refuse(message)
        write(self.root, publish.APPROVALS, dict(good, extra="not committed"))
        self.refuse("release target commit")
        write(self.root, publish.APPROVALS, good)
        write(self.root, self.REVIEW, b"Another review")
        self.refuse("release target commit")

    def test_records_outside_git_are_bound_by_hash_in_the_notes(self):
        review = write(self.root, "evidence/v117/review/local.md", self.report(self.frozen, "Local review"))
        self.refuse("V117 independent review SHA-256", review_path="evidence/v117/review/local.md")
        value = {**self.approvals, "independentReview": {**self.approvals["independentReview"], "report": evidence.ref(self.root, review)}}
        approvals = write(self.root, "evidence/v117/review/local.json", value)
        options = {"review_path": "evidence/v117/review/local.md", "approvals_path": "evidence/v117/review/local.json"}
        notes = f"Notes\n<!-- V117 independent review SHA-256: {pack.delivery.sha(review)} -->\n"
        write(self.root, publish.NOTES, notes.encode())
        self.git("commit", "-am", "Bind the local review")
        self.refuse("V117 approvals SHA-256", **options)
        write(self.root, publish.NOTES, (notes + f"<!-- V117 approvals SHA-256: {pack.delivery.sha(approvals)} -->\n").encode())
        self.git("commit", "-am", "Bind the local approvals")
        plan, _ = publish.plan_release(self.root, **options)
        self.assertEqual(evidence.ref(self.root, review), plan["independentReview"])
        self.assertEqual(evidence.ref(self.root, approvals), plan["approvals"])

    def test_the_native_reports_are_read_again_even_if_a_receipt_claims_everything(self):
        original = pack.delivery.read_json(self.receipt())
        for field, message in (("requiredArtPathGuids", "art inventory differs"), ("requiredEightSidedPathGuids", "Eight-sided die inventory differs"),
                               ("excludedSampleFiles", "excluded sample files differs"), ("fontSizeReport", "Font measurements differ")):
            write(self.root, self.receipt(), {k: v for k, v in original.items() if k != field})
            with self.subTest(field=field):
                self.refuse(message)
        for change in ({"schema": "v116-player-package-1"}, {"gateSha256": "0" * 64}, {"identity": {**original["identity"], "releaseVersion": "p1.1.6"}}):
            write(self.root, self.receipt(), {**original, **change})
            with self.subTest(change=change):
                self.refuse("Package does not match the frozen proof")
        write(self.root, self.receipt(), original)
        native = self.natives[self.root / original["nativeBuildReport"]["path"]]
        model = (pack.D8_MODEL, original["requiredEightSidedPathGuids"][pack.D8_MODEL])
        native["packedBytesByAsset"][model] = 0
        self.refuse("Zero packed bytes for the eight-sided die")
        native["packedBytesByAsset"][model] = 31
        sample = ("Assets/Game/Data/GoldenFunctionsV117.json", hashlib.md5(b"GoldenFunctionsV117.json").hexdigest())
        native["assets"].add(sample)
        self.refuse("contains a sample file")
        native["assets"].remove(sample)
        publish.plan_release(self.root)

    def test_changed_archives_guides_and_sources_are_refused(self):
        archive = self.root / "Releases/p1.1.7" / ARCHIVES["macos"]
        original = archive.read_bytes()
        archive.write_bytes(b"other bytes")
        self.refuse("Package does not match")
        archive.write_bytes(original)
        guide = (self.root / pack.README).read_bytes()
        write(self.root, pack.README, b"a different guide")
        self.git("commit", "-am", "Changed guide")
        self.refuse("README in the archive")
        write(self.root, pack.README, guide)
        self.git("commit", "-am", "Restored guide")
        extra = write(self.root, "DicePrototype/Assets/changed.txt", b"changed")
        self.refuse("local changes")
        self.git("add", extra.relative_to(self.root).as_posix())
        self.git("commit", "--quiet", "-m", "Changed fixture source")
        self.refuse("changed after freeze")
        self.git("revert", "--no-edit", "HEAD")
        next((self.root / pack.delivery.UNITY_EVIDENCE).glob("*windows.buildreport")).write_bytes(b"changed evidence")
        self.refuse("evidence has changed")

    def test_an_interrupted_draft_is_resumed_and_a_corrupt_download_stops(self):
        plan, notes = publish.plan_release(self.root)
        first, second = plan["assets"]
        one, two = ({"name": a["name"], "size": a["bytes"], "id": i, "state": "uploaded"} for i, a in enumerate((first, second), 1))
        release = {"id": 9, "tag_name": publish.TAG, "target_commitish": plan["target"], "name": publish.TITLE, "body": notes,
                   "prerelease": True, "draft": True, "assets": [one], "html_url": "fixture"}
        ready = dict(release, assets=[one, two])
        final = dict(ready, draft=False)
        server = Mock()
        server.find_release.return_value = release
        server.upload.return_value = two
        server.check_download.side_effect = lambda info, expected: expected["sha256"]
        server.json.side_effect = [ready, final, final]
        with patch.object(publish, "remote_refs", side_effect=[None, None, plan["target"]]) as refs:
            result = publish.execute(self.root, plan, notes, server)
        self.assertEqual((3, 1, 2), (refs.call_count, server.upload.call_count, server.check_download.call_count))
        self.assertEqual("PATCH", server.json.call_args_list[1].args[1])
        self.assertEqual(plan["target"], result["target"])
        path = self.root / publish.RECEIPT
        publish.write_receipt(path, result)
        publish.write_receipt(path, result)
        with self.assertRaisesRegex(ValueError, "existing release receipt"):
            publish.write_receipt(path, dict(result, releaseId=10))
        server.reset_mock()
        server.check_download.side_effect = ValueError("corrupt remote download")
        with patch.object(publish, "remote_refs", return_value=None), self.assertRaisesRegex(ValueError, "corrupt"):
            publish.execute(self.root, plan, notes, server)
        server.json.assert_not_called()


class DraftTarget117Tests(unittest.TestCase):
    def setUp(self):
        self.target, self.other = "a" * 40, "b" * 40
        self.plan = {"branch": publish.BRANCH, "target": self.target, "assets": [{"name": "fixture.zip", "bytes": 10, "sha256": "c" * 64}]}
        self.draft = {"id": 9, "tag_name": publish.TAG, "target_commitish": self.target, "name": publish.TITLE, "body": "notes",
                      "prerelease": True, "draft": True, "assets": [{"name": "fixture.zip", "size": 10, "id": 1, "state": "uploaded"}]}
        self.branch = f"{self.target}\trefs/heads/{publish.BRANCH}\n"
        self.tag = f"{self.target}\trefs/tags/{publish.TAG}\n"

    def refuse(self, initial, latest, draft, error):
        server = Mock()
        server.find_release.return_value = self.draft
        server.check_download.return_value = self.plan["assets"][0]["sha256"]
        server.json.return_value = draft
        with patch.object(publish, "git", side_effect=[initial, latest]), self.assertRaisesRegex(ValueError, error):
            publish.execute(pack.ROOT, self.plan, "notes", server)
        # Only the last look at the draft is allowed: nothing was made public.
        self.assertEqual([call(publish.API + "/releases/9")], server.json.call_args_list)

    def test_a_draft_changed_during_the_upload_is_not_published(self):
        for refs in (self.branch, self.branch + self.tag):
            for changed in (dict(self.draft, target_commitish=self.other), dict(self.draft, id=99), dict(self.draft, assets=[])):
                with self.subTest(refs=refs, changed=changed):
                    self.refuse(refs, refs, changed, "Draft changed")

    def test_a_moved_branch_or_tag_is_not_published(self):
        for initial, latest, error in (
                (self.branch, "", "remote branch"), (self.branch, self.branch.replace(self.target, self.other), "remote branch"),
                (self.branch, self.branch + self.tag.replace(self.target, self.other), "different commit"),
                (self.branch, self.branch + self.tag, "tag changed"), (self.branch + self.tag, self.branch, "tag changed")):
            with self.subTest(initial=initial, latest=latest):
                self.refuse(initial, latest, self.draft, error)


if __name__ == "__main__":
    unittest.main()
