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

        // Independent review round 3, F07: damage anywhere in the file, not only in the tier's own value. The first case is the
        // reviewer's (the second comma of a sound record turned into a full stop); the others break the object elsewhere, give
        // a field twice (the last time under an escaped spelling of its name), or give the score in a form that is not a
        // canonical decimal string.
        [TestCase("{\"schema\":1,\"historicalHighestHandScore\":\"100\".\"highestDifficultyCleared\":4}")]
        [TestCase("{\"schema\":1 \"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\";\"highestDifficultyCleared\":4}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",,\"highestDifficultyCleared\":4}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4,}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\" 4}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4}}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4} x")]
        [TestCase("{\"historicalHighestHandScore:\"100\",\"highestDifficultyCleared\":4}")]
        [TestCase("{\"schema\":[1,2,\"highestDifficultyCleared\":4}")]
        [TestCase("{\"schema\":tru,\"highestDifficultyCleared\":4}")]
        [TestCase("{\"schema\":01,\"highestDifficultyCleared\":4}")]
        [TestCase("{\"note\":\"a\\q\",\"highestDifficultyCleared\":4}")]
        [TestCase("{\"highestDifficultyCleared\":4,\"highestDifficultyCleared\":5}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",\"historicalHighestHandScore\":\"9\",\"highestDifficultyCleared\":4}")]
        [TestCase("{\"historicalHighestHandScore\":100,\"highestDifficultyCleared\":4}")]
        [TestCase("{\"historicalHighestHandScore\":\"1\\u0030\",\"highestDifficultyCleared\":4}")]
        [TestCase("{\"highestDifficultyCleared\":2,\"highestDifficulty\\u0043leared\":5}")]
        public void V115_D03_AFileThatIsNotOneSoundObjectFallsBackToTheBackupOrToTierOne(string damaged)
        {
            string folder = NewFolder();
            try
            {
                Assert.That(FormalRecordStore.TryParseRecord(damaged, out _, out int read), Is.False, "parsed as tier " + read);
                File.WriteAllText(Record(folder), damaged, Utf8);
                FormalRecordStore store = null;
                Assert.DoesNotThrow(() => store = new FormalRecordStore(Record(folder)));
                Assert.That(store.LastLoadIssue, Is.Not.Null);
                Assert.That(store.HighestDifficultyCleared, Is.Zero); Assert.That(store.HistoricalHighestHandScore, Is.EqualTo(BigInteger.Zero));
                Assert.That(store.IsDifficultyUnlocked(1), Is.True); Assert.That(store.IsDifficultyUnlocked(2), Is.False); Assert.That(store.IsDifficultyUnlocked(5), Is.False);
                File.WriteAllText(Record(folder) + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                var fromBackup = new FormalRecordStore(Record(folder));
                Assert.That(fromBackup.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(fromBackup.IsDifficultyUnlocked(5), Is.False);
                // The next formal clear replaces the damaged file, which does not become the backup.
                Assert.That(fromBackup.NoteRun(Run("D4", highest: "10")), Is.True);
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(40)));
                Assert.That(File.ReadAllText(Record(folder) + ".backup", Encoding.UTF8), Does.Contain("\"highestDifficultyCleared\":3"));
            }
            finally { Remove(folder); }
        }

        // F07: a sound file in any JSON layout still reads, and a write keeps the members it does not know. Only the object's own
        // members count: the same names inside a nested object or a string are other data.
        [Test] public void V115_D03_AnySoundObjectReadsAndAWriteChangesOnlyItsOwnTwoMembers()
        {
            string folder = NewFolder();
            try
            {
                string sound = "﻿ {\n  \"notes\" : {\"highestDifficultyCleared\":5, \"list\":[1, -2.5e3, true, false, null, \"x\\\"y\\u00e9\"]},\n"
                    + "  \"highestDifficultyCleared\" : 2 ,\n  \"label\":\"\\\"highestDifficultyCleared\\\":5\",\n  \"historicalHighestHandScore\" : \"900\"\n}\n";
                Assert.That(FormalRecordStore.TryParseRecord(sound, out var score, out int tier), Is.True);
                Assert.That(score, Is.EqualTo(new BigInteger(900))); Assert.That(tier, Is.EqualTo(2));
                File.WriteAllText(Record(folder), sound, Utf8);
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.LastLoadIssue, Is.Null); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(2)); Assert.That(store.IsDifficultyUnlocked(4), Is.False);
                Assert.That(store.NoteRun(Run("D3", highest: "950")), Is.True);
                string text = File.ReadAllText(Record(folder), Encoding.UTF8);
                Assert.That(FormalRecordStore.TryParseRecord(text, out score, out tier), Is.True, text);
                Assert.That(score, Is.EqualTo(new BigInteger(950))); Assert.That(tier, Is.EqualTo(3));
                Assert.That(text, Does.Contain("{\"highestDifficultyCleared\":5, \"list\":[1, -2.5e3, true, false, null, \"x\\\"y\\u00e9\"]}"), "the nested object is kept as it was");
                Assert.That(text, Does.Contain("\"label\":\"\\\"highestDifficultyCleared\\\":5\""), "the string is kept as it was");
                Assert.That(text, Does.Contain("\"highestDifficultyCleared\" : 3 ,"), "the object's own tier changed in place");
                Assert.That(text, Does.Contain("\"historicalHighestHandScore\" : \"950\""), "the object's own score changed in place");
                // A nested tier alone is not the record's tier.
                Assert.That(FormalRecordStore.TryParseRecord("{\"notes\":{\"highestDifficultyCleared\":5}}", out _, out tier), Is.True);
                Assert.That(tier, Is.Zero);
                // A key is read by what it says: an escaped spelling of a field name is that field, and a write changes its value.
                string escaped = "{\"historicalHighestHand\\u0053core\":\"70\",\"highestDifficulty\\u0043leared\":4}";
                Assert.That(FormalRecordStore.TryParseRecord(escaped, out score, out tier), Is.True);
                Assert.That(score, Is.EqualTo(new BigInteger(70))); Assert.That(tier, Is.EqualTo(4));
                File.WriteAllText(Record(folder), escaped, Utf8);
                var spelled = new FormalRecordStore(Record(folder));
                Assert.That(spelled.LastLoadIssue, Is.Null); Assert.That(spelled.IsDifficultyUnlocked(5), Is.True);
                Assert.That(spelled.NoteRun(Run("D5", highest: "80")), Is.True);
                text = File.ReadAllText(Record(folder), Encoding.UTF8);
                Assert.That(text, Is.EqualTo("{\"historicalHighestHand\\u0053core\":\"80\",\"highestDifficulty\\u0043leared\":5}\n"), "both values changed in place, no member added");
            }
            finally { Remove(folder); }
        }

        [TestCase("D1", 1)] [TestCase("D5", 5)] [TestCase("D0", 0)] [TestCase("D6", 0)] [TestCase("", 0)] [TestCase("d2", 0)] [TestCase("D12", 0)]
        public void V115_D02_TierNumbersComeFromTheDifficultyId(string id, int tier) => Assert.That(FormalRecordStore.DifficultyTier(id), Is.EqualTo(tier));
    }
}
