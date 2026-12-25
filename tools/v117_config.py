"""Build the V1.1.7 configuration and card-copy catalog (docs/specs/v117/DEV_PLAN.md).

Input:  the p1.1.6 configuration and catalog as tools/v116_config.py reproduces them (checked against the SHA-256 of the
        files that shipped in p1.1.6-rc.1 below) and the text table of tools/v117_text.py.
Output: P0Config.json and CardText114.json. They are never edited by hand.

    python tools/v117_config.py --out X [--catalog-out Y]   # write a candidate configuration (and catalog)
    python tools/v117_config.py --diff-rules                # every non-text path that differs from p1.1.6
    python tools/v117_config.py --activate                  # write the game files
    python tools/v117_config.py --check                     # fail if the game files differ from this script

Package S1 changes text only: configVersion and saveSchemaVersion stay p1.1.6 / 12. The rules package raises them and puts
its changes in apply_rules (below).
"""
import argparse
import hashlib
import json
from copy import deepcopy
from pathlib import Path

import v113_config
import v114_config
import v115_config
import v116_config
import v117_text

ROOT = Path(__file__).resolve().parents[1]
CONFIG = v116_config.CONFIG
CATALOG = v116_config.CATALOG
# The two files of the p1.1.6-rc.1 release (evidence/v116/delivery/github-release-p1.1.6-rc.1.json has the configuration's).
BASE_SHA = "c964283a0d4e4fa79f1396bf35549d92f6c3affc796a756d5c2109d2f5971f76"
BASE_CATALOG_SHA = "53034832060e354a0a9999851a920eb172b3a58d65395be5fde3246949e524ad"


def baseline():
    cfg, catalog = v116_config.build()
    for data, sha, what in ((cfg, BASE_SHA, "configuration"), (catalog, BASE_CATALOG_SHA, "catalog")):
        if hashlib.sha256(v113_config.render(data).encode("utf-8")).hexdigest() != sha:
            raise ValueError(f"p1.1.6 generator no longer matches the shipped {what}")
    return cfg, catalog


def apply_rules(data, catalog):
    """The rules changes of this version. None yet: the rules package writes tools/v117_rules.py and calls it here,
    together with the new configVersion and saveSchemaVersion."""


def build():
    cfg, old_catalog = baseline()
    data, catalog = deepcopy(cfg), deepcopy(old_catalog)
    apply_rules(data, catalog)
    v117_text.apply(data, catalog)
    return data, catalog


def rule_changes(old, data):
    """rule_diff leaves configVersion out; here a version change counts, so an empty result means text only."""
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
    old, _ = baseline()
    data, catalog = build()
    config_text, catalog_text = v113_config.render(data), v113_config.render(catalog)
    if args.diff_rules:
        count = 0
        for path, a, b in rule_changes(old, data):
            show = lambda v: "（无）" if v is v114_config.MISSING else json.dumps(v, ensure_ascii=False)
            print(f"{v115_config.label(data if b is not v114_config.MISSING else old, path)}: {show(a)} -> {show(b)}")
            count += 1
        print(f"{count} non-text differences from p1.1.6")
        return 0
    pairs = [(CONFIG, config_text), (CATALOG, catalog_text)]
    if args.check:
        bad = [str(p) for p, text in pairs if not p.exists() or p.read_bytes() != text.encode("utf-8")]
        print("\n".join("DIFFERS: " + b for b in bad) or "configuration and catalog match the generator")
        return int(bool(bad))
    if args.activate:
        for path, text in pairs:
            path.write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote {data['configVersion']} ({len(config_text.encode('utf-8'))} bytes)")
        return 0
    if not args.out:
        parser.error("give --out (candidate), --diff-rules, --check or --activate")
    args.out.write_text(config_text, encoding="utf-8", newline="\n")
    if args.catalog_out:
        args.catalog_out.write_text(catalog_text, encoding="utf-8", newline="\n")
    print(f"wrote candidate {data['configVersion']} to {args.out} ({len(config_text.encode('utf-8'))} bytes, sha256 {hashlib.sha256(config_text.encode('utf-8')).hexdigest()})")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
