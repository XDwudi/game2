"""The card slots in the two player texts of p1.1.7 come from the configuration.

python tools/v117_player_texts.py write   put the slots of every starting set into the player guide and the release notes
python tools/v117_player_texts.py check   both texts name every set with its dice, its trait and its slots as configured

Until the configuration is final the six calibrated sets read 待定稿, which `check`, the build identity, the package and the
release plan refuse.
"""
import argparse
import re
import sys
from pathlib import Path

if __package__:
    from . import v117_release_evidence as evidence
else:
    import v117_release_evidence as evidence

ROOT = Path(__file__).resolve().parents[1]
CONFIG = "DicePrototype/Assets/Game/Data/P0Config.json"
GUIDE = f"docs/PLAYER_README_{evidence.LINE.upper()}.txt"
NOTES = f"docs/specs/{evidence.LINE}/RELEASE_NOTES.md"
UNSETTLED = "待定稿"  # Marks a number of the player texts that waits for the final configuration.
SLOTS = rf"(?:{UNSETTLED}| ?\d+ 个起，最多 \d+ 个)"


def slots(row):
    return f"{row['initialControllerSlots']} 个起，最多 {row['maxOrdinaryControllerSlots']} 个"


def lines(path, row):
    """The pattern of the one line of a text that states the slots of a set: what stands before them, the slots, the rest."""
    name = row["displayName"]
    if path == GUIDE:
        return re.compile(rf"^({name}：.*卡牌栏位)({SLOTS})(。)$", re.M), " " + slots(row)
    return re.compile(rf"^(\| {name.removesuffix('骰组')} \|.*\| )({SLOTS})( \|)$", re.M), slots(row)


def fill(path, text, config):
    for row in config["startingSets"]:
        pattern, value = lines(path, row)
        text, count = pattern.subn(lambda m: m[1] + value + m[3], text)
        if count != 1:
            raise ValueError(f"{path} needs one line with the card slots of {row['displayName']}")
    return text


def problems(path, text, config):
    cards = {card["id"]: card["displayName"] for card in config["controllers"]}
    found = []
    for row in config["startingSets"]:
        pattern, value = lines(path, row)
        matches = pattern.findall(text)
        if len(matches) != 1:
            found.append(f"{row['displayName']}: one line with its card slots")
            continue
        before, stated, _ = matches[0]
        if stated != value:
            found.append(f"{row['displayName']}: card slots {value.strip()}, not {stated.strip()}")
        if f"{len(row['dice'])} 颗" not in before:
            found.append(f"{row['displayName']}: {len(row['dice'])} dice")
        trait = cards[row["traitControllerId"]] if row["traitControllerId"] else ""
        if trait and trait not in before:
            found.append(f"{row['displayName']}: its trait {trait}")
    if UNSETTLED in text:
        found.append("no " + UNSETTLED)
    return found


def read(root, path):
    return (root / path).read_text(encoding="utf-8-sig")


def check(root):
    config = evidence.load(root / CONFIG)
    found = [f"{path}: expected {p}" for path in (GUIDE, NOTES) for p in problems(path, read(root, path), config)]
    if found:
        raise ValueError(f"The player texts differ from the configuration (tools/{evidence.LINE}_player_texts.py write):\n" + "\n".join(found))


def write(root):
    config = evidence.load(root / CONFIG)
    texts = {path: fill(path, read(root, path), config) for path in (GUIDE, NOTES)}
    for path, text in texts.items():
        (root / path).write_text(text, encoding="utf-8", newline="\n")
    check(root)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("command", choices=("check", "write"))
    command = parser.parse_args().command
    try:
        (write if command == "write" else check)(ROOT)
    except ValueError as error:
        sys.exit(str(error))
    print("Player texts follow the configuration")


if __name__ == "__main__":
    main()
