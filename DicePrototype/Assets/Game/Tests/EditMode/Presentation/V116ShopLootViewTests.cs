using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.6 work package W7b (docs/specs/v116/briefs/W7B_SHOP_LOOT.md; acceptance W7B-2, the EditMode half of W7B-3 to
    /// W7B-5, and W7B-6): what the shop and the loot say (ShopLootView116) is read from the session of a formal run - the
    /// duplicate-card reminder from DuplicateCardView, the merge preview from MergePreview and checked against the merge the
    /// purchase then makes, the receipts from the effects, and the displays that were written for one star only from
    /// GetControllerSaleBonus, the C52 sources, ControllerRules.TemporaryDiceCap, UnlockView and StageEntryView. Every case
    /// runs the session's command and compares. Pure logic; runs in the .NET presentation host as well.
    /// </summary>
    public sealed class V116ShopLootViewTests
    {
        private GameConfig cfg;
        private int commands;
        [SetUp] public void Setup()
        {
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate();
            commands = 0;
        }

        // ---------------------------------------------------------------- a formal run, edited the session tests' way
        private CommandResult Try(GameSession s, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var c = new SessionCommand { commandId = "w7b-" + (++commands), expectedActionSequence = s.State == null ? 0 : s.State.actionSequence, kind = kind };
            configure?.Invoke(c); return s.Execute(c);
        }
        private CommandResult Do(GameSession s, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var r = Try(s, kind, configure); Assert.That(r.accepted, Is.True, kind + ": " + r.error); return r;
        }
        /// <summary>A new session over an edited copy of the state; the constructor validates it as a save.</summary>
        private GameSession Edit(GameSession s, Action<RunState> edit) { var x = s.State; long gold = x.gold; edit(x); Assert.That(x.isDebug, Is.False); if (x.gold != gold) x.processedReceipts.Last().goldAfter = x.gold; /* T-101: the last receipt leaves the gold the run holds */ return new GameSession(cfg, new MemorySaveStore(), x); }
        /// <summary>The stage in progress reaches its target by an edit, then it is ended (the receipt of EndStage).</summary>
        private CommandResult Clear(ref GameSession s)
        {
            s = Edit(s, x =>
            {
                x.stage.score = x.stage.target; x.stage.qualified = true;
                if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score;
                if (x.submissionOrdinalGlobal == 0) x.submissionOrdinalGlobal = 1;
            });
            return Do(s, CommandKind.EndStage);
        }
        /// <summary>A formal (not debug) run of the standard set in the shop after stage <paramref name="stages"/> (1 or 2).</summary>
        private GameSession FormalShop(int stages = 1, uint seed = 11602)
        {
            var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => c.seed = seed);
            for (int i = 0; i < stages; i++)
            {
                if (i > 0) Do(s, CommandKind.LeaveShop);
                Do(s, CommandKind.StartStage); Clear(ref s); Do(s, CommandKind.Continue);
            }
            Assert.That((s.State.phase, s.State.isDebug), Is.EqualTo(("Shop", false)));
            return s;
        }
        /// <summary>The cards held: "C46" one star, "C46*" a diamond, "C46:slotless" with an enchantment; the slots follow.</summary>
        private void Hold(RunState x, params string[] cards)
        {
            x.controllers.Clear();
            foreach (string card in cards)
            {
                string id = card.Split(':')[0].TrimEnd('*'); int serial = x.nextItemSerial++;
                var c = new ControllerInstance { definitionId = id, enchantmentId = card.Contains(":") ? card.Split(':')[1] : "none", acquiredSerial = serial, instanceId = "ITEM_" + serial.ToString("D5"), star = card.Split(':')[0].EndsWith("*", StringComparison.Ordinal) ? 2 : 1 };
                if (id == "C45") c.state.activeColor = "red";
                x.controllers.Add(c);
            }
            int used = ControllerRules.OrdinaryUsed(x.controllers, cfg);
            x.controllerSlotPurchases = Math.Max(0, used - cfg.initialControllerSlots); x.controllerSlots = cfg.initialControllerSlots + x.controllerSlotPurchases;
        }
        /// <summary>The shelf's cards ("C46" or "C46:base10"), in place of the shop's own; the shelf grows to hold them.</summary>
        private string[] Shelf(RunState x, params string[] cards)
        {
            x.shop.offers.RemoveAll(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId));
            x.controllerOfferPurchases = Math.Max(x.controllerOfferPurchases, cards.Length - cfg.shop.initialControllerOffers);
            var ids = new List<string>();
            foreach (string card in cards)
            {
                string id = card.Split(':')[0]; int serial = x.nextItemSerial++;
                var offer = new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/controller/" + x.shop.controllerGeneration, category = "controller", contentId = id, basePrice = cfg.Controller(id).buyPrice,
                    controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = card.Contains(":") ? card.Split(':')[1] : "none" } };
                x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            return ids.ToArray();
        }
        /// <summary>A boss-loot group of this kind with these free cards and its cash-out; returns the card offers.</summary>
        private string[] Loot(RunState x, string kind, params string[] cards)
        {
            x.shop.groups.RemoveAll(g => g.groupId == "LOOT"); x.shop.offers.RemoveAll(o => o.groupId == "LOOT");
            x.shop.groups.Add(new ShopGroup { groupId = "LOOT", kind = kind, picks = 1 }); var ids = new List<string>();
            Func<string, string, ShopOffer> make = (category, content) => new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = category, contentId = content, groupId = "LOOT" };
            foreach (string card in cards)
            {
                string id = card.Split(':')[0]; var offer = make("controller", id); int serial = x.nextItemSerial++; offer.basePrice = cfg.Controller(id).buyPrice;
                offer.controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = card.Contains(":") ? card.Split(':')[1] : "none" };
                x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            var cash = make("gold", "GOLD"); cash.basePrice = cfg.lootGoldValue; x.shop.offers.Add(cash); return ids.ToArray();
        }
        /// <summary>A diamond-upgrade group: one candidate for every live one-star card in row order (RULES_DELTA 4-d).</summary>
        private string[] DiamondLoot(RunState x)
        {
            x.shop.groups.RemoveAll(g => g.groupId == "LOOT"); x.shop.offers.RemoveAll(o => o.groupId == "LOOT");
            x.shop.groups.Add(new ShopGroup { groupId = "LOOT", kind = GameConfig.DiamondLootKindId, picks = 1 }); var ids = new List<string>();
            foreach (var c in x.controllers.Where(c => c.alive && c.star == 1))
            {
                var offer = new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = GameSession.DiamondUpgradeCategory, contentId = c.definitionId, groupId = "LOOT", basePrice = cfg.Controller(c.definitionId).buyPrice, targetInstanceId = c.instanceId };
                x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            x.shop.offers.Add(new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = "gold", contentId = "GOLD", groupId = "LOOT", basePrice = cfg.lootGoldValue });
            return ids.ToArray();
        }
        private static DuplicateCardView View(GameSession s, string offerId) => s.DuplicateCardViews().SingleOrDefault(v => v.offerId == offerId);
        private static string Plain(string id) => id; // enchantment and card names are not this test's business: the ids stand in

        // ---------------------------------------------------------------- W7B-2 (U05): the four cases on the shelf and in the loot
        /// <summary>
        /// W7B-2: the four cases - no copy, one one-star copy, two (a merge), only a diamond - and a diamond beside one copy, on
        /// the shelf and in the loot: the case, the tag and the four fields come from the session's DuplicateCardView, and the
        /// tag is the table's (DEV_PLAN 4.5: "已有 1 张", "购买即合成钻石" / "选择即合成钻石", "已有钻石", nothing).
        /// </summary>
        [Test] public void W7B_2_TheFourCasesOnTheShelfAndInTheLootAreTheSessionsView()
        {
            foreach (string id in new[] { "C56", "C10", "C46", "C13", "C08", "C20", "C12", "C06", "C57" }) Assert.That(ControllerRules.IsUniqueController(id, cfg), Is.False, id);
            string[] shelf = null, loot = null;
            var s = Edit(FormalShop(), x =>
            {
                Hold(x, "C46", "C46:slotless", "C10", "C13*", "C08*", "C08", "C20", "C20:slotless", "C12:slotless");
                shelf = Shelf(x, "C56", "C10", "C46", "C13", "C08"); loot = Loot(x, "L2", "C57", "C12", "C20", "C06"); x.gold = 200;
            });
            var expected = new (string offer, ReminderLevel116 level, string tag, int one, bool diamond)[]
            {
                (shelf[0], ReminderLevel116.None, null, 0, false),
                (shelf[1], ReminderLevel116.Held, "已有 1 张", 1, false),
                (shelf[2], ReminderLevel116.Merge, "购买即合成钻石", 2, false),
                (shelf[3], ReminderLevel116.DiamondOnly, "已有钻石", 0, true),
                (shelf[4], ReminderLevel116.Held, "已有 1 张", 1, true),
                (loot[0], ReminderLevel116.None, null, 0, false),
                (loot[1], ReminderLevel116.Held, "已有 1 张", 1, false),
                (loot[2], ReminderLevel116.Merge, "选择即合成钻石", 2, false),
                (loot[3], ReminderLevel116.None, null, 0, false),
            };
            var offers = s.State.shop.offers;
            foreach (var e in expected)
            {
                var view = View(s, e.offer); var offer = offers.Single(o => o.offerId == e.offer); string label = offer.contentId + (offer.groupId == "LOOT" ? " (loot)" : " (shelf)");
                Assert.That(view, Is.Not.Null, label); Assert.That(s.DuplicateCardViewOf(e.offer).ownedOneStar, Is.EqualTo(view.ownedOneStar), label);
                Assert.That((view.ownedOneStar, view.ownsDiamond, view.wouldMerge), Is.EqualTo((e.one, e.diamond, e.level == ReminderLevel116.Merge)), label);
                Assert.That(ShopLootView116.Level(view), Is.EqualTo(e.level), label);
                Assert.That(ShopLootView116.Tag(view, offer.groupId == "LOOT"), Is.EqualTo(e.tag), label);
                Assert.That(view.mergePreview == null, Is.EqualTo(!view.wouldMerge), label);
            }
            Assert.That(ShopLootView116.Tag(null, false), Is.Null); Assert.That(ShopLootView116.Level(null), Is.EqualTo(ReminderLevel116.None));
        }

        /// <summary>
        /// W7B-2: after a claim, a purchase and a sale the other cards of the shop follow at once: the loot's C46 taken, the
        /// shelf's C46 says "购买即合成钻石"; bought, it merges and the shop has no C46 left on offer; the C10 on the shelf goes
        /// from "已有 1 张" to nothing when the held C10 is sold.
        /// </summary>
        [Test] public void W7B_2_AClaimAPurchaseAndASaleChangeTheOtherCardsAtOnce()
        {
            string[] shelf = null, loot = null;
            var s = Edit(FormalShop(), x => { Hold(x, "C46", "C10"); shelf = Shelf(x, "C46", "C10"); loot = Loot(x, "L2", "C46", "C57"); x.gold = 200; });
            Assert.That(ShopLootView116.Tag(View(s, shelf[0]), false), Is.EqualTo("已有 1 张")); Assert.That(ShopLootView116.Tag(View(s, loot[0]), true), Is.EqualTo("已有 1 张"));
            Do(s, CommandKind.Buy, c => c.offerId = loot[0]);
            Assert.That(ShopLootView116.Level(View(s, shelf[0])), Is.EqualTo(ReminderLevel116.Merge), "the claim makes the shelf's copy the third");
            Assert.That(ShopLootView116.Tag(View(s, shelf[0]), false), Is.EqualTo("购买即合成钻石"));
            Assert.That(View(s, loot[0]), Is.Null, "a taken card is no longer on offer");
            var bought = Do(s, CommandKind.Buy, c => c.offerId = shelf[0]);
            Assert.That(bought.receipt.effects.Count(e => e.kind == "ControllersMerged"), Is.EqualTo(1));
            Assert.That(s.State.controllers.Count(c => c.definitionId == "C46"), Is.EqualTo(1)); Assert.That(s.State.controllers.Single(c => c.definitionId == "C46").star, Is.EqualTo(2));
            Assert.That(s.DuplicateCardViews().Any(v => v.definitionId == "C46"), Is.False);
            Assert.That(ShopLootView116.Tag(View(s, shelf[1]), false), Is.EqualTo("已有 1 张"));
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.controllers.Single(x => x.definitionId == "C10").instanceId);
            Assert.That(ShopLootView116.Level(View(s, shelf[1])), Is.EqualTo(ReminderLevel116.None), "sold: the shelf's C10 has no reminder");
        }

        // ---------------------------------------------------------------- W7B-4 (U02): the preview is the merge
        /// <summary>
        /// W7B-4: the merge preview of a third 深蓝 (a growth card; the two held copies have grown, one carries 基础分, one
        /// 加成, the offer 基础分 again): the diamond's effect is the catalog's, the enchantments left and the gold of the
        /// repeat, the growth reading, the cards and slots after - each equal to what buying it then does. The receipt names
        /// the three copies, the enchantments kept and the one turned into gold. With the slots full and with ten cards the
        /// merging card can be bought while another card cannot (W7B-3).
        /// </summary>
        [Test] public void W7B_4_ThePreviewIsWhatTheMergeGivesAndTheReceiptSaysIt()
        {
            string[] shelf = null;
            var s = Edit(FormalShop(), x =>
            {
                Hold(x, "C56:base10", "C10", "C56:mult2", "C13");
                x.controllers[0].state.growth = 4; x.controllers[2].state.growth = 9; x.controllers[2].state.growthCatchup = 0;
                shelf = Shelf(x, "C56:base10", "C57"); x.gold = 200;
            });
            var before = s.State; var view = View(s, shelf[0]); Assert.That(view.wouldMerge, Is.True);
            string effect = JsonUtility.FromJson<CardFaceView116.Catalog>(File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/CardText114.json"))).cards.Single(c => c.id == "C56").diamond.effect;
            var lines = ShopLootView116.Preview(cfg, before.controllers, view, effect, Plain, false);
            Assert.That(lines.heading, Is.EqualTo("购买即合成钻石")); Assert.That(lines.effect, Is.EqualTo("合成后：" + effect));
            Assert.That(lines.enchantments, Is.EqualTo("钻石卡上的附魔：base10、mult2"));
            long cash = view.mergePreview.cashOutGold; Assert.That(cash, Is.EqualTo(ControllerRules.EnchantPrice("base10", cfg) / cfg.controllerSellDivisor));
            Assert.That(lines.cashOut, Is.EqualTo("重复的附魔折成 " + cash + " 金币（base10）"));
            Assert.That(lines.count, Is.EqualTo("买下后：共 4 → 3 张，空出 1 个栏位"));
            Assert.That(ShopLootView116.Preview(cfg, before.controllers, view, effect, Plain, true).count, Does.StartWith("选择后："));
            long price = s.GetOfferPrice(before.shop.offers.Single(o => o.offerId == shelf[0]));
            var result = Do(s, CommandKind.Buy, c => c.offerId = shelf[0]); var after = s.State; var diamond = after.controllers.Single(c => c.definitionId == "C56");
            Assert.That(diamond.star, Is.EqualTo(2)); Assert.That(diamond.Enchantments(), Is.EqualTo(view.mergePreview.enchantmentIds));
            Assert.That(after.gold, Is.EqualTo(before.gold - price + cash), "the gold of the repeat");
            Assert.That(lines.growth, Is.EqualTo("成长值取三张中最高的一份，钻石读数 " + CardFaceView116.GrowthReading(cfg, "C56", 2, diamond.state, false)));
            Assert.That(ControllerRules.TryGrowthReading(cfg, "C56", 2, diamond.state, false, out long reading), Is.True); Assert.That(reading, Is.EqualTo(view.mergePreview.diamondReading));
            Assert.That((lines.cardsAfter, lines.slotsAfter), Is.EqualTo((after.controllers.Count, ControllerRules.OrdinaryUsed(after.controllers, cfg))));
            Assert.That(ShopLootView116.MergeReceipt(cfg, result.receipt.effects, Plain, Plain), Is.EqualTo("三张 C56 合成钻石 C56 · 留下的附魔：base10、mult2 · 折现的附魔：base10（+" + cash + " 金币）"));
            Assert.That(ShopLootView116.MergeReceipt(cfg, after.lastEffects, Plain, Plain), Is.EqualTo(ShopLootView116.MergeReceipt(cfg, result.receipt.effects, Plain, Plain)));

            // W7B-3: seven slots full; the merging card is bought, the other is refused for room.
            const string RowFull = "普通卡牌栏位或总张数已满，可先出售卡牌。";
            var full = Edit(FormalShop(), x => { Hold(x, "C46", "C46", "C10", "C13", "C08", "C06", "C12"); shelf = Shelf(x, "C46", "C57"); x.gold = 200; });
            Assert.That(full.State.controllerSlots, Is.EqualTo(7)); Assert.That(ControllerRules.OrdinaryUsed(full.State.controllers, cfg), Is.EqualTo(7));
            Assert.That(full.PurchaseError(shelf[0]), Is.Null); Assert.That(full.PurchaseError(shelf[1]), Is.EqualTo(RowFull));
            var fullLines = ShopLootView116.Preview(cfg, full.State.controllers, View(full, shelf[0]), effect, Plain, false);
            Assert.That(fullLines.count, Is.EqualTo("买下后：共 7 → 6 张，空出 1 个栏位"));
            Do(full, CommandKind.Buy, c => c.offerId = shelf[0]);
            Assert.That((full.State.controllers.Count, ControllerRules.OrdinaryUsed(full.State.controllers, cfg)), Is.EqualTo((6, 6)));
            Assert.That(full.PurchaseError(shelf[1]), Is.Null, "the slot the merge freed takes the other card");
            // Ten cards (three of them slotless): the same.
            var ten = Edit(FormalShop(), x => { Hold(x, "C46", "C46", "C10", "C13", "C08", "C06", "C12", "C20:slotless", "C21:slotless", "C57:slotless"); shelf = Shelf(x, "C46", "C56"); x.gold = 200; });
            Assert.That(ten.State.controllers.Count, Is.EqualTo(cfg.maxControllerInstances));
            Assert.That(ten.PurchaseError(shelf[0]), Is.Null); Assert.That(ten.PurchaseError(shelf[1]), Is.EqualTo(RowFull));
            Assert.That(ShopLootView116.Preview(cfg, ten.State.controllers, View(ten, shelf[0]), effect, Plain, false).count, Is.EqualTo("买下后：共 10 → 9 张，空出 1 个栏位"));
            Do(ten, CommandKind.Buy, c => c.offerId = shelf[0]); Assert.That(ten.State.controllers.Count, Is.EqualTo(9));
            // Two slotless copies: the merge frees no slot, and the preview says so.
            var slotless = Edit(FormalShop(), x => { Hold(x, "C46:slotless", "C46:slotless", "C10"); shelf = Shelf(x, "C46"); x.gold = 200; });
            var same = ShopLootView116.Preview(cfg, slotless.State.controllers, View(slotless, shelf[0]), effect, Plain, false);
            Do(slotless, CommandKind.Buy, c => c.offerId = shelf[0]);
            Assert.That(same.count, Is.EqualTo("买下后：共 3 → 2 张，栏位不变")); Assert.That(same.slotsAfter, Is.EqualTo(ControllerRules.OrdinaryUsed(slotless.State.controllers, cfg)));
        }

        /// <summary>The purchase text's held line follows the session's view (the V1.1 words for one-star copies only).</summary>
        [Test] public void W7B_3_TheHeldLineIsTheSessionsCount()
        {
            Assert.That(ShopLootView116.HeldLine(new DuplicateCardView { ownedOneStar = 1 }, false), Is.EqualTo("已有 1 张同名卡牌；买下后共 2 张，每张各自生效。"));
            Assert.That(ShopLootView116.HeldLine(new DuplicateCardView { ownedOneStar = 1, ownsDiamond = true }, false), Is.EqualTo("已有同名钻石卡和 1 张一星卡；买下后每张各自生效。"));
            Assert.That(ShopLootView116.HeldLine(new DuplicateCardView { ownsDiamond = true }, true), Is.EqualTo("已有同名钻石卡；领取的一星卡与它各自生效。"));
            Assert.That(ShopLootView116.HeldLine(new DuplicateCardView { ownedOneStar = 2, wouldMerge = true }, false), Is.EqualTo("已有 2 张同名一星卡；买下后三张自动合成一张钻石卡。"));
            Assert.That(ShopLootView116.HeldLine(new DuplicateCardView(), false), Is.Null);
            Assert.That(ShopLootView116.CountLine(false, 10, 9, 1), Is.EqualTo("买下后：共 10 → 9 张，空出 1 个栏位"));
        }

        // ---------------------------------------------------------------- W7B-5 (R05): the diamond upgrade
        /// <summary>
        /// W7B-5: the diamond upgrade's candidates are every held one-star card, the unique one too; claiming one makes it a
        /// diamond where it stands and the receipt says "<名> 升为钻石". Holding only diamonds leaves no candidate (the picker
        /// then says why only the cash-out is left).
        /// </summary>
        [Test] public void W7B_5_EveryOneStarCardIsACandidateAndTheClaimIsTheReceipt()
        {
            string[] candidates = null;
            var s = Edit(FormalShop(), x => { Hold(x, "C46", "C54", "C13*", "C10"); candidates = DiamondLoot(x); });
            var offers = s.State.shop.offers.Where(o => o.category == GameSession.DiamondUpgradeCategory).ToArray();
            Assert.That(offers.Select(o => o.contentId), Is.EqualTo(new[] { "C46", "C54", "C10" }), "the one-star cards in row order, the unique 连庄 included");
            Assert.That(ControllerRules.IsUniqueController("C54", cfg), Is.True);
            Assert.That(s.PurchaseError(candidates[1]), Is.Null);
            var claim = Do(s, CommandKind.Buy, c => c.offerId = candidates[1]);
            Assert.That(s.State.controllers[1].star, Is.EqualTo(2)); Assert.That(s.State.controllers[1].definitionId, Is.EqualTo("C54"));
            Assert.That(ShopLootView116.UpgradeReceipt(claim.receipt.effects, Plain), Is.EqualTo("C54 升为钻石"));
            Assert.That(ShopLootView116.MergeReceipt(cfg, claim.receipt.effects, Plain, Plain), Is.Null);
            var none = Edit(FormalShop(), x => { Hold(x, "C46*", "C13*"); DiamondLoot(x); });
            Assert.That(none.State.shop.offers.Count(o => o.category == GameSession.DiamondUpgradeCategory), Is.Zero);
            Assert.That(ShopLootView116.NoCandidate, Is.EqualTo("没有一星卡可以升级（钻石卡不能再升级），只能折现。"));
            Assert.That((ShopLootView116.BeforeHeading, ShopLootView116.AfterHeading), Is.EqualTo(("升级前 · 一星", "升级后 · 钻石")));
        }

        // ---------------------------------------------------------------- W7B-6: the displays that were one-star only
        /// <summary>W7B-6 (1): a diamond 回收大王 pays 3 gold on top of a sale; the words and the button add it, and the sale pays it.
        /// The receipt's RecycleBonus has its words.</summary>
        [Test] public void W7B_6_TheSaleOfACardAddsADiamondRecyclersGold()
        {
            var s = Edit(FormalShop(), x => Hold(x, "C140*", "C46"));
            string card = s.State.controllers[1].instanceId; long price = s.GetControllerSalePrice(card), bonus = s.GetControllerSaleBonus(card);
            Assert.That(bonus, Is.EqualTo(cfg.Controller("C140").ParametersFor(2).goldPerSale));
            Assert.That(ShopLootView116.SaleBonusNote(bonus, "回收大王"), Is.EqualTo("，另得 3 金币（钻石回收大王）"));
            Assert.That(ShopLootView116.SellButton(price, bonus), Is.EqualTo("卖出 +" + (price + 3) + " 金币"));
            Assert.That(ShopLootView116.SaleBonusNote(0, "回收大王"), Is.Empty); Assert.That(ShopLootView116.SellButton(price, 0), Is.EqualTo("卖出 +" + price + " 金币"));
            long gold = s.State.gold; var sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = card);
            Assert.That(s.State.gold, Is.EqualTo(gold + price + bonus), "the button's amount is what the sale pays");
            var e = sold.receipt.effects.Single(x => x.kind == GameSession.RecycleBonusEffect);
            Assert.That(ShopLootView116.EffectWords(e, id => cfg.Controller(id).displayName), Is.EqualTo("钻石回收大王：卖卡另得 3 金币"));
        }

        /// <summary>W7B-6 (2): 成长基金's settlement line: one star +3, a diamond +12, a mimic at the star it reads - each the change
        /// of that card's fund in the receipt.</summary>
        [Test] public void W7B_6_TheFundsSettlementLineIsItsOwnStep()
        {
            var s = Edit(FormalShop(), x => Hold(x, "C52*", "C52", "C41", "C52*"));
            var before = s.State.controllers.ToDictionary(c => c.instanceId, c => c.state.fundAccrual);
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); var result = Clear(ref s); var after = s.State;
            var sources = ControllerRules.ResolveSources(after.controllers.ToArray(), after.stage.mimicBindings, null, after.trait);
            var funds = result.receipt.effects.Where(e => e.kind == "FundAccrued").ToArray(); Assert.That(funds.Length, Is.EqualTo(4));
            foreach (var e in funds) Assert.That(ShopLootView116.FundStep(cfg, sources, e.detail), Is.EqualTo(e.newValue - before[e.detail]), e.detail);
            Assert.That(funds.Select(e => ShopLootView116.FundStep(cfg, sources, e.detail)), Is.EqualTo(new long[] { 12, 3, 3, 12 }));
        }

        /// <summary>W7B-6 (3): the temporary-die item with a diamond 雇佣兵 and three temporary dice can still be used (cap 4), as the
        /// session agrees; with four it cannot, in the session's words; a one-star 雇佣兵 keeps the cap of three.</summary>
        [Test] public void W7B_6_TheTemporaryDieItemFollowsTheDiamondMercenarysCap()
        {
            var s = Edit(FormalShop(), x => { Hold(x, "C136*"); x.inventory.Add(new OwnedItem { contentId = "I02", instanceId = "ITEM_" + (x.nextItemSerial++).ToString("D5"), usesRemaining = 1 }); x.consumableSlots = Math.Max(x.consumableSlots, 1); });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
            Assert.That(s.State.dice.Count(d => d.lifetime == "stage_temporary"), Is.EqualTo(4));
            string full = ShopLootView116.TemporaryDiceFull(cfg, s.State);
            Assert.That(full, Is.EqualTo("骰子已到上限（临时骰最多 4 颗，总数最多 10 颗）。"));
            Assert.That(Try(s, CommandKind.UseItem, c => c.itemInstanceId = s.State.inventory[0].instanceId).error, Is.EqualTo(full));
            // One temporary die fewer: room under the diamond's cap (the old display said "最多 3 颗").
            var three = Edit(s, x => { var die = x.dice.Last(d => d.lifetime == "stage_temporary"); x.dice.Remove(die); x.hand.currentResults.RemoveAll(r => r.dieId == die.dieId); });
            Assert.That(three.State.dice.Count(d => d.lifetime == "stage_temporary"), Is.EqualTo(3));
            Assert.That(ShopLootView116.TemporaryDiceFull(cfg, three.State), Is.Null);
            Do(three, CommandKind.UseItem, c => c.itemInstanceId = three.State.inventory[0].instanceId);
            // A one-star 雇佣兵: one die, room for two more under the cap of three.
            var one = Edit(FormalShop(), x => Hold(x, "C136")); Do(one, CommandKind.LeaveShop); Do(one, CommandKind.StartStage);
            Assert.That(ShopLootView116.TemporaryDiceFull(cfg, one.State), Is.Null);
            var capped = one.State; capped.dice.Add(Temporary(capped)); capped.dice.Add(Temporary(capped));
            Assert.That(ShopLootView116.TemporaryDiceFull(cfg, capped), Is.EqualTo("骰子已到上限（临时骰最多 3 颗，总数最多 10 颗）。"));
        }
        private DieInstance Temporary(RunState x)
        {
            var d = DiceFactory.CreateStandard(cfg, x.nextDieSerial++); d.lifetime = "stage_temporary"; d.createdStageId = x.stage.stageId; return d;
        }

        /// <summary>W7B-6 (4): 回心转意 - one free unlock a hand (the V1.1.1 words), two as a diamond: its state line, the receipt of
        /// each unlock (UnlockView.freeUnlocksLeft after it) and the key ring's note.</summary>
        [Test] public void W7B_6_ChangeOfHeartSaysItsFreeUnlocksLeft()
        {
            foreach (var row in new[] { new { card = "C154*", per = 2 }, new { card = "C154", per = 1 } })
            {
                var s = Edit(FormalShop(), x => Hold(x, row.card)); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll);
                var dice = s.State.hand.currentResults.Where(r => r.hasRolled).Select(r => r.dieId).Take(3).ToArray();
                foreach (string id in dice) Assert.That(s.TogglePending(id), Is.True); Do(s, CommandKind.ConfirmLocks);
                var quote = s.UnlockQuote(); Assert.That((quote.freeUnlocksPerHand, quote.freeUnlocksLeft), Is.EqualTo((row.per, row.per)), row.card);
                Assert.That(ShopLootView116.FreeUnlockState(quote, s.State.hand.unlockCardUsed), Is.EqualTo(row.per > 1 ? "本手免费撤回剩 2 次" : "本手免费撤回可用"), row.card);
                Assert.That(ShopLootView116.KeyRingFreeNote(cfg, "回心转意", quote.freeUnlocksPerHand), Is.EqualTo("持有回心转意时先用它每手 " + row.per + " 次的免费撤回。"));
                for (int i = 0; i < row.per; i++)
                {
                    Do(s, CommandKind.UnlockDie, c => c.targetDieId = dice[i]);
                    var after = s.UnlockQuote(); int left = row.per - 1 - i; Assert.That(after.freeUnlocksLeft, Is.EqualTo(left), row.card);
                    Assert.That(ShopLootView116.FreeUnlockUsed(after.freeUnlocksLeft), Is.EqualTo(left > 0 ? "本手的免费撤回还剩 1 次" : "本手的免费次数已用"), row.card);
                    Assert.That(ShopLootView116.FreeUnlockState(after, s.State.hand.unlockCardUsed), Is.EqualTo(left > 0 ? "本手免费撤回剩 1 次" : "本手免费撤回已用"), row.card);
                }
            }
            Assert.That(ShopLootView116.KeyRingFreeNote(cfg, "回心转意", 0), Is.EqualTo("持有回心转意时先用它的免费撤回（每手 1 次，钻石 2 次）。"));
        }

        /// <summary>W7B-6 (5): the scapegoat before a boss stage: a one-star one destroys itself (the V1.0 words), a diamond lifts the
        /// modifier and keeps three uses (StageEntryView.scapegoatUsesLeft); the stage's ScapegoatKept effect has its words.</summary>
        [Test] public void W7B_6_TheScapegoatsPreviewSaysTheUsesLeft()
        {
            foreach (var row in new[] { new { card = "C131*", left = 3 }, new { card = "C131", left = 0 } })
            {
                var s = Edit(FormalShop(2), x => Hold(x, row.card)); Do(s, CommandKind.LeaveShop);
                var entry = s.EntryView(); Assert.That(entry.scapegoat, Is.True, row.card); Assert.That(entry.scapegoatUsesLeft, Is.EqualTo(row.left), row.card);
                Assert.That(ShopLootView116.ScapegoatNote(entry.scapegoatUsesLeft, false), Is.EqualTo(row.left > 0 ? "替罪羊会在本关开始时解除首领减益，之后还能再用 3 次。" : "替罪羊会在本关开始时自毁，解除首领减益。"), row.card);
                Assert.That(ShopLootView116.ScapegoatNote(entry.scapegoatUsesLeft, true), Is.EqualTo(row.left > 0 ? "替罪羊会在本关开始时解除这个减益，之后还能再用 3 次" : "替罪羊会在本关开始时解除这个减益"), row.card);
                var started = Do(s, CommandKind.StartStage);
                var kept = started.receipt.effects.Where(e => e.kind == GameSession.ScapegoatKeptEffect).ToArray();
                Assert.That(kept.Length, Is.EqualTo(row.left > 0 ? 1 : 0), row.card);
                if (kept.Length > 0) Assert.That(ShopLootView116.EffectWords(kept[0], id => cfg.Controller(id).displayName), Is.EqualTo("钻石替罪羊：解除首领减益，还能再用 3 次"));
            }
            Assert.That(ShopLootView116.EffectWords(new EffectRecord { kind = "Sold" }, id => id), Is.Null);
        }
    }
}
