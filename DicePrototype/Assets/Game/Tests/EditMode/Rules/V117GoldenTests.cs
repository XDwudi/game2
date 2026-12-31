using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 9 R-2, 9.1): the rules against the independent reference of the package G1
    /// (tools/v117_golden.py, written from the rules text without this code; docs/specs/v117/G1_NOTES.md).
    /// GoldenScoresV117.json: 522 submissions with eight-sided dice and traits, compared field by field, and 80 probability
    /// vectors. GoldenFunctionsV117.json: the pure functions (template ranges, ranks of the special dice, growth of a trait)
    /// here, what a session does in DiceCraft.Tests.V117GoldenFunctionTests. The 3,175 older cases stay in V113GoldenTests.
    /// </summary>
    public sealed class V117GoldenTests
    {
        public const string ScoresFile = "GoldenScoresV117.json", FunctionsFile = "GoldenFunctionsV117.json";
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = V117Hand.ReadConfig(); }
        private static Dictionary<string, object>[] Vectors(string kind, int count)
        {
            var root = V113Golden.Obj(V112Json.Parse(File.ReadAllText(V113Golden.DataPath(FunctionsFile)))); Assert.That((string)root["configVersion"], Is.EqualTo("p1.1.7"));
            var list = V113Golden.List(V113Golden.Obj(root["functions"])[kind]).Select(V113Golden.Obj).ToArray(); Assert.That(list.Length, Is.EqualTo(count), kind); return list;
        }
        private static int[] Ints(object list) => V113Golden.List(list).Select(x => (int)(long)x).ToArray();

        [Test] public void V117_TheRulesAgreeWithTheReferenceOnEveryCase()
        {
            // v1.2 (T-214): the file keeps its version; its 66 cases of the changed cards take their numbers from GoldenRescoredV12.json.
            var file = V113Golden.Obj(V112Json.Parse(File.ReadAllText(V113Golden.DataPath(ScoresFile)))); Assert.That((string)file["configVersion"], Is.EqualTo("p1.1.7")); file["configVersion"] = cfg.configVersion; file["cases"] = V12Golden.Overlay(ScoresFile, V113Golden.List(file["cases"]));
            var outcome = V117Reference.Run(file, cfg);
            Assert.That(outcome.differences.Take(20), Is.Empty, outcome.differences.Count + " differences"); Assert.That((outcome.cases, outcome.vectors, outcome.compared), Is.EqualTo((522, 80, 602)));
        }

        [Test] public void V117_TheTemplateRangesAgree()
        {
            foreach (var v in Vectors("templateRange", 6))
            {
                var input = V113Golden.Obj(v["input"]); var expected = V113Golden.Obj(v["expected"]); var kind = cfg.DieKind((string)input["kind"]); string template = (string)input["templateId"];
                Assert.That(template == "random" ? kind.pipRange : template == "low" ? kind.lowRange : kind.highRange, Is.EqualTo(new[] { V113Golden.Int(expected, "minPip"), V113Golden.Int(expected, "maxPip") }), (string)v["id"]);
            }
        }

        /// <summary>2.5-e: the ranks, and the pip and kind each one-pip die of the group takes from them.</summary>
        [Test] public void V117_TheRanksOfTheSpecialDiceAgree()
        {
            foreach (var v in Vectors("specialDice", 6))
            {
                string id = (string)v["id"]; var expected = V113Golden.Obj(v["expected"]); var ranks = ControllerRules.SpecialDiePipRanks(cfg, V113Golden.List(V113Golden.Obj(v["input"])["permanentDice"]).Select(d => (IEnumerable<int>)Ints(d)));
                Assert.That(ranks, Is.EqualTo(Ints(expected["ranks"])), id); int k = 0;
                foreach (var die in V113Golden.List(expected["dice"]).Select(V113Golden.Obj).Where(d => d["pip"] != null))
                {
                    int pip = ranks[System.Math.Min(k++, ranks.Length - 1)]; Assert.That((pip, pip > cfg.maxPipValue ? "d8" : "d6"), Is.EqualTo((V113Golden.Int(die, "pip"), (string)die["kind"])), id + " die " + k);
                }
            }
        }

        /// <summary>3-e, 3-f: each hand is scored on the growth before it; halved growth halves the reading, not the growth.</summary>
        [Test] public void V117_TheGrowthOfATraitAgrees()
        {
            Assert.That(ControllerRules.ModifierHas(cfg, "B35", "GrowthHalf"), Is.True);
            foreach (var v in Vectors("traitGrowth", 4))
            {
                string id = (string)v["id"]; var input = V113Golden.Obj(v["input"]); var steps = V113Golden.List(V113Golden.Obj(v["expected"])["steps"]).Select(V113Golden.Obj).ToArray(); long growth = (long)input["growth"]; var hands = V113Golden.List(input["hands"]).Select(Ints).ToArray(); Assert.That(steps.Length, Is.EqualTo(hands.Length));
                for (int i = 0; i < hands.Length; i++)
                {
                    var a = ScoreCalculator.Evaluate(V117Hand.Snapshot(cfg, string.Join(" ", hands[i].Select(p => "E" + p + "b")), boss: (bool)input["growthHalf"] ? "B35" : null, trait: V117Hand.Trait((string)input["definitionId"], growth)), cfg);
                    foreach (var change in a.afterScorePlan.growthChanges) { Assert.That(change.ownerInstanceId, Is.EqualTo("TRAIT")); growth += change.delta; }
                    Assert.That((a.triggeredSourceIds.Contains("TRAIT"), (long)a.handMultAdd100, growth), Is.EqualTo(((bool)steps[i]["triggered"], (long)steps[i]["handMultAdd100"], (long)steps[i]["growthAfter"])), id + " hand " + (i + 1));
                }
            }
        }
    }
}