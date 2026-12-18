using System;
using System.IO;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // p1.1.6 work package M3 (docs/specs/v116/RULES_DELTA.md 10, 11): the rules-layer side of endless mode - the one entry
    // through which the stages of a run are read (StageTable) and the targets of an endless group. The session uses them
    // (Session/V116EndlessSessionTests); the golden vectors ET-01..ET-100 are compared in V113GoldenTests.
    public sealed class V116EndlessRulesTests
    {
        private static GameConfig Read() => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game", "Data", "P0Config.json"))));
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = Read(); cfg.Validate(); }

        private static string Exact(BigInteger value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>M3: every main-line stage read through the entry is the configured row: id, kind, rewards, pressure
        /// challenge, targets at every difficulty, its cycle; only stage 24 is the last one of the main line.</summary>
        [Test]
        public void V116_Endless_TheEntryReadsTheMainLineAsConfigured()
        {
            Assert.That(StageTable.MainStageCount(cfg), Is.EqualTo(24)); Assert.That(StageTable.MainCycleCount(cfg), Is.EqualTo(8)); Assert.That(StageTable.FinalMainIndex(cfg), Is.EqualTo(23));
            for (int i = 0; i < cfg.stages.Length; i++)
            {
                var slot = StageTable.At(cfg, i); var def = cfg.stages[i];
                Assert.That((slot.index, slot.stageId, slot.stageKind, slot.riskEnabled, slot.normalReward, slot.riskReward), Is.EqualTo((i, def.stageId, def.stageKind, def.riskEnabled, def.normalReward, def.riskReward)), "stage " + (i + 1));
                Assert.That(ReferenceEquals(slot.definition, def), Is.True); Assert.That(slot.cycle, Is.EqualTo(i / 3 + 1)); Assert.That(slot.configCycle, Is.EqualTo(i / 3 + 1)); Assert.That(slot.mainFinal, Is.EqualTo(i == 23));
                foreach (var d in cfg.difficulties)
                {
                    Assert.That(StageTable.NormalTarget(cfg, d.id, i), Is.EqualTo(cfg.StageNormalTarget(d.id, i)));
                    Assert.That(StageTable.RiskTarget(cfg, d.id, i), Is.EqualTo(cfg.StageRiskTarget(d.id, i)));
                }
            }
            Assert.That(StageTable.ConfigCycle(cfg, 9), Is.EqualTo(8), "10.2-f: past the main line a per-cycle setting reads cycle 8");
            Assert.Throws<ArgumentOutOfRangeException>(() => StageTable.At(cfg, -1));
        }

        /// <summary>10.2-d: two significant digits from the exact value (the third digit and all after it decide, exactly half
        /// goes up), never below 100, so always a multiple of 10.</summary>
        [Test]
        public void V116_Endless_TargetsKeepTwoSignificantDigitsHalfUpAndAtLeast100()
        {
            Func<long, long, string> round = (n, d) => Exact(StageTable.RoundTwoSignificant(n, d));
            Assert.That(round(125, 1), Is.EqualTo("130"), "exactly half goes up");
            Assert.That(round(124999, 1000), Is.EqualTo("120"), "124.999 goes down");
            Assert.That(round(1249999, 1000), Is.EqualTo("1200"), "1,249.999 goes down");
            Assert.That(round(1250, 1), Is.EqualTo("1300"));
            Assert.That(round(12500001, 10000), Is.EqualTo("1300"), "a fraction above half goes up");
            Assert.That(round(995, 1), Is.EqualTo("1000")); Assert.That(round(994, 1), Is.EqualTo("990")); Assert.That(round(9950, 1), Is.EqualTo("10000"));
            Assert.That(round(99, 1), Is.EqualTo("100")); Assert.That(round(0, 1), Is.EqualTo("100")); Assert.That(round(1, 3), Is.EqualTo("100"));
            Assert.That(round(384000000, 10), Is.EqualTo("38000000")); Assert.That(round(1000000, 1), Is.EqualTo("1000000"));
            Assert.That(Exact(StageTable.RoundTwoSignificant(BigInteger.Parse("35000000000000000000001"), 2)), Is.EqualTo("18000000000000000000000"));
        }

        /// <summary>10.2-e (the worked example, B(0) = 116,000,000, the p1.1.5 stage 24 of D3), with the calibrated g = 4, q = 1
        /// (W6, 2026-12-18; TEST_CHANGES E-05): groups 1 to 3 are 190M / 350M / 460M, 740M / 1.4G / 1.9G and 3G / 5.6G / 7.4G;
        /// the pressure challenge is the pressure target x 1.5.</summary>
        [Test]
        public void V116_Endless_TheWorkedExampleOf10_2e()
        {
            var expected = new[] { new[] { "190000000", "350000000", "460000000" }, new[] { "740000000", "1400000000", "1900000000" }, new[] { "3000000000", "5600000000", "7400000000" } };
            for (int c = 1; c <= 3; c++)
            {
                var t = StageTable.EndlessTargets(cfg, new BigInteger(116000000), c);
                Assert.That(new[] { t.normalTarget, t.pressureTarget, t.bossTarget }, Is.EqualTo(expected[c - 1]), "group " + c);
                Assert.That(t.pressureChallengeTarget, Is.EqualTo(Exact(BigInteger.Parse(t.pressureTarget) * 3 / 2))); Assert.That(t.baseTarget, Is.EqualTo("116000000")); Assert.That(t.group, Is.EqualTo(c));
            }
        }

        /// <summary>10.2-b to 10.2-d, E03: for every difficulty and the first 25 groups, B(0) is the difficulty's stage-24 target;
        /// each target equals the exact B(c) share rounded by the rule (worked out here by long division in decimal text, not by
        /// the function under test); all are multiples of 10 and at least 100; the pressure challenge is a whole x 1.5.</summary>
        [Test]
        public void V116_Endless_EveryTierFollowsTheFormulaExactly()
        {
            foreach (var d in cfg.difficulties)
                for (int c = 1; c <= 25; c++)
                {
                    var t = StageTable.EndlessTargets(cfg, d.id, c); string why = d.id + " group " + c;
                    Assert.That(t.baseTarget, Is.EqualTo(d.normalTargets[23]), why);
                    // B(c) = B0 x 200^c x 110^(c(c-1)/2) / 100^(c + c(c-1)/2), the ratios in hundredths.
                    BigInteger num = BigInteger.Parse(t.baseTarget), den = 1;
                    for (int k = 1; k <= c; k++) { num *= cfg.endless.growth100; den *= 100; for (int j = 1; j < k; j++) { num *= cfg.endless.growthStep100; den *= 100; } }
                    Assert.That(t.bossTarget, Is.EqualTo(LongHand(num, den)), why + " boss");
                    Assert.That(t.normalTarget, Is.EqualTo(LongHand(num * cfg.endless.normalRatio100, den * 100)), why + " normal");
                    Assert.That(t.pressureTarget, Is.EqualTo(LongHand(num * cfg.endless.pressureRatio100, den * 100)), why + " pressure");
                    foreach (string target in new[] { t.normalTarget, t.pressureTarget, t.bossTarget }) Assert.That(BigInteger.Parse(target) % 10 == 0 && BigInteger.Parse(target) >= 100, Is.True, why);
                    Assert.That(BigInteger.Parse(t.pressureTarget) * 3 % 2, Is.EqualTo(BigInteger.Zero), why); Assert.That(t.pressureChallengeTarget, Is.EqualTo(Exact(BigInteger.Parse(t.pressureTarget) * 3 / 2)), why);
                    Assert.That(BigInteger.Parse(t.normalTarget) <= BigInteger.Parse(t.pressureTarget) && BigInteger.Parse(t.pressureTarget) <= BigInteger.Parse(t.bossTarget), Is.True, why);
                }
            Assert.Throws<ArgumentOutOfRangeException>(() => StageTable.EndlessTargets(cfg, "D1", 0));
        }

        /// <summary>Two significant digits by schoolbook rounding of the decimal expansion: the first two digits of the integer
        /// part are kept and the third decides (5 to 9 up, whatever follows; 0 to 4 down, whatever follows). For a value of
        /// at least 100 that is exactly the half-up rule of 10.2-d.</summary>
        private static string LongHand(BigInteger num, BigInteger den)
        {
            string whole = Exact(BigInteger.Divide(num, den)); if (whole.Length < 3) return "100";
            int head = int.Parse(whole.Substring(0, 2)); if (whole[2] >= '5') head++;
            return Exact(BigInteger.Max(100, head * BigInteger.Pow(10, whole.Length - 2)));
        }
    }
}
