using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// Work package M3 of p1.1.6 (docs/specs/v116/briefs/M3_ENDLESS.md, acceptance M3-2): the main line does not change
    /// because endless mode exists. Three scripted normal runs on the release configuration - two of them through stage 24
    /// to the won state (the stage-24 settlement with cards whose effect "does not happen after the last stage" held, and
    /// the won state itself with the numbers the interface asks there), one of eleven stages with pressure challenges and
    /// boss loot - were recorded on the rules code of commit 4f23fdb5a (the W6 configuration, before any rule code of M3
    /// changed) by running this test there, and their digests are pinned here. The recording is done the way M2 did it
    /// (V116StartingSetSessionTests): every command, its whole receipt, the whole state it leaves and the numbers the
    /// interface asks for in that state, with the fields M3 adds left out.
    /// </summary>
    public sealed class V116EndlessMainLineTests : SessionTestSupport
    {
        /// <summary>Fields M3 adds (to the run state, and DebugEndlessStage's number to a command). The recording leaves them
        /// out wherever they stand so that the text stays comparable across M3; no older field has any of these names.</summary>
        public static readonly HashSet<string> AddedByM3 = new HashSet<string>(StringComparer.Ordinal) { "endless", "endlessStage", "endlessGroups", "endlessEntryLoot", "endlessStoppedAt" };

        /// <summary>Every public field of a value, in name order, the way <see cref="GameSession.StateHash"/> reads a state:
        /// the receipt chain of a state and the receipt's own state hash (which covers the fields M3 adds) are left out.
        /// v1.1.7 (T-106): the version, the save structure and an absent trait are read as p1.1.6 recorded them
        /// (<see cref="P116Recordings"/>); nothing else.</summary>
        public static void Dump(StringBuilder o, object value)
        {
            if (value == null) { o.Append("null;"); return; }
            if (value is string text) { o.Append(text.Length).Append(':').Append(text).Append(';'); return; }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is decimal) { o.Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append(';'); return; }
            if (value is IEnumerable list) { o.Append('['); foreach (var item in list) Dump(o, item); o.Append(']'); return; }
            o.Append('{');
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                if (AddedByM3.Contains(field.Name)) continue;
                if (type == typeof(RunState) && field.Name == "processedReceipts") continue;
                if (type == typeof(CommandReceipt) && field.Name == "stateHash") continue;
                // A missing string or list reads as an empty one, so a value the engine's JSON reader fills differently
                // from the .NET host's cannot make the text differ between the two.
                object fieldValue = P116Recordings.AsRecorded(field, field.GetValue(value)); if (P116Recordings.Added(field, fieldValue)) continue;
                if (fieldValue == null && field.FieldType == typeof(string)) fieldValue = "";
                else if (fieldValue == null && field.FieldType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(field.FieldType)) fieldValue = Array.Empty<object>();
                o.Append(field.Name).Append('='); Dump(o, fieldValue);
            }
            o.Append('}');
        }
        public static string Sha(string text) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant(); }

        private CommandResult Try(GameSession s, CommandKind kind, Action<SessionCommand> configure = null) { var c = Command(s, kind); configure?.Invoke(c); return s.Execute(c); }
        /// <summary>A command, its whole receipt, the whole state it leaves and the numbers the interface asks for in that state.</summary>
        private void Record(StringBuilder log, string label, CommandResult r, GameSession s)
        {
            log.Append(label).Append('|').Append(r.accepted ? "ok" : "no:" + r.error).Append('\n');
            if (r.accepted && r.receipt != null) { log.Append(" receipt "); Dump(log, r.receipt); log.Append('\n'); }
            Snapshot(log, s);
        }
        /// <summary>The state and what the interface reads from it: budgets, slots, study hands, the cycle panel (every field
        /// the panel had before M3), the stage entry view, the shop cycle and every unsold offer with its price and error.</summary>
        private static void Snapshot(StringBuilder log, GameSession s)
        {
            var st = s.State; log.Append(" state "); Dump(log, st); log.Append('\n');
            if (st == null) return;
            log.Append(" ask ").Append(s.InitialRolls).Append('|').Append(s.InitialSubmissions).Append('|').Append(s.EffectiveCapacity).Append('|').Append(s.OrdinaryControllerSlotsUsed)
                .Append('|').Append(s.CanEndStage).Append('|').Append(string.Join(",", s.LegalStudyHands())).Append('|').Append(s.ShopCycleIn(st)).Append('\n');
            foreach (var v in s.CycleView())
                log.Append(" cycle ").Append(v.stageIndex).Append('|').Append(v.stageKind).Append('|').Append(v.normalTarget).Append('|').Append(v.riskTarget).Append('|').Append(v.bossTarget)
                    .Append('|').Append(v.normalReward).Append('|').Append(v.riskReward).Append('|').Append(v.modifierId).Append('|').Append(v.lootKind).Append('|').Append(v.cleared)
                    .Append('|').Append(v.current).Append('|').Append(v.risk).Append('|').Append(v.modifierNullified).Append('\n');
            var entry = s.EntryView();
            if (entry != null) log.Append(" entry ").Append(entry.scapegoat).Append('|').Append(entry.scapegoatUsesLeft).Append('|').Append(entry.modifierId).Append('|').Append(entry.target).Append('|').Append(string.Join(",", entry.disabledControllerIds)).Append('\n');
            if (st.phase == "Shop" && st.shop != null)
                foreach (var o in st.shop.offers.Where(o => !o.sold)) log.Append(" offer ").Append(o.offerId).Append('|').Append(s.GetOfferPrice(o)).Append('|').Append(s.PurchaseError(o.offerId) ?? "-").Append('\n');
        }
        private CommandResult Step(GameSession s, StringBuilder log, string label, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var result = Try(s, kind, configure); Record(log, label, result, s); return result;
        }
        private GameSession Normal(GameSession s, Action<RunState> edit) => EditNormal(s, edit);

        private void TryBuy(GameSession s, StringBuilder log, ShopOffer offer)
        {
            string die = null; string[] faces = Array.Empty<string>();
            var permanent = s.State.dice.Where(d => d.lifetime == "permanent").OrderBy(d => d.createdSerial).ToArray();
            if (offer.category == "die_upgrade")
            {
                int max = cfg.diceUpgrades.First(u => u.id == offer.contentId).maxSelectableFaces;
                foreach (var d in permanent)
                {
                    if (max <= 0) { if (s.IsUpgradeTargetLegal(offer.contentId, d.dieId, null)) { die = d.dieId; break; } continue; }
                    var face = d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).FirstOrDefault(f => s.IsUpgradeTargetLegal(offer.contentId, d.dieId, f.faceId));
                    if (face != null) { die = d.dieId; faces = new[] { face.faceId }; break; }
                }
            }
            else if (offer.category == "service" && offer.contentId == "O04" && permanent.Length > 0) die = permanent[permanent.Length - 1].dieId;
            Step(s, log, "Buy " + offer.offerId + " " + offer.category + ":" + offer.contentId, CommandKind.Buy, c => { c.offerId = offer.offerId; c.targetDieId = die; c.targetFaceIds = faces; });
        }
        /// <summary>One stage by a fixed script (M2's, with the guard below): the pressure challenge on a pressure stage of an even cycle, up to two hands
        /// (roll, lock all dice but two up to the bar, roll until none is left, submit), the target reached by an edit when
        /// the hands fall short (the script is about the run's flow, not about scoring), the settlement.</summary>
        private GameSession PlayStage(GameSession s, StringBuilder log)
        {
            if (s.State.phase == "StagePreview")
            {
                if (cfg.stages[s.State.stage.stageIndex].riskEnabled && s.State.stage.stageIndex / 3 % 2 == 0) Step(s, log, "Risk", CommandKind.ChooseChallenge, c => c.risk = true);
                Step(s, log, "StartStage", CommandKind.StartStage);
            }
            // (A hand is only played while it is not the stage's last submission, so a boss that takes submissions away
            // never ends the run here.)
            for (int hand = 0; hand < 2 && s.State.phase == "HandReady" && !s.State.stage.qualified && s.State.stage.remainingSubmissions > 1; hand++)
            {
                if (!Step(s, log, "Roll", CommandKind.Roll).accepted) break;
                var ids = s.State.hand.currentResults.Select(r => r.dieId).ToArray(); int locks = Math.Min(s.State.stage.capacity, Math.Max(1, ids.Length - 2));
                foreach (string id in ids.Take(locks)) Assert.That(s.TogglePending(id), Is.True);
                Step(s, log, "Lock", CommandKind.ConfirmLocks);
                for (int guard = 0; guard < 12 && s.State.hand.rollsRemaining > 0; guard++) if (!Step(s, log, "Roll", CommandKind.Roll).accepted) break;
                Step(s, log, "Submit", CommandKind.Submit);
            }
            if ((s.State.phase == "HandReady" || s.State.phase == "Selecting") && !s.State.stage.qualified)
                s = Normal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; });
            if (s.State.phase == "HandReady" || s.State.phase == "Selecting") Step(s, log, "EndStage", CommandKind.EndStage);
            if (s.State.phase == "StageSettlement") Step(s, log, "Continue", CommandKind.Continue);
            return s;
        }
        /// <summary>One shop by a fixed script: the boss loot, the gifts, a self-study, the sale of the last card when more
        /// than three are held and of the first item, a refresh, every shelf offer once in shelf order, then the next stage.</summary>
        private void PlayShop(GameSession s, StringBuilder log)
        {
            foreach (var offer in s.State.shop.offers.Where(o => o.groupId == "LOOT").ToArray()) { if (!s.IsLootPending) break; TryBuy(s, log, offer); }
            foreach (var offer in s.State.shop.offers.Where(o => !string.IsNullOrEmpty(o.groupId) && o.groupId != "LOOT").ToArray()) TryBuy(s, log, offer);
            var study = s.LegalStudyHands().FirstOrDefault();
            if (study != null) Step(s, log, "Study " + study, CommandKind.Study, c => c.handId = study);
            if (s.State.controllers.Count > 3) { var last = s.State.controllers.Last(); Step(s, log, "Sell " + last.definitionId, CommandKind.Sell, c => c.itemInstanceId = last.instanceId); }
            var item = s.State.inventory.FirstOrDefault();
            if (item != null) Step(s, log, "Sell " + item.contentId, CommandKind.Sell, c => c.itemInstanceId = item.instanceId);
            Step(s, log, "Refresh", CommandKind.RefreshControllers);
            foreach (var offer in s.State.shop.offers.Where(o => string.IsNullOrEmpty(o.groupId) && !o.sold).ToArray()) TryBuy(s, log, offer);
            Step(s, log, "LeaveShop", CommandKind.LeaveShop);
        }
        /// <summary>
        /// A normal run from NewRun: optionally the first three cards replaced by <paramref name="held"/> (an edit of the
        /// normal run; the shop script only ever sells the last card, so they stay to the end), the first stage, 200 gold
        /// given once, then up to `stages` more shops and stages by the two scripts. A run that reaches the won state also
        /// records what every other command says there (each is refused).
        /// </summary>
        public string RecordedRun(uint seed, string difficulty, int stages, string[] held = null)
        {
            var log = new StringBuilder(); var s = new GameSession(cfg, new MemorySaveStore());
            Step(s, log, "NewRun", CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = difficulty; });
            Assert.That(s.State, Is.Not.Null, "NewRun");
            if (held != null) { s = Normal(s, x => Equip(x, held)); Snapshot(log, s); }
            s = PlayStage(s, log);
            s = Normal(s, x => x.gold = 200);
            Snapshot(log, s);
            for (int i = 0; i < stages && s.State.phase == "Shop"; i++)
            {
                PlayShop(s, log);
                Assert.That(s.State.phase, Is.EqualTo("StagePreview"), "stage " + i);
                s = PlayStage(s, log);
            }
            Assert.That(s.State.isDebug, Is.False);
            if (s.State.phase == "RunWon")
                foreach (var kind in new[] { CommandKind.StartStage, CommandKind.Continue, CommandKind.LeaveShop, CommandKind.Roll, CommandKind.RefreshControllers })
                    Step(s, log, "Won " + kind, kind);
            return P116Recordings.AsBefore(log.ToString()); // v1.2 (T-202)
        }

        /// <summary>Seed 41 at D1 and seed 43 at D5 through stage 24 (the first holding C112, C114 and C116 from the start), seed
        /// 42 at D3 for eleven stages. Pinned digests: recorded on 4f23fdb5a before any rule code of M3 changed.</summary>
        public static readonly (uint seed, string difficulty, int stages, string[] held, string name, string digest)[] Recordings =
        {
            (41u, "D1", 23, new[] { "C112", "C114", "C116" }, "d1-won", "f76d1492d65908a95762207f4f2c2aebf1fffc7bc9e9ff5e6e5db3cb84744323"),
            (42u, "D3", 10, null, "d3-eleven", "cdaa276a2ba0d2d99301a400379d61db7b07f10ff4920327595baac35a51f1e5"),
            (43u, "D5", 23, null, "d5-won", "6e0aab76456202bb88746e26c3ff7d49af150f92128cd778a9fba5bcd0a72a64"),
        };

        /// <summary>
        /// Acceptance M3-2 (RULES_DELTA 10.1-a, 10.1-c): the main line plays exactly as before M3, up to and including the won
        /// state after stage 24: the same receipts, states (every ticket of the four streams included), cycle panels, stage
        /// entries, prices and refusals as on the rules code before M3. Both full runs end won at stage 24 without a further
        /// draw; the stage-24 settlement grants, enchants and adds nothing although C112, C114 and C116 are held (they acted
        /// at earlier settlements); the eleven-stage run takes pressure challenges and boss loot.
        /// </summary>
        [Test] public void V116_TheMainLinePlaysAsBeforeEndlessModeUpToTheWonState()
        {
            // v1.2 (T-203): the command ids go on from run to run, and the d1 run has fewer commands now. Each run starts at the
            // number it had when it was recorded, so the logs differ only where a changed card acts.
            var first = new Dictionary<string, int> { ["d1-won"] = 1, ["d3-eleven"] = 894, ["d5-won"] = 1266 };
            var logs = Recordings.Select(r => { commandCounter = first[r.name] - 1; return new { r.name, r.digest, log = RecordedRun(r.seed, r.difficulty, r.stages, r.held) }; }).ToArray();
            foreach (var run in logs) if (Sha(run.log) != run.digest) File.WriteAllText(Path.Combine(Path.GetTempPath(), "v116-m3-recorded-" + run.name + ".txt"), run.log);
            // v1.2 (T-203): the d1 run holds a C137, whose star p1.2.0 draws otherwise (3.4). Up to that draw it is the old run.
            Assert.That(P116Recordings.Before(logs[0].log, 809), Is.EqualTo("9905c0172b2b664cbd8e0cd496d23b73172df3e87fbc00aec3729a217ff1af5f"), "the d1-won run before the first star");
            // The d3 run holds a C50 that is full in the last hands: +10 on the last die, which scores twice there (3.1). The d5 run holds a C76, which adds to the middle die (3.1).
            Assert.That(P116Recordings.Before(logs[1].log, 4633), Is.EqualTo("741bc0acb6e4c0373c88fc80ace15a8c889a1660783e8016d559507a36e1256d"), "the d3 run before the first hand with C50");
            Assert.That(P116Recordings.Before(logs[2].log, 422), Is.EqualTo("a62ffc37cb535e5f717548c1e730c8500e89412b39c8d92771af9b75d9e1ab6c"), "the d5 run before the first hand with C76");
            string all = string.Join("\n", logs.Select(r => r.log));
            foreach (string needle in new[] { "Buy ", "Study ", "Sell ", "Refresh|ok", "LeaveShop|ok", "Risk|ok", "Submit|ok", "Continue|ok", "Buy OFFER_", "ControllerGranted", "ControllerEnchanted", "groupId=4:LOOT;" })
                Assert.That(all.Contains(needle), Is.True, "the recorded runs never show " + needle);
            foreach (var run in logs.Where(r => r.name.EndsWith("-won", StringComparison.Ordinal)))
            {
                var lines = run.log.Split('\n');
                int won = Array.FindLastIndex(lines, l => l.StartsWith("Continue|ok", StringComparison.Ordinal));
                Assert.That(won, Is.GreaterThan(0), run.name);
                Assert.That(lines[won + 1].Contains("message=8:Continue;") && lines[won + 1].Contains("phase=6:RunWon;"), Is.True, run.name + ": the last Continue ends the run won");
                Assert.That(lines.Skip(won + 1).Where(l => l.StartsWith("Won ", StringComparison.Ordinal)).All(l => l.Contains("|no:")), Is.True, run.name + ": every other command is refused once won");
            }
            {
                // The d1 run holds C112, C114 and C116: they granted, enchanted and added dice at earlier settlements, and the
                // stage-24 settlement (the receipt of the last EndStage or Submit) shows none of it.
                var lines = logs[0].log.Split('\n');
                int last = Array.FindLastIndex(lines, l => l.StartsWith("EndStage|ok", StringComparison.Ordinal) || l.StartsWith("Submit|ok", StringComparison.Ordinal));
                string receipt = lines[last + 1];
                Assert.That(receipt.Contains("stageId=8:STAGE_24;"), Is.True, "the last settlement is stage 24's");
                foreach (string none in new[] { "kind=17:ControllerGranted;", "kind=19:ControllerEnchanted;", "sourceId=4:C116;" }) Assert.That(receipt.Contains(none), Is.False, "stage 24 settles without " + none);
                foreach (string some in new[] { "kind=17:ControllerGranted;", "kind=19:ControllerEnchanted;" }) Assert.That(logs[0].log.Contains(some), Is.True, "an earlier settlement shows " + some);
            }
            foreach (var run in logs)
                Assert.That(Sha(run.log), Is.EqualTo(run.digest), "the " + run.name + " run differs from the recording; its text is in " + Path.Combine(Path.GetTempPath(), "v116-m3-recorded-" + run.name + ".txt"));
        }
    }
}
