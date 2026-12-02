"""Run the four production screenshot fixtures on two checkouts, five themes and two real GameViews."""
import argparse
from datetime import datetime, timezone
from functools import lru_cache
import hashlib
import json
import os
import re
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

from PIL import Image

try:
    from .v114_window_font import FONT, preserve_window_font
except ImportError:
    try:
        from v114_window_font import FONT, preserve_window_font
    except ImportError:
        from tools.v114_window_font import FONT, preserve_window_font

ROOT = Path(__file__).resolve().parents[1]
THEMES = ("swiss", "sancai", "comic", "deco", "glass")
SIZES = ("1280x720", "1920x1080")
CASES = (
    "PLAY_V114_CAPTURE01_DefaultDiceCoverAndWeightReviewAlbum",
    "PLAY_V114_CP1_Cards_AllSizesAndBothEnchantmentStates",
    "PLAY_V114_CP1_Picker_IdenticalNavigationAndThreeFaceSteps",
    "PLAY_V114_CAPTURE02_FixedCameraActionsAndCardGesture",
)


def archive_path(path):
    # Enable Win32 extended paths for Python archive reads. Unity Mono receives only short, normal paths.
    absolute = str(path.resolve())
    prefix = "\\\\?\\"
    if os.name != "nt" or absolute.startswith(prefix):
        return Path(absolute)
    return Path(prefix + "UNC\\" + absolute[2:] if absolute.startswith("\\\\") else prefix + absolute)


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def git(root, *args):
    return subprocess.check_output(["git", "-c", "gc.auto=0", "-c", "safe.directory="+root.as_posix(),
                                    "-C", str(root), *args], text=True).strip()


def nunit(path):
    cases = ET.parse(path).findall(".//test-case")
    return len(cases) == len(CASES) and all(
        sum(c.get("name") == name and c.get("result") == "Passed" for c in cases) == 1 for name in CASES)


def manifests(attempt, head, theme, size, image_root=None):
    image_root = archive_path(image_root or attempt / "images")
    captures = image_root / head / theme
    dimensions = tuple(map(int, size.split("x")))
    rows = []
    for manifest in sorted(captures.rglob("manifest.json")):
        info = json.loads(manifest.read_text(encoding="utf-8-sig"))
        group = manifest.relative_to(captures).parts[1]
        if (info.get("source") or info.get("head")) != head or info.get("theme") != theme:
            raise ValueError(f"Source/theme mismatch in {manifest}")
        runtime = info.get("runtimeMvid") or info.get("runtime")
        tests = info.get("testsMvid") or info.get("tests")
        if not runtime or not tests:
            raise ValueError(f"Missing assembly identity in {manifest}")
        if group == "interaction":
            files = [(r["group"] + "/" + r["name"] + ".png", r["sha256"]) for r in info["frames"]]
            if len(files) != 9:
                raise ValueError(f"Incomplete gesture album in {manifest}")
        else:
            files = [(r.get("file") or r["name"], r["sha256"]) for r in info["images"]]
            names = {name for name, _ in files}
            if group == "cp1-dice":
                if not info.get("completed") or not {"01-menu-empty.png", "03-menu-saved.png", "07-eight-finishes.png", "10-weight-five.png"} <= names:
                    raise ValueError(f"Incomplete dice album in {manifest}")
            elif group == "w5":
                required = {"study", "custom-upgrades", "face-S1", "face-S2", "face-S3"}
                if names != {s+".png" for s in required}:
                    raise ValueError(f"Incomplete picker album in {manifest}")
            elif group == "w4":
                if not all(f"{s}-{variant}.png" in names for s in ("Table", "Shop", "Compact", "Tile")
                           for variant in ("plain", "enchanted")) or not any(n.endswith("-hover.png") for n in names):
                    raise ValueError(f"Incomplete card album in {manifest}")
            else:
                raise ValueError(f"Unexpected album group {group}")
        if len(files) != len({n for n, _ in files}):
            raise ValueError(f"Duplicate image in {manifest}")
        for name, digest in files:
            path = manifest.parent / name
            if sha(path) != digest:
                raise ValueError(f"PNG hash mismatch: {path}")
            with Image.open(path) as image:
                if image.format != "PNG" or (not name.endswith("-native-crop.png") and image.size != dimensions):
                    raise ValueError(f"GameView mismatch: {path} {image.size}")
        rows.append(dict(group=group, path=str(Path("images") / manifest.relative_to(image_root)), sha256=sha(manifest),
                         images=len(files), runtimeMvid=runtime, testsMvid=tests))
        if info.get("runtimeHash") and info.get("testHash"):
            rows[-1].update(runtimeMvidSha256=info["runtimeHash"], testsMvidSha256=info["testHash"])
    if sorted(r["group"] for r in rows) != ["cp1-dice", "interaction", "w4", "w5"]:
        raise ValueError(f"Expected four original manifests in {captures}; found {len(rows)}")
    if len({(r["runtimeMvid"], r["testsMvid"]) for r in rows}) != 1:
        raise ValueError("The four albums do not use the same assemblies")
    return rows


@lru_cache(maxsize=256)
def committed_bytes(checkout, head, path):
    data = subprocess.check_output(["git", "-c", "safe.directory="+checkout.as_posix(), "-C", str(checkout),
                                    "show", f"{head}:{path}"])
    return hashlib.sha256(data).hexdigest()


def validate_binding(attempt, receipt, rows, checkout=None):
    xml = attempt / receipt["xml"]
    binding = attempt / receipt["binding"]
    if sha(binding) != receipt["bindingSha256"]:
        raise ValueError("NUnit input binding changed")
    data = json.loads(binding.read_text(encoding="utf-8-sig"))
    if (Path(data["report"]["path"]).name != xml.name or data["report"]["sha256"] != sha(xml)
        or data["report"]["sha256"] != receipt["xmlSha256"]):
        raise ValueError("NUnit hash differs from its binding")
    start, finish = data["started"], data["finished"]
    files = {f["path"]: f["sha256"] for f in start["files"]}
    assemblies = {a["name"]: (a["mvid"], a["dllSha256"]) for a in start["assemblies"]}
    if (not files or len(files)!=len(start["files"]) or start["files"] != finish["files"]
        or not assemblies or len(assemblies)!=len(start["assemblies"]) or start["assemblies"] != finish["assemblies"]):
        raise ValueError("Source files or assemblies changed between window start and finish")
    if any(not re.fullmatch("[0-9a-f]{64}", value) for value in files.values()):
        raise ValueError("Invalid source hash")
    for module, key in (("DiceCraft.Runtime","runtimeMvid"),("DiceCraft.PlayModeTests","testsMvid")):
        mvid, digest = assemblies[module]
        if any(r[key]!=mvid or r.get(key+"Sha256",digest)!=digest for r in rows):
            raise ValueError("Album MVID or assembly bytes differ from the NUnit binding: "+module)
    font_path = attempt / "font.json"
    if sha(font_path) != receipt["fontSha256"]:
        raise ValueError("Dynamic font receipt changed")
    font = json.loads(font_path.read_text(encoding="utf-8"))
    if font["before"]!=files[FONT.as_posix()]:
        raise ValueError("Initial font differs from the bound font")
    if font["restored"]:
        backup=attempt/Path(font["backup"]).name
        if font["editorExit"]==font["before"] or sha(backup)!=font["editorExit"]:
            raise ValueError("Invalid preserved editor-exit atlas")
    elif font["editorExit"]!=font["before"]:
        raise ValueError("Font changed without restoration")
    if checkout is not None:
        paths = (FONT.as_posix(), "DicePrototype/Assets/Game/Data/P0Config.json",
                 "DicePrototype/Assets/Game/Scenes/Bootstrap.unity",
                 "DicePrototype/Assets/Game/Runtime/DiceTable.Appearance114.cs",
                 "DicePrototype/Assets/Game/Runtime/Shaders/Dice114Body.shader",
                 "DicePrototype/Assets/Game/Runtime/Shaders/Dice114Face.shader",
                 "DicePrototype/Assets/Game/UI/Theme/GameTheme.cs",
                 "DicePrototype/Assets/Game/UI/GameApp.Cards114.cs",
                 "DicePrototype/Assets/Game/UI/GameApp.MenuTray17.cs",
                 "DicePrototype/Assets/Game/Tests/PlayMode/V114ThemeRolloutPlayModeTests.cs",
                 "DicePrototype/Assets/Game/Tests/PlayMode/V114Cp1PairPlayModeTests.cs",
                 "DicePrototype/Assets/Game/Tests/PlayMode/V114DiceCapturePlayModeTests.cs",
                 "DicePrototype/Assets/Game/Tests/PlayMode/V114InteractionCapturePlayModeTests.cs",
                 "DicePrototype/Assets/Resources/MenuArt17/"+receipt["theme"]+".png")
        if receipt["theme"] != "default":
            paths += ("DicePrototype/Assets/Resources/Themes/"+receipt["theme"]+"/theme.json",)
        for path in paths:
            if committed_bytes(checkout,receipt["head"],path)!=files[path]:
                raise ValueError("Bound source differs from the requested commit: "+path)


def accepted(attempt, head, theme, size, checkout=None):
    try:
        result = json.loads((attempt / "receipt.json").read_text(encoding="utf-8"))
        xml = attempt / result["xml"]
        if (result["head"],result["theme"],result["size"]) != (head,theme,size) or not nunit(xml):
            return False
        rows = manifests(attempt, head, theme, size)
        validate_binding(attempt, result, rows, checkout)
        return rows == result["manifests"]
    except (OSError, KeyError, ValueError, ET.ParseError):
        return False


def archive_images(scratch, attempt, head, theme, size):
    destination = attempt / "images"
    if destination.exists():
        raise ValueError(f"Already archived: {destination}")
    before = manifests(attempt, head, theme, size, scratch)
    scratch.rename(destination)
    after = manifests(attempt, head, theme, size)
    if before != after:
        raise ValueError(f"Images or manifests changed during archive: {attempt}")
    return after


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before", type=Path, help="reference checkout with the test-only capture patch")
    parser.add_argument("--after", type=Path, help="rollout checkout")
    parser.add_argument("--output", type=Path, required=True, help="shared destination for both versions")
    parser.add_argument("--scratch", type=Path, default=ROOT/"artifacts/cache/v114/tw",
                        help="short Unity output root on the same volume as the receipts")
    parser.add_argument("--themes", nargs="+", choices=("default",*THEMES), default=THEMES)
    parser.add_argument("--sizes", nargs="+", choices=SIZES, default=SIZES)
    parser.add_argument("--unity", default=r"E:\unity\6000.6.7f1\Editor\Unity.exe")
    parser.add_argument("--dry-run", action="store_true", help="print the matrix without launching Unity or writing files")
    args = parser.parse_args()
    if "default" in args.themes and not args.after:
        parser.error("For a fresh default album use --after only; the signed CP1 baseline stays in its own evidence directory")
    if not args.before and not args.after:
        parser.error("Specify at least one of --before and --after")
    scratch_root = args.scratch.resolve()
    if args.output.resolve().drive.lower() != scratch_root.drive.lower():
        parser.error("--scratch and --output must be on the same volume for atomic archive")
    # Includes the longest capture suffix, including the two UTC directories and native crop name.
    if os.name=="nt" and len(str(scratch_root)) + 9 + 1 + 40 + 1 + 6 + 1 + 19 + 1 + 11 + 1 + 6 + 1 + 9 + 1 + 19 + 1 + 48 >= 260:
        parser.error("Choose a shorter --scratch path for Unity's Windows file API")
    for stage, checkout in (("before", args.before), ("after", args.after)):
        if not checkout:
            continue
        checkout = checkout.resolve()
        head = git(checkout, "rev-parse", "HEAD")
        if not args.dry_run and git(checkout, "status", "--porcelain", "--untracked-files=no", "--", "DicePrototype"):
            raise ValueError(f"Tracked product/test changes in {checkout}; commit the inputs first")
        for size in args.sizes:
            for theme in args.themes:
                if stage == "before" and theme == "default":
                    continue  # The signed CP1 album already provides the default reference.
                runs = args.output.resolve() / stage / head / theme / size
                print(stage, head[:12], theme, size, runs, flush=True)
                if args.dry_run:
                    continue
                if any(accepted(p, head, theme, size, checkout) for p in runs.glob("*/") if p.is_dir()):
                    print("  verified existing receipt", flush=True)
                    continue
                attempt = runs / datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S%fZ")
                attempt.mkdir(parents=True)
                results = checkout / "evidence/v114/unity"
                previous = set(results.glob("nunit-*.xml"))
                scratch_root.mkdir(parents=True, exist_ok=True)
                scratch = Path(tempfile.mkdtemp(prefix="",dir=scratch_root))
                (attempt/"scratch.json").write_text(json.dumps({"path":str(scratch)},indent=2)+"\n",encoding="utf-8")
                env = dict(os.environ, V114_REVIEW_THEME=theme, V114_REVIEW_SOURCE=head, V114_THEME_EVIDENCE=str(scratch))
                env.pop("V114_CP1_PHASE", None)
                initial_font = (checkout / FONT).read_bytes()
                process = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File",
                    str(ROOT / "tools/unity_windowed_tests.ps1"), "-Unity", args.unity, "-Project", str(checkout/"DicePrototype"),
                    "-GameView", size, "-Filter", ",".join(CASES), "-Log", str(attempt/"editor.log")], env=env)
                produced = sorted(set(results.glob("nunit-*.xml")) - previous)
                for src in produced:
                    for receipt in src.parent.glob(src.stem + ".*"):
                        shutil.copy2(receipt, attempt/receipt.name)
                bound = None
                if len(produced)==1 and produced[0].with_suffix(".binding.json").is_file():
                    bound = dict(xml=produced[0].relative_to(checkout).as_posix(),
                                 binding=produced[0].with_suffix(".binding.json").relative_to(checkout).as_posix())
                font = preserve_window_font(checkout, initial_font, bound, attempt)
                if "backup" in font:
                    font["backup"] = Path(font["backup"]).name
                font_path=attempt/"font.json"
                font_path.write_text(json.dumps(font,indent=2)+"\n",encoding="utf-8")
                if process.returncode or bound is None or not nunit(produced[0]):
                    if scratch.exists():
                        scratch.rename(attempt/"partial-images")
                    raise ValueError(f"Capture failed; retained evidence in {attempt}")
                xml = attempt / produced[0].name
                evidence = archive_images(scratch, attempt, head, theme, size)
                if git(checkout, "rev-parse", "HEAD") != head:
                    raise ValueError("Checkout changed during capture")
                if git(checkout,"status","--porcelain","--untracked-files=no","--","DicePrototype"):
                    raise ValueError("Tracked project input changed at editor exit")
                receipt = dict(verifiedBeforeAndAfterArchive=True,binding=xml.with_suffix(".binding.json").name,
                               bindingSha256=sha(xml.with_suffix(".binding.json")),fontSha256=sha(font_path),stage=stage, head=head, theme=theme, size=size, xml=xml.name, xmlSha256=sha(xml),
                               checkout=str(checkout), manifests=evidence)
                validate_binding(attempt, receipt, evidence, checkout)
                (attempt / "receipt.json").write_text(json.dumps(receipt, indent=2)+"\n", encoding="utf-8")
    return 0


if __name__ == "__main__":
    sys.exit(main())
