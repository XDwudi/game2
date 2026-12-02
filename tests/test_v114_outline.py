import hashlib
from pathlib import Path
import tempfile
import unittest

from PIL import Image

from tools.v114_outline import measure_rows, transfer_table, verify


class NativeOutlineTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        folder = self.root / "outline" / "04-play-rolled"
        folder.mkdir(parents=True)
        # Synthetic coverage of black ink over white paper, with a linear-light MSAA resolve.
        # White reference stays white. The black reference and original black paint match.
        on = Image.new("RGB", (3,5), "white")
        for y, codes in enumerate(((255,255,255),(188,255,255),(188,188,255),(188,0,255),(0,0,255))):
            for x,code in enumerate(codes):
                on.putpixel((x,y),(code,code,code))
        paper = Image.new("RGB",on.size,"white")
        images = (on,paper,on,paper,on)
        sample = dict(coverageVersion=2, threshold=18, x=0,y=0,width=3,height=5, centerX=3,centerY=2,hitXMin=0,
                      screenRows=[0,1,2,3,4],colorSpace="Linear")
        for state,image in zip(("on","off","black","white","restored"),images):
            path = folder / (state+".png")
            image.save(path)
            sample[state+"Sha"] = hashlib.sha256(path.read_bytes()).hexdigest()
        on.save(self.root / "04-play-rolled.png")
        visible, widths, unstable, invalid = measure_rows(images,[4,3,2,1,0],transfer_table("Linear"))
        sample.update(lineWidths=visible,coverageWidths=widths,unstablePixels=unstable,invalidControlPixels=invalid)
        self.frame = dict(width=3,height=5,page="04-play-rolled",screenshotSha256=sample["onSha"],scale=1/3,outlineSample=sample,
                          outlinePixels=widths[2],outlineDesign=widths[2]*3,legacyOutlinePixels=2,legacyOutlineDesign=6)

    def test_linear_resolve_counts_two_half_pixels_as_one_and_keeps_zero_row(self):
        width, design = verify(self.root,self.frame)
        self.assertAlmostEqual(width,1,delta=.01)
        self.assertAlmostEqual(design,3,delta=.03)
        sample = self.frame["outlineSample"]
        self.assertEqual(sample["lineWidths"],[2,2,2,1,0])
        self.assertEqual(sample["coverageWidths"][-1],0)
        self.assertAlmostEqual(transfer_table("Linear")[188],.5,delta=.004)
        self.assertAlmostEqual(transfer_table("Gamma")[188],188/255)

    def test_changed_reference_png_and_changed_reported_width_are_rejected(self):
        self.frame["outlineSample"]["whiteSha"] = "0"*64
        with self.assertRaisesRegex(ValueError,"hash differs"):
            verify(self.root,self.frame)
        self.frame["outlineSample"]["whiteSha"] = self.frame["outlineSample"]["offSha"]
        self.frame["outlinePixels"] = 2
        with self.assertRaisesRegex(ValueError,"do not reproduce"):
            verify(self.root,self.frame)

    def test_visibility_and_restoration_are_independent_of_calibrated_width(self):
        sample = self.frame["outlineSample"]
        on = Image.new("RGB",(1,1),(100,100,100))
        off = Image.new("RGB",(1,1),(110,110,110))
        dark,bright = Image.new("RGB",(1,1),"black"),Image.new("RGB",(1,1),"white")
        counts,widths,unstable,invalid = measure_rows((on,off,dark,bright,off),[0],transfer_table(sample["colorSpace"]))
        self.assertEqual((counts,widths,unstable,invalid),([0],[1],1,0))
        self.assertTrue(measure_rows((on,dark,bright,dark,on),[0],transfer_table("Gamma"))[3])
