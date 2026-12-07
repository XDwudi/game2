"""Local evidence contracts for V1.1.5. All file references are repository-relative."""
import hashlib
import json
from datetime import datetime
import os
from pathlib import Path
import re
import subprocess
import sys


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def digest(path):
    with path.open("rb") as stream:
        return hashlib.file_digest(stream, "sha256").hexdigest()


def inside(root, rel):
    if not isinstance(rel, str) or not rel or Path(rel).is_absolute():
        raise ValueError("Expected a repository-relative path")
    path = (root / rel).resolve()
    if not path.is_relative_to(root.resolve()):
        raise ValueError("Evidence outside repository: " + rel)
    return path


def ref(root, path):
    return {"path": path.relative_to(root).as_posix(), "sha256": digest(path)}


def check_ref(root, record):
    path = inside(root, record["path"])
    if not path.is_file() or digest(path) != record["sha256"]:
        raise ValueError("Missing or changed evidence: " + str(path))
    return path


def check_content(root, config_path, golden_path):
    cfg = load(root / config_path)
    if (cfg.get("configVersion") != "p1.1.5" or type(cfg.get("saveSchemaVersion")) is not int
            or cfg["saveSchemaVersion"] != 11 or len(cfg.get("controllers", [])) != 153
            or any(not all(isinstance(c.get(key), str) for key in ("faceValue", "faceText")) for c in cfg["controllers"])):
        raise ValueError("V1.1.5 requires all 153 card text records and save schema 11")
    golden = load(root / golden_path)
    if golden.get("schema") != "v115-golden-1" or golden.get("configVersion") != "p1.1.5":
        raise ValueError("Expected the V1.1.5 golden case set")
    # The v115 config has intentional rule changes, and the goldens use the v115 reference implementation.
    for script, mode in (("v115_config.py", "--check"), ("v115_golden.py", "check")):
        result = subprocess.run([sys.executable, str(root / "tools" / script), mode], cwd=root,
                                capture_output=True, text=True, encoding="utf-8",
                                env={**os.environ, "PYTHONIOENCODING": "utf-8"})
        if result.returncode:
            raise ValueError(f"{script} audit failed: " + (result.stdout + result.stderr)[-1200:])


HOST_PROJECTS = {
    "rules": "DicePrototype/Assets/Game/Core/Rules/Validation~/RulesNUnitValidation.csproj",
    "session": "DicePrototype/Assets/Game/Core/Session/Validation~/SessionValidation.csproj",
    "presentation": "DicePrototype/Assets/Game/Runtime/Presentation/Validation~/PresentationValidation.csproj",
}


def host_count(kind, log):
    if kind == "python":
        matches = re.findall(r"^Ran (\d+) tests? in [^\n]+\n\s*\nOK\s*$", log, re.MULTILINE)
        if len(matches) == 1 and int(matches[0]) > 0:
            return int(matches[0])
    else:
        matches = re.findall(r"^TOTAL (\d+),? PASSED (\d+),? FAILED (\d+)(?:;[^\n]*)?$", log, re.MULTILINE | re.I)
        if len(matches) == 1:
            total, passed, failed = map(int, matches[0])
            if total == passed and total > 0 and failed == 0:
                return passed
    raise ValueError(kind + " did not run a complete passing suite")


def clean_head(root):
    scopes = ["DicePrototype/Assets", "DicePrototype/Packages", "DicePrototype/ProjectSettings", "tests"]
    if subprocess.check_output(["git", "status", "--porcelain", "--", *scopes], cwd=root).strip():
        raise ValueError("Freeze project, tools and tests before collecting host evidence")
    if subprocess.run(["git", "diff", "--quiet", "HEAD", "--", "tools"], cwd=root).returncode:
        raise ValueError("Tracked tool changes must be committed before collecting host evidence")
    return subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=root, text=True).strip()


def run_hosts(root, destination):
    head = clean_head(root)
    destination.mkdir(parents=True, exist_ok=False)
    commands = {kind: ["dotnet", "run", "--project", project, "-c", "Release", "--",
                       str(destination / (kind + "-results.json"))] for kind, project in HOST_PROJECTS.items()}
    commands["python"] = [sys.executable, "-m", "unittest", "discover", "-s", "tests", "-v"]
    runs = {}
    for kind, command in commands.items():
        log = destination / (kind + ".log")
        with log.open("wb") as stream:
            subprocess.run(command, cwd=root, stdout=stream, stderr=subprocess.STDOUT, check=True)
        count = host_count(kind, log.read_text(encoding="utf-8-sig", errors="replace"))
        runs[kind] = {"log": ref(root, log), "passed": count}
        if kind in HOST_PROJECTS:
            runs[kind]["results"] = ref(root, destination / (kind + "-results.json"))
    if clean_head(root) != head:
        raise ValueError("Source changed during the host runs")
    (destination / "hosts.json").write_text(json.dumps({"sourceCommit": head, "runs": runs}, indent=2) + "\n", "utf-8")


def verify_hosts(root, path, commit):
    manifest = load(path)
    if manifest.get("sourceCommit") != commit or set(manifest.get("runs", {})) != set(HOST_PROJECTS) | {"python"}:
        raise ValueError("Missing frozen R01 host evidence")
    refs = [ref(root, path)]
    for kind, run in manifest["runs"].items():
        log = check_ref(root, run["log"])
        if host_count(kind, log.read_text(encoding="utf-8-sig", errors="replace")) != run["passed"]:
            raise ValueError("Wrong host count: " + kind)
        refs.append(run["log"])
        if kind in HOST_PROJECTS:
            result = load(check_ref(root, run["results"]))
            rows = result["results"]
            if (len(rows) != run["passed"] or result["passed"] != run["passed"] or result["failed"] != 0
                    or any(row["result"] != "Passed" for row in rows)):
                raise ValueError("Managed host case results differ from log: " + kind)
            refs.append(run["results"])
    return refs


def verify_matrix(root, path, commit, config_sha, test_files, assemblies, verify_nunit):
    if __package__:
        from . import v114_resolution as matrix
    else:
        import v114_resolution as matrix
    report = load(path)
    launches_path = path.parent / "launches.json"
    launches = load(launches_path)
    if (report.get("status") != "PASS" or report.get("complete_matrix") is not True
            or report.get("integrity") != [] or report.get("findings") != []
            or report.get("scope") != list(matrix.SIZES) or set(launches) != set(matrix.SIZES)
            or set(report.get("measurements", {})) != set(matrix.SIZES)):
        raise ValueError("A complete passing eleven-size resolution matrix is required")
    measured = matrix.summarize(path.parent, decisions=report["resolved"], require_all=True, inspection_only=True)
    if measured != report:
        raise ValueError("Resolution report does not match its raw measurements and cross-size limits")
    refs = [ref(root, path), ref(root, launches_path)]
    expected_probe = digest(root / "DicePrototype/Assets/Game/Tests/PlayMode/V114ResolutionPlayModeTests.cs")
    expected_driver = digest(root / "tools/v114_resolution.py")
    seen_reports = set()
    for size in matrix.SIZES:
        run = launches[size]
        if (run.get("phase") != "after" or run.get("git") != commit
                or run.get("probe_sha256") != expected_probe or run.get("driver_sha256") != expected_driver
                or run.get("config_sha256") != config_sha or run.get("exit") != 0
                or run.get("correct_view") is not True or run.get("counts") != [1, 0, 0, 0]):
            raise ValueError("Wrong source, phase, dimensions or result for " + size)
        evidence = run["evidence"]
        for key in ("xml", "binding"):
            rec = {"path": evidence[key], "sha256": evidence[key+"_sha256"]}
            check_ref(root, rec)
            refs.append(rec)
        xml_ref, binding_ref = refs[-2:]
        if xml_ref["path"] in seen_reports:
            raise ValueError("Resolution report reused: " + size)
        seen_reports.add(xml_ref["path"])
        actual = verify_nunit(inside(root, xml_ref["path"]), "PlayMode", 1, root)
        binding = load(inside(root, binding_ref["path"]))
        if (actual["names"] != ["DiceCraft.Tests.GameplayPlayModeTests." + matrix.TEST]
                or binding.get("schema") != "v07-test-binding-1" or binding.get("report") != xml_ref):
            raise ValueError("Resolution report does not bind the filtered Unity test: " + size)
        for phase in ("started", "finished"):
            snap = binding[phase]
            if (sorted(snap["files"], key=lambda f: f["path"]) != test_files
                    or sorted(snap["assemblies"], key=lambda a: a["name"]) != assemblies):
                raise ValueError("Resolution test ran another build: " + size)
        folder = path.parent / size
        log = folder / "editor.log"
        if not re.search(r"V072_GAMEVIEW " + re.escape(size) + r" ", log.read_text("utf-8-sig", errors="replace")):
            raise ValueError("Missing measured GameView: " + size)
        refs.append(ref(root, log))
        problems = []
        frames = matrix.read_frames(folder, size, problems)
        if problems or len(frames) != len(matrix.PAGES) or report["measurements"][size].get("pages") != len(matrix.PAGES):
            raise ValueError("Incomplete or incorrectly sized screenshots: " + size)
        for page in frames:
            refs.extend(ref(root, folder / (page + suffix)) for suffix in (".png", ".json"))
    return refs


def indexed_theme_reports(index):
    if __package__:
        from .v114_resolution import THEMES
    else:
        from v114_resolution import THEMES
    data = load(index)
    reports = data.get("reports", {})
    # The shared resolution driver still emits this format for newly captured v115 evidence.
    if data.get("schema") != "v114-theme-matrices-1" or set(reports) != set(THEMES):
        raise ValueError("The release requires the six named theme matrices")
    return {theme: reports[theme] for theme in THEMES}


def verify_theme_matrices(root, index, commit, config_sha, test_files, assemblies, verify_nunit):
    refs = [ref(root, index)]
    for theme, record in indexed_theme_reports(index).items():
        report = check_ref(root, record)
        if load(report).get("theme") != theme:
            raise ValueError("Matrix belongs to a different theme: " + theme)
        refs.extend(verify_matrix(root, report, commit, config_sha, test_files, assemblies, verify_nunit))
    return refs


def verify_cp1_followup(root, inventory, followup, gate):
    issues = inventory.get("issues")
    if issues == []:
        return
    if not isinstance(followup, dict):
        raise ValueError("The signed CP1 packet has unresolved findings without a frozen verification")
    sample = inventory.get("resolution_runs", {}).get("sample")
    if not isinstance(sample, str) or not re.fullmatch(r"[A-Za-z0-9_-]+", sample):
        raise ValueError("Missing signed CP1 sample run")
    path = f"artifacts/cache/v115/resolution/after/{sample}/report.json"
    if (issues != [path + " 的样例巡检仍有未处理项"] or followup.get("sampleReport", {}).get("path") != path
            or followup.get("matrix") != gate.get("matrix") or not gate.get("matrix")
            or followup.get("sourceCommit") != gate["sourceCommit"]):
        raise ValueError("CP1 findings or their frozen verification differ")
    old = load(check_ref(root, followup["sampleReport"]))
    if (old.get("status") != "FINDINGS" or old.get("integrity") != [] or old.get("complete_matrix") is not True
            or not old.get("findings") or not all(re.match(r"^[^/]+/[^/]+/RES(?:02|06)\s", f) for f in old["findings"])):
        raise ValueError("CP1 followup must be confined to measured text and ink-edge findings")
    if gate["matrix"] not in gate["files"]:
        raise ValueError("Frozen matrix index has not been verified by the build gate")
    for theme, record in indexed_theme_reports(check_ref(root, gate["matrix"])).items():
        report = load(check_ref(root, record))
        if (record not in gate["files"] or report.get("theme") != theme or report.get("status") != "PASS"
                or report.get("complete_matrix") is not True or report.get("sampling_policy") != "freeze"
                or any(report.get(key) != [] for key in ("integrity", "findings", "pending_content"))):
            raise ValueError("CP1 followup needs a bound passing matrix for " + theme)


def approvals(root, path, gate, review):
    data = load(path)
    cp, final = data["cp1"], data["independentReview"]
    if data.get("version") != "p1.1.5" or cp.get("status") != "approved" or cp.get("authority") != "user":
        raise ValueError("CP1 needs the user's recorded approval")
    datetime.fromisoformat(cp["at"])
    if not check_ref(root, cp["decision"]).read_text(encoding="utf-8-sig").strip():
        raise ValueError("Empty CP1 decision")
    pack = check_ref(root, cp["reviewPack"])
    index = check_ref(root, cp["evidenceIndex"])
    inventory = load(index)
    # V1.1.5's CP1 packet (docs/specs/v115/CP1_REVIEW.md) is the review page, the text tables and the new-card and
    # new-run images, not V1.1.4's before/after screenshot pairs: the index lists every signed file by SHA-256, the
    # review page included, relative to the page's folder.
    files = inventory.get("files")
    if (not pack.stat().st_size or pack.parent != index.parent
            or inventory.get("schema") != "v115-cp1-review-1"
            or not isinstance(files, dict) or not files
            or pack.name not in {item.get("asset") for item in files.values() if isinstance(item, dict)}):
        raise ValueError("The CP1 packet is incomplete")
    verify_cp1_followup(root, inventory, data.get("cp1Followup"), gate)
    for sha, item in inventory["files"].items():
        asset = inside(index.parent, item["asset"])
        if not asset.is_file() or digest(asset) != sha:
            raise ValueError("Missing or changed CP1 image: " + item["asset"])
    reviewer = final.get("reviewer")
    implementers = final.get("implementers")
    if (not isinstance(reviewer, str) or not reviewer.strip() or not isinstance(implementers, list) or not implementers
            or any(not isinstance(p, str) or not p.strip() for p in implementers)
            or reviewer.strip().casefold() in {p.strip().casefold() for p in implementers}
            or final.get("independent") is not True or final.get("readOnly") is not True
            or final.get("sourceCommit") != gate["sourceCommit"]
            or final.get("specification") != "passed" or final.get("productionQuality") != "passed"
            or final.get("report") != ref(root, review) or not review.stat().st_size):
        raise ValueError("Independent read-only review must pass both verdicts on the frozen commit")
    return ref(root, path)
