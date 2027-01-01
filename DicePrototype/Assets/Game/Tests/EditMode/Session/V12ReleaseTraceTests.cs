using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.2 (docs/specs/v12/DEV_PLAN.md): the nine command traces the packaged p1.2.0 replays, recorded by tools/v12_record_traces.py
    /// on the released configuration. A change of the configuration makes them stale: the first case fails then, and the tool records
    /// them again. The traces of p1.1.7 stay in <see cref="V117ReleaseTraceTests"/>, compared up to the first changed card.
    /// </summary>
    public sealed class V12ReleaseTraceTests : SessionTestSupport
    {
        private const string Folder = "evidence/v12/balance/";
        private static readonly string[] Routes = { "D1_std_main", "D3_std_main", "D1_std_endless", "D1_oct_main", "D1_red_through-three", "D1_elite_through-three",
            "D1_ladder_through-three", "D1_pairs_through-three", "D1_gold_through-three" };
        private static readonly string[] Phases = { "RunWon", "RunWon", "EndlessEnded", "RunWon", "StagePreview", "StagePreview", "StagePreview", "StagePreview", "StagePreview" };

        [Test] public void TheTracesAreTheOnesOfTheReleasedConfiguration()
        {
            var manifest = Read("p120_traces.json"); string config = Sha(File.ReadAllBytes(Repo("DicePrototype/Assets/Game/Data/P0Config.json")));
            Assert.That((string)manifest["configSha256"], Is.EqualTo(config)); Assert.That((string)manifest["configVersion"], Is.EqualTo(cfg.configVersion));
            var rows = ((List<object>)manifest["routes"]).Cast<Dictionary<string, object>>().ToArray();
            Assert.That(rows.Select(r => (string)r["route"]), Is.EqualTo(Routes));
            foreach (var row in rows)
            {
                string file = (string)row["file"]; var trace = Read(file);
                Assert.That(file, Is.EqualTo("p120_" + (string)row["route"] + ".json"));
                Assert.That(Sha(File.ReadAllBytes(Repo(Folder + file))), Is.EqualTo((string)row["sha256"]), file);
                Assert.That((string)trace["configSha256"], Is.EqualTo(config), file); Assert.That((long)trace["seed"], Is.EqualTo((long)row["seed"]), file);
            }
        }

        [TestCaseSource(nameof(Routes))] public void EveryCommandLeavesTheRecordedState(string key)
        {
            string[] parts = key.Split('_'); var trace = Read("p120_" + key + ".json");
            Assert.That((string)trace["configVersion"], Is.EqualTo("p1.2.0")); Assert.That((string)trace["terminalPhase"], Is.EqualTo(Phases[System.Array.IndexOf(Routes, key)]));
            Assert.That(new[] { (string)trace["difficultyId"], (string)trace["startingSetId"], (string)trace["route"] }, Is.EqualTo(parts));
            var session = new GameSession(cfg, new MemorySaveStore()); int i = 0; var steps = Steps(key).ToArray(); Assert.That(steps.Length, Is.GreaterThan(20));
            foreach (var step in steps)
            {
                // The recorder's own command ids, so the state (which names the run after the first one) is compared as it is.
                var c = P116Recordings.Command(step, "trace-" + i, i); string at = key + " step " + i + " " + c.kind;
                if (c.kind == CommandKind.ConfirmLocks) foreach (string id in c.dieIds) Assert.That(session.TogglePending(id), Is.True, at);
                var r = session.Execute(c); Assert.That(r.accepted && !r.noChange && !r.duplicate && !r.pendingSave, Is.True, at + ": " + r.error);
                var after = session.State;
                Assert.That(after.phase + "/" + (after.stage.stageIndex + 1), Is.EqualTo((string)step["phase"] + "/" + step["stage"]), at);
                if (i == 0) Assert.That((after.difficultyId, after.startingSetId, after.isDebug), Is.EqualTo((parts[0], parts[1], false)), at);
                Assert.That(GameSession.StateHash(after), Is.EqualTo((string)step["stateHash"]), at);
                i++;
            }
            Assert.That(session.ActionSequence, Is.EqualTo(steps.Length)); Assert.That(session.State.phase, Is.EqualTo((string)trace["terminalPhase"]));
        }

        /// <summary>What each route is recorded for, read from the recording; the state hashes above prove it happened.</summary>
        [Test] public void EveryRouteShowsWhatItIsRecordedFor()
        {
            foreach (string key in Routes)
            {
                var trace = Read("p120_" + key + ".json"); var set = cfg.StartingSet((string)trace["startingSetId"]);
                Assert.That((string)trace["startTraitId"], Is.EqualTo(set.traitControllerId ?? ""), key + " trait");
                Assert.That(((List<object>)trace["startDiceKinds"]).Cast<string>(), Is.EqualTo(Enumerable.Repeat(set.id == "oct" ? "d8" : "d6", set.dice.Length)), key + " dice");
                Assert.That(((long)trace["startSlots"], (long)trace["startSlotsUsed"], (long)trace["startCards"]), Is.EqualTo(((long)set.initialControllerSlots, 0L, 0L)), key + ": the trait takes no slot");
            }
            var endless = All("D1_std_endless", "purchase"); Assert.That(endless, Does.Contain("merge-full").And.Contain("diamond-upgrade"));
            Assert.That(Steps("D1_std_endless").Count(s => (string)s["kind"] == "EnterEndless"), Is.EqualTo(1));
            var oct = All("D1_oct_main", "marks");
            foreach (string mark in new[] { "d8-bought", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8" }) Assert.That(oct, Does.Contain(mark));
        }

        /// <summary>The nine runs are there for the changed rules as well: these changed cards are in the row when a hand is
        /// submitted. The list is written down, so a new recording that loses one of them is noticed.</summary>
        [Test] public void TheRunsScoreHandsWithTheChangedCards()
        {
            var seen = new SortedSet<string>(System.StringComparer.Ordinal); int hands = 0;
            foreach (string key in Routes)
            {
                var session = new GameSession(cfg, new MemorySaveStore()); int i = 0;
                foreach (var step in Steps(key))
                {
                    var c = P116Recordings.Command(step, "trace-" + i, i); i++;
                    if (c.kind == CommandKind.ConfirmLocks) foreach (string id in c.dieIds) session.TogglePending(id);
                    var held = session.State?.controllers.Where(x => P116Recordings.Changed.Contains(x.definitionId)).Select(x => x.definitionId).Distinct().ToArray();
                    session.Execute(c);
                    if (c.kind != CommandKind.Submit || held.Length == 0) continue;
                    hands++; seen.UnionWith(held);
                }
            }
            Assert.That(string.Join(" ", seen), Is.EqualTo("C06 C105 C108 C137 C27 C50 C57 C63 C69 C70")); Assert.That(hands, Is.EqualTo(98));
        }

        private static IEnumerable<Dictionary<string, object>> Steps(string key) => ((List<object>)Read("p120_" + key + ".json")["steps"]).Cast<Dictionary<string, object>>();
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
        /// replay runs the same code behind the screen. Moved here from V117ReleaseTraceTests (v12 TEST_CHANGES T-228).</summary>
        [TestCaseSource(nameof(Routes))] public void ThePlayersReplayCodeAcceptsTheTrace(string key)
        {
            var trace = Read("p120_" + key + ".json");
            Assert.That(DiceCraft.Verification.Art073CaptureTour.VerifyCoreTrace117(cfg, File.ReadAllText(Repo(Folder + "p120_" + key + ".json")), (string)trace["terminalPhase"], checked((int)(long)trace["finalStage"])),
                Is.EqualTo(((List<object>)trace["steps"]).Count));
        }
#endif
    }
}
