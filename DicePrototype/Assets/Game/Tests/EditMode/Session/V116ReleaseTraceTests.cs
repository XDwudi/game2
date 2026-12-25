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
    /// </summary>
    public sealed class V116ReleaseTraceTests : SessionTestSupport
    {
        [TestCase("D1_std_5000_main", "RunWon", 24, 322)]
        [TestCase("D3_std_5000_main", "RunWon", 24, 435)]
        [TestCase("D1_std_5347_endless", "EndlessEnded", 27, 519)]
        [TestCase("D1_red_5000_through-three", "StagePreview", 4, 34)]
        [TestCase("D1_blue_5000_through-three", "StagePreview", 4, 39)]
        [TestCase("D1_ladder_5000_through-three", "StagePreview", 4, 31)]
        [TestCase("D1_elite_5000_through-three", "StagePreview", 4, 56)]
        [TestCase("D1_crowd_5000_through-three", "StagePreview", 4, 33)]
        public void ReleaseCommandsMatchEveryCoreHash(string key, string phase, int stage, int count)
        {
            var trace = (Dictionary<string, object>)E07ControlReplay.Json.Parse(File.ReadAllText(Repo("evidence/v116/balance/w9_" + key + ".json")));
            Assert.That((string)trace["configVersion"], Is.EqualTo(P116Recordings.OldVersion)); Assert.That((string)trace["terminalPhase"], Is.EqualTo(phase));
            string old = (string)trace["startingSetId"], now = P116Recordings.PutSet(cfg, old);
            var session = new GameSession(cfg, new MemorySaveStore()); int i = 0;
            foreach (var step in ((List<object>)trace["steps"]).Cast<Dictionary<string, object>>())
            {
                var c = P116Recordings.Command(step, "trace-" + i, i); string at = key + " step " + i + " " + c.kind;
                if (c.kind == CommandKind.NewRun) { Assert.That(c.startingSetId, Is.EqualTo(old), at); c.startingSetId = now; }
                if (c.kind == CommandKind.ConfirmLocks) foreach (string id in c.dieIds) Assert.That(session.TogglePending(id), Is.True, at);
                var r = session.Execute(c); Assert.That(r.accepted && !r.noChange && !r.duplicate && !r.pendingSave, Is.True, at + ": " + r.error);
                var after = session.State;
                Assert.That(after.phase + "/" + (after.stage.stageIndex + 1), Is.EqualTo((string)step["phase"] + "/" + step["stage"]), at);
                Assert.That(P116Recordings.StateHash(after, old), Is.EqualTo((string)step["stateHash"]), at + ": the state p1.1.6 left");
                i++;
            }
            var end = session.State; Assert.That(end.phase, Is.EqualTo(phase)); Assert.That(end.stage.stageIndex + 1, Is.EqualTo(stage));
            Assert.That(session.ActionSequence, Is.EqualTo(count)); Assert.That(i, Is.EqualTo(count));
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
