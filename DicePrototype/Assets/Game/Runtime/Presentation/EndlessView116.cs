using System;
using System.Globalization;
using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>
    /// v1.1.6 work package W7a (docs/specs/v116/briefs/W7A_ENDLESS_UI.md): how the interface names a stage, its cycle and
    /// the end of a run on the main line and in endless mode. Display only: the stage, its kind, group and place come from
    /// <see cref="StageTable"/> (the session's own entry), whether "enter endless" can be chosen from
    /// <see cref="GameSession.EnterEndlessError"/>, and the record from <see cref="FormalRecordStore"/>. Nothing here
    /// works out a rule; the texts are the W7a drafts (CP1 decides the wording).
    /// </summary>
    public static class EndlessView116
    {
        /// <summary>A run that has ended: won (and not gone on into endless mode), failed, or stopped in endless mode.</summary>
        public static bool IsRunOver(string phase) => phase == "RunWon" || phase == "RunFailed" || phase == GameSession.EndlessEndedPhase;

        /// <summary>The stage at a place of the run, or null for a place the table does not hold.</summary>
        public static StageSlot Slot(GameConfig cfg, int index)
            => cfg == null || cfg.stages == null || index < 0 || index > StageTable.MaxEndlessIndex(cfg) ? null : StageTable.At(cfg, index);

        /// <summary>"第 n 关" on the main line, "无尽第 N 关" in endless mode (N = the endless number of the stage).</summary>
        public static string StageLabel(GameConfig cfg, int index)
        {
            var slot = Slot(cfg, index);
            return slot != null && slot.IsEndless ? "无尽第 " + Number(slot.endlessStage) + " 关" : "第 " + Number(index + 1) + " 关";
        }
        /// <summary>"第 n 章" on the main line (the stage's chapter), "无尽第 c 组" in endless mode.</summary>
        public static string CycleLabel(GameConfig cfg, int index)
        {
            var slot = Slot(cfg, index);
            if (slot == null) return "第 " + Number(StageTable.CycleOf(Math.Max(0, index))) + " 章";
            return slot.IsEndless ? "无尽第 " + Number(slot.endlessGroup) + " 组" : "第 " + Number(slot.definition.chapter) + " 章";
        }
        /// <summary>The name of a cycle of the run by its number (StageSlot.cycle; a bribe's receipt names it): "第 c 章" up to
        /// the main line's last, "无尽第 g 组" after it (endless group g is cycle main + g, RULES_DELTA 10.2).</summary>
        public static string RunCycleLabel(GameConfig cfg, long cycle)
        {
            int main = StageTable.MainCycleCount(cfg);
            return cycle > main ? "无尽第 " + Number(cycle - main) + " 组" : "第 " + Number(cycle) + " 章";
        }
        /// <summary>首领关 / 高压挑战 / 高压关 / 普通关 for the stage at a place (its kind from the table, never clamped).</summary>
        public static string KindLabel(GameConfig cfg, int index, bool risk)
        {
            var slot = Slot(cfg, index); string kind = slot == null ? "normal" : slot.stageKind;
            return kind == "boss" ? "首领关" : kind == "pressure" ? (risk ? "高压挑战" : "高压关") : "普通关";
        }
        /// <summary>The reward of the stage at a place for its chosen challenge (the stage row the table reads).</summary>
        public static int Reward(GameConfig cfg, int index, bool risk)
        {
            var slot = Slot(cfg, index); if (slot == null) return 0;
            return risk ? slot.riskReward : slot.normalReward;
        }

        /// <summary>
        /// The stage a shop leads to (the one after the run's current stage), or null when there is none: past stage 24 only
        /// once the run has entered endless mode (RULES_DELTA 10.1-b), and never past the table's last place.
        /// </summary>
        public static StageSlot NextStage(GameConfig cfg, RunState state)
        {
            if (cfg == null || state == null || state.stage == null) return null;
            int next = state.stage.stageIndex + 1;
            if (!state.endless && !StageTable.IsMain(cfg, next)) return null;
            return Slot(cfg, next);
        }

        // ---- the top bar's points and the stage select's chapter strip ----------------------------------------------------
        /// <summary>
        /// The points of the top bar: the eight chapters of the main line (the current one is the stage's chapter), or in
        /// endless mode the three stages of the current group. <paramref name="current"/> is the 0-based current point;
        /// the points before it are done.
        /// </summary>
        public static int ProgressPoints(GameConfig cfg, int index, out int current)
        {
            var slot = Slot(cfg, index);
            if (slot != null && slot.IsEndless) { current = (slot.endlessStage - 1) % 3; return 3; }
            current = Math.Max(0, (slot == null ? StageTable.CycleOf(Math.Max(0, index)) : slot.definition.chapter) - 1);
            return Math.Max(1, StageTable.MainCycleCount(cfg));
        }
        /// <summary>
        /// The first endless group of the stage select's strip of <paramref name="columns"/> groups around the current one
        /// (it shows the three groups before it when there are that many, and never runs past the last group the table holds).
        /// </summary>
        public static int FirstStripGroup(int currentGroup, int columns)
        {
            int first = Math.Max(1, currentGroup - 3);
            return Math.Max(1, Math.Min(first, StageTable.MaxEndlessGroup - columns + 1));
        }

        // ---- the won page's endless block (W7a brief, "通关画面") -----------------------------------------------------------
        public enum Offer { Hidden, Open, Refused }
        /// <summary>
        /// Whether the won page offers endless mode, asked only of the session's refusal: no block outside the won state or in
        /// practice; an open button when the session would accept it; a refused button with the session's reason otherwise.
        /// </summary>
        public static Offer EndlessOffer(string phase, string refusal, out string reason)
        {
            reason = null;
            if (phase != "RunWon" || refusal == GameSession.EndlessNotInPractice) return Offer.Hidden;
            if (refusal == null) return Offer.Open;
            reason = refusal; return Offer.Refused;
        }
        public const string OfferTitle = "无尽模式";
        public const string EnterLabel = "进入无尽";
        /// <summary>The three lines under the block's title (the second names no multiplier: the curve is still being calibrated).</summary>
        public static readonly string[] OfferRules =
        {
            "每 3 关一组：普通关、高压关、首领关；首领的减益一轮之内不重复。",
            "目标逐组上涨，打不过就止步，记下打到第几关；这一局已经算通关。",
            "无尽里一张卡可以带多个不同的附魔。",
        };

        // ---- the page of a run that stopped in endless mode (EndlessEnded) ----------------------------------------------
        /// <summary>"通关 · 无尽止步第 N 关" (N = RunState.endlessStoppedAt).</summary>
        public static string StoppedTitle(int stoppedAt) => "通关 · 无尽止步第 " + Number(stoppedAt) + " 关";
        /// <summary>"无尽第 N 关 · 第 c 组 · 类型" for the stage the run stopped at (only "无尽第 N 关" past the table's last group).</summary>
        public static string StoppedWhere(GameConfig cfg, int stoppedAt, bool risk)
        {
            string stage = "无尽第 " + Number(stoppedAt) + " 关";
            if (cfg == null || stoppedAt < 1 || stoppedAt > StageTable.MaxEndlessStage) return stage;
            int index = StageTable.IndexOfEndlessStage(cfg, stoppedAt); var slot = Slot(cfg, index);
            return slot == null ? stage : stage + " · 第 " + Number(slot.endlessGroup) + " 组 · " + KindLabel(cfg, index, risk);
        }
        /// <summary>
        /// The record line of the stopped page: the farthest endless run of this starting set at this difficulty (the formal
        /// record, endless stages cleared) and whether this run raised it. A run raised it when the interface remembered the
        /// record as it was when the run entered endless mode and the record is higher now; without the remembered value (the
        /// application was restarted since) nothing is marked. A debug run never counts.
        /// </summary>
        public static string RecordLine(string setName, string difficultyName, int best, int? atEntry, bool counts, out bool newRecord)
        {
            newRecord = counts && atEntry.HasValue && best > atEntry.Value;
            string where = string.IsNullOrEmpty(setName) ? difficultyName ?? "" : string.IsNullOrEmpty(difficultyName) ? setName : setName + " · " + difficultyName;
            string line = "无尽最远（" + where + "）：打过 " + Number(best) + " 关";
            return counts ? line : line + " · 组合试验不计记录";
        }
        public const string NewRecordMark = "新纪录";
        public const string ClearedCaption = "打过的无尽关数";

        private static string Number(long n) => n.ToString(CultureInfo.InvariantCulture);
    }
}
