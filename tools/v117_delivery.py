"""Bind real Unity evidence to a frozen p1.1.7 source commit; never invent test status.

The readers of reports, discoveries and resolutions are those of V1.1.6 (tools/v116_delivery.py) and are imported; what names
the version, the save structure or the golden files is here.
"""
import argparse
import hashlib
import json
import subprocess
from pathlib import Path

if __package__:
    from . import v117_player_texts as texts
    from . import v117_release_evidence as evidence
    from .v116_delivery import (ASSEMBLIES, CONFIG, HISTORICAL_MINIMUM, IDENTITY, RESOLUTION_CASE, RESOLUTIONS, SCOPES,
                                measured_resolution, read_json, sha, validate_discovery, verify_discovery_assemblies, verify_nunit)
else:
    import v117_player_texts as texts
    import v117_release_evidence as evidence
    from v116_delivery import (ASSEMBLIES, CONFIG, HISTORICAL_MINIMUM, IDENTITY, RESOLUTION_CASE, RESOLUTIONS, SCOPES,
                               measured_resolution, read_json, sha, validate_discovery, verify_discovery_assemblies, verify_nunit)

__all__ = ("ASSEMBLIES", "CONFIG", "HISTORICAL_MINIMUM", "IDENTITY", "RESOLUTION_CASE", "RESOLUTIONS", "SCOPES",
           "measured_resolution", "read_json", "sha", "validate_discovery", "verify_discovery_assemblies", "verify_nunit")

ROOT = Path(__file__).resolve().parents[1]
VERSION = evidence.VERSION
RELEASE = evidence.RELEASE
SAVE_SCHEMA = evidence.SAVE_SCHEMA
ART_VERSION = "art1.1.7"  # Embedded build identity and runtime presentation version must agree at export.
UNITY = "6000.6.7f1"
BACKEND = "Mono"
UNITY_EVIDENCE = f"evidence/{evidence.LINE}/unity"
GATE = UNITY_EVIDENCE + "/build-gate.json"
GATE_SCHEMA = evidence.LINE + "-build-gate-1"
DATA = "DicePrototype/Assets/Game/Data"
GOLDEN = DATA + "/GoldenScoresV117.json"
GOLDEN_FUNCTIONS = DATA + "/GoldenFunctionsV117.json"
SCRIPTS = "DicePrototype/Assets/Game"
SCRIPT_ASSEMBLIES = "DicePrototype/Library/ScriptAssemblies"
UNBOUND = ("DicePrototype/Assets/InitTestScene", "DicePrototype/Assets/Screenshots")


def discovery(mode):
    return f"{UNITY_EVIDENCE}/discovery-{mode}.json"


def build_identity(root, commit):
    """The identity of a build of this commit with the files that are there now."""
    cfg = read_json(root / CONFIG)
    return {"releaseVersion": RELEASE, "artVersion": ART_VERSION, "sourceCommit": commit,
            "contentConfigVersion": cfg["configVersion"], "contentConfigSha256": sha(root / CONFIG),
            "saveSchemaVersion": cfg["saveSchemaVersion"], "goldenCaseSetSha256": sha(root / GOLDEN),
            "goldenFunctionSetSha256": sha(root / GOLDEN_FUNCTIONS), "unityEditorVersion": UNITY, "backend": BACKEND}


def check_identity(value):
    """The part of an identity that every build of this release shares."""
    if (value.get("releaseVersion") != RELEASE or value.get("contentConfigVersion") != VERSION
            or value.get("artVersion") != ART_VERSION or value.get("saveSchemaVersion") != SAVE_SCHEMA
            or type(value.get("saveSchemaVersion")) is not int
            or value.get("unityEditorVersion") != UNITY or value.get("backend") != BACKEND
            or any(not isinstance(value.get(key), str) or len(value[key]) != 64
                   for key in ("contentConfigSha256", "goldenCaseSetSha256", "goldenFunctionSetSha256"))):
        raise ValueError(f"Expected a frozen {RELEASE}/{ART_VERSION}/schema {SAVE_SCHEMA}/Unity {UNITY}/{BACKEND} identity with both golden files")


def require_clean_sources(root, message):
    dirty = subprocess.check_output(["git", "status", "--porcelain", "--", *SCOPES], cwd=root, text=True, encoding="utf-8")
    if dirty.strip():
        raise ValueError(message + "\n" + dirty)
    # `git status` is silent about files marked skip-worktree or assume-unchanged. A working copy with its own product name in
    # ProjectSettings.asset would build and bind something else than the commit.
    tracked = subprocess.check_output(["git", "ls-files", "-v", "-z", "--", *SCOPES], cwd=root, text=True, encoding="utf-8")
    for entry in filter(None, tracked.split("\0")):
        flag, name = entry[0], entry[2:]
        if flag != "S" and not flag.islower():
            continue
        path = root / name
        staged = subprocess.check_output(["git", "rev-parse", ":" + name], cwd=root, text=True).strip()
        if not path.is_file() or subprocess.check_output(["git", "hash-object", "--", name], cwd=root, text=True).strip() != staged:
            raise ValueError("Git is told to hide local changes of " + name + "; freeze and build in a working copy that has the committed file")


def head_commit(root):
    return subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()


def identity(root=ROOT):
    require_clean_sources(root, "Commit all project sources before creating identity:")
    evidence.check_content(root, CONFIG, GOLDEN, GOLDEN_FUNCTIONS)
    texts.check(root)
    value = build_identity(root, head_commit(root))
    check_identity(value)
    evidence.write_json(root / IDENTITY, value)
    return value


def source_paths(root):
    return sorted(p for scope in SCOPES for p in (root / scope).rglob("*") if p.is_file()
                  and not any(part.endswith("~") for part in p.relative_to(root).parts))


def bound_sources(root):
    """The files a test run binds: everything Unity compiles or imports, without the identity and the runner's own files."""
    return sorted((evidence.ref(root, p) for p in source_paths(root) if p.relative_to(root).as_posix() != IDENTITY
                   and not p.relative_to(root).as_posix().startswith(UNBOUND)), key=lambda f: f["path"])


def verify_pdb(root, path):
    """The independent audit of the compiled assemblies covers every script as it is now. Returns their names, ids and hashes."""
    proof = read_json(path)
    assemblies = proof.get("assemblies", [])
    if proof.get("mismatches") != 0 or len(assemblies) != len(ASSEMBLIES) or {a["name"] for a in assemblies} != ASSEMBLIES:
        raise ValueError("Independent Unity PDB audit is missing or failed")
    if not proof.get("documents"):
        raise ValueError("PDB audit contains no project source documents")
    scripts = (root / SCRIPTS).resolve()
    seen, counts = set(), dict.fromkeys(ASSEMBLIES, 0)
    for document in proof["documents"]:
        source = Path(document["source"])
        source = (source if source.is_absolute() else root / "DicePrototype" / source).resolve()
        if not source.is_relative_to(scripts) or source in seen or document["assembly"] not in ASSEMBLIES:
            raise ValueError("Invalid or duplicate PDB source document: " + str(source))
        seen.add(source)
        counts[document["assembly"]] += 1
        expected = document["expectedChecksum"]
        if (not document["matches"]
                or hashlib.new("sha1" if len(expected) == 40 else "sha256", source.read_bytes()).hexdigest() != expected):
            raise ValueError("Current source differs from compiled PDB: " + str(source))
    for assembly in assemblies:
        name = assembly["name"]
        if not counts[name] or counts[name] != assembly["projectDocuments"]:
            raise ValueError("Incomplete PDB document inventory: " + name)
        if not assembly["pdbMatchesDll"]:
            raise ValueError("PDB does not match assembly")
        for suffix, key in (("dll", "dllSha256"), ("pdb", "pdbSha256")):
            if sha(root / SCRIPT_ASSEMBLIES / f"{name}.{suffix}") != assembly[key]:
                raise ValueError(f"Recompiled after PDB audit: {name}.{suffix}")
    if seen != {p.resolve() for p in scripts.rglob("*.cs") if not any(part.endswith("~") for part in p.parts)}:
        raise ValueError("PDB audit omits current project C# source files")
    return sorted(({"name": a["name"], "mvid": a["mvid"], "dllSha256": a["dllSha256"]} for a in assemblies), key=lambda a: a["name"])


def gated_tests(root, args):
    """The three complete runs, each against its own frozen discovery."""
    tests = []
    for mode, report, expected, resolution in (("EditMode", args.edit, args.expect_edit_count, None),
                                               ("PlayMode", args.play_1080, args.expect_play_count, RESOLUTIONS[0]),
                                               ("PlayMode", args.play_720, args.expect_play_count, RESOLUTIONS[1])):
        names = validate_discovery(read_json(root / discovery(mode)), mode, expected)
        path = evidence.inside(root, report)
        test = verify_nunit(path, mode, len(names), root)
        if resolution:
            if measured_resolution(path) != resolution:
                raise ValueError("PlayMode report did not run at " + resolution)
            test["resolution"] = resolution
        if test["names"] != sorted(names):
            raise ValueError("Executed suite differs from complete discovered inventory: " + mode)
        tests.append(test)
    return tests


def bind_test(root, test, sources, assemblies):
    path = (root / test["report"]["path"]).with_suffix(".binding.json")
    binding = read_json(path)
    if binding.get("schema") != "v07-test-binding-1" or binding.get("report") != test["report"]:
        raise ValueError("NUnit result is missing its actual runtime binding")
    for phase in ("started", "finished"):
        snapshot = binding[phase]
        if sorted(snapshot["assemblies"], key=lambda a: a["name"]) != assemblies:
            raise ValueError("NUnit ran different loaded assemblies: " + phase)
        if sorted(snapshot["files"], key=lambda f: f["path"]) != sources:
            raise ValueError("NUnit source snapshot differs from current source: " + phase)
    test["binding"] = evidence.ref(root, path)


def gate(args, root=ROOT):
    value = read_json(root / IDENTITY)
    check_identity(value)
    head = head_commit(root)
    if value["sourceCommit"] != head:
        raise ValueError("Build identity source commit is stale")
    if value != build_identity(root, head):
        raise ValueError("Build identity does not match current config/cases")
    tests = gated_tests(root, args)
    pdb = evidence.inside(root, args.pdb)
    assemblies = verify_pdb(root, pdb)
    sources = bound_sources(root)
    for mode in ("EditMode", "PlayMode"):
        verify_discovery_assemblies(read_json(root / discovery(mode)), assemblies)
    for test in tests:
        bind_test(root, test, sources, assemblies)
    evidence.check_content(root, CONFIG, GOLDEN, GOLDEN_FUNCTIONS)
    require_clean_sources(root, "Buildable source changed after freeze:")
    host_refs = evidence.verify_hosts(root, evidence.inside(root, args.hosts), head)
    matrix_refs = evidence.verify_theme_matrices(root, evidence.inside(root, args.matrix), head, value["contentConfigSha256"],
                                                 sources, assemblies, verify_nunit)
    known = {}
    for record in [*(evidence.ref(root, p) for p in source_paths(root)), *(test["report"] for test in tests), evidence.ref(root, pdb),
                   *(evidence.ref(root, root / discovery(mode)) for mode in ("EditMode", "PlayMode")),
                   *(test["binding"] for test in tests), *host_refs, *matrix_refs]:
        if known.setdefault(record["path"], record["sha256"]) != record["sha256"]:
            raise ValueError("Conflicting evidence hashes for " + record["path"])
    result = {"schema": GATE_SCHEMA, "sourceCommit": head, "editModePassed": tests[0]["passed"],
              "playModePassed": tests[1]["passed"], "scopes": SCOPES, "identity": value, "tests": tests,
              "pdbAudit": evidence.ref(root, pdb), "files": [{"path": p, "sha256": h} for p, h in known.items()],
              "hosts": host_refs[0], "matrix": matrix_refs[0],
              "expectedCounts": {"EditMode": args.expect_edit_count, "PlayMode": args.expect_play_count},
              "countPolicy": f"Explicit frozen full-discovery counts; the historical floor is not {RELEASE} acceptance evidence"}
    evidence.write_json(root / GATE, result)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("identity", help="Check the committed content and write the embedded build identity")
    hosts = sub.add_parser("hosts", help="Collect the three .NET hosts and the Python tests on a clean frozen revision")
    hosts.add_argument("--out", required=True, help="New repository-relative evidence directory")
    p = sub.add_parser("gate", help="Check every report against the frozen commit and write " + GATE)
    p.add_argument("--edit", required=True, help="Full EditMode report")
    p.add_argument("--play-1080", required=True, help="Full PlayMode report, actual 1920x1080 GameView")
    p.add_argument("--play-720", required=True, help="Full PlayMode report, actual 1280x720 GameView")
    p.add_argument("--pdb", required=True, help="Report of the PDB audit")
    p.add_argument("--hosts", required=True, help="Frozen hosts.json from the hosts command")
    p.add_argument("--matrix", required=True, help="Index of the six frozen after-run resolution matrices")
    p.add_argument("--expect-edit-count", required=True, type=int, help="Actual complete frozen Unity EditMode discovery count")
    p.add_argument("--expect-play-count", required=True, type=int, help="Actual complete frozen Unity PlayMode discovery count")
    t = sub.add_parser("approvals-template", help="Print approvals.json with its references filled in and every verdict left open")
    t.add_argument("--review", required=True, help="Repository-relative report of the independent review")
    args = parser.parse_args()
    if args.command == "identity":
        print(json.dumps(identity()))
    elif args.command == "hosts":
        evidence.run_hosts(ROOT, evidence.inside(ROOT, args.out))
    elif args.command == "approvals-template":
        print(json.dumps(evidence.approvals_template(ROOT, read_json(ROOT / GATE), evidence.inside(ROOT, args.review)),
                         ensure_ascii=False, indent=2))
    else:
        result = gate(args)
        print(json.dumps({"gate": GATE, "boundFiles": len(result["files"]), "editMode": result["editModePassed"],
                          "playMode": result["playModePassed"]}))


if __name__ == "__main__":
    main()
