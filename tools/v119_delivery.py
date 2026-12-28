"""Bind real Unity evidence to a frozen p1.1.9 source commit; never invent test status (checks of tools/v117_delivery.py).

The rules, the configuration and the save structure are those of p1.1.8; the pages, the pictures and the speed are new.
"""
if __package__:
    from . import v119_player_texts as texts
    from . import v119_release_evidence as evidence
    from .release_again import again, finish
else:
    import v119_player_texts as texts
    import v119_release_evidence as evidence
    from release_again import again, finish

base = again(__package__, "v118_delivery", "v119_delivery_base", v118_player_texts=texts, v118_release_evidence=evidence)
base.ART_VERSION = "art1.1.9"
finish(base, __name__, __doc__)
