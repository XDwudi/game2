using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.8 (docs/specs/v118/DEV_PLAN.md, 8): dragging (V1), the lock that comes with 重掷 and 提交 (V2), the guide (V4),
    /// reduced motion (V7) and the pages behind the main screens (DEEP_PAGES 6), on the real screens.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        private Vector2 ScreenCentre118(string name) => V06ScreenRect(FindActive<RectTransform>(name)).center;
        private string[] PoolDice118() => app.Session.State.dice.Select(d => d.dieId).Where(id => HasActive("Die_" + id)).ToArray();

        /// <summary>Carries a control from its middle to a place on the screen; <paramref name="held"/> looks at the page before it is let go.</summary>
        private IEnumerator Carry118(GameObject control, Vector2 to, Action held = null, bool drop = true)
        {
            Vector2 from = V06ScreenRect((RectTransform)control.transform).center;
            var data = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pressPosition = from, position = from, dragging = true, eligibleForClick = true };
            ExecuteEvents.Execute(control, data, ExecuteEvents.beginDragHandler);
            for (int i = 1; i <= 6; i++)
            {
                data.position = Vector2.Lerp(from, to, i / 6f);
                ExecuteEvents.Execute(control, data, ExecuteEvents.dragHandler); yield return null;
            }
            held?.Invoke();
            if (!drop) yield break;
            ExecuteEvents.Execute(control, data, ExecuteEvents.endDragHandler); Canvas.ForceUpdateCanvases();
            yield return Art073Settle(.5f);
        }
        private IEnumerator CarryDie118(string id, Vector2 to, Action held = null, bool drop = true) => Carry118(FindActive<DiePointer>("Die_" + id).gameObject, to, held, drop);

        // ---------------------------------------------------------------- V1: dragging
        /// <summary>V1: a die goes from the pool into the tray, takes the place that is lit, changes places there and goes back; nothing of
        /// it is sent or saved, because a selected die is not locked yet.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_V1_ADieIsCarriedIntoTheTrayAboutItAndBack()
        {
            StartRun("118001"); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle();
            var pool = PoolDice118(); string a = pool[0], b = pool[1], c = pool[2]; Vector2 home = ScreenCentre118("Die_" + a);
            string state = StateJson(); byte[] disk = File.ReadAllBytes(app.SaveLocation); long sequence = app.Session.ActionSequence;
            void Lit(int place)
            {
                Assert.That(app.DragTarget118, Is.EqualTo(place), "the place the die would take");
                var ring = V06ScreenRect(FindActive<RectTransform>("DropSlot118")); var slot = V06ScreenRect(FindActive<RectTransform>("Slot" + place));
                Assert.That(Vector2.Distance(ring.center, slot.center), Is.LessThan(2), "the ring is on that place");
            }
            yield return CarryDie118(a, ScreenCentre118("Slot0"), () => Lit(0)); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { a }));
            Assert.That(HasActive("PoolGap118_" + a) || HasActive("PoolGap118"), Is.True, "its place in the pool stays marked");
            yield return CarryDie118(b, ScreenCentre118("Slot0"), () => Lit(0)); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { b, a }), "in front of the first");
            yield return CarryDie118(c, ScreenCentre118("Slot4"), () => Lit(2)); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { b, a, c }), "no gap: the next free place");
            yield return CarryDie118(b, ScreenCentre118("Slot2"), () => Lit(2)); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { a, c, b }), "about the tray");
            yield return CarryDie118(a, home, () => Assert.That(app.DragTarget118, Is.EqualTo(-1))); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { c, b }), "back to the pool");
            Assert.That(Vector2.Distance(ScreenCentre118("Die_" + a), home), Is.LessThan(2), "to the place it had");
            Assert.That(StateJson(), Is.EqualTo(state)); Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence)); CollectionAssert.AreEqual(disk, File.ReadAllBytes(app.SaveLocation));
        }

        /// <summary>V1: Escape, a lost window and a paused application let go of the die where it came from, from the pool and from the tray.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_V1_ADragThatIsInterruptedChangesNothing()
        {
            StartRun("118002"); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle();
            var pool = PoolDice118(); string kept = pool[0], other = pool[1]; ClickDie(kept); yield return Art073Settle(.5f);
            string state = StateJson(); int sequence = (int)app.Session.ActionSequence;
            foreach (string way in new[] { "escape", "focus", "pause" })
                foreach (string id in new[] { other, kept })
                {
                    Vector2 rest = ScreenCentre118("Die_" + id);
                    yield return CarryDie118(id, ScreenCentre118(id == kept ? "Slot3" : "Slot1"), () => Assert.That(app.DragTarget118, Is.GreaterThanOrEqualTo(0), way), false);
                    if (way == "escape") using (var keyboard = new RoutedKeyboard()) yield return keyboard.Press(UnityEngine.InputSystem.Key.Escape);
                    else app.gameObject.SendMessage(way == "focus" ? "OnApplicationFocus" : "OnApplicationPause", way == "pause", SendMessageOptions.RequireReceiver);
                    yield return Art073Settle(.5f);
                    if (way != "escape") app.gameObject.SendMessage(way == "focus" ? "OnApplicationFocus" : "OnApplicationPause", way == "focus", SendMessageOptions.RequireReceiver);
                    Assert.That(app.DragTarget118, Is.EqualTo(-1), way); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { kept }), way + " " + id);
                    Assert.That(HasActive("DropSlot118") || HasActive("TrayInvite118") || HasActive("DragShadow118"), Is.False, way + ": nothing of the drag is left");
                    Assert.That(Vector2.Distance(ScreenCentre118("Die_" + id), rest), Is.LessThan(2), way + " " + id + " is back"); Assert.That(app.DiceFlying118, Is.False);
                }
            Assert.That(StateJson(), Is.EqualTo(state)); Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence));
        }

        /// <summary>V1: into a full tray a die takes the place of the selected one under it.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_V1_IntoAFullTrayADieReplacesTheOneUnderIt()
        {
            var fixture = NewBoundaryFixture("v118-full"); fixture.dice.Add(DiceFactory.CreateStandard(app.Config, fixture.nextDieSerial++));
            yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture(); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle();
            var pool = PoolDice118(); Assert.That(pool, Has.Length.EqualTo(6)); int capacity = app.Session.State.stage.capacity; Assert.That(capacity, Is.EqualTo(5));
            foreach (string id in pool.Take(5)) { ClickDie(id); yield return null; }
            yield return Art073Settle(.5f); Assert.That(app.Session.PendingIds, Is.EqualTo(pool.Take(5)));
            yield return CarryDie118(pool[5], ScreenCentre118("Slot2"), () => { Assert.That(app.DragTarget118, Is.EqualTo(2)); Assert.That(HasActive("DropSwap118"), Is.True, "the place says 替换"); });
            Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { pool[0], pool[1], pool[5], pool[3], pool[4] })); Assert.That(HasActive("Die_" + pool[2]), Is.True, "the replaced die is in the pool");
        }

        /// <summary>A9: a card carried from the shelf into 我的构筑 is bought; let go elsewhere it goes back. An owned card carried to the
        /// 卖出 plate opens the sale's question and is not sold yet.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_A9_CardsAreBoughtAndSoldByCarryingThem()
        {
            var fixture = W14ShopFixture(false); fixture.gold = 60; yield return W14Load(fixture);
            var offer = app.Session.State.shop.offers.First(o => o.category == "controller" && !o.sold && app.Session.PurchaseError(o.offerId) == null);
            string state = StateJson(); var build = ScreenCentre118("Pause"); // anywhere that is not the build row
            yield return Carry118(FindActive<DiePointer>("Offer_" + offer.offerId).gameObject, build, () => { Assert.That(app.ShelfDragging118, Is.True); Assert.That(HasActive("BuyZone118"), Is.True); });
            Assert.That(app.ShelfDragging118, Is.False); Assert.That(StateJson(), Is.EqualTo(state), "let go over the page: nothing is bought");
            int cards = app.Session.State.controllers.Count; long gold = app.Session.State.gold, price = app.Session.GetOfferPrice(offer);
            yield return Carry118(FindActive<DiePointer>("Offer_" + offer.offerId).gameObject, new Vector2(Screen.width * .2f, Screen.height * .06f)); app.SkipVisual(); yield return WaitForIdle();
            Assert.That(app.Session.State.shop.offers.Single(o => o.offerId == offer.offerId).sold, Is.True); Assert.That(app.Session.State.controllers.Count, Is.EqualTo(cards + 1)); Assert.That(app.Session.State.gold, Is.EqualTo(gold - price));
            string bought = app.Session.State.controllers.Last().instanceId; state = StateJson(); yield return Art073Settle(.4f);
            Vector2 plate = V06ScreenRect(FindActive<RectTransform>("LeaveShop")).center;
            yield return Carry118(FindActive<DiePointer>("Controller_" + bought).gameObject, plate, () => Assert.That(HasActive("SellPlate118"), Is.True));
            Assert.That(HasActive("SellPlate118"), Is.False); Assert.That(HasActive("Dialog"), Is.True, "the sale asks first"); Assert.That(StateJson(), Is.EqualTo(state));
            Click("CloseDialog"); yield return null; Assert.That(StateJson(), Is.EqualTo(state));
        }

        // ---------------------------------------------------------------- V2: one press instead of two
        /// <summary>V2: 重掷 and 提交 with dice selected send the lock first: the same dice are locked, the same faces come up and the same
        /// score is paid as when 锁定 was pressed before (the session's own comparison is SEL_02).</summary>
        [UnityTest, Timeout(180000)] public IEnumerator PLAY_V118_V2_RollAndSubmitLockTheSelectionFirst()
        {
            var results = new List<string[]>();
            foreach (bool two in new[] { false, true })
            {
                if (two) { Click("Pause"); Click("MainMenu"); yield return null; }
                StartRun("118003"); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle();
                var dice = PoolDice118(); long sequence = app.Session.ActionSequence; int rolls = app.Session.State.hand.rollsRemaining;
                ClickDie(dice[0]); ClickDie(dice[2]); yield return Art073Settle(.5f);
                if (two) { Click("Confirm"); yield return WaitForIdle(); }
                Click("Roll"); for (int i = 0; i < 30 && app.Session.ActionSequence < sequence + 2; i++) yield return null;
                app.SkipVisual(); yield return WaitForIdle();
                Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence + 2), "the lock and the roll"); Assert.That(app.Session.State.hand.orderedLockedIds, Is.EqualTo(new[] { dice[0], dice[2] })); Assert.That(app.Session.State.hand.rollsRemaining, Is.EqualTo(rolls - 1));
                var log = app.Session.State.hand.currentResults.Select(ResultKey).ToList();
                ClickDie(dice[1]); ClickDie(dice[3]); yield return Art073Settle(.5f); string expected = app.Session.PreviewSelectionRange()?.minimum?.score;
                if (two) { Click("Confirm"); yield return WaitForIdle(); }
                Click("Submit"); for (int i = 0; i < 30 && app.Session.ActionSequence < sequence + 4; i++) yield return null;
                app.SkipVisual(); yield return WaitForIdle();
                Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence + 4), "the lock and the submission"); Assert.That(app.Session.State.stage.score, Is.EqualTo(expected), "the score shown while the dice were only selected");
                log.Add(app.Session.State.stage.score); results.Add(log.ToArray());
            }
            Assert.That(results[1], Is.EqualTo(results[0]));
        }

        /// <summary>A6: with 单独确认锁定 on, 重掷 and 提交 wait for 锁定 as they did in V1.1.7.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_A6_TheSettingBringsTheSeparateLockBack()
        {
            PlayerPrefs.SetInt(GameApp.ConfirmLocksKey118, 1); yield return LoadBootstrap();
            StartRun("118004"); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); string id = PoolDice118()[0];
            Assert.That(Button("Roll").interactable, Is.True); ClickDie(id); yield return Art073Settle(.4f);
            Assert.That((Button("Roll").interactable, Button("Submit").interactable, Button("Confirm").interactable), Is.EqualTo((false, false, true)));
            Click("Confirm"); yield return WaitForIdle(); Assert.That((Button("Roll").interactable, Button("Submit").interactable), Is.EqualTo((true, true))); Assert.That(app.Session.State.hand.orderedLockedIds, Is.EqualTo(new[] { id }));
        }

        /// <summary>A2: a reorder of the locked dice puts the selection down for the command. When its save fails the selection comes
        /// back once the save went through, and also when the step is given up.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_A2_AReorderWhoseSaveFailsKeepsTheSelection()
        {
            StartRun("118005"); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); var pool = PoolDice118();
            ClickDie(pool[0]); ClickDie(pool[1]); yield return Art073Settle(.5f); Click("Confirm"); app.SkipVisual(); yield return WaitForIdle();
            ClickDie(pool[2]); yield return Art073Settle(.5f); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { pool[2] }));
            string[] order = { pool[0], pool[1] };
            foreach (string way in new[] { "RetrySave", "AbandonPendingSave" })
            {
                using (new FileStream(app.SaveLocation, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    yield return CarryDie118(order[0], ScreenCentre118("Slot1"), () => Assert.That(app.DragTarget118, Is.EqualTo(1)));
                    Assert.That(app.Session.HasPendingSave, Is.True, way + ": the save must fail under the held file"); Assert.That(app.Session.State.hand.orderedLockedIds, Is.EqualTo(order), way);
                }
                Click(way); app.SkipVisual(); yield return WaitForIdle(); yield return Art073Settle(.5f); Assert.That(app.Session.HasPendingSave, Is.False, way);
                if (way == "RetrySave") order = new[] { pool[1], pool[0] };
                Assert.That(app.Session.State.hand.orderedLockedIds, Is.EqualTo(order), way); Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { pool[2] }), way + ": the selection is back");
            }
        }

        /// <summary>A2: with a die selected the line over the locked dice and the action row say that the selection goes first.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_A2_TakingADieBackAsksForTheSelectionToGoFirst()
        {
            StartRun("118006"); W11Apply(W7bUnlockScene(new[] { "C154" }, 3, true)); yield return W11Settle();
            string kept = app.Session.State.hand.orderedLockedIds[0], free = app.Session.State.dice.Select(d => d.dieId).First(id => !app.Session.State.hand.orderedLockedIds.Contains(id));
            Assert.That(W7bText("LockRule"), Is.EqualTo("点一颗已锁定骰子来撤回"));
            ClickDie(free); yield return Art073Settle(.5f); Assert.That(W7bText("LockRule"), Is.EqualTo("已锁定（取消选择后能撤回）"));
            ClickDie(kept); yield return Art073Settle(.3f); Assert.That(W7bText("ActionReason"), Is.EqualTo("要撤回" + GameApp.DieName11(kept) + "，先取消选择"));
            var errors = new List<string>(); foreach (string name in new[] { "LockRule", "ActionReason" }) VisibleText115(FindActive<TextMeshProUGUI>(name), name);
            Click("Clear"); yield return Art073Settle(.5f); Assert.That(app.UnlockPick111, Is.EqualTo(kept)); Assert.That((W7bButtonText("Confirm"), Button("Confirm").interactable), Is.EqualTo(("免费撤回", true)));
        }

        /// <summary>B4: back in the menu nothing of the run moves over the page, the banner of a new stage included.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_B4_TheMenuEndsTheBannerOfTheStage()
        {
            StartRun("118007"); Click("StartStage"); yield return null; Assert.That(HasActive("StageBanner118"), Is.True, "the banner of the stage");
            Click("Pause"); Click("MainMenu"); Assert.That(HasActive("StageBanner118"), Is.False); yield return null; Assert.That(HasActive("StageBanner118"), Is.False);
        }

        // ---------------------------------------------------------------- V4: the guide
        private IEnumerator NewPlayer118(string seed)
        {
            PlayerPrefs.SetInt("art07.guideSeen", 0); PlayerPrefs.DeleteKey(GameApp.TipsKey118); yield return LoadBootstrap();
            StartRun(seed); Click("StartStage"); yield return Art073Settle(.6f);
        }
        private IEnumerator GuideAt118(int step)
        {
            double limit = Time.realtimeSinceStartupAsDouble + 6; while (app.GuideStep118 != step && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Assert.That(app.GuideStep118, Is.EqualTo(step), "guide step"); yield return Art073Settle(.3f);
            var bubble = V06ScreenRect(FindActive<RectTransform>("FirstRunGuide")); Assert.That(Inside115(bubble, new Rect(0, 0, Screen.width, Screen.height)), Is.True, "step " + step + ": the bubble is on the screen");
            var errors = new List<string>(); WholeTexts117(FindActive<RectTransform>("FirstRunGuide"), "guide " + step, errors); Assert.That(errors, Is.Empty, string.Join("\n", errors));
            // What the step points at stays clear of the bubble.
            foreach (var ring in app.GuideLayer118.GetComponentsInChildren<RectTransform>(false).Where(r => r.name.StartsWith("GuideRing118_", StringComparison.Ordinal)))
                Assert.That(bubble.Overlaps(V06ScreenRect(ring)), Is.False, "step " + step + ": the bubble covers " + ring.name);
        }

        /// <summary>V4: a new player who does what the guide says clears the first stage and buys a first card; every step comes in order.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V118_V4_TheGuideLeadsToTheFirstCard()
        {
            yield return NewPlayer118("118011");
            yield return GuideAt118(GameApp.GuideTarget118); Click("GuideNext118");
            yield return GuideAt118(GameApp.GuideRoll118); Click("Roll"); app.SkipVisual(); yield return WaitForIdle();
            yield return GuideAt118(GameApp.GuidePick118);
            for (int i = 0; i < 5 && app.GuideStep118 == GameApp.GuidePick118; i++)
            {
                var wanted = app.Session.State.hand.currentResults.Where(r => !app.Session.PendingIds.Contains(r.dieId)).GroupBy(r => r.currentPip).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First();
                var kept = app.Session.State.hand.currentResults.Where(r => app.Session.PendingIds.Contains(r.dieId)).Select(r => r.currentPip).Distinct().ToArray();
                var next = app.Session.State.hand.currentResults.FirstOrDefault(r => !app.Session.PendingIds.Contains(r.dieId) && (kept.Length == 0 ? r.currentPip == wanted.Key : r.currentPip == kept[0]));
                Assert.That(next, Is.Not.Null, "the guide asks for a die that is there"); ClickDie(next.dieId); yield return Art073Settle(.4f);
            }
            yield return GuideAt118(GameApp.GuideReroll118); Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); yield return Art073Settle(.4f); app.SkipVisual(); yield return WaitForIdle();
            yield return GuideAt118(GameApp.GuideSubmit118); Click("Submit"); yield return Art073Settle(.4f); app.SkipVisual(); yield return WaitForIdle();
            if (app.Session.State.phase == "HandReady") { yield return GuideAt118(GameApp.GuideScore118); Click("GuideNext118"); yield return Art073Settle(.3f); Assert.That(app.GuideStep118, Is.EqualTo(-1), "then it is quiet until the shop"); }
            yield return PlayToShop118();
            yield return GuideAt118(GameApp.GuideBuy118);
            var offer = app.Session.State.shop.offers.First(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId) && app.Session.PurchaseError(o.offerId) == null);
            yield return Carry118(FindActive<DiePointer>("Offer_" + offer.offerId).gameObject, new Vector2(Screen.width * .2f, Screen.height * .06f)); app.SkipVisual(); yield return WaitForIdle();
            Assert.That(app.Session.State.controllers, Has.Count.EqualTo(1)); yield return Art073Settle(.3f);
            Assert.That(app.GuideStep118, Is.EqualTo(-1)); Assert.That(PlayerPrefs.GetInt("art07.guideSeen"), Is.EqualTo(1)); Assert.That(PlayerPrefs.GetInt(GameApp.TipsKey118), Is.LessThan(GameApp.TipsAll118), "the tips still come, once each");
        }
        private IEnumerator PickWhatTheGuideWants118()
        {
            var wanted = app.Session.State.hand.currentResults.GroupBy(r => r.currentPip).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).First().Select(r => r.dieId).ToArray();
            foreach (string id in wanted.Length > 1 ? wanted : wanted.Take(1)) { ClickDie(id); yield return Art073Settle(.4f); }
        }
        /// <summary>V4: whoever throws again without keeping a die is asked for dice once more, not sent to a button that cannot be pressed.</summary>
        [UnityTest, Timeout(180000)] public IEnumerator PLAY_V118_V4_TheGuideAsksAgainWhenNoDieWasKept()
        {
            yield return NewPlayer118("118012"); yield return GuideAt118(GameApp.GuideTarget118); Click("GuideNext118");
            yield return GuideAt118(GameApp.GuideRoll118); Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); yield return GuideAt118(GameApp.GuidePick118);
            while (app.Session.State.hand.rollsRemaining > 0)
            {
                Click("Roll"); yield return null; app.SkipVisual(); yield return WaitForIdle();
                yield return GuideAt118(GameApp.GuidePick118); Assert.That(FindActive<TextMeshProUGUI>("GuideBody").text, Does.Contain("拖进提交栏")); Assert.That(Button("Submit").interactable, Is.False);
            }
            yield return PickWhatTheGuideWants118();
            yield return GuideAt118(GameApp.GuideSubmit118); Assert.That(Button("Submit").interactable, Is.True, "the button the guide points at");
        }
        /// <summary>V4 with A6: with 单独确认锁定 on, the guide sends the player to 锁定 before 重掷 and before 提交.</summary>
        [UnityTest, Timeout(180000)] public IEnumerator PLAY_V118_V4_TheGuideLocksFirstWithTheSetting()
        {
            PlayerPrefs.SetInt(GameApp.ConfirmLocksKey118, 1);
            yield return NewPlayer118("118013"); yield return GuideAt118(GameApp.GuideTarget118); Click("GuideNext118");
            yield return GuideAt118(GameApp.GuideRoll118); Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); yield return GuideAt118(GameApp.GuidePick118);
            yield return PickWhatTheGuideWants118();
            yield return GuideAt118(GameApp.GuideReroll118); Assert.That(FindActive<TextMeshProUGUI>("GuideBody").text, Does.Contain("锁定"));
            Assert.That((Button("Roll").interactable, Button("Confirm").interactable), Is.EqualTo((false, true))); Click("Confirm"); app.SkipVisual(); yield return WaitForIdle(); yield return Art073Settle(.4f);
            yield return GuideAt118(GameApp.GuideReroll118); Assert.That(FindActive<TextMeshProUGUI>("GuideBody").text, Does.Contain("再掷一次")); Assert.That(Button("Roll").interactable, Is.True);
        }
        /// <summary>Plain play from a hand to the shop: all dice in, submitted, until the stage is cleared.</summary>
        private IEnumerator PlayToShop118()
        {
            for (int i = 0; i < 40 && app.Session.State.phase != "Shop"; i++)
            {
                var s = app.Session.State; Assert.That(s.phase, Is.Not.EqualTo("RunFailed"), "the seed clears the first stage");
                if (s.phase == "HandReady") Assert.That(app.Send(new SessionCommand { kind = CommandKind.Roll }).accepted, Is.True);
                else if (s.phase == "Selecting" && s.stage.qualified && s.hand.orderedLockedIds.Count == 0 && HasActive("EndStage") && Button("EndStage").interactable) Click("EndStage");
                else if (s.phase == "Selecting")
                {
                    int free = s.stage.capacity - s.hand.orderedLockedIds.Count;
                    foreach (string id in PoolDice118().Where(id => !s.hand.orderedLockedIds.Contains(id)).Take(free)) if (!app.Session.PendingIds.Contains(id)) ClickDie(id);
                    yield return null; Click("Submit"); yield return null;
                }
                else if (s.phase == "StageSettlement") app.Send(new SessionCommand { kind = CommandKind.Continue });
                yield return null; app.SkipVisual(); yield return WaitForIdle(); app.SkipVisual(); yield return WaitForIdle();
            }
            Assert.That(app.Session.State.phase, Is.EqualTo("Shop")); yield return Art073Settle(.8f);
        }

        /// <summary>C: the first pressure stage's tip compares two choices: both are lit, and the bubble covers neither.</summary>
        [UnityTest, Timeout(120000)] public IEnumerator PLAY_V118_C_ThePressureTipCoversNeitherChoice()
        {
            bool clean = GameApp.CleanCapture11; GameApp.CleanCapture11 = true; // the guide is quiet in a debug workspace otherwise
            try
            {
                var fixture = ShopAfterStage10(0); yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture(); yield return WaitForIdle();
                PlayerPrefs.SetInt(GameApp.TipsKey118, GameApp.TipsAll118 & ~GameApp.TipPressure118);
                Click("LeaveShop"); yield return WaitForIdle(); yield return Art073Settle(.6f);
                Assert.That(FindActive<TextMeshProUGUI>("GuideBody").text, Does.Contain("高压挑战"));
                var bubble = V06ScreenRect(FindActive<RectTransform>("FirstRunGuide")); var rings = app.GuideLayer118.GetComponentsInChildren<RectTransform>(false).Where(r => r.name.StartsWith("GuideRing118_", StringComparison.Ordinal)).Select(V06ScreenRect).ToArray();
                foreach (string choice in new[] { "Normal", "Risk" })
                {
                    var place = V06ScreenRect((RectTransform)Button(choice).transform);
                    Assert.That(bubble.Overlaps(place), Is.False, "the bubble covers " + choice); Assert.That(rings.Any(ring => Inside115(place, ring)), Is.True, choice + " is lit");
                }
                Click("GuideNext118"); yield return Art073Settle(.3f); Assert.That(HasActive("FirstRunGuide"), Is.False); Assert.That(PlayerPrefs.GetInt(GameApp.TipsKey118), Is.EqualTo(GameApp.TipsAll118));
            }
            finally { GameApp.CleanCapture11 = clean; }
        }

        /// <summary>The tray's words in the six styles: every line whole, the hand's on one line, and from the second hand of a stage on all of
        /// them clear of 上一手明细, with no glass die, one and two.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V118_S_TheHandLinesStayWholeAndClearOfTheLastHandButton()
        {
            PlayerPrefs.SetInt("reduced", 1); yield return LoadBootstrap(); StartRun("118021"); var errors = new List<string>();
            yield return WithShopStyles117(Run); Assert.That(errors, Is.Empty, string.Join("\n", errors));
            IEnumerator Run()
            {
                // V1.1.9 (A): the longest hand too, a full house with a straight in eight dice.
                foreach (var (glass, longest) in new[] { (0, false), (1, false), (2, false), (0, true), (2, true) })
                {
                    var scene = longest ? W11Scene(new string[0], new[] { 1, 2, 3, 4, 5, 5, 5, 1 }, "bbbbbrbb", 8, true, target: "999999", capacity: 8) : W11Scene(new string[0], new[] { 1, 2, 3, 4, 5, 5 }, "bbbbbr", 6, true, target: "999999", capacity: 6);
                    for (int i = 0; i < glass; i++) { scene.dice[i].isGlass = true; scene.randomOverrides.Add(new DebugRandomOverride { kind = "Glass", sourceId = scene.dice[i].dieId, value = "keep" }); }
                    W11Apply(scene); yield return W11Settle(); Assert.That(FindActive<TextMeshProUGUI>("Hand").text, longest ? Does.Contain("三条带一对＋顺子") : Does.StartWith("顺子，按一对＋顺子算\n混色")); yield return Look("first hand", glass, false);
                    var submit = app.Send(new SessionCommand { kind = CommandKind.Submit }); Assert.That(submit.accepted, Is.True, submit.error); app.SkipVisual(); yield return W11Settle();
                    Assert.That(app.Session.State.phase, Is.EqualTo("HandReady"));
                    var roll = app.Send(new SessionCommand { kind = CommandKind.Roll }); Assert.That(roll.accepted, Is.True, roll.error); app.SkipVisual(); yield return W11Settle();
                    Assert.That(app.Session.SelectPending(app.Session.State.dice.Select(d => d.dieId).ToArray()), Is.True);
                    var locks = app.Send(new SessionCommand { kind = CommandKind.ConfirmLocks }); Assert.That(locks.accepted, Is.True, locks.error); app.SkipVisual(); yield return W11Settle();
                    yield return Look("second hand", glass, true);
                }
            }
            IEnumerator Look(string when, int glass, bool second)
            {
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); yield return NoToast117(); Canvas.ForceUpdateCanvases();
                    var hand = FindActive<TextMeshProUGUI>("Hand"); hand.ForceMeshUpdate(); string scope = theme + ", " + when + ", " + glass + " glass: '" + hand.text.Replace("\n", " / ") + "'";
                    Assert.That(HasActive("PreviousSubmission"), Is.EqualTo(second), scope); Assert.That(HasActive("LockRule"), Is.True, scope);
                    if (hand.text.Contains("会碎") != glass > 0) errors.Add(scope + " tells of the glass wrongly");
                    if (hand.textInfo.lineCount != hand.text.Split('\n').Length) errors.Add(scope + " breaks a line at " + hand.fontSize);
                    if (hand.fontSize * hand.rectTransform.lossyScale.y < 13 - .01f) errors.Add(scope + " is too small");
                    var drawn = hand.textInfo.characterInfo.Take(hand.textInfo.characterCount).Where(c => c.isVisible).ToArray(); var box = new Vector3[4]; hand.rectTransform.GetWorldCorners(box);
                    float unit = hand.rectTransform.lossyScale.y, foot = drawn.Min(c => hand.transform.TransformPoint(c.bottomLeft).y), head = drawn.Max(c => hand.transform.TransformPoint(c.topLeft).y), right = drawn.Max(c => hand.transform.TransformPoint(c.topRight).x);
                    if (right > box[2].x + unit) errors.Add(scope + " leaves its box");
                    var above = new Vector3[4]; FindActive<TextMeshProUGUI>("LockRule").rectTransform.GetWorldCorners(above); if (head > above[0].y + 2 * unit) errors.Add(scope + " touches the lock's rule");
                    if (!second) continue;
                    var button = new Vector3[4]; ((RectTransform)Button("PreviousSubmission").transform).GetWorldCorners(button);
                    if (foot < button[1].y + 3 * unit) errors.Add(scope + " comes within " + (foot - button[1].y) / unit + " units of the button");
                }
            }
        }

        /// <summary>V4: 跳过教程 ends the guide on any step, tips included, and it stays away in the next run.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V118_V4_TheGuideIsLeftOnAnyStep()
        {
            for (int leave = GameApp.GuideTarget118; leave <= GameApp.GuidePick118; leave++)
            {
                yield return NewPlayer118("11802" + leave); yield return GuideAt118(GameApp.GuideTarget118);
                if (leave >= GameApp.GuideRoll118) { Click("GuideNext118"); yield return GuideAt118(GameApp.GuideRoll118); }
                if (leave >= GameApp.GuidePick118) { Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); yield return GuideAt118(GameApp.GuidePick118); }
                Click("DismissGuide"); yield return Art073Settle(.4f); Assert.That(app.GuideStep118, Is.EqualTo(-1)); Assert.That(HasActive("FirstRunGuide"), Is.False);
                Assert.That((PlayerPrefs.GetInt("art07.guideSeen"), PlayerPrefs.GetInt(GameApp.TipsKey118)), Is.EqualTo((1, GameApp.TipsAll118)));
                Click("Pause"); Click("MainMenu"); yield return null;
            }
        }

        // ---------------------------------------------------------------- V7: reduced motion
        /// <summary>V7: with 减少动态 on a die stands in its place at once, a carried die sits under the pointer without lag or tilt, and no coin,
        /// banner, card or ring moves over the page.</summary>
        [UnityTest, Timeout(180000)] public IEnumerator PLAY_V118_V7_ReducedMotionMovesNothing()
        {
            PlayerPrefs.SetInt("reduced", 1); yield return LoadBootstrap(); StartRun("118005"); Click("StartStage"); yield return null;
            Assert.That(app.canvas.GetComponentsInChildren<BannerMotion118>(false).Any(b => b.Playing), Is.False, "the stage's banner does not travel");
            Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); var pool = PoolDice118();
            ClickDie(pool[0]); Assert.That(app.DiceFlying118, Is.False, "no flight into the tray");
            yield return CarryDie118(pool[1], ScreenCentre118("Slot1"), () => Assert.That(app.DragTarget118, Is.EqualTo(1))); Assert.That(app.DiceFlying118, Is.False);
            Assert.That(app.Session.PendingIds, Is.EqualTo(new[] { pool[0], pool[1] }));
            yield return PlayToShop118(); Assert.That(app.canvas.GetComponentsInChildren<CoinFlight118>(false), Is.Empty, "no coins fly");
            Assert.That(app.canvas.GetComponentsInChildren<CardShake118>(false).Any(c => c.Playing), Is.False);
        }

        // ---------------------------------------------------------------- the pages behind the main screens
        /// <summary>DEEP_PAGES 6: the five pages of the handbook, 指定升级, 自选改造 and the details of a card and an item, in the six styles of this
        /// window: every word whole, inside its panel, uncovered, at least 13 pixels high and at 4.5:1; every control at least 40 pixels.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V118_DP_TheDeepPagesAreWholeAndReadableInSixStyles()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>(); var readings = new List<Reading117>();
            yield return WithShopStyles117(Run); WriteReadings117("contrast-v118-pages.txt", readings);
            errors.AddRange(readings.Where(r => r.ratio < GameApp.MinContrast11).Select(r => r.scope + ": " + r.name + " '" + r.text + "' reads at " + Two117(r.ratio)));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            IEnumerator Run()
            {
                var fixture = W14ShopFixture(false); fixture.gold = 99; foreach (var hand in fixture.handLevels) hand.level = 2; BoundaryItem(fixture, "I13"); fixture.controllers.Add(BoundaryController(fixture, "C41")); fixture.controllers.Add(BoundaryController(fixture, "C52", "mult2"));
                yield return W14Load(fixture); string state = StateJson();
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); yield return NoToast117();
                    foreach (string tab in new[] { "HandbookHands", "HandbookColors", "HandbookRules09", "HandbookDice118", "HandbookStars116" })
                    {
                        if (!HasActive("Dialog")) Click("Handbook"); Click(tab); yield return DeepPage118(theme + " " + tab, readings, errors);
                    }
                    Click("CloseDialog"); yield return null;
                    foreach (string open in new[] { "Study", "CustomUpgrade111", "Controller_" + fixture.controllers.Last().instanceId, "ShopItem_" + fixture.inventory.Last().instanceId, "Offer_" + fixture.shop.offers.First(o => o.category == "controller").offerId })
                    {
                        Click(open); yield return DeepPage118(theme + " " + open.Split('_')[0], readings, errors); Click("CloseDialog"); yield return null;
                    }
                }
                Assert.That(StateJson(), Is.EqualTo(state), "reading changes nothing");
            }
        }
        /// <summary>Everything that is wholly shown of the open page: its words, its controls, its contrast (V1.1.9: used by the pages of the goods too).</summary>
        private IEnumerator DeepPage118(string scope, List<Reading117> readings, List<string> errors)
        {
            {
                yield return Settle116(true, true); yield return Art073Settle(.3f); var dialog = FindActive<RectTransform>("Dialog"); var order = app.canvas.GetComponentsInChildren<Graphic>(false); Canvas.ForceUpdateCanvases();
                // A list that scrolls shows a part of itself: only what lies wholly in it is looked at.
                bool Shown(Component c)
                {
                    var list = c.GetComponentInParent<ScrollRect>(); if (list == null) return true;
                    var view = list.viewport != null ? list.viewport : (RectTransform)list.transform; return Inside115(V06ScreenRect((RectTransform)c.transform), V06ScreenRect(view));
                }
                var texts = dialog.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.isActiveAndEnabled && t.color.a > .05f && !string.IsNullOrWhiteSpace(t.text) && Shown(t)).ToArray();
                foreach (var text in texts)
                {
                    W13GlyphCheck(text, scope, order, errors); float px = text.fontSize * text.rectTransform.lossyScale.y;
                    if (px < 13 - .01f) errors.Add(scope + ": " + text.name + " '" + text.text + "' is " + px + " px");
                    // A title is printed in one font: a character the style's font was not given shows in the plain one beside the others.
                    if (UiKit.TitleFont == null || text.font != UiKit.TitleFont) continue;
                    var other = text.textInfo.characterInfo.Take(text.textInfo.characterCount).Where(c => c.isVisible && c.character >= 0x4E00 && c.fontAsset != text.font).Select(c => c.character).ToArray();
                    if (other.Length > 0) errors.Add(scope + ": " + text.name + " '" + text.text + "' has " + new string(other) + " in another font");
                }
                foreach (var button in dialog.GetComponentsInChildren<UnityEngine.UI.Button>(false).Where(Shown))
                {
                    var hit = ExtraBounds07((RectTransform)button.transform); if (hit.width < 39.9f || hit.height < 39.9f) errors.Add(scope + ": " + button.name + " is " + hit.size);
                }
                yield return Measure117(scope, texts, readings);
            }
        }
    }
}
