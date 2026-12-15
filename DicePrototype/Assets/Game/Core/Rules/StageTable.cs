using System;
using System.Globalization;
using System.Numerics;

namespace DiceCraft.Core
{
    /// <summary>
    /// v1.1.6 (docs/specs/v116/briefs/M3_ENDLESS.md, DEV_PLAN 6.4): one stage of a run as the rules read it. The session,
    /// its validation and its debug workspace ask <see cref="StageTable"/> for this instead of reading the configured stage
    /// rows by index: which stage it is, its kind, rewards and pressure challenge, the cycle it belongs to, whether it is the
    /// last stage of the main line.
    /// </summary>
    public sealed class StageSlot
    {
        /// <summary>0-based place of the stage in the run (StageState.stageIndex).</summary>
        public int index;
        public string stageId, stageKind;
        public bool riskEnabled;
        public int normalReward, riskReward;
        /// <summary>The 1-based cycle (three stages) of the run the stage belongs to.</summary>
        public int cycle;
        /// <summary>The cycle whose values a per-cycle setting of the configuration takes for this stage (1..main cycles).</summary>
        public int configCycle;
        /// <summary>The last stage of the main line (stage 24): the run is won when it is cleared.</summary>
        public bool mainFinal;
        /// <summary>The configured stage row the stage reads its kind, rewards and pressure challenge from.</summary>
        public StageDefinition definition;
        public bool IsBoss => stageKind == "boss";
    }

    /// <summary>
    /// v1.1.6 (M3): the one entry through which the rules core and the session read the stages of a run. The main line is
    /// the configured `stages` table (24 rows, eight cycles of three); a stage's targets come from its difficulty.
    /// </summary>
    public static class StageTable
    {
        /// <summary>The stages of the main line (the configured table).</summary>
        public static int MainStageCount(GameConfig cfg) => cfg.stages.Length;
        /// <summary>The three-stage cycles of the main line.</summary>
        public static int MainCycleCount(GameConfig cfg) => cfg.stages.Length / 3;
        /// <summary>The place of the last stage of the main line (stage 24).</summary>
        public static int FinalMainIndex(GameConfig cfg) => cfg.stages.Length - 1;
        public static bool IsMain(GameConfig cfg, int index) => index >= 0 && index < cfg.stages.Length;
        /// <summary>The 1-based cycle of the stage at a place (three stages a cycle).</summary>
        public static int CycleOf(int index) => index / 3 + 1;
        /// <summary>The cycle whose values a per-cycle setting takes in a cycle of the run: the cycle itself, at most the main line's last.</summary>
        public static int ConfigCycle(GameConfig cfg, int cycle) => Math.Min(cycle, MainCycleCount(cfg));

        /// <summary>The stage at a place of the run.</summary>
        public static StageSlot At(GameConfig cfg, int index)
        {
            if (!IsMain(cfg, index)) throw new ArgumentOutOfRangeException(nameof(index), "No stage " + (index + 1) + ".");
            var def = cfg.stages[index]; int cycle = CycleOf(index);
            return new StageSlot { index = index, stageId = def.stageId, stageKind = def.stageKind, riskEnabled = def.riskEnabled, normalReward = def.normalReward, riskReward = def.riskReward,
                cycle = cycle, configCycle = ConfigCycle(cfg, cycle), mainFinal = index == FinalMainIndex(cfg), definition = def };
        }

        /// <summary>The normal target of the stage at a place at a difficulty (before any boss modifier).</summary>
        public static string NormalTarget(GameConfig cfg, string difficultyId, int index)
        {
            if (!IsMain(cfg, index)) throw new ArgumentOutOfRangeException(nameof(index), "No stage " + (index + 1) + ".");
            return cfg.StageNormalTarget(difficultyId, index);
        }
        /// <summary>The pressure-challenge target of the stage (normal x 1.5); null for a stage without the challenge.</summary>
        public static string RiskTarget(GameConfig cfg, string difficultyId, int index)
        {
            if (!IsMain(cfg, index)) throw new ArgumentOutOfRangeException(nameof(index), "No stage " + (index + 1) + ".");
            return cfg.StageRiskTarget(difficultyId, index);
        }

        // ---- v1.1.6 (RULES_DELTA 10.2): the targets of endless mode -------------------------------------------------------
        /// <summary>The highest endless group the formula is worked out for (its numbers have about a million digits there).</summary>
        public const int MaxEndlessGroup = 1000;
        /// <summary>
        /// 10.2-b to 10.2-d: the targets of endless group <paramref name="group"/> (1-based) at a difficulty. B(0) is the normal
        /// target of the difficulty's last main-line stage; B(c) = B(0) x g^c x q^(c(c-1)/2) with g = growth100 / 100 and
        /// q = growthStep100 / 100, kept as an exact fraction. The boss stage takes B(c), the normal stage B(c) x
        /// normalRatio100 / 100, the pressure stage B(c) x pressureRatio100 / 100, each rounded on its own from the exact
        /// value to two significant digits (<see cref="RoundTwoSignificant"/>); the pressure challenge is the rounded
        /// pressure target x 1.5. No floating point is involved.
        /// </summary>
        public static EndlessGroupTargets EndlessTargets(GameConfig cfg, string difficultyId, int group)
            => EndlessTargets(cfg, ExactScoreMath.Parse(cfg.StageNormalTarget(difficultyId, FinalMainIndex(cfg))), group);
        /// <summary>The same with B(0) given (the worked example of 10.2-e names its own).</summary>
        public static EndlessGroupTargets EndlessTargets(GameConfig cfg, BigInteger baseTarget, int group)
        {
            if (group < 1 || group > MaxEndlessGroup) throw new ArgumentOutOfRangeException(nameof(group));
            if (baseTarget.Sign <= 0) throw new ArgumentOutOfRangeException(nameof(baseTarget));
            var e = cfg.endless; int steps = checked(group * (group - 1) / 2);
            BigInteger numerator = baseTarget * BigInteger.Pow(e.growth100, group) * BigInteger.Pow(e.growthStep100, steps), denominator = BigInteger.Pow(100, checked(group + steps));
            var pressure = RoundTwoSignificant(numerator * e.pressureRatio100, denominator * 100);
            return new EndlessGroupTargets
            {
                group = group, baseTarget = ExactScoreMath.SaveDecimal(baseTarget),
                normalTarget = ExactScoreMath.SaveDecimal(RoundTwoSignificant(numerator * e.normalRatio100, denominator * 100)),
                pressureTarget = ExactScoreMath.SaveDecimal(pressure),
                pressureChallengeTarget = ExactScoreMath.SaveDecimal(pressure * 3 / 2),
                bossTarget = ExactScoreMath.SaveDecimal(RoundTwoSignificant(numerator, denominator))
            };
        }
        /// <summary>
        /// 10.2-d: an exact non-negative fraction rounded to two significant digits, the third digit and everything after it
        /// deciding (exactly half rounds up), and never below 100 - so every result is a multiple of 10.
        /// </summary>
        public static BigInteger RoundTwoSignificant(BigInteger numerator, BigInteger denominator)
        {
            if (numerator.Sign < 0 || denominator.Sign <= 0) throw new ArgumentOutOfRangeException(nameof(numerator));
            var whole = BigInteger.Divide(numerator, denominator);
            if (whole < 100) return 100; // two significant digits of anything below 100 stay below it
            var unit = BigInteger.Pow(10, whole.ToString(CultureInfo.InvariantCulture).Length - 2);
            var kept = BigInteger.DivRem(numerator, denominator * unit, out var rest);
            if (rest * 2 >= denominator * unit) kept += 1;
            return BigInteger.Max(100, kept * unit);
        }
    }

    /// <summary>v1.1.6 (RULES_DELTA 10.2): the four targets of one endless group and the B(0) they grow from (exact decimals).</summary>
    public sealed class EndlessGroupTargets
    {
        public int group;
        public string baseTarget, normalTarget, pressureTarget, pressureChallengeTarget, bossTarget;
    }
}
