using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.8 (docs/specs/v118/DEV_PLAN.md A2, A4, A5; acceptance V2 and V3): the selected dice stand in the submission tray
    /// before they are locked. What the session says of them is what the same dice show once locked, and asking changes nothing.
    /// </summary>
    public sealed class V118SelectionTests : SessionTestSupport
    {
        private sealed class CountingStore : ISaveStore { public int Saves; public void Save(RunState snapshot) { Saves++; } }
        private static string Text(object value)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.ToJson(value);
#else
            return value == null ? "null" : System.Text.Json.JsonSerializer.Serialize(value, value.GetType(), new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }
        private GameSession Boss(string modifierId, params string[] cards)
        {
            var s = Edit(Shop(), x =>
            {
                var def = cfg.stages[1]; x.stage.stageIndex = 1; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, 1); x.stage.score = x.stage.target;
                x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
                x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
                x.cycles[0].modifierId = modifierId; Equip(x, cards);
            });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); Assert.That(s.CurrentModifierId, Is.EqualTo(modifierId)); return s;
        }
        private GameSession Rolled(params string[] cards) { var s = Edit(New(), x => Equip(x, cards)); Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll); return s; }

        /// <summary>Selects dice on one copy and locks the same dice on another: both must say the same of the hand.</summary>
        private void SameAsLocked(GameSession session, int alreadyLocked, int[] picks, string what)
        {
            var state = session.State; string[] dice = state.dice.Select(d => d.dieId).ToArray();
            var store = new CountingStore(); var chosen = new GameSession(cfg, store, state); var locked = new GameSession(cfg, new CountingStore(), state);
            if (alreadyLocked > 0) { Lock(chosen, dice.Take(alreadyLocked).ToArray()); Lock(locked, dice.Take(alreadyLocked).ToArray()); }
            string[] ids = picks.Select(i => dice[alreadyLocked + i]).ToArray();
            int saves = store.Saves; string before = Text(chosen.State);

            Assert.That(chosen.SelectPending(ids), Is.True, what); Assert.That(chosen.PendingIds, Is.EqualTo(ids), what);
            var range = chosen.PreviewSelectionRange(); var snapshot = chosen.PreviewSelectionSnapshot();
            Assert.That(Text(chosen.State), Is.EqualTo(before), what + ": asking changed the run"); Assert.That(store.Saves, Is.EqualTo(saves), what + ": asking saved");
            Assert.That(chosen.PendingIds, Is.EqualTo(ids), what + ": asking changed the selection");

            Lock(locked, ids);
            Assert.That(range, Is.Not.Null, what); Assert.That(Text(range), Is.EqualTo(Text(locked.PreviewScoreRange())), what + ": the expected score");
            Assert.That(snapshot.dice.Select(d => d.dieId), Is.EqualTo(locked.PreviewSnapshot().dice.Select(d => d.dieId)), what + ": the dice in order");
            Assert.That(snapshot.poolDice.Select(d => d.dieId), Is.EqualTo(locked.PreviewSnapshot().poolDice.Select(d => d.dieId)), what + ": the dice left");
            // The selection really is only a selection: what was locked before is all that is locked.
            Assert.That(chosen.State.hand.orderedLockedIds.Count, Is.EqualTo(alreadyLocked), what);
        }

        [Test]
        public void SEL_01_TheExpectedScoreOfASelectionIsThatOfTheSameDiceLocked()
        {
            SameAsLocked(Rolled(), 0, new[] { 0 }, "one die"); SameAsLocked(Rolled(), 0, new[] { 4, 1, 2 }, "three dice in another order");
            SameAsLocked(Rolled(), 2, new[] { 1, 0 }, "two after two locked"); SameAsLocked(Rolled(), 0, new[] { 0, 1, 2, 3, 4 }, "all dice");
        }

        [Test]
        public void SEL_02_EveryCardReadsASelectionAsItReadsLockedDice()
        {
            int asked = 0;
            foreach (var card in cfg.controllers)
            {
                var s = Rolled(card.id); if (s.State.stage.capacity < 3 || s.State.dice.Count < 4) continue;
                SameAsLocked(s, 1, new[] { 1, 0 }, card.id); asked++;
            }
            Assert.That(asked, Is.GreaterThan(100), "The cards were not asked.");
        }

        [Test]
        public void SEL_03_EveryBossModifierReadsASelectionAsItReadsLockedDice()
        {
            int asked = 0;
            foreach (var modifier in cfg.bossModifiers)
            {
                var s = Boss(modifier.id, "C53", "C02"); Do(s, CommandKind.Roll); if (s.State.stage.capacity < 3) continue;
                SameAsLocked(s, 1, new[] { 1, 0 }, modifier.id); asked++;
            }
            Assert.That(asked, Is.GreaterThan(10), "The modifiers were not asked.");
        }

        [Test]
        public void SEL_04_ARandomMultiplierStaysARange()
        {
            var s = Rolled("C53"); Assert.That(s.SelectPending(s.State.dice.Take(2).Select(d => d.dieId).ToArray()), Is.True);
            Assert.That(s.PreviewSelectionRange().isRandom, Is.True);
        }

        [Test]
        public void SEL_05_DiceThatFindNoPlaceAreLeftOut()
        {
            var s = Rolled(); int capacity = s.State.stage.capacity; string[] all = s.State.dice.Select(d => d.dieId).ToArray(); Assert.That(all.Length, Is.GreaterThanOrEqualTo(capacity));
            s = Edit(s, x => x.debugCapacityOverride = x.stage.capacity = 2); Assert.That(s.SelectPending(all), Is.True);
            Assert.That(s.PreviewSelectionSnapshot().dice.Select(d => d.dieId), Is.EqualTo(all.Take(2)));
            Assert.That(s.PreviewSelectionSnapshot().poolDice.Select(d => d.dieId), Is.EquivalentTo(all.Skip(2)));
        }

        [Test]
        public void SEL_06_NothingSelectedIsTheOldPreview()
        {
            var s = Rolled(); Assert.That(s.PreviewSelectionSnapshot(), Is.Null); Assert.That(s.PreviewSelectionRange(), Is.Null);
            Lock(s, s.State.dice[0].dieId, s.State.dice[2].dieId);
            Assert.That(Text(s.PreviewSelectionRange()), Is.EqualTo(Text(s.PreviewScoreRange()))); Assert.That(Text(s.PreviewSelectionSnapshot()), Is.EqualTo(Text(s.PreviewSnapshot())));
        }

        [Test]
        public void SEL_07_ASelectionIsReplacedWholeOrNotAtAll()
        {
            var s = New(); Do(s, CommandKind.StartStage); string[] ids = s.State.dice.Select(d => d.dieId).ToArray();
            Assert.That(s.SelectPending(new[] { ids[0] }), Is.False, "Before the first roll nothing can be selected.");
            Do(s, CommandKind.Roll); Lock(s, ids[0]);
            Assert.That(s.SelectPending(new[] { ids[3], ids[1] }), Is.True); Assert.That(s.PendingIds, Is.EqualTo(new[] { ids[3], ids[1] }));
            foreach (var bad in new[] { new[] { ids[2], ids[0] }, new[] { ids[2], ids[2] }, new[] { "nobody" }, null })
            { Assert.That(s.SelectPending(bad), Is.False); Assert.That(s.PendingIds, Is.EqualTo(new[] { ids[3], ids[1] })); }
            Assert.That(s.SelectPending(new[] { ids[1], ids[3], ids[2] }), Is.True); Assert.That(s.PendingIds, Is.EqualTo(new[] { ids[1], ids[3], ids[2] }));
            Assert.That(s.SelectPending(new string[0]), Is.True); Assert.That(s.PendingIds, Is.Empty);
        }

        /// <summary>V2: the interface's 重掷 with dice in the tray sends ConfirmLocks and then Roll (or Submit). Dragging dice in
        /// (SelectPending) and clicking them (TogglePending) lead to the same run, character for character.</summary>
        [TestCase(CommandKind.Roll)]
        [TestCase(CommandKind.Submit)]
        public void SEL_08_DraggedAndClickedDiceMakeTheSameRun(CommandKind then)
        {
            // Both from one rolled hand: a run's id is random and part of every state hash.
            var state = Rolled("C53", "C02").State; string[] ids = state.dice.Select(d => d.dieId).ToArray();
            GameSession Play(bool dragged)
            {
                var s = new GameSession(cfg, new CountingStore(), state);
                if (dragged) { s.SelectPending(new[] { ids[0] }); s.SelectPending(new[] { ids[2], ids[0] }); }
                else { s.TogglePending(ids[2]); s.TogglePending(ids[0]); }
                Do(s, CommandKind.ConfirmLocks, c => { c.commandId = "lock"; c.dieIds = s.PendingIds; }); Do(s, then, c => c.commandId = "then"); return s;
            }
            string a = Text(Play(true).State), b = Text(Play(false).State);
            Assert.That(a, Does.Contain("\"then\""));
            Assert.That(a, Is.EqualTo(b));
        }
    }
}
