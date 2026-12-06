using System;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// p1.1.3 session behaviour (docs/specs/v113/RULES_DELTA.md sections 2, 3, 4, 6 and 7): the submission bar of a hand
    /// under B25, hand upgrades that no longer follow the bar, new dice bought by replacing one when the permanent dice
    /// are full, the special dice loot, and the new cards in a played hand. Expected numbers are worked out from the rule
    /// text. The reference hand is five red 4s with no roll left: 20 base x 12 (five of a kind) x 4.5 (red group of 5) x
    /// (1 + 0.5 all red) = 1620.
    /// </summary>
    public sealed class V113SessionTests : SessionTestSupport
    {
        private static uint SeedFor(params int[] rangeTicketPairs)
        {
            for (uint seed = 1; seed < 20000000; seed++)
            {
                var rng = new GameRng(seed); bool match = true;
                for (int i = 0; match && i < rangeTicketPairs.Length; i += 2) match = rng.NextIndex(rangeTicketPairs[i]) == rangeTicketPairs[i + 1];
                if (match) return seed;
            }
            throw new InvalidOperationException("No seed found for the requested tickets.");
        }
        private GameSession ShopAfterStage(int index, Action<RunState> edit = null) => Edit(Shop(), x =>
        {
            var def = cfg.stages[index]; x.stage.stageIndex = index; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, index); x.stage.score = x.stage.target; // v1.1.5 (TEST_CHANGES T-001)
            x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
            x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
            edit?.Invoke(x);
        });
        private GameSession Boss(string modifierId, Action<RunState> edit, params string[] controllers)
        {
            var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = modifierId; Equip(x, controllers); edit?.Invoke(x); });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); return s;
        }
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
        private void AddPermanentDice(RunState x, int upTo) { while (x.dice.Count(d => d.lifetime == "permanent") < upTo) x.dice.Add(DiceFactory.CreateStandard(cfg, x.nextDieSerial++)); }
        private static ShopOffer[] NewDice(RunState x) => x.shop.offers.Where(o => o.category == "new_die" && string.IsNullOrEmpty(o.groupId)).ToArray();
        private static ShopOffer[] Loot(GameSession s) => s.State.shop.offers.Where(o => o.groupId == "LOOT").ToArray();

        // ---- Section 2: the submission bar of a hand ----

        [Test] public void V113_TheBarFollowsTheHandAndKeepsTheStagesExtraSlot()
        {
            // B25 draws one card per hand. Row: C22 (+2), C13. Hand 1 draws C13: 7 slots. The extra slot (I12) is used: 8.
            // Hand 2 draws C22: 5 + 1 = 6 slots. Hand 3 draws C13 again: 5 + 2 + 1 = 8.
            string slot = null;
            var s = Boss("B25", x => { slot = AddItem(x, "I12"); x.effectRngState = SeedFor(2, 1, 2, 0, 2, 1); }, "C22", "C13");
            Assert.That(s.State.stage.capacity, Is.EqualTo(7));
            Do(s, CommandKind.UseItem, c => c.itemInstanceId = slot); Assert.That(s.State.stage.capacity, Is.EqualTo(8)); Assert.That(s.State.stage.itemCapacityBonus, Is.EqualTo(1));
            s = Force(s, new[] { 1, 2 }, "blue"); Do(s, CommandKind.Submit);
            Assert.That(s.State.hand.disabledControllerIds, Is.EqualTo(new[] { s.State.controllers[0].instanceId })); Assert.That(s.State.stage.capacity, Is.EqualTo(6));
            Assert.That(s.EffectiveCapacity, Is.EqualTo(6));
            s = Force(s, new[] { 1, 2 }, "blue"); Do(s, CommandKind.Submit); Assert.That(s.State.stage.capacity, Is.EqualTo(8));
        }

        [Test] public void V113_ADisabledSimplifierGivesItsSlotBackForTheHandAndAMimicOfTheBigBarGivesNothing()
        {
            // C09 (-1 slot, x2.5) disabled in the first hand: 5 slots, no factor. A mimic copying the disabled C22 adds nothing.
            var s = Boss("B25", x => x.effectRngState = SeedFor(2, 0), "C09", "C13");
            Assert.That(s.State.stage.capacity, Is.EqualTo(5));
            s = Force(s, new[] { 4, 4, 4, 4, 4 }, "red"); var receipt = Do(s, CommandKind.Submit).receipt;
            Assert.That(receipt.submission.breakdown.multiplierFactors, Is.Empty); Assert.That(receipt.score, Is.EqualTo("1215")); // p1.1.5 (T-004)
            var mimic = Boss("B25", x => x.effectRngState = SeedFor(3, 1), "C41", "C22", "C13");
            Assert.That(mimic.State.hand.disabledControllerIds, Is.EqualTo(new[] { mimic.State.controllers[1].instanceId })); Assert.That(mimic.State.stage.capacity, Is.EqualTo(5));
            var copied = Boss("B25", x => x.effectRngState = SeedFor(3, 2), "C41", "C22", "C13");
            Assert.That(copied.State.stage.capacity, Is.EqualTo(8), "5 + 2 (C22) + 2 (its mimic), capped at 8 anyway");
        }

        // ---- Section 3: hand upgrades no longer follow the bar ----

        [Test] public void V113_ASevenOfAKindOfferStaysWhileCapacityCardsAreBoughtSoldAndReordered()
        {
            string bar = null, upgrade = null;
            var s = Edit(Shop(), x => { x.gold = 200; AddPermanentDice(x, 7); Equip(x, "C41", "C13"); bar = PutOffer(x, "controller", "C22"); upgrade = PutOffer(x, "hand_upgrade", "seven_kind"); });
            Assert.That(s.LegalStudyHands(), Does.Contain("seven_kind")); Assert.That(s.PurchaseError(upgrade), Is.Null, "five slots, the offer is still buyable");
            Assert.That(s.HandNotPlayableNow("seven_kind", out int need, out int now, out int dice), Is.True); Assert.That((need, now, dice), Is.EqualTo((7, 5, 7)));
            Do(s, CommandKind.Buy, c => c.offerId = bar); Assert.That(s.EffectiveCapacity, Is.EqualTo(7));
            Assert.That(s.LegalStudyHands(), Does.Contain("seven_kind")); Assert.That(s.HandNotPlayableNow("seven_kind", out _, out _, out _), Is.False);
            // Reorder: the mimic now copies C13 instead of nothing, then C22 again; the offer never changes.
            var order = s.State.controllers.Select(c => c.instanceId).ToArray();
            Do(s, CommandKind.ReorderControllers, c => c.controllerIds = new[] { order[1], order[0], order[2] });
            Assert.That(s.LegalStudyHands(), Does.Contain("seven_kind")); Assert.That(s.PurchaseError(upgrade), Is.Null);
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single(v => v.definitionId == "C22").instanceId);
            Assert.That(s.EffectiveCapacity, Is.EqualTo(5)); Assert.That(s.LegalStudyHands(), Does.Contain("seven_kind")); Assert.That(s.PurchaseError(upgrade), Is.Null);
            Do(s, CommandKind.Buy, c => c.offerId = upgrade); Assert.That(s.State.handLevels.Single(h => h.handId == "seven_kind").level, Is.EqualTo(1));
            // Without seven permanent dice the hand still cannot be upgraded (requirePermanentDice).
            var few = Edit(Shop(), x => { AddPermanentDice(x, 6); Equip(x, "C22"); });
            Assert.That(few.LegalStudyHands(), Does.Not.Contain("seven_kind"));
        }

        [Test] public void V113_TheShelfDrawsUpgradesWithoutLookingAtTheBar()
        {
            // With seven dice and five slots, over many shops the shelf does offer seven of a kind.
            bool seen = false;
            for (uint seed = 1; seed <= 300 && !seen; seed++)
            {
                var s = Selecting(Fours, new[] { "red", "red", "red", "red", "red" }); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
                s = Edit(s, x => { AddPermanentDice(x, 7); x.shopRngState = new GameRng(seed).State; }); Do(s, CommandKind.Continue);
                seen = s.State.shop.offers.Any(o => o.category == "hand_upgrade" && o.contentId == "seven_kind");
            }
            Assert.That(seen, Is.True);
        }

        // ---- Section 4: new dice by replacement ----

        [Test] public void V113_AFullPlayerStillSeesNewDiceAndBuysOneByReplacing()
        {
            var s = Selecting(Fours, new[] { "red", "red", "red", "red", "red" }); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
            s = Edit(s, x => { AddPermanentDice(x, 8); x.gold = 100; }); Do(s, CommandKind.Continue);
            var offers = NewDice(s.State); Assert.That(offers.Length, Is.EqualTo(2), "offered although eight permanent dice are held");
            Assert.That(s.PurchaseError(offers[0].offerId), Is.EqualTo(GameSession.NewDieNeedsReplacement));
            string old = s.State.dice[2].dieId; Assert.That(s.PurchaseError(offers[0].offerId, old), Is.Null);
            Assert.That(s.PurchaseError(offers[0].offerId, "D999"), Is.Not.Null);
            long gold = s.State.gold; int price = s.GetOfferPrice(offers[0]);
            var bought = Do(s, CommandKind.Buy, c => { c.offerId = offers[0].offerId; c.targetDieId = old; });
            Assert.That(s.State.dice.Count(d => d.lifetime == "permanent"), Is.EqualTo(8)); Assert.That(s.State.dice.Select(d => d.dieId), Has.No.Member(old));
            Assert.That(s.State.gold, Is.EqualTo(gold - price), "no refund for the replaced die");
            Assert.That(s.State.dice.Last().faces.Select(f => f.permanentPip), Is.EqualTo(offers[0].die.faces.Select(f => f.permanentPip)));
            Assert.That(bought.receipt.effects.Select(e => e.kind), Is.EqualTo(new[] { "DieReplaced", "DieAdded", "Purchased" }));
        }

        [Test] public void V113_ABelowFullPlayerMayAddOrReplace()
        {
            var s = Edit(Shop(), x => x.gold = 100); var offers = NewDice(s.State);
            Assert.That(s.PurchaseError(offers[0].offerId), Is.Null);
            Do(s, CommandKind.Buy, c => { c.offerId = offers[0].offerId; c.targetDieId = "D001"; }); Assert.That(s.State.dice.Count, Is.EqualTo(5));
            Do(s, CommandKind.Buy, c => c.offerId = offers[1].offerId); Assert.That(s.State.dice.Count, Is.EqualTo(6));
            // A temporary die is never a replacement target.
            string offer = null; var temp = Edit(Shop(), x => { x.gold = 100; x.dice[4].lifetime = "stage_temporary"; x.dice[4].createdStageId = x.stage.stageId; offer = NewDice(x)[0].offerId; });
            var c2 = Command(temp, CommandKind.Buy); c2.offerId = offer; c2.targetDieId = temp.State.dice[4].dieId; var before = temp.State;
            Assert.That(temp.Execute(c2).accepted, Is.False); AssertUnchanged(before, temp.State);
        }

        // ---- Section 7: the special dice loot ----

        [Test] public void V113_SpecialDiceAreOfferedWhenFullAndEachClaimReplacesADie()
        {
            var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = "B13"; x.cycles[0].lootKind = "L5"; AddPermanentDice(x, 8); });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue);
            var dice = Loot(s).Where(o => o.category == "new_die").ToArray(); Assert.That(dice.Length, Is.EqualTo(3)); Assert.That(s.ShopGroups().Single().picks, Is.EqualTo(2));
            Assert.That(s.PurchaseError(dice[0].offerId), Is.EqualTo(GameSession.NewDieNeedsReplacement));
            string first = s.State.dice[0].dieId, second = s.State.dice[1].dieId;
            Do(s, CommandKind.Buy, c => { c.offerId = dice[0].offerId; c.targetDieId = first; }); Assert.That(s.ShopGroups().Single().closed, Is.False);
            Do(s, CommandKind.Buy, c => { c.offerId = dice[1].offerId; c.targetDieId = second; }); Assert.That(s.ShopGroups().Single().closed, Is.True);
            Assert.That(s.State.dice.Count(d => d.lifetime == "permanent"), Is.EqualTo(8)); Assert.That(s.State.dice.Select(d => d.dieId), Has.No.Member(first).And.No.Member(second));
            var third = Command(s, CommandKind.Buy); third.offerId = dice[2].offerId; third.targetDieId = s.State.dice[2].dieId; Assert.That(s.Execute(third).accepted, Is.False, "two picks");
        }

        [Test] public void V113_OnePipDiceTakeTheMostCommonPrintedPips()
        {
            // All permanent faces 6 except one die of 3s: pip ranking 6, 3. Every template is drawn over many seeds.
            var seenTemplates = new System.Collections.Generic.HashSet<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                var s = ShopAfterStage(1, x =>
                {
                    x.cycles[0].modifierId = "B13"; x.cycles[0].lootKind = "L5"; x.shopRngState = new GameRng(seed).State;
                    foreach (var d in x.dice) foreach (var f in d.faces) f.permanentPip = 6; foreach (var f in x.dice[4].faces) f.permanentPip = 3;
                });
                Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
                s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue);
                var dice = Loot(s).Where(o => o.category == "new_die").Select(o => o.die).ToArray();
                var onePip = dice.Where(d => d.faces.Select(f => f.permanentPip).Distinct().Count() == 1).ToArray();
                // The k-th one-pip die takes rank k; past the last rank it keeps the last one (6, then 3, then 3).
                Assert.That(onePip.Select(d => d.faces[0].permanentPip), Is.EqualTo(onePip.Select((d, i) => i == 0 ? 6 : 3)), "seed " + seed);
                foreach (var d in dice) seenTemplates.Add(d.faces.All(f => f.isGold) ? "gilded" : d.isGlass ? "glass" : d.faces.All(f => f.baseColor == "red") && d.faces.All(f => !f.isGold) ? "red" : "cast");
            }
            Assert.That(seenTemplates, Is.EquivalentTo(new[] { "gilded", "glass", "red", "cast" }));
        }

        // ---- Section 6: the new cards in a played hand ----

        // p1.1.5 (T-004): the reference hand is 1215.
        [TestCase(5, "2430")] [TestCase(4, "3645")] [TestCase(3, "4860")] [TestCase(2, "6075")]
        public void V113_C157MultipliesByTwoPlusOnePerMissingPermanentDie(int permanent, string score)
        {
            // Five red 4s submitted under B13 (odd pips sealed: none here); dice beyond the permanent count are temporary and do
            // not count. 1620 x min(5, 2 + 5 - P).
            var s = Boss("B13", null, "C157");
            s = Edit(s, x => { for (int i = permanent; i < x.dice.Count; i++) { x.dice[i].lifetime = "stage_temporary"; x.dice[i].createdStageId = x.stage.stageId; } });
            s = Force(s, Fours, "red"); var receipt = Do(s, CommandKind.Submit).receipt;
            Assert.That(receipt.score, Is.EqualTo(score));
        }

        [Test] public void V113_C158CountsEveryRetriggerOfAnUnsealedDieAndC94PerDie()
        {
            // B05 seals the highest pip (the leftmost 4). C64 retriggers the first die twice: it is sealed, so only C94 counts:
            // 4 unsealed dice x 1 (C94) = 4 repeated scores -> p1.1.5 (RULES_DELTA 4.2; T-012): x1.12^4 = 614656/390625.
            var s = Boss("B05", null, "C64", "C94", "C158");
            s = Force(s, Fours, "red"); var b = Do(s, CommandKind.Submit).receipt.submission.breakdown;
            Assert.That(b.multiplierFactors.Single(f => f.abilityId == "C158").numerator + "/" + b.multiplierFactors.Single(f => f.abilityId == "C158").denominator, Is.EqualTo("614656/390625"));
            // Without a repeated score it lists no factor.
            var none = Force(Boss("B05", null, "C158"), Fours, "red"); var nb = Do(none, CommandKind.Submit).receipt.submission.breakdown;
            Assert.That(nb.multiplierFactors.Where(f => f.abilityId == "C158"), Is.Empty); Assert.That(nb.score, Is.EqualTo("972"), "B05: one 4 sealed, base 16: 16 x 13.5 x 4.5 (T-004)");
        }
    }
}
