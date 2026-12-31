"""Local evidence contracts for V1.2: those of V1.1.9 (tools/v119_release_evidence.py) for new rules, a new configuration and a
new save structure.

The user approved the work with the words the row "V1.2.0 授权" of docs/STATE.md quotes; docs/specs/v12/DEV_PLAN.md is what was
carried out on them. The playtest afterwards is the user's and stays open there.
"""
if __package__:
    from .release_again import again, finish
else:
    from release_again import again, finish

base = again(__package__, "v119_release_evidence", "v12_release_evidence_base")
base.VERSION = "p1.2.0"
base.RELEASE = "p1.2.0"
base.LINE = "v12"
base.SAVE_SCHEMA = 14
base.AUDITS = (("v12_config.py", "--check"), ("v116_diamond_text.py", "--check"), ("v12_golden.py", "check"))
base.GOLDEN_SCHEMAS = ("v12-golden-1", "v12-functions-1")
base.GOLDEN_MINIMUM = (594, 121)
base.CP1_PAGE = "docs/specs/v12/DEV_PLAN.md"
finish(base, __name__, __doc__)
