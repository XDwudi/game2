using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    // p1.1.2 (W4b): the inputs of GoldenScoresV11.json live on as the carried L11- inputs of GoldenScoresV112.json (ids
    // V111-L11-<card>-<family>), rescored under p1.1.2 by tools/v112_golden.py (an independent reference; evidence/v112/
    // rules/golden-provenance.json). p1.1.1 carried them as the L11- slice of GoldenScoresV111.json. The p1.1.0 file itself
    // is frozen at tools/balance_sim/baseline/GoldenScoresV11.p1.1.0.json and is no longer read here.
    // The old file declared its own card lists; the cases are classified by family instead: the original id is
    // "<card>-<family>" (two_hit, two_miss, three_hit, mimic_hit, ...) and a carried p1.1.1 matrix case has cardId and family.
    public class V11GoldenTests
    {
        private const string Prefix = "L11-";
        // Rule-text classifications: P0 v0.6 Appendix C / section 12 (with v0.8 numerical changes), v0.9 section 4,
        // v1.0 section 6 and RULES_DELTA (p1.1.1) section 4. Kept here so metadata cannot silently reduce coverage.
        // p1.1.1 removed C90.
        private static readonly HashSet<string> AlwaysTriggered = new HashSet<string>(
            "C01,C03,C09,C38,C42,C45,C46,C47,C49,C50,C51,C53,C54,C55,C56,C57,C58,C59,C60,C61,C62,C63,C64,C94,C100,C101,C108,C117,C118,C119,C122,C123,C124,C125,C129,C132,C134,C141".Split(','));
        // The cards that added per die or multiplied the whole score in p1.1.0. Most of the multipliers are additive
        // bonuses in p1.1.1; the lists still name the cards whose stacking needs three copies. C90 left the game.
        private static readonly string[] RequiredPerDieAdditions =
            "C10,C13,C17,C19,C20,C39,C91,C92,C94,C107,C137".Split(',');
        private static readonly string[] RequiredGlobalMultipliers =
            "C02,C06,C08,C09,C11,C14,C18,C28,C30,C31,C32,C33,C40,C42,C46,C47,C49,C51,C53,C54,C56,C57,C58,C60,C61,C63,C71,C74,C75,C77,C81,C82,C83,C86,C87,C88,C89,C100,C101,C102,C103,C104,C105,C106,C129,C130,C132,C134,C138,C139,C141,C144,C147,C148,C149,C150,C151,C152,C153".Split(',');
        // p1.1.1 changed these conditions so that the p1.1.0 input no longer shows what its family name says; the
        // per-card matrix of the new file covers them instead (docs/specs/v111/TEST_CHANGES.md, W4b).
        //   C19, C127, C138: the old two-copy miss now triggers (C19 reads the smallest pip, C127 is no longer limited
        //   to the first hand, C138 costs 2). C91: its condition was replaced, the old inputs never satisfy it.
        private static readonly HashSet<string> MissFromMatrix = new HashSet<string> { "C19", "C127", "C138" };
        // p1.1.3 (RULES_DELTA v113 6.3): C65 no longer needs a full bar and triggers on every valid submission, so its
        // p1.1.0 two-copy miss now triggers both copies (checked as such; TEST_CHANGES).
        private static readonly HashSet<string> NowAlwaysP113 = new HashSet<string> { "C65" };
        // p1.1.3 (RULES_DELTA v113 6.3): C69 needs a red group of three; its p1.1.0 inputs (groups of two) no longer
        // trigger, so its triggering families come from the new p1.1.3 cases tagged "C69:<family>" (TEST_CHANGES).
        private static readonly HashSet<string> RedrawnP113 = new HashSet<string> { "C69" };
        private static V113GoldenCase[] Tagged(string card, string family) => V113Golden.Cases.Where(c => !c.IsFromV112 && c.tags.Contains(card + ":" + family)).ToArray();
        private const string Replaced = "C91";
        private GameConfig config;
        private readonly Dictionary<string, ScoreBreakdown> scored = new Dictionary<string, ScoreBreakdown>(StringComparer.Ordinal);
        [SetUp] public void Setup() { config = V113Golden.ReadConfig(); scored.Clear(); }
        public static IEnumerable Cases()
        {
            foreach (var item in V113Golden.Carried(Prefix)) yield return new TestCaseData(item.id).SetName("GOLD11-" + item.originId);
        }

        [TestCaseSource(nameof(Cases))]
        public void GoldenV11_EveryExpectedFieldMatchesTheIndependentReference(string id)
        {
            var actual = V113Golden.AssertCase(V113Golden.Case(id), config, out SubmissionSnapshot snapshot);
            // The step-by-step explanation must rebuild the same numbers (it throws on any mismatch).
            var trace = ScoreExplanation.Build(snapshot, actual, config);
            Assert.That(trace.dice.Select(d => d.retriggers), Is.EqualTo(actual.pipRetriggers), id + " trace retriggers");
        }

        private static string Card(V113GoldenCase example) => example.v111Source == "matrix" ? example.cardId : example.originId.Substring(0, example.originId.IndexOf('-'));
        private static string Family(V113GoldenCase example) => example.v111Source == "matrix" ? example.family : example.originId.Substring(example.originId.IndexOf('-') + 1);
        private static V113GoldenCase[] Slice() => V113Golden.Carried(Prefix);
        private static V113GoldenCase[] Matrix() => V113Golden.CarriedFrom("matrix");
        private ScoreBreakdown Score(V113GoldenCase example)
        {
            if (!scored.TryGetValue(example.id, out var result)) scored[example.id] = result = ScoreCalculator.Evaluate(V113Golden.Snapshot(example, config), config);
            return result;
        }
        private bool HasCopiesCase(V113GoldenCase example, string card, int copies, bool triggered, string family)
            => Card(example) == card && Family(example) == family && V113Golden.AllInstances(example, card, copies, triggered, false, Score(example));

        // The inputs of the three older files, rather than the L11- slice's own names, anchor the required inventory:
        // every card that is a triggered source (as emitter or as the copied ability) in the L08-, L09- or L10- slice.
        // Resolving a mimic here is only fixture bookkeeping: it never computes any expected score.
        private HashSet<string> HistoricalScoringCards()
        {
            var cards = new HashSet<string>(StringComparer.Ordinal);
            foreach (var example in V113Golden.Carried("L08-").Concat(V113Golden.Carried("L09-")).Concat(V113Golden.Carried("L10-")))
            {
                var snapshot = V113Golden.Snapshot(example, config);
                var triggered = new HashSet<string>(V113Golden.Strings(example.expected["triggeredSourceIds"]), StringComparer.Ordinal);
                foreach (var source in ControllerRules.ResolveSources(snapshot.equippedControllers, snapshot.mimicBindings, snapshot.disabledControllerIds, snapshot.trait))
                {
                    if (!triggered.Contains(source.emitterId)) continue;
                    Assert.That(source.abilityId, Is.Not.Null, example.id + " triggers a source without an ability: " + source.emitterId);
                    cards.Add(source.emitterDefinitionId); cards.Add(source.abilityId);
                }
            }
            // p1.1.5 (T-015): C34 / C35 score per die since p1.1.5; the older inputs that now trigger them do not make them
            // part of the historical inventory (their cases are the p1.1.5 new ones).
            cards.ExceptWith(V113Golden.NewlyScoringP115);
            return cards;
        }

        [Test]
        public void GoldenV11_CoversEveryHistoricalScoringCardWithTwoTriggeringCopies()
        {
            var slice = Slice(); var historical = HistoricalScoringCards();
            Assert.That(V113Golden.Str(V113Golden.Header, "schema"), Is.EqualTo(V113Golden.Schema));
            Assert.That(V113Golden.Str(V113Golden.Header, "configVersion"), Is.EqualTo(V113Golden.ConfigVersion));
            Assert.That(config.configVersion, Is.EqualTo(V113Golden.RulesVersion)); // T-102
            // All 455 p1.1.0 inputs of the p1.1.1 file are carried: none of them uses a modifier retired by p1.1.2.
            Assert.That(slice.Length, Is.GreaterThanOrEqualTo(455));
            Assert.That(slice.Select(c => c.originId).Distinct().Count(), Is.EqualTo(slice.Length), "Golden case IDs must be unique.");
            Assert.That(slice.All(c => c.v111Id == Prefix + c.originId && c.originFile.Contains("GoldenScoresV11.")), Is.True);
            Assert.That(historical.Count, Is.GreaterThanOrEqualTo(120), "The historical scoring inventory must not shrink.");
            var declared = slice.Where(c => Family(c) == "two_hit").Select(Card).ToArray();
            Assert.That(declared.Distinct().Count(), Is.EqualTo(declared.Length));
            // The slice names one more card than the older inputs can still trigger: C91, whose condition was replaced.
            CollectionAssert.AreEquivalent(historical.Concat(new[] { Replaced }), declared, "The historical scoring inventory must not shrink.");
            CollectionAssert.IsSubsetOf(historical.Where(c => c != "C41"), Matrix().Select(c => c.cardId).Distinct().ToArray(), "Every historical scoring card needs its matrix cases.");
            foreach (string card in historical)
            {
                if (RedrawnP113.Contains(card))
                {
                    Assert.That(slice.Any(c => HasCopiesCase(c, card, 2, true, "two_hit")), Is.False, card + " triggers again with its p1.1.0 input; drop the exception.");
                    Assert.That(Tagged(card, "two_hit").Any(c => V113Golden.AllInstances(c, card, 2, true, false, Score(c))), Is.True, card + " needs two real copies that both trigger (a p1.1.3 case).");
                    continue;
                }
                Assert.That(slice.Any(c => HasCopiesCase(c, card, 2, true, "two_hit")), Is.True,
                    card + " needs two distinct real instances that both trigger in the reference and the game.");
            }
            Assert.That(Matrix().Any(c => HasCopiesCase(c, Replaced, 2, true, "two_hit")), Is.True, Replaced + " needs two real copies that both trigger under its new condition.");
            foreach (var example in slice)
            {
                var ids = V113Golden.List(example.input["controllers"]).Select(V113Golden.Obj).Select(c => V113Golden.Str(c, "instanceId")).ToArray();
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Length), example.id + " contains reused instance IDs");
            }
        }

        [Test]
        public void GoldenV11_ConditionalCardsAlsoHaveTwoUntriggeredCopies()
        {
            var slice = Slice(); var conditional = HistoricalScoringCards().Except(AlwaysTriggered).Except(NowAlwaysP113).Except(V113Golden.NowAlwaysP115).Concat(new[] { Replaced }).ToArray();
            Assert.That(conditional, Is.Not.Empty);
            CollectionAssert.AreEquivalent(conditional, slice.Where(c => Family(c) == "two_miss").Select(Card).Where(c => !NowAlwaysP113.Contains(c) && !V113Golden.NowAlwaysP115.Contains(c)).ToArray(),
                "Every conditionally triggered scoring card requires a natural miss.");
            // p1.1.5 (T-015): C06 and C109 trigger on every submission now, so their old two-copy miss triggers both copies.
            foreach (string card in V113Golden.NowAlwaysP115)
                Assert.That(slice.Any(c => HasCopiesCase(c, card, 2, true, "two_miss")), Is.True, card + ": p1.1.5 made it trigger on every submission.");
            foreach (string card in NowAlwaysP113)
                Assert.That(slice.Any(c => HasCopiesCase(c, card, 2, true, "two_miss")), Is.True, card + ": p1.1.3 removed its condition, so the old two-copy miss now triggers both copies.");
            foreach (string card in conditional)
            {
                if (V113Golden.MissFromP115.Contains(card) && !slice.Any(c => HasCopiesCase(c, card, 2, false, "two_miss")))
                {
                    // p1.1.5 (T-015): the old two-copy miss now triggers; the p1.1.5 natural miss stands in for it.
                    Assert.That(V113Golden.TaggedP115(card, "miss").Any(c => !V113Golden.Strings(c.expected["triggeredControllerIds"]).Contains(card)), Is.True, card + " needs a natural p1.1.5 miss.");
                    continue;
                }
                if (MissFromMatrix.Contains(card))
                {
                    Assert.That(slice.Any(c => HasCopiesCase(c, card, 2, false, "two_miss")), Is.False, card + " misses again with two copies; drop the matrix exception.");
                    Assert.That(Matrix().Any(c => HasCopiesCase(c, card, 1, false, "miss")), Is.True, card + " needs a natural condition miss in the matrix, without disabling the instance.");
                    continue;
                }
                Assert.That(slice.Any(c => HasCopiesCase(c, card, 2, false, "two_miss")), Is.True,
                    card + " needs a natural condition miss for both copies, without disabling either instance.");
            }
        }

        // Independent review round 7, F21 (evidence/v115/review/round7-ad76e25c.md; TEST_CHANGES T-015): for the cards whose
        // old two-copy miss triggers under p1.1.5, a one-copy p1.1.5 natural miss stood in for it, so nothing checked any more
        // that a second enabled copy whose condition fails does not trigger either. A card is covered by a golden case with two
        // or more enabled copies none of which triggers, in the reference and in the game (C29: N056; C66: its old two-copy
        // miss). Otherwise its p1.1.5 natural misses are scored again with a second, enabled copy of the card added to the row:
        // neither copy triggers, and the score is the one the independent reference computed for the case with one copy (a
        // copy that does not trigger adds nothing). (Doubling does not suit C29, whose copies each shorten the straight it
        // needs, so two copies of N052's card trigger; its reference case N056 covers it.)
        [Test]
        public void GoldenV11_TwoCopiesOfACardWhoseMissComesFromP115BothMissNaturally()
        {
            Assert.That(V113Golden.MissFromP115, Is.Not.Empty);
            int fromReference = 0, fromDoubling = 0;
            foreach (string card in V113Golden.MissFromP115)
            {
                bool covered = V113Golden.Cases.Any(c =>
                {
                    int copies = V113Golden.List(c.input["controllers"]).Select(V113Golden.Obj).Count(x => V113Golden.Str(x, "definitionId") == card);
                    return copies >= 2 && V113Golden.AllInstances(c, card, copies, false, false, Score(c));
                });
                if (covered) { fromReference++; continue; }
                var misses = V113Golden.TaggedP115(card, "miss").Where(c => V113Golden.AllInstances(c, card, 1, false, false, Score(c))).ToArray();
                Assert.That(misses, Is.Not.Empty, card + " needs a natural p1.1.5 miss with nothing disabled.");
                int doubled = 0;
                foreach (var example in misses)
                {
                    var snapshot = V113Golden.Snapshot(example, config);
                    // A mimic in the row would copy the added card as well.
                    if (snapshot.equippedControllers.Any(c => c.definitionId == "C41")) continue;
                    var first = snapshot.equippedControllers.Single(c => c.definitionId == card);
                    var second = first.Clone();
                    second.instanceId = first.instanceId + "_second"; second.acquiredSerial = snapshot.equippedControllers.Max(c => c.acquiredSerial) + 1;
                    snapshot.equippedControllers = snapshot.equippedControllers.Concat(new[] { second }).ToArray();
                    // Two copies of a unique card are only in a debug run.
                    if (ControllerRules.IsUniqueController(card, config)) snapshot.debug = true;
                    var actual = ScoreCalculator.Evaluate(snapshot, config);
                    Assert.That(actual.triggeredSourceIds, Has.None.EqualTo(first.instanceId).And.None.EqualTo(second.instanceId), example.id + ": neither copy of " + card + " triggers");
                    Assert.That(actual.score, Is.EqualTo(V113Golden.Str(example.expected, "score")), example.id + ": two copies of " + card + " that miss add nothing");
                    doubled++;
                }
                Assert.That(doubled, Is.Positive, card + " needs a natural miss of two enabled copies.");
                fromDoubling++;
            }
            // Round 7 found two cards covered by the reference (C29, C66) and six without (C20, C36, C37, C67, C68, C103).
            Assert.That((fromReference, fromDoubling), Is.EqualTo((2, 6)), "the cards covered each way");
        }

        [Test]
        public void GoldenV11_MultiplierAndPerDieAdditionCardsHaveThreeTriggeringCopies()
        {
            var slice = Slice(); var declared = slice.Where(c => Family(c) == "three_hit").Select(Card).ToArray();
            CollectionAssert.IsSubsetOf(RequiredGlobalMultipliers, declared, "Global multiplier coverage cannot shrink.");
            CollectionAssert.IsSubsetOf(RequiredPerDieAdditions, declared, "Per-die addition coverage cannot shrink.");
            foreach (string card in declared.Distinct())
            {
                if (card == Replaced)
                {
                    // The p1.1.0 input no longer satisfies the new condition of C91; the matrix carries the three-copy case instead.
                    Assert.That(slice.Any(c => HasCopiesCase(c, card, 3, true, "three_hit")), Is.False, card + " triggers again with three copies; drop the exception.");
                    Assert.That(Matrix().Any(c => HasCopiesCase(c, card, 3, true, "three_hit")), Is.True, card + " needs three real copies that all trigger.");
                    continue;
                }
                if (RedrawnP113.Contains(card))
                {
                    Assert.That(slice.Any(c => HasCopiesCase(c, card, 3, true, "three_hit")), Is.False, card + " triggers again with its p1.1.0 input; drop the exception.");
                    Assert.That(Tagged(card, "three_hit").Any(c => V113Golden.AllInstances(c, card, 3, true, false, Score(c))), Is.True, card + " needs three real copies that all trigger (a p1.1.3 case).");
                    continue;
                }
                Assert.That(slice.Any(c => HasCopiesCase(c, card, 3, true, "three_hit")), Is.True, card + " needs three real copies that all trigger.");
            }
        }

        [Test]
        public void GoldenV11_MixesRealCopiesWithMimicsOfTheSameAbility()
        {
            var mixed = Slice().Concat(Matrix()).Where(c => Family(c) == "mimic_hit").ToArray();
            Assert.That(mixed, Is.Not.Empty);
            foreach (string card in HistoricalScoringCards().Concat(new[] { Replaced }))
                Assert.That(mixed.Any(c => Card(c) == card), Is.True, card + " needs a mixed mimic case");
            int checkedCases = 0;
            foreach (var example in mixed)
            {
                // The p1.1.0 input for C91 no longer satisfies its condition; the matrix case of C91 is checked below.
                if (example.v111Id == "L11-" + Replaced + "-mimic_hit") continue;
                // C69's old inputs have red groups of two; its p1.1.3 mimic cases are checked after this loop.
                if (RedrawnP113.Contains(Card(example))) continue;
                checkedCases++;
                string cardId = Card(example);
                var equipped = V113Golden.List(example.input["controllers"]).Select(V113Golden.Obj).ToArray();
                Func<int, string> definition = i => V113Golden.Str(equipped[i], "definitionId"); Func<int, string> instance = i => V113Golden.Str(equipped[i], "instanceId");
                Assert.That(example.input["bindings"], Is.Null, example.id + " must use adjacency");
                var real = equipped.Where(c => V113Golden.Str(c, "definitionId") == cardId).ToArray();
                Assert.That(real, Is.Not.Empty, example.id + " needs a real copy");
                var actual = Score(example);
                var expectedTriggers = new HashSet<string>(V113Golden.Strings(example.expected["triggeredSourceIds"]));
                var actualTriggers = new HashSet<string>(actual.triggeredSourceIds);
                if (cardId == "C41")
                {
                    // A mimic chain resolves to its terminal real card, never to the C41 definition itself.
                    Assert.That(real.Length, Is.GreaterThanOrEqualTo(2), example.id + " needs multiple real mimics");
                    string sharedTarget = null;
                    for (int i = 0; i < equipped.Length; ++i)
                    {
                        if (definition(i) != "C41") continue;
                        int target = i + 1;
                        while (target < equipped.Length && definition(target) == "C41") ++target;
                        Assert.That(target, Is.LessThan(equipped.Length), example.id + " each mimic needs a real terminal target");
                        string targetId = instance(target);
                        if (sharedTarget == null) sharedTarget = targetId;
                        Assert.That(targetId, Is.EqualTo(sharedTarget), example.id + " mimics must share the same real target");
                        foreach (string source in new[] { instance(i), targetId })
                        {
                            Assert.That(expectedTriggers.Contains(source), Is.True, example.id + " reference must trigger " + source);
                            Assert.That(actualTriggers.Contains(source), Is.True, example.id + " game must trigger " + source);
                        }
                    }
                    continue;
                }
                bool hasMatchingMimic = false;
                for (int i = 0; i + 1 < equipped.Length; ++i)
                {
                    if (definition(i) != "C41") continue;
                    int target = i + 1;
                    while (target < equipped.Length && definition(target) == "C41") ++target;
                    if (target == equipped.Length || definition(target) != cardId) continue;
                    foreach (string source in new[] { instance(i), instance(target) })
                    {
                        Assert.That(expectedTriggers.Contains(source), Is.True, example.id + " reference must trigger " + source);
                        Assert.That(actualTriggers.Contains(source), Is.True, example.id + " game must trigger " + source);
                    }
                    hasMatchingMimic = true;
                }
                Assert.That(hasMatchingMimic, Is.True, example.id + " needs a triggered mimic of its named card");
            }
            foreach (string card in RedrawnP113)
            {
                // The p1.1.3 cases: a mimic directly left of a real copy (adjacency), both triggering in the reference and the game.
                var cases = Tagged(card, "mimic_hit"); Assert.That(cases, Is.Not.Empty, card + " needs a p1.1.3 mixed mimic case");
                foreach (var example in cases)
                {
                    Assert.That(example.input["bindings"], Is.Null, example.id + " must use adjacency");
                    var equipped = V113Golden.List(example.input["controllers"]).Select(V113Golden.Obj).ToArray();
                    var expectedTriggers = new HashSet<string>(V113Golden.Strings(example.expected["triggeredSourceIds"])); var actualTriggers = new HashSet<string>(Score(example).triggeredSourceIds);
                    bool pair = false;
                    for (int i = 0; i + 1 < equipped.Length; ++i)
                    {
                        if (V113Golden.Str(equipped[i], "definitionId") != "C41" || V113Golden.Str(equipped[i + 1], "definitionId") != card) continue;
                        foreach (string source in new[] { V113Golden.Str(equipped[i], "instanceId"), V113Golden.Str(equipped[i + 1], "instanceId") })
                        {
                            Assert.That(expectedTriggers.Contains(source), Is.True, example.id + " reference must trigger " + source);
                            Assert.That(actualTriggers.Contains(source), Is.True, example.id + " game must trigger " + source);
                        }
                        pair = true;
                    }
                    Assert.That(pair, Is.True, example.id + " needs a triggered mimic of " + card); checkedCases++;
                }
            }
            // p1.1.3: 242 of p1.1.2, less the two C69 mixed inputs (L11 and matrix) whose red groups of two no longer
            // trigger, plus the p1.1.3 C69 mimic case(s) checked above (TEST_CHANGES).
            Assert.That(checkedCases, Is.GreaterThanOrEqualTo(242 - 2 + RedrawnP113.Sum(card => Tagged(card, "mimic_hit").Length)));
        }
    }
}
