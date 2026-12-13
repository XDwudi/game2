using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Session rules of p1.1.6 work package M1A (docs/specs/v116/RULES_DELTA.md): the star level and the enchantment list
    /// of a card in the save (2.1, 11-a, 12-c), the loot kind "diamond upgrade" (4: schedule and claim), the unique list of
    /// 29 cards (5), the sale price of a diamond (2.6-a, 2.6-b) and the face rewrites of the diamond cards as the session
    /// applies them (7-d). Expected numbers are worked out here from the rule text. The automatic merge of three copies
    /// and the session-only diamond effects belong to M1B and are not tested here.
    /// </summary>
    public sealed class V116SessionTests : SessionTestSupport
    {
        private const string L7 = "L7";
        private static readonly int[] Fours = { 4, 4, 4, 4, 4 };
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
        /// <summary>The shop after the given stage (0-based), in a debug workspace, with the settlement receipt kept consistent.</summary>
        private GameSession ShopAfterStage(int index, Action<RunState> edit = null) => Edit(Shop(), x =>
        {
            var def = cfg.stages[index]; x.stage.stageIndex = index; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, index); x.stage.score = x.stage.target;
            x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
            x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
            edit?.Invoke(x);
        });
        /// <summary>The shop after the first boss (stage 3) of a debug workspace whose first cycle plans the given loot kind.</summary>
        private GameSession LootShop(string kind, Action<RunState> edit, params string[] controllers)
        {
            var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = "B05"; x.cycles[0].lootKind = kind; Equip(x, controllers); edit?.Invoke(x); });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue); return s;
        }
        private static ShopOffer[] Loot(GameSession s) => s.State.shop.offers.Where(o => o.groupId == "LOOT").ToArray();
        private static ShopOffer[] Upgrades(GameSession s) => Loot(s).Where(o => o.category == GameSession.DiamondUpgradeCategory).ToArray();
        private static ControllerInstance Card(GameSession s, string definitionId) => s.State.controllers.Single(c => c.definitionId == definitionId);
        private void AssertRejected(RunState x, string reason) => Assert.That(() => new GameSession(cfg, new MemorySaveStore(), x), Throws.Exception, reason);
        /// <summary>A normal (not debug) run before its first stage, holding the given cards.</summary>
        private RunState NormalState(params string[] controllers) { var x = New().State; Equip(x, controllers); return x; }

        // ---- RULES_DELTA 4-b, 4-c: the schedule of the diamond upgrade (acceptance R12) ----

        [Test] public void V116_ThePlanOfAThousandRunsKeepsTheDiamondUpgradeScheduleAndAdjacentCyclesDiffer()
        {
            // (The order of the draws, the guarantee ticket after the final cycle's modifier included, is replayed ticket by
            // ticket in V112SessionTests.V112_ThePlanDrawsEachCycleUniformlyFromItsWindowAndWidensBelowThreeCandidates.)
            int inThree = 0, two = 0; var cyclesSeen = new HashSet<int>();
            for (uint seed = 1; seed <= 1000; seed++)
            {
                var loot = New(seed).State.cycles.Select(c => c.lootKind).ToArray(); string at = "seed " + seed + ": " + string.Join(",", loot);
                Assert.That(loot.Length, Is.EqualTo(8), at); Assert.That(loot[7], Is.Empty, at);
                Assert.That(loot[0], Is.Not.EqualTo(L7), at); Assert.That(loot[1], Is.Not.EqualTo(L7), at);
                int count = loot.Count(k => k == L7); Assert.That(count, Is.InRange(1, 2), at);
                Assert.That(Enumerable.Range(3, 4).Any(i => loot[i] == L7), Is.True, at + " (cycles 4-7 hold at least one)");
                for (int i = 1; i < 7; i++) Assert.That(loot[i], Is.Not.EqualTo(loot[i - 1]), at + " (adjacent cycles differ)");
                Assert.That(loot.Take(7).All(k => cfg.lootKinds.Any(d => d.id == k)), Is.True, at);
                if (loot[2] == L7) { inThree++; Assert.That(loot[3], Is.Not.EqualTo(L7), at + " (never right after cycle 3's)"); }
                if (count == 2) two++;
                for (int i = 0; i < 7; i++) if (loot[i] == L7) cyclesSeen.Add(i + 1);
            }
            Assert.That(cyclesSeen.OrderBy(c => c), Is.EqualTo(new[] { 3, 4, 5, 6, 7 }), "every allowed cycle gets one in some run");
            Assert.That(inThree, Is.GreaterThan(0)); Assert.That(two, Is.GreaterThan(0));
        }

        // ---- RULES_DELTA 4-d: claiming (acceptance R05) ----

        [Test] public void V116_TheDiamondUpgradeOffersEveryOneStarCardInRowOrderForFreeAndUpgradesTheChosenOne()
        {
            // C46 (ordinary), C02 (unique) and C10; the middle card already a diamond would not be a candidate (next test).
            var s = LootShop(L7, x => { x.controllers[0].enchantmentId = "slotless"; }, "C46", "C02", "C10");
            var group = s.ShopGroups().Single(); Assert.That(group.kind, Is.EqualTo(L7)); Assert.That(group.picks, Is.EqualTo(1)); Assert.That(s.IsLootPending, Is.True);
            var row = s.State.controllers; var offers = Upgrades(s);
            Assert.That(offers.Select(o => o.targetInstanceId), Is.EqualTo(row.Select(c => c.instanceId)), "one candidate per one-star card, in card-row order");
            Assert.That(offers.Select(o => o.contentId), Is.EqualTo(new[] { "C46", "C02", "C10" })); Assert.That(offers.All(o => s.GetOfferPrice(o) == 0 && o.controller == null), Is.True);
            Assert.That(Loot(s).Last().category, Is.EqualTo("gold"), "the cash-out stays last");
            Assert.That(cfg.shop.uniqueControllerIds, Does.Contain("C02"));
            var before = s.State; var result = Do(s, CommandKind.Buy, c => c.offerId = offers[1].offerId); var after = s.State;
            Assert.That(after.controllers.Select(c => c.instanceId), Is.EqualTo(before.controllers.Select(c => c.instanceId)), "the place of every card stays");
            Assert.That(after.controllers.Select(c => c.star), Is.EqualTo(new[] { 1, 2, 1 }), "a unique card can be chosen");
            Assert.That(after.controllers[0].enchantmentId, Is.EqualTo("slotless")); Assert.That(after.gold, Is.EqualTo(before.gold));
            Assert.That(result.receipt.randomResults, Is.Empty, "the claim draws nothing");
            Assert.That(new[] { after.shopRngState, after.effectRngState, after.stageRngState, after.diceRngState }, Is.EqualTo(new[] { before.shopRngState, before.effectRngState, before.stageRngState, before.diceRngState }));
            var effect = result.receipt.effects.Single(e => e.kind == "ControllerDiamondUpgraded");
            Assert.That(effect.sourceId, Is.EqualTo("C02")); Assert.That(effect.detail, Is.EqualTo(row[1].instanceId)); Assert.That(effect.oldValue, Is.EqualTo(1)); Assert.That(effect.newValue, Is.EqualTo(2));
            Assert.That(s.ShopGroups().Single().closed, Is.True); Assert.That(s.IsLootPending, Is.False);
            foreach (var rest in Loot(s).Where(o => !o.sold)) { var again = Command(s, CommandKind.Buy); again.offerId = rest.offerId; Assert.That(s.Execute(again).accepted, Is.False, rest.category + " after the pick"); }
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), s.State), Throws.Nothing, "the shop with a claimed upgrade reloads");
        }

        [Test] public void V116_ADiamondCardIsNoCandidateAndWithoutOneStarCardsOnlyTheCashOutIsLeft()
        {
            var mixed = LootShop(L7, x => x.controllers[1].star = 2, "C46", "C02", "C10");
            Assert.That(Upgrades(mixed).Select(o => o.contentId), Is.EqualTo(new[] { "C46", "C10" }), "a diamond cannot be upgraded again (2.1-b)");
            var none = LootShop(L7, x => { foreach (var c in x.controllers) c.star = 2; }, "C46", "C02");
            Assert.That(Upgrades(none), Is.Empty); Assert.That(Loot(none).Single().category, Is.EqualTo("gold")); Assert.That(none.IsLootPending, Is.True);
            long gold = none.State.gold; Do(none, CommandKind.Buy, c => c.offerId = Loot(none).Single().offerId);
            Assert.That(none.State.gold, Is.EqualTo(gold + cfg.lootGoldValue)); Assert.That(none.IsLootPending, Is.False);
            var empty = LootShop(L7, null); Assert.That(Upgrades(empty), Is.Empty, "no card at all"); Assert.That(Loot(empty).Single().category, Is.EqualTo("gold"));
            // Cashing out with candidates present is allowed too and upgrades nothing.
            var cash = LootShop(L7, null, "C46"); Do(cash, CommandKind.Buy, c => c.offerId = Loot(cash).Single(o => o.category == "gold").offerId);
            Assert.That(cash.State.controllers.Single().star, Is.EqualTo(1)); var late = Command(cash, CommandKind.Buy); late.offerId = Upgrades(cash).Single().offerId; Assert.That(cash.Execute(late).accepted, Is.False);
        }

        [Test] public void V116_TheCandidatesFollowWhatIsHeldSellingAndReorderingBeforeTheClaim()
        {
            var s = LootShop(L7, null, "C46", "C02", "C10"); var first = Upgrades(s); string[] ids = s.State.controllers.Select(c => c.instanceId).ToArray();
            // Selling the middle card removes its candidate; the others keep their offers.
            Do(s, CommandKind.Sell, c => c.itemInstanceId = ids[1]);
            Assert.That(Upgrades(s).Select(o => o.offerId), Is.EqualTo(new[] { first[0].offerId, first[2].offerId })); Assert.That(s.IsLootPending, Is.True);
            var gone = Command(s, CommandKind.Buy); gone.offerId = first[1].offerId; Assert.That(s.Execute(gone).accepted, Is.False, "the sold card's candidate is gone");
            // Reordering the row reorders the candidates.
            Do(s, CommandKind.ReorderControllers, c => c.controllerIds = new[] { ids[2], ids[0] });
            Assert.That(Upgrades(s).Select(o => o.targetInstanceId), Is.EqualTo(new[] { ids[2], ids[0] })); Assert.That(Loot(s).Last().category, Is.EqualTo("gold"));
            // The claim takes the card as it is held now.
            Do(s, CommandKind.Buy, c => c.offerId = Upgrades(s)[0].offerId);
            Assert.That(s.State.controllers.Select(c => c.definitionId + ":" + c.star), Is.EqualTo(new[] { "C10:2", "C46:1" }));
            // Selling every card leaves the cash-out alone.
            var all = LootShop(L7, null, "C46", "C10");
            foreach (string id in all.State.controllers.Select(c => c.instanceId).ToArray()) Do(all, CommandKind.Sell, c => c.itemInstanceId = id);
            Assert.That(Upgrades(all), Is.Empty); Assert.That(Loot(all).Single().category, Is.EqualTo("gold"));
        }

        [Test] public void V116_TheUpgradedCardScoresAsADiamondFromTheNextStageOn()
        {
            // C46 adds +2 at one star and +8 as a diamond (DIAMOND_PARAMS). Five red 4s in a stage without a boss:
            // 20 x (12 + 1.5) x 4.5 = 1215, x (1 + 8) = 10935.
            var s = LootShop(L7, null, "C46"); var submitted = s.State.processedReceipts.Last(r => r.command.kind == CommandKind.Submit).submission.breakdown;
            Assert.That(submitted.additiveTotal100, Is.EqualTo(200)); Assert.That(submitted.sourceStars.Single().star, Is.EqualTo(1));
            Do(s, CommandKind.Buy, c => c.offerId = Upgrades(s).Single().offerId); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
            s = Force(s, Fours, "red"); var breakdown = Do(s, CommandKind.Submit).receipt.submission.breakdown;
            Assert.That(breakdown.additiveEntries.Single().amount100, Is.EqualTo(800)); Assert.That(breakdown.sourceStars.Single().star, Is.EqualTo(2)); Assert.That(breakdown.score, Is.EqualTo("10935"));
        }

        // ---- RULES_DELTA 2.1, 11-a, 12-c: the star level and the enchantment list in the save (acceptance R09) ----

        [Test] public void V116_AStateWithDiamondsAndEnchantmentListsSurvivesAReloadAndClonesDoNotShareTheList()
        {
            var s = Edit(Ready("C46", "C10", "C05"), x =>
            {
                x.controllers[0].star = 2; x.controllers[0].SetEnchantments("slotless", "base10", "mult2");
                x.controllers[1].SetEnchantments("roll1"); x.controllers[2].star = 2;
            });
            var saved = s.State; var reloaded = new GameSession(cfg, new MemorySaveStore(), saved).State;
            Assert.That(GameSession.StateHash(reloaded), Is.EqualTo(GameSession.StateHash(saved)));
            Assert.That(reloaded.controllers.Select(c => c.star), Is.EqualTo(new[] { 2, 1, 2 }));
            Assert.That(reloaded.controllers[0].Enchantments(), Is.EqualTo(new[] { "slotless", "base10", "mult2" })); Assert.That(reloaded.controllers[0].enchantmentId, Is.EqualTo("slotless"));
            Assert.That(reloaded.controllers[1].Enchantments(), Is.EqualTo(new[] { "roll1" })); Assert.That(reloaded.controllers[2].Enchantments(), Is.Empty); Assert.That(reloaded.controllers[2].enchantmentId, Is.EqualTo("none"));
            var copy = saved.controllers[0].Clone(); copy.extraEnchantmentIds[0] = "roll1";
            Assert.That(saved.controllers[0].extraEnchantmentIds[0], Is.EqualTo("base10"), "a clone owns its list");
            // A star or a list changes the hash: both are rules state.
            var other = s.State; other.controllers[2].star = 1; Assert.That(GameSession.StateHash(other), Is.Not.EqualTo(GameSession.StateHash(saved)));
            other = s.State; other.controllers[0].extraEnchantmentIds = new[] { "mult2", "base10" }; Assert.That(GameSession.StateHash(other), Is.Not.EqualTo(GameSession.StateHash(saved)), "the order of the list is state");
            // A new run and every card it is given start at one star without a list.
            var fresh = New().State; Assert.That(fresh.saveSchemaVersion, Is.EqualTo(12)); Assert.That(new ControllerInstance().star, Is.EqualTo(1)); Assert.That(new ControllerInstance().extraEnchantmentIds, Is.Empty);
            var shop = Shop().State; Assert.That(shop.shop.offers.Where(o => o.category == "controller").All(o => o.controller.star == 1 && o.controller.extraEnchantmentIds.Length == 0), Is.True);
        }

        [Test] public void V116_TheSaveRefusesIllegalStarsAndIllegalEnchantmentLists()
        {
            // A debug workspace: any legal star and any list of different real enchantments is accepted; these are not.
            Action<Action<RunState>, string> debugRejects = (corrupt, reason) => { var x = Ready("C46", "C05").State; corrupt(x); AssertRejected(x, reason); };
            debugRejects(x => x.controllers[0].star = 0, "star 0"); debugRejects(x => x.controllers[0].star = 3, "star 3"); debugRejects(x => x.controllers[0].star = -1, "star -1");
            debugRejects(x => x.controllers[0].extraEnchantmentIds = new[] { "base10" }, "a second enchantment without a first");
            debugRejects(x => x.controllers[0].SetEnchantments("base10", "base10"), "the same enchantment twice");
            debugRejects(x => x.controllers[0].SetEnchantments("base10", "mult2", "mult2"), "a repeat among the later ones");
            debugRejects(x => x.controllers[0].SetEnchantments("base10", "none"), "\"none\" inside the list");
            debugRejects(x => x.controllers[0].SetEnchantments("base10", "gold9"), "an unknown enchantment");
            debugRejects(x => x.controllers[0].extraEnchantmentIds = new string[] { null }, "a null entry");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), Edit(Ready("C46", "C05"), x => { x.controllers[0].star = 2; x.controllers[0].SetEnchantments("slotless", "base10", "mult2", "submit1", "roll1"); x.controllers[1].SetEnchantments("base10", "mult2"); }).State), Throws.Nothing,
                "a debug workspace may hold five enchantments, and scoring ones on a card that does not score");
            // A normal run (12-c): a one-star card carries at most one enchantment, a diamond at most three, each legal for the card.
            var legal = NormalState("C46", "C05"); legal.controllers[0].star = 2; legal.controllers[0].SetEnchantments("slotless", "base10", "mult2"); legal.controllers[1].star = 2; legal.controllers[1].SetEnchantments("slotless", "submit1", "roll1");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), legal), Throws.Nothing, "diamonds with three legal enchantments");
            Action<Action<RunState>, string> normalRejects = (corrupt, reason) => { var x = NormalState("C46", "C05"); corrupt(x); AssertRejected(x, reason); };
            normalRejects(x => x.controllers[0].SetEnchantments("slotless", "base10"), "a one-star card with two enchantments");
            normalRejects(x => { x.controllers[0].star = 2; x.controllers[0].SetEnchantments("slotless", "base10", "mult2", "roll1"); }, "a diamond with four enchantments");
            normalRejects(x => { x.controllers[1].star = 2; x.controllers[1].SetEnchantments("slotless", "base10"); }, "a base enchantment on a card that does not score (later in the list)");
            normalRejects(x => x.controllers[1].enchantmentId = "mult2", "a score enchantment on a card that does not score");
            normalRejects(x => x.controllers[0].star = 3, "star 3 in a normal run");
            // A card on offer is one-star with at most one enchantment (2.1-a, 11-d).
            var shop = Shop().State; shop.shop.offers.First(o => o.category == "controller").controller.star = 2; AssertRejected(shop, "a diamond on the shelf");
            shop = Shop().State; var offer = shop.shop.offers.First(o => o.category == "controller").controller; offer.enchantmentId = "slotless"; offer.extraEnchantmentIds = new[] { "roll1" }; AssertRejected(shop, "two enchantments on the shelf");
        }

        [Test] public void V116_ADebugSceneSetsTheStarAndTheEnchantmentListOfACard()
        {
            var debug = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), Ready("C46", "C10").State);
            var scene = debug.ExportDebugScene(); scene.controllers[0].star = 2; scene.controllers[0].SetEnchantments("base10", "mult2");
            var command = new SessionCommand { commandId = "scene", expectedActionSequence = debug.State.actionSequence, kind = CommandKind.ApplyDebugScene, debugScene = scene };
            var result = debug.Execute(command); Assert.That(result.accepted, Is.True, result.error);
            Assert.That(debug.State.controllers.Select(c => c.star), Is.EqualTo(new[] { 2, 1 })); Assert.That(debug.State.controllers[0].Enchantments(), Is.EqualTo(new[] { "base10", "mult2" }));
            Assert.That(debug.ExportDebugScene().controllers[0].star, Is.EqualTo(2), "the exported scene carries the star");
            scene = debug.ExportDebugScene(); scene.controllers[1].star = 5; command = new SessionCommand { commandId = "bad", expectedActionSequence = debug.State.actionSequence, kind = CommandKind.ApplyDebugScene, debugScene = scene };
            Assert.That(debug.Execute(command).accepted, Is.False, "an illegal star is refused");
        }

        // ---- RULES_DELTA 5: the four cards that joined the unique list (acceptance R06) ----

        [TestCase("C74")] [TestCase("C82")] [TestCase("C86")] [TestCase("C149")]
        public void V116_ANewUniqueCardCannotBeHeldTwiceInANormalRunNorBoughtAgain(string id)
        {
            Assert.That(ControllerRules.IsUniqueController(id, cfg), Is.True);
            AssertRejected(NormalState(id, id), "two copies of " + id + " in a normal run");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), NormalState(id, "C46", "C46")), Throws.Nothing, "one copy, and two copies of an ordinary card");
            var mixed = NormalState(id, id); mixed.controllers[1].star = 2; AssertRejected(mixed, "a one-star and a diamond copy of " + id);
            // A live offer of the card is refused while a copy is held, and accepted once that copy is sold.
            string offerId = null; var s = Edit(Shop(), x => { Equip(x, id); x.gold = 50; offerId = PutOffer(x, "controller", id); });
            Assert.That(s.IsUniqueControllerHeld(id), Is.True); Assert.That(s.PurchaseError(offerId), Is.EqualTo(GameSession.UniqueControllerOwned));
            var refused = Command(s, CommandKind.Buy); refused.offerId = offerId; var result = s.Execute(refused); Assert.That(result.accepted, Is.False); Assert.That(result.error, Is.EqualTo(GameSession.UniqueControllerOwned));
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single().instanceId); Do(s, CommandKind.Buy, c => c.offerId = offerId);
            Assert.That(s.State.controllers.Single().definitionId, Is.EqualTo(id));
        }

        [Test] public void V116_ColourAndSameNumberCardsStayOrdinaryAndAUniqueCardCanStillBeUpgraded()
        {
            // 5-d: C45 and C93 are not unique; 5-c: a unique card is a candidate of the diamond upgrade.
            Assert.That(ControllerRules.IsUniqueController("C45", cfg), Is.False); Assert.That(ControllerRules.IsUniqueController("C93", cfg), Is.False);
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), NormalState("C93", "C93", "C45", "C45")), Throws.Nothing);
            var s = LootShop(L7, null, "C149", "C74"); Assert.That(Upgrades(s).Select(o => o.contentId), Is.EqualTo(new[] { "C149", "C74" }));
        }

        // ---- RULES_DELTA 2.6: the sale price of a diamond ----

        [Test] public void V116_ADiamondSellsForHalfOfThreeBasePricesPlusItsPremiumsAndAnAltarCountsThreeBasePrices()
        {
            // C46 costs 5: one star 5 / 2 = 2; diamond 15 / 2 = 7; with slotless (+4... its premium) and base10 (+2) on top of 15.
            int slotless = cfg.Enchantment("slotless").buyPremium, baseAdd = cfg.Enchantment("base10").buyPremium; Assert.That(cfg.Controller("C46").buyPrice, Is.EqualTo(5)); Assert.That(cfg.controllerSellDivisor, Is.EqualTo(2));
            var s = Edit(Shop(), x => { Equip(x, "C46", "C46", "C46", "C100"); x.controllers[1].star = 2; x.controllers[2].star = 2; x.controllers[2].SetEnchantments("slotless", "base10"); });
            var row = s.State.controllers;
            Assert.That(s.GetControllerSalePrice(row[0].instanceId), Is.EqualTo(2)); Assert.That(s.GetControllerSalePrice(row[1].instanceId), Is.EqualTo(7));
            Assert.That(s.GetControllerSalePrice(row[2].instanceId), Is.EqualTo((15 + slotless + baseAdd) / 2), "the premiums are not tripled");
            // 2.6-b: the first card sale of the shop grows the altar by the sold card's base price x growthEvent, three base prices for a diamond.
            long step = cfg.Controller("C100").parameters.growthEvent, before = row[3].state.growth; long gold = s.State.gold;
            Do(s, CommandKind.Sell, c => c.itemInstanceId = row[1].instanceId);
            Assert.That(s.State.gold, Is.EqualTo(gold + 7)); Assert.That(Card(s, "C100").state.growth, Is.EqualTo(before + 3 * 5 * step));
            var single = Edit(Shop(), x => Equip(x, "C46", "C100")); long zero = Card(single, "C100").state.growth;
            Do(single, CommandKind.Sell, c => c.itemInstanceId = single.State.controllers[0].instanceId); Assert.That(Card(single, "C100").state.growth, Is.EqualTo(zero + 5 * step), "a one-star card counts once");
        }

        // ---- RULES_DELTA 7-d: the face rewrites of diamond cards, as the session applies the plan ----

        private GameSession Diamonds(GameSession s, Action<RunState> edit = null) => Edit(s, x => { foreach (var c in x.controllers) c.star = 2; edit?.Invoke(x); });
        private static int[] UpPips(GameSession s) => s.State.dice.OrderBy(d => d.createdSerial).Select(d => d.faces.First(f => f.faceId == "F01").permanentPip).ToArray();

        [Test] public void V116_DiamondC07CopiesTheFirstDieOntoEveryOtherSubmittedDieOnTheFirstSubmission()
        {
            // Three dice 6, 1, 2: the one-star card needs exactly two dice and does nothing; the diamond rewrites dice 2 and 3.
            Action<RunState> mark = x => { x.dice[0].faces[1].permanentPip = 5; x.dice[0].faces[2].baseColor = "red"; };
            var one = Edit(Selecting(new[] { 6, 1, 2 }, null, new[] { "C07" }), mark); var plan = Do(one, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan;
            Assert.That(plan.copyFirstToSecond, Is.False); Assert.That(plan.copyFirstToIndices, Is.Empty); Assert.That(one.State.dice[1].faces[1].permanentPip, Is.EqualTo(2));
            var two = Diamonds(Selecting(new[] { 6, 1, 2 }, null, new[] { "C07" }), mark); var result = Do(two, CommandKind.Submit); plan = result.receipt.submission.breakdown.afterScorePlan;
            Assert.That(plan.copyFirstToSecond, Is.True); Assert.That(plan.copyFirstToIndices, Is.EqualTo(new[] { 1, 2 }));
            var dice = two.State.dice.OrderBy(d => d.createdSerial).ToArray();
            foreach (var copy in dice.Skip(1)) { Assert.That(copy.faces[1].permanentPip, Is.EqualTo(5)); Assert.That(copy.faces[2].baseColor, Is.EqualTo("red")); }
            Assert.That(result.receipt.effects.Count(e => e.kind == "DieCopied"), Is.EqualTo(2));
            // Each rewritten face counts once for the card: two faces on each of the two dice.
            Assert.That(two.State.controllers.Single().state.cultivationFacesChanged, Is.EqualTo(4));
        }

        [Test] public void V116_DiamondC26DyesOneOrTwoSubmittedDiceRedAndDiamondC15SpreadsFromEitherSide()
        {
            // (The fixture paints F01 blue, so a standard die is left with one red face, its 4.)
            var one = Selecting(new[] { 6, 1 }, null, new[] { "C26" }); Do(one, CommandKind.Submit); Assert.That(one.State.dice.All(d => d.faces.Count(f => f.baseColor == "red") == 1), Is.True, "one star: only a single die");
            var two = Diamonds(Selecting(new[] { 6, 1 }, null, new[] { "C26" })); var plan = Do(two, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan;
            Assert.That(plan.dyeAllFacesRed, Is.True); Assert.That(plan.dyeAllFacesRedIndices, Is.EqualTo(new[] { 0, 1 })); Assert.That(two.State.dice.All(d => d.faces.All(f => f.baseColor == "red")), Is.True);
            var three = Diamonds(Selecting(new[] { 6, 1, 2 }, null, new[] { "C26" })); Assert.That(Do(three, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan.dyeAllFacesRedIndices, Is.Empty, "three dice are too many");
            // C15: blue, red, blue, blue. One star needs red on both sides (nothing here); a diamond takes the blue dice next to the red one.
            string[] colours = { "blue", "red", "blue", "blue" };
            var plain = Selecting(new[] { 2, 3, 5, 6 }, colours, new[] { "C15" }); Assert.That(Do(plain, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan.redSpreadIndices, Is.Empty);
            var wide = Diamonds(Selecting(new[] { 2, 3, 5, 6 }, colours, new[] { "C15" })); Assert.That(Do(wide, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan.redSpreadIndices, Is.EqualTo(new[] { 0, 2 }));
            Assert.That(wide.State.dice.OrderBy(d => d.createdSerial).Select(d => d.faces[0].baseColor), Is.EqualTo(new[] { "red", "red", "red", "blue" }));
        }

        [Test] public void V116_DiamondC36AndC37MoveEverySubmittedDieAndTheNetIsTakenDieByDie()
        {
            // The face-up side F01 of a standard die shows 1. One star: the first three dice +1. Diamond: all four +3.
            var one = Selecting(new[] { 2, 3, 5, 6 }, null, new[] { "C36" }); Do(one, CommandKind.Submit); Assert.That(UpPips(one), Is.EqualTo(new[] { 2, 2, 2, 1 }));
            var two = Diamonds(Selecting(new[] { 2, 3, 5, 6 }, null, new[] { "C36" })); var plan = Do(two, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan;
            Assert.That(plan.pipDeltaByDie, Is.EqualTo(new[] { 3, 3, 3, 3 })); Assert.That(plan.growthIndices, Is.Empty, "the older fields describe one-star sources only"); Assert.That(plan.growthNetDelta, Is.Zero);
            Assert.That(UpPips(two), Is.EqualTo(new[] { 4, 4, 4, 4 }));
            // A diamond C36 (+3 on all) with a one-star C37 (-1 on the first three): +2, +2, +2, +3.
            var mixed = Edit(Selecting(new[] { 2, 3, 5, 6 }, null, new[] { "C36", "C37" }), x => x.controllers[0].star = 2); plan = Do(mixed, CommandKind.Submit).receipt.submission.breakdown.afterScorePlan;
            Assert.That(plan.pipDeltaByDie, Is.EqualTo(new[] { 2, 2, 2, 3 })); Assert.That(plan.growthNetDelta, Is.EqualTo(-1)); Assert.That(plan.growthIndices, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(UpPips(mixed), Is.EqualTo(new[] { 3, 3, 3, 4 }));
            // The limits stay: a face at 5 goes to 6, and a diamond C37 never goes below 1.
            var capped = Diamonds(Selecting(new[] { 2, 3 }, null, new[] { "C36" }), x => x.dice[0].faces[0].permanentPip = 5); Do(capped, CommandKind.Submit); Assert.That(UpPips(capped), Is.EqualTo(new[] { 6, 4 }));
            var floor = Diamonds(Selecting(new[] { 2, 3 }, null, new[] { "C37" }), x => x.dice[0].faces[0].permanentPip = 5); Do(floor, CommandKind.Submit); Assert.That(UpPips(floor), Is.EqualTo(new[] { 2, 1 }));
        }

        [Test] public void V116_DiamondC124SetsTheWeightToTheCapAndDiamondC126SetsThePoolFaceToSix()
        {
            var weights = Diamonds(Selecting(new[] { 2, 3 }, null, new[] { "C124" })); var result = Do(weights, CommandKind.Submit);
            Assert.That(result.receipt.submission.breakdown.afterScorePlan.faceChanges.Select(f => f.kind + ":" + f.amount), Is.EqualTo(new[] { "weightSet:5", "weightSet:5" }));
            Assert.That(weights.State.dice.Select(d => d.faces[0].baseWeight), Is.EqualTo(new[] { cfg.maxFaceWeight, cfg.maxFaceWeight })); Assert.That(weights.State.dice.All(d => d.faces.Skip(1).All(f => f.baseWeight == 1)), Is.True);
            var plain = Selecting(new[] { 2, 3 }, null, new[] { "C124" }); Do(plain, CommandKind.Submit); Assert.That(plain.State.dice.Select(d => d.faces[0].baseWeight), Is.EqualTo(new[] { 3, 3 }), "one star: +2");
            // Three dice, two submitted: the third stays in the pool showing its F01 (pip 1 on the face).
            var pool = Diamonds(Selecting(new[] { 2, 3, 4 }, null, new[] { "C126" }, 2)); var breakdown = Do(pool, CommandKind.Submit).receipt.submission.breakdown;
            Assert.That(breakdown.afterScorePlan.faceChanges.Single().kind, Is.EqualTo("pipSet")); Assert.That(breakdown.afterScorePlan.faceChanges.Single().amount, Is.EqualTo(6));
            Assert.That(breakdown.controllerBaseAdds.Single().amount, Is.EqualTo("10"), "a diamond adds 10 base points per pool die");
            Assert.That(UpPips(pool), Is.EqualTo(new[] { 1, 1, 6 }));
            var gentle = Selecting(new[] { 2, 3, 4 }, null, new[] { "C126" }, 2); Do(gentle, CommandKind.Submit); Assert.That(UpPips(gentle), Is.EqualTo(new[] { 1, 1, 3 }), "one star: +2");
        }

        [Test] public void V116_TheC53DrawIsRecordedAsAPositionAndEachSourceReadsItsOwnTable()
        {
            // RULES_DELTA 2.5-e. One-star table x0.5, 1, 1, 1.5, 2, 2, 3, 3, 4; the diamond table starts with x1.
            int[] oneStar = cfg.Controller("C53").parameters.factorUnits2, diamond = cfg.Controller("C53").ParametersFor(2).factorUnits2;
            Assert.That(oneStar, Is.EqualTo(new[] { 1, 2, 2, 3, 4, 4, 6, 6, 8 })); Assert.That(diamond, Is.EqualTo(new[] { 2, 2, 2, 3, 4, 4, 6, 6, 8 }));
            for (int position = 0; position < 9; position++)
            {
                // A one-star mimic to the left of a diamond C53: one draw (the real owner), two sources. The effect stream is
                // set so that its first ticket over the nine positions is `position`.
                uint state = 0; for (uint seed = 1; state == 0; seed++) if (new GameRng(seed).NextIndex(9) == position) state = seed;
                var s = Edit(Selecting(new[] { 2, 3 }, null, new[] { "C41", "C53" }), x => { x.controllers[1].star = 2; x.effectRngState = state; });
                var result = Do(s, CommandKind.Submit); var choice = result.receipt.submission.snapshot.resolvedRandomChoices.Single(); var draw = result.receipt.randomResults.Single(r => r.kind == "C53");
                Assert.That(choice.position, Is.EqualTo(position)); Assert.That(draw.rawTicket, Is.EqualTo(position)); Assert.That(choice.units2, Is.EqualTo(oneStar[position])); Assert.That(draw.range, Is.EqualTo(9));
                var factors = result.receipt.submission.breakdown.multiplierFactors.ToDictionary(f => f.emitterId, f => f.numerator + "/" + f.denominator);
                string mimic = s.State.controllers[0].instanceId, real = s.State.controllers[1].instanceId;
                Func<int, string> text = units => units % 2 == 0 ? units / 2 + "/1" : units + "/2";
                Assert.That(factors[mimic], Is.EqualTo(text(oneStar[choice.position])), "the one-star mimic reads the one-star table"); Assert.That(factors[real], Is.EqualTo(text(diamond[choice.position])), "the diamond reads its own");
                Assert.That(result.receipt.submission.breakdown.sourceStars.Select(x => x.star), Is.EqualTo(new[] { 1, 2 }));
                Assert.That(factors[mimic] != factors[real], Is.EqualTo(position == 0), "the two tables differ in the first position only");
            }
        }
    }
}
