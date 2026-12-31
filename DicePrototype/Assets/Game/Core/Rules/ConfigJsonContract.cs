using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace DiceCraft.Core
{
    /// <summary>
    /// Structural validation only: prevents JsonUtility silently accepting missing/unknown fields.
    /// Actual rule data remains the explicit Serializable DTO contract in GameConfig.cs.
    /// </summary>
    internal static class ConfigJsonContract
    {
        private static readonly Dictionary<string, string[]> Parameters = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            // Per-card parameter whitelist of p1.1.1; the keys and their order follow tools/v111_config.py.
            {"C01", new[]{"goldPerValidSubmission","extraInterestPerTen"}},
            {"C02", new[]{"scoreMultiplier100"}},
            {"C03", new[]{"index","retriggers"}},
            {"C05", new[]{"rollGrant","minUnlocked","maxUnlocked","perSourcePerHandLimit","snapshotBeforeAnyGrant"}},
            {"C06", new[]{"baseAddPerDistinctPip"}},
            {"C07", new[]{"submissionOrdinal","requiredDice","sourceIndex","targetIndex"}},
            {"C08", new[]{"growthStart","growthEvent"}},
            {"C09", new[]{"capacityDelta","scoreMultiplier100"}},
            {"C10", new[]{"pip","perDieAdd"}},
            {"C11", new[]{"minPairKinds","growthStart","growthEvent"}},
            {"C12", new[]{"oddToEvenAdd","idempotent"}},
            {"C13", new[]{"oddPerDieAdd"}},
            {"C14", new[]{"growthStart","growthEvent"}},
            {"C15", new[]{"scanAllInteriorIndices","pattern","freezeAllTargets"}},
            {"C17", new[]{"pips","perDieAdd"}},
            {"C18", new[]{"growthStart","growthEvent"}},
            {"C19", new[]{"minOneAdd100","minTwoAdd100","retriggers","maxRetriggerDice"}},
            {"C20", new[]{"lastActualCapacitySlotPip","perDieAdd","requireFullCapacity","retriggers"}},
            {"C21", new[]{"capacityDelta"}},
            {"C22", new[]{"capacityDelta"}},
            {"C24", new[]{"redGroupKeyFrom","redGroupKeyTo","idempotent","perDieAdd"}},
            {"C25", new[]{"mergeAllEffectiveRed","idempotent"}},
            {"C26", new[]{"requiredDice","allPhysicalFacesColor"}},
            {"C27", new[]{"baseAddPerDistinctPairedPip","minCountPerGroup"}},
            {"C28", new[]{"minDistinctPairs","growthStart","growthEvent"}},
            {"C29", new[]{"minimumStraightLength","idempotent","lengthReductionPerSource"}},
            {"C30", new[]{"minSamePip","additiveBonus100"}},
            {"C31", new[]{"minSamePip","scoreMultiplier100"}},
            {"C32", new[]{"distinctPips","additiveBonus100"}},
            {"C33", new[]{"minDice","firstMinusSecondAtLeast","scoreMultiplier100"}},
            {"C34", new[]{"targetPips","probabilityPointsPerSource","perDieAdd"}},
            {"C35", new[]{"targetPips","probabilityPointsPerSource","perDieAdd"}},
            {"C36", new[]{"minDice","requireEmptySlot","indices","delta"}},
            {"C37", new[]{"minDice","requireEmptySlot","indices","delta"}},
            {"C38", new[]{"targetIndices","color"}},
            {"C39", new[]{"effectiveColor","perDieAdd"}},
            {"C40", new[]{"indices","strictIncreasingArithmetic","growthStart","growthEvent"}},
            {"C41", new[]{"target","copyBaseAbility","copyTargetEnchantment","copyExistingFundAccrual","shareDynamicTargetState","retargetOnLossInStage"}},
            {"C42", new[]{"destroyChancePercentAfterValidSubmission","riskBearer","scoreMultiplier100"}},
            {"C43", new[]{"samePrimaryHandAsPreviousValidSubmit","levelAddPerSource","crossStageHistory","scatterCanUpgrade"}},
            {"C44", new[]{"baseAddPerFrozenGold"}},
            {"C45", new[]{"matchingDieContributionMultiplier","colors","initialDrawOnAcquisition","nextDrawEveryValidSubmit","sharedStateAdvancesOnce"}},
            {"C46", new[]{"additiveBonus100","rightGrowthMultiplier"}},
            {"C47", new[]{"additivePerController100","multiplierPerController100"}},
            {"C48", new[]{"baseAddPerEmptySubmitSlot"}},
            {"C49", new[]{"additivePerFive100","noFiveMultiplier100","retriggers"}},
            {"C50", new[]{"baseAdd"}},
            {"C51", new[]{"maxGrowthPerShop","mimicsDoNotDuplicateStateGrowth","saleRecipients","growthKind","growthStart","growthEvent"}},
            {"C52", new[]{"baseBuyPrice","baseSellPrice","sellPriceAddPerSuccessfulStageFinalize"}},
            {"C53", new[]{"factorUnits2","uniform","drawOncePerRealOwnerPerSubmit","mimicReusesOwnerOutcome"}},
            {"C54", new[]{"growthKind","growthStart","growthEvent"}},
            {"C55", new[]{"growthKind","growthStart","growthEvent"}},
            {"C56", new[]{"growthKind","growthStart","growthEvent"}},
            {"C57", new[]{"minRedGroup","growthKind","growthStart","growthEvent","growthEventPerExtraRed","groupMultiplierCap"}},
            {"C58", new[]{"growthKind","growthStart","growthEvent"}},
            {"C59", new[]{"growthKind","growthStart","growthEvent"}},
            {"C60", new[]{"growthKind","growthStart","growthEvent","cardChangeEvent"}},
            {"C61", new[]{"growthKind","growthStart","growthEvent"}},
            {"C62", new[]{"growthKind","growthStart","growthEvent"}},
            {"C63", new[]{"additivePerPermanentDie100"}},
            {"C64", new[]{"retriggers","index"}},
            {"C65", new[]{"retriggers","requireFullCapacity"}},
            {"C66", new[]{"retriggers","pips"}},
            {"C67", new[]{"retriggers","pips"}},
            {"C68", new[]{"retriggers","alsoFirstSubmission"}},
            {"C69", new[]{"retriggers","minRedGroup","groupMultiplierFrom","groupMultiplierStep100","groupMultiplierCap"}},
            {"C70", new[]{"baseAddPerPoolDie"}},
            {"C71", new[]{"pip","stepNumerator","stepDenominator"}},
            {"C72", new[]{"poolPipSumMultiplier"}},
            {"C73", new[]{"idempotent"}},
            {"C74", new[]{"additiveBonus100","scoreMultiplier100"}},
            {"C75", new[]{"maxRollsUsed","growthStart","growthEvent"}},
            {"C76", new[]{"baseAddPerExtraRoll"}},
            {"C77", new[]{"growthStart","growthEvent"}},
            {"C80", new[]{"pairSum","baseAddPerPair","retriggers"}},
            {"C81", new[]{"growthStart","growthEvent"}},
            {"C82", new[]{"handIds","scoreMultiplier100"}},
            {"C83", new[]{"growthStart","growthEvent"}},
            {"C84", new[]{"minSamePip","growthStart","growthEvent"}},
            {"C85", new[]{"minSamePip","growthStart","growthEvent"}},
            {"C86", new[]{"minPairKinds","stepNumerator","stepDenominator"}},
            {"C87", new[]{"minSamePip","stepNumerator","stepDenominator"}},
            {"C88", new[]{"minDice","additiveBonus100"}},
            {"C89", new[]{"stepNumerator","stepDenominator"}},
            {"C91", new[]{"minDice","additiveBonus100","retriggers"}},
            {"C92", new[]{"perDieAdd","retriggers"}},
            {"C93", new[]{"dieContributionMultiplier"}},
            {"C94", new string[0]},
            {"C95", new[]{"goldPerStage"}},
            {"C96", new[]{"interestPrincipalAdd"}},
            {"C97", new[]{"goldPerTrigger","maxTriggersPerStage","targetDivisor"}},
            {"C98", new[]{"priceDelta"}},
            {"C99", new[]{"saleBonusPerStage"}},
            {"C100", new[]{"growthKind","growthStart","growthEvent"}},
            {"C101", new[]{"submissionsDelta","scoreMultiplier100"}},
            {"C102", new[]{"growthStart","growthEvent","alsoFirstSubmission"}},
            {"C103", new[]{"maxOwnedPermanentDice","strictMaxOwnedPermanentDice","scoreMultiplier100","strictScoreMultiplier100","looseMaxOwnedPermanentDice","looseScoreMultiplier100"}},
            {"C104", new[]{"minDice","additiveBonus100","alsoEvenColors"}},
            {"C105", new[]{"additiveBonus100","retriggers"}},
            {"C106", new[]{"minDice","additiveBonus100","retriggers"}},
            {"C107", new[]{"perDieAdd"}},
            {"C108", new[]{"baseAddPerPip","index"}},
            {"C109", new[]{"retriggers","minDice","evenRetriggers"}},
            {"C110", new[]{"itemsPerStage"}},
            {"C111", new[]{"giftChoices","giftPicks"}},
            {"C112", new[]{"rarity"}},
            {"C113", new[]{"giftChoices","giftPicks"}},
            {"C114", new[]{"enchantsPerBoss"}},
            {"C115", new[]{"facesPerStage","upgradeIds"}},
            {"C116", new[]{"dicePerBoss"}},
            {"C117", new[]{"targetIndices"}},
            {"C118", new[]{"targetIndices"}},
            {"C119", new[]{"targetIndices","facesPerDie"}},
            {"C120", new[]{"delta","facesPerDie"}},
            {"C121", new[]{"delta","facesPerDie"}},
            {"C122", new[]{"pip"}},
            {"C123", new[]{"pips","lowPipDelta","highPipDelta","highPipFloor"}},
            {"C124", new[]{"delta"}},
            {"C125", new[]{"growthKind","growthStart","growthEvent"}},
            {"C126", new[]{"delta"}},
            {"C127", new[]{"minDice","sourceIndex"}},
            {"C129", new[]{"growthKind","growthStart","growthEvent"}},
            {"C130", new[]{"scoreMultiplier100"}},
            {"C131", new string[0]},
            {"C132", new[]{"growthKind","growthStart","growthEvent"}},
            {"C133", new[]{"goldPerBoss","goldPerPressure"}},
            {"C134", new[]{"growthKind","growthStart","growthEvent"}},
            {"C135", new[]{"baseAddPerItem","growthStart","growthEvent"}},
            {"C136", new[]{"dicePerStage"}},
            {"C137", new[]{"additivePerMatch100","retriggers"}},
            {"C138", new[]{"goldCost","scoreMultiplier100"}},
            {"C139", new[]{"goldPerStep","additivePerGoldStep100"}},
            {"C140", new string[0]},
            {"C141", new[]{"expireGrowth","initialAdditive100","decayPerClear100"}},
            {"C142", new[]{"scoreMultiplier100","retriggers","retriggersPerExtraPip"}},
            {"C143", new[]{"retriggers","requiredDice"}},
            {"C144", new[]{"growthStart","growthEvent"}},
            {"C146", new[]{"idempotent","minRedGroup","scoreMultiplier100"}},
            {"C147", new[]{"additivePerPoolDie100","retriggersPerPoolDie","maxRetriggers"}},
            {"C148", new[]{"additivePerUnusedRoll100","growthStart","growthEvent","retriggers"}},
            {"C149", new[]{"requiredDice","scoreMultiplier100"}},
            {"C150", new[]{"additivePerPreviousSubmit100"}},
            {"C151", new[]{"additivePerEmptyOrdinarySlot100","multiplierPerEmptyOrdinarySlot100"}},
            {"C152", new[]{"rarity","additivePerCommon100"}},
            {"C153", new[]{"submissionOrdinal","growthStart","growthEvent","retriggers"}},
            {"C154", new[]{"freeUnlocksPerHand"}},
            {"C155", new[]{"minFours","minOnes","scoreMultiplier100","enhancedScoreMultiplier100"}},
            {"C156", new[]{"targetDivisor","growthStart","growthEvent"}},
            // v1.1.3 (docs/specs/v113/RULES_DELTA.md 6.1)
            {"C157", new[]{"scoreMultiplier100","perMissingDie100","maxScoreMultiplier100"}},
            {"C158", new[]{"echoMultiplier100","maxRepeatedScores"}}, // v1.1.6 (RULES_DELTA 6.1): the cap
            // v1.1.5 (docs/specs/v115/RULES_DELTA.md 5): the three new cards.
            {"C159", new[]{"baseMultiplier100","perExtraPip100"}},
            {"C160", new[]{"baseAddPerRetrigger"}},
            {"C161", new[]{"growthStart","growthEvent"}}
        };
        // v1.1.6 (docs/specs/v116/RULES_DELTA.md 7-a): the keys of each card's diamondParameters, exactly as tools/v116_config.py
        // writes them (DIAMOND_PARAMS.md plus growthReadingMultiplier100 / growthExcessMultiplier100 for the growth cards).
        // A diamond source reads these over the one-star parameters; a key that is not listed here reads the one-star value.
        private static readonly Dictionary<string, string[]> DiamondParameters = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            {"C01", new[]{"goldPerValidSubmission"}},
            {"C02", new[]{"scoreMultiplier100"}},
            {"C03", new[]{"retriggers"}},
            {"C05", new[]{"rollGrant"}},
            {"C06", new[]{"baseAddPerDistinctPip"}},
            {"C07", new string[0]},
            {"C08", new[]{"growthReadingMultiplier100"}},
            {"C09", new[]{"scoreMultiplier100"}},
            {"C10", new[]{"perDieAdd"}},
            {"C11", new[]{"growthReadingMultiplier100"}},
            {"C12", new[]{"oddPerDieAdd"}},
            {"C13", new[]{"oddPerDieAdd"}},
            {"C14", new[]{"growthReadingMultiplier100"}},
            {"C15", new string[0]},
            {"C17", new[]{"perDieAdd"}},
            {"C18", new[]{"growthReadingMultiplier100"}},
            {"C19", new[]{"minOneAdd100","minTwoAdd100","retriggers"}},
            {"C20", new[]{"perDieAdd","retriggers"}},
            {"C21", new[]{"capacityDelta","perDieAdd"}},
            {"C22", new[]{"capacityDelta","perDieAdd"}},
            {"C24", new[]{"perDieAdd"}},
            {"C25", new[]{"redGroupBonus"}},
            {"C26", new[]{"maxRequiredDice"}},
            {"C27", new[]{"baseAddPerDistinctPairedPip"}},
            {"C28", new[]{"growthReadingMultiplier100"}},
            {"C29", new[]{"lengthReductionPerSource","additiveBonus100"}},
            {"C30", new[]{"additiveBonus100"}},
            {"C31", new[]{"scoreMultiplier100"}},
            {"C32", new[]{"additiveBonus100"}},
            {"C33", new[]{"scoreMultiplier100"}},
            {"C34", new[]{"probabilityPointsPerSource","perDieAdd"}},
            {"C35", new[]{"probabilityPointsPerSource","perDieAdd"}},
            {"C36", new[]{"delta","allSubmittedDice"}},
            {"C37", new[]{"delta","allSubmittedDice"}},
            {"C38", new[]{"allSubmittedDice"}},
            {"C39", new[]{"perDieAdd"}},
            {"C40", new[]{"growthReadingMultiplier100"}},
            {"C41", new string[0]},
            {"C42", new[]{"scoreMultiplier100"}},
            {"C43", new[]{"levelAddPerSource"}},
            {"C44", new[]{"baseAddPerFrozenGold"}},
            {"C45", new[]{"matchingDieContributionMultiplier"}},
            {"C46", new[]{"additiveBonus100"}},
            {"C47", new[]{"additivePerController100","multiplierPerController100"}},
            {"C48", new[]{"baseAddPerEmptySubmitSlot"}},
            {"C49", new[]{"additivePerFive100","retriggers"}},
            {"C50", new[]{"baseAdd"}},
            {"C51", new[]{"growthReadingMultiplier100"}},
            {"C52", new[]{"sellPriceAddPerSuccessfulStageFinalize"}},
            {"C53", new[]{"factorUnits2"}},
            {"C54", new[]{"growthExcessMultiplier100"}},
            {"C55", new[]{"growthReadingMultiplier100"}},
            {"C56", new[]{"growthReadingMultiplier100"}},
            {"C57", new[]{"growthReadingMultiplier100"}},
            {"C58", new[]{"growthExcessMultiplier100"}},
            {"C59", new[]{"growthReadingMultiplier100"}},
            {"C60", new[]{"growthReadingMultiplier100"}},
            {"C61", new[]{"growthReadingMultiplier100"}},
            {"C62", new[]{"growthReadingMultiplier100"}},
            {"C63", new[]{"additivePerPermanentDie100"}},
            {"C64", new[]{"retriggers"}},
            {"C65", new[]{"retriggers"}},
            {"C66", new[]{"retriggers"}},
            {"C67", new[]{"retriggers"}},
            {"C68", new[]{"retriggers"}},
            {"C69", new[]{"retriggers"}},
            {"C70", new[]{"baseAddPerPoolDie"}},
            {"C71", new[]{"stepNumerator","stepDenominator"}},
            {"C72", new[]{"poolPipSumMultiplier"}},
            {"C73", new[]{"additivePerPoolRed100"}},
            {"C74", new[]{"scoreMultiplier100","additiveBonus100"}},
            {"C75", new[]{"growthReadingMultiplier100"}},
            {"C76", new[]{"baseAddPerExtraRoll"}},
            {"C77", new[]{"growthReadingMultiplier100"}},
            {"C80", new[]{"baseAddPerPair","retriggers"}},
            {"C81", new[]{"growthReadingMultiplier100"}},
            {"C82", new[]{"scoreMultiplier100"}},
            {"C83", new[]{"growthReadingMultiplier100"}},
            {"C84", new[]{"growthReadingMultiplier100"}},
            {"C85", new[]{"growthReadingMultiplier100"}},
            {"C86", new[]{"stepNumerator","stepDenominator"}},
            {"C87", new[]{"stepNumerator","stepDenominator"}},
            {"C88", new[]{"additiveBonus100"}},
            {"C89", new[]{"stepNumerator","stepDenominator"}},
            {"C91", new[]{"additiveBonus100","retriggers"}},
            {"C92", new[]{"perDieAdd","retriggers"}},
            {"C93", new[]{"dieContributionMultiplier"}},
            {"C94", new[]{"oppositePipMultiplier"}},
            {"C95", new[]{"goldPerStage"}},
            {"C96", new[]{"interestPrincipalAdd"}},
            {"C97", new[]{"goldPerTrigger"}},
            {"C98", new[]{"priceDelta"}},
            {"C99", new[]{"saleBonusPerStage"}},
            {"C100", new[]{"growthExcessMultiplier100"}},
            {"C101", new[]{"scoreMultiplier100"}},
            {"C102", new[]{"growthReadingMultiplier100"}},
            {"C103", new[]{"scoreMultiplier100","strictScoreMultiplier100","looseScoreMultiplier100"}},
            {"C104", new[]{"additiveBonus100"}},
            {"C105", new[]{"additiveBonus100","retriggers"}},
            {"C106", new[]{"additiveBonus100","retriggers"}},
            {"C107", new[]{"perDieAdd"}},
            {"C108", new[]{"baseAddPerPip"}},
            {"C109", new[]{"retriggers","evenRetriggers"}},
            {"C110", new[]{"itemsPerStage"}},
            {"C111", new[]{"giftChoices","giftPicks"}},
            {"C112", new[]{"cardsPerStage"}},
            {"C113", new[]{"giftChoices","giftPicks"}},
            {"C114", new[]{"enchantsPerBoss"}},
            {"C115", new[]{"passes"}},
            {"C116", new[]{"dicePerBoss"}},
            {"C117", new[]{"allSubmittedDice"}},
            {"C118", new[]{"allFaces"}},
            {"C119", new[]{"facesPerDie"}},
            {"C120", new[]{"passes"}},
            {"C121", new[]{"passes"}},
            {"C122", new[]{"alsoOppositeFace"}},
            {"C123", new[]{"alsoOppositeFace"}},
            {"C124", new[]{"weightToCap","perDieAddAtCap"}},
            {"C125", new[]{"growthExcessMultiplier100"}},
            {"C126", new[]{"pipToMax","baseAddPerPoolDie"}},
            {"C127", new[]{"allOtherDice"}},
            {"C129", new[]{"growthReadingMultiplier100"}},
            {"C130", new[]{"scoreMultiplier100"}},
            {"C131", new[]{"uses"}},
            {"C132", new[]{"growthReadingMultiplier100"}},
            {"C133", new[]{"goldPerBoss","goldPerPressure"}},
            {"C134", new[]{"growthReadingMultiplier100"}},
            {"C135", new[]{"baseAddPerItem","growthReadingMultiplier100"}},
            {"C136", new[]{"dicePerStage","temporaryDiceCap"}},
            {"C137", new[]{"additivePerMatch100","retriggers"}},
            {"C138", new[]{"scoreMultiplier100"}},
            {"C139", new[]{"additivePerGoldStep100"}},
            {"C140", new[]{"goldPerSale"}},
            {"C141", new[]{"initialAdditive100","decayPerClear100"}},
            {"C142", new[]{"scoreMultiplier100"}},
            {"C143", new[]{"retriggers"}},
            {"C144", new[]{"growthReadingMultiplier100"}},
            {"C146", new[]{"redGroupBonus"}},
            {"C147", new[]{"additivePerPoolDie100","retriggersPerPoolDie","maxRetriggers"}},
            {"C148", new[]{"additivePerUnusedRoll100","growthReadingMultiplier100","retriggers"}},
            {"C149", new[]{"scoreMultiplier100"}},
            {"C150", new[]{"additivePerPreviousSubmit100"}},
            {"C151", new[]{"additivePerEmptyOrdinarySlot100","multiplierPerEmptyOrdinarySlot100"}},
            {"C152", new[]{"additivePerCommon100"}},
            {"C153", new[]{"growthReadingMultiplier100","retriggers"}},
            {"C154", new[]{"freeUnlocksPerHand"}},
            {"C155", new[]{"scoreMultiplier100","enhancedScoreMultiplier100"}},
            {"C156", new[]{"growthReadingMultiplier100"}},
            {"C157", new[]{"scoreMultiplier100","perMissingDie100","maxScoreMultiplier100"}},
            {"C158", new[]{"echoMultiplier100"}},
            {"C159", new[]{"baseMultiplier100","perExtraPip100"}},
            {"C160", new[]{"baseAddPerRetrigger"}},
            {"C161", new[]{"growthReadingMultiplier100"}}
        };

        public static void Validate(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > 4 * 1024 * 1024)
                throw new ArgumentException("Configuration JSON is empty or too large.");
            var reader = new Reader(json);
            Node root = reader.Value(0);
            reader.End();
            ValidateNode(root, typeof(GameConfig), "$", null);
        }

        /// <summary>v1.1.6 (RULES_DELTA 9): JsonUtility has no nested arrays, so each die of a starting set (a bare array of six
        /// faces in the file) is wrapped as {"faces":[...]}. Nothing else of the text changes. Call after <see cref="Validate"/>.</summary>
        public static string WrapStartingSetDice(string json)
        {
            var reader = new Reader(json); Node root = reader.Value(0); reader.End();
            if (root.kind != 'o' || !root.fields.TryGetValue("startingSets", out Node sets) || sets.kind != 'a') return json;
            var dice = new List<Node>();
            foreach (var set in sets.items) if (set.kind == 'o' && set.fields.TryGetValue("dice", out Node list) && list.kind == 'a') dice.AddRange(list.items.Where(d => d.kind == 'a'));
            var text = new StringBuilder(json);
            foreach (var die in dice.OrderByDescending(d => d.start)) { text.Insert(die.end, "}"); text.Insert(die.start, "{\"faces\":"); }
            return text.ToString();
        }

        /// <summary>v1.1.6 (RULES_DELTA 2.2-a, 7-a): the parameters a diamond source of card `id` reads: a copy of the one-star
        /// parameters with every key of the card's diamondParameters laid over it.</summary>
        internal static ControllerParameters MergeDiamond(string id, ControllerParameters oneStar, ControllerParameters diamond)
        {
            if (id == null || oneStar == null || !DiamondParameters.TryGetValue(id, out string[] keys)) throw new ArgumentException("Unknown controller ID for diamond parameters: " + id);
            if (keys.Length > 0 && diamond == null) throw new InvalidOperationException("Missing diamondParameters: " + id);
            var merged = new ControllerParameters();
            foreach (var field in typeof(ControllerParameters).GetFields(BindingFlags.Instance | BindingFlags.Public))
                field.SetValue(merged, field.GetValue(Array.IndexOf(keys, field.Name) >= 0 ? diamond : oneStar));
            return merged;
        }
        /// <summary>The keys card `id` writes in diamondParameters (empty for a card whose diamond differs by rule only).</summary>
        internal static string[] DiamondKeys(string id) => DiamondParameters.TryGetValue(id, out string[] keys) ? (string[])keys.Clone() : Array.Empty<string>();

        private static void ValidateNode(Node node, Type type, string path, string parameterId, bool diamond = false)
        {
            if (type == typeof(string)) { Require(node.kind == 's' || (path.EndsWith(".riskTarget", StringComparison.Ordinal) && node.kind == '0'), path + " requires string."); return; }
            if (type == typeof(bool)) { Require(node.kind == 'b', path + " requires boolean."); return; }
            if (type == typeof(int) || type == typeof(uint) || type == typeof(float))
            {
                Require(node.kind == 'n', path + " requires number.");
                if (type == typeof(int)) Require(int.TryParse(node.text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _), path + " requires int32.");
                else if (type == typeof(uint)) Require(uint.TryParse(node.text, NumberStyles.None, CultureInfo.InvariantCulture, out _), path + " requires uint32.");
                else Require(float.TryParse(node.text, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) && !float.IsNaN(f) && !float.IsInfinity(f), path + " requires finite float.");
                return;
            }
            if (type.IsArray)
            {
                Require(node.kind == 'a', path + " requires array.");
                for (int i = 0; i < node.items.Count; i++) ValidateNode(node.items[i], type.GetElementType(), path + "[" + i + "]", null);
                return;
            }
            // v1.1.6: a starting-set die is a bare array of faces in the file (WrapStartingSetDice wraps it for JsonUtility).
            if (type == typeof(StartingSetDie)) { ValidateNode(node, typeof(StartingSetFace[]), path, null); return; }
            Require(node.kind == 'o', path + " requires object.");
            // Public DTO fields form the exact JSON contract, including faceValue and faceText on controllers.
            FieldInfo[] fields = type.GetFields(BindingFlags.Instance | BindingFlags.Public);
            if (type == typeof(ControllerParameters))
            {
                var table = diamond ? DiamondParameters : Parameters;
                Require(parameterId != null && table.ContainsKey(parameterId), path + " has unknown controller ID.");
                var required = new HashSet<string>(table[parameterId], StringComparer.Ordinal);
                fields = fields.Where(f => required.Contains(f.Name)).ToArray();
                Require(fields.Length == required.Count, path + " names a parameter the contract does not know.");
            }
            Func<FieldInfo, string> jsonName = f => type == typeof(RequiredPipCounts) ? f.Name.Substring(3) : f.Name;
            var names = new HashSet<string>(fields.Select(jsonName), StringComparer.Ordinal);
            // v1.1.6: a starting set writes only the colours that do not start at level 0.
            if (type == typeof(StartingSetColorLevels)) { Require(node.fields.Keys.All(names.Contains), path + " has unknown fields."); fields = fields.Where(f => node.fields.ContainsKey(f.Name)).ToArray(); }
            else Require(node.fields.Count == names.Count && names.SetEquals(node.fields.Keys), path + " has missing or unknown fields.");
            string controllerId = type == typeof(ControllerDefinition) ? node.fields["id"].text : null;
            foreach (var field in fields)
                ValidateNode(node.fields[jsonName(field)], field.FieldType, path + "." + jsonName(field), field.Name == "parameters" || field.Name == "diamondParameters" ? controllerId : null, field.Name == "diamondParameters");
        }

        private static void Require(bool condition, string message)
        { if (!condition) throw new ArgumentException("Configuration JSON: " + message); }
        private sealed class Node
        {
            public char kind;
            public string text;
            // v1.1.6: where the value stands in the input, [start, end).
            public int start, end;
            public Dictionary<string, Node> fields;
            public List<Node> items;
        }
        private sealed class Reader
        {
            private readonly string input;
            private int index;
            private static readonly Regex Number = new Regex(@"^-?(0|[1-9][0-9]*)(\.[0-9]+)?([eE][+-]?[0-9]+)?$", RegexOptions.CultureInvariant);
            public Reader(string input) { this.input = input; }
            private void Whitespace() { while (index < input.Length && (input[index] == ' ' || input[index] == '\r' || input[index] == '\n' || input[index] == '\t')) index++; }
            public void End() { Whitespace(); Require(index == input.Length, "Trailing input."); }
            private char Peek() { Whitespace(); Require(index < input.Length, "Unexpected end."); return input[index]; }
            private void Take(char expected) { Require(Peek() == expected, "Expected '" + expected + "'."); index++; }
            public Node Value(int depth)
            {
                Peek(); int start = index; Node node = Read(depth);
                node.start = start; node.end = index; return node;
            }
            private Node Read(int depth)
            {
                Require(depth <= 32, "Excessive nesting.");
                char ch = Peek();
                if (ch == '{')
                {
                    index++;
                    var n = new Node { kind = 'o', fields = new Dictionary<string, Node>(StringComparer.Ordinal) };
                    if (Peek() == '}') { index++; return n; }
                    while (true)
                    {
                        string key = String(); Take(':');
                        Require(!n.fields.ContainsKey(key), "Duplicate field '" + key + "'.");
                        n.fields.Add(key, Value(depth + 1));
                        char next = Peek(); index++;
                        if (next == '}') return n;
                        Require(next == ',', "Expected comma/object end.");
                    }
                }
                if (ch == '[')
                {
                    index++;
                    var n = new Node { kind = 'a', items = new List<Node>() };
                    if (Peek() == ']') { index++; return n; }
                    while (true)
                    {
                        n.items.Add(Value(depth + 1));
                        char next = Peek(); index++;
                        if (next == ']') return n;
                        Require(next == ',', "Expected comma/array end.");
                    }
                }
                if (ch == '"') return new Node { kind = 's', text = String() };
                int begin = index;
                while (index < input.Length && input[index] != ',' && input[index] != ']' && input[index] != '}' && !char.IsWhiteSpace(input[index])) index++;
                string token = input.Substring(begin, index - begin);
                if (token == "true" || token == "false") return new Node { kind = 'b', text = token };
                if (token == "null") return new Node { kind = '0' };
                Require(Number.IsMatch(token), "Invalid JSON token.");
                return new Node { kind = 'n', text = token };
            }
            private string String()
            {
                Take('"');
                var result = new StringBuilder();
                while (index < input.Length)
                {
                    char ch = input[index++];
                    if (ch == '"') return result.ToString();
                    Require(ch >= ' ', "Unescaped control in string.");
                    if (ch != '\\') { result.Append(ch); continue; }
                    Require(index < input.Length, "Incomplete string escape.");
                    char escaped = input[index++];
                    switch (escaped)
                    {
                        case '"': case '\\': case '/': result.Append(escaped); break;
                        case 'b': result.Append('\b'); break;
                        case 'f': result.Append('\f'); break;
                        case 'n': result.Append('\n'); break;
                        case 'r': result.Append('\r'); break;
                        case 't': result.Append('\t'); break;
                        case 'u':
                            Require(index + 4 <= input.Length, "Incomplete Unicode escape.");
                            Require(ushort.TryParse(input.Substring(index, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort code), "Invalid Unicode escape.");
                            result.Append((char)code); index += 4; break;
                        default: throw new ArgumentException("Configuration JSON: Unknown string escape.");
                    }
                }
                throw new ArgumentException("Configuration JSON: Unterminated string.");
            }
        }
    }
}
