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
    public sealed partial class GameApp
    {
        [Serializable]
        private sealed class CardCopy114
        {
            public string id, faceValue, faceText, effect;
            public string[] tips, more;
            // v1.1.6 (W7c): the diamond's words (W2T); read through CardCopy116, never overwritten by the configuration.
            public CardFaceView116.DiamondText diamond;
        }

        [Serializable]
        private sealed class CardCatalog114
        {
            public CardCopy114[] cards;
        }

        private Dictionary<string, CardCopy114> cardCopies114;

        private CardCopy114 CardText114(string id)
        {
            if (string.IsNullOrEmpty(id) || id[0] != 'C') return null;
            if (cardCopies114 == null)
            {
                var asset = Resources.Load<TextAsset>("Data/CardText114");
                if (asset == null) throw new InvalidOperationException("Missing Resources/Data/CardText114.json");
                var catalog = JsonUtility.FromJson<CardCatalog114>(asset.text);
                cardCopies114 = catalog.cards.ToDictionary(c => c.id);
                foreach (var definition in Config.controllers)
                {
                    var copy = cardCopies114[definition.id];
                    copy.faceValue = definition.faceValue;
                    copy.faceText = definition.faceText;
                }
            }
            cardCopies114.TryGetValue(id, out var result);
            return result;
        }

        private CardFace13 InstanceFace114(ControllerInstance item, bool held)
        {
            var face = new CardFace13 { contentId = item.definitionId, instance = item, enchantment = item.enchantmentId };
            if (held)
            {
                CardValue13(CardState07(item), out face.value, out face.valueWarning);
                face.disabled = DisabledNow10(item.instanceId) || DisabledThisHand112(item.instanceId);
            }
            else face.value = ShopCardValue14(item, out face.valueWarning);
            return face;
        }

        private string DynamicValue114(CardFace13 card)
        {
            if (card.valueWarning) return card.value;
            // Cultivation's free slot is described in the hover/inspection. Its face prints the mechanic.
            if (card.value == FreeSlotMark111) return null;
            if (card.value == "进关时抽明星点数") return null;
            return card.value;
        }

        private static string TileValue114(string value)
        {
            if (value == null) return null;
            if (value.StartsWith("→", StringComparison.Ordinal)) return value.Substring(1);
            if (value == "右邻失效") return "失效";
            // v1.1.5: the hand kind ("牌型倍率 +4") and 见好就收 ("每剩1次投掷 +1，另 +0.2") keep only their numbers on a tile too.
            foreach (var prefix in new[] { "当前 ", "加成 ", "得分 ", "基础分 ", "卖价 ", "本关明星点数 ", "牌型倍率 ", "每剩1次投掷 " })
                if (value.StartsWith(prefix, StringComparison.Ordinal)) return value.Substring(prefix.Length);
            return value;
        }

        private static string[] BadgeLines114(CardCopy114 copy, string current)
        {
            if (!string.IsNullOrEmpty(current)) return new[] { current };
            string value = copy.faceValue;
            int split = value.IndexOf(" 得分 ", StringComparison.Ordinal);
            return split < 0 ? new[] { value } : new[] { value.Substring(0, split), value.Substring(split + 1) };
        }

        private static Color BadgeTint114(string text, bool warning)
        {
            if (warning)
            {
                var tint = UiKit.Danger;
                int steps = ThemeRegistry.Current?.CardWarningShadeSteps ?? 0;
                for (int i = 0; i < steps; i++) tint = Color.Lerp(tint, Color.black, .05f);
                return tint;
            }
            if (text.StartsWith("每颗") || text.StartsWith("基础分") || text.StartsWith("末颗")) return UiKit.Blue;
            if (text.StartsWith("加成") || text.StartsWith("每剩1次投掷")) return UiKit.Violet; // v1.1.5: 见好就收 is an additive card
            if (text.StartsWith("得分") || text.StartsWith("金币") || text.StartsWith("卖价")) return UiKit.Gold;
            if (text.StartsWith("再计")) return UiKit.Teal;
            if (text.StartsWith("牌型倍率") || text == "当前 红") return UiKit.Red;
            if (text == "当前 蓝") return UiKit.Blue;
            return UiKit.Muted;
        }

        private static Color BadgeInk114(Image chip, string text)
        {
            if (text != "当前 红" && text != "当前 蓝") return LabelOn11(chip);
            // The fill itself reports C45's current colour. Change the text if its contrast needs help.
            var fill = RenderedFill11(chip);
            var ink = BestLabel11(fill, out float contrast);
            if (contrast >= MinContrast11) return ink;
            return Contrast11(Color.black, fill) >= Contrast11(Color.white, fill) ? Color.black : Color.white;
        }

        // Keep the painted row centred while reserving the active font's full line metrics.
        private static void CenterCardLine114(TextMeshProUGUI label, float rowY, float rowHeight)
        {
            var r = label.rectTransform;
            float height = Mathf.Max(rowHeight, Mathf.Ceil(label.GetPreferredValues(label.text, 0, 0).y) + 2);
            r.sizeDelta = new Vector2(r.sizeDelta.x, height);
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, -rowY + (height - rowHeight) * .5f);
        }

        private static float DrawBadge114(Transform parent, string text, Rect area, bool warning, int index, bool alignLeft = false)
        {
            string suffix = index == 0 ? "" : index.ToString();
            var tint = BadgeTint114(text, warning);
            float badgeSize = UiKit.ReadableSize114(19.5f, 18);
            float width = Mathf.Min(area.width, Mathf.Ceil(PreferredWidth11(text, badgeSize)) + 18);
            float x = alignLeft ? area.x : area.center.x - width * .5f;
            var chip = Surface11(parent, "ValueBadge13" + suffix, x, area.y + 2, width, area.height - 4, "ui_chip_label", tint);
            var label = NoWrap11(UiKit.Text(parent, "State" + suffix, text, x + 2, area.y, width - 4, area.height, badgeSize, BadgeInk114(chip.GetComponent<Image>(), text), TextAlignmentOptions.Center));
            label.fontStyle = FontStyles.Bold;
            CenterCardLine114(label, area.y, area.height);
            var surface = chip.GetComponent<Image>();
            if (!GlyphBox11(label, out var ink) || surface.sprite == null) return width;
            var borders = surface.sprite.border;
            var frame = FrameInsets11(surface);
            float ppu = surface.pixelsPerUnit * surface.pixelsPerUnitMultiplier;
            Vector4 SlicedInsets()
            {
                float sx = Mathf.Min(1, chip.rect.width * ppu / Mathf.Max(1, borders.x + borders.z));
                float sy = Mathf.Min(1, chip.rect.height * ppu / Mathf.Max(1, borders.y + borders.w));
                return new Vector4(frame.x * sx, frame.y * sy, frame.z * sx, frame.w * sy);
            }
            var inset = SlicedInsets();
            float pad = UiKit.ReadableSize114(0, .75f);
            var start = label.rectTransform.anchoredPosition;
            float localX = start.x - x, localY = -start.y + chip.anchoredPosition.y;
            if (localX + ink.xMin >= inset.x + pad && localX + ink.xMax <= width - inset.z - pad &&
                localY + ink.yMin >= inset.w + pad && localY + ink.yMax <= chip.rect.height - inset.y - pad)
                return width;
            var needed = ink.size + Vector2.one * (2 * pad);
            float oldHeight = chip.rect.height;
            if (width - inset.x - inset.z < needed.x || oldHeight - inset.y - inset.w < needed.y)
            {
                // Take the unused paper inside this row before thinning its decorative lip.
                width = Mathf.Min(area.width, Mathf.Max(width, needed.x + frame.x + frame.z));
                float height = Mathf.Min(area.height, Mathf.Max(oldHeight, needed.y + frame.w + frame.y));
                x = alignLeft ? area.x : area.center.x - width * .5f;
                chip.anchoredPosition = new Vector2(x, -(area.center.y - height * .5f));
                chip.sizeDelta = new Vector2(width, height);
                float ratioX = (frame.x + frame.z) / Mathf.Max(2 * pad, width - needed.x);
                float ratioY = (frame.y + frame.w) / Mathf.Max(2 * pad, height - needed.y);
                float factor = Mathf.Max(1, ratioX, ratioY);
                surface.pixelsPerUnitMultiplier *= factor;
                ppu *= factor;
                frame /= factor;
                inset = SlicedInsets();
                var rect = label.rectTransform;
                rect.sizeDelta = new Vector2(width - 4, rect.sizeDelta.y);
                if (!GlyphBox11(label, out ink)) return width;
            }
            // Centre the actual glyphs inside the visible paper, including brushes with an asymmetric rim.
            float paperLeft = x + inset.x, paperRight = x + width - inset.z;
            float paperTop = -chip.anchoredPosition.y + inset.w;
            float paperBottom = -chip.anchoredPosition.y + chip.rect.height - inset.y;
            if (ink.width > paperRight - paperLeft - 2 * pad)
            {
                label.characterHorizontalScale *= Mathf.Max(1, paperRight - paperLeft - 2 * pad) / ink.width;
                if (!GlyphBox11(label, out ink)) return width;
            }
            float cx = (paperLeft + paperRight) * .5f, cy = (paperTop + paperBottom) * .5f;
            label.rectTransform.anchoredPosition = new Vector2(cx - ink.center.x, ink.center.y - cy);
            return width;
        }

        private void DrawTall114(Transform t, CardFace13 card, Rect inner, CardSize13 size, string rarity, Color tint, string title, CardCopy114 copy)
        {
            var frame = (Image)t.GetComponent<Button>().targetGraphic;
            var content = card.trait ? inner : RarityRing13(t, "RarityFrame13", inner, tint);
            float x = content.x + 3, w = content.width - 6, y = content.y + 3;
            // Half the gem straddles the ring. It gets its own vertical band before the title.
            RarityGem13(t, rarity, tint, content.center.x, inner.y + 2, 20);
            if (!card.trait) y = Mathf.Max(y, inner.y + 13);
            bool hasOrdinal = size == CardSize13.Table && card.ordinal > 0;
            // v1.1.6 (W7c): one enchantment keeps its badge at the end of the name row; two or more take a row of their own.
            var enchants = FaceEnchantments116(card);
            bool diamond = FaceStar116(card) == 2;
            float left = hasOrdinal ? OrdinalSize114(card.ordinal, 24) + 2 : 0, right = !diamond && enchants.Length == 1 ? 32 : 0;
            if (hasOrdinal) OrdinalDisc13(t, card.ordinal, x, y + 1, left - 2);
            // V1.1.7 N1-B: the trait's tag stands where a card of the row has its number.
            if (card.trait) left = TraitTag117(t, false, s => new Vector2(x, y + (30 - s.y) * .5f)).width + 4;
            if (right > 0) CardEnchant13(t, card, x + w - 30, y + 1, 28);
            var name = FitLine13(t, "Name", title, x + left, y, w - left - right, 22, LabelOn11(frame, UiKit.Ink), TextAlignmentOptions.Center, true, role: TextRole.CardName);
            if (hasOrdinal && right > 0)
                FitEnchantedTableTitle114(t, name, content, x, w);
            CenterCardLine114(name, y, 30);
            if (diamond) DiamondTitle116(t, name, y);
            float discBottom = hasOrdinal ? y + 1 + left - 2 : 0;
            y += 30;
            // At 720p the ordinal disc is taller than the name row: the badge row then starts right of it.
            if (enchants.Length > 1) y += hasOrdinal && y < discBottom + 1 ? EnchantRow116(t, card, enchants, x + left, y, w - left) : EnchantRow116(t, card, enchants, x, y, w);
            bool shop = size == CardSize13.Shop;
            // CP1 K6: when the physical text floor grows beyond the design size, use a sticker. The shelf picture
            // gets exactly the same space as an unmarked copy. At 1080p and on loot cards the separate row stays.
            bool reminder = !string.IsNullOrEmpty(card.reminderTag);
            bool sticker = reminder && shop && !card.claim && UiKit.ReadableSize114(19.5f, 16) > 19.5f;
            if (reminder && !sticker) y += ReminderTag116(t, card, x, y, w);
            float priceH = shop && card.price >= 0 ? PriceButtonHeight13(card, w) : 0;
            float bottom = content.yMax - (priceH > 0 ? priceH + 6 : 2);
            var lines = BadgeLines114(copy, DynamicValue114(card));
            float bodySize = UiKit.ReadableSize114(20, card.menuCover ? 20 : 16);
            var body = UiKit.Text(t, "ShortText11", copy.faceText, x, 0, w, 80, bodySize, LabelOn11(frame, UiKit.Ink), TextAlignmentOptions.Center);
            if (card.menuCover) body.fontStyle = FontStyles.Bold;
            body.enableAutoSizing = false;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = -14;
            float textX = x, textWidth = w;
            string wrapped = WrapLines21(body, copy.faceText, textWidth, 2);
            if (wrapped == null)
            {
                // The short sentence owns its entire row. Use the paper up to the painted ring.
                textX = content.x + .5f;
                textWidth = content.width - 1;
                wrapped = WrapLines21(body, copy.faceText, textWidth, 2);
            }
            float textH = Mathf.Ceil(body.GetPreferredValues(wrapped ?? copy.faceText, textWidth, 0).y) + 2;
            float minimum = lines.Length > 1 ? 64 : 72;
            if (wrapped == null || bottom - y - lines.Length * 34 - textH - 4 < minimum)
            {
                body.fontSize = UiKit.ReadableSize114(19.5f, card.menuCover ? 20 : 16);
                wrapped = WrapLines21(body, copy.faceText, textWidth, 2);
                if (wrapped == null)
                {
                    // At the physical height floor a signed amount and its punctuation may not
                    // fit either line. Find the smallest extra advance width, keeping the SDF height.
                    float low = textWidth, high = Mathf.Max(low, PreferredWidth11(copy.faceText, body.fontSize) + body.fontSize);
                    for (int i = 0; i < 10; i++)
                    {
                        float mid = (low + high) * .5f;
                        if (WrapLines21(body, copy.faceText, mid, 2) == null) low = mid;
                        else high = mid;
                    }
                    float layoutWidth = high + .5f;
                    wrapped = WrapLines21(body, copy.faceText, layoutWidth, 2);
                    body.rectTransform.localScale = new Vector3(textWidth / layoutWidth, 1, 1);
                    textWidth = layoutWidth;
                }
                textH = Mathf.Ceil(body.GetPreferredValues(wrapped ?? copy.faceText, textWidth, 0).y) + 2;
            }
            body.text = wrapped ?? copy.faceText;
            if (!shop)
            {
                float captionRoom = bottom - y - lines.Length * 34 - minimum - 4;
                textH = FitTableCaptionHeight114(body, textWidth, textH, captionRoom);
            }
            float art = Mathf.Min(w, shop ? 132 : 92, bottom - y - lines.Length * 34 - textH - 4);
            // Caller sizes include debug and gallery repros. Separate the rows even when an atypical slot is short.
            art = Mathf.Max(1, art);
            float artY = y + Mathf.Max(0, (bottom - y - art - lines.Length * 34 - textH - 4) * .5f);
            float artX = x + (w - art) * .5f;
            if (sticker) artX = x + (w - art) * .85f;
            CardArt13(t, card, artX, artY, art, false);
            if (sticker)
            {
                // Keep the upper-left label off the centre of a short illustration by using the spare paper to its left.
                // A full-height picture leaves the top third free for a wide seven-character merge label.
                // On a short one, cap the chip at its left margin plus part of that third.
                float limit = art >= UiKit.ReadableSize114(19.5f, 16) * 3.5f ? w * .92f :
                    Mathf.Min(w, Mathf.Max(w * .65f, artX - x + art * .36f));
                CardTag116(t, "Reminder", card.reminderTag, ReminderFill116(card), UiKit.Ink,
                    s => new Vector2(x, Mathf.Max(y, artY - s.y * .5f)), limit);
            }
            // A single diamond enchantment sits on the left of the picture, clear of the longer name + tag row,
            // of the ordinal disc above it and of the unique label in the opposite corner.
            if (diamond && enchants.Length == 1) CardEnchant13(t, card, x, Mathf.Max(artY, discBottom + 1), 28);
            // v1.1.6 (W7c): "唯一" at the picture's lower right, against the paper's right edge inside the rarity frame: beside
            // the picture where the paper is wide enough, over its corner otherwise; the value row starts below it.
            if (FaceUnique116(card)) UniqueTag116(t, s => new Vector2(x + w - s.x, Mathf.Max(artY, artY + art - s.y)));
            y = artY + art + 2;
            for (int i = 0; i < lines.Length; ++i)
            {
                DrawBadge114(t, lines[i], new Rect(x, y, w, 34), card.valueWarning, i);
                y += 34;
            }
            body.rectTransform.anchoredPosition = new Vector2(textX, -(y + 2));
            body.rectTransform.sizeDelta = new Vector2(textWidth, textH);
            if (priceH > 0) PriceButton13(t, card, x, content.yMax - 3 - priceH, w, priceH);
        }

        private static float FitTableCaptionHeight114(TextMeshProUGUI body, float width, float height, float room)
        {
            if (height <= room) return height;
            // The font's preferred height includes blank ascender and descender space on
            // both sides. Centre the mesh on its own ink before budgeting the illustration.
            body.rectTransform.sizeDelta = new Vector2(width, height);
            body.alignment = TextAlignmentOptions.Midline;
            if (!GlyphBox11(body, out var ink)) return height;
            const float padding = 2;
            float excess = ink.height + padding - room;
            if (excess > 0 && body.textInfo.lineCount == 2)
            {
                float upperBottom = float.MaxValue, lowerTop = float.MinValue;
                for (int i = 0; i < body.textInfo.characterCount; i++)
                {
                    var c = body.textInfo.characterInfo[i];
                    if (!c.isVisible || char.IsWhiteSpace(c.character)) continue;
                    if (c.lineNumber == 0) upperBottom = Mathf.Min(upperBottom, c.bottomLeft.y);
                    else lowerTop = Mathf.Max(lowerTop, c.topRight.y);
                }
                // Retain two design units of clear leading between the two printed lines.
                float removable = Mathf.Max(0, upperBottom - lowerTop - padding);
                if (removable > 0)
                {
                    body.lineSpacing -= Mathf.Min(excess, removable) * 100 / body.fontSize;
                    if (!GlyphBox11(body, out ink)) return height;
                }
            }
            float rowHeight = Mathf.Min(height, Mathf.Max(room, ink.height + padding));
            // Keep the complete font line box for TMP. Only the measured, centred glyphs
            // occupy this paper row; equal top and bottom margins leave their position intact.
            float lineHeight = Mathf.Ceil(body.GetPreferredValues(body.text, width, 0).y) + padding;
            if (lineHeight > rowHeight)
            {
                float margin = (rowHeight - lineHeight) * .5f;
                body.margin = new Vector4(0, margin, 0, margin);
            }
            return rowHeight;
        }

        private static void FitEnchantedTableTitle114(Transform card, TextMeshProUGUI name, Rect paper, float x, float width)
        {
            var titleBox = name.rectTransform;
            float gap = UiKit.ReadableSize114(2, 2);
            if (!GlyphBox11(name, out var ink) || ink.xMin >= gap && ink.xMax <= titleBox.rect.width - gap) return;

            // Keep all three elements on the title row. Give the ornaments the outermost
            // writable paper, retaining the clear gap between their frames and the name.
            float extraLeft = x - paper.xMin;
            float extraRight = paper.xMax - (x + width);
            var ordinal = (RectTransform)card.Find("OrdinalDisc11");
            var enchant = (RectTransform)card.Find("EnchantFrame");
            ordinal.anchoredPosition += Vector2.left * extraLeft;
            var number = (RectTransform)card.Find("Ordinal");
            number.anchoredPosition += Vector2.left * extraLeft;
            enchant.anchoredPosition += Vector2.right * extraRight;
            titleBox.anchoredPosition += Vector2.left * extraLeft;
            titleBox.sizeDelta += Vector2.right * (extraLeft + extraRight);
            name.alignment = TextAlignmentOptions.CenterGeoAligned;
            float available = titleBox.rect.width - 2 * gap;
            if (ink.width > available)
                name.characterHorizontalScale = available / ink.width;
        }

        private void DrawCompact114(Transform t, CardFace13 card, Rect inner, string rarity, Color tint, string title, CardCopy114 copy)
        {
            var frame = (Image)t.GetComponent<Button>().targetGraphic;
            float block = Mathf.Min(76, inner.height - 10);
            var artBox = new Rect(inner.x + 3, inner.center.y - block * .5f, block, block);
            var picture = card.trait ? new Rect(artBox.x + 1, artBox.y + 1, block - 2, block - 2) : RarityRing13(t, "RarityFrame13", artBox, tint);
            CardArt13(t, card, picture.x + 1, picture.y + 1, Mathf.Min(picture.width, picture.height) - 2, true);
            // V1.1.7 N1-B: the trait's tag on the top edge of the picture at its left end, half above it.
            if (card.trait) TraitTag117(t, false, s => new Vector2(artBox.x, Mathf.Max(2, artBox.y - s.y * .5f)));
            RarityGem13(t, rarity, tint, artBox.center.x, artBox.yMax, 16);
            // v1.1.6 (W7c): "唯一" on the top edge of the picture block at its right end, half above it (inside the picture it
            // would cover over a third of a 720p picture); the gem keeps the foot of the block, the star mark the card's
            // top-left corner, and the name column starts right of the block.
            if (FaceUnique116(card)) UniqueTag116(t, s => new Vector2(Mathf.Max(artBox.x, artBox.xMax - s.x), Mathf.Max(1, artBox.y - s.y * .5f)));
            float x = artBox.xMax + 7, w = inner.xMax - x - 3, y = inner.y + 2;
            // v1.1.6 (W7c): two or more enchantments stand in a column at the right edge; the name, values and text end before it.
            var enchants = FaceEnchantments116(card);
            if (enchants.Length > 1)
            {
                float column = Mathf.Min(22, (inner.height - 4 - (enchants.Length - 1) * 2) / enchants.Length);
                EnchantBadges116(t, card, enchants, x + w - column, inner.y + 2, column, 2, true);
                w -= column + 4;
            }
            float disc = card.ordinal > 0 ? OrdinalSize114(card.ordinal, 20) : 0;
            float ordinal = disc > 0 ? disc + 2 : 0, enchant = enchants.Length == 1 ? 28 : 0;
            bool enlarged = disc > 20;
            float discX = enlarged ? artBox.xMax + 1 : x;
            float discY = enlarged ? inner.y : y + 3;
            float enchantX = enlarged ? inner.xMax - 23 : x + w - 24;
            if (disc > 0) OrdinalDisc13(t, card.ordinal, discX, discY, disc);
            if (enchant > 0) CardEnchant13(t, card, enchantX, y + 2, 22);
            float nameX = disc > 0 ? discX + ordinal : x;
            float nameEnd = enlarged && enchant > 0 ? enchantX - 2 : x + w - enchant;
            var name = FitLine13(t, "Name", title, nameX, y, nameEnd - nameX, 20, LabelOn11(frame, UiKit.Ink), TextAlignmentOptions.MidlineLeft, true);
            CenterCardLine114(name, y, 30);
            if (FaceStar116(card) == 2) DiamondTitle116(t, name, y);
            else if (GlyphBox11(name, out var lettering) && (lettering.xMin < 0 || lettering.xMax > nameEnd - nameX))
            {
                // Use all of the paper between the number and the enchantment. Keep
                // complete names and their vertical strokes when a theme has a heavier frame.
                name.alignment = TextAlignmentOptions.MidlineGeoAligned;
                name.characterHorizontalScale = Mathf.Min(1, (nameEnd - nameX - 2) / lettering.width);
            }
            y += 31;
            var lines = BadgeLines114(copy, DynamicValue114(card));
            float firstX = x;
            if (enlarged && y < discY + disc + 2)
            {
                // The larger number can protrude into the second row. First use the
                // free paper beside it; only a value wider than that space needs a lower row.
                float beside = discX + disc + 2;
                float valueWidth = PreferredWidth11(lines[0], UiKit.ReadableSize114(19.5f, 18));
                if (x + w - beside >= valueWidth + 4) firstX = beside;
                else y = discY + disc + 2;
            }
            float row = Mathf.Min(34, (inner.yMax - y) / lines.Length);
            for (int i = 0; i < lines.Length; ++i)
            {
                float left = i == 0 ? firstX : x;
                DrawBadge114(t, lines[i], new Rect(left, y, x + w - left, row), card.valueWarning, i);
                y += row;
            }
            var chip=(RectTransform)t.Find(lines.Length==1 ? "ValueBadge13" : "ValueBadge13"+(lines.Length-1));
            y = -chip.anchoredPosition.y + chip.rect.height + 1;
            float h = inner.yMax - y;
            if (h < 20) return;
            var body = UiKit.Text(t, "ShortText11", copy.faceText, x, y, w, h, UiKit.ReadableSize114(19.5f, 16), LabelOn11(frame, UiKit.Ink), TextAlignmentOptions.MidlineLeft);
            body.enableAutoSizing = false;
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 0; // A pooled caption can come from a card with different leading.
            body.text = WrapLines21(body, copy.faceText, w, 2) ?? copy.faceText;
            float preferred = body.GetPreferredValues(body.text, w, 0).y;
            if (preferred > h)
            {
                // Keep the font's ascender/descender space. Only the printed glyphs need
                // to fit between the value chip and the painted bottom edge of the card.
                body.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(preferred) + 1);
                // Use existing clear paper between the title and a single chip when the
                // whole sentence can fit. Move the complete chip, including its lettering.
                if (lines.Length == 1 && GlyphBox11(body, out var sentence) && sentence.height > h &&
                    body.textInfo.lineCount <= 2 && sentence.xMin >= -.01f && sentence.xMax <= w + .01f &&
                    GlyphBox11(name, out var titleInk))
                {
                    float chipLeft = chip.anchoredPosition.x, chipRight = chipLeft + chip.rect.width;
                    bool OverChip(float left, float right) => left < chipRight + 1 && right > chipLeft - 1;
                    float above = inner.y;
                    float titleX = name.rectTransform.anchoredPosition.x;
                    if (OverChip(titleX + titleInk.xMin, titleX + titleInk.xMax))
                        above = Mathf.Max(above, -name.rectTransform.anchoredPosition.y + titleInk.yMax);
                    var tag = t.Find("DiamondTag116") as RectTransform;
                    if (tag != null && OverChip(tag.anchoredPosition.x, tag.anchoredPosition.x + tag.rect.width))
                        above = Mathf.Max(above, -tag.anchoredPosition.y + tag.rect.height);
                    if (disc > 0 && OverChip(discX, discX + disc)) above = Mathf.Max(above, discY + disc);
                    if (enchant > 0 && OverChip(enchantX, enchantX + 22))
                    {
                        var mark = (RectTransform)t.Find("EnchantFrame");
                        above = Mathf.Max(above, -mark.anchoredPosition.y + mark.rect.height);
                    }
                    float lift = sentence.height - h + .1f;
                    if (lift <= -chip.anchoredPosition.y - above - 1)
                    {
                        chip.anchoredPosition += Vector2.up * lift;
                        ((RectTransform)t.Find("State")).anchoredPosition += Vector2.up * lift;
                        y = -chip.anchoredPosition.y + chip.rect.height + 1;
                    }
                }
                CenterLabelInk24(body, y, inner.yMax);
            }
            bool hasInk = GlyphBox11(body, out var ink);
            float top = -body.rectTransform.anchoredPosition.y;
            if (!hasInk || body.isTextOverflowing || body.isTextTruncated || body.textInfo.lineCount > 2 ||
                ink.xMin < -.01f || ink.xMax > w + .01f || top + ink.yMin < y - .01f || top + ink.yMax > inner.yMax + .01f)
            {
                body.gameObject.SetActive(false);
                return;
            }

            // A complete two-line caption can still paint its final stroke on the very last
            // paper pixel. Share some of its existing interline space with the two margins.
            if (body.textInfo.lineCount != 2 || inner.yMax - (top + ink.yMax) >= 1) return;
            float firstBottom = float.MaxValue, secondTop = float.MinValue;
            for (int i = 0; i < body.textInfo.characterCount; ++i)
            {
                var c = body.textInfo.characterInfo[i];
                if (!c.isVisible || char.IsWhiteSpace(c.character)) continue;
                if (c.lineNumber == 0) firstBottom = Mathf.Min(firstBottom, c.bottomLeft.y);
                else secondTop = Mathf.Max(secondTop, c.topRight.y);
            }
            if (firstBottom == float.MaxValue || secondTop == float.MinValue) return;
            const float margin = 2;
            float surplus = firstBottom - secondTop - 2 * margin;
            float needed = ink.height + 2 * margin - (inner.yMax - y);
            float tighten = Mathf.Min(surplus, needed);
            if (tighten <= 0) return;
            body.lineSpacing -= tighten * 100 / body.fontSize;
            CenterLabelInk24(body, y, inner.yMax);
        }

        private static Color TileInk114(Color category, out Color band)
        {
            // The face, illustration and rarity ring are siblings behind this strip. An ancestor's
            // colour cannot describe them. White bounds the brightest possible pixel under the ink.
            band = UiKit.Ink;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            var ink = linear ? band.linear : band;
            float categoryLight = Luminance11(category), needed = 0;
            for (int alpha = 227; alpha <= 252; alpha += 5)
            {
                band.a = alpha / 255f;
                var brightest = Color.Lerp(Color.white, ink, band.a);
                float fillLight = Luminance11(linear ? brightest.gamma : brightest);
                needed = PickContrast11 * (fillLight + .05f) - .05f;
                if (categoryLight >= needed) return category;
            }
            // Dark semantic colours can need lighter ink even on the darkest allowed strip.
            for (int step = 1; step < 20; step++)
            {
                var lighter = Color.Lerp(category, Color.white, step * .05f);
                if (Luminance11(lighter) >= needed) return lighter;
            }
            return Color.white;
        }

        private void DrawTile114(Transform t, CardFace13 card, Rect inner, string rarity, Color tint, string title)
        {
            var frame = (Image)t.GetComponent<Button>().targetGraphic;
            float x = inner.x + 2, w = inner.width - 4;
            // The frame's measured paper extends two units past the icon block on each side.
            var name = FitLine13(t, "Name", title, inner.x, 0, inner.width, 20, LabelOn11(frame, UiKit.Ink), TextAlignmentOptions.Center, true, card.namePx);
            float availableName = inner.width - 2;
            float nameTop = inner.yMax - name.rectTransform.rect.height - 1;
            float artBottom = nameTop;
            if (title.Length > 1 && GlyphBox11(name, out var nameInk) && nameInk.width > availableName)
            {
                name.characterSpacing = -Mathf.Min(6, (nameInk.width - availableName) * 100 / (name.fontSize * (title.Length - 1)));
                if (GlyphBox11(name, out nameInk) && nameInk.width > availableName)
                {
                    if (availableName / nameInk.width >= .82f)
                        name.characterHorizontalScale = availableName / nameInk.width;
                    else
                    {
                        // Use two balanced lines before a long Chinese name would become too narrow.
                        int split = title.Length / 2;
                        name.text = title.Insert(split, "\n");
                        name.characterSpacing = 0;
                        name.lineSpacing = -36;
                        float lineBox = Mathf.Ceil(name.GetPreferredValues(name.text, 0, 0).y) + 2;
                        name.rectTransform.sizeDelta = new Vector2(inner.width, lineBox);
                        if (GlyphBox11(name, out nameInk))
                        {
                            nameTop = inner.yMax - 2 - nameInk.yMax;
                            artBottom = nameTop + nameInk.yMin - 2;
                        }
                    }
                }
            }
            name.rectTransform.anchoredPosition = new Vector2(inner.x, -nameTop);
            float top = inner.y + 2;
            float block = Mathf.Min(w, artBottom - top - 1);
            string dynamicValue = DynamicValue114(card);
            string shortValue = TileValue114(dynamicValue);
            bool strip = !string.IsNullOrEmpty(shortValue);
            // At the minimum window a nominal 13-pixel em can print only 12 pixels of the copied name.
            float valueSize = dynamicValue?.StartsWith("→", StringComparison.Ordinal) == true ? UiKit.ReadableSize114(19.5f, 14.5f) : 19.5f;
            bool largerCopy = valueSize > 19.5f;
            float valueWidth = strip ? PreferredWidth11(shortValue, valueSize) : 0;
            // V1.1.8 (E1): a short number stands beside the picture, which then keeps its full height.
            float beside = strip && !largerCopy && card.ordinal > 0 && OrdinalSize114(card.ordinal, 20) <= 20 && valueWidth + 8 <= w * .56f ? Mathf.Ceil(valueWidth) + 8 : 0;
            var enchants = FaceEnchantments116(card);
            // V1.1.8 (E1): the window takes the card's whole width; beside a value strip a column of enchantments keeps its margin.
            float blockWidth = strip && enchants.Length > 1 ? Mathf.Min(w, Mathf.Max(block, valueWidth + 4)) : w;
            float disc = card.ordinal > 0 ? OrdinalSize114(card.ordinal, 20) : 0;
            float lead = disc > 20 ? disc + 2 : 0;
            float oldWidth = blockWidth;
            blockWidth = Mathf.Min(blockWidth, w - lead);
            var area = new Rect(x + lead + (w - lead - blockWidth) * .5f, top, blockWidth, block);
            var frameArea = area;
            float stripY = area.yMax - 22;
            // A long value can use the paper below the ordinal. The name's line box
            // includes blank ascent and descent; only its printed glyphs need that space.
            float ordinalTop = top;
            float clearMarker = ordinalTop + disc + 2;
            if (strip && lead > 0 && stripY < clearMarker && valueWidth + 3 > area.width &&
                GlyphBox11(name, out var tileNameInk))
            {
                // Reserve the printed name, the full strip and the actual one- or two-digit disc.
                // The normal layout has two units after the disc, one after the strip and one below the name.
                float spare = inner.yMax - tileNameInk.height - 22 - disc;
                if (spare >= 0)
                {
                    float gap = 1;
                    if (spare < top + 4)
                    {
                        // Share the remaining paper instead of clipping the value beside the disc.
                        // Only a larger marker may need the outer corner; its own circle backs the number.
                        float corner = Mathf.Min(inner.yMin, Mathf.Max(0, spare - 2));
                        ordinalTop = Mathf.Clamp(spare - 3, corner, top);
                        gap = Mathf.Min(1, (spare - ordinalTop) / 3);
                        clearMarker = ordinalTop + disc + gap;
                    }
                    var position = name.rectTransform.anchoredPosition;
                    float shift = Mathf.Max(0, clearMarker + 22 + gap - (-position.y + tileNameInk.yMin));
                    name.rectTransform.anchoredPosition = position + Vector2.down * shift;
                    stripY = clearMarker;
                }
            }
            if (strip && lead > 0 && stripY >= clearMarker)
                frameArea = new Rect(x + (w - oldWidth) * .5f, top, oldWidth, stripY + 22 - top);
            // Below the ordinal the value may use the actual paper to the left and right of the icon.
            if (largerCopy && (lead == 0 || stripY >= clearMarker) && valueWidth + 2 > frameArea.width)
            {
                float width = Mathf.Min(inner.width, valueWidth + 2);
                frameArea = new Rect(inner.center.x - width * .5f, frameArea.y, width, frameArea.height);
            }
            if (beside > 0) { area = frameArea = new Rect(x, top, w, block); stripY = area.yMax - 24; }
            if (!strip) frameArea = new Rect(x, top, w, area.height);
            // V1.1.8 (E1): no ring over the picture. The window is a plate tinted with the rarity, whose colour runs along its
            // top, and the picture has all of it; the plate and the value strip share one outline.
            var plate = UiKit.Box(t, "RarityFrame13", frameArea.x, frameArea.y, frameArea.width, frameArea.height, new Color(tint.r, tint.g, tint.b, .22f)).GetComponent<Image>();
            plate.sprite = null; plate.type = Image.Type.Simple; plate.raycastTarget = false;
            const float line = 4;
            UiKit.Box(t, "RarityLine118", frameArea.x, frameArea.y, frameArea.width, line, tint).GetComponent<Image>().raycastTarget = false;
            float windowFoot = strip && beside == 0 ? stripY : area.yMax, room = area.width - beside;
            float art = Mathf.Max(1, Mathf.Min(room - 2, windowFoot - area.y - line - 2)), artX = area.x + (room - art) * .5f;
            CardArt13(t, card, artX, area.y + line + 1, art, true);
            // The gem stands in the window's lower left corner, right of a number that comes down to it.
            float gemX = area.x + 8;
            if (disc > 0 && lead == 0 && windowFoot - 15 < ordinalTop + disc + 1) gemX = x + disc + 8;
            RarityGem13(t, rarity, tint, gemX, windowFoot - 8, 14);
            if (disc > 0) OrdinalDisc13(t, card.ordinal, x, ordinalTop, disc);
            if (enchants.Length == 1) CardEnchant13(t, card, x + w - 20, top, 20);
            // v1.1.6 (W7c): two or more enchantments, a column at the right edge. A tile draws no "唯一" tag: at the 16-pixel
            // floor even one character covers the centre of a 720p tile's picture (W7C_NOTES, reading C-02).
            if (enchants.Length > 1) TileEnchants116(t, card, enchants, x, w, top, strip ? stripY : area.yMax, frameArea, name);
            if (!strip) return;
            float stripX = beside > 0 ? frameArea.xMax - beside : frameArea.x, stripWidth = beside > 0 ? beside : frameArea.width;
            var numberInk = TileInk114(BadgeTint114(dynamicValue, card.valueWarning), out var bandInk);
            UiKit.Box(t, "TileValue114", stripX, stripY, stripWidth, 22, bandInk);
            var label = NoWrap11(UiKit.Text(t, "State", shortValue, stripX, stripY, stripWidth, 22, valueSize, numberInk, TextAlignmentOptions.Center));
            label.fontStyle = FontStyles.Bold;
            CenterCardLine114(label, stripY, 22);
            if (largerCopy && GlyphBox11(label, out var fullInk) && fullInk.height > 22)
                label.fontSize = Mathf.Max(19.5f, valueSize * 22 / fullInk.height);
            float available = stripWidth - (largerCopy ? 2 : 3);
            if (GlyphBox11(label, out var bounds) && bounds.width > available && shortValue.Length > 1)
            {
                // TMP tracking uses hundredths of an em. Tighten by at most 6% per gap,
                // then condense only the width of a long value. Keep the full text and ink height.
                label.characterSpacing = -Mathf.Min(6, (bounds.width - available) * 100 / (label.fontSize * (shortValue.Length - 1)));
                if (GlyphBox11(label, out bounds) && bounds.width > available)
                    label.characterHorizontalScale = Mathf.Clamp(available / bounds.width, .82f, 1);
            }
            if (largerCopy) CenterLabelInk24(label, stripY, stripY + 22);
        }

        private string GrowthNote114(ControllerInstance item, bool held)
        {
            if (!ControllerRules.HasGrowth(item.definitionId) || item.state == null) return null;
            // v1.1.6 (W7c): a diamond's growth in its own reading (the rules' diamond reading less its reading with nothing grown).
            if (item.star == 2) return "已成长 " + CardFaceView116.GrowthGain(Config, item.definitionId, 2, item.state, held && GrowthHalved111);
            long value = ControllerRules.GrowthValue(Config, item.definitionId, item.state, held && GrowthHalved111);
            return "已成长 " + GrowthStep111(item.definitionId, value - Config.Controller(item.definitionId).parameters.growthStart);
        }

        private string HandNote114(ControllerInstance item)
        {
            if (!PlayPhase11) return null;
            if (DisabledThisHand112(item.instanceId)) return HandDisabledHover112;
            if (DisabledNow10(item.instanceId)) return "本关失效";
            var preview = Session.PreviewSelectionRange();
            if (preview == null) return "选好骰子后显示是否生效";
            var source = ViewSources.FirstOrDefault(s => s.emitterId == item.instanceId);
            if (source?.abilityId == null) return "不会生效，右边没有可复制的卡";
            if (source.abilityId == "C115") return "本手不计分，关卡结算时改造骰面";
            bool hits = preview.minimum.triggeredSourceIds.Contains(item.instanceId);
            if (preview.isRandom && preview.randomOwnerIds.Contains(source.stateOwnerId)) return "本手会抽取倍率，提交时揭晓";
            if (hits) return "预计生效";
            switch (source.abilityId)
            {
                case "C02": return "不会生效，这次提交里有红骰";
                case "C29": return "不会生效，选中的骰子没有组成顺子";
                case "C137": return "不会生效，选中的骰子没有明星点数";
                default: return "不会生效，还差条件";
            }
        }

        private bool ShowCardHover114(Component anchor, string owner)
        {
            if (ViewState == null) return false;
            // V1.1.7 N1-B: the trait reads as its card at one star does, under its own name and first line, without the rows of a
            // card that can be merged, turned into a diamond or sold.
            bool trait = TraitView117.IsTrait(owner);
            var item = trait ? TraitItem117() : ViewState.controllers.FirstOrDefault(c => c.instanceId == owner);
            bool held = item != null;
            if (!held) item = ViewState.shop?.offers.FirstOrDefault(o => o.offerId == owner)?.controller;
            if (item == null) return false;
            // v1.1.6 (W7c): a diamond's words are the catalog's diamond object; a one-star card previews them.
            int star = item.star == 2 ? 2 : 1;
            var copy = CardCopy116(item.definitionId, star);
            if (copy == null) return false;
            bool unique = !trait && CardFaceView116.IsUnique(Config, item.definitionId);
            var face = trait ? TraitFace117() : InstanceFace114(item, held);
            const float width = 420, pad = 16;
            art07TooltipOwner = owner;
            var sheet = art07Tooltip = UiKit.Frame(overlay, "ContentTooltip", 0, 0, width, 1, UiKit.Paper, UiKit.Ink);
            float y = 12;
            void Row(string id, string text, float font = 19.5f, bool bold = false, float right = pad)
            {
                if (string.IsNullOrWhiteSpace(text)) return;
                var label = UiKit.Text(sheet, id, text, pad, y, width - pad - right, 1, font, LabelOn11(sheet, UiKit.Ink));
                label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
                // V1.1.8: broken at words, and no last line of one character ("再多算 1 / 颗。").
                label.text = WrapParagraph21(label, text, (width - pad - right - 2) / (bold ? 1.04f : 1f));
                y += FitHeight(label, 1) + 3;
            }

            // Every enchantment in the order gained: one or two beside the title at the top-right corner (the first one
            // leftmost); three or more in a row of their own under the title, which keeps the whole width.
            var enchants = CardFaceView116.Enchantments(item);
            bool badgeRow = enchants.Length > 2;
            if (!badgeRow) EnchantBadges116(sheet, face, enchants, width - 44 - (enchants.Length - 1) * 30, 13, 26, 4, false);
            if (trait) { Row("Name", TraitView117.Name(Config, copy.id), 25, true); Row("TraitRule117", TraitRule117); }
            else Row("Name", NameOf(copy.id) + " · " + Art07Rarity(copy.id) + (star == 2 ? " · " + CardFaceView116.DiamondWord : ""), 25, true, badgeRow ? pad : 50 + Mathf.Max(0, enchants.Length - 1) * 30);
            if (badgeRow) { EnchantBadges116(sheet, face, enchants, pad, y + 2, 26, 4, false); y += 32; }
            var badges = BadgeLines114(copy, DynamicValue114(face));
            float badgeX = pad;
            // The 18-physical-pixel value font becomes 27 design units at 720p.
            // Allocate its full line before drawing the following paragraph.
            float badgeHeight = Mathf.Max(34, Line11(UiKit.ReadableSize114(19.5f, 18)));
            for (int i = 0; i < badges.Length; i++)
            {
                var area = new Rect(badgeX, y, width - pad - badgeX, badgeHeight);
                badgeX += DrawBadge114(sheet, badges[i], area, face.valueWarning, i, alignLeft: true) + 8;
                var label = sheet.Find(i == 0 ? "State" : "State" + i).GetComponent<TextMeshProUGUI>();
                // The shared print renderer centres each string within its skin's painted rim.
                // Give neighbouring values a common paragraph box while preserving that ink position.
                var box = label.rectTransform;
                float topInset = -box.anchoredPosition.y - y;
                var margin = label.margin;
                margin.y += topInset;
                margin.w += badgeHeight - topInset - box.rect.height;
                box.anchoredPosition = new Vector2(box.anchoredPosition.x, -y);
                box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, badgeHeight);
                label.margin = margin;
            }
            y += badgeHeight + 3;
            Row("Growth114", GrowthNote114(item, held));
            Row("Description", copy.effect, UiKit.ReadableSize114(20, 16));
            for (int i = 0; i < copy.tips.Length; ++i) Row("Tip114_" + i, copy.tips[i]);
            // v1.1.6 (W7c): two held one-star copies, the unique line, a one-star card's diamond preview.
            if (held && !trait) Row("MergeHint116", CardFaceView116.MergeHint(Config, ViewState.controllers, item), 19.5f, true);
            if (unique) Row("Unique116", CardFaceView116.UniqueWord + "卡：" + CardFaceView116.UniqueNote(Config, star));
            // v1.1.6 (W7b): a card on offer that merges when it is taken previews that merge instead (the session's MergePreview):
            // the diamond's effect, its enchantments, the gold of the repeats, the growth it takes and the cards after it.
            var merge = held ? null : MergeLines116(ViewState.shop?.offers.FirstOrDefault(o => o.offerId == owner));
            if (merge != null)
            {
                Row("MergePreviewTitle116", merge.heading, 19.5f, true);
                Row("MergeEffect116", merge.effect);
                Row("MergeEnchantments116", merge.enchantments);
                Row("MergeCashOut116", merge.cashOut);
                Row("MergeGrowth116", merge.growth);
                Row("MergeCount116", merge.count);
            }
            else if (star == 1 && !trait)
            {
                Row("DiamondPreviewTitle116", CardFaceView116.PreviewHeading(Config, unique), 19.5f, true);
                Row("DiamondPreview116", CardCopy116(item.definitionId, 2).effect);
            }
            if (held) Row("ThisHand114", HandNote114(item));
            for (int i = 0; i < enchants.Length; i++) Row(i == 0 ? "Enchantment114" : "Enchantment114_" + i, EnchantLabel(enchants[i]));
            if (held && !trait && ViewState.phase == "Shop") Row("Sale114", SaleText14(item));
            if (copy.more.Length > 0) Row("More", "点开看详情");
            var corners = new Vector3[4];
            ((RectTransform)anchor.transform).GetWorldCorners(corners);
            var rightTop = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[2]));
            var leftTop = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[1]));
            float height = Mathf.Ceil(y + 9);
            float x = rightTop.x + 12;
            if (x + width > 1896) x = leftTop.x - width - 12;
            sheet.anchoredPosition = new Vector2(Mathf.Clamp(x, 24, 1896 - width), -Mathf.Clamp(rightTop.y, 24, Mathf.Max(24, 1056 - height)));
            sheet.sizeDelta = new Vector2(width, height);
            UiKit.Component<Art07PanelMotion>(sheet.gameObject).Enter(.08f, .06f, true, reduced);
            var group = sheet.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            return true;
        }

        private string RandomDetail116(AbilitySource source, string current)
        {
            if (source?.abilityId != "C53") return current;
            if (source.emitterDefinitionId == "C41")
            {
                var copy = CardCopy116("C53", source.star);
                if (copy != null) current += "\n" + string.Join("，", copy.tips);
            }
            // A card may have changed star or moved since the last hand. Read that hand's frozen source.
            var snapshot = ViewState.lastSubmission?.snapshot;
            var draw = snapshot?.resolvedRandomChoices?.FirstOrDefault(q => q.ownerInstanceId == source.stateOwnerId);
            if (draw == null) return current;
            var previous = ControllerRules.ResolveSources(ControllerRules.Resolve(snapshot), snapshot.mimicBindings, snapshot.disabledControllerIds, snapshot.trait)
                .FirstOrDefault(s => s.emitterId == source.emitterId && s.abilityId == "C53" && s.stateOwnerId == source.stateOwnerId);
            if (previous == null) return current;
            int units = PresentationReceiptAdapter.DrawUnits2(Config, previous, draw);
            return (string.IsNullOrEmpty(current) ? "" : current + "\n") + "上一手抽到 " + PlayerNumberFormat.Times(units, 2) + "（下一次重新抽）";
        }

        private bool CardDetails114(ControllerInstance item, ShopOffer offer, bool selling)
        {
            if (item == null) return false;
            // v1.1.6 (W7c): a diamond's sections read the catalog's diamond object; a one-star card previews it.
            int star = item.star == 2 ? 2 : 1;
            var copy = CardCopy116(item.definitionId, star);
            if (copy == null) return false;
            bool trait = TraitView117.IsTrait(item.instanceId); // V1.1.7 N1-B
            bool unique = !trait && CardFaceView116.IsUnique(Config, item.definitionId);
            bool held = offer == null;
            var face = trait ? TraitFace117() : InstanceFace114(item, held);
            var panel = Art07Modal(trait ? TraitView117.Name(Config, copy.id) : NameOf(copy.id), 480, 180, 960, 720);
            DrawCard13(panel, "DetailCard", 24, 108, 220, 348, face, CardSize13.Shop, null, false);
            string position = held && !trait ? CardPosition11(ViewState.controllers, item.instanceId) : null;
            string rarity = trait ? "整局有效" : Art07Rarity(item.definitionId);
            var identity = UiKit.Text(panel, "DetailIdentity114", position == null ? rarity : position + " · " + rarity,
                24, 468, 220, 56, UiKit.ReadableSize114(22, 18), LabelOn11(panel, UiKit.Ink), TextAlignmentOptions.Center);
            NoWrap11(identity);
            string scrollName = held ? "ControllerDetail" : "OfferDetail";
            // V1.1.7 N1C: a trait has no action under its text, so the paper takes that place too (its last line was cut at the edge).
            var list = PaperDetailScroll071(panel, scrollName, 276, 104, 654, trait ? 584 : 492);
            float y = 0;
            // V1.1.8 (DEEP_PAGES 4): what it does, what it reads now, its rules a row each, then what is on this one card
            // (enchantments, the diamond it can become) and the price. A part with nothing to say is not there.
            void Section(string id, string title, string text)
            {
                if (!string.IsNullOrWhiteSpace(text)) DetailRows118(list, id, title, text.Split('\n'), ref y, 624);
            }
            DetailLead118(list, "Skill", star == 2 ? "效果 · " + CardFaceView116.DiamondWord : "效果", copy.effect, ref y, 624);
            string current = held ? ControllerStateLabel(item, true) : Art07OfferState(item, forDetails: true);
            if (held && !trait) current = string.Join("\n", new[] { current, CardFaceView116.MergeHint(Config, ViewState.controllers, item) }.Where(v => !string.IsNullOrWhiteSpace(v)));
            if (held && (item.definitionId == "C41" || item.definitionId == "C53"))
                current = RandomDetail116(ViewSources.FirstOrDefault(s => s.emitterId == item.instanceId), current);
            var growth = GrowthNote114(item, held);
            if (growth != null) current = string.IsNullOrWhiteSpace(current) ? growth : current + "\n" + growth;
            if (held && PlayPhase11) current = string.Join("\n", new[] { current, HandNote114(item) }.Where(v => !string.IsNullOrEmpty(v)));
            // The heading says "now" already.
            Section("Current", "现在", string.Join("\n", (current ?? "").Split('\n').Select(line => line.StartsWith("当前 ", StringComparison.Ordinal) ? line.Substring(3) : line)));
            // A17: the extra count belongs to C94's star. Use the signed cross-card note for
            // both boomerangs while keeping C158's own multiplier and cap examples at its star.
            var notes = item.definitionId == "C158" ? CardCopy116("C158", 2).more : copy.more;
            Section("Rules114", "说明", string.Join("\n", copy.tips.Concat(notes)));
            if (trait) Section("TraitRule117", TraitView117.Word, TraitRule117);
            if (trait) { list.sizeDelta = new Vector2(list.sizeDelta.x, y + 16); return true; }
            // v1.1.6 (W7c): every enchantment, one line each in the order gained; no part without any.
            var enchants = CardFaceView116.Enchantments(item);
            string enchant = string.Join("\n", enchants.Select(EnchantLabel));
            if (held && (item.HasEnchantment(ControllerRules.BaseEnchantmentId) || item.HasEnchantment(ControllerRules.ScoreEnchantmentId)))
            {
                var source = ViewSources.FirstOrDefault(s => s.emitterId == item.instanceId);
                if (source?.abilityId == null || !Config.Controller(source.abilityId).scoreEnchantEligible)
                    enchant += "\n这张卡不参与计分，加分的附魔没有效果。";
            }
            Section("Enchantment", "附魔", enchant);
            if (unique) Section("Unique116", CardFaceView116.UniqueWord + "卡", CardFaceView116.UniqueNote(Config, star));
            // v1.1.6 (W7b): an offer that merges when it is taken shows that merge (the session's MergePreview) in place of the preview.
            var merge = held ? null : MergeLines116(offer);
            if (merge != null) Section("MergePreview116", merge.heading, string.Join("\n", merge.All.Skip(1)));
            else if (star == 1) Section("DiamondPreview116", CardFaceView116.PreviewHeading(Config, unique), CardCopy116(item.definitionId, 2).effect);
            if (held)
            {
                Section("Price", "价格", SaleText14(item, forDetails:true));
                if (selling)
                {
                    UiKit.Button(panel, "SellController", ShopLootView116.SellButton(Session.GetControllerSalePrice(item.instanceId), Session.GetControllerSaleBonus(item.instanceId)), 24, 628, 912, 64, () => Art07ConfirmControllerSale(item));
                    UiKit.Outline(panel, "SellOutline", 24, 628, 912, 64, UiKit.Red, 2);
                }
                else if (!CanReorderControllers)
                    UiKit.Text(panel, "HeldRule", "卖卡要到商店；调顺序可以在选关页或商店", 24, 628, 912, 64, 24, UiKit.Muted);
            }
            else
            {
                string error = PlayerShopReason16(Session.PurchaseError(offer.offerId), offer);
                bool gift = !string.IsNullOrEmpty(offer.groupId);
                string purchase = ControllerPurchaseText(offer);
                // V1.1.8: with the slots full there is no "after": the reason under the price says what to do first.
                if (error != null && MergeLines116(offer) == null) purchase = string.Join("\n", purchase.Split('\n').Where(line => !line.StartsWith("卡牌栏位 ", StringComparison.Ordinal)));
                if (gift) purchase = string.Join("\n", purchase.Split('\n').Where(line => !line.StartsWith("价格", StringComparison.Ordinal)));
                Section("Price", "价格", purchase + (gift ? "\n免费领取" : "（你有 " + PlayerNumberFormat.Gold(ViewState.gold) + " 金币）") + (string.IsNullOrWhiteSpace(error) ? "" : "\n" + error));
                string word = offer.sold ? gift ? "已领取" : "已购买" : gift ? "领取" : "花 " + Session.GetOfferPrice(offer) + " 金币购买";
                UiKit.ActionButton(panel, "ConfirmPurchase", word, 24, 628, 912, 64, () => { CloseModal(); Send(new SessionCommand { kind = CommandKind.Buy, offerId = offer.offerId }); }, UiKit.Gold, error == null && !IsBusy);
            }
            list.sizeDelta = new Vector2(list.sizeDelta.x, y + 16);
            return true;
        }
    }
}
