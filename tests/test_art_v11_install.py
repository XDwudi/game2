"""W22i: the installed card illustrations and boss emblems against ArtSource (tools/art_v11/install_art.py).

The committed manifests must name, for every content id and emblem family, the latest revision whose record says
runValid: true (derived here again, independently of the tool), with the record's SHA-256; the installed files must be
those originals byte for byte, and nothing else may sit beside them. The tool itself is run on a fixture tree: it picks
the latest valid revision over later invalid or unrecorded runs, refuses a missing or invalid record, and a second run
writes nothing.
"""

import contextlib
import hashlib
import importlib.util
import io
import json
import os
from pathlib import Path
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib

# Test discovery must not leave Python cache files beside production sources.
sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
TOOL = ROOT / "tools/art_v11/install_art.py"
ART = ROOT / "ArtSource/Art11"
MANIFESTS = ROOT / "tools/art_v11/install_manifests"
CONFIG = ROOT / "DicePrototype/Assets/Game/Data/P0Config.json"
STYLES = ("swiss", "sancai", "comic", "deco", "glass")
FAMILIES = ("seal", "constraint", "multiplier", "cards", "economy", "target", "final")
TARGETS = {style: f"DicePrototype/Assets/Resources/Themes/{style}/Art" for style in STYLES}
TARGETS["default"] = "DicePrototype/Assets/Art/Art11/Emblems"
ENTRY_KEYS = ["file", "revision", "sha256", "bytes", "size", "record"]
# p1.1.3 (docs/specs/v113/RULES_DELTA.md 6.1, proposal D5): the new cards that reuse a retired card's art.
REUSED_ART = {"C157": "C79", "C158": "C78"}


def load_tool(name="install_art_under_test"):
    spec = importlib.util.spec_from_file_location(name, TOOL)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def sha256(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def latest_valid(folder):
    """The latest rNN folder whose record.json says runValid: true (None when there is none)."""
    best = None
    for path in folder.iterdir():
        match = re.fullmatch(r"r(\d{2,})", path.name)
        record = path / "record.json"
        if match and record.is_file() and json.loads(record.read_text(encoding="utf-8")).get("runValid") is True:
            if best is None or int(match.group(1)) > best[0]:
                best = (int(match.group(1)), path.name)
    return best[1] if best else None


def config_ids():
    config = json.loads(CONFIG.read_text(encoding="utf-8"))
    return {item["id"] for key in ("controllers", "consumables", "services", "diceUpgrades") for item in config[key]}


class InstalledArtTests(unittest.TestCase):
    """The committed manifests and installed files."""

    @classmethod
    def setUpClass(cls):
        cls.manifests = {}
        for style in STYLES + ("default",):
            path = MANIFESTS / f"{style}.json"
            cls.manifests[style] = (path.read_text(encoding="utf-8"), json.loads(path.read_text(encoding="utf-8")))
        cls.ids = config_ids()

    def entries(self, style):
        data = self.manifests[style][1]
        return [("illustrations", e["id"], e) for e in data["illustrations"]] + \
               [("emblems", e["family"], e) for e in data["emblems"]]

    def test_manifest_format(self):
        for style, (text, data) in self.manifests.items():
            with self.subTest(style=style):
                self.assertEqual([k for k, _ in json.loads(text, object_pairs_hook=list)],
                                 ["schema", "style", "generatedBy", "rule", "target", "illustrations", "emblems"])
                self.assertEqual(data["schema"], "w22i-art-install-1")
                self.assertEqual(data["style"], style)
                self.assertEqual(data["generatedBy"], "tools/art_v11/install_art.py")
                self.assertEqual(data["target"], TARGETS[style])
                self.assertTrue(text.endswith("}\n") and "\r" not in text)
                for kind, key, entry in self.entries(style):
                    # p1.1.3: an illustration that reuses another card's art names it last ("reusedFrom").
                    reused = ["reusedFrom"] if kind == "illustrations" and "reusedFrom" in entry else []
                    self.assertEqual(list(entry), [kind == "illustrations" and "id" or "family"] + ENTRY_KEYS + reused, key)

    def test_every_content_id_and_family_once(self):
        for style in STYLES:
            with self.subTest(style=style):
                data = self.manifests[style][1]
                ids = [e["id"] for e in data["illustrations"]]
                # p1.1.1 (V1.1.1 W9a): 185 ids; C90, C128, C145 retired, C154, C155, C156, I13 added (was 184).
                # p1.1.3 (V1.1.3 W8): 184 ids; C78, C79, U07 retired, C157, C158 added (reusing the art of C79, C78).
                # p1.1.5 (V1.1.5 W8B): 187 ids; C159, C160, C161 added with new art (v115 TEST_CHANGES T-045).
                self.assertEqual(len(ids), 187, "Review W22i scope if the content set changes.")
                self.assertEqual(set(ids), self.ids)
                self.assertEqual(len(set(ids)), len(ids))
                self.assertEqual([e["file"] for e in data["illustrations"]], [f"illustration_{i}.png" for i in ids])
        for style in STYLES + ("default",):
            with self.subTest(style=style, part="emblems"):
                emblems = self.manifests[style][1]["emblems"]
                self.assertEqual([e["family"] for e in emblems], list(FAMILIES))
                self.assertEqual([e["file"] for e in emblems], [f"emblem_{f}.png" for f in FAMILIES])
        self.assertEqual(self.manifests["default"][1]["illustrations"], [],
                         "the default style's illustrations stay in Art071/Illustrations")

    def test_entries_are_the_latest_valid_revision_with_the_record_hash(self):
        for style in STYLES + ("default",):
            for kind, key, entry in self.entries(style):
                with self.subTest(style=style, item=key):
                    # p1.1.3: reused art is checked against the record of the card it was made for.
                    source = entry.get("reusedFrom", key) if kind == "illustrations" else key
                    if source != key:
                        self.assertEqual(REUSED_ART.get(key), source, "only the approved reuses")
                    folder = ART / style / kind / source
                    self.assertEqual(entry["revision"], latest_valid(folder), "the latest revision with a valid record")
                    record_path = folder / entry["revision"] / "record.json"
                    self.assertEqual(entry["record"], record_path.relative_to(ROOT).as_posix())
                    record = json.loads(record_path.read_text(encoding="utf-8"))
                    self.assertIs(record["runValid"], True)
                    self.assertEqual(record["revision"], entry["revision"])
                    self.assertEqual(record["output"]["sha256"], entry["sha256"])
                    self.assertEqual(record["output"]["archivedPath"],
                                     (folder / entry["revision"] / "original.png").relative_to(ROOT).as_posix())
                    if kind == "illustrations":
                        self.assertEqual(record["content"]["contentId"], source)
                    original = folder / entry["revision"] / "original.png"
                    self.assertEqual(sha256(original), entry["sha256"], "ArtSource original matches its record")
                    self.assertEqual(original.stat().st_size, entry["bytes"])
                    with original.open("rb") as handle:
                        head = handle.read(24)
                    self.assertEqual(list(struct.unpack(">II", head[16:24])), entry["size"])

    def test_installed_files_are_the_originals_byte_for_byte(self):
        for style in STYLES + ("default",):
            target = ROOT / TARGETS[style]
            data = self.manifests[style][1]
            listed = {e["file"] for e in data["illustrations"] + data["emblems"]}
            with self.subTest(style=style, part="folder"):
                installed = {p.name for p in target.glob("*.png")}
                if style != "default":
                    cards = {f"illustration_{key}.png" for key in self.ids}
                    self.assertEqual(len(cards), 187)  # p1.1.5: C159-C161 added (was 184; v115 T-045)
                    self.assertEqual(installed, listed | {f"illustration_L{i}.png" for i in range(1, 8)}
                                     | {"illustration_endless.png"})
                    self.assertEqual(cards, {e["file"] for e in data["illustrations"]})
                else:
                    self.assertEqual(installed, listed)
                others = sorted(p.name for p in target.iterdir()
                                if not (p.suffix == ".png" or p.name.endswith(".png.meta")))
                self.assertEqual(others, [], "only PNGs and the .meta Unity writes")
            for kind, key, entry in self.entries(style):
                with self.subTest(style=style, item=key):
                    source = ROOT / entry["record"].rsplit("/", 1)[0] / "original.png"
                    self.assertEqual((target / entry["file"]).read_bytes(), source.read_bytes())

    def test_every_style_has_seven_independently_recorded_reward_sprites(self):
        seen_hashes = set()
        for style in (*STYLES, "default"):
            manifest = json.loads((MANIFESTS / f"{style}-loot.json").read_bytes())
            self.assertEqual(manifest["style"], style)
            entries = manifest["loot"]
            self.assertCountEqual((e["id"] for e in entries), [f"L{i}" for i in range(1, 8)])
            for entry in entries:
                folder = ART / style / "loot" / entry["id"]
                revision = entry["revision"]
                record_path = folder / revision / "record.json"
                record = json.loads(record_path.read_bytes())
                dest = ROOT / "DicePrototype/Assets/Art/Art11/Loot" if style=="default" else ROOT / TARGETS[style]
                target = dest / ("illustration_"+entry["id"]+".png")
                self.assertEqual(entry["record"],record_path.relative_to(ROOT).as_posix())
                self.assertEqual(entry["asset"],target.relative_to(ROOT).as_posix())
                self.assertIs(record["runValid"],True)
                self.assertEqual(record["jobPath"],(folder/"job.json").relative_to(ROOT).as_posix())
                self.assertEqual((revision,entry["id"]),(record["revision"],record["content"]["contentId"]))
                self.assertEqual(record["output"]["archivedPath"],(folder/revision/"original.png").relative_to(ROOT).as_posix())
                self.assertEqual(sha256(folder/revision/"original.png"),entry["sha256"])
                self.assertEqual(sha256(target),entry["sha256"])
                self.assertEqual(record["output"]["sha256"],entry["sha256"])
                self.assertNotIn(entry["sha256"],seen_hashes,style+"/"+entry["id"])
                seen_hashes.add(entry["sha256"])
        self.assertEqual(len(seen_hashes), 42)

    def test_tool_check_passes_on_the_repository(self):
        result = subprocess.run([sys.executable, "-B", str(TOOL), "--check"], cwd=ROOT, capture_output=True, text=True,
                                timeout=1200)
        self.assertEqual(result.returncode, 0, result.stdout[-3000:] + result.stderr[-3000:])
        self.assertIn("INSTALL_CHECK_OK", result.stdout)

    def test_w8_batch_check_passes_on_the_repository(self):
        """V1.1.1 W9a: the W8 batch (24 illustrations, 24 icons, 72 retired files of C90/C128/C145) is installed."""
        result = subprocess.run([sys.executable, "-B", str(TOOL), "--batch", str(MANIFESTS / "w8-install.json"),
                                 "--check"], cwd=ROOT, capture_output=True, text=True, timeout=600)
        self.assertEqual(result.returncode, 0, result.stdout[-3000:] + result.stderr[-3000:])
        self.assertIn("BATCH_CHECK_OK W8 files=48 retired=72", result.stdout)


def png_bytes(seed):
    """A tiny valid 2x1 RGBA PNG whose pixels depend on seed."""
    raw = b"\x00" + bytes([seed % 256, 0, 0, 255, 0, seed % 256, 0, 128])
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", 2, 1, 8, 6, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(raw)) + chunk(b"IEND", b""))


class FixtureTree:
    """ArtSource-like tree with one style ("swiss", two content ids) and the default emblems."""

    IDS = ("C01", "C02")

    def __init__(self, root):
        self.root = Path(root)
        self.art = self.root / "ArtSource" / "Art11"
        self.game = self.root / "DicePrototype" / "Assets"
        self.manifests = self.root / "tools" / "art_v11" / "install_manifests"
        config = self.game / "Game" / "Data" / "P0Config.json"
        config.parent.mkdir(parents=True)
        config.write_text(json.dumps({"controllers": [{"id": i} for i in self.IDS], "consumables": [], "services": [],
                                      "diceUpgrades": []}), encoding="utf-8")
        seed = 1
        for content_id in self.IDS:
            self.revision("swiss", "illustrations", content_id, "r01", seed, True)
            seed += 1
        for style in ("swiss", "default"):
            for family in FAMILIES:
                self.revision(style, "emblems", family, "r01", seed, True)
                seed += 1

    def revision(self, style, kind, key, name, seed, valid, record=True, **override):
        folder = self.art / style / kind / key / name
        folder.mkdir(parents=True)
        data = png_bytes(seed)
        (folder / "original.png").write_bytes(data)
        if record:
            rel = (folder / "original.png").relative_to(self.root).as_posix()
            body = {"revision": name, "runValid": valid, "jobPath": f"ArtSource/Art11/{style}/{kind}/{key}/job.json",
                    "content": {"contentId": key} if kind == "illustrations" else None,
                    "output": {"archivedPath": rel, "sha256": hashlib.sha256(data).hexdigest()}}
            body.update(override)
            (folder / "record.json").write_text(json.dumps(body), encoding="utf-8")
        return folder

    def run(self, tool, styles=("swiss", "default"), check=False):
        paths = tool.Paths(self.root, self.art, self.game, self.manifests)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = tool.install(paths, list(styles), check=check)
        return code, out.getvalue()

    def target(self, style="swiss"):
        return self.game / ("Art/Art11/Emblems" if style == "default" else f"Resources/Themes/{style}/Art")


class ApprovedLootCliTests(unittest.TestCase):
    """Exercise the normal script with its real argument parser and checkout-relative paths."""

    def setUp(self):
        from PIL import Image
        self.temp = tempfile.TemporaryDirectory(prefix="w23-loot-cli-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.cli = self.root / "tools/art_v11/install_art.py"
        self.cli.parent.mkdir(parents=True)
        shutil.copyfile(TOOL,self.cli)
        self.receipt = self.cli.parent / "install_manifests/w23-rollout.json"
        self.receipt.parent.mkdir()
        self.target = self.root / TARGETS["swiss"]
        self.data = {"schema":"w23-reviewed-art-1","items":[]}
        for style in STYLES:
            for key in ["L1","L2","L3","L4","L5","L6","menu"]:
                row = dict(theme=style,id=key,revision="r01",sourceSha256="a"*64,sha256="a"*64,recordSha256="b"*64)
                self.data["items"].append(row)
                if style != "swiss" or key == "menu":
                    continue
                with Image.new("RGBA",(1254,1254)) as image:
                    image.putpixel((0,0),(int(key[1:]),120,30,255))
                    self.revision(key,"r01",image,row)
        # W23 approval remains limited to L1-L6 + menu. L7 is a separate V1.1.6 addition.
        with Image.new("RGBA", (1254, 1254)) as image:
            image.putpixel((0, 0), (7, 120, 30, 255))
            self.revision("L7", "r01", image)
        self.receipt.write_text(json.dumps(self.data),encoding="utf8")

    def revision(self,key,name,image,row=None):
        folder = self.root / "ArtSource/Art11/swiss/loot" / key / name
        folder.mkdir(parents=True)
        original = folder / "original.png"
        image.save(original)
        digest = sha256(original)
        record = folder / "record.json"
        record.write_text(json.dumps(dict(revision=name,runValid=True,
            jobPath=(folder.parent/"job.json").relative_to(self.root).as_posix(),content={"contentId":key},
            output={"archivedPath":original.relative_to(self.root).as_posix(),"sha256":digest})),encoding="utf8")
        if row is not None:
            row.update(sourceSha256=digest,sha256=digest,recordSha256=sha256(record))

    def cli_result(self,*extra):
        return subprocess.run([sys.executable,"-B",str(self.cli),"--loot","--styles","swiss",*extra],
                              cwd=self.root,text=True,capture_output=True,timeout=60)

    def test_install_and_check_keep_reviewed_original_when_newer_generation_is_valid(self):
        from PIL import Image
        with Image.new("RGBA",(1254,1254)) as image:
            image.putpixel((2,3),(100,10,240,255))
            self.revision("L1","r02",image)
        for args in [(),("--check",)]:
            result = self.cli_result(*args)
            self.assertEqual(result.returncode,0,result.stdout+result.stderr)
            self.assertEqual(sha256(self.target/"illustration_L1.png"),self.data["items"][0]["sourceSha256"])
        self.receipt.unlink()
        self.assertEqual(self.cli_result().returncode,0)
        later = self.root / "ArtSource/Art11/swiss/loot/L1/r02/original.png"
        self.assertEqual(sha256(self.target/"illustration_L1.png"),sha256(later))

    def test_each_tampered_pin_refuses_before_installing_any_part_of_the_batch(self):
        approved = self.data["items"][5]
        original = dict(approved)
        for suspect in [dict(sourceSha256="0"*64,sha256="0"*64),dict(recordSha256="f"*64),
                        dict(revision="r99"),dict(id="L1")]:
            with self.subTest(suspect=suspect):
                approved.update(suspect)
                self.receipt.write_text(json.dumps(self.data),encoding="utf8")
                for command in [(),("--check",)]:
                    result=self.cli_result(*command)
                    self.assertEqual(result.returncode,2,result.stdout+result.stderr)
                    self.assertIn("REFUSED",result.stdout)
                    self.assertFalse(self.target.exists())
                    self.assertFalse((self.receipt.parent/"swiss-loot.json").exists())
                approved.update(original)


class InstallToolTests(unittest.TestCase):
    def setUp(self):
        self.tool = load_tool()
        self.scratch = tempfile.TemporaryDirectory(prefix="w22i-install-")
        self.addCleanup(self.scratch.cleanup)
        self.tree = FixtureTree(self.scratch.name)

    def test_installs_byte_identical_and_a_second_run_writes_nothing(self):
        code, _ = self.tree.run(self.tool)
        self.assertEqual(code, 0)
        manifest = (self.tree.manifests / "swiss.json").read_bytes()
        target = self.tree.target()
        self.assertEqual(sorted(p.name for p in target.iterdir()),
                         sorted(["illustration_C01.png", "illustration_C02.png"] + [f"emblem_{f}.png" for f in FAMILIES]))
        self.assertEqual((target / "illustration_C02.png").read_bytes(),
                         (self.tree.art / "swiss/illustrations/C02/r01/original.png").read_bytes())
        stamps = {p.name: p.stat().st_mtime_ns for p in target.iterdir()}
        code, text = self.tree.run(self.tool)
        self.assertEqual(code, 0)
        self.assertIn("INSTALLED written=0 removed=0", text)
        self.assertEqual({p.name: p.stat().st_mtime_ns for p in target.iterdir()}, stamps)
        self.assertEqual((self.tree.manifests / "swiss.json").read_bytes(), manifest)
        self.assertEqual(self.tree.run(self.tool, check=True)[0], 0)

    def test_latest_valid_revision_wins_over_later_invalid_or_unrecorded_runs(self):
        folder = self.tree.art / "swiss/illustrations/C01"
        self.tree.revision("swiss", "illustrations", "C01", "r02", 50, True)
        self.tree.revision("swiss", "illustrations", "C01", "r03", 51, False)   # a later invalid run
        self.tree.revision("swiss", "illustrations", "C01", "r04", 52, True, record=False)   # interrupted, no record
        self.tree.revision("swiss", "illustrations", "C02", "r02", 53, False)
        self.assertEqual(self.tree.run(self.tool)[0], 0)
        data = json.loads((self.tree.manifests / "swiss.json").read_text(encoding="utf-8"))
        chosen = {e["id"]: e["revision"] for e in data["illustrations"]}
        self.assertEqual(chosen, {"C01": "r02", "C02": "r01"})
        self.assertEqual((self.tree.target() / "illustration_C01.png").read_bytes(),
                         (folder / "r02/original.png").read_bytes())

    def test_refuses_without_a_valid_record(self):
        cases = {
            "no valid run": lambda: self.invalidate("C02"),
            "sha256 mismatch": lambda: self.tree.revision("swiss", "illustrations", "C02", "r02", 60, True,
                                                          output={"archivedPath": "ArtSource/Art11/swiss/illustrations/C02/r02/original.png",
                                                                  "sha256": "0" * 64}),
            "missing original": lambda: (self.tree.revision("swiss", "illustrations", "C02", "r02", 61, True)
                                         / "original.png").unlink(),
            "wrong content id": lambda: self.tree.revision("swiss", "illustrations", "C02", "r02", 62, True,
                                                           content={"contentId": "C01"}),
            "wrong revision": lambda: self.tree.revision("swiss", "illustrations", "C02", "r02", 63, True, revision="r01"),
            "no folder for an id": lambda: shutil.rmtree(self.tree.art / "swiss/illustrations/C02"),
            "emblem without a record": lambda: os.remove(self.tree.art / "default/emblems/final/r01/record.json"),
        }
        for name, break_it in cases.items():
            with self.subTest(case=name):
                scratch = tempfile.TemporaryDirectory(prefix="w22i-install-")
                self.addCleanup(scratch.cleanup)
                self.tree = FixtureTree(scratch.name)
                break_it()
                with self.assertRaises(self.tool.InstallError):
                    self.tree.run(self.tool)
                self.assertFalse(self.tree.target().exists(), "nothing is written when the plan is refused")
                self.assertFalse(self.tree.manifests.exists())

    def invalidate(self, content_id):
        record = self.tree.art / f"swiss/illustrations/{content_id}/r01/record.json"
        data = json.loads(record.read_text(encoding="utf-8"))
        data["runValid"] = False
        record.write_text(json.dumps(data), encoding="utf-8")

    def test_stale_files_are_removed_with_their_meta_and_check_reports_them(self):
        self.assertEqual(self.tree.run(self.tool)[0], 0)
        target = self.tree.target()
        (target / "illustration_C99.png").write_bytes(png_bytes(9))
        (target / "illustration_C99.png.meta").write_text("guid", encoding="utf-8")
        (target / "illustration_L1.png").write_bytes(png_bytes(7))
        (target / "illustration_L1.png.meta").write_text("loot-guid", encoding="utf-8")
        (target / "illustration_C01.png").write_bytes(png_bytes(99))
        code, text = self.tree.run(self.tool, check=True)
        self.assertEqual(code, 1)
        self.assertIn("illustration_C99.png: not in the plan", text)
        self.assertIn("illustration_C01.png: not the r01 original", text)
        code, text = self.tree.run(self.tool)
        self.assertEqual(code, 0)
        self.assertIn("INSTALLED written=1 removed=1", text)
        self.assertFalse((target / "illustration_C99.png").exists())
        self.assertFalse((target / "illustration_C99.png.meta").exists())
        self.assertEqual((target / "illustration_L1.png").read_bytes(), png_bytes(7))
        self.assertEqual((target / "illustration_L1.png.meta").read_text(), "loot-guid")
        self.assertEqual(self.tree.run(self.tool, check=True)[0], 0)

    def test_retired_id_folders_are_history_and_other_unknown_folders_are_refused(self):
        self.tree.revision("swiss", "illustrations", "C90", "r01", 70, True)   # retired in p1.1.1
        self.assertEqual(self.tree.run(self.tool)[0], 0)
        data = json.loads((self.tree.manifests / "swiss.json").read_text(encoding="utf-8"))
        self.assertEqual([e["id"] for e in data["illustrations"]], list(FixtureTree.IDS))
        self.assertFalse((self.tree.target() / "illustration_C90.png").exists())
        self.tree.revision("swiss", "illustrations", "C77", "r01", 71, True)
        with self.assertRaises(self.tool.InstallError):
            self.tree.run(self.tool)

    def batch_fixture(self):
        """A one-row batch (default C01: illustration and icon) that also retires the default icon of C90."""
        tree = self.tree
        tree.revision("default", "illustrations", "C01", "r01", 80, True)
        icon = tree.root / "ArtSource/Art11/default/icons/icon_C01.png"
        icon.parent.mkdir(parents=True)
        icon.write_bytes(png_bytes(81))
        old = tree.game / "Art/Art11/Icons/default/icon_C90.png"
        old.parent.mkdir(parents=True)
        old.write_bytes(png_bytes(82))
        old.with_name(old.name + ".meta").write_text("guid", encoding="utf-8")
        original = tree.art / "default/illustrations/C01/r01/original.png"
        row = {"theme": "default", "id": "C01", "revision": "r01",
               "illustration": {"source": original.relative_to(tree.root).as_posix(),
                                "target": "DicePrototype/Assets/Art/Art071/Illustrations/illustration_c01.png",
                                "sha256": sha256(original)},
               "icon": {"source": icon.relative_to(tree.root).as_posix(),
                        "target": "DicePrototype/Assets/Art/Art11/Icons/default/icon_C01.png", "sha256": sha256(icon)}}
        removals = ["DicePrototype/Assets/Art/Art11/Icons/default/icon_C90.png",
                    "DicePrototype/Assets/Art/Art11/Icons/default/icon_C90.png.meta"]
        return {"workPackage": "T", "copies": [row], "removeAfterCoordinatorReview": removals}

    def run_batch(self, data, check=False):
        manifest = Path(self.scratch.name) / "batch.json"
        manifest.write_text(json.dumps(data), encoding="utf-8")
        paths = self.tool.Paths(self.tree.root, self.tree.art, self.tree.game, self.tree.manifests)
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = self.tool.install_batch(paths, manifest, check=check)
        return code, out.getvalue()

    def test_batch_installs_byte_identical_removes_retired_files_and_refuses_before_writing(self):
        data = self.batch_fixture()
        self.assertEqual(self.run_batch(data, check=True)[0], 1)
        code, text = self.run_batch(data)
        self.assertEqual(code, 0)
        self.assertIn("BATCH_INSTALLED T files=2 written=2 retired=2 removed=2", text)
        game = self.tree.game
        self.assertEqual((game / "Art/Art071/Illustrations/illustration_c01.png").read_bytes(),
                         (self.tree.art / "default/illustrations/C01/r01/original.png").read_bytes())
        self.assertEqual((game / "Art/Art11/Icons/default/icon_C01.png").read_bytes(), png_bytes(81))
        self.assertEqual(sorted(p.name for p in (game / "Art/Art11/Icons/default").iterdir()), ["icon_C01.png"])
        self.assertEqual(self.run_batch(data, check=True), (0, "BATCH_CHECK_OK T files=2 retired=2\n"))
        for name, change in {
            "icon hash": lambda d: d["copies"][0]["icon"].update(sha256="0" * 64),
            "illustration hash": lambda d: d["copies"][0]["illustration"].update(sha256="0" * 64),
            "wrong target": lambda d: d["copies"][0]["icon"].update(
                target="DicePrototype/Assets/Art/Art11/Icons/swiss/icon_C01.png"),
            "live id removed": lambda d: d["removeAfterCoordinatorReview"].append(
                "DicePrototype/Assets/Art/Art11/Icons/default/icon_C02.png"),
            "not an art file": lambda d: d["removeAfterCoordinatorReview"].append("DicePrototype/Assets/Game/C90.cs"),
        }.items():
            with self.subTest(case=name):
                scratch = tempfile.TemporaryDirectory(prefix="w9a-batch-")
                self.addCleanup(scratch.cleanup)
                self.tree = FixtureTree(scratch.name)
                broken = self.batch_fixture()
                change(broken)
                with self.assertRaises(self.tool.InstallError):
                    self.run_batch(broken)
                self.assertFalse((self.tree.game / "Art/Art071").exists(), "nothing is written when refused")
                self.assertTrue((self.tree.game / "Art/Art11/Icons/default/icon_C90.png").exists())

    def signed_draft_fixture(self, **override):
        """Default C01 as a signed draft (p1.1.5 CP1): the run was copied from a concept folder whose path its record keeps."""
        tree, made_in = self.tree, "ArtSource/AIConcepts/t/C01"
        job = tree.art / "default/illustrations/C01/job.json"
        job.parent.mkdir(parents=True)
        job.write_text('{"jobId": "T-C01"}', encoding="utf-8")
        data = png_bytes(90)
        fields = {"jobPath": made_in + "/job.json", "content": None, "jobSha256": sha256(job),
                  "output": {"archivedPath": made_in + "/r01/original.png", "sha256": hashlib.sha256(data).hexdigest()}}
        fields.update(override)
        original = tree.revision("default", "illustrations", "C01", "r01", 90, True, **fields) / "original.png"
        icon = tree.root / "ArtSource/Art11/default/icons/icon_C01.png"
        icon.parent.mkdir(parents=True)
        icon.write_bytes(png_bytes(91))
        row = {"theme": "default", "id": "C01", "revision": "r01",
               "illustration": {"source": original.relative_to(tree.root).as_posix(),
                                "target": "DicePrototype/Assets/Art/Art071/Illustrations/illustration_c01.png",
                                "sha256": sha256(original)},
               "icon": {"source": icon.relative_to(tree.root).as_posix(),
                        "target": "DicePrototype/Assets/Art/Art11/Icons/default/icon_C01.png", "sha256": sha256(icon)}}
        return {"workPackage": "T", "copies": [row], "removeAfterCoordinatorReview": []}

    def test_batch_accepts_a_signed_draft_only_as_listed(self):
        """V1.1.5: the CP1-signed default art keeps its concept-folder record; only SIGNED_DRAFTS ids at their revision pass."""
        original = self.tool.SIGNED_DRAFTS
        self.addCleanup(setattr, self.tool, "SIGNED_DRAFTS", original)
        self.assertEqual(set(original), {"C159", "C160", "C161"})
        self.assertTrue(all(rev == "r03" and path == "ArtSource/AIConcepts/v115-newcards/" + key
                            for key, (path, rev) in original.items()))
        self.tool.SIGNED_DRAFTS = {"C01": ("ArtSource/AIConcepts/t/C01", "r01")}
        data = self.signed_draft_fixture()
        code, text = self.run_batch(data)
        self.assertEqual((code, text), (0, "BATCH_INSTALLED T files=2 written=2 retired=0 removed=0\n"))
        self.assertEqual(self.run_batch(data, check=True), (0, "BATCH_CHECK_OK T files=2 retired=0\n"))
        cases = {
            "not listed": lambda: setattr(self.tool, "SIGNED_DRAFTS", {}),
            "other revision": lambda: setattr(self.tool, "SIGNED_DRAFTS", {"C01": ("ArtSource/AIConcepts/t/C01", "r02")}),
            "job changed": lambda: (self.tree.art / "default/illustrations/C01/job.json").write_text("{}", encoding="utf-8"),
            "record names a content": lambda: self.rewrite_record(content={"contentId": "C01"}),
            "record names another folder": lambda: self.rewrite_record(
                output={"archivedPath": "ArtSource/AIConcepts/u/C01/r01/original.png", "sha256": "0" * 64}),
        }
        for name, break_it in cases.items():
            with self.subTest(case=name):
                scratch = tempfile.TemporaryDirectory(prefix="v115-draft-")
                self.addCleanup(scratch.cleanup)
                self.tree = FixtureTree(scratch.name)
                self.tool.SIGNED_DRAFTS = {"C01": ("ArtSource/AIConcepts/t/C01", "r01")}
                data = self.signed_draft_fixture()
                break_it()
                with self.assertRaises(self.tool.InstallError):
                    self.run_batch(data)
                self.assertFalse((self.tree.game / "Art/Art071").exists(), "nothing is written when refused")

    def rewrite_record(self, **fields):
        record = self.tree.art / "default/illustrations/C01/r01/record.json"
        data = json.loads(record.read_text(encoding="utf-8"))
        data.update(fields)
        record.write_text(json.dumps(data), encoding="utf-8")


if __name__ == "__main__":
    unittest.main()
