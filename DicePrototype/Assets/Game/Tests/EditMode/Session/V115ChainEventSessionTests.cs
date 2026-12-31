using System;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;

namespace DiceCraft.Tests
{
    public sealed class V115ChainEventSessionTests : SessionTestSupport
    {
        [TestCase(2, 3, 30)]
        [TestCase(6, 6, 0)]
        public void V115_C60_SubmissionCountsOneEventOnlyWhenPermanentFacesChange(int pip, int afterPip, int growth)
        {
            // §6.3 and signed C36 text: 2→3 on two permanent faces counts once (+0.30). At 6 both
            // faces are capped, so the submission adds nothing. Replaying either receipt adds nothing.
            using var store = new SaveFixture(cfg);
            var s = Start(store, pip, "C36", "C60");
            RollAndLock(s, "D001", "D002");
            var shown = s.State.hand.currentResults.Where(r => r.isLocked).ToArray();
            Assert.That(shown.Select(r => Face(s.State, r.dieId, r.currentFaceId).permanentPip), Is.EqualTo(new[] { pip, pip }));
            AssertGrowth(s, "C60", 0);

            var submit = Do(s, CommandKind.Submit);
            Assert.That(shown.Select(r => Face(s.State, r.dieId, r.currentFaceId).permanentPip), Is.EqualTo(new[] { afterPip, afterPip }));
            AssertGrowth(s, "C60", growth);
            s = Reopen(s, store);
            AssertGrowth(s, "C60", growth);
            Replay(s, submit);
            AssertGrowth(s, "C60", growth);
        }

        [Test]
        public void V115_C60_SettlementCountsAllPermanentFaceChangesOnce()
        {
            // §6.3 and v1.1.1 §6: C120 raises the first three tied 4s of each of five dice. All 15 changed
            // faces belong to one settlement, so growth is 0 before EndStage and 30 afterwards.
            using var store = new SaveFixture(cfg);
            var s = Start(store, 4, "C120", "C60");
            RollAndLock(s, "D001", "D002", "D003", "D004", "D005");
            Do(s, CommandKind.Submit);
            AssertGrowth(s, "C60", 0);
            Assert.That(s.State.dice.SelectMany(d => d.faces).Count(f => f.permanentPip == 5), Is.Zero);

            var settle = Do(s, CommandKind.EndStage);
            Assert.That(s.State.dice.Select(d => d.faces.Count(f => f.permanentPip == 5)), Is.EqualTo(new[] { 3, 3, 3, 3, 3 }));
            AssertGrowth(s, "C60", 30);
            s = Reopen(s, store);
            AssertGrowth(s, "C60", 30);
            Replay(s, settle);
            Do(s, CommandKind.Continue);
            AssertGrowth(s, "C60", 30);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void V115_C60_ATwoFaceShopUpgradeGrowsOnce(bool custom)
        {
            // §6.3 and v1.1.1 §7: a shelf or custom U06 that gilds two faces is one purchase (+0.50).
            using var store = new SaveFixture(cfg);
            string offer = null;
            var s = Edit(Shop(), x =>
            {
                x.gold = 100;
                Equip(x, "C60");
                if (!custom) offer = PutOffer(x, "die_upgrade", "U06");
            }, store);
            AssertGrowth(s, "C60", 0);
            var purchase = Do(s, custom ? CommandKind.CustomDieUpgrade : CommandKind.Buy, c =>
            {
                if (custom) c.upgradeId = "U06";
                else c.offerId = offer;
                c.targetDieId = "D001";
                c.targetFaceIds = new[] { "F02", "F05" };
            });
            Assert.That(s.State.dice.Single(d => d.dieId == "D001").faces.Where(f => f.isGold).Select(f => f.faceId),
                Is.EquivalentTo(new[] { "F02", "F05" }));
            AssertGrowth(s, "C60", 50);
            s = Reopen(s, store);
            AssertGrowth(s, "C60", 50);
            Replay(s, purchase);
            AssertGrowth(s, "C60", 50);
        }

        [Test]
        public void V115_C161_CountsEachOtherGrowingInstanceOnceAndIgnoresOtherC161s()
        {
            // §4.3, §6.2 and §6.5: each real C14 grows +0.20 on the sole odd die, so g=2 even though the cards
            // share an ID. Each C161 adds its pre-growth +1, then grows by 2 × 0.25 = 0.50.
            using var store = new SaveFixture(cfg);
            var s = Start(store, 3, "C161", "C14", "C161", "C14");
            RollAndLock(s, "D001");
            var submit = Do(s, CommandKind.Submit);
            var b = s.State.lastSubmission.breakdown;
            Assert.That(b.additiveEntries.Where(e => e.abilityId == "C161").Select(e => e.amount100), Is.EqualTo(new long[] { 100, 100 }));
            Assert.That(b.afterScorePlan.growthChanges.Select(g => g.ownerInstanceId), Is.EqualTo(s.State.controllers.Select(c => c.instanceId)));
            Assert.That(b.afterScorePlan.growthChanges.Select(g => g.delta), Is.EqualTo(new long[] { 50, 20, 50, 20 }));
            AssertGrowth(s, "C14", 20, 20);
            AssertGrowth(s, "C161", 50, 50);
            s = Reopen(s, store);
            AssertGrowth(s, "C161", 50, 50);
            Replay(s, submit);
            AssertGrowth(s, "C161", 50, 50);
        }

        [Test]
        public void V115_C161_TwoCopiesWithNoOtherGrowthCannotGrowEachOther()
        {
            // §5 and §6.5: both copies score their +1, but the plan has g=0 and neither gains any growth.
            using var store = new SaveFixture(cfg);
            var s = Start(store, 3, "C161", "C161");
            RollAndLock(s, "D001");
            Do(s, CommandKind.Submit);
            Assert.That(s.State.lastSubmission.breakdown.additiveEntries.Where(e => e.abilityId == "C161").Select(e => e.amount100),
                Is.EqualTo(new long[] { 100, 100 }));
            Assert.That(s.State.lastSubmission.breakdown.afterScorePlan.growthChanges, Is.Empty);
            AssertGrowth(s, "C161", 0, 0);
            AssertGrowth(Reopen(s, store), "C161", 0, 0);
        }

        [Test]
        public void V12_C161_GrowsWithACardThatGrowsAtTheSettlementOrTheSaleButNotWithTheRolls()
        {
            // §6.5 and v1.1.1 §5: one roll grows C62 by 1. Two remaining submissions grow C59 by 2 × 3 = 6
            // at settlement. The first sale grows C51 by 0.80. None is part of a submission growth plan.
            // v1.2 (RULES_DELTA v12 3.7; T-209; was V115_C161_IgnoresGrowthFromRollingSettlingAndSelling): the settlement and the
            // sale each raise C161 by 0.25; the rolls C62 counts do not.
            using var store = new SaveFixture(cfg);
            var s = Start(store, 4, "C161", "C62", "C59", "C51", "C13");
            RollAndLock(s, "D001", "D002", "D003", "D004", "D005");
            AssertGrowth(s, "C62", 1);
            AssertGrowth(s, "C161", 0);
            Do(s, CommandKind.Submit);
            Assert.That(s.State.lastSubmission.breakdown.afterScorePlan.growthChanges, Is.Empty);
            AssertGrowth(s, "C161", 0);
            Do(s, CommandKind.EndStage);
            AssertGrowth(s, "C59", 6);
            AssertGrowth(s, "C161", 25);
            Do(s, CommandKind.Continue);
            string sold = s.State.controllers.Single(c => c.definitionId == "C13").instanceId;
            Do(s, CommandKind.Sell, c => c.itemInstanceId = sold);
            AssertGrowth(s, "C51", 80);
            AssertGrowth(s, "C161", 50);
            AssertGrowth(Reopen(s, store), "C161", 50);
        }

        [Test]
        public void V115_C135_OneConsumableUseGrowsOnceAndCannotBeCountedAgain()
        {
            // §6.4: one accepted I06 grants one submission and grows C135 by 5. Replay and a fresh request
            // for the now-consumed item add 0. The target is the item-use event, regardless of the item's effect.
            using var store = new SaveFixture(cfg);
            string item = null;
            var s = Edit(New(), x => { Equip(x, "C135"); item = AddItem(x, "I06"); }, store);
            Do(s, CommandKind.StartStage);
            AssertGrowth(s, "C135", 0);
            int before = s.State.stage.remainingSubmissions;
            var use = Do(s, CommandKind.UseItem, c => c.itemInstanceId = item);
            Assert.That(s.State.stage.remainingSubmissions, Is.EqualTo(before + 1));
            Assert.That(s.State.inventory, Is.Empty);
            AssertGrowth(s, "C135", 5);
            s = Reopen(s, store);
            AssertGrowth(s, "C135", 5);
            Replay(s, use);
            var second = Command(s, CommandKind.UseItem);
            second.itemInstanceId = item;
            Assert.That(s.Execute(second).accepted, Is.False);
            Assert.That(s.State.stage.remainingSubmissions, Is.EqualTo(before + 1));
            AssertGrowth(s, "C135", 5);
        }

        [Test]
        public void V115_C135_KeyRingCountsEachChargeButTheFreeUnlockCountsNone()
        {
            // §6.4 and v1.1.1 §8: C154 is free (0). I13's three charges grow C135 0→5→10→15,
            // even though the first two uses leave the same item in the inventory. A fourth use is refused.
            using var store = new SaveFixture(cfg);
            string key = null;
            var s = Edit(New(), x => { Equip(x, "C135", "C154"); key = AddItem(x, "I13"); }, store);
            Do(s, CommandKind.StartStage);
            RollAndLock(s, "D001", "D002", "D003", "D004", "D005");
            Do(s, CommandKind.UnlockDie, c => c.targetDieId = "D001");
            Assert.That(s.State.inventory.Single().usesRemaining, Is.EqualTo(3));
            AssertGrowth(s, "C135", 0);

            for (int charge = 1; charge <= 3; charge++)
            {
                string target = "D00" + (charge + 1);
                var unlock = Do(s, CommandKind.UnlockDie, c => c.targetDieId = target);
                Assert.That(unlock.receipt.effects.Count(e => e.kind == "ItemUsed" && e.sourceId == "I13"), Is.EqualTo(1));
                Assert.That(s.State.inventory.Where(i => i.instanceId == key).Select(i => i.usesRemaining),
                    Is.EqualTo(charge < 3 ? new[] { 3 - charge } : Array.Empty<int>()));
                AssertGrowth(s, "C135", charge * 5);
                s = Reopen(s, store);
                AssertGrowth(s, "C135", charge * 5);
                Replay(s, unlock);
            }
            var noCharge = Command(s, CommandKind.UnlockDie);
            noCharge.targetDieId = "D005";
            Assert.That(s.Execute(noCharge).accepted, Is.False);
            Assert.That(s.State.hand.orderedLockedIds, Is.EqualTo(new[] { "D005" }));
            AssertGrowth(s, "C135", 15);
        }

        // Equal, non-glass physical faces make the dice predictable while the normal roll and lock commands run.
        private GameSession Start(SaveFixture store, int pip, params string[] cards)
        {
            var s = Edit(New(), x =>
            {
                Equip(x, cards);
                foreach (var face in x.dice.SelectMany(d => d.faces))
                {
                    face.permanentPip = pip;
                    face.baseColor = "red";
                }
            }, store);
            Do(s, CommandKind.StartStage);
            return s;
        }

        private void RollAndLock(GameSession s, params string[] dice)
        {
            Do(s, CommandKind.Roll);
            Lock(s, dice);
        }

        private static FaceState Face(RunState state, string die, string face) =>
            state.dice.Single(d => d.dieId == die).faces.Single(f => f.faceId == face);

        private static void AssertGrowth(GameSession s, string card, params long[] expected) =>
            Assert.That(s.State.controllers.Where(c => c.definitionId == card).Select(c => c.state.growth), Is.EqualTo(expected), card);

        private GameSession Reopen(GameSession live, SaveFixture store)
        {
            var loaded = store.Load();
            Assert.That(loaded, Is.Not.Null, "The last command must leave a loadable save.");
            Assert.That(GameSession.StateHash(loaded), Is.EqualTo(GameSession.StateHash(live.State)));
            return new GameSession(cfg, store, loaded);
        }

        private static void Replay(GameSession s, CommandResult committed)
        {
            var before = GameSession.StateHash(s.State);
            var replay = s.Execute(committed.receipt.command);
            Assert.That(replay.duplicate, Is.True, replay.error);
            Assert.That(GameSession.StateHash(s.State), Is.EqualTo(before));
        }

        private sealed class SaveFixture : ISaveStore, IDisposable
        {
#if UNITY_5_3_OR_NEWER
            private readonly GameConfig cfg;
            private readonly string folder;
            private readonly string path;
            private readonly AtomicSaveStore store;

            public SaveFixture(GameConfig config)
            {
                cfg = config;
                folder = System.IO.Path.Combine(UnityEngine.Application.temporaryCachePath, "W9D_" + Guid.NewGuid().ToString("N"));
                path = System.IO.Path.Combine(folder, "debug-run.json");
                store = new AtomicSaveStore(path, cfg, SaveSlotPolicy.Debug);
            }

            public void Save(RunState state) => store.Save(state);
            public RunState Load() => new AtomicSaveStore(path, cfg, SaveSlotPolicy.Debug).Load();
            public void Dispose()
            {
                if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
            }
#else
            private static readonly System.Text.Json.JsonSerializerOptions Options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
            private string payload;

            public SaveFixture(GameConfig config) { }
            public void Save(RunState state) => payload = System.Text.Json.JsonSerializer.Serialize(state, Options);
            public RunState Load() => System.Text.Json.JsonSerializer.Deserialize<RunState>(payload, Options);
            public void Dispose() { }
#endif
        }
    }
}
