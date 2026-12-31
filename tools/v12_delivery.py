"""Bind real Unity evidence to a frozen p1.2.0 source commit; never invent test status (checks of tools/v117_delivery.py).

New rules (docs/specs/v12/RULES_DELTA.md), a new configuration, save structure 14 and golden files of their own.
"""
if __package__:
    from . import v12_player_texts as texts
    from . import v12_release_evidence as evidence
    from .release_again import again, finish
else:
    import v12_player_texts as texts
    import v12_release_evidence as evidence
    from release_again import again, finish

base = again(__package__, "v119_delivery", "v12_delivery_base", v119_player_texts=texts, v119_release_evidence=evidence)
base.ART_VERSION = "art1.2.0"
base.GOLDEN = base.DATA + "/GoldenScoresV12.json"
base.GOLDEN_FUNCTIONS = base.DATA + "/GoldenFunctionsV12.json"
finish(base, __name__, __doc__)
