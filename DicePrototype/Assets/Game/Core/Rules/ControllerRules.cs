using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCraft.Core
{
    /// <summary>Pure source resolution, equipment validation and explicitly supplied RNG enchant draws.</summary>
    public static class ControllerRules
    {
        public static ControllerInstance[] Resolve(SubmissionSnapshot s)
        {
            if (s.equippedControllers != null && s.equippedControllers.Length > 0) return s.equippedControllers;
            return (s.equippedControllerIds ?? Array.Empty<string>()).Select((id, i) => new ControllerInstance { definitionId = id, instanceId = "score-" + i, acquiredSerial = i + 1 }).ToArray();
        }
        public static MimicBinding[] FreezeBindings(IEnumerable<ControllerInstance> instances)
        {
            var all = instances.ToArray();
            return all.Select((c, i) => new { c, i }).Where(x => x.c.alive && x.c.definitionId == "C41")
                .Select(x => new MimicBinding { sourceInstanceId = x.c.instanceId, targetInstanceId = x.i + 1 < all.Length ? all[x.i + 1].instanceId : null }).ToArray();
        }
        /// <summary>v1.1.7 (RULES_DELTA 3-c): the id under which the trait takes part as a source and as the owner of its growth.
        /// No card instance ever has it.</summary>
        public const string TraitSourceId = "TRAIT";
        /// <summary>v1.1.7: a run without a trait has null, or after JsonUtility an object without a definition.</summary>
        public static bool HasTrait(TraitState trait) => trait != null && !string.IsNullOrEmpty(trait.definitionId);
        /// <summary>v1.1.7 (RULES_DELTA 7-a): a trait stores growth and nothing else, and grows only when a scored submission
        /// plans it. A card that keeps another state of its own (the mimic, C42, C45, C52, C53, C131, C137, C141) or grows at
        /// other moments (C51, C58 to C62, C100, C125, C129, C132, C134, C135, C161) would silently do less than its text says,
        /// a cultivation card pays its owner in resale value, and C54 halves its growth, which 7-c (a whole number of steps)
        /// does not allow; the configuration check refuses them all as traits.</summary>
        public static bool CanBeTrait(GameConfig cfg, string id) => IsActiveDefinition(id) && Array.IndexOf(OwnStateIds, id) < 0 && (!HasGrowth(id) || GrowsWhenScored(id)) && !cfg.Controller(id).isCultivation;
        private static readonly string[] OwnStateIds = { "C41", "C42", "C45", "C52", "C53", "C131", "C137", "C141" };
        /// <summary>The growth cards whose growth the after-score plan of their own submission carries, in whole steps.</summary>
        private static bool GrowsWhenScored(string id) => id != "C161" && (id == "C55" || id == "C56" || id == "C57" || IsGrowthHandAdd(id) || IsGrowthConditionalAdditive(id));
        /// <summary>The p1.1.6 form without a trait. Only the interface (UI/**), the runtime verification and older tests still
        /// call it; delete it once the interface package passes the trait (docs/specs/v117/R1_NOTES.md lists the calls).
        /// Nothing in Core/ or Runtime/Presentation/ may use it.</summary>
        public static AbilitySource[] ResolveSources(IEnumerable<ControllerInstance> instances, MimicBinding[] bindings = null, IEnumerable<string> disabledIds = null)
        {
            if (instances == null) throw new ArgumentNullException(nameof(instances));
            return ResolveSources(instances.ToArray(), bindings, disabledIds, null);
        }
        /// <summary>
        /// The effective abilities in order: the trait first (v1.1.7 RULES_DELTA 3-c: left of every card, one star, no
        /// enchantment, never disabled), then one entry per live card. `trait` has no default so that every caller decides.
        /// </summary>
        public static AbilitySource[] ResolveSources(ControllerInstance[] instances, MimicBinding[] bindings, IEnumerable<string> disabledIds, TraitState trait)
        {
            // v1.0: a controller disabled for the stage has no ability and cannot be copied; it still occupies its place.
            var disabled = new HashSet<string>(disabledIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            if (instances == null) throw new ArgumentNullException(nameof(instances));
            var all = instances;
            if (all.Any(c => c == null || string.IsNullOrEmpty(c.instanceId)) || all.Select(c => c.instanceId).Distinct(StringComparer.Ordinal).Count() != all.Length) throw new ArgumentException("Invalid controller instance IDs.");
            if (all.Any(c => !IsActiveDefinition(c.definitionId))) throw new ArgumentException("Unknown or retired controller definition.");
            var lookup = all.ToDictionary(c => c.instanceId, StringComparer.Ordinal);
            var frozen = bindings ?? FreezeBindings(all);
            if (frozen.Any(b => b == null || string.IsNullOrEmpty(b.sourceInstanceId)) || frozen.Select(b => b.sourceInstanceId).Distinct(StringComparer.Ordinal).Count() != frozen.Length) throw new ArgumentException("Invalid mimic bindings.");
            var map = frozen.ToDictionary(b => b.sourceInstanceId, b => b.targetInstanceId, StringComparer.Ordinal);
            var sources = new List<AbilitySource>();
            if (HasTrait(trait))
            {
                if (!IsActiveDefinition(trait.definitionId) || trait.state == null || lookup.ContainsKey(TraitSourceId)) throw new ArgumentException("Invalid trait.");
                sources.Add(new AbilitySource { emitterId = TraitSourceId, emitterDefinitionId = trait.definitionId, abilityId = trait.definitionId, stateOwnerId = TraitSourceId, state = trait.state.Clone(), enchantmentId = "none", orderIndex = -1, star = 1 });
            }
            for (int i = 0; i < all.Length; i++)
            {
                var emitter = all[i]; if (!emitter.alive) continue;
                var owner = disabled.Contains(emitter.instanceId) ? null : emitter; var seen = new HashSet<string>(StringComparer.Ordinal);
                // v1.1.6 (RULES_DELTA 2.5): a mimic chain reads one star as soon as one of its mimics is a one-star card;
                // a chain of diamond mimics reads the real star of the card at its end.
                bool diamondChain = true;
                while (owner != null && owner.definitionId == "C41")
                {
                    if (!seen.Add(owner.instanceId) || seen.Count > 32) throw new ArgumentException("Cyclic or excessive mimic chain.");
                    diamondChain &= owner.star == 2;
                    owner = map.TryGetValue(owner.instanceId, out string target) && !string.IsNullOrEmpty(target) && lookup.TryGetValue(target, out var candidate) && candidate.alive && !disabled.Contains(candidate.instanceId) ? candidate : null;
                }
                sources.Add(new AbilitySource { emitterId = emitter.instanceId, emitterDefinitionId = emitter.definitionId, abilityId = owner?.definitionId, stateOwnerId = owner?.instanceId, state = owner?.state?.Clone(), enchantmentId = emitter.enchantmentId, orderIndex = i,
                    star = owner == null ? 0 : diamondChain && owner.star == 2 ? 2 : 1, enchantmentIds = emitter.Enchantments() });
            }
            return sources.ToArray();
        }
        public static int SourceCount(IEnumerable<AbilitySource> sources, string abilityId) => sources.Count(s => s.abilityId == abilityId);
        /// <summary>v1.1.6 (RULES_DELTA 2.2-a): the one place a source reads its parameters: those of the card whose
        /// ability it has, at the star the source reads (a diamond reads the card's diamond parameters).</summary>
        public static ControllerParameters Parameters(GameConfig cfg, AbilitySource source) => cfg.Controller(source.abilityId).ParametersFor(source.star);
        /// <summary>v1.1.6 (RULES_DELTA 2.2-c, 7-d): the sum of one parameter over the effective sources of a card, each at its own star.</summary>
        public static int SourceSum(GameConfig cfg, IEnumerable<AbilitySource> sources, string abilityId, Func<ControllerParameters, int> value)
            => checked(sources.Where(s => s.abilityId == abilityId).Sum(s => value(Parameters(cfg, s))));
        private static bool IsActiveDefinition(string id)
            => id != null && id.Length >= 3 && id.Length <= 4 && id[0] == 'C' && int.TryParse(id.Substring(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int number) && number >= 1 && number <= LastControllerNumber && id == "C" + number.ToString("D2") && Array.IndexOf(RetiredControllerNumbers, number) < 0;
        /// <summary>v1.1.5: controller ids run C01-C161 (C159-C161 new, RULES_DELTA 5); these numbers are retired for good and
        /// never accepted (C78 and C79 since p1.1.3, RULES_DELTA 6.1).</summary>
        public const int LastControllerNumber = 161;
        private static readonly int[] RetiredControllerNumbers = { 4, 16, 23, 78, 79, 90, 128, 145 };
        /// <summary>v1.1.1: stable enchantment ids. base10 adds enchantRules.baseAdd to the base score, mult2 adds
        /// enchantRules.scoreAdd100 to the additive zone, slotless frees the ordinary slot.</summary>
        public const string BaseEnchantmentId = "base10", ScoreEnchantmentId = "mult2", SlotlessEnchantmentId = "slotless";
        private static readonly HashSet<string> GrowthAdditives = new HashSet<string>(new[] { "C51", "C56", "C57", "C60", "C61", "C129", "C132", "C134" }, StringComparer.Ordinal);
        private static readonly HashSet<string> GrowthMultipliers = new HashSet<string>(new[] { "C54", "C58", "C100", "C125" }, StringComparer.Ordinal);
        private static readonly HashSet<string> GrowthBases = new HashSet<string>(new[] { "C55", "C59", "C62" }, StringComparer.Ordinal);
        /// <summary>v1.1.1 growth cards (section 5). Additive: adds GrowthValue hundredths to the additive zone.
        /// Multiplier: multiplies the score by GrowthValue / 100. Base: adds GrowthValue points to the base score.</summary>
        public static bool IsGrowthAdditive(string id) => GrowthAdditives.Contains(id);
        public static bool IsGrowthMultiplier(string id) => GrowthMultipliers.Contains(id);
        public static bool IsGrowthBase(string id) => GrowthBases.Contains(id);
        // v1.1.5 (docs/specs/v115/RULES_DELTA.md 6.1): three growth kinds without a shop catch-up (their growthCatchup stays 0).
        // Hand: while the card triggers its value joins the hand multiplier. Conditional: while it triggers its value joins
        // the additive zone (C148 adds it to its per-roll bonus). Item base: C135's base points per held item = baseAddPerItem
        // + value. A real instance grows when its own source triggered (C148 by rolls left x event; C161 by its own rule).
        private static readonly HashSet<string> GrowthHandAdds = new HashSet<string>(new[] { "C11", "C81", "C83", "C84", "C85" }, StringComparer.Ordinal);
        private static readonly HashSet<string> GrowthConditionalAdditives = new HashSet<string>(new[] { "C08", "C14", "C18", "C28", "C40", "C75", "C77", "C102", "C144", "C148", "C153", "C156", "C161" }, StringComparer.Ordinal);
        public static bool IsGrowthHandAdd(string id) => GrowthHandAdds.Contains(id);
        public static bool IsGrowthConditionalAdditive(string id) => GrowthConditionalAdditives.Contains(id);
        public static bool IsGrowthPerItemBase(string id) => id == "C135";
        /// <summary>v1.1.5: a growth card of one of the three kinds that never receives a shop catch-up.</summary>
        public static bool IsUncaughtGrowth(string id) => GrowthHandAdds.Contains(id) || GrowthConditionalAdditives.Contains(id) || id == "C135";
        public static bool HasGrowth(string id) => GrowthAdditives.Contains(id) || GrowthMultipliers.Contains(id) || GrowthBases.Contains(id) || IsUncaughtGrowth(id);
        /// <summary>v1.1.1: what a growth card is worth now = configured start + catch-up + grown part, in the unit of the
        /// card. `halved` reads the grown part at half, rounded down (boss effect GrowthHalf); nothing is stored.</summary>
        public static long GrowthValue(GameConfig cfg, string abilityId, ControllerDynamicState state, bool halved = false)
        {
            if (!HasGrowth(abilityId) || state == null) throw new ArgumentException("Not a growth card.");
            return checked(cfg.Controller(abilityId).parameters.growthStart + state.growthCatchup + (halved ? state.growth / 2 : state.growth));
        }
        /// <summary>v1.1.6 (RULES_DELTA 2.3, 2.4-a): what a source reads from an additive, base, hand or conditional growth
        /// card (and C135): the one-star value (the grown part halved first under GrowthHalf), and for a diamond source
        /// growthReadingMultiplier100 hundredths of it (four times). The state itself never changes with the star.</summary>
        public static long GrowthReading(GameConfig cfg, AbilitySource source, bool halved = false)
        {
            long oneStar = GrowthValue(cfg, source.abilityId, source.state, halved);
            int factor = source.star == 2 ? Parameters(cfg, source).growthReadingMultiplier100 : 0;
            return factor > 0 ? checked(oneStar * factor / 100) : oneStar;
        }
        /// <summary>v1.1.6 (RULES_DELTA 2.3-d): the factor of a growth multiplier card (C54, C58, C100, C125) as a fraction.
        /// One star: g / 100. Diamond: 1 + growthExcessMultiplier100 / 100 x (g / 100 - 1), exact (for 1.5: (3g - 100) / 200).</summary>
        public static void GrowthMultiplier(GameConfig cfg, AbilitySource source, bool halved, out System.Numerics.BigInteger numerator, out System.Numerics.BigInteger denominator)
        {
            long g = GrowthValue(cfg, source.abilityId, source.state, halved);
            int excess = source.star == 2 ? Parameters(cfg, source).growthExcessMultiplier100 : 0;
            if (excess <= 0) { numerator = g; denominator = 100; return; }
            numerator = (System.Numerics.BigInteger)10000 + (System.Numerics.BigInteger)excess * (g - 100); denominator = 10000;
        }
        /// <summary>v1.1.1 section 9.3: a multiplier card that is never offered again while one is owned.</summary>
        public static bool IsUniqueController(string id, GameConfig cfg) => cfg.shop.uniqueControllerIds.Contains(id);
        /// <summary>True when an offer of `id` must be filtered out because a live copy of that unique card is owned.</summary>
        public static bool OwnsUniqueController(IEnumerable<ControllerInstance> instances, string id, GameConfig cfg)
            => IsUniqueController(id, cfg) && instances.Any(c => c != null && c.alive && c.definitionId == id);
        /// <summary>v1.0: C141 counts cleared stages in the same field without being a growth card.</summary>
        public static bool HasGrowthCounter(string id) => HasGrowth(id) || id == "C141";
        public static bool ModifierHas(GameConfig cfg, string modifierId, string effect) => !string.IsNullOrEmpty(modifierId) && cfg.Modifier(modifierId).effects.Contains(effect);
        /// <summary>
        /// v0.9 C100: which controllers the altars destroy when the next stage starts, as (altar, victim) pairs.
        /// v1.1.3 (RULES_DELTA 6.2): the altar no longer destroys anything (it grows on the first card sale of a shop),
        /// so the plan is always empty; StartStage and the previews keep calling it.
        /// </summary>
        public static KeyValuePair<string, string>[] AltarPlan(IEnumerable<ControllerInstance> instances)
        {
            if (instances == null) throw new ArgumentNullException(nameof(instances));
            return Array.Empty<KeyValuePair<string, string>>();
        }
        /// <summary>The controllers that will still exist once the next stage has started.</summary>
        public static ControllerInstance[] AfterAltars(IEnumerable<ControllerInstance> instances)
        {
            var all = instances.ToArray(); var victims = new HashSet<string>(AltarPlan(all).Select(p => p.Value), StringComparer.Ordinal);
            return all.Where(c => !victims.Contains(c.instanceId)).ToArray();
        }
        public static bool Has(IEnumerable<ControllerInstance> instances, string id) => instances.Any(c => c.alive && c.definitionId == id);
        /// <summary>v1.1.3 (RULES_DELTA 2): the submission bar of one hand. <paramref name="beforeItems"/> is
        /// <see cref="Capacity"/> under the modifier in force and every card disabled for the stage or the hand; the stage's
        /// capacity items (扩容符) are added on top and the sum is clamped to the cap of the run (the debug cap in a debug run).</summary>
        public static int HandCapacity(IEnumerable<ControllerInstance> instances, GameConfig cfg, MimicBinding[] bindings, string modifierId, IEnumerable<string> disabledIds, int itemCapacityBonus, bool debug, out int beforeItems, TraitState trait = null)
        {
            beforeItems = Capacity(instances, cfg, false, bindings, StageRules.For(cfg, modifierId, disabledIds), trait);
            return Math.Max(1, Math.Min(debug ? cfg.debug.maxSubmitCapacity : cfg.maxSubmitCapacity, checked(beforeItems + itemCapacityBonus)));
        }
        /// <summary>v1.1.3 (RULES_DELTA 3): whether a hand or colour can be upgraded (shelf, study, loot). The submission bar
        /// no longer counts; a hand needs its permanent dice and room below its cap, a colour only room below its cap.</summary>
        public static bool HandUpgradeLegal(GameConfig cfg, string id, int level, int permanentDice)
        {
            var color = cfg.colorDefinitions.FirstOrDefault(x => x.id == id);
            if (color != null) return level < cfg.maxColorLevel;
            var h = cfg.handDefinitions.FirstOrDefault(x => x.id == id);
            return h != null && h.requirePermanentDice <= permanentDice && level < h.maxLevel;
        }
        /// <summary>v1.1.3 (RULES_DELTA 6.2, W4-10): what one receiving card sale adds to an altar, in hundredths: the sold
        /// card's base buy price x growthEvent (its enchantment premium not counted). Selling an altar adds nothing.</summary>
        /// v1.1.6 (RULES_DELTA 2.6-b): a sold diamond card counts priceMultiplier times its base price. The step is the
        /// one-star growth event whatever the altar's own star (2.3-a).
        public static long AltarGrowthStep(GameConfig cfg, string soldDefinitionId, int soldStar = 1)
            => soldDefinitionId == "C100" ? 0 : checked((long)cfg.Controller(soldDefinitionId).buyPrice * (soldStar == 2 ? cfg.diamondRules.priceMultiplier : 1) * cfg.Controller("C100").parameters.growthEvent);
        /// <summary>v1.1.3 (RULES_DELTA 7): the pips of the permanent dice's printed faces, most frequent first and the higher
        /// pip on a tie; pips that do not occur are not listed; without permanent dice the ranking is the highest pip alone
        /// (a run always holds one, so that case is only reached by a direct call; it keeps the pip of the standard die).</summary>
        public static int[] SpecialDiePipRanks(GameConfig cfg, IEnumerable<IEnumerable<int>> permanentDiceFaces)
        {
            var ranks = permanentDiceFaces.SelectMany(d => d).GroupBy(p => p).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).Select(g => g.Key).ToArray();
            return ranks.Length > 0 ? ranks : new[] { cfg.maxPipValue };
        }
        /// <param name="trait">v1.1.7 (RULES_DELTA 3-c): the trait of the run counts like a card; here and in the two budgets
        /// below it may be left out by callers that show a row of cards only.</param>
        public static int Capacity(IEnumerable<ControllerInstance> instances, GameConfig cfg, bool debug = false, MimicBinding[] bindings = null, StageRules rules = null, TraitState trait = null)
        {
            rules = rules ?? StageRules.None; int n = cfg.initialSubmitCapacity;
            // v1.1.6 (RULES_DELTA 2.2-a, A7): each source adds the capacity delta of the star it reads; the sum is clamped once.
            foreach (var s in ResolveSources(instances.ToArray(), bindings, rules.disabledIds, trait)) if (s.abilityId == "C09" || s.abilityId == "C21" || s.abilityId == "C22") n = checked(n + Parameters(cfg, s).capacityDelta);
            return Math.Max(1, Math.Min(debug ? cfg.debug.maxSubmitCapacity : cfg.maxSubmitCapacity, checked(n + rules.capacityDelta)));
        }
        /// <param name="setRollsDelta">v1.1.6 (RULES_DELTA 9.2, elite): the starting set's rolls per hand. It joins the budget
        /// the way the roll enchantment does, so a boss's fixed rolls (RollsFixed) still override it.</param>
        public static int RollBudget(IEnumerable<ControllerInstance> instances, GameConfig cfg, int stageBonus = 0, MimicBinding[] bindings = null, StageRules rules = null, int setRollsDelta = 0, TraitState trait = null)
        {
            // v1.0: boss modifiers change the base budget; item bonuses of the stage are added on top.
            // v1.1.3: C78 (再给一次, +1 roll per source) is retired; only the roll enchantment adds rolls.
            rules = rules ?? StageRules.None; var all = instances.ToArray();
            if (rules.rollsFixed > 0) return checked(rules.rollsFixed + stageBonus);
            ResolveSources(all, bindings, rules.disabledIds, trait); // validates the row as before
            int enchants = rules.silence ? 0 : all.Count(c => c.alive && c.HasEnchantment("roll1") && !rules.disabledIds.Contains(c.instanceId)) * cfg.enchantRules.rollBonus; // v1.1.6 (11-b): once per card
            return checked(Math.Max(1, checked(cfg.totalRollsPerHand + enchants + setRollsDelta + rules.rollsDelta)) + stageBonus);
        }
        public static int SubmissionBudget(IEnumerable<ControllerInstance> instances, GameConfig cfg, MimicBinding[] bindings = null, StageRules rules = null, TraitState trait = null)
        {
            // v0.9: C101 removes submissions per source; a stage always keeps at least one. v1.1.3: C79 is retired.
            rules = rules ?? StageRules.None; var all = instances.ToArray(); var sources = ResolveSources(all, bindings, rules.disabledIds, trait);
            int delta = SourceSum(cfg, sources, "C101", p => p.submissionsDelta);
            int enchants = rules.silence ? 0 : all.Count(c => c.alive && c.HasEnchantment("submit1") && !rules.disabledIds.Contains(c.instanceId)) * cfg.enchantRules.submissionBonus; // v1.1.6 (11-b): once per card
            return Math.Max(1, checked(cfg.submissionsPerStage + enchants + delta + rules.submissionsDelta));
        }
        /// <summary>v1.0: which controllers a boss modifier disables for the whole stage, for the order that enters the
        /// stage. v1.1.2 (RULES_DELTA 3.5, 4.4): no modifier disables by position any more, so the stage list is always
        /// empty; per-hand disabling is <see cref="HandDisableCandidates"/>. The list itself stays for debug scenes.</summary>
        public static string[] DisabledBy(IEnumerable<ControllerInstance> instances, GameConfig cfg, string modifierId)
        {
            if (string.IsNullOrEmpty(modifierId)) return Array.Empty<string>();
            cfg.Modifier(modifierId); return Array.Empty<string>();
        }
        /// <summary>v1.1.2 (RULES_DELTA 4.4): the cards DisableRandomPerHand may draw at the start of a hand: live cards of
        /// the current row, in row order, that the stage list has not disabled already.</summary>
        public static string[] HandDisableCandidates(IEnumerable<ControllerInstance> instances, IEnumerable<string> stageDisabledIds)
        {
            var stage = new HashSet<string>(stageDisabledIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            return instances.Where(c => c != null && c.alive && !stage.Contains(c.instanceId)).Select(c => c.instanceId).ToArray();
        }
        /// <summary>
        /// v1.1.2 (RULES_DELTA 2): the boss modifier candidates of a cycle (1-based), in Ordinal order, every one with the
        /// same weight. The final cycle takes the unused final modifiers. A regular cycle takes the unused regular
        /// modifiers whose window contains it; with fewer than 3 the test widens to [c - d, c + d] for the smallest d
        /// (1..cycles-2) that gives 3, and to every unused regular modifier if none does.
        /// </summary>
        public static BossModifierDefinition[] WindowCandidates(GameConfig cfg, int cycle, IEnumerable<string> excluded)
        {
            int cycles = StageTable.MainCycleCount(cfg); var omit = new HashSet<string>(excluded ?? Array.Empty<string>(), StringComparer.Ordinal);
            if (cycle < 1 || cycle > cycles) throw new ArgumentOutOfRangeException(nameof(cycle));
            var unused = cfg.bossModifiers.Where(m => !omit.Contains(m.id) && (cycle == cycles ? m.minCycle == cycles : m.minCycle < cycles)).OrderBy(m => m.id, StringComparer.Ordinal).ToArray();
            if (cycle == cycles) return unused;
            for (int d = 0; d < cycles - 1; d++)
            {
                var pool = unused.Where(m => m.minCycle <= cycle + d && m.maxCycle >= cycle - d).ToArray();
                if (pool.Length >= 3) return pool;
            }
            return unused;
        }
        /// <summary>v1.1.2 (RULES_DELTA 4.6, B34 second version): the stage score after a valid submission. Normally the
        /// sum; under BestHandOnly the larger of the stage score so far and this hand's score (exact integer comparison).</summary>
        public static string StageScoreAfter(string stageScoreBefore, string handScore, bool bestHandOnly)
        {
            if (!bestHandOnly) return ExactScoreMath.Add(stageScoreBefore, handScore);
            return ExactScoreMath.Compare(handScore, stageScoreBefore) > 0 ? ExactScoreMath.Add("0", handScore) : ExactScoreMath.Add("0", stageScoreBefore);
        }
        /// <summary>v1.1.2 (RULES_DELTA 4.2): the gold the next roll of a hand costs: 0 for its first roll or without
        /// TollPerRoll, otherwise the modifier's amount. A wallet below it refuses the roll.</summary>
        public static int RollToll(int rollsUsedThisHand, bool tollActive, int amount)
        {
            if (rollsUsedThisHand < 0 || amount < 0) throw new ArgumentOutOfRangeException();
            return tollActive && rollsUsedThisHand >= 1 ? amount : 0;
        }
        public static int RollsPerHand(IEnumerable<ControllerInstance> instances, GameConfig cfg) => RollBudget(instances, cfg);
        public static int SubmissionsPerStage(IEnumerable<ControllerInstance> instances, GameConfig cfg) => SubmissionBudget(instances, cfg);
        /// <summary>v1.1.1 section 6: the leftmost live cultivation card without a slotless enchantment takes no ordinary
        /// slot, disabled or not. Decided from the current order every time; null when there is no such card.</summary>
        public static string FreeCultivationInstanceId(IEnumerable<ControllerInstance> instances, GameConfig cfg)
            => instances.FirstOrDefault(c => c != null && c.alive && !c.HasEnchantment(SlotlessEnchantmentId) && cfg.Controller(c.definitionId).isCultivation)?.instanceId;
        /// <summary>Ordinary slots in use = live cards - slotless cards - 1 when a cultivation card rides for free.</summary>
        public static int OrdinaryUsed(IEnumerable<ControllerInstance> instances, GameConfig cfg)
        {
            var all = instances.ToArray();
            return all.Count(c => c.alive && !c.HasEnchantment(SlotlessEnchantmentId)) - (FreeCultivationInstanceId(all, cfg) != null ? 1 : 0);
        }
        /// <summary>v1.1.6 (RULES_DELTA 2.6-a, 2.6-c): the list price of an owned card: its base price (priceMultiplier
        /// times for a diamond) plus the premium of each of its enchantments.</summary>
        public static long ListPrice(ControllerInstance instance, GameConfig cfg)
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            long price = checked((long)cfg.Controller(instance.definitionId).buyPrice * (instance.star == 2 ? cfg.diamondRules.priceMultiplier : 1));
            foreach (string enchant in instance.Enchantments()) price = checked(price + EnchantPrice(enchant, cfg));
            return price;
        }
        public static long SalePrice(ControllerInstance instance, GameConfig cfg, bool fullPrice = false)
        {
            if (instance == null || !instance.alive) throw new ArgumentException("Cannot sell absent controller.");
            var definition = cfg.Controller(instance.definitionId);
            long fund = instance.state?.fundAccrual ?? 0;
            if (fund < 0 || fund % 3 != 0) throw new ArgumentException("Invalid fund accrual.");
            // v0.8: a controller sells for its list price (base + enchant premium) divided by controllerSellDivisor,
            // rounded down and never below baseControllerSellPrice. Fund accrual still adds on top for C41/C52.
            // v1.1.6 (RULES_DELTA 2.6-a): a diamond's list price is 3 x base + every enchantment premium.
            long listPrice = ListPrice(instance, cfg);
            long resale = Math.Max(cfg.baseControllerSellPrice, fullPrice ? listPrice : listPrice / cfg.controllerSellDivisor); // v1.0 C140: full list price
            long saleBonus = instance.state?.saleBonus ?? 0;
            if (saleBonus < 0) throw new ArgumentException("Invalid sale bonus.");
            // v1.1.1 section 6: a cultivation card gains 1 per cultivationFacesPerSaleBonus rewritten faces, up to the cap.
            long cultivated = instance.state?.cultivationFacesChanged ?? 0;
            if (cultivated < 0) throw new ArgumentException("Invalid cultivation count.");
            long cultivation = definition.isCultivation ? Math.Min(cfg.cultivationMaxSaleBonus, cultivated / cfg.cultivationFacesPerSaleBonus) : 0;
            return checked(resale + saleBonus + cultivation + ((instance.definitionId == "C41" || instance.definitionId == "C52") ? fund : 0));
        }
        /// <summary>
        /// v1.1.6 (RULES_DELTA 2.6-d, 3-k): what a held card resells for in the shop that is open. A card acquired in this
        /// shop sells at the ordinary rate even while a C140 source acts and, when it was bought from the shelf, for at
        /// most the price paid (<paramref name="paidPrice"/>, -1 = not bought); a diamond merged in this shop sells for at
        /// most the sum of what its three parts sold for just before the merge (<paramref name="mergedCap"/>, -1 = not
        /// merged here). The gold a diamond C140 pays on top of a sale (2.6-e) is not part of the price.
        /// </summary>
        public static long ShopSalePrice(ControllerInstance instance, GameConfig cfg, bool recycleKingActs, bool acquiredThisShop, long paidPrice = -1, long mergedCap = -1)
        {
            long price = SalePrice(instance, cfg, !acquiredThisShop && recycleKingActs);
            if (acquiredThisShop && paidPrice >= 0) price = Math.Min(price, paidPrice);
            return mergedCap >= 0 ? Math.Min(price, mergedCap) : price;
        }

        // ---- v1.1.6 (RULES_DELTA 2.2, 2.3-e, 2.6-e, 7-d; DIAMOND_PARAMS): the cards whose effect happens in the session ----
        /// <summary>
        /// What one source of a session-side card gives, at the star it reads (2.2-a): C05 rolls, C52 fund per cleared
        /// stage, C95 gold per stage, C96 interest principal, C97 gold per trigger, C98 price change, C99 sale bonus per
        /// stage, C110 items per stage, C112 cards per stage, C114 enchantments per boss, C115 / C120 / C121 passes, C116
        /// dice per boss, C131 uses, C133 gold for a boss stage (its pressure part: <see cref="BountyGold"/>), C136 dice
        /// per stage. Sources of one card add up (7-d: a diamond and a one-star copy are two sources, each with its own).
        /// The four counts only a diamond has a parameter for (cards, passes, uses) are 1 for a one-star source, as its
        /// card text says.
        /// </summary>
        public static int SessionAmount(GameConfig cfg, AbilitySource source)
        {
            var p = Parameters(cfg, source);
            switch (source.abilityId)
            {
                case "C05": return p.rollGrant;
                case "C52": return p.sellPriceAddPerSuccessfulStageFinalize;
                case "C95": return p.goldPerStage;
                case "C96": return p.interestPrincipalAdd;
                case "C97": return p.goldPerTrigger;
                case "C98": return p.priceDelta;
                case "C99": return p.saleBonusPerStage;
                case "C110": return p.itemsPerStage;
                case "C112": return Math.Max(1, p.cardsPerStage);
                case "C114": return p.enchantsPerBoss;
                case "C115": case "C120": case "C121": return Math.Max(1, p.passes);
                case "C116": return p.dicePerBoss;
                case "C131": return ScapegoatUses(cfg, source.star);
                case "C133": return BountyGold(cfg, source, true, false);
                case "C136": return p.dicePerStage;
                default: throw new ArgumentException("Not a session-side card: " + source.abilityId);
            }
        }
        /// <summary>The sum of <see cref="SessionAmount"/> over the effective sources of one card.</summary>
        public static long SessionSum(GameConfig cfg, IEnumerable<AbilitySource> sources, string abilityId)
            => checked(sources.Where(s => s.abilityId == abilityId).Sum(s => (long)SessionAmount(cfg, s)));
        /// <summary>C133: the gold one source pays at the settlement of a boss stage and of a completed pressure challenge.</summary>
        public static int BountyGold(GameConfig cfg, AbilitySource source, bool bossStage, bool pressure)
        {
            var p = Parameters(cfg, source); return checked((bossStage ? p.goldPerBoss : 0) + (pressure ? p.goldPerPressure : 0));
        }
        /// <summary>C131 (DIAMOND_PARAMS): how many boss modifiers a scapegoat of this star lifts before it destroys itself
        /// (one star 1, diamond `uses`). Only the real, leftmost card acts, so this goes by the card's own star.</summary>
        public static int ScapegoatUses(GameConfig cfg, int star) => Math.Max(1, cfg.Controller("C131").ParametersFor(star).uses);
        /// <summary>How much of what was asked for fits: at most `room` of a positive amount, at most `room` below zero of a
        /// negative one (C98 never takes a price below 1); a negative room means no limit.</summary>
        public static long GrantedWithin(long asked, long room) => room < 0 ? asked : asked >= 0 ? Math.Min(asked, room) : Math.Max(asked, -room);
        /// <summary>C154 (7-d): the free unlocks of a hand are the largest allowance among the effective sources (one star
        /// 1, diamond 2); several sources never add up. 0 without a source.</summary>
        public static int FreeUnlocksPerHand(GameConfig cfg, IEnumerable<AbilitySource> sources)
            => sources.Where(s => s.abilityId == "C154").Select(s => Parameters(cfg, s).freeUnlocksPerHand).DefaultIfEmpty(0).Max();
        /// <summary>C136 (DIAMOND_PARAMS): the most temporary dice a normal run holds: maxTemporaryDice, or the diamond's
        /// temporaryDiceCap while a live diamond C136 is held. It goes by the card held, not by its source, so a diamond
        /// disabled for one hand does not make the dice it brought illegal.</summary>
        public static int TemporaryDiceCap(GameConfig cfg, IEnumerable<ControllerInstance> instances)
            => instances.Where(c => c != null && c.alive && c.definitionId == "C136" && c.star == 2).Select(c => cfg.Controller("C136").ParametersFor(2).temporaryDiceCap).Concat(new[] { cfg.maxTemporaryDice }).Max();
        /// <summary>C136 in a normal run: how many more temporary dice fit under the temporary cap and the cap of all dice.</summary>
        public static int MercenaryRoom(GameConfig cfg, int temporaryDice, int activeDice, int temporaryCap)
            => Math.Max(0, Math.Min(temporaryCap - temporaryDice, cfg.maxActiveDice - activeDice));
        /// <summary>C111 / C113 (DIAMOND_PARAMS, 7-d): the gift group of a shop: as many candidates as the largest
        /// giftChoices among the sources, and as many of them may be taken as the sources' giftPicks together, never more
        /// than the candidates.</summary>
        public static void GiftOffer(GameConfig cfg, IEnumerable<AbilitySource> sources, string abilityId, out int choices, out int picks)
        {
            var own = sources.Where(s => s.abilityId == abilityId).ToArray();
            choices = own.Select(s => Parameters(cfg, s).giftChoices).DefaultIfEmpty(0).Max();
            picks = Math.Min(choices, checked(own.Sum(s => Parameters(cfg, s).giftPicks)));
        }
        /// <summary>C140 (RULES_DELTA 2.6-e): the gold paid on top of a card sale, apart from the price: goldPerSale of
        /// every C140 source other than the sold card itself (only a diamond has it), and nothing for a card acquired in
        /// the shop that is open.</summary>
        public static long RecycleBonus(GameConfig cfg, IEnumerable<AbilitySource> otherRecycleKings, bool acquiredThisShop)
            => acquiredThisShop ? 0 : checked(otherRecycleKings.Where(s => s.abilityId == "C140").Sum(s => (long)Parameters(cfg, s).goldPerSale));

        // ---- v1.1.6 (RULES_DELTA 3): the automatic merge of three same-name one-star cards ----
        /// <summary>3-a: the live one-star copies of a card in card-row order; none for a unique card, which never merges (5-c).</summary>
        public static ControllerInstance[] MergeCopies(IEnumerable<ControllerInstance> row, string definitionId, GameConfig cfg)
        {
            if (row == null) throw new ArgumentNullException(nameof(row));
            return IsUniqueController(definitionId, cfg) ? Array.Empty<ControllerInstance>() : row.Where(c => c != null && c.alive && c.star == 1 && c.definitionId == definitionId).ToArray();
        }
        /// <summary>3-a, 8-c: getting one more one-star copy of this card would complete a merge (the copies held are one short).</summary>
        public static bool WouldMerge(IEnumerable<ControllerInstance> row, string definitionId, GameConfig cfg)
            => MergeCopies(row, definitionId, cfg).Length >= cfg.diamondRules.mergeCopies - 1;
        /// <summary>
        /// 3-c, 3-d, 3-e: the outcome of merging these copies (card-row order, exactly diamondRules.mergeCopies live
        /// one-star copies of one card that is not unique). Nothing is changed and nothing is drawn (3-g).
        /// </summary>
        public static MergeResult Merge(IList<ControllerInstance> copies, GameConfig cfg)
        {
            if (copies == null || copies.Count != cfg.diamondRules.mergeCopies || copies.Any(c => c == null || !c.alive || c.star != 1 || c.state == null || string.IsNullOrEmpty(c.instanceId))
                || copies.Select(c => c.instanceId).Distinct(StringComparer.Ordinal).Count() != copies.Count || copies.Any(c => c.definitionId != copies[0].definitionId) || IsUniqueController(copies[0].definitionId, cfg))
                throw new ArgumentException("A merge takes the live one-star copies of one card that is not unique.");
            var kept = copies[0]; var result = new MergeResult { definitionId = kept.definitionId, keptInstanceId = kept.instanceId, removedInstanceIds = copies.Skip(1).Select(c => c.instanceId).ToArray() };
            // 3-e: left to right, per card in the order gained; the first of each kind stays, a repeat becomes gold.
            var enchantments = new List<string>(); var from = new List<string>(); var cash = new List<MergeCashOut>();
            foreach (var card in copies)
                foreach (string enchant in card.Enchantments())
                {
                    if (!enchantments.Contains(enchant)) { enchantments.Add(enchant); from.Add(card.instanceId); }
                    else cash.Add(new MergeCashOut { enchantmentId = enchant, fromInstanceId = card.instanceId, gold = EnchantPrice(enchant, cfg) / cfg.controllerSellDivisor });
                }
            result.enchantmentIds = enchantments.ToArray(); result.enchantmentFrom = from.ToArray(); result.cashOut = cash.ToArray(); result.cashOutGold = checked(cash.Sum(c => c.gold));
            // 3-d: the grown part and the catch-up are taken separately, each the largest of the three; C141 counts cleared
            // stages in `growth` and takes the fewest. The leftmost card wins a tie.
            bool countdown = kept.definitionId == "C141";
            var grown = copies[0]; var caught = copies[0];
            foreach (var card in copies.Skip(1))
            {
                if (countdown ? card.state.growth < grown.state.growth : card.state.growth > grown.state.growth) grown = card;
                if (card.state.growthCatchup > caught.state.growthCatchup) caught = card;
            }
            result.growth = grown.state.growth; result.growthFrom = grown.instanceId; result.growthCatchup = caught.state.growthCatchup; result.growthCatchupFrom = caught.instanceId;
            result.saleBonus = checked(copies.Sum(c => c.state.saleBonus)); result.fund = checked(copies.Sum(c => c.state.fundAccrual));
            result.cultivationFacesChanged = copies.Max(c => c.state.cultivationFacesChanged);
            // Every other state is the kept card's own.
            result.activeColor = kept.state.activeColor; result.starPip = kept.state.starPip; result.otherStateFrom = kept.instanceId;
            return result;
        }
        /// <summary>3-c: turns the kept card into the diamond the merge gives: star 2, the merged enchantments and state.
        /// Its instance id, serial and every state the merge does not name stay as they are.</summary>
        public static void ApplyMerge(ControllerInstance kept, MergeResult merge)
        {
            if (kept == null || merge == null || kept.instanceId != merge.keptInstanceId || kept.definitionId != merge.definitionId || kept.star != 1) throw new ArgumentException("The merge does not belong to this card.");
            kept.star = 2; kept.SetEnchantments(merge.enchantmentIds);
            kept.state.growth = merge.growth; kept.state.growthCatchup = merge.growthCatchup; kept.state.saleBonus = merge.saleBonus; kept.state.fundAccrual = merge.fund;
            kept.state.cultivationFacesChanged = merge.cultivationFacesChanged; kept.state.activeColor = merge.activeColor; kept.state.starPip = merge.starPip;
        }
        /// <summary>
        /// v1.1.6 (RULES_DELTA 2.3-b, 2.3-c, 8-d): what a real card of this star reads from its growth state, in the unit of
        /// the card: start + catch-up + grown part (the grown part halved first under GrowthHalf), four times for a diamond;
        /// for C141 its bonus after the stages it has counted. False for a card without such a reading (the growth
        /// multiplier cards are unique and give a fraction: <see cref="GrowthMultiplier"/>).
        /// </summary>
        public static bool TryGrowthReading(GameConfig cfg, string definitionId, int star, ControllerDynamicState state, bool halved, out long reading)
        {
            reading = 0; if (state == null) return false;
            if (definitionId == "C141") { var p = cfg.Controller("C141").ParametersFor(star); reading = checked(p.initialAdditive100 - state.growth * p.decayPerClear100); return true; }
            if (!HasGrowth(definitionId) || IsGrowthMultiplier(definitionId)) return false;
            reading = GrowthReading(cfg, new AbilitySource { abilityId = definitionId, star = star, state = state }, halved); return true;
        }
        /// <summary>v1.1.7 (RULES_DELTA 3-e): what the trait's growth reads now, by the same function as a one-star card's; false
        /// without a trait or for one that does not grow.</summary>
        public static bool TryTraitReading(GameConfig cfg, TraitState trait, bool halved, out long reading)
        {
            reading = 0; return HasTrait(trait) && TryGrowthReading(cfg, trait.definitionId, 1, trait.state, halved, out reading);
        }
        public static int EnchantPrice(string enchantmentId, GameConfig cfg) => cfg.Enchantment(enchantmentId).buyPremium;
        public static bool IsEnchantmentLegal(string controllerId, string enchantmentId, GameConfig cfg)
            => cfg.controllers.Any(c => c.id == controllerId) && cfg.enchantments.Any(e => e.id == enchantmentId) && (!cfg.enchantRules.nonSubmitControllerIds.Contains(controllerId) || (enchantmentId != "base10" && enchantmentId != "mult2"));
        public static void ValidateEquipment(IEnumerable<ControllerInstance> instances, GameConfig cfg, bool debug = false, int ordinarySlots = -1) => ValidateInstances(instances, cfg, debug, true, ordinarySlots);
        internal static void ValidateInstances(IEnumerable<ControllerInstance> instances, GameConfig cfg, bool debug, bool enforceSlots, int ordinarySlots = -1)
        {
            if (instances == null) throw new ArgumentNullException(nameof(instances)); var all = instances.ToArray();
            if (all.Any(c => c == null) || all.Count(c => c.alive) > (debug ? cfg.debug.maxControllerInstances : cfg.maxControllerInstances) || all.Any(c => string.IsNullOrEmpty(c.instanceId)) || all.Select(c => c.instanceId).Distinct(StringComparer.Ordinal).Count() != all.Length) throw new ArgumentException("Invalid controller identities or limits.");
            // v1.1: same-name copies are legal in a normal run; only the slot and instance limits apply.
            foreach (var c in all) cfg.Controller(c.definitionId);
            if (enforceSlots && !debug && OrdinaryUsed(all, cfg) > (ordinarySlots < 0 ? cfg.initialControllerSlots : ordinarySlots)) throw new ArgumentException("Normal equipment limits.");
            foreach (var c in all)
            {
                if (!cfg.enchantments.Any(e => e.id == c.enchantmentId) || (!debug && !IsEnchantmentLegal(c.definitionId, c.enchantmentId, cfg))) throw new ArgumentException("Illegal controller enchantment.");
                // v1.1.6 (RULES_DELTA 2.1-c, 11-a, 12-c): the star is 1 or 2; the further enchantments are real ones, none
                // twice, only after a first one, and (outside a debug workspace) legal for the card.
                if (c.star != 1 && c.star != 2) throw new ArgumentException("Illegal controller star level.");
                var extras = c.extraEnchantmentIds ?? Array.Empty<string>();
                if (extras.Length > 0 && (c.enchantmentId == "none" || extras.Any(e => e == null || e == "none" || e == c.enchantmentId || !cfg.enchantments.Any(d => d.id == e) || (!debug && !IsEnchantmentLegal(c.definitionId, e, cfg)))
                    || extras.Distinct(StringComparer.Ordinal).Count() != extras.Length)) throw new ArgumentException("Illegal controller enchantment list.");
                if (c.state == null || c.state.fundAccrual < 0 || c.state.fundAccrual % 3 != 0 || c.state.turnoverUnits2 < 3 || c.state.growth < 0 || c.state.saleBonus < 0 || (c.definitionId == "C141" && c.state.growth >= cfg.Controller("C141").parameters.expireGrowth)) throw new ArgumentException("Invalid controller state.");
                // v1.1.1: catch-up belongs to growth cards, the star pip to C137, the rewrite count to cultivation cards.
                if (c.state.growthCatchup < 0 || (c.state.growthCatchup != 0 && !HasGrowth(c.definitionId)) || c.state.starPip < 0 || c.state.starPip > cfg.HighestPip || (c.state.starPip != 0 && c.definitionId != "C137")
                    || c.state.cultivationFacesChanged < 0 || c.state.cultivationFacesChanged > cfg.cultivationFacesPerSaleBonus * cfg.cultivationMaxSaleBonus || (c.state.cultivationFacesChanged != 0 && !cfg.Controller(c.definitionId).isCultivation)) throw new ArgumentException("Invalid v1.1.1 controller state.");
                // v1.1.6 (RULES_DELTA 12-c): the used count belongs to a scapegoat that still stands, so it is below the uses of its star.
                if (c.state.scapegoatUses < 0 || (c.state.scapegoatUses != 0 && (c.definitionId != "C131" || c.state.scapegoatUses >= ScapegoatUses(cfg, c.star)))) throw new ArgumentException("Invalid scapegoat use count.");
                if (!string.IsNullOrEmpty(c.state.activeColor) && c.state.activeColor != "red" && c.state.activeColor != "blue") throw new ArgumentException("Invalid dynamic color.");
                if (c.definitionId == "C45" && c.state.activeColor != "red" && c.state.activeColor != "blue") throw new ArgumentException("C45 requires persisted active color.");
            }
        }
        /// <summary>
        /// v1.1.6 (RULES_DELTA 11-d): the enchantments a card may carry, in the configured draw order: every kind with a
        /// weight for it at the enchant table (a scoring card: slotless, base10, mult2, submit1, roll1; one of the 25 cards
        /// that do not score: slotless, submit1, roll1).
        /// </summary>
        public static string[] AllowedEnchantments(GameConfig cfg, string controllerId)
            => cfg.enchantRules.rawDrawOrder.Where(e => e != NoEnchantmentId && Weight(controllerId, e, cfg) > 0 && IsEnchantmentLegal(controllerId, e, cfg)).ToArray();
        /// <summary>v1.1.6 (RULES_DELTA 11-d): the allowed kinds this card does not carry yet, in the configured draw order.</summary>
        public static string[] MissingEnchantments(GameConfig cfg, ControllerInstance card)
            => AllowedEnchantments(cfg, card.definitionId).Where(e => !card.HasEnchantment(e)).ToArray();
        /// <summary>
        /// v1.1.6 (RULES_DELTA 11-c, 11-d, 12-c): how many enchantments a card may carry in a normal run. On the main line one
        /// on a one-star card and as many as merge into a diamond (3, 3-e) on a diamond; in endless mode every allowed kind.
        /// </summary>
        public static int MaxEnchantments(GameConfig cfg, ControllerInstance card, bool endless)
            => endless && cfg.endless.allEnchantmentsPerController ? AllowedEnchantments(cfg, card.definitionId).Length : card.star == 2 ? cfg.diamondRules.mergeCopies : 1;
        /// <summary>The weight of an enchantment for a card at the enchant table (0: the card cannot be given it).</summary>
        public static int EnchantWeight(GameConfig cfg, string controllerId, string enchant) => Weight(controllerId, enchant, cfg);
        private const string NoEnchantmentId = "none";
        private static int Weight(string controllerId, string enchant, GameConfig cfg)
        {
            if (!cfg.enchantRules.nonSubmitControllerIds.Contains(controllerId)) return cfg.Enchantment(enchant).weight;
            var w = cfg.enchantRules.nonSubmitDrawWeights;
            switch (enchant) { case "none": return w.none; case "slotless": return w.slotless; case "submit1": return w.submit1; case "roll1": return w.roll1; default: return 0; }
        }
        /// <summary>The non-empty enchantments other than <paramref name="current"/>. v1.1: shop offers of an owned card no
        /// longer use this pool (they draw like any other offer); it remains a pure helper.</summary>
        public static string[] ReplacementEnchantments(string id, string current, GameConfig cfg)
        {
            cfg.Controller(id); if (!IsEnchantmentLegal(id, current, cfg)) throw new ArgumentException("Invalid current enchantment.");
            return cfg.enchantRules.rawDrawOrder.Where(e => e != "none" && e != current && Weight(id, e, cfg) > 0).ToArray();
        }
        public static string NormalizeNewEnchantment(string controllerId, string raw, GameConfig cfg)
        {
            if (!IsEnchantmentLegal(controllerId, raw, cfg)) throw new ArgumentException("Illegal enchantment; v0.6 never falls back or redraws."); return raw;
        }
        public static string DrawEnchantment(string controllerId, string ownedEnchantment, GameRng rng, GameConfig cfg)
        {
            cfg.Controller(controllerId);
            var pool = ownedEnchantment == null ? cfg.enchantRules.rawDrawOrder.Where(e => Weight(controllerId, e, cfg) > 0).ToArray() : ReplacementEnchantments(controllerId, ownedEnchantment, cfg);
            if (pool.Length == 0) throw new ArgumentException("No legal replacement enchantment.");
            int draw = rng.NextIndex(pool.Sum(e => Weight(controllerId, e, cfg)));
            foreach (string e in pool) { int weight = Weight(controllerId, e, cfg); if (draw < weight) return e; draw -= weight; }
            throw new InvalidOperationException("Enchantment CDF uncovered draw.");
        }
    }
    /// <summary>v1.0: how the active boss modifier changes a stage's budgets. None = no modifier.</summary>
    public sealed class StageRules
    {
        public static readonly StageRules None = new StageRules();
        public string[] disabledIds = Array.Empty<string>();
        public bool silence;
        public int rollsDelta, rollsFixed, submissionsDelta, capacityDelta;
        public static StageRules For(GameConfig cfg, string modifierId, IEnumerable<string> disabledIds)
        {
            var rules = new StageRules { disabledIds = (disabledIds ?? Array.Empty<string>()).ToArray() };
            if (string.IsNullOrEmpty(modifierId)) return rules;
            var m = cfg.Modifier(modifierId);
            rules.silence = m.effects.Contains("EnchantSilence");
            if (m.effects.Contains("RollsDelta")) rules.rollsDelta = m.amount;
            if (m.effects.Contains("RollsFixed")) rules.rollsFixed = m.amount;
            if (m.effects.Contains("SubmissionsDelta")) rules.submissionsDelta = m.amount;
            if (m.effects.Contains("CapacityDelta")) rules.capacityDelta = m.amount;
            return rules;
        }
    }
}