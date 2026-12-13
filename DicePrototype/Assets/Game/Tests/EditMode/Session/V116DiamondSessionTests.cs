using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Session rules of p1.1.6 work package M1B-2 (docs/specs/v116/RULES_DELTA.md 2.2, 2.3-e, 2.6-e, 7-d and
    /// DIAMOND_PARAMS.md): the 21 cards whose effect happens in the session read the parameters of their star.
    /// Expected numbers are worked out here from the rule text. The pure functions behind them are compared with the
    /// independent reference in V113GoldenTests (grantCount, mercenaryDice, giftOffer, freeUnlocksPerHand, sellPrice).
    /// A normal run is needed for the limits of a normal run, so most tests switch the fixture's debug workspace back.
    /// </summary>
    public sealed class V116DiamondSessionTests : SessionTestSupport
    {
        private GameSession Normal(GameSession s, Action<RunState> edit) => Edit(s, x => { edit(x); x.isDebug = false; });
        private CommandResult Try(GameSession s, CommandKind kind, Action<SessionCommand> configure = null) { var c = Command(s, kind); configure?.Invoke(c); return s.Execute(c); }

        // ---- one-star behaviour is unchanged: the recorded run -------------------------------------------------------

        /// <summary>Everything a command leaves behind that existed before M1B-2: its receipt (gold, phase, score, every
        /// random record, every effect) and the state it ends in (streams, serials, cards, items, dice, the hand, the
        /// shop with its prices and groups). Fields added by M1B-2 are not written, so the text is comparable across it.</summary>
        private void Record(StringBuilder log, string label, CommandResult r, GameSession s)
        {
            log.Append(label).Append('|').Append(r.accepted ? "ok" : "no:" + r.error).Append('\n');
            if (r.accepted && r.receipt != null)
            {
                var t = r.receipt; log.Append(" gold ").Append(t.goldBefore).Append("->").Append(t.goldAfter).Append(" phase ").Append(t.phase).Append(" score ").Append(t.score).Append('\n');
                foreach (var x in t.randomResults) log.Append(" rng ").Append(x.stream).Append('|').Append(x.kind).Append('|').Append(x.sourceId).Append('|').Append(x.beforeState).Append('|').Append(x.afterState).Append('|').Append(x.range).Append('|').Append(x.rawTicket).Append('|').Append(x.rawValue).Append('|').Append(x.appliedValue).Append('\n');
                foreach (var e in t.effects) log.Append(" fx ").Append(e.kind).Append('|').Append(e.sourceId).Append('|').Append(e.dieId).Append('|').Append(e.faceId).Append('|').Append(e.otherDieId).Append('|').Append(e.detail).Append('|').Append(e.oldValue).Append('|').Append(e.newValue).Append('\n');
                if (t.settlement != null) { var m = t.settlement; log.Append(" settle ").Append(m.goldBefore).Append('|').Append(m.baseReward).Append('|').Append(m.unusedSubmissionReward).Append('|').Append(m.interest).Append('|').Append(m.interestPrincipal).Append('|').Append(m.interestPrincipalCap).Append('|').Append(m.controllerIncome).Append('|').Append(m.bountyIncome).Append('|').Append(m.goldAfter).Append('|').Append(m.lootKind).Append('\n'); }
            }
            var st = s.State;
            log.Append(" st ").Append(st.phase).Append('|').Append(st.gold).Append('|').Append(st.diceRngState).Append('|').Append(st.shopRngState).Append('|').Append(st.effectRngState).Append('|').Append(st.stageRngState).Append('|').Append(st.nextItemSerial).Append('|').Append(st.nextDieSerial).Append('|').Append(st.nextOfferSerial).Append('\n');
            log.Append(" stage ").Append(st.stage.stageIndex).Append('|').Append(st.stage.score).Append('|').Append(st.stage.target).Append('|').Append(st.stage.capacity).Append('|').Append(st.stage.remainingSubmissions).Append('|').Append(st.stage.warIncomeCount).Append('|').Append(st.stage.modifierId).Append('|').Append(st.stage.modifierNullified).Append('\n');
            foreach (var c in st.controllers)
                log.Append(" card ").Append(c.instanceId).Append('|').Append(c.definitionId).Append('|').Append(c.star).Append('|').Append(string.Join(",", c.Enchantments())).Append('|').Append(c.state.growth).Append('|').Append(c.state.growthCatchup).Append('|').Append(c.state.fundAccrual).Append('|').Append(c.state.saleBonus).Append('|').Append(c.state.activeColor).Append('|').Append(c.state.starPip).Append('|').Append(c.state.cultivationFacesChanged)
                    .Append('|').Append(st.phase == "Shop" ? s.GetControllerSalePrice(c.instanceId).ToString() : "-").Append('\n');
            foreach (var i in st.inventory) log.Append(" item ").Append(i.instanceId).Append('|').Append(i.contentId).Append('|').Append(i.usesRemaining).Append('\n');
            foreach (var d in st.dice)
                log.Append(" die ").Append(d.dieId).Append('|').Append(d.lifetime).Append('|').Append(d.isGlass).Append('|').Append(string.Join(",", d.faces.Select(f => f.faceId + ":" + f.permanentPip + ":" + f.baseColor + ":" + f.baseWeight + ":" + f.texture + ":" + f.isGold + ":" + f.cultivated))).Append('\n');
            if (st.hand != null) log.Append(" hand ").Append(st.hand.rollsUsed).Append('|').Append(st.hand.rollsRemaining).Append('|').Append(st.hand.unlockCardUsed).Append('|').Append(string.Join(",", st.hand.c05UsedEmitterIds)).Append('|').Append(string.Join(",", st.hand.orderedLockedIds))
                .Append('|').Append(string.Join(",", st.hand.currentResults.Select(x => x.dieId + ":" + x.currentFaceId + ":" + x.currentPip + ":" + x.currentColor))).Append('\n');
            if (st.phase == "Shop" && st.shop != null)
            {
                foreach (var o in st.shop.offers) log.Append(" offer ").Append(o.offerId).Append('|').Append(o.category).Append('|').Append(o.contentId).Append('|').Append(o.groupId).Append('|').Append(o.sold).Append('|').Append(s.GetOfferPrice(o)).Append('|').Append(o.controller == null ? "" : o.controller.instanceId + ":" + o.controller.enchantmentId + ":" + o.controller.state.growthCatchup).Append('\n');
                foreach (var g in st.shop.groups) log.Append(" group ").Append(g.groupId).Append('|').Append(g.kind).Append('|').Append(g.picks).Append('|').Append(g.picked).Append('|').Append(g.closed).Append('\n');
                log.Append(" shop ").Append(string.Join(",", st.shop.acquiredControllerIds)).Append('|').Append(string.Join(",", st.shop.paidControllerPrices.Select(p => p.instanceId + ":" + p.paid))).Append('\n');
            }
        }
        private CommandResult Step(GameSession s, StringBuilder log, string label, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var result = Try(s, kind, configure); Record(log, label, result, s); return result;
        }
        private void TryBuy(GameSession s, StringBuilder log, ShopOffer offer)
        {
            string die = null; string[] faces = Array.Empty<string>();
            if (offer.category == "die_upgrade")
            {
                int max = cfg.diceUpgrades.First(u => u.id == offer.contentId).maxSelectableFaces;
                foreach (var d in s.State.dice.Where(d => d.lifetime == "permanent").OrderBy(d => d.createdSerial))
                {
                    if (max <= 0) { if (s.IsUpgradeTargetLegal(offer.contentId, d.dieId, null)) { die = d.dieId; break; } continue; }
                    var face = d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).FirstOrDefault(f => s.IsUpgradeTargetLegal(offer.contentId, d.dieId, f.faceId));
                    if (face != null) { die = d.dieId; faces = new[] { face.faceId }; break; }
                }
            }
            Step(s, log, "Buy " + offer.offerId + " " + offer.category + ":" + offer.contentId, CommandKind.Buy, c => { c.offerId = offer.offerId; c.targetDieId = die; c.targetFaceIds = faces; });
        }
        /// <summary>One stage played by a fixed script: the pressure challenge on a middle stage, a roll, all dice but two
        /// locked, rolls until none is left (C05), one unlock when a source offers it (C154), a submission, the target
        /// reached by an edit of the state (the script is about the cards, not about scoring), the settlement.</summary>
        private GameSession PlayStage(GameSession s, StringBuilder log)
        {
            if (s.State.phase == "StagePreview")
            {
                if (cfg.stages[s.State.stage.stageIndex].riskEnabled && s.State.stage.stageIndex % 3 == 1) Step(s, log, "Risk", CommandKind.ChooseChallenge, c => c.risk = true);
                Step(s, log, "StartStage", CommandKind.StartStage);
            }
            Step(s, log, "Roll", CommandKind.Roll);
            var ids = s.State.hand.currentResults.Select(r => r.dieId).ToArray(); int locks = Math.Min(s.State.stage.capacity, Math.Max(2, ids.Length - 2));
            foreach (string id in ids.Take(locks)) Assert.That(s.TogglePending(id), Is.True);
            Step(s, log, "Lock", CommandKind.ConfirmLocks);
            for (int guard = 0; guard < 12 && s.State.hand.rollsRemaining > 0; guard++) if (!Step(s, log, "Roll", CommandKind.Roll).accepted) break;
            string first = s.State.hand.orderedLockedIds[0]; var quote = s.UnlockQuote(first);
            log.Append(" unlock ").Append(quote.available).Append('|').Append(quote.sourceId).Append('|').Append(quote.sourceInstanceId).Append('|').Append(quote.freeAvailable).Append('\n');
            if (quote.available) Step(s, log, "Unlock", CommandKind.UnlockDie, c => c.targetDieId = first);
            Step(s, log, "Submit", CommandKind.Submit);
            if ((s.State.phase == "HandReady" || s.State.phase == "Selecting") && !s.State.stage.qualified)
                s = Normal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; });
            if (s.State.phase == "HandReady" || s.State.phase == "Selecting") Step(s, log, "EndStage", CommandKind.EndStage);
            if (s.State.phase == "StageSettlement") Step(s, log, "Continue", CommandKind.Continue);
            return s;
        }
        /// <summary>One shop by a fixed script: the boss loot first, the gifts, one sale of a card that was not in the
        /// starting row and one of an item, a refresh, every shelf offer but the new dice once in shelf order (more dice
        /// would leave more than two unlocked and C05 would never act), then the next stage.</summary>
        private void PlayShop(GameSession s, StringBuilder log, HashSet<string> startingCards)
        {
            foreach (var offer in s.State.shop.offers.Where(o => o.groupId == "LOOT").ToArray()) { if (!s.IsLootPending) break; TryBuy(s, log, offer); }
            foreach (var offer in s.State.shop.offers.Where(o => !string.IsNullOrEmpty(o.groupId) && o.groupId != "LOOT").ToArray()) TryBuy(s, log, offer);
            var extra = s.State.controllers.LastOrDefault(c => !startingCards.Contains(c.instanceId));
            if (extra != null) Step(s, log, "Sell " + extra.definitionId, CommandKind.Sell, c => c.itemInstanceId = extra.instanceId);
            var item = s.State.inventory.FirstOrDefault();
            if (item != null) Step(s, log, "Sell " + item.contentId, CommandKind.Sell, c => c.itemInstanceId = item.instanceId);
            Step(s, log, "Refresh", CommandKind.RefreshControllers);
            foreach (var offer in s.State.shop.offers.Where(o => string.IsNullOrEmpty(o.groupId) && !o.sold && o.category != "new_die").ToArray()) TryBuy(s, log, offer);
            Step(s, log, "LeaveShop", CommandKind.LeaveShop);
        }
        /// <summary>A normal run: the first stage without cards, the given one-star cards placed in the first shop (seven
        /// slots, the named ones slotless, every hand at its highest level), then `stages` more stages and shops by the
        /// two scripts above.</summary>
        private string RecordedRun(uint seed, int stages, string[] cards, string[] slotless)
        {
            var log = new StringBuilder(); var s = New(seed); s = PlayStage(s, log);
            s = Normal(s, x =>
            {
                Equip(x, cards); foreach (var c in x.controllers.Where(c => slotless.Contains(c.definitionId))) c.enchantmentId = "slotless";
                x.controllerSlotPurchases = cfg.maxOrdinaryControllerSlots - cfg.initialControllerSlots; x.controllerSlots = cfg.maxOrdinaryControllerSlots; x.gold = 80;
                foreach (var level in x.handLevels) level.level = cfg.Hand(level.handId).maxLevel; // a hand worth half the target, for C97
            });
            var starting = new HashSet<string>(s.State.controllers.Select(c => c.instanceId), StringComparer.Ordinal);
            Assert.That(s.State.isDebug, Is.False); Assert.That(s.State.controllers.All(c => c.star == 1), Is.True);
            for (int i = 0; i < stages; i++)
            {
                Assert.That(s.State.phase, Is.EqualTo("Shop"), "stage " + i); PlayShop(s, log, starting);
                Assert.That(s.State.phase, Is.EqualTo("StagePreview"), "stage " + i); s = PlayStage(s, log);
            }
            Assert.That(s.State.isDebug, Is.False); Assert.That(s.State.controllers.All(c => c.star == 1), Is.True, "no diamond in the recorded run");
            return log.ToString();
        }
        private static string Sha(string text) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant(); }

        // The three recorded runs hold, as one-star cards, every card M1B-2 touches (and a mimic copying one of them).
        private static readonly string[] HandCards = { "C131", "C136", "C110", "C05", "C154", "C97", "C41", "C52" };
        private static readonly string[] EconomyCards = { "C95", "C96", "C99", "C133", "C98", "C140", "C111", "C113" };
        private static readonly string[] SettlementCards = { "C112", "C114", "C115", "C116", "C120", "C121" };

        /// <summary>
        /// RULES_DELTA 1 and 2.2-a ("one-star rules do not change"): three scripted normal runs without any diamond,
        /// holding the 21 session-side cards as one-star cards, leave exactly the receipts and states they left on commit
        /// 4fb4c2302 (the commit before M1B-2 touched the session): every ticket of the four streams in the same order
        /// with the same range, every effect record, every price, every state. The three digests were recorded by running
        /// this very test on that commit.
        /// </summary>
        [Test] public void V116_ARunWithoutDiamondsLeavesTheReceiptsAndStatesItLeftBeforeTheSessionSideDiamonds()
        {
            var runs = new[]
            {
                new { name = "hand", log = RecordedRun(11, 8, HandCards, new[] { "C131" }), digest = "af1fde7c91832a239dd946a99ac5d206b699abb314a1d640e1c1c3c188dc1c6d" },
                new { name = "economy", log = RecordedRun(12, 8, EconomyCards, new[] { "C111", "C113", "C140" }), digest = "e8a89547258f776f4a16dc2fb3e4083b373a4f5d7c02673ce9ec582182787bc5" },
                new { name = "settlement", log = RecordedRun(13, 8, SettlementCards, new[] { "C120", "C121" }), digest = "7dcdad009c52bdb799052ab4cea1b167e25bca39c05d3a8302b01e3b4548d217" },
            };
            foreach (var run in runs) if (Sha(run.log) != run.digest) File.WriteAllText(Path.Combine(Path.GetTempPath(), "v116-recorded-run-" + run.name + ".txt"), run.log);
            // The script really exercised the cards: each of these lines is in one of the runs.
            string all = string.Join("\n", runs.Select(r => r.log));
            foreach (string needle in new[] { " fx ModifierNullified|C131|", " fx DieAdded|C136|", "|C110Item|", " fx ExtraRolls|C05|", " fx DieUnlocked|C154|", " fx WarIncome|C97|", " fx FundAccrued|C52|",
                " fx SaleBonusGrown|C99|", "|GiftC111|", "|GiftC113|", "|C112Controller|", " fx ControllerEnchanted|C114|", "|C115Face|", " fx DieAdded|C116|", " fx Sold|" })
                Assert.That(all.Contains(needle), Is.True, "the recorded runs never show " + needle);
            foreach (var run in runs)
            {
                Assert.That(Sha(run.log), Is.EqualTo(run.digest), "the " + run.name + " run differs from the recording; its text is in " + Path.Combine(Path.GetTempPath(), "v116-recorded-run-" + run.name + ".txt"));
            }
        }
    }
}
