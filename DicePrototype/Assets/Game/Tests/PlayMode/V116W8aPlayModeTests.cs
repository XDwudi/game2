using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// v1.1.6 work package W8a (docs/specs/v116/briefs/W8A_DEFAULT_ART_TEXT.md, acceptance W8A-1, -2, -3, -5) at the window
    /// size of the run (1920x1080 or 1280x720), default style:
    ///   W8A-1 the reward "钻石升级" (L7) shows its picture on the boss receipt and on the picker page, and the boss stage card's
    ///         reward row names it (the stage cards draw no reward pictures for any kind);
    ///   W8A-2 the won page's endless block shows the endless-entry picture on its left, its texts to the right, nothing cut;
    ///   W8A-3 the red set's text on the new-run panel keeps "1、2、4点" on one line.
    /// Each picture is seen: the right sprite, inside its owner and the window, opaque, and it adds stable pixels to the frame
    /// (captured with it, without it, with it again). Before every screenshot nothing is fading or playing over the screen:
    /// no dialog fading in or out, no notice, no hover, no settlement, loot, transaction, boss or stage-card motion.
    /// Keep the signed CP1 pictures separate from subsequent release evidence.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private string W8aShots116 => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v116", "postcp1", "ui", "w8a"));

        /// <summary>Waits until no motion plays, then Settle116 (no fading dialog, notice or hover), and asserts both.</summary>
        private IEnumerator SettleW8a116(bool dialog = false)
        {
            bool Moving() => app.TransactionVisualPlaying07 || app.SettlementRevealPlaying07 || app.LootRevealPlaying15 || app.PresentationPlaying07
                || app.BossEntryPlaying15 || app.QualifiedStampPlaying07 || app.StageCardExitPlaying07;
            double limit = Time.realtimeSinceStartupAsDouble + 6;
            while (Moving() && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            yield return Settle116(true, dialog);
            Assert.That((app.TransactionVisualPlaying07, app.SettlementRevealPlaying07, app.LootRevealPlaying15, app.PresentationPlaying07),
                Is.EqualTo((false, false, false, false)), "no transaction, settlement, loot or presentation motion over the picture");
            Assert.That((app.BossEntryPlaying15, app.QualifiedStampPlaying07, app.StageCardExitPlaying07), Is.EqualTo((false, false, false)),
                "no boss, stamp or stage-card motion over the picture");
        }
        private IEnumerator ShotW8a116(string name, bool dialog = false)
        {
            yield return SettleW8a116(dialog);
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { Directory.CreateDirectory(W8aShots116); File.WriteAllBytes(Path.Combine(W8aShots116, name + "-" + Screen.width + "x" + Screen.height + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        /// <summary>The picture adds stable pixels to the rendered frame: captured with it, without it and with it again, at least
        /// <paramref name="least"/> pixels inside its rectangle are the same with it twice and differ without it.</summary>
        private IEnumerator PictureSeen116(Image picture, string what, int least)
        {
            var pixels = V06ScreenRect(picture.rectTransform);
            Assert.That(Art073Inside(pixels, new Rect(0, 0, Screen.width, Screen.height)), Is.True, what + " is inside the window");
            Assert.That(picture.canvasRenderer.GetInheritedAlpha(), Is.GreaterThan(.99f), what + " is opaque");
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture(), hidden = null, restored = null;
            try
            {
                picture.enabled = false; Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
                hidden = ScreenCapture.CaptureScreenshotAsTexture();
                picture.enabled = true; Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
                restored = ScreenCapture.CaptureScreenshotAsTexture();
                int visible = StableRewardPixels23(shot, hidden, restored, pixels);
                TestContext.WriteLine(what + ": " + visible + " stable picture pixels in " + pixels);
                Assert.That(visible, Is.GreaterThan(least), what + " must add pixels to the rendered frame");
            }
            finally
            {
                picture.enabled = true; UnityEngine.Object.Destroy(shot);
                if (hidden != null) UnityEngine.Object.Destroy(hidden);
                if (restored != null) UnityEngine.Object.Destroy(restored);
            }
        }

        /// <summary>A debug run whose first boss brings L7, three one-star cards held (one of them unique), played to the boss
        /// settlement as BeforeBossLoot15 plays it.</summary>
        private RunState BeforeL7Loot116()
        {
            var fixture = NewBoundaryFixture("w8a-l7-loot");
            fixture.cycles[0].lootKind = GameConfig.DiamondLootKindId; fixture.cycles[0].modifierId = "B11";
            Equip09(fixture, "C01", "C47", "C10");
            foreach (var d in fixture.dice) foreach (var f in d.faces) { f.permanentPip = 4; f.baseColor = "red"; }
            var memory = new MemorySaveStore(); var session = new GameSession(app.Config, memory, fixture);
            for (int stage = 0; stage < 3; stage++)
            {
                if (stage > 0) { CoreShopStep(session, CommandKind.Continue); CoreShopStep(session, CommandKind.LeaveShop); }
                CoreShopStep(session, CommandKind.StartStage);
                var start = session.State; start.stage.target = "1"; session = new GameSession(app.Config, memory, start);
                CoreShopStep(session, CommandKind.Roll);
                foreach (var d in session.State.dice) Assert.That(session.TogglePending(d.dieId), Is.True);
                CoreShopStep(session, CommandKind.ConfirmLocks); CoreShopStep(session, CommandKind.Submit); CoreShopStep(session, CommandKind.EndStage);
            }
            Assert.That((session.State.phase, session.State.lastStageSettlement.lootKind), Is.EqualTo(("StageSettlement", "L7")));
            return session.State;
        }

        // ---- W8A-1: L7 on the boss stage card, the receipt and the picker ----------------------------------------------
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W8A_1_TheDiamondUpgradeShowsItsPictureOnTheReceiptAndThePicker()
        {
            AssertWindow116();
            var l7 = app.Config.Loot(GameConfig.DiamondLootKindId);
            var expected = app.lootIllustrations15.SingleOrDefault(s => s != null && s.name == "illustration_L7");
            Assert.That(expected, Is.Not.Null, "the default style binds the L7 picture");

            // The boss stage card of the first chapter: its reward row names L7 (text only, as for every kind).
            var preview = NewBoundaryFixture("w8a-l7-stage"); preview.cycles[0].lootKind = GameConfig.DiamondLootKindId;
            yield return LoadBoundaryFixture(preview); ResumeBoundaryFixture(); FinalOptions07("Instant", false);
            app.ApplyTheme11(GameTheme.DefaultId); RefreshLayout11(); yield return Art073Settle(.3f);
            Assert.That(app.Session.State.phase, Is.EqualTo("StagePreview"));
            var view = app.Session.CycleView().ToList(); int bossAt = view.FindIndex(v => v.stageKind == "boss");
            Assert.That(bossAt, Is.GreaterThanOrEqualTo(0), "the chapter has a boss stage");
            Assert.That(view[bossAt].lootKind, Is.EqualTo("L7"));
            var card = "CycleCard" + bossAt;
            var row = Child116(card, "Loot");
            Assert.That(Flat116(row.text), Is.EqualTo(Flat116("战利品 · " + l7.displayName + "：" + l7.shortText)));
            VisibleText115(row, "the boss card's reward row");
            Assert.That(Inside115(ScreenRect115(row.rectTransform), ScreenRect115(FindActive<RectTransform>(card)), 2), Is.True, "the reward row is on its card");
            yield return ShotW8a116("l7-stage-card");

            // The receipt and the picker.
            yield return LoadBoundaryFixture(BeforeL7Loot116()); ResumeBoundaryFixture(); FinalOptions07("Instant", false);
            app.ApplyTheme11(GameTheme.DefaultId); RefreshLayout11(); yield return Art073Settle(.3f);
            foreach (bool receipt in new[] { true, false })
            {
                if (!receipt) { Click("SettlementContinue"); yield return WaitForIdle(); }
                yield return SettleW8a116();
                Assert.That((app.Session.State.phase, app.LootPage15), Is.EqualTo((receipt ? "StageSettlement" : "Shop", !receipt)));
                var owner = FindActive<RectTransform>(receipt ? "LootFront15" : "LootInfo15");
                var picture = FindActive<Image>("LootPicture15");
                Assert.That(picture.transform.IsChildOf(owner), Is.True);
                Assert.That(picture.sprite, Is.SameAs(expected), "the L7 picture, not the \"钻\" frame");
                Assert.That(HasActive("MissingPicture15") || HasActive("MissingLoot15"), Is.False, "no placeholder frame");
                Assert.That(Inside115(V06ScreenRect(picture.rectTransform), V06ScreenRect(owner), 1), Is.True, "the picture is on its card");
                Assert.That(V06ScreenRect(picture.rectTransform).width, Is.GreaterThan(receipt ? 100 : 128), "the picture keeps its size");
                var name = FindActive<TextMeshProUGUI>("LootName15"); Assert.That(name.text, Is.EqualTo(l7.displayName)); VisibleText115(name, "the reward's name");
                Assert.That(V06ScreenRect(name.rectTransform).Overlaps(V06ScreenRect(picture.rectTransform)), Is.False, "the name is clear of the picture");
                yield return PictureSeen116(picture, receipt ? "the receipt's L7 picture" : "the picker's L7 picture", 2000);
                if (!receipt)
                {
                    var candidates = app.Session.State.shop.offers.Where(o => o.groupId == "LOOT" && o.category == GameSession.DiamondUpgradeCategory).ToArray();
                    Assert.That(candidates.Select(o => o.contentId), Is.EquivalentTo(new[] { "C01", "C47", "C10" }), "every one-star card, the unique one too");
                    foreach (var o in candidates) Assert.That(V06ScreenRect(FindActive<RectTransform>("Product_" + o.offerId)).Overlaps(V06ScreenRect(owner)), Is.False, "the rows are clear of the reward panel");
                }
                yield return ShotW8a116(receipt ? "l7-receipt" : "l7-picker");
            }
        }

        // ---- W8A-2: the won page's endless block -----------------------------------------------------------------------
        private void AssertEndlessRuleInset116(TextMeshProUGUI rule)
        {
            var panel = ScreenRect115(FindActive<RectTransform>("EndlessOffer116"));
            var row = ScreenRect115(rule.rectTransform);
            Assert.That(rule.isTextTruncated || rule.isTextOverflowing, Is.False, app.ThemeId11 + " " + rule.name + " must fit");
            float scale = panel.height / GameApp.EndlessOfferRect116.height;
            Assert.That(row.yMin - panel.yMin, Is.GreaterThanOrEqualTo(12 * scale - .5f),
                app.ThemeId11 + " " + rule.name + " must stay above the bottom frame");
            Assert.That(rule.fontSize * rule.rectTransform.TransformVector(Vector3.up).magnitude, Is.GreaterThanOrEqualTo(13 - .01f));
        }

        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W8A_2_TheWonPagesEndlessBlockShowsItsPicture()
        {
            AssertWindow116();
            Assert.That(app.endlessIllustration116, Is.Not.Null, "the default style binds the endless-entry picture");
            Assert.That(app.endlessIllustration116.name, Is.EqualTo("illustration_endless"));
            yield return ContinueFormal116(FormalWon116(11681));
            app.ApplyTheme11(GameTheme.DefaultId); RefreshLayout11(); yield return Art073Settle(.3f);
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return SettleW8a116();
            // The block keeps W7a's rectangle; AssertEndlessOffer116 checks every text, the button and the picture (W8a).
            Assert.That(GameApp.EndlessOfferRect116, Is.EqualTo(new Rect(64, 932, 1824, 136)));
            AssertEndlessOffer116(true, null);
            var picture = FindActive<Image>("EndlessOfferPicture116");
            yield return PictureSeen116(picture, "the endless-entry picture", 1000);
            // The three rules fit their row without shrinking below the block's body size at 720p either (Visible116 checked
            // they are whole and in their boxes).
            foreach (int i in new[] { 1, 2, 3 })
            {
                var rule = Child116("EndlessOffer116", "EndlessOfferRule116_" + i); rule.ForceMeshUpdate();
                AssertEndlessRuleInset116(rule);
                Assert.That(rule.isTextTruncated || rule.isTextOverflowing, Is.False, rule.name + " is not cut");
                float px = rule.fontSize * rule.rectTransform.TransformVector(Vector3.up).magnitude;
                Assert.That(px, Is.GreaterThanOrEqualTo(13 - .01f), rule.name + " is at least 13 px");
            }
            yield return ShotW8a116("won-endless-offer");
        }

        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W8B_ThemedEndlessAndDiamondPictures([ValueSource(nameof(Styles22i))] string theme)
        {
            AssertWindow116();
            yield return ContinueFormal116(FormalWon116(11681));
            app.ApplyTheme11(theme); RefreshLayout11(); yield return Art073Settle(.3f);
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return SettleW8a116();
            Assert.That(app.ThemeId11, Is.EqualTo(theme));
            var entry = FindActive<Image>("EndlessOfferPicture116");
            var own = Resources.Load<Sprite>("Themes/" + theme + "/Art/illustration_endless");
            Assert.That(own, Is.Not.Null.And.Not.SameAs(app.endlessIllustration116), theme);
            Assert.That(entry.sprite, Is.SameAs(own), theme);
            Assert.That(entry.preserveAspect, Is.True);
            var rect = ScreenRect115(entry.rectTransform);
            Assert.That(Inside115(rect, ScreenRect115(FindActive<RectTransform>("EndlessOffer116")), 1), Is.True);
            for (int i = 1; i <= 3; i++)
            {
                var rule = Child116("EndlessOffer116", "EndlessOfferRule116_" + i);
                Visible116(rule, rule.name);
                AssertEndlessRuleInset116(rule);
                Assert.That(rect.Overlaps(ScreenRect115(rule.rectTransform)), Is.False);
            }
            yield return PictureSeen116(entry, theme + " endless entry", 1000);
            yield return ShotW8a116(theme + "-endless");

            yield return LoadBoundaryFixture(BeforeL7Loot116()); ResumeBoundaryFixture(); FinalOptions07("Instant", false);
            app.ApplyTheme11(theme); RefreshLayout11(); yield return Art073Settle(.3f);
            yield return SettleW8a116();
            Click("SettlementContinue"); yield return WaitForIdle(); yield return SettleW8a116();
            Assert.That(app.LootPage15, Is.True);
            var diamond = FindActive<Image>("LootPicture15");
            Assert.That(diamond.sprite, Is.Not.Null.And.SameAs(Resources.Load<Sprite>("Themes/" + theme + "/Art/illustration_L7")));
            Assert.That(app.lootIllustrations15.Contains(diamond.sprite), Is.False, "the picker must not reuse the default artwork");
            yield return PictureSeen116(diamond, theme + " diamond upgrade", 2000);
            yield return ShotW8a116(theme + "-diamond");
        }

        // ---- W8A-3: the red set's text on the new-run panel ------------------------------------------------------------
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W8A_3_TheRedSetsTextKeepsItsNumberListOnOneLine()
        {
            AssertWindow116();
            var errors = new List<string>();
            WriteRecords116(s => { s.NoteRun(Won116("std", "D1")); s.NoteRun(Won116("red", "D1")); });
            yield return OpenNewRun116();
            Click("StartingSet_red"); yield return Art073Settle(.3f);
            Assert.That(app.SelectedNewRunSet116, Is.EqualTo("red"));
            CheckNewRun116("red", "red", errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            foreach (var set in app.Config.startingSets)
            {
                var text = FindActive<RectTransform>("StartingSet_" + set.id).Find("SetText").GetComponent<TextMeshProUGUI>();
                Assert.That(text.text.Replace("\n", ""), Is.EqualTo(set.shortText), set.id);
                // Every line TMP draws is one of the breaker's lines (no further break inside a line).
                text.ForceMeshUpdate();
                Assert.That(text.textInfo.lineCount, Is.EqualTo(text.text.Split('\n').Length), set.id + " draws the breaker's lines: " + text.text);
                if (set.id == "red")
                    Assert.That(text.text.Split('\n').Any(line => line.Contains("1、2、4点")), Is.True, "the red set keeps \"1、2、4点\" on one line: " + text.text.Replace("\n", " / "));
            }
            yield return ShotW8a116("newrun-sets", true);
        }
    }
}
