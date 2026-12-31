using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.6 work package W7d (docs/specs/v116/briefs/W7D_NEWRUN_NUMBERS_DEBUG.md; acceptance W7D-1, W7D-3; DEV_PLAN S02,
    /// S05; RULES_DELTA 9.3): what the new-run panel says about the starting sets and their ladders (NewRunView116). Every
    /// state is the formal record's answer - the other sets open with the standard set's first clear, each set climbs its
    /// own ladder, the endless record is per set and tier - and a set's dice, start cards and budgets are the session's own
    /// new run of that set, checked here face by face against the configuration. Pure logic; runs in the .NET host too.
    /// </summary>
    public sealed class V116NewRunViewTests
    {
        private GameConfig cfg;
        private string folder;
        [SetUp] public void Setup()
        {
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate();
            folder = Path.Combine(Path.GetTempPath(), "dicecraft-w7d-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
        }
        [TearDown] public void Teardown() { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        private FormalRecordStore Store() => new FormalRecordStore(Path.Combine(folder, FormalRecordStore.FileName));
        private static RunState Won(string set, string difficulty) => new RunState { runId = "w7d", startingSetId = set, difficultyId = difficulty, phase = "RunWon", highestHandScore = "100" };
        private string Tier(int n) => cfg.difficulties[n - 1].displayName;
        private string Set(string id) => cfg.StartingSet(id).displayName;

        /// <summary>W7D-3 (9.3-a, Q9): before the standard set clears a tier only it is open; the others say how they open.</summary>
        [Test] public void W7D_3_ANewPlayerHasTheStandardSetAndItsFirstTier()
        {
            var store = Store();
            var sets = NewRunView116.Sets(cfg, store, "std");
            Assert.That(sets.Select(s => s.id), Is.EqualTo(GameConfig.StartingSetIds), "the configuration's seven sets in order");
            Assert.That(sets.Select(s => s.name), Is.EqualTo(cfg.startingSets.Select(s => s.displayName)));
            Assert.That(sets.Select(s => s.text), Is.EqualTo(cfg.startingSets.Select(s => s.shortText)));
            Assert.That((sets[0].unlocked, sets[0].state, sets[0].record, sets[0].highestUnlockedTier), Is.EqualTo((true, NewRunView116.SelectedMark, "已开到 " + Tier(1), 1)));
            foreach (var s in sets.Skip(1))
            {
                Assert.That((s.unlocked, s.state, s.highestUnlockedTier), Is.EqualTo((false, NewRunView116.ClosedWord, 0)), s.id);
                Assert.That(s.record, Is.EqualTo(Set("std") + "通关任一档后开放"), s.id);
                Assert.That(NewRunView116.Ladder(cfg, store, s.id).All(t => !t.unlocked && t.state == "骰组未开放"), Is.True, s.id);
            }
            var ladder = NewRunView116.Ladder(cfg, store, "std");
            Assert.That(ladder.Select(t => t.state), Is.EqualTo(new[] { NewRunView116.OpenWord, "通关" + Tier(1) + "后解锁", "通关" + Tier(2) + "后解锁", "通关" + Tier(3) + "后解锁", "通关" + Tier(4) + "后解锁" }));
            Assert.That(ladder.Select(t => t.unlocked), Is.EqualTo(new[] { true, false, false, false, false }));
            Assert.That(ladder.All(t => t.endlessText == NewRunView116.NoEndless), Is.True);
            Assert.That(NewRunView116.MenuCleared(cfg, store, "std"), Is.Empty);
        }

        /// <summary>W7D-3 (9.3-a, 9.3-b): a standard first-tier win opens the others; each then climbs its own ladder.</summary>
        [Test] public void W7D_3_EverySetClimbsItsOwnLadderOnceTheStandardSetClearsATier()
        {
            var store = Store();
            Assert.That(store.NoteRun(Won("std", "D1")), Is.True);
            var sets = NewRunView116.Sets(cfg, store, "red");
            Assert.That(sets.All(s => s.unlocked), Is.True, "every set is open");
            Assert.That(sets.Single(s => s.id == "std").record, Is.EqualTo("最高通关 " + Tier(1) + " · 已开到 " + Tier(2)));
            Assert.That(sets.Single(s => s.id == "red").state, Is.EqualTo(NewRunView116.SelectedMark));
            Assert.That(sets.Single(s => s.id == "std").state, Is.EqualTo(NewRunView116.OpenWord));
            Assert.That(sets.Where(s => s.id != "std").All(s => s.record == "已开到 " + Tier(1)), Is.True);
            Assert.That(NewRunView116.Ladder(cfg, store, "std").Select(t => t.state), Is.EqualTo(new[] { NewRunView116.ClearedWord, NewRunView116.OpenWord, "通关" + Tier(2) + "后解锁", "通关" + Tier(3) + "后解锁", "通关" + Tier(4) + "后解锁" }));
            Assert.That(NewRunView116.Ladder(cfg, store, "red").Select(t => t.unlocked), Is.EqualTo(new[] { true, false, false, false, false }), "the red set starts at its own first tier");
            // A red second-tier clear is not possible before its first; a red first-tier win opens red's second tier only.
            Assert.That(store.NoteRun(Won("red", "D1")), Is.True);
            Assert.That(NewRunView116.Ladder(cfg, store, "red").Select(t => t.unlocked), Is.EqualTo(new[] { true, true, false, false, false }));
            Assert.That(NewRunView116.Ladder(cfg, store, "pairs").Select(t => t.unlocked), Is.EqualTo(new[] { true, false, false, false, false }));
            Assert.That(NewRunView116.Ladder(cfg, store, "std").Select(t => t.unlocked), Is.EqualTo(new[] { true, true, false, false, false }));
            Assert.That(NewRunView116.Set(cfg, store, "red", "std").record, Is.EqualTo("最高通关 " + Tier(1) + " · 已开到 " + Tier(2)));
            // The menu and the unlock notice by the run's own set.
            Assert.That(NewRunView116.MenuCleared(cfg, store, "std"), Is.EqualTo(" · 最高通关 " + Tier(1)));
            Assert.That(NewRunView116.MenuCleared(cfg, store, "red"), Is.EqualTo(" · 最高通关 " + Tier(1) + "（" + Set("red") + "）"));
            Assert.That(NewRunView116.MenuCleared(cfg, store, "pairs"), Is.Empty);
            Assert.That(NewRunView116.UnlockNotice(cfg, "std", 1, true), Is.EqualTo(" · 已解锁 " + Tier(2) + " · 其余骰组已开放"));
            Assert.That(NewRunView116.UnlockNotice(cfg, "red", 1, false), Is.EqualTo(" · 已解锁 " + Set("red") + " " + Tier(2)));
            Assert.That(NewRunView116.UnlockNotice(cfg, "std", 5, false), Is.Empty, "nothing opens after the last tier");
        }

        /// <summary>W7D-1: each tier card carries the set's endless record at that tier and the final target in the Q12 text.</summary>
        [Test] public void W7D_1_TheLadderShowsTheEndlessRecordAndTheFinalTargetOfEachTier()
        {
            var store = Store();
            store.NoteRun(Won("std", "D1"));
            Assert.That(store.RaiseEndless("red", "D1", 7), Is.True);
            Assert.That(store.RaiseEndless("std", "D1", 2), Is.True);
            var red = NewRunView116.Ladder(cfg, store, "red");
            Assert.That(red[0].endlessText, Is.EqualTo("无尽最远 打过 7 关")); Assert.That(red[0].endless, Is.EqualTo(7));
            Assert.That(red.Skip(1).All(t => t.endlessText == NewRunView116.NoEndless), Is.True);
            Assert.That(NewRunView116.Ladder(cfg, store, "std")[0].endlessText, Is.EqualTo("无尽最远 打过 2 关"));
            for (int i = 0; i < cfg.difficulties.Length; i++)
            {
                var d = cfg.difficulties[i];
                Assert.That(red[i].finalTarget, Is.EqualTo("终关目标 " + PlayerNumberFormat.Exact(d.normalTargets[d.normalTargets.Length - 1])), d.id);
                Assert.That((red[i].name, red[i].text), Is.EqualTo((d.displayName, d.shortText)));
            }
            Assert.That(red.Select(t => t.finalTarget.Substring("终关目标 ".Length)), Is.EqualTo(new[] { "8,600 万", "1.4 亿", "2.6 亿", "4.3 亿", "18 亿" }), "the p1.1.6 curve");
        }

        /// <summary>W7D-1 (S01 seen from the panel): a set's dice, start cards, rolls, slots are the session's new run of it,
        /// face by face the configuration's set.</summary>
        [Test] public void W7D_1_EachSetsPreviewIsTheSessionsNewRunOfThatSet()
        {
            foreach (var set in cfg.startingSets)
            {
                var start = NewRunView116.Preview(cfg, set.id);
                Assert.That(start.setId, Is.EqualTo(set.id));
                Assert.That(start.dice.Length, Is.EqualTo(set.dice.Length), set.id);
                for (int i = 0; i < set.dice.Length; i++)
                {
                    // v1.1.7 (RULES_DELTA v117 4, 4-c; T-104): eight faces E01..E08 in the eight-sided set, the gold 6 of the golden set.
                    bool oct = set.id == "oct"; Assert.That(start.dice[i].faces.Length, Is.EqualTo(oct ? 8 : 6), set.id);
                    for (int f = 0; f < start.dice[i].faces.Length; f++)
                    {
                        var face = start.dice[i].faces[f];
                        Assert.That((face.faceId, face.permanentPip, face.baseColor, face.isGold, start.dice[i].isGlass),
                            Is.EqualTo(((oct ? "E0" : "F0") + (f + 1), set.dice[i].faces[f].pipValue, set.dice[i].faces[f].colorId, set.id == "gold" && f == 5, false)), set.id + " die " + i + " face " + f);
                    }
                }
                Assert.That(start.trait?.definitionId ?? "", Is.EqualTo(set.traitControllerId), set.id);
                Assert.That(start.startCards.Select(c => c.definitionId), Is.EqualTo(set.startControllerIds ?? Array.Empty<string>()), set.id);
                Assert.That(start.startCards.All(c => c.star == 1 && c.Enchantments().Length == 0), Is.True, set.id);
                Assert.That(start.rolls, Is.EqualTo(cfg.totalRollsPerHand + set.rollsPerHandDelta), set.id);
                Assert.That((start.submissions, start.gold), Is.EqualTo((cfg.submissionsPerStage, (long)cfg.initialGold)), set.id);
                Assert.That((start.slots, start.maxSlots), Is.EqualTo((set.initialControllerSlots, set.maxOrdinaryControllerSlots)), set.id);
                Assert.That(start.DiceLine, Is.EqualTo("初始 " + set.dice.Length + " 颗骰子"));
                Assert.That(NewRunView116.RulesText(start), Is.EqualTo("每手最多掷 " + start.rolls + " 次 · 每关 " + start.submissions + " 次提交 · 起始金币 " + start.gold
                    + "\n卡牌栏位开局 " + set.initialControllerSlots + " 个，最多 " + set.maxOrdinaryControllerSlots + " 个"
                    + (set.id == "ladder" ? " · 提交栏 6 格，多 1 格" : " · 提交栏 5 格"))); // v1.2 (RULES_DELTA v12 4, 6-b; T-219)
            }
            // v1.1.7 (RULES_DELTA v117 4-d; T-104): no set gives a card or a roll any more; what the panel says of one that does is
            // tried on a set changed here.
            Assert.That(cfg.startingSets.Select(s => NewRunView116.Preview(cfg, s.id).rolls), Is.All.EqualTo(3));
            Assert.That(NewRunView116.Preview(cfg, "elite").maxSlots, Is.EqualTo(4), "精兵: four slots at most (T-235)"); Assert.That(NewRunView116.Preview(cfg, "elite").DiceLine, Is.EqualTo("初始 3 颗骰子"));
            Assert.That(cfg.startingSets.All(s => NewRunView116.Set(cfg, Store(), s.id, "std").startCards == ""), Is.True);
            cfg.StartingSet("pairs").rollsPerHandDelta = 1; cfg.StartingSet("pairs").startControllerIds = new[] { "C83", "C70" };
            Assert.That(NewRunView116.Preview(cfg, "pairs").rolls, Is.EqualTo(4), "one roll more");
            Assert.That(NewRunView116.Preview(cfg, "pairs").startCards.Select(c => c.definitionId), Is.EqualTo(new[] { "C83", "C70" }));
            Assert.That(NewRunView116.Set(cfg, Store(), "pairs", "std").startCards, Is.EqualTo("开局卡：" + cfg.Controller("C83").displayName + "、" + cfg.Controller("C70").displayName));
        }
    }
}
