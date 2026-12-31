using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.2 (docs/specs/v12/RULES_DELTA.md 4, 5, acceptance R-12, R-13): the new ladder set with its sixth submit cell, and the
    /// last card of the shelf after a boss, which comes from the list of the starting set. The runs are normal runs. The shelf
    /// draws are replayed from the rule text: the candidates in id order, one ticket over their weights.
    /// </summary>
    public sealed class V12SetSessionTests : V12SessionSupport
    {
        private static readonly string[] Listed = { "red", "elite", "ladder", "pairs", "gold", "oct" };
        private GameSession NewSet(string set, uint seed = 1) { var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = seed; c.startingSetId = set; }); return s; }
        private void Hold(RunState x, params string[] cards) { int slots = x.controllerSlots; Equip(x, cards); x.controllerSlots = slots; }
        private GameSession Reached(GameSession s) => EditNormal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; if (x.submissionOrdinalGlobal == 0) x.submissionOrdinalGlobal = 1; });
        private CommandResult Clear(ref GameSession s) { Do(s, CommandKind.StartStage); s = Reached(s); Do(s, CommandKind.EndStage); return Do(s, CommandKind.Continue); }
        private void Leave(GameSession s) { if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold").offerId); Do(s, CommandKind.LeaveShop); }
        /// <summary>The first cycle's boss is this one (the plan names each modifier once) and pays gold, so the loot holds no cards.</summary>
        private GameSession FirstBoss(GameSession s, string modifier) => EditNormal(s, x => { var other = x.cycles.FirstOrDefault(c => c.modifierId == modifier); if (other != null) other.modifierId = x.cycles[0].modifierId; x.cycles[0].modifierId = modifier; });
        private static RandomRecord[] Draws(CommandResult r) => r.receipt.randomResults.Where(x => x.kind == "ControllerId").ToArray();
        private static ShopOffer[] Shelf(GameSession s) => s.State.shop.offers.Where(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId)).ToArray();
        private string[] Common => cfg.controllers.Where(c => c.rarity == "common").Select(c => c.id).ToArray();

        /// <summary>5: replays the draws of one whole shelf. `gone` starts with the cards on offer in groups that stay (loot). Gives
        /// whether the last card leaned on the list.</summary>
        private bool CheckShelf(GameSession s, CommandResult r, bool afterBoss, string why)
        {
            var draws = Draws(r); var shelf = Shelf(s); Assert.That(draws.Length, Is.EqualTo(shelf.Length), why); var held = s.State.controllers.Select(c => c.definitionId).ToArray(); bool leaned = false;
            // The loot is drawn after the first shelf and before a refresh.
            var gone = r.receipt.command.kind != CommandKind.RefreshControllers ? new List<string>() : s.State.shop.offers.Where(o => o.category == "controller" && !string.IsNullOrEmpty(o.groupId)).Select(o => o.contentId).ToList();
            for (int i = 0; i < draws.Length; i++)
            {
                var pool = SlotPool(s.State.startingSetId, s.State.trait?.definitionId, held, gone, i, draws.Length, true, afterBoss, false, out string rule); leaned |= rule == "focus";
                Assert.That(draws[i].range, Is.EqualTo(pool.Sum(c => c.offerWeight)), why + ", card " + (i + 1)); int ticket = draws[i].rawTicket; var card = pool.First(c => (ticket -= c.offerWeight) < 0); Assert.That(draws[i].rawValue, Is.EqualTo(card.id), why); Assert.That(shelf[i].contentId, Is.EqualTo(card.id), why); gone.Add(card.id);
            }
            return leaned;
        }

        // ---- R-12, 4: the ladder ----

        [Test] public void V12_TheLadderDiceShowTwoPipsEach()
        {
            var s = NewSet("ladder").State; var want = new[] { "1r 1r 1r 6b 6b 6b", "2b 2b 2b 3b 3b 3b", "2b 2b 2b 3b 3b 3b", "4r 4r 4r 5b 5b 5b", "4r 4r 4r 5b 5b 5b" };
            Assert.That(s.dice.OrderBy(d => d.createdSerial).Select(d => string.Join(" ", d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => f.permanentPip + (f.baseColor == "red" ? "r" : "b")))), Is.EqualTo(want));
            Assert.That((s.controllerSlots, s.trait.definitionId), Is.EqualTo((3, "C83"))); Assert.That(cfg.StartingSet("ladder").maxOrdinaryControllerSlots, Is.EqualTo(5));
        }

        /// <summary>4-b: 5 + 1, plus the cells of cards and items, less a boss, 8 at most and saved as before.</summary>
        [Test] public void V12_TheLadderSubmitsSixDice()
        {
            foreach (string set in cfg.startingSets.Select(x => x.id))
            {
                var fresh = NewSet(set); int want = set == "ladder" ? 6 : 5; Assert.That((fresh.State.stage.capacity, fresh.EffectiveCapacity, fresh.State.baseSubmitCapacity), Is.EqualTo((want, want, 5)), set); Do(fresh, CommandKind.StartStage); Assert.That((fresh.State.stage.capacity, fresh.EffectiveCapacity), Is.EqualTo((want, want)), set);
            }
            // C21 gives one cell and I12 one more; 8 at most.
            const string card = "C21"; GameSession s = null; Func<string[], int, int> with = (cards, items) => { s = EditNormal(NewSet("ladder"), x => Hold(x, cards)); Do(s, CommandKind.StartStage); for (int i = 0; i < items; i++) { string id = null; s = EditNormal(s, x => { id = AddItem(x, "I12"); }); Do(s, CommandKind.UseItem, c => c.itemInstanceId = id); } return s.EffectiveCapacity; };
            Assert.That(with(new[] { card }, 0), Is.EqualTo(7), card); Assert.That(with(new string[0], 1), Is.EqualTo(7)); Assert.That(with(new[] { card }, 1), Is.EqualTo(8)); string more = null; s = EditNormal(s, x => { more = AddItem(x, "I12"); }); var refused = Command(s, CommandKind.UseItem); refused.itemInstanceId = more; Assert.That((s.Execute(refused).accepted, s.EffectiveCapacity, s.State.inventory.Count), Is.EqualTo((false, 8, 1)), "8 at most");
        }

        /// <summary>4-b, 4-c: a boss that takes one cell leaves five. The cell belongs to the set, so it stays with the trait taken away
        /// (no boss of today does that; the rule function takes the list of what is disabled).</summary>
        [Test] public void V12_TheSixthCellBelongsToTheSet()
        {
            Func<string, GameSession> boss = modifier => { var s = FirstBoss(NewSet("ladder"), modifier); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } Do(s, CommandKind.StartStage); return s; };
            var narrow = boss("B10"); Assert.That((narrow.State.stage.modifierId, narrow.EffectiveCapacity), Is.EqualTo(("B10", 5))); Assert.That(boss("B05").EffectiveCapacity, Is.EqualTo(6));
            foreach (var disabled in new[] { new string[0], new[] { "TRAIT" } }) Assert.That(ControllerRules.Capacity(new ControllerInstance[0], cfg, false, null, StageRules.For(cfg, "", disabled), narrow.State.trait, cfg.StartingSet("ladder").submitCapacityDelta), Is.EqualTo(6));
        }

        // ---- R-13, 5: the list of the set ----

        [Test] public void V12_OnlyTheLastCardAfterABossComesFromTheList()
        {
            foreach (string set in cfg.startingSets.Select(x => x.id))
            {
                var seen = new HashSet<string>(); var list = cfg.StartingSet(set).shopFocusIds;
                for (uint seed = 1; seed <= 12; seed++)
                {
                    var s = NewSet(set, seed); for (int stage = 1; stage <= 6; stage++)
                    {
                        string why = set + " seed " + seed + " stage " + stage; bool boss = stage % 3 == 0; bool leaned = CheckShelf(s = Next(s, out var shelf), shelf, boss, why); Assert.That(leaned, Is.EqualTo(boss && set != "std"), why); if (leaned) { Assert.That(list, Does.Contain(Shelf(s).Last().contentId), why); seen.Add(Shelf(s).Last().contentId); }
                        // 5-e: each refresh leans again, on its own last card.
                        s = EditNormal(s, x => x.gold = 200); if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold").offerId); for (int i = 0; i < 2; i++) { var again = Do(s, CommandKind.RefreshControllers); Assert.That(CheckShelf(s, again, boss, why + " refresh " + i), Is.EqualTo(boss && set != "std"), why); if (boss && set != "std") seen.Add(Shelf(s).Last().contentId); }
                        Leave(s);
                    }
                }
                if (set != "std") Assert.That(seen.Count, Is.GreaterThanOrEqualTo(4), set + ": the list is really used");
            }
        }
        private GameSession Next(GameSession s, out CommandResult shelf) { shelf = Clear(ref s); return s; }

        /// <summary>5-a: endless mode is no exception. The shop that opens on entering it follows the boss of stage 24, and after that every
        /// third stage is a boss again.</summary>
        [Test] public void V12_TheLeanGoesOnInEndlessMode()
        {
            foreach (string set in cfg.startingSets.Select(x => x.id))
            {
                var s = NewSet(set, 5); for (int i = 0; i < 24; i++) { Clear(ref s); if (s.State.phase == "Shop") Leave(s); } Assert.That(s.State.phase, Is.EqualTo("RunWon"), set);
                var enter = Do(s, CommandKind.EnterEndless); Assert.That(CheckShelf(s, enter, true, set + " entering"), Is.EqualTo(set != "std"), set); Leave(s);
                for (int stage = 1; stage <= 6; stage++) { bool boss = stage % 3 == 0; string why = set + " endless " + stage; Assert.That(CheckShelf(s = Next(s, out var shelf), shelf, boss, why), Is.EqualTo(boss && set != "std"), why); Leave(s); }
            }
        }

        /// <summary>5-b, 5-d: cards that cannot be offered are no candidates, and with no candidate left the last card is an ordinary one.</summary>
        [Test] public void V12_WithoutACandidateTheLastCardIsAnOrdinaryOne()
        {
            var s = NewSet("ladder"); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } var unique = cfg.StartingSet("ladder").shopFocusIds.Where(cfg.shop.uniqueControllerIds.Contains).ToArray(); Assert.That(unique, Is.EqualTo(new[] { "C142", "C159" }));
            // The unique cards of the list that are held are not offered again; the others still are.
            s = EditNormal(s, x => Hold(x, unique)); var r = Clear(ref s); Assert.That(CheckShelf(s, r, true, "held"), Is.True); Assert.That(unique, Does.Not.Contain(Shelf(s).Last().contentId));
            // Lists the configuration check would refuse (two cards, common ones) are put in just before the shop opens.
            Func<uint, string[], string[], CommandResult> open = (seed, hold, list) => { s = NewSet("ladder", seed); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } s = EditNormal(s, x => Hold(x, hold)); Do(s, CommandKind.StartStage); s = Reached(s); Do(s, CommandKind.EndStage); cfg.StartingSet("ladder").shopFocusIds = list; return Do(s, CommandKind.Continue); };
            var own = cfg.StartingSet("ladder").shopFocusIds; r = open(7, unique, unique); Assert.That(CheckShelf(s, r, true, "all held"), Is.False); cfg.StartingSet("ladder").shopFocusIds = own;
            r = open(8, new string[0], Common.Take(5).ToArray()); Assert.That(CheckShelf(s, r, true, "common"), Is.False, "5-b: a common card on a list is no candidate");
        }

        /// <summary>5-f, 5-g: a slot added by O05 is an ordinary one, the next refresh leans on the new last card, and a shelf of one
        /// card keeps the low-price guarantee.</summary>
        [Test] public void V12_AnAddedSlotIsOrdinaryAndAShelfOfOneKeepsTheGuarantee()
        {
            var s = NewSet("red", 3); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } Clear(ref s); s = EditNormal(s, x => x.gold = 200); if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold").offerId);
            int width = Shelf(s).Length; var before = Shelf(s).Select(o => o.contentId).ToArray(); string service = null; s = EditNormal(s, x => { var o = x.shop.offers.FirstOrDefault(q => q.contentId == "O05"); if (o != null) { service = o.offerId; return; } var first = x.shop.offers.First(q => q.category == "service"); first.contentId = "O05"; first.basePrice = cfg.Service("O05").baseBuyPrice; service = first.offerId; });
            var offered = s.State.shop.offers.Where(o => o.category == "controller").Select(o => o.contentId).ToArray(); var bought = Do(s, CommandKind.Buy, c => c.offerId = service); var draw = Draws(bought).Single(); Assert.That(Shelf(s).Take(width).Select(o => o.contentId), Is.EqualTo(before), "the others stay");
            int ordinary = cfg.controllers.Where(c => c.id != "C25" && !offered.Contains(c.id)).Sum(c => c.offerWeight); Assert.That(draw.range, Is.EqualTo(ordinary), "every card that is not on offer, the loot of the boss included");
            Assert.That(CheckShelf(s, Do(s, CommandKind.RefreshControllers), true, "after O05"), Is.True); Assert.That(Shelf(s).Length, Is.EqualTo(width + 1));
            // The configuration check asks for a wider shelf, so the width is put in just before the shop opens.
            s = NewSet("red", 4); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } Do(s, CommandKind.StartStage); s = Reached(s); Do(s, CommandKind.EndStage); cfg.shop.initialControllerOffers = 1; var one = Do(s, CommandKind.Continue); Assert.That(Shelf(s).Length, Is.EqualTo(1)); Assert.That(CheckShelf(s, one, true, "one card"), Is.False); Assert.That(cfg.Controller(Shelf(s)[0].contentId).buyPrice, Is.LessThanOrEqualTo(4));
        }

        /// <summary>5-c, 5-h: the lean uses one ticket like any card, so what the shop draws after the shelf (the dice, the items, the
        /// upgrades) differs only by what the shelf drew. Two runs that differ in the list alone ask for the same kinds in the same order.</summary>
        [Test] public void V12_TheLeanTakesNoExtraDraw()
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                Func<string[], string[]> kinds = list => { cfg.StartingSet("pairs").shopFocusIds = list; var s = NewSet("pairs", seed); for (int i = 0; i < 2; i++) { Clear(ref s); Leave(s); } return Clear(ref s).receipt.randomResults.Where(x => x.stream == "shop" && (x.kind == "ControllerId" || x.kind == "ControllerEnchantment")).Select(x => x.kind).ToArray(); };
                var own = cfg.StartingSet("pairs").shopFocusIds; Assert.That(kinds(own), Is.EqualTo(kinds(Array.Empty<string>())), "seed " + seed); cfg.StartingSet("pairs").shopFocusIds = own;
            }
        }

        /// <summary>7-b: the lists hold cards that exist, uncommon or rare, once each, at least four, and never the trait of the set.</summary>
        [Test] public void V12_TheListsHoldCardsTheSetCanBuy()
        {
            Assert.That(cfg.StartingSet("std").shopFocusIds, Is.Empty); Assert.That(cfg.StartingSet("std").submitCapacityDelta, Is.Zero);
            foreach (string id in Listed) { var set = cfg.StartingSet(id); Assert.That(set.shopFocusIds.Length, Is.GreaterThanOrEqualTo(4), id); Assert.That(set.shopFocusIds.Distinct().Count(), Is.EqualTo(set.shopFocusIds.Length)); Assert.That(set.shopFocusIds.Select(c => cfg.Controller(c).rarity), Has.None.EqualTo("common"), id); Assert.That(set.shopFocusIds, Does.Not.Contain(set.traitControllerId)); Assert.That(set.submitCapacityDelta, Is.EqualTo(id == "ladder" ? 1 : 0)); }
            Action<string, Action<StartingSetDefinition>, string> refused = (id, edit, why) => { ReadConfig(); edit(cfg.StartingSet(id)); Assert.That(() => cfg.Validate(), Throws.Exception, why); };
            refused("std", x => x.shopFocusIds = new[] { "C69", "C57", "C146", "C73" }, "the standard set has no list"); refused("std", x => x.submitCapacityDelta = 1, "nor a cell"); refused("red", x => x.shopFocusIds = new[] { "C69", "C57", "C146" }, "three"); refused("red", x => x.shopFocusIds = new[] { "C69", "C57", "C146", "C69" }, "twice"); refused("red", x => x.shopFocusIds = new[] { "C69", "C57", "C146", "C999" }, "unknown"); refused("red", x => x.shopFocusIds = new[] { "C69", "C57", "C146", "C25" }, "its trait"); refused("red", x => x.shopFocusIds = new[] { "C69", "C57", "C146", Common[0] }, "common"); refused("ladder", x => x.submitCapacityDelta = 4, "past 3");
            ReadConfig(); Assert.That(() => cfg.Validate(), Throws.Nothing);
        }
    }
}
