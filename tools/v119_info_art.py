#!/usr/bin/env python3
"""V1.1.9: the pictures of the information sheets (docs/specs/v119/DEV_PLAN.md, C and D).

  icons   one white glyph per rule word, drawn from fixed shapes at 16 times the size and reduced; the game tints them, so one
          set serves every style.
  faces   the flat die face (body and edge) of the small face strips, white, tinted by the game.
  dice    the example dice of the hands and the cards, drawn: a large face with large pips, an ink outline and lit sides, in
          the six styles' materials. (The game's own die rendered at this size had small pips and pale edges on paper.)

  blocks  the block surface of the five other styles with a short middle, cut from the style's own ui_frame_block.

  python tools/v119_info_art.py icons
  python tools/v119_info_art.py faces
  python tools/v119_info_art.py dice
  python tools/v119_info_art.py blocks
  python tools/v119_info_art.py check      every file is there, with its .meta, and as this script draws it

Everything goes to DicePrototype/Assets/Resources/Info119. The .meta files are written here: sprites, bilinear with mipmaps."""
from __future__ import annotations

import argparse
import hashlib
import io
import math
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "DicePrototype/Assets/Resources/Info119"
STYLES = ("default", "swiss", "comic", "sancai", "deco", "glass")
S = 16          # drawing scale: 64 units -> 1024
SIZE = 128      # icon size in the project

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 1
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 2
    aniso: 1
    mipBias: -0.5
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 0
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: {ppu}
  spriteBorder: {{x: {b}, y: {b}, z: {b}, w: {b}}}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationMethod: 0
  spriteTessellationDetail: -1
  spriteGeometrySubdivision: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: 5e97eb03825dee720800000000000000
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""
FOLDER = """fileFormatVersion: 2
guid: {guid}
folderAsset: yes
DefaultImporter:
  externalObjects: {{}}
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def guid(path: Path) -> str:
    return hashlib.md5(("v119:" + path.relative_to(ROOT).as_posix()).encode()).hexdigest()


def meta(path: Path, ppu: int = 100, border: int = 0) -> bytes:
    return META.format(guid=guid(path), ppu=ppu, b=border).encode()


def folders() -> dict[Path, bytes]:
    out = {}
    for name in ("", "Icons", "Faces", "Dice", *("Dice/" + s for s in STYLES), "Blocks", *("Blocks/" + s for s in STYLES[1:])):
        folder = OUT / name if name else OUT
        out[folder.with_name(folder.name + ".meta")] = FOLDER.format(guid=guid(folder)).encode()
    return out


# ------------------------------------------------------------------ glyphs
class Pen:
    """White shapes on nothing; cut() takes shapes out again. Units run from 0 to 64."""

    def __init__(self) -> None:
        self.mask = Image.new("L", (64 * S, 64 * S), 0)
        self.d = ImageDraw.Draw(self.mask)
        self.ink = 255

    def cut(self) -> "Pen":
        self.ink = 0
        return self

    def add(self) -> "Pen":
        self.ink = 255
        return self

    def poly(self, *pts) -> "Pen":
        self.d.polygon([(x * S, y * S) for x, y in pts], fill=self.ink)
        return self

    def round_poly(self, r: float, *pts) -> "Pen":
        """A polygon with round corners: the outline drawn with a round pen."""
        self.poly(*pts)
        return self.line(2 * r, *pts, pts[0], pts[1])

    def line(self, w: float, *pts) -> "Pen":
        p = [(x * S, y * S) for x, y in pts]
        self.d.line(p, fill=self.ink, width=int(w * S), joint="curve")
        r = w * S / 2
        for x, y in p:
            self.d.ellipse((x - r, y - r, x + r, y + r), fill=self.ink)
        return self

    def dot(self, x: float, y: float, r: float) -> "Pen":
        self.d.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), fill=self.ink)
        return self

    def oval(self, x0, y0, x1, y1) -> "Pen":
        self.d.ellipse((x0 * S, y0 * S, x1 * S, y1 * S), fill=self.ink)
        return self

    def ring(self, x, y, r, w) -> "Pen":
        self.d.ellipse(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), outline=self.ink, width=int(w * S))
        return self

    def arc(self, x, y, r, w, a0, a1) -> "Pen":
        """Degrees clockwise from three o'clock; round ends."""
        self.d.arc(((x - r) * S, (y - r) * S, (x + r) * S, (y + r) * S), a0, a1, fill=self.ink, width=int(w * S))
        m = r - w / 2
        for a in (a0, a1):
            self.dot(x + m * math.cos(math.radians(a)), y + m * math.sin(math.radians(a)), w / 2)
        return self

    def box(self, x0, y0, x1, y1, r) -> "Pen":
        self.d.rounded_rectangle((x0 * S, y0 * S, x1 * S, y1 * S), r * S, fill=self.ink)
        return self

    def frame(self, x0, y0, x1, y1, r, w) -> "Pen":
        self.d.rounded_rectangle((x0 * S, y0 * S, x1 * S, y1 * S), r * S, outline=self.ink, width=int(w * S))
        return self

    def stamp(self, other: "Pen", angle: float = 0, dx: float = 0, dy: float = 0, scale: float = 1) -> "Pen":
        m = other.mask
        if scale != 1:
            n = int(64 * S * scale)
            small = m.resize((n, n), Image.LANCZOS)
            m = Image.new("L", m.size, 0)
            m.paste(small, ((64 * S - n) // 2, (64 * S - n) // 2))
        if angle:
            m = m.rotate(angle, Image.BICUBIC)
        m = ImageChops.offset(m, int(dx * S), int(dy * S))
        self.mask.paste(self.ink, (0, 0), m)
        self.d = ImageDraw.Draw(self.mask)
        return self


def arrow_head(p: Pen, x, y, angle, size) -> Pen:
    a = math.radians(angle)
    pts = [(x + size * math.cos(a), y + size * math.sin(a))]
    for t in (130, -130):
        b = a + math.radians(t)
        pts.append((x + size * math.cos(b), y + size * math.sin(b)))
    return p.round_poly(1.2, *pts)


def pips(p: Pen, n: int, cx, cy, step, r) -> Pen:
    at = {1: [(0, 0)], 2: [(-1, 1), (1, -1)], 3: [(-1, 1), (0, 0), (1, -1)], 4: [(-1, -1), (1, -1), (-1, 1), (1, 1)],
          5: [(-1, -1), (1, -1), (-1, 1), (1, 1), (0, 0)], 6: [(-1, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (1, 1)]}[n]
    for x, y in at:
        p.dot(cx + x * step, cy + y * step, r)
    return p


def star(points: int, outer: float, inner: float, cx=32, cy=32, turn=-90):
    out = []
    for i in range(points * 2):
        r = outer if i % 2 == 0 else inner
        a = math.radians(turn + i * 180 / points)
        out.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return out


def glyphs() -> dict[str, Pen]:
    g: dict[str, Pen] = {}

    def new(name: str) -> Pen:
        g[name] = Pen()
        return g[name]

    # what a hand is worth
    pips(new("base").box(8, 8, 56, 56, 11).cut(), 5, 32, 32, 12.5, 4.9)
    new("add").line(11, (32, 12), (32, 52)).line(11, (12, 32), (52, 32))
    new("mult").line(11, (16, 16), (48, 48)).line(11, (48, 16), (16, 48))
    p = new("hand")
    for x, y, n in ((32, 19, 1), (18, 44, 3), (46, 44, 2)):
        p.add().box(x - 12, y - 12, x + 12, y + 12, 5.5)
        pips(p.cut(), n, x, y, 5, 2.7)
    p = new("again").arc(32, 32, 23, 7, 200, 325).arc(32, 32, 23, 7, 20, 145)
    arrow_head(arrow_head(p, 50, 22, 62, 9.5), 14, 42, 242, 9.5)
    new("coin").dot(32, 32, 25).cut().ring(32, 32, 19.5, 2.6).box(26.5, 26.5, 37.5, 37.5, 1.5)
    new("tag").round_poly(3, (11, 30), (30, 11), (52, 13), (53, 34), (34, 53)).cut().dot(43, 22, 4.6)
    # how it changes
    p = new("grow").line(6, (32, 55), (32, 27))
    leaf = Pen().oval(8, 18, 34, 38)
    p.stamp(leaf, -28, 0, -5).stamp(Pen().oval(30, 12, 58, 33), 30, 0, -1)
    p.cut().line(2.2, (19, 21), (31, 30)).line(2.2, (33, 27), (47, 16))
    p.add().line(6, (20, 55), (44, 55))
    new("shrink").line(8, (32, 10), (32, 40)).round_poly(2, (15, 34), (49, 34), (32, 54))
    new("cap").line(7, (12, 11), (52, 11)).line(8, (32, 30), (32, 53)).round_poly(2, (17, 36), (47, 36), (32, 21))
    # when and when not
    new("clock").ring(32, 32, 25, 6.5).line(6, (32, 18), (32, 33), (42, 39))
    new("ban").ring(32, 32, 25, 7).line(7, (16, 16), (48, 48))
    new("target").ring(32, 32, 25, 6).ring(32, 32, 14, 5.5).dot(32, 32, 4.5)
    new("info").dot(32, 32, 25).cut().dot(32, 19.5, 4.2).line(7, (32, 31), (32, 46))
    new("check").line(10, (13, 34), (27, 47), (51, 18))
    new("cross").line(10, (17, 17), (47, 47)).line(10, (47, 17), (17, 47))
    # a card and what is on it
    new("unique").round_poly(2, (10, 46), (8, 19), (21, 30), (32, 12), (43, 30), (56, 19), (54, 46)).cut().line(3.4, (8, 40), (56, 40)).add().box(9, 42, 55, 54, 3).cut().dot(32, 30, 0.1)
    p = new("diamond").round_poly(2, (19, 11), (45, 11), (57, 27), (32, 55), (7, 27))
    p.cut().line(2.8, (7, 27), (57, 27)).line(2.8, (22, 27), (32, 53)).line(2.8, (42, 27), (32, 53)).line(2.8, (22, 27), (28, 12)).line(2.8, (42, 27), (36, 12))
    p = new("merge").box(8, 8, 35, 42, 5)
    p.cut().box(24, 17, 60, 60, 8)
    p.add().box(28, 21, 56, 56, 5).cut().line(5, (42, 30), (42, 47)).line(5, (33.5, 38.5), (50.5, 38.5))
    p = new("enchant")
    p.poly(*star(4, 27, 8.5, 27, 35)).poly(*star(4, 13.5, 4.5, 50, 14))
    p = new("grew").poly(*star(4, 1, 1))
    del g["grew"]
    new("trait").round_poly(2, (20, 34), (14, 57), (24, 52), (31, 57), (32, 38)).round_poly(2, (44, 34), (50, 57), (40, 52), (33, 57), (32, 38)).cut().dot(32, 25, 23).add().dot(32, 25, 19.5).cut().poly(*star(5, 12.5, 5.4, 32, 26))
    new("card").box(13, 6, 51, 58, 6).cut().poly(*star(5, 13.5, 6, 32, 31)).dot(20, 13, 2.6).dot(44, 51, 2.6)
    p = new("slot").box(5, 15, 21, 49, 4).box(24, 15, 40, 49, 4).frame(43, 15, 59, 49, 4, 4)
    p = new("copy").frame(9, 9, 41, 41, 6, 6)
    p.cut().box(20, 20, 60, 60, 8).add().box(24, 24, 55, 55, 6)
    new("star").round_poly(2, *star(5, 25, 11, 32, 34))
    # dice
    p = new("dice").round_poly(3, (32, 8), (54, 19), (54, 45), (32, 56), (10, 45), (10, 19))
    p.cut().line(3.2, (10, 19), (32, 30), (54, 19)).line(3.2, (32, 30), (32, 57)).oval(27.5, 16, 36.5, 21.5)
    p.oval(18.5, 33, 24, 42).oval(38.5, 28.5, 43.5, 36.5).oval(44.5, 38, 49.5, 46)
    pips(new("face").frame(8, 8, 56, 56, 11, 6.5), 3, 32, 32, 10, 4.6)
    new("weight").ring(32, 15, 9.5, 5).round_poly(3, (20, 25), (44, 25), (53, 53), (11, 53)).cut().line(5, (23, 43), (41, 43))
    p = new("roll")
    die = Pen().box(14, 14, 50, 50, 9)
    pips(die.cut(), 2, 32, 32, 8, 4.4)
    p.stamp(die, -18, 6, 5, .98).arc(35, 36, 31, 4.6, 185, 232).arc(35, 36, 22 + 17, 4.6, 200, 222)
    new("submit").line(8, (32, 38), (32, 20)).round_poly(2, (17, 25), (47, 25), (32, 8)).line(7.5, (10, 38), (10, 54), (54, 54), (54, 38))
    p = new("lock").arc(32, 25, 15.5, 6.5, 180, 360).line(6.5, (19.8, 25), (19.8, 32)).line(6.5, (44.2, 25), (44.2, 32)).box(11, 29, 53, 57, 6)
    p.cut().dot(32, 40, 4.4).line(4, (32, 41), (32, 49))
    p = new("undo").line(7.5, (18, 22), (38, 22)).arc(38, 36.5, 18.2, 7.5, 270, 90 + 360).line(7.5, (38, 51), (24, 51)).round_poly(2, (23, 9), (23, 35), (8, 22))
    p = new("drop").dot(32, 39, 18).round_poly(1.5, (32, 6), (16.4, 31), (47.6, 31)).cut().arc(32, 39, 12.5, 3.6, 95, 170)
    p = new("gold").poly(*star(4, 1, 1))
    g["gold"] = Pen().box(8, 8, 56, 56, 9).cut().poly(*star(4, 20, 6.5, 32, 32))
    p = new("glass").round_poly(3, (12, 10), (53, 13), (50, 53), (10, 50)).cut().line(3.2, (36, 9), (29, 26), (38, 33), (26, 56)).line(3, (29, 26), (10, 22)).line(3, (38, 33), (54, 37))
    p = new("pool").d
    p = g["pool"]
    p.round_poly(3, (7, 34), (57, 34), (48, 55), (16, 55))
    small = Pen().box(19, 19, 45, 45, 6)
    pips(small.cut(), 2, 32, 32, 6, 3.4)
    p.cut().box(19, 5, 47, 31, 6).add().stamp(small, 10, 1, -14.5, .92)
    # the run
    new("bag").round_poly(4, (22, 24), (42, 24), (53, 45), (45, 54), (19, 54), (11, 45)).line(6, (21, 18), (43, 18)).round_poly(2, (22, 15), (18, 8), (28, 11), (36, 11), (46, 8), (42, 15)).cut().dot(32, 39, 7.5).add().dot(32, 39, 3.6)
    p = new("tool")
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        p.line(10, (32 + 17 * math.cos(a), 32 + 17 * math.sin(a)), (32 + 22 * math.cos(a), 32 + 22 * math.sin(a)))
    p.dot(32, 32, 19).cut().dot(32, 32, 8.5)
    new("shop").round_poly(2, (12, 10), (52, 10), (58, 26), (6, 26)).cut().line(2.6, (23, 8), (20, 28)).line(2.6, (41, 8), (44, 28)).add().line(5, (10, 28), (10, 54)).line(5, (54, 28), (54, 54)).box(8, 48, 56, 57, 2).box(20, 34, 32, 50, 2).box(38, 34, 48, 43, 2)
    new("book").round_poly(2, (7, 13), (24, 10), (30, 15), (30, 55), (23, 50), (7, 52)).round_poly(2, (57, 13), (40, 10), (34, 15), (34, 55), (41, 50), (57, 52)).cut().line(3, (13, 23), (24, 21)).line(3, (13, 33), (24, 31)).line(3, (51, 23), (40, 21)).line(3, (51, 33), (40, 31))
    new("boss").round_poly(2, (14, 24), (6, 7), (24, 14)).round_poly(2, (50, 24), (58, 7), (40, 14)).round_poly(4, (14, 20), (32, 13), (50, 20), (48, 43), (32, 56), (16, 43)).cut().round_poly(1.2, (19, 28), (29, 33), (21, 36)).round_poly(1.2, (45, 28), (35, 33), (43, 36)).line(3.2, (26, 45), (38, 45))
    new("flag").line(6.5, (15, 8), (15, 57)).round_poly(2, (19, 10), (53, 13), (43, 24), (53, 36), (19, 36))
    new("shield").round_poly(3, (32, 8), (53, 15), (50, 40), (32, 56), (14, 40), (11, 15)).cut().line(6, (22, 31), (30, 39), (43, 23))
    new("endless").arc(20, 32, 15, 7, 45, 315).arc(44, 32, 15, 7, -135, 135).line(7, (28.1, 24), (35.9, 40)).line(7, (28.1, 40), (35.9, 24))
    new("order").line(7.5, (8, 32), (42, 32)).round_poly(2, (38, 17), (57, 32), (38, 47))
    p = new("random").arc(32, 23, 16.5, 8, 180, 400).line(8, (40.5, 33), (32, 41)).dot(32, 54, 5)
    p = new("seed").round_poly(2, (32, 9), (50, 30), (43, 50), (32, 55), (21, 50), (14, 30)).cut().line(3.2, (32, 24), (32, 55)).line(3.2, (32, 40), (41, 31))
    new("gift").box(8, 24, 56, 35, 3).box(12, 37, 52, 57, 3).cut().line(5, (32, 22), (32, 60)).add().line(5, (32, 22), (22, 9), (14, 14), (18, 21), (32, 22), (42, 9), (50, 14), (46, 21), (32, 22))
    new("up").line(8, (32, 53), (32, 24)).round_poly(2, (15, 29), (49, 29), (32, 10))
    return g


def icon_files() -> dict[Path, bytes]:
    out = {}
    for name, pen in sorted(glyphs().items()):
        small = pen.mask.resize((SIZE, SIZE), Image.LANCZOS)
        picture = Image.new("RGBA", small.size, (255, 255, 255, 0))
        picture.putalpha(small)
        path = OUT / "Icons" / f"i_{name}.png"
        out[path] = png(picture)
        out[path.with_name(path.name + ".meta")] = meta(path)
    return out


# ------------------------------------------------------------------ the flat die face
def face_files() -> dict[Path, bytes]:
    """face_body: a lit, round-cornered face with a darker lower lip, tinted by the paper colour. face_edge: its line,
    face_edge_small: the same line, wider, for a face of about 20 pixels (a line of half a pixel is only a grey haze).
    face_rim: a thick rim for a gold face. All are 128 square."""
    n, k = 128, 8
    big = n * k

    def shape(inset: float, radius: float, dy: float = 0) -> Image.Image:
        m = Image.new("L", (big, big), 0)
        ImageDraw.Draw(m).rounded_rectangle((inset * k, inset * k, (n - inset) * k, (n - inset + dy) * k), radius * k, fill=255)
        return m

    whole = shape(3, 26)
    top = shape(7, 23, -6)
    body = Image.new("RGB", (big, big), (196, 196, 196))
    # A soft fall of light over the top face: white in the upper left, a little grey in the lower right.
    grad = Image.new("L", (64, 64))
    grad.putdata([int(255 - 16 * (x + y) / 126) for y in range(64) for x in range(64)])
    grad = grad.resize((big, big), Image.BICUBIC)
    body.paste(Image.merge("RGB", (grad, grad, grad)), (0, 0), top.filter(ImageFilter.GaussianBlur(1.2 * k)))
    lit = body.convert("RGBA")
    lit.putalpha(whole)
    edge = ImageChops.subtract(whole, shape(7.5, 22))
    small = ImageChops.subtract(shape(2, 27), shape(10.5, 20))
    rim = ImageChops.subtract(shape(7, 23), shape(17, 15))
    out = {}
    for name, picture in (("face_body", lit), ("face_edge", white(edge)), ("face_edge_small", white(small)), ("face_rim", white(rim))):
        path = OUT / "Faces" / f"{name}.png"
        out[path] = png(picture.resize((n, n), Image.LANCZOS))
        out[path.with_name(path.name + ".meta")] = meta(path)
    return out


def white(mask: Image.Image) -> Image.Image:
    picture = Image.new("RGBA", mask.size, (255, 255, 255, 0))
    picture.putalpha(mask)
    return picture


# ------------------------------------------------------------------ the example dice
D = 168         # size of a die picture; the die itself fills 13..155
K = 8           # drawing scale of the dice
PIP = {"red": (193, 48, 44), "blue": (28, 110, 156)}
# paper: the lit face; right, under: the two sides; ink: the outline and its width; light: the bevel along the face
MATERIAL = {
    "default": dict(face=(253, 245, 224), right=(222, 201, 156), under=(190, 163, 114), ink=(24, 42, 46), w=5.0, light=(255, 253, 243)),
    "swiss": dict(face=(255, 255, 255), right=(214, 217, 220), under=(176, 181, 186), ink=(17, 17, 17), w=4.0, light=(255, 255, 255)),
    "comic": dict(face=(255, 250, 232), right=(240, 215, 160), under=(222, 178, 110), ink=(16, 14, 22), w=7.0, light=(255, 255, 255)),
    "sancai": dict(face=(252, 240, 214), right=(205, 142, 78), under=(163, 97, 46), ink=(68, 38, 22), w=4.6, light=(255, 251, 238)),
    "deco": dict(face=(250, 241, 222), right=(196, 172, 128), under=(150, 122, 80), ink=(22, 24, 34), w=4.6, light=(255, 250, 236)),
    "glass": dict(face=(250, 253, 253), right=(196, 218, 222), under=(152, 186, 194), ink=(26, 56, 66), w=4.6, light=(255, 255, 255)),
}
SPOTS = {1: ((0, 0),), 2: ((1, -1), (-1, 1)), 3: ((1, -1), (0, 0), (-1, 1)), 4: ((-1, -1), (1, -1), (-1, 1), (1, 1)),
         5: ((-1, -1), (1, -1), (0, 0), (-1, 1), (1, 1)), 6: ((-1, -1), (1, -1), (-1, 0), (1, 0), (-1, 1), (1, 1))}


def mask() -> Image.Image:
    return Image.new("L", (D * K, D * K), 0)


def scaled(points):
    return [(x * K, y * K) for x, y in points]


def mix(a, b, t: float):
    return tuple(round(x + (y - x) * t) for x, y in zip(a, b))


def lit(top, bottom) -> Image.Image:
    """A fall of light from the upper left to the lower right."""
    small = Image.new("RGB", (64, 64))
    small.putdata([mix(top, bottom, ((x + y) / 126) ** 1.3) for y in range(64) for x in range(64)])
    return small.resize((D * K, D * K), Image.BICUBIC)


def pattern(style: str, picture: Image.Image, side: Image.Image, under: Image.Image, m: dict) -> None:
    """What makes the sides of a style its material."""
    if style == "comic":
        dots = mask(); pen = ImageDraw.Draw(dots); step = 7.0
        for j in range(30):
            for i in range(30):
                x, y = (i + (j % 2) * .5) * step, j * step * .866
                pen.ellipse(((x - 1.9) * K, (y - 1.9) * K, (x + 1.9) * K, (y + 1.9) * K), fill=255)
        picture.paste(mix(m["under"], m["ink"], .35), (0, 0), ImageChops.multiply(dots, ImageChops.lighter(side, under)))
    elif style == "glass":
        band = mask(); ImageDraw.Draw(band).polygon(scaled(((96, 168), (112, 168), (168, 112), (168, 96))), fill=150)
        picture.paste((255, 255, 255), (0, 0), ImageChops.multiply(band, ImageChops.lighter(side, under)))


def spot(picture: Image.Image, x: float, y: float, r: float, colour) -> None:
    """A pip: sunk into the face, dark at its upper left, with a small light at the lower right."""
    def disc(cx, cy, rr):
        m = mask(); ImageDraw.Draw(m).ellipse(((cx - rr) * K, (cy - rr) * K, (cx + rr) * K, (cy + rr) * K), fill=255); return m
    hole = disc(x, y, r)
    picture.paste((255, 255, 255), (0, 0), disc(x + 1.1, y + 1.3, r).point(lambda v: v * 7 // 10))
    picture.paste(mix(colour, (0, 0, 0), .34), (0, 0), hole)
    picture.paste(colour, (0, 0), ImageChops.multiply(hole, disc(x + 1.5, y + 1.7, r)))
    picture.paste(mix(colour, (255, 255, 255), .42), (0, 0), ImageChops.multiply(hole, disc(x + r * .34, y + r * .4, r * .26)))


def cube(style: str, colour, value: int) -> Image.Image:
    m = MATERIAL[style]; x0, y0, face, dx, dy, r, w = 13, 13, 117, 25, 25, 25, m["w"]

    def plate(inset: float, sx: float = 0, sy: float = 0, grow: float = 0) -> Image.Image:
        g = mask(); ImageDraw.Draw(g).rounded_rectangle(((x0 + inset + sx) * K, (y0 + inset + sy) * K, (x0 + face - inset + sx + grow) * K, (y0 + face - inset + sy + grow) * K), (r - inset) * K, fill=255); return g

    def body(inset: float) -> Image.Image:
        g = mask(); pen = ImageDraw.Draw(g); steps = dx * K
        for i in range(0, steps + 1, 2):
            sx, sy = i / K, i / K * dy / dx
            pen.rounded_rectangle(((x0 + inset + sx) * K, (y0 + inset + sy) * K, (x0 + face - inset + sx) * K, (y0 + face - inset + sy) * K), (r - inset) * K, fill=255)
        return g

    whole, inner = body(0), body(w)
    picture = Image.new("RGB", (D * K, D * K), m["ink"])
    corner = x0 + face - r * .29
    right = mask(); ImageDraw.Draw(right).polygon(scaled(((corner, corner), (corner + 60, corner + 60), (300, 300), (300, -20), (x0 + 60, -20))), fill=255)
    side = ImageChops.multiply(inner, right); under = ImageChops.multiply(inner, ImageChops.invert(right))
    picture.paste(lit(mix(m["right"], (255, 255, 255), .22), m["right"]), (0, 0), side)
    picture.paste(lit(m["under"], mix(m["under"], m["ink"], .16)), (0, 0), under)
    pattern(style, picture, side, under, m)
    if style == "sancai":
        # The pale glaze runs over the edge of the face in a band of its own.
        picture.paste(mix(m["under"], m["face"], .30), (0, 0), ImageChops.multiply(plate(w, 8.4, 8.4), inner))
        picture.paste(mix(m["right"], m["face"], .52), (0, 0), ImageChops.multiply(plate(w, 6.6, 6.6), inner))
    # The face: a crease in the ink's colour, the light along its edge, then the lit plane.
    picture.paste(mix(m["under"], m["ink"], .45), (0, 0), ImageChops.multiply(plate(w, 1.6, 1.6), inner))
    picture.paste(m["light"], (0, 0), plate(w))
    picture.paste(lit(mix(m["face"], (255, 255, 255), .5), mix(m["face"], m["right"], .18)), (0, 0), plate(w + 3, .8, .8))
    if style == "deco":
        ring = ImageChops.subtract(plate(w + 6), plate(w + 8.2)); picture.paste((190, 146, 62), (0, 0), ring)
    if style in ("glass", "sancai"):
        shine = mask(); ImageDraw.Draw(shine).rounded_rectangle((28 * K, 23 * K, 78 * K, 28 * K), 2.5 * K, fill=230); picture.paste((255, 255, 255), (0, 0), shine)
    c = x0 + face * .5 + .4; step = 28.5 if style == "deco" else 30.5
    for px, py in SPOTS[value]:
        spot(picture, c + px * step, c + py * step, 17.5 if value == 1 else 12.6 if value < 6 else 12.2, colour)
    out = picture.convert("RGBA"); out.putalpha(whole); return out


def octahedron(style: str, colour, value: int) -> Image.Image:
    m = MATERIAL[style]; w = m["w"]
    top, left, right, low, mid = (82, 9), (9, 97), (159, 76), (99, 160), (131, 107)

    def poly(points, grow: float = 0) -> Image.Image:
        g = mask(); pen = ImageDraw.Draw(g); pen.polygon(scaled(points), fill=255)
        if grow > 0:
            for a, b in zip(points, points[1:] + points[:1]):
                pen.line(scaled((a, b)), fill=255, width=round(2 * grow * K))
            for x, y in points:
                pen.ellipse(((x - grow) * K, (y - grow) * K, (x + grow) * K, (y + grow) * K), fill=255)
        return g

    def pull(p, by: float):
        cx, cy = 86, 88; d = math.hypot(p[0] - cx, p[1] - cy); return (p[0] + (cx - p[0]) * by / d, p[1] + (cy - p[1]) * by / d)

    outer = [pull(p, 9) for p in (top, right, low, left)]; whole = poly(outer, 8); inner = poly(outer, 8 - w)
    centre = pull(mid, 2); picture = Image.new("RGB", (D * K, D * K), m["ink"])

    def facet(points, fill) -> Image.Image:
        area = ImageChops.multiply(poly(points), inner); picture.paste(fill, (0, 0), area); return area

    far = facet([(82, -40), (240, 60), centre], lit(mix(m["right"], (255, 255, 255), .30), m["right"]))
    side = facet([centre, (240, 60), (120, 240)], mix(m["under"], m["ink"], .14))
    under = facet([(-60, 97), centre, (120, 240), (20, 240)], lit(m["under"], mix(m["under"], m["ink"], .12)))
    pattern(style, picture, ImageChops.lighter(far, side), under, m)
    front = facet([(82, -40), centre, (-60, 104)], m["light"])
    plane = [(81.2, 21), (centre[0] - 5.5, centre[1] - 4), (20, 94.5)]
    picture.paste(lit(mix(m["face"], (255, 255, 255), .5), mix(m["face"], m["right"], .18)), (0, 0), ImageChops.multiply(poly(plane, 2), front))
    # The numeral, drawn: 7 and 8 are the only ones no pips stand for.
    n = mask(); pen = ImageDraw.Draw(n); cx, cy = 76, 68
    if value == 8:
        for y, rx, ry in ((cy - 12.5, 13, 12.5), (cy + 12, 16, 14.5)):
            pen.ellipse(((cx - rx) * K, (y - ry) * K, (cx + rx) * K, (y + ry) * K), fill=255)
        for y, rx, ry in ((cy - 12.5, 5, 4.6), (cy + 12, 7.2, 5.9)):
            pen.ellipse(((cx - rx) * K, (y - ry) * K, (cx + rx) * K, (y + ry) * K), fill=0)
    else:
        pen.line(scaled(((cx - 11, cy - 14), (cx + 13, cy - 14), (cx - 2, cy + 23))), fill=255, width=round(9 * K), joint="curve")
        for x, y in ((cx - 11, cy - 14), (cx - 2, cy + 23)):
            pen.ellipse(((x - 4.5) * K, (y - 4.5) * K, (x + 4.5) * K, (y + 4.5) * K), fill=255)
    picture.paste((255, 255, 255), (0, 0), ImageChops.offset(n, round(1.1 * K), round(1.2 * K)).point(lambda v: v * 7 // 10))
    picture.paste(colour, (0, 0), n)
    out = picture.convert("RGBA"); out.putalpha(whole); return out


def dice_files() -> dict[Path, bytes]:
    out = {}
    for style in STYLES:
        for colour in ("red", "blue"):
            for value in range(1, 9):
                die = (cube if value <= 6 else octahedron)(style, PIP[colour], value)
                box = die.getchannel("A").getbbox()
                if min(box) < 4 * K or max(box) > (D - 4) * K:
                    raise SystemExit(f"{style}-{colour}{value}: the die leaves its picture {box}")
                path = OUT / "Dice" / style / f"die_{colour}{value}.png"
                # Every pixel under the outline has a colour of its own, so the reduction needs no premultiplying.
                out[path] = png(die.resize((D, D), Image.LANCZOS))
                out[path.with_name(path.name + ".meta")] = meta(path)
    return out


# ------------------------------------------------------------------ the block surfaces
def block_files() -> dict[Path, bytes]:
    """The nine-sliced block of a style with a middle of 8 pixels. The original's middle is one colour along 432 pixels; on a chip
    20 units long it is squeezed twenty times, so the graphics card reads that side from a small, blurred copy of the picture and an
    outline smears to grey between two crisp corners. A short middle is squeezed no more than the corners."""
    out, edge, middle = {}, 40, 8
    for style in STYLES[1:]:
        source = Image.open(ROOT / f"DicePrototype/Assets/Resources/Themes/{style}/UI/ui_frame_block.png").convert("RGBA")
        width, height = source.size
        plain = source.crop((edge, 0, edge + 1, height)).resize((width - 2 * edge, height)), source.crop((0, edge, width, edge + 1)).resize((width, height - 2 * edge))
        for what, drawn in ((plain[0], source.crop((edge, 0, width - edge, height))), (plain[1], source.crop((0, edge, width, height - edge)))):
            if max(high for _, high in ImageChops.difference(what, drawn).getextrema()) > 4:
                raise SystemExit(f"{style}: the middle of ui_frame_block is not one colour along its sides")
        small = Image.new("RGBA", (2 * edge + middle, 2 * edge + middle))
        for x, from_x, wide in ((0, 0, edge + middle), (edge + middle, width - edge, edge)):
            for y, from_y, tall in ((0, 0, edge + middle), (edge + middle, height - edge, edge)):
                small.paste(source.crop((from_x, from_y, from_x + wide, from_y + tall)), (x, y))
        path = OUT / "Blocks" / style / "ui_frame_block.png"
        out[path] = png(small)
        out[path.with_name(path.name + ".meta")] = meta(path, ppu=200, border=edge)
    return out


def png(picture: Image.Image) -> bytes:
    buffer = io.BytesIO()
    picture.save(buffer, "PNG", optimize=True)
    return buffer.getvalue()


def write(files: dict[Path, bytes]) -> None:
    for path, data in {**folders(), **files}.items():
        path.parent.mkdir(parents=True, exist_ok=True)
        if not path.exists() or path.read_bytes() != data:
            path.write_bytes(data)
    print(f"{len(files) // 2} pictures in {OUT.relative_to(ROOT).as_posix()}")


def same(path: Path, data: bytes) -> bool:
    if not path.exists():
        return False
    if path.suffix == ".meta":
        return True
    return list(Image.open(path).convert("RGBA").getdata()) == list(Image.open(io.BytesIO(data)).convert("RGBA").getdata())


def check() -> int:
    drawn = {**folders(), **icon_files(), **face_files(), **dice_files(), **block_files()}
    wrong = [p for p, data in drawn.items() if not same(p, data)]
    for path in wrong:
        print("differs or missing:", path.relative_to(ROOT).as_posix())
    print("OK" if not wrong else f"{len(wrong)} wrong")
    return 1 if wrong else 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("what", choices=("icons", "faces", "dice", "blocks", "check"))
    args = parser.parse_args()
    if args.what == "check":
        return check()
    write({"icons": icon_files, "faces": face_files, "dice": dice_files, "blocks": block_files}[args.what]())
    return 0


if __name__ == "__main__":
    sys.exit(main())
