using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // GoldenScoresV112.json is produced by tools/v112_golden.py, an independent reference scorer and rule-function
    // model written from docs/specs/v112/RULES_DELTA.md without reading this C# code (evidence/v112/rules/golden-provenance.json).
    // `cases`: 94 new p1.1.2 cases and the inputs of the p1.1.1 golden file (frozen at tools/balance_sim/baseline/), carried
    // unchanged and rescored under p1.1.2 unless their boss modifier was retired. `functions`: vectors of the four pure rule
    // functions of ControllerRules, compared below. `unlock`: the key-ring model, replayed in a session by
    // DiceCraft.Tests.V112GoldenUnlockTests. Field mapping, normalisations and findings: docs/specs/v112/W4B_NOTES.md; the
    // scoring field mapping itself is unchanged from docs/specs/v111/W4B_NOTES.md section 2.

    /// <summary>Strict reader for the golden file. The file has open-ended maps (input.bindings) and meaningful
    /// nulls, which JsonUtility cannot represent, so the cases are read into a plain tree instead: objects are
    /// Dictionary&lt;string, object&gt;, arrays List&lt;object&gt;, and scalars string, long, bool or null. Only
    /// integers are accepted as numbers; every amount in the file is an integer or a decimal string.</summary>
    public static class V112Json
    {
        public static object Parse(string text)
        {
            int at = 0; object value = Value(text, ref at); Skip(text, ref at);
            if (at != text.Length) throw new FormatException("Trailing characters after the JSON value at " + at);
            return value;
        }
        private static void Skip(string t, ref int at) { while (at < t.Length && (t[at] == ' ' || t[at] == '\n' || t[at] == '\r' || t[at] == '\t')) at++; }
        private static char Next(string t, ref int at) { if (at >= t.Length) throw new FormatException("Unexpected end of JSON."); return t[at++]; }
        private static bool Word(string t, ref int at, string word)
        {
            if (string.CompareOrdinal(t, at, word, 0, word.Length) != 0) return false;
            at += word.Length; return true;
        }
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
                    Skip(t, ref at); string key = Text(t, ref at); Skip(t, ref at);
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
            if (c == '"') return Text(t, ref at);
            if (Word(t, ref at, "true")) return true;
            if (Word(t, ref at, "false")) return false;
            if (Word(t, ref at, "null")) return null;
            int start = at; if (t[at] == '-') at++;
            while (at < t.Length && t[at] >= '0' && t[at] <= '9') at++;
            if (at == start || (at < t.Length && (t[at] == '.' || t[at] == 'e' || t[at] == 'E'))) throw new FormatException("Only integers are allowed at " + start);
            return long.Parse(t.Substring(start, at - start), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }
        private static string Text(string t, ref int at)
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

    public sealed class V113GoldenCase
    {
        public string id, description, source, cardId, family;
        // p1.1.3: derivedFrom of a carried input names the p1.1.2 file, the id there (v112Id) and its p1.1.2 source label
        // (v112Source: "new" for the p1.1.2 cases, else the p1.1.1 file). An input of the p1.1.1 lineage also has its
        // p1.1.1 id (v111Id), the p1.1.1 source label ("new", "matrix" or the older file it was recomputed from) and that
        // older origin (null for the p1.1.1 new and matrix cases); the last two are read from the p1.1.2 file's own
        // derivedFrom of v112Id, so the chain back to the oldest input stays whole.
        public string carriedFile, v112Id, v112Source, v111Id, v111Source, originFile, originId;
        // p1.1.5 (W4, reading G-01): every input of the p1.1.4 file is carried once more. derivedFrom then names that file,
        // the id there (v114Id, unchanged) and its p1.1.4 source label; derivedFrom.origin is the p1.1.4 file's own
        // derivedFrom (null for the p1.1.3 new cases), read below exactly as the p1.1.3 harness read it.
        public string v114File, v114Id, v114Source, v115Source;
        public string[] v114Tags = Array.Empty<string>(), v115Tags = Array.Empty<string>();
        // p1.1.6 (W4, reading G-01; TEST_CHANGES M1A): every input of the p1.1.5 file is carried once more, id unchanged.
        // derivedFrom then names that file, its p1.1.5 source label (v115Source) and tags (v115Tags) and, as origin, the
        // p1.1.5 file's own derivedFrom. The reader unwraps that layer first, so a carried input reads exactly as it did
        // from the p1.1.5 file; the p1.1.6 label and tags are kept in v116Source / v116Tags.
        public string v115File, v116Source;
        public string[] v116Tags = Array.Empty<string>();
        /// <summary>v1.1.6: an input carried from the p1.1.5 file (all 2,582 of them); false for the p1.1.6 new cases (D...).</summary>
        public bool IsFromV115 => v115File != null;
        /// <summary>v1.1.6: the r10 block of a "three one-star copies against one diamond" pair (RULES_DELTA 7-e), else null.</summary>
        public Dictionary<string, object> r10;
        /// <summary>v1.1.6: the score of four one-star copies in the place of the diamond (A1), else null.</summary>
        public Dictionary<string, object> crossChecks;
        /// <summary>v1.1.5: an input carried from the p1.1.4 file (all 2,311 of them); false for the p1.1.5 new cases.</summary>
        public bool IsFromV114 => v114Source != null;
        public string[] tags = Array.Empty<string>(), notes = Array.Empty<string>(), v112Tags = Array.Empty<string>();
        public bool handChecked;
        public Dictionary<string, object> input, expected, handChecks;
        /// <summary>An input of the p1.1.1 lineage (carried through p1.1.2).</summary>
        public bool IsCarried => v111Id != null;
        /// <summary>Any input carried from the p1.1.2 file (the p1.1.1 lineage and the p1.1.2 new cases).</summary>
        public bool IsFromV112 => v112Id != null;
        public override string ToString() => id;
    }

    /// <summary>One vector of the `functions` part: a pure rule function, its input and the reference's output.</summary>
    public sealed class V113GoldenVector
    {
        public string kind, id, description; public string[] tags; public bool handChecked;
        public Dictionary<string, object> input, expected;
        public override string ToString() => kind + " " + id;
    }

    /// <summary>The p1.1.3 golden file (v1.1.3 W4, tools/v113_golden.py), the snapshot it describes and the field-by-field
    /// comparison. Shared by the comparison tests here and by the older golden test classes, which run on their own
    /// carried slice of this file. (p1.1.2 had the same harness on GoldenScoresV112.json.)</summary>
    public static class V113Golden
    {
        public const string FileName = "GoldenScoresV116.json", Schema = "v116-golden-1", ConfigVersion = "p1.1.6"; // v1.1.6 W4 (tools/v116_golden.py)
        /// <summary>v1.1.7 (RULES_DELTA 9 R-3; TEST_CHANGES T-102): the p1.1.6 file is not written again: the rules of p1.1.7
        /// give every one of its cases the same numbers. The file keeps its own version; this is the version it is run on.</summary>
        public const string RulesVersion = "p1.2.0"; // v1.2: the cases a changed card touches are read from GoldenRescoredV12.json (T-214)
        /// <summary>The p1.1.5 golden file whose 2,582 inputs the p1.1.6 file carries (ids unchanged).</summary>
        public const string V115File = "DicePrototype/Assets/Game/Data/GoldenScoresV115.json", V115FileName = "GoldenScoresV115.json";
        /// <summary>The p1.1.2 golden file whose inputs are carried (it stays in the game data, where W4 read it).</summary>
        public const string CarriedFile = "DicePrototype/Assets/Game/Data/GoldenScoresV112.json", CarriedFileName = "GoldenScoresV112.json";
        /// <summary>The p1.1.1 golden file the p1.1.2 file carried, at its frozen place outside the game data (v1.1.2 W4b).</summary>
        public const string P111File = "tools/balance_sim/baseline/GoldenScoresV111.p1.1.1.json";
        public static readonly string[] FunctionKinds = { "windowCandidates", "handDisableCandidates", "stageScoreAfter", "rollToll",
            "handCapacity", "handUpgradeLegal", "altarGrowth", "specialDiePipRanks", "requiredStraightLength", // v1.1.5: + requiredStraightLength (RULES_DELTA 3.1)
            "sellPrice", "biasShift", // v1.1.6: the list and resale price of a card (RULES_DELTA 2.6) and the probability points of C34 / C35 (W4 reading G-16)
            "mergeResult", // v1.1.6 M1B-1: the automatic merge of three copies (RULES_DELTA 3-c to 3-e)
            "freeUnlocksPerHand", "grantCount", "mercenaryDice", "giftOffer", // v1.1.6 M1B-2: the session-side diamond cards (RULES_DELTA 7-d, DIAMOND_PARAMS)
            "endlessTargets" }; // v1.1.6 M3: the targets of an endless group (RULES_DELTA 10.2)
        /// <summary>v1.1.6: the function kinds of the p1.1.6 file that belong to later work packages and are not compared
        /// here yet (docs/specs/v116/M1A_NOTES.md, M1B_NOTES.md). The session side of the diamond cards joined the compared
        /// kinds with M1B-2 and the endless targets with M3, so none is left.</summary>
        public static readonly string[] DeferredFunctionKinds = Array.Empty<string>();
        private static V113GoldenCase[] cached, fresh116, everything; private static Dictionary<string, object> header; private static Dictionary<string, V113GoldenCase> byId;
        private static Dictionary<string, V113GoldenVector[]> functions; private static List<object> unlock, shelf;

        // ---- v1.1.5 (RULES_DELTA 4; W4 readings G-07, G-08; TEST_CHANGES T-015) ------------------------------------------
        /// <summary>Cards that trigger on every submission since p1.1.5 (C06 base points per pip, C109 any count): their older
        /// natural misses trigger now; a p1.1.5 miss of theirs is a disabled copy.</summary>
        public static readonly HashSet<string> NowAlwaysP115 = new HashSet<string>(StringComparer.Ordinal) { "C06", "C109" };
        /// <summary>Cards whose older miss inputs trigger under p1.1.5 (wider pips, no full bar or empty slot, the first
        /// submission, a third tier): their natural miss is taken from the p1.1.5 new cases tagged "&lt;card&gt;:miss".</summary>
        public static readonly HashSet<string> MissFromP115 = new HashSet<string>(StringComparer.Ordinal) { "C20", "C29", "C36", "C37", "C66", "C67", "C68", "C103" };
        /// <summary>Cards that score (trigger at submission) only since p1.1.5 (per-die adds of C34 / C35): not part of the
        /// historical scoring inventory; their cases are the p1.1.5 new ones.</summary>
        public static readonly HashSet<string> NewlyScoringP115 = new HashSet<string>(StringComparer.Ordinal) { "C34", "C35" };
        /// <summary>The p1.1.5 new cases (not carried from the p1.1.4 file) tagged "&lt;card&gt;:&lt;family&gt;".</summary>
        public static V113GoldenCase[] TaggedP115(string card, string family) => Cases.Where(c => !c.IsFromV114 && c.tags.Contains(card + ":" + family)).ToArray();

        public static string DataPath(string name) => Path.Combine(Application.dataPath, "Game", "Data", name);
        public static GameConfig ReadConfig()
        {
            string json = File.ReadAllText(DataPath("P0Config.json")); GameConfig.ValidateJson(json);
            var cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json)); cfg.Validate(); return cfg;
        }
        private static string[] OptionalStrings(Dictionary<string, object> map, string key) => map.ContainsKey(key) ? Strings(map[key]) : Array.Empty<string>();
        private static void Load()
        {
            if (cached != null) return;
            var root = Obj(V112Json.Parse(File.ReadAllText(DataPath(FileName))));
            // The p1.1.2 file's derivedFrom by id: the p1.1.1 source label and origin of each carried p1.1.1 input.
            var prior = new Dictionary<string, Dictionary<string, object>>(StringComparer.Ordinal);
            foreach (var raw in List(Obj(V112Json.Parse(File.ReadAllText(DataPath(CarriedFileName))))["cases"]))
            {
                var c = Obj(raw); if (c.ContainsKey("derivedFrom")) prior.Add(Str(c, "id"), Obj(c["derivedFrom"]));
            }
            var list = new List<V113GoldenCase>();
            foreach (var raw in V12Golden.Overlay(FileName, List(root["cases"]))) // v1.2 (T-214): the cases of the changed cards with today's numbers
            {
                var c = Obj(raw);
                var item = new V113GoldenCase
                {
                    id = Str(c, "id"), description = Str(c, "description"), source = Str(c, "source"), handChecked = (bool)c["handChecked"],
                    cardId = c.ContainsKey("cardId") ? Str(c, "cardId") : null, family = c.ContainsKey("family") ? Str(c, "family") : null,
                    tags = OptionalStrings(c, "tags"),
                    input = Obj(c["input"]), expected = Obj(c["expected"]), handChecks = c.ContainsKey("handChecks") ? Obj(c["handChecks"]) : null,
                    r10 = c.ContainsKey("r10") ? Obj(c["r10"]) : null, crossChecks = c.ContainsKey("crossChecks") ? Obj(c["crossChecks"]) : null
                };
                // v1.1.6: unwrap the p1.1.5 carry; what is left is the case as the p1.1.5 file wrote it (its source label, its
                // tags and its own derivedFrom), so everything below reads it as the p1.1.5 harness did.
                if (c.ContainsKey("derivedFrom") && Obj(c["derivedFrom"]).ContainsKey("v115Source"))
                {
                    var v116 = Obj(c["derivedFrom"]); item.v115File = Str(v116, "file");
                    if (Str(v116, "id") != item.id) throw new InvalidDataException(item.id + ": a carried p1.1.5 input must keep its id.");
                    item.v116Source = item.source; item.v116Tags = item.tags; item.source = Str(v116, "v115Source"); item.tags = OptionalStrings(v116, "v115Tags");
                    c = new Dictionary<string, object>(c); c.Remove("derivedFrom");
                    if (v116["origin"] != null) c["derivedFrom"] = v116["origin"];
                }
                // v1.1.5: unwrap the p1.1.4 carry; the p1.1.4 file's derivedFrom (origin) then reads as before.
                if (c.ContainsKey("derivedFrom") && Obj(c["derivedFrom"]).ContainsKey("v114Source"))
                {
                    var v115 = Obj(c["derivedFrom"]); item.v114File = Str(v115, "file"); item.v114Id = Str(v115, "id"); item.v114Source = Str(v115, "v114Source");
                    item.v114Tags = OptionalStrings(v115, "v114Tags");
                    // The p1.1.3 checks below read the p1.1.4 labels and tags of a carried input; the p1.1.5 ones are kept apart.
                    item.v115Source = item.source; item.v115Tags = item.tags; item.source = item.v114Source; item.tags = item.v114Tags;
                    c = new Dictionary<string, object>(c); c.Remove("derivedFrom");
                    if (v115["origin"] != null) c["derivedFrom"] = v115["origin"];
                }
                if (c.ContainsKey("derivedFrom"))
                {
                    var from = Obj(c["derivedFrom"]); item.carriedFile = Str(from, "file"); item.v112Id = Str(from, "id"); item.v112Source = Str(from, "v112Source");
                    item.notes = Strings(from["notes"]); item.v112Tags = OptionalStrings(from, "v112Tags");
                    if (item.v112Source == Path.GetFileName(P111File))
                    {
                        // The p1.1.1 lineage: the p1.1.1 id from this file, the rest from the p1.1.2 file's derivedFrom.
                        item.v111Id = Str(Obj(from["origin"]), "id");
                        var older = prior[item.v112Id]; item.v111Source = Str(older, "v111Source");
                        if (Str(older, "id") != item.v111Id) throw new InvalidDataException(item.id + ": the p1.1.2 and p1.1.3 files name different p1.1.1 inputs.");
                        if (older["origin"] != null) { var origin = Obj(older["origin"]); item.originFile = Str(origin, "file"); item.originId = Str(origin, "id"); }
                    }
                }
                list.Add(item);
            }
            byId = list.ToDictionary(c => c.id, StringComparer.Ordinal); // throws on a duplicate id
            var vectors = new Dictionary<string, V113GoldenVector[]>(StringComparer.Ordinal);
            foreach (var pair in Obj(root["functions"]))
                vectors.Add(pair.Key, List(pair.Value).Select(Obj).Select(v => new V113GoldenVector
                {
                    kind = pair.Key, id = Str(v, "id"), description = Str(v, "description"), tags = Strings(v["tags"]), handChecked = Flag(v, "handChecked"),
                    input = Obj(v["input"]), expected = Obj(v["expected"])
                }).ToArray());
            functions = vectors; unlock = List(root["unlock"]); shelf = List(root["shelf"]);
            root.Remove("cases"); root.Remove("functions"); root.Remove("unlock"); root.Remove("shelf"); header = root;
            everything = list.ToArray(); cached = everything.Where(c => c.IsFromV115).ToArray(); fresh116 = everything.Where(c => !c.IsFromV115).ToArray();
        }
        /// <summary>The 2,582 inputs carried from the p1.1.5 file, rescored under p1.1.6 (one-star rules: RULES_DELTA v116 1).
        /// The older golden test classes and the lineage checks run on these.</summary>
        public static V113GoldenCase[] Cases { get { Load(); return cached; } }
        /// <summary>v1.1.6: the new cases of the p1.1.6 file (D001...): diamond cards, the C158 cap, C151, several enchantments.</summary>
        public static V113GoldenCase[] NewCasesV116 { get { Load(); return fresh116; } }
        /// <summary>v1.1.6: every case of the file, carried and new.</summary>
        public static V113GoldenCase[] AllCases { get { Load(); return everything; } }
        public static Dictionary<string, object> Header { get { Load(); return header; } }
        public static V113GoldenCase Case(string id) { Load(); return byId[id]; }
        public static Dictionary<string, V113GoldenVector[]> Functions { get { Load(); return functions; } }
        public static V113GoldenVector Vector(string kind, string id) => Functions[kind].Single(v => v.id == id);
        public static List<object> UnlockVectors { get { Load(); return unlock; } }
        /// <summary>The first shelves of the file (SH-01 to SH-08); the session tests V05/V111 replay them.</summary>
        public static List<object> ShelfVectors { get { Load(); return shelf; } }
        /// <summary>The carried p1.1.1 inputs whose p1.1.1 id starts with `prefix`: L08-, L09-, L10- and L11- are the
        /// inputs of the four older files (p0.8.0, p0.9.0, p1.0.0, p1.1.0), M- the p1.1.1 per-card matrix.</summary>
        public static V113GoldenCase[] Carried(string prefix) => Cases.Where(c => c.IsCarried && c.v111Id.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        /// <summary>The carried p1.1.1-lineage inputs by their p1.1.1 source label ("new", "matrix" or an older file name).</summary>
        public static V113GoldenCase[] CarriedFrom(string v111Source) => Cases.Where(c => c.IsCarried && c.v111Source == v111Source).ToArray();

        // ---- tree access -------------------------------------------------------------------------------------
        public static Dictionary<string, object> Obj(object value) => (Dictionary<string, object>)value;
        public static List<object> List(object value) => (List<object>)value;
        public static string Str(Dictionary<string, object> map, string key) => (string)map[key];
        public static long Num(Dictionary<string, object> map, string key) => (long)map[key];
        public static int Int(Dictionary<string, object> map, string key) => checked((int)(long)map[key]);
        public static bool Flag(Dictionary<string, object> map, string key) => (bool)map[key];
        public static string[] Strings(object value) => List(value).Select(v => (string)v).ToArray();

        // ---- input -> SubmissionSnapshot ---------------------------------------------------------------------
        // Normalisations (docs/specs/v111/W4B_NOTES.md section 2, unchanged for p1.1.2): previousPrimary "" -> null;
        // controllers[].activeColor "" -> null; bindings null -> mimicBindings null (a mimic copies its right neighbour),
        // an object -> explicit bindings with a null value kept as "no target"; a synthetic die without six-face data
        // (faces [], faceId "") gets face id F01, no face copy and a six-face sum of 21, and reads colour and gold from
        // dice[].color / .gold. randomChoices[].ticket (the reference's own ticket number) is not passed on.
        // v1.1.7 (docs/specs/v117/RULES_DELTA.md 2.1, 3; V117ReferenceTests): faces[].faceId E01-E08 is an eight-sided die, and
        // so is a synthetic die (faces []) with faceId "E01", whose sum is 36; the optional input.trait is null or
        // { "definitionId": "C83", "growth": 450 }.
        public static SubmissionSnapshot Snapshot(V113GoldenCase example, GameConfig cfg)
        {
            var input = example.input;
            MimicBinding[] bindings = null;
            if (input["bindings"] != null)
                bindings = Obj(input["bindings"]).Select(b => new MimicBinding { sourceInstanceId = b.Key, targetInstanceId = (string)b.Value }).ToArray();
            string previous = Str(input, "previousPrimary");
            return new SubmissionSnapshot
            {
                configVersion = cfg.configVersion, capacity = Int(input, "capacity"), rollsRemaining = Int(input, "rollsRemaining"), rollsUsed = Int(input, "rollsUsed"),
                submissionsRemainingBefore = Int(input, "submissionsRemainingBefore"), permanentDiceCount = Int(input, "permanentDiceCount"),
                submissionOrdinalBefore = Int(input, "submissionOrdinal"), wallet = Num(input, "wallet"), redWave = Flag(input, "redWave"), blueWave = Flag(input, "blueWave"),
                debug = Flag(input, "debug"), previousPrimaryHandId = string.IsNullOrEmpty(previous) ? null : previous,
                stageKind = Str(input, "stageKind"), modifierId = Str(input, "modifierId"), inventoryCount = Int(input, "inventoryCount"),
                ordinaryControllerSlots = Int(input, "ordinaryControllerSlots"), scoreItemMultiplier = Int(input, "scoreItemMultiplier"),
                disabledControllerIds = Strings(input["disabledControllerIds"]), stageHandsUsed = Strings(input["stageHandsUsed"]),
                stageScoreBefore = Str(input, "stageScoreBefore"), stageTarget = Str(input, "stageTarget"),
                mimicBindings = bindings,
                trait = input.TryGetValue("trait", out object rawTrait) && rawTrait != null ? new TraitState { definitionId = Str(Obj(rawTrait), "definitionId"), state = new ControllerDynamicState { growth = Num(Obj(rawTrait), "growth") } } : null,
                handLevels = List(input["handLevels"]).Select(Obj).Select(h => new HandLevel { handId = Str(h, "handId"), level = Int(h, "level") }).ToArray(),
                colorLevels = List(input["colorLevels"]).Select(Obj).Select(h => new HandLevel { handId = Str(h, "handId"), level = Int(h, "level") }).ToArray(),
                // v1.1.6 (W4 reading G-03): the optional inputs of the p1.1.6 file. randomChoices[].position is the position
                // C53 drew (without it the choice is a one-star value, read as written); controllers[].star (1 without it)
                // and controllers[].enchantmentIds (the whole ordered list; without it enchantmentId alone, "none" = empty;
                // with it enchantmentId is its first entry or "none", checked here); dice[].upFaceWeight is the weight of
                // the face-up side before the submission (1 without it; a die without six-face data cannot carry one).
                resolvedRandomChoices = List(input["randomChoices"]).Select(Obj).Select(c => new RandomMultiplierChoice { ownerInstanceId = Str(c, "ownerInstanceId"), units2 = Int(c, "units2"), position = c.ContainsKey("position") ? Int(c, "position") : -1 }).ToArray(),
                equippedControllers = List(input["controllers"]).Select(Obj).Select((c, i) => new ControllerInstance
                {
                    instanceId = Str(c, "instanceId"), definitionId = Str(c, "definitionId"), enchantmentId = Str(c, "enchantmentId"), acquiredSerial = i + 1,
                    star = c.ContainsKey("star") ? Int(c, "star") : 1, extraEnchantmentIds = ExtraEnchantments(example.id, c),
                    state = new ControllerDynamicState
                    {
                        growth = Num(c, "growth"), growthCatchup = Num(c, "growthCatchup"), turnoverUnits2 = Int(c, "turnoverUnits2"), starPip = Int(c, "starPip"),
                        activeColor = string.IsNullOrEmpty(Str(c, "activeColor")) ? null : Str(c, "activeColor")
                    }
                }).ToArray(),
                dice = List(input["dice"]).Select(Obj).Select(d =>
                {
                    int upWeight = d.ContainsKey("upFaceWeight") ? Int(d, "upFaceWeight") : 1;
                    var faces = List(d["faces"]).Select(Obj).Select(f => new FaceState { faceId = Str(f, "faceId"), permanentPip = Int(f, "pip"), baseColor = Str(f, "color"), texture = Str(f, "texture"), isGold = Flag(f, "gold"), baseWeight = Str(f, "faceId") == Str(d, "faceId") ? upWeight : 1 }).ToArray();
                    if (faces.Length == 0 && upWeight != 1) throw new InvalidDataException(example.id + ": upFaceWeight on a die without six-face data.");
                    if (faces.Length == 0)
                    {
                        bool eight = Str(d, "faceId") == "E01";
                        return new SubmissionDie { dieId = Str(d, "dieId"), faceId = eight ? "E01" : "F01", currentPip = Int(d, "pip"), currentColor = Str(d, "color"), isGold = Flag(d, "gold"), isGlass = Flag(d, "glass"), permanentSixFaceSum = eight ? 36 : 21, lifetime = Str(d, "lifetime") };
                    }
                    var up = faces.Single(f => f.faceId == Str(d, "faceId"));
                    return new SubmissionDie { dieId = Str(d, "dieId"), faceId = Str(d, "faceId"), currentPip = Int(d, "pip"), currentColor = up.baseColor, isGold = up.isGold, isGlass = Flag(d, "glass"),
                        permanentSixFaceSum = faces.Sum(f => f.permanentPip), permanentFacesCopy = faces, lifetime = Str(d, "lifetime") };
                }).ToArray(),
                poolDice = List(input["pool"]).Select(Obj).Select(p => new PoolDie { dieId = Str(p, "dieId"), faceId = Str(p, "faceId"), currentPip = Int(p, "pip"), currentColor = Str(p, "color") }).ToArray()
            };
        }

        /// <summary>v1.1.6 (W4 reading G-03): the enchantments after the first one, from controllers[].enchantmentIds.</summary>
        private static string[] ExtraEnchantments(string caseId, Dictionary<string, object> controller)
        {
            if (!controller.ContainsKey("enchantmentIds")) return Array.Empty<string>();
            string[] all = Strings(controller["enchantmentIds"]); string first = Str(controller, "enchantmentId");
            if (first != (all.Length == 0 ? "none" : all[0])) throw new InvalidDataException(caseId + ": enchantmentId is not the first entry of enchantmentIds.");
            return all.Skip(1).ToArray();
        }

        // ---- expected -> canonical text ----------------------------------------------------------------------
        // Every field is compared as canonical text. E(...) is the only place where a null and an empty string are
        // treated as the same value; it is used for the optional ids listed in docs/specs/v111/W4B_NOTES.md section 2.3.
        private static string E(object value) => value == null ? "" : (string)value;
        public static string S(object value) => value == null ? "<null>" : value is bool b ? (b ? "true" : "false") : Convert.ToString(value, CultureInfo.InvariantCulture);
        public static string Seq(IEnumerable values) => "[" + string.Join(",", values.Cast<object>().Select(S)) + "]";
        private static string Rows(object expected, params string[] keys) => Rows(expected, keys, Array.Empty<string>());
        private static string Rows(object expected, string[] keys, string[] optional)
            => "[" + string.Join(" ", List(expected).Select(Obj).Select(row =>
            {
                var unknown = row.Keys.Where(k => !keys.Contains(k)).ToArray();
                if (unknown.Length > 0 || row.Count != keys.Length) throw new FormatException("Unexpected row shape: " + string.Join(",", row.Keys));
                return string.Join("/", keys.Select(k => optional.Contains(k) ? E(row[k]) : S(row[k])));
            })) + "]";
        private static string Rows<T>(IEnumerable<T> actual, params Func<T, object>[] columns) => "[" + string.Join(" ", actual.Select(row => string.Join("/", columns.Select(c => S(c(row)))))) + "]";

        private sealed class Field
        {
            public Func<object, string> expected; public Func<ScoreBreakdown, string> actual;
            public Field(Func<object, string> e, Func<ScoreBreakdown, string> a) { expected = e; actual = a; }
        }
        private static readonly string[] FactorKeys = { "emitterId", "abilityId", "numerator", "denominator" };
        private static string Factors(IEnumerable<MultiplierFactor> factors) => Rows(factors, f => f.emitterId, f => f.abilityId, f => f.numerator, f => f.denominator);
        /// <summary>The submitted members of the chosen red group, rebuilt from fields of the breakdown: the game
        /// reports the key and the grouping mode but no member list (docs/specs/v111/W4B_NOTES.md section 3.2).</summary>
        public static int[] RedMembers(ScoreBreakdown a, GameConfig cfg)
        {
            int submitted = a.redCount - a.redPoolCount - a.redBonusCount; if (submitted <= 0) return Array.Empty<int>();
            var map = cfg.Controller("C24").parameters;
            Func<int, int> key = i => a.redGroupingMode == "all_red" ? 0 : a.redGroupingMode == "one_as_four" && a.effectivePips[i] == map.redGroupKeyFrom ? map.redGroupKeyTo : a.effectivePips[i];
            return Enumerable.Range(0, a.effectivePips.Length).Where(i => a.effectiveColors[i] == "red" && key(i) == a.redValue).ToArray();
        }
        private static Dictionary<string, Field> BreakdownFields(GameConfig cfg) => new Dictionary<string, Field>(StringComparer.Ordinal)
        {
            ["score"] = new Field(S, a => S(a.score)),
            ["scoreNumerator"] = new Field(S, a => S(a.scoreNumerator)),
            ["scoreDenominator"] = new Field(S, a => S(a.scoreDenominator)),
            ["baseTotal"] = new Field(S, a => S(a.baseTotal)),
            ["pipSum"] = new Field(S, a => S(a.pipSum)),
            ["pipContributions"] = new Field(e => Seq(List(e)), a => Seq(a.pipContributions)),
            ["pipRetriggers"] = new Field(e => Seq(List(e)), a => Seq(a.pipRetriggers)),
            ["sealedDice"] = new Field(e => Seq(List(e)), a => Seq(a.sealedDice)),
            ["controllerBaseAdds"] = new Field(e => Rows(e, "emitterId", "abilityId", "amount"), a => Rows(a.controllerBaseAdds, x => x.emitterId, x => x.abilityId, x => x.amount)),
            ["enchantBaseAdd"] = new Field(S, a => S(a.enchantBaseAdd)),
            ["primaryHandId"] = new Field(S, a => S(a.primaryHandId)),
            ["chosenGroupId"] = new Field(E, a => E(a.chosenGroupId)),
            ["handMultAdd100"] = new Field(S, a => S(a.handMultAdd100)),
            ["handMultBeforeModifier100"] = new Field(S, a => S(a.handMultBeforeModifier100)),
            ["totalHandMult100"] = new Field(S, a => S(a.totalHandMult100)),
            ["colorId"] = new Field(E, a => E(a.colorId)),
            ["colorAdd100"] = new Field(S, a => S(a.colorAdd100)),
            // v1.1.5 (RULES_DELTA 9): the scatter and colour terms of H, the run lengths and the retrigger events with C160's add.
            ["scatterMult100"] = new Field(S, a => S(a.scatterMult100)),
            ["colorHandMult100"] = new Field(S, a => S(a.colorHandMult100)),
            ["straightRunLength"] = new Field(S, a => S(a.straightRunLength)),
            ["straightRequiredLength"] = new Field(S, a => S(a.straightRequiredLength)),
            ["retriggerEvents"] = new Field(S, a => S(a.retriggerEvents)),
            ["retriggerBaseAdd"] = new Field(S, a => S(a.retriggerBaseAdd)),
            // v1.1.6 (RULES_DELTA 6.1-c, 2.5; W4 reading G-14): what C158 counts and takes, and the star each source reads.
            ["repeatedScores"] = new Field(S, a => S(a.repeatedScores)),
            ["repeatedScoresCounted"] = new Field(S, a => S(a.repeatedScoresCounted)),
            ["sourceStars"] = new Field(e => Rows(e, "emitterId", "abilityId", "star"), a => Rows(a.sourceStars, x => x.emitterId, x => x.abilityId, x => x.star)),
            ["redGroupKey"] = new Field(S, a => S(a.redValue)),
            ["redMemberIndices"] = new Field(e => Seq(List(e)), a => Seq(RedMembers(a, cfg))),
            ["redCount"] = new Field(S, a => S(a.redCount)),
            ["redPoolCount"] = new Field(S, a => S(a.redPoolCount)),
            ["redBonusCount"] = new Field(S, a => S(a.redBonusCount)),
            ["redMult100"] = new Field(S, a => S(a.redMult100)),
            ["additiveEntries"] = new Field(e => Rows(e, new[] { "kind", "abilityId", "emitterId", "stateOwnerId", "dieIndex", "amount100" }, new[] { "emitterId", "stateOwnerId" }),
                a => Rows(a.additiveEntries, x => x.kind, x => x.abilityId, x => E(x.emitterId), x => E(x.stateOwnerId), x => x.dieIndex, x => x.amount100)),
            ["additiveTotal100"] = new Field(S, a => S(a.additiveTotal100)),
            ["enchantAdditiveCount"] = new Field(S, a => S(a.enchantAdditiveCount)),
            ["multiplierFactors"] = new Field(e => Rows(e, FactorKeys), a => Factors(a.multiplierFactors)),
            // RULES_DELTA v111 12.2 (ruling after the p1.1.1 comparison): the ability id of each multiplier factor, in
            // factor order. The emitter instances are compared through multiplierFactors.
            ["triggeredMultiplierIds"] = new Field(e => Seq(List(e)), a => Seq(a.triggeredMultiplierIds)),
            ["controllerMultiplierNumerator"] = new Field(S, a => S(a.controllerMultiplierNumerator)),
            ["controllerMultiplierDenominator"] = new Field(S, a => S(a.controllerMultiplierDenominator)),
            ["globalFactors"] = new Field(e => Rows(e, FactorKeys), a => Factors(a.globalFactors)),
            ["triggeredSourceIds"] = new Field(e => Seq(List(e)), a => Seq(a.triggeredSourceIds)),
            ["triggeredControllerIds"] = new Field(e => Seq(List(e)), a => Seq(a.triggeredControllerIds)),
        };
        private static readonly Dictionary<string, Field> PlanFields = new Dictionary<string, Field>(StringComparer.Ordinal)
        {
            ["earnedGold"] = new Field(S, a => S(a.afterScorePlan.earnedGold)),
            ["goldSpent"] = new Field(S, a => S(a.afterScorePlan.goldSpent)),
            ["copyFirstToSecond"] = new Field(S, a => S(a.afterScorePlan.copyFirstToSecond)),
            ["dyeAllFacesRed"] = new Field(S, a => S(a.afterScorePlan.dyeAllFacesRed)),
            ["growthNetDelta"] = new Field(S, a => S(a.afterScorePlan.growthNetDelta)),
            ["growthIndices"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.growthIndices)),
            ["redSpreadIndices"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.redSpreadIndices)),
            ["blueSpreadIndices"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.blueSpreadIndices)),
            ["cultivationSourceBindings"] = new Field(e => Rows(e, "abilityId", "emitterId", "stateOwnerId"), a => Rows(a.afterScorePlan.cultivationSourceBindings, x => x.abilityId, x => x.emitterId, x => x.stateOwnerId)),
            ["faceChanges"] = new Field(e => Rows(e, new[] { "sourceId", "emitterId", "stateOwnerId", "dieId", "faceId", "kind", "amount", "text" }, new[] { "text" }),
                a => Rows(a.afterScorePlan.faceChanges, x => x.sourceId, x => x.emitterId, x => x.stateOwnerId, x => x.dieId, x => x.faceId, x => x.kind, x => x.amount, x => E(x.text))),
            ["growthChanges"] = new Field(e => Rows(e, "ownerInstanceId", "abilityId", "delta", "reset", "halve"), a => Rows(a.afterScorePlan.growthChanges, x => x.ownerInstanceId, x => x.abilityId, x => x.delta, x => x.reset, x => x.halve)),
            ["upgradeHandId"] = new Field(E, a => E(a.afterScorePlan.upgradeHandId)),
            ["upgradeRequested"] = new Field(S, a => S(a.afterScorePlan.upgradeRequested)),
            ["upgradeApplied"] = new Field(S, a => S(a.afterScorePlan.upgradeApplied)),
            ["nextPreviousPrimary"] = new Field(S, a => S(a.afterScorePlan.nextPreviousPrimary)),
            ["nextColorOwnerIds"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.nextColorOwnerIds)),
            ["randomFactorOwnerIds"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.randomFactorOwnerIds)),
            ["cannonRiskEmitterIds"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.cannonRiskEmitterIds)),
            ["glassRiskDieIds"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.glassRiskDieIds)),
            // v1.1.6 (RULES_DELTA 7-d; W4 reading G-06): the complete targets of C07, C26 and C36 / C37.
            ["copyFirstToIndices"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.copyFirstToIndices)),
            ["dyeAllFacesRedIndices"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.dyeAllFacesRedIndices)),
            ["pipDeltaByDie"] = new Field(e => Seq(List(e)), a => Seq(a.afterScorePlan.pipDeltaByDie)),
        };
        public static readonly string[] ExpectedFieldNames =
        {
            "score", "scoreNumerator", "scoreDenominator", "baseTotal", "pipSum", "pipContributions", "pipRetriggers", "sealedDice", "controllerBaseAdds", "enchantBaseAdd",
            "primaryHandId", "chosenGroupId", "handMultAdd100", "handMultBeforeModifier100", "totalHandMult100", "colorId", "colorAdd100", "redGroupKey", "redMemberIndices",
            "scatterMult100", "colorHandMult100", "straightRunLength", "straightRequiredLength", "retriggerEvents", "retriggerBaseAdd",
            "redCount", "redPoolCount", "redBonusCount", "redMult100", "additiveEntries", "additiveTotal100", "enchantAdditiveCount", "multiplierFactors", "triggeredMultiplierIds",
            "controllerMultiplierNumerator", "controllerMultiplierDenominator", "globalFactors", "triggeredSourceIds", "triggeredControllerIds", "afterScorePlan",
            "repeatedScores", "repeatedScoresCounted", "sourceStars" // v1.1.6
        };
        public static readonly string[] ExpectedPlanFieldNames =
        {
            "earnedGold", "goldSpent", "copyFirstToSecond", "dyeAllFacesRed", "growthNetDelta", "growthIndices", "redSpreadIndices", "blueSpreadIndices", "cultivationSourceBindings",
            "faceChanges", "growthChanges", "upgradeHandId", "upgradeRequested", "upgradeApplied", "nextPreviousPrimary", "nextColorOwnerIds", "randomFactorOwnerIds",
            "cannonRiskEmitterIds", "glassRiskDieIds", "copyFirstToIndices", "dyeAllFacesRedIndices", "pipDeltaByDie" // v1.1.6
        };
        private static string Short(string text) => text.Length <= 400 ? text : text.Substring(0, 400) + "...(" + text.Length + " chars)";
        private static void Diff(Dictionary<string, Field> fields, string prefix, Dictionary<string, object> expected, ScoreBreakdown actual, bool complete, List<string> differences)
        {
            foreach (var pair in expected)
            {
                if (prefix == "" && pair.Key == "afterScorePlan") continue;
                if (!fields.TryGetValue(pair.Key, out Field field)) { differences.Add(prefix + pair.Key + ": the file has a field this test does not compare"); continue; }
                string want, got;
                try { want = field.expected(pair.Value); } catch (Exception ex) { differences.Add(prefix + pair.Key + ": unreadable expected value (" + ex.Message + ")"); continue; }
                got = field.actual(actual);
                if (!string.Equals(want, got, StringComparison.Ordinal)) differences.Add(prefix + pair.Key + ": expected " + Short(want) + " actual " + Short(got));
            }
            if (complete) foreach (string name in fields.Keys) if (!expected.ContainsKey(name)) differences.Add(prefix + name + ": missing from the file");
        }
        /// <summary>Every difference between one expectation block and the game's breakdown, as "field: expected X
        /// actual Y". `complete` requires the full field set (case.expected); hand checks are a subset.</summary>
        public static List<string> Differences(Dictionary<string, object> expected, Dictionary<string, object> plan, ScoreBreakdown actual, GameConfig cfg, bool complete)
        {
            var differences = new List<string>();
            if (expected != null) Diff(BreakdownFields(cfg), "", expected, actual, complete, differences);
            if (plan != null) Diff(PlanFields, "afterScorePlan.", plan, actual, complete, differences);
            else if (complete) differences.Add("afterScorePlan: missing from the file");
            return differences;
        }
        /// <summary>All differences for one case: the full expected block plus, where present, the hand-written checks.</summary>
        public static List<string> Differences(V113GoldenCase example, ScoreBreakdown actual, GameConfig cfg)
        {
            var differences = Differences(example.expected, example.expected.ContainsKey("afterScorePlan") ? Obj(example.expected["afterScorePlan"]) : null, actual, cfg, true);
            if (example.handChecks != null)
            {
                var unknown = example.handChecks.Keys.Where(k => k != "expected" && k != "afterScorePlan" && k != "capacityBeforeItems").ToArray();
                if (unknown.Length > 0) differences.Add("handChecks: unknown block " + string.Join(",", unknown));
                // p1.1.3 (RULES_DELTA v113 2): the hand-computed bar of the hand before capacity items, against the game's
                // per-hand capacity of the frozen row (its disabled list is the stage's and the hand's together).
                if (example.handChecks.TryGetValue("capacityBeforeItems", out object bar) && bar != null)
                {
                    var snap = Snapshot(example, cfg);
                    ControllerRules.HandCapacity(snap.equippedControllers, cfg, snap.mimicBindings, string.IsNullOrEmpty(snap.modifierId) ? null : snap.modifierId,
                        snap.disabledControllerIds, 0, snap.debug, out int beforeItems);
                    if (beforeItems != (long)bar) differences.Add("handChecks.capacityBeforeItems: expected " + S(bar) + " actual " + beforeItems);
                }
                var hand = Differences(example.handChecks.ContainsKey("expected") ? Obj(example.handChecks["expected"]) : null,
                    example.handChecks.ContainsKey("afterScorePlan") ? Obj(example.handChecks["afterScorePlan"]) : null, actual, cfg, false);
                differences.AddRange(hand.Select(d => "handChecks." + d));
            }
            return differences;
        }
        /// <summary>Scores one case and fails with every differing field. Returns the snapshot and the breakdown so
        /// that a caller can go on to check the explanation.</summary>
        public static ScoreBreakdown AssertCase(V113GoldenCase example, GameConfig cfg, out SubmissionSnapshot snapshot)
        {
            snapshot = Snapshot(example, cfg); string before = JsonUtility.ToJson(snapshot);
            var actual = ScoreCalculator.Evaluate(snapshot, cfg);
            var differences = Differences(example, actual, cfg);
            Assert.That(differences, Is.Empty, example.id + " " + example.description + "\n  " + string.Join("\n  ", differences));
            Assert.That(JsonUtility.ToJson(snapshot), Is.EqualTo(before), example.id + ": scoring mutated its input.");
            return actual;
        }
        /// <summary>Instance ids of `card` in the case, and whether each of them is a triggered source.</summary>
        public static bool AllInstances(V113GoldenCase example, string card, int copies, bool triggered, bool allowDisabled, ScoreBreakdown actual)
        {
            var instances = List(example.input["controllers"]).Select(Obj).Where(c => Str(c, "definitionId") == card).Select(c => Str(c, "instanceId")).ToArray();
            if (instances.Length != copies) return false;
            if (!allowDisabled && Strings(example.input["disabledControllerIds"]).Any(id => instances.Contains(id))) return false;
            var expected = new HashSet<string>(Strings(example.expected["triggeredSourceIds"]), StringComparer.Ordinal);
            var got = new HashSet<string>(actual.triggeredSourceIds, StringComparer.Ordinal);
            return instances.All(id => expected.Contains(id) == triggered && got.Contains(id) == triggered);
        }

        // ---- functions: input -> ControllerRules -> canonical text --------------------------------------------
        /// <summary>The fields of each kind's `expected` block that are compared with the game.</summary>
        public static readonly Dictionary<string, string[]> FunctionCompared = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["windowCandidates"] = new[] { "candidates", "ticketCount" },
            ["handDisableCandidates"] = new[] { "candidates", "ticketCount", "handDisabledIds" },
            ["stageScoreAfter"] = new[] { "score" },
            ["rollToll"] = new[] { "toll", "rejected", "walletAfter" },
            // p1.1.3 (RULES_DELTA v113 2, 3, 6.2, 7)
            ["handCapacity"] = new[] { "beforeItems", "capacity" },
            ["handUpgradeLegal"] = new[] { "legal" },
            ["requiredStraightLength"] = new[] { "requiredLength" },
            ["altarGrowth"] = new[] { "growthDelta" },
            ["specialDiePipRanks"] = new[] { "ranks" },
            // p1.1.6 (RULES_DELTA v116 2.6; DIAMOND_PARAMS C34 / C35)
            // M1B-1 adds mergedPartPrices: what each part of a merge of this shop resold for (RULES_DELTA 2.6-d).
            // M1B-2 adds extraGold: the gold a diamond C140 pays on top of a sale (RULES_DELTA 2.6-e).
            ["sellPrice"] = new[] { "listPrice", "recyclePrice", "salePrice", "mergedPartPrices", "extraGold" },
            ["biasShift"] = new[] { "netPoints", "shiftPoints" },
            // p1.1.6 M1B-1 (RULES_DELTA v116 3-c, 3-d, 3-e): every field of the merge outcome.
            ["mergeResult"] = new[] { "keptInstanceId", "removedInstanceIds", "star", "growth", "growthFrom", "growthCatchup", "growthCatchupFrom", "enchantmentIds", "cashOut", "cashOutGold",
                "saleBonus", "fund", "cultivationFacesChanged", "activeColor", "starPip", "otherStateFrom", "readings" },
            // p1.1.6 M1B-2 (RULES_DELTA v116 2.2, 7-d; DIAMOND_PARAMS): the session-side cards.
            ["freeUnlocksPerHand"] = new[] { "freeUnlocks", "sourceIds" },
            ["grantCount"] = new[] { "perSource", "asked", "granted" },
            ["mercenaryDice"] = new[] { "temporaryDiceCap", "asked", "granted" },
            ["giftOffer"] = new[] { "choices", "picks" },
            // p1.1.6 M3 (RULES_DELTA v116 10.2): every target of an endless group and the B(0) it grows from.
            ["endlessTargets"] = new[] { "base", "normalTarget", "pressureTarget", "pressureChallengeTarget", "bossTarget" },
        };
        /// <summary>Fields the reference adds for explanation and the game has no counterpart for: how far the window
        /// test was widened (relaxDistance) and whether it fell back to every unused regular modifier (allRemaining).
        /// The candidate list they lead to is compared in full. docs/specs/v112/W4B_NOTES.md section 3.</summary>
        public static readonly Dictionary<string, string[]> FunctionNotCompared = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["windowCandidates"] = new[] { "relaxDistance", "allRemaining" },
            ["handDisableCandidates"] = Array.Empty<string>(),
            ["stageScoreAfter"] = Array.Empty<string>(),
            ["rollToll"] = Array.Empty<string>(),
            ["handCapacity"] = Array.Empty<string>(),
            ["handUpgradeLegal"] = Array.Empty<string>(),
            ["requiredStraightLength"] = Array.Empty<string>(),
            ["altarGrowth"] = Array.Empty<string>(),
            // How often each ranked pip occurs: the reference's explanation of the ranking; the game keeps only the order.
            ["specialDiePipRanks"] = new[] { "counts" },
            // p1.1.6: every field of sellPrice is compared since M1B-2 (the gold a diamond C140 pays on top of a sale,
            // RULES_DELTA 2.6-e, was the last one left out).
            ["sellPrice"] = Array.Empty<string>(),
            ["biasShift"] = Array.Empty<string>(),
            ["mergeResult"] = Array.Empty<string>(),
            ["freeUnlocksPerHand"] = Array.Empty<string>(),
            ["grantCount"] = Array.Empty<string>(),
            ["mercenaryDice"] = Array.Empty<string>(),
            ["giftOffer"] = Array.Empty<string>(),
            ["endlessTargets"] = Array.Empty<string>(),
        };
        public static readonly Dictionary<string, string[]> FunctionInputs = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["windowCandidates"] = new[] { "cycle", "usedModifierIds" },
            ["handDisableCandidates"] = new[] { "controllers", "stageDisabledIds", "active", "ticket" },
            ["stageScoreAfter"] = new[] { "before", "hand", "active" },
            ["rollToll"] = new[] { "rollsUsed", "active", "amount", "wallet" },
            ["handCapacity"] = new[] { "controllers", "bindings", "stageDisabledIds", "handDisabledIds", "modifierId", "itemCapacityBonus", "debug" },
            ["handUpgradeLegal"] = new[] { "id", "level", "permanentDice" },
            ["requiredStraightLength"] = new[] { "c29Sources" },
            ["altarGrowth"] = new[] { "soldDefinitionId", "enchantmentId" },
            ["specialDiePipRanks"] = new[] { "permanentDice" },
            ["sellPrice"] = new[] { "definitionId", "star", "enchantmentIds", "saleBonus", "fund", "cultivationFacesChanged", "acquiredThisShop", "paidPrice", "otherRecycleKingStars", "mergedThisShopFrom" },
            ["biasShift"] = new[] { "c34Stars", "c35Stars", "lowFacePoints", "highFacePoints" },
            ["mergeResult"] = new[] { "cards" },
            ["freeUnlocksPerHand"] = new[] { "controllers", "bindings", "disabledIds" },
            ["grantCount"] = new[] { "cardId", "stars", "room" },
            ["mercenaryDice"] = new[] { "stars", "temporaryDice", "activeDice" },
            ["giftOffer"] = new[] { "cardId", "stars", "room" },
            ["endlessTargets"] = new[] { "difficultyId", "group" },
        };
        /// <summary>v1.1.6 M1B-2: the sources a vector names by star only: one real card of `cardId` per star, in row order.</summary>
        private static ControllerInstance[] StarRow(string cardId, object stars)
            => List(stars).Select((star, n) => new ControllerInstance { instanceId = "ctl_" + (n + 1).ToString("D2"), definitionId = cardId, star = checked((int)(long)star), acquiredSerial = n + 1 }).ToArray();
        /// <summary>v1.1.6 M1B-1: canonical text of a value that holds objects (a list of cash-outs, the readings of a merge):
        /// an object as {key=value,...} in key order, a list as [..], anything else as <see cref="S"/>.</summary>
        public static string Deep(object value)
        {
            if (value is Dictionary<string, object> map) return "{" + string.Join(",", map.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key + "=" + Deep(p.Value))) + "}";
            if (value is List<object> list) return "[" + string.Join(",", list.Select(Deep)) + "]";
            return S(value);
        }
        private static bool HoldsObjects(object value) => value is Dictionary<string, object> || (value is List<object> list && list.Any(x => x is Dictionary<string, object>));
        /// <summary>A card of a mergeResult or sellPrice vector: its star, enchantment list and the state fields the vector names.</summary>
        private static ControllerInstance VectorCard(Dictionary<string, object> c, string instanceId, int serial)
        {
            var card = new ControllerInstance { instanceId = instanceId, definitionId = Str(c, "definitionId"), star = Int(c, "star"), acquiredSerial = serial };
            card.SetEnchantments(Strings(c["enchantmentIds"]));
            card.state.saleBonus = Num(c, "saleBonus"); card.state.fundAccrual = Num(c, "fund"); card.state.cultivationFacesChanged = Int(c, "cultivationFacesChanged");
            if (c.ContainsKey("growth")) { card.state.growth = Num(c, "growth"); card.state.growthCatchup = Num(c, "growthCatchup"); card.state.activeColor = Str(c, "activeColor"); card.state.starPip = Int(c, "starPip"); }
            return card;
        }
        /// <summary>v1.1.6 (W4_NOTES 3.11): inputs the p1.1.6 vectors may add to a p1.1.5 kind: the star of the sold card
        /// (RULES_DELTA 2.6-b) and the diamond C29 sources (DIAMOND_PARAMS C29). A vector without them is a one-star vector.</summary>
        public static readonly Dictionary<string, string[]> FunctionOptionalInputs = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["altarGrowth"] = new[] { "soldStar" }, ["requiredStraightLength"] = new[] { "c29DiamondSources" },
        };
        public static string[] OptionalInputs(string kind) => FunctionOptionalInputs.TryGetValue(kind, out string[] keys) ? keys : Array.Empty<string>();
        /// <summary>v1.1.6: a vector that needs the star level of a card (a diamond in its row, a sold diamond, diamond C29
        /// sources). M1A step 1 leaves these out; they join when the rules core reads stars (docs/specs/v116/M1A_NOTES.md).</summary>
        public static bool NeedsStar(V113GoldenVector vector)
            => OptionalInputs(vector.kind).Any(vector.input.ContainsKey)
                || (vector.input.TryGetValue("controllers", out object row) && List(row).Select(Obj).Any(c => c.ContainsKey("star") && (long)c["star"] != 1));
        /// <summary>What the game gives for one function vector, as canonical text per expected field. The pure
        /// functions return the candidates, the stage score and the toll; the derived fields follow the session's use of
        /// them, quoted next to each.</summary>
        public static Dictionary<string, string> FunctionActual(V113GoldenVector vector, GameConfig cfg)
        {
            var i = vector.input; var got = new Dictionary<string, string>(StringComparer.Ordinal);
            switch (vector.kind)
            {
                case "windowCandidates":
                {
                    var pool = ControllerRules.WindowCandidates(cfg, Int(i, "cycle"), Strings(i["usedModifierIds"])).Select(m => m.id).ToArray();
                    got["candidates"] = Seq(pool);
                    // GameSession.DrawModifier: one stage-stream ticket NextIndex(pool length) picks the index; an empty pool draws none.
                    got["ticketCount"] = S((long)pool.Length);
                    break;
                }
                case "handDisableCandidates":
                {
                    var controllers = List(i["controllers"]).Select(Obj).Select(c => new ControllerInstance { instanceId = Str(c, "instanceId"), definitionId = "C01", alive = Flag(c, "alive") }).ToArray();
                    var candidates = ControllerRules.HandDisableCandidates(controllers, Strings(i["stageDisabledIds"]));
                    // GameSession.StartHand: while DisableRandomPerHand is effective and a candidate exists, one effect-stream
                    // ticket NextIndex(candidates) names the card (amount 1); otherwise no ticket and an empty hand list.
                    bool draws = Flag(i, "active") && candidates.Length > 0;
                    got["candidates"] = Seq(candidates);
                    got["ticketCount"] = S((long)(draws ? candidates.Length : 0));
                    got["handDisabledIds"] = Seq(draws ? new[] { candidates[Int(i, "ticket")] } : Array.Empty<string>());
                    break;
                }
                case "stageScoreAfter":
                {
                    // RULES_DELTA v112 4.6: the stage score after a valid submission, max(before, hand) while BestHandOnly is
                    // effective and before + hand otherwise. Exact decimal strings in and out, compared directly.
                    got["score"] = S(ControllerRules.StageScoreAfter(Str(i, "before"), Str(i, "hand"), Flag(i, "active")));
                    break;
                }
                case "rollToll":
                {
                    int toll = ControllerRules.RollToll(Int(i, "rollsUsed"), Flag(i, "active"), Int(i, "amount"));
                    long wallet = Num(i, "wallet");
                    // GameSession.Roll: Check(gold >= toll) before anything else, so a wallet below the toll refuses the roll
                    // and keeps the gold; otherwise the toll is paid.
                    bool rejected = wallet < toll;
                    got["toll"] = S((long)toll); got["rejected"] = S(rejected); got["walletAfter"] = S(rejected ? wallet : wallet - toll);
                    break;
                }
                case "handCapacity":
                {
                    // GameSession.HandCapacity: the row with the per-hand list joined to the stage list (ActiveDisabled), the
                    // modifier in force ("" = none) and the stage's capacity items. Bindings as in Snapshot: an object gives
                    // explicit bindings, a null target meaning "no target".
                    var controllers = List(i["controllers"]).Select(Obj).Select((c, n) => new ControllerInstance { instanceId = Str(c, "instanceId"), definitionId = Str(c, "definitionId"), alive = Flag(c, "alive"), enchantmentId = "none", acquiredSerial = n + 1, state = new ControllerDynamicState(),
                        star = c.ContainsKey("star") ? Int(c, "star") : 1 }).ToArray(); // v1.1.6: the star of each card (1 without it)
                    MimicBinding[] bindings = i["bindings"] == null ? null : Obj(i["bindings"]).Select(b => new MimicBinding { sourceInstanceId = b.Key, targetInstanceId = (string)b.Value }).ToArray();
                    string modifier = Str(i, "modifierId");
                    var disabled = Strings(i["stageDisabledIds"]).Concat(Strings(i["handDisabledIds"])).Distinct(StringComparer.Ordinal).ToArray();
                    int capacity = ControllerRules.HandCapacity(controllers, cfg, bindings, modifier.Length == 0 ? null : modifier, disabled, Int(i, "itemCapacityBonus"), Flag(i, "debug"), out int beforeItems);
                    got["beforeItems"] = S((long)beforeItems); got["capacity"] = S((long)capacity);
                    break;
                }
                case "handUpgradeLegal":
                    got["legal"] = S(ControllerRules.HandUpgradeLegal(cfg, Str(i, "id"), Int(i, "level"), Int(i, "permanentDice")));
                    break;
                // v1.1.5 (RULES_DELTA 3.1): the run a straight needs with k effective C29 sources.
                case "requiredStraightLength":
                    got["requiredLength"] = S(HandEvaluator.RequiredStraightLength(cfg, Int(i, "c29Sources"), i.ContainsKey("c29DiamondSources") ? Int(i, "c29DiamondSources") : 0)); // v1.1.6: + diamond sources
                    break;
                case "altarGrowth":
                    // GameSession.GrowAltars: the step of one receiving sale; the enchantment of the sold card is not read.
                    got["growthDelta"] = S(ControllerRules.AltarGrowthStep(cfg, Str(i, "soldDefinitionId"), i.ContainsKey("soldStar") ? Int(i, "soldStar") : 1)); // v1.1.6 (2.6-b): a sold diamond
                    break;
                case "specialDiePipRanks":
                {
                    var dice = List(i["permanentDice"]).Select(d => List(d).Select(p => checked((int)(long)p)).ToArray()).ToArray();
                    got["ranks"] = Seq(ControllerRules.SpecialDiePipRanks(cfg, dice).Select(p => (object)(long)p));
                    break;
                }
                case "sellPrice":
                {
                    // RULES_DELTA v116 2.6-a, 2.6-c: the list price is the base price (three times for a diamond) plus every
                    // enchantment premium. GameSession.SalePrice: full list price while a C140 source acts (another one, or
                    // the sold card itself, W4 reading G-10) and the card was not acquired in the open shop, half otherwise,
                    // never below the minimum; plus the sale bonus, the fund and the cultivation bonus; a card bought in the
                    // open shop sells for at most what was paid.
                    var card = new ControllerInstance { instanceId = "sold", definitionId = Str(i, "definitionId"), star = Int(i, "star"), acquiredSerial = 1 };
                    card.SetEnchantments(Strings(i["enchantmentIds"]));
                    bool fresh = Flag(i, "acquiredThisShop"), full = !fresh && (List(i["otherRecycleKingStars"]).Count > 0 || card.definitionId == "C140");
                    got["listPrice"] = S(ControllerRules.ListPrice(card, cfg));
                    got["recyclePrice"] = S(ControllerRules.SalePrice(card, cfg, full));
                    card.state.saleBonus = Num(i, "saleBonus"); card.state.fundAccrual = Num(i, "fund"); card.state.cultivationFacesChanged = Int(i, "cultivationFacesChanged");
                    // M1B-1 (RULES_DELTA 2.6-d; GameSession.MergeCopies and SalePrice): a diamond merged in the open shop sells
                    // there for at most the sum of what its three parts sold for, each by the same rules (its own
                    // "acquired here" and paid price; full price while a C140 source acts and it was not acquired here).
                    bool kings = List(i["otherRecycleKingStars"]).Count > 0; long cap = -1;
                    if (i["mergedThisShopFrom"] == null) got["mergedPartPrices"] = S(null);
                    else
                    {
                        var prices = List(i["mergedThisShopFrom"]).Select(Obj).Select((p, n) => ControllerRules.ShopSalePrice(VectorCard(p, "part-" + n, n + 2), cfg, kings || Str(p, "definitionId") == "C140",
                            Flag(p, "acquiredThisShop"), p["paidPrice"] == null ? -1 : Num(p, "paidPrice"))).ToArray();
                        got["mergedPartPrices"] = Seq(prices.Select(p => (object)p)); cap = prices.Sum();
                    }
                    got["salePrice"] = S(ControllerRules.ShopSalePrice(card, cfg, kings || card.definitionId == "C140", fresh, i["paidPrice"] == null ? -1 : Num(i, "paidPrice"), cap));
                    // M1B-2 (RULES_DELTA 2.6-e; GameSession.Sell): on top of the price, every C140 source other than the sold
                    // card pays the goldPerSale of the star it reads (only a diamond has it) unless the card was acquired in
                    // the open shop. A diamond merged there keeps the record of the kept card (3-k), which the vector gives
                    // as acquiredThisShop.
                    got["extraGold"] = S(ControllerRules.RecycleBonus(cfg, ControllerRules.ResolveSources(StarRow("C140", i["otherRecycleKingStars"]), null, null, null), fresh));
                    break;
                }
                case "freeUnlocksPerHand":
                {
                    // RULES_DELTA 7-d; GameSession.QuoteUnlock: the allowance of a hand is the largest one among the effective
                    // C154 sources (a mimic reads the star of 2.5, a card disabled for the hand has no ability).
                    var controllers = List(i["controllers"]).Select(Obj).Select((c, n) => new ControllerInstance { instanceId = Str(c, "instanceId"), definitionId = Str(c, "definitionId"), alive = Flag(c, "alive"), star = Int(c, "star"), acquiredSerial = n + 1 }).ToArray();
                    var bindings = Obj(i["bindings"]).Select(b => new MimicBinding { sourceInstanceId = b.Key, targetInstanceId = (string)b.Value }).ToArray();
                    var sources = ControllerRules.ResolveSources(controllers, bindings.Length == 0 ? null : bindings, Strings(i["disabledIds"]), null);
                    got["freeUnlocks"] = S((long)ControllerRules.FreeUnlocksPerHand(cfg, sources));
                    got["sourceIds"] = Seq(sources.Where(x => x.abilityId == "C154").Select(x => x.emitterId));
                    break;
                }
                case "grantCount":
                {
                    // RULES_DELTA 2.2-a, 7-d; DIAMOND_PARAMS: every source gives the amount of the star it reads
                    // (ControllerRules.SessionAmount, the one function the session reads these cards through) and the
                    // sources add up. `room` is what the session's own limit leaves (free item slots for C110, permanent
                    // dice below the cap for C116, cards that can be enchanted for C114, the price above 1 for C98).
                    var sources = ControllerRules.ResolveSources(StarRow(Str(i, "cardId"), i["stars"]), null, null, null);
                    var each = sources.Select(x => (long)ControllerRules.SessionAmount(cfg, x)).ToArray(); long asked = ControllerRules.SessionSum(cfg, sources, Str(i, "cardId"));
                    got["perSource"] = Seq(each.Select(n => (object)n)); got["asked"] = S(asked);
                    got["granted"] = S(ControllerRules.GrantedWithin(asked, i["room"] == null ? -1 : Num(i, "room")));
                    break;
                }
                case "mercenaryDice":
                {
                    // DIAMOND_PARAMS C136; GameSession.ApplyStageStartControllers: the sources act left to right, each adding
                    // its dice while the temporary cap (3, or 4 while a diamond C136 is held) and the 10 dice in all have room.
                    var row = StarRow("C136", i["stars"]); var sources = ControllerRules.ResolveSources(row, null, null, null);
                    int cap = ControllerRules.TemporaryDiceCap(cfg, row), temporary = Int(i, "temporaryDice"), active = Int(i, "activeDice"); long granted = 0;
                    foreach (var source in sources)
                    {
                        long now = ControllerRules.GrantedWithin(ControllerRules.SessionAmount(cfg, source), ControllerRules.MercenaryRoom(cfg, temporary, active, cap));
                        granted += now; temporary += (int)now; active += (int)now;
                    }
                    got["temporaryDiceCap"] = S((long)cap); got["asked"] = S(ControllerRules.SessionSum(cfg, sources, "C136")); got["granted"] = S(granted);
                    break;
                }
                case "giftOffer":
                {
                    // DIAMOND_PARAMS C111 / C113, RULES_DELTA 7-d; GameSession.GenerateShop: the candidates are the largest
                    // giftChoices among the sources, the picks their giftPicks together and never more than the candidates.
                    // `room` is the free item slots: a gift item needs one when it is claimed (ValidatePurchase), so no
                    // more than that many can be taken.
                    ControllerRules.GiftOffer(cfg, ControllerRules.ResolveSources(StarRow(Str(i, "cardId"), i["stars"]), null, null, null), Str(i, "cardId"), out int choices, out int picks);
                    got["choices"] = S((long)choices); got["picks"] = S(i["room"] == null ? picks : ControllerRules.GrantedWithin(picks, Num(i, "room")));
                    break;
                }
                case "mergeResult":
                {
                    // RULES_DELTA v116 3-c, 3-d, 3-e: ControllerRules.Merge works the outcome out from the three cards in row
                    // order and ApplyMerge writes it onto the kept card; the fields are read from that diamond. `readings`
                    // (growth cards only): what the diamond reads against the three one-star copies together, without and
                    // with the grown part halved (2.3-b, 2.4-a) - the reason 3-d takes the two parts separately.
                    var cards = List(i["cards"]).Select(Obj).Select((c, n) => VectorCard(c, Str(c, "instanceId"), n + 1)).ToArray();
                    var merge = ControllerRules.Merge(cards, cfg); var diamond = cards[0].Clone(); ControllerRules.ApplyMerge(diamond, merge);
                    got["keptInstanceId"] = S(diamond.instanceId); got["removedInstanceIds"] = Seq(merge.removedInstanceIds); got["star"] = S((long)diamond.star);
                    got["growth"] = S(diamond.state.growth); got["growthFrom"] = S(merge.growthFrom); got["growthCatchup"] = S(diamond.state.growthCatchup); got["growthCatchupFrom"] = S(merge.growthCatchupFrom);
                    got["enchantmentIds"] = Seq(diamond.Enchantments());
                    got["cashOut"] = Deep(merge.cashOut.Select(c => (object)new Dictionary<string, object> { ["enchantmentId"] = c.enchantmentId, ["fromInstanceId"] = c.fromInstanceId, ["gold"] = c.gold }).ToList());
                    got["cashOutGold"] = S(merge.cashOutGold); got["saleBonus"] = S(diamond.state.saleBonus); got["fund"] = S(diamond.state.fundAccrual);
                    got["cultivationFacesChanged"] = S((long)diamond.state.cultivationFacesChanged); got["activeColor"] = S(diamond.state.activeColor); got["starPip"] = S((long)diamond.state.starPip);
                    got["otherStateFrom"] = S(merge.otherStateFrom);
                    if (!ControllerRules.HasGrowth(diamond.definitionId)) got["readings"] = S(null);
                    else
                    {
                        Func<ControllerInstance, bool, long> read = (card, halved) => ControllerRules.TryGrowthReading(cfg, card.definitionId, card.star, card.state, halved, out long value) ? value : throw new ArgumentException("no reading");
                        got["readings"] = Deep(new Dictionary<string, object> { ["diamond"] = read(diamond, false), ["threeSum"] = cards.Sum(c => read(c, false)),
                            ["diamondHalved"] = read(diamond, true), ["threeSumHalved"] = cards.Sum(c => read(c, true)) });
                    }
                    break;
                }
                case "biasShift":
                {
                    // DIAMOND_PARAMS C34 / C35: the points of the sources net out (one star 25, diamond 100); the dice then move
                    // at most what the other faces hold. The faces carry the vector's points as weights: pips 1-3 lowFacePoints,
                    // pips 4-6 highFacePoints (1 point = 1% = 10,000 probability units).
                    Func<string, object, IEnumerable<AbilitySource>> row = (id, stars) => List(stars).Select(star => new AbilitySource { abilityId = id, star = checked((int)(long)star) });
                    int net = ProbabilityCalculator.NetBiasPoints(cfg, row("C34", i["c34Stars"]).Concat(row("C35", i["c35Stars"])));
                    int low = Int(i, "lowFacePoints"), high = Int(i, "highFacePoints");
                    var faces = Enumerable.Range(1, 6).Select(n => new FaceState { faceId = "F0" + n, permanentPip = n, baseColor = "blue", texture = "none",
                        baseWeight = (n <= 3 ? low : high) / 3 + ((n <= 3 ? n : n - 3) <= (n <= 3 ? low : high) % 3 ? 1 : 0) }).ToArray();
                    long Mass(int[] units) => units.Skip(3).Sum(u => (long)u);
                    long moved = Mass(ProbabilityCalculator.BuildUnitsForBias(faces, false, false, cfg, net)) - Mass(ProbabilityCalculator.BuildUnitsForBias(faces, false, false, cfg, 0));
                    got["netPoints"] = S((long)net); got["shiftPoints"] = S((long)Math.Round(moved / (cfg.probabilityUnits / 100.0)));
                    break;
                }
                case "endlessTargets":
                {
                    // RULES_DELTA v116 10.2-b to 10.2-d; StageTable.EndlessTargets, the one function the session (and later the
                    // interface and the simulator) reads the targets of an endless group through.
                    var t = StageTable.EndlessTargets(cfg, Str(i, "difficultyId"), Int(i, "group"));
                    got["base"] = S(t.baseTarget); got["normalTarget"] = S(t.normalTarget); got["pressureTarget"] = S(t.pressureTarget);
                    got["pressureChallengeTarget"] = S(t.pressureChallengeTarget); got["bossTarget"] = S(t.bossTarget);
                    break;
                }
                default: throw new ArgumentException("Unknown function kind " + vector.kind);
            }
            return got;
        }
        /// <summary>Every difference between one function vector and the game, as "field: expected X actual Y".</summary>
        public static List<string> FunctionDifferences(V113GoldenVector vector, GameConfig cfg, Dictionary<string, object> expected = null)
        {
            expected = expected ?? vector.expected;
            var differences = new List<string>();
            if (!FunctionCompared.ContainsKey(vector.kind)) { differences.Add("unknown function kind " + vector.kind); return differences; }
            var inputs = vector.input.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray();
            if (!inputs.Where(k => !OptionalInputs(vector.kind).Contains(k)).SequenceEqual(FunctionInputs[vector.kind].OrderBy(k => k, StringComparer.Ordinal))) differences.Add("input fields " + string.Join(",", inputs));
            Dictionary<string, string> got;
            try { got = FunctionActual(vector, cfg); }
            catch (Exception ex) { differences.Add("the game threw " + ex.GetType().Name + ": " + ex.Message); return differences; }
            foreach (var pair in expected)
            {
                if (FunctionNotCompared[vector.kind].Contains(pair.Key)) continue;
                if (!got.TryGetValue(pair.Key, out string actual)) { differences.Add(pair.Key + ": the file has a field this test does not compare"); continue; }
                string want = HoldsObjects(pair.Value) ? Deep(pair.Value) : pair.Value is List<object> list ? Seq(list) : S(pair.Value); // M1B-1: + values that hold objects
                if (!string.Equals(want, actual, StringComparison.Ordinal)) differences.Add(pair.Key + ": expected " + want + " actual " + actual);
            }
            foreach (string name in FunctionCompared[vector.kind].Concat(FunctionNotCompared[vector.kind])) if (!expected.ContainsKey(name)) differences.Add(name + ": missing from the file");
            return differences;
        }
    }

    public class V113GoldenTests
    {
        // Cards whose numbers or mechanism changed in p1.1.1 (RULES_DELTA v111 4.1-4.5, 5 and 6.1), scoring side only.
        // p1.1.2 changes no card (RULES_DELTA v112 1), so the p1.1.1 per-card matrix, carried unchanged into this file,
        // still has to cover them. C41 (the mimic) is covered by every mimic_hit case.
        private static readonly string[] ChangedCards =
            ("C02,C06,C08,C09,C10,C11,C13,C14,C17,C18,C19,C20,C27,C28,C29,C30,C31,C32,C33,C36,C37,C39,C40,C42,C43,C44,C46,C47,C48,C49,C50,C51,C53,C54,C55,C56,C57,C58,C59,"
            + "C60,C61,C62,C63,C70,C71,C72,C74,C75,C76,C77,C80,C81,C82,C83,C84,C85,C86,C87,C88,C89,C91,C92,C93,C100,C101,C102,C103,C104,C105,C106,C107,C108,C117,C119,C122,"
            + "C123,C124,C125,C126,C127,C129,C130,C132,C134,C135,C137,C138,C139,C141,C143,C144,C147,C148,C149,C150,C151,C152,C153,C155,C156").Split(',');
        // Scoring cards that trigger on every valid submission: no natural miss exists, only the disabled case.
        private static readonly HashSet<string> AlwaysTriggered = new HashSet<string>(
            "C01,C03,C09,C38,C42,C45,C46,C47,C49,C50,C53,C63,C64,C94,C101,C108,C117,C118,C119,C122,C123,C124,C141,C51,C54,C55,C56,C57,C58,C59,C60,C61,C62,C100,C125,C129,C132,C134".Split(','));
        // p1.1.3 (RULES_DELTA v113 6.3): C65 no longer needs a full bar, so it triggers on every valid submission; the
        // matrix's natural miss of p1.1.1 now triggers (checked as such, TEST_CHANGES).
        private static readonly HashSet<string> NowAlwaysP113 = new HashSet<string> { "C65" };
        private const int MatrixCards = 122;
        // The scoring effects new in p1.1.2 (RULES_DELTA v112 5); TollPerRoll, DisableRandomPerHand and
        // BestHandOnly are session rules and are covered by the function vectors. Their cases are the p1.1.2 new cases,
        // carried with their p1.1.2 tags (derivedFrom.v112Tags).
        private static readonly string[] NewScoringEffects = { "SealHighest", "LevelsDown", "MultiplierHalf", "BaseAddHalf", "PipFlip" };
        // p1.1.3 (RULES_DELTA v113 6): the cards whose scoring is new or changed. The new cases tag each "<card>:effect"
        // (the card changes the score), ":none" (held without changing it), ":mimic" and ":mortal" (under B29); the unique
        // cards also ":stack" (two copies, a debug run).
        private static readonly string[] V113ScoringCards = { "C157", "C158", "C151", "C47", "C142", "C64", "C65", "C69", "C103" };
        private static readonly string[] V113UniqueStacked = { "C157", "C158", "C151", "C47", "C142" };
        // Counts of the file as delivered (2311 = 102 new + 2209 carried; Z096-Z102, the C69 families, came with the W4
        // follow-up of 2026-11-30). The carried inputs are the 2219 inputs of the
        // p1.1.2 file less the 10 that hold C78 or C79 (retired, RULES_DELTA v113 6.1; evidence/v113/rules/golden-provenance.json):
        // Y078 of the p1.1.2 new cases, Q141 of the p1.1.1 new cases, N124/N231/N232/N234/N236 of p0.9.0 and P180/P190/P203
        // of p1.0.0. Of the carried, 2116 are of the p1.1.1 lineage and 93 are p1.1.2 new cases.
        private const int NewFloor = 102, CarriedTotal = 2209, P111Lineage = 2116, V112New = 93, P112Inputs = 2219;
        // p1.1.6 (W4_NOTES 1): the 2,582 inputs of the p1.1.5 file and at least the 593 new cases D001-D593 as delivered.
        private const int V115Inputs = 2582, V116NewFloor = 593;
        private static readonly Dictionary<string, (string prefix, int count)> CarriedSources = new Dictionary<string, (string, int)>(StringComparer.Ordinal)
        {
            ["GoldenScores.p0.8.0.json"] = ("L08-", 160), ["GoldenScoresV09.p0.9.0.json"] = ("L09-", 252), ["GoldenScoresV10.p1.0.0.json"] = ("L10-", 413),
            ["GoldenScoresV11.p1.1.0.json"] = ("L11-", 455), ["matrix"] = ("M-", 573), ["new"] = ("", 263),
        };
        private GameConfig config;
        [SetUp] public void Setup() { config = V113Golden.ReadConfig(); }
        /// <summary>A repository path (relative to the folder that holds DicePrototype/) as a full path.</summary>
        private static string RepositoryPath(string repositoryPath) => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", repositoryPath));

        public static IEnumerable Cases()
        {
            foreach (var item in V113Golden.Cases) yield return new TestCaseData(item.id).SetName("GOLD113-" + item.id);
            // v1.1.6: the new cases of the p1.1.6 file (D001...), compared field by field like the carried ones.
            foreach (var item in V113Golden.NewCasesV116) yield return new TestCaseData(item.id).SetName("GOLD116-" + item.id);
        }

        [TestCaseSource(nameof(Cases))]
        public void GoldenV113_EveryExpectedFieldMatchesTheIndependentReference(string id)
        {
            V113Golden.AssertCase(V113Golden.Case(id), config, out _);
        }

        [Test]
        public void GoldenV113_FileIsTheP113SetWith2311UniqueCases()
        {
            var header = V113Golden.Header; var cases = V113Golden.Cases;
            Assert.That(V113Golden.Str(header, "schema"), Is.EqualTo(V113Golden.Schema));
            Assert.That(V113Golden.Str(header, "configVersion"), Is.EqualTo(V113Golden.ConfigVersion));
            Assert.That(config.configVersion, Is.EqualTo(V113Golden.RulesVersion)); // T-102
            Assert.That(cases.Length, Is.GreaterThanOrEqualTo(NewFloor + CarriedTotal));
            // p1.1.6 (W4 G-01; TEST_CHANGES M1A): the file holds the 2,582 carried p1.1.5 inputs (`cases` here, read as the
            // p1.1.5 file wrote them) and the new p1.1.6 cases; caseCount and casesBySource count both by their p1.1.6 labels.
            var all = V113Golden.AllCases;
            Assert.That(V113Golden.Int(header, "caseCount"), Is.EqualTo(all.Length));
            Assert.That(all.Select(c => c.id).Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(all.Length), "Golden case ids must be unique.");
            Assert.That(cases.Length, Is.EqualTo(V115Inputs), "p1.1.6 carries every p1.1.5 input (none dropped)");
            Assert.That(cases.All(c => c.v116Source == V113Golden.V115FileName && c.v115File == V113Golden.V115File), Is.True, "carried label and file");
            Assert.That(File.Exists(RepositoryPath(V113Golden.V115File)), Is.True, V113Golden.V115File + " is missing");
            Assert.That(V113Golden.NewCasesV116.Length, Is.GreaterThanOrEqualTo(V116NewFloor), "new p1.1.6 cases");
            Assert.That(V113Golden.NewCasesV116.All(c => c.source == "new" && c.id.StartsWith("D", StringComparison.Ordinal) && c.v114Source == null && c.v112Source == null), Is.True, "a new p1.1.6 case has no derivedFrom");
            var fresh = cases.Where(c => !c.IsFromV112).ToArray(); var fromV112 = cases.Where(c => c.IsFromV112).ToArray(); var carried = cases.Where(c => c.IsCarried).ToArray();
            Assert.That(fresh.Length, Is.GreaterThanOrEqualTo(NewFloor), "new p1.1.3 cases");
            Assert.That(fresh.All(c => c.source == "new" && c.v112Source == null && c.v111Source == null && c.originId == null), Is.True, "a new case has no derivedFrom");
            // Every carried input comes from the one p1.1.2 file, keeps its p1.1.2 id behind "V112-" and is labelled with that file's name.
            Assert.That(fromV112.Length, Is.EqualTo(CarriedTotal), "the p1.1.2 inputs without a retired card");
            Assert.That(fromV112.Length + 10, Is.EqualTo(P112Inputs), "10 inputs holding C78 or C79 are left out");
            Assert.That(fromV112.Select(c => c.carriedFile).Distinct().Count(), Is.EqualTo(1), "carried inputs come from one file");
            Assert.That(fromV112[0].carriedFile, Is.EqualTo(V113Golden.CarriedFile), "the carried file is the p1.1.2 golden file");
            Assert.That(File.Exists(RepositoryPath(V113Golden.CarriedFile)), Is.True, V113Golden.CarriedFile + " is missing");
            Assert.That(File.Exists(RepositoryPath(V113Golden.P111File)), Is.True, V113Golden.P111File + " is missing");
            Assert.That(File.Exists(V113Golden.DataPath("GoldenScoresV111.json")), Is.False, "the p1.1.1 golden file has left the game data");
            Assert.That(fromV112.All(c => c.source == V113Golden.CarriedFileName && c.id == "V112-" + c.v112Id), Is.True, "carried label and id");
            Assert.That(fromV112.Count(c => c.v112Source == "new"), Is.EqualTo(V112New), "the p1.1.2 new cases");
            Assert.That(fromV112.Where(c => c.v112Source == "new").All(c => !c.IsCarried && c.v112Id.StartsWith("Y", StringComparison.Ordinal)), Is.True, "a p1.1.2 new case has no p1.1.1 lineage");
            // The p1.1.1 lineage keeps its p1.1.1 id behind "V112-V111-".
            Assert.That(carried.Length, Is.EqualTo(P111Lineage), "the p1.1.1 lineage");
            Assert.That(carried.All(c => c.v112Source == Path.GetFileName(V113Golden.P111File) && c.v112Id == "V111-" + c.v111Id && c.id == "V112-V111-" + c.v111Id), Is.True, "p1.1.1 lineage ids");
            foreach (var group in CarriedSources)
            {
                var slice = V113Golden.CarriedFrom(group.Key);
                Assert.That(slice.Length, Is.GreaterThanOrEqualTo(group.Value.count), group.Key + " inputs");
                if (group.Key == "new")
                    Assert.That(slice.All(c => c.originId == null && (c.v111Id.StartsWith("Q", StringComparison.Ordinal) || c.v111Id.StartsWith("CHAIN-", StringComparison.Ordinal))), Is.True, "the p1.1.1 new cases");
                else if (group.Key == "matrix")
                    Assert.That(slice.All(c => c.originId == null && c.v111Id.StartsWith(group.Value.prefix, StringComparison.Ordinal) && c.cardId != null && c.family != null), Is.True, "the p1.1.1 matrix");
                else
                    Assert.That(slice.All(c => c.v111Id == group.Value.prefix + c.originId && c.originFile.EndsWith("/" + group.Key, StringComparison.Ordinal)), Is.True, group.Key + " inputs name the older input they recompute");
            }
            Assert.That(CarriedSources.Keys.Sum(k => V113Golden.CarriedFrom(k).Length), Is.EqualTo(carried.Length), "A carried input with an unknown p1.1.1 source.");
            var evidence = V113Golden.Obj(header["casesBySource"]);
            // p1.1.5: casesBySource counts the p1.1.5 labels (new, GoldenScoresV114.json); the carried inputs keep their p1.1.4
            // label in `source` for the lineage checks above.
            foreach (var group in all.GroupBy(c => c.v116Source ?? c.source)) Assert.That(V113Golden.Int(evidence, group.Key), Is.EqualTo(group.Count()), group.Key + " declared count");
            Assert.That(evidence.Count, Is.EqualTo(all.Select(c => c.v116Source ?? c.source).Distinct().Count()), "casesBySource names a source without cases.");
            // The p1.1.5 labels of the carried inputs (new, GoldenScoresV114.json) are still told apart.
            Assert.That(cases.Select(c => c.v115Source ?? c.source).Distinct().OrderBy(x => x, StringComparer.Ordinal), Is.EqualTo(new[] { "GoldenScoresV114.json", "new" }));
            Assert.That(cases.Count(c => c.IsFromV114), Is.EqualTo(NewFloor + CarriedTotal), "p1.1.5 carries every p1.1.4 input (none dropped)");
            foreach (var example in all)
            {
                var controllers = V113Golden.List(example.input["controllers"]).Select(V113Golden.Obj).ToArray();
                var ids = controllers.Select(c => V113Golden.Str(c, "instanceId")).ToArray();
                Assert.That(ids.Distinct(StringComparer.Ordinal).Count(), Is.EqualTo(ids.Length), example.id + " reuses an instance id");
                Assert.That(config.removedBossModifierIds.Contains(V113Golden.Str(example.input, "modifierId")), Is.False, example.id + " uses a retired modifier");
                Assert.That(controllers.Any(c => config.removedControllerIds.Contains(V113Golden.Str(c, "definitionId"))), Is.False, example.id + " holds a retired card");
            }
            // The other parts of the file and their declared counts: 62 function vectors of p1.1.2 and 109 new ones
            // (handCapacity 38, handUpgradeLegal 46, altarGrowth 17, specialDiePipRanks 8); 13 unlock vectors; 8 shelves.
            var functionCounts = V113Golden.Obj(header["functionCounts"]);
            // p1.1.6: the file has 17 kinds; the ones compared here and the ones left to later work packages together are all of them.
            var allKinds = V113Golden.FunctionKinds.Concat(V113Golden.DeferredFunctionKinds).ToArray();
            CollectionAssert.AreEquivalent(allKinds, functionCounts.Keys);
            CollectionAssert.AreEquivalent(allKinds, V113Golden.Functions.Keys);
            foreach (string kind in allKinds) Assert.That(V113Golden.Functions[kind].Length, Is.EqualTo(V113Golden.Int(functionCounts, kind)), kind);
            Assert.That(V113Golden.Functions.Values.Sum(v => v.Length), Is.GreaterThanOrEqualTo(62 + 109));
            Assert.That(V113Golden.UnlockVectors.Count, Is.EqualTo(V113Golden.Int(header, "unlockCount")));
            Assert.That(V113Golden.UnlockVectors.Count, Is.GreaterThanOrEqualTo(13));
            Assert.That(V113Golden.ShelfVectors.Count, Is.EqualTo(V113Golden.Int(header, "shelfCount")));
            // p1.1.6 (W4 G-02): SH-01 to SH-08 as before, SH-09 and SH-10 hold one of the four new unique cards.
            Assert.That(V113Golden.ShelfVectors.Select(V113Golden.Obj).Select(v => V113Golden.Str(v, "id")), Is.EqualTo(Enumerable.Range(1, 10).Select(n => "SH-" + n.ToString("D2"))));
        }

        // p1.1.3 (RULES_DELTA v113 6): every new or changed scoring card has its effect / none / mimic / mortal cases (and
        // the unique ones a stacked debug case), and the game agrees that the card is what makes an "effect" case score
        // what it does: taking every copy of the card (and mimics bound to it) out of the row changes the score, and
        // leaves a "none" score alone.
        [Test]
        public void GoldenV113_EveryChangedCardHasEffectNoneMimicAndMortalCasesAndTheGameAgrees()
        {
            var fresh = V113Golden.Cases.Where(c => !c.IsFromV112).ToArray(); int removed = 0;
            foreach (string card in V113ScoringCards)
                foreach (string kind in new[] { "effect", "none", "mimic", "mortal", "stack" })
                {
                    if (kind == "stack" && !V113UniqueStacked.Contains(card)) continue;
                    var tagged = fresh.Where(c => c.IsFromV114 && c.tags.Contains(card + ":" + kind)).ToArray();
                    Assert.That(tagged, Is.Not.Empty, card + ":" + kind);
                    // p1.1.5 (T-015): C103 triggers up to five permanent dice now, so its p1.1.3 "none" input scores; the
                    // p1.1.5 case tagged "C103:none" (more than five dice) carries the check instead.
                    if (kind == "none" && V113Golden.MissFromP115.Contains(card)) tagged = V113Golden.TaggedP115(card, "none");
                    if (kind == "none" && V113Golden.MissFromP115.Contains(card)) Assert.That(tagged, Is.Not.Empty, card + ":none in the p1.1.5 cases");
                    if (kind == "stack") Assert.That(tagged.All(c => V113Golden.Flag(c.input, "debug")), Is.True, card + ": two copies of a unique card only in a debug run");
                    if (kind != "effect" && kind != "none") continue;
                    foreach (var example in tagged)
                    {
                        var snapshot = V113Golden.Snapshot(example, config);
                        // With a mimic in the row, removing the card would also change what the mimic copies.
                        if (snapshot.equippedControllers.Any(c => c.definitionId == "C41")) continue;
                        var gone = snapshot.equippedControllers.Where(c => c.definitionId == card).Select(c => c.instanceId).ToArray();
                        snapshot.equippedControllers = snapshot.equippedControllers.Where(c => c.definitionId != card).ToArray();
                        snapshot.disabledControllerIds = snapshot.disabledControllerIds.Where(id => !gone.Contains(id)).ToArray();
                        string without = ScoreCalculator.Evaluate(snapshot, config).score, with = V113Golden.Str(example.expected, "score");
                        if (kind == "effect") Assert.That(without, Is.Not.EqualTo(with), example.id + " " + card + " should change the score");
                        else Assert.That(without, Is.EqualTo(with), example.id + " " + card + " should leave the score");
                        removed++;
                    }
                }
            Assert.That(removed, Is.GreaterThanOrEqualTo(V113ScoringCards.Length), "every changed card is checked by removing it at least once");
        }

        [Test]
        public void GoldenV113_EveryCaseCarriesTheFullExpectedFieldSet()
        {
            foreach (var example in V113Golden.Cases)
            {
                CollectionAssert.AreEquivalent(V113Golden.ExpectedFieldNames, example.expected.Keys, example.id + " expected fields");
                CollectionAssert.AreEquivalent(V113Golden.ExpectedPlanFieldNames, V113Golden.Obj(example.expected["afterScorePlan"]).Keys, example.id + " afterScorePlan fields");
            }
        }

        // The carried p1.1.1 matrix classifies its own cases by cardId and family: hit, miss (a natural miss with
        // nothing disabled), disabled, two_hit and mimic_hit.
        [Test]
        public void GoldenV113_EveryP111ChangedCardKeepsTriggeredAndUntriggeredCases()
        {
            var matrix = V113Golden.CarriedFrom("matrix");
            var cards = matrix.Select(c => c.cardId).Distinct(StringComparer.Ordinal).ToArray();
            Assert.That(cards.Length, Is.GreaterThanOrEqualTo(MatrixCards));
            CollectionAssert.IsSubsetOf(ChangedCards, cards, "Every card changed by p1.1.1 needs matrix cases.");
            // p1.1.3 (RULES_DELTA v113 6.3): C69 needs a red group of three, which its matrix inputs (groups of two) lack; its
            // families come from the new p1.1.3 cases tagged "C69:<family>", and its old matrix hit must no longer trigger.
            var redrawn = new HashSet<string> { "C69" };
            var tagged = V113Golden.Cases.Where(c => !c.IsFromV112 && redrawn.Any(card => c.tags.Any(t => t.StartsWith(card + ":", StringComparison.Ordinal)))).ToArray();
            var results = matrix.Concat(tagged).ToDictionary(c => c.id, c => ScoreCalculator.Evaluate(V113Golden.Snapshot(c, config), config), StringComparer.Ordinal);
            Func<string, string, V113GoldenCase[]> family = (card, name) => redrawn.Contains(card)
                ? tagged.Where(c => c.tags.Contains(card + ":" + name)).ToArray()
                : matrix.Where(c => c.cardId == card && c.family == name).ToArray();
            foreach (string card in redrawn)
                Assert.That(matrix.Where(c => c.cardId == card && c.family == "hit").Any(c => V113Golden.AllInstances(c, card, 1, true, false, results[c.id])), Is.False, card + " triggers again in its p1.1.1 matrix input; drop the exception.");
            foreach (string card in cards)
            {
                Assert.That(family(card, "hit").Any(c => V113Golden.AllInstances(c, card, 1, true, false, results[c.id])), Is.True, card + " needs a case where one real copy triggers in the reference and in the game.");
                Assert.That(family(card, "disabled").Any(c => V113Golden.AllInstances(c, card, 1, false, true, results[c.id])
                    && V113Golden.Strings(c.input["disabledControllerIds"]).Length > 0), Is.True, card + " needs a case where the disabled copy does not trigger.");
                Assert.That(family(card, "two_hit").Any(c => V113Golden.AllInstances(c, card, 2, true, false, results[c.id])), Is.True, card + " needs two real copies that both trigger.");
                var mixed = family(card, "mimic_hit");
                Assert.That(mixed.Any(c =>
                {
                    var equipped = V113Golden.List(c.input["controllers"]).Select(V113Golden.Obj).ToArray();
                    var expected = V113Golden.Strings(c.expected["triggeredSourceIds"]); var got = results[c.id].triggeredSourceIds;
                    return equipped.Any(x => V113Golden.Str(x, "definitionId") == "C41" && expected.Contains(V113Golden.Str(x, "instanceId")) && got.Contains(V113Golden.Str(x, "instanceId")))
                        && equipped.Any(x => V113Golden.Str(x, "definitionId") == card && expected.Contains(V113Golden.Str(x, "instanceId")) && got.Contains(V113Golden.Str(x, "instanceId")));
                }), Is.True, card + " needs a case where a mimic and the real card both trigger.");
                if (NowAlwaysP113.Contains(card))
                    Assert.That(family(card, "miss").All(c => V113Golden.AllInstances(c, card, 1, true, false, results[c.id])), Is.True, card + ": p1.1.3 removed its condition, so the old natural miss now triggers.");
                else if (AlwaysTriggered.Contains(card))
                    Assert.That(family(card, "miss"), Is.Empty, card + " triggers on every submission; a miss case would contradict the rules.");
                // p1.1.5 (T-015): the old miss of a card that now always triggers triggers now; a card whose old miss now
                // triggers has its natural miss among the p1.1.5 cases.
                else if (V113Golden.NowAlwaysP115.Contains(card))
                    Assert.That(family(card, "miss").All(c => V113Golden.AllInstances(c, card, 1, true, false, results[c.id])), Is.True, card + ": p1.1.5 makes it trigger on every submission.");
                else if (V113Golden.MissFromP115.Contains(card))
                    Assert.That(V113Golden.TaggedP115(card, "miss").Any(c => V113Golden.AllInstances(c, card, 1, false, false, ScoreCalculator.Evaluate(V113Golden.Snapshot(c, config), config))), Is.True, card + " needs a natural p1.1.5 miss with nothing disabled.");
                else
                    Assert.That(family(card, "miss").Any(c => V113Golden.AllInstances(c, card, 1, false, false, results[c.id])), Is.True, card + " needs a natural miss with nothing disabled.");
            }
        }

        // The p1.1.2 new cases (carried, their tags in derivedFrom.v112Tags) tag themselves "<effect>:effect|none|stack|mimic"
        // (the modifier changes the result, is in force without changing it, two sources of the same kind, a mimic
        // involved). For a modifier with that one effect the game must agree: lifting the modifier (modifierId "", as the
        // talisman does) changes an "effect" score and leaves a "none" score alone.
        [Test]
        public void GoldenV113_EveryP112ScoringEffectHasEffectNoneStackAndMimicCasesAndTheGameAgrees()
        {
            var v112New = V113Golden.Cases.Where(c => c.v112Source == "new").ToArray(); int lifted = 0;
            foreach (string effect in NewScoringEffects)
                foreach (string kind in new[] { "effect", "none", "stack", "mimic" })
                {
                    var tagged = v112New.Where(c => c.v112Tags.Contains(effect + ":" + kind)).ToArray();
                    Assert.That(tagged, Is.Not.Empty, effect + ":" + kind);
                    if (kind != "effect" && kind != "none") continue;
                    foreach (var example in tagged)
                    {
                        string modifier = V113Golden.Str(example.input, "modifierId"); if (modifier.Length == 0) continue;
                        var definition = config.bossModifiers.Single(m => m.id == modifier);
                        if (definition.effects.Length != 1) continue; // lifting the modifier would lift another effect as well
                        Assert.That(definition.effects[0], Is.EqualTo(effect), example.id);
                        var snapshot = V113Golden.Snapshot(example, config); snapshot.modifierId = "";
                        string without = ScoreCalculator.Evaluate(snapshot, config).score, with = V113Golden.Str(example.expected, "score");
                        if (kind == "effect") Assert.That(without, Is.Not.EqualTo(with), example.id + " " + effect + " should change the score");
                        else Assert.That(without, Is.EqualTo(with), example.id + " " + effect + " should leave the score");
                        lifted++;
                    }
                }
            Assert.That(lifted, Is.GreaterThanOrEqualTo(NewScoringEffects.Length), "every new effect is checked by lifting its modifier at least once");
        }

        [Test]
        public void GoldenV113_HandCheckedCasesAndEveryBossModifierArePresent()
        {
            var cases = V113Golden.Cases;
            // p1.1.6 (W4_NOTES 2; TEST_CHANGES M1A): the hand checks of the file are those of its own new cases (69 of the
            // D cases as delivered); a carried input is rescored and carries none (as the p1.1.5 file did with its carried inputs).
            Assert.That(V113Golden.NewCasesV116.Count(c => c.handChecked && c.handChecks != null), Is.GreaterThanOrEqualTo(69), "Hand-checked cases.");
            Assert.That(V113Golden.AllCases.Where(c => c.handChecked || c.handChecks != null).All(c => c.handChecked && c.handChecks != null && !c.IsFromV115), Is.True, "only the new cases carry hand checks");
            var modifiers = new HashSet<string>(cases.Select(c => V113Golden.Str(c.input, "modifierId")), StringComparer.Ordinal);
            foreach (var modifier in config.bossModifiers) Assert.That(modifiers.Contains(modifier.id), Is.True, modifier.id + " never appears in a golden case");
        }

        [Test]
        public void GoldenV113_ReaderKeepsNullEmptyAndNestedValuesApart()
        {
            var root = V113Golden.Obj(V112Json.Parse("{\"a\":null,\"b\":\"\",\"c\":{\"k\":null},\"d\":[1,-2,true,false,\"x\\u0041\\n\"],\"e\":{}}"));
            Assert.That(root["a"], Is.Null); Assert.That(root["b"], Is.EqualTo(""));
            Assert.That(V113Golden.Obj(root["c"]).ContainsKey("k"), Is.True); Assert.That(V113Golden.Obj(root["c"])["k"], Is.Null);
            CollectionAssert.AreEqual(new object[] { 1L, -2L, true, false, "xA\n" }, V113Golden.List(root["d"]));
            Assert.That(V113Golden.Obj(root["e"]), Is.Empty);
            Assert.Throws<FormatException>(() => V112Json.Parse("{\"a\":1.5}"));
            Assert.Throws<FormatException>(() => V112Json.Parse("{\"a\":1,\"a\":2}"));
            Assert.Throws<FormatException>(() => V112Json.Parse("[1,]"));
            Assert.Throws<FormatException>(() => V112Json.Parse("{} x"));
        }

        // The comparison itself must notice a wrong value, a missing field and a field it does not know.
        [Test]
        public void GoldenV113_ComparisonNoticesAWrongAMissingAndAnUnknownField()
        {
            var example = V113Golden.Cases.First(c => !c.IsCarried);
            var actual = ScoreCalculator.Evaluate(V113Golden.Snapshot(example, config), config);
            var plan = V113Golden.Obj(example.expected["afterScorePlan"]);
            int baseline = V113Golden.Differences(example.expected, plan, actual, config, true).Count;
            var wrong = new Dictionary<string, object>(example.expected, StringComparer.Ordinal); wrong["score"] = V113Golden.Str(example.expected, "score") + "0";
            Assert.That(V113Golden.Differences(wrong, plan, actual, config, true).Count, Is.EqualTo(baseline + 1));
            var missing = new Dictionary<string, object>(example.expected, StringComparer.Ordinal); missing.Remove("redMult100");
            Assert.That(V113Golden.Differences(missing, plan, actual, config, true).Any(d => d.StartsWith("redMult100: missing", StringComparison.Ordinal)), Is.True);
            var unknown = new Dictionary<string, object>(example.expected, StringComparer.Ordinal); unknown["newField"] = 1L;
            Assert.That(V113Golden.Differences(unknown, plan, actual, config, true).Any(d => d.StartsWith("newField:", StringComparison.Ordinal)), Is.True);
            var wrongPlan = new Dictionary<string, object>(plan, StringComparer.Ordinal); wrongPlan["goldSpent"] = V113Golden.Num(plan, "goldSpent") + 1;
            Assert.That(V113Golden.Differences(example.expected, wrongPlan, actual, config, true).Count, Is.EqualTo(baseline + 1));
        }

        // No field may be compared vacuously: changing any single expected value must produce exactly one more
        // difference. Checked on a few cases of different shapes (plain, with face changes, with a red group).
        [Test]
        public void GoldenV113_ChangingAnySingleExpectedFieldIsNoticed()
        {
            var samples = new[]
            {
                V113Golden.Cases.First(c => !c.IsCarried),
                V113Golden.Cases.First(c => V113Golden.List(V113Golden.Obj(c.expected["afterScorePlan"])["faceChanges"]).Count > 0),
                V113Golden.Cases.First(c => V113Golden.List(c.expected["redMemberIndices"]).Count > 1 && V113Golden.List(c.expected["additiveEntries"]).Count > 1),
                V113Golden.Cases.First(c => V113Golden.List(c.expected["multiplierFactors"]).Count > 0 && V113Golden.List(c.expected["controllerBaseAdds"]).Count > 0)
            };
            foreach (var example in samples)
            {
                var actual = ScoreCalculator.Evaluate(V113Golden.Snapshot(example, config), config);
                var plan = V113Golden.Obj(example.expected["afterScorePlan"]);
                Assert.That(V113Golden.Differences(example.expected, plan, actual, config, true), Is.Empty, example.id);
                int checkedFields = 0;
                foreach (string name in example.expected.Keys.Where(k => k != "afterScorePlan").ToArray())
                {
                    var changed = new Dictionary<string, object>(example.expected, StringComparer.Ordinal); changed[name] = Perturb(example.expected[name]);
                    Assert.That(V113Golden.Differences(changed, plan, actual, config, true).Count, Is.EqualTo(1), example.id + " " + name); checkedFields++;
                }
                foreach (string name in plan.Keys.ToArray())
                {
                    var changed = new Dictionary<string, object>(plan, StringComparer.Ordinal); changed[name] = Perturb(plan[name]);
                    Assert.That(V113Golden.Differences(example.expected, changed, actual, config, true).Count, Is.EqualTo(1), example.id + " afterScorePlan." + name); checkedFields++;
                }
                Assert.That(checkedFields, Is.EqualTo(V113Golden.ExpectedFieldNames.Length - 1 + V113Golden.ExpectedPlanFieldNames.Length));
            }
        }
        private static object Perturb(object value)
        {
            if (value == null) return "#";
            if (value is string text) return text + "#";
            if (value is long number) return number + 1;
            if (value is bool flag) return !flag;
            // An object (the readings of a merge) gains a stray entry.
            if (value is Dictionary<string, object> map) return new Dictionary<string, object>(map, StringComparer.Ordinal) { ["#"] = "#" };
            // A list gains one element: a copy of its first one, or a stray marker when it is empty.
            var list = new List<object>((List<object>)value); list.Add(list.Count > 0 ? list[0] : "#"); return list;
        }

        // ---- the pure rule functions (RULES_DELTA v112 2, 4.2, 4.4, 4.6) ---------------------------------------

        public static IEnumerable FunctionVectors()
        {
            foreach (string kind in V113Golden.FunctionKinds)
                foreach (var vector in V113Golden.Functions[kind]) yield return new TestCaseData(kind, vector.id).SetName("GOLD113-FN-" + vector.id); // M1B-1: SP-16 and SP-17 (a sale in the shop of the merge) are compared too
        }

        [TestCaseSource(nameof(FunctionVectors))]
        public void GoldenV113_RuleFunctionMatchesTheIndependentReference(string kind, string id)
        {
            var vector = V113Golden.Vector(kind, id);
            var differences = V113Golden.FunctionDifferences(vector, config);
            Assert.That(differences, Is.Empty, kind + " " + id + " " + vector.description + "\n  " + string.Join("\n  ", differences));
        }

        [Test]
        public void GoldenV113_RuleFunctionVectorsHaveUniqueIdsAndTheDocumentedFields()
        {
            var prefixes = new Dictionary<string, string> { ["windowCandidates"] = "WC-", ["handDisableCandidates"] = "HD-", ["stageScoreAfter"] = "SS-", ["rollToll"] = "RT-",
                ["handCapacity"] = "HC-", ["handUpgradeLegal"] = "HU-", ["altarGrowth"] = "AG-", ["specialDiePipRanks"] = "PR-", ["requiredStraightLength"] = "SL-",
                ["sellPrice"] = "SP-", ["biasShift"] = "BS-", ["mergeResult"] = "MG-",
                ["freeUnlocksPerHand"] = "FU-", ["grantCount"] = "GC-", ["mercenaryDice"] = "MD-", ["giftOffer"] = "GO-", // M1B-2
                ["endlessTargets"] = "ET-" }; // M3
            // p1.1.6: the new kinds as delivered (21, 9 and 12 vectors); the older floors stay (the file has more of each).
            var floors = new Dictionary<string, int> { ["windowCandidates"] = 20, ["handDisableCandidates"] = 9, ["stageScoreAfter"] = 20, ["rollToll"] = 12,
                ["handCapacity"] = 38, ["handUpgradeLegal"] = 46, ["altarGrowth"] = 17, ["specialDiePipRanks"] = 8, ["requiredStraightLength"] = 6,
                ["sellPrice"] = 21, ["biasShift"] = 9, ["mergeResult"] = 12,
                ["freeUnlocksPerHand"] = 7, ["grantCount"] = 45, ["mercenaryDice"] = 6, ["giftOffer"] = 7, // M1B-2: as delivered
                ["endlessTargets"] = 100 }; // M3: five tiers x the first 20 groups (E03)
            foreach (string kind in V113Golden.FunctionKinds)
            {
                var vectors = V113Golden.Functions[kind];
                Assert.That(vectors.Length, Is.GreaterThanOrEqualTo(floors[kind]), kind);
                Assert.That(vectors.Select(v => v.id).Distinct().Count(), Is.EqualTo(vectors.Length), kind + " ids");
                Assert.That(vectors.All(v => v.id.StartsWith(prefixes[kind], StringComparison.Ordinal)), Is.True, kind + " id prefix");
                foreach (var vector in vectors)
                {
                    CollectionAssert.AreEquivalent(V113Golden.FunctionCompared[kind].Concat(V113Golden.FunctionNotCompared[kind]), vector.expected.Keys, vector.id + " expected fields");
                    CollectionAssert.AreEquivalent(V113Golden.FunctionInputs[kind], vector.input.Keys.Where(k => !V113Golden.OptionalInputs(kind).Contains(k)), vector.id + " input fields");
                    // The stage scores are exact decimal strings (canonical: ASCII digits, no sign, no leading zero), never
                    // JSON numbers, so the canonical-text comparison cannot hide a number read in their place.
                    if (kind == "stageScoreAfter")
                        foreach (var value in new[] { vector.input["before"], vector.input["hand"], vector.expected["score"] })
                            Assert.That(value is string text && text.Length > 0 && text.All(ch => ch >= '0' && ch <= '9') && (text == "0" || text[0] != '0'), Is.True,
                                vector.id + " score " + V113Golden.S(value) + " is not a canonical decimal string");
                }
            }
            // At least one stage-score vector goes beyond 64 bits (RULES_DELTA v112 9: 大数).
            Assert.That(V113Golden.Functions["stageScoreAfter"].Any(v => V113Golden.Str(v.expected, "score").Length > 19), Is.True, "a stage score beyond 64 bits");
        }

        // The function comparison must notice a changed value in every compared field.
        [Test]
        public void GoldenV113_RuleFunctionComparisonNoticesAChangedValueInEveryComparedField()
        {
            int checkedFields = 0;
            foreach (string kind in V113Golden.FunctionKinds)
            {
                // A vector where every compared field has a value (for handDisableCandidates, a hand that draws a card).
                var vector = V113Golden.Functions[kind].First(v => V113Golden.FunctionCompared[kind].All(k => v.expected[k] != null) && !(kind == "handDisableCandidates" && V113Golden.List(v.expected["handDisabledIds"]).Count == 0));
                Assert.That(V113Golden.FunctionDifferences(vector, config), Is.Empty, vector.id);
                foreach (string name in V113Golden.FunctionCompared[kind])
                {
                    var changed = new Dictionary<string, object>(vector.expected, StringComparer.Ordinal); changed[name] = Perturb(vector.expected[name]);
                    Assert.That(V113Golden.FunctionDifferences(vector, config, changed).Count, Is.EqualTo(1), vector.id + " " + name); checkedFields++;
                }
                var unknown = new Dictionary<string, object>(vector.expected, StringComparer.Ordinal); unknown["newField"] = 1L;
                Assert.That(V113Golden.FunctionDifferences(vector, config, unknown).Any(d => d.StartsWith("newField:", StringComparison.Ordinal)), Is.True, vector.id);
            }
            Assert.That(checkedFields, Is.EqualTo(V113Golden.FunctionCompared.Values.Sum(v => v.Length)));
        }
    }
}
