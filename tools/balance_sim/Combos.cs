// Batch "combos" mode (V1.1.5 W5B, ported from the trial copy artifacts/cache/v115/sim115r4/src/Combos.cs): many card
// combinations per archetype scored in one run, with the game's real rules only (no candidate switches of any kind).
//
//   BalanceSim.dll combos --spec <spec.json> --hands N --threads T --out <rows.jsonl> --log <log>
//                         [--config <cfg>] [--difficulty D1..D5] [--seed 99] [--seed-per-row] [--only id[,id/phase...]]
//                         [--max-rows 20000] [--dry-run] [--no-selfcheck]
//
// Every row is one hand-built build, measured exactly like a `scen` row (Program.Measure): the planner plays N hands
// with the fast scorer, hands cycle through the stage's submission positions, stage total = E[hand] x submissions.
// The default seed is 99 for EVERY row, the scenario convention: all builds see the same physical dice (common random
// numbers), a row never depends on which thread ran it or on the other rows, and a row whose build equals a scenario
// row reproduces that row exactly. --seed-per-row mixes a stable hash of the row's identity into the seed instead.
// --difficulty (Program's switch, default D1) only decides which tier's targets the row's `targets`,
// `reachesStageTarget` and C156's default target read; scoring itself does not depend on it.
//
// Hook (Program.cs, the only edit there):   case "combos": return Combos.Run(args, cfg, P, Par, ConfigSha, Difficulty);
// This file only calls Program.Fresh / Program.Ctl / Program.Measure / Program.MidGrowth, Build.From, Planner, Rng,
// Params, StageCtx and the rules core; it changes nothing in Fast.cs or Runner.cs.
//
// Not ported from the trial copy (see docs/specs/v115/W5B_NOTES.md): the candidate switches (CAND, CAND_OVR, params
// files) and the meta keys that named them, the `chain` counters (ChainLog; trial output only), and the two escape
// hatches that wrote public Build fields directly (`buildFields`, and unknown hand levels passed through as Build
// fields): every rule number comes from the configuration, and every scatter level is part of the run state.
//
// Spec (JSON; // comments and trailing commas are allowed; keys starting with "_" are ignored):
//   { "defaults": { <entry fields> },            // optional, shallow-merged under every entry
//     "entries":  [ { <entry fields> }, ... ] }
// Entry fields (all optional except id):
//   id, phase            strings; (id, phase) names the group of rows in the report
//   phases               [ { "phase": "early", <entry fields> }, ... ]: one entry per element, shallow-merged over this entry
//   mode                 "combos" (default) | "addOne"
//   dice                 number = count, or { "count": n, "temporary": t, "all": <die>, "each": [<die>, ...] }
//                          count: permanent dice (standard dice are added / removed at the end to reach it; default = the opener's)
//                          temporary: extra standard stage-temporary dice appended after the permanent ones
//                          all: applied to every die; each[i]: applied to die i in creation order, after "all"
//                        <die> = "standard" | { "pip": p | "pips": [6 pips in face-id order],
//                                               "colors": "byPip" | "keep" | "red" | "blue" | [6 colours],
//                                               "gold": bool | [6 bools], "goldWeight": bool, "weights": [6 ints],
//                                               "textures": "none|smooth|rough" | [6], "glass": bool,
//                                               "faces": [6 x { "pip", "color", "gold", "weight", "texture" }] }
//                          colors default: "byPip" when pip / pips is given (each face takes the colour that pip has on the
//                          standard die: 1 and 4 red, the others blue; this is the scenarios' setDie / allDice), otherwise "keep".
//                          "keep" with "pip" is the scenarios' six(): pips change, face colours stay (2 red faces per die).
//                          goldWeight: a face that turns gold also gains gildedFaceWeightDelta weight (real gilding does).
//   capacity             submit capacity BEFORE cards (default: the configuration's). Held C09 / C21 / C22 change it, as in the
//                        scenarios; capacityFinal forces the final value whatever is held.
//   submissions          submissions per stage BEFORE cards (default: the configuration's; C101 removes one); submissionsFinal forces it.
//   rolls                forces the rolls per hand.
//   gold, items          wallet gold; number of inventory items.            controllerSlots: ordinary slots (C151 reads the empty ones)
//   handLevels           number (every hand, scatter included, capped at its max level) or { "*": 12, "pair": 3, "scatter": 5 }.
//                        A hand id the configuration does not have is a spec error.
//   colorLevels          number (both) or { "all_blue": 12, "all_red": 0 } ("blue" / "red" are accepted)
//   fixedCards           cards always held: "C11" or { "id": "C11", "g": 20 | "growth": 2000, "growthCatchup": 0, "enchant": "none",
//                        "color": "red" (C45), "starPip": 3 (C137), "stages": 2 (alias of growth: C141 counts stages there),
//                        "alive": true, "state": { <any public field of ControllerDynamicState> } }
//                        g is in natural units and is stored as growth = round(g x 100) (the scenarios' cg); growth is the stored unit.
//   pool, choose         card ids (or card objects) to enumerate; choose = k or [k1, k2, ...]: every k-subset of the pool is
//                        added to the fixed cards (rows ordered by k, then lexicographically in pool order)
//   poolState            { "C11": { "g": 20 }, ... } state of pool / candidate cards (same fields as a card object)
//   poolFirst            true: chosen cards are placed before the fixed cards (default: after). Order matters to mimics only.
//   maxCards             combinations with more cards than this in total are skipped (counted in the log)
//   exclusive            [ ["C14", "C144"], ... ]: combinations holding two cards of one group are skipped
//   candidates, exclude  addOne: the cards to add one at a time ("all" = every card of the configuration not held and not in exclude)
//   growthDefaults       "mid": pool / candidate growth cards without a stated growth take Program.MidGrowth (the `cards` table's assumption)
//   targets              stage ids ("STAGE_08", "STAGE_08:risk") or numbers: the row reports stage total / each target
//                        (stage ids read the --difficulty tier's targets)
//   boss                 true: valued as a boss stage (C130).      c156Target: stage id or number C156 compares with (default: stage 1's, as in scen)
//   previousPrimary      hand id of the previous submission (C43 and similar cards)
//   allowDuplicates      true: a pool / candidate card may also be among the fixed cards
// Output: line 1 = { "type": "meta", ... }; then one { "type": "row", ... } per build, in enumeration order. The file does not
// contain the thread count or any timing, so runs with different --threads are byte-identical. The row fields are the trial
// copy's (without its `chain` key), so rows can be compared one to one with its results.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DiceCraft.Core;

public static class Combos
{
    static GameConfig cfg; static Params P; static string difficulty;
    static readonly HashSet<string> warned = new HashSet<string>(StringComparer.Ordinal);
    static void Warn(string msg) { lock (warned) if (warned.Add(msg)) Console.WriteLine("WARNING: " + msg); }
    sealed class SpecException : Exception { public SpecException(string m) : base(m) { } }

    sealed class CardSpec
    {
        public string id, enchant = "none", color; public long growth, growthCatchup; public int starPip; public bool alive = true, growthStated;
        public List<KeyValuePair<string, JsonElement>> state = new List<KeyValuePair<string, JsonElement>>();
    }
    sealed class Entry
    {
        public string id, phase, mode; public Dictionary<string, JsonElement> f;
        public List<CardSpec> fixedCards = new List<CardSpec>(), pool = new List<CardSpec>();
        public int[] choose = { 0 }; public int maxCards = int.MaxValue; public bool poolFirst;
        public List<string[]> exclusive = new List<string[]>();
        public List<(string label, double value)> targets = new List<(string, double)>();
        public int? handAll; public List<(string id, int level)> handLv = new List<(string, int)>(); public List<(string id, int level)> colorLv = new List<(string, int)>();
        public int rows, skippedMax, skippedExclusive; public long rowTicks; public string selfcheck = "not run";
        public string Label => id + (string.IsNullOrEmpty(phase) ? "" : "/" + phase);
    }
    sealed class Job { public Entry e; public CardSpec[] chosen; public string role; public bool check; }
    sealed class Res { public double mean, median, p10, p90, dice, pool, stage; public int subs, capacity, nDice, rolls, noHand; public int[] prim; }

    static string Arg(string[] a, string name, string def) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : def; }
    static readonly string[] Known = { "id", "phase", "phases", "mode", "dice", "capacity", "capacityFinal", "submissions", "submissionsFinal", "rolls", "gold", "items", "controllerSlots",
        "handLevels", "colorLevels", "fixedCards", "pool", "choose", "poolState", "poolFirst", "maxCards", "exclusive", "candidates", "candidateState", "exclude", "growthDefaults", "targets",
        "boss", "c156Target", "previousPrimary", "allowDuplicates", "note" };

    public static int Run(string[] args, GameConfig config, Params prm, ParallelOptions par, string configSha, string difficultyId)
    {
        cfg = config; P = prm; difficulty = difficultyId;
        string specPath = Arg(args, "--spec", null), outPath = Arg(args, "--out", null), only = Arg(args, "--only", null);
        if (specPath == null) { Console.WriteLine("combos: --spec <spec.json> is required"); return 2; }
        int hands = int.Parse(Arg(args, "--hands", "1000"), CultureInfo.InvariantCulture), maxRows = int.Parse(Arg(args, "--max-rows", "20000"), CultureInfo.InvariantCulture);
        ulong seed = ulong.Parse(Arg(args, "--seed", "99"), CultureInfo.InvariantCulture);
        bool seedPerRow = args.Contains("--seed-per-row"), dry = args.Contains("--dry-run"), selfcheck = !args.Contains("--no-selfcheck");
        if (hands < 10) { Console.WriteLine("combos: --hands must be at least 10"); return 2; }
        byte[] specBytes = File.ReadAllBytes(specPath);
        string specSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(specBytes)).ToLowerInvariant();
        List<Entry> entries; var jobs = new List<Job>();
        try
        {
            entries = Parse(Encoding.UTF8.GetString(specBytes).TrimStart('﻿'));
            if (only != null)
            {
                var keep = only.Split(',', StringSplitOptions.RemoveEmptyEntries);
                entries = entries.Where(e => keep.Contains(e.id) || keep.Contains(e.Label)).ToList();
            }
            foreach (var e in entries) Enumerate(e, jobs);
        }
        catch (SpecException x) { Console.WriteLine("combos: spec error: " + x.Message); return 2; }
        Console.WriteLine($"combos: spec={specPath} sha256={specSha} hands={hands} seed={seed}{(seedPerRow ? " (per-row)" : " (same for every row)")} difficulty={difficulty} entries={entries.Count} rows={jobs.Count}");
        foreach (var e in entries)
            Console.WriteLine($"  {e.Label,-28} mode={e.mode,-6} fixed={e.fixedCards.Count} pool={e.pool.Count} choose=[{string.Join(",", e.choose)}] rows={e.rows}"
                + (e.skippedMax > 0 ? $" skipped(maxCards)={e.skippedMax}" : "") + (e.skippedExclusive > 0 ? $" skipped(exclusive)={e.skippedExclusive}" : ""));
        if (jobs.Count > maxRows) { Console.WriteLine($"combos: {jobs.Count} rows exceed --max-rows {maxRows}; nothing was run"); return 2; }
        if (dry) return 0;
        // Fail fast: the first build of every entry must construct before the long run starts.
        try { foreach (var e in entries) { var j = jobs.FirstOrDefault(x => x.e == e); if (j == null) continue; var st = BuildState(e, j.chosen, out var ctx); Build.From(st, P, false, ctx: ctx); } }
        catch (Exception x) { Console.WriteLine("combos: a build cannot be constructed: " + x.Message); return 2; }
        if (selfcheck) foreach (var e in entries) { var j = jobs.FirstOrDefault(x => x.e == e); if (j != null) j.check = true; }

        var names = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var j in jobs) foreach (var c in j.e.fixedCards.Concat(j.chosen)) names[c.id] = cfg.Controller(c.id).displayName;
        StreamWriter w = outPath != null ? new StreamWriter(outPath, false, new UTF8Encoding(false)) { NewLine = "\n" } : null;
        w?.WriteLine(Json(o =>
        {
            o.WriteString("type", "meta"); o.WriteString("mode", "combos"); o.WriteString("config", Arg(args, "--config", "DicePrototype/Assets/Game/Data/P0Config.json")); o.WriteString("configSha256", configSha);
            o.WriteString("configVersion", cfg.configVersion); o.WriteString("difficulty", difficulty);
            o.WriteNumber("hands", hands); o.WriteNumber("seed", seed); o.WriteBoolean("seedPerRow", seedPerRow); o.WriteString("spec", specPath); o.WriteString("specSha256", specSha); o.WriteNumber("rows", jobs.Count);
            o.WriteStartArray("entries");
            foreach (var e in entries)
            {
                o.WriteStartObject(); o.WriteString("entry", e.id); o.WriteString("phase", e.phase); o.WriteString("mode", e.mode); o.WriteNumber("rows", e.rows);
                o.WriteStartArray("fixed"); foreach (var c in e.fixedCards) o.WriteStringValue(c.id); o.WriteEndArray();
                o.WriteStartArray("pool"); foreach (var c in e.pool) o.WriteStringValue(c.id); o.WriteEndArray();
                o.WriteStartArray("targets"); foreach (var t in e.targets) { o.WriteStartObject(); o.WriteString("label", t.label); Num(o, "value", t.value); o.WriteEndObject(); } o.WriteEndArray();
                o.WriteEndObject();
            }
            o.WriteEndArray();
            o.WriteStartObject("cardNames"); foreach (var kv in names) o.WriteString(kv.Key, kv.Value); o.WriteEndObject();
            o.WriteStartObject("handNames"); foreach (var h in cfg.handDefinitions) o.WriteString(h.id, h.displayName); o.WriteEndObject();
        }));

        var lines = new string[jobs.Count]; int next = 0, done = 0, failed = 0; object gate = new object(); var sw = Stopwatch.StartNew();
        Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(Enumerable.Range(0, jobs.Count), System.Collections.Concurrent.EnumerablePartitionerOptions.NoBuffering), par, i =>
        {
            var j = jobs[i]; var e = j.e; long t0 = Stopwatch.GetTimestamp(); string line;
            ulong rowSeed = seedPerRow ? seed ^ Fnv(e.id + "|" + e.phase + "|" + j.role + "|" + string.Join("+", j.chosen.Select(c => c.id))) : seed;
            try
            {
                var st = BuildState(e, j.chosen, out var ctx);
                var r = Simulate(st, ctx, hands, rowSeed);
                Interlocked.Add(ref e.rowTicks, Stopwatch.GetTimestamp() - t0);   // the row itself, without the self-check
                if (j.check) e.selfcheck = SelfCheck(e, j, r, hands, rowSeed);
                line = RowJson(i, j, r, hands, rowSeed, st);
            }
            catch (Exception x)
            {
                Interlocked.Increment(ref failed);
                line = Json(o => { o.WriteString("type", "row"); o.WriteNumber("row", i); o.WriteString("entry", e.id); o.WriteString("phase", e.phase); o.WriteString("role", j.role); o.WriteStartArray("chosen"); foreach (var c in j.chosen) o.WriteStringValue(c.id); o.WriteEndArray(); o.WriteString("error", x.GetType().Name + ": " + x.Message); });
                Console.WriteLine($"row {i} ({e.Label} {string.Join("+", j.chosen.Select(c => c.id))}) FAILED: {x.GetType().Name}: {x.Message}");
            }
            lock (gate)
            {
                lines[i] = line;
                // Rows reach the file in enumeration order whatever order they finish in.
                while (next < lines.Length && lines[next] != null) { w?.WriteLine(lines[next]); lines[next] = ""; next++; }
                done++;
                if (done % 50 == 0 || done == jobs.Count) { w?.Flush(); double el = sw.Elapsed.TotalSeconds; Console.WriteLine($"progress {done}/{jobs.Count} rows, {el:F1}s elapsed, about {el / done * (jobs.Count - done):F0}s left"); }
            }
        });
        w?.Dispose();
        double total = sw.Elapsed.TotalSeconds;
        Console.WriteLine("\nper entry: rows, mean seconds per row (wall time of one row on its thread, without the self-check), self-check of the entry's first row against Program.Measure");
        foreach (var e in entries) Console.WriteLine($"  {e.Label,-28} rows={e.rows,5}  sec/row={(e.rows > 0 ? e.rowTicks / (double)Stopwatch.Frequency / e.rows : 0):F3}  selfcheck={e.selfcheck}");
        Console.WriteLine($"combos: {jobs.Count} rows, {hands} hands each, threads={par.MaxDegreeOfParallelism}, total {total:F1}s, {(jobs.Count > 0 ? total / jobs.Count : 0):F3}s per row overall, failed rows={failed}" + (outPath != null ? ", written " + outPath : ""));
        bool mismatch = entries.Any(e => e.selfcheck.StartsWith("MISMATCH", StringComparison.Ordinal));
        if (mismatch) Console.WriteLine("combos: SELF-CHECK MISMATCH: this file's hand loop no longer equals Program.Measure; update Combos.Simulate.");
        return mismatch ? 3 : failed > 0 ? 1 : 0;
    }

    // ------------------------------------------------------------------ spec
    static List<Entry> Parse(string text)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(text, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
        catch (JsonException x) { throw new SpecException("not valid JSON: " + x.Message); }
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("entries", out var list) || list.ValueKind != JsonValueKind.Array) throw new SpecException("the spec needs an \"entries\" array");
        var defaults = root.TryGetProperty("defaults", out var d) ? d : default;
        var known = Program.Fresh();
        var stateHands = new HashSet<string>(known.handLevels.Select(h => h.handId), StringComparer.Ordinal);
        var result = new List<Entry>(); int n = 0;
        foreach (var raw in list.EnumerateArray())
        {
            n++;
            if (raw.ValueKind != JsonValueKind.Object) throw new SpecException("entry " + n + " is not an object");
            var phases = raw.TryGetProperty("phases", out var ph) ? ph.EnumerateArray().ToArray() : new JsonElement[] { default };
            foreach (var phase in phases)
            {
                var f = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
                foreach (var layer in new[] { defaults, raw, phase })
                    if (layer.ValueKind == JsonValueKind.Object) foreach (var p in layer.EnumerateObject()) if (!p.Name.StartsWith("_", StringComparison.Ordinal) && p.Name != "phases") f[p.Name] = p.Value;
                var e = new Entry { f = f, id = Str(f, "id", null), phase = Str(f, "phase", ""), mode = Str(f, "mode", "combos") };
                if (string.IsNullOrEmpty(e.id)) throw new SpecException("entry " + n + " has no id");
                // The trial copy's escape hatch into Build fields is not ported: refuse it rather than ignore it silently.
                if (f.ContainsKey("buildFields")) throw new SpecException($"entry {e.Label}: buildFields (the trial copy's escape hatch) is not supported by the repository simulator");
                foreach (string key in f.Keys) if (!Known.Contains(key)) Warn($"entry {e.Label}: unknown field \"{key}\" is ignored");
                if (e.mode != "combos" && e.mode != "addOne") throw new SpecException($"entry {e.Label}: mode must be combos or addOne");
                if (result.Any(x => x.id == e.id && x.phase == e.phase)) throw new SpecException($"entry {e.Label} appears twice");
                ParseEntry(e, stateHands);
                result.Add(e);
            }
        }
        return result;
    }

    static string Str(Dictionary<string, JsonElement> f, string key, string def) => f.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : def;
    static int Int(Dictionary<string, JsonElement> f, string key, int def) => f.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : def;
    static bool Bool(Dictionary<string, JsonElement> f, string key) => f.TryGetValue(key, out var v) && v.ValueKind == JsonValueKind.True;
    static bool HasCard(string id) => cfg.controllers.Any(c => c.id == id);

    static void ParseEntry(Entry e, HashSet<string> stateHands)
    {
        var f = e.f; string L = "entry " + e.Label + ": ";
        bool addOne = e.mode == "addOne", mid = Str(f, "growthDefaults", "") == "mid";
        // Per-card state of pool / candidate cards.
        var poolState = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (string key in new[] { "poolState", "candidateState" })
            if (f.TryGetValue(key, out var ps)) { if (ps.ValueKind != JsonValueKind.Object) throw new SpecException(L + key + " must be an object"); foreach (var p in ps.EnumerateObject()) poolState[p.Name] = p.Value; }
        if (f.TryGetValue("fixedCards", out var fc))
        {
            if (fc.ValueKind != JsonValueKind.Array) throw new SpecException(L + "fixedCards must be an array");
            foreach (var c in fc.EnumerateArray()) { var card = Card(c, default, L); if (!HasCard(card.id)) throw new SpecException(L + "fixed card " + card.id + " is not in this configuration"); e.fixedCards.Add(card); }
        }
        var exclude = new HashSet<string>(StringComparer.Ordinal);
        if (f.TryGetValue("exclude", out var ex)) foreach (var x in ex.EnumerateArray()) exclude.Add(x.GetString());
        var poolItems = new List<JsonElement>(); bool allCards = false;
        string poolKey = addOne ? "candidates" : "pool";
        if (addOne && f.ContainsKey("pool") && !f.ContainsKey("candidates")) poolKey = "pool";
        if (f.TryGetValue(poolKey, out var pool))
        {
            if (pool.ValueKind == JsonValueKind.String && pool.GetString() == "all") allCards = true;
            else if (pool.ValueKind == JsonValueKind.Array) poolItems.AddRange(pool.EnumerateArray());
            else throw new SpecException(L + poolKey + " must be an array of cards" + (addOne ? " or \"all\"" : ""));
        }
        bool dup = Bool(f, "allowDuplicates");
        IEnumerable<CardSpec> candidates = allCards
            ? cfg.controllers.Select(c => c.id).Where(id => !exclude.Contains(id)).Select(id => Card(default, poolState.TryGetValue(id, out var s) ? s : default, L, id))
            : poolItems.Select(item => { var bare = Card(item, default, L); return Card(item, poolState.TryGetValue(bare.id, out var s) ? s : default, L); });
        foreach (var card in candidates)
        {
            if (!HasCard(card.id)) { Warn(L + poolKey + " card " + card.id + " is not in this configuration and is dropped"); continue; }
            if (exclude.Contains(card.id)) continue;
            if (e.pool.Any(x => x.id == card.id)) { Warn(L + poolKey + " lists " + card.id + " twice; the second is dropped"); continue; }
            if (!dup && e.fixedCards.Any(x => x.id == card.id)) { if (!allCards) Warn(L + card.id + " is already a fixed card and is dropped from the " + poolKey + " (allowDuplicates: true keeps it)"); continue; }
            if (mid && !card.growthStated && Program.MidGrowth.TryGetValue(card.id, out var mg)) card.growth = mg.growth;
            e.pool.Add(card);
        }
        if (f.TryGetValue("choose", out var ch))
        {
            if (ch.ValueKind == JsonValueKind.Number) e.choose = new[] { ch.GetInt32() };
            else if (ch.ValueKind == JsonValueKind.Array) e.choose = ch.EnumerateArray().Select(x => x.GetInt32()).Distinct().ToArray();
            else throw new SpecException(L + "choose must be a number or an array of numbers");
        }
        else if (!addOne && e.pool.Count > 0) throw new SpecException(L + "a pool needs \"choose\"");
        if (e.choose.Any(k => k < 0 || k > e.pool.Count)) throw new SpecException(L + $"choose [{string.Join(",", e.choose)}] does not fit a pool of {e.pool.Count}");
        e.maxCards = Int(f, "maxCards", int.MaxValue); e.poolFirst = Bool(f, "poolFirst");
        if (f.TryGetValue("exclusive", out var xs)) foreach (var g in xs.EnumerateArray()) e.exclusive.Add(g.EnumerateArray().Select(x => x.GetString()).ToArray());
        if (f.TryGetValue("targets", out var ts))
            foreach (var t in ts.EnumerateArray())
            {
                if (t.ValueKind == JsonValueKind.Number) { e.targets.Add((t.GetRawText(), t.GetDouble())); continue; }
                double? v = Target(t.GetString());
                if (v == null) Warn(L + "target " + t.GetString() + " is not a stage of this configuration (or has no such target) and is ignored"); else e.targets.Add((t.GetString(), v.Value));
            }
        // Levels. p1.1.5: scatter is a hand of the run state like the others; a hand the configuration does not have is an error.
        if (f.TryGetValue("handLevels", out var hl))
        {
            if (hl.ValueKind == JsonValueKind.Number) e.handAll = hl.GetInt32();
            else if (hl.ValueKind == JsonValueKind.Object)
                foreach (var p in hl.EnumerateObject())
                {
                    if (p.Name == "*") { e.handAll = p.Value.GetInt32(); continue; }
                    if (!stateHands.Contains(p.Name)) throw new SpecException(L + $"hand level \"{p.Name}\": this configuration has no such hand");
                    e.handLv.Add((p.Name, p.Value.GetInt32()));
                }
            else throw new SpecException(L + "handLevels must be a number or an object");
        }
        if (f.TryGetValue("colorLevels", out var cl))
        {
            if (cl.ValueKind == JsonValueKind.Number) foreach (var c in cfg.colorDefinitions) e.colorLv.Add((c.id, Math.Min(cl.GetInt32(), c.maxLevel)));
            else if (cl.ValueKind == JsonValueKind.Object)
                foreach (var p in cl.EnumerateObject())
                {
                    if (p.Name == "*") { foreach (var c in cfg.colorDefinitions) e.colorLv.Add((c.id, Math.Min(p.Value.GetInt32(), c.maxLevel))); continue; }
                    string id = p.Name == "blue" ? "all_blue" : p.Name == "red" ? "all_red" : p.Name;
                    if (cfg.colorDefinitions.Any(c => c.id == id)) e.colorLv.Add((id, p.Value.GetInt32())); else Warn(L + $"colour level \"{p.Name}\" is ignored: no such colour");
                }
            else throw new SpecException(L + "colorLevels must be a number or an object");
        }
        if (f.TryGetValue("previousPrimary", out var pp) && !stateHands.Contains(pp.GetString())) throw new SpecException(L + "previousPrimary " + pp.GetString() + " is not a hand of this configuration");
    }

    /// <summary>"STAGE_08" = that stage's normal target at the run's difficulty, "STAGE_08:risk" its risk target (1.5x, pressure
    /// stages only); null when there is none. Numbers pass through.</summary>
    static double? Target(string s)
    {
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double direct)) return direct;
        string[] parts = s.Split(':'); int index = Array.FindIndex(cfg.stages, x => x.stageId == parts[0]);
        if (index < 0) return null;
        string text = parts.Length > 1 && parts[1] == "risk" ? cfg.StageRiskTarget(difficulty, index) : parts.Length > 1 ? null : cfg.StageNormalTarget(difficulty, index);
        return string.IsNullOrEmpty(text) ? (double?)null : double.Parse(text, CultureInfo.InvariantCulture);
    }

    /// <summary>A card from its spec item ("C11" or an object) with an optional state overlay (poolState) applied on top.</summary>
    static CardSpec Card(JsonElement item, JsonElement overlay, string L, string idIfNoItem = null)
    {
        var c = new CardSpec { id = idIfNoItem };
        if (item.ValueKind == JsonValueKind.String) c.id = item.GetString();
        else if (item.ValueKind == JsonValueKind.Object) Apply(c, item, L);
        else if (idIfNoItem == null) throw new SpecException(L + "a card is a string id or an object with an id");
        if (overlay.ValueKind == JsonValueKind.Object) Apply(c, overlay, L);
        if (string.IsNullOrEmpty(c.id)) throw new SpecException(L + "a card object needs an id");
        return c;
    }
    static void Apply(CardSpec c, JsonElement o, string L)
    {
        foreach (var p in o.EnumerateObject())
            switch (p.Name)
            {
                case "id": c.id = p.Value.GetString(); break;
                case "g": c.growth = (long)Math.Round(p.Value.GetDouble() * 100); c.growthStated = true; break;
                case "growth": case "stages": c.growth = p.Value.GetInt64(); c.growthStated = true; break;
                case "growthCatchup": c.growthCatchup = p.Value.GetInt64(); break;
                case "enchant": c.enchant = p.Value.GetString(); break;
                case "color": c.color = p.Value.GetString(); break;
                case "starPip": c.starPip = p.Value.GetInt32(); break;
                case "alive": c.alive = p.Value.GetBoolean(); break;
                case "state":
                    foreach (var s in p.Value.EnumerateObject())
                    {
                        if (typeof(ControllerDynamicState).GetField(s.Name, BindingFlags.Public | BindingFlags.Instance) == null) throw new SpecException(L + "card state has no field " + s.Name);
                        c.state.RemoveAll(x => x.Key == s.Name); c.state.Add(new KeyValuePair<string, JsonElement>(s.Name, s.Value));
                    }
                    break;
                default: if (!p.Name.StartsWith("_", StringComparison.Ordinal)) throw new SpecException(L + "unknown card field " + p.Name); break;
            }
    }

    static void Enumerate(Entry e, List<Job> jobs)
    {
        int before = jobs.Count;
        Func<CardSpec[], bool> clash = chosen => e.exclusive.Any(g => g.Count(id => e.fixedCards.Any(c => c.id == id) || chosen.Any(c => c.id == id)) >= 2);
        if (e.mode == "addOne")
        {
            jobs.Add(new Job { e = e, chosen = new CardSpec[0], role = "base" });
            foreach (var c in e.pool)
            {
                var one = new[] { c };
                if (e.fixedCards.Count + 1 > e.maxCards) { e.skippedMax++; continue; }
                if (clash(one)) { e.skippedExclusive++; continue; }
                jobs.Add(new Job { e = e, chosen = one, role = "add" });
            }
        }
        else
            foreach (int k in e.choose)
            {
                var idx = Enumerable.Range(0, k).ToArray(); int n = e.pool.Count;
                while (true)
                {
                    var chosen = idx.Select(i => e.pool[i]).ToArray();
                    if (e.fixedCards.Count + k > e.maxCards) e.skippedMax++;
                    else if (clash(chosen)) e.skippedExclusive++;
                    else jobs.Add(new Job { e = e, chosen = chosen, role = "combo" });
                    int p = k - 1; while (p >= 0 && idx[p] == n - k + p) p--;
                    if (p < 0) break;
                    idx[p]++; for (int q = p + 1; q < k; q++) idx[q] = idx[q - 1] + 1;
                }
            }
        e.rows = jobs.Count - before;
    }

    // ------------------------------------------------------------------ build
    static ControllerInstance MakeCard(CardSpec c, int serial)
    {
        var inst = Program.Ctl(c.id, serial, c.enchant ?? "none", c.color, c.growth);   // the scenarios' constructor
        inst.alive = c.alive; inst.state.growthCatchup = c.growthCatchup; inst.state.starPip = c.starPip;
        foreach (var kv in c.state)
        {
            var field = typeof(ControllerDynamicState).GetField(kv.Key, BindingFlags.Public | BindingFlags.Instance);
            field.SetValue(inst.state, field.FieldType == typeof(string) ? kv.Value.GetString() : field.FieldType == typeof(long) ? kv.Value.GetInt64() : field.FieldType == typeof(int) ? kv.Value.GetInt32() : field.FieldType == typeof(bool) ? (object)kv.Value.GetBoolean() : throw new SpecException("card state field " + kv.Key + " has an unsupported type"));
        }
        return inst;
    }

    static string ColorOfPip(int pip) => cfg.diceDefinition.faces.FirstOrDefault(x => x.pipValue == pip)?.colorId ?? "blue";
    static T[] Six<T>(JsonElement v, Func<JsonElement, T> read, string what)
    {
        if (v.ValueKind != JsonValueKind.Array) return Enumerable.Repeat(read(v), 6).ToArray();
        var a = v.EnumerateArray().Select(read).ToArray(); if (a.Length != 6) throw new SpecException(what + " needs 6 values (face-id order)");
        return a;
    }
    static void CheckColor(string c) { if (c != "red" && c != "blue") throw new SpecException("a face colour is red or blue, not " + c); }

    static void ApplyDie(DieInstance d, JsonElement spec)
    {
        if (spec.ValueKind == JsonValueKind.String) { if (spec.GetString() == "standard") return; throw new SpecException("unknown die \"" + spec.GetString() + "\""); }
        if (spec.ValueKind != JsonValueKind.Object) throw new SpecException("a die is \"standard\" or an object");
        foreach (var p in spec.EnumerateObject())
            if (!new[] { "pip", "pips", "colors", "gold", "goldWeight", "weights", "textures", "glass", "faces" }.Contains(p.Name) && !p.Name.StartsWith("_", StringComparison.Ordinal)) throw new SpecException("unknown die field " + p.Name);
        var faces = d.faces.OrderBy(x => x.faceId, StringComparer.Ordinal).ToArray();
        bool goldWeight = spec.TryGetProperty("goldWeight", out var gw) && gw.GetBoolean();
        Action<FaceState, bool> gild = (face, on) =>
        {
            if (on && !face.isGold && goldWeight) face.baseWeight = Math.Min(cfg.maxFaceWeight, face.baseWeight + cfg.gildedFaceWeightDelta);
            face.isGold = on;
        };
        if (spec.TryGetProperty("faces", out var fs))
        {
            if (fs.ValueKind != JsonValueKind.Array || fs.GetArrayLength() != 6) throw new SpecException("faces needs 6 face objects (face-id order)");
            int i = 0;
            foreach (var o in fs.EnumerateArray())
            {
                var face = faces[i++];
                if (o.TryGetProperty("pip", out var x)) face.permanentPip = x.GetInt32();
                if (o.TryGetProperty("color", out x)) { CheckColor(x.GetString()); face.baseColor = x.GetString(); }
                if (o.TryGetProperty("weight", out x)) face.baseWeight = x.GetInt32();
                if (o.TryGetProperty("texture", out x)) face.texture = x.GetString();
                if (o.TryGetProperty("gold", out x)) gild(face, x.GetBoolean());
            }
        }
        bool pipsGiven = false;
        if (spec.TryGetProperty("pips", out var pips) || spec.TryGetProperty("pip", out pips))
        {
            var a = Six(pips, x => x.GetInt32(), "pips"); pipsGiven = true;
            for (int i = 0; i < 6; i++) faces[i].permanentPip = a[i];
        }
        if (spec.TryGetProperty("colors", out var cs) || pipsGiven)
        {
            string mode = cs.ValueKind == JsonValueKind.String ? cs.GetString() : cs.ValueKind == JsonValueKind.Array ? "list" : "byPip";
            if (mode == "byPip") foreach (var face in faces) face.baseColor = ColorOfPip(face.permanentPip);
            else if (mode == "red" || mode == "blue") foreach (var face in faces) face.baseColor = mode;
            else if (mode == "list") { var a = Six(cs, x => x.GetString(), "colors"); for (int i = 0; i < 6; i++) { CheckColor(a[i]); faces[i].baseColor = a[i]; } }
            else if (mode != "keep") throw new SpecException("colors is byPip, keep, red, blue or 6 colours");
        }
        if (spec.TryGetProperty("weights", out var ws)) { var a = Six(ws, x => x.GetInt32(), "weights"); for (int i = 0; i < 6; i++) faces[i].baseWeight = a[i]; }
        if (spec.TryGetProperty("textures", out var tx)) { var a = Six(tx, x => x.GetString(), "textures"); for (int i = 0; i < 6; i++) faces[i].texture = a[i]; }
        if (spec.TryGetProperty("gold", out var g)) { var a = Six(g, x => x.GetBoolean(), "gold"); for (int i = 0; i < 6; i++) gild(faces[i], a[i]); }
        if (spec.TryGetProperty("glass", out var gl)) d.isGlass = gl.GetBoolean();
        foreach (var face in faces)
            if (face.permanentPip < cfg.minPipValue || face.permanentPip > cfg.maxPipValue || face.baseWeight < 1 || !(face.texture == "none" || face.texture == "smooth" || face.texture == "rough"))
                throw new SpecException($"invalid face on a die: pip {face.permanentPip}, weight {face.baseWeight}, texture {face.texture}");
    }

    /// <summary>The run state of one row, built the way a scenario row is: a fresh run (at --difficulty), the cards in order,
    /// then the edits. ctx stays null (exactly the scenario path) unless a budget, the boss flag or C156's target is overridden.</summary>
    static RunState BuildState(Entry e, CardSpec[] chosen, out StageCtx ctx)
    {
        var f = e.f; var st = Program.Fresh(); int serial = 1;
        foreach (var c in e.poolFirst ? chosen.Concat(e.fixedCards) : e.fixedCards.Concat(chosen)) st.controllers.Add(MakeCard(c, serial++));
        if (f.TryGetValue("dice", out var dice))
        {
            int count = dice.ValueKind == JsonValueKind.Number ? dice.GetInt32() : dice.TryGetProperty("count", out var n) ? n.GetInt32() : st.dice.Count;
            if (count < 1) throw new SpecException("entry " + e.Label + ": dice count must be at least 1");
            while (st.dice.Count > count) st.dice.RemoveAt(st.dice.Count - 1);
            while (st.dice.Count < count) st.dice.Add(DiceFactory.CreateStandard(cfg, st.nextDieSerial++));
            if (dice.ValueKind == JsonValueKind.Object)
            {
                if (dice.TryGetProperty("temporary", out var t)) for (int k = t.GetInt32(); k > 0; k--) st.dice.Add(DiceFactory.CreateStandard(cfg, st.nextDieSerial++, "stage_temporary", ""));
                var ordered = st.dice.OrderBy(d => d.createdSerial).ToArray();
                if (dice.TryGetProperty("all", out var all)) foreach (var d in ordered) ApplyDie(d, all);
                if (dice.TryGetProperty("each", out var each))
                {
                    int i = 0;
                    foreach (var one in each.EnumerateArray()) { if (i >= ordered.Length) throw new SpecException("entry " + e.Label + ": dice.each lists more dice than the build has"); ApplyDie(ordered[i++], one); }
                }
            }
        }
        if (e.handAll.HasValue) foreach (var h in st.handLevels) h.level = Math.Min(e.handAll.Value, cfg.handDefinitions.FirstOrDefault(x => x.id == h.handId)?.maxLevel ?? cfg.maxHandLevel);
        foreach (var (id, level) in e.handLv) st.handLevels.First(h => h.handId == id).level = level;
        foreach (var (id, level) in e.colorLv) st.colorLevels.First(h => h.handId == id).level = level;
        if (f.TryGetValue("gold", out var gold)) st.gold = gold.GetInt64();
        if (f.TryGetValue("items", out var items)) for (int k = 0; k < items.GetInt32(); k++) st.inventory.Add(new OwnedItem { instanceId = "ITEM_9" + (k + 1).ToString("D4", CultureInfo.InvariantCulture), contentId = "I06" });
        if (f.TryGetValue("controllerSlots", out var slots)) st.controllerSlots = slots.GetInt32();
        if (f.TryGetValue("previousPrimary", out var prev)) st.previousPrimaryHandId = prev.GetString();

        ctx = null;
        int capFinal = Int(f, "capacityFinal", 0), capBase = Int(f, "capacity", cfg.initialSubmitCapacity), subFinal = Int(f, "submissionsFinal", 0), subBase = Int(f, "submissions", cfg.submissionsPerStage), rolls = Int(f, "rolls", 0);
        bool boss = Bool(f, "boss"); double c156 = -1;
        if (f.TryGetValue("c156Target", out var ct)) c156 = (ct.ValueKind == JsonValueKind.Number ? ct.GetDouble() : Target(ct.GetString())) ?? throw new SpecException("entry " + e.Label + ": c156Target is not a stage or a number");
        if (capFinal > 0 || capBase != cfg.initialSubmitCapacity || subFinal > 0 || subBase != cfg.submissionsPerStage || rolls > 0 || boss || c156 > 0)
        {
            ctx = new StageCtx { boss = boss, target = c156, rolls = rolls > 0 ? rolls : -1 };
            if (capFinal > 0) ctx.capacity = capFinal;
            else if (capBase != cfg.initialSubmitCapacity)
            {
                // ControllerRules.Capacity with another base: base + the capacity deltas of the held sources, clamped the same way.
                int cap = capBase;
                foreach (var s in ControllerRules.ResolveSources(st.controllers.ToArray(), null, null, st.trait)) if (s.abilityId == "C09" || s.abilityId == "C21" || s.abilityId == "C22") cap += cfg.Controller(s.abilityId).parameters.capacityDelta;
                cap += Build.SetCapacityDelta(cfg, st);   // p1.2.0: the starting set's own slot
                ctx.capacity = Math.Max(1, Math.Min(cfg.maxSubmitCapacity, cap));
            }
            if (subFinal > 0) ctx.submissions = subFinal;
            else if (subBase != cfg.submissionsPerStage) ctx.submissions = Math.Max(1, ControllerRules.SubmissionBudget(st.controllers, cfg) - cfg.submissionsPerStage + subBase);
        }
        return st;
    }

    // ------------------------------------------------------------------ measurement
    /// <summary>Program.Measure's hand loop, statement for statement, plus the pool dice (alive and not submitted) of every
    /// submission and a primary-hand table that grows with the hand list. SelfCheck compares the two on one row per entry.
    /// A primary of -1 (scatter, or no valid submission) is counted in noHand, as the trial copy did.</summary>
    static Res Simulate(RunState st, StageCtx ctx, int hands, ulong seed)
    {
        var b = Build.From(st, P, false, ctx: ctx);
        var pl = new Planner(); pl.Set(b); pl.memoOneBuild = true; pl.rollRng = new Rng(seed); pl.rng = new Rng(seed ^ 0x77UL);
        var v = new double[hands]; var r = new Res { prim = new int[Math.Max(16, P.hId.Length + 1)] }; double dice = 0, pool = 0;
        var starRng = new Rng(seed ^ 0x51A7UL); int allDice = (1 << b.dice.Length) - 1;
        for (int h = 0; h < hands; h++)
        {
            int position = h % b.submissions;
            b.subsLeft = b.submissions - position; b.ordinal = position;
            if (position == 0)
            {
                b.usedHands = 0; b.stageScore = 0; pl.startAlive = allDice;
                for (int k = 0; k < b.star137.Length; k++) if (b.starOpen[k]) b.star137[k] = b.starPips[starRng.NextInt(b.starPips.Length)];
            }
            v[h] = pl.PlayHand(out int prim, out int nSub);
            if (prim >= 0) { if (prim >= r.prim.Length) Array.Resize(ref r.prim, prim + 1); r.prim[prim]++; b.usedHands |= 1 << prim; } else r.noHand++;
            b.stageScore += Math.Floor(v[h] + 1e-6); pl.startAlive &= ~pl.lastBroken;
            dice += nSub; if (nSub > 0) pool += BitOperations.PopCount((uint)pl.lastAlive) - nSub;
        }
        r.mean = v.Average(); r.dice = dice / hands; r.pool = pool / hands; r.subs = b.submissions; r.stage = r.mean * b.submissions;
        r.capacity = b.capacity; r.nDice = b.dice.Length; r.rolls = b.rollsPerHand;
        Array.Sort(v); r.median = v[hands / 2]; r.p10 = v[hands / 10]; r.p90 = v[hands * 9 / 10];
        return r;
    }

    static string SelfCheck(Entry e, Job j, Res r, int hands, ulong seed)
    {
        var st = BuildState(e, j.chosen, out var ctx);
        var m = Program.Measure(st, hands, seed, ctx: ctx);
        bool same = m.mean == r.mean && m.median == r.median && m.p10 == r.p10 && m.p90 == r.p90 && m.dice == r.dice && m.stage == r.stage && m.subs == r.subs;
        return same ? "ok" : $"MISMATCH (Program.Measure mean={m.mean:R} stage={m.stage:R}; combos mean={r.mean:R} stage={r.stage:R})";
    }

    // ------------------------------------------------------------------ output
    static void Num(Utf8JsonWriter o, string name, double v) { if (double.IsFinite(v)) o.WriteNumber(name, v); else o.WriteNull(name); }
    static string Json(Action<Utf8JsonWriter> body)
    {
        using var ms = new MemoryStream();
        using (var o = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })) { o.WriteStartObject(); body(o); o.WriteEndObject(); }
        return Encoding.UTF8.GetString(ms.ToArray());
    }
    static ulong Fnv(string s) { ulong h = 14695981039346656037UL; foreach (byte c in Encoding.UTF8.GetBytes(s)) { h ^= c; h *= 1099511628211UL; } return h; }

    static string RowJson(int index, Job j, Res r, int hands, ulong seed, RunState st)
    {
        var e = j.e;
        return Json(o =>
        {
            o.WriteString("type", "row"); o.WriteNumber("row", index); o.WriteString("entry", e.id); o.WriteString("phase", e.phase); o.WriteString("mode", e.mode); o.WriteString("role", j.role);
            o.WriteStartArray("fixed"); foreach (var c in e.fixedCards) o.WriteStringValue(c.id); o.WriteEndArray();
            o.WriteStartArray("chosen"); foreach (var c in j.chosen) o.WriteStringValue(c.id); o.WriteEndArray();
            // The build's cards in held order, and the state of the ones that are not at their defaults.
            o.WriteStartArray("cards"); foreach (var c in st.controllers) o.WriteStringValue(c.definitionId); o.WriteEndArray();
            o.WriteStartObject("growth"); foreach (var c in st.controllers) if (c.state.growth != 0) o.WriteNumber(c.definitionId, c.state.growth); o.WriteEndObject();
            o.WriteNumber("hands", hands); o.WriteNumber("seed", seed);
            o.WriteNumber("nDice", r.nDice); o.WriteNumber("capacity", r.capacity); o.WriteNumber("submissions", r.subs); o.WriteNumber("rolls", r.rolls);
            Num(o, "mean", r.mean); Num(o, "median", r.median); Num(o, "p10", r.p10); Num(o, "p90", r.p90); Num(o, "dice", r.dice); Num(o, "poolDice", r.pool); Num(o, "stageTotal", r.stage);
            // The last stage whose normal target (at --difficulty) the stage total reaches, counting from 1 (0 = none).
            int reached = 0; for (int i = 0; i < cfg.stages.Length; i++) if (r.stage >= double.Parse(cfg.StageNormalTarget(difficulty, i), CultureInfo.InvariantCulture)) reached = i + 1;
            o.WriteNumber("reachesStageTarget", reached);
            o.WriteStartObject("targets");
            foreach (var t in e.targets) { o.WriteStartObject(t.label); Num(o, "target", t.value); Num(o, "ratio", r.stage / t.value); o.WriteEndObject(); }
            o.WriteEndObject();
            // scatterPct = hands whose primary is -1 (a scatter hand, or no valid submission), as in the trial copy and the scen output;
            // the scatter row itself (hand index 13) therefore never appears in primaryPct.
            Num(o, "scatterPct", 100.0 * r.noHand / hands);
            o.WriteStartObject("primaryPct");
            for (int k = 0; k < r.prim.Length; k++) if (r.prim[k] > 0) Num(o, k < P.hId.Length ? P.hId[k] : "hand#" + k, 100.0 * r.prim[k] / hands);
            o.WriteEndObject();
        });
    }
}
