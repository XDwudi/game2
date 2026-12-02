import hashlib
import json
from pathlib import Path
import tempfile
import unittest

from PIL import Image
from tools import v114_resolution as res


class SamplingDispositionTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.files = []
        self.entries = {}
        for i, cid in enumerate(["C48", *res.IDS]):
            guid = format(i+20, "032x")
            name = "illustration_"+cid.lower()
            path = "Assets/Art/Test/"+name+".png"
            self.store("DicePrototype/"+path, b"fixture/"+cid.encode())
            self.store("DicePrototype/"+path+".meta", ("guid: "+guid+"\n").encode())
            self.entries[cid] = dict(path="HUD/Card/Icon_"+cid, texture=name, sprite=name, mipCount=1, downsample=3.,
                                     upsample=1/3, assetGuid=guid, spriteGuid=guid, textureKind="texture", assetPath=path)
        guids = [row["assetGuid"] for row in self.entries.values()]
        scene = "  contentIcons:\n" + "".join("  - {fileID: 123, guid: "+guid+", type: 3}\n" for guid in guids)
        self.store("DicePrototype/Assets/Game/Scenes/Bootstrap.unity", (scene+"  next: true\n").encode())
        cfg = {"controllers": [{"id":cid} for cid in self.entries]}
        self.store("DicePrototype/Assets/Game/Data/P0Config.json", json.dumps(cfg).encode())
        self.binding = {"started":{"files":self.files},"finished":{"files":self.files}}
        self.assets=res.SamplingAssets(self.root,self.binding,None)
        self.frame_hash="2"*64

    def store(self,path,data):
        file=self.root/path
        file.parent.mkdir(parents=True,exist_ok=True)
        file.write_bytes(data)
        self.files.append(dict(path=path,sha256=hashlib.sha256(data).hexdigest()))

    def run_frame(self,images,policy="cp1",phase="after",page="10-shop",notes=None,issues=None,assets=None):
        if issues is None:
            issues=[]
            for image in images:
                if image["downsample"]>2.001 and image["mipCount"]<=1:issues.append("RES05 downsample "+image["path"])
                if image["upsample"]>1.251:issues.append("RES05 upscale "+image["path"])
        summary=dict(integrity=[],findings=[],pending_content=[],resolved={})
        frame=dict(images=images,issues=issues,screenshotSha256=self.frame_hash)
        rows=res.sample_findings(frame,"1280x720",page,phase,policy,assets or self.assets,notes or {},self.root,summary)
        return summary,rows

    def test_bound_non_sample_can_only_wait_in_cp1_after(self):
        image=self.entries["C48"]
        for policy,phase,may_wait in (("cp1","after",True),("cp1","before",False),("freeze","after",False)):
            with self.subTest(policy=policy,phase=phase):
                s,rows=self.run_frame([image,image],policy,phase)
                self.assertEqual(len(s["pending_content"]),2 if may_wait else 0)
                self.assertEqual(len(s["findings"]),0 if may_wait else 2)
                self.assertEqual([r["frame_sha256"] for r in rows],[self.frame_hash]*2)
                self.assertEqual(rows[1]["index"],1)

    def test_ui_and_wrong_asset_or_sprite_guid_never_defer(self):
        i=self.entries["C48"]
        for change in (dict(sprite="ui_button"),dict(texture="ui_button"),dict(assetGuid="a"*32),
                       dict(spriteGuid="b"*32),dict(assetPath="Assets/Other/"+i["texture"]+".png"),dict(assetGuid="")):
            with self.subTest(change=change):
                s,_=self.run_frame([dict(i,**change)])
                self.assertEqual(s["pending_content"],[])
                self.assertTrue(s["findings"])

    def test_gallery_must_bind_the_selected_themes_own_sprite(self):
        image = self.entries["C02"]
        asset = "Assets/Resources/Themes/swiss/Art/illustration_C02.png"
        guid = "e" * 32
        self.store("DicePrototype/" + asset, b"swiss picture")
        self.store("DicePrototype/" + asset + ".meta", ("guid: " + guid + "\n").encode())
        swiss = res.SamplingAssets(self.root, self.binding, None, "swiss")
        themed = dict(image, assetPath=asset, spriteGuid=guid, assetGuid=guid,
                      sprite="illustration_C02", texture="illustration_C02")
        self.assertEqual(swiss.identify(themed)["contentId"], "C02")
        self.assertNotIn("contentId", swiss.identify(image))
        wrong_theme = res.SamplingAssets(self.root, self.binding, None, "glass")
        self.assertNotIn("contentId", wrong_theme.identify(themed))

    def test_legacy_measurements_remain_listed_without_a_guessed_identity(self):
        i=self.entries["C48"]
        old={k:v for k,v in i.items() if k not in ("assetPath","assetGuid","textureKind","spriteGuid")}
        for phase in ("before","after"):
            s,rows=self.run_frame([old],phase=phase)
            self.assertEqual(len(rows),1)
            self.assertEqual(rows[0]["identity"]["kind"],"unverified")
            self.assertTrue(s["findings"])
            self.assertEqual(bool(s["integrity"]),phase=="after")

    def test_after_sample_needs_real_mips_even_below_ratio_limit(self):
        rows=[dict(self.entries[cid],path="HUD/ArtSample114/Sample_"+cid,downsample=1.25,mipCount=4) for cid in res.IDS]
        s,_=self.run_frame(rows,page="14-illustrations")
        self.assertFalse(s["findings"] or s["integrity"])
        rows[2]["mipCount"]=1
        s,_=self.run_frame(rows,page="14-illustrations")
        self.assertTrue(any("no mip chain" in x for x in s["findings"]))
        rows[2]=dict(self.entries["C48"],path=rows[2]["path"])
        s,_=self.run_frame(rows,page="14-illustrations")
        self.assertTrue(s["integrity"])

    def test_removed_warning_is_flagged_and_binding_mutation_does_not_grant_exception(self):
        i=self.entries["C48"]
        s,_=self.run_frame([i],issues=[])
        self.assertTrue(s["integrity"])
        modified=json.loads(json.dumps(self.binding))
        next(r for r in modified["finished"]["files"] if r["path"].endswith("illustration_c48.png.meta"))["sha256"]="0"*64
        s,_=self.run_frame([i],assets=res.SamplingAssets(self.root,modified,None))
        self.assertFalse(s["pending_content"])
        self.assertTrue(s["integrity"])

    def test_upscale_needs_hash_bound_real_image_and_explanation(self):
        i=dict(self.entries["C48"],downsample=.5,upsample=2.,mipCount=4)
        key="1280x720/10-shop/RES05 upscale "+i["path"]
        image=self.root/"capture.png"
        Image.new("RGB",(8,4),(128,110,90)).save(image)
        source=self.assets.identify(i)["sourceSHA256"]
        valid=dict(reason="Checked the larger authored source against this rendered crop.",
                   asset_sha256=source,frame_sha256=self.frame_hash,evidence=dict(file="capture.png",sha256=res.hashfile(image)))
        for note,passed in ((valid,True),("accepted",False),(dict(valid,frame_sha256="0"*64),False),
                            (dict(valid,evidence=dict(file="missing.png",sha256="0"*64)),False)):
            s,_=self.run_frame([i],notes={key:note})
            self.assertEqual(key in s["resolved"],passed)
            self.assertEqual(key in s["findings"],not passed)


class VisualAssertionReportTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.file = Path(self.tmp.name) / "result.xml"
        self.frames = {page: {"issues": []} for page in res.PAGES}
        self.frames["00-menu"]["issues"] = ["RES02 header 9px", "RES05 upscale tray"]
        self.frames["10-shop"]["issues"] = ["RES06 edge 3px"]
        self.launch = {"phase": "after", "counts": [0, 1, 0, 0], "exit": 2,
                       "evidence": {"xml": str(self.file), "result": "Failed"}}

    def result(self, messages, size="1280x720", name=res.TEST):
        from xml.etree import ElementTree as ET
        xml = ET.Element("test-run")
        test = ET.SubElement(xml, "test-case", name=name, result="Failed")
        ET.SubElement(ET.SubElement(test, "failure"), "message").text = (
            "\n".join(messages) + "\n  Expected: <empty>\n  But was: a collection")
        ET.ElementTree(xml).write(self.file, encoding="utf-8")
        return res.failed_visual_assertion(self.launch, self.frames, size)

    def test_only_full_strict_measurement_is_a_quality_failure(self):
        self.assertTrue(self.result(["10-shop: RES06 edge 3px", "00-menu: RES02 header 9px"]))
        self.assertTrue(self.result(["00-menu: RES02 header 9px"], "1920x1080"))
        self.assertFalse(self.result(["00-menu: RES02 header 9px"]))
        self.assertFalse(self.result(["00-menu: RES05 upscale tray"], "1920x1080"))
        self.assertFalse(self.result(["00-menu: RES02 header 9px"], "1920x1080", "UnrelatedTest"))
        del self.frames["14-illustrations"]
        self.assertFalse(self.result(["00-menu: RES02 header 9px"], "1920x1080"))

    def test_unexpected_process_or_assertion_remains_an_integrity_error(self):
        self.assertFalse(self.result(["Something else failed"], "1920x1080"))
        self.launch["exit"] = 5
        self.assertFalse(self.result(["00-menu: RES02 header 9px"], "1920x1080"))

    def test_nunit_truncation_must_match_observations_with_multiplicity(self):
        self.frames["00-menu"]["issues"] = ["RES02 text " + str(i) for i in range(110)]
        rows = ["00-menu: " + row for row in self.frames["00-menu"]["issues"]]
        self.assertTrue(self.result(rows[10:], "1920x1080"))
        self.assertFalse(self.result([rows[0]] * 100, "1920x1080"))
