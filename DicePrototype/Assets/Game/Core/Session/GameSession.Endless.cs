using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCraft.Core
{
    /// <summary>
    /// v1.1.6 work package M3 (docs/specs/v116/RULES_DELTA.md 10): endless mode. A won run may enter it (10.1); its stages
    /// come in groups of three after stage 24 (10.2, read through <see cref="StageTable"/>); every group has a boss modifier
    /// and a loot kind planned from the stage stream (10.3); a stage that is not cleared ends the run as "cleared - endless
    /// stopped at stage N" (10.4). A run that never enters endless mode draws nothing more than before.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>10.4-a: the phase of a run that ended in endless mode. It is not a failure; NewRun is accepted from it.</summary>
        public const string EndlessEndedPhase = "EndlessEnded";
        public const string EndlessNeedsWin = "只有通关之后、开始新挑战之前才能进入无尽。";
        public const string EndlessNotInPractice = "练习不能进入无尽。";
        public const string EndlessNeedsDice = "没有永久骰，不能进入无尽。";
        public const string DebugWorkspaceOnly = "只有调试工作区可以跳到无尽的关卡。";
        public const string EndlessStageRejected = "无尽关卡序号无效。";
        /// <summary>Effects: entering (detail = the loot kind that comes with it), a group planned (sourceId = its boss modifier,
        /// detail = its loot kind, newValue = the group), the end (detail = why, newValue = N of "stopped at stage N").</summary>
        public const string EndlessEnteredEffect = "EndlessEntered", EndlessGroupPlannedEffect = "EndlessGroupPlanned", EndlessEndedEffect = "EndlessEnded";

        /// <summary>
        /// The practice run: GameApp.BeginTutorial turns a normal NewRun into a debug workspace of its own, without the source
        /// run every real debug workspace has (CreateDebugWorkspace names "blank" or the copied run).
        /// </summary>
        private static bool IsPractice(RunState s) => s.debugWorkspace && string.IsNullOrEmpty(s.sourceRunId);

        /// <summary>10.1-b, 10.1-c: why EnterEndless would be refused now; null when it would be accepted (the won state of a
        /// run that is not practice, until a new run starts; a debug workspace may enter too).</summary>
        private string EnterEndlessRefusal(RunState s)
        {
            if (s == null) return "没有活动挑战。";
            if (s.phase != "RunWon" || s.endless) return EndlessNeedsWin;
            if (IsPractice(s)) return EndlessNotInPractice;
            if (PermanentCount(s) == 0) return EndlessNeedsDice;
            return null;
        }
        /// <summary>For the interface: why "enter endless" cannot be chosen now, or null when it can. Nothing is drawn.</summary>
        public string EnterEndlessError() { lock (gate) return EnterEndlessRefusal(state); }
        /// <summary>The same for a detached view of the state.</summary>
        public string EnterEndlessErrorIn(RunState view) { lock (gate) return EnterEndlessRefusal(view); }

        /// <summary>
        /// 10.1-b: in this order - the run is marked as in endless mode; the stage stream draws the kind of the loot that
        /// comes with entering (stage 24's, 10.3-d against cycle 7's kind); it plans endless group 1 (10.3-c); a shop opens
        /// after stage 24 with that loot. Endless stage 1 follows the shop.
        /// </summary>
        private void EnterEndless(RunState s)
        {
            string refusal = EnterEndlessRefusal(s); Check(refusal == null, refusal);
            StartEndless(s);
            GenerateShop(s); s.phase = "Shop";
        }
        private void StartEndless(RunState s)
        {
            s.endless = true; s.endlessStage = 0; s.endlessStoppedAt = 0; s.endlessGroups = new List<CyclePlan>();
            var rng = new GameRng(s.stageRngState);
            s.endlessEntryLoot = DrawEndlessLoot(s, rng, s.cycles[StageTable.MainCycleCount(cfg) - 2].lootKind, "ENDLESS_ENTRY");
            s.lastEffects.Add(new EffectRecord { kind = EndlessEnteredEffect, detail = s.endlessEntryLoot });
            PlanEndlessGroup(s, rng, 1);
            s.stageRngState = rng.State;
        }

        /// <summary>
        /// 10.3-c: the plan of endless group <paramref name="group"/>, from the stage stream: first its boss modifier (10.3-b:
        /// one ticket, the pool without the modifiers the plans of its round hold, in id order, every one alike), then the
        /// kind of the loot after its boss (10.3-d against the previous loot's kind; 10.3-e: the diamond upgrade without a
        /// ticket when it closes a segment that has none yet).
        /// </summary>
        private void PlanEndlessGroup(RunState s, GameRng rng, int group)
        {
            Check(s.endlessGroups.Count == group - 1, "无尽组计划的次序无效。");
            var pool = StageTable.EndlessModifierCandidates(cfg, group, s.endlessGroups.Select(p => p.modifierId).ToList());
            Check(pool.Length > 0, "没有可用的首领减益。");
            var trace = DrawRaw(s, rng, "stage", "BossModifier", "ENDLESS_GROUP_" + group, pool.Length); string modifier = pool[trace.rawTicket].id;
            trace.rawValue = trace.appliedValue = modifier;
            string loot = StageTable.EndlessDiamondGuaranteeDue(cfg, group, s.endlessGroups.Select(p => p.lootKind).ToList()) ? cfg.diamondLoot.kindId
                : DrawEndlessLoot(s, rng, group == 1 ? s.endlessEntryLoot : s.endlessGroups[group - 2].lootKind, "ENDLESS_GROUP_" + group);
            s.endlessGroups.Add(new CyclePlan { modifierId = modifier, lootKind = loot });
            s.lastEffects.Add(new EffectRecord { kind = EndlessGroupPlannedEffect, sourceId = modifier, detail = loot, newValue = group });
        }
        /// <summary>10.3-d: one ticket of the stage stream over the weights of every loot kind except the previous one, in id
        /// order (the diamond upgrade with its weight, without the main line's limits).</summary>
        private string DrawEndlessLoot(RunState s, GameRng rng, string previous, string sourceId)
        {
            var kinds = cfg.lootKinds.Where(k => k.id != previous).OrderBy(k => k.id, StringComparer.Ordinal).ToArray();
            var trace = DrawRaw(s, rng, "stage", "LootKind", sourceId, kinds.Sum(k => k.weight)); int draw = trace.rawTicket; string loot = "";
            foreach (var kind in kinds) { draw -= kind.weight; if (draw < 0) { loot = kind.id; break; } }
            trace.rawValue = trace.appliedValue = loot; return loot;
        }

        /// <summary>10.3-c (A24): the modifiers a bribe (O09) could give the endless group of the next stage now.</summary>
        private BossModifierDefinition[] EndlessBribeCandidates(RunState s, int nextIndex)
        {
            var slot = StageTable.At(cfg, nextIndex);
            if (!s.endless || !slot.IsEndless || slot.endlessGroup > s.endlessGroups.Count) return Array.Empty<BossModifierDefinition>();
            return StageTable.EndlessModifierCandidates(cfg, slot.endlessGroup, s.endlessGroups.Select(p => p.modifierId).ToList());
        }
        /// <summary>10.3-c (A24): a bribe in endless mode draws, from the stage stream, one of the modifiers the round of the
        /// next stage's group does not hold, and puts it in that group's plan; the one it replaces is free again.</summary>
        private void BribeEndlessBoss(RunState s)
        {
            int next = s.stage.stageIndex + 1; var slot = StageTable.At(cfg, next);
            var pool = EndlessBribeCandidates(s, next); Check(pool.Length > 0, ServiceUnavailable);
            var plan = s.endlessGroups[slot.endlessGroup - 1]; string before = plan.modifierId;
            var rng = new GameRng(s.stageRngState);
            var trace = DrawRaw(s, rng, "stage", "BossModifier", "ENDLESS_GROUP_" + slot.endlessGroup, pool.Length); plan.modifierId = pool[trace.rawTicket].id;
            trace.rawValue = trace.appliedValue = plan.modifierId; s.stageRngState = rng.State; s.bossRerolls++;
            s.lastEffects.Add(new EffectRecord { kind = "BossRerolled", sourceId = "O09", detail = before + ":" + plan.modifierId, newValue = slot.cycle });
        }

        /// <summary>10.4-a: a stage of endless mode was not cleared (or, cleared, left no permanent die for the next one): the
        /// run ends as "cleared - endless stopped at stage N". It is not a failure.</summary>
        private void EndEndless(RunState s, int stoppedAt, string reason)
        {
            s.endlessStoppedAt = stoppedAt; s.failureReason = reason;
            s.lastEffects.Add(new EffectRecord { kind = EndlessEndedEffect, detail = reason, newValue = stoppedAt });
        }

        /// <summary>
        /// The debug interface (M3 brief): in a debug workspace (not practice), outside a hand, go to the preview of endless
        /// stage <paramref name="endlessStage"/>. A run that has not entered endless mode enters it first as EnterEndless does
        /// (its draws, no shop); the plans of the groups up to the target's are drawn as play would draw them, later ones are
        /// dropped. The cards, dice, gold and levels stay as they are.
        /// </summary>
        private void DebugEndlessStage(RunState s, int endlessStage)
        {
            Check(s.debugWorkspace && !IsPractice(s), DebugWorkspaceOnly);
            Check(endlessStage >= 1 && endlessStage <= StageTable.MaxEndlessStage, EndlessStageRejected);
            RequirePhase(s, "StagePreview", "StageSettlement", "Shop", "RunWon", "RunFailed", EndlessEndedPhase);
            Check(s.dice.Any(d => d.lifetime == "permanent"), EndlessNeedsDice);
            if (!s.endless) StartEndless(s);
            int group = (endlessStage - 1) / 3 + 1;
            if (s.endlessGroups.Count > group) s.endlessGroups.RemoveRange(group, s.endlessGroups.Count - group);
            var rng = new GameRng(s.stageRngState);
            while (s.endlessGroups.Count < group) PlanEndlessGroup(s, rng, s.endlessGroups.Count + 1);
            s.stageRngState = rng.State;
            foreach (var d in s.dice.Where(x => x.lifetime == "stage_temporary").ToArray()) s.dice.Remove(d);
            foreach (var c in s.controllers) c.state.starPip = 0;
            s.endlessStoppedAt = 0; s.failureReason = null;
            PrepareStagePreview(s, StageTable.IndexOfEndlessStage(cfg, endlessStage));
            s.lastEffects.Add(new EffectRecord { kind = "DebugEndlessStage", newValue = endlessStage });
        }
    }
}
