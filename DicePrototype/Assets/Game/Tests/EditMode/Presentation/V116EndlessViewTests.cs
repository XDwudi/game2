using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.6 work package W7a (docs/specs/v116/briefs/W7A_ENDLESS_UI.md; acceptance W7A-2, W7A-4, W7A-5): how the interface
    /// names stages, cycles and the end of a run in endless mode (EndlessView116). Every name is read through StageTable by
    /// the stage's place - the places M3_NOTES 5 lists read Config.stages by index and overran it past stage 24 - and the
    /// won page asks only GameSession.EnterEndlessError whether to offer endless mode. The session-driven case jumps a debug
    /// workspace to endless stages (DebugEndlessStage) and checks the names against the session's own state and cycle panel.
    /// Pure logic (no Unity objects); runs in the .NET presentation host as well.
    /// </summary>
    public sealed class V116EndlessViewTests
    {
        private GameConfig cfg;
        private int commands;
        [SetUp] public void Setup() { cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate(); }
        private int Endless(int n) => StageTable.IndexOfEndlessStage(cfg, n);
        private CommandResult Do(GameSession s, CommandKind kind, int endlessStage = 0)
            => s.Execute(new SessionCommand { commandId = "w7a_" + (++commands), expectedActionSequence = s.State == null ? 0 : s.State.actionSequence, kind = kind, endlessStage = endlessStage });

        /// <summary>W7A-4: "第 n 关" / "第 n 章" on the main line as before; "无尽第 N 关" / "无尽第 c 组" past stage 24, the kind
        /// read from the stage's own place (it was clamped to stage 24) - first stages, a boss, group 31 and the last group.</summary>
        [Test] public void W7A_StagesAndCyclesAreNamedByTheirPlaceOnTheMainLineAndInEndlessMode()
        {
            Assert.That((EndlessView116.StageLabel(cfg, 0), EndlessView116.CycleLabel(cfg, 0), EndlessView116.KindLabel(cfg, 0, false)), Is.EqualTo(("第 1 关", "第 1 章", "普通关")));
            Assert.That((EndlessView116.StageLabel(cfg, 22), EndlessView116.CycleLabel(cfg, 22), EndlessView116.KindLabel(cfg, 22, true), EndlessView116.KindLabel(cfg, 22, false)), Is.EqualTo(("第 23 关", "第 8 章", "高压挑战", "高压关")));
            Assert.That((EndlessView116.StageLabel(cfg, 23), EndlessView116.CycleLabel(cfg, 23), EndlessView116.KindLabel(cfg, 23, false)), Is.EqualTo(("第 24 关", "第 8 章", "首领关")));
            Assert.That(Endless(1), Is.EqualTo(24));
            Assert.That((EndlessView116.StageLabel(cfg, Endless(1)), EndlessView116.CycleLabel(cfg, Endless(1)), EndlessView116.KindLabel(cfg, Endless(1), false)), Is.EqualTo(("无尽第 1 关", "无尽第 1 组", "普通关")));
            Assert.That((EndlessView116.StageLabel(cfg, Endless(2)), EndlessView116.KindLabel(cfg, Endless(2), true)), Is.EqualTo(("无尽第 2 关", "高压挑战")));
            Assert.That((EndlessView116.StageLabel(cfg, Endless(3)), EndlessView116.CycleLabel(cfg, Endless(3)), EndlessView116.KindLabel(cfg, Endless(3), false)), Is.EqualTo(("无尽第 3 关", "无尽第 1 组", "首领关")));
            Assert.That((EndlessView116.StageLabel(cfg, Endless(7)), EndlessView116.CycleLabel(cfg, Endless(7)), EndlessView116.KindLabel(cfg, Endless(7), false)), Is.EqualTo(("无尽第 7 关", "无尽第 3 组", "普通关")));
            Assert.That((EndlessView116.StageLabel(cfg, Endless(91)), EndlessView116.CycleLabel(cfg, Endless(91)), EndlessView116.KindLabel(cfg, Endless(93), false)), Is.EqualTo(("无尽第 91 关", "无尽第 31 组", "首领关")));
            int last = StageTable.MaxEndlessStage;
            Assert.That((EndlessView116.StageLabel(cfg, Endless(last)), EndlessView116.CycleLabel(cfg, Endless(last))), Is.EqualTo(("无尽第 " + last + " 关", "无尽第 " + StageTable.MaxEndlessGroup + " 组")));
            Assert.That(EndlessView116.Slot(cfg, Endless(last) + 1), Is.Null, "no stage past the table's last place, and no exception");
            // The reward of the stage's challenge, as the stage card and the settle panel quote it when the stage holds none.
            Assert.That(EndlessView116.Reward(cfg, Endless(2), true), Is.EqualTo(cfg.stages[22].riskReward));
            Assert.That(EndlessView116.Reward(cfg, Endless(4), false), Is.EqualTo(cfg.stages[21].normalReward));
            // A bribe names the run's cycle (M3 T-07: endless group c is cycle 8 + c).
            Assert.That((EndlessView116.RunCycleLabel(cfg, 1), EndlessView116.RunCycleLabel(cfg, 8), EndlessView116.RunCycleLabel(cfg, 9), EndlessView116.RunCycleLabel(cfg, 39)), Is.EqualTo(("第 1 章", "第 8 章", "无尽第 1 组", "无尽第 31 组")));
        }

        /// <summary>W7A-4 (the shop): the stage a shop leads to - none after stage 24 unless the run entered endless mode,
        /// where the shop that entering opens leads to endless stage 1 and endless mode has no last stage.</summary>
        [Test] public void W7A_TheShopLeadsToTheNextStagePastStage24OnlyInEndlessMode()
        {
            RunState At(int index, bool endless) => new RunState { endless = endless, stage = new StageState { stageIndex = index } };
            Assert.That(EndlessView116.NextStage(cfg, At(21, false)).index, Is.EqualTo(22));
            Assert.That(EndlessView116.NextStage(cfg, At(23, false)), Is.Null, "the main line has nothing after stage 24");
            var first = EndlessView116.NextStage(cfg, At(23, true));
            Assert.That((first.endlessStage, first.endlessGroup, first.stageKind, first.mainFinal), Is.EqualTo((1, 1, "normal", false)));
            Assert.That(EndlessView116.NextStage(cfg, At(Endless(3), true)).endlessGroup, Is.EqualTo(2));
            Assert.That(EndlessView116.NextStage(cfg, At(Endless(StageTable.MaxEndlessStage), true)), Is.Null);
        }

        /// <summary>W7A-4 (top bar, stage select): the main line's eight chapter points, the three stages of an endless group;
        /// the strip of eight endless groups around the current one stays inside the table.</summary>
        [Test] public void W7A_TheProgressPointsAndTheGroupStripFollowTheStage()
        {
            Assert.That((EndlessView116.ProgressPoints(cfg, 0, out int a), a), Is.EqualTo((8, 0)));
            Assert.That((EndlessView116.ProgressPoints(cfg, 23, out int b), b), Is.EqualTo((8, 7)));
            Assert.That((EndlessView116.ProgressPoints(cfg, Endless(1), out int c), c), Is.EqualTo((3, 0)));
            Assert.That((EndlessView116.ProgressPoints(cfg, Endless(6), out int d), d), Is.EqualTo((3, 2)));
            Assert.That((EndlessView116.ProgressPoints(cfg, Endless(92), out int e), e), Is.EqualTo((3, 1)));
            Assert.That(new[] { 1, 2, 4, 5, 31, StageTable.MaxEndlessGroup }.Select(g => EndlessView116.FirstStripGroup(g, 8)), Is.EqualTo(new[] { 1, 1, 1, 2, 28, StageTable.MaxEndlessGroup - 7 }));
        }

        /// <summary>W7A-2: the won page offers endless mode by the session's refusal alone: no block outside the won state or in
        /// practice, an open button without a refusal, a refused button that says the session's reason otherwise.</summary>
        [Test] public void W7A_TheWonPageAsksOnlyTheSessionWhetherToOfferEndlessMode()
        {
            Assert.That((EndlessView116.EndlessOffer("RunWon", null, out string none), none), Is.EqualTo((EndlessView116.Offer.Open, (string)null)));
            Assert.That(EndlessView116.EndlessOffer("RunWon", GameSession.EndlessNotInPractice, out _), Is.EqualTo(EndlessView116.Offer.Hidden));
            Assert.That((EndlessView116.EndlessOffer("RunWon", GameSession.EndlessNeedsDice, out string why), why), Is.EqualTo((EndlessView116.Offer.Refused, GameSession.EndlessNeedsDice)));
            foreach (string phase in new[] { "Shop", "RunFailed", GameSession.EndlessEndedPhase, "StagePreview" })
                Assert.That(EndlessView116.EndlessOffer(phase, null, out _), Is.EqualTo(EndlessView116.Offer.Hidden), phase);
            Assert.That(EndlessView116.OfferRules, Has.Length.EqualTo(3));
            Assert.That(EndlessView116.OfferRules[1], Does.Not.Match("[0-9]+(\\.[0-9]+)? *[×倍]"), "the second line names no multiplier (W6 is still calibrating g and q)");
            // A blank debug workspace in its first stage preview: the session refuses for want of a win, and the page has no block.
            var ws = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore());
            Assert.That(EndlessView116.EndlessOffer(ws.State.phase, ws.EnterEndlessError(), out _), Is.EqualTo(EndlessView116.Offer.Hidden));
        }

        /// <summary>W7A-3: the stopped page's title, place and record line; "新纪录" only when the record rose since the run
        /// entered (and the value at entering is known), never for a debug run.</summary>
        [Test] public void W7A_TheStoppedPageNamesWhereTheRunStoppedAndWhetherItRaisedTheRecord()
        {
            Assert.That(EndlessView116.StoppedTitle(7), Is.EqualTo("通关 · 无尽止步第 7 关"));
            Assert.That(EndlessView116.StoppedWhere(cfg, 3, false), Is.EqualTo("无尽第 3 关 · 第 1 组 · 首领关"));
            Assert.That(EndlessView116.StoppedWhere(cfg, 5, true), Is.EqualTo("无尽第 5 关 · 第 2 组 · 高压挑战"));
            Assert.That(EndlessView116.StoppedWhere(cfg, 91, false), Is.EqualTo("无尽第 91 关 · 第 31 组 · 普通关"));
            Assert.That(EndlessView116.StoppedWhere(cfg, StageTable.MaxEndlessStage + 1, false), Is.EqualTo("无尽第 " + (StageTable.MaxEndlessStage + 1) + " 关"));
            Assert.That(EndlessView116.RecordLine("赤红骰组", "三档", 6, 2, true, out bool rose), Is.EqualTo("无尽最远（赤红骰组 · 三档）：打过 6 关")); Assert.That(rose, Is.True);
            EndlessView116.RecordLine("赤红骰组", "三档", 6, 6, true, out rose); Assert.That(rose, Is.False, "the same record: not raised");
            EndlessView116.RecordLine("赤红骰组", "三档", 6, null, true, out rose); Assert.That(rose, Is.False, "the value at entering is unknown (restarted): nothing is marked");
            Assert.That(EndlessView116.RecordLine("标准骰组", "一档", 6, 2, false, out rose), Does.EndWith("组合试验不计记录")); Assert.That(rose, Is.False);
            Assert.That(EndlessView116.RecordLine("标准骰组", "一档", 0, 0, true, out rose), Is.EqualTo("无尽最远（标准骰组 · 一档）：打过 0 关")); Assert.That(rose, Is.False);
            foreach (string phase in new[] { "RunWon", "RunFailed", GameSession.EndlessEndedPhase }) Assert.That(EndlessView116.IsRunOver(phase), Is.True, phase);
            foreach (string phase in new[] { "Shop", "StagePreview", "StageSettlement", "HandReady", "Selecting", null }) Assert.That(EndlessView116.IsRunOver(phase), Is.False, phase ?? "null");
        }

        /// <summary>
        /// W7A-5: a debug workspace jumps to endless stage 1, a group's boss (stage 6), a stage of group 31 (stage 92) and back
        /// to stage 1; at every stop the names the interface prints agree with the session's state (its stage, kind and
        /// target), its cycle panel (the group's three stages and its boss) and the group plan, and nothing reads past a table.
        /// </summary>
        [Test] public void W7A_DebugJumpsToEndlessStagesNameWhatTheSessionHolds()
        {
            var ws = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore());
            foreach (int n in new[] { 1, 6, 92, 1 })
            {
                var result = Do(ws, CommandKind.DebugEndlessStage, n); Assert.That(result.accepted, Is.True, n + ": " + result.error);
                var s = ws.State; int index = s.stage.stageIndex; var slot = EndlessView116.Slot(cfg, index);
                Assert.That((s.phase, s.endless, s.endlessStage, index), Is.EqualTo(("StagePreview", true, n, Endless(n))));
                Assert.That(EndlessView116.StageLabel(cfg, index), Is.EqualTo("无尽第 " + n + " 关"));
                Assert.That(EndlessView116.CycleLabel(cfg, index), Is.EqualTo("无尽第 " + ((n - 1) / 3 + 1) + " 组"));
                Assert.That(slot.stageKind, Is.EqualTo(s.stage.stageKind), "the kind printed is the session's");
                var view = ws.CycleView();
                Assert.That(view.Select(v => v.stageIndex), Is.EqualTo(Enumerable.Range(index - (n - 1) % 3, 3)), "the panel shows the group of the stage");
                Assert.That(view.Select(v => EndlessView116.StageLabel(cfg, v.stageIndex)), Is.EqualTo(Enumerable.Range(n - (n - 1) % 3, 3).Select(k => "无尽第 " + k + " 关")));
                var boss = view.Single(v => v.stageKind == "boss");
                Assert.That(boss.modifierId, Is.EqualTo(s.endlessGroups[slot.endlessGroup - 1].modifierId), "the group's boss is the plan's");
                Assert.That(boss.lootKind, Is.Not.Empty, "every endless boss brings loot: no \"终局首领\" line");
                Assert.That(view.Single(v => v.current).stageIndex, Is.EqualTo(index));
                Assert.That(s.stage.target, Is.EqualTo(slot.IsBoss ? boss.bossTarget : StageTable.NormalTarget(cfg, s.difficultyId, index)), "the target the preview prints is the session's");
                Assert.That(EndlessView116.NextStage(cfg, s).endlessStage, Is.EqualTo(n + 1));
            }
            // Outside the workspace's allowed phases the session refuses, and the interface disables the jump: a hand.
            Assert.That(Do(ws, CommandKind.StartStage).accepted, Is.True);
            Assert.That(Do(ws, CommandKind.DebugEndlessStage, 2).accepted, Is.False, "not in a hand");
        }
    }
}
