using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using DiceCraft.Core;
using DiceCraft.Tests;

namespace Compare116
{
    /// <summary>
    /// v1.1.7 acceptance R-1, second half: the commands ../record wrote on the rules of p1.1.6, sent to the rules of this
    /// checkout. After every command the whole state (dice, cards, shop, prices, the four random streams, the draws and
    /// effects of the command, the last scored hand) must have the hash p1.1.6 gave it, once the three differences
    /// <see cref="P116Recordings"/> names are taken back: version, save structure, an empty `trait`. Nothing else is excused.
    /// Arguments: config.json games.jsonl threads. Exit code 0: every step of every game is the same.
    /// </summary>
    public static class Replay
    {
        public static int Main(string[] args)
        {
            var json = new JsonSerializerOptions { IncludeFields = true, Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
            string text = File.ReadAllText(args[0]); GameConfig.ValidateJson(text); var cfg = JsonSerializer.Deserialize<GameConfig>(GameConfig.PrepareJsonForUnity(text), json); cfg.Validate();
            int games = 0, steps = 0; var different = new ConcurrentBag<string>(); var ends = new ConcurrentDictionary<string, int>(); var kinds = new ConcurrentDictionary<string, int>();
            Parallel.ForEach(File.ReadLines(args[1]), new ParallelOptions { MaxDegreeOfParallelism = int.Parse(args[2]) }, line =>
            {
                using (var game = JsonDocument.Parse(line))
                {
                    var root = game.RootElement; string name = root.GetProperty("difficultyId").GetString() + " seed " + root.GetProperty("seed").GetUInt32(); if (root.GetProperty("configVersion").GetString() != P116Recordings.OldVersion) throw new InvalidDataException(name + ": not a p1.1.6 game");
                    var session = new GameSession(cfg, new MemorySaveStore()); int i = 0;
                    foreach (var step in root.GetProperty("steps").EnumerateArray())
                    {
                        var command = step.Deserialize<SessionCommand>(json); command.commandId = "trace-" + i; command.expectedActionSequence = session.ActionSequence;
                        if (command.kind == CommandKind.ConfirmLocks) foreach (string id in command.dieIds) if (!session.TogglePending(id)) { different.Add(name + " step " + i + ": illegal die " + id); return; }
                        var r = session.Execute(command); if (!r.accepted) { different.Add(name + " step " + i + " " + command.kind + " refused: " + r.error); return; }
                        if (P116Recordings.StateHash(session.State) != step.GetProperty("stateHash").GetString()) { different.Add(name + " step " + i + " " + command.kind + ": another state"); return; }
                        i++; Interlocked.Increment(ref steps); kinds.AddOrUpdate(command.kind.ToString(), 1, (_, n) => n + 1);
                    }
                    var end = session.State; if (end.phase != root.GetProperty("terminalPhase").GetString() || end.stage.stageIndex + 1 != root.GetProperty("finalStage").GetInt32()) different.Add(name + ": another end");
                    ends.AddOrUpdate(root.GetProperty("difficultyId").GetString() + " " + end.phase, 1, (_, n) => n + 1); Interlocked.Increment(ref games);
                }
            });
            foreach (string d in different.OrderBy(x => x, StringComparer.Ordinal).Take(50)) Console.WriteLine("DIFF " + d);
            Console.WriteLine("ends " + string.Join(", ", ends.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value)));
            Console.WriteLine("commands " + string.Join(", ", kinds.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value)));
            Console.WriteLine("GAMES " + games + " STEPS " + steps + " DIFFERENT " + different.Count);
            return different.Count > 0 ? 1 : games == 0 ? 2 : 0;
        }
    }
}
