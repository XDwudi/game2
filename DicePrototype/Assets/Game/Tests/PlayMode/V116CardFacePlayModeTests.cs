using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using DiceCraft.Presentation;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.6 work package W7c (docs/specs/v116/briefs/W7C_CARD_FACE.md, acceptance W7C-1 to W7C-5 and W7C-7): the card face,
    /// hover, details and handbook in the real interface at the window size of the run (1920x1080 or 1280x720). Every new
    /// mark is checked for being seen: drawn, inside its card, clear of every printed glyph, value chip, ordinal disc and
    /// rarity gem, badges clear of each other and in the order of Enchantments(); the diamond layer differs from the
    /// one-star frame in measured pixels. Texts are checked against the configuration, the card-copy catalog's diamond
    /// object and the rules' readings. Screenshots after CP1 go to evidence/v117/ui/regress/w7c/ (p1.1.7: not tracked).
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        // ---- drawing a card through the real template ------------------------------------------------------------------
        private static readonly Type FaceType116 = typeof(GameApp).GetNestedType("CardFace13", BindingFlags.NonPublic);
        private static readonly MethodInfo DrawCardMethod116 = typeof(GameApp).GetMethod("DrawCard13", BindingFlags.NonPublic | BindingFlags.Instance);
        private static ControllerInstance Card116(string id, int star, int serial, params string[] enchants)
        {
            var c = new ControllerInstance { definitionId = id, instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, star = star,
                state = new ControllerDynamicState { activeColor = id == "C45" ? "blue" : null } };
            c.SetEnchantments(enchants); return c;
        }
        private object Face116(ControllerInstance c, int ordinal = 0, long price = -1)
        {
            var face = Activator.CreateInstance(FaceType116, true);
            FaceType116.GetField("contentId").SetValue(face, c.definitionId);
            FaceType116.GetField("instance").SetValue(face, c);
            FaceType116.GetField("enchantment").SetValue(face, c.enchantmentId);
            if (ordinal > 0) FaceType116.GetField("ordinal").SetValue(face, ordinal);
            if (price >= 0) FaceType116.GetField("price").SetValue(face, price);
            return face;
        }
        private static Vector2 CardSize116(GameApp.CardSize13 size)
            => size == GameApp.CardSize13.Tile ? new Vector2(100, 104) : size == GameApp.CardSize13.Compact ? new Vector2(280, 117) : size == GameApp.CardSize13.Shop ? new Vector2(220, 348) : new Vector2(210, 244);
        private RectTransform DrawFace116(Transform parent, string name, float x, float y, GameApp.CardSize13 size, object face)
        {
            var s = CardSize116(size);
            return (RectTransform)((Button)DrawCardMethod116.Invoke(app, new object[] { parent, name, x, y, s.x, s.y, face, size, null, true })).transform;
        }
        /// <summary>The variants every size is drawn in: one star and diamond of a growth card, one star and diamond of a
        /// unique card, a diamond with three enchantments, one with five, and a unique diamond with five.</summary>
        private static ControllerInstance[] Variants116(int serial) => new[]
        {
            Card116("C56", 1, serial), Card116("C56", 2, serial + 1), Card116("C47", 1, serial + 2, "mult2"), Card116("C47", 2, serial + 3, "roll1", "base10", "mult2"),
            Card116("C56", 2, serial + 4, "roll1", "base10", "mult2"), Card116("C08", 2, serial + 5, "submit1", "mult2", "roll1", "slotless", "base10"),
            Card116("C54", 2, serial + 6, "base10", "mult2", "roll1", "submit1", "slotless"),
        };

        // ---- "看得见" for the new marks of one card -------------------------------------------------------------------------
        private static Transform Active116(Transform root, string path) { var t = root.Find(path); return t != null && t.gameObject.activeInHierarchy ? t : null; }
        private static float OverlapArea116(Rect a, Rect b) => Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
        /// <summary>
        /// The diamond layer and its star mark (a diamond only), the unique tag (a unique card only) and every enchantment badge
        /// are drawn and inside the card; none covers a printed glyph (every text of the card passes W13GlyphCheck: complete,
        /// in its box and frame, not covered by an image drawn after it), a value chip or strip, the ordinal disc, the rarity
        /// gem or the price button; the badges are clear of each other and run in the order of Enchantments() (a row left to
        /// right, a column top to bottom); the tag covers at most a third of the picture and not its centre.
        /// </summary>
        private void CheckCardMarks116(RectTransform card, ControllerInstance c, GameApp.CardSize13 size, string scope, List<string> errors)
        {
            var order = app.canvas.GetComponentsInChildren<Graphic>(false);
            var box = V06ScreenRect(card);
            var glyphs = new List<Rect>();
            foreach (var label in card.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if (string.IsNullOrWhiteSpace(label.text)) continue;
                var rects = W13GlyphCheck(label, scope, order, errors);
                if (label.name != "UniqueTagLabel116" && label.name != "DiamondTagLabel116") glyphs.AddRange(rects);
            }
            var solid = card.GetComponentsInChildren<RectTransform>(false)
                .Where(t => t.name.StartsWith("ValueBadge13", StringComparison.Ordinal) || t.name == "TileValue114" || t.name == "OrdinalDisc11" || t.name == "RarityGem13" || t.name == "PriceButton13" || t.name.StartsWith("Buy_", StringComparison.Ordinal))
                .Select(t => (t.name, rect: V06ScreenRect(t))).ToList();
            void Clear(Rect r, string what)
            {
                if (!Inside115(r, box)) errors.Add(scope + ": " + what + " " + r + " is not inside the card " + box);
                if (glyphs.Any(g => W13Overlap(r, g))) errors.Add(scope + ": " + what + " covers a printed glyph");
                foreach (var s in solid) if (W13Overlap(r, s.rect)) errors.Add(scope + ": " + what + " covers " + s.name);
            }
            var marks = new List<(string, Rect)>();
            var frame = Active116(card, "DiamondFrame116");
            if (c.star == 2)
            {
                if (frame == null) errors.Add(scope + ": a diamond without the diamond layer");
                else
                {
                    foreach (string part in new[] { "DiamondMark116/StarMark116", "DiamondFrame116/Corner0", "DiamondFrame116/Corner1", "DiamondFrame116/Corner2" })
                    {
                        var t = Active116(card, part); if (t == null) { errors.Add(scope + ": no " + part); continue; }
                        var r = V06ScreenRect((RectTransform)t); Clear(r, part); marks.Add((part, r));
                    }
                    var gold = Active116(frame, "Gold"); if (gold == null || !Inside115(V06ScreenRect((RectTransform)gold), box)) errors.Add(scope + ": the gold line is not inside the card");
                }
            }
            else if (frame != null || Active116(card, "DiamondMark116") != null) errors.Add(scope + ": a one-star card has the diamond layer");
            var diamondTag = Active116(card, "DiamondTag116");
            if (c.star == 2 && size != GameApp.CardSize13.Tile)
            {
                var label = Active116(card, "DiamondTag116/DiamondTagLabel116")?.GetComponent<TextMeshProUGUI>();
                if (diamondTag == null || label == null || label.text != "钻石") errors.Add(scope + ": missing diamond word");
                else
                {
                    var bounds = V06ScreenRect((RectTransform)diamondTag);
                    Clear(bounds, "diamond tag"); marks.Add(("DiamondTag116", bounds));
                    var title = Active116(card, "Name").GetComponent<TextMeshProUGUI>();
                    var titleBox = V06ScreenRect(title.rectTransform);
                    if (Mathf.Abs(titleBox.center.y - bounds.center.y) > 1 || bounds.xMin < titleBox.xMax - 1)
                        errors.Add(scope + ": diamond tag is not beside the name");
                    if (W11bGlyphRects(label).Any(g => !Inside115(g, bounds))) errors.Add(scope + ": diamond word outside its tag");
                    if (label.fontSize < UiKit.ReadableSize114(19.5f, 16) - .01f) errors.Add(scope + ": small diamond word");
                    if (diamondTag.GetComponentsInChildren<Graphic>(false).Any(g => g.raycastTarget)) errors.Add(scope + ": diamond tag takes clicks");
                }
            }
            else if (diamondTag != null) errors.Add(scope + ": a one-star card or a tile shows the diamond word");
            var tag = Active116(card, "UniqueTag116");
            // A tile draws no tag (W7C_NOTES, reading C-02); every other size does.
            if (app.Config.shop.uniqueControllerIds.Contains(c.definitionId) && size != GameApp.CardSize13.Tile)
            {
                if (tag == null) errors.Add(scope + ": a unique card without its tag");
                else
                {
                    const string word = "唯一";
                    var label = Active116(card, "UniqueTag116/UniqueTagLabel116")?.GetComponent<TextMeshProUGUI>();
                    if (label == null || label.text != word) errors.Add(scope + ": the tag says '" + label?.text + "', expected '" + word + "'");
                    var r = V06ScreenRect((RectTransform)tag); Clear(r, "the unique tag"); marks.Add(("UniqueTag116", r));
                    var art = card.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name.StartsWith("Icon_", StringComparison.Ordinal));
                    if (art != null)
                    {
                        var a = V06ScreenRect(art);
                        if (OverlapArea116(r, a) > a.width * a.height / 3) errors.Add(scope + ": the tag covers more than a third of the picture");
                        if (r.Contains(a.center)) errors.Add(scope + ": the tag covers the picture's centre");
                    }
                }
            }
            else if (tag != null) errors.Add(scope + ": " + (size == GameApp.CardSize13.Tile ? "a tile" : "a card that is not unique") + " has the tag");
            var ids = c.Enchantments(); var badges = new List<Rect>();
            for (int i = 0; i < ids.Length; i++)
            {
                var badge = Active116(card, (i == 0 ? "EnchantFrame" : "EnchantFrame" + i) + "/Badge");
                if (badge == null) { errors.Add(scope + ": badge " + i + " (" + ids[i] + ") is not drawn"); continue; }
                var image = badge.GetComponent<Image>();
                if (image.sprite == null || !image.sprite.name.EndsWith(ids[i], StringComparison.Ordinal)) errors.Add(scope + ": badge " + i + " shows " + image.sprite?.name + ", expected " + ids[i]);
                var r = V06ScreenRect((RectTransform)badge); Clear(r, "badge " + i); badges.Add(r);
            }
            if (Active116(card, "EnchantFrame" + (ids.Length == 0 ? "" : ids.Length.ToString(CultureInfo.InvariantCulture))) != null) errors.Add(scope + ": more badges than enchantments");
            for (int i = 0; i < badges.Count; i++)
            {
                for (int j = i + 1; j < badges.Count; j++) if (W13Overlap(badges[i], badges[j])) errors.Add(scope + ": badges " + i + " and " + j + " overlap");
                foreach (var m in marks) if (W13Overlap(badges[i], m.Item2)) errors.Add(scope + ": badge " + i + " overlaps " + m.Item1);
                if (i == 0) continue;
                bool row = Mathf.Abs(badges[i].center.y - badges[0].center.y) < 1;
                if (row ? badges[i].xMin <= badges[i - 1].xMax - 1 : badges[i].yMax >= badges[i - 1].yMin + 1) errors.Add(scope + ": badge " + i + " is out of order");
            }
            for (int i = 0; i < marks.Count; i++) for (int j = i + 1; j < marks.Count; j++)
                if (marks[i].Item1.EndsWith("Tag116", StringComparison.Ordinal) || marks[j].Item1.EndsWith("Tag116", StringComparison.Ordinal)) if (W13Overlap(marks[i].Item2, marks[j].Item2)) errors.Add(scope + ": " + marks[i].Item1 + " overlaps " + marks[j].Item1);
        }

        /// <summary>The share of the pixels of two equal screen rects, in a band <paramref name="band"/> pixels wide along their
        /// edges, whose colours differ by more than 15 % (mean of the three channels).</summary>
        private static float BandDifference116(Texture2D shot, Rect a, Rect b, int band)
        {
            int w = Mathf.FloorToInt(Mathf.Min(a.width, b.width)) - 1, h = Mathf.FloorToInt(Mathf.Min(a.height, b.height)) - 1;
            int ax = Mathf.CeilToInt(a.xMin), ay = Mathf.CeilToInt(a.yMin), bx = Mathf.CeilToInt(b.xMin), by = Mathf.CeilToInt(b.yMin);
            int n = 0, differ = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                if (x >= band && y >= band && x < w - band && y < h - band) continue;
                var p = shot.GetPixel(ax + x, ay + y); var q = shot.GetPixel(bx + x, by + y);
                float d = (Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b)) / 3;
                n++; if (d > .15f) differ++;
            }
            return n == 0 ? 0 : differ / (float)n;
        }

        private string W7cShots116 => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v117", "ui", "regress", "w7c"));
        /// <summary>A passing notice ("已应用…") fades after about two seconds; review pictures wait for it. A hover is shown
        /// only after this wait (its own pointer check would otherwise close it while the picture waits).</summary>
        private IEnumerator WaitToasts116()
        {
            double limit = Time.realtimeSinceStartupAsDouble + 4;
            while ((HasActive("Toast") || HasActive("ToastSecond")) && Time.realtimeSinceStartupAsDouble < limit) yield return null;
        }
        /// <summary>
        /// Waits (at most 4 s) until the screen has settled for a review picture, then asserts it, so that a picture taken
        /// in the middle of a fade fails instead of passing silently: the copy a closed dialog fades out with
        /// (ModalFadeTail07) is gone; the modal layer holds no dialog, or, when a dialog is the picture's subject, exactly one
        /// whose entrance has finished; an open hover has finished its entrance; a passing notice is waited for when asked.
        /// </summary>
        private IEnumerator Settle116(bool waitToasts, bool dialog)
        {
            var layer = app.canvas.transform.Find("ModalLayer");
            bool TailOn() { var t = app.canvas.transform.Find("ModalFadeTail07"); return t != null && t.gameObject.activeInHierarchy; }
            Transform[] Open(string name) => layer.Cast<Transform>().Where(t => t.name == name && t.gameObject.activeInHierarchy).ToArray();
            bool Entering(Transform panel) { var m = panel.GetComponent<Art07PanelMotion>(); return m != null && (m.IsPlaying || m.Alpha < .999f); }
            bool Toast() => waitToasts && (HasActive("Toast") || HasActive("ToastSecond"));
            bool Settled()
            {
                var dialogs = Open("Dialog");
                return !TailOn() && !Toast() && !Open("ContentTooltip").Any(Entering) && (dialog ? dialogs.Length == 1 && !Entering(dialogs[0]) : dialogs.Length == 0);
            }
            double limit = Time.realtimeSinceStartupAsDouble + 4;
            while (!Settled() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Assert.That(TailOn(), Is.False, "a closed dialog is still fading out (ModalFadeTail07) over the picture");
            var open = Open("Dialog");
            if (dialog)
            {
                Assert.That(open.Length, Is.EqualTo(1), "exactly the dialog the picture shows");
                Assert.That(Entering(open[0]), Is.False, "the dialog is still fading in");
            }
            else Assert.That(open.Length, Is.Zero, "no dialog over the screen");
            Assert.That(Open("ContentTooltip").Any(Entering), Is.False, "the hover is still fading in");
        }
        private IEnumerator ShotW7c116(string name, bool waitToasts = true, bool dialog = false)
        {
            yield return Settle116(waitToasts, dialog);
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { Directory.CreateDirectory(W7cShots116); File.WriteAllBytes(Path.Combine(W7cShots116, name + "-" + Screen.width + "x" + Screen.height + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }
        private void AssertWindow116() => Assert.That(Screen.width == 1920 && Screen.height == 1080 || Screen.width == 1280 && Screen.height == 720, "run in a fixed 1080p or 720p window");

        // ---- W7C-1, W7C-2: every size, every variant ------------------------------------------------------------------
        /// <summary>
        /// W7C-1, W7C-2: the four sizes of the card template (Shop, Table, Compact, Tile) each draw a one-star and a diamond
        /// growth card, a one-star and a diamond unique card, and diamonds with three and five enchantments (one of them unique):
        /// the diamond layer and star mark only on diamonds, the tag only on unique cards, the diamond's short text is the
        /// catalog's diamond text, every mark and badge is seen (CheckCardMarks116), and the frame band of the diamond differs
        /// from the one-star card's in at least a tenth of its pixels. Writes the CP1 screenshots "card-faces-*".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_1_EverySizeDrawsDiamondUniqueAndEveryEnchantmentVisibly()
        {
            AssertWindow116();
            StartRun("11611");
            bool reduced = UiKit.ReducedMotion, sway = Art07ButtonMotion.IdleSway072;
            UiKit.ReducedMotion = true; Art07ButtonMotion.IdleSway072 = false;
            var sheet = UiKit.Rect(app.canvas.transform, "W7cCardSheet116", 0, 0, 1920, 1080);
            var errors = new List<string>();
            var catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.ToDictionary(c => c.id);
            try
            {
                foreach (GameApp.CardSize13 size in Enum.GetValues(typeof(GameApp.CardSize13)))
                {
                    UiKit.Clear(sheet);
                    UiKit.Box(sheet, "Backdrop", 0, 0, 1920, 1080, UiKit.Background);
                    UiKit.Text(sheet, "SizeName", size + " · 一星 / 钻石 / 唯一 / 多附魔", 40, 20, 1200, 50, 26, UiKit.TextColor);
                    var variants = Variants116(9000 + (int)size * 10);
                    var cards = new RectTransform[variants.Length];
                    var s = CardSize116(size); float stride = size == GameApp.CardSize13.Compact ? 600 : 300, rowH = s.y + 60;
                    int perRow = size == GameApp.CardSize13.Compact ? 3 : 6;
                    for (int i = 0; i < variants.Length; i++)
                        cards[i] = DrawFace116(sheet, "W7cCard" + i, 60 + (i % perRow) * stride, 90 + (i / perRow) * rowH, size,
                            Face116(variants[i], size == GameApp.CardSize13.Shop ? 0 : i + 1, size == GameApp.CardSize13.Shop ? 5 : -1));
                    yield return null; Canvas.ForceUpdateCanvases();
                    for (int i = 0; i < variants.Length; i++)
                    {
                        string scope = size + "/" + i + "/" + variants[i].definitionId + (variants[i].star == 2 ? " diamond" : "");
                        CheckCardMarks116(cards[i], variants[i], size, scope, errors);
                        // The short text is the catalog's words at the card's star (a mini card shows it only when it fits whole).
                        var copy = catalog[variants[i].definitionId];
                        var body = Active116(cards[i], "ShortText11")?.GetComponent<TextMeshProUGUI>();
                        string expected = variants[i].star == 2 ? copy.diamond.faceText : copy.faceText;
                        if (size != GameApp.CardSize13.Tile && body != null && body.text.Replace("\n", "") != expected) errors.Add(scope + ": short text '" + body.text + "', expected '" + expected + "'");
                        if (size == GameApp.CardSize13.Shop || size == GameApp.CardSize13.Table) Assert.That(body, Is.Not.Null, scope + " prints its short text");
                    }
                    // The static value of a card without a reading is the catalog's: C47's diamond values (加成 +0.9 / 得分 ×1.07).
                    if (size == GameApp.CardSize13.Shop || size == GameApp.CardSize13.Table)
                    {
                        var state = cards[3].Find("State").GetComponent<TextMeshProUGUI>().text + " " + cards[3].Find("State1").GetComponent<TextMeshProUGUI>().text;
                        Assert.That(state, Is.EqualTo(catalog["C47"].diamond.faceValue), size + ": the diamond C47's values");
                        Assert.That(cards[2].Find("State").GetComponent<TextMeshProUGUI>().text + " " + cards[2].Find("State1").GetComponent<TextMeshProUGUI>().text, Is.EqualTo(catalog["C47"].faceValue));
                    }
                    yield return Settle116(false, false);
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        int band = Mathf.Max(4, Mathf.RoundToInt(10f * Screen.height / 1080));
                        float differ = BandDifference116(shot, V06ScreenRect(cards[0]), V06ScreenRect(cards[1]), band);
                        TestContext.WriteLine(size + ": " + (differ * 100).ToString("F1", CultureInfo.InvariantCulture) + "% of the frame band differs (one star C56 / diamond C56)");
                        if (differ < .1f) errors.Add(size + ": the diamond frame differs from the one-star frame in only " + differ.ToString("P1", CultureInfo.InvariantCulture) + " of the band");
                        float same = BandDifference116(shot, V06ScreenRect(cards[1]), V06ScreenRect(cards[4]), band);
                        TestContext.WriteLine(size + ": control, two diamonds differ in " + (same * 100).ToString("F1", CultureInfo.InvariantCulture) + "% of the band");
                        Directory.CreateDirectory(W7cShots116);
                        File.WriteAllBytes(Path.Combine(W7cShots116, "card-faces-" + size.ToString().ToLowerInvariant() + "-" + Screen.width + "x" + Screen.height + ".png"), shot.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(shot); }
                }
            }
            finally
            {
                UiKit.ReducedMotion = reduced; Art07ButtonMotion.IdleSway072 = sway;
                sheet.gameObject.SetActive(false); UnityEngine.Object.Destroy(sheet.gameObject);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>
        /// W7C-1: all 153 cards as diamonds in the Table, Shop and Compact sizes print the catalog's diamond words: the short
        /// text is the diamond faceText (whole, in its box, every glyph drawn), and a card without a changing value shows the
        /// diamond faceValue on its chips. A diamond whose words do not fit is listed (TestContext) and fails the case.
        /// </summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7C_1_All153DiamondFacesPrintTheCatalogsDiamondWords()
        {
            AssertWindow116();
            StartRun("11613");
            var catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.ToDictionary(c => c.id);
            Assert.That(catalog.Count, Is.EqualTo(153));
            var view = UiKit.Rect(app.canvas.transform, "W7cDiamondFaces116", 0, 0, 1920, 1080);
            var errors = new List<string>(); int faces = 0;
            try
            {
                int serial = 9500;
                foreach (var definition in app.Config.controllers)
                {
                    var copy = catalog[definition.id];
                    foreach (var mode in new[] { GameApp.CardSize13.Table, GameApp.CardSize13.Shop, GameApp.CardSize13.Compact })
                    {
                        UiKit.Clear(view);
                        var c = Card116(definition.id, 2, serial++);
                        var card = DrawFace116(view, "Diamond_" + definition.id, 40, 40, mode, Face116(c, mode == GameApp.CardSize13.Shop ? 0 : 3, mode == GameApp.CardSize13.Shop ? 5 : -1));
                        Canvas.ForceUpdateCanvases();
                        string scope = definition.id + "/" + mode;
                        CheckCardMarks116(card, c, mode, scope, errors);
                        var body = Active116(card, "ShortText11")?.GetComponent<TextMeshProUGUI>();
                        if (mode != GameApp.CardSize13.Compact && body == null) errors.Add(scope + ": no short text");
                        if (body != null && body.text.Replace("\n", "") != copy.diamond.faceText) errors.Add(scope + ": short text '" + body.text + "' is not the diamond's '" + copy.diamond.faceText + "'");
                        bool changing = ControllerRules.HasGrowth(definition.id) || definition.id == "C141" || definition.id == "C45" || definition.id == "C41" || definition.id == "C52" || definition.id == "C137" || definition.id == "C63";
                        if (!changing)
                        {
                            string badge = card.Find("State")?.GetComponent<TextMeshProUGUI>()?.text;
                            var second = Active116(card, "State1"); if (second != null) badge += " " + second.GetComponent<TextMeshProUGUI>().text;
                            if (badge != copy.diamond.faceValue) errors.Add(scope + ": values '" + badge + "' are not the diamond's '" + copy.diamond.faceValue + "'");
                        }
                        faces++;
                    }
                    if (faces % 30 == 0) yield return null;
                }
            }
            finally { view.gameObject.SetActive(false); UnityEngine.Object.Destroy(view.gameObject); }
            Assert.That(faces, Is.EqualTo(153 * 3));
            foreach (var e in errors) TestContext.WriteLine(e);
            Assert.That(errors, Is.Empty, string.Join("\n", errors.Take(60)));
        }

        /// <summary>
        /// W7C-1 (six styles): in each of the six styles the Shop and Table sizes draw the diamond layer, its star mark and the
        /// unique tag where they belong, seen (CheckCardMarks116), with the diamond frame band differing from the one-star one.
        /// At 1080p it writes the side-by-side overview "six-themes-diamond" (the brief runs this once per style at 1080p).
        /// </summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7C_1_SixStylesDrawTheDiamondLayerAndTheUniqueTag()
        {
            AssertWindow116();
            StartRun("11612");
            string prior = app.ThemeId11;
            bool reduced = UiKit.ReducedMotion, sway = Art07ButtonMotion.IdleSway072;
            UiKit.ReducedMotion = true; Art07ButtonMotion.IdleSway072 = false;
            // On the canvas itself: a theme switch redraws (and first clears) the main view.
            var sheet = UiKit.Rect(app.canvas.transform, "W7cThemeSheet116", 0, 0, 1920, 1080);
            var errors = new List<string>();
            var crops = new List<Texture2D>();
            var region = new Rect(40, 80, 1240, 680); // design units, top-left origin: the two rows below
            try
            {
                foreach (string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme); Assert.That(app.ThemeId11, Is.EqualTo(theme));
                    UiKit.Release(sheet);
                    UiKit.Box(sheet, "Backdrop", 0, 0, 1920, 1080, UiKit.Background);
                    UiKit.Text(sheet, "ThemeName", theme, 50, 86, 600, 40, 26, UiKit.TextColor);
                    var variants = new[] { Card116("C56", 1, 9101), Card116("C56", 2, 9102), Card116("C47", 1, 9103, "mult2"),
                        Card116("C54", 2, 9104, "base10", "mult2", "roll1", "submit1", "slotless"), Card116("C155", 2, 9105, "roll1") };
                    var rows = new List<RectTransform[]>();
                    foreach (var size in new[] { GameApp.CardSize13.Shop, GameApp.CardSize13.Table })
                    {
                        float y = size == GameApp.CardSize13.Shop ? 130 : 500;
                        rows.Add(variants.Select((c, i) => DrawFace116(sheet, "W7cTheme" + size + i, 60 + i * 244, y, size, Face116(c, size == GameApp.CardSize13.Shop ? 0 : i + 1, size == GameApp.CardSize13.Shop ? 5 : -1))).ToArray());
                    }
                    yield return null; Canvas.ForceUpdateCanvases();
                    for (int r = 0; r < rows.Count; r++) for (int i = 0; i < variants.Length; i++)
                        CheckCardMarks116(rows[r][i], variants[i], r == 0 ? GameApp.CardSize13.Shop : GameApp.CardSize13.Table, theme + "/" + (r == 0 ? "Shop" : "Table") + "/" + i, errors);
                    yield return Settle116(false, false);
                    yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    int band = Mathf.Max(4, Mathf.RoundToInt(10f * Screen.height / 1080));
                    foreach (var row in rows)
                    {
                        float differ = BandDifference116(shot, V06ScreenRect(row[0]), V06ScreenRect(row[1]), band);
                        TestContext.WriteLine(theme + ": " + (differ * 100).ToString("F1", CultureInfo.InvariantCulture) + "% of the frame band differs");
                        if (differ < .1f) errors.Add(theme + ": the diamond frame differs from the one-star frame in only " + differ.ToString("P1", CultureInfo.InvariantCulture) + " of the band");
                    }
                    float k = Screen.height / 1080f;
                    int cx = Mathf.RoundToInt(region.x * k), cw = Mathf.RoundToInt(region.width * k), ch = Mathf.RoundToInt(region.height * k), cy = Screen.height - Mathf.RoundToInt((region.y + region.height) * k);
                    var crop = new Texture2D(cw, ch, TextureFormat.RGB24, false); crop.SetPixels(shot.GetPixels(cx, cy, cw, ch)); crop.Apply(); crops.Add(crop);
                    UnityEngine.Object.Destroy(shot);
                }
                // Six crops, two columns by three rows.
                int pw = crops[0].width, ph = crops[0].height;
                var overview = new Texture2D(pw * 2, ph * 3, TextureFormat.RGB24, false);
                for (int i = 0; i < crops.Count; i++) overview.SetPixels((i % 2) * pw, (2 - i / 2) * ph, pw, ph, crops[i].GetPixels());
                overview.Apply();
                Directory.CreateDirectory(W7cShots116);
                File.WriteAllBytes(Path.Combine(W7cShots116, "six-themes-diamond-" + Screen.width + "x" + Screen.height + ".png"), overview.EncodeToPNG());
                UnityEngine.Object.Destroy(overview);
            }
            finally
            {
                foreach (var crop in crops) UnityEngine.Object.Destroy(crop);
                UiKit.ReducedMotion = reduced; Art07ButtonMotion.IdleSway072 = sway;
                sheet.gameObject.SetActive(false); UnityEngine.Object.Destroy(sheet.gameObject);
                app.ApplyTheme11(prior);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // ---- the real screens: play row, shop shelf and build tiles ---------------------------------------------------
        /// <summary>A debug scene of the G147 table (five locked blue sixes) holding the given cards.</summary>
        private DebugScene Scene116(params ControllerInstance[] cards)
        {
            var scene = FxScene07(s =>
            {
                int serial = s.controllers[0].acquiredSerial;
                s.controllers = cards.Select((c, i) => { var x = c.Clone(); x.instanceId = "ITEM_" + (serial + i).ToString("D5"); x.acquiredSerial = serial + i; return x; }).ToList();
                s.mimicBindings = null;
            });
            if (HasActive("RunDebugScene")) Click("RunDebugScene");
            Canvas.ForceUpdateCanvases();
            return scene;
        }
        /// <summary>
        /// W7C-1, W7C-2 in the real screens: the play row (Table size) of a debug scene with a diamond growth card, a unique
        /// diamond with three enchantments, a one-star card with one and a unique one-star card, and a diamond with five; then
        /// a formal shop with a unique card on the shelf and a diamond and a unique card in the build row. Every card is seen
        /// (CheckCardMarks116). Writes "play-row-*" and "shop-*".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_1_ThePlayRowAndTheShopDrawTheMarksOfTheRealCards()
        {
            AssertWindow116();
            app.ApplyTheme11(GameTheme.DefaultId);
            var scene = Scene116(Card116("C56", 2, 1), Card116("C47", 2, 2, "roll1", "base10", "mult2"), Card116("C08", 1, 3, "mult2"), Card116("C54", 1, 4),
                Card116("C55", 2, 5, "submit1", "mult2", "roll1", "slotless", "base10"));
            yield return W11Settle();
            var errors = new List<string>();
            foreach (var c in app.Session.State.controllers)
            {
                var card = FindActive<RectTransform>("Controller_" + c.instanceId);
                Assert.That(card.Find("Name").GetComponent<TextMeshProUGUI>().text, Is.EqualTo(app.Config.Controller(c.definitionId).displayName));
                CheckCardMarks116(card, c, GameApp.CardSize13.Table, "play/" + c.definitionId, errors);
            }
            yield return ShotW7c116("play-row");
            Assert.That(errors, Is.Empty, string.Join("\n", errors));

            // A formal shop: a unique card on the shelf, a diamond growth card with three enchantments and a unique card owned.
            var state = W14ShopFixture(false);
            state.controllerOfferPurchases += 1; AddBoundaryOffer(state, "w7c-unique-offer", "controller", "C47");
            state.controllers.Clear();
            var owned = BoundaryController(state, "C56"); owned.star = 2; owned.SetEnchantments("mult2", "roll1", "base10"); owned.state.growth = 40;
            var unique = BoundaryController(state, "C54"); unique.state.growth = 15;
            state.controllers.Add(owned); state.controllers.Add(unique); state.controllers.Add(BoundaryController(state, "C08", "slotless"));
            yield return W14Load(state);
            app.ApplyTheme11(GameTheme.DefaultId); yield return W11Settle();
            foreach (var c in app.Session.State.controllers)
                CheckCardMarks116(FindActive<RectTransform>("Controller_" + c.instanceId), c, GameApp.CardSize13.Tile, "build/" + c.definitionId, errors);
            foreach (var offer in app.Session.State.shop.offers.Where(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId)))
                CheckCardMarks116(FindActive<RectTransform>("Offer_" + offer.offerId), offer.controller, GameApp.CardSize13.Shop, "shelf/" + offer.contentId, errors);
            Assert.That(app.Session.State.shop.offers.Any(o => o.contentId == "C47" && !o.sold), Is.True);
            yield return ShotW7c116("shop");
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>W6 D3 seed 6098 won with these seven slotless cards among ten. Exercise selling the other three
        /// in a normal shop fixture. All seven empty slots and the seven remaining cards must still be readable.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_1_SevenSlotlessCardsLeaveSevenEmptySlotsAndRoomForTheDiamond()
        {
            AssertWindow116();
            var s = W7bEdit116(W7bShop116(), x =>
            {
                W7bHold116(x, "C55:slotless", "C08*:slotless", "C21:slotless", "C87:slotless",
                    "C157:slotless", "C31:slotless", "C44:slotless", "C14", "C57", "C06");
                W7bShelf116(x, "C10", "C46", "C56", "C13");
            });
            foreach (var c in s.State.controllers.Skip(7).ToArray())
                Core116(s, CommandKind.Sell, cmd => cmd.itemInstanceId = c.instanceId);
            Assert.That((s.State.controllers.Count, s.State.controllerSlots, ControllerRules.OrdinaryUsed(s.State.controllers, app.Config)), Is.EqualTo((7, 7, 0)));
            yield return W7bOpen116(s);
            Click("LeaveShop"); yield return WaitForIdle(); yield return Art073Settle(.3f);
            Click("StartStage"); yield return StageStarted116();
            var errors = new List<string>();
            yield return InEveryStyle116("seven slotless", scope =>
            {
                var boxes = new List<Rect>();
                foreach (var c in app.Session.State.controllers)
                {
                    var card = FindActive<RectTransform>("Controller_" + c.instanceId);
                    boxes.Add(V06ScreenRect(card));
                    CheckCardMarks116(card, c, GameApp.CardSize13.Compact, scope + "/" + c.definitionId, errors);
                    var label = card.Find("Name").GetComponent<TextMeshProUGUI>();
                    Assert.That(label.text, Is.EqualTo(app.Config.Controller(c.definitionId).displayName));
                    Assert.That(label.characterHorizontalScale, Is.GreaterThan(.5f), scope + " compressed " + label.text);
                }
                for (int i = 0; i < 7; i++)
                {
                    var slot = FindActive<RectTransform>("ControllerEmpty" + i); boxes.Add(V06ScreenRect(slot));
                    Assert.That(slot.GetComponentsInChildren<TextMeshProUGUI>(false), Is.Empty, "V1.1.8 (D1): an empty place is a quiet slot, with no plus that invites a click.");
                }
                Assert.That(boxes, Has.Count.EqualTo(14));
                for (int i = 0; i < boxes.Count; i++)
                {
                    Assert.That(Inside115(boxes[i], new Rect(0, 0, Screen.width, Screen.height)), Is.True, scope + "/" + i);
                    for (int j = i + 1; j < boxes.Count; j++)
                        Assert.That(W13Overlap(boxes[i], boxes[j]), Is.False, scope + " overlap " + i + "/" + j);
                }
            });
            yield return ShotW7c116("seven-slotless");
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // ---- W7C-3: hover and details ---------------------------------------------------------------------------------
        private RectTransform Hover116(string instanceId)
        {
            var tip = Button("Controller_" + instanceId).GetComponent<Art07HoverTip>(); tip.show(); Canvas.ForceUpdateCanvases();
            return FindActive<RectTransform>("ContentTooltip");
        }
        /// <summary>The words of a row, without the breaks that V1.1.8 puts between words.</summary>
        private static string Row116(RectTransform sheet, string id) { var t = Active116(sheet, id); return t == null ? null : t.GetComponent<TextMeshProUGUI>().text.Replace("\n", ""); }
        /// <summary>V1.1.9: the badge of an enchantment stands before its row.</summary>
        private static string EnchantIcon119(int i) => (i == 0 ? "Enchantment114" : "Enchantment114_" + i) + "Icon119";
        private void HideHover116(string instanceId) { Button("Controller_" + instanceId).GetComponent<Art07HoverTip>().hide(); Canvas.ForceUpdateCanvases(); }
        private void AssertHoverSeen116(RectTransform sheet, string scope)
        {
            var window = new Rect(0, 0, Screen.width, Screen.height); var box = V06ScreenRect(sheet);
            Assert.That(Inside115(box, window), Is.True, scope + ": the hover is inside the window " + box);
            var title = Active116(sheet, "Name").GetComponent<TextMeshProUGUI>(); title.ForceMeshUpdate();
            Assert.That(title.textInfo.lineCount, Is.EqualTo(1), scope + ": the title stays on one line (" + title.text + ")");
            var badges = Enumerable.Range(0, 5).Select(i => Active116(sheet, EnchantIcon119(i))).Where(b => b != null).Select(b => V06ScreenRect((RectTransform)b)).ToList();
            foreach (var label in sheet.GetComponentsInChildren<TextMeshProUGUI>(false))
                Assert.That(W11bGlyphRects(label).Any(g => badges.Any(r => W13Overlap(g, r))), Is.False, scope + ": a badge covers " + label.name);
            foreach (var label in sheet.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)))
            {
                VisibleText115(label, scope + " " + label.name);
                Assert.That(Inside115(V06ScreenRect(label.rectTransform), box, 2), Is.True, scope + ": " + label.name + " is inside the hover");
            }
        }
        /// <summary>
        /// W7C-3: the four cases in the real hover and details. Two held one-star 深蓝 both say "再有 1 张自动合成钻石" and preview
        /// the diamond with "三张同名自动合成"; a unique one-star card has the unique line and the preview without the merge words;
        /// a diamond with three enchantments is named a diamond, prints the catalog's diamond effect and tips, has no preview, and
        /// its hover and details list its three enchantments in order. Writes "hover-diamond-preview" and
        /// "details-diamond-three-enchantments".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_3_HoverAndDetailsSayStarUniqueMergeAndEveryEnchantment()
        {
            AssertWindow116();
            app.ApplyTheme11(GameTheme.DefaultId);
            Scene116(Card116("C56", 1, 1), Card116("C54", 1, 2), Card116("C56", 1, 3), Card116("C08", 2, 4, "roll1", "mult2", "base10"));
            yield return W11Settle();
            var cards = app.Session.State.controllers; var catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.ToDictionary(c => c.id);
            string merge = "再有 1 张自动合成钻石", preview = "钻石效果预览 · 三张同名自动合成";
            yield return WaitToasts116();
            foreach (int i in new[] { 0, 2 })
            {
                var sheet = Hover116(cards[i].instanceId);
                Assert.That(Row116(sheet, "Name"), Is.EqualTo("深蓝")); Assert.That(Tags119(sheet), Is.EqualTo(new[] { "进阶" }));
                Assert.That(Row116(sheet, "MergeHint116"), Is.EqualTo(merge), "copy " + i);
                // V1.1.9 (DEV_PLAN C): the hover says in one line what the diamond changes; the whole effect is on the page.
                Assert.That(Row116(sheet, "DiamondPreview116"), Is.EqualTo("钻石：" + EffectParts119.Change(catalog["C56"].effect, catalog["C56"].diamond.effect)));
                Assert.That(EffectMissing119(sheet, catalog["C56"].effect, "Description"), Is.Empty);
                AssertHoverSeen116(sheet, "one-star C56 " + i);
                if (i == 0) { yield return new WaitForSecondsRealtime(.25f); Assert.That(Active116(sheet, "DiamondPreview116"), Is.Not.Null, "the hover is still open"); yield return ShotW7c116("hover-diamond-preview", false); }
                HideHover116(cards[i].instanceId);
            }
            {
                var sheet = Hover116(cards[1].instanceId);
                Assert.That(Tags119(sheet), Is.EqualTo(new[] { "稀有", "唯一" }));
                Assert.That(Row116(sheet, "DiamondPreview116"), Is.EqualTo("钻石：" + EffectParts119.Change(catalog["C54"].effect, catalog["C54"].diamond.effect)));
                Assert.That(Row116(sheet, "MergeHint116"), Is.Null);
                AssertHoverSeen116(sheet, "unique C54");
                HideHover116(cards[1].instanceId);
            }
            {
                var d = cards[3]; var sheet = Hover116(d.instanceId);
                Assert.That(Row116(sheet, "Name"), Is.EqualTo(app.Config.Controller("C08").displayName)); Assert.That(Tags119(sheet), Does.Contain("钻石"));
                Assert.That(EffectMissing119(sheet, catalog["C08"].diamond.effect, "Description"), Is.Empty);
                for (int t = 0; t < catalog["C08"].diamond.tips.Length; t++) Assert.That(Row116(sheet, "Tip114_" + t), Is.EqualTo(catalog["C08"].diamond.tips[t]));
                Assert.That(Row116(sheet, "DiamondPreview116") ?? Row116(sheet, "MergeHint116"), Is.Null); Assert.That(Tags119(sheet), Does.Not.Contain("唯一"));
                var ids = d.Enchantments(); Assert.That(ids, Is.EqualTo(new[] { "roll1", "mult2", "base10" }));
                Assert.That(Row116(sheet, "Enchantment114"), Does.Contain("投掷"));
                Assert.That(Row116(sheet, "Enchantment114_1"), Does.StartWith("这张卡生效时，加成 +"));
                Assert.That(Row116(sheet, "Enchantment114_2"), Does.StartWith("这张卡生效时，基础分 +"));
                var errors = new List<string>(); var badges = new List<Rect>();
                for (int b = 0; b < 3; b++)
                {
                    var badge = Active116(sheet, EnchantIcon119(b)); Assert.That(badge, Is.Not.Null, "hover badge " + b);
                    Assert.That(badge.GetComponent<Image>().sprite.name, Does.EndWith(ids[b]));
                    badges.Add(V06ScreenRect((RectTransform)badge));
                }
                Assert.That(badges[0].yMin >= badges[1].yMax - 1 && badges[1].yMin >= badges[2].yMax - 1, Is.True, "the hover's badges in order, one row under another");
                var name = Active116(sheet, "Name").GetComponent<TextMeshProUGUI>();
                Assert.That(W11bGlyphRects(name).Any(g => badges.Any(r => W13Overlap(g, r))), Is.False, "the badges leave the name clear");
                AssertHoverSeen116(sheet, "diamond C08");
                HideHover116(d.instanceId);

                // The details of the diamond: diamond effect and rules, no preview, three enchantments in order; the card itself seen.
                Click("Controller_" + d.instanceId); yield return null; Canvas.ForceUpdateCanvases();
                Assert.That(FindActive<TextMeshProUGUI>("SkillTitle").text, Is.EqualTo("效果 · 钻石"));
                Assert.That(EffectMissing119(PageText119(), catalog["C08"].diamond.effect, "SkillBody"), Is.Empty);
                var rules = catalog["C08"].diamond.tips.Concat(catalog["C08"].diamond.more).ToArray(); // V1.1.8: none, because its first sentence says it all
                if (rules.Length == 0) Assert.That(HasActive("Rules114Body"), Is.False); else Assert.That(FindActive<TextMeshProUGUI>("Rules114Body").text, Is.EqualTo(string.Join("\n", rules)));
                Assert.That(HasActive("DiamondPreview116Body") || HasActive("DiamondPreview116Title"), Is.False);
                string enchants = FindActive<TextMeshProUGUI>("EnchantmentBody").text;
                var lines = enchants.Split('\n'); Assert.That(lines.Length, Is.EqualTo(3), enchants);
                Assert.That(lines[0].Contains("投掷") && lines[1].StartsWith("这张卡生效时，加成 +", StringComparison.Ordinal) && lines[2].StartsWith("这张卡生效时，基础分 +", StringComparison.Ordinal), Is.True, enchants);
                CheckCardMarks116(FindActive<RectTransform>("DetailCard"), d, GameApp.CardSize13.Shop, "details/C08", errors);
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
                // The review picture: the dialog fully in, its list scrolled to the end where the enchantments are.
                yield return new WaitForSecondsRealtime(.5f);
                FindActive<RectTransform>("ControllerDetail").GetComponent<ScrollRect>().verticalNormalizedPosition = 0;
                yield return ShotW7c116("details-diamond-three-enchantments", true, true);
                W11Invoke("CloseModal"); yield return null;
            }
            // The details of a held pair and of the unique one-star card.
            Click("Controller_" + cards[0].instanceId); yield return null;
            Assert.That(FindActive<TextMeshProUGUI>("CurrentBody").text, Does.Contain(merge));
            Assert.That(FindActive<TextMeshProUGUI>("DiamondPreview116Title").text.Replace("\n", ""), Is.EqualTo(preview));
            Assert.That(EffectMissing119(PageText119(), catalog["C56"].diamond.effect, "DiamondPreview116Body", null, "Diamond"), Is.Empty);
            W11Invoke("CloseModal"); yield return null;
            Click("Controller_" + cards[1].instanceId); yield return null;
            Assert.That(FindActive<TextMeshProUGUI>("Unique116Body").text.Replace("\n", ""), Is.EqualTo("只能有一张，所以不能合成；首领战利品“钻石升级”能把它升为钻石"));
            Assert.That(FindActive<TextMeshProUGUI>("DiamondPreview116Title").text.Replace("\n", ""), Is.EqualTo("钻石效果预览"));
            Assert.That(FindActive<TextMeshProUGUI>("CurrentBody").text, Does.Not.Contain(merge));
            W11Invoke("CloseModal"); yield return null;
        }

        // ---- W7C-4 (U03): three growth diamonds in four places -------------------------------------------------------------
        private static string Dec116(decimal value) => (value < 0 ? "−" : "") + Math.Abs(value).ToString("#,0.###", CultureInfo.InvariantCulture);
        /// <summary>
        /// W7C-4 (U03), three diamonds: 深蓝 (加成), 积少成多 (基础分) and 连庄 (a unique growth multiplier) show the rules' diamond
        /// reading on the card face, in the hover's value chip, in the details' "当前" and in the score details (the bonus
        /// line's entry, the base-score step, the card multiplier step) of a hand they all take part in. Writes
        /// "diamond-growth-play".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_4_ThreeGrowthDiamondsReadTheSameInFourPlaces()
        {
            AssertWindow116();
            app.ApplyTheme11(GameTheme.DefaultId);
            var c56 = Card116("C56", 2, 1); c56.state.growth = 40;
            var c55 = Card116("C55", 2, 2); c55.state.growth = 9;
            var c54 = Card116("C54", 2, 3); c54.state.growth = 15;
            Scene116(c56, c55, c54);
            yield return W11Settle();
            var held = app.Session.State.controllers; var cfg = app.Config;
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C56", 2, held[0].state, false, out long r56), Is.True);
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C55", 2, held[1].state, false, out long r55), Is.True);
            ControllerRules.GrowthMultiplier(cfg, new AbilitySource { abilityId = "C54", star = 2, state = held[2].state }, false, out var n54, out var d54);
            var expected = new[] { "加成 +" + Dec116(r56 / 100m), "基础分 +" + r55, "得分 ×" + Dec116((decimal)n54 / (decimal)d54) };
            Assert.That(expected, Is.EqualTo(new[] { "加成 +5.6", "基础分 +84", "得分 ×1.6" }), "the rules' diamond readings of these states");
            var preview = app.Session.PreviewScoreRange().minimum;
            for (int i = 0; i < 3; i++)
            {
                Assert.That(preview.triggeredSourceIds, Does.Contain(held[i].instanceId), held[i].definitionId + " takes part in the hand");
                var card = FindActive<RectTransform>("Controller_" + held[i].instanceId);
                var face = card.Find("State").GetComponent<TextMeshProUGUI>(); Assert.That(face.text, Is.EqualTo(expected[i]), "face " + held[i].definitionId); VisibleText115(face, "face value " + held[i].definitionId);
                var sheet = Hover116(held[i].instanceId);
                Assert.That(Row116(sheet, "State"), Is.EqualTo(expected[i]), "hover " + held[i].definitionId);
                HideHover116(held[i].instanceId);
                Click("Controller_" + held[i].instanceId); yield return null;
                Assert.That(FindActive<TextMeshProUGUI>("CurrentBody").text, Does.Contain(expected[i]).And.Not.Contain("当前"), "details " + held[i].definitionId);
                W11Invoke("CloseModal"); yield return null;
            }
            yield return ShotW7c116("diamond-growth-play");
            // The score details of this hand: its steps come from the rules (ScoreExplanation), as the page prints them.
            var snapshot = app.Session.PreviewSnapshot();
            W11Invoke("ShowBreakdown", snapshot, preview); yield return null;
            Click("FullScoreDetails"); yield return null; Canvas.ForceUpdateCanvases();
            var lines = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.name.StartsWith("GlobalStep", StringComparison.Ordinal) || t.name.StartsWith("DieStep", StringComparison.Ordinal)).Select(t => t.text).ToArray();
            string Position(int i) => "（第 " + (i + 1) + " 张）";
            Assert.That(lines, Has.Some.EqualTo("深蓝" + Position(0) + "：" + expected[0]), string.Join("\n", lines));
            Assert.That(lines.Any(l => l.StartsWith("积少成多" + Position(1) + "：", StringComparison.Ordinal) && l.Contains(" + " + r55 + " → ")), Is.True, string.Join("\n", lines));
            Assert.That(lines.Any(l => l.StartsWith("连庄" + Position(2) + "：", StringComparison.Ordinal) && l.Contains(" × " + Dec116((decimal)n54 / (decimal)d54) + " → ")), Is.True, string.Join("\n", lines));
            var trace = ScoreExplanation.Build(snapshot, preview, cfg);
            var multiplier = trace.global.Single(s => s.kind == "controller" && s.emitterId == held[2].instanceId);
            Assert.That(PlayerNumberFormat.TryParseExact(multiplier.operand, out var on, out var od) && on * d54 == n54 * od, Is.True, "the score details multiply by the rules' reading " + multiplier.operand);
            W11Invoke("CloseModal"); yield return null;
        }

        /// <summary>DEV_PLAN U03: every growth or countdown card at two stars must trigger. Exercise the real
        /// play row, tooltip and details, then open the full step list of the same hand. One held item for C135,
        /// two unused rolls for C148; the score must include the whole contribution of each rather than the per-item
        /// or per-roll value alone. The four multipliers include the exact third decimal.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7C_4_EveryGrowthDiamondReadsTheSameInFourPlaces()
        {
            AssertWindow116();
            // Each group fits a single row and meets all five cards' trigger conditions at once.
            string[][] hands =
            {
                new[] { "C08", "C11", "C18", "C28", "C84" }, // two pairs and an empty slot, two red and two blue
                new[] { "C40", "C75", "C81", "C83", "C153" }, // straight on the first roll
                new[] { "C14", "C77", "C85", "C102", "C156" }, // odds, a triple, last submission, no rolls
                new[] { "C135", "C141", "C144", "C148", "C161" }, // even, an item, two rolls left
                new[] { "C51", "C54", "C55", "C56", "C57" },
                new[] { "C58", "C59", "C60", "C61", "C62" },
                new[] { "C100", "C125", "C129", "C132", "C134" }
            };
            var cfg = app.Config;
            Assert.That(hands.SelectMany(h => h), Is.EquivalentTo(cfg.controllers.Where(c => ControllerRules.HasGrowthCounter(c.id)).Select(c => c.id)));
            int checkedCards = 0;
            for (int h = 0; h < hands.Length; h++)
            {
                var ids = hands[h];
                var pips = h == 0 ? new[] { 2, 2, 3, 3, 5 } : h == 1 ? new[] { 1, 2, 3, 4, 5 }
                    : h == 2 ? new[] { 3, 3, 3, 1, 5 } : new[] { 2, 4, 6, 2, 4 };
                FxScene07(scene =>
                {
                    FxControllers07(scene, ids);
                    foreach (var c in scene.controllers)
                    {
                        c.star = 2;
                        c.state.growth = c.definitionId == "C141" ? 1 : 10;
                    }
                    for (int d = 0; d < pips.Length; d++)
                    {
                        var face = scene.dice[d].faces.Single(f => f.permanentPip == pips[d]);
                        face.baseColor = d < 2 ? "red" : "blue";
                        var die = scene.currentResults[d];
                        die.currentPip = pips[d]; die.currentFaceId = face.faceId; die.currentColor = face.baseColor;
                    }
                    if (h == 0) { scene.orderedLockedIds.RemoveAt(4); scene.currentResults[4].isLocked = false; }
                    scene.rollsUsed = h == 2 ? cfg.totalRollsPerHand : 1;
                    if (h == 2)
                    {
                        scene.rollsRemaining = 0; scene.remainingSubmissions = 1;
                        scene.submissionOrdinal = cfg.submissionsPerStage - 1;
                    }
                    if (h == 3) scene.inventory.Add(new OwnedItem { instanceId = "ITEM_" + (scene.controllers.Last().acquiredSerial + 1).ToString("D5"), contentId = "I06" });
                });
                if (HasActive("RunDebugScene")) Click("RunDebugScene");
                yield return W11Settle();
                var snapshot = app.Session.PreviewSnapshot();
                var score = app.Session.PreviewScoreRange().minimum;
                var held = app.Session.State.controllers;
                Assert.That(held.Select(c => c.definitionId), Is.EqualTo(ids));
                var readings = new List<string>();
                foreach (var c in held)
                {
                    string id = c.definitionId;
                    Assert.That(c.star, Is.EqualTo(2), id);
                    Assert.That(score.triggeredSourceIds, Does.Contain(c.instanceId), id + " did not trigger");
                    string reading = CardFaceView116.GrowthReading(cfg, id, c.star, c.state, false);
                    Assert.That(reading, Is.Not.Null.And.Not.Empty, id);
                    readings.Add(reading);
                    var card = FindActive<RectTransform>("Controller_" + c.instanceId);
                    VisibleGrowthText114(card, "State", reading);
                    var hover = Hover116(c.instanceId);
                    Assert.That(Row116(hover, "State"), Is.EqualTo(reading), id + " hover");
                    HideHover116(c.instanceId);
                    Click("Controller_" + c.instanceId); yield return null;
                    Assert.That(FindActive<TextMeshProUGUI>("CurrentBody").text, Does.Contain(reading), id + " detail");
                    W11Invoke("CloseModal"); yield return null;
                }
                W11Invoke("ShowBreakdown", snapshot, score); yield return null;
                Click("FullScoreDetails"); yield return null; Canvas.ForceUpdateCanvases();
                var lines = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false)
                    .Where(t => t.name.StartsWith("GlobalStep", StringComparison.Ordinal)).Select(t => t.text).ToArray();
                for (int i = 0; i < held.Count; i++)
                {
                    var c = held[i]; string id = c.definitionId, value = readings[i];
                    string name = cfg.Controller(id).displayName, prefix = name + "（第 " + (i + 1) + " 张）：";
                    string amount = value.Substring(value.IndexOf(' ') + 2);
                    if (ControllerRules.IsGrowthHandAdd(id))
                        Assert.That(lines.Any(s => s.StartsWith("牌型倍率", StringComparison.Ordinal) && s.Contains(name + " +" + amount)), Is.True, id + ": " + string.Join("\n", lines));
                    else if (ControllerRules.IsGrowthBase(id) || ControllerRules.IsGrowthPerItemBase(id) || ControllerRules.IsGrowthMultiplier(id))
                    {
                        if (id == "C135") Assert.That(snapshot.inventoryCount, Is.EqualTo(1));
                        string op = ControllerRules.IsGrowthMultiplier(id) ? " × " : " + ";
                        Assert.That(lines.Any(s => s.StartsWith(prefix, StringComparison.Ordinal) && s.Contains(op + amount + " → ")), Is.True, id + ": " + string.Join("\n", lines));
                    }
                    else
                    {
                        if (id == "C148")
                        {
                            var p = cfg.Controller(id).ParametersFor(2);
                            Assert.That(snapshot.rollsRemaining, Is.EqualTo(2));
                            Assert.That(ControllerRules.TryGrowthReading(cfg, id, c.star, c.state, false, out var growth), Is.True);
                            Assert.That(value, Is.EqualTo("每剩1次投掷 +" + Dec116(p.additivePerUnusedRoll100 / 100m) + "，另 +" + Dec116(growth / 100m)));
                            value = "加成 +" + Dec116((snapshot.rollsRemaining * p.additivePerUnusedRoll100 + growth) / 100m);
                        }
                        Assert.That(lines, Has.Some.EqualTo(prefix + value), id + ": " + string.Join("\n", lines));
                    }
                    checkedCards++;
                }
                W11Invoke("CloseModal"); yield return null;
            }
            Assert.That(checkedCards, Is.EqualTo(35));
        }

        // ---- W7C-2: five enchantments on the real play row and its details ---------------------------------------------
        /// <summary>W7C-2: a diamond with five enchantments in the play row shows five badges in the order gained, all seen;
        /// its hover and details list the five. Writes "five-enchantments".</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_2_FiveEnchantmentsAreAllSeenInOrder()
        {
            AssertWindow116();
            app.ApplyTheme11(GameTheme.DefaultId);
            var five = new[] { "submit1", "mult2", "roll1", "slotless", "base10" };
            Scene116(Card116("C08", 2, 1, five), Card116("C54", 2, 2, five.Reverse().ToArray()), Card116("C56", 1, 3, "roll1"));
            yield return W11Settle();
            var errors = new List<string>();
            var first = app.Session.State.controllers[0];
            Assert.That(first.Enchantments(), Is.EqualTo(five));
            yield return WaitToasts116();
            try
            {
                foreach (string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme); yield return W11Settle();
                    Assert.That(app.ThemeId11, Is.EqualTo(theme));
                    foreach (var c in app.Session.State.controllers) CheckCardMarks116(FindActive<RectTransform>("Controller_" + c.instanceId), c, GameApp.CardSize13.Table, theme + "/five/" + c.definitionId, errors);
                    var sheet = Hover116(first.instanceId);
                    Assert.That(Enumerable.Range(0, 5).Select(i => Row116(sheet, i == 0 ? "Enchantment114" : "Enchantment114_" + i)).All(t => !string.IsNullOrEmpty(t)), Is.True);
                    AssertHoverSeen116(sheet, theme + " five enchantments");
                    yield return new WaitForSecondsRealtime(.25f);
                    yield return ShotW7c116(theme == "default" ? "five-enchantments" : "five-enchantments-" + theme, false);
                    HideHover116(first.instanceId);
                    Click("Controller_" + first.instanceId); yield return Art073Settle(.3f);
                    Assert.That(FindActive<TextMeshProUGUI>("EnchantmentBody").text.Split('\n'), Has.Length.EqualTo(5));
                    CheckCardMarks116(FindActive<RectTransform>("DetailCard"), first, GameApp.CardSize13.Shop, theme + "/five/detail", errors);
                    W11Invoke("CloseModal"); yield return null;
                }
            }
            finally { app.ApplyTheme11(GameTheme.DefaultId); }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // ---- W7C-5: the handbook page --------------------------------------------------------------------------------
        /// <summary>W7C-5: the handbook's last tab opens the page "卡牌与骰组": its four sections are the words of
        /// CardFaceView116.HandbookPage, every line is seen inside the paper's list (scrolled to it when needed). Writes
        /// "handbook-stars".</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7C_5_TheHandbookHasTheStarsPage()
        {
            AssertWindow116();
            StartRun("11615");
            app.ApplyTheme11(GameTheme.DefaultId);
            app.ShowHandbook(); yield return null;
            var tab = Button("HandbookStars116"); Assert.That(tab.GetComponentInChildren<TextMeshProUGUI>().text, Is.EqualTo(CardFaceView116.HandbookTab));
            VisibleText115(tab.GetComponentInChildren<TextMeshProUGUI>(), "tab");
            Click("HandbookStars116"); yield return null; Canvas.ForceUpdateCanvases();
            var page = CardFaceView116.HandbookPage(app.Config);
            var scroll = FindActive<RectTransform>("HandbookScroll").GetComponentInParent<ScrollRect>();
            var viewport = V06ScreenRect(scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform);
            for (int i = 0; i < page.Length; i++)
            {
                var title = FindActive<TextMeshProUGUI>("Stars116Title" + i); var body = FindActive<TextMeshProUGUI>("Stars116Body" + i);
                Assert.That((title.text, body.text.Replace("\n", "")), Is.EqualTo((page[i][0], page[i][1].Replace("\n", ""))));
                foreach (var label in new[] { title, body })
                {
                    if (!Inside115(V06ScreenRect(label.rectTransform), viewport, 2)) { scroll.verticalNormalizedPosition = 0; Canvas.ForceUpdateCanvases(); yield return null; }
                    VisibleText115(label, label.name);
                    Assert.That(W11bGlyphRects(label).All(g => Inside115(g, viewport, 1.5f)), Is.True, label.name + " is inside the paper's list");
                }
                scroll.verticalNormalizedPosition = 1; Canvas.ForceUpdateCanvases(); yield return null;
            }
            yield return ShotW7c116("handbook-stars", true, true);
            scroll.verticalNormalizedPosition = 0; Canvas.ForceUpdateCanvases(); yield return null;
            yield return ShotW7c116("handbook-stars-end", false, true);
            Click("HandbookHands"); yield return null;
            Assert.That(HasActive("Stars116Title0"), Is.False); Assert.That(HasActive("HandbookRow_pair"), Is.True);
        }
    }
}
