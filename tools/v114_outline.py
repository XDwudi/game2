"""Verify physical contour coverage from five native screenshots on the same renderer."""
import hashlib
import math
from pathlib import Path
from statistics import median

from PIL import Image


def read_bound_image(path, digest):
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError(f"outline screenshot hash differs: {path.name}")
    with Image.open(path) as image:
        return image.convert("RGB")


def transfer_table(color_space):
    if color_space not in ("Linear", "Gamma"):
        raise ValueError(f"unknown render color space {color_space}")
    def resolve(code):
        value = code / 255
        if color_space == "Gamma":
            return value
        return value / 12.92 if value <= .04045 else ((value + .055) / 1.055) ** 2.4
    return [resolve(i) for i in range(256)]


def measure_rows(images, rows, lookup):
    on, off, black, white, restored = images
    visible_widths, coverage_widths = [], []
    unstable = invalid = 0
    for y in rows:
        visible_width = coverage = 0
        for x in range(on.width):
            paint, bare, lo, hi, after = [image.getpixel((x, y)) for image in images]
            visible = max(abs(a-b) for a,b in zip(paint,bare)) >= 18
            visible_width += visible
            unstable += paint != after
            invalid += any(high < low for low,high in zip(lo,hi)) or (visible and lo == hi)
            coverage += sum(lookup[high]-lookup[low] for low,high in zip(lo,hi)) / 3
        visible_widths.append(visible_width)
        coverage_widths.append(coverage)
    return visible_widths, coverage_widths, unstable, invalid


def verify(folder, frame):
    """Recompute the feature from PNGs; require the reported widths and both controls to agree."""
    sample = frame["outlineSample"]
    if sample["coverageVersion"] != 2 or sample["threshold"] != 18 or len(sample["screenRows"]) != 5:
        raise ValueError("outline sample contract changed")
    page = frame["page"]
    root = Path(folder) / "outline" / page
    states = ("on", "off", "black", "white", "restored")
    images = [read_bound_image(root / f"{state}.png",sample[state+"Sha"]) for state in states]
    full = read_bound_image(Path(folder) / (page+".png"),frame["screenshotSha256"])
    x,y,w,h = [sample[k] for k in ("x", "y", "width", "height")]
    if full.size != (frame["width"],frame["height"]) or not (0<=x<x+w<=full.width and 0<=y<y+h<=full.height):
        raise ValueError("outline rectangle outside captured GameView")
    if any(image.size != (w,h) for image in images):
        raise ValueError("outline crop size differs")
    if x!=max(0,min(frame["width"]-1,int(sample["hitXMin"]))) or x+w!=min(frame["width"],int(sample["centerX"])):
        raise ValueError("outline sample does not span the die's original hit/centre interval")
    for offset,screen_y in zip(range(-2,3),sample["screenRows"]):
        expected=max(0,min(frame["height"]-1,sample["centerY"]+offset*frame["scale"]*3))
        if abs(screen_y-expected)>.50001:
            raise ValueError("outline row departs from the original three-design-pixel spacing")
    if full.crop((x,full.height-y-h,x+w,full.height-y)).tobytes() != images[0].tobytes():
        raise ValueError("outline-on crop differs from the GameView")
    rows = [h-1-(sy-y) for sy in sample["screenRows"]]
    if min(rows)!=0 or max(rows)!=h-1 or sorted(set(rows),reverse=True)!=rows:
        raise ValueError("invalid five outline rows")
    visible,widths,unstable,invalid = measure_rows(images,rows,transfer_table(sample["colorSpace"]))
    if visible != sample["lineWidths"] or len(sample["coverageWidths"])!=5 or any(
            not math.isclose(a,b,abs_tol=.0001) for a,b in zip(widths,sample["coverageWidths"])):
        raise ValueError("saved outline widths do not reproduce")
    if (unstable,invalid)!=(sample["unstablePixels"],sample["invalidControlPixels"]):
        raise ValueError("saved outline controls do not reproduce")
    if unstable or invalid or not any(visible):
        raise ValueError(f"outline evidence is unstable, invalid or invisible: {unstable}, {invalid}, {visible}")
    physical = median(widths)
    visible_widths = sorted(v for v in visible if v)
    legacy = visible_widths[len(visible_widths)//2]
    expected = (physical,physical/frame["scale"],legacy,legacy/frame["scale"])
    keys = ("outlinePixels","outlineDesign","legacyOutlinePixels","legacyOutlineDesign")
    if physical<=0 or not all(math.isclose(frame[k],v,abs_tol=.0002) for k,v in zip(keys,expected)):
        raise ValueError("outline medians or normalization do not reproduce")
    return physical,physical/frame["scale"]
