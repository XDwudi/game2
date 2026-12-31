using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace DiceCraft.Core
{
    public sealed partial class GameConfig
    {
        public EnchantmentDefinition Enchantment(string id) => Required(enchantments, d => d.id, id);
        public ControllerDefinition Controller(string id) => Required(controllers, d => d.id, id);
        public HandDefinition Hand(string id) => Required(handDefinitions, d => d.id, id);
        public ColorDefinition Color(string id) => Required(colorDefinitions, d => d.id, id);
        public ConsumableDefinition Consumable(string id) => Required(consumables, d => d.id, id);
        public ServiceDefinition Service(string id) => Required(services, d => d.id, id);
        public DieUpgradeDefinition Upgrade(string id) => Required(diceUpgrades, d => d.id, id);
        public BossModifierDefinition Modifier(string id) => Required(bossModifiers, d => d.id, id);
        public LootKindDefinition Loot(string id) => Required(lootKinds, d => d.id, id);
        /// <summary>v1.1.5 (RULES_DELTA 8): the difficulty a run uses when none is named (new players, old commands).</summary>
        public const string DefaultDifficultyId = "D1";
        public DifficultyDefinition Difficulty(string id) => Required(difficulties, d => d.id, string.IsNullOrEmpty(id) ? DefaultDifficultyId : id);
        /// <summary>v1.1.6 (RULES_DELTA 9.1-a): the starting set a run uses when none is named (old commands, practice).</summary>
        public const string StandardSetId = "std";
        /// <summary>v1.1.7 (RULES_DELTA 4, 4-a): the seven starting sets in the order of the rules text; the configuration lists
        /// exactly these, in this order. The formal record reads its per-set entries by these ids (v116 9.3-c, 9.3-e); the
        /// entries of `blue` and `crowd` are kept as unknown sets (4-e).</summary>
        public static readonly string[] StartingSetIds = { "std", "red", "elite", "ladder", "pairs", "gold", "oct" };
        /// <summary>v1.1.6 (RULES_DELTA 9.1): a starting set by id; empty means the standard set.</summary>
        public StartingSetDefinition StartingSet(string id) => Required(startingSets, s => s.id, string.IsNullOrEmpty(id) ? StandardSetId : id);
        /// <summary>v1.1.6: whether a set id is one the configuration knows (empty counts as the standard set).</summary>
        public bool IsStartingSet(string id) => string.IsNullOrEmpty(id) || (startingSets != null && startingSets.Any(s => s != null && s.id == id));
        /// <summary>v1.1.6 (RULES_DELTA 9.2): the starting level of a colour in a set (0 for a colour the set does not raise).</summary>
        public int StartingColorLevel(StartingSetDefinition set, string colorId)
            => set == null || set.colorLevels == null ? 0 : colorId == "all_blue" ? set.colorLevels.all_blue : colorId == "all_red" ? set.colorLevels.all_red : 0;
        /// <summary>v1.1.5: the normal target of stage `stageIndex` (0-based) at `difficultyId`; the only source of targets.</summary>
        public string StageNormalTarget(string difficultyId, int stageIndex) => Difficulty(difficultyId).normalTargets[stageIndex];
        /// <summary>v1.1.5: the risk (pressure challenge) target = normal x 1.5, or null on a stage without a challenge.</summary>
        public string StageRiskTarget(string difficultyId, int stageIndex)
            => stages[stageIndex].riskEnabled ? ExactScoreMath.SaveDecimal(ExactScoreMath.Parse(StageNormalTarget(difficultyId, stageIndex)) * 3 / 2) : null;
        // v1.1.2 (RULES_DELTA 3.5): MustFill, TaxPerDie, NoReward, GrowthFreeze, NoStraight, SealEven, SealLow, SealBlue,
        // SealFirst, LoseHalfGold, HandDowngrade, DisableLeftmost, DisableRarity and PipsOnly are no longer rules.
        public static readonly string[] ModifierEffects = { "SealOdd", "SealHigh", "SealRed", "SealHighest", "SealAlternate", "SmallHandsOnly", "NoRepeatHand", "HandHalf", "ZeroLevels", "LevelsDown", "NoRed", "NoBlue", "FirstHalf", "LaterHalf", "GrowthHalf", "EnchantSilence", "RollsDelta", "RollsFixed", "SubmissionsDelta", "CapacityDelta", "TargetPercent", "NoItems", "TollPerRoll", "DisableRandomPerHand", "MultiplierHalf", "BestHandOnly", "BaseAddHalf", "PipFlip" };
        private static readonly string[] RemovedModifierIds = { "B01", "B03", "B04", "B07", "B08", "B14", "B15", "B18", "B23" };
        // v1.1.3 (RULES_DELTA 5): U07 is no longer offered anywhere.
        private static readonly string[] RemovedUpgradeIds = { "U07" };
        private static T Required<T>(T[] entries, Func<T, string> key, string id)
        {
            if (entries == null) throw new InvalidOperationException("Configuration is not loaded.");
            foreach (T entry in entries) if (key(entry) == id) return entry;
            throw new ArgumentException("Unknown configured ID: " + id, nameof(id));
        }
        public static void ValidateJson(string json) => ConfigJsonContract.Validate(json);
        /// <summary>Validate original schema, then translate only the numeric C11 object keys for JsonUtility.</summary>
        public static string PrepareJsonForUnity(string json)
        {
            ValidateJson(json);
            json = ConfigJsonContract.WrapStartingSetDice(json); // v1.1.6 (RULES_DELTA 9)
            return Regex.Replace(json, "(\"requiredCounts\"\\s*:\\s*\\{)([^{}]*)(\\})", m => m.Groups[1].Value + Regex.Replace(m.Groups[2].Value, "\"([23])\"(?=\\s*:)", x => "\"pip" + x.Groups[1].Value + "\"") + m.Groups[3].Value);
        }
        // p1.1.1 name lists (docs/specs/v111/RULES_DELTA.md 4.5, 5, 6 and 9.3). Changing one of them is a rule change.
        // v1.1.3 (RULES_DELTA 6): C78 and C79 retired, C157 and C158 added; five cards join the unique list.
        // v1.1.6 (RULES_DELTA 5-a): C74, C82, C86 and C149 join the unique list (29 cards, in the order the generator writes).
        private static readonly string[] RemovedIds = { "C04", "C16", "C23", "C90", "C128", "C145", "C78", "C79" };
        private static readonly string[] CultivationIds = { "C07", "C15", "C26", "C36", "C37", "C38", "C115", "C117", "C118", "C119", "C120", "C121", "C122", "C123", "C124", "C126", "C127" };
        private static readonly string[] UniqueIds = { "C02", "C09", "C31", "C33", "C41", "C42", "C47", "C53", "C54", "C58", "C71", "C87", "C89", "C100", "C101", "C103", "C125", "C130", "C138", "C142", "C151", "C155", "C157", "C158", "C159", "C74", "C82", "C86", "C149" };
        private static readonly string[] AdditiveGrowthIds = { "C51", "C56", "C57", "C60", "C61", "C129", "C132", "C134" };
        private static readonly string[] BaseGrowthIds = { "C55", "C59", "C62" };
        private static readonly string[] MultiplierGrowthIds = { "C54", "C58", "C100", "C125" };
        private static readonly string[] AdditiveBonusIds = { "C30", "C32", "C46", "C74", "C88", "C91", "C104", "C105", "C106" };
        // v1.1.5 (RULES_DELTA 6.1): growth kinds without a shop catch-up. Hand: the value joins the hand multiplier;
        // conditional: the value joins the additive zone while the card triggers; C135: base points per held item.
        private static readonly string[] HandGrowthIds = { "C11", "C81", "C83", "C84", "C85" };
        private static readonly string[] ConditionalGrowthIds = { "C08", "C14", "C18", "C28", "C40", "C75", "C77", "C102", "C144", "C148", "C153", "C156", "C161" };
        private static readonly string[] ItemBaseGrowthIds = { "C135" };
        private static readonly string[] ScoreMultiplierIds = { "C02", "C09", "C31", "C33", "C42", "C74", "C82", "C101", "C103", "C130", "C138", "C142", "C149", "C155", "C157" };
        public void Validate() => Validate(false);
        /// <summary>
        /// v1.1.6 (RULES_DELTA 13.1 A30): the control configuration of acceptance E07, for the replay test only. It is the
        /// release configuration with the p1.1.5 unique list (the first 25 names), the diamond upgrade at weight 0 with no
        /// guarantee window (0-0, 4-c); everything else is checked as for the release. The boomerang cap, the C151 values
        /// and the targets of the control stay within what the release check accepts. <see cref="Validate()"/> refuses it.
        /// </summary>
        internal void ValidateE07Control() => Validate(true);
        private void Validate(bool e07Control)
        {
            Check(configVersion == "p1.2.0" && saveSchemaVersion == 14, "Unsupported config/save version."); // v1.2 (RULES_DELTA 1-a)
            Check(unityMajorMinor == "6000.6" && blenderMajorMinor == "5.2", "Toolchain.");
            Check(initialDiceCount == 5 && initialGold == 0 && maxPermanentDice == 8 && maxTemporaryDice == 3 && maxActiveDice == 10, "Initial/dice limits.");
            Check(initialSubmitCapacity == 5 && maxSubmitCapacity == 8 && !purchasedDiceChangeCapacity, "Independent submit capacity.");
            Check(totalRollsPerHand == 3 && submissionsPerStage == 3 && bonusPerUnusedRoll == 3, "Budgets.");
            Check(initialControllerSlots == 5 && maxOrdinaryControllerSlots == 7 && controllerSlotPriceStep > 0 && maxControllerInstances == 10 && !slotlessConsumesBaseSlot, "Controller limits.");
            Check(initialConsumableSlots == 2 && maxConsumableSlots == 5 && minDiscountedItemPrice == 1 && maxItemDiscount == 3, "Consumable economy.");
            Check(baseControllerSellPrice == 1 && controllerSellDivisor >= 1 && consumableSellPrice == 1 && baseStageReward > 0 && riskStageReward > baseStageReward && goldPerUnusedSubmission >= 0, "Economy.");
            Check(interestDivisor > 0 && maxInterestPrincipal >= interestDivisor && maxInterestPrincipal % interestDivisor == 0 && interestPrincipalStep > 0 && interestPrincipalStep % interestDivisor == 0 && maxInterestPrincipalPurchases >= 0 && interestBalanceTiming == "finalize_before_rewards_after_all_submit_income", "Interest.");
            Check(minPipValue == 1 && maxPipValue == 6 && minStraightLength == 5 && maxHandLevel == 12 && maxColorLevel == 12, "Hand/pip limits.");
            Check(scoreStorage == "nonnegative_big_integer_decimal_string" && walletStorage == "checked_nonnegative_int64" && rounding == "single_final_floor", "Exact storage contract.");
            Check(probabilityUnits == 1000000 && probabilityRounding == "largest_remainder_face_id_tie" && allowZeroProbabilityAfterGroupTransfer, "Probability precision.");
            Check(smoothOppositeWeight100 > 0 && smoothOtherWeight100 > 0 && roughOppositeWeight100 > 0 && roughOtherWeight100 > 0 && temporaryPipBiasWeight100 > 0, "Probability weights.");
            Check(glassBreakPercent == 15 && glassContributionMultiplier == 3 && goldAdd100 == 50 && gildedFaceWeightDelta == 1 && maxFaceWeight == 5, "Glass/gold/weight.");
            Check(growthCatchupPerCycle != null && growthCatchupPerCycle.additive == 50 && growthCatchupPerCycle.@base == 6 && growthCatchupPerCycle.multiplier == 10, "Growth catch-up.");
            Check(cultivationFacesPerSaleBonus == 4 && cultivationMaxSaleBonus == 6, "Cultivation resale.");
            Check(diceDefinition != null && diceDefinition.id == "standard_d6" && diceDefinition.faces != null && diceDefinition.faces.Length == 6 && diceDefinition.faces.All(f => f != null), "Standard die.");
            ValidateDieKinds();
            ValidateFaces(DiceFactory.CreateStandard(this, 1).faces);
            ValidateIds(redRewards, r => r.count.ToString(), Enumerable.Range(0, 9).Select(i => i.ToString()).ToArray());
            Check(redRewards.OrderBy(r => r.count).Select(r => r.factor100).SequenceEqual(new[] { 100, 100, 100, 200, 300, 450, 600, 800, 1100 }), "Red rewards.");
            string[] hands = { "pair", "two_pair", "trips", "full_house", "three_pair", "quads", "two_trips", "five_kind", "four_pair", "six_kind", "seven_kind", "eight_kind", "straight", "scatter" };
            ValidateIds(handDefinitions, h => h.id, hands);
            foreach (var h in handDefinitions) Check(!string.IsNullOrWhiteSpace(h.displayName) && h.baseMult100 > 0 && h.incrementPerLevel100 > 0 && h.baseUpgradePrice > 0 && h.maxLevel == maxHandLevel && h.minSubmittedDice > 0 && h.minSubmittedDice <= maxSubmitCapacity && h.requirePermanentDice >= 0 && h.requirePermanentDice <= maxPermanentDice && (h.id == "scatter" ? h.structuralPriority == 0 && h.minSubmittedDice == 1 && h.requirePermanentDice == 0 : h.structuralPriority > 0), "Hand: " + h.id);
            Check(handDefinitions.Select(h => h.structuralPriority).Distinct().Count() == 14, "Unique structural priorities.");
            ValidateIds(colorDefinitions, c => c.id, new[] { "all_blue", "all_red" });
            // v1.1.5 (RULES_DELTA 2.2): a colour is a term of the hand multiplier (hundredths).
            foreach (var c in colorDefinitions) Check(c.baseAdd100 == (c.id == "all_blue" ? 100 : 150) && c.addPerLevel100 == c.baseAdd100 && c.baseUpgradePrice > 0 && c.maxLevel == maxColorLevel && c.minSubmittedDice == 1 && !c.countsAsHand, "Hand-multiplier color.");
            Check(removedControllerIds != null && removedControllerIds.SequenceEqual(RemovedIds), "Retired IDs.");
            ValidateIds(controllers, c => c.id, Ids("C", ControllerRules.LastControllerNumber).Except(removedControllerIds).ToArray());
            Check(removedUpgradeIds != null && removedUpgradeIds.SequenceEqual(RemovedUpgradeIds), "Retired upgrade IDs.");
            ValidateIds(consumables, c => c.id, Ids("I", 13)); ValidateIds(services, s => s.id, Ids("O", 11)); ValidateIds(diceUpgrades, u => u.id, Ids("U", 11).Except(removedUpgradeIds).ToArray());
            Check(activeContentCount == 187 && controllers.Length + consumables.Length + services.Length + diceUpgrades.Length == activeContentCount, "Content count.");
            Check(controllers.Count(c => c.rarity == "common") == 29 && controllers.Count(c => c.rarity == "uncommon") == 92 && controllers.Count(c => c.rarity == "rare") == 32, "Rarity counts.");
            Check(new HashSet<string>(controllers.Where(c => c.isCultivation).Select(c => c.id), StringComparer.Ordinal).SetEquals(CultivationIds), "Cultivation cards.");
            Check(shop != null && shop.controllerWeights != null, "Shop missing.");
            foreach (var c in controllers)
            {
                ValidatePlayerText(c.id, c.shortText, c.details);
                Check(!string.IsNullOrWhiteSpace(c.faceValue), "Missing faceValue: " + c.id);
                Check(!string.IsNullOrWhiteSpace(c.faceText), "Missing faceText: " + c.id);
                Check(TextLength(c.faceText) <= 16, "faceText exceeds 16 characters: " + c.id);
                Check(!string.IsNullOrWhiteSpace(c.displayName) && !string.IsNullOrWhiteSpace(c.description) && !string.IsNullOrWhiteSpace(c.trigger) && c.parameters != null && c.buyPrice >= 2 && c.baseSellPrice == 1, "Controller: " + c.id);
                int w = c.rarity == "common" ? shop.controllerWeights.common : c.rarity == "uncommon" ? shop.controllerWeights.uncommon : c.rarity == "rare" ? shop.controllerWeights.rare : 0;
                Check(w > 0 && c.offerWeight == w, "Controller rarity.");
            }
            foreach (var c in consumables)
            {
                ValidatePlayerText(c.id, c.shortText, c.details);
                Check(c.baseBuyPrice >= 1 && c.sellPrice == 1 && (c.window == "Selecting" || c.window == "HandReady" || c.window == "HandReadyOrSelecting") && c.initialUses == (c.id == "I13" ? 3 : 1), "Consumable.");
            }
            Check(Consumable("I13").window == "Selecting" && Consumable("I13").baseBuyPrice == 3 && Consumable("I01").baseBuyPrice == 1 && Consumable("I10").baseBuyPrice == 1, "v1.1.1 items.");
            foreach (var s in services)
            {
                ValidatePlayerText(s.id, s.shortText, s.details);
                Check(s.baseBuyPrice >= 1 && !string.IsNullOrWhiteSpace(s.priceRule), "Service.");
            }
            foreach (var u in diceUpgrades)
            {
                ValidatePlayerText(u.id, u.shortText, u.details);
                Check(u.buyPrice >= 1 && u.target == (u.id == "U05" ? "Die" : "Face") && u.maxSelectableFaces == (u.id == "U05" ? 0 : u.id == "U11" ? 1 : 2), "Die upgrade.");
            }
            ValidateEnchantments(); ValidateParameters(); ValidateDiamondParameters(); ValidateBosses(e07Control);
            ValidateIds(stages, s => s.stageId, Enumerable.Range(1, 24).Select(i => "STAGE_" + i.ToString("D2")).ToArray());
            foreach (var s in stages) Check(s.indexInChapter >= 1 && s.indexInChapter <= 3 && s.stageKind == new[] { "normal", "pressure", "boss" }[s.indexInChapter - 1] && s.riskEnabled == (s.stageKind == "pressure") && s.normalReward > 0 && s.shopAfterClear == (s.stageId != "STAGE_24") && (s.riskEnabled ? s.riskReward > s.normalReward : s.riskReward == 0), "Stage.");
            ValidateDifficulties(); ValidateStartingSets(); ValidateEndless();
            Check(stageFlow != null && stageFlow.latchQualified && !stageFlow.autoEndOnReached && stageFlow.autoEndWhenNoSubmissions && stageFlow.manualEndRequiresQualified && stageFlow.manualEndDiscardsUnsubmittedHand && stageFlow.overScoreGold == 0 && stageFlow.clearRewardOnlyAtFinalization && stageFlow.submissionIncomeAppliedWithinSubmit, "Stage flow.");
            Check(controllerOrder != null && controllerOrder.stageBindingsFrozen && controllerOrder.dragChangesOnlyOrder && controllerOrder.maxMimicResolveDepth == 32 && controllerOrder.onTargetLost == "no_base_effect_until_next_stage", "Controller binding.");
            Check(shop.initialControllerOffers == 4 && shop.maxControllerOffers == 6 && shop.serviceOffers == 2 && shop.initialConsumableOffers == 2 && shop.maxConsumableOffers == 5 && shop.upgradeOffers == 2 && shop.paidRefreshEnabled && shop.firstRefreshPrice == 3 && shop.refreshPriceStep == 2 && shop.refreshTarget == "controllers_only" && shop.freeRefreshConsumesFirstIndex && shop.maxOfferExpansionPurchases == 3, "Shop contracts.");
            Check(shop.selfStudyLimit == 2 && shop.selfStudyPremium == 1 && shop.upgradePricePerExistingLevel == 1 && shop.selfDieUpgradeLimit == 2 && shop.selfDieUpgradePremium == 1 && shop.firstControllerGuaranteeMaxBasePrice == 4, "v1.1.1 shop limits.");
            Check(shop.uniqueControllerIds != null && shop.uniqueControllerIds.SequenceEqual(e07Control ? UniqueIds.Take(25) : UniqueIds), "Unique multiplier cards.");
            Check(shop.discountCategories != null && new HashSet<string>(shop.discountCategories).SetEquals(new[] { "consumable", "service", "new_die" }) && shop.upgradePoolIncludes.SequenceEqual(new[] { "hand", "color" }), "Shop categories.");
            Check(generation != null && generation.newDieTemplateWeights != null && generation.newDieTemplateWeights.random > 0 && generation.newDieTemplateWeights.low > 0 && generation.newDieTemplateWeights.high > 0 && generation.newDieTemplateWeights.random + generation.newDieTemplateWeights.low + generation.newDieTemplateWeights.high == 100, "Generation.");
            ValidateRange(generation.pipRange); ValidateRange(generation.lowRange); ValidateRange(generation.highRange);
            Check(generation.newDieBasePrice == 3 && generation.maxNewDieBasePrice == 6 && generation.redFaceChancePercent >= 0 && generation.redFaceChancePercent <= 100, "Die prices.");
            Check(rng != null && rng.algorithm == "xorshift32_v1" && rng.diceSeedXor != rng.shopSeedXor && rng.diceSeedXor != rng.effectSeedXor && rng.shopSeedXor != rng.effectSeedXor && rng.zeroSeedReplacement == 0x9E3779B9u, "RNG.");
            Check(presentation != null && presentation.rollSeconds > 0 && presentation.fastRollSeconds > 0 && presentation.handbookHandRows == 14 && presentation.handbookColorRows == 2 && presentation.contentIconCount == 187 && presentation.enchantmentBadgeCount == 5, "Presentation counts.");
            Check(buildTargets != null && buildTargets.SequenceEqual(new[] { "Windows_x86_64", "macOS_Universal" }), "Build targets.");
            Check(display != null && display.initialMode == "borderless" && display.confirmationTimeoutSeconds == 15 && display.persistOnlyConfirmedSettings, "Display contract.");
            Check(debug != null && debug.unlockPhrase == "XD is god" && debug.caseSensitive && !debug.trimInput && debug.separateSaveSlot && debug.markRunAsDebugOnFirstMutation && debug.allowDuplicateControllerIds && debug.maxDice == 32 && debug.maxSubmitCapacity == 32 && debug.maxControllerInstances == 32 && debug.maxHandLevel == 100 && debug.maxColorLevel == 100 && debug.maxEditableWallet == 1000000000 && debug.maxEditableBudget == 999, "Debug limits.");
            ProbabilityCalculator.BuildUnits(DiceFactory.CreateStandard(this, 1).faces, false, false, this);
        }
        private void ValidateEnchantments()
        {
            string[] ids = { "none", "slotless", "base10", "mult2", "submit1", "roll1" }; ValidateIds(enchantments, e => e.id, ids);
            Check(enchantments.Select(e => e.id).SequenceEqual(ids) && enchantments.Select(e => e.weight).SequenceEqual(new[] { 50, 18, 10, 4, 9, 9 }) && enchantments[0].buyPremium == 0 && enchantments.Skip(1).All(e => e.buyPremium > 0) && Enchantment("base10").buyPremium == 2 && Enchantment("mult2").buyPremium == 5, "Enchantments.");
            Check(enchantRules != null && enchantRules.rawDrawOrder.SequenceEqual(ids) && enchantRules.nonSubmitControllerIds.SequenceEqual(new[] { "C05", "C21", "C22", "C34", "C35", "C52", "C95", "C96", "C97", "C98", "C99", "C110", "C111", "C112", "C113", "C114", "C115", "C116", "C120", "C121", "C131", "C133", "C136", "C140", "C154" }) && enchantRules.baseAdd == 15 && enchantRules.scoreAdd100 == 150 && enchantRules.submissionBonus == 1 && enchantRules.rollBonus == 1 && !enchantRules.copyTargetEnchantment && enchantRules.triggerCountPerSourcePerSubmitMax == 1, "Enchant policies.");
            Check(enchantRules.shopChanceByCyclePercent != null && enchantRules.shopChanceByCyclePercent.SequenceEqual(new[] { 10, 20, 35, 45, 55, 60, 65, 65 }), "Shop enchant chance by cycle.");
            var w = enchantRules.nonSubmitDrawWeights; Check(w != null && w.none == 100 && w.slotless == 50 && w.submit1 == 25 && w.roll1 == 25, "Dedicated enchant pool.");
            foreach (var c in controllers) Check(c.scoreEnchantEligible == !enchantRules.nonSubmitControllerIds.Contains(c.id), "Score enchant eligibility.");
        }
        private void ValidateParameters()
        {
            Func<string, ControllerParameters> p = id => Controller(id).parameters;
            foreach (string id in AdditiveBonusIds) Check(p(id).additiveBonus100 > 0 && Controller(id).trigger == "ScoreAdditive", id + " additive bonus.");
            foreach (string id in ScoreMultiplierIds) Check(p(id).scoreMultiplier100 > 100, id + " multiplier.");
            Check(p("C11").minPairKinds == 2 && p("C86").minPairKinds == 2 && p("C86").stepNumerator > p("C86").stepDenominator && p("C86").stepDenominator > 0, "v1.1.5 pair-kind cards.");
            Check(p("C03").index == 0 && p("C12").oddToEvenAdd == 1 && p("C09").capacityDelta == -1 && p("C21").capacityDelta == 1 && p("C22").capacityDelta == 2, "Effective/structural parameters.");
            // v1.1.7 (RULES_DELTA 2.3-e): C34 aims at 4 and above on either kind of die, C35 at 1 to 3.
            Check(p("C34").targetPips != null && p("C34").targetPips.SequenceEqual(new[] { 4, 5, 6, 7, 8 }) && p("C35").targetPips != null && p("C35").targetPips.SequenceEqual(new[] { 1, 2, 3 }), "Probability target pips.");
            Check(p("C34").probabilityPointsPerSource == 25 && p("C35").probabilityPointsPerSource == 25 && p("C34").perDieAdd > 0 && p("C35").perDieAdd > 0, "Probability source points.");
            Check(p("C45").matchingDieContributionMultiplier == 3 && Controller("C52").buyPrice == 4 && p("C52").sellPriceAddPerSuccessfulStageFinalize == 3 && p("C51").maxGrowthPerShop >= 0, "Dynamic sources.");
            Check(p("C53").factorUnits2 != null && p("C53").factorUnits2.SequenceEqual(new[] { 1, 2, 2, 3, 4, 4, 6, 6, 8 }), "C53 outcome table.");
            Check(p("C42").destroyChancePercentAfterValidSubmission == 15, "C42 risk.");
            // v1.1.1 additive formulas (section 4.2 and 4.4)
            Check(p("C19").minOneAdd100 > 0 && p("C19").minTwoAdd100 > 0 && p("C91").minDice == 3 && p("C137").additivePerMatch100 > 0, "Reworked additive cards.");
            Check(p("C47").additivePerController100 > 0 && p("C47").multiplierPerController100 > 100 && p("C151").multiplierPerEmptyOrdinarySlot100 > 100 && p("C49").additivePerFive100 > 0 && p("C49").noFiveMultiplier100 > 0 && p("C49").noFiveMultiplier100 < 100 && p("C63").additivePerPermanentDie100 > 0, "Counting additive cards.");
            Check(p("C139").goldPerStep > 0 && p("C139").additivePerGoldStep100 > 0 && p("C147").additivePerPoolDie100 > 0 && p("C148").additivePerUnusedRoll100 > 0 && p("C150").additivePerPreviousSubmit100 > 0 && p("C151").additivePerEmptyOrdinarySlot100 > 0 && p("C152").additivePerCommon100 > 0, "Stepped additive cards.");
            Check(p("C141").initialAdditive100 > 0 && p("C141").decayPerClear100 > 0 && p("C141").initialAdditive100 % p("C141").decayPerClear100 == 0 && p("C141").expireGrowth == p("C141").initialAdditive100 / p("C141").decayPerClear100, "C141 decay.");
            // v1.1.1 growth cards (section 5): the kind, a positive start and event, and a matching trigger.
            foreach (var c in controllers)
            {
                string kind = AdditiveGrowthIds.Contains(c.id) ? "additive" : BaseGrowthIds.Contains(c.id) ? "base" : MultiplierGrowthIds.Contains(c.id) ? "multiplier" : null;
                bool v115 = HandGrowthIds.Contains(c.id) || ConditionalGrowthIds.Contains(c.id) || ItemBaseGrowthIds.Contains(c.id);
                if (v115) Check(string.IsNullOrEmpty(c.parameters.growthKind) && c.parameters.growthEvent > 0 && c.parameters.growthStart >= 0, c.id + " v1.1.5 growth.");
                else if (kind == null) Check(string.IsNullOrEmpty(c.parameters.growthKind) && c.parameters.growthStart == 0 && c.parameters.growthEvent == 0, c.id + " is not a growth card.");
                else Check(c.parameters.growthKind == kind && c.parameters.growthEvent > 0 && c.parameters.growthStart > (kind == "multiplier" ? 100 : 0) && c.trigger == (kind == "additive" ? "GrowthAdditive" : kind == "base" ? "GrowthBase" : "GrowthMultiply"), c.id + " growth.");
            }
            // v0.9 (docs/specs/v09/RULES_SPEC.md)
            foreach (string id in new[] { "C64", "C65", "C66", "C67", "C68", "C69" }) Check(p(id).retriggers > 0, id + " retriggers.");
            foreach (string id in new[] { "C71", "C87", "C89" }) Check(p(id).stepNumerator > 0 && p(id).stepDenominator > 0, id + " step.");
            foreach (string id in new[] { "C82" }) Check(p(id).handIds != null && p(id).handIds.Length > 0 && p(id).handIds.All(h => handDefinitions.Any(d => d.id == h)), id + " hands.");
            Check(p("C66").pips != null && p("C67").pips != null, "v0.9 lists.");
            Check(p("C57").minRedGroup > 0 && p("C75").maxRollsUsed == 1 && p("C80").pairSum == 7 && p("C80").baseAddPerPair > 0, "v0.9 conditions.");
            Check(p("C84").minSamePip == 2 && p("C85").minSamePip == 3 && p("C87").minSamePip >= 2 && p("C93").dieContributionMultiplier > 0, "v0.9 hand parameters.");
            Check(p("C101").submissionsDelta < 0, "v0.9 budgets.");
            Check(p("C95").goldPerStage > 0 && p("C96").interestPrincipalAdd > 0 && p("C96").interestPrincipalAdd % interestDivisor == 0 && p("C97").goldPerTrigger > 0 && p("C97").maxTriggersPerStage > 0 && p("C97").targetDivisor > 0 && p("C98").priceDelta < 0 && p("C99").saleBonusPerStage > 0, "v0.9 economy.");
            Check(p("C103").maxOwnedPermanentDice > p("C103").strictMaxOwnedPermanentDice && p("C103").strictScoreMultiplier100 > p("C103").scoreMultiplier100, "C103.");
            // v1.0 (docs/specs/v10/RULES_SPEC.md)
            foreach (string id in new[] { "C109", "C142", "C143" }) Check(p(id).retriggers > 0, id + " retriggers.");
            Check(p("C107").perDieAdd > 0 && p("C108").baseAddPerPip > 0 && p("C135").baseAddPerItem > 0, "v1.0 adds.");
            Check(p("C110").itemsPerStage > 0 && p("C111").giftChoices > 0 && p("C111").giftPicks > 0 && p("C113").giftChoices > 0 && p("C113").giftPicks > 0 && p("C114").enchantsPerBoss > 0 && p("C116").dicePerBoss > 0 && p("C136").dicePerStage > 0, "v1.0 generators.");
            Check(p("C112").rarity == "common" && p("C152").rarity == "common", "v1.0 rarity filters.");
            Check(p("C133").goldPerBoss >= 0 && p("C133").goldPerPressure >= 0 && p("C138").goldCost == 2, "v1.0 gold.");
            // v1.1.1 face rewrites (section 6.1): which faces a card touches and by how much.
            Check(p("C115").facesPerStage == 3 && p("C115").upgradeIds != null && p("C115").upgradeIds.SequenceEqual(new[] { "U03", "U04", "U06", "U08" }) && p("C115").upgradeIds.All(u => diceUpgrades.Any(d => d.id == u && d.target == "Face")), "C115 upgrades.");
            foreach (string id in new[] { "C36", "C37" }) Check(p(id).indices != null && p(id).indices.SequenceEqual(new[] { 0, 1, 2 }) && p(id).delta == (id == "C36" ? 1 : -1) && p(id).minDice == 2, id + " targets.");
            foreach (string id in new[] { "C38", "C117", "C119" }) Check(p(id).targetIndices == "first_and_last_distinct", id + " targets.");
            Check(p("C119").facesPerDie == 2 && p("C120").delta == 1 && p("C121").delta == -1 && p("C120").facesPerDie == 3 && p("C121").facesPerDie == 3, "v1.1.1 faces per die.");
            Check(p("C122").pip == 5 && p("C124").delta == 2 && p("C126").delta == 2 && p("C127").minDice == 2 && p("C127").sourceIndex == 0, "v1.1.1 face growth.");
            Check(p("C123").pips != null && p("C123").pips.SequenceEqual(new[] { 2, 3 }) && p("C123").lowPipDelta == 1 && p("C123").highPipDelta == -2 && p("C123").highPipFloor == 3, "C123 deltas.");
            // v1.1.1 new cards (section 4.5)
            Check(p("C154").freeUnlocksPerHand == 1 && Controller("C154").trigger == "UnlockDie" && p("C155").minFours == 4 && p("C155").minOnes == 2 && p("C155").enhancedScoreMultiplier100 > p("C155").scoreMultiplier100 && p("C156").targetDivisor == 2, "v1.1.1 new cards.");
            // v1.1.3 (RULES_DELTA 6): the new cards, the red-group gate of C69 and the full-bar condition of C65.
            Check(p("C157").scoreMultiplier100 == 200 && p("C157").perMissingDie100 > 0 && p("C157").maxScoreMultiplier100 >= p("C157").scoreMultiplier100 && Controller("C157").trigger == "ScoreMultiply", "C157.");
            Check(p("C158").echoMultiplier100 > 100 && p("C158").maxRepeatedScores >= 1 && Controller("C158").trigger == "ScoreMultiply", "C158."); // v1.1.6 (RULES_DELTA 6.1): the cap
            Check(p("C69").minRedGroup >= 0 && !p("C65").requireFullCapacity && Controller("C142").trigger == "ScoreMultiply", "v1.1.3 retrigger cards.");
            // v1.1.5 (RULES_DELTA 3-6)
            Check(p("C29").minimumStraightLength >= 1 && p("C29").minimumStraightLength < minStraightLength && p("C29").lengthReductionPerSource > 0 && !p("C29").idempotent, "C29 stacking.");
            Check(p("C103").looseMaxOwnedPermanentDice > p("C103").maxOwnedPermanentDice && p("C103").looseScoreMultiplier100 > 100 && p("C103").looseScoreMultiplier100 < p("C103").scoreMultiplier100, "C103 third tier.");
            Check(p("C147").retriggersPerPoolDie > 0 && p("C147").maxRetriggers > 0 && p("C109").evenRetriggers > 0 && p("C109").minDice == 1 && p("C68").alsoFirstSubmission && p("C06").baseAddPerDistinctPip > 0, "v1.1.5 retrigger and base cards.");
            foreach (string id in new[] { "C03", "C20", "C80", "C92", "C106", "C137" }) Check(p(id).retriggers > 0, id + " retriggers.");
            Check(!p("C20").requireFullCapacity && !p("C36").requireEmptySlot && !p("C37").requireEmptySlot && p("C24").perDieAdd > 0 && p("C60").cardChangeEvent > 0, "v1.1.5 riders.");
            Check(p("C43").scatterCanUpgrade, "C43 levels scatter too (RULES_DELTA 2.4).");
            Check(p("C159").baseMultiplier100 > 100 && p("C159").perExtraPip100 > 0 && Controller("C159").trigger == "ScoreMultiply" && Controller("C159").rarity == "rare", "C159.");
            Check(p("C160").baseAddPerRetrigger > 0 && Controller("C160").trigger == "BaseAdd" && p("C161").growthStart > 0 && Controller("C161").trigger == "GrowthAdditive", "C160, C161.");
            // v1.2 (RULES_DELTA 2, 3, 7-c): the archetype cards and the links between cards.
            foreach (string id in new[] { "C19", "C49", "C91", "C105", "C148", "C153" }) Check(p(id).retriggers > 0, id + " retriggers.");
            Check(p("C142").retriggersPerExtraPip > 0 && p("C19").maxRetriggerDice > 0, "v1.2 retriggers.");
            Check(p("C69").groupMultiplierFrom > p("C69").minRedGroup && p("C69").groupMultiplierStep100 > 0 && p("C69").groupMultiplierCap >= p("C69").groupMultiplierFrom && p("C69").groupMultiplierCap <= maxSubmitCapacity, "C69 multiplier.");
            Check(p("C146").minRedGroup > 1 && p("C146").scoreMultiplier100 > 100 && p("C57").growthEventPerExtraRed > 0 && p("C57").groupMultiplierCap > p("C57").minRedGroup && p("C57").groupMultiplierCap <= maxSubmitCapacity, "C146, C57.");
            Check(p("C102").alsoFirstSubmission && p("C104").alsoEvenColors && p("C46").rightGrowthMultiplier > 1, "v1.2 links.");
            Check(p("C27").baseAddPerDistinctPairedPip % 2 == 0 && Controller("C27").ParametersFor(2).baseAddPerDistinctPairedPip % 2 == 0, "C27 shares its add between two dice.");
        }
        private void ValidateBosses(bool e07Control)
        {
            // v1.1.2 (RULES_DELTA 3.5, 7.2): B01-B40 minus the retired ids, each with a window and a counter hint.
            Check(removedBossModifierIds != null && removedBossModifierIds.SequenceEqual(RemovedModifierIds), "Retired boss modifier IDs.");
            ValidateIds(bossModifiers, m => m.id, Ids("B", 40).Except(removedBossModifierIds).ToArray());
            int cycles = stages.Length / 3;
            foreach (var m in bossModifiers)
            {
                ValidatePlayerText(m.id, m.shortText, m.details);
                Check(!string.IsNullOrWhiteSpace(m.displayName) && !string.IsNullOrWhiteSpace(m.description) && !string.IsNullOrWhiteSpace(m.hint) && m.filter == "", "Boss modifier: " + m.id);
                // RULES_DELTA 2: a regular window lies in cycles 1..7 and its tier follows the window start; a final one is 8-8.
                bool final = m.minCycle == cycles;
                Check(final ? m.maxCycle == cycles && m.tier == 4 : m.minCycle >= 1 && m.minCycle <= m.maxCycle && m.maxCycle < cycles && m.tier == (m.minCycle == 1 ? 1 : m.minCycle <= 3 ? 2 : 3), "Boss modifier window: " + m.id);
                Check(m.effects != null && m.effects.Length > 0 && m.effects.Distinct(StringComparer.Ordinal).Count() == m.effects.Length && m.effects.All(e => ModifierEffects.Contains(e)), "Boss modifier effects: " + m.id);
                Check(!(m.effects.Contains("ZeroLevels") && m.effects.Contains("LevelsDown")), "ZeroLevels with LevelsDown: " + m.id);
                foreach (string e in m.effects)
                {
                    if (e == "RollsDelta" || e == "SubmissionsDelta" || e == "CapacityDelta") Check(m.amount < 0, e + " amount: " + m.id);
                    if (e == "RollsFixed" || e == "TollPerRoll" || e == "LevelsDown" || e == "DisableRandomPerHand") Check(m.amount > 0, e + " amount: " + m.id);
                    // Every boss stage multiplied by every TargetPercent stays an even integer (section 6).
                    if (e == "TargetPercent") Check(m.amount > 100 && difficulties != null && difficulties.All(d => d != null && d.normalTargets != null && d.normalTargets.Length == stages.Length && Enumerable.Range(0, stages.Length).Where(i => stages[i].stageKind == "boss").All(i => (ExactScoreMath.Parse(d.normalTargets[i]) * m.amount) % 200 == 0)), "TargetPercent: " + m.id);
                }
            }
            var regular = bossModifiers.Where(m => m.minCycle < cycles).ToArray();
            Check(regular.Length >= 8 && bossModifiers.Count(m => m.minCycle == cycles) >= 2, "Boss pools.");
            for (int cycle = 1; cycle < cycles; cycle++) Check(regular.Count(m => m.minCycle <= cycle && cycle <= m.maxCycle) >= 3, "Boss window pool for cycle " + cycle + ".");
            // Retired effect codes are gone from the whitelist; positional disabling is never configured again (BY-06).
            Check(!ModifierEffects.Contains("DisableLeftmost") && !ModifierEffects.Contains("DisableRarity"), "Positional disabling.");
            ValidateIds(lootKinds, k => k.id, Enumerable.Range(1, 7).Select(i => "L" + i).ToArray()); // v1.1.6 (RULES_DELTA 4-a): L7
            foreach (var k in lootKinds)
            {
                ValidatePlayerText(k.id, k.shortText, k.details);
                bool controlNoDiamond = e07Control && k.id == DiamondLootKindId; // A30: the control has no diamond upgrade
                Check(!string.IsNullOrWhiteSpace(k.displayName) && !string.IsNullOrWhiteSpace(k.description) && (controlNoDiamond ? k.weight == 0 : k.weight > 0) && k.picks >= 1 && k.picks <= 3, "Loot kind: " + k.id);
            }
            Check(lootGoldValue > 0 && lootHandLevels >= 1 && rng.stageSeedXor != rng.diceSeedXor && rng.stageSeedXor != rng.shopSeedXor && rng.stageSeedXor != rng.effectSeedXor && rng.stageSeedXor != 0, "Loot/stage stream.");
            Check(stages.Length % 3 == 0, "Stages must form complete cycles.");
            // v1.1.6 (RULES_DELTA 4-b, 4-c, 12-a): the diamond upgrade and its main-line schedule. The first cycle, the cap and
            // the guarantee window are numbers of the rules text; the draw needs another kind to exist beside it.
            Check(diamondLoot != null && diamondLoot.kindId == DiamondLootKindId && lootKinds.Any(k => k.id == diamondLoot.kindId && k.picks == 1) && lootKinds.Length >= 3, "Diamond loot kind.");
            // 4-c: a window written 0-0 means no guarantee; only the E07 control is written so (A30).
            bool window = e07Control ? diamondLoot.guaranteeFirstCycle == 0 && diamondLoot.guaranteeLastCycle == 0 : diamondLoot.guaranteeFirstCycle == 4 && diamondLoot.guaranteeLastCycle == 7 && diamondLoot.guaranteeLastCycle < cycles;
            Check(diamondLoot.firstCycle == 3 && diamondLoot.maxPerMainRun == 2 && window, "Diamond loot schedule.");
            Check(diamondRules != null && diamondRules.mergeCopies == 3 && diamondRules.priceMultiplier == 3, "Diamond rules.");
        }
        /// <summary>v1.1.6 (RULES_DELTA 4): the loot kind "diamond upgrade".</summary>
        public const string DiamondLootKindId = "L7";
        /// <summary>v1.1.6 (RULES_DELTA 2.2, 7; DIAMOND_PARAMS.md): every card has diamond parameters; the merged diamond reading
        /// obeys what the code relies on for the one-star reading, and each class of card differs from one star the way the
        /// rules text says (A / B: four times; unique: a higher multiplier; growth cards: the reading factor).</summary>
        private void ValidateDiamondParameters()
        {
            foreach (var c in controllers)
            {
                string[] keys = ConfigJsonContract.DiamondKeys(c.id); bool unique = UniqueIds.Contains(c.id);
                Check(c.diamondParameters != null, "Missing diamondParameters: " + c.id);
                var one = c.parameters; var two = c.ParametersFor(2);
                // 2.3-b: a non-unique growth card reads four times its one-star reading; 2.3-d: a unique growth multiplier
                // reads 1 + 1.5 x (one-star - 1). No other card carries either key.
                bool growthFour = !unique && ControllerRules.HasGrowth(c.id);
                Check(two.growthReadingMultiplier100 == (growthFour ? 400 : 0) && one.growthReadingMultiplier100 == 0, c.id + " diamond growth reading.");
                Check(two.growthExcessMultiplier100 == (MultiplierGrowthIds.Contains(c.id) ? 150 : 0) && one.growthExcessMultiplier100 == 0, c.id + " diamond growth excess.");
                Check(two.growthStart == one.growthStart && two.growthEvent == one.growthEvent && two.growthKind == one.growthKind && two.cardChangeEvent == one.cardChangeEvent, c.id + " growth state is the one-star one (2.3-a).");
                if (ScoreMultiplierIds.Contains(c.id)) Check(two.scoreMultiplier100 > one.scoreMultiplier100, c.id + " diamond multiplier.");
                if (AdditiveBonusIds.Contains(c.id)) Check(two.additiveBonus100 > one.additiveBonus100, c.id + " diamond additive bonus.");
                if (one.retriggers > 0 && !unique) Check(two.retriggers == 4 * one.retriggers, c.id + " diamond retriggers.");
                if (one.stepDenominator > 0) Check(two.stepDenominator > 0 && (long)two.stepNumerator * one.stepDenominator > (long)one.stepNumerator * two.stepDenominator, c.id + " diamond step.");
                Check(keys.All(k => k != "maxRepeatedScores" && k != "noFiveMultiplier100" && k != "maxTriggersPerStage"), c.id + " diamond keeps the one-star limits.");
            }
            Func<string, ControllerParameters> d = id => Controller(id).ParametersFor(2);
            Check(d("C53").factorUnits2 != null && d("C53").factorUnits2.Length == Controller("C53").parameters.factorUnits2.Length && d("C53").factorUnits2.All(u => u > 0), "C53 diamond table (2.5-e: the same positions).");
            Check(d("C158").echoMultiplier100 > Controller("C158").parameters.echoMultiplier100 && d("C158").maxRepeatedScores == Controller("C158").parameters.maxRepeatedScores, "C158 diamond (6.1-b).");
            Check(d("C151").additivePerEmptyOrdinarySlot100 > Controller("C151").parameters.additivePerEmptyOrdinarySlot100 && d("C151").multiplierPerEmptyOrdinarySlot100 > Controller("C151").parameters.multiplierPerEmptyOrdinarySlot100, "C151 diamond (6.2-b).");
            Check(d("C47").additivePerController100 > Controller("C47").parameters.additivePerController100 && d("C47").multiplierPerController100 > Controller("C47").parameters.multiplierPerController100, "C47 diamond.");
            Check(d("C36").delta > 0 && d("C37").delta < 0 && d("C36").delta == -d("C37").delta && d("C36").allSubmittedDice && d("C37").allSubmittedDice && d("C36").minDice == 2 && d("C37").minDice == 2, "C36 / C37 diamond.");
            Check(d("C21").capacityDelta > 0 && d("C22").capacityDelta > 0 && d("C21").perDieAdd > 0 && d("C22").perDieAdd > 0 && d("C12").oddPerDieAdd > 0 && d("C124").weightToCap && d("C124").perDieAddAtCap > 0, "Diamond per-die adds (7-d).");
            Check(d("C25").redGroupBonus == 1 && d("C146").redGroupBonus == 2 && d("C73").additivePerPoolRed100 > 0 && d("C94").oppositePipMultiplier == 4, "Diamond red group and opposite pip (7-d).");
            Check(d("C29").lengthReductionPerSource > Controller("C29").parameters.lengthReductionPerSource && d("C29").additiveBonus100 > 0 && d("C26").maxRequiredDice > Controller("C26").parameters.requiredDice && d("C126").pipToMax && d("C126").baseAddPerPoolDie > 0, "C29, C26, C126 diamond.");
            Check(d("C38").allSubmittedDice && d("C117").allSubmittedDice && d("C118").allFaces && d("C119").facesPerDie == 5 && d("C122").alsoOppositeFace && d("C123").alsoOppositeFace && d("C127").allOtherDice, "Diamond face rewrites.");
            Check(d("C45").matchingDieContributionMultiplier > Controller("C45").parameters.matchingDieContributionMultiplier && d("C93").dieContributionMultiplier > Controller("C93").parameters.dieContributionMultiplier, "C45 / C93 diamond.");
            Check(d("C154").freeUnlocksPerHand == 2 && d("C131").uses >= 1 && d("C136").temporaryDiceCap >= maxTemporaryDice && d("C140").goldPerSale > 0 && d("C112").cardsPerStage >= 1 && d("C115").passes >= 1 && d("C120").passes >= 1 && d("C121").passes >= 1, "Session-side diamond parameters.");
        }
        /// <summary>v1.1.7 (RULES_DELTA 2.1, 2.5-c, 6-a): two kinds of dice, d6 then d8. The d6 repeats what diceDefinition,
        /// maxPipValue, faceOpposites and generation already say, so the two can never drift apart.</summary>
        private void ValidateDieKinds()
        {
            Check(dieKinds != null && dieKinds.Length == 2 && dieKinds.All(k => k != null) && dieKinds.Select(k => k.id).SequenceEqual(new[] { SixSidedKindId, EightSidedKindId }), "Die kinds.");
            foreach (var k in dieKinds)
            {
                Check(k.faceCount == k.maxPip && k.redPips != null && k.pipRange != null && k.lowRange != null && k.highRange != null && k.pipRange.SequenceEqual(new[] { minPipValue, k.maxPip })
                    && k.lowRange.SequenceEqual(new[] { 1, k.maxPip / 2 }) && k.highRange.SequenceEqual(new[] { k.maxPip / 2 + 1, k.maxPip }), "Die kind ranges: " + k.id);
                Check(k.smallSumThreshold >= k.faceCount && k.smallSumThreshold < k.highSumThreshold && k.highSumThreshold <= k.faceCount * k.maxPip && k.maxRepeatThreshold >= 2 && k.maxRepeatThreshold <= k.faceCount && k.sameColorThreshold > k.faceCount / 2 && k.sameColorThreshold <= k.faceCount, "Die kind price thresholds: " + k.id);
            }
            var six = dieKinds[0]; var eight = dieKinds[1]; var g = generation;
            Check(diceDefinition.faces.Select(f => f.faceId).SequenceEqual(Enumerable.Range(1, six.faceCount).Select(six.FaceId)), "The faces of the standard die are F01 to F06 in order.");
            Check(six.faceIdPrefix == "F" && six.faceCount == 6 && six.maxPip == maxPipValue && six.redPips.SequenceEqual(diceDefinition.faces.Where(f => f.colorId == "red").Select(f => f.pipValue)) && diceDefinition.faces.Select(f => f.pipValue).SequenceEqual(Enumerable.Range(1, 6)), "d6 must equal diceDefinition (RULES_DELTA 6-a).");
            Check(g != null && six.pipRange.SequenceEqual(g.pipRange) && six.lowRange.SequenceEqual(g.lowRange) && six.highRange.SequenceEqual(g.highRange) && six.highSumThreshold == g.highSumThreshold && six.smallSumThreshold == g.smallSumThreshold && six.maxRepeatThreshold == g.maxRepeatThreshold && six.sameColorThreshold == g.sameColorThreshold, "d6 must equal generation (RULES_DELTA 6-a).");
            Check(faceOpposites != null && Opposite("F01") == faceOpposites.F01 && Opposite("F02") == faceOpposites.F02 && Opposite("F03") == faceOpposites.F03 && Opposite("F04") == faceOpposites.F04 && Opposite("F05") == faceOpposites.F05 && Opposite("F06") == faceOpposites.F06, "Opposites.");
            Check(eight.faceIdPrefix == "E" && eight.faceCount == 8 && eight.redPips.SequenceEqual(new[] { 1, 4, 7 }), "d8 (RULES_DELTA 2.1).");
        }
        /// <summary>
        /// v1.1.7 (RULES_DELTA 4, 6-d): seven starting sets in the order of the rules text. The standard set equals
        /// diceDefinition x initialDiceCount, has no trait, 5 to 7 slots and no d8 in the shop; the slots of the others only
        /// have to lie in range (they are calibrated). Every die has the faces of one kind. A run is started from its set
        /// (GameSession.CreateRun): every face has weight 1 and no texture and the die no glass (v116 9.1-c), so the standard
        /// die of diceDefinition must be exactly that for the standard set to start as diceDefinition did.
        /// </summary>
        private void ValidateStartingSets()
        {
            string[] ids = StartingSetIds;
            Check(!diceDefinition.isGlass && diceDefinition.faces.All(f => f.baseWeight == 1 && f.texture == "none" && !f.isGold), "The standard die must be what a starting set's die is (v116 RULES_DELTA 9.1-c).");
            ValidateIds(startingSets, s => s.id, ids);
            Check(startingSets.Select(s => s.id).SequenceEqual(ids), "Starting set order.");
            foreach (var s in startingSets)
            {
                Check(!string.IsNullOrWhiteSpace(s.displayName) && !string.IsNullOrWhiteSpace(s.shortText) && TextLength(s.shortText) <= 28, "Starting set text: " + s.id);
                Check(s.dice != null && s.dice.Length >= 1 && s.dice.Length <= maxPermanentDice, "Starting set dice: " + s.id);
                foreach (var d in s.dice)
                {
                    var kind = d == null || d.faces == null ? null : dieKinds.FirstOrDefault(k => k.faceCount == d.faces.Length);
                    Check(kind != null && d.faces.All(f => f != null && f.pipValue >= 1 && f.pipValue <= kind.maxPip), "Starting set dice: " + s.id);
                    ValidateFaces(DiceFactory.CreateFromSet(this, 1, d).faces);
                }
                Check(s.startControllerIds != null && s.startControllerIds.Distinct(StringComparer.Ordinal).Count() == s.startControllerIds.Length && s.startControllerIds.All(id => controllers.Any(c => c.id == id)), "Starting set cards: " + s.id);
                Check(s.colorLevels != null && s.colorLevels.all_blue >= 0 && s.colorLevels.all_blue <= maxColorLevel && s.colorLevels.all_red >= 0 && s.colorLevels.all_red <= maxColorLevel, "Starting set colour levels: " + s.id);
                Check(s.rollsPerHandDelta >= 0 && s.initialControllerSlots >= 1 && s.initialControllerSlots <= s.maxOrdinaryControllerSlots && s.maxOrdinaryControllerSlots <= maxOrdinaryControllerSlots && s.startControllerIds.Length <= s.initialControllerSlots, "Starting set limits: " + s.id);
                // 3-d: a card of the trait's name never enters the run, so a set cannot start with one.
                Check(s.traitControllerId != null && (s.traitControllerId == "" || (controllers.Any(c => c.id == s.traitControllerId) && ControllerRules.CanBeTrait(this, s.traitControllerId) && !s.startControllerIds.Contains(s.traitControllerId))), "Starting set trait: " + s.id);
                Check(s.shopD8Percent >= 0 && s.shopD8Percent <= 100, "Starting set d8 share: " + s.id);
                // v1.2 (RULES_DELTA 7-b): the submit cells of the set and the list its shop leans to.
                Check(s.submitCapacityDelta >= 0 && s.submitCapacityDelta <= maxSubmitCapacity - initialSubmitCapacity, "Starting set submit cells: " + s.id);
                Check(s.shopFocusIds != null && (s.shopFocusIds.Length == 0 || s.shopFocusIds.Length >= 4) && s.shopFocusIds.Distinct(StringComparer.Ordinal).Count() == s.shopFocusIds.Length
                    && s.shopFocusIds.All(id => id != s.traitControllerId && controllers.Any(c => c.id == id && c.rarity != "common")), "Starting set shop list: " + s.id);
            }
            var std = startingSets[0];
            Check(std.dice.Length == initialDiceCount && std.dice.All(d => d.faces.Select(f => f.pipValue + ":" + f.colorId + ":" + f.isGold).SequenceEqual(diceDefinition.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => f.pipValue + ":" + f.colorId + ":" + f.isGold)))
                && std.startControllerIds.Length == 0 && std.colorLevels.all_blue == 0 && std.colorLevels.all_red == 0 && std.rollsPerHandDelta == 0 && std.initialControllerSlots == initialControllerSlots && std.maxOrdinaryControllerSlots == maxOrdinaryControllerSlots
                && std.traitControllerId == "" && std.shopD8Percent == 0 && std.submitCapacityDelta == 0 && std.shopFocusIds.Length == 0, "The standard set must equal diceDefinition x initialDiceCount, without a trait or d8 (RULES_DELTA 6-d).");
        }
        /// <summary>v1.1.6 (RULES_DELTA 10, 12-a): the endless numbers. M1A only parses and validates them.</summary>
        private void ValidateEndless()
        {
            Check(endless != null && endless.growth100 > 100 && endless.growthStep100 >= 100 && endless.normalRatio100 > 0 && endless.normalRatio100 < endless.pressureRatio100 && endless.pressureRatio100 < 100 && endless.diamondLootGuaranteeEvery >= 1, "Endless numbers.");
            Check(endless.excludedModifierIds != null && endless.excludedModifierIds.Distinct(StringComparer.Ordinal).Count() == endless.excludedModifierIds.Length && endless.excludedModifierIds.All(id => bossModifiers.Any(m => m.id == id)) && bossModifiers.Length > endless.excludedModifierIds.Length, "Endless modifier pool.");
        }
        /// <summary>v1.1.5 (RULES_DELTA 8.2): D1-D5 in order; per tier 24 positive even targets, whole risk targets, each stage
        /// 1.10-2.80 times the one before; at every stage the target never falls as the tier rises.</summary>
        private void ValidateDifficulties()
        {
            ValidateIds(difficulties, d => d.id, new[] { "D1", "D2", "D3", "D4", "D5" });
            Check(difficulties.Select(d => d.id).SequenceEqual(new[] { "D1", "D2", "D3", "D4", "D5" }), "Difficulty order.");
            for (int t = 0; t < difficulties.Length; t++)
            {
                var d = difficulties[t];
                Check(!string.IsNullOrWhiteSpace(d.displayName) && !string.IsNullOrWhiteSpace(d.shortText) && TextLength(d.shortText) <= 28 && d.normalTargets != null && d.normalTargets.Length == stages.Length, "Difficulty: " + d.id);
                for (int i = 0; i < stages.Length; i++)
                {
                    var target = ExactScoreMath.Parse(d.normalTargets[i]);
                    Check(target > 0 && target % 2 == 0 && ExactScoreMath.SaveDecimal(target) == d.normalTargets[i], "Difficulty target: " + d.id + " stage " + (i + 1));
                    if (i > 0) { var before = ExactScoreMath.Parse(d.normalTargets[i - 1]); Check(target * 100 >= before * 110 && target * 100 <= before * 280, "Difficulty step: " + d.id + " stage " + (i + 1)); }
                    if (t > 0) Check(target >= ExactScoreMath.Parse(difficulties[t - 1].normalTargets[i]), "Difficulty order at stage " + (i + 1));
                }
            }
        }
        private static void ValidatePlayerText(string id, string shortText, string details)
        {
            Check(!string.IsNullOrWhiteSpace(shortText), "Missing shortText: " + id);
            // Details may be empty when the short text already states the whole rule; never null or blank-only.
            Check(details != null, "Missing details: " + id);
            Check(details.Length == 0 || !string.IsNullOrWhiteSpace(details), "Blank details: " + id);
            Check(TextLength(shortText) <= 28, "shortText exceeds 28 characters: " + id);
        }

        // Count Unicode code points, matching Python len() in the content extractor.
        private static int TextLength(string text)
        {
            int characters = 0;
            for (int i = 0; i < text.Length; i++)
            {
                characters++;
                if (char.IsSurrogatePair(text, i)) i++;
            }
            return characters;
        }
        private void ValidateRange(int[] r) => Check(r != null && r.Length == 2 && r[0] >= minPipValue && r[1] <= maxPipValue && r[0] <= r[1], "Pip range.");
        /// <summary>v1.1.7: the faces are one complete kind and every value is legal for it (pips 1 to the kind's maximum).</summary>
        public void ValidateFaces(FaceState[] faces)
        {
            int max = KindOf(faces).maxPip;
            foreach (var f in faces) Check(f.permanentPip >= minPipValue && f.permanentPip <= max && (f.baseColor == "red" || f.baseColor == "blue") && f.baseWeight > 0 && (f.texture == "none" || f.texture == "smooth" || f.texture == "rough"), "Invalid face: " + f.faceId);
        }
        private static string[] Ids(string p, int n) => Enumerable.Range(1, n).Select(i => p + i.ToString("D2")).ToArray();
        private static void ValidateIds<T>(T[] entries, Func<T, string> key, string[] ids) where T : class
        {
            Check(entries != null && entries.Length == ids.Length && entries.All(e => e != null), "Missing/wrong entry count.");
            Check(entries.Select(key).Distinct(StringComparer.Ordinal).Count() == ids.Length && new HashSet<string>(entries.Select(key), StringComparer.Ordinal).SetEquals(ids), "Missing, duplicate or unknown ID.");
        }
        internal static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
