"""Windowed V1.1.4 resolution evidence. Run from the game2 repository root."""
import argparse
from collections import Counter
from datetime import datetime, timezone
import hashlib
import html
import json
import math
import os
from pathlib import Path
import re
import struct
import subprocess
import sys
from xml.etree import ElementTree as ET

if __package__:
    from .v114_window_font import FONT, preserve_window_font
    from .v114_outline import verify as verify_outline
else:
    from v114_window_font import FONT, preserve_window_font
    from v114_outline import verify as verify_outline

SIZES = ("1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3840x2160",
         "1280x800", "1920x1200", "2560x1600", "2560x1080", "3440x1440")
EDGE_SIZES = {"1280x720", "1366x768", "1600x900", "2560x1440"}
ART_SIZES = ("1280x720", "1920x1080", "2560x1440", "3840x2160")
THEMES = ("default", "swiss", "sancai", "comic", "deco", "glass")
PAGES = ("00-menu", "01-new-run", "02-stage-select", "03-play-ready", "04-play-rolled",
         "05-play-locked", "06-score", "07-dice", "08-settlement", "09-loot", "10-shop",
         "11-study", "12-custom", "13-settings", "14-illustrations")
IDS = "C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".split()
OUTPUT = Path("artifacts/cache/v114/resolution")
TEST = "PLAY_V114_RES01_RES02_RES03_RES04_RES05_RES06_WindowInspection"


def save(path, data):
    path.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", "utf-8")


def load(path):
    return json.loads(path.read_text("utf-8-sig"))


def hashfile(path):
    with path.open("rb") as source:
        digest = hashlib.sha256()
        for chunk in iter(lambda: source.read(1 << 20), b""):
            digest.update(chunk)
        return digest.hexdigest()


def utc():
    return datetime.now(timezone.utc).isoformat(timespec="seconds")


def png_size(path):
    with path.open("rb") as image:
        header = image.read(24)
    if header[:8] != b"\x89PNG\r\n\x1a\n" or header[12:16] != b"IHDR":
        raise ValueError(f"Invalid PNG header: {path}")
    return struct.unpack(">II", header[16:24])


def locate_evidence(existing):
    candidates = set(Path("evidence").glob("*/unity/nunit-*.xml")) - existing
    for report in sorted(candidates, reverse=True):
        binding = report.with_suffix(".binding.json")
        if not binding.exists():
            continue
        tests = ET.parse(report).findall(".//test-case")
        if len(tests) == 1 and TEST in tests[0].get("fullname", tests[0].get("name", "")):
            b = load(binding)
            if b["report"]["sha256"] != hashfile(report):
                continue
            if not b["started"]["assemblies"] or not b["finished"]["files"]:
                continue
            return {"xml": report.as_posix(), "binding": binding.as_posix(),
                    "xml_sha256": hashfile(report), "binding_sha256": hashfile(binding),
                    "result": tests[0].get("result"), "duration": tests[0].get("duration")}
    return {}


def launch(args):
    run_dir = OUTPUT / args.phase / args.run_id
    names = list(dict.fromkeys(args.size or SIZES))
    report = run_dir / "launches.json"
    run_dir.mkdir(parents=True, exist_ok=True)
    launches = load(report) if report.exists() else {}
    if any(run.get("theme", "default") != args.theme for run in launches.values()):
        raise SystemExit("This evidence folder already belongs to a different theme.")
    for size in names:
        folder = run_dir / size
        if folder.exists() and any(folder.iterdir()):
            raise SystemExit(f"Evidence already exists: {folder}; use a fresh --run-id to repeat this size.")
        folder.mkdir(exist_ok=True)
        log = (folder / "editor.log").resolve()
        existing = set(Path("evidence").glob("*/unity/nunit-*.xml"))
        env = dict(os.environ, V114_RES_DIR=str(folder.resolve()), V114_RES_PHASE=args.phase,
                   V114_RES_SIZE=size, V114_RES_THEME=args.theme)
        args_ps = ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "tools/unity_windowed_tests.ps1",
                   "-GameView", size, "-Filter", TEST, "-Log", str(log)]
        if args.unity:
            args_ps.extend(["-Unity", str(args.unity.resolve())])
        probe = Path("DicePrototype/Assets/Game/Tests/PlayMode/V114ResolutionPlayModeTests.cs")
        git_head = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
        launch = {"start_utc": utc(), "git": git_head, "probe_sha256": hashfile(probe),
                  "config_sha256": hashfile(Path("DicePrototype/Assets/Game/Data/P0Config.json")),
                  "driver_sha256": hashfile(Path(__file__)), "phase": args.phase, "theme": args.theme}
        launches[size] = launch
        save(report, launches)
        print(f"{args.phase} {size}: {folder}", flush=True)
        initial_font = FONT.read_bytes()
        result = subprocess.run(args_ps, env=env, check=False)
        log_text = log.read_text("utf-8-sig", errors="replace") if log.exists() else ""
        end = re.findall(r"V072_TESTS_FINISHED passed=(\d+) failed=(\d+) skipped=(\d+) inconclusive=(\d+)", log_text)
        launch.update(end_utc=utc(), exit=result.returncode,
                      correct_view=f"V072_GAMEVIEW {size} " in log_text,
                      counts=list(map(int, end[-1])) if end else [], evidence=locate_evidence(existing))
        save(report, launches)
        launch["font"] = preserve_window_font(Path.cwd(), initial_font, launch["evidence"], folder)
        save(report, launches)
    return summarize(run_dir, args.decisions, args.size is None, policy=args.policy)


def sample_images(frame):
    return {item["path"].rsplit("Sample_", 1)[-1]: item for item in frame["images"]
            if "/ArtSample114/Sample_" in item["path"]}


def payload(image):
    """Unity imported GPU payload estimate. Account for block rounding at every mip level."""
    formats = {"RGBA32": (1, 4), "BGRA32": (1, 4), "RGB24": (1, 3), "ARGB32": (1, 4),
               "DXT1": (4, 8), "DXT5": (4, 16), "BC7": (4, 16), "BC4": (4, 8),
               "BC5": (4, 16), "ETC2_RGBA8": (4, 16), "RGB565": (1, 2),
               "RGBA4444": (1, 2), "Alpha8": (1, 1)}
    if image["format"] not in formats:
        return None
    block, unit = formats[image["format"]]
    w, h, total = image["textureWidth"], image["textureHeight"], 0
    for _ in range(image["mipCount"]):
        total += math.ceil(w / block) * math.ceil(h / block) * unit
        w, h = max(1, w // 2), max(1, h // 2)
    return total


def read_frames(folder, size, issues):
    width, height = map(int, size.split("x"))
    frames = {}
    for page in PAGES:
        try:
            data = load(folder / (page + ".json"))
            actual_size = png_size(folder / (page + ".png"))
            if actual_size != (width, height) or (data["width"], data["height"]) != actual_size or data["page"] != page:
                raise ValueError(f"expected {page} at {width}x{height}, actual {data['page']} {actual_size}")
            if data.get("screenshotSha256", "").lower() != hashfile(folder / (page + ".png")):
                raise ValueError(f"{page}: PNG hash does not match the in-game frame")
            frames[page] = data
        except (OSError, KeyError, ValueError, struct.error) as exc:
            issues.append(f"{size} {page}: {exc}")
    return frames


class SamplingAssets:
    """Read the same asset/metadata and scene bindings the windowed Unity run measured."""

    def __init__(self, root, binding, commit, theme="default"):
        self.root, self.commit, self.theme = root, commit, theme
        self.bound = {}
        self.metas = {}
        self.identities = {}
        self.slots, self.content_ids, self.compact = set(), set(), set()
        if not binding:
            return
        captures = [{f["path"]: f["sha256"] for f in binding.get(t, {}).get("files", [])}
                    for t in ("started", "finished")]
        self.bound = {p: h for p, h in captures[0].items() if h == captures[1].get(p) and re.fullmatch(r"[0-9a-f]{64}", str(h))}
        scene = self.bound_bytes("DicePrototype/Assets/Game/Scenes/Bootstrap.unity")
        config = self.bound_bytes("DicePrototype/Assets/Game/Data/P0Config.json")
        if not scene or not config:
            return
        cfg = json.loads(config)
        content_ids = {item["id"] for group in ("controllers", "consumables", "services", "diceUpgrades", "lootKinds")
                       for item in cfg.get(group, [])}
        scene = scene.decode("utf-8-sig").replace("\r\n", "\n")
        slots = set()
        for name in ("contentIcons", "lootIllustrations15"):
            group = re.search(r"^  " + name + r":\n(.*?)(?=^  [A-Za-z_]\w*:|^--- !u!|\Z)", scene, re.M | re.S)
            if group:
                slots.update(re.findall(r"guid: ([0-9a-f]{32})", group[1]))
        compact = re.search(r"^  compactIcons13:\n(.*?)(?=^  [A-Za-z_]\w*:|^--- !u!|\Z)", scene, re.M | re.S)
        if compact:
            self.compact = set(re.findall(r"guid: ([0-9a-f]{32})", compact[1]))
        self.slots, self.content_ids = slots, content_ids

    def bound_bytes(self, path):
        expected = self.bound.get(path)
        if not expected:
            return None
        current = self.root / path
        if current.is_file():
            data = current.read_bytes()
            if hashlib.sha256(data).hexdigest() == expected:
                return data
        if re.fullmatch(r"[0-9a-f]{40}", self.commit or ""):
            old = subprocess.run(["git", "show", self.commit + ":" + path], cwd=self.root, capture_output=True)
            if old.returncode == 0 and hashlib.sha256(old.stdout).hexdigest() == expected:
                return old.stdout
        return None

    def identify(self, image):
        key = (image.get("assetPath") or "", image.get("assetGuid") or "", image.get("spriteGuid") or "",
               image.get("textureKind") or "", image.get("texture") or "", image.get("sprite") or "")
        if key not in self.identities:
            self.identities[key] = self._identify(*key)
        return self.identities[key]

    def _identify(self, asset, guid, sprite_guid, kind, texture, sprite):
        identity = {"kind": "unverified", "assetPath": asset, "assetGuid": guid, "spriteGuid": sprite_guid}
        if kind == "render-texture" and not asset and not guid and not sprite_guid and not sprite:
            identity["kind"] = "render-texture"
            return identity
        if (kind != "texture" or not re.fullmatch(r"[0-9a-f]{32}", guid) or not asset.startswith("Assets/")
                or not asset.endswith(".png") or "\\" in asset or any(part in (".", "..", "") for part in asset.split("/"))):
            return identity
        path = "DicePrototype/" + asset
        if path not in self.bound:
            return identity
        if path not in self.metas:
            meta = self.bound_bytes(path + ".meta")
            found = re.search(rb"(?m)^guid: ([0-9a-f]{32})\r?$", meta) if meta else None
            self.metas[path] = found[1].decode() if found else None
        if self.metas[path] != guid:
            return identity
        identity.update(kind="asset", sourceSHA256=self.bound[path], metaSHA256=self.bound[path + ".meta"])
        # The default gallery's source is the same standalone sprite and texture. A similar filename from
        # another theme, an atlas or a custom UI node alone is never sufficient for a content exemption.
        if guid in self.compact and sprite_guid == guid:
            identity["kind"] = "compact-icon"
        name = Path(asset).stem
        match = re.fullmatch(r"illustration_([a-z]+[0-9]+)", name, re.I)
        if match and sprite_guid == guid and sprite == texture == name:
            content_id = match[1].upper()
            own_default = self.theme == "default" and guid in self.slots
            own_override = (self.theme in THEMES[1:] and
                            asset == f"Assets/Resources/Themes/{self.theme}/Art/illustration_{content_id}.png")
            if (own_default or own_override) and content_id in self.content_ids:
                identity.update(kind="content", contentId=content_id)
        return identity


def upscale_note(note, row, folder):
    """A resolution explains this exact measured asset and identifies the evidence file it used."""
    if not isinstance(note, dict) or not isinstance(note.get("reason"), str) or not note["reason"].strip():
        return False
    if (not row["identity"].get("sourceSHA256") or note.get("asset_sha256") != row["identity"]["sourceSHA256"]
            or note.get("frame_sha256") != row["frame_sha256"]):
        return False
    ref = note.get("evidence")
    if not isinstance(ref, dict) or not isinstance(ref.get("file"), str) or not re.fullmatch(r"[0-9a-f]{64}", str(ref.get("sha256", ""))):
        return False
    file = (folder / ref["file"]).resolve()
    if not file.is_relative_to(folder.resolve()) or not file.is_file() or file.suffix.lower() != ".png":
        return False
    try:
        from PIL import Image
        if hashfile(file) != ref["sha256"]:
            return False
        with Image.open(file) as proof:
            if proof.format != "PNG" or min(proof.size) <= 0:
                return False
            proof.verify()
        return True
    except (OSError, ValueError, struct.error):
        return False


def sample_findings(frame, size, page, phase, policy, assets, notes, folder, summary):
    indexed = []
    warnings = Counter(i for i in frame["issues"] if i.startswith(("RES05 downsample ", "RES05 upscale ")))
    actual = Counter()
    sample_ids = set()
    for index, image in enumerate(frame["images"]):
        path = image["path"]
        identity = assets.identify(image)
        levels, down, up = image["mipCount"], image["downsample"], image["upsample"]
        key_base = f"{size}/{page}/"
        row = dict(path=path, index=index, identity=identity, texture=image["texture"], mipCount=levels,
                   downsample=down, upsample=up, frame_sha256=frame["screenshotSha256"], dispositions=[])
        if identity["kind"] in ("content", "compact-icon", "unverified"):
            row["category"] = identity["kind"]
        elif identity["kind"] == "render-texture" or (not image.get("sprite") and path in ("Art07Felt/_TableMap", "Art07Felt/_MenuTray17")):
            row["category"] = "screen-texture"
        else:
            row["category"] = "sliced-ui" if image.get("sliced") else "ui"
        indexed.append(row)
        if (isinstance(levels, bool) or not isinstance(levels, int) or levels < 1
                or any(not isinstance(v, (int, float)) or isinstance(v, bool) or not math.isfinite(v) or v <= 0 for v in (down, up))):
            summary["integrity"].append(key_base+"invalid texture metrics "+path)
            continue
        gallery = page == "14-illustrations" and "/ArtSample114/Sample_" in path
        entry = identity.get("contentId")
        if gallery:
            slot = path.rsplit("/Sample_", 1)[-1]
            if slot in IDS and entry == slot and slot not in sample_ids:
                sample_ids.add(slot)
            elif phase == "after":
                summary["integrity"].append(key_base+"gallery content source mismatch "+path)
        missing_sample_mips = phase == "after" and entry in IDS and levels <= 1
        if missing_sample_mips:
            key = key_base+"RES05 sample has no mip chain "+path
            summary["findings"].append(key)
            row["dispositions"].append("sample-mips-required")
        if down > 2.001 and levels <= 1:
            note_key = "RES05 downsample "+path
            actual[note_key] += 1
            key = key_base+note_key
            if policy == "cp1" and phase == "after" and entry and entry not in IDS:
                summary["pending_content"].append(key)
                row["dispositions"].append("pending-content-signature")
            else:
                summary["findings"].append(key)
                row["dispositions"].append("downsample-unresolved")
        if up > 1.251:
            note_key = "RES05 upscale "+path
            actual[note_key] += 1
            key = key_base+note_key
            if upscale_note(notes.get(key), row, folder):
                summary["resolved"][key] = notes[key]
                row["dispositions"].append("upscale-evidence")
            else:
                summary["findings"].append(key)
                row["dispositions"].append("upscale-unresolved")
        if phase == "after" and identity["kind"] == "unverified":
            summary["integrity"].append(key_base+"unverified texture source "+path)
    if warnings != actual:
        summary["integrity"].append(f"{size}/{page} RES05 raw warnings differ from per-instance measurements")
        for issue in (warnings-actual).elements():
            summary["findings"].append(f"{size}/{page}/{issue}")
    if phase == "after" and page == "14-illustrations" and sample_ids != set(IDS):
        summary["integrity"].append(f"{size}/{page} requires twelve distinct bound content IDs")
    return indexed


def failed_visual_assertion(launch, frames, size):
    """Recognize only the final RES assertion after every bound screenshot was written."""
    if (launch.get("phase") != "after" or launch.get("counts") != [0, 1, 0, 0]
            or launch.get("exit") != 2 or set(frames) != set(PAGES)):
        return False
    evidence = launch.get("evidence", {})
    if evidence.get("result") != "Failed":
        return False
    cases = ET.parse(evidence["xml"]).findall(".//test-case")
    if len(cases) != 1 or cases[0].get("name") != TEST or cases[0].get("result") != "Failed":
        return False
    message = cases[0].findtext("failure/message") or ""
    reported, marker, _ = message.partition("Expected: <empty>")
    if not marker:
        return False
    found = [line.strip() for line in reported.splitlines() if line.strip()]
    expected = [f"{page}: {issue}" for page, frame in frames.items() for issue in frame["issues"]
                if not issue.startswith(("RES05 downsample ", "RES05 upscale "))
                and ((size in EDGE_SIZES and launch.get("theme", "default") == "default") or not issue.startswith("RES06 "))]
    # Directory.GetFiles can return a different page order. The assertion prints the first 100 rows.
    return (bool(expected) and len(found) == min(len(expected), 100)
            and not (Counter(found) - Counter(expected)))


def summarize(folder, decisions=None, require_all=True, inspection_only=False, policy="freeze"):
    if policy not in ("freeze", "cp1"):
        raise ValueError("Sampling policy must be freeze or cp1.")
    source_root = Path(__file__).resolve().parents[1]
    launches = load(folder / "launches.json") if (folder / "launches.json").is_file() else {}
    if decisions:
        notes = decisions if isinstance(decisions, dict) else load(decisions)
        if not isinstance(notes, dict) or not all(isinstance(v, (dict, str)) for v in notes.values()):
            raise ValueError("Dispositions must map exact size/page/issue strings to their evidence records.")
    else:
        notes = {}
    sizes = list(SIZES) if require_all else [size for size in SIZES if size in launches]
    summary = {"sampling_policy": policy, "sampling": {}, "pending_content": [], "scope": sizes, "measurements": {}, "findings": [], "resolved": {}, "integrity": [], "relative": {}}
    problems = summary["integrity"]
    themes = {launches[s].get("theme", "default") for s in sizes if s in launches}
    if len(themes) != 1 or not themes.issubset(THEMES):
        problems.append("Missing, mixed or unknown themes in the resolution matrix")
    summary["theme"] = next(iter(themes)) if len(themes) == 1 else None
    probes = {launches[size].get("probe_sha256") for size in sizes if launches.get(size, {}).get("probe_sha256")}
    if len(probes) > 1:
        problems.append("Mixed resolution probe source hashes within one window matrix")
    summary["probe_sha256"] = next(iter(probes)) if len(probes) == 1 else None
    measures = summary["measurements"]
    table = []
    for size in sizes:
        launch = launches.get(size, {})
        e = launch.get("evidence", {})
        bound = None
        if not launch.get("correct_view") or not e or launch.get("counts") not in ([1, 0, 0, 0], [0, 1, 0, 0]):
            problems.append(f"{size} windowed test, GameView or NUnit binding missing")
        elif not Path(e["binding"]).is_file() or not Path(e["xml"]).is_file() or hashfile(Path(e["binding"])) != e["binding_sha256"] or hashfile(Path(e["xml"])) != e["xml_sha256"]:
            problems.append(f"{size} NUnit report/binding changed")
        else:
            bound = load(Path(e["binding"]))
        phase = launch.get("phase")
        if phase not in ("before", "after") or (folder.parent.name in ("before", "after") and folder.parent.name != phase):
            problems.append(f"{size} missing or contradictory capture phase")
        assets = SamplingAssets(source_root, bound, launch.get("git"), launch.get("theme", "default"))
        frames = read_frames(folder / size, size, problems)
        if bound and (e["result"] != "Passed" or launch.get("exit") != 0):
            if failed_visual_assertion(launch, frames, size):
                summary.setdefault("failed_visual_tests", []).append({"size": size, "xml": e["xml"], "result": e["result"]})
            else:
                problems.append(f"{size} Unity test result {e['result']} / exit {launch.get('exit')}")
        if not frames:
            continue
        summary["sampling"][size] = {}
        for page, frame in frames.items():
            if "theme" in launch and frame.get("theme") != launch["theme"]:
                problems.append(f"{size}/{page} captured theme differs from the requested theme")
            row = {"screenshot_sha256": frame["screenshotSha256"], "frame_sha256": hashfile(folder / size / (page+".json")),
                   "issues": [i for i in frame["issues"] if i.startswith("RES05 ")]}
            row["images"] = sample_findings(frame, size, page, phase, policy, assets, notes, folder, summary)
            summary["sampling"][size][page] = row
            for issue in frame["issues"]:
                if issue.startswith(("RES05 downsample ", "RES05 upscale ")):
                    continue
                if issue.startswith("RES06 ") and (size not in EDGE_SIZES or launch.get("theme", "default") != "default"):
                    summary.setdefault("additional_edge_observations", []).append(f"{size}/{page}/{issue}")
                    continue
                key = f"{size}/{page}/{issue}"
                summary["findings"].append(key)
        glyphs = [g for f in frames.values() for g in f["glyphs"]]
        pool = frames.get("04-play-rolled", {})
        calibrated = (pool.get("outlineSample") or {}).get("coverageVersion") == 2
        if calibrated:
            try:
                verify_outline(folder / size, pool)
            except (KeyError, OSError, TypeError, ValueError) as exc:
                problems.append(f"{size} invalid native contour controls: {exc}")
        elif phase == "after" and policy == "freeze" and require_all:
            problems.append(f"{size} missing native contour coverage controls for the frozen build")
        edges = [e for f in frames.values() for e in f["edges"]]
        categories = {e["path"].split("/")[0] for e in edges if e["transition"] >= 0}
        if size in EDGE_SIZES and not {"card", "button", "panel"}.issubset(categories):
            problems.append(f"{size} missing scorable panel/button/card edges: {sorted(categories)}")
        if not pool.get("dieDesign") or not pool.get("outlineDesign") or len(pool.get("hits", [])) < 3:
            problems.append(f"{size} missing projected mesh, outline or pointer measurements")
        if len(sample_images(frames.get("14-illustrations", {"images": []}))) != 12:
            problems.append(f"{size} missing illustration samples")
        m = {"pages": len(frames), "glyphs": len(glyphs), "min_ink": min((g["inkHeight"] for g in glyphs), default=None),
             "images": sum(len(f["images"]) for f in frames.values()), "edge_max": max((e["transition"] for e in edges), default=None),
             "die": pool.get("dieDesign"), "outline": pool.get("outlineDesign"),
             "outline_method": "calibrated-coverage-v2" if calibrated else "threshold-count-v1",
             "legacy_outline": pool.get("legacyOutlineDesign") if calibrated else pool.get("outlineDesign"),
             "margin_points": sum(f["checkedMargins"] for f in frames.values()), "hit_results": pool.get("hits", [])}
        measures[size] = m
        table.append(f"| {size} | {m['pages']}/15 | {m['glyphs']} / {m['min_ink']} | {m['images']} | {m['die']} | {m['outline']} | {m['edge_max']} |")
    dice = [m["die"] for m in measures.values() if m["die"]]
    strokes = [m["outline"] for m in measures.values() if m["outline"]]
    methods = {m["outline_method"] for m in measures.values() if m["outline"]}
    if len(methods)>1:
        problems.append("Mixed contour measurement methods within one window matrix")
    legacy_strokes = [m["legacy_outline"] for m in measures.values() if m["legacy_outline"]]
    if len(legacy_strokes)>=2:
        summary["relative"]["legacy_outline_spread_px"] = max(legacy_strokes)-min(legacy_strokes)
    if len(dice) >= 2:
        spread = (max(dice) / min(dice) - 1) * 100
        summary["relative"]["die_spread_percent"] = spread
        if spread > 1:
            summary["findings"].append(f"RES03 projected die spread {spread:.3f}% exceeds 1%")
    if len(strokes) >= 2:
        spread = max(strokes) - min(strokes)
        summary["relative"]["outline_spread_px"] = spread
        if spread > .5:
            summary["findings"].append(f"RES03 normalized contour spread {spread:.3f}px exceeds 0.5px")
    if not sizes:
        problems.append("No windowed tests found")
    summary["complete_matrix"] = len(measures) == len(SIZES) and not problems
    summary["status"] = ("INCOMPLETE" if problems or not require_all else "FINDINGS" if summary["findings"] else "PASS")
    if inspection_only:
        return summary
    save(folder / "report.json", summary)
    lines = ["# V1.1.4 分辨率巡检", "", f"结果为 {summary['status']}。固定 GameView 截图。4K 与超宽未在真机验证。", "",
             "| 窗口 | 画面 | 字串数 / 最小墨迹高 px | 可见图片数 | 骰宽 / 缩放 | 轮廓宽 / 缩放 | 墨线最大过渡 px |",
             "| --- | --- | --- | --- | --- | --- | --- |", *table, "",
             f"纹理处置范围 {policy}。待 CP1 签署的非样例内容插画采样 {len(summary['pending_content'])} 项。未结项 {len(summary['findings'])} 条。证据缺项 {len(problems)} 条。逐项结果见 [报告](report.json)。", "",
             "## 查看实图", ""]
    if summary.get("failed_visual_tests"):
        lines[2] += f" {len(summary['failed_visual_tests'])} 档的严格 Unity 外观断言失败，逐项实测结果已保留。"
    lines += [f"- {size} " + " · ".join(f"[{page}]({size}/{page}.png)" for page in PAGES) for size in measures]
    (folder / "REPORT.md").write_text("\n".join(lines) + "\n", "utf-8")
    print(f"{summary['status']}: {folder/'REPORT.md'}; {len(problems)} integrity issues; {len(summary['findings'])} findings")
    baseline = folder.parent.name == "before"
    return int(bool(problems or (summary["findings"] and not baseline)))


def crop_samples(folder, size, gallery):
    from PIL import Image
    data = load(folder / size / "14-illustrations.json")
    with Image.open(folder / size / "14-illustrations.png") as screen:
        factor = data["scale"]
        w, h = screen.size
        left, top = (w - 1920 * factor) / 2, (h - 1080 * factor) / 2
        for idx, name in enumerate(IDS):
            x, y = 100 + idx % 6 * 300, 180 + idx // 6 * 398
            bounds = tuple(round(value) for value in
                           (left + x * factor, top + y * factor, left + (x + 176) * factor, top + (y + 176) * factor))
            screen.crop(bounds).save(gallery / f"{folder.parent.name}-{size}-{name}.png")
    return sample_images(data)


def compare(args):
    out = args.out
    gallery = out / "gallery"
    gallery.mkdir(parents=True, exist_ok=True)
    rows, assets = [], {}
    problems = []
    for size in ART_SIZES:
        try:
            a = crop_samples(args.before, size, gallery)
            b = crop_samples(args.after, size, gallery)
        except (OSError, ValueError) as exc:
            problems.append(f"{size}: {exc}")
            continue
        for card in IDS:
            if card not in a or card not in b:
                problems.append(f"{size}/{card}: missing observed textures")
                continue
            old, new = a[card], b[card]
            if max(new["textureWidth"], new["textureHeight"]) > 512 or new["mipCount"] < 2:
                problems.append(f"{size}/{card}: after importer differs from 512+mips")
            if max(old["textureWidth"], old["textureHeight"]) <= 512 or old["mipCount"] != 1:
                problems.append(f"{size}/{card}: before importer is already modified")
            if size == "1920x1080":
                assets[card] = {"before": old, "after": new, "estimated_payload_before": payload(old), "estimated_payload_after": payload(new)}
            rows.append(f'<tr><th>{size} / {card}</th>' + "".join(
                f'<td><img src="gallery/{tag}-{size}-{card}.png" alt="{tag} {size} {card}"></td>' for tag in ("before", "after")) + "</tr>")
    if len(assets) != 12:
        problems.append("12 baseline/after imported texture records required at 1080p")
    if any(None in (a["estimated_payload_before"], a["estimated_payload_after"]) for a in assets.values()):
        problems.append("unrecognized texture format; verify packaged texture payload")
    byte_sums = {}
    if len(assets) == 12:
        for tag in ("before", "after"):
            byte_sums[tag + "_profiler_bytes"] = sum(a[tag]["runtimeBytes"] for a in assets.values())
            pay = [a["estimated_payload_" + tag] for a in assets.values()]
            byte_sums[tag + "_gpu_payload_bytes"] = sum(pay) if all(p is not None for p in pay) else None
    save(out / "illustrations.json", {"native_display": "4K/ultrawide not physically verified", "integrity": problems,
         "bytes": byte_sums, "assets": assets})
    title = "12 张插画导入前后实图"
    header = f"<!doctype html><html lang=zh><meta charset=utf-8><title>{title}</title><style>body{{font:16px system-ui}}td,th{{padding:6px;border:1px solid #bbb}}img{{display:block;image-rendering:pixelated}}</style><h1>{title}</h1>"
    desc = "<p>图片以原始物理像素显示。每格来自相应 GameView 的无损截图裁切；4K 未在真机验证。Profiler 数值为编辑器纹理对象驻留字节。包内纹理载荷按实际格式、尺寸和各级 mip 块数估计，最终压缩安装包差值需要比较相同设置的两次构建。</p>"
    (out / "index.html").write_text(header + desc + "<pre>" + html.escape(json.dumps(byte_sums, indent=2)) + "</pre><ul>" +
        "".join("<li>" + html.escape(p) + "</li>" for p in problems) + "</ul><table><tr><th>窗口与卡牌<th>之前<th>512 + mip</tr>" +
        "".join(rows) + "</table></html>", "utf-8")
    print(f"{out/'index.html'}; {len(problems)} integrity issues")
    return int(bool(problems))


def index_themes(args):
    root = Path(__file__).resolve().parents[1]
    reports = {}
    for supplied in args.reports:
        path = supplied.resolve()
        report = load(path)
        theme = report.get("theme")
        if (theme not in THEMES or theme in reports or report.get("status") != "PASS"
                or report.get("sampling_policy") != "freeze" or report.get("complete_matrix") is not True):
            raise ValueError(f"{path}: expected a distinct, complete, passing theme")
        reports[theme] = {"path": path.relative_to(root).as_posix(), "sha256": hashfile(path)}
    if set(reports) != set(THEMES):
        raise ValueError("Missing theme matrices: " + ", ".join(sorted(set(THEMES) - reports.keys())))
    args.out.parent.mkdir(parents=True, exist_ok=True)
    save(args.out, {"schema": "v114-theme-matrices-1", "reports": reports})
    return 0


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(required=True)
    run = sub.add_parser("run")
    run.add_argument("--phase", choices=("before", "after"), required=True)
    run.add_argument("--run-id", required=True, type=lambda s: s if re.fullmatch("[a-zA-Z0-9_-]+", s) else parser.error("invalid --run-id"))
    run.add_argument("--size", action="append", choices=SIZES, help="May be repeated. Omit for the entire matrix.")
    run.add_argument("--theme", choices=THEMES, default="default", help="Use a separate run ID for each theme.")
    run.add_argument("--unity", type=Path)
    run.add_argument("--decisions", type=Path)
    run.add_argument("--policy", choices=("cp1", "freeze"), default="freeze")
    run.set_defaults(func=launch)
    rep = sub.add_parser("summarize")
    rep.add_argument("folder", type=Path)
    rep.add_argument("--decisions", type=Path)
    rep.add_argument("--policy", choices=("cp1", "freeze"), default="freeze")
    rep.set_defaults(func=lambda a: summarize(a.folder, a.decisions, policy=a.policy))
    comp = sub.add_parser("compare")
    comp.add_argument("--before", type=Path, required=True)
    comp.add_argument("--after", type=Path, required=True)
    comp.add_argument("--out", type=Path, required=True)
    comp.set_defaults(func=compare)
    index = sub.add_parser("index-themes", help="Bind the six complete after-run reports for the release gate.")
    index.add_argument("reports", type=Path, nargs=6)
    index.add_argument("--out", type=Path, required=True)
    index.set_defaults(func=index_themes)
    args = parser.parse_args()
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
