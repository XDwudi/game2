"""Windowed V1.1.4 resolution evidence. Run from the game2 repository root."""
import argparse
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
else:
    from v114_window_font import FONT, preserve_window_font

SIZES = ("1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440", "3840x2160",
         "1280x800", "1920x1200", "2560x1600", "2560x1080", "3440x1440")
EDGE_SIZES = {"1280x720", "1366x768", "1600x900", "2560x1440"}
ART_SIZES = ("1280x720", "1920x1080", "2560x1440", "3840x2160")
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
    for size in names:
        folder = run_dir / size
        if folder.exists() and any(folder.iterdir()):
            raise SystemExit(f"Evidence already exists: {folder}; use a fresh --run-id to repeat this size.")
        folder.mkdir(exist_ok=True)
        log = (folder / "editor.log").resolve()
        existing = set(Path("evidence").glob("*/unity/nunit-*.xml"))
        env = dict(os.environ, V114_RES_DIR=str(folder.resolve()), V114_RES_PHASE=args.phase,
                   V114_RES_SIZE=size, V114_RES_THEME="default")
        args_ps = ["powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "tools/unity_windowed_tests.ps1",
                   "-GameView", size, "-Filter", TEST, "-Log", str(log)]
        if args.unity:
            args_ps.extend(["-Unity", str(args.unity.resolve())])
        probe = Path("DicePrototype/Assets/Game/Tests/PlayMode/V114ResolutionPlayModeTests.cs")
        git_head = subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip()
        launch = {"start_utc": utc(), "git": git_head, "probe_sha256": hashfile(probe),
                  "config_sha256": hashfile(Path("DicePrototype/Assets/Game/Data/P0Config.json")),
                  "driver_sha256": hashfile(Path(__file__)), "phase": args.phase}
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
    return summarize(run_dir, args.decisions, args.size is None)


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


def summarize(folder, decisions=None, require_all=True, inspection_only=False):
    launches = load(folder / "launches.json") if (folder / "launches.json").is_file() else {}
    if decisions:
        notes = decisions if isinstance(decisions, dict) else load(decisions)
        if not isinstance(notes, dict) or not all(isinstance(v, str) and v.strip() for v in notes.values()):
            raise ValueError("Dispositions must map exact size/page/issue strings to a non-empty explanation.")
    else:
        notes = {}
    sizes = list(SIZES) if require_all else [size for size in SIZES if size in launches]
    summary = {"scope": sizes, "measurements": {}, "findings": [], "resolved": {}, "integrity": [], "relative": {}}
    problems = summary["integrity"]
    measures = summary["measurements"]
    table = []
    for size in sizes:
        launch = launches.get(size, {})
        e = launch.get("evidence", {})
        if not launch.get("correct_view") or not e or launch.get("counts") not in ([1, 0, 0, 0], [0, 1, 0, 0]):
            problems.append(f"{size} windowed test, GameView or NUnit binding missing")
        elif not Path(e["binding"]).is_file() or not Path(e["xml"]).is_file() or hashfile(Path(e["binding"])) != e["binding_sha256"] or hashfile(Path(e["xml"])) != e["xml_sha256"]:
            problems.append(f"{size} NUnit report/binding changed")
        elif e["result"] != "Passed" or launch.get("exit") != 0:
            problems.append(f"{size} Unity test result {e['result']} / exit {launch.get('exit')}")
        frames = read_frames(folder / size, size, problems)
        if not frames:
            continue
        for page, frame in frames.items():
            for issue in frame["issues"]:
                if issue.startswith("RES06 ") and size not in EDGE_SIZES:
                    continue
                key = f"{size}/{page}/{issue}"
                # Reduction >2x w/o mips for a UI element is a hard failure. Only upscale allows a written disposition.
                if issue.startswith("RES05 upscale ") and key in notes:
                    summary["resolved"][key] = notes[key]
                else:
                    summary["findings"].append(key)
        glyphs = [g for f in frames.values() for g in f["glyphs"]]
        pool = frames.get("04-play-rolled", {})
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
             "margin_points": sum(f["checkedMargins"] for f in frames.values()), "hit_results": pool.get("hits", [])}
        measures[size] = m
        table.append(f"| {size} | {m['pages']}/15 | {m['glyphs']} / {m['min_ink']} | {m['images']} | {m['die']} | {m['outline']} | {m['edge_max']} |")
    dice = [m["die"] for m in measures.values() if m["die"]]
    strokes = [m["outline"] for m in measures.values() if m["outline"]]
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
             f"未结项 {len(summary['findings'])} 条。证据缺项 {len(problems)} 条。逐项结果见 [报告](report.json)。", "",
             "## 查看实图", ""]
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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(required=True)
    run = sub.add_parser("run")
    run.add_argument("--phase", choices=("before", "after"), required=True)
    run.add_argument("--run-id", required=True, type=lambda s: s if re.fullmatch("[a-zA-Z0-9_-]+", s) else parser.error("invalid --run-id"))
    run.add_argument("--size", action="append", choices=SIZES, help="May be repeated. Omit for the entire matrix.")
    run.add_argument("--unity", type=Path)
    run.add_argument("--decisions", type=Path)
    run.set_defaults(func=launch)
    rep = sub.add_parser("summarize")
    rep.add_argument("folder", type=Path)
    rep.add_argument("--decisions", type=Path)
    rep.set_defaults(func=lambda a: summarize(a.folder, a.decisions))
    comp = sub.add_parser("compare")
    comp.add_argument("--before", type=Path, required=True)
    comp.add_argument("--after", type=Path, required=True)
    comp.add_argument("--out", type=Path, required=True)
    comp.set_defaults(func=compare)
    args = parser.parse_args()
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
