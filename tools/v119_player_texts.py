"""The card slots in the two player texts of p1.1.9 come from the configuration (checks of tools/v117_player_texts.py).

python tools/v119_player_texts.py write | check
"""
if __package__:
    from . import v119_release_evidence as evidence
    from .release_again import again, finish
else:
    import v119_release_evidence as evidence
    from release_again import again, finish

finish(again(__package__, "v118_player_texts", "v119_player_texts_base", v118_release_evidence=evidence), __name__, __doc__)
