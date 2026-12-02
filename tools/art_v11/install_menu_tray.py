"""Install a verified menu tray at a native density within the 1060 by 552 design rectangle."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import uuid

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
FRAME = (1060, 552)
# These quarter steps preserve the exact aspect ratio with integer physical dimensions.
DENSITIES = (1, 1.25, 1.5, 1.75, 2)


def install_import_settings(target, theme, density=1):
    reference = target.with_name("default.png.meta")
    if theme == "default" and density == 1 and not reference.exists():
        return
    template = reference.read_text(encoding="utf-8")
    pattern = r"(?m)^guid: ([0-9a-f]{32})$"
    source_guid = re.search(pattern, template)
    if source_guid is None:
        raise ValueError("The default tray importer must have a Unity GUID.")
    meta = target.with_suffix(".png.meta")
    if meta.exists():
        existing_guid = re.search(pattern, meta.read_text(encoding="utf-8"))
        if existing_guid is None:
            raise ValueError(f"Invalid existing Unity GUID in {meta}")
        guid = existing_guid.group(1)
    else:
        guid = uuid.uuid5(uuid.UUID(source_guid.group(1)), theme).hex
    settings = re.sub(pattern, "guid: " + guid, template, count=1)
    # The smallest supported window uses 2/3 of a physical pixel per design unit.
    use_mips = density / (720 / 1080) > 2
    for key, value in (("enableMipMap", int(use_mips)), ("filterMode", 2 if use_mips else 1)):
        settings, count = re.subn(rf"(?m)^(    {key}: )\d+$", rf"\g<1>{value}", settings)
        if count != 1:
            raise ValueError(f"Missing or ambiguous tray importer setting: {key}")
    if not meta.exists() or meta.read_text(encoding="utf-8") != settings:
        meta.write_text(settings, encoding="utf-8", newline="\n")


def install(theme, revision, density=1):
    if density not in DENSITIES:
        raise ValueError(f"Tray density must be one of {DENSITIES}.")
    frame = tuple(int(length * density) for length in FRAME)
    source_dir = ROOT / "ArtSource/Art11" / theme / "menu" / revision
    record = json.loads((source_dir / "record.json").read_text(encoding="utf8"))
    source = source_dir / "original.png"
    digest = hashlib.sha256(source.read_bytes()).hexdigest()
    if not record["runValid"] or record["output"]["sha256"] != digest:
        raise ValueError("A verified artgen revision matching the archived PNG is required.")
    with Image.open(source) as image:
        if image.mode != "RGBA":
            raise ValueError("Menu tray must have a transparent alpha channel.")
        bounds = image.getchannel("A").point(lambda value: 255 if value >= 8 else 0).getbbox()
        if not bounds:
            raise ValueError("The tray is entirely transparent.")
        left, top, right, bottom = bounds
        # Keep the antialiased outer lip and its short contact shadow.
        crop = (max(0,left-4), max(0,top-4), min(image.width,right+4), min(image.height,bottom+4))
        tray = image.crop(crop)
        scale = min(frame[0] / tray.width, frame[1] / tray.height)
        if scale > 1:
            raise ValueError(f"The {tray.width}×{tray.height} native crop cannot fill a {frame[0]}×{frame[1]} frame without upscaling.")
        size = tuple(round(value * scale) for value in tray.size)
        tray = tray.resize(size, Image.Resampling.LANCZOS)
    offset = tuple((outer - inner) // 2 for outer, inner in zip(frame, size))
    result = Image.new("RGBA",frame)
    result.paste(tray,offset)
    target = ROOT / "DicePrototype/Assets/Resources/MenuArt17" / (theme+".png")
    target.parent.mkdir(parents=True,exist_ok=True)
    install_import_settings(target, theme, density)
    result.save(target)
    entry = {"revision":revision,"sourceSha256":digest,"alphaCrop":crop,"frame":frame,"size":size,
             "offset":offset,"asset":target.relative_to(ROOT).as_posix(),
             "sha256":hashlib.sha256(target.read_bytes()).hexdigest()}
    (source_dir.parent / "install.json").write_bytes((json.dumps(entry,indent=2)+"\n").encode("utf8"))


if __name__ == "__main__":
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument("theme", choices=["default","swiss","sancai","comic","deco","glass"])
    cli.add_argument("revision", type=lambda value: value if value.startswith("r") and value[1:].isdigit()
                     else cli.error("revision must be an rNN directory"))
    cli.add_argument("--density", type=float, choices=DENSITIES, default=1,
                     help="physical pixels per design unit; requires sufficient original artwork")
    args = cli.parse_args()
    install(args.theme,args.revision,args.density)
