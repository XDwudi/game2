// Simulator-only stand-in for Core/Rules/ConfigValidation.cs.
// The shipped Validate() pins the released values (prices, red table, interest, stage flow ...). A balance candidate
// changes exactly those values, so here only structural checks remain. Accessors and constants that the rules core
// calls (Enchantment .. Loot, ModifierEffects, Opposite, ValidateFaces, Check) are copied unchanged from the real file.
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
        // p1.1.2: the same list as Core/Rules/ConfigValidation.cs (14 codes retired, 8 added).
        public static readonly string[] ModifierEffects = { "SealOdd", "SealHigh", "SealRed", "SealHighest", "SealAlternate", "SmallHandsOnly", "NoRepeatHand", "HandHalf", "ZeroLevels", "LevelsDown", "NoRed", "NoBlue", "FirstHalf", "LaterHalf", "GrowthHalf", "EnchantSilence", "RollsDelta", "RollsFixed", "SubmissionsDelta", "CapacityDelta", "TargetPercent", "NoItems", "TollPerRoll", "DisableRandomPerHand", "MultiplierHalf", "ShrinkingSubmissions", "BaseAddHalf", "PipFlip" };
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
            return Regex.Replace(json, "(\"requiredCounts\"\\s*:\\s*\\{)([^{}]*)(\\})", m => m.Groups[1].Value + Regex.Replace(m.Groups[2].Value, "\"([23])\"(?=\\s*:)", x => "\"pip" + x.Groups[1].Value + "\"") + m.Groups[3].Value);
        }
        public void Validate()
        {
            Check(controllers != null && handDefinitions != null && handDefinitions.Length == 13 && stages != null && stages.Length > 0, "Structure.");
            Check(redRewards != null && redRewards.Length == 9, "Red rewards.");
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
            foreach (var m in bossModifiers.Where(m => m.effects.Contains("TargetPercent")))
                Check(m.amount > 100 && stages.Where(s => s.stageKind == "boss").All(s => (ExactScoreMath.Parse(s.normalTarget) * m.amount) % 200 == 0), "TargetPercent must keep boss targets even integers: " + m.id);
            // p1.1.1 section 11: normal targets are even and a pressure target is exactly 3/2 of the normal one.
            foreach (var s in stages) Check(ExactScoreMath.Parse(s.normalTarget) > 0 && ExactScoreMath.Parse(s.normalTarget) % 2 == 0 && (!s.riskEnabled || ExactScoreMath.Parse(s.riskTarget) * 2 == ExactScoreMath.Parse(s.normalTarget) * 3), "Stage target: " + s.stageId);
            // p1.1.1 structure the simulator relies on: the unique multiplier list and the growth catch-up steps.
            Check(shop != null && shop.uniqueControllerIds != null && growthCatchupPerCycle != null && enchantRules != null && enchantRules.shopChanceByCyclePercent != null && enchantRules.shopChanceByCyclePercent.Length == 8, "p1.1.1 shop and growth fields.");
        }
        public string Opposite(string id)
        {
            switch (id) { case "F01": return faceOpposites.F01; case "F02": return faceOpposites.F02; case "F03": return faceOpposites.F03; case "F04": return faceOpposites.F04; case "F05": return faceOpposites.F05; case "F06": return faceOpposites.F06; default: throw new ArgumentException("Unknown face ID: " + id); }
        }
        public void ValidateFaces(FaceState[] faces)
        {
            Check(faces != null && faces.Length == 6 && faces.Select(f => f.faceId).Distinct().Count() == 6, "Faces.");
            foreach (var f in faces) Check(f.permanentPip >= minPipValue && f.permanentPip <= maxPipValue && (f.baseColor == "red" || f.baseColor == "blue") && f.baseWeight > 0 && (f.texture == "none" || f.texture == "smooth" || f.texture == "rough"), "Invalid face: " + f.faceId);
        }
        internal static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
