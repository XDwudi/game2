import hashlib
import json
import os
import plistlib
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile
from pathlib import Path
from unittest.mock import patch

from tools import package_v115 as pack
from tools import v11_build_report as native
from tools import publish_v115_release as publish
from tools import replay_v115 as replay
from PIL import Image


def write(root, name, data):
    path = root / name
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, dict):
        data = json.dumps(data).encode()
    path.write_bytes(data)
    return path


def release_trace_fixture(difficulty=None, terminal="RunFailed"):
    # Synthetic packaging boundary. The seeded Core replay is independently exercised by BalanceSim.
    labels = ["menu", "handbook", "settings", "new-run", "stage-preview",
              "HandReady-normal", "pause", "Selecting-normal", "play-pending", "play-locked", "play-scoring", "score-details", "score-steps",
              "StageSettlement-normal", "Shop-normal", "study114", "custom-upgrade114", "StagePreview-pressure", "HandReady-pressure",
              "Selecting-pressure", "StageSettlement-pressure", "Shop-pressure", "StagePreview-boss",
              "HandReady-boss", "Selecting-boss", "StageSettlement-boss", "Shop-boss", "loot",
              "StagePreview-normal", terminal + "-normal", "final-" + terminal]
    steps = [{"kind": "NewRun", "seed": 5}]
    if difficulty is not None:
        steps[0]["difficultyId"] = difficulty
    for stage in range(3):
        steps.extend([{"kind": "StartStage"}, {"kind": "Roll"},
                      {"kind": "ConfirmLocks", "dieIds": ["D001"]}, {"kind": "Submit"},
                      {"kind": "EndStage"}, {"kind": "Continue"}])
        if stage == 2:
            steps.append({"kind": "Buy", "offerId": "fixture-loot"})
        steps.append({"kind": "LeaveShop"})
    steps.extend([{"kind": "StartStage"}, {"kind": "Roll"},
                  {"kind": "ConfirmLocks", "dieIds": ["D001"]}, {"kind": "Submit"}])
    return {"configVersion": pack.VERSION, "seed": 5, "terminalPhase": terminal,
            "finalStage": 24 if terminal == "RunWon" else 4,
            "captureLabels": labels, "steps": steps}


class ReplayPageContractTests(unittest.TestCase):
    def test_missing_misordered_or_unrelated_release_page_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            for label in (*replay.MENU_PAGES, *replay.PLAY_PAGES, "score-details", "score-steps"):
                trace = release_trace_fixture()
                trace["captureLabels"].remove(label)
                with self.subTest(missing=label), self.assertRaises(ValueError):
                    replay.validated_trace(write(Path(directory), "trace.json", trace))
            for old, new in (("play-pending", "play-locked"), ("loot", "Shop-normal")):
                trace = release_trace_fixture()
                labels = trace["captureLabels"]
                a, b = labels.index(old), labels.index(new)
                labels[a], labels[b] = labels[b], labels[a]
                with self.subTest(swapped=old), self.assertRaises(ValueError):
                    replay.validated_trace(write(Path(directory), "trace.json", trace))
            trace = release_trace_fixture()
            trace["captureLabels"].insert(-2, "fabricated-page")
            with self.assertRaises(ValueError):
                replay.validated_trace(write(Path(directory), "trace.json", trace))
            trace = release_trace_fixture()
            for step in trace["steps"]:
                if step["kind"] == "ConfirmLocks":
                    step["dieIds"] = []
            with self.assertRaisesRegex(ValueError, "selected dice"):
                replay.validated_trace(write(Path(directory), "trace.json", trace))

    def test_complete_release_trace_keeps_all_required_states(self):
        with tempfile.TemporaryDirectory() as directory:
            expected = release_trace_fixture()
            self.assertEqual(replay.validated_trace(write(Path(directory), "trace.json", expected)), expected)

    def test_new_run_difficulty_defaults_and_rejects_invalid_ids(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            for supplied in (None, *replay.DIFFICULTIES):
                with self.subTest(difficulty=supplied):
                    trace = replay.validated_trace(write(root, "trace.json", release_trace_fixture(supplied)))
                    self.assertEqual(replay.trace_difficulty(trace), supplied or "D1")
            for bad in (None, "", "D0", "D6", "D01", "d3", 3, ["D3"]):
                trace = release_trace_fixture()
                trace["steps"][0]["difficultyId"] = bad
                with self.subTest(difficulty=bad), self.assertRaisesRegex(ValueError, "difficultyId"):
                    replay.validated_trace(write(root, "trace.json", trace))

    def test_repeated_trace_options_preserve_order_and_timeout(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory).resolve()
            paths = [root / "trace-d3.json", root / "trace-d1.json"]
            with (patch.object(pack, "ROOT", root), patch.object(replay, "collect", return_value={}) as collect,
                  patch.object(sys, "argv", ["replay", "--trace", paths[0].name, "--trace", paths[1].name,
                                             "--out", "out", "--timeout", "8.5"]),
                  patch("builtins.print")):
                replay.main()
            collect.assert_called_once_with(root, paths, root / "out", 8.5)
            d3, d1 = release_trace_fixture("D3"), release_trace_fixture("D1")
            self.assertEqual(replay.theme_schedule([d3, d1, d1]), [("default",), replay.THEMES, ("default",)])


def fixture_fonts(root):
    m = pack.delivery.read_json(pack.ROOT / pack.MANIFEST)
    packed = set()
    for f in [*m["fonts"], *m["ifIncludedInBuild"]]:
        font = write(root, f["fontFile"], f["name"].encode())
        f["fontSha256"] = pack.delivery.sha(font)
        gu = hashlib.md5(f["fontFile"].encode()).hexdigest()
        write(root, f["fontFile"] + ".meta", ("guid: " + gu + "\n").encode())
        ofl = write(root, f["licenseFile"], b"OFL\r\n")
        f["licenseSha256"] = pack.delivery.sha(ofl)
    for theme in pack.THEMES:
        path = f"Assets/Resources/Themes/{theme}/Fonts/title.asset"
        guid = hashlib.md5(path.encode()).hexdigest()
        write(root, "DicePrototype/" + path + ".meta", ("guid: " + guid + "\n").encode())
        packed.add((path, guid))
    write(root, pack.MANIFEST, m)
    return m, packed


def fixture_release_art(root):
    packed = set()
    for theme in ("default", "swiss", "sancai", "comic", "deco", "glass"):
        directory = "Assets/Art/Art11/Loot" if theme == "default" else f"Assets/Resources/Themes/{theme}/Art"
        images = [f"{directory}/illustration_{kind}.png" for kind in ("L1", "L2", "L3", "L4", "L5", "L6")]
        for path in [*images, f"Assets/Resources/MenuArt17/{theme}.png"]:
            guid = hashlib.md5(path.encode()).hexdigest()
            write(root, "DicePrototype/" + path, b"fixture source for native pack inventory")
            write(root, "DicePrototype/" + path + ".meta", f"guid: {guid}\n".encode())
            packed.add((path, guid))
    return packed


def fixture_gate(root, commit="a" * 40):
    identity = dict(sourceCommit=commit, releaseVersion=pack.VERSION, contentConfigVersion=pack.VERSION,
                    saveSchemaVersion=11, artVersion="art1.1.5", backend="Mono", unityEditorVersion="6000.6.7f1")
    evidence = pack.delivery.evidence
    assemblies = [dict(name=name, mvid=f"00000000-0000-0000-0000-{i:012x}", dllSha256=f"{i:064x}")
                  for i, name in enumerate(sorted(pack.delivery.ASSEMBLIES), 1)]
    tests, files = [], []
    for mode, resolution in [("EditMode", None), ("PlayMode", "1920x1080"), ("PlayMode", "1280x720")]:
        count = pack.delivery.HISTORICAL_MINIMUM[mode]
        attrs = {"testcasecount": str(count), "total": str(count), "passed": str(count), "failed": "0",
                 "skipped": "0", "inconclusive": "0", "result": "Passed"}
        xml = ET.Element("test-run", attrs)
        suite = ET.SubElement(xml, "test-suite", attrs)
        ET.SubElement(ET.SubElement(suite, "properties"), "property", name="platform", value=mode)
        names = [f"Fixture.{mode}{i}" for i in range(count)]
        if resolution:
            names[-1] = pack.delivery.RESOLUTION_CASE
        for name in names:
            case = ET.SubElement(suite, "test-case", fullname=name, result="Passed")
            if name == pack.delivery.RESOLUTION_CASE:
                ET.SubElement(case, "output").text = f"Card text measured at {resolution} using the standard text scale."
        if mode == "EditMode" or resolution == "1920x1080":
            inventory = write(root, f"evidence/v115/unity/discovery-{mode}.json",
                              dict(mode=mode, unity="6000.6.7f1", names=names, assemblies=assemblies))
            files.append(evidence.ref(root, inventory))
        filename = f"evidence/v115/unity/{resolution or 'edit'}.xml"
        xmlpath = write(root, filename, ET.tostring(xml))
        report = {"path": filename, "sha256": pack.delivery.sha(xmlpath)}
        binding_name = filename.replace(".xml", ".binding.json")
        bindpath = write(root, binding_name, {"report": report, "finished": {"assemblies": assemblies, "files": []}})
        binding = {"path": binding_name, "sha256": pack.delivery.sha(bindpath)}
        tests.append({"mode": mode, "resolution": resolution, "names": names, "passed": count, "report": report, "binding": binding})
        files += [report, binding]
    files.append({"path": pack.MANIFEST, "sha256": pack.delivery.sha(root / pack.MANIFEST)})
    host_runs = {}
    for kind in (*evidence.HOST_PROJECTS, "python"):
        log = b"Ran 1 test in 0.01s\n\nOK\n" if kind == "python" else b"TOTAL 1 PASSED 1 FAILED 0\n"
        log_ref = evidence.ref(root, write(root, f"evidence/v115/hosts/{kind}.log", log))
        host_runs[kind] = {"log": log_ref, "passed": 1}
        files.append(log_ref)
        if kind != "python":
            results = write(root, f"evidence/v115/hosts/{kind}.json",
                            {"passed": 1, "failed": 0, "results": [{"result": "Passed"}]})
            host_runs[kind]["results"] = evidence.ref(root, results)
            files.append(host_runs[kind]["results"])
    hosts = evidence.ref(root, write(root, "evidence/v115/hosts/hosts.json", dict(sourceCommit=commit, runs=host_runs)))
    matrix = evidence.ref(root, write(root, "evidence/v115/unity/matrix.json", {}))
    pdb = evidence.ref(root, write(root, "evidence/v115/unity/pdb.json", {}))
    files.extend([hosts, matrix, pdb])
    identity["contentConfigSha256"] = "b" * 64
    gate = {"schema": "v115-build-gate-1", "identity": identity, "sourceCommit": identity["sourceCommit"],
            "expectedCounts": pack.delivery.HISTORICAL_MINIMUM, "editModePassed": 797, "playModePassed": 30,
            "files": files, "tests": tests, "hosts": hosts, "matrix": matrix, "pdbAudit": pdb}
    write(root, pack.GATE, gate)
    return gate


def signed_fixture_main(info, envelope, payload=b"fixture player"):
    """Small Universal Mach-O, with authentic page, Info.plist, requirements and resource hashes."""
    result = bytearray(48)
    struct.pack_into(">II", result, 0, 0xcafebabe, 2)
    for i, cpu in enumerate([0x01000007, 0x0100000c]):
        requirements = struct.pack(">III", 0xFADE0C01, 12, 0)
        special = b"".join(hashlib.sha256(b).digest() for b in (envelope, requirements, info))
        directory_size = 44 + len(special) + 32
        signature_length = 28 + directory_size + len(requirements)
        code = struct.pack("<8I", 0xFEEDFACF, cpu, 3, 2, 1, 16, 0, 0)
        code += struct.pack("<4I", 0x1D, 16, 48 + len(payload), signature_length) + payload
        directory = struct.pack(">9I4B", 0xFADE0C02, directory_size, 0x20001, 2, 140, 44, 3, 1, len(code), 32, 2, 0, 12)
        directory += bytes(4) + special + hashlib.sha256(code).digest()
        signature = struct.pack(">7I", 0xFADE0CC0, signature_length, 2, 0, 28, 2, 28 + len(directory))
        image = code + signature + directory + requirements
        result.extend(bytes(-len(result) % 16))
        struct.pack_into(">IIIII", result, 8 + 20 * i, cpu, 3, len(result), len(image), 4)
        result.extend(image)
    return bytes(result)


def fixture_sign(app, unused_binary2text, executable_source=None, *, omit_licenses=False, keep_main=False, payload=b"fixture player"):
    contents = app / "Contents"
    resources = {p.relative_to(contents).as_posix(): p.read_bytes() for p in (contents / "Resources").rglob("*")
                 if p.is_file() and not (omit_licenses and p.parent.name == "Licenses")}
    manifest = {"files": {n: hashlib.sha1(b).digest() for n, b in resources.items()},
                "files2": {n: {"hash2": hashlib.sha256(b).digest()} for n, b in resources.items()},
                "rules": {"^Resources/": True}, "rules2": {"^.*": True}}
    envelope = plistlib.dumps(manifest)
    write(contents, "_CodeSignature/CodeResources", envelope)
    if not keep_main:
        write(contents, "MacOS/DiceCraft P0", signed_fixture_main((contents / "Info.plist").read_bytes(), envelope, payload))
    return {"name": "synthetic test signer"}


def build(root, platform, packed, identity, bundle_version="1.1.5"):
    rel, target, native_target, profile, _ = pack.TARGET[platform]
    output = root / "Builds/v115" / rel
    if platform == "macos":
        write(output, "Contents/Info.plist", plistlib.dumps({"CFBundleExecutable": "DiceCraft P0", "CFBundleIdentifier": "test.app", "CFBundleShortVersionString": bundle_version}))
        write(output, "Contents/Resources/Data/data.unity3d", b"test data")
        fixture_sign(output, None)
        files = sorted(p for p in output.rglob("*") if p.is_file())
    else:
        exe = bytearray(70)
        exe[:2] = b"MZ"
        struct.pack_into("<I", exe, 60, 64)
        exe[64:] = b"PE\0\0\x64\x86"
        files = [write(output.parent, output.name, exe), write(output.parent, "DicePrototype_Data/data.unity3d", b"test data")]
    guid = "a" * 32
    report = {"schema": "v115-player-build-1", "buildGuid": guid, "result": "Succeeded", "platform": target,
              "profile": f"Assets/Settings/BuildProfiles/{profile}.asset", "errors": 0, "output": str(output),
              "bytes": sum(p.stat().st_size for p in files), "identity": json.dumps(identity), "unity": "6000.6.7f1",
              "gateSha256": pack.delivery.sha(root / pack.GATE),
              "playerFiles": [{"path": p.relative_to(output.parent).as_posix(), "sha256": pack.delivery.sha(p)} for p in files]}
    data = {"buildGUID": guid, "buildResult": "1", "totalErrors": "0", "outputPath": str(output),
            "totalSize": str(report["bytes"]), "buildProfilePath": report["profile"], "platformName": native_target,
            "assets": packed, "packedBytesByAsset": {asset: 31 for asset in packed},
            "files": {str(p): p.stat().st_size for p in files}, "packedObjects": len(packed), "packedGroups": 1}
    native_file = "evidence/v115/unity/test-" + platform + ".buildreport"
    path = write(root, native_file, b"test input for the mocked binary2text boundary")
    report["nativeBuildReport"] = {"path": native_file, "sha256": pack.delivery.sha(path)}
    return write(root, native_file + ".json", report), data, files


def mock_resolution_matrix(case):
    evidence = pack.delivery.evidence
    case.enterContext(patch.object(evidence, "verify_theme_matrices",
                                   side_effect=lambda root, path, *_: [evidence.ref(root, path)]))


class Package115Tests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        self.manifest, self.assets = fixture_fonts(self.root)
        self.art = fixture_release_art(self.root)
        self.assets.update(self.art)
        mock_resolution_matrix(self)

    def test_font_licenses_have_exact_ofl_bytes_and_separate_copyright(self):
        fonts, _, _ = pack.check_font_assets(self.root, self.assets, {})
        licenses = pack.license_bundle(self.root, fonts)
        self.assertEqual(pack.REQUIRED_LICENSES | {"README.txt"}, set(licenses))
        for font in fonts:
            self.assertTrue(licenses[font["packageFile"]].endswith(b"OFL\r\n"))
            self.assertIn(font["copyright"].encode(), licenses[font["packageFile"]])
            self.assertIn(font["source"].encode(), licenses["README.txt"])
        write(self.root, fonts[0]["licenseFile"], b"OFL\n")
        with self.assertRaisesRegex(ValueError, "OFL source"):
            pack.license_bundle(self.root, fonts)

    def test_detects_liberation_if_referenced_or_loose_and_title_even_when_renamed(self):
        lib = self.manifest["ifIncludedInBuild"][0]
        for asset, loose in [({("Assets/Moved/LiberationSans SDF.asset", "1" * 32)}, {}), (set(), {"resources/renamed": lib["fontSha256"]})]:
            fonts, _, _ = pack.check_font_assets(self.root, self.assets | asset, loose)
            self.assertIn("LiberationSans-OFL.txt", pack.license_bundle(self.root, fonts))
        source = next(f for f in self.manifest["fonts"] if "/Themes/glass/" in f["fontFile"])
        guid = hashlib.md5(source["fontFile"].encode()).hexdigest()
        for asset in [("Assets/renamed.file", guid), ("Assets/renamed/" + Path(source["fontFile"]).name, "0" * 32)]:
            with self.assertRaisesRegex(ValueError, "Packed title font source"):
                pack.check_font_assets(self.root, self.assets | {asset}, {})
        with self.assertRaisesRegex(ValueError, "omits static"):
            pack.check_font_assets(self.root, set(), {})

    def test_windows_and_mac_archive_readback_and_reproducibility(self):
        gate = fixture_gate(self.root)
        write(self.root, pack.README, b"player guide")
        for platform in pack.TARGET:
            with self.subTest(platform=platform):
                report, data, files = build(self.root, platform, self.assets, gate["identity"])
                with (patch.object(pack, "read_native", return_value=data), patch.object(pack.subprocess, "run"),
                      patch.object(pack.mac_seal, "sign_bundle", side_effect=fixture_sign)):
                    verified = pack.package(self.root, platform, report, "mock")
                    self.assertEqual(len(verified["requiredArtPathGuids"]), 42)
                    self.assertEqual(verified["requiredArtPathGuids"], dict(self.art))
                    path = self.root / "Releases" / pack.VERSION / verified["package"]
                    fw = verified["fontSizeReport"]
                    self.assertFalse((self.root / "evidence/v10").exists())
                    self.assertEqual(len(fw["baselineRemoteReadback"]["sha256"]), 64)
                    self.assertEqual(fw["wholeZipDeltaBytes"], path.stat().st_size - fw["platformBaseline"]["zipBytes"])
                    self.assertEqual(fw["wholeNativeBuildDeltaBytes"], int(data["totalSize"]) - fw["platformBaseline"]["nativeBytes"])
                    self.assertEqual({t: v["packedObjectBytes"] for t, v in fw["titleAssets"].items()},
                                     {t: 31 for t in pack.THEMES})
                    wrong_guid = dict(data, packedBytesByAsset={(a, "0" * 32): n
                                      for (a, _), n in data["packedBytesByAsset"].items()})
                    with self.assertRaisesRegex(ValueError, "path and GUID"):
                        pack.fw09_size_report(self.root, platform, wrong_guid, path.stat().st_size)
                    with zipfile.ZipFile(path) as archive:
                        self.assertEqual(verified["members"], len(archive.namelist()))
                        for name in pack.REQUIRED_LICENSES | {"README.txt"}:
                            notice = archive.read(f"{pack.TOP}/Licenses/{name}")
                            if platform == "macos":
                                self.assertEqual(notice, archive.read(f"{pack.TOP}/DicePrototype.app/Contents/Resources/Licenses/{name}"))
                        if platform == "macos":
                            info = archive.getinfo(f"{pack.TOP}/DicePrototype.app/Contents/MacOS/DiceCraft P0")
                            self.assertEqual(0o100755, info.external_attr >> 16)
                            self.assertTrue(path.name.endswith("-macos-universal.zip"))
                            self.assertEqual(8, verified["macOSResourceSeal"]["sealedFiles2"])
                            self.assertEqual({"arm64", "x86_64"}, set(verified["macOSResourceSeal"]["mainCodeDirectoryHashes"]))
                    receipt = self.root / "evidence/v115/packages" / (path.name + ".json")
                    self.assertEqual(verified, pack.package(self.root, platform, report, "mock"))
                    # Crash after archive publication: reproduce bytes, recover only the missing receipt.
                    receipt.unlink()
                    os.utime(files[-1], (1000000000, 1000000000))
                    repeat = pack.package(self.root, platform, report, "mock")
                    self.assertEqual(verified["sha256"], repeat["sha256"])
                    self.assertEqual(verified, pack.delivery.read_json(receipt))
                    path.write_bytes(b"unrelated archive")
                    with self.assertRaisesRegex(FileExistsError, "Existing player archive differs"):
                        pack.package(self.root, platform, report, "mock")
                    self.assertEqual(b"unrelated archive", path.read_bytes())

    def test_mac_package_rejects_unsealed_licenses_stale_signature_and_changed_code(self):
        gate = fixture_gate(self.root)
        write(self.root, pack.README, b"player guide")
        report, native_report, originals = build(self.root, "macos", self.assets, gate["identity"])
        original_hashes = {p: pack.delivery.sha(p) for p in originals}
        old = write(self.root, f"Releases/{pack.VERSION}/{pack.TOP}-macos-universal.zip", b"previous candidate")
        for opts, message in [({"omit_licenses": True}, "Unsealed or missing"), ({"keep_main": True}, "special slot 3"),
                              ({"payload": b"changed player"}, "executable code")]:
            def faulty_sign(app, tool, executable_source):
                return fixture_sign(app, tool, executable_source, **opts)
            with (self.subTest(opts=opts), patch.object(pack, "read_native", return_value=native_report),
                  patch.object(pack.subprocess, "run"), patch.object(pack.mac_seal, "sign_bundle", side_effect=faulty_sign),
                  self.assertRaisesRegex(ValueError, message)):
                pack.package(self.root, "macos", report, "mock")
            self.assertEqual({p: pack.delivery.sha(p) for p in originals}, original_hashes)
            self.assertEqual(list(old.parent.glob("*.zip")), [old])
            self.assertEqual(old.read_bytes(), b"previous candidate")
            self.assertFalse(list((self.root / "evidence/v115/packages").glob("*.json")))

    def test_mac_package_rejects_a_bundle_version_that_is_not_the_release(self):
        # p1.1.5 L2: p1.1.1 shipped a macOS bundle that Finder showed as 1.1.0.
        gate = fixture_gate(self.root)
        write(self.root, pack.README, b"player guide")
        report, native_report, _ = build(self.root, "macos", self.assets, gate["identity"], bundle_version="1.1.0")
        with (patch.object(pack, "read_native", return_value=native_report), patch.object(pack.subprocess, "run"),
              patch.object(pack.mac_seal, "sign_bundle", side_effect=fixture_sign), self.assertRaisesRegex(ValueError, "bundle version 1.1.0 is not 1.1.5")):
            pack.package(self.root, "macos", report, "mock")
        self.assertFalse(list((self.root / "evidence/v115/packages").glob("*.json")))
    def test_mac_seal_rechecks_actual_bytes_and_rejects_an_omit_rule(self):
        gate = fixture_gate(self.root)
        build(self.root, "macos", self.assets, gate["identity"])
        app = self.root / "Builds/v115/macOS/DicePrototype.app"
        main = "MacOS/DiceCraft P0"
        resource = "Resources/Data/data.unity3d"
        (app / "Contents" / resource).write_bytes(b"modified")
        with self.assertRaisesRegex(ValueError, "sealed resource digest"):
            pack.mac_seal.verify_bundle(app, {main})
        fixture_sign(app, None)
        seal = app / "Contents/_CodeSignature/CodeResources"
        manifest = plistlib.loads(seal.read_bytes())
        manifest["rules2"]["^Resources/Data/"] = {"omit": True, "weight": 10000}
        seal.write_bytes(plistlib.dumps(manifest))
        with self.assertRaisesRegex(ValueError, "rules omit"):
            pack.mac_seal.verify_bundle(app, {main})
        fixture_sign(app, None)
        binary = app / "Contents" / main
        data = bytearray(binary.read_bytes())
        for index in (0, 1):
            start = struct.unpack_from(">I", data, 8 + index * 20 + 8)[0]
            data[start + 48] ^= 1
            binary.write_bytes(data)
            with self.subTest(cpu=index), self.assertRaisesRegex(ValueError, "page hash"):
                pack.mac_seal.verify_bundle(app, {main})
            data[start + 48] ^= 1

    def test_native_release_art_requires_the_frozen_tray_and_loot_path_guid_pairs(self):
        gate = fixture_gate(self.root)
        write(self.root, pack.README, b"player guide")
        report, data, _ = build(self.root, "windows", self.assets, gate["identity"])
        for path in ("Assets/Resources/MenuArt17/deco.png", "Assets/Art/Art11/Loot/illustration_L1.png",
                     "Assets/Resources/Themes/swiss/Art/illustration_L6.png"):
            guid = dict(self.art)[path]
            for wrong in (set(), {(path, "1" * 32), ("Assets/Moved.png", guid)}):
                packed = self.assets.difference({(path, guid)}) | wrong
                bad = dict(data, assets=packed, packedBytesByAsset={asset: 31 for asset in packed})
                with (self.subTest(path=path, wrong=wrong), patch.object(pack, "read_native", return_value=bad),
                      patch.object(pack.subprocess, "run"), self.assertRaisesRegex(ValueError, "native art path and GUID")):
                    pack.package(self.root, "windows", report, "mock")
            empty = data["packedBytesByAsset"].copy()
            empty[path, guid] = 0
            with (self.subTest(empty=path), patch.object(pack, "read_native", return_value=dict(data, packedBytesByAsset=empty)),
                  patch.object(pack.subprocess, "run"), self.assertRaisesRegex(ValueError, "Zero packed bytes")):
                pack.package(self.root, "windows", report, "mock")
        self.assertFalse((self.root / "Releases").exists())

    def test_reject_same_resolution_twice_and_modified_nunit(self):
        gate = fixture_gate(self.root)
        report, data, files = build(self.root, "windows", self.assets, gate["identity"])
        proof = pack.delivery.read_json(report)
        gate["tests"][2]["resolution"] = "1920x1080"
        with self.assertRaisesRegex(ValueError, "both PlayMode"):
            pack.verify_gate(self.root, gate, proof)
        gate["tests"][2]["resolution"] = "1280x720"
        gate["tests"][2]["report"] = gate["tests"][1]["report"]
        with self.assertRaisesRegex(ValueError, "resolution differs"):
            pack.verify_gate(self.root, gate, proof)
        write(self.root, gate["tests"][0]["report"]["path"], b"stale")
        with self.assertRaisesRegex(ValueError, "Stale test"):
            pack.verify_gate(self.root, gate, proof)

    def test_build_identity_inventory_architecture_and_same_size_replacement(self):
        gate = fixture_gate(self.root)
        write(self.root, pack.README, b"player guide")
        path, data, files = build(self.root, "windows", self.assets, gate["identity"])
        proof = pack.delivery.read_json(path)
        with self.assertRaisesRegex(ValueError, "Native BuildReport"):
            pack.build_inputs(self.root, "windows", proof, dict(data, buildGUID="b" * 32))
        stray = write(files[0].parent, "stale.data", b"stray")
        with self.assertRaisesRegex(ValueError, "inventory"):
            pack.build_inputs(self.root, "windows", proof, data)
        stray.unlink()
        files[-1].write_bytes(b"bad bytes")
        with patch.object(pack, "read_native", return_value=data), patch.object(pack.subprocess, "run"):
            with self.assertRaisesRegex(ValueError, "build-time hash"):
                pack.package(self.root, "windows", path, "mock")
        self.assertFalse(list((self.root / "Releases").rglob("*.zip")))
        files[0].write_bytes(b"MZ" + b"\0" * 68)
        with self.assertRaisesRegex(ValueError, "not x64"):
            pack.build_inputs(self.root, "windows", proof, data)

    def test_incomplete_native_serialization_refused(self):
        header = ("ID: 1 (ClassID: 1125) BuildReport\n\tm_Summary  (BuildSummary)\n"
                  + "\n".join("\t\t" + item for item in [
                      "buildGUID " + "a" * 32 + " (GUID)", 'platformName "Win64" (string)',
                      'buildProfilePath "profile" (string)', 'outputPath "player.exe" (string)',
                      "totalSize 20 (UInt64)", "totalErrors 0 (int)", "buildResult 1 (int)"])
                  + '\n\tm_Files  (vector)\n\t\tsize 1 (int)\n\t\tdata  (BuildReportFile)\n'
                  + '\t\t\tpath "player.exe" (string)\n\t\t\ttotalSize 20 (UInt64)\n')
        link = "\t\tdata  (PPtr<Object>)\n\t\t\tm_FileID 0 (int)\n\t\t\tm_PathID 2 (SInt64)\n"
        group = ('ID: 2 (ClassID: 1126) PackedAssets\n\tm_Contents  (vector)\n\t\tsize 1 (int)\n'
                 '\t\tdata  (BuildReportPackedAssetInfo)\n\t\t\tbuildTimeAssetPath "Assets/title.asset" (string)\n'
                 '\t\t\tpackedSize 7 (UInt64)\n'
                 '\t\t\tsourceAssetGUID ' + "b" * 32 + ' (GUID)\n')
        vector = "\tm_Appendices  (vector)\n\t\tsize "
        complete = header + vector + "1 (int)\n" + link + group
        measured = native.parse(complete)
        self.assertEqual({("Assets/title.asset", "b" * 32)}, measured["assets"])
        self.assertEqual({"player.exe": 20}, measured["files"])
        self.assertEqual({("Assets/title.asset", "b" * 32): 7}, measured["packedBytesByAsset"])
        contents = group[group.index("\t\tdata  (BuildReportPackedAssetInfo)"):].replace("packedSize 7", "packedSize 11")
        both = complete.replace("m_Contents  (vector)\n\t\tsize 1", "m_Contents  (vector)\n\t\tsize 2") + contents
        self.assertEqual(native.parse(both)["packedBytesByAsset"][("Assets/title.asset", "b" * 32)], 18)
        path = "Assets/Resources/MenuArt17/glass.png"
        guid = dict(self.art)[path]
        tray = group.replace("Assets/title.asset", path).replace("b" * 32, guid)
        empty_group = tray.replace("ID: 2 ", "ID: 3 ").replace("packedSize 7", "packedSize 0")
        two_groups = header + vector + "2 (int)\n" + link + link.replace("m_PathID 2", "m_PathID 3") + tray + empty_group
        measured = native.parse(two_groups)
        self.assertEqual(measured["packedGroups"], 2)
        self.assertEqual(measured["packedBytesByAsset"], {(path, guid): 7})
        sizes = {key: 31 for key in self.art if key != (path, guid)}
        self.assertEqual(pack.required_art_inventory(self.root, sizes | measured["packedBytesByAsset"]), dict(self.art))
        with self.assertRaisesRegex(ValueError, "packed asset size"):
            native.parse(complete.replace("packedSize 7", "packedSize -1"))
        with self.assertRaisesRegex(ValueError, "Duplicate packed"):
            native.parse(header + vector + "2 (int)\n" + link + link + group)
        with self.assertRaisesRegex(ValueError, "Incomplete native"):
            native.parse(complete + group.replace("ID: 2 ", "ID: 3 "))
        with self.assertRaisesRegex(ValueError, "one native"):
            native.parse("result: Succeeded")
        with self.assertRaisesRegex(ValueError, "Incomplete"):
            native.rows("\tm_Files  (vector)\n\t\tsize 2 (int)\n\t\tdata  (BuildReportFile)\n", "m_Files", "BuildReportFile")


def release_text_frame(image):
    fields = [{"path": "Screen/Title", "text": "测试文字"}]
    frame = {"image": image, "fields": fields}
    label = image.partition("-")[2].removesuffix(".png")
    if label in replay.SHOP_PICKERS:
        title, detail = replay.SHOP_PICKERS[label]
        fields.extend([{"path": "ModalLayer/Dialog/DialogTitle", "text": title + " · 本店还剩 1 次"},
                       {"path": "ModalLayer/Dialog/" + detail, "text": "对子"}])
    if image.endswith("-score-details.png"):
        field = {"path": "Overlay/Dialog/ScoreDrawerTable/Viewport/Content/Formula",
                 "text": "基础 1,200 × 牌型 1.25\n= 1,500（最后去掉小数）"}
    elif image.endswith("-score-steps.png"):
        field = {"path": "Overlay/Dialog/ScoreDetail/Viewport/Content/GlobalStep2", "text": "牌型：1,200 × 1.25 → 1,500"}
        # This distinct, legitimate row may also be exported from the same scroll area.
        fields.append({"path": "Overlay/Dialog/ScoreDetail/Viewport/Content/GlobalStep3",
                       "text": "卡牌：1,500 × 2 → 3,000"})
    else:
        return frame
    fields.append(field)
    frame["scoreFocus"] = dict(field, handId="H0001")
    return frame


class ReplayText115Tests(unittest.TestCase):
    def test_score_capture_requires_the_targeted_rendered_fields_from_one_hand(self):
        names = ["11-score-details.png", "12-score-steps.png"]
        def check(frames):
            return replay.check_frame_text(pack.ROOT, {"textFrames": frames}, names, "default")
        def fresh():
            return [release_text_frame(name) for name in names]
        self.assertEqual(check(fresh()), 5)
        for index in (0, 1):
            with self.subTest(missing_focus=index), self.assertRaisesRegex(ValueError, "score focus"):
                frames = fresh()
                del frames[index]["scoreFocus"]
                check(frames)
            with self.subTest(missing_field=index), self.assertRaisesRegex(ValueError, "rendered field"):
                frames = fresh()
                frames[index]["fields"].pop()
                check(frames)
            with self.subTest(ambiguous_field=index), self.assertRaisesRegex(ValueError, "rendered field"):
                frames = fresh()
                frames[index]["fields"].append(dict(frames[index]["fields"][-1]))
                check(frames)
        for field, value in (("path", "Overlay/Dialog/ScoreDetail/Viewport/Content/GlobalStep3"),
                             ("text", "卡牌：1,500 × 2 → 3,000")):
            with self.subTest(mixed_focus=field), self.assertRaisesRegex(ValueError, "rendered field"):
                frames = fresh()
                frames[1]["scoreFocus"][field] = value
                check(frames)
        for index, field, value in (
                (0, "path", "Overlay/Dialog/ScoreDetail/Viewport/Content/Formula"),
                (0, "text", "1/2 × ="),
                (1, "path", "Overlay/Dialog/ScoreDetail/Viewport/Content/Global2"),
                (1, "text", "牌型：1,200 × 1 → 1,200"),
                (1, "text", "牌型：已计算 × 已结算 → 完成")):
            with self.subTest(invalid_target=value), self.assertRaisesRegex(ValueError, "focused score"):
                frames = fresh()
                frames[index]["scoreFocus"][field] = value
                frames[index]["fields"][-1][field] = value
                check(frames)
        frames = fresh()
        frames[1]["scoreFocus"]["handId"] = "H0002"
        with self.assertRaisesRegex(ValueError, "share a captured hand"):
            check(frames)
        frames = fresh()
        approximate = "卡牌：1,500 × ≈0.33 → ≈499.99"
        frames[1]["fields"][-1]["text"] = frames[1]["scoreFocus"]["text"] = approximate
        self.assertEqual(check(frames), 5)

    def test_runtime_text_checks_rendered_values_not_internal_control_paths(self):
        names = ["00-menu.png", "01-stage-preview.png"]
        frames = [{"image": name, "fields": [{"path": "Stage/D001/F01", "text": "第 2/8 章 · 倍率 ×1.25"}]}
                  for name in names]
        def check(data):
            return replay.check_frame_text(pack.ROOT, {"textFrames": data}, names, "swiss")
        self.assertEqual(check(frames), 2)
        frames[0]["fields"].extend([{"path": "Settings/BindRoll/Label", "text": "K"},
                                    {"path": "Bar/Roll/Label", "text": "掷骰 [K]"},
                                    {"path": "Score/Formula", "text": "基础 120 × 卡牌 1.25"},
                                    {"path": "Chapter/Value", "text": "2/8"}])
        self.assertEqual(check(frames), 6)
        for bad in ([], frames[::-1], [frames[0], dict(frames[1], fields=[])],
                    [frames[0], dict(frames[1], fields=[{"path": "", "text": "确认"}])]):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                check(bad)
        for value in ("卡牌C118", "骰子D001", "第F01面", "道具ITEM_100", "速度 Fast", "p1.1.5",
                      "服务O04", "奖励L2", "商品 OFFER_00125", "阶段 HandReady", "阶段 Shop", "art1.1.5",
                      "牌型 two_pair", "颜色 all_red", "附魔 slotless",
                      "×39/10", "倍率：39/10", "基础 120 × 首领减益 1/2", "容量 K 5", "S.Count", "IOException"):
            frames[1]["fields"][0]["text"] = value
            with self.subTest(value=value), self.assertRaisesRegex(ValueError, "player text: swiss/01-"):
                check(frames)
        frames[1]["fields"] = [{"path": "Score/Title", "text": "卡牌倍率"},
                               {"path": "Score/Value", "text": "39／10"}]
        with self.assertRaisesRegex(ValueError, "score fraction in player text"):
            check(frames)
        frames[1]["fields"] = [{"path": "Score/Factor4/Label", "text": "39/10"}]
        with self.assertRaisesRegex(ValueError, "score fraction in player text"):
            check(frames)


class Publication115Tests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name).resolve()
        mock_resolution_matrix(self)
        _, assets = fixture_fonts(self.root)
        assets.update(fixture_release_art(self.root))
        write(self.root, pack.README, b"fixture README")
        self.notes = publish.NOTES
        write(self.root, self.notes, b"Fixture release notes")
        write(self.root, "evidence/v115/review/final.md", b"Independent W25 review fixture")
        for tool in publish.RELEASE_TOOLS:
            write(self.root, tool, b"fixture tool source")
        glossary = "tools/v11_text/glossary_rules.json"
        write(self.root, glossary, (pack.ROOT / glossary).read_bytes())
        write(self.root, pack.delivery.CONFIG, {"handDefinitions": [{"id": "pair"}],
                                                "colorDefinitions": [{"id": "all_red"}],
                                                "enchantments": [{"id": "none"}]})
        self.git("init", "-q", "-b", "codex/v1.1.5")
        self.git("remote", "add", "origin", publish.previous.REMOTE)
        self.git("add", "DicePrototype", "docs", "tools", "evidence/v115/review/final.md")
        self.git("commit", "--quiet", "-m", "Synthetic fixture only")
        commit = publish.git(self.root, "rev-parse", "HEAD")
        gate = fixture_gate(self.root, commit)
        evidence = pack.delivery.evidence
        review_dir = "evidence/v115/review/"
        decision = write(self.root, review_dir + "decision.txt", b"Fixture user decision")
        review_pack = write(self.root, review_dir + "index.html", b"Fixture review pack")
        image = write(self.root, review_dir + "fixture.png", b"Fixture CP1 image")
        # V1.1.5's CP1 index lists its signed files, the review page included (T-043; was V1.1.4's screenshot pairs).
        cp1_index = write(self.root, review_dir + "cp1.json", {
            "schema": "v115-cp1-review-1", "issues": [],
            "files": {pack.delivery.sha(image): {"asset": image.name},
                      pack.delivery.sha(review_pack): {"asset": review_pack.name}},
        })
        self.approvals = {
            "version": pack.VERSION,
            "cp1": dict(status="approved", authority="user", at="2026-12-06", decision=evidence.ref(self.root, decision),
                        reviewPack=evidence.ref(self.root, review_pack), evidenceIndex=evidence.ref(self.root, cp1_index)),
            "independentReview": dict(reviewer="Reviewer", implementers=["Author"], independent=True, readOnly=True,
                                      sourceCommit=commit, specification="passed", productionQuality="passed",
                                      report=evidence.ref(self.root, self.root / (review_dir + "final.md"))),
        }
        write(self.root, review_dir + "approvals.json", self.approvals)
        self.git("add", review_dir)
        self.git("commit", "--quiet", "-m", "Bind synthetic approvals")
        self.native_reports = {}
        for platform in pack.TARGET:
            report, data, _ = build(self.root, platform, assets, gate["identity"])
            native_path = self.root / pack.delivery.read_json(report)["nativeBuildReport"]["path"]
            self.native_reports[native_path] = data
            with (patch.object(pack, "read_native", return_value=data),
                  patch.object(pack.mac_seal, "sign_bundle", side_effect=fixture_sign)):
                pack.package(self.root, platform, report, "mock")
        # Keep the synthetic binary2text boundary for the release dry-run's independent reread as well.
        self.enterContext(patch.object(pack, "read_native", side_effect=lambda path, _: self.native_reports[path]))
        self.windows = pack.delivery.read_json(self.root / "evidence/v115/packages" / (replay.WINDOWS + ".json"))
        self.replay_dir = self.root / "evidence/v115/replays/final"
        data_path = (self.root / "fresh/DicePrototype_Data").as_posix()
        groups = []
        self.trace_paths = []
        for number, (difficulty, terminal, themes) in enumerate(
                [("D1", "RunWon", replay.THEMES), ("D3", "RunWon", ("default",)), ("D5", "RunFailed", ("default",))], 1):
            recorded = release_trace_fixture(difficulty, terminal)
            trace_path = write(self.replay_dir.parent, f"trace-{number:02d}.json", recorded)
            self.trace_paths.append(trace_path)
            runs = self.fixture_runs(trace_path, number, themes, gate["identity"], data_path)
            groups.append({"trace": replay.ref(self.root, trace_path), "difficultyId": difficulty, "runs": runs})
        write(self.replay_dir, "index.json", {"schema": "v115-replay-index-1", "windowsPackageSha256": self.windows["sha256"],
                                             "sourceCommit": commit, "buildGuid": self.windows["buildGuid"],
                                             "playerDataPath": data_path, "verifiedExtractedFiles": self.windows["members"],
                                             "traces": groups})

    def fixture_runs(self, trace_path, number, themes, identity, data_path):
        trace = replay.validated_trace(trace_path)
        labels = trace["captureLabels"]
        difficulty = replay.trace_difficulty(trace)
        before = replay.DIFFICULTIES.index(difficulty)
        runs = []
        for theme_index, theme in enumerate(themes):
            sub = self.replay_dir / f"trace-{number:02d}" / theme
            write(sub, "Player.log", b"Unity player fixture")
            images = [f"{i:02d}-{label}.png" for i, label in enumerate(labels)]
            for i, name in enumerate(images):
                frame = Image.new("RGB", replay.WINDOW_SIZE, (20 + theme_index, 60 + i, 80))
                frame.paste("white", (32, 64, 180, 110))
                frame.save(sub / name, compress_level=1)
            custom_title = theme in pack.THEMES
            atlas_size = 2048 if custom_title else 0
            write(sub, "tour.json", {"schema": "v11-windows-replay-1", "theme": theme, "images": images, "status": "completed",
                                     "textFrames": [release_text_frame(name) for name in images],
                                     "error": "", "buildGuid": self.windows["buildGuid"], "buildIdentity": json.dumps(identity),
                                     "unityVersion": "6000.6.7f1", "artVersion": "art1.1.5", "rulesVersion": pack.VERSION,
                                     "isEditor": False, "platform": "WindowsPlayer", "traceSha256": pack.delivery.sha(trace_path),
                                     "playerDataPath": data_path, "terminalPhase": trace["terminalPhase"], "stepsSent": len(trace["steps"])-1,
                                     "traceSteps": len(trace["steps"])-1,
                                     "difficultyId": difficulty, "clearedTierBefore": before,
                                     "clearedTierAfter": before + int(trace["terminalPhase"] == "RunWon"),
                                     "titleAtlasFormat": "R8_UNorm" if custom_title else "", "titleAtlasReadable": False,
                                     "titleAtlasWidth": atlas_size, "titleAtlasHeight": atlas_size,
                                     "titleAtlasMipCount": int(custom_title), "titleAtlasTextureBytes": atlas_size**2,
                                     "titleAtlasRuntimeBytes": atlas_size**2,
                                     "logErrors": 0, "finalStage": trace["finalStage"], "screenWidth": 1920, "screenHeight": 1080})
            runs.append(replay.check_run(self.root, theme, sub, self.windows, trace_path, trace, data_path))
        return runs

    def git(self, *args):
        subprocess.run(["git", "-c", "user.name=Fixture", "-c", "user.email=fixture@example.invalid",
                        "-c", "core.autocrlf=false", "-c", "commit.gpgsign=false", *args],
                       cwd=self.root, check=True, capture_output=True)

    def test_offline_dry_run_fingerprint_following_packages_and_notes(self):
        from contextlib import redirect_stdout
        import io
        with (patch.object(publish, "ROOT", self.root), patch.object(publish.previous, "token", side_effect=AssertionError("credentials")),
              patch.object(publish, "remote_refs", side_effect=AssertionError("network")),
              patch.object(publish, "GitHub", side_effect=AssertionError("network")),
              patch.object(sys, "argv", ["publish", "--notes", self.notes]), redirect_stdout(io.StringIO()) as output):
            publish.main()
        plan = json.loads(output.getvalue())
        self.assertTrue(plan["dryRun"])
        self.assertEqual(2, len(plan["assets"]))
        before = plan["planSha256"]
        write(self.root, self.notes, b"New fixture release wording")
        with self.assertRaisesRegex(ValueError, "release target commit"):
            publish.plan_release(self.root, self.notes)
        self.git("commit", "-am", "Updated release notes")
        after, _ = publish.plan_release(self.root, self.notes)
        self.assertNotEqual(before, publish.plan_digest(after))
        tampered = next((self.root / "Releases" / pack.VERSION).glob("*.zip"))
        tampered.write_bytes(b"other bytes")
        with self.assertRaisesRegex(ValueError, "Package does not match"):
            publish.plan_release(self.root, self.notes)

    def test_title_atlas_records_readable_and_unavailable_without_a_performance_threshold(self):
        sub = self.replay_dir / "trace-01" / "deco"
        raw = sub / "tour.json"
        tour = pack.delivery.read_json(raw)
        original = dict(tour)
        trace_path = self.trace_paths[0]
        trace = replay.validated_trace(trace_path)
        def checked(values):
            write(sub, "tour.json", values)
            return replay.check_run(self.root, "deco", sub, self.windows, trace_path, trace, tour["playerDataPath"])
        measured = checked(dict(tour, titleAtlasReadable=True, titleAtlasRuntimeBytes=0))["titleAtlas"]
        self.assertIs(measured["Readable"], True)
        self.assertEqual(measured["RuntimeBytesStatus"], "unavailable")
        self.assertEqual(measured["TextureBytes"], original["titleAtlasTextureBytes"])
        for key, invalid in (("titleAtlasMipCount", True), ("titleAtlasTextureBytes", False),
                             ("titleAtlasRuntimeBytes", True), ("titleAtlasReadable", 0), ("titleAtlasFormat", ["R8_UNorm"])):
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, "atlas measurement"):
                checked(dict(tour, **{key: invalid}))

    def test_release_rereads_native_art_even_if_a_receipt_claims_all_42(self):
        receipt = self.root / "evidence/v115/packages" / (replay.WINDOWS + ".json")
        original = pack.delivery.read_json(receipt)
        stale = dict(original)
        del stale["requiredArtPathGuids"]
        write(self.root, receipt, stale)
        with self.assertRaisesRegex(ValueError, "art inventory differs"):
            publish.plan_release(self.root, self.notes)
        write(self.root, receipt, original)
        natives = self.native_reports[self.root / original["nativeBuildReport"]["path"]]
        path = "Assets/Resources/Themes/glass/Art/illustration_L2.png"
        key = (path, original["requiredArtPathGuids"][path])
        natives["packedBytesByAsset"][key] = 0
        with self.assertRaisesRegex(ValueError, "Zero packed bytes"):
            publish.plan_release(self.root, self.notes)
        natives["assets"].remove(key)
        del natives["packedBytesByAsset"][key]
        with self.assertRaisesRegex(ValueError, "native art path and GUID"):
            publish.plan_release(self.root, self.notes)

    def test_frozen_sources_and_native_receipt_bound(self):
        extra = write(self.root, "DicePrototype/Assets/changed.txt", b"changed")
        with self.assertRaisesRegex(ValueError, "local changes"):
            publish.plan_release(self.root, self.notes)
        self.git("add", extra.relative_to(self.root).as_posix())
        self.git("commit", "--quiet", "-m", "Changed fixture source")
        with self.assertRaisesRegex(ValueError, "changed after freeze"):
            publish.plan_release(self.root, self.notes)
        self.git("revert", "--no-edit", "HEAD")
        raw = next((self.root / "evidence/v115/unity").glob("*.buildreport"))
        raw.write_bytes(b"changed evidence")
        with self.assertRaisesRegex(ValueError, "evidence has changed"):
            publish.plan_release(self.root, self.notes)

    def test_release_refuses_uncommitted_tools_and_unbound_local_review(self):
        tool = self.root / publish.RELEASE_TOOLS[0]
        previous = tool.read_bytes()
        tool.write_bytes(b"uncommitted change")
        with self.assertRaisesRegex(ValueError, "release target commit"):
            publish.plan_release(self.root, self.notes)
        tool.write_bytes(previous)
        local = write(self.root, "evidence/v115/review/local.md", b"Local evidence fixture")
        with self.assertRaisesRegex(ValueError, "V115 independent review SHA-256"):
            publish.plan_release(self.root, self.notes, review_path=local.relative_to(self.root))
        self.approvals["independentReview"]["report"] = replay.ref(self.root, local)
        write(self.root, "evidence/v115/review/approvals.json", self.approvals)
        write(self.root, self.notes, f"Notes\n<!-- V115 independent review SHA-256: {pack.delivery.sha(local)} -->".encode())
        self.git("commit", "-am", "Bind local review evidence")
        plan, _ = publish.plan_release(self.root, self.notes, review_path=local.relative_to(self.root))
        self.assertEqual(plan["independentReview"], replay.ref(self.root, local))
        write(self.root, pack.README, b"different archived README")
        self.git("commit", "-am", "Outdated packaged README fixture")
        with self.assertRaisesRegex(ValueError, "README in the archive"):
            publish.plan_release(self.root, self.notes, review_path=local.relative_to(self.root))

    def test_draft_retry_reuses_verified_assets_before_publishing(self):
        from unittest.mock import Mock
        plan, notes = publish.plan_release(self.root, self.notes)
        first, second = plan["assets"]
        asset = lambda a, i: {"name": a["name"], "size": a["bytes"], "id": i, "state": "uploaded"}
        one, two = asset(first, 1), asset(second, 2)
        release = {"id": 9, "tag_name": publish.TAG, "target_commitish": plan["target"], "name": publish.TITLE,
                   "body": notes, "prerelease": True, "draft": True, "assets": [one], "html_url": "fixture"}
        ready = dict(release, assets=[one, two])
        final = dict(ready, draft=False)
        server = Mock()
        server.find_release.return_value = release
        server.upload.return_value = two
        server.check_download.side_effect = lambda info, expected: expected["sha256"]
        server.json.side_effect = [ready, final, final]
        with patch.object(publish, "remote_refs", side_effect=[None, plan["target"]]):
            result = publish.execute(self.root, plan, notes, server)
        self.assertEqual(result["target"], plan["target"])
        self.assertEqual(server.upload.call_count, 1)
        self.assertEqual(server.check_download.call_count, 2)
        self.assertEqual(server.json.call_args_list[1].args[1], "PATCH")
        server.reset_mock()
        server.check_download.side_effect = ValueError("corrupt remote download")
        with patch.object(publish, "remote_refs", return_value=None), self.assertRaisesRegex(ValueError, "corrupt"):
            publish.execute(self.root, plan, notes, server)
        server.json.assert_not_called()

    def test_replay_requires_actual_theme_identity_exception_free_log_and_images(self):
        sub = self.replay_dir / "trace-01" / "glass"
        raw = sub / "tour.json"
        initial = pack.delivery.read_json(raw)
        for attr, bad in [("theme", "default"), ("isEditor", True), ("buildGuid", "x"), ("stepsSent", 0), ("logErrors", 1)]:
            with self.subTest(attr=attr):
                write(sub, raw.name, dict(initial, **{attr: bad}))
                with self.assertRaisesRegex(ValueError, "actual theme"):
                    replay.verify_index(self.root, self.replay_dir / "index.json", self.windows)
        write(sub, raw.name, initial)
        trace_path = self.trace_paths[0]
        trace = replay.validated_trace(trace_path)
        for marker in (b"W15_MISSING_ART glass/illustration_L3 default", b"W15_MISSING_ART glass/emblem_seal placeholder",
                       b"V11 missing theme title font: Themes/glass/Fonts/title"):
            write(sub, "Player.log", b"Unity player fixture\n" + marker + b"\nUnityEngine.Debug:Log(Object)\n")
            with self.subTest(marker=marker), self.assertRaisesRegex(ValueError, "Missing release art or title font"):
                replay.check_run(self.root, "glass", sub, self.windows, trace_path, trace, initial["playerDataPath"])
        write(sub, "Player.log", b"NullReferenceException: player callback failed")
        with self.assertRaisesRegex(ValueError, "Unity exception"):
            replay.verify_index(self.root, self.replay_dir / "index.json", self.windows)
        write(sub, "Player.log", b"Unity player fixture")
        Image.new("RGB", (32, 24), "blue").save(sub / "00-menu.png")
        with self.assertRaisesRegex(ValueError, "Screenshot dimensions"):
            replay.verify_index(self.root, self.replay_dir / "index.json", self.windows)

    def test_replay_binds_difficulty_records_and_requires_wins_for_publication(self):
        index_path = self.replay_dir / "index.json"
        index = pack.delivery.read_json(index_path)
        for group in index["traces"]:
            row = group["runs"][0]
            trace_path = self.root / group["trace"]["path"]
            trace = replay.validated_trace(trace_path)
            report = self.root / row["report"]["path"]
            original = pack.delivery.read_json(report)
            for field, bad in (("difficultyId", "D2"), ("clearedTierBefore", -1), ("clearedTierAfter", -1),
                               ("clearedTierBefore", False), ("clearedTierAfter", True),
                               ("rulesVersion", "p1.1.4"), ("artVersion", "art1.1.4")):
                write(report.parent, report.name, dict(original, **{field: bad}))
                with self.subTest(difficulty=row["difficultyId"], field=field), self.assertRaises(ValueError):
                    replay.check_run(self.root, row["theme"], report.parent, self.windows, trace_path, trace,
                                     index["playerDataPath"])
            write(report.parent, report.name, original)
        index["traces"].pop(1)
        write(self.replay_dir, "index.json", index)
        with self.assertRaisesRegex(ValueError, "Missing winning Windows replay for: D3"):
            publish.plan_release(self.root)
        index["traces"][0]["runs"].pop()
        write(self.replay_dir, "index.json", index)
        with self.assertRaisesRegex(ValueError, "theme group"):
            replay.verify_index(self.root, index_path, self.windows)

    def test_screenshot_sequence_and_visible_theme_differences(self):
        index_path = self.replay_dir / "index.json"
        index = pack.delivery.read_json(index_path)
        trace_path = self.trace_paths[0]
        trace = replay.validated_trace(trace_path)
        folder = self.replay_dir / "trace-01" / "glass"
        tour_path = folder / "tour.json"
        tour = pack.delivery.read_json(tour_path)
        def read_run():
            return replay.check_run(self.root, "glass", folder, self.windows, trace_path, trace, index["playerDataPath"])
        write(folder, "tour.json", dict(tour, images=tour["images"][:2] + tour["images"][-1:]))
        with self.assertRaisesRegex(ValueError, "phases reached"):
            read_run()
        write(folder, "tour.json", dict(tour, screenWidth=32, screenHeight=24))
        with self.assertRaisesRegex(ValueError, "1920x1080"):
            read_run()
        write(folder, "tour.json", tour)
        menu = folder / "00-menu.png"
        Image.new("RGB", replay.WINDOW_SIZE, "red").save(menu, compress_level=1)
        with self.assertRaisesRegex(ValueError, "Uniform screenshot"):
            read_run()
        with Image.open(self.replay_dir / "trace-01" / "default" / menu.name) as duplicate:
            duplicate.save(menu, compress_level=0)
        index["traces"][0]["runs"][-1] = read_run()
        write(self.replay_dir, "index.json", index)
        with self.assertRaisesRegex(ValueError, "identical menu pixels"):
            replay.verify_index(self.root, index_path, self.windows)

    def test_incomplete_capture_can_retry_same_destination_and_reuse_verified_result(self):
        target = self.replay_dir.with_name("retry")
        with patch.object(replay.subprocess, "run", side_effect=RuntimeError("interrupted")):
            with self.assertRaisesRegex(RuntimeError, "interrupted"):
                replay.collect(self.root, self.trace_paths, target, 2)
        self.assertFalse(target.exists())
        self.assertEqual(len(list(target.parent.glob("retry.attempt-*"))), 1)

        save_paths = set()
        run_order = []

        def capture(command, **kwargs):
            theme = command[command.index("--v11-replay-theme") + 1]
            folder = Path(command[command.index("--art073-capture") + 1])
            trace_path = Path(command[command.index("--art073-trace") + 1])
            run_order.append((trace_path, theme))
            saves = folder / "saves"
            self.assertNotIn(saves, save_paths)
            save_paths.add(saves)
            before = self.trace_paths.index(trace_path)
            self.assertTrue(saves.is_dir())
            if before == 0:
                self.assertEqual([], list(saves.iterdir()))
            else:
                expected = 2 if before == 1 else 4
                self.assertEqual((saves / "formal-records.json").read_bytes(),
                                 (f'{{"schema":1,"historicalHighestHandScore":"0","highestDifficultyCleared":{expected}}}\n').encode())
            shutil.copytree(self.replay_dir / folder.parent.name / theme, folder, dirs_exist_ok=True)
            tour = pack.delivery.read_json(folder / "tour.json")
            tour["playerDataPath"] = (Path(command[0]).parent / "DicePrototype_Data").as_posix()
            write(folder, "tour.json", tour)

        with patch.object(replay.subprocess, "run", side_effect=capture) as player:
            first = replay.collect(self.root, self.trace_paths, target, 2)
            self.assertEqual(player.call_count, len(replay.THEMES) + 2)
        self.assertEqual(run_order, [(self.trace_paths[0], theme) for theme in replay.THEMES] +
                         [(path, "default") for path in self.trace_paths[1:]])
        with patch.object(replay.subprocess, "run", side_effect=AssertionError("unexpected launch")):
            self.assertEqual(first, replay.collect(self.root, self.trace_paths, target, 2))
            with self.assertRaises(FileExistsError):
                replay.collect(self.root, self.trace_paths[::-1], target, 2)
        self.assertEqual(len(list(target.parent.glob("retry.attempt-*"))), 1)

    def test_unpack_checks_payload_and_requires_fresh_members(self):
        fresh = self.root / "r05-unpacked"
        fresh.mkdir()
        zip_path = self.root / "Releases" / pack.VERSION / replay.WINDOWS
        exe = replay.extract_verified(zip_path, self.windows, fresh)
        self.assertEqual("DicePrototype.exe", exe.name)
        with self.assertRaises(FileExistsError):
            replay.extract_verified(zip_path, self.windows, fresh)
        with self.assertRaisesRegex(ValueError, "ZIP differs"):
            replay.extract_verified(zip_path, dict(self.windows, sha256="0" * 64), fresh)


if __name__ == "__main__":
    unittest.main()
