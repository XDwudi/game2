from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from tools.v114_review import bound_album


class ReviewBindingTests(unittest.TestCase):
    def test_uses_the_requested_run_even_if_a_later_album_exists(self):
        with TemporaryDirectory() as tmp:
            root = Path(tmp)
            xml = root / "run.xml"
            xml.write_text('<test-run><test-case name="PLAY_V114_CAPTURE02_Gesture" result="Passed" '
                           'start-time="2026-12-01 19:30:26Z" end-time="2026-12-01 19:30:30Z"/>'
                           '</test-run>', "utf-8")
            assemblies = [{"name":"DiceCraft.Runtime", "mvid":"runtime-one"},
                          {"name":"DiceCraft.PlayModeTests", "mvid":"tests-one"}]
            binding = {"started":{"assemblies":assemblies}, "finished":{"assemblies":assemblies},
                       "report":{"path":str(xml), "sha256":sha256(xml.read_bytes()).hexdigest()}}
            xml.with_suffix(".binding.json").write_text(json.dumps(binding), "utf-8")
            for folder in ("20261201-193029", "20261201-210055"):
                (root / folder).mkdir()
                (root / folder / "manifest.json").write_text('{"runtime":"runtime-one","tests":"tests-one"}')
            expected = root / "20261201-193029/manifest.json"
            self.assertEqual(bound_album(root, "interaction", xml), expected)
            expected.write_text('{"runtime":"different","tests":"tests-one"}')
            with self.assertRaises(ValueError):
                bound_album(root, "interaction", xml)
