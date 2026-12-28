"""Local evidence contracts for V1.1.8: those of V1.1.7 (tools/v117_release_evidence.py) for a release that keeps its rules.

What differs: the names, the generator of the texts, and what the user approved. V1.1.8 had no page to look at before the work:
the user's request itself asked for the proposal and for carrying it out. approvals.json quotes that request and the list the
user is asked to play afterwards stays open in docs/STATE.md; nothing here says that the user has played the release.
"""
if __package__:
    from .release_again import again, finish
else:
    from release_again import again, finish

base = again(__package__, "v117_release_evidence", "v118_release_evidence_base")
base.RELEASE = "p1.1.8"
base.LINE = "v118"
base.AUDITS = (("v118_config.py", "--check"), ("v116_diamond_text.py", "--check"), ("v117_golden.py", "check"))
base.CP1_PAGE = "docs/specs/v118/DEV_PLAN.md"  # what was carried out on that request


def cp1_row(root):
    """The row of docs/STATE.md with the user's words: "V1.1.8 授权"."""
    authorization = "V" + base.RELEASE[1:] + " 授权"
    rows = [line.strip() for line in (root / base.CP1_STATE).read_text(encoding="utf-8-sig").splitlines()
            if line.startswith("|") and line.strip("| ").startswith(authorization)]
    if len(rows) != 1:
        raise ValueError(f"Expected one row {authorization} in {base.CP1_STATE}")
    return rows[0]


def verify_cp1(root, cp):
    """The request that authorised the work, in the user's words and with its date."""
    if cp.get("status") != "requested" or cp.get("authority") != "user":
        raise ValueError("V" + base.RELEASE[1:] + " needs the user's request on record")
    if cp["reviewPack"]["path"] != base.CP1_PAGE or not base.check_ref(root, cp["reviewPack"]).stat().st_size:
        raise ValueError("Missing the plan of V" + base.RELEASE[1:])
    decision, quote, row = cp["decision"], cp.get("quote"), cp1_row(root)
    if decision.get("path") != base.CP1_STATE or decision.get("row") != row:
        raise ValueError("The recorded request is not the row of " + base.CP1_STATE)
    if (not isinstance(quote, str) or not quote.strip() or "“" + quote + "”" not in row
            or base.date.fromisoformat(cp["at"]).isoformat() not in row or "用户" not in row):
        raise ValueError("The row does not carry the user's date and words")


base.cp1_row, base.verify_cp1 = cp1_row, verify_cp1
finish(base, __name__, __doc__)
