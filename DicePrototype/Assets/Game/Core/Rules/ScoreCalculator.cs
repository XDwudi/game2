using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace DiceCraft.Core
{
    /// <summary>Frozen exact arithmetic and event plan. No random draw, mutation, storage or session dependency.
    /// p1.1.1 (docs/specs/v111/RULES_DELTA.md section 2): score = floor(B x H x R x (1 + A) x M x G), where B is the
    /// base score, H the hand multiplier, R the red group, A the additive total, M the controller-side product and
    /// G the item and boss factors. A, the growth values and every key ending in 100 are hundredths.</summary>
    public static class ScoreCalculator
    {
        public static ScorePreview Preview(SubmissionSnapshot snapshot, GameConfig cfg)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            var all = ControllerRules.Resolve(snapshot);
            string[] owners = ControllerRules.ResolveSources(all, snapshot.mimicBindings, snapshot.disabledControllerIds, snapshot.trait).Where(s => s.abilityId == "C53").Select(s => s.stateOwnerId).Distinct(StringComparer.Ordinal).ToArray();
            var choices = snapshot.resolvedRandomChoices ?? Array.Empty<RandomMultiplierChoice>();
            var unknown = owners.Where(id => !choices.Any(c => c.ownerInstanceId == id)).ToArray();
            var lo = snapshot.Clone(); var hi = snapshot.Clone();
            // v1.1.6 (RULES_DELTA 2.5-e): an unknown outcome ranges over the positions of the table; the lowest and the highest
            // one-star entries stand at positions that are also the lowest and the highest of the diamond table.
            int[] table = cfg.Controller("C53").parameters.factorUnits2; int low = Array.IndexOf(table, table.Min()), high = Array.LastIndexOf(table, table.Max());
            lo.resolvedRandomChoices = choices.Select(c => c.Clone()).Concat(unknown.Select(id => new RandomMultiplierChoice { ownerInstanceId = id, units2 = table[low], position = low })).ToArray();
            hi.resolvedRandomChoices = choices.Select(c => c.Clone()).Concat(unknown.Select(id => new RandomMultiplierChoice { ownerInstanceId = id, units2 = table[high], position = high })).ToArray();
            return new ScorePreview { minimum = Evaluate(lo, cfg), maximum = Evaluate(hi, cfg), isRandom = unknown.Length > 0, randomOwnerIds = unknown };
        }
        public static ScoreBreakdown Evaluate(SubmissionSnapshot s, GameConfig cfg)
        {
            Validate(s, cfg);
            var instances = ControllerRules.Resolve(s); var sources = ControllerRules.ResolveSources(instances, s.mimicBindings, s.disabledControllerIds, s.trait); // v1.1.7: the trait is the first source
            // v1.0 boss modifier: scoring effects read from the frozen modifier id (empty when none or nullified).
            var modifier = string.IsNullOrEmpty(s.modifierId) ? null : cfg.Modifier(s.modifierId);
            Func<string, bool> fx = e => modifier != null && modifier.effects.Contains(e);
            bool zeroLevels = fx("ZeroLevels"), silence = fx("EnchantSilence"), baseHalf = fx("BaseAddHalf"), growthHalf = fx("GrowthHalf"), multiplierHalf = fx("MultiplierHalf");
            // v1.1.2 (RULES_DELTA 4.3): LevelsDown reads every hand and colour `amount` levels lower, never below 0.
            int levelsDown = fx("LevelsDown") ? modifier.amount : 0;
            Func<string, int> count = id => ControllerRules.SourceCount(sources, id);
            Func<string, bool> has = id => count(id) > 0;
            // v1.1.6 (RULES_DELTA 2.2-a): every parameter is read per source, at the star that source reads.
            Func<AbilitySource, ControllerParameters> P = x => ControllerRules.Parameters(cfg, x);
            var levels = (zeroLevels ? Array.Empty<HandLevel>() : s.handLevels ?? Array.Empty<HandLevel>()).ToDictionary(h => h.handId, h => Math.Max(0, h.level - levelsDown), StringComparer.Ordinal);
            var colorLevels = (zeroLevels ? Array.Empty<HandLevel>() : s.colorLevels ?? Array.Empty<HandLevel>()).ToDictionary(h => h.handId, h => Math.Max(0, h.level - levelsDown), StringComparer.Ordinal);
            // v1.1.2 (RULES_DELTA 4.8): PipFlip turns every face-up pip x of the submitted and the pool dice into 7 - x
            // before any other effective-pip change; the faces themselves and printed-pip readers are untouched.
            // v1.1.7 (RULES_DELTA 2.4-a): each die by its own kind, 7 - x on a d6 and 9 - x on a d8.
            bool flip = fx("PipFlip");
            var pips = s.dice.Select(d => flip ? Flipped(cfg, d.faceId, d.currentPip) : d.currentPip).ToArray(); var colors = s.dice.Select(d => d.currentColor).ToArray();
            bool changedOdd = has("C12") && pips.Any(p => p % 2 == 1);
            if (has("C12")) for (int i = 0; i < pips.Length; i++) if (pips[i] % 2 == 1) pips[i] += cfg.Controller("C12").parameters.oddToEvenAdd;
            if (has("C03")) colors[cfg.Controller("C03").parameters.index] = "red";
            if (s.redWave) for (int i = 0; i < colors.Length; i++) colors[i] = "red";
            if (s.blueWave) for (int i = 0; i < colors.Length; i++) colors[i] = "blue";
            int n = pips.Length, redN = colors.Count(c => c == "red");
            var counts = pips.GroupBy(p => p).ToDictionary(g => g.Key, g => g.Count());
            int maxSame = counts.Values.Max(), pairKinds = counts.Values.Count(c => c >= 2);
            var matched = HandEvaluator.SameValueCandidates(counts);
            if (fx("SmallHandsOnly")) matched = matched.Where(m => m == "pair" || m == "two_pair" || m == "trips").ToArray();
            var chosen = matched.Select(cfg.Hand).OrderByDescending(h => Multiplier(h, levels, s.debug ? cfg.debug.maxHandLevel : h.maxLevel)).ThenByDescending(h => h.structuralPriority).FirstOrDefault();
            int group = chosen == null ? 0 : Multiplier(chosen, levels, s.debug ? cfg.debug.maxHandLevel : chosen.maxLevel);
            // v1.1.5 (RULES_DELTA 3.1): every effective C29 source (a mimic included) shortens the run a straight needs, down to
            // C29's floor. L is the longest run of consecutive distinct effective pips (sealed dice included); one test serves
            // the primary hand, C29, C83, C142, C159, C43 and NoRepeatHand. The straight row always scores in full.
            // v1.1.6 (DIAMOND_PARAMS C29): a diamond source shortens it by its own reduction.
            int requiredLength = HandEvaluator.RequiredStraightLength(cfg, sources.Count(x => x.abilityId == "C29" && x.star != 2), sources.Count(x => x.abilityId == "C29" && x.star == 2));
            int longestRun = HandEvaluator.LongestRun(counts.Keys);
            bool hasStraight = longestRun >= requiredLength;
            int straight = hasStraight ? Multiplier(cfg.Hand("straight"), levels, s.debug ? cfg.debug.maxHandLevel : cfg.maxHandLevel) : 0;
            string primary = matched.Concat(hasStraight ? new[] { "straight" } : Array.Empty<string>()).Select(cfg.Hand).OrderByDescending(h => h.structuralPriority).FirstOrDefault()?.id ?? "scatter";
            string colorId = redN == n ? "all_red" : redN == 0 ? "all_blue" : null;
            // v1.1.5 (RULES_DELTA 2.1): the colour value and, when the primary hand is scatter, the levelled scatter row are terms
            // of the hand multiplier H. NoRed / NoBlue clear only the matching colour term and keep colorId. The additive zone
            // no longer has a colour entry (colorAdd100 stays 0).
            int colorHand = colorId == null ? 0 : HandEvaluator.ColorAdd100(cfg.Color(colorId), Level(colorLevels, colorId), s.debug ? cfg.debug.maxColorLevel : cfg.maxColorLevel);
            if ((colorId == "all_red" && fx("NoRed")) || (colorId == "all_blue" && fx("NoBlue"))) colorHand = 0;
            int scatter = primary == "scatter" ? Multiplier(cfg.Hand("scatter"), levels, s.debug ? cfg.debug.maxHandLevel : cfg.Hand("scatter").maxLevel) : 0;
            const int colorAdd = 0;
            int hand = Math.Max(100, checked(group + straight + scatter + colorHand)); // re-evaluated below once the card hand adds are known
            int[] spread = Enumerable.Range(1, Math.Max(0, n - 2)).Where(i => colors[i] == "blue" && colors[i - 1] == "red" && colors[i + 1] == "red").ToArray();
            // v1.1.6 (DIAMOND_PARAMS C15): a diamond C15 takes every blue die with a red die on either side, the ends included,
            // read from the same frozen scoring colours.
            int[] spreadDiamond = Enumerable.Range(0, n).Where(i => colors[i] == "blue" && ((i > 0 && colors[i - 1] == "red") || (i < n - 1 && colors[i + 1] == "red"))).ToArray();
            // v0.9 frozen context: pool dice, pairs summing to pairSum, and the red group (needed by trigger predicates).
            var pool = (s.poolDice ?? Array.Empty<PoolDie>()).Select(d => flip ? new PoolDie { dieId = d.dieId, faceId = d.faceId, currentPip = Flipped(cfg, d.faceId, d.currentPip), currentColor = d.currentColor } : d).ToArray();
            int pairSum = cfg.Controller("C80").parameters.pairSum, sumPairs = 0;
            for (int a = 1; a * 2 <= pairSum; a++) sumPairs += a * 2 == pairSum ? Count(counts, a) / 2 : Math.Min(Count(counts, a), Count(counts, pairSum - a));
            bool merge = has("C25"), map = has("C24");
            var redGroup = Enumerable.Range(0, n).Where(i => colors[i] == "red").GroupBy(i => merge ? 0 : map && pips[i] == cfg.Controller("C24").parameters.redGroupKeyFrom ? cfg.Controller("C24").parameters.redGroupKeyTo : pips[i]).OrderByDescending(g => g.Count()).ThenByDescending(g => g.Key).FirstOrDefault();
            int[] redMembers = redGroup?.ToArray() ?? Array.Empty<int>();
            int submittedRed = redMembers.Length, redValue = redGroup?.Key ?? 0;
            int redPool = has("C73") && submittedRed > 0 ? pool.Count(d => d.currentColor == "red") : 0;
            // v1.1.6 (RULES_DELTA 7-d): the red group counts extra dice while a red die is submitted: the largest bonus among
            // the C146 sources (one star 1, diamond 2; never summed) plus 1 while a diamond C25 source acts (once).
            int redBonus = submittedRed > 0 ? checked(sources.Where(x => x.abilityId == "C146").Select(x => x.star == 2 ? P(x).redGroupBonus : 1).DefaultIfEmpty(0).Max()
                + sources.Where(x => x.abilityId == "C25" && x.star == 2).Select(x => P(x).redGroupBonus).DefaultIfEmpty(0).Max()) : 0;
            int redCount = checked(submittedRed + redPool + redBonus);
            // v1.0 context: dice sealed by the boss modifier, empty ordinary slots, common controllers, the C138 gold budget.
            // v1.1.2 (RULES_DELTA 4.1): SealHighest seals the one die with the highest effective pip, the leftmost on a tie.
            var sealedDice = new bool[n]; int highest = Array.IndexOf(pips, pips.Max());
            for (int i = 0; i < n; i++)
                sealedDice[i] = (fx("SealOdd") && pips[i] % 2 == 1) || (fx("SealHigh") && pips[i] >= 4) || (fx("SealRed") && colors[i] == "red")
                    || (fx("SealHighest") && i == highest) || (fx("SealAlternate") && i % 2 == 0);
            // v1.2 (RULES_DELTA 3.3): with an effective C102 the only submission left also counts as the first one of the stage
            // for cards (a boss's FirstHalf reads the real ordinal); with an effective C104 an alternating row also counts as
            // evenly coloured for C18.
            bool alsoFirst = s.submissionsRemainingBefore == 1 && sources.Any(x => x.abilityId == "C102" && P(x).alsoFirstSubmission);
            Func<int, bool> alternating = least => n >= least && Enumerable.Range(1, n - 1).All(i => colors[i] != colors[i - 1]);
            int emptySlots = Math.Max(0, s.ordinaryControllerSlots - ControllerRules.OrdinaryUsed(instances, cfg));
            int commons = instances.Count(c => c.alive && cfg.Controller(c.definitionId).rarity == cfg.Controller("C152").parameters.rarity);
            long goldBudget = s.wallet; int goldSpent = 0;
            // v1.1.1 context: the smallest effective pip (C19), the frozen stage score and target (C156), and the value
            // of a growth card = start + catch-up + grown part, the grown part read at half under GrowthHalf.
            int minPip = pips.Min();
            BigInteger stageScoreBefore = string.IsNullOrEmpty(s.stageScoreBefore) ? BigInteger.Zero : ExactScoreMath.Parse(s.stageScoreBefore);
            BigInteger stageTarget = string.IsNullOrEmpty(s.stageTarget) ? BigInteger.One : ExactScoreMath.Parse(s.stageTarget);
            if (has("C156") && (string.IsNullOrEmpty(s.stageScoreBefore) || string.IsNullOrEmpty(s.stageTarget))) throw new ArgumentException("C156 needs the frozen stage score and target.");
            // v1.1.6 (RULES_DELTA 2.3, 2.4-a): the grown part is halved first, then a diamond source reads four times the value.
            Func<AbilitySource, long> growthOf = t => ControllerRules.GrowthReading(cfg, t, growthHalf);
            var triggered = new List<AbilitySource>();
            foreach (var source in sources)
            {
                string id = source.abilityId; if (id == null) continue; var p = P(source); bool hit; bool diamond = source.star == 2;
                switch (id)
                {
                    case "C01": case "C03": case "C09": case "C38": case "C42": case "C45": case "C46": case "C47": case "C49": case "C50": case "C51": case "C53": hit = true; break;
                    case "C02": hit = redN == 0; break;
                    case "C06": hit = true; break; // v1.1.5: base points per different pip, every submission
                    // v1.1.6 (DIAMOND_PARAMS C07): a diamond acts on requiredDice or more dice.
                    case "C07": hit = (s.submissionOrdinalBefore == p.submissionOrdinal || alsoFirst) && (diamond ? n >= p.requiredDice : n == p.requiredDice) && pips[p.sourceIndex] != pips[p.targetIndex]; break;
                    case "C08": case "C48": hit = n < s.capacity; break;
                    case "C10": hit = counts.ContainsKey(p.pip); break;
                    case "C11": case "C86": hit = pairKinds >= p.minPairKinds; break; // v1.1.5 (RULES_DELTA 4.1, 4.2)
                    case "C12": hit = changedOdd; break;
                    case "C13": hit = pips.Any(v => v % 2 == 1); break;
                    case "C14": hit = pips.All(v => v % 2 == 1); break;
                    case "C15": hit = (diamond ? spreadDiamond : spread).Length > 0; break;
                    // v1.1.6 (RULES_DELTA 7-d, A26 / G-05): a diamond C21 or C22 adds per submitted die, so it triggers on every
                    // submission; the one-star cards have no scoring effect and never trigger.
                    case "C21": case "C22": hit = diamond && p.perDieAdd > 0; break;
                    case "C17": hit = pips.Any(v => p.pips.Contains(v)); break;
                    case "C18": hit = redN == n - redN || sources.Any(x => x.abilityId == "C104" && P(x).alsoEvenColors && alternating(P(x).minDice)); break;
                    case "C19": hit = minPip == 1 || minPip == 2; break;
                    case "C20": hit = (!p.requireFullCapacity || n == s.capacity) && pips[n - 1] == p.lastActualCapacitySlotPip; break;
                    case "C24": hit = Enumerable.Range(0, n).Any(i => colors[i] == "red" && pips[i] == p.redGroupKeyFrom); break;
                    case "C25": hit = redN > 0; break;
                    // v1.1.6 (DIAMOND_PARAMS C26): a diamond acts on requiredDice to maxRequiredDice dice.
                    case "C26": hit = diamond ? n >= p.requiredDice && n <= p.maxRequiredDice : n == p.requiredDice; break;
                    case "C27": hit = pairKinds > 0; break;
                    case "C28": hit = pairKinds >= p.minDistinctPairs; break;
                    case "C29": hit = hasStraight; break;
                    case "C30": case "C31": hit = maxSame >= p.minSamePip; break;
                    case "C32": hit = counts.Count == p.distinctPips; break;
                    case "C33": hit = n >= p.minDice && pips[0] - pips[1] >= p.firstMinusSecondAtLeast; break;
                    // v1.1.5 (RULES_DELTA 4.6): the empty-slot condition is read from the configuration (now false).
                    case "C36": case "C37": hit = n >= p.minDice && (!p.requireEmptySlot || n < s.capacity); break;
                    // v1.1.5 (RULES_DELTA 4.4): C34 / C35 trigger when a submitted die shows one of their target pips (per-die add).
                    case "C34": case "C35": hit = p.perDieAdd > 0 && pips.Any(v => p.targetPips.Contains(v)); break;
                    case "C39": hit = colors.Any(c => c == p.effectiveColor); break;
                    case "C40": hit = n >= 3 && pips[1] > pips[0] && pips[2] - pips[1] == pips[1] - pips[0]; break;
                    case "C43": hit = primary == s.previousPrimaryHandId; break; // v1.1.5 (RULES_DELTA 2.4): scatter repeats too
                    case "C44": hit = s.wallet > 0; break;
                    // v0.9
                    case "C54": case "C55": case "C56": case "C57": case "C58": case "C59": case "C60": case "C61": case "C62": case "C63": case "C64": case "C94": case "C100": case "C101": hit = true; break;
                    // v1.1.3 (RULES_DELTA 6.3): C65 no longer needs a full bar.
                    case "C65": hit = !p.requireFullCapacity || n == s.capacity; break;
                    case "C66": case "C67": hit = pips.Any(v => p.pips.Contains(v)); break;
                    case "C102": hit = s.submissionsRemainingBefore == 1; break;
                    // v1.1.5 (RULES_DELTA 4.5): the last submission of the stage, and the first one (nothing submitted yet).
                    case "C68": hit = s.submissionsRemainingBefore == 1 || (p.alsoFirstSubmission && s.submissionOrdinalBefore == 0); break;
                    // v1.1.3 (RULES_DELTA 6.3): C69 needs a red group of minRedGroup or more, counted like C57.
                    case "C69": hit = submittedRed > 0 && redCount >= p.minRedGroup; break;
                    case "C70": case "C72": hit = pool.Length > 0; break;
                    case "C71": hit = pool.Any(d => d.currentPip == p.pip); break;
                    case "C73": hit = submittedRed > 0 && pool.Any(d => d.currentColor == "red"); break;
                    case "C74": hit = pool.Length >= n; break;
                    case "C75": hit = s.rollsUsed == p.maxRollsUsed; break;
                    case "C76": hit = s.rollsUsed >= 2; break;
                    case "C77": hit = s.rollsRemaining == 0; break;
                    case "C80": hit = sumPairs > 0; break;
                    case "C81": hit = counts.Count == n; break; // v1.1.5 (RULES_DELTA 4.1): every submitted pip differs
                    case "C82": hit = matched.Any(m => p.handIds.Contains(m)); break;
                    case "C83": hit = hasStraight; break;
                    case "C84": case "C85": hit = counts.Values.Any(v => v == p.minSamePip); break; // v1.1.5: exactly minSamePip
                    case "C87": hit = maxSame >= p.minSamePip; break;
                    case "C88": hit = n >= p.minDice && counts.Count == n; break;
                    case "C89": hit = s.dice.Any(d => d.isGold); break;
                    // v1.1.1 C91: at least minDice dice, every neighbour differs and the direction flips at every step.
                    case "C91": hit = n >= p.minDice && Enumerable.Range(1, n - 1).All(i => pips[i] != pips[i - 1]) && Enumerable.Range(2, n - 2).All(i => (pips[i] > pips[i - 1]) != (pips[i - 1] > pips[i - 2])); break;
                    case "C92": hit = s.dice.Any(DieFacts.MonoColor); break;
                    case "C93": hit = s.dice.Any(DieFacts.MonoPip); break;
                    case "C103": hit = s.permanentDiceCount <= p.looseMaxOwnedPermanentDice; break; // v1.1.5: third tier
                    // v1.0
                    case "C108": case "C117": case "C118": case "C119": case "C122": case "C123": case "C124": case "C125": case "C129": case "C132": case "C134": case "C141": hit = true; break;
                    case "C104": hit = alternating(p.minDice); break;
                    case "C105": hit = redN > 0 && redN < n && colors.Take(redN).All(c => c == "red"); break;
                    case "C106": hit = n >= p.minDice && Enumerable.Range(0, n).All(i => pips[i] == pips[n - 1 - i]); break;
                    case "C107": hit = Enumerable.Range(1, n - 1).Any(i => pips[i] == pips[i - 1] + 1); break;
                    case "C109": hit = n >= p.minDice && (n % 2 == 1 || p.evenRetriggers > 0); break; // v1.1.5: any count
                    case "C126": case "C147": hit = pool.Length > 0; break;
                    case "C127": hit = n >= p.minDice; break;
                    case "C130": hit = s.stageKind == "boss"; break;
                    case "C135": hit = s.inventoryCount > 0; break;
                    // v1.1.1 C137: the star pip of the real owner (a mimic reads its target's); 0 = no pip drawn yet.
                    case "C137": hit = source.state.starPip >= 1 && pips.Any(v => v == source.state.starPip); break;
                    case "C138": hit = goldBudget >= p.goldCost; if (hit) { goldBudget -= p.goldCost; goldSpent = checked(goldSpent + p.goldCost); } break;
                    case "C139": hit = s.wallet >= p.goldPerStep; break;
                    case "C142": hit = hasStraight; break;
                    case "C143": hit = counts.Values.Any(c => c == p.requiredDice); break;
                    case "C144": hit = pips.All(v => v % 2 == 0); break;
                    case "C146": hit = submittedRed > 0; break;
                    case "C148": hit = s.rollsRemaining > 0; break;
                    case "C149": hit = n == p.requiredDice; break;
                    case "C150": hit = s.submissionOrdinalBefore >= 1; break;
                    case "C151": hit = emptySlots > 0; break;
                    case "C152": hit = commons > 0; break;
                    case "C153": hit = s.submissionOrdinalBefore == p.submissionOrdinal || alsoFirst; break;
                    // v1.1.1
                    case "C155": hit = Count(counts, 4) >= p.minFours; break;
                    case "C156": hit = stageScoreBefore * p.targetDivisor < stageTarget; break;
                    // v1.1.3 (RULES_DELTA 6.1): C157 always multiplies; C158 always triggers and multiplies only when
                    // some score was counted again (step 9).
                    case "C157": case "C158": hit = true; break;
                    // v1.1.5 (RULES_DELTA 5): C159 on any straight; C160 and C161 every submission.
                    case "C159": hit = hasStraight; break;
                    case "C160": case "C161": hit = true; break;
                    default: hit = false; break;
                }
                if (hit) triggered.Add(source);
            }
            Func<string, int> hits = id => triggered.Count(t => t.abilityId == id);
            // v1.1.6: the sum of one parameter over the triggered sources of a card, each at its own star (one-star sources: hits x value).
            Func<string, Func<ControllerParameters, int>, int> sumOf = (id, value) => checked(triggered.Where(t => t.abilityId == id).Sum(t => value(P(t))));
            // v1.1.5 (RULES_DELTA 4.3): a triggered C18 makes both colours count: all-red at its level plus all-blue at its level,
            // each cleared by its own boss effect; once, however many sources. colorId stays null and no die changes colour.
            if (hits("C18") > 0)
            {
                int max = s.debug ? cfg.debug.maxColorLevel : cfg.maxColorLevel;
                colorHand = checked((fx("NoRed") ? 0 : HandEvaluator.ColorAdd100(cfg.Color("all_red"), Level(colorLevels, "all_red"), max)) + (fx("NoBlue") ? 0 : HandEvaluator.ColorAdd100(cfg.Color("all_blue"), Level(colorLevels, "all_blue"), max)));
            }
            var contributions = Enumerable.Range(0, n).Select(i => ScoreExplanation.DescribeDie(s, i, pips, colors[i], cfg, sources, baseHalf, sealedDice[i]).contribution).ToArray();
            // v0.9 retriggers: each entry adds `count` extra copies of one die's contribution.
            var retriggerEntries = new List<RetriggerEntry>(); var retriggers = new int[n];
            foreach (var t in triggered)
            {
                var p = P(t); int[] targets; int times = p.retriggers;
                switch (t.abilityId)
                {
                    case "C64": targets = new[] { p.index }; break;
                    case "C65": targets = new[] { n - 1 }; break;
                    case "C66": case "C67": targets = Enumerable.Range(0, n).Where(i => p.pips.Contains(pips[i])).ToArray(); break;
                    case "C68": targets = Enumerable.Range(0, n).ToArray(); break;
                    case "C69": targets = redMembers; break;
                    // v1.1.5 (RULES_DELTA 4.5): odd counts repeat the middle die `retriggers` times, even counts the two middle dice
                    // `evenRetriggers` times each.
                    case "C109": if (n % 2 == 1) targets = new[] { (n - 1) / 2 }; else { targets = new[] { n / 2 - 1, n / 2 }; times = p.evenRetriggers; } break;
                    // v1.1.5 (RULES_DELTA 4.4, 4.5): the new retrigger sources. C92 every mono-colour die, C80 the sum-7 pairs, C147
                    // the first die min(maxRetriggers, pool x retriggersPerPoolDie) times, C137 the dice showing its star pip,
                    // C106 the first and the last die, C20 its last die, C03 the die it turns red.
                    case "C92": targets = Enumerable.Range(0, n).Where(i => DieFacts.MonoColor(s.dice[i])).ToArray(); break;
                    case "C80": targets = SumPairMembers(pips, p.pairSum); break;
                    case "C147": targets = new[] { 0 }; times = Math.Min(p.maxRetriggers, checked(pool.Length * p.retriggersPerPoolDie)); break;
                    case "C137": targets = Enumerable.Range(0, n).Where(i => pips[i] == t.state.starPip).ToArray(); break;
                    case "C106": targets = new[] { 0, n - 1 }; break;
                    case "C20": targets = new[] { n - 1 }; break;
                    case "C03": targets = new[] { p.index }; break;
                    case "C143": targets = Enumerable.Range(0, n).Where(i => counts[pips[i]] == p.requiredDice).ToArray(); break;
                    // v1.1.3 (RULES_DELTA 6.2): C142 retriggers the dice that form the straight.
                    // v1.2 (RULES_DELTA 2-a): each pip the run is longer than a straight needs adds retriggersPerExtraPip.
                    case "C142": targets = StraightMembers(pips, requiredLength); times = checked(times + p.retriggersPerExtraPip * (longestRun - requiredLength)); break;
                    // v1.2 (RULES_DELTA 3.2): C49 every 5, C153 the first die, C148 the last, C105 the red and the blue die that
                    // meet, C91 every die higher than its neighbours, C19 its lowest dice from the left.
                    case "C49": targets = Enumerable.Range(0, n).Where(i => pips[i] == 5).ToArray(); break;
                    case "C153": targets = new[] { 0 }; break;
                    case "C148": targets = new[] { n - 1 }; break;
                    case "C105": targets = new[] { redN - 1, redN }; break;
                    case "C91": targets = Enumerable.Range(0, n).Where(i => (i == 0 || pips[i] > pips[i - 1]) && (i == n - 1 || pips[i] > pips[i + 1])).ToArray(); break;
                    case "C19": targets = Enumerable.Range(0, n).Where(i => pips[i] == minPip).Take(p.maxRetriggerDice).ToArray(); break;
                    default: continue;
                }
                if (times <= 0) continue;
                foreach (int i in targets) { retriggers[i] = checked(retriggers[i] + times); retriggerEntries.Add(new RetriggerEntry { emitterId = t.emitterId, abilityId = t.abilityId, stateOwnerId = t.stateOwnerId, dieIndex = i, count = times }); }
            }
            BigInteger pipSum = Enumerable.Range(0, n).Aggregate(BigInteger.Zero, (a, i) => a + (BigInteger)contributions[i] * (1 + retriggers[i]));
            // v1.1.3 (RULES_DELTA 6.1): C158 counts every repeated scoring of an unsealed submitted die: each retrigger,
            // and each effective C94 source (the opposite pip added to the die).
            // v1.1.6 (RULES_DELTA 7-d, A17): a diamond C94 counts oppositePipMultiplier (4) times per unsealed die.
            int oppositeScores = checked(triggered.Where(t => t.abilityId == "C94").Sum(t => t.star == 2 ? P(t).oppositePipMultiplier : 1));
            int repeatedScores = checked(Enumerable.Range(0, n).Where(i => !sealedDice[i]).Sum(i => retriggers[i] + oppositeScores));
            // v1.1.6 (RULES_DELTA 6.1): C158 counts at most its configured cap of them (the same cap at either star).
            int repeatedCounted = Math.Min(repeatedScores, cfg.Controller("C158").parameters.maxRepeatedScores);
            // v1.1.5 (RULES_DELTA 5, R-04): retrigger events of unsealed dice (C94's opposite pip is no retrigger). C160 adds
            // events x baseAddPerRetrigger per triggered source as ONE whole-hand base add, halved once under BaseAddHalf.
            long retriggerEvents = Enumerable.Range(0, n).Where(i => !sealedDice[i]).Sum(i => (long)retriggers[i]);
            long retriggerAdd = checked(retriggerEvents * sumOf("C160", x => x.baseAddPerRetrigger)) / (baseHalf ? 2 : 1);
            // v0.9 whole-hand base adds, in controller order. v1.2 (RULES_DELTA 3.1): C06, C27, C50, C70, C76 and C108 add to a
            // die instead (ScoreExplanation.DescribeDie).
            var controllerAdds = new List<ControllerBaseAdd>(); BigInteger controllerAddTotal = 0;
            foreach (var t in triggered)
            {
                var p = P(t); BigInteger amount;
                switch (t.abilityId)
                {
                    case "C55": case "C59": case "C62": amount = growthOf(t); break;
                    // v1.1.6 (DIAMOND_PARAMS C126): a diamond adds base points per pool die (the one-star value is 0: no entry).
                    case "C126": amount = (BigInteger)pool.Length * p.baseAddPerPoolDie; break;
                    case "C72": amount = (BigInteger)pool.Sum(d => d.currentPip) * p.poolPipSumMultiplier; break;
                    case "C80": amount = (BigInteger)sumPairs * p.baseAddPerPair; break;
                    // v1.1.5 (RULES_DELTA 4.4, R-13): per held item baseAddPerItem + the growth value of the source.
                    case "C135": amount = (BigInteger)s.inventoryCount * checked(p.baseAddPerItem + growthOf(t)); break;
                    default: continue;
                }
                // v1.1.2 (RULES_DELTA 4.7): BaseAddHalf halves each whole-hand base add, rounded down.
                if (baseHalf) amount /= 2;
                if (amount == 0) continue;
                controllerAdds.Add(new ControllerBaseAdd { emitterId = t.emitterId, abilityId = t.abilityId, stateOwnerId = t.stateOwnerId, amount = ExactScoreMath.SaveDecimal(amount) }); controllerAddTotal += amount;
            }
            // v1.1.5 (RULES_DELTA 2.1, 4.1): every triggered source of C11, C81, C83, C84, C85 adds its growth value to H, which is
            // max(1, group + straight + scatter + colour + adds). NoRepeatHand and HandHalf act on the whole.
            int handAdd = checked((int)triggered.Where(t => ControllerRules.IsGrowthHandAdd(t.abilityId)).Sum(t => growthOf(t)));
            hand = Math.Max(100, checked(group + straight + scatter + colorHand + handAdd));
            int handBeforeModifier = hand;
            if (fx("NoRepeatHand") && primary != "scatter" && (s.stageHandsUsed ?? Array.Empty<string>()).Contains(primary)) hand = 100;
            if (fx("HandHalf")) hand = Math.Max(100, hand / 2);
            int bonus = checked(cfg.bonusPerUnusedRoll * s.rollsRemaining);
            int halve = baseHalf ? 2 : 1;
            BigInteger walletAdd = (BigInteger)s.wallet * sumOf("C44", x => x.baseAddPerFrozenGold) / halve;
            int emptyAdd = checked((s.capacity - n) * sumOf("C48", x => x.baseAddPerEmptySubmitSlot)) / halve;
            // v1.1.6 (RULES_DELTA 11-b): each enchantment of a triggered source counts once, whatever else the card carries.
            int baseCount = silence ? 0 : triggered.Count(t => t.HasEnchantment(ControllerRules.BaseEnchantmentId));
            int enchantAdd = checked(baseCount * (cfg.enchantRules.baseAdd / halve));
            BigInteger baseTotal = pipSum + bonus + walletAdd + emptyAdd + controllerAddTotal + enchantAdd + retriggerAdd;
            int redMult = fx("NoRed") ? 100 : cfg.redRewards.Single(r => r.count == Math.Min(redCount, cfg.debug.redGroupCapForExperiments)).factor100;
            var factors = new List<MultiplierFactor>(); BigInteger xnum = 1, xden = 1;
            var choices = (s.resolvedRandomChoices ?? Array.Empty<RandomMultiplierChoice>()).ToDictionary(c => c.ownerInstanceId, c => c, StringComparer.Ordinal);
            // v1.1.1 additive zone, in the fixed order: each submitted gold face, card abilities in card order, then the score
            // enchantment of each triggered source in card order. Zero amounts are not listed. (v1.1.5: no colour entry.)
            var additive = new List<AdditiveEntry>(); BigInteger additiveTotal = 0;
            Action<string, string, AbilitySource, int, BigInteger> addBonus = (kind, abilityId, from, dieIndex, amount) =>
            {
                if (amount <= 0) return;
                additive.Add(new AdditiveEntry { kind = kind, abilityId = abilityId, emitterId = from?.emitterId, stateOwnerId = from?.stateOwnerId, dieIndex = dieIndex, amount100 = checked((long)amount) }); additiveTotal += amount;
            };
            // A gold face counts when it is submitted face up, also on a sealed die or under BaseAddHalf.
            for (int i = 0; i < n; i++) if (s.dice[i].isGold) addBonus("gold", "U06", null, i, cfg.goldAdd100);
            foreach (var t in triggered)
            {
                var p = P(t); BigInteger amount;
                switch (t.abilityId)
                {
                    case "C19": amount = minPip == 1 ? p.minOneAdd100 : minPip == 2 ? p.minTwoAdd100 : 0; break;
                    // v1.1.6 (DIAMOND_PARAMS C73): a diamond adds per pool red die it merged into the red group (one star: 0, no entry).
                    case "C73": amount = (BigInteger)redPool * p.additivePerPoolRed100; break;
                    case "C47": amount = (BigInteger)instances.Count(c => c.alive) * p.additivePerController100; break;
                    case "C49": amount = (BigInteger)Count(counts, 5) * p.additivePerFive100; break;
                    case "C63": amount = (BigInteger)Math.Max(s.permanentDiceCount, n + pool.Length) * p.additivePerPermanentDie100; break; // v1.2 (RULES_DELTA 3.3-c): temporary dice count
                    case "C137": amount = (BigInteger)pips.Count(v => v == t.state.starPip) * p.additivePerMatch100; break;
                    case "C139": amount = (BigInteger)(s.wallet / p.goldPerStep) * p.additivePerGoldStep100; break;
                    // C141 keeps its count of cleared stages in `growth`; GrowthHalf does not touch the countdown.
                    case "C141": amount = p.initialAdditive100 - (BigInteger)t.state.growth * p.decayPerClear100; break;
                    case "C147": amount = (BigInteger)pool.Length * p.additivePerPoolDie100; break;
                    case "C148": amount = (BigInteger)s.rollsRemaining * p.additivePerUnusedRoll100 + growthOf(t); break; // v1.1.5: + growth
                    case "C150": amount = (BigInteger)s.submissionOrdinalBefore * p.additivePerPreviousSubmit100; break;
                    case "C151": amount = (BigInteger)emptySlots * p.additivePerEmptyOrdinarySlot100; break;
                    case "C152": amount = (BigInteger)commons * p.additivePerCommon100; break;
                    default: amount = ControllerRules.IsGrowthAdditive(t.abilityId) || ControllerRules.IsGrowthConditionalAdditive(t.abilityId) ? growthOf(t) : p.additiveBonus100; break;
                }
                addBonus("controller", t.abilityId, t, -1, amount);
            }
            int enchantAddCount = 0;
            if (!silence) foreach (var t in triggered.Where(x => x.HasEnchantment(ControllerRules.ScoreEnchantmentId))) { addBonus("enchantment", ControllerRules.ScoreEnchantmentId, t, -1, cfg.enchantRules.scoreAdd100); enchantAddCount++; }
            // Controller-side product M: every factor is exact, in card order.
            // v1.2 (RULES_DELTA 2-b to 2-d): the red-group factors of C69 and C146 multiply once, at the leftmost source.
            Func<AbilitySource, bool> leftmost = t => ReferenceEquals(t, triggered.First(x => x.abilityId == t.abilityId));
            foreach (var t in triggered)
            {
                BigInteger num = 1, den = 1; bool multiply = true; var q = P(t);
                switch (t.abilityId)
                {
                    // v1.1.1 C49: with a 5 it only adds; without one every triggered source halves the score.
                    case "C49": if (Count(counts, 5) > 0) multiply = false; else { num = q.noFiveMultiplier100; den = 100; } break;
                    // v1.1.6 (RULES_DELTA 2.5-e): the owner's draw is a position; each source reads it in the table of its own star.
                    case "C53": if (!choices.TryGetValue(t.stateOwnerId, out var choice)) throw new ArgumentException("C53 outcome must be frozen before Evaluate; use Preview for ranges."); num = choice.position >= 0 ? q.factorUnits2[choice.position] : choice.units2; den = 2; break;
                    case "C71": { int k = pool.Count(d => d.currentPip == q.pip); num = BigInteger.Pow(q.stepNumerator, k); den = BigInteger.Pow(q.stepDenominator, k); break; }
                    case "C87": { int k = maxSame - q.minSamePip + 1; num = BigInteger.Pow(q.stepNumerator, k); den = BigInteger.Pow(q.stepDenominator, k); break; }
                    case "C89": { int k = s.dice.Count(d => d.isGold); num = BigInteger.Pow(q.stepNumerator, k); den = BigInteger.Pow(q.stepDenominator, k); break; }
                    case "C103": num = s.permanentDiceCount <= q.strictMaxOwnedPermanentDice ? q.strictScoreMultiplier100 : s.permanentDiceCount <= q.maxOwnedPermanentDice ? q.scoreMultiplier100 : q.looseScoreMultiplier100; den = 100; break;
                    // v1.1.5 (RULES_DELTA 4.2, 5): C86 is one factor (step)^(pairKinds - 1); C159 one factor per source on a straight.
                    case "C86": { int k = pairKinds - 1; num = BigInteger.Pow(q.stepNumerator, k); den = BigInteger.Pow(q.stepDenominator, k); break; }
                    case "C159": num = q.baseMultiplier100 + (BigInteger)q.perExtraPip100 * (longestRun - requiredLength); den = 100; break;
                    case "C155": num = Count(counts, 1) >= q.minOnes ? q.enhancedScoreMultiplier100 : q.scoreMultiplier100; den = 100; break;
                    // v1.1.3 (RULES_DELTA 6.1, 6.2): the multiplying halves of C47 and C151, C157 and C158. A power is one
                    // factor (MultiplierHalf halves it once, like C71, C87 and C89).
                    case "C47": { int k = instances.Count(c => c.alive); num = BigInteger.Pow(q.multiplierPerController100, k); den = BigInteger.Pow(100, k); break; }
                    case "C151": num = BigInteger.Pow(q.multiplierPerEmptyOrdinarySlot100, emptySlots); den = BigInteger.Pow(100, emptySlots); break;
                    case "C157": num = Math.Min(q.maxScoreMultiplier100, checked(q.scoreMultiplier100 + q.perMissingDie100 * Math.Max(0, cfg.initialDiceCount - s.permanentDiceCount))); den = 100; break;
                    // v1.1.6 (RULES_DELTA 6.1-a): at most maxRepeatedScores repeated scores are counted.
                    case "C158": if (repeatedScores == 0) multiply = false; else { num = BigInteger.Pow(q.echoMultiplier100, repeatedCounted); den = BigInteger.Pow(100, repeatedCounted); } break;
                    case "C69": { int k = Math.Min(redCount, q.groupMultiplierCap); if (k < q.groupMultiplierFrom || !leftmost(t)) multiply = false; else { num = 100 + (BigInteger)q.groupMultiplierStep100 * (k - q.groupMultiplierFrom + 1); den = 100; } break; }
                    case "C146": if (redCount < q.minRedGroup || !leftmost(t)) multiply = false; else { num = q.scoreMultiplier100; den = 100; } break;
                    default:
                        if (ControllerRules.IsGrowthMultiplier(t.abilityId)) ControllerRules.GrowthMultiplier(cfg, t, growthHalf, out num, out den); // v1.1.6 (2.3-d)
                        else if (q.scoreMultiplier100 > 0) { num = q.scoreMultiplier100; den = 100; }
                        else multiply = false;
                        break;
                }
                if (!multiply) continue;
                // v1.1.2 (RULES_DELTA 4.5): MultiplierHalf reads a card factor f > 1 as 1 + (f - 1) / 2 = (p + q) / 2q.
                if (multiplierHalf && num > den) { num += den; den *= 2; }
                var gcd = BigInteger.GreatestCommonDivisor(num, den); num /= gcd; den /= gcd;
                factors.Add(new MultiplierFactor { emitterId = t.emitterId, abilityId = t.abilityId, stateOwnerId = t.stateOwnerId, numerator = ExactScoreMath.SaveDecimal(num), denominator = ExactScoreMath.SaveDecimal(den) });
                xnum *= num; xden *= den; gcd = BigInteger.GreatestCommonDivisor(xnum, xden); xnum /= gcd; xden /= gcd;
            }
            // Growth of real instances caused by this submission, applied by the session after the score is recorded:
            // at most one entry per real, effective instance, in card order. A controller disabled for this stage has
            // no ability at all, so it plans no state change either. delta is in the unit of the card.
            var disabledNow = new HashSet<string>(s.disabledControllerIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            var growthChanges = new List<GrowthChange>();
            // v1.1.7 (RULES_DELTA 3-e): the trait grows by the rules of its card, under its own owner id, before the cards.
            Action<string, string> planGrowth = (instanceId, definitionId) =>
            {
                int growthEvent = ControllerRules.HasGrowth(definitionId) ? cfg.Controller(definitionId).parameters.growthEvent : 0;
                switch (definitionId)
                {
                    // v1.1.1 C54: same primary hand as the previous valid submission grows it; another hand halves what
                    // it has grown; the very first submission of a run has nothing to compare with and plans nothing.
                    case "C54":
                        if (string.IsNullOrEmpty(s.previousPrimaryHandId)) break;
                        growthChanges.Add(primary == s.previousPrimaryHandId ? new GrowthChange { ownerInstanceId = instanceId, abilityId = "C54", delta = growthEvent } : new GrowthChange { ownerInstanceId = instanceId, abilityId = "C54", halve = true }); break;
                    case "C55": growthChanges.Add(new GrowthChange { ownerInstanceId = instanceId, abilityId = "C55", delta = growthEvent }); break;
                    case "C56": if (redN == 0) growthChanges.Add(new GrowthChange { ownerInstanceId = instanceId, abilityId = "C56", delta = growthEvent }); break;
                    // v1.2 (RULES_DELTA 2-e): the bigger the red group (up to the cap), the more it grows.
                    case "C57": { var red = cfg.Controller("C57").parameters; int k = Math.Min(redCount, red.groupMultiplierCap); if (k >= red.minRedGroup) growthChanges.Add(new GrowthChange { ownerInstanceId = instanceId, abilityId = "C57", delta = checked((long)growthEvent + red.growthEventPerExtraRed * (k - red.minRedGroup)) }); break; }
                    // v1.1.5 (RULES_DELTA 6.2): the hand and conditional growth cards grow when their own source triggered; C148 by
                    // rolls left x event. C161 follows its own rule below; C135 grows on item use in the session.
                    case "C161": break;
                    default:
                        if ((ControllerRules.IsGrowthHandAdd(definitionId) || ControllerRules.IsGrowthConditionalAdditive(definitionId)) && triggered.Any(t => t.emitterId == instanceId && t.abilityId == definitionId))
                            growthChanges.Add(new GrowthChange { ownerInstanceId = instanceId, abilityId = definitionId, delta = definitionId == "C148" ? checked((long)s.rollsRemaining * growthEvent) : growthEvent });
                        break;
                }
            };
            if (ControllerRules.HasTrait(s.trait)) planGrowth(ControllerRules.TraitSourceId, s.trait.definitionId);
            foreach (var c in instances.Where(x => x.alive && !disabledNow.Contains(x.instanceId))) planGrowth(c.instanceId, c.definitionId);
            // v1.1.5 (RULES_DELTA 6.5): every real, effective C161 grows by growthEvent x the number of OTHER card instances this plan
            // grows (positive delta; C54's halving and another C161 do not count; v1.1.7 3-b: nor does the trait, which is no card).
            int grownOthers = growthChanges.Count(g => !g.halve && g.delta > 0 && g.ownerInstanceId != ControllerRules.TraitSourceId);
            if (grownOthers > 0)
            {
                foreach (var c in instances.Where(x => x.alive && !disabledNow.Contains(x.instanceId) && x.definitionId == "C161"))
                    growthChanges.Add(new GrowthChange { ownerInstanceId = c.instanceId, abilityId = "C161", delta = checked((long)cfg.Controller("C161").parameters.growthEvent * grownOthers) });
                // The plan stays in card order (one entry per real instance), C161's entries included.
                var position = instances.Select((x, i) => new { x.instanceId, i }).ToDictionary(x => x.instanceId, x => x.i, StringComparer.Ordinal);
                position[ControllerRules.TraitSourceId] = -1;
                growthChanges = growthChanges.OrderBy(g => position[g.ownerInstanceId]).ToList();
            }
            // v1.2 (RULES_DELTA 3.6): a real, effective C46 multiplies the growth this submission gives the card on its right,
            // C161's own included; a halving is no growth. Each card has one left-hand neighbour, so it happens at most once.
            for (int i = 0; i + 1 < instances.Length; i++)
                if (instances[i].alive && instances[i].definitionId == "C46" && !disabledNow.Contains(instances[i].instanceId))
                    foreach (var g in growthChanges.Where(g => g.ownerInstanceId == instances[i + 1].instanceId && !g.halve && g.delta > 0)) g.delta = checked(g.delta * cfg.Controller("C46").parameters.rightGrowthMultiplier);
            // v1.0 factors outside the controller chain: the item multiplier (I09) and the boss half-score effects.
            var globalFactors = new List<MultiplierFactor>(); BigInteger gnum = 1, gden = 1;
            if (s.scoreItemMultiplier > 1) { globalFactors.Add(new MultiplierFactor { emitterId = "ITEM", abilityId = "I09", numerator = ExactScoreMath.SaveDecimal(s.scoreItemMultiplier), denominator = "1" }); gnum *= s.scoreItemMultiplier; }
            if ((fx("FirstHalf") && s.submissionOrdinalBefore == 0) || (fx("LaterHalf") && s.submissionOrdinalBefore >= 1)) { globalFactors.Add(new MultiplierFactor { emitterId = "BOSS", abilityId = modifier.id, numerator = "1", denominator = "2" }); gden *= 2; }
            // Permanent face changes, per triggered source in controller order, computed from the frozen faces only.
            // v1.1.1 section 6.1: every entry names the real owner, who earns the cultivation count if the face changes.
            var faceChanges = new List<FaceChange>(); int[] firstAndLast = n == 1 ? new[] { 0 } : new[] { 0, n - 1 };
            // v1.1.6 (RULES_DELTA 7-d, DIAMOND_PARAMS): the diamond versions widen the targets (every submitted die, every
            // face, the opposite face too) or set a value outright; timing, the frozen faces and the limits are the one-star ones.
            int[] everyDie = Enumerable.Range(0, n).ToArray();
            foreach (var t in triggered)
            {
                var p = P(t);
                Action<string, string, string, int, string> change = (dieId, faceId, kind, amount, text) => faceChanges.Add(new FaceChange { sourceId = t.abilityId, emitterId = t.emitterId, stateOwnerId = t.stateOwnerId, dieId = dieId, faceId = faceId, kind = kind, amount = amount, text = text });
                switch (t.abilityId)
                {
                    case "C117": foreach (int i in p.allSubmittedDice ? everyDie : firstAndLast) if (DieFacts.Face(s.dice[i]) != null) change(s.dice[i].dieId, s.dice[i].faceId, "gold", 1, null); break;
                    case "C118":
                        foreach (var die in s.dice)
                        {
                            var face = DieFacts.Face(die); if (face == null) continue;
                            if (!p.allFaces) change(die.dieId, cfg.Opposite(die.faceId), "color", 0, face.baseColor);
                            else foreach (var other in die.permanentFacesCopy.Where(f => f.faceId != die.faceId).OrderBy(f => f.faceId, StringComparer.Ordinal)) change(die.dieId, other.faceId, "color", 0, face.baseColor);
                        }
                        break;
                    case "C119":
                        foreach (int i in firstAndLast)
                        {
                            var die = s.dice[i]; var face = DieFacts.Face(die); if (face == null) continue;
                            foreach (var other in die.permanentFacesCopy.Where(f => f.faceId != die.faceId && f.permanentPip != face.permanentPip).OrderBy(f => f.faceId, StringComparer.Ordinal).Take(cfg.OtherFacesRewritten(p.facesPerDie, die.permanentFacesCopy.Length))) change(die.dieId, other.faceId, "pipSet", face.permanentPip, null);
                        }
                        break;
                    case "C122": foreach (var die in s.dice) if (DieFacts.Face(die) != null) { change(die.dieId, die.faceId, "pipSet", p.pip, null); if (p.alsoOppositeFace) change(die.dieId, cfg.Opposite(die.faceId), "pipSet", p.pip, null); } break;
                    // C123 chooses by the frozen physical pip: below the middle band +lowPipDelta, above it highPipDelta.
                    case "C123":
                        foreach (var die in s.dice)
                        {
                            if (DieFacts.Face(die) == null) continue;
                            // The face-up side and, for a diamond, its opposite: each by its own frozen pip.
                            foreach (string faceId in p.alsoOppositeFace ? new[] { die.faceId, cfg.Opposite(die.faceId) } : new[] { die.faceId })
                            {
                                var face = die.permanentFacesCopy.First(f => f.faceId == faceId);
                                if (face.permanentPip < p.pips[0]) change(die.dieId, faceId, "pipDelta", p.lowPipDelta, null);
                                else if (face.permanentPip > p.pips[p.pips.Length - 1]) change(die.dieId, faceId, "pipDelta", p.highPipDelta, null);
                            }
                        }
                        break;
                    // A diamond C124 sets the weight to the cap (kind weightSet); a diamond C126 sets the pip to the maximum of the
                    // die it lies on (v1.1.7 RULES_DELTA 2.2-a: 6 or 8).
                    case "C124": foreach (var die in s.dice) if (DieFacts.Face(die) != null) { if (p.weightToCap) change(die.dieId, die.faceId, "weightSet", cfg.maxFaceWeight, null); else change(die.dieId, die.faceId, "weightDelta", p.delta, null); } break;
                    case "C126": foreach (var d in pool) { if (p.pipToMax) change(d.dieId, d.faceId, "pipSet", cfg.MaxPipOfFace(d.faceId), null); else change(d.dieId, d.faceId, "pipDelta", p.delta, null); } break;
                    case "C127":
                        {
                            var source = DieFacts.Face(s.dice[p.sourceIndex]); if (source == null) break;
                            // One star: the last die; diamond: every other submitted die, in submission order.
                            // v1.1.7 (RULES_DELTA 2.2-b): a pip the target's kind does not have becomes the highest it has (7, 8 -> 6 on a d6).
                            foreach (int i in p.allOtherDice ? everyDie.Where(x => x != p.sourceIndex).ToArray() : new[] { n - 1 })
                            {
                                var target = s.dice[i]; if (DieFacts.Face(target) == null) continue;
                                change(target.dieId, target.faceId, "pipSet", Math.Min(source.permanentPip, cfg.MaxPipOfFace(target.faceId)), null); change(target.dieId, target.faceId, "color", 0, source.baseColor);
                                change(target.dieId, target.faceId, "texture", 0, source.texture); change(target.dieId, target.faceId, "gold", source.isGold ? 1 : 0, null);
                            }
                            break;
                        }
                }
            }
            // Sources behind the older rewrites, in the order those rewrites run: C07, C26, C36/C37, C15, C38.
            Func<AbilitySource, CultivationSourceBinding> bind = t => new CultivationSourceBinding { abilityId = t.abilityId, emitterId = t.emitterId, stateOwnerId = t.stateOwnerId };
            Func<string, IEnumerable<CultivationSourceBinding>> firstOf = id => triggered.Where(t => t.abilityId == id).Take(1).Select(bind);
            var cultivationSources = firstOf("C07").Concat(firstOf("C26")).Concat(triggered.Where(t => t.abilityId == "C36" || t.abilityId == "C37").Select(bind)).Concat(firstOf("C15")).Concat(firstOf("C38")).ToArray();
            // C43 clamps by the real level: a hand that is really at the cap is not upgraded even when it scored at level 0.
            var realLevels = (s.handLevels ?? Array.Empty<HandLevel>()).ToDictionary(h => h.handId, h => h.level, StringComparer.Ordinal);
            int requested = sumOf("C43", x => x.levelAddPerSource);
            // v1.1.6 (W4 reading G-06): growthNetDelta and growthIndices describe the one-star C36 / C37 sources alone, as
            // before; copyFirstToSecond and dyeAllFacesRed say that C07 / C26 act at all (either star). The complete targets
            // (diamond sources included) follow below in copyFirstToIndices, dyeAllFacesRedIndices and pipDeltaByDie.
            Func<string, bool, bool> hitAt = (id, two) => triggered.Any(t => t.abilityId == id && (t.star == 2) == two);
            var growers = triggered.Where(t => t.abilityId == "C36" || t.abilityId == "C37").ToArray(); var oneStarGrowers = growers.Where(t => t.star != 2).ToArray();
            var plan = new AfterScorePlan
            {
                earnedGold = sumOf("C01", x => x.goldPerValidSubmission),
                copyFirstToSecond = hits("C07") > 0,
                redSpreadIndices = (hitAt("C15", false) ? spread : Array.Empty<int>()).Union(hitAt("C15", true) ? spreadDiamond : Array.Empty<int>()).OrderBy(i => i).ToArray(),
                dyeAllFacesRed = hits("C26") > 0,
                growthNetDelta = checked(oneStarGrowers.Sum(t => P(t).delta)),
                growthIndices = oneStarGrowers.Length > 0 ? P(oneStarGrowers.FirstOrDefault(t => t.abilityId == "C36") ?? oneStarGrowers[0]).indices.Where(i => i < n).ToArray() : Array.Empty<int>(),
                blueSpreadIndices = triggered.Any(t => t.abilityId == "C38" && P(t).allSubmittedDice) ? everyDie : hits("C38") > 0 ? (n == 1 ? new[] { 0 } : new[] { 0, n - 1 }) : Array.Empty<int>(),
                upgradeHandId = requested > 0 ? primary : null,
                upgradeRequested = requested,
                upgradeApplied = requested > 0 ? Math.Max(0, Math.Min(requested, (s.debug ? cfg.debug.maxHandLevel : cfg.maxHandLevel) - Level(realLevels, primary))) : 0,
                nextPreviousPrimary = primary,
                nextColorOwnerIds = instances.Where(c => c.alive && !disabledNow.Contains(c.instanceId) && c.definitionId == "C45").Select(c => c.instanceId).ToArray(),
                randomFactorOwnerIds = instances.Where(c => c.alive && !disabledNow.Contains(c.instanceId) && c.definitionId == "C53").Select(c => c.instanceId).ToArray(),
                cannonRiskEmitterIds = triggered.Where(t => t.abilityId == "C42").Select(t => t.emitterId).ToArray(),
                growthChanges = growthChanges.ToArray(),
                faceChanges = faceChanges.ToArray(),
                goldSpent = goldSpent,
                glassRiskDieIds = s.dice.Where(d => d.isGlass).Select(d => d.dieId).ToArray(),
                cultivationSourceBindings = cultivationSources
            };
            // v1.1.6 (RULES_DELTA 7-d, W4 reading G-06): the complete targets of C07, C26 and C36 / C37.
            // C07: one star rewrites its target die (exactly two dice), a diamond every die after the first. C26: one star dyes
            // the one die, a diamond every submitted die (one or two). C36 / C37: each source adds its delta to its own dice
            // (one star the first three, a diamond all of them) and each die takes the net once.
            plan.copyFirstToIndices = hitAt("C07", true) ? everyDie.Skip(1).ToArray() : hitAt("C07", false) ? new[] { cfg.Controller("C07").parameters.targetIndex } : Array.Empty<int>();
            plan.dyeAllFacesRedIndices = hitAt("C26", true) ? everyDie : hitAt("C26", false) ? new[] { 0 } : Array.Empty<int>();
            plan.pipDeltaByDie = everyDie.Select(i => checked(growers.Sum(t => P(t).allSubmittedDice || P(t).indices.Contains(i) ? P(t).delta : 0))).ToArray();
            // B x H x R x (1 + A) x M x G as one reduced fraction; the only rounding is the final floor.
            BigInteger numerator = baseTotal * hand * redMult * (100 + additiveTotal) * xnum * gnum, denominator = (BigInteger)1000000 * xden * gden;
            var reduce = BigInteger.GreatestCommonDivisor(numerator, denominator); numerator /= reduce; denominator /= reduce;
            return new ScoreBreakdown
            {
                effectivePips = pips,
                effectiveColors = colors,
                pipContributions = contributions,
                pipSum = ExactScoreMath.SaveDecimal(pipSum),
                unusedRollBonus = bonus,
                matchedGroupIds = matched,
                chosenGroupId = chosen?.id,
                primaryHandId = primary,
                colorId = colorId,
                groupMult100 = group,
                straightMult100 = straight,
                totalHandMult100 = hand,
                colorAdd100 = colorAdd,
                additiveEntries = additive.ToArray(),
                additiveTotal100 = checked((long)additiveTotal),
                enchantAdditiveCount = enchantAddCount,
                pairKinds = pairKinds,
                walletBaseAdd = ExactScoreMath.SaveDecimal(walletAdd),
                emptySlotBaseAdd = emptyAdd,
                enchantBaseAdd = enchantAdd,
                baseTotal = ExactScoreMath.SaveDecimal(baseTotal),
                enchantBaseCount = baseCount,
                redGroupingMode = merge ? "all_red" : map ? "one_as_four" : "same_value",
                redCount = redCount,
                redValue = redValue,
                redMult100 = redMult,
                redRewardCapped = redCount > cfg.debug.redGroupCapForExperiments,
                controllerMultiplierNumerator = ExactScoreMath.SaveDecimal(xnum),
                controllerMultiplierDenominator = ExactScoreMath.SaveDecimal(xden),
                multiplierFactors = factors.ToArray(),
                triggeredMultiplierIds = factors.Select(f => f.abilityId).ToArray(),
                triggeredControllerIds = triggered.Select(t => t.abilityId).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
                triggeredSourceIds = triggered.Select(t => t.emitterId).ToArray(),
                afterScorePlan = plan,
                pipRetriggers = retriggers,
                retriggerEntries = retriggerEntries.ToArray(),
                handMultAdd100 = handAdd,
                redPoolCount = redPool,
                controllerBaseAdds = controllerAdds.ToArray(),
                sealedDice = sealedDice,
                globalFactors = globalFactors.ToArray(),
                handMultBeforeModifier100 = handBeforeModifier,
                redBonusCount = redBonus,
                scatterMult100 = scatter,
                colorHandMult100 = colorHand,
                straightRunLength = longestRun,
                straightRequiredLength = requiredLength,
                retriggerEvents = retriggerEvents,
                retriggerBaseAdd = retriggerAdd,
                repeatedScores = repeatedScores,
                repeatedScoresCounted = repeatedCounted,
                sourceStars = sources.Where(x => x.abilityId != null).Select(x => new SourceStar { emitterId = x.emitterId, abilityId = x.abilityId, star = x.star }).ToArray(),
                scoreNumerator = ExactScoreMath.SaveDecimal(numerator),
                scoreDenominator = ExactScoreMath.SaveDecimal(denominator),
                score = ExactScoreMath.SaveDecimal(numerator / denominator)
            };
        }
        /// <summary>v1.1.7 (RULES_DELTA 2.4-a): the pip B40 turns x into on the die this face belongs to: 7 - x or 9 - x.</summary>
        internal static int Flipped(GameConfig cfg, string faceId, int pip) => cfg.minPipValue + cfg.MaxPipOfFace(faceId) - pip;
        private static int Count(IReadOnlyDictionary<int, int> counts, int pip) => counts.TryGetValue(pip, out int n) ? n : 0;
        /// <summary>v1.1.3 (RULES_DELTA 6.2): the dice that form the straight, ascending by submission index. The run is the
        /// longest stretch of consecutive distinct effective pips of at least `requiredLength` (on a tie the one with the
        /// higher pips); for each pip of it the leftmost submitted die showing that pip. Empty without a straight.</summary>
        public static int[] StraightMembers(int[] pips, int requiredLength)
        {
            if (pips == null) throw new ArgumentNullException(nameof(pips));
            var distinct = pips.Distinct().OrderBy(v => v).ToArray(); int bestStart = -1, bestLength = 0;
            for (int i = 0; i < distinct.Length;)
            {
                int j = i; while (j + 1 < distinct.Length && distinct[j + 1] == distinct[j] + 1) j++;
                int length = j - i + 1;
                if (length >= requiredLength && length >= bestLength) { bestLength = length; bestStart = i; }
                i = j + 1;
            }
            if (bestStart < 0) return Array.Empty<int>();
            return distinct.Skip(bestStart).Take(bestLength).Select(v => Array.IndexOf(pips, v)).OrderBy(i => i).ToArray();
        }
        /// <summary>v1.1.5 (RULES_DELTA 4.5, R-09): the dice of the pairs whose effective pips add up to `pairSum`, ascending by
        /// submission index. For each a below pairSum / 2 with m = min(dice showing a, dice showing pairSum - a): the leftmost m
        /// dice showing a and the leftmost m showing pairSum - a (an even pairSum pairs pairSum / 2 with itself).</summary>
        public static int[] SumPairMembers(int[] pips, int pairSum)
        {
            if (pips == null) throw new ArgumentNullException(nameof(pips));
            var members = new List<int>();
            for (int a = 1; a * 2 <= pairSum; a++)
            {
                int other = pairSum - a, m = a == other ? pips.Count(v => v == a) / 2 * 2 : Math.Min(pips.Count(v => v == a), pips.Count(v => v == other));
                if (m == 0) continue;
                members.AddRange(Enumerable.Range(0, pips.Length).Where(i => pips[i] == a).Take(m));
                if (a != other) members.AddRange(Enumerable.Range(0, pips.Length).Where(i => pips[i] == other).Take(m));
            }
            return members.OrderBy(i => i).ToArray();
        }
        private static int Level(Dictionary<string, int> levels, string id) => levels.TryGetValue(id, out int n) ? n : 0;
        private static int Multiplier(HandDefinition h, Dictionary<string, int> levels, int max) => HandEvaluator.Multiplier100(h, Level(levels, h.id), max);
        private static void Validate(SubmissionSnapshot s, GameConfig cfg)
        {
            if (s == null || cfg == null) throw new ArgumentNullException();
            if (s.capacity < 1 || s.capacity > (s.debug ? cfg.debug.maxSubmitCapacity : cfg.maxSubmitCapacity) || s.dice == null || s.dice.Length < 1 || s.dice.Length > s.capacity || s.rollsRemaining < 0 || s.submissionOrdinalBefore < 0 || s.wallet < 0) throw new ArgumentException("Invalid frozen submission.");
            if (!string.IsNullOrEmpty(s.configVersion) && s.configVersion != cfg.configVersion) throw new ArgumentException("Config mismatch.");
            if (s.dice.Any(d => d == null || string.IsNullOrEmpty(d.dieId) || string.IsNullOrEmpty(d.faceId) || !FrozenDieLegal(d, cfg) || (d.currentColor != "red" && d.currentColor != "blue")) || s.dice.Select(d => d.dieId).Distinct(StringComparer.Ordinal).Count() != s.dice.Length) throw new ArgumentException("Invalid frozen dice.");
            ControllerRules.ValidateInstances(ControllerRules.Resolve(s), cfg, s.debug, false);
            ValidateLevels(s.handLevels, id => cfg.Hand(id).maxLevel, s.debug ? cfg.debug.maxHandLevel : 0);
            ValidateLevels(s.colorLevels, id => cfg.Color(id).maxLevel, s.debug ? cfg.debug.maxColorLevel : 0);
            if (s.previousPrimaryHandId != null && s.previousPrimaryHandId != "" && s.previousPrimaryHandId != "scatter") cfg.Hand(s.previousPrimaryHandId);
            var choices = s.resolvedRandomChoices ?? Array.Empty<RandomMultiplierChoice>();
            if (choices.Any(c => c == null || string.IsNullOrEmpty(c.ownerInstanceId) || !cfg.Controller("C53").parameters.factorUnits2.Contains(c.units2)) || choices.Select(c => c.ownerInstanceId).Distinct(StringComparer.Ordinal).Count() != choices.Length) throw new ArgumentException("Invalid random score choices.");
            // v1.1.6 (RULES_DELTA 2.5-e): a recorded position lies in the table and units2 is the one-star value there.
            int[] oneStarTable = cfg.Controller("C53").parameters.factorUnits2;
            if (choices.Any(c => c.position < -1 || c.position >= oneStarTable.Length || (c.position >= 0 && oneStarTable[c.position] != c.units2))) throw new ArgumentException("Invalid random score position.");
            if (s.rollsUsed < 0 || s.submissionsRemainingBefore < 0 || s.permanentDiceCount < 0) throw new ArgumentException("Invalid frozen hand context.");
            if (!string.IsNullOrEmpty(s.stageScoreBefore)) ExactScoreMath.Parse(s.stageScoreBefore);
            if (!string.IsNullOrEmpty(s.stageTarget) && ExactScoreMath.Parse(s.stageTarget) <= 0) throw new ArgumentException("Invalid frozen stage target.");
            var pool = s.poolDice ?? Array.Empty<PoolDie>();
            if (pool.Length > (s.debug ? cfg.debug.maxDice : cfg.maxActiveDice) || pool.Any(d => d == null || string.IsNullOrEmpty(d.dieId) || d.currentPip < 1 || d.currentPip > cfg.MaxPipOfFace(d.faceId) || (d.currentColor != "red" && d.currentColor != "blue"))
                || pool.Select(d => d.dieId).Concat(s.dice.Select(d => d.dieId)).Distinct(StringComparer.Ordinal).Count() != pool.Length + s.dice.Length) throw new ArgumentException("Invalid frozen pool dice.");
            if (!string.IsNullOrEmpty(s.modifierId)) cfg.Modifier(s.modifierId);
            if (!string.IsNullOrEmpty(s.stageKind) && s.stageKind != "normal" && s.stageKind != "pressure" && s.stageKind != "boss") throw new ArgumentException("Invalid stage kind.");
            if (s.inventoryCount < 0 || s.ordinaryControllerSlots < 0 || (s.scoreItemMultiplier != 0 && s.scoreItemMultiplier != 2) || (s.redWave && s.blueWave)) throw new ArgumentException("Invalid frozen item context.");
            var controllerIds = ControllerRules.Resolve(s).Select(c => c.instanceId).ToArray(); var disabledIds = s.disabledControllerIds ?? Array.Empty<string>();
            if (disabledIds.Any(id => !controllerIds.Contains(id)) || disabledIds.Distinct(StringComparer.Ordinal).Count() != disabledIds.Length) throw new ArgumentException("Invalid disabled controllers.");
            foreach (string used in s.stageHandsUsed ?? Array.Empty<string>()) cfg.Hand(used);
            var owners = ControllerRules.Resolve(s).Where(c => c.alive && c.definitionId == "C53").Select(c => c.instanceId).ToArray();
            if (choices.Any(c => !owners.Contains(c.ownerInstanceId))) throw new ArgumentException("Random choice owner is not a live C53.");
        }
        /// <summary>v1.1.7 (RULES_DELTA 2.1): the face id names the kind; the pip shown and the sum of all faces fit that kind.</summary>
        private static bool FrozenDieLegal(SubmissionDie d, GameConfig cfg)
        {
            var kind = cfg.KindOfFace(d.faceId);
            return d.currentPip >= 1 && d.currentPip <= kind.maxPip && d.permanentSixFaceSum >= kind.faceCount && d.permanentSixFaceSum <= kind.faceCount * kind.maxPip;
        }
        private static void ValidateLevels(HandLevel[] entries, Func<string, int> max, int debugMax)
        {
            var levels = entries ?? Array.Empty<HandLevel>(); if (levels.Any(h => h == null) || levels.Select(h => h.handId).Distinct(StringComparer.Ordinal).Count() != levels.Length) throw new ArgumentException("Duplicate/null levels.");
            foreach (var h in levels) { int bound = max(h.handId); if (h.level < 0 || h.level > (debugMax > 0 ? debugMax : bound)) throw new ArgumentException("Level out of range."); }
        }
    }
    /// <summary>v0.9: facts about a submitted die derived from its frozen faces (v1.1.7: six F faces or eight E faces, all of
    /// them of the kind of the face that is up). A snapshot without the face copy never qualifies.</summary>
    public static class DieFacts
    {
        private static bool Complete(SubmissionDie d) => d.permanentFacesCopy != null && d.permanentFacesCopy.Length == (d.faceId != null && d.faceId.StartsWith("E", StringComparison.Ordinal) ? 8 : 6) && d.permanentFacesCopy.All(f => f != null);
        /// <summary>v1.0: the frozen physical face that is up, or null when the snapshot carries no copy of all faces.</summary>
        public static FaceState Face(SubmissionDie d) => Complete(d) ? d.permanentFacesCopy.FirstOrDefault(f => f.faceId == d.faceId) : null;
        public static string Texture(SubmissionDie d) => Complete(d) ? d.permanentFacesCopy.FirstOrDefault(f => f.faceId == d.faceId)?.texture ?? "none" : "none";
        public static bool MonoColor(SubmissionDie d) => Complete(d) && d.permanentFacesCopy.All(f => f.baseColor == d.permanentFacesCopy[0].baseColor);
        public static bool MonoPip(SubmissionDie d) => Complete(d) && d.permanentFacesCopy.All(f => f.permanentPip == d.permanentFacesCopy[0].permanentPip);
        public static int OppositePip(SubmissionDie d, GameConfig cfg)
        {
            if (!Complete(d)) return 0; string opposite = cfg.Opposite(d.faceId);
            return d.permanentFacesCopy.FirstOrDefault(f => f.faceId == opposite)?.permanentPip ?? 0;
        }
    }
    public static class HandEvaluator
    {
        public static int Multiplier100(HandDefinition hand, int level, int maxLevel = -1)
        {
            if (hand == null) throw new ArgumentNullException(nameof(hand)); if (level < 0 || level > (maxLevel < 0 ? hand.maxLevel : maxLevel)) throw new ArgumentOutOfRangeException(nameof(level)); return checked(hand.baseMult100 + hand.incrementPerLevel100 * level);
        }
        /// <summary>v1.1.1: the additive bonus of a colour in hundredths (all blue 25 + 50 per level, all red 50 + 50 per level).</summary>
        public static int ColorAdd100(ColorDefinition color, int level, int maxLevel = -1)
        {
            if (color == null) throw new ArgumentNullException(nameof(color)); if (level < 0 || level > (maxLevel < 0 ? color.maxLevel : maxLevel)) throw new ArgumentOutOfRangeException(nameof(level)); return checked(color.baseAdd100 + color.addPerLevel100 * level);
        }
        public static string[] SameValueCandidates(IReadOnlyDictionary<int, int> counts)
        {
            if (counts == null) throw new ArgumentNullException(nameof(counts)); var ids = new List<string>(); int max = counts.Count == 0 ? 0 : counts.Values.Max(), pairs = counts.Values.Count(n => n >= 2), trips = counts.Values.Count(n => n >= 3);
            if (max >= 2) ids.Add("pair"); if (pairs >= 2) ids.Add("two_pair"); if (max >= 3) ids.Add("trips"); if (counts.Any(a => a.Value >= 3 && counts.Any(b => b.Key != a.Key && b.Value >= 2))) ids.Add("full_house");
            if (pairs >= 3) ids.Add("three_pair"); if (max >= 4) ids.Add("quads"); if (trips >= 2) ids.Add("two_trips"); if (max >= 5) ids.Add("five_kind"); if (pairs >= 4) ids.Add("four_pair"); if (max >= 6) ids.Add("six_kind"); if (max >= 7) ids.Add("seven_kind"); if (max >= 8) ids.Add("eight_kind"); return ids.ToArray();
        }
        /// <summary>v1.1.5 (RULES_DELTA 3.1): the run a straight needs with `easySources` effective C29 sources (mimics
        /// included): max(C29 floor, minStraightLength - sources x reduction); minStraightLength without any.</summary>
        /// v1.1.6 (DIAMOND_PARAMS C29): a diamond source shortens the run by its own (larger) reduction; the floor is the same.
        public static int RequiredStraightLength(GameConfig cfg, int easySources, int diamondSources = 0)
        {
            if (cfg == null) throw new ArgumentNullException(nameof(cfg)); if (easySources <= 0 && diamondSources <= 0) return cfg.minStraightLength;
            var p = cfg.Controller("C29").parameters; var d = cfg.Controller("C29").ParametersFor(2);
            long reduction = (long)Math.Max(0, easySources) * p.lengthReductionPerSource + (long)Math.Max(0, diamondSources) * d.lengthReductionPerSource;
            return Math.Max(p.minimumStraightLength, cfg.minStraightLength - (int)Math.Min(cfg.minStraightLength, reduction));
        }
        /// <summary>v1.1.5 (RULES_DELTA 3.1): the length of the longest run of consecutive different values (0 for none).</summary>
        public static int LongestRun(IEnumerable<int> values)
        {
            int run = 0, best = 0, last = int.MinValue;
            foreach (int v in values.Distinct().OrderBy(x => x)) { run = last != int.MinValue && v == last + 1 ? run + 1 : 1; if (run > best) best = run; last = v; }
            return best;
        }
        public static bool HasStraight(IEnumerable<int> values, int length)
        {
            if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length)); int run = 0, last = int.MinValue;
            foreach (int v in values.Distinct().OrderBy(x => x)) { run = last != int.MinValue && v == last + 1 ? run + 1 : 1; if (run >= length) return true; last = v; }
            return false;
        }
    }
}
