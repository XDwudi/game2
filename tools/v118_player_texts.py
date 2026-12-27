"""The card slots in the two player texts of p1.1.8 come from the configuration (checks of tools/v117_player_texts.py).

python tools/v118_player_texts.py write   put the slots of every starting set into the player guide and the release notes
python tools/v118_player_texts.py check   both texts name every set with its dice, its trait and its slots as configured
"""
if __package__:
    from . import v118_release_evidence as evidence
    from .release_again import again, finish
else:
    import v118_release_evidence as evidence
    from release_again import again, finish

finish(again(__package__, "v117_player_texts", "v118_player_texts_base", v117_release_evidence=evidence), __name__, __doc__)
