"""V1.1.7 A2-1: compares two folders of the six-sided walk pixel for pixel.

    python evidence/v117/ui/a2/a2_compare.py <before-folder> <after-folder> [--json out.json]

Prints, per picture that differs, the number of differing pixels, the largest channel difference and the box they lie in.
Exit code 0 only when both folders hold the same picture names and every picture is identical.
"""
import argparse
import json
import pathlib
import sys

import numpy as np
from PIL import Image


def load(path):
    with Image.open(path) as image:
        return np.asarray(image.convert("RGBA"), dtype=np.int16)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("before", type=pathlib.Path)
    parser.add_argument("after", type=pathlib.Path)
    parser.add_argument("--json", type=pathlib.Path)
    args = parser.parse_args()
    a = {p.name for p in args.before.glob("*.png")}
    b = {p.name for p in args.after.glob("*.png")}
    if not a or not b:
        print("No pictures found: nothing was compared.")
        return 2
    rows, missing = [], sorted(a ^ b)
    for name in sorted(a & b):
        x, y = load(args.before / name), load(args.after / name)
        if x.shape != y.shape:
            rows.append({"name": name, "error": f"{x.shape} != {y.shape}"})
            continue
        diff = np.abs(x - y).max(axis=2)
        count = int(np.count_nonzero(diff))
        row = {"name": name, "pixels": count, "max": int(diff.max())}
        if count:
            ys, xs = np.nonzero(diff)
            row["box"] = [int(xs.min()), int(ys.min()), int(xs.max()) + 1, int(ys.max()) + 1]
        rows.append(row)
    differing = [r for r in rows if r.get("error") or r.get("pixels")]
    for r in differing:
        print(json.dumps(r))
    print(f"compared {len(rows)} pictures, identical {len(rows) - len(differing)}, "
          f"differing {len(differing)}, missing on one side {len(missing)}")
    for name in missing:
        print("missing:", name)
    if args.json:
        args.json.write_text(json.dumps({"before": args.before.name, "after": args.after.name, "missing": missing,
                                         "rows": rows}, indent=1), encoding="utf-8")
    return 0 if not differing and not missing else 1


if __name__ == "__main__":
    sys.exit(main())
