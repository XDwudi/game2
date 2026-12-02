from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from PIL import Image
from tools.art_v114 import background_sampling as sampling


class BackgroundSamplingTests(unittest.TestCase):
    def test_only_the_active_native_table_can_use_the_report_only_disposition(self):
        with tempfile.TemporaryDirectory() as directory:
            path = Path(directory) / "table.png"
            Image.new("RGB", (128, 72)).save(path)
            metric = dict(textureWidth=128, textureHeight=72, upsample=2.0, path="Art07Felt/_TableMap",
                          assetPath="Assets/Resources/Themes/swiss/Table/table_scene.png")
            source_hash = sampling.hashfile(path)
            self.assertEqual(sampling.describe("swiss", metric, path, source_hash)["disposition"], "table-report-only")
            self.assertIsNone(sampling.describe("glass", metric, path, source_hash))
            with self.assertRaisesRegex(ValueError, "installed source"):
                sampling.describe("swiss", dict(metric, textureWidth=64), path, source_hash)

    def test_a_tray_cannot_claim_native_limits_when_the_original_supports_a_larger_installation(self):
        with tempfile.TemporaryDirectory() as directory, patch.object(sampling, "ROOT", Path(directory)):
            folder = Path(directory) / "ArtSource/Art11/default/menu"
            (folder / "r01").mkdir(parents=True)
            original = folder / "r01/original.png"
            Image.new("RGBA", (2120, 1104)).save(original)
            installed = Path(directory) / "default.png"
            Image.new("RGBA", (1060, 552)).save(installed)
            source_hash = sampling.hashfile(installed)
            sampling.save(folder / "install.json", dict(sha256=source_hash, revision="r01",
                          sourceSha256=sampling.hashfile(original), frame=[1060, 552], alphaCrop=[0, 0, 2120, 1104]))
            metric = dict(textureWidth=1060, textureHeight=552, upsample=2.0, path="Art07Felt/_MenuTray17",
                          assetPath="Assets/Resources/MenuArt17/default.png")
            with self.assertRaisesRegex(ValueError, "higher menu-tray density"):
                sampling.describe("default", metric, installed, source_hash)
