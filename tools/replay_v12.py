"""V1.2: replay the nine recorded runs in the packaged Windows player and verify what it reports (checks of replay_v117.py).

The rules are new, so the recordings are too (p120_*.json, written by tools/v12_record_traces.py). The configuration is compared
with the one p1.1.9-rc.1 shipped.
python tools/replay_v12.py --release --out evidence/v12/replays/final
"""
if __package__:
    from . import package_v12 as pack
    from .release_again import again, finish
else:
    import package_v12 as pack
    from release_again import again, finish

base = again(__package__, "replay_v119", "replay_v12_base", package_v119=pack)
base.BASE = "f186e30a3512e1d186407966fdcb45a432fe3a4f"  # p1.1.9-rc.1 as shipped
base.BASE_SHA256 = "7d70dbe298dc0f074baf272243b5b3cac21b06643cc57420da4a712709b01952"
base.DRIVERS += ("replay_v12.py", "package_v12.py", "v12_delivery.py", "v12_player_texts.py", "v12_release_evidence.py")
finish(base, __name__, __doc__)
