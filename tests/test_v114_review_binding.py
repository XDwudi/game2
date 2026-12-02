from hashlib import sha256
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

from PIL import Image
from tools.v114_review import ALBUM_CASES, DOCS, Review, bound_album, editorial_focus


class ReviewBindingTests(unittest.TestCase):
    def test_wording_choices_are_visible_before_three_complete_tables(self):
        with TemporaryDirectory() as tmp:
            page=Review(Path(tmp),Path(tmp),None,None)
            html=page.text_tables()
            self.assertEqual(page.errors,[])
            focus=html.split("<details>",1)[0]
            self.assertIn("同一点数至少3颗，牌型倍率+4。四条、豹子也算",focus)
            self.assertIn("两对本身不触发",focus)
            self.assertIn("朝上面：1→2，4~6点 −2",focus)
            self.assertIn("1→2，4、5→3，6→4",focus)
            self.assertIn("投掷次数用完且只剩1～2颗没锁",focus)
            self.assertIn("每颗永久骰分别选面",focus)
            self.assertEqual(html.count("<details>"),3)
            self.assertIn("卡面文字 · 150 行",html)
            self.assertNotIn("已签署",html)
            face=(DOCS/"CARD_FACE_TEXT.md").read_text("utf8").split("## 2 卡牌表",1)[1]
            notes=(DOCS/"TEXT_CHANGES.md").read_text("utf8").split("## 细则表",1)[1]
            with self.assertRaisesRegex(ValueError,"C123"):
                editorial_focus(face,notes.replace("建议短句“1→2", "缺少原稿“1→2"))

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

    def test_overview_renders_hash_bound_and_legacy_dispositions_without_closing_missing_gates(self):
        with TemporaryDirectory() as tmp:
            root = Path(tmp)
            folder = root/"resolution"/"before"/"partial"
            folder.mkdir(parents=True)
            note = {"reason":"图标 <墨线>", "asset_sha256":"a"*64, "frame_sha256":"b"*64,
                    "evidence":{"file":"crop.png", "sha256":"c"*64}}
            (folder/"report.json").write_text(json.dumps({"status":"PARTIAL", "resolved":{"upscale":note, "old":"legacy"}}))
            review = Review(root,root/"out","partial","missing")
            result = review.build()
            html = (review.out/"index.html").read_text("utf-8")
            self.assertEqual((result["expected"],result["paired"]),(243,0))
            self.assertTrue(result["issues"])
            self.assertIn("upscale → 图标 &lt;墨线&gt;",html)
            self.assertIn("crop.png",html)
            self.assertIn("c"*64,html)
            self.assertIn("old → legacy",html)
            self.assertNotIn("C56 同一实例成长 ·",html)

    def test_growth_supplement_needs_eight_bound_frames_and_keeps_pairs_separate(self):
        with TemporaryDirectory() as tmp:
            root = Path(tmp)
            size = "1280x720"
            xml = root/"run.xml"
            name = ALBUM_CASES["c56-tour"]
            xml.write_text(f'<test-run><test-case name="{name}" result="Passed" start-time="2026-12-01 23:00:00Z" '
                           'end-time="2026-12-01 23:00:15Z"/></test-run>')
            phase = {"assemblies":[{"name":"DiceCraft.Runtime", "mvid":"runtime", "dllSha256":"a"*64},
                                   {"name":"DiceCraft.PlayModeTests", "mvid":"tests", "dllSha256":"b"*64}],
                     "files":[{"path":"DicePrototype/Assets/Game/Data/P0Config.json","sha256":"c"*64},
                              {"path":"DicePrototype/Assets/Resources/Data/CardText114.json","sha256":"d"*64}]}
            xml.with_suffix(".binding.json").write_text(json.dumps({"started":phase, "finished":phase,
                "report":{"path":str(xml),"sha256":sha256(xml.read_bytes()).hexdigest()}}))
            folder = root/"c56-tour"/size/"20261201T230002000Z"
            folder.mkdir(parents=True)
            frames = []
            for branch,amount in (("control","+1"), ("grown","+1.4")):
                for view in ("table","shop","hover","result"):
                    png = folder/f"{branch}-{view}.png"
                    Image.new("RGB",(1280,720)).save(png)
                    frames.append({"branch":branch,"view":view,"file":png.name,"sha256":sha256(png.read_bytes()).hexdigest(),
                        "runId":"one","instanceId":"ITEM_00001","acquiredSerial":1,
                        "growth":0 if branch=="control" else 40,"currentHundredths":100 if branch=="control" else 140,
                        "label":("加成 " if view in ("table","hover") else "")+amount,
                        "growthLabel":"已成长 +0" if branch=="control" else "已成长 +0.4"})
            meta = {"width":1280,"height":720,"completed":True,"test":name,"runtimeMvid":"runtime","testsMvid":"tests",
                    "runtimeHash":"a"*64,"testHash":"b"*64,"configHash":"c"*64,"cardTextHash":"d"*64,"frames":frames}
            (folder/"manifest.json").write_text(json.dumps(meta))
            review = Review(root,root/"out","baseline","sample",{"growth":{size:str(xml)}})
            self.assertIn("8 张实拍",review.growth_supplement())
            (folder/"grown-result.png").write_bytes(b"changed")
            self.assertEqual(review.growth_supplement(),"")
            self.assertEqual(review.pairs,[])
            self.assertEqual(review.errors,[])
