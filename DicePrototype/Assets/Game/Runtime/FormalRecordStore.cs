using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using DiceCraft.Core;

namespace DiceCraft
{
    /// <summary>
    /// v1.1.1 (task W7b, RULES_DELTA 12.1 last row): the formal record kept outside a run. One value so far, the
    /// all-time highest score of a single hand (historicalHighestHandScore). It is not part of RunState and a new run
    /// does not reset it. It only ever rises: every note takes the maximum, so noting the same run twice changes
    /// nothing. Debug workspaces, debug runs and practice are ignored.
    ///
    /// The file sits beside the display settings and is written the same way: a complete temporary file, flushed,
    /// then swapped in with the previous file kept as ".backup". A file without the field (an older record file)
    /// reads as 0 and keeps its other content when the field is added. A damaged file never throws: the backup is
    /// used when it is sound, otherwise the record starts at 0, and the damaged file is not rotated into the backup.
    /// v1.1.5: the next formal note replaces a damaged file even when the record does not rise.
    /// v1.1.5 (independent review round 5): every formal note looks at the file, so one damaged, removed or lowered after the
    /// load is written again at once (F13); a file that is there but cannot be read is never replaced, since what it holds is
    /// unknown (F11); and a write never makes a file larger than the reader accepts (F12).
    /// v1.1.5 (independent review round 6, F15): two stores of one record - two copies of the game, or two stores in one
    /// process - no longer write at the same time. A write holds the record's lock ("&lt;record&gt;.lock", held by one store at a
    /// time; the file is left in place after the first write) from reading the file to replacing it, so it always merges what the
    /// other store wrote; a load, and the look at the file on every note, hold it while they read.
    /// v1.1.5 (independent review round 7, F19): the lock is a lock on the lock file's first byte (FileStream.Lock), which every
    /// copy of the game takes the same way: LockFile on Windows, a POSIX record lock (fcntl F_SETLK) under the Mono of the
    /// macOS player, so it keeps out another process there too (the sharing mode the lock used before is enforced only inside
    /// one process by that Mono). The operating system lets the lock go when its holder ends, even by a crash. A write never
    /// goes on without the lock: when the lock file cannot be used it is reported and left for a later note like any other
    /// failed write, since writing without it could put back a value another copy had just written.
    /// No engine type is used, so the same code runs in the .NET validation host.
    ///
    /// v1.1.5 (docs/specs/v115/RULES_DELTA.md 8.3): a second value, highestDifficultyCleared (0-5), the highest
    /// difficulty tier a formal run has cleared (reached RunWon); tier n + 1 can be chosen once tier n is cleared. It
    /// only ever rises, is not tied to a configuration version, and reads as 0 when missing.
    ///
    /// v1.1.6 (docs/specs/v116/RULES_DELTA.md 9.3): the record is kept per starting set. The file is "schema" 2 with a member
    /// "sets": for each set id (GameConfig.StartingSetIds) {"highestDifficultyCleared": 0-5, "endless": {difficulty id: endless
    /// stages cleared, only those played}}. The two older members stay: highestDifficultyCleared is the standard set's and is
    /// written equal to sets.std, so an older game reads the standard set's record. Reading (9.3-e): a file without "schema",
    /// or with "schema" 1, holds the standard set alone (its "sets" is not read); in a "schema" 2 file the standard set's tier
    /// is the larger of sets.std and the top-level member (13.1 A29: an older game raises the top-level member alone), an
    /// unknown set id or difficulty id is ignored (an unknown set's member is kept as written at the next write), and a set
    /// whose entry is not sound (a value that is not a whole number in range, a member of
    /// the wrong kind or given twice) has no record. A file that is not one sound object, whose own members are not sound,
    /// whose "schema" is not 1 or 2 (a newer one included) or whose "sets" is not an object is damaged, read as above (the
    /// backup when it is sound, else nothing: the standard set at tier 1), and replaced at the next formal note. Every value
    /// only rises, and a write takes the higher of each value the file and memory hold, as before.
    ///
    /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 4-e, 4-f): the seven sets of that version. red, elite and ladder keep their ids
    /// and so their records; pairs, gold and oct start without one. blue and crowd are ids this version does not know, so
    /// their members are kept as written, after the starting sets, and nothing shows them.
    /// </summary>
    public sealed class FormalRecordStore
    {
        public const string FileName = "formal-records.json";
        public const string Field = "historicalHighestHandScore";
        public const string DifficultyField = "highestDifficultyCleared";
        public const int MaxDifficultyTier = 5;
        /// <summary>v1.1.6 (RULES_DELTA 9.3-c): the file's format number, the per-set table and a set's endless table.</summary>
        public const string SchemaField = "schema", SetsField = "sets", EndlessField = "endless";
        /// <summary>v1.1.6: the format this version writes and the newest it reads.</summary>
        public const int Schema = 2;
        private static string[] SetIds => GameConfig.StartingSetIds;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        // v1.1.5 (independent review round 4, F09): a record file is read as strict UTF-8. Decoding with replacement turned a
        // broken byte inside a string member into U+FFFD, so a damaged file still read as one sound object.
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        // The only whitespace JSON allows around and between its tokens.
        private static readonly char[] JsonSpace = { ' ', '\t', '\n', '\r' };
        // A record file holds two values; one far larger than this is not a record file (and is not read into memory).
        private const long MaxFileBytes = 1L << 20;
        // v1.1.5 (review round 6, F15): stores in this process take turns here; other copies of the game through the lock file.
        private static readonly object ProcessGate = new object();
        // How long a write or a load waits for another store's write (which takes milliseconds) before giving up.
        private const int LockWaitMilliseconds = 2000;

        public string RecordPath { get; }
        /// <summary>The all-time highest score of a single hand of formal runs; 0 before the first one.</summary>
        public BigInteger HistoricalHighestHandScore => scoreValue ?? (scoreValue = ParseCanonical(scoreText)).Value;
        /// <summary>
        /// v1.1.5 (review round 5): the same score as its canonical decimal text. The store reads, compares and writes the score
        /// as this text and parses it only when <see cref="HistoricalHighestHandScore"/> is read, so a long score in the file
        /// does not cost a parse on every note.
        /// </summary>
        public string HistoricalHighestHandScoreText => scoreText;
        /// <summary>v1.1.5: the highest difficulty tier (1-5) a formal run has cleared; 0 before the first clear.
        /// v1.1.6 (RULES_DELTA 9.3-c): the standard set's; <see cref="HighestDifficultyClearedIn"/> gives any set's.</summary>
        public int HighestDifficultyCleared => tiers[0];
        /// <summary>What the last load found wrong (for the log only), or null.</summary>
        public string LastLoadIssue { get; private set; }
        /// <summary>What the last failed write reported (for the log only), or null.</summary>
        public string LastWriteIssue { get; private set; }
        /// <summary>
        /// v1.1.5 (review rounds 6 and 7): why the last write could not use the record's lock file (for the log only), or null.
        /// The write was then not made: it is pending, with <see cref="LastWriteIssue"/> saying so.
        /// </summary>
        public string LastLockIssue { get; private set; }
        /// <summary>
        /// The file does not hold the record in memory, so the next formal note writes it even when the record does not rise:
        /// a write failed, or (v1.1.5, review round 4 F09) the file was damaged when read, or missing while the backup was read,
        /// or (review round 5 F11) a write was due while the file, or the backup standing in for it, could not be read.
        /// </summary>
        public bool PendingWrite { get; private set; }
        /// <summary>v1.1.5: the tier the last note opened (a formal RunWon above every tier cleared before), else 0.
        /// v1.1.6: a tier of the noted run's starting set, named by <see cref="ClearedSetByLastNote"/>.</summary>
        public int ClearedByLastNote { get; private set; }
        /// <summary>v1.1.6: the starting set whose tier the last note cleared (with <see cref="ClearedByLastNote"/>), else null.</summary>
        public string ClearedSetByLastNote { get; private set; }
        /// <summary>
        /// v1.1.5 (review round 5): the file, or the backup standing in for a damaged or missing file, could not be read when
        /// last looked at (another program held it), so memory may hold less than the file. <see cref="Recheck"/> looks again.
        /// </summary>
        public bool ReadBlocked { get; private set; }
        // The score as the canonical decimal it was read or noted as, and its value once parsed (v1.1.5, review round 5).
        private string scoreText = "0";
        private BigInteger? scoreValue;
        // v1.1.6 (RULES_DELTA 9.3-c): per starting set (in GameConfig.StartingSetIds order, the standard set first) the highest
        // tier cleared and, per difficulty tier, the endless stages cleared.
        private readonly int[] tiers = new int[SetIds.Length];
        private readonly int[,] endless = new int[SetIds.Length, MaxDifficultyTier];

        public FormalRecordStore(string path)
        {
            RecordPath = path;
            Load();
        }

        /// <summary>Reads the file again. Never throws; a missing file is an empty record.</summary>
        public void Load()
        {
            // v1.1.5 (review round 6, F15): read while holding the lock, never halfway through another store's write, when the
            // file may be between its old and its new name and the older backup would be read instead.
            lock (ProcessGate) { using (ReadLock(LockWaitMilliseconds, out _)) LoadNow(); }
        }
        private void LoadNow()
        {
            LastLoadIssue = null; PendingWrite = false; ReadBlocked = false;
            SetScore("0"); Array.Clear(tiers, 0, tiers.Length); Array.Clear(endless, 0, endless.Length);
            if (string.IsNullOrEmpty(RecordPath)) return;
            var main = Inspect(RecordPath, out string body, out string issue);
            if (main == FileKind.Sound) { Take(body); return; }
            if (main != FileKind.Missing) LastLoadIssue = issue;
            var backupKind = Inspect(RecordPath + ".backup", out string backup, out _);
            bool fromBackup = backupKind == FileKind.Sound;
            if (fromBackup) Take(backup);
            ReadBlocked = main == FileKind.Unreadable || backupKind == FileKind.Unreadable;
            // v1.1.5 (independent review round 4, F09): the file does not hold this record, so the next formal note writes it
            // even when nothing rises. A damaged file used to stay until a higher record came, and kept reporting damage.
            PendingWrite = main != FileKind.Missing || fromBackup;
        }
        private void Take(string body)
        {
            if (!TryReadRecord(body, out var record)) return;
            SetScore(record.score); Array.Copy(record.tiers, tiers, tiers.Length); Array.Copy(record.endless, endless, endless.Length);
        }
        private void SetScore(string canonical) { scoreText = canonical; scoreValue = null; }

        /// <summary>
        /// v1.1.5 (review round 5): when the last look could not read the file, or the backup standing in for it, looks again
        /// and takes in the higher of each value it now holds, so a file another program held for a moment does not keep tiers
        /// locked until the next formal note. Writes nothing and never lowers a value; does nothing when nothing was blocked.
        /// </summary>
        public void Recheck()
        {
            if (!ReadBlocked || string.IsNullOrEmpty(RecordPath)) return;
            lock (ProcessGate) { using (ReadLock(LockWaitMilliseconds, out _)) RecheckNow(); }
        }
        private void RecheckNow()
        {
            var main = Inspect(RecordPath, out string body, out _);
            if (main == FileKind.Unreadable) return;
            if (main != FileKind.Sound && Inspect(RecordPath + ".backup", out body, out _) == FileKind.Unreadable) return;
            ReadBlocked = false;
            if (body != null) Merge(body);
            if (main == FileKind.Sound && Holds(body)) PendingWrite = false;
        }

        /// <summary>
        /// Takes the highest hand of a run into the record. Only a formal run counts: a debug workspace, a debug run
        /// or practice changes nothing and writes nothing. Returns true when the record rose.
        /// </summary>
        public bool NoteRun(RunState state, bool practice = false)
        {
            ClearedByLastNote = 0; ClearedSetByLastNote = null;
            if (state == null || practice || state.isDebug || state.debugWorkspace) return false;
            // v1.1.5: a formal run that reached RunWon clears its difficulty tier (the higher record is kept).
            // v1.1.6 (RULES_DELTA 9.3-b): the tier of the run's own starting set (a run without one is a standard run, as
            // NewRun makes it); a set this version does not know clears nothing, like an unknown difficulty.
            int set = SetIndex(state.startingSetId);
            // v1.1.6 (RULES_DELTA 10.1-a, M3): a run in endless mode, or one that ended there, has cleared its tier too (a note
            // retried after a failed write may first see the run once it has entered endless mode).
            int tier = (state.phase == "RunWon" || state.endless) && set >= 0 ? DifficultyTier(state.difficultyId) : 0;
            bool cleared = tier > (set >= 0 ? tiers[set] : MaxDifficultyTier);
            if (cleared) { tiers[set] = tier; ClearedByLastNote = tier; ClearedSetByLastNote = SetIds[set]; }
            // v1.1.6 (RULES_DELTA 10.4-b, A25): the endless stages the run has cleared so far (RunState.EndlessStagesCleared:
            // N - 1 once it stopped at stage N) raise this set's endless record at this difficulty, never lower it.
            int stages = state.EndlessStagesCleared();
            bool endlessRose = tier > 0 && stages > endless[set, tier - 1];
            if (endlessRose) endless[set, tier - 1] = stages;
            bool rose = Raise(state.highestHandScore, cleared || endlessRose);
            return rose || cleared || endlessRose;
        }

        /// <summary>
        /// v1.1.6 (RULES_DELTA 9.3-c, 10.4-b): raises the endless record of a starting set at a difficulty to the endless stages
        /// cleared, when that is more than it holds, and writes it like any other value. Returns true when it rose. (M3: a
        /// formal run's count is taken by <see cref="NoteRun"/> from the run state on every note; this is the direct form.)
        /// </summary>
        public bool RaiseEndless(string setId, string difficultyId, int stagesCleared)
        {
            int set = SetIndex(setId), tier = DifficultyTier(difficultyId);
            bool rose = set >= 0 && tier > 0 && stagesCleared > endless[set, tier - 1];
            if (rose) endless[set, tier - 1] = stagesCleared;
            Raise(null, rose);
            return rose;
        }

        /// <summary>v1.1.5: the tier number of a difficulty id ("D1" -> 1 ... "D5" -> 5); 0 for anything else.</summary>
        public static int DifficultyTier(string difficultyId)
            => difficultyId != null && difficultyId.Length == 2 && difficultyId[0] == 'D' && difficultyId[1] >= '1' && difficultyId[1] <= (char)('0' + MaxDifficultyTier) ? difficultyId[1] - '0' : 0;
        /// <summary>v1.1.5: tier 1 is always open; tier n once tier n - 1 has been cleared. v1.1.6: of the standard set.</summary>
        public bool IsDifficultyUnlocked(int tier) => tier >= 1 && tier <= MaxDifficultyTier && tier <= HighestDifficultyCleared + 1;

        // ---- v1.1.6 (RULES_DELTA 9.3-a, 9.3-b, 9.3-d): what the new-run panel reads; it never works these out itself ----
        /// <summary>The place of a set id in GameConfig.StartingSetIds; null or empty is the standard set; -1 for an unknown id.</summary>
        public static int SetIndex(string setId) => string.IsNullOrEmpty(setId) ? 0 : Array.IndexOf(SetIds, setId);
        /// <summary>The highest tier (1-5) a formal run of this set has cleared; 0 before its first clear or for an unknown set.</summary>
        public int HighestDifficultyClearedIn(string setId) { int k = SetIndex(setId); return k < 0 ? 0 : tiers[k]; }
        /// <summary>9.3-a: the standard set is always open; the others (six since p1.1.7) once the standard set has cleared any tier.</summary>
        public bool IsStartingSetUnlocked(string setId) { int k = SetIndex(setId); return k == 0 || (k > 0 && tiers[0] >= 1); }
        /// <summary>9.3-b: the highest tier of this set that can be chosen (tier 1 once the set is open, then one above the set's
        /// own highest clear, at most 5); 0 while the set is not open or for an unknown set.</summary>
        public int HighestUnlockedTier(string setId) => IsStartingSetUnlocked(setId) ? Math.Min(MaxDifficultyTier, tiers[SetIndex(setId)] + 1) : 0;
        /// <summary>9.3-a, 9.3-b: whether this tier of this set can be chosen.</summary>
        public bool IsDifficultyUnlocked(string setId, int tier) => tier >= 1 && tier <= HighestUnlockedTier(setId);
        /// <summary>10.4-b, A25: the endless stages a formal run of this set cleared at this difficulty (0: none recorded).</summary>
        public int EndlessStagesCleared(string setId, string difficultyId) { int k = SetIndex(setId), t = DifficultyTier(difficultyId); return k < 0 || t == 0 ? 0 : endless[k, t - 1]; }

        /// <summary>Raises the record to this score when it is higher (a canonical decimal string). Returns true when it rose.</summary>
        public bool Raise(string score) => Raise(score, false);
        private bool Raise(string score, bool otherChange)
        {
            // Canonical decimals compare as text, so the noted score is not parsed either.
            bool rose = score != null && IsCanonical(score, 0, score.Length) && CompareScores(score, scoreText) > 0;
            if (rose) SetScore(score);
            if (rose || otherChange || PendingWrite || !FileHoldsRecord()) Persist();
            return rose;
        }

        /// <summary>
        /// v1.1.5 (independent review round 5, F13): whether the record file still holds the record in memory. Asked on every
        /// formal note that would otherwise write nothing, so a file damaged, removed or lowered after the load is written again
        /// at the next one, not only when a record rises. A file that cannot be read now is left for a later note.
        /// </summary>
        private bool FileHoldsRecord()
        {
            if (string.IsNullOrEmpty(RecordPath)) return true;
            // v1.1.5 (review round 6, F15): the look is taken with the lock held, so it never makes another store's replace
            // fail. While another store holds it (writing, or reading at that moment), the look is left for the next note rather
            // than waited for on every command.
            lock (ProcessGate)
            {
                using (ReadLock(0, out bool held))
                {
                    if (held) return true;
                    switch (Inspect(RecordPath, out string body, out _))
                    {
                        case FileKind.Sound:
                            return Holds(body);
                        case FileKind.Missing:
                            // An empty record needs no file, unless a backup is there to be written back.
                            return scoreText == "0" && IsEmptyTable() && !File.Exists(RecordPath + ".backup");
                        case FileKind.Unreadable:
                            return true;
                        default:
                            return false;
                    }
                }
            }
        }
        /// <summary>Whether a sound record's text holds exactly the record in memory (compared as text, nothing parsed).
        /// v1.1.6: every value of every set as it reads (9.3-e).</summary>
        private bool Holds(string body)
        {
            if (!TryReadRecord(body, out var record) || record.score != scoreText) return false;
            for (int k = 0; k < tiers.Length; k++) if (record.tiers[k] != tiers[k]) return false;
            for (int k = 0; k < tiers.Length; k++) for (int t = 0; t < MaxDifficultyTier; t++) if (record.endless[k, t] != endless[k, t]) return false;
            return true;
        }
        private bool IsEmptyTable()
        {
            foreach (int tier in tiers) if (tier != 0) return false;
            foreach (int stages in endless) if (stages != 0) return false;
            return true;
        }
        /// <summary>Takes the higher of each value a sound record's text holds: a record never goes down. v1.1.6: per set and
        /// per endless entry; the last note's clear is not its own when the file already holds that set's tier.</summary>
        private void Merge(string body)
        {
            if (!TryReadRecord(body, out var record)) return;
            if (CompareScores(record.score, scoreText) > 0) SetScore(record.score);
            int cleared = SetIndex(ClearedSetByLastNote);
            if (ClearedSetByLastNote != null && cleared >= 0 && record.tiers[cleared] >= ClearedByLastNote) { ClearedByLastNote = 0; ClearedSetByLastNote = null; }
            for (int k = 0; k < tiers.Length; k++)
            {
                if (record.tiers[k] > tiers[k]) tiers[k] = record.tiers[k];
                for (int t = 0; t < MaxDifficultyTier; t++) if (record.endless[k, t] > endless[k, t]) endless[k, t] = record.endless[k, t];
            }
        }

        /// <summary>A canonical decimal: digits only, no sign, no leading zero except "0" itself.</summary>
        public static bool TryParseScore(string text, out BigInteger value)
        {
            value = BigInteger.Zero;
            if (text == null || !IsCanonical(text, 0, text.Length)) return false;
            value = ParseCanonical(text); return true;
        }
        private static bool IsCanonical(string s, int at, int length)
        {
            if (length < 1 || (length > 1 && s[at] == '0')) return false;
            for (int k = at; k < at + length; k++) if (s[k] < '0' || s[k] > '9') return false;
            return true;
        }
        private static BigInteger ParseCanonical(string digits) => BigInteger.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
        /// <summary>Canonical decimals compare by length, then digit by digit.</summary>
        private static int CompareScores(string a, string b) => a.Length != b.Length ? a.Length.CompareTo(b.Length) : string.CompareOrdinal(a, b);

        /// <summary>
        /// The value a record file's text holds. A JSON object without the field is an older record: 0. Anything
        /// that is not an object, or a field that is not a canonical decimal, is damage.
        /// </summary>
        public static bool TryParseRecord(string text, out BigInteger value) => TryParseRecord(text, out value, out _);
        /// <summary>v1.1.5: both values. A missing difficulty field is 0; anything but a whole number 0-5 is damage.
        /// v1.1.6: the standard set's tier as 9.3-e reads it (in a "schema" 2 file, the larger of a sound sets.std and the
        /// top-level member, 13.1 A29).</summary>
        public static bool TryParseRecord(string text, out BigInteger value, out int cleared)
        {
            value = BigInteger.Zero; cleared = 0;
            if (!TryReadRecord(Body(text), out var record)) return false;
            value = ParseCanonical(record.score); cleared = record.tiers[0]; return true;
        }
        /// <summary>v1.1.6 (RULES_DELTA 9.3-e): the tier of every starting set (GameConfig.StartingSetIds order) and the endless
        /// stages of every set and difficulty (indexed by tier - 1) a record file's text holds; false when it is damaged.</summary>
        public static bool TryParseSets(string text, out int[] setTiers, out int[,] endlessStages)
        {
            setTiers = new int[SetIds.Length]; endlessStages = new int[SetIds.Length, MaxDifficultyTier];
            if (!TryReadRecord(Body(text), out var record)) return false;
            setTiers = record.tiers; endlessStages = record.endless; return true;
        }
        /// <summary>
        /// v1.1.5 (independent review round 4, F09): the object's text without one opening byte-order mark and without JSON
        /// whitespace around it. string.Trim also took away form feeds, vertical tabs and Unicode spaces, so a file with one of
        /// them after the object read as sound.
        /// </summary>
        private static string Body(string text)
        {
            string s = text ?? "";
            if (s.Length > 0 && s[0] == '﻿') s = s.Substring(1);
            return s.Trim(JsonSpace);
        }
        /// <summary>
        /// v1.1.5 (independent review round 3, F07): the whole text must be one well-formed JSON object, and the two values
        /// are read from its own top-level members. Matching the two fields anywhere in a text that only began with "{" and
        /// ended with "}" read a record with a broken separator (one changed character) as sound, so a damaged file could
        /// keep higher tiers open. A field given twice is damage too. The positions of the two values are returned so a
        /// write changes exactly those members. The score is returned as its canonical digits ("0" when the member is
        /// missing); no number is parsed here.
        /// v1.1.6 (RULES_DELTA 9.3-c, 9.3-e): two more members of the object's own, each at most once: "schema" (missing is 1;
        /// it must be the number 1 or 2, so a newer schema is damage too) and "sets" (read in a "schema" 2 file only, where it
        /// must be an object; the entries are read by <see cref="ReadSets"/>). The standard set's tier is the larger of sets.std
        /// (when that entry is sound) and the top-level member.
        /// </summary>
        private static bool TryReadRecord(string body, out RecordText record)
        {
            record = new RecordText();
            var members = new List<Member>();
            int end = 0;
            if (!TryScanObject(body, ref end, members) || end != body.Length) return false;
            foreach (var m in members)
            {
                // A key is compared by what it says, so an escaped spelling of a field name is that field (and a second one).
                if (m.key == Field) { if (record.scoreAt >= 0) return false; record.scoreAt = m.at; record.scoreLength = m.length; }
                else if (m.key == DifficultyField) { if (record.tierAt >= 0) return false; record.tierAt = m.at; record.tierLength = m.length; }
                else if (m.key == SchemaField) { if (record.schemaAt >= 0) return false; record.schemaAt = m.at; record.schemaLength = m.length; }
                else if (m.key == SetsField) { if (record.setsAt >= 0) return false; record.setsAt = m.at; record.setsLength = m.length; }
            }
            if (record.scoreAt >= 0)
            {
                // A JSON string of canonical digits; an escape or any other value type is not a canonical decimal.
                if (record.scoreLength < 3 || body[record.scoreAt] != '"' || !IsCanonical(body, record.scoreAt + 1, record.scoreLength - 2)) return false;
                record.score = body.Substring(record.scoreAt + 1, record.scoreLength - 2);
            }
            if (record.tierAt >= 0 && !TryTier(body, record.tierAt, record.tierLength, out record.tiers[0])) { record.score = "0"; return false; }
            if (record.schemaAt >= 0)
            {
                // A whole number written as digits; 1 and 2 are the schemas this version reads. A newer one is not read.
                if (!IsCanonical(body, record.schemaAt, record.schemaLength)) return false;
                string schema = body.Substring(record.schemaAt, record.schemaLength);
                if (schema != "1" && schema != "2") { record.newerSchema = schema != "0"; return false; }
                record.schema = schema[0] - '0';
            }
            if (record.schema == 2 && record.setsAt >= 0)
            {
                if (body[record.setsAt] != '{') return false;
                ReadSets(body, record);
            }
            return true;
        }

        /// <summary>What one read of a record's text found: the values, the schema and the place of each own member (-1: missing).</summary>
        private sealed class RecordText
        {
            public string score = "0";
            public int schema = 1;
            public bool newerSchema;
            public readonly int[] tiers = new int[SetIds.Length];
            public readonly int[,] endless = new int[SetIds.Length, MaxDifficultyTier];
            public int scoreAt = -1, scoreLength, tierAt = -1, tierLength, schemaAt = -1, schemaLength, setsAt = -1, setsLength;
            /// <summary>v1.1.6 (RULES_DELTA 13.1 A29, M2 reading R-08): the members of "sets" under ids this version does not
            /// know, each as written (key, colon and value), in file order; a write keeps them.</summary>
            public readonly List<string> otherSets = new List<string>();
        }
        private struct Member { public string key; public int keyAt, at, length; }

        /// <summary>
        /// v1.1.6 (RULES_DELTA 9.3-e): the entries of "sets". An id that is not a starting set is ignored (and kept as written
        /// for the next write, reading A29 / R-08). A starting set given once with a sound entry takes its values; given more
        /// than once, or with an entry that is not sound, it has no record (the standard set then keeps the top-level tier). A
        /// sound entry is an object whose own "highestDifficultyCleared" (0-5, missing 0) and "endless" (an object, missing
        /// empty) are given at most once each; an "endless" key that is not D1-D5 is ignored, and a known one is given at most
        /// once with a whole number of stages 0 to 2^31 - 1. Other members of an entry are ignored.
        /// Reading A29 / R-04: the standard set's tier is the larger of a sound sets.std and the top-level member. An older game
        /// (V1.1.5) keeps "sets" as it is and raises the top-level member alone, so a tier it recorded is not lost here.
        /// </summary>
        private static void ReadSets(string body, RecordText record)
        {
            var sets = new List<Member>(); int i = record.setsAt;
            TryScanObject(body, ref i, sets); // the whole text is one sound object, so this one is too
            var count = new int[SetIds.Length];
            foreach (var m in sets) { int k = Array.IndexOf(SetIds, m.key); if (k >= 0) count[k]++; }
            foreach (var m in sets)
            {
                int k = Array.IndexOf(SetIds, m.key);
                if (k < 0) { record.otherSets.Add(body.Substring(m.keyAt, m.at + m.length - m.keyAt)); continue; }
                if (count[k] != 1 || !TryReadSet(body, m, out int tier, out int[] stages)) continue;
                record.tiers[k] = k == 0 ? Math.Max(record.tiers[0], tier) : tier; // SetIds[0] is the standard set
                for (int t = 0; t < MaxDifficultyTier; t++) record.endless[k, t] = stages[t];
            }
        }
        private static bool TryReadSet(string body, Member entry, out int tier, out int[] stages)
        {
            tier = 0; stages = new int[MaxDifficultyTier];
            if (body[entry.at] != '{') return false;
            var members = new List<Member>(); int i = entry.at; TryScanObject(body, ref i, members);
            bool tierSeen = false, endlessSeen = false;
            foreach (var m in members)
            {
                if (m.key == DifficultyField) { if (tierSeen || !TryTier(body, m.at, m.length, out tier)) return false; tierSeen = true; }
                else if (m.key == EndlessField)
                {
                    if (endlessSeen || body[m.at] != '{') return false; endlessSeen = true;
                    var played = new List<Member>(); int j = m.at; TryScanObject(body, ref j, played);
                    var seen = new bool[MaxDifficultyTier];
                    foreach (var d in played)
                    {
                        int t = DifficultyTier(d.key); if (t == 0) continue;
                        if (seen[t - 1] || !TryCount(body, d.at, d.length, out stages[t - 1])) return false;
                        seen[t - 1] = true;
                    }
                }
            }
            return true;
        }
        /// <summary>A tier: the single digit 0-5.</summary>
        private static bool TryTier(string s, int at, int length, out int tier)
        {
            tier = 0; char digit = s[at];
            if (length != 1 || digit < '0' || digit > (char)('0' + MaxDifficultyTier)) return false;
            tier = digit - '0'; return true;
        }
        /// <summary>A count of endless stages: a whole number written as digits, 0 to int.MaxValue.</summary>
        private static bool TryCount(string s, int at, int length, out int count)
        {
            count = 0;
            if (!IsCanonical(s, at, length) || length > 10) return false;
            long value = long.Parse(s.Substring(at, length), NumberStyles.None, CultureInfo.InvariantCulture);
            if (value > int.MaxValue) return false;
            count = (int)value; return true;
        }

        /// <summary>
        /// Scans one JSON object starting at s[i] and leaves i after its closing brace; the object's own members (key as it
        /// reads, place and length of the value) are added to <paramref name="members"/>. False when it is not one sound object.
        /// </summary>
        private static bool TryScanObject(string s, ref int i, List<Member> members)
        {
            if (i >= s.Length || s[i] != '{') return false;
            i++; SkipSpace(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return true; }
            while (true)
            {
                int keyAt = i;
                if (!SkipString(s, ref i)) return false;
                string key = Unescape(s.Substring(keyAt + 1, i - keyAt - 2));
                SkipSpace(s, ref i);
                if (i >= s.Length || s[i] != ':') return false;
                i++; SkipSpace(s, ref i);
                int valueAt = i;
                if (!SkipValue(s, ref i)) return false;
                members.Add(new Member { key = key, keyAt = keyAt, at = valueAt, length = i - valueAt });
                SkipSpace(s, ref i);
                if (i >= s.Length) return false;
                if (s[i] == ',') { i++; SkipSpace(s, ref i); continue; }
                if (s[i] != '}') return false;
                i++; return true;
            }
        }
        /// <summary>The text of a string body that <see cref="SkipString"/> accepted, its escapes resolved.</summary>
        private static string Unescape(string raw)
        {
            if (raw.IndexOf('\\') < 0) return raw;
            var text = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] != '\\') { text.Append(raw[i]); continue; }
                char c = raw[++i];
                switch (c)
                {
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'u': text.Append((char)int.Parse(raw.Substring(i + 1, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)); i += 4; break;
                    default: text.Append(c); break; // " \ /
                }
            }
            return text.ToString();
        }
        private static void SkipSpace(string s, ref int i) { while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\n' || s[i] == '\r')) i++; }
        private static bool SkipString(string s, ref int i)
        {
            if (i >= s.Length || s[i] != '"') return false;
            for (i++; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '"') { i++; return true; }
                if (c < ' ') return false;
                if (c != '\\') continue;
                if (++i >= s.Length) return false;
                if (s[i] == 'u')
                {
                    if (i + 4 >= s.Length) return false;
                    for (int k = 1; k <= 4; k++) if (!Uri.IsHexDigit(s[i + k])) return false;
                    i += 4;
                }
                else if ("\"\\/bfnrt".IndexOf(s[i]) < 0) return false;
            }
            return false;
        }
        /// <summary>
        /// One JSON value. v1.1.5 (review round 5): containers are tracked on a stack, not by recursion, so a sound file nests
        /// as deep as its size allows. A depth limit of 32 read legal JSON nested deeper as damage, and the next formal note then
        /// wrote the backup's lower record over it.
        /// </summary>
        private static bool SkipValue(string s, ref int i)
        {
            var open = new Stack<char>();
            while (true)
            {
                if (i >= s.Length) return false;
                char c = s[i];
                if (c == '{' || c == '[')
                {
                    char close = c == '{' ? '}' : ']';
                    i++; SkipSpace(s, ref i);
                    if (i < s.Length && s[i] == close) i++;
                    else
                    {
                        open.Push(close);
                        if (close == '}' && !SkipKey(s, ref i)) return false;
                        continue;
                    }
                }
                else if (c == '"') { if (!SkipString(s, ref i)) return false; }
                else if (!SkipScalar(s, ref i)) return false;
                // A value is complete: close what it completes, or go on to the next element of the innermost container.
                while (true)
                {
                    if (open.Count == 0) return true;
                    SkipSpace(s, ref i);
                    if (i >= s.Length) return false;
                    char close = open.Peek();
                    if (s[i] == ',')
                    {
                        i++; SkipSpace(s, ref i);
                        if (close == '}' && !SkipKey(s, ref i)) return false;
                        break;
                    }
                    if (s[i] != close) return false;
                    i++; open.Pop();
                }
            }
        }
        /// <summary>An object member's key and colon, with the space after it.</summary>
        private static bool SkipKey(string s, ref int i)
        {
            if (!SkipString(s, ref i)) return false;
            SkipSpace(s, ref i);
            if (i >= s.Length || s[i] != ':') return false;
            i++; SkipSpace(s, ref i); return true;
        }
        private static bool SkipScalar(string s, ref int i)
        {
            foreach (string word in Literals)
                if (i + word.Length <= s.Length && string.CompareOrdinal(s, i, word, 0, word.Length) == 0) { i += word.Length; return true; }
            return SkipNumber(s, ref i);
        }
        private static readonly string[] Literals = { "true", "false", "null" };
        private static bool Digit(char c) => c >= '0' && c <= '9';
        private static bool SkipNumber(string s, ref int i)
        {
            if (i < s.Length && s[i] == '-') i++;
            if (i >= s.Length || !Digit(s[i])) return false;
            if (s[i] == '0') i++; else while (i < s.Length && Digit(s[i])) i++;
            if (i < s.Length && s[i] == '.') { i++; if (i >= s.Length || !Digit(s[i])) return false; while (i < s.Length && Digit(s[i])) i++; }
            if (i < s.Length && (s[i] == 'e' || s[i] == 'E'))
            {
                i++; if (i < s.Length && (s[i] == '+' || s[i] == '-')) i++;
                if (i >= s.Length || !Digit(s[i])) return false;
                while (i < s.Length && Digit(s[i])) i++;
            }
            return true;
        }

        /// <summary>What one look at a record file found.</summary>
        private enum FileKind { Missing, Sound, Damaged, Unreadable }
        /// <summary>
        /// One look at a record file, by the strict reading (v1.1.5, review round 4 F09): the text is strict UTF-8, one opening
        /// byte-order mark and JSON whitespace around one sound object. A file larger than a record can be, a byte that is not
        /// UTF-8 and anything that is not one sound object are Damaged. v1.1.5 (review round 5, F11): a file that is there but
        /// cannot be opened or read now (another program holds it, access is denied) is Unreadable, which is not damage: what
        /// it holds is unknown, so it is neither replaced nor read as empty. No number is parsed. Never throws.
        /// </summary>
        private static FileKind Inspect(string path, out string body, out string issue)
        {
            body = null; issue = null;
            try
            {
                if (!File.Exists(path)) return FileKind.Missing;
                if (new FileInfo(path).Length > MaxFileBytes) { issue = "record file is too large: " + path; return FileKind.Damaged; }
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.LongLength > MaxFileBytes) { issue = "record file is too large: " + path; return FileKind.Damaged; }
                string text = Body(StrictUtf8.GetString(bytes));
                if (TryReadRecord(text, out var record)) { body = text; return FileKind.Sound; }
                // v1.1.6 (RULES_DELTA 9.3-e): a newer schema is read like damage (only the standard set's tier 1, or the backup)
                // and replaced at the next write; it is named apart in the log.
                issue = (record.newerSchema ? "record file has a schema newer than " + Schema + ": " : "record file is damaged: ") + path; return FileKind.Damaged;
            }
            catch (DecoderFallbackException) { issue = "record file is not UTF-8: " + path; return FileKind.Damaged; }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) { return FileKind.Missing; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
            { issue = e.Message; return FileKind.Unreadable; }
        }

        /// <summary>The file text with the field set: other fields of a sound existing file stay as they are.
        /// v1.1.6 (RULES_DELTA 9.3-c): the file is written as "schema" 2: the four own members "schema", the score, the top-level
        /// tier (the standard set's, equal to sets.std) and "sets" (every starting set in order, each with its tier and the
        /// endless stages of the difficulties it has played). Their values are replaced in place; the missing ones are added
        /// at the front in that order. "sets" is written from memory for every starting set; the members of a "schema" 2
        /// file's "sets" under ids this version does not know follow them as they were written (reading A29 / R-08), so a set
        /// a later version adds survives a write here. Other members of a known set's entry are not kept.</summary>
        private string Compose(string existing)
        {
            string schemaValue = Schema.ToString(CultureInfo.InvariantCulture), scoreValue = "\"" + scoreText + "\"";
            string tierValue = HighestDifficultyCleared.ToString(CultureInfo.InvariantCulture), setsValue;
            if (existing != null && TryReadRecord(existing, out var record))
            {
                setsValue = SetsText(record.otherSets);
                // v1.1.5 (F07): the values of the object's own members are replaced in place, the later one first so the
                // earlier positions still hold; a missing member is added at the front.
                var own = new[] {
                    (at: record.schemaAt, length: record.schemaLength, name: SchemaField, value: schemaValue),
                    (at: record.scoreAt, length: record.scoreLength, name: Field, value: scoreValue),
                    (at: record.tierAt, length: record.tierLength, name: DifficultyField, value: tierValue),
                    (at: record.setsAt, length: record.setsLength, name: SetsField, value: setsValue) };
                string text = existing;
                foreach (var m in own.Where(m => m.at >= 0).OrderByDescending(m => m.at)) text = Put(text, m.at, m.length, m.value);
                var missing = own.Where(m => m.at < 0).Select(m => "\"" + m.name + "\":" + m.value).ToArray();
                if (missing.Length > 0) text = Insert(text, string.Join(",", missing));
                return text + "\n";
            }
            setsValue = SetsText(null);
            return "{\"" + SchemaField + "\":" + schemaValue + ",\"" + Field + "\":" + scoreValue + ",\"" + DifficultyField + "\":" + tierValue + ",\"" + SetsField + "\":" + setsValue + "}\n";
        }
        /// <summary>v1.1.6 (RULES_DELTA 9.3-c): {"std":{"highestDifficultyCleared":3,"endless":{"D3":4}},"red":{...},...}: every
        /// starting set in order; a difficulty whose endless count is 0 (not played) is not written. <paramref name="others"/>:
        /// members kept as written (reading A29 / R-08), after the starting sets.</summary>
        private string SetsText(List<string> others)
        {
            var text = new StringBuilder("{");
            for (int k = 0; k < SetIds.Length; k++)
            {
                if (k > 0) text.Append(',');
                text.Append('"').Append(SetIds[k]).Append("\":{\"").Append(DifficultyField).Append("\":").Append(tiers[k].ToString(CultureInfo.InvariantCulture)).Append(",\"").Append(EndlessField).Append("\":{");
                bool first = true;
                for (int t = 0; t < MaxDifficultyTier; t++)
                {
                    if (endless[k, t] <= 0) continue;
                    if (!first) text.Append(','); first = false;
                    text.Append("\"D").Append((t + 1).ToString(CultureInfo.InvariantCulture)).Append("\":").Append(endless[k, t].ToString(CultureInfo.InvariantCulture));
                }
                text.Append("}}");
            }
            if (others != null) foreach (string member in others) text.Append(',').Append(member);
            return text.Append('}').ToString();
        }
        private static string Put(string text, int at, int length, string value) => at < 0 ? text : text.Substring(0, at) + value + text.Substring(at + length);
        private static string Insert(string objectText, string member)
        {
            string rest = objectText.Substring(1).TrimStart(JsonSpace);
            return "{" + member + (rest == "}" ? "" : ",") + rest;
        }

        private void Persist()
        {
            LastWriteIssue = null; LastLockIssue = null;
            if (string.IsNullOrEmpty(RecordPath)) return;
            // v1.1.5 (independent review round 6, F15): two stores writing at once each read the file, merged and replaced it,
            // so the later replace could put back a tier the other had just written, and neither saw a failure. The whole
            // read-merge-replace now runs while this store holds the record's lock; another store's write waits for it.
            lock (ProcessGate)
            {
                RecordLock gate = null;
                try
                {
                    string folder = Path.GetDirectoryName(RecordPath);
                    if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                    // After a wait that ran out, the next writes try once without waiting until the lock is had again, so a
                    // copy of the game that hangs while holding it does not stall every command.
                    switch (TryLock(true, lockWaitRanOut ? 0 : LockWaitMilliseconds, out gate, out string lockIssue))
                    {
                        case LockState.Busy:
                            lockWaitRanOut = true; Defer("record file is being written by another copy of the game: " + RecordPath); return;
                        case LockState.Unusable:
                            // v1.1.5 (review round 7, F19): never written past. A write without the lock could replace what
                            // another copy had just written with the older text this one read.
                            LastLockIssue = lockIssue; Defer("record lock could not be used, so the record was not written: " + lockIssue); return;
                    }
                    lockWaitRanOut = false;
                    PersistLocked();
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
                { PendingWrite = true; LastWriteIssue = e.Message; }
                finally { gate?.Dispose(); }
            }
        }

        private string LockPath => RecordPath + ".lock";
        private bool lockWaitRanOut;
        // A lock held elsewhere (a lock violation) and a file opened elsewhere without sharing (a sharing violation) arrive as a
        // plain IOException; its subclasses (a missing file or folder, a path too long) do not.
        private static bool Busy(IOException e) => e.GetType() == typeof(IOException);

        // CA1416 is about Microsoft's .NET runtime, which has no FileStream.Lock on macOS. The game runs on Unity's Mono, where
        // it is a POSIX record lock (fcntl F_SETLK) on macOS and LockFile on Windows; the .NET validation host runs on Windows.
#pragma warning disable CA1416
        private enum LockState { Held, Busy, Unusable }
        /// <summary>The record's lock while held: its file, open, with its first byte locked. Dispose lets it go.</summary>
        private sealed class RecordLock : IDisposable
        {
            private FileStream file;
            public RecordLock(FileStream file) { this.file = file; }
            public void Dispose()
            {
                if (file == null) return;
                // Let go of the byte first: the system frees a lock left on a closed file only in its own time.
                try { file.Unlock(0, 1); } catch (Exception e) when (e is IOException || e is ObjectDisposedException || e is NotSupportedException) { }
                file.Dispose(); file = null;
            }
        }

        /// <summary>
        /// Takes the record's lock (v1.1.5, review rounds 6 and 7): opens the lock file for reading and writing, shared, and locks
        /// its first byte, which no other store, in this process or another copy of the game, can lock until this one lets it go.
        /// Waits up to <paramref name="waitMilliseconds"/> while another store holds it; Busy when it is still held then.
        /// Unusable when there is no lock to take: no lock file yet for a read (a read never creates one), or a lock file that
        /// cannot be opened for writing or locked (a folder by that name, a file this user may not write); a read then goes on
        /// without it, a write does not. A lock file left read-only is made writable first (writing is what the lock needs on
        /// macOS). The file stays beside the record once made: a store that had it open would otherwise lock a file no one else
        /// sees, and removing it after each write made a store that opened it at that moment fail instead of wait.
        /// </summary>
        private LockState TryLock(bool forWrite, int waitMilliseconds, out RecordLock gate, out string issue)
        {
            gate = null; issue = null;
            var clock = Stopwatch.StartNew();
            bool madeWritable = false;
            while (true)
            {
                FileStream file = null;
                try
                {
                    if (!forWrite && !File.Exists(LockPath)) return LockState.Unusable;
                    file = new FileStream(LockPath, forWrite ? FileMode.OpenOrCreate : FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
                    file.Lock(0, 1);
                    gate = new RecordLock(file); return LockState.Held;
                }
                catch (IOException e) when (Busy(e))
                {
                    file?.Dispose();
                    if (clock.ElapsedMilliseconds >= waitMilliseconds) return LockState.Busy;
                    Thread.Sleep(10);
                }
                catch (UnauthorizedAccessException e) when (forWrite && !madeWritable)
                {
                    // Once: a read-only lock file is made writable, and the open is tried again. Another copy may have made it
                    // writable a moment ago (the adversarial pass of round 7), so the open is tried again either way.
                    file?.Dispose(); madeWritable = true; issue = e.Message;
                    if (ReadOnlyFile(LockPath))
                        try { File.SetAttributes(LockPath, File.GetAttributes(LockPath) & ~FileAttributes.ReadOnly); }
                        catch (Exception again) when (again is IOException || again is UnauthorizedAccessException || again is System.Security.SecurityException || again is NotSupportedException || again is ArgumentException)
                        { issue = again.Message; return LockState.Unusable; }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
                {
                    file?.Dispose(); issue = e.Message; return LockState.Unusable;
                }
            }
        }
#pragma warning restore CA1416
        private static bool ReadOnlyFile(string path)
        {
            try { return File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException) { return false; }
        }

        /// <summary>
        /// The lock for a read (a load, <see cref="Recheck"/>, the look at the file on each note), never creating the lock file.
        /// <paramref name="held"/> is true when another store still holds it after the wait; the caller then reads without it
        /// (a load) or leaves the read for later (the look). Without a usable lock file the read goes on without the lock: a read
        /// changes no file. Dispose the result to let the lock go; it may be null.
        /// </summary>
        private IDisposable ReadLock(int waitMilliseconds, out bool held)
        {
            held = false;
            if (string.IsNullOrEmpty(RecordPath)) return null;
            held = TryLock(false, waitMilliseconds, out RecordLock gate, out _) == LockState.Busy;
            return gate;
        }

        /// <summary>The write itself, with the record's lock held: read the file now, merge, write a temporary file, swap it in.</summary>
        private void PersistLocked()
        {
            // v1.1.5 (review round 4, F09): the file is judged as it is now, by the same strict reading as a load. When it
            // is not sound, a sound backup is the text the write starts from, so its other members are kept.
            // v1.1.5 (review round 5, F11): a file that is there but cannot be read now is never replaced, and neither is a
            // missing or damaged file while the backup a load would read instead cannot be read: either may hold more than
            // memory. The write waits for a later note, as after a failed write.
            var main = Inspect(RecordPath, out string template, out string issue);
            if (main == FileKind.Unreadable) { Defer("record file could not be read, so it was not written: " + issue); return; }
            if (main != FileKind.Sound && Inspect(RecordPath + ".backup", out template, out issue) == FileKind.Unreadable)
            { Defer("record file could not be read, so it was not written: " + issue); return; }
            ReadBlocked = false;
            // A write never lowers a record: the file may hold more than memory (it could not be read at the load, or
            // another copy of the game wrote it since), so each value is the higher of the two.
            if (template != null) Merge(template);
            byte[] data = Utf8.GetBytes(Compose(template));
            // v1.1.5 (review round 5, F12): the file written must read back. A sound file near the size limit grew past it
            // (the closing line feed, a longer score), and the next load fell back to the older backup. Then the record is
            // written alone, without the other members; a record that does not fit even so is not written at all.
            if (data.LongLength > MaxFileBytes) data = Utf8.GetBytes(Compose(null));
            if (data.LongLength > MaxFileBytes) { Defer("record is too large to be written: " + RecordPath); return; }
            string temp = RecordPath + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            { file.Write(data, 0, data.Length); file.Flush(true); }
            // A damaged file is replaced without becoming the backup, so a sound backup survives it.
            if (File.Exists(RecordPath)) File.Replace(temp, RecordPath, main == FileKind.Sound ? RecordPath + ".backup" : null, true);
            else File.Move(temp, RecordPath);
            PendingWrite = false;
        }
        private void Defer(string issue) { PendingWrite = true; LastWriteIssue = issue; }
    }
}
