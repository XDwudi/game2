using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 3, 4, 7): the trait of a starting set through a whole run - it scores from the
    /// first hand, grows, goes on into endless mode and is saved; its card never appears in the run; a debug workspace has none -
    /// and what a normal save of p1.1.7 may hold. The runs here are normal runs, not debug workspaces. Scores are worked out by
    /// hand from the rule text.
    /// </summary>
    public sealed class V117TraitSessionTests : SessionTestSupport
    {
        private static readonly Dictionary<string, string> Traits = new Dictionary<string, string> { ["red"] = "C25", ["elite"] = "C103", ["ladder"] = "C83", ["pairs"] = "C86", ["gold"] = "C89", ["oct"] = "C81" };
        private GameSession NewSet(string set, uint seed = 1) { var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = seed; c.startingSetId = set; }); return s; }
        private void Hold(RunState x, params string[] cards) { int slots = x.controllerSlots; Equip(x, cards.Select(c => c.Split(':')[0]).ToArray()); for (int i = 0; i < cards.Length; i++) if (cards[i].Contains(":")) x.controllers[i].star = 2; x.controllerSlots = slots; }
        /// <summary>The next hand of a normal run, rolled out: die i shows the side `sides[i]` and is locked in that order; the
        /// other dice show their side 1 and stay in the pool.</summary>
        private GameSession Deal(GameSession s, params int[] sides) => EditNormal(s, x =>
        {
            x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.hand.orderedLockedIds.Clear(); var dice = x.dice.OrderBy(d => d.createdSerial).ToArray();
            for (int i = 0; i < dice.Length; i++)
            {
                var up = dice[i].faces.OrderBy(f => f.faceId, StringComparer.Ordinal).ElementAt(i < sides.Length ? sides[i] - 1 : 0); var r = x.hand.currentResults.Single(q => q.dieId == dice[i].dieId);
                r.currentFaceId = up.faceId; r.currentPip = up.permanentPip; r.currentColor = up.baseColor; r.hasRolled = true; r.isLocked = i < sides.Length; if (r.isLocked) x.hand.orderedLockedIds.Add(r.dieId);
            }
        });
        private CommandResult Play(ref GameSession s, params int[] sides) { s = Deal(s, sides); return Do(s, CommandKind.Submit); }
        private GameSession Reached(GameSession s) => EditNormal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; if (x.submissionOrdinalGlobal == 0) x.submissionOrdinalGlobal = 1; });
        /// <summary>From the stage preview to the shop after it (or the won state).</summary>
        private CommandResult Clear(ref GameSession s, out CommandResult settled) { Do(s, CommandKind.StartStage); s = Reached(s); settled = Do(s, CommandKind.EndStage); return Do(s, CommandKind.Continue); }
        private CommandResult Clear(ref GameSession s) => Clear(ref s, out _);
        private void Leave(GameSession s) { if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold").offerId); Do(s, CommandKind.LeaveShop); }
        /// <summary>The first cycle's boss is this one (the plan names each modifier once).</summary>
        private GameSession FirstBoss(GameSession s, string modifier, string loot = null) => EditNormal(s, x =>
        {
            var other = x.cycles.FirstOrDefault(c => c.modifierId == modifier); if (other != null) other.modifierId = x.cycles[0].modifierId; x.cycles[0].modifierId = modifier; if (loot != null) x.cycles[0].lootKind = loot;
        });
        private static RandomRecord[] Draws(CommandResult r, string kind) => r.receipt.randomResults.Where(x => x.kind == kind).ToArray();
        private static string[] CardsOffered(GameSession s) => s.State.shop.offers.Where(o => o.category == "controller").Select(o => o.contentId).ToArray();

        // ---- 3-a, 3-b, 4: the start and the first hand ----

        /// <summary>
        /// Every trait scores in the first hand, without a card on the table. red: 1, 2, 4 all red, 7 x (1 + 1.5) x 2 (three reds
        /// in one group). elite: 2 2, three permanent dice, 4 x 2.5, +1 all blue, x5. ladder: 1 to 5, 15 x (10 + 20)
        /// (v1.2, T-210: the dice are 1/6, 2/3, 2/3, 4/5, 4/5, so the third and the fifth show their second value). pairs:
        /// 2 2 3 3, 10 x (4 + 1 all blue) x 2. gold: two golden 6s, 12 x (2.5 + 1) x (1 + 0.5 + 0.5) x 1.3 x 1.3 = 141.96. oct:
        /// 1, 7, 8, 16 x (1 + 5).
        /// </summary>
        [Test] public void V117_EveryTraitScoresInTheFirstHand()
        {
            var rows = new[] { (set: "red", sides: new[] { 1, 2, 4 }, score: "35"), (set: "elite", sides: new[] { 2, 2 }, score: "70"), (set: "ladder", sides: new[] { 1, 1, 4, 1, 4 }, score: "450"), (set: "pairs", sides: new[] { 2, 2, 3, 3 }, score: "100"), (set: "gold", sides: new[] { 6, 6 }, score: "141"), (set: "oct", sides: new[] { 1, 7, 8 }, score: "96") };
            Assert.That(rows.Select(r => r.set), Is.EqualTo(Traits.Keys));
            foreach (var row in rows)
            {
                var s = NewSet(row.set); var view = s.CurrentTrait(); Assert.That((view.definitionId, view.sourceId, view.growth), Is.EqualTo((Traits[row.set], "TRAIT", 0L))); Assert.That(s.State.controllers, Is.Empty); Assert.That(s.OrdinaryControllerSlotsUsed, Is.Zero, "3-c: it takes no slot");
                Do(s, CommandKind.StartStage); s = Deal(s, row.sides); Assert.That(s.PreviewScore().score, Is.EqualTo(row.score), row.set + " preview"); var r = Do(s, CommandKind.Submit); Assert.That(r.receipt.score, Is.EqualTo(row.score), row.set);
                var frozen = s.State.lastSubmission; Assert.That(frozen.snapshot.trait.definitionId, Is.EqualTo(Traits[row.set])); Assert.That(frozen.snapshot.trait.state.growth, Is.Zero); Assert.That(frozen.breakdown.triggeredSourceIds, Is.EqualTo(new[] { "TRAIT" })); Assert.That(s.State.controllers, Is.Empty);
            }
            var plain = NewSet("std"); Assert.That(plain.CurrentTrait(), Is.Null); Do(plain, CommandKind.StartStage); Play(ref plain, 2, 2, 3, 3); Assert.That((plain.State.lastSubmission.snapshot.trait, plain.State.lastSubmission.breakdown.score), Is.EqualTo(((TraitState)null, "50")));
        }

        // ---- 3-e: growth ----

        /// <summary>C81: 1 + 5 for three different pips, then +1 for each hand before: 6 x 6, 6 x 7, 6 x 8. A hand with a pair does
        /// not grow it. What the trait has grown is there in the next stage and after a save.</summary>
        [Test] public void V117_TheTraitOfTheOctSetGrows()
        {
            var s = NewSet("oct"); Do(s, CommandKind.StartStage); long growth = 0;
            foreach (string score in new[] { "36", "42" }) { var r = Play(ref s, 1, 2, 3); Assert.That(r.receipt.score, Is.EqualTo(score)); var grown = r.receipt.effects.Single(e => e.kind == "ControllerGrown"); Assert.That((grown.sourceId, grown.detail, grown.oldValue, grown.newValue), Is.EqualTo(("C81", "TRAIT", growth, growth += 100))); Assert.That(s.State.trait.state.growth, Is.EqualTo(growth)); }
            s = Reached(s); Do(s, CommandKind.EndStage); Assert.That(s.State.trait.state.growth, Is.EqualTo(200)); Do(s, CommandKind.Continue); Leave(s); Assert.That(s.CurrentTrait().growth, Is.EqualTo(200)); Assert.That(s.CurrentTrait().reading, Is.EqualTo(700), "+7");
            Do(s, CommandKind.StartStage); Assert.That(Play(ref s, 1, 2, 3).receipt.score, Is.EqualTo("48")); Assert.That(s.State.trait.state.growth, Is.EqualTo(300)); Assert.That(s.State.lastSubmission.snapshot.trait.state.growth, Is.EqualTo(200), "the hand was scored on what it had before");
            Assert.That(Play(ref s, 2, 2).receipt.effects.Any(e => e.kind == "ControllerGrown"), Is.False); Assert.That(s.State.trait.state.growth, Is.EqualTo(300)); Assert.That(s.State.trait.state.growthCatchup, Is.Zero);
        }
        /// <summary>C83: 15 x (10 + 20), then +1.5 for each straight before: 15 x 31.5 = 472.5, 15 x 33 = 495.</summary>
        [Test] public void V117_TheTraitOfTheLadderSetGrows()
        {
            var s = NewSet("ladder"); Do(s, CommandKind.StartStage); var scores = new List<string>();
            for (int i = 0; i < 2; i++) scores.Add(Play(ref s, 1, 1, 4, 1, 4).receipt.score);
            s = Reached(s); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue); Leave(s); Do(s, CommandKind.StartStage); scores.Add(Play(ref s, 1, 1, 4, 1, 4).receipt.score);
            Assert.That(scores, Is.EqualTo(new[] { "450", "472", "495" })); Assert.That(s.State.trait.state.growth, Is.EqualTo(450)); Assert.That((s.CurrentTrait().hasReading, s.CurrentTrait().reading, s.CurrentTrait().fullReading), Is.EqualTo((true, 2450L, 2450L)));
        }
        /// <summary>3-b: under B35 the growth reads half; the view tells both numbers. +5 +3 = 8 in full, 5 + 1.5 = 6.5 halved.</summary>
        [Test] public void V117_TheReadingUnderHalvedGrowth()
        {
            var s = EditNormal(NewSet("oct"), x =>
            {
                var def = cfg.stages[23]; var other = x.cycles.FirstOrDefault(c => c.modifierId == "B35"); if (other != null) other.modifierId = x.cycles[7].modifierId; x.cycles[7].modifierId = "B35"; x.trait.state.growth = 300;
                x.stage.stageIndex = 23; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.modifierId = "B35"; x.stage.reward = def.normalReward; x.stage.target = cfg.StageNormalTarget(x.difficultyId, 23);
            });
            Do(s, CommandKind.StartStage); Assert.That((s.CurrentTrait().reading, s.CurrentTrait().fullReading), Is.EqualTo((650L, 800L))); Assert.That(Play(ref s, 1, 2, 3).receipt.score, Is.EqualTo("45"), "6 x 7.5"); Assert.That(s.State.trait.state.growth, Is.EqualTo(400), "it grows a whole step all the same");
        }
        /// <summary>3-f: endless mode keeps the trait and what it has grown.</summary>
        [Test] public void V117_TheTraitGoesOnIntoEndlessMode()
        {
            var s = NewSet("ladder", 5); for (int i = 0; i < 24; i++) { Clear(ref s); if (s.State.phase == "Shop") Leave(s); } Assert.That(s.State.phase, Is.EqualTo("RunWon"));
            s = EditNormal(s, x => x.trait.state.growth = 450); Do(s, CommandKind.EnterEndless); Assert.That((s.State.endless, s.State.trait.definitionId, s.State.trait.state.growth), Is.EqualTo((true, "C83", 450L)));
            Assert.That(CardsOffered(s), Does.Not.Contain("C83")); Leave(s); Do(s, CommandKind.StartStage); Assert.That(Play(ref s, 1, 1, 4, 1, 4).receipt.effects.Single(e => e.kind == "ControllerGrown").newValue, Is.EqualTo(600)); Assert.That(s.State.lastSubmission.breakdown.triggeredSourceIds, Is.EqualTo(new[] { "TRAIT" }));
            Assert.That(() => new GameSession(cfg, new MemorySaveStore(), s.State), Throws.Nothing);
        }

        // ---- 3-d: the card of the trait never appears ----

        /// <summary>The shelf draws replayed: every card in id order but the trait and the ones already drawn, by weight; the first
        /// draw among the cards up to 4 gold. Gives the ids.</summary>
        private string[] CheckShelf(RandomRecord[] draws, string trait)
        {
            var left = cfg.controllers.Where(c => c.id != trait).OrderBy(c => c.id, StringComparer.Ordinal).ToList(); var picked = new List<string>();
            for (int i = 0; i < draws.Length; i++)
            {
                var pool = i == 0 ? left.Where(c => c.buyPrice <= 4).ToList() : left; Assert.That(draws[i].range, Is.EqualTo(pool.Sum(c => c.offerWeight)), "draw " + (i + 1) + " with trait " + trait);
                int ticket = draws[i].rawTicket; var card = pool.First(c => (ticket -= c.offerWeight) < 0); Assert.That(draws[i].rawValue, Is.EqualTo(card.id)); left.Remove(card); picked.Add(card.id);
            }
            return picked.ToArray();
        }
        [Test] public void V117_TheShelfAndItsRefreshNeverShowTheTrait()
        {
            // The whole pool weighs 606 and the cards up to 4 gold 388; C81 (4 gold) weighs 4 in both.
            Assert.That(Draws(Clear1("std"), "ControllerId").First().range, Is.EqualTo(388)); Assert.That(Draws(Clear1("oct"), "ControllerId").First().range, Is.EqualTo(384)); Assert.That(Draws(Clear1("gold"), "ControllerId").First().range, Is.EqualTo(388));
            foreach (string set in cfg.startingSets.Select(x => x.id))
            {
                Traits.TryGetValue(set, out string trait); bool seenElsewhere = false;
                for (uint seed = 1; seed <= 15; seed++)
                {
                    var s = NewSet(set, seed); var shown = CheckShelf(Draws(Clear(ref s), "ControllerId"), trait); Assert.That(shown, Is.EqualTo(CardsOffered(s))); Assert.That(shown.Length, Is.GreaterThan(1));
                    s = EditNormal(s, x => x.gold = 200); for (int i = 0; i < 4; i++) { shown = CheckShelf(Draws(Do(s, CommandKind.RefreshControllers), "ControllerId"), trait); Assert.That(shown, Is.EqualTo(CardsOffered(s))); Assert.That(shown, Does.Not.Contain(trait ?? "")); seenElsewhere |= shown.Any(Traits.ContainsValue); }
                }
                Assert.That(seenElsewhere, Is.True, set + ": the traits of the other sets are cards here");
            }
        }
        private CommandResult Clear1(string set) { var s = NewSet(set); return Clear(ref s); }
        /// <summary>L1: 32 rare cards, one ticket over their number; L2: every card by weight. Neither what lies on the shelf nor
        /// the trait is among them (C25 and C89 are rare).</summary>
        [Test] public void V117_TheBossLootNeverShowsTheTrait()
        {
            foreach (string set in new[] { "std", "red", "gold", "oct", "pairs" }) foreach (string loot in new[] { "L1", "L2" }) for (uint seed = 1; seed <= 8; seed++)
            {
                Traits.TryGetValue(set, out string trait); var s = FirstBoss(NewSet(set, seed), "B05", loot); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } var r = Clear(ref s); var draws = Draws(r, "LootController"); Assert.That(draws.Length, Is.EqualTo(3));
                var shelf = s.State.shop.offers.Where(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId)).Select(o => o.contentId).ToArray(); var left = cfg.controllers.Where(c => c.id != trait && !shelf.Contains(c.id) && (loot == "L2" || c.rarity == "rare")).OrderBy(c => c.id, StringComparer.Ordinal).ToList();
                foreach (var draw in draws)
                {
                    Assert.That(draw.range, Is.EqualTo(loot == "L1" ? left.Count : left.Sum(c => c.offerWeight)), set + " " + loot + " seed " + seed); int ticket = draw.rawTicket; var card = loot == "L1" ? left[ticket] : left.First(c => (ticket -= c.offerWeight) < 0); Assert.That(draw.rawValue, Is.EqualTo(card.id)); left.Remove(card);
                }
                Assert.That(CardsOffered(s), Does.Not.Contain(trait ?? ""));
            }
        }
        /// <summary>C112 gives one of the 29 common cards that are not held. None of the released traits is common, so the test
        /// makes C10 a trait: 28 are left, then one fewer for each card given (three or four: a cultivation card may lie beside the slots).
        /// The oct set gets four slots here, whatever the calibration gives it: with fewer there is no room to see the pool shrink.</summary>
        [Test] public void V117_C112NeverGivesTheTrait()
        {
            Action<string, int> check = (set, first) => { for (uint seed = 1; seed <= 6; seed++) { var s = EditNormal(NewSet(set, seed), x => Hold(x, "C112:2")); Clear(ref s, out var settled); var draws = Draws(settled, "C112Controller"); Assert.That(draws.Length, Is.InRange(3, 4)); Assert.That(draws.Select(d => d.range), Is.EqualTo(Enumerable.Range(0, draws.Length).Select(i => first - i)), set + " seed " + seed); Assert.That(s.State.controllers.Select(c => c.definitionId), Does.Not.Contain(s.State.trait == null ? "" : s.State.trait.definitionId)); } };
            cfg.StartingSet("oct").initialControllerSlots = 4; cfg.StartingSet("oct").maxOrdinaryControllerSlots = 6; cfg.Validate();
            check("std", 29); check("oct", 29); cfg.StartingSet("oct").traitControllerId = "C10"; cfg.Validate(); check("oct", 28);
        }

        // ---- 3-c: what looks at cards does not see it ----

        /// <summary>B25 switches off one card a hand: the only one held, or none. 2 2 3 3 of the pairs set stays 100 (C10 adds to a
        /// straight only).</summary>
        [Test] public void V117_TheRandomLossOfB25NeverTakesTheTrait()
        {
            foreach (bool card in new[] { true, false })
            {
                var s = FirstBoss(NewSet("pairs"), "B25"); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } s = EditNormal(s, x => { if (card) Hold(x, "C83"); }); Do(s, CommandKind.StartStage); Assert.That(s.State.stage.modifierId, Is.EqualTo("B25"));
                for (int hand = 0; hand < 2; hand++) { Assert.That(s.State.hand.disabledControllerIds, Is.EqualTo(s.State.controllers.Select(c => c.instanceId))); Assert.That(Play(ref s, 2, 2, 3, 3).receipt.score, Is.EqualTo("100")); Assert.That(s.State.lastSubmission.breakdown.triggeredSourceIds, Is.EqualTo(new[] { "TRAIT" })); }
            }
        }

        // ---- 3-g: debug workspaces and practice ----

        [Test] public void V117_AWorkspaceHasNoTrait()
        {
            foreach (string set in Traits.Keys)
            {
                var blank = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), null, set); Assert.That(blank.State.trait, Is.Null, set); Assert.That(blank.CurrentTrait(), Is.Null); Assert.That(blank.State.startingSetId, Is.EqualTo(set));
                var run = NewSet(set); var copy = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), run.State); Assert.That(copy.State.trait, Is.Null); Assert.That(run.State.trait.definitionId, Is.EqualTo(Traits[set]), "the run keeps it");
                Do(copy, CommandKind.ApplyDebugScene, c => c.debugScene = copy.ExportDebugScene()); Assert.That(copy.State.trait, Is.Null);
            }
            // Without the trait the card is one like any other there.
            Assert.That(() => Edit(GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), NewSet("red").State), x => Equip(x, "C25")), Throws.Nothing);
        }

        // ---- 7: the save ----

        private void Rejected(GameSession s, string message, Action<RunState> edit, string why) => Assert.That(() => EditNormal(s, edit), message == null ? Throws.Exception : Throws.Exception.With.Message.EqualTo(message), why);
        [Test] public void V117_ASaveCarriesTheTraitOfItsSetAndNothingElse()
        {
            Assert.That(cfg.saveSchemaVersion, Is.EqualTo(14)); Rejected(NewSet("std"), null, x => x.saveSchemaVersion = 13, "an older structure");
            Rejected(NewSet("std"), GameSession.TraitRejected, x => x.trait = new TraitState { definitionId = "C25" }, "std with a trait"); Rejected(NewSet("red"), GameSession.TraitRejected, x => x.trait = null, "red without one"); Rejected(NewSet("red"), GameSession.TraitRejected, x => x.trait.definitionId = "C89", "red with another"); Rejected(NewSet("red"), GameSession.TraitRejected, x => x.startingSetId = "pairs", "the set changed");
            // What the engine's reader gives back for a null trait: an object that names no card.
            Assert.That(() => EditNormal(NewSet("std"), x => x.trait = new TraitState()), Throws.Nothing); Rejected(NewSet("std"), GameSession.TraitStateRejected, x => { x.trait = new TraitState(); x.trait.state.growth = 100; }, "growth of nothing");
            var plain = NewSet("std"); Assert.That(GameSession.StateHash(EditNormal(plain, x => x.trait = new TraitState()).State), Is.EqualTo(GameSession.StateHash(plain.State)), "the two read the same");
            foreach (long bad in new long[] { -100, 50, 199 }) Rejected(NewSet("oct"), GameSession.TraitStateRejected, x => x.trait.state.growth = bad, "C81 " + bad); foreach (long good in new long[] { 0, 100, 1900 }) Assert.That(() => EditNormal(NewSet("oct"), x => x.trait.state.growth = good), Throws.Nothing);
            Rejected(NewSet("ladder"), GameSession.TraitStateRejected, x => x.trait.state.growth = 100, "C83 grows by 150"); Assert.That(() => EditNormal(NewSet("ladder"), x => x.trait.state.growth = 300), Throws.Nothing); foreach (string set in new[] { "red", "elite", "pairs", "gold" }) Rejected(NewSet(set), GameSession.TraitStateRejected, x => x.trait.state.growth = 100, set + " does not grow");
            var state = new Action<ControllerDynamicState>[] { d => d.growthCatchup = 100, d => d.starPip = 3, d => d.saleBonus = 1, d => d.fundAccrual = 3, d => d.turnoverUnits2 = 4, d => d.cultivationFacesChanged = 1, d => d.scapegoatUses = 1, d => d.activeColor = "red" };
            foreach (var edit in state) Rejected(NewSet("oct"), GameSession.TraitStateRejected, x => edit(x.trait.state), "a trait keeps only its growth"); Rejected(NewSet("oct"), GameSession.TraitStateRejected, x => x.trait.state = null, "no state");
        }
        [Test] public void V117_ASaveHoldsNoCardOfTheTraitsName()
        {
            foreach (var pair in Traits)
            {
                Rejected(NewSet(pair.Key), GameSession.TraitCardRejected, x => Hold(x, pair.Value), pair.Key + " held"); Assert.That(() => EditNormal(NewSet("std"), x => Hold(x, pair.Value)), Throws.Nothing);
                var shop = NewSet(pair.Key); Clear(ref shop); Action<RunState> offer = x => PutOffer(x, "controller", pair.Value); Rejected(shop, GameSession.TraitCardRejected, offer, pair.Key + " on offer"); var other = NewSet("std"); Clear(ref other); Assert.That(() => EditNormal(other, offer), Throws.Nothing);
            }
        }
        [Test] public void V117_ANormalSaveHoldsEightSidedDiceOnlyInTheOctSet()
        {
            Action<RunState> die = x => x.dice[0].faces = DiceFactory.StandardFaces(cfg.DieKind("d8")); Action<RunState> offer = x => x.shop.offers.First(o => o.category == "new_die").die.faces = DiceFactory.StandardFaces(cfg.DieKind("d8"));
            foreach (string set in cfg.startingSets.Select(x => x.id).Where(id => id != "oct"))
            {
                Rejected(NewSet(set), GameSession.EightSidedRejected, die, set); var shop = NewSet(set); Clear(ref shop); Rejected(shop, GameSession.EightSidedRejected, x => { offer(x); Requote(shop, x); }, set + " shop");
            }
            Assert.That(() => EditNormal(NewSet("oct"), x => x.dice[0].faces = DiceFactory.StandardFaces(cfg.DieKind("d6"))), Throws.Nothing, "the oct set may hold both"); var oct = NewSet("oct"); Clear(ref oct); Assert.That(() => EditNormal(oct, x => { offer(x); Requote(oct, x); }), Throws.Nothing);
            Assert.That(() => Edit(New(), die), Throws.Nothing, "a debug workspace may hold any");
        }
        private static void Requote(GameSession s, RunState x) { var o = x.shop.offers.First(q => q.category == "new_die"); var reasons = new List<string>(); o.basePrice = s.QuoteNewDie(o.die, reasons); o.priceReasons = reasons.ToArray(); }
        /// <summary>7-c: every die has one whole kind of faces with pips of that kind, on the table, for sale and in the hand.</summary>
        [Test] public void V117_ASaveHoldsWholeDiceWithPipsOfTheirKind()
        {
            var bad = new Dictionary<string, Action<DieInstance>> { ["seven sides"] = d => d.faces = d.faces.Take(7).ToArray(), ["a side of the other kind"] = d => d.faces[7].faceId = "F01", ["the same side twice"] = d => d.faces[7].faceId = "E01", ["a 9"] = d => d.faces[3].permanentPip = 9, ["a 0"] = d => d.faces[3].permanentPip = 0, ["a 7 on six sides"] = d => { d.faces = DiceFactory.StandardFaces(cfg.DieKind("d6")); d.faces[5].permanentPip = 7; } };
            foreach (var pair in bad) { Assert.That(() => EditNormal(NewSet("oct"), x => pair.Value(x.dice[0])), Throws.Exception, pair.Key); var shop = NewSet("oct"); Clear(ref shop); Assert.That(() => EditNormal(shop, x => { var o = x.shop.offers.First(q => q.category == "new_die"); o.die.faces = DiceFactory.StandardFaces(cfg.DieKind("d8")); Requote(shop, x); pair.Value(o.die); }), Throws.Exception, pair.Key + " for sale"); }
            Assert.That(() => EditNormal(NewSet("oct"), x => x.dice[0].faces[3].permanentPip = 8), Throws.Nothing);
            var oct = NewSet("oct"); Do(oct, CommandKind.StartStage); oct = Deal(oct, 8, 7); Assert.That(oct.State.hand.currentResults.Take(2).Select(r => r.currentPip), Is.EqualTo(new[] { 8, 7 })); Assert.That(() => EditNormal(oct, x => x.hand.currentResults[0].currentPip = 9), Throws.Exception);
            var std = NewSet("std"); Do(std, CommandKind.StartStage); std = Deal(std, 6, 5); Assert.That(() => EditNormal(std, x => x.hand.currentResults[0].currentPip = 7), Throws.Exception);
        }

        /// <summary>R-4: saved and read, a run of every set is the same run and goes on the same way.</summary>
        [Test] public void V117_ARunOfEverySetSurvivesTheSave()
        {
            foreach (string set in cfg.startingSets.Select(x => x.id))
                using (var store = new Store(cfg))
                {
                    var s = NewSet(set, 9); Do(s, CommandKind.StartStage); Play(ref s, 1, 2, 3); s = Reached(s); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue); store.Save(s.State); var read = store.Load(); var again = new GameSession(cfg, new MemorySaveStore(), read);
                    Assert.That(GameSession.StateHash(again.State), Is.EqualTo(GameSession.StateHash(s.State)), set); Assert.That(again.CurrentTrait()?.definitionId, Is.EqualTo(set == "std" ? null : Traits[set])); if (set == "oct") Assert.That(again.CurrentTrait().growth, Is.EqualTo(100));
                    foreach (var run in new[] { s, again }) { Leave(run); Do(run, CommandKind.StartStage); Do(run, CommandKind.Roll); } Assert.That(again.State.hand.currentResults.Select(r => r.currentFaceId + r.currentPip), Is.EqualTo(s.State.hand.currentResults.Select(r => r.currentFaceId + r.currentPip)));
                }
        }
        private sealed class Store : IDisposable
        {
#if UNITY_5_3_OR_NEWER
            private readonly string folder, path; private readonly GameConfig cfg;
            public Store(GameConfig config) { cfg = config; folder = System.IO.Path.Combine(UnityEngine.Application.temporaryCachePath, "V117_" + Guid.NewGuid().ToString("N")); path = System.IO.Path.Combine(folder, "run.json"); }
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
