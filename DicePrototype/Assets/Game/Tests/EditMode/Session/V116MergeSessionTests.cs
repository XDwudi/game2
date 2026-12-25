using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Session rules of p1.1.6 work package M1B-1 (docs/specs/v116/RULES_DELTA.md): the automatic merge of three same-name
    /// one-star cards (3), the limits it lifts (3-f), the invariant of the save (3-i, 12-c), the resale cap in the shop of
    /// the merge (2.6-d, 3-k) and the data of the duplicate-card reminder (8). Acceptance R03, R04, R13 (the merge part)
    /// and U05 of the plan. Expected numbers are worked out here from the rule text; the outcomes of the merge as a pure
    /// function are compared with the independent reference in V113GoldenTests (mergeResult, sellPrice SP-16 / SP-17).
    /// A merge only exists in a normal run, so these tests switch the fixture's debug workspace back to a normal run.
    /// </summary>
    public sealed class V116MergeSessionTests : SessionTestSupport
    {
        private const string RowFull = "普通卡牌栏位或总张数已满，可先出售卡牌。";

        /// <summary>v1.1.1 9.1 and 5: the shop after stage j (1-based) is cycle min(8, j / 3 + 1); a growth card on offer
        /// carries (cycle - 1) steps of its kind as catch-up.</summary>
        private long Catchup(RunState x, string id)
        {
            int cycle = Math.Min(8, (x.stage.stageIndex + 1) / 3 + 1); var step = cfg.growthCatchupPerCycle;
            int unit = ControllerRules.IsGrowthAdditive(id) ? step.additive : ControllerRules.IsGrowthMultiplier(id) ? step.multiplier : ControllerRules.IsGrowthBase(id) ? step.@base : 0;
            return (long)(cycle - 1) * unit;
        }
        /// <summary>Moves the fixture's first shop to the shop after another stage (0-based), keeping the settlement consistent.</summary>
        private void MoveShop(RunState x, int index)
        {
            if (index == 0) return;
            var def = cfg.stages[index]; Assert.That(def.stageKind, Is.Not.EqualTo("boss"), "the fixture has no boss loot");
            x.stage.stageIndex = index; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, index); x.stage.score = x.stage.target;
            x.stage.risk = false; x.stage.reward = def.normalReward;
            x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
            x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
            foreach (var o in x.shop.offers.Where(o => o.category == "controller")) o.controller.state.growthCatchup = Catchup(x, o.contentId);
        }
        /// <summary>A normal run (not a debug workspace) in a shop with 200 gold; `edit` equips the cards and places the offers.</summary>
        private GameSession NormalShop(Action<RunState> edit, int stageIndex = 0) => Edit(Shop(), x =>
        {
            MoveShop(x, stageIndex); x.gold = 200; edit(x);
            x.controllerSlots = cfg.initialControllerSlots + x.controllerSlotPurchases; x.isDebug = false; LastReceiptLeavesTheGold(x); // T-101
        });
        /// <summary>The same run, still normal, after a further edit (a new offer on the shelf).</summary>
        private GameSession Then(GameSession s, Action<RunState> edit) => EditNormal(s, edit);
        /// <summary>A shelf offer of the card as a shop of this cycle makes it.</summary>
        private string Offer(RunState x, string id, string enchant = "none")
        {
            string offer = PutOffer(x, "controller", id); var c = x.shop.offers.Single(o => o.offerId == offer).controller;
            c.enchantmentId = enchant; c.state.growthCatchup = Catchup(x, id); return offer;
        }
        /// <summary>A boss-loot group of free cards ("C46" or "C46:slotless") with its cash-out; returns the offer ids of the cards.</summary>
        private string[] Loot(RunState x, string kind, int picks, params string[] cards)
        {
            x.shop.groups.Add(new ShopGroup { groupId = "LOOT", kind = kind, picks = picks }); var ids = new List<string>();
            Func<string, string, ShopOffer> make = (category, content) => new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = category, contentId = content, groupId = "LOOT" };
            foreach (string card in cards)
            {
                string id = card.Split(':')[0], enchant = card.Contains(":") ? card.Split(':')[1] : "none"; var offer = make("controller", id); int serial = x.nextItemSerial++;
                offer.basePrice = cfg.Controller(id).buyPrice;
                offer.controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = enchant };
                offer.controller.state.growthCatchup = Catchup(x, id); x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            var cash = make("gold", "GOLD"); cash.basePrice = cfg.lootGoldValue; x.shop.offers.Add(cash); return ids.ToArray();
        }
        private static string Instance(RunState x, string offerId) => x.shop.offers.Single(o => o.offerId == offerId).controller.instanceId;
        private static string[] Row(GameSession s) => s.State.controllers.Select(c => c.definitionId + ":" + c.star).ToArray();
        private static EffectRecord[] Effects(CommandResult r, string kind) => r.receipt.effects.Where(e => e.kind == kind).ToArray();
        private static EffectRecord Taken(CommandResult r, string field) => r.receipt.effects.Single(e => e.kind == "MergeStateTaken" && e.sourceId == field);
        private static uint[] Streams(RunState x) => new[] { x.diceRngState, x.shopRngState, x.effectRngState, x.stageRngState };
        private void AssertReloads(GameSession s)
        {
            var saved = s.State; GameSession again = null;
            Assert.That(() => again = new GameSession(cfg, new MemorySaveStore(), saved), Throws.Nothing, "the state after the command is a legal save");
            Assert.That(GameSession.StateHash(again.State), Is.EqualTo(GameSession.StateHash(saved)));
        }
        private void AssertRejected(RunState x, string message) => Assert.That(() => new GameSession(cfg, new MemorySaveStore(), x), Throws.Exception.With.Message.EqualTo(message));
        private void AssertRefused(GameSession s, string offerId, string message)
        {
            Assert.That(s.PurchaseError(offerId), Is.EqualTo(message)); var command = Command(s, CommandKind.Buy); command.offerId = offerId; var before = s.State;
            var result = s.Execute(command); Assert.That(result.accepted, Is.False); Assert.That(result.error, Is.EqualTo(message)); AssertUnchanged(before, s.State);
        }

        // ---- RULES_DELTA 3-a, 3-b, 3-c, 3-g: the two entries, the place of the diamond, the receipt (acceptance R03) ----

        [Test] public void V116_BuyingTheThirdCopyMergesInTheSameCommandWhereTheLeftmostStands()
        {
            // C46 costs 5 and resells for 2. Row: C46, C10, C46, C13; the shelf has a third C46.
            string offer = null; var s = NormalShop(x => { Equip(x, "C46", "C10", "C46", "C13"); offer = Offer(x, "C46"); });
            var before = s.State; string kept = before.controllers[0].instanceId, second = before.controllers[2].instanceId, bought = Instance(before, offer);
            var result = Do(s, CommandKind.Buy, c => c.offerId = offer); var after = s.State;
            Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C10:1", "C13:1" }), "the leftmost copy stays where it is as a diamond, the other two leave");
            Assert.That(after.controllers[0].instanceId, Is.EqualTo(kept)); Assert.That(after.controllers[0].acquiredSerial, Is.EqualTo(before.controllers[0].acquiredSerial));
            Assert.That(after.controllers.Count, Is.EqualTo(before.controllers.Count - 1), "one card fewer than before the card was bought (3-c)");
            Assert.That(after.controllers.Skip(1).Select(c => c.instanceId), Is.EqualTo(new[] { before.controllers[1].instanceId, before.controllers[3].instanceId }));
            Assert.That(after.gold, Is.EqualTo(before.gold - 5), "the card is paid for as usual; no repeated enchantment, no gold back");
            // 3-g: nothing is drawn.
            Assert.That(result.receipt.randomResults, Is.Empty); Assert.That(Streams(after), Is.EqualTo(Streams(before)));
            // 3-g: the receipt names the kept card, the two removed ones, the enchantments, the gold and whose state was used.
            var merged = Effects(result, "ControllersMerged").Single();
            Assert.That(merged.sourceId, Is.EqualTo("C46")); Assert.That(merged.detail, Is.EqualTo(kept + ":" + second + ":" + bought)); Assert.That(merged.oldValue, Is.EqualTo(0), "the place of the kept card"); Assert.That(merged.newValue, Is.EqualTo(3), "cards held afterwards");
            Assert.That(Effects(result, "MergeEnchantmentKept"), Is.Empty); Assert.That(Effects(result, GameSession.MergeCashEffect), Is.Empty);
            Assert.That(Effects(result, "MergeStateTaken").Select(e => e.sourceId), Is.EqualTo(new[] { "growth", "growthCatchup", "saleBonus", "fund", "cultivation", "other" }));
            Assert.That(Effects(result, "MergeStateTaken").All(e => e.detail == kept && e.newValue == 0), Is.True, "three plain cards: everything is the leftmost card's");
            var kinds = result.receipt.effects.Select(e => e.kind).ToList(); var purchased = Effects(result, "Purchased").Single();
            Assert.That(kinds.IndexOf("ControllersMerged"), Is.LessThan(kinds.IndexOf("Purchased")), "the merge belongs to the purchase"); Assert.That(purchased.oldValue, Is.EqualTo(5)); Assert.That(purchased.newValue, Is.EqualTo(after.gold));
            Assert.That(after.shop.offers.Single(o => o.offerId == offer).sold, Is.True); Assert.That(s.GetOfferPrice(after.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(5));
            // 3-k: the diamond keeps the kept card's shop records (none: it was held before); those of the bought copy are gone.
            Assert.That(after.shop.acquiredControllerIds, Is.Empty); Assert.That(after.shop.paidControllerPrices, Is.Empty);
            AssertReloads(s);
        }

        [Test] public void V116_ClaimingTheThirdCopyFromTheBossLootMergesTooAndCostsNothing()
        {
            string[] loot = null; var s = NormalShop(x => { Equip(x, "C10", "C46", "C46"); loot = Loot(x, "L2", 1, "C46:slotless", "C13"); });
            Assert.That(s.IsLootPending, Is.True); var before = s.State; string claimed = Instance(before, loot[0]);
            var result = Do(s, CommandKind.Buy, c => c.offerId = loot[0]); var after = s.State;
            Assert.That(Row(s), Is.EqualTo(new[] { "C10:1", "C46:2" })); Assert.That(after.controllers[1].instanceId, Is.EqualTo(before.controllers[1].instanceId));
            Assert.That(after.controllers[1].Enchantments(), Is.EqualTo(new[] { "slotless" }), "the enchantment of the claimed copy is on the diamond");
            Assert.That(after.gold, Is.EqualTo(before.gold)); Assert.That(result.receipt.randomResults, Is.Empty); Assert.That(Streams(after), Is.EqualTo(Streams(before)));
            var keptEnchant = Effects(result, "MergeEnchantmentKept").Single(); Assert.That(keptEnchant.sourceId, Is.EqualTo("slotless")); Assert.That(keptEnchant.detail, Is.EqualTo(claimed));
            Assert.That(Effects(result, "ControllersMerged").Single().detail, Is.EqualTo(before.controllers[1].instanceId + ":" + before.controllers[2].instanceId + ":" + claimed));
            Assert.That(after.shop.acquiredControllerIds, Is.Empty, "the claimed copy left; the diamond is the card held before");
            Assert.That(s.ShopGroups().Single().closed, Is.True); Assert.That(s.IsLootPending, Is.False);
            // 2.6-d: 2 + 2 for the copies held and (5 + 5) / 2 = 5 for the free enchanted copy; the diamond alone would be (15 + 5) / 2 = 10.
            Assert.That(s.GetControllerSalePrice(after.controllers[1].instanceId), Is.EqualTo(9));
            AssertReloads(s);
        }

        // ---- RULES_DELTA 3-a, 2.1-b, 5-c, 3-i: what does not merge ----

        [Test] public void V116_TwoCopiesADiamondWithTwoCopiesOtherNamesAndUniqueCardsDoNotMerge()
        {
            // A second copy.
            string offer = null; var two = NormalShop(x => { Equip(x, "C46", "C10"); offer = Offer(x, "C46"); });
            var result = Do(two, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(two), Is.EqualTo(new[] { "C46:1", "C10:1", "C46:1" })); Assert.That(Effects(result, "ControllersMerged"), Is.Empty); Assert.That(two.State.shop.mergedSaleCaps, Is.Empty); AssertReloads(two);
            // A diamond and one copy: the bought card is the second one-star copy; the diamond does not count (2.1-b).
            var diamond = NormalShop(x => { Equip(x, "C46", "C46"); x.controllers[0].star = 2; offer = Offer(x, "C46"); });
            result = Do(diamond, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(diamond), Is.EqualTo(new[] { "C46:2", "C46:1", "C46:1" })); Assert.That(Effects(result, "ControllersMerged"), Is.Empty); AssertReloads(diamond);
            // Three cards of different names.
            var names = NormalShop(x => { Equip(x, "C46", "C10"); offer = Offer(x, "C13"); });
            result = Do(names, CommandKind.Buy, c => c.offerId = offer); Assert.That(Row(names), Is.EqualTo(new[] { "C46:1", "C10:1", "C13:1" })); Assert.That(Effects(result, "ControllersMerged"), Is.Empty);
            // A unique card is never held twice in a normal run, so it cannot gather three copies (5-b, 5-c).
            Assert.That(ControllerRules.IsUniqueController("C02", cfg), Is.True);
            var unique = NormalShop(x => { Equip(x, "C02"); offer = Offer(x, "C02"); }); AssertRefused(unique, offer, GameSession.UniqueControllerOwned);
        }

        [Test] public void V116_ADebugWorkspaceNeverMergesAndKeepsItsLimits()
        {
            // 3-i: a debug workspace places cards as they are; three one-star copies stay three cards.
            string offer = null; var s = Edit(Shop(), x => { Equip(x, "C46", "C46"); x.gold = 200; offer = PutOffer(x, "controller", "C46"); });
            Assert.That(s.State.isDebug, Is.True); Assert.That(s.DuplicateCardViewOf(offer).ownedOneStar, Is.EqualTo(2)); Assert.That(s.DuplicateCardViewOf(offer).wouldMerge, Is.False);
            var result = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(s), Is.EqualTo(new[] { "C46:1", "C46:1", "C46:1" })); Assert.That(Effects(result, "ControllersMerged"), Is.Empty); Assert.That(s.State.shop.mergedSaleCaps, Is.Empty);
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), s.State), Throws.Nothing, "a debug workspace may hold three copies");
            // Without a merge there is no exemption from the slots (3-f applies to a card that merges).
            var full = Edit(Shop(), x => { Equip(x, "C46", "C46", "C10", "C13", "C12"); x.controllerSlots = cfg.initialControllerSlots; x.gold = 200; offer = PutOffer(x, "controller", "C46"); });
            Assert.That(full.PurchaseError(offer), Is.EqualTo(RowFull));
        }

        // ---- RULES_DELTA 3-f: a card that merges at once ignores the slots and the total ----

        [Test] public void V116_AFullRowTakesTheCopyThatMergesAndRefusesAnyOtherCard()
        {
            string third = null, other = null;
            var s = NormalShop(x => { Equip(x, "C46", "C46", "C10", "C13", "C12"); third = Offer(x, "C46"); other = Offer(x, "C14"); });
            Assert.That(ControllerRules.OrdinaryUsed(s.State.controllers, cfg), Is.EqualTo(s.State.controllerSlots), "every ordinary slot is taken");
            AssertRefused(s, other, RowFull); Assert.That(s.PurchaseError(third), Is.Null);
            Do(s, CommandKind.Buy, c => c.offerId = third); Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C10:1", "C13:1", "C12:1" }));
            Assert.That(s.PurchaseError(other), Is.Null, "the merge freed a slot"); AssertReloads(s);
            // Gold is still needed (3-f).
            var poor = NormalShop(x => { Equip(x, "C46", "C46", "C10", "C13", "C12"); third = Offer(x, "C46"); x.gold = 4; }); AssertRefused(poor, third, "金币不足。");
        }

        [Test] public void V116_TenCardsStillTakeTheCopyThatMergesFromTheShelfAndFromTheLoot()
        {
            string[] held = { "C46", "C46", "C10", "C13", "C12", "C14", "C17", "C18", "C19", "C20" };
            Action<RunState> ten = x => { Equip(x, held); foreach (var c in x.controllers.Skip(cfg.initialControllerSlots)) c.enchantmentId = "slotless"; };
            string third = null, other = null;
            var s = NormalShop(x => { ten(x); third = Offer(x, "C46"); other = Offer(x, "C05", "slotless"); });
            Assert.That(s.State.controllers.Count, Is.EqualTo(cfg.maxControllerInstances)); Assert.That(ControllerRules.OrdinaryUsed(s.State.controllers, cfg), Is.EqualTo(cfg.initialControllerSlots));
            AssertRefused(s, other, RowFull); // a slotless card needs no slot but would be the eleventh card
            Do(s, CommandKind.Buy, c => c.offerId = third);
            Assert.That(s.State.controllers.Count, Is.EqualTo(9)); Assert.That(Row(s).First(), Is.EqualTo("C46:2")); Assert.That(s.PurchaseError(other), Is.Null); AssertReloads(s);
            string[] loot = null; var claim = NormalShop(x => { ten(x); loot = Loot(x, "L1", 1, "C46", "C05"); });
            AssertRefused(claim, loot[1], RowFull); Do(claim, CommandKind.Buy, c => c.offerId = loot[0]);
            Assert.That(claim.State.controllers.Count, Is.EqualTo(9)); Assert.That(Row(claim).First(), Is.EqualTo("C46:2")); AssertReloads(claim);
        }

        // ---- RULES_DELTA 3-e: enchantments ----

        [Test] public void V116_ThreeDifferentEnchantmentsAllStayOnTheDiamondInCardOrder()
        {
            // Row: C10, C46 [mult2], C46 [base10]; the shelf copy carries slotless (premium 5, so it costs 10).
            string offer = null; var s = NormalShop(x => { Equip(x, "C10", "C46", "C46"); x.controllers[1].enchantmentId = "mult2"; x.controllers[2].enchantmentId = "base10"; offer = Offer(x, "C46", "slotless"); });
            var before = s.State; var result = Do(s, CommandKind.Buy, c => c.offerId = offer); var diamond = s.State.controllers[1];
            Assert.That(diamond.Enchantments(), Is.EqualTo(new[] { "mult2", "base10", "slotless" }), "left to right; a diamond of the main run carries up to three (11-c)");
            Assert.That(Effects(result, "MergeEnchantmentKept").Select(e => e.sourceId + "@" + e.detail), Is.EqualTo(new[] { "mult2@" + before.controllers[1].instanceId, "base10@" + before.controllers[2].instanceId, "slotless@" + Instance(before, offer) }));
            Assert.That(Effects(result, GameSession.MergeCashEffect), Is.Empty); Assert.That(s.State.gold, Is.EqualTo(before.gold - 10));
            Assert.That(ControllerRules.OrdinaryUsed(s.State.controllers, cfg), Is.EqualTo(1), "the diamond is slotless now");
            AssertReloads(s);
        }

        // 3-e: the premium divided by the resale divisor, rounded down: slotless 2, base 1, score 2, submission 2, roll 1.
        [TestCase("slotless", 2)] [TestCase("base10", 1)] [TestCase("mult2", 2)] [TestCase("submit1", 2)] [TestCase("roll1", 1)]
        public void V116_ARepeatedEnchantmentIsKeptOnceAndTheOthersTurnIntoGold(string enchant, int gold)
        {
            Assert.That(cfg.Enchantment(enchant).buyPremium / cfg.controllerSellDivisor, Is.EqualTo(gold));
            string offer = null; var s = NormalShop(x => { Equip(x, "C46", "C46"); foreach (var c in x.controllers) c.enchantmentId = enchant; offer = Offer(x, "C46", enchant); });
            var before = s.State; int price = s.GetOfferPrice(before.shop.offers.Single(o => o.offerId == offer)); Assert.That(price, Is.EqualTo(5 + cfg.Enchantment(enchant).buyPremium));
            var result = Do(s, CommandKind.Buy, c => c.offerId = offer); var after = s.State;
            Assert.That(after.controllers.Single().Enchantments(), Is.EqualTo(new[] { enchant }));
            Assert.That(Effects(result, "MergeEnchantmentKept").Single().detail, Is.EqualTo(before.controllers[0].instanceId), "the first one stays");
            var cashed = Effects(result, GameSession.MergeCashEffect);
            Assert.That(cashed.Select(e => e.sourceId + "@" + e.detail + "=" + e.newValue), Is.EqualTo(new[] { enchant + "@" + before.controllers[1].instanceId + "=" + gold, enchant + "@" + Instance(before, offer) + "=" + gold }));
            Assert.That(after.gold, Is.EqualTo(before.gold - price + 2 * gold)); Assert.That(result.receipt.goldAfter, Is.EqualTo(after.gold)); Assert.That(Effects(result, "Purchased").Single().newValue, Is.EqualTo(after.gold));
            AssertReloads(s); // the purchase receipt and the gold of the merge agree in the save check
        }

        [Test] public void V116_ARepeatAmongDifferentEnchantmentsIsTheOnlyOneCashed()
        {
            // base, base, score: base and score stay, the second base pays 2 / 2 = 1.
            string offer = null; var s = NormalShop(x => { Equip(x, "C46", "C46"); foreach (var c in x.controllers) c.enchantmentId = "base10"; offer = Offer(x, "C46", "mult2"); });
            var before = s.State; var result = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.controllers.Single().Enchantments(), Is.EqualTo(new[] { "base10", "mult2" }));
            var cashed = Effects(result, GameSession.MergeCashEffect).Single(); Assert.That(cashed.detail, Is.EqualTo(before.controllers[1].instanceId)); Assert.That(cashed.newValue, Is.EqualTo(1));
            Assert.That(s.State.gold, Is.EqualTo(before.gold - (5 + 5) + 1));
        }

        // ---- RULES_DELTA 3-d: the state of the diamond ----

        [Test] public void V116_AGrowthCardTakesTheLargestGrownPartAndTheLargestCatchUpSeparately()
        {
            // The shop after stage 7 is cycle 3: an additive growth card on offer carries 2 x 0.5 as catch-up. C51 starts at 1.0.
            // Held: (grown 0.8, catch-up 0.5) and (grown 1.6, no catch-up); bought: (0, 1.0).
            string offer = null; var s = NormalShop(x => { Equip(x, "C51", "C10", "C51"); x.controllers[0].state.growth = 80; x.controllers[0].state.growthCatchup = 50; x.controllers[2].state.growth = 160; offer = Offer(x, "C51"); }, 6);
            var before = s.State; string bought = Instance(before, offer); int start = cfg.Controller("C51").parameters.growthStart;
            Assert.That(before.shop.offers.Single(o => o.offerId == offer).controller.state.growthCatchup, Is.EqualTo(100)); Assert.That(start, Is.EqualTo(100));
            var result = Do(s, CommandKind.Buy, c => c.offerId = offer); var diamond = s.State.controllers[0];
            Assert.That(diamond.state.growth, Is.EqualTo(160)); Assert.That(diamond.state.growthCatchup, Is.EqualTo(100));
            Assert.That(Taken(result, "growth").detail, Is.EqualTo(before.controllers[2].instanceId)); Assert.That(Taken(result, "growth").newValue, Is.EqualTo(160));
            Assert.That(Taken(result, "growthCatchup").detail, Is.EqualTo(bought)); Assert.That(Taken(result, "growthCatchup").newValue, Is.EqualTo(100));
            Assert.That(Taken(result, "other").detail, Is.EqualTo(before.controllers[0].instanceId));
            // 2.3-b: the diamond reads 4 x (1.0 + 1.0 + 1.6) = 14.4; the three copies together read 2.3 + 2.6 + 2.0 = 6.9.
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C51", 2, diamond.state, false, out long reading), Is.True); Assert.That(reading, Is.EqualTo(1440));
            // 2.4-a, A5: with the grown part halved, 4 x (1.0 + 1.0 + 0.8) = 11.2 against 1.9 + 1.8 + 2.0 = 5.7.
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C51", 2, diamond.state, true, out long halved), Is.True); Assert.That(halved, Is.EqualTo(1120));
            AssertReloads(s);
        }

        [Test] public void V116_FundsAndSaleBonusesAddUpTheCultivationCountIsTheLargestAndTheCountdownTheShortest()
        {
            // C52: funds 3 + 6 + 0 and sale bonuses 1 + 2 + 0.
            string offer = null; var fund = NormalShop(x => { Equip(x, "C52", "C52"); x.controllers[0].state.fundAccrual = 3; x.controllers[0].state.saleBonus = 1; x.controllers[1].state.fundAccrual = 6; x.controllers[1].state.saleBonus = 2; offer = Offer(x, "C52"); });
            var result = Do(fund, CommandKind.Buy, c => c.offerId = offer); var card = fund.State.controllers.Single();
            Assert.That(card.state.fundAccrual, Is.EqualTo(9)); Assert.That(card.state.saleBonus, Is.EqualTo(3)); Assert.That(Taken(result, "fund").newValue, Is.EqualTo(9)); Assert.That(Taken(result, "saleBonus").newValue, Is.EqualTo(3)); AssertReloads(fund);
            // C117 (a cultivation card): rewritten faces 4 and 8 and a new card's 0: the largest (A6).
            var grown = NormalShop(x => { Equip(x, "C117", "C117"); x.controllers[0].state.cultivationFacesChanged = 4; x.controllers[1].state.cultivationFacesChanged = 8; offer = Offer(x, "C117"); });
            result = Do(grown, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(grown.State.controllers.Single().state.cultivationFacesChanged, Is.EqualTo(8)); Assert.That(Taken(result, "cultivation").newValue, Is.EqualTo(8)); AssertReloads(grown);
            // C141 counts cleared stages (2 and 1 here); the copy just bought has cleared none, and the fewest is taken.
            var bloom = NormalShop(x => { Equip(x, "C141", "C141"); x.controllers[0].state.growth = 2; x.controllers[1].state.growth = 1; offer = Offer(x, "C141"); });
            string bought = Instance(bloom.State, offer); result = Do(bloom, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(bloom.State.controllers.Single().state.growth, Is.EqualTo(0)); Assert.That(Taken(result, "growth").detail, Is.EqualTo(bought)); AssertReloads(bloom);
        }

        [Test] public void V116_TheOtherStateIsTheLeftmostCardsAndOnlyGettingAColourCardDraws()
        {
            // C45: red, blue and the copy that is bought. Getting a C45 draws its colour as before (one effect ticket); the
            // merge itself draws nothing and keeps the leftmost card's colour.
            string offer = null; var s = NormalShop(x => { Equip(x, "C45", "C45"); x.controllers[0].state.activeColor = "red"; x.controllers[1].state.activeColor = "blue"; offer = Offer(x, "C45"); });
            var before = s.State; var result = Do(s, CommandKind.Buy, c => c.offerId = offer); var after = s.State;
            Assert.That(after.controllers.Single().state.activeColor, Is.EqualTo("red")); Assert.That(Taken(result, "other").detail, Is.EqualTo(before.controllers[0].instanceId));
            var draw = result.receipt.randomResults.Single(); Assert.That(draw.kind, Is.EqualTo("C45Acquire")); Assert.That(draw.stream, Is.EqualTo("effect")); Assert.That(draw.sourceId, Is.EqualTo(Instance(before, offer)));
            Assert.That(after.effectRngState, Is.EqualTo(draw.afterState)); Assert.That(new[] { after.diceRngState, after.shopRngState, after.stageRngState }, Is.EqualTo(new[] { before.diceRngState, before.shopRngState, before.stageRngState }));
            AssertReloads(s);
        }

        // ---- RULES_DELTA 3-g: no random number (acceptance R04) ----

        [Test] public void V116_AMergeLeavesEveryStreamWhereItWasAndTheRunReplaysToTheSameStates()
        {
            string third = null, plain = null; var start = NormalShop(x => { Equip(x, "C46", "C46"); third = Offer(x, "C46"); plain = Offer(x, "C13"); }).State;
            Func<string, List<string>> play = offer =>
            {
                var s = new GameSession(cfg, new MemorySaveStore(), start); var hashes = new List<string>();
                var bought = Do(s, CommandKind.Buy, c => c.offerId = offer); hashes.Add(bought.receipt.stateHash);
                Assert.That(Streams(s.State), Is.EqualTo(Streams(start)), "buying a card, merging or not, draws nothing");
                foreach (var kind in new[] { CommandKind.LeaveShop, CommandKind.StartStage, CommandKind.Roll }) hashes.Add(Do(s, kind).receipt.stateHash);
                hashes.Add(string.Join(",", s.State.hand.currentResults.Select(r => r.dieId + "=" + r.currentFaceId))); hashes.Add(string.Join(",", Streams(s.State)));
                return hashes;
            };
            var merged = play(third); var again = play(third); var control = play(plain);
            Assert.That(again, Is.EqualTo(merged), "the same commands from the same save give the same states");
            // Against a run that bought another card instead: the same dice fall the same way and every stream ends alike.
            Assert.That(merged.Skip(4), Is.EqualTo(control.Skip(4))); Assert.That(merged[0], Is.Not.EqualTo(control[0]));
        }

        // ---- RULES_DELTA 3-h: after a merge ----

        [Test] public void V116_AfterAMergeTheCardCanBeBoughtAgainAndThreeMoreCopiesMakeASecondDiamond()
        {
            string offer = null; var s = NormalShop(x => { Equip(x, "C46", "C46"); offer = Offer(x, "C46"); });
            string first = s.State.controllers[0].instanceId; Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(Row(s), Is.EqualTo(new[] { "C46:2" }));
            s = Then(s, x => offer = Offer(x, "C46")); string fourth = Instance(s.State, offer); var result = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C46:1" })); Assert.That(Effects(result, "ControllersMerged"), Is.Empty); AssertReloads(s);
            s = Then(s, x => offer = Offer(x, "C46")); result = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C46:1", "C46:1" }), "a diamond and two copies: no merge (2.1-b)"); Assert.That(Effects(result, "ControllersMerged"), Is.Empty); AssertReloads(s);
            s = Then(s, x => offer = Offer(x, "C46")); result = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C46:2" })); Assert.That(s.State.controllers.Select(c => c.instanceId), Is.EqualTo(new[] { first, fourth }), "the second diamond is the leftmost of the three new copies");
            Assert.That(Effects(result, "ControllersMerged").Single().oldValue, Is.EqualTo(1)); Assert.That(result.receipt.randomResults, Is.Empty);
            // 3-k: this diamond was bought here for 5, so it keeps that record; its three parts resold for min(2, 5) each.
            var shop = s.State.shop; Assert.That(shop.acquiredControllerIds, Is.EqualTo(new[] { fourth })); Assert.That(shop.paidControllerPrices.Single().instanceId, Is.EqualTo(fourth)); Assert.That(shop.paidControllerPrices.Single().paid, Is.EqualTo(5));
            Assert.That(shop.mergedSaleCaps.Select(c => c.instanceId + "=" + c.paid), Is.EqualTo(new[] { first + "=6", fourth + "=6" }));
            Assert.That(s.GetControllerSalePrice(fourth), Is.EqualTo(5), "15 / 2 = 7, at most the 5 paid for the kept copy, at most the 6 of the parts");
            AssertReloads(s);
        }

        [Test] public void V116_ACardUpgradedByTheBossLootDoesNotCountTowardsAMerge()
        {
            // RULES_DELTA 4-d then 3: two copies and a pending diamond upgrade. The shelf is closed until the loot is taken,
            // so a merge never happens while the upgrade is unclaimed; the upgraded copy then leaves only one copy to count.
            string offer = null; var s = NormalShop(x =>
            {
                Equip(x, "C46", "C46"); offer = Offer(x, "C46");
                x.shop.groups.Add(new ShopGroup { groupId = "LOOT", kind = "L7", picks = 1 });
                foreach (var card in x.controllers) x.shop.offers.Add(new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = GameSession.DiamondUpgradeCategory, contentId = "C46", basePrice = 5, groupId = "LOOT", targetInstanceId = card.instanceId });
                x.shop.offers.Add(new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = "gold", contentId = "GOLD", basePrice = cfg.lootGoldValue, groupId = "LOOT" });
            });
            Assert.That(s.DuplicateCardViewOf(offer).wouldMerge, Is.True); AssertRefused(s, offer, "先领取首领战利品。");
            Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.category == GameSession.DiamondUpgradeCategory).offerId);
            Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C46:1" })); Assert.That(s.DuplicateCardViewOf(offer).wouldMerge, Is.False);
            var result = Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C46:1", "C46:1" })); Assert.That(Effects(result, "ControllersMerged"), Is.Empty);
            s = Then(s, x => offer = Offer(x, "C46")); Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C46:2" })); AssertReloads(s);
        }

        [Test] public void V116_AfterAMergeTheNextStageBindsTheMimicToItsNewNeighbour()
        {
            // RULES_DELTA 3-j: C41 copies the card to its right when a stage starts. Row: C46, C41, C46, C10; the merge takes
            // the copy next to the mimic away, so the next stage binds it to C10 on the row as it stands then.
            string offer = null; var s = NormalShop(x => { Equip(x, "C46", "C41", "C46", "C10"); offer = Offer(x, "C46"); });
            var before = s.State; Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(Row(s), Is.EqualTo(new[] { "C46:2", "C41:1", "C10:1" }));
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); var stage = s.State.stage;
            Assert.That(stage.controllerOrderSnapshot, Is.EqualTo(new[] { before.controllers[0].instanceId, before.controllers[1].instanceId, before.controllers[3].instanceId }));
            var binding = stage.mimicBindings.Single(); Assert.That(binding.sourceInstanceId, Is.EqualTo(before.controllers[1].instanceId)); Assert.That(binding.targetInstanceId, Is.EqualTo(before.controllers[3].instanceId));
        }

        // ---- RULES_DELTA 3-i, 12-c: the invariant of the save (acceptance R09) ----

        [Test] public void V116_ANormalSaveWithThreeOneStarCopiesIsRefusedAndADebugWorkspaceIsExempt()
        {
            Func<string[], Action<RunState>, RunState> normal = (cards, edit) => { var x = New().State; Equip(x, cards); edit?.Invoke(x); return x; };
            AssertRejected(normal(new[] { "C46", "C46", "C46" }, null), GameSession.SameNameCopiesRejected);
            AssertRejected(normal(new[] { "C46", "C10", "C46", "C13", "C46" }, null), GameSession.SameNameCopiesRejected);
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), normal(new[] { "C46", "C46", "C10", "C10" }, null)), Throws.Nothing, "two copies of each");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), normal(new[] { "C46", "C46", "C46", "C46" }, x => { x.controllers[0].star = 2; x.controllers[2].star = 2; })), Throws.Nothing, "two diamonds and two copies");
            AssertRejected(normal(new[] { "C46", "C46", "C46", "C46" }, x => x.controllers[0].star = 2), GameSession.SameNameCopiesRejected);
            // C45 and C93 are ordinary cards (5-d) and fall under the same limit.
            AssertRejected(normal(new[] { "C93", "C93", "C93" }, null), GameSession.SameNameCopiesRejected);
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), Edit(New(), x => Equip(x, "C46", "C46", "C46", "C46")).State), Throws.Nothing, "a debug workspace is exempt (3-i)");
        }

        [Test] public void V116_TheSaveKeepsTheResaleCapOfTheMergeAndRefusesABrokenOne()
        {
            string offer = null; var store = new MemorySaveStore(); var s = EditNormal(Shop(), x => { x.gold = 200; Equip(x, "C10", "C46", "C46"); x.controllerSlots = cfg.initialControllerSlots; offer = Offer(x, "C46"); }, store); // T-101
            Do(s, CommandKind.Buy, c => c.offerId = offer); string diamond = s.State.controllers[1].instanceId, other = s.State.controllers[0].instanceId;
            Assert.That(store.Saved.shop.mergedSaleCaps.Single().instanceId, Is.EqualTo(diamond)); Assert.That(store.Saved.shop.mergedSaleCaps.Single().paid, Is.EqualTo(6));
            var reloaded = new GameSession(cfg, new MemorySaveStore(), store.Saved);
            Assert.That(GameSession.StateHash(reloaded.State), Is.EqualTo(GameSession.StateHash(s.State))); Assert.That(reloaded.GetControllerSalePrice(diamond), Is.EqualTo(6), "the cap survives the reload");
            var clone = store.Saved.Clone(); clone.shop.mergedSaleCaps[0].paid = 1; Assert.That(store.Saved.shop.mergedSaleCaps[0].paid, Is.EqualTo(6), "a clone owns its list");
            var changed = store.Saved.Clone(); changed.shop.mergedSaleCaps[0].paid = 5; Assert.That(GameSession.StateHash(changed), Is.Not.EqualTo(GameSession.StateHash(store.Saved)), "the cap is rules state");
            Action<Action<RunState>, string> rejects = (corrupt, why) => { var x = store.Saved.Clone(); corrupt(x); Assert.That(() => new GameSession(cfg, new MemorySaveStore(), x), Throws.Exception.With.Message.EqualTo(GameSession.MergedSaleCapRejected), why); };
            rejects(x => x.shop.mergedSaleCaps = null, "no list"); rejects(x => x.shop.mergedSaleCaps[0] = null, "a null entry");
            rejects(x => x.shop.mergedSaleCaps[0].paid = -1, "a negative cap"); rejects(x => x.shop.mergedSaleCaps.Add(x.shop.mergedSaleCaps[0].Clone()), "the same card twice");
            rejects(x => x.shop.mergedSaleCaps[0].instanceId = other, "a one-star card"); rejects(x => x.shop.mergedSaleCaps[0].instanceId = "ITEM_99999", "a card that is not held");
            rejects(x => x.controllers[1].star = 1, "the merged card is no diamond");
        }

        // ---- RULES_DELTA 2.6-d, 3-k: reselling in the shop of the merge (acceptance R13) ----

        [Test] public void V116_ADiamondMergedInThisShopResellsForNoMoreThanItsThreeParts()
        {
            // The reference vector SP-16. C10 costs 3 and resells for 1; with C98 the third copy costs 2. The diamond lists
            // 9 and would resell for 4; here it is capped at 1 + 1 + 1.
            Assert.That(cfg.Controller("C98").parameters.priceDelta, Is.EqualTo(-1)); Assert.That(cfg.Controller("C10").buyPrice, Is.EqualTo(3));
            string offer = null; var s = NormalShop(x => { Equip(x, "C10", "C10", "C98"); offer = Offer(x, "C10"); });
            var before = s.State; long parts = before.controllers.Take(2).Sum(c => s.GetControllerSalePrice(c.instanceId)); Assert.That(parts, Is.EqualTo(2));
            Assert.That(s.GetOfferPrice(before.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(2));
            Do(s, CommandKind.Buy, c => c.offerId = offer); string diamond = s.State.controllers[0].instanceId;
            Assert.That(s.State.shop.mergedSaleCaps.Single().paid, Is.EqualTo(3), "1 + 1 and min(1, the 2 paid) for the copy bought here");
            Assert.That(s.GetControllerSalePrice(diamond), Is.EqualTo(3)); Assert.That(s.ControllerSalePriceIn(s.State, s.State.controllers[0]), Is.EqualTo(3));
            var sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = diamond);
            Assert.That(Effects(sold, "Sold").Single().newValue, Is.EqualTo(3)); Assert.That(s.State.gold, Is.EqualTo(before.gold - 2 + 3));
            Assert.That(s.State.gold - before.gold, Is.LessThanOrEqualTo(parts), "buying the third copy and selling the diamond brings no more than selling the two copies held");
            Assert.That(s.State.shop.mergedSaleCaps, Is.Empty, "the record leaves with the card"); AssertReloads(s);
            // Once the player has left this shop the diamond is worth its own price (2.6-a): 9 / 2 = 4.
            var kept = NormalShop(x => { Equip(x, "C10", "C10", "C98"); offer = Offer(x, "C10"); }); Do(kept, CommandKind.Buy, c => c.offerId = offer); Do(kept, CommandKind.LeaveShop);
            Assert.That(kept.State.shop, Is.Null); Assert.That(kept.GetControllerSalePrice(kept.State.controllers[0].instanceId), Is.EqualTo(4));
        }

        // A32 (2026-12-19): a repeated-enchantment refund does not use up the diamond's same-shop resale cap.
        [Test] public void V116_R13_A32_TheRefundDoesNotReduceTheThreePartResaleCap()
        {
            string offer = null;
            var s = NormalShop(x =>
            {
                Equip(x, "C10", "C10", "C98"); x.controllers[2].star = 2;
                x.controllers[0].enchantmentId = x.controllers[1].enchantmentId = "base10";
                offer = Offer(x, "C10", "base10");
            });
            var before = s.State; string kept = before.controllers[0].instanceId;
            long parts = before.controllers.Take(2).Sum(c => s.GetControllerSalePrice(c.instanceId));
            Assert.That(parts, Is.EqualTo(4));
            Assert.That(s.GetOfferPrice(before.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(1));
            Assert.That(s.DuplicateCardViewOf(offer).mergePreview.cashOutGold, Is.EqualTo(2));
            var buy = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Effects(buy, GameSession.MergeCashEffect).Select(e => e.newValue), Is.EqualTo(new long[] { 1, 1 }));
            Assert.That(s.State.gold, Is.EqualTo(before.gold - 1 + 2));
            Assert.That(s.State.shop.mergedSaleCaps.Single().paid, Is.EqualTo(5), "two copies at 2 and one at 1");
            AssertReloads(s);
            Assert.That(s.GetControllerSalePrice(kept), Is.EqualTo(5));
            Do(s, CommandKind.Sell, c => c.itemInstanceId = kept);
            Assert.That(s.State.gold - before.gold, Is.EqualTo(parts + 2)); AssertReloads(s);
        }

        [Test] public void V116_R13_A32_FullRefundMayExceedAllThreePaidPrices()
        {
            string offer = null;
            var s = NormalShop(x =>
            {
                Equip(x, "C98", "C98"); x.controllers.ForEach(c => c.star = 2);
                offer = Offer(x, "C10", "slotless");
            });
            long initialGold = s.State.gold;
            // Pay for real refreshes, then control only the matching shelf offer of each new batch.
            foreach (int refresh in new[] { 3, 5 })
            {
                Assert.That(s.GetOfferPrice(s.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(1));
                Do(s, CommandKind.Buy, c => c.offerId = offer);
                Assert.That(s.GetRefreshPrice(), Is.EqualTo(refresh));
                Do(s, CommandKind.RefreshControllers);
                s = Then(s, x => offer = Offer(x, "C10", "slotless"));
            }
            var before = s.State;
            Assert.That(before.gold, Is.EqualTo(initialGold - 2 - 8));
            Assert.That(before.controllers.Skip(2).Sum(c => s.GetControllerSalePrice(c.instanceId)), Is.EqualTo(2));
            Assert.That(s.GetOfferPrice(before.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(1));
            var preview = s.DuplicateCardViewOf(offer).mergePreview;
            Assert.That(preview.cashOutGold, Is.EqualTo(4));
            Assert.That(preview.cashOut.Select(p => p.gold), Is.EqualTo(new long[] { 2, 2 }));
            var result = Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Effects(result, GameSession.MergeCashEffect).Select(e => e.newValue), Is.EqualTo(new long[] { 2, 2 }));
            Assert.That(s.State.gold, Is.EqualTo(before.gold - 1 + 4));
            string kept = before.controllers[2].instanceId;
            Assert.That(s.State.shop.mergedSaleCaps.Single().paid, Is.EqualTo(3));
            Assert.That(s.GetControllerSalePrice(kept), Is.EqualTo(1), "the kept card's paid price also applies");
            AssertReloads(s);
            var saved = s.State;
            Do(s, CommandKind.Sell, c => c.itemInstanceId = kept);
            Assert.That(s.State.gold - before.gold, Is.EqualTo(4));
            Assert.That(s.State.gold - initialGold, Is.EqualTo(-6), "all three purchases and both refreshes");
            AssertReloads(s);
            var leave = new GameSession(cfg, new MemorySaveStore(), saved);
            Do(leave, CommandKind.LeaveShop);
            Assert.That(leave.GetControllerSalePrice(kept), Is.EqualTo(7), "after leaving, (3 x 3 + 5) / 2");
        }

        [Test] public void V116_WithARecycleKingThePartsCountAtTheirOwnRates()
        {
            // The reference vector SP-17. A diamond C140 acts: the two copies held resell at full price (3 each), the copy
            // bought here at the ordinary rate (1), 7 together; the diamond's full price 9 is capped at 7.
            string offer = null; var s = NormalShop(x => { Equip(x, "C10", "C10", "C140"); x.controllers[2].star = 2; offer = Offer(x, "C10"); });
            Assert.That(s.State.controllers.Take(2).Select(c => s.GetControllerSalePrice(c.instanceId)), Is.EqualTo(new long[] { 3, 3 }));
            Do(s, CommandKind.Buy, c => c.offerId = offer); string diamond = s.State.controllers[0].instanceId;
            Assert.That(s.State.shop.mergedSaleCaps.Single().paid, Is.EqualTo(7)); Assert.That(s.GetControllerSalePrice(diamond), Is.EqualTo(7));
            Assert.That(Effects(Do(s, CommandKind.Sell, c => c.itemInstanceId = diamond), "Sold").Single().newValue, Is.EqualTo(7));
        }

        [Test] public void V116_ThreeCopiesBoughtInOneShopNeverSellForMoreThanWasPaid()
        {
            // With C98 each C10 costs 2 and resells here for min(1, 2) = 1. The diamond keeps the kept copy's record (3-k):
            // bought here for 2, so 9 / 2 = 4 becomes at most 2, and at most the 3 of its parts.
            string offer = null; var s = NormalShop(x => { Equip(x, "C98"); offer = Offer(x, "C10"); }); long gold = s.State.gold;
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            s = Then(s, x => offer = Offer(x, "C10")); Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.controllers.Skip(1).Select(c => s.GetControllerSalePrice(c.instanceId)), Is.EqualTo(new long[] { 1, 1 }));
            s = Then(s, x => offer = Offer(x, "C10")); Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(Row(s), Is.EqualTo(new[] { "C98:1", "C10:2" })); string diamond = s.State.controllers[1].instanceId; var shop = s.State.shop;
            Assert.That(shop.acquiredControllerIds, Is.EqualTo(new[] { diamond })); Assert.That(shop.paidControllerPrices.Single().paid, Is.EqualTo(2)); Assert.That(shop.mergedSaleCaps.Single().paid, Is.EqualTo(3));
            Assert.That(s.GetControllerSalePrice(diamond), Is.EqualTo(2));
            Do(s, CommandKind.Sell, c => c.itemInstanceId = diamond); Assert.That(s.State.gold, Is.EqualTo(gold - 6 + 2)); AssertReloads(s);
        }

        [Test] public void V116_TheCapIsWhatThePartsWereWorthWhenTheyMerged()
        {
            // Reading M-01 of docs/specs/v116/M1B_NOTES.md: 2.6-d's "what the three resold for before the merge" is fixed at
            // the merge. Merged without a recycle king: 1 + 1 + 1 = 3. A C140 bought afterwards in the same shop makes the
            // diamond's own price the full 9 (its kept copy was held before), and the cap stays 3.
            string third = null, king = null; var s = NormalShop(x => { Equip(x, "C10", "C10"); third = Offer(x, "C10"); king = Offer(x, "C140"); });
            Do(s, CommandKind.Buy, c => c.offerId = third); string diamond = s.State.controllers[0].instanceId; Assert.That(s.GetControllerSalePrice(diamond), Is.EqualTo(3));
            Do(s, CommandKind.Buy, c => c.offerId = king); Assert.That(Row(s), Is.EqualTo(new[] { "C10:2", "C140:1" }));
            Assert.That(s.GetControllerSalePrice(diamond), Is.EqualTo(3)); Assert.That(s.State.shop.mergedSaleCaps.Single().paid, Is.EqualTo(3));
            // The other way round: merged while a C140 acted (3 + 3 + 1 = 7); once that C140 is sold the diamond is worth its
            // own 9 / 2 = 4, below the cap.
            var held = NormalShop(x => { Equip(x, "C10", "C10", "C140"); third = Offer(x, "C10"); }); string recycler = held.State.controllers[2].instanceId;
            Do(held, CommandKind.Buy, c => c.offerId = third); diamond = held.State.controllers[0].instanceId; Assert.That(held.GetControllerSalePrice(diamond), Is.EqualTo(7));
            Do(held, CommandKind.Sell, c => c.itemInstanceId = recycler); Assert.That(held.State.shop.mergedSaleCaps.Single().paid, Is.EqualTo(7)); Assert.That(held.GetControllerSalePrice(diamond), Is.EqualTo(4));
        }

        // ---- RULES_DELTA 8: the data of the duplicate-card reminder (acceptance U05) ----

        [Test] public void V116_TheReminderCountsCopiesAndDiamondsForShelfAndLootCardsAndFollowsEveryChange()
        {
            // Held: C10; C13 [base] twice; a diamond C12; a diamond C14 and two slotless C14 (grown 0.2 and 0.6); the unique C02.
            // Shelf: C46 (none held), C10 (one copy), C13 [score] (two copies), C12 (a diamond).
            // Loot: C46, C10, C13, C12, C14 (a diamond and two copies), C02 (unique, held).
            string[] shelf = null, loot = null;
            var s = NormalShop(x =>
            {
                Equip(x, "C10", "C13", "C13", "C12", "C14", "C14", "C14", "C02"); var row = x.controllers; x.controllerSlotPurchases = 1;
                row[1].enchantmentId = "base10"; row[2].enchantmentId = "base10"; row[3].star = 2; row[4].star = 2;
                row[5].enchantmentId = "slotless"; row[5].state.growth = 20; row[6].enchantmentId = "slotless"; row[6].state.growth = 60; row[7].enchantmentId = "slotless";
                shelf = new[] { Offer(x, "C46"), Offer(x, "C10"), Offer(x, "C13", "mult2"), Offer(x, "C12") };
                loot = Loot(x, "L1", 1, "C46", "C10", "C13", "C12", "C14", "C02");
            });
            var start = s.State; var held = start.controllers.Select(c => c.instanceId).ToArray();
            Func<DuplicateCardView, string> text = v => v.definitionId + ":" + v.ownedOneStar + (v.ownsDiamond ? "+D" : "") + (v.wouldMerge ? "!" : "") + (v.mergePreview != null ? "p" : "");
            Assert.That(s.DuplicateCardViews().Select(v => v.offerId), Is.EqualTo(shelf.Concat(loot)), "every card on offer, the shelf first");
            Assert.That(s.DuplicateCardViews().Select(text), Is.EqualTo(new[] { "C46:0", "C10:1", "C13:2!p", "C12:0+D", "C46:0", "C10:1", "C13:2!p", "C12:0+D", "C14:2+D!p", "C02:1" }));
            Assert.That(s.DuplicateCardViewsIn(start).Select(text), Is.EqualTo(s.DuplicateCardViews().Select(text)));
            Assert.That(s.DuplicateCardViewOf(loot[5]).wouldMerge, Is.False, "a unique card never merges (8-c)");
            Assert.That(s.DuplicateCardViewOf(start.shop.offers.First(o => o.category != "controller").offerId), Is.Null, "only cards have the reminder");
            // 8-d for the shelf C13: the first copy stays where it is, base and score stay, the second base pays 1.
            var preview = s.DuplicateCardViewOf(shelf[2]).mergePreview;
            Assert.That(preview.keptInstanceId, Is.EqualTo(held[1])); Assert.That(preview.keptIndex, Is.EqualTo(1)); Assert.That(preview.removedInstanceIds, Is.EqualTo(new[] { held[2], Instance(start, shelf[2]) }));
            Assert.That(preview.enchantmentIds, Is.EqualTo(new[] { "base10", "mult2" })); Assert.That(preview.cashOut.Single().fromInstanceId, Is.EqualTo(held[2])); Assert.That(preview.cashOutGold, Is.EqualTo(1));
            Assert.That(preview.hasReading, Is.False); Assert.That(preview.controllerCountAfter, Is.EqualTo(7));
            // 8-d for the loot C14 (a growth card that starts at 4.0): the grown 0.6 of the second copy, read as 4 x 4.6.
            var growth = s.DuplicateCardViewOf(loot[4]).mergePreview; Assert.That(cfg.Controller("C14").parameters.growthStart, Is.EqualTo(400));
            Assert.That(growth.keptInstanceId, Is.EqualTo(held[5])); Assert.That(growth.keptIndex, Is.EqualTo(5)); Assert.That(growth.growth, Is.EqualTo(60)); Assert.That(growth.growthFrom, Is.EqualTo(held[6])); Assert.That(growth.growthCatchup, Is.EqualTo(0)); Assert.That(growth.growthCatchupFrom, Is.EqualTo(held[5]));
            Assert.That(growth.hasReading, Is.True); Assert.That(growth.diamondReading, Is.EqualTo(1840)); Assert.That(growth.enchantmentIds, Is.EqualTo(new[] { "slotless" })); Assert.That(growth.cashOutGold, Is.EqualTo(2));
            // The reminder changes nothing: no price, no state (8-e).
            Assert.That(GameSession.StateHash(s.State), Is.EqualTo(GameSession.StateHash(start))); Assert.That(start.shop.offers.Where(o => shelf.Contains(o.offerId)).Select(o => s.GetOfferPrice(o)), Is.EqualTo(new[] { 5, 3, 2 + 5, 4 }));
            // Claiming the loot C10: the shelf C10 now completes a merge.
            Do(s, CommandKind.Buy, c => c.offerId = loot[1]); Assert.That(text(s.DuplicateCardViewOf(shelf[1])), Is.EqualTo("C10:2!p")); Assert.That(s.DuplicateCardViewOf(shelf[1]).mergePreview.keptInstanceId, Is.EqualTo(held[0]));
            // Selling one copy again: one copy, no merge.
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Last().instanceId); Assert.That(text(s.DuplicateCardViewOf(shelf[1])), Is.EqualTo("C10:1"));
            // Buying the shelf C13 does what its preview said; afterwards a diamond C13 is held and no copy.
            long gold = s.State.gold; var result = Do(s, CommandKind.Buy, c => c.offerId = shelf[2]); var after = s.State;
            Assert.That(after.controllers[preview.keptIndex].instanceId, Is.EqualTo(preview.keptInstanceId)); Assert.That(after.controllers[preview.keptIndex].Enchantments(), Is.EqualTo(preview.enchantmentIds));
            Assert.That(after.controllers.Count, Is.EqualTo(preview.controllerCountAfter)); Assert.That(after.gold, Is.EqualTo(gold - 7 + preview.cashOutGold));
            Assert.That(Effects(result, "ControllersMerged").Single().detail, Is.EqualTo(preview.keptInstanceId + ":" + string.Join(":", preview.removedInstanceIds)));
            Assert.That(text(s.DuplicateCardViewOf(shelf[2])), Is.EqualTo("C13:0+D"), "the bought offer itself reads the new holdings"); Assert.That(text(s.DuplicateCardViewOf(loot[2])), Is.EqualTo("C13:0+D"));
            Assert.That(s.DuplicateCardViews().Select(v => v.offerId), Has.No.Member(shelf[2]), "a sold offer is no longer listed");
            // Buying the shelf C12 next to its diamond: one copy and the diamond.
            Do(s, CommandKind.Buy, c => c.offerId = shelf[3]); Assert.That(text(s.DuplicateCardViewOf(loot[3])), Is.EqualTo("C12:1+D")); AssertReloads(s);
            // Outside a shop there is nothing to mark.
            Do(s, CommandKind.LeaveShop); Assert.That(s.DuplicateCardViews(), Is.Empty); Assert.That(s.DuplicateCardViewOf(shelf[0]), Is.Null);
        }
    }
}
