using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;

namespace DiceCraft.Tests
{
    public sealed class V05SessionTests : SessionTestSupport
    {
        private sealed class FaultStore : ISaveStore
        {
            public bool fail = true;
            public RunState attempted;
            public int writes;
            public void Save(RunState snapshot) { writes++; attempted = snapshot.Clone(); if (fail) throw new IOException("Injected v05 write failure"); }
        }

        private GameSession Qualified(params string[] controllers)
        {
            var s = Selecting(new[] { 4, 4, 4, 4, 4 }, new[] { "red", "red", "red", "red", "red" }, controllers);
            Do(s, CommandKind.Submit);
            Assert.That(s.State.stage.qualified, Is.True);
            Assert.That(s.State.phase, Is.EqualTo("HandReady"));
            return s;
        }

        private string EnchantedOffer(RunState state, string id, string enchantment)
        {
            string offer = PutOffer(state, "controller", id);
            state.shop.offers.Single(o => o.offerId == offer).controller.enchantmentId = enchantment;
            return offer;
        }

        [Test] public void V05_QualifiedDoesNotPayOrCreateShopAndReadQuotesArePure()
        {
            var s = Qualified("C01"); var before = s.State;
            Assert.That(before.gold, Is.EqualTo(1)); Assert.That(before.shop, Is.Null); Assert.That(before.stage.settled, Is.False);
            Assert.That(before.stage.remainingSubmissions, Is.EqualTo(2)); Assert.That(before.stage.submissionOrdinal, Is.EqualTo(1));
            for (int i = 0; i < 25; i++)
            {
                var quote = s.PreviewStageSettlement(); Assert.That(quote.goldAfter, Is.EqualTo(8)); quote.goldAfter = 99999;
            }
            AssertUnchanged(before, s.State); Assert.That(s.State.stage.submissionOrdinal, Is.EqualTo(1));
            Do(s, CommandKind.EndStage); Assert.That(s.State.gold, Is.EqualTo(8));
        }

        [Test] public void V05_ContinueAfterQualifiedKeepsOrdinalAndPaysOnlyRemainingAtEnd()
        {
            var s = Qualified("C07"); int score = (int)ExactScoreMath.Parse(s.State.stage.score);
            Do(s, CommandKind.Roll); Lock(s, "D001"); Do(s, CommandKind.Submit);
            Assert.That(s.State.stage.qualified, Is.True); Assert.That(s.State.gold, Is.EqualTo(0));
            Assert.That(s.State.stage.submissionOrdinal, Is.EqualTo(2)); Assert.That(ExactScoreMath.Parse(s.State.stage.score) > score, Is.True);
            Assert.That(s.State.lastEffects.Any(e => e.sourceId == "C07"), Is.False);
            Do(s, CommandKind.EndStage); Assert.That(s.State.gold, Is.EqualTo(6));
        }

        [Test] public void V05_EndStageWithLockedHandDoesNotSubmitOrRevertUsedActions()
        {
            var s = Qualified("C38"); Do(s, CommandKind.Roll); Lock(s, "D002");
            var before = s.State; var command = Command(s, CommandKind.EndStage);
            Assert.That(s.Execute(command).accepted, Is.True); var after = s.State;
            Assert.That(after.stage.score, Is.EqualTo(before.stage.score)); Assert.That(after.stage.remainingSubmissions, Is.EqualTo(2));
            Assert.That(after.stage.submissionOrdinal, Is.EqualTo(1)); Assert.That(after.diceRngState, Is.EqualTo(before.diceRngState));
            Assert.That(after.dice.Select(d => d.dataRevision), Is.EqualTo(before.dice.Select(d => d.dataRevision)));
            Assert.That(after.lastEffects.Any(e => e.sourceId == "C38"), Is.False);
            Assert.That(s.Execute(command).duplicate, Is.True); AssertUnchanged(after, s.State);
            var duplicate = Command(s, CommandKind.EndStage); Assert.That(s.Execute(duplicate).accepted, Is.False);
        }

        [Test] public void V05_EndStageRejectsUnqualifiedPendingBusyAndSavePending()
        {
            var unqualified = Ready(); Assert.That(unqualified.CanEndStage, Is.False); Assert.That(unqualified.Execute(Command(unqualified, CommandKind.EndStage)).accepted, Is.False);
            var s = Qualified(); Do(s, CommandKind.Roll); s.TogglePending("D001");
            Assert.That(s.CanEndStage, Is.False); Assert.That(s.Execute(Command(s, CommandKind.EndStage)).accepted, Is.False);
            s.ClearPending(); s.Busy = true; Assert.That(s.CanEndStage, Is.False); Assert.That(s.Execute(Command(s, CommandKind.EndStage)).accepted, Is.False);
            s.Busy = false; Assert.That(s.CanEndStage, Is.True);
            var store = new FaultStore(); s = new GameSession(cfg, store, s.State); var command = Command(s, CommandKind.EndStage);
            Assert.That(s.Execute(command).pendingSave, Is.True); Assert.That(s.CanEndStage, Is.False); Assert.That(s.State.gold, Is.EqualTo(0));
            long expected = store.attempted.gold; store.fail = false; Assert.That(s.RetrySave().accepted, Is.True);
            Assert.That(s.State.gold, Is.EqualTo(expected)); Assert.That(store.writes, Is.EqualTo(2)); Assert.That(s.Execute(command).duplicate, Is.True);
        }

        [Test] public void V05_FinalSubmissionAutoEndsAlreadyQualifiedStage()
        {
            var s = Qualified();
            for (int i = 0; i < 2; i++) { Do(s, CommandKind.Roll); Lock(s, "D001"); Do(s, CommandKind.Submit); }
            Assert.That(s.State.phase, Is.EqualTo("StageSettlement")); Assert.That(s.State.stage.remainingSubmissions, Is.Zero);
            Assert.That(s.State.lastStageSettlement.unusedSubmissionReward, Is.Zero); Assert.That(s.State.gold, Is.EqualTo(5));
        }

        [TestCase(false, 112)] [TestCase(true, 112)] public void V05_InterestCapsPrincipalNotBalance(bool pig, int goldAfter)
        {
            var s = Qualified(pig ? new[] { "C01" } : Array.Empty<string>()); s = Edit(s, x => x.gold = 100);
            var preview = s.PreviewStageSettlement(); Assert.That(preview.interestPrincipal, Is.EqualTo(25)); Assert.That(preview.interest, Is.EqualTo(5)); Assert.That(preview.goldAfter, Is.EqualTo(goldAfter));
            Do(s, CommandKind.EndStage); Assert.That(s.State.gold, Is.EqualTo(goldAfter));
        }

        [Test] public void V05_QualifiedI06AddsRewardAndRestoreDoesNotPay()
        {
            string item = null; var s = Edit(Qualified(), x => item = AddItem(x, "I06"));
            Do(s, CommandKind.UseItem, c => c.itemInstanceId = item); var before = s.State;
            for (int i = 0; i < 5; i++) s = new GameSession(cfg, new MemorySaveStore(), s.State);
            AssertUnchanged(before, s.State); Assert.That(s.State.stage.qualified, Is.True);
            Do(s, CommandKind.EndStage); Assert.That(s.State.gold, Is.EqualTo(8));
        }

        [TestCase(false)] [TestCase(true)] public void V05_AllGlassLostAfterQualificationUsesSingleSettlementAndFinalPriority(bool final)
        {
            var s = Qualified(); uint rng = 1; while (new GameRng(rng).NextIndex(100) >= cfg.glassBreakPercent) rng++;
            s = Edit(s, x => {
                x.dice.RemoveRange(1, x.dice.Count - 1); x.hand.currentResults.RemoveRange(1, x.hand.currentResults.Count - 1);
                x.dice[0].isGlass = true; x.effectRngState = rng;
                if (final) { x.stage.stageIndex = 23; x.stage.stageId = cfg.stages[23].stageId; }
            });
            // p1.1.1 section 7.3: a roll no longer breaks glass. The last glass die breaks after it is submitted; the
            // stage was already qualified, so it settles once (one more submission used) and the settlement decides what follows.
            Do(s, CommandKind.Roll); Assert.That(s.State.phase, Is.EqualTo("Selecting")); Assert.That(s.State.dice.Count, Is.EqualTo(1), "rolling never breaks glass");
            Lock(s, "D001"); var submitted = Do(s, CommandKind.Submit);
            Assert.That(submitted.receipt.effects.Count(e => e.kind == "DieBroken"), Is.EqualTo(1)); Assert.That(submitted.receipt.settlement, Is.Not.Null);
            Assert.That(s.State.phase, Is.EqualTo("StageSettlement")); Assert.That(s.State.dice, Is.Empty);
            Assert.That(s.State.lastStageSettlement.remainingSubmissions, Is.EqualTo(1)); var after = s.State;
            Do(s, CommandKind.Continue); Assert.That(s.State.phase, Is.EqualTo(final ? "RunWon" : "RunFailed")); Assert.That(s.State.gold, Is.EqualTo(after.gold));
        }

        [Test] public void V05_BudgetsAndCapacityUseIndependentControllerRules()
        {
            var s = Edit(New(), x => { Equip(x, "C01", "C02", "C03", "C21", "C22"); x.controllers[0].enchantmentId = "submit1"; x.controllers[1].enchantmentId = "submit1"; x.controllers[2].enchantmentId = "roll1"; x.controllers[3].enchantmentId = "roll1"; }); Do(s, CommandKind.StartStage);
            Assert.That(s.State.stage.remainingSubmissions, Is.EqualTo(5)); Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(5));
            Assert.That(s.State.stage.capacity, Is.EqualTo(8)); Assert.That(s.State.dice.Count, Is.EqualTo(5));
            s = Ready("C21", "C22", "C09"); Assert.That(s.State.stage.capacity, Is.EqualTo(7));
        }

        [Test] public void V05_C26ThenC38LeavesFiveRedOneBlueAndScoreFrozen()
        {
            var s = Selecting(new[] { 2 }, new[] { "blue" }, new[] { "C26", "C38" });
            s = Edit(s, x => { x.hand.currentResults[0].currentFaceId = "F02"; foreach (var c in x.controllers) c.enchantmentId = "base10"; });
            var expected = s.PreviewScore(); var before = s.State;
            // p1.1.1: besides the two dye effects the preview lists one FaceCultivated per rewritten face: C26 repaints the five
            // faces that are not red (F01 was made blue by the fixture), C38 then repaints the up face F02 blue.
            for (int i = 0; i < 5; i++)
            {
                var effects = s.PreviewSubmissionEffects();
                Assert.That(effects.Count(e => e.kind != "FaceCultivated"), Is.EqualTo(2));
                Assert.That(effects.Where(e => e.kind == "FaceCultivated").Select(e => e.sourceId), Is.EqualTo(new[] { "C26", "C26", "C26", "C26", "C26", "C38" }));
            }
            AssertUnchanged(before, s.State); Do(s, CommandKind.Submit);
            var die = s.State.dice[0]; Assert.That(die.faces.Count(f => f.baseColor == "red"), Is.EqualTo(5)); Assert.That(die.faces[1].baseColor, Is.EqualTo("blue"));
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo(expected.score)); Assert.That(expected.enchantBaseCount, Is.EqualTo(2));
        }

        [TestCase(1)] [TestCase(6)] public void V05_GrowthShrinkCancelBeforeSingleClampAtBothBoundaries(int pip)
        {
            var s = Selecting(new[] { 2, 3 }, controllers: new[] { "C36", "C37" });
            s = Edit(s, x => { foreach (var d in x.dice) d.faces[0].permanentPip = pip; foreach (var c in x.controllers) c.enchantmentId = "base10"; });
            var expected = s.PreviewScore(); Do(s, CommandKind.Submit);
            Assert.That(s.State.dice.Select(d => d.faces[0].permanentPip), Is.EqualTo(new[] { pip, pip }));
            Assert.That(expected.enchantBaseCount, Is.EqualTo(2)); Assert.That(s.State.lastEffects.Count(e => e.kind == "FaceValueChanged"), Is.EqualTo(2));
        }

        [Test] public void V05_CopyThenGrowthUsesCopiedTargetFaceValueAndSourceIsIndependent()
        {
            var s = Selecting(new[] { 1, 2 }, new[]{"red","blue"}, new[] { "C07", "C36", "C38" });
            s = Edit(s, x => { x.hand.currentResults[1].currentFaceId = "F02"; x.dice[0].faces[1].permanentPip = 4; x.dice[0].faces[1].baseColor = "red"; x.dice[1].faces[1].permanentPip = 1; });
            Do(s, CommandKind.Submit); var state = s.State;
            Assert.That(state.dice[1].faces[1].permanentPip, Is.EqualTo(5)); Assert.That(state.dice[0].faces[1].permanentPip, Is.EqualTo(4));
            Assert.That(state.dice[0].faces[0].baseColor, Is.EqualTo("blue")); Assert.That(state.dice[1].faces[0].baseColor, Is.EqualTo("red"));
            // p1.1.1: the rewrites run in the same order; the FaceCultivated records of each step follow it and are left out here.
            Assert.That(state.lastEffects.Where(e => e.kind != "FaceCultivated" && e.kind != "HandRecordBroken").Select(e => e.sourceId), Is.EqualTo(new[] { "C07", "C36", "C36", "C38", "C38" }));
            Assert.That(state.lastEffects.Where(e => e.kind == "FaceCultivated").Select(e => e.sourceId).Distinct(), Is.EqualTo(new[] { "C07", "C36", "C38" }));
        }

        [Test] public void V05_RemoteGrowthChangesFrozenPhysicalFaceAndNeverOverridePip()
        {
            var s = Selecting(new[] { 6, 5 }, controllers: new[] { "C36" });
            s = Edit(s, x => { foreach (var r in x.hand.currentResults) { r.currentFaceId = "F02"; r.remoteOverride = true; } });
            Do(s, CommandKind.Submit); Assert.That(s.State.dice.Select(d => d.faces[1].permanentPip), Is.EqualTo(new[] { 3, 3 }));
            Assert.That(s.State.lastSubmission.breakdown.effectivePips, Is.EqualTo(new[] { 6, 5 }));
        }

        [TestCase("I04")] [TestCase("I05")] public void V05_BiasItemRequiresFutureLegalRollOnMatchingUnlockedDie(string id)
        {
            string item = null; var s = Edit(Selecting(new[] { 1, 2 }, lockedCount: 1), x => item = AddItem(x, id));
            var command = Command(s, CommandKind.UseItem); command.itemInstanceId = item; var before = s.State;
            Assert.That(s.Execute(command).accepted, Is.False); AssertUnchanged(before, s.State);
            s = Edit(s, x => { x.hand.rollsRemaining = 1; foreach (var f in x.dice[1].faces) f.permanentPip = 3; });
            command = Command(s, CommandKind.UseItem); command.itemInstanceId = item; Assert.That(s.Execute(command).accepted, Is.False);
        }

        // v1.1 rewrite (docs/specs/v11/RULES_DELTA.md): a same-name card is an extra card that needs its own ordinary slot;
        // it no longer replaces the owned one, so selling something else first is what makes room.
        [Test] public void V05_SlotlessFitsBeyondFourAndASameNameCopyNeedsItsOwnSlot()
        {
            string offer = null;
            // p1.1.5 (T-049): a normal run's last receipt leaves the gold the run holds.
            var s = Edit(Shop(), x => { x.gold = 100; x.processedReceipts.Last().goldAfter = x.gold; Equip(x, "C01", "C02", "C03", "C05", "C08"); x.isDebug = false; offer = EnchantedOffer(x, "C06", "slotless"); }); // p0.9.0: five ordinary slots
            Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(s.State.controllers.Count, Is.EqualTo(6)); Assert.That(s.OrdinaryControllerSlotsUsed, Is.EqualTo(5));
            s = Edit(s, x => { x.isDebug = false; offer = EnchantedOffer(x, "C06", "base10"); });
            var before = s.State; var bad = Command(s, CommandKind.Buy); bad.offerId = offer;
            Assert.That(s.Execute(bad).accepted, Is.False, "the second C06 is ordinary and the five ordinary slots are full"); AssertUnchanged(before, s.State);
            Assert.That(s.State.controllers.Single(c => c.definitionId == "C06").enchantmentId, Is.EqualTo("slotless"));
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single(v => v.definitionId == "C01").instanceId);
            var quoted = s.State.shop.offers.Single(o => o.offerId == offer); Assert.That(s.GetOfferPrice(quoted), Is.EqualTo(6)); Assert.That(s.GetOfferTradeIn(quoted), Is.Zero); Assert.That(s.GetOfferNetPrice(quoted), Is.EqualTo(6));
            long gold = s.State.gold; Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.gold, Is.EqualTo(gold - 6)); Assert.That(s.State.controllers.Count, Is.EqualTo(6));
            Assert.That(s.State.controllers.Where(c => c.definitionId == "C06").Select(c => c.enchantmentId), Is.EqualTo(new[] { "slotless", "base10" }), "both copies are kept, the new one last");
            Assert.That(s.OrdinaryControllerSlotsUsed, Is.EqualTo(5));
        }

        // v1.1 rewrite: at ten instances a same-name card is an eleventh card like any other and is rejected.
        [Test] public void V05_AtTenInstancesASameNameCardIsAnEleventhAndRejectsLikeAnyNewCard()
        {
            string offer = null;
            // p1.1.5 (T-049): a normal run's last receipt leaves the gold the run holds.
            var s = Edit(Shop(), x => { x.gold = 100; x.processedReceipts.Last().goldAfter = x.gold; Equip(x, "C01", "C02", "C03", "C05", "C06", "C07", "C08", "C09", "C10", "C11"); x.controllerSlots = cfg.initialControllerSlots; x.isDebug = false; foreach (var c in x.controllers.Skip(cfg.initialControllerSlots)) c.enchantmentId = "slotless"; offer = EnchantedOffer(x, "C02", "base10"); });
            var before = s.State; var same = Command(s, CommandKind.Buy); same.offerId = offer;
            Assert.That(s.Execute(same).accepted, Is.False, "no replacement keeps the count at ten any more"); AssertUnchanged(before, s.State);
            Assert.That(s.PurchaseError(offer), Does.Contain("已满"));
            s = Edit(s, x => { x.isDebug = false; offer = EnchantedOffer(x, "C12", "slotless"); });
            before = s.State; var bad = Command(s, CommandKind.Buy); bad.offerId = offer;
            Assert.That(s.Execute(bad).accepted, Is.False); AssertUnchanged(before, s.State);
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single(v => v.definitionId == "C11").instanceId);
            Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(s.State.controllers.Count, Is.EqualTo(10));
        }

        [Test] public void V05_SellingOldCardBeforeReplacementPaysFullNewPrice()
        {
            // p1.1.1: C02 lists 7 and the mult2 premium is 5 (section 9.1), so the offer costs 12. C02 is a unique
            // multiplier card (section 9.3): the offer is refused while the old C02 is held and accepted once it is sold.
            string offer = null; var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C02"); offer = EnchantedOffer(x, "C02", "mult2"); });
            Assert.That(s.PurchaseError(offer), Is.EqualTo(GameSession.UniqueControllerOwned));
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single().instanceId);
            var quoted = s.State.shop.offers.Single(o => o.offerId == offer); Assert.That(s.State.gold, Is.EqualTo(103)); Assert.That(s.GetOfferTradeIn(quoted), Is.Zero); Assert.That(s.GetOfferNetPrice(quoted), Is.EqualTo(12));
            Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(s.State.gold, Is.EqualTo(91));
        }

        // v1.1 rewrite: buying a same-name copy pays the full price (no trade-in of the owned C02) and appends a second
        // instance; insufficient money and a failed write still leave the state untouched.
        [Test] public void V05_SameNameCopyInsufficientMoneyAndWriteFailureAreAtomic()
        {
            // p1.1.1: C02 became a unique multiplier card (section 9.3) and can no longer be held twice, so the same-name
            // copy is now C06 (list 4 + mult2 premium 5 = 9).
            string offer = null; var s = Edit(Shop(), x => { x.gold = 8; Equip(x, "C06"); offer = EnchantedOffer(x, "C06", "mult2"); });
            var before = s.State; var command = Command(s, CommandKind.Buy); command.offerId = offer;
            Assert.That(s.Execute(command).accepted, Is.False, "9 is needed; the owned C06 is not traded in"); AssertUnchanged(before, s.State);
            var store = new FaultStore(); s = Edit(s, x => x.gold = 100, store); before = s.State;
            command = Command(s, CommandKind.Buy); command.offerId = offer; Assert.That(s.Execute(command).pendingSave, Is.True); AssertUnchanged(before, s.State);
            var expected = store.attempted; store.fail = false; Assert.That(s.RetrySave().accepted, Is.True);
            Assert.That(s.State.controllers.Select(c => c.instanceId), Is.EqualTo(expected.controllers.Select(c => c.instanceId))); Assert.That(s.State.gold, Is.EqualTo(91));
            Assert.That(s.State.controllers.Select(c => c.definitionId + ":" + c.enchantmentId), Is.EqualTo(new[] { "C06:none", "C06:mult2" }));
            Assert.That(s.State.controllers[0].instanceId, Is.EqualTo(before.controllers.Single().instanceId), "the owned copy is kept in place");
            Assert.That(s.State.shopRngState, Is.EqualTo(before.shopRngState)); Assert.That(s.Execute(command).duplicate, Is.True);
        }

        [Test] public void V05_ControllerOfferPersistenceAndOriginalInstanceSurviveReadBuyAndReload()
        {
            var s = Edit(Shop(), x => x.gold = 100); var offer = s.State.shop.offers.First(o => o.category == "controller");
            var before = s.State;
            for (int i = 0; i < 20; i++) { s = new GameSession(cfg, new MemorySaveStore(), s.State); s.GetOfferPrice(s.State.shop.offers.First(o => o.offerId == offer.offerId)); }
            AssertUnchanged(before, s.State); Do(s, CommandKind.Buy, c => c.offerId = offer.offerId);
            var owned = s.State.controllers.Single(); Assert.That(owned.instanceId, Is.EqualTo(offer.controller.instanceId)); Assert.That(owned.enchantmentId, Is.EqualTo(offer.controller.enchantmentId));
            owned.enchantmentId = "broken"; Assert.That(s.State.controllers.Single().enchantmentId, Is.EqualTo(offer.controller.enchantmentId));
        }

        // v1.1.3 (RULES_DELTA 3, 10): replaces V05_C29ReenablesFourSlotStraightStudyWithoutColorHands. The bar no longer gates
        // the study list; C29 still shortens the straight, which the "not playable now" quote follows.
        [Test] public void V05_C29ShortensTheStraightThatTheNotPlayableQuoteReads()
        {
            var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C09"); }); Assert.That(s.LegalStudyHands(), Does.Contain("straight"));
            Assert.That(s.HandNotPlayableNow("straight", out int need, out int bar, out _), Is.True); Assert.That((need, bar), Is.EqualTo((5, 4)));
            string offer = null; s = Edit(s, x => offer = PutOffer(x, "controller", "C29")); Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.HandNotPlayableNow("straight", out need, out bar, out _), Is.False); Assert.That((need, bar), Is.EqualTo((4, 4)));
            Assert.That(s.LegalStudyHands(), Does.Contain("straight")); Assert.That(s.LegalStudyHands(), Does.Contain("all_red")); Assert.That(s.LegalStudyHands(), Does.Contain("all_blue"));
            Do(s, CommandKind.Study, c => c.handId = "straight");
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single(v => v.definitionId == "C29").instanceId);
            Assert.That(s.LegalStudyHands(), Does.Contain("straight")); Assert.That(s.HandNotPlayableNow("straight", out _, out _, out _), Is.True);
            Assert.That(s.State.handLevels.Single(h => h.handId == "straight").level, Is.EqualTo(1));
        }

        // p1.1.1 section 3.1: the level cap is 12 and a level costs base + current level (+1 for a self study):
        // eight of a kind at level 11 costs 5 + 11 + 1 = 17, and level 12 ends the sales.
        [Test] public void V05_EightKindRequiresEightPermanentDiceAndCapacityAndLv12StopsSales()
        {
            var s = Edit(Shop(), x => { x.gold = 500; Equip(x, "C21", "C22"); for (int i = 6; i <= 8; i++) x.dice.Add(DiceFactory.CreateStandard(cfg, i)); x.nextDieSerial = 9; });
            Assert.That(s.LegalStudyHands(), Does.Contain("eight_kind"));
            s = Edit(s, x => x.handLevels.Single(h => h.handId == "eight_kind").level = 11);
            Assert.That(s.GetStudyPrice("eight_kind"), Is.EqualTo(17)); Do(s, CommandKind.Study, c => c.handId = "eight_kind");
            Assert.That(s.State.handLevels.Single(h => h.handId == "eight_kind").level, Is.EqualTo(12)); Assert.That(s.LegalStudyHands(), Does.Not.Contain("eight_kind"));
            s = Edit(s, x => { x.handLevels.Single(h => h.handId == "eight_kind").level = 0; x.dice[7].lifetime = "stage_temporary"; x.dice[7].createdStageId = x.stage.stageId; });
            Assert.That(s.LegalStudyHands(), Does.Not.Contain("eight_kind"));
        }

        [Test] public void V05_ProbabilityControllersUseSameFinalVectorAsActualRoll()
        {
            // p1.1.5 (RULES_DELTA 4.4; TEST_CHANGES T-013): +25 points: 1-3 at 25% (1/12 each), 4-6 at 75%; the one remainder unit goes to F01.
            var s = Ready("C34"); Assert.That(s.ProbabilityUnits("D001"), Is.EqualTo(new[] { 83334, 83333, 83333, 250000, 250000, 250000 }));
            var rng = new GameRng(s.State.diceRngState); int draw = rng.NextIndex(1000000); int[] units = s.ProbabilityUnits("D001"); int index = 0, ceiling = units[0]; while (draw >= ceiling) ceiling += units[++index];
            Do(s, CommandKind.Roll); Assert.That(s.State.hand.currentResults.First(r => r.dieId == "D001").currentFaceId, Is.EqualTo("F0" + (index + 1)));
            s = Ready("C34", "C35"); Assert.That(s.ProbabilityUnits("D001"), Is.EqualTo(new[] { 166667, 166667, 166667, 166667, 166666, 166666 }));
        }

        [Test] public void V05_RestoreRejectsMismatchedQualificationIllegalEnchantAndOfferIdentity()
        {
            var s = Qualified(); var state = s.State; state.stage.qualified = false; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception);
            s = Ready("C05"); state = s.State; state.isDebug = false; state.debugWorkspace = false; state.controllers[0].enchantmentId = "base10"; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception);
            s = Shop(); state = s.State; state.shop.offers.First(o => o.category == "controller").controller.instanceId = "invalid"; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception);
            state = s.State; state.baseSubmitCapacity = 6; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception);
        }

        // p1.1.5 (TEST_CHANGES T-014): SH-01 to SH-04 of GoldenScoresV115.json, recomputed by the independent tools/v115_golden.py for 153 cards.
        [TestCase(1u, "C39:none,C80:none,C19:none,C30:none")]
        [TestCase(0u, "C135:none,C136:none,C116:none,C19:slotless")]
        [TestCase(20261030u, "C137:none,C130:submit1,C106:roll1,C160:none")]
        [TestCase(4294967295u, "C126:none,C07:none,C121:none,C29:none")]
        public void V05_ShopInterleavesIdAndEnchantmentWithFrozenReferenceVectors(uint seed, string expected)
        {
            // p1.1.3: the vectors are the shelf part of GoldenScoresV113.json (SH-01 to SH-04), recomputed by the independent
            // W4 script tools/v113_golden.py for the p1.1.3 pool (150 controllers, new rarities and weights).
            // p1.1.1 vectors (four offers, 150 controllers, shop cycle 1): the low-price guarantee card has no enchantment
            // and draws no ticket, every other card draws one ticket of NextIndex(100 x W) at 10% (RULES_DELTA 9.1).
            // Computed by an independent script that re-implements that procedure from the rule text, in the manner of
            // tools/v08_session_vectors.py (the script is listed in docs/specs/v111/W3B2_NOTES.md); not copied from
            // observed C# output. The same seeds in cycle 3 are in V111_CycleThreeShelfMatchesTheIndependentReferenceVectors.
            var s = Qualified(); Do(s, CommandKind.EndStage);
            s = Edit(s, x => x.shopRngState = new GameRng(seed ^ 0xC8013EA4u).State);
            Do(s, CommandKind.Continue);
            Assert.That(string.Join(",", s.State.shop.offers.Where(o => o.category == "controller").Select(o => o.contentId + ":" + o.controller.enchantmentId)), Is.EqualTo(expected));
        }

        // v1.1 rewrite: an owned card is offered like any other card. Its enchantment is drawn from the ordinary pool of
        // that card (so "none" and the owned enchantment are possible again), and a non-scoring card still never gets a
        // scoring enchantment.
        [Test] public void V05_ShopOffersOwnedCardsWithTheOrdinaryEnchantmentDraw()
        {
            int ownedOffers = 0, formerlyExcluded = 0;
            for (uint seed = 1; seed <= 400; seed++) // p1.0.0: 150 controllers, so a rare repeats far less often per shop; 80 seeds no longer contained one
            {
                var s = Qualified(); Do(s, CommandKind.EndStage);
                s = Edit(s, x => { Equip(x, "C05", "C02"); foreach (var c in x.controllers) c.enchantmentId = "slotless"; x.shopRngState = new GameRng(seed ^ 0xC8013EA4u).State; });
                Do(s, CommandKind.Continue);
                Assert.That(s.State.shop.offers.Where(o => o.category == "controller" && o.contentId == "C05").All(o => new[] { "none", "slotless", "submit1", "roll1" }.Contains(o.controller.enchantmentId)), Is.True, "C05 keeps its non-scoring pool");
                foreach (var offer in s.State.shop.offers.Where(o => o.category == "controller" && (o.contentId == "C02" || o.contentId == "C05")))
                {
                    ownedOffers++; if (offer.controller.enchantmentId == "none" || offer.controller.enchantmentId == "slotless") formerlyExcluded++;
                    Assert.That(ControllerRules.IsEnchantmentLegal(offer.contentId, offer.controller.enchantmentId, cfg), Is.True);
                }
            }
            Assert.That(ownedOffers, Is.GreaterThan(0), "This fixture must offer an owned card.");
            Assert.That(formerlyExcluded, Is.GreaterThan(0), "No replacement pool: the owned enchantment and \"none\" can be drawn again.");
        }
    }
}
