using System;
using System.IO;
using System.Numerics;
using System.Text;
using DiceCraft.Core;
using NUnit.Framework;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.5 (docs/specs/v115/RULES_DELTA.md 8.3; acceptance V115-D02, V115-D03): the highest cleared difficulty tier kept
    /// in the formal record file beside the all-time highest hand. Tier 1 is always open; a formal run that reaches RunWon
    /// at tier n opens tier n + 1. Debug runs, debug workspaces and practice never count. The value is not tied to a
    /// configuration version, an older file without it reads as 0, and a damaged value never throws.
    /// Pure logic: no engine type, so the same tests run in the .NET presentation host and in Unity's EditMode runner.
    /// </summary>
    public sealed class V115DifficultyRecordTests
    {
        private static string NewFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "dicecraft-v115-difficulty-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder); return folder;
        }
        private static void Remove(string folder) { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        private static string Record(string folder) => Path.Combine(folder, FormalRecordStore.FileName);
        private static RunState Run(string difficulty, string phase = "RunWon", string highest = "100", bool isDebug = false, bool debugWorkspace = false)
            => new RunState { runId = "run", difficultyId = difficulty, phase = phase, highestHandScore = highest, isDebug = isDebug, debugWorkspace = debugWorkspace };
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        [Test] public void V115_D02_ANewPlayerCanOnlyChooseTheFirstTier()
        {
            string folder = NewFolder();
            try
            {
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.HighestDifficultyCleared, Is.Zero);
                Assert.That(store.IsDifficultyUnlocked(1), Is.True);
                for (int tier = 2; tier <= 5; tier++) Assert.That(store.IsDifficultyUnlocked(tier), Is.False, "tier " + tier);
                Assert.That(store.IsDifficultyUnlocked(0), Is.False); Assert.That(store.IsDifficultyUnlocked(6), Is.False);
            }
            finally { Remove(folder); }
        }

        [Test] public void V115_D02_AFormalClearOpensTheNextTierAndSurvivesARestart()
        {
            string folder = NewFolder();
            try
            {
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.NoteRun(Run("D1", phase: "Shop")), Is.True, "the hand record rises, no tier is cleared yet");
                Assert.That(store.HighestDifficultyCleared, Is.Zero);
                Assert.That(store.NoteRun(Run("D1")), Is.True); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(1));
                Assert.That(store.IsDifficultyUnlocked(2), Is.True); Assert.That(store.IsDifficultyUnlocked(3), Is.False);
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.HighestDifficultyCleared, Is.EqualTo(1)); Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(100)));
                Assert.That(again.NoteRun(Run("D1")), Is.False, "clearing the same tier again changes nothing");
                Assert.That(again.NoteRun(Run("D2")), Is.True); Assert.That(new FormalRecordStore(Record(folder)).HighestDifficultyCleared, Is.EqualTo(2));
                Assert.That(again.NoteRun(Run("D1")), Is.False, "a lower clear never lowers the record");
                Assert.That(new FormalRecordStore(Record(folder)).HighestDifficultyCleared, Is.EqualTo(2));
            }
            finally { Remove(folder); }
        }

        [Test] public void V115_D02_DebugRunsWorkspacesAndPracticeNeverUnlock()
        {
            string folder = NewFolder();
            try
            {
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.NoteRun(Run("D1", isDebug: true, debugWorkspace: true)), Is.False);
                Assert.That(store.NoteRun(Run("D1", debugWorkspace: true)), Is.False);
                Assert.That(store.NoteRun(Run("D1"), practice: true), Is.False);
                Assert.That(store.HighestDifficultyCleared, Is.Zero); Assert.That(File.Exists(Record(folder)), Is.False);
                Assert.That(store.NoteRun(Run("D9")), Is.True, "an unknown tier clears nothing (the hand record still counts)");
                Assert.That(store.HighestDifficultyCleared, Is.Zero);
            }
            finally { Remove(folder); }
        }

        [Test] public void V115_D03_AnOlderRecordFileKeepsItsHandRecordAndGainsTheTier()
        {
            string folder = NewFolder();
            try
            {
                File.WriteAllText(Record(folder), "{\"schema\":1,\"historicalHighestHandScore\":\"4321\"}\n", Utf8);
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(4321))); Assert.That(store.HighestDifficultyCleared, Is.Zero);
                Assert.That(store.NoteRun(Run("D1", highest: "10")), Is.True);
                string text = File.ReadAllText(Record(folder), Encoding.UTF8);
                Assert.That(FormalRecordStore.TryParseRecord(text, out var score, out int cleared), Is.True, text);
                Assert.That(score, Is.EqualTo(new BigInteger(4321)), "the hand record is kept"); Assert.That(cleared, Is.EqualTo(1));
                Assert.That(text, Does.Contain("\"schema\":1"), "other fields stay");
            }
            finally { Remove(folder); }
        }

        [Test] public void V115_D03_ADamagedTierFallsBackToTheBackupOrToTierOneWithoutThrowing()
        {
            foreach (string bad in new[] { "9", "-1", "\"2\"", "x", "1.5" })
            {
                string folder = NewFolder();
                try
                {
                    File.WriteAllText(Record(folder), "{\"historicalHighestHandScore\":\"50\",\"highestDifficultyCleared\":" + bad + "}", Utf8);
                    var store = new FormalRecordStore(Record(folder));
                    Assert.That(store.LastLoadIssue, Is.Not.Null, bad);
                    Assert.That(store.HighestDifficultyCleared, Is.Zero, bad); Assert.That(store.IsDifficultyUnlocked(1), Is.True, bad); Assert.That(store.IsDifficultyUnlocked(2), Is.False, bad);
                    File.WriteAllText(Record(folder) + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                    var fromBackup = new FormalRecordStore(Record(folder));
                    Assert.That(fromBackup.HighestDifficultyCleared, Is.EqualTo(3), bad); Assert.That(fromBackup.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(40)), bad);
                }
                finally { Remove(folder); }
            }
        }

        [TestCase("D1", 1)] [TestCase("D5", 5)] [TestCase("D0", 0)] [TestCase("D6", 0)] [TestCase("", 0)] [TestCase("d2", 0)] [TestCase("D12", 0)]
        public void V115_D02_TierNumbersComeFromTheDifficultyId(string id, int tier) => Assert.That(FormalRecordStore.DifficultyTier(id), Is.EqualTo(tier));
    }
}
