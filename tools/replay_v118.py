"""V1.1.8: replay the nine recorded runs in the packaged Windows player and verify what it reports (checks of replay_v117.py).

The runs are recorded by tools/v118_record_traces.py (evidence/v118/balance/). The configuration is compared with the one
p1.1.7-rc.1 shipped: only texts may differ.
python tools/replay_v118.py --release --out evidence/v118/replays/final
"""
if __package__:
    from . import package_v118 as pack
    from .release_again import again, finish
else:
    import package_v118 as pack
    from release_again import again, finish

base = again(__package__, "replay_v117", "replay_v118_base", package_v117=pack)
base.BASE = "5ed382d3ca4c33901af4f5131d199c58a4a31d6c"  # p1.1.7-rc.1 as shipped
base.BASE_SHA256 = "1e5a2c9693a3e3bbe3ca81853de1ceca1cde788ac3b5cbbb1c5baea22225b809"
base.DRIVERS += ("release_again.py", "replay_v118.py", "package_v118.py", "v118_delivery.py", "v118_player_texts.py", "v118_release_evidence.py")
finish(base, __name__, __doc__)
