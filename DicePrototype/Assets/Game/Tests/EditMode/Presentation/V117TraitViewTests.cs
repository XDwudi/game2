using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 3-c, 3-h, 4, 4-h): what the display layer says of a run's trait: its name
    /// ("特性·卡名"), its reading by the function a held card is read by, its source id in a committed receipt, and what the
    /// new-run panel reads of the seven sets. Pure logic; runs in the .NET host too.
    /// </summary>
    public sealed class V117TraitViewTests
    {
        /// <summary>The card slots the calibration of 2026-12-25 is confirming (briefs/N1B_POLISH.md, B1), put into a configuration in
        /// memory only.</summary>
        private static class CandidateSlots117
        {
            public static void Apply(GameConfig cfg)
            {
                foreach (var (id, start, limit) in new[] { ("std", 5, 7), ("red", 3, 5), ("elite", 3, 5), ("ladder", 4, 6), ("pairs", 4, 6), ("gold", 3, 5), ("oct", 3, 5) })
                { var set = cfg.StartingSet(id); set.initialControllerSlots = start; set.maxOrdinaryControllerSlots = limit; }
            }
        }
        private GameConfig cfg;
        private string folder;
        private int commands;
        [SetUp] public void Setup()
        {
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate();
            folder = Path.Combine(Path.GetTempPath(), "dicecraft-v117-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder); commands = 0;
        }
        [TearDown] public void Teardown() { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        private FormalRecordStore Store() => new FormalRecordStore(Path.Combine(folder, FormalRecordStore.FileName));

        private CommandResult Do(GameSession s, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var c = new SessionCommand { kind = kind, commandId = "v117_" + (++commands), expectedActionSequence = s.State == null ? 0 : s.State.actionSequence };
            configure?.Invoke(c); var r = s.Execute(c); Assert.That(r.accepted, Is.True, kind + ": " + r.error); return r;
        }
        /// <summary>A normal run of a set in its first hand with every die on the given face and locked.</summary>
        private GameSession Hand(string set, params int[] faces)
        {
            var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = 5; c.startingSetId = set; }); Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll);
            var x = s.State; x.hand.currentResults.Clear(); x.hand.orderedLockedIds.Clear(); x.phase = "Selecting";
            for (int i = 0; i < x.dice.Count; i++)
            {
                var face = x.dice[i].faces[faces[i] - 1]; bool locked = faces.Length == x.dice.Count;
                x.hand.currentResults.Add(new DieHandState { dieId = x.dice[i].dieId, currentFaceId = face.faceId, currentPip = face.permanentPip, currentColor = face.baseColor, hasRolled = true, isLocked = locked });
                if (locked) x.hand.orderedLockedIds.Add(x.dice[i].dieId);
            }
            return new GameSession(cfg, new MemorySaveStore(), x);
        }

        [Test] public void V117_ATraitIsNamedApartFromItsCard()
        {
            Assert.That(TraitView117.Name(cfg, "C83"), Is.EqualTo("特性·顺水推舟"));
            Assert.That(TraitView117.IsTrait(ControllerRules.TraitSourceId), Is.True); Assert.That(TraitView117.IsTrait("ITEM_00001"), Is.False); Assert.That(TraitView117.IsTrait(null), Is.False);
            Assert.That(TraitView117.SourceName(cfg, ControllerRules.TraitSourceId, "C81"), Is.EqualTo("特性·散兵游勇"));
            Assert.That(TraitView117.SourceName(cfg, "ITEM_00001", "C81"), Is.EqualTo("散兵游勇"));
            foreach (var set in cfg.startingSets.Where(s => s.traitControllerId != "")) Assert.That(TraitView117.Name(cfg, set.traitControllerId), Is.EqualTo("特性·" + cfg.Controller(set.traitControllerId).displayName));
        }

        /// <summary>3-h: the reading of a trait that grows is the one of the same card at one star with the same state, halved by
        /// the same function; a trait that does not grow has none.</summary>
        [Test] public void V117_ATraitReadsAsItsCardDoes()
        {
            var trait = new TraitState { definitionId = "C83" }; trait.state.growth = 450;
            foreach (bool halved in new[] { false, true }) Assert.That(TraitView117.Reading(cfg, trait, halved), Is.EqualTo(CardFaceView116.GrowthReading(cfg, "C83", 1, new ControllerDynamicState { growth = 450 }, halved)));
            Assert.That(TraitView117.Reading(cfg, trait, false), Is.EqualTo("牌型倍率 +24.5")); Assert.That(TraitView117.Reading(cfg, new TraitState { definitionId = "C81" }, false), Is.EqualTo("牌型倍率 +5"));
            Assert.That(TraitView117.Reading(cfg, new TraitState { definitionId = "C25" }, false), Is.Null); Assert.That(TraitView117.Reading(cfg, null, false), Is.Null); Assert.That(TraitView117.Reading(cfg, new TraitState(), false), Is.Null);
        }

        /// <summary>4: the panel's cell of every set names its trait and its slots; the standard set has no trait; no set gives a card.</summary>
        [Test] public void V117_EverySetsCellNamesItsTraitAndItsSlots()
        {
            var sets = NewRunView116.Sets(cfg, Store(), "std");
            Assert.That(sets.Select(s => s.id), Is.EqualTo(new[] { "std", "red", "elite", "ladder", "pairs", "gold", "oct" }));
            Assert.That(sets.Select(s => s.traitId), Is.EqualTo(new[] { "", "C25", "C103", "C83", "C86", "C89", "C81" }));
            Assert.That(sets.Select(s => s.trait), Is.EqualTo(new[] { "", "特性·红运当头", "特性·精兵简政", "特性·顺水推舟", "特性·三三得九", "特性·金玉满堂", "特性·散兵游勇" }));
            Assert.That(sets.Select(s => s.slots), Is.EqualTo(new[] { "栏位 5，最多 7", "栏位 4，最多 6", "栏位 4，最多 6", "栏位 5，最多 7", "栏位 5，最多 7", "栏位 4，最多 6", "栏位 4，最多 6" }));
            Assert.That(sets.All(s => s.startCards == ""), Is.True);
            foreach (var set in cfg.startingSets) Assert.That(NewRunView116.Preview(cfg, set.id).trait?.definitionId ?? "", Is.EqualTo(set.traitControllerId), set.id);
        }

        /// <summary>N1-C, N1B B1: what each set costs. The slots part is there where the start or the limit is not the standard set's,
        /// with the configuration's numbers, whatever they are: as many fewer at both is one number, anything else names both; the
        /// set's own part follows it.</summary>
        [Test] public void V117_ASetsCostFollowsTheConfiguredSlots()
        {
            string Slots(string id) { var s = cfg.StartingSet(id); return "栏位开局 " + s.initialControllerSlots + " 个，最多 " + s.maxOrdinaryControllerSlots + " 个"; }
            void Check(string id, string own)
            {
                StartingSetDefinition set = cfg.StartingSet(id), std = cfg.StartingSet("std"); bool other = set.initialControllerSlots != std.initialControllerSlots || set.maxOrdinaryControllerSlots != std.maxOrdinaryControllerSlots;
                int fewer = std.initialControllerSlots - set.initialControllerSlots; bool even = fewer > 0 && fewer == std.maxOrdinaryControllerSlots - set.maxOrdinaryControllerSlots;
                string cost = even ? "少 " + fewer + " 个卡牌栏位" + (own == "" ? "" : "；" + own) : other ? own == "" ? "卡牌" + Slots(id) : Slots(id) + "；" + own : own == "" ? "没有代价" : own;
                Assert.That(NewRunView116.Cost(cfg, id), Is.EqualTo(cost), id); Assert.That(NewRunView116.CostLine(cfg, id), Is.EqualTo(cost == "没有代价" ? cost : "代价 " + cost), id);
                Assert.That(NewRunView116.Set(cfg, Store(), id, "std").costLine, Is.EqualTo(NewRunView116.CostLine(cfg, id)), id);
            }
            void All()
            {
                Check("std", ""); Check("red", ""); Check("gold", ""); Check("elite", "永久骰越多，倍率越低"); Check("ladder", "很难凑同点"); Check("pairs", "凑不出两组对子就没有加成"); Check("oct", "同点更难凑");
            }
            All(); Assert.That(NewRunView116.Cost(cfg, "std"), Is.EqualTo("没有代价"));
            // The calibration's candidates (N1B B1), in the words a player reads.
            CandidateSlots117.Apply(cfg); All();
            Assert.That(new[] { "std", "red", "elite", "ladder", "pairs", "gold", "oct" }.Select(id => NewRunView116.CostLine(cfg, id)), Is.EqualTo(new[] { "没有代价", "代价 少 2 个卡牌栏位", "代价 少 2 个卡牌栏位；永久骰越多，倍率越低",
                "代价 少 1 个卡牌栏位；很难凑同点", "代价 少 1 个卡牌栏位；凑不出两组对子就没有加成", "代价 少 2 个卡牌栏位", "代价 少 2 个卡牌栏位；同点更难凑" }));
            // Other numbers: only the start, only the limit, fewer at both but not as many, more than the standard set at both, and none.
            var standard = cfg.StartingSet("std"); void Set(string id, int start, int limit) { var s = cfg.StartingSet(id); s.initialControllerSlots = standard.initialControllerSlots + start; s.maxOrdinaryControllerSlots = standard.maxOrdinaryControllerSlots + limit; }
            Set("ladder", -1, 0); Set("oct", 0, -1); Set("elite", -2, -1); Set("gold", 1, 1); Set("red", 0, 0); All();
            Assert.That(NewRunView116.Cost(cfg, "red"), Is.EqualTo("没有代价")); Assert.That(NewRunView116.Cost(cfg, "ladder"), Is.EqualTo(Slots("ladder") + "；很难凑同点"));
            Assert.That(NewRunView116.Cost(cfg, "elite"), Is.EqualTo(Slots("elite") + "；永久骰越多，倍率越低")); Assert.That(NewRunView116.Cost(cfg, "gold"), Is.EqualTo("卡牌" + Slots("gold")));
        }

        /// <summary>N1-C: the trait's line and the faces by which a cell shows a set's dice.</summary>
        [Test] public void V117_ASetsCellShowsItsTraitAndItsTellingFaces()
        {
            foreach (var set in cfg.startingSets) Assert.That(NewRunView116.TraitLine(cfg, set.id), Is.EqualTo(set.traitControllerId == "" ? "没有特性" : "特性 " + cfg.Controller(set.traitControllerId).displayName), set.id);
            var sets = NewRunView116.Sets(cfg, Store(), "std").ToDictionary(s => s.id, s => s.faces); string Pips(string id) => string.Join(" ", sets[id].Select(die => string.Join("+", die.Select(f => f.permanentPip))));
            foreach (var set in cfg.startingSets) Assert.That(sets[set.id].Length, Is.EqualTo(set.dice.Length), set.id + ": as many as its dice");
            Assert.That(new[] { "std", "red", "elite", "ladder", "pairs", "gold", "oct" }.Select(Pips), Is.EqualTo(new[] { "1 2 3 4 5", "1 2 3 4 5", "1 2 3", "1+2 2+3 3+4 4+5 5+6", "2 2 5 5 1", "6 6 6 6 6", "1 3 5 7 8" }));
            Assert.That(sets["red"].Select(d => d[0].baseColor == "red"), Is.EqualTo(new[] { true, true, false, true, false })); Assert.That(sets["std"].Select(d => d[0].baseColor == "red"), Is.EqualTo(new[] { true, false, false, true, false }), "the standard die has a red 1 and a red 4");
            Assert.That(sets.ToDictionary(s => s.Key, s => s.Value.SelectMany(d => d).Any(f => f.isGold)).Where(s => s.Value).Select(s => s.Key), Is.EqualTo(new[] { "gold" })); Assert.That(sets["gold"].All(d => d[0].isGold), Is.True);
            foreach (var set in sets) Assert.That(set.Value.SelectMany(d => d).All(f => cfg.KindOfFace(f.faceId).id == GameConfig.EightSidedKindId), Is.EqualTo(set.Key == "oct"), set.Key);
        }

        /// <summary>4-h: a remembered set the configuration no longer has (blue, crowd), an unknown one, none, or one that is not
        /// open reads as the standard set.</summary>
        [Test] public void V117_ARememberedSetThatIsGoneReadsAsTheStandardSet()
        {
            var store = Store();
            foreach (string id in new[] { "blue", "crowd", "purple", "", null, "std", "red", "oct" }) Assert.That(NewRunView116.RememberedSet(cfg, store, id), Is.EqualTo("std"), "before a clear: " + id);
            store.NoteRun(new RunState { runId = "r", startingSetId = "std", difficultyId = "D1", phase = "RunWon", highestHandScore = "100" });
            foreach (string id in new[] { "blue", "crowd", "purple", "", null, "std" }) Assert.That(NewRunView116.RememberedSet(cfg, store, id), Is.EqualTo("std"), "after a clear: " + id);
            foreach (string id in new[] { "red", "elite", "ladder", "pairs", "gold", "oct" }) Assert.That(NewRunView116.RememberedSet(cfg, store, id), Is.EqualTo(id));
        }

        /// <summary>
        /// 3-c, 3-h: the committed receipt of a submission shows the trait as a source of its own ("TRAIT", never a card's
        /// instance). The traits that add to the hand multiplier (C83 on the ladder set's straight 1-2-3-4-5, C81 on five
        /// different pips of the eight-sided set) stand in the note of the hand step, as their cards do, and grow after the
        /// score; the multiplier traits (C86 on two pairs, C89 on a gold 6, C103 on three dice) are a scoring event; C25 is
        /// the merge of the red dice. A hand that does not trigger the trait shows none of it.
        /// </summary>
        [Test] public void V117_AReceiptShowsTheTraitAsASourceOfItsOwn()
        {
            const string T = ControllerRules.TraitSourceId;
            foreach (var row in new[]
            {
                (set: "ladder", card: "C83", note: "C83:2000:TRAIT", hit: new[] { 1, 1, 1, 1, 1 }, miss: new[] { 1, 1, 4, 4, 4 }), // 1 2 3 4 5; 1 2 4 5 6
                (set: "oct", card: "C81", note: "C81:500:TRAIT", hit: new[] { 1, 3, 5, 7, 8 }, miss: new[] { 1, 1, 5, 7, 8 }),
                (set: "pairs", card: "C86", note: null, hit: new[] { 2, 2, 3, 3, 5 }, miss: new[] { 2, 2, 3, 4, 5 }),
                (set: "gold", card: "C89", note: null, hit: new[] { 6, 2, 3, 3, 5 }, miss: new[] { 5, 2, 3, 3, 5 }),
                (set: "elite", card: "C103", note: null, hit: new[] { 2, 3, 5 }, miss: null),
                (set: "red", card: "C25", note: null, hit: new[] { 1, 2, 4, 4, 5 }, miss: new[] { 3, 3, 5, 6, 6 }),
            })
                foreach (var faces in new[] { row.hit, row.miss })
                {
                    if (faces == null) continue; bool hits = faces == row.hit; string why = row.set + (hits ? " triggered" : " not triggered");
                    var s = Hand(row.set, faces); var before = s.State; var result = Do(s, CommandKind.Submit);
                    var receipt = PresentationReceiptAdapter.BuildCommitted(result, before, s.State, cfg); var record = result.receipt.submission;
                    Assert.That(record.breakdown.triggeredSourceIds.Contains(T), Is.EqualTo(hits), why);
                    var hand = ScoreExplanation.Build(record.snapshot, record.breakdown, cfg).global.Single(x => x.kind == "hand");
                    Assert.That(hand.note ?? "", Is.EqualTo(hits ? row.note ?? "" : ""), why); if (hits && row.note != null) Assert.That(TraitView117.NoteName(cfg, hand.note), Is.EqualTo("特性·" + cfg.Controller(row.card).displayName), why);
                    bool own = hits && row.note == null; // an event of its own
                    var scoring = receipt.Events.Where(e => e.IsScoring && e.EmitterId == T).ToArray(); var grown = receipt.Events.Where(e => e.EffectFamily == "ControllerGrown").ToArray();
                    Assert.That(scoring.Length, Is.EqualTo(own ? 1 : 0), why); Assert.That(receipt.ScoringEmitterIds.Contains(T), Is.EqualTo(own), why); Assert.That(grown.Length, Is.EqualTo(hits && row.note != null ? 1 : 0), why);
                    foreach (var e in scoring.Concat(grown))
                    {
                        Assert.That((e.EmitterId, e.AbilityId), Is.EqualTo((T, row.card)), why); Assert.That(TraitView117.SourceName(cfg, e.EmitterId, e.AbilityId), Is.EqualTo("特性·" + cfg.Controller(row.card).displayName), why);
                    }
                    if (own) Assert.That(scoring[0].EffectFamily, Is.EqualTo(row.card == "C25" ? "red_group_merge" : "controller"), why);
                    Assert.That(s.CurrentTrait().growth, Is.EqualTo(grown.Length * (long)cfg.Controller(row.card).parameters.growthEvent), why);
                }
            // Beside the trait's own card the two stand apart: the note names both.
            Assert.That("C83:2000:TRAIT,C84:150".Split(',').Select(p => TraitView117.NoteName(cfg, p)), Is.EqualTo(new[] { "特性·顺水推舟", cfg.Controller("C84").displayName }));
        }
    }
}
