using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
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
    /// v1.1.6 work package W7d (docs/specs/v116/briefs/W7D_NEWRUN_NUMBERS_DEBUG.md; acceptance W7D-4, W7D-5, W7D-7; DEV_PLAN
    /// Q12, E08): the large numbers of endless mode past its 30th group and of an exact score past 10^20 read the Q12 way on
    /// every screen that shows them (the shop's next stage, the stage preview, the top bar and stage card, the score bar and
    /// drawer, the stopped page), in the six styles at the window size of the run, without leaving or cutting their boxes;
    /// the debug workspace sets stars, edits whole enchantment lists and starts a run of any starting set, and reports what
    /// the session refuses in the session's words.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly Regex Number116 = new Regex(@"[≈−+]?[0-9][0-9,.]*", RegexOptions.CultureInvariant);

        /// <summary>A formal standard run in endless mode, its first <paramref name="cleared"/> endless stages cleared by
        /// edits (the session tests' way), at the shop before the next one.</summary>
        private RunState EndlessCleared116(uint seed, int cleared)
        {
            var s = new GameSession(app.Config, new MemorySaveStore(), FormalWon116(seed));
            Core116(s, CommandKind.EnterEndless);
            if (s.IsLootPending) { string loot = LootGold116(s.State); Core116(s, CommandKind.Buy, c => c.offerId = loot); }
            for (int n = 1; n <= cleared; n++)
            {
                Core116(s, CommandKind.LeaveShop); Core116(s, CommandKind.StartStage);
                s = Qualified116(s.State); Core116(s, CommandKind.EndStage); Core116(s, CommandKind.Continue);
                if (s.IsLootPending) { string loot = LootGold116(s.State); Core116(s, CommandKind.Buy, c => c.offerId = loot); }
            }
            Assert.That((s.State.phase, s.State.endless, s.State.endlessStage), Is.EqualTo(("Shop", true, cleared)));
            return s.State;
        }

        /// <summary>A number label reads as PlayerNumberFormat writes it and is seen (drawn, whole, its ink in its box).</summary>
        private void Number116Seen(TextMeshProUGUI label, string expected, string what, List<string> errors)
        {
            if (label == null) { errors.Add(what + " is missing"); return; }
            if (expected != null && Flat116(label.text) != Flat116(expected)) errors.Add(what + " reads '" + label.text + "', expected '" + expected + "'");
            SeenLabel116(label, what, errors, false);
        }
        private TextMeshProUGUI Label116(string name) => app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).SingleOrDefault(t => t.name == name && t.gameObject.activeInHierarchy);
        /// <summary>Applies each of the six styles in turn and checks the screen in each.</summary>
        private IEnumerator InEveryStyle116(string screen, Action<string> check)
        {
            string old = app.ThemeId11;
            try
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme); yield return null; Canvas.ForceUpdateCanvases(); yield return null;
                    check(screen + " " + theme);
                }
            }
            finally { app.ApplyTheme11(old); }
            yield return null;
        }

        // ---- W7D-4, W7D-7 ----------------------------------------------------------------------------------------------
        /// <summary>
        /// W7D-4 (E08): a formal run past endless group 30 (stage 91 of group 31, targets past 10^20): the shop's next stage,
        /// the preview's three cards, the top bar and stage card, the stopped page (the gap, the run's highest hand) read as
        /// PlayerNumberFormat writes the session's numbers and stay in their boxes, in the six styles. Then a debug hand worth
        /// more than 10^20 against a target of 27 digits: the top bar, the score bar, the score drawer (every digit only where
        /// each number fits its column on one line, else the Q12 text) and the stage score after it is submitted. W7D-7: the
        /// CP1 pictures of the group-31 preview, the stopped page and the drawer.
        /// </summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_W7D_4_NumbersPastEndlessGroupThirtyReadAlikeOnEveryScreen()
        {
            AssertWindow116();
            var errors = new List<string>();
            var state = EndlessCleared116(11610, 90);
            yield return ContinueFormal116(state);
            if (HasActive("LootEnterShop15")) { Click("LootEnterShop15"); yield return null; }
            yield return Art073Settle(.3f);
            AssertShop116(91);
            var next = app.Session.CycleView().Single(v => v.stageIndex == StageTable.IndexOfEndlessStage(app.Config, 91));
            Assert.That(BigInteger.Parse(next.normalTarget), Is.GreaterThan(BigInteger.Pow(10, 20)), "group 31 is past 10^20");
            yield return InEveryStyle116("shop", scope => Number116Seen(Label116("NextStage14"), null, scope + " next stage", errors));
            Click("LeaveShop"); yield return WaitForIdle(); yield return Art073Settle(.2f);
            AssertPreview116(91);
            yield return InEveryStyle116("preview", scope =>
            {
                var view = app.Session.CycleView();
                for (int i = 0; i < 3; i++)
                {
                    var card = FindActive<RectTransform>("CycleCard" + i); var v = view[i];
                    var goal = card.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.name == "Goal");
                    if (goal != null) Number116Seen(goal, PlayerNumberFormat.Exact(v.stageKind == "boss" ? v.bossTarget : v.normalTarget), scope + " card " + i + " goal", errors);
                    foreach (var option in card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.name == "OptionInfo")) SeenLabel116(option, scope + " card " + i + " option", errors, false);
                }
            });
            yield return ShotW7d116("endless-g31-preview", false);
            Click("StartStage"); yield return StageStarted116();
            yield return InEveryStyle116("play", scope =>
            {
                var s = app.Session.State;
                Number116Seen(Label116("Target"), "/ " + PlayerNumberFormat.Exact(s.stage.target), scope + " top bar target", errors);
                Number116Seen(Label116("StageScore"), PlayerNumberFormat.Exact(s.stage.score), scope + " top bar score", errors);
                Number116Seen(Label116("GoalGap11"), PlayerNumberFormat.Exact(s.stage.target), scope + " what is still missing", errors); // V1.1.8 (D1): nothing scored yet, so the whole target
            });
            yield return StopBySubmissions116();
            AssertStopped116(91, 90, RecordLine116(90), false);
            yield return InEveryStyle116("stopped", scope =>
            {
                var s = app.Session.State;
                var gap = ExactScoreMath.Parse(s.stage.target) - ExactScoreMath.Parse(s.stage.score);
                var message = Label116("EndMessage");
                if (!Flat116(message.text).Contains(Flat116("还差 " + PlayerNumberFormat.Integer(gap) + " 分"))) errors.Add(scope + " gap: " + message.text);
                SeenLabel116(message, scope + " message", errors, false);
                var best = FindActive<RectTransform>("EndMaximumScore").Find("Value").GetComponent<TextMeshProUGUI>();
                Number116Seen(best, PlayerNumberFormat.Exact(s.highestHandScore), scope + " highest hand", errors);
                foreach (string cell in new[] { "EndTotalScore", "EndMaximumMultiplier" })
                    SeenLabel116(FindActive<RectTransform>(cell).Find("Value").GetComponent<TextMeshProUGUI>(), scope + " " + cell, errors, false);
            });
            yield return ShotW7d116("endless-g31-stopped", false);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));

            // A debug hand of 32 blue sixes, five of a kind at level 100 and 32 x 蓝色疯狂 (x3 each): 192 x 412 x 3^32.
            Assert.That(app.UnlockDebug("XD is god"), Is.True); Assert.That(app.EnterDebugWorkspace(), Is.True);
            var scene = Art07Fixtures.Create(app.Config, Art07FixtureKind.Debug32, app.Session.State.nextItemSerial, app.Session.State.nextDieSerial);
            scene.sourceRunId = app.Session.State.sourceRunId; scene.inventory.Clear();
            foreach (var c in scene.controllers) { c.definitionId = "C02"; c.SetEnchantments(); }
            foreach (var r in scene.currentResults) r.isLocked = true;
            scene.orderedLockedIds = scene.currentResults.Select(r => r.dieId).ToList();
            foreach (var l in scene.handLevels) l.level = l.handId == "five_kind" ? 100 : 0;
            scene.target = "123456789012345678901234567"; scene.remainingSubmissions = 2;
            var applied = app.Send(new SessionCommand { kind = CommandKind.ApplyDebugScene, debugScene = scene }); Assert.That(applied.accepted, Is.True, applied.error);
            app.SkipVisual(); if (HasActive("RunDebugScene")) Click("RunDebugScene");
            yield return Art073Settle(.3f);
            var preview = app.Session.PreviewScore();
            Assert.That(ExactScoreMath.Parse(preview.score), Is.GreaterThan(BigInteger.Pow(10, 20)), "the hand is worth more than 10^20: " + preview.score);
            yield return InEveryStyle116("debug hand", scope =>
            {
                Number116Seen(Label116("Target"), "/ " + PlayerNumberFormat.Exact(scene.target), scope + " top bar target", errors);
                Number116Seen(Label116("FinalScore"), PlayerNumberFormat.Exact(preview.score), scope + " score bar total", errors);
            });
            // Theme changes refresh the underlying screen. Reopen the dialog to exercise that theme's own fonts.
            string old = app.ThemeId11;
            try
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme); yield return null;
                    Assert.That(app.ThemeId11, Is.EqualTo(theme));
                    W11Invoke("ShowBreakdown", app.Session.PreviewSnapshot(), preview); yield return Art073Settle(.3f);
                    CheckExactView116("drawer " + theme, "ScoreDrawerTable", preview.score, errors);
                    if (theme == GameTheme.DefaultId)
                    {
                        yield return ShotW7d116("score-drawer-1e20", true);
                        var drawer = FindActive<RectTransform>("ScoreDrawerTable").GetComponent<ScrollRect>(); drawer.StopMovement(); drawer.verticalNormalizedPosition = .08f; yield return null;
                        yield return ShotW7d116("score-drawer-1e20-rows", true);
                    }
                    Click("FullScoreDetails"); yield return Art073Settle(.3f);
                    CheckExactView116("details " + theme, "ScoreDetail", preview.score, errors);
                    W11Invoke("CloseModal"); yield return null;
                }
            }
            finally { app.ApplyTheme11(old); }
            var submitted = app.Send(new SessionCommand { kind = CommandKind.Submit }); Assert.That(submitted.accepted, Is.True, submitted.error); app.SkipVisual(); yield return WaitForIdle();
            yield return InEveryStyle116("after the hand", scope => Number116Seen(Label116("StageScore"), PlayerNumberFormat.Exact(app.Session.State.stage.score), scope + " stage score", errors));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>An exact view: every number in each of its labels fits the label on one line, every label is seen, and the
        /// final score is written with every digit or, where that does not fit, as PlayerNumberFormat's Q12 text.</summary>
        private void CheckExactView116(string scope, string scroll, string score, List<string> errors)
        {
            var content = FindActive<RectTransform>(scroll);
            var viewport = content.GetComponentInParent<ScrollRect>().viewport; var seen = ScreenRect115(viewport);
            string exact = PlayerNumberFormat.Exact(score, PlayerNumberFormat.Unlimited), compact = PlayerNumberFormat.Exact(score);
            bool final = false;
            foreach (var label in content.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrEmpty(t.text)))
            {
                float width = label.rectTransform.rect.width;
                foreach (Match m in Number116.Matches(label.text))
                    if (label.GetPreferredValues(m.Value, float.PositiveInfinity, float.PositiveInfinity).x > width + .5f) errors.Add(scope + " " + label.name + ": '" + m.Value + "' is wider than its box");
                if (label.text.Contains(exact) || label.text.Contains(compact)) final = true;
                label.ForceMeshUpdate();
                if (label.isTextTruncated) errors.Add(scope + " " + label.name + " is cut: " + label.text);
                var r = label.rectTransform.rect; var b = label.textBounds;
                if (b.min.x < r.xMin - 1.5f || b.max.x > r.xMax + 1.5f) errors.Add(scope + " " + label.name + " ink leaves its box: " + label.text);
                // Rows in the viewport are seen whole (the others are reached by scrolling).
                var at = ScreenRect115(label.rectTransform);
                if (at.yMin >= seen.yMin && at.yMax <= seen.yMax && !Inside115(at, new Rect(0, 0, Screen.width, Screen.height))) errors.Add(scope + " " + label.name + " leaves the window");
            }
            if (!final) errors.Add(scope + ": the score is written neither with every digit (" + exact + ") nor as " + compact);
        }

        /// <summary>
        /// W7D-7: the CP1 sample of the two thresholds side by side (previously 1 亿; default from 100 万), drawn on a
        /// sheet over the game at the run's window size: every sample seen and written by PlayerNumberFormat.
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7D_7_TheQ12SampleSheetComparesTheTwoThresholds()
        {
            AssertWindow116();
            var errors = new List<string>();
            string[] values = { "999999", "1800000", "12345678", "86000000", "99999999", "100000000", "140000000", "740000000", "1800000000", "4100123456",
                "410000000000", "999950000000", "3600000000000", "1234567890123", "12345678901234567", "99999999999999999999", "123456789012345678901" };
            var sheet = UiKit.Rect(app.canvas.transform, "W7dNumberSheet116", 0, 0, 1920, 1080);
            try
            {
                UiKit.Box(sheet, "Backdrop", 0, 0, 1920, 1080, UiKit.Paper);
                float size = UiKit.ReadableSize114(24, 16), line = Mathf.Ceil(size * 1.46f) + 4;
                UiKit.Text(sheet, "Title", "大数写法样例（Q12）· CP1 对照", 80, 24, 1200, 56, 32, UiKit.Ink).fontStyle = FontStyles.Bold;
                var heads = new[] { ("HeadValue", "精确值", 80f, 620f), ("HeadOld", "从 1 亿起（对照）", 720f, 520f), ("HeadWan", "从 100 万起（默认）", 1260f, 560f) };
                foreach (var h in heads) UiKit.Text(sheet, h.Item1, h.Item2, h.Item3, 92, h.Item4, line, size, UiKit.Ink).fontStyle = FontStyles.Bold;
                var labels = new List<(TextMeshProUGUI label, string expected)>();
                for (int i = 0; i < values.Length; i++)
                {
                    var n = BigInteger.Parse(values[i]); float y = 92 + line * (i + 1) + 4;
                    string exact = PlayerNumberFormat.Integer(n, PlayerNumberFormat.Unlimited), old = PlayerNumberFormat.Ratio(n, 1, PlayerNumberFormat.FullDigits, 100000000), byWan = PlayerNumberFormat.Integer(n);
                    if (values[i] == "86000000") Assert.That((old, byWan), Is.EqualTo(("86,000,000", "8,600 万")));
                    labels.Add((NoWrapSample116(UiKit.Text(sheet, "Value" + i, exact, 80, y, 620, line, size, UiKit.Ink)), exact));
                    labels.Add((NoWrapSample116(UiKit.Text(sheet, "Old" + i, old, 720, y, 520, line, size, UiKit.Ink)), old));
                    labels.Add((NoWrapSample116(UiKit.Text(sheet, "Wan" + i, byWan, 1260, y, 560, line, size, UiKit.Ink)), byWan));
                }
                float my = 92 + line * (values.Length + 1) + 16;
                UiKit.Text(sheet, "Multipliers", "倍数：" + string.Join("　", new[] { PlayerNumberFormat.Times(11, 8), PlayerNumberFormat.Times(9, 8), PlayerNumberFormat.Times(1, 3), PlayerNumberFormat.Times(13751, 10000), PlayerNumberFormat.Times(3, 2) }), 80, my, 1700, line, size, UiKit.Ink);
                yield return null; Canvas.ForceUpdateCanvases();
                foreach (var entry in labels) Number116Seen(entry.label, entry.expected, "sample " + entry.label.name, errors);
                SeenLabel116(FindActive<TextMeshProUGUI>("Multipliers"), "multipliers", errors);
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
                yield return ShotW7d116("q12-samples", false);
            }
            finally { UnityEngine.Object.Destroy(sheet.gameObject); }
        }
        private static TextMeshProUGUI NoWrapSample116(TextMeshProUGUI t) { t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow; return t; }

        // ---- W7D-5 -----------------------------------------------------------------------------------------------------
        /// <summary>Scrolls the debug editor so a control is in view and asserts it is seen there.</summary>
        private IEnumerator SeeInDebug116(string name, List<string> errors)
        {
            var target = FindActive<RectTransform>(name);
            var scroll = target.GetComponentInParent<ScrollRect>();
            float range = scroll.content.rect.height - scroll.viewport.rect.height;
            if (range > 0) { scroll.StopMovement(); scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((-target.anchoredPosition.y - 40) / range); }
            yield return null; Canvas.ForceUpdateCanvases();
            var view = ScreenRect115(scroll.viewport); var at = ScreenRect115(target);
            if (!Inside115(at, view, 2)) errors.Add(name + " is not in the editor's view after scrolling: " + at + " in " + view);
            foreach (var label in target.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrEmpty(t.text))) SeenLabel116(label, name + "/" + label.name, errors);
        }

        /// <summary>
        /// W7D-5: in the debug workspace a unique card becomes a diamond with three enchantments, one of them removed again,
        /// each applied and read back from the session; a repeated enchantment is refused with the session's own reason and
        /// changes nothing; a non-unique card is set back to one star. A new debug run of the elite set starts with its four
        /// dice and four rolls; an unknown set is refused in the session's words. W7D-7: the CP1 picture of the editor.
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7D_5_TheDebugWorkspaceSetsStarsEnchantmentListsAndStartingSets()
        {
            AssertWindow116();
            var errors = new List<string>();
            StartRun("11609");
            Assert.That(app.UnlockDebug("XD is god"), Is.True); Assert.That(app.EnterDebugWorkspace(), Is.True);
            Assert.That(ControllerRules.IsUniqueController("C02", app.Config), Is.True);
            Click("AddC02"); yield return null;
            Click("DebugStar2"); yield return null;
            foreach (string e in new[] { "slotless", "submit1", "roll1" }) { Click("DebugEnchantAdd116_" + e); yield return null; }
            var listLabel = FindActive<TextMeshProUGUI>("DebugEnchantList116");
            Assert.That(listLabel.text, Does.Contain("1. 不占栏位").And.Contain("3. 投掷次数"));
            Click("ApplyDebugScene"); yield return WaitForIdle();
            var applied = app.Session.State.controllers.Single(c => c.definitionId == "C02");
            Assert.That(applied.star, Is.EqualTo(2), "the session holds the diamond"); Assert.That(applied.Enchantments(), Is.EqualTo(new[] { "slotless", "submit1", "roll1" }), "and its list in order");
            var limit = FindActive<TextMeshProUGUI>("DebugEnchantLimit116");
            Assert.That(limit.text, Does.StartWith("正式对局里这张卡最多 " + ControllerRules.MaxEnchantments(app.Config, applied, false) + " 个附魔（无尽里 " + ControllerRules.MaxEnchantments(app.Config, applied, true) + " 个）"));
            foreach (string name in new[] { "DebugStar2", "DebugEnchantList116", "DebugEnchantAdd116_roll1", "DebugEnchantAt116_2", "DebugEnchantLimit116" }) yield return SeeInDebug116(name, errors);
            yield return SeeInDebug116("DebugStar2", errors);
            yield return ShotW7d116("debug-star-enchantments", true);
            // Remove the second; apply; the session's list follows.
            Click("DebugEnchantAt116_1"); yield return null; Click("ApplyDebugScene"); yield return WaitForIdle();
            Assert.That(app.Session.State.controllers.Single(c => c.definitionId == "C02").Enchantments(), Is.EqualTo(new[] { "slotless", "roll1" }));
            // A repeat: refused by the session, in its words; nothing changes.
            string before = JsonUtility.ToJson(app.Session.State);
            Click("DebugEnchantAdd116_slotless"); yield return null;
            var draft = (DebugScene)typeof(GameApp).GetField("debugDraft", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(app);
            var validator = GameSession.CreateDebugWorkspace(app.Config, new MemorySaveStore(), app.Session.State);
            var refused = validator.Execute(new SessionCommand { kind = CommandKind.ApplyDebugScene, debugScene = draft.Clone(), commandId = "w7d-validate", expectedActionSequence = validator.ActionSequence });
            Assert.That(refused.accepted, Is.False, "the session does not take a repeated enchantment");
            Click("ApplyDebugScene"); yield return WaitForIdle();
            var status = FindActive<TextMeshProUGUI>("DebugStatus");
            Assert.That(status.text, Is.EqualTo(refused.error), "the status line is the session's reason"); SeenLabel116(status, "status", errors, false);
            Assert.That(JsonUtility.ToJson(app.Session.State), Is.EqualTo(before), "a refused scene changes nothing");
            // A non-unique diamond back to one star.
            Click("DebugEnchantnone"); Click("AddC46"); yield return null; Click("DebugStar2"); Click("ApplyDebugScene"); yield return WaitForIdle();
            Assert.That(app.Session.State.controllers.Single(c => c.definitionId == "C46").star, Is.EqualTo(2));
            Click("DebugOwned" + app.Session.State.controllers.Single(c => c.definitionId == "C46").instanceId); yield return null; // applying selects the first card again
            Click("DebugStar1"); Click("ApplyDebugScene"); yield return WaitForIdle();
            Assert.That(app.Session.State.controllers.Single(c => c.definitionId == "C46").star, Is.EqualTo(1));
            // A new debug run of the elite set.
            Click("DebugNav5"); yield return null;
            Click("DebugSet116_elite"); yield return null;
            yield return SeeInDebug116("DebugNewRunOfSet116", errors);
            Click("DebugNewRunOfSet116"); yield return WaitForIdle();
            var elite = app.Session.State; var set = app.Config.StartingSet("elite");
            Assert.That((elite.startingSetId, elite.debugWorkspace, elite.dice.Count, app.Session.InitialRolls), Is.EqualTo(("elite", true, set.dice.Length, app.Config.totalRollsPerHand + set.rollsPerHandDelta)));
            Assert.That(FindActive<TextMeshProUGUI>("DebugStatus").text, Does.Contain(set.displayName));
            // An unknown set is refused by the session; the status says its reason and the workspace stays.
            Assert.That(app.NewDebugRunOfSet116("w7d-unknown"), Is.False);
            Assert.That(FindActive<TextMeshProUGUI>("DebugStatus").text, Is.EqualTo(GameSession.UnknownStartingSet));
            Assert.That(app.Session.State.startingSetId, Is.EqualTo("elite"));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
    }
}
