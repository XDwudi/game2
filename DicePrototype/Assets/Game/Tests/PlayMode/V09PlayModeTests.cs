using System;
using System.Collections;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    // p0.9.0 interface (docs/specs/v09/RULES_SPEC.md): per-run slots and the slot service in the real shop, the C98
    // discount on the price chip, growth values on the cards, the pool summary, the third handbook page and the
    // stage-clear income row. Every action goes through the same buttons or commands a player uses.
    public sealed partial class GameplayPlayModeTests
    {
        private string CardState09(string definitionId)
        {
            // V1.1 (W11): a table card with nothing to report has no state line (its short text is printed instead); read
            // that as an empty state. Only the drawn (active) state line counts.
            // V1.1 (W13, CARD_TEMPLATE §4): the state is the value badge on the card's picture, the number without "当前 ".
            string instance = app.Session.State.controllers.Single(c => c.definitionId == definitionId).instanceId;
            var state = FindActive<Transform>("Controller_" + instance).GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.name == "State");
            return state == null ? "" : state.text;
        }
        private static void Equip09(RunState fixture, params string[] definitions)
        {
            fixture.controllers.Clear();
            foreach (string id in definitions) fixture.controllers.Add(BoundaryController(fixture, id));
        }
        private static ControllerInstance Card09(RunState fixture, string definitionId) => fixture.controllers.Single(c => c.definitionId == definitionId);

        [UnityTest]
        public IEnumerator PLAY_V09_ShopSellsASlotShowsTheDiscountAndUnblocksTheSixthController()
        {
            var fixture = ShopBoundaryFixture(); fixture.shop.offers.Clear();
            Equip09(fixture, "C98", "C55", "C58", "C02", "C06");
            AddBoundaryOffer(fixture, "C13", "controller", "C13");
            AddBoundaryOffer(fixture, "C42", "controller", "C42");
            AddBoundaryOffer(fixture, "O08", "service", "O08");
            AddBoundaryOffer(fixture, "O01", "service", "O01");
            AddBoundaryOffer(fixture, "U06", "die_upgrade", "U06");
            yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture(); yield return WaitForIdle();
            Assert.That(app.Session.State.controllerSlots, Is.EqualTo(5));
            // C98: controllers and die upgrades cost one less, never below one.
            AssertBoundaryCardPrice("C13", 1); AssertBoundaryCardPrice("C42", 5); AssertBoundaryCardPrice("U06", 2);
            AssertBoundaryCardPrice("O08", 8); AssertBoundaryCardPrice("O01", 2);
            // V1.1 (W14, CARD_TEMPLATE §5): the reason is on the price button (v0.73: a reason line OfferAvailability_<id>).
            Assert.That(PriceWord14("C13"), Is.EqualTo("卡牌栏位已满")); Assert.That(Button("Buy_C13").interactable, Is.False);
            long gold = app.Session.State.gold;
            yield return BuyBoundaryOffer("O08");
            Assert.That(app.Session.State.controllerSlots, Is.EqualTo(6)); Assert.That(app.Session.State.controllerSlotPurchases, Is.EqualTo(1));
            Assert.That(app.Session.State.gold, Is.EqualTo(gold - 8));
            Assert.That(PriceWord14("C13"), Is.EqualTo("购买"), "The sixth slot makes the card buyable."); Assert.That(Button("Buy_C13").interactable, Is.True);
            yield return BuyBoundaryOffer("C13");
            Assert.That(app.Session.State.controllers.Count, Is.EqualTo(6)); Assert.That(app.Session.OrdinaryControllerSlotsUsed, Is.EqualTo(6));
            Assert.That(app.Session.State.gold, Is.EqualTo(gold - 8 - 1));
            Assert.That(PriceWord14("C42"), Is.EqualTo("卡牌栏位已满"), "Six ordinary cards fill six slots.");
        }

        // p1.1.3 (RULES_DELTA 6.2; TEST_CHANGES T-UI-17): replaces PLAY_V09_AltarVictimIsMarkedInTheShopAndNamedBeforeTheStageStarts.
        // The altar no longer destroys its right neighbour: nothing is outlined in the shop, the stage preview warns of
        // nothing, every card is still there once the stage starts, and the altar shows its start value (it grows only from a
        // shop's first card sale, covered by the session tests).
        [UnityTest]
        public IEnumerator PLAY_V113_TheAltarMarksNoVictimAndTheStageKeepsEveryCard()
        {
            var fixture = ShopBoundaryFixture(); fixture.shop.offers.Clear();
            Equip09(fixture, "C13", "C100", "C50");
            yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture(); yield return WaitForIdle();
            string altar = app.Session.State.controllers.Single(c => c.definitionId == "C100").instanceId, neighbour = app.Session.State.controllers.Single(c => c.definitionId == "C50").instanceId;
            Assert.That(FindActive<TextMeshProUGUI>("OwnedControllersTitle").text, Does.Not.Contain("祭坛"));
            Assert.That(FindActive<Transform>("Controller_" + neighbour).Find("AltarVictim09"), Is.Null, "No card is outlined as the altar's victim.");
            Assert.That(FindActive<Transform>("Controller_" + altar).Find("AltarVictim09"), Is.Null);
            Click("LeaveShop"); yield return WaitForIdle();
            Assert.That(app.Session.State.phase, Is.EqualTo("StagePreview"));
            Assert.That(InformationText07("ControllerOrderWarning"), Does.Not.Contain("祭坛"));
            Click("StartStage"); yield return WaitForIdle();
            Assert.That(app.Session.State.stage.started, Is.True);
            Assert.That(app.Session.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C13", "C100", "C50" }), "The altar destroys nothing.");
            var altarRule = app.Config.Controller("C100").parameters;
            Assert.That(CardState09("C100"), Is.EqualTo("得分 " + PlayerNumberFormat.Times(altarRule.growthStart, 100)));
        }

        [UnityTest]
        public IEnumerator PLAY_V09_HandScreenShowsGrowthPoolSummaryAndTheNewHandbookPage()
        {
            var fixture = NewBoundaryFixture("v09-hand-fixture");
            Equip09(fixture, "C55", "C58", "C70");
            Card09(fixture, "C55").state.growth = 24; Card09(fixture, "C58").state.growth = 8;
            for (int added = 0; added < 2; added++) fixture.dice.Add(DiceFactory.CreateStandard(app.Config, fixture.nextDieSerial++));
            var session = new GameSession(app.Config, new MemorySaveStore(), fixture);
            CoreShopStep(session, CommandKind.StartStage); CoreShopStep(session, CommandKind.Roll);
            Assert.That(session.TogglePending("D001"), Is.True); Assert.That(session.TogglePending("D002"), Is.True);
            CoreShopStep(session, CommandKind.ConfirmLocks);
            yield return LoadBoundaryFixture(session.State); ResumeBoundaryFixture(); yield return WaitForIdle();
            var state = app.Session.State;
            Assert.That(state.dice.Count, Is.EqualTo(7)); Assert.That(state.hand.orderedLockedIds.Count, Is.EqualTo(2));
            // p1.1.1 (W7a; RULES_DELTA 5): a card is worth its start + what it grew, in its own unit: 积少成多 12 + 24 base
            // points, 老当益壮 ×(1.25 + 0.08). p1.1.0 showed the grown part alone ("+24") and (20 + 8) / 20 = "×1.4".
            int piled = app.Config.Controller("C55").parameters.growthStart + 24;
            Assert.That(CardState09("C55"), Is.EqualTo("基础分 +" + piled)); Assert.That(CardState09("C58"), Is.EqualTo("得分 " + PlayerNumberFormat.Times(app.Config.Controller("C58").parameters.growthStart + 8, 100)));
            var left = state.hand.currentResults.Where(r => r.hasRolled && !r.isLocked).ToArray();
            string summary = FindActive<TextMeshProUGUI>("PoolSummary09").text;
            Assert.That(summary, Is.EqualTo("留在骰池：5 颗 · 点数和 " + left.Sum(r => r.currentPip) + " · 红 " + left.Count(r => r.currentColor == "red") + " 颗 · 6 点 " + left.Count(r => r.currentPip == 6) + " 颗"));
            // The live preview already includes the pool card: its points for each of the five dice left behind, on the first die
            // (v1.2, RULES_DELTA v12 3.1; TEST_CHANGES T-230).
            var preview = app.Session.PreviewScoreRange().minimum;
            Assert.That(preview.pipContributions.Select((x, i) => x - preview.effectivePips[i]), Is.EqualTo(new long[] { 5 * app.Config.Controller("C70").parameters.baseAddPerPoolDie, 0 }));
            Assert.That(preview.controllerBaseAdds.Any(a => a.abilityId == "C70"), Is.False);
            Assert.That(preview.controllerBaseAdds.Single(a => a.abilityId == "C55").amount, Is.EqualTo(piled.ToString()));

            Click("Handbook"); Click("HandbookRules09");
            // V1.1.8 (DEEP_PAGES 3.3): a rule names no single card; the card says it. V1.1.9 (D): the rules are words.
            Assert.That(HandbookTerm119("成长"), Does.Contain("下一手")); Assert.That(HandbookTerm119("留池骰"), Does.Contain("不计分"));
            Assert.That(Button("HandbookRules09").interactable, Is.True);
            Click("HandbookHands"); Assert.That(HasActive("HandbookRow_pair"), Is.True); Assert.That(HasActive("TermTitle119"), Is.False);
            Click("CloseDialog");

            // Submitting grows the real card after the score: C55 was worth 36 in this hand and grows by its event (+3) afterwards.
            var result = app.Send(new SessionCommand { kind = CommandKind.Submit }); Assert.That(result.accepted, Is.True, result.error);
            Assert.That(result.receipt.submission.breakdown.controllerBaseAdds.Single(a => a.abilityId == "C55").amount, Is.EqualTo(piled.ToString()));
            yield return WaitForIdle();
            int step = app.Config.Controller("C55").parameters.growthEvent;
            Assert.That(app.Session.State.controllers.Single(c => c.definitionId == "C55").state.growth, Is.EqualTo(24 + step));
            Assert.That(CardState09("C55"), Is.EqualTo("基础分 +" + (piled + step)));
        }

        [UnityTest]
        public IEnumerator PLAY_V09_SettlementListsStageIncomeFromControllersAndTheWiderInterestCap()
        {
            var fixture = NewBoundaryFixture("v09-settlement-fixture");
            Equip09(fixture, "C95", "C96", "C58");
            foreach (var die in fixture.dice) foreach (var face in die.faces) { face.permanentPip = 4; face.baseColor = "red"; }
            fixture.gold = 40;
            var session = new GameSession(app.Config, new MemorySaveStore(), fixture);
            CoreShopStep(session, CommandKind.StartStage); CoreShopStep(session, CommandKind.Roll);
            foreach (var die in session.State.dice) Assert.That(session.TogglePending(die.dieId), Is.True);
            CoreShopStep(session, CommandKind.ConfirmLocks);
            yield return LoadBoundaryFixture(session.State); ResumeBoundaryFixture(); yield return WaitForIdle();
            var submit = app.Send(new SessionCommand { kind = CommandKind.Submit }); Assert.That(submit.accepted, Is.True, submit.error); yield return WaitForIdle();
            Assert.That(app.Session.State.stage.qualified, Is.True);
            var end = app.Send(new SessionCommand { kind = CommandKind.EndStage }); Assert.That(end.accepted, Is.True, end.error); yield return WaitForIdle();
            var r = app.Session.State.lastStageSettlement;
            // 40 gold: principal 40 under the widened cap of 50 -> interest 8; C95 pays 3; two unused submissions pay 2; stage reward 5.
            Assert.That(r.interestPrincipalCap, Is.EqualTo(50)); Assert.That(r.interest, Is.EqualTo(8)); Assert.That(r.controllerIncome, Is.EqualTo(3));
            Assert.That(r.goldAfter, Is.EqualTo(40 + 5 + 2 + 8 + 3));
            if(app.SettlementRevealPlaying07)Click("SkipSettlementReveal07");
            Assert.That(FindActive<TextMeshProUGUI>("SettlementControllerIncome").text, Is.EqualTo("铁饭碗 +3"));
            Assert.That(FindActive<TextMeshProUGUI>("SettlementInterest").text, Is.EqualTo("利息 +8"));
            Assert.That(FindActive<TextMeshProUGUI>("SettlementNetCash").text, Is.EqualTo("+18"));
            // V1.1.8 (D3): the purse is in the top bar only; the sheet no longer repeats it as "金币 40 → 58".
            Assert.That(HasActive("SettleGold15"), Is.False); Assert.That(app.Session.State.gold, Is.EqualTo(58));
            Click("SettlementDetailsToggle15");
            Assert.That(FindActive<TextMeshProUGUI>("SettlementInterestDetail").text, Does.Contain("每 5 金币 +1").And.Contain("利滚利：最多 +10"));
            Assert.That(FindActive<TextMeshProUGUI>("OtherChange15_0").text,Does.Contain(app.Config.Controller("C58").displayName));
            // p1.1.1 (W7a; RULES_DELTA 5 C58): +0.15 per cleared stage, stored in hundredths (was 4 steps of 0.05).
            Assert.That(app.Session.State.controllers.Single(c => c.definitionId == "C58").state.growth, Is.EqualTo(app.Config.Controller("C58").parameters.growthEvent), "C58 grows when the stage is cleared.");
        }
    }
}
