"""Build the CP1 sample text or an offline p1.1.4 configuration from the reviewed tables.

--sample-out PATH writes the default-style sample catalog. --out PATH writes a full
candidate for review. --diff-rules [PATH] prints each changed non-text path and
returns failure if a gameplay field differs from the shipped p1.1.3 baseline.
Without arguments, check the repository's sample catalog for reproducibility.
"""
import argparse
import hashlib
import json
from copy import deepcopy
from pathlib import Path

import v113_config

ROOT = Path(__file__).resolve().parents[1]
CONFIG = ROOT / "DicePrototype/Assets/Game/Data/P0Config.json"
SAMPLE = ROOT / "DicePrototype/Assets/Resources/Data/CardText114.json"
SPEC = ROOT / "docs/specs/v114"
SAMPLE_IDS = "C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".split()
BASE_SHA = "3f7b0721ada18dba6c63cb9293f090f27f5d94dba073cbfacfc37fe17bd70bf7"
CONTENT_GROUPS = {"controllers", "consumables", "services", "lootKinds", "diceUpgrades", "bossModifiers"}


def baseline():
    cfg = v113_config.build()
    if hashlib.sha256(v113_config.render(cfg).encode()).hexdigest() != BASE_SHA:
        raise ValueError("p1.1.3 generator no longer matches the released configuration")
    return cfg


def table_rows(text):
    for line in text.splitlines():
        if line.startswith("| ") and line.endswith(" |"):
            yield [field.strip() for field in line[1:-1].split("|")]


def card_texts(cfg):
    catalog = {}
    originals = {card["id"]: card for card in cfg["controllers"]}
    for fields in table_rows((SPEC / "CARD_FACE_TEXT.md").read_text(encoding="utf-8")):
        cid = fields[0]
        if cid not in originals:
            if cid.startswith("C") and cid[1:].isdigit():
                raise ValueError(f"unknown card {cid}")
            continue
        if len(fields) != 5 or cid in catalog:
            raise ValueError(f"malformed or duplicate row for {cid}")
        _, name, value, text, _ = fields
        if name != originals[cid]["displayName"] or not value or not 0 < len(text) <= 16:
            raise ValueError(f"invalid face for {cid}")
        catalog[cid] = {"id": cid, "faceValue": value, "faceText": text}
    if set(catalog) != set(originals):
        raise ValueError("face-text IDs differ from the shipped card catalog")
    return catalog


def sample(cfg, catalog):
    editorial = (SPEC / "TEXT_CHANGES.md").read_text(encoding="utf-8")
    notes = {}
    for fields in table_rows(editorial.partition("### 道具、服务")[0]):
        cid = fields[0].split()[0]
        if cid in catalog:
            notes[cid] = (fields[2].split("<br>"), [] if fields[3] == "—" else fields[3].split("<br>"))
    terms = dict((f[0], f[2]) for f in table_rows(editorial.partition("### 术语与旧入口")[2].partition("以下")[0]) if f[0] in catalog)
    cards = []
    for cid in SAMPLE_IDS:
        original = next(c for c in cfg["controllers"] if c["id"] == cid)
        visible, more = notes.get(cid, ([], []))
        if len(visible) > 3 or any(len(t) > 28 for t in visible + more):
            raise ValueError(f"invalid detail rows for {cid}")
        if bool(original["details"]) != bool(visible):
            raise ValueError(f"missing or unexpected details for {cid}")
        cards.append(dict(catalog[cid], effect=terms.get(cid, original["shortText"]), tips=visible, more=more))
    return {"cards": cards}


def rule_diff(old, new, path=()):
    # Limit exceptions by location as well as spelling. In particular a nested
    # 'description' inside a parameter object is not a content-text field.
    if path == ("configVersion",) and new in ("p1.1.3", "p1.1.4"):
        return
    if len(path) == 3 and path[0] in CONTENT_GROUPS and isinstance(path[1], int):
        if path[2] in {"description", "shortText", "details", "hint"} and isinstance(new, str):
            return
        if path[0] == "controllers" and path[2] in {"faceValue", "faceText"} and isinstance(new, str):
            return
    if type(old) is not type(new):
        yield path
    elif isinstance(old, dict):
        for key in sorted(set(old) | set(new)):
            yield from rule_diff(old.get(key, MISSING), new.get(key, MISSING), path + (key,))
    elif isinstance(old, list):
        if len(old) != len(new):
            yield path
        for index, (a, b) in enumerate(zip(old, new)):
            yield from rule_diff(a, b, path + (index,))
    elif old != new:
        yield path


MISSING = object()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group()
    action.add_argument("--diff-rules", metavar="PATH", nargs="?", const=CONFIG, type=Path)
    action.add_argument("--sample-out", type=Path)
    action.add_argument("--out", type=Path)
    args = parser.parse_args()
    old = baseline()
    if args.diff_rules is not None:
        differences = list(rule_diff(old, json.loads(args.diff_rules.read_text(encoding="utf-8-sig"))))
        for path in differences:
            print(".".join(map(str, path)))
        return int(bool(differences))
    catalog = card_texts(old)
    if args.out:
        data = deepcopy(old)
        data["configVersion"] = "p1.1.4"
        for card in data["controllers"]:
            face = catalog[card["id"]]
            card.update(faceValue=face["faceValue"], faceText=face["faceText"])
        output = args.out
    else:
        data, output = sample(old, catalog), args.sample_out
    encoded = (json.dumps(data, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    if output:
        output.write_bytes(encoded)
        return 0
    if not SAMPLE.exists() or SAMPLE.read_bytes() != encoded:
        print(f"sample catalog differs: {SAMPLE}")
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
