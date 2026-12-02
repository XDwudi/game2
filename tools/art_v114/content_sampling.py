"""Audit the import metadata of the six sets of active V1.1.4 content illustrations."""
import argparse
import hashlib
import json
from pathlib import Path
import re


ASSETS = Path("DicePrototype/Assets")
THEMES = ("default", "swiss", "sancai", "comic", "deco", "glass")


def inventory():
    config = json.loads((ASSETS / "Game/Data/P0Config.json").read_text("utf-8-sig"))
    groups = ("controllers", "consumables", "services", "diceUpgrades", "lootKinds")
    ids = [entry["id"] for group in groups for entry in config[group]]
    if len(set(ids)) != 190 or len(ids) != 190:
        raise ValueError("Expected 190 distinct active IDs in the V1.1.4 configuration")
    scene = (ASSETS / "Game/Scenes/Bootstrap.unity").read_text("utf-8-sig")
    bound = set()
    for field in ("contentIcons", "lootIllustrations15"):
        section = re.search(r"^  " + field + r":\n((?:  - [^\n]+\n)+)", scene, re.M)
        if not section:
            raise ValueError("Missing scene bindings: " + field)
        bound.update(re.findall(r"guid: ([a-f0-9]{32}),", section[1]))
    seen = set()
    entries = []
    for theme in THEMES:
        for key in ids:
            if theme != "default":
                path = ASSETS / f"Resources/Themes/{theme}/Art/illustration_{key}.png"
            elif key.startswith("L"):
                path = ASSETS / f"Art/Art11/Loot/illustration_{key}.png"
            else:
                path = ASSETS / f"Art/Art071/Illustrations/illustration_{key.lower()}.png"
            if not path.is_file():
                raise ValueError(f"{theme}/{key}: missing source {path}")
            meta = path.with_suffix(".png.meta")
            original = meta.read_bytes()
            guid = re.search(rb"^guid: ([0-9a-f]{32})\r?$", original, re.M)[1].decode()
            if guid in seen or (theme == "default") != (guid in bound):
                raise ValueError(f"{theme}/{key}: unexpected or duplicated binding {guid}")
            seen.add(guid)
            updated = sampling(original, meta)
            entries.append((meta, original, updated))
    if len(bound) != len(ids):
        raise ValueError(f"Unexpected default scene bindings: {len(bound)}")
    return entries


def sampling(data, path):
    def replace(pattern, value):
        nonlocal data
        data, count = re.subn(pattern, lambda m: m[1] + value, data, flags=re.M)
        if count != 1:
            raise ValueError(f"{path}: expected one match for {pattern!r}, found {count}")
    replace(rb"^(    enableMipMap: )\d+", b"1")
    replace(rb"^(    filterMode: )\d+", b"2")
    replace(rb"^(  maxTextureSize: )\d+", b"512")
    for target in (b"DefaultTexturePlatform", b"Standalone"):
        replace(rb"^(    buildTarget: " + target + rb"\r?\n    maxTextureSize: )\d+", b"512")
    return data


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--apply", action="store_true", help="Write the checked metadata after validating all 1,140 assets.")
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    entries = inventory()
    different = [(p, old, new) for p, old, new in entries if old != new]
    if args.apply:
        for path, original, updated in different:
            if path.read_bytes() != original:
                raise ValueError(f"{path}: changed during audit")
            path.write_bytes(updated)
    if args.report:
        records = [{"path": p.as_posix(), "before": hashlib.sha256(old).hexdigest(),
                    "after": hashlib.sha256(p.read_bytes()).hexdigest()} for p, old, _ in entries]
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(records, indent=2) + "\n", encoding="utf-8")
    print(f"themes={len(THEMES)} activeIllustrations={len(entries)} changes={len(different)} applied={args.apply}")
    return int(bool(different) and not args.apply)


if __name__ == "__main__":
    raise SystemExit(main())
