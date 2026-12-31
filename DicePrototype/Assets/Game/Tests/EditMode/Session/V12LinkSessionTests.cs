using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    public abstract class V12SessionSupport : SessionTestSupport
    {
        /// <summary>The shop after the stage with this index, with the settlement receipt kept consistent (as V10SessionTests.ShopAfterStage).</summary>
        protected GameSession ShopAfterStage(int index, Action<RunState> edit) => Edit(Shop(), x =>
        {
            var def = cfg.stages[index]; x.stage.stageIndex = index; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, index); x.stage.score = x.stage.target;
            x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
            x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind; edit(x);
        });

        /// <summary>5: the cards one shelf slot is drawn from, by the rule text; `omitted` are the cards already on offer and those of the
        /// groups that stay, `added` a slot bought with O05. The game's draws are replayed against it (V12SetSessionTests) and it is
        /// compared with the reference (V12GoldenFunctionTests).</summary>
        protected ControllerDefinition[] SlotPool(string setId, string trait, IEnumerable<string> held, IEnumerable<string> omitted, int slot, int slots, bool shelf, bool afterBoss, bool added, out string rule)
        {
            var have = new HashSet<string>(held); var gone = new HashSet<string>(omitted); rule = "normal";
            var left = cfg.controllers.Where(c => c.id != trait && !gone.Contains(c.id) && !(cfg.shop.uniqueControllerIds.Contains(c.id) && have.Contains(c.id))).OrderBy(c => c.id, StringComparer.Ordinal).ToArray(); if (!shelf || added) return left;
            var cheap = left.Where(c => c.buyPrice <= 4).ToArray(); if (slot == 0 && cheap.Length > 0) { rule = "lowPrice"; return cheap; }
            var focus = left.Where(c => (c.rarity == "uncommon" || c.rarity == "rare") && cfg.StartingSet(setId).shopFocusIds.Contains(c.id)).ToArray(); if (!afterBoss || slot == 0 || slot != slots - 1 || focus.Length == 0) return left; rule = "focus"; return focus;
        }
    }

    /// <summary>
    /// v1.2 (docs/specs/v12/RULES_DELTA.md 3.3 to 3.7, acceptance R-7, R-9, R-10, R-11): what the linked cards do in a run, past the
    /// score of one hand - C161 rises with every other growth, C46 doubles the growth of the card on its right, C102 lets C07 copy
    /// on the last submission, and C135 still counts the items used up in the stage. Growth is in hundredths: C161 +25 a card.
    /// </summary>
    public sealed class V12LinkSessionTests : V12SessionSupport
    {
        private static readonly int[] Fours = { 4, 4, 4, 4, 4 };
        private static readonly string[] Reds = { "red", "red", "red", "red", "red" };
        private static long[] Growth(GameSession s, string id) => s.State.controllers.Where(c => c.definitionId == id).Select(c => c.state.growth).ToArray();
        private static string InstanceOf(GameSession s, string id) => s.State.controllers.First(c => c.definitionId == id).instanceId;

        /// <summary>Five red 4s in the first stage, submitted: 20 x 13.5 x 4.5 = 1215 or more, which clears it.</summary>
        private GameSession Submitted(params string[] cards) => Submitted(null, cards);
        private GameSession Submitted(Action<RunState> edit, params string[] cards) { var s = Selecting(Fours, Reds, cards); if (edit != null) s = Edit(s, edit); Do(s, CommandKind.Submit); return s; }
        private GameSession Settled(params string[] cards) { var s = Submitted(cards); Do(s, CommandKind.EndStage); return s; }
        private GameSession ShopWith(params string[] cards) => Edit(Shop(), x => { x.gold = 200; Equip(x, cards); });

        private GameSession Force(GameSession s) => Edit(s, x =>
        {
            x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.hand.orderedLockedIds.Clear();
            foreach (var r in x.hand.currentResults) { x.dice.First(d => d.dieId == r.dieId).faces[0].baseColor = "red"; r.currentFaceId = "F01"; r.currentPip = 4; r.currentColor = "red"; r.hasRolled = true; r.remoteOverride = true; r.isLocked = true; x.hand.orderedLockedIds.Add(r.dieId); }
        });

        // ---- R-10, 3.7: the growths C161 rises with ----

        /// <summary>3.7-b, clearing a stage: C58 (+15), C59 (+3 for each of the two submissions left), C125 (+20, a record hand).</summary>
        [Test] public void V12_C161RisesWithTheGrowthsOfAStageClear()
        {
            var s = Settled("C58", "C161"); Assert.That(Growth(s, "C58"), Is.EqualTo(new[] { 15L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 25L }));
            s = Settled("C59", "C161"); Assert.That(Growth(s, "C59"), Is.EqualTo(new[] { 6L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 25L }), "one card grew, however much");
            s = Submitted(x => x.highestHandScore = "60", "C125", "C161"); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 0L })); Do(s, CommandKind.EndStage); Assert.That(Growth(s, "C125"), Is.EqualTo(new[] { 20L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 25L }));
            // 3.7-d: every card that grew counts, two copies of one card too; each C161 rises.
            s = Settled("C58", "C161", "C59", "C58", "C161"); Assert.That(Growth(s, "C58"), Is.EqualTo(new[] { 15L, 15L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 75L, 75L }), "three other cards; the other C161 is none of them");
        }

        /// <summary>3.7-b, the boss (C129) and the pressure challenge (C132).</summary>
        [Test] public void V12_C161RisesWithTheGrowthsOfABossAndAPressureChallenge()
        {
            var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = "B05"; Equip(x, "C129", "C132", "C161"); }); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); s = Force(s); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
            Assert.That(Growth(s, "C129"), Is.EqualTo(new[] { 250L })); Assert.That(Growth(s, "C132"), Is.EqualTo(new[] { 0L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 25L }));
            s = ShopAfterStage(0, x => Equip(x, "C129", "C132", "C161")); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.ChooseChallenge, c => c.risk = true); Do(s, CommandKind.StartStage); s = Force(s); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
            Assert.That(Growth(s, "C129"), Is.EqualTo(new[] { 0L })); Assert.That(Growth(s, "C132"), Is.EqualTo(new[] { 250L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 25L }));
        }

        /// <summary>3.7-b, items: one use grows C134 by 40 and C135 by 5.</summary>
        [Test] public void V12_C161RisesWithTheGrowthsOfAnItem()
        {
            string id = null; var s = Edit(Ready("C134", "C135", "C161"), x => id = AddItem(x, "I12")); Do(s, CommandKind.UseItem, c => c.itemInstanceId = id);
            Assert.That(Growth(s, "C134"), Is.EqualTo(new[] { 40L })); Assert.That(Growth(s, "C135"), Is.EqualTo(new[] { 5L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 50L }));
        }

        /// <summary>3.7-b, faces and levels: C60 in the shop (+50 a purchase) and through a card (+30, at the submission or the settlement),
        /// C61 bought, studied and through C43 (+50 a level).</summary>
        [Test] public void V12_C161RisesWithTheGrowthsOfFacesAndLevels()
        {
            string upgrade = null, hand = null; var s = Edit(ShopWith("C60", "C61", "C161"), x => { upgrade = PutOffer(x, "die_upgrade", "U01"); hand = PutOffer(x, "hand_upgrade", "pair"); });
            Do(s, CommandKind.Buy, c => { c.offerId = upgrade; c.targetDieId = "D001"; c.targetFaceId = "F02"; }); Assert.That((Growth(s, "C60")[0], Growth(s, "C61")[0], Growth(s, "C161")[0]), Is.EqualTo((50L, 0L, 25L)));
            Do(s, CommandKind.Buy, c => c.offerId = hand); Assert.That((Growth(s, "C60")[0], Growth(s, "C61")[0], Growth(s, "C161")[0]), Is.EqualTo((50L, 50L, 50L)));
            Do(s, CommandKind.Study, c => c.handId = "trips"); Assert.That((Growth(s, "C60")[0], Growth(s, "C61")[0], Growth(s, "C161")[0]), Is.EqualTo((50L, 100L, 75L)));
            Do(s, CommandKind.CustomDieUpgrade, c => { c.upgradeId = "U06"; c.targetDieId = "D001"; c.targetFaceIds = new[] { "F03", "F05" }; }); Assert.That((Growth(s, "C60")[0], Growth(s, "C161")[0]), Is.EqualTo((100L, 100L)), "one purchase, however many faces");

            s = Submitted(x => x.previousPrimaryHandId = "five_kind", "C43", "C61", "C161"); Assert.That((Growth(s, "C61")[0], Growth(s, "C161")[0]), Is.EqualTo((50L, 25L)), "the level C43 gives");
            // C36 raises the faces shown, C120 the lowest ones of every die at the end of the stage.
            s = Selecting(new[] { 2, 2 }, null, new[] { "C36", "C60", "C161" }); s = Edit(s, x => { foreach (var d in x.dice) d.faces[0].permanentPip = 2; }); Do(s, CommandKind.Submit); Assert.That((Growth(s, "C60")[0], Growth(s, "C161")[0]), Is.EqualTo((30L, 25L)), "at the submission, once for both faces");
            s = Submitted("C120", "C60", "C161"); Assert.That((Growth(s, "C60")[0], Growth(s, "C161")[0]), Is.EqualTo((0L, 0L))); Do(s, CommandKind.EndStage); Assert.That((Growth(s, "C60")[0], Growth(s, "C161")[0]), Is.EqualTo((30L, 25L)), "at the settlement");
        }

        /// <summary>3.7-b, the first sale of a shop: C51 +80, C100 +4 for each gold of the price (C50 costs 4). The next sale grows nothing.</summary>
        [Test] public void V12_C161RisesWithTheGrowthsOfASale()
        {
            var s = ShopWith("C51", "C100", "C161", "C50", "C13", "C51"); Do(s, CommandKind.Sell, c => c.itemInstanceId = InstanceOf(s, "C50"));
            Assert.That(Growth(s, "C51"), Is.EqualTo(new[] { 80L, 80L })); Assert.That(Growth(s, "C100"), Is.EqualTo(new[] { 16L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 75L }), "three cards grew");
            Do(s, CommandKind.Sell, c => c.itemInstanceId = InstanceOf(s, "C13")); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 75L }));
        }

        /// <summary>3.7-c: a roll (C62), the countdown of C141, a halving (C54), the catch-up of a bought card, a C161 that grows, the
        /// trait. Growth while C161 is copied goes to the real one only, once.</summary>
        [Test] public void V12_C161IgnoresTheOtherChanges()
        {
            var s = Ready("C62", "C161"); Do(s, CommandKind.Roll); Assert.That((Growth(s, "C62")[0], Growth(s, "C161")[0]), Is.EqualTo((1L, 0L)));
            s = Settled("C141", "C161"); Assert.That((Growth(s, "C141")[0], Growth(s, "C161")[0]), Is.EqualTo((1L, 0L)));
            s = Selecting(Fours, Reds, new[] { "C54", "C161" }); s = Edit(s, x => { x.previousPrimaryHandId = "pair"; x.controllers[0].state.growth = 100; }); Do(s, CommandKind.Submit); Assert.That(Growth(s, "C54")[0], Is.EqualTo(50)); Assert.That(Growth(s, "C161")[0], Is.EqualTo(0));
            string offer = null; s = Edit(ShopWith("C161"), x => { offer = PutOffer(x, "controller", "C58"); x.shop.offers.Single(o => o.offerId == offer).controller.state.growthCatchup = 30; x.controllerSlots = 5; });
            Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(s.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C161", "C58" })); Assert.That(Growth(s, "C161")[0], Is.EqualTo(0));
            s = Settled("C41", "C161", "C58"); Assert.That(Growth(s, "C161")[0], Is.EqualTo(25)); Assert.That(Growth(s, "C41")[0], Is.EqualTo(0));
            // The trait of the eight-sided set grows at a submission, and is no card (3.7-c). The first hand holds no real card but C161.
            s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = 1; c.startingSetId = "oct"; }); s = EditNormal(s, x => { int slots = x.controllerSlots; Equip(x, "C161"); x.controllerSlots = slots; }); Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll);
            s = EditNormal(s, x => { var pips = new HashSet<int>(); x.hand.orderedLockedIds.Clear(); foreach (var r in x.hand.currentResults) { var die = x.dice.Single(d => d.dieId == r.dieId); var face = die.faces.First(f => pips.Count >= 3 || !pips.Contains(f.permanentPip)); if (pips.Count < 3) { pips.Add(face.permanentPip); r.isLocked = true; x.hand.orderedLockedIds.Add(r.dieId); } r.currentFaceId = face.faceId; r.currentPip = face.permanentPip; r.currentColor = face.baseColor; } });
            Do(s, CommandKind.Submit); Assert.That(s.State.trait.definitionId, Is.EqualTo("C81")); Assert.That(s.State.trait.state.growth, Is.EqualTo(100)); Assert.That(Growth(s, "C161")[0], Is.EqualTo(0));
        }

        /// <summary>3.7-e: a C161 that is disabled when the growth happens does not rise. B25 takes one card out for each hand, and
        /// an item is used in the hand.</summary>
        [Test] public void V12_ADisabledC161DoesNotRise()
        {
            Func<int, (long, long)> boss = off =>
            {
                uint seed = 1; while (new GameRng(seed).NextIndex(3) != off) seed++; string id = null;
                var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = "B25"; Equip(x, "C134", "C13", "C161"); x.effectRngState = seed; id = AddItem(x, "I12"); }); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); Assert.That(s.State.hand.disabledControllerIds, Is.EqualTo(new[] { s.State.controllers[off].instanceId }));
                Do(s, CommandKind.UseItem, c => c.itemInstanceId = id); return (Growth(s, "C134")[0], Growth(s, "C161")[0]);
            };
            Assert.That(boss(1), Is.EqualTo((40L, 25L))); Assert.That(boss(2), Is.EqualTo((40L, 0L))); Assert.That(boss(0), Is.EqualTo((0L, 0L)), "a disabled card does not grow, so there is nothing to rise with");
        }

        // ---- R-9, 3.6: C46 ----

        /// <summary>The doubled growth is the one that is applied and shown; what a settlement grows is not doubled.</summary>
        [Test] public void V12_C46DoublesOnlyTheGrowthOfTheSubmission()
        {
            var s = Selecting(new[] { 1, 3, 6 }, null, new[] { "C46", "C81", "C46", "C58", "C161" }); s = Edit(s, x => x.stage.target = "1"); var r = Do(s, CommandKind.Submit);
            Assert.That(Growth(s, "C81"), Is.EqualTo(new[] { 200L })); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 25L }), "one card grew"); Assert.That(r.receipt.effects.Single(e => e.kind == "ControllerGrown" && e.sourceId == "C81").newValue, Is.EqualTo(200));
            Do(s, CommandKind.EndStage); Assert.That(Growth(s, "C58"), Is.EqualTo(new[] { 15L }), "3.6-c: a settlement is not doubled"); Assert.That(Growth(s, "C161"), Is.EqualTo(new[] { 50L }));
        }

        // ---- R-7, 3.3-a: C102 and C07 ----

        /// <summary>With C102 the last submission of the stage copies the first die onto the second one, with its material.</summary>
        [Test] public void V12_C102LetsC07CopyOnTheLastSubmission()
        {
            Func<int, int, string[], GameSession> play = (before, left, cards) =>
            {
                var s = Selecting(new[] { 1, 2 }, new[] { "red", "blue" }, cards); s = Edit(s, x => { x.dice[0].faces[2].permanentPip = 6; x.dice[0].isGlass = true; x.stage.submissionOrdinal = before; x.stage.remainingSubmissions = left; x.stage.target = "1"; });
                Do(s, CommandKind.Submit); return s;
            };
            var last = play(2, 1, new[] { "C102", "C07" }); Assert.That(last.State.lastEffects.Count(e => e.kind == "DieCopied"), Is.EqualTo(1)); Assert.That(last.State.dice[1].faces[2].permanentPip, Is.EqualTo(6)); Assert.That(last.State.dice[1].isGlass, Is.True);
            Assert.That(play(1, 2, new[] { "C102", "C07" }).State.lastEffects.Any(e => e.kind == "DieCopied"), Is.False, "neither the first nor the last"); Assert.That(play(2, 1, new[] { "C07" }).State.lastEffects.Any(e => e.kind == "DieCopied"), Is.False, "without C102");
        }

        // ---- R-11, 3.5: C135 counts the items used up in the stage ----

        private long[] Held(GameSession s) => new long[] { s.State.inventory.Count, s.State.stage.itemsUsedUp };
        /// <summary>What C135 counts for the hand on the table: 25 for each item, read off the score of one blue 1.</summary>
        private string Preview(GameSession s) => s.PreviewScore().score;

        [Test] public void V12_C135StillCountsAnItemUsedUpInTheStage()
        {
            // One blue 1: (1 + 25 x items) x (1 + 1). Two items held, one of them used: still two.
            string wide = null; var s = Edit(Selecting(new[] { 1 }, null, new[] { "C135" }), x => { wide = AddItem(x, "I12"); AddItem(x, "I06"); }); Assert.That(Preview(s), Is.EqualTo("102")); Assert.That(Held(s), Is.EqualTo(new[] { 2L, 0L }));
            Do(s, CommandKind.UseItem, c => c.itemInstanceId = wide); Assert.That(Held(s), Is.EqualTo(new[] { 1L, 1L }));
            // The use grew C135 by 0.05: the +1 of the hand's bonus side is in the growth value, so the score is read with that growth taken back.
            var same = Edit(s, x => x.controllers[0].state.growth = 0); Assert.That(Preview(same), Is.EqualTo("102"));
            Do(s, CommandKind.Submit); Assert.That(s.State.lastSubmission.snapshot.inventoryCount, Is.EqualTo(2), "8-b: the snapshot carries both");
        }

        [Test] public void V12_AKeyRingIsOneItemUntilAndAfterItsLastUse()
        {
            string key = null; var s = Edit(Selecting(new[] { 1, 2, 3, 4 }, null, new[] { "C135" }), x => key = AddItem(x, "I13"));
            for (int use = 1; use <= 3; use++) { Do(s, CommandKind.UnlockDie, c => c.targetDieId = "D00" + use); Assert.That(Held(s), Is.EqualTo(use < 3 ? new[] { 1L, 0L } : new[] { 0L, 1L }), "use " + use); }
        }

        /// <summary>3.5-c, 3.5-d: a sold item is gone; the count starts again with the next stage; a save keeps it.</summary>
        [Test] public void V12_TheCountIsSavedAndStartsAgainWithTheNextStage()
        {
            string wide = null; var s = Edit(Selecting(Fours, Reds, new[] { "C135" }), x => { wide = AddItem(x, "I12"); AddItem(x, "I06"); AddItem(x, "I07"); }); Do(s, CommandKind.UseItem, c => c.itemInstanceId = wide); Assert.That(Held(s), Is.EqualTo(new[] { 2L, 1L }));
            var options = new[] { s.State }; Assert.That(new GameSession(cfg, new MemorySaveStore(), options[0]).State.stage.itemsUsedUp, Is.EqualTo(1), "a loaded run goes on with it");
            Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue); long before = s.State.stage.itemsUsedUp;
            Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.inventory.First(i => i.contentId == "I06").instanceId); Assert.That(s.State.stage.itemsUsedUp, Is.EqualTo(before), "3.5-c: sold, not used"); Assert.That(s.State.inventory.Count, Is.EqualTo(1));
            Do(s, CommandKind.LeaveShop); Assert.That(Held(s), Is.EqualTo(new[] { 1L, 0L })); Do(s, CommandKind.StartStage); Assert.That(Held(s), Is.EqualTo(new[] { 1L, 0L }));
        }

        /// <summary>8-c: what a save may hold.</summary>
        [Test] public void V12_ASaveCannotHoldAnImpossibleCount()
        {
            var fresh = New(); Assert.That(() => Edit(fresh, x => x.stage.itemsUsedUp = 1), Throws.Exception, "a stage that has not started"); var started = Ready(); Assert.That(() => Edit(started, x => x.stage.itemsUsedUp = -1), Throws.Exception); Assert.That(() => Edit(started, x => x.stage.itemsUsedUp = 1), Throws.Nothing, "a debug workspace may set it");
            Assert.That(() => EditNormal(started, x => { x.stage.itemsUsedUp = 1; }), Throws.Exception, "a normal run has used no item");
        }
    }
}
