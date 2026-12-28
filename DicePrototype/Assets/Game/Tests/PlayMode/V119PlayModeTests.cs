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
                        var sheet = Hover116(card.instanceId); var labels = sheet.GetComponentsInChildren<TextMeshProUGUI>(false); var values = labels.Where(t => t.transform.parent == sheet && Regex.IsMatch(t.name, @"^State\d*$")).ToArray();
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
                    WholeTexts117(FindActive<RectTransform>("DetailCard").parent, scope, errors); yield return Shot119("page-" + theme + "-" + id);
                    string word = chips[0].transform.Find("Name").GetComponent<TextMeshProUGUI>().text; chips[0].onClick.Invoke(); yield return Settle116(true, true);
                    Assert.That(FindActive<TextMeshProUGUI>("TermTitle119").text, Is.EqualTo(word), scope); Assert.That(HasActive("DetailCard"), Is.False, scope); WholeTexts117(FindActive<RectTransform>("HandbookDetail118"), scope + " term", errors);
                    Click("HandbookBack119"); yield return Settle116(true, true); Assert.That(DialogLabel("DialogTitle"), Is.EqualTo(title), scope); Assert.That(HasActive("DetailCard"), Is.True, scope);
                    Click("CloseDialog"); yield return Settle116(true, false);
                }
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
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
                    var all = app.canvas.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == "AllControllerStates" || (b.GetComponentInChildren<TextMeshProUGUI>(false)?.text ?? "").StartsWith("全部 10 张", StringComparison.Ordinal)); if (all != null && phase != "Shop") errors.Add(scope + ": there is a button for all cards: " + all.name);
                    CheckTraitCard117(scope, errors);
                    for (int i = 0; i < boxes.Length; i++)
                    {
                        if (boxes[i].width < 39.5f || boxes[i].height < 39.5f) errors.Add(scope + ": card " + (i + 1) + " is " + boxes[i].size);
                        if (!Inside115(boxes[i], new Rect(0, 0, Screen.width, Screen.height))) errors.Add(scope + ": card " + (i + 1) + " leaves the window");
                        for (int j = i + 1; j < boxes.Length; j++) if (W13Overlap(boxes[i], boxes[j])) errors.Add(scope + ": cards " + (i + 1) + " and " + (j + 1) + " overlap");
                    }
                    var order = app.canvas.GetComponentsInChildren<Graphic>(false); foreach (var card in held) foreach (var label in card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text))) W13GlyphCheck(label, scope, order, errors);
                    yield return Shot119("ten-" + phase.ToLowerInvariant() + "-" + theme);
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

