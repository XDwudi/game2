using System;
using System.IO;
using System.Linq;
using System.Text;
using DiceCraft.Core;
using NUnit.Framework;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.6 work package M3 (docs/specs/v116/RULES_DELTA.md 10.4-b, A25; acceptance E06, M3-7): the formal record reads a
    /// run's endless progress from the run state on every note (GameApp notes after every accepted command), so the
    /// interface needs no change: the endless stages cleared (RunState.EndlessStagesCleared, N - 1 for "stopped at stage
    /// N") raise the record of the run's starting set at its difficulty and never lower it; a run in endless mode, or one
    /// that ended there, has cleared its tier as well; practice and debug runs write nothing. Pure logic, as V116SetRecordTests.
    /// </summary>
    public sealed class V116EndlessRecordTests
    {
        private static string NewFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "dicecraft-v116-endless-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder); return folder;
        }
        private static void Remove(string folder) { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        private static string Record(string folder) => Path.Combine(folder, FormalRecordStore.FileName);
        /// <summary>A run in endless mode at endless stage <paramref name="stage"/> (settled or not), or ended at <paramref name="stoppedAt"/>.</summary>
        private static RunState Endless(string set, string difficulty, int stage, bool settled, int stoppedAt = 0, string phase = null, bool isDebug = false, bool debugWorkspace = false)
            => new RunState { runId = "run", startingSetId = set, difficultyId = difficulty, highestHandScore = "100", isDebug = isDebug, debugWorkspace = debugWorkspace,
                endless = true, endlessStage = stage, endlessStoppedAt = stoppedAt, phase = phase ?? (stoppedAt > 0 ? GameSession.EndlessEndedPhase : settled ? "Shop" : "HandReady"),
                stage = new StageState { settled = settled } };

        /// <summary>RunState.EndlessStagesCleared, which the record reads: 0 outside endless mode and in the shop after stage
        /// 24; the current endless stage once settled, the one before it while it is played; N - 1 once stopped at N.</summary>
        [Test] public void V116_E06_TheRunStateSaysHowManyEndlessStagesItCleared()
        {
            Assert.That(new RunState { phase = "RunWon", stage = new StageState { settled = true } }.EndlessStagesCleared(), Is.Zero);
            Assert.That(Endless("std", "D1", 0, true).EndlessStagesCleared(), Is.Zero, "the shop after stage 24");
            Assert.That(Endless("std", "D1", 1, false).EndlessStagesCleared(), Is.Zero);
            Assert.That(Endless("std", "D1", 1, true).EndlessStagesCleared(), Is.EqualTo(1));
            Assert.That(Endless("std", "D1", 7, false).EndlessStagesCleared(), Is.EqualTo(6));
            Assert.That(Endless("std", "D1", 7, false, stoppedAt: 7).EndlessStagesCleared(), Is.EqualTo(6), "stopped at 7: six cleared");
            Assert.That(Endless("std", "D1", 7, true, stoppedAt: 8).EndlessStagesCleared(), Is.EqualTo(7), "cleared 7 without a permanent die left: stopped at 8");
        }

        /// <summary>10.4-b, A25, E06: the record keeps the endless stages cleared per starting set and difficulty, rising as the
        /// run goes on and when it ends (N - 1), never lowered by a later or lower note; written to the file as schema 2's
        /// "endless" table.</summary>
        [Test] public void V116_E06_EndlessProgressRaisesTheRecordOfTheSetAndDifficultyOnly()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder); var store = new FormalRecordStore(path);
                Assert.That(store.NoteRun(Endless("red", "D3", 0, true)), Is.True, "entering endless clears the tier");
                Assert.That(store.EndlessStagesCleared("red", "D3"), Is.Zero);
                Assert.That(store.NoteRun(Endless("red", "D3", 2, true)), Is.True); Assert.That(store.EndlessStagesCleared("red", "D3"), Is.EqualTo(2));
                Assert.That(store.NoteRun(Endless("red", "D3", 3, false)), Is.False, "two cleared, nothing new");
                Assert.That(store.NoteRun(Endless("red", "D3", 5, false, stoppedAt: 5)), Is.True); Assert.That(store.EndlessStagesCleared("red", "D3"), Is.EqualTo(4));
                Assert.That(store.NoteRun(Endless("red", "D3", 2, false, stoppedAt: 2)), Is.False, "a shorter run never lowers it");
                Assert.That(store.EndlessStagesCleared("red", "D3"), Is.EqualTo(4));
                Assert.That(store.EndlessStagesCleared("red", "D2"), Is.Zero); Assert.That(store.EndlessStagesCleared("std", "D3"), Is.Zero);
                Assert.That(store.NoteRun(Endless("std", "D3", 1, true)), Is.True); Assert.That(store.EndlessStagesCleared("std", "D3"), Is.EqualTo(1)); Assert.That(store.EndlessStagesCleared("red", "D3"), Is.EqualTo(4));
                var again = new FormalRecordStore(path);
                Assert.That(again.EndlessStagesCleared("red", "D3"), Is.EqualTo(4)); Assert.That(again.EndlessStagesCleared("std", "D3"), Is.EqualTo(1));
                string text = File.ReadAllText(path, Encoding.UTF8);
                Assert.That(text, Does.Contain("\"red\":{\"highestDifficultyCleared\":3,\"endless\":{\"D3\":4}}"));
                Assert.That(text, Does.Contain("\"std\":{\"highestDifficultyCleared\":3,\"endless\":{\"D3\":1}}"));
            }
            finally { Remove(folder); }
        }

        /// <summary>M3 brief, 10.1-a: a run in endless mode, or one that ended there, counts as having cleared its tier (a note
        /// retried after a failed write may first see the run once it is past the won state); a main-line failure does not.
        /// Practice and debug runs write nothing, endless or not.</summary>
        [Test] public void V116_E06_AnEndlessRunHasClearedItsTierAndOnlyFormalRunsCount()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder); var store = new FormalRecordStore(path);
                Assert.That(store.NoteRun(Endless("pairs", "D2", 4, false, stoppedAt: 4), practice: true), Is.False);
                Assert.That(store.NoteRun(Endless("pairs", "D2", 4, false, stoppedAt: 4, isDebug: true, debugWorkspace: true)), Is.False);
                Assert.That(store.NoteRun(Endless("pairs", "D2", 4, false, stoppedAt: 4, debugWorkspace: true)), Is.False);
                Assert.That(File.Exists(path), Is.False, "nothing written");
                Assert.That(store.NoteRun(new RunState { runId = "run", startingSetId = "pairs", difficultyId = "D2", phase = "RunFailed", highestHandScore = "0", stage = new StageState() }), Is.False);
                Assert.That(store.HighestDifficultyClearedIn("pairs"), Is.Zero);
                Assert.That(store.NoteRun(Endless("pairs", "D2", 4, false, stoppedAt: 4)), Is.True, "first seen after it stopped");
                Assert.That(store.HighestDifficultyClearedIn("pairs"), Is.EqualTo(2)); Assert.That(store.ClearedByLastNote, Is.EqualTo(2)); Assert.That(store.ClearedSetByLastNote, Is.EqualTo("pairs"));
                Assert.That(store.EndlessStagesCleared("pairs", "D2"), Is.EqualTo(3));
                Assert.That(store.NoteRun(Endless("purple", "D2", 9, true)), Is.False, "an unknown set records nothing");
                Assert.That(store.NoteRun(Endless("pairs", "D9", 9, true)), Is.False, "nor an unknown difficulty");
            }
            finally { Remove(folder); }
        }
    }
}
