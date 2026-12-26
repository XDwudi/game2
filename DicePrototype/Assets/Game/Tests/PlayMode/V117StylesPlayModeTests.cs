using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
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
    /// <summary>V1.1.7 N1C (docs/specs/v117/briefs/N1C_STYLES.md): the new-run panel, the trait card, the shop and the results page
    /// in the five styles besides the default one, and the small flat faces of the new-run panel in all six. Pictures go to
    /// artifacts/cache/v117/n1c; the ones handed over are copied to evidence/v117/ui/n1c.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly string[] OtherStyles117 = { "swiss", "sancai", "comic", "deco", "glass" };
        private static readonly string[] TenCards117 = { "C46", "C10", "C13", "C08", "C06", "C12", "C20:slotless", "C21:slotless", "C57:slotless", "C56:slotless" };
        private static string StylesOutput117
        {
            get
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v117", "n1c", Screen.width + "x" + Screen.height));
                Directory.CreateDirectory(dir); return dir;
            }
        }
        private IEnumerator StyleShot117(string name)
        {
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            // The characters of this picture that the style's title font lacks (a fallback draws them), for title-font-gaps.txt.
            if (UiKit.TitleFont != null)
                File.AppendAllLines(Path.Combine(StylesOutput117, "title-font-gaps.txt"), app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.isActiveAndEnabled && t.font == UiKit.TitleFont && !string.IsNullOrWhiteSpace(t.text))
                    .Select(t => (label: t, missing: string.Concat(t.textInfo.characterInfo.Take(t.textInfo.characterCount).Where(c => c.isVisible && c.fontAsset != t.font).Select(c => c.character).Distinct())))
                    .Where(g => g.missing.Length > 0).Select(g => name + "\t" + g.label.name + "\t" + g.label.text.Replace("\n", " / ") + "\t" + g.missing).ToArray());
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { Assert.That(texture.width, Is.EqualTo(Screen.width)); File.WriteAllBytes(Path.Combine(StylesOutput117, name + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }
        private IEnumerator InStyle117(string theme)
        {
            if (app.ThemeId11 != theme) app.ApplyTheme11(theme);
            yield return Art073Settle(.5f); Assert.That(app.ThemeId11, Is.EqualTo(theme));
        }
        /// <summary>The card slots the calibration is confirming (briefs/N1B_POLISH.md) in the configuration in memory, where the costs
        /// are at their longest; the returned action puts the configuration's own back.</summary>
        private Action CandidateSlots117()
        {
            var before = app.Config.startingSets.Select(s => (set: s, start: s.initialControllerSlots, limit: s.maxOrdinaryControllerSlots)).ToArray();
            foreach (var (id, start, limit) in new[] { ("std", 5, 7), ("red", 3, 5), ("elite", 3, 5), ("ladder", 4, 6), ("pairs", 4, 6), ("gold", 3, 5), ("oct", 3, 5) })
            { var set = app.Config.StartingSet(id); set.initialControllerSlots = start; set.maxOrdinaryControllerSlots = limit; }
            return () => { foreach (var (set, start, limit) in before) { set.initialControllerSlots = start; set.maxOrdinaryControllerSlots = limit; } };
        }
        /// <summary>Every text under a panel whole: each glyph drawn, in its box, in its frame, uncovered, and at least 13 px.</summary>
        private void WholeTexts117(Transform root, string scope, List<string> errors)
        {
            Canvas.ForceUpdateCanvases(); var order = app.canvas.GetComponentsInChildren<Graphic>(false);
            foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.isActiveAndEnabled && t.color.a > .05f && !string.IsNullOrWhiteSpace(t.text)))
            {
                W13GlyphCheck(text, scope, order, errors);
                if (text.fontSize * text.rectTransform.lossyScale.y < 13 - .01f) errors.Add(scope + ": " + text.name + " '" + text.text + "' is " + text.fontSize * text.rectTransform.lossyScale.y + " px");
            }
        }

        /// <summary>One label measured on the screen: its colour on the colours drawn under its glyphs with the label away.</summary>
        private sealed class Reading117 { public string scope, name, text; public Color ink, fill; public float ratio, worst, drawn; }
        /// <summary>
        /// The contrast of labels as drawn: the page is captured with them and without them; the fill is the median colour under a
        /// label's glyphs, "worst" the ratio on the twentieth part of those pixels that is hardest on the label (a pattern or a
        /// gradient), "drawn" the ratio of the glyphs' own strongest tenth, which thin strokes keep below the label's colour.
        /// </summary>
        private IEnumerator Measure117(string scope, IEnumerable<TextMeshProUGUI> labels, List<Reading117> into)
        {
            Canvas.ForceUpdateCanvases(); var all = labels.Select(t => (label: t, glyphs: W11bGlyphRects(t))).Where(t => t.glyphs.Count > 0).ToArray(); Assert.That(all, Is.Not.Empty, scope);
            yield return new WaitForEndOfFrame(); var with = ScreenCapture.CaptureScreenshotAsTexture(); foreach (var (label, _) in all) label.enabled = false;
            yield return new WaitForEndOfFrame(); var without = ScreenCapture.CaptureScreenshotAsTexture(); foreach (var (label, _) in all) label.enabled = true; Canvas.ForceUpdateCanvases();
            try
            {
                var a = with.GetPixels32(); var b = without.GetPixels32(); int w = with.width, h = with.height;
                foreach (var (label, glyphs) in all)
                {
                    var under = new List<Color>(); var ink = new List<(int far, Color at)>(); Color own = label.color; own.a = 1;
                    foreach (var r in glyphs)
                        for (int y = Mathf.Max(0, Mathf.FloorToInt(r.yMin)); y < Mathf.Min(h, Mathf.CeilToInt(r.yMax)); y++)
                            for (int x = Mathf.Max(0, Mathf.FloorToInt(r.xMin)); x < Mathf.Min(w, Mathf.CeilToInt(r.xMax)); x++)
                            { var p = b[y * w + x]; var q = a[y * w + x]; under.Add(p); ink.Add((Math.Abs(p.r - q.r) + Math.Abs(p.g - q.g) + Math.Abs(p.b - q.b), q)); }
                    under.Sort((p, q) => GameApp.Luminance11(p).CompareTo(GameApp.Luminance11(q))); Color fill = under[under.Count / 2];
                    var hard = under.Select(p => GameApp.Contrast11(own, p)).OrderBy(r => r).ToArray();
                    var core = ink.OrderByDescending(k => k.far).Take(Math.Max(1, ink.Count / 10)).Select(k => k.at).OrderBy(GameApp.Luminance11).ToArray();
                    into.Add(new Reading117 { scope = scope, name = label.name, text = label.text.Replace("\n", " / "), ink = own, fill = fill, ratio = GameApp.Contrast11(own, fill), worst = hard[hard.Length / 20], drawn = GameApp.Contrast11(core[core.Length / 2], fill) });
                }
            }
            finally { UnityEngine.Object.Destroy(with); UnityEngine.Object.Destroy(without); }
        }
        private static string Two117(float f) => f.ToString("0.00", CultureInfo.InvariantCulture);
        private static void WriteReadings117(string file, IEnumerable<Reading117> rows)
            => File.WriteAllLines(Path.Combine(StylesOutput117, file), new[] { "scope\tlabel\ttext\tink\tfill\tratio\tworst5%\tglyphs" }
                .Concat(rows.Select(r => string.Join("\t", r.scope, r.name, r.text, "#" + ColorUtility.ToHtmlStringRGB(r.ink), "#" + ColorUtility.ToHtmlStringRGB(r.fill), Two117(r.ratio), Two117(r.worst), Two117(r.drawn)))));

        // ---------------------------------------------------------------- the new-run panel (C1, C2)
        /// <summary>N1C-1, N1C-2: the new-run panel in the six styles, with the card slots the calibration is confirming: a new player's
        /// (six sets closed), and with every set open and cleared the standard, the elite, the ladder and the gold set chosen. All of
        /// CheckNewRun116 holds, and the words of the cells read at 4.5:1 whether the set is chosen, open or closed.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V117_N1C_TheNewRunPanelInSixStyles()
        {
            AssertWindow116(); var errors = new List<string>(); var readings = new List<Reading117>(); var restore = CandidateSlots117();
            try { yield return WithShopStyles117(Run); } finally { restore(); }
            WriteReadings117("contrast-newrun.txt", readings);
            errors.AddRange(readings.Where(r => r.ratio < GameApp.MinContrast11).Select(r => r.scope + ": " + r.name + " '" + r.text + "' reads at " + Two117(r.ratio)));
            // The line that says how a closed set opens is the smallest of its cell: it is not muted as the rest of the cell is.
            foreach (string theme in ScreenThemes24)
            {
                var closed = readings.Where(r => r.scope == theme + " locked" && r.name == "SetRecord" && r.text.EndsWith("后开放", StringComparison.Ordinal)).ToArray(); if (closed.Length == 0) errors.Add(theme + ": no closed set was measured");
                float muted = readings.Where(r => r.scope == theme + " locked" && r.name == "SetName").Select(r => r.ratio).DefaultIfEmpty(0).Min();
                errors.AddRange(closed.Where(r => r.ratio <= muted).Select(r => r.scope + ": '" + r.text + "' is as muted (" + Two117(r.ratio) + ") as the name of its set"));
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            IEnumerator Run()
            {
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme);
                    foreach (string file in new[] { app.FormalRecordLocation111, app.FormalRecordLocation111 + ".backup" }) if (File.Exists(file)) File.Delete(file);
                    WriteRecords116(null); yield return OpenNewRun116(); yield return Page("std", "locked");
                    WriteRecords116(s => { foreach (var set in app.Config.startingSets) s.NoteRun(Won116(set.id, "D1")); }); yield return OpenNewRun116();
                    foreach (string set in new[] { "std", "elite", "ladder", "gold" }) yield return Page(set, set);
                    Click("CloseDialog"); yield return null;
                    IEnumerator Page(string set, string name)
                    {
                        if (app.SelectedNewRunSet116 != set) Click("StartingSet_" + set);
                        yield return Settle116(true, true); yield return Art073Settle(.3f); string scope = theme + " " + name; CheckNewRun116(scope, set, errors);
                        yield return StyleShot117(theme + "-newrun-" + name);
                        if (name == "locked" || name == "ladder") yield return Measure117(scope, app.Config.startingSets.SelectMany(s => FindActive<RectTransform>("StartingSet_" + s.id).GetComponentsInChildren<TextMeshProUGUI>(false)).Where(t => t.name.StartsWith("Set", StringComparison.Ordinal) && !string.IsNullOrEmpty(t.text)), readings);
                    }
                }
            }
        }

        /// <summary>How a small flat face of a six-sided die is drawn, whatever its size: the edge and its width, the paper, and what
        /// else lies on it besides pips.</summary>
        private static string FaceLook117(RectTransform tile)
        {
            var paper = (RectTransform)tile.Find("FacePaper117"); var edge = tile.GetComponent<Image>(); if (paper == null || edge == null) return tile.name + " has no edge of its own";
            var fill = paper.GetComponent<Image>(); var at = paper.anchoredPosition; var rest = tile.rect.size - paper.rect.size - new Vector2(at.x, -at.y);
            return "edge #" + ColorUtility.ToHtmlStringRGBA(edge.color) + " " + string.Join(" ", new[] { at.x, -at.y, rest.x, rest.y }.Select(Two117)) + ", paper #" + ColorUtility.ToHtmlStringRGBA(fill.color)
                + (edge.sprite == null && fill.sprite == null ? "" : ", with a picture") + string.Concat(tile.Cast<Transform>().Where(t => t.gameObject.activeSelf && t != paper && !t.name.StartsWith("Pip", StringComparison.Ordinal)).Select(t => ", " + t.name));
        }
        /// <summary>N1C-1: in the six styles a face of the new-run panel, in a set's cell and under the dice of the tray, is drawn as the
        /// shelf draws it: a thin edge, 3 units of gold on a gold face, no stretched ring. Their number and order are the dice's, and
        /// the two values of a ladder die stand one above the other on one plate, which no single face has.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V117_N1C_ASmallFaceLooksTheSameOnThePanelAndOnTheShelf()
        {
            AssertWindow116(); var errors = new List<string>(); var shelf = new Dictionary<string, string>(); int gold = 0, thin = 0, pairs = 0; yield return WithShopStyles117(Run);
            Assert.That(errors, Is.Empty, string.Join("\n", errors)); Assert.That((gold > 0, thin > 0, pairs > 0), Is.EqualTo((true, true, true)));
            IEnumerator Run()
            {
                var shop = W14ShopFixture(true); var die = shop.shop.offers.First(o => o.category == "new_die" && string.IsNullOrEmpty(o.groupId) && o.die.faces.Length == 6).die; die.faces[0].isGold = true; foreach (var f in die.faces.Skip(1)) f.isGold = false;
                yield return W14Load(shop);
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); var tiles = W14Main.GetComponentsInChildren<RectTransform>(false).Where(t => t.name.StartsWith("FaceTile14_", StringComparison.Ordinal) && t.parent.name == "FaceStrip14").ToArray();
                    foreach (bool golden in new[] { true, false })
                    {
                        var looks = tiles.Where(t => t.GetComponent<Image>() != null && ((Vector4)(t.GetComponent<Image>().color - UiKit.Gold)).magnitude < .01f == golden).Select(FaceLook117).Distinct().ToArray();
                        if (looks.Length != 1) errors.Add(theme + ": the shelf draws a " + (golden ? "gold" : "plain") + " face in " + looks.Length + " ways: " + string.Join(" / ", looks)); else shelf[theme + golden] = looks[0];
                        if (looks.Any(l => l.Contains("GoldRim14"))) errors.Add(theme + ": the shelf has a ring");
                    }
                }
                Click("Pause"); yield return null; Click("MainMenu"); yield return Art073Settle(.3f);
                WriteRecords116(s => { foreach (var set in app.Config.startingSets) s.NoteRun(Won116(set.id, "D1")); }); var records = new FormalRecordStore(app.FormalRecordLocation111);
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); yield return OpenNewRun116();
                    foreach (var set in app.Config.startingSets)
                    {
                        if (app.SelectedNewRunSet116 != set.id) Click("StartingSet_" + set.id); yield return Art073Settle(.2f); string scope = theme + " " + set.id; CheckNewRun116(scope, set.id, errors);
                        var start = NewRunView116.Preview(app.Config, set.id);
                        for (int i = 0; i < start.dice.Length; i++)
                        {
                            var block = (RectTransform)NewRunDialog116.Find("NewRunFaces116_" + i); var tiles = block.Cast<RectTransform>().Where(t => t.gameObject.activeSelf).ToArray();
                            string read = string.Join(" ", tiles.OrderByDescending(t => Mathf.Round(t.anchoredPosition.y)).ThenBy(t => t.anchoredPosition.x).Select(t => t.name)), want = string.Join(" ", start.dice[i].faces.Select(f => "Face116_" + f.faceId));
                            if (read != want) errors.Add(scope + " die " + i + " reads " + read + ", not " + want);
                            Looks(scope + " die " + i, tiles, start.dice[i].faces);
                        }
                        // The chosen set's own cell, so that every cell is read once in its chosen look; CheckNewRun116 reads the others.
                        var row = (RectTransform)FindActive<RectTransform>("StartingSet_" + set.id).Find("SetFaces117"); var telling = NewRunView116.Set(app.Config, records, set.id, set.id).faces; float last = float.MinValue;
                        for (int i = 0; i < telling.Length; i++)
                        {
                            var tiles = telling[i].Select((_, f) => (RectTransform)row.Find("SetFace117_" + i + "_" + f)).ToArray(); Looks(scope + " cell " + i, tiles, telling[i]); float x = tiles[0].anchoredPosition.x;
                            if (x <= last || tiles.Any(t => t.anchoredPosition.x != x) || tiles.Skip(1).Where((t, f) => t.anchoredPosition.y >= tiles[f].anchoredPosition.y).Any()) errors.Add(scope + ": the faces of die " + i + " are not in their place"); last = x;
                            var plate = row.Find("SetFacePlate117_" + i) as RectTransform; bool shown = plate != null && plate.gameObject.activeSelf;
                            if (shown != (tiles.Length > 1)) errors.Add(scope + ": die " + i + " with " + tiles.Length + " faces has a plate: " + shown);
                            if (!shown) continue; pairs++;
                            if (tiles.Any(t => t.GetSiblingIndex() < plate.GetSiblingIndex() || !Inside115(V06ScreenRect(t), V06ScreenRect(plate), 0))) errors.Add(scope + ": the plate of die " + i + " does not hold its faces");
                        }
                    }
                    Click("CloseDialog"); yield return null;
                    void Looks(string what, RectTransform[] tiles, FaceState[] faces)
                    {
                        for (int f = 0; f < faces.Length; f++)
                        {
                            if (app.Config.KindOfFace(faces[f].faceId).id == GameConfig.EightSidedKindId) { if (tiles[f].GetComponent<OctagonFace117>() == null) errors.Add(what + ": an eight-sided face is not cut"); continue; }
                            string look = FaceLook117(tiles[f]); if (faces[f].isGold) gold++; else thin++;
                            if (shelf.TryGetValue(theme + faces[f].isGold, out var same) && look != same) errors.Add(what + " " + faces[f].faceId + " is drawn " + look + ", on the shelf " + same);
                            var paper = tiles[f].Find("FacePaper117") as RectTransform; if (paper == null) { errors.Add(what + ": " + look); continue; }
                            var outer = V06ScreenRect(tiles[f]); var inner = V06ScreenRect(paper);
                            if (new[] { inner.xMin - outer.xMin, outer.xMax - inner.xMax, inner.yMin - outer.yMin, outer.yMax - inner.yMax }.Min() < .95f) errors.Add(what + " " + faces[f].faceId + " has an edge thinner than a pixel");
                        }
                    }
                }
            }
        }

        // ---------------------------------------------------------------- the trait card (C2)
        /// <summary>N1C-2: the play page of a run with a trait in the five styles: before the hand is scored, at the moment the trait
        /// acts, after the hand, and with ten cards held. The trait card passes the checks it has in the default style, and its words
        /// read at 4.5:1.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V117_N1C_ThePlayPageWithATraitInFiveStyles()
        {
            var errors = new List<string>(); var readings = new List<Reading117>(); string badge = "CardBadge11_" + ControllerRules.TraitSourceId;
            yield return WithShopStyles117(Run); PlayerPrefs.SetInt("reduced", 1);
            Finish117("contrast-play.txt", readings, errors);
            IEnumerator Run()
            {
                foreach (string theme in OtherStyles117)
                {
                    PlayerPrefs.SetInt("reduced", 0); yield return ContinueFormal116(TraitHand117("pairs", new[] { 2, 2, 3, 3, 5 }, null, "C53", "C10", "C08")); app.SkipVisual();
                    yield return InStyle117(theme); yield return NoToast117(); yield return Art073Settle(.3f); CheckTraitCard117(theme + " before", errors); yield return StyleShot117(theme + "-play-before");
                    yield return Measure117(theme + " before", TraitCards117().Single().GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)), readings);
                    Click("Submit"); double limit = Time.realtimeSinceStartupAsDouble + 25; while (!HasActive(badge) && app.IsBusy && Time.realtimeSinceStartupAsDouble < limit) yield return null;
                    Assert.That(HasActive(badge), Is.True, theme + ": the trait acts"); yield return Art073Settle(.12f); yield return StyleShot117(theme + "-play-acts");
                    while (app.IsBusy && Time.realtimeSinceStartupAsDouble < limit) yield return null; Assert.That(app.IsBusy, Is.False, theme);
                    yield return NoToast117(); yield return Art073Settle(.3f); yield return StyleShot117(theme + "-play-after");
                    // The factor of the last hand stays on a card until the next action, over the end of the name: known and accepted
                    // (briefs/N1C_STYLES.md, C2). Nothing else may cover anything.
                    var after = new List<string>(); CheckTraitCard117(theme + " after", after); errors.AddRange(after.Where(e => !(e.Contains("TraitCard117/Name '") && e.Contains("covered by Score11Layer/" + badge + " "))));
                }
                PlayerPrefs.SetInt("reduced", 1); yield return ContinueFormal116(SetAt117("ladder", "Play", 1, TenCards117, x => x.trait.state.growth = 3 * app.Config.Controller("C83").parameters.growthEvent).State); app.SkipVisual(); yield return NoToast117();
                foreach (string theme in OtherStyles117)
                {
                    yield return InStyle117(theme); yield return NoToast117(); CheckTraitCard117(theme + " ten", errors); yield return StyleShot117(theme + "-play-ten");
                    yield return Measure117(theme + " ten", TraitCards117().Single().GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)), readings);
                }
            }
        }
        private void Finish117(string file, List<Reading117> readings, List<string> errors)
        {
            WriteReadings117(file, readings); errors.AddRange(readings.Where(r => r.ratio < GameApp.MinContrast11).Select(r => r.scope + ": " + r.name + " '" + r.text + "' reads at " + Two117(r.ratio)));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>N1C-2: the shop of a run with a trait in the five styles, the trait at the left of the build row, its hover and its
        /// details; and the results page of a won run with ten cards.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V117_N1C_TheShopAndTheResultsWithATraitInFiveStyles()
        {
            var errors = new List<string>(); var readings = new List<Reading117>(); PlayerPrefs.SetInt("reduced", 1);
            yield return WithShopStyles117(Run); Finish117("contrast-trait.txt", readings, errors);
            IEnumerator Run()
            {
                yield return ContinueFormal116(SetAt117("ladder", "Shop", 1, new[] { "C46", "C10", "C13", "C08" }, x => x.trait.state.growth = 3 * app.Config.Controller("C83").parameters.growthEvent).State); app.SkipVisual(); yield return NoToast117();
                foreach (string theme in OtherStyles117)
                {
                    yield return InStyle117(theme); yield return NoToast117(); CheckTraitCard117(theme + " shop", errors); W14CheckTexts(theme + " shop", errors); yield return StyleShot117(theme + "-shop");
                    var card = TraitCards117().Single(); yield return Measure117(theme + " shop", card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)), readings);
                    var pointer = new PointerEventData(EventSystem.current) { position = V06ScreenRect(card).center }; ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    double limit = Time.unscaledTimeAsDouble + 2; while (!HasActive("ContentTooltip") && Time.unscaledTimeAsDouble < limit) yield return null; yield return Art073Settle(.3f);
                    var sheet = FindActive<RectTransform>("ContentTooltip"); WholeTexts117(sheet, theme + " hover", errors); if (!Inside115(V06ScreenRect(sheet), new Rect(0, 0, Screen.width, Screen.height), 0)) errors.Add(theme + ": the hover leaves the screen");
                    yield return StyleShot117(theme + "-shop-hover"); yield return Measure117(theme + " hover", sheet.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)), readings);
                    ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerExitHandler); yield return Art073Settle(.3f);
                    Click(GameApp.TraitCardName117); yield return Settle116(true, true); yield return Art073Settle(.2f); var dialog = FindActive<RectTransform>("Dialog"); WholeTexts117(dialog, theme + " details", errors);
                    yield return StyleShot117(theme + "-shop-details"); yield return Measure117(theme + " details", dialog.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)), readings);
                    Click("CloseDialog"); yield return Art073Settle(.3f);
                }
                yield return ContinueFormal116(Over117("ladder", "won", TenCards117)); app.SkipVisual(); yield return Art073Settle(.6f); yield return NoToast117(); Assert.That(app.Session.State.phase, Is.EqualTo("RunWon"));
                foreach (string theme in OtherStyles117)
                {
                    yield return InStyle117(theme); yield return NoToast117(); if (HasActive("SkipResultReveal")) Click("SkipResultReveal"); yield return Art073Settle(.6f);
                    CheckTraitCard117(theme + " result", errors); WholeTexts117(FindActive<RectTransform>("RunResult"), theme + " result", errors); yield return StyleShot117(theme + "-result-won");
                    yield return Measure117(theme + " result", TraitCards117().Single().GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)), readings);
                }
            }
        }

        /// <summary>N1C-2: in the six styles the dashed positions the shelf can still be widened by end inside the shelf's keyline (they
        /// crossed the thick frames of comic, deco and sancai), and the count beside "卡牌" stands as high as the notes of the other
        /// zones do beside their titles.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V117_N1C_TheShelfKeepsInsideItsFrameInSixStyles()
        {
            var errors = new List<string>(); yield return WithShopStyles117(Run); Assert.That(errors, Is.Empty, string.Join("\n", errors));
            IEnumerator Run()
            {
                yield return W14Load(W14ShopFixture(false)); float unit = app.canvas.scaleFactor;
                float Middle(TextMeshProUGUI label) { var ink = W11bGlyphRects(label); return (ink.Min(g => g.yMin) + ink.Max(g => g.yMax)) * .5f; }
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); var shelf = (RectTransform)W14Main.Find("ControllerShelf"); var line = V06ScreenRect((RectTransform)shelf.Find("ShelfKeyline114"));
                    var closed = shelf.Cast<RectTransform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith("ClosedCardSlot117_", StringComparison.Ordinal)).ToArray(); if (closed.Length == 0) errors.Add(theme + ": no closed position");
                    foreach (var slot in closed)
                    {
                        var r = V06ScreenRect(slot); float right = (line.xMax - r.xMax) / unit, foot = (r.yMin - line.yMin) / unit;
                        if (right < 4 - .05f || foot < 4 - .05f) errors.Add(theme + ": " + slot.name + " ends " + right.ToString("F1") + " and " + foot.ToString("F1") + " units inside the outer edge of the 2-unit keyline");
                        foreach (var note in slot.GetComponentsInChildren<TextMeshProUGUI>(false)) if (!W11bGlyphRects(note).All(g => Inside115(g, r))) errors.Add(theme + ": " + note.text + " leaves its position");
                    }
                    float Offset(string zone, string title, string note) { var at = W14Main.Find(zone); return (Middle(at.Find(note).GetComponent<TextMeshProUGUI>()) - Middle(at.Find(title).GetComponent<TextMeshProUGUI>())) / unit; }
                    float mine = Offset("ControllerShelf", "ControllerShelfTitle", "ShelfCapacity071"), other = Offset(GameApp.DiceZone117, "DiceCounterTitle", "DiceNote117");
                    if (Mathf.Abs(mine - other) > 1.5f) errors.Add(theme + ": the middle of the count is " + mine.ToString("F1") + " units from that of its title, of the note of 买骰子 " + other.ToString("F1"));
                }
            }
        }

        // ---------------------------------------------------------------- the shop's quiet words (C3)
        /// <summary>N1C-3: the note beside the title of every shop zone and the words of the service cards read at 4.5:1 on what is drawn
        /// under them, in the six styles, with the few goods of an early shop and with all of a late one. The table is written to
        /// contrast-shop.txt (N1_NOTES has it).</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_N1C_TheShopsQuietWordsReadInSixStyles()
        {
            var errors = new List<string>(); var readings = new List<Reading117>(); yield return WithShopStyles117(Run);
            foreach (string theme in ScreenThemes24)
                foreach (string label in new[] { "ShelfCapacity071", "ItemsNote117", "ServicesNote117", "HandsNote117", "DiceNote117", "ServiceTag117", "ShortText11", "Name" })
                    if (!readings.Any(r => r.scope.StartsWith(theme + " ", StringComparison.Ordinal) && r.name == label)) errors.Add(theme + ": no " + label + " was measured");
            Finish117("contrast-shop.txt", readings, errors);
            IEnumerator Run()
            {
                foreach (bool full in new[] { false, true })
                {
                    yield return W14Load(W14ShopFixture(full));
                    foreach (string theme in ScreenThemes24)
                    {
                        yield return InStyle117(theme); yield return NoToast117(); Transform Zone(string name) => W14Main.Find(name);
                        var notes = GameApp.GoodsZones117.Select(Zone).SelectMany(z => z.Cast<Transform>()).Where(t => t.gameObject.activeSelf && t.name.EndsWith("Note117", StringComparison.Ordinal)).Append(Zone("ControllerShelf").Find("ShelfCapacity071")).Select(t => t.GetComponent<TextMeshProUGUI>());
                        var plaques = Zone("ShopServices").Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith("Product_", StringComparison.Ordinal)).SelectMany(t => t.GetComponentsInChildren<TextMeshProUGUI>(false)).Where(t => t.name == "Name" || t.name == "ShortText11" || t.name == "ServiceTag117");
                        yield return Measure117(theme + (full ? " full" : " early"), notes.Concat(plaques).ToArray(), readings);
                        yield return StyleShot117(theme + "-words-" + (full ? "full" : "early"));
                    }
                }
            }
        }
    }
}
