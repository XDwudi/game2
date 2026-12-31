using System;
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
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 1-d, acceptance R-1): what the recordings of p1.1.6 need to be compared with
    /// the rules of p1.1.7. A run without a trait and without an eight-sided die is the run p1.1.6 played; its state differs in
    /// exactly three things, and only these are taken back here: the version ("p1.1.7" reads "p1.1.6"), the save structure
    /// (13 reads 12) and the new field `trait`, which must be null (a trait that is there stays in the text and the
    /// comparison fails). Adding anything here weakens the proof: record why in R1_TEST_CHANGES.md.
    /// v1.2 (docs/specs/v12/RULES_DELTA.md 1-b, 1-c; TEST_CHANGES T-202): the rules are p1.2.0 now. Taken back on top: the
    /// save structure 14, the counter `itemsUsedUp` (3.5), and the two whole-hand adds of C27 and C50 that left the frozen score
    /// record (3.1), which read 0 without these cards; and the frozen submission's `inventoryCount`, which now also counts the items
    /// used up in the stage (8-b): the caller says how many those were when the hand was submitted. A run plays as before until a card of <see cref="Changed"/> is
    /// held; the traces are compared up to that step (<see cref="HoldsAChangedCard"/>), on the sets without the shop lists.
    /// </summary>
    public static class P116Recordings
    {
        public const string OldVersion = "p1.1.6", NewVersion = "p1.2.0";
        public const int OldSchema = 12, NewSchema = 14;
        /// <summary>The 23 cards p1.2.0 changed (v12 RULES_DELTA 2, 3), written down here and not read from the configuration.</summary>
        public static readonly string[] Changed = { "C142", "C69", "C146", "C57", "C108", "C70", "C50", "C76", "C06", "C27", "C49", "C153", "C91", "C19", "C105", "C148", "C102", "C104", "C63", "C137", "C135", "C46", "C161" };
        public static bool HoldsAChangedCard(RunState state) => state != null && state.controllers.Any(c => Changed.Contains(c.definitionId));

        /// <summary>The field is the one p1.1.7 added and holds nothing, or the counter p1.2.0 added.</summary>
        public static bool Added(FieldInfo field, object fieldValue) => field.Name == "trait" && fieldValue == null || field.Name == "itemsUsedUp";
        /// <summary>The value the recording holds for this field.</summary>
        public static object AsRecorded(FieldInfo field, object fieldValue)
        {
            if (field.Name == "configVersion" && Equals(fieldValue, NewVersion)) return OldVersion;
            if (field.Name == "saveSchemaVersion" && Equals(fieldValue, NewSchema)) return OldSchema;
            return fieldValue;
        }

        /// <summary>The state hash p1.1.6 gave this state (GameSession.StateHash of the p1.1.6 rules code). A set that stands in
        /// for a set of p1.1.6 (<see cref="PutSet"/>) is read under its old id.</summary>
        public static string StateHash(RunState state, string setId = null, int usedUpAtSubmit = 0) => Sha256(Text(state, OldVersion, OldSchema, setId, usedUpAtSubmit).Replace("trait=null;", ""));
        /// <summary>The state hash p1.1.7 gave this state: `trait` was a field of that version and stays.</summary>
        public static string StateHash117(RunState state, int usedUpAtSubmit = 0) => Sha256(Text(state, "p1.1.7", 13, null, usedUpAtSubmit));
        private static string Text(RunState state, string version, int schema, string setId, int usedUpAtSubmit)
        {
            if (state.configVersion != NewVersion || state.saveSchemaVersion != NewSchema) throw new InvalidOperationException("Not a " + NewVersion + " state.");
            state.configVersion = version; state.saveSchemaVersion = schema; if (setId != null) state.startingSetId = setId;
            // The frozen submission names the version too.
            if (state.lastSubmission != null && state.lastSubmission.snapshot.configVersion == NewVersion) state.lastSubmission.snapshot.configVersion = version;
            if (state.lastSubmission != null) state.lastSubmission.snapshot.inventoryCount -= usedUpAtSubmit;
            var text = new StringBuilder(); GameSession.AppendCanonical(text, state);
            return AsBefore(text.ToString());
        }
        /// <summary>A canonical text without the counter p1.2.0 added and with the two fields it took out, both 0.</summary>
        public static string AsBefore(string text) => System.Text.RegularExpressions.Regex.Replace(text, "itemsUsedUp=[^;]*;", "")
            .Replace("pairKinds=", "pairBaseAdd=0;pairKinds=").Replace("straightMult100=", "steadyBaseAdd=0;straightMult100=");
        /// <summary>v1.2 (T-203): the digest of a recorded log up to (not including) the command on this line, where the first changed
        /// card acts. The digests were taken from the logs the rules of p1.1.7 write (commit df3105c67).</summary>
        public static string Before(string log, int line) => Sha256(string.Join("\n", log.Split('\n').Take(line)));
        public static string Sha256(string text)
        {
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        /// <summary>One command of a trace file (the simulator's `trace` format).</summary>
        public static SessionCommand Command(Dictionary<string, object> step, string commandId, long sequence) => new SessionCommand
        {
            kind = (CommandKind)Enum.Parse(typeof(CommandKind), Text(step, "kind")), commandId = commandId, expectedActionSequence = sequence,
            seed = checked((uint)(long)step["seed"]), risk = (bool)step["risk"], offerId = Text(step, "offerId"), itemInstanceId = Text(step, "itemInstanceId"),
            targetDieId = Text(step, "targetDieId"), targetFaceId = Text(step, "targetFaceId"), handId = Text(step, "handId"), upgradeId = Text(step, "upgradeId"),
            targetFaceIds = Texts(step, "targetFaceIds"), dieIds = Texts(step, "dieIds"), controllerIds = Texts(step, "controllerIds"), difficultyId = Text(step, "difficultyId"),
            startingSetId = Text(step, "startingSetId"), targetPips = ((List<object>)step["targetPips"]).Select(x => checked((int)(long)x)).ToArray(),
        };
        public static string Text(Dictionary<string, object> step, string key) => step.TryGetValue(key, out var v) ? v as string : null;
        private static string[] Texts(Dictionary<string, object> step, string key) => step.TryGetValue(key, out var v) && v is List<object> list ? list.Select(x => (string)x).ToArray() : new string[0];

        // ---- the starting sets p1.1.6 had ----

        private static StartingSetDie Die(int[] pips, params int[] red) => new StartingSetDie { faces = pips.Select(p => new StartingSetFace { pipValue = p, colorId = red.Contains(p) ? "red" : "blue" }).ToArray() };
        private static readonly int[] Std = { 1, 2, 3, 4, 5, 6 };
        private static readonly Dictionary<string, string> StandIn = new Dictionary<string, string> { ["std"] = "std", ["red"] = "red", ["ladder"] = "ladder", ["elite"] = "elite", ["blue"] = "pairs", ["crowd"] = "gold" };
        /// <summary>
        /// Writes a starting set of p1.1.6 (docs/specs/v116/RULES_DELTA.md 9.2) into this configuration object and gives the id
        /// it now has. RULES_DELTA v117 4-d, 4-e takes the colour levels, the given cards, the extra roll and the sets `blue`
        /// and `crowd` out of the release; the code still allows a set to have each of them, so what p1.1.6 tested about them
        /// is still tested, on these. `blue` and `crowd` stand under the ids of two new sets.
        /// </summary>
        public static string PutSet(GameConfig cfg, string old)
        {
            var s = cfg.StartingSet(StandIn[old]); if (old == "std") return s.id;
            s.traitControllerId = ""; s.shopD8Percent = 0; s.startControllerIds = Array.Empty<string>(); s.rollsPerHandDelta = 0;
            s.colorLevels = new StartingSetColorLevels(); s.initialControllerSlots = 5; s.maxOrdinaryControllerSlots = 7; s.submitCapacityDelta = 0; s.shopFocusIds = Array.Empty<string>();
            switch (old)
            {
                case "red": s.dice = Repeat(Die(Std, 1, 2, 4), 5); s.colorLevels.all_red = 2; break;
                case "blue": s.dice = Repeat(Die(Std), 5); s.colorLevels.all_blue = 2; break;
                case "ladder": s.dice = new[] { Die(new[] { 1, 1, 2, 2, 3, 3 }, 1, 4), Die(new[] { 2, 2, 3, 3, 4, 4 }, 1, 4), Die(new[] { 3, 3, 4, 4, 5, 5 }, 1, 4), Die(new[] { 4, 4, 5, 5, 6, 6 }, 1, 4), Die(Std, 1, 4) }; s.startControllerIds = new[] { "C83" }; break;
                case "elite": s.dice = Repeat(Die(Std, 1, 4), 4); s.rollsPerHandDelta = 1; break;
                case "crowd": s.dice = Repeat(Die(Std, 1, 4), 6); s.startControllerIds = new[] { "C70" }; s.maxOrdinaryControllerSlots = 6; break;
            }
            return s.id;
        }
        /// <summary>v1.2: takes back what p1.2.0 gave the sets (v12 RULES_DELTA 4, 5): the shop lists, the card slots of four sets, and of
        /// the ladder its dice and its submit cell. The numbers are those of v117 RULES_DELTA 4.</summary>
        public static void PutSets117(GameConfig cfg)
        {
            foreach (var s in cfg.startingSets) { s.submitCapacityDelta = 0; s.shopFocusIds = Array.Empty<string>(); }
            foreach (var old in new[] { new { id = "elite", first = 3, most = 5 }, new { id = "ladder", first = 4, most = 6 }, new { id = "pairs", first = 4, most = 6 }, new { id = "gold", first = 3, most = 5 }, new { id = "oct", first = 3, most = 4 } })
            { var s = cfg.StartingSet(old.id); s.initialControllerSlots = old.first; s.maxOrdinaryControllerSlots = old.most; }
            var ladder = cfg.StartingSet("ladder");
            ladder.dice = Enumerable.Range(1, 5).Select(low => Die(new[] { low, low, low, low + 1, low + 1, low + 1 }, 1, 4)).ToArray();
        }
        private static StartingSetDie[] Repeat(StartingSetDie die, int count) => Enumerable.Repeat(die, count).ToArray();
    }
}