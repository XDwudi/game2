using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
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

        public string RecordPath { get; }
        /// <summary>The all-time highest score of a single hand of formal runs; 0 before the first one.</summary>
        public BigInteger HistoricalHighestHandScore { get; private set; }
        /// <summary>v1.1.5: the highest difficulty tier (1-5) a formal run has cleared; 0 before the first clear.</summary>
        public int HighestDifficultyCleared { get; private set; }
        /// <summary>What the last load found wrong (for the log only), or null.</summary>
        public string LastLoadIssue { get; private set; }
        /// <summary>What the last failed write reported (for the log only), or null.</summary>
        public string LastWriteIssue { get; private set; }
        /// <summary>
        /// The file does not hold the record in memory, so the next formal note writes it even when the record does not rise:
        /// a write failed, or (v1.1.5, review round 4 F09) the file was damaged when read, or missing while the backup was read.
        /// </summary>
        public bool PendingWrite { get; private set; }
        /// <summary>v1.1.5: the tier the last note opened (a formal RunWon above every tier cleared before), else 0.</summary>
        public int ClearedByLastNote { get; private set; }

        public FormalRecordStore(string path)
        {
            RecordPath = path;
            Load();
        }

        /// <summary>Reads the file again. Never throws; a missing file is an empty record.</summary>
        public void Load()
        {
            LastLoadIssue = null; PendingWrite = false;
            HistoricalHighestHandScore = BigInteger.Zero; HighestDifficultyCleared = 0;
            if (string.IsNullOrEmpty(RecordPath)) return;
            if (TryReadFile(RecordPath, out var value, out int cleared, out bool exists, out string issue)) { HistoricalHighestHandScore = value; HighestDifficultyCleared = cleared; return; }
            if (exists) LastLoadIssue = issue;
            bool fromBackup = TryReadFile(RecordPath + ".backup", out value, out cleared, out _, out _);
            if (fromBackup) { HistoricalHighestHandScore = value; HighestDifficultyCleared = cleared; }
            // v1.1.5 (independent review round 4, F09): the file does not hold this record, so the next formal note writes it
            // even when nothing rises. A damaged file used to stay until a higher record came, and kept reporting damage.
            PendingWrite = exists || fromBackup;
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
            bool rose = false;
            if (TryParseScore(score, out var value))
            {
                rose = value > HistoricalHighestHandScore;
                if (rose) HistoricalHighestHandScore = value;
            }
            if (rose || otherChange || PendingWrite) Persist();
            return rose;
        }

        /// <summary>A canonical decimal: digits only, no sign, no leading zero except "0" itself.</summary>
        public static bool TryParseScore(string text, out BigInteger value)
        {
            value = BigInteger.Zero;
            if (string.IsNullOrEmpty(text) || (text.Length > 1 && text[0] == '0')) return false;
            foreach (char c in text) if (c < '0' || c > '9') return false;
            return BigInteger.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>
        /// The value a record file's text holds. A JSON object without the field is an older record: 0. Anything
        /// that is not an object, or a field that is not a canonical decimal, is damage.
        /// </summary>
        public static bool TryParseRecord(string text, out BigInteger value) => TryParseRecord(text, out value, out _);
        /// <summary>v1.1.5: both values. A missing difficulty field is 0; anything but a whole number 0-5 is damage.</summary>
        public static bool TryParseRecord(string text, out BigInteger value, out int cleared)
            => TryParseRecord(Body(text), out value, out cleared, out _, out _, out _, out _);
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
        /// write changes exactly those members.
        /// </summary>
        private static bool TryParseRecord(string body, out BigInteger value, out int cleared, out int scoreAt, out int scoreLength, out int tierAt, out int tierLength)
        {
            value = BigInteger.Zero; cleared = 0;
            if (!TryScanRecord(body, out scoreAt, out scoreLength, out tierAt, out tierLength)) return false;
            if (scoreAt >= 0)
            {
                // A JSON string of canonical digits; an escape or any other value type is not a canonical decimal.
                string score = body.Substring(scoreAt, scoreLength);
                if (score.Length < 2 || score[0] != '"' || !TryParseScore(score.Substring(1, score.Length - 2), out value)) { value = BigInteger.Zero; return false; }
            }
            if (tierAt < 0) return true;
            char digit = body[tierAt];
            if (tierLength != 1 || digit < '0' || digit > (char)('0' + MaxDifficultyTier)) { value = BigInteger.Zero; return false; }
            cleared = digit - '0'; return true;
        }

        private const int MaxNesting = 32;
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
                if (!SkipValue(s, ref i, 1)) return false;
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
        private static bool SkipValue(string s, ref int i, int depth)
        {
            if (i >= s.Length || depth > MaxNesting) return false;
            char c = s[i];
            if (c == '"') return SkipString(s, ref i);
            if (c == '{' || c == '[')
            {
                char close = c == '{' ? '}' : ']';
                i++; SkipSpace(s, ref i);
                if (i < s.Length && s[i] == close) { i++; return true; }
                while (true)
                {
                    if (c == '{')
                    {
                        if (!SkipString(s, ref i)) return false;
                        SkipSpace(s, ref i);
                        if (i >= s.Length || s[i] != ':') return false;
                        i++; SkipSpace(s, ref i);
                    }
                    if (!SkipValue(s, ref i, depth + 1)) return false;
                    SkipSpace(s, ref i);
                    if (i >= s.Length) return false;
                    if (s[i] == ',') { i++; SkipSpace(s, ref i); continue; }
                    if (s[i] != close) return false;
                    i++; return true;
                }
            }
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

        private static bool TryReadFile(string path, out BigInteger value, out int cleared, out bool exists, out string issue)
        {
            value = BigInteger.Zero; cleared = 0; exists = false; issue = null;
            try
            {
                if (!File.Exists(path)) return false;
                exists = true;
                if (TryParseRecord(ReadText(path), out value, out cleared)) return true;
                issue = "record file is damaged: " + path; return false;
            }
            catch (DecoderFallbackException) { exists = true; issue = "record file is not UTF-8: " + path; return false; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
            { exists = true; issue = e.Message; return false; }
        }
        /// <summary>
        /// A file's text decoded as strict UTF-8; a byte-order mark stays as U+FEFF. Throws on a byte that is not UTF-8, and
        /// (IOException) on a file too large to be a record.
        /// </summary>
        private static string ReadText(string path)
        {
            if (new FileInfo(path).Length > MaxFileBytes) throw new IOException("record file is too large: " + path);
            return StrictUtf8.GetString(File.ReadAllBytes(path));
        }
        /// <summary>The object text of the record file when it is there and sound now, otherwise null. Never throws.</summary>
        private static string SoundBody(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string body = Body(ReadText(path));
                return TryParseRecord(body, out _, out _, out _, out _, out _, out _) ? body : null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException || e is ArgumentException)
            { return null; }
        }

        /// <summary>The file text with the field set: other fields of a sound existing file stay as they are.</summary>
        private string Compose(string existing)
        {
            string field = "\"" + Field + "\":\"" + HistoricalHighestHandScore.ToString(CultureInfo.InvariantCulture) + "\"";
            string tier = "\"" + DifficultyField + "\":" + HighestDifficultyCleared.ToString(CultureInfo.InvariantCulture);
            if (existing != null && TryParseRecord(existing, out _, out _, out int scoreAt, out int scoreLength, out int tierAt, out int tierLength))
            {
                // v1.1.5 (F07): the values of the object's own members are replaced in place, the later one first so the
                // earlier position still holds; a missing member is added at the front as before.
                string text = existing;
                string scoreValue = "\"" + HistoricalHighestHandScore.ToString(CultureInfo.InvariantCulture) + "\"";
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
            LastWriteIssue = null;
            if (string.IsNullOrEmpty(RecordPath)) return;
            try
            {
                string folder = Path.GetDirectoryName(RecordPath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                // v1.1.5 (review round 4, F09): the file is judged as it is now, by the same strict reading as a load. When it
                // is not sound, a sound backup is the text the write starts from, so its other members are kept.
                string current = SoundBody(RecordPath);
                string template = current ?? SoundBody(RecordPath + ".backup");
                // A write never lowers a record: the file may hold more than memory (it could not be read at the load, or
                // another copy of the game wrote it since), so each value is the higher of the two.
                if (template != null && TryParseRecord(template, out var fileScore, out int fileTier))
                {
                    if (fileScore > HistoricalHighestHandScore) HistoricalHighestHandScore = fileScore;
                    if (fileTier >= ClearedByLastNote) ClearedByLastNote = 0;
                    if (fileTier > HighestDifficultyCleared) HighestDifficultyCleared = fileTier;
                }
                byte[] data = Utf8.GetBytes(Compose(template));
                string temp = RecordPath + ".tmp";
                using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                { file.Write(data, 0, data.Length); file.Flush(true); }
                // A damaged file is replaced without becoming the backup, so a sound backup survives it.
                if (File.Exists(RecordPath)) File.Replace(temp, RecordPath, current != null ? RecordPath + ".backup" : null, true);
                else File.Move(temp, RecordPath);
                PendingWrite = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException || e is NotSupportedException)
            { PendingWrite = true; LastWriteIssue = e.Message; }
        }
    }
}
