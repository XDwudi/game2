import unittest

from PIL import Image

from tools.art_v114.menu_floor import check_floor, physical_corners


class MenuTrayFloorTests(unittest.TestCase):
    def setUp(self):
        self.art = Image.new("RGBA", (10, 10), (80, 50, 30, 255))
        self.corners = [(1, 1), (8, 1), (8, 8), (1, 8)]

    def test_density_maps_the_same_design_floor_to_native_pixels(self):
        corners = [{"x": 314, "y": 526}, {"x": 1030, "y": 892}]
        self.assertEqual(physical_corners((1060, 552), corners), [(224, 102), (940, 468)])
        self.assertEqual(physical_corners((1325, 690), corners), [(280, 127.5), (1175, 585)])
        with self.assertRaisesRegex(ValueError, "aspect ratio"):
            physical_corners((1325, 691), corners)

    def test_all_floor_pixels_are_checked(self):
        self.assertEqual(check_floor(self.art, self.corners)["coveredPixels"], 64)
        self.art.putpixel((4, 4), (0, 0, 0, 0))
        with self.assertRaisesRegex(ValueError, "transparent"):
            check_floor(self.art, self.corners)

    def test_crossing_and_out_of_image_annotations_are_rejected(self):
        for corners in ([self.corners[i] for i in [0, 2, 1, 3]], [(0, 0), (10, 0), (8, 8), (0, 8)]):
            with self.subTest(corners=corners), self.assertRaises(ValueError):
                check_floor(self.art, corners)
