using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    public sealed class ScoreExplanationTests
    {
        private GameConfig config;
        private static string DataPath(string name) => Path.Combine(Application.dataPath, "Game/Data", name);
        [SetUp]
        public void Setup()
        {
            string json = File.ReadAllText(DataPath("P0Config.json"));
            GameConfig.ValidateJson(json); config = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json)); config.Validate();
        }
        public static IEnumerable GoldenTraces()
        {
            // p1.1.2 (W4b): the same 160 inputs, rescored under p1.1.2 by the independent reference (ids V111-L08-G001...);
            // the test names keep the ids of the first file (TRACE-G001...).
            foreach (var golden in V113Golden.Carried("L08-"))
                yield return new TestCaseData(golden.id).SetName("TRACE-" + golden.originId);
        }

        [TestCaseSource(nameof(GoldenTraces))]
        public void Trace_All160GoldenOutputsAndEveryArithmeticLinkRemainExact(string id)
        {
            string originalConfig = JsonUtility.ToJson(config);
            AssertTrace(V113Golden.Case(id));
            Assert.That(JsonUtility.ToJson(config), Is.EqualTo(originalConfig));
        }

        // p1.1.2 (W4b): the same chain of checks on every other input of the p1.1.2 file (the 94 new p1.1.2 cases and
        // the carried L09-L11 inputs, p1.1.1 new cases and per-card matrix), so that the new boss effects are explained too.
        // 2219 - 160 = 2059 cases (docs/specs/v112/TEST_CHANGES.md; 2215 - 160 = 2055 at W4b, +4 with the B37 second version).
        [Test]
        public void Trace_EveryOtherP112GoldenInputAlsoRebuildsStepByStep()
        {
            var others = V113Golden.Cases.Where(c => !(c.IsCarried && c.v111Id.StartsWith("L08-", StringComparison.Ordinal))).ToArray();
            Assert.That(others.Length, Is.GreaterThanOrEqualTo(2059));
            var failures = new System.Collections.Generic.List<string>();
            foreach (var golden in others)
            {
                try { AssertTrace(golden); }
                catch (Exception ex) { failures.Add(golden.id + ": " + ex.Message.Split('\n')[0].Trim()); }
            }
            Assert.That(failures, Is.Empty, failures.Count + " inputs, first: " + string.Join(" | ", failures.Take(10)));
        }

        private void AssertTrace(V113GoldenCase golden)
        {
            var snapshot = V113Golden.Snapshot(golden, config);
            string original = JsonUtility.ToJson(snapshot);
            var breakdown = ScoreCalculator.Evaluate(snapshot, config);
            string frozen = JsonUtility.ToJson(breakdown);
            var trace = ScoreExplanation.Build(snapshot, breakdown, config);
            Assert.That(V113Golden.Differences(golden, breakdown, config), Is.Empty, golden.id + " differs from the independent reference");
            var contributions = V113Golden.List(golden.expected["pipContributions"]);
            Assert.That(trace.dice.Length, Is.EqualTo(snapshot.dice.Length));
            for (int i = 0; i < trace.dice.Length; i++)
            {
                Assert.That(trace.dice[i].dieId, Is.EqualTo(snapshot.dice[i].dieId));
                Assert.That(trace.dice[i].contribution, Is.EqualTo((long)contributions[i]));
                Assert.That(trace.dice[i].retriggers, Is.EqualTo(breakdown.pipRetriggers[i]));
                string value = breakdown.effectivePips[i].ToString();
                foreach (var step in trace.dice[i].steps) value = AssertStep(step, value);
                // The chain of a die ends at its total: the contribution, plus one "+ contribution x count" step per
                // retrigger source (v0.9). Without retriggers the total is the contribution itself.
                Assert.That(value, Is.EqualTo(trace.dice[i].total));
                Assert.That(trace.dice[i].total, Is.EqualTo((trace.dice[i].contribution * (1 + trace.dice[i].retriggers)).ToString()));
            }
            string running = breakdown.pipSum;
            foreach (var step in trace.global) running = AssertStep(step, running);
            Assert.That(running, Is.EqualTo(V113Golden.Str(golden.expected, "score")));
            CollectionAssert.AreEqual(breakdown.triggeredMultiplierIds, trace.global.Where(s => s.kind == "controller").Select(s => s.sourceId));
            Assert.That(trace.global.Count(s => s.operation == "floor"), Is.EqualTo(1));
            Assert.That(trace.global.Last().kind, Is.EqualTo("floor"));
            Assert.That(JsonUtility.ToJson(snapshot), Is.EqualTo(original));
            Assert.That(JsonUtility.ToJson(breakdown), Is.EqualTo(frozen));
        }

        [Test]
        public void Trace_StackedContributionsAddBeforeGlassAndGoldMovesToTheAdditiveLine()
        {
            // p1.1.1 rewrite of Trace_StackedContributionsAddBeforeGlassThenGold (docs/specs/v111/TEST_CHANGES.md):
            // C10 +15, C13 +8 and C17 +9 add to the pip, glass x3; C19 and the gold face are additive bonuses now.
            var snapshot = Snapshot(new[] { 1 }, new[] { "blue" }, 5, "C10", "C13", "C17", "C19");
            snapshot.dice[0].permanentSixFaceSum = 6;
            snapshot.dice[0].isGlass = true; snapshot.dice[0].isGold = true;
            var breakdown = ScoreCalculator.Evaluate(snapshot, config);
            var trace = ScoreExplanation.Build(snapshot, breakdown, config); var die = trace.dice.Single();
            // v1.2 (RULES_DELTA 3.2; T-212): C19 scores the smallest die once more, after the chain of the die: 99 + 99.
            CollectionAssert.AreEqual(new[] { "C10", "C13", "C17", null, "C19" }, die.steps.Select(s => s.sourceId));
            CollectionAssert.AreEqual(new[] { "contribution", "contribution", "contribution", "glass", "retrigger" }, die.steps.Select(s => s.kind));
            CollectionAssert.AreEqual(new string[] { "1", "16", "24", "33", "99" }, die.steps.Select(s => s.before));
            CollectionAssert.AreEqual(new string[] { "15", "8", "9", "3", "99" }, die.steps.Select(s => s.operand));
            CollectionAssert.AreEqual(new string[] { "16", "24", "33", "99", "198" }, die.steps.Select(s => s.after));
            Assert.That(die.contribution, Is.EqualTo(99));
            // RULES_DELTA 2.1: H = scatter 1 + blue 1; A = gold 0.5 + C19 2.5. 198 x 2 x 4 = 1584.
            Assert.That(trace.global.Single(s => s.kind == "hand").operand, Is.EqualTo("2"));
            CollectionAssert.AreEqual(new[] { "gold:50", "controller:250" }, trace.global.Single(s => s.kind == "additive").entries.Select(e => e.kind + ":" + e.amount100));
            Assert.That(breakdown.score, Is.EqualTo("1584"));
        }

        [Test]
        public void Trace_C12EffectivePipsSuppressOldOddAndOnePointAdditions()
        {
            var snapshot = Snapshot(new[] { 1 }, new[] { "red" }, 5, "C10", "C12", "C13", "C17");
            var breakdown = ScoreCalculator.Evaluate(snapshot, config);
            var die = ScoreExplanation.Build(snapshot, breakdown, config).dice.Single();
            Assert.That(breakdown.effectivePips[0], Is.EqualTo(2));
            CollectionAssert.AreEqual(new[] { "C17" }, die.steps.Select(s => s.sourceId));
            Assert.That(die.steps[0].before, Is.EqualTo("2"));
            Assert.That(die.steps[0].after, Is.EqualTo("11")); // p1.1.1: C17 adds 9
        }

        [Test]
        public void Trace_GlobalFractionsSurviveEveryControllerAndC20AddsBeforeMultipliers()
        {
            var snapshot = Snapshot(new[] { 1, 1, 3, 6 }, new[] { "red", "red", "blue", "blue" }, 4, "C09", "C18", "C20");
            snapshot.handLevels = new[] { new HandLevel { handId = "pair", level = 1 } };
            // Level 1 red keeps the hand step fractional after C18 adds both colour terms (RULES_DELTA 2.2, 4.3).
            snapshot.colorLevels = new[] { new HandLevel { handId = "all_red", level = 1 } };
            var breakdown = ScoreCalculator.Evaluate(snapshot, config);
            var trace = ScoreExplanation.Build(snapshot, breakdown, config);
            var steps = trace.global;
            // C20 adds 30 and retriggers the last die: B = 1 + 1 + 3 + (6 + 30) x 2 = 77 (section 4.5).
            // H = level 1 pair 3.5 + blue 1 + level 1 red 3 = 7.5. Red group x1, C18 additive x6, C09 x2.5.
            // 77 x 7.5 = 1155/2; x6 = 3465; x2.5 = 17325/2; floor = 8662.
            CollectionAssert.AreEqual(new[] { "unused_rolls", "hand", "red_group", "additive", "controller", "floor" }, steps.Select(s => s.kind));
            CollectionAssert.AreEqual(new string[] { "77", "77", "1155/2", "1155/2", "3465", "17325/2" }, steps.Select(s => s.before));
            CollectionAssert.AreEqual(new string[] { "77", "1155/2", "1155/2", "3465", "17325/2", "8662" }, steps.Select(s => s.after));
            Assert.That(steps[4].sourceId, Is.EqualTo("C09"));
            CollectionAssert.AreEqual(new[] { "C18" }, steps[3].entries.Select(e => e.abilityId));
            CollectionAssert.AreEqual(new[] { "contribution", "retrigger" }, trace.dice.Last().steps.Select(s => s.kind));
            CollectionAssert.AreEqual(new[] { "C20", "C20" }, trace.dice.Last().steps.Select(s => s.sourceId));
            Assert.That(breakdown.score, Is.EqualTo("8662"));
            decimal prematurelyRounded = decimal.Floor(decimal.Floor(77m * 7.5m) * 6m) * 2.5m;
            Assert.That(prematurelyRounded, Is.EqualTo(8655));
            Assert.That(steps.Last().after, Is.Not.EqualTo(prematurelyRounded.ToString()), "The explanation must not introduce intermediate floors.");
        }

        [TestCase("contribution")]
        [TestCase("total")]
        public void Trace_RejectsInconsistentFrozenBreakdown(string field)
        {
            var snapshot = Snapshot(new[] { 2 }, new[] { "blue" }, 5);
            var breakdown = ScoreCalculator.Evaluate(snapshot, config);
            if (field == "contribution") breakdown.pipContributions[0]++;
            else breakdown.score = ExactScoreMath.Add(breakdown.score, "1");
            Assert.Throws<ArgumentException>(() => ScoreExplanation.Build(snapshot, breakdown, config));
        }

        private SubmissionSnapshot Snapshot(int[] pips, string[] colors, int capacity, params string[] controllers)
        {
            return new SubmissionSnapshot
            {
                runId = "trace",
                stageId = "STAGE_01",
                handId = "H001",
                configVersion = config.configVersion,
                capacity = capacity,
                equippedControllerIds = controllers,
                dice = pips.Select((p, i) => new SubmissionDie { dieId = "D" + (i + 1).ToString("D3"), faceId = "F01", currentPip = p, currentColor = colors[i], permanentSixFaceSum = 21, lifetime = "permanent" }).ToArray()
            };
        }
        private static string AssertStep(ScoreStep step, string previous)
        {
            Assert.That(step.before, Is.EqualTo(previous), step.kind + " links to previous exact value.");
            var value = ExactFraction.Parse(previous); var operand = ExactFraction.Parse(step.operand);
            string expected = step.operation == "+" ? (value + operand).ToString() : step.operation == "×" ? (value * operand).ToString() : ExactScoreMath.SaveDecimal(value.Numerator / value.Denominator);
            Assert.That(step.after, Is.EqualTo(expected), step.kind); return step.after;
        }
    }
}
