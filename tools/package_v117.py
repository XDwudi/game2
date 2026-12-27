"""Create a local p1.1.7 player ZIP from a gated Unity build and its native .buildreport.

python tools/package_v117.py --platform windows --build-report evidence/v117/unity/build-windows-....json
Use --binary2text to select the installed Unity 6000.6.7f1 binary2text on another host.

Fonts, licenses, illustrations, the size comparison and the macOS seal are checked by the code of tools/package_v116.py.
New for p1.1.7: the eight-sided die must be in the build, and the golden samples must not.
"""
import argparse
import hashlib
import io
import json
import os
import plistlib
import re
import shutil
import struct
import subprocess
import tempfile
import zipfile
from pathlib import Path

if __package__:
    from . import v11_macos_seal as mac_seal
    from . import v117_delivery as delivery
    from .macos.v071.package_checks import macho_info
    from .package_v10 import SKIP
    from .package_v116 import (BINARY2TEXT, MANIFEST, PLAYER_THEMES, REQUIRED_LICENSES, TARGET, THEMES, V10_SIZE_BASELINE,
                               asset_guid, check_font_assets, contained, digest, fw09_size_report, license_bundle,
                               required_art_inventory)
    from .v11_build_report import read_native
else:
    import v11_macos_seal as mac_seal
    import v117_delivery as delivery
    from macos.v071.package_checks import macho_info
    from package_v10 import SKIP
    from package_v116 import (BINARY2TEXT, MANIFEST, PLAYER_THEMES, REQUIRED_LICENSES, TARGET, THEMES, V10_SIZE_BASELINE,
                              asset_guid, check_font_assets, contained, digest, fw09_size_report, license_bundle,
                              required_art_inventory)
    from v11_build_report import read_native

__all__ = ("MANIFEST", "PLAYER_THEMES", "REQUIRED_LICENSES", "THEMES", "V10_SIZE_BASELINE")

ROOT = delivery.ROOT
VERSION = delivery.VERSION
RELEASE = delivery.RELEASE
TOP = "DicePrototype-" + RELEASE
GATE = delivery.GATE
README = delivery.texts.GUIDE
UNSETTLED = delivery.texts.UNSETTLED
LINE = delivery.evidence.LINE
BUILDS = f"Builds/{LINE}"
PACKAGES = f"evidence/{LINE}/packages"
BUILD_SCHEMA = LINE + "-player-build-1"
PACKAGE_SCHEMA = LINE + "-player-package-1"

# The eight-sided die (docs/specs/v117/A2_NOTES.md; DieModel117.Eight loads the model by name from Resources). The model names
# its body and its eight numerals by GUID; they come from these two meshes. There are no numeral pictures: the numerals are
# meshes, and body and numerals are painted by the shader the six-sided dice use too.
D8_MODEL = "Assets/Art/Art117/Resources/DieModel117_d8.asset"
D8_BODY = "Assets/Art/Art117/Dice/dice_body_d8_v117.fbx"
D8_NUMERALS = "Assets/Art/Art117/Dice/dice_numerals_v117.fbx"
D8_SHADER = "Assets/Game/Runtime/Shaders/Dice114Body.shader"


def required_d8_inventory(root, packed_bytes_by_asset):
    """Require native object data for everything the eight-sided die is drawn with, by asset path and meta GUID."""
    project = root / "DicePrototype"
    required = {}
    for path in (D8_MODEL, D8_BODY, D8_NUMERALS, D8_SHADER):
        source = project / path
        if not source.is_file() or not Path(str(source) + ".meta").is_file():
            raise ValueError("Missing eight-sided die source or meta: " + path)
        required[path] = asset_guid(source)
    model = (project / D8_MODEL).read_text(encoding="utf-8-sig")
    reference = r"\{fileID: -?[1-9]\d*, guid: ([0-9a-f]{32}), type: 3\}"
    body = re.findall(r"^  body: " + reference + r"$", model, re.M)
    numerals = re.findall(r"^  - " + reference + r"$", model, re.M)
    if body != [required[D8_BODY]] or numerals != [required[D8_NUMERALS]] * 8:
        raise ValueError("The eight-sided model does not use the listed body and eight numerals")
    for path, guid in required.items():
        size = packed_bytes_by_asset.get((path, guid))
        if size is None:
            raise ValueError("The build lacks the eight-sided die, path and GUID: " + path)
        if size <= 0:
            raise ValueError("Zero packed bytes for the eight-sided die: " + path)
    return required


def check_samples_excluded(root, packed, loose):
    """No golden or control file of any version is in the build: not as a packed asset (path or GUID), not as a loose file
    (name or bytes). Returns the names of the files looked for."""
    folder = root / delivery.DATA
    config = Path(delivery.CONFIG).name
    samples = sorted(p for p in folder.iterdir() if p.is_file() and p.suffix != ".meta" and p.name != config)
    if not {Path(delivery.GOLDEN).name, Path(delivery.GOLDEN_FUNCTIONS).name} <= {p.name for p in samples}:
        raise ValueError("Both V1.1.7 golden files must be there to be excluded")
    paths, guids = {p.casefold() for p, _ in packed}, {guid for _, guid in packed}
    names, hashes = {Path(p).name.casefold() for p in loose}, set(loose.values())
    for sample in samples:
        asset = sample.relative_to(root / "DicePrototype").as_posix().casefold()
        if (asset in paths or asset_guid(sample) in guids or sample.name.casefold() in names or delivery.sha(sample) in hashes
                or any(p.rsplit("/", 1)[-1] == sample.name.casefold() for p in paths)):
            raise ValueError("The player contains a sample file: " + sample.name)
    return [p.name for p in samples]


def player_guide(root):
    data = (root / README).read_bytes()
    if not data.strip() or UNSETTLED in data.decode("utf-8-sig"):
        raise ValueError(f"{README} is empty or still has numbers marked {UNSETTLED}")
    return data


def verify_gate(root, gate, report):
    identity = json.loads(report["identity"])
    if gate.get("schema") != delivery.GATE_SCHEMA or identity != gate["identity"]:
        raise ValueError(f"Build proof does not match the frozen {RELEASE} delivery gate")
    delivery.check_identity(identity)
    if (identity["sourceCommit"] != gate["sourceCommit"] or report["unity"] != identity["unityEditorVersion"]
            or report["gateSha256"] != delivery.sha(root / GATE)):
        raise ValueError(f"Build proof does not match the frozen {RELEASE} delivery gate")
    tests = gate["tests"]
    keys = [(t["mode"], t.get("resolution")) for t in tests]
    if len(keys) != 3 or set(keys) != {("EditMode", None), *(("PlayMode", r) for r in delivery.RESOLUTIONS)}:
        raise ValueError("Gate must cover EditMode and both PlayMode GameViews")
    files = {f["path"]: f["sha256"] for f in gate["files"]}
    if len(files) != len(gate["files"]):
        raise ValueError("Duplicate file in frozen gate")
    for path, name in ((delivery.CONFIG, "contentConfigSha256"), (delivery.GOLDEN, "goldenCaseSetSha256"),
                       (delivery.GOLDEN_FUNCTIONS, "goldenFunctionSetSha256")):
        if not files.get(path) == identity[name] == delivery.sha(root / path):
            raise ValueError("Configuration or golden file differs from the frozen build: " + path)
    if files.get(MANIFEST) != delivery.sha(root / MANIFEST):
        raise ValueError("Font manifest differs from the frozen build")
    for name in ("hosts", "matrix", "pdbAudit"):
        record = gate.get(name, {})
        if not record.get("path") or files.get(record["path"]) != record.get("sha256"):
            raise ValueError("Missing frozen " + name)
        delivery.evidence.check_ref(root, record)
    host_refs = delivery.evidence.verify_hosts(root, contained(root, gate["hosts"]["path"]), gate["sourceCommit"])
    # The matrix must bind the same assemblies and sources as the complete EditMode run.
    edit = next(t for t in tests if t["mode"] == "EditMode")
    baseline = delivery.read_json(contained(root, edit["binding"]["path"]))["finished"]
    matrix_refs = delivery.evidence.verify_theme_matrices(
        root, contained(root, gate["matrix"]["path"]), gate["sourceCommit"], identity["contentConfigSha256"],
        sorted(baseline["files"], key=lambda f: f["path"]), sorted(baseline["assemblies"], key=lambda a: a["name"]),
        delivery.verify_nunit)
    if any(files.get(r["path"]) != r["sha256"] for r in host_refs + matrix_refs):
        raise ValueError("Host or resolution evidence differs from the build gate")
    for test in tests:
        mode = test["mode"]
        count = gate["expectedCounts"][mode]
        inventory_file = contained(root, delivery.discovery(mode))
        if files.get(delivery.discovery(mode)) != delivery.sha(inventory_file):
            raise ValueError("Discovery file differs from the frozen gate: " + mode)
        inventory = delivery.read_json(inventory_file)
        discovered = delivery.validate_discovery(inventory, mode, count)
        delivery.verify_discovery_assemblies(inventory, baseline["assemblies"])
        if sorted(discovered) != sorted(test["names"]):
            raise ValueError("Gate test names differ from the frozen discovery: " + mode)
        if (test["passed"] != count or len(set(test["names"])) != count or len(test["names"]) != count
                or gate["editModePassed" if mode == "EditMode" else "playModePassed"] != count):
            raise ValueError("Incomplete gated suite: " + mode)
        for ref in (test["report"], test["binding"]):
            if files.get(ref["path"]) != ref["sha256"] or delivery.sha(contained(root, ref["path"])) != ref["sha256"]:
                raise ValueError("Stale test evidence: " + ref["path"])
        path = contained(root, test["report"]["path"])
        if delivery.verify_nunit(path, mode, count, root)["names"] != sorted(test["names"]):
            raise ValueError("Gate test names differ from executed cases")
        if mode == "PlayMode" and delivery.measured_resolution(path) != test["resolution"]:
            raise ValueError("Gated resolution differs from actual NUnit evidence")
    return identity


def windows_executable(path):
    with path.open("rb") as stream:
        header = stream.read(64)
        if len(header) != 64 or header[:2] != b"MZ":
            raise ValueError("Missing Windows PE header")
        stream.seek(struct.unpack_from("<I", header, 60)[0])
        if stream.read(6) != b"PE\0\0\x64\x86":
            raise ValueError("Windows player executable is not x64")


def universal_binaries(actual, app):
    native = []
    for name, path in actual.items():
        info = macho_info(path)
        if info is not None:
            if sorted(info["architectures"]) != ["arm64", "x86_64"]:
                raise ValueError("Non-Universal Mac binary: " + name)
            native.append(name)
    if len([name for name in native if Path(name).parent.as_posix() == app + "/Contents/MacOS"]) != 1:
        raise ValueError("Missing or ambiguous Universal main executable")
    return sorted(native)


def build_inputs(root, platform, proof, native):
    output_rel, target, native_target, profile, _ = TARGET[platform]
    output = (root / BUILDS / output_rel).resolve()
    directory = output.parent
    if (proof.get("schema") != BUILD_SCHEMA or proof["result"] != "Succeeded" or proof["errors"] != 0
            or native["buildResult"] != "1" or native["totalErrors"] != "0" or native["platformName"] != native_target
            or not re.fullmatch("[0-9a-f]{32}", proof["buildGuid"]) or proof["buildGuid"] == "0" * 32
            or native["buildGUID"] != proof["buildGuid"] or int(native["totalSize"]) != proof["bytes"]
            or proof["bytes"] <= 0 or proof["platform"] != target or Path(proof["output"]).resolve() != output
            or Path(native["outputPath"]).resolve() != output or proof["profile"] != native["buildProfilePath"]
            or proof["profile"] != "Assets/Settings/BuildProfiles/" + profile + ".asset"):
        raise ValueError("Native BuildReport does not match the selected player build")

    def shipped(relative):
        return not any(part.endswith(SKIP) for part in relative.parts)

    rows = {}
    for path_str, size in native["files"].items():
        path = Path(path_str).resolve()
        if not path.is_relative_to(directory):
            raise ValueError("Unexpected native output location: " + path_str)
        rel = path.relative_to(directory)
        if shipped(rel):
            if rel.as_posix() in rows:
                raise ValueError("Duplicate player output: " + path_str)
            rows[rel.as_posix()] = size
    checksums = {f["path"]: f["sha256"] for f in proof["playerFiles"]}
    actual = {p.relative_to(directory).as_posix(): p for p in directory.rglob("*")
              if p.is_file() and shipped(p.relative_to(directory))}
    if (not rows or set(rows) != set(actual) or set(rows) != set(checksums)
            or len(checksums) != len(proof["playerFiles"])):
        raise ValueError("Player directory, native file inventory and build-time hashes differ")
    if any(actual[name].stat().st_size != size for name, size in rows.items()):
        raise ValueError("Player file size changed after build")
    if platform == "macos":
        return actual, checksums, universal_binaries(actual, output.name)
    if output.name not in actual:
        raise ValueError("Missing Windows player executable")
    windows_executable(output)
    return actual, checksums, []


def write_archive(path, files, checksums, additions, executables):
    if set(files) & set(additions):
        raise ValueError("Player contains a reserved package member")
    all_names = sorted([*files, *additions])
    if len(set(name.casefold() for name in all_names)) != len(all_names):
        raise ValueError("Case-insensitive ZIP member collision")
    members = {}
    with zipfile.ZipFile(path, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for name in all_names:
            info = zipfile.ZipInfo(TOP + "/" + name)  # Fixed DOS epoch and Unix modes on every host.
            info.create_system = 3
            info.external_attr = (0o100755 if name in executables else 0o100644) << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            expected = checksums[name] if name in files else digest(additions[name])
            source = files[name].open("rb") if name in files else io.BytesIO(additions[name])
            with source, archive.open(info, "w", force_zip64=True) as target:
                h = hashlib.sha256()
                while chunk := source.read(1024 * 1024):
                    h.update(chunk)
                    target.write(chunk)
            if h.hexdigest() != expected:
                raise ValueError("Player bytes differ from the build-time hash: " + name)
            members[info.filename] = expected
    with zipfile.ZipFile(path) as archive:
        if archive.namelist() != list(members):
            raise ValueError("Archive member inventory mismatch")
        for name, expected in members.items():
            with archive.open(name) as stream:
                if hashlib.file_digest(stream, "sha256").hexdigest() != expected:
                    raise ValueError("ZIP readback differs from player: " + name)
    return members


def prepare_macos(staging, files, checksums, executables, licenses, binary2text):
    app = staging / "DicePrototype.app"
    contents = app / "Contents"
    prefix = "DicePrototype.app/Contents/"
    staged = {}
    for name, source in files.items():
        if not name.startswith(prefix):
            raise ValueError("Unexpected output outside the macOS app: " + name)
        path = staging / name
        path.parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(source, path)
        if delivery.sha(path) != checksums[name]:
            raise ValueError("Player bytes differ from the build-time hash: " + name)
        staged[name] = path

    info = (contents / "Info.plist").read_bytes()
    plist = plistlib.loads(info)
    # The version Finder shows is the bundleVersion of ProjectSettings.asset and must be the release version.
    if plist.get("CFBundleShortVersionString") != RELEASE[1:]:
        raise ValueError("macOS bundle version " + str(plist.get("CFBundleShortVersionString")) + " is not " + RELEASE[1:])
    main_file = "MacOS/" + plist["CFBundleExecutable"]
    seal_bytes = (contents / mac_seal.SEAL).read_bytes()
    original = plistlib.loads(seal_bytes)
    if prefix + main_file not in executables:
        raise ValueError("Bundle metadata does not name the built Universal main executable")
    code_before = mac_seal.code_signatures(contents / main_file, {1: info, 3: seal_bytes})
    # Unity copies its launcher input onto the signing target. Keep the frozen build out of its write scope.
    native_launcher = staging / "original-launcher"
    shutil.copyfile(contents / main_file, native_launcher)
    hashes = dict(checksums)
    license_dir = contents / "Resources/Licenses"
    license_dir.mkdir()  # Reserved: a build-time license directory cannot be silently overwritten.
    for name, data in licenses.items():
        path = license_dir / name
        path.write_bytes(data)
        rel = path.relative_to(staging).as_posix()
        staged[rel] = path
        hashes[rel] = digest(data)

    signer = mac_seal.sign_bundle(app, binary2text, native_launcher)
    if set(staged) != {p.relative_to(staging).as_posix() for p in app.rglob("*") if p.is_file()}:
        raise ValueError("Signer changed the staged player inventory")
    main_after, code_after, sealed = mac_seal.verify_bundle(app, {name.removeprefix(prefix) for name in executables})
    if (main_file != main_after or any(code_before[cpu][1] != code_after[cpu][1] for cpu in code_before)
            or any(original[key] != sealed[key] for key in ("rules", "rules2"))):
        raise ValueError("Signer changed the player's executable code or original resource rules")
    for name in (main_file, mac_seal.SEAL):
        hashes[prefix + name] = delivery.sha(staged[prefix + name])
    proof = {"signer": signer, "type": "ad-hoc", "mainExecutable": prefix + main_file,
             "nativeExecutableSha256": checksums[prefix + main_file], "signedExecutableSha256": hashes[prefix + main_file],
             "nativeCodeResourcesSha256": digest(seal_bytes), "signedCodeResourcesSha256": hashes[prefix + mac_seal.SEAL],
             "sealedFiles": len(sealed["files"]), "sealedFiles2": len(sealed["files2"]),
             "mainCodeDirectoryHashes": {"x86_64": code_after[0x01000007][0].hex(),
                                         "arm64": code_after[0x0100000C][0].hex()}}
    return staged, hashes, proof


def package(root, platform, proof_path, binary2text):
    report = delivery.read_json(proof_path)
    identity = verify_gate(root, delivery.read_json(root / GATE), report)
    subprocess.run(["git", "merge-base", "--is-ancestor", identity["sourceCommit"], "HEAD"], cwd=root, check=True)
    native_path = contained(root, report["nativeBuildReport"]["path"])
    if native_path.suffix != ".buildreport" or delivery.sha(native_path) != report["nativeBuildReport"]["sha256"]:
        raise ValueError("Native Unity BuildReport has changed")
    native = read_native(native_path, binary2text)
    files, checksums, executables = build_inputs(root, platform, report, native)
    required_art = required_art_inventory(root, native["packedBytesByAsset"])
    required_d8 = required_d8_inventory(root, native["packedBytesByAsset"])
    excluded = check_samples_excluded(root, native["assets"], checksums)
    fonts, forbidden_names, forbidden_hashes = check_font_assets(root, native["assets"], checksums)
    if any(Path(p).name.casefold() in forbidden_names or sha in forbidden_hashes for p, sha in checksums.items()):
        raise ValueError("Player contains a loose title font source")
    licenses = license_bundle(root, fonts)
    additions = {"开始游玩.txt": player_guide(root)}
    additions.update({"Licenses/" + name: content for name, content in licenses.items()})
    name = f"{TOP}-{TARGET[platform][-1]}.zip"
    archive = root / "Releases" / RELEASE / name
    receipt = root / PACKAGES / (name + ".json")
    archive.parent.mkdir(parents=True, exist_ok=True)
    receipt.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=archive.parent) as zip_temp, tempfile.TemporaryDirectory(dir=receipt.parent) as proof_temp:
        pending = Path(zip_temp) / name
        seal_proof = None
        if platform == "macos":
            files, checksums, seal_proof = prepare_macos(Path(zip_temp), files, checksums, executables, licenses, binary2text)
        members = write_archive(pending, files, checksums, additions, executables)
        proof = {"schema": PACKAGE_SCHEMA, "package": name, "platform": platform, "identity": identity,
                 "bytes": pending.stat().st_size, "sha256": delivery.sha(pending), "members": len(members),
                 "files": members, "gateSha256": report["gateSha256"], "buildGuid": report["buildGuid"],
                 "buildReport": delivery.evidence.ref(root, proof_path), "nativeBuildReport": report["nativeBuildReport"],
                 "packedGroups": native["packedGroups"], "packedObjects": native["packedObjects"],
                 "playModeResolutions": list(delivery.RESOLUTIONS),
                 "requiredArtPathGuids": required_art, "requiredEightSidedPathGuids": required_d8,
                 "excludedSampleFiles": excluded,
                 "fontSizeReport": fw09_size_report(root, platform, native, pending.stat().st_size),
                 "excludedTitleSourceFiles": sorted(forbidden_names),
                 "liberationSansIncluded": any(f["packageFile"] == "LiberationSans-OFL.txt" for f in fonts),
                 "fontLicenses": sorted(licenses), "universalBinaries": executables,
                 "macOSLaunch": "未验证" if platform == "macos" else "不适用"}
        if seal_proof is not None:
            proof["macOSResourceSeal"] = seal_proof
        draft = Path(proof_temp) / receipt.name
        draft.write_text(json.dumps(proof, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        # If interrupted between the two file publications, a retry rebuilds/reads back the ZIP
        # and fills the missing side. A different archive or receipt is never overwritten.
        if receipt.exists() and delivery.read_json(receipt) != proof:
            raise FileExistsError("Existing package receipt differs: " + str(receipt))
        try:
            os.link(pending, archive)
        except FileExistsError:
            if delivery.sha(archive) != proof["sha256"]:
                raise FileExistsError("Existing player archive differs: " + str(archive))
        try:
            os.link(draft, receipt)
        except FileExistsError:
            if delivery.read_json(receipt) != proof:
                raise FileExistsError("Existing package receipt differs: " + str(receipt))
    return proof


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--platform", required=True, choices=TARGET)
    parser.add_argument("--build-report", required=True, help="Repository-relative Unity build proof JSON")
    parser.add_argument("--binary2text", default=BINARY2TEXT)
    args = parser.parse_args()
    proof = package(ROOT, args.platform, contained(ROOT, args.build_report), args.binary2text)
    print(json.dumps({k: proof[k] for k in ("package", "bytes", "sha256", "members")}))


if __name__ == "__main__":
    main()
