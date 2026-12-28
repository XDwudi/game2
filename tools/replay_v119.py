"""V1.1.9: replay the nine recorded runs in the packaged Windows player and verify what it reports (checks of replay_v117.py).

The configuration is the one p1.1.8-rc.1 shipped, byte for byte, so the recordings are those of V1.1.8.
python tools/replay_v119.py --release --out evidence/v119/replays/final
"""
if __package__:
    from . import package_v119 as pack
    from .release_again import again, finish
else:
    import package_v119 as pack
    from release_again import again, finish

base = again(__package__, "replay_v118", "replay_v119_base", package_v118=pack)
base.BASE = "797f63ffb8f36ef2f2361c91dce2b45190d8846f"  # p1.1.8-rc.1 as shipped
base.BASE_SHA256 = "7d70dbe298dc0f074baf272243b5b3cac21b06643cc57420da4a712709b01952"
base.DRIVERS += ("replay_v119.py", "package_v119.py", "v119_delivery.py", "v119_player_texts.py", "v119_release_evidence.py")
finish(base, __name__, __doc__)
