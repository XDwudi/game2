"""Rebuild or verify the two p1.1.4 default nine-slices from their pinned 512px sources."""
import argparse
import hashlib
import io
from pathlib import Path
import re

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "DicePrototype/Assets"
DEST = ASSETS / "Art/Art114/Surfaces"
# Filename, unique original path, approved source bytes, original GUID, derived GUID and mip bias.
SLICES = (
    ("ui_button_bevel", "Art/Art073/Surfaces", "5a7c0f11fcbaf751e318139fc35054ac1d6ac9a264ef9074365a42823bf6faf3",
     "7c255efb6f2b0bf4ab751a8a2eb8d8cb", "126defeafded4a4990124324f891f873", "-0.5"),
    ("ui_chip_formula", "Art/Art11/Surfaces", "c8f94ad776ce3e56c6e7bd6eb73b9fe421bd4e1978070be803a6dd01020a23d2",
     "2b57149e976afac408a619304b3ef43c", "2cae6fe2a9184a1ea45e8d3390342485", "0"),
)

def generate(source):
    with Image.open(io.BytesIO(source)) as image:
        if image.size != (512, 512) or image.mode != "RGBA":
            raise ValueError("Expected native 512×512 RGBA")
        pixels = np.asarray(image)
    # Per axis [64,448) is 384 exact copies of index 63. The 40px borders, corners
    # and the distinct first interior row/column of the bevel all remain intact.
    keep = np.r_[0:64, 448:512]
    compact = pixels[keep][:, keep]
    inverse = np.r_[0:64, np.repeat(63, 384), 64:128]
    if not np.array_equal(compact[inverse][:, inverse], pixels):
        raise ValueError("The compact sprite cannot reproduce every original RGBA byte")
    out = io.BytesIO()
    Image.fromarray(compact).save(out, format="PNG")
    return out.getvalue()

def field(meta, name):
    matches = re.findall(r"(?m)^[ ]*" + re.escape(name) + r": ([^\r\n]+)$", meta)
    if len(matches) != 1:
        raise ValueError("Missing or ambiguous Unity texture importer field " + name)
    return matches[0]

def effective_importer(meta):
    # Single sprite mode ignores legacy multiple-sprite tables. Identity and the
    # approved bias have separate checks. Every other importer field must agree.
    value = re.sub(r"(?ms)^  internalIDToNameTable:.*?^  externalObjects:", "  externalObjects:", meta)
    value = re.sub(r"(?ms)^    sprites:.*?^    outline:", "    outline:", value)
    value = re.sub(r"(?m)^guid: [0-9a-f]{32}\n|^    mipBias: [^\n]+\n", "", value)
    return [line.rstrip() for line in value.splitlines()]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--write", action="store_true", help="write the derived PNGs")
    modes.add_argument("--check", action="store_true", help="verify committed output (default)")
    args = parser.parse_args()
    mapping = (ASSETS / "Resources/DefaultSlices114.asset").read_text(encoding="utf8")
    prepared = []
    for name, folder, pinned, source_guid, target_guid, bias in SLICES:
        original = ASSETS / folder / (name + ".png")
        dest = DEST / original.name
        raw = original.read_bytes()
        if hashlib.sha256(raw).hexdigest() != pinned:
            raise ValueError("Unapproved source bytes: " + str(original))
        original_meta = original.with_suffix(".png.meta").read_text(encoding="utf8")
        target_meta = dest.with_suffix(".png.meta").read_text(encoding="utf8")
        if effective_importer(original_meta) != effective_importer(target_meta):
            raise ValueError(f"Single-sprite importer differs from its original: {name}")
        for meta, guid, mip_bias in ((original_meta,source_guid,"0"), (target_meta,target_guid,bias)):
            for key,value in {"guid":guid, "enableMipMap":"1", "filterMode":"2", "aniso":"1",
                              "mipBias":mip_bias, "spriteMode":"1", "textureType":"8",
                              "spritePixelsToUnits":"200", "spriteBorder":"{x: 40, y: 40, z: 40, w: 40}"}.items():
                # Ignore inactive legacy sheet records; these top-level settings control single sprites.
                settings = meta.partition("  spriteSheet:")[0]
                if field(settings,key) != value:
                    raise ValueError(f"Wrong {name} importer {key}, expected {value}")
        slot = "bevel" if name=="ui_button_bevel" else "chip"
        for suffix,guid in (("Source",source_guid),("Compact",target_guid)):
            expected = f"  {slot}{suffix}: {{fileID: 21300000, guid: {guid}, type: 3}}"
            if expected not in mapping.splitlines():
                raise ValueError(f"Wrong {slot}{suffix} sprite binding")
        prepared.append((dest,generate(raw)))
    for dest,expected in prepared:
        if args.write:
            dest.write_bytes(expected)
        if dest.read_bytes() != expected:
            raise ValueError("Stale derived sprite: " + str(dest))
        print(dest.relative_to(ROOT).as_posix(),hashlib.sha256(expected).hexdigest())

if __name__=="__main__":
    main()
