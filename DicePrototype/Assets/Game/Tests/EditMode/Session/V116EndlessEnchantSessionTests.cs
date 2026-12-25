using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Work package M3 of p1.1.6 (docs/specs/v116/RULES_DELTA.md 11; acceptance E05, M3-6): the enchantments of a card by
    /// mode - one on the main line (three on a diamond that merged them), every allowed kind in endless mode (five for a
    /// scoring card, three for the 25 others) - and the enchant table (O11) and the touch (C114) choosing, in endless mode,
    /// a card that still misses an allowed kind and then one of the kinds it misses at the table's weights.
    /// </summary>
    public sealed partial class V116EndlessSessionTests
    {
        private static readonly string[] AllFive = { "slotless", "base10", "mult2", "submit1", "roll1" };
        private static ControllerInstance Card(RunState x, string id, params string[] enchantments)
        {
            int serial = x.nextItemSerial++; var c = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id };
            c.SetEnchantments(enchantments); if (id == "C45") c.state.activeColor = "red"; return c;
        }
        private int Weight(string id, string kind)
        {
            bool special = cfg.enchantRules.nonSubmitControllerIds.Contains(id); var w = cfg.enchantRules.nonSubmitDrawWeights;
            return !special ? cfg.Enchantment(kind).weight : kind == "slotless" ? w.slotless : kind == "submit1" ? w.submit1 : kind == "roll1" ? w.roll1 : 0;
        }

        /// <summary>E05 (11-a, 11-c, 11-d, 12-c): the save check takes one enchantment on a one-star card and up to three on a
        /// diamond on the main line, every allowed kind in endless mode; never a kind twice, never a scoring kind on one of
        /// the 25 cards that do not score.</summary>
        [Test] public void V116_E05_TheEnchantmentLimitFollowsTheMode()
        {
            Assert.That(ControllerRules.AllowedEnchantments(cfg, "C06"), Is.EqualTo(AllFive));
            Assert.That(ControllerRules.AllowedEnchantments(cfg, "C05"), Is.EqualTo(new[] { "slotless", "submit1", "roll1" }));
            Assert.That(cfg.controllers.Count(c => ControllerRules.AllowedEnchantments(cfg, c.id).Length == 3), Is.EqualTo(25));
            Assert.That(cfg.controllers.Count(c => ControllerRules.AllowedEnchantments(cfg, c.id).Length == 5), Is.EqualTo(cfg.controllers.Length - 25));
            var main = Start(91);
            Func<GameSession, Func<RunState, ControllerInstance>, GameSession> hold = (s, card) => Normal(s, x => x.controllers.Add(card(x)));
            Assert.DoesNotThrow(() => hold(main, x => Card(x, "C06", "slotless")));
            Assert.Catch(() => hold(main, x => Card(x, "C06", "slotless", "base10")), "two on a one-star card of the main line");
            Assert.DoesNotThrow(() => hold(main, x => { var c = Card(x, "C06", "slotless", "base10", "mult2"); c.star = 2; return c; }));
            Assert.Catch(() => hold(main, x => { var c = Card(x, "C06", "slotless", "base10", "mult2", "roll1"); c.star = 2; return c; }), "four on a diamond of the main line");
            var e = Endless(92);
            Assert.DoesNotThrow(() => hold(e, x => Card(x, "C06", AllFive)), "all five on a one-star card in endless mode");
            Assert.DoesNotThrow(() => hold(e, x => { var c = Card(x, "C06", AllFive); c.star = 2; return c; }));
            Assert.DoesNotThrow(() => hold(e, x => Card(x, "C05", "slotless", "submit1", "roll1")), "the three a card that does not score may carry");
            Assert.Catch(() => hold(e, x => Card(x, "C05", "slotless", "base10")), "a scoring kind on a card that does not score");
            Assert.Catch(() => hold(e, x => Card(x, "C06", "slotless", "roll1", "slotless")), "a kind twice");
            // 11-d: shelf and loot still give a new card at most one enchantment, in endless mode too.
            Assert.That(e.State.shop.offers.Where(o => o.category == "controller").All(o => o.controller.Enchantments().Length <= 1), Is.True);
        }

        /// <summary>
        /// E05 (11-d, A14): in endless mode the enchant table takes, with one effect-stream ticket, one of the cards that still
        /// miss an allowed kind (in card-row order) and, with a second ticket, one of the kinds that card misses, at the table's
        /// weights in the configured draw order; the kind joins the end of the card's list. Rows: one card left; a scoring card
        /// missing only mult2 (weight 4); a card that does not score missing only roll1 (25); two kinds missing; three
        /// candidates; a card without any (the main line's draw); every card full (the table cannot be bought). On the main
        /// line a card that has an enchantment is never a candidate.
        /// </summary>
        [Test] public void V116_E05_TheEnchantTableInEndlessTakesACardMissingAKindAndOneOfItsMissingKinds()
        {
            var e = Normal(Endless(93), x => x.gold = 999); Do(e, CommandKind.Buy, c => c.offerId = LootGold(e).offerId);
            var rows = new (string name, Func<RunState, List<ControllerInstance>> row)[]
            {
                ("one card left", x => new List<ControllerInstance> { Card(x, "C06", AllFive), Card(x, "C05", "slotless", "submit1", "roll1"), Card(x, "C07") }),
                ("missing only mult2", x => new List<ControllerInstance> { Card(x, "C06", "slotless", "base10", "submit1", "roll1") }),
                ("not scoring, missing only roll1", x => new List<ControllerInstance> { Card(x, "C05", "slotless", "submit1") }),
                ("two kinds missing", x => new List<ControllerInstance> { Card(x, "C06", "slotless", "base10", "mult2") }),
                ("three candidates", x => new List<ControllerInstance> { Card(x, "C06"), Card(x, "C07", "slotless"), Card(x, "C08", AllFive), Card(x, "C05", "slotless") }),
                ("without any", x => new List<ControllerInstance> { Card(x, "C07") }),
            };
            foreach (var (name, row) in rows)
            {
                string offer = null; var s = Normal(e, x => { x.controllers = row(x); offer = PutOffer(x, "service", "O11", cfg.Service("O11").baseBuyPrice); });
                var before = s.State.controllers.Select(c => c.Clone()).ToArray();
                var receipt = Do(s, CommandKind.Buy, c => c.offerId = offer).receipt; var after = s.State.controllers;
                var draws = receipt.randomResults.Where(r => r.stream == "effect").ToArray();
                Assert.That(draws.Length, Is.EqualTo(2), name);
                var candidates = before.Where(c => AllowedMissing(c).Length > 0).ToArray();
                Assert.That((draws[0].kind, draws[0].range), Is.EqualTo(("EnchantTarget", candidates.Length)), name);
                var target = candidates[draws[0].rawTicket]; var missing = AllowedMissing(target);
                Assert.That((draws[1].kind, draws[1].range), Is.EqualTo(("ControllerEnchantment", missing.Sum(k => Weight(target.definitionId, k)))), name);
                int ticket = draws[1].rawTicket; string kind = missing.First(k => (ticket -= Weight(target.definitionId, k)) < 0);
                Assert.That(after.Single(c => c.instanceId == target.instanceId).Enchantments(), Is.EqualTo(target.Enchantments().Concat(new[] { kind })), name);
                foreach (var c in before.Where(c => c.instanceId != target.instanceId)) Assert.That(after.Single(x => x.instanceId == c.instanceId).Enchantments(), Is.EqualTo(c.Enchantments()), name);
                if (name == "missing only mult2") Assert.That(kind, Is.EqualTo("mult2"));
                if (name == "not scoring, missing only roll1") Assert.That(kind, Is.EqualTo("roll1"));
                if (name == "without any") Assert.That(draws[1].range, Is.EqualTo(AllFive.Sum(k => Weight("C07", k))), "the main line's draw for a card without any");
            }
            string full = null; var none = Normal(e, x => { x.controllers = new List<ControllerInstance> { Card(x, "C06", AllFive), Card(x, "C05", "slotless", "submit1", "roll1") }; full = PutOffer(x, "service", "O11", cfg.Service("O11").baseBuyPrice); });
            Assert.That(Try(none, CommandKind.Buy, c => c.offerId = full).error, Is.EqualTo(GameSession.ServiceUnavailable), "every card full");
            // The main line: a card with an enchantment is no candidate, so a row of such cards cannot use the table.
            var main = Start(94); Do(main, CommandKind.StartStage); main = Qualified(main); Do(main, CommandKind.EndStage); Do(main, CommandKind.Continue);
            string table = null; main = Normal(main, x => { x.gold = 999; x.controllers = new List<ControllerInstance> { Card(x, "C06", "slotless") }; table = PutOffer(x, "service", "O11", cfg.Service("O11").baseBuyPrice); });
            Assert.That(Try(main, CommandKind.Buy, c => c.offerId = table).error, Is.EqualTo(GameSession.ServiceUnavailable));
        }
        private string[] AllowedMissing(ControllerInstance c) => cfg.enchantRules.rawDrawOrder.Where(k => k != "none" && Weight(c.definitionId, k) > 0 && !c.HasEnchantment(k)).ToArray();

        /// <summary>E05, 11-e: the touch (C114) at an endless boss's settlement gives a further kind to a card that already has
        /// one (never to itself, never to a full card); stage 24's settlement gives none (V116EndlessMainLineTests).</summary>
        [Test] public void V116_E05_TheTouchAtAnEndlessBossGivesAFurtherKind()
        {
            var s = Endless(95); Do(s, CommandKind.Buy, c => c.offerId = LootGold(s).offerId);
            s = Normal(s, x => x.controllers = new List<ControllerInstance> { Card(x, "C114"), Card(x, "C06", AllFive), Card(x, "C07", "slotless") });
            Do(s, CommandKind.LeaveShop); s = Clear(s); Leave(s); s = Clear(s); Leave(s);
            Do(s, CommandKind.StartStage); s = Qualified(s); var receipt = Do(s, CommandKind.EndStage).receipt;
            var target = receipt.randomResults.Single(r => r.kind == "EnchantTarget");
            Assert.That(target.range, Is.EqualTo(1), "only C07: not the touch itself, not the full card"); Assert.That(target.appliedValue, Is.EqualTo(s.State.controllers[2].instanceId));
            Assert.That(s.State.controllers[2].Enchantments().Length, Is.EqualTo(2)); Assert.That(s.State.controllers[2].Enchantments()[0], Is.EqualTo("slotless"));
            Assert.That(receipt.effects.Count(x => x.kind == "ControllerEnchanted" && x.sourceId == "C114"), Is.EqualTo(1));
        }

        /// <summary>E05 (3-e, 11-d): three copies that carry five different kinds between them merge in endless mode into a
        /// diamond that keeps all five.</summary>
        [Test] public void V116_E05_AMergeInEndlessKeepsEveryDifferentKind()
        {
            var s = Normal(Endless(96), x => x.gold = 999); Do(s, CommandKind.Buy, c => c.offerId = LootGold(s).offerId);
            string offer = null;
            s = Normal(s, x =>
            {
                x.controllers = new List<ControllerInstance> { Card(x, "C06", "slotless", "base10"), Card(x, "C06", "mult2", "submit1") };
                offer = PutOffer(x, "controller", "C06"); x.shop.offers.Single(o => o.offerId == offer).controller.enchantmentId = "roll1";
            });
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            var diamond = s.State.controllers.Single(c => c.definitionId == "C06");
            Assert.That(diamond.star, Is.EqualTo(2)); Assert.That(diamond.Enchantments(), Is.EqualTo(new[] { "slotless", "base10", "mult2", "submit1", "roll1" }));
        }

        /// <summary>11-b: in endless mode a scoring card with every kind counts each once - one more roll, one more submission,
        /// no ordinary slot, and the score of base10 and mult2 alone (the other three do not score).</summary>
        [Test] public void V116_E05_FiveEnchantmentsCountEachOnceInEndlessMode()
        {
            var s = Endless(97); Leave(s);
            Func<string[], GameSession> with = kinds => Normal(s, x => x.controllers = new List<ControllerInstance> { Card(x, "C06", kinds) });
            GameSession all = with(AllFive), two = with(new[] { "base10", "mult2" }), one = with(new[] { "base10" }), bare = with(new string[0]);
            Assert.That(all.InitialRolls, Is.EqualTo(bare.InitialRolls + 1)); Assert.That(all.InitialSubmissions, Is.EqualTo(bare.InitialSubmissions + 1));
            Assert.That(all.OrdinaryControllerSlotsUsed, Is.Zero); Assert.That(bare.OrdinaryControllerSlotsUsed, Is.EqualTo(1));
            var scores = new List<System.Numerics.BigInteger>();
            foreach (var start in new[] { all, two, one, bare })
            {
                Do(start, CommandKind.StartStage); Do(start, CommandKind.Roll);
                // The same dice (one dice stream); the unused rolls, which score, are made equal (roll1 gave one more).
                var session = Normal(start, x => x.hand.rollsRemaining = 0);
                foreach (var r in session.State.hand.currentResults.Take(session.State.stage.capacity)) Assert.That(session.TogglePending(r.dieId), Is.True);
                Do(session, CommandKind.ConfirmLocks); scores.Add(System.Numerics.BigInteger.Parse(session.PreviewScore().score));
            }
            Assert.That(scores[0], Is.EqualTo(scores[1]), "slotless, submit1 and roll1 add no score");
            Assert.That(scores[1], Is.GreaterThan(scores[2]), "mult2 counts"); Assert.That(scores[2], Is.GreaterThan(scores[3]), "base10 counts");
        }
    }
}
