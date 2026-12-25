using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
        // v1.1.6 (docs/specs/v116/RULES_DELTA.md 9.3-c; TEST_CHANGES 4, M2): a write makes the file "schema" 2 with a "sets"
        // member, every starting set with its tier and its endless table; here only the standard set has a tier.
        // v1.1.7 (docs/specs/v117/RULES_DELTA.md 4; T-108): the seven sets.
        private static string Sets(int stdTier) => "{\"std\":{\"highestDifficultyCleared\":" + stdTier + ",\"endless\":{}}"
            + string.Concat(new[] { "red", "elite", "ladder", "pairs", "gold", "oct" }.Select(id => ",\"" + id + "\":{\"highestDifficultyCleared\":0,\"endless\":{}}")) + "}";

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
                Assert.That(text, Does.Contain("\"schema\":2"), "the schema member is rewritten in place as 2 (v1.1.6, RULES_DELTA 9.3-c)");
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
                Assert.That(text, Is.EqualTo("{\"schema\":2,\"sets\":" + Sets(5) + ",\"historicalHighestHand\\u0053core\":\"80\",\"highestDifficulty\\u0043leared\":5}\n"), "both values changed in place; v1.1.6 adds schema and sets at the front (RULES_DELTA 9.3-c)");
            }
            finally { Remove(folder); }
        }

        // Independent review round 4, F09 (evidence/v115/review/round4-b8b8d2e2.md): a file is read as strict UTF-8, and only
        // JSON's own whitespace (space, tab, line feed, carriage return) may stand around the object. The reviewer's two files
        // (the closing line feed turned into a form feed; one byte of a string member turned into FF) read as tier 4, and a
        // formal clear then rotated them over a sound backup. The others: other whitespace that string.Trim took away, bytes
        // that are not UTF-8 (overlong, cut short, an encoded surrogate) and a second byte-order mark.
        private const string Tier4 = "{\"highestDifficultyCleared\":4,\"historicalHighestHandScore\":\"100\"}";
        private static byte[] Bytes(params object[] parts) => parts.SelectMany(p => p is string text ? Utf8.GetBytes(text) : (byte[])p).ToArray();
        private const string NoteOpen = "{\"highestDifficultyCleared\":4,\"note\":\"a";
        private static readonly Dictionary<string, byte[]> BrokenFiles = new Dictionary<string, byte[]> {
            ["form feed after"] = Bytes(Tier4, new byte[] { 0x0C }),
            ["vertical tab after"] = Bytes(Tier4, new byte[] { 0x0B }),
            ["no-break space after"] = Bytes(Tier4, new byte[] { 0xC2, 0xA0 }),
            ["line separator after"] = Bytes(Tier4, new byte[] { 0xE2, 0x80, 0xA8 }),
            ["NUL after"] = Bytes(Tier4, new byte[] { 0x00 }),
            ["form feed before"] = Bytes(new byte[] { 0x0C }, Tier4),
            ["ideographic space before"] = Bytes(new byte[] { 0xE3, 0x80, 0x80 }, Tier4),
            ["two byte-order marks"] = Bytes(new byte[] { 0xEF, 0xBB, 0xBF, 0xEF, 0xBB, 0xBF }, Tier4),
            ["FF in a string"] = Bytes(NoteOpen, new byte[] { 0xFF }, "c\"}"),
            ["overlong pair in a string"] = Bytes(NoteOpen, new byte[] { 0xC0, 0xAF }, "c\"}"),
            ["cut sequence in a string"] = Bytes(NoteOpen, new byte[] { 0xE4, 0xB8 }, "\"}"),
            ["encoded surrogate in a string"] = Bytes(NoteOpen, new byte[] { 0xED, 0xA0, 0x80 }, "c\"}"),
        };

        [TestCase("form feed after")] [TestCase("vertical tab after")] [TestCase("no-break space after")] [TestCase("line separator after")]
        [TestCase("NUL after")] [TestCase("form feed before")] [TestCase("ideographic space before")] [TestCase("two byte-order marks")]
        [TestCase("FF in a string")] [TestCase("overlong pair in a string")] [TestCase("cut sequence in a string")] [TestCase("encoded surrogate in a string")]
        public void V115_D03_ABrokenByteOrForeignWhitespaceIsDamageAndNeverReplacesTheBackup(string kind)
        {
            string folder = NewFolder();
            try
            {
                byte[] damaged = BrokenFiles[kind];
                File.WriteAllBytes(Record(folder), damaged);
                FormalRecordStore store = null;
                Assert.DoesNotThrow(() => store = new FormalRecordStore(Record(folder)));
                Assert.That(store.LastLoadIssue, Is.Not.Null);
                Assert.That(store.HighestDifficultyCleared, Is.Zero); Assert.That(store.IsDifficultyUnlocked(2), Is.False); Assert.That(store.IsDifficultyUnlocked(5), Is.False);
                File.WriteAllText(Record(folder) + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                byte[] backup = File.ReadAllBytes(Record(folder) + ".backup");
                var fromBackup = new FormalRecordStore(Record(folder));
                Assert.That(fromBackup.LastLoadIssue, Is.Not.Null); Assert.That(fromBackup.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(fromBackup.IsDifficultyUnlocked(5), Is.False);
                // The reviewer's sequence: a formal clear of tier 4 with a hand of 501.
                Assert.That(fromBackup.NoteRun(Run("D4", highest: "501")), Is.True);
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(Record(folder) + ".backup"), "the damaged file never becomes the backup");
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(501)));
            }
            finally { Remove(folder); }
        }

        // F09, the reviewer's second case: the damaged file had fallen back to a sound backup, and a formal clear that raised
        // nothing left the damaged file in place, so every later start reported damage again. The next formal note now writes
        // the record even when nothing rises; practice and debug runs still write nothing.
        [Test] public void V115_D03_TheNextFormalNoteRepairsADamagedFileEvenWhenNothingRises()
        {
            string folder = NewFolder();
            try
            {
                byte[] damaged = Utf8.GetBytes("{\"schema\":1,\"historicalHighestHandScore\":\"100\".\"highestDifficultyCleared\":4}");
                File.WriteAllBytes(Record(folder), damaged);
                File.WriteAllText(Record(folder) + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                byte[] backup = File.ReadAllBytes(Record(folder) + ".backup");
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.LastLoadIssue, Is.Not.Null); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(store.PendingWrite, Is.True);
                Assert.That(store.NoteRun(Run("D2", highest: "30"), practice: true), Is.False);
                Assert.That(store.NoteRun(Run("D2", highest: "30", isDebug: true)), Is.False);
                Assert.That(store.NoteRun(Run("D2", highest: "30", debugWorkspace: true)), Is.False);
                CollectionAssert.AreEqual(damaged, File.ReadAllBytes(Record(folder)), "practice and debug runs write nothing");
                Assert.That(store.NoteRun(Run("D2", highest: "30")), Is.False, "a clear of a lower tier raises nothing");
                Assert.That(store.PendingWrite, Is.False);
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.LastLoadIssue, Is.Null, "the damaged file was replaced"); Assert.That(again.PendingWrite, Is.False);
                Assert.That(again.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(40)));
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(Record(folder) + ".backup"), "the sound backup is kept");
                // A formal run that has not ended writes it too, and so does a missing file read from its backup.
                File.WriteAllBytes(Record(folder), damaged);
                var playing = new FormalRecordStore(Record(folder));
                Assert.That(playing.NoteRun(Run("D1", phase: "Selecting", highest: "0")), Is.False);
                Assert.That(new FormalRecordStore(Record(folder)).LastLoadIssue, Is.Null);
                File.Delete(Record(folder));
                var missing = new FormalRecordStore(Record(folder));
                Assert.That(missing.LastLoadIssue, Is.Null); Assert.That(missing.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(missing.PendingWrite, Is.True);
                Assert.That(missing.NoteRun(Run("D1", phase: "Selecting", highest: "0")), Is.False);
                var rebuilt = new FormalRecordStore(Record(folder));
                Assert.That(File.Exists(Record(folder)), Is.True); Assert.That(rebuilt.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(rebuilt.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(40)));
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(Record(folder) + ".backup"));
            }
            finally { Remove(folder); }
        }

        // F09: a file is judged again when it is written. A sound file damaged after the load is replaced, but it does not become
        // the backup either.
        [Test] public void V115_D03_AFileDamagedAfterTheLoadDoesNotBecomeTheBackup()
        {
            string folder = NewFolder();
            try
            {
                File.WriteAllText(Record(folder), "{\"historicalHighestHandScore\":\"10\",\"highestDifficultyCleared\":2}", Utf8);
                File.WriteAllText(Record(folder) + ".backup", "{\"historicalHighestHandScore\":\"5\",\"highestDifficultyCleared\":1}", Utf8);
                byte[] backup = File.ReadAllBytes(Record(folder) + ".backup");
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.LastLoadIssue, Is.Null); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(2));
                File.WriteAllBytes(Record(folder), Bytes("{\"highestDifficultyCleared\":5,\"note\":\"a", new byte[] { 0xFF }, "\"}"));
                Assert.That(store.NoteRun(Run("D3", highest: "20")), Is.True);
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(Record(folder) + ".backup"));
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(20)));
            }
            finally { Remove(folder); }
        }

        // F09, found by a coordinator's adversarial pass before the next freeze: a write never lowers a record. A sound file that
        // could not be read at the load (here it is held open) fell back to the lower backup, and the next formal note wrote the
        // backup's values over it and rotated it into the backup, so the higher record was lost at the write after that.
        [Test] public void V115_D03_AFileThatCouldNotBeReadIsNeverWrittenLower()
        {
            string folder = NewFolder();
            try
            {
                File.WriteAllText(Record(folder), "{\"historicalHighestHandScore\":\"500\",\"highestDifficultyCleared\":4}", Utf8);
                File.WriteAllText(Record(folder) + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                FormalRecordStore store;
                using (new FileStream(Record(folder), FileMode.Open, FileAccess.Read, FileShare.None)) store = new FormalRecordStore(Record(folder));
                Assert.That(store.LastLoadIssue, Is.Not.Null, "the file was held open"); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(3));
                Assert.That(store.NoteRun(Run("D2", highest: "10")), Is.False);
                Assert.That(store.ClearedByLastNote, Is.Zero, "a tier 2 clear opened nothing");
                Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(store.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(500)));
                Assert.That(store.IsDifficultyUnlocked(5), Is.True, "the record found in the file counts at once");
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(500)));
                Assert.That(again.NoteRun(Run("D1", highest: "20")), Is.False);
                Assert.That(new FormalRecordStore(Record(folder)).HighestDifficultyCleared, Is.EqualTo(4), "still 4 after a further write");
                Assert.That(FormalRecordStore.TryParseRecord(File.ReadAllText(Record(folder) + ".backup", Encoding.UTF8), out var backup, out int backupTier), Is.True);
                Assert.That(backupTier, Is.EqualTo(4)); Assert.That(backup, Is.EqualTo(new BigInteger(500)));
                // A clear of a tier the file already held is not this run's opening either.
                File.WriteAllText(Record(folder), "{\"historicalHighestHandScore\":\"500\",\"highestDifficultyCleared\":5}", Utf8);
                Assert.That(again.NoteRun(Run("D5", highest: "20")), Is.True, "the store's own record rose from 4 to 5");
                Assert.That(again.ClearedByLastNote, Is.Zero, "but the file already held tier 5"); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(5));
                var fresh = new FormalRecordStore(Path.Combine(folder, "other.json"));
                Assert.That(fresh.NoteRun(Run("D1", highest: "20")), Is.True); Assert.That(fresh.ClearedByLastNote, Is.EqualTo(1), "a first clear opens tier 2");
            }
            finally { Remove(folder); }
        }

        // F09: when the file is damaged and the sound backup supplies the record, the repair starts from the backup's text, so
        // members this version does not know survive. A file far larger than a record is damage, not read into memory.
        [Test] public void V115_D03_ARepairKeepsTheBackupsOtherMembersAndAHugeFileIsDamage()
        {
            string folder = NewFolder();
            try
            {
                File.WriteAllBytes(Record(folder), Bytes(Tier4, new byte[] { 0x0C }));
                File.WriteAllText(Record(folder) + ".backup", "{\"keep\":\"me\",\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                string text = File.ReadAllText(Record(folder), Encoding.UTF8);
                Assert.That(text, Is.EqualTo("{\"schema\":2,\"sets\":" + Sets(3) + ",\"keep\":\"me\",\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}\n"), "v1.1.6 adds schema and sets (RULES_DELTA 9.3-c)");
                string huge = "{\"pad\":\"" + new string('x', (1 << 20) + 16) + "\",\"highestDifficultyCleared\":4}";
                File.WriteAllText(Record(folder), huge, Utf8);
                var big = new FormalRecordStore(Record(folder));
                Assert.That(big.LastLoadIssue, Is.Not.Null); Assert.That(big.HighestDifficultyCleared, Is.EqualTo(3), "the backup is read instead");
                Assert.That(FormalRecordStore.TryParseRecord(huge, out _, out int parsed), Is.True, "the text itself is sound JSON");
                Assert.That(parsed, Is.EqualTo(4));
            }
            finally { Remove(folder); }
        }

        // F09: sound files still read without a complaint: JSON whitespace of every kind around the object, one byte-order mark,
        // and text in other scripts inside a string.
        [Test] public void V115_D03_ASoundFileInAnyEncodingDetailReadsWithoutAComplaint()
        {
            string folder = NewFolder();
            try
            {
                foreach (byte[] sound in new[] {
                    Bytes("\r\n\t {\"note\":\"中文 é ✓ \\u2028\",\"highestDifficultyCleared\":2}\r\n\t "),
                    Bytes(new byte[] { 0xEF, 0xBB, 0xBF }, "{\"highestDifficultyCleared\":2}"),
                    Bytes(new byte[] { 0xEF, 0xBB, 0xBF }, " \n{\"highestDifficultyCleared\":2}\n") })
                {
                    File.WriteAllBytes(Record(folder), sound);
                    var store = new FormalRecordStore(Record(folder));
                    Assert.That(store.LastLoadIssue, Is.Null, Utf8.GetString(sound)); Assert.That(store.PendingWrite, Is.False);
                    Assert.That(store.HighestDifficultyCleared, Is.EqualTo(2));
                    Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False, "nothing rises, so nothing is written");
                    CollectionAssert.AreEqual(sound, File.ReadAllBytes(Record(folder)));
                }
            }
            finally { Remove(folder); }
        }

        // Review round 5, F11: the reviewer held the file open for reading while sharing writes and deletes, so the game could
        // not read it but could replace it. The load fell back to the lower backup, and the next formal note replaced the
        // unread file with the backup's values. A file that cannot be read is never replaced; the write waits until it can be
        // read and then takes the higher of the two. The same holds for the backup standing in for a damaged file.
        [Test] public void V115_D03_AFileHeldOpenThroughTheWriteIsNeverReplaced()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, "{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4}", Utf8);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                byte[] main = File.ReadAllBytes(path), backup = File.ReadAllBytes(path + ".backup");
                FormalRecordStore store;
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Write | FileShare.Delete))
                {
                    store = new FormalRecordStore(path);
                    Assert.That(store.LastLoadIssue, Is.Not.Null); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(3));
                    Assert.That(store.NoteRun(Run("D2", highest: "30")), Is.False, "the reviewer's lower clear");
                    Assert.That(store.PendingWrite, Is.True); Assert.That(store.LastWriteIssue, Is.Not.Null);
                    Assert.That(store.NoteRun(Run("D4", highest: "60")), Is.True, "a clear of tier 4 still counts in memory");
                    Assert.That(store.PendingWrite, Is.True);
                    CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"));
                }
                CollectionAssert.AreEqual(main, File.ReadAllBytes(path), "the file held open was not replaced");
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False, "once the file can be read, the waiting write is made");
                Assert.That(store.PendingWrite, Is.False); Assert.That(store.LastWriteIssue, Is.Null);
                Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(store.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(100)));
                var again = new FormalRecordStore(path);
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(4));
                Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(100))); Assert.That(again.IsDifficultyUnlocked(5), Is.True);

                // The main file is damaged and the backup a load would read instead is held open: neither is written.
                byte[] damaged = Utf8.GetBytes("{");
                File.WriteAllBytes(path, damaged);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                backup = File.ReadAllBytes(path + ".backup");
                FormalRecordStore blind;
                using (new FileStream(path + ".backup", FileMode.Open, FileAccess.Read, FileShare.Write | FileShare.Delete))
                {
                    blind = new FormalRecordStore(path);
                    Assert.That(blind.HighestDifficultyCleared, Is.Zero, "neither file could be read");
                    Assert.That(blind.NoteRun(Run("D1", highest: "10")), Is.True);
                    Assert.That(blind.PendingWrite, Is.True); Assert.That(blind.LastWriteIssue, Is.Not.Null);
                    CollectionAssert.AreEqual(damaged, File.ReadAllBytes(path), "a tier 1 record is not written over what the backup holds");
                }
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"));
                Assert.That(blind.NoteRun(Run("D1", highest: "0")), Is.False);
                Assert.That(blind.PendingWrite, Is.False);
                var repaired = new FormalRecordStore(path);
                Assert.That(repaired.LastLoadIssue, Is.Null); Assert.That(repaired.HighestDifficultyCleared, Is.EqualTo(3));
                Assert.That(repaired.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(40)));
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"));
            }
            finally { Remove(folder); }
        }

        // Review round 5, F12: a sound record of exactly 1 MiB (the largest a load accepts) without a closing line feed. A write
        // added the line feed, so the file grew past the limit and the next load fell back to the backup, losing the tier and
        // the score just written. The same happens when the score gains a digit. A write that would pass the limit writes the
        // record alone; the file it replaced becomes the backup and still reads.
        [TestCase(0, "501")]
        [TestCase(1, "1000")]
        public void V115_D03_AWriteNeverMakesAFileTheNextLoadRejects(int under, string score)
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                const string head = "{\"highestDifficultyCleared\":4,\"historicalHighestHandScore\":\"100\",\"pad\":\"", tail = "\"}";
                string full = head + new string('x', (1 << 20) - under - Utf8.GetByteCount(head) - Utf8.GetByteCount(tail)) + tail;
                Assert.That(Utf8.GetByteCount(full), Is.EqualTo((1 << 20) - under));
                File.WriteAllText(path, full, Utf8);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Null, "a sound file up to 1 MiB reads"); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4));
                Assert.That(store.NoteRun(Run("D5", highest: score)), Is.True);
                Assert.That(store.LastWriteIssue, Is.Null);
                Assert.That(new FileInfo(path).Length, Is.LessThanOrEqualTo(1 << 20));
                Assert.That(File.ReadAllText(path, Encoding.UTF8), Is.EqualTo("{\"schema\":2,\"historicalHighestHandScore\":\"" + score + "\",\"highestDifficultyCleared\":5,\"sets\":" + Sets(5) + "}\n"), "the record alone, v1.1.6 schema 2 (RULES_DELTA 9.3-c)");
                var again = new FormalRecordStore(path);
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(5));
                Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(BigInteger.Parse(score)));
                Assert.That(File.ReadAllText(path + ".backup", Encoding.UTF8), Is.EqualTo(full), "the file it replaced is the backup");
            }
            finally { Remove(folder); }
        }

        // Review round 5, F13: the reviewer cut the main file to "{" while the game ran, then cleared a lower tier. Nothing rose
        // and no write was pending, so the damaged file stayed, and the next start fell back to the lower backup: tier 5 was
        // locked again. Every formal note now looks at the file, so a file damaged, removed or lowered after the load is written
        // again at once. Practice and debug runs still write nothing; a damaged or missing file does not become the backup.
        [TestCase("cut to one brace")] [TestCase("a broken byte")] [TestCase("removed")] [TestCase("a lower sound record")]
        public void V115_D03_AFileSpoiledAfterTheLoadIsWrittenAgainAtTheNextFormalNote(string spoil)
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, "{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4}", Utf8);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                byte[] backup = File.ReadAllBytes(path + ".backup");
                var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Null); Assert.That(store.PendingWrite, Is.False); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4));
                if (spoil == "cut to one brace") File.WriteAllText(path, "{", Utf8);
                else if (spoil == "a broken byte") File.WriteAllBytes(path, Bytes(NoteOpen, new byte[] { 0xFF }, "c\"}"));
                else if (spoil == "removed") File.Delete(path);
                else File.WriteAllText(path, "{\"historicalHighestHandScore\":\"5\",\"highestDifficultyCleared\":1}", Utf8);
                byte[] spoiled = File.Exists(path) ? File.ReadAllBytes(path) : null;
                Assert.That(store.NoteRun(Run("D2", highest: "30"), practice: true), Is.False);
                Assert.That(store.NoteRun(Run("D2", highest: "30", isDebug: true)), Is.False);
                Assert.That(store.NoteRun(Run("D2", highest: "30", debugWorkspace: true)), Is.False);
                if (spoiled == null) Assert.That(File.Exists(path), Is.False, "practice and debug runs write nothing");
                else CollectionAssert.AreEqual(spoiled, File.ReadAllBytes(path), "practice and debug runs write nothing");
                Assert.That(store.NoteRun(Run("D2", highest: "30")), Is.False, "the reviewer's lower clear raises nothing");
                Assert.That(store.LastWriteIssue, Is.Null); Assert.That(store.PendingWrite, Is.False);
                var again = new FormalRecordStore(path);
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(4));
                Assert.That(again.HistoricalHighestHandScore, Is.EqualTo(new BigInteger(100))); Assert.That(again.IsDifficultyUnlocked(5), Is.True);
                if (spoil != "a lower sound record") CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"), "a damaged or missing file is not the backup");
                // The file holds the record again, so the next note writes nothing.
                byte[] written = File.ReadAllBytes(path), rotated = File.ReadAllBytes(path + ".backup");
                Assert.That(again.NoteRun(Run("D1", highest: "0")), Is.False);
                CollectionAssert.AreEqual(written, File.ReadAllBytes(path)); CollectionAssert.AreEqual(rotated, File.ReadAllBytes(path + ".backup"));
            }
            finally { Remove(folder); }
        }

        // Review round 5, the coordinator's adversarial pass: legal JSON nested 32 deep or more read as damage (the reader stopped
        // at depth 32), so the next formal note wrote the backup's lower record over a sound file. A sound file nests as deep as
        // its size allows; a deep member that is not closed is still damage.
        [TestCase("arrays", 32)] [TestCase("arrays", 1000)] [TestCase("arrays", 100000)]
        [TestCase("objects", 32)] [TestCase("objects", 1000)] [TestCase("objects", 100000)]
        public void V115_D03_DeeplyNestedLegalJsonReadsAndIsNeverWrittenLower(string kind, int depth)
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                string open = kind == "arrays" ? "[" : "{\"k\":", close = kind == "arrays" ? "]" : "}";
                string deep = string.Concat(Enumerable.Repeat(open, depth)) + "1" + string.Concat(Enumerable.Repeat(close, depth));
                string sound = "{\"n\":" + deep + ",\"historicalHighestHandScore\":\"999\",\"highestDifficultyCleared\":5}";
                File.WriteAllText(path, sound, Utf8);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"20\",\"highestDifficultyCleared\":2}", Utf8);
                byte[] main = File.ReadAllBytes(path), backup = File.ReadAllBytes(path + ".backup");
                var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Null); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(5));
                Assert.That(store.HistoricalHighestHandScoreText, Is.EqualTo("999")); Assert.That(store.PendingWrite, Is.False);
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                CollectionAssert.AreEqual(main, File.ReadAllBytes(path), "a sound file is not rewritten"); CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"));
                Assert.That(FormalRecordStore.TryParseRecord(sound, out _, out int tier), Is.True); Assert.That(tier, Is.EqualTo(5));
                string unclosed = "{\"n\":" + deep.Substring(0, deep.Length - 1) + ",\"highestDifficultyCleared\":5}";
                Assert.That(FormalRecordStore.TryParseRecord(unclosed, out _, out _), Is.False, "a member left open is damage");
                File.WriteAllText(path, unclosed, Utf8);
                var broken = new FormalRecordStore(path);
                Assert.That(broken.LastLoadIssue, Is.Not.Null); Assert.That(broken.HighestDifficultyCleared, Is.EqualTo(2), "the backup is read instead");
            }
            finally { Remove(folder); }
        }

        // Review round 5, the coordinator's adversarial pass: F12 wrote the record alone when the file would pass 1 MiB, but a
        // score of a million digits does not fit even alone, and that file was written and then rejected by the next load. A
        // record that cannot fit is not written: the file keeps what it holds, and the write is reported as failed.
        [Test] public void V115_D03_ARecordTooLargeToWriteLeavesTheFileAsItIs()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, "{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":4}", Utf8);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                byte[] main = File.ReadAllBytes(path), backup = File.ReadAllBytes(path + ".backup");
                string huge = "1" + new string('0', (1 << 20) + 16);
                var store = new FormalRecordStore(path);
                Assert.That(store.NoteRun(Run("D5", highest: huge)), Is.True, "the record rises in memory");
                Assert.That(store.HistoricalHighestHandScoreText, Is.EqualTo(huge));
                Assert.That(store.LastWriteIssue, Is.Not.Null); Assert.That(store.PendingWrite, Is.True);
                CollectionAssert.AreEqual(main, File.ReadAllBytes(path)); CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"));
                Assert.That(File.Exists(path + ".tmp"), Is.False, "nothing was written");
                var again = new FormalRecordStore(path);
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(again.HistoricalHighestHandScoreText, Is.EqualTo("100"));
            }
            finally { Remove(folder); }
        }

        // Review round 5, the coordinator's adversarial pass: a file held by another program while the store was made read as
        // the backup or as nothing, and stayed so until the next formal command, so the new-run panel kept tiers locked. The
        // store looks again when asked (the game asks each time it reads the record) and takes in what the file holds once it
        // can be read; that writes nothing.
        [Test] public void V115_D03_AFileHeldAtTheLoadIsReadAgainOnceItCanBe()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, "{\"historicalHighestHandScore\":\"900\",\"highestDifficultyCleared\":5}", Utf8);
                byte[] main = File.ReadAllBytes(path);
                FormalRecordStore store;
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    store = new FormalRecordStore(path);
                    Assert.That(store.ReadBlocked, Is.True); Assert.That(store.HighestDifficultyCleared, Is.Zero); Assert.That(store.IsDifficultyUnlocked(2), Is.False);
                    store.Recheck();
                    Assert.That(store.ReadBlocked, Is.True, "still held"); Assert.That(store.HighestDifficultyCleared, Is.Zero);
                }
                store.Recheck();
                Assert.That(store.ReadBlocked, Is.False); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(5)); Assert.That(store.IsDifficultyUnlocked(5), Is.True);
                Assert.That(store.HistoricalHighestHandScoreText, Is.EqualTo("900")); Assert.That(store.PendingWrite, Is.False, "the file holds the record");
                CollectionAssert.AreEqual(main, File.ReadAllBytes(path)); Assert.That(File.Exists(path + ".backup"), Is.False, "nothing was written");
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                CollectionAssert.AreEqual(main, File.ReadAllBytes(path));

                // A damaged file whose backup was held: the backup is read once it can be, and the next formal note repairs the file.
                File.WriteAllText(path, "{", Utf8);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":3}", Utf8);
                byte[] backup = File.ReadAllBytes(path + ".backup");
                FormalRecordStore damaged;
                using (new FileStream(path + ".backup", FileMode.Open, FileAccess.Read, FileShare.None)) damaged = new FormalRecordStore(path);
                Assert.That(damaged.ReadBlocked, Is.True); Assert.That(damaged.HighestDifficultyCleared, Is.Zero);
                damaged.Recheck();
                Assert.That(damaged.ReadBlocked, Is.False); Assert.That(damaged.HighestDifficultyCleared, Is.EqualTo(3)); Assert.That(damaged.PendingWrite, Is.True);
                Assert.That(damaged.NoteRun(Run("D1", highest: "0")), Is.False);
                var repaired = new FormalRecordStore(path);
                Assert.That(repaired.LastLoadIssue, Is.Null); Assert.That(repaired.HighestDifficultyCleared, Is.EqualTo(3));
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"));
            }
            finally { Remove(folder); }
        }

        // Review round 5, the coordinator's adversarial pass: since F13 every formal note looks at the file, and it parsed the
        // score as a number each time; on Mono a sound file with a 100,000-digit score took 15 seconds per command. The score is
        // now read and compared as text, so a long score costs no more per note than its bytes.
        [Test] public void V115_D03_ALongScoreCostsNoParseOnEveryNote()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                string score = "7" + new string('3', 300000);
                File.WriteAllText(path, "{\"historicalHighestHandScore\":\"" + score + "\",\"highestDifficultyCleared\":3}", Utf8);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var store = new FormalRecordStore(path);
                for (int n = 0; n < 20; n++) Assert.That(store.NoteRun(Run("D1", highest: "50")), Is.False);
                watch.Stop();
                Assert.That(store.HistoricalHighestHandScoreText, Is.EqualTo(score)); Assert.That(store.HighestDifficultyCleared, Is.EqualTo(3));
                Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(10), "a load and 20 notes parse no number");
            }
            finally { Remove(folder); }
        }

        private const string Tier3 = "{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":3}";
        /// <summary>
        /// Another copy of the game holding the record's lock as the game takes it since review round 7 (F19): the lock file
        /// open for reading and writing, shared, with its first byte locked.
        /// </summary>
#pragma warning disable CA1416 // FileStream.Lock: the game's Mono has it on every platform; these tests run on Windows.
        private sealed class OtherCopy : IDisposable
        {
            private readonly FileStream file;
            public OtherCopy(string path) { file = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite); file.Lock(0, 1); }
            public void Dispose() { file.Unlock(0, 1); file.Dispose(); }
        }
#pragma warning restore CA1416
        private static IDisposable HoldLock(string path) => new OtherCopy(path);

        // Review round 6 F15: two stores of one record (two copies of the game, or two stores in one process) wrote at the same
        // time; each read the file, merged and replaced it, so the later replace put back a tier the other had just written and
        // neither saw a failure. A write now holds the record's lock file from its read to its replace. Here the test is the
        // other copy: it holds the lock while it writes tier 5, and the store's own clear of tier 4 waits for it and keeps the 5.
        [Test] public void V115_D03_AWriteWaitsWhileAnotherCopyIsWritingAndKeepsWhatItWrote()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, Tier3, Utf8);
                byte[] before = File.ReadAllBytes(path);
                var store = new FormalRecordStore(path);
                bool rose = false; Exception failure = null;
                var writer = new System.Threading.Thread(() => { try { rose = store.NoteRun(Run("D4", highest: "501")); } catch (Exception e) { failure = e; } });
                using (HoldLock(path))
                {
                    writer.Start();
                    System.Threading.Thread.Sleep(300);
                    Assert.That(writer.IsAlive, Is.True, "the note waits for the other copy's write");
                    CollectionAssert.AreEqual(before, File.ReadAllBytes(path), "nothing is written while the other copy writes");
                    File.WriteAllText(path, "{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":5}", Utf8);
                }
                Assert.That(writer.Join(10000), Is.True, "the note goes on once the other copy is done");
                Assert.That(failure, Is.Null); Assert.That(rose, Is.True);
                Assert.That(store.PendingWrite, Is.False); Assert.That(store.LastWriteIssue, Is.Null);
                Assert.That(store.HighestDifficultyCleared, Is.EqualTo(5)); Assert.That(store.ClearedByLastNote, Is.Zero, "the other copy had opened more, so this run opened nothing new");
                var reread = new FormalRecordStore(path);
                Assert.That(reread.HighestDifficultyCleared, Is.EqualTo(5), "the other copy's tier survives the write");
                Assert.That(reread.HistoricalHighestHandScoreText, Is.EqualTo("501"));
                using (HoldLock(path)) { } // the store has let the lock go
            }
            finally { Remove(folder); }
        }

        // Review round 6 F15: a lock another copy keeps past the wait is a write that could not be done: it is reported and
        // done at the next formal note, like any failed write, and the file is not touched meanwhile. The coordinator's
        // adversarial pass: a copy that hung while holding the lock cost two seconds on every command; after one wait runs
        // out, the next notes try once without waiting until the lock is had again.
        [Test] public void V115_D03_AWriteThatCannotTakeTheLockIsReportedAndDoneAtTheNextNote()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, Tier3, Utf8);
                byte[] before = File.ReadAllBytes(path);
                var store = new FormalRecordStore(path);
                using (HoldLock(path))
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    Assert.That(store.NoteRun(Run("D4", highest: "501")), Is.True);
                    Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(10), "the wait is bounded");
                    Assert.That(store.PendingWrite, Is.True); Assert.That(store.LastWriteIssue, Does.Contain("another copy"));
                    Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4), "the clear counts in this run");
                    CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
                    watch.Restart();
                    Assert.That(store.NoteRun(Run("D5", highest: "600")), Is.True);
                    Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(1), "the next note does not wait again");
                    Assert.That(store.PendingWrite, Is.True); Assert.That(store.LastWriteIssue, Does.Contain("another copy"));
                    CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
                }
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                Assert.That(store.PendingWrite, Is.False); Assert.That(store.LastWriteIssue, Is.Null);
                var reread = new FormalRecordStore(path);
                Assert.That((reread.HighestDifficultyCleared, reread.HistoricalHighestHandScoreText), Is.EqualTo((5, "600")));
                using (HoldLock(path)) { }
            }
            finally { Remove(folder); }
        }

        // Review round 6, the coordinator's adversarial pass: a lock file left read-only, or a folder by that name, made every
        // write fail for good, and round 6 then wrote without the lock. Review round 7 F19: two copies writing past a lock that
        // could not be used put back each other's values, and both said they had written. A read-only lock file is made writable
        // and serves as the lock; a lock that cannot be used at all is a failed write: reported (LastWriteIssue, and LastLockIssue
        // with the reason), pending, the file untouched, and done at the first note after the lock can be used again.
        [TestCase("read-only")] [TestCase("a folder")]
        public void V115_D03_ALockFileThatCannotBeUsedIsNeverWrittenPast(string kind)
        {
            string folder = NewFolder();
            string path = Record(folder), lockPath = Record(folder) + ".lock";
            try
            {
                File.WriteAllText(path, Tier3, Utf8);
                byte[] before = File.ReadAllBytes(path);
                if (kind == "a folder") Directory.CreateDirectory(lockPath);
                else { File.WriteAllText(lockPath, ""); File.SetAttributes(lockPath, FileAttributes.ReadOnly); }
                var store = new FormalRecordStore(path);
                Assert.That(store.NoteRun(Run("D4", highest: "501")), Is.True);
                Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4), "the clear counts in this run");
                if (kind == "read-only")
                {
                    Assert.That((store.PendingWrite, store.LastWriteIssue, store.LastLockIssue), Is.EqualTo((false, (string)null, (string)null)));
                    Assert.That(File.GetAttributes(lockPath) & FileAttributes.ReadOnly, Is.EqualTo((FileAttributes)0), "the lock file was made writable");
                    var reread = new FormalRecordStore(path);
                    Assert.That((reread.HighestDifficultyCleared, reread.HistoricalHighestHandScoreText), Is.EqualTo((4, "501")));
                    using (HoldLock(path))
                    {
                        Assert.That(store.NoteRun(Run("D5", highest: "600")), Is.True);
                        Assert.That(store.PendingWrite, Is.True, "the lock keeps two writers apart");
                    }
                    return;
                }
                Assert.That(store.PendingWrite, Is.True); Assert.That(store.LastWriteIssue, Does.Contain("lock"));
                Assert.That(store.LastLockIssue, Is.Not.Null.And.Not.Empty);
                CollectionAssert.AreEqual(before, File.ReadAllBytes(path), "nothing is written without the lock");
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                Assert.That(store.PendingWrite, Is.True, "still not written while the lock cannot be used");
                CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
                Directory.Delete(lockPath);
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                Assert.That((store.PendingWrite, store.LastWriteIssue, store.LastLockIssue), Is.EqualTo((false, (string)null, (string)null)));
                var after = new FormalRecordStore(path);
                Assert.That((after.HighestDifficultyCleared, after.HistoricalHighestHandScoreText), Is.EqualTo((4, "501")));
            }
            finally
            {
                if (File.Exists(lockPath)) File.SetAttributes(lockPath, FileAttributes.Normal);
                Remove(folder);
            }
        }

        // Review round 7 F19: a program that holds the lock file open without sharing (not the game's way of locking) keeps the
        // store out as well; the write waits, is reported when the wait runs out, and is done once the file is let go.
        [Test] public void V115_D03_ALockFileHeldOpenWithoutSharingIsWaitedFor()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, Tier3, Utf8);
                byte[] before = File.ReadAllBytes(path);
                var store = new FormalRecordStore(path);
                using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.That(store.NoteRun(Run("D4", highest: "501")), Is.True);
                    Assert.That(store.PendingWrite, Is.True); Assert.That(store.LastWriteIssue, Does.Contain("another copy"));
                    CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
                }
                Assert.That(store.NoteRun(Run("D1", highest: "0")), Is.False);
                Assert.That((store.PendingWrite, store.LastWriteIssue), Is.EqualTo((false, (string)null)));
                var reread = new FormalRecordStore(path);
                Assert.That((reread.HighestDifficultyCleared, reread.HistoricalHighestHandScoreText), Is.EqualTo((4, "501")));
            }
            finally { Remove(folder); }
        }

        // Review round 6 F15: a load while another copy is between taking its old file away and putting its new one in read the
        // older backup. A load waits while the lock is held (it never creates the lock file), and no longer than the wait.
        [Test] public void V115_D03_ALoadWaitsWhileAnotherCopyIsWriting()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path + ".backup", "{\"historicalHighestHandScore\":\"40\",\"highestDifficultyCleared\":2}", Utf8);
                FormalRecordStore loaded = null; Exception failure = null;
                var reader = new System.Threading.Thread(() => { try { loaded = new FormalRecordStore(path); } catch (Exception e) { failure = e; } });
                using (HoldLock(path))
                {
                    reader.Start();
                    System.Threading.Thread.Sleep(300);
                    Assert.That(reader.IsAlive, Is.True, "the load waits for the other copy's write");
                    File.WriteAllText(path, "{\"historicalHighestHandScore\":\"900\",\"highestDifficultyCleared\":5}", Utf8);
                }
                Assert.That(reader.Join(10000), Is.True); Assert.That(failure, Is.Null);
                Assert.That((loaded.HighestDifficultyCleared, loaded.HistoricalHighestHandScoreText), Is.EqualTo((5, "900")), "the new file, not the older backup");
                Assert.That(loaded.LastLoadIssue, Is.Null); Assert.That(loaded.PendingWrite, Is.False);
                // A lock that is never let go: the load reads the file as it is after the wait.
                using (HoldLock(path))
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var held = new FormalRecordStore(path);
                    Assert.That(watch.Elapsed.TotalSeconds, Is.LessThan(10), "the wait is bounded");
                    Assert.That(held.HighestDifficultyCleared, Is.EqualTo(5));
                }
            }
            finally { Remove(folder); }
        }

        // Review round 6 F15, the outcome: two stores of one record writing at the same moment, again and again, one raising the
        // score with a long one (which widens the time between a write's read and its replace), the other clearing tier 4.
        // Neither value is ever lost.
        [Test] public void V115_D03_TwoStoresWritingAtTheSameMomentNeverLoseAValue()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                for (int round = 0; round < 40; round++)
                {
                    foreach (string file in new[] { path, path + ".backup" }) if (File.Exists(file)) File.Delete(file);
                    File.WriteAllText(path, Tier3, Utf8);
                    var raising = new FormalRecordStore(path); var clearing = new FormalRecordStore(path);
                    string score = (round + 2).ToString(System.Globalization.CultureInfo.InvariantCulture) + new string('0', 200000);
                    Exception failure = null;
                    using (var start = new System.Threading.ManualResetEventSlim(false))
                    {
                        var first = new System.Threading.Thread(() => { try { start.Wait(); raising.Raise(score); } catch (Exception e) { failure = e; } });
                        var second = new System.Threading.Thread(() => { try { start.Wait(); clearing.NoteRun(Run("D4", highest: "501")); } catch (Exception e) { failure = e; } });
                        first.Start(); second.Start(); start.Set();
                        Assert.That(first.Join(20000) && second.Join(20000), Is.True, "round " + round);
                    }
                    Assert.That(failure, Is.Null, "round " + round);
                    Assert.That((raising.LastWriteIssue, clearing.LastWriteIssue), Is.EqualTo(((string)null, (string)null)), "round " + round);
                    var reread = new FormalRecordStore(path);
                    Assert.That(reread.HighestDifficultyCleared, Is.EqualTo(4), "round " + round + ": the clear survives");
                    Assert.That(reread.HistoricalHighestHandScoreText, Is.EqualTo(score), "round " + round + ": the score survives");
                }
            }
            finally { Remove(folder); }
        }

        [TestCase("D1", 1)] [TestCase("D5", 5)] [TestCase("D0", 0)] [TestCase("D6", 0)] [TestCase("", 0)] [TestCase("d2", 0)] [TestCase("D12", 0)]
        public void V115_D02_TierNumbersComeFromTheDifficultyId(string id, int tier) => Assert.That(FormalRecordStore.DifficultyTier(id), Is.EqualTo(tier));
    }
}
