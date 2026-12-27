"""Bind real Unity evidence to a frozen p1.1.8 source commit; never invent test status (checks of tools/v117_delivery.py).

The rules, the configuration version, the save structure and the golden files are those of p1.1.7; the texts, the pictures and
the handling are new.
"""
if __package__:
    from . import v118_player_texts as texts
    from . import v118_release_evidence as evidence
    from .release_again import again, finish
else:
    import v118_player_texts as texts
    import v118_release_evidence as evidence
    from release_again import again, finish

base = again(__package__, "v117_delivery", "v118_delivery_base", v117_player_texts=texts, v117_release_evidence=evidence)
base.ART_VERSION = "art1.1.8"
finish(base, __name__, __doc__)
