using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // v1.1.6 work package W7c (docs/specs/v116/briefs/W7C_CARD_FACE.md): the card face tells one star, diamond and unique apart
    // and shows every enchantment of a card. A diamond draws the catalog's diamond words (CardText114.json "diamond", W2T)
    // and an extra layer over the card's own frame: a gold line between two ink hairlines along the frame band, a small
    // diamond at three corners and a larger diamond mark (the star mark) at the top-left corner. Fixed geometry in the
    // theme's palette (gold, ink, paper); no texture, no change to the 153 illustrations. A unique card (one star or
    // diamond) has a small "唯一" tag at a fixed place of each size, inside the rarity frame: Shop and Table at the picture's
    // lower right against the paper's right edge, Compact on the picture block's top edge at its right end. A Tile (about 100 units square) draws no tag: at the
    // 16-pixel floor even one character covers the centre of its picture at 720p (W7C_NOTES, reading C-02). A one-star card
    // keeps its look. Nothing here works out a rule: the star, the enchantments and "unique" are the instance's and the
    // rules' (CardFaceView116). CP1 K3 adds a diamond tag beside the name on the same sizes as the unique tag.
    public sealed partial class GameApp
    {
        private readonly Dictionary<string, CardCopy114> diamondCopies116 = new Dictionary<string, CardCopy114>(StringComparer.Ordinal);

        /// <summary>The printed words of a card at a star: the catalog's one-star words (with the configured face, as
        /// CardText114 reads them), or for a diamond the catalog's <c>diamond</c> object as it is (the configuration has
        /// no diamond face fields).</summary>
        private CardCopy114 CardCopy116(string id, int star)
        {
            var copy = CardText114(id);
            if (copy == null || star != 2) return copy;
            if (copy.diamond == null || string.IsNullOrEmpty(copy.diamond.faceValue)) throw new InvalidOperationException("Resources/Data/CardText114.json has no diamond text for " + id);
            if (!diamondCopies116.TryGetValue(id, out var diamond))
                diamondCopies116[id] = diamond = new CardCopy114
                {
                    id = copy.id, faceValue = copy.diamond.faceValue, faceText = copy.diamond.faceText, effect = copy.diamond.effect,
                    tips = copy.diamond.tips ?? Array.Empty<string>(), more = copy.diamond.more ?? Array.Empty<string>()
                };
            return diamond;
        }
        /// <summary>The star a face is drawn at: its instance's, one star without an instance (galleries, the menu cover).</summary>
        private static int FaceStar116(CardFace13 card) => card?.instance != null && card.instance.star == 2 ? 2 : 1;
        /// <summary>A card (not goods) whose definition is on the unique list (config shop.uniqueControllerIds).</summary>
        private bool FaceUnique116(CardFace13 card)
            => card != null && !card.trait && card.category == "controller" && CardFaceView116.IsUnique(Config, card.contentId);
        /// <summary>The enchantments a face shows, in the order gained: its instance's list, or the single enchantment a face
        /// without an instance names (galleries and test sheets).</summary>
        private static string[] FaceEnchantments116(CardFace13 card)
        {
            if (card == null) return Array.Empty<string>();
            if (card.instance != null && card.category == "controller") return CardFaceView116.Enchantments(card.instance);
            return string.IsNullOrEmpty(card.enchantment) || card.enchantment == "none" ? Array.Empty<string>() : new[] { card.enchantment };
        }
        private static string EnchantFrameName116(int index) => index == 0 ? "EnchantFrame" : "EnchantFrame" + index;
        /// <summary>Every enchantment of a card in short words, in the order gained ("基础分 +10、加成 +0.5"; "无附魔" without any).</summary>
        private string EnchantsShort116(ControllerInstance card)
        {
            var ids = CardFaceView116.Enchantments(card);
            return ids.Length == 0 ? EnchantShort("none") : string.Join("、", ids.Select(EnchantShort));
        }
        /// <summary>The star of a card held now or in a submission's snapshot, one star when it is gone.</summary>
        private int StarOf116(string instanceId, IEnumerable<ControllerInstance> cards = null)
            => (cards ?? Enumerable.Empty<ControllerInstance>()).Concat(ViewState?.controllers ?? Enumerable.Empty<ControllerInstance>())
                .FirstOrDefault(c => c != null && c.instanceId == instanceId)?.star == 2 ? 2 : 1;
        /// <summary>The enchantment badges of a card in a row or a column, <paramref name="size"/> square each, the sprites
        /// <paramref name="gap"/> apart (their frames are named EnchantFrame, EnchantFrame1, …), dimmed with a disabled card.</summary>
        private void EnchantBadges116(Transform card, CardFace13 face, string[] ids, float x, float y, float size, float gap, bool column)
        {
            for (int i = 0; i < ids.Length; i++)
            {
                float bx = column ? x : x + i * (size + gap), by = column ? y + i * (size + gap) : y;
                EnchantBadge(card, ids[i], bx, by, size, EnchantFrameName116(i));
                var image = card.Find(EnchantFrameName116(i) + "/Badge")?.GetComponent<Image>();
                if (image != null) image.color = face.disabled ? DimFace13 : Color.white;
            }
        }
        /// <summary>Shop and Table with two or more enchantments: one row under the name, centred, up to 24 units a badge.
        /// Returns the height the row takes.</summary>
        private float EnchantRow116(Transform card, CardFace13 face, string[] ids, float x, float y, float width)
        {
            const float gap = 3;
            float size = Mathf.Min(24, (width - (ids.Length - 1) * gap) / ids.Length);
            float row = ids.Length * size + (ids.Length - 1) * gap;
            EnchantBadges116(card, face, ids, x + (width - row) * .5f, y + 1, size, gap, false);
            return size + 4;
        }

        /// <summary>
        /// A tile with two or more enchantments: a column at the tile's right edge from the top. It either stays on the paper
        /// right of the picture ring and runs down to the name, or lies over the picture's right edge and ends above the
        /// value strip, whichever gives the larger badges (at most 20 units, the single badge's size).
        /// </summary>
        private void TileEnchants116(Transform t, CardFace13 card, string[] ids, float x, float w, float top, float limitY, Rect frameArea, TextMeshProUGUI name)
        {
            const float gap = 2;
            int n = ids.Length;
            float nameTop = GlyphBox11(name, out var ink) ? -name.rectTransform.anchoredPosition.y + ink.yMin : limitY;
            float margin = x + w - frameArea.xMax - 1;
            float overSize = Mathf.Min(20, (limitY - top - 1 - (n - 1) * gap) / n);
            float sideSize = margin >= 8 ? Mathf.Min(Mathf.Min(20, margin), (nameTop - top - 2 - (n - 1) * gap) / n) : 0;
            float size = Mathf.Max(1, Mathf.Max(overSize, sideSize));
            EnchantBadges116(t, card, ids, x + w - size, top, size, gap, true);
        }

        // ---------------------------------------------------------------- the diamond layer
        /// <summary>
        /// The diamond layer over the card's own frame (drawn before the content, so nothing of the content is under it):
        /// along the middle of the frame band a gold line between two ink hairlines, a small gold diamond on each corner and
        /// the star mark, a larger gold diamond with a paper core, on the top-left corner. <paramref name="edge"/> is the
        /// face's drawn frame (FrameInsets11: left, bottom, right, top).
        /// </summary>
        private void DiamondFrame116(Transform card, float w, float h, Vector4 edge, bool disabled)
        {
            // On Swiss and Deco the gold accent is also the native frame colour. Give the contrast keyline another
            // physical pixel on those frames without moving the corner marks or consuming the card's writing area.
            float hair = UiKit.Hairline115, line = Mathf.Max(2f, 2f * hair), band = FrameBand116(edge, line);
            float inset = Mathf.Max(hair, band * .5f - line * .5f);
            float rim = ThemeId11 == "swiss" || ThemeId11 == "deco" ? Mathf.Min(2 * hair, inset) : hair;
            float fw = w - 2 * inset, fh = h - 2 * inset;
            Color gold = disabled ? Dim13(UiKit.Gold) : UiKit.Gold, ink = UiKit.Ink;
            var root = UiKit.Rect(card, "DiamondFrame116", inset, inset, fw, fh);
            UiKit.Outline(root, "InkOuter", -rim, -rim, fw + 2 * rim, fh + 2 * rim, ink, rim);
            UiKit.Outline(root, "Gold", 0, 0, fw, fh, gold, line);
            UiKit.Outline(root, "InkInner", line, line, fw - 2 * line, fh - 2 * line, ink, rim);
            // The three other corners: a small diamond each, whole inside the card (a tile's thin band takes a band-sized one).
            float corner = band < 9 ? Mathf.Max(5, band) : Mathf.Clamp(band * 1.1f, 8, 13), off = corner * .5f + 2 * hair - inset;
            var points = new[] { new Vector2(fw - off, off), new Vector2(off, fh - off), new Vector2(fw - off, fh - off) };
            for (int i = 0; i < points.Length; i++)
            {
                Diamond116(root, "CornerInk" + i, points[i], corner + 2 * hair, ink);
                Diamond116(root, "Corner" + i, points[i], corner, gold);
            }
        }
        /// <summary>The band the diamond layer follows: the thinnest side of the face's drawn frame.</summary>
        private static float FrameBand116(Vector4 edge, float line)
            => Mathf.Max(line + 2 * UiKit.Hairline115, Mathf.Min(Mathf.Min(edge.x, edge.z), Mathf.Min(edge.y, edge.w)));
        /// <summary>
        /// The star mark (the brief's "角上 … 一个钻石形标记"): a gold diamond with an ink rim and a paper core on the card's
        /// top-left corner, drawn after the content so that nothing paints over it, whole inside the card. A tile's thin frame
        /// takes a band-sized mark, which keeps the ordinal disc clear.
        /// </summary>
        private void DiamondMark116(Transform card, Vector4 edge, bool disabled)
        {
            float hair = UiKit.Hairline115, band = FrameBand116(edge, Mathf.Max(2f, 2f * hair));
            float mark = band < 9 ? Mathf.Max(5, band) : Mathf.Clamp(band * 1.6f, 12, 18), centre = mark * .5f + 2 * hair;
            var root = UiKit.Rect(card, "DiamondMark116", 0, 0, 2 * centre, 2 * centre);
            Diamond116(root, "StarMarkInk116", new Vector2(centre, centre), mark + 2 * hair, UiKit.Ink);
            Diamond116(root, "StarMark116", new Vector2(centre, centre), mark, disabled ? Dim13(UiKit.Gold) : UiKit.Gold);
            Diamond116(root, "StarMarkCore116", new Vector2(centre, centre), mark * .42f, disabled ? Dim13(UiKit.Paper) : UiKit.Paper);
        }
        /// <summary>A diamond (a square turned 45 degrees) whose corners are <paramref name="across"/> apart, centred on a
        /// point (x right, y down from the parent's top-left).</summary>
        private static void Diamond116(Transform parent, string name, Vector2 centre, float across, Color color)
        {
            float side = across / Mathf.Sqrt(2);
            var r = UiKit.Box(parent, name, centre.x - side * .5f, centre.y - side * .5f, side, side, color);
            var image = r.GetComponent<Image>(); image.sprite = null; image.type = Image.Type.Simple; image.raycastTarget = false;
            r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = new Vector2(centre.x, -centre.y);
            r.localRotation = Quaternion.Euler(0, 0, 45);
        }

        // ---------------------------------------------------------------- the handbook page "星级与合成"
        /// <summary>The handbook's fourth page: its four sections (CardFaceView116.HandbookPage) inside the paper's drawn frame,
        /// laid out as the rules page lays out its rows (DrawHandbookRules09).</summary>
        private void DrawHandbookStars116(Transform p, RectTransform paper)
        {
            var frame = FrameInsets11(paper.GetComponent<Image>());
            float top = Mathf.Max(144, -paper.anchoredPosition.y + frame.w + 2);
            float bottom = Mathf.Min(864, -paper.anchoredPosition.y + paper.rect.height - frame.y - 2);
            var list = UiKit.Scroll(p, "HandbookScroll", 24, top, 1456, bottom - top, 720); float y = 8;
            var rows = CardFaceView116.HandbookPage(Config);
            for (int i = 0; i < rows.Length; i++)
            {
                var title = UiKit.Text(list, "Stars116Title" + i, rows[i][0], 16, y, 1400, 44, 26, UiKit.Ink); title.fontStyle = FontStyles.Bold; y += FitHeight(title, 44) + 2;
                var body = UiKit.Text(list, "Stars116Body" + i, rows[i][1], 16, y, 1400, 60, 22, PaperMuted071); y += FitHeight(body, 60) + 10;
                UiKit.Box(list, "Stars116Divider" + i, 16, y, 1400, UiKit.Hairline115, PaperMuted071); y += 14;
            }
            list.sizeDelta = new Vector2(list.sizeDelta.x, Mathf.Max(bottom - top, y + 8));
        }

        // ---------------------------------------------------------------- card tags
        /// <summary>
        /// A two-colour tag measured on its printed glyphs at the 16-pixel floor. The ink chip marks a unique card,
        /// the inverse chip marks a diamond. Tiles keep the corner marks only (CP1 K3, K4).
        /// </summary>
        private static Rect CardTag116(Transform card, string kind, string word, Color fill, Color edge,
            Func<Vector2, Vector2> place, float maxWidth = float.PositiveInfinity)
        {
            float size = UiKit.ReadableSize114(19.5f, 16), pad = kind == "Diamond" ? 1 : 2, hair = UiKit.Hairline115;
            var chip = UiKit.Box(card, kind + "Tag116", 0, 0, 10, 10, fill);
            var chipImage = chip.GetComponent<Image>(); chipImage.sprite = null; chipImage.type = Image.Type.Simple; chipImage.raycastTarget = false;
            // The word is printed on its own chip (a child of it), like a value on its badge.
            var label = NoWrap11(UiKit.Text(chip, kind + "TagLabel116", word, 0, 0, size * word.Length + 8, word.Split('\n').Length * Mathf.Ceil(size * 1.46f) + 2, size, LabelOn11(chipImage, fill == UiKit.Ink ? UiKit.Paper : UiKit.Ink), TextAlignmentOptions.TopLeft));
            label.fontStyle = FontStyles.Bold;
            label.lineSpacing = word.IndexOf('\n') < 0 ? 0 : -34; // V1.1.7 N1-B: the trait's tag on a tile stands upright
            if (!GlyphBox11(label, out var ink)) ink = new Rect(0, 0, size * word.Length, size);
            float space = maxWidth - 2 * pad - 2 * hair;
            if (ink.width > space)
            {
                label.characterHorizontalScale = (space - 1) / ink.width;
                GlyphBox11(label, out ink);
            }
            float w = Mathf.Ceil(ink.width + 2 * pad + 2 * hair), h = Mathf.Ceil(ink.height + 2 * pad + 2 * hair);
            var at = place(new Vector2(w, h));
            chip.anchoredPosition = new Vector2(at.x, -at.y); chip.sizeDelta = new Vector2(w, h);
            UiKit.Outline(chip, "Edge", 0, 0, w, h, edge, hair);
            // The label stays the last child: the chip, its edge, then the word.
            label.transform.SetAsLastSibling();
            label.rectTransform.anchoredPosition = new Vector2((w - ink.width) * .5f - ink.xMin, -((h - ink.height) * .5f - ink.yMin));
            return new Rect(at.x, at.y, w, h);
        }
        private static Rect UniqueTag116(Transform card, Func<Vector2, Vector2> place)
            => CardTag116(card, "Unique", CardFaceView116.UniqueWord, UiKit.Ink, UiKit.Gold, place);

        /// <summary>CP1 K3: centre name and chip as a pair. Keep the original type height even when the ordinal and
        /// a long title have to share the row in a 720p window. The chip never competes with the picture or values.</summary>
        private static void DiamondTitle116(Transform card, TextMeshProUGUI title, float y)
        {
            var rect = title.rectTransform;
            float x = rect.anchoredPosition.x, width = rect.rect.width, gap = 3;
            title.alignment = TextAlignmentOptions.MidlineGeoAligned;
            if (!GlyphBox11(title, out var ink)) return;
            float printed = ink.width;
            CardTag116(card, "Diamond", CardFaceView116.DiamondWord, UiKit.Gold, UiKit.Ink, tag =>
            {
                float room = Mathf.Max(1, width - tag.x - gap);
                float nameW = Mathf.Min(printed + 2, room);
                if (printed > nameW - 1) title.characterHorizontalScale = Mathf.Max(1, nameW - 2) / printed;
                float start = x + (room - nameW) * .5f;
                rect.sizeDelta = new Vector2(nameW, rect.sizeDelta.y);
                rect.anchoredPosition = new Vector2(start, rect.anchoredPosition.y);
                return new Vector2(start + nameW + gap, y + (30 - tag.y) * .5f);
            });
        }
    }
}
