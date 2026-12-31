"""Prepare the local p1.2.0-rc.1 release plan. Only --execute contacts the remote, and it never pushes anything.

python tools/publish_v12_release.py

The plan, the draft, the uploads and the readbacks are those of tools/publish_v117_release.py. Push the release branch
codex/v1.2 (never main) by hand before --execute. An untracked review or approvals file is bound in the committed notes:
<!-- V12 independent review SHA-256: <hash> -->, <!-- V12 approvals SHA-256: <hash> -->.
"""
if __package__:
    from . import package_v12 as pack
    from . import replay_v12 as replay
    from .release_again import again, finish
else:
    import package_v12 as pack
    import replay_v12 as replay
    from release_again import again, finish

base = again(__package__, "publish_v119_release", "publish_v12_release_base", package_v119=pack, replay_v119=replay)
base.BRANCH = "codex/v1.2"
base.RELEASE_TOOLS += (
    "tools/publish_v12_release.py", "tools/package_v12.py", "tools/replay_v12.py", "tools/v12_delivery.py",
    "tools/v12_release_evidence.py", "tools/v12_record_traces.py", "tools/v12_player_texts.py", "tools/v12_config.py",
    "tools/v12_golden.py", "tools/v12_rules.py", "tools/v12_text.py")
finish(base, __name__, __doc__)
