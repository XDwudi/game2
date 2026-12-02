"""Explain measured desktop and menu-tray upscaling using the actual frozen source and frame."""
import argparse
from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))
from art_v11.install_menu_tray import DENSITIES, FRAME
from v114_resolution import THEMES, hashfile, load, png_size, save


def describe(theme, metric, installed, source_hash):
    width, height = png_size(installed)
    if (width, height) != (metric["textureWidth"], metric["textureHeight"]):
        raise ValueError(f"The imported texture is smaller than its installed source: {installed}")
    asset = metric["assetPath"]
    if metric["path"] == "Art07Felt/_TableMap":
        allowed = {f"Assets/Resources/Themes/{theme}/Table/{name}_scene.png" for name in ("table", "page")}
        allowed.update(f"Assets/Resources/ChapterTables18/{theme}_{name}.png" for name in ("play", "page"))
        if theme == "default":
            allowed.add("Assets/Art/Art072/Backgrounds/bg_table_scene.png")
        if asset not in allowed:
            return None
        return {"disposition": "table-report-only", "source": asset,
                "reason": f"桌面原件 {width}×{height}，以完整原生尺寸导入。本帧放大 {metric['upsample']:.3f} 倍。按方案 §12A.3 登记原图上限。"}
    if metric["path"] != "Art07Felt/_MenuTray17" or asset != f"Assets/Resources/MenuArt17/{theme}.png":
        return None
    folder = ROOT / "ArtSource/Art11" / theme / "menu"
    install = load(folder / "install.json")
    original = folder / install["revision"] / "original.png"
    if (install["sha256"] != source_hash or hashfile(original) != install["sourceSha256"]
            or tuple(install["frame"]) != (width, height)):
        raise ValueError(f"Unknown menu installation: {theme}")
    left, top, right, bottom = install["alphaCrop"]
    crop_width, crop_height = right - left, bottom - top
    native = max(crop_width / FRAME[0], crop_height / FRAME[1])
    best = max(d for d in DENSITIES if d <= native)
    if (width, height) != tuple(round(n * best) for n in FRAME):
        raise ValueError(f"{theme}: original supports a higher menu-tray density of {best}")
    return {"disposition": "approved-original-insufficient", "source": original.relative_to(ROOT).as_posix(),
            "original_sha256": install["sourceSha256"], "alphaCrop": install["alphaCrop"],
            "reason": f"签署原图的有效裁切为 {crop_width}×{crop_height}，已按其能支持的最高档 {best:g} 倍安装。本帧放大 {metric['upsample']:.3f} 倍，按 D3 保留原画。"}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("folder", type=Path, help="An after-run folder containing the original frames and report.json")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    folder = args.folder.resolve()
    report = load(folder / "report.json")
    theme = report["theme"]
    if theme not in THEMES or report["integrity"] or folder.parent.name != "after":
        raise ValueError("First produce a theme-identified after-run report with complete frame provenance")
    result = {}
    for size, pages in report["sampling"].items():
        for page, measured in pages.items():
            screenshot = folder / size / (page + ".png")
            frame = folder / size / (page + ".json")
            candidates = [m for m in measured["images"] if m["upsample"] > 1.251 and
                          m["path"] in ("Art07Felt/_TableMap", "Art07Felt/_MenuTray17")]
            if not candidates:
                continue
            if hashfile(frame) != measured["frame_sha256"] or hashfile(screenshot) != measured["screenshot_sha256"]:
                raise ValueError(f"Changed capture: {size}/{page}")
            raw = load(frame)
            for row in candidates:
                metric = raw["images"][row["index"]]
                identity = row["identity"]
                if (metric["path"] != row["path"] or metric["assetPath"] != identity["assetPath"]
                        or metric["upsample"] != row["upsample"] or raw["theme"] != theme):
                    raise ValueError(f"Changed texture identity: {size}/{page}")
                installed = ROOT / "DicePrototype" / metric["assetPath"]
                if hashfile(installed) != identity["sourceSHA256"]:
                    raise ValueError(f"Run against the same installed source: {installed}")
                note = describe(theme, metric, installed, identity["sourceSHA256"])
                if note:
                    note.update(asset_sha256=identity["sourceSHA256"], frame_sha256=measured["screenshot_sha256"],
                                evidence={"file": screenshot.relative_to(folder).as_posix(), "sha256": measured["screenshot_sha256"]})
                    result[f"{size}/{page}/RES05 upscale {metric['path']}"] = note
    save(args.out, result)
    print(f"{theme}: {len(result)} measured native-source upscales")


if __name__ == "__main__":
    main()
