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

        /// <summary>Fields M2 adds. The recording leaves them out so that the text stays comparable across M2. v1.1.6 M3: the
        /// fields M3 adds (V116EndlessMainLineTests.AddedByM3: the run's endless state, DebugEndlessStage's number on a
        /// command) are left out the same way, so the recordings stay comparable across M3 too.</summary>
        private static readonly HashSet<string> AddedByM2 = new HashSet<string>(V116EndlessMainLineTests.AddedByM3.Concat(new[] { "startingSetId" }), StringComparer.Ordinal);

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
                object fieldValue = P116Recordings.AsRecorded(field, field.GetValue(value)); if (P116Recordings.Added(field, fieldValue)) continue; // T-106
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
        /// <summary>v1.2 (T-203): the command ids go on from run to run, and the d1 run has another number of commands now. A run
        /// that starts at the number it had when it was recorded leaves its old digest.</summary>
        private string From(int firstCommand, Func<string> run) { commandCounter = firstCommand - 1; return run(); }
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
            return P116Recordings.AsBefore(log.ToString()); // v1.2 (T-202)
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
            return P116Recordings.AsBefore(log.ToString()); // v1.2 (T-202)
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
        /// W6 (2026-12-14, TEST_CHANGES W6-05): the calibrated main-line curve changed the targets of the two normal runs, so
        /// their digests were recorded again on commit 4f23fdb5a with the code unchanged (the practice run keeps its digest).
        /// With the configuration of 2f9152a07 the same code still gives the digests recorded on a2f8b1ef6 (70eb5a08...,
        /// bf863446...; checked that day).
        /// </summary>
        [Test] public void V116_TheStandardSetStartsAndPlaysExactlyAsBeforeStartingSets()
        {
            var runs = new[]
            {
                new { name = "d1", log = RecordedRun(31, "D1", 9), digest = "0dcb70d2d67d76ab40d9d0d6bf86a9c7b332a4763f2ec2d825494daf41dabe79" },
                new { name = "d5", log = From(304, () => RecordedRun(32, "D5", 9)), digest = "011d49b90d88ea0767a45243efa59ae59edb17187fdb32594271cb231a7766fb" },
                new { name = "practice", log = From(639, () => RecordedPractice()), digest = "ca5cdcf2222615d3ee95ad5ab044c2e7077c09aa2c62650a3c90ed269d146336" },
            };
            foreach (var run in runs) if (Sha(run.log) != run.digest) File.WriteAllText(Path.Combine(Path.GetTempPath(), "v116-m2-recorded-" + run.name + ".txt"), run.log);
            // v1.2 (T-203): the d1 run holds a C27, which adds to two dice now (3.1). Up to that hand it is the old run.
            Assert.That(P116Recordings.Before(runs[0].log, 306), Is.EqualTo("cacebf13b09b3bdeda36a87cf77632a0744c54fb0703edf66a00ce3599eaa3b4"), "the d1 run before the first hand with C27");
            // The d5 run holds a C76, which adds to the middle die now (3.1).
            Assert.That(P116Recordings.Before(runs[1].log, 649), Is.EqualTo("85d1486954cf4c7f8e09e59d03f6d0b3cf886130a4073310c73f083748fd533a"), "the d5 run before the first hand with C76");
            string all = string.Join("\n", runs.Select(r => r.log));
            foreach (string needle in new[] { "Buy ", "Study ", "Sell ", "Refresh|ok", "LeaveShop|ok", "Risk|ok", "Submit|ok", "Continue|ok", "service:O08" })
                Assert.That(all.Contains(needle), Is.True, "the recorded runs never show " + needle);
            foreach (var run in runs)
                Assert.That(Sha(run.log), Is.EqualTo(run.digest), "the " + run.name + " run differs from the recording; its text is in " + Path.Combine(Path.GetTempPath(), "v116-m2-recorded-" + run.name + ".txt"));
        }

        /// <summary>RULES_DELTA 9.1-a: naming the standard set is the same as naming none. The same three recordings, with
        /// "std" in NewRun (the practice run too), give the same digests; the state of each says "std".</summary>
        [Test] public void V116_NamingTheStandardSetStartsTheSameRunsAsNamingNone()
        {
            Action<SessionCommand> std = c => c.startingSetId = GameConfig.StandardSetId;
            Assert.That(Sha(RecordedRun(31, "D1", 9, std)), Is.EqualTo("0dcb70d2d67d76ab40d9d0d6bf86a9c7b332a4763f2ec2d825494daf41dabe79"));   // W6-05, T-203
            Assert.That(Sha(From(304, () => RecordedRun(32, "D5", 9, std))), Is.EqualTo("011d49b90d88ea0767a45243efa59ae59edb17187fdb32594271cb231a7766fb"));   // W6-05, T-203
            Assert.That(Sha(From(639, () => RecordedPractice(std))), Is.EqualTo("ca5cdcf2222615d3ee95ad5ab044c2e7077c09aa2c62650a3c90ed269d146336"));
            Assert.That(New().State.startingSetId, Is.EqualTo("std"), "a NewRun without a set is a standard run");
            Assert.That(NewSet("std").State.startingSetId, Is.EqualTo("std"));
        }

        // ---- RULES_DELTA 9.1, 9.2 (S01): the start of every set -----------------------------------------------------------
        // v1.1.7 (T-104; docs/specs/v117/RULES_DELTA.md 4): the release has seven sets; none gives a card, a colour level or a
        // roll, and `blue` and `crowd` are gone. The S01 test below reads the new table. The tests of what a set may bring keep
        // every assertion and run on the sets p1.1.6 had, written over sets of the release (P116Recordings.PutSet).

        /// <summary>A set of p1.1.6 in this test's configuration; gives the id it stands under.</summary>
        private string Old(string set) => P116Recordings.PutSet(cfg, set);
        private GameSession NewSet(string set, uint seed = 1, string difficulty = null)
        {
            var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = seed; c.startingSetId = set; c.difficultyId = difficulty; }); return s;
        }
        private static readonly int[] Std = { 1, 2, 3, 4, 5, 6 };
        private static (int[] pips, string[] colors) Die(int[] pips, params int[] red) => (pips, pips.Select(p => red.Contains(p) ? "red" : "blue").ToArray());
        /// <summary>The dice of each set as RULES_DELTA v117 4 writes them (F01..F06 or E01..E08 in order), independent of the configuration.</summary>
        private static (int[] pips, string[] colors)[] RuleTextDice(string set)
        {
            switch (set)
            {
                case "std": return Enumerable.Repeat(Die(Std, 1, 4), 5).ToArray();
                case "red": return Enumerable.Repeat(Die(Std, 1, 2, 4), 5).ToArray();
                case "elite": return Enumerable.Repeat(Die(Std, 1, 4), 3).ToArray();
                case "ladder": return new[] { Die(new[] { 1, 1, 1, 6, 6, 6 }, 1, 4), Die(new[] { 2, 2, 2, 3, 3, 3 }, 1, 4), Die(new[] { 2, 2, 2, 3, 3, 3 }, 1, 4), Die(new[] { 4, 4, 4, 5, 5, 5 }, 1, 4), Die(new[] { 4, 4, 4, 5, 5, 5 }, 1, 4) }; // v1.2 (RULES_DELTA v12 4; T-210)
                case "pairs": case "gold": return Enumerable.Repeat(Die(Std, 1, 4), 5).ToArray();
                case "oct": return Enumerable.Repeat(Die(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, 1, 4, 7), 5).ToArray();
                default: throw new ArgumentException(set);
            }
        }

        /// <summary>
        /// S01 (RULES_DELTA 9.1-b, 9.1-c, 9.1-e, 9.2): every set starts with the dice of the rules text and of the configuration,
        /// face by face (pip and colour on F01..F06, weight 1, no texture, no gold, no glass, numbered D001 on in the set's
        /// order), the cards it gives (one star, no enchantment, no growth or catch-up, through the one entry that gives a card),
        /// its colour levels, rolls per hand, card slots and slot cap; the submission bar stays 5; nothing else of the start
        /// differs from the standard set (gold, items, hand levels, the cycle plan of the same seed).
        /// v1.1.7 (RULES_DELTA v117 4, T-104): the seven sets: no cards, no levels, three rolls everywhere, the slots of the table,
        /// the gold 6 of the golden set at weight 1 (4-c), E01..E08 for the eight-sided set, and the trait of each set.
        /// </summary>
        [Test] public void V116_S01_EverySetStartsWithItsDiceCardsLevelsRollsAndSlots()
        {
            Assert.That(cfg.startingSets.Select(x => x.id), Is.EqualTo(GameConfig.StartingSetIds));
            var std = NewSet("std", 7).State;
            foreach (var set in cfg.startingSets)
            {
                var s = NewSet(set.id, 7); var st = s.State; string why = set.id;
                Assert.That(st.startingSetId, Is.EqualTo(set.id), why);
                var text = RuleTextDice(set.id);
                Assert.That(st.dice.Count, Is.EqualTo(text.Length), why); Assert.That(st.dice.Count, Is.EqualTo(set.dice.Length), why);
                Assert.That(st.nextDieSerial, Is.EqualTo(text.Length + 1), why);
                for (int i = 0; i < st.dice.Count; i++)
                {
                    var d = st.dice[i]; string at = why + " die " + (i + 1);
                    Assert.That(d.dieId, Is.EqualTo("D" + (i + 1).ToString("D3")), at); Assert.That(d.createdSerial, Is.EqualTo(i + 1), at);
                    Assert.That(d.lifetime, Is.EqualTo("permanent"), at); Assert.That(d.isGlass, Is.False, at); Assert.That(d.createdStageId, Is.EqualTo(""), at); Assert.That(d.dataRevision, Is.Zero, at);
                    Assert.That(d.faces.Select(f => f.faceId), Is.EqualTo(set.id == "oct" ? new[] { "E01", "E02", "E03", "E04", "E05", "E06", "E07", "E08" } : new[] { "F01", "F02", "F03", "F04", "F05", "F06" }), at);
                    Assert.That(d.faces.Select(f => f.permanentPip), Is.EqualTo(text[i].pips), at + " pips (rules text)");
                    Assert.That(d.faces.Select(f => f.baseColor), Is.EqualTo(text[i].colors), at + " colours (rules text)");
                    Assert.That(d.faces.Select(f => f.permanentPip), Is.EqualTo(set.dice[i].faces.Select(f => f.pipValue)), at + " pips (configuration)");
                    Assert.That(d.faces.Select(f => f.baseColor), Is.EqualTo(set.dice[i].faces.Select(f => f.colorId)), at + " colours (configuration)");
                    Assert.That(d.faces.All(f => f.baseWeight == 1 && f.texture == "none" && f.isGold == (set.id == "gold" && f.permanentPip == 6) && !f.cultivated), Is.True, at);
                }
                // No set gives a card or a colour level or a roll (v117 4-d).
                Assert.That(st.controllers, Is.Empty, why); Assert.That(set.startControllerIds, Is.Empty, why); Assert.That(st.nextItemSerial, Is.EqualTo(1), why);
                Assert.That(st.colorLevels.All(l => l.level == 0), Is.True, why);
                Assert.That(st.colorLevels.Select(l => l.level), Is.EqualTo(cfg.colorDefinitions.Select(c => cfg.StartingColorLevel(set, c.id))), why);
                Assert.That(s.InitialRolls, Is.EqualTo(3), why); Assert.That(s.InitialRolls, Is.EqualTo(cfg.totalRollsPerHand + set.rollsPerHandDelta), why);
                Assert.That(s.InitialSubmissions, Is.EqualTo(cfg.submissionsPerStage), why); Assert.That(s.EffectiveCapacity, Is.EqualTo(set.id == "ladder" ? 6 : 5), why + ": the ladder set has one submit cell more (v12 4; T-210)"); Assert.That(st.baseSubmitCapacity, Is.EqualTo(5), why);
                var slots = new Dictionary<string, (int start, int limit)> { ["std"] = (5, 7), ["red"] = (3, 5), ["elite"] = (2, 4), ["ladder"] = (2, 5), ["pairs"] = (3, 5), ["gold"] = (2, 5), ["oct"] = (2, 4) }[set.id]; // T-235
                Assert.That(st.controllerSlots, Is.EqualTo(slots.start), why); Assert.That(st.controllerSlots, Is.EqualTo(set.initialControllerSlots), why); Assert.That(st.controllerSlotPurchases, Is.Zero, why);
                Assert.That(set.maxOrdinaryControllerSlots, Is.EqualTo(slots.limit), why);
                // The trait (v117 3, 4): the card of the table, no growth, no catch-up; the standard set has none.
                string trait = new Dictionary<string, string> { ["std"] = null, ["red"] = "C25", ["elite"] = "C103", ["ladder"] = "C83", ["pairs"] = "C86", ["gold"] = "C89", ["oct"] = "C81" }[set.id];
                Assert.That(st.trait?.definitionId, Is.EqualTo(trait), why); if (trait != null) { Assert.That(st.trait.state.growth, Is.Zero, why); Assert.That(st.trait.state.growthCatchup, Is.Zero, why); }
                // The rest of the start is the standard set's.
                Assert.That(st.gold, Is.EqualTo(std.gold), why); Assert.That(st.inventory, Is.Empty, why); Assert.That(st.consumableSlots, Is.EqualTo(std.consumableSlots), why);
                Assert.That(st.handLevels.Select(h => h.handId + ":" + h.level), Is.EqualTo(std.handLevels.Select(h => h.handId + ":" + h.level)), why);
                Assert.That(st.cycles.Select(c => c.modifierId + ":" + c.lootKind), Is.EqualTo(std.cycles.Select(c => c.modifierId + ":" + c.lootKind)), why + ": a set draws nothing from the stage stream");
                Assert.That(new[] { st.diceRngState, st.shopRngState, st.effectRngState, st.stageRngState }, Is.EqualTo(new[] { std.diceRngState, std.shopRngState, std.effectRngState, std.stageRngState }), why + ": the start draws nothing");
                Assert.That(st.stage.target, Is.EqualTo(std.stage.target), why); Assert.That(st.difficultyId, Is.EqualTo("D1"), why);
                // The first hand: the set's dice and the set's rolls.
                Do(s, CommandKind.StartStage);
                Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(cfg.totalRollsPerHand + set.rollsPerHandDelta), why);
                Assert.That(s.State.hand.currentResults.Select(r => r.dieId), Is.EqualTo(st.dice.Select(d => d.dieId)), why);
            }
        }

        /// <summary>RULES_DELTA 9.1-a: a set NewRun does not know is refused and nothing changes; the difficulty and the set are chosen apart.</summary>
        [Test] public void V116_ANewRunWithAnUnknownSetIsRefusedAndASetGoesWithAnyDifficulty()
        {
            var s = new GameSession(cfg, new MemorySaveStore());
            foreach (string bad in new[] { "purple", "STD", "std ", "D1", "blue", "crowd" }) // T-104: the two sets p1.1.7 took away are unknown now
            {
                var c = Command(s, CommandKind.NewRun); c.seed = 3; c.startingSetId = bad;
                var r = s.Execute(c); Assert.That(r.accepted, Is.False, bad); Assert.That(r.error, Is.EqualTo(GameSession.UnknownStartingSet), bad); Assert.That(s.State, Is.Null, bad);
            }
            var hard = NewSet("oct", 3, "D5").State;
            Assert.That(hard.startingSetId, Is.EqualTo("oct")); Assert.That(hard.difficultyId, Is.EqualTo("D5")); Assert.That(hard.stage.target, Is.EqualTo(cfg.StageNormalTarget("D5", 0)));
        }

        // ---- M2-3: what the sets do in play ---------------------------------------------------------------------------

        /// <summary>Plays the first stage of a run to its shop (one submission of the first die, the target then reached by an
        /// edit) and gives it gold.</summary>
        private GameSession ShopOf(string set, long gold = 100) => Normal(FirstShop(NewSet(set)), x => x.gold = gold);
        private GameSession FirstShop(GameSession s, Action<RunState> beforeSettling = null)
        {
            Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll); Lock(s, s.State.hand.currentResults[0].dieId); Do(s, CommandKind.Submit);
            if (s.State.phase == "HandReady" || s.State.phase == "Selecting")
            {
                s = Normal(s, x => { if (!x.stage.qualified) { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; } beforeSettling?.Invoke(x); });
                Do(s, CommandKind.EndStage);
            }
            Do(s, CommandKind.Continue);
            Assert.That(s.State.phase, Is.EqualTo("Shop"));
            return s;
        }
        /// <summary>Moves a run in the preview of stage 1 to the preview of the final boss stage (24) under this final modifier.</summary>
        private GameSession FinalBoss(GameSession s, string modifierId, params string[] items)
        {
            return Normal(s, x =>
            {
                x.cycles[7].modifierId = modifierId; var def = cfg.stages[23];
                x.stage.stageIndex = 23; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.modifierId = modifierId; x.stage.reward = def.normalReward;
                x.stage.target = cfg.StageNormalTarget(x.difficultyId, 23);
                foreach (string item in items) AddItem(x, item);
            });
        }

        /// <summary>
        /// M2-3, RULES_DELTA 9.2 (elite): every hand of an elite run has one roll more, like the roll enchantment: 4, with a
        /// roll enchantment 5, a boss's RollsDelta counts on top; a boss's fixed rolls (B32: 2 a hand) override the set's
        /// roll as they override the enchantment, and the curse breaker (I08) gives it back with the boss lifted.
        /// </summary>
        [Test] public void V116_TheEliteSetRollsOnceMoreEveryHandUnderTheBossesRulesForRolls()
        {
            Old("elite"); var elite = NewSet("elite"); Assert.That(elite.InitialRolls, Is.EqualTo(4));
            Do(elite, CommandKind.StartStage); Assert.That(elite.State.hand.rollsRemaining, Is.EqualTo(4));
            int rolled = 0; while (elite.State.hand.rollsRemaining > 0) { Do(elite, CommandKind.Roll); rolled++; }
            Assert.That(rolled, Is.EqualTo(4)); Assert.That(elite.Execute(Command(elite, CommandKind.Roll)).accepted, Is.False, "no fifth roll");
            // With a roll enchantment: one more again.
            var enchanted = Normal(NewSet("elite"), x => { Equip(x, "C01"); x.controllers[0].enchantmentId = "roll1"; });
            Assert.That(enchanted.InitialRolls, Is.EqualTo(5)); Do(enchanted, CommandKind.StartStage); Assert.That(enchanted.State.hand.rollsRemaining, Is.EqualTo(5));
            // The pure budget: fixed rolls win over the set's roll; a delta is added to it.
            var fixedRules = StageRules.For(cfg, "B32", Array.Empty<string>());
            Assert.That(ControllerRules.RollBudget(Array.Empty<ControllerInstance>(), cfg, 0, null, fixedRules, 1), Is.EqualTo(2));
            Assert.That(ControllerRules.RollBudget(Array.Empty<ControllerInstance>(), cfg, 1, null, fixedRules, 1), Is.EqualTo(3), "an item's roll of the stage still counts");
            var delta = cfg.bossModifiers.FirstOrDefault(m => m.effects.Contains("RollsDelta"));
            if (delta != null) Assert.That(ControllerRules.RollBudget(Array.Empty<ControllerInstance>(), cfg, 0, null, StageRules.For(cfg, delta.id, Array.Empty<string>()), 1), Is.EqualTo(Math.Max(1, cfg.totalRollsPerHand + 1 + StageRules.For(cfg, delta.id, Array.Empty<string>()).rollsDelta)));
            // In a run: the final boss B32 gives an elite run 2 rolls a hand, as it gives a standard run.
            foreach (string set in new[] { "elite", "std" })
            {
                var s = FinalBoss(NewSet(set), "B32", "I08");
                Assert.That(s.InitialRolls, Is.EqualTo(2), set + " in the preview"); Do(s, CommandKind.StartStage);
                Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(2), set);
                // Lifting the boss before the first roll gives the set's roll back: 4 for elite, 3 for std.
                Do(s, CommandKind.UseItem, c => c.itemInstanceId = s.State.inventory.Single(i => i.contentId == "I08").instanceId);
                Assert.That(s.State.stage.modifierNullified, Is.True, set); Assert.That(s.State.hand.rollsRemaining, Is.EqualTo(set == "elite" ? 4 : 3), set + " after the curse breaker");
            }
        }

        /// <summary>RULES_DELTA 9.1-f: the fewer-dice card C157 still compares with the configuration's five dice, so an elite run
        /// (4 dice) reads one die short (x3) and a crowd run (6 dice) none (x2). v1.1.7 (RULES_DELTA v117 4-i, T-104): the release's
        /// elite set has 3 dice and reads two short (x4).</summary>
        [Test] public void V116_FewerIsBetterStillCountsFromFiveDiceInEverySet()
        {
            foreach (var row in new[] { new { set = "elite", old = false, factor = "4/1" }, new { set = "oct", old = false, factor = "2/1" }, new { set = "elite", old = true, factor = "3/1" }, new { set = "std", old = true, factor = "2/1" }, new { set = "crowd", old = true, factor = "2/1" } })
            {
                var s = Normal(NewSet(row.old ? Old(row.set) : row.set), x => Equip(x, "C157")); Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll);
                foreach (string id in s.State.hand.currentResults.Select(r => r.dieId).Take(2)) Assert.That(s.TogglePending(id), Is.True);
                Do(s, CommandKind.ConfirmLocks);
                var preview = s.PreviewScore(); Assert.That(preview, Is.Not.Null, row.set);
                var factor = preview.multiplierFactors.Single(f => f.abilityId == "C157");
                Assert.That(factor.numerator + "/" + factor.denominator, Is.EqualTo(row.factor), row.set + " (the factor in lowest terms)");
            }
        }

        /// <summary>
        /// M2-3, RULES_DELTA 9.2 and 9.1-g (crowd): the crowd set starts with 5 card slots and its cap is 6, so the extra slot
        /// (O08) can be bought once; at 6 slots it is not sold and not offered; the standard set still buys two. The submission
        /// bar is 5 with six dice.
        /// </summary>
        [Test] public void V116_TheCrowdSetBuysTheExtraSlotOnceAndKeepsAFiveDieBar()
        {
            string crowd = Old("crowd");
            foreach (var row in new[] { new { set = "crowd", cap = 6 }, new { set = "std", cap = 7 } })
            {
                string offer = null; var s = Normal(ShopOf(row.set == "crowd" ? crowd : row.set), x => offer = PutOffer(x, "service", "O08"));
                Assert.That(s.State.dice.Count, Is.EqualTo(row.set == "crowd" ? 6 : 5)); Assert.That(s.EffectiveCapacity, Is.EqualTo(5), row.set);
                for (int slots = 6; slots <= row.cap; slots++)
                {
                    Assert.That(s.PurchaseError(offer), Is.Null, row.set + " at " + (slots - 1)); Do(s, CommandKind.Buy, c => c.offerId = offer);
                    Assert.That(s.State.controllerSlots, Is.EqualTo(slots), row.set); s = Normal(s, x => offer = PutOffer(x, "service", "O08"));
                }
                Assert.That(s.PurchaseError(offer), Is.EqualTo(GameSession.ServiceUnavailable), row.set + " at its cap");
                var before = s.State; var refused = Command(s, CommandKind.Buy); refused.offerId = offer;
                Assert.That(s.Execute(refused).accepted, Is.False, row.set); AssertUnchanged(before, s.State);
                Assert.That(new GameSession(cfg, new MemorySaveStore(), s.State).State.controllerSlots, Is.EqualTo(row.cap), "the bought slots survive a reload");
            }
            // A shop of a crowd run at 6 slots never offers the slot service (40 shop seeds).
            int offeredAtFive = 0;
            for (uint seed = 1; seed <= 40; seed++)
                foreach (int slots in new[] { 5, 6 })
                {
                    var shop = FirstShop(NewSet(crowd), x => { x.controllerSlots = slots; x.controllerSlotPurchases = slots - 5; x.shopRngState = new GameRng(seed).State; });
                    var services = shop.State.shop.offers.Where(o => o.category == "service").Select(o => o.contentId).ToArray();
                    if (slots == 6) Assert.That(services, Has.None.EqualTo("O08"), "seed " + seed);
                    else if (services.Contains("O08")) offeredAtFive++;
                }
            Assert.That(offeredAtFive, Is.GreaterThan(0), "the slot service does appear while a crowd run can still buy a slot");
            // T-104 (RULES_DELTA v117 4), T-235 (v12 RULES_DELTA 4): a set of the release that starts at 2 buys two slots, up to 4.
            {
                string offer = null; var s = Normal(ShopOf("elite"), x => offer = PutOffer(x, "service", "O08")); Assert.That(s.State.controllerSlots, Is.EqualTo(2));
                foreach (int slots in new[] { 3, 4 }) { Do(s, CommandKind.Buy, c => c.offerId = offer); Assert.That(s.State.controllerSlots, Is.EqualTo(slots)); s = Normal(s, x => offer = PutOffer(x, "service", "O08")); }
                Assert.That(s.PurchaseError(offer), Is.EqualTo(GameSession.ServiceUnavailable), "elite at its cap");
            }
        }

        /// <summary>M2-3, RULES_DELTA 9.2 (blue): all blue starts at level 2 and studies on from there (price and level); a
        /// submission of blue dice reads level 2.</summary>
        [Test] public void V116_TheBlueSetStartsAllBlueAtLevelTwo()
        {
            string blue = Old("blue"); var s = NewSet(blue); Assert.That(s.State.colorLevels.Single(l => l.handId == "all_blue").level, Is.EqualTo(2));
            Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll);
            foreach (string id in s.State.hand.currentResults.Select(r => r.dieId)) Assert.That(s.TogglePending(id), Is.True);
            Do(s, CommandKind.ConfirmLocks);
            var preview = s.PreviewScore(); Assert.That(preview.colorId, Is.EqualTo("all_blue"));
            Assert.That(preview.colorHandMult100, Is.EqualTo(HandEvaluator.ColorAdd100(cfg.Color("all_blue"), 2)), "level 2 of all blue");
            var shop = ShopOf(blue);
            int price = shop.GetHandUpgradePrice("all_blue", true);
            Assert.That(price, Is.EqualTo(cfg.Color("all_blue").baseUpgradePrice + cfg.shop.upgradePricePerExistingLevel * 2 + cfg.shop.selfStudyPremium), "the price counts the two levels");
            Do(shop, CommandKind.Study, c => c.handId = "all_blue");
            Assert.That(shop.State.colorLevels.Single(l => l.handId == "all_blue").level, Is.EqualTo(3));
        }

        /// <summary>
        /// M2-3, RULES_DELTA 9.1-e, 9.2 (ladder): the ladder set's C83 is an ordinary card of the run: a straight of the ladder
        /// dice (1-2-3-4-5 from the four stepped dice and the standard one) triggers it and it grows by its event (+1.5), it
        /// sells at its ordinary resale (it was not acquired in that shop), and selling it leaves a run without it.
        /// </summary>
        [Test] public void V116_TheLadderSetsCardGrowsOnAStraightAndSells()
        {
            Old("ladder"); var s = NewSet("ladder"); Do(s, CommandKind.StartStage); Do(s, CommandKind.Roll);
            var card = s.State.controllers.Single(); Assert.That(card.definitionId, Is.EqualTo("C83"));
            s = Normal(s, x =>
            {
                x.hand.currentResults.Clear(); x.hand.orderedLockedIds.Clear();
                foreach (var pick in new[] { ("D001", "F01"), ("D002", "F01"), ("D003", "F01"), ("D004", "F01"), ("D005", "F05") })
                {
                    var face = x.dice.Single(d => d.dieId == pick.Item1).faces.Single(f => f.faceId == pick.Item2);
                    x.hand.currentResults.Add(new DieHandState { dieId = pick.Item1, currentFaceId = pick.Item2, currentPip = face.permanentPip, currentColor = face.baseColor, hasRolled = true, isLocked = true });
                    x.hand.orderedLockedIds.Add(pick.Item1);
                }
                x.phase = "Selecting";
            });
            Assert.That(s.State.hand.currentResults.Select(r => r.currentPip), Is.EqualTo(new[] { 1, 2, 3, 4, 5 }));
            var preview = s.PreviewScore(); Assert.That(preview.primaryHandId, Is.EqualTo("straight")); Assert.That(preview.triggeredControllerIds, Does.Contain("C83"));
            Do(s, CommandKind.Submit);
            Assert.That(s.State.controllers.Single().state.growth, Is.EqualTo(cfg.Controller("C83").parameters.growthEvent), "one growth event");
            // In the shop it sells like any card held from before that shop.
            var shop = ShopOf("ladder"); var held = shop.State.controllers.Single();
            long price = shop.GetControllerSalePrice(held.instanceId), gold = shop.State.gold;
            Assert.That(price, Is.EqualTo(ControllerRules.SalePrice(held, cfg, false)));
            Do(shop, CommandKind.Sell, c => c.itemInstanceId = held.instanceId);
            Assert.That(shop.State.gold, Is.EqualTo(gold + price)); Assert.That(shop.State.controllers, Is.Empty);
            Assert.That(new GameSession(cfg, new MemorySaveStore(), shop.State).State.startingSetId, Is.EqualTo("ladder"), "a ladder run without its card is still a ladder run");
        }

        /// <summary>M2-3, RULES_DELTA 9.1-a, 12-c: every set's run saves and reloads to the same state, at the start and in its shop.</summary>
        [Test] public void V116_EverySetsRunSavesAndReloads()
        {
            foreach (string set in GameConfig.StartingSetIds)
                foreach (var s in new[] { NewSet(set), ShopOf(set) })
                {
                    var saved = s.State; var again = new GameSession(cfg, new MemorySaveStore(), saved);
                    Assert.That(GameSession.StateHash(again.State), Is.EqualTo(GameSession.StateHash(saved)), set);
                    Assert.That(again.State.startingSetId, Is.EqualTo(set), set); Assert.That(again.InitialRolls, Is.EqualTo(s.InitialRolls), set);
                }
        }

        private void AssertRejected(RunState x, string message, string why) => Assert.That(() => new GameSession(cfg, new MemorySaveStore(), x), Throws.Exception.With.Message.EqualTo(message), why);

        /// <summary>
        /// M2-3, RULES_DELTA 12-c ("存档与校验"): a normal save names a set the configuration knows; its slots are the set's start
        /// plus the purchases and never past the set's cap (the crowd set: 6); its colour levels are never below what the set
        /// started them at (the blue set: all blue 2). A debug workspace keeps its own slot and level limits.
        /// </summary>
        [Test] public void V116_ASaveOutsideItsSetIsRefusedAndADebugWorkspaceKeepsItsExemptions()
        {
            string crowd = Old("crowd"), blue = Old("blue");
            Func<string, Action<RunState>, RunState> state = (set, edit) => { var x = NewSet(set).State; edit(x); return x; };
            AssertRejected(state("std", x => x.startingSetId = null), GameSession.StartingSetRejected, "no set");
            AssertRejected(state("std", x => x.startingSetId = ""), GameSession.StartingSetRejected, "an empty set");
            AssertRejected(state("std", x => x.startingSetId = "purple"), GameSession.StartingSetRejected, "an unknown set");
            AssertRejected(state(crowd, x => { x.controllerSlots = 7; x.controllerSlotPurchases = 2; }), "卡牌栏位无效。", "crowd past its cap");
            AssertRejected(state(crowd, x => { x.controllerSlots = 7; x.controllerSlotPurchases = 1; }), "卡牌栏位无效。", "crowd slots that do not add up");
            Assert.That(new GameSession(cfg, new MemorySaveStore(), state(crowd, x => { x.controllerSlots = 6; x.controllerSlotPurchases = 1; })).State.controllerSlots, Is.EqualTo(6));
            Assert.That(new GameSession(cfg, new MemorySaveStore(), state("std", x => { x.controllerSlots = 7; x.controllerSlotPurchases = 2; })).State.controllerSlots, Is.EqualTo(7));
            AssertRejected(state(blue, x => x.colorLevels.Single(l => l.handId == "all_blue").level = 1), GameSession.StartingColorLevelRejected, "blue below its start");
            Assert.That(new GameSession(cfg, new MemorySaveStore(), state("std", x => x.colorLevels.Single(l => l.handId == "all_blue").level = 0)).State.startingSetId, Is.EqualTo("std"));
            // Changing the set of a saved run changes what its state must be: a blue save read as a standard one is fine (levels
            // only rise), a standard save read as blue is not.
            Assert.That(new GameSession(cfg, new MemorySaveStore(), state(blue, x => x.startingSetId = "std")).State.startingSetId, Is.EqualTo("std"));
            AssertRejected(state("std", x => x.startingSetId = blue), GameSession.StartingColorLevelRejected, "a standard run read as blue");
            // Debug workspaces: slots up to the debug limit and any colour level, as before; the set must still be known.
            var debug = state(crowd, x => { x.isDebug = true; x.debugWorkspace = true; x.controllerSlots = 9; });
            Assert.That(new GameSession(cfg, new MemorySaveStore(), debug).State.controllerSlots, Is.EqualTo(9));
            var debugBlue = state(blue, x => { x.isDebug = true; x.debugWorkspace = true; x.colorLevels.Single(l => l.handId == "all_blue").level = 0; });
            Assert.That(new GameSession(cfg, new MemorySaveStore(), debugBlue).State.colorLevels.Single(l => l.handId == "all_blue").level, Is.Zero);
            AssertRejected(state("std", x => { x.isDebug = true; x.debugWorkspace = true; x.startingSetId = "purple"; }), GameSession.StartingSetRejected, "a debug run with an unknown set");
        }

        /// <summary>
        /// The debug workspace chooses a set through the session (no interface in M2): a blank workspace starts from the set it
        /// is given (the standard one by default), a workspace copied from a run keeps that run's set, and a NewRun in a
        /// workspace whose run has ended takes a set like a normal one and stays a debug run; a scene can name a set (empty keeps
        /// the workspace's), which then decides the rolls per hand and the slots the scene's purchases are counted from; an
        /// unknown set is refused; export carries the set.
        /// </summary>
        [Test] public void V116_TheDebugWorkspaceChoosesASetThroughTheSession()
        {
            string blue = Old("blue"), crowd = Old("crowd"); Old("elite");
            Assert.That(GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore()).State.startingSetId, Is.EqualTo("std"), "a blank workspace is a standard run");
            Assert.That(GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), NewSet("ladder").State).State.startingSetId, Is.EqualTo("ladder"), "a copy keeps the run's set");
            var ended = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), NewSet("red").State);
            ended = Edit(ended, x => { x.phase = "RunFailed"; x.failureReason = "test"; });
            Do(ended, CommandKind.NewRun, c => { c.seed = 6; c.startingSetId = blue; });
            Assert.That(ended.State.startingSetId, Is.EqualTo(blue)); Assert.That(ended.State.isDebug && ended.State.debugWorkspace, Is.True, "a NewRun in a workspace stays a debug run");
            var ws = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), null, "elite");
            Assert.That(ws.State.startingSetId, Is.EqualTo("elite")); Assert.That(ws.State.debugWorkspace, Is.True); Assert.That(ws.State.dice.Count, Is.EqualTo(4));
            Assert.That(ws.InitialRolls, Is.EqualTo(4));
            var scene = ws.ExportDebugScene(); Assert.That(scene.startingSetId, Is.EqualTo("elite"));
            scene.startingSetId = ""; Do(ws, CommandKind.ApplyDebugScene, c => c.debugScene = scene);
            Assert.That(ws.State.startingSetId, Is.EqualTo("elite"), "an empty set keeps the workspace's"); Assert.That(ws.State.hand.rollsRemaining, Is.EqualTo(4));
            scene = ws.ExportDebugScene(); scene.startingSetId = crowd; scene.controllerSlotPurchases = 1; scene.rollsRemaining = -1; // -1: the new hand's own budget
            Do(ws, CommandKind.ApplyDebugScene, c => c.debugScene = scene);
            Assert.That(ws.State.startingSetId, Is.EqualTo(crowd)); Assert.That(ws.State.controllerSlots, Is.EqualTo(6)); Assert.That(ws.State.hand.rollsRemaining, Is.EqualTo(3));
            scene = ws.ExportDebugScene(); scene.controllerSlotPurchases = 2;
            var refused = Command(ws, CommandKind.ApplyDebugScene); refused.debugScene = scene; Assert.That(ws.Execute(refused).accepted, Is.False, "the crowd set buys one slot at most");
            scene = ws.ExportDebugScene(); scene.startingSetId = "purple";
            refused = Command(ws, CommandKind.ApplyDebugScene); refused.debugScene = scene;
            var result = ws.Execute(refused); Assert.That(result.accepted, Is.False); Assert.That(result.error, Is.EqualTo("调试场景的骰组无效。"));
        }

        // ---- S04 (RULES_DELTA 9.1-a): practice uses the standard set ----------------------------------------------------

        /// <summary>S04: the practice run, started the way GameApp.BeginTutorial starts it (NewRun without a set, on its own
        /// copy of the configuration), is a standard run: its set, its five standard dice before the practice fixes them,
        /// no card, no raised colour, three rolls, five slots up to seven. What GameApp does after NewRun does not touch the set.</summary>
        [Test] public void V116_S04_PracticeStartsAStandardRun()
        {
            var practiceConfig = FreshConfig(); var curve = practiceConfig.difficulties[0].normalTargets; curve[0] = "50"; curve[1] = "140"; curve[2] = "380";
            var memory = new MemorySaveStore(); var practice = new GameSession(practiceConfig, memory);
            Assert.That(practice.Execute(new SessionCommand { kind = CommandKind.NewRun, commandId = "tutorial-new", seed = 41 }).accepted, Is.True);
            var st = practice.State;
            Assert.That(st.startingSetId, Is.EqualTo(GameConfig.StandardSetId));
            Assert.That(st.dice.Select(d => string.Join(",", d.faces.Select(f => f.permanentPip + f.baseColor.Substring(0, 1)))), Is.EqualTo(Enumerable.Repeat("1r,2b,3b,4r,5b,6b", 5)));
            Assert.That(st.controllers, Is.Empty); Assert.That(st.colorLevels.All(l => l.level == 0), Is.True); Assert.That(practice.InitialRolls, Is.EqualTo(3));
            Assert.That(st.controllerSlots, Is.EqualTo(5)); Assert.That(practiceConfig.StartingSet(st.startingSetId).maxOrdinaryControllerSlots, Is.EqualTo(7));
            // GameApp marks the state as a debug workspace and fixes the dice; the run stays a standard one and loads.
            st.isDebug = true; st.debugWorkspace = true;
            var again = new GameSession(practiceConfig, memory, st); Assert.That(again.State.startingSetId, Is.EqualTo("std"));
        }
    }
}
