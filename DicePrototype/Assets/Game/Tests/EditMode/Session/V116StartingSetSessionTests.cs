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
    /// Work package M2 of p1.1.6 (docs/specs/v116/RULES_DELTA.md 9, briefs/M2_STARTING_SETS.md): the starting sets in the
    /// session. The first test is the proof that the standard set starts and plays exactly as before the starting sets
    /// existed (acceptance M2-2, done the way M1B-2 did it): scripted normal runs and the practice run were recorded on the
    /// rules code of commit a2f8b1ef6, before any rule code of M2 changed, and their digests are pinned here.
    /// </summary>
    public sealed class V116StartingSetSessionTests : SessionTestSupport
    {
        // ---- the standard set is unchanged: the recorded runs ----------------------------------------------------------

        /// <summary>Fields M2 adds. The recording leaves them out so that the text stays comparable across M2.</summary>
        private static readonly HashSet<string> AddedByM2 = new HashSet<string>(StringComparer.Ordinal) { "startingSetId" };

        /// <summary>Every public field of a value, in name order, the way <see cref="GameSession.StateHash"/> reads a state:
        /// the receipt chain of a state and the receipt's own state hash (which covers the fields M2 adds) are left out.</summary>
        private static void Dump(StringBuilder o, object value)
        {
            if (value == null) { o.Append("null;"); return; }
            if (value is string text) { o.Append(text.Length).Append(':').Append(text).Append(';'); return; }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is decimal) { o.Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append(';'); return; }
            if (value is IEnumerable list) { o.Append('['); foreach (var item in list) Dump(o, item); o.Append(']'); return; }
            o.Append('{');
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                if (AddedByM2.Contains(field.Name)) continue;
                if (type == typeof(RunState) && field.Name == "processedReceipts") continue;
                if (type == typeof(CommandReceipt) && field.Name == "stateHash") continue;
                // A missing string or list reads as an empty one, so a value the engine's JSON reader fills differently
                // from the .NET host's cannot make the text differ between the two.
                object fieldValue = field.GetValue(value);
                if (fieldValue == null && field.FieldType == typeof(string)) fieldValue = "";
                else if (fieldValue == null && field.FieldType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(field.FieldType)) fieldValue = Array.Empty<object>();
                o.Append(field.Name).Append('='); Dump(o, fieldValue);
            }
            o.Append('}');
        }
        private static string Sha(string text) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant(); }

        private CommandResult Try(GameSession s, CommandKind kind, Action<SessionCommand> configure = null) { var c = Command(s, kind); configure?.Invoke(c); return s.Execute(c); }
        /// <summary>A command, its whole receipt, the whole state it leaves and the numbers the interface asks for in that state.</summary>
        private void Record(StringBuilder log, string label, CommandResult r, GameSession s)
        {
            log.Append(label).Append('|').Append(r.accepted ? "ok" : "no:" + r.error).Append('\n');
            if (r.accepted && r.receipt != null) { log.Append(" receipt "); Dump(log, r.receipt); log.Append('\n'); }
            Snapshot(log, s);
        }
        private static void Snapshot(StringBuilder log, GameSession s)
        {
            var st = s.State; log.Append(" state "); Dump(log, st); log.Append('\n');
            if (st == null) return;
            log.Append(" ask ").Append(s.InitialRolls).Append('|').Append(s.InitialSubmissions).Append('|').Append(s.EffectiveCapacity).Append('|').Append(s.OrdinaryControllerSlotsUsed)
                .Append('|').Append(s.CanEndStage).Append('|').Append(string.Join(",", s.LegalStudyHands())).Append('\n');
            if (st.phase == "Shop" && st.shop != null)
                foreach (var o in st.shop.offers.Where(o => !o.sold)) log.Append(" offer ").Append(o.offerId).Append('|').Append(s.GetOfferPrice(o)).Append('|').Append(s.PurchaseError(o.offerId) ?? "-").Append('\n');
        }
        private CommandResult Step(GameSession s, StringBuilder log, string label, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var result = Try(s, kind, configure); Record(log, label, result, s); return result;
        }
        private GameSession Normal(GameSession s, Action<RunState> edit) => Edit(s, x => { edit(x); x.isDebug = false; });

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
        /// <summary>One stage by a fixed script: the pressure challenge on a pressure stage of an even cycle, up to two hands
        /// (roll, lock all dice but two up to the bar, roll until none is left, submit), the target reached by an edit when
        /// the hands fall short (the script is about the run's flow, not about scoring), the settlement.</summary>
        private GameSession PlayStage(GameSession s, StringBuilder log)
        {
            if (s.State.phase == "StagePreview")
            {
                if (cfg.stages[s.State.stage.stageIndex].riskEnabled && s.State.stage.stageIndex / 3 % 2 == 0) Step(s, log, "Risk", CommandKind.ChooseChallenge, c => c.risk = true);
                Step(s, log, "StartStage", CommandKind.StartStage);
            }
            for (int hand = 0; hand < 2 && s.State.phase == "HandReady" && !s.State.stage.qualified; hand++)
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
        /// <summary>A normal run from NewRun (seed, difficulty and whatever <paramref name="newRun"/> adds to the command):
        /// the first stage, 200 gold given once, then up to `stages` more shops and stages by the two scripts.</summary>
        private string RecordedRun(uint seed, string difficulty, int stages, Action<SessionCommand> newRun = null)
        {
            var log = new StringBuilder(); var s = new GameSession(cfg, new MemorySaveStore());
            Step(s, log, "NewRun", CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = difficulty; newRun?.Invoke(c); });
            Assert.That(s.State, Is.Not.Null, "NewRun");
            log.Append(" cycles ").Append(string.Join(",", s.CycleView().Select(v => v.stageIndex + ":" + v.modifierId + ":" + v.lootKind + ":" + v.bossTarget))).Append('\n');
            s = PlayStage(s, log);
            s = Normal(s, x => x.gold = 200);
            Snapshot(log, s);
            for (int i = 0; i < stages && s.State.phase == "Shop"; i++)
            {
                PlayShop(s, log);
                Assert.That(s.State.phase, Is.EqualTo("StagePreview"), "stage " + i);
                var entry = s.EntryView(); log.Append(" entry ").Append(entry == null ? "-" : entry.scapegoat + "|" + entry.modifierId + "|" + entry.target).Append('\n');
                s = PlayStage(s, log);
            }
            Assert.That(s.State.isDebug, Is.False);
            return log.ToString();
        }
        /// <summary>The practice run as GameApp.BeginTutorial starts it (its own copy of the configuration with the first three
        /// targets lowered, NewRun "tutorial-new" with seed 41 and no further option, the dice then fixed to 4 4 2 3 6), and its
        /// first stage played by the script.</summary>
        private string RecordedPractice(Action<SessionCommand> newRun = null)
        {
            var practiceConfig = FreshConfig(); var curve = practiceConfig.difficulties[0].normalTargets; curve[0] = "50"; curve[1] = "140"; curve[2] = "380";
            var log = new StringBuilder(); var memory = new MemorySaveStore(); var practice = new GameSession(practiceConfig, memory);
            var command = new SessionCommand { kind = CommandKind.NewRun, commandId = "tutorial-new", seed = 41 }; newRun?.Invoke(command);
            Record(log, "NewRun", practice.Execute(command), practice);
            var state = practice.State; state.isDebug = true; state.debugWorkspace = true;
            int[] values = { 4, 4, 2, 3, 6 };
            for (int i = 0; i < state.dice.Count; i++) foreach (var face in state.dice[i].faces) { face.permanentPip = values[i]; face.baseColor = i < 2 ? "red" : "blue"; }
            var s = new GameSession(practiceConfig, memory, state); Snapshot(log, s);
            var saved = cfg; cfg = practiceConfig;
            try { PlayStage(s, log); } finally { cfg = saved; }
            return log.ToString();
        }
        private static GameConfig FreshConfig()
        {
#if UNITY_5_3_OR_NEWER
            string path = Path.Combine(UnityEngine.Application.dataPath, "Game/Data/P0Config.json");
#else
            string path = Path.Combine(Directory.GetCurrentDirectory(), "DicePrototype/Assets/Game/Data/P0Config.json");
#endif
            string json = GameConfig.PrepareJsonForUnity(File.ReadAllText(path));
#if UNITY_5_3_OR_NEWER
            var config = UnityEngine.JsonUtility.FromJson<GameConfig>(json);
#else
            var config = System.Text.Json.JsonSerializer.Deserialize<GameConfig>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
            config.Validate(); return config;
        }

        /// <summary>
        /// RULES_DELTA 9.1-a, 9.2 and acceptance M2-2: the standard set starts exactly as runs started before M2. Two scripted
        /// normal runs (seed 31 at D1, seed 32 at D5, NewRun as old callers send it) and the practice run leave the receipts,
        /// whole states and interface numbers they left on the rules code of commit a2f8b1ef6 (recorded by running this test
        /// there, before any rule code of M2 changed): the same dice, cards, levels, slots, budgets, every ticket of the four
        /// streams, every effect and price.
        /// </summary>
        [Test] public void V116_TheStandardSetStartsAndPlaysExactlyAsBeforeStartingSets()
        {
            var runs = new[]
            {
                new { name = "d1", log = RecordedRun(31, "D1", 9), digest = "70eb5a08f616771f2bdfb45e7b074daf07df7c1abdd00ae61349b479afdd44ef" },
                new { name = "d5", log = RecordedRun(32, "D5", 9), digest = "bf863446217bf296654daa988004625d627f287a6020288097a3a70ace7a77ae" },
                new { name = "practice", log = RecordedPractice(), digest = "ca5cdcf2222615d3ee95ad5ab044c2e7077c09aa2c62650a3c90ed269d146336" },
            };
            foreach (var run in runs) if (Sha(run.log) != run.digest) File.WriteAllText(Path.Combine(Path.GetTempPath(), "v116-m2-recorded-" + run.name + ".txt"), run.log);
            string all = string.Join("\n", runs.Select(r => r.log));
            foreach (string needle in new[] { "Buy ", "Study ", "Sell ", "Refresh|ok", "LeaveShop|ok", "Risk|ok", "Submit|ok", "Continue|ok", "service:O08" })
                Assert.That(all.Contains(needle), Is.True, "the recorded runs never show " + needle);
            foreach (var run in runs)
                Assert.That(Sha(run.log), Is.EqualTo(run.digest), "the " + run.name + " run differs from the recording; its text is in " + Path.Combine(Path.GetTempPath(), "v116-m2-recorded-" + run.name + ".txt"));
        }
    }
}
