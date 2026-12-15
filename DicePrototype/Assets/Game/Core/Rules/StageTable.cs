using System;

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
    }
}
