using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.6 acceptance E07 (docs/specs/v116/RULES_DELTA.md 13.1, A30): replays a 24-stage trace command by command and
    /// reduces the whole state after every command to the SHA-256 of a canonical text. The text is every public field in
    /// ordinal name order, without the fields p1.1.6 added, the version header and the receipt chain; a null string or
    /// list reads as an empty one (the two versions initialise some fields differently).
    /// This file is compiled three ways: into the Unity EditMode tests, into the session host, and by
    /// tools/v116_e07_reference.py against the p1.1.5 release code (ad76e25c7) to write the reference. It must compile
    /// against both versions of the rules code and must not use NUnit.
    /// </summary>
    public static class E07ControlReplay
    {
        public sealed class Step { public int index; public string kind; public string outcome; public string hash; }

        /// <summary>Fields p1.1.6 added (M1A, M1B, M2, M3), the version header, and the fields p1.1.6 added to the frozen
        /// score breakdown and plan. Adding a name here weakens the check: record why in RULES_DELTA 13.1.</summary>
        public static readonly string[] AddedFields =
        {
            "star", "extraEnchantmentIds", "targetInstanceId", "position", "startingSetId", "scapegoatUses", "unlockCardExtraUses", "mergedSaleCaps",
            "endless", "endlessStage", "endlessGroups", "endlessEntryLoot", "endlessStoppedAt", "configVersion", "saveSchemaVersion",
            "repeatedScores", "repeatedScoresCounted", "sourceStars", "copyFirstToIndices", "dyeAllFacesRedIndices", "pipDeltaByDie",
        };
        private static readonly HashSet<string> Added = new HashSet<string>(AddedFields, StringComparer.Ordinal);

        /// <summary>Runs every step of the trace on <paramref name="session"/>; stops after the first refused command.</summary>
        public static List<Step> Run(GameSession session, string traceJson)
        {
            var steps = new List<Step>(); int n = 0;
            foreach (var raw in (List<object>)((Dictionary<string, object>)Json.Parse(traceJson))["steps"])
            {
                var step = (Dictionary<string, object>)raw; n++;
                var c = new SessionCommand
                {
                    kind = (CommandKind)Enum.Parse(typeof(CommandKind), Text(step, "kind")), commandId = "e07_" + n,
                    expectedActionSequence = session.State == null ? 0 : session.State.actionSequence,
                    seed = checked((uint)(long)step["seed"]), risk = (bool)step["risk"], offerId = Text(step, "offerId"), itemInstanceId = Text(step, "itemInstanceId"),
                    targetDieId = Text(step, "targetDieId"), targetFaceId = Text(step, "targetFaceId"), handId = Text(step, "handId"), upgradeId = Text(step, "upgradeId"),
                    targetFaceIds = Texts(step, "targetFaceIds"), dieIds = Texts(step, "dieIds"), controllerIds = Texts(step, "controllerIds"), difficultyId = Text(step, "difficultyId"),
                    targetPips = ((List<object>)step["targetPips"]).Select(x => checked((int)(long)x)).ToArray(),
                };
                if (c.kind == CommandKind.ConfirmLocks) foreach (var id in c.dieIds) session.TogglePending(id);
                var r = session.Execute(c);
                string outcome = r.accepted ? "ok" : "no:" + r.error;
                var text = new StringBuilder();
                text.Append(n).Append(' ').Append(c.kind).Append(' ').Append(outcome).Append('\n').Append(' ');
                Dump(text, session.State); text.Append('\n');
                steps.Add(new Step { index = n, kind = c.kind.ToString(), outcome = outcome, hash = Sha256(text.ToString()) });
                if (!r.accepted) break;
            }
            return steps;
        }

        /// <summary>The canonical text of a state (for a failure message that needs to show what differs).</summary>
        public static string StateText(RunState state) { var o = new StringBuilder(); Dump(o, state); return o.ToString(); }

        /// <summary>The SHA-256 of the UTF-8 text with every "\r\n" read as "\n" (a checkout may convert line ends).</summary>
        public static string FileHash(string text) => Sha256(text.Replace("\r\n", "\n"));

        private static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
        private static string Text(Dictionary<string, object> step, string key) => step.TryGetValue(key, out var v) ? v as string : null;
        private static string[] Texts(Dictionary<string, object> step, string key)
            => step.TryGetValue(key, out var v) && v is List<object> list ? list.Select(x => (string)x).ToArray() : new string[0];

        private static void Dump(StringBuilder o, object v)
        {
            if (v == null) { o.Append("null;"); return; }
            if (v is string s) { o.Append(s.Length).Append(':').Append(s).Append(';'); return; }
            var t = v.GetType();
            if (t.IsPrimitive || t.IsEnum || v is decimal) { o.Append(Convert.ToString(v, CultureInfo.InvariantCulture)).Append(';'); return; }
            if (v is IEnumerable list) { o.Append('['); foreach (var x in list) Dump(o, x); o.Append(']'); return; }
            o.Append('{');
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal))
            {
                if (Added.Contains(f.Name)) continue;
                if (t.Name == "RunState" && f.Name == "processedReceipts") continue;
                object x = f.GetValue(v);
                if (x == null && f.FieldType == typeof(string)) x = "";
                else if (x == null && typeof(IEnumerable).IsAssignableFrom(f.FieldType)) x = new object[0];
                o.Append(f.Name).Append('='); Dump(o, x);
            }
            o.Append('}');
        }

        /// <summary>Strict JSON reader (the rules of the golden readers): objects, arrays, strings, integers, booleans and
        /// null; no fractions, no duplicate keys.</summary>
        public static class Json
        {
            public static object Parse(string text)
            {
                int at = 0; object value = Value(text, ref at); Skip(text, ref at);
                if (at != text.Length) throw new FormatException("Trailing characters after the JSON value at " + at);
                return value;
            }
            private static void Skip(string t, ref int at) { while (at < t.Length && (t[at] == ' ' || t[at] == '\n' || t[at] == '\r' || t[at] == '\t')) at++; }
            private static char Next(string t, ref int at) { if (at >= t.Length) throw new FormatException("Unexpected end of JSON."); return t[at++]; }
            private static bool Word(string t, ref int at, string word) { if (string.CompareOrdinal(t, at, word, 0, word.Length) != 0) return false; at += word.Length; return true; }
            private static object Value(string t, ref int at)
            {
                Skip(t, ref at); if (at >= t.Length) throw new FormatException("Unexpected end of JSON.");
                char c = t[at];
                if (c == '{')
                {
                    at++; var map = new Dictionary<string, object>(StringComparer.Ordinal); Skip(t, ref at);
                    if (at < t.Length && t[at] == '}') { at++; return map; }
                    while (true)
                    {
                        Skip(t, ref at); string key = Str(t, ref at); Skip(t, ref at);
                        if (Next(t, ref at) != ':') throw new FormatException("Expected ':' at " + at);
                        if (map.ContainsKey(key)) throw new FormatException("Duplicate key " + key);
                        map.Add(key, Value(t, ref at)); Skip(t, ref at);
                        char d = Next(t, ref at); if (d == '}') return map;
                        if (d != ',') throw new FormatException("Expected ',' or '}' at " + at);
                    }
                }
                if (c == '[')
                {
                    at++; var list = new List<object>(); Skip(t, ref at);
                    if (at < t.Length && t[at] == ']') { at++; return list; }
                    while (true)
                    {
                        list.Add(Value(t, ref at)); Skip(t, ref at);
                        char d = Next(t, ref at); if (d == ']') return list;
                        if (d != ',') throw new FormatException("Expected ',' or ']' at " + at);
                    }
                }
                if (c == '"') return Str(t, ref at);
                if (Word(t, ref at, "true")) return true;
                if (Word(t, ref at, "false")) return false;
                if (Word(t, ref at, "null")) return null;
                int start = at; if (t[at] == '-') at++;
                while (at < t.Length && t[at] >= '0' && t[at] <= '9') at++;
                if (at == start || (at < t.Length && (t[at] == '.' || t[at] == 'e' || t[at] == 'E'))) throw new FormatException("Only integers are allowed at " + start);
                return long.Parse(t.Substring(start, at - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            }
            private static string Str(string t, ref int at)
            {
                if (Next(t, ref at) != '"') throw new FormatException("Expected a string at " + at);
                var sb = new StringBuilder();
                while (true)
                {
                    char c = Next(t, ref at);
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    char e = Next(t, ref at);
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (at + 4 > t.Length) throw new FormatException("Short \\u escape.");
                            sb.Append((char)int.Parse(t.Substring(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture)); at += 4; break;
                        default: throw new FormatException("Unknown escape \\" + e);
                    }
                }
            }
        }
    }
}
