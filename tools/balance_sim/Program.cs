// Balance simulator for the dice-building prototype (rules p1.1.1).
//   verify  : compare the fast planning scorer with the real ScoreCalculator on random submissions
//   cards   : marginal strength of every controller in reference builds
//   scen    : hand-built scenarios (accumulation end states, starter odds)
//   run     : complete runs through the real GameSession with a bot
//   trace   : record the bot's first commands of one run
// Usage: dotnet tools/balance_sim/bin/Release/net10.0/BalanceSim.dll <mode> [--config path] [--seeds N] [--first S] [--out file] [--log file] [--weak] [--threads T]
// --log writes everything that is printed to a UTF-8 file as well (redirecting stdout in PowerShell garbles the Chinese names).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DiceCraft.Core;

public static class Program
{
    static GameConfig cfg; static Params P; static ParallelOptions Par; static string ConfigSha = "";
    /// <summary>p1.1.6 W5C: SHA-256 of the configuration without its `endless` block (ConfigHashWithoutEndless).</summary>
    static string ConfigShaWithoutEndless = "";
    /// <summary>p1.1.5 --difficulty (default D1): the tier runs start with and analysis modes read targets from.</summary>
    static string Difficulty = GameConfig.DefaultDifficultyId;
    /// <summary>p1.1.6 W5B --start-set (default std): the starting set of the runs of run / trace (Runner.StartSet is null
    /// when the option is not given, so NewRun names no set and the session starts the standard one).</summary>
    static string StartSet = GameConfig.StandardSetId;
    static string Target(int stageIndex) => cfg.StageNormalTarget(Difficulty, stageIndex);
    static string Arg(string[] a, string name, string def) { int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : def; }

    sealed class Tee : TextWriter
    {
        readonly TextWriter a, b; public Tee(TextWriter a, TextWriter b) { this.a = a; this.b = b; }
        public override Encoding Encoding => Encoding.UTF8;
        public override void Write(char value) { lock (this) { a.Write(value); b.Write(value); } }
        public override void Write(string value) { lock (this) { a.Write(value); b.Write(value); } }
        public override void WriteLine(string value) { lock (this) { a.WriteLine(value); b.WriteLine(value); b.Flush(); } }
        public override void Flush() { a.Flush(); b.Flush(); }
    }

    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture; CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try { Console.OutputEncoding = new UTF8Encoding(false); } catch { }
        string logPath = Arg(args, "--log", null); StreamWriter logFile = null;
        if (logPath != null) { logFile = new StreamWriter(logPath, false, new UTF8Encoding(false)); Console.SetOut(new Tee(Console.Out, logFile)); }
        try
        {
            string mode = args.Length > 0 ? args[0] : "verify";
            string path = Arg(args, "--config", "DicePrototype/Assets/Game/Data/P0Config.json");
            cfg = JsonSerializer.Deserialize<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(path)), new JsonSerializerOptions { IncludeFields = true });
            cfg.Validate(); P = new Params(cfg);
            // p1.1.2 (L9): every output names the exact configuration bytes it was produced from.
            ConfigSha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
            int threads = int.Parse(Arg(args, "--threads", "0"));
        // Test switch of the search's memo (see Planner.Value): off, exact (same results as off) or check (recompute every hit).
        string memo = Arg(args, "--memo", "on"); Planner.MemoOff = memo == "off"; Planner.MemoExact = memo == "exact"; Planner.MemoCheck = memo == "check";
            Par = new ParallelOptions { MaxDegreeOfParallelism = threads > 0 ? threads : Math.Min(8, Math.Max(1, Environment.ProcessorCount - 2)) };
            // p1.1.5 (RULES_DELTA 8): the difficulty every run (run, trace) starts with and whose targets the analysis modes read.
            Difficulty = Arg(args, "--difficulty", GameConfig.DefaultDifficultyId);
            if (!cfg.difficulties.Any(d => d.id == Difficulty)) { Console.WriteLine("--difficulty: unknown tier " + Difficulty + " (known: " + string.Join(", ", cfg.difficulties.Select(d => d.id)) + ")"); return 2; }
            Runner.Difficulty = Difficulty;
            // p1.1.6 W5B (RULES_DELTA 9.1-a): --start-set <id> (default std) names the starting set every run starts with. Only
            // the modes that start runs through NewRun take it (run, trace); an id the configuration does not list is refused.
            if (args.Contains("--start-set"))
            {
                string setId = Arg(args, "--start-set", null);
                if (setId == null || setId.StartsWith("--", StringComparison.Ordinal) || cfg.startingSets == null || !cfg.startingSets.Any(s => s != null && s.id == setId))
                { Console.WriteLine("--start-set: unknown starting set " + (setId ?? "(missing)") + " (known: " + string.Join(", ", (cfg.startingSets ?? Array.Empty<StartingSetDefinition>()).Select(s => s.id)) + ")"); return 2; }
                if (mode != "run" && mode != "trace" && mode != "seeds") { Console.WriteLine("--start-set: only run, trace and seeds start runs; " + mode + " does not take a starting set"); return 2; }
                Runner.StartSet = setId;
            }
            StartSet = Runner.StartSet ?? GameConfig.StandardSetId;
            // p1.1.6 W5C (RULES_DELTA 10): run --endless [--endless-max-groups N] plays every won run on in endless mode; run
            // --dump-won <dir> saves every won run at RunWon for the `endless` command, which takes --endless-max-groups too.
            // p1.1.7 P1: `seeds` plays the same runs as trace --w9 --full and says which of them a release route can use.
            bool releaseTrace = mode == "seeds" || mode == "trace" && args.Contains("--w9") && args.Contains("--full");
            if ((args.Contains("--w9") || args.Contains("--through-three")) && !releaseTrace)
            { Console.WriteLine("W9: use trace --w9 --full [--through-three | --endless]"); return 2; }
            if (args.Contains("--endless") && mode != "run" && !releaseTrace)
            { Console.WriteLine("--endless requires run or trace --w9 --full"); return 2; }
            if (releaseTrace && args.Contains("--through-three") && args.Contains("--endless"))
            { Console.WriteLine("W9: choose one of --through-three or --endless"); return 2; }
            if ((args.Contains("--endless-max-groups") || args.Contains("--dump-won")) && mode != "run" && mode != "endless") { Console.WriteLine("--endless-max-groups / --dump-won: only run and endless take them"); return 2; }
            if (args.Contains("--endless-max-groups"))
            {
                if (!int.TryParse(Arg(args, "--endless-max-groups", ""), NumberStyles.None, CultureInfo.InvariantCulture, out int maxGroups) || maxGroups < 1 || maxGroups > StageTable.MaxEndlessGroup - 1)
                { Console.WriteLine("--endless-max-groups: a whole number 1.." + (StageTable.MaxEndlessGroup - 1)); return 2; }
                if (mode == "run" && !args.Contains("--endless")) { Console.WriteLine("--endless-max-groups needs --endless"); return 2; }
                Runner.EndlessMaxGroups = maxGroups;
            }
            ConfigShaWithoutEndless = ConfigHashWithoutEndless(File.ReadAllText(path));
            // --grant: every id must exist (an item I.. or a card C..), so a typo cannot silently start runs without it.
            foreach (string gid in (Arg(args, "--grant", "") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
                if (!(gid.StartsWith("I", StringComparison.Ordinal) ? cfg.consumables.Any(x => x.id == gid) : cfg.controllers.Any(x => x.id == gid.TrimEnd('*')))) { Console.WriteLine("--grant: unknown item or card " + gid); return 2; }
            Console.WriteLine("config=" + path + " sha256=" + ConfigSha + " version=" + cfg.configVersion + (mode == "endless" || mode == "b11check" ? " withoutEndless=" + ConfigShaWithoutEndless + " difficulty=(the saved runs')" : " difficulty=" + Difficulty) + (mode == "run" || mode == "trace" || mode == "seeds" ? " startSet=" + StartSet : "") + " threads=" + Par.MaxDegreeOfParallelism + " args=" + string.Join(" ", args));
            switch (mode)
            {
                case "verify": return Verify(int.Parse(Arg(args, "--n", "200000")), Arg(args, "--out", null));
                case "cards": return Cards(int.Parse(Arg(args, "--hands", "1500")), Arg(args, "--out", null));
                case "stack": return Stack(int.Parse(Arg(args, "--hands", "1500")), Arg(args, "--out", null));
                case "scen": return Scenarios(int.Parse(Arg(args, "--hands", "3000")), Arg(args, "--out", null));
                case "probe": return Probe();
                case "combos": return Combos.Run(args, cfg, P, Par, ConfigSha, Difficulty);
                // p1.1.6: per card of every dumped won-run state, the power with that card as a diamond / as three copies.
                case "diamond": return Diamond.Run(args, cfg, P, Par);
                case "trace":
                    Runner.Endless = args.Contains("--endless");
                    return Trace(uint.Parse(Arg(args, "--seed", "5000")), int.Parse(Arg(args, "--steps", "80")),
                        Arg(args, "--out", "trace.json"), args.Contains("--full"), releaseTrace, args.Contains("--through-three"));
                // p1.1.7 P1: the lowest seed whose run meets every condition of a release route (tools/v117_record_traces.py).
                case "seeds":
                    Runner.Endless = args.Contains("--endless");
                    return Seeds(uint.Parse(Arg(args, "--first", "5000")), int.Parse(Arg(args, "--count", "1")), Arg(args, "--need", ""),
                        args.Contains("--through-three"), Arg(args, "--out", null));
                // p1.1.6 W5C: the endless part of saved won runs (run --dump-won), under a configuration that may differ in `endless` only.
                case "endless": return EndlessFromStates(Arg(args, "--states", null), Arg(args, "--out", null), path, args);
                // p1.1.6 W5C (acceptance W5C-5): one saved won run's B11 measures done again with the rules core.
                case "b11check": return B11Check(Arg(args, "--states", null), Arg(args, "--seed", null), path, args);
                case "run":
                    // p1.1.6: --dump-states <dir> writes the state of every won run as it entered the last stage; --no-diamond-pick
                    // makes the bot cash every diamond upgrade out (the control of the one-star regression).
                    Runner.NoDiamondPick = args.Contains("--no-diamond-pick"); Runner.DumpDir = Arg(args, "--dump-states", null); Runner.DumpConfigSha = ConfigSha;
                    if (Runner.DumpDir != null) Directory.CreateDirectory(Runner.DumpDir);
                    // p1.1.6 W5C: --endless, --dump-won <dir> (won_<seed>.json at RunWon, with or without --endless).
                    Runner.Endless = args.Contains("--endless"); Runner.WonDir = Arg(args, "--dump-won", null); Runner.ConfigShaWithoutEndless = ConfigShaWithoutEndless;
                    if (Runner.WonDir != null) Directory.CreateDirectory(Runner.WonDir);
                    Runner.Prepared = args.Contains("--prepared"); Runner.Lab = args.Contains("--lab"); Runner.PersonaScript = Arg(args, "--persona", null) is string pid ? Persona.Of(pid) : null; Runner.Grant = (Arg(args, "--grant", "") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries); return Runs(uint.Parse(Arg(args, "--first", "1000")), int.Parse(Arg(args, "--seeds", "200")), Arg(args, "--out", null), args.Contains("--weak"), path);
                default: Console.WriteLine("unknown mode"); return 2;
            }
        }
        finally { Console.Out.Flush(); logFile?.Dispose(); }
    }

    public static RunState Fresh(uint seed = 1)
    {
        var session = new GameSession(cfg, new MemorySaveStore());
        var r = session.Execute(new SessionCommand { kind = CommandKind.NewRun, commandId = "new", seed = seed, difficultyId = Difficulty });
        if (!r.accepted) throw new Exception(r.error);
        return session.State;
    }
    public static ControllerInstance Ctl(string id, int serial, string ench = "none", string color = null, long growth = 0)
        => new ControllerInstance { instanceId = "X" + serial, definitionId = id, enchantmentId = ench, acquiredSerial = serial, state = new ControllerDynamicState { activeColor = id == "C45" ? (color ?? "blue") : null, growth = growth } };
    /// <summary>JSON has no NaN: medians of empty groups and similar values are written as null.</summary>
    sealed class FiniteDouble : System.Text.Json.Serialization.JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => reader.TokenType == JsonTokenType.Null ? double.NaN : reader.GetDouble();
        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) { if (double.IsFinite(value)) writer.WriteNumberValue(value); else writer.WriteNullValue(); }
    }
    static readonly JsonSerializerOptions Pretty = new JsonSerializerOptions { IncludeFields = true, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, Converters = { new FiniteDouble() } };
    static readonly JsonSerializerOptions Compact = new JsonSerializerOptions(Pretty) { WriteIndented = false };
    static Dictionary<string, int> Histogram(IEnumerable<long> values) => values.GroupBy(x => x).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(CultureInfo.InvariantCulture), g => g.Count());
    static int Num(string controllerId) => int.Parse(controllerId.Substring(1));
    static string Generation(int a) => a < 54 ? "p0.6" : a < 104 ? "p0.9" : a < 154 ? "p1.0" : a < 159 ? "p1.1.1" : "p1.1.5";

    // ------------------------------------------------------------------ verify
    /// <summary>Enumerate all independent C53 draws, retaining repeated entries in the configured distribution.
    /// This also verifies that the planning expectation preserves the correlation of one owner's mimics.</summary>
    static (int builds, int outcomes, int mismatches) VerifyC53Expectations()
    {
        // p1.1.6 (RULES_DELTA 2.5-e): a "*" marks a diamond. An owner draws a table position; each of its sources reads it in
        // the table of its own star (a one-star mimic of a diamond C53: x0.5 beside the owner's x1 at position 0).
        string[][] builds = { new[] { "C53", "C53" }, new[] { "C41", "C53", "C53" }, new[] { "C41", "C41", "C53", "C53", "C53" },
            new[] { "C53*", "C53" }, new[] { "C41", "C53*" }, new[] { "C41*", "C53*", "C53" }, new[] { "C41*", "C41", "C53*" } };
        int outcomes = 0, mismatches = 0;
        foreach (var definitions in builds)
        {
            var st = Fresh(); st.controllers = definitions.Select((id, i) => { var card = Ctl(id.TrimEnd('*'), i + 1); if (id.EndsWith("*")) card.star = 2; return card; }).ToList();
            var b = Build.From(st, P, false); var h = new Sub { n = 1, rolls = 1 }; h.Put(0, b.dice[0], 0);
            double expected = b.Score(h, out _), sum = 0; int count = 0;
            var die = st.dice[0]; var face = die.faces.First(f => f.faceId == "F01");
            var snap = new SubmissionSnapshot
            {
                runId = "c53-expectation", stageId = "STAGE_01", handId = "H", configVersion = cfg.configVersion,
                capacity = b.capacity, rollsRemaining = h.rolls, wallet = st.gold, equippedControllers = st.controllers.ToArray(),
                handLevels = st.handLevels.ToArray(), colorLevels = st.colorLevels.ToArray(), rollsUsed = 1,
                submissionsRemainingBefore = b.subsLeft, permanentDiceCount = b.permDice, ordinaryControllerSlots = st.controllerSlots,
                dice = new[] { new SubmissionDie { dieId = die.dieId, faceId = face.faceId, currentPip = face.permanentPip, currentColor = face.baseColor,
                    permanentSixFaceSum = die.faces.Sum(f => f.permanentPip), lifetime = die.lifetime, permanentFacesCopy = die.faces } }
            };
            var choices = st.controllers.Where(c => c.definitionId == "C53").Select(c => new RandomMultiplierChoice { ownerInstanceId = c.instanceId }).ToArray();
            void Visit(int owner)
            {
                if (owner < choices.Length)
                {
                    for (int pos = 0; pos < P.c53units.Length; pos++) { choices[owner].units2 = P.c53units[pos]; choices[owner].position = pos; Visit(owner + 1); }
                    return;
                }
                snap.resolvedRandomChoices = choices;
                var real = ScoreCalculator.Evaluate(snap, cfg);
                double exact = (double)BigInteger.Parse(real.scoreNumerator) / (double)BigInteger.Parse(real.scoreDenominator);
                b.SetRandomChoices(choices); double actual = b.Score(h, out _);
                if (Math.Abs(actual - exact) > 1e-9 * Math.Max(1, exact)) mismatches++;
                sum += exact; count++; outcomes++;
            }
            Visit(0);
            double mean = sum / count;
            if (Math.Abs(expected - mean) > 1e-9 * Math.Max(1, mean)) mismatches++;
        }
        return (builds.Length, outcomes, mismatches);
    }

    /// <summary>Random frozen submissions scored by both the real ScoreCalculator.Evaluate and the fast scorer.
    /// A case passes when (1) the fast value equals the exact rational score (scoreNumerator / scoreDenominator)
    /// within 1e-9 relative, (2) its floor equals the real floored score, (3) the primary hand is the same and
    /// (4) the triggered ability set and ordered source instance IDs are the same. p1.0.0 cases also draw a boss modifier, disabled controllers,
    /// temporary dice, face weights and the eight new snapshot fields. Coverage is printed per controller, per boss
    /// modifier and per scoring effect; a scoring controller or effect that never took effect fails the run.</summary>
    /// <summary>p1.1.5 (docs/specs/v115/RULES_DELTA.md 4, 5): the 50 changed cards, C43 (scatter levels) and the three new
    /// cards. Half of the verify cases get one to three of them on top of the drawn row, anywhere (also right of a mimic,
    /// which then copies it); half of the rows holding C29 get one or two more copies (two and three sources).</summary>
    static readonly string[] V115Cards = { "C03", "C06", "C08", "C11", "C14", "C18", "C20", "C24", "C28", "C29", "C34", "C35", "C36", "C37", "C40", "C43", "C60", "C65", "C66", "C67", "C68",
        "C74", "C75", "C77", "C80", "C81", "C82", "C83", "C84", "C85", "C86", "C92", "C102", "C103", "C104", "C105", "C106", "C109", "C135", "C137", "C139", "C142", "C144", "C147", "C148",
        "C149", "C150", "C152", "C153", "C156", "C158", "C159", "C160", "C161" };
    /// <summary>p1.1.6 (docs/specs/v116/RULES_DELTA.md 2, 6, 7): cards whose diamond does something the one-star card does
    /// not (a wider trigger, a per-die add, an extra effect), the cards with their own star rule (C53 positions, C158 cap,
    /// C151 numbers, C49's single halving), a growth card of every kind, the mimic and a few plain A / B cards. Half of the
    /// verify cases get one to three of them, three times in four as a diamond.</summary>
    static readonly string[] V116Cards = { "C07", "C12", "C15", "C21", "C22", "C25", "C26", "C29", "C73", "C94", "C124", "C126", "C146", "C146", "C158", "C151", "C53", "C137", "C138", "C45", "C93", "C141", "C135",
        "C54", "C58", "C100", "C125", "C55", "C83", "C08", "C56", "C148", "C41", "C41", "C47", "C49", "C64", "C65", "C68", "C147", "C160", "C01", "C43", "C46", "C27", "C44", "C48", "C50" };
    /// <summary>p1.1.5 verify shape 14: pips steered to pairs that add up to 7. Even `start`: a, 7-a, b, 7-b, ...; odd
    /// `start`: a, a, 7-a, b, b, 7-b, ... (one die of the doubled pip is left without a partner).</summary>
    static int SumPairWant(int rank, int start)
    {
        if ((start & 1) == 0) { int a = (start / 2 + rank / 2) % 3 + 1; return rank % 2 == 0 ? a : 7 - a; }
        int b = (start / 2 + rank / 3) % 3 + 1; return rank % 3 == 2 ? 7 - b : b;
    }
    /// <summary>p1.1.5 verify shape 15: groups of equal pips of these sizes, one pip per group (exact counts for C84 / C85,
    /// pair kinds for C11 / C28 / C86, a full house for C82, a four without a pair).</summary>
    static readonly int[][] GroupShapes = { new[] { 4, 2 }, new[] { 3, 2 }, new[] { 3, 3 }, new[] { 2, 2, 2 }, new[] { 4, 1 }, new[] { 2, 1, 1 }, new[] { 3, 1, 1 }, new[] { 2, 2, 2, 2 }, new[] { 4 }, new[] { 3, 2, 2 } };
    static int GroupWant(int rank, int[] sizes, int start)
    {
        for (int g = 0, at = 0; g < sizes.Length; at += sizes[g], g++) if (rank < at + sizes[g]) return (start + g - 1) % 6 + 1;
        return 0;
    }
    static int Verify(int n, string outPath)
    {
        var baseState = Fresh(); var rnd = new Random(12345); int bad = 0; double maxRel = 0;
        var ids = cfg.controllers.Select(c => c.id).Where(id => id != "C41").ToArray(); string[] ench = { "none", "slotless", "base10", "mult2", "submit1", "roll1" };
        string[] textures = { "none", "none", "none", "smooth", "rough" }; string[] kinds = { null, "normal", "pressure", "boss", "boss" };
        var present = new int[Params.N]; var trig = new int[Params.N];
        var duplicatePresent = new int[Params.N]; var duplicateTriggered = new int[Params.N];
        int duplicateBuilds = 0, twoCopyBuilds = 0, threeCopyBuilds = 0, duplicateMimicBuilds = 0, duplicateCopiedByMimicBuilds = 0;
        var feature = new SortedDictionary<string, int>(StringComparer.Ordinal);
        Action<string, bool> mark = (name, on) => { feature[name] = feature.GetValueOrDefault(name) + (on ? 1 : 0); };
        var modSeen = cfg.bossModifiers.ToDictionary(m => m.id, m => 0); var modChanged = cfg.bossModifiers.ToDictionary(m => m.id, m => 0);
        var fxSeen = ModFx.ScoringEffects.ToDictionary(e => e, e => 0); var fxActive = ModFx.ScoringEffects.ToDictionary(e => e, e => 0);
        var h = new Sub(); int[] face = new int[12]; int[] pal = new int[4];
        // p1.1.6 W5B (RULES_DELTA 9), p1.1.7 (docs/specs/v117/RULES_DELTA.md 4): every case belongs to one of the seven starting
        // sets, drawn (with everything else that is about the set) from a stream of its own, so the other draws stay what they
        // were. The set bounds the colour levels from below, the card slots (red, elite, gold, oct: 4..6) and the rolls left,
        // where it names any; in half of the cases the first dice are the set's own dice as printed (DiceFactory.CreateFromSet),
        // and then, half of the time, the permanent dice count is the set's (elite 3: what C157 and C103 read) and a set's
        // starting card (no set of p1.1.7 has one) is in the row.
        var setRnd = new Random(9116); var startSets = cfg.startingSets;
        // p1.1.6 W5C (RULES_DELTA 11-d): endless mode lets a card carry every kind of enchantment it is allowed (a scoring card
        // five, one of the cards that do not score three). One case in three is such a case: each of its cards, one time in two,
        // gets two to all of its allowed kinds in a random order (replacing what was drawn for it). These draws come from a stream
        // of their own, so every other draw of a case stays what it was.
        var enchRnd = new Random(9117);
        // p1.1.7 (docs/specs/v117/RULES_DELTA.md 2, 3): eight-sided dice and the trait, again from a stream of their own.
        // Dice: two cases in five may hold eight-sided dice; there each die that is not a printed die of the set becomes a random
        // one (all of them, or every other one on average), and the pips the shapes steer to move up by 0..2, so that runs,
        // groups and so on reach 7 and 8. The set `oct` prints eight-sided dice, so its cases always count as such.
        // Trait: the trait of the case's set (two cases in four), any of the six (one in four) or none; C81 and C83 with a
        // grown part of 0..200. The same card may be in the row too, which a run cannot have but the calculator can score.
        var rnd20 = new Random(9120);   // p1.2.0: its own stream, so the other draws stay as they were
        var rnd17 = new Random(9118); var traitIds = startSets.Select(s => s.traitControllerId).Where(id => !string.IsNullOrEmpty(id)).Distinct().ToArray(); var eightKind = cfg.DieKind(GameConfig.EightSidedKindId);
        Func<StartingSetFace, string> faceText = f => f.pipValue + f.colorId + (f.isGold ? "g" : "");
        Func<StartingSetDie, string, string> printedFace = (die, faceId) => faceText(die.faces[int.Parse(faceId.Substring(1)) - 1]);
        var standardFace = cfg.dieKinds.SelectMany(DiceFactory.StandardFaces).ToDictionary(f => f.faceId, f => f.permanentPip + f.baseColor + (f.isGold ? "g" : ""), StringComparer.Ordinal);
        Func<StartingSetDie, DieKindDefinition> kindOfPrinted = d => cfg.dieKinds.First(k => k.faceCount == d.faces.Length);
        for (int it = 0; it < n; it++)
        {
            var st = baseState.Clone(); st.controllers.Clear(); st.dice.Clear();
            var set = startSets[setRnd.Next(startSets.Length)]; st.startingSetId = set.id; bool setDice = setRnd.Next(2) == 0;
            int serial = 1, shapeClass = it % 6;
            // Keep no-copy controls, force two/three real copies, mix them with mimics, and also sample with replacement.
            // The controlled classes remain randomized in definition, state, enchantment, position and context.
            var pick = new List<string>();
            if (shapeClass == 0)
            {
                pick.AddRange(ids.OrderBy(_ => rnd.Next()).Take(rnd.Next(0, 10)));
                if (rnd.Next(4) == 0) pick.Insert(rnd.Next(pick.Count + 1), "C41");
            }
            else if (shapeClass == 5)
            {
                for (int k = rnd.Next(2, 11); k > 0; k--) pick.Add(rnd.Next(8) == 0 ? "C41" : ids[rnd.Next(ids.Length)]);
            }
            else
            {
                string duplicate = ids[rnd.Next(ids.Length)]; int copies = shapeClass == 1 || shapeClass == 3 ? 2 : 3;
                int mimics = shapeClass == 3 ? 1 : shapeClass == 4 ? 2 : 0;
                pick.AddRange(Enumerable.Repeat(duplicate, copies));
                pick.AddRange(ids.Where(id => id != duplicate).OrderBy(_ => rnd.Next()).Take(rnd.Next(11 - copies - mimics)));
                pick = pick.OrderBy(_ => rnd.Next()).ToList();
                // Adjacent mimics resolve to one chosen real duplicate; its state may differ from the other copies.
                int target = pick.IndexOf(duplicate);
                for (int k = 0; k < mimics; k++) pick.Insert(target, "C41");
            }
            // p1.1.5: the changed and new cards (V115Cards), and stacked C29 sources.
            if (rnd.Next(2) == 0) for (int k = rnd.Next(1, 4); k > 0 && pick.Count < cfg.maxControllerInstances; k--) pick.Insert(rnd.Next(pick.Count + 1), V115Cards[rnd.Next(V115Cards.Length)]);
            if (pick.Contains("C29") && rnd.Next(2) == 0) for (int k = rnd.Next(1, 3); k > 0 && pick.Count < cfg.maxControllerInstances; k--) pick.Insert(rnd.Next(pick.Count + 1), "C29");
            // p1.1.6: the cards of V116Cards, three times in four as a diamond (forcedStar parallels pick: 0 = drawn below).
            var forcedStar = pick.Select(_ => 0).ToList();
            if (rnd.Next(2) == 0) for (int k = rnd.Next(1, 4); k > 0 && pick.Count < cfg.maxControllerInstances; k--) {
                int at = rnd.Next(pick.Count + 1); string card = V116Cards[rnd.Next(V116Cards.Length)]; pick.Insert(at, card); forcedStar.Insert(at, rnd.Next(4) == 0 ? 1 : 2);
                // one time in four a mimic stands left of it (its star drawn evenly): the mimic rules of RULES_DELTA 2.5
                if (card != "C41" && rnd.Next(4) == 0 && pick.Count < cfg.maxControllerInstances) { pick.Insert(at, "C41"); forcedStar.Insert(at, rnd.Next(2) + 1); }
            }
            var multiplicities = pick.GroupBy(id => id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            bool hasDuplicate = multiplicities.Values.Any(count => count >= 2);
            if (hasDuplicate) duplicateBuilds++;
            if (multiplicities.Values.Any(count => count == 2)) twoCopyBuilds++;
            if (multiplicities.Values.Any(count => count >= 3)) threeCopyBuilds++;
            if (hasDuplicate && pick.Contains("C41")) duplicateMimicBuilds++;
            for (int pi = 0; pi < pick.Count; pi++)
            {
                string id = pick[pi];
                string e; do e = ench[rnd.Next(ench.Length)]; while (!ControllerRules.IsEnchantmentLegal(id, e, cfg));
                var c = Ctl(id, serial++, e, rnd.Next(2) == 0 ? "red" : "blue"); if (id == "C51") c.state.turnoverUnits2 = 3 + rnd.Next(5);   // kept but no longer read by any rule
                // p1.1.6 (RULES_DELTA 2.1, 11-a): one card in five is a diamond (a mimic too); an enchanted card one time in
                // three carries one or two more enchantments that are legal for it (each kind once).
                c.star = forcedStar[pi] != 0 ? forcedStar[pi] : rnd.Next(5) == 0 ? 2 : 1;
                if (e != "none" && rnd.Next(3) == 0) c.extraEnchantmentIds = ench.Where(x => x != "none" && x != e && ControllerRules.IsEnchantmentLegal(id, x, cfg)).OrderBy(_ => rnd.Next()).Take(rnd.Next(1, 3)).ToArray();
                if (ControllerRules.HasGrowth(id))
                {
                    // p1.1.1: grown part 0..1200 in the unit of the card (odd values exercise the halving floor) and a
                    // catch-up of 0..7 cycle steps, one case in four any value up to 400.
                    // p1.1.5: the three new kinds never get a shop catch-up (RULES_DELTA 6.1), so theirs stays 0.
                    int a = Num(id), stepUnit = P.gKind[a] == 1 ? P.catchAdd : P.gKind[a] == 2 ? P.catchBase : P.catchMul;
                    c.state.growth = rnd.Next(4) == 0 ? 0 : rnd.Next(3) == 0 ? rnd.Next(0, 1201) : rnd.Next(0, 201);
                    if (!ControllerRules.IsUncaughtGrowth(id)) c.state.growthCatchup = rnd.Next(3) == 0 ? 0 : rnd.Next(4) == 0 ? rnd.Next(0, 401) : stepUnit * rnd.Next(0, 8);
                }
                if (id == "C141") c.state.growth = rnd.Next(0, cfg.Controller("C141").parameters.expireGrowth);   // stages survived: 0..3
                if (id == "C137") c.state.starPip = rnd.Next(7);   // 0 = no star pip drawn yet (never triggers)
                if (cfg.Controller(id).isCultivation) c.state.cultivationFacesChanged = rnd.Next(3) == 0 ? rnd.Next(0, 25) : 0;
                st.controllers.Add(c);
            }
            if (enchRnd.Next(3) == 0)
                foreach (var c in st.controllers)
                {
                    if (enchRnd.Next(2) != 0) continue;
                    var allowed = ControllerRules.AllowedEnchantments(cfg, c.definitionId); if (allowed.Length < 2) continue;
                    int k = enchRnd.Next(2, allowed.Length + 1);
                    c.SetEnchantments(allowed.OrderBy(_ => enchRnd.Next()).Take(k).ToArray());
                }
            // p1.1.6 W5B: the set's starting cards as the set gives them (RULES_DELTA 9.1-e), anywhere in the row.
            var startCards = new List<string>();
            if (setDice && set.startControllerIds.Length > 0 && setRnd.Next(2) == 0)
                foreach (string id in set.startControllerIds)
                    if (st.controllers.Count < cfg.maxControllerInstances) { var c = Ctl(id, serial++); st.controllers.Insert(setRnd.Next(st.controllers.Count + 1), c); pick.Add(id); startCards.Add(c.instanceId); }
            // The shape the face-up sides are steered towards (see below). For a run (7) most dice keep all six pips,
            // otherwise five dice showing five consecutive pips would be too rare to cover the straight cards.
            // p1.1.1: shape 12 steers towards four 4s followed by two 1s (C155 and its stronger tier).
            // p1.1.5: three more shapes, 13 = a run of runLen (2..6) consecutive pips (C29 stacking, C159, C83, C142), 14 =
            // pairs that add up to 7 (C80), 15 = groups of equal pips of the sizes in GroupShapes (C84 / C85 exact counts,
            // pair kinds, full house, a four without a pair). Half of the rows that hold one of those cards are steered so.
            int shape = rnd.Next(16);
            if (rnd.Next(2) == 0)
            {
                if (pick.Contains("C29") || pick.Contains("C159") || pick.Contains("C83") || pick.Contains("C142")) shape = 13;
                else if (pick.Contains("C80")) shape = 14;
                else if (pick.Contains("C84") || pick.Contains("C85") || pick.Contains("C86") || pick.Contains("C11") || pick.Contains("C28") || pick.Contains("C82")) shape = 15;
            }
            int runLen = rnd.Next(2, 7), runBase = rnd.Next(1, 8 - runLen); int[] groups = GroupShapes[rnd.Next(GroupShapes.Length)]; int groupDice = groups.Sum();
            int m = (shape == 7 || shape == 12) && rnd.Next(4) != 0 ? rnd.Next(5, 11) : shape >= 13 && rnd.Next(4) != 0 ? rnd.Next(shape == 13 ? runLen : shape == 15 ? groupDice : 2, 11) : rnd.Next(1, 11);
            for (int d = 0; d < m; d++)
            {
                var die = DiceFactory.CreateStandard(cfg, d + 1);
                bool low = rnd.Next(4) == 0, monoPip = rnd.Next(6) == 0, monoColor = rnd.Next(5) == 0, weighted = rnd.Next(4) == 0, full = (shape == 7 || shape == 12 || shape >= 13) && rnd.Next(5) != 0; int onePip = rnd.Next(1, 7); string oneColor = rnd.Next(2) == 0 ? "red" : "blue";
                foreach (var f in die.faces)
                {
                    if (!full) f.permanentPip = monoPip ? onePip : low ? rnd.Next(1, 3) : rnd.Next(1, 7);
                    f.baseColor = monoColor ? oneColor : rnd.Next(2) == 0 ? "red" : "blue";
                    f.isGold = rnd.Next(5) == 0; f.texture = textures[rnd.Next(textures.Length)]; if (weighted) f.baseWeight = rnd.Next(1, cfg.maxFaceWeight + 1);
                    f.cultivated = rnd.Next(8) == 0;   // p1.1.1 face mark: carried by the snapshot, never read by scoring
                }
                die.isGlass = rnd.Next(5) == 0; if (rnd.Next(6) == 0) die.lifetime = "stage_temporary"; st.dice.Add(die);
            }
            // p1.1.6 W5B: the set's printed dice in front (D001.. as a run starts them; the other dice stay random).
            int setDiceN = setDice ? Math.Min(m, set.dice.Length) : 0;
            for (int d = 0; d < setDiceN; d++) st.dice[d] = DiceFactory.CreateFromSet(cfg, d + 1, set.dice[d]);
            // p1.1.7: eight-sided dice behind them. Most keep the pips 1..8 when the case steers to a shape, like the d6 above.
            bool eights = set.shopD8Percent > 0 || rnd17.Next(5) < 2, allEights = rnd17.Next(3) == 0; int pipShift = 0;
            if (eights)
            {
                for (int d = setDiceN; d < m; d++)
                {
                    if (!allEights && rnd17.Next(2) == 0) continue;
                    var die = st.dice[d]; die.faces = DiceFactory.StandardFaces(eightKind);
                    bool low = rnd17.Next(4) == 0, monoPip = rnd17.Next(6) == 0, monoColor = rnd17.Next(5) == 0, weighted = rnd17.Next(4) == 0, full = shape >= 1 && rnd17.Next(4) != 0; int onePip = rnd17.Next(1, 9); string oneColor = rnd17.Next(2) == 0 ? "red" : "blue";
                    foreach (var f in die.faces)
                    {
                        if (!full) f.permanentPip = monoPip ? onePip : low ? rnd17.Next(1, 3) : rnd17.Next(1, 9);
                        f.baseColor = monoColor ? oneColor : rnd17.Next(2) == 0 ? "red" : "blue";
                        f.isGold = rnd17.Next(5) == 0; f.texture = textures[rnd17.Next(textures.Length)]; if (weighted) f.baseWeight = rnd17.Next(1, cfg.maxFaceWeight + 1);
                    }
                }
                pipShift = shape == 12 || shape == 14 ? 0 : shape == 9 ? 2 * rnd17.Next(2) : rnd17.Next(3);   // four 4s and two 1s, pairs of 7: unchanged; all even stays even
                foreach (var c in st.controllers) if (c.definitionId == "C137" && rnd17.Next(2) == 0) c.state.starPip = rnd17.Next(1, cfg.HighestPip + 1);
            }
            {
                int how = rnd17.Next(4); string trait = how == 0 ? "" : how == 3 ? traitIds[rnd17.Next(traitIds.Length)] : set.traitControllerId;
                st.trait = trait.Length == 0 ? null : new TraitState { definitionId = trait };
                if (st.trait != null && ControllerRules.HasGrowth(trait)) st.trait.state.growth = rnd17.Next(4) == 0 ? 0 : rnd17.Next(0, 201);
            }
            foreach (var hl in st.handLevels) hl.level = rnd.Next(0, cfg.Hand(hl.handId).maxLevel + 1);     // 0..12
            // p1.1.6 W5B: a colour level never falls below the set's start (p1.1.7: every set starts at 0, so 0..12).
            foreach (var hl in st.colorLevels) hl.level = rnd.Next(cfg.StartingColorLevel(set, hl.handId), cfg.Color(hl.handId).maxLevel + 1);
            int purse = rnd.Next(10); st.gold = purse < 2 ? rnd.Next(0, 6) : purse < 8 ? rnd.Next(0, 60) : rnd.Next(60, 130);
            // p1.1.6 W5B: the slots run from the set's start to its cap (p1.1.7: red, elite, gold, oct 4..6, the others 5..7); 0 one case in six as before.
            st.controllerSlots = rnd.Next(6) == 0 ? 0 : set.initialControllerSlots + rnd.Next(set.maxOrdinaryControllerSlots - set.initialControllerSlots + 1);
            st.inventory.Clear(); if (rnd.Next(2) == 0) for (int q = rnd.Next(1, 4); q > 0; q--) { bool ring = rnd.Next(3) == 0; st.inventory.Add(new OwnedItem { instanceId = "I" + q, contentId = ring ? "I13" : "I06", usesRemaining = ring ? rnd.Next(1, 4) : 1 }); }
            // p1.1.1 C156: the frozen stage score and the effective target. A third of the cases start the stage, a
            // third sit anywhere below the target, a third sit on the half-target line (target / 2 - 1, exactly, + 1).
            long stageTarget = 2L * rnd.Next(1, 1000001) + (rnd.Next(4) == 0 ? 1 : 0), stageBefore;
            switch (rnd.Next(3)) { case 0: stageBefore = 0; break; case 1: stageBefore = (long)(rnd.NextDouble() * stageTarget); break; default: stageBefore = Math.Max(0, stageTarget / 2 + rnd.Next(-1, 2)); break; }
            // p1.0.0 stage context: a boss modifier in three cases of five, the controllers it disables plus (one case
            // in six) one or two arbitrary ones, the stage kind, hands already used in the stage.
            string modifierId = rnd.Next(5) < 2 ? null : cfg.bossModifiers[rnd.Next(cfg.bossModifiers.Length)].id;
            var disabled = new List<string>(ControllerRules.DisabledBy(st.controllers, cfg, modifierId));
            if (rnd.Next(6) == 0 && st.controllers.Count > 0) for (int q = rnd.Next(1, 3); q > 0; q--) { string id = st.controllers[rnd.Next(st.controllers.Count)].instanceId; if (!disabled.Contains(id)) disabled.Add(id); }
            string stageKind = kinds[rnd.Next(kinds.Length)];
            var ctx = new StageCtx { modifierId = modifierId, disabled = disabled.ToArray(), boss = stageKind == "boss" };
            var b = Build.From(st, P, false, ctx: ctx); b.redWave = rnd.Next(12) == 0; b.blueWave = !b.redWave && rnd.Next(12) == 0; b.itemMult = rnd.Next(10) == 0 ? 2 : 1; b.ordinal = rnd.Next(3);
            int usedUp = rnd20.Next(2) == 0 ? 0 : rnd20.Next(1, 4); b.inventory += usedUp;   // p1.2.0 (3.5): items used up this stage
            var usedHands = new List<string>(); if (rnd.Next(2) == 0) for (int q = rnd.Next(1, 4); q > 0; q--) { string id = P.hId[rnd.Next(13)]; if (!usedHands.Contains(id)) usedHands.Add(id); }
            foreach (string id in usedHands) b.usedHands |= 1 << P.hIndex[id];
            int prevSel = rnd.Next(-2, 13); b.prev = prevSel;   // -2 = no previous hand, -1 = scatter (p1.1.5: C43 repeats scatter too)
            b.stageScore = stageBefore; b.stageTarget = stageTarget;
            if (rnd.Next(2) == 0) b.capacity = rnd.Next(1, 9);
            int cnt = rnd.Next(1, Math.Min(m, b.capacity) + 1);
            if (shape == 7 && m >= 5 && rnd.Next(4) != 0) { b.capacity = Math.Max(b.capacity, 5); cnt = rnd.Next(5, Math.Min(m, b.capacity) + 1); }   // room for a straight
            if (shape == 12 && m >= 4 && rnd.Next(4) != 0) { b.capacity = Math.Max(b.capacity, Math.Min(m, 6)); cnt = rnd.Next(4, Math.Min(m, b.capacity) + 1); }   // room for four 4s and two 1s
            // p1.1.5: room for the run, for two or more sum pairs, for the whole group pattern (exactly, or with more dice).
            if (shape == 13 && m >= runLen && rnd.Next(4) != 0) { b.capacity = Math.Max(b.capacity, runLen); cnt = rnd.Next(runLen, Math.Min(m, b.capacity) + 1); }
            if (shape == 14 && m >= 2 && rnd.Next(4) != 0) { b.capacity = Math.Max(b.capacity, Math.Min(m, 6)); cnt = rnd.Next(2, Math.Min(m, b.capacity) + 1); }
            if (shape == 15 && m >= groupDice && rnd.Next(4) != 0) { b.capacity = Math.Max(b.capacity, groupDice); cnt = rnd.Next(2) == 0 ? groupDice : rnd.Next(groupDice, Math.Min(m, b.capacity) + 1); }
            // p1.1.6 W5B: rolls left 0..3, and up to the set's larger budget (no set of p1.1.7 has one).
            int poolN = rnd.Next(0, Math.Min(5, m - cnt) + 1), rolls = rnd.Next(0, 4 + set.rollsPerHandDelta);
            b.subsLeft = rnd.Next(1, 5); b.permDice = rnd.Next(0, 9); h.rolls = rolls; h.rollsUsed = rnd.Next(1, 7);
            if (setDice && setRnd.Next(2) == 0) b.permDice = set.dice.Length;   // p1.1.6 W5B: the set's permanent dice at the start
            var order = Enumerable.Range(0, m).OrderBy(_ => rnd.Next()).ToArray();
            // Two thirds of the cases steer the face-up sides towards a shape so the hand-type and order cards trigger
            // often: one pip, pairs, triples, a run, a palindrome, all even, a +1 chain, exactly one pair; and
            // independently towards a colour pattern: alternating, reds first, one colour. The dice stay random.
            int start = rnd.Next(1, 7), runStart = rnd.Next(1, 3), colourShape = rnd.Next(8), redLead = rnd.Next(1, 4); bool firstRed = rnd.Next(2) == 0;
            for (int q = 0; q < 4; q++) pal[q] = rnd.Next(1, 7);
            for (int rank = 0; rank < m; rank++)
            {
                int di = order[rank]; face[di] = rnd.Next(6); if (b.dice[di].pip.Length == 8) face[di] = rnd17.Next(8);
                int want = shape == 4 ? start : shape == 5 ? (start + rank / 2 - 1) % 6 + 1 : shape == 6 ? (start + rank / 3 - 1) % 6 + 1 : shape == 7 ? runStart + rank % 5
                    : shape == 8 ? (rank < cnt ? pal[Math.Min(rank, cnt - 1 - rank) % 4] : 0) : shape == 9 ? 2 * rnd.Next(1, 4) : shape == 10 ? Math.Min(6, start + rank) : shape == 11 ? (rank < 2 ? start : start % 6 + 1 + rank % 2) : shape == 12 ? (rank < 4 ? 4 : rank < 6 ? 1 : 0)
                    : shape == 13 ? runBase + rank % runLen : shape == 14 ? SumPairWant(rank, start) : shape == 15 ? GroupWant(rank, groups, start) : 0;
                if (want > 6) want = 6;
                if (want > 0) want = Math.Min(cfg.HighestPip, want + pipShift);   // p1.1.7
                int wantRed = colourShape == 5 ? (((rank & 1) == 0) == firstRed ? 1 : 0) : colourShape == 6 ? (rank < redLead ? 1 : 0) : colourShape == 7 ? (firstRed ? 1 : 0) : -1;
                if (want == 0 && wantRed < 0) continue;
                var fd = b.dice[di];
                var match = Enumerable.Range(0, fd.pip.Length).Where(x => (want == 0 || fd.pip[x] == want) && (wantRed < 0 || fd.red[x] == (wantRed == 1))).ToArray();
                if (match.Length == 0 && want != 0) match = Enumerable.Range(0, fd.pip.Length).Where(x => fd.pip[x] == want).ToArray();
                if (match.Length == 0 && wantRed >= 0) match = Enumerable.Range(0, fd.pip.Length).Where(x => fd.red[x] == (wantRed == 1)).ToArray();
                if (match.Length > 0) face[di] = match[rnd.Next(match.Length)];
            }
            var sub = new SubmissionDie[cnt]; var pool = new PoolDie[poolN]; int poolMask = 0; h.n = cnt;
            for (int i = 0; i < cnt + poolN; i++)
            {
                int di = order[i]; var d = st.dice[di]; var f = FDie.FaceAt(d, face[di]);
                if (i < cnt)
                {
                    sub[i] = new SubmissionDie { dieId = d.dieId, faceId = f.faceId, currentPip = f.permanentPip, currentColor = f.baseColor, permanentSixFaceSum = d.faces.Sum(x => x.permanentPip), isGlass = d.isGlass, isGold = f.isGold, lifetime = d.lifetime, permanentFacesCopy = d.faces.Select(x => x.Clone()).ToArray() };
                    h.Put(i, b.dice[di], face[di]);
                }
                else { pool[i - cnt] = new PoolDie { dieId = d.dieId, faceId = f.faceId, currentPip = f.permanentPip, currentColor = f.baseColor }; poolMask |= 1 << di; }
            }
            h.SetPool(b.dice, face, poolMask, P.p71pip);
            // p1.1.6 (RULES_DELTA 2.5-e): the frozen draw is a table position (units2 = the one-star value there); one draw in
            // eight carries no position, as a choice written before p1.1.6 would (every source then reads units2).
            var choices = st.controllers.Where(c => c.definitionId == "C53")
                .Select(c => { int pos = rnd.Next(P.c53units.Length); return new RandomMultiplierChoice { ownerInstanceId = c.instanceId, units2 = P.c53units[pos], position = rnd.Next(8) == 0 ? -1 : pos }; }).ToArray();
            b.SetRandomChoices(choices);
            var snap = new SubmissionSnapshot
            {
                runId = "v", stageId = "STAGE_01", handId = "H", configVersion = cfg.configVersion, capacity = b.capacity, rollsRemaining = rolls, submissionOrdinalBefore = b.ordinal,
                redWave = b.redWave, wallet = st.gold, previousPrimaryHandId = prevSel == -2 ? null : prevSel == -1 ? "scatter" : P.hId[prevSel], equippedControllers = st.controllers.Select(c => c.Clone()).ToArray(),
                handLevels = st.handLevels.Select(x => x.Clone()).ToArray(), colorLevels = st.colorLevels.Select(x => x.Clone()).ToArray(), mimicBindings = null, dice = sub,
                resolvedRandomChoices = choices,
                rollsUsed = h.rollsUsed, submissionsRemainingBefore = b.subsLeft, permanentDiceCount = b.permDice, poolDice = pool,
                stageKind = stageKind, modifierId = modifierId ?? "", disabledControllerIds = disabled.ToArray(), stageHandsUsed = usedHands.ToArray(),
                inventoryCount = st.inventory.Count + usedUp, ordinaryControllerSlots = st.controllerSlots, blueWave = b.blueWave, scoreItemMultiplier = b.itemMult == 2 ? 2 : 0,
                stageScoreBefore = stageBefore.ToString(CultureInfo.InvariantCulture), stageTarget = stageTarget.ToString(CultureInfo.InvariantCulture),
                trait = st.trait?.Clone()
            };
            var real = ScoreCalculator.Evaluate(snap, cfg);
            double truth = (double)BigInteger.Parse(real.score), exact = (double)BigInteger.Parse(real.scoreNumerator) / (double)BigInteger.Parse(real.scoreDenominator);
            double fast = b.Score(h, out int prim);
            double fastAdditive = b.lastAdditive;
            string realPrim = real.primaryHandId == "scatter" ? null : real.primaryHandId; string fastPrim = prim < 0 ? null : P.hId[prim];
            var fastTrig = new HashSet<string>(Enumerable.Range(1, Params.N - 1).Where(a => b.lastHits.Has(a)).Select(Params.Cid), StringComparer.Ordinal);
            var fastSources = b.TriggeredSourceIds().ToArray();
            double rel = Math.Abs(fast - exact) / Math.Max(1.0, exact); if (rel > maxRel) maxRel = rel;
            bool ok = rel <= 1e-9 && Math.Abs(Math.Floor(fast + 1e-6) - truth) <= 1e-9 * truth + 0.5 && realPrim == fastPrim && fastTrig.SetEquals(real.triggeredControllerIds)
                && fastSources.SequenceEqual(real.triggeredSourceIds) && fastAdditive == real.additiveTotal100
                // p1.1.5: the retrigger events (C160), the longest run and the run a straight needs, as the breakdown lists them.
                && b.lastRetrigEvents == real.retriggerEvents && b.lastRun == real.straightRunLength && b.lastReqLen == real.straightRequiredLength
                // p1.1.6: the repeated-scoring count C158 reads (before its cap).
                && b.lastRepeated == real.repeatedScores;
            if (!ok && ++bad <= 8)
                Console.WriteLine($"MISMATCH it={it} set={st.startingSetId} trait={(st.trait == null ? "-" : st.trait.definitionId + "+g" + st.trait.state.growth)} dice=[{string.Join(",", sub.Select(d => d.faceId))}] real={real.score} exact={exact:R} fast={fast:R} A {real.additiveTotal100}/{fastAdditive:R} prim {realPrim}/{fastPrim} E {real.retriggerEvents}/{b.lastRetrigEvents} L {real.straightRunLength}/{b.lastRun} Lreq {real.straightRequiredLength}/{b.lastReqLen} trig real=[{string.Join(",", real.triggeredControllerIds)}] fast=[{string.Join(",", fastTrig.OrderBy(x => x, StringComparer.Ordinal))}] rep {real.repeatedScores}/{b.lastRepeated} c53=[{string.Join(",", choices.Select(c => c.position + ":" + c.units2))}] ctl=[{string.Join(",", st.controllers.Select(c => c.definitionId + (c.star == 2 ? "*" : "") + ":" + (c.enchantmentId == "none" ? "none" : string.Join("+", c.Enchantments())) + (c.state.growth > 0 ? "+g" + c.state.growth : "") + (c.state.growthCatchup > 0 ? "+c" + c.state.growthCatchup : "") + (c.state.starPip > 0 ? "*" + c.state.starPip : "") + (disabled.Contains(c.instanceId) ? "!off" : "")))}] stage={stageBefore}/{stageTarget} pips=[{string.Join(",", sub.Select(d => d.currentPip + d.currentColor.Substring(0, 1) + (d.lifetime == "permanent" ? "" : "t") + (d.isGlass ? "g" : "") + "/o" + DieFacts.OppositePip(d, cfg) + "w" + DieFacts.Face(d).baseWeight))}] pool=[{string.Join(",", pool.Select(d => d.currentPip + d.currentColor.Substring(0, 1)))}] cap={b.capacity} rolls={rolls} used={h.rollsUsed} subsLeft={b.subsLeft} perm={b.permDice} mod={modifierId} kind={stageKind} ordinal={b.ordinal} wallet={st.gold} inv={st.inventory.Count} slots={st.controllerSlots} waves={b.redWave}/{b.blueWave} item={b.itemMult} usedHands=[{string.Join(",", usedHands)}]");
            // Coverage.
            var sources = ControllerRules.ResolveSources(snap.equippedControllers, null, snap.disabledControllerIds, snap.trait);
            var traitSource = sources.FirstOrDefault(s => s.emitterId == ControllerRules.TraitSourceId);
            foreach (var group in sources.Where(s => s.abilityId != null && s.emitterDefinitionId != "C41" && s != traitSource).GroupBy(s => s.abilityId))
            {
                if (group.Count() < 2) continue;
                duplicatePresent[Num(group.Key)]++;
                if (group.Count(s => real.triggeredSourceIds.Contains(s.emitterId)) >= 2) duplicateTriggered[Num(group.Key)]++;
            }
            if (sources.Any(s => s.emitterDefinitionId == "C41" && s.abilityId != null && multiplicities.GetValueOrDefault(s.abilityId) >= 2)) duplicateCopiedByMimicBuilds++;
            mark("two C53 owners with different frozen draws", choices.Select(c => c.units2).Distinct().Count() >= 2);
            mark("C53 owner copied by a mimic", sources.Any(s => s.emitterDefinitionId == "C41" && s.abilityId == "C53"));
            foreach (string id in sources.Where(s => s.abilityId != null).Select(s => s.abilityId).Distinct()) present[Num(id)]++;
            foreach (string id in real.triggeredControllerIds) trig[Num(id)]++;
            mark("pool dice > 0", poolN > 0); mark("pool red merged into red group (C73)", real.redPoolCount > 0); mark("retriggers > 0", real.pipRetriggers.Any(x => x > 0));
            mark("hand multiplier add > 0", real.handMultAdd100 > 0); mark("controller base add > 0", real.controllerBaseAdds.Length > 0);
            mark("mimic (C41) copying an ability", sources.Any(s => s.emitterDefinitionId == "C41" && s.abilityId != null));
            mark("mimic (C41) copying a growth card", sources.Any(s => s.emitterDefinitionId == "C41" && s.abilityId != null && ControllerRules.HasGrowth(s.abilityId)));
            mark("growth > 0 on a growth card", st.controllers.Any(c => c.state.growth > 0));
            mark("submitted die: textured face up", sub.Any(d => DieFacts.Texture(d) != "none")); mark("submitted die: mono-colour", sub.Any(DieFacts.MonoColor)); mark("submitted die: mono-pip", sub.Any(DieFacts.MonoPip));
            mark("submitted die: gold face up", sub.Any(d => d.isGold)); mark("submitted die: glass", sub.Any(d => d.isGlass)); mark("submitted die: temporary", sub.Any(d => d.lifetime == "stage_temporary"));
            mark("last submission of the stage", b.subsLeft == 1); mark("exactly one roll used", h.rollsUsed == 1); mark("no rolls left", rolls == 0);
            mark("enchant base10 or mult2 counted", real.enchantBaseCount + real.enchantAdditiveCount > 0);
            // p1.0.0 inputs
            mark("stage kind boss", stageKind == "boss"); mark("inventory > 0", st.inventory.Count > 0); mark("blue wave", b.blueWave); mark("red wave", b.redWave); mark("item multiplier x2 (I09)", b.itemMult == 2);
            mark("empty ordinary slots > 0", st.controllerSlots - ControllerRules.OrdinaryUsed(st.controllers, cfg) > 0); mark("stage hands used: primary repeated", usedHands.Contains(real.primaryHandId));
            // p1.1.1 inputs and zones
            var live = sources.Where(s => s.abilityId != null).ToArray(); bool half = ControllerRules.ModifierHas(cfg, modifierId, "GrowthHalf");
            mark("v111 additive: gold face entry", real.additiveEntries.Any(e => e.kind == "gold"));   // (p1.1.5: the colour entry left the additive zone)
            mark("v111 additive: card entry", real.additiveEntries.Any(e => e.kind == "controller")); mark("v111 additive: score enchantment entry", real.additiveEntries.Any(e => e.kind == "enchantment"));
            mark("v111 additive: gold face on a sealed die or under BaseAddHalf", sub.Where((d, i) => d.isGold && (real.sealedDice[i] || ControllerRules.ModifierHas(cfg, modifierId, "BaseAddHalf"))).Any());
            // p1.1.2 boss effects
            mark("v112 LevelsDown read a level above 3", ControllerRules.ModifierHas(cfg, modifierId, "LevelsDown") && st.handLevels.Concat(st.colorLevels).Any(x => x.level > 3));
            mark("v112 MultiplierHalf halved a card factor", ControllerRules.ModifierHas(cfg, modifierId, "MultiplierHalf") && real.multiplierFactors.Any(f => BigInteger.Parse(f.numerator) > BigInteger.Parse(f.denominator)));
            mark("v112 BaseAddHalf with an odd per-die add or base add", ControllerRules.ModifierHas(cfg, modifierId, "BaseAddHalf") && (real.controllerBaseAdds.Length > 0 || real.triggeredControllerIds.Contains("C06") || real.triggeredControllerIds.Contains("C27")));
            mark("v112 PipFlip with pool dice", ControllerRules.ModifierHas(cfg, modifierId, "PipFlip") && poolN > 0);
            mark("v112 SealHighest with a tie for the highest pip", ControllerRules.ModifierHas(cfg, modifierId, "SealHighest") && real.effectivePips.Count(v => v == real.effectivePips.Max()) >= 2);
            mark("v111 additive total = 0", real.additiveTotal100 == 0); mark("v111 additive total >= 1000 (x11 or more)", real.additiveTotal100 >= 1000);
            mark("v111 colour level 12 scored", real.colorId != null && real.colorHandMult100 > 0 && real.colorHandMult100 == cfg.Color(real.colorId).baseAdd100 + 12 * cfg.Color(real.colorId).addPerLevel100);   // p1.1.5: a hand term
            mark("v111 hand level 12 held", st.handLevels.Any(x => x.level == 12));
            mark("v111 growth: catch-up > 0 on a live source", live.Any(s => ControllerRules.HasGrowth(s.abilityId) && s.state.growthCatchup > 0));
            mark("v111 growth: odd grown part read at half (floor)", half && live.Any(s => ControllerRules.HasGrowth(s.abilityId) && s.state.growth % 2 == 1));
            mark("v111 growth: multiplier card as a factor", real.multiplierFactors.Any(f => ControllerRules.IsGrowthMultiplier(f.abilityId)));
            mark("v111 growth: base card as a base add", real.controllerBaseAdds.Any(a => ControllerRules.IsGrowthBase(a.abilityId)));
            mark("v111 growth: additive card as an entry", real.additiveEntries.Any(e => e.kind == "controller" && ControllerRules.IsGrowthAdditive(e.abilityId)));
            mark("v111 C49 with a 5 (adds only)", real.additiveEntries.Any(e => e.abilityId == "C49")); mark("v111 C49 without a 5 (x1/2 per source)", real.multiplierFactors.Any(f => f.abilityId == "C49"));
            mark("v111 C49 two or more halving sources", real.multiplierFactors.Count(f => f.abilityId == "C49") >= 2);
            // p1.1.5: C103 has three tiers (<= 3, 4, 5 permanent dice); the factor is listed whatever its value.
            mark("v111 C103 strict (<= 3 permanent dice)", real.multiplierFactors.Any(f => f.abilityId == "C103") && b.permDice <= cfg.Controller("C103").parameters.strictMaxOwnedPermanentDice);
            mark("v111 C103 middle (4 permanent dice)", real.multiplierFactors.Any(f => f.abilityId == "C103") && b.permDice == cfg.Controller("C103").parameters.maxOwnedPermanentDice);
            mark("v111 C137 star pip 0 (not drawn)", live.Any(s => s.abilityId == "C137" && s.state.starPip == 0)); mark("v111 C137 matched two or more dice", real.additiveEntries.Any(e => e.abilityId == "C137" && e.amount100 >= 2 * cfg.Controller("C137").parameters.additivePerMatch100));
            mark("v111 C137 sources with different star pips", live.Where(s => s.abilityId == "C137").Select(s => s.state.starPip).Distinct().Count() >= 2);
            mark("v111 C137 only some of its sources triggered", live.Any(s => s.abilityId == "C137" && real.triggeredSourceIds.Contains(s.emitterId)) && live.Any(s => s.abilityId == "C137" && !real.triggeredSourceIds.Contains(s.emitterId)));
            foreach (var s141 in live.Where(s => s.abilityId == "C141")) mark("v111 C141 with " + s141.state.growth + " stages survived", true);
            mark("v111 C155 x2 (four 4s)", real.multiplierFactors.Any(f => f.abilityId == "C155" && f.numerator == "2")); mark("v111 C155 x4 (four 4s and two 1s)", real.multiplierFactors.Any(f => f.abilityId == "C155" && f.numerator == "4"));
            bool has156 = live.Any(s => s.abilityId == "C156");
            mark("v111 C156 triggered", real.triggeredControllerIds.Contains("C156")); mark("v111 C156 present, not triggered", has156 && !real.triggeredControllerIds.Contains("C156"));
            mark("v111 C156 on the line: 2 x score = target (no)", has156 && 2 * stageBefore == stageTarget); mark("v111 C156 one below the line: 2 x score = target - 1 (yes)", has156 && 2 * stageBefore == stageTarget - 1);
            mark("v111 C156 one above the line: 2 x score = target + 1 (no)", has156 && 2 * stageBefore == stageTarget + 1);
            mark("v111 C19 minimum pip 1", real.additiveEntries.Any(e => e.abilityId == "C19" && e.amount100 == cfg.Controller("C19").parameters.minOneAdd100)); mark("v111 C19 minimum pip 2", real.additiveEntries.Any(e => e.abilityId == "C19" && e.amount100 == cfg.Controller("C19").parameters.minTwoAdd100));
            mark("v111 C91 zigzag of five or more dice", real.triggeredControllerIds.Contains("C91") && cnt >= 5);
            mark("v111 cultivation card rides free (slot count)", ControllerRules.FreeCultivationInstanceId(st.controllers, cfg) != null);
            mark("v111 key ring in the inventory", st.inventory.Any(x => x.contentId == "I13")); mark("v111 glass risk listed", real.afterScorePlan.glassRiskDieIds.Length > 0);
            mark("v111 growth plan: C54 halve", real.afterScorePlan.growthChanges.Any(g => g.halve));
            // p1.1.5 (docs/specs/v115/RULES_DELTA.md): every line "v115 ..." must be exercised at least once (checked with the gaps).
            {
                var scat = cfg.Hand("scatter"); bool noRed = ControllerRules.ModifierHas(cfg, modifierId, "NoRed"), noBlue = ControllerRules.ModifierHas(cfg, modifierId, "NoBlue");
                bool baseHalfFx = ControllerRules.ModifierHas(cfg, modifierId, "BaseAddHalf"), multHalfFx = ControllerRules.ModifierHas(cfg, modifierId, "MultiplierHalf");
                Func<string, bool> trig5 = id => real.triggeredControllerIds.Contains(id);
                Func<string, bool> factor5 = id => real.multiplierFactors.Any(f => f.abilityId == id);
                Func<string, bool> rt5 = id => real.retriggerEntries.Any(e => e.abilityId == id);
                var pipCounts = real.effectivePips.GroupBy(v => v).Select(g => g.Count()).ToArray();
                // 2.1 / 2.3 scatter and colour as hand terms
                mark("v115 scatter primary hand, level above 0", real.primaryHandId == "scatter" && real.scatterMult100 > scat.baseMult100);
                mark("v115 scatter primary hand, level 0", real.primaryHandId == "scatter" && real.scatterMult100 == scat.baseMult100);
                mark("v115 scatter: C43 triggered by a repeated scatter", trig5("C43") && real.primaryHandId == "scatter");
                mark("v115 colour term in H: all red", real.colorId == "all_red" && real.colorHandMult100 > 0 && !trig5("C18"));
                mark("v115 colour term in H: all blue", real.colorId == "all_blue" && real.colorHandMult100 > 0 && !trig5("C18"));
                mark("v115 colour term in H: C18 counts both colours", trig5("C18") && !noRed && !noBlue && real.colorHandMult100 > 0);
                mark("v115 colour term in H: C18 with one colour cancelled", trig5("C18") && (noRed || noBlue) && real.colorHandMult100 > 0);
                mark("v115 colour term cancelled by NoRed / NoBlue", real.colorId != null && real.colorHandMult100 == 0);
                mark("v115 no colour entry in the additive zone", real.colorAdd100 == 0 && !real.additiveEntries.Any(e => e.kind == "color"));
                // 3.1 stacked C29 (1, 2, 3 and 4+ sources): a straight that only the stacking makes one
                int k29 = sources.Count(s => s.abilityId == "C29");
                Func<int, int> req = k => HandEvaluator.RequiredStraightLength(cfg, k);
                for (int k = 1; k <= 3; k++) mark("v115 C29 x" + k + ": straight shorter than " + req(k - 1) + " pips", k29 == k && real.straightRunLength >= req(k) && real.straightRunLength < req(k - 1) && trig5("C29"));
                mark("v115 C29 x4 or more: the floor (" + req(4) + ")", k29 >= 4 && real.straightRequiredLength == req(4));
                // 5 C159, C160
                mark("v115 C159 factor, run = required", factor5("C159") && real.straightRunLength == real.straightRequiredLength);
                mark("v115 C159 factor, run longer than required", factor5("C159") && real.straightRunLength > real.straightRequiredLength);
                mark("v115 C159 two sources (a mimic or C41 copy)", real.multiplierFactors.Count(f => f.abilityId == "C159") >= 2);
                mark("v115 C160 base add", real.retriggerBaseAdd > 0);
                mark("v115 C160 held, no retrigger event (adds 0)", trig5("C160") && real.retriggerEvents == 0);
                // 4.4 / 4.5 the new retrigger sources
                foreach (string id in new[] { "C03", "C20", "C80", "C92", "C106", "C137", "C147" }) mark("v115 retrigger source " + id, rt5(id));
                mark("v115 retrigger source C109 on an even count", rt5("C109") && cnt % 2 == 0);
                mark("v115 retrigger source C109 on one die", rt5("C109") && cnt == 1);
                var q147 = cfg.Controller("C147").parameters;
                mark("v115 retrigger source C147 capped", real.retriggerEntries.Any(e => e.abilityId == "C147" && e.count == q147.maxRetriggers) && poolN * q147.retriggersPerPoolDie > q147.maxRetriggers);
                mark("v115 C68 on the first submission (not the last)", rt5("C68") && snap.submissionOrdinalBefore == 0 && snap.submissionsRemainingBefore != 1);
                mark("v115 C65 three retriggers", real.retriggerEntries.Any(e => e.abilityId == "C65" && e.count == 3));
                mark("v115 C66 retriggers a 3 / C67 a 2 or 4", real.retriggerEntries.Any(e => (e.abilityId == "C66" && real.effectivePips[e.dieIndex] == 3) || (e.abilityId == "C67" && real.effectivePips[e.dieIndex] != 6)));
                // 4.1 exact counts, 4.2 C86 / C103
                mark("v115 C84 exactly two beside a larger group", trig5("C84") && pipCounts.Max() > 2);
                mark("v115 C84 held, a four and no pip exactly twice", live.Any(s => s.abilityId == "C84") && !trig5("C84") && pipCounts.Max() >= 4);
                mark("v115 C85 exactly three in a full house", trig5("C85") && pipCounts.Contains(2));
                mark("v115 C85 held, a four and no pip exactly three times", live.Any(s => s.abilityId == "C85") && !trig5("C85") && pipCounts.Max() >= 4);
                mark("v115 C86 power (three or more pair kinds)", factor5("C86") && real.pairKinds >= 3);
                mark("v115 C103 third tier (5 permanent dice)", factor5("C103") && b.permDice == cfg.Controller("C103").parameters.looseMaxOwnedPermanentDice && b.permDice > cfg.Controller("C103").parameters.maxOwnedPermanentDice);
                mark("v115 C74 adds and multiplies", factor5("C74") && real.additiveEntries.Any(e => e.abilityId == "C74"));
                mark("v115 C82 / C149 / C142 factor", factor5("C82") || factor5("C149") || factor5("C142"));
                mark("v115 C81 on a single die", trig5("C81") && cnt == 1);
                mark("v115 C06 base add", trig5("C06"));   // p1.2.0: on the first die of each pip (see the v120 lines)
                // 6.1 each growth kind's value in a score
                Func<AbilitySource, bool> grown = s => s.state.growth > 0 && real.triggeredSourceIds.Contains(s.emitterId);
                mark("v115 growth: hand-add value in H (grown)", real.handMultAdd100 > 0 && live.Any(s => ControllerRules.IsGrowthHandAdd(s.abilityId) && grown(s)));
                foreach (string id in new[] { "C11", "C81", "C83", "C84", "C85" }) mark("v115 growth: hand-add " + id + " grown", live.Any(s => s.abilityId == id && grown(s)) && real.handMultAdd100 > 0);
                mark("v115 growth: conditional-additive value in A (grown)", real.additiveEntries.Any(e => ControllerRules.IsGrowthConditionalAdditive(e.abilityId) && live.Any(s => s.emitterId == e.emitterId && s.state.growth > 0)));
                foreach (string id in new[] { "C08", "C14", "C18", "C28", "C40", "C75", "C77", "C102", "C144", "C148", "C153", "C156", "C161" })
                    mark("v115 growth: conditional-additive " + id + " grown", real.additiveEntries.Any(e => e.abilityId == id && live.Any(s => s.emitterId == e.emitterId && s.state.growth > 0)));
                mark("v115 growth: C135 base add with a grown value", real.controllerBaseAdds.Any(a => a.abilityId == "C135") && live.Any(s => s.abilityId == "C135" && grown(s)));
                mark("v115 growth: a mimic copies a new-kind growth card", sources.Any(s => s.emitterDefinitionId == "C41" && s.abilityId != null && ControllerRules.IsUncaughtGrowth(s.abilityId) && real.triggeredSourceIds.Contains(s.emitterId)));
                mark("v115 growth: GrowthHalf halves a new-kind grown part", half && live.Any(s => ControllerRules.IsUncaughtGrowth(s.abilityId) && s.state.growth % 2 == 1 && real.triggeredSourceIds.Contains(s.emitterId)));
                // 4.7 per-die adds (from the step-by-step explanation of the real breakdown) and the boss halvings
                var trace = real.triggeredControllerIds.Any(id => id == "C34" || id == "C35" || id == "C24") ? ScoreExplanation.Build(snap, real, cfg) : null;
                foreach (string id in new[] { "C34", "C35", "C24" }) mark("v115 per-die add " + id, trace != null && trace.dice.Any(d => d.steps.Any(x => x.kind == "contribution" && x.sourceId == id)));
                mark("v115 per-die add halved under BaseAddHalf (C34 / C35 / C24)", baseHalfFx && trace != null && trace.dice.Any(d => d.steps.Any(x => x.kind == "contribution" && (x.sourceId == "C34" || x.sourceId == "C35" || x.sourceId == "C24"))));
                mark("v115 BaseAddHalf with C160", baseHalfFx && real.retriggerBaseAdd > 0);
                mark("v115 MultiplierHalf with C159", multHalfFx && factor5("C159"));
            }
            // p1.1.6 (docs/specs/v116/RULES_DELTA.md 2, 6, 7, 11): every line "v116 ..." must be exercised at least once.
            {
                var dia = live.Where(s => s.star == 2).ToArray(); var uniq = cfg.shop.uniqueControllerIds;
                Func<AbilitySource, bool> hitS = s => real.triggeredSourceIds.Contains(s.emitterId);
                Func<string, bool> isDia = emitterId => dia.Any(s => s.emitterId == emitterId);
                Func<string, bool> dT = id => dia.Any(s => s.abilityId == id && hitS(s));
                Func<string, bool> dHeld = id => dia.Any(s => s.abilityId == id);
                Func<string, int, bool> f6 = (id, star) => real.multiplierFactors.Any(f => f.abilityId == id && live.Any(s => s.emitterId == f.emitterId && s.star == star));
                Func<string, bool> addD = id => real.additiveEntries.Any(e => e.kind == "controller" && e.abilityId == id && isDia(e.emitterId));
                Func<string, bool> baseD = id => real.controllerBaseAdds.Any(a => a.abilityId == id && isDia(a.emitterId));
                bool baseHalf6 = ControllerRules.ModifierHas(cfg, modifierId, "BaseAddHalf"), multHalf6 = ControllerRules.ModifierHas(cfg, modifierId, "MultiplierHalf"), silence6 = ControllerRules.ModifierHas(cfg, modifierId, "EnchantSilence"), flip6 = ControllerRules.ModifierHas(cfg, modifierId, "PipFlip");
                var byId = snap.equippedControllers.ToDictionary(c => c.instanceId, StringComparer.Ordinal);
                // The per-die steps of the real breakdown (only built when a diamond source is there).
                var trace6 = dia.Length > 0 ? ScoreExplanation.Build(snap, real, cfg) : null;
                Func<string, bool> dieAdd = id => trace6 != null && trace6.dice.Any(d => d.steps.Any(x => x.kind == "contribution" && x.sourceId == id && isDia(x.emitterId)));
                Func<string, bool> dieMul = id => trace6 != null && trace6.dice.Any(d => d.steps.Any(x => x.kind == "controller_die" && x.sourceId == id && isDia(x.emitterId)));
                // 2.2 one source that reads the diamond parameters
                mark("v116 diamond source triggered", dia.Any(hitS));
                mark("v116 diamond of a non-unique card triggered", dia.Any(s => hitS(s) && !uniq.Contains(s.abilityId)));
                mark("v116 diamond of a unique card triggered", dia.Any(s => hitS(s) && uniq.Contains(s.abilityId)));
                mark("v116 7-d: one card as a diamond and as a one-star source, both triggered", live.GroupBy(s => s.abilityId).Any(g => g.Any(s => s.star == 2 && hitS(s)) && g.Any(s => s.star == 1 && hitS(s))));
                mark("v116 A: diamond fixed additive bonus", real.additiveEntries.Any(e => e.kind == "controller" && isDia(e.emitterId) && P.FixedAdd.Contains(Num(e.abilityId)) && e.amount100 == cfg.Controller(e.abilityId).ParametersFor(2).additiveBonus100));
                mark("v116 A: diamond per-die add", trace6 != null && trace6.dice.Any(d => d.steps.Any(x => x.kind == "contribution" && isDia(x.emitterId))));
                mark("v116 A: diamond whole-hand base add", real.controllerBaseAdds.Any(a => isDia(a.emitterId) && !ControllerRules.HasGrowth(a.abilityId)));
                foreach (string id in new[] { "C27", "C44", "C48", "C50" }) mark("v116 A: diamond counted base add " + id, id == "C27" || id == "C50" ? dieAdd(id) : dT(id) && (id == "C44" ? BigInteger.Parse(real.walletBaseAdd) > 0 : real.emptySlotBaseAdd > 0));   // p1.2.0: C27 and C50 lie on dice
                foreach (string id in new[] { "C19", "C47", "C49", "C63", "C139", "C147", "C150", "C151", "C152" }) mark("v116 A: diamond counted bonus " + id, addD(id));
                mark("v116 B: diamond retrigger entry", real.retriggerEntries.Any(e => isDia(e.emitterId)));
                foreach (string id in new[] { "C03", "C20", "C64", "C65", "C66", "C67", "C68", "C69", "C80", "C92", "C106", "C109", "C137", "C142", "C143", "C147" })
                    mark("v116 B: diamond retrigger source " + id, real.retriggerEntries.Any(e => e.abilityId == id && isDia(e.emitterId)));
                mark("v116 B: diamond C109 on an even count", real.retriggerEntries.Any(e => e.abilityId == "C109" && isDia(e.emitterId)) && cnt % 2 == 0);
                mark("v116 B: diamond C147 capped", real.retriggerEntries.Any(e => e.abilityId == "C147" && isDia(e.emitterId) && e.count == cfg.Controller("C147").ParametersFor(2).maxRetriggers));
                mark("v116 B: diamond and one-star retrigger sources of one card", real.retriggerEntries.GroupBy(e => e.abilityId).Any(g => g.Any(e => isDia(e.emitterId)) && g.Any(e => !isDia(e.emitterId))));
                mark("v116 U: diamond fixed factor", real.multiplierFactors.Any(f => isDia(f.emitterId) && P.FixedMul.Contains(Num(f.abilityId))));
                foreach (int a in P.FixedMul) mark("v116 U: diamond factor " + Params.Cid(a), f6(Params.Cid(a), 2));
                foreach (string id in new[] { "C47", "C71", "C86", "C87", "C89", "C103", "C151", "C155", "C157", "C158", "C159", "C53" }) mark("v116 U: diamond factor " + id, f6(id, 2));
                mark("v116 C49 diamond without a 5 (one halving)", f6("C49", 2));
                mark("v116 C155 diamond stronger tier", dT("C155") && real.effectivePips.Count(v => v == 1) >= cfg.Controller("C155").parameters.minOnes);
                mark("v116 C103 diamond strict tier", dT("C103") && b.permDice <= cfg.Controller("C103").parameters.strictMaxOwnedPermanentDice);
                mark("v116 C74 diamond adds and multiplies", f6("C74", 2) && addD("C74"));
                // 2.3 growth readings, 2.4 the boss halvings
                mark("v116 growth: diamond additive card (4x)", real.additiveEntries.Any(e => ControllerRules.IsGrowthAdditive(e.abilityId) && isDia(e.emitterId)));
                mark("v116 growth: diamond conditional-additive card (4x)", real.additiveEntries.Any(e => ControllerRules.IsGrowthConditionalAdditive(e.abilityId) && isDia(e.emitterId)));
                mark("v116 growth: diamond base card (4x)", real.controllerBaseAdds.Any(a => ControllerRules.IsGrowthBase(a.abilityId) && isDia(a.emitterId)));
                mark("v116 growth: diamond hand-add card (4x)", real.handMultAdd100 > 0 && dia.Any(s => ControllerRules.IsGrowthHandAdd(s.abilityId) && hitS(s)));
                mark("v116 growth: diamond card with a grown part and a catch-up", dia.Any(s => ControllerRules.HasGrowth(s.abilityId) && s.state.growth > 0 && s.state.growthCatchup > 0 && hitS(s)));
                mark("v116 growth: diamond C135 base add", baseD("C135"));
                mark("v116 growth: diamond C148 (per-roll bonus and growth)", addD("C148"));
                foreach (string id in new[] { "C54", "C58", "C100", "C125" }) mark("v116 growth: diamond multiplier " + id + " (1 + 1.5 x excess)", f6(id, 2));
                mark("v116 growth: GrowthHalf, diamond with an odd grown part (halved, then 4x)", half && dia.Any(s => ControllerRules.HasGrowth(s.abilityId) && !ControllerRules.IsGrowthMultiplier(s.abilityId) && s.state.growth % 2 == 1 && hitS(s)));
                mark("v116 growth: GrowthHalf, diamond growth multiplier", half && dia.Any(s => ControllerRules.IsGrowthMultiplier(s.abilityId) && s.state.growth > 0 && hitS(s)));
                mark("v116 growth: one-star and diamond sources of one growth card", live.Where(s => ControllerRules.HasGrowth(s.abilityId) && hitS(s)).GroupBy(s => s.abilityId).Any(g => g.Select(s => s.star).Distinct().Count() == 2));
                mark("v116 C141 diamond", addD("C141"));
                mark("v116 MultiplierHalf halves a diamond factor", multHalf6 && real.multiplierFactors.Any(f => isDia(f.emitterId) && BigInteger.Parse(f.numerator) > BigInteger.Parse(f.denominator)));
                mark("v116 MultiplierHalf with a diamond growth multiplier", multHalf6 && real.multiplierFactors.Any(f => isDia(f.emitterId) && ControllerRules.IsGrowthMultiplier(f.abilityId)));
                mark("v116 BaseAddHalf with a diamond whole-hand base add", baseHalf6 && real.controllerBaseAdds.Any(a => isDia(a.emitterId)));
                mark("v116 BaseAddHalf with a diamond per-die add", baseHalf6 && trace6 != null && trace6.dice.Any(d => d.steps.Any(x => x.kind == "contribution" && isDia(x.emitterId))));
                mark("v116 BaseAddHalf with a diamond counted add or C160", baseHalf6 && ((dT("C48") && real.emptySlotBaseAdd > 0) || (dT("C160") && real.retriggerBaseAdd > 0)));
                mark("v116 C160 diamond base add", dT("C160") && real.retriggerBaseAdd > 0);
                // 2.5 the mimic
                var mim = live.Where(s => s.emitterDefinitionId == "C41").ToArray();
                mark("v116 mimic: one-star mimic of a diamond reads one star (2.5-a)", mim.Any(s => s.star == 1 && byId[s.stateOwnerId].star == 2 && hitS(s)));
                mark("v116 mimic: diamond mimic of a diamond reads the diamond (2.5-b)", mim.Any(s => s.star == 2 && hitS(s)));
                mark("v116 mimic: diamond mimic of a one-star card", mim.Any(s => byId[s.emitterId].star == 2 && byId[s.stateOwnerId].star == 1 && hitS(s)));
                mark("v116 mimic: a chain with a one-star mimic in it ends at a diamond (2.5-c)", mim.Any(s => byId[s.emitterId].star == 2 && byId[s.stateOwnerId].star == 2 && s.star == 1));
                mark("v116 mimic: one-star mimic of a diamond growth card", mim.Any(s => s.star == 1 && byId[s.stateOwnerId].star == 2 && ControllerRules.HasGrowth(s.abilityId) && hitS(s)));
                mark("v116 mimic: diamond mimic of a diamond growth card", mim.Any(s => s.star == 2 && ControllerRules.HasGrowth(s.abilityId) && hitS(s)));
                // 2.5-e C53 positions
                var c53 = live.Where(s => s.abilityId == "C53").ToArray();
                Func<AbilitySource, int> posOf = s => choices.First(c => c.ownerInstanceId == s.stateOwnerId).position;
                mark("v116 C53: diamond owner", c53.Any(s => s.star == 2 && s.emitterDefinitionId == "C53"));
                mark("v116 C53: diamond source at position 0 (x1)", c53.Any(s => s.star == 2 && posOf(s) == 0));
                mark("v116 C53: position 0, one owner read at both stars (x1 and x0.5)", c53.GroupBy(s => s.stateOwnerId).Any(g => g.Select(s => s.star).Distinct().Count() == 2 && posOf(g.First()) == 0));
                mark("v116 C53: a choice without a position, diamond source", c53.Any(s => s.star == 2 && posOf(s) < 0));
                mark("v116 C53: MultiplierHalf with a diamond source", multHalf6 && c53.Any(s => s.star == 2));
                // 6.1 C158's cap, 6.2 C151
                int cap158 = cfg.Controller("C158").parameters.maxRepeatedScores;
                mark("v116 C158: more repeated scores than the cap", f6("C158", 1) && real.repeatedScores > cap158 && real.repeatedScoresCounted == cap158);
                mark("v116 C158: exactly the cap", (f6("C158", 1) || f6("C158", 2)) && real.repeatedScores == cap158);
                mark("v116 C158: diamond over the cap", f6("C158", 2) && real.repeatedScores > cap158);
                mark("v116 C158: diamond below the cap", f6("C158", 2) && real.repeatedScores < cap158);
                mark("v116 C158: one-star and diamond sources", f6("C158", 1) && f6("C158", 2));
                mark("v116 C151: one-star factor with empty slots", f6("C151", 1));
                mark("v116 C151: diamond bonus and factor", f6("C151", 2) && addD("C151"));
                // 11 enchantment lists
                Func<AbilitySource, bool> scoring = s => s.HasEnchantment("base10") || s.HasEnchantment("mult2");
                mark("v116 enchantments: base10 and mult2 on one triggered source", !silence6 && live.Any(s => hitS(s) && s.HasEnchantment("base10") && s.HasEnchantment("mult2")));
                mark("v116 enchantments: a scoring one that is not the first of the list", !silence6 && live.Any(s => hitS(s) && s.enchantmentIds.Length >= 2 && s.enchantmentIds.Skip(1).Any(x => x == "base10" || x == "mult2")));
                mark("v116 enchantments: three on one card", st.controllers.Any(c => c.Enchantments().Length >= 3));
                mark("v116 enchantments: a list on a triggered diamond", !silence6 && dia.Any(s => hitS(s) && s.enchantmentIds.Length >= 2 && scoring(s)));
                mark("v116 enchantments: a list under EnchantSilence", silence6 && live.Any(s => hitS(s) && s.enchantmentIds.Length >= 2 && scoring(s)));
                mark("v116 enchantments: slotless further down the list", st.controllers.Any(c => (c.extraEnchantmentIds ?? Array.Empty<string>()).Contains("slotless")));
                mark("v116 enchantments: a list on a card that did not trigger", live.Any(s => !hitS(s) && s.enchantmentIds.Length >= 2 && scoring(s)));
                // 7 the X-class cards whose diamond scores or triggers differently
                var cols = real.effectiveColors; bool innerSpread = Enumerable.Range(1, Math.Max(0, cnt - 2)).Any(i => cols[i] == "blue" && cols[i - 1] == "red" && cols[i + 1] == "red");
                mark("v116 C07 diamond on three or more dice", dT("C07") && cnt >= 3);
                mark("v116 C07 diamond and one-star, three dice (only the diamond)", dT("C07") && cnt >= 3 && live.Any(s => s.abilityId == "C07" && s.star == 1 && !hitS(s)));
                mark("v116 C15 diamond on an end die only", dT("C15") && !innerSpread);
                mark("v116 C15 diamond and one-star, only the diamond", dT("C15") && live.Any(s => s.abilityId == "C15" && s.star == 1 && !hitS(s)));
                mark("v116 C21 diamond per-die add", dieAdd("C21")); mark("v116 C22 diamond per-die add", dieAdd("C22"));
                mark("v116 C21 / C22 one-star never triggers", live.Any(s => (s.abilityId == "C21" || s.abilityId == "C22") && s.star == 1 && !hitS(s)));
                mark("v116 C26 diamond on two dice", dT("C26") && cnt == 2);
                mark("v116 C26 diamond held, three or more dice (no)", dHeld("C26") && !dT("C26") && cnt >= 3);
                mark("v116 C12 diamond per-die add", dieAdd("C12")); mark("v116 C12 diamond per-die add under PipFlip", flip6 && dieAdd("C12"));
                mark("v116 C12 diamond: an even die gets nothing", dHeld("C12") && trace6 != null && trace6.dice.Any(d => !d.steps.Any(x => x.kind == "contribution" && x.sourceId == "C12") && !d.steps.Any(x => x.kind == "sealed")));
                mark("v116 C124 diamond per-die add at the top weight", dieAdd("C124"));
                mark("v116 C124 diamond held, face below the top weight", dHeld("C124") && sub.Any(d => DieFacts.Face(d).baseWeight < cfg.maxFaceWeight));
                mark("v116 C94 diamond per-die add (4x the opposite pip)", dieAdd("C94"));
                mark("v116 C94 diamond with C158 (four per unsealed die)", dT("C94") && (f6("C158", 1) || f6("C158", 2)));
                mark("v116 C45 diamond die factor", dieMul("C45")); mark("v116 C93 diamond die factor", dieMul("C93"));
                mark("v116 C45 one-star and diamond on the same die", trace6 != null && trace6.dice.Any(d => d.steps.Any(x => x.kind == "controller_die" && x.sourceId == "C45" && isDia(x.emitterId)) && d.steps.Any(x => x.kind == "controller_die" && x.sourceId == "C45" && !isDia(x.emitterId))));
                int one29 = live.Count(s => s.abilityId == "C29" && s.star == 1), two29 = live.Count(s => s.abilityId == "C29" && s.star == 2);
                mark("v116 C29 diamond: +3.00 on a straight", addD("C29"));
                mark("v116 C29 diamond: a straight only its reduction makes", two29 > 0 && real.triggeredControllerIds.Contains("C29") && real.straightRunLength < HandEvaluator.RequiredStraightLength(cfg, one29 + two29));
                mark("v116 C29 diamond with a one-star C29", two29 > 0 && one29 > 0 && real.triggeredControllerIds.Contains("C29"));
                mark("v116 C29 one-star: no additive entry", one29 > 0 && real.triggeredControllerIds.Contains("C29") && !real.additiveEntries.Any(e => e.abilityId == "C29" && !isDia(e.emitterId)));
                mark("v116 C73 diamond bonus per pool red die", addD("C73"));
                mark("v116 C126 diamond base add per pool die", baseD("C126"));
                bool d146 = dHeld("C146"), o146 = live.Any(s => s.abilityId == "C146" && s.star == 1), d25 = dHeld("C25");
                mark("v116 C146 diamond: red group +2", d146 && !d25 && real.redBonusCount == 2);
                mark("v116 C146 diamond with a one-star C146 (the largest, not the sum)", d146 && o146 && !d25 && real.redBonusCount == 2);
                mark("v116 C25 diamond: red group +1", d25 && !d146 && !o146 && real.redBonusCount == 1);
                mark("v116 C25 diamond with a one-star C146 (+2)", d25 && o146 && !d146 && real.redBonusCount == 2);
                mark("v116 C25 diamond with a diamond C146 (+3)", d25 && d146 && real.redBonusCount == 3);
                mark("v116 C137 diamond: bonus per match", addD("C137"));
                mark("v116 C137 one-star and diamond sources triggered", real.additiveEntries.Any(e => e.abilityId == "C137" && isDia(e.emitterId)) && real.additiveEntries.Any(e => e.abilityId == "C137" && !isDia(e.emitterId)));
                mark("v116 C138 one-star and diamond sources triggered", f6("C138", 1) && f6("C138", 2));
                mark("v116 C138 diamond: fewer sources triggered than held", dHeld("C138") && live.Count(s => s.abilityId == "C138") > real.multiplierFactors.Count(f => f.abilityId == "C138"));
                mark("v116 C01 / C43 diamond in the after-score plan", (dT("C01") && real.afterScorePlan.earnedGold >= cfg.Controller("C01").ParametersFor(2).goldPerValidSubmission) || (dT("C43") && real.afterScorePlan.upgradeRequested >= cfg.Controller("C43").ParametersFor(2).levelAddPerSource));
                // p1.1.6 W5C (RULES_DELTA 11-b, 11-d, 11-f): two to five enchantments on one card, as endless mode allows them. A
                // scoring card may carry all five kinds, a card that does not score (enchantRules.nonSubmitControllerIds) three.
                var noScore = cfg.enchantRules.nonSubmitControllerIds; Func<AbilitySource, int> nE = s => s.enchantmentIds?.Length ?? 0;
                for (int k = 2; k <= 5; k++) { int kk = k; mark("v116 endless enchantments: " + k + " on a triggered scoring card", !silence6 && live.Any(s => hitS(s) && nE(s) == kk && scoring(s) && !noScore.Contains(s.emitterDefinitionId))); }
                for (int k = 2; k <= 3; k++) { int kk = k; mark("v116 endless enchantments: " + k + " on a card that does not score", st.controllers.Any(c => c.alive && noScore.Contains(c.definitionId) && c.definitionId != "C41" && c.Enchantments().Length == kk && !disabled.Contains(c.instanceId))); }
                mark("v116 endless enchantments: C34 / C35 triggered with two or three (no scoring kind)", live.Any(s => hitS(s) && (s.abilityId == "C34" || s.abilityId == "C35") && s.emitterDefinitionId == s.abilityId && nE(s) >= 2));
                mark("v116 endless enchantments: base10 or mult2 at place 3 to 5 of a triggered source", !silence6 && live.Any(s => hitS(s) && nE(s) >= 3 && s.enchantmentIds.Skip(2).Any(x => x == "base10" || x == "mult2")));
                mark("v116 endless enchantments: both scoring kinds on a triggered source with four or five", !silence6 && live.Any(s => hitS(s) && nE(s) >= 4 && s.HasEnchantment("base10") && s.HasEnchantment("mult2")));
                mark("v116 endless enchantments: four or five on a triggered diamond", !silence6 && dia.Any(s => hitS(s) && nE(s) >= 4 && scoring(s)));
                mark("v116 endless enchantments: four or five under EnchantSilence", silence6 && live.Any(s => hitS(s) && nE(s) >= 4 && scoring(s)));
                mark("v116 endless enchantments: four or five on a source that did not trigger", live.Any(s => !hitS(s) && nE(s) >= 4 && scoring(s)));
                mark("v116 endless enchantments: four or five on a disabled card", st.controllers.Any(c => disabled.Contains(c.instanceId) && c.Enchantments().Length >= 4 && c.Enchantments().Any(x => x == "base10" || x == "mult2")));
                mark("v116 endless enchantments: a triggered mimic of a card with four or five (copies none, 11-f)", mim.Any(s => hitS(s) && s.stateOwnerId != s.emitterId && byId[s.stateOwnerId].Enchantments().Length >= 4));
                mark("v116 endless enchantments: slotless at place 3 to 5 with C151 / C48 triggered", st.controllers.Any(c => Array.IndexOf(c.Enchantments(), "slotless") >= 2) && live.Any(s => (s.abilityId == "C151" || s.abilityId == "C48") && hitS(s)));
            }
            // p1.1.6 W5B (RULES_DELTA 9): the starting sets. Every line "v116 set ..." must be exercised at least once (the lines
            // are registered for every set the configuration lists, so a set that is never drawn shows up as a gap).
            {
                var setSub = Enumerable.Range(0, cnt).Where(i => order[i] < setDiceN).ToArray();   // submitted dice that are the set's printed dice
                Func<string, bool> fac = id => real.multiplierFactors.Any(f => f.abilityId == id);
                foreach (var s9 in startSets)
                {
                    bool on = s9 == set; string p = "v116 set " + s9.id + ": ";
                    mark(p + "a case with its printed dice, one of them submitted", on && setSub.Length > 0);
                    mark(p + "all " + s9.dice.Length + " printed dice in the case", on && setDiceN == s9.dice.Length);
                    // red, ladder, gold: a face unlike the standard die's face with the same id
                    if (s9.dice.Any(d => d.faces.Select((f, k) => faceText(f) != standardFace[kindOfPrinted(d).FaceId(k + 1)]).Any(x => x)))
                        mark(p + "a submitted face unlike the standard die's", on && setSub.Any(i => printedFace(s9.dice[order[i]], sub[i].faceId) != standardFace[sub[i].faceId]));
                    // ladder: dice whose opposite faces do not add up to 7 (F01 / F06 of 1-1-1-2-2-2 read 1 and 2)
                    if (s9.dice.Any(d => Enumerable.Range(0, d.faces.Length).Any(k => d.faces[k].pipValue + d.faces[d.faces.Length - 1 - k].pipValue != cfg.minPipValue + kindOfPrinted(d).maxPip)))
                        mark(p + "a submitted die whose opposite pip is not 7 minus its pip", on && setSub.Any(i => DieFacts.OppositePip(sub[i], cfg) + sub[i].currentPip != cfg.minPipValue + cfg.MaxPipOfFace(sub[i].faceId)));
                    // a set with a starting colour level (none in p1.1.7): that level, and above it
                    foreach (var hl in st.colorLevels.Select(x => x.handId).Distinct())
                    {
                        int from = cfg.StartingColorLevel(s9, hl); if (from == 0) continue;
                        int lv = st.colorLevels.First(x => x.handId == hl).level;
                        mark(p + hl + " scored at its starting level " + from, on && real.colorId == hl && real.colorHandMult100 > 0 && lv == from);
                        mark(p + hl + " scored above its starting level", on && real.colorId == hl && real.colorHandMult100 > 0 && lv > from);
                        mark(p + hl + " scored with the set's dice alone", on && real.colorId == hl && real.colorHandMult100 > 0 && setSub.Length == cnt);
                    }
                    // a set with a starting card (none in p1.1.7): it acting beside the set's dice
                    foreach (string id in s9.startControllerIds) mark(p + "its starting card " + id + " triggered beside its dice", on && startCards.Count > 0 && setSub.Length > 0 && real.triggeredControllerIds.Contains(id));
                    // a set with more rolls (none in p1.1.7): rolls left beyond the standard budget
                    if (s9.rollsPerHandDelta > 0) mark(p + (cfg.totalRollsPerHand + s9.rollsPerHandDelta) + " rolls left (beyond the standard budget)", on && rolls == cfg.totalRollsPerHand + s9.rollsPerHandDelta);
                    // elite (3): C157 reads the set's permanent dice against the configured 5 (9.1-f), C103 its tiers
                    if (s9.dice.Length != cfg.initialDiceCount)
                    {
                        mark(p + "C157 with the set's " + s9.dice.Length + " permanent dice", on && b.permDice == s9.dice.Length && fac("C157"));
                        mark(p + "C103 held with the set's " + s9.dice.Length + " permanent dice", on && b.permDice == s9.dice.Length && live.Any(s => s.abilityId == "C103"));
                    }
                    // red, elite, gold, oct: the slot cap (6), C151 reading the empty slots of it
                    if (s9.maxOrdinaryControllerSlots != cfg.maxOrdinaryControllerSlots)
                    {
                        mark(p + "at its slot cap " + s9.maxOrdinaryControllerSlots, on && st.controllerSlots == s9.maxOrdinaryControllerSlots);
                        mark(p + "C151 at its slot cap " + s9.maxOrdinaryControllerSlots, on && st.controllerSlots == s9.maxOrdinaryControllerSlots && fac("C151"));
                    }
                }
            }
            // p1.1.7 (docs/specs/v117/RULES_DELTA.md 2, 3): every line "v117 ..." must be exercised at least once.
            {
                bool flip7 = ControllerRules.ModifierHas(cfg, modifierId, "PipFlip"), mult7 = ControllerRules.ModifierHas(cfg, modifierId, "MultiplierHalf");
                bool[] is8 = sub.Select(d => cfg.MaxPipOfFace(d.faceId) == 8).ToArray(); int[] eff = real.effectivePips; var shown = new HashSet<int>(eff);
                Func<int, bool> runEndsAt = top => real.straightRunLength >= real.straightRequiredLength && !shown.Contains(top + 1) && Enumerable.Range(top - real.straightRequiredLength + 1, real.straightRequiredLength).All(shown.Contains);
                Func<string, bool> t7 = id => real.triggeredControllerIds.Contains(id);
                mark("v117 d8: an eight-sided die submitted", is8.Any(x => x)); mark("v117 d8: both kinds in one submission", is8.Any(x => x) && is8.Any(x => !x));
                mark("v117 d8: only eight-sided dice, three or more", is8.All(x => x) && cnt >= 3); mark("v117 d8: an eight-sided die in the pool", pool.Any(d => cfg.MaxPipOfFace(d.faceId) == 8));
                mark("v117 d8: a 7 submitted", eff.Contains(7)); mark("v117 d8: an 8 submitted", eff.Contains(8));
                mark("v117 d8: a straight that ends at 7", runEndsAt(7)); mark("v117 d8: a straight that ends at 8", runEndsAt(8));
                mark("v117 d8: a run of seven or eight pips", real.straightRunLength >= 7);
                mark("v117 d8: a group of three or more 7s or 8s", eff.Count(v => v == 7) >= 3 || eff.Count(v => v == 8) >= 3);
                mark("v117 d8: a red group of 7s with a factor", real.redValue == 7 && real.redCount >= 2 && real.redMult100 > 100);
                mark("v117 d8: C12 turns a 7 into an 8", !flip7 && t7("C12") && sub.Where((d, i) => d.currentPip == 7 && eff[i] == 8).Any());
                mark("v117 d8: PipFlip reads 9 minus the pip", flip7 && !t7("C12") && sub.Where((d, i) => is8[i] && eff[i] == 9 - d.currentPip).Any());
                mark("v117 d8: PipFlip on both kinds in one submission", flip7 && is8.Any(x => x) && is8.Any(x => !x));
                mark("v117 d8: C137 star pip 7 or 8 matched", live.Any(s => s.abilityId == "C137" && s.state.starPip >= 7 && real.triggeredSourceIds.Contains(s.emitterId)));
                mark("v117 d8: C34 with a 7 or an 8", t7("C34") && eff.Any(v => v >= 7)); mark("v117 d8: C40 with a 7 or an 8 among the first three dice", t7("C40") && eff.Take(3).Any(v => v >= 7));
                mark("v117 d8: C94 on an eight-sided die (its opposite face)", t7("C94") && is8.Any(x => x)); mark("v117 d8: C91 / C142 / C159 with a 7 or an 8", (t7("C91") || t7("C142") || t7("C159")) && eff.Any(v => v >= 7));
                bool traitHit = traitSource != null && real.triggeredSourceIds.Contains(ControllerRules.TraitSourceId);
                foreach (string id in traitIds)
                {
                    mark("v117 trait " + id + ": triggered", traitHit && traitSource.abilityId == id);
                    mark("v117 trait " + id + ": held, not triggered", traitSource != null && !traitHit && traitSource.abilityId == id);
                    mark("v117 trait " + id + ": triggered beside the same card", traitHit && traitSource.abilityId == id && live.Any(s => s != traitSource && s.abilityId == id && real.triggeredSourceIds.Contains(s.emitterId)));
                    if (!ControllerRules.HasGrowth(id)) continue;
                    mark("v117 trait " + id + ": triggered with a grown part", traitHit && traitSource.abilityId == id && traitSource.state.growth > 0);
                    mark("v117 trait " + id + ": its grown part halved (GrowthHalf)", traitHit && traitSource.abilityId == id && traitSource.state.growth > 1 && ControllerRules.ModifierHas(cfg, modifierId, "GrowthHalf"));
                }
                foreach (string id in new[] { "C86", "C89", "C103" }) mark("v117 trait " + id + ": its factor halved (MultiplierHalf)", mult7 && real.multiplierFactors.Any(f => f.emitterId == ControllerRules.TraitSourceId && f.abilityId == id));
                mark("v117 trait: the first source of all", traitSource != null && sources[0] == traitSource && sources.Length > 1);
                mark("v117 trait: triggered in a build without a card", traitHit && st.controllers.Count == 0);
                mark("v117 trait: triggered while cards are disabled", traitHit && disabled.Count > 0);
                mark("v117 trait: triggered beside a C41 at the left end", traitHit && st.controllers.Count > 1 && st.controllers[0].definitionId == "C41");
                mark("v117 trait: beside C48 / C151 with empty slots (takes no slot)", traitHit && (t7("C48") || t7("C151")));
                mark("v117 trait: triggered beside C161", traitHit && t7("C161")); mark("v117 trait: with eight-sided dice", traitHit && is8.Any(x => x));
            }
            // p1.2.0 (docs/specs/v12/RULES_DELTA.md 2, 3): every line "v120 ..." must be exercised at least once.
            {
                bool half12 = ControllerRules.ModifierHas(cfg, modifierId, "BaseAddHalf"), mult12 = ControllerRules.ModifierHas(cfg, modifierId, "MultiplierHalf"), noRed12 = ControllerRules.ModifierHas(cfg, modifierId, "NoRed");
                Func<string, bool> t12 = id => real.triggeredControllerIds.Contains(id); Func<string, int> held12 = id => live.Count(s => s.abilityId == id);
                Func<string, bool, bool> rt12 = (id, diamond) => real.retriggerEntries.Any(e => e.abilityId == id && live.Any(s => s.emitterId == e.emitterId && s.star == (diamond ? 2 : 1)));
                foreach (string id in new[] { "C49", "C153", "C91", "C19", "C105", "C148" }) { mark("v120 retrigger source " + id, rt12(id, false)); mark("v120 retrigger source " + id + " diamond", rt12(id, true)); }
                mark("v120 C19: more dice of the lowest pip than it retriggers", rt12("C19", false) && real.effectivePips.Count(v => v == real.effectivePips.Min()) > cfg.Controller("C19").parameters.maxRetriggerDice);
                mark("v120 C91 retriggers an end die", real.retriggerEntries.Any(e => e.abilityId == "C91" && (e.dieIndex == 0 || e.dieIndex == cnt - 1)));
                mark("v120 C91 retriggers an inner die", real.retriggerEntries.Any(e => e.abilityId == "C91" && e.dieIndex > 0 && e.dieIndex < cnt - 1));
                for (int k = 0; k <= 3; k++) { int kk = k; mark("v120 C142 retriggers with " + k + " pips beyond the straight", rt12("C142", false) && real.straightRunLength - real.straightRequiredLength == kk); }
                mark("v120 C142 diamond with pips beyond the straight", rt12("C142", true) && real.straightRunLength > real.straightRequiredLength);
                Func<string, int> fac12 = id => real.multiplierFactors.Count(f => f.abilityId == id);
                for (int k = 5; k <= 8; k++) { int kk = k; mark("v120 C69 factor with a red group of " + k + (k == 8 ? " or more" : ""), fac12("C69") == 1 && (kk == 8 ? real.redCount >= 8 : real.redCount == kk)); }
                mark("v120 C69 held, red group below 5 (no factor)", t12("C69") && real.redCount < 5 && fac12("C69") == 0);
                mark("v120 C146 factor", fac12("C146") == 1); mark("v120 C146 held, red group below 6 (no factor)", t12("C146") && real.redCount < 6 && fac12("C146") == 0);
                foreach (string id in new[] { "C69", "C146" })
                {
                    mark("v120 " + id + ": two or more sources, one factor", held12(id) >= 2 && fac12(id) == 1); mark("v120 " + id + ": factor halved (MultiplierHalf)", mult12 && fac12(id) == 1);
                    mark("v120 " + id + ": factor under NoRed", noRed12 && fac12(id) == 1); mark("v120 " + id + ": the factor of a mimic", real.multiplierFactors.Any(f => f.abilityId == id && live.Any(s => s.emitterId == f.emitterId && s.emitterDefinitionId == "C41")));
                }
                bool last12 = snap.submissionsRemainingBefore == 1;
                mark("v120 C102: C153 acts on the last submission that is not the second", last12 && t12("C102") && t12("C153") && snap.submissionOrdinalBefore != cfg.Controller("C153").parameters.submissionOrdinal);
                mark("v120 C102: C07 acts on the last submission that is not the first", last12 && t12("C102") && t12("C07") && snap.submissionOrdinalBefore != 0);
                mark("v120 C104: C18 acts on uneven colours", t12("C104") && t12("C18") && real.effectiveColors.Count(x => x == "red") * 2 != cnt);
                mark("v120 C63 counts the dice on the table", t12("C63") && cnt + poolN > b.permDice); mark("v120 C63 counts the permanent dice", t12("C63") && cnt + poolN < b.permDice);
                string[] onDie = { "C06", "C27", "C50", "C70", "C76", "C108" };
                if (onDie.Any(t12))
                {
                    var trace12 = ScoreExplanation.Build(snap, real, cfg);
                    foreach (string id in onDie)
                    {
                        Func<int, bool, bool> lies = (i, diamond) => trace12.dice[i].steps.Any(x => x.kind == "contribution" && x.sourceId == id && live.Any(s => s.emitterId == x.emitterId && s.star == (diamond ? 2 : 1)));
                        var at12 = Enumerable.Range(0, cnt).Where(i => lies(i, false) || lies(i, true)).ToArray();
                        mark("v120 " + id + " lies on a die", at12.Any(i => lies(i, false))); mark("v120 " + id + " diamond lies on a die", at12.Any(i => lies(i, true)));
                        mark("v120 " + id + " on a retriggered die", at12.Any(i => real.pipRetriggers[i] > 0)); mark("v120 " + id + " on a glass, C45 or C93 die", at12.Any(i => trace12.dice[i].steps.Any(x => x.kind == "glass" || x.kind == "controller_die")));
                        mark("v120 " + id + " halved (BaseAddHalf)", half12 && at12.Length > 0); mark("v120 " + id + " held, a sealed die", t12(id) && real.sealedDice.Any(x => x));
                    }
                }
            }
            mark("v120 C135 counts items used up this stage", usedUp > 0 && real.triggeredControllerIds.Contains("C135")); mark("v120 C135 with only used-up items", usedUp > 0 && st.inventory.Count == 0 && real.triggeredControllerIds.Contains("C135"));
            mark("red group bonus (C146)", real.redBonusCount > 0); mark("gold spent (C138)", real.afterScorePlan.goldSpent > 0);
            mark("C138: fewer sources triggered than held", sources.Count(s => s.abilityId == "C138") * cfg.Controller("C138").parameters.goldCost > real.afterScorePlan.goldSpent && sources.Any(s => s.abilityId == "C138"));
            mark("face changes planned", real.afterScorePlan.faceChanges.Length > 0); mark("sealed die", real.sealedDice.Any(x => x));
            mark("disabled controllers > 0", disabled.Count > 0);
            if (disabled.Count > 0)
            {
                var open = snap.Clone(); open.disabledControllerIds = Array.Empty<string>(); var free = ScoreCalculator.Evaluate(open, cfg);
                mark("disabled controller changed the result", free.scoreNumerator != real.scoreNumerator || free.scoreDenominator != real.scoreDenominator || !free.triggeredSourceIds.SequenceEqual(real.triggeredSourceIds));
            }
            if (modifierId != null)
            {
                // The same snapshot without the modifier shows whether the modifier, and each of its effects, did anything.
                var plain = snap.Clone(); plain.modifierId = ""; var off = ScoreCalculator.Evaluate(plain, cfg);
                modSeen[modifierId]++; if (off.scoreNumerator != real.scoreNumerator || off.scoreDenominator != real.scoreDenominator) modChanged[modifierId]++;
                foreach (string e in cfg.Modifier(modifierId).effects)
                {
                    if (!fxSeen.ContainsKey(e)) continue;
                    fxSeen[e]++; bool active;
                    switch (e)
                    {
                        case "SmallHandsOnly": active = off.matchedGroupIds.Any(g => g != "pair" && g != "two_pair" && g != "trips"); break;
                        case "NoRepeatHand": case "HandHalf": active = real.handMultBeforeModifier100 != real.totalHandMult100; break;
                        // p1.1.5: the colour and the scatter row are hand terms (colorHandMult100, scatterMult100).
                        case "ZeroLevels": case "LevelsDown": active = off.groupMult100 != real.groupMult100 || off.straightMult100 != real.straightMult100 || off.colorHandMult100 != real.colorHandMult100 || off.scatterMult100 != real.scatterMult100; break;
                        case "MultiplierHalf": active = off.controllerMultiplierNumerator != real.controllerMultiplierNumerator || off.controllerMultiplierDenominator != real.controllerMultiplierDenominator; break;
                        case "BaseAddHalf": active = off.baseTotal != real.baseTotal; break;
                        case "PipFlip": active = !off.effectivePips.SequenceEqual(real.effectivePips); break;
                        case "NoRed": active = off.redMult100 != real.redMult100 || off.colorHandMult100 != real.colorHandMult100; break;
                        case "NoBlue": active = off.colorHandMult100 != real.colorHandMult100; break;
                        case "FirstHalf": case "LaterHalf": active = real.globalFactors.Any(g => g.emitterId == "BOSS"); break;
                        // GrowthHalf took effect when a live growth source really reads a smaller value (grown part >= 1).
                        case "GrowthHalf": active = sources.Any(s => s.abilityId != null && ControllerRules.HasGrowth(s.abilityId) && s.state.growth > 0 && ControllerRules.GrowthValue(cfg, s.abilityId, s.state, true) != ControllerRules.GrowthValue(cfg, s.abilityId, s.state)); break;
                        case "EnchantSilence": active = off.enchantBaseCount + off.enchantAdditiveCount > 0; break;
                        default: active = real.sealedDice.Any(x => x); break;   // the eight seals
                    }
                    if (active) fxActive[e]++;
                }
            }
        }
        Console.WriteLine($"verify: {n} random submissions, mismatches={bad}, max relative error vs exact rational={maxRel:E2}");
        Console.WriteLine($"duplicate builds checked: {duplicateBuilds}; with a two-copy definition={twoCopyBuilds}; with three-or-more={threeCopyBuilds}; mixed with C41={duplicateMimicBuilds}; active C41 copying a duplicated definition={duplicateCopiedByMimicBuilds}");
        var c53Expectation = VerifyC53Expectations();
        Console.WriteLine($"C53 expectations: {c53Expectation.builds} builds, {c53Expectation.outcomes} frozen outcomes, mismatches={c53Expectation.mismatches}");
        Console.WriteLine("\ncoverage: cases where each input was exercised");
        foreach (var kv in feature) Console.WriteLine($"  {kv.Key,-46} {kv.Value}");
        Console.WriteLine("\ncoverage per controller: present = cases where the ability was a source (owned or mimicked, not disabled), triggered = cases where the real calculator listed it as triggered");
        // p1.1.5: C34 / C35 stay in nonSubmitControllerIds (no scoring enchantments, W4 reading G-03) but score per die now.
        var nonScoring = new HashSet<string>(cfg.enchantRules.nonSubmitControllerIds.Where(id => id != "C34" && id != "C35"), StringComparer.Ordinal) { "C41" };
        var gaps = new List<string>(); var rows = new List<object>(); var line = new StringBuilder();
        int col = 0;
        foreach (var c in cfg.controllers)
        {
            int a = Num(c.id); bool scoring = !nonScoring.Contains(c.id);
            line.Append($"{c.id,-5}{present[a],7}/{trig[a],-7}{(scoring ? " " : "*")} ");
            if (++col % 6 == 0) { Console.WriteLine("  " + line); line.Clear(); }
            rows.Add(new { id = c.id, name = c.displayName, scoring, generation = Generation(a), present = present[a], triggered = trig[a], duplicatePresent = duplicatePresent[a], duplicateTriggered = duplicateTriggered[a] });
            if (scoring && (present[a] == 0 || trig[a] == 0)) gaps.Add(c.id);
            if (scoring && (duplicatePresent[a] == 0 || duplicateTriggered[a] == 0)) gaps.Add(c.id + " duplicate");
        }
        if (line.Length > 0) Console.WriteLine("  " + line);
        Console.WriteLine("  (* = non-scoring by rule: never a triggered source. C41 is counted under the ability it copies.)");
        foreach (string gen in new[] { "p0.6", "p0.9", "p1.0", "p1.1.1", "p1.1.5" })
        {
            var set = cfg.controllers.Where(c => Generation(Num(c.id)) == gen && !nonScoring.Contains(c.id)).ToArray();
            Console.WriteLine($"scoring controllers {gen}: {set.Length}; with present>0 and triggered>0: {set.Count(c => present[Num(c.id)] > 0 && trig[Num(c.id)] > 0)}; min present={set.Min(c => present[Num(c.id)])}, min triggered={set.Min(c => trig[Num(c.id)])}");
        }
        Console.WriteLine("\ncoverage per boss modifier: cases / cases where removing the modifier changes the exact score (session-only modifiers never do)");
        var modRows = new List<object>(); line.Clear(); col = 0;
        foreach (var mdef in cfg.bossModifiers)
        {
            bool scoring = mdef.effects.Any(e => fxSeen.ContainsKey(e));
            line.Append($"{mdef.id,-4}{modSeen[mdef.id],6}/{modChanged[mdef.id],-6}{(scoring ? " " : "*")} ");
            if (++col % 6 == 0) { Console.WriteLine("  " + line); line.Clear(); }
            modRows.Add(new { id = mdef.id, name = mdef.displayName, tier = mdef.tier, effects = mdef.effects, scoring, cases = modSeen[mdef.id], changedScore = modChanged[mdef.id] });
            if (scoring && (modSeen[mdef.id] == 0 || modChanged[mdef.id] == 0)) gaps.Add(mdef.id);
        }
        if (line.Length > 0) Console.WriteLine("  " + line);
        Console.WriteLine("  (* = no scoring effect)");
        Console.WriteLine("\ncoverage per scoring effect: cases with the effect / cases where it took effect");
        var fxRows = new List<object>();
        foreach (string e in ModFx.ScoringEffects)
        {
            Console.WriteLine($"  {e,-16} {fxSeen[e],7} / {fxActive[e]}");
            fxRows.Add(new { effect = e, cases = fxSeen[e], active = fxActive[e] });
            if (fxSeen[e] == 0 || fxActive[e] == 0) gaps.Add(e);
        }
        if (feature["disabled controller changed the result"] == 0) gaps.Add("disabled controllers");
        if (duplicateBuilds == 0 || twoCopyBuilds == 0 || threeCopyBuilds == 0 || duplicateCopiedByMimicBuilds == 0) gaps.Add("duplicate build classes");
        if (feature.GetValueOrDefault("two C53 owners with different frozen draws") == 0 || feature.GetValueOrDefault("C53 owner copied by a mimic") == 0) gaps.Add("independent and mimicked C53 draws");
        // p1.1.1: every new state and zone listed under "v111 ..." must have been exercised at least once.
        foreach (var kv in feature) if ((kv.Key.StartsWith("v111 ", StringComparison.Ordinal) || kv.Key.StartsWith("v115 ", StringComparison.Ordinal) || kv.Key.StartsWith("v116 ", StringComparison.Ordinal) || kv.Key.StartsWith("v117 ", StringComparison.Ordinal) || kv.Key.StartsWith("v120 ", StringComparison.Ordinal)) && kv.Value == 0) gaps.Add(kv.Key);
        for (int g141 = 0; g141 < cfg.Controller("C141").parameters.expireGrowth; g141++) if (feature.GetValueOrDefault("v111 C141 with " + g141 + " stages survived") == 0) gaps.Add("C141 countdown " + g141);
        Console.WriteLine(gaps.Count == 0 ? "\ncoverage: OK, every scoring controller, scoring boss modifier and scoring effect was present and took effect at least once" : "\ncoverage: GAPS " + string.Join(",", gaps));
        if (outPath != null) File.WriteAllText(outPath, JsonSerializer.Serialize(new { config = cfg.configVersion, configSha256 = ConfigSha, cases = n, mismatches = bad, maxRelativeError = maxRel,
            duplicateBuilds, twoCopyBuilds, threeCopyBuilds, duplicateMimicBuilds, duplicateCopiedByMimicBuilds,
            c53ExpectationBuilds = c53Expectation.builds, c53ExpectationOutcomes = c53Expectation.outcomes, c53ExpectationMismatches = c53Expectation.mismatches,
            features = feature, controllers = rows, modifiers = modRows, effects = fxRows, coverageGaps = gaps }, Pretty));
        return bad == 0 && c53Expectation.mismatches == 0 && gaps.Count == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------ measurement helpers
    public sealed class Stat { public double mean, median, p10, p90, hit, dice, stage3, stage; public int subs; public int[] prim = new int[Params.Hands]; }   // p1.1.5: [13] = scatter
    /// <summary>Hands cycle through the stage's submission positions (ordinal, submissions left, hands already used),
    /// so "first / later / last submission" cards pay on the right hands; `stage` = expected stage total =
    /// mean hand x submissions per stage.</summary>
    public static Stat Measure(RunState st, int hands, ulong seed, int hitId = 0, double target = 0, StageCtx ctx = null)
    {
        var b = Build.From(st, P, false, ctx: ctx);
        var pl = new Planner(); pl.Set(b); pl.memoOneBuild = true; pl.rollRng = new Rng(seed); pl.rng = new Rng(seed ^ 0x77UL);
        var v = new double[hands]; var s = new Stat(); double hit = 0, dice = 0; var starRng = new Rng(seed ^ 0x51A7UL); int allDice = (1 << b.dice.Length) - 1;
        for (int h = 0; h < hands; h++)
        {
            int position = h % b.submissions;
            b.subsLeft = b.submissions - position; b.ordinal = position;
            if (position == 0)
            {
                // p1.1.1, as in Runner.Power: a new simulated stage starts with nothing scored (C156), every die
                // back (glass) and a fresh star pip for every C137 that has none.
                b.usedHands = 0; b.stageScore = 0; pl.startAlive = allDice;
                for (int k = 0; k < b.star137.Length; k++) if (b.starOpen[k]) b.star137[k] = b.starPips[starRng.NextInt(b.starPips.Length)];
            }
            v[h] = pl.PlayHand(out int prim, out int nSub); if (prim >= 0) { s.prim[prim]++; b.usedHands |= 1 << prim; } else if (nSub > 0) s.prim[P.SCATTER]++;
            b.stageScore += Math.Floor(v[h] + 1e-6); pl.startAlive &= ~pl.lastBroken;
            dice += nSub; if (hitId > 0 && nSub > 0 && pl.lastHits.Has(hitId)) hit++;
        }
        s.mean = v.Average(); s.hit = hit / hands; s.dice = dice / hands; s.subs = b.submissions; s.stage = s.mean * b.submissions;
        if (target > 0) { int ok = 0, groups = hands / b.submissions; for (int g = 0; g < groups; g++) { double t = 0; for (int k = 0; k < b.submissions; k++) t += v[g * b.submissions + k]; if (t >= target) ok++; } s.stage3 = ok / (double)groups; }
        Array.Sort(v); s.median = v[hands / 2]; s.p10 = v[hands / 10]; s.p90 = v[hands * 9 / 10];
        return s;
    }
    static RunState Mid()
    {
        var st = Fresh(); st.controllers.Add(Ctl("C50", 1)); st.controllers.Add(Ctl("C46", 2)); st.gold = 15;
        foreach (var h in st.handLevels) if (new[] { "pair", "two_pair", "trips", "full_house", "straight", "quads" }.Contains(h.handId)) h.level = 2;
        return st;
    }

    // ------------------------------------------------------------------ dice evolution (face-growth cards)
    /// <summary>Plays `stages` stages of hands with the planner and applies what the cards do to the dice, so that
    /// face-growth cards can be measured after some stages of ordinary play. The changes come from the real
    /// ScoreCalculator (afterScorePlan of a real snapshot of the submission the planner chose); the appliers below
    /// mirror GameSession.ApplyPermanentEffects and the stage-end rule of C120 / C121. Controller growth, gold,
    /// glass breaks and the random stage-end cards are not simulated: this is a measurement aid, not a session.</summary>
    static void Evolve(RunState st, int stages, ulong seed)
    {
        var pl = new Planner { rollRng = new Rng(seed), rng = new Rng(seed ^ 0x99UL), steer = true };
        for (int stage = 0; stage < stages; stage++)
        {
            int subs = ControllerRules.SubmissionBudget(st.controllers, cfg, trait: st.trait);
            for (int k = 0; k < subs; k++)
            {
                var b = Build.From(st, P, false); b.ordinal = k; b.subsLeft = subs - k; pl.Set(b);
                pl.PlayHand(out _, out int nSub); if (nSub == 0) continue;
                var dice = st.dice.OrderBy(d => d.createdSerial).ToArray(); int[] face = pl.LastFaces; var chosen = pl.bestOrd.Take(pl.bestN).ToArray();
                Func<int, FaceState> up = i => FDie.FaceAt(dice[i], face[i]);
                var snap = new SubmissionSnapshot
                {
                    runId = "e", stageId = "STAGE_01", handId = "H", configVersion = cfg.configVersion, capacity = b.capacity, rollsRemaining = pl.lastRollsLeft, submissionOrdinalBefore = k,
                    wallet = st.gold, previousPrimaryHandId = st.previousPrimaryHandId, equippedControllers = st.controllers.Select(c => c.Clone()).ToArray(),
                    handLevels = st.handLevels.Select(x => x.Clone()).ToArray(), colorLevels = st.colorLevels.Select(x => x.Clone()).ToArray(), mimicBindings = null,
                    resolvedRandomChoices = st.controllers.Where(c => c.definitionId == "C53").Select(c => new RandomMultiplierChoice { ownerInstanceId = c.instanceId, units2 = P.c53units[0] }).ToArray(),
                    rollsUsed = pl.lastRollsUsed, submissionsRemainingBefore = subs - k, permanentDiceCount = b.permDice, stageKind = "normal", inventoryCount = st.inventory.Count, ordinaryControllerSlots = st.controllerSlots,
                    stageScoreBefore = "0", stageTarget = Target(0), trait = st.trait?.Clone(),
                    dice = chosen.Select(i => new SubmissionDie { dieId = dice[i].dieId, faceId = up(i).faceId, currentPip = up(i).permanentPip, currentColor = up(i).baseColor, permanentSixFaceSum = dice[i].faces.Sum(f => f.permanentPip), isGlass = dice[i].isGlass, isGold = up(i).isGold, lifetime = dice[i].lifetime, permanentFacesCopy = dice[i].faces.Select(f => f.Clone()).ToArray() }).ToArray(),
                    poolDice = Enumerable.Range(0, dice.Length).Where(i => (pl.lastAlive >> i & 1) != 0 && !chosen.Contains(i)).Select(i => new PoolDie { dieId = dice[i].dieId, faceId = up(i).faceId, currentPip = up(i).permanentPip, currentColor = up(i).baseColor }).ToArray()
                };
                var plan = ScoreCalculator.Evaluate(snap, cfg).afterScorePlan;
                Func<string, DieInstance> die = id => st.dice.First(d => d.dieId == id);
                if (plan.copyFirstToSecond) { var target = die(snap.dice[1].dieId); target.faces = snap.dice[0].permanentFacesCopy.Select(f => f.Clone()).ToArray(); target.isGlass = snap.dice[0].isGlass; }
                if (plan.dyeAllFacesRed) foreach (var f in die(snap.dice[0].dieId).faces) f.baseColor = "red";
                foreach (int index in plan.growthIndices) { var f = die(snap.dice[index].dieId).faces.First(x => x.faceId == snap.dice[index].faceId); f.permanentPip = Math.Max(cfg.minPipValue, Math.Min(cfg.MaxPipOfFace(f.faceId), f.permanentPip + plan.growthNetDelta)); }
                foreach (int index in plan.redSpreadIndices) die(snap.dice[index].dieId).faces.First(x => x.faceId == snap.dice[index].faceId).baseColor = "red";
                foreach (int index in plan.blueSpreadIndices) die(snap.dice[index].dieId).faces.First(x => x.faceId == snap.dice[index].faceId).baseColor = "blue";
                foreach (var change in plan.faceChanges)
                {
                    var f = die(change.dieId).faces.First(x => x.faceId == change.faceId);
                    switch (change.kind)
                    {
                        // p1.1.1: C123 lowers a face by 2 but only while it is above highPipFloor, and not below it.
                        case "pipDelta":
                            if (change.sourceId == "C123" && change.amount < 0) { int floor = cfg.Controller("C123").parameters.highPipFloor; if (f.permanentPip > floor) f.permanentPip = Math.Max(floor, f.permanentPip + change.amount); }
                            else f.permanentPip = Math.Max(cfg.minPipValue, Math.Min(cfg.MaxPipOfFace(f.faceId), f.permanentPip + change.amount));
                            break;
                        case "pipSet": f.permanentPip = Math.Min(cfg.MaxPipOfFace(f.faceId), change.amount); break;   // p1.1.7: C127 stops at the die's highest pip
                        case "color": f.baseColor = change.text; break;
                        // p1.1.1 section 7.2: a face that turns gold gains weight, up to the cap.
                        case "gold": if (change.amount != 0 && !f.isGold) f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + cfg.gildedFaceWeightDelta); f.isGold = change.amount != 0; break;
                        case "texture": f.texture = change.text; break;
                        case "weightDelta": f.baseWeight = Math.Max(1, Math.Min(cfg.maxFaceWeight, f.baseWeight + change.amount)); break;
                    }
                }
                st.previousPrimaryHandId = plan.nextPreviousPrimary;
            }
            var sources = Build.Sources(st);
            foreach (string id in new[] { "C120", "C121" })
                for (int q = sources.Count(x => x.abilityId == id); q > 0; q--)
                    foreach (var d in st.dice.Where(d => d.lifetime == "permanent").OrderBy(d => d.createdSerial))
                    {
                        // p1.1.1: the three lowest faces that can still rise (the three highest that can still fall), ties by face id.
                        var ordered = d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).ToArray(); int per = cfg.Controller(id).parameters.facesPerDie;
                        var picked = id == "C120" ? ordered.Where(x => x.permanentPip < cfg.MaxPipOfFace(x.faceId)).OrderBy(x => x.permanentPip).Take(per).ToArray() : ordered.Where(x => x.permanentPip > cfg.minPipValue).OrderByDescending(x => x.permanentPip).Take(per).ToArray();
                        foreach (var f in picked) f.permanentPip += cfg.Controller(id).parameters.delta;
                    }
        }
    }

    // ------------------------------------------------------------------ cards
    /// <summary>Growth a card would plausibly hold around the middle of a run (stage 12 or so, bought around stage 4).
    /// These are stated assumptions for the `cards` table, not measurements.</summary>
    public static readonly Dictionary<string, (long growth, string why)> MidGrowth = new Dictionary<string, (long, string)>
    {
        // p1.1.1 units: the grown part in hundredths (additive and multiplier cards) or points (base cards), on top of the configured start.
        ["C51"] = (320, "sold a card in 4 shops (+1 -> +4.2)"), ["C54"] = (60, "6 same-primary submissions in a row (x1.25 -> x1.85)"), ["C55"] = (60, "20 submissions (+12 -> +72 base)"),
        ["C56"] = (400, "10 submissions without red (+1 -> +5)"), ["C57"] = (640, "8 submissions with a red group of 3+ (+1 -> +7.4)"), ["C58"] = (120, "8 stages cleared (x1.25 -> x2.45)"),
        ["C59"] = (48, "8 unused submissions (+12 -> +60 base)"), ["C60"] = (300, "6 die upgrade transactions (+1 -> +4)"), ["C61"] = (500, "10 hand/colour levels gained (+1 -> +6)"),
        ["C62"] = (50, "50 rolls thrown (+12 -> +62 base)"), ["C100"] = (144, "8 shops with a first sale of a 4.5-gold card (p1.1.3: x1.25 -> x2.69)"), ["C125"] = (120, "6 stages that beat the run's best hand (x1.25 -> x2.45)"),
        ["C129"] = (750, "3 boss stages cleared (+1 -> +8.5)"), ["C132"] = (750, "3 pressure challenges completed (+1 -> +8.5)"), ["C134"] = (400, "10 items used (+1 -> +5)"),
        ["C141"] = (2, "2 stages after purchase (+2; +4 when bought, gone after 4 stages)")
    };
    /// <summary>Cards whose effect depends on something the reference builds do not have. The stated situation is
    /// applied to the build with the card and to the build it is compared with.</summary>
    static readonly Dictionary<string, (string note, Action<RunState> prep, bool boss)> CardSetup = new Dictionary<string, (string, Action<RunState>, bool)>
    {
        ["C130"] = ("首领关", null, true),
        ["C135"] = ("背包里有2个道具", s => { s.inventory.Add(new OwnedItem { instanceId = "ITEM_90001", contentId = "I06" }); s.inventory.Add(new OwnedItem { instanceId = "ITEM_90002", contentId = "I07" }); }, false),
        ["C138"] = ("钱包30金（每次提交另付2金）", s => s.gold = 30, false),
        ["C139"] = ("钱包40金", s => s.gold = 40, false),
    };
    /// <summary>Non-scoring cards whose effect can be put into the build directly: only the build with the card gets it.</summary>
    static readonly Dictionary<string, (string note, Action<RunState> effect)> CardEffect = new Dictionary<string, (string, Action<RunState>)>
    {
        ["C136"] = ("折算：每关多1颗标准临时骰", s => s.dice.Add(DiceFactory.CreateStandard(cfg, s.nextDieSerial++, "stage_temporary", ""))),
    };
    /// <summary>Cards that change dice over time are also measured after this many stages of ordinary play (Evolve).
    /// p1.1.1: C125 no longer changes dice (it is a multiplier growth card); C115 acts at stage end at random and is not evolved.</summary>
    static readonly string[] DiceGrowers = { "C07", "C15", "C26", "C36", "C37", "C38", "C117", "C118", "C119", "C120", "C121", "C122", "C123", "C124", "C126", "C127" };
    static readonly int[] EvolveStages = { 6, 12 };

    static int Cards(int hands, string outPath)
    {
        var contexts = new (string name, Func<RunState> make)[] { ("A 裸装起手(5标准骰,无卡,0金)", () => { var s = Fresh(); s.gold = 0; return s; }), ("B 中期通用(稳稳分数+稳稳乘数,常用牌型Lv2,15金)", Mid) };
        var rows = new List<object>();
        Console.WriteLine("equivalent multiplier = expected stage total (mean hand x submissions per stage) with the card / without it.");
        Console.WriteLine("growth cards are listed twice: at growth 0 (as bought) and at the stated mid-run growth:");
        foreach (var kv in MidGrowth) Console.WriteLine($"  {kv.Key} {cfg.Controller(kv.Key).displayName}: growth {kv.Value.growth} = {kv.Value.why}");
        Console.WriteLine("cards measured in a stated situation (applied to both builds): " + string.Join("; ", CardSetup.Select(k => k.Key + " " + k.Value.note)));
        Console.WriteLine("non-scoring cards measured through their effect: " + string.Join("; ", CardEffect.Select(k => k.Key + " " + k.Value.note)));
        Console.WriteLine($"dice-changing cards are listed again after {string.Join(" and ", EvolveStages)} stages of ordinary play with the card (rows @s6 / @s12: three hands per stage, dice changed by the real after-score plans; the only steering is the bot's order tie-break for C117 / C119 / C127): " + string.Join(" ", DiceGrowers));
        foreach (var (name, make) in contexts)
        {
            var baseStat = Measure(make(), hands, 4242);
            Console.WriteLine($"\n== {name}: E[hand]={baseStat.mean:F1} median={baseStat.median:F1} p10={baseStat.p10:F1} p90={baseStat.p90:F1} avgDice={baseStat.dice:F2} submissions={baseStat.subs}");
            Console.WriteLine("   primary: " + string.Join(" ", Enumerable.Range(0, Params.Hands).Where(i => baseStat.prim[i] > 0).Select(i => P.hId[i] + "=" + (100.0 * baseStat.prim[i] / hands).ToString("F0") + "%")));
            var jobs = new List<(ControllerDefinition c, long growth, int evolve)>();
            foreach (var c in cfg.controllers)
            {
                jobs.Add((c, 0, 0)); if (MidGrowth.TryGetValue(c.id, out var g)) jobs.Add((c, g.growth, 0));
                if (DiceGrowers.Contains(c.id)) foreach (int stages in EvolveStages) jobs.Add((c, 0, stages));
            }
            var res = new ConcurrentBag<(ControllerDefinition c, long growth, int evolve, double ratio, double hit, double med, string note)>();
            Parallel.ForEach(jobs, Par, job =>
            {
                var c = job.c; double stage = 0, hit = 0, med = 0; string[] colors = c.id == "C45" ? new[] { "red", "blue" } : new[] { (string)null };
                bool special = CardSetup.TryGetValue(c.id, out var setup); bool hasEffect = CardEffect.TryGetValue(c.id, out var effect);
                var ctx = special && setup.boss ? new StageCtx { boss = true } : null;
                // The comparison build: the context itself, or the context put into the card's stated situation.
                var reference = baseStat;
                if (special) { var r0 = make(); setup.prep?.Invoke(r0); reference = Measure(r0, hands, 4242, 0, 0, ctx); }
                foreach (string col in colors)
                {
                    var st = make(); if (special) setup.prep?.Invoke(st);
                    st.controllers.Add(Ctl(c.id, 9, "none", col, job.growth));
                    if (job.evolve > 0) Evolve(st, job.evolve, 777);
                    if (hasEffect) effect.effect(st);
                    var s = Measure(st, hands, 4242, Num(c.id), 0, ctx); stage += s.stage / colors.Length; hit += s.hit / colors.Length; med += s.median / colors.Length;
                }
                res.Add((c, job.growth, job.evolve, stage / reference.stage, hit, med / Math.Max(1e-9, reference.median), special ? setup.note : hasEffect ? effect.note : null));
            });
            foreach (var r in res.OrderByDescending(x => x.ratio))
            {
                string tag = r.evolve > 0 ? "@s" + r.evolve : MidGrowth.ContainsKey(r.c.id) ? "@g" + r.growth : "";
                Console.WriteLine($"{r.c.id + tag,-9} {r.c.displayName,-6}\t{r.c.rarity,-8}\t${r.c.buyPrice}\tx{r.ratio:F2}\tmedian x{r.med:F2}\thit {r.hit * 100:F0}%\tln/$ {Math.Log(Math.Max(r.ratio, 1e-9)) / r.c.buyPrice:F3}{(r.note == null ? "" : "\t[" + r.note + "]")}");
                rows.Add(new { context = name, id = r.c.id, name = r.c.displayName, rarity = r.c.rarity, price = r.c.buyPrice, generation = Generation(Num(r.c.id)), growth = r.growth, stagesPlayed = r.evolve, situation = r.note, ratio = r.ratio, medianRatio = r.med, hit = r.hit, lnPerGold = Math.Log(Math.Max(r.ratio, 1e-9)) / r.c.buyPrice });
            }
        }
        if (outPath != null) File.WriteAllText(outPath, JsonSerializer.Serialize(new { config = cfg.configVersion, configSha256 = ConfigSha, hands, midGrowth = MidGrowth.ToDictionary(k => k.Key, k => new { growth = k.Value.growth, assumption = k.Value.why }),
            situations = CardSetup.ToDictionary(k => k.Key, k => k.Value.note), effects = CardEffect.ToDictionary(k => k.Key, k => k.Value.note), diceGrowers = DiceGrowers, evolveStages = EvolveStages, rows }, Pretty));
        return 0;
    }

    // ------------------------------------------------------------------ stacking (p1.1.2 L5, BX-11)
    /// <summary>
    /// p1.1.2 L5 (v1.1.1 BX-11: "no same-name stack may exceed three different cards of the same price"). Context B
    /// (the mid-game build of `cards`). For every card that can be held more than once (not unique): the stage ratio
    /// with one, two and three copies, against the best pair and the best trio of different cards of the same price
    /// (best by their single-copy ratio, then measured together). Growth cards hold the stated mid-run growth (the
    /// stronger case); C45 is averaged over both colours. A stack above the trio (or two copies above the pair) is listed.
    /// </summary>
    static int Stack(int hands, string outPath)
    {
        var unique = new HashSet<string>(cfg.shop.uniqueControllerIds, StringComparer.Ordinal);
        var cards = cfg.controllers.Where(c => !unique.Contains(c.id)).ToArray();
        var baseStat = Measure(Mid(), hands, 4242);
        Func<string[], double> ratio = ids =>
        {
            string[] colors = ids.Contains("C45") ? new[] { "red", "blue" } : new[] { (string)null }; double total = 0;
            foreach (string col in colors)
            {
                var st = Mid(); int serial = 9;
                foreach (string id in ids) st.controllers.Add(Ctl(id, serial++, "none", id == "C45" ? col : null, MidGrowth.TryGetValue(id, out var g) ? g.growth : 0));
                if (st.controllers.Count(c => !c.HasEnchantment("slotless")) > st.controllerSlots) st.controllerSlots = st.controllers.Count;
                total += Measure(st, hands, 4242).stage / colors.Length;
            }
            return total / baseStat.stage;
        };
        var single = new ConcurrentDictionary<string, double>(); var two = new ConcurrentDictionary<string, double>(); var three = new ConcurrentDictionary<string, double>();
        Parallel.ForEach(cards, Par, c => { single[c.id] = ratio(new[] { c.id }); two[c.id] = ratio(new[] { c.id, c.id }); three[c.id] = ratio(new[] { c.id, c.id, c.id }); });
        // The best different cards of each price, by single-copy ratio (unique cards count too: they are on the shelf).
        var byPrice = cfg.controllers.GroupBy(c => c.buyPrice).ToDictionary(g => g.Key, g => g.Select(c => c.id).ToArray());
        var allSingle = new ConcurrentDictionary<string, double>(single);
        Parallel.ForEach(cfg.controllers.Where(c => unique.Contains(c.id)), Par, c => allSingle[c.id] = ratio(new[] { c.id }));
        var pairOf = new ConcurrentDictionary<int, (string[] ids, double r)>(); var trioOf = new ConcurrentDictionary<int, (string[] ids, double r)>();
        Parallel.ForEach(byPrice, Par, kv =>
        {
            var best = kv.Value.OrderByDescending(id => allSingle[id]).ThenBy(id => id, StringComparer.Ordinal).ToArray();
            if (best.Length >= 2) pairOf[kv.Key] = (best.Take(2).ToArray(), ratio(best.Take(2).ToArray()));
            if (best.Length >= 3) trioOf[kv.Key] = (best.Take(3).ToArray(), ratio(best.Take(3).ToArray()));
        });
        var rows = new List<object>(); var over = new List<string>();
        Console.WriteLine($"stacking (context B, {hands} hands): x1 / x2 / x3 copies against the best pair / trio of different cards of the same price");
        foreach (var c in cards.OrderBy(c => c.buyPrice).ThenBy(c => c.id, StringComparer.Ordinal))
        {
            bool hasPair = pairOf.TryGetValue(c.buyPrice, out var pair), hasTrio = trioOf.TryGetValue(c.buyPrice, out var trio);
            bool overTrio = hasTrio && three[c.id] > trio.r * 1.02, overPair = hasPair && two[c.id] > pair.r * 1.02;
            if (overTrio || overPair) over.Add($"{c.id} {c.displayName} ${c.buyPrice}: x2 {two[c.id]:F2} vs pair {(hasPair ? pair.r : 0):F2}, x3 {three[c.id]:F2} vs trio {(hasTrio ? trio.r : 0):F2}");
            Console.WriteLine($"{c.id,-5} {c.displayName,-6} ${c.buyPrice}\tx1 {single[c.id]:F2}\tx2 {two[c.id]:F2}\tx3 {three[c.id]:F2}\tpair {(hasPair ? pair.r : 0):F2}\ttrio {(hasTrio ? trio.r : 0):F2}{(overTrio || overPair ? "\tOVER" : "")}");
            rows.Add(new { id = c.id, name = c.displayName, price = c.buyPrice, growth = MidGrowth.TryGetValue(c.id, out var g) ? g.growth : 0, one = single[c.id], two = two[c.id], three = three[c.id],
                pair = hasPair ? pair.ids : null, pairRatio = hasPair ? pair.r : (double?)null, trio = hasTrio ? trio.ids : null, trioRatio = hasTrio ? trio.r : (double?)null, overPair, overTrio });
        }
        Console.WriteLine($"\ncards checked: {cards.Length}; above the same-price pair or trio (margin 2%): {over.Count}");
        foreach (string line in over) Console.WriteLine("  " + line);
        if (outPath != null) File.WriteAllText(outPath, JsonSerializer.Serialize(new { config = cfg.configVersion, configSha256 = ConfigSha, hands, context = "B", checkedCards = cards.Length,
            pairs = pairOf.ToDictionary(k => k.Key.ToString(), k => new { k.Value.ids, ratio = k.Value.r }), trios = trioOf.ToDictionary(k => k.Key.ToString(), k => new { k.Value.ids, ratio = k.Value.r }), over, rows }, Pretty));
        return 0;
    }

    // ------------------------------------------------------------------ scenarios
    static void AllFaces(RunState st, Action<FaceState> edit) { foreach (var d in st.dice) foreach (var f in d.faces) edit(f); }
    static void AddDice(RunState st, int upTo) { while (st.dice.Count < upTo) st.dice.Add(DiceFactory.CreateStandard(cfg, st.nextDieSerial++)); }
    static int Scenarios(int hands, string outPath)
    {
        var list = new List<(string name, Func<RunState> make)>();
        Func<string[], Action<RunState>, Func<RunState>> mk = (ids, edit) => () => { var s = Fresh(); int n = 1; foreach (string id in ids) s.controllers.Add(Ctl(id, n++)); edit?.Invoke(s); return s; };
        // v1.1.3 W6 (BZ-06, BZ-07): the scenario sets of the proposal's appendix A, ported from its scratch simulator with the
        // real ids (C157 宁缺毋滥 and C158 回旋镖 stood in there as C79 and C78). SCEN_SET=v113 runs the V rows, v113b the W rows.
        Action<RunState, int> keep = (s, n) => { while (s.dice.Count > n) s.dice.RemoveAt(s.dice.Count - 1); };
        Action<RunState, int> lv = (s, L) => { foreach (var h in s.handLevels) h.level = Math.Min(L, cfg.Hand(h.handId).maxLevel); };
        Action<RunState, int> six = (s, pip) => AllFaces(s, f => f.permanentPip = pip);
        bool v113b = Environment.GetEnvironmentVariable("SCEN_SET") == "v113b";
        bool v113c = Environment.GetEnvironmentVariable("SCEN_SET") == "v113c";
        bool v113set = Environment.GetEnvironmentVariable("SCEN_SET") == "v113" || v113b || v113c;
        Func<(string id, long g)[], Action<RunState>, Func<RunState>> mkg = (ids, edit) => () => { var s = Fresh(); int n = 1; foreach (var x in ids) s.controllers.Add(Ctl(x.id, n++, "none", null, x.g)); edit?.Invoke(s); return s; };
        Func<string, (string, long)> c0 = id => (id, 0);
        if (v113b)
        {
            Action<RunState> redF = s => AllFaces(s, f => f.baseColor = "red");
            var gen = new[] { c0("C101"), c0("C53"), ("C58", 300L) };
            Func<(string, long)[], (string, long)[]> plus = a => a.Concat(gen).ToArray();
            list.Add(("W01 4骰+C103+C157", mkg(new[] { c0("C103"), c0("C157") }, s => keep(s, 4))));
            list.Add(("W02 4骰+C103+C157+C22", mkg(new[] { c0("C103"), c0("C157"), c0("C22") }, s => keep(s, 4))));
            list.Add(("W03 起手+宁缺毋滥C157", mkg(new[] { c0("C157") }, null)));
            list.Add(("W04 Lv8 4骰全6+C103+C93+C32+C31+C87+C157+C22", mkg(new[] { c0("C103"), c0("C93"), c0("C32"), c0("C31"), c0("C87"), c0("C157"), c0("C22") }, s => { keep(s, 4); six(s, 6); lv(s, 8); })));
            list.Add(("W05 Lv12 4骰全6+7件+双刃剑+错乱乘积+老当益壮300", mkg(plus(new[] { c0("C103"), c0("C93"), c0("C32"), c0("C31"), c0("C87"), c0("C157"), c0("C22") }), s => { keep(s, 4); six(s, 6); lv(s, 12); })));
            list.Add(("W06 Lv12 3骰全6+C103+C93+C32+C30+C157+C22+C21+3通用", mkg(plus(new[] { c0("C103"), c0("C93"), c0("C32"), c0("C30"), c0("C157"), c0("C22"), c0("C21") }), s => { keep(s, 3); six(s, 6); lv(s, 12); })));
            list.Add(("W07 Lv12 8骰全6K8+C21+C22+C93+C32+C31+C87+3通用", mkg(plus(new[] { c0("C21"), c0("C22"), c0("C93"), c0("C32"), c0("C31"), c0("C87") }), s => { AddDice(s, 8); six(s, 6); lv(s, 12); })));
            list.Add(("W08 Lv12 5骰全6+C93+C32+C31+C87+3通用", mkg(plus(new[] { c0("C93"), c0("C32"), c0("C31"), c0("C87") }), s => { six(s, 6); lv(s, 12); })));
            list.Add(("W09 Lv12 全红5骰+C25+C146+C69+红火1500+3通用", mkg(plus(new[] { c0("C25"), c0("C146"), c0("C69"), ("C57", 1500L) }), s => { redF(s); lv(s, 12); foreach (var c in s.colorLevels) c.level = 12; })));
            list.Add(("W10 Lv12 顺子C142+C83+C107+C29+3通用", mkg(plus(new[] { c0("C142"), c0("C83"), c0("C107"), c0("C29") }), s => lv(s, 12))));
            list.Add(("W11 Lv12 再计C143+C109+C68+C158+C65+C64+3通用", mkg(plus(new[] { c0("C143"), c0("C109"), c0("C68"), c0("C158"), c0("C65"), c0("C64") }), s => lv(s, 12))));
            list.Add(("W12 Lv12 成长C55:180+C62:150+C59:120+C54:150+C125:200+C129:1500+双刃剑", mkg(new[] { ("C55", 180L), ("C62", 150L), ("C59", 120L), ("C54", 150L), ("C125", 200L), ("C129", 1500L), c0("C101") }, s => lv(s, 12))));
            list.Add(("W13 Lv12 留白+3通用(空4栏,7栏位)", mkg(plus(new[] { c0("C151") }), s => { s.controllerSlots = 7; lv(s, 12); })));
            list.Add(("W14 Lv12 控制欲+9件(含3通用)", mkg(plus(new[] { c0("C47"), c0("C01"), c0("C52"), c0("C95"), c0("C97"), c0("C96") }), s => { s.controllerSlots = 7; lv(s, 12); })));
            list.Add(("W15 Lv12 起手+3通用(对照)", mkg(gen, s => lv(s, 12))));
            var gen2 = new[] { ("C129", 1500L), c0("C101"), c0("C53") };
            list.Add(("W16 Lv12 留白+屠龙者1500+双刃剑+错乱乘积(7栏空3)", mkg(new[] { c0("C151") }.Concat(gen2).ToArray(), s => { s.controllerSlots = 7; lv(s, 12); })));
            list.Add(("W17 Lv12 控制欲+屠龙者1500+双刃剑+错乱乘积+6件非计分", mkg(new[] { c0("C47") }.Concat(gen2).Concat(new[] { c0("C01"), c0("C52"), c0("C95"), c0("C97"), c0("C96"), c0("C133") }).ToArray(), s => { s.controllerSlots = 7; lv(s, 12); })));
            list.Add(("W18 Lv12 屠龙者1500+双刃剑+错乱乘积(对照)", mkg(gen2, s => lv(s, 12))));
            list.Add(("W19 Lv12 5骰全6+C93+C32+掷地有声C67+谢幕C68+中流砥柱C109+回旋镖C158+3通用", mkg(plus(new[] { c0("C93"), c0("C32"), c0("C67"), c0("C68"), c0("C109"), c0("C158") }), s => { six(s, 6); lv(s, 12); })));
            list.Add(("W20 Lv12 顺子C142+C83+C107+C29+回旋镖C158+3通用", mkg(plus(new[] { c0("C142"), c0("C83"), c0("C107"), c0("C29"), c0("C158") }), s => lv(s, 12))));
        }
        else if (v113c)
        {
            // v1.1.3 W6 (BZ-06): each rare card that is below x1.5 in the generic builds, with and without it in its archetype.
            Action<RunState> redF = s => AllFaces(s, f => f.baseColor = "red");
            var gen = new[] { c0("C101"), c0("C53"), ("C58", 300L) };
            Func<(string, long)[], (string, long)[]> plus = a => a.Concat(gen).ToArray();
            list.Add(("P01a C22 Lv12 8骰全6+C21+C22+C93+C32+C31+C87+3通用", mkg(plus(new[] { c0("C21"), c0("C22"), c0("C93"), c0("C32"), c0("C31"), c0("C87") }), s => { AddDice(s, 8); six(s, 6); lv(s, 12); })));
            list.Add(("P01b 同上去掉C22", mkg(plus(new[] { c0("C21"), c0("C93"), c0("C32"), c0("C31"), c0("C87") }), s => { AddDice(s, 8); six(s, 6); lv(s, 12); })));
            list.Add(("P02a C25 全红+C25+C146+C69", mk(new[] { "C25", "C146", "C69" }, redF)));
            list.Add(("P02b 全红+C146+C69", mk(new[] { "C146", "C69" }, redF)));
            list.Add(("P03a C41 4骰+C103+C41+C157(模仿宁缺毋滥)", mk(new[] { "C103", "C41", "C157" }, s => keep(s, 4))));
            list.Add(("P03b 4骰+C103+C157", mk(new[] { "C103", "C157" }, s => keep(s, 4))));
            list.Add(("P04a C71 Lv8 8骰全6+C93+C32+C31+C71(3颗留池6)", mk(new[] { "C93", "C32", "C31", "C71" }, s => { AddDice(s, 8); six(s, 6); lv(s, 8); })));
            list.Add(("P04b Lv8 8骰全6+C93+C32+C31", mk(new[] { "C93", "C32", "C31" }, s => { AddDice(s, 8); six(s, 6); lv(s, 8); })));
            list.Add(("P05a C87 Lv12 5骰全6+C93+C32+C31+C87+3通用", mkg(plus(new[] { c0("C93"), c0("C32"), c0("C31"), c0("C87") }), s => { six(s, 6); lv(s, 12); })));
            list.Add(("P05b 同上去掉C87", mkg(plus(new[] { c0("C93"), c0("C32"), c0("C31") }), s => { six(s, 6); lv(s, 12); })));
            list.Add(("P06a C89 5骰全黄金面+C89", mk(new[] { "C89" }, s => AllFaces(s, f => f.isGold = true))));
            list.Add(("P06b 5骰全黄金面", mk(new string[0], s => AllFaces(s, f => f.isGold = true))));
            list.Add(("P07a C158 再计三件C143+C109+C68+C158", mk(new[] { "C143", "C109", "C68", "C158" }, null)));
            list.Add(("P07b 再计三件C143+C109+C68", mk(new[] { "C143", "C109", "C68" }, null)));
            list.Add(("P08a C158 Lv12 5骰全6+C93+C32+C67+C68+C109+C158+3通用", mkg(plus(new[] { c0("C93"), c0("C32"), c0("C67"), c0("C68"), c0("C109"), c0("C158") }), s => { six(s, 6); lv(s, 12); })));
            list.Add(("P08b 同上去掉C158", mkg(plus(new[] { c0("C93"), c0("C32"), c0("C67"), c0("C68"), c0("C109") }), s => { six(s, 6); lv(s, 12); })));
            list.Add(("P09a C142 顺子C142+C83+C107+C29+Lv4", mk(new[] { "C142", "C83", "C107", "C29" }, s => s.handLevels.First(h => h.handId == "straight").level = 4)));
            list.Add(("P09b 顺子C83+C107+C29+Lv4", mk(new[] { "C83", "C107", "C29" }, s => s.handLevels.First(h => h.handId == "straight").level = 4)));
            list.Add(("P10a C69 全红+C25+C146+C69", mk(new[] { "C25", "C146", "C69" }, redF)));
            list.Add(("P10b 全红+C25+C146", mk(new[] { "C25", "C146" }, redF)));
        }
        else if (v113set)
        {
            Action<RunState> red = s => AllFaces(s, f => f.baseColor = "red");
            list.Add(("V01 起手裸装", mk(new string[0], null)));
            list.Add(("V02 起手+一马当先C64", mk(new[] { "C64" }, null)));
            list.Add(("V03 起手+好事成双C143", mk(new[] { "C143" }, null)));
            list.Add(("V04 起手+中流砥柱C109", mk(new[] { "C109" }, null)));
            list.Add(("V05 起手+压轴好戏C65", mk(new[] { "C65" }, null)));
            list.Add(("V06 起手+谢幕C68", mk(new[] { "C68" }, null)));
            list.Add(("V07 起手+回旋镖C158", mk(new[] { "C158" }, null)));
            list.Add(("V08 再计三件C143+C109+C68", mk(new[] { "C143", "C109", "C68" }, null)));
            list.Add(("V09 再计三件+回旋镖C158", mk(new[] { "C143", "C109", "C68", "C158" }, null)));
            list.Add(("V10 提交顺序C108+C109+C64+C65", mk(new[] { "C108", "C109", "C64", "C65" }, null)));
            list.Add(("V11 全1+C10+C93+C32+小小回声C66", mk(new[] { "C10", "C93", "C32", "C66" }, s => six(s, 1))));
            list.Add(("V12 全6+C93+C32+掷地有声C67+C20", mk(new[] { "C93", "C32", "C67", "C20" }, s => six(s, 6))));
            list.Add(("V13 全红+C25+C146+红色共鸣C69", mk(new[] { "C25", "C146", "C69" }, red)));
            list.Add(("V14 起手+红色共鸣C69", mk(new[] { "C69" }, null)));
            list.Add(("V15 全红+C69", mk(new[] { "C69" }, red)));
            list.Add(("V16 起手+宁缺毋滥C157", mk(new[] { "C157" }, null)));
            list.Add(("V17 4骰+C103", mk(new[] { "C103" }, s => keep(s, 4))));
            list.Add(("V18 4骰+C103+C157", mk(new[] { "C103", "C157" }, s => keep(s, 4))));
            list.Add(("V19 4骰+C103+C157+C22", mk(new[] { "C103", "C157", "C22" }, s => keep(s, 4))));
            list.Add(("V20 Lv8 4骰全6+C103+C93+C32+C31+C157+C22", mk(new[] { "C103", "C93", "C32", "C31", "C157", "C22" }, s => { keep(s, 4); six(s, 6); lv(s, 8); })));
            list.Add(("V21 Lv8 3骰全6+C103+C93+C32+C30+C157+C22+C21", mk(new[] { "C103", "C93", "C32", "C30", "C157", "C22", "C21" }, s => { keep(s, 3); six(s, 6); lv(s, 8); })));
            list.Add(("V22 Lv8 4骰全6+C103+C93+C32+C31+C87+C157+C22", mk(new[] { "C103", "C93", "C32", "C31", "C87", "C157", "C22" }, s => { keep(s, 4); six(s, 6); lv(s, 8); })));
            list.Add(("V23 留白C151(其余4栏空)", mk(new[] { "C151" }, null)));
            list.Add(("V24 留白+C33+C42(空2栏)", mk(new[] { "C151", "C33", "C42" }, null)));
            list.Add(("V25 控制欲C47+3件无关卡", mk(new[] { "C47", "C01", "C52", "C21" }, null)));
            list.Add(("V26 控制欲C47+9件非计分卡", mk(new[] { "C47", "C01", "C52", "C95", "C97", "C96", "C133", "C21", "C111", "C113" }, s => s.controllerSlots = 7)));
            list.Add(("V27 顺子C142+C83+C107", mk(new[] { "C142", "C83", "C107" }, null)));
            list.Add(("V28 顺子C142+C83+C107+C29+Lv4", mk(new[] { "C142", "C83", "C107", "C29" }, s => s.handLevels.First(h => h.handId == "straight").level = 4)));
            list.Add(("V29 Lv8 8骰全6K8+C21+C22+C93+C32+C31+C87", mk(new[] { "C21", "C22", "C93", "C32", "C31", "C87" }, s => { AddDice(s, 8); six(s, 6); lv(s, 8); })));
            list.Add(("V30 Lv8 5骰全6+C93+C32+C31+C87", mk(new[] { "C93", "C32", "C31", "C87" }, s => { six(s, 6); lv(s, 8); })));
        }
        int NEW = list.Count;
        list.Add(("起手裸装", mk(new string[0], null)));
        list.Add(("全1骰面", mk(new string[0], s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("全1骰面+少就是多C10", mk(new[] { "C10" }, s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("全1骰面+C10+天地大同C32", mk(new[] { "C10", "C32" }, s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("全1骰面+C10+C32+三条开泰C30+四平八稳C31", mk(new[] { "C10", "C32", "C30", "C31" }, s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("半成型:每骰1/2/3点面已减为1(15次减点)", mk(new string[0], s => AllFaces(s, f => { if (f.permanentPip <= 3) f.permanentPip = 1; }))));
        list.Add(("半成型:同上+少就是多C10", mk(new[] { "C10" }, s => AllFaces(s, f => { if (f.permanentPip <= 3) f.permanentPip = 1; }))));
        list.Add(("全1骰面+C10+小头大用C19", mk(new[] { "C10", "C19" }, s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("半成型:每骰4/5/6点面已加为6(15次加点)", mk(new string[0], s => AllFaces(s, f => { if (f.permanentPip >= 4) f.permanentPip = 6; }))));
        list.Add(("全6骰面+66大顺C20", mk(new[] { "C20" }, s => AllFaces(s, f => f.permanentPip = 6))));
        list.Add(("全6骰面", mk(new string[0], s => AllFaces(s, f => f.permanentPip = 6))));
        list.Add(("全6骰面+C32+C30+C31", mk(new[] { "C32", "C30", "C31" }, s => AllFaces(s, f => f.permanentPip = 6))));
        list.Add(("全蓝骰面", mk(new string[0], s => AllFaces(s, f => f.baseColor = "blue"))));
        list.Add(("全蓝骰面+蓝色疯狂C02", mk(new[] { "C02" }, s => AllFaces(s, f => f.baseColor = "blue"))));
        list.Add(("全蓝骰面+C02+蓝色价值C39", mk(new[] { "C02", "C39" }, s => AllFaces(s, f => f.baseColor = "blue"))));
        list.Add(("全红骰面", mk(new string[0], s => AllFaces(s, f => f.baseColor = "red"))));
        list.Add(("全红骰面+红运当头C25", mk(new[] { "C25" }, s => AllFaces(s, f => f.baseColor = "red"))));
        list.Add(("全红+C25+8骰K=8(C21+C22)", mk(new[] { "C25", "C21", "C22" }, s => { AddDice(s, 8); AllFaces(s, f => f.baseColor = "red"); })));
        list.Add(("起手+蓝色扩散C38(未染色)", mk(new[] { "C38" }, null)));
        list.Add(("乘区四件:C33+C42+C09+C46", mk(new[] { "C33", "C42", "C09", "C46" }, null)));
        list.Add(("乘区四件:C30+C31+C32+C46", mk(new[] { "C30", "C31", "C32", "C46" }, null)));
        list.Add(("基础四件:C50+C27+C48+C39", mk(new[] { "C50", "C27", "C48", "C39" }, null)));
        list.Add(("有钱真好C44@50金", mk(new[] { "C44" }, s => s.gold = 50)));
        list.Add(("控制欲C47+3件无关卡", mk(new[] { "C47", "C01", "C52", "C21" }, null)));
        list.Add(("全牌型Lv8(无卡)", mk(new string[0], s => { foreach (var h in s.handLevels) h.level = 8; foreach (var h in s.colorLevels) h.level = 8; })));
        list.Add(("5骰全黄金面", mk(new string[0], s => AllFaces(s, f => f.isGold = true))));
        list.Add(("5骰全玻璃", mk(new string[0], s => { foreach (var d in s.dice) d.isGlass = true; })));
        list.Add(("8颗标准骰K=5", mk(new string[0], s => AddDice(s, 8))));
        // ---- p1.0.0: the long-term "built" states of the new archetypes ----
        list.Add(("[v1.0] 5骰全黄金面+金玉满堂C89", mk(new[] { "C89" }, s => AllFaces(s, f => f.isGold = true))));
        list.Add(("[v1.0] 每骰一半面黄金(点金手C117约9次提交)+C89", mk(new[] { "C89", "C117" }, s => { foreach (var d in s.dice) foreach (var f in d.faces.Where(f => f.permanentPip >= 4)) f.isGold = true; })));
        list.Add(("[v1.0] 全6骰面(潜移默化C119/拔苗助长C120成型)+始终如一C93+天地大同C32", mk(new[] { "C93", "C32" }, s => AllFaces(s, f => f.permanentPip = 6))));
        list.Add(("[v1.0] 全6骰面+C93+C32+掷地有声C67+66大顺C20", mk(new[] { "C93", "C32", "C67", "C20" }, s => AllFaces(s, f => f.permanentPip = 6))));
        list.Add(("[v1.0] 全1骰面(大事化小C121成型)+C10+C93+C32", mk(new[] { "C10", "C93", "C32" }, s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("[v1.0] 全1骰面+C10+C93+C32+小小回声C66+小头大用C19", mk(new[] { "C10", "C93", "C32", "C66", "C19" }, s => AllFaces(s, f => f.permanentPip = 1))));
        list.Add(("[v1.0] 每骰单点(各骰点数不同1..5)+C93", mk(new[] { "C93" }, s => { int k = 1; foreach (var d in s.dice.OrderBy(d => d.createdSerial)) { foreach (var f in d.faces) f.permanentPip = k; k++; } })));
        list.Add(("[v1.0] 全5骰面(见五成群C122成型)", mk(new[] { "C122" }, s => AllFaces(s, f => f.permanentPip = 5))));
        list.Add(("[v1.0] 全5骰面+千年老二C49", mk(new[] { "C122", "C49" }, s => AllFaces(s, f => f.permanentPip = 5))));
        list.Add(("[v1.0] 全5骰面+C49+C32+C30+C31", mk(new[] { "C49", "C32", "C30", "C31" }, s => AllFaces(s, f => f.permanentPip = 5))));
        list.Add(("[v1.0] 2/3点骰面(二三其德C123成型:1,2→2;3..6→3)+2233 C11", mk(new[] { "C123", "C11" }, s => AllFaces(s, f => f.permanentPip = f.permanentPip <= 2 ? 2 : 3))));
        list.Add(("[v1.0] 2/3点骰面+C11+对对穿肠C28+好事成双C143", mk(new[] { "C11", "C28", "C143" }, s => AllFaces(s, f => f.permanentPip = f.permanentPip <= 2 ? 2 : 3))));
        list.Add(("[v1.0] 6点面权重5(灌铅C124/配重U10成型)", mk(new string[0], s => AllFaces(s, f => { if (f.permanentPip == 6) f.baseWeight = 5; }))));
        list.Add(("[v1.0] 6点面权重5+掷地有声C67+三条开泰C30+四平八稳C31", mk(new[] { "C67", "C30", "C31" }, s => AllFaces(s, f => { if (f.permanentPip == 6) f.baseWeight = 5; }))));
        list.Add(("[v1.0] 4/5/6点面权重3", mk(new string[0], s => AllFaces(s, f => { if (f.permanentPip >= 4) f.baseWeight = 3; }))));
        // p1.1.1: the two glass scenes with C145 (film) and C90 (glass heart) are retired with those cards; the plain
        // "5骰全玻璃" scene above stays (glass now breaks after a submission, 15% per submitted die).
        list.Add(("[v1.1.1] 每骰两面黄金(镀金加权重:6点与5点面)", mk(new string[0], s => { foreach (var d in s.dice) foreach (var f in d.faces.Where(f => f.permanentPip >= 5)) { f.isGold = true; f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + cfg.gildedFaceWeightDelta); } })));
        list.Add(("[v1.1.1] 每骰两面黄金+金玉满堂C89", mk(new[] { "C89" }, s => { foreach (var d in s.dice) foreach (var f in d.faces.Where(f => f.permanentPip >= 5)) { f.isGold = true; f.baseWeight = Math.Min(cfg.maxFaceWeight, f.baseWeight + cfg.gildedFaceWeightDelta); } })));
        list.Add(("[v1.1.1] 全牌型与颜色Lv12(无卡)", mk(new string[0], s => { foreach (var h in s.handLevels) h.level = cfg.Hand(h.handId).maxLevel; foreach (var h in s.colorLevels) h.level = cfg.Color(h.handId).maxLevel; })));
        list.Add(("[v1.1.1] 乘法成长三件:连庄C54(成长300)+老当益壮C58(成长150)+抛光匠C125(成长200)", () => { var s = Fresh(); s.controllers.Add(Ctl("C54", 1, "none", null, 300)); s.controllers.Add(Ctl("C58", 2, "none", null, 150)); s.controllers.Add(Ctl("C125", 3, "none", null, 200)); return s; }));
        list.Add(("[v1.1.1] 加成五件:C46+C30+C63+屠龙者C129(成长1500)+学无止境C61(成长600)", () => { var s = mk(new[] { "C46", "C30", "C63" }, null)(); s.controllers.Add(Ctl("C129", 7, "none", null, 1500)); s.controllers.Add(Ctl("C61", 8, "none", null, 600)); return s; }));
        list.Add(("[v1.1.1] 状元插金花C155:全4点面,其中两颗骰全1点面,7骰K=7(C22)", mk(new[] { "C155", "C22" }, s => { AddDice(s, 7); int k = 0; foreach (var d in s.dice.OrderBy(d => d.createdSerial)) { int pip = k++ < 2 ? 1 : 4; foreach (var f in d.faces) f.permanentPip = pip; } })));
        list.Add(("[v1.1.1] 绝地反击C156+背水一战C102+开门红C153", mk(new[] { "C156", "C102", "C153" }, null)));
        list.Add(("[v1.1.1] 纹理大师C91(高低交替)+小头大用C19+杂牌军C88", mk(new[] { "C91", "C19", "C88" }, null)));
        list.Add(("[v1.0] 顺子:一条龙C142+顺水推舟C83+顺藤摸瓜C107", mk(new[] { "C142", "C83", "C107" }, null)));
        list.Add(("[v1.0] 顺子:C142+C83+C107+简单顺子C29+顺子Lv4", mk(new[] { "C142", "C83", "C107", "C29" }, s => s.handLevels.First(h => h.handId == "straight").level = 4)));
        list.Add(("[v1.0] 顺子:8骰+C142+C83+C107(更容易凑顺)", mk(new[] { "C142", "C83", "C107" }, s => AddDice(s, 8))));
        list.Add(("[v1.0] 留池:8骰K=5+观众席C147", mk(new[] { "C147" }, s => AddDice(s, 8))));
        list.Add(("[v1.0] 留池:8骰+C147+空城计C74+板凳深度C70+厚积薄发C72", mk(new[] { "C147", "C74", "C70", "C72" }, s => AddDice(s, 8))));
        list.Add(("[v1.0] 留池:8骰全6面(养精蓄锐C126成型)+C147+幕后推手C71", mk(new[] { "C147", "C126", "C71" }, s => { AddDice(s, 8); AllFaces(s, f => f.permanentPip = 6); })));
        list.Add(("[v1.0] 单骰:单刀赴会C149", mk(new[] { "C149" }, null)));
        list.Add(("[v1.0] 单骰:C149+一马当先C64+空城计C74+观众席C147", mk(new[] { "C149", "C64", "C74", "C147" }, null)));
        list.Add(("[v1.0] 单骰:全6面全黄金+C149+C64+C74+C147+C89", mk(new[] { "C149", "C64", "C74", "C147", "C89" }, s => AllFaces(s, f => { f.permanentPip = 6; f.isGold = true; }))));
        list.Add(("[v1.0] 7骰提交:7骰K=7(C22)", mk(new[] { "C22" }, s => AddDice(s, 7))));
        list.Add(("[v1.0] 8骰提交:8骰K=8(C21+C22)", mk(new[] { "C21", "C22" }, s => AddDice(s, 8))));
        list.Add(("[v1.0] 8骰提交:8骰K=8全6面(八豹子)", mk(new[] { "C21", "C22" }, s => { AddDice(s, 8); AllFaces(s, f => f.permanentPip = 6); })));
        list.Add(("[v1.0] 8骰提交:8骰K=8全6面+C93+C32+C87得寸进尺", mk(new[] { "C21", "C22", "C93", "C32", "C87" }, s => { AddDice(s, 8); AllFaces(s, f => f.permanentPip = 6); })));
        list.Add(("[v1.0] 提交顺序:红蓝相间C104+泾渭分明C105+对称美学C106", mk(new[] { "C104", "C105", "C106" }, null)));
        list.Add(("[v1.0] 提交顺序:排头兵C108+中流砥柱C109+一马当先C64+压轴好戏C65", mk(new[] { "C108", "C109", "C64", "C65" }, null)));
        list.Add(("[v1.0] 偶数:全偶数面(2/4/6)+偶数为王C144", mk(new[] { "C144" }, s => AllFaces(s, f => { if (f.permanentPip % 2 == 1) f.permanentPip++; }))));
        list.Add(("[v1.0] 红组:全红骰面+红运当头C25+锦上添红C146+红色共鸣C69", mk(new[] { "C25", "C146", "C69" }, s => AllFaces(s, f => f.baseColor = "red"))));
        list.Add(("[v1.0] 节奏:渐入佳境C150+开门红C153+见好就收C148", mk(new[] { "C150", "C153", "C148" }, null)));
        list.Add(("[v1.0] 构筑:留白C151(其余4栏空)", mk(new[] { "C151" }, null)));
        list.Add(("[v1.0] 构筑:草根逆袭C152+4张普通卡(C50,C27,C48,C39)", mk(new[] { "C152", "C50", "C27", "C48", "C39" }, null)));
        list.Add(("[v1.0] 金币:富甲一方C139@80金+有钱真好C44", mk(new[] { "C139", "C44" }, s => s.gold = 80)));
        list.Add(("[v1.1.1] 雇佣兵C136(1颗临时骰)+客串明星C137(每关随机明星点数)", mk(new[] { "C136", "C137" }, s => s.dice.Add(DiceFactory.CreateStandard(cfg, s.nextDieSerial++, "stage_temporary", "")))));
        list.Add(("[v1.0] 首领关:逆流而上C130+屠龙者C129(成长750)", () => { var s = mk(new[] { "C130" }, null)(); s.controllers.Add(Ctl("C129", 7, "none", null, 750)); return s; }));
        if (v113set) list.RemoveRange(NEW, list.Count - NEW);
        var rows = new ConcurrentDictionary<int, string>(); var data = new ConcurrentDictionary<int, object>();
        // Which stage's normal target the scenario's expected stage total reaches (0 = none).
        Func<double, int> stageReached = total => { int k = 0; for (int i = 0; i < cfg.stages.Length; i++) if (total >= double.Parse(Target(i))) k = i + 1; return k; };
        Parallel.For(0, list.Count, Par, i =>
        {
            var state = list[i].make(); var ctx = list[i].name.Contains("首领关") ? new StageCtx { boss = true } : null;
            var s = Measure(state, hands, 99, 0, 0, ctx);
            rows[i] = $"{list[i].name,-40}\tE[hand]={s.mean,12:F0}\tmedian={s.median,12:F0}\tp10={s.p10,10:F0}\tp90={s.p90,12:F0}\tdice={s.dice:F1}\tstage total={s.stage,12:F0} (reaches target of stage {stageReached(s.stage)})\t" + string.Join(" ", Enumerable.Range(0, Params.Hands).Where(k => s.prim[k] * 20 >= hands).Select(k => P.hId[k] + "=" + (100.0 * s.prim[k] / hands).ToString("F0") + "%"));
            data[i] = new { name = list[i].name, mean = s.mean, median = s.median, p10 = s.p10, p90 = s.p90, dice = s.dice, submissions = s.subs, stageTotal = s.stage, reachesStageTarget = stageReached(s.stage) };
        });
        for (int i = 0; i < list.Count; i++) Console.WriteLine(rows[i]);
        // Starter odds against the first targets.
        Console.WriteLine("\n-- 裸装三手合计达标概率 --");
        for (int si = 0; si < 4; si++) { var stage = cfg.stages[si]; var s = Measure(Fresh(), hands * 3, 7, 0, double.Parse(Target(si))); Console.WriteLine($"{stage.stageId} target={Target(si)} ({Difficulty}): P(clear with no controllers)={s.stage3 * 100:F1}%"); }
        if (outPath != null) File.WriteAllText(outPath, JsonSerializer.Serialize(Enumerable.Range(0, list.Count).Select(i => data[i]), new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        return 0;
    }

    // ------------------------------------------------------------------ probe
    /// <summary>Small hand-built cases against the real rules core for behaviour that looked wrong while the
    /// simulator was upgraded. Each prints what the core does next to what the spec (docs/specs/v10/RULES_SPEC.md)
    /// says; nothing here feeds the other modes.</summary>
    static int Probe()
    {
        int findings = 0;
        // 1. C43 under ZeroLevels (B28 / B35) with the primary hand already at the level cap.
        {
            var st = Fresh(); st.controllers.Clear(); st.controllers.Add(Ctl("C43", 1));
            foreach (var hl in st.handLevels) hl.level = hl.handId == "pair" ? cfg.maxHandLevel : 0;
            var dice = st.dice.OrderBy(d => d.createdSerial).Take(2).ToArray();
            Func<string, SubmissionSnapshot> snap = modifier => new SubmissionSnapshot
            {
                runId = "p", stageId = "STAGE_03", handId = "H", configVersion = cfg.configVersion, capacity = 5, rollsRemaining = 0, submissionOrdinalBefore = 1, wallet = 0, previousPrimaryHandId = "pair",
                equippedControllers = st.controllers.Select(c => c.Clone()).ToArray(), handLevels = st.handLevels.Select(x => x.Clone()).ToArray(), colorLevels = st.colorLevels.Select(x => x.Clone()).ToArray(), mimicBindings = null,
                rollsUsed = 3, submissionsRemainingBefore = 2, permanentDiceCount = 5, stageKind = "boss", modifierId = modifier, ordinaryControllerSlots = 5,
                dice = dice.Select(d => new SubmissionDie { dieId = d.dieId, faceId = "F06", currentPip = 6, currentColor = d.faces.First(f => f.faceId == "F06").baseColor, permanentSixFaceSum = d.faces.Sum(f => f.permanentPip), lifetime = d.lifetime, permanentFacesCopy = d.faces.Select(f => f.Clone()).ToArray() }).ToArray()
            };
            var plain = ScoreCalculator.Evaluate(snap(""), cfg).afterScorePlan; var zero = ScoreCalculator.Evaluate(snap("B28"), cfg).afterScorePlan;
            bool wrong = zero.upgradeApplied > 0;
            Console.WriteLine($"[1] C43 with pair at level {cfg.maxHandLevel} (the cap), previous primary = pair, submitting a pair:");
            Console.WriteLine($"    without modifier: upgradeRequested={plain.upgradeRequested} upgradeApplied={plain.upgradeApplied} (capped at the level cap, as in v0.9)");
            Console.WriteLine($"    with B28 ZeroLevels: upgradeRequested={zero.upgradeRequested} upgradeApplied={zero.upgradeApplied}");
            Console.WriteLine(wrong
                ? "    FINDING: under ZeroLevels the cap is measured from level 0, so the plan raises a level-8 hand to 9. GameSession.ApplySubmissionEffects adds it unchecked and ValidateState then rejects the whole Submit command (hand level out of range): the player cannot submit that hand. Spec 3.1 says ZeroLevels only makes hands and colours *count as* level 0 for scoring."
                : "    ok: the applied upgrade respects the real level cap.");
            if (wrong) findings++;
            // The same through the real session, when the core allows building it: left to the rules tests.
        }
        Console.WriteLine($"probe: {findings} finding(s)");
        return 0;
    }

    // ------------------------------------------------------------------ trace
    /// <summary>Records a prefix for the historical tour, or all commands through the terminal phase for release verification.</summary>
    static int Trace(uint seed, int steps, string outPath, bool full, bool releaseTrace, bool throughThree)
    {
        int code = BuildTrace(seed, steps, full, releaseTrace, throughThree, Console.Out, out var trace, out var log);
        if (code != 0) return code;
        var head = (List<Dictionary<string, object>>)trace["steps"];
        File.WriteAllText(outPath, JsonSerializer.Serialize(trace,
            new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        Console.WriteLine($"seed {seed}: wrote {head.Count} steps ({string.Join(",", head.GroupBy(s => (string)s["kind"]).Select(g => g.Key + "=" + g.Count()))}); run reached stage {log.reached}, won={log.won}");
        return 0;
    }

    /// <summary>p1.1.7 P1: conditions of a release route besides the purchases of ReplayState116 and the marks of ReplayState117:
    /// the run won its main line; the first three stages use only commands the settlement tests of PlayMode send (no targets,
    /// items, sales or upgrades), with stages 1 and 3 ended by the player and not by the last submission.</summary>
    const string NeedWon = "won", NeedPlainOpening = "plain-opening";
    static readonly HashSet<string> PlainOpeningKinds = new HashSet<string>(StringComparer.Ordinal) { "NewRun", "StartStage", "ChooseChallenge", "Roll", "ConfirmLocks", "Reorder", "Submit", "EndStage", "Continue", "Buy", "LeaveShop" };
    static readonly string[] KnownNeeds = { NeedWon, NeedPlainOpening, "merge-full", "diamond-upgrade", "d8-bought", "face-upgraded", "d8-face-upgraded", "d8-rolled-7", "d8-rolled-8", "d8-scored-7", "d8-scored-8" };

    static bool PlainOpening(List<Dictionary<string, object>> steps)
    {
        int Settled(int stage) => steps.FindIndex(s => (int)s["stage"] == stage && (string)s["phase"] == "StageSettlement");
        int first = Settled(1), third = Settled(3);
        return first > 0 && third > 0 && (string)steps[first]["kind"] == "EndStage" && (string)steps[third]["kind"] == "EndStage"
            && steps.Take(third + 1).All(s => PlainOpeningKinds.Contains((string)s["kind"]) && s["targetDieId"] == null && s["targetFaceId"] == null
                && s["handId"] == null && ((int[])s["targetPips"]).Length == 0 && ((string[])s["targetFaceIds"]).Length == 0);
    }

    /// <summary>p1.1.7 P1 `seeds --difficulty .. --start-set .. [--through-three | --endless] --need a,b --first N --count M --out file`:
    /// plays the seeds in ascending order, `--threads` of them at a time, and reports for each what its run has and what it
    /// lacks. It stops at the end of the first batch with a usable seed and names the lowest one, so the answer does not depend
    /// on the number of threads or on timing. Exit code 0 with a seed, 5 without one.</summary>
    static int Seeds(uint first, int count, string needs, bool throughThree, string outPath)
    {
        var need = needs.Split(',', StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
        foreach (string n in need) if (!KnownNeeds.Contains(n)) { Console.WriteLine("--need: unknown condition " + n + " (known: " + string.Join(", ", KnownNeeds) + ")"); return 2; }
        if (count < 1) { Console.WriteLine("--count: at least one seed"); return 2; }
        var tried = new List<Dictionary<string, object>>(); uint? found = null;
        for (int done = 0; done < count && found == null; done += Par.MaxDegreeOfParallelism)
        {
            int size = Math.Min(Par.MaxDegreeOfParallelism, count - done); var rows = new Dictionary<string, object>[size]; int offset = done;
            Parallel.For(0, size, Par, i => rows[i] = SeedRow(first + (uint)(offset + i), need, throughThree));
            tried.AddRange(rows);
            foreach (var row in rows)
            {
                Console.WriteLine(JsonSerializer.Serialize(row, Compact));
                if (found == null && (bool)row["ok"]) found = (uint)row["seed"];
            }
        }
        var report = new Dictionary<string, object> { ["configVersion"] = cfg.configVersion, ["configSha256"] = ConfigSha, ["difficultyId"] = Difficulty, ["startingSetId"] = StartSet,
            ["route"] = throughThree ? "through-three" : Runner.Endless ? "endless" : "main", ["need"] = need, ["first"] = first, ["seed"] = found, ["tried"] = tried };
        if (outPath != null) File.WriteAllText(outPath, JsonSerializer.Serialize(report, Pretty));
        Console.WriteLine(found == null ? $"seeds: none of {tried.Count} from {first} meets {string.Join(",", need)}" : $"seeds: {found} is the lowest usable seed from {first}");
        return found == null ? 5 : 0;
    }

    static Dictionary<string, object> SeedRow(uint seed, string[] need, bool throughThree)
    {
        var row = new Dictionary<string, object> { ["seed"] = seed, ["ok"] = false }; var say = new StringWriter();
        try
        {
            int code = BuildTrace(seed, 0, true, true, throughThree, say, out var trace, out var log);
            if (code != 0) { row["error"] = say.ToString().Trim(); return row; }
            var steps = (List<Dictionary<string, object>>)trace["steps"];
            var has = new HashSet<string>(steps.Where(s => s.ContainsKey("purchase")).Select(s => (string)s["purchase"]), StringComparer.Ordinal);
            has.UnionWith(steps.Where(s => s.ContainsKey("marks")).SelectMany(s => (string[])s["marks"]));
            if (log.won) has.Add(NeedWon);
            if (PlainOpening(steps)) has.Add(NeedPlainOpening);
            var missing = need.Where(n => !has.Contains(n)).ToArray();
            row["terminalPhase"] = trace["terminalPhase"]; row["finalStage"] = trace["finalStage"]; row["endlessStoppedAt"] = trace["endlessStoppedAt"]; row["steps"] = steps.Count;
            row["has"] = has.OrderBy(x => x, StringComparer.Ordinal).ToArray(); row["missing"] = missing; row["ok"] = missing.Length == 0;
        }
        // A run the recorder refuses (it died before the checkpoint, or the endless part did not end) is a seed not to use.
        catch (InvalidOperationException e) { row["error"] = e.Message; }
        return row;
    }

    /// <summary>The run of a seed played by the bot and then replayed, command by command, on a fresh session. 0 = `trace` holds the
    /// recording; any other value is Trace's exit code.</summary>
    static int BuildTrace(uint seed, int steps, bool full, bool releaseTrace, bool throughThree, TextWriter say, out Dictionary<string, object> trace, out RunLog log)
    {
        trace = null;
        var runner = new Runner(cfg, P, new BotOptions()) { recorded = new List<Dictionary<string, object>>(),
            recordReleaseHashes = releaseTrace, stopAtFourthPreview = throughThree };
        log = runner.Play(seed);
        if (Runner.Endless)
        {
            var e = log.endless;
            if (e?.run == null || !e.entered || e.endlessCapped || e.error != null || e.endlessStoppedAt < 1 ||
                e.targetMismatch != 0 || e.badNumbers != 0 || e.run.shopRejected != 0 || e.run.rejected != 0 ||
                e.run.mispredicted != 0 || e.run.quoteMismatch != 0 || e.run.rollMismatch != 0)
                throw new InvalidOperationException($"Endless replay did not finish cleanly: {e?.error ?? e?.refusal ?? log.fail}");
        }
        if ((log.fail ?? "").StartsWith("ERROR") || log.shopRejected != 0 || log.rejected != 0 || log.mispredicted != 0 || log.quoteMismatch != 0 || log.rollMismatch != 0)
        {
            say.WriteLine($"seed {seed}: trace run failed diagnostics: {log.fail}; shopRejected={log.shopRejected}; optionalRejected={log.rejected}; scoreMismatches={log.mispredicted}; quoteMismatches={log.quoteMismatch}; rollMismatches={log.rollMismatch}");
            return 1;
        }
        var all = runner.recorded; var head = full ? all : all.Take(steps + 1).ToList();
        if (!full && head.Count <= steps) { say.WriteLine($"seed {seed}: run ended after {all.Count - 1} commands, fewer than {steps}"); return 3; }
        if (!full && head.Any(s => (string)s["kind"] == "ReorderControllers")) { say.WriteLine($"seed {seed}: opening uses ReorderControllers, pick another seed"); return 4; }
        var replay = new GameSession(cfg, new MemorySaveStore()); int lootDecisions = 0, extraLootPicks = 0;
        DiceCraft.Verification.ReplayStart117 start = null;
        // Fixed menu routes precede NewRun. Command-dependent overlays are inserted at the
        // actual boundary and do not add commands to the recording.
        var captureLabels = new List<string> { "menu", "handbook", "settings", "new-run", "stage-preview" };
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var replayOptions = new JsonSerializerOptions { IncludeFields = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        for (int i = 0; i < head.Count; i++)
        {
            var command = JsonSerializer.Deserialize<SessionCommand>(JsonSerializer.Serialize(head[i]), replayOptions);
            command.commandId = "trace-" + i; command.expectedActionSequence = replay.ActionSequence;
            var state = replay.State;
            var offer = command.kind == CommandKind.Buy ? state.shop?.offers.FirstOrDefault(o => o.offerId == command.offerId) : null;
            if (offer?.groupId == "LOOT") { if (replay.IsLootPending) lootDecisions++; else extraLootPicks++; }
            if (command.kind == CommandKind.ConfirmLocks)
            {
                foreach (string id in command.dieIds) if (!replay.TogglePending(id)) throw new InvalidOperationException("Trace replay has an illegal pending die: " + id);
                if (full && replay.PendingIds.Length > 0 && visited.Add("play-pending")) captureLabels.Add("play-pending");
            }
            var result = replay.Execute(command);
            if (!result.accepted) throw new InvalidOperationException($"Trace replay rejected step {i} {command.kind}: {result.error}");
            if (releaseTrace)
            {
                // The runner uses b1, b2, ...; this fresh replay uses trace-0, trace-1, ... .
                // Compare the normalized runner snapshot to the independent replay's unmodified receipt hash.
                if (result.receipt == null || (string)head[i]["stateHash"] != result.receipt.stateHash)
                    throw new InvalidOperationException($"W9 state differs at step {i} {command.kind}");
                head[i]["phase"] = result.receipt.phase;
                head[i]["stage"] = replay.State.stage.stageIndex + 1;
                // p1.1.7 P1: how the run started, and the steps that showed the eight-sided dice at work.
                if (i == 0) start = DiceCraft.Verification.ReplayState117.Start(cfg, replay.State);
                else
                {
                    var marks = DiceCraft.Verification.ReplayState117.Marks(cfg, state, command, replay.State);
                    if (marks.Length > 0) head[i]["marks"] = marks;
                }
            }
            if (full && i > 0)
            {
                var reached = replay.State;
                if (command.kind == CommandKind.Submit && visited.Add("play-scoring")) captureLabels.Add("play-scoring");
                string label = reached.phase + "-" + reached.stage.stageKind;
                if (visited.Add(label)) captureLabels.Add(label);
                if ((cfg.configVersion == "p1.1.4" || releaseTrace) && label == "Shop-normal" && !replay.IsLootPending && visited.Add("study114"))
                {
                    captureLabels.Add("study114");
                    captureLabels.Add("custom-upgrade114");
                }
                if (reached.phase == "HandReady" && reached.stage.stageKind == "normal" && visited.Add("pause"))
                    captureLabels.Add("pause");
                if (command.kind == CommandKind.ConfirmLocks && reached.phase == "Selecting" &&
                    reached.hand.orderedLockedIds.Count > 0 && visited.Add("play-locked")) captureLabels.Add("play-locked");
                if (command.kind == CommandKind.Submit && reached.phase == "HandReady" && !visited.Contains("score-details"))
                {
                    var receipt = reached.lastSubmission;
                    if (ScoreExplanation.Build(receipt.snapshot, receipt.breakdown, cfg).global.Any(s => s.operation == "×" && s.operand != "1"))
                    {
                        visited.Add("score-details");
                        captureLabels.Add("score-details");
                        captureLabels.Add("score-steps");
                    }
                }
                if (replay.IsLootPending && visited.Add("loot")) captureLabels.Add("loot");
                if (releaseTrace && command.kind == CommandKind.Buy)
                {
                    string purchase = DiceCraft.Verification.ReplayState116.Purchase(cfg, state, command.offerId, reached);
                    if (purchase.Length > 0)
                    {
                        head[i]["purchase"] = purchase;
                        if (visited.Add(purchase)) captureLabels.Add(purchase);
                    }
                }
                if (releaseTrace && command.kind == CommandKind.EnterEndless) captureLabels.Add("endless-entry");
            }
        }
        if (replay.State.difficultyId != Difficulty) throw new InvalidOperationException("Trace replay started difficulty " + replay.State.difficultyId + ", not " + Difficulty);
        // p1.1.6 W5B: the NewRun step carries the starting set (null = none named, the standard set); the replay must start it.
        if (replay.State.startingSetId != StartSet) throw new InvalidOperationException("Trace replay started starting set " + replay.State.startingSetId + ", not " + StartSet);
        say.WriteLine($"trace replay: accepted={head.Count}, rejected=0, difficulty={replay.State.difficultyId}, startSet={replay.State.startingSetId}, initialLootDecisions={lootDecisions}, extraLootPicks={extraLootPicks}; full-run shopRejected={log.shopRejected}, scoreMismatches={log.mispredicted}, rollMismatches={log.rollMismatch}");
        trace = new Dictionary<string, object> { ["seed"] = seed, ["configVersion"] = cfg.configVersion, ["difficultyId"] = Difficulty, ["startingSetId"] = StartSet, ["policy"] = "balance_sim bot, legal commands only", ["steps"] = head };
        if (full)
        {
            if (releaseTrace)
            {
                trace["configSha256"] = ConfigSha;
                trace["route"] = throughThree ? "through-three" : Runner.Endless ? "endless" : "main";
                trace["endlessStoppedAt"] = replay.State.endlessStoppedAt;
                trace["startDiceKinds"] = start.startDiceKinds; trace["startTraitId"] = start.startTraitId;
                trace["startSlots"] = start.startSlots; trace["startSlotsUsed"] = start.startSlotsUsed; trace["startCards"] = start.startCards;
                say.WriteLine("W9 captures: " + string.Join(", ", captureLabels));
            }
            if (throughThree ? replay.State.phase != "StagePreview" || replay.State.stage.stageIndex != 3 :
                Runner.Endless ? replay.State.phase != GameSession.EndlessEndedPhase :
                replay.State?.phase != "RunWon" && replay.State?.phase != "RunFailed")
                throw new InvalidOperationException("Full trace did not reach a terminal phase");
            trace["terminalPhase"] = replay.State.phase;
            captureLabels.Add("final-" + replay.State.phase);
            trace["captureLabels"] = captureLabels;
            trace["finalStage"] = replay.State.stage.stageIndex + 1;
        }
        return 0;
    }

    // ------------------------------------------------------------------ endless (p1.1.6 W5C)
    /// <summary>p1.1.6 W5C: SHA-256 of the configuration text without its top-level `endless` block, in a canonical form (every
    /// object's members in ordinal order, no white space, numbers as written), so that a copy whose only change is the `endless`
    /// block - however it was written out - hashes the same and any other change does not.</summary>
    public static string ConfigHashWithoutEndless(string json)
    {
        var root = System.Text.Json.Nodes.JsonNode.Parse(json.TrimStart('﻿')) as System.Text.Json.Nodes.JsonObject ?? throw new InvalidDataException("The configuration is not a JSON object.");
        root.Remove("endless");
        var text = new StringBuilder(); Canonical(root, text);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString()))).ToLowerInvariant();
    }
    static void Canonical(System.Text.Json.Nodes.JsonNode node, StringBuilder text)
    {
        switch (node)
        {
            case null: text.Append("null"); break;
            case System.Text.Json.Nodes.JsonObject o:
                text.Append('{'); bool first = true;
                foreach (var kv in o.OrderBy(kv => kv.Key, StringComparer.Ordinal)) { if (!first) text.Append(','); first = false; text.Append(JsonSerializer.Serialize(kv.Key)).Append(':'); Canonical(kv.Value, text); }
                text.Append('}'); break;
            case System.Text.Json.Nodes.JsonArray a:
                text.Append('['); for (int i = 0; i < a.Count; i++) { if (i > 0) text.Append(','); Canonical(a[i], text); } text.Append(']'); break;
            default: text.Append(node.ToJsonString()); break;
        }
    }
    /// <summary>The won states of run --dump-won are read and written with these options (NaN and infinities kept as names).</summary>
    static readonly JsonSerializerOptions WonJson = new JsonSerializerOptions { IncludeFields = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };
    public static JsonSerializerOptions WonStateJson => WonJson;

    /// <summary>
    /// p1.1.6 W5C `endless --states &lt;dir&gt; --out &lt;file&gt; [--config ...] [--endless-max-groups N] [--threads T] [--limit N]`: every
    /// won_&lt;seed&gt;.json of the folder (run --dump-won) enters endless mode and plays on exactly as run --endless would have from
    /// RunWon (the bot's memory is in the file), under the configuration given. Only the configuration's `endless` block may
    /// differ from the one the states were saved under (ConfigHashWithoutEndless); any other difference refuses the whole
    /// invocation (exit 2). The difficulty, the starting set and the bot's switches come from the files (one of each per folder);
    /// giving them on the command line is refused. Output: the same `endless` summary and per-run records as run --endless.
    /// </summary>
    static int EndlessFromStates(string dir, string outPath, string configPath, string[] args)
    {
        if (dir == null || outPath == null) { Console.WriteLine("usage: endless --states <dir with won_<seed>.json> --out <x.json> [--config <cfg>] [--endless-max-groups 30] [--threads 4] [--limit N]"); return 2; }
        if (!Directory.Exists(dir)) { Console.WriteLine("no such folder: " + dir); return 2; }
        foreach (string flag in new[] { "--weak", "--prepared", "--lab", "--persona", "--no-diamond-pick", "--grant", "--dump-states", "--dump-won", "--first", "--seeds" })
            if (args.Contains(flag)) { Console.WriteLine("endless: " + flag + " is taken from the saved runs, not from the command line"); return 2; }
        var files = Directory.GetFiles(dir, "won_*.json").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        int limit = int.Parse(Arg(args, "--limit", "0"), CultureInfo.InvariantCulture); if (limit > 0) files = files.Take(limit).ToArray();
        if (files.Length == 0) { Console.WriteLine("no won_*.json in " + dir); return 2; }
        var states = files.Select(f => JsonSerializer.Deserialize<WonState>(File.ReadAllText(f), WonJson)).ToArray();
        // The configuration: the same apart from `endless`, or refused.
        var foreign = files.Where((f, i) => states[i].configShaWithoutEndless != ConfigShaWithoutEndless).ToArray();
        if (foreign.Length > 0)
        {
            Console.WriteLine($"endless: refused - {foreign.Length} of {files.Length} states were saved under a configuration that differs from {configPath} outside its `endless` block (without endless: saved {states[Array.IndexOf(files, foreign[0])].configShaWithoutEndless}, given {ConfigShaWithoutEndless}); first: {Path.GetFileName(foreign[0])}");
            return 2;
        }
        int sameBytes = states.Count(w => w.configSha256 == ConfigSha);
        string Key(WonState w) => $"{w.difficulty}|{w.startSet}|{w.bot.weak}|{w.bot.prepared}|{w.bot.lab}|{w.bot.noDiamondPick}|{w.bot.persona}|{string.Join(",", w.bot.grant ?? Array.Empty<string>())}|{w.configVersion}";
        if (states.Select(Key).Distinct().Count() != 1) { Console.WriteLine("endless: the folder mixes runs of several difficulties, starting sets or bot switches: " + string.Join("  ", states.Select(Key).Distinct())); return 2; }
        var w0 = states[0];
        if (args.Contains("--difficulty") && Difficulty != w0.difficulty) { Console.WriteLine($"endless: --difficulty {Difficulty}, but the states are {w0.difficulty}"); return 2; }
        Difficulty = Runner.Difficulty = w0.difficulty; StartSet = w0.startSet; Runner.StartSet = w0.startSet;
        Runner.Endless = true; Runner.Prepared = w0.bot.prepared; Runner.Lab = w0.bot.lab; Runner.NoDiamondPick = w0.bot.noDiamondPick; Runner.Grant = w0.bot.grant ?? Array.Empty<string>();
        Runner.PersonaScript = w0.bot.persona == null ? null : Persona.Of(w0.bot.persona);
        Console.WriteLine($"endless: {files.Length} won states from {dir} (difficulty {w0.difficulty}, starting set {w0.startSet}); configuration {(sameBytes == files.Length ? "identical to" : "differs only in `endless` from")} the one they were saved under ({sameBytes} of {files.Length} byte-identical); group cap {Runner.EndlessMaxGroups}");
        var logs = new RunLog[files.Length]; int done = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); Runner.EndlessProgress = files.Length <= 32;
        Parallel.For(0, files.Length, Par, i =>
        {
            try { logs[i] = new Runner(cfg, P, new BotOptions { weak = states[i].bot.weak }).PlayEndlessFrom(states[i]); }
            catch (Exception e) { Console.WriteLine(files[i] + " ERROR " + e.Message); logs[i] = states[i].main; logs[i].endless = new EndlessLog { maxGroups = Runner.EndlessMaxGroups, error = "ERROR:" + e.Message }; }
            int d = Interlocked.Increment(ref done);
            if (files.Length <= 32 || d % 20 == 0) Console.WriteLine($"  seed {logs[i].seed} done: {EndlessLine(logs[i].endless)}, {logs[i].endless?.seconds:F0}s");
        });
        var summary = EndlessSummary(logs, out int failures);
        Console.WriteLine($"time={sw.Elapsed.TotalSeconds:F0}s");
        File.WriteAllText(outPath, JsonSerializer.Serialize(new { config = cfg.configVersion, configSha256 = ConfigSha, configShaWithoutEndless = ConfigShaWithoutEndless, configPath, statesDir = dir,
            savedConfigSha256 = states.Select(w => w.configSha256).Distinct().ToArray(), sameConfigBytes = sameBytes, difficulty = Difficulty, startSet = StartSet, states = files.Length,
            // errors as run --endless counts them: an exception of the endless part, or the group cap reached.
            errors = logs.Count(l => l.endless != null && (l.endless.error != null || l.endless.endlessCapped)),
            endlessMaxGroups = Runner.EndlessMaxGroups, endless = summary, logs }, Pretty));
        return failures == 0 ? 0 : 1;
    }
    /// <summary>
    /// p1.1.6 W5C (acceptance W5C-5) `b11check --states &lt;dir&gt; --seed &lt;seed&gt;`: one saved won run (won_&lt;seed&gt;.json) plays its
    /// endless part as the `endless` command does; then the four B11 powers (won and stop state, as they stand and without any
    /// enchantment) are measured again: by the fast estimate (Runner.MeasurePower, the numbers in the run's b11 record) and by
    /// the rules core (Runner.CoreCheck: the same simulated hands, every submission scored by ScoreCalculator.Evaluate, the
    /// budgets by ControllerRules). Exit 0 when the two agree within 1e-9 for every hand and the budgets agree.
    /// </summary>
    static int B11Check(string dir, string seedText, string configPath, string[] args)
    {
        if (dir == null || seedText == null) { Console.WriteLine("usage: b11check --states <dir with won_<seed>.json> --seed <seed> [--config <cfg>]"); return 2; }
        string file = Path.Combine(dir, "won_" + seedText + ".json"); if (!File.Exists(file)) { Console.WriteLine("no such file: " + file); return 2; }
        var w = JsonSerializer.Deserialize<WonState>(File.ReadAllText(file), WonJson);
        if (w.configShaWithoutEndless != ConfigShaWithoutEndless) { Console.WriteLine("b11check: refused - the state was saved under a configuration that differs outside `endless`"); return 2; }
        Difficulty = Runner.Difficulty = w.difficulty; StartSet = Runner.StartSet = w.startSet; Runner.Endless = true; Runner.Prepared = w.bot.prepared; Runner.Lab = w.bot.lab; Runner.NoDiamondPick = w.bot.noDiamondPick;
        Runner.Grant = w.bot.grant ?? Array.Empty<string>(); Runner.PersonaScript = w.bot.persona == null ? null : Persona.Of(w.bot.persona);
        var won = JsonSerializer.Deserialize<WonState>(File.ReadAllText(file), WonJson).state;   // an untouched copy of the won state
        var player = new Runner(cfg, P, new BotOptions { weak = w.bot.weak }); var log = player.PlayEndlessFrom(w);
        var e = log.endless; if (e == null || e.b11 == null || !e.entered || e.error != null) { Console.WriteLine("b11check: the endless part did not run: " + (e?.error ?? e?.refusal ?? "-")); return 1; }
        var stop = player.EndlessStopState; if (stop == null) { Console.WriteLine("b11check: no stop state"); return 1; }
        Console.WriteLine($"b11check seed {w.seed} ({w.difficulty}): endless {EndlessLine(e)}; {Runner.B11Hands} hands, seed {Runner.B11Seed(w.seed):X}");
        int bad = 0;
        foreach (var (name, st, index, fastRecorded) in new[] { ("won", won, StageTable.IndexOfEndlessStage(cfg, 1), (e.b11.wonPower, e.b11.wonPowerBare)), ("stop", stop, stop.stage.stageIndex, (e.b11.stopPower, e.b11.stopPowerBare)) })
        {
            var ctx = Runner.B11Ctx(cfg, st, index); ulong seed = Runner.B11Seed(w.seed);
            var full = new Runner(cfg, P, new BotOptions()).CoreCheck(st.Clone(), Runner.B11Hands, seed, ctx);
            var bare = new Runner(cfg, P, new BotOptions()).CoreCheck(Runner.Bare(st), Runner.B11Hands, seed, ctx);
            Console.WriteLine($"  {name} state, stage {index + 1} ({StageTable.At(cfg, index).stageKind}, target {ctx.target:R}); cards {string.Join(" ", st.controllers.Where(c => c.alive).Select(c => c.definitionId + (c.star == 2 ? "*" : "") + (c.Enchantments().Length > 0 ? ":" + string.Join("+", c.Enchantments()) : "")))}");
            foreach (var (what, r, recorded) in new[] { ("as it stands", full, fastRecorded.Item1), ("no enchantment", bare, fastRecorded.Item2) })
            {
                bool okHands = r.differ == 0, okBudget = r.subs == r.coreSubs && r.rolls == r.coreRolls && r.cap == r.coreCap, okPower = Math.Abs(r.fast - r.core) <= 1e-9 * Math.Max(1, r.core), okRecorded = Math.Abs(r.fast - recorded) <= 1e-9 * Math.Max(1, recorded);
                if (!(okHands && okBudget && okPower && okRecorded)) bad++;
                Console.WriteLine($"    {what,-15} fast power {r.fast:R} (run's b11 record {recorded:R}), rules core {r.core:R}; hands {r.hands}, differing {r.differ}, max rel {r.maxRel:E2}; submissions {r.subs}/{r.coreSubs}, rolls {r.rolls}/{r.coreRolls}, capacity {r.cap}/{r.coreCap}{(okHands && okBudget && okPower && okRecorded ? "" : "  MISMATCH")}");
            }
            Console.WriteLine($"    no enchantment / as it stands: fast {bare.fast / full.fast:F4}, rules core {bare.core / full.core:F4}");
        }
        Console.WriteLine(bad == 0 ? "b11check: OK" : $"b11check: {bad} mismatches");
        return bad == 0 ? 0 : 1;
    }
    static string EndlessLine(EndlessLog e) => e == null ? "-" : e.error != null ? "ERROR" : !e.entered ? "not entered (" + e.refusal + ")" : e.endlessCapped ? $"CAPPED after {e.endlessGroupsCleared} groups" : $"stopped at endless stage {e.endlessStoppedAt} ({e.stopReason}), {e.endlessGroupsCleared} groups / {e.endlessStagesCleared} stages cleared";
    /// <summary>Nearest-rank quantile (the smallest value with at least q of the values at or below it); NaN when empty.</summary>
    static double Quantile(IEnumerable<double> xs, double q) { var a = xs.OrderBy(x => x).ToArray(); return a.Length == 0 ? double.NaN : a[Math.Max(0, Math.Min(a.Length - 1, (int)Math.Ceiling(q * a.Length) - 1))]; }
    /// <summary>
    /// p1.1.6 W5C (DEV_PLAN 10 B10, B11): the endless part of the won runs among `logs` (those with an endless record). Played =
    /// entered without an error (capped runs included, with the groups they cleared: a lower bound). Groups cleared = whole groups
    /// among RunState.EndlessStagesCleared(). A group is reached by a played run that cleared every earlier group (a capped run
    /// does not reach the group past the cap) and passed when its three stages are cleared. failures = errors + capped runs +
    /// target mismatches + bad numbers + the self-checks of the endless part (mispredictions, refused commands, quote and roll
    /// mismatches): every one of them makes the invocation exit 1.
    /// </summary>
    static object EndlessSummary(RunLog[] logs, out int failures)
    {
        var won = logs.Where(l => l != null && l.endless != null).ToArray(); var all = won.Select(l => l.endless).ToArray();
        var played = all.Where(e => e.entered && e.error == null).ToArray(); var runs = played.Select(e => e.run).ToArray();
        int errors = all.Count(e => e.error != null), capped = all.Count(e => e.endlessCapped), refused = all.Count(e => !e.entered && e.error == null);
        int targetChecks = all.Sum(e => e.targetChecks), targetMismatch = all.Sum(e => e.targetMismatch), badNumbers = all.Sum(e => e.badNumbers);
        int predicted = runs.Sum(r => r.predicted), mispredicted = runs.Sum(r => r.mispredicted), rejected = runs.Sum(r => r.rejected), shopRejected = runs.Sum(r => r.shopRejected), quoteMismatch = runs.Sum(r => r.quoteMismatch), rollMismatch = runs.Sum(r => r.rollMismatch);
        int handsDealt = runs.Sum(r => r.stages.Sum(st => st.handRolls.Count));
        failures = errors + capped + targetMismatch + badNumbers + mispredicted + rejected + shopRejected + quoteMismatch + rollMismatch;
        Func<IEnumerable<int>, Dictionary<string, int>> hist = xs => xs.GroupBy(x => x).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(CultureInfo.InvariantCulture), g => g.Count());
        Func<IEnumerable<string>, Dictionary<string, int>> tally = ids => ids.GroupBy(x => x ?? "-").OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count());
        var groups = played.Select(e => (double)e.endlessGroupsCleared).ToArray(); var stagesCl = played.Select(e => (double)e.endlessStagesCleared).ToArray();
        int maxGroup = played.Length == 0 ? 0 : played.Max(e => e.endlessGroupsCleared) + 1;
        var byGroup = Enumerable.Range(1, Math.Max(0, maxGroup)).Select(g =>
        {
            int reached = played.Count(e => e.endlessStagesCleared >= 3 * (g - 1) && !(e.endlessCapped && g > e.maxGroups)), passed = played.Count(e => e.endlessStagesCleared >= 3 * g);
            return new { group = g, reached, passed, passPct = Pct(passed, reached) };
        }).ToArray();
        var endlessStages = runs.SelectMany(r => r.stages).ToArray();
        var byStage = endlessStages.GroupBy(st => st.endlessStage).OrderBy(g => g.Key).Select(g => new
        {
            endlessStage = g.Key, group = g.First().endlessGroup, kind = g.First().kind, reached = g.Count(), cleared = g.Count(st => st.cleared), clearPct = Pct(g.Count(st => st.cleared), g.Count()),
            powerOverTargetMedian = Median(g.Select(st => st.power / st.target)), safeOverTargetMedian = Median(g.Select(st => st.safe / st.target)), rawPowerOverTargetMedian = Median(g.Select(st => st.powerRaw / st.targetBase)),
            targetMedian = Median(g.Select(st => st.target)), riskAcceptedPct = Pct(g.Count(st => st.risk), g.Count(st => st.riskOffered))
        }).ToArray();
        var stopCards = played.SelectMany(e => e.enchantsAtStop).ToArray(); var winCards = played.SelectMany(e => e.enchantsAtWin).ToArray();
        var dl = runs.SelectMany(r => r.diamondLoot).ToArray(); var dlPicked = dl.Where(d => d.pick != "GOLD").ToArray(); var merges = runs.SelectMany(r => r.merges).ToArray();
        var b11 = played.Where(e => e.b11 != null).Select(e => e.b11).ToArray();
        Func<IEnumerable<double>, object> dist = xs => { var a = xs.Where(double.IsFinite).ToArray(); return new { n = a.Length, median = Median(a), p10 = Quantile(a, 0.10), p90 = Quantile(a, 0.90), min = a.Length == 0 ? double.NaN : a.Min(), max = a.Length == 0 ? double.NaN : a.Max() }; };
        var summary = new
        {
            wonRuns = won.Length, entered = all.Count(e => e.entered), refused, refusals = tally(all.Where(e => !e.entered && e.error == null).Select(e => e.refusal)), errors, capped, played = played.Length, maxGroups = all.Length == 0 ? 0 : all[0].maxGroups,
            // B10: groups cleared (whole groups), stages cleared, where and why the runs stopped.
            groupsCleared = new { median = Median(groups), p90 = Quantile(groups, 0.90), max = groups.Length == 0 ? double.NaN : groups.Max(), histogram = hist(played.Select(e => e.endlessGroupsCleared)) },
            stagesCleared = new { median = Median(stagesCl), p90 = Quantile(stagesCl, 0.90), max = stagesCl.Length == 0 ? double.NaN : stagesCl.Max(), histogram = hist(played.Select(e => e.endlessStagesCleared)) },
            group1PassPct = byGroup.Length == 0 ? double.NaN : byGroup[0].passPct, byGroup, byStage,
            stopReasons = tally(played.Select(e => e.stopReason)), stoppedAtByKind = tally(runs.Select(r => r.failKind)),
            // B10: every card's enchantments and the gold at the stop (and the enchantments at the win, for comparison).
            enchantmentsPerCardAtStop = hist(stopCards), enchantmentsPerCardAtWin = hist(winCards), enchantmentsPerCardMeanAtStop = stopCards.Length == 0 ? double.NaN : stopCards.Average(), enchantmentsPerCardMeanAtWin = winCards.Length == 0 ? double.NaN : winCards.Average(),
            goldAtStop = dist(played.Select(e => (double)e.goldAtStop)),
            // Endless diamond upgrades (L7) and merges; the loot planned per group.
            diamondLootDecisions = dl.Length, diamondLootGold = dl.Length - dlPicked.Length, diamondLootPicks = tally(dlPicked.Select(d => d.pick)), diamondLootByCycle = dl.GroupBy(d => d.cycle).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(CultureInfo.InvariantCulture), g => g.Count()),
            entryLoot = tally(played.Select(e => e.entryLoot)), merges = merges.Length, mergedCards = tally(merges.Select(m => m.id)), diamondsAtStop = tally(runs.SelectMany(r => r.diamondsFinal).Select(d => d.origin)),
            // B11: power without any enchantment / power, at the win and at the stop, and the change of the enchantments' share.
            b11 = new { hands = Runner.B11Hands, bareOverFullAtWin = dist(b11.Select(b => b.wonRatio)), bareOverFullAtStop = dist(b11.Select(b => b.stopRatio)),
                enchantShareAtWin = dist(b11.Select(b => 1 - b.wonRatio)), enchantShareAtStop = dist(b11.Select(b => 1 - b.stopRatio)), enchantShareGain = dist(b11.Select(b => b.wonRatio - b.stopRatio)),
                enchantmentsAtWinPerRun = dist(b11.Select(b => (double)b.wonEnchants)), enchantmentsAtStopPerRun = dist(b11.Select(b => (double)b.stopEnchants)) },
            // Self-checks of the endless part (all expected 0, except the counts of checks).
            targetChecks, targetMismatch, firstTargetMismatch = all.Select(e => e.firstTargetMismatch).FirstOrDefault(x => x != null), badNumbers, firstBadNumber = all.Select(e => e.firstBadNumber).FirstOrDefault(x => x != null),
            predicted, mispredicted, firstMisprediction = runs.Select(r => r.firstMisprediction).FirstOrDefault(x => x != null), rejected, firstRejection = runs.Select(r => r.firstRejection).FirstOrDefault(x => x != null),
            shopRejected, firstShopRejection = runs.Select(r => r.firstShopRejection).FirstOrDefault(x => x != null), quoteMismatch, rollMismatch, handsDealt,
            firstError = all.Select(e => e.error).FirstOrDefault(x => x != null),
            secondsMean = played.Length == 0 ? 0 : played.Average(e => e.seconds), secondsMax = played.Length == 0 ? 0 : played.Max(e => e.seconds)
        };
        Console.WriteLine($"\np1.1.6 endless: won runs {summary.wonRuns}, entered {summary.entered}, refused {refused}, errors {errors}, capped {capped} (cap {summary.maxGroups} groups), played {played.Length}");
        Console.WriteLine($"  groups cleared: median {summary.groupsCleared.median}, p90 {summary.groupsCleared.p90}, max {summary.groupsCleared.max}; histogram " + string.Join(" ", summary.groupsCleared.histogram.Select(kv => kv.Key + ":" + kv.Value))
            + $"; stages cleared median {summary.stagesCleared.median}, max {summary.stagesCleared.max}");
        Console.WriteLine("  by group (reached/passed pass%): " + string.Join("  ", byGroup.Select(g => $"{g.group}:{g.reached}/{g.passed} {g.passPct:F0}%")) + $"; group 1 pass {summary.group1PassPct:F1}%");
        Console.WriteLine("  by endless stage (reached/cleared, median power/target): " + string.Join("  ", byStage.Select(st => $"{st.endlessStage}{st.kind[0]}:{st.reached}/{st.cleared} {st.powerOverTargetMedian:F2}")));
        Console.WriteLine("  stop reasons: " + string.Join(" ", summary.stopReasons.Select(kv => kv.Key + ":" + kv.Value)) + "; stopped at stage kind: " + string.Join(" ", summary.stoppedAtByKind.Select(kv => kv.Key + ":" + kv.Value)));
        Console.WriteLine($"  enchantments per card at the stop: " + string.Join(" ", summary.enchantmentsPerCardAtStop.Select(kv => kv.Key + ":" + kv.Value)) + $" (mean {summary.enchantmentsPerCardMeanAtStop:F2}); at the win: " + string.Join(" ", summary.enchantmentsPerCardAtWin.Select(kv => kv.Key + ":" + kv.Value)) + $" (mean {summary.enchantmentsPerCardMeanAtWin:F2})");
        Console.WriteLine($"  endless diamond upgrades: {dl.Length} decisions ({dl.Length - dlPicked.Length} gold), picks " + string.Join(" ", summary.diamondLootPicks.Take(15).Select(kv => kv.Key + "x" + kv.Value)) + $"; merges {merges.Length}: " + string.Join(" ", summary.mergedCards.Take(15).Select(kv => kv.Key + "x" + kv.Value)));
        Console.WriteLine($"  B11 (power without enchantments / power, median p10-p90): at the win {Median(b11.Select(b => b.wonRatio)):F3} {Quantile(b11.Select(b => b.wonRatio), 0.1):F3}-{Quantile(b11.Select(b => b.wonRatio), 0.9):F3}, at the stop {Median(b11.Select(b => b.stopRatio)):F3} {Quantile(b11.Select(b => b.stopRatio), 0.1):F3}-{Quantile(b11.Select(b => b.stopRatio), 0.9):F3}; share gain (win ratio - stop ratio) median {Median(b11.Select(b => b.wonRatio - b.stopRatio)):F3}");
        Console.WriteLine($"  self-checks: targets {targetChecks} checked, {targetMismatch} mismatched" + (targetMismatch > 0 ? " (first: " + summary.firstTargetMismatch + ")" : "") + $"; bad numbers {badNumbers}" + (badNumbers > 0 ? " (first: " + summary.firstBadNumber + ")" : "")
            + $"; predictions {predicted}, mispredicted {mispredicted}" + (mispredicted > 0 ? " (first: " + summary.firstMisprediction + ")" : "") + $"; refused optional {rejected}, shop {shopRejected}" + (shopRejected > 0 ? " (first: " + summary.firstShopRejection + ")" : "")
            + $"; quote mismatches {quoteMismatch}; roll mismatches {rollMismatch} of {handsDealt} hands" + (errors > 0 ? "; first error: " + summary.firstError : ""));
        return summary;
    }

    // ------------------------------------------------------------------ runs
    static double Median(IEnumerable<double> xs) { var a = xs.OrderBy(x => x).ToArray(); return a.Length == 0 ? double.NaN : a[a.Length / 2]; }
    static double Pct(int part, int whole) => whole == 0 ? 0 : 100.0 * part / whole;
    static int Runs(uint first, int seeds, string outPath, bool weak, string configPath)
    {
        var logs = new RunLog[seeds]; int done = 0; var sw = System.Diagnostics.Stopwatch.StartNew(); Runner.EndlessProgress = seeds <= 32;
        // p1.2.0: a run usually takes about a minute. One that takes five is named once a minute with where it is.
        var active = new System.Collections.Concurrent.ConcurrentDictionary<uint, Runner>();
        using var watch = new Timer(_ => { foreach (var a in active) { string at = a.Value.Slow(300); if (at != null) Console.WriteLine("  slow: seed " + a.Key + " " + at); } }, null, 60000, 60000);
        Parallel.For(0, seeds, Par, i =>
        {
            var runner = new Runner(cfg, P, new BotOptions { weak = weak }); active[first + (uint)i] = runner;
            try { logs[i] = runner.Play(first + (uint)i); }
            catch (Exception e) { Console.WriteLine("seed " + (first + (uint)i) + " ERROR " + e.Message); logs[i] = new RunLog { seed = first + (uint)i, fail = "ERROR:" + e.Message }; }
            active.TryRemove(first + (uint)i, out _); int d = Interlocked.Increment(ref done); if (d % 20 == 0) Console.WriteLine($"  {d}/{seeds} runs, {sw.Elapsed.TotalSeconds:F0}s");
            // A small batch (a smoke run) names every finished seed, so a run that does not end can be told apart.
            if (seeds <= 32) Console.WriteLine($"  seed {first + (uint)i} done: {(logs[i].won ? "won" : "reached " + logs[i].reached)}{(logs[i].endless != null ? "; endless " + EndlessLine(logs[i].endless) : "")}, {logs[i].seconds:F0}s{(logs[i].endless != null ? " + " + logs[i].endless.seconds.ToString("F0", CultureInfo.InvariantCulture) + "s" : "")}");
        });
        var ok = logs.Where(l => l.fail == null || !l.fail.StartsWith("ERROR")).ToArray();
        double winRate = 100.0 * ok.Count(l => l.won) / Math.Max(1, ok.Length);
        // p1.1.6 W5C: an error of a run's endless part (an exception, or the group cap reached) is an error of the invocation; the
        // run's main line still counts in every main-line figure below (runs = the runs whose main line ran without an error).
        int endlessErrors = ok.Count(l => l.endless != null && (l.endless.error != null || l.endless.endlessCapped));
        Console.WriteLine($"\nruns={ok.Length} errors={seeds - ok.Length + endlessErrors}{(Runner.Endless ? $" (main line {seeds - ok.Length}, endless {endlessErrors})" : "")} wins={ok.Count(l => l.won)} ({winRate:F1}%) difficulty={Difficulty} startSet={StartSet}{(Runner.Grant.Length > 0 ? " grant=" + string.Join(",", Runner.Grant) : "")} bot={(weak ? "weak" : Runner.Prepared ? "planner+prepared" : "planner")}{(Runner.NoDiamondPick ? "+noDiamondPick" : "")}{(Runner.Endless ? " endless(max " + Runner.EndlessMaxGroups + " groups)" : "")} seeds={first}..{first + (uint)seeds - 1} time={sw.Elapsed.TotalSeconds:F0}s");
        if (Runner.PersonaScript != null)
        {
            // p1.1.2 W5b: formed = two core cards by stage 10; the clear rate of formed and not formed runs.
            var formed = ok.Where(l => l.formed).ToArray(); var lost = ok.Where(l => !l.formed).ToArray();
            var stagesFormed = formed.Select(l => l.formedStage).OrderBy(x => x).ToArray();
            Console.WriteLine($"persona {Runner.PersonaScript.id} ({Runner.PersonaScript.name}): formed {formed.Length}/{ok.Length} ({100.0 * formed.Length / Math.Max(1, ok.Length):F1}%), " +
                $"clear formed {100.0 * formed.Count(l => l.won) / Math.Max(1, formed.Length):F1}%, not formed {100.0 * lost.Count(l => l.won) / Math.Max(1, lost.Length):F1}%, " +
                $"formed by stage (median) {(stagesFormed.Length == 0 ? 0 : stagesFormed[stagesFormed.Length / 2])}, core cards at the end (mean) {ok.Average(l => (double)l.coreAtEnd):F2}");
        }
        int predicted = logs.Sum(l => l.predicted), mispredicted = logs.Sum(l => l.mispredicted), rejected = logs.Sum(l => l.rejected), quoteMismatch = logs.Sum(l => l.quoteMismatch);
        int shopRejected = logs.Sum(l => l.shopRejected);
        Console.WriteLine($"planner self-check: {predicted} real submissions predicted (builds without C53), {mispredicted} scored differently by the session" + (mispredicted > 0 ? "; first: " + logs.First(l => l.mispredicted > 0).firstMisprediction : ""));
        Console.WriteLine($"optional commands refused by the session: {rejected}" + (rejected > 0 ? "; first: " + logs.First(l => l.rejected > 0).firstRejection : ""));
        Console.WriteLine($"shop commands refused by the session: {shopRejected}" + (shopRejected > 0 ? "; first: " + logs.First(l => l.shopRejected > 0).firstShopRejection : ""));
        Console.WriteLine($"stage previews whose quoted budgets differ from the rules: {quoteMismatch}" + (quoteMismatch > 0 ? "; first: " + logs.First(l => l.quoteMismatch > 0).firstQuoteMismatch : ""));
        // p1.1.6 W5B: every hand as dealt against the bot's own roll budget (the starting set's rolls included).
        int rollMismatch = logs.Sum(l => l.rollMismatch), handsDealt = ok.Sum(l => l.stages.Sum(st => st.handRolls.Count));
        Console.WriteLine($"hands dealt with other rolls than the bot's budget: {rollMismatch} of {handsDealt}" + (rollMismatch > 0 ? "; first: " + logs.First(l => l.rollMismatch > 0).firstRollMismatch : ""));
        Console.WriteLine("slowest runs: " + string.Join(" ", ok.OrderByDescending(l => l.seconds).Take(5).Select(l => $"{l.seed}:{l.seconds:F0}s")) + $"  sum of run times={ok.Sum(l => l.seconds):F0}s (shop {ok.Sum(l => l.secShop):F0}s, stage select {ok.Sum(l => l.secPreview):F0}s, hands {ok.Sum(l => l.secHands):F0}s; {ok.Sum(l => (long)l.powerCalls)} power estimates took {ok.Sum(l => l.secPower):F0}s)");
        Console.WriteLine("power estimates by purpose: " + string.Join("  ", ok.SelectMany(l => l.powerSecondsBy.Keys).Distinct().OrderBy(k => k).Select(k => $"{k}: {ok.Sum(l => l.powerCallsBy.GetValueOrDefault(k))} calls {ok.Sum(l => l.powerSecondsBy.GetValueOrDefault(k)):F0}s")));
        Console.WriteLine("stage\tkind\ttarget\treach%\tclear%\tsubs\tscore/target(med,cleared)\tpower/target(med)\tgoldStart\tincome(reward+unused+interest+inStage+ctl)\tspent\tgoldLeave\tctrl\tslots\tdice\trisk%");
        var stageRows = new List<object>(); var clearByStage = new double[cfg.stages.Length + 1]; var powerByStage = new double[cfg.stages.Length + 1];
        var all = ok.SelectMany(l => l.stages).ToArray();
        for (int k = 1; k <= cfg.stages.Length; k++)
        {
            var at = all.Where(s => s.stage == k).ToArray(); if (at.Length == 0) break;
            var cl = at.Where(s => s.cleared).ToArray();
            double reach = 100.0 * at.Length / ok.Length, clear = 100.0 * cl.Length / at.Length;
            var row = new
            {
                stage = k, kind = cfg.stages[k - 1].stageKind, target = Target(k - 1), reach, clear, subs = cl.Length == 0 ? 0 : cl.Average(s => s.subsUsed),
                overkill = Median(cl.Select(s => s.score / s.target)), power = Median(at.Select(s => s.power / s.target)), safePower = Median(at.Select(s => s.safe / s.target)),
                powerRaw = Median(at.Select(s => s.powerRaw / s.targetBase)), safePowerRaw = Median(at.Select(s => s.safeRaw / s.targetBase)),
                goldStart = at.Average(s => s.goldStart), reward = cl.Length == 0 ? 0 : cl.Average(s => s.reward), unused = cl.Length == 0 ? 0 : cl.Average(s => s.unused),
                interest = cl.Length == 0 ? 0 : cl.Average(s => s.interest), pig = cl.Length == 0 ? 0 : cl.Average(s => s.pig), ctlIncome = cl.Length == 0 ? 0 : cl.Average(s => s.ctlIncome), spent = cl.Length == 0 ? 0 : cl.Average(s => s.spent),
                goldLeave = cl.Length == 0 ? 0 : cl.Average(s => s.goldAfterShop), ctrl = at.Average(s => s.ctrl), slots = at.Average(s => s.slots), dice = at.Average(s => s.dice), risk = 100.0 * at.Count(s => s.risk) / at.Length
            };
            stageRows.Add(row); clearByStage[k] = clear; powerByStage[k] = row.power;
            Console.WriteLine($"{k}\t{row.kind}\t{row.target}\t{reach:F0}\t{clear:F0}\t{row.subs:F2}\t{row.overkill:F2}\t{row.power:F2}\t{row.goldStart:F1}\t{row.reward:F1}+{row.unused:F1}+{row.interest:F1}+{row.pig:F1}+{row.ctlIncome:F1}\t{row.spent:F1}\t{row.goldLeave:F1}\t{row.ctrl:F1}\t{row.slots:F1}\t{row.dice:F1}\t{row.risk:F0}");
        }

        // ---- stage kinds, pressure challenge ----
        Console.WriteLine("\nclear rate by stage kind (stages reached / cleared):");
        var kindRows = new List<object>();
        foreach (string kind in new[] { "normal", "pressure", "boss" })
        {
            var at = all.Where(s => s.kind == kind).ToArray(); int cl = at.Count(s => s.cleared);
            Console.WriteLine($"  {kind,-9} reached {at.Length,5}  cleared {cl,5}  {Pct(cl, at.Length):F1}%");
            kindRows.Add(new { kind, reached = at.Length, cleared = cl, clearPct = Pct(cl, at.Length) });
        }
        var offered = all.Where(s => s.riskOffered).ToArray(); var taken = offered.Where(s => s.risk).ToArray(); var declined = offered.Where(s => !s.risk).ToArray();
        Console.WriteLine($"pressure challenge (x1.5 target, reward {cfg.riskStageReward}): offered {offered.Length}, accepted {taken.Length} ({Pct(taken.Length, offered.Length):F1}%), cleared when accepted {Pct(taken.Count(s => s.cleared), taken.Length):F1}%, cleared when declined {Pct(declined.Count(s => s.cleared), declined.Length):F1}%");
        Console.WriteLine("  accepted % by stage: " + string.Join(" ", offered.GroupBy(s => s.stage).OrderBy(g => g.Key).Select(g => g.Key + ":" + Pct(g.Count(s => s.risk), g.Count()).ToString("F0"))));
        var pressure = new { offered = offered.Length, accepted = taken.Length, acceptedPct = Pct(taken.Length, offered.Length), clearedWhenAcceptedPct = Pct(taken.Count(s => s.cleared), taken.Length), clearedWhenDeclinedPct = Pct(declined.Count(s => s.cleared), declined.Length),
            byStage = offered.GroupBy(s => s.stage).OrderBy(g => g.Key).Select(g => new { stage = g.Key, offered = g.Count(), accepted = g.Count(s => s.risk), clearedWhenAccepted = g.Count(s => s.risk && s.cleared) }).ToArray() };

        // ---- boss modifiers ----
        Console.WriteLine("\nboss modifiers (faced = boss stages entered with it; lifted = by C131 or I08; clear% counts every stage faced; power = median estimate / target with the modifier in force; raw = without it):");
        Console.WriteLine("id\tname\ttier\tfaced\tlifted\tclear%\tpower/target\traw power/target\tloss%");
        var bossRows = new List<object>();
        foreach (var mdef in cfg.bossModifiers)
        {
            var at = all.Where(s => s.modifier == mdef.id).ToArray(); if (at.Length == 0) { bossRows.Add(new { id = mdef.id, name = mdef.displayName, tier = mdef.tier, effects = mdef.effects, faced = 0, lifted = 0, cleared = 0, clearPct = double.NaN, powerOverTarget = double.NaN, rawPowerOverTarget = double.NaN, lossPct = double.NaN }); continue; }
            int cl = at.Count(s => s.cleared), lifted = at.Count(s => s.nullifiedBy != null);
            double pm = Median(at.Select(s => s.powerMod / s.targetMod)), pr = Median(at.Select(s => s.powerRaw / s.targetBase)), loss = Median(at.Select(s => 100 * (1 - s.powerMod / s.targetMod / (s.powerRaw / s.targetBase))));
            Console.WriteLine($"{mdef.id}\t{mdef.displayName}\t{mdef.tier}\t{at.Length}\t{lifted}\t{Pct(cl, at.Length):F0}\t{pm:F2}\t{pr:F2}\t{loss:F0}");
            bossRows.Add(new { id = mdef.id, name = mdef.displayName, tier = mdef.tier, effects = mdef.effects, faced = at.Length, lifted, cleared = cl, clearPct = Pct(cl, at.Length), powerOverTarget = pm, rawPowerOverTarget = pr, lossPct = loss });
        }
        // ---- --lab: every modifier of the cycle's pool on the same builds ----
        var labRows = new List<object>();
        if (all.Any(s => s.lab != null))
        {
            Console.WriteLine("\nmodifier lab (the build that reached each boss stage, valued under every modifier its cycle could have drawn; loss = share of power taken away; ordered = after moving the least-missed controllers left):");
            Console.WriteLine("id\tname\ttier\tbuilds\tloss% median\tp25\tp75\tshare of builds losing >=50%\tordered loss% median");
            double Q(IEnumerable<double> v, double q) { var a = v.OrderBy(x => x).ToArray(); return a.Length == 0 ? double.NaN : a[(int)Math.Min(a.Length - 1, Math.Floor(q * a.Length))]; }
            foreach (var mdef in cfg.bossModifiers)
            {
                var v = all.Where(s => s.lab != null && s.lab.ContainsKey(mdef.id)).Select(s => 100 * s.lab[mdef.id]).ToArray(); if (v.Length == 0) continue;
                var o = all.Where(s => s.labOrdered != null && s.labOrdered.ContainsKey(mdef.id)).Select(s => 100 * s.labOrdered[mdef.id]).ToArray();
                double med = Median(v), p25 = Q(v, 0.25), p75 = Q(v, 0.75), heavy = Pct(v.Count(x => x >= 50), v.Length), ordered = o.Length == 0 ? double.NaN : Median(o);
                Console.WriteLine($"{mdef.id}\t{mdef.displayName}\t{mdef.tier}\t{v.Length}\t{med:F0}\t{p25:F0}\t{p75:F0}\t{heavy:F0}\t{(o.Length == 0 ? "-" : ordered.ToString("F0"))}");
                labRows.Add(new { id = mdef.id, name = mdef.displayName, tier = mdef.tier, builds = v.Length, lossMedianPct = med, lossP25Pct = p25, lossP75Pct = p75, heavyPct = heavy, orderedLossMedianPct = ordered });
            }
        }
        var never = cfg.bossModifiers.Where(mdef => !all.Any(s => s.modifier == mdef.id)).Select(mdef => mdef.id).ToArray();
        if (never.Length > 0) Console.WriteLine("never faced: " + string.Join(" ", never));
        Console.WriteLine("by tier: " + string.Join("  ", cfg.bossModifiers.GroupBy(mdef => mdef.tier).OrderBy(g => g.Key).Select(g => { var at = all.Where(s => s.modifier != null && g.Any(mdef => mdef.id == s.modifier)).ToArray(); return $"tier {g.Key}: faced {at.Length}, clear {Pct(at.Count(s => s.cleared), at.Length):F1}%"; })));

        // ---- loot and gifts ----
        Console.WriteLine("\nboss loot (offered = shops with that loot kind; picks = offers taken; gold = took the gold option; none = took nothing):");
        var lootRows = new List<object>();
        foreach (var kind in cfg.lootKinds)
        {
            var at = all.Where(s => s.lootKind == kind.id).ToArray(); int gold = at.Count(s => s.lootTaken.Contains("GOLD")), none = at.Count(s => s.lootTaken.Count == 0);
            var picks = at.SelectMany(s => s.lootTaken).Where(x => x != "GOLD").Select(x => x.Split('(')[0]).GroupBy(x => x).OrderByDescending(g => g.Count()).ToArray();
            Console.WriteLine($"  {kind.id} {kind.displayName}\toffered {at.Length}\ttook offers in {at.Length - gold - none} ({Pct(at.Length - gold - none, at.Length):F0}%)\tgold {gold} ({Pct(gold, at.Length):F0}%)\tnone {none}\tpicks: " + string.Join(" ", picks.Take(12).Select(g => g.Key + "x" + g.Count())));
            int picksTaken = at.Sum(s => s.lootPicks), picksAvailable = at.Sum(s => s.lootPicksAvailable);
            var pickCountHistogram = at.GroupBy(s => s.lootPicks).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.Count());
            Console.WriteLine($"    picks taken {picksTaken}/{picksAvailable}; per-shop counts: " + string.Join(" ", pickCountHistogram.Select(kv => kv.Key + ":" + kv.Value)));
            lootRows.Add(new { id = kind.id, name = kind.displayName, offered = at.Length, tookOffers = at.Length - gold - none, tookGold = gold, tookNothing = none, picks = picks.ToDictionary(g => g.Key, g => g.Count()),
                picksTaken, picksAvailable, pickCountHistogram, decisions = at.GroupBy(s => s.lootDecision ?? "none").ToDictionary(g => g.Key, g => g.Count()) });
        }
        var giftPicks = all.SelectMany(s => s.gifts).GroupBy(x => x).OrderByDescending(g => g.Count()).ToArray();
        Console.WriteLine("controller gifts taken (C111 items, C113 die upgrades): " + (giftPicks.Length == 0 ? "none" : string.Join(" ", giftPicks.Select(g => g.Key + "x" + g.Count()))));
        var itemUse = all.SelectMany(s => s.items).GroupBy(x => x).OrderBy(g => g.Key).ToArray();
        Console.WriteLine("items used per run: " + string.Join(" ", itemUse.Select(g => $"{g.Key}:{g.Count() / (double)ok.Length:F2}")));

        // ---- purchases and per-card statistics ----
        var bought = new Dictionary<string, List<int>>(); var endWin = new Dictionary<string, int>(); var endAll = new Dictionary<string, int>();
        var shown = new Dictionary<string, int>(); var looted = new Dictionary<string, int>(); var granted = new Dictionary<string, int>();
        foreach (var l in ok)
        {
            foreach (var s in l.stages)
            {
                foreach (string b in s.bought) { string id = b.Split(':', '(')[0]; if (!bought.TryGetValue(id, out var li)) bought[id] = li = new List<int>(); li.Add(s.stage); }
                foreach (string c in s.offered) shown[c] = shown.GetValueOrDefault(c) + 1;
                foreach (string c in s.lootTaken.Where(x => x.StartsWith("C"))) { string id = c.Split(':', '(')[0]; looted[id] = looted.GetValueOrDefault(id) + 1; }
                foreach (string c in s.granted) granted[c] = granted.GetValueOrDefault(c) + 1;
            }
            var last = l.stages.LastOrDefault(); if (last == null) continue;
            foreach (string c in last.controllers.Select(x => x.Split(':')[0]).Distinct()) { endAll[c] = endAll.GetValueOrDefault(c) + 1; if (l.won) endWin[c] = endWin.GetValueOrDefault(c) + 1; }
        }
        // Acquisition events count only copies added while another instance is still held. Final copies use the
        // actual terminal state, since cards may be destroyed after the last stage's entry snapshot.
        var duplicateShelf = all.SelectMany(s => s.duplicateBought).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        var duplicateLoot = all.SelectMany(s => s.duplicateLoot).GroupBy(id => id).ToDictionary(g => g.Key, g => g.Count());
        int shelfCopies = duplicateShelf.Values.Sum(), lootCopies = duplicateLoot.Values.Sum();
        int shelfAcquired = bought.Where(kv => cfg.controllers.Any(c => c.id == kv.Key)).Sum(kv => kv.Value.Count), lootAcquired = looted.Values.Sum();
        object TerminalCopies(string outcome, RunLog[] at)
        {
            int total = at.Sum(l => l.finalCopies.Values.Sum()), extra = at.Sum(l => l.finalCopies.Values.Sum(n => Math.Max(0, n - 1)));
            int withDuplicates = at.Count(l => l.finalCopies.Values.Any(n => n > 1));
            Console.WriteLine($"  terminal {outcome}: runs={at.Length} total copies={total} extra copies={extra} runs with duplicates={withDuplicates}");
            return new { runs = at.Length, totalCopies = total, extraCopies = extra, runsWithDuplicates = withDuplicates,
                copiesPerRun = at.Length == 0 ? 0 : total / (double)at.Length, extraCopiesPerRun = at.Length == 0 ? 0 : extra / (double)at.Length,
                extraCopiesHistogram = at.GroupBy(l => l.finalCopies.Values.Sum(n => Math.Max(0, n - 1))).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.Count()),
                maxSameNameCopiesHistogram = at.GroupBy(l => l.finalCopies.Values.DefaultIfEmpty(0).Max()).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.Count()) };
        }
        Console.WriteLine($"\nduplicate acquisitions: shelf={shelfCopies}/{shelfAcquired} ({Pct(shelfCopies, shelfAcquired):F2}%), loot={lootCopies}/{lootAcquired} ({Pct(lootCopies, lootAcquired):F2}%)");
        var terminalDeath = TerminalCopies("death", ok.Where(l => !l.won).ToArray()); var terminalWin = TerminalCopies("win", ok.Where(l => l.won).ToArray());
        var duplicateCards = cfg.controllers.Select(c => new {
            id = c.id, name = c.displayName, shelf = duplicateShelf.GetValueOrDefault(c.id), loot = duplicateLoot.GetValueOrDefault(c.id),
            terminalCopiesAtDeath = ok.Where(l => !l.won).Sum(l => l.finalCopies.GetValueOrDefault(c.id)),
            terminalCopiesAtWin = ok.Where(l => l.won).Sum(l => l.finalCopies.GetValueOrDefault(c.id)),
            terminalExtraCopies = ok.Sum(l => Math.Max(0, l.finalCopies.GetValueOrDefault(c.id) - 1)),
            terminalRunsWithDuplicates = ok.Count(l => l.finalCopies.GetValueOrDefault(c.id) > 1),
            maxTerminalCopies = ok.Select(l => l.finalCopies.GetValueOrDefault(c.id)).DefaultIfEmpty(0).Max()
        }).OrderByDescending(c => c.shelf + c.loot).ThenByDescending(c => c.terminalExtraCopies).ThenBy(c => c.id).ToArray();
        Console.WriteLine("most duplicated cards (shelf+loot acquisitions): " + string.Join(" ", duplicateCards.Where(c => c.shelf + c.loot > 0).Take(15).Select(c => $"{c.id}:{c.shelf}+{c.loot}")));
        var duplicates = new { shelf = new { duplicateCopies = shelfCopies, acquiredCopies = shelfAcquired, pct = Pct(shelfCopies, shelfAcquired) },
            loot = new { duplicateCopies = lootCopies, acquiredCopies = lootAcquired, pct = Pct(lootCopies, lootAcquired) }, atDeath = terminalDeath, atWin = terminalWin, cards = duplicateCards };
        int wins = Math.Max(1, ok.Count(l => l.won));
        Console.WriteLine("\nother purchases\tperRun\tavgStage");
        var itemRows = new List<object>();
        foreach (var kv in bought.Where(x => !x.Key.StartsWith("C") || x.Key.Length < 3 || !char.IsDigit(x.Key[1])).OrderByDescending(x => x.Value.Count))
        {
            Console.WriteLine($"{kv.Key}\t{kv.Value.Count / (double)ok.Length:F2}\t{kv.Value.Average():F1}");
            itemRows.Add(new { id = kv.Key, name = "", perRun = kv.Value.Count / (double)ok.Length, avgStage = kv.Value.Average(), finalPct = 0.0, winPct = 0.0 });
        }
        Console.WriteLine("\ncontroller\trarity\tprice\tshownPerRun\tboughtPerRun\tbuy%ofShown\tlootPerRun\tgrantedPerRun\tavgStage\tinFinalBuild%\tinWinningBuild%");
        var cardRows = new List<object>();
        foreach (var c in cfg.controllers.OrderByDescending(c => (bought.TryGetValue(c.id, out var li) ? li.Count : 0) + looted.GetValueOrDefault(c.id)))
        {
            int nb = bought.TryGetValue(c.id, out var stagesBought) ? stagesBought.Count : 0, ns = shown.GetValueOrDefault(c.id), nl = looted.GetValueOrDefault(c.id), ng = granted.GetValueOrDefault(c.id);
            double fin = 100.0 * endAll.GetValueOrDefault(c.id) / ok.Length, win = 100.0 * endWin.GetValueOrDefault(c.id) / wins, avg = nb == 0 ? double.NaN : stagesBought.Average();
            Console.WriteLine($"{c.id} {c.displayName}\t{c.rarity}\t{c.buyPrice}\t{ns / (double)ok.Length:F2}\t{nb / (double)ok.Length:F2}\t{Pct(nb, ns):F0}\t{nl / (double)ok.Length:F2}\t{ng / (double)ok.Length:F2}\t{avg:F1}\t{fin:F0}\t{win:F0}");
            var row = new { id = c.id, name = c.displayName, rarity = c.rarity, price = c.buyPrice, generation = Generation(Num(c.id)), shownPerRun = ns / (double)ok.Length, perRun = nb / (double)ok.Length, buyPctOfShown = Pct(nb, ns), lootPerRun = nl / (double)ok.Length, grantedPerRun = ng / (double)ok.Length, avgStage = avg, finalPct = fin, winPct = win };
            cardRows.Add(row); if (nb > 0) itemRows.Add(new { id = c.id, name = c.displayName, perRun = row.perRun, avgStage = avg, finalPct = fin, winPct = win });
        }
        var neverBought = cfg.controllers.Select(c => c.id).Where(id => !bought.ContainsKey(id)).ToArray();
        Console.WriteLine("\ncontrollers never bought: " + string.Join(" ", neverBought));
        Console.WriteLine("\nmost present in winning builds (share of winning runs holding it at the last stage):");
        Func<string, string> nameOf = id => cfg.controllers.FirstOrDefault(c => c.id == id)?.displayName ?? "";
        var winRows = endWin.OrderByDescending(x => x.Value).Take(20).Select(x => new { id = x.Key, name = nameOf(x.Key), winPct = 100.0 * x.Value / wins }).ToArray();
        Console.WriteLine("  " + string.Join("  ", winRows.Select(r => $"{r.id} {r.name} {r.winPct:F0}%")));

        // ---- deaths ----
        var deathList = ok.Where(l => !l.won).GroupBy(l => l.reached).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count());
        Console.WriteLine("\ndeaths by stage: " + string.Join(" ", deathList.Select(g => g.Key + ":" + g.Value)));
        int deathsTotal = Math.Max(1, deathList.Values.Sum()); int blocks = (cfg.stages.Length + 3) / 4;
        var blockShare = Enumerable.Range(0, blocks).Select(bk => 100.0 * deathList.Where(g => (g.Key - 1) / 4 == bk).Sum(g => g.Value) / deathsTotal).ToArray();
        Console.WriteLine("death share by four-stage block (% of all deaths): " + string.Join("  ", blockShare.Select((x, bk) => $"{bk * 4 + 1}-{bk * 4 + 4}: {x:F0}%")));
        Console.WriteLine("death share by four-stage block (% of all runs):   " + string.Join("  ", blockShare.Select((x, bk) => $"{bk * 4 + 1}-{bk * 4 + 4}: {x * deathsTotal / ok.Length:F0}%")));
        var deathsByKind = ok.Where(l => !l.won).GroupBy(l => cfg.stages[Math.Max(1, l.reached) - 1].stageKind).ToDictionary(g => g.Key, g => g.Count());
        Console.WriteLine("deaths by stage kind: " + string.Join(" ", deathsByKind.Select(g => g.Key + ":" + g.Value)));
        int lastStage = cfg.stages.Length; var final = all.Where(s => s.stage == lastStage).ToArray();
        double lastRaw = Median(final.Select(s => s.powerRaw / s.targetBase)), lastMod = Median(final.Select(s => s.powerMod / Math.Max(1, s.targetMod)));
        Console.WriteLine($"stage {lastStage}: median power/target before the final-boss modifier {lastRaw:F2}, with it {lastMod:F2}   clear% stages 1-{lastStage}: " + string.Join(" ", Enumerable.Range(1, lastStage).Select(k => clearByStage[k].ToString("F0"))));
        Console.WriteLine("fail reasons: " + string.Join(" ", ok.Where(l => !l.won).GroupBy(l => l.fail ?? "?").Select(g => g.Key + ":" + g.Count())));

        // ---- p1.1.1: what the target calibration and the BX checks read ----
        var blockRows = Enumerable.Range(0, blocks).Select(bk =>
        {
            var at = all.Where(s => (s.stage - 1) / 4 == bk).ToArray();
            return new { block = $"{bk * 4 + 1}-{bk * 4 + 4}", stagesEntered = at.Length, powerOverTargetMedian = Median(at.Select(s => s.power / s.target)), safeOverTargetMedian = Median(at.Select(s => s.safe / s.target)),
                handMeanOverTargetMedian = Median(at.Select(s => s.handMeanOverTarget)), handP25OverTargetMedian = Median(at.Select(s => s.handP25OverTarget)), bestHandOverTargetMedian = Median(at.Where(s => s.cleared).Select(s => s.bestHand / s.target)) };
        }).ToArray();
        Console.WriteLine("\np1.1.1 power / target by four-stage block (median over the stages entered; power = mean hand x submissions; hand = one mean hand; p25 = one 25th-percentile hand):");
        foreach (var r in blockRows) Console.WriteLine($"  {r.block,-6} entered {r.stagesEntered,4}  power {r.powerOverTargetMedian:F2}  safe {r.safeOverTargetMedian:F2}  hand {r.handMeanOverTargetMedian:F2}  p25 hand {r.handP25OverTargetMedian:F2}  best real hand (cleared) {r.bestHandOverTargetMedian:F2}");
        double secondsPerRun = ok.Length == 0 ? 0 : ok.Average(l => l.seconds);
        Console.WriteLine($"seconds per run (mean): {secondsPerRun:F1}   reached by stage: " + string.Join(" ", Enumerable.Range(1, lastStage).Select(k => k + ":" + ok.Count(l => l.reached >= k))));
        var ups = all.SelectMany(s => s.upgrades).ToArray(); double perRun = 1.0 / Math.Max(1, ok.Length); int shopsVisited = all.Count(s => s.cleared && s.stage < lastStage);
        var upgradeSummary = new
        {
            shopsVisited, transactionsPerRun = ups.Length * perRun, shelfPerRun = ups.Count(u => u.via == "shelf") * perRun, selfPerRun = ups.Count(u => u.via == "self") * perRun, freePerRun = ups.Count(u => u.via == "free") * perRun,
            gildTransactionsPerRun = ups.Count(u => u.id == "U06") * perRun, gildFacesPerRun = ups.Where(u => u.id == "U06").Sum(u => u.faces) * perRun, twoFaceSharePct = Pct(ups.Count(u => u.faces == 2), ups.Count(u => u.faces >= 1)),
            goldSpentPerRun = ups.Sum(u => u.price) * perRun, byUpgrade = ups.GroupBy(u => u.id).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count() * perRun),
            shopsWithSelfUpgradePct = Pct(all.Count(s => s.upgrades.Any(u => u.via == "self")), shopsVisited), shopsWithTwoSelfUpgradesPct = Pct(all.Count(s => s.upgrades.Count(u => u.via == "self") >= 2), shopsVisited),
            goldFacesAtLastStageEnteredMedian = Median(ok.Where(l => l.stages.Count > 0).Select(l => (double)l.stages[l.stages.Count - 1].goldFaces))
        };
        Console.WriteLine($"die upgrades per run: {upgradeSummary.transactionsPerRun:F1} (shelf {upgradeSummary.shelfPerRun:F1}, self-selected {upgradeSummary.selfPerRun:F1}, free {upgradeSummary.freePerRun:F1}); gilding {upgradeSummary.gildTransactionsPerRun:F1} transactions / {upgradeSummary.gildFacesPerRun:F1} faces; gold spent {upgradeSummary.goldSpentPerRun:F1}; shops with a self-selected upgrade {upgradeSummary.shopsWithSelfUpgradePct:F0}%; by upgrade: " + string.Join(" ", upgradeSummary.byUpgrade.Select(k => $"{k.Key}:{k.Value:F1}")));
        var unlockSummary = new { freePerRun = ok.Sum(l => l.unlocksFree) * perRun, keyRingPerRun = ok.Sum(l => l.unlocksKey) * perRun, runsWithUnlock = ok.Count(l => l.unlocksFree + l.unlocksKey > 0), glassBrokenPerRun = all.Sum(s => s.glassBroken) * perRun };
        Console.WriteLine($"unlocks per run: free (C154) {unlockSummary.freePerRun:F2}, key ring (I13) {unlockSummary.keyRingPerRun:F2}; runs that unlocked at least once: {unlockSummary.runsWithUnlock}; glass dice broken per run: {unlockSummary.glassBrokenPerRun:F2}");
        var shelfRows = all.Where(s => s.shelf.Count > 0).GroupBy(s => s.shopCycle).OrderBy(g => g.Key).Select(g =>
        {
            var offers = g.SelectMany(s => s.shelf).ToArray();
            return new { cycle = g.Key, shops = g.Count(), offers = offers.Length, enchantedPct = Pct(offers.Count(o => o.enchant != "none"), offers.Length), affordablePct = Pct(offers.Count(o => o.affordable), offers.Length),
                enchantedAffordablePct = Pct(offers.Count(o => o.enchant != "none" && o.affordable), offers.Count(o => o.enchant != "none")), meanPrice = offers.Length == 0 ? double.NaN : offers.Average(o => (double)o.price), meanGold = g.Average(s => (double)s.shelfGold) };
        }).ToArray();
        Console.WriteLine("first shelf by shop cycle (cycle: shops, offers, enchanted %, affordable %, mean price, mean gold; the cycle-1/2 cheap guarantee card is included): " + string.Join("  ", shelfRows.Select(r => $"{r.cycle}: {r.shops}/{r.offers}/{r.enchantedPct:F0}%/{r.affordablePct:F0}%/{r.meanPrice:F1}/{r.meanGold:F0}")));
        var shareRows = all.Where(s => s.growthShare != null).SelectMany(s => s.growthShare.Select(kv => new { id = kv.Key.Substring(kv.Key.IndexOf(':') + 1), s.stage, share = kv.Value })).GroupBy(x => x.id).OrderBy(g => g.Key)
            .Select(g => new { id = g.Key, name = cfg.Controller(g.Key).displayName, samples = g.Count(), powerWithoutOverWithMedian = Median(g.Select(x => x.share)), powerWithoutOverWithMin = g.Min(x => x.share) }).ToArray();
        Console.WriteLine("growth cards at boss stages (power without the card / with it; median, lowest, samples): " + string.Join("  ", shareRows.Select(r => $"{r.id}:{r.powerWithoutOverWithMedian:F2}/{r.powerWithoutOverWithMin:F2}/{r.samples}")));
        var cultivation = ok.SelectMany(l => l.finalBuild.Where(c => cfg.Controller(c.id).isCultivation).Select(c => new { c.id, c.cultivated, stagesHeld = l.stages.Count(s => s.build.Any(b => b.instanceId == c.instanceId)) })).GroupBy(x => x.id).OrderBy(g => g.Key)
            .Select(g => new { id = g.Key, name = cfg.Controller(g.Key).displayName, heldAtEnd = g.Count(), facesChangedMedian = Median(g.Select(x => (double)x.cultivated)), stagesHeldMedian = Median(g.Select(x => (double)x.stagesHeld)) }).ToArray();
        Console.WriteLine("cultivation cards held at the end (card: copies, faces rewritten median, stages held median): " + string.Join("  ", cultivation.Select(r => $"{r.id}:{r.heldAtEnd}/{r.facesChangedMedian:F0}/{r.stagesHeldMedian:F0}")));
        var v111 = new { secondsPerRun, reachedByStage = Enumerable.Range(1, lastStage).Select(k => ok.Count(l => l.reached >= k)).ToArray(), blocks = blockRows, dieUpgrades = upgradeSummary, unlocks = unlockSummary, firstShelfByCycle = shelfRows, growthShares = shareRows, cultivation,
            highestHandMedian = Median(ok.Select(l => l.highestHand)), highestHandMax = ok.Length == 0 ? 0 : ok.Max(l => l.highestHand) };
        // ---- p1.1.6 (docs/specs/v116/RULES_DELTA.md 3, 4): merges, diamond upgrades, diamonds at the end ----
        var wonRuns = ok.Where(l => l.won).ToArray(); double perRun6 = 1.0 / Math.Max(1, ok.Length), perWon6 = 1.0 / Math.Max(1, wonRuns.Length);
        var mergesAll = ok.SelectMany(l => l.merges).ToArray(); var dlAll = ok.SelectMany(l => l.diamondLoot).ToArray(); var dlPicked = dlAll.Where(d => d.pick != "GOLD").ToArray();
        var finalWon = wonRuns.SelectMany(l => l.diamondsFinal).ToArray(); var finalAll = ok.SelectMany(l => l.diamondsFinal).ToArray();
        Func<IEnumerable<string>, Dictionary<string, int>> tally = ids => ids.GroupBy(x => x).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count());
        var v116 = new
        {
            noDiamondPick = Runner.NoDiamondPick,
            // Merges: runs (all / won) with at least one, how many, when (four-stage block of the shop's stage), by which way, which cards.
            runsWithMergePct = Pct(ok.Count(l => l.merges.Count > 0), ok.Length), wonRunsWithMergePct = Pct(wonRuns.Count(l => l.merges.Count > 0), wonRuns.Length), lostRunsWithMergePct = Pct(ok.Count(l => !l.won && l.merges.Count > 0), ok.Length - wonRuns.Length),
            mergesPerRun = mergesAll.Length * perRun6, mergesPerWonRun = wonRuns.Sum(l => l.merges.Count) * perWon6,
            mergeCountHistogramWonRuns = wonRuns.GroupBy(l => l.merges.Count).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.Count()),
            mergesByStageBlock = mergesAll.GroupBy(m => (m.stage - 1) / 4).OrderBy(g => g.Key).ToDictionary(g => $"{g.Key * 4 + 1}-{g.Key * 4 + 4}", g => g.Count()),
            mergesBy = tally(mergesAll.Select(m => m.by)), mergedCards = tally(mergesAll.Select(m => m.id)),
            // Diamond upgrades (L7): planned per run, decisions taken, where they went.
            diamondLootPlannedPerRun = ok.Sum(l => l.lootPlan.Count(k => k == GameConfig.DiamondLootKindId)) * perRun6,
            diamondLootDecisions = dlAll.Length, diamondLootDecisionsPerRun = dlAll.Length * perRun6, diamondLootGold = dlAll.Length - dlPicked.Length, diamondLootGoldWithoutOptions = dlAll.Count(d => d.pick == "GOLD" && d.options == 0),
            diamondLootUniquePicks = dlPicked.Count(d => d.unique), diamondLootUniquePickPct = Pct(dlPicked.Count(d => d.unique), dlPicked.Length),
            diamondLootByCycle = dlAll.GroupBy(d => d.cycle).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => new { decisions = g.Count(), gold = g.Count(d => d.pick == "GOLD") }),
            diamondLootPicks = tally(dlPicked.Select(d => d.pick)), diamondLootOptionsMean = dlAll.Length == 0 ? 0 : dlAll.Average(d => (double)d.options),
            // Diamonds held at the end and how they came to be.
            wonRunsWithDiamondPct = Pct(wonRuns.Count(l => l.diamondsFinal.Count > 0), wonRuns.Length), diamondsFinalPerWonRun = finalWon.Length * perWon6, diamondsFinalPerRun = finalAll.Length * perRun6,
            diamondOriginsInWonRuns = tally(finalWon.Select(d => d.origin)), diamondOriginsAllRuns = tally(finalAll.Select(d => d.origin)),
            diamondsFinalInWonRuns = tally(finalWon.Select(d => d.id)), diamondsFinalUniqueInWonRuns = finalWon.Count(d => ControllerRules.IsUniqueController(d.id, cfg)),
            // Win rate of the runs that merged / took an upgrade (a description, not a causal effect: strong runs shop more).
            winPctWithMerge = Pct(ok.Count(l => l.won && l.merges.Count > 0), ok.Count(l => l.merges.Count > 0)), winPctWithoutMerge = Pct(ok.Count(l => l.won && l.merges.Count == 0), ok.Count(l => l.merges.Count == 0))
        };
        Console.WriteLine($"\np1.1.6 merges: runs with a merge {v116.runsWithMergePct:F1}% (won runs {v116.wonRunsWithMergePct:F1}%, lost runs {v116.lostRunsWithMergePct:F1}%); merges per run {v116.mergesPerRun:F2} (won runs {v116.mergesPerWonRun:F2}); by way: " + string.Join(" ", v116.mergesBy.Select(kv => kv.Key + ":" + kv.Value))
            + "; by block of the shop's stage: " + string.Join(" ", v116.mergesByStageBlock.Select(kv => kv.Key + ":" + kv.Value)));
        Console.WriteLine("  merged cards: " + (v116.mergedCards.Count == 0 ? "none" : string.Join(" ", v116.mergedCards.Take(20).Select(kv => kv.Key + "x" + kv.Value))));
        Console.WriteLine($"p1.1.6 diamond upgrade (L7): planned per run {v116.diamondLootPlannedPerRun:F2}; decisions {v116.diamondLootDecisions} ({v116.diamondLootDecisionsPerRun:F2} per run); took gold {v116.diamondLootGold} (of them without any card to upgrade {v116.diamondLootGoldWithoutOptions}); unique cards {v116.diamondLootUniquePicks} of {dlPicked.Length} picks ({v116.diamondLootUniquePickPct:F0}%); by cycle (decisions/gold): "
            + string.Join(" ", v116.diamondLootByCycle.Select(kv => kv.Key + ":" + kv.Value.decisions + "/" + kv.Value.gold)));
        Console.WriteLine("  upgraded cards: " + (v116.diamondLootPicks.Count == 0 ? "none" : string.Join(" ", v116.diamondLootPicks.Take(25).Select(kv => kv.Key + "x" + kv.Value))));
        Console.WriteLine($"p1.1.6 diamonds at the end: won runs holding one {v116.wonRunsWithDiamondPct:F1}%, per won run {v116.diamondsFinalPerWonRun:F2}, per run {v116.diamondsFinalPerRun:F2}; origin in won runs: " + (v116.diamondOriginsInWonRuns.Count == 0 ? "none" : string.Join(" ", v116.diamondOriginsInWonRuns.Select(kv => kv.Key + ":" + kv.Value)))
            + "; all runs: " + (v116.diamondOriginsAllRuns.Count == 0 ? "none" : string.Join(" ", v116.diamondOriginsAllRuns.Select(kv => kv.Key + ":" + kv.Value))));
        Console.WriteLine($"  win rate of runs with a merge {v116.winPctWithMerge:F1}%, without {v116.winPctWithoutMerge:F1}% (descriptive only)");
        if (Runner.DumpDir != null) Console.WriteLine($"state dumps: {Directory.GetFiles(Runner.DumpDir, "state_*.json").Length} files in {Runner.DumpDir}");
        if (Runner.WonDir != null) Console.WriteLine($"won states (run --dump-won): {Directory.GetFiles(Runner.WonDir, "won_*.json").Length} files in {Runner.WonDir}");
        // p1.1.6 W5C: the endless part of the won runs (B10, B11).
        int endlessFailures = 0; object endless = Runner.Endless ? EndlessSummary(ok, out endlessFailures) : null;
        // p1.1.6 W5B (RULES_DELTA 9): what the starting set gave these runs. The start (dice, cards, colour levels, slots) of
        // every run, as distinct values (one set per invocation, so one value each is expected); the slots at the end; the
        // rolls every hand was dealt, by its case: no rolls modifier and no item rolls (keyed by the roll enchantments the
        // session counted), a boss's fixed rolls, a boss's rolls delta, or item rolls (I07).
        var allHands = ok.SelectMany(l => l.stages.SelectMany(st => st.handRolls)).ToArray();
        Func<IEnumerable<HandRollLog>, Dictionary<string, int>> rollTally = hs => hs.GroupBy(h => h.rolls).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => g.Count());
        var sets = new
        {
            startSet = StartSet,
            startSetsSeen = tally(ok.Select(l => l.startSet ?? "-")),
            startDice = tally(ok.Select(l => string.Join(" ", l.startDice))),
            startCards = tally(ok.Select(l => l.startCards.Count == 0 ? "-" : string.Join(" ", l.startCards))),
            startColorLevels = tally(ok.Select(l => l.startColorLevels.Count == 0 ? "-" : string.Join(" ", l.startColorLevels.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => kv.Key + ":" + kv.Value)))),
            startSlots = tally(ok.Select(l => l.startSlots.ToString(CultureInfo.InvariantCulture))),
            finalSlots = tally(ok.Select(l => l.finalSlots.ToString(CultureInfo.InvariantCulture))), maxSlotsEntered = ok.Length == 0 ? 0 : ok.Max(l => l.stages.Count == 0 ? l.startSlots : l.stages.Max(st => st.slots)),
            slotPurchases = tally(ok.Select(l => l.slotPurchases.ToString(CultureInfo.InvariantCulture))),
            handsDealt, rollMismatch,
            handRollsPlainByEnchants = allHands.Where(h => h.fixedRolls == 0 && h.rollsDelta == 0 && h.bonus == 0).GroupBy(h => h.enchants).OrderBy(g => g.Key).ToDictionary(g => g.Key.ToString(), g => rollTally(g)),
            handRollsFixedByBoss = allHands.Where(h => h.fixedRolls > 0).GroupBy(h => h.mod + " fixed " + h.fixedRolls + " bonus " + h.bonus).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => rollTally(g)),
            handRollsDeltaByBoss = allHands.Where(h => h.fixedRolls == 0 && h.rollsDelta != 0).GroupBy(h => h.mod + " delta " + h.rollsDelta + " enchants " + h.enchants + " bonus " + h.bonus).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => rollTally(g)),
            handRollsWithItemRolls = allHands.Where(h => h.fixedRolls == 0 && h.rollsDelta == 0 && h.bonus > 0).GroupBy(h => "enchants " + h.enchants + " bonus " + h.bonus).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => rollTally(g))
        };
        Console.WriteLine($"p1.1.6 starting set {sets.startSet}: start dice " + string.Join(" | ", sets.startDice.Select(kv => kv.Key + " (" + kv.Value + " runs)")));
        Console.WriteLine("  start cards " + string.Join(" | ", sets.startCards.Select(kv => kv.Key + " (" + kv.Value + ")")) + "; colour levels " + string.Join(" | ", sets.startColorLevels.Select(kv => kv.Key + " (" + kv.Value + ")"))
            + "; slots at the start " + string.Join(" ", sets.startSlots.Select(kv => kv.Key + ":" + kv.Value)) + ", at the end " + string.Join(" ", sets.finalSlots.Select(kv => kv.Key + ":" + kv.Value)) + ", most entered " + sets.maxSlotsEntered
            + "; slots bought per run " + string.Join(" ", sets.slotPurchases.Select(kv => kv.Key + ":" + kv.Value)));
        Console.WriteLine("  rolls dealt per hand, no rolls modifier and no item rolls, by roll enchantments: " + string.Join("  ", sets.handRollsPlainByEnchants.Select(kv => kv.Key + " -> " + string.Join(",", kv.Value.Select(r => r.Key + "x" + r.Value))))
            + "; fixed by a boss: " + (sets.handRollsFixedByBoss.Count == 0 ? "none" : string.Join("  ", sets.handRollsFixedByBoss.Select(kv => kv.Key + " -> " + string.Join(",", kv.Value.Select(r => r.Key + "x" + r.Value)))))
            + "; a boss's delta: " + (sets.handRollsDeltaByBoss.Count == 0 ? "none" : string.Join("  ", sets.handRollsDeltaByBoss.Select(kv => kv.Key + " -> " + string.Join(",", kv.Value.Select(r => r.Key + "x" + r.Value)))))
            + "; with item rolls: " + (sets.handRollsWithItemRolls.Count == 0 ? "none" : string.Join("  ", sets.handRollsWithItemRolls.Select(kv => kv.Key + " -> " + string.Join(",", kv.Value.Select(r => r.Key + "x" + r.Value))))));
        // ---- p1.1.7 (docs/specs/v117/RULES_DELTA.md 8-b, 8-c): the red group, gold faces, permanent dice and the trait ----
        object Group117(RunLog[] at)
        {
            var hands = at.Sum(l => l.Hands);
            return new
            {
                runs = at.Length,
                // redLed: more than half of the run's submissions had the red group in them (its factor above x1, or C24 / C69).
                redLedRuns = at.Count(l => l.RedLed), redLedPct = Pct(at.Count(l => l.RedLed), at.Length), redHandsPct = Pct(at.Sum(l => l.RedHands), hands),
                redHandShareMedianPct = Median(at.Select(l => 100.0 * l.RedHands / Math.Max(1, l.Hands))), redScoreShareMedianPct = Median(at.Select(l => 100 * l.RedScoreShare)),
                goldFacesMedian = Median(at.Select(l => (double)l.finalGoldFaces)), goldFacesMean = at.Length == 0 ? 0 : at.Average(l => (double)l.finalGoldFaces), goldFacesHistogram = Histogram(at.Select(l => (long)l.finalGoldFaces)),
                permanentDiceMedian = Median(at.Select(l => (double)l.finalPermanentDice)), permanentDiceMean = at.Length == 0 ? 0 : at.Average(l => (double)l.finalPermanentDice), permanentDiceHistogram = Histogram(at.Select(l => (long)l.finalPermanentDice)),
                eightSidedDiceMean = at.Length == 0 ? 0 : at.Average(l => (double)l.finalEightSidedDice), eightSidedDiceHistogram = Histogram(at.Select(l => (long)l.finalEightSidedDice)),
                traitGrowthMedian = Median(at.Select(l => (double)l.finalTraitGrowth)), traitGrowthP10 = Quantile(at.Select(l => (double)l.finalTraitGrowth), 0.1), traitGrowthP90 = Quantile(at.Select(l => (double)l.finalTraitGrowth), 0.9)
            };
        }
        var v117 = new
        {
            traitsSeen = tally(ok.Select(l => l.trait.Length == 0 ? "-" : l.trait)), wonRuns = Group117(wonRuns), lostRuns = Group117(ok.Where(l => !l.won).ToArray()),
            traitGrowthByStageMedian = Enumerable.Range(1, lastStage).Select(k => Median(all.Where(s => s.stage == k).Select(s => (double)s.traitGrowth))).ToArray()
        };
        Console.WriteLine("p1.1.7 won runs / lost runs (red-led: the red group took part in more than half of the submissions; trait " + string.Join(" ", v117.traitsSeen.Select(kv => kv.Key + ":" + kv.Value)) + "):");
        Console.WriteLine("  won  " + JsonSerializer.Serialize(v117.wonRuns, Compact)); Console.WriteLine("  lost " + JsonSerializer.Serialize(v117.lostRuns, Compact));
        if (outPath != null)
        {
            var summary = new { winRatePct = winRate, deathsByStage = deathList.ToDictionary(g => g.Key.ToString(), g => g.Value), deathShareByBlockPct = blockShare, deathsByStageKind = deathsByKind,
                lastStagePowerOverTargetMedian = lastRaw, lastStagePowerOverTargetWithModifierMedian = lastMod, clearPctByStage = clearByStage.Skip(1).ToArray(),
                difficulty = Difficulty, startSet = StartSet, targets = Enumerable.Range(0, cfg.stages.Length).Select(Target).ToArray(), stageKinds = cfg.stages.Select(s => s.stageKind).ToArray(), riskTargetFactor = 1.5 };
            File.WriteAllText(outPath, JsonSerializer.Serialize(new { config = cfg.configVersion, configSha256 = ConfigSha, configShaWithoutEndless = ConfigShaWithoutEndless, configPath, difficulty = Difficulty, startSet = StartSet, grant = Runner.Grant, bot = (weak ? "weak" : Runner.Prepared ? "planner+prepared" : "planner") + (Runner.NoDiamondPick ? "+noDiamondPick" : "") + (Runner.PersonaScript == null ? "" : "+persona:" + Runner.PersonaScript.id), firstSeed = first, seeds, runs = ok.Length, errors = seeds - ok.Length + endlessErrors, mainLineErrors = seeds - ok.Length, endlessErrors, endlessMaxGroups = Runner.Endless ? Runner.EndlessMaxGroups : 0, endless, wins = ok.Count(l => l.won),
                plannerSelfCheck = new { predicted, mispredicted }, rejectedOptionalCommands = rejected, rejectedShopCommands = shopRejected,
                shopRejections = logs.SelectMany(l => l.shopRejections.Select(reason => new { l.seed, reason })).ToArray(), quoteMismatches = quoteMismatch, rollMismatches = rollMismatch, summary, stages = stageRows, stageKinds = kindRows, pressure, bossModifiers = bossRows, bossLab = labRows, loot = lootRows, duplicates,
                gifts = giftPicks.ToDictionary(g => g.Key, g => g.Count()), itemsUsedPerRun = itemUse.ToDictionary(g => g.Key, g => g.Count() / (double)ok.Length), items = itemRows, cards = cardRows, winningBuilds = winRows, neverBought, v111, v116, startingSet = sets, v117, logs }, Pretty));
        }
        return seeds == ok.Length && mispredicted == 0 && rejected == 0 && shopRejected == 0 && quoteMismatch == 0 && rollMismatch == 0 && endlessFailures == 0 ? 0 : 1;
    }
}
