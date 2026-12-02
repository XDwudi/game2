"""Verify release review grouping, provenance checks and separation from signed CP1."""
import json
from pathlib import Path
import tempfile
from urllib.parse import unquote
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from tools import v114_theme_review as review


class ThemeReviewTests(unittest.TestCase):
    def setUp(self):
        work = tempfile.TemporaryDirectory()
        self.addCleanup(work.cleanup)
        self.folder = Path(work.name).resolve()

    def test_reference_never_fills_current_frames(self):
        page = review.Page(self.folder/"index.html",self.folder)
        old = {"w5":{"study":self.folder/"signed.png"}},[]
        html = page.window("default","1280x720",old,({},[]))
        self.assertEqual((page.paired,page.missing),(0,87))
        self.assertEqual(page.available,{"before":1,"after":0})
        self.assertEqual(html.count('src="signed.png"'),1)
        self.assertIn("当前 指定升级 · 待补",html)

    def test_same_size_album_cannot_swap_one_card_or_use_an_external_path(self):
        names = [k+".png" for k in review.SCENES["W4 卡牌"]]
        names[-1] = names[0]
        manifest = self.folder/"manifest.json"
        manifest.write_text(json.dumps({"images":[{"name":n} for n in names]}))
        with self.assertRaisesRegex(ValueError,"scene IDs"):
            review.required_images("w4",manifest,"1920x1080",True)
        with self.assertRaisesRegex(ValueError,"relative evidence path"):
            review.within(self.folder,"../other/picture.png")

    def test_correct_mvid_does_not_replace_a_matching_test_time(self):
        xml = self.folder/"result.xml"
        xml.write_text('<test-run><test-case name="PLAY_V114_CP1_Picker_identical" result="Passed" '+
                       'start-time="2026-12-02T11:00:01Z" end-time="2026-12-02T11:00:07Z"/></test-run>')
        review.in_case(self.folder/"20261202T110007900Z"/"manifest.json","w5",xml)
        with self.assertRaisesRegex(ValueError,"outside"):
            review.in_case(self.folder/"20261202T110008000Z"/"manifest.json","w5",xml)

    def test_reference_receipt_cannot_be_used_as_a_release_receipt(self):
        (self.folder/"receipt.json").write_text(json.dumps(dict(stage="before",head="a"*40,theme="comic",size="1280x720")))
        with self.assertRaisesRegex(ValueError,"stage, SHA"):
            review.load_attempt(self.folder,"a"*40,"comic","1280x720","after")

    def test_long_windows_source_has_a_byte_identical_short_target(self):
        image = self.folder/("album-"*16)/("filesystem-"*9)/("window-"*10)/"frame.png"
        self.assertGreater(len(str(image)),260)
        source = review.albums.archive_path(image)
        source.parent.mkdir(parents=True)
        self.addCleanup(source.parent.rmdir)
        source.write_bytes(b"source fixture")
        self.addCleanup(source.unlink)
        page = review.Page(self.folder/"page"/"index.html",self.folder)
        url = page.url(image)
        self.assertEqual(url,"files/"+review.albums.sha(source)+".png")
        target = page.out.parent/unquote(url)
        self.assertEqual(target.read_bytes(),source.read_bytes())
        self.assertEqual(page.url(image),url)

    def test_signed_asset_hash_and_output_isolation(self):
        (self.folder/"index.html").write_text("original")
        asset = self.folder/"assets"/("0"*64+".png")
        asset.parent.mkdir()
        asset.write_bytes(b"changed")
        index = self.folder/"evidence-index.json"
        index.write_text(json.dumps({"paired":243,"pairs":[{}]*243,"files":{"0"*64:{"asset":"assets/"+asset.name}}}))
        with patch.object(review,"SIGNED_PAGE",review.albums.sha(self.folder/"index.html")),\
                patch.object(review,"SIGNED_INDEX",review.albums.sha(index)),self.assertRaisesRegex(ValueError,"SHA-256"):
            review.signed_default(self.folder)
        args = SimpleNamespace(out=self.folder/"index.html",cp1=self.folder,matrix=self.folder/"matrix")
        with self.assertRaisesRegex(ValueError,"separate HTML"):
            review.build(args)
        self.assertEqual((self.folder/"index.html").read_text(),"original")
