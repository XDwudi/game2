"""Local evidence contracts for V1.1.7. All file references are repository-relative.

The checks that do not name a version (hosts, resolution matrices, hash references) are those of V1.1.6 and are imported.
"""
import hashlib
import json
import os
import re
import subprocess
import sys
from datetime import date

if __package__:
    from .v116_release_evidence import (HOST_PROJECTS, check_ref, clean_head, digest, host_count, indexed_theme_reports,
                                        inside, load, ref, run_hosts, verify_hosts, verify_matrix, verify_theme_matrices)
else:
    from v116_release_evidence import (HOST_PROJECTS, check_ref, clean_head, digest, host_count, indexed_theme_reports,
                                       inside, load, ref, run_hosts, verify_hosts, verify_matrix, verify_theme_matrices)

__all__ = ("HOST_PROJECTS", "check_ref", "clean_head", "digest", "host_count", "indexed_theme_reports", "inside", "load",
           "ref", "run_hosts", "verify_hosts", "verify_matrix", "verify_theme_matrices")

VERSION = "p1.1.7"  # of the rules, the configuration and the golden files
RELEASE = VERSION    # of the player package; a later release may keep these rules (tools/v118_release_evidence.py)
LINE = "v117"        # the folder of this release in evidence/, Builds/ and docs/specs/
SAVE_SCHEMA = 13
# RULES_DELTA v117 section 4: the sets in the order of the configuration, each with the card of its trait. The card slots are
# calibrated values and are deliberately not repeated here.
SET_TRAITS = {"std": "", "red": "C25", "elite": "C103", "ladder": "C83", "pairs": "C86", "gold": "C89", "oct": "C81"}
DIE_KINDS = {"d6": 6, "d8": 8}
AUDITS = (("v117_config.py", "--check"), ("v116_diamond_text.py", "--check"), ("v117_golden.py", "check"))
GOLDEN_SCHEMAS = ("v117-golden-1", "v117-functions-1")
GOLDEN_MINIMUM = (522, 119)  # cases of the score file and of the function file


def die_kind(faces):
    """The kind of a starting die (written as its list of faces) is the number of its faces (RULES_DELTA v117 2.1)."""
    for kind, count in DIE_KINDS.items():
        if len(faces) == count:
            return kind
    raise ValueError(f"Unknown kind of die with {len(faces)} faces")


def check_content(root, config_path, golden_path, functions_path):
    cfg = load(root / config_path)
    if (cfg.get("configVersion") != VERSION or type(cfg.get("saveSchemaVersion")) is not int
            or cfg["saveSchemaVersion"] != SAVE_SCHEMA or len(cfg.get("controllers", [])) != 153
            or any(not all(isinstance(c.get(key), str) for key in ("faceValue", "faceText")) for c in cfg["controllers"])):
        raise ValueError(f"V{VERSION[1:]} requires all 153 card text records and save schema {SAVE_SCHEMA}")
    if ({s["id"]: s.get("traitControllerId") or "" for s in cfg["startingSets"]} != SET_TRAITS
            or [s["id"] for s in cfg["startingSets"]] != list(SET_TRAITS)
            or {k["id"]: k["faceCount"] for k in cfg["dieKinds"]} != DIE_KINDS
            or [l["id"] for l in cfg["lootKinds"]] != [f"L{i}" for i in range(1, 8)]
            or cfg["endless"]["growth100"] != 400 or cfg["endless"]["growthStep100"] != 100
            or len(set(cfg["shop"]["uniqueControllerIds"])) != 29):
        raise ValueError("Expected seven starting sets with their traits, two kinds of dice, seven loot kinds, x4 endless and 29 unique cards")
    if {die_kind(d) for d in cfg["startingSets"][-1]["dice"]} != {"d8"}:
        raise ValueError("The eight-sided set must start with eight-sided dice")
    golden, functions = load(root / golden_path), load(root / functions_path)
    if (golden.get("schema") != GOLDEN_SCHEMAS[0] or golden.get("configVersion") != VERSION
            or golden.get("caseCount") != len(golden.get("cases", [])) or golden["caseCount"] < GOLDEN_MINIMUM[0]
            or functions.get("schema") != GOLDEN_SCHEMAS[1] or functions.get("configVersion") != VERSION
            or functions.get("counts") != {k: len(v) for k, v in functions.get("functions", {}).items()}
            or sum(functions["counts"].values()) < GOLDEN_MINIMUM[1]):
        raise ValueError(f"Expected both V{VERSION[1:]} golden files (scores and functions)")
    # The golden check also computes the 3,175 cases of V1.1.6 again, which stay in use.
    for script, mode in AUDITS:
        result = subprocess.run([sys.executable, str(root / "tools" / script), mode], cwd=root,
                                capture_output=True, text=True, encoding="utf-8",
                                env={**os.environ, "PYTHONIOENCODING": "utf-8"})
        if result.returncode:
            raise ValueError(f"{script} audit failed: " + (result.stdout + result.stderr)[-1200:])


# The page the user looked at for CP1 and the commit that carries it. What the user decided is not repeated here: it is read
# from the CP1 row of docs/STATE.md, which approvals.json quotes.
CP1_SOURCE = "a64a3aae1290b0d024c7dea833fd2f04352b6d4b"
CP1_PAGE = "evidence/v117/cp1/CP1.html"
CP1_STATE = "docs/STATE.md"


def cp1_page_digest(root):
    page = subprocess.check_output(["git", "cat-file", "blob", CP1_SOURCE + ":" + CP1_PAGE], cwd=root)
    return hashlib.sha256(page).hexdigest()


def cp1_row(root):
    rows = [line.strip() for line in (root / CP1_STATE).read_text(encoding="utf-8-sig").splitlines()
            if re.match(r"\|\s*CP1\s*\|", line) and CP1_PAGE in line]
    if len(rows) != 1:
        raise ValueError("Expected one CP1 row with its page in " + CP1_STATE)
    return rows[0]


def verify_cp1(root, cp):
    if cp.get("status") != "approved" or cp.get("authority") != "user":
        raise ValueError("CP1 needs the user's recorded approval")
    if cp["reviewPack"]["path"] != CP1_PAGE or not check_ref(root, cp["reviewPack"]).stat().st_size:
        raise ValueError("Missing CP1 page")
    if cp["reviewPack"]["sha256"] != cp1_page_digest(root):
        raise ValueError("The CP1 page differs from the one the user looked at")
    decision, quote = cp["decision"], cp.get("quote")
    row = cp1_row(root)
    if decision.get("path") != CP1_STATE or decision.get("row") != row:
        raise ValueError("The recorded CP1 decision is not the CP1 row of " + CP1_STATE)
    if (not isinstance(quote, str) or not quote.strip() or "“" + quote + "”" not in row
            or date.fromisoformat(cp["at"]).isoformat() not in row or "用户" not in row):
        raise ValueError("The CP1 row does not carry the user's date and words")


# The report itself has to name the commit it is about and to give both verdicts, each on a line of its own and nothing else
# on that line: "冻结提交：<40 digits>", "规格符合性：通过", "制作质量：通过". List marks, emphasis, back quotes and a full stop
# are allowed. What stands in a code block, a quotation or a comment is not a statement. A report on an earlier commit, or
# one that says anywhere that one of the two did not pass, cannot be signed off.
VERDICTS = ("规格符合性", "制作质量")
REFUSED = re.compile("有缺陷|未完成|未通过|不通过|没有通过|没通过")


def review_lines(text):
    text = re.sub(r"<!--.*?(?:-->|\Z)", "", text, flags=re.S)
    text = re.sub(r"^[ \t]*(```|~~~).*?(?:^[ \t]*\1[^\n]*$|\Z)", "", text, flags=re.S | re.M)
    for line in text.splitlines():
        if not line.lstrip().startswith(">"):
            yield re.sub(r"[*_`]", "", re.sub(r"^\s*(?:[-*+]\s+|\d+[.)、]\s*)?", "", line)).strip().rstrip("。").strip()


def review_problems(text, commit):
    lines = list(review_lines(text))

    def stated(name):
        found = [re.fullmatch(name + r"\s*[：:]\s*(\S.*)", line) for line in lines]
        return [m[1] for m in found if m]

    problems = []
    if {c.lower() for c in stated("冻结提交")} != {commit}:
        problems.append("it does not name the frozen commit " + commit)
    for name in VERDICTS:
        found = stated(name)
        if set(found) != {"通过"}:
            problems.append(name + " is " + ("not stated" if not found else "、".join(found)))
        elif any(name in line and REFUSED.search(line) for line in lines):
            problems.append("another line says that " + name + " did not pass")
    return problems


def approvals(root, path, gate, review):
    data = load(path)
    cp, final = data["cp1"], data["independentReview"]
    if data.get("version") != RELEASE:
        raise ValueError("Wrong release version for approvals")
    verify_cp1(root, cp)
    reviewer = final.get("reviewer")
    implementers = final.get("implementers")
    if (not isinstance(reviewer, str) or not reviewer.strip() or not isinstance(implementers, list) or not implementers
            or any(not isinstance(p, str) or not p.strip() for p in implementers)
            or reviewer.strip().casefold() in {p.strip().casefold() for p in implementers}
            or final.get("independent") is not True or final.get("readOnly") is not True
            or final.get("sourceCommit") != gate["sourceCommit"]
            or final.get("specification") != "passed" or final.get("productionQuality") != "passed"
            or final.get("report") != ref(root, review) or not review.stat().st_size):
        raise ValueError("Independent read-only review must pass both verdicts on the frozen commit")
    problems = review_problems(review.read_text(encoding="utf-8-sig"), gate["sourceCommit"])
    if problems:
        raise ValueError("The review report does not cover this release: " + "; ".join(problems))
    return ref(root, path)


def approvals_template(root, gate, review):
    """What the coordinator completes for approvals.json: the references are filled in, every verdict is left open, and so is
    the commit the reviewer looked at, which is copied from the report."""
    row = cp1_row(root)
    return {"version": RELEASE,
            "cp1": {"status": "", "authority": "", "at": "", "quote": "",
                    "decision": {"path": CP1_STATE, "row": row}, "reviewPack": ref(root, root / CP1_PAGE)},
            "independentReview": {"reviewer": "", "implementers": [], "independent": None, "readOnly": None,
                                  "sourceCommit": "", "specification": "", "productionQuality": "",
                                  "report": ref(root, review)}}


def write_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
