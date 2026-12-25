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
    /// v1.1.6 work package M2 (docs/specs/v116/RULES_DELTA.md 9.3; acceptance S03, S05): the formal record per starting set.
    /// The file is "schema" 2 with a "sets" table beside the two older members; an older file reads as the standard set's
    /// record; damage, unknown ids and bad values read as 9.3-e says, never throw, and the next formal note writes the file
    /// again. The unlock rules (9.3-a, 9.3-b) are asked of the store, which is what the new-run panel will read.
    /// Pure logic: no engine type, so the same tests run in the .NET presentation host and in Unity's EditMode runner.
    /// </summary>
    public sealed class V116SetRecordTests
    {
        private static string NewFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "dicecraft-v116-sets-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder); return folder;
        }
        private static void Remove(string folder) { try { Directory.Delete(folder, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        private static string Record(string folder) => Path.Combine(folder, FormalRecordStore.FileName);
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        // v1.1.7 (docs/specs/v117/RULES_DELTA.md 4; T-108): the seven sets. Where these tests used "blue" and "crowd" as sets of
        // the game they now use "pairs" and "oct" (the last one); that "blue" and "crowd" are kept as written is tested below.
        private static readonly string[] Ids = { "std", "red", "elite", "ladder", "pairs", "gold", "oct" };
        private static RunState Run(string set, string difficulty, string phase = "RunWon", string highest = "100", bool isDebug = false, bool debugWorkspace = false)
            => new RunState { runId = "run", startingSetId = set, difficultyId = difficulty, phase = phase, highestHandScore = highest, isDebug = isDebug, debugWorkspace = debugWorkspace };
        private static string Tiers(FormalRecordStore store) => string.Join(",", Ids.Select(id => id + ":" + store.HighestDifficultyClearedIn(id)));
        private static string Endless(FormalRecordStore store) => string.Join(",", from id in Ids from t in Enumerable.Range(1, 5) let n = store.EndlessStagesCleared(id, "D" + t) where n != 0 select id + "/D" + t + "=" + n);
        private static string Expect(string tiers) { var given = (tiers ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Split(':')).ToDictionary(x => x[0], x => x[1]); return string.Join(",", Ids.Select(id => id + ":" + (given.TryGetValue(id, out var t) ? t : "0"))); }

        // ---- S03: schema 2 written and read ----------------------------------------------------------------------------

        /// <summary>9.3-c: a fresh record is written as schema 2: the two older members (the top-level tier is the standard
        /// set's), then every starting set in order with its tier and its endless table (only the difficulties played). It
        /// reads back the same in a new store, and an older reader of the two members sees the standard set's record.</summary>
        [Test] public void V116_S03_ARecordIsWrittenAsSchemaTwoWithEverySetAndReadsBack()
        {
            string folder = NewFolder();
            try
            {
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.NoteRun(Run("std", "D2", highest: "700")), Is.True);
                Assert.That(store.NoteRun(Run("red", "D1")), Is.True);
                Assert.That(store.NoteRun(Run("oct", "D3")), Is.True);
                Assert.That(store.RaiseEndless("pairs", "D3", 4), Is.True); Assert.That(store.RaiseEndless("std", "D2", 1), Is.True);
                string text = File.ReadAllText(Record(folder), Encoding.UTF8);
                Assert.That(text, Is.EqualTo("{\"schema\":2,\"historicalHighestHandScore\":\"700\",\"highestDifficultyCleared\":2,\"sets\":{"
                    + "\"std\":{\"highestDifficultyCleared\":2,\"endless\":{\"D2\":1}},\"red\":{\"highestDifficultyCleared\":1,\"endless\":{}},"
                    + "\"elite\":{\"highestDifficultyCleared\":0,\"endless\":{}},\"ladder\":{\"highestDifficultyCleared\":0,\"endless\":{}},"
                    + "\"pairs\":{\"highestDifficultyCleared\":0,\"endless\":{\"D3\":4}},\"gold\":{\"highestDifficultyCleared\":0,\"endless\":{}},"
                    + "\"oct\":{\"highestDifficultyCleared\":3,\"endless\":{}}}}\n"));
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.PendingWrite, Is.False);
                Assert.That(Tiers(again), Is.EqualTo(Expect("std:2,red:1,oct:3"))); Assert.That(Endless(again), Is.EqualTo("std/D2=1,pairs/D3=4"));
                Assert.That(again.HighestDifficultyCleared, Is.EqualTo(2)); Assert.That(again.HistoricalHighestHandScoreText, Is.EqualTo("700"));
                // What an older game reads: the two members, the standard set's tier.
                Assert.That(FormalRecordStore.TryParseRecord(text, out var score, out int tier), Is.True); Assert.That((score, tier), Is.EqualTo((new BigInteger(700), 2)));
                Assert.That(FormalRecordStore.TryParseSets(text, out var tiers, out var endless), Is.True);
                Assert.That(tiers, Is.EqualTo(new[] { 2, 1, 0, 0, 0, 0, 3 })); Assert.That(endless[4, 2], Is.EqualTo(4)); Assert.That(endless[0, 1], Is.EqualTo(1));
                // Nothing rises: nothing is written.
                byte[] before = File.ReadAllBytes(Record(folder));
                Assert.That(again.NoteRun(Run("red", "D1", highest: "1")), Is.False); Assert.That(again.RaiseEndless("pairs", "D3", 4), Is.False); Assert.That(again.RaiseEndless("pairs", "D3", 3), Is.False);
                CollectionAssert.AreEqual(before, File.ReadAllBytes(Record(folder)));
            }
            finally { Remove(folder); }
        }

        /// <summary>9.3-c, 9.3-e: a schema 1 file (and one without "schema") reads as the standard set's record alone, a "sets"
        /// member in it is not read, and the next write keeps its other members and makes it schema 2.</summary>
        [TestCase("{\"schema\":1,\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":3,\"note\":\"x\"}")]
        [TestCase("{\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":3,\"note\":\"x\"}")]
        [TestCase("{\"schema\":1,\"historicalHighestHandScore\":\"100\",\"highestDifficultyCleared\":3,\"note\":\"x\",\"sets\":{\"red\":{\"highestDifficultyCleared\":5},\"std\":{\"highestDifficultyCleared\":1}}}")]
        public void V116_S03_AnOlderFileIsTheStandardSetsRecord(string older)
        {
            string folder = NewFolder();
            try
            {
                File.WriteAllText(Record(folder), older, Utf8);
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.LastLoadIssue, Is.Null, "an older file is not damage"); Assert.That(store.PendingWrite, Is.False);
                Assert.That(Tiers(store), Is.EqualTo(Expect("std:3")), "only the standard set has a record");
                Assert.That(store.IsStartingSetUnlocked("red"), Is.True, "a cleared standard tier opens the other sets");
                Assert.That(store.NoteRun(Run("red", "D1", highest: "10")), Is.True);
                string text = File.ReadAllText(Record(folder), Encoding.UTF8);
                Assert.That(text, Does.Contain("\"note\":\"x\"")); Assert.That(text, Does.Contain("\"schema\":2")); Assert.That(text, Does.Not.Contain("\"schema\":1"));
                var again = new FormalRecordStore(Record(folder));
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(Tiers(again), Is.EqualTo(Expect("std:3,red:1"))); Assert.That(again.HistoricalHighestHandScoreText, Is.EqualTo("100"));
            }
            finally { Remove(folder); }
        }

        // ---- S03: 18 and more damaged or unusual files ------------------------------------------------------------------

        private sealed class Case { public string text, tiers, endless = ""; public bool damaged, newer; public string[] kept = new string[0]; }
        private const string Sound = "\"schema\":2,\"historicalHighestHandScore\":\"50\",\"highestDifficultyCleared\":2";
        private static string Sets(string inner) => "{" + Sound + ",\"sets\":{" + inner + "}}";
        private const string StdTwo = "\"std\":{\"highestDifficultyCleared\":2,\"endless\":{}}";
        private static readonly Dictionary<string, Case> Cases = new Dictionary<string, Case>
        {
            // The whole file is damage (9.3-e: not legal JSON, or a schema newer than 2; and, as before, an own member that is
            // not sound). Nothing of it is read: the standard set at tier 1 only (no backup here). The next formal note writes it.
            ["not JSON"] = new Case { text = "not json", damaged = true },
            ["cut short"] = new Case { text = Sets(StdTwo).Substring(0, 60), damaged = true },
            ["schema 3"] = new Case { text = "{\"schema\":3,\"historicalHighestHandScore\":\"50\",\"highestDifficultyCleared\":4}", damaged = true, newer = true },
            ["schema far ahead"] = new Case { text = "{\"schema\":99999999999999999999,\"highestDifficultyCleared\":4}", damaged = true, newer = true },
            ["schema 0"] = new Case { text = "{\"schema\":0,\"highestDifficultyCleared\":4}", damaged = true },
            ["schema negative"] = new Case { text = "{\"schema\":-2,\"highestDifficultyCleared\":4}", damaged = true },
            ["schema as text"] = new Case { text = "{\"schema\":\"2\",\"highestDifficultyCleared\":4}", damaged = true },
            ["schema with a fraction"] = new Case { text = "{\"schema\":2.0,\"highestDifficultyCleared\":4}", damaged = true },
            ["schema twice"] = new Case { text = "{\"schema\":2,\"schema\":2,\"highestDifficultyCleared\":4}", damaged = true },
            ["sets not an object"] = new Case { text = "{" + Sound + ",\"sets\":[1,2]}", damaged = true },
            ["sets as text"] = new Case { text = "{" + Sound + ",\"sets\":\"std\"}", damaged = true },
            ["sets twice"] = new Case { text = "{" + Sound + ",\"sets\":{" + StdTwo + "},\"sets\":{}}", damaged = true },
            ["top-level tier out of range"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":7,\"sets\":{" + StdTwo + "}}", damaged = true },
            ["empty file"] = new Case { text = "", damaged = true },
            // Sound files: what each set reads (9.3-e). An unknown set or difficulty is ignored; a set with a bad entry has no
            // record and the others keep theirs. An unknown set's member is kept as written at the next write (13.1 A29, R-08).
            ["unknown set"] = new Case { text = Sets(StdTwo + ",\"purple\":{\"highestDifficultyCleared\":5},\"red\":{\"highestDifficultyCleared\":2}"), tiers = "std:2,red:2",
                kept = new[] { "\"purple\":{\"highestDifficultyCleared\":5}" } },
            ["unknown set with a bad entry"] = new Case { text = Sets(StdTwo + ",\"purple\" : [\"x\"],\"Red\":7,\"red\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,red:1",
                kept = new[] { "\"purple\" : [\"x\"]", "\"Red\":7" } },
            ["unknown difficulty"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{\"D9\":3,\"D0\":-1,\"X\":\"y\",\"D2\":4}}"), tiers = "std:2,red:2", endless = "red/D2=4" },
            ["tier above 5"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":6},\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["tier negative"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":-1},\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["tier with a fraction"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":1.5},\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["tier as text"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":\"2\"},\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["tier null or true"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":null},\"ladder\":{\"highestDifficultyCleared\":true},\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["entry not an object"] = new Case { text = Sets(StdTwo + ",\"red\":3,\"elite\":[1],\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["endless not an object"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":[1]},\"pairs\":{\"highestDifficultyCleared\":1}"), tiers = "std:2,pairs:1" },
            ["endless count negative"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{\"D3\":-1}},\"pairs\":{\"highestDifficultyCleared\":1,\"endless\":{\"D1\":2}}"), tiers = "std:2,pairs:1", endless = "pairs/D1=2" },
            ["endless count with a fraction"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{\"D3\":2.5}}"), tiers = "std:2" },
            ["endless count as text"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{\"D3\":\"4\"}}"), tiers = "std:2" },
            ["endless count too large"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{\"D3\":2147483648}},\"pairs\":{\"highestDifficultyCleared\":1,\"endless\":{\"D5\":2147483647}}"), tiers = "std:2,pairs:1", endless = "pairs/D5=2147483647" },
            ["set given twice"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2},\"pairs\":{\"highestDifficultyCleared\":1},\"red\":{\"highestDifficultyCleared\":3}"), tiers = "std:2,pairs:1" },
            ["tier given twice in an entry"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"highestDifficultyCleared\":2}"), tiers = "std:2" },
            ["endless given twice in an entry"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{},\"endless\":{}}"), tiers = "std:2" },
            ["difficulty given twice"] = new Case { text = Sets(StdTwo + ",\"red\":{\"highestDifficultyCleared\":2,\"endless\":{\"D3\":1,\"D3\":2}}"), tiers = "std:2" },
            ["escaped set id"] = new Case { text = Sets(StdTwo + ",\"r\\u0065d\":{\"highestDifficultyCleared\":4,\"endless\":{\"D\\u0034\":3}}"), tiers = "std:2,red:4", endless = "red/D4=3" },
            ["other members of an entry"] = new Case { text = Sets(StdTwo + ",\"red\":{\"note\":{\"highestDifficultyCleared\":9},\"highestDifficultyCleared\":2,\"x\":[1]}"), tiers = "std:2,red:2" },
            ["entry without a tier"] = new Case { text = Sets(StdTwo + ",\"red\":{\"endless\":{\"D1\":1}}"), tiers = "std:2", endless = "red/D1=1" },
            // The standard set: the larger of sets.std (when its entry is sound) and the top-level tier (13.1 A29: R-03, R-04).
            ["sets.std and the top level differ"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":4,\"sets\":{\"std\":{\"highestDifficultyCleared\":2}}}", tiers = "std:4" },
            ["sets.std above the top level"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":1,\"sets\":{\"std\":{\"highestDifficultyCleared\":3,\"endless\":{\"D2\":5}}}}", tiers = "std:3", endless = "std/D2=5" },
            ["sets.std not sound"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":4,\"sets\":{\"std\":{\"highestDifficultyCleared\":8},\"red\":{\"highestDifficultyCleared\":1}}}", tiers = "std:4,red:1" },
            ["sets.std missing"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":4,\"sets\":{\"red\":{\"highestDifficultyCleared\":1}}}", tiers = "std:4,red:1" },
            ["schema 2 without sets"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":3}", tiers = "std:3" },
            ["empty sets"] = new Case { text = "{\"schema\":2,\"highestDifficultyCleared\":3,\"sets\":{}}", tiers = "std:3" },
        };

        [TestCase("not JSON")] [TestCase("cut short")] [TestCase("schema 3")] [TestCase("schema far ahead")] [TestCase("schema 0")] [TestCase("schema negative")]
        [TestCase("schema as text")] [TestCase("schema with a fraction")] [TestCase("schema twice")] [TestCase("sets not an object")] [TestCase("sets as text")]
        [TestCase("sets twice")] [TestCase("top-level tier out of range")] [TestCase("empty file")]
        [TestCase("unknown set")] [TestCase("unknown set with a bad entry")] [TestCase("unknown difficulty")] [TestCase("tier above 5")] [TestCase("tier negative")]
        [TestCase("tier with a fraction")] [TestCase("tier as text")] [TestCase("tier null or true")] [TestCase("entry not an object")] [TestCase("endless not an object")]
        [TestCase("endless count negative")] [TestCase("endless count with a fraction")] [TestCase("endless count as text")] [TestCase("endless count too large")]
        [TestCase("set given twice")] [TestCase("tier given twice in an entry")] [TestCase("endless given twice in an entry")] [TestCase("difficulty given twice")]
        [TestCase("escaped set id")] [TestCase("other members of an entry")] [TestCase("entry without a tier")]
        [TestCase("sets.std and the top level differ")] [TestCase("sets.std above the top level")] [TestCase("sets.std not sound")] [TestCase("sets.std missing")] [TestCase("schema 2 without sets")] [TestCase("empty sets")]
        public void V116_S03_EachDamagedOrUnusualFileReadsAsTheRulesSayAndNeverThrows(string name)
        {
            var c = Cases[name]; string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, c.text, Utf8);
                FormalRecordStore store = null;
                Assert.DoesNotThrow(() => store = new FormalRecordStore(path));
                Assert.That(store.LastLoadIssue != null, Is.EqualTo(c.damaged), "damage: " + store.LastLoadIssue);
                Assert.That(Tiers(store), Is.EqualTo(Expect(c.damaged ? "" : c.tiers)));
                Assert.That(Endless(store), Is.EqualTo(c.damaged ? "" : c.endless));
                if (c.newer) Assert.That(store.LastLoadIssue, Does.Contain("newer"));
                // The unlock queries never throw and follow the record (9.3-a, 9.3-b).
                foreach (string id in Ids.Concat(new[] { "purple", "", null })) Assert.DoesNotThrow(() => { store.IsStartingSetUnlocked(id); store.HighestUnlockedTier(id); store.IsDifficultyUnlocked(id, 3); });
                if (c.damaged)
                {
                    Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(1)); Assert.That(store.IsStartingSetUnlocked("red"), Is.False, "only the standard set, tier 1");
                    Assert.That(FormalRecordStore.TryParseSets(c.text, out _, out _), Is.False);
                    Assert.That(store.PendingWrite, Is.True);
                    // The next formal note writes the file again (9.3-e), and the damaged file does not become the backup.
                    Assert.That(store.NoteRun(Run("std", "D1", phase: "Selecting", highest: "0")), Is.False);
                    var again = new FormalRecordStore(path);
                    Assert.That(again.LastLoadIssue, Is.Null); Assert.That(again.PendingWrite, Is.False);
                    Assert.That(File.ReadAllText(path, Encoding.UTF8), Does.StartWith("{\"schema\":2,")); Assert.That(File.Exists(path + ".backup"), Is.False);
                }
                else
                {
                    Assert.That(store.PendingWrite, Is.False);
                    Assert.That(FormalRecordStore.TryParseSets(c.text, out var tiers, out _), Is.True);
                    Assert.That(string.Join(",", Ids.Select((id, k) => id + ":" + tiers[k])), Is.EqualTo(Expect(c.tiers)));
                    // A formal note that raises nothing writes nothing; one that raises a value writes every set as read.
                    byte[] before = File.ReadAllBytes(path);
                    Assert.That(store.NoteRun(Run("std", "D1", phase: "Selecting", highest: "0")), Is.False);
                    CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
                    Assert.That(store.NoteRun(Run("elite", "D5")), Is.True);
                    var again = new FormalRecordStore(path);
                    Assert.That(again.LastLoadIssue, Is.Null); Assert.That(Endless(again), Is.EqualTo(c.endless));
                    string expected = Expect(c.tiers).Replace("elite:0", "elite:5");
                    Assert.That(Tiers(again), Is.EqualTo(expected), "the write keeps every set it read");
                    // The top-level member alone (read with "sets" renamed away) equals sets.std (9.3-c).
                    string written = File.ReadAllText(path, Encoding.UTF8);
                    // An unknown set's member is written again as it was, after the starting sets (13.1 A29, R-08).
                    foreach (string member in c.kept) Assert.That(written, Does.Contain(member), "kept: " + member);
                    if (c.kept.Length > 0) Assert.That(written, Does.Contain("\"oct\":{\"highestDifficultyCleared\":0,\"endless\":{}}," + c.kept[0]), "after the starting sets, in file order");
                    Assert.That(written.Split(new[] { "\"sets\":" }, StringSplitOptions.None).Length, Is.EqualTo(2), "one sets member");
                    Assert.That(FormalRecordStore.TryParseRecord(written.Replace("\"sets\":", "\"old\":"), out _, out int top), Is.True); Assert.That(top, Is.EqualTo(again.HighestDifficultyCleared), "the top level equals sets.std");
                    Assert.That(written, Does.StartWith("{\"schema\":2,").Or.Contain(",\"schema\":2,"));
                }
            }
            finally { Remove(folder); }
        }

        /// <summary>
        /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 4-e, 4-f): the record p1.1.6 wrote. red, elite and ladder keep their tiers and
        /// endless counts; blue and crowd are ids this version does not know: nothing reads them (no tier, not open, a note or
        /// a raise under them records nothing), a load writes nothing, and every write keeps both members exactly as p1.1.6
        /// wrote them, after the starting sets in file order - also over a second write and through a new store.
        /// </summary>
        [Test] public void V117_TheRecordsOfTheRemovedSetsAreKeptAsWrittenAndNotRead()
        {
            const string blue = "\"blue\":{\"highestDifficultyCleared\":4,\"endless\":{\"D1\":12,\"D4\":2}}", crowd = "\"crowd\":{\"highestDifficultyCleared\":1,\"endless\":{}}";
            string p116 = "{\"schema\":2,\"historicalHighestHandScore\":\"900\",\"highestDifficultyCleared\":2,\"sets\":{\"std\":{\"highestDifficultyCleared\":2,\"endless\":{\"D2\":3}},"
                + "\"red\":{\"highestDifficultyCleared\":3,\"endless\":{\"D3\":5}}," + blue + ",\"ladder\":{\"highestDifficultyCleared\":1,\"endless\":{}},\"elite\":{\"highestDifficultyCleared\":5,\"endless\":{\"D5\":1}}," + crowd + "}}\n";
            string folder = NewFolder();
            try
            {
                string path = Record(folder); File.WriteAllText(path, p116, Utf8);
                var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Null); Assert.That(store.PendingWrite, Is.False);
                Assert.That(Tiers(store), Is.EqualTo(Expect("std:2,red:3,elite:5,ladder:1")), "the kept ids keep their records; the three new sets have none");
                Assert.That(Endless(store), Is.EqualTo("std/D2=3,red/D3=5,elite/D5=1"));
                foreach (string id in new[] { "pairs", "gold", "oct" }) Assert.That((store.IsStartingSetUnlocked(id), store.HighestUnlockedTier(id)), Is.EqualTo((true, 1)), id);
                foreach (string id in new[] { "blue", "crowd" })
                {
                    Assert.That((store.HighestDifficultyClearedIn(id), store.IsStartingSetUnlocked(id), store.HighestUnlockedTier(id), store.EndlessStagesCleared(id, "D1")), Is.EqualTo((0, false, 0, 0)), id);
                    Assert.That(store.RaiseEndless(id, "D1", 99), Is.False, id); Assert.That(store.NoteRun(Run(id, "D5", highest: "1")), Is.False, id);
                }
                Assert.That(File.ReadAllText(path, Encoding.UTF8), Is.EqualTo(p116), "loading and refused notes write nothing");
                Assert.That(store.NoteRun(Run("oct", "D1")), Is.True); Assert.That(store.NoteRun(Run("std", "D3")), Is.True);
                string expected = "{\"schema\":2,\"historicalHighestHandScore\":\"900\",\"highestDifficultyCleared\":3,\"sets\":{\"std\":{\"highestDifficultyCleared\":3,\"endless\":{\"D2\":3}},"
                    + "\"red\":{\"highestDifficultyCleared\":3,\"endless\":{\"D3\":5}},\"elite\":{\"highestDifficultyCleared\":5,\"endless\":{\"D5\":1}},\"ladder\":{\"highestDifficultyCleared\":1,\"endless\":{}},"
                    + "\"pairs\":{\"highestDifficultyCleared\":0,\"endless\":{}},\"gold\":{\"highestDifficultyCleared\":0,\"endless\":{}},\"oct\":{\"highestDifficultyCleared\":1,\"endless\":{}}," + blue + "," + crowd + "}}\n";
                Assert.That(File.ReadAllText(path, Encoding.UTF8), Is.EqualTo(expected));
                var again = new FormalRecordStore(path); Assert.That(again.LastLoadIssue, Is.Null); Assert.That(Tiers(again), Is.EqualTo(Expect("std:3,red:3,elite:5,ladder:1,oct:1")));
                Assert.That(again.RaiseEndless("gold", "D1", 2), Is.True); string text = File.ReadAllText(path, Encoding.UTF8);
                Assert.That(text, Does.Contain(blue + "," + crowd)); Assert.That(text.Split(new[] { "\"blue\"" }, StringSplitOptions.None).Length, Is.EqualTo(2), "once");
            }
            finally { Remove(folder); }
        }

        /// <summary>9.3-e with the backup of V1.1.5: a damaged or newer file falls back to a sound backup, all of whose sets are
        /// read; the next formal note writes the record (the backup's values and the note's) over the damaged file, and the
        /// damaged file is not rotated into the backup.</summary>
        [TestCase("{\"schema\":3,\"highestDifficultyCleared\":5,\"sets\":{}}")]
        [TestCase("{\"schema\":2,\"sets\":7}")]
        [TestCase("{")]
        public void V116_S03_ADamagedFileFallsBackToASoundBackupOfEverySet(string damaged)
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                File.WriteAllText(path, damaged, Utf8);
                File.WriteAllText(path + ".backup", Sets(StdTwo + ",\"ladder\":{\"highestDifficultyCleared\":3,\"endless\":{\"D2\":5}}"), Utf8);
                byte[] backup = File.ReadAllBytes(path + ".backup");
                var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Not.Null); Assert.That(store.PendingWrite, Is.True);
                Assert.That(Tiers(store), Is.EqualTo(Expect("std:2,ladder:3"))); Assert.That(Endless(store), Is.EqualTo("ladder/D2=5"));
                Assert.That(store.NoteRun(Run("ladder", "D4")), Is.True);
                CollectionAssert.AreEqual(backup, File.ReadAllBytes(path + ".backup"), "the damaged file is not the backup");
                var again = new FormalRecordStore(path);
                Assert.That(again.LastLoadIssue, Is.Null); Assert.That(Tiers(again), Is.EqualTo(Expect("std:2,ladder:4"))); Assert.That(Endless(again), Is.EqualTo("ladder/D2=5"));
            }
            finally { Remove(folder); }
        }

        /// <summary>9.3-e: a missing file is only the standard set at tier 1, writes nothing until a formal note has something
        /// to write, and is then written as schema 2.</summary>
        [Test] public void V116_S03_AMissingFileIsTheStandardSetAtTierOne()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder); var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Null); Assert.That(store.PendingWrite, Is.False); Assert.That(Tiers(store), Is.EqualTo(Expect("")));
                Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(1)); Assert.That(Ids.Skip(1).Any(store.IsStartingSetUnlocked), Is.False);
                Assert.That(store.NoteRun(Run("std", "D1", phase: "Selecting", highest: "0")), Is.False); Assert.That(File.Exists(path), Is.False, "nothing to write");
                Assert.That(store.NoteRun(Run("std", "D1", phase: "Selecting", highest: "5")), Is.True);
                Assert.That(File.ReadAllText(path, Encoding.UTF8), Does.StartWith("{\"schema\":2,\"historicalHighestHandScore\":\"5\",\"highestDifficultyCleared\":0,\"sets\":{\"std\":"));
            }
            finally { Remove(folder); }
        }

        /// <summary>9.3-c: two stores of one record noting different sets at the same moment, again and again; neither value is
        /// lost (the lock and the merge of V1.1.5 F15 cover the sets too).</summary>
        [Test] public void V116_S03_TwoStoresNotingDifferentSetsNeverLoseOne()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                for (int round = 0; round < 20; round++)
                {
                    foreach (string file in new[] { path, path + ".backup" }) if (File.Exists(file)) File.Delete(file);
                    File.WriteAllText(path, Sets(StdTwo), Utf8);
                    var red = new FormalRecordStore(path); var pairs = new FormalRecordStore(path);
                    Exception failure = null;
                    using (var start = new System.Threading.ManualResetEventSlim(false))
                    {
                        var first = new System.Threading.Thread(() => { try { start.Wait(); red.NoteRun(Run("red", "D3")); } catch (Exception e) { failure = e; } });
                        var second = new System.Threading.Thread(() => { try { start.Wait(); pairs.RaiseEndless("pairs", "D2", 6); pairs.NoteRun(Run("pairs", "D1")); } catch (Exception e) { failure = e; } });
                        first.Start(); second.Start(); start.Set();
                        Assert.That(first.Join(20000) && second.Join(20000), Is.True, "round " + round);
                    }
                    Assert.That(failure, Is.Null, "round " + round);
                    var reread = new FormalRecordStore(path);
                    Assert.That(Tiers(reread), Is.EqualTo(Expect("std:2,red:3,pairs:1")), "round " + round); Assert.That(Endless(reread), Is.EqualTo("pairs/D2=6"), "round " + round);
                }
            }
            finally { Remove(folder); }
        }

        /// <summary>10.4-b, A25 (written by M3's flow): the endless count of a set and difficulty only rises; an unknown set or
        /// difficulty is not recorded; a count of 0 is not written.</summary>
        [Test] public void V116_S03_TheEndlessCountOnlyRisesPerSetAndDifficulty()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder); var store = new FormalRecordStore(path);
                Assert.That(store.RaiseEndless("red", "D2", 0), Is.False); Assert.That(File.Exists(path), Is.False);
                Assert.That(store.RaiseEndless("red", "D2", 3), Is.True); Assert.That(store.RaiseEndless("red", "D2", 2), Is.False); Assert.That(store.RaiseEndless("red", "D2", 3), Is.False);
                Assert.That(store.RaiseEndless("red", "D2", 7), Is.True); Assert.That(store.RaiseEndless("purple", "D2", 9), Is.False); Assert.That(store.RaiseEndless("red", "D6", 9), Is.False);
                Assert.That(store.RaiseEndless(null, "D1", 1), Is.True, "no set is the standard set");
                var again = new FormalRecordStore(path);
                Assert.That(Endless(again), Is.EqualTo("std/D1=1,red/D2=7")); Assert.That(again.EndlessStagesCleared("red", "D3"), Is.Zero); Assert.That(again.EndlessStagesCleared("purple", "D2"), Is.Zero);
                Assert.That(File.ReadAllText(path, Encoding.UTF8), Does.Contain("\"red\":{\"highestDifficultyCleared\":0,\"endless\":{\"D2\":7}}"));
            }
            finally { Remove(folder); }
        }

        // ---- S05: unlocking (9.3-a, 9.3-b) ------------------------------------------------------------------------------

        /// <summary>S05, 9.3-a: until the standard set clears a tier, only the standard set is open (at tier 1); clearing any tier
        /// of it opens all the others at tier 1. Practice, debug runs and runs that did not reach RunWon open nothing.</summary>
        [Test] public void V116_S05_TheOtherSetsOpenWhenTheStandardSetClearsAnyTier()
        {
            string folder = NewFolder();
            try
            {
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.IsStartingSetUnlocked("std"), Is.True); Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(1));
                foreach (string id in Ids.Skip(1))
                {
                    Assert.That(store.IsStartingSetUnlocked(id), Is.False, id); Assert.That(store.HighestUnlockedTier(id), Is.Zero, id);
                    for (int tier = 1; tier <= 5; tier++) Assert.That(store.IsDifficultyUnlocked(id, tier), Is.False, id + " " + tier);
                }
                foreach (string id in new[] { "purple", "STD" }) { Assert.That(store.IsStartingSetUnlocked(id), Is.False, id); Assert.That(store.HighestUnlockedTier(id), Is.Zero, id); }
                // Nothing that is not a formal standard clear opens them.
                Assert.That(store.NoteRun(Run("std", "D1"), practice: true), Is.False);
                Assert.That(store.NoteRun(Run("std", "D1", isDebug: true, debugWorkspace: true)), Is.False);
                Assert.That(store.NoteRun(Run("std", "D1", debugWorkspace: true)), Is.False);
                store.NoteRun(Run("std", "D1", phase: "RunFailed")); store.NoteRun(Run("std", "D1", phase: "Shop"));
                Assert.That(store.NoteRun(Run("purple", "D1", highest: "0")), Is.False, "an unknown set clears nothing");
                Assert.That(Ids.Skip(1).Any(store.IsStartingSetUnlocked), Is.False);
                // A formal clear of the standard set at any tier: all the others open, each at tier 1.
                Assert.That(store.NoteRun(Run("std", "D1")), Is.True);
                Assert.That(store.ClearedByLastNote, Is.EqualTo(1)); Assert.That(store.ClearedSetByLastNote, Is.EqualTo("std"));
                foreach (string id in Ids.Skip(1))
                {
                    Assert.That(store.IsStartingSetUnlocked(id), Is.True, id); Assert.That(store.HighestUnlockedTier(id), Is.EqualTo(1), id);
                    Assert.That(store.IsDifficultyUnlocked(id, 1), Is.True, id); Assert.That(store.IsDifficultyUnlocked(id, 2), Is.False, id);
                }
                Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(2));
                var again = new FormalRecordStore(Record(folder));
                Assert.That(Ids.All(again.IsStartingSetUnlocked), Is.True, "it survives a restart");
                // Any tier: a record whose standard set cleared tier 3 alone opens them too.
                string other = NewFolder();
                try
                {
                    File.WriteAllText(Record(other), "{\"schema\":2,\"highestDifficultyCleared\":3,\"sets\":{\"std\":{\"highestDifficultyCleared\":3}}}", Utf8);
                    Assert.That(Ids.All(new FormalRecordStore(Record(other)).IsStartingSetUnlocked), Is.True);
                }
                finally { Remove(other); }
            }
            finally { Remove(folder); }
        }

        /// <summary>S05, 9.3-b: every set has its own ladder: tier 1 once open, tier n + 1 once that set cleared tier n; a clear of
        /// one set opens nothing of another, and a set's clear does not open the other sets (only the standard set's does).</summary>
        [Test] public void V116_S05_EverySetClimbsItsOwnLadder()
        {
            string folder = NewFolder();
            try
            {
                var store = new FormalRecordStore(Record(folder));
                Assert.That(store.NoteRun(Run("red", "D1")), Is.True, "the record takes the clear");
                Assert.That(store.ClearedSetByLastNote, Is.EqualTo("red"));
                Assert.That(store.IsStartingSetUnlocked("red"), Is.False, "a set other than the standard one opens nothing, itself included");
                Assert.That(store.IsStartingSetUnlocked("pairs"), Is.False); Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(1));
                store.NoteRun(Run("std", "D2"));
                Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(3));
                Assert.That(store.HighestUnlockedTier("red"), Is.EqualTo(2), "red's own clear of tier 1 counts once red is open");
                Assert.That(store.HighestUnlockedTier("pairs"), Is.EqualTo(1)); Assert.That(store.HighestUnlockedTier("oct"), Is.EqualTo(1));
                // Climbing red changes neither the standard set nor any other set.
                store.NoteRun(Run("red", "D2")); store.NoteRun(Run("red", "D3"));
                Assert.That(store.HighestUnlockedTier("red"), Is.EqualTo(4)); Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(3)); Assert.That(store.HighestUnlockedTier("pairs"), Is.EqualTo(1));
                Assert.That(store.HighestDifficultyCleared, Is.EqualTo(2), "the top-level (standard) record is the standard set's");
                // A lower clear never lowers a set; the top of a ladder is tier 5.
                Assert.That(store.NoteRun(Run("red", "D1", highest: "1")), Is.False); Assert.That(store.HighestDifficultyClearedIn("red"), Is.EqualTo(3));
                store.NoteRun(Run("elite", "D5")); Assert.That(store.HighestUnlockedTier("elite"), Is.EqualTo(5)); Assert.That(store.IsDifficultyUnlocked("elite", 5), Is.True); Assert.That(store.IsDifficultyUnlocked("elite", 6), Is.False);
                Assert.That(store.IsDifficultyUnlocked("ladder", 1), Is.True); Assert.That(store.IsDifficultyUnlocked("ladder", 2), Is.False); Assert.That(store.IsDifficultyUnlocked("ladder", 0), Is.False);
                // A run without a set (an older caller) is a standard run.
                Assert.That(store.NoteRun(Run(null, "D3")), Is.True); Assert.That(store.HighestDifficultyClearedIn("std"), Is.EqualTo(3)); Assert.That(store.ClearedSetByLastNote, Is.EqualTo("std"));
                var again = new FormalRecordStore(Record(folder));
                Assert.That(Ids.Select(again.HighestUnlockedTier), Is.EqualTo(new[] { 4, 4, 5, 1, 1, 1, 1 }));
                Assert.That(Ids.Select(again.HighestDifficultyClearedIn), Is.EqualTo(new[] { 3, 3, 5, 0, 0, 0, 0 }));
            }
            finally { Remove(folder); }
        }

        /// <summary>9.3-c with reading A29 (R-04): the standard set's record is the larger of sets.std and the top-level tier. An
        /// older game (V1.1.5) keeps "sets" as it is and raises the top-level tier alone, so its clear still counts here; a note
        /// that raises nothing writes nothing, and the next write that raises a value puts the two back in line.</summary>
        [Test] public void V116_S03_ATierAnOlderGameRaisedAtTheTopLevelIsKept()
        {
            string folder = NewFolder();
            try
            {
                string path = Record(folder);
                // What this version wrote (top level and sets.std both 2), after V1.1.5 cleared tier 4 and raised the top level alone.
                File.WriteAllText(path, "{\"schema\":2,\"historicalHighestHandScore\":\"9\",\"highestDifficultyCleared\":4,\"sets\":{\"std\":{\"highestDifficultyCleared\":2,\"endless\":{\"D1\":3}},\"red\":{\"highestDifficultyCleared\":1,\"endless\":{}}}}", Utf8);
                var store = new FormalRecordStore(path);
                Assert.That(store.LastLoadIssue, Is.Null);
                Assert.That(store.HighestDifficultyCleared, Is.EqualTo(4)); Assert.That(store.HighestDifficultyClearedIn("std"), Is.EqualTo(4));
                Assert.That(store.IsDifficultyUnlocked(5), Is.True); Assert.That(store.HighestUnlockedTier("std"), Is.EqualTo(5));
                Assert.That(store.EndlessStagesCleared("std", "D1"), Is.EqualTo(3), "sets.std's endless record is read as before");
                Assert.That(store.HighestDifficultyClearedIn("red"), Is.EqualTo(1));
                byte[] before = File.ReadAllBytes(path);
                Assert.That(store.NoteRun(Run("std", "D3", highest: "0")), Is.False, "tier 3 raises nothing over 4");
                CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
                Assert.That(store.NoteRun(Run("std", "D5")), Is.True);
                string written = File.ReadAllText(path, Encoding.UTF8);
                Assert.That(FormalRecordStore.TryParseRecord(written, out _, out int std), Is.True); Assert.That(std, Is.EqualTo(5));
                Assert.That(written, Does.Contain("\"highestDifficultyCleared\":5,\"sets\":{\"std\":{\"highestDifficultyCleared\":5,\"endless\":{\"D1\":3}},\"red\":{\"highestDifficultyCleared\":1,"));
                var again = new FormalRecordStore(path);
                Assert.That(again.HighestDifficultyClearedIn("std"), Is.EqualTo(5)); Assert.That(again.HighestDifficultyClearedIn("red"), Is.EqualTo(1));
            }
            finally { Remove(folder); }
        }
    }
}
