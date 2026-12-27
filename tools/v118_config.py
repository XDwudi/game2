"""Build the V1.1.8 configuration and card-copy catalog (docs/specs/v118/TEXT_GUIDE.md).

Input:  the p1.1.7 configuration and catalog as tools/v117_config.py reproduces them (checked against the SHA-256 of the
        files that shipped in p1.1.7-rc.1 below) and the text table of tools/v118_text.py.
Output: P0Config.json and CardText114.json. They are never edited by hand.

V1.1.8 changes texts only: configVersion stays p1.1.7 and the save structure 13, so a run begun in V1.1.7 goes on. Every
build fails if anything but the player texts differs from p1.1.7.

    python tools/v118_config.py --out X [--catalog-out Y]   # write a candidate configuration (and catalog)
    python tools/v118_config.py --activate                  # write the game files
    python tools/v118_config.py --check                     # fail if the game files differ from this script
"""
import argparse
import hashlib
from copy import deepcopy
from pathlib import Path

import v113_config
import v117_config
import v118_text

ROOT = Path(__file__).resolve().parents[1]
CONFIG = v117_config.CONFIG
CATALOG = v117_config.CATALOG
# The two files of the p1.1.7-rc.1 release (BuildIdentity.json of that build has the configuration's).
BASE_SHA = "1e5a2c9693a3e3bbe3ca81853de1ceca1cde788ac3b5cbbb1c5baea22225b809"
BASE_CATALOG_SHA = "3085467b1c0118cd25d606079888e5011f8aee621c88db06755368f8d100b890"
TEXT_FIELDS = {"shortText", "details", "description", "hint", "faceValue", "faceText", "effect", "tips", "more"}


def sha(data):
    return hashlib.sha256(v113_config.render(data).encode("utf-8")).hexdigest()


def baseline():
    cfg, catalog = v117_config.build()
    for data, expected, what in ((cfg, BASE_SHA, "configuration"), (catalog, BASE_CATALOG_SHA, "catalog")):
        if sha(data) != expected:
            raise ValueError(f"p1.1.7 generator no longer matches the shipped {what}")
    return cfg, catalog


def without_text(value):
    """The data with every player text blanked; what is left must equal p1.1.7."""
    if isinstance(value, dict):
        return {k: None if k in TEXT_FIELDS else without_text(v) for k, v in value.items()}
    if isinstance(value, list):
        return [without_text(v) for v in value]
    return value


def build():
    cfg, old_catalog = baseline()
    data, catalog = deepcopy(cfg), deepcopy(old_catalog)
    v118_text.apply(data, catalog)
    for old, new, what in ((cfg, data, "configuration"), (old_catalog, catalog, "catalog")):
        if without_text(old) != without_text(new):
            raise ValueError(f"the {what} differs from p1.1.7 in more than its texts")
    return data, catalog


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", type=Path)
    parser.add_argument("--catalog-out", type=Path)
    parser.add_argument("--activate", action="store_true")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    data, catalog = build()
    pairs = [(CONFIG, v113_config.render(data)), (CATALOG, v113_config.render(catalog))]
    if args.check:
        bad = [str(p) for p, text in pairs if not p.exists() or p.read_bytes() != text.encode("utf-8")]
        print("\n".join("DIFFERS: " + b for b in bad) or "configuration and catalog match the generator")
        return int(bool(bad))
    if args.activate:
        for path, text in pairs:
            path.write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote {data['configVersion']} (V1.1.8 texts), configuration sha256 {sha(data)}")
        return 0
    if not args.out:
        parser.error("give --out (candidate), --check or --activate")
    args.out.write_text(pairs[0][1], encoding="utf-8", newline="\n")
    if args.catalog_out:
        args.catalog_out.write_text(pairs[1][1], encoding="utf-8", newline="\n")
    print(f"wrote candidate to {args.out}, sha256 {sha(data)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
