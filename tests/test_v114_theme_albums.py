"""Check album identity, PNG integrity, real frame dimensions and resume behavior on small synthetic inputs."""
import importlib.util
import json
import contextlib
import io
import sys
from unittest.mock import patch
from pathlib import Path
import tempfile
import unittest
import xml.etree.ElementTree as ET

from PIL import Image

SPEC = importlib.util.spec_from_file_location("theme_albums", Path(__file__).resolve().parents[1]/"tools/v114_theme_albums.py")
albums = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(albums)


class ThemeAlbumChecks(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.attempt = Path(temp.name)
        self.head = "a"*40
        self.theme = "glass"
        self.size = "16x9"
        self.root = self.attempt/"images"/self.head/self.theme/"time"
        scene_names = {
            "cp1-dice": ["01-menu-empty", "03-menu-saved", "07-eight-finishes", "10-weight-five"],
            "w4": [f"{s}-{v}" for s in ("Shop", "Table", "Compact", "Tile") for v in ("plain", "enchanted")] + ["C29-hover"],
            "w5": ["study", "custom-upgrades", "face-S1", "face-S2", "face-S3"],
            "interaction": [str(i) for i in range(9)],
        }
        for group, names in scene_names.items():
            folder = self.root/group/"sample"/self.size
            rows = []
            for name in names:
                path = folder/(("move/" if group=="interaction" else "")+name+".png")
                path.parent.mkdir(parents=True, exist_ok=True)
                Image.new("RGB",(16,9),(20,30,40)).save(path)
                row = dict(sha256=albums.sha(path))
                if group=="interaction":
                    row.update(group="move",name=name)
                else:
                    row["file" if group=="cp1-dice" else "name"]=name+".png"
                rows.append(row)
            info = dict(source=self.head, theme=self.theme, runtimeMvid="runtime", testsMvid="tests", completed=True)
            info["frames" if group=="interaction" else "images"]=rows
            (folder/"manifest.json").write_text(json.dumps(info),encoding="utf8")
        xml = self.attempt/"result.xml"
        root=ET.Element("test-run")
        for name in albums.CASES:
            ET.SubElement(root,"test-case",name=name,result="Passed")
        xml.write_bytes(ET.tostring(root))
        self.receipt=dict(head=self.head,theme=self.theme,size=self.size,xml=xml.name,xmlSha256=albums.sha(xml),
                          manifests=albums.manifests(self.attempt,self.head,self.theme,self.size))
        self.font = "b"*64
        files=[dict(path=albums.FONT.as_posix(),sha256=self.font)]
        refs=[dict(name="DiceCraft.Runtime",mvid="runtime",dllSha256="c"*64),
              dict(name="DiceCraft.PlayModeTests",mvid="tests",dllSha256="d"*64)]
        snap=dict(files=files,assemblies=refs)
        self.binding=self.attempt/"result.binding.json"
        self.binding.write_text(json.dumps(dict(report=dict(path="evidence/result.xml",sha256=albums.sha(xml)),
                                               started=snap,finished=snap)),encoding="utf8")
        font=self.attempt/"font.json"
        font.write_text(json.dumps(dict(before=self.font,editorExit=self.font,restored=False)),encoding="utf8")
        self.receipt.update(binding=self.binding.name,bindingSha256=albums.sha(self.binding),fontSha256=albums.sha(font))
        (self.attempt/"receipt.json").write_text(json.dumps(self.receipt),encoding="utf8")

    def test_only_resumes_a_bound_complete_group(self):
        self.assertTrue(albums.accepted(self.attempt,self.head,self.theme,self.size))
        self.assertFalse(albums.accepted(self.attempt,self.head,"comic",self.size))
        next(self.root.glob("**/C29-hover.png")).write_bytes(b"changed")
        self.assertFalse(albums.accepted(self.attempt,self.head,self.theme,self.size))

    def test_dimensions_and_nunit_failures_are_rejected(self):
        with self.assertRaisesRegex(ValueError,"GameView mismatch"):
            albums.manifests(self.attempt,self.head,self.theme,"32x18")
        xml=self.attempt/self.receipt["xml"]
        xml.write_bytes(xml.read_bytes().replace(b"Passed",b"Failed",1))
        self.assertFalse(albums.accepted(self.attempt,self.head,self.theme,self.size))

    def test_changed_end_snapshot_or_wrong_mvid_cannot_resume(self):
        bind=json.loads(self.binding.read_text())
        bind["finished"]["files"][0]["sha256"]="1"*64
        self.binding.write_text(json.dumps(bind))
        self.receipt["bindingSha256"]=albums.sha(self.binding)
        (self.attempt/"receipt.json").write_text(json.dumps(self.receipt))
        self.assertFalse(albums.accepted(self.attempt,self.head,self.theme,self.size))

    def test_missing_atlas_backup_cannot_resume(self):
        font=self.attempt/"font.json"
        font.write_text(json.dumps(dict(before=self.font,editorExit="a"*64,restored=True,backup="missing.asset")))
        self.receipt["fontSha256"]=albums.sha(font)
        (self.attempt/"receipt.json").write_text(json.dumps(self.receipt))
        self.assertFalse(albums.accepted(self.attempt,self.head,self.theme,self.size))

    def test_short_staging_is_verified_before_and_after_atomic_archive(self):
        scratch=self.attempt/"short"
        (self.attempt/"images").rename(scratch)
        rows=albums.archive_images(scratch,self.attempt,self.head,self.theme,self.size)
        self.assertFalse(scratch.exists())
        self.assertEqual(self.receipt["manifests"],rows)
        self.assertTrue(albums.accepted(self.attempt,self.head,self.theme,self.size))

    def test_invalid_staged_images_survive_for_diagnosis(self):
        scratch=self.attempt/"short"
        (self.attempt/"images").rename(scratch)
        next(scratch.glob("**/C29-hover.png")).write_bytes(b"changed")
        with self.assertRaisesRegex(ValueError,"hash mismatch"):
            albums.archive_images(scratch,self.attempt,self.head,self.theme,self.size)
        self.assertTrue(scratch.is_dir())
        self.assertFalse((self.attempt/"images").exists())

    def test_default_is_explicit_and_only_captured_on_the_candidate(self):
        common=["--before",str(self.attempt),"--after",str(self.attempt),"--output",str(self.attempt),
                "--scratch",str(self.attempt/"tw"),"--dry-run"]
        for extra, counts in (([],(10,10)),(["--themes","default","swiss"],(2,4))):
            output=io.StringIO()
            with patch.object(sys,"argv",["review",*common,*extra]), patch.object(albums,"git",return_value=self.head), contextlib.redirect_stdout(output):
                self.assertEqual(0,albums.main())
            lines=output.getvalue().splitlines()
            self.assertEqual(counts,tuple(sum(line.startswith(stage+" ") for line in lines) for stage in ("before","after")))
            self.assertFalse(any(line.startswith("before ") and " default " in line for line in lines))
