using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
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
    /// process - no longer write at the same time. A write holds the record's lock file ("&lt;record&gt;.lock", opened by one store at
    /// a time and left in place after the first write) from reading the file to replacing it, so it always merges what the
    /// other store wrote; a load, and the look at the file on every note, hold it while they read.
    /// No engine type is used, so the same code runs in the .NET validation host.
    ///
    /// v1.1.5 (docs/specs/v115/RULES_DELTA.md 8.3): a second value, highestDifficultyCleared (0-5), the highest
    /// difficulty tier a formal run has cleared (reached RunWon); tier n + 1 can be chosen once tier n is cleared. It
    /// only ever rises, is not tied to a configuration version, and reads as 0 when missing.
    /// </summary>
    public sealed class FormalRecordStore
    {
        public const string FileName = "formal-records.json";
        public const string Field = "historicalHighestHandScore";
        public const string DifficultyField = "highestDifficultyCleared";
        public const int MaxDifficultyTier = 5;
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
        /// <summary>v1.1.5: the highest difficulty tier (1-5) a formal run has cleared; 0 before the first clear.</summary>
        public int HighestDifficultyCleared { get; private set; }
        /// <summary>What the last load found wrong (for the log only), or null.</summary>
        public string LastLoadIssue { get; private set; }
        /// <summary>What the last failed write reported (for the log only), or null.</summary>
        public string LastWriteIssue { get; private set; }
        /// <summary>
        /// v1.1.5 (review round 6): why the last write could not open the record's lock file and went on without it, as
        /// writes did before the lock (for the log only), or null. Another copy of the game is not kept out meanwhile.
        /// </summary>
        public string LastLockIssue { get; private set; }
        /// <summary>
        /// The file does not hold the record in memory, so the next formal note writes it even when the record does not rise:
        /// a write failed, or (v1.1.5, review round 4 F09) the file was damaged when read, or missing while the backup was read,
        /// or (review round 5 F11) a write was due while the file, or the backup standing in for it, could not be read.
        /// </summary>
        public bool PendingWrite { get; private set; }
        /// <summary>v1.1.5: the tier the last note opened (a formal RunWon above every tier cleared before), else 0.</summary>
        public int ClearedByLastNote { get; private set; }
        /// <summary>
        /// v1.1.5 (review round 5): the file, or the backup standing in for a damaged or missing file, could not be read when
        /// last looked at (another program held it), so memory may hold less than the file. <see cref="Recheck"/> looks again.
        /// </summary>
        public bool ReadBlocked { get; private set; }
        // The score as the canonical decimal it was read or noted as, and its value once parsed (v1.1.5, review round 5).
        private string scoreText = "0";
        private BigInteger? scoreValue;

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
            SetScore("0"); HighestDifficultyCleared = 0;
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
            TryReadRecord(body, out string score, out int cleared, out _, out _, out _, out _);
            SetScore(score); HighestDifficultyCleared = cleared;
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
            ClearedByLastNote = 0;
            if (state == null || practice || state.isDebug || state.debugWorkspace) return false;
            // v1.1.5: a formal run that reached RunWon clears its difficulty tier (the higher record is kept).
            int tier = state.phase == "RunWon" ? DifficultyTier(state.difficultyId) : 0;
            bool cleared = tier > HighestDifficultyCleared;
            if (cleared) { HighestDifficultyCleared = tier; ClearedByLastNote = tier; }
            bool rose = Raise(state.highestHandScore, cleared);
            return rose || cleared;
        }

        /// <summary>v1.1.5: the tier number of a difficulty id ("D1" -> 1 ... "D5" -> 5); 0 for anything else.</summary>
        public static int DifficultyTier(string difficultyId)
            => difficultyId != null && difficultyId.Length == 2 && difficultyId[0] == 'D' && difficultyId[1] >= '1' && difficultyId[1] <= (char)('0' + MaxDifficultyTier) ? difficultyId[1] - '0' : 0;
        /// <summary>v1.1.5: tier 1 is always open; tier n once tier n - 1 has been cleared.</summary>
        public bool IsDifficultyUnlocked(int tier) => tier >= 1 && tier <= MaxDifficultyTier && tier <= HighestDifficultyCleared + 1;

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
                            return scoreText == "0" && HighestDifficultyCleared == 0 && !File.Exists(RecordPath + ".backup");
                        case FileKind.Unreadable:
                            return true;
                        default:
                            return false;
                    }
                }
            }
        }
        /// <summary>Whether a sound record's text holds exactly the record in memory (compared as text, nothing parsed).</summary>
        private bool Holds(string body)
            => TryReadRecord(body, out string score, out int tier, out _, out _, out _, out _) && score == scoreText && tier == HighestDifficultyCleared;
        /// <summary>Takes the higher of each value a sound record's text holds: a record never goes down.</summary>
        private void Merge(string body)
        {
            if (!TryReadRecord(body, out string fileScore, out int fileTier, out _, out _, out _, out _)) return;
            if (CompareScores(fileScore, scoreText) > 0) SetScore(fileScore);
            if (fileTier >= ClearedByLastNote) ClearedByLastNote = 0;
            if (fileTier > HighestDifficultyCleared) HighestDifficultyCleared = fileTier;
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
        /// <summary>v1.1.5: both values. A missing difficulty field is 0; anything but a whole number 0-5 is damage.</summary>
        public static bool TryParseRecord(string text, out BigInteger value, out int cleared)
        {
            value = BigInteger.Zero;
            if (!TryReadRecord(Body(text), out string score, out cleared, out _, out _, out _, out _)) return false;
            value = ParseCanonical(score); return true;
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
        /// </summary>
        private static bool TryReadRecord(string body, out string score, out int cleared, out int scoreAt, out int scoreLength, out int tierAt, out int tierLength)
        {
            score = "0"; cleared = 0;
            if (!TryScanRecord(body, out scoreAt, out scoreLength, out tierAt, out tierLength)) return false;
            if (scoreAt >= 0)
            {
                // A JSON string of canonical digits; an escape or any other value type is not a canonical decimal.
                if (scoreLength < 3 || body[scoreAt] != '"' || !IsCanonical(body, scoreAt + 1, scoreLength - 2)) return false;
                score = body.Substring(scoreAt + 1, scoreLength - 2);
            }
            if (tierAt < 0) return true;
            char digit = body[tierAt];
            if (tierLength != 1 || digit < '0' || digit > (char)('0' + MaxDifficultyTier)) { score = "0"; return false; }
            cleared = digit - '0'; return true;
        }

        /// <summary>Scans one JSON object that fills the whole text; -1 for a field that is not one of its members.</summary>
        private static bool TryScanRecord(string s, out int scoreAt, out int scoreLength, out int tierAt, out int tierLength)
        {
            scoreAt = tierAt = -1; scoreLength = tierLength = 0;
            int i = 0;
            if (s.Length == 0 || s[0] != '{') return false;
            i++; SkipSpace(s, ref i);
            if (i < s.Length && s[i] == '}') return i + 1 == s.Length;
            while (true)
            {
                int keyAt = i;
                if (!SkipString(s, ref i)) return false;
                // A key is compared by what it says, so an escaped spelling of a field name is that field (and a second one).
                string key = Unescape(s.Substring(keyAt + 1, i - keyAt - 2));
                SkipSpace(s, ref i);
                if (i >= s.Length || s[i] != ':') return false;
                i++; SkipSpace(s, ref i);
                int valueAt = i;
                if (!SkipValue(s, ref i)) return false;
                if (key == Field) { if (scoreAt >= 0) return false; scoreAt = valueAt; scoreLength = i - valueAt; }
                else if (key == DifficultyField) { if (tierAt >= 0) return false; tierAt = valueAt; tierLength = i - valueAt; }
                SkipSpace(s, ref i);
                if (i >= s.Length) return false;
                if (s[i] == ',') { i++; SkipSpace(s, ref i); continue; }
                return s[i] == '}' && i + 1 == s.Length;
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
                if (TryReadRecord(text, out _, out _, out _, out _, out _, out _)) { body = text; return FileKind.Sound; }
                issue = "record file is damaged: " + path; return FileKind.Damaged;
            }
            catch (DecoderFallbackException) { issue = "record file is not UTF-8: " + path; return FileKind.Damaged; }
            catch (Exception e) when (e is FileNotFoundException || e is DirectoryNotFoundException) { return FileKind.Missing; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
            { issue = e.Message; return FileKind.Unreadable; }
        }

        /// <summary>The file text with the field set: other fields of a sound existing file stay as they are.</summary>
        private string Compose(string existing)
        {
            string field = "\"" + Field + "\":\"" + scoreText + "\"";
            string tier = "\"" + DifficultyField + "\":" + HighestDifficultyCleared.ToString(CultureInfo.InvariantCulture);
            if (existing != null && TryReadRecord(existing, out _, out _, out int scoreAt, out int scoreLength, out int tierAt, out int tierLength))
            {
                // v1.1.5 (F07): the values of the object's own members are replaced in place, the later one first so the
                // earlier position still holds; a missing member is added at the front as before.
                string text = existing;
                string scoreValue = "\"" + scoreText + "\"";
                string tierValue = HighestDifficultyCleared.ToString(CultureInfo.InvariantCulture);
                if (scoreAt > tierAt) { text = Put(text, scoreAt, scoreLength, scoreValue); text = Put(text, tierAt, tierLength, tierValue); }
                else { text = Put(text, tierAt, tierLength, tierValue); text = Put(text, scoreAt, scoreLength, scoreValue); }
                if (scoreAt < 0) text = Insert(text, field);
                if (tierAt < 0) text = Insert(text, tier);
                return text + "\n";
            }
            return "{\"schema\":1," + field + "," + tier + "}\n";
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
                FileStream gate = null;
                try
                {
                    string folder = Path.GetDirectoryName(RecordPath);
                    if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                    // After a wait that ran out, the next writes try once without waiting until the lock is had again, so a
                    // copy of the game that hangs while holding it does not stall every command.
                    if (!TryLock(FileMode.OpenOrCreate, lockWaitRanOut ? 0 : LockWaitMilliseconds, out gate))
                    { lockWaitRanOut = true; Defer("record file is being written by another copy of the game: " + RecordPath); return; }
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
        // Sharing violations arrive as a plain IOException; its subclasses (a missing file or folder, a path too long) do not.
        private static bool Busy(IOException e) => e.GetType() == typeof(IOException);

        /// <summary>
        /// Opens the record's lock file for this store alone: no other store, in this process or another copy of the game, can
        /// open it until it is closed. Waits up to <paramref name="waitMilliseconds"/> while another store holds it; false
        /// when it is still held then. True with <paramref name="gate"/> null when there is no lock to take: no lock file yet
        /// for a read (a read never creates one), or a lock file that cannot be opened at all (a folder, a file this user may
        /// not read), when the store goes on without it as it did before the lock existed. The file stays beside the record
        /// once made: removing it after each write made a store that opened it at that moment fail instead of wait.
        /// </summary>
        private bool TryLock(FileMode mode, int waitMilliseconds, out FileStream gate)
        {
            gate = null;
            var clock = Stopwatch.StartNew();
            while (true)
            {
                try
                {
                    if (mode == FileMode.Open && !File.Exists(LockPath)) return true;
                    gate = new FileStream(LockPath, mode, FileAccess.Read, FileShare.None);
                    return true;
                }
                catch (IOException e) when (Busy(e))
                {
                    if (clock.ElapsedMilliseconds >= waitMilliseconds) return false;
                    Thread.Sleep(10);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
                {
                    // A read finding no usable lock file is usual (none before the first write); a write says so.
                    if (mode != FileMode.Open) LastLockIssue = e.Message;
                    return true;
                }
            }
        }

        /// <summary>
        /// The lock for a read (a load, <see cref="Recheck"/>, the look at the file on each note), never creating the lock file.
        /// <paramref name="held"/> is true when another store still holds it after the wait; the caller then reads without it
        /// (a load) or leaves the read for later (the look). Dispose the result to let the lock go; it may be null.
        /// </summary>
        private IDisposable ReadLock(int waitMilliseconds, out bool held)
        {
            held = false;
            if (string.IsNullOrEmpty(RecordPath)) return null;
            held = !TryLock(FileMode.Open, waitMilliseconds, out FileStream gate);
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
