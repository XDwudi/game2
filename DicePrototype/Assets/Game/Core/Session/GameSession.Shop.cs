using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCraft.Core
{
    public sealed partial class GameSession
    {
        public const string UpgradeTargetRejected = "强化目标无效或已具备相同属性。";
        public const string UnknownDieUpgrade = "未知骰子强化。";
        public const string SelfStudyLimitReached = "本店自选研习机会已使用。";
        public const string NewDieUnavailable = "永久骰数量已满或候选无效。";
        // v1.1.3 (RULES_DELTA 4)
        public const string NewDieNeedsReplacement = "永久骰已满 8 颗，请选一颗要替换的骰子。";
        public const string ServiceUnavailable = "此服务已达上限或没有合法目标。";
        // v1.1.1
        public const string SelfDieUpgradeLimitReached = "本店自选改造机会已用完。";
        public const string UpgradeFaceCountRejected = "请选同一颗骰子的 1 或 2 个不同的面。";
        public const string UpgradeSingleFaceOnly = "这种改造一次只能选 1 个面。";
        public const string UpgradeTakesWholeDie = "这种改造作用于整颗骰子，不选面。";
        public const string UpgradeFacesInconsistent = "骰面目标前后不一致。";
        public const string UniqueControllerOwned = "已持有同名的乘法卡，卖掉原卡后才能再取得。";
        /// <summary>Section 9.1: in these first shop cycles the low-price guarantee card carries no enchantment and draws no ticket.</summary>
        private const int GuaranteeWithoutEnchantmentCycles = 2;

        private int ShopCapacity(RunState s) { return s.isDebug && s.debugCapacityOverride > 0 ? s.debugCapacityOverride : ControllerRules.Capacity(s.controllers, cfg, false, ActiveBindings(s), StageBudgetRules(s), s.trait, SetCapacityDelta(s)); }
        private int PermanentCount(RunState s) { return s.dice.Count(x => x.lifetime == "permanent"); }
        private int Level(RunState s, string id) { return s.handLevels.Concat(s.colorLevels).First(x => x.handId == id).level; }
        private IEnumerable<string> StudyIds(RunState s) { return cfg.handDefinitions.Select(h => h.id).Concat(cfg.colorDefinitions.Select(h => h.id)).Where(id => IsHandLegal(s, id)); }
        private bool IsHandLegal(RunState s, string id)
        {
            // v1.1.3 (RULES_DELTA 3): the submission bar no longer decides whether a hand can be upgraded, so an offer does
            // not come and go while capacity cards are bought, sold or reordered; only the permanent dice and the cap do.
            return ControllerRules.HandUpgradeLegal(cfg, id, Level(s, id), PermanentCount(s));
        }
        /// <summary>v1.1.3 (RULES_DELTA 10): true when the current submission bar or the permanent dice cannot play this
        /// hand yet (the upgrade row says so; buying stays allowed). Straight needs C29's shorter run when C29 acts.</summary>
        public bool HandNotPlayableNow(string id, out int diceNeeded, out int barNow, out int diceNow)
        {
            lock (gate)
            {
                diceNeeded = 0; barNow = 0; diceNow = 0;
                var h = state == null ? null : cfg.handDefinitions.FirstOrDefault(x => x.id == id);
                if (h == null) return false;
                var easy = Sources(state).Where(x => x.abilityId == "C29").ToArray(); // v1.1.5 (RULES_DELTA 3.1): stacking C29; v1.1.6: a diamond source by its own reduction
                diceNeeded = h.id == "straight" ? HandEvaluator.RequiredStraightLength(cfg, easy.Count(x => x.star != 2), easy.Count(x => x.star == 2)) : h.minSubmittedDice;
                barNow = InStage(state) ? state.stage.capacity : ShopCapacity(state); diceNow = PermanentCount(state);
                return diceNeeded > barNow || diceNeeded > diceNow;
            }
        }

        private int HandPrice(RunState s, string id, bool selfStudy)
        {
            var color = cfg.colorDefinitions.FirstOrDefault(x => x.id == id);
            int price = color == null ? cfg.Hand(id).baseUpgradePrice : color.baseUpgradePrice;
            return checked(price + cfg.shop.upgradePricePerExistingLevel * Level(s, id) + (selfStudy ? cfg.shop.selfStudyPremium : 0));
        }

        private int OfferPrice(RunState s, ShopOffer offer)
        {
            Check(offer != null, "商品不存在。");
            if (!string.IsNullOrEmpty(offer.groupId)) return 0; // v1.0: gift-group offers are free
            switch (offer.category)
            {
                case "controller": return Math.Max(1, checked(cfg.Controller(offer.contentId).buyPrice + ControllerRules.EnchantPrice(offer.controller.enchantmentId, cfg) + BargainDelta(s)));
                case "consumable": return Discount(s, cfg.Consumable(offer.contentId).baseBuyPrice);
                case "hand_upgrade": return HandPrice(s, offer.contentId, false);
                case "die_upgrade": return Math.Max(1, checked(cfg.Upgrade(offer.contentId).buyPrice + BargainDelta(s)));
                case "new_die": return Discount(s, offer.basePrice);
                case "service":
                    int basePrice = cfg.Service(offer.contentId).baseBuyPrice;
                    if (offer.contentId == "O02") return Math.Max(1, 3 - s.itemDiscount);
                    if (offer.contentId == "O01") basePrice = checked(basePrice + 2 * (s.consumableSlots - cfg.initialConsumableSlots));
                    if (offer.contentId == "O05") basePrice = checked(basePrice + 2 * s.controllerOfferPurchases);
                    if (offer.contentId == "O06") basePrice = checked(basePrice + 2 * s.consumableOfferPurchases);
                    if (offer.contentId == "O08") basePrice = checked(basePrice + cfg.controllerSlotPriceStep * s.controllerSlotPurchases);
                    if (offer.contentId == "O09") basePrice = checked(basePrice + 2 * s.bossRerolls);
                    if (offer.contentId == "O10") basePrice = checked(basePrice + 4 * s.interestCapPurchases);
                    if (offer.contentId == "O11") basePrice = checked(basePrice + 3 * s.enchantTablePurchases);
                    return Discount(s, basePrice);
                default: throw new RuleViolation("商品类别无效。");
            }
        }

        /// <summary>
        /// v1.1.1 section 9.1: the cycle of a shop is the cycle of the stage that comes next. After stage number j
        /// (1-based) it is min(8, floor(j / 3) + 1): the shop after stage 2 is cycle 1, the shop after stage 3 (and its
        /// boss loot) is cycle 2. It cannot change while the shop is open, so it is derived, not stored.
        /// v1.1.6 (M3, RULES_DELTA 10.2-f): the cycle of the next stage through <see cref="StageTable"/>, at most the last
        /// cycle of the main line, so a shop of endless mode takes the values of cycle 8.
        /// </summary>
        private int ShopCycle(RunState s) => Math.Min(cfg.enchantRules.shopChanceByCyclePercent.Length, StageTable.ConfigCycle(cfg, StageTable.CycleOf(s.stage.stageIndex + 1)));
        /// <summary>
        /// v1.1.1 section 5: the head start of a growth card offered in a shop of this cycle: (cycle - 1) steps of the
        /// card's growth kind (additive 0.5, base 6, multiplier 0.1 per cycle, in the unit of `growth`). 0 for any other card.
        /// </summary>
        private long CatchupFor(string definitionId, int cycle)
        {
            var step = cfg.growthCatchupPerCycle;
            int unit = ControllerRules.IsGrowthAdditive(definitionId) ? step.additive : ControllerRules.IsGrowthMultiplier(definitionId) ? step.multiplier : ControllerRules.IsGrowthBase(definitionId) ? step.@base : 0;
            return checked((long)(cycle - 1) * unit);
        }
        /// <summary>v1.1.1 section 9.2: a self-selected die upgrade costs max(1, base + premium + C98 sources); O02 does not apply.</summary>
        private int CustomUpgradePrice(RunState s, string upgradeId) => Math.Max(1, checked(cfg.Upgrade(upgradeId).buyPrice + cfg.shop.selfDieUpgradePremium + BargainDelta(s)));

        /// <summary>v0.9 C98: a negative price change on controllers and die upgrades, per source.
        /// v1.1.6 (RULES_DELTA 2.2-a): each source at the star it reads (one star -1, diamond -4); the price floor of 1 stays.</summary>
        private int BargainDelta(RunState s) => checked((int)ControllerRules.SessionSum(cfg, Sources(s), "C98"));
        private int Discount(RunState s, int price) { return Math.Max(cfg.minDiscountedItemPrice, price - s.itemDiscount); }

        /// <summary>
        /// v1.0 C140: while any source of it is held, controllers resell at their full list price — except the ones
        /// acquired in the shop that is open right now, which still resell at half, like an ordinary sale.
        /// v1.1 (user decision D on stacked C98 discounts): a controller bought from the shelf of the open shop resells
        /// for at most the price actually paid for it until the player leaves that shop, so no number of C98 copies makes
        /// a buy-then-sell profit. Free loot keeps its ordinary price. Every sale price the session reports goes through here.
        /// v1.1.6 (RULES_DELTA 2.6-d): a diamond merged in the open shop resells there for at most what its three parts
        /// resold for just before the merge (ShopState.mergedSaleCaps), on top of the two older rules.
        /// </summary>
        private long SalePrice(RunState s, ControllerInstance c)
        {
            bool inShop = c != null && s.phase == "Shop" && s.shop != null, fresh = inShop && s.shop.acquiredControllerIds.Contains(c.instanceId);
            var paid = fresh && s.shop.paidControllerPrices != null ? s.shop.paidControllerPrices.FirstOrDefault(p => p != null && p.instanceId == c.instanceId) : null;
            var cap = inShop && s.shop.mergedSaleCaps != null ? s.shop.mergedSaleCaps.FirstOrDefault(p => p != null && p.instanceId == c.instanceId) : null;
            return ControllerRules.ShopSalePrice(c, cfg, Sources(s).Any(x => x.abilityId == "C140"), fresh, paid == null ? -1 : paid.paid, cap == null ? -1 : cap.paid);
        }

        /// <summary>
        /// v1.1.6 (RULES_DELTA 2.6-e): the gold a card sale pays on top of its price: goldPerSale (3) of every diamond C140
        /// source other than the sold card itself, and nothing for a card acquired in the shop that is open (a diamond merged
        /// there keeps the record of the card that stayed, 3-k). The sources are those of the moment before the sale.
        /// </summary>
        private AbilitySource[] RecycleBonusSources(RunState s, ControllerInstance c)
        {
            if (c == null || s.phase != "Shop" || s.shop == null || s.shop.acquiredControllerIds.Contains(c.instanceId)) return Array.Empty<AbilitySource>();
            return Sources(s).Where(x => x.abilityId == "C140" && x.emitterId != c.instanceId && ControllerRules.Parameters(cfg, x).goldPerSale > 0).ToArray();
        }
        private long RecycleBonus(RunState s, ControllerInstance c) => ControllerRules.RecycleBonus(cfg, RecycleBonusSources(s, c), false);
        /// <summary>v1.1.6 (RULES_DELTA 2.6-e): the effect of one diamond C140 paying on top of a card sale (detail = the
        /// paying card ":" the sold card, newValue = its gold). The price in "Sold" does not include it.</summary>
        public const string RecycleBonusEffect = "RecycleBonus";
        /// <summary>The gold selling this card now would pay on top of <see cref="GetControllerSalePrice"/> (0 without a diamond C140).</summary>
        public long GetControllerSaleBonus(string instanceId) { lock (gate) { Check(state != null, "没有活动挑战。"); return RecycleBonus(state, state.controllers.FirstOrDefault(c => c.instanceId == instanceId)); } }
        public long ControllerSaleBonusIn(RunState view, ControllerInstance c) { lock (gate) return RecycleBonus(view, c); }

        // ---- v1.1.6 (RULES_DELTA 3): getting a card and the automatic merge ----
        /// <summary>
        /// v1.1.6 (RULES_DELTA 3-a, 3-b): the one way a run gives the player a card (a shelf purchase, a loot claim, C112).
        /// The card joins the right end of the row; in a shop it is recorded as acquired there, with the price paid when it
        /// was bought (<paramref name="paidPrice"/>, -1 for a free card). Then the merge is checked, in the same command.
        /// A debug workspace places cards as they are and never merges (3-i).
        /// </summary>
        private void GrantController(RunState s, ControllerInstance card, long paidPrice = -1)
        {
            s.controllers.Add(card);
            if (s.phase == "Shop" && s.shop != null)
            {
                s.shop.acquiredControllerIds.Add(card.instanceId);
                if (paidPrice >= 0) s.shop.paidControllerPrices.Add(new ShopPaidPrice { instanceId = card.instanceId, paid = paidPrice });
            }
            if (!s.isDebug) MergeCopies(s, card.definitionId);
            SyncDiamondLoot(s); // RULES_DELTA 4-d: the candidates of an unclaimed diamond upgrade follow what is held
        }
        /// <summary>3-f, 8-c: taking one more one-star copy of this card now would merge at once (never in a debug workspace).</summary>
        private bool WouldMerge(RunState s, string definitionId) => !s.isDebug && ControllerRules.WouldMerge(s.controllers, definitionId, cfg);
        /// <summary>
        /// v1.1.6 (RULES_DELTA 3-c to 3-k): once the live one-star copies of a card that is not unique reach
        /// diamondRules.mergeCopies they merge on the spot: the leftmost stays where it is with its instance id and becomes
        /// a diamond, the others leave the row. Nothing is drawn (3-g). The repeated enchantments pay their gold. In a shop
        /// the diamond keeps the kept card's "acquired here" and paid-price entries, the entries of the removed cards go,
        /// and the sum of what the three resold for just before the merge caps its resale in this shop (2.6-d).
        /// Effects, in this order: ControllersMerged (sourceId = the card, detail = kept:removed:removed, oldValue = the kept
        /// card's place in the row, newValue = cards held afterwards); MergeEnchantmentKept per enchantment on the diamond
        /// (sourceId = the enchantment, detail = the card it came from); MergeEnchantmentCashed per repeat (sourceId = the
        /// enchantment, detail = the card it stood on, newValue = its gold); MergeStateTaken for growth, growthCatchup,
        /// saleBonus, fund, cultivation and other (sourceId = the field, detail = the card it was read from, or the kept
        /// card for the three that combine all copies; newValue = the value on the diamond, 0 for "other").
        /// </summary>
        private void MergeCopies(RunState s, string definitionId)
        {
            var copies = ControllerRules.MergeCopies(s.controllers, definitionId, cfg).Take(cfg.diamondRules.mergeCopies).ToArray();
            if (copies.Length < cfg.diamondRules.mergeCopies) return;
            bool inShop = s.phase == "Shop" && s.shop != null;
            long cap = inShop ? checked(copies.Sum(c => SalePrice(s, c))) : 0; // before anything changes: each part as it would sell now
            var merge = ControllerRules.Merge(copies, cfg); var kept = copies[0]; int place = s.controllers.IndexOf(kept);
            ControllerRules.ApplyMerge(kept, merge);
            foreach (var gone in copies.Skip(1))
            {
                s.controllers.Remove(gone);
                // (A merge only happens in a shop, 3-j; a stage in progress would remember the cards it lost.)
                if (InStage(s)) s.stage.destroyedControllerIds.Add(gone.instanceId);
                if (!inShop) continue;
                s.shop.acquiredControllerIds.Remove(gone.instanceId); s.shop.paidControllerPrices.RemoveAll(p => p.instanceId == gone.instanceId);
            }
            if (inShop) s.shop.mergedSaleCaps.Add(new ShopPaidPrice { instanceId = kept.instanceId, paid = cap });
            s.gold = checked(s.gold + merge.cashOutGold);
            s.lastEffects.Add(new EffectRecord { kind = "ControllersMerged", sourceId = definitionId, detail = string.Join(":", new[] { merge.keptInstanceId }.Concat(merge.removedInstanceIds)), oldValue = place, newValue = s.controllers.Count });
            for (int i = 0; i < merge.enchantmentIds.Length; i++) s.lastEffects.Add(new EffectRecord { kind = "MergeEnchantmentKept", sourceId = merge.enchantmentIds[i], detail = merge.enchantmentFrom[i] });
            foreach (var cash in merge.cashOut) s.lastEffects.Add(new EffectRecord { kind = MergeCashEffect, sourceId = cash.enchantmentId, detail = cash.fromInstanceId, newValue = cash.gold });
            Action<string, string, long> taken = (field, from, value) => s.lastEffects.Add(new EffectRecord { kind = "MergeStateTaken", sourceId = field, detail = from, newValue = value });
            taken("growth", merge.growthFrom, merge.growth); taken("growthCatchup", merge.growthCatchupFrom, merge.growthCatchup);
            taken("saleBonus", merge.keptInstanceId, merge.saleBonus); taken("fund", merge.keptInstanceId, merge.fund); taken("cultivation", merge.keptInstanceId, merge.cultivationFacesChanged);
            taken("other", merge.otherStateFrom, 0);
        }
        /// <summary>v1.1.6 (RULES_DELTA 3-e): the effect of one repeated enchantment turned into gold by a merge (newValue = the gold).</summary>
        public const string MergeCashEffect = "MergeEnchantmentCashed";

        // ---- v1.1.6 (RULES_DELTA 8): the data of the duplicate-card reminder ----
        /// <summary>
        /// v1.1.6 (RULES_DELTA 8): for an unsold card on offer (shelf or boss loot), how many one-star copies and whether a
        /// diamond of it are held, whether taking it now would merge, and that merge. Read from the state every time, so
        /// it follows every purchase, sale and claim (8-e). Null for an offer that is not a card on offer.
        /// </summary>
        private DuplicateCardView DuplicateView(RunState s, ShopOffer offer)
        {
            if (s == null || offer == null || offer.category != "controller" || offer.controller == null) return null;
            var view = new DuplicateCardView { offerId = offer.offerId, definitionId = offer.contentId,
                ownedOneStar = s.controllers.Count(c => c.alive && c.star == 1 && c.definitionId == offer.contentId),
                ownsDiamond = s.controllers.Any(c => c.alive && c.star == 2 && c.definitionId == offer.contentId) };
            view.wouldMerge = !offer.sold && WouldMerge(s, offer.contentId);
            if (!view.wouldMerge) return view;
            // The card as it would be granted: a new one-star copy at the right end with the catch-up of its offer (Buy).
            var incoming = offer.controller.Clone(); incoming.alive = true; incoming.state = new ControllerDynamicState { growthCatchup = offer.controller.state == null ? 0 : offer.controller.state.growthCatchup };
            var copies = ControllerRules.MergeCopies(s.controllers.Concat(new[] { incoming }), offer.contentId, cfg).Take(cfg.diamondRules.mergeCopies).ToArray();
            var merge = ControllerRules.Merge(copies, cfg); var diamond = copies[0].Clone(); ControllerRules.ApplyMerge(diamond, merge);
            var preview = new MergePreview { keptInstanceId = merge.keptInstanceId, keptIndex = s.controllers.FindIndex(c => c.instanceId == merge.keptInstanceId), removedInstanceIds = merge.removedInstanceIds,
                enchantmentIds = merge.enchantmentIds, cashOut = merge.cashOut, cashOutGold = merge.cashOutGold, growth = merge.growth, growthCatchup = merge.growthCatchup,
                growthFrom = merge.growthFrom, growthCatchupFrom = merge.growthCatchupFrom, controllerCountAfter = s.controllers.Count + 1 - (cfg.diamondRules.mergeCopies - 1) };
            preview.hasReading = ControllerRules.TryGrowthReading(cfg, diamond.definitionId, diamond.star, diamond.state, false, out preview.diamondReading);
            view.mergePreview = preview; return view;
        }
        /// <summary>RULES_DELTA 8: the reminder data of every unsold card on offer in the open shop (shelf, then loot, in offer order); empty outside a shop.</summary>
        public DuplicateCardView[] DuplicateCardViews() { lock (gate) return DuplicateViews(state); }
        /// <summary>The same for a detached view of the state.</summary>
        public DuplicateCardView[] DuplicateCardViewsIn(RunState view) { lock (gate) return DuplicateViews(view); }
        /// <summary>RULES_DELTA 8: the reminder data of one offer of the open shop; null when it is not a card on offer.</summary>
        public DuplicateCardView DuplicateCardViewOf(string offerId) { lock (gate) return state == null || state.phase != "Shop" || state.shop == null ? null : DuplicateView(state, state.shop.offers.FirstOrDefault(o => o.offerId == offerId)); }
        private DuplicateCardView[] DuplicateViews(RunState s)
        {
            if (s == null || s.phase != "Shop" || s.shop == null) return Array.Empty<DuplicateCardView>();
            return s.shop.offers.Where(o => o.category == "controller" && !o.sold && o.controller != null).OrderBy(o => Shelf(o) ? 0 : 1).Select(o => DuplicateView(s, o)).ToArray();
        }

        private ShopOffer MakeOffer(RunState s, string category, string contentId, int basePrice)
        {
            return new ShopOffer { offerId = "OFFER_" + (s.nextOfferSerial++).ToString("D5"), batchId = s.shop == null ? null : BatchId(s.shop, category), category = category, contentId = contentId, basePrice = basePrice };
        }

        private static string BatchId(ShopState shop, string category) => shop.generationId + "/" + category + (category == "controller" ? "/" + shop.controllerGeneration : "");
        private static bool Shelf(ShopOffer o) => string.IsNullOrEmpty(o.groupId);
        private int ControllerOfferCount(RunState s) => cfg.shop.initialControllerOffers + s.controllerOfferPurchases;
        private int ConsumableOfferCount(RunState s) => cfg.shop.initialConsumableOffers + s.consumableOfferPurchases;
        /// <summary>
        /// v1.1: every definition can be offered whether or not a copy is owned. One exclusion keeps a shop free of two
        /// same-name controller offers (sampling without replacement across the shelf and the gift groups).
        /// v1.1.1 section 9.3: the other one drops a unique multiplier card while a copy of it is held (whatever its
        /// price, enchantment or disabled state). It applies to the first shelf, a refresh, an added shelf slot, L1 and L2.
        /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 3-d): nor is the card of the run's trait ever a candidate, in the same places.
        /// </summary>
        private ControllerDefinition[] ControllerCandidates(RunState s, IEnumerable<string> excluded = null)
        {
            var omit = new HashSet<string>(excluded ?? Array.Empty<string>(), StringComparer.Ordinal);
            return cfg.controllers.Where(x => !omit.Contains(x.id) && !IsTrait(s, x.id) && !ControllerRules.OwnsUniqueController(s.controllers, x.id, cfg)).OrderBy(x => x.id, StringComparer.Ordinal).ToArray();
        }

        /// <summary>
        /// v1.1.1 section 9.1: the enchantment of a random shelf offer, from one integer ticket of the shop stream.
        /// With W the sum of the non-empty relative weights of the card's pool (18, 10, 4, 9, 9 for a card that can
        /// carry a scoring enchantment; 50, 0, 0, 25, 25 for the others) and P the percent of the shop cycle, the
        /// ticket is NextIndex(100 x W): the first (100 - P) x W tickets are "none", then P x weight tickets for each
        /// non-empty enchantment in the fixed order slotless, base10, mult2, submit1, roll1 (half-open intervals).
        /// L2, O11 and C114 keep <see cref="DrawControllerEnchantment"/> and do not use the cycle chance.
        /// </summary>
        private string DrawShelfEnchantment(RunState s, string id, GameRng rng, int cycle)
        {
            bool special = cfg.enchantRules.nonSubmitControllerIds.Contains(id); var w = cfg.enchantRules.nonSubmitDrawWeights;
            Func<string, int> weight = e => e == "none" ? 0 : !special ? cfg.Enchantment(e).weight : e == "slotless" ? w.slotless : e == "submit1" ? w.submit1 : e == "roll1" ? w.roll1 : 0;
            int total = cfg.enchantRules.rawDrawOrder.Sum(weight), percent = cfg.enchantRules.shopChanceByCyclePercent[cycle - 1];
            Check(total > 0 && percent >= 0 && percent <= 100, "没有可用附魔候选。");
            var trace = DrawRaw(s, rng, "shop", "ControllerEnchantment", id, checked(100 * total));
            int draw = trace.rawTicket - (100 - percent) * total; string picked = "none";
            if (draw >= 0)
            {
                picked = null;
                foreach (string enchant in cfg.enchantRules.rawDrawOrder) { draw -= percent * weight(enchant); if (draw < 0) { picked = enchant; break; } }
                Check(picked != null, "附魔抽样未覆盖票值。");
            }
            trace.rawValue = trace.appliedValue = picked; return picked;
        }

        private string DrawControllerEnchantment(RunState s, string id, string current, GameRng rng, string stream = "shop")
        {
            bool special = cfg.enchantRules.nonSubmitControllerIds.Contains(id);
            Func<string, int> weight = e => !special ? cfg.Enchantment(e).weight : e == "none" ? 100 : e == "slotless" ? 50 : e == "submit1" || e == "roll1" ? 25 : 0;
            var pool = cfg.enchantRules.rawDrawOrder.Where(e => weight(e) > 0 && (current == null || (e != "none" && e != current))).ToArray();
            Check(pool.Length > 0, "没有可用附魔候选。");
            var trace = DrawRaw(s, rng, stream, "ControllerEnchantment", id, pool.Sum(weight));
            int draw = trace.rawTicket;
            foreach (var enchant in pool) { draw -= weight(enchant); if (draw < 0) { trace.rawValue = trace.appliedValue = enchant; return enchant; } }
            throw new RuleViolation("附魔抽样未覆盖票值。");
        }

        /// <summary>
        /// Adds shelf controllers. v1.1.1 sections 5, 9.1 and 9.3: the first card of a whole batch (first shelf or a
        /// refresh) comes from the candidates of base price 4 or less when there is one; in shop cycles 1 and 2 that
        /// guaranteed card has no enchantment and draws no enchantment ticket. An empty low-price pool falls back to
        /// every candidate and is then an ordinary draw. A slot added by O05 never reopens the guarantee. Every other
        /// card draws <see cref="DrawShelfEnchantment"/>. A growth card gets the catch-up of the shop cycle.
        /// v1.2 (RULES_DELTA 5): in the shop after a boss the last card of a whole batch comes from the uncommon and rare
        /// candidates on the list of the run's starting set, with their own weights and the same single ticket. No such
        /// candidate, or an empty list: an ordinary draw. The guarantee keeps the first card, so a shelf of one never leans.
        /// </summary>
        private void AppendControllers(RunState s, GameRng rng, int count, bool firstGuarantee)
        {
            var choices = ControllerCandidates(s, s.shop.offers.Where(o => o.category == "controller").Select(o => o.contentId)).ToList(); int cycle = ShopCycle(s);
            for (int i = 0; i < count && choices.Count > 0; i++)
            {
                var pool = firstGuarantee && i == 0 ? choices.Where(x => x.buyPrice <= cfg.shop.firstControllerGuaranteeMaxBasePrice).ToList() : choices;
                bool guaranteed = firstGuarantee && i == 0 && pool.Count > 0;
                if (pool.Count == 0) pool = choices;
                if (firstGuarantee && i > 0 && i == count - 1 && Slot(s).IsBoss)
                {
                    var focus = choices.Where(x => x.rarity != "common" && RunSet(s).shopFocusIds.Contains(x.id)).ToList();
                    if (focus.Count > 0) pool = focus;
                }
                var trace = DrawRaw(s, rng, "shop", "ControllerId", BatchId(s.shop, "controller"), pool.Sum(x => x.offerWeight));
                int draw = trace.rawTicket; var picked = pool[0];
                foreach (var option in pool) { draw -= option.offerWeight; if (draw < 0) { picked = option; break; } }
                trace.rawValue = trace.appliedValue = picked.id;
                // v1.1: an owned definition draws its enchantment exactly as an unowned one does (no replacement pool).
                string enchant = guaranteed && cycle <= GuaranteeWithoutEnchantmentCycles ? "none" : DrawShelfEnchantment(s, picked.id, rng, cycle);
                var offer = MakeOffer(s, "controller", picked.id, picked.buyPrice); int serial = s.nextItemSerial++;
                offer.controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = picked.id, enchantmentId = enchant };
                offer.controller.state.growthCatchup = CatchupFor(picked.id, cycle);
                s.shop.offers.Add(offer); choices.Remove(picked);
            }
        }

        /// <summary>v1.1.6 (M3): the loot kind of the shop that follows the current stage: after a boss stage the kind its
        /// cycle plan names (none after the final cycle's boss); nothing after any other stage. After stage 24 there is a shop
        /// only in endless mode, with the loot drawn on entering (10.1-b); after an endless boss, its group's (10.3-c).</summary>
        private string ShopLootKind(RunState s)
        {
            var slot = Slot(s);
            if (slot.mainFinal) return s.endless ? s.endlessEntryLoot : null;
            var plan = PlanOf(s, slot.index);
            return slot.IsBoss && plan != null ? plan.lootKind : null;
        }

        private void GenerateShop(RunState s)
        {
            Check(s.shop == null || !s.shop.generated, "本商店已经生成。");
            var shop = new ShopState { shopId = s.stage.stageId + "_SHOP", generationId = s.runId + "/" + s.stage.stageId + "/SHOP", generated = true };
            s.shop = shop; var rng = new GameRng(s.shopRngState);
            AppendControllers(s, rng, ControllerOfferCount(s), true);
            AddUniformOffers(s, shop, rng, cfg.consumables.Select(x => x.id), ConsumableOfferCount(s), "consumable", id => cfg.Consumable(id).baseBuyPrice);
            AddUniformOffers(s, shop, rng, StudyIds(s), cfg.shop.upgradeOffers, "hand_upgrade", id => HandPrice(s, id, false));
            AddUniformOffers(s, shop, rng, cfg.diceUpgrades.Where(x => HasUpgradeTarget(s, x.id)).Select(x => x.id), cfg.shop.diceUpgradeOffers, "die_upgrade", id => cfg.Upgrade(id).buyPrice);
            AddUniformOffers(s, shop, rng, cfg.services.Where(x => x.id != "O03" && ServiceLegal(s, x.id)).Select(x => x.id), cfg.shop.serviceOffers, "service", id => cfg.Service(id).baseBuyPrice);
            // v1.1.3 (RULES_DELTA 4): new dice are offered whether or not the permanent dice are full; a full player
            // buys one by replacing a die.
            for (int i = 0; i < cfg.shop.newDiceOffers; i++)
            {
                var die = GenerateDie(s, rng); var reasons = new List<string>();
                var offer = MakeOffer(s, "new_die", "O03", QuoteNewDie(die, reasons));
                offer.die = die; offer.priceReasons = reasons.ToArray(); shop.offers.Add(offer);
            }
            // v1.0 gift groups, generated after everything else: boss loot first, then controller gifts left to right.
            string lootKind = ShopLootKind(s);
            if (!string.IsNullOrEmpty(lootKind)) AddLoot(s, rng, lootKind);
            var gifts = Sources(s).Where(x => x.abilityId == "C111" || x.abilityId == "C113").ToArray();
            foreach (string ability in gifts.Select(x => x.abilityId).Distinct(StringComparer.Ordinal).ToArray())
            {
                // v1.1.6 (DIAMOND_PARAMS C111 / C113, RULES_DELTA 7-d): as many candidates as the largest giftChoices among
                // the sources (3, a diamond 4), one ticket each; the picks of the sources together, never more than the
                // candidates. A gift item still needs a free item slot when it is claimed.
                ControllerRules.GiftOffer(cfg, gifts, ability, out int choices, out int picks);
                var candidates = ability == "C111" ? cfg.consumables.Select(x => x.id) : cfg.diceUpgrades.Where(x => HasUpgradeTarget(s, x.id)).Select(x => x.id);
                var picked = PickUniform(s, rng, candidates, choices, "Gift" + ability); if (picked.Count == 0) continue;
                var group = NewGroup(s, "GIFT_" + ability, ability, Math.Min(picked.Count, picks));
                foreach (string id in picked) AddGroupOffer(s, group, ability == "C111" ? "consumable" : "die_upgrade", id, ability == "C111" ? cfg.Consumable(id).baseBuyPrice : cfg.Upgrade(id).buyPrice);
            }
            s.shopRngState = rng.State;
        }

        // ---- v1.0 gift groups ----
        private ShopGroup NewGroup(RunState s, string groupId, string kind, int picks)
        {
            var group = new ShopGroup { groupId = groupId, kind = kind, picks = picks }; s.shop.groups.Add(group); return group;
        }
        private ShopOffer AddGroupOffer(RunState s, ShopGroup group, string category, string contentId, int basePrice)
        {
            var offer = MakeOffer(s, category, contentId, basePrice); offer.groupId = group.groupId; offer.batchId = s.shop.generationId + "/" + group.groupId;
            s.shop.offers.Add(offer); return offer;
        }
        private List<string> PickUniform(RunState s, GameRng rng, IEnumerable<string> candidates, int count, string kind)
        {
            var ids = candidates.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList(); var picked = new List<string>();
            for (int i = 0; i < count && ids.Count > 0; i++)
            {
                var trace = DrawRaw(s, rng, "shop", kind, s.shop.generationId, ids.Count); string id = ids[trace.rawTicket]; trace.rawValue = trace.appliedValue = id;
                ids.RemoveAt(trace.rawTicket); picked.Add(id);
            }
            return picked;
        }
        private void AddLoot(RunState s, GameRng rng, string kind)
        {
            var def = cfg.Loot(kind); var group = NewGroup(s, "LOOT", kind, def.picks); const int choices = 3;
            // v1.1: controller loot may repeat an owned definition; it still never repeats a controller on the shelf.
            // v1.1.1 section 9.3: L1 and L2 never offer a unique multiplier card that is held. v1.1.7 (3-d): nor the trait's card.
            var shelf = new HashSet<string>(s.shop.offers.Where(o => o.category == "controller").Select(o => o.contentId), StringComparer.Ordinal);
            switch (kind)
            {
                case "L1":
                    foreach (string id in PickUniform(s, rng, cfg.controllers.Where(c => c.rarity == "rare" && !shelf.Contains(c.id) && !IsTrait(s, c.id) && !ControllerRules.OwnsUniqueController(s.controllers, c.id, cfg)).Select(c => c.id), choices, "LootController"))
                        AddLootController(s, group, id, "none");
                    break;
                case "L2":
                    {
                        var pool = cfg.controllers.Where(c => !shelf.Contains(c.id) && !IsTrait(s, c.id) && !ControllerRules.OwnsUniqueController(s.controllers, c.id, cfg)).OrderBy(c => c.id, StringComparer.Ordinal).ToList();
                        for (int i = 0; i < choices && pool.Count > 0; i++)
                        {
                            var trace = DrawRaw(s, rng, "shop", "LootController", s.shop.generationId, pool.Sum(c => c.offerWeight)); int draw = trace.rawTicket; var picked = pool[0];
                            foreach (var option in pool) { draw -= option.offerWeight; if (draw < 0) { picked = option; break; } }
                            trace.rawValue = trace.appliedValue = picked.id; pool.Remove(picked);
                            AddLootController(s, group, picked.id, DrawControllerEnchantment(s, picked.id, "none", rng));
                        }
                        break;
                    }
                case "L3":
                    foreach (string id in PickUniform(s, rng, StudyIds(s), choices, "LootHand")) AddGroupOffer(s, group, "hand_upgrade", id, HandPrice(s, id, false)).levels = cfg.lootHandLevels;
                    break;
                case "L4":
                    foreach (string id in PickUniform(s, rng, cfg.diceUpgrades.Where(x => HasUpgradeTarget(s, x.id)).Select(x => x.id), choices, "LootUpgrade")) AddGroupOffer(s, group, "die_upgrade", id, cfg.Upgrade(id).buyPrice);
                    break;
                case "L5":
                    {
                        // v1.1.3 (RULES_DELTA 7): offered even when the permanent dice are full (a claim then replaces a
                        // die); three of the four templates, drawn without replacement, each made once in draw order.
                        var templates = Enumerable.Range(0, SpecialDieTemplates).ToList(); var ranks = PipRanks(s); int sameSeen = 0;
                        for (int k = 0; k < choices && templates.Count > 0; k++)
                        {
                            var trace = DrawRaw(s, rng, "shop", "SpecialTemplate", s.shop.generationId, templates.Count); int template = templates[trace.rawTicket];
                            trace.rawValue = trace.appliedValue = template.ToString(System.Globalization.CultureInfo.InvariantCulture); templates.RemoveAt(trace.rawTicket);
                            int pip = template == SpecialGilded ? 0 : ranks[Math.Min(sameSeen++, ranks.Length - 1)];
                            var die = GenerateSpecialDie(s, rng, template, pip); var reasons = new List<string>();
                            var offer = AddGroupOffer(s, group, "new_die", "O03", QuoteNewDie(die, reasons)); offer.die = die; offer.priceReasons = reasons.ToArray();
                        }
                        break;
                    }
                case "L6":
                    foreach (string id in PickUniform(s, rng, cfg.consumables.Select(x => x.id), choices, "LootItem")) AddGroupOffer(s, group, "consumable", id, cfg.Consumable(id).baseBuyPrice);
                    break;
                // v1.1.6 (RULES_DELTA 4-d): the diamond upgrade draws nothing; its candidates are the one-star cards held when
                // it is claimed (kept up to date by SyncDiamondLoot), and the cash-out below is always there.
                case GameConfig.DiamondLootKindId:
                    foreach (var card in s.controllers.Where(c => c.alive && c.star == 1)) AddDiamondUpgradeOffer(s, group, card);
                    break;
                default: throw new RuleViolation("未知战利品种类。");
            }
            group.picks = Math.Max(1, Math.Min(group.picks, s.shop.offers.Count(o => o.groupId == group.groupId)));
            AddGroupOffer(s, group, "gold", "GOLD", cfg.lootGoldValue);
        }
        /// <summary>v1.1.6 (RULES_DELTA 4-d): the category of a diamond-upgrade offer.</summary>
        public const string DiamondUpgradeCategory = "diamond_upgrade";
        public const string DiamondUpgradeRejected = "这张卡不能升为钻石卡。";
        private ShopOffer AddDiamondUpgradeOffer(RunState s, ShopGroup group, ControllerInstance card)
        {
            var offer = AddGroupOffer(s, group, DiamondUpgradeCategory, card.definitionId, cfg.Controller(card.definitionId).buyPrice); offer.targetInstanceId = card.instanceId; return offer;
        }
        /// <summary>
        /// v1.1.6 (RULES_DELTA 4-d): while the diamond upgrade of the open shop is unclaimed, its candidates are the live
        /// one-star cards held now, one offer each in card-row order (unique cards included), before the cash-out. Called
        /// after anything that changes the cards or their order while the loot is pending (a sale, a reorder): an offer
        /// whose card is gone leaves, a card without an offer gets one, the others keep their offer. Draws nothing.
        /// </summary>
        private void SyncDiamondLoot(RunState s)
        {
            if (s.phase != "Shop" || s.shop == null || s.shop.groups == null) return;
            var group = s.shop.groups.FirstOrDefault(g => g.groupId == "LOOT" && g.kind == GameConfig.DiamondLootKindId);
            if (group == null || group.closed || group.picked > 0) return;
            var old = s.shop.offers.Where(o => o.groupId == group.groupId && o.category == DiamondUpgradeCategory).ToList();
            var cards = s.controllers.Where(c => c.alive && c.star == 1).ToList();
            if (old.Select(o => o.targetInstanceId).SequenceEqual(cards.Select(c => c.instanceId))) return;
            s.shop.offers.RemoveAll(o => old.Contains(o));
            var cash = s.shop.offers.FirstOrDefault(o => o.groupId == group.groupId && o.category == "gold");
            var kept = new List<ShopOffer>();
            foreach (var card in cards)
            {
                var offer = old.FirstOrDefault(o => o.targetInstanceId == card.instanceId);
                if (offer == null) { offer = AddDiamondUpgradeOffer(s, group, card); s.shop.offers.Remove(offer); }
                kept.Add(offer);
            }
            s.shop.offers.InsertRange(cash == null ? s.shop.offers.Count : s.shop.offers.IndexOf(cash), kept);
        }
        private void AddLootController(RunState s, ShopGroup group, string id, string enchant)
        {
            var offer = AddGroupOffer(s, group, "controller", id, cfg.Controller(id).buyPrice); int serial = s.nextItemSerial++;
            offer.controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = enchant };
            // v1.1.1 section 5 and A19: loot of a growth card carries the catch-up of the shop it lies in.
            offer.controller.state.growthCatchup = CatchupFor(id, ShopCycle(s));
        }
        /// <summary>v1.1.3 (RULES_DELTA 7) special dice templates: 0 精铸骰 (one pip, faces coloured at random, two random
        /// gilded faces), 1 朱红骰 (one pip, all red), 2 鎏金骰 (the standard die, all six faces gilded), 3 琉璃骰 (one pip,
        /// faces coloured at random, glass). Gilding adds the gilding weight, as U06 does.
        /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 2.5-e): a one-pip die of 7 or 8 is made eight-sided, one of 1 to 6 stays
        /// six-sided; its colours and gilded faces are drawn over the faces it has. The gilded die is always the standard d6.</summary>
        private const int SpecialDieTemplates = 4, SpecialCast = 0, SpecialRed = 1, SpecialGilded = 2, SpecialGlass = 3;
        /// <summary>v1.1.3 (RULES_DELTA 7): the printed pips of all permanent faces ranked by count, then by pip, highest
        /// first; a pip that appears on no face never ranks. The k-th one-pip die of a loot group takes rank k.</summary>
        private int[] PipRanks(RunState s)
        {
            return ControllerRules.SpecialDiePipRanks(cfg, s.dice.Where(d => d.lifetime == "permanent").Select(d => d.faces.Select(f => f.permanentPip)));
        }
        private DieInstance GenerateSpecialDie(RunState s, GameRng rng, int template, int pip)
        {
            var d = DiceFactory.CreateStandard(cfg, 1); d.dieId = ""; d.createdSerial = 0; d.isGlass = false;
            if (pip > cfg.maxPipValue) d.faces = DiceFactory.StandardFaces(cfg.DieKind(GameConfig.EightSidedKindId));
            var faces = d.faces.OrderBy(x => x.faceId, StringComparer.Ordinal).ToArray();
            foreach (var f in faces) { f.texture = "none"; f.isGold = false; f.baseWeight = 1; }
            if (template == SpecialGilded) { foreach (var f in faces) Gild(f); return d; }
            foreach (var f in faces)
            {
                f.permanentPip = pip;
                f.baseColor = template == SpecialRed ? "red" : DrawRaw(s, rng, "shop", "DieColor", f.faceId, 100).rawTicket < cfg.generation.redFaceChancePercent ? "red" : "blue";
            }
            if (template == SpecialCast)
            {
                int first = DrawRaw(s, rng, "shop", "SpecialGold", "L5", faces.Length).rawTicket, second = DrawRaw(s, rng, "shop", "SpecialGold", "L5", faces.Length - 1).rawTicket;
                if (second >= first) second++;
                Gild(faces[first]); Gild(faces[second]);
            }
            if (template == SpecialGlass) d.isGlass = true;
            return d;
        }
        private ShopGroup GroupOf(RunState s, ShopOffer offer) => string.IsNullOrEmpty(offer.groupId) ? null : s.shop.groups.FirstOrDefault(g => g.groupId == offer.groupId);
        /// <summary>Gives a random enchantment to one random controller that has none. Returns false when there is no candidate.
        /// v1.1.6 (RULES_DELTA 11-d, A14): in endless mode the candidates are the cards that still miss an allowed kind and the
        /// kind is drawn among the ones the chosen card misses, at the same weights and in the same order; it joins the end of
        /// the card's list. A card without any enchantment draws exactly as on the main line.</summary>
        private bool EnchantRandomController(RunState s, GameRng rng, string sourceId, string excludedInstanceId)
        {
            bool many = ManyEnchantments(s);
            var candidates = s.controllers.Where(c => (many ? ControllerRules.MissingEnchantments(cfg, c).Length > 0 : c.enchantmentId == "none") && c.instanceId != excludedInstanceId).ToArray(); if (candidates.Length == 0) return false;
            var trace = DrawRaw(s, rng, "effect", "EnchantTarget", sourceId, candidates.Length); var target = candidates[trace.rawTicket]; trace.rawValue = trace.appliedValue = target.instanceId;
            string added;
            if (!many) target.enchantmentId = added = DrawControllerEnchantment(s, target.definitionId, "none", rng, "effect");
            else { added = DrawMissingEnchantment(s, target, rng); target.SetEnchantments(target.Enchantments().Concat(new[] { added }).ToArray()); }
            s.lastEffects.Add(new EffectRecord { kind = "ControllerEnchanted", sourceId = sourceId, detail = target.instanceId + ":" + added });
            return true;
        }
        /// <summary>v1.1.6 (RULES_DELTA 11-d): a card may carry every allowed kind - from entering endless mode on.</summary>
        private bool ManyEnchantments(RunState s) => s.endless && cfg.endless.allEnchantmentsPerController;
        /// <summary>v1.1.6 (RULES_DELTA 11-d, A14): one effect-stream ticket over the table's weights of the kinds the card
        /// misses, in the configured draw order (for a card without any, the same draw as <see cref="DrawControllerEnchantment"/>).</summary>
        private string DrawMissingEnchantment(RunState s, ControllerInstance card, GameRng rng)
        {
            var pool = ControllerRules.MissingEnchantments(cfg, card); Check(pool.Length > 0, "没有可用附魔候选。");
            var trace = DrawRaw(s, rng, "effect", "ControllerEnchantment", card.definitionId, pool.Sum(e => ControllerRules.EnchantWeight(cfg, card.definitionId, e)));
            int draw = trace.rawTicket;
            foreach (var enchant in pool) { draw -= ControllerRules.EnchantWeight(cfg, card.definitionId, enchant); if (draw < 0) { trace.rawValue = trace.appliedValue = enchant; return enchant; } }
            throw new RuleViolation("附魔抽样未覆盖票值。");
        }
        public ShopGroup[] ShopGroups() { lock (gate) return state == null || state.shop == null ? Array.Empty<ShopGroup>() : state.shop.groups.Select(g => g.Clone()).ToArray(); }

        public int GetRefreshPrice() { lock (gate) { Check(state != null && state.shop != null, "当前没有商店。"); return RefreshPrice(state); } }
        public long GetControllerSalePrice(string instanceId) { lock (gate) { Check(state != null, "没有活动挑战。"); return SalePrice(state, state.controllers.FirstOrDefault(c => c.instanceId == instanceId)); } }

        // ---- v1.1 boss loot first (DEV_PLAN 4.4) ----
        /// <summary>
        /// v1.1: the player has not engaged with the boss loot of this shop yet: the LOOT group is open (cashing out
        /// closes it) and nothing has been picked. While it is pending, the shop only accepts claims from the LOOT group
        /// (the cash-out included), sales and controller reordering. The first pick unlocks the shop; the remaining picks
        /// of a multi-pick group stay claimable in this shop and are forfeited when the player leaves it. The cash-out is
        /// always available before the first pick, so the gate can never lock the shop up.
        /// </summary>
        private bool LootPending(RunState s)
        {
            if (s == null || s.phase != "Shop" || s.shop == null || s.shop.groups == null) return false;
            var group = s.shop.groups.FirstOrDefault(g => g.groupId == "LOOT");
            return group != null && !group.closed && group.picked == 0;
        }
        private void RequireLootResolved(RunState s) { Check(!LootPending(s), "先领取首领战利品。"); }
        /// <summary>v1.1: true while the boss loot must be claimed or cashed out before anything else in the shop.</summary>
        public bool IsLootPending { get { lock (gate) return LootPending(state); } }
        /// <summary>The same query for a detached view of the state.</summary>
        public bool IsLootPendingIn(RunState view) { lock (gate) return LootPending(view); }

        private int RefreshPrice(RunState s) => s.freeFirstRefreshOwned && s.shop.controllerRefreshCount == 0 ? 0 : checked(cfg.shop.firstRefreshPrice + cfg.shop.refreshPriceStep * s.shop.controllerRefreshCount);
        private void RefreshControllers(RunState s)
        {
            RequirePhase(s, "Shop"); RequireLootResolved(s); int price = RefreshPrice(s);
            Check(s.gold >= price, "金币不足。"); Check(ControllerCandidates(s).Length > 0, "没有合法的卡牌候选。");
            s.gold = checked(s.gold - price); s.shop.controllerRefreshCount = checked(s.shop.controllerRefreshCount + 1); s.shop.controllerGeneration = checked(s.shop.controllerGeneration + 1);
            s.shop.offers.RemoveAll(o => o.category == "controller" && Shelf(o)); var rng = new GameRng(s.shopRngState);
            AppendControllers(s, rng, ControllerOfferCount(s), true); s.shopRngState = rng.State;
            s.lastEffects.Add(new EffectRecord { kind = "ControllersRefreshed", oldValue = price, newValue = s.shop.controllerRefreshCount, detail = BatchId(s.shop, "controller") });
        }

        private void AddUniformOffers(RunState s, ShopState shop, GameRng rng, IEnumerable<string> candidates, int count, string category, Func<string, int> price)
        {
            var ids = candidates.Except(shop.offers.Where(o => o.category == category && Shelf(o)).Select(o => o.contentId), StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
            for (int i = 0; i < count && ids.Count > 0; i++)
            {
                var trace = DrawRaw(s, rng, "shop", "OfferId", category, ids.Count); int index = trace.rawTicket; string id = ids[index]; trace.rawValue = trace.appliedValue = id; ids.RemoveAt(index);
                shop.offers.Add(MakeOffer(s, category, id, price(id)));
            }
        }

        /// <summary>
        /// A random new die (the shop's added die, C116). v1.1.7 (docs/specs/v117/RULES_DELTA.md 2.5-a to 2.5-c): the template
        /// first; then, only in a run whose set sells eight-sided dice, one ticket 1-100 for the kind (at most shopD8Percent:
        /// eight-sided), so every other run draws exactly what it always did; then pip and colour face by face in face id order,
        /// the pip from the template's range of the kind.
        /// </summary>
        private DieInstance GenerateDie(RunState s, GameRng rng, string stream = "shop")
        {
            var weights = cfg.generation.newDieTemplateWeights;
            int selection = DrawRaw(s, rng, stream, "DieTemplate", "O03", weights.random + weights.low + weights.high).rawTicket;
            var kind = cfg.DieKind(GameConfig.SixSidedKindId); int percent = RunSet(s).shopD8Percent;
            if (percent > 0)
            {
                var trace = DrawRaw(s, rng, stream, "DieKind", "O03", 100);
                if (trace.rawTicket + 1 <= percent) kind = cfg.DieKind(GameConfig.EightSidedKindId);
                trace.rawValue = trace.appliedValue = kind.id;
            }
            int[] range = selection < weights.random ? kind.pipRange
                : selection < weights.random + weights.low ? kind.lowRange : kind.highRange;
            var d = DiceFactory.CreateStandard(cfg, 1); d.dieId = ""; d.createdSerial = 0;
            if (kind.id != GameConfig.SixSidedKindId) d.faces = DiceFactory.StandardFaces(kind);
            foreach (var f in d.faces.OrderBy(x => x.faceId, StringComparer.Ordinal))
            {
                f.permanentPip = range[0] + DrawRaw(s, rng, stream, "DiePip", f.faceId, range[1] - range[0] + 1).rawTicket;
                f.baseColor = DrawRaw(s, rng, stream, "DieColor", f.faceId, 100).rawTicket < cfg.generation.redFaceChancePercent ? "red" : "blue";
                f.texture = "none"; f.isGold = false; f.baseWeight = 1;
            }
            d.isGlass = false; return d;
        }

        /// <summary>The base price of a new die. v1.1.7 (RULES_DELTA 2.5-d): the thresholds are those of the die's kind; the four
        /// premiums, the base price and the maximum are the same for both.</summary>
        public int QuoteNewDie(DieInstance die, List<string> reasons = null)
        {
            var kind = cfg.KindOf(die.faces); int price = cfg.generation.newDieBasePrice;
            if (reasons != null) reasons.Add("基础 " + price);
            int sum = die.faces.Sum(f => f.permanentPip);
            if (sum >= kind.highSumThreshold) { price += cfg.generation.highSumPremium; if (reasons != null) reasons.Add("高点数 +" + cfg.generation.highSumPremium); }
            if (sum <= kind.smallSumThreshold) { price += cfg.generation.smallSumPremium; if (reasons != null) reasons.Add("小点数 +" + cfg.generation.smallSumPremium); }
            if (die.faces.GroupBy(f => f.permanentPip).Max(g => g.Count()) >= kind.maxRepeatThreshold)
            { price += cfg.generation.maxRepeatPremium; if (reasons != null) reasons.Add("重复点数 +" + cfg.generation.maxRepeatPremium); }
            if (die.faces.GroupBy(f => f.baseColor).Max(g => g.Count()) >= kind.sameColorThreshold)
            { price += cfg.generation.sameColorPremium; if (reasons != null) reasons.Add("颜色集中 +" + cfg.generation.sameColorPremium); }
            return Math.Min(cfg.generation.maxNewDieBasePrice, price);
        }

        private bool ServiceLegal(RunState s, string id)
        {
            switch (id)
            {
                case "O01": return s.consumableSlots < cfg.maxConsumableSlots;
                case "O02": return s.itemDiscount < cfg.maxItemDiscount;
                case "O03": return PermanentCount(s) < cfg.maxPermanentDice && s.dice.Count < cfg.maxActiveDice;
                case "O04": return PermanentCount(s) > 1;
                case "O05": return s.controllerOfferPurchases < cfg.shop.maxOfferExpansionPurchases && ControllerOfferCount(s) < cfg.shop.maxControllerOffers;
                case "O06": return s.consumableOfferPurchases < cfg.shop.maxOfferExpansionPurchases && ConsumableOfferCount(s) < cfg.shop.maxConsumableOffers;
                case "O07": return !s.freeFirstRefreshOwned;
                case "O08": return s.controllerSlots < SetMaxSlots(s); // v1.1.6 (RULES_DELTA 9.1-g): the run's starting set caps the slots
                // v1.0: O09 rerolls the boss of the cycle that contains the next stage; O10 raises the interest cap; O11 enchants.
                case "O09":
                {
                    int next = s.stage.stageIndex + 1;
                    // v1.1.6 (RULES_DELTA 10.3-c, A24): in endless mode it rerolls the next stage's group within its round and
                    // cannot be bought when the round has nothing else left (its last group).
                    if (!StageTable.IsMain(cfg, next)) return s.endless && next <= StageTable.MaxEndlessIndex(cfg) && EndlessBribeCandidates(s, next).Length > 0;
                    return ModifierPool(StageTable.CycleOf(next), s.cycles.Select(c => c.modifierId)).Length > 0;
                }
                case "O10": return s.interestCapPurchases < cfg.maxInterestPrincipalPurchases;
                case "O11": return ManyEnchantments(s) ? s.controllers.Any(c => ControllerRules.MissingEnchantments(cfg, c).Length > 0) : s.controllers.Any(c => c.enchantmentId == "none"); // v1.1.6 (11-d)
                default: return false;
            }
        }

        private bool UpgradeTargetLegal(DieInstance die, FaceState face, string id)
        {
            if (die == null || die.lifetime != "permanent") return false;
            if (id == "U05") return !die.isGlass;
            if (face == null) return false;
            switch (id)
            {
                case "U01": return face.texture != "smooth";
                case "U02": return face.texture != "rough";
                case "U03": return face.baseColor != "red";
                case "U04": return face.baseColor != "blue";
                case "U06": return !face.isGold;
                // v1.1.3 (RULES_DELTA 5): U07 is retired and never a legal upgrade.
                // v1.0
                case "U08": return face.permanentPip < cfg.MaxPip(die); // v1.1.7 (2.2-a): 6 or 8, by the die's kind
                case "U09": return face.permanentPip > cfg.minPipValue;
                case "U10": return face.baseWeight < cfg.maxFaceWeight;
                case "U11": { var opposite = die.faces.First(f => f.faceId == cfg.Opposite(face.faceId)); return opposite.permanentPip != face.permanentPip || opposite.baseColor != face.baseColor; }
                default: return false;
            }
        }

        private bool HasUpgradeTarget(RunState s, string id)
        {
            return s.dice.Any(d => d.lifetime == "permanent" && (id == "U05" ? !d.isGlass : d.faces.Any(f => UpgradeTargetLegal(d, f, id))));
        }

        public bool IsUpgradeTargetLegal(string contentId, string dieId, string faceId)
        {
            lock (gate)
            {
                if (state == null) return false;
                var d = state.dice.FirstOrDefault(x => x.dieId == dieId);
                return UpgradeTargetLegal(d, d == null ? null : d.faces.FirstOrDefault(f => f.faceId == faceId), contentId);
            }
        }

        public string PurchaseError(string offerId, string dieId = null, string faceId = null)
        {
            lock (gate)
            {
                try { Check(state != null, "没有活动挑战。"); ValidatePurchase(state, offerId, dieId, FaceIds(faceId, null)); return null; }
                catch (RuleViolation e) { return e.Message; }
            }
        }
        /// <summary>v1.1.1: the same check for a die upgrade offer applied to one or two faces of a die (none for U05).</summary>
        public string PurchaseErrorForFaces(string offerId, string dieId, string[] faceIds)
        {
            lock (gate)
            {
                try { Check(state != null, "没有活动挑战。"); ValidatePurchase(state, offerId, dieId, FaceIds(null, faceIds)); return null; }
                catch (RuleViolation e) { return e.Message; }
            }
        }

        /// <summary>
        /// v1.1.1 section 12.1: the faces of a die upgrade command. The old single targetFaceId means a one-element
        /// array; giving both with different content is rejected.
        /// </summary>
        private static string[] FaceIds(string single, string[] many)
        {
            var list = many ?? Array.Empty<string>();
            Check(list.All(f => !string.IsNullOrEmpty(f)), UpgradeTargetRejected);
            if (string.IsNullOrEmpty(single)) return list.ToArray();
            Check(list.Length == 0 || (list.Length == 1 && list[0] == single), UpgradeFacesInconsistent);
            return new[] { single };
        }

        /// <summary>
        /// v1.1.1 section 7.1: the target of one die upgrade, shared by the shelf, the self-selected upgrade, gifts and
        /// loot. A per-face upgrade takes 1 to maxSelectableFaces different faces of one permanent die, each legal in
        /// the state before anything is applied; U05 takes a die and no face; U11 takes one source face. The whole
        /// request is checked before anything is applied.
        /// </summary>
        private void CheckUpgradeTargets(RunState s, string upgradeId, string dieId, string[] faceIds)
        {
            var definition = cfg.diceUpgrades.FirstOrDefault(u => u.id == upgradeId); Check(definition != null, UnknownDieUpgrade);
            var die = s.dice.FirstOrDefault(x => x.dieId == dieId);
            if (definition.maxSelectableFaces <= 0) { Check(faceIds.Length == 0, UpgradeTakesWholeDie); Check(UpgradeTargetLegal(die, null, upgradeId), UpgradeTargetRejected); return; }
            Check(faceIds.Length >= 1 && faceIds.Length <= definition.maxSelectableFaces, definition.maxSelectableFaces == 1 ? UpgradeSingleFaceOnly : UpgradeFaceCountRejected);
            Check(faceIds.Distinct(StringComparer.Ordinal).Count() == faceIds.Length, UpgradeFaceCountRejected);
            foreach (string faceId in faceIds) Check(UpgradeTargetLegal(die, die == null ? null : die.faces.FirstOrDefault(f => f.faceId == faceId), upgradeId), UpgradeTargetRejected);
        }

        private ShopOffer ValidatePurchase(RunState s, string offerId, string dieId, string[] faceIds)
        {
            RequirePhase(s, "Shop");
            var offer = s.shop.offers.FirstOrDefault(x => x.offerId == offerId);
            Check(offer != null && !offer.sold, "商品不存在或已售罄。");
            var group = GroupOf(s, offer);
            if (offer.groupId != "LOOT") RequireLootResolved(s); // v1.1: boss loot first
            if (!string.IsNullOrEmpty(offer.groupId))
            {
                Check(group != null && !group.closed && group.picked < group.picks, "这一组已经领完。");
                Check(offer.category != "gold" || group.picked == 0, "已经领取过战利品，不能再折现。");
            }
            Check(s.gold >= OfferPrice(s, offer), "金币不足。");
            switch (offer.category)
            {
                case "controller":
                    // v1.1: a same-name copy is simply one more card; nothing is replaced or traded in, so the limits are
                    // checked on the current equipment plus the new card.
                    Check(offer.controller != null && offer.controller.definitionId == offer.contentId, "卡牌报价实例无效。");
                    // v1.1.6 (RULES_DELTA 3-f): a card that merges at once leaves the row one card shorter than it was, so
                    // neither the slots nor the total are checked for it; any other card is limited as before.
                    var equipment = s.controllers.Concat(new[] { offer.controller }).ToArray();
                    Check(WouldMerge(s, offer.contentId) || (equipment.Length <= cfg.maxControllerInstances && ControllerRules.OrdinaryUsed(equipment, cfg) <= s.controllerSlots), "普通卡牌栏位或总张数已满，可先出售卡牌。");
                    Check(ControllerRules.IsEnchantmentLegal(offer.contentId, offer.controller.enchantmentId, cfg), "卡牌附魔不合法。");
                    // v1.1.1 section 9.3: a live offer of a unique multiplier card is checked again against what is held
                    // now. The offer stays; it can be taken once the held copy is sold.
                    Check(!ControllerRules.OwnsUniqueController(s.controllers, offer.contentId, cfg), UniqueControllerOwned);
                    break;
                case "consumable": Check(s.inventory.Count < s.consumableSlots, "道具栏位已满，可先出售道具。"); break;
                case "hand_upgrade": Check(IsHandLegal(s, offer.contentId), "牌型已满级，或当前容量/永久骰数量不足。"); break;
                case "die_upgrade": CheckUpgradeTargets(s, offer.contentId, dieId, faceIds); break;
                // v1.1.3 (RULES_DELTA 4): with a target the new die replaces that permanent die; without one there must be room.
                case "new_die":
                    Check(offer.die != null, NewDieUnavailable);
                    if (string.IsNullOrEmpty(dieId)) Check(ServiceLegal(s, "O03"), NewDieNeedsReplacement);
                    else Check(s.dice.Any(x => x.dieId == dieId && x.lifetime == "permanent"), "请选择要替换的永久骰子。");
                    break;
                case "service":
                    Check(ServiceLegal(s, offer.contentId), ServiceUnavailable);
                    if (offer.contentId == "O04") Check(s.dice.Any(x => x.dieId == dieId && x.lifetime == "permanent"), "请选择永久骰子。");
                    break;
                case "gold": Check(group != null && offer.contentId == "GOLD", "折现报价无效。"); break;
                // v1.1.6 (RULES_DELTA 4-d): the card is still held, alive and one-star when it is claimed (unique or not).
                case DiamondUpgradeCategory:
                    Check(group != null && group.groupId == "LOOT" && group.kind == GameConfig.DiamondLootKindId
                        && s.controllers.Any(c => c.instanceId == offer.targetInstanceId && c.alive && c.star == 1 && c.definitionId == offer.contentId), DiamondUpgradeRejected);
                    break;
                default: throw new RuleViolation("未知商品类型。");
            }
            return offer;
        }

        private void Buy(RunState s, SessionCommand command)
        {
            // Only a die upgrade reads the face array; any other purchase keeps its old target fields untouched.
            var targetOffer = s.shop == null ? null : s.shop.offers.FirstOrDefault(x => x.offerId == command.offerId);
            var faces = targetOffer != null && targetOffer.category == "die_upgrade" ? FaceIds(command.targetFaceId, command.targetFaceIds) : Array.Empty<string>();
            var offer = ValidatePurchase(s, command.offerId, command.targetDieId, faces);
            long price = OfferPrice(s, offer); // Freeze before a discount purchase changes it.
            s.gold = checked(s.gold - price);
            switch (offer.category)
            {
                case "controller":
                    // v1.1: the new card is appended as its own instance; an owned same-name card stays where it is.
                    // v1.1.1 section 5: the card keeps the catch-up fixed on its offer and starts with no grown part.
                    var acquired = offer.controller.Clone(); acquired.state = new ControllerDynamicState { growthCatchup = offer.controller.state == null ? 0 : offer.controller.state.growthCatchup }; acquired.alive = true;
                    if (acquired.definitionId == "C45")
                    {
                        var effect = new GameRng(s.effectRngState); var trace = DrawRaw(s, effect, "effect", "C45Acquire", acquired.instanceId, 2);
                        acquired.state.activeColor = trace.rawValue = trace.appliedValue = trace.rawTicket == 0 ? "red" : "blue";
                        s.effectRngState = effect.State;
                    }
                    // v1.1: remember what was paid; a free loot claim is not a purchase and keeps its ordinary resale.
                    // v1.1.6 (RULES_DELTA 3): the card is given through the one entry that also checks the merge.
                    GrantController(s, acquired, Shelf(offer) ? price : -1);
                    break;
                case "consumable": s.inventory.Add(NewOwnedItem(s, offer.contentId)); break;
                case "hand_upgrade":
                    {
                        // v1.0: a free loot upgrade can grant several levels at once, never past the cap.
                        var entry = s.handLevels.Concat(s.colorLevels).First(x => x.handId == offer.contentId); bool isColor = cfg.colorDefinitions.Any(c => c.id == offer.contentId);
                        int applied = Math.Min(Math.Max(1, offer.levels), (isColor ? cfg.maxColorLevel : cfg.Hand(offer.contentId).maxLevel) - entry.level);
                        entry.level = checked(entry.level + applied); Grow(s, "C61", checked((long)cfg.Controller("C61").parameters.growthEvent * applied)); break;
                    }
                case "gold":
                    s.gold = checked(s.gold + offer.basePrice);
                    s.lastEffects.Add(new EffectRecord { kind = "LootGold", sourceId = GroupOf(s, offer)?.kind, newValue = offer.basePrice }); break;
                // v1.1.6 (RULES_DELTA 4-d): the chosen card becomes a diamond where it stands; its place, enchantments and
                // state stay as they are. Nothing is drawn.
                case DiamondUpgradeCategory:
                    {
                        var card = s.controllers.First(c => c.instanceId == offer.targetInstanceId); card.star = 2;
                        s.lastEffects.Add(new EffectRecord { kind = "ControllerDiamondUpgraded", sourceId = card.definitionId, detail = card.instanceId, oldValue = 1, newValue = 2 }); break;
                    }
                case "new_die":
                    // v1.1.3 (RULES_DELTA 4): a replaced die leaves first (no refund, not a sale); the new die takes a new serial.
                    if (!string.IsNullOrEmpty(command.targetDieId))
                    {
                        s.dice.RemoveAll(x => x.dieId == command.targetDieId);
                        s.lastEffects.Add(new EffectRecord { kind = "DieReplaced", sourceId = offer.contentId, dieId = command.targetDieId, detail = offer.offerId });
                    }
                    var d = offer.die.Clone(); d.createdSerial = s.nextDieSerial++; d.dieId = "D" + d.createdSerial.ToString("D3");
                    d.lifetime = "permanent"; d.createdStageId = ""; s.dice.Add(d);
                    s.lastEffects.Add(new EffectRecord { kind = "DieAdded", sourceId = "O03", dieId = d.dieId }); break;
                case "service":
                    if (offer.contentId == "O01") s.consumableSlots++;
                    else if (offer.contentId == "O02") s.itemDiscount++;
                    else if (offer.contentId == "O05" || offer.contentId == "O06")
                    {
                        var rng = new GameRng(s.shopRngState);
                        if (offer.contentId == "O05") { s.controllerOfferPurchases++; AppendControllers(s, rng, 1, false); }
                        else { s.consumableOfferPurchases++; AddUniformOffers(s, s.shop, rng, cfg.consumables.Select(x => x.id), 1, "consumable", id => cfg.Consumable(id).baseBuyPrice); }
                        s.shopRngState = rng.State;
                    }
                    else if (offer.contentId == "O07") s.freeFirstRefreshOwned = true;
                    else if (offer.contentId == "O08") { s.controllerSlots++; s.controllerSlotPurchases++; s.lastEffects.Add(new EffectRecord { kind = "ControllerSlotAdded", sourceId = "O08", oldValue = s.controllerSlots - 1, newValue = s.controllerSlots }); }
                    else if (offer.contentId == "O04") { s.dice.RemoveAll(x => x.dieId == command.targetDieId); s.lastEffects.Add(new EffectRecord { kind = "DieRemoved", sourceId = "O04", dieId = command.targetDieId }); }
                    else if (offer.contentId == "O09" && !StageTable.IsMain(cfg, s.stage.stageIndex + 1)) BribeEndlessBoss(s); // v1.1.6 (10.3-c)
                    else if (offer.contentId == "O09")
                    {
                        int cycle = StageTable.CycleOf(s.stage.stageIndex + 1) - 1; var stageRng = new GameRng(s.stageRngState); string before = s.cycles[cycle].modifierId;
                        s.cycles[cycle].modifierId = DrawModifier(s, stageRng, cycle + 1, s.cycles.Select(c => c.modifierId)); s.stageRngState = stageRng.State; s.bossRerolls++;
                        s.lastEffects.Add(new EffectRecord { kind = "BossRerolled", sourceId = "O09", detail = before + ":" + s.cycles[cycle].modifierId, newValue = cycle + 1 });
                    }
                    else if (offer.contentId == "O10")
                    {
                        s.interestCapPurchases++;
                        long maxInterest = InterestOnPrincipal(InterestPrincipalCap(s), Sources(s).Count(a => a.abilityId == "C01"));
                        // Earlier saves record only the base plus purchased principal in newValue.
                        // Capture the effective maximum here while the purchased run's equipment is still known.
                        s.lastEffects.Add(new EffectRecord { kind = "InterestCapRaised", sourceId = "O10",
                            newValue = checked(cfg.maxInterestPrincipal + (long)cfg.interestPrincipalStep * s.interestCapPurchases),
                            detail = maxInterest.ToString(System.Globalization.CultureInfo.InvariantCulture) });
                    }
                    else if (offer.contentId == "O11")
                    {
                        var effect = new GameRng(s.effectRngState); Check(EnchantRandomController(s, effect, "O11", null), "没有可以附魔的卡牌。");
                        s.effectRngState = effect.State; s.enchantTablePurchases++;
                    }
                    else throw new RuleViolation("服务不能以此方式购买。");
                    break;
                // v1.1.1 sections 5 and 7.1: one successful transaction grows C60 once, whether it changed one face, two
                // faces, a mirrored face or a whole die, and whether it was paid, a gift or loot.
                case "die_upgrade": ApplyUpgrades(s, offer.contentId, command.targetDieId, faces); Grow(s, "C60", cfg.Controller("C60").parameters.growthEvent); break;
            }
            offer.sold = true; offer.paidPrice = checked((int)price); // v1.1.5 (review F08): shown for the bought offer
            var taken = GroupOf(s, offer);
            if (taken != null) { taken.picked++; if (offer.category == "gold" || taken.picked >= taken.picks) taken.closed = true; }
            s.lastEffects.Add(new EffectRecord { kind = "Purchased", sourceId = offer.contentId, detail = offer.offerId, oldValue = price, newValue = s.gold });
        }

        /// <summary>v1.1.1 section 8: every way of getting an item (purchase, gift, loot, C110) creates it with the configured uses: 3 for a key ring, 1 otherwise.</summary>
        private OwnedItem NewOwnedItem(RunState s, string id) { return new OwnedItem { instanceId = "ITEM_" + (s.nextItemSerial++).ToString("D5"), contentId = id, usesRemaining = Math.Max(1, cfg.Consumable(id).initialUses) }; }

        /// <summary>
        /// v1.1.1 section 7.1: applies one upgrade to its already validated targets, face by face in ascending face id.
        /// A random transform draws once per face in that order from the effect stream.
        /// </summary>
        private void ApplyUpgrades(RunState s, string id, string dieId, string[] faceIds)
        {
            if (faceIds.Length == 0) { ApplyUpgrade(s, id, dieId, null); return; }
            foreach (string faceId in faceIds.OrderBy(x => x, StringComparer.Ordinal)) ApplyUpgrade(s, id, dieId, faceId);
        }

        /// <summary>
        /// v1.1.1 section 9.2: the self-selected die upgrade. Any of U01-U11 with a legal target, at most
        /// selfDieUpgradeLimit successful ones per shop, for the shelf price plus the premium. It draws nothing from the
        /// shop stream; a random transform still uses the effect stream. A rejection changes nothing.
        /// </summary>
        private void CustomDieUpgrade(RunState s, SessionCommand command)
        {
            var faces = FaceIds(command.targetFaceId, command.targetFaceIds);
            ValidateCustomUpgrade(s, command.upgradeId, command.targetDieId, faces);
            int price = CustomUpgradePrice(s, command.upgradeId);
            s.gold = checked(s.gold - price); ApplyUpgrades(s, command.upgradeId, command.targetDieId, faces);
            s.shop.selfDieUpgradeUsed = checked(s.shop.selfDieUpgradeUsed + 1); Grow(s, "C60", cfg.Controller("C60").parameters.growthEvent);
            s.lastEffects.Add(new EffectRecord { kind = "CustomDieUpgraded", sourceId = command.upgradeId, dieId = command.targetDieId, detail = string.Join(",", faces.OrderBy(x => x, StringComparer.Ordinal)), oldValue = price, newValue = s.shop.selfDieUpgradeUsed });
        }
        /// <summary>Everything about a self-selected upgrade that does not depend on the target.</summary>
        private void ValidateCustomUpgradeOffer(RunState s, string upgradeId)
        {
            RequirePhase(s, "Shop"); RequireLootResolved(s);
            Check(s.shop != null && cfg.diceUpgrades.Any(u => u.id == upgradeId), UnknownDieUpgrade);
            Check(s.shop.selfDieUpgradeUsed < cfg.shop.selfDieUpgradeLimit, SelfDieUpgradeLimitReached);
            Check(s.gold >= CustomUpgradePrice(s, upgradeId), "金币不足。");
        }
        private void ValidateCustomUpgrade(RunState s, string upgradeId, string dieId, string[] faceIds)
        {
            ValidateCustomUpgradeOffer(s, upgradeId); CheckUpgradeTargets(s, upgradeId, dieId, faceIds);
        }

        // ---- v1.1.1 quotes for the interface and the simulator (sections 3.1, 7.1, 9.2, 9.3) ----
        /// <summary>Self-selected die upgrades still allowed in the open shop (0 outside a shop).</summary>
        public int CustomDieUpgradesRemaining { get { lock (gate) return CustomRemaining(state); } }
        public int CustomDieUpgradesRemainingIn(RunState view) { lock (gate) return CustomRemaining(view); }
        private int CustomRemaining(RunState s) => s == null || s.phase != "Shop" || s.shop == null ? 0 : Math.Max(0, cfg.shop.selfDieUpgradeLimit - s.shop.selfDieUpgradeUsed);
        /// <summary>The price of a self-selected die upgrade right now (premium and C98 included).</summary>
        public int GetCustomDieUpgradePrice(string upgradeId) { lock (gate) { Check(state != null && cfg.diceUpgrades.Any(u => u.id == upgradeId), UnknownDieUpgrade); return CustomUpgradePrice(state, upgradeId); } }
        /// <summary>
        /// The self-selected list of the open shop: every die upgrade in id order with its live price, how many faces it
        /// takes, whether any die has a legal target, and why it cannot be bought at all right now (null when it can).
        /// Empty outside a shop.
        /// </summary>
        public DieUpgradeOption[] CustomDieUpgradeOptions()
        {
            lock (gate)
            {
                if (state == null || state.phase != "Shop" || state.shop == null) return Array.Empty<DieUpgradeOption>();
                return cfg.diceUpgrades.OrderBy(u => u.id, StringComparer.Ordinal).Select(u =>
                {
                    var option = new DieUpgradeOption { upgradeId = u.id, price = CustomUpgradePrice(state, u.id), maxSelectableFaces = u.maxSelectableFaces, hasTarget = HasUpgradeTarget(state, u.id) };
                    try { ValidateCustomUpgradeOffer(state, u.id); Check(option.hasTarget, UpgradeTargetRejected); } catch (RuleViolation e) { option.error = e.Message; }
                    return option;
                }).ToArray();
            }
        }
        /// <summary>Why this self-selected upgrade on these targets would be rejected; null when it would be accepted.</summary>
        public string CustomDieUpgradeError(string upgradeId, string dieId, string[] faceIds)
        {
            lock (gate)
            {
                try { Check(state != null, "没有活动挑战。"); ValidateCustomUpgrade(state, upgradeId, dieId, FaceIds(null, faceIds)); return null; }
                catch (RuleViolation e) { return e.Message; }
            }
        }
        /// <summary>How many faces of one die an upgrade takes: 0 = the whole die (U05), 1 (U11) or 2.</summary>
        public int MaxSelectableFaces(string upgradeId) { lock (gate) { var u = cfg.diceUpgrades.FirstOrDefault(x => x.id == upgradeId); Check(u != null, UnknownDieUpgrade); return u.maxSelectableFaces; } }
        /// <summary>
        /// The faces of this die an upgrade may be applied to, in face id order (shelf, self-selected, gift and loot
        /// share the rule). Empty for a die that is not permanent, for an unknown die and for U05, which takes no face:
        /// ask <see cref="IsUpgradeTargetLegal"/> with a null face for it.
        /// </summary>
        public string[] LegalUpgradeFaces(string upgradeId, string dieId)
        {
            lock (gate)
            {
                var d = state == null ? null : state.dice.FirstOrDefault(x => x.dieId == dieId); var u = cfg.diceUpgrades.FirstOrDefault(x => x.id == upgradeId);
                if (d == null || u == null || u.maxSelectableFaces <= 0) return Array.Empty<string>();
                return d.faces.Where(f => UpgradeTargetLegal(d, f, upgradeId)).Select(f => f.faceId).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            }
        }
        /// <summary>Section 9.3: this card is one of the unique multiplier cards and a copy is held, so shops and loot filter it out and a live offer of it is refused.</summary>
        public bool IsUniqueControllerHeld(string definitionId) { lock (gate) return state != null && ControllerRules.OwnsUniqueController(state.controllers, definitionId, cfg); }
        public bool IsUniqueControllerHeldIn(RunState view, string definitionId) { lock (gate) return view != null && ControllerRules.OwnsUniqueController(view.controllers, definitionId, cfg); }
        /// <summary>Section 3.1: what one level of this hand or colour costs now: base price + current level x step, plus the premium for a self study.</summary>
        public int GetHandUpgradePrice(string handId, bool selfStudy) { lock (gate) { Check(state != null && state.handLevels.Concat(state.colorLevels).Any(x => x.handId == handId), "牌型无效。"); return HandPrice(state, handId, selfStudy); } }
        /// <summary>The cycle of the shop that is open or would open after the current stage (1-8).</summary>
        public int ShopCycleIn(RunState view) { lock (gate) { Check(view != null && view.stage != null, "没有活动挑战。"); return ShopCycle(view); } }

        private void ApplyUpgrade(RunState s, string id, string dieId, string faceId)
        {
            var d = FindDie(s, dieId); var f = d.faces.FirstOrDefault(x => x.faceId == faceId);
            switch (id)
            {
                case "U01": f.texture = "smooth"; break;
                case "U02": f.texture = "rough"; break;
                case "U03": f.baseColor = "red"; break;
                case "U04": f.baseColor = "blue"; break;
                case "U05": d.isGlass = true; break;
                // v1.1.1 section 7.2: gilding goes through the one shared entry (weight +1 up to the cap).
                // It counts the die revision itself, so the common increment below is undone for it.
                case "U06": if (GildFace(s, d, f, "U06")) d.dataRevision--; break;
                // v1.0
                case "U08": case "U09":
                    {
                        int before = f.permanentPip; f.permanentPip = before + (id == "U08" ? 1 : -1);
                        s.lastEffects.Add(new EffectRecord { kind = "FaceValueChanged", sourceId = id, dieId = dieId, faceId = faceId, oldValue = before, newValue = f.permanentPip }); break;
                    }
                case "U10":
                    {
                        int before = f.baseWeight; f.baseWeight = before + 1;
                        s.lastEffects.Add(new EffectRecord { kind = "FaceChanged", sourceId = id, dieId = dieId, faceId = faceId, detail = "weightDelta", oldValue = before, newValue = f.baseWeight }); break;
                    }
                case "U11":
                    {
                        var opposite = d.faces.First(x => x.faceId == cfg.Opposite(faceId)); int before = opposite.permanentPip;
                        opposite.permanentPip = f.permanentPip; opposite.baseColor = f.baseColor;
                        s.lastEffects.Add(new EffectRecord { kind = "FaceMirrored", sourceId = id, dieId = dieId, faceId = opposite.faceId, detail = f.baseColor, oldValue = before, newValue = opposite.permanentPip }); break;
                    }
                default: throw new RuleViolation(UnknownDieUpgrade);
            }
            d.dataRevision++;
            s.lastEffects.Add(new EffectRecord { kind = "DieUpgraded", sourceId = id, dieId = dieId, faceId = faceId });
        }

        private void Study(RunState s, string handId)
        {
            RequirePhase(s, "Shop"); RequireLootResolved(s);
            Check(s.shop.selfStudyUsed < cfg.shop.selfStudyLimit, SelfStudyLimitReached);
            Check(IsHandLegal(s, handId), "牌型已满级，或当前容量/永久骰数量不足。");
            int price = HandPrice(s, handId, true); Check(s.gold >= price, "金币不足。");
            s.gold = checked(s.gold - price); s.handLevels.Concat(s.colorLevels).First(x => x.handId == handId).level++; s.shop.selfStudyUsed++; Grow(s, "C61", cfg.Controller("C61").parameters.growthEvent);
            s.lastEffects.Add(new EffectRecord { kind = "HandStudied", sourceId = handId, oldValue = price, newValue = Level(s, handId) });
        }

        private void GrowTurnover(RunState s, string[] beforeIds)
        {
            // v0.8: at most maxGrowthPerShop growth events per shop, so buying and reselling cheap cards cannot farm it.
            int cap = cfg.Controller("C51").parameters.maxGrowthPerShop;
            if (cap > 0 && s.shop != null && s.shop.turnoverGrowthCount >= cap) return;
            int grown = 0;
            foreach (var c in s.controllers.Where(c => c.definitionId == "C51" && beforeIds.Contains(c.instanceId)))
            {
                // v1.1.1 section 5 (reviewed by W3b-1 against the C51 row): the first card sale of a shop that has a real
                // C51 to receive it grows every real C51 held both before and after the sale by growthEvent hundredths,
                // kept in `growth` (turnoverUnits2 is no longer read). The sold instance itself never grows; selling an
                // item, a self-destruction or a sale without a receiver does not use up the shop's allowance.
                long before = c.state.growth; c.state.growth = checked(before + cfg.Controller("C51").parameters.growthEvent);
                s.lastEffects.Add(new EffectRecord { kind = "TurnoverGrown", sourceId = "C51", detail = c.instanceId, oldValue = before, newValue = c.state.growth });
                grown++;
            }
            if (grown > 0 && s.shop != null) s.shop.turnoverGrowthCount = checked(s.shop.turnoverGrowthCount + 1);
            RiseWithOthers(s, grown); // v1.2 (RULES_DELTA 3.7-b)
        }

        /// <summary>
        /// v1.1.3 (RULES_DELTA 6.2): the first card sale of a shop that has a real altar (C100) to receive it grows every
        /// real altar held both before and after the sale by the sold card's base buy price x growthEvent hundredths
        /// (enchantment premium not counted). Like C51, a sale without a receiver does not use up the shop's growth;
        /// selling the altar itself, a self-destruction or a replaced die is not a receiving sale.
        /// </summary>
        private void GrowAltars(RunState s, string[] beforeIds, string soldDefinitionId, int soldStar)
        {
            if (s.shop == null || s.shop.altarGrowthCount >= 1) return;
            long step = ControllerRules.AltarGrowthStep(cfg, soldDefinitionId, soldStar); int grown = 0; // v1.1.6 (2.6-b): a sold diamond counts three base prices
            if (step == 0) return; // selling an altar (W4-10) is not a receiving sale and keeps the shop's growth
            foreach (var c in s.controllers.Where(c => c.definitionId == "C100" && beforeIds.Contains(c.instanceId)))
            {
                long before = c.state.growth; c.state.growth = checked(before + step);
                s.lastEffects.Add(new EffectRecord { kind = "AltarGrown", sourceId = "C100", detail = c.instanceId + ":" + soldDefinitionId, oldValue = before, newValue = c.state.growth });
                grown++;
            }
            if (grown > 0) s.shop.altarGrowthCount = 1;
            RiseWithOthers(s, grown); // v1.2 (RULES_DELTA 3.7-b)
        }

        private void Sell(RunState s, string instanceId)
        {
            RequirePhase(s, "Shop");
            var c = s.controllers.FirstOrDefault(x => x.instanceId == instanceId);
            var item = s.inventory.FirstOrDefault(x => x.instanceId == instanceId);
            Check(c != null || item != null, "该物品不存在、已售出或已消耗。");
            long sellPrice;
            string contentId; var kings = RecycleBonusSources(s, c); // v1.1.6 (2.6-e): read before the card leaves
            if (c != null) {
                var oldTurnover = s.controllers.Where(x => x.definitionId == "C51").Select(x => x.instanceId).ToArray();
                var oldAltars = s.controllers.Where(x => x.definitionId == "C100").Select(x => x.instanceId).ToArray();
                sellPrice = SalePrice(s, c); contentId = c.contentId; s.controllers.Remove(c); s.shop.acquiredControllerIds.Remove(c.instanceId);
                s.shop.paidControllerPrices.RemoveAll(p => p.instanceId == c.instanceId); s.shop.mergedSaleCaps.RemoveAll(p => p.instanceId == c.instanceId); // v1.1.6 (2.6-d)
                GrowTurnover(s, oldTurnover); GrowAltars(s, oldAltars, c.definitionId, c.star);
            }
            else { s.inventory.Remove(item); sellPrice = cfg.consumableSellPrice; contentId = item.contentId; }
            s.gold = checked(s.gold + sellPrice);
            s.lastEffects.Add(new EffectRecord { kind = "Sold", sourceId = contentId, detail = instanceId, newValue = sellPrice });
            // v1.1.6 (RULES_DELTA 2.6-e): each diamond C140 other than the sold card pays its gold, entered apart from the price.
            foreach (var king in kings)
            {
                long bonus = ControllerRules.RecycleBonus(cfg, new[] { king }, false); s.gold = checked(s.gold + bonus);
                s.lastEffects.Add(new EffectRecord { kind = RecycleBonusEffect, sourceId = "C140", detail = king.emitterId + ":" + instanceId, newValue = bonus });
            }
            if (c != null) SyncDiamondLoot(s); // v1.1.6 (RULES_DELTA 4-d): the candidates follow what is held
        }
    }
}
