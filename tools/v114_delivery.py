"""Bind real Unity evidence to a frozen source commit; never invent test status."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET
if __package__:
    from .quality_check import check_nunit
    from . import v114_release_evidence as evidence
else:
    from quality_check import check_nunit
    import v114_release_evidence as evidence

ROOT = Path(__file__).resolve().parents[1]
SCOPES = ["DicePrototype/Assets", "DicePrototype/Packages", "DicePrototype/ProjectSettings"]
IDENTITY = "DicePrototype/Assets/Resources/BuildIdentity.json"
CONFIG = "DicePrototype/Assets/Game/Data/P0Config.json"
GOLDEN = "DicePrototype/Assets/Game/Data/GoldenScoresV114.json"
HISTORICAL_MINIMUM = {"EditMode": 797, "PlayMode": 30}  # Verified v0.6 floor, never the v1.1.4 final count.
# Embedded build identity and runtime presentation version must agree at export.
ART_VERSION = "art1.1.4"
ASSEMBLIES = {"DiceCraft.Core", "DiceCraft.Runtime", "DiceCraft.EditMode", "DiceCraft.PlayModeTests", "DiceCraft.Editor"}
RESOLUTIONS = ("1920x1080", "1280x720")
RESOLUTION_CASE = "DiceCraft.Tests.GameplayPlayModeTests.PLAY_ART07_CardReadability_ThreeFontsAtActual720Or1080"


def sha(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def source_paths():
    return sorted(p for scope in SCOPES for p in (ROOT / scope).rglob("*") if p.is_file()
                  and not any(part.endswith("~") for part in p.relative_to(ROOT).parts))


def entry(path):
    return {"path": path.relative_to(ROOT).as_posix(), "sha256": sha(path)}


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def verify_nunit(path, platform, expected, root=ROOT):
    relative = path.relative_to(root).as_posix()
    check_nunit(root, relative, expected, [])
    root = ET.parse(path).getroot()
    leaves = root.findall(".//test-case")
    names = [x.attrib["fullname"] for x in leaves]
    if root.attrib.get("result") != "Passed" or len(leaves) != expected or len(set(names)) != expected:
        raise ValueError(f"{platform}: incomplete or non-passing suite")
    for key in ("total", "passed", "testcasecount"):
        if int(root.attrib[key]) != expected:
            raise ValueError(f"{platform}: inconsistent {key}")
    if any(int(root.attrib.get(key, 0)) for key in ("failed", "skipped", "inconclusive")):
        raise ValueError(f"{platform}: failed/skipped/inconclusive cases")
    if any(x.attrib.get("result") != "Passed" for x in leaves):
        raise ValueError(f"{platform}: non-passing leaf")
    platforms = [p.attrib.get("value") for p in root.findall(".//property") if p.attrib.get("name") == "platform"]
    if set(platforms) != {platform}:
        raise ValueError(f"{platform}: wrong report mode")
    return {"mode": platform, "passed": expected, "names": sorted(names),
            "report": {"path": relative, "sha256": sha(path)}}


def measured_resolution(path):
    cases = [case for case in ET.parse(path).iter("test-case") if case.get("fullname") == RESOLUTION_CASE]
    if len(cases) != 1 or cases[0].get("result") != "Passed":
        raise ValueError("Missing passing actual GameView measurement: " + str(path))
    measurements = re.findall(r"^Card text measured at (\d+x\d+) using the standard text scale\.$",
                              cases[0].findtext("output", ""), re.MULTILINE)
    if len(measurements) != 1 or measurements[0] not in RESOLUTIONS:
        raise ValueError("Missing or ambiguous actual GameView dimensions: " + str(path))
    return measurements[0]


def identity():
    dirty = subprocess.check_output(["git", "status", "--porcelain", "--", *SCOPES], cwd=ROOT, text=True)
    if dirty.strip():
        raise ValueError("Commit all project sources before creating identity:\n" + dirty)
    evidence.check_content(ROOT, CONFIG, GOLDEN)
    cfg = read_json(ROOT / CONFIG)
    if cfg.get("configVersion") != "p1.1.4" or type(cfg.get("saveSchemaVersion")) is not int or cfg["saveSchemaVersion"] != 10:
        raise ValueError("v1.1.4 release requires rules p1.1.4 / save schema 10")
    value = {"releaseVersion": "p1.1.4", "artVersion": ART_VERSION, "sourceCommit": subprocess.check_output(
        ["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip(),
        "contentConfigVersion": cfg["configVersion"], "contentConfigSha256": sha(ROOT / CONFIG),
        "saveSchemaVersion": cfg["saveSchemaVersion"], "goldenCaseSetSha256": sha(ROOT / GOLDEN),
        "unityEditorVersion": "6000.6.7f1", "backend": "Mono"}
    path = ROOT / IDENTITY
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(value))


def validate_discovery(inventory, mode, expected):
    names = inventory.get("names", [])
    if (type(expected) is not int or expected < HISTORICAL_MINIMUM[mode]
            or inventory.get("mode") != mode or inventory.get("unity") != "6000.6.7f1"
            or not isinstance(names, list) or len(names) != expected
            or any(not isinstance(name, str) or not name for name in names)
            or len(set(names)) != expected):
        raise ValueError("Incomplete/duplicate discovery or configured count mismatch: " + mode)
    return names


def verify_discovery_assemblies(inventory, measured):
    actual = inventory.get("assemblies", [])
    if (not isinstance(actual, list) or len(actual) != len(ASSEMBLIES)
            or {row.get("name") for row in actual} != ASSEMBLIES
            or any(not re.fullmatch(r"[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}", str(row.get("mvid", "")))
                   or not re.fullmatch(r"[0-9a-f]{64}", str(row.get("dllSha256", ""))) for row in actual)
            or sorted(actual, key=lambda row: row["name"]) != sorted(measured, key=lambda row: row["name"])):
        raise ValueError("Frozen discovery and executed test assemblies differ")


def gate(args):
    tests = []
    inventories = []
    runs = [("EditMode", args.edit, args.expect_edit_count, None),
            ("PlayMode", args.play_1080, args.expect_play_count, RESOLUTIONS[0]),
            ("PlayMode", args.play_720, args.expect_play_count, RESOLUTIONS[1])]
    for mode, report, expected, resolution in runs:
        path = ROOT / f"evidence/v114/unity/discovery-{mode}.json"
        inventory = read_json(path)
        names = validate_discovery(inventory, mode, expected)
        test = verify_nunit(ROOT / report, mode, len(names))
        if resolution:
            if measured_resolution(ROOT / report) != resolution:
                raise ValueError("PlayMode report did not run at " + resolution)
            test["resolution"] = resolution
        if test["names"] != sorted(names):
            raise ValueError("Executed suite differs from complete discovered inventory: " + mode)
        tests.append(test)
        discovery = entry(path)
        if discovery not in inventories:
            inventories.append(discovery)
    proof = read_json(ROOT / args.pdb)
    assemblies = proof.get("assemblies", [])
    if proof.get("mismatches") != 0 or len(assemblies) != len(ASSEMBLIES) or {a["name"] for a in assemblies} != ASSEMBLIES:
        raise ValueError("Independent Unity PDB audit is missing or failed")
    documents = proof.get("documents", [])
    if not documents:
        raise ValueError("PDB audit contains no project source documents")
    seen_documents = set()
    group_counts = {name: 0 for name in ASSEMBLIES}
    for document in documents:
        source = Path(document["source"])
        if not source.is_absolute():
            source = ROOT / "DicePrototype" / source
        source = source.resolve()
        if not source.is_relative_to((ROOT / "DicePrototype/Assets/Game").resolve()) or source in seen_documents or document["assembly"] not in ASSEMBLIES:
            raise ValueError("Invalid or duplicate PDB source document: " + str(source))
        seen_documents.add(source)
        group_counts[document["assembly"]] += 1
        expected = document["expectedChecksum"]
        algorithm = "sha1" if len(expected) == 40 else "sha256"
        actual = hashlib.new(algorithm, source.read_bytes()).hexdigest()
        if not document["matches"] or actual != expected:
            raise ValueError("Current source differs from compiled PDB: " + str(source))
    for assembly in proof["assemblies"]:
        if not group_counts[assembly["name"]] or group_counts[assembly["name"]] != assembly["projectDocuments"]:
            raise ValueError("Incomplete PDB document inventory: " + assembly["name"])
        if not assembly["pdbMatchesDll"]:
            raise ValueError("PDB does not match assembly")
        for suffix, key in (("dll", "dllSha256"), ("pdb", "pdbSha256")):
            path = ROOT / "DicePrototype/Library/ScriptAssemblies" / (assembly["name"] + "." + suffix)
            if sha(path) != assembly[key]:
                raise ValueError("Recompiled after PDB audit: " + str(path))
    expected_sources = {p.resolve() for p in (ROOT / "DicePrototype/Assets/Game").rglob("*.cs")
                        if not any(part.endswith("~") for part in p.parts)}
    if seen_documents != expected_sources:
        raise ValueError("PDB audit omits current project C# source files")
    test_files = [entry(p) for p in source_paths() if p.relative_to(ROOT).as_posix() != IDENTITY
                  and not p.relative_to(ROOT).as_posix().startswith(("DicePrototype/Assets/InitTestScene", "DicePrototype/Assets/Screenshots"))]
    actual_assemblies = sorted([{"name": a["name"], "mvid": a["mvid"], "dllSha256": a["dllSha256"]} for a in assemblies], key=lambda a: a["name"])
    for mode in ("EditMode", "PlayMode"):
        inventory = read_json(ROOT / f"evidence/v114/unity/discovery-{mode}.json")
        verify_discovery_assemblies(inventory, actual_assemblies)
    for test in tests:
        binding_path = (ROOT / test["report"]["path"]).with_suffix(".binding.json")
        binding = read_json(binding_path)
        if binding.get("schema") != "v07-test-binding-1" or binding.get("report") != test["report"]:
            raise ValueError("NUnit result is missing its actual runtime binding")
        for phase in ("started", "finished"):
            snapshot = binding[phase]
            if sorted(snapshot["assemblies"], key=lambda a: a["name"]) != actual_assemblies:
                raise ValueError("NUnit ran different loaded assemblies: " + phase)
            if sorted(snapshot["files"], key=lambda f: f["path"]) != sorted(test_files, key=lambda f: f["path"]):
                raise ValueError("NUnit source snapshot differs from current source: " + phase)
        test["binding"] = entry(binding_path)
        inventories.append(test["binding"])
    value = read_json(ROOT / IDENTITY)
    if (value.get("releaseVersion") != "p1.1.4" or value.get("artVersion") != ART_VERSION or value.get("contentConfigVersion") != "p1.1.4"
            or value.get("saveSchemaVersion") != 10 or value.get("unityEditorVersion") != "6000.6.7f1" or value.get("backend") != "Mono"):
        raise ValueError("Expected frozen p1.1.4/" + ART_VERSION + "/rules p1.1.4/schema10/Unity 6000.6.7f1/Mono identity")
    if value["contentConfigSha256"] != sha(ROOT / CONFIG) or value["goldenCaseSetSha256"] != sha(ROOT / GOLDEN):
        raise ValueError("Build identity does not match current config/cases")
    head = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    if value["sourceCommit"] != head:
        raise ValueError("Build identity source commit is stale")
    evidence.check_content(ROOT, CONFIG, GOLDEN)
    dirty = subprocess.check_output(["git", "status", "--porcelain", "--", *SCOPES], cwd=ROOT, text=True)
    if dirty.strip():
        raise ValueError("Buildable source changed after freeze:\n" + dirty)
    files = [entry(p) for p in source_paths()]
    files.extend([test["report"] for test in tests])
    files.append(entry(ROOT / args.pdb))
    files.extend(inventories)
    host_refs = evidence.verify_hosts(ROOT, evidence.inside(ROOT, args.hosts), head)
    matrix_refs = evidence.verify_theme_matrices(ROOT, evidence.inside(ROOT, args.matrix), head, value["contentConfigSha256"],
                                         sorted(test_files, key=lambda f: f["path"]), actual_assemblies, verify_nunit)
    known = {f["path"]: f["sha256"] for f in files}
    for record in host_refs + matrix_refs:
        if record["path"] in known and known[record["path"]] != record["sha256"]:
            raise ValueError("Conflicting evidence hashes for " + record["path"])
        if record["path"] not in known:
            files.append(record)
            known[record["path"]] = record["sha256"]
    result = {"schema": "v114-build-gate-1", "sourceCommit": head, "editModePassed": tests[0]["passed"],
              "playModePassed": tests[1]["passed"], "scopes": SCOPES, "identity": value, "tests": tests,
              "pdbAudit": entry(ROOT / args.pdb), "files": files, "hosts": host_refs[0], "matrix": matrix_refs[0],
              "expectedCounts": {"EditMode": args.expect_edit_count, "PlayMode": args.expect_play_count},
              "countPolicy": "Explicit frozen full-discovery counts; historical v0.6 floor is not v1.1.4 acceptance evidence"}
    target = ROOT / "evidence/v114/unity/build-gate.json"
    target.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"gate": str(target), "boundFiles": len(files), "editMode": tests[0]["passed"], "playMode": tests[1]["passed"]}))


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("identity")
    hosts = sub.add_parser("hosts", help="Collect the four R01 host suites on a clean frozen revision")
    hosts.add_argument("--out", required=True, help="New repository-relative evidence directory")
    p = sub.add_parser("gate")
    p.add_argument("--edit", required=True)
    p.add_argument("--play-1080", required=True, help="Full PlayMode report, actual 1920x1080 GameView")
    p.add_argument("--play-720", required=True, help="Full PlayMode report, actual 1280x720 GameView")
    p.add_argument("--pdb", required=True)
    p.add_argument("--hosts", required=True, help="Frozen hosts.json from the hosts command")
    p.add_argument("--matrix", required=True, help="Index of the six frozen after-run resolution matrices")
    p.add_argument("--expect-edit-count", required=True, type=int, help="Actual complete frozen Unity EditMode discovery count")
    p.add_argument("--expect-play-count", required=True, type=int, help="Actual complete frozen Unity PlayMode discovery count")
    args = parser.parse_args()
    if args.command == "identity":
        identity()
    elif args.command == "hosts":
        evidence.run_hosts(ROOT, evidence.inside(ROOT, args.out))
    else:
        gate(args)


if __name__ == "__main__":
    main()
