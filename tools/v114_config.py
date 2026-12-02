"""Build the approved p1.1.4 configuration and tooltip catalog from the editorial tables.

--cp1-config-out PATH writes the p1.1.4 CP1 configuration (N1 text only).
--check-n1 PATH checks the candidate's version and its player-facing L5 details.
--sample-out PATH reproduces the twelve-card CP1 fixture. --catalog-out PATH
writes all 150 card copy records. --out PATH writes the production configuration.
--diff-rules [PATH] prints each changed non-text path and
returns failure if a gameplay field differs from the shipped p1.1.3 baseline.
Without arguments, check both production files for byte-for-byte reproducibility.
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


def cp1_config(old, editorial=None):
    # N1 is a confirmed factual correction. Keep the other p1.1.3 fields intact.
    data = deepcopy(old)
    data["configVersion"] = "p1.1.4"
    loot = next(item for item in data["lootKinds"] if item["id"] == "L5")
    if editorial is None:
        editorial = (SPEC / "TEXT_CHANGES.md").read_text(encoding="utf-8")
    entries = [row for row in table_rows(editorial)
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


def card_texts(cfg, annex=None):
    catalog = {}
    originals = {card["id"]: card for card in cfg["controllers"]}
    if annex is None:
        annex = (SPEC / "CARD_FACE_TEXT.md").read_text(encoding="utf-8")
    for fields in table_rows(annex):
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


def full_text(cfg, editorial=None, annex=None):
    """Each field update is anchored to its reviewed p1.1.3 value and unique ID."""
    if editorial is None:
        editorial = (SPEC / "TEXT_CHANGES.md").read_text(encoding="utf-8")
    data = cp1_config(cfg, editorial)
    faces = card_texts(cfg, annex)
    source = {entry["id"]: entry for group in CONTENT_GROUPS for entry in cfg[group]}
    entries = {entry["id"]: entry for group in CONTENT_GROUPS for entry in data[group]}
    notes, intros = {}, {}
    applied = set()
    table = None
    for row in table_rows(editorial):
        cid = row[0].split()[0]
        if cid not in entries:
            if row[0] != "---":
                table = {"原文（details）": "details", "原应对提示（hint）": "hint",
                         "原文（shortText）": "shortText", "原文（description）": "description",
                         "基线首句（shortText）": "intro", "附录 A 原短句": "faceText",
                         "旧入口现文（description）": "legacy"}.get(row[1])
            continue
        if table is None:
            continue
        old = (entries[cid]["description"] if table == "legacy" else faces[cid]["faceText"] if table == "faceText"
               else source[cid]["shortText" if table == "intro" else table])
        if row[1] != old or (cid, table) in applied or not row[-1]:
            raise ValueError(f"{cid}.{table}: original text, uniqueness or reason differs from review")
        applied.add((cid, table))
        if table == "details":
            visible = row[2].split("<br>")
            more = [] if row[3] == "—" else row[3].split("<br>")
            if not 1 <= len(visible) <= 3 or any(not 0 < len(t) <= 28 for t in visible + more):
                raise ValueError(f"{cid}: invalid tooltip rules")
            notes[cid] = (visible, more)
            # L5 is a single paragraph shared by three screens since CP1.
            if cid != "L5":
                entries[cid][table] = "；".join(visible + more)
        elif table == "intro":
            intros[cid] = row[2]
        elif table == "faceText":
            faces[cid]["faceText"] = row[2]
        elif table == "legacy":
            entries[cid]["description"] = row[2]
        else:
            entries[cid][table] = row[2]
    if set(notes) != {cid for cid, e in source.items() if e["details"]}:
        raise ValueError("detail table does not cover exactly the nonempty source details")
    if {cid for cid, field in applied if field == "hint"} != {e["id"] for e in cfg["bossModifiers"]}:
        raise ValueError("incomplete boss hints")
    records = []
    for card in data["controllers"]:
        cid = card["id"]
        face = faces[cid]
        if not 0 < len(face["faceText"]) <= 16:
            raise ValueError(f"{cid}: invalid approved card face")
        card.update(faceValue=face["faceValue"], faceText=face["faceText"])
        tip, more = notes.get(cid, ([], []))
        records.append(dict(face, effect=intros.get(cid, card["shortText"]), tips=tip, more=more))
    return data, {"cards": records, "menuOnly": faces["C48"]}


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
    action.add_argument("--catalog-out", type=Path)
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
    if args.sample_out:
        args.sample_out.write_bytes(v113_config.render(sample(old, catalog)).encode("utf-8"))
        return 0
    config, catalog = full_text(old)
    for output, data, target in [(args.out, config, CONFIG), (args.catalog_out, catalog, SAMPLE)]:
        encoded = v113_config.render(data).encode("utf-8")
        if output:
            output.write_bytes(encoded)
        elif not (args.out or args.catalog_out) and (not target.exists() or target.read_bytes() != encoded):
            print(f"Generated file differs: {target}")
            return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
