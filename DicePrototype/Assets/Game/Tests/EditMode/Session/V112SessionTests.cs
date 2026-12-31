using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// p1.1.2 session behaviour of the reworked boss modifiers (docs/specs/v112/RULES_DELTA.md sections 2, 4 and 7): the
    /// window draw, the card disabled per hand (B25), the toll per roll (B12), only the best hand (B34), what
    /// the talisman lifts, debug scenes and save validation. Expected numbers are worked out from the rule text.
    /// The reference hand is five red 4s with no roll left: 20 base x 12 (five of a kind) x 4.5 (red group of 5) x
    /// (1 + 0.5 all red) = 1620.
    /// </summary>
    public sealed class V112SessionTests : SessionTestSupport
    {
        /// <summary>An effect-stream state whose next draws are the given tickets; arguments are range, ticket pairs.</summary>
        private static uint SeedFor(params int[] rangeTicketPairs)
        {
            for (uint seed = 1; seed < 20000000; seed++)
            {
                var rng = new GameRng(seed); bool match = true;
                for (int i = 0; match && i < rangeTicketPairs.Length; i += 2) match = rng.NextIndex(rangeTicketPairs[i]) == rangeTicketPairs[i + 1];
                if (match) return seed;
            }
            throw new InvalidOperationException("No seed found for the requested tickets.");
        }
        private GameSession ShopAfterStage(int index, Action<RunState> edit = null) => Edit(Shop(), x =>
        {
            var def = cfg.stages[index]; x.stage.stageIndex = index; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, index); x.stage.score = x.stage.target; // v1.1.5 (TEST_CHANGES T-001)
            x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
            x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
            edit?.Invoke(x);
        });
        /// <summary>The first boss stage (stage 3, a debug workspace) entered with the given modifier and cards.</summary>
        private GameSession Boss(string modifierId, Action<RunState> edit, params string[] controllers)
        {
            var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = modifierId; Equip(x, controllers); edit?.Invoke(x); });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); return s;
        }
        private GameSession Force(GameSession s, int[] pips, string color) => Edit(s, x =>
        {
            x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.hand.orderedLockedIds.Clear();
            for (int i = 0; i < x.hand.currentResults.Count; i++)
            {
                var r = x.hand.currentResults[i]; bool locked = i < pips.Length;
                x.dice.First(d => d.dieId == r.dieId).faces[0].baseColor = color;
                r.currentFaceId = "F01"; r.currentPip = locked ? pips[i] : 1; r.currentColor = color; r.hasRolled = true; r.remoteOverride = true; r.isLocked = locked;
                if (locked) x.hand.orderedLockedIds.Add(r.dieId);
            }
        });
        private static readonly int[] Fours = { 4, 4, 4, 4, 4 };
        private CommandResult Refused(GameSession s, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var c = Command(s, kind); configure?.Invoke(c); var before = s.State; var result = s.Execute(c);
            Assert.That(result.accepted, Is.False, kind + " should be refused"); AssertUnchanged(before, s.State); return result;
        }

        // ---- Section 2: the window draw ----

        /// <summary>The candidates of RULES_DELTA section 2, computed here from the rule text (not from the session).</summary>
        private string[] Candidates(int cycle, ICollection<string> used, out int widened)
        {
            widened = 0; int cycles = cfg.stages.Length / 3;
            var unused = cfg.bossModifiers.Where(m => !used.Contains(m.id) && (cycle == cycles ? m.minCycle == cycles : m.minCycle < cycles)).Select(m => m).OrderBy(m => m.id, StringComparer.Ordinal).ToArray();
            if (cycle == cycles) return unused.Select(m => m.id).ToArray();
            for (int d = 0; d <= 6; d++)
            {
                var pool = unused.Where(m => m.minCycle <= cycle + d && m.maxCycle >= cycle - d).Select(m => m.id).ToArray();
                if (pool.Length >= 3) { widened = d; return pool; }
            }
            widened = 7; return unused.Select(m => m.id).ToArray();
        }

        [Test] public void V112_ThePlanDrawsEachCycleUniformlyFromItsWindowAndWidensBelowThreeCandidates()
        {
            // The plan is replayed here on the stage stream: per cycle one ticket over the candidates (equal weights), then
            // the loot draw of the cycle (never the kind of the previous cycle), as V1.0 section 2 orders them.
            // p1.1.6 (RULES_DELTA v116 4-b, 4-c; TEST_CHANGES M1A): the loot draw leaves L7 out in cycles 1 and 2 and once two
            // are planned; after the final cycle's modifier, a plan without L7 in cycles 4-7 draws one more ticket over the
            // cycles of 4-7 whose previous cycle is not L7 (ascending) and that cycle becomes L7.
            int widenedCycles = 0, guaranteed = 0; var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 300; seed++)
            {
                var plan = New(seed).State.cycles; var used = new List<string>(); string previousLoot = null; var loot = new string[8]; int diamonds = 0;
                var rng = new GameRng(new GameRng(seed ^ cfg.rng.stageSeedXor).State);
                for (int cycle = 1; cycle <= 8; cycle++)
                {
                    var pool = Candidates(cycle, used, out int widened); string expected = pool[rng.NextIndex(pool.Length)];
                    Assert.That(plan[cycle - 1].modifierId, Is.EqualTo(expected), "seed " + seed + " cycle " + cycle);
                    if (cycle < 8)
                    {
                        bool diamondAllowed = cycle >= 3 && diamonds < 2;
                        var kinds = cfg.lootKinds.Where(k => k.id != previousLoot && (diamondAllowed || k.id != "L7")).OrderBy(k => k.id, StringComparer.Ordinal).ToArray();
                        int draw = rng.NextIndex(kinds.Sum(k => k.weight)); foreach (var kind in kinds) { draw -= kind.weight; if (draw < 0) { previousLoot = kind.id; break; } }
                        loot[cycle - 1] = previousLoot; if (previousLoot == "L7") diamonds++;
                    }
                    else loot[cycle - 1] = "";
                    if (widened > 0) widenedCycles++;
                    used.Add(expected); seen.Add(expected);
                }
                if (!Enumerable.Range(4, 4).Any(c => loot[c - 1] == "L7"))
                {
                    var open = Enumerable.Range(4, 4).Where(c => loot[c - 2] != "L7").ToArray();
                    loot[open[rng.NextIndex(open.Length)] - 1] = "L7"; guaranteed++;
                }
                Assert.That(plan.Select(c => c.lootKind), Is.EqualTo(loot), "seed " + seed + " loot plan");
                Assert.That(New(seed).State.stageRngState, Is.EqualTo(rng.State), "seed " + seed + ": the plan used exactly these stage tickets");
                Assert.That(cfg.Modifier(plan[7].modifierId).IsFinal, Is.True); Assert.That(plan.Take(7).All(c => !cfg.Modifier(c.modifierId).IsFinal), Is.True);
            }
            Assert.That(seen.Count, Is.EqualTo(31), "300 runs meet every modifier");
            Assert.That(widenedCycles, Is.GreaterThan(0), "the late cycles sometimes need the widened window");
            Assert.That(guaranteed, Is.InRange(1, 299), "some plans need the guarantee draw and some do not");
        }

        [Test] public void V112_TheBriberyRerollDrawsFromTheWindowOfTheNextBossWithoutAnyPlannedModifier()
        {
            // The shop after stage 1: O09 rerolls the boss of cycle 1 from its window, all eight planned modifiers excluded.
            var s = ShopAfterStage(0, x => x.gold = 50); var before = s.State.cycles.Select(c => c.modifierId).ToArray();
            string offer = null; s = Edit(s, x => offer = PutOffer(x, "service", "O09"));
            var receipt = Do(s, CommandKind.Buy, c => c.offerId = offer).receipt;
            var draw = receipt.randomResults.Single(r => r.kind == "BossModifier");
            var pool = Candidates(1, before, out int _);
            Assert.That(draw.range, Is.EqualTo(pool.Length)); Assert.That(s.State.cycles[0].modifierId, Is.EqualTo(pool[draw.rawTicket]));
            Assert.That(before, Does.Not.Contain(s.State.cycles[0].modifierId));
        }

        // ---- Section 4.4: one card disabled per hand (B25) ----

        [Test] public void V112_EveryHandDrawsItsOwnDisabledCardOnTheEffectStream()
        {
            // Tickets 1 then 2 over three cards: the first hand disables C13, the second C50.
            var s = Boss("B25", x => x.effectRngState = SeedFor(3, 1, 3, 2), "C46", "C13", "C50");
            var ids = s.State.controllers.Select(c => c.instanceId).ToArray();
            Assert.That(s.State.hand.disabledControllerIds, Is.EqualTo(new[] { ids[1] })); Assert.That(s.State.stage.disabledControllerIds, Is.Empty);
            var start = s.State.processedReceipts.Last();
            Assert.That(start.randomResults.Where(r => r.kind == "DisableRandom").Select(r => r.stream + ":" + r.range + ":" + r.rawTicket + ":" + r.rawValue), Is.EqualTo(new[] { "effect:3:1:" + ids[1] }));
            Assert.That(start.effects.Count(e => e.kind == "ControllerDisabledForHand" && e.sourceId == "B25" && e.detail == ids[1]), Is.EqualTo(1));
            // Hand 1: C46 +2 and C50 +10 act. p1.1.5 (T-004), v12 (T-234): (20 + 10) x (12 + 1.5) x 4.5 x (1 + 2) = 5467.5.
            s = Force(s, Fours, "red"); var first = Do(s, CommandKind.Submit).receipt;
            Assert.That(first.score, Is.EqualTo("5467")); Assert.That(first.submission.snapshot.disabledControllerIds, Is.EqualTo(new[] { ids[1] }));
            Assert.That(s.State.hand.disabledControllerIds, Is.EqualTo(new[] { ids[2] }), "the next hand draws again");
            Assert.That(first.effects.Count(e => e.kind == "ControllerDisabledForHand" && e.detail == ids[2]), Is.EqualTo(1));
            // Hand 2 without C50. p1.1.5 (T-004): 20 x 13.5 x 4.5 x 3 = 3645.
            s = Force(s, Fours, "red"); Assert.That(Do(s, CommandKind.Submit).receipt.score, Is.EqualTo("3645"));
        }

        [Test] public void V112_WithoutCardsNothingIsDrawnAndAReloadNeverDrawsAgain()
        {
            var none = ShopAfterStage(1, x => { x.cycles[0].modifierId = "B25"; Equip(x); }); Do(none, CommandKind.LeaveShop);
            uint before = none.State.effectRngState; var start = Do(none, CommandKind.StartStage).receipt;
            Assert.That(start.randomResults.Any(r => r.kind == "DisableRandom"), Is.False); Assert.That(none.State.effectRngState, Is.EqualTo(before));
            Assert.That(none.State.hand.disabledControllerIds, Is.Empty);
            // A saved hand keeps its card: loading it changes nothing and draws nothing.
            var s = Boss("B25", x => x.effectRngState = SeedFor(2, 1), "C46", "C50"); var saved = s.State;
            var reloaded = new GameSession(cfg, new MemorySaveStore(), saved);
            Assert.That(reloaded.State.hand.disabledControllerIds, Is.EqualTo(saved.hand.disabledControllerIds)); Assert.That(reloaded.State.effectRngState, Is.EqualTo(saved.effectRngState));
            Assert.That(GameSession.StateHash(reloaded.State), Is.EqualTo(GameSession.StateHash(saved)));
        }

        [Test] public void V112_TheTalismanClearsTheHandListAndGivesBackTheRollOfADisabledRollCard()
        {
            // A roll-enchanted card (+1 roll per hand) disabled in the first hand: 3 rolls. The talisman lifts B25: the list
            // empties and the roll comes back (3 + 1), later hands draw nothing. v1.1.3: C78 is retired, so the roll comes
            // from the enchantment of C50 (TEST_CHANGES W3).
            string talisman = null;
            var s = Boss("B25", x => { talisman = AddItem(x, "I08"); x.effectRngState = SeedFor(2, 0); x.controllers[0].enchantmentId = "roll1"; }, "C50", "C13");
            Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(3));
            Do(s, CommandKind.UseItem, c => c.itemInstanceId = talisman);
            Assert.That(s.State.hand.disabledControllerIds, Is.Empty); Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(4)); Assert.That(s.CurrentModifierId, Is.Null);
            s = Force(s, Fours, "red"); var next = Do(s, CommandKind.Submit).receipt;
            Assert.That(next.randomResults.Any(r => r.kind == "DisableRandom"), Is.False); Assert.That(s.State.hand.disabledControllerIds, Is.Empty);
        }

        // v1.1.3 (RULES_DELTA 2): renamed from V112_TheTalismanKeepsTheStageBudgetsOfACardDisabledForTheHand. The submission bar
        // now follows the hand: C21 (+1 slot) disabled in the first hand gives 5 slots, and lifting the modifier gives the slot
        // back (6). The stage submissions still counted C101 (-1) on entry although the first hand disabled it; lifting the
        // modifier must not count it a second time: 3 - 1 = 2 throughout (ruling A03 for submissions).
        [Test] public void V112_TheTalismanGivesBackTheSlotOfTheHandAndKeepsTheStageSubmissions()
        {
            string talisman = null;
            var cap = Boss("B25", x => { talisman = AddItem(x, "I08"); x.effectRngState = SeedFor(2, 0); }, "C21", "C13");
            Assert.That(cap.State.hand.disabledControllerIds, Is.EqualTo(new[] { cap.State.controllers[0].instanceId })); Assert.That(cap.State.stage.capacity, Is.EqualTo(5));
            Do(cap, CommandKind.UseItem, c => c.itemInstanceId = talisman);
            Assert.That(cap.State.stage.capacity, Is.EqualTo(6));
            var subs = Boss("B25", x => { talisman = AddItem(x, "I08"); x.effectRngState = SeedFor(2, 0); }, "C101", "C13");
            Assert.That(subs.State.stage.remainingSubmissions, Is.EqualTo(2));
            Do(subs, CommandKind.UseItem, c => c.itemInstanceId = talisman);
            Assert.That(subs.State.stage.remainingSubmissions, Is.EqualTo(2)); Assert.That(subs.InitialSubmissions, Is.EqualTo(2));
        }

        [Test] public void V112_TheSettlementQuoteCountsTheCardDisabledForTheHandLikeTheSettlement()
        {
            // Review W3 D2, ruling A10: the first hand disables C13, the stage is reached, the second hand disables C133.
            // The quote of ending now pays the boss bounty (4) exactly as the settlement does.
            var s = Boss("B25", x => x.effectRngState = SeedFor(2, 1, 2, 0), "C133", "C13");
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            Assert.That(s.State.hand.disabledControllerIds, Is.EqualTo(new[] { s.State.controllers[0].instanceId }), "C133 is off for the hand the stage ends in");
            var quote = s.PreviewStageSettlement(); Assert.That(quote.bountyIncome, Is.EqualTo(4));
            var end = Do(s, CommandKind.EndStage).receipt.settlement;
            Assert.That(end.bountyIncome, Is.EqualTo(quote.bountyIncome)); Assert.That(end.goldAfter, Is.EqualTo(quote.goldAfter));
        }

        // ---- Section 4.2: the toll per roll (B12) ----

        [Test] public void V112_TheFirstRollOfAHandIsFreeAndEveryLaterRollCostsTwoGold()
        {
            var s = Boss("B12", x => x.gold = 5);
            Assert.That(s.NextRollToll, Is.Zero, "the first roll of a hand is free");
            var first = Do(s, CommandKind.Roll).receipt; Assert.That(s.State.gold, Is.EqualTo(5)); Assert.That(first.effects.Any(e => e.kind == "RollTolled"), Is.False);
            Assert.That(s.NextRollToll, Is.EqualTo(2));
            var second = Do(s, CommandKind.Roll).receipt; Assert.That(s.State.gold, Is.EqualTo(3));
            Assert.That(second.effects.Single(e => e.kind == "RollTolled").oldValue + ":" + second.effects.Single(e => e.kind == "RollTolled").newValue, Is.EqualTo("5:3"));
            Do(s, CommandKind.Roll); Assert.That(s.State.gold, Is.EqualTo(1)); Assert.That(s.State.hand.rollsRemaining, Is.Zero);
            // The next hand: the first roll is free again, the second is refused with 1 gold and changes nothing.
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); Do(s, CommandKind.Roll); Assert.That(s.State.gold, Is.EqualTo(1));
            var refused = Refused(s, CommandKind.Roll); Assert.That(refused.error, Is.EqualTo(string.Format(GameSession.TollRefused, 2)));
        }

        [Test] public void V112_TheTollAlsoPaysForTheRemoteRollAndExtraRollsAndTheTalismanLiftsIt()
        {
            // The remote dice item rolls too: after the free first roll it costs 2.
            string remote = null; var s = Boss("B12", x => { x.gold = 6; remote = AddItem(x, "I03"); });
            Do(s, CommandKind.Roll); var pool = s.State.hand.currentResults.Select(r => r.dieId).Take(2).ToArray();
            Do(s, CommandKind.UseItem, c => { c.itemInstanceId = remote; c.dieIds = pool; c.targetPips = new[] { 6, 6 }; });
            Assert.That(s.State.gold, Is.EqualTo(4)); Assert.That(s.State.hand.rollsUsed, Is.EqualTo(2));
            // The talisman before the first roll: no toll at all.
            string talisman = null; var lifted = Boss("B12", x => { x.gold = 1; talisman = AddItem(x, "I08"); });
            Do(lifted, CommandKind.UseItem, c => c.itemInstanceId = talisman);
            Do(lifted, CommandKind.Roll); Do(lifted, CommandKind.Roll); Do(lifted, CommandKind.Roll);
            Assert.That(lifted.State.gold, Is.EqualTo(1)); Assert.That(lifted.NextRollToll, Is.Zero);
        }

        // ---- Section 4.6: only the best hand counts (B34, second version) ----

        [Test] public void V112_TheStageKeepsOnlyItsBestSingleHand()
        {
            // The stage score becomes max(stage score, this hand) after every valid submission, never the sum.
            var s = Edit(Boss("B34", null), x => { x.stage.remainingSubmissions = 4; x.stage.target = "100000"; });
            s = Force(s, new[] { 4 }, "red"); string small = Do(s, CommandKind.Submit).receipt.score;
            Assert.That(ExactScoreMath.Compare(small, "0") > 0 && ExactScoreMath.Compare(small, "1215") < 0, Is.True, small); // p1.1.5 (T-004): the reference hand is 1215
            Assert.That(s.State.stage.score, Is.EqualTo(small), "the first hand is the stage score");
            s = Force(s, Fours, "red"); Assert.That(Do(s, CommandKind.Submit).receipt.score, Is.EqualTo("1215"));
            Assert.That(s.State.stage.score, Is.EqualTo("1215"), "a better hand replaces it and is not added");
            s = Force(s, new[] { 4 }, "red"); Do(s, CommandKind.Submit);
            Assert.That(s.State.stage.score, Is.EqualTo("1215"), "a weaker hand leaves it");
        }

        [Test] public void V112_OnlyOneHandAtTheTargetClearsAndTheTalismanBringsBackTheSum()
        {
            // Target 2000: two reference hands (p1.1.5: 1215 each, T-004) would sum to 2430, but the best one is 1215.
            var s = Edit(Boss("B34", null), x => { x.stage.remainingSubmissions = 4; x.stage.target = "2000"; });
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit); s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            Assert.That(s.State.stage.score, Is.EqualTo("1215")); Assert.That(s.State.stage.qualified, Is.False);
            // One hand at the target clears on its own (target 1215, the p1.1.5 reference hand; T-004).
            var one = Edit(Boss("B34", null), x => { x.stage.remainingSubmissions = 4; x.stage.target = "1215"; });
            one = Force(one, Fours, "red"); Do(one, CommandKind.Submit);
            Assert.That(one.State.stage.score, Is.EqualTo("1215")); Assert.That(one.State.stage.qualified, Is.True);
            // The talisman (only before the stage's first roll) lifts it: the same two hands sum and clear.
            string talisman = null; var lifted = Edit(Boss("B34", x => talisman = AddItem(x, "I08")), x => { x.stage.remainingSubmissions = 4; x.stage.target = "2000"; });
            Do(lifted, CommandKind.UseItem, c => c.itemInstanceId = talisman);
            lifted = Force(lifted, Fours, "red"); Do(lifted, CommandKind.Submit); lifted = Force(lifted, Fours, "red"); Do(lifted, CommandKind.Submit);
            Assert.That(lifted.State.stage.score, Is.EqualTo("2430")); Assert.That(lifted.State.stage.qualified, Is.True);
            // A plain stage sums as always.
            var plain = Edit(Ready(), x => x.stage.target = "100000");
            plain = Force(plain, Fours, "red"); Do(plain, CommandKind.Submit); plain = Force(plain, Fours, "red"); Do(plain, CommandKind.Submit);
            Assert.That(plain.State.stage.score, Is.EqualTo("2430"));
        }
        // ---- Sections 4.3, 4.5, 4.8 through the session ----

        [Test] public void V112_ScoringModifiersReachTheScoreAndNeverChangeTheStoredLevels()
        {
            // B24: five of a kind at level 3 is read at 0: 1215 (p1.1.5, T-004), and the stored level stays 3.
            var down = Force(Edit(Boss("B24", null), x => x.handLevels.Single(h => h.handId == "five_kind").level = 3), Fours, "red");
            Assert.That(Do(down, CommandKind.Submit).receipt.score, Is.EqualTo("1215")); Assert.That(down.State.handLevels.Single(h => h.handId == "five_kind").level, Is.EqualTo(3));
            // B29: five blue 4s with C02 (x3 without red, read as x2). p1.1.5 (T-004): 20 x (12 + 1 blue) x 1 x 2 = 520.
            Assert.That(Do(Force(Boss("B29", null, "C02"), Fours, "blue"), CommandKind.Submit).receipt.score, Is.EqualTo("520"));
            // B40: five red 3s read as five 4s: the reference hand again, 1620.
            Assert.That(Do(Force(Boss("B40", null), new[] { 3, 3, 3, 3, 3 }, "red"), CommandKind.Submit).receipt.score, Is.EqualTo("1215"));
            // B05: the leftmost of the five equal 4s is sealed. p1.1.5 (T-004): 16 x 13.5 x 4.5 = 972.
            Assert.That(Do(Force(Boss("B05", null), Fours, "red"), CommandKind.Submit).receipt.score, Is.EqualTo("972"));
        }

        // ---- Section 7.1: debug scenes and save validation ----

        [Test] public void V112_ADebugSceneCarriesTheHandListWithoutDrawing()
        {
            var s = Boss("B25", x => x.effectRngState = SeedFor(2, 1), "C46", "C50");
            s = Force(s, Fours, "red"); Do(s, CommandKind.Submit);
            var scene = s.ExportDebugScene();
            Assert.That(scene.handDisabledControllerIds, Is.EqualTo(s.State.hand.disabledControllerIds));
            // A B34 scene starts from the scene's stage score: a weaker hand leaves it.
            scene.modifierId = "B34"; scene.handDisabledControllerIds = new List<string>(); scene.score = "50000"; scene.target = "1000000";
            var applied = Do(s, CommandKind.ApplyDebugScene, c => c.debugScene = scene);
            Assert.That(applied.receipt.randomResults, Is.Empty); Assert.That(s.State.hand.disabledControllerIds, Is.Empty);
            s = Force(s, Fours, "red"); string hand = Do(s, CommandKind.Submit).receipt.score;
            Assert.That(ExactScoreMath.Compare(hand, "0") > 0 && ExactScoreMath.Compare(hand, "50000") < 0, Is.True, hand);
            Assert.That(s.State.stage.score, Is.EqualTo("50000"));
        }

        private GameSession Ordinary(params string[] controllers)
        {
            var x = New().State; Equip(x, controllers); var s = new GameSession(cfg, new MemorySaveStore(), x); Do(s, CommandKind.StartStage);
            Assert.That(s.State.isDebug, Is.False); return s;
        }
        private void AssertRejected(GameSession s, Action<RunState> corrupt, string reason)
        {
            var x = s.State; corrupt(x);
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), x), Throws.Exception, reason);
        }

        [Test] public void V112_ValidationRejectsAHandListThatCannotHappen()
        {
            var s = Ordinary("C46", "C50");
            AssertRejected(s, x => x.hand.disabledControllerIds = new[] { x.controllers[0].instanceId }, "no modifier disables a card on stage 1");
            AssertRejected(s, x => x.hand.disabledControllerIds = new[] { "ITEM_09999" }, "not a card of the row");
            AssertRejected(s, x => x.stage.disabledControllerIds = new[] { x.controllers[0].instanceId }, "no modifier fills the stage list");
            Do(s, CommandKind.Roll); Lock(s, s.State.hand.currentResults.Select(r => r.dieId).Take(2).ToArray()); Do(s, CommandKind.Submit);
            if (s.State.phase == "HandReady") Assert.That(() => new GameSession(cfg, new MemorySaveStore(), s.State), Throws.Nothing);
        }

        [Test] public void V112_ValidationRejectsABestHandStageScoreAboveTheRunRecord()
        {
            // The final boss of a normal run under B34: the stage score is one hand, so it never exceeds the record.
            var s = ShopAfterStage(cfg.stages.Length - 2, x => { x.cycles[x.cycles.Count - 1].modifierId = "B34"; x.isDebug = false; });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
            Assert.That(s.State.isDebug, Is.False); Assert.That(s.State.stage.modifierId, Is.EqualTo("B34"));
            string record = s.State.highestHandScore;
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), s.State), Throws.Nothing);
            AssertRejected(s, x => x.stage.score = ExactScoreMath.Add(record, "1"), "above the run's highest hand");
            // Controls: another final modifier, and 独木桥 lifted by the talisman, keep the sum, so the same score loads.
            var other = ShopAfterStage(cfg.stages.Length - 2, x => { x.cycles[x.cycles.Count - 1].modifierId = "B31"; x.isDebug = false; });
            Do(other, CommandKind.LeaveShop); Do(other, CommandKind.StartStage);
            var summed = other.State; summed.stage.score = ExactScoreMath.Add(summed.highestHandScore, "1");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), summed), Throws.Nothing, "B31 sums");
            string talisman = null;
            var lifted = ShopAfterStage(cfg.stages.Length - 2, x => { x.cycles[x.cycles.Count - 1].modifierId = "B34"; talisman = AddItem(x, "I08"); x.isDebug = false; });
            Do(lifted, CommandKind.LeaveShop); Do(lifted, CommandKind.StartStage); Do(lifted, CommandKind.UseItem, c => c.itemInstanceId = talisman);
            Assert.That(lifted.State.stage.modifierNullified, Is.True);
            var liftedState = lifted.State; liftedState.stage.score = ExactScoreMath.Add(liftedState.highestHandScore, "1");
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), liftedState), Throws.Nothing, "a lifted 独木桥 sums");
        }    }
}
