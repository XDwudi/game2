using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.2 (docs/specs/v12/RULES_DELTA.md 10, acceptance R-14, R-15): the files of the independent reference
    /// (tools/v12_golden.py, written from the rules text without this code; docs/specs/v12/G1_NOTES.md).
    /// GoldenRescoredV12.json holds the older cases a changed card touches, with the numbers p1.2.0 gives them: 247 of
    /// GoldenScoresV116.json, 66 of GoldenScoresV117.json. The older files are not written again; whoever reads them for the
    /// rules of today puts these blocks in their place (T-214). `superseded` holds the older function vectors p1.2.0 answers
    /// in another way.
    /// </summary>
    public static class V12Golden
    {
        public const string Version = "p1.2.0", RescoredFile = "GoldenRescoredV12.json", ScoresFile = "GoldenScoresV12.json", FunctionsFile = "GoldenFunctionsV12.json";
        /// <summary>What an entry may give anew. The inputs are never touched.</summary>
        public static readonly string[] Blocks = { "expected", "handChecks", "r10", "crossChecks" };
        private static Dictionary<string, object> rescored;
        public static Dictionary<string, object> Rescored => rescored ?? (rescored = V113Golden.Obj(V112Json.Parse(File.ReadAllText(V113Golden.DataPath(RescoredFile)))));
        public static Dictionary<string, object>[] Entries(string source) => V113Golden.List(Rescored["entries"]).Select(V113Golden.Obj).Where(e => (string)e["source"] == source).ToArray();

        /// <summary>The cases of an older file with the entries put in. An entry that names no case, a block the older case did not
        /// have and an old score that is not the file's are errors.</summary>
        public static List<object> Overlay(string source, List<object> cases)
        {
            var entries = Entries(source).ToDictionary(e => (string)e["id"], StringComparer.Ordinal); int used = 0;
            var result = cases.Select(V113Golden.Obj).Select(c =>
            {
                if (!entries.TryGetValue((string)c["id"], out var entry)) return (object)c;
                used++; if ((string)V113Golden.Obj(c["expected"])["score"] != (string)entry["oldScore"]) throw new InvalidDataException(source + " " + c["id"] + ": the entry was made from another score.");
                var copy = new Dictionary<string, object>(c);
                foreach (string block in Blocks.Where(entry.ContainsKey)) { if (!copy.ContainsKey(block)) throw new InvalidDataException(source + " " + c["id"] + ": no " + block + " to replace."); copy[block] = entry[block]; }
                return copy;
            }).ToList();
            if (used != entries.Count) throw new InvalidDataException(source + ": " + (entries.Count - used) + " entries name no case."); return result;
        }
    }

    public sealed class V12GoldenTests
    {
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = V117Hand.ReadConfig(); }
        private static Dictionary<string, object>[] Vectors(string kind, int count)
        {
            var root = V113Golden.Obj(V112Json.Parse(File.ReadAllText(V113Golden.DataPath(V12Golden.FunctionsFile)))); Assert.That((string)root["configVersion"], Is.EqualTo(V12Golden.Version));
            var list = V113Golden.List(V113Golden.Obj(root["functions"])[kind]).Select(V113Golden.Obj).ToArray(); Assert.That(list.Length, Is.EqualTo(count), kind); return list;
        }

        /// <summary>The older cases themselves are compared by V113GoldenTests and V117GoldenTests; here only what was put in.</summary>
        [Test] public void V12_TheRescoredCasesAreThoseOfTheChangedCards()
        {
            Assert.That((string)V12Golden.Rescored["configVersion"], Is.EqualTo(V12Golden.Version)); Assert.That(new[] { "GoldenScoresV116.json", "GoldenScoresV117.json" }.Select(f => V12Golden.Entries(f).Length), Is.EqualTo(new[] { 272, 71 }));
            Assert.That(V12Golden.Entries("GoldenScoresV116.json").Length + V12Golden.Entries("GoldenScoresV117.json").Length, Is.EqualTo(V113Golden.List(V12Golden.Rescored["entries"]).Count)); Assert.That(V113Golden.List(V12Golden.Rescored["superseded"]).Count, Is.EqualTo(3));
            foreach (var e in V12Golden.Entries("GoldenScoresV116.json"))
            {
                var used = V113Golden.Case((string)e["id"]); Assert.That(used.expected, Is.SameAs(e["expected"]), used.id); var held = V113Golden.List(used.input["controllers"]).Select(V113Golden.Obj).Select(c => (string)c["definitionId"]).ToArray();
                Assert.That(V113Golden.Strings(e["changedCards"]), Is.Not.Empty.And.SubsetOf(held), used.id + ": only a hand that holds a changed card scores differently");
            }
        }

        [Test] public void V12_TheRulesAgreeWithTheReferenceOnEveryCase()
        {
            var outcome = V117Reference.Run(File.ReadAllText(V113Golden.DataPath(V12Golden.ScoresFile)), cfg);
            Assert.That(outcome.differences.Take(20), Is.Empty, outcome.differences.Count + " differences"); Assert.That((outcome.cases, outcome.vectors, outcome.compared), Is.EqualTo((594, 0, 594)));
        }

        /// <summary>4-b, 4-c: the cells of the set, the cards, a boss, the items of the stage and the limit of 8.</summary>
        [Test] public void V12_TheSubmitCapacitiesAgree()
        {
            foreach (var v in Vectors("submitCapacity", 30))
            {
                string id = (string)v["id"], modifier = (string)V113Golden.Obj(v["input"])["modifierId"]; var i = V113Golden.Obj(v["input"]); var expected = V113Golden.Obj(v["expected"]); var set = cfg.StartingSet((string)i["setId"]);
                var cards = V113Golden.List(i["controllers"]).Select(V113Golden.Obj).Select((c, n) => new ControllerInstance { instanceId = (string)c["instanceId"], definitionId = (string)c["definitionId"], star = V113Golden.Int(c, "star"), alive = (bool)c["alive"], acquiredSerial = n + 1 }).ToArray();
                var bindings = V113Golden.Obj(i["bindings"]).Select(b => new MimicBinding { sourceInstanceId = b.Key, targetInstanceId = (string)b.Value }).ToArray();
                var disabled = V113Golden.Strings(i["stageDisabledIds"]).Concat(V113Golden.Strings(i["handDisabledIds"])).Concat((bool)i["traitDisabled"] ? new[] { "TRAIT" } : new string[0]).ToArray();
                int capacity = ControllerRules.HandCapacity(cards, cfg, bindings, modifier.Length == 0 ? null : modifier, disabled, V113Golden.Int(i, "expanders"), false, out int before, V117Hand.Trait(set.traitControllerId), set.submitCapacityDelta);
                Assert.That((set.submitCapacityDelta, before, capacity), Is.EqualTo((V113Golden.Int(expected, "setDelta"), V113Golden.Int(expected, "beforeItems"), V113Golden.Int(expected, "capacity"))), id);
            }
        }
    }
}
