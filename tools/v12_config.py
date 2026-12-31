"""Build the V1.2 configuration and card-copy catalog (docs/specs/v12/RULES_DELTA.md).

Input:  the V1.1.9 configuration and catalog as tools/v118_config.py reproduces them (checked against the SHA-256 of the
        files that shipped in p1.1.9-rc.1 below), the rules of tools/v12_rules.py and the texts of tools/v12_text.py.
Output: P0Config.json and CardText114.json. They are never edited by hand.

Every build fails if a card outside the plan's list of 23 changes in any way (acceptance A6).

    python tools/v12_config.py --out X [--catalog-out Y]   # write a candidate configuration (and catalog)
    python tools/v12_config.py --diff-rules                # every non-text path that differs from p1.1.7
    python tools/v12_config.py --activate                  # write the game files
    python tools/v12_config.py --check                     # fail if the game files differ from this script
"""
import argparse
import json
from copy import deepcopy
from pathlib import Path

import v113_config
import v114_config
import v115_config
import v118_config
import v12_rules
import v12_text

CONFIG, CATALOG = v118_config.CONFIG, v118_config.CATALOG
sha = v118_config.sha
# The two files of the p1.1.9-rc.1 release.
BASE_SHA = "7d70dbe298dc0f074baf272243b5b3cac21b06643cc57420da4a712709b01952"
BASE_CATALOG_SHA = "76a4b229effb66ebfa47e466301a8c4b9472f206f62cd21a1025accbd0f6af9b"
ARCHETYPE_CARDS = ("C142", "C69", "C146", "C57")
LINK_CARDS = ("C108", "C70", "C50", "C76", "C06", "C27", "C49", "C153", "C102", "C91", "C104", "C46", "C137", "C135", "C161", "C19", "C105", "C63", "C148")
CHANGED_CARDS = ARCHETYPE_CARDS + LINK_CARDS
CHANGED_ROOTS = {"configVersion", "saveSchemaVersion", "startingSets", "controllers"}


def baseline():
    cfg, catalog = v118_config.build()
    for data, expected, what in ((cfg, BASE_SHA, "configuration"), (catalog, BASE_CATALOG_SHA, "catalog")):
        if sha(data) != expected:
            raise ValueError(f"p1.1.7 generator no longer matches the shipped {what}")
    return cfg, catalog


def check_scope(old, new, old_catalog, new_catalog):
    if list(old) != list(new) or any(old[k] != new[k] for k in old if k not in CHANGED_ROOTS):
        raise ValueError("something outside the version, the sets and the cards changed")
    for rows, more in ((old["controllers"], new["controllers"]), (old_catalog["cards"], new_catalog["cards"])):
        changed = [a["id"] for a, b in zip(rows, more) if a != b]
        if [a["id"] for a in rows] != [b["id"] for b in more] or set(changed) != set(CHANGED_CARDS):
            raise ValueError(f"changed cards differ from the plan: {sorted(set(changed) ^ set(CHANGED_CARDS))}")
    fixed = ("id", "displayName", "buyPrice", "baseSellPrice", "salePriceMode", "rarity", "offerWeight", "trigger", "scoreEnchantEligible", "isCultivation")
    for a, b in zip(old["controllers"], new["controllers"]):
        if any(a[k] != b[k] for k in fixed):
            raise ValueError(f"{a['id']}: only parameters and texts may change")
    if {k: v for k, v in old_catalog.items() if k != "cards"} != {k: v for k, v in new_catalog.items() if k != "cards"}:
        raise ValueError("the catalog changed outside its cards")


def build():
    cfg, old_catalog = baseline()
    data, catalog = deepcopy(cfg), deepcopy(old_catalog)
    v12_rules.apply(data)
    if v12_text.apply(data, catalog) != set(CHANGED_CARDS):
        raise ValueError("the text table does not hold exactly the changed cards")
    check_scope(cfg, data, old_catalog, catalog)
    return data, catalog


def rule_changes(old, data):
    if old["configVersion"] != data["configVersion"]:
        yield ("configVersion",), old["configVersion"], data["configVersion"]
    yield from v115_config.rule_diff(old, data)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", type=Path)
    parser.add_argument("--catalog-out", type=Path)
    parser.add_argument("--diff-rules", action="store_true")
    parser.add_argument("--activate", action="store_true")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    data, catalog = build()
    if args.diff_rules:
        old, count = baseline()[0], 0
        for path, a, b in rule_changes(old, data):
            show = lambda v: "（无）" if v is v114_config.MISSING else json.dumps(v, ensure_ascii=False)
            print(f"{v115_config.label(data if b is not v114_config.MISSING else old, path)}: {show(a)} -> {show(b)}")
            count += 1
        print(f"{count} non-text differences from p1.1.7")
        return 0
    pairs = [(CONFIG, v113_config.render(data)), (CATALOG, v113_config.render(catalog))]
    if args.check:
        bad = [str(p) for p, text in pairs if not p.exists() or p.read_bytes() != text.encode("utf-8")]
        print("\n".join("DIFFERS: " + b for b in bad) or "configuration and catalog match the generator")
        return int(bool(bad))
    if args.activate:
        for path, text in pairs:
            path.write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote {data['configVersion']}, configuration sha256 {sha(data)}")
        return 0
    if not args.out:
        parser.error("give --out (candidate), --diff-rules, --check or --activate")
    args.out.write_text(pairs[0][1], encoding="utf-8", newline="\n")
    if args.catalog_out:
        args.catalog_out.write_text(pairs[1][1], encoding="utf-8", newline="\n")
    print(f"wrote candidate {data['configVersion']} to {args.out}, sha256 {sha(data)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
