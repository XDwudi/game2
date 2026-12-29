using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.9 (docs/specs/v119/DEV_PLAN.md, acceptance V1 to V9): what a sheet or a page shows of a configured text, used by the older
    /// tests of hovers and details too, and the tests of the new pages.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        // ---------------------------------------------------------------- an effect on a sheet
        /// <summary>One text a sheet has to show: a value in a block ("State", "State1"…) or a line (<c>Description</c> on a hover,
        /// <c>SkillBody</c> on a page, with a number from the second on).</summary>
        private struct Shown119 { public string prefix, text; public bool lead; }
        private static List<Shown119> EffectPlan119(string effect, string rows, string key = "")
        {
            var plan = new List<Shown119>(); bool lead = true;
            foreach (var part in EffectParts119.Of(effect))
            {
                if (part.Note || part.growth) { plan.Add(new Shown119 { prefix = rows, text = part.Line }); continue; }
                if (part.when.Length > 0) plan.Add(new Shown119 { prefix = rows, text = part.when });
                foreach (var value in part.values) { plan.Add(new Shown119 { prefix = key + "State", text = value.Text, lead = lead }); lead = false; }
            }
            return plan;
        }
        private static TextMeshProUGUI ShownLabel119(Transform root, string prefix, string text)
            => root.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.isActiveAndEnabled && Regex.IsMatch(t.name, "^" + prefix + "\\d*$") && PrintedContent24(t.text) == PrintedContent24(text));
        /// <summary>The labels of an effect in the order it is written. A number that changes in the run shows <paramref name="current"/>, what the
        /// card reads now, in place of its first value. What is missing is named in <paramref name="missing"/>.</summary>
        private static TextMeshProUGUI[] EffectLabels119(Transform root, string effect, string rows, out string missing, string current = null, string key = "")
        {
            var labels = new List<TextMeshProUGUI>(); var absent = new List<string>();
            foreach (var row in EffectPlan119(effect, rows, key))
            {
                var label = ShownLabel119(root, row.prefix, row.text) ?? (row.lead && current != null ? ShownLabel119(root, row.prefix, current) : null);
                if (label == null) absent.Add(row.prefix + "=" + row.text); else labels.Add(label);
            }
            missing = absent.Count == 0 ? "" : "missing " + string.Join(", ", absent) + " in " + string.Join(" | ", root.GetComponentsInChildren<TextMeshProUGUI>(false).Select(t => t.name + "=" + t.text.Replace("\n", "/")));
            return labels.ToArray();
        }
        private static string EffectMissing119(Transform root, string effect, string rows, string current = null, string key = "") { EffectLabels119(root, effect, rows, out string missing, current, key); return missing; }
        /// <summary>Every part of the effect is printed: its glyphs are drawn inside the visible part of the page.</summary>
        private static void CheckEffect119(Transform root, string rows, string effect, string scope, string current = null, string key = "")
        {
            var labels = EffectLabels119(root, effect, rows, out string missing, current, key);
            foreach (var label in labels) CheckContent24(root, label.name, label.text);
            Assert.That(missing, Is.Empty, scope);
        }
        /// <summary>The same through the reader of the appendix, which scrolls the page and joins the ink it sees.</summary>
        private static void ReadEffect119(AppendixRun run, string id, string field, Transform root, string rows, string effect)
        {
            int n = 0;
            foreach (var row in EffectPlan119(effect, rows)) ReadAppendix(run, id, field + (n++ == 0 ? "" : n.ToString()), root, ShownLabel119(root, row.prefix, row.text)?.name ?? row.prefix, row.text);
        }
        /// <summary>The rules of a hover, a row each, in their order.</summary>
        private static void ReadTips119(AppendixRun run, string id, string field, Transform tip, string details, string name = "Tip114_", string first = null)
        {
            var lines = (details ?? "").Split(new[] { '；', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++) ReadAppendix(run, id, field + (i == 0 ? "" : (i + 1).ToString()), tip, i == 0 && first != null ? first : name + i, lines[i]);
        }
        private static string[] Tags119(Transform sheet) => Enumerable.Range(0, 4).Select(i => Active116(sheet, "Tag119_" + i + "/Label")).Where(t => t != null).Select(t => t.GetComponent<TextMeshProUGUI>().text).ToArray();
        /// <summary>The text column of the detail page that is open.</summary>
        private RectTransform PageText119() => FindActive<RectTransform>("Dialog").GetComponentsInChildren<ScrollRect>(false).First(s => s.name.EndsWith("Detail", StringComparison.Ordinal)).content;
        private static Dictionary<string, CardFaceView116.CatalogCard> Catalog119() => JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.ToDictionary(c => c.id);
        /// <summary>Nothing of a sheet lies over a text: the glyphs of two labels never meet.</summary>
        private static void ClearOfOneAnother119(Transform sheet, string scope, List<string> errors)
        {
            var labels = sheet.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)).Select(t => (t.name, glyphs: W11bGlyphRects(t))).ToArray();
            for (int i = 0; i < labels.Length; i++)
                for (int j = i + 1; j < labels.Length; j++)
                    if (labels[i].glyphs.Any(a => labels[j].glyphs.Any(b => W13Overlap(a, b)))) errors.Add(scope + ": " + labels[i].name + " and " + labels[j].name + " overlap");
        }
        private static readonly string ShotsFolder119 = "v119";
        private IEnumerator Shot119(string name)
        {
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame(); var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", ShotsFolder119, "tests", Screen.width + "x" + Screen.height));
                Directory.CreateDirectory(dir); File.WriteAllBytes(Path.Combine(dir, name + ".png"), texture.EncodeToPNG());
            }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        // ---------------------------------------------------------------- shared with the older tests
        /// <summary>What the handbook says of a rule word: its sentences one after another. The page of the rules is open; the word is
        /// clicked, and the page then explains it (<paramref name="of"/>: the boss's name after "本章首领").</summary>
        private string HandbookTerm119(string name, string of = null)
        {
            var cell = app.canvas.GetComponentsInChildren<Button>(false).Single(b => b.name.StartsWith("Term119_", StringComparison.Ordinal) && b.transform.Find("Name").GetComponent<TextMeshProUGUI>().text == name); Click(cell.name);
            Assert.That(FindActive<TextMeshProUGUI>("TermTitle119").text, Is.EqualTo(of == null ? name : name + " · " + of));
            return string.Concat(FindActive<RectTransform>("HandbookDetail118").GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => Regex.IsMatch(t.name, @"^TermLine119_\d+$")).OrderBy(t => int.Parse(t.name.Substring("TermLine119_".Length))).Select(t => t.text.Replace("\n", "")));
        }
        /// <summary>Waits until the hover has faded in: a sheet that is still clear is no paper under its words.</summary>
        private IEnumerator SheetOpen119()
        {
            double limit = Time.unscaledTimeAsDouble + 2; while (FindActive<Art07PanelMotion>("ContentTooltip").IsPlaying && Time.unscaledTimeAsDouble < limit) yield return null;
            Assert.That(FindActive<Art07PanelMotion>("ContentTooltip").Alpha, Is.EqualTo(1f), "the hover is open"); Canvas.ForceUpdateCanvases();
        }
        /// <summary>WholeTexts117 for a page with a scrolled paper: what stands beside it at once, what is on it while it is scrolled from top to foot;
        /// a line that is never seen whole is an error.</summary>
        private IEnumerator WholePage119(RectTransform page, string scope, List<string> errors)
        {
            void Check(IEnumerable<TextMeshProUGUI> labels)
            {
                var order = app.canvas.GetComponentsInChildren<Graphic>(false);
                foreach (var t in labels) { W13GlyphCheck(t, scope, order, errors); if (t.fontSize * t.rectTransform.lossyScale.y < 13 - .01f) errors.Add(scope + ": " + t.name + " '" + t.text + "' is " + t.fontSize * t.rectTransform.lossyScale.y + " px"); }
            }
            Canvas.ForceUpdateCanvases(); var all = page.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.isActiveAndEnabled && t.color.a > .05f && !string.IsNullOrWhiteSpace(t.text)).ToArray(); Check(all.Where(t => t.GetComponentInParent<ScrollRect>() == null));
            foreach (var scroll in page.GetComponentsInChildren<ScrollRect>(false))
            {
                var left = all.Where(t => t.GetComponentInParent<ScrollRect>() == scroll).ToList(); float room = scroll.viewport.rect.height, past = Mathf.Max(0, scroll.content.rect.height - room); int stops = past < .5f ? 1 : Mathf.CeilToInt(past / (room * .5f)) + 1;
                for (int i = 0; i < stops && left.Count > 0; i++)
                {
                    scroll.verticalNormalizedPosition = stops == 1 ? 1 : 1 - i / (stops - 1f); yield return null; Canvas.ForceUpdateCanvases(); var view = V06ScreenRect(scroll.viewport);
                    var seen = left.Where(t => W11bGlyphRects(t).All(g => Inside115(g, view, .5f))).ToArray(); Check(seen); left.RemoveAll(t => seen.Contains(t));
                }
                errors.AddRange(left.Select(t => scope + ": " + t.name + " '" + t.text + "' is never seen whole on the scrolled paper")); scroll.verticalNormalizedPosition = 1; yield return null;
            }
        }
        private static Image FaceLayer119(RectTransform tile, string name) => tile.Cast<Transform>().Where(t => t.name == name && t.gameObject.activeSelf).Select(t => t.GetComponent<Image>()).FirstOrDefault(i => i != null && i.isActiveAndEnabled);
        /// <summary>V1.1.9 (D): a six-sided face drawn flat is a picture of its body with a line around it, both as large as the tile, and a gold
        /// rim when the face is gold, never otherwise. What is wrong, or null.</summary>
        private static string FaceBodyWrong119(RectTransform tile, bool gold)
        {
            foreach (string name in gold ? new[] { "FacePaper117", "GoldRim119", "FaceLine119" } : new[] { "FacePaper117", "FaceLine119" })
            {
                var layer = FaceLayer119(tile, name); if (layer == null || layer.sprite == null) return "has no " + name;
                if ((layer.rectTransform.rect.size - tile.rect.size).magnitude > .01f || layer.rectTransform.anchoredPosition.magnitude > .01f) return name + " does not cover the face";
            }
            // The line is as wide as the window needs: under 28 pixels the wider picture, from there on the usual one; a gold face always the usual one.
            float px = tile.rect.width * tile.GetComponentInParent<Canvas>().rootCanvas.scaleFactor; string line = FaceLayer119(tile, "FaceLine119").sprite.name, due = !gold && px < 28 ? "face_edge_small" : "face_edge";
            if (Mathf.Abs(px - 28) > .1f && line != due) return "at " + px + " px has the line " + line + ", not " + due;
            if (!gold && FaceLayer119(tile, "GoldRim119") != null) return "a plain face has a gold rim";
            if (gold && ((Vector4)(FaceLayer119(tile, "GoldRim119").color - UiKit.Gold)).magnitude > .01f) return "its rim is not gold";
            if (tile.GetComponentsInChildren<Transform>(false).Any(t => t.name == "GoldRim14")) return "has the ring drawn over it";
            return null;
        }
        /// <summary>The line of such a face as it is in the frame: from each side inwards, on at least 80 % of the middle half, the first dark pixel is darker
        /// than the page and than the face behind it (a pip near the side is darker still). On a dark page a dark line cannot be seen: there the pale face itself
        /// has to stand out. What is wrong, or null.</summary>
        private static string FaceEdgeWrong119(Texture2D shot, RectTransform tile, bool gold)
        {
            var box = V06ScreenRect(tile); int x0 = Mathf.RoundToInt(box.xMin), x1 = Mathf.RoundToInt(box.xMax), y0 = Mathf.RoundToInt(box.yMin), y1 = Mathf.RoundToInt(box.yMax), w = x1 - x0, h = y1 - y0;
            if (x0 < 1 || y0 < 1 || x1 > shot.width - 1 || y1 > shot.height - 1) return "leaves the window " + box;
            foreach (var (side, across, forward) in new[] { ("bottom", false, true), ("top", false, false), ("left", true, true), ("right", true, false) })
            {
                int length = across ? h : w, depth = Mathf.Max(2, Mathf.FloorToInt((across ? w : h) * .17f)), seen = 0, asked = 0;
                for (int k = length / 4; k < length * 3 / 4; k++)
                {
                    float Read(int d) => across ? Luma115(shot.GetPixel(forward ? x0 + d : x1 - 1 - d, y0 + k)) : Luma115(shot.GetPixel(x0 + k, forward ? y0 + d : y1 - 1 - d));
                    float page = Read(-1); int line = Enumerable.Range(0, depth + 1).FirstOrDefault(d => page - Read(d) >= .08f && Read(d + 1) >= Read(d) + .02f); float body = Enumerable.Range(line + 1, 3).Max(Read); asked++;
                    if (page - Read(line) >= .08f && body - Read(line) >= (gold ? .08f : .2f) || page < .5f && body - page >= .2f) seen++;
                }
                if (seen < .8f * asked) return "its " + side + " edge shows on " + seen + " of " + asked + " lines, " + w + "x" + h + " px";
            }
            return null;
        }
        private IEnumerator FacesDrawn119(string where, IEnumerable<(RectTransform tile, bool gold)> faces, List<string> errors)
        {
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame(); var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try { foreach (var (tile, gold) in faces) if ((FaceBodyWrong119(tile, gold) ?? FaceEdgeWrong119(shot, tile, gold)) is string wrong) errors.Add(where + " " + tile.name + ": " + wrong); }
            finally { UnityEngine.Object.Destroy(shot); }
        }
        /// <summary>A pip of a drawn face: in the hue of its colour and readable on the paper of the face.</summary>
        private static bool PipReads119(Color pip, string colour)
        {
            Color.RGBToHSV(pip, out float hue, out float strength, out _); Color.RGBToHSV(colour == "red" ? UiKit.Red : UiKit.Blue, out float want, out _, out _);
            return strength > .25f && Mathf.Abs(Mathf.DeltaAngle(hue * 360, want * 360)) < 2 && GameApp.Contrast11(pip, UiKit.Paper) >= GameApp.MinContrast11;
        }
        [Serializable] private sealed class SaveEnvelope119 { public int schema; public string config, sha256, payload; }
        /// <summary>Writes a save again as V1.1.8 wrote it: every field spelled out, an absent submission as an empty object.</summary>
        private void SpellOutSave119(string file)
        {
            var state = new AtomicSaveStore(file, app.Config, SaveSlotPolicy.Normal).Load(); Assert.That(state, Is.Not.Null); string payload = JsonUtility.ToJson(state), sha;
            using (var hash = System.Security.Cryptography.SHA256.Create()) sha = BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(payload))).Replace("-", "").ToLowerInvariant();
            File.WriteAllText(file, JsonUtility.ToJson(new SaveEnvelope119 { schema = app.Config.saveSchemaVersion, config = app.Config.configVersion, sha256 = sha, payload = payload }));
        }

        // ---------------------------------------------------------------- C: hovers and pages
        /// <summary>V3: every card at one star and as a diamond: its hover has the card's name, its rarity, every number and condition of
        /// its effect, its tips a row each; every glyph is drawn, on the paper, inside the window, over nothing.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V119_C_EveryCardsHoverSaysItsWholeEffect()
        {
            AssertWindow116(); app.ApplyTheme11(GameTheme.DefaultId); var errors = new List<string>(); var catalog = Catalog119(); int seen = 0;
            foreach (int star in new[] { 1, 2 })
            {
                var ids = app.Config.controllers.Select(c => c.id).Where(id => catalog.ContainsKey(id)).ToArray();
                for (int from = 0; from < ids.Length; from += 7)
                {
                    var some = ids.Skip(from).Take(7).ToArray(); Scene116(some.Select((id, i) => Card116(id, star, i + 1)).ToArray()); yield return W11Settle();
                    foreach (var card in app.Session.State.controllers)
                    {
                        string id = card.definitionId, scope = id + "#" + star, effect = star == 2 ? catalog[id].diamond.effect : catalog[id].effect; var tips = star == 2 ? catalog[id].diamond.tips : catalog[id].tips; seen++;
                        var sheet = Hover116(card.instanceId); yield return SheetOpen119(); var labels = sheet.GetComponentsInChildren<TextMeshProUGUI>(false); var values = labels.Where(t => t.transform.parent == sheet && Regex.IsMatch(t.name, @"^State\d*$")).ToArray();
                        string first = EffectPlan119(effect, "Description").Where(r => r.lead).Select(r => r.text).FirstOrDefault(), now = values.Length == 0 ? null : values[0].text;
                        string missing = EffectMissing119(sheet, effect, "Description", first != null && now != null && Regex.Match(first, @"^\D*").Value == Regex.Match(now, @"^\D*").Value ? now : null); if (missing.Length > 0) errors.Add(scope + ": " + missing);
                        if (Row116(sheet, "Name") != app.Config.Controller(id).displayName) errors.Add(scope + ": the head reads " + Row116(sheet, "Name"));
                        var tags = Tags119(sheet); if (tags.Length == 0 || tags.Contains(CardFaceView116.DiamondWord) != (star == 2) || tags.Contains(CardFaceView116.UniqueWord) != CardFaceView116.IsUnique(app.Config, id)) errors.Add(scope + ": the tags are " + string.Join("/", tags));
                        for (int i = 0; i < tips.Length; i++) if (Row116(sheet, "Tip114_" + i) != tips[i]) errors.Add(scope + ": tip " + i + " reads " + Row116(sheet, "Tip114_" + i));
                        string change = Row116(sheet, "DiamondPreview116"); if (star == 1 != (change != null)) errors.Add(scope + ": the diamond's line is " + change);
                        else if (change != null && PrintedContent24(change) != PrintedContent24("钻石：" + EffectParts119.Change(effect, catalog[id].diamond.effect))) errors.Add(scope + ": the diamond's line reads " + change);
                        var order = app.canvas.GetComponentsInChildren<Graphic>(false); foreach (var label in labels.Where(t => !string.IsNullOrWhiteSpace(t.text))) W13GlyphCheck(label, scope, order, errors);
                        ClearOfOneAnother119(sheet, scope, errors);
                        if (!Inside115(V06ScreenRect(sheet), new Rect(0, 0, Screen.width, Screen.height), 0)) errors.Add(scope + ": the hover leaves the window: " + V06ScreenRect(sheet));
                        HideHover116(card.instanceId); if (errors.Count > 40) Assert.Fail(string.Join("\n", errors));
                    }
                }
            }
            Assert.That(seen, Is.EqualTo(2 * catalog.Count)); Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>The hover of a hand or a colour to upgrade, on the shelf and in the boss's loot (review of 34c88b70d, M1 and M2): the level, the
        /// number before and after in blocks, then the rule; nothing says that it is forbidden.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V119_C_AnUpgradesHoverSaysTheChangeAndItsRule()
        {
            var errors = new List<string>(); string[] wanted = { "pair", "all_blue", "scatter" };
            foreach (string place in new[] { "loot", "shop" })
            {
                RunState state;
                if (place == "loot")
                {
                    state = LootShop24("L3"); var group = GroupOffers24(state);
                    for (int i = 0; i < 3; i++) { group[i].contentId = wanted[i]; group[i].basePrice = app.Config.colorDefinitions.Any(c => c.id == wanted[i]) ? app.Config.Color(wanted[i]).baseUpgradePrice : app.Config.Hand(wanted[i]).baseUpgradePrice; }
                }
                else
                {
                    state = ShopBoundaryFixture(); state.shop.offers.Clear(); foreach (string id in wanted.Take(2)) AddBoundaryOffer(state, id, "hand_upgrade", "pair");
                    state.shop.offers[1].contentId = wanted[1]; state.shop.offers[1].basePrice = app.Config.Color(wanted[1]).baseUpgradePrice; // a colour is sold as an upgrade of a hand is
                }
                yield return W14Load(state); yield return Art073Settle(.3f); int seen = 0;
                foreach (var offer in app.Session.State.shop.offers.Where(o => o.category == "hand_upgrade" && wanted.Contains(o.contentId)))
                {
                    seen++; string scope = place + " " + offer.contentId; var good = app.canvas.GetComponentsInChildren<Button>(false).First(b => b.name == "Product_" + offer.offerId); var tip = good.GetComponent<Art07HoverTip>() ?? good.GetComponentInChildren<Art07HoverTip>(false);
                    tip.show(); yield return SheetOpen119(); var sheet = FindActive<RectTransform>("ContentTooltip"); var texts = sheet.GetComponentsInChildren<TextMeshProUGUI>(false); string Text(string name) => texts.FirstOrDefault(t => t.name == name)?.text.Replace("\n", "");
                    if (texts.Any(t => t.name.StartsWith("NotNow119", StringComparison.Ordinal))) errors.Add(scope + ": says it is forbidden: " + Text("NotNow119_0"));
                    if (Text("Description")?.StartsWith("升到 ", StringComparison.Ordinal) != true || string.IsNullOrEmpty(Text("DescriptionFrom")) || string.IsNullOrEmpty(Text("DescriptionTo")) || Text("DescriptionFrom") == Text("DescriptionTo")) errors.Add(scope + ": the change reads " + Text("Description") + " / " + Text("DescriptionFrom") + " / " + Text("DescriptionTo"));
                    if (place == "shop" && Text("Tip114_0")?.Contains("最高 " + (app.Config.colorDefinitions.Any(c => c.id == offer.contentId) ? app.Config.maxColorLevel : app.Config.Hand(offer.contentId).maxLevel) + " 级") != true) errors.Add(scope + ": the rule reads " + Text("Tip114_0"));
                    WholeTexts117(sheet, scope, errors); yield return Shot119("upgrade-" + place + "-" + offer.contentId); tip.hide(); Canvas.ForceUpdateCanvases(); yield return null;
                }
                Assert.That(seen, Is.EqualTo(place == "loot" ? 3 : 2), place);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>The style that draws a line round its blocks (comic): the line runs along the whole of each side of a number's block, not only round
        /// its corners (second review, M2: a long middle squeezed into a few pixels was read from a blurred copy of the picture).</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V119_C_BlocksKeepTheirOutlineAlongEverySide()
        {
            AssertWindow116(); var errors = new List<string>(); int seen = 0; Scene116(Card116("C08", 1, 1), Card116("C54", 2, 2)); yield return W11Settle(); yield return InStyle117("comic");
            foreach (var card in app.Session.State.controllers.ToArray())
            {
                Click("Controller_" + card.instanceId); yield return Settle116(true, true); Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame(); var shot = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    foreach (var block in FindActive<RectTransform>("Dialog").GetComponentsInChildren<Image>(false).Where(i => i.name.Contains("ValueBlock119") && !i.canvasRenderer.cull))
                    {
                        var box = V06ScreenRect(block.rectTransform); var mask = block.GetComponentInParent<RectMask2D>(); if (mask != null && !Inside115(box, V06ScreenRect(mask.rectTransform), 0)) continue;
                        var list = block.GetComponentInParent<ScrollRect>(); if (list != null && !Inside115(box, V06ScreenRect(list.viewport != null ? list.viewport : (RectTransform)list.transform), 0)) continue; // scrolled out of the page
                        Assert.That(block.sprite, Is.SameAs(UiKit.Template("ui_frame_block"))); seen++; int x0 = Mathf.RoundToInt(box.xMin), x1 = Mathf.RoundToInt(box.xMax), y0 = Mathf.RoundToInt(box.yMin), y1 = Mathf.RoundToInt(box.yMax);
                        foreach (var (side, across, forward) in new[] { ("bottom", false, true), ("top", false, false), ("left", true, true), ("right", true, false) })
                        {
                            int length = across ? y1 - y0 : x1 - x0, dark = 0, asked = 0;
                            for (int k = length / 4; k < length * 3 / 4; k++)
                            {
                                // In a small window the line is 1.3 pixels, shared by two: there it is darker than the block it goes round.
                                // The block's own colour is the palest of the pixels behind the line: its words are dark on a pale block.
                                float body = Enumerable.Range(4, 4).Max(d => across ? Luma115(shot.GetPixel(forward ? x0 + d : x1 - 1 - d, y0 + k)) : Luma115(shot.GetPixel(x0 + k, forward ? y0 + d : y1 - 1 - d))), limit = app.canvas.scaleFactor > .99f ? .15f : body - .08f;
                                asked++; if (Enumerable.Range(0, 5).Min(d => across ? Luma115(shot.GetPixel(forward ? x0 + d : x1 - 1 - d, y0 + k)) : Luma115(shot.GetPixel(x0 + k, forward ? y0 + d : y1 - 1 - d))) <= limit) dark++;
                            }
                            if (dark < asked) errors.Add(card.definitionId + " " + block.name + " " + box.size + ": the line of the " + side + " is black on " + dark + " of " + asked + " pixels");
                        }
                    }
                }
                finally { UnityEngine.Object.Destroy(shot); }
                Click("CloseDialog"); yield return Settle116(true, false);
            }
            Assert.That(seen, Is.GreaterThanOrEqualTo(2)); Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>V3, V4: the page of a card in the six styles: its effect in parts, every glyph whole; the words of the rules under the card
        /// lead to the handbook and the handbook leads back to the same page.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V119_D_ATermOfACardsPageOpensTheHandbookAndLeadsBack()
        {
            AssertWindow116(); var errors = new List<string>(); var catalog = Catalog119(); Scene116(Card116("C08", 1, 1), Card116("C73", 1, 2), Card116("C54", 2, 3, "roll1")); yield return W11Settle();
            foreach (string theme in AllStyles9a)
            {
                yield return InStyle117(theme);
                foreach (var card in app.Session.State.controllers.ToArray())
                {
                    string id = card.definitionId, scope = theme + " " + id; Click("Controller_" + card.instanceId); yield return Settle116(true, true);
                    string title = DialogLabel("DialogTitle"), missing = EffectMissing119(PageText119(), card.star == 2 ? catalog[id].diamond.effect : catalog[id].effect, "SkillBody"); if (missing.Length > 0) errors.Add(scope + ": " + missing);
                    var chips = FindActive<RectTransform>("Dialog").GetComponentsInChildren<Button>(false).Where(b => b.name.StartsWith("TermChip119_", StringComparison.Ordinal)).ToArray(); Assert.That(chips, Is.Not.Empty, scope);
                    foreach (var chip in chips) if (V06ScreenRect((RectTransform)chip.transform).height < 39.5f) errors.Add(scope + ": " + chip.name + " is " + V06ScreenRect((RectTransform)chip.transform).height + " px high");
                    yield return Shot119("page-" + theme + "-" + id); yield return WholePage119(FindActive<RectTransform>("Dialog"), scope, errors);
                    string word = chips[0].transform.Find("Name").GetComponent<TextMeshProUGUI>().text; chips[0].onClick.Invoke(); yield return Settle116(true, true);
                    Assert.That(FindActive<TextMeshProUGUI>("TermTitle119").text, Is.EqualTo(word), scope); Assert.That(HasActive("DetailCard"), Is.False, scope); WholeTexts117(FindActive<RectTransform>("HandbookDetail118"), scope + " term", errors);
                    Click("HandbookBack119"); yield return Settle116(true, true); Assert.That(DialogLabel("DialogTitle"), Is.EqualTo(title), scope); Assert.That(HasActive("DetailCard"), Is.True, scope);
                    Click("CloseDialog"); yield return Settle116(true, false);
                }
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>V4: the shop in the six styles: the hover of every kind of good, of a held card, of the trait and of an item, and the page behind each;
        /// every word whole, over nothing, at 4.5:1. The page of a new die is one of them: its rules once stood dark on dark.</summary>
        [UnityTest, Timeout(1200000)] public IEnumerator PLAY_V119_V4_EveryGoodsHoverAndPageAreReadableInSixStyles()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>(); var readings = new List<Reading117>();
            yield return WithShopStyles117(Run); WriteReadings117("contrast-v119-sheets.txt", readings);
            errors.AddRange(readings.Where(r => r.ratio < GameApp.MinContrast11).Select(r => r.scope + ": " + r.name + " '" + r.text + "' reads at " + Two117(r.ratio)));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            IEnumerator Run()
            {
                yield return ContinueFormal116(SetAt117("oct", "Shop", 1, new[] { "C08", "C54" }).State); app.SkipVisual(); yield return Art073Settle(.6f); yield return NoToast117(); string before = StateJson();
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); yield return NoToast117(); var kinds = new HashSet<string>();
                    foreach (var offer in app.Session.State.shop.offers.Where(o => !o.sold).ToArray())
                    {
                        if (!kinds.Add(offer.category)) continue; string scope = theme + " " + offer.category;
                        var good = app.canvas.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == "Offer_" + offer.offerId || b.name == "Product_" + offer.offerId); if (good == null) { errors.Add(scope + ": not on the shelf"); continue; }
                        yield return Hover(good.gameObject, scope); good.onClick.Invoke(); yield return null; yield return Settle116(true, HasActive("Dialog"));
                        if (HasActive("Dialog")) { yield return DeepPage118(scope + " page", readings, errors); yield return Shot119("good-" + theme + "-" + offer.category); Click("CloseDialog"); yield return Settle116(true, false); }
                        else if (HasActive("CancelFacePick14")) { Click("CancelFacePick14"); yield return Settle116(true, false); }
                        else errors.Add(scope + ": the good opens nothing");
                    }
                    Assert.That(kinds.Count, Is.GreaterThanOrEqualTo(5), string.Join(" ", kinds));
                    foreach (string name in new[] { "Controller_" + app.Session.State.controllers[0].instanceId, "TraitCard117" }) yield return Hover(app.canvas.GetComponentsInChildren<Button>(false).First(b => b.name == name).gameObject, theme + " " + name.Split('_')[0]);
                }
                Assert.That(StateJson(), Is.EqualTo(before), "reading changes nothing");
            }
            IEnumerator Hover(GameObject over, string scope)
            {
                var tip = over.GetComponent<Art07HoverTip>() ?? over.GetComponentInChildren<Art07HoverTip>(false); if (tip == null) { errors.Add(scope + ": no hover"); yield break; }
                tip.show(); yield return SheetOpen119(); var sheet = FindActive<RectTransform>("ContentTooltip"); var texts = sheet.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)).ToArray();
                WholeTexts117(sheet, scope + " hover", errors); ClearOfOneAnother119(sheet, scope + " hover", errors); yield return Measure117(scope + " hover", texts, readings); tip.hide(); Canvas.ForceUpdateCanvases(); yield return null;
            }
        }

        // ---------------------------------------------------------------- B: ten cards, the page of the build
        /// <summary>V1: ten cards beside a trait: all ten on the preview and the play page, in their order, over nothing, every glyph whole, each
        /// at least 40 px wide and high, and no button for the rest of them.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V119_B1_TenCardsStandWholeBesideATrait()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>();
            foreach (string phase in new[] { "Preview", "Play", "Shop" })
            {
                yield return ContinueFormal116(SetAt117("ladder", phase, 1, TenCards117).State); app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117();
                foreach (string theme in AllStyles9a)
                {
                    yield return InStyle117(theme); yield return NoToast117(); Canvas.ForceUpdateCanvases(); string scope = phase + " " + theme; var held = HeldCards117(); var boxes = held.Select(V06ScreenRect).ToArray();
                    if (held.Length != 10) errors.Add(scope + ": " + held.Length + " cards");
                    var all = app.canvas.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == "AllControllerStates" || (b.GetComponentInChildren<TextMeshProUGUI>(false)?.text ?? "").StartsWith("全部 10 张", StringComparison.Ordinal)); if (all != null) errors.Add(scope + ": there is a button for all cards: " + all.name);
                    CheckTraitCard117(scope, errors);
                    for (int i = 0; i < boxes.Length; i++)
                    {
                        if (boxes[i].width < 39.5f || boxes[i].height < 39.5f) errors.Add(scope + ": card " + (i + 1) + " is " + boxes[i].size);
                        if (!Inside115(boxes[i], new Rect(0, 0, Screen.width, Screen.height))) errors.Add(scope + ": card " + (i + 1) + " leaves the window");
                        for (int j = i + 1; j < boxes.Length; j++) if (W13Overlap(boxes[i], boxes[j])) errors.Add(scope + ": cards " + (i + 1) + " and " + (j + 1) + " overlap");
                    }
                    var order = app.canvas.GetComponentsInChildren<Graphic>(false); foreach (var card in held) foreach (var label in card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text))) W13GlyphCheck(label, scope, order, errors);
                    yield return Shot119("ten-" + phase.ToLowerInvariant() + "-" + theme);
                    // V2: the page of the build has its own button on the table and before a stage; before a stage the order can be changed on it.
                    if (phase == "Shop") continue; var build = (RectTransform)Button("ViewBuild119").transform; var at = V06ScreenRect(build); if (at.height < 39.5f || at.width < 39.5f) errors.Add(scope + ": the button of the build is " + at.size);
                    WholeTexts117(build, scope + " ViewBuild119", errors); if (phase == "Play") { WholeTexts117((RectTransform)Button("ViewDice").transform, scope + " ViewDice", errors); if (W13Overlap(at, V06ScreenRect((RectTransform)Button("ViewDice").transform))) errors.Add(scope + ": the two buttons overlap"); }
                    if (theme != GameTheme.DefaultId) continue; Click("ViewBuild119"); yield return Settle116(true, true); Assert.That(DialogLabel("DialogTitle"), Is.EqualTo("我的构筑"), scope); Assert.That(app.canvas.GetComponentsInChildren<Button>(false).Any(b => b.name.StartsWith("MoveRight", StringComparison.Ordinal)), Is.EqualTo(phase == "Preview"), scope); WholeTexts117(FindActive<RectTransform>("Dialog"), scope + " page", errors); Click("CloseDialog"); yield return Settle116(true, false);
                }
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>V2: the page "我的构筑" from the shop and from the page that ends a run: ten cards at a readable size, the trait, the items,
        /// the raised hands; every text whole in the six styles; a card opens its details and the way back leads here.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V119_B2_TheBuildPageShowsTheWholeBuild()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>();
            foreach (string kind in new[] { "Shop", "won" })
            {
                yield return ContinueFormal116(kind == "Shop" ? SetAt117("ladder", "Shop", 1, TenCards117, x => { x.handLevels.Single(h => h.handId == "pair").level = 3; x.colorLevels[0].level = 1; }).State : Over117("ladder", kind, TenCards117)); app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117();
                foreach (string theme in AllStyles9a)
                {
                    yield return InStyle117(theme); yield return NoToast117(); string scope = kind + " " + theme; if (kind == "Shop") app.ShowControllerOrder(); else Click("EndBreakdown"); yield return Settle116(true, true);
                    Assert.That(DialogLabel("DialogTitle"), Is.EqualTo("我的构筑"), scope); var dialog = FindActive<RectTransform>("Dialog"); var state = app.Session.State; var cards = state.controllers.Select(c => FindActive<RectTransform>("OrderCard" + c.instanceId)).ToArray(); var boxes = cards.Select(V06ScreenRect).ToArray(); var page = V06ScreenRect(dialog);
                    for (int i = 0; i < boxes.Length; i++)
                    {
                        if (!Inside115(boxes[i], page)) errors.Add(scope + ": card " + (i + 1) + " leaves the page"); if (boxes[i].height < 230 * app.canvas.scaleFactor) errors.Add(scope + ": card " + (i + 1) + " is " + boxes[i].size);
                        for (int j = i + 1; j < boxes.Length; j++) if (W13Overlap(boxes[i], boxes[j])) errors.Add(scope + ": cards " + (i + 1) + " and " + (j + 1) + " overlap");
                    }
                    Assert.That(HasActive("BuildTitle119_Trait") && HasActive("BuildTitle119_Items") && HasActive("BuildTitle119_Hands"), Is.True, scope);
                    if (kind == "Shop") Assert.That(HasActive("BuildHand119_pair") && HasActive("BuildHand119_" + state.colorLevels[0].handId), Is.True, scope);
                    WholeTexts117(dialog, scope, errors); yield return Shot119("build-" + kind + "-" + theme);
                    if (theme == GameTheme.DefaultId)
                    {
                        Click("OrderCard" + state.controllers[4].instanceId); yield return Settle116(true, true); Assert.That(DialogLabel("DialogTitle"), Is.EqualTo(app.Config.Controller(state.controllers[4].definitionId).displayName)); Assert.That(HasActive("SellController"), Is.EqualTo(kind == "Shop"));
                        Click("PageBack119"); yield return Settle116(true, true); Assert.That(DialogLabel("DialogTitle"), Is.EqualTo("我的构筑"), scope);
                    }
                    Click("CloseDialog"); yield return Settle116(true, false); Assert.That(HasActive("PageBack119"), Is.False);
                }
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // ---------------------------------------------------------------- F: the seed on the page that ends a run
        /// <summary>V6: a run that was won, lost or stopped in endless mode shows its seed; the button copies it, says so and changes nothing else;
        /// a new run with the copied seed is the same run.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V119_F_TheSeedIsCopiedFromThePageThatEndsARun()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>(); string clipboard = GUIUtility.systemCopyBuffer;
            try
            {
                foreach (string kind in new[] { "won", "failed", "stopped" })
                {
                    yield return ContinueFormal116(Over117("ladder", kind, TenCards117)); app.SkipVisual(); yield return Art073Settle(.6f); yield return NoToast117(); string seed = app.Session.State.seed.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    foreach (string theme in AllStyles9a)
                    {
                        yield return InStyle117(theme); yield return NoToast117(); string scope = kind + " " + theme; GUIUtility.systemCopyBuffer = "-"; string before = StateJson(); var chip = (RectTransform)Button("CopySeed119").transform;
                        Assert.That(chip.Find("EndSeed119").GetComponent<TextMeshProUGUI>().text, Is.EqualTo(seed), scope); Assert.That(chip.Find("Copy").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("复制"), scope);
                        var box = V06ScreenRect(chip); if (box.height < 39.5f) errors.Add(scope + ": the button is " + box.size); if (W13Overlap(box, V06ScreenRect(FindActive<TextMeshProUGUI>("EndStats").rectTransform))) errors.Add(scope + ": the button covers the line of the run");
                        WholeTexts117(FindActive<RectTransform>("RunResult"), scope, errors); yield return Shot119("seed-" + kind + "-" + theme);
                        Click("CopySeed119"); Assert.That(GUIUtility.systemCopyBuffer, Is.EqualTo(seed), scope); Assert.That(chip.Find("Copy").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("已复制"), scope); Assert.That(StateJson(), Is.EqualTo(before), scope);
                        WholeTexts117(chip, scope + " copied", errors);
                    }
                }
            }
            finally { GUIUtility.systemCopyBuffer = clipboard; }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
    }
}

