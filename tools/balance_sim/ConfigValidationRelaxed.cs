// Simulator-only stand-in for Core/Rules/ConfigValidation.cs.
// The shipped Validate() pins the released values (prices, red table, interest, stage flow ...). A balance candidate
// changes exactly those values, so here only structural checks remain. Accessors and constants that the rules core
// calls (Enchantment .. Loot, Difficulty / StageNormalTarget / StageRiskTarget, ModifierEffects,
// ValidateFaces, Check) are copied unchanged from the real file. p1.1.7: the die kinds (Opposite, KindOf, MaxPip ...) are in
// Core/Rules/DieKinds.cs, which the simulator compiles as it is.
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
        // p1.0.0
        public BossModifierDefinition Modifier(string id) => Required(bossModifiers, d => d.id, id);
        public LootKindDefinition Loot(string id) => Required(lootKinds, d => d.id, id);
        // p1.1.5 (docs/specs/v115/RULES_DELTA.md 8): copied unchanged from the real file. The targets live in `difficulties`.
        public const string DefaultDifficultyId = "D1";
        // p1.1.6 (RULES_DELTA 4): copied unchanged from the real file.
        public const string DiamondLootKindId = "L7";
        public DifficultyDefinition Difficulty(string id) => Required(difficulties, d => d.id, string.IsNullOrEmpty(id) ? DefaultDifficultyId : id);
        // p1.1.6 (RULES_DELTA 9, M2): the starting-set accessors the session calls, copied unchanged from the real file.
        public const string StandardSetId = "std";
        // p1.1.7 (docs/specs/v117/RULES_DELTA.md 4): the seven sets.
        public static readonly string[] StartingSetIds = { "std", "red", "elite", "ladder", "pairs", "gold", "oct" };
        public StartingSetDefinition StartingSet(string id) => Required(startingSets, s => s.id, string.IsNullOrEmpty(id) ? StandardSetId : id);
        public bool IsStartingSet(string id) => string.IsNullOrEmpty(id) || (startingSets != null && startingSets.Any(s => s != null && s.id == id));
        public int StartingColorLevel(StartingSetDefinition set, string colorId)
            => set == null || set.colorLevels == null ? 0 : colorId == "all_blue" ? set.colorLevels.all_blue : colorId == "all_red" ? set.colorLevels.all_red : 0;
        public string StageNormalTarget(string difficultyId, int stageIndex) => Difficulty(difficultyId).normalTargets[stageIndex];
        public string StageRiskTarget(string difficultyId, int stageIndex)
            => stages[stageIndex].riskEnabled ? ExactScoreMath.SaveDecimal(ExactScoreMath.Parse(StageNormalTarget(difficultyId, stageIndex)) * 3 / 2) : null;
        // p1.1.2: the same list as Core/Rules/ConfigValidation.cs (14 codes retired, 8 added).
        public static readonly string[] ModifierEffects = { "SealOdd", "SealHigh", "SealRed", "SealHighest", "SealAlternate", "SmallHandsOnly", "NoRepeatHand", "HandHalf", "ZeroLevels", "LevelsDown", "NoRed", "NoBlue", "FirstHalf", "LaterHalf", "GrowthHalf", "EnchantSilence", "RollsDelta", "RollsFixed", "SubmissionsDelta", "CapacityDelta", "TargetPercent", "NoItems", "TollPerRoll", "DisableRandomPerHand", "MultiplierHalf", "BestHandOnly", "BaseAddHalf", "PipFlip" };
        private static T Required<T>(T[] entries, Func<T, string> key, string id)
        {
            if (entries == null) throw new InvalidOperationException("Configuration is not loaded.");
            foreach (T entry in entries) if (key(entry) == id) return entry;
            throw new ArgumentException("Unknown configured ID: " + id, nameof(id));
        }
        public static void ValidateJson(string json) => ConfigJsonContract.Validate(json);
        public static string PrepareJsonForUnity(string json)
        {
            ValidateJson(json);
            json = ConfigJsonContract.WrapStartingSetDice(json); // p1.1.6 (RULES_DELTA 9): copied from the real file
            return Regex.Replace(json, "(\"requiredCounts\"\\s*:\\s*\\{)([^{}]*)(\\})", m => m.Groups[1].Value + Regex.Replace(m.Groups[2].Value, "\"([23])\"(?=\\s*:)", x => "\"pip" + x.Groups[1].Value + "\"") + m.Groups[3].Value);
        }
        // p1.1.6 (RULES_DELTA 13.1 A30): the session refers to it; only the E07 replay test of the game uses it.
        internal void ValidateE07Control() => throw new NotSupportedException("The E07 control configuration is for the replay test only.");
        public void Validate()
        {
            // p1.1.5 (RULES_DELTA 2.3): 14 hand rows, scatter the last one (the fast scorer's hand indices rely on that order).
            Check(controllers != null && handDefinitions != null && handDefinitions.Length == 14 && handDefinitions[13].id == "scatter" && stages != null && stages.Length > 0, "Structure.");
            Check(redRewards != null && redRewards.Length == 9, "Red rewards.");
            ValidateDieKinds();
            ValidateFaces(DiceFactory.CreateStandard(this, 1).faces);
            // p1.0.0 structure: complete three-stage cycles, a usable boss pool for every cycle, loot kinds, and stage
            // targets that keep the pressure target and every TargetPercent modifier an integer.
            Check(stages.Length % 3 == 0 && stages.All(s => s.stageKind == "normal" || s.stageKind == "pressure" || s.stageKind == "boss"), "Stage cycles.");
            Check(bossModifiers != null && bossModifiers.Length > 0 && bossModifiers.All(m => m != null && m.effects != null && m.effects.Length > 0 && m.effects.All(e => ModifierEffects.Contains(e))), "Boss modifiers.");
            // p1.1.2 (RULES_DELTA 2): windows inside the cycles, a final pool, and at least one modifier for every
            // regular cycle (the widened draw always finds one); a TargetPercent keeps every boss target an even integer.
            int cycles = stages.Length / 3;
            Check(bossModifiers.All(m => m.minCycle == cycles ? m.maxCycle == cycles : m.minCycle >= 1 && m.minCycle <= m.maxCycle && m.maxCycle < cycles), "Boss windows.");
            Check(bossModifiers.Count(m => m.minCycle == cycles) >= 1 && bossModifiers.Count(m => m.minCycle < cycles) >= cycles - 1, "Boss pools.");
            Check(lootKinds != null && lootKinds.Length >= 2 && lootKinds.All(k => k != null && k.weight > 0 && k.picks >= 1), "Loot kinds.");
            // p1.1.5 (RULES_DELTA 8.2): the targets live in `difficulties` (D1..D5). The checks are the shipped
            // ConfigValidation.ValidateDifficulties ones (minus the text-length check): 24 positive even decimal targets per
            // tier, each stage 1.10-2.80 times the one before, a target never falling as the tier rises, and every boss
            // target still even under every TargetPercent modifier. The pressure target is normal x 1.5 by rule (an even
            // normal target keeps it whole). The values themselves are free: candidate configs change exactly these.
            Check(difficulties != null && difficulties.Select(d => d?.id).SequenceEqual(new[] { "D1", "D2", "D3", "D4", "D5" }), "Difficulties D1..D5 in order.");
            for (int t = 0; t < difficulties.Length; t++)
            {
                var d = difficulties[t];
                Check(!string.IsNullOrWhiteSpace(d.displayName) && !string.IsNullOrWhiteSpace(d.shortText) && d.normalTargets != null && d.normalTargets.Length == stages.Length, "Difficulty: " + d.id);
                for (int i = 0; i < stages.Length; i++)
                {
                    var target = ExactScoreMath.Parse(d.normalTargets[i]);
                    Check(target > 0 && target % 2 == 0 && ExactScoreMath.SaveDecimal(target) == d.normalTargets[i], "Difficulty target: " + d.id + " stage " + (i + 1));
                    if (i > 0) { var before = ExactScoreMath.Parse(d.normalTargets[i - 1]); Check(target * 100 >= before * 110 && target * 100 <= before * 280, "Difficulty step: " + d.id + " stage " + (i + 1)); }
                    if (t > 0) Check(target >= ExactScoreMath.Parse(difficulties[t - 1].normalTargets[i]), "Difficulty order at stage " + (i + 1) + " (" + d.id + ")");
                }
            }
            foreach (var m in bossModifiers.Where(m => m.effects.Contains("TargetPercent")))
                Check(m.amount > 100 && difficulties.All(d => Enumerable.Range(0, stages.Length).Where(i => stages[i].stageKind == "boss").All(i => (ExactScoreMath.Parse(d.normalTargets[i]) * m.amount) % 200 == 0)), "TargetPercent must keep boss targets even integers: " + m.id);
            // p1.1.1 structure the simulator relies on: the unique multiplier list and the growth catch-up steps.
            Check(shop != null && shop.uniqueControllerIds != null && growthCatchupPerCycle != null && enchantRules != null && enchantRules.shopChanceByCyclePercent != null && enchantRules.shopChanceByCyclePercent.Length == 8, "p1.1.1 shop and growth fields.");
            // p1.1.6 W5B (RULES_DELTA 9, 12-b): the starting sets, as the real ValidateStartingSets checks their structure (the
            // display texts are not checked): the seven sets in order, legal dice of one kind each, known cards, levels and limits
            // inside a run's, a card that can be a trait, and the standard set equal to diceDefinition x initialDiceCount (what
            // C157 and verify's "standard face" read), without a trait or eight-sided dice.
            Check(startingSets != null && startingSets.Select(s => s?.id).SequenceEqual(StartingSetIds), "Starting sets: the seven ids in order.");
            foreach (var s in startingSets)
            {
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
                Check(s.traitControllerId != null && (s.traitControllerId == "" || (controllers.Any(c => c.id == s.traitControllerId) && ControllerRules.CanBeTrait(this, s.traitControllerId) && !s.startControllerIds.Contains(s.traitControllerId))), "Starting set trait: " + s.id);
                Check(s.shopD8Percent >= 0 && s.shopD8Percent <= 100, "Starting set d8 share: " + s.id);
                // p1.2.0 (RULES_DELTA 7-b): the submit cells of the set and the list its shop leans to, as the real file checks them.
                Check(s.submitCapacityDelta >= 0 && s.submitCapacityDelta <= maxSubmitCapacity - initialSubmitCapacity, "Starting set submit cells: " + s.id);
                Check(s.shopFocusIds != null && (s.shopFocusIds.Length == 0 || s.shopFocusIds.Length >= 4) && s.shopFocusIds.Distinct(StringComparer.Ordinal).Count() == s.shopFocusIds.Length
                    && s.shopFocusIds.All(id => id != s.traitControllerId && controllers.Any(c => c.id == id && c.rarity != "common")), "Starting set shop list: " + s.id);
            }
            var std = startingSets[0];
            Check(std.dice.Length == initialDiceCount && std.dice.All(d => d.faces.Select(f => f.pipValue + ":" + f.colorId).SequenceEqual(diceDefinition.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => f.pipValue + ":" + f.colorId)))
                && std.startControllerIds.Length == 0 && std.colorLevels.all_blue == 0 && std.colorLevels.all_red == 0 && std.rollsPerHandDelta == 0 && std.initialControllerSlots == initialControllerSlots && std.maxOrdinaryControllerSlots == maxOrdinaryControllerSlots
                && std.traitControllerId == "" && std.shopD8Percent == 0 && std.submitCapacityDelta == 0 && std.shopFocusIds.Length == 0, "The standard set must equal diceDefinition x initialDiceCount (RULES_DELTA 12-b).");
            // p1.1.6 W5C (RULES_DELTA 10, 12-a): the endless block as the real ValidateEndless checks it (its structure only; the
            // values are free, the endless calibration changes them).
            ValidateEndless();
        }
        // p1.1.6 W5C: copied unchanged from the real file.
        private void ValidateEndless()
        {
            Check(endless != null && endless.growth100 > 100 && endless.growthStep100 >= 100 && endless.normalRatio100 > 0 && endless.normalRatio100 < endless.pressureRatio100 && endless.pressureRatio100 < 100 && endless.diamondLootGuaranteeEvery >= 1, "Endless numbers.");
            Check(endless.excludedModifierIds != null && endless.excludedModifierIds.Distinct(StringComparer.Ordinal).Count() == endless.excludedModifierIds.Length && endless.excludedModifierIds.All(id => bossModifiers.Any(m => m.id == id)) && bossModifiers.Length > endless.excludedModifierIds.Length, "Endless modifier pool.");
        }
        // p1.1.7 (RULES_DELTA 2.1): the structure of the two kinds as the real ValidateDieKinds checks it. The price thresholds
        // are free (a balance candidate may change them); the six-sided kind still repeats diceDefinition and maxPipValue.
        private void ValidateDieKinds()
        {
            Check(dieKinds != null && dieKinds.Length == 2 && dieKinds.All(k => k != null) && dieKinds.Select(k => k.id).SequenceEqual(new[] { SixSidedKindId, EightSidedKindId }), "Die kinds.");
            foreach (var k in dieKinds)
                Check(k.faceCount == k.maxPip && k.redPips != null && k.pipRange != null && k.lowRange != null && k.highRange != null && k.pipRange.SequenceEqual(new[] { minPipValue, k.maxPip })
                    && k.lowRange.SequenceEqual(new[] { 1, k.maxPip / 2 }) && k.highRange.SequenceEqual(new[] { k.maxPip / 2 + 1, k.maxPip }), "Die kind ranges: " + k.id);
            var six = dieKinds[0]; var eight = dieKinds[1];
            Check(six.faceIdPrefix == "F" && six.faceCount == 6 && six.maxPip == maxPipValue && diceDefinition.faces.Select(f => f.faceId).SequenceEqual(Enumerable.Range(1, six.faceCount).Select(six.FaceId)), "d6 must equal diceDefinition.");
            Check(eight.faceIdPrefix == "E" && eight.faceCount == 8, "d8.");
        }
        // p1.1.7: copied unchanged from the real file.
        public void ValidateFaces(FaceState[] faces)
        {
            int max = KindOf(faces).maxPip;
            foreach (var f in faces) Check(f.permanentPip >= minPipValue && f.permanentPip <= max && (f.baseColor == "red" || f.baseColor == "blue") && f.baseWeight > 0 && (f.texture == "none" || f.texture == "smooth" || f.texture == "rough"), "Invalid face: " + f.faceId);
        }
        internal static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
