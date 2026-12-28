"""Local evidence contracts for V1.1.9: those of V1.1.8 (tools/v118_release_evidence.py) with the names of this release.

The rules, the configuration and its texts are those of p1.1.8; the user's request itself is the authorisation.
"""
if __package__:
    from .release_again import again, finish
else:
    from release_again import again, finish

base = again(__package__, "v118_release_evidence", "v119_release_evidence_base")
base.RELEASE = "p1.1.9"
base.LINE = "v119"
base.CP1_PAGE = "docs/specs/v119/DEV_PLAN.md"
finish(base, __name__, __doc__)
