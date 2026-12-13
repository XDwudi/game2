// p1.1.6 `diamond` command (docs/specs/v116/briefs/W5A_SIMULATOR.md): for every dumped won-run state (run --dump-states) and
// every card held, the bot's power of the state as it is (base), with that card made a diamond (up: star 2, nothing else
// changed, exactly what the loot "diamond upgrade" does), and - cards that are not unique - with that card as one-star plus
// two more one-star copies right of it (three: the same state on the copies, no enchantment on them, slot limits ignored).
// The diamond is the real one: one source that reads the card's diamond parameters (RULES_DELTA 2.2), scored by the fast
// scorer that `verify` checks against the rules core. Power = Runner.MeasurePower: the bot's PowerOfState machinery, `--hands`
// simulated hands, mean stage total, for the last stage without its boss modifier and without any growth projection; every
// comparison of one state uses the same seed. One JSON line per (state, card).
// `three` adds two cards to the row, so the cards that count cards (C47, C151, C152) read two more than with the diamond;
// RULES_DELTA 7-e compares at a fixed card count. `countReaders` lists those cards held so such rows can be set apart.
// --pairs "C158,C68;C158,C64": per state and pair, the listed cards in every one-star / diamond combination replace the cards
// the build misses least (copies of the listed cards already held are taken out first); single-hand statistics per row.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DiceCraft.Core;

public static class Diamond
{
    static string Arg(string[] a, string name, string def) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : def; }
    static readonly string[] CountReaders = { "C47", "C151", "C152" };

    public static int Run(string[] args, GameConfig cfg, Params P, ParallelOptions par)
    {
        string dir = Arg(args, "--states", null), outPath = Arg(args, "--out", null); int hands = int.Parse(Arg(args, "--hands", "300"), CultureInfo.InvariantCulture);
        int limit = int.Parse(Arg(args, "--limit", "0"), CultureInfo.InvariantCulture); string pairsArg = Arg(args, "--pairs", null);
        string classPath = Arg(args, "--classes", "docs/specs/v116/diamond_params.json");
        if (dir == null || outPath == null) { Console.WriteLine("usage: diamond --states <dir> --out <x.jsonl> [--hands 300] [--limit N] [--pairs \"C158,C68;C158,C64\"] [--classes docs/specs/v116/diamond_params.json]"); return 2; }
        if (hands < 1 || hands > 4096) { Console.WriteLine("--hands 1..4096"); return 2; }
        if (!Directory.Exists(dir)) { Console.WriteLine("no such folder: " + dir); return 2; }
        var files = Directory.GetFiles(dir, "state_*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        if (limit > 0) files = files.Take(limit).ToArray();
        if (files.Length == 0) { Console.WriteLine("no state_*.json in " + dir); return 1; }
        // The class of each card (A / B / U / X, RULES_DELTA 2.2-b) as the parameter generator wrote it; "?" without the file.
        var cls = new Dictionary<string, string>(StringComparer.Ordinal);
        if (File.Exists(classPath))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(classPath));
            foreach (var c in doc.RootElement.GetProperty("cards").EnumerateObject()) cls[c.Name] = c.Value.GetProperty("cls").GetString();
        }
        var pairs = (pairsArg ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToArray();
        foreach (var pr in pairs) foreach (var id in pr) cfg.Controller(id);
        var ctx = new StageCtx { boss = true, disabled = Array.Empty<string>() };
        Console.WriteLine($"diamond: {files.Length} states from {dir}, {hands} hands, pairs={pairs.Length}, classes={(cls.Count > 0 ? classPath : "none")}");
        var rows = new ConcurrentDictionary<int, List<string>>(); int done = 0, errors = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
        Parallel.For(0, files.Length, par, fi =>
        {
            var lines = new List<string>();
            try
            {
                var dump = JsonSerializer.Deserialize<StateDump>(File.ReadAllText(files[fi]), Runner.DumpJson);
                if (dump.configVersion != null && dump.configVersion != cfg.configVersion) throw new InvalidOperationException("dumped under configuration " + dump.configVersion + ", loaded " + cfg.configVersion);
                var st = dump.state; new GameSession(cfg, new MemorySaveStore(), st);   // the state is valid under the session's own checks
                var runner = new Runner(cfg, P, new BotOptions()); ulong seed = 0xD1A40000UL + dump.seed;
                Func<RunState, Runner.Pw> power = s => runner.MeasurePower(s, hands, seed, ctx);
                var basePw = power(st);
                string[] readers = st.controllers.Where(c => c.alive && CountReaders.Contains(c.definitionId)).Select(c => c.definitionId).Distinct().ToArray();
                for (int i = 0; i < st.controllers.Count; i++)
                {
                    var card = st.controllers[i]; if (!card.alive) continue; string id = card.definitionId; bool unique = ControllerRules.IsUniqueController(id, cfg);
                    double? up = null, three = null;
                    if (card.star == 1) { var u = st.Clone(); u.controllers[i].star = 2; up = power(u).mean; }
                    if (!unique)
                    {
                        var t = st.Clone(); var one = t.controllers[i]; one.star = 1;
                        for (int k = 1; k <= 2; k++)
                        {
                            var copy = one.Clone(); copy.instanceId = "X3_" + k + "_" + one.instanceId; copy.SetEnchantments();
                            t.controllers.Insert(i + k, copy);
                        }
                        three = power(t).mean;
                    }
                    // For a card that already is a diamond: `base` is the diamond, `asOne` the same state with it as a one-star card.
                    double? asOne = null;
                    if (card.star == 2) { var o = st.Clone(); o.controllers[i].star = 1; asOne = power(o).mean; }
                    double diamondPower = card.star == 2 ? basePw.mean : up ?? double.NaN, onePower = card.star == 2 ? asOne ?? double.NaN : basePw.mean;
                    lines.Add(JsonSerializer.Serialize(new
                    {
                        seed = dump.seed, difficulty = dump.difficulty, position = i, id, name = cfg.Controller(id).displayName, cls = cls.GetValueOrDefault(id, "?"), unique,
                        alreadyDiamond = card.star == 2, enchants = card.Enchantments(), @base = basePw.mean, up, three, asOne,
                        upOverBase = onePower > 0 ? diamondPower / onePower : (double?)null, diamondVsThree = three.HasValue && three.Value > 0 ? diamondPower / three.Value : (double?)null,
                        countReaders = readers, hands
                    }));
                }
                foreach (var pr in pairs) lines.AddRange(Pairs(runner, st, pr, hands, seed, ctx, dump));
            }
            catch (Exception e) { System.Threading.Interlocked.Increment(ref errors); lines.Add(JsonSerializer.Serialize(new { file = Path.GetFileName(files[fi]), error = e.Message })); Console.WriteLine(files[fi] + ": " + e.Message); }
            rows[fi] = lines;
            int d = System.Threading.Interlocked.Increment(ref done); if (d % 10 == 0) Console.WriteLine($"  {d}/{files.Length} states, {sw.Elapsed.TotalSeconds:F0}s");
        });
        File.WriteAllLines(outPath, Enumerable.Range(0, files.Length).SelectMany(i => rows[i]));
        Console.WriteLine($"diamond: wrote {rows.Values.Sum(l => l.Count)} lines to {outPath}; errors={errors}; {sw.Elapsed.TotalSeconds:F0}s");
        return errors == 0 ? 0 : 1;
    }

    /// <summary>--pairs: the listed cards (every one-star / diamond combination) replace the weakest cards of the build.</summary>
    static IEnumerable<string> Pairs(Runner runner, RunState st, string[] ids, int hands, ulong seed, StageCtx ctx, StateDump dump)
    {
        var baseState = st.Clone(); baseState.controllers.RemoveAll(c => ids.Contains(c.definitionId));
        int remove = Math.Max(0, ids.Length - (st.controllers.Count - baseState.controllers.Count));
        if (remove > 0)
        {
            double full = runner.MeasurePower(baseState, hands, seed, ctx).mean;
            var loss = baseState.controllers.Select(c => { var w = baseState.Clone(); w.controllers.RemoveAll(x => x.instanceId == c.instanceId); return (c.instanceId, full - runner.MeasurePower(w, hands, seed, ctx).mean); }).OrderBy(x => x.Item2).Take(remove).Select(x => x.instanceId).ToHashSet();
            baseState.controllers.RemoveAll(c => loss.Contains(c.instanceId));
        }
        var buf = new List<double>();
        for (int mask = 0; mask < 1 << ids.Length; mask++)
        {
            var t = baseState.Clone();
            for (int k = 0; k < ids.Length; k++)
                t.controllers.Add(new ControllerInstance { instanceId = "XP" + k, acquiredSerial = 90000 + k, definitionId = ids[k], enchantmentId = "none", star = (mask >> k & 1) != 0 ? 2 : 1,
                    state = new ControllerDynamicState { activeColor = ids[k] == "C45" ? "blue" : null } });
            var pw = runner.MeasurePower(t, hands, seed, ctx, buf); var a = buf.ToArray(); int n = a.Length;
            yield return JsonSerializer.Serialize(new
            {
                seed = dump.seed, pair = string.Join(",", ids), stars = string.Join(",", ids.Select((x, k) => (mask >> k & 1) != 0 ? 2 : 1)),
                replaced = st.controllers.Where(c => !t.controllers.Any(x => x.instanceId == c.instanceId)).Select(c => c.definitionId).ToArray(),
                handMean = a.Average(), handMedian = a[n / 2], handP90 = a[Math.Min(n - 1, (int)(n * 0.9))], handMax = a[n - 1], stageMean = pw.mean, hands = n
            });
        }
    }
}
