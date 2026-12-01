import unittest

from PIL import Image

from tools.art_v114.menu_floor import check_floor


class MenuTrayFloorTests(unittest.TestCase):
    def setUp(self):
        self.art = Image.new("RGBA", (10, 10), (80, 50, 30, 255))
        self.corners = [(1, 1), (8, 1), (8, 8), (1, 8)]

    def test_all_floor_pixels_are_checked(self):
        self.assertEqual(check_floor(self.art, self.corners)["coveredPixels"], 64)
        self.art.putpixel((4, 4), (0, 0, 0, 0))
        with self.assertRaisesRegex(ValueError, "transparent"):
            check_floor(self.art, self.corners)

    def test_crossing_and_out_of_image_annotations_are_rejected(self):
        for corners in ([self.corners[i] for i in [0, 2, 1, 3]], [(0, 0), (10, 0), (8, 8), (0, 8)]):
            with self.subTest(corners=corners), self.assertRaises(ValueError):
                check_floor(self.art, corners)
