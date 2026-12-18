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
    // diamond at each corner and a larger diamond mark (the star mark) at the top-left corner. Fixed geometry in the theme's
    // palette (gold, ink, paper); no texture, no change to the 153 illustrations. A unique card (one star or diamond) has a
    // small "唯一" tag at a fixed place of each size: Shop and Table right of the rarity gem above the name, Compact above the
    // left of the picture block, Tile (about 100 units square, too narrow for two characters at the 16-pixel floor) the
    // first character in a seal at the picture's lower left. A one-star card keeps its look. Nothing here works out a rule:
    // the star, the enchantments and "unique" are the instance's and the rules' (CardFaceView116). Texts are W7c drafts.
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
            => card != null && card.category == "controller" && CardFaceView116.IsUnique(Config, card.contentId);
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
            float hair = UiKit.Hairline115, line = Mathf.Max(2f, 2f * hair);
            float band = Mathf.Max(line + 2 * hair, Mathf.Min(Mathf.Min(edge.x, edge.z), Mathf.Min(edge.y, edge.w)));
            float inset = Mathf.Max(hair, band * .5f - line * .5f);
            float fw = w - 2 * inset, fh = h - 2 * inset;
            Color gold = disabled ? Dim13(UiKit.Gold) : UiKit.Gold, ink = UiKit.Ink, paper = disabled ? Dim13(UiKit.Paper) : UiKit.Paper;
            var root = UiKit.Rect(card, "DiamondFrame116", inset, inset, fw, fh);
            UiKit.Outline(root, "InkOuter", -hair, -hair, fw + 2 * hair, fh + 2 * hair, ink, hair);
            UiKit.Outline(root, "Gold", 0, 0, fw, fh, gold, line);
            UiKit.Outline(root, "InkInner", line, line, fw - 2 * line, fh - 2 * line, ink, hair);
            float corner = Mathf.Clamp(band * 1.1f, 8, 13), c = line * .5f;
            var points = new[] { new Vector2(fw - c, c), new Vector2(c, fh - c), new Vector2(fw - c, fh - c) };
            for (int i = 0; i < points.Length; i++)
            {
                Diamond116(root, "CornerInk" + i, points[i], corner + 2 * hair, ink);
                Diamond116(root, "Corner" + i, points[i], corner, gold);
            }
            // The star mark: the corner the brief calls "角上 … 一个钻石形标记".
            float mark = Mathf.Clamp(band * 1.6f, 13, 18);
            Diamond116(root, "StarMarkInk116", new Vector2(c, c), mark + 2 * hair, ink);
            Diamond116(root, "StarMark116", new Vector2(c, c), mark, gold);
            Diamond116(root, "StarMarkCore116", new Vector2(c, c), mark * .42f, paper);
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

        // ---------------------------------------------------------------- the unique tag
        /// <summary>
        /// The "唯一" tag (a tile's seal shows "唯"): an ink chip with a gold hairline and the word in the colour its fill
        /// reads best in, at the 16-pixel floor (ReadableSize114). <paramref name="place"/> gets the chip's size and returns
        /// its top-left; the word's ink is centred on the chip. Returns the chip in card units.
        /// </summary>
        private Rect UniqueTag116(Transform card, bool seal, Func<Vector2, Vector2> place)
        {
            string word = seal ? CardFaceView116.UniqueWord.Substring(0, 1) : CardFaceView116.UniqueWord;
            float size = UiKit.ReadableSize114(19.5f, 16), pad = 3, hair = UiKit.Hairline115;
            var chip = UiKit.Box(card, "UniqueTag116", 0, 0, 10, 10, UiKit.Ink);
            var chipImage = chip.GetComponent<Image>(); chipImage.sprite = null; chipImage.type = Image.Type.Simple; chipImage.raycastTarget = false;
            var label = NoWrap11(UiKit.Text(card, "UniqueTagLabel116", word, 0, 0, size * word.Length + 8, Mathf.Ceil(size * 1.46f) + 2, size, LabelOn11(chipImage, UiKit.Paper), TextAlignmentOptions.TopLeft));
            label.fontStyle = FontStyles.Bold;
            if (!GlyphBox11(label, out var ink)) ink = new Rect(0, 0, size * word.Length, size);
            float w = Mathf.Ceil(ink.width + 2 * pad + 2 * hair), h = Mathf.Ceil(ink.height + 2 * pad + 2 * hair);
            if (seal) w = h = Mathf.Max(w, h);
            var at = place(new Vector2(w, h));
            chip.anchoredPosition = new Vector2(at.x, -at.y); chip.sizeDelta = new Vector2(w, h);
            UiKit.Outline(chip, "Edge", 0, 0, w, h, UiKit.Gold, hair);
            // The label stays the last sibling: the chip, then its edge, then the word.
            label.transform.SetAsLastSibling();
            label.rectTransform.anchoredPosition = new Vector2(at.x + (w - ink.width) * .5f - ink.xMin, -(at.y + (h - ink.height) * .5f - ink.yMin));
            return new Rect(at.x, at.y, w, h);
        }
    }
}
