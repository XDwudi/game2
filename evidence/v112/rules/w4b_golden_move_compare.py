"""W4b: prove that moving GoldenScoresV111.json out of the game data changed only path-recording fields.

    python evidence/v112/rules/w4b_golden_move_compare.py <before-revision> [<after-revision>]

Compares GoldenScoresV112.json and evidence/v112/rules/golden-provenance.json of the two revisions (the after side
defaults to the working tree). Every field of every case, function vector and unlock vector must be identical,
except the fields that record where the carried p1.1.1 inputs were read from: `cases[].source` and
`cases[].derivedFrom.file` of the carried inputs, the key of `casesBySource`, and in the provenance the input path
key, `carried_inputs.file`, `excluded_inputs[].file`, `cases_by_source` and the golden file's own hash. Input hashes
that changed for another reason (a rules text edited after the last `write`) are listed separately. Exits non-zero
if anything else differs.
"""
import hashlib
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
GOLDEN = "DicePrototype/Assets/Game/Data/GoldenScoresV112.json"
PROVENANCE = "evidence/v112/rules/golden-provenance.json"
OLD_FILE = "DicePrototype/Assets/Game/Data/GoldenScoresV111.json"
NEW_FILE = "tools/balance_sim/baseline/GoldenScoresV111.p1.1.1.json"
OLD_LABEL, NEW_LABEL = Path(OLD_FILE).name, Path(NEW_FILE).name


def git_bytes(rev, path):
    git = sys.argv[3] if len(sys.argv) > 3 else "git"
    return subprocess.run([git, "-C", str(ROOT), "show", f"{rev}:{path}"], capture_output=True, check=True).stdout


def read(rev, path):
    raw = (ROOT / path).read_bytes() if rev is None else git_bytes(rev, path)
    return json.loads(raw.decode("utf-8-sig")), hashlib.sha256(raw).hexdigest()


def canon(value):
    return json.dumps(value, ensure_ascii=False, sort_keys=True, separators=(",", ":"))


def main():
    before_rev = sys.argv[1]
    after_rev = sys.argv[2] if len(sys.argv) > 2 and sys.argv[2] != "-" else None
    (gb, gb_sha), (ga, ga_sha) = read(before_rev, GOLDEN), read(after_rev, GOLDEN)
    (pb, _), (pa, _) = read(before_rev, PROVENANCE), read(after_rev, PROVENANCE)
    problems, path_fields, other_hashes = [], {}, []

    def path_change(kind):
        path_fields[kind] = path_fields.get(kind, 0) + 1

    # ---- the golden file: header ----
    for key in sorted(set(gb) | set(ga)):
        if key in ("cases", "functions", "unlock"):
            continue
        b, a = gb.get(key), ga.get(key)
        if key == "casesBySource":
            if {(NEW_LABEL if k == OLD_LABEL else k): v for k, v in b.items()} != a:
                problems.append("casesBySource differs beyond the label")
            else:
                path_change("header casesBySource key")
        elif key == "inputSha256":
            if set(b) != set(a):
                problems.append("inputSha256 names other files")
            for name in sorted(b):
                if b[name] != a[name]:
                    other_hashes.append(f"header inputSha256[{name}]: {b[name][:16]}... -> {a[name][:16]}...")
        elif canon(b) != canon(a):
            problems.append(f"header field {key} differs")

    # ---- cases: every field except the two path-recording ones ----
    cb, ca = gb["cases"], ga["cases"]
    if [c["id"] for c in cb] != [c["id"] for c in ca]:
        problems.append("case ids or their order differ")
    expected_values = 0
    for b, a in zip(cb, ca):
        b, a = json.loads(canon(b)), json.loads(canon(a))
        if "derivedFrom" in b:
            if b["source"] == OLD_LABEL and a["source"] == NEW_LABEL:
                path_change("cases[].source")
                b["source"] = a["source"]
            if b["derivedFrom"]["file"] == OLD_FILE and a["derivedFrom"]["file"] == NEW_FILE:
                path_change("cases[].derivedFrom.file")
                b["derivedFrom"]["file"] = a["derivedFrom"]["file"]
        for key in sorted(set(b) | set(a)):
            if canon(b.get(key)) != canon(a.get(key)):
                problems.append(f"{a['id']}: {key} differs")
        expected_values += 1 if canon(b["expected"]) == canon(a["expected"]) else 0
    for part in ("functions", "unlock"):
        if canon(gb[part]) != canon(ga[part]):
            problems.append(f"{part} differ")

    # ---- provenance ----
    for key in sorted(set(pb) | set(pa)):
        b, a = pb.get(key), pa.get(key)
        if key == "input_sha256":
            renamed = {(NEW_FILE if k == OLD_FILE else k): v for k, v in b.items()}
            if set(renamed) != set(a):
                problems.append("provenance input_sha256 names other files")
            if OLD_FILE in b:
                path_change("provenance input_sha256 key")
            for name in sorted(renamed):
                if renamed[name] != a.get(name):
                    other_hashes.append(f"provenance input_sha256[{name}]: {renamed[name][:16]}... -> {a.get(name, '')[:16]}...")
        elif key == "golden_sha256":
            if b != gb_sha or a != ga_sha:
                problems.append("golden_sha256 does not match the golden file of its revision")
            path_change("provenance golden_sha256 (follows the file)")
        elif key == "carried_inputs":
            if dict(b, file=NEW_FILE) != a:
                problems.append("carried_inputs differs beyond its file")
            path_change("provenance carried_inputs.file")
        elif key == "excluded_inputs":
            if [dict(e, file=NEW_FILE) for e in b] != a:
                problems.append("excluded_inputs differ beyond their file")
            path_change("provenance excluded_inputs[].file")
        elif key == "cases_by_source":
            if {(NEW_LABEL if k == OLD_LABEL else k): v for k, v in b.items()} != a:
                problems.append("cases_by_source differs beyond the label")
            path_change("provenance cases_by_source key")
        elif canon(b) != canon(a):
            problems.append(f"provenance field {key} differs")

    print(f"cases {len(ca)}; expected blocks identical {expected_values}; functions {sum(len(v) for v in ga['functions'].values())} "
          f"and unlock {len(ga['unlock'])} identical: {canon(gb['functions']) == canon(ga['functions']) and canon(gb['unlock']) == canon(ga['unlock'])}")
    print("path-recording fields that changed:")
    for kind, count in path_fields.items():
        print(f"  {kind}: {count}")
    print("input hashes that changed for another reason:" + ("" if other_hashes else " none"))
    for line in other_hashes:
        print("  " + line)
    print("other differences:" + ("" if problems else " none"))
    for line in problems[:50]:
        print("  " + line)
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
