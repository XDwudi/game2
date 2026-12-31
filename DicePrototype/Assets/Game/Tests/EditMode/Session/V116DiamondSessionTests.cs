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
        private GameSession Normal(GameSession s, Action<RunState> edit) => EditNormal(s, edit);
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
            return P116Recordings.AsBefore(log.ToString()); // v1.2 (T-202)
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
        /// W6 (2026-12-14, TEST_CHANGES W6-04): the calibrated main-line curve changed the targets in these runs, so the
        /// digests were recorded again on commit 4f23fdb5a with the code unchanged. With the configuration of 2f9152a07 the
        /// same code still gives the digests recorded on 4fb4c2302 (af1fde7c..., e8a89547..., 7dcdad00...; checked that day).
        /// </summary>
        [Test] public void V116_ARunWithoutDiamondsLeavesTheReceiptsAndStatesItLeftBeforeTheSessionSideDiamonds()
        {
            var runs = new[]
            {
                new { name = "hand", log = RecordedRun(11, 8, HandCards, new[] { "C131" }), digest = "91841f78e1c18aa4cf91e46bc2cd5ee9465cfe8be7d72c8e03c6fae8dc88e789" },
                new { name = "economy", log = RecordedRun(12, 8, EconomyCards, new[] { "C111", "C113", "C140" }), digest = "7fe6a02508508f770e3ade179cad9cf62a470bffa95590924f8ff6b0eec3f315" },
                new { name = "settlement", log = RecordedRun(13, 8, SettlementCards, new[] { "C120", "C121" }), digest = "80b1ac9d1ff13e46cf3044589758b3d58ec13fe04cb6475486048b837c79fd3c" },
            };
            foreach (var run in runs) if (Sha(run.log) != run.digest) File.WriteAllText(Path.Combine(Path.GetTempPath(), "v116-recorded-run-" + run.name + ".txt"), run.log);
            // v1.2 (T-203): the economy run holds a C137, whose star p1.2.0 draws otherwise (3.4). Up to that draw it is the old run.
            Assert.That(P116Recordings.Before(runs[1].log, 3584), Is.EqualTo("27eb942b400fe81efefc0b925a6d8a2916e8a329b98adadf720453e942a2f74f"), "the economy run before the first star");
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

        // ---- fixtures of the per-card tests ------------------------------------------------------------------------

        /// <summary>Moves the fixture's first shop to the shop after another stage (0-based, not a boss stage), keeping the settlement consistent.</summary>
        private void MoveShop(RunState x, int index)
        {
            if (index == 0) return;
            var def = cfg.stages[index]; Assert.That(def.stageKind, Is.Not.EqualTo("boss"), "the fixture has no boss loot");
            x.stage.stageIndex = index; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, index); x.stage.score = x.stage.target;
            x.stage.risk = false; x.stage.reward = def.normalReward;
            x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
            x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
            int cycle = Math.Min(8, (index + 1) / 3 + 1); var step = cfg.growthCatchupPerCycle;
            foreach (var o in x.shop.offers.Where(o => o.category == "controller"))
                o.controller.state.growthCatchup = (long)(cycle - 1) * (ControllerRules.IsGrowthAdditive(o.contentId) ? step.additive : ControllerRules.IsGrowthMultiplier(o.contentId) ? step.multiplier : ControllerRules.IsGrowthBase(o.contentId) ? step.@base : 0);
        }
        /// <summary>Equips the row: "C95" a one-star card, "C95*" a diamond, "C95*:slotless" with an enchantment. More than
        /// five ordinary cards take the two slots a run can buy.</summary>
        private void Hold(RunState x, params string[] cards)
        {
            Equip(x, cards.Select(c => c.Split(':')[0].TrimEnd('*')).ToArray());
            for (int i = 0; i < cards.Length; i++)
            {
                if (cards[i].Split(':')[0].EndsWith("*", StringComparison.Ordinal)) x.controllers[i].star = 2;
                if (cards[i].Contains(":")) x.controllers[i].enchantmentId = cards[i].Split(':')[1];
            }
            x.controllerSlotPurchases = ControllerRules.OrdinaryUsed(x.controllers, cfg) > cfg.initialControllerSlots ? cfg.maxOrdinaryControllerSlots - cfg.initialControllerSlots : 0;
        }
        /// <summary>A normal run (not a debug workspace) in the shop after stage `stageIndex` with 200 gold; `edit` equips the cards.</summary>
        private GameSession NormalShop(Action<RunState> edit, int stageIndex = 0) => Edit(Shop(), x =>
        {
            MoveShop(x, stageIndex); x.gold = 200; edit(x);
            x.controllerSlots = cfg.initialControllerSlots + x.controllerSlotPurchases; x.isDebug = false; LastReceiptLeavesTheGold(x); // T-101
        });
        /// <summary>Plans this boss modifier for a cycle (0-based); a cycle that had it takes the one it replaces.</summary>
        private static void PlanBoss(RunState x, int cycle, string modifierId)
        {
            var other = x.cycles.FirstOrDefault(c => c.modifierId == modifierId); if (other != null) other.modifierId = x.cycles[cycle].modifierId;
            x.cycles[cycle].modifierId = modifierId;
        }
        /// <summary>Leaves the shop and starts the next stage (with the pressure challenge when asked).</summary>
        private CommandResult Start(GameSession s, bool risk = false)
        {
            Do(s, CommandKind.LeaveShop); if (risk) Do(s, CommandKind.ChooseChallenge, c => c.risk = true); return Do(s, CommandKind.StartStage);
        }
        /// <summary>Clears the stage in progress: the target is reached by an edit, then the stage is ended and settled.</summary>
        private CommandResult Clear(ref GameSession s)
        {
            s = Normal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; }); return Do(s, CommandKind.EndStage);
        }
        private static EffectRecord[] Effects(CommandResult r, string kind, string sourceId = null) => r.receipt.effects.Where(e => e.kind == kind && (sourceId == null || e.sourceId == sourceId)).ToArray();
        private static RandomRecord[] Draws(CommandResult r, string kind) => r.receipt.randomResults.Where(x => x.kind == kind).ToArray();
        private void AssertReloads(GameSession s)
        {
            var saved = s.State; GameSession again = null;
            Assert.That(() => again = new GameSession(cfg, new MemorySaveStore(), saved), Throws.Nothing, "the state after the command is a legal save");
            Assert.That(GameSession.StateHash(again.State), Is.EqualTo(GameSession.StateHash(saved)));
        }
        private void AssertRejected(RunState x, string message) => Assert.That(() => new GameSession(cfg, new MemorySaveStore(), x), Throws.Exception.With.Message.EqualTo(message));
        private static int[] Pips(DieInstance d) => d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => f.permanentPip).ToArray();

        // ---- gold at the settlement: C95, C133, C96 (RULES_DELTA 2.2-a, 2.2-b class A) -------------------------------

        [Test] public void V116_SteadyJobPaysThreeGoldAStageAndTwelveAsADiamond()
        {
            // C95 goldPerStage 3 -> 12. A diamond and a one-star copy are two sources (7-d): 12 + 3. A one-star mimic left of a
            // diamond reads one star (2.5-a): 3 + 12; a diamond mimic reads the diamond: 12 + 12.
            var rows = new[] { new { cards = new[] { "C95" }, income = 3L }, new { cards = new[] { "C95*" }, income = 12L }, new { cards = new[] { "C95*", "C95" }, income = 15L },
                new { cards = new[] { "C41", "C95*" }, income = 15L }, new { cards = new[] { "C41*", "C95*" }, income = 24L }, new { cards = new[] { "C41*", "C95" }, income = 6L } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => Hold(x, row.cards)); Start(s); var before = s.State.gold; var result = Clear(ref s); var t = result.receipt.settlement; string label = string.Join("+", row.cards);
                Assert.That(t.controllerIncome, Is.EqualTo(row.income), label); Assert.That(t.bountyIncome, Is.EqualTo(0), label);
                Assert.That(t.goldAfter, Is.EqualTo(before + t.baseReward + t.unusedSubmissionReward + t.interest + row.income), label); Assert.That(s.State.gold, Is.EqualTo(t.goldAfter), label);
                Assert.That(result.receipt.randomResults, Is.Empty, label); AssertReloads(s);
            }
        }

        [Test] public void V116_BountyHunterPaysTheBossAndPressureGoldOfItsStar()
        {
            // C133: boss 4 -> 16, pressure 2 -> 8; an ordinary stage pays nothing.
            var rows = new[] { new { cards = new[] { "C133" }, boss = 4L, pressure = 2L }, new { cards = new[] { "C133*" }, boss = 16L, pressure = 8L }, new { cards = new[] { "C133*", "C133" }, boss = 20L, pressure = 10L } };
            foreach (var row in rows)
            {
                string label = string.Join("+", row.cards);
                // The shop after stage 1: the next stage is the pressure stage of the first cycle.
                var pressure = NormalShop(x => Hold(x, row.cards)); Start(pressure, true); var settled = Clear(ref pressure).receipt.settlement;
                Assert.That(settled.risk, Is.True); Assert.That(settled.bountyIncome, Is.EqualTo(row.pressure), label); Assert.That(settled.controllerIncome, Is.EqualTo(row.pressure), label);
                var plain = NormalShop(x => Hold(x, row.cards)); Start(plain); Assert.That(Clear(ref plain).receipt.settlement.bountyIncome, Is.EqualTo(0), label + " without the challenge");
                // The shop after stage 2: the next stage is the boss of the first cycle.
                var boss = NormalShop(x => { Hold(x, row.cards); PlanBoss(x, 0, "B13"); }, 1); Start(boss); settled = Clear(ref boss).receipt.settlement;
                Assert.That(settled.stageKind, Is.EqualTo("boss")); Assert.That(settled.bountyIncome, Is.EqualTo(row.boss), label); Assert.That(settled.controllerIncome, Is.EqualTo(row.boss), label); AssertReloads(boss);
            }
        }

        [Test] public void V116_CompoundInterestRaisesThePrincipalByTheAmountOfItsStar()
        {
            // C96 interestPrincipalAdd 25 -> 100 on the base cap of 25; interest is 1 per 5 gold of principal.
            Assert.That(cfg.maxInterestPrincipal, Is.EqualTo(25)); Assert.That(cfg.interestDivisor, Is.EqualTo(5));
            var rows = new[] { new { cards = new[] { "C96" }, cap = 50L }, new { cards = new[] { "C96*" }, cap = 125L }, new { cards = new[] { "C96*", "C96" }, cap = 150L } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => Hold(x, row.cards)); Assert.That(s.InterestPrincipalCapIn(s.State), Is.EqualTo(row.cap), string.Join("+", row.cards));
                Start(s); var t = Clear(ref s).receipt.settlement;
                Assert.That(t.goldBefore, Is.EqualTo(200)); Assert.That(t.interestPrincipalCap, Is.EqualTo(row.cap)); Assert.That(t.interestPrincipal, Is.EqualTo(row.cap)); Assert.That(t.interest, Is.EqualTo(row.cap / 5)); AssertReloads(s);
            }
        }

        // ---- C97: gold per trigger, still twice a stage (2.2-c) ------------------------------------------------------

        [Test] public void V116_WarChestPaysTheGoldOfItsStarAndStillTwiceAStage()
        {
            // Five red fours clear the first stage in one hand, so the hand is worth at least half the target.
            var rows = new[] { new { stars = new[] { 1 }, gold = 3L }, new { stars = new[] { 2 }, gold = 12L }, new { stars = new[] { 2, 1 }, gold = 15L } };
            foreach (var row in rows)
                foreach (int already in new[] { 0, 1, 2 })
                {
                    var s = Selecting(new[] { 4, 4, 4, 4, 4 }, new[] { "red", "red", "red", "red", "red" }, row.stars.Select(_ => "C97").ToArray());
                    s = Edit(s, x => { for (int i = 0; i < row.stars.Length; i++) x.controllers[i].star = row.stars[i]; x.stage.warIncomeCount = already; });
                    long before = s.State.gold; var result = Do(s, CommandKind.Submit); var paid = Effects(result, "WarIncome"); string label = string.Join("+", row.stars) + " after " + already;
                    if (already == 2) { Assert.That(paid, Is.Empty, label + ": the two triggers of the stage are used whatever the star"); Assert.That(s.State.gold, Is.EqualTo(before), label); continue; }
                    Assert.That(paid.Single().newValue, Is.EqualTo(row.gold), label); Assert.That(paid.Single().oldValue, Is.EqualTo(already + 1), label);
                    Assert.That(s.State.gold, Is.EqualTo(before + row.gold), label); Assert.That(s.State.stage.warIncomeCount, Is.EqualTo(already + 1), label);
                }
        }

        // ---- C99 and C52: what the cards are worth (2.2-d, 2.3-e) ----------------------------------------------------

        [Test] public void V116_TreasureBowlRaisesEveryCardByTheAmountOfItsStarAndADiamondIsOneCard()
        {
            // C99 saleBonusPerStage 1 -> 4. Every card held gains it once per stage; a diamond card is one card.
            var rows = new[] { new { cards = new[] { "C99", "C46*", "C10" }, bonus = 1L }, new { cards = new[] { "C99*", "C46*", "C10" }, bonus = 4L }, new { cards = new[] { "C99*", "C99", "C46*" }, bonus = 5L } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => Hold(x, row.cards)); Start(s); var result = Clear(ref s); var grown = Effects(result, "SaleBonusGrown", "C99").Single();
                Assert.That(grown.newValue, Is.EqualTo(row.bonus)); Assert.That(grown.oldValue, Is.EqualTo(3), "three cards, the diamond counted once");
                Assert.That(s.State.controllers.Select(c => c.state.saleBonus), Is.All.EqualTo(row.bonus)); AssertReloads(s);
            }
            // Sold in the next shop: the diamond C46 is (3 x 5) / 2 = 7 and 4 on top (the reference's SP-20).
            var shop = NormalShop(x => Hold(x, "C99*", "C46*")); Start(shop); Clear(ref shop); Do(shop, CommandKind.Continue);
            Assert.That(shop.GetControllerSalePrice(shop.State.controllers[1].instanceId), Is.EqualTo(11));
        }

        [Test] public void V116_GrowthFundGainsThreeAStageAndTwelveAsADiamondEachCardItsOwn()
        {
            // C52 costs 4. One star: 4 / 2 + 3 per stage. Diamond: (3 x 4) / 2 + 12 per stage (2.3-e).
            // A diamond mimic of a diamond reads the diamond (2.5-b): 12 on the mimic and 12 on the card it copies.
            var copy = NormalShop(x => Hold(x, "C41*", "C52*", "C46")); Start(copy); Clear(ref copy);
            Assert.That(copy.State.controllers.Select(c => c.state.fundAccrual), Is.EqualTo(new long[] { 12, 12, 0 }));
            // Row: diamond, one-star, a one-star mimic of a diamond (reads one star, 2.5-a: 3), that diamond.
            var s = NormalShop(x => Hold(x, "C52*", "C52", "C41", "C52*")); Start(s); var result = Clear(ref s); var cards = s.State.controllers;
            Assert.That(cards.Select(c => c.state.fundAccrual), Is.EqualTo(new long[] { 12, 3, 3, 12 }));
            Assert.That(Effects(result, "FundAccrued", "C52").Select(e => e.detail + ":" + e.newValue), Is.EqualTo(cards.Select(c => c.instanceId + ":" + c.state.fundAccrual)));
            Do(s, CommandKind.Continue);
            Assert.That(s.GetControllerSalePrice(cards[0].instanceId), Is.EqualTo(18)); Assert.That(s.GetControllerSalePrice(cards[1].instanceId), Is.EqualTo(5)); AssertReloads(s);
            // A second stage: 24 on the diamond; it sells for 6 + 24 = 30 (the reference's SP-18), the one-star copy for 2 + 6 (SP-19).
            Start(s); Clear(ref s); Do(s, CommandKind.Continue);
            Assert.That(s.State.controllers[0].state.fundAccrual, Is.EqualTo(24)); Assert.That(s.GetControllerSalePrice(cards[0].instanceId), Is.EqualTo(30)); Assert.That(s.GetControllerSalePrice(cards[1].instanceId), Is.EqualTo(8));
            long gold = s.State.gold; Do(s, CommandKind.Sell, c => c.itemInstanceId = cards[0].instanceId); Assert.That(s.State.gold, Is.EqualTo(gold + 30));
        }

        // ---- C98: the price change of its star, never below 1 (DIAMOND_PARAMS C98) -----------------------------------

        [Test] public void V116_HagglerTakesOneOffAndFourAsADiamondNeverBelowOne()
        {
            // C46 costs 5, C43 6, the die upgrade U06 3 (4 when self-selected). -1 per one-star source, -4 per diamond source.
            var rows = new[] { new { cards = new[] { "C98" }, c46 = 4, c43 = 5, u06 = 2, self = 3 }, new { cards = new[] { "C98*" }, c46 = 1, c43 = 2, u06 = 1, self = 1 },
                new { cards = new[] { "C98*", "C98" }, c46 = 1, c43 = 1, u06 = 1, self = 1 }, new { cards = new[] { "C98", "C98" }, c46 = 3, c43 = 4, u06 = 1, self = 2 } };
            foreach (var row in rows)
            {
                string a = null, b = null, u = null; var s = NormalShop(x => { Hold(x, row.cards); a = PutOffer(x, "controller", "C46"); b = PutOffer(x, "controller", "C43"); u = PutOffer(x, "die_upgrade", "U06", cfg.Upgrade("U06").buyPrice); });
                var state = s.State; Func<string, int> price = id => s.GetOfferPrice(state.shop.offers.Single(o => o.offerId == id)); string label = string.Join("+", row.cards);
                Assert.That(price(a), Is.EqualTo(row.c46), label); Assert.That(price(b), Is.EqualTo(row.c43), label); Assert.That(price(u), Is.EqualTo(row.u06), label);
                Assert.That(s.CustomDieUpgradeOptions().Single(o => o.upgradeId == "U06").price, Is.EqualTo(row.self), label);
                // Bought and sold in the same shop: never for more than was paid.
                long gold = state.gold; Do(s, CommandKind.Buy, c => c.offerId = a); Assert.That(s.State.gold, Is.EqualTo(gold - row.c46), label);
                string bought = s.State.controllers.Last().instanceId; Assert.That(s.GetControllerSalePrice(bought), Is.EqualTo(Math.Min(2, row.c46)), label);
                Do(s, CommandKind.Sell, c => c.itemInstanceId = bought); Assert.That(s.State.gold, Is.LessThanOrEqualTo(gold), label); AssertReloads(s);
            }
        }

        // ---- C05: the rolls of its star, once a hand per source (DIAMOND_PARAMS C05, 2.2-c) --------------------------

        [Test] public void V116_ThreeMoreRollsBecomeTwelveForADiamondOnceAHandPerSource()
        {
            var rows = new[] { new { cards = new[] { "C05" }, grants = new long[] { 3 } }, new { cards = new[] { "C05*" }, grants = new long[] { 12 } }, new { cards = new[] { "C05*", "C05" }, grants = new long[] { 12, 3 } },
                new { cards = new[] { "C41", "C05*" }, grants = new long[] { 3, 12 } } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => Hold(x, row.cards)); Start(s); Do(s, CommandKind.Roll); string label = string.Join("+", row.cards);
                Lock(s, s.State.dice.Take(3).Select(d => d.dieId).ToArray()); // two dice stay unlocked: C05's condition
                Do(s, CommandKind.Roll); Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(1), label);
                var last = Do(s, CommandKind.Roll); var extra = Effects(last, "ExtraRolls", "C05");
                Assert.That(extra.Select(e => e.newValue), Is.EqualTo(row.grants), label); Assert.That(extra.Select(e => e.detail), Is.EqualTo(s.State.controllers.Select(c => c.instanceId)), label);
                Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(row.grants.Sum()), label); AssertReloads(s);
                // Down to no roll again in the same hand: every source has acted.
                s = Normal(s, x => x.hand.rollsRemaining = 1); var again = Do(s, CommandKind.Roll);
                Assert.That(Effects(again, "ExtraRolls"), Is.Empty, label); Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(0), label);
            }
        }

        // ---- stage start: C110 and C136 ------------------------------------------------------------------------------

        [Test] public void V116_GrabBagDrawsOneItemAndFourAsADiamondOneTicketEachWhileThereIsRoom()
        {
            // C110 itemsPerStage 1 -> 4; each item is one ticket of the effect stream over the 13 items in id order.
            var ids = cfg.consumables.Select(c => c.id).OrderBy(x => x, StringComparer.Ordinal).ToArray();
            var rows = new[] { new { cards = new[] { "C110" }, slots = 5, items = 1 }, new { cards = new[] { "C110*" }, slots = 5, items = 4 }, new { cards = new[] { "C110*" }, slots = 3, items = 3 },
                new { cards = new[] { "C110*", "C110" }, slots = 5, items = 5 }, new { cards = new[] { "C110", "C110*" }, slots = 4, items = 4 }, new { cards = new[] { "C110*" }, slots = 2, items = 2 } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => { Hold(x, row.cards); x.consumableSlots = row.slots; }); Do(s, CommandKind.LeaveShop); var before = s.State; var result = Do(s, CommandKind.StartStage); var after = s.State;
                string label = string.Join("+", row.cards) + " with " + row.slots + " slots";
                // The same seed gives the same tickets: replayed here from the stream as it stood.
                var rng = new GameRng(before.effectRngState); var expected = Enumerable.Range(0, row.items).Select(_ => ids[rng.NextIndex(ids.Length)]).ToArray();
                Assert.That(after.inventory.Select(i => i.contentId), Is.EqualTo(expected), label); Assert.That(after.effectRngState, Is.EqualTo(rng.State), label + ": exactly one ticket per item, none for an item that did not fit");
                Assert.That(result.receipt.randomResults.Select(x => x.stream + ":" + x.kind + ":" + x.range), Is.EqualTo(Enumerable.Repeat("effect:C110Item:" + ids.Length, row.items)), label);
                Assert.That(Effects(result, "ItemGranted", "C110").Length, Is.EqualTo(row.items), label); AssertReloads(s);
            }
        }

        [Test] public void V116_MercenaryBringsOneDieAndFourAsADiamondUnderTheCapOfFour()
        {
            // C136 dicePerStage 1 -> 4; temporary dice at most 3, 4 while a diamond C136 is held; 10 dice in all.
            var rows = new[] { new { cards = new[] { "C136" }, permanent = 5, dice = new[] { 1 } }, new { cards = new[] { "C136*" }, permanent = 5, dice = new[] { 4 } },
                new { cards = new[] { "C136*", "C136" }, permanent = 5, dice = new[] { 4, 0 } }, new { cards = new[] { "C136", "C136*" }, permanent = 5, dice = new[] { 1, 3 } },
                new { cards = new[] { "C136*" }, permanent = 8, dice = new[] { 2 } }, new { cards = new[] { "C41", "C136*" }, permanent = 5, dice = new[] { 1, 3 } } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => { Hold(x, row.cards); while (x.dice.Count < row.permanent) x.dice.Add(DiceFactory.CreateStandard(cfg, x.nextDieSerial++)); });
                Do(s, CommandKind.LeaveShop); var before = s.State; var result = Do(s, CommandKind.StartStage); var after = s.State; string label = string.Join("+", row.cards) + " with " + row.permanent + " dice";
                var added = Effects(result, "DieAdded", "C136");
                Assert.That(before.controllers.Select(c => added.Count(e => e.detail == c.instanceId)), Is.EqualTo(row.dice), label);
                Assert.That(after.dice.Count(d => d.lifetime == "stage_temporary"), Is.EqualTo(row.dice.Sum()), label); Assert.That(after.dice.Count, Is.EqualTo(row.permanent + row.dice.Sum()), label);
                Assert.That(result.receipt.randomResults, Is.Empty, label + ": a mercenary die is a standard die, nothing is drawn"); Assert.That(after.hand.currentResults.Count, Is.EqualTo(after.dice.Count), label);
                AssertReloads(s);
            }
            // The cap of four belongs to the diamond: the same four temporary dice are not a legal state under a one-star C136.
            var four = NormalShop(x => Hold(x, "C136*")); Start(four); var illegal = four.State; illegal.controllers[0].star = 1; AssertRejected(illegal, "普通骰池数量超限。");
            // With four temporary dice the temporary-die item has no room either.
            var item = NormalShop(x => { Hold(x, "C136*"); AddItem(x, "I02"); }); Start(item);
            Assert.That(Try(item, CommandKind.UseItem, c => c.itemInstanceId = item.State.inventory[0].instanceId).error, Is.EqualTo("骰子已到上限（临时骰最多 4 颗，总数最多 10 颗）。"));
        }

        // ---- settlement: C112, C114, C115, C116, C120, C121 ----------------------------------------------------------

        [Test] public void V116_PaddingTheRanksGivesUpToFourCommonCardsOneByOne()
        {
            // C112: one random common card not held per stage; a diamond up to cardsPerStage = 4, each at its own turn: a free
            // slot, fewer than 10 cards, a card not held (the ones just given included). One ticket per card given.
            int commons = cfg.controllers.Count(c => c.rarity == "common");
            // The leftmost cultivation card rides for free (v1.1.1 section 6), so C38 is held from the start: a granted
            // cultivation card then takes a slot like any other card.
            // Five slots: C112 takes one, so four cards fit; every card held before takes one more away. With the two bought
            // slots (seven) a diamond and a one-star copy give 4 + 1. Eight cards held: the total of 10 leaves two.
            var rows = new[] { new { cards = new[] { "C112", "C38" }, slots = 5, given = 1 }, new { cards = new[] { "C112*", "C38" }, slots = 5, given = 4 }, new { cards = new[] { "C112*", "C112", "C38" }, slots = 7, given = 5 },
                new { cards = new[] { "C112*", "C112", "C38" }, slots = 5, given = 3 }, new { cards = new[] { "C112*", "C38", "C46", "C10" }, slots = 5, given = 2 }, new { cards = new[] { "C112*", "C38", "C46", "C10", "C13" }, slots = 5, given = 1 },
                new { cards = new[] { "C112*", "C38", "C46", "C10", "C13", "C50" }, slots = 5, given = 0 },
                new { cards = new[] { "C112*", "C38", "C46:slotless", "C10:slotless", "C13:slotless", "C50:slotless", "C06:slotless", "C63:slotless" }, slots = 5, given = 2 } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => { Hold(x, row.cards); x.controllerSlotPurchases = row.slots - cfg.initialControllerSlots; }); Start(s); var before = s.State; var result = Clear(ref s); var after = s.State; string label = string.Join("+", row.cards);
                int heldCommons = before.controllers.Select(c => c.definitionId).Distinct().Count(id => cfg.Controller(id).rarity == "common");
                var given = Effects(result, "ControllerGranted", "C112"); var tickets = Draws(result, "C112Controller");
                Assert.That(given.Length, Is.EqualTo(row.given), label); Assert.That(after.controllers.Count, Is.EqualTo(before.controllers.Count + row.given), label);
                Assert.That(tickets.Select(t => t.range), Is.EqualTo(Enumerable.Range(0, row.given).Select(n => commons - heldCommons - n)), label + ": each card is drawn among the commons not held at its turn");
                var granted = after.controllers.Skip(before.controllers.Count).ToArray();
                // The same seed gives the same cards: each ticket picks among the commons not held, in id order, the cards just given left out.
                var pool = cfg.controllers.Where(c => c.rarity == "common" && before.controllers.All(h => h.definitionId != c.id)).Select(c => c.id).OrderBy(x => x, StringComparer.Ordinal).ToList();
                for (int n = 0; n < row.given; n++) { Assert.That(granted[n].definitionId, Is.EqualTo(pool[tickets[n].rawTicket]), label + " card " + n); pool.RemoveAt(tickets[n].rawTicket); }
                Assert.That(result.receipt.randomResults.Count(r => r.stream == "effect"), Is.EqualTo(row.given), label + ": one ticket per card given and none besides");
                Assert.That(granted.All(c => c.star == 1 && c.enchantmentId == "none" && cfg.Controller(c.definitionId).rarity == "common"), Is.True, label);
                Assert.That(after.controllers.Select(c => c.definitionId).Distinct().Count(), Is.EqualTo(after.controllers.Select(c => c.definitionId).Count() - (row.cards.Count(c => c.StartsWith("C112", StringComparison.Ordinal)) - 1)), label + ": never a card that is held");
                Assert.That(ControllerRules.OrdinaryUsed(after.controllers, cfg), Is.LessThanOrEqualTo(after.controllerSlots), label); Assert.That(after.controllers.Count, Is.LessThanOrEqualTo(cfg.maxControllerInstances), label);
                Assert.That(Effects(result, "ControllersMerged"), Is.Empty, label); AssertReloads(s);
            }
        }

        [Test] public void V116_TheTouchEnchantsOneOtherCardPerBossAndFourAsADiamondDrawnOneAfterTheOther()
        {
            // C114 enchantsPerBoss 1 -> 4: each time one card among the other cards without an enchantment at that moment,
            // then its enchantment: two tickets of the effect stream per enchantment.
            var rows = new[] { new { cards = new[] { "C114", "C46", "C10", "C13", "C50", "C06", "C63" }, enchanted = 1 }, new { cards = new[] { "C114*", "C46", "C10", "C13", "C50", "C06", "C63" }, enchanted = 4 },
                new { cards = new[] { "C114*", "C46", "C10" }, enchanted = 2 }, new { cards = new[] { "C114*", "C114", "C46", "C10", "C13", "C50", "C06" }, enchanted = 5 }, new { cards = new[] { "C114*", "C46:slotless", "C10" }, enchanted = 1 } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => { Hold(x, row.cards); PlanBoss(x, 0, "B13"); }, 1); Start(s); var before = s.State; var result = Clear(ref s); var after = s.State; string label = string.Join("+", row.cards);
                var records = result.receipt.randomResults; var done = Effects(result, "ControllerEnchanted", "C114");
                Assert.That(done.Length, Is.EqualTo(row.enchanted), label);
                Assert.That(records.Select(r => r.stream + ":" + r.kind), Is.EqualTo(Enumerable.Range(0, row.enchanted).SelectMany(_ => new[] { "effect:EnchantTarget", "effect:ControllerEnchantment" })), label + ": a target ticket, then its enchantment, per enchantment and nothing else");
                // Replayed: the i-th target ticket picks among the cards (row order) without an enchantment at that moment, never the source itself.
                var open = before.controllers.Where(c => c.enchantmentId == "none").Select(c => c.instanceId).ToList(); int n = 0;
                foreach (var source in before.controllers.Where(c => c.definitionId == "C114"))
                    for (int i = 0; i < (source.star == 2 ? 4 : 1); i++)
                    {
                        var candidates = open.Where(id => id != source.instanceId).ToList(); if (candidates.Count == 0) break;
                        var ticket = records[2 * n]; Assert.That(ticket.range, Is.EqualTo(candidates.Count), label + " draw " + n); string target = candidates[ticket.rawTicket];
                        Assert.That(done[n].detail, Does.StartWith(target + ":"), label + " draw " + n); open.Remove(target); n++;
                    }
                Assert.That(n, Is.EqualTo(row.enchanted), label); Assert.That(done.Select(e => e.detail.Split(':')[0]).Distinct().Count(), Is.EqualTo(row.enchanted), label + ": different cards in the main run");
                Assert.That(after.controllers.Count(c => c.enchantmentId != "none"), Is.EqualTo(before.controllers.Count(c => c.enchantmentId != "none") + row.enchanted), label);
                Assert.That(after.controllers.All(c => c.Enchantments().Length <= 1), Is.True, label); AssertReloads(s);
            }
            // Not after an ordinary stage.
            var plain = NormalShop(x => Hold(x, "C114*", "C46")); Start(plain); Assert.That(Effects(Clear(ref plain), "ControllerEnchanted"), Is.Empty);
        }

        [Test] public void V116_RecruitingAddsOneDiePerBossAndFourAsADiamondUpToEightPermanentDice()
        {
            // C116 dicePerBoss 1 -> 4, never beyond 8 permanent dice. Every new die starts with its template ticket.
            var rows = new[] { new { cards = new[] { "C116" }, permanent = 5, dice = 1 }, new { cards = new[] { "C116*" }, permanent = 4, dice = 4 }, new { cards = new[] { "C116*" }, permanent = 5, dice = 3 },
                new { cards = new[] { "C116*" }, permanent = 6, dice = 2 }, new { cards = new[] { "C116*", "C116" }, permanent = 3, dice = 5 }, new { cards = new[] { "C116", "C116*" }, permanent = 5, dice = 3 } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => { Hold(x, row.cards); PlanBoss(x, 0, "B13"); while (x.dice.Count > row.permanent) x.dice.RemoveAt(x.dice.Count - 1); while (x.dice.Count < row.permanent) x.dice.Add(DiceFactory.CreateStandard(cfg, x.nextDieSerial++)); }, 1);
                Start(s); var result = Clear(ref s); var after = s.State; string label = string.Join("+", row.cards) + " with " + row.permanent + " dice";
                Assert.That(Effects(result, "DieAdded", "C116").Length, Is.EqualTo(row.dice), label); Assert.That(after.dice.Count(d => d.lifetime == "permanent"), Is.EqualTo(row.permanent + row.dice), label);
                Assert.That(Draws(result, "DieTemplate").Length, Is.EqualTo(row.dice), label + ": one new die drawn per die added, none for a die that did not fit");
                Assert.That(result.receipt.randomResults.All(r => r.stream == "effect"), Is.True, label); AssertReloads(s);
            }
        }

        [Test] public void V116_AccidentalWillowsDoesItsThreeFacesOnceAndFourTimesOverAsADiamond()
        {
            // C115: three different faces per pass, each a face ticket then an upgrade ticket. A diamond does passes = 4
            // (A9); within a pass the faces differ, a later pass starts from all faces again. One die has six faces, so the
            // ranges of the face tickets are 6, 5, 4 in every pass.
            var rows = new[] { new { cards = new[] { "C115" }, passes = 1 }, new { cards = new[] { "C115*" }, passes = 4 }, new { cards = new[] { "C115*", "C115" }, passes = 5 }, new { cards = new[] { "C41", "C115*" }, passes = 5 } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => { Hold(x, row.cards); x.dice.RemoveRange(1, x.dice.Count - 1); }); Start(s); var result = Clear(ref s); string label = string.Join("+", row.cards);
                var records = result.receipt.randomResults; var faces = Draws(result, "C115Face");
                Assert.That(records.Select(r => r.stream + ":" + r.kind), Is.EqualTo(Enumerable.Range(0, 3 * row.passes).SelectMany(_ => new[] { "effect:C115Face", "effect:C115Upgrade" })), label);
                Assert.That(faces.Select(f => f.range), Is.EqualTo(Enumerable.Range(0, row.passes).SelectMany(_ => new[] { 6, 5, 4 })), label);
                for (int pass = 0; pass < row.passes; pass++) Assert.That(faces.Skip(3 * pass).Take(3).Select(f => f.appliedValue).Distinct().Count(), Is.EqualTo(3), label + " pass " + pass + ": three different faces");
                Assert.That(Effects(result, "RandomUpgrade", "C115").Length, Is.EqualTo(3 * row.passes), label); AssertReloads(s);
            }
        }

        [Test] public void V116_ForcingTheSeedlingsAndMakingLittleOfItRunFourPassesAsDiamondsEachOnTheFacesAsTheyAre()
        {
            // C120: on every permanent die the three lowest faces below 6 gain a pip (ties by face id); C121: the three
            // highest above 1 lose one. A diamond does it passes = 4 times, each pass picking again. A standard die:
            //   C120: 123456 -> 234456 -> 345456 -> 455556 -> 566556        C121: 123456 -> 123345 -> 122334 -> 122223 -> 111222
            var rows = new[] { new { cards = new[] { "C120" }, pips = new[] { 2, 3, 4, 4, 5, 6 } }, new { cards = new[] { "C120*" }, pips = new[] { 5, 6, 6, 5, 5, 6 } }, new { cards = new[] { "C120*", "C120" }, pips = new[] { 6, 6, 6, 6, 6, 6 } },
                new { cards = new[] { "C121" }, pips = new[] { 1, 2, 3, 3, 4, 5 } }, new { cards = new[] { "C121*" }, pips = new[] { 1, 1, 1, 2, 2, 2 } }, new { cards = new[] { "C121", "C121*" }, pips = new[] { 1, 1, 1, 1, 1, 1 } },
                // Every pass of C120 comes before C121, whatever the order of the cards: 566556 -> 555555 -> 444555 -> 444444 -> 333444.
                new { cards = new[] { "C121*", "C120*" }, pips = new[] { 3, 3, 3, 4, 4, 4 } },
                // A one-star mimic of a diamond does one pass: 234456, then the diamond's four: 345456, 455556, 566556, 666666.
                new { cards = new[] { "C41", "C120*" }, pips = new[] { 6, 6, 6, 6, 6, 6 } } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => Hold(x, row.cards)); string label = string.Join("+", row.cards);
                Assert.That(s.State.dice.All(d => Pips(d).SequenceEqual(new[] { 1, 2, 3, 4, 5, 6 })), Is.True, "the fixture's dice are standard dice");
                Start(s); var result = Clear(ref s);
                foreach (var die in s.State.dice) Assert.That(Pips(die), Is.EqualTo(row.pips), label + " " + die.dieId);
                Assert.That(result.receipt.randomResults, Is.Empty, label); AssertReloads(s);
            }
        }

        // ---- the shop: C111, C113 (7-d), C140 (2.6-e) ----------------------------------------------------------------

        [Test] public void V116_PedlarAndSmithyOfferThreeToPickOneAndFourToTakeAllAsDiamonds()
        {
            // C111 / C113: giftChoices 3 -> 4, giftPicks 1 -> 4. With a one-star copy next to a diamond the candidates are
            // the larger number and the picks add up, never beyond the candidates (7-d). One ticket per candidate, drawn
            // after everything else of the shop.
            var rows = new[] { new { cards = new[] { "C111" }, choices = 3, picks = 1 }, new { cards = new[] { "C111*" }, choices = 4, picks = 4 }, new { cards = new[] { "C111", "C111*" }, choices = 4, picks = 4 },
                new { cards = new[] { "C111", "C111" }, choices = 3, picks = 2 }, new { cards = new[] { "C113" }, choices = 3, picks = 1 }, new { cards = new[] { "C113*" }, choices = 4, picks = 4 }, new { cards = new[] { "C113*", "C113" }, choices = 4, picks = 4 },
                new { cards = new[] { "C41", "C111*" }, choices = 4, picks = 4 } };
            foreach (var row in rows)
            {
                string card = row.cards.Last().TrimEnd('*'), label = string.Join("+", row.cards);
                var s = NormalShop(x => { Hold(x, row.cards); x.consumableSlots = cfg.maxConsumableSlots; }); Start(s); Clear(ref s); var opened = Do(s, CommandKind.Continue); var shop = s.State.shop;
                var group = shop.groups.Single(g => g.groupId == "GIFT_" + card); var offers = shop.offers.Where(o => o.groupId == group.groupId).ToArray(); var tickets = Draws(opened, "Gift" + card);
                Assert.That(offers.Length, Is.EqualTo(row.choices), label); Assert.That(group.picks, Is.EqualTo(row.picks), label); Assert.That(offers.Select(o => o.contentId).Distinct().Count(), Is.EqualTo(row.choices), label + ": different gifts");
                Assert.That(tickets.Length, Is.EqualTo(row.choices), label); Assert.That(tickets.Select(x => x.range), Is.EqualTo(Enumerable.Range(0, row.choices).Select(n => tickets[0].range - n)), label + ": drawn without replacement");
                if (card == "C111")
                {
                    // The same seed gives the same gifts: each ticket picks among the items left, in id order.
                    Assert.That(tickets[0].range, Is.EqualTo(cfg.consumables.Length), label); var left = cfg.consumables.Select(c => c.id).OrderBy(x => x, StringComparer.Ordinal).ToList();
                    for (int n = 0; n < row.choices; n++) { Assert.That(offers[n].contentId, Is.EqualTo(left[tickets[n].rawTicket]), label + " gift " + n); left.RemoveAt(tickets[n].rawTicket); }
                }
                Assert.That(opened.receipt.randomResults.Skip(opened.receipt.randomResults.Count - row.choices).All(x => x.stream == "shop" && x.kind == "Gift" + card), Is.True, label + ": the gift tickets are the last of the shop");
                Assert.That(offers.All(o => s.GetOfferPrice(o) == 0), Is.True, label);
                // Everything the group allows can be taken, and nothing more.
                foreach (var offer in offers) TryBuy(s, new StringBuilder(), offer);
                Assert.That(s.ShopGroups().Single(g => g.groupId == group.groupId).picked, Is.EqualTo(row.picks), label); Assert.That(s.ShopGroups().Single(g => g.groupId == group.groupId).closed, Is.True, label);
                if (card == "C111") Assert.That(s.State.inventory.Count, Is.EqualTo(row.picks), label);
                AssertReloads(s);
            }
            // The reference's GO-03: a diamond C111 with two free item slots - all four may be picked, two fit.
            var tight = NormalShop(x => Hold(x, "C111*")); Assert.That(tight.State.consumableSlots, Is.EqualTo(2)); Start(tight); Clear(ref tight); Do(tight, CommandKind.Continue);
            var gifts = tight.State.shop.offers.Where(o => o.groupId == "GIFT_C111").ToArray(); Assert.That(tight.ShopGroups().Single(g => g.groupId == "GIFT_C111").picks, Is.EqualTo(4));
            Do(tight, CommandKind.Buy, c => c.offerId = gifts[0].offerId); Do(tight, CommandKind.Buy, c => c.offerId = gifts[1].offerId);
            Assert.That(Try(tight, CommandKind.Buy, c => c.offerId = gifts[2].offerId).error, Is.EqualTo("道具栏位已满，可先出售道具。")); Assert.That(tight.State.inventory.Count, Is.EqualTo(2));
        }

        [Test] public void V116_ADiamondRecyclerPaysThreeGoldOnTopOfASaleButNotForItselfNorForACardOfThisShop()
        {
            // C140: cards sell at their full list price; a diamond pays goldPerSale = 3 on top of each card sold that was not
            // acquired in this shop, entered apart from the price (2.6-e). C46 costs 5, C10 3, C140 4.
            var one = NormalShop(x => Hold(x, "C140", "C46")); string c46 = one.State.controllers[1].instanceId;
            Assert.That(one.GetControllerSalePrice(c46), Is.EqualTo(5)); Assert.That(one.GetControllerSaleBonus(c46), Is.EqualTo(0));
            long gold = one.State.gold; var sold = Do(one, CommandKind.Sell, c => c.itemInstanceId = c46); Assert.That(one.State.gold, Is.EqualTo(gold + 5)); Assert.That(Effects(sold, GameSession.RecycleBonusEffect), Is.Empty);

            var s = NormalShop(x => { Hold(x, "C140*", "C46", "C10"); AddItem(x, "I01"); }); var row = s.State.controllers; gold = s.State.gold;
            Assert.That(s.GetControllerSalePrice(row[1].instanceId), Is.EqualTo(5)); Assert.That(s.GetControllerSaleBonus(row[1].instanceId), Is.EqualTo(3));
            sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = row[1].instanceId);
            Assert.That(Effects(sold, "Sold").Single().newValue, Is.EqualTo(5), "the price does not include the three gold"); var bonus = Effects(sold, GameSession.RecycleBonusEffect, "C140").Single();
            Assert.That(bonus.newValue, Is.EqualTo(3)); Assert.That(bonus.detail, Is.EqualTo(row[0].instanceId + ":" + row[1].instanceId)); Assert.That(s.State.gold, Is.EqualTo(gold + 8)); Assert.That(sold.receipt.randomResults, Is.Empty);
            // An item is not a card.
            gold = s.State.gold; sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.inventory[0].instanceId); Assert.That(s.State.gold, Is.EqualTo(gold + cfg.consumableSellPrice)); Assert.That(Effects(sold, GameSession.RecycleBonusEffect), Is.Empty);
            // A card bought in this shop: half price at most what was paid, and no three gold (the reference's SP-11).
            string offer = null; s = Edit(s, x => { offer = PutOffer(x, "controller", "C13"); x.isDebug = false; }); gold = s.State.gold; Do(s, CommandKind.Buy, c => c.offerId = offer);
            string bought = s.State.controllers.Last().instanceId; Assert.That(s.GetControllerSalePrice(bought), Is.EqualTo(1)); Assert.That(s.GetControllerSaleBonus(bought), Is.EqualTo(0));
            sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = bought); Assert.That(Effects(sold, GameSession.RecycleBonusEffect), Is.Empty); Assert.That(s.State.gold, Is.EqualTo(gold - 2 + 1));
            // The diamond itself: its full price 3 x 4 = 12 and nothing on top (SP-13).
            gold = s.State.gold; Assert.That(s.GetControllerSalePrice(row[0].instanceId), Is.EqualTo(12)); Assert.That(s.GetControllerSaleBonus(row[0].instanceId), Is.EqualTo(0));
            sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = row[0].instanceId); Assert.That(s.State.gold, Is.EqualTo(gold + 12)); Assert.That(Effects(sold, GameSession.RecycleBonusEffect), Is.Empty);
            // Without the diamond the last card is an ordinary sale again: 3 / 2 = 1.
            Assert.That(s.GetControllerSalePrice(row[2].instanceId), Is.EqualTo(1)); Assert.That(s.GetControllerSaleBonus(row[2].instanceId), Is.EqualTo(0)); AssertReloads(s);

            // A diamond next to a one-star copy: the one-star copy sells for 4 and 3 on top (SP-14); the diamond for 12 and nothing.
            var mixed = NormalShop(x => Hold(x, "C140*", "C140")); row = mixed.State.controllers;
            Assert.That(mixed.GetControllerSalePrice(row[1].instanceId), Is.EqualTo(4)); Assert.That(mixed.GetControllerSaleBonus(row[1].instanceId), Is.EqualTo(3)); Assert.That(mixed.GetControllerSaleBonus(row[0].instanceId), Is.EqualTo(0));
            // Two diamonds: each pays, 6 on a third card (SP-15), 3 on one of the two.
            var two = NormalShop(x => Hold(x, "C140*", "C140*", "C46")); row = two.State.controllers; gold = two.State.gold;
            Assert.That(two.GetControllerSaleBonus(row[0].instanceId), Is.EqualTo(3)); Assert.That(two.GetControllerSaleBonus(row[2].instanceId), Is.EqualTo(6));
            sold = Do(two, CommandKind.Sell, c => c.itemInstanceId = row[2].instanceId); Assert.That(two.State.gold, Is.EqualTo(gold + 5 + 6));
            Assert.That(Effects(sold, GameSession.RecycleBonusEffect).Select(e => e.detail + "=" + e.newValue), Is.EqualTo(new[] { row[0].instanceId + ":" + row[2].instanceId + "=3", row[1].instanceId + ":" + row[2].instanceId + "=3" }));
            // A one-star mimic of the diamond reads one star and pays nothing; a diamond mimic pays like the card it copies.
            var copy = NormalShop(x => Hold(x, "C41", "C140*", "C46")); Assert.That(copy.GetControllerSaleBonus(copy.State.controllers[2].instanceId), Is.EqualTo(3));
            var twin = NormalShop(x => Hold(x, "C41*", "C140*", "C46")); Assert.That(twin.GetControllerSaleBonus(twin.State.controllers[2].instanceId), Is.EqualTo(6));
        }

        [Test] public void V116_BuyingAndSellingInOneShopNeverPaysWithADiamondHagglerAndADiamondRecycler()
        {
            // 2.6-e, 2.6-d: every card of the shelf bought and sold again, with -4 on the price, full-price resale and the
            // three gold of the recycler in play - the wallet never ends above where it started.
            var s = NormalShop(x => { Hold(x, "C98*", "C140*"); PutOffer(x, "controller", "C46"); PutOffer(x, "controller", "C43"); PutOffer(x, "controller", "C13"); });
            foreach (var offer in s.State.shop.offers.Where(o => o.category == "controller").ToArray())
            {
                long gold = s.State.gold; int price = s.GetOfferPrice(offer); Assert.That(price, Is.EqualTo(Math.Max(1, cfg.Controller(offer.contentId).buyPrice + ControllerRules.EnchantPrice(offer.controller.enchantmentId, cfg) - 4)), offer.contentId);
                Do(s, CommandKind.Buy, c => c.offerId = offer.offerId); string bought = s.State.controllers.Last().instanceId;
                Assert.That(s.GetControllerSalePrice(bought), Is.LessThanOrEqualTo(price), offer.contentId); Assert.That(s.GetControllerSaleBonus(bought), Is.EqualTo(0), offer.contentId);
                var sold = Do(s, CommandKind.Sell, c => c.itemInstanceId = bought); Assert.That(Effects(sold, GameSession.RecycleBonusEffect), Is.Empty, offer.contentId);
                Assert.That(s.State.gold, Is.LessThanOrEqualTo(gold), offer.contentId + ": bought and sold again without a profit");
            }
            // The reference's SP-17: two old C10 and a third bought for 3 merge; the parts were worth 3 + 3 (full price) + 1
            // (bought here), so the diamond sells for 7 instead of its full 9, and the recycler adds its 3 because the card
            // that stayed was not acquired here. Selling the two old cards instead would have brought (3 + 3) x 2 = 12.
            string third = null; var merge = NormalShop(x => { Hold(x, "C140*", "C10", "C10"); third = PutOffer(x, "controller", "C10"); }); long before = merge.State.gold;
            Assert.That(merge.State.controllers.Skip(1).Sum(c => merge.GetControllerSalePrice(c.instanceId) + merge.GetControllerSaleBonus(c.instanceId)), Is.EqualTo(12));
            Do(merge, CommandKind.Buy, c => c.offerId = third); string diamond = merge.State.controllers[1].instanceId; Assert.That(merge.State.controllers[1].star, Is.EqualTo(2));
            Assert.That(merge.GetControllerSalePrice(diamond), Is.EqualTo(7)); Assert.That(merge.GetControllerSaleBonus(diamond), Is.EqualTo(3));
            Do(merge, CommandKind.Sell, c => c.itemInstanceId = diamond); Assert.That(merge.State.gold, Is.EqualTo(before - 3 + 7 + 3)); Assert.That(merge.State.gold - before, Is.LessThan(12));
            // Three copies all bought in this shop: the card that stayed was acquired here, so there is no three gold at all.
            string[] three = null; var fresh = NormalShop(x => { Hold(x, "C140*"); three = new[] { PutOffer(x, "controller", "C10") }; }); before = fresh.State.gold; Do(fresh, CommandKind.Buy, c => c.offerId = three[0]);
            for (int i = 0; i < 2; i++) { string again = null; fresh = Edit(fresh, x => { again = PutOffer(x, "controller", "C10"); x.isDebug = false; }); Do(fresh, CommandKind.Buy, c => c.offerId = again); }
            Assert.That(fresh.State.controllers.Count, Is.EqualTo(2)); Assert.That(fresh.State.controllers[1].star, Is.EqualTo(2)); Assert.That(fresh.GetControllerSaleBonus(fresh.State.controllers[1].instanceId), Is.EqualTo(0));
            Do(fresh, CommandKind.Sell, c => c.itemInstanceId = fresh.State.controllers[1].instanceId); Assert.That(fresh.State.gold, Is.LessThanOrEqualTo(before));
        }

        // ---- C154: the free unlocks of a hand (7-d) ------------------------------------------------------------------

        [Test] public void V116_ChangeOfHeartGivesOneFreeUnlockAHandAndTwoAsADiamondNeverAddedUp()
        {
            // freeUnlocksPerHand 1 -> 2; the hand has the largest allowance among the sources (the reference's FU-02 to FU-06).
            var rows = new[] { new { cards = new[] { "C154" }, free = 1 }, new { cards = new[] { "C154*" }, free = 2 }, new { cards = new[] { "C154", "C154*" }, free = 2 }, new { cards = new[] { "C154", "C154" }, free = 1 }, new { cards = new[] { "C41", "C154*" }, free = 2 } };
            foreach (var row in rows)
            {
                var s = NormalShop(x => Hold(x, row.cards)); Start(s); Do(s, CommandKind.Roll); var dice = s.State.dice.Select(d => d.dieId).ToArray(); Lock(s, dice.Take(4).ToArray()); string label = string.Join("+", row.cards);
                for (int n = 0; n < row.free; n++)
                {
                    var quote = s.UnlockQuote(dice[n]); Assert.That(quote.available, Is.True, label); Assert.That(quote.sourceId, Is.EqualTo("C154"), label); Assert.That(quote.freeUnlocksPerHand, Is.EqualTo(row.free), label); Assert.That(quote.freeUnlocksLeft, Is.EqualTo(row.free - n), label);
                    // The source named is the leftmost one whose own allowance is not used up: the diamond for the second unlock.
                    var named = s.State.controllers.First(c => (c.star == 2 ? 2 : 1) > n && (c.definitionId == "C154" || c.definitionId == "C41")); if (row.cards[0] == "C41" && n == 1) named = s.State.controllers[1];
                    Assert.That(quote.sourceInstanceId, Is.EqualTo(named.instanceId), label + " unlock " + n);
                    var result = Do(s, CommandKind.UnlockDie, c => c.targetDieId = dice[n]); Assert.That(result.receipt.randomResults, Is.Empty, label); Assert.That(Effects(result, "DieUnlocked", "C154").Single().detail, Is.EqualTo(named.instanceId), label);
                    Assert.That(s.State.hand.unlockCardUsed, Is.True, label); Assert.That(s.State.hand.unlockCardExtraUses, Is.EqualTo(n), label); AssertReloads(s);
                }
                var spent = s.UnlockQuote(dice[row.free]); Assert.That(spent.available, Is.False, label); Assert.That(spent.freeAvailable, Is.False, label); Assert.That(spent.freeUnlocksLeft, Is.EqualTo(0), label); Assert.That(spent.error, Is.EqualTo(GameSession.UnlockNoSource), label);
                Assert.That(Try(s, CommandKind.UnlockDie, c => c.targetDieId = dice[row.free]).accepted, Is.False, label + ": never one more than the largest allowance");
                // The next hand starts with the allowance again.
                Do(s, CommandKind.Submit); if (s.State.hand != null) { Assert.That(s.State.hand.unlockCardUsed, Is.False, label); Assert.That(s.State.hand.unlockCardExtraUses, Is.EqualTo(0), label); }
            }
            // A save cannot claim more free unlocks than the cards give, nor a second one without the first.
            var one = NormalShop(x => Hold(x, "C154")); Start(one); Do(one, CommandKind.Roll); Lock(one, one.State.dice.Take(2).Select(d => d.dieId).ToArray()); Do(one, CommandKind.UnlockDie, c => c.targetDieId = one.State.dice[0].dieId);
            var forged = one.State; forged.hand.unlockCardExtraUses = 1; AssertRejected(forged, "免费撤回标记无效。");
            forged = one.State; forged.hand.unlockCardUsed = false; forged.hand.unlockCardExtraUses = 1; AssertRejected(forged, "免费撤回标记无效。");
            forged = one.State; forged.hand.unlockCardExtraUses = -1; AssertRejected(forged, "免费撤回标记无效。");
        }

        [Test] public void V116_ADisabledDiamondChangeOfHeartLeavesTheAllowanceOfTheOtherAndASceneCarriesTheCount()
        {
            // The reference's FU-07: the diamond is disabled for the hand, a one-star copy is not: one free unlock.
            var s = Selecting(new[] { 4, 4, 4, 4, 4 }, null, new[] { "C154", "C154" }); s = Edit(s, x => { x.controllers[0].star = 2; x.hand.disabledControllerIds = new[] { x.controllers[0].instanceId }; });
            Assert.That(s.UnlockQuote("D001").freeUnlocksPerHand, Is.EqualTo(1)); Assert.That(s.UnlockQuote("D001").sourceInstanceId, Is.EqualTo(s.State.controllers[1].instanceId));
            s = Edit(s, x => x.hand.disabledControllerIds = new[] { x.controllers[1].instanceId }); Assert.That(s.UnlockQuote("D001").freeUnlocksPerHand, Is.EqualTo(2));
            s = Edit(s, x => x.hand.disabledControllerIds = x.controllers.Select(c => c.instanceId).ToArray()); Assert.That(s.UnlockQuote("D001").freeUnlocksPerHand, Is.EqualTo(0)); Assert.That(s.UnlockQuote("D001").available, Is.False);
            // A debug scene keeps the count of the second unlock.
            s = Edit(s, x => x.hand.disabledControllerIds = new string[0]); Do(s, CommandKind.UnlockDie, c => c.targetDieId = "D001"); Do(s, CommandKind.UnlockDie, c => c.targetDieId = "D002");
            var scene = s.ExportDebugScene(); Assert.That(scene.unlockCardUsed, Is.True); Assert.That(scene.unlockCardExtraUses, Is.EqualTo(1));
            Assert.That(s.Execute(new SessionCommand { commandId = "scene", expectedActionSequence = s.State.actionSequence, kind = CommandKind.ApplyDebugScene, debugScene = scene }).accepted, Is.True);
            Assert.That(s.State.hand.unlockCardUsed, Is.True); Assert.That(s.State.hand.unlockCardExtraUses, Is.EqualTo(1)); Assert.That(s.UnlockQuote("D003").freeUnlocksLeft, Is.EqualTo(0));
        }

        // ---- C131: the uses of a scapegoat (DIAMOND_PARAMS C131, A10, 12-c) ------------------------------------------

        [Test] public void V116_ADiamondScapegoatLiftsFourBossModifiersAndDestroysItselfOnTheFourth()
        {
            // A normal run from the first shop through the first four bosses (stages 3, 6, 9, 12), the loot cashed out.
            var s = NormalShop(x => Hold(x, "C131*", "C46")); string goat = s.State.controllers[0].instanceId; int bosses = 0;
            while (bosses < 4)
            {
                Do(s, CommandKind.LeaveShop); bool boss = s.State.stage.stageKind == "boss"; var entry = s.EntryView(); string modifier = s.State.stage.modifierId;
                Assert.That(entry.scapegoat, Is.EqualTo(boss)); if (boss) Assert.That(entry.scapegoatUsesLeft, Is.EqualTo(3 - bosses));
                var started = Do(s, CommandKind.StartStage); var lifted = Effects(started, "ModifierNullified", "C131"); var kept = Effects(started, GameSession.ScapegoatKeptEffect, "C131");
                if (!boss) { Assert.That(lifted, Is.Empty); Assert.That(kept, Is.Empty); }
                else
                {
                    bosses++; Assert.That(lifted.Single().detail, Is.EqualTo(goat + ":" + modifier)); Assert.That(s.State.stage.modifierNullified, Is.True); Assert.That(s.CurrentModifierId, Is.Null);
                    Assert.That(s.State.stage.target, Is.EqualTo(cfg.StageNormalTarget(s.State.difficultyId, s.State.stage.stageIndex)), "the modifier is lifted before anything of it applies");
                    Assert.That(started.receipt.randomResults, Is.Empty, "a scapegoat draws nothing");
                    if (bosses < 4)
                    {
                        Assert.That(kept.Single().detail, Is.EqualTo(goat)); Assert.That(kept.Single().oldValue, Is.EqualTo(bosses)); Assert.That(kept.Single().newValue, Is.EqualTo(4 - bosses));
                        Assert.That(s.State.controllers[0].instanceId, Is.EqualTo(goat), "the diamond stays where it is"); Assert.That(s.State.controllers[0].state.scapegoatUses, Is.EqualTo(bosses));
                    }
                    else { Assert.That(kept, Is.Empty); Assert.That(s.State.controllers.Any(c => c.instanceId == goat), Is.False, "the fourth use destroys it"); }
                }
                AssertReloads(s); Clear(ref s); Do(s, CommandKind.Continue);
                if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.Single(o => o.groupId == "LOOT" && o.category == "gold").offerId);
            }
            Assert.That(s.State.stage.stageIndex, Is.EqualTo(11)); Assert.That(s.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C46" }));
        }

        [Test] public void V116_OnlyTheLeftmostScapegoatActsAndAOneStarOneStillDiesAtItsFirstUse()
        {
            Func<string[], Action<RunState>, GameSession> boss = (cards, edit) => { var s = NormalShop(x => { Hold(x, cards); PlanBoss(x, 0, "B11"); edit?.Invoke(x); }, 1); Do(s, CommandKind.LeaveShop); return s; };
            // One star: used once, destroyed, no "kept" effect - as before.
            var one = boss(new[] { "C131", "C46" }, null); Assert.That(one.EntryView().scapegoatUsesLeft, Is.EqualTo(0)); var started = Do(one, CommandKind.StartStage);
            Assert.That(Effects(started, "ModifierNullified", "C131").Length, Is.EqualTo(1)); Assert.That(Effects(started, GameSession.ScapegoatKeptEffect), Is.Empty); Assert.That(one.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C46" }));
            // A one-star scapegoat left of a diamond: the leftmost acts and dies; the diamond keeps its four uses.
            var left = boss(new[] { "C131", "C131*" }, null); Do(left, CommandKind.StartStage);
            Assert.That(left.State.controllers.Select(c => c.star + ":" + c.state.scapegoatUses), Is.EqualTo(new[] { "2:0" }));
            // The diamond left of a one-star copy: the diamond acts and stays; the one-star copy is untouched.
            var right = boss(new[] { "C131*", "C131" }, null); started = Do(right, CommandKind.StartStage);
            Assert.That(right.State.controllers.Select(c => c.star + ":" + c.state.scapegoatUses), Is.EqualTo(new[] { "2:1", "1:0" })); Assert.That(Effects(started, "ModifierNullified", "C131").Length, Is.EqualTo(1));
            // A diamond that has two uses behind it has one more after this one; with three behind it this is the last.
            var third = boss(new[] { "C131*", "C46" }, x => x.controllers[0].state.scapegoatUses = 2); Assert.That(third.EntryView().scapegoatUsesLeft, Is.EqualTo(1)); started = Do(third, CommandKind.StartStage);
            Assert.That(third.State.controllers[0].state.scapegoatUses, Is.EqualTo(3)); Assert.That(Effects(started, GameSession.ScapegoatKeptEffect).Single().newValue, Is.EqualTo(1)); AssertReloads(third);
            var last = boss(new[] { "C131*", "C46" }, x => x.controllers[0].state.scapegoatUses = 3); Assert.That(last.EntryView().scapegoatUsesLeft, Is.EqualTo(0)); Do(last, CommandKind.StartStage);
            Assert.That(last.State.controllers.Select(c => c.definitionId), Is.EqualTo(new[] { "C46" }));
            // A mimic is no scapegoat: the real card acts.
            var mimic = boss(new[] { "C41*", "C131*" }, null); Do(mimic, CommandKind.StartStage); Assert.That(mimic.State.controllers.Select(c => c.state.scapegoatUses), Is.EqualTo(new[] { 0, 1 }));
            // The count is part of the save and only legal on a scapegoat that still stands (12-c).
            var held = NormalShop(x => { Hold(x, "C131*", "C131", "C46"); x.controllers[0].state.scapegoatUses = 3; }); AssertReloads(held);
            var a = held.State; a.controllers[0].state.scapegoatUses = 4; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), a), Throws.Exception.With.Message.Contains("scapegoat"));
            var b = held.State; b.controllers[1].state.scapegoatUses = 1; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), b), Throws.Exception.With.Message.Contains("scapegoat"));
            var c2 = held.State; c2.controllers[2].state.scapegoatUses = 1; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), c2), Throws.Exception.With.Message.Contains("scapegoat"));
            var d = held.State; d.controllers[0].state.scapegoatUses = -1; Assert.That(() => new GameSession(cfg, new MemorySaveStore(), d), Throws.Exception.With.Message.Contains("scapegoat"));
            var hashA = held.State; var hashB = held.State; hashB.controllers[0].state.scapegoatUses = 2; Assert.That(GameSession.StateHash(hashA), Is.Not.EqualTo(GameSession.StateHash(hashB)));
            // Three one-star scapegoats merge into a diamond with all four uses.
            string offer = null; var merge = NormalShop(x => { Hold(x, "C131", "C131"); offer = PutOffer(x, "controller", "C131"); }); Do(merge, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(merge.State.controllers.Select(c => c.star + ":" + c.state.scapegoatUses), Is.EqualTo(new[] { "2:0" }));
        }
    }
}
