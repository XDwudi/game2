"""V1.1.7 A2: labelled sheets of the eight-sided die from the pictures of V117D8PicturesPlayModeTests.

    python evidence/v117/ui/a2/a2_sheets.py <picture-folder> <out-folder> [style]

Crops only: nothing is redrawn or scaled, except the row marked x2 (nearest neighbour).
"""
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

LABELS = ["普通 红", "普通 蓝", "金", "光滑", "粗糙", "玻璃", "临时", "加权"]


def font(size):
    for name in ("msyh.ttc", "simhei.ttf"):
        path = pathlib.Path(r"C:\Windows\Fonts") / name
        if path.exists():
            return ImageFont.truetype(str(path), size)
    return ImageFont.load_default()


def finishes(src, out, style):
    """The eight finishes, large and at the size of a hand of ten, eight-sided above six-sided."""
    large = Image.open(src / f"{style}-30-finishes-large.png").convert("RGB")
    small = Image.open(src / f"{style}-31-finishes-actual.png").convert("RGB")
    k = large.width / 1920
    top = large.crop((0, int(150 * k), large.width, int(900 * k)))
    band = small.crop((int(400 * k), int(390 * k), int(1520 * k), int(690 * k)))
    sheet = Image.new("RGB", (large.width, top.height + band.height + int(60 * k)), "white")
    sheet.paste(top, (0, int(40 * k)))
    sheet.paste(band, (int(400 * k), top.height + int(50 * k)))
    draw = ImageDraw.Draw(sheet)
    f = font(int(24 * k))
    for i, label in enumerate(LABELS):
        draw.text((int((150 + i * 231) * k), int(20 * k)), label, fill="black", font=f, anchor="mm")
    draw.text((int(20 * k), top.height + int(150 * k)), "下面是十颗骰子时的\n实际大小（0.95）", fill="black", font=font(int(20 * k)))
    sheet.save(out / f"{style}-finishes-{large.width}x{large.height}.png")


def main():
    src, out = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    style = sys.argv[3] if len(sys.argv) > 3 else "default"
    out.mkdir(parents=True, exist_ok=True)
    finishes(src, out, style)


if __name__ == "__main__":
    main()
