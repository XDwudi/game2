"""Build the CP1 sample text or an offline p1.1.4 configuration from the reviewed tables.

--cp1-config-out PATH writes the p1.1.4 CP1 configuration (N1 text only).
--check-n1 PATH checks the candidate's version and its player-facing L5 details.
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


def cp1_config(old):
    # N1 is a confirmed factual correction. Keep the other p1.1.3 fields intact.
    data = deepcopy(old)
    data["configVersion"] = "p1.1.4"
    loot = next(item for item in data["lootKinds"] if item["id"] == "L5")
    entries = [row for row in table_rows((SPEC / "TEXT_CHANGES.md").read_text(encoding="utf-8"))
               if row[0].partition(" ")[0] == "L5"]
    if len(entries) != 1 or len(entries[0]) != 5 or entries[0][1] != loot["details"]:
        raise ValueError("N1 must match the original L5 details and one reviewed editorial row")
    visible = entries[0][2].split("<br>")
    extra = entries[0][3].split("<br>")
    if len(visible) != 3 or len(extra) != 2 or any(not paragraph for paragraph in visible + extra):
        raise ValueError("N1 lacks a ranking, a tie rule, or the gilded-die exception")
    # All three existing screens consume one paragraph. Keep each reviewed sentence intact.
    loot["details"] = "。".join(visible + extra) + "。"
    return data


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
    return {"cards": cards, "menuOnly": catalog["C48"]}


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
    action.add_argument("--cp1-config-out", type=Path)
    action.add_argument("--check-n1", type=Path)
    args = parser.parse_args()
    old = baseline()
    if args.check_n1:
        actual = json.loads(args.check_n1.read_text(encoding="utf-8-sig"))
        reviewed = cp1_config(old)
        def l5_details(config):
            return [loot.get("details") for loot in config.get("lootKinds", []) if loot.get("id") == "L5"]
        if actual.get("configVersion") != reviewed["configVersion"] or l5_details(actual) != l5_details(reviewed):
            print("Candidate version or L5 details differ from the reviewed p1.1.4 N1 wording")
            return 1
        return 0
    if args.diff_rules is not None:
        differences = list(rule_diff(old, json.loads(args.diff_rules.read_text(encoding="utf-8-sig"))))
        for path in differences:
            print(".".join(map(str, path)))
        return int(bool(differences))
    if args.cp1_config_out:
        args.cp1_config_out.write_bytes(v113_config.render(cp1_config(old)).encode("utf-8"))
        return 0
    catalog = card_texts(old)
    if args.out:
        data = cp1_config(old)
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
