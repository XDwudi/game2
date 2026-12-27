"""Prepare the local p1.1.7-rc.1 release plan. Only --execute contacts the remote, and it never pushes anything.

python tools/publish_v117_release.py

Push the release branch codex/v1.1.7 (never main) by hand before --execute. With an untracked review under evidence/, bind
the final review file's SHA-256 in the committed notes as an HTML comment:
<!-- V117 independent review SHA-256: <hash> -->; the same for approvals.json: <!-- V117 approvals SHA-256: <hash> -->.
"""
import argparse
import json
import os
import re
import subprocess
import tempfile
from datetime import datetime, timezone
from pathlib import Path

if __package__:
    from . import package_v117 as pack
    from . import publish_v10_release as previous
    from . import replay_v117 as replay
    from .publish_v116_release import API, GitHub, checked_ref, git, plan_digest, verify_release_sources
else:
    import package_v117 as pack
    import publish_v10_release as previous
    import replay_v117 as replay
    from publish_v116_release import API, GitHub, checked_ref, git, plan_digest, verify_release_sources

ROOT = pack.ROOT
LINE = pack.LINE
BRANCH = "codex/v" + pack.RELEASE[1:]
TAG = pack.RELEASE + "-rc.1"
TITLE = f"骰子构筑 v{pack.RELEASE[1:]} 试玩版（{TAG}）"
NOTES = pack.delivery.texts.NOTES
REPLAYS = f"evidence/{LINE}/replays/final/index.json"
REVIEW = f"evidence/{LINE}/review/final.md"
APPROVALS = f"evidence/{LINE}/review/approvals.json"
RECEIPT = f"evidence/{LINE}/delivery/github-release-{TAG}.json"
PLAN_SCHEMA = LINE + "-release-plan-1"
# What the checks of this release run. The V1.1.6 modules are here because V1.1.7 uses their checks.
RELEASE_TOOLS = (
    "tools/publish_v117_release.py", "tools/package_v117.py", "tools/replay_v117.py", "tools/v117_delivery.py",
    "tools/v117_release_evidence.py", "tools/v117_record_traces.py", "tools/v117_config.py", "tools/v117_golden.py", "tools/v117_rules.py",
    "tools/v117_text.py", "tools/v117_player_texts.py",
    "tools/publish_v116_release.py", "tools/package_v116.py", "tools/replay_v116.py", "tools/v116_delivery.py",
    "tools/v116_release_evidence.py", "tools/v116_config.py", "tools/v116_golden.py", "tools/v116_diamond.py",
    "tools/v116_diamond_text.py", "tools/v113_config.py", "tools/v114_config.py", "tools/v115_config.py", "tools/publish_v10_release.py", "tools/package_v10.py",
    "tools/v11_macos_seal.py", "tools/v11_build_report.py", "tools/quality_check.py", "tools/v114_resolution.py",
    "tools/v114_outline.py", "tools/v114_window_font.py", "tools/macos/v071/package_checks.py",
    "tools/v11_text/glossary_rules.json", "tools/balance_sim/BalanceSim.csproj", "tools/balance_sim/Program.cs",
    "tools/balance_sim/Runner.cs", "tools/balance_sim/Combos.cs", "tools/balance_sim/ConfigValidationRelaxed.cs",
    "tools/balance_sim/Diamond.cs", "tools/balance_sim/Fast.cs",
)
CP1_FILES = (pack.delivery.evidence.CP1_PAGE,)
REPLAY_INPUTS = tuple(path.as_posix() for path in (*replay.RELEASE_TRACES, replay.DIFF, replay.BALANCE / replay.MANIFEST_NAME))


def tracked_or_bound(root, target, body, path, sha, label):
    """A record is either tracked and unchanged at the release target, or its hash stands in the committed notes."""
    if git(root, "ls-files", "--", path):
        verify_release_sources(root, target, [path])
    elif f"<!-- {LINE.upper()} {label} SHA-256: {sha} -->" not in body:
        raise ValueError(f"Bind the local {label} in the committed notes with <!-- {LINE.upper()} {label} SHA-256: <hash> -->")


def check_package(root, platform, gate, binary2text):
    """One platform's archive, receipt, build proof and native report belong together and to the gate."""
    spec = pack.TARGET[platform]
    name = f"{pack.TOP}-{spec[-1]}.zip"
    archive = root / "Releases" / pack.RELEASE / name
    receipt = f"{pack.PACKAGES}/{name}.json"
    proof = pack.delivery.read_json(root / receipt)
    if (proof["schema"] != pack.PACKAGE_SCHEMA or proof["package"] != name or proof["platform"] != platform
            or proof["identity"] != gate["identity"] or proof["gateSha256"] != pack.delivery.sha(root / pack.GATE)
            or proof["playModeResolutions"] != list(pack.delivery.RESOLUTIONS)
            or proof["packedGroups"] < 1 or proof["packedObjects"] < 1 or proof["members"] != len(proof["files"])
            or proof["members"] < 1 or archive.stat().st_size != proof["bytes"]
            or pack.delivery.sha(archive) != proof["sha256"]):
        raise ValueError("Package does not match the frozen proof: " + name)
    if proof["files"].get(pack.TOP + "/开始游玩.txt") != pack.delivery.sha(root / pack.README):
        raise ValueError("Player README in the archive differs from the release target: " + name)
    build = pack.delivery.read_json(checked_ref(root, proof["buildReport"]))
    native_path = checked_ref(root, proof["nativeBuildReport"])
    if (build["schema"] != pack.BUILD_SCHEMA or build["platform"] != spec[1] or build["result"] != "Succeeded"
            or build["errors"] != 0 or build["nativeBuildReport"] != proof["nativeBuildReport"]
            or build["buildGuid"] != proof["buildGuid"] or not re.fullmatch("[0-9a-f]{32}", build["buildGuid"])):
        raise ValueError("Release build chain differs: " + name)
    native = pack.read_native(native_path, binary2text)
    if native["buildGUID"] != build["buildGuid"] or native["platformName"] != spec[2]:
        raise ValueError("Native release build identity differs: " + name)
    if proof.get("requiredArtPathGuids") != pack.required_art_inventory(root, native["packedBytesByAsset"]):
        raise ValueError("Release art inventory differs from native BuildReport: " + name)
    if proof.get("requiredEightSidedPathGuids") != pack.required_d8_inventory(root, native["packedBytesByAsset"]):
        raise ValueError("Eight-sided die inventory differs from native BuildReport: " + name)
    if proof.get("excludedSampleFiles") != pack.check_samples_excluded(root, native["assets"], {
            member.removeprefix(pack.TOP + "/"): sha for member, sha in proof["files"].items()}):
        raise ValueError("The list of excluded sample files differs: " + name)
    if proof.get("fontSizeReport") != pack.fw09_size_report(root, platform, native, proof["bytes"]):
        raise ValueError("Font measurements differ from native BuildReport: " + name)
    pack.verify_gate(root, gate, build)
    return proof, {"name": name, "bytes": proof["bytes"], "sha256": proof["sha256"], "platform": platform,
                   "buildGuid": build["buildGuid"], "packageReceipt": {"path": receipt, "sha256": pack.delivery.sha(root / receipt)},
                   "buildReport": proof["buildReport"], "nativeBuildReport": proof["nativeBuildReport"]}


def plan_release(root, notes_path=NOTES, replays_path=REPLAYS, review_path=REVIEW, binary2text=pack.BINARY2TEXT,
                 approvals_path=APPROVALS):
    notes = pack.contained(root, notes_path)
    if notes != root / NOTES:
        raise ValueError(f"Use the coordinator's release notes at {NOTES}")
    body = notes.read_text(encoding="utf-8-sig")
    if not body.strip():
        raise ValueError("Empty release notes")
    pack.delivery.texts.check(root)
    if git(root, "remote", "get-url", "origin") != previous.REMOTE:
        raise ValueError("Unexpected origin")
    branch = git(root, "branch", "--show-current")
    if branch != BRANCH:
        raise ValueError("Expected the release branch " + BRANCH)
    target = git(root, "rev-parse", "HEAD")
    gate = pack.delivery.read_json(root / pack.GATE)
    frozen = gate["sourceCommit"]
    subprocess.run(["git", "merge-base", "--is-ancestor", frozen, target], cwd=root, check=True)
    scopes = pack.delivery.SCOPES
    frozen_files = [*RELEASE_TOOLS, *CP1_FILES, *REPLAY_INPUTS]
    if subprocess.run(["git", "diff", "--quiet", frozen, target, "--", *scopes, *frozen_files], cwd=root).returncode:
        raise ValueError("Buildable sources, release checks or replay inputs changed after freeze")
    if git(root, "status", "--porcelain", "--", *scopes):
        raise ValueError("Buildable sources have local changes")
    tag = subprocess.run(["git", "rev-parse", "--verify", f"refs/tags/{TAG}^{{commit}}"], cwd=root,
                         text=True, capture_output=True)
    if tag.returncode == 0 and tag.stdout.strip() != target:
        raise ValueError("Local release tag targets a different commit")
    review = pack.contained(root, review_path)
    if not review.read_text(encoding="utf-8-sig").strip():
        raise ValueError("The independent review is empty")
    verify_release_sources(root, target, [*frozen_files, pack.README, NOTES, pack.delivery.evidence.CP1_STATE])
    tracked_or_bound(root, target, body, review.relative_to(root).as_posix(), pack.delivery.sha(review), "independent review")
    approvals = pack.delivery.evidence.approvals(root, pack.contained(root, approvals_path), gate, review)
    tracked_or_bound(root, target, body, approvals["path"], approvals["sha256"], "approvals")
    assets = []
    replay_index = None
    for platform in pack.TARGET:
        proof, asset = check_package(root, platform, gate, binary2text)
        if platform == "windows":
            replay_index = replay.verify_index(root, pack.contained(root, replays_path), proof, release=True)
        assets.append(asset)
    plan = {"schema": PLAN_SCHEMA, "tag": TAG, "title": TITLE, "branch": branch, "target": target, "prerelease": True,
            "sourceCommit": frozen, "identity": gate["identity"], "gateSha256": pack.delivery.sha(root / pack.GATE),
            "notes": replay.ref(root, notes), "independentReview": replay.ref(root, review), "approvals": approvals,
            "windowsReplays": replay_index, "assets": assets}
    return plan, body


def remote_refs(root, plan):
    branch_ref = "refs/heads/" + plan["branch"]
    tag_ref = "refs/tags/" + TAG
    lines = git(root, "ls-remote", "origin", branch_ref, tag_ref, tag_ref + "^{}").splitlines()
    refs = {name: commit for commit, name in (line.split() for line in lines)}
    if refs.get(branch_ref) != plan["target"]:
        raise ValueError("The remote branch does not point at the planned release target")
    existing = refs.get(tag_ref + "^{}", refs.get(tag_ref))
    if existing is not None and existing != plan["target"]:
        raise ValueError("Remote release tag targets a different commit")
    return existing


def execute(root, plan, notes, server):
    """Create or resume the draft, upload and read back both archives, then make the prerelease visible."""
    remote_tag = remote_refs(root, plan)
    release = server.find_release(TAG)
    if release is None:
        release = server.json(API + "/releases", "POST", {"tag_name": TAG, "target_commitish": plan["target"], "name": TITLE,
                                                          "body": notes, "prerelease": True, "draft": True})
    release_id = int(release["id"])

    def same_texts(remote):
        return (remote.get("tag_name") == TAG and remote.get("name") == TITLE and remote.get("body") == notes
                and remote.get("prerelease") is True and remote.get("id") == release_id)

    if (not same_texts(release)
            or ((release["draft"] or remote_tag is None) and release.get("target_commitish") != plan["target"])):
        raise ValueError("Existing release differs from the prepared release plan")
    expected = {a["name"]: a for a in plan["assets"]}
    existing = {a["name"]: a for a in release["assets"]}
    if (len(existing) != len(release["assets"]) or set(existing) - set(expected)
            or (not release["draft"] and set(existing) != set(expected))):
        raise ValueError("Unexpected release asset inventory")
    verified = []
    for name, asset in expected.items():
        info = existing.get(name)
        if info is None:
            info = server.upload(release_id, root / "Releases" / pack.RELEASE / name, asset["bytes"])
        sha = server.check_download(info, asset)
        verified.append({"name": name, "id": info["id"], "bytes": info["size"], "remoteDownloadSha256": sha})
    url = f"{API}/releases/{release_id}"
    inventory = sorted((a["name"], a["id"], a["bytes"]) for a in verified)

    def same_assets(remote):
        return sorted((a["name"], a["id"], a["size"]) for a in remote["assets"]) == inventory

    if release["draft"]:
        ready = server.json(url)
        if (ready.get("draft") is not True or not same_texts(ready) or ready.get("target_commitish") != plan["target"]
                or not same_assets(ready)):
            raise ValueError("Draft changed before publication")
        # Uploads and full readbacks can take minutes. Revalidate the branch and the tag, including
        # creation or removal of the tag, before making this draft visible.
        if remote_refs(root, plan) != remote_tag:
            raise ValueError("Remote release tag changed before publication")
        server.json(url, "PATCH", {"draft": False, "prerelease": True})
    final = server.json(url)
    if (final.get("draft") is not False or not same_texts(final) or remote_refs(root, plan) != plan["target"]
            or not same_assets(final)):
        raise ValueError("Published tag, notes or asset set differs from the verified draft")
    return {"schema": LINE + "-release-1", "plan": plan, "planSha256": plan_digest(plan), "releaseId": release_id,
            "url": final["html_url"], "tag": TAG, "target": plan["target"], "assets": verified}


def write_receipt(path, proof):
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=path.parent) as temp:
        prepared = Path(temp) / path.name
        prepared.write_text(json.dumps({**proof, "utc": datetime.now(timezone.utc).isoformat()}, ensure_ascii=False, indent=2) + "\n",
                            encoding="utf-8")
        try:
            os.link(prepared, path)
        except FileExistsError:
            earlier = pack.delivery.read_json(path)
            earlier.pop("utc", None)
            if earlier != proof:
                raise ValueError("An existing release receipt differs from the verified release")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--tag", choices=[TAG], default=TAG)
    parser.add_argument("--notes", default=NOTES, choices=(NOTES,), help="Coordinator's repository-relative release notes")
    parser.add_argument("--replays", default=REPLAYS, help="Index from replay_v117.py --release")
    parser.add_argument("--review", default=REVIEW, help="Final V1.1.7 independent review report")
    parser.add_argument("--approvals", default=APPROVALS, help="CP1 user and independent-review records")
    parser.add_argument("--binary2text", default=pack.BINARY2TEXT, help="Unity binary2text for both frozen native reports")
    parser.add_argument("--expect-plan-sha256", help="Check against an earlier local dry run; required with --execute")
    parser.add_argument("--execute", action="store_true", help="Contact GitHub: draft, uploads, readbacks, prerelease")
    args = parser.parse_args()
    if args.execute and not args.expect_plan_sha256:
        parser.error("--execute needs --expect-plan-sha256 from the dry run that was looked at")
    plan, notes = plan_release(ROOT, args.notes, args.replays, args.review, args.binary2text, args.approvals)
    fingerprint = plan_digest(plan)
    if args.expect_plan_sha256 and args.expect_plan_sha256 != fingerprint:
        raise ValueError("The release plan changed since the dry run")
    if not args.execute:
        print(json.dumps({"dryRun": True, "planSha256": fingerprint, **plan}, indent=2, ensure_ascii=False))
        return
    path = ROOT / RECEIPT
    if path.exists() and pack.delivery.read_json(path).get("planSha256") != fingerprint:
        raise ValueError("An existing release receipt belongs to a different plan")
    proof = execute(ROOT, plan, notes, GitHub(previous.token()))
    write_receipt(path, proof)
    print(json.dumps({"tag": TAG, "url": proof["url"], "planSha256": fingerprint}, ensure_ascii=False))


if __name__ == "__main__":
    main()
