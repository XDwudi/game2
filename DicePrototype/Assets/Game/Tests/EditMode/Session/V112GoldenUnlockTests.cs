using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// W4b (RULES_DELTA v112 9, legacy L6): the `unlock` part of GoldenScoresV112.json, the independent model of taking a
    /// locked die back (v111 section 8: the free unlock of C154 first, then the earliest key ring with a use; NoItems blocks
    /// the key ring only), replayed command by command in a debug-workspace session. Per command the session must give the
    /// same acceptance, refusal reason, source (C154 or I13, the instance, the uses before and after), locked order, uses
    /// left on every key ring, whether the ring left the inventory and whether the free unlock of the hand is spent.
    ///
    /// Fixture mapping (docs/specs/v112/W4B_NOTES.md section 4): a state with `unlockCardSourceId` equips one C154 and
    /// `noItems` puts the stage under B02; key rings are added in inventory order with their uses; the instance names of
    /// the file are mapped to the session's instance ids. `rolled` puts the hand into Selecting with every die on face F01
    /// and the locked list in the given order; otherwise the hand stays in HandReady. `newHand` is a submission, `newStage`
    /// a submission that clears the stage followed by the shop and the next stage. The four refusal classes of the file are
    /// the session's texts UnlockNeedsResults (not_rolled), UnlockTargetInvalid (not_locked), ItemsForbidden (no_items) and
    /// UnlockNoSource (no_source), read from UnlockQuote for that die.
    /// </summary>
    public sealed class V112GoldenUnlockTests : SessionTestSupport
    {
        private static readonly string[] VectorIds = Enumerable.Range(1, 13).Select(i => "UK-" + i.ToString("D2", CultureInfo.InvariantCulture)).ToArray();
        private static readonly string[] ResultFields = { "op", "dieId", "accepted", "reason", "source", "lockedDieIds", "keychains", "keychainLeftInventory", "freeUnlockUsed" };
        private static readonly string[] SourceFields = { "sourceId", "instanceId", "usesBefore", "usesAfter" };
        private static readonly Dictionary<string, string> ReasonTexts = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["not_rolled"] = GameSession.UnlockNeedsResults, ["not_locked"] = GameSession.UnlockTargetInvalid,
            ["no_items"] = GameSession.ItemsForbidden, ["no_source"] = GameSession.UnlockNoSource,
        };
        // The phase gate of every hand command; before the first roll it refuses UnlockDie ahead of the unlock's own checks.
        private const string PhaseRefused = "当前阶段不能执行此操作。";

        // ---- the golden file ----

        private static List<object> vectors; private static long declared;
        private static List<object> Vectors()
        {
            if (vectors != null) return vectors;
#if UNITY_5_3_OR_NEWER
            string path = Path.Combine(UnityEngine.Application.dataPath, "Game/Data/GoldenScoresV114.json");
#else
            string path = Path.Combine(Directory.GetCurrentDirectory(), "DicePrototype/Assets/Game/Data/GoldenScoresV114.json");
#endif
            var root = Obj(Json.Parse(File.ReadAllText(path)));
            // p1.1.3: the unlock vectors are carried unchanged into GoldenScoresV113.json (W4-16; the rule did not change).
            if (Str(root, "schema") != "v113-golden-1") throw new InvalidOperationException("Unexpected golden schema: " + path);
            declared = (long)root["unlockCount"]; vectors = List(root["unlock"]); return vectors;
        }
        private static Dictionary<string, object> Vector(string id) => Vectors().Select(Obj).Single(v => Str(v, "id") == id);

        private static Dictionary<string, object> Obj(object value) => (Dictionary<string, object>)value;
        private static List<object> List(object value) => (List<object>)value;
        private static string Str(Dictionary<string, object> map, string key) => (string)map[key];
        private static bool Flag(Dictionary<string, object> map, string key) => (bool)map[key];
        private static int Int(Dictionary<string, object> map, string key) => checked((int)(long)map[key]);
        private static string[] Strings(object value) => List(value).Select(v => (string)v).ToArray();

        // ---- canonical text ----

        private static string S(object value) => value == null ? "<null>" : value is bool b ? (b ? "true" : "false") : Convert.ToString(value, CultureInfo.InvariantCulture);
        private static string Seq(IEnumerable<string> values) => "[" + string.Join(",", values) + "]";
        private static string Rings(IEnumerable<(string id, long uses)> rings) => "[" + string.Join(" ", rings.Select(r => r.id + "/" + r.uses)) + "]";
        private static string Source(string sourceId, string instanceId, string usesBefore, string usesAfter) => "{" + sourceId + "/" + instanceId + "/" + usesBefore + "/" + usesAfter + "}";
        /// <summary>The expected value of one result field as canonical text; a malformed value throws.</summary>
        private static string Expected(string field, object value)
        {
            switch (field)
            {
                case "lockedDieIds": return Seq(Strings(value));
                case "keychains":
                    return Rings(List(value).Select(Obj).Select(k =>
                    {
                        if (k.Count != 2 || !k.ContainsKey("instanceId") || !k.ContainsKey("usesRemaining")) throw new FormatException("key ring row " + string.Join(",", k.Keys));
                        return (Str(k, "instanceId"), (long)k["usesRemaining"]);
                    }));
                case "source":
                    if (value == null) return S(null);
                    var source = Obj(value);
                    if (source.Count != SourceFields.Length || SourceFields.Any(f => !source.ContainsKey(f))) throw new FormatException("source " + string.Join(",", source.Keys));
                    return Source(Str(source, "sourceId"), Str(source, "instanceId"), S(source["usesBefore"]), S(source["usesAfter"]));
                case "op": case "dieId": case "reason": return S((string)value);
                default: return S((bool)value);
            }
        }

        // ---- fixture ----

        private GameSession Start(string[] controllers, Action<RunState> edit)
        {
            var s = Edit(New(), x => { Equip(x, controllers); edit(x); }); Do(s, CommandKind.StartStage); return s;
        }
        /// <summary>Stage 3, the first boss, under `modifierId` (the same route as V111ShopTests.Boss).</summary>
        private GameSession Boss(string modifierId, string[] controllers, Action<RunState> edit)
        {
            var s = Edit(Shop(), x =>
            {
                var def = cfg.stages[1]; x.stage.stageIndex = 1; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, 1); x.stage.score = x.stage.target; // v1.1.5 (TEST_CHANGES T-001)
                x.stage.settlementId = x.runId + "/" + def.stageId; x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId;
                x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
                x.cycles[0].modifierId = modifierId; Equip(x, controllers); edit(x);
            });
            Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); return s;
        }
        /// <summary>The hand of the file: rolled (Selecting, every die on face F01, the locked list in order) or not
        /// (HandReady, nothing locked). `freeUsed` sets the free-unlock flag of the hand; null leaves the session's own.</summary>
        private GameSession SetHand(GameSession s, string[] locked, bool rolled, bool? freeUsed)
        {
            var dice = s.State.dice.Select(d => d.dieId).ToArray();
            foreach (string id in locked) if (!dice.Contains(id)) throw new InvalidOperationException("fixture: the run has no die " + id);
            if (!rolled)
            {
                if (locked.Length > 0 || s.State.phase != "HandReady") throw new InvalidOperationException("fixture: an unrolled hand is HandReady with nothing locked");
                return freeUsed == true ? Edit(s, x => x.hand.unlockCardUsed = true) : s;
            }
            return Edit(s, x =>
            {
                x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.hand.orderedLockedIds.Clear(); x.hand.currentResults.Clear();
                foreach (var die in x.dice.OrderBy(d => d.createdSerial))
                {
                    var face = die.faces.First(f => f.faceId == "F01");
                    x.hand.currentResults.Add(new DieHandState { dieId = die.dieId, currentFaceId = "F01", currentPip = face.permanentPip, currentColor = face.baseColor, hasRolled = true, isLocked = locked.Contains(die.dieId) });
                }
                x.hand.orderedLockedIds.AddRange(locked);
                if (freeUsed.HasValue) x.hand.unlockCardUsed = freeUsed.Value;
            });
        }
        /// <summary>A submission ends the hand; it needs a locked die, and the stage target stays out of reach.</summary>
        private GameSession NextHand(GameSession s)
        {
            if (s.State.phase != "Selecting" || s.State.hand.orderedLockedIds.Count == 0) s = SetHand(s, new[] { s.State.dice.OrderBy(d => d.createdSerial).First().dieId }, true, null);
            Do(s, CommandKind.Submit);
            if (s.State.phase != "HandReady") throw new InvalidOperationException("fixture: the submission did not start a new hand (" + s.State.phase + ")");
            return s;
        }
        /// <summary>A submission that clears the stage, the settlement, the shop and the next stage (as V111ShopTests does).</summary>
        private GameSession NextStage(GameSession s)
        {
            if (s.State.phase != "Selecting" || s.State.hand.orderedLockedIds.Count == 0) s = SetHand(s, new[] { s.State.dice.OrderBy(d => d.createdSerial).First().dieId }, true, null);
            int stage = s.State.stage.stageIndex;
            s = Edit(s, x => x.stage.score = (BigInteger.Parse(x.stage.target) - 1).ToString(CultureInfo.InvariantCulture));
            Do(s, CommandKind.Submit); if (s.State.phase != "StageSettlement") Do(s, CommandKind.EndStage);
            Do(s, CommandKind.Continue); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage);
            if (s.State.phase != "HandReady" || s.State.stage.stageIndex != stage + 1) throw new InvalidOperationException("fixture: the next stage did not start");
            return s;
        }
        private static string Name(Dictionary<string, string> names, string gameId) => gameId != null && names.TryGetValue(gameId, out string label) ? label : "<game:" + gameId + ">";
        private static string Reason(string text) => ReasonTexts.Where(p => p.Value == text).Select(p => p.Key).FirstOrDefault() ?? "<text:" + text + ">";

        /// <summary>Replays one vector and returns every difference, as "command n field: expected X actual Y".
        /// `results` replaces the file's expected results (used to check that the comparison notices a change).</summary>
        private List<string> Replay(Dictionary<string, object> vector, List<object> results = null)
        {
            var differences = new List<string>();
            var input = Obj(vector["input"]); var state = Obj(input["state"]);
            var commands = List(input["commands"]).Select(Obj).ToArray();
            var wanted = (results ?? List(Obj(vector["expected"])["results"])).Select(Obj).ToArray();
            if (wanted.Length != commands.Length) { differences.Add("one result per command: " + commands.Length + " commands, " + wanted.Length + " results"); return differences; }

            // Arrange the starting state of the file.
            var names = new Dictionary<string, string>(StringComparer.Ordinal); // session instance id -> name in the file
            string card = (string)state["unlockCardSourceId"]; bool noItems = Flag(state, "noItems");
            var rings = List(state["keychains"]).Select(Obj).ToArray();
            Action<RunState> setup = x =>
            {
                foreach (var ring in rings) { string id = AddItem(x, "I13"); x.inventory.Last().usesRemaining = Int(ring, "usesRemaining"); names[id] = Str(ring, "instanceId"); }
            };
            string[] cards = card == null ? Array.Empty<string>() : new[] { "C154" };
            var s = noItems ? Boss("B02", cards, setup) : Start(cards, setup);
            if (noItems && s.CurrentModifierId != "B02") differences.Add("fixture: the stage is not under B02");
            if (card != null) names[s.State.controllers.Single(c => c.definitionId == "C154").instanceId] = card;
            s = SetHand(s, Strings(state["lockedDieIds"]), Flag(state, "rolled"), Flag(state, "freeUnlockUsed"));
            var start = s.State;
            if (Seq(start.hand.orderedLockedIds) != Seq(Strings(state["lockedDieIds"])) || start.hand.unlockCardUsed != Flag(state, "freeUnlockUsed")
                || Rings(start.inventory.Where(i => i.contentId == "I13").Select(i => (Name(names, i.instanceId), (long)i.usesRemaining))) != Expected("keychains", state["keychains"]))
                differences.Add("fixture: the arranged hand is not the state of the file");

            for (int k = 0; k < commands.Length; k++)
            {
                var command = commands[k]; string op = Str(command, "op"); string at = "command " + (k + 1) + " (" + op + ")";
                var got = new Dictionary<string, string>(StringComparer.Ordinal) { ["op"] = S(op), ["dieId"] = S(command.ContainsKey("dieId") ? Str(command, "dieId") : "") };
                if (op == "unlock")
                {
                    string die = Str(command, "dieId");
                    var before = s.State; var quote = s.UnlockQuote(die);
                    var c = Command(s, CommandKind.UnlockDie); c.targetDieId = die; var r = s.Execute(c); var after = s.State;
                    got["accepted"] = S(r.accepted);
                    if (r.accepted)
                    {
                        got["reason"] = S("");
                        var unlocked = r.receipt.effects.Where(e => e.kind == "DieUnlocked").ToArray(); var used = r.receipt.effects.Where(e => e.kind == "ItemUsed").ToArray();
                        if (unlocked.Length != 1 || unlocked[0].dieId != die) { differences.Add(at + ": the receipt has no single DieUnlocked for " + die); continue; }
                        string sourceId = unlocked[0].sourceId, instance = unlocked[0].detail, usesBefore = S(null), usesAfter = S(null);
                        if (sourceId == "I13")
                        {
                            if (used.Length == 1 && used[0].detail == instance && used[0].sourceId == "I13") { usesBefore = S(used[0].oldValue); usesAfter = S(used[0].newValue); }
                            else differences.Add(at + ": a key-ring unlock records one ItemUsed of that ring");
                        }
                        else if (used.Length != 0) differences.Add(at + ": the free unlock records no item use");
                        got["source"] = Source(sourceId, Name(names, instance), usesBefore, usesAfter);
                        got["keychainLeftInventory"] = S(sourceId == "I13" && after.inventory.All(i => i.instanceId != instance));
                        if (!quote.available || quote.sourceId != sourceId || quote.sourceInstanceId != instance) differences.Add(at + ": the quote before the command named " + quote.sourceId + "/" + quote.sourceInstanceId);
                    }
                    else
                    {
                        got["reason"] = Reason(quote.error); got["source"] = S(null); got["keychainLeftInventory"] = S(false);
                        // The command gives the quote's text, except before the first roll of a hand, where the phase gate
                        // of the command answers first (W4B_NOTES.md section 4).
                        string commandText = before.phase == "Selecting" ? quote.error : PhaseRefused;
                        if (r.error != commandText) differences.Add(at + ": the command was refused with \"" + r.error + "\", the quote says \"" + quote.error + "\"");
                        if (GameSession.StateHash(after) != GameSession.StateHash(before)) differences.Add(at + ": a refused unlock changed the state");
                    }
                }
                else if (op == "newHand" || op == "newStage")
                {
                    if ((string)command["unlockCardSourceId"] != card || Flag(command, "noItems") != noItems) { differences.Add(at + ": fixture: a new hand with another card or modifier is not supported"); continue; }
                    s = op == "newHand" ? NextHand(s) : NextStage(s);
                    s = SetHand(s, Strings(command["lockedDieIds"]), Flag(command, "rolled"), null);
                    got["accepted"] = S(true); got["reason"] = S(""); got["source"] = S(null); got["keychainLeftInventory"] = S(false);
                }
                else { differences.Add(at + ": unknown command"); continue; }

                var now = s.State;
                got["lockedDieIds"] = Seq(now.hand.orderedLockedIds);
                got["keychains"] = Rings(now.inventory.Where(i => i.contentId == "I13").Select(i => (Name(names, i.instanceId), (long)i.usesRemaining)));
                got["freeUnlockUsed"] = S(now.hand.unlockCardUsed);
                var want = wanted[k];
                foreach (var pair in want)
                {
                    if (!got.TryGetValue(pair.Key, out string actual)) { differences.Add(at + " " + pair.Key + ": the file has a field this test does not compare"); continue; }
                    string expected;
                    try { expected = Expected(pair.Key, pair.Value); } catch (Exception ex) { differences.Add(at + " " + pair.Key + ": unreadable expected value (" + ex.Message + ")"); continue; }
                    if (!string.Equals(expected, actual, StringComparison.Ordinal)) differences.Add(at + " " + pair.Key + ": expected " + expected + " actual " + actual);
                }
                foreach (string field in ResultFields) if (!want.ContainsKey(field)) differences.Add(at + " " + field + ": missing from the file");
            }
            return differences;
        }

        // ---- tests ----

        [TestCase("UK-01")] [TestCase("UK-02")] [TestCase("UK-03")] [TestCase("UK-04")] [TestCase("UK-05")] [TestCase("UK-06")] [TestCase("UK-07")]
        [TestCase("UK-08")] [TestCase("UK-09")] [TestCase("UK-10")] [TestCase("UK-11")] [TestCase("UK-12")] [TestCase("UK-13")]
        public void GoldenV112_UnlockVectorReplaysInTheSession(string id)
        {
            var vector = Vector(id); var differences = Replay(vector);
            Assert.That(differences, Is.Empty, id + " " + Str(vector, "description") + "\n  " + string.Join("\n  ", differences));
        }

        [Test]
        public void GoldenV112_UnlockVectorsAreTheThirteenOfTheFileWithTheDocumentedFields()
        {
            var all = Vectors().Select(Obj).ToArray();
            CollectionAssert.AreEqual(VectorIds, all.Select(v => Str(v, "id")), "every vector of the file has a test case above");
            Assert.That(all.Length, Is.EqualTo(declared), "unlockCount");
            foreach (var vector in all)
            {
                string id = Str(vector, "id"); var input = Obj(vector["input"]);
                CollectionAssert.AreEquivalent(new[] { "lockedDieIds", "rolled", "freeUnlockUsed", "unlockCardSourceId", "keychains", "noItems" }, Obj(input["state"]).Keys, id + " state");
                var commands = List(input["commands"]).Select(Obj).ToArray(); var results = List(Obj(vector["expected"])["results"]).Select(Obj).ToArray();
                Assert.That(results.Length, Is.EqualTo(commands.Length), id + " one result per command");
                foreach (var command in commands)
                    CollectionAssert.AreEquivalent(Str(command, "op") == "unlock" ? new[] { "op", "dieId" } : new[] { "op", "lockedDieIds", "rolled", "unlockCardSourceId", "noItems" }, command.Keys, id + " command");
                foreach (var result in results)
                {
                    CollectionAssert.AreEquivalent(ResultFields, result.Keys, id + " result");
                    string reason = Str(result, "reason");
                    Assert.That(Flag(result, "accepted") ? reason == "" : ReasonTexts.ContainsKey(reason), Is.True, id + " reason " + reason);
                }
            }
            // Every refusal class and both sources occur, and the four session texts are distinct.
            var reasons = all.SelectMany(v => List(Obj(v["expected"])["results"]).Select(Obj)).Select(r => Str(r, "reason")).Where(r => r != "").Distinct().ToArray();
            CollectionAssert.AreEquivalent(ReasonTexts.Keys, reasons);
            Assert.That(ReasonTexts.Values.Distinct().Count(), Is.EqualTo(ReasonTexts.Count));
        }

        // The comparison must notice a changed value in every field of every result, and a field it does not know.
        [Test]
        public void GoldenV112_UnlockComparisonNoticesAChangedValueInEveryField()
        {
            int checkedFields = 0;
            foreach (string id in new[] { "UK-07", "UK-03", "UK-10" }) // free unlock, key ring and new hand; no_items; not_rolled
            {
                var vector = Vector(id); var results = List(Obj(vector["expected"])["results"]);
                Assert.That(Replay(vector), Is.Empty, id);
                for (int k = 0; k < results.Count; k++)
                {
                    foreach (string field in ResultFields)
                    {
                        var changed = results.Select(r => (object)new Dictionary<string, object>(Obj(r), StringComparer.Ordinal)).ToList();
                        Obj(changed[k])[field] = Perturb(Obj(results[k])[field]);
                        Assert.That(Replay(vector, changed).Count, Is.EqualTo(1), id + " result " + (k + 1) + " " + field); checkedFields++;
                    }
                    var unknown = results.Select(r => (object)new Dictionary<string, object>(Obj(r), StringComparer.Ordinal)).ToList(); Obj(unknown[k])["newField"] = true;
                    Assert.That(Replay(vector, unknown).Count(d => d.Contains("newField")), Is.EqualTo(1), id + " result " + (k + 1) + " unknown field");
                }
            }
            Assert.That(checkedFields, Is.EqualTo((4 + 2 + 1) * ResultFields.Length));
        }
        private static object Perturb(object value)
        {
            if (value == null) return new Dictionary<string, object>(StringComparer.Ordinal) { ["sourceId"] = "C154", ["instanceId"] = "#", ["usesBefore"] = null, ["usesAfter"] = null };
            if (value is bool flag) return !flag;
            if (value is string text) return text + "#";
            if (value is Dictionary<string, object>) return null;
            var list = new List<object>((List<object>)value);
            list.Add(list.Count > 0 ? list[0] : (object)new Dictionary<string, object>(StringComparer.Ordinal) { ["instanceId"] = "#", ["usesRemaining"] = 1L });
            return list;
        }

        /// <summary>Strict reader for the golden file (the same rules as DiceCraft.Core.Tests.V112Json, which the session
        /// host does not compile): objects, arrays, strings, integers, booleans and null; no fractions, no duplicate keys.</summary>
        internal static class Json // v1.1.7: V117GoldenFunctionTests reads its file with it too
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
    }
}
