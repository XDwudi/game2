using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    // p1.1.2 (W4b): the inputs of GoldenScoresV10.json live on as the carried L10- inputs of GoldenScoresV112.json (ids
    // V111-L10-P001...), rescored under p1.1.2 by tools/v112_golden.py (an independent reference; evidence/v112/rules/
    // golden-provenance.json). 29 of the 445 p1.1.1 inputs used a modifier retired by p1.1.2 and are left out (RULES_DELTA
    // v112 3.5). The p1.0.0 file itself is frozen at tools/balance_sim/baseline/GoldenScoresV10.p1.0.0.json.
    public class V10GoldenTests
    {
        private const string Prefix = "L10-";
        private GameConfig config;
        [SetUp] public void Setup() { config = V113Golden.ReadConfig(); }
        public static IEnumerable Cases()
        {
            foreach (var item in V113Golden.Carried(Prefix)) yield return new TestCaseData(item.id).SetName("GOLD10-" + item.originId);
        }

        // Spec 5.2 step 4: a controller disabled for the stage plans no post-score state change at all. The colour
        // rotation (C45) and the random-factor redraw (C53) are not golden fields, so they are pinned here.
        [Test]
        public void V10_DisabledControllersPlanNoGrowthNoColourRotationAndNoRandomRedraw()
        {
            var template = V113Golden.Snapshot(V113Golden.Case("V112-V111-L10-P001"), config);
            ControllerInstance Card(string instanceId, string definitionId, int serial) => new ControllerInstance
            {
                instanceId = instanceId, definitionId = definitionId, enchantmentId = "none", acquiredSerial = serial,
                state = new ControllerDynamicState { activeColor = definitionId == "C45" ? "red" : null }
            };
            SubmissionSnapshot With(string[] disabled)
            {
                var s = template.Clone();
                s.equippedControllers = new[] { Card("a45", "C45", 1), Card("a53", "C53", 2), Card("a55", "C55", 3) };
                s.disabledControllerIds = disabled;
                s.resolvedRandomChoices = disabled.Contains("a53") ? Array.Empty<RandomMultiplierChoice>() : new[] { new RandomMultiplierChoice { ownerInstanceId = "a53", units2 = 2 } };
                return s;
            }
            var live = ScoreCalculator.Evaluate(With(Array.Empty<string>()), config).afterScorePlan;
            CollectionAssert.AreEqual(new[] { "a45" }, live.nextColorOwnerIds); CollectionAssert.AreEqual(new[] { "a53" }, live.randomFactorOwnerIds);
            CollectionAssert.AreEqual(new[] { "a55" }, live.growthChanges.Select(g => g.ownerInstanceId));
            var result = ScoreCalculator.Evaluate(With(new[] { "a45", "a53", "a55" }), config); var plan = result.afterScorePlan;
            Assert.That(plan.nextColorOwnerIds, Is.Empty); Assert.That(plan.randomFactorOwnerIds, Is.Empty); Assert.That(plan.growthChanges, Is.Empty);
            Assert.That(result.triggeredSourceIds, Is.Empty);
            var partly = ScoreCalculator.Evaluate(With(new[] { "a45" }), config).afterScorePlan;
            Assert.That(partly.nextColorOwnerIds, Is.Empty); CollectionAssert.AreEqual(new[] { "a53" }, partly.randomFactorOwnerIds);
        }

        [TestCaseSource(nameof(Cases))]
        public void GoldenV10_EveryExpectedFieldMatchesTheIndependentReference(string id)
        {
            var actual = V113Golden.AssertCase(V113Golden.Case(id), config, out SubmissionSnapshot snapshot);
            // The step-by-step explanation must rebuild the same numbers (it throws on any mismatch).
            var trace = ScoreExplanation.Build(snapshot, actual, config);
            Assert.That(trace.dice.Select(d => d.retriggers), Is.EqualTo(actual.pipRetriggers), id + " trace retriggers");
        }

        [Test]
        public void GoldenV10_FileCoversEveryNewScoringControllerAndEveryScoringModifierEffect()
        {
            var slice = V113Golden.Carried(Prefix);
            Assert.That(V113Golden.Str(V113Golden.Header, "schema"), Is.EqualTo(V113Golden.Schema)); Assert.That(V113Golden.Str(V113Golden.Header, "configVersion"), Is.EqualTo(V113Golden.ConfigVersion)); Assert.That(config.configVersion, Is.EqualTo(V113Golden.RulesVersion)); // T-102
            Assert.That(slice.Length, Is.GreaterThanOrEqualTo(413), "the p1.0.0 inputs carried into p1.1.3 (445 in p1.1.1 less 29 with a retired modifier, less P180, P190 and P203 that hold C78 or C79)"); Assert.That(slice.Select(c => c.originId).Distinct().Count(), Is.EqualTo(slice.Length));
            Assert.That(slice.All(c => c.v111Id == Prefix + c.originId && c.originFile.Contains("GoldenScoresV10")), Is.True);
            var present = new Dictionary<string, int>(); var triggered = new Dictionary<string, int>(); var missed = new Dictionary<string, int>(); var modifiers = new HashSet<string>();
            V09GoldenTests.Tally(slice, config, present, triggered, missed, modifiers);
            // C155 and C156 are new in p1.1.1 (the carried matrix has them), C157 and C158 in p1.1.3 (the new cases have
            // them), so no p1.0.0 input can hold them: they are counted over those cases.
            var newPresent = new Dictionary<string, int>(); var newTriggered = new Dictionary<string, int>(); var newMissed = new Dictionary<string, int>();
            V09GoldenTests.Tally(V113Golden.Cases.Where(c => c.cardId == "C155" || c.cardId == "C156"
                || !c.IsFromV112 && V113Golden.List(c.input["controllers"]).Select(V113Golden.Obj).Any(x => V113Golden.Str(x, "definitionId") == "C157" || V113Golden.Str(x, "definitionId") == "C158")),
                config, newPresent, newTriggered, newMissed);
            // These always count as triggered by rule, so a "miss" case cannot exist for them.
            // p1.1.3: C157 and C158 trigger on every valid submission (RULES_DELTA v113 6.1).
            var always = new HashSet<string> { "C108", "C117", "C118", "C119", "C122", "C123", "C124", "C125", "C129", "C132", "C134", "C141", "C157", "C158" };
            int checkedCards = 0;
            foreach (var definition in config.controllers.Where(c => int.Parse(c.id.Substring(1)) >= 104))
            {
                bool added = int.Parse(definition.id.Substring(1)) >= 154;
                if (config.enchantRules.nonSubmitControllerIds.Contains(definition.id))
                {
                    Assert.That(triggered.ContainsKey(definition.id) || newTriggered.ContainsKey(definition.id), Is.False, definition.id + " is not a scoring controller and must never trigger.");
                    continue;
                }
                checkedCards++;
                if (int.Parse(definition.id.Substring(1)) >= 159)
                {
                    // p1.1.5 (T-015): C159-C161 exist only in the p1.1.5 new cases: at least two that hold the card, one that triggers it.
                    var held = V113Golden.Cases.Where(c => !c.IsFromV114 && V113Golden.List(c.input["controllers"]).Select(V113Golden.Obj).Any(x => V113Golden.Str(x, "definitionId") == definition.id)).ToArray();
                    Assert.That(held.Length, Is.GreaterThanOrEqualTo(2), definition.id + " cases");
                    Assert.That(held.Any(c => V113Golden.Strings(c.expected["triggeredControllerIds"]).Contains(definition.id)), Is.True, definition.id + " has no triggered case");
                }
                else
                {
                    Assert.That((added ? newPresent : present).TryGetValue(definition.id, out int seen) ? seen : 0, Is.GreaterThanOrEqualTo(2), definition.id + " cases");
                    Assert.That((added ? newTriggered : triggered).ContainsKey(definition.id), Is.True, definition.id + " has no triggered case");
                }
                // p1.1.5 (T-015): a card whose old miss now triggers takes its natural miss from the p1.1.5 cases.
                if (!always.Contains(definition.id) && !V113Golden.NowAlwaysP115.Contains(definition.id) && V113Golden.MissFromP115.Contains(definition.id) && !(added ? newMissed : missed).ContainsKey(definition.id))
                    Assert.That(V113Golden.TaggedP115(definition.id, "miss").Any(c => !V113Golden.Strings(c.expected["triggeredControllerIds"]).Contains(definition.id)), Is.True, definition.id + " has no untriggered p1.1.5 case");
                else if (!always.Contains(definition.id) && !V113Golden.NowAlwaysP115.Contains(definition.id) && !(added && definition.id == "C160") && !(added && definition.id == "C161"))
                {
                    // p1.1.5: C159-C161 exist only in the p1.1.5 cases (C160 and C161 trigger on every submission).
                    bool p115Card = int.Parse(definition.id.Substring(1)) >= 159;
                    Assert.That(p115Card ? V113Golden.TaggedP115(definition.id, "miss").Any(c => !V113Golden.Strings(c.expected["triggeredControllerIds"]).Contains(definition.id))
                        : (added ? newMissed : missed).ContainsKey(definition.id), Is.True, definition.id + " has no untriggered case");
                }
            }
            Assert.That(checkedCards, Is.EqualTo(42), "scoring controllers C104-C161 (p1.1.3 adds C157 and C158, p1.1.5 C159-C161)");
            // B40 is new in p1.1.2, so no p1.0.0 input can hold it: it is looked up in the whole file. Every other
            // modifier of p1.1.2 kept the id of a p1.1.1 modifier (RULES_DELTA v112 3) and appears in these inputs.
            var addedInP112 = new HashSet<string> { "B40" };
            var whole = new HashSet<string>(V113Golden.Cases.Select(c => V113Golden.Str(c.input, "modifierId")));
            foreach (var modifier in config.bossModifiers)
            {
                if (addedInP112.Contains(modifier.id))
                {
                    Assert.That(modifiers.Contains(modifier.id), Is.False, modifier.id + " now appears in the p1.0.0 inputs; drop the whole-file exception.");
                    Assert.That(whole.Contains(modifier.id), Is.True, modifier.id + " never appears in a golden case");
                }
                else Assert.That(modifiers.Contains(modifier.id), Is.True, modifier.id + " never appears in a golden case");
            }
        }
    }
}
