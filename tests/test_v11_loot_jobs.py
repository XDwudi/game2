"""W17's first six illustrations must resolve real content and reach the existing artgen prompt path."""
import importlib.util
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools" / "art_gen"))
sys.path.insert(0, str(ROOT / "tools" / "art_v11"))
import artgen
import make_loot_jobs as loot


# V1.1.6 (RULES_DELTA v116 4-a; docs/specs/v116/TEST_CHANGES.md section 4, M1A): the configuration has a seventh loot
# kind, L7 "diamond upgrade". W8a added its subject, job and default-style illustration (TEST_CHANGES W8A-01), so no kind
# is pending any more. An id listed here has no subject and no job; the tests cover every other kind.
ART_PENDING = set()
ENDLESS_JOB = Path("ArtSource/Art11/default/endless/job.json")


class LootJobTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.table = json.loads((ROOT / loot.TABLE).read_text(encoding="utf-8"))
        cls.config = artgen.load_json(ROOT / artgen.CONFIG_DEFAULT)["lootKinds"]
        cls.kit = artgen.load_kit(ROOT, loot.KIT)

    def test_default_jobs_match_config_and_subjects(self):
        ids = {entry["id"] for entry in self.config}
        self.assertEqual(ids, {"L1", "L2", "L3", "L4", "L5", "L6", "L7"})
        self.assertEqual(ids - ART_PENDING, self.table["subjects"].keys())
        expected = loot.build_jobs(self.table)
        actual = {path.relative_to(ROOT) for path in (ROOT / loot.JOBS).glob("*/job.json")}
        self.assertEqual(actual, expected.keys())
        for path, job in expected.items():
            with self.subTest(path=path):
                self.assertEqual(artgen.load_job(ROOT / path), job)
                self.assertEqual(path.parent.name, job["contentId"])
                self.assertEqual(job["jobId"], "V11-DEFAULT-" + path.parent.name)

    def test_real_prompt_gets_pinned_default_plate_and_functional_cues(self):
        self.assertEqual(loot.KIT, artgen.KIT_DEFAULT)
        plate = self.kit["categories"]["illustration"]["plate"]
        self.assertEqual(ART_PENDING, {e["id"] for e in self.config} - self.table["subjects"].keys())
        for entry in self.config:
            cid = entry["id"]
            if cid in ART_PENDING:
                continue
            with self.subTest(content_id=cid):
                subject = self.table["subjects"][cid]
                content = artgen.load_content(ROOT, artgen.CONFIG_DEFAULT, cid)
                self.assertEqual(content["displayName"], subject["name"])
                self.assertEqual(content["configDescription"], entry["description"])
                self.assertEqual(content["list"], "lootKinds")
                job = artgen.load_job(ROOT / loot.JOBS / cid / "job.json")
                plan = artgen.compose(self.kit, job, ROOT, content)
                self.assertTrue(plan["transparent"])
                self.assertEqual(plan["content"]["contentId"], cid)
                self.assertEqual([(p["path"], p["sha256"]) for p in plan["references"]],
                                 [(plate["path"], plate["sha256"])])
                for cue in [subject["subject"], *subject["cues"], *subject["avoid"], *self.table["defaults"]["cues"]]:
                    self.assertIn(cue, plan["imagePrompt"])


class DefaultArtW8aTests(unittest.TestCase):
    """V1.1.6 W8a: the default style's L7 picture and the won page's endless-entry picture are installed from valid runs."""

    @classmethod
    def setUpClass(cls):
        cls.kit = artgen.load_kit(ROOT, loot.KIT)
        cls.plate = cls.kit["categories"]["illustration"]["plate"]
        spec = importlib.util.spec_from_file_location("install_art_w8a", ROOT / "tools/art_v11/install_art.py")
        cls.install = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(cls.install)

    def test_endless_job_uses_only_the_pinned_plate_and_names_no_content(self):
        job = artgen.load_job(ROOT / ENDLESS_JOB)
        self.assertEqual((job["jobId"], job["category"]), ("V116-DEFAULT-ENDLESS", "illustration"))
        self.assertNotIn("contentId", job)
        self.assertNotIn("edit", job)
        plan = artgen.compose(self.kit, job, ROOT, None)
        self.assertTrue(plan["transparent"])
        self.assertEqual([(p["path"], p["sha256"]) for p in plan["references"]], [(self.plate["path"], self.plate["sha256"])])

    def test_default_reward_and_endless_pictures_are_the_installed_valid_runs(self):
        self.assertEqual(self.install.loot_ids("default"), tuple("L" + str(i) for i in range(1, 8)))
        for style in self.install.STYLES:
            self.assertEqual(self.install.loot_ids(style), tuple("L" + str(i) for i in range(1, 8)), style)
        paths = self.install.Paths()
        for check in (lambda log: self.install.install_loot(paths, ["default"], check=True, log=log),
                      lambda log: self.install.install_endless(paths, check=True, log=log, styles=["default"])):
            lines = []
            self.assertEqual(check(lines.append), 0, "\n".join(lines))
        manifest = json.loads((ROOT / "tools/art_v11/install_manifests/default-endless.json").read_bytes())
        entry = manifest["endless"][0]
        record = json.loads((ROOT / entry["record"]).read_bytes())
        self.assertIs(record["runValid"], True)
        self.assertEqual(record["jobPath"], ENDLESS_JOB.as_posix())
        self.assertEqual(record["output"]["sha256"], entry["sha256"])
        self.assertEqual([r["sha256"] for r in record["references"]], [self.plate["sha256"]])
        l7 = next(e for e in json.loads((ROOT / "tools/art_v11/install_manifests/default-loot.json").read_bytes())["loot"]
                  if e["id"] == "L7")
        record = json.loads((ROOT / l7["record"]).read_bytes())
        self.assertIs(record["runValid"], True)
        self.assertEqual((record["content"]["contentId"], record["content"]["displayName"]), ("L7", "钻石升级"))

    def test_rollout_uses_each_styles_own_plate_and_signed_subject(self):
        paths = self.install.Paths()
        seen = set()
        for kind, key, source in (("loot", "L7", "Loot/illustration_L7.png"),
                                  ("endless", "endless", "Endless/illustration_endless.png")):
            reference = ROOT / "DicePrototype/Assets/Art/Art11" / source
            for style in self.install.STYLES:
                with self.subTest(style=style, key=key):
                    kit = artgen.load_kit(ROOT, Path(f"ArtSource/StyleKit/themes/{style}/style_kit.json"))
                    plate = kit["categories"]["illustration"]["plate"]
                    manifest = json.loads((paths.manifests / f"{style}-{kind}.json").read_bytes())
                    self.assertEqual(manifest["style"], style)
                    entry, = [i for i in manifest[kind] if i["id"] == key]
                    record = json.loads((ROOT / entry["record"]).read_bytes())
                    self.assertIs(record["runValid"], True)
                    self.assertEqual([r["sha256"] for r in record["references"]][:2],
                                     [plate["sha256"], self.install.sha256(reference)])
                    target = paths.target(style) / f"illustration_{key}.png"
                    self.assertEqual(entry["asset"], paths.rel(target))
                    self.assertEqual(entry["sha256"], self.install.sha256(target))
                    self.assertEqual(record["output"]["sha256"], entry["sha256"])
                    self.assertNotIn(entry["sha256"], seen)
                    seen.add(entry["sha256"])
        self.assertEqual(len(seen), 10)
        for check in (self.install.install_loot, self.install.install_endless):
            self.assertEqual(check(paths, styles=self.install.STYLES, check=True), 0)


if __name__ == "__main__":
    unittest.main()
