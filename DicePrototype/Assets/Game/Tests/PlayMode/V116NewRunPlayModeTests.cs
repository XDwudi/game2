using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.6 work package W7d (docs/specs/v116/briefs/W7D_NEWRUN_NUMBERS_DEBUG.md; acceptance W7D-1, -2, -3, -7; DEV_PLAN
    /// S02, S04, S05): the new-run panel with the starting sets and each set's own ladder, at the window size of the run
    /// (1920x1080 or 1280x720) and in the six styles. Every state on screen is checked against the formal record and the
    /// session (NewRunView116 asks them; these tests ask them again), and every text and control for being seen: drawn, not
    /// cut, every glyph shown, its ink in its box, its box in its cell, the cells apart, at least 13 px and 40 px targets.
    /// Screenshots go to evidence/v117/ui/regress/w7d/ (p1.1.7: not tracked).
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private string W7dShots116 => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v117", "ui", "regress", "w7d"));
        /// <summary>A review picture of the settled screen (no fading dialog, notice or hover: Settle116 asserts it).</summary>
        private IEnumerator ShotW7d116(string name, bool dialog)
        {
            yield return Settle116(true, dialog);
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { string file = Path.Combine(W7dShots116, name + "-" + Screen.width + "x" + Screen.height + ".png"); Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllBytes(file, texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        /// <summary>The formal record file the panel reads, written through the store itself; the app reads it again.</summary>
        private FormalRecordStore WriteRecords116(Action<FormalRecordStore> write)
        {
            var store = new FormalRecordStore(app.FormalRecordLocation111); write?.Invoke(store);
            typeof(GameApp).GetField("formalRecords111", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, null);
            return new FormalRecordStore(app.FormalRecordLocation111);
        }
        private static RunState Won116(string set, string difficulty) => new RunState { runId = "w7d-" + set + difficulty, startingSetId = set, difficultyId = difficulty, phase = "RunWon", highestHandScore = "100" };

        private IEnumerator OpenNewRun116()
        {
            if (HasActive("CloseDialog")) Click("CloseDialog");
            yield return null;
            Click("NewRun"); yield return Art073Settle(.5f);
            Canvas.ForceUpdateCanvases();
        }
        private RectTransform NewRunDialog116 => app.canvas.GetComponentsInChildren<RectTransform>(false).Single(r => r.name == "Dialog" && r.Find("DifficultyRow115") != null);

        /// <summary>A label is seen: drawn, not cut, every glyph shown, inside the window, its ink in its box, at least 13 px.</summary>
        // strict: the ink stays in the box vertically too and nothing overflows it (the new screens); the older screens are
        // held to the rule they were built to: the ink in the box across (Visible116).
        private void SeenLabel116(TextMeshProUGUI label, string what, List<string> errors, bool strict = true)
        {
            if (label == null || !label.isActiveAndEnabled || label.canvasRenderer.cull) { errors.Add(what + " is not drawn"); return; }
            label.ForceMeshUpdate();
            if (label.isTextTruncated || strict && label.isTextOverflowing) errors.Add(what + " is cut off: " + label.text);
            var ink = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c => !char.IsWhiteSpace(c.character)).ToArray();
            if (ink.Length == 0 || !ink.All(c => c.isVisible)) errors.Add(what + " does not draw every glyph: " + label.text);
            var r = label.rectTransform.rect; var b = label.textBounds;
            if (b.min.x < r.xMin - 1.5f || b.max.x > r.xMax + 1.5f || strict && (b.min.y < r.yMin - 1.5f || b.max.y > r.yMax + 1.5f)) errors.Add(what + " ink leaves its box: " + label.text + " (" + b + " in " + r + ")");
            if (!Inside115(ScreenRect115(label.rectTransform), new Rect(0, 0, Screen.width, Screen.height))) errors.Add(what + " leaves the window");
            float px = ink.Length == 0 ? 0 : ink.Min(c => c.pointSize) * label.rectTransform.TransformVector(Vector3.up).magnitude;
            if (px + .01f < 13) errors.Add(what + " is " + px.ToString("F2") + " px, below 13 px: " + label.text);
        }

        /// <summary>
        /// The panel of the chosen set is seen and says what the record and the session say: the seven cells (states, record
        /// lines, dice, traits, costs; a closed set takes no click), the tray holds the set's dice and the faces under them are
        /// the dice's faces, the rules are the session's, the ladder is the set's own (states, final targets, endless records).
        /// </summary>
        private void CheckNewRun116(string scope, string set, List<string> errors)
        {
            var dialog = NewRunDialog116; var area = ScreenRect115(dialog);
            if (!Inside115(area, new Rect(0, 0, Screen.width, Screen.height))) errors.Add(scope + ": the dialog leaves the window " + area);
            var records = new FormalRecordStore(app.FormalRecordLocation111);
            var start = NewRunView116.Preview(app.Config, set);
            // The tray: the set's dice, and nothing of another set.
            // v1.1.7 (A2): eight-sided dice as well, each inside the tray.
            var trayRect = ScreenRect115(FindActive<RectTransform>("DiceTrayFrame"));
            if (app.table.ActiveVisualCount != start.dice.Length) errors.Add(scope + ": the tray draws " + app.table.ActiveVisualCount + " dice, the set has " + start.dice.Length);
            for (int i = 0; i < start.dice.Length; i++)
            {
                var pose = app.table.GetFaceOrientation("$static-preview:new-run-" + i);
                if (pose == null || !pose.gameObject.activeInHierarchy) errors.Add(scope + ": die " + i + " is not in the tray");
                else if (app.table.TryOctahedronScreenBounds117("$static-preview:new-run-" + i, out var low, out var high) && !Inside115(Rect.MinMaxRect(low.x, low.y, high.x, high.y), trayRect, 0)) errors.Add(scope + ": die " + i + " leaves the tray");
                var grid = dialog.Find("NewRunFaces116_" + i);
                if (grid == null || !grid.gameObject.activeInHierarchy) { errors.Add(scope + ": no faces under die " + i); continue; }
                var gridRect = ScreenRect115((RectTransform)grid);
                if (!Inside115(gridRect, area)) errors.Add(scope + ": the faces of die " + i + " leave the dialog");
                if (gridRect.Overlaps(ScreenRect115(FindActive<RectTransform>("DiceTrayFrame")))) errors.Add(scope + ": the faces of die " + i + " cover the tray");
                foreach (var face in start.dice[i].faces)
                {
                    var tile = grid.GetComponentsInChildren<RectTransform>(false).SingleOrDefault(t => t.name == "Face116_" + face.faceId);
                    if (tile == null) { errors.Add(scope + ": die " + i + " has no tile for " + face.faceId); continue; }
                    CheckFlatFace117(tile, face, scope + ": die " + i, errors);
                    var tileRect = ScreenRect115(tile);
                    if (tileRect.width < 12) errors.Add(scope + ": a face tile is " + tileRect.width + " px wide");
                }
            }
            if (start.dice.Length < 8 && dialog.Find("NewRunFaces116_" + start.dice.Length) is Transform extra && extra.gameObject.activeInHierarchy) errors.Add(scope + ": faces of a die the set does not have");
            // v1.1.7 (N1-C): the chosen set's name and line, its trait with the card's one sentence, its cost.
            var picked = app.Config.StartingSet(set); string Left(string name) => FindActive<TextMeshProUGUI>(name).text;
            if (Left("NewRunSetTitle117") != picked.displayName || Left("NewRunSetText117") != picked.shortText) errors.Add(scope + ": the title is " + Left("NewRunSetTitle117") + " / " + Left("NewRunSetText117"));
            if (Left("StartTrait117") != NewRunView116.TraitLine(app.Config, set) || Left("StartCost117") != NewRunView116.CostLine(app.Config, set)) errors.Add(scope + ": the trait and the cost read " + Left("StartTrait117") + " / " + Left("StartCost117"));
            if (HasActive("StartTraitText117") != (start.trait != null) || start.trait != null && Left("StartTraitText117").Replace("\n", "") != CardEffect117(start.trait.definitionId)) errors.Add(scope + ": the trait's sentence is not its card's");
            if (FindActive<TextMeshProUGUI>("StartRules").text != NewRunView116.RulesText(start)) errors.Add(scope + ": the rules are not the set's: " + FindActive<TextMeshProUGUI>("StartRules").text);
            // The seven cells.
            var cells = new List<Rect>();
            foreach (var expected in app.Config.startingSets)
            {
                string id = expected.id; bool open = records.IsStartingSetUnlocked(id);
                var cell = FindActive<RectTransform>("StartingSet_" + id); var cellRect = ScreenRect115(cell); cells.Add(cellRect);
                if (!Inside115(cellRect, area)) errors.Add(scope + ": the cell of " + id + " leaves the dialog");
                string Text(string child) => cell.Find(child)?.GetComponent<TextMeshProUGUI>()?.text;
                if (Text("SetName") != expected.displayName) errors.Add(scope + ": " + id + " name " + Text("SetName"));
                // v1.1.7 (N1-C): its dice by their telling faces, its trait and its cost in place of the one-line text.
                if (Text("SetTrait117") != NewRunView116.TraitLine(app.Config, id)) errors.Add(scope + ": " + id + " trait " + Text("SetTrait117"));
                if ((Text("SetCost117") ?? "").Replace("\n", "") != NewRunView116.CostLine(app.Config, id)) errors.Add(scope + ": " + id + " cost " + Text("SetCost117"));
                CheckCostLines117(cell, scope + ": " + id, errors);
                var telling = NewRunView116.Set(app.Config, records, id, set).faces; var row = cell.Find("SetFaces117") as RectTransform;
                if (telling.Length != expected.dice.Length || row == null || !row.gameObject.activeInHierarchy || !Inside115(ScreenRect115(row), cellRect)) errors.Add(scope + ": " + id + " has no row of its dice");
                else for (int d = 0; d < telling.Length; d++) for (int f = 0; f < telling[d].Length; f++)
                {
                    var tile = row.Find("SetFace117_" + d + "_" + f) as RectTransform;
                    if (tile == null || !tile.gameObject.activeInHierarchy) { errors.Add(scope + ": " + id + " die " + d + " face " + f + " is not drawn"); continue; }
                    CheckFlatFace117(tile, telling[d][f], scope + ": " + id + " die " + d, errors); if (!Inside115(ScreenRect115(tile), ScreenRect115(row))) errors.Add(scope + ": " + id + " die " + d + " leaves the row");
                }
                if (row != null && row.Cast<Transform>().Count(t => t.gameObject.activeInHierarchy && t.name.StartsWith("SetFace117_", StringComparison.Ordinal)) != telling.Sum(t => t.Length)) errors.Add(scope + ": " + id + " shows faces of dice it does not have");
                string state = !open ? NewRunView116.ClosedWord : id == set ? NewRunView116.SelectedMark : NewRunView116.OpenWord;
                if (Text("SetState") != state) errors.Add(scope + ": " + id + " state " + Text("SetState") + ", expected " + state);
                int top = records.HighestUnlockedTier(id), cleared = records.HighestDifficultyClearedIn(id);
                string record = !open ? app.Config.StartingSet("std").displayName + "通关任一档后开放" : cleared > 0
                    ? "最高通关 " + app.Config.difficulties[cleared - 1].displayName + " · 已开到 " + app.Config.difficulties[top - 1].displayName : "已开到 " + app.Config.difficulties[top - 1].displayName;
                if (Text("SetRecord") != record) errors.Add(scope + ": " + id + " record " + Text("SetRecord") + ", expected " + record);
                var button = cell.GetComponent<Button>();
                if (open != (button != null && button.interactable)) errors.Add(scope + ": " + id + " takes a click: " + (button != null));
                if (!open && cell.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget)) errors.Add(scope + ": the closed " + id + " takes a click");
                foreach (var label in cell.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrEmpty(t.text) && t.name != "Label" && t.name != "FaceNumeral117"))
                {
                    SeenLabel116(label, scope + " " + id + "/" + label.name, errors);
                    // The full runs use 1080p and 720p. A 1600x900 window shows the 1080p sizes at 5/6: 14 px letters need 16.8 units there.
                    if (app.canvas.scaleFactor > .99f && label.fontSize < 16.8f) errors.Add(scope + " " + id + "/" + label.name + " is " + label.fontSize + " units, under 14 px at 1600x900");
                    if (row != null && W11bGlyphRects(label).Any(g => W13Overlap(g, ScreenRect115(row)))) errors.Add(scope + " " + id + "/" + label.name + " runs into the dice");
                    if (!Inside115(ScreenRect115(label.rectTransform), cellRect)) errors.Add(scope + " " + id + "/" + label.name + " leaves its cell");
                }
                NoInkOverlap117(cell, scope + " " + id, errors);
                var hit = cellRect; if (hit.width < 40 || hit.height < 40) errors.Add(scope + ": the cell of " + id + " is " + hit.size + " px");
            }
            for (int i = 0; i < cells.Count; i++) for (int j = i + 1; j < cells.Count; j++) if (cells[i].Overlaps(cells[j])) errors.Add(scope + ": cells " + i + " and " + j + " overlap");
            // The ladder of the set.
            var ladder = NewRunView116.Ladder(app.Config, records, set);
            var startRect = ScreenRect115(Button("StartNew").GetComponent<RectTransform>());
            var tiers = new List<Rect>();
            foreach (var t in ladder)
            {
                var card = FindActive<RectTransform>("Difficulty_" + t.id); var cardRect = ScreenRect115(card); tiers.Add(cardRect);
                if (!Inside115(cardRect, area)) errors.Add(scope + ": " + t.id + " leaves the dialog");
                if (cardRect.Overlaps(startRect)) errors.Add(scope + ": " + t.id + " covers the start button");
                if (cells.Any(c => c.Overlaps(cardRect))) errors.Add(scope + ": " + t.id + " covers a set cell");
                bool unlocked = records.IsDifficultyUnlocked(set, t.tier);
                if (t.unlocked != unlocked) errors.Add(scope + ": " + t.id + " unlocked " + t.unlocked);
                if (unlocked != (card.GetComponent<Button>() != null)) errors.Add(scope + ": " + t.id + " button " + (card.GetComponent<Button>() != null));
                string Text(string child) => card.Find(child)?.GetComponent<TextMeshProUGUI>()?.text;
                bool chosen = unlocked && t.id == app.SelectedNewRunDifficulty115;
                if (Text("DifficultyState") != (chosen ? NewRunView116.SelectedMark : t.state)) errors.Add(scope + ": " + t.id + " state " + Text("DifficultyState"));
                int endless = records.EndlessStagesCleared(set, t.id);
                if (Text("DifficultyEndless116") != (endless > 0 ? "无尽最远 打过 " + endless + " 关" : NewRunView116.NoEndless)) errors.Add(scope + ": " + t.id + " endless " + Text("DifficultyEndless116"));
                var d = app.Config.Difficulty(t.id);
                if (Text("DifficultyFinal") != "终关目标 " + PlayerNumberFormat.Exact(d.normalTargets[d.normalTargets.Length - 1])) errors.Add(scope + ": " + t.id + " final " + Text("DifficultyFinal"));
                foreach (var label in card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(x => !string.IsNullOrEmpty(x.text) && x.name != "Label"))
                {
                    SeenLabel116(label, scope + " " + t.id + "/" + label.name, errors);
                    if (!Inside115(ScreenRect115(label.rectTransform), cardRect)) errors.Add(scope + " " + t.id + "/" + label.name + " leaves its card");
                }
            }
            for (int i = 0; i < tiers.Count; i++) for (int j = i + 1; j < tiers.Count; j++) if (tiers[i].Overlaps(tiers[j])) errors.Add(scope + ": tiers " + i + " and " + j + " overlap");
            if (!FindActive<TextMeshProUGUI>("DifficultyLabel").text.Contains(app.Config.StartingSet(set).displayName)) errors.Add(scope + ": the ladder does not name the set");
            // Everything else on the dialog is seen too, and every control is a 40 px target. No label's ink is in another's.
            NoInkOverlap117(dialog, scope, errors);
            foreach (var label in dialog.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrEmpty(t.text) && t.color.a > .05f && t.name != "FaceNumeral117" && t.GetComponentInParent<TMP_InputField>() == null))
                if (label.GetComponentInParent<ScrollRect>() == null) SeenLabel116(label, scope + " " + label.name, errors);
            foreach (var control in dialog.GetComponentsInChildren<Selectable>(false).Where(s => s.IsInteractable()))
            {
                var r = ScreenRect115((RectTransform)control.transform);
                if (r.width < 39.99f || r.height < 39.99f) errors.Add(scope + ": control " + control.name + " is " + r.size + " px");
            }
        }

        /// <summary>v1.1.7 (N1B B1): the cost of a cell takes two lines at most, broken at its semicolon when it has one, and its
        /// letters end at least 8 units above those of the record line.</summary>
        private void CheckCostLines117(RectTransform cell, string what, List<string> errors)
        {
            var cost = cell.Find("SetCost117").GetComponent<TextMeshProUGUI>(); cost.ForceMeshUpdate(); int lines = cost.textInfo.lineCount;
            if (lines > 2) errors.Add(what + " cost takes " + lines + " lines: " + cost.text.Replace("\n", " / "));
            if (lines > 1 && cost.text.Contains("；") && !cost.text.Contains("；\n")) errors.Add(what + " cost is not broken at its semicolon: " + cost.text.Replace("\n", " / "));
            float gap = (W11bGlyphRects(cost).Min(g => g.yMin) - W11bGlyphRects(cell.Find("SetRecord").GetComponent<TextMeshProUGUI>()).Max(g => g.yMax)) / app.canvas.scaleFactor;
            if (gap < 8) errors.Add(what + " cost ends " + gap.ToString("F1") + " units above the record line");
        }

        /// <summary>A face drawn flat: the pips of a six-sided die in the face's colour, or the numeral of an eight-sided one.</summary>
        private void CheckFlatFace117(RectTransform tile, FaceState face, string what, List<string> errors)
        {
            if (app.Config.KindOfFace(face.faceId).id == GameConfig.EightSidedKindId)
            {
                var numeral = tile.GetComponentsInChildren<TextMeshProUGUI>(false).SingleOrDefault(t => t.name == "FaceNumeral117");
                if (numeral == null || numeral.text != face.permanentPip.ToString()) { errors.Add(what + " " + face.faceId + " shows " + numeral?.text + ", the face has " + face.permanentPip); return; }
                if (numeral.fontSize * numeral.rectTransform.lossyScale.y < 13 - .01f) errors.Add(what + " " + face.faceId + " has a numeral of " + numeral.fontSize * numeral.rectTransform.lossyScale.y + " px");
                if (!W11bGlyphRects(numeral).All(g => Inside115(g, ScreenRect115(tile)))) errors.Add(what + " " + face.faceId + " numeral leaves its face"); return;
            }
            var pips = tile.GetComponentsInChildren<Image>(false).Where(p => p.name.StartsWith("Pip", StringComparison.Ordinal)).ToArray();
            if (pips.Length != face.permanentPip) errors.Add(what + " " + face.faceId + " shows " + pips.Length + " pips, the face has " + face.permanentPip);
            Color colour = face.baseColor == "red" ? UiKit.Red : UiKit.Blue;
            if (pips.Any(p => p.color != colour)) errors.Add(what + " " + face.faceId + " pips are not " + face.baseColor);
            // N1C: every pattern of pips lies round the middle of its face, the diamonds of the colour assist too.
            var middle = pips.Select(p => ScreenRect115(p.rectTransform).center).Aggregate(Vector2.zero, (sum, at) => sum + at) / Mathf.Max(1, pips.Length) - ScreenRect115(tile).center;
            if (middle.magnitude > .6f) errors.Add(what + " " + face.faceId + " pips stand " + middle + " px off the middle of the face");
            // N1C (C1): the edge is the tile's own, gold and 3 units wide on a gold face, a thin darker line on another; no drawn ring.
            var paper = tile.Find("FacePaper117") as RectTransform; var edge = tile.GetComponent<Image>(); float wide = face.isGold ? 3 : UiKit.Hairline115;
            if (paper == null || !paper.gameObject.activeInHierarchy || edge == null || !edge.isActiveAndEnabled) { errors.Add(what + " " + face.faceId + " has no edge"); return; }
            if (edge.sprite != null || paper.GetComponent<Image>().sprite != null || paper.GetComponent<Image>().color != UiKit.Paper) errors.Add(what + " " + face.faceId + " is not a plain paper square");
            var left = paper.anchoredPosition; var right = tile.rect.size - paper.rect.size - new Vector2(left.x, -left.y);
            if (new[] { left.x, -left.y, right.x, right.y }.Any(d => Mathf.Abs(d - wide) > .01f)) errors.Add(what + " " + face.faceId + " edge is " + left + " " + right + ", not " + wide);
            if (face.isGold != (((Vector4)(edge.color - UiKit.Gold)).magnitude < .01f)) errors.Add(what + " " + face.faceId + " gold edge " + !face.isGold);
            if (!face.isGold && (edge.color.a < .5f || GameApp.Luminance11(edge.color) >= GameApp.Luminance11(UiKit.Paper))) errors.Add(what + " " + face.faceId + " edge does not show: " + edge.color);
            if (tile.GetComponentsInChildren<Transform>(false).Any(t => t.name == "GoldRim14")) errors.Add(what + " " + face.faceId + " has the drawn ring");
        }
        /// <summary>No glyph of one label lies in the glyphs of another among the labels directly under a parent.</summary>
        private void NoInkOverlap117(Transform parent, string scope, List<string> errors)
        {
            var labels = parent.Cast<Transform>().Where(t => t.gameObject.activeInHierarchy).Select(t => t.GetComponent<TextMeshProUGUI>()).Where(t => t != null && t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text)).Select(t => (t, ink: W11bGlyphRects(t))).ToArray();
            for (int i = 0; i < labels.Length; i++) for (int j = i + 1; j < labels.Length; j++)
                if (labels[i].ink.Any(a => labels[j].ink.Any(b => W13Overlap(a, b)))) errors.Add(scope + ": " + labels[i].t.name + " and " + labels[j].t.name + " overlap");
        }

        // ---- W7D-1, W7D-3, W7D-7 ---------------------------------------------------------------------------------------
        /// <summary>
        /// W7D-1, W7D-3 (S02, S05): a new player sees the seven sets, only the standard one open and the others saying how they
        /// open; after a standard first-tier win (written to the record) every set opens and each climbs its own ladder (the
        /// red set cleared to the second tier, an endless record at its first). Choosing a set shows its dice, their faces,
        /// its rules and its ladder; a tier not open in the set falls back to the first. Default style, then the CP1 pictures.
        /// </summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7D_1_TheNewRunPanelShowsEverySetItsDiceAndItsOwnLadder()
        {
            AssertWindow116();
            var errors = new List<string>();
            yield return OpenNewRun116();
            CheckNewRun116("new player", "std", errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            yield return ShotW7d116("newrun-locked", true);

            WriteRecords116(s => { s.NoteRun(Won116("std", "D1")); s.NoteRun(Won116("red", "D1")); s.NoteRun(Won116("red", "D2")); s.RaiseEndless("red", "D1", 7); s.RaiseEndless("std", "D1", 3); });
            yield return OpenNewRun116();
            CheckNewRun116("std after a first-tier win", "std", errors);
            Click("Difficulty_D2"); yield return null;
            Assert.That(app.SelectedNewRunDifficulty115, Is.EqualTo("D2"));
            foreach (var set in app.Config.startingSets.Select(s => s.id).Where(id => id != "std"))
            {
                Click("StartingSet_" + set); yield return Art073Settle(.3f);
                Assert.That(app.SelectedNewRunSet116, Is.EqualTo(set));
                // Red (first) has its second tier open, so the chosen tier stays; the others fall back to their first.
                Assert.That(app.SelectedNewRunDifficulty115, Is.EqualTo(set == "red" ? "D2" : "D1"), set);
                CheckNewRun116(set, set, errors);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            Click("StartingSet_red"); yield return Art073Settle(.3f);
            Click("Difficulty_D3"); yield return null;
            Assert.That(app.SelectedNewRunDifficulty115, Is.EqualTo("D3"), "red has cleared its second tier");
            yield return ShotW7d116("newrun-sets", true);
            Click("StartingSet_ladder"); yield return Art073Settle(.3f);
            yield return ShotW7d116("newrun-ladder-set", true);
        }

        /// <summary>W7D-1 in the six styles: the panel of a red run (all open) and of a new player (closed sets) is seen.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_W7D_1_SixStylesShowTheNewRunPanel()
        {
            AssertWindow116();
            var errors = new List<string>(); string old = app.ThemeId11;
            try
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme); yield return null;
                    foreach (string file in new[] { app.FormalRecordLocation111, app.FormalRecordLocation111 + ".backup" }) if (File.Exists(file)) File.Delete(file);
                    WriteRecords116(null);
                    yield return OpenNewRun116();
                    CheckNewRun116(theme + " new player", "std", errors);
                    WriteRecords116(s => { s.NoteRun(Won116("std", "D2")); s.NoteRun(Won116("gold", "D1")); s.RaiseEndless("gold", "D1", 12); });
                    yield return OpenNewRun116();
                    foreach (string id in new[] { "red", "pairs", "ladder", "oct", "std" })
                    {
                        Click("StartingSet_" + id); yield return Art073Settle(.3f);
                        Assert.That(app.SelectedNewRunSet116, Is.EqualTo(id), theme);
                        CheckNewRun116(theme + " " + id, id, errors);
                    }
                    Click("Difficulty_D3"); yield return null;
                    Assert.That(app.SelectedNewRunDifficulty115, Is.EqualTo("D3"), theme);
                    Click("StartingSet_gold"); yield return Art073Settle(.3f);
                    Assert.That(app.SelectedNewRunDifficulty115, Is.EqualTo("D1"), theme + ": D3 is locked on gold");
                    CheckNewRun116(theme + " gold", "gold", errors);
                    Click("StartingSet_elite"); yield return Art073Settle(.3f);
                    CheckNewRun116(theme + " elite", "elite", errors);
                    yield return ShotW7d116("styles/newrun-" + theme, true);
                    Click("CloseDialog"); yield return null;
                }
            }
            finally { app.ApplyTheme11(old); }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // ---- W7D-2 -----------------------------------------------------------------------------------------------------
        /// <summary>
        /// W7D-2 (S04): the new-run command carries the chosen set and the run is that set's (its dice, start card, slots); the
        /// set is remembered for the next panel; practice from the handbook stays a standard run although another set is
        /// remembered, and does not change what is remembered.
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7D_2_TheNewRunCarriesTheChosenSetAndPracticeStaysStandard()
        {
            WriteRecords116(s => s.NoteRun(Won116("std", "D1")));
            yield return OpenNewRun116();
            Click("StartingSet_gold"); yield return null;
            SeedField117().text = "11607";
            Click("StartNew"); yield return WaitForIdle();
            var s = app.Session.State; var gold = app.Config.StartingSet("gold");
            Assert.That((s.startingSetId, s.difficultyId, s.seed, s.isDebug), Is.EqualTo(("gold", "D1", 11607u, false)));
            var newRun = s.processedReceipts.First(r => r.command.kind == CommandKind.NewRun);
            Assert.That(newRun.command.startingSetId, Is.EqualTo("gold"), "the new-run command carries the set");
            Assert.That(s.dice.Count, Is.EqualTo(gold.dice.Length)); Assert.That(s.dice.All(d => d.faces.Count(f => f.isGold) == 1), Is.True, "every die has its gold 6");
            Assert.That(s.controllers, Is.Empty, "no set of p1.1.7 gives a card"); Assert.That(s.trait?.definitionId, Is.EqualTo(gold.traitControllerId), "it brings its trait");
            Assert.That(s.controllerSlots, Is.EqualTo(gold.initialControllerSlots));
            Assert.That(PlayerPrefs.GetString(GameApp.StartingSetPref116), Is.EqualTo("gold"));
            Assert.That(app.DefaultNewRunSet116, Is.EqualTo("gold"));
            // The stage screen reads the run's budget (the guide's first step and the handbook's slots row are this run's).
            Click("Pause"); yield return null; Click("MainMenu"); yield return Art073Settle(.3f);
            yield return OpenNewRun116();
            Assert.That(FindActive<RectTransform>("StartingSet_gold").Find("SetState").GetComponent<TextMeshProUGUI>().text, Is.EqualTo(NewRunView116.SelectedMark), "the next panel preselects the remembered set");
            Click("CloseDialog"); yield return null;
            // Practice from the handbook: the standard set, whatever is remembered.
            Click("MenuHandbook"); yield return null; Click("Tutorial"); yield return WaitForIdle();
            var practice = app.Session.State; var std = app.Config.StartingSet("std");
            Assert.That((practice.startingSetId, practice.isDebug), Is.EqualTo(("std", true)));
            // (Practice then fixes the faces of its five dice for the guide; the set decides their number, the card row and the budgets.)
            Assert.That(practice.dice.Count, Is.EqualTo(std.dice.Length));
            Assert.That(practice.controllers, Is.Empty, "no start card");
            Assert.That((practice.controllerSlots, app.Session.InitialRolls), Is.EqualTo((std.initialControllerSlots, app.Config.totalRollsPerHand + std.rollsPerHandDelta)));
            Assert.That(practice.colorLevels.All(l => l.level == 0), Is.True, "no colour level from a set");
            Assert.That(PlayerPrefs.GetString(GameApp.StartingSetPref116), Is.EqualTo("gold"), "practice does not change the remembered set");
        }

        // ---- W7D-3 -----------------------------------------------------------------------------------------------------
        /// <summary>
        /// W7D-3 (S05, M2_NOTES 6): the menu's "最高通关" is the saved run's set (or the remembered one); a formal clear noted
        /// through the app compares within the run's own set and the result page says what opened in that set (and that the
        /// other sets opened after the standard set's first clear).
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7D_3_TheMenuAndTheUnlockNoticeFollowTheRunsSet()
        {
            string first = app.Config.difficulties[0].displayName, second = app.Config.difficulties[1].displayName, red = app.Config.StartingSet("red").displayName;
            // The standard set's first clear, noted through the app as the result page's run: the other sets open with it.
            var stdWin = Won116("std", "D1"); stdWin.runId = "w7d-std";
            app.Refresh(); yield return null;
            W11Invoke("NoteFormalRecord111", stdWin);
            Assert.That(W11Call<string>("UnlockNotice115", stdWin), Is.EqualTo(" · 已解锁 " + second + " · 其余骰组已开放"));
            // V1.1.8 (D5): the line says what there is, so before the redraw there is none, and without a highest hand it is the tier alone.
            app.Refresh(); yield return null;
            Assert.That(FindActive<TextMeshProUGUI>("MenuRecord111").text, Does.EndWith("最高通关 " + first));
            // A red first-tier win: compared with red's own record (0), not the standard set's (1).
            var redWin = Won116("red", "D1"); redWin.runId = "w7d-red";
            W11Invoke("NoteFormalRecord111", redWin);
            Assert.That(W11Call<string>("UnlockNotice115", redWin), Is.EqualTo(" · 已解锁 " + red + " " + second));
            Assert.That(app.DifficultyUnlocked116("red", "D2"), Is.True); Assert.That(app.DifficultyUnlocked116("pairs", "D2"), Is.False);
            Assert.That(app.HighestDifficultyCleared115, Is.EqualTo(1), "the standard set's record is unchanged");
            // The menu reads the remembered set without a saved run.
            PlayerPrefs.SetString(GameApp.StartingSetPref116, "red"); app.Refresh(); yield return null;
            var line = FindActive<TextMeshProUGUI>("MenuRecord111");
            Assert.That(line.text, Does.EndWith("最高通关 " + first + "（" + red + "）")); VisibleText115(line, "menu record");
            PlayerPrefs.SetString(GameApp.StartingSetPref116, "pairs"); app.Refresh(); yield return null;
            Assert.That(HasActive("MenuRecord111") ? FindActive<TextMeshProUGUI>("MenuRecord111").text : "", Does.Not.Contain("最高通关"), "pairs has cleared nothing");
            // A saved red run: the menu reads its set.
            PlayerPrefs.SetString(GameApp.StartingSetPref116, "std");
            yield return OpenNewRun116(); Click("StartingSet_red"); SeedField117().text = "11608"; Click("StartNew"); yield return WaitForIdle();
            Click("Pause"); yield return null; Click("MainMenu"); yield return Art073Settle(.3f);
            Assert.That(app.Session.State.startingSetId, Is.EqualTo("red"));
            Assert.That(FindActive<TextMeshProUGUI>("MenuRecord111").text, Does.EndWith("最高通关 " + first + "（" + red + "）"));
        }
        private T W11Call<T>(string method, params object[] args)
            => (T)typeof(GameApp).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(app, args);
    }
}
