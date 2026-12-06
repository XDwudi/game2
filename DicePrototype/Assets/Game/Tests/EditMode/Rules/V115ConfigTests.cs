using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // V115-D07 (docs/specs/v115/UPDATE_PLAN.md section 11, RULES_DELTA 8): the stage targets live only in the five
    // difficulty curves, and the configuration check rejects every broken curve: wrong tiers or order, a missing or
    // extra stage, a target that is not a positive even canonical integer, a step outside 1.10-2.80, a boss target that a
    // TargetPercent boss would make odd, and a stage whose target falls from one tier to the next.
    public sealed class V115ConfigTests
    {
        private static string DataPath(string name) => Path.Combine(Application.dataPath, "Game", "Data", name);
        private static GameConfig Read() => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(DataPath("P0Config.json"))));

        // The shipped file passes the JSON contract before any edit is tried (the offline rules host also runs only
        // fixtures that have a SetUp).
        [SetUp]
        public void Setup() => GameConfig.ValidateJson(File.ReadAllText(DataPath("P0Config.json")));

        private static void Rejects(Action<GameConfig> edit, string why)
        {
            var c = Read(); edit(c);
            var e = Assert.Throws<InvalidOperationException>(() => c.Validate(), why);
            Assert.That(e.Message, Does.Contain(why));
        }

        [Test]
        public void V115_D07_TheShippedCurvesPassAndEveryStageReadsItsTargetFromTheTier()
        {
            var c = Read(); Assert.DoesNotThrow(() => c.Validate());
            Assert.That(c.difficulties.Select(d => d.id), Is.EqualTo(new[] { "D1", "D2", "D3", "D4", "D5" }));
            foreach (var d in c.difficulties)
                for (int i = 0; i < c.stages.Length; i++)
                {
                    Assert.That(c.StageNormalTarget(d.id, i), Is.EqualTo(d.normalTargets[i]));
                    // RULES_DELTA 8.2: the risk target is the normal one x1.5 wherever the stage has a risk branch.
                    string risk = c.StageRiskTarget(d.id, i);
                    if (c.stages[i].riskEnabled) Assert.That(ExactScoreMath.Parse(risk) * 2 == ExactScoreMath.Parse(d.normalTargets[i]) * 3, d.id + " " + i);
                    else Assert.That(risk, Is.Null);
                }
            // An empty id reads the first tier (old call sites, tests and the tutorial).
            Assert.That(c.StageNormalTarget(null, 0), Is.EqualTo(c.difficulties[0].normalTargets[0]));
            Assert.Throws<ArgumentException>(() => c.StageNormalTarget("D6", 0));
        }

        [Test]
        public void V115_D07_TheCheckRejectsEachBrokenCurve()
        {
            Rejects(c => c.difficulties = c.difficulties.Take(4).ToArray(), "Missing/wrong entry count.");
            Rejects(c => c.difficulties = c.difficulties.Reverse().ToArray(), "Difficulty order.");
            // A short curve: the boss TargetPercent check, which reads every tier, already refuses it.
            Rejects(c => c.difficulties[0].normalTargets = c.difficulties[0].normalTargets.Take(23).ToArray(), "TargetPercent: B11");
            Rejects(c => c.difficulties[0].normalTargets = c.difficulties[0].normalTargets.Concat(new[] { "99000000" }).ToArray(), "TargetPercent: B11");
            Rejects(c => c.difficulties[0].displayName = " ", "Difficulty: D1");
            Rejects(c => c.difficulties[0].shortText = new string('难', 29), "Difficulty: D1");
            Rejects(c => c.difficulties[0].normalTargets[0] = "0", "Difficulty target: D1 stage 1");
            Rejects(c => c.difficulties[0].normalTargets[0] = "0120", "Difficulty target: D1 stage 1");     // not canonical
            Rejects(c => c.difficulties[1].normalTargets[0] = "141", "Difficulty target: D2 stage 1");      // odd
            // Steps: 120 -> 124 is x1.03, 120 -> 340 is x2.83.
            Rejects(c => c.difficulties[0].normalTargets[1] = "124", "Difficulty step: D1 stage 2");
            Rejects(c => c.difficulties[0].normalTargets[1] = "340", "Difficulty step: D1 stage 2");
            // Stage 3 is a boss stage: a 160 % or 250 % boss needs a multiple of 20 there; 404 is even but not that.
            Assert.That(Read().stages[2].stageKind, Is.EqualTo("boss"));
            Rejects(c => c.difficulties[0].normalTargets[2] = "404", "TargetPercent");
            // Two valid curves in swapped tiers: the lower curve now sits above the higher one at stage 1.
            Rejects(c => { var low = c.difficulties[0].normalTargets; c.difficulties[0].normalTargets = c.difficulties[1].normalTargets; c.difficulties[1].normalTargets = low; },
                "Difficulty order at stage 1");
        }

        [Test]
        public void V115_D07_TheStepLimitIsInclusiveAtOnePointOne()
        {
            // The last stage of the top tier (nothing above it, no later step): exactly x1.10 of the stage before passes,
            // 20 less (still a multiple of 20, which the final boss's TargetPercent needs) is below x1.10 and is rejected.
            var c = Read(); var top = c.difficulties[4];
            var before = ExactScoreMath.Parse(top.normalTargets[22]);
            Assert.That((int)(before % 200), Is.EqualTo(0), "fixture: x1.10 of the stage before is then a whole multiple of 20");
            var exact = before * 11 / 10;
            Assert.That(exact >= ExactScoreMath.Parse(c.difficulties[3].normalTargets[23]), "fixture: still above the tier below");
            top.normalTargets[23] = ExactScoreMath.SaveDecimal(exact); Assert.DoesNotThrow(() => c.Validate());
            Rejects(x => x.difficulties[4].normalTargets[23] = ExactScoreMath.SaveDecimal(exact - 20), "Difficulty step: D5 stage 24");
        }
    }
}
