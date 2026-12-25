using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    // p1.1.2 (W4b): the inputs of GoldenScoresV09.json live on as the carried L09- inputs of GoldenScoresV112.json (ids
    // V111-L09-N001...), rescored under p1.1.2 by tools/v112_golden.py (an independent reference; evidence/v112/rules/
    // golden-provenance.json). p1.1.1 carried them as the L09- slice of GoldenScoresV111.json. The p0.9.0 file itself is
    // frozen at tools/balance_sim/baseline/GoldenScoresV09.p0.9.0.json and is no longer read here.
    public class V09GoldenTests
    {
        private const string Prefix = "L09-";
        private GameConfig config;
        [SetUp] public void Setup() { config = V113Golden.ReadConfig(); }
        public static IEnumerable Cases()
        {
            foreach (var item in V113Golden.Carried(Prefix)) yield return new TestCaseData(item.id).SetName("GOLD09-" + item.originId);
        }

        [TestCaseSource(nameof(Cases))]
        public void GoldenV09_EveryExpectedFieldMatchesTheIndependentReference(string id)
        {
            var actual = V113Golden.AssertCase(V113Golden.Case(id), config, out SubmissionSnapshot snapshot);
            // The step-by-step explanation must rebuild the same numbers (it throws on any mismatch).
            var trace = ScoreExplanation.Build(snapshot, actual, config);
            Assert.That(trace.dice.Select(d => d.retriggers), Is.EqualTo(actual.pipRetriggers), id + " trace retriggers");
        }

        /// <summary>How often each ability is present, triggered and not triggered over a set of cases. The reference
        /// and the game must agree on every trigger, otherwise the case does not count.</summary>
        internal static void Tally(IEnumerable<V113GoldenCase> cases, GameConfig cfg, Dictionary<string, int> present, Dictionary<string, int> triggered, Dictionary<string, int> missed, HashSet<string> modifiers = null)
        {
            foreach (var example in cases)
            {
                var snapshot = V113Golden.Snapshot(example, cfg); var actual = ScoreCalculator.Evaluate(snapshot, cfg);
                CollectionAssert.AreEqual(V113Golden.Strings(example.expected["triggeredSourceIds"]), actual.triggeredSourceIds, example.id + " triggeredSourceIds");
                if (modifiers != null && !string.IsNullOrEmpty(snapshot.modifierId)) modifiers.Add(snapshot.modifierId);
                var sources = ControllerRules.ResolveSources(snapshot.equippedControllers, snapshot.mimicBindings, snapshot.disabledControllerIds, snapshot.trait);
                foreach (var source in sources.Where(s => s.abilityId != null))
                {
                    present[source.abilityId] = present.TryGetValue(source.abilityId, out int n) ? n + 1 : 1;
                    var bucket = actual.triggeredSourceIds.Contains(source.emitterId) ? triggered : missed;
                    bucket[source.abilityId] = bucket.TryGetValue(source.abilityId, out int m) ? m + 1 : 1;
                }
            }
        }

        [Test]
        public void GoldenV09_FileCoversEveryScoringNewControllerBothTriggeredAndPresent()
        {
            var slice = V113Golden.Carried(Prefix);
            Assert.That(V113Golden.Str(V113Golden.Header, "schema"), Is.EqualTo(V113Golden.Schema)); Assert.That(V113Golden.Str(V113Golden.Header, "configVersion"), Is.EqualTo(V113Golden.ConfigVersion)); Assert.That(config.configVersion, Is.EqualTo(V113Golden.RulesVersion)); // T-102
            // The 257 p0.9.0 inputs of the p1.1.1 file less the five that hold C78 or C79 (retired in p1.1.3: N124, N231, N232,
            // N234, N236; evidence/v113/rules/golden-provenance.json).
            Assert.That(slice.Length, Is.GreaterThanOrEqualTo(252), "the p0.9.0 inputs carried into p1.1.3"); Assert.That(slice.Select(c => c.originId).Distinct().Count(), Is.EqualTo(slice.Length));
            Assert.That(slice.All(c => c.v111Id == Prefix + c.originId && c.originFile.Contains("GoldenScoresV09")), Is.True);
            var present = new Dictionary<string, int>(); var triggered = new Dictionary<string, int>(); var missed = new Dictionary<string, int>();
            Tally(slice, config, present, triggered, missed);
            // p1.1.1 replaced the condition of C91 (RULES_DELTA v111 4.4): none of the p0.9.0 inputs satisfies the new one,
            // so its triggered case is looked up in the whole file (the carried per-card matrix has it).
            var wholePresent = new Dictionary<string, int>(); var wholeTriggered = new Dictionary<string, int>(); var wholeMissed = new Dictionary<string, int>();
            Tally(V113Golden.Cases.Where(c => c.cardId == "C91"), config, wholePresent, wholeTriggered, wholeMissed);
            Assert.That(triggered.ContainsKey("C91"), Is.False, "C91 now triggers in the p0.9.0 inputs; drop the whole-file exception.");
            // These always count as triggered by rule, so a "miss" case cannot exist for them (C90 left the game in p1.1.1).
            // p1.1.3: C65 no longer needs a full bar (RULES_DELTA v113 6.3) and triggers on every valid submission.
            var always = new HashSet<string> { "C54", "C55", "C56", "C57", "C58", "C59", "C60", "C61", "C62", "C63", "C64", "C65", "C94", "C100", "C101" };
            int checkedCards = 0;
            foreach (var definition in config.controllers.Where(c => int.Parse(c.id.Substring(1)) >= 54 && int.Parse(c.id.Substring(1)) <= 103)) // C104+ are covered by the L10- slice
            {
                if (config.enchantRules.nonSubmitControllerIds.Contains(definition.id))
                {
                    Assert.That(triggered.ContainsKey(definition.id), Is.False, definition.id + " is not a scoring controller and must never trigger.");
                    continue;
                }
                checkedCards++;
                Assert.That(present.TryGetValue(definition.id, out int seen) ? seen : 0, Is.GreaterThanOrEqualTo(2), definition.id + " cases");
                Assert.That((definition.id == "C91" ? wholeTriggered : triggered).ContainsKey(definition.id), Is.True, definition.id + " has no triggered case");
                // p1.1.5 (T-015): a card whose old miss now triggers takes its natural miss from the p1.1.5 cases.
                if (!always.Contains(definition.id) && !V113Golden.NowAlwaysP115.Contains(definition.id) && V113Golden.MissFromP115.Contains(definition.id) && !missed.ContainsKey(definition.id))
                    Assert.That(V113Golden.TaggedP115(definition.id, "miss").Any(c => !V113Golden.Strings(c.expected["triggeredControllerIds"]).Contains(definition.id)), Is.True, definition.id + " has no untriggered p1.1.5 case");
                else if (!always.Contains(definition.id) && !V113Golden.NowAlwaysP115.Contains(definition.id)) Assert.That(missed.ContainsKey(definition.id), Is.True, definition.id + " has no untriggered case");
            }
            Assert.That(checkedCards, Is.EqualTo(42), "scoring controllers C54-C103 (C78 and C79, retired in p1.1.3, did not score)");
        }
    }
}
