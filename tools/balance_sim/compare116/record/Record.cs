using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using DiceCraft.Core;

namespace Compare116
{
    /// <summary>
    /// v1.1.7 acceptance R-1 (docs/specs/v117/RULES_DELTA.md 9), first half: whole games of the simulator's bot on the rules
    /// of p1.1.6 (compiled from that commit's own files), with the standard set. Every game's commands are then sent to a
    /// fresh session of the same rules, and the state hash after each command is written next to it. The second half
    /// (../replay) sends the same commands to the rules of this checkout.
    /// Arguments: config.json out.jsonl first-seed games-per-difficulty endless-games threads
    /// </summary>
    public static class Record
    {
        public static int Main(string[] args)
        {
            var json = new JsonSerializerOptions { IncludeFields = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
            var cfg = JsonSerializer.Deserialize<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(args[0])), json); cfg.Validate(); var P = new Params(cfg);
            uint first = uint.Parse(args[2]); int each = int.Parse(args[3]), endless = int.Parse(args[4]); var parallel = new ParallelOptions { MaxDegreeOfParallelism = int.Parse(args[5]) };
            using (var file = new StreamWriter(args[1], false, new UTF8Encoding(false)))
            {
                foreach (var difficulty in cfg.difficulties.Select(d => d.id)) Batch(difficulty, false, first, each);
                if (endless > 0) Batch(cfg.difficulties[0].id, true, first + 5000, endless);
                void Batch(string difficulty, bool intoEndless, uint seed, int count)
                {
                    Runner.Difficulty = difficulty; Runner.StartSet = null; Runner.Endless = intoEndless; var lines = new string[count];
                    Parallel.For(0, count, parallel, i => lines[i] = Game(cfg, P, json, seed + (uint)i, difficulty, intoEndless));
                    foreach (string line in lines) file.WriteLine(line); file.Flush(); Console.WriteLine(difficulty + (intoEndless ? " endless" : "") + " games " + count);
                }
            }
            return 0;
        }
        static string Game(GameConfig cfg, Params P, JsonSerializerOptions json, uint seed, string difficulty, bool intoEndless)
        {
            var runner = new Runner(cfg, P, new BotOptions()) { recorded = new List<Dictionary<string, object>>() }; var log = runner.Play(seed);
            if ((log.fail ?? "").StartsWith("ERROR", StringComparison.Ordinal)) throw new InvalidOperationException("seed " + seed + ": " + log.fail);
            var session = new GameSession(cfg, new MemorySaveStore());
            for (int i = 0; i < runner.recorded.Count; i++)
            {
                var step = runner.recorded[i]; var command = JsonSerializer.Deserialize<SessionCommand>(JsonSerializer.Serialize(step), json); command.commandId = "trace-" + i; command.expectedActionSequence = session.ActionSequence;
                if (command.kind == CommandKind.ConfirmLocks) foreach (string id in command.dieIds) if (!session.TogglePending(id)) throw new InvalidOperationException("seed " + seed + " step " + i + ": illegal die " + id);
                var r = session.Execute(command); if (!r.accepted) throw new InvalidOperationException("seed " + seed + " step " + i + " " + command.kind + ": " + r.error);
                step["stateHash"] = r.receipt.stateHash;
            }
            var end = session.State;
            return JsonSerializer.Serialize(new Dictionary<string, object> { ["seed"] = seed, ["difficultyId"] = difficulty, ["endless"] = intoEndless, ["configVersion"] = cfg.configVersion, ["terminalPhase"] = end.phase, ["finalStage"] = end.stage.stageIndex + 1, ["score"] = end.highestHandScore, ["steps"] = runner.recorded });
        }
    }
}
