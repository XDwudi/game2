using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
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
        /// <summary>v1.1.6 (RULES_DELTA 10.2): the endless number of the stage (1 = the first after stage 24) and its endless
        /// group (three stages each); both 0 on the main line.</summary>
        public int endlessStage, endlessGroup;
        public bool IsBoss => stageKind == "boss";
        public bool IsEndless => endlessStage > 0;
    }

    /// <summary>
    /// v1.1.6 (M3): the one entry through which the rules core and the session read the stages of a run. The main line is
    /// the configured `stages` table (24 rows, eight cycles of three); a stage's targets come from its difficulty. After
    /// stage 24 come the stages of endless mode (RULES_DELTA 10.2): place 24 + n - 1 holds endless stage n; every three
    /// form a group (normal, pressure, boss) whose kinds, rewards and pressure challenge are those of the main line's last
    /// cycle (stages 22-24) and whose targets follow <see cref="EndlessTargets(GameConfig, string, int)"/>. Endless group c is
    /// cycle 8 + c of the run; a per-cycle setting reads cycle 8 there (10.2-f).
    /// </summary>
    public static class StageTable
    {
        /// <summary>The prefix of an endless stage's id ("ENDLESS_001" is endless stage 1).</summary>
        public const string EndlessStageIdPrefix = "ENDLESS_";
        /// <summary>The highest endless stage a run can be at (the last stage of <see cref="MaxEndlessGroup"/>).</summary>
        public const int MaxEndlessStage = MaxEndlessGroup * 3;
        /// <summary>The place of the last endless stage a run can be at.</summary>
        public static int MaxEndlessIndex(GameConfig cfg) => FinalMainIndex(cfg) + MaxEndlessStage;
        /// <summary>The place of endless stage n (1-based).</summary>
        public static int IndexOfEndlessStage(GameConfig cfg, int endlessStage) => FinalMainIndex(cfg) + endlessStage;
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

        /// <summary>The stage at a place of the run (main line or endless mode).</summary>
        public static StageSlot At(GameConfig cfg, int index)
        {
            if (index < 0 || index > MaxEndlessIndex(cfg)) throw new ArgumentOutOfRangeException(nameof(index), "No stage " + (index + 1) + ".");
            int cycle = CycleOf(index);
            if (IsMain(cfg, index))
            {
                var def = cfg.stages[index];
                return new StageSlot { index = index, stageId = def.stageId, stageKind = def.stageKind, riskEnabled = def.riskEnabled, normalReward = def.normalReward, riskReward = def.riskReward,
                    cycle = cycle, configCycle = ConfigCycle(cfg, cycle), mainFinal = index == FinalMainIndex(cfg), definition = def };
            }
            // 10.2-a: an endless group's three stages read the main line's last cycle (normal, pressure, boss in that order).
            int n = index - FinalMainIndex(cfg), place = (n - 1) % 3; var row = cfg.stages[MainStageCount(cfg) - 3 + place];
            return new StageSlot { index = index, stageId = EndlessStageIdPrefix + n.ToString("D3", CultureInfo.InvariantCulture), stageKind = row.stageKind, riskEnabled = row.riskEnabled,
                normalReward = row.normalReward, riskReward = row.riskReward, cycle = cycle, configCycle = ConfigCycle(cfg, cycle), mainFinal = false, definition = row,
                endlessStage = n, endlessGroup = (n - 1) / 3 + 1 };
        }

        /// <summary>The normal target of the stage at a place at a difficulty (before any boss modifier). An endless stage
        /// takes its group's normal, pressure or boss target by its place in the group (10.2-b, 10.2-c).</summary>
        public static string NormalTarget(GameConfig cfg, string difficultyId, int index)
        {
            if (IsMain(cfg, index)) return cfg.StageNormalTarget(difficultyId, index);
            var slot = At(cfg, index); var t = EndlessTargets(cfg, difficultyId, slot.endlessGroup);
            return slot.IsBoss ? t.bossTarget : slot.stageKind == "pressure" ? t.pressureTarget : t.normalTarget;
        }
        /// <summary>The pressure-challenge target of the stage (normal x 1.5); null for a stage without the challenge.</summary>
        public static string RiskTarget(GameConfig cfg, string difficultyId, int index)
        {
            if (IsMain(cfg, index)) return cfg.StageRiskTarget(difficultyId, index);
            var slot = At(cfg, index);
            return slot.riskEnabled ? EndlessTargets(cfg, difficultyId, slot.endlessGroup).pressureChallengeTarget : null;
        }

        // ---- v1.1.6 (RULES_DELTA 10.3-a, 10.3-b): the boss modifiers of endless mode ---------------------------------------
        /// <summary>10.3-a: every configured boss modifier except the ones endless mode leaves out (the target x 2.5 one),
        /// in id order. One round of groups is as long as this pool.</summary>
        public static BossModifierDefinition[] EndlessModifierPool(GameConfig cfg)
        {
            var left = cfg.endless.excludedModifierIds ?? Array.Empty<string>();
            return cfg.bossModifiers.Where(m => Array.IndexOf(left, m.id) < 0).OrderBy(m => m.id, StringComparer.Ordinal).ToArray();
        }
        /// <summary>10.3-b: the round (0-based) endless group <paramref name="group"/> belongs to: groups 1..P, P+1..2P, ... for a pool of P.</summary>
        public static int EndlessRound(GameConfig cfg, int group) => (group - 1) / EndlessModifierPool(cfg).Length;
        /// <summary>
        /// 10.3-b, 10.3-c: the modifiers endless group <paramref name="group"/> can be given now: the pool in id order without
        /// the ones the plans of the groups of its round hold (<paramref name="plannedModifiers"/>[g - 1] is group g's; the
        /// group's own current one counts as held, so a bribe never draws it again).
        /// </summary>
        public static BossModifierDefinition[] EndlessModifierCandidates(GameConfig cfg, int group, IList<string> plannedModifiers)
        {
            var pool = EndlessModifierPool(cfg); int round = (group - 1) / pool.Length, first = round * pool.Length + 1, last = first + pool.Length - 1;
            var held = new HashSet<string>(StringComparer.Ordinal);
            for (int g = first; g <= last && g <= plannedModifiers.Count; g++) held.Add(plannedModifiers[g - 1]);
            return pool.Where(m => !held.Contains(m.id)).ToArray();
        }
        /// <summary>10.3-e: endless group <paramref name="group"/> closes a segment of `diamondLootGuaranteeEvery` bosses (groups
        /// 1-3, 4-6, ... for 3) and none of the segment's earlier groups (<paramref name="plannedLoot"/>[g - 1] is group g's)
        /// brought the diamond upgrade, so its loot is the diamond upgrade without a draw.</summary>
        public static bool EndlessDiamondGuaranteeDue(GameConfig cfg, int group, IList<string> plannedLoot)
        {
            int every = Math.Max(1, cfg.endless.diamondLootGuaranteeEvery);
            if (group % every != 0) return false;
            for (int g = group - every + 1; g < group; g++) if (plannedLoot[g - 1] == cfg.diamondLoot.kindId) return false;
            return true;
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
