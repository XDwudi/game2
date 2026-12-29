using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.9 (docs/specs/v119/DEV_PLAN.md C, D): what every hover and every detail page is built from. A sheet says a thing in the
    // same order everywhere: what it is (a coloured head with its picture and tags), what it gives (the number large on a block
    // of its colour, the condition beside it, the dice it means), then its rules a row each behind a picture, then how it
    // stands now. The words are the configured ones; a number is said once.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- pictures
        private static readonly Dictionary<string, Sprite> infoSprites119 = new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static Sprite InfoSprite119(string path)
        {
            if (!infoSprites119.TryGetValue(path, out var sprite) || sprite == null) infoSprites119[path] = sprite = Resources.Load<Sprite>("Info119/" + path);
            return sprite;
        }
        private static string blockTheme119; private static Sprite block119;
        /// <summary>The block surface of a style with a short middle, or null when it has none (the default style, a style of a test).</summary>
        internal static Sprite Block119(string theme)
        {
            if (theme != blockTheme119 || ReferenceEquals(block119, null) == false && block119 == null) { blockTheme119 = theme; block119 = theme == null ? null : Resources.Load<Sprite>("Info119/Blocks/" + theme + "/ui_frame_block"); }
            return block119;
        }
        private static Image Glyph119(Transform parent, string name, string icon, float x, float y, float size, Color tint)
        {
            var image = UiKit.Box(parent, name, x, y, size, size, tint).GetComponent<Image>();
            image.sprite = InfoSprite119("Icons/i_" + icon); image.type = Image.Type.Simple; image.preserveAspect = true; image.pixelsPerUnitMultiplier = 1;
            if (image.sprite == null) image.color = Color.clear;
            return image;
        }

        // ---------------------------------------------------------------- example dice
        /// <summary>One example die: the style's own die, its number to the viewer and nothing on the other faces.</summary>
        private RectTransform Die119(Transform parent, string name, int value, bool red, float x, float y, float size, float strength = 1)
        {
            var box = UiKit.Rect(parent, name, x, y, size, size); float drawn = size * 1.14f;
            var image = UiKit.Box(box, "Die119", (size - drawn) * .5f, (size - drawn) * .5f, drawn, drawn, new Color(1, 1, 1, strength)).GetComponent<Image>();
            image.sprite = InfoSprite119("Dice/" + ThemeId11 + "/die_" + (red ? "red" : "blue") + Mathf.Clamp(value, 1, 8)); image.type = Image.Type.Simple; image.preserveAspect = true;
            return box;
        }
        /// <summary>The colour of a hand's example dice: the colour hands are all of one, the others are mixed, which says that the
        /// colour does not matter.</summary>
        private static bool RedAt119(Color pip, int index) => pip == UiKit.Red || pip != UiKit.Blue && index == 0;
        private static float DiceUnits119(Examples119.Token t) => t.what == '>' ? .72f : t.what == '|' ? .34f : 1;
        /// <summary>A row of example dice as Examples119 writes them; returns the size drawn.</summary>
        private Vector2 DiceRow119(Transform parent, string name, string dice, Rect r, float largest, Color ink, bool centre = false)
        {
            var row = Examples119.Read(dice); if (row.Length == 0) return Vector2.zero;
            const float gapShare = .14f; float units = row.Sum(DiceUnits119) + (row.Length - 1) * gapShare;
            float size = Mathf.Floor(Mathf.Min(largest, Mathf.Min(r.height, r.width / units))), gap = size * gapShare, w = units * size;
            var box = UiKit.Rect(parent, name, r.x, r.y, r.width, r.height); float x = centre ? (r.width - w) * .5f : 0, y = (r.height - size) * .5f; bool pool = false;
            for (int i = 0; i < row.Length; i++)
            {
                var t = row[i]; float unit = DiceUnits119(t) * size;
                if (t.what == '>') { Glyph119(box, "Then" + i, "order", x + unit * .1f, y + (size - unit * .8f) * .5f, unit * .8f, Alpha14(ink, .75f)); pool = false; }
                else if (t.what == '|') { UiKit.Box(box, "Apart" + i, x + unit * .5f - 1, y + size * .08f, 2, size * .84f, Alpha14(ink, .4f)); pool = true; }
                else if (t.what == '_')
                {
                    var slot = UiKit.Box(box, "Slot" + i, x + size * .04f, y + size * .04f, size * .92f, size * .92f, t.counts ? Color.Lerp(UiKit.Paper, UiKit.Gold, .55f) : Tint118(.14f));
                    UiKit.Component<DashedFrame117>(UiKit.Rect(slot, "Dash", 0, 0, size * .92f, size * .92f).gameObject).Configure(Alpha14(ink, .55f), 2);
                }
                else
                {
                    // What counts stands on a warm plate; what does not is a little paler, still clearly a die.
                    bool marked = row.Any(k => k.what == 'd' && k.counts) && !row.Any(k => k.what == '>');
                    if (t.counts) Block118(box, "Counts" + i, x - size * .05f, y - size * .05f, size * 1.1f, size * 1.1f, Color.Lerp(UiKit.Paper, UiKit.Gold, .62f));
                    else if (pool) Block118(box, "Pool" + i, x - size * .05f, y - size * .05f, size * 1.1f, size * 1.1f, Tint118(.14f));
                    Die119(box, "ExampleDie" + i, t.value, t.red, x, y, size, t.seal ? .42f : marked && !t.counts ? .62f : 1);
                    if (t.gold) Corner119(box, "Gold" + i, "gold", x, y, size, UiKit.Gold, UiKit.Ink);
                    if (t.seal) Glyph119(box, "Seal" + i, "ban", x + size * .18f, y + size * .18f, size * .64f, UiKit.Danger);
                    if (t.locked) Corner119(box, "Lock" + i, "lock", x, y, size, UiKit.Ink, UiKit.Paper);
                }
                x += unit + gap;
            }
            return new Vector2(w, size);
        }
        private static void Corner119(Transform parent, string name, string icon, float x, float y, float size, Color fill, Color ink)
        {
            float s = size * .42f; var chip = Block118(parent, name, x + size - s * .8f, y - s * .2f, s, s, fill);
            Glyph119(chip, "Icon119", icon, s * .14f, s * .14f, s * .72f, ink);
        }

        // ---------------------------------------------------------------- text marks
        /// <summary>Colours the numbers of a sentence. The text of the label stays the plain sentence.</summary>
        private sealed class NumberMarks119 : ITextPreprocessor
        {
            private static readonly Regex Numbers = new Regex(@"[+−×][\d.,]+[万亿%]*(?:~×?[\d.]+)?", RegexOptions.CultureInvariant);
            private readonly string open;
            public NumberMarks119(Color colour) { open = "<color=#" + ColorUtility.ToHtmlStringRGB(colour) + ">"; }
            public string PreprocessText(string text) => string.IsNullOrEmpty(text) ? text : Numbers.Replace(text, m => open + m.Value + "</color>");
        }
        /// <summary>A value in two lines: the small word over the large number ("加成 +4").</summary>
        private sealed class ValueMarks119 : ITextPreprocessor
        {
            private readonly string size;
            public ValueMarks119(float share) { size = "<size=" + Mathf.RoundToInt(share * 100) + "%>"; }
            public string PreprocessText(string text)
            {
                SplitValue119(text, out string word, out string number);
                return word.Length == 0 ? text : size + text.Substring(0, text.Length - number.Length) + "</size>\n" + number;
            }
        }
        private static readonly Regex ValueParts119 = new Regex(@"^([^\d+−×]+?)\s?([+−×\d].*)$", RegexOptions.CultureInvariant);
        private static void SplitValue119(string text, out string word, out string number)
        {
            var m = ValueParts119.Match(text ?? ""); word = m.Success ? m.Groups[1].Value : ""; number = m.Success ? m.Groups[2].Value : text ?? "";
            if (!m.Success && number.StartsWith("当前 ", StringComparison.Ordinal)) { word = "当前"; number = number.Substring(3); }
        }
        private static void Marks119(TextMeshProUGUI label, ITextPreprocessor marks) { label.textPreprocessor = marks; label.SetAllDirty(); }

        // ---------------------------------------------------------------- the sheet
        /// <summary>Where a sheet is being written: its paper, its column and the place of the next row. <c>big</c> is a detail page.</summary>
        private sealed class Sheet119
        {
            public RectTransform root; public Image ground; public float x, y, width; public bool big; public Color ink, soft, accent; public Color? tint; public string key = "";
            public float Text => big ? 23 : 20;
        }
        private static Sheet119 SheetOn119(RectTransform root, Image ground, float x, float y, float width, bool big)
            => new Sheet119 { root = root, ground = ground, x = x, y = y, width = width, big = big, ink = LabelOn11(ground, UiKit.Ink), soft = PaperMuted071, accent = CueOn11(ground, PaperHeading118) };

        /// <summary>One rule: its picture and its sentence, broken at words. Returns the label, or null without a text.</summary>
        private TextMeshProUGUI Row119(Sheet119 s, string id, string text, string icon = null, Color? iconTint = null, bool bold = false, Color? ink = null, float size = 0, float gap = 7)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            float em = UiKit.ReadableSize114(size > 0 ? size : s.Text, 16), mark = Mathf.Max(s.big ? 28 : 24, em * 1.12f), left = mark + (s.big ? 12 : 9), w = s.width - left;
            var label = UiKit.Text(s.root, id, text, s.x + left, s.y, w, 1, em, ink ?? s.ink);
            if (bold) label.fontStyle = FontStyles.Bold;
            Marks119(label, new NumberMarks119(ink ?? s.accent));
            label.text = WrapParagraph21(label, text, (w - 3) / (bold ? 1.04f : 1));
            float h = FitHeight(label, 1), row = Mathf.Max(h, mark); label.rectTransform.anchoredPosition += Vector2.down * ((row - h) * .5f);
            // The picture stands beside the first line.
            label.ForceMeshUpdate(); float middle = label.textInfo.lineCount > 0 ? -(label.textInfo.lineInfo[0].ascender + label.textInfo.lineInfo[0].descender) * .5f : h * .5f;
            float top = -label.rectTransform.anchoredPosition.y; var box = label.rectTransform.rect;
            Glyph119(s.root, id + "Icon119", icon ?? InfoIcon119.Row(text), s.x, top + box.yMax + middle - mark * .5f, mark, iconTint ?? s.accent);
            s.y += row + gap;
            return label;
        }
        private static void Line119(Sheet119 s, string name) { UiKit.Box(s.root, name, s.x, s.y + 1, s.width, UiKit.Hairline115, Alpha14(s.ink, .28f)); s.y += 9; }

        private static Color ValueTint119(string value, bool warning)
        {
            if (warning) return BadgeTint114(value, true);
            if (value.IndexOf("红", StringComparison.Ordinal) >= 0) return UiKit.Red;
            if (value.IndexOf("蓝", StringComparison.Ordinal) >= 0) return UiKit.Blue;
            if (value.IndexOf("计分", StringComparison.Ordinal) >= 0) return UiKit.Blue;
            if (value.IndexOf("再计", StringComparison.Ordinal) >= 0 || value.IndexOf("投掷", StringComparison.Ordinal) >= 0 && !value.StartsWith("每剩", StringComparison.Ordinal) || value.IndexOf("提交", StringComparison.Ordinal) >= 0) return UiKit.Teal;
            if (value.IndexOf("镀金", StringComparison.Ordinal) >= 0 || value.IndexOf("金币", StringComparison.Ordinal) >= 0 || value.StartsWith("价格", StringComparison.Ordinal) || value.IndexOf("回收", StringComparison.Ordinal) >= 0) return UiKit.Gold;
            var tint = BadgeTint114(value, false);
            // A value that is no number of the score (a face that changes, a gift) has the ink's quiet colour on a card's small badge;
            // a block this large takes a colour.
            return tint == UiKit.Muted ? Color.Lerp(UiKit.Ink, UiKit.Teal, .35f) : tint;
        }
        private float ValueHeight119(bool big) => Mathf.Ceil(big ? Mathf.Max(80, UiKit.ReadableSize114(21, 16) * 1.3f + 40 * 1.22f + 6) : Mathf.Max(64, UiKit.ReadableSize114(19.5f, 16) * 1.3f + 30 * 1.22f + 4));
        /// <summary>A value on a block of its colour: its picture, the small word and the large number. The label keeps the value as
        /// one text ("加成 +4") and is the sheet's own child, as the badges were. Returns the block's width.</summary>
        private float ValueBlock119(Sheet119 s, string suffix, string value, bool warning, float x, float y, float h, float most)
        {
            value = (value ?? "").Replace(" ▲", "").Replace(" ▼", "").Trim();
            SplitValue119(value, out string word, out string number);
            float small = UiKit.ReadableSize114(s.big ? 21 : 19.5f, 16), large = word.Length == 0 ? UiKit.ReadableSize114(s.big ? 30 : 24, 18) : s.big ? 40 : 30;
            float pad = s.big ? 14 : 11, mark = Mathf.Round(h * .5f), text = Mathf.Ceil(Mathf.Max(PreferredWidth11(word, small), PreferredWidth11(number, large)) * 1.06f) + 3;
            float w = pad + mark + 9 + text + pad;
            if (w > most) { mark = Mathf.Round(h * .36f); w = pad + mark + 7 + text + pad; }
            float room = Mathf.Min(w, most) - (w - text), narrow = Mathf.Min(1, room / text); w = Mathf.Min(w, most);
            var block = Block118(s.root, s.key + "ValueBlock119" + suffix, x, y, w, h, s.tint != null && !warning ? s.tint.Value : ValueTint119(value, warning)); var image = block.GetComponent<Image>();
            Color ink = BadgeInk114(image, value);
            Glyph119(block, "Icon119", warning ? "ban" : InfoIcon119.Value(value), pad, (h - mark) * .5f, mark, ink);
            var label = NoWrap11(UiKit.Text(s.root, s.key + "State" + suffix, value, x + w - pad - room, y, room, h, large, ink, TextAlignmentOptions.MidlineLeft));
            label.fontStyle = FontStyles.Bold; label.characterHorizontalScale = narrow; label.lineSpacing = -14; Marks119(label, new ValueMarks119(small / large));
            return w;
        }

        /// <summary>
        /// What a card does. Every number is a block with its condition beside it; two numbers of one condition stand side by side
        /// under it. The dice of the condition follow, then what the card gains each time. <paramref name="current"/> is what the
        /// card reads now: a card that grows shows that number in place of its first one, any other in a row of its own.
        /// </summary>
        private void Effect119(Sheet119 s, CardCopy114 copy, int star, string current, bool warning, string growth, string id = "Description")
        {
            var parts = EffectParts119.Of(copy.effect); var given = parts.Where(p => !p.growth && !p.Note).ToList();
            float h = ValueHeight119(s.big), size = s.big ? 26 : 21; int block = 0, line = 0; bool grows = parts.Any(p => p.growth) || growth != null;
            string Suffix(int i) => i == 0 ? "" : i.ToString();
            bool Same(string value) { SplitValue119(current, out string now, out _); SplitValue119(value, out string own, out _); return now == own; }
            string lead = given.Count == 0 ? copy.faceValue : given[0].values[0].Text;
            bool replaces = !string.IsNullOrEmpty(current) && !warning && grows && Same(lead) || !string.IsNullOrEmpty(current) && current == copy.faceValue;
            bool own_ = !string.IsNullOrEmpty(current) && !replaces;
            string First(string value) { if (block > 0 || !replaces) return value; return current; }
            void Now()
            {
                // Its own row first: how the card stands comes before what it says.
                float w = ValueBlock119(s, Suffix(block), current, warning, s.x, s.y, h, s.width); block++;
                if (!warning && s.x + w + 60 < s.x + s.width)
                {
                    var now = UiKit.Text(s.root, "Now119", "现在", s.x + w + 14, s.y, s.width - w - 14, h, UiKit.ReadableSize114(s.Text, 16), s.soft, TextAlignmentOptions.MidlineLeft);
                }
                s.y += h + 10;
            }
            void Beside(string text, float left, float top)
            {
                if (string.IsNullOrEmpty(text)) return;
                float em = UiKit.ReadableSize114(size, 16), w = s.x + s.width - left;
                var label = UiKit.Text(s.root, id + Suffix(line++), text, left, top, w, 1, em, s.ink, TextAlignmentOptions.TopLeft); Marks119(label, new NumberMarks119(s.accent));
                label.text = WrapParagraph21(label, text, w - 3); float high = FitHeight(label, 1);
                if (label.text.Count(c => c == '\n') > 1)
                {
                    label.rectTransform.sizeDelta = new Vector2(s.width, 1); label.text = WrapParagraph21(label, text, s.width - 3); high = FitHeight(label, 1);
                    label.rectTransform.anchoredPosition = new Vector2(s.x, -(top + h + 6)); s.y = Mathf.Max(s.y, top + h + 6 + high); return;
                }
                label.rectTransform.anchoredPosition = new Vector2(left, -(top + Mathf.Max(0, (h - high) * .5f))); s.y = Mathf.Max(s.y, top + Mathf.Max(h, high));
            }
            void Above(string text)
            {
                if (string.IsNullOrEmpty(text)) return;
                float em = UiKit.ReadableSize114(size, 16);
                var label = UiKit.Text(s.root, id + Suffix(line++), text, s.x, s.y, s.width, 1, em, s.ink); Marks119(label, new NumberMarks119(s.accent));
                label.text = WrapParagraph21(label, text, s.width - 3); s.y += FitHeight(label, 1) + 6;
            }
            if (own_) Now();
            // A sentence without a number stands beside the printed value of the card ("染红", "复制技能").
            int skip = 0;
            if (given.Count == 0)
            {
                float top = s.y; string text = parts.Count > 0 && parts[0].Note ? parts[0].when : null; if (text != null) skip = 1;
                // Without a printed value the sentence is all there is.
                if (string.IsNullOrEmpty(copy.faceValue)) { Above(text); s.y += 3; goto dice; }
                float w = ValueBlock119(s, Suffix(block), First(copy.faceValue), false, s.x, top, h, s.width * .56f); block++; s.y = top + h;
                Beside(text, s.x + w + 14, top); s.y += 9;
            }
            dice:
            string dice = ExampleOf119(copy.id, star, current); bool drawn = dice == null; float largest = s.big ? 58 : 44;
            void Dice(Rect? beside)
            {
                if (drawn) return;
                if (beside != null) { DiceRow119(s.root, s.key + "ExampleDice119", dice, beside.Value, largest, s.ink); drawn = true; return; }
                var drew = DiceRow119(s.root, s.key + "ExampleDice119", dice, new Rect(s.x + 2, s.y + 2, s.width - 4, largest), largest, s.ink); s.y += drew.y + 12; drawn = true;
            }
            for (int i = skip; i < parts.Count; i++)
            {
                var p = parts[i];
                if (p.growth || p.Note) continue;
                float top = s.y;
                if (p.values.Count == 1)
                {
                    float w = ValueBlock119(s, Suffix(block), First(p.values[0].Text), false, s.x, top, h, s.width * .56f); block++; s.y = top + h;
                    if (p.when.Length > 0) Beside(p.when, s.x + w + 14, top);
                    else if (dice != null && s.width - w > largest * 4) Dice(new Rect(s.x + w + 16, top, s.width - w - 16, h));
                }
                else
                {
                    Above(p.when); top = s.y; float left = s.x, each = (s.width - (p.values.Count - 1) * 8) / p.values.Count;
                    foreach (var v in p.values) { left += ValueBlock119(s, Suffix(block), First(v.Text), false, left, top, h, each) + 8; block++; }
                    s.y = top + h;
                }
                s.y += 9;
            }
            Dice(null);
            bool said = growth == null;
            foreach (var p in parts.Skip(skip).Where(p => p.growth || p.Note))
            {
                float top = s.y; var label = Row119(s, id + Suffix(line++), p.Line, p.growth ? "grow" : null, p.growth ? GoodCue119(s.ground) : (Color?)null);
                if (p.growth && !said) said = Grown119(s, growth, label, top);
            }
            if (!said) { var tint = GoodCue119(s.ground); Row119(s, "Growth114", growth, "grow", tint, true, tint); }
        }
        /// <summary>How much it has gained already, at the right end of the row that says how it gains; false when there is no room.</summary>
        private bool Grown119(Sheet119 s, string growth, TextMeshProUGUI row, float top)
        {
            float em = row.fontSize, w = Mathf.Ceil(PreferredWidth11(growth, em) * 1.05f) + 18, used = row.rectTransform.anchoredPosition.x + row.GetPreferredValues(row.text).x;
            if (row.text.IndexOf('\n') >= 0 || used + w + 8 > s.x + s.width) return false;
            float h = s.y - top - 7 + 4; var chip = Block118(s.root, "GrownChip119", s.x + s.width - w, top - 2, w, h, UiKit.Teal);
            var label = NoWrap11(UiKit.Text(s.root, "Growth114", growth, s.x + s.width - w, top - 2, w, h, em, LabelOn11(chip.GetComponent<Image>()), TextAlignmentOptions.Center)); label.fontStyle = FontStyles.Bold;
            return true;
        }
        /// <summary>The example dice of a card; two cards name dice that change in the run (C45 the colour, C137 the number).</summary>
        private static string ExampleOf119(string id, int star, string current)
        {
            if (id == "C45" && current != null) return current.IndexOf("红", StringComparison.Ordinal) >= 0 ? "r2* r5* b3" : "b2* b5* r3";
            if (id == "C137" && current != null && current.StartsWith("本关明星点数 ", StringComparison.Ordinal) && current[current.Length - 1] >= '1' && current[current.Length - 1] <= '8')
            { char n = current[current.Length - 1]; return "r" + n + "* b" + n + "* b" + (n == '1' ? '2' : '1'); }
            return Examples119.Of(id, star);
        }

        // ---------------------------------------------------------------- the head of a hover
        /// <summary>A coloured band with the picture, the name and small tags after it. <paramref name="draw"/> draws the picture into the
        /// square it is given.</summary>
        private void Head119(Sheet119 s, string name, Color tint, Action<Transform, Rect> draw, float art, IEnumerable<(string text, Color fill, Color ink)> tags, Vector4 frame)
        {
            float em = UiKit.ReadableSize114(25, 18), line = Line11(em), h = Mathf.Max(line + 8, art + 10), left = frame.x + 2, top = frame.w + 2, w = s.root.rect.width - frame.x - frame.z - 4;
            var band = Block118(s.root, "Head119", left, top, w, h, Color.Lerp(UiKit.Paper, tint, .26f)); var ground = band.GetComponent<Image>();
            float x = Mathf.Max(8, s.x - left); if (draw != null) { draw(band, new Rect(x, (h - art) * .5f, art, art)); x += art + 10; }
            var said = tags.Where(t => !string.IsNullOrEmpty(t.text)).ToArray(); float small = UiKit.ReadableSize114(19.5f, 16), chipH = Mathf.Ceil(small * 1.4f), room = w - x - 8;
            float tagsW = said.Sum(t => PreferredWidth11(t.text, small) + 20 + 6); bool below = art > 50 && said.Length > 0;
            var ink = LabelOn11(ground, UiKit.Ink); float nameW = below ? room : Mathf.Max(80, room - tagsW), nameY = below ? h * .5f - line + 5 : (h - line) * .5f;
            // The name is the sheet's own child, like every other text of it.
            var label = NoWrap11(UiKit.Text(s.root, "Name", name, left + x, top + nameY, nameW, line, em, ink, TextAlignmentOptions.MidlineLeft)); label.fontStyle = FontStyles.Bold;
            float wide = label.GetPreferredValues(name).x; if (wide > nameW - 2) label.characterHorizontalScale = (nameW - 2) / wide;
            float cx = left + (below ? x : x + Mathf.Min(wide, nameW) + 10), cy = top + (below ? h * .5f + 7 : (h - chipH) * .5f);
            for (int i = 0; i < said.Length; i++)
            {
                float cw = Mathf.Ceil(PreferredWidth11(said[i].text, small)) + 20; var chip = Block118(s.root, "Tag119_" + i, cx, cy, cw, chipH, said[i].fill);
                NoWrap11(UiKit.Text(chip, "Label", said[i].text, 0, 0, cw, chipH, small, LabelOn11(chip.GetComponent<Image>(), said[i].ink), TextAlignmentOptions.Center)); cx += cw + 6;
            }
            s.y = top + h + 12;
        }
        /// <summary>The paper of a hover; the head and the rows are written on it, then PlaceSheet119 sizes and shows it.</summary>
        private Sheet119 OpenSheet119(string owner, float width, out Vector4 frame)
        {
            art07TooltipOwner = owner; art07Tooltip = UiKit.Frame(overlay, "ContentTooltip", 0, 0, width, 400, UiKit.Paper, UiKit.Ink);
            var ground = art07Tooltip.GetComponent<Image>(); frame = FrameInsets11(ground);
            float pad = Mathf.Max(18, Mathf.Max(frame.x, frame.z) + 8);
            return SheetOn119(art07Tooltip, ground, pad, 14, width - 2 * pad, false);
        }
        private const float SheetMost119 = 1032;
        private float SheetHeight119(Sheet119 s, Vector4 frame) => Mathf.Ceil(s.y - 7 + Mathf.Max(14, frame.y + 8));
        private void PlaceSheet119(Sheet119 s, Vector4 frame, Component anchor, bool besidePool = false)
        {
            var beside = (RectTransform)anchor.transform; if (beside.name == "Inspect" && beside.parent is RectTransform good) beside = good; // the whole good, not only its words
            var corners = new Vector3[4]; beside.GetWorldCorners(corners); float width = s.root.rect.width, height = SheetHeight119(s, frame);
            Vector2 right = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[2])), left = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[1]));
            float x = right.x + 12; if (x + width > 1896) x = left.x - width - 12;
            // Wider than the free side on either hand (a cell in the middle of a wide panel): over the edge of the page rather than over the cell.
            x = besidePool ? 1896 - width : Mathf.Clamp(x, 24, 1896 - width);
            s.root.anchoredPosition = new Vector2(x, -Mathf.Clamp(besidePool ? 456 : right.y, 24, Mathf.Max(24, 1056 - height))); s.root.sizeDelta = new Vector2(width, height);
            UiKit.Component<Art07PanelMotion>(s.root.gameObject).Enter(.08f, .06f, true, reduced);
            var group = s.root.GetComponent<CanvasGroup>(); group.blocksRaycasts = false; group.interactable = false;
        }
        /// <summary>The state of a thing at the foot of its hover: a tick, a bar, a price tag, in the colour of the answer.</summary>
        private void StateRow119(Sheet119 s, string id, string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            bool good = InfoIcon119.Good(text); string icon = InfoIcon119.State(text);
            Color? tint = good ? GoodCue119(s.ground) : icon == "ban" ? CueOn11(s.ground, UiKit.Danger) : icon == "boss" ? CueOn11(s.ground, UiKit.Boss) : (Color?)null;
            Row119(s, id, text, icon, tint, good || icon == "ban", tint);
        }

        // ---------------------------------------------------------------- items, services, upgrades, bosses, loot
        private string KindIcon119(string id) => string.IsNullOrEmpty(id) ? "info" : id.StartsWith(TermContent119, StringComparison.Ordinal) ? TermsNow119().First(t => t.id == id.Substring(TermContent119.Length)).icon : id[0] == 'I' ? "bag" : id[0] == 'O' ? "shop" : id[0] == 'U' ? "tool" : id[0] == 'B' ? "boss" : id[0] == 'L' ? "gift" : id == "gold" ? "coin" : id == "dice" ? "dice" : "hand";
        private static string KindWord119(string id) => string.IsNullOrEmpty(id) ? null : id[0] == 'I' ? "道具" : id[0] == 'O' ? "商店服务" : id[0] == 'U' ? "骰面改造" : id[0] == 'B' ? "首领减益" : id[0] == 'L' ? "战利品" : null;
        private static Color KindTint119(string id) => string.IsNullOrEmpty(id) ? UiKit.Teal : id[0] == 'B' ? UiKit.Boss : id[0] == 'L' || id == "gold" ? UiKit.Gold : id[0] == 'U' ? UiKit.Violet : id[0] == 'O' ? UiKit.Blue : UiKit.Teal;
        private bool BossContent119(string id) => id != null && id.Length > 1 && id[0] == 'B' && char.IsDigit(id[1]) && Config.Modifier(id) != null;
        private bool LootContent119(string id) => id != null && id.Length > 1 && id[0] == 'L' && char.IsDigit(id[1]);
        /// <summary>The picture of a thing in the head of its hover: its illustration on a light plate, or its kind's sign.</summary>
        private void KindArt119(Transform band, Rect r, string content)
        {
            var sprite = content != null && content.Length > 1 && char.IsDigit(content[1]) ? ContentSprite071(content) : null;
            if (sprite != null) { Icon(band, content, r.x, r.y, r.width); return; }
            if (BossContent119(content)) { BossEmblem15(band, "KindEmblem119", content, r.x, r.y, r.width); return; }
            var loot = LootContent119(content) ? LootPictureSprite15(content) : null;
            if (loot != null) { var picture = UiKit.Box(band, "KindLoot119", r.x, r.y, r.width, r.height, Color.white).GetComponent<Image>(); picture.sprite = loot; picture.type = Image.Type.Simple; picture.preserveAspect = true; return; }
            var tint = KindTint119(content); var plate = Block118(band, "KindPlate119", r.x, r.y, r.width, r.height, tint);
            Glyph119(plate, "Icon119", KindIcon119(content), r.width * .17f, r.height * .17f, r.width * .66f, LabelOn11(plate.GetComponent<Image>()));
        }
        /// <summary>The hover of everything that is no card and no die: what it is, its sentence, the dice it changes, its rules a row
        /// each and how it stands now. The first line of <paramref name="description"/> is the sentence, the others are rules.</summary>
        private void ShowContentHover119(Component anchor, string owner, string content, string title, string description, string state, string more, bool besidePool)
        {
            var lines = (description ?? "").Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
            for (float width = 440; ; width = Mathf.Min(1872, width * 1.4f))
            {
                var s = OpenSheet119(owner, width, out var frame); bool pictured = content != null && content.Length > 1 && char.IsDigit(content[1]) && (ContentSprite071(content) != null || BossContent119(content) || LootContent119(content) && LootPictureSprite15(content) != null);
                float art = pictured ? besidePool ? 64 : 76 : 40; string word = KindWord119(content);
                Head119(s, title, KindTint119(content), (band, r) => KindArt119(band, r, content), art, word == null || !pictured ? Array.Empty<(string, Color, Color)>() : new[] { (word, KindTint119(content), UiKit.Paper) }, frame);
                bool known = pictured || KindWord119(content) != null; int said = Math.Min(1, lines.Length);
                if (known && lines.Length > 0)
                {
                    // A good says its number as a card does.
                    if (content[0] == 'B') s.tint = UiKit.Boss;
                    Effect119(s, new CardCopy114 { id = content, effect = lines[0], tips = Array.Empty<string>() }, 1, null, false, null);
                }
                else if (HandContent119(content)) said = HandHover119(s, content, lines);
                else if (lines.Length > 0)
                {
                    float em = UiKit.ReadableSize114(22, 16); var label = UiKit.Text(s.root, "Description", lines[0], s.x, s.y, s.width, 1, em, s.ink); Marks119(label, new NumberMarks119(s.accent));
                    label.text = WrapParagraph21(label, lines[0], s.width - 3); s.y += FitHeight(label, 1) + 8;
                }
                var rules = lines.Skip(said).ToArray(); if (rules.Length > 0) Line119(s, "RulesLine119");
                for (int i = 0; i < rules.Length; i++)
                {
                    bool hint = rules[i].StartsWith(BossHintLead112, StringComparison.Ordinal);
                    Row119(s, "Tip114_" + i, rules[i], hint ? "shield" : null, hint ? GoodCue119(s.ground) : (Color?)null);
                }
                var now = (state ?? "").Split('\n').Where(line => !string.IsNullOrWhiteSpace(line)).ToArray();
                for (int i = 0; i < now.Length; i++) StateRow119(s, i == 0 ? "Standing119" : "Standing119_" + i, now[i]);
                if (!string.IsNullOrEmpty(more)) MoreRow119(s, more);
                if (SheetHeight119(s, frame) > SheetMost119 && width < 1872) { UiKit.Clear(s.root); continue; }
                PlaceSheet119(s, frame, anchor, besidePool); return;
            }
        }
        /// <summary>The sentence of a content item and its rules, a line each; at most <paramref name="most"/> rules.</summary>
        private string InfoText119(string id, int most = 99)
        {
            string brief = ShortText11(id), details = id[0] == 'B' ? Config.Modifier(id).details : null;
            if (id[0] != 'B') return string.Join("\n", PlayerRules11(id).Split('\n').Take(most + 1));
            return string.IsNullOrWhiteSpace(details) || details == brief ? brief : brief + "\n" + string.Join("\n", details.Split('；').Take(most));
        }
        private bool HandContent119(string id) => id != null && (Config.colorDefinitions.Any(d => d.id == id) || Config.handDefinitions.Any(d => d.id == id));
        /// <summary>The hover of a hand or colour upgrade: its dice, why it cannot be played now (the lines before the one with the
        /// number), what it multiplies by now and after. Returns how many lines of the text it has said; the others are rules.</summary>
        private int HandHover119(Sheet119 s, string id, string[] lines)
        {
            var row = HandbookRows118().First(r => r.handId == id); int at = Array.FindIndex(lines, l => l.IndexOf('×') >= 0 || l.IndexOf("牌型倍率", StringComparison.Ordinal) >= 0); if (at < 0) return 0;
            var dice = ExampleOf118(row); var drew = Tiles118(s.root, "HandDice119", dice, PipOf118(row), new Rect(s.x, s.y + 2, s.width, dice.Length > 5 ? 115 : 54), 54, false); s.y += drew.y + 14;
            for (int i = 0; i < at; i++) Row119(s, "NotNow119_" + i, lines[i], "ban", CueOn11(s.ground, UiKit.Danger), true, CueOn11(s.ground, UiKit.Danger));
            Change119(s, "Description", lines[at]); return at + 1;
        }
        /// <summary>A number before and after an upgrade as two blocks with an arrow between them. The line keeps its text in one
        /// label ("升到 3 级 · ×4 → ×5").</summary>
        private void Change119(Sheet119 s, string id, string text)
        {
            var parts = text.Split(new[] { " → " }, StringSplitOptions.None); float h = s.big ? 84 : 60;
            if (parts.Length != 2) { Row119(s, id, text, "up", null, true, null, s.big ? 26 : 22); return; }
            string before = parts[0].Substring(parts[0].LastIndexOf(' ') + 1), said = parts[0].Substring(0, parts[0].Length - before.Length).TrimEnd(' ', '·');
            if (said.Length > 0) Row119(s, id, said, "up", null, true, null, s.big ? 26 : 22);
            float em = UiKit.ReadableSize114(s.big ? 40 : 30, 20), w = Mathf.Min((s.width - 60) / 2, Mathf.Max(110, Mathf.Max(PreferredWidth11(before, em), PreferredWidth11(parts[1], em)) + 36));
            for (int i = 0; i < 2; i++)
            {
                float x = s.x + i * (w + 60); var block = Block118(s.root, "Change119_" + i, x, s.y, w, h, i == 0 ? Tint118(.14f) : UiKit.Gold);
                var label = NoWrap11(UiKit.Text(s.root, id + (i == 0 ? "From" : "To"), i == 0 ? before : parts[1], x, s.y, w, h, em, LabelOn11(block.GetComponent<Image>(), UiKit.Ink), TextAlignmentOptions.Center)); label.fontStyle = FontStyles.Bold;
                if (i == 0) Glyph119(s.root, "ChangeArrow119", "order", x + w + 14, s.y + (h - 32) * .5f, 32, s.accent);
            }
            s.y += h + 12;
        }
        private void MoreRow119(Sheet119 s, string more)
        {
            float em = UiKit.ReadableSize114(19.5f, 16); var label = NoWrap11(UiKit.Text(s.root, "More", more, s.x, s.y - 2, s.width, Line11(em), em, s.soft, TextAlignmentOptions.MidlineRight)); s.y += Line11(em) + 2;
        }

        // ---------------------------------------------------------------- cards
        private static Color RarityHead119(string rarity) => RarityTint13(rarity);
        /// <summary>The hover of a held card, a card on offer or the trait.</summary>
        private bool ShowCardHover119(Component anchor, string owner)
        {
            var sample = SampleCard119(owner); if (ViewState == null && sample == null) return false;
            // The trait reads as its card at one star does, under its own name and first line, without the rows of a card that can
            // be merged, turned into a diamond or sold (V1.1.7 N1-B).
            bool trait = TraitView117.IsTrait(owner);
            var item = trait ? TraitItem117() : ViewState?.controllers.FirstOrDefault(c => c.instanceId == owner);
            bool held = item != null; ShopOffer offer = null;
            if (sample != null) item = sample;
            else if (!held) { offer = ViewState.shop?.offers.FirstOrDefault(o => o.offerId == owner); item = offer?.controller; }
            if (item == null) return false;
            int star = item.star == 2 ? 2 : 1; var copy = CardCopy116(item.definitionId, star);
            if (copy == null) return false;
            bool unique = !trait && CardFaceView116.IsUnique(Config, item.definitionId); string rarity = RarityKey13(copy.id);
            var face = trait ? TraitFace117() : InstanceFace114(item, held);
            for (float width = 440; ; width = Mathf.Min(1872, width * 1.4f))
            {
                var s = OpenSheet119(owner, width, out var frame); var tint = trait ? UiKit.Gold : RarityHead119(rarity);
                Head119(s, trait ? TraitView117.Name(Config, copy.id) : NameOf(copy.id), tint, (band, r) => { if (trait) Glyph119(band, "Trait119", "trait", r.x, r.y, r.width, LabelOn11(band.GetComponent<Image>(), UiKit.Ink)); else RarityGem13(band, rarity, tint, r.center.x, r.center.y, r.width); }, 30,
                    trait ? Array.Empty<(string, Color, Color)>() : new[] { (Art07Rarity(copy.id), tint, UiKit.Paper), (star == 2 ? CardFaceView116.DiamondWord : null, UiKit.Gold, UiKit.Ink), (unique ? CardFaceView116.UniqueWord : null, UiKit.Ink, UiKit.Paper) }, frame);
                if (trait) Row119(s, "TraitRule117", TraitRule117, "trait");
                Effect119(s, copy, star, sample != null ? null : DynamicValue114(face), face.valueWarning, sample != null ? null : GrowthNote114(item, held));
                for (int i = 0; i < copy.tips.Length; ++i) Row119(s, "Tip114_" + i, copy.tips[i]);
                var enchants = CardFaceView116.Enchantments(item); bool sale = held && !trait && ViewState.phase == "Shop"; string hand = held ? HandNote114(item) : null;
                string merges = held && !trait ? CardFaceView116.MergeHint(Config, ViewState.controllers, item) : null;
                if (enchants.Length > 0 || sale || hand != null || merges != null) Line119(s, "NowLine119");
                for (int i = 0; i < enchants.Length; i++) EnchantRow119(s, i == 0 ? "Enchantment114" : "Enchantment114_" + i, enchants[i], i);
                StateRow119(s, "ThisHand114", hand);
                Row119(s, "MergeHint116", merges, "merge", null, true);
                if (sale) Row119(s, "Sale114", SaleText14(item), "tag");
                // A card on offer that merges when it is taken previews that merge (the session's MergePreview); any other one-star card
                // says in one line what its diamond changes.
                var merge = offer == null ? null : MergeLines116(offer);
                if (merge != null) MergeBox119(s, merge);
                else if (star == 1 && !trait) DiamondBox119(s, copy, CardCopy116(item.definitionId, 2), unique, false);
                if (copy.more.Length > 0) MoreRow119(s, "点开看详情");
                if (SheetHeight119(s, frame) > SheetMost119 && width < 1872) { UiKit.Clear(s.root); continue; }
                PlaceSheet119(s, frame, anchor); return true;
            }
        }
        /// <summary>An enchantment: its own badge and what it gives.</summary>
        private void EnchantRow119(Sheet119 s, string id, string enchant, int index)
        {
            var label = Row119(s, id, EnchantLabel(enchant), "enchant"); if (label == null) return;
            var mark = (RectTransform)s.root.Find(id + "Icon119"); var sprite = EnchantSprite(enchant); if (sprite == null) return;
            var image = mark.GetComponent<Image>(); image.sprite = sprite; image.color = Color.white;
        }
        /// <summary>The last part of a card's sheet, on a gold ground: the diamond it can become. A hover says only what changes, a
        /// page says it as the card's own effect.</summary>
        private void DiamondBox119(Sheet119 s, CardCopy114 copy, CardCopy114 diamond, bool unique, bool page)
        {
            float top = s.y; var box = Block118(s.root, "DiamondBox119", s.x - 8, top, s.width + 16, 10, Color.Lerp(UiKit.Paper, UiKit.Gold, .24f)); var ground = box.GetComponent<Image>();
            var inner = SheetOn119(s.root, ground, s.x + 2, top + 9, s.width - 4, s.big); var tint = CueOn11(ground, PaperHeading118);
            if (page)
            {
                Row119(inner, "DiamondPreview116Title", CardFaceView116.PreviewHeading(Config, unique), "diamond", tint, true, tint);
                // The page writes the diamond as it writes the card.
                inner.key = "Diamond"; Effect119(inner, diamond, 2, null, false, null, "DiamondPreview116Body");
            }
            else Row119(inner, "DiamondPreview116", CardFaceView116.DiamondWord + "：" + EffectParts119.Change(copy.effect, diamond.effect), "diamond", tint);
            box.sizeDelta = new Vector2(box.sizeDelta.x, inner.y + 3 - top); s.y = inner.y + 12;
        }
        private void MergeBox119(Sheet119 s, ShopLootView116.MergeLines merge)
        {
            float top = s.y; var box = Block118(s.root, "DiamondBox119", s.x - 8, top, s.width + 16, 10, Color.Lerp(UiKit.Paper, UiKit.Gold, .24f)); var ground = box.GetComponent<Image>();
            var inner = SheetOn119(s.root, ground, s.x + 2, top + 9, s.width - 4, s.big); var tint = CueOn11(ground, PaperHeading118);
            Row119(inner, "MergePreviewTitle116", merge.heading, "merge", tint, true, tint);
            Row119(inner, "MergeEffect116", merge.effect, "diamond"); Row119(inner, "MergeEnchantments116", merge.enchantments, "enchant");
            Row119(inner, "MergeCashOut116", merge.cashOut, "coin"); Row119(inner, "MergeGrowth116", merge.growth, "grow"); Row119(inner, "MergeCount116", merge.count, "slot");
            box.sizeDelta = new Vector2(box.sizeDelta.x, inner.y + 3 - top); s.y = inner.y + 12;
        }
    }
}
