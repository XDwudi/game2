using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// The eight command traces the packaged p1.1.6 replayed (W9), with the state hash after every command.
    /// v1.1.7 (T-107; RULES_DELTA v117 1-d, acceptance R-1): they are replayed on the rules of p1.1.7. The three standard runs
    /// (two whole main lines and one endless run to stage 27) run on the released configuration and must leave the recorded
    /// state after every command, read as p1.1.6 wrote it (<see cref="P116Recordings"/>). The five short runs of the other sets
    /// run on the sets p1.1.6 had (<see cref="P116Recordings.PutSet"/>), which proves that everything a set may bring still works
    /// as it did. Until p1.1.7 the test went through Art073CaptureTour.VerifyCoreTrace116, which refuses a trace of another
    /// version; that check gets its own traces when p1.1.7's are recorded.
    /// v1.2 (T-204; v12 RULES_DELTA 1-b, 1-c): p1.2.0 changed 23 cards. A run is compared command by command up to and including
    /// the first command after which such a card is held; the number of commands compared is written in each case.
    /// </summary>
    public sealed class V116ReleaseTraceTests : SessionTestSupport
    {
        [TestCase("D1_std_5000_main", "RunWon", 322, 288)]
        [TestCase("D3_std_5000_main", "RunWon", 435, 278)]
        [TestCase("D1_std_5347_endless", "EndlessEnded", 519, 519)]
        [TestCase("D1_red_5000_through-three", "StagePreview", 34, 34)]
        [TestCase("D1_blue_5000_through-three", "StagePreview", 39, 39)]
        [TestCase("D1_ladder_5000_through-three", "StagePreview", 31, 31)]
        [TestCase("D1_elite_5000_through-three", "StagePreview", 56, 56)]
        [TestCase("D1_crowd_5000_through-three", "StagePreview", 33, 1)]
        public void ReleaseCommandsMatchEveryCoreHash(string key, string phase, int count, int compared)
        {
            var trace = (Dictionary<string, object>)E07ControlReplay.Json.Parse(File.ReadAllText(Repo("evidence/v116/balance/w9_" + key + ".json")));
            Assert.That((string)trace["configVersion"], Is.EqualTo(P116Recordings.OldVersion)); Assert.That((string)trace["terminalPhase"], Is.EqualTo(phase));
            string old = (string)trace["startingSetId"], now = P116Recordings.PutSet(cfg, old);
            var session = new GameSession(cfg, new MemorySaveStore()); int i = 0, usedUp = 0;
            var steps = ((List<object>)trace["steps"]).Cast<Dictionary<string, object>>().ToArray(); Assert.That(steps.Length, Is.EqualTo(count));
            foreach (var step in steps)
            {
                if (P116Recordings.HoldsAChangedCard(session.State)) break;
                var c = P116Recordings.Command(step, "trace-" + i, i); string at = key + " step " + i + " " + c.kind;
                if (c.kind == CommandKind.NewRun) { Assert.That(c.startingSetId, Is.EqualTo(old), at); c.startingSetId = now; }
                if (c.kind == CommandKind.ConfirmLocks) foreach (string id in c.dieIds) Assert.That(session.TogglePending(id), Is.True, at);
                if (c.kind == CommandKind.Submit) usedUp = session.State.stage.itemsUsedUp;
                var r = session.Execute(c); Assert.That(r.accepted && !r.noChange && !r.duplicate && !r.pendingSave, Is.True, at + ": " + r.error);
                var after = session.State;
                Assert.That(after.phase + "/" + (after.stage.stageIndex + 1), Is.EqualTo((string)step["phase"] + "/" + step["stage"]), at);
                Assert.That(P116Recordings.StateHash(after, old, usedUp), Is.EqualTo((string)step["stateHash"]), at + ": the state p1.1.6 left");
                i++;
            }
            Assert.That(session.ActionSequence, Is.EqualTo(i)); Assert.That(i, Is.EqualTo(compared), "commands compared");
        }

        private static string Repo(string relative)
        {
#if UNITY_5_3_OR_NEWER
            return Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", relative));
#else
            return Path.Combine(Directory.GetCurrentDirectory(), relative);
#endif
        }
    }
}
