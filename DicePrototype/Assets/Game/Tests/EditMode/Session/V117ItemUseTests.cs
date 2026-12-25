using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// p1.1.7: GameSession.ItemUseError and ItemUseErrorIn, the read-only "can this item be used now" of the interface. Every
    /// answer is checked against the command on the same state (UseItem with legal targets; UnlockDie for the key ring), and
    /// against the serialized state, which must not change by one character.
    /// </summary>
    public sealed class V117ItemUseTests : SessionTestSupport
    {
        private const string WrongPhase = "当前阶段不能执行此操作。", Missing = "道具不存在或已使用。", TwoDice = "请选 2 颗骰池里的骰子并各选一个点数。", NoRoll = "本手不能再掷了。", SmallPool = "骰池里至少要有 2 颗没锁定的骰子。";
        private static readonly string[] Items = Enumerable.Range(1, 13).Select(i => "I" + i.ToString("00")).ToArray();

        private sealed class CountingStore : ISaveStore { public int Saves; public void Save(RunState snapshot) { Saves++; } }
        private static string Text(RunState state)
        {
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.ToJson(state);
#else
            return System.Text.Json.JsonSerializer.Serialize(state, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }

        // ---- the situations: a debug run that holds one of each of the 13 items ----

        private void HoldAll(RunState x) { x.inventory.Clear(); foreach (string id in Items) AddItem(x, id); }
        private GameSession First(params string[] cards) { var s = Edit(New(), x => { Equip(x, cards); HoldAll(x); }); Do(s, CommandKind.StartStage); return s; }
        /// <summary>The first boss stage with this modifier, before its first roll.</summary>
        private GameSession Boss(string modifierId, params string[] cards)
        {
            var s = Edit(Shop(), x =>
            {
                var def = cfg.stages[1]; x.stage.stageIndex = 1; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, 1); x.stage.score = x.stage.target;
                x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
                x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
                x.cycles[0].modifierId = modifierId; Equip(x, cards); HoldAll(x);
            });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); Assert.That(s.CurrentModifierId, Is.EqualTo(modifierId)); return s;
        }
        /// <summary>Rolls once and locks the first dice; then the edit.</summary>
        private GameSession Rolled(GameSession s, int locked, Action<RunState> edit = null)
        {
            Do(s, CommandKind.Roll); if (locked > 0) Lock(s, s.State.dice.Take(locked).Select(d => d.dieId).ToArray());
            return edit == null ? s : Edit(s, edit);
        }
        private static FaceState FirstLockedFace(RunState x) { var r = x.hand.currentResults.First(y => y.dieId == x.hand.orderedLockedIds[0]); return x.dice.First(d => d.dieId == r.dieId).faces.First(f => f.faceId == r.currentFaceId); }

        private GameSession Situation(string name)
        {
            switch (name)
            {
                case "first roll": return First();
                case "rolled": return Rolled(First(), 0);
                case "two locked": return Rolled(First(), 2, x => FirstLockedFace(x).isGold = false);
                case "four locked": return Rolled(First(), 4);
                case "all locked": return Rolled(First(), 5);
                case "no roll left": return Rolled(First(), 2, x => x.hand.rollsRemaining = 0);
                case "C154": return Rolled(First("C154"), 2);
                case "all in use": return Rolled(First(), 2, x => { x.hand.redWave = x.hand.largeBuff = x.hand.smallBuff = x.hand.doubleScore = true; FirstLockedFace(x).isGold = true; x.debugCapacityOverride = x.stage.capacity = cfg.debug.maxSubmitCapacity; });
                case "blue wave": return Rolled(First(), 2, x => x.hand.blueWave = true);
                case "no 1 and no 6": return Edit(First(), x => { foreach (var f in x.dice.SelectMany(d => d.faces)) f.permanentPip = Math.Max(2, Math.Min(5, f.permanentPip)); });
                case "dice full": return Edit(First(), x => { while (x.dice.Count < cfg.debug.maxDice) { var d = DiceFactory.CreateStandard(cfg, x.nextDieSerial++, "stage_temporary", x.stage.stageId); x.dice.Add(d); x.hand.currentResults.Add(new DieHandState { dieId = d.dieId }); } });
                case "boss": return Boss("B12");
                case "boss lifted": { var s = Boss("B12"); string id = Held(s, "I08"); Do(s, CommandKind.UseItem, c => c.itemInstanceId = id); return Edit(s, x => AddItem(x, "I08")); }
                case "boss rolled": return Rolled(Boss("B12"), 2, x => x.gold = cfg.Modifier("B12").amount);
                case "toll short": return Rolled(Boss("B12"), 2, x => x.gold = cfg.Modifier("B12").amount - 1);
                case "no items": return Boss("B02");
                case "no items, locked": return Rolled(Boss("B02"), 2);
                default: throw new ArgumentException(name);
            }
        }
        private static readonly string[] Situations = { "first roll", "rolled", "two locked", "four locked", "all locked", "no roll left", "C154", "all in use", "blue wave", "no 1 and no 6", "dice full", "boss", "boss lifted", "boss rolled", "toll short", "no items", "no items, locked" };
        private static string Held(GameSession s, string item) => s.State.inventory.First(i => i.contentId == item).instanceId;

        /// <summary>What the query says of the item; the command on the same state must say the same.</summary>
        private string Ask(GameSession session, string item)
        {
            var store = new CountingStore(); var s = new GameSession(cfg, store, session.State); string id = Held(s, item), before = Text(s.State); var view = s.State;
            string said = s.ItemUseErrorIn(view, id); Assert.That(s.ItemUseError(id), Is.EqualTo(said), item);
            Assert.That(Text(view), Is.EqualTo(before), item + ": the view"); Assert.That(Text(s.State), Is.EqualTo(before), item + ": the run"); Assert.That(store.Saves, Is.Zero, item);
            Assert.That(said, Is.Null.Or.Not.Empty, item);

            var c = Command(s, item == "I13" ? CommandKind.UnlockDie : CommandKind.UseItem);
            if (item == "I13") c.targetDieId = view.hand.orderedLockedIds.FirstOrDefault() ?? view.dice[0].dieId;
            else c.itemInstanceId = id;
            if (item == "I03") { c.dieIds = view.dice.Select(d => d.dieId).OrderBy(d => view.hand.orderedLockedIds.Contains(d)).Take(2).ToArray(); c.targetPips = new[] { 1, 6 }; }
            var result = s.Execute(c);
            Assert.That(result.accepted, Is.EqualTo(said == null), item + ": the query said \"" + said + "\", the command \"" + result.error + "\"");
            if (item != "I13" && said != null) Assert.That(result.error, Is.EqualTo(said), item);
            return said;
        }

        // ---- every item: usable once, refused once, with the words of the command ----

        [TestCase("I01", "two locked", null)]
        [TestCase("I01", "rolled", "红色浪潮需要先锁定至少 1 颗骰子。")]
        [TestCase("I01", "all in use", "本手红色浪潮已经生效。")]
        [TestCase("I01", "blue wave", "本手蓝色浪潮已经生效，不能再用红色浪潮。")]
        [TestCase("I02", "first roll", null)]
        [TestCase("I02", "rolled", "临时骰子在本手第一次掷骰前才能用。")]
        [TestCase("I03", "first roll", null)]
        [TestCase("I03", "two locked", null)]
        [TestCase("I03", "boss rolled", null)]
        [TestCase("I03", "four locked", SmallPool)]
        [TestCase("I03", "all locked", SmallPool)]
        [TestCase("I03", "no roll left", NoRoll)]
        [TestCase("I03", "toll short", "首领减益“过路费”：金币不足 {toll}，不能再投。")]
        [TestCase("I04", "first roll", null)]
        [TestCase("I04", "all in use", "本手大数多来已经生效。")]
        [TestCase("I04", "no 1 and no 6", GameSession.NoHighestFace)]
        [TestCase("I04", "no roll left", GameSession.NoHighestFace)]
        [TestCase("I05", "first roll", null)]
        [TestCase("I05", "all in use", "本手小数多来已经生效。")]
        [TestCase("I05", "all locked", "需要骰池里有带 1 点面的骰子，且本手还能掷。")]
        [TestCase("I06", "no roll left", null)]
        [TestCase("I06", "no items", GameSession.ItemsForbidden)]
        [TestCase("I07", "all locked", null)]
        [TestCase("I07", "no items, locked", GameSession.ItemsForbidden)]
        [TestCase("I08", "boss", null)]
        [TestCase("I08", "no items", null)]
        [TestCase("I08", "first roll", "破咒符只能在首领关第一次掷骰前、减益仍生效时使用。")]
        [TestCase("I08", "boss lifted", "破咒符只能在首领关第一次掷骰前、减益仍生效时使用。")]
        [TestCase("I08", "no items, locked", "破咒符只能在首领关第一次掷骰前、减益仍生效时使用。")]
        [TestCase("I09", "first roll", null)]
        [TestCase("I09", "all in use", "本手灵光一闪已经生效。")]
        [TestCase("I10", "two locked", null)]
        [TestCase("I10", "first roll", "蓝色浪潮需要先锁定至少 1 颗骰子。")]
        [TestCase("I10", "blue wave", "本手蓝色浪潮已经生效。")]
        [TestCase("I10", "all in use", "本手红色浪潮已经生效，不能再用蓝色浪潮。")]
        [TestCase("I11", "two locked", null)]
        [TestCase("I11", "rolled", "点金笔需要先锁定至少 1 颗骰子。")]
        [TestCase("I11", "all in use", "第 1 颗锁定骰子朝上的面已经是黄金面。")]
        [TestCase("I12", "first roll", null)]
        [TestCase("I12", "all in use", "提交栏已经是最多的 {capacity} 格。")]
        [TestCase("I13", "no roll left", null)]
        [TestCase("I13", "C154", null)]
        [TestCase("I13", "first roll", GameSession.UnlockNeedsResults)]
        [TestCase("I13", "rolled", GameSession.UnlockTargetInvalid)]
        [TestCase("I13", "no items, locked", GameSession.ItemsForbidden)]
        public void V117_EachItemSaysWhyItCannotBeUsed(string item, string situation, string expected)
        {
            expected = expected?.Replace("{toll}", cfg.Modifier("B12").amount.ToString()).Replace("{capacity}", cfg.debug.maxSubmitCapacity.ToString());
            Assert.That(Ask(Situation(situation), item), Is.EqualTo(expected));
        }

        /// <summary>All 13 items in all situations: the query and the command agree, and no item is always or never usable.</summary>
        [Test] public void V117_TheQueryAndTheCommandAgreeOnEveryItemInEverySituation()
        {
            var usable = new HashSet<string>(); var refused = new HashSet<string>(); int asked = 0;
            foreach (string name in Situations)
            {
                var s = Situation(name);
                foreach (string item in Items) { (Ask(s, item) == null ? usable : refused).Add(item); asked++; }
            }
            Assert.That(asked, Is.EqualTo(17 * 13)); Assert.That(usable, Is.EquivalentTo(Items)); Assert.That(refused, Is.EquivalentTo(Items));
        }

        // ---- the edges ----

        [Test] public void V117_TemporaryDiceOfANormalRunHaveTheirOwnCap()
        {
            foreach (int held in new[] { 0, 2, 3 })
            {
                string item = null; var s = EditNormal(New(), x => item = AddItem(x, "I02")); Do(s, CommandKind.StartStage);
                s = EditNormal(s, x => { for (int i = 0; i < held; i++) { var d = DiceFactory.CreateStandard(cfg, x.nextDieSerial++, "stage_temporary", x.stage.stageId); x.dice.Add(d); x.hand.currentResults.Add(new DieHandState { dieId = d.dieId }); } });
                int cap = ControllerRules.TemporaryDiceCap(cfg, s.State.controllers); Assert.That(cap, Is.EqualTo(3));
                Assert.That(Ask(s, "I02"), Is.EqualTo(held < cap ? null : $"骰子已到上限（临时骰最多 {cap} 颗，总数最多 {cfg.maxActiveDice} 颗）。"));
            }
            Assert.That(Ask(Situation("dice full"), "I02"), Is.EqualTo($"骰子已到上限（总数最多 {cfg.debug.maxDice} 颗）。"));
        }

        /// <summary>Bare hands lets the talisman through and nothing else. The free unlock of C154 still works there, but not by
        /// spending the key ring, so the key ring answers that it is forbidden.</summary>
        [Test] public void V117_UnderBareHandsOnlyTheTalismanIsLeft()
        {
            var s = Situation("no items"); Assert.That(Items.Where(i => Ask(s, i) == null), Is.EqualTo(new[] { "I08" }));
            s = Rolled(Boss("B02", "C154"), 2); string key = Held(s, "I13"); Assert.That(s.UnlockQuote().available, Is.True); Assert.That(s.UnlockQuote().sourceId, Is.EqualTo("C154"));
            Assert.That(s.ItemUseError(key), Is.EqualTo(GameSession.ItemsForbidden)); Assert.That(s.ItemUseErrorIn(s.State, key), Is.EqualTo(GameSession.ItemsForbidden));
        }

        /// <summary>The key ring answers what the unlock quote answers, not the refusal of UseItem.</summary>
        [Test] public void V117_TheKeyRingAnswersForTheUnlock()
        {
            foreach (string name in Situations.Where(n => !n.StartsWith("no items", StringComparison.Ordinal)))
            {
                var s = Situation(name); string key = Held(s, "I13"); var quote = s.UnlockQuoteIn(s.State);
                Assert.That(s.ItemUseError(key), Is.EqualTo(quote.available ? null : quote.error), name);
                var c = Command(s, CommandKind.UseItem); c.itemInstanceId = key; Assert.That(s.Execute(c).error, Is.EqualTo(GameSession.KeyRingUsesUnlock), name);
            }
        }

        [Test] public void V117_OutsideAStageThereIsAReasonAndNoException()
        {
            var none = new GameSession(cfg, new MemorySaveStore()); Assert.That(none.ItemUseError("ITEM_00001"), Is.EqualTo("请先新建挑战。")); Assert.That(none.ItemUseErrorIn(null, "ITEM_00001"), Is.EqualTo("请先新建挑战。")); Assert.That(none.ItemUseErrorIn(null, null), Is.EqualTo("请先新建挑战。"));
            var preview = Edit(New(), HoldAll); var shop = Edit(Shop(), HoldAll);
            var settled = Selecting(new[] { 4, 4, 4, 4, 4 }, new[] { "red", "red", "red", "red", "red" }); settled = Edit(settled, HoldAll); Do(settled, CommandKind.Submit); Do(settled, CommandKind.EndStage);
            Assert.That(new[] { preview, shop, settled }.Select(s => s.State.phase), Is.EqualTo(new[] { "StagePreview", "Shop", "StageSettlement" }));
            foreach (var s in new[] { preview, shop, settled })
                foreach (string item in Items)
                {
                    string id = Held(s, item), before = Text(s.State); Assert.That(s.ItemUseError(id), Is.EqualTo(WrongPhase), item); Assert.That(s.ItemUseErrorIn(s.State, id), Is.EqualTo(WrongPhase), item); Assert.That(Text(s.State), Is.EqualTo(before));
                    var c = Command(s, CommandKind.UseItem); c.itemInstanceId = id; Assert.That(s.Execute(c).error, Is.EqualTo(WrongPhase), item);
                }
            var stage = First();
            foreach (string id in new[] { "ITEM_99999", "", null })
            {
                Assert.That(stage.ItemUseError(id), Is.EqualTo(Missing)); Assert.That(stage.ItemUseErrorIn(stage.State, id), Is.EqualTo(Missing));
                var c = Command(stage, CommandKind.UseItem); c.itemInstanceId = id; Assert.That(stage.Execute(c).error, Is.EqualTo(Missing));
            }
        }

        /// <summary>Dice selected but not locked: the running session refuses every item in the words of the command; a detached
        /// view has no selection.</summary>
        [Test] public void V117_ASelectionThatIsNotLockedComesFirst()
        {
            var s = Situation("two locked"); string die = s.State.dice[4].dieId; Assert.That(s.TogglePending(die), Is.True);
            foreach (string item in Items)
            {
                string id = Held(s, item); var c = Command(s, CommandKind.UseItem); c.itemInstanceId = id; string error = s.Execute(c).error;
                Assert.That(error, Is.EqualTo("先锁定选中的骰子，或取消选择。")); Assert.That(s.ItemUseError(id), Is.EqualTo(error), item);
            }
            Assert.That(s.PendingIds, Is.EqualTo(new[] { die })); Assert.That(s.ItemUseErrorIn(s.State, Held(s, "I09")), Is.Null);
            s.ClearPending(); Assert.That(s.ItemUseError(Held(s, "I09")), Is.Null);
        }

        /// <summary>The targets of the remote stay with the command and are looked at first, as before.</summary>
        [Test] public void V117_TheTargetsOfTheRemoteAreStillCheckedByTheCommandFirst()
        {
            var s = Situation("no roll left"); string id = Held(s, "I03"); var pool = s.State.dice.Skip(2).Select(d => d.dieId).ToArray();
            string Refused(string[] dice, params int[] pips) { var c = Command(s, CommandKind.UseItem); c.itemInstanceId = id; c.dieIds = dice; c.targetPips = pips; return s.Execute(c).error; }
            Assert.That(Refused(null), Is.EqualTo(TwoDice)); Assert.That(Refused(new[] { pool[0], pool[0] }, 1, 1), Is.EqualTo(TwoDice)); Assert.That(Refused(new[] { "D001", pool[0] }, 1, 1), Is.EqualTo(TwoDice), "a locked die");
            Assert.That(Refused(new[] { pool[0], pool[1] }, 1, 7), Is.EqualTo("目标点数必须为1至6。")); Assert.That(Refused(new[] { pool[0], pool[1] }, 1, 6), Is.EqualTo(NoRoll)); Assert.That(s.ItemUseError(id), Is.EqualTo(NoRoll));
            // Fewer than two dice in the pool is said first, whatever the targets are.
            s = Situation("four locked"); id = Held(s, "I03"); string left = s.State.dice[4].dieId;
            foreach (string[] dice in new[] { null, new[] { left, left }, new[] { "D001", left }, new[] { "D001", "D002" } }) Assert.That(Refused(dice, 1, 9), Is.EqualTo(SmallPool));
            Assert.That(s.ItemUseError(id), Is.EqualTo(SmallPool)); Assert.That(s.State.inventory.Count, Is.EqualTo(Items.Length));
        }
    }
}
