"""Prepare the local p1.1.8-rc.1 release plan. Only --execute contacts the remote, and it never pushes anything.

python tools/publish_v118_release.py

The plan, the draft, the uploads and the readbacks are those of tools/publish_v117_release.py. Push the release branch
codex/v1.1.8 (never main) by hand before --execute. An untracked review or approvals file is bound in the committed notes:
<!-- V118 independent review SHA-256: <hash> -->, <!-- V118 approvals SHA-256: <hash> -->.
"""
if __package__:
    from . import package_v118 as pack
    from . import replay_v118 as replay
    from .release_again import again, finish
else:
    import package_v118 as pack
    import replay_v118 as replay
    from release_again import again, finish

base = again(__package__, "publish_v117_release", "publish_v118_release_base", package_v117=pack, replay_v117=replay)
base.RELEASE_TOOLS += (
    "tools/release_again.py", "tools/publish_v118_release.py", "tools/package_v118.py", "tools/replay_v118.py", "tools/v118_delivery.py",
    "tools/v118_release_evidence.py", "tools/v118_record_traces.py", "tools/v118_config.py", "tools/v118_text.py", "tools/v118_player_texts.py")
finish(base, __name__, __doc__)
