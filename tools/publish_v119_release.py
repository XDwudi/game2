"""Prepare the local p1.1.9-rc.1 release plan. Only --execute contacts the remote, and it never pushes anything.

python tools/publish_v119_release.py

The plan, the draft, the uploads and the readbacks are those of tools/publish_v117_release.py. Push the release branch
codex/v1.1.9 (never main) by hand before --execute. An untracked review or approvals file is bound in the committed notes:
<!-- V119 independent review SHA-256: <hash> -->, <!-- V119 approvals SHA-256: <hash> -->.
"""
if __package__:
    from . import package_v119 as pack
    from . import replay_v119 as replay
    from .release_again import again, finish
else:
    import package_v119 as pack
    import replay_v119 as replay
    from release_again import again, finish

base = again(__package__, "publish_v118_release", "publish_v119_release_base", package_v118=pack, replay_v118=replay)
base.RELEASE_TOOLS += (
    "tools/publish_v119_release.py", "tools/package_v119.py", "tools/replay_v119.py", "tools/v119_delivery.py",
    "tools/v119_release_evidence.py", "tools/v119_record_traces.py", "tools/v119_player_texts.py", "tools/v119_info_art.py")
finish(base, __name__, __doc__)
