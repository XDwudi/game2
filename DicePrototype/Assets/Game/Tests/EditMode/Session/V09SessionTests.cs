using System;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Session rules added by p0.9.0 (docs/specs/v09/RULES_SPEC.md): slots and the O08 service, roll and submission
    /// budgets, the frozen hand context, growth timing, the altar, stage-clear income and the shop discount.
    /// Expected numbers are worked out here from the rule text, never read back from the code under test.
    /// </summary>
    public sealed class V09SessionTests : SessionTestSupport
    {
        private static uint SeedWithFirstTicket(int range, int ticket)
        {
            for (uint seed = 1; seed < 200000; seed++) if (new GameRng(seed).NextIndex(range) == ticket) return seed;
            throw new InvalidOperationException("No seed found for ticket " + ticket);
        }
        /// <summary>Replaces the current hand with the first dice locked at the given pips and physical colours, one roll used, none left.</summary>
        private GameSession Force(GameSession s, int[] pips, string color) => Edit(s, x =>
        {
            x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.hand.orderedLockedIds.Clear();
            for (int i = 0; i < x.hand.currentResults.Count; i++)
            {
                var r = x.hand.currentResults[i]; bool locked = i < pips.Length;
                x.dice.First(d => d.dieId == r.dieId).faces[0].baseColor = color;
                r.currentFaceId = "F01"; r.currentPip = locked ? pips[i] : 1; r.currentColor = color; r.hasRolled = true; r.remoteOverride = true; r.isLocked = locked;
                if (locked) x.hand.orderedLockedIds.Add(r.dieId);
            }
        });
        private static readonly int[] Fours = { 4, 4, 4, 4, 4 };
        private static readonly string[] Reds = { "red", "red", "red", "red", "red" };
        private static long Growth(GameSession s, string id) => s.State.controllers.Single(c => c.definitionId == id).state.growth;
        private string Enchanted(RunState state, string id, string enchantment)
        {
            string offer = PutOffer(state, "controller", id);
            state.shop.offers.Single(o => o.offerId == offer).controller.enchantmentId = enchantment;
            return offer;
        }

        [Test] public void V09_RunStartsWithFiveSlotsAndTheSlotServiceRaisesThemToSevenForEightThenFourteen()
        {
            Assert.That(New().State.controllerSlots, Is.EqualTo(5));
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x, "service", "O08"); });
            Assert.That(s.GetOfferPrice(s.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(8));
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.controllerSlots, Is.EqualTo(6)); Assert.That(s.State.controllerSlotPurchases, Is.EqualTo(1)); Assert.That(s.State.gold, Is.EqualTo(92));
            s = Edit(s, x => offer = PutOffer(x, "service", "O08"));
            Assert.That(s.GetOfferPrice(s.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(14));
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.controllerSlots, Is.EqualTo(7)); Assert.That(s.State.gold, Is.EqualTo(78));
            s = Edit(s, x => offer = PutOffer(x, "service", "O08"));
            var third = Command(s, CommandKind.Buy); third.offerId = offer; var before = s.State;
            Assert.That(s.Execute(third).accepted, Is.False, "Seven ordinary slots is the limit."); AssertUnchanged(before, s.State);
            Assert.That(new GameSession(cfg, new MemorySaveStore(), s.State).State.controllerSlots, Is.EqualTo(7), "The purchased slots survive restore.");
        }

        [Test] public void V09_ASixthOrdinaryControllerNeedsAPurchasedSlot()
        {
            string card = null, slot = null;
            var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C01", "C02", "C03", "C06", "C08"); card = PutOffer(x, "controller", "C13"); slot = PutOffer(x, "service", "O08"); });
            var blocked = Command(s, CommandKind.Buy); blocked.offerId = card; var before = s.State;
            Assert.That(s.Execute(blocked).accepted, Is.False); AssertUnchanged(before, s.State);
            Do(s, CommandKind.Buy, c => c.offerId = slot); Do(s, CommandKind.Buy, c => c.offerId = card);
            Assert.That(s.State.controllers.Count, Is.EqualTo(6)); Assert.That(s.OrdinaryControllerSlotsUsed, Is.EqualTo(6));
        }

        [Test] public void V09_SlotCountMustMatchPurchasesInANormalSave()
        {
            var state = New().State; state.controllerSlots = 6;
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception, "A sixth slot without a recorded purchase is not a legal save.");
            state.controllerSlotPurchases = 1;
            Assert.That(new GameSession(cfg, new MemorySaveStore(), state).State.controllerSlots, Is.EqualTo(6));
            state.controllerSlots = 8; state.controllerSlotPurchases = 3;
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception, "Eight ordinary slots exceed the limit.");
        }

        // v1.1.3 (RULES_DELTA 6.1): replaces V09_C78AddsARollPerSource. C78 and C79 are retired: the configuration has no
        // such cards and a state that holds one is refused; without them a hand has the base three rolls.
        [Test] public void V09_RetiredBudgetCardsAreRefused()
        {
            Assert.That(cfg.removedControllerIds, Does.Contain("C78").And.Contain("C79"));
            Assert.That(cfg.controllers.Select(c => c.id), Has.No.Member("C78").And.No.Member("C79"));
            foreach (string id in new[] { "C78", "C79" })
            {
                var state = New().State; state.controllers.Add(new ControllerInstance { instanceId = "ITEM_09001", acquiredSerial = 9001, definitionId = id, enchantmentId = "none", alive = true });
                Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception, id);
            }
            Assert.That(Ready("C13").State.hand.rollsRemaining, Is.EqualTo(3));
        }

        // Controllers are written as one comma-separated string so every case has its own name in the report.
        // v1.1.3: the C79 cases left with the card (was V09_C79AndC101ChangeSubmissionsPerSourceWithAFloorOfOne).
        [TestCase("C101", 2)] [TestCase("C41,C101", 1)] [TestCase("C13", 3)]
        public void V09_C101RemovesSubmissionsPerSourceWithAFloorOfOne(string controllers, int submissions)
        {
            var s = Ready(controllers.Split(','));
            Assert.That(s.State.stage.remainingSubmissions, Is.EqualTo(submissions));
        }

        [Test] public void V09_C101AndTwoMimicsNeverDropBelowOneSubmission()
        {
            var s = Edit(New(), x => { Equip(x, "C41", "C41", "C101"); });
            Do(s, CommandKind.StartStage);
            Assert.That(s.State.stage.remainingSubmissions, Is.EqualTo(1), "3 - 3 would be 0; a stage always keeps one submission.");
        }

        [Test] public void V09_SubmissionFreezesRollsSubmissionsPermanentDiceAndPoolDice()
        {
            var s = Selecting(new[] { 6, 6, 3, 2, 1, 5, 4 }, null, null, 3);
            Do(s, CommandKind.Submit);
            var snapshot = s.State.lastSubmission.snapshot;
            Assert.That(snapshot.rollsUsed, Is.EqualTo(1)); Assert.That(snapshot.submissionsRemainingBefore, Is.EqualTo(3)); Assert.That(snapshot.permanentDiceCount, Is.EqualTo(7));
            Assert.That(snapshot.dice.Select(d => d.dieId), Is.EqualTo(new[] { "D001", "D002", "D003" }));
            Assert.That(snapshot.poolDice.Select(d => d.dieId), Is.EqualTo(new[] { "D004", "D005", "D006", "D007" }));
            Assert.That(snapshot.poolDice.Select(d => d.currentPip), Is.EqualTo(new[] { 2, 1, 5, 4 }));
            Assert.That(snapshot.poolDice.All(d => d.currentColor == "blue" && d.faceId == "F01"), Is.True);
        }

        [Test] public void V09_PoolCardsScoreFromTheDiceLeftBehind()
        {
            // p1.1.1: submit 6,6 blue; leave 6,5,1 in the pool. C70: +3 x 3 (v12 3.1; T-234). C72: +(6+5+1) x 3. C71: x1.5 for the one pool six.
            // C74: pool 3 >= 2 submitted, bonus +4 and, since p1.1.5 (RULES_DELTA 4.2; TEST_CHANGES T-006), x1.5.
            var s = Selecting(new[] { 6, 6, 6, 5, 1 }, null, new[] { "C70", "C72", "C71", "C74" }, 2);
            Do(s, CommandKind.Submit);
            var b = s.State.lastSubmission.breakdown;
            Assert.That(b.baseTotal, Is.EqualTo((12 + 9 + 36).ToString()));
            Assert.That(b.controllerMultiplierNumerator, Is.EqualTo("9")); Assert.That(b.controllerMultiplierDenominator, Is.EqualTo("4"));
            // p1.1.5: 57 x (pair 2.5 + all-blue 1) x (1 + 4) x 3/2 x 3/2 = 2244.375
            Assert.That(b.score, Is.EqualTo("2244"));
        }

        [Test] public void V09_SubmitGrowthUsesTheOldValueThenGrowsAndC54HalvesOnADifferentHand()
        {
            // p1.1.1 section 5. Five red 4s: 20 pips, five of a kind x12, red group of five x4.5, all red +0.5.
            // Start values: C55 +12 base, C54 x1.25, C56 +1, C57 +1.
            var s = Selecting(Fours, Reds, new[] { "C55", "C54", "C56", "C57" });
            Do(s, CommandKind.Submit);
            // p1.1.5 (T-004): (20 + 12) x (12 + 1.5) x 4.5 x (1 + 1 + 1) x 1.25 = 7290; every growth card still at its start value.
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("7290"));
            Assert.That(Growth(s, "C55"), Is.EqualTo(3)); Assert.That(Growth(s, "C54"), Is.Zero, "No previous hand: C54 stays at x1.25.");
            Assert.That(Growth(s, "C56"), Is.Zero, "Red dice were submitted."); Assert.That(Growth(s, "C57"), Is.EqualTo(120), "v1.2 (2-e; T-205, T-234): five red dice, 0.8 + 2 x 0.2");

            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            // v1.2 (T-205, T-234): (20 + 15) x 13.5 x 4.5 x (1 + 1 + 2.2) x 1.25 = 11162.8. C54 only grows after this hand.
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("11162"));
            Assert.That(Growth(s, "C55"), Is.EqualTo(6)); Assert.That(Growth(s, "C54"), Is.EqualTo(10)); Assert.That(Growth(s, "C57"), Is.EqualTo(240));

            s = Force(s, new[] { 6, 6, 5, 5, 3 }, "blue"); var result = Do(s, CommandKind.Submit);
            // v1.2 (T-205): (25 + 18) x (two pair 4 + all-blue 1) x (1 + 1 + 3.4) x 1.35 = 43 x 5 x 5.4 x 1.35 = 1567.35.
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("1567"));
            Assert.That(Growth(s, "C54"), Is.EqualTo(5), "A different primary hand halves what C54 has grown.");
            Assert.That(Growth(s, "C55"), Is.EqualTo(9)); Assert.That(Growth(s, "C56"), Is.EqualTo(40)); Assert.That(Growth(s, "C57"), Is.EqualTo(240));
            Assert.That(result.receipt.effects.Any(e => e.kind == "ControllerGrowthHalved" && e.sourceId == "C54" && e.oldValue == 10 && e.newValue == 5), Is.True);
        }

        [Test] public void V09_MimicUsesTheOwnersGrowthButOnlyTheRealCardGrows()
        {
            var s = Selecting(Fours, Reds, new[] { "C41", "C55" });
            Do(s, CommandKind.Submit);
            // p1.1.1: base 20 + 12 (real) + 12 (mimic). p1.1.5 (T-004): x13.5 x4.5 = 44 x 60.75 = 2673.
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("2673")); Assert.That(Growth(s, "C55"), Is.EqualTo(3), "One real card, one growth step.");
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            // base 20 + 15 (real) + 15 (mimic reads the same value) = 50; p1.1.5: x60.75 = 3037.5.
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("3037")); Assert.That(Growth(s, "C55"), Is.EqualTo(6));
            Assert.That(s.State.controllers.Single(c => c.definitionId == "C41").state.growth, Is.Zero);
        }

        [Test] public void V09_C62GrowsOnEveryRollAndTheSubmissionOfThatHandReadsIt()
        {
            // p1.1.1 section 5: +1 right after every successful roll; three rolls in one hand: +12 + 3 = +15 for that hand.
            var s = Ready("C62"); Do(s, CommandKind.Roll); Assert.That(Growth(s, "C62"), Is.EqualTo(1));
            Do(s, CommandKind.Roll); Assert.That(Growth(s, "C62"), Is.EqualTo(2));
            Do(s, CommandKind.Roll); Lock(s, "D001"); Do(s, CommandKind.Submit);
            Assert.That(s.State.lastSubmission.breakdown.controllerBaseAdds.Single(a => a.abilityId == "C62").amount, Is.EqualTo("15"));

            // C90 was removed in p1.1.1 and glass no longer breaks on a roll (section 7.3): whatever the ticket, the
            // roll keeps all five dice, draws nothing from the effect stream, and C62 still grows.
            foreach (int ticket in new[] { 0, 99 })
            {
                var glass = Edit(Ready("C62"), x => { x.dice[0].isGlass = true; x.effectRngState = SeedWithFirstTicket(100, ticket); });
                uint before = glass.State.effectRngState; Do(glass, CommandKind.Roll);
                Assert.That(glass.State.dice.Count, Is.EqualTo(5)); Assert.That(glass.State.effectRngState, Is.EqualTo(before)); Assert.That(Growth(glass, "C62"), Is.EqualTo(1));
            }
        }

        [Test] public void V09_StageClearGrowsC58C59PaysC95WidensInterestWithC96AndRaisesResaleWithC99()
        {
            var s = Selecting(Fours, Reds, new[] { "C58", "C59", "C99", "C95", "C96" });
            s = Edit(s, x => x.gold = 40); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
            var r = s.State.lastStageSettlement;
            Assert.That(r.interestPrincipalCap, Is.EqualTo(50)); Assert.That(r.interestPrincipal, Is.EqualTo(40)); Assert.That(r.interest, Is.EqualTo(8));
            Assert.That(r.controllerIncome, Is.EqualTo(3)); Assert.That(r.unusedSubmissionReward, Is.EqualTo(2));
            Assert.That(r.goldAfter, Is.EqualTo(40 + 5 + 2 + 8 + 3)); Assert.That(s.State.gold, Is.EqualTo(58));
            Assert.That(Growth(s, "C58"), Is.EqualTo(15), "p1.1.1: +0.15 per cleared stage"); Assert.That(Growth(s, "C59"), Is.EqualTo(6), "p1.1.1 (calibrated): +3 for each of the two unused submissions");
            Assert.That(s.State.controllers.All(c => c.state.saleBonus == 1), Is.True, "C99 raises every owned controller, itself included.");
            Do(s, CommandKind.Continue);
            string id = s.State.controllers.Single(c => c.definitionId == "C58").instanceId;
            Assert.That(s.GetControllerSalePrice(id), Is.EqualTo(7 / 2 + 1), "p1.1.1: C58 costs 7");
            Do(s, CommandKind.Sell, c => c.itemInstanceId = id); Assert.That(s.State.gold, Is.EqualTo(62));
            Assert.That(new GameSession(cfg, new MemorySaveStore(), s.State).State.gold, Is.EqualTo(62), "The settlement with the new income fields restores.");
        }

        [Test] public void V09_C60GrowsOnDieUpgradesAndC61OnEveryLevelGained()
        {
            string upgrade = null, hand = null;
            var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C60", "C61"); upgrade = PutOffer(x, "die_upgrade", "U01"); hand = PutOffer(x, "hand_upgrade", "pair"); });
            Do(s, CommandKind.Buy, c => { c.offerId = upgrade; c.targetDieId = s.State.dice[0].dieId; c.targetFaceId = "F02"; });
            // p1.1.1 section 5: C60 +0.5 per die-upgrade purchase, C61 +0.5 per level actually gained (hundredths).
            Assert.That(Growth(s, "C60"), Is.EqualTo(50)); Assert.That(Growth(s, "C61"), Is.Zero);
            Do(s, CommandKind.Buy, c => c.offerId = hand); Assert.That(Growth(s, "C61"), Is.EqualTo(50));
            Do(s, CommandKind.Study, c => c.handId = "trips"); Assert.That(Growth(s, "C61"), Is.EqualTo(100));
            Assert.That(Growth(s, "C60"), Is.EqualTo(50), "Hand upgrades are not die upgrades.");

            var upgraded = Edit(Selecting(Fours, Reds, new[] { "C43", "C61" }), x => x.previousPrimaryHandId = "five_kind");
            Do(upgraded, CommandKind.Submit);
            Assert.That(upgraded.State.handLevels.Single(h => h.handId == "five_kind").level, Is.EqualTo(1));
            Assert.That(Growth(upgraded, "C61"), Is.EqualTo(50), "The level granted by C43 counts.");
        }

        [Test] public void V09_C97PaysWhenOneSubmissionReachesHalfTheTargetAtMostTwiceAStage()
        {
            var weak = Selecting(new[] { 1 }, new[] { "blue" }, new[] { "C97" });
            Do(weak, CommandKind.Submit);
            // 1 pip x all blue 3 = 3, far below half of 300.
            Assert.That(weak.State.gold, Is.Zero); Assert.That(weak.State.stage.warIncomeCount, Is.Zero);

            var s = Selecting(Fours, Reds, new[] { "C97" });
            Do(s, CommandKind.Submit); Assert.That(s.State.gold, Is.EqualTo(3)); Assert.That(s.State.stage.warIncomeCount, Is.EqualTo(1));
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); Assert.That(s.State.gold, Is.EqualTo(6));
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            Assert.That(s.State.stage.warIncomeCount, Is.EqualTo(2), "The third qualifying submission pays nothing.");
            Assert.That(s.State.lastStageSettlement.goldBefore, Is.EqualTo(6));
        }

        [Test] public void V09_C97ComparesAgainstExactlyHalfTheTarget()
        {
            // p1.1.5 (TEST_CHANGES T-007): stage 1 of D1 has the target 120, half is 60. One blue 5: 5 x (scatter 1 + blue 1) = 10 < 60.
            Assert.That(cfg.StageNormalTarget("D1", 0), Is.EqualTo("120"));
            var below = Selecting(new[] { 5 }, new[] { "blue" }, new[] { "C97" }); Do(below, CommandKind.Submit);
            Assert.That(below.State.lastSubmission.breakdown.score, Is.EqualTo("10")); Assert.That(below.State.gold, Is.Zero);
            // Exactly 60: three 4s, one red and two blue (trips, mixed colours, no colour term, a red group of one): 12 x 5 = 60.
            var exact = Selecting(new[] { 4, 4, 4 }, new[] { "red", "blue", "blue" }, new[] { "C97" }); Do(exact, CommandKind.Submit);
            Assert.That(exact.State.lastSubmission.breakdown.score, Is.EqualTo("60")); Assert.That(exact.State.gold, Is.EqualTo(3));
        }

        [Test] public void V09_C98LowersControllerAndDieUpgradePricesPerSourceWithAFloorOfOne()
        {
            string cheap = null, dear = null, smooth = null, gold = null, swap = null;
            // p1.1.1: C02 is a unique multiplier card now (section 9.3), so the same-name copy is C06 (list 4).
            var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C98", "C06"); cheap = PutOffer(x, "controller", "C13"); dear = PutOffer(x, "controller", "C42");
                smooth = PutOffer(x, "die_upgrade", "U01"); gold = PutOffer(x, "die_upgrade", "U06"); swap = Enchanted(x, "C06", "mult2"); });
            Func<string, ShopOffer> offer = id => s.State.shop.offers.Single(o => o.offerId == id);
            Assert.That(s.GetOfferPrice(offer(cheap)), Is.EqualTo(1)); Assert.That(s.GetOfferPrice(offer(dear)), Is.EqualTo(5));
            Assert.That(s.GetOfferPrice(offer(smooth)), Is.EqualTo(1), "1 - 1 stays at the floor of 1."); Assert.That(s.GetOfferPrice(offer(gold)), Is.EqualTo(2));
            // v1.1 rewrite (RULES_DELTA): a same-name copy is not traded in. p1.1.1: list 4 + mult2 premium 5 - 1 = 8.
            Assert.That(s.GetOfferPrice(offer(swap)), Is.EqualTo(8)); Assert.That(s.GetOfferTradeIn(offer(swap)), Is.Zero); Assert.That(s.GetOfferNetPrice(offer(swap)), Is.EqualTo(8));
            long held = s.State.gold; Do(s, CommandKind.Buy, c => c.offerId = swap);
            Assert.That(s.State.gold, Is.EqualTo(held - 8)); Assert.That(s.State.controllers.Count(c => c.definitionId == "C06"), Is.EqualTo(2));

            var twice = Edit(Shop(), x => { x.gold = 100; Equip(x, "C41", "C98"); cheap = PutOffer(x, "controller", "C13"); dear = PutOffer(x, "controller", "C42"); });
            Assert.That(twice.GetOfferPrice(twice.State.shop.offers.Single(o => o.offerId == cheap)), Is.EqualTo(1));
            Assert.That(twice.GetOfferPrice(twice.State.shop.offers.Single(o => o.offerId == dear)), Is.EqualTo(4), "A mimic of C98 is a second source.");
            long before = twice.State.gold; Do(twice, CommandKind.Buy, c => c.offerId = dear); Assert.That(twice.State.gold, Is.EqualTo(before - 4));
        }

        // v1.1.3 (RULES_DELTA 6.2): replaces V09_AltarDestroysItsRightNeighbourAtStageStartAndGainsFifteenHundredthsPerGoldOfItsPrice.
        // The altar destroys nothing when a stage starts; the first card sale of a shop that it receives grows it by the
        // sold card's base price x 0.04 (enchantment premium not counted), once per shop.
        [Test] public void V09_AltarNoLongerDestroysAndGrowsOnTheFirstReceivingSaleOfAShop()
        {
            var s = Edit(New(), x => Equip(x, "C13", "C100", "C50", "C46"));
            var start = Do(s, CommandKind.StartStage);
            Assert.That(s.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C13", "C100", "C50", "C46" }));
            Assert.That(Growth(s, "C100"), Is.Zero); Assert.That(start.receipt.effects.Count(e => e.kind == "ControllerSacrificed"), Is.Zero);
            Assert.That(ControllerRules.AltarPlan(s.State.controllers), Is.Empty);

            var shop = Edit(Shop(), x => { Equip(x, "C13", "C100", "C50", "C46"); x.controllers.Single(c => c.definitionId == "C50").enchantmentId = "slotless"; });
            var sale = Do(shop, CommandKind.Sell, c => c.itemInstanceId = shop.State.controllers.Single(v => v.definitionId == "C50").instanceId);
            Assert.That(Growth(shop, "C100"), Is.EqualTo(16), "C50 costs 4: 4 x 0.04 = +0.16, in hundredths; the slotless premium does not count.");
            Assert.That(sale.receipt.effects.Count(e => e.kind == "AltarGrown"), Is.EqualTo(1)); Assert.That(shop.State.shop.altarGrowthCount, Is.EqualTo(1));
            Do(shop, CommandKind.Sell, c => c.itemInstanceId = shop.State.controllers.Single(v => v.definitionId == "C46").instanceId);
            Assert.That(Growth(shop, "C100"), Is.EqualTo(16), "only the first receiving sale of a shop grows it");
        }

        // v1.1.3 (RULES_DELTA 6.2): replaces V09_AnAltarDestroyedByAnotherAltarDoesNotAct. A sale without an altar to receive
        // it does not use up the shop's growth, and selling the altar itself grows nothing.
        [Test] public void V09_ASaleWithoutAnAltarKeepsTheShopsGrowthAndSellingTheAltarGrowsNothing()
        {
            var shop = Edit(Shop(), x => { x.gold = 100; Equip(x, "C13", "C50"); });
            Do(shop, CommandKind.Sell, c => c.itemInstanceId = shop.State.controllers.Single(v => v.definitionId == "C13").instanceId);
            Assert.That(shop.State.shop.altarGrowthCount, Is.Zero);
            string altar = null; shop = Edit(shop, x => altar = PutOffer(x, "controller", "C100")); Do(shop, CommandKind.Buy, c => c.offerId = altar);
            Do(shop, CommandKind.Sell, c => c.itemInstanceId = shop.State.controllers.Single(v => v.definitionId == "C50").instanceId);
            Assert.That(Growth(shop, "C100"), Is.EqualTo(16));

            var alone = Edit(Shop(), x => Equip(x, "C100"));
            var sale = Do(alone, CommandKind.Sell, c => c.itemInstanceId = alone.State.controllers.Single().instanceId);
            Assert.That(sale.receipt.effects.Count(e => e.kind == "AltarGrown"), Is.Zero); Assert.That(alone.State.shop.altarGrowthCount, Is.Zero);
        }

        // v1.1.3: replaces V09_MimicOfTheAltarSharesItsMultiplierButNeverSacrifices. The mimic shares the altar's value and
        // nothing is destroyed: 20 x 12 x 4.5 x 1.5 = 1620; the altar and its mimic each multiply by 1.25: 1620 x 1.5625 = 2531.25.
        [Test] public void V09_MimicOfTheAltarSharesItsMultiplier()
        {
            var s = Edit(New(), x => Equip(x, "C41", "C100", "C13"));
            Do(s, CommandKind.StartStage);
            Assert.That(s.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C41", "C100", "C13" }));
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("1898")); // p1.1.5 (T-004): 1215 x 1.5625
        }

        // ---- added after the independent review (docs/tasks/P0-V09.md): real rolls, altar previews, mimic stacking,
        // last-submission cards, replacement, the slot service with a discount, and a normal (non-debug) save.
        private static bool Triggered(GameSession s, string definitionId)
        {
            string instance = s.State.lastSubmission.snapshot.equippedControllers.Single(c => c.definitionId == definitionId).instanceId;
            return s.State.lastSubmission.breakdown.triggeredSourceIds.Contains(instance);
        }

        [Test] public void V09_RealRollsDecideC75C76C77()
        {
            var thrice = Ready("C75", "C76", "C77");
            Do(thrice, CommandKind.Roll); Do(thrice, CommandKind.Roll); Do(thrice, CommandKind.Roll);
            Lock(thrice, "D001"); Do(thrice, CommandKind.Submit);
            var snapshot = thrice.State.lastSubmission.snapshot; var b = thrice.State.lastSubmission.breakdown;
            Assert.That(snapshot.rollsUsed, Is.EqualTo(3)); Assert.That(snapshot.rollsRemaining, Is.Zero); Assert.That(snapshot.poolDice.Length, Is.EqualTo(4));
            Assert.That(Triggered(thrice, "C75"), Is.False, "Three rolls: no +4.5."); Assert.That(Triggered(thrice, "C77"), Is.True, "No rolls left: +2.5.");
            Assert.That(b.controllerBaseAdds, Is.Empty); Assert.That(b.pipContributions, Is.EqualTo(new long[] { snapshot.dice.Single().currentPip + 10 }), "v1.2 (3.1; T-206, T-234): +5 on the middle die for each roll after the first");

            var once = Ready("C75", "C76", "C77");
            Do(once, CommandKind.Roll); Lock(once, "D001"); Do(once, CommandKind.Submit);
            Assert.That(once.State.lastSubmission.snapshot.rollsUsed, Is.EqualTo(1)); Assert.That(once.State.lastSubmission.snapshot.rollsRemaining, Is.EqualTo(2));
            Assert.That(Triggered(once, "C75"), Is.True); Assert.That(Triggered(once, "C76"), Is.False); Assert.That(Triggered(once, "C77"), Is.False);
        }

        // v1.1.3 (RULES_DELTA 6.2): replaces V09_StagePreviewQuotesBudgetsForTheControllersThatSurviveTheAltar. Nothing is
        // destroyed any more, so the preview quotes every card next to the altar.
        [Test] public void V09_StagePreviewQuotesEveryCardNextToTheAltar()
        {
            var s = Edit(New(), x => Equip(x, "C100", "C101", "C21"));
            Assert.That(ControllerRules.AltarPlan(s.State.controllers), Is.Empty);
            Assert.That(s.InitialSubmissions, Is.EqualTo(2)); Assert.That(s.InitialRolls, Is.EqualTo(3)); Assert.That(s.EffectiveCapacity, Is.EqualTo(6));
            Do(s, CommandKind.StartStage);
            Assert.That(s.State.stage.remainingSubmissions, Is.EqualTo(2)); Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(3)); Assert.That(s.State.stage.capacity, Is.EqualTo(6));
        }

        [Test] public void V09_MimicIsASecondSourceOfStageIncomeAndOfTheInterestCap()
        {
            var income = Selecting(Fours, Reds, new[] { "C41", "C95", "C96" });
            income = Edit(income, x => x.gold = 60); Do(income, CommandKind.Submit); Do(income, CommandKind.EndStage);
            var r = income.State.lastStageSettlement;
            Assert.That(r.controllerIncome, Is.EqualTo(6), "C95 and its mimic"); Assert.That(r.interestPrincipalCap, Is.EqualTo(50)); Assert.That(r.interest, Is.EqualTo(10));

            var cap = Selecting(Fours, Reds, new[] { "C41", "C96" });
            cap = Edit(cap, x => x.gold = 200); Do(cap, CommandKind.Submit); Do(cap, CommandKind.EndStage);
            Assert.That(cap.State.lastStageSettlement.interestPrincipalCap, Is.EqualTo(75)); Assert.That(cap.State.lastStageSettlement.interest, Is.EqualTo(15));
        }

        // p1.1.5 (RULES_DELTA 4.5, 4.3; TEST_CHANGES T-008): replaces V09_C68AndC102OnlyActOnTheLastSubmissionOfTheStage. C68 now also
        // acts on the first submission of the stage; C102 still only on the last, with its growing +9.
        [Test] public void V115_C68ActsOnTheFirstAndTheLastSubmissionAndC102OnlyOnTheLast()
        {
            var s = Selecting(Fours, Reds, new[] { "C102", "C68" });
            // Five red 4s are 20 x (12 + 1.5) x 4.5 = 1215; on the first submission every die counts twice: base 40 -> 2430.
            Do(s, CommandKind.Submit); Assert.That(s.State.lastSubmission.breakdown.pipRetriggers, Is.EqualTo(new[] { 1, 1, 1, 1, 1 }));
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("2430")); Assert.That(Triggered(s, "C102"), Is.False);
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("1215"));
            Assert.That(Triggered(s, "C68"), Is.False, "the middle submission is neither the first nor the last");
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            // Last chance: every die counts twice (base 40), and C102 adds +9: 40 x 13.5 x 4.5 x (1 + 9) = 24300.
            Assert.That(s.State.lastSubmission.snapshot.submissionsRemainingBefore, Is.EqualTo(1));
            Assert.That(s.State.lastSubmission.breakdown.pipRetriggers, Is.EqualTo(new[] { 1, 1, 1, 1, 1 }));
            Assert.That(s.State.lastSubmission.breakdown.score, Is.EqualTo("24300"));
        }

        // v1.1 rewrite (RULES_DELTA): buying a second copy of a grown card neither trades the old one in nor touches it. The
        // new copy starts from zero; the old one keeps its growth and sale bonus and still sells for them on its own.
        [Test] public void V09_ASecondCopyOfAGrownCardStartsFromZeroAndTheFirstKeepsItsGrowthAndBonus()
        {
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C55"); x.controllers[0].state.growth = 40; x.controllers[0].state.saleBonus = 3; offer = Enchanted(x, "C55", "base10"); });
            var quoted = s.State.shop.offers.Single(o => o.offerId == offer); string first = s.State.controllers[0].instanceId;
            // List 4 + base10 premium 2 = 6, paid in full.
            Assert.That(s.GetOfferPrice(quoted), Is.EqualTo(6)); Assert.That(s.GetOfferTradeIn(quoted), Is.Zero); Assert.That(s.GetOfferNetPrice(quoted), Is.EqualTo(6));
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.gold, Is.EqualTo(94)); Assert.That(s.State.controllers.Count, Is.EqualTo(2));
            var old = s.State.controllers[0]; var card = s.State.controllers[1];
            Assert.That(old.instanceId, Is.EqualTo(first)); Assert.That(old.state.growth, Is.EqualTo(40)); Assert.That(old.state.saleBonus, Is.EqualTo(3));
            Assert.That(card.enchantmentId, Is.EqualTo("base10")); Assert.That(card.state.growth, Is.Zero); Assert.That(card.state.saleBonus, Is.Zero);
            Assert.That(s.GetControllerSalePrice(first), Is.EqualTo(5), "half of 4 plus the bonus of 3");
            Do(s, CommandKind.Sell, c => c.itemInstanceId = first); Assert.That(s.State.gold, Is.EqualTo(99));
            Assert.That(s.State.controllers.Single().instanceId, Is.EqualTo(card.instanceId));
        }

        [Test] public void V09_SlotServiceTakesTheItemDiscountAndIsNeverOfferedAtSevenSlots()
        {
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; x.itemDiscount = 2; offer = PutOffer(x, "service", "O08"); });
            Assert.That(s.GetOfferPrice(s.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(6));
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            s = Edit(s, x => offer = PutOffer(x, "service", "O08"));
            Assert.That(s.GetOfferPrice(s.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(12));

            int offeredAtFive = 0;
            for (uint seed = 1; seed <= 40; seed++)
                foreach (int slots in new[] { 5, 7 })
                {
                    var stage = Selecting(Fours, Reds); Do(stage, CommandKind.Submit); Do(stage, CommandKind.EndStage);
                    stage = Edit(stage, x => { x.controllerSlots = slots; x.controllerSlotPurchases = slots - 5; x.shopRngState = new GameRng(seed).State; });
                    Do(stage, CommandKind.Continue);
                    var services = stage.State.shop.offers.Where(o => o.category == "service").Select(o => o.contentId).ToArray();
                    Assert.That(services.Length, Is.EqualTo(2)); Assert.That(services.Distinct().Count(), Is.EqualTo(2));
                    if (slots == 7) Assert.That(services, Has.None.EqualTo("O08"), "seed " + seed);
                    else if (services.Contains("O08")) offeredAtFive++;
                }
            Assert.That(offeredAtFive, Is.GreaterThan(0), "The slot service does appear while slots can still be bought.");
        }

        // v1.1 rewrite (RULES_DELTA): same-name copies are legal in a normal save; the slot count is still enforced, for copies too.
        [Test] public void V09_ANormalSaveEnforcesItsOwnSlotCountAndAcceptsSameNameCopies()
        {
            Func<Action<RunState>, RunState> normal = edit => { var state = New().State; edit(state); return state; };
            Assert.That(new GameSession(cfg, new MemorySaveStore(), normal(x => Equip(x, "C01", "C02", "C03", "C06", "C08"))).State.controllers.Count, Is.EqualTo(5));
            // Equip raises controllerSlots to the count it is given; a normal save must then also record the purchase.
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), normal(x => Equip(x, "C01", "C02", "C03", "C06", "C08", "C13"))), Throws.Exception);
            Assert.That(new GameSession(cfg, new MemorySaveStore(), normal(x => { Equip(x, "C01", "C02", "C03", "C06", "C08", "C13"); x.controllerSlotPurchases = 1; })).State.controllerSlots, Is.EqualTo(6));
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), normal(x => { Equip(x, "C01", "C02", "C03", "C06", "C08", "C13"); x.controllerSlots = 5; })), Throws.Exception, "Six ordinary cards do not fit five slots.");
            var copies = new GameSession(cfg, new MemorySaveStore(), normal(x => { Equip(x, "C55", "C55"); x.controllerSlots = cfg.initialControllerSlots; })).State;
            Assert.That(copies.isDebug, Is.False); Assert.That(copies.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C55", "C55" }), "Copies are a normal construction since v1.1.");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), normal(x => { Equip(x, "C55", "C55", "C55", "C55", "C55", "C55"); x.controllerSlots = 5; })), Throws.Exception, "Six ordinary copies do not fit five slots either.");
            var full = normal(x => { Equip(x, "C01", "C02", "C03", "C06", "C08", "C13", "C14"); x.controllerSlotPurchases = 2; foreach (string id in new[] { "C17", "C19", "C20" }) { int serial = x.nextItemSerial++; x.controllers.Add(new ControllerInstance { definitionId = id, enchantmentId = "slotless", acquiredSerial = serial, instanceId = "ITEM_" + serial.ToString("D5") }); } });
            Assert.That(new GameSession(cfg, new MemorySaveStore(), full).State.controllers.Count, Is.EqualTo(10), "Seven slots plus three slotless cards is the legal maximum.");
        }

        [Test] public void V09_GrowthBelongsOnlyToGrowthCardsAndNeverToShopOffers()
        {
            var state = Edit(New(), x => Equip(x, "C13")).State; state.isDebug = false; state.debugWorkspace = false;
            state.controllers[0].state.growth = 5;
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), state), Throws.Exception, "C13 has no growth value.");

            string offer = null; var shop = Edit(Shop(), x => { offer = PutOffer(x, "controller", "C55"); }).State;
            shop.shop.offers.Single(o => o.offerId == offer).controller.state.growth = 2;
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), shop), Throws.Exception, "An offer starts at zero growth.");
        }

        [Test] public void V09_SellingAGrowthCardAndBuyingItAgainStartsFromZero()
        {
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; Equip(x, "C55"); x.controllers[0].state.growth = 40; offer = PutOffer(x, "controller", "C55"); });
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single().instanceId);
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Growth(s, "C55"), Is.Zero);
        }
    }
}
