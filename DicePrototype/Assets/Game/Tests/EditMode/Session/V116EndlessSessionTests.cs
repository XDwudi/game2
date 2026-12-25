using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Work package M3 of p1.1.6 (docs/specs/v116/RULES_DELTA.md 10, 11, 12-c; briefs/M3_ENDLESS.md): endless mode in the
    /// session - entering it (E01, E02), its targets (E03), its bosses and loot (E04, E09), its end and the formal record's
    /// view of it (E06; the record itself in Presentation/V116EndlessRecordTests), the settings it reads and the limits it
    /// keeps, saves and the debug interface (10.2-f, 10.4-c, 12-c). The main line before entering is pinned in
    /// V116EndlessMainLineTests.
    /// </summary>
    public sealed partial class V116EndlessSessionTests : SessionTestSupport
    {
        // ---- helpers: a normal run played by edits (the scoring is not what these tests are about) ----------------------
        private GameSession Normal(GameSession s, Action<RunState> edit) => EditNormal(s, edit);
        /// <summary>The stage in progress reaches its target by an edit of the normal run (the records follow, as a hand would).</summary>
        private GameSession Qualified(GameSession s) => s.State.isDebug
            ? Edit(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; })
            : Normal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; if (x.submissionOrdinalGlobal == 0) x.submissionOrdinalGlobal = 1; });
        /// <summary>From the stage preview: the pressure challenge if asked, the stage started, reached, ended and settled.</summary>
        private GameSession Clear(GameSession s, bool risk = false)
        {
            Assert.That(s.State.phase, Is.EqualTo("StagePreview"));
            if (risk) Do(s, CommandKind.ChooseChallenge, c => c.risk = true);
            Do(s, CommandKind.StartStage); s = Qualified(s); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue); return s;
        }
        private static ShopOffer LootGold(GameSession s) => s.State.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold");
        /// <summary>From a shop: the boss loot cashed out when it is pending, then the next stage.</summary>
        private void Leave(GameSession s) { if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = LootGold(s).offerId); Do(s, CommandKind.LeaveShop); }
        private GameSession Start(uint seed, string difficulty = null, string set = null)
        {
            var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = difficulty; c.startingSetId = set; }); return s;
        }
        /// <summary>A normal run through stage 24 to the won state.</summary>
        private GameSession Won(uint seed, string difficulty = null)
        {
            var s = Start(seed, difficulty);
            for (int i = 0; i < 24; i++) { s = Clear(s); if (s.State.phase == "Shop") Leave(s); }
            Assert.That(s.State.phase, Is.EqualTo("RunWon")); Assert.That(s.State.isDebug, Is.False); return s;
        }
        /// <summary>A won normal run (edited in the won state first when asked) that has entered endless mode (in the shop after stage 24).</summary>
        private GameSession Endless(uint seed, string difficulty = null, Action<RunState> beforeEntering = null)
        {
            var s = Won(seed, difficulty); if (beforeEntering != null) s = Normal(s, beforeEntering); Do(s, CommandKind.EnterEndless); return s;
        }
        private static CommandReceipt LastReceipt(GameSession s, CommandKind kind) => s.State.processedReceipts.Last(r => r.command.kind == kind);
        private CommandResult Try(GameSession s, CommandKind kind, Action<SessionCommand> configure = null) { var c = Command(s, kind); configure?.Invoke(c); return s.Execute(c); }
        private GameSession Workspace(uint seed, string difficulty = null) => GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), Start(seed, difficulty).State);
        private static string Pick(IEnumerable<LootKindDefinition> kinds, int ticket) { foreach (var k in kinds) { ticket -= k.weight; if (ticket < 0) return k.id; } return null; }
        private string ExpectedTarget(RunState st, bool risk)
        {
            var slot = StageTable.At(cfg, st.stage.stageIndex); var t = StageTable.EndlessTargets(cfg, st.difficultyId, slot.endlessGroup);
            if (risk) return t.pressureChallengeTarget;
            if (!slot.IsBoss) return slot.stageKind == "pressure" ? t.pressureTarget : t.normalTarget;
            var m = cfg.Modifier(st.endlessGroups[slot.endlessGroup - 1].modifierId);
            return m.effects.Contains("TargetPercent") && !st.stage.modifierNullified ? ExactScoreMath.SaveDecimal(BigInteger.Parse(t.bossTarget) * m.amount / 100) : t.bossTarget;
        }

        // ---- E01, E02 (RULES_DELTA 10.1) ---------------------------------------------------------------------------------

        /// <summary>
        /// E01 (10.1-b, 10.1-c): "enter endless" is accepted only in the won state - refused with a reason in a stage preview,
        /// in a hand, after a failure and in practice - and until a new run starts: the won run waits (other commands are
        /// refused and change nothing, a reload keeps it), then enters, or a new run starts instead. A debug workspace that
        /// has won may enter too. Not entering draws nothing.
        /// </summary>
        [Test] public void V116_E01_EnteringIsAcceptedOnlyInTheWonStateAndWaitsUntilANewRun()
        {
            var fresh = Start(5);
            Assert.That(fresh.EnterEndlessError(), Is.EqualTo(GameSession.EndlessNeedsWin));
            Assert.That(Try(fresh, CommandKind.EnterEndless).error, Is.EqualTo(GameSession.EndlessNeedsWin), "stage preview");
            Do(fresh, CommandKind.StartStage);
            Assert.That(Try(fresh, CommandKind.EnterEndless).error, Is.EqualTo(GameSession.EndlessNeedsWin), "in a hand");
            var failed = Normal(fresh, x => { x.phase = "RunFailed"; x.failureReason = "SubmissionsExhausted"; x.hand = null; });
            Assert.That(Try(failed, CommandKind.EnterEndless).error, Is.EqualTo(GameSession.EndlessNeedsWin), "after a failure");

            var won = Won(6); var before = won.State; string hash = GameSession.StateHash(before);
            Assert.That(won.EnterEndlessError(), Is.Null);
            foreach (var kind in new[] { CommandKind.StartStage, CommandKind.LeaveShop, CommandKind.Continue, CommandKind.Roll, CommandKind.RefreshControllers })
                Assert.That(Try(won, kind).accepted, Is.False, kind.ToString());
            var after = won.State;
            Assert.That(GameSession.StateHash(after), Is.EqualTo(hash), "waiting changes nothing");
            Assert.That((after.stageRngState, after.shopRngState, after.effectRngState, after.diceRngState), Is.EqualTo((before.stageRngState, before.shopRngState, before.effectRngState, before.diceRngState)), "and draws nothing");
            Assert.That(after.endless || after.endlessGroups.Count > 0 || after.endlessEntryLoot.Length > 0, Is.False);
            Assert.That(won.CycleView().Max(v => v.stageIndex), Is.EqualTo(23), "the won state still shows the last cycle of the main line");

            var reloaded = new GameSession(cfg, new MemorySaveStore(), after);
            Assert.That(reloaded.EnterEndlessError(), Is.Null, "a reload keeps the choice");
            Do(reloaded, CommandKind.EnterEndless); Assert.That(reloaded.State.endless, Is.True); Assert.That(reloaded.State.phase, Is.EqualTo("Shop"));
            Assert.That(Try(reloaded, CommandKind.EnterEndless).error, Is.EqualTo(GameSession.EndlessNeedsWin), "only once");

            Do(won, CommandKind.NewRun, c => c.seed = 7);
            Assert.That(won.State.endless, Is.False); Assert.That(won.State.stage.stageIndex, Is.Zero);

            var practiceState = after.Clone(); practiceState.isDebug = true; practiceState.debugWorkspace = true; practiceState.sourceRunId = null;
            var practice = new GameSession(cfg, new MemorySaveStore(), practiceState);
            Assert.That(practice.EnterEndlessError(), Is.EqualTo(GameSession.EndlessNotInPractice));
            Assert.That(Try(practice, CommandKind.EnterEndless).error, Is.EqualTo(GameSession.EndlessNotInPractice));
            var debug = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), after);
            Do(debug, CommandKind.EnterEndless); Assert.That(debug.State.endless && debug.State.isDebug, Is.True, "a debug run may enter");
        }

        /// <summary>
        /// E02 (10.1-b, 10.3-c, 10.3-d): entering draws, from the stage stream and in this order, the kind of stage 24's loot
        /// (every kind but cycle 7's, by weight, in id order), group 1's boss modifier (one of the 30 of the pool) and group
        /// 1's loot kind (every kind but the one before); then the shop after stage 24 opens with that loot and the values of
        /// cycle 8; endless stage 1 follows it at group 1's normal target.
        /// </summary>
        [Test] public void V116_E02_EnteringDrawsStage24sLootThenGroupOneAndOpensTheShopBeforeEndlessStageOne()
        {
            var s = Won(11, "D2"); var before = s.State; string cycle7 = before.cycles[6].lootKind;
            var receipt = Do(s, CommandKind.EnterEndless).receipt; var st = s.State;
            Assert.That((st.phase, st.endless, st.endlessStage, st.stage.stageId, st.endlessGroups.Count, st.endlessStoppedAt), Is.EqualTo(("Shop", true, 0, "STAGE_24", 1, 0)));
            var stage = receipt.randomResults.Where(x => x.stream == "stage").ToArray();
            Assert.That(stage.Length, Is.EqualTo(3));
            Assert.That(receipt.randomResults.Take(3).All(x => x.stream == "stage"), Is.True, "the stage stream draws before the shop");
            var rng = new GameRng(before.stageRngState);
            var entryKinds = cfg.lootKinds.Where(k => k.id != cycle7).OrderBy(k => k.id, StringComparer.Ordinal).ToArray();
            int t0 = rng.NextIndex(entryKinds.Sum(k => k.weight));
            Assert.That((stage[0].kind, stage[0].sourceId, stage[0].range, stage[0].rawTicket, stage[0].appliedValue), Is.EqualTo(("LootKind", "ENDLESS_ENTRY", entryKinds.Sum(k => k.weight), t0, Pick(entryKinds, t0))));
            Assert.That(st.endlessEntryLoot, Is.EqualTo(Pick(entryKinds, t0))); Assert.That(st.endlessEntryLoot, Is.Not.EqualTo(cycle7));
            var pool = StageTable.EndlessModifierPool(cfg);
            Assert.That(pool.Length, Is.EqualTo(30)); Assert.That(pool.Any(m => m.id == "B31"), Is.False); Assert.That(pool.Select(m => m.id), Is.Ordered.Using((IComparer<string>)StringComparer.Ordinal));
            int t1 = rng.NextIndex(30);
            Assert.That((stage[1].kind, stage[1].sourceId, stage[1].range, stage[1].appliedValue), Is.EqualTo(("BossModifier", "ENDLESS_GROUP_1", 30, pool[t1].id)));
            var groupKinds = cfg.lootKinds.Where(k => k.id != st.endlessEntryLoot).OrderBy(k => k.id, StringComparer.Ordinal).ToArray();
            int t2 = rng.NextIndex(groupKinds.Sum(k => k.weight));
            Assert.That((stage[2].kind, stage[2].sourceId, stage[2].appliedValue), Is.EqualTo(("LootKind", "ENDLESS_GROUP_1", Pick(groupKinds, t2))));
            Assert.That((st.endlessGroups[0].modifierId, st.endlessGroups[0].lootKind), Is.EqualTo((pool[t1].id, Pick(groupKinds, t2))));
            Assert.That(st.stageRngState, Is.EqualTo(rng.State));
            Assert.That(receipt.effects.Select(e => e.kind).Take(2), Is.EqualTo(new[] { GameSession.EndlessEnteredEffect, GameSession.EndlessGroupPlannedEffect }));
            // The shop after stage 24: its loot, cycle 8's values (10.2-f).
            Assert.That(st.shop.groups.Single(g => g.groupId == "LOOT").kind, Is.EqualTo(st.endlessEntryLoot));
            Assert.That(s.ShopCycleIn(st), Is.EqualTo(8));
            foreach (var o in st.shop.offers.Where(o => o.category == "controller" && o.controller != null))
            {
                var step = cfg.growthCatchupPerCycle; int unit = ControllerRules.IsGrowthAdditive(o.contentId) ? step.additive : ControllerRules.IsGrowthMultiplier(o.contentId) ? step.multiplier : ControllerRules.IsGrowthBase(o.contentId) ? step.@base : 0;
                Assert.That(o.controller.state.growthCatchup, Is.EqualTo(7L * unit), o.contentId + ": a card offered after stage 24 carries cycle 8's catch-up");
            }
            // Endless stage 1.
            Leave(s); var p = s.State;
            Assert.That((p.phase, p.stage.stageId, p.stage.stageIndex, p.endlessStage, p.stage.stageKind, p.stage.modifierId), Is.EqualTo(("StagePreview", "ENDLESS_001", 24, 1, "normal", "")));
            Assert.That(p.stage.target, Is.EqualTo(StageTable.EndlessTargets(cfg, "D2", 1).normalTarget)); Assert.That(p.stage.reward, Is.EqualTo(cfg.stages[21].normalReward));
            var view = s.CycleView();
            Assert.That(view.Select(v => v.stageIndex + ":" + v.stageKind), Is.EqualTo(new[] { "24:normal", "25:pressure", "26:boss" }));
            Assert.That(view[2].modifierId, Is.EqualTo(p.endlessGroups[0].modifierId)); Assert.That(view[2].lootKind, Is.EqualTo(p.endlessGroups[0].lootKind));
            Assert.That(view[1].riskTarget, Is.EqualTo(StageTable.EndlessTargets(cfg, "D2", 1).pressureChallengeTarget));
        }

        /// <summary>10.1-b, 10.3-d: stage 24's loot is never cycle 7's kind, whatever that kind is (the diamond upgrade
        /// included), and the ticket's range is the weight of every other kind.</summary>
        [Test] public void V116_E02_Stage24sLootIsNeverCycleSevensKind()
        {
            var won = Won(13);
            foreach (var kind in cfg.lootKinds)
            {
                var s = Normal(won, x => x.cycles[6].lootKind = kind.id);
                var receipt = Do(s, CommandKind.EnterEndless).receipt; var first = receipt.randomResults.First();
                Assert.That(first.range, Is.EqualTo(cfg.lootKinds.Sum(k => k.weight) - kind.weight), kind.id);
                Assert.That(s.State.endlessEntryLoot, Is.Not.EqualTo(kind.id), kind.id);
            }
        }

        // ---- E03 (RULES_DELTA 10.2) ---------------------------------------------------------------------------------------

        /// <summary>E03 (10.2-a to 10.2-d): in every tier the session opens the endless stages of groups 1-21 at the targets of
        /// the rules core - normal, pressure and its x 1.5 challenge, boss (x the modifier's percent when it is the target one)
        /// - as exact decimals, with the rewards of cycle 8 and the pressure challenge only on the pressure stage.</summary>
        [Test] public void V116_E03_EveryTierOpensTheEndlessStagesAtTheFormulasTargets()
        {
            foreach (var d in cfg.difficulties)
            {
                var w = Workspace(3, d.id);
                for (int n = 1; n <= 63; n++)
                {
                    Do(w, CommandKind.DebugEndlessStage, c => c.endlessStage = n);
                    var st = w.State; var slot = StageTable.At(cfg, st.stage.stageIndex); string why = d.id + " endless " + n;
                    Assert.That((st.endlessStage, slot.endlessStage, slot.endlessGroup, st.stage.stageId), Is.EqualTo((n, n, (n - 1) / 3 + 1, "ENDLESS_" + n.ToString("D3"))), why);
                    Assert.That(st.stage.stageKind, Is.EqualTo(new[] { "normal", "pressure", "boss" }[(n - 1) % 3]), why);
                    Assert.That(st.stage.target, Is.EqualTo(ExpectedTarget(st, false)), why);
                    Assert.That(st.stage.reward, Is.EqualTo(cfg.stages[21 + (n - 1) % 3].normalReward), why);
                    Assert.That(st.stage.modifierId, Is.EqualTo(slot.IsBoss ? st.endlessGroups[slot.endlessGroup - 1].modifierId : ""), why);
                    if (slot.stageKind == "pressure")
                    {
                        Do(w, CommandKind.ChooseChallenge, c => c.risk = true);
                        Assert.That(w.State.stage.target, Is.EqualTo(ExpectedTarget(w.State, true)), why + " challenge");
                        Assert.That(w.State.stage.reward, Is.EqualTo(cfg.stages[22].riskReward), why);
                        Assert.That(BigInteger.Parse(w.State.stage.target), Is.EqualTo(BigInteger.Parse(StageTable.EndlessTargets(cfg, d.id, slot.endlessGroup).pressureTarget) * 3 / 2), why);
                    }
                    else Assert.That(Try(w, CommandKind.ChooseChallenge, c => c.risk = true).error, Is.EqualTo("本关没有高压挑战。"), why);
                }
            }
        }

        // ---- E04, E09 (RULES_DELTA 10.3) ----------------------------------------------------------------------------------

        /// <summary>
        /// E04, E09 (10.3-a to 10.3-e): a hundred groups planned for fixed seeds, checked group by group against the rules -
        /// the pool of 30 without B31; no modifier twice within a round of 30 and the whole pool again from group 31; each
        /// modifier ticket over exactly the pool not yet held in its round; every loot kind other than the previous one, its
        /// ticket over the weight of every other kind; a diamond upgrade in every segment of three, the third group's taken
        /// without a ticket when the first two had none; the modifier drawn before the loot.
        /// </summary>
        [Test] public void V116_E04_E09_AHundredGroupsKeepThePoolTheRoundsTheLootAndTheGuarantee()
        {
            var pool = StageTable.EndlessModifierPool(cfg).Select(m => m.id).ToArray(); int guaranteed = 0, drawnDiamond = 0;
            Assert.That(pool.Length, Is.EqualTo(30)); Assert.That(pool, Does.Not.Contain("B31")); Assert.That(pool, Is.EquivalentTo(cfg.bossModifiers.Select(m => m.id).Where(id => id != "B31")));
            foreach (uint seed in new uint[] { 1, 2, 3, 4, 5 })
            {
                var w = Workspace(seed); var receipt = Do(w, CommandKind.DebugEndlessStage, c => c.endlessStage = 300).receipt;
                var st = w.State; var plans = st.endlessGroups; Assert.That(plans.Count, Is.EqualTo(100), "seed " + seed);
                var records = receipt.randomResults.Where(r => r.stream == "stage").ToList();
                for (int i = 1; i < records.Count; i++) Assert.That(records[i].beforeState, Is.EqualTo(records[i - 1].afterState), "one stream, in order");
                foreach (var r in records) Assert.That(r.rawTicket, Is.EqualTo(new GameRng(r.beforeState).NextIndex(r.range)));
                Assert.That((records[0].kind, records[0].sourceId), Is.EqualTo(("LootKind", "ENDLESS_ENTRY")));
                int at = 1;
                for (int g = 1; g <= 100; g++)
                {
                    string why = "seed " + seed + " group " + g; var plan = plans[g - 1];
                    int roundStart = (g - 1) / 30 * 30; var held = plans.Skip(roundStart).Take(g - 1 - roundStart).Select(p => p.modifierId).ToList();
                    Assert.That(pool, Does.Contain(plan.modifierId), why); Assert.That(held, Does.Not.Contain(plan.modifierId), why + ": twice within a round");
                    var free = pool.Where(id => !held.Contains(id)).ToArray();
                    Assert.That((records[at].kind, records[at].sourceId, records[at].range, records[at].appliedValue), Is.EqualTo(("BossModifier", "ENDLESS_GROUP_" + g, free.Length, free[records[at].rawTicket])), why);
                    Assert.That(plan.modifierId, Is.EqualTo(records[at].appliedValue)); at++;
                    string previous = g == 1 ? st.endlessEntryLoot : plans[g - 2].lootKind;
                    Assert.That(plan.lootKind, Is.Not.EqualTo(previous), why + ": the loot kind before");
                    bool due = g % 3 == 0 && plans[g - 3].lootKind != "L7" && plans[g - 2].lootKind != "L7";
                    if (due) { Assert.That(plan.lootKind, Is.EqualTo("L7"), why); guaranteed++; Assert.That(at >= records.Count || records[at].sourceId != "ENDLESS_GROUP_" + g, Is.True, why + ": the guaranteed one draws no ticket"); }
                    else
                    {
                        var kinds = cfg.lootKinds.Where(k => k.id != previous).OrderBy(k => k.id, StringComparer.Ordinal).ToArray();
                        Assert.That((records[at].kind, records[at].sourceId, records[at].range, records[at].appliedValue), Is.EqualTo(("LootKind", "ENDLESS_GROUP_" + g, kinds.Sum(k => k.weight), Pick(kinds, records[at].rawTicket))), why);
                        if (plan.lootKind == "L7") drawnDiamond++;
                        at++;
                    }
                    if (g % 3 == 0) Assert.That(plans.Skip(g - 3).Take(3).Any(p => p.lootKind == "L7"), Is.True, why + ": a diamond upgrade in every segment");
                    if (g % 30 == 0) Assert.That(plans.Skip(g - 30).Take(30).Select(p => p.modifierId), Is.EquivalentTo(pool), why + ": a round uses the whole pool");
                }
                Assert.That(at, Is.EqualTo(records.Count), "no other ticket");
            }
            Assert.That(guaranteed, Is.GreaterThan(0), "the guarantee came into play"); Assert.That(drawnDiamond, Is.GreaterThan(0), "and a drawn diamond upgrade too");
        }

        /// <summary>
        /// 10.3-c, 11-e, 10.2-f and the cards that grow by stage (M3-8): in a normal run the plan of the next group is drawn at
        /// the settlement of the group's boss, modifier first, and the shop after it already shows that boss; the boss's loot
        /// is its group's; C112 grants after every endless stage, C114 enchants and C116 adds a die after the endless boss
        /// (there is no "last stage" in endless mode), C129 grows on the boss and C132 on a completed pressure challenge.
        /// </summary>
        [Test] public void V116_E04_TheNextGroupIsPlannedAtTheBossSettlementAndTheCardsOfEveryStageAct()
        {
            var s = Endless(21, null, x => { Equip(x, "C112", "C114", "C116", "C129", "C132"); x.controllerSlots = 7; x.controllerSlotPurchases = 2; });
            Leave(s); s = Clear(s);
            Assert.That(LastReceipt(s, CommandKind.EndStage).effects.Any(e => e.kind == "ControllerGranted" && e.sourceId == "C112"), Is.True, "C112 after an endless stage");
            Leave(s); long pressureGrowth = s.State.controllers.First(c => c.definitionId == "C132").state.growth;
            s = Clear(s, risk: true); Assert.That(s.State.controllers.First(c => c.definitionId == "C132").state.growth, Is.GreaterThan(pressureGrowth), "C132 on the challenge");
            Leave(s);
            Assert.That(s.State.stage.stageKind, Is.EqualTo("boss")); Assert.That(s.State.stage.modifierId, Is.EqualTo(s.State.endlessGroups[0].modifierId));
            var before = s.State; long bossGrowth = before.controllers.First(c => c.definitionId == "C129").state.growth;
            Do(s, CommandKind.StartStage); s = Qualified(s);
            var receipt = Do(s, CommandKind.EndStage).receipt; var st = s.State;
            var stage = receipt.randomResults.Where(r => r.stream == "stage").ToArray();
            Assert.That(st.endlessGroups.Count, Is.EqualTo(2));
            Assert.That(stage.Select(r => r.kind + ":" + r.sourceId), Is.EqualTo(new[] { "BossModifier:ENDLESS_GROUP_2", "LootKind:ENDLESS_GROUP_2" }), "the modifier first, then the loot");
            Assert.That(receipt.settlement.lootKind, Is.EqualTo(st.endlessGroups[0].lootKind));
            Assert.That(receipt.effects.Any(e => e.kind == "ControllerEnchanted" && e.sourceId == "C114"), Is.True, "C114 after the endless boss");
            Assert.That(receipt.effects.Any(e => e.kind == "DieAdded" && e.sourceId == "C116"), Is.True, "C116 after the endless boss");
            Assert.That(st.controllers.First(c => c.definitionId == "C129").state.growth, Is.GreaterThan(bossGrowth), "C129 on the boss");
            Do(s, CommandKind.Continue); st = s.State;
            Assert.That(st.shop.groups.Single(g => g.groupId == "LOOT").kind, Is.EqualTo(st.endlessGroups[0].lootKind));
            var view = s.CycleView(); Assert.That(view.Select(v => v.stageIndex), Is.EqualTo(new[] { 27, 28, 29 })); Assert.That(view[2].modifierId, Is.EqualTo(st.endlessGroups[1].modifierId), "the shop shows the next group's boss");
            Assert.That(view[0].bossTarget, Is.Not.Null); Assert.That(view[0].normalTarget, Is.EqualTo(StageTable.EndlessTargets(cfg, st.difficultyId, 2).normalTarget));
        }

        /// <summary>10.3-c (A24): a bribe in endless mode redraws the next group's boss within its round (one ticket of the stage
        /// stream over the modifiers the round does not hold; the one replaced is free again); with nothing else left in the
        /// round (its last group) it is not offered and cannot be bought.</summary>
        [Test] public void V116_E04_ABribeRedrawsWithinTheRoundAndCannotBeBoughtForTheRoundsLastGroup()
        {
            var s = Normal(Endless(31), x => x.gold = 500); Do(s, CommandKind.Buy, c => c.offerId = LootGold(s).offerId); // T-101: the gold is given before the claim, whose receipt then adds up
            string offer = null; s = Normal(s, x => { offer = PutOffer(x, "service", "O09", cfg.Service("O09").baseBuyPrice); });
            string before = s.State.endlessGroups[0].modifierId; uint stage = s.State.stageRngState;
            var receipt = Do(s, CommandKind.Buy, c => c.offerId = offer).receipt; var st = s.State;
            var draw = receipt.randomResults.Single(r => r.stream == "stage");
            var free = StageTable.EndlessModifierPool(cfg).Select(m => m.id).Where(id => id != before).ToArray();
            Assert.That((draw.kind, draw.sourceId, draw.range, draw.beforeState), Is.EqualTo(("BossModifier", "ENDLESS_GROUP_1", 29, stage)));
            Assert.That(st.endlessGroups[0].modifierId, Is.EqualTo(free[draw.rawTicket])); Assert.That(st.endlessGroups[0].modifierId, Is.Not.EqualTo(before));
            Assert.That(st.bossRerolls, Is.EqualTo(1)); Assert.That(receipt.effects.Any(e => e.kind == "BossRerolled" && e.detail == before + ":" + st.endlessGroups[0].modifierId && e.newValue == 9), Is.True);
            Assert.That(StageTable.EndlessModifierCandidates(cfg, 1, st.endlessGroups.Select(p => p.modifierId).ToList()).Select(m => m.id), Does.Contain(before), "the one replaced is free again");

            // The round's last two groups in a debug workspace (the plans are drawn exactly as play draws them).
            foreach (int group in new[] { 29, 30 })
            {
                var w = Workspace(32); Do(w, CommandKind.DebugEndlessStage, c => c.endlessStage = (group - 1) * 3 + 1);
                Do(w, CommandKind.StartStage); w = Edit(w, x => { x.stage.score = x.stage.target; x.stage.qualified = true; }); Do(w, CommandKind.EndStage); Do(w, CommandKind.Continue);
                string bribe = null; w = Edit(w, x => { x.gold = 500; bribe = PutOffer(x, "service", "O09", cfg.Service("O09").baseBuyPrice); });
                if (group == 29)
                {
                    var held = w.State.endlessGroups.Select(p => p.modifierId).ToList(); string last = StageTable.EndlessModifierPool(cfg).Select(m => m.id).Single(id => !held.Contains(id));
                    Do(w, CommandKind.Buy, c => c.offerId = bribe); Assert.That(w.State.endlessGroups[28].modifierId, Is.EqualTo(last), "the one modifier the round has left");
                }
                else
                {
                    Assert.That(w.State.endlessGroups.Select(p => p.modifierId), Is.EquivalentTo(StageTable.EndlessModifierPool(cfg).Select(m => m.id)));
                    Assert.That(Try(w, CommandKind.Buy, c => c.offerId = bribe).error, Is.EqualTo(GameSession.ServiceUnavailable), "nothing else left in the round");
                }
            }
            // A shop of the round's last group never offers the bribe.
            var shelf = Workspace(33); Do(shelf, CommandKind.DebugEndlessStage, c => c.endlessStage = 88);
            Do(shelf, CommandKind.StartStage); shelf = Edit(shelf, x => { x.stage.score = x.stage.target; x.stage.qualified = true; }); Do(shelf, CommandKind.EndStage); Do(shelf, CommandKind.Continue);
            Assert.That(shelf.State.shop.offers.Any(o => o.contentId == "O09"), Is.False);
        }

        /// <summary>10.3-f: the spell breaker (I08) and the scapegoat (C131) lift an endless boss's modifier as on the main
        /// line; the stage then has its group's plain boss target.</summary>
        [Test] public void V116_E09_TheSpellBreakerAndTheScapegoatWorkOnAnEndlessBoss()
        {
            var s = Endless(41, null, x => Equip(x, "C131")); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s);
            var view = s.EntryView(); string plain = StageTable.EndlessTargets(cfg, s.State.difficultyId, 1).bossTarget;
            Assert.That(view.scapegoat, Is.True); Assert.That(view.target, Is.EqualTo(plain));
            var receipt = Do(s, CommandKind.StartStage).receipt;
            Assert.That(receipt.effects.Any(e => e.kind == "ModifierNullified" && e.sourceId == "C131"), Is.True);
            Assert.That(s.State.stage.target, Is.EqualTo(plain)); Assert.That(s.State.controllers.Any(c => c.definitionId == "C131"), Is.False);

            var t = Endless(42); Leave(t); t = Clear(t); Leave(t); t = Clear(t); Leave(t);
            t = Normal(t, x => AddItem(x, "I08")); Do(t, CommandKind.StartStage);
            Do(t, CommandKind.UseItem, c => c.itemInstanceId = t.State.inventory.First(i => i.contentId == "I08").instanceId);
            Assert.That(t.State.stage.modifierNullified, Is.True); Assert.That(t.State.stage.target, Is.EqualTo(StageTable.EndlessTargets(cfg, t.State.difficultyId, 1).bossTarget));
        }

        // ---- E06 (RULES_DELTA 10.4) ---------------------------------------------------------------------------------------

        /// <summary>E06 (10.4-a, A25): an endless stage that is not cleared ends the run as "cleared - endless stopped at stage
        /// N" (a phase of its own, not a failure); the run has cleared N - 1 endless stages; nothing but a new run is accepted.</summary>
        [Test] public void V116_E06_AStageNotClearedEndsTheRunAtTheStageItStoppedAt()
        {
            var s = Endless(51); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s);
            Assert.That(s.State.EndlessStagesCleared(), Is.EqualTo(2));
            Do(s, CommandKind.StartStage); s = Normal(s, x => x.stage.remainingSubmissions = 1);
            Do(s, CommandKind.Roll); Lock(s, s.State.hand.currentResults[0].dieId); var receipt = Do(s, CommandKind.Submit).receipt;
            var st = s.State;
            Assert.That((st.phase, st.endlessStoppedAt, st.failureReason, st.endlessStage, st.EndlessStagesCleared()), Is.EqualTo((GameSession.EndlessEndedPhase, 3, "SubmissionsExhausted", 3, 2)));
            Assert.That(receipt.effects.Any(e => e.kind == GameSession.EndlessEndedEffect && e.newValue == 3), Is.True);
            foreach (var kind in new[] { CommandKind.StartStage, CommandKind.Continue, CommandKind.LeaveShop, CommandKind.Roll, CommandKind.EnterEndless }) Assert.That(Try(s, kind).accepted, Is.False, kind.ToString());
            var reloaded = new GameSession(cfg, new MemorySaveStore(), st); Assert.That(GameSession.StateHash(reloaded.State), Is.EqualTo(GameSession.StateHash(st)));
            Do(s, CommandKind.NewRun, c => c.seed = 52); Assert.That(s.State.endless, Is.False);
        }

        /// <summary>10.4-a (reading T-03): an endless stage that is cleared but leaves no permanent die ends the run at the next
        /// stage, which cannot be played: stopped at N + 1, N cleared.</summary>
        [Test] public void V116_E06_AClearedEndlessStageWithoutPermanentDiceStopsAtTheNextOne()
        {
            var s = Endless(53); Leave(s); Do(s, CommandKind.StartStage);
            s = Normal(s, x =>
            {
                x.dice = x.dice.Take(3).ToList(); foreach (var d in x.dice) { d.lifetime = "stage_temporary"; d.createdStageId = x.stage.stageId; }
                x.hand.currentResults = x.hand.currentResults.Where(r => x.dice.Any(d => d.dieId == r.dieId)).ToList();
            });
            s = Qualified(s); Do(s, CommandKind.EndStage);
            Assert.That((s.State.phase, s.State.stage.settlementContinuation, s.State.endlessStoppedAt, s.State.EndlessStagesCleared()), Is.EqualTo(("StageSettlement", GameSession.EndlessEndedPhase, 2, 1)));
            Assert.That(s.CycleView().Single(v => v.current).stageIndex, Is.EqualTo(24), "a terminal settlement stays on the cleared stage");
            Do(s, CommandKind.Continue); Assert.That((s.State.phase, s.State.failureReason), Is.EqualTo((GameSession.EndlessEndedPhase, "NoPermanentDice")));
        }

        /// <summary>E06 (T-03, T-06, T-11): submitting the last glass die on the first endless boss settles the stage.
        /// The handbook can read the cycle during settlement, after a reload and after Continue. Only a shop leads to group 2.</summary>
        [TestCase(54, true)]  // glass ticket 14
        [TestCase(53, false)] // glass ticket 15
        public void V116_E06_BossSettlementShowsOnlyThePlannedGroup(int seed, bool breaks)
        {
            var s = Endless((uint)seed); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s);
            s = Normal(s, x => { x.dice = x.dice.Take(1).ToList(); x.dice[0].isGlass = true; });
            Do(s, CommandKind.StartStage); s = Qualified(s); s = Normal(s, x => x.stage.remainingSubmissions = 1);
            Do(s, CommandKind.Roll); Lock(s, s.State.dice.Single().dieId);
            var before = s.State;
            Assert.That((before.endlessStage, before.stage.stageKind, before.endlessGroups.Count), Is.EqualTo((3, "boss", 1)));
            Assert.That(s.CycleView().Single(v => v.current).stageIndex, Is.EqualTo(26));

            var receipt = Do(s, CommandKind.Submit).receipt;
            var settled = s.State; string continuation = breaks ? GameSession.EndlessEndedPhase : "Shop";
            Assert.That(receipt.randomResults.Single(r => r.kind == "Glass").rawTicket, Is.EqualTo(breaks ? 14 : 15));
            Assert.That(receipt.effects.Any(e => e.kind == "DieBroken"), Is.EqualTo(breaks));
            Assert.That((settled.phase, settled.stage.settlementContinuation, settled.endlessStoppedAt, settled.EndlessStagesCleared()),
                Is.EqualTo(("StageSettlement", continuation, breaks ? 4 : 0, 3)));
            Assert.That(settled.endlessGroups.Count, Is.EqualTo(breaks ? 1 : 2));
            Assert.That(receipt.randomResults.Any(r => r.stream == "stage"), Is.EqualTo(!breaks));
            if (breaks) Assert.That(settled.stageRngState, Is.EqualTo(before.stageRngState));

            void CheckCycle(GameSession session)
            {
                string hash = GameSession.StateHash(session.State);
                var view = session.CycleView();
                Assert.That(view.Select(v => v.stageIndex), Is.EqualTo(breaks ? new[] { 24, 25, 26 } : new[] { 27, 28, 29 }));
                Assert.That(view.Single(v => v.current).stageIndex, Is.EqualTo(breaks ? 26 : 27));
                Assert.That(view.All(v => v.cleared == breaks), Is.True);
                var plan = settled.endlessGroups.Last();
                Assert.That((view[2].modifierId, view[2].lootKind), Is.EqualTo((plan.modifierId, plan.lootKind)));
                Assert.That(GameSession.StateHash(session.State), Is.EqualTo(hash), "reading the cycle changes no state or random stream");
            }
            CheckCycle(s);
            using (var store = new Store(cfg))
            {
                store.Save(settled); s = new GameSession(cfg, new MemorySaveStore(), store.Load());
            }
            Assert.That(GameSession.StateHash(s.State), Is.EqualTo(GameSession.StateHash(settled)));
            CheckCycle(s);
            Do(s, CommandKind.Continue);
            Assert.That(s.State.phase, Is.EqualTo(continuation));
            CheckCycle(s);
        }

        // ---- M3-8: saves, illegal states, limits, the debug interface (10.4-c, 12-c) --------------------------------------

        /// <summary>12-c: a run in endless mode saves and loads to the same state and goes on (in a hand, in a shop with the
        /// next group planned); the state without endless mode is as before.</summary>
        [Test] public void V116_E08_AnEndlessRunSavesLoadsAndGoesOn()
        {
            var s = Endless(61); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s); s = Clear(s);
            Assert.That((s.State.phase, s.State.endlessGroups.Count), Is.EqualTo(("Shop", 2)));
            foreach (bool inHand in new[] { false, true })
            {
                if (inHand) { Leave(s); Do(s, CommandKind.StartStage); }
                var fixture = new Store(cfg); fixture.Save(s.State); var loaded = fixture.Load(); fixture.Dispose();
                var again = new GameSession(cfg, new MemorySaveStore(), loaded);
                Assert.That(GameSession.StateHash(again.State), Is.EqualTo(GameSession.StateHash(s.State)), inHand ? "in a hand" : "in a shop");
                Assert.That(again.State.endlessGroups.Select(p => p.modifierId + p.lootKind), Is.EqualTo(s.State.endlessGroups.Select(p => p.modifierId + p.lootKind)));
                if (!inHand) { Leave(again); Assert.That(again.State.stage.stageId, Is.EqualTo("ENDLESS_004")); }
                else { again = Qualified(again); Do(again, CommandKind.EndStage); Assert.That(again.State.stage.settled, Is.True); }
            }
        }

        /// <summary>12-c: the save check refuses an endless state that does not fit the run, and keeps every limit of 10.4-c
        /// (levels 12, 8 permanent dice, 10 cards, the set's card slots) in endless mode.</summary>
        [Test] public void V116_E08_IllegalEndlessStatesAreRefusedAndTheLimitsStay()
        {
            var s = Endless(71); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s); s = Clear(s); Leave(s); s = Clear(s);
            Assert.That((s.State.phase, s.State.endlessGroups.Count), Is.EqualTo(("Shop", 3)));
            var cases = new Dictionary<string, Action<RunState>>
            {
                ["not in endless but with plans"] = x => x.endless = false,
                ["endless number"] = x => x.endlessStage = 5,
                ["a plan with B31"] = x => x.endlessGroups[0].modifierId = "B31",
                ["an unknown loot kind"] = x => x.endlessGroups[1].lootKind = "L9",
                ["a plan too many"] = x => x.endlessGroups.Add(new CyclePlan { modifierId = "B02", lootKind = "L1" }),
                ["a plan too few"] = x => x.endlessGroups.RemoveAt(2),
                ["a modifier twice in a round"] = x => x.endlessGroups[1].modifierId = x.endlessGroups[0].modifierId,
                ["the loot kind before"] = x => x.endlessGroups[1].lootKind = x.endlessGroups[0].lootKind,
                ["stage 24's loot is cycle 7's"] = x => x.endlessEntryLoot = x.cycles[6].lootKind,
                ["no diamond upgrade in a segment"] = x => { var other = cfg.lootKinds.Select(k => k.id).Where(k => k != "L7").ToArray(); string prev = x.endlessEntryLoot; for (int g = 0; g < 3; g++) { x.endlessGroups[g].lootKind = other.First(k => k != prev && (g == 0 || k != x.endlessGroups[g - 1].lootKind)); prev = x.endlessGroups[g].lootKind; } },
                ["stopped while in a shop"] = x => x.endlessStoppedAt = 7,
                ["won while in endless"] = x => x.phase = "RunWon",
                ["levels past 12"] = x => x.handLevels[0].level = cfg.maxHandLevel + 1,
                ["nine permanent dice"] = x => { while (x.dice.Count(d => d.lifetime == "permanent") < 9) { var d = DiceFactory.CreateStandard(cfg, x.nextDieSerial++); x.dice.Add(d); } },
                ["eleven cards"] = x => Equip(x, "C01", "C02", "C03", "C04", "C06", "C07", "C08", "C09", "C10", "C11", "C12"),
                ["a slot past the set's"] = x => { x.controllerSlots = 8; x.controllerSlotPurchases = 3; },
            };
            Assert.DoesNotThrow(() => Normal(s, x => { }), "the state itself is sound");
            foreach (var c in cases) Assert.Catch(() => Normal(s, c.Value), c.Key);
            // A debug workspace may plan any known modifier (as it may for the main line's cycles).
            Assert.DoesNotThrow(() => Edit(s, x => x.endlessGroups[0].modifierId = "B31"));
        }

        /// <summary>The debug interface (M3 brief, M3-8): a debug workspace enters endless mode and goes to the preview of any
        /// endless stage N (the plans up to its group drawn as play draws them; later ones dropped when it goes back); a normal
        /// run, practice, a hand in progress and a stage outside 1..3000 are refused; a scene of the main line leaves endless
        /// mode.</summary>
        [Test] public void V116_E08_ADebugWorkspaceEntersEndlessAndGoesToStageN()
        {
            var w = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore());
            Do(w, CommandKind.DebugEndlessStage, c => c.endlessStage = 7);
            Assert.That((w.State.endless, w.State.endlessStage, w.State.stage.stageId, w.State.endlessGroups.Count, w.State.phase), Is.EqualTo((true, 7, "ENDLESS_007", 3, "StagePreview")));
            Assert.That(w.State.stage.target, Is.EqualTo(StageTable.EndlessTargets(cfg, "D1", 3).normalTarget));
            Do(w, CommandKind.DebugEndlessStage, c => c.endlessStage = 2);
            Assert.That((w.State.endlessStage, w.State.endlessGroups.Count), Is.EqualTo((2, 1)), "going back drops the later plans");
            Assert.That(Try(w, CommandKind.DebugEndlessStage, c => c.endlessStage = 0).error, Is.EqualTo(GameSession.EndlessStageRejected));
            Assert.That(Try(w, CommandKind.DebugEndlessStage, c => c.endlessStage = StageTable.MaxEndlessStage + 1).error, Is.EqualTo(GameSession.EndlessStageRejected));
            Do(w, CommandKind.StartStage);
            Assert.That(Try(w, CommandKind.DebugEndlessStage, c => c.endlessStage = 4).error, Is.EqualTo("当前阶段不能执行此操作。"), "not in a hand");
            Assert.That(Try(Start(81), CommandKind.DebugEndlessStage, c => c.endlessStage = 1).error, Is.EqualTo(GameSession.DebugWorkspaceOnly));
            var practiceState = Start(82).State; practiceState.isDebug = true; practiceState.debugWorkspace = true; practiceState.sourceRunId = null;
            Assert.That(Try(new GameSession(cfg, new MemorySaveStore(), practiceState), CommandKind.DebugEndlessStage, c => c.endlessStage = 1).error, Is.EqualTo(GameSession.DebugWorkspaceOnly));
            var scene = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore()).ExportDebugScene();
            Do(w, CommandKind.ApplyDebugScene, c => c.debugScene = scene);
            Assert.That((w.State.endless, w.State.endlessGroups.Count, w.State.stage.stageIndex), Is.EqualTo((false, 0, 0)), "a main-line scene leaves endless mode");
        }

        /// <summary>Saves through the game's own store in the engine and through System.Text.Json on .NET (as V115ChainEventSessionTests).</summary>
        private sealed class Store : IDisposable
        {
#if UNITY_5_3_OR_NEWER
            private readonly string folder, path; private readonly GameConfig cfg;
            public Store(GameConfig config) { cfg = config; folder = System.IO.Path.Combine(UnityEngine.Application.temporaryCachePath, "M3_" + Guid.NewGuid().ToString("N")); path = System.IO.Path.Combine(folder, "run.json"); }
            public void Save(RunState state) => new AtomicSaveStore(path, cfg, SaveSlotPolicy.Any).Save(state);
            public RunState Load() => new AtomicSaveStore(path, cfg, SaveSlotPolicy.Any).Load();
            public void Dispose() { if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true); }
#else
            private static readonly System.Text.Json.JsonSerializerOptions Options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
            private string payload;
            public Store(GameConfig config) { }
            public void Save(RunState state) => payload = System.Text.Json.JsonSerializer.Serialize(state, Options);
            public RunState Load() => System.Text.Json.JsonSerializer.Deserialize<RunState>(payload, Options);
            public void Dispose() { }
#endif
        }
    }
}
