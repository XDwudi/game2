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
from unittest.mock import Mock, call, patch

from tools import package_v116 as pack
from tools import v11_build_report as native
from tools import publish_v116_release as publish
from tools import replay_v116 as replay


def write(root, name, data):
    path = root / name
    path.parent.mkdir(parents=True, exist_ok=True)
    if isinstance(data, dict):
        data = json.dumps(data).encode()
    path.write_bytes(data)
    return path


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
        images = [f"{directory}/illustration_{kind}.png" for kind in ("L1", "L2", "L3", "L4", "L5", "L6", "L7")]
        endless = "Assets/Art/Art11/Endless" if theme == "default" else directory
        images.append(f"{endless}/illustration_endless.png")
        for path in [*images, f"Assets/Resources/MenuArt17/{theme}.png"]:
            guid = hashlib.md5(path.encode()).hexdigest()
            write(root, "DicePrototype/" + path, b"fixture source for native pack inventory")
            write(root, "DicePrototype/" + path + ".meta", f"guid: {guid}\n".encode())
            packed.add((path, guid))
    return packed


def fixture_gate(root, commit="a" * 40):
    identity = dict(sourceCommit=commit, releaseVersion=pack.VERSION, contentConfigVersion=pack.VERSION,
                    saveSchemaVersion=12, artVersion="art1.1.6", backend="Mono", unityEditorVersion="6000.6.7f1")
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
            inventory = write(root, f"evidence/v116/unity/discovery-{mode}.json",
                              dict(mode=mode, unity="6000.6.7f1", names=names, assemblies=assemblies))
            files.append(evidence.ref(root, inventory))
        filename = f"evidence/v116/unity/{resolution or 'edit'}.xml"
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
        log_ref = evidence.ref(root, write(root, f"evidence/v116/hosts/{kind}.log", log))
        host_runs[kind] = {"log": log_ref, "passed": 1}
        files.append(log_ref)
        if kind != "python":
            results = write(root, f"evidence/v116/hosts/{kind}.json",
                            {"passed": 1, "failed": 0, "results": [{"result": "Passed"}]})
            host_runs[kind]["results"] = evidence.ref(root, results)
            files.append(host_runs[kind]["results"])
    hosts = evidence.ref(root, write(root, "evidence/v116/hosts/hosts.json", dict(sourceCommit=commit, runs=host_runs)))
    matrix = evidence.ref(root, write(root, "evidence/v116/unity/matrix.json", {}))
    pdb = evidence.ref(root, write(root, "evidence/v116/unity/pdb.json", {}))
    files.extend([hosts, matrix, pdb])
    identity["contentConfigSha256"] = "b" * 64
    gate = {"schema": "v116-build-gate-1", "identity": identity, "sourceCommit": identity["sourceCommit"],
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


def build(root, platform, packed, identity, bundle_version="1.1.6"):
    rel, target, native_target, profile, _ = pack.TARGET[platform]
    output = root / "Builds/v116" / rel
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
    report = {"schema": "v116-player-build-1", "buildGuid": guid, "result": "Succeeded", "platform": target,
              "profile": f"Assets/Settings/BuildProfiles/{profile}.asset", "errors": 0, "output": str(output),
              "bytes": sum(p.stat().st_size for p in files), "identity": json.dumps(identity), "unity": "6000.6.7f1",
              "gateSha256": pack.delivery.sha(root / pack.GATE),
              "playerFiles": [{"path": p.relative_to(output.parent).as_posix(), "sha256": pack.delivery.sha(p)} for p in files]}
    data = {"buildGUID": guid, "buildResult": "1", "totalErrors": "0", "outputPath": str(output),
            "totalSize": str(report["bytes"]), "buildProfilePath": report["profile"], "platformName": native_target,
            "assets": packed, "packedBytesByAsset": {asset: 31 for asset in packed},
            "files": {str(p): p.stat().st_size for p in files}, "packedObjects": len(packed), "packedGroups": 1}
    native_file = "evidence/v116/unity/test-" + platform + ".buildreport"
    path = write(root, native_file, b"test input for the mocked binary2text boundary")
    report["nativeBuildReport"] = {"path": native_file, "sha256": pack.delivery.sha(path)}
    return write(root, native_file + ".json", report), data, files


def mock_resolution_matrix(case):
    evidence = pack.delivery.evidence
    case.enterContext(patch.object(evidence, "verify_theme_matrices",
                                   side_effect=lambda root, path, *_: [evidence.ref(root, path)]))


class Package116Tests(unittest.TestCase):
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
                    self.assertEqual(len(verified["requiredArtPathGuids"]), 54)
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
                    receipt = self.root / "evidence/v116/packages" / (path.name + ".json")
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
            self.assertFalse(list((self.root / "evidence/v116/packages").glob("*.json")))

    def test_mac_package_rejects_a_bundle_version_that_is_not_the_release(self):
        # p1.1.6 L2: p1.1.1 shipped a macOS bundle that Finder showed as 1.1.0.
        gate = fixture_gate(self.root)
        write(self.root, pack.README, b"player guide")
        report, native_report, _ = build(self.root, "macos", self.assets, gate["identity"], bundle_version="1.1.0")
        with (patch.object(pack, "read_native", return_value=native_report), patch.object(pack.subprocess, "run"),
              patch.object(pack.mac_seal, "sign_bundle", side_effect=fixture_sign), self.assertRaisesRegex(ValueError, "bundle version 1.1.0 is not 1.1.6")):
            pack.package(self.root, "macos", report, "mock")
        self.assertFalse(list((self.root / "evidence/v116/packages").glob("*.json")))
    def test_mac_seal_rechecks_actual_bytes_and_rejects_an_omit_rule(self):
        gate = fixture_gate(self.root)
        build(self.root, "macos", self.assets, gate["identity"])
        app = self.root / "Builds/v116/macOS/DicePrototype.app"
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
                     "Assets/Resources/Themes/swiss/Art/illustration_L6.png",
                     "Assets/Resources/Themes/sancai/Art/illustration_L7.png",
                     "Assets/Resources/Themes/glass/Art/illustration_endless.png",
                     "Assets/Art/Art11/Endless/illustration_endless.png"):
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


class Publication116Tests(unittest.TestCase):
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
        write(self.root, "evidence/v116/review/final.md", b"Independent W25 review fixture")
        for tool in publish.RELEASE_TOOLS:
            write(self.root, tool, b"fixture tool source")
        glossary = "tools/v11_text/glossary_rules.json"
        write(self.root, glossary, (pack.ROOT / glossary).read_bytes())
        write(self.root, pack.delivery.CONFIG, {"handDefinitions": [{"id": "pair"}],
                                                "colorDefinitions": [{"id": "all_red"}],
                                                "enchantments": [{"id": "none"}]})
        for name in publish.CP1_DOCS:
            write(self.root, name, (pack.ROOT / name).read_bytes())
        for name in publish.REPLAY_INPUTS:
            write(self.root, name, (pack.ROOT / name).read_bytes())
        self.git("init", "-q", "-b", "codex/v1.1.6")
        # publish.plan_release invokes Git directly. Match the real repository's binary-stable
        # checkout in this disposable fixture too, including its mixture of LF and CRLF JSON.
        self.git("config", "--local", "core.autocrlf", "false")
        self.git("remote", "add", "origin", publish.previous.REMOTE)
        self.git("add", "DicePrototype", "docs", "tools", "evidence/v116/review/final.md", *publish.REPLAY_INPUTS)
        self.git("commit", "--quiet", "-m", "Synthetic fixture only")
        commit = publish.git(self.root, "rev-parse", "HEAD")
        gate = fixture_gate(self.root, commit)
        evidence = pack.delivery.evidence
        review_dir = "evidence/v116/review/"
        # Use the committed CP1 inventory. The Git history is checked by test_v116_delivery.
        folder = self.root / evidence.CP1_FOLDER
        decision = folder / "CP1_DECISION.md"
        review_pack = folder / "CP1_REVIEW.md"
        cp1_index = folder / "CP1_INDEX.json"
        self.enterContext(patch.object(evidence, "cp1_snapshot", return_value={
            entry["asset"]: entry["sha256"] for entry in evidence.load(cp1_index)["files"]}))
        self.approvals = {
            "version": pack.VERSION,
            "cp1": dict(status="approved", authority="user", at="2026-12-19", decision=evidence.ref(self.root, decision),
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
        self.windows = pack.delivery.read_json(self.root / "evidence/v116/packages" / (replay.WINDOWS + ".json"))
        # Playback is validated independently by replay_v116. This fixture checks that a refusal blocks release.
        self.replay_check = self.enterContext(patch.object(replay, "verify_index", return_value={"fixture": True}))

    def test_release_requires_both_wins_and_propagates_replay_failures(self):
        self.replay_check.side_effect = ValueError("missing replay route")
        with self.assertRaisesRegex(ValueError, "missing replay route"):
            publish.plan_release(self.root, self.notes)
        self.assertEqual(self.replay_check.call_args.kwargs["required_wins"], ("D1", "D3"))

    def test_all_nine_replay_inputs_are_bound_to_target_and_frozen_source(self):
        self.assertEqual(len(set(publish.REPLAY_INPUTS)), 9)
        self.assertEqual(publish.REPLAY_INPUTS[-1], "evidence/v116/balance/w9_config_diff.json")
        for name in publish.REPLAY_INPUTS:
            path = self.root / name
            original = path.read_bytes()
            path.write_bytes(original + b" ")
            with self.subTest(local=name), self.assertRaisesRegex(ValueError, "release target commit"):
                publish.plan_release(self.root, self.notes)
            path.write_bytes(original)
        # Neither a changed replay nor an edited diff can be legitimized by committing it after the build.
        for name in (publish.REPLAY_INPUTS[0], publish.REPLAY_INPUTS[-1]):
            path = self.root / name
            original = path.read_bytes()
            path.write_bytes(original + b" ")
            self.git("commit", "-am", "Changed fixture replay input")
            with self.subTest(committed=name), self.assertRaisesRegex(ValueError, "changed after freeze"):
                publish.plan_release(self.root, self.notes)
            path.write_bytes(original)
            self.git("commit", "-am", "Restore fixture replay input")
        self.replay_check.assert_not_called()

    def test_untracked_replay_is_not_a_release_input_even_if_bytes_match(self):
        name = publish.REPLAY_INPUTS[1]
        self.git("rm", "--cached", "--", name)
        self.assertTrue((self.root / name).is_file())
        with self.assertRaisesRegex(ValueError, "release target commit"):
            publish.plan_release(self.root, self.notes)
        self.replay_check.assert_not_called()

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

    def test_release_rereads_native_art_even_if_a_receipt_claims_all_54(self):
        receipt = self.root / "evidence/v116/packages" / (replay.WINDOWS + ".json")
        original = pack.delivery.read_json(receipt)
        stale = dict(original)
        del stale["requiredArtPathGuids"]
        write(self.root, receipt, stale)
        with self.assertRaisesRegex(ValueError, "art inventory differs"):
            publish.plan_release(self.root, self.notes)
        write(self.root, receipt, original)
        natives = self.native_reports[self.root / original["nativeBuildReport"]["path"]]
        path = "Assets/Resources/Themes/glass/Art/illustration_L7.png"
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
        raw = next((self.root / "evidence/v116/unity").glob("*.buildreport"))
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
        local = write(self.root, "evidence/v116/review/local.md", b"Local evidence fixture")
        with self.assertRaisesRegex(ValueError, "V116 independent review SHA-256"):
            publish.plan_release(self.root, self.notes, review_path=local.relative_to(self.root))
        self.approvals["independentReview"]["report"] = replay.ref(self.root, local)
        write(self.root, "evidence/v116/review/approvals.json", self.approvals)
        write(self.root, self.notes, f"Notes\n<!-- V116 independent review SHA-256: {pack.delivery.sha(local)} -->".encode())
        self.git("commit", "-am", "Bind local review evidence")
        plan, _ = publish.plan_release(self.root, self.notes, review_path=local.relative_to(self.root))
        self.assertEqual(plan["independentReview"], replay.ref(self.root, local))
        write(self.root, pack.README, b"different archived README")
        self.git("commit", "-am", "Outdated packaged README fixture")
        with self.assertRaisesRegex(ValueError, "README in the archive"):
            publish.plan_release(self.root, self.notes, review_path=local.relative_to(self.root))

    def test_draft_retry_reuses_verified_assets_before_publishing(self):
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
        with patch.object(publish, "remote_refs", side_effect=[None, None, plan["target"]]) as refs:
            result = publish.execute(self.root, plan, notes, server)
        self.assertEqual(refs.call_count, 3)
        self.assertEqual(result["target"], plan["target"])
        self.assertEqual(server.upload.call_count, 1)
        self.assertEqual(server.check_download.call_count, 2)
        self.assertEqual(server.json.call_args_list[1].args[1], "PATCH")
        server.reset_mock()
        server.check_download.side_effect = ValueError("corrupt remote download")
        with patch.object(publish, "remote_refs", return_value=None), self.assertRaisesRegex(ValueError, "corrupt"):
            publish.execute(self.root, plan, notes, server)
        server.json.assert_not_called()


class DraftTarget116Tests(unittest.TestCase):
    def setUp(self):
        self.target = "a" * 40
        self.other = "b" * 40
        self.plan = {"branch": "codex/v1.1.6", "target": self.target,
                     "assets": [{"name": "fixture.zip", "bytes": 10, "sha256": "c" * 64}]}
        self.draft = {"id": 9, "tag_name": publish.TAG, "target_commitish": self.target,
                      "name": publish.TITLE, "body": "notes", "prerelease": True, "draft": True,
                      "assets": [{"name": "fixture.zip", "size": 10, "id": 1, "state": "uploaded"}]}
        self.branch = f"{self.target}\trefs/heads/{self.plan['branch']}\n"
        self.tag = f"{self.target}\trefs/tags/{publish.TAG}\n"

    def check_rejected(self, initial_refs, latest_refs, latest_draft, error):
        server = Mock()
        server.find_release.return_value = self.draft
        server.check_download.return_value = self.plan["assets"][0]["sha256"]
        server.json.return_value = latest_draft
        with patch.object(publish, "git", side_effect=[initial_refs, latest_refs]), self.assertRaisesRegex(ValueError, error):
            publish.execute(pack.ROOT, self.plan, "notes", server)
        server.check_download.assert_called_once()
        # Only the last GET is allowed. A post-publication failure would already have sent PATCH.
        self.assertEqual(server.json.call_args_list, [call(publish.API + "/releases/9")])

    def test_draft_target_must_still_match_after_download_even_with_an_existing_tag(self):
        for refs in (self.branch, self.branch + self.tag):
            for changed in (dict(self.draft, target_commitish=self.other), dict(self.draft, id=99),
                            {k: v for k, v in self.draft.items() if k != "target_commitish"}):
                with self.subTest(refs=refs, changed=changed):
                    self.check_rejected(refs, refs, changed, "Draft changed")

    def test_branch_and_tag_must_still_match_after_download(self):
        for initial, latest, error in (
            (self.branch, "", "remote branch"),
            (self.branch, self.branch.replace(self.target, self.other), "remote branch"),
            (self.branch, self.branch + self.tag.replace(self.target, self.other), "different commit"),
            (self.branch + self.tag, self.branch + self.tag + f"{self.other}\trefs/tags/{publish.TAG}^{{}}\n", "different commit"),
            (self.branch, self.branch + self.tag, "tag changed"),
            (self.branch + self.tag, self.branch, "tag changed"),
        ):
            with self.subTest(initial=initial, latest=latest):
                self.check_rejected(initial, latest, self.draft, error)
