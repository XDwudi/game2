using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UObj = UnityEngine.Object;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.5 independent review round 6 (evidence/v115/review/round6-6baca956.md):
    /// - F17: in a 1280x720 window the small pip tiles of the hand examples (the 牌型精研 loot, 指定升级) lost their bottom or
    ///   right edge: a one-design-pixel edge is two thirds of a screen pixel there. Checked on the rendered frame, with the
    ///   other one-unit hairlines the adversarial pass found (checked to be a pixel thick at least).
    /// - F18: the result page of a won run kept the last stage's ✓ badge, and a Continue sent while the boss receipt was still
    ///   revealing (the release replay did) left that receipt's continue button on the result page.
    /// Run at 1920x1080 and 1280x720; the result pages are saved to artifacts/cache/v115/review-captures/&lt;width&gt;x&lt;height&gt;/.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static float Luma115(Color c) => .2126f * c.r + .7152f * c.g + .0722f * c.b;

        /// <summary>
        /// Every plain pip tile on screen (a body with no sprite under its "ExampleFace") draws each of its four edges as at least
        /// one whole row or column of pixels in the edge's colour, read from the frame actually rendered.
        /// </summary>
        private IEnumerator CheckPipTileEdges115(string where, List<string> failures, Transform within = null, bool required = true)
        {
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            // Within an open dialog only: the page under it is covered.
            var tiles = (within ?? app.canvas.transform).GetComponentsInChildren<RectTransform>(false)
                .Where(r => r.gameObject.activeInHierarchy && r.Find("ExampleFace") is RectTransform && r.GetComponent<Image>() != null && r.GetComponent<Image>().sprite == null)
                .ToArray();
            if (tiles.Length == 0) { if (required) failures.Add(where + ": no small pip tile is shown"); yield break; }
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Assert.That((shot.width, shot.height), Is.EqualTo((Screen.width, Screen.height)));
                foreach (var tile in tiles)
                {
                    var face = (RectTransform)tile.Find("ExampleFace");
                    Rect outer = V06ScreenRect(tile), inner = V06ScreenRect(face);
                    if (outer.xMin < 0 || outer.yMin < 0 || outer.xMax > shot.width || outer.yMax > shot.height) continue;
                    float edgeLuma = Luma115(tile.GetComponent<Image>().color), faceLuma = Luma115(face.GetComponent<Image>().color);
                    bool Edge(int x, int y)
                    {
                        float l = Luma115(shot.GetPixel(x, y));
                        return Mathf.Abs(l - edgeLuma) < Mathf.Abs(l - faceLuma);
                    }
                    // Pixel rows or columns whose centres fall inside the strip [from, to); a centre exactly on either side (a
                    // tile placed on a half pixel) goes to whichever side the rasterizer picks, so both are candidates.
                    int[] Span(float from, float to)
                    {
                        var lines = new List<int>();
                        for (int p = Mathf.CeilToInt(from - .5f - .01f); p + .5f < to + .01f; p++) lines.Add(p);
                        return lines.ToArray();
                    }
                    int[] columns = Span(inner.xMin, inner.xMax), rows = Span(inner.yMin, inner.yMax);
                    string at = where + " " + tile.name + " " + outer;
                    foreach (var (side, lines, along, horizontal) in new[]{
                        ("bottom", Span(outer.yMin, inner.yMin), columns, true), ("top", Span(inner.yMax, outer.yMax), columns, true),
                        ("left", Span(outer.xMin, inner.xMin), rows, false), ("right", Span(inner.xMax, outer.xMax), rows, false)})
                    {
                        if (lines.Length == 0) { failures.Add(at + ": the " + side + " edge covers no pixel"); continue; }
                        bool drawn = lines.Any(line => along.Count(p => horizontal ? Edge(p, line) : Edge(line, p)) >= .8f * along.Length);
                        if (!drawn)
                            failures.Add(at + ": the " + side + " edge is not drawn (edge " + edgeLuma.ToString("F2") + ", face " + faceLuma.ToString("F2") + ", alpha "
                                + tile.GetComponent<Image>().canvasRenderer.GetInheritedAlpha().ToString("F2") + "; line " + lines[0] + ": "
                                + string.Join(" ", along.Select(p => Luma115(horizontal ? shot.GetPixel(p, lines[0]) : shot.GetPixel(lines[0], p)).ToString("F2"))) + ")");
                    }
                }
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Capture115Folder, "f17-" + where + ".png"), shot.EncodeToPNG());
            }
            finally { UObj.Destroy(shot); }
        }

        /// <summary>
        /// The hairlines of the pages on screen (the ones round 6's adversarial pass found at one design unit) are at least one
        /// screen pixel thick, so each covers a pixel; <paramref name="required"/> must be among them. Only lines with colour count
        /// (a flat button's underline is clear).
        /// </summary>
        private void HairlinesDrawn115(string where, List<string> failures, params string[] required)
        {
            Canvas.ForceUpdateCanvases();
            bool Hairline(RectTransform r) => r.name == "Lip" || r.name == "StartRulesRule" || r.name == "ReceiptHeadingRule" || r.name == "LootRule"
                || r.name.StartsWith("Rule09Divider", StringComparison.Ordinal) || r.name == "Divider" || r.parent != null && r.parent.name == "InnerSeal";
            var lines = app.canvas.GetComponentsInChildren<RectTransform>(false)
                .Where(r => r.gameObject.activeInHierarchy && Hairline(r) && r.GetComponent<Image>() is Image image && image.color.a > 0).ToArray();
            foreach (string name in required)
                if (!lines.Any(l => l.name == name || l.parent != null && l.parent.name == name)) failures.Add(where + ": no " + name + " is shown");
            foreach (var line in lines)
            {
                var box = V06ScreenRect(line);
                if (Mathf.Min(box.width, box.height) < .99f) failures.Add(where + " " + (line.parent != null ? line.parent.name + "/" : "") + line.name + " " + box + ": thinner than a pixel");
            }
        }

        /// <summary>
        /// Review round 7 (F17 left "未完成": no frozen pixels of the handbook's dividers): every visible line whose name starts
        /// with <paramref name="prefix"/> (inside the screen and inside its scroll view) is drawn in the frame actually rendered:
        /// on a pixel row it covers, at least 80% of its columns are nearer the line's colour than the page a few pixels away.
        /// At least one such line must be visible. Only lines whose parent's name starts with <paramref name="parentPrefix"/> count,
        /// when it is given (a "Divider" of the page under the dialog is not the handbook's). The frame is saved as f17-&lt;where&gt;.png.
        /// </summary>
        private IEnumerator CheckLinePixels115(string where, List<string> failures, string prefix, string parentPrefix = null)
        {
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Assert.That((shot.width, shot.height), Is.EqualTo((Screen.width, Screen.height)));
                bool Visible(RectTransform line, Rect box)
                {
                    if (box.xMin < 0 || box.yMin < 3 || box.xMax > shot.width || box.yMax > shot.height - 3) return false;
                    var scroll = line.GetComponentInParent<ScrollRect>();
                    if (scroll == null) return true;
                    Rect view = V06ScreenRect(scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform);
                    return box.xMin >= view.xMin && box.xMax <= view.xMax && box.yMin >= view.yMin && box.yMax <= view.yMax;
                }
                int[] Span(float from, float to)
                {
                    var lines = new List<int>();
                    for (int p = Mathf.CeilToInt(from - .5f - .01f); p + .5f < to + .01f; p++) lines.Add(p);
                    return lines.ToArray();
                }
                int seen = 0;
                foreach (var line in app.canvas.GetComponentsInChildren<RectTransform>(false)
                    .Where(r => r.gameObject.activeInHierarchy && r.name.StartsWith(prefix, StringComparison.Ordinal) && r.GetComponent<Image>() is Image image && image.color.a > 0
                        && (parentPrefix == null || r.parent != null && r.parent.name.StartsWith(parentPrefix, StringComparison.Ordinal))))
                {
                    Rect box = V06ScreenRect(line);
                    if (!Visible(line, box)) continue;
                    seen++;
                    float lineLuma = Luma115(line.GetComponent<Image>().color);
                    int[] columns = Span(box.xMin + 2, box.xMax - 2), rows = Span(box.yMin, box.yMax);
                    string at = where + " " + line.name + " " + box;
                    if (rows.Length == 0 || columns.Length == 0) { failures.Add(at + ": covers no pixel"); continue; }
                    // The page beside the line: of the pixels three rows above and below, the one less like the line.
                    bool Drawn(int x, int y)
                    {
                        float here = Mathf.Abs(Luma115(shot.GetPixel(x, y)) - lineLuma);
                        float page = Mathf.Max(Mathf.Abs(Luma115(shot.GetPixel(x, y + 3)) - lineLuma), Mathf.Abs(Luma115(shot.GetPixel(x, y - 3)) - lineLuma));
                        return here + .02f < page;
                    }
                    if (!rows.Any(y => columns.Count(x => Drawn(x, y)) >= .8f * columns.Length))
                        failures.Add(at + ": not drawn (line luma " + lineLuma.ToString("F2") + "; row " + rows[0] + " at the middle "
                            + Luma115(shot.GetPixel(columns[columns.Length / 2], rows[0])).ToString("F2") + ")");
                }
                if (seen == 0) failures.Add(where + ": no " + prefix + " line is visible");
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Capture115Folder, "f17-" + where + ".png"), shot.EncodeToPNG());
            }
            finally { UObj.Destroy(shot); }
        }

        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V115_F17_EverySmallPipTileDrawsItsFourEdges()
        {
            var failures = new List<string>();
            Click("NewRun"); yield return Art073Settle(.2f);
            HairlinesDrawn115("new-run dialog", failures, "StartRulesRule", "Lip");
            Click("CloseDialog"); yield return Art073Settle(.2f);
            // V1.1.8 (DEEP_PAGES 3): the handbook has no dividers any more; the line left is the ground of the red group's columns,
            // and its small tiles are the examples of the hands.
            Click("MenuHandbook"); yield return Art073Settle(.3f);
            yield return CheckPipTileEdges115("handbook-hands", failures, FindActive<RectTransform>("HandbookScroll"));
            Click("HandbookColors"); yield return Art073Settle(.3f);
            yield return CheckLinePixels115("handbook-colors", failures, "RedGround118");
            Click("CloseDialog"); yield return Art073Settle(.2f);
            StartRun("115601");
            // The 牌型精研 loot with scatter, 全蓝 and pair (round 6 saw the scatter and pair edges missing at 720p).
            var loot = LootShop24("L3");
            var group = GroupOffers24(loot);
            var wanted = new[]{"scatter", "all_blue", "pair"};
            for (int i = 0; i < 3; i++)
            {
                group[i].contentId = wanted[i];
                group[i].basePrice = app.Config.colorDefinitions.Any(c => c.id == wanted[i]) ? app.Config.Color(wanted[i]).baseUpgradePrice : app.Config.Hand(wanted[i]).baseUpgradePrice;
            }
            yield return W14Load(loot);
            // At 1920x1080 the loot's examples are large enough to be shaped dice, so plain tiles may be absent there.
            yield return CheckPipTileEdges115("loot", failures, required: false);
            HairlinesDrawn115("loot", failures);
            // 指定升级 lists every hand with its example.
            yield return W14Load(ShopBoundaryFixture());
            Click("Study"); yield return Art073Settle(.3f);
            // V1.1.8 (DEEP_PAGES 1): the examples of this page are all drawn as shaped dice; a plain tile is checked where there is one.
            yield return CheckPipTileEdges115("study", failures, FindActive<RectTransform>("StudyList"), required: false);
            HairlinesDrawn115("study", failures, "Lip");
            Click("CloseDialog"); yield return Art073Settle(.2f);
            Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(40)));
        }

        /// <summary>Starts a debug copy of a run at the given stage, whose one submission clears it.</summary>
        private void OneSubmissionWin115(int stageIndex)
        {
            StartRun("115602");
            var scene = InformationScene07(Art07FixtureKind.MaximumTable); scene.stageIndex = stageIndex; scene.target = "1"; scene.remainingSubmissions = 1;
            ApplyInformationScene07(scene);
            Assert.That(app.Session.State.stage.stageIndex, Is.EqualTo(stageIndex));
        }
        /// <summary>Something by this name is drawn: active, and a graphic in it with colour whose alpha, after every canvas group above it, is above zero.</summary>
        private bool Showing115(string name)
        {
            Canvas.ForceUpdateCanvases();
            return app.canvas.GetComponentsInChildren<RectTransform>(true).Where(r => r.name == name && r.gameObject.activeInHierarchy)
                .Any(r => r.GetComponentsInChildren<Graphic>(false).Any(g => g.enabled && g.color.a > 0 && !g.canvasRenderer.cull && g.canvasRenderer.GetInheritedAlpha() > 0));
        }
        /// <summary>Waits until the page's own entrance is over, as a player looking at it would.</summary>
        private IEnumerator PageSettled115()
        {
            float deadline = Time.realtimeSinceStartup + 10;
            while (Time.realtimeSinceStartup < deadline && (app.IsBusy || app.canvas.GetComponentsInChildren<Art07ScreenReveal>(false).Any(r => r.IsPlaying))) yield return null;
            Assert.That(app.canvas.GetComponentsInChildren<Art07ScreenReveal>(false).Any(r => r.IsPlaying), Is.False, "the page settles");
            yield return new WaitForSecondsRealtime(.3f);
        }
        private void NothingOfTheReceipt115(string what, string phase)
        {
            Assert.That(app.Session.State.phase, Is.EqualTo(phase), what);
            var left = new[]{"SettlementContinue", "SkipSettlementReveal07", "PersistentBadge", "FullStamp", "QualifiedSavedBadge07"}.Where(Showing115).ToList();
            if (app.canvas.GetComponentsInChildren<RectTransform>(false).Any(r => r.name.StartsWith("SettlementCoin", StringComparison.Ordinal) && r.gameObject.activeInHierarchy))
                left.Add("a coin of the receipt");
            Assert.That(left, Is.Empty, what + ": the " + phase + " page still shows " + string.Join(", ", left));
        }
        /// <summary>Submits the one winning hand and lets the scoring play out until the stage receipt begins revealing.</summary>
        private IEnumerator SubmitUntilTheReceipt115()
        {
            Click("Submit");
            float deadline = Time.realtimeSinceStartup + 30;
            while (!app.SettlementRevealPlaying07 && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(app.Session.State.phase, Is.EqualTo("StageSettlement"));
            Assert.That(app.SettlementRevealPlaying07, Is.True, "the stage receipt is revealing");
        }

        // F18, the player's way: the hand plays out, the final boss receipt reveals in full, the player presses its continue
        // button, and the result page has no badge of the last stage. Replaying the last hand from the result page (上一手明细,
        // 重播动画) still shows the stage's stamp during the replay, and the result page is clean again after it.
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V115_F18_TheResultOfAWonRunShowsNoBadgeOfTheLastStage()
        {
            OneSubmissionWin115(23);
            yield return SubmitUntilTheReceipt115();
            float deadline = Time.realtimeSinceStartup + 10;
            while ((app.IsBusy || app.SettlementRevealPlaying07) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That((app.Session.State.stage.qualified, app.IsBusy, app.SettlementRevealPlaying07), Is.EqualTo((true, false, false)));
            Assert.That(Showing115("PersistentBadge"), Is.True, "the stage's badge shows on its receipt (what the result page must not keep)");
            var failures = new List<string>();
            HairlinesDrawn115("boss receipt", failures, "ReceiptHeadingRule");
            Click("SettlementContinue"); yield return null;
            Assert.That(Showing115("PersistentBadge"), Is.False, "not even for the result page's first frame");
            yield return PageSettled115();
            NothingOfTheReceipt115("a won run", "RunWon");
            HairlinesDrawn115("result page", failures, "InnerSeal");
            Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(40)));
            yield return Shot115("f18-run-won-default", false);
            Assert.That(app.ReplayLastPresentation07(), Is.True, "the last hand replays from the result page");
            bool stamped = false;
            deadline = Time.realtimeSinceStartup + 15;
            while (app.PresentationPlaying07 && Time.realtimeSinceStartup < deadline) { stamped |= Showing115("FullStamp") || Showing115("PersistentBadge"); yield return null; }
            Assert.That(stamped, Is.True, "the replayed winning hand shows the stage's stamp");
            Assert.That(app.PresentationPlaying07, Is.False);
            yield return PageSettled115();
            NothingOfTheReceipt115("after the replay", "RunWon");
        }

        // F18, the replay's way: Continue sent while the boss receipt is still revealing. The receipt's time ran out on the result
        // page and switched its continue button back on there.
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V115_F18_AContinueDuringTheBossReceiptLeavesNothingOfItOnTheResult()
        {
            OneSubmissionWin115(23);
            yield return SubmitUntilTheReceipt115();
            var result = app.Send(new SessionCommand{kind = CommandKind.Continue});
            Assert.That(result.accepted, Is.True, result.error);
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(app.SettlementRevealPlaying07, Is.False, "the receipt's reveal has ended");
            yield return PageSettled115();
            NothingOfTheReceipt115("Continue during the receipt", "RunWon");
            yield return Shot115("f18-continue-during-receipt-default", false);
        }

        // Found by the coordinator's adversarial pass of round 6 (older than V1.1.5): pause -> main menu hid the stamp of a
        // qualified stage, and after continuing the run that stage showed no check at all. Now the saved check stands in.
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V115_F18_AStageQualifiedBeforeTheMainMenuKeepsItsCheck()
        {
            // A formal run (the main menu continues the formal save, not a debug copy), every face a blue 6, so one submission
            // qualifies the first stage with submissions to spare; the stamp plays as it would for a player.
            var fixture = NewBoundaryFixture("v115-menu-check"); fixture.isDebug = false; fixture.debugWorkspace = false;
            foreach (var die in fixture.dice) foreach (var face in die.faces) { face.permanentPip = 6; face.baseColor = "blue"; }
            new AtomicSaveStore(app.SaveLocation, app.Config, SaveSlotPolicy.Normal).Save(fixture);
            yield return LoadBootstrap(); Click("ContinueRun"); Click("StartStage"); Click("Roll"); app.SkipVisual();
            foreach (var die in app.Session.State.dice) ClickDie(die.dieId);
            Click("Confirm"); app.SkipVisual();
            Click("Submit");
            float deadline = Time.realtimeSinceStartup + 30;
            while ((app.IsBusy || app.QualifiedStampPlaying07) && Time.realtimeSinceStartup < deadline) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(app.Session.State.stage.qualified, Is.True, "qualified"); Assert.That(new[]{"HandReady", "Selecting"}, Does.Contain(app.Session.State.phase), "the stage goes on after qualifying");
            Assert.That(app.QualifiedStampBegins07, Is.Positive, "the stamp played");
            bool Check() => Showing115("PersistentBadge") || Showing115("QualifiedSavedBadge07");
            Assert.That(Check(), Is.True, "the check shows once qualified");
            Click("Pause"); Click("MainMenu"); yield return null;
            Click("ContinueRun"); yield return Art073Settle(.3f);
            Assert.That(app.Session.State.stage.qualified, Is.True, "still qualified"); Assert.That(new[]{"HandReady", "Selecting"}, Does.Contain(app.Session.State.phase), "back in the stage");
            Assert.That(Check(), Is.True, "the check still shows after the main menu and continuing");
            Assert.That(Showing115("PersistentBadge") && Showing115("QualifiedSavedBadge07"), Is.False, "one check, not two");
        }

        // The same for an ordinary stage's receipt, whose Continue opens the shop.
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V115_F18_AContinueDuringAStageReceiptLeavesNothingOfItInTheShop()
        {
            OneSubmissionWin115(0);
            yield return SubmitUntilTheReceipt115();
            var result = app.Send(new SessionCommand{kind = CommandKind.Continue});
            Assert.That(result.accepted, Is.True, result.error);
            yield return new WaitForSecondsRealtime(2f);
            Assert.That(app.SettlementRevealPlaying07, Is.False, "the receipt's reveal has ended");
            yield return PageSettled115();
            NothingOfTheReceipt115("Continue during the receipt", "Shop");
        }
    }
}
