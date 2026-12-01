"""Verify all six annotated menu tray floors against the installed transparent artwork."""
import argparse
import hashlib
import json
from pathlib import Path

from PIL import Image, ImageDraw, ImageStat


ROOT = Path(__file__).resolve().parents[2]
ART = ROOT / "DicePrototype/Assets/Resources/MenuArt17"
ORIGIN = (90, 424)
DESIGN_SIZE = (1060, 552)  # Art07Felt's menu-tray UV rectangle
STYLES = {"default", "comic", "deco", "glass", "sancai", "swiss"}


def physical_corners(image_size, corners):
    width, height = image_size
    if width * DESIGN_SIZE[1] != height * DESIGN_SIZE[0]:
        raise ValueError("Installed artwork must match the design aspect ratio")
    density = width / DESIGN_SIZE[0]
    return [((p["x"] - ORIGIN[0]) * density, (p["y"] - ORIGIN[1]) * density) for p in corners]


def check_floor(image, points):
    if len(points) != 4:
        raise ValueError("Expected four inner corners")
    for index, (x, y) in enumerate(points):
        if not 0 <= x < image.width or not 0 <= y < image.height:
            raise ValueError("Floor corner outside the installed tray image")
        x1, y1 = points[(index + 1) % 4]
        x2, y2 = points[(index + 2) % 4]
        if (x1 - x) * (y2 - y1) <= (y1 - y) * (x2 - x1):
            raise ValueError("Expected a convex clockwise floor in top-left image coordinates")
    mask = Image.new("L", image.size)
    ImageDraw.Draw(mask).polygon(points, fill=255)
    alpha = ImageStat.Stat(image.getchannel("A"), mask)
    minimum = alpha.extrema[0][0]
    if minimum < 250:
        raise ValueError(f"Floor includes transparent artwork, minimum alpha {minimum}")
    return {"coveredPixels": alpha.count[0], "minimumAlpha": minimum}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--art", type=Path, default=ART, help="directory of installed PNG files and floor.json")
    parser.add_argument("--overlay", type=Path, help="output directory for annotated reference images")
    parser.add_argument("--report", type=Path, help="optional JSON file with source hashes and measurements")
    args = parser.parse_args()
    annotation = args.art / "floor.json"
    rows = json.loads(annotation.read_text(encoding="utf-8"))["trays"]
    if len(rows) != len(STYLES) or {row["theme"] for row in rows} != STYLES:
        raise ValueError("Expected one quadrilateral per menu tray")
    checks = []
    for row in rows:
        theme = row["theme"]
        png = args.art / (theme + ".png")
        with Image.open(png) as source:
            image = source.convert("RGBA")
        try:
            corners = physical_corners(image.size, row["corners"])
            result = check_floor(image, corners)
        except ValueError as exc:
            raise ValueError(f"{theme}: {exc}") from exc
        checks.append({"theme": theme, "pngSha256": hashlib.sha256(png.read_bytes()).hexdigest(),
                       "imageSize": image.size, "physicalCorners": corners, **result})
        if args.overlay:
            args.overlay.mkdir(exist_ok=True, parents=True)
            ImageDraw.Draw(image).line(corners + corners[:1], fill="lime", width=2)
            image.save(args.overlay / (theme + ".png"))
    if args.report:
        report = {"designOrigin": ORIGIN, "floorSha256": hashlib.sha256(annotation.read_bytes()).hexdigest(), "checks": checks}
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(f"{len(checks)} tray floors verified, {sum(row['coveredPixels'] for row in checks):,} pixels")


if __name__ == "__main__":
    main()
