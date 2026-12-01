from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from tools.v114_window_font import FONT, preserve_window_font


class WindowAtlasTests(unittest.TestCase):
    def setUp(self):
        self.temp = TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.asset = self.root / FONT
        self.asset.parent.mkdir(parents=True)
        self.original = (b"--- !u!114 &11400000\nMonoBehaviour:\n  m_AtlasPopulationMode: 1\n"
                         b"  m_GlyphTable: []\n  m_AtlasWidth: 1024\n"
                         b"--- !u!28 &3\nTexture2D:\n  _typelessdata: 08ab0453\n")
        self.generated = self.original.replace(b"m_GlyphTable: []", b"m_GlyphTable:\n  - m_Index: 33")
        xml = self.root / "result.xml"
        xml.write_bytes(b"<test-run/>")
        snapshot = {"files": [{"path": FONT.as_posix(), "sha256": sha256(self.original).hexdigest()}]}
        self.binding = {"report": {"path": xml.name, "sha256": sha256(xml.read_bytes()).hexdigest()},
                        "started": snapshot, "finished": snapshot}
        self.evidence = {"binding": "binding.json", "xml": xml.name}

    def restore(self, data):
        (self.root / self.evidence["binding"]).write_text(json.dumps(self.binding), "utf-8")
        self.asset.write_bytes(data)
        return preserve_window_font(self.root, self.original, self.evidence, self.root)

    def test_only_post_run_cache_is_archived_and_restored(self):
        receipt = self.restore(self.generated)
        self.assertTrue(receipt["restored"])
        self.assertEqual(Path(receipt["backup"]).read_bytes(), self.generated)
        self.assertEqual(self.asset.read_bytes(), self.original)
        self.assertFalse(self.restore(self.original)["restored"])

    def test_settings_edits_and_different_bound_snapshot_are_preserved(self):
        changed = self.generated.replace(b"m_AtlasWidth: 1024", b"m_AtlasWidth: 2048")
        with self.assertRaisesRegex(ValueError, "outside"):
            self.restore(changed)
        self.assertEqual(self.asset.read_bytes(), changed)
        self.binding["finished"] = {"files": []}
        with self.assertRaisesRegex(ValueError, "finished"):
            self.restore(self.generated)
        self.assertEqual(self.asset.read_bytes(), self.generated)
