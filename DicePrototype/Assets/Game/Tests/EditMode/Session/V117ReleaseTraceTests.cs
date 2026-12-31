using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.7 P1 (docs/specs/v117/briefs/P1_DELIVERY.md 2.3): the nine command traces the packaged p1.1.7 replays, recorded by
    /// tools/v117_record_traces.py on the released configuration. A change of the configuration makes them stale: the first case
    /// fails then, and the tool records them again. The traces of p1.1.6 stay in <see cref="V116ReleaseTraceTests"/>.
    /// V1.1.8 keeps the rules and changes the texts: the same nine runs, recorded again by tools/v118_record_traces.py on the
    /// configuration with the new texts. tests/test_v118_replay.py compares them step by step with those of p1.1.7; V1.1.9 replays the same recordings.
    /// V1.2 (T-204; v12 RULES_DELTA 1-b, 1-c): on the rules of p1.2.0, with the sets as p1.1.7 had them (P116Recordings.PutSets117),
    /// every run leaves the recorded state after every command up to and including the first one after which one of the 23 changed
    /// cards is held. The number of commands compared is written in each case. p1.2.0 gets its own traces.
    /// </summary>
    public sealed class V117ReleaseTraceTests : SessionTestSupport
    {
        private const string Folder = "evidence/v119/balance/";
        private static readonly string[] Routes = { "D1_std_main", "D3_std_main", "D1_std_endless", "D1_oct_main", "D1_red_through-three", "D1_elite_through-three",
            "D1_ladder_through-three", "D1_pairs_through-three", "D1_gold_through-three" };

        [Test] public void TheTracesAreTheOnesOfTheReleasedConfiguration()
        {
            var manifest = Read("p117_traces.json"); const string config = "7d70dbe298dc0f074baf272243b5b3cac21b06643cc57420da4a712709b01952"; // the one V1.1.9 released
            Assert.That((string)manifest["configSha256"], Is.EqualTo(config));
            var rows = ((List<object>)manifest["routes"]).Cast<Dictionary<string, object>>().ToArray();
            Assert.That(rows.Select(r => (string)r["route"]), Is.EqualTo(Routes));
            foreach (var row in rows)
            {
                string file = (string)row["file"]; var trace = Read(file);
                Assert.That(file, Is.EqualTo("p117_" + (string)row["route"] + ".json"));
                Assert.That(Sha(File.ReadAllBytes(Repo(Folder + file))), Is.EqualTo((string)row["sha256"]), file);
                Assert.That((string)trace["configSha256"], Is.EqualTo(config), file); Assert.That((long)trace["seed"], Is.EqualTo((long)row["seed"]), file);
            }
        }

        [TestCase("D1_std_main", "RunWon", 288)]
        [TestCase("D3_std_main", "RunWon", 278)]
        [TestCase("D1_std_endless", "EndlessEnded", 519)]
        [TestCase("D1_oct_main", "RunWon", 36)]
        [TestCase("D1_red_through-three", "StagePreview", 44)]
        [TestCase("D1_elite_through-three", "StagePreview", 38)]
        [TestCase("D1_ladder_through-three", "StagePreview", 47)]
        [TestCase("D1_pairs_through-three", "StagePreview", 35)]
        [TestCase("D1_gold_through-three", "StagePreview", 35)]
        public void EveryCommandLeavesTheRecordedState(string key, string phase, int compared)
        {
            string[] parts = key.Split('_'); var trace = Read("p117_" + key + ".json");
            Assert.That((string)trace["configVersion"], Is.EqualTo("p1.1.7")); P116Recordings.PutSets117(cfg); Assert.That((string)trace["terminalPhase"], Is.EqualTo(phase));
            Assert.That(new[] { (string)trace["difficultyId"], (string)trace["startingSetId"], (string)trace["route"] }, Is.EqualTo(parts));
            var session = new GameSession(cfg, new MemorySaveStore()); int i = 0, usedUp = 0; var steps = ((List<object>)trace["steps"]).Cast<Dictionary<string, object>>().ToArray();
            foreach (var step in steps)
            {
                if (P116Recordings.HoldsAChangedCard(session.State)) break;
                // The recorder's own command ids, so the state (which names the run after the first one) is compared as it is.
                var c = P116Recordings.Command(step, "trace-" + i, i); string at = key + " step " + i + " " + c.kind;
                if (c.kind == CommandKind.ConfirmLocks) foreach (string id in c.dieIds) Assert.That(session.TogglePending(id), Is.True, at);
                if (c.kind == CommandKind.Submit) usedUp = session.State.stage.itemsUsedUp;
                var r = session.Execute(c); Assert.That(r.accepted && !r.noChange && !r.duplicate && !r.pendingSave, Is.True, at + ": " + r.error);
                var after = session.State;
                Assert.That(after.phase + "/" + (after.stage.stageIndex + 1), Is.EqualTo((string)step["phase"] + "/" + step["stage"]), at);
                if (i == 0) Assert.That((after.difficultyId, after.startingSetId, after.isDebug), Is.EqualTo((parts[0], parts[1], false)), at);
                Assert.That(P116Recordings.StateHash117(after, usedUp), Is.EqualTo((string)step["stateHash"]), at);
                i++;
            }
            Assert.That(session.ActionSequence, Is.EqualTo(i)); Assert.That(i, Is.EqualTo(compared), "commands compared of " + steps.Length);
        }

        /// <summary>What each route is recorded for (brief 2.3), read from the recording; the state hashes above prove it happened.</summary>
        [Test] public void EveryRouteShowsWhatItIsRecordedFor()
        {
            P116Recordings.PutSets117(cfg);
            foreach (string key in Routes)
            {
                var trace = Read("p117_" + key + ".json"); var set = cfg.StartingSet((string)trace["startingSetId"]);
                Assert.That((string)trace["startTraitId"], Is.EqualTo(set.traitControllerId ?? ""), key + " trait");
                Assert.That(((List<object>)trace["startDiceKinds"]).Cast<string>(), Is.EqualTo(Enumerable.Repeat(set.id == "oct" ? "d8" : "d6", set.dice.Length)), key + " dice");
                Assert.That(((long)trace["startSlots"], (long)trace["startSlotsUsed"], (long)trace["startCards"]), Is.EqualTo(((long)set.initialControllerSlots, 0L, 0L)), key + ": the trait takes no slot");
            }
            var endless = All("D1_std_endless", "purchase"); Assert.That(endless, Does.Contain("merge-full").And.Contain("diamond-upgrade"));
            Assert.That(Steps("D1_std_endless").Count(s => (string)s["kind"] == "EnterEndless"), Is.EqualTo(1));
            var oct = All("D1_oct_main", "marks");
            foreach (string mark in new[] { "d8-bought", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8" }) Assert.That(oct, Does.Contain(mark));
        }

        private static IEnumerable<Dictionary<string, object>> Steps(string key) => ((List<object>)Read("p117_" + key + ".json")["steps"]).Cast<Dictionary<string, object>>();
        private static string[] All(string key, string field) => Steps(key).Where(s => s.ContainsKey(field)).SelectMany(s => s[field] is List<object> list ? list.Cast<string>() : new[] { (string)s[field] }).Distinct().ToArray();
        private static Dictionary<string, object> Read(string file) => (Dictionary<string, object>)E07ControlReplay.Json.Parse(File.ReadAllText(Repo(Folder + file)));
        private static string Sha(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
        }

        private static string Repo(string relative)
        {
#if UNITY_5_3_OR_NEWER
            return Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", relative));
#else
            return Path.Combine(Directory.GetCurrentDirectory(), relative);
#endif
        }

#if UNITY_EDITOR
        /// <summary>The player's own reader, command builder, hash and marks (they only exist in the Unity assemblies). The packaged
        /// replay runs the same code behind the screen.</summary>
        [TestCaseSource(nameof(Routes))] public void ThePlayersReplayCodeAcceptsTheTrace(string key)
        {
            var trace = Read("p117_" + key + ".json");
            Assert.That(DiceCraft.Verification.Art073CaptureTour.VerifyCoreTrace117(cfg, File.ReadAllText(Repo(Folder + "p117_" + key + ".json")), (string)trace["terminalPhase"], checked((int)(long)trace["finalStage"])),
                Is.EqualTo(((List<object>)trace["steps"]).Count));
        }
#endif
    }
}
