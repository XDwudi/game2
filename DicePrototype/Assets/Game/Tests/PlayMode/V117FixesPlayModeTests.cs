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
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 S2 (docs/specs/v117/briefs/S2_FIXES.md): the fixes F1-F9 on the real screens. Pictures go to
    /// artifacts/cache/v117/s2; the ones handed over are copied to evidence/v117/ui/s2.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static string FixOutput117
        {
            get
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v117", "s2", Screen.width + "x" + Screen.height));
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private IEnumerator FixShot117(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(FixOutput117, name + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        // ================================================================== F1: the outcome wheel
        /// <summary>Submits a hand with one 错乱乘积 of the given star whose real draw is this position, and holds the
        /// presentation where its wheel has come to rest.</summary>
        private Art07PrefabView StoppedWheel117(int star, int position)
        {
            var scene = InformationScene07(Art07FixtureKind.SharedHalf);
            scene.controllers.RemoveAt(0);
            scene.controllers[0].star = star;
            scene.randomOverrides.Clear();
            scene.effectRngState = Enumerable.Range(1, 5000).Select(i => (uint)i).First(state => new GameRng(state).NextIndex(9) == position);
            ApplyInformationScene07(scene);
            var result = app.Send(new SessionCommand { kind = CommandKind.Submit });
            Assert.That(result.accepted, Is.True, result.error);
            Assert.That(result.receipt.submission.snapshot.resolvedRandomChoices.Single().position, Is.EqualTo(position));
            app.enabled = false;
            W11HoldAt(PresentationPhase.ControllerAndEnchant, .6f);
            var wheel = LiveFx07("fx_random_reveal").Single();
            wheel.GetComponentInChildren<WheelDisc117>().Follow();
            Canvas.ForceUpdateCanvases();
            return wheel;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F1_WheelStopsOnTheMultiplierItPrints()
        {
            StartRun("117001");
            string[][] printed = { new[] { "0.5", "1", "1", "1.5", "2", "2", "3", "3", "4" }, new[] { "1", "1", "1", "1.5", "2", "2", "3", "3", "4" } };
            foreach (int star in new[] { 1, 2 })
            {
                int[] units = app.Config.Controller("C53").ParametersFor(star).factorUnits2;
                CollectionAssert.AreEqual(printed[star - 1], units.Select(u => PlayerNumberFormat.Ratio(u, 2)), "The config's table, star " + star);
                for (int position = 0; position < 9; position++)
                {
                    try
                    {
                        var wheel = StoppedWheel117(star, position);
                        string at = "star " + star + ", position " + position;
                        var labels = wheel.uprightWheelLabels.Select(l => l.GetComponent<TextMeshProUGUI>()).ToArray();
                        CollectionAssert.AreEqual(printed[star - 1], labels.Select(l => l.text), at);
                        // The wedge that stopped under the pointer is the highest one on the screen, and it prints what the hand scored.
                        var top = labels.OrderByDescending(l => l.transform.position.y).First();
                        Assert.That(top, Is.SameAs(labels[position]), at);
                        Assert.That(wheel.GetComponentInChildren<WheelDisc117>().Lit, Is.EqualTo(position), at);
                        Assert.That("×" + top.text, Is.EqualTo(wheel.value.text), at);
                        var factor = app.Session.State.lastSubmission.breakdown.multiplierFactors.Single(f => f.abilityId == "C53");
                        Assert.That(long.Parse(factor.numerator) * 2, Is.EqualTo(units[position] * long.Parse(factor.denominator)), at + ": the factor the hand scored");
                    }
                    finally { app.enabled = true; }
                    app.SkipVisual();
                    yield return null;
                }
            }
        }

        /// <summary>S2-2: in each style every number of the wheel reads on the wedge drawn under it (4.5:1, measured on the
        /// picture with the numbers hidden), and the numbers keep apart.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F1_WheelReadsInSixStyles()
        {
            var report = new List<string>();
            var failures = new List<string>();
            StartRun("117002");
            yield return WithShopStyles117(Run);
            File.WriteAllLines(Path.Combine(FixOutput117, "wheel-contrast.txt"), new[] { "PROBLEMS " + failures.Count }.Concat(failures).Concat(new[] { "" }).Concat(report));
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
            IEnumerator Run()
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme);
                    yield return W11Settle();
                    try
                    {
                        var wheel = StoppedWheel117(1, 3);
                        yield return FixShot117("f1-wheel-" + theme);
                        var labels = wheel.uprightWheelLabels.Select(l => l.GetComponent<TextMeshProUGUI>()).Concat(new[] { (TextMeshProUGUI)wheel.value }).ToArray();
                        var boxes = labels.Select(l => { l.ForceMeshUpdate(); return HeaderInk117(l.rectTransform); }).ToArray();
                        for (int a = 0; a < boxes.Length; a++) for (int b = a + 1; b < boxes.Length; b++)
                                if (Art073Overlap(boxes[a], boxes[b])) failures.Add(theme + ": " + labels[a].name + " touches " + labels[b].name);
                        foreach (var label in labels) label.enabled = false;
                        yield return new WaitForEndOfFrame();
                        var shot = ScreenCapture.CaptureScreenshotAsTexture();
                        foreach (var label in labels) label.enabled = true;
                        for (int i = 0; i < labels.Length; i++)
                        {
                            var under = new List<Color>();
                            for (int y = Mathf.CeilToInt(boxes[i].yMin); y < boxes[i].yMax; y++) for (int x = Mathf.CeilToInt(boxes[i].xMin); x < boxes[i].xMax; x++) under.Add(shot.GetPixel(x, y));
                            under.Sort((a, b) => GameApp.Luminance11(a).CompareTo(GameApp.Luminance11(b)));
                            Color fill = under[under.Count / 2];
                            float ratio = GameApp.Contrast11(labels[i].color, fill), height = boxes[i].height;
                            string line = theme + " " + labels[i].name + " " + labels[i].text + " #" + ColorUtility.ToHtmlStringRGB(labels[i].color) + " on #" + ColorUtility.ToHtmlStringRGB(fill) + " "
                                + ratio.ToString("0.00", CultureInfo.InvariantCulture) + ":1, " + height.ToString("0.0", CultureInfo.InvariantCulture) + " px high";
                            report.Add(line);
                            if (ratio < GameApp.MinContrast11) failures.Add(line);
                        }
                        UnityEngine.Object.Destroy(shot);
                    }
                    finally { app.enabled = true; }
                    app.SkipVisual();
                    yield return null;
                }
            }
        }

        // ================================================================== F2: one sentence, said once
        [UnityTest, Timeout(300000)]
        public IEnumerator PLAY_V117_S2_F2_BossHoverSaysItsSentenceOnce()
        {
            var first = app.Config.bossModifiers.Where(b => b.tier < 4 && b.minCycle <= 1).ToArray();
            var plain = first.First(b => string.IsNullOrEmpty(b.details));
            var detailed = first.First(b => !string.IsNullOrEmpty(b.details));
            foreach (var boss in new[] { plain, detailed })
            {
                var fixture = NewBoundaryFixture("s2-boss-" + boss.id);
                fixture.cycles[0].modifierId = boss.id;
                yield return LoadBoundaryFixture(fixture);
                ResumeBoundaryFixture();
                yield return W11Settle();
                var hit = W14Main.Find("CycleCard2/ModifierDetails16");
                yield return TipAppendix(hit);
                var tip = FindActive<RectTransform>("ContentTooltip");
                string body = tip.Find("Description").GetComponent<TextMeshProUGUI>().text.Replace("\n", ""), state = tip.Find("State").GetComponent<TextMeshProUGUI>().text.Replace("\n", "");
                if (boss == plain) { Assert.That(body, Is.EqualTo(boss.shortText)); Assert.That(state, Is.Empty, boss.id + " says its one sentence once"); }
                else { Assert.That(body, Is.EqualTo(boss.details.Replace("\n", ""))); Assert.That(state, Is.EqualTo(boss.shortText)); }
                yield return FixShot117("f2-boss-hover-" + boss.id);
                yield return EndTipAppendix(hit);
            }
        }

        // ================================================================== F5: the first-run guide
        private static readonly string[] GuideTitles117 = { "1 / 4  看目标", "2 / 4  掷骰留骰", "3 / 4  凑牌型提交", "4 / 4  买第一张卡" };

        /// <summary>The open step: its title, at most two lines of text with these words, and the paper and arrow clear of everything.</summary>
        private void GuideStep117(int step, string target, params string[] says)
        {
            Canvas.ForceUpdateCanvases();
            Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text, Is.EqualTo(GuideTitles117[step]));
            var body = FindActive<TextMeshProUGUI>("GuideBody");
            body.ForceMeshUpdate();
            Assert.That(body.textInfo.lineCount, Is.InRange(1, 2), body.text);
            foreach (string words in says) Assert.That(body.text.Replace("\n", ""), Does.Contain(words));
            GuideCheckLayout07(target);
        }

        /// <summary>The card of the shelf the arrow stands on: its tip is over that card's upper edge.</summary>
        private string GuideCard117()
        {
            Vector2 tip = V06ScreenRect(FindActive<RectTransform>("GuideArrowTip")).center;
            float near = 6 * app.canvas.scaleFactor;
            var under = app.Session.State.shop.offers.Where(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId)).Select(o => "Offer_" + o.offerId)
                .Where(name => { var r = V06ScreenRect(FindActive<RectTransform>(name)); return tip.x > r.xMin && tip.x < r.xMax && tip.y >= r.yMax && tip.y - r.yMax <= near; }).ToArray();
            Assert.That(under.Length, Is.EqualTo(1), "The last step points at one card of the shelf: tip " + tip + ", " + string.Join("; ", app.Session.State.shop.offers.Where(o => o.category == "controller").Select(o => V06ScreenRect(FindActive<RectTransform>("Offer_" + o.offerId)))));
            return under[0];
        }

        private void GuidePaperKeepsPlaces117()
        {
            var paper = V06ScreenRect(FindActive<RectTransform>("FirstRunGuide"));
            foreach (var place in app.canvas.GetComponentsInChildren<RectTransform>(false))
                if (place.gameObject.activeInHierarchy && new[] { "EmptyControllerOffer", "ClosedCardSlot117_", "ClosedItemSlot117_", "OwnedItemEmpty", "OwnedDieCell" }.Any(n => place.name.StartsWith(n, StringComparison.Ordinal)))
                    Assert.That(paper.Overlaps(V06ScreenRect(place)), Is.False, "The paper " + paper + " covers " + place.name + " " + V06ScreenRect(place));
        }

        /// <summary>A formal run on its first stage whose dice all show 6, so one hand clears it.</summary>
        private IEnumerator GuideRun117(string id)
        {
            PlayerPrefs.SetInt("art07.guideSeen", 0);
            var fixture = NewBoundaryFixture(id);
            fixture.isDebug = false; fixture.debugWorkspace = false;
            foreach (var die in fixture.dice) foreach (var face in die.faces) { face.permanentPip = 6; face.baseColor = "blue"; }
            new AtomicSaveStore(app.SaveLocation, app.Config, SaveSlotPolicy.Normal).Save(fixture);
            yield return LoadBootstrap();
            Click("ContinueRun");
        }

        private IEnumerator GuideHand117()
        {
            foreach (var die in app.Session.State.dice) ClickDie(die.dieId);
            Click("Confirm");
            yield return WaitForIdle();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F5_FourStepsFollowTheFirstStageAndEndWithTheFirstCard()
        {
            yield return GuideRun117("v117-guide");
            Assert.That(HasActive("FirstRunGuide"), Is.False, "The stage cards explain themselves.");
            Click("StartStage");
            yield return new WaitForSecondsRealtime(.3f);
            var s = app.Session.State;
            GuideStep117(0, "StageScoreFrame", " " + s.stage.target + " 分就过关", "还能提交 " + s.stage.remainingSubmissions + " 手", "“掷骰”");
            // The arrow stands under the target number itself, not under the middle of the frame.
            var number = HeaderInk117(FindActive<RectTransform>("Target"));
            Assert.That(V06ScreenRect(FindActive<RectTransform>("GuideArrowTip")).center.x, Is.InRange(number.xMin, number.xMax));
            yield return FixShot117("f5-guide-1");

            Click("Roll"); app.SkipVisual();
            yield return new WaitForSecondsRealtime(.3f);
            GuideStep117(1, "Die_D001", "“锁定”", "“重掷”", "还能掷 " + app.Session.State.hand.rollsRemaining + " 次");
            yield return FixShot117("f5-guide-2");
            ClickDie("D001");
            Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text, Is.EqualTo(GuideTitles117[1]), "Choosing a die is not keeping it.");
            ClickDie("D001");

            yield return GuideHand117();
            yield return new WaitForSecondsRealtime(.3f);
            GuideStep117(2, "Submit", "牌型", "倍率更高", "“提交”", "只算锁定的骰子");
            yield return FixShot117("f5-guide-3");

            Click("Submit"); app.SkipVisual();
            yield return WaitForIdle();
            Assert.That(HasActive("FirstRunGuide"), Is.False, "The fourth step waits for the shop.");
            Click("EndStage"); Click("SettlementContinue");
            yield return Art073Settle(1.2f); // the cards come in one after another
            Assert.That(app.Session.State.phase, Is.EqualTo("Shop"));
            yield return FixShot117("f5-guide-4");
            string card = GuideCard117();
            GuideStep117(3, card, "整局有效", "变强主要靠它", "“购买”");
            GuidePaperKeepsPlaces117();
            var offer = app.Session.State.shop.offers.Single(o => "Offer_" + o.offerId == card);
            Assert.That(app.Session.PurchaseError(offer.offerId), Is.Null, "It points at a card that can be bought now.");
            var arrow = FindActive<RectTransform>("GuideArrow");
            Assert.That(arrow.sizeDelta.y, Is.GreaterThanOrEqualTo(40), "The arrow is easy to see on the full page.");
            Assert.That(PlayerPrefs.GetInt("art07.guideSeen"), Is.Zero);

            // A card bought ends the guide for good, as closing it does.
            Click("Buy_" + offer.offerId);
            yield return WaitForIdle();
            yield return new WaitForSecondsRealtime(.3f);
            Assert.That(app.Session.State.controllers.Count, Is.EqualTo(1));
            Assert.That(HasActive("FirstRunGuide") || HasActive("GuideArrow"), Is.False);
            Assert.That(PlayerPrefs.GetInt("art07.guideSeen"), Is.EqualTo(1));
            yield return LoadBootstrap();
            Click("ContinueRun");
            yield return W11Settle();
            Assert.That(app.Session.State.phase, Is.EqualTo("Shop"));
            Assert.That(HasActive("FirstRunGuide"), Is.False, "Seen once, it does not come back.");
        }

        /// <summary>The shop is the full page: in each style the paper finds free room and the arrow reads on the header strip.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F5_GuideStandsClearInSixStyles()
        {
            yield return GuideRun117("v117-guide-styles");
            Click("StartStage");
            yield return new WaitForSecondsRealtime(.3f);
            yield return WithShopStyles117(() => Styles("play", () => GuideStep117(0, "StageScoreFrame")));
            Click("Roll"); app.SkipVisual();
            yield return GuideHand117();
            Click("Submit"); app.SkipVisual();
            yield return WaitForIdle();
            Click("EndStage"); Click("SettlementContinue");
            yield return new WaitForSecondsRealtime(.4f);
            yield return WithShopStyles117(() => Styles("shop", () =>
            {
                GuideStep117(3, GuideCard117());
                GuidePaperKeepsPlaces117();
                var strip = W14Main.Find("ControllerShelf/HeaderStrip").GetComponent<UnityEngine.UI.Image>();
                var ink = FindActive<RectTransform>("GuideArrow").Find("Stem").GetComponent<UnityEngine.UI.Image>().color;
                Assert.That(GameApp.Contrast11(ink, RenderedFill117(strip)), Is.GreaterThanOrEqualTo(3), "The arrow reads on the strip.");
            }));
            IEnumerator Styles(string place, Action check)
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme); RefreshLayout11();
                    yield return Art073Settle(.3f);
                    yield return FixShot117("f5-guide-" + place + "-" + theme);
                    check();
                }
            }
        }

        private static Color RenderedFill117(UnityEngine.UI.Image image)
            => (Color)typeof(GameApp).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(m => m.Name == "RenderedFill11").Invoke(null, new object[] { image, null, 0 });

        [UnityTest, Timeout(300000)]
        public IEnumerator PLAY_V117_S2_F5_NoGuideOnTheLootPageOrInTheDebugWorkspace()
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            PlayerPrefs.SetInt("art07.guideSeen", 0);
            yield return W14Load(LootShop24("L6"));
            typeof(GameApp).GetField("guide07", hidden).SetValue(app, true);
            // The practice of the handbook is drawn like an ordinary run and shows the guide.
            typeof(GameApp).GetField("tutorial", hidden).SetValue(app, true);
            app.Refresh();
            yield return null;
            Assert.That(app.IsDebugWorkspace, Is.False);
            Assert.That(app.LootPage15, Is.True);
            Assert.That(HasActive("FirstRunGuide") || HasActive("GuideArrow"), Is.False, "The boss's loot is not a card to buy.");
            // The same shop without the loot page does show it, so the absence above is the page's.
            Click("LootCashOut15");
            yield return WaitForIdle();
            Click("LootEnterShop15");
            yield return Art073Settle(1.2f);
            Assert.That(app.LootPage15, Is.False);
            Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text, Is.EqualTo(GuideTitles117[3]));
            // The debug workspace never shows it.
            typeof(GameApp).GetField("tutorial", hidden).SetValue(app, false);
            app.Refresh();
            yield return null;
            Assert.That(app.IsDebugWorkspace, Is.True);
            Assert.That(HasActive("FirstRunGuide") || HasActive("GuideArrow"), Is.False);
        }
        // ================================================================== F6: no debug entrance in a package for players
        [UnityTest, Timeout(300000)]
        public IEnumerator PLAY_V117_S2_F6_PlayerPackageHasNoDebugEntrance()
        {
            Assert.That(DebugAccess117.BuiltIn, Is.True, "The editor keeps the entrance.");
            DebugAccess117.AsPlayerPackage = true;
            try
            {
                Click("MenuSettings");
                yield return null;
                using (var keys = new RoutedKeyboard()) yield return keys.PressChord(Key.LeftCtrl, Key.LeftShift, Key.D);
                app.RevealDebugAccess11();
                yield return null;
                Assert.That(HasActive("DebugPassword") || HasActive("UnlockDebug") || HasActive("DebugAccessLabel"), Is.False, "The keys show nothing.");
                Assert.That(app.UnlockDebug("XD is god"), Is.False, "Nothing unlocks it.");
                Assert.That(app.DebugUnlocked, Is.False);
                Assert.That(app.EnterDebugWorkspace(), Is.False);
                foreach (string tab in new[] { "SettingsTab0", "SettingsTab1", "SettingsTab2" })
                    if (HasActive(tab)) { Click(tab); yield return null; Assert.That(HasActive("DebugPassword"), Is.False, tab); }

                // The switch is the only difference: with it back, the same keys show the row as before.
                DebugAccess117.AsPlayerPackage = false;
                using (var keys = new RoutedKeyboard()) yield return keys.PressChord(Key.LeftCtrl, Key.LeftShift, Key.D);
                yield return null;
                Assert.That(HasActive("DebugPassword"), Is.True);
            }
            finally { DebugAccess117.AsPlayerPackage = false; }
        }

        // ================================================================== F8: a run of an older version
        private void OldVersionSave117(string payload)
            => File.WriteAllText(app.SaveLocation, "{\"schema\":11,\"config\":\"p1.1.5\",\"payload\":\"" + payload.Replace("\"", "\\\"") + "\",\"sha256\":\"older-version\"}");

        [UnityTest, Timeout(300000)]
        public IEnumerator PLAY_V117_S2_F8_OldRunIsMentionedOnceOnTheMainMenu()
        {
            Assert.That(HasActive("VersionNotice117"), Is.False, "No old run, no notice.");
            // A formal record that must outlive the old run.
            string records = app.FormalRecordLocation111;
            var store = new FormalRecordStore(records);
            StartRun("117008");
            var state = app.Session.State; state.highestHandScore = "4321"; store.NoteRun(state, false);
            Assert.That(File.Exists(records), Is.True);
            byte[] kept = File.ReadAllBytes(records);
            File.Delete(app.SaveLocation);
            foreach (string backup in Directory.GetFiles(Path.GetDirectoryName(app.SaveLocation), Path.GetFileName(app.SaveLocation) + ".*")) File.Delete(backup);

            OldVersionSave117("{\"phase\":\"Selecting\"}");
            yield return LoadBootstrap();
            yield return W11Settle();
            var notice = FindActive<RectTransform>("VersionNotice117");
            var words = FindActive<TextMeshProUGUI>("VersionNoticeText117");
            Assert.That(words.text.Replace("\n", ""), Is.EqualTo("版本已更新，上一局不能继续，记录保留。"));
            Assert.That(HasActive("ContinueRun") || HasActive("Dialog"), Is.False);
            Rect menu = V06ScreenRect(FindActive<RectTransform>("MenuPanel")), box = V06ScreenRect(notice), close = V06ScreenRect((RectTransform)Button("DismissVersionNotice117").transform);
            Assert.That(menu.xMin <= box.xMin && menu.xMax >= box.xMax && menu.yMin <= box.yMin && menu.yMax >= box.yMax, Is.True, "on the menu's paper");
            foreach (string other in new[] { "NewRun", "MenuHandbook", "MenuSettings", "Quit" })
                Assert.That(box.Overlaps(V06ScreenRect((RectTransform)Button(other).transform)), Is.False, other);
            foreach (var glyph in W11bGlyphRects(words)) Assert.That(glyph.Overlaps(close) || glyph.xMin < box.xMin || glyph.xMax > box.xMax || glyph.yMin < box.yMin || glyph.yMax > box.yMax, Is.False, "the sentence is whole");
            CollectionAssert.AreEqual(kept, File.ReadAllBytes(records), "The formal records are untouched.");
            Assert.That(app.HistoricalHighestHandScore111, Is.EqualTo("4321"));
            yield return FixShot117("f8-version-notice");

            Click("DismissVersionNotice117");
            Assert.That(HasActive("VersionNotice117"), Is.False);
            Assert.That(FindActive<TextMeshProUGUI>("SavedSeed").text, Is.EqualTo("暂无存档 · 开始你的第一局"));
            yield return LoadBootstrap();
            Assert.That(HasActive("VersionNotice117"), Is.False, "Once only.");

            // Starting a run ends it too.
            OldVersionSave117("{}");
            yield return LoadBootstrap();
            Assert.That(HasActive("VersionNotice117"), Is.True);
            StartRun("117009");
            Click("Pause"); Click("MainMenu");
            Assert.That(HasActive("ContinueRun"), Is.True);
            Assert.That(HasActive("VersionNotice117"), Is.False);
            File.Delete(app.SaveLocation);
            foreach (string backup in Directory.GetFiles(Path.GetDirectoryName(app.SaveLocation), Path.GetFileName(app.SaveLocation) + ".*")) File.Delete(backup);

            // A run that had already ended was not cut short.
            OldVersionSave117("{\"phase\":\"RunFailed\"}");
            yield return LoadBootstrap();
            Assert.That(app.Session.State, Is.Null);
            Assert.That(HasActive("VersionNotice117"), Is.False);

            // A damaged save of this version keeps its own page.
            File.WriteAllText(app.SaveLocation, "{\"schema\":" + app.Config.saveSchemaVersion + ",\"config\":\"" + app.Config.configVersion + "\",\"payload\":\"{}\",\"sha256\":\"damaged\"}");
            yield return LoadBootstrap();
            Assert.That(HasActive("Dialog"), Is.True);
            Assert.That(HasActive("VersionNotice117"), Is.False);
        }

        // ================================================================== F9: item cells
        /// <summary>The slices of a small framed cell read the master at one scale (a coarser middle was the blurred cross over
        /// the icon), and the picture stands inside the frame.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F9_ItemCellsAreSharpInSixStyles()
        {
            var failures = new List<string>();
            yield return W14Load(W14ShopFixture(true));
            yield return WithShopStyles117(() => Cells("shop", "ShopItem_"));
            var play = NewBoundaryFixture("s2-item-cells");
            play.consumableSlots = app.Config.maxConsumableSlots;
            foreach (var item in app.Config.consumables.Take(app.Config.maxConsumableSlots)) BoundaryItem(play, item.id);
            yield return LoadBoundaryFixture(play);
            ResumeBoundaryFixture();
            Click("StartStage");
            yield return W11Settle();
            yield return WithShopStyles117(() => Cells("play", "Item_"));
            Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(30)));

            IEnumerator Cells(string page, string prefix)
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme); RefreshLayout11();
                    yield return Art073Settle(.3f);
                    yield return FixShot117("f9-items-" + page + "-" + theme);
                    var cells = app.canvas.GetComponentsInChildren<UnityEngine.UI.Button>(false).Where(b => b.name.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
                    if (cells.Length != app.Config.maxConsumableSlots) failures.Add(theme + " " + page + ": " + cells.Length + " cells");
                    foreach (var cell in cells)
                    {
                        var face = (UnityEngine.UI.Image)cell.targetGraphic;
                        string at = theme + " " + page + " " + cell.name;
                        float worst = MiddleSqueeze117(face);
                        if (worst > 1.05f) failures.Add(at + ": a middle slice reads " + worst.ToString("0.0", CultureInfo.InvariantCulture) + " times as many pixels a unit as its corners");
                    }
                }
            }
        }

        /// <summary>How many more master pixels a unit the coarsest slice of a frame reads than its corners.</summary>
        private static float MiddleSqueeze117(UnityEngine.UI.Image image)
        {
            var mesh = image.canvasRenderer.GetMesh();
            var at = mesh.vertices;
            var uv = new List<Vector4>();
            mesh.GetUVs(0, uv);
            var rect = image.sprite.textureRect;
            float density = image.pixelsPerUnit * image.pixelsPerUnitMultiplier, worst = 0;
            Assert.That(at.Length, Is.GreaterThanOrEqualTo(36), image.name + " is drawn in nine slices");
            for (int i = 0; i + 3 < at.Length; i += 4)
            {
                float w = at.Skip(i).Take(4).Max(v => v.x) - at.Skip(i).Take(4).Min(v => v.x), h = at.Skip(i).Take(4).Max(v => v.y) - at.Skip(i).Take(4).Min(v => v.y);
                float u = uv.Skip(i).Take(4).Max(v => v.x) - uv.Skip(i).Take(4).Min(v => v.x), t = uv.Skip(i).Take(4).Max(v => v.y) - uv.Skip(i).Take(4).Min(v => v.y);
                if (w <= 0 || h <= 0) continue;
                // The corners are snapped to whole screen pixels, so allow them half a unit.
                worst = Mathf.Max(worst, u * image.sprite.texture.width / (w + .75f) / density, t * image.sprite.texture.height / (h + .75f) / density);
            }
            return worst;
        }
    }
}
