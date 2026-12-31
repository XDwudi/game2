using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 9 R-2; docs/specs/v117/R1_NOTES.md): the entry for the independent reference.
    /// It reads a file in the format of the golden files (GoldenScoresV116.json: `cases` of input and expected), where a die
    /// may have the sides E01 to E08 and input.trait may name a trait, scores every case with the game's rules and writes the
    /// whole expected block of the game back in the same format. A case that carries `expected` (and `handChecks`) is compared
    /// field by field, by the comparison the golden files use. `functions.probability` holds probability vectors: faces with
    /// their weights, the two items and the stars of the C34 and C35 sources. The .NET rules host runs it on any file:
    /// RulesNUnitValidation --score input.json output.json (exit code 0: nothing differs; 1: differences; 2: nothing to compare).
    /// </summary>
    public static class V117Reference
    {
        public sealed class Outcome { public Dictionary<string, object> output; public int cases, compared, vectors; public List<string> differences = new List<string>(); }

        public static Outcome Run(string json, GameConfig cfg) => Run(V113Golden.Obj(V112Json.Parse(json)), cfg);
        /// <summary>v1.2 (T-214): the same on a file already read, so that older cases can be given today's numbers first.</summary>
        public static Outcome Run(Dictionary<string, object> root, GameConfig cfg)
        {
            var outcome = new Outcome(); var cases = new List<object>(); var probability = new List<object>(); var ids = new HashSet<string>(StringComparer.Ordinal);
            if (root.TryGetValue("configVersion", out object version) && (string)version != cfg.configVersion) outcome.differences.Add("configVersion: the file is written for " + version + ", the rules are " + cfg.configVersion);
            foreach (var c in (root.ContainsKey("cases") ? V113Golden.List(root["cases"]) : new List<object>()).Select(V113Golden.Obj))
            {
                var item = new V113GoldenCase { id = V113Golden.Str(c, "id"), input = V113Golden.Obj(c["input"]), expected = c.ContainsKey("expected") ? V113Golden.Obj(c["expected"]) : null, handChecks = c.ContainsKey("handChecks") && c["handChecks"] != null ? V113Golden.Obj(c["handChecks"]) : null };
                if (!ids.Add(item.id)) throw new InvalidDataException("Duplicate case id: " + item.id);
                outcome.cases++; var result = new Dictionary<string, object> { ["id"] = item.id }; var differences = new List<string>();
                try
                {
                    var breakdown = ScoreCalculator.Evaluate(V113Golden.Snapshot(item, cfg), cfg); result["expected"] = Write(breakdown, cfg);
                    if (item.expected != null) { outcome.compared++; differences = V113Golden.Differences(item, breakdown, cfg); }
                }
                catch (Exception ex) when (ex is ArgumentException || ex is InvalidDataException || ex is KeyNotFoundException || ex is InvalidCastException || ex is InvalidOperationException) { differences.Add("the game refuses the input: " + ex.Message); }
                if (differences.Count > 0) result["differences"] = differences.Cast<object>().ToList(); outcome.differences.AddRange(differences.Select(d => item.id + " " + d)); cases.Add(result);
            }
            var functions = root.ContainsKey("functions") ? V113Golden.Obj(root["functions"]) : new Dictionary<string, object>();
            foreach (string kind in functions.Keys.Where(k => k != "probability")) outcome.differences.Add("functions." + kind + ": not a function this entry knows");
            if (functions.ContainsKey("probability"))
                foreach (var v in V113Golden.List(functions["probability"]).Select(V113Golden.Obj))
                {
                    string id = V113Golden.Str(v, "id"); outcome.vectors++; var units = Probability(V113Golden.Obj(v["input"]), cfg); probability.Add(new Dictionary<string, object> { ["id"] = id, ["expected"] = new Dictionary<string, object> { ["units"] = units.Select(u => (object)(long)u).ToList() } });
                    if (!v.ContainsKey("expected")) continue; outcome.compared++; string want = V113Golden.Seq(V113Golden.List(V113Golden.Obj(v["expected"])["units"])), got = V113Golden.Seq(units);
                    if (want != got) outcome.differences.Add(id + " units: expected " + want + " actual " + got);
                }
            outcome.output = new Dictionary<string, object> { ["schema"] = "v117-game-1", ["configVersion"] = cfg.configVersion, ["caseCount"] = (long)outcome.cases, ["differenceCount"] = (long)outcome.differences.Count, ["cases"] = cases, ["functions"] = new Dictionary<string, object> { ["probability"] = probability } };
            return outcome;
        }
        /// <summary>Probability units in the order of the faces given; `c34Stars` and `c35Stars` list the star of every source.</summary>
        private static int[] Probability(Dictionary<string, object> input, GameConfig cfg)
        {
            var faces = V113Golden.List(input["faces"]).Select(V113Golden.Obj).Select(f => new FaceState { faceId = V113Golden.Str(f, "faceId"), permanentPip = V113Golden.Int(f, "pip"), baseColor = V113Golden.Str(f, "color"), texture = V113Golden.Str(f, "texture"), isGold = V113Golden.Flag(f, "gold"), baseWeight = V113Golden.Int(f, "weight") }).ToArray();
            Func<string, string, IEnumerable<AbilitySource>> sources = (key, card) => V113Golden.List(input[key]).Select(star => new AbilitySource { abilityId = card, star = (int)(long)star });
            return ProbabilityCalculator.BuildUnitsForBias(faces, V113Golden.Flag(input, "largeBuff"), V113Golden.Flag(input, "smallBuff"), cfg, ProbabilityCalculator.NetBiasPoints(cfg, sources("c34Stars", "C34").Concat(sources("c35Stars", "C35"))));
        }
        /// <summary>For the host: 0 when at least one case was compared and nothing differs.</summary>
        public static int RunFile(string input, string output, GameConfig cfg, TextWriter log)
        {
            var outcome = Run(File.ReadAllText(input), cfg); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))); File.WriteAllText(output, Json(outcome.output) + "\n", new UTF8Encoding(false));
            foreach (string d in outcome.differences.Take(200)) log.WriteLine("DIFF " + d);
            log.WriteLine("CASES " + outcome.cases + " VECTORS " + outcome.vectors + " COMPARED " + outcome.compared + " DIFFERENCES " + outcome.differences.Count);
            return outcome.differences.Count > 0 ? 1 : outcome.compared == 0 ? 2 : 0;
        }

        // ---- the game's breakdown in the format of `expected` ----

        private static List<object> List<T>(IEnumerable<T> values) => (values ?? new T[0]).Select(v => Plain(v)).ToList();
        private static object Plain(object value) => value is int i ? (long)i : value;
        private static Dictionary<string, object> Row(params object[] pairs) { var row = new Dictionary<string, object>(); for (int i = 0; i < pairs.Length; i += 2) row.Add((string)pairs[i], Plain(pairs[i + 1])); return row; }
        private static List<object> Factors(IEnumerable<MultiplierFactor> factors) => (factors ?? new MultiplierFactor[0]).Select(f => (object)Row("emitterId", f.emitterId, "abilityId", f.abilityId, "numerator", f.numerator, "denominator", f.denominator)).ToList();
        public static Dictionary<string, object> Write(ScoreBreakdown a, GameConfig cfg)
        {
            var p = a.afterScorePlan;
            return new Dictionary<string, object>
            {
                ["score"] = a.score, ["scoreNumerator"] = a.scoreNumerator, ["scoreDenominator"] = a.scoreDenominator, ["baseTotal"] = a.baseTotal, ["pipSum"] = a.pipSum, ["pipContributions"] = List(a.pipContributions), ["pipRetriggers"] = List(a.pipRetriggers), ["retriggerEvents"] = Plain(a.retriggerEvents), ["sealedDice"] = List(a.sealedDice),
                ["controllerBaseAdds"] = a.controllerBaseAdds.Select(x => (object)Row("emitterId", x.emitterId, "abilityId", x.abilityId, "amount", x.amount)).ToList(), ["enchantBaseAdd"] = Plain(a.enchantBaseAdd), ["retriggerBaseAdd"] = Plain(a.retriggerBaseAdd),
                ["primaryHandId"] = a.primaryHandId, ["chosenGroupId"] = a.chosenGroupId ?? "", ["straightRunLength"] = Plain(a.straightRunLength), ["straightRequiredLength"] = Plain(a.straightRequiredLength), ["handMultAdd100"] = Plain(a.handMultAdd100), ["scatterMult100"] = Plain(a.scatterMult100), ["colorHandMult100"] = Plain(a.colorHandMult100),
                ["handMultBeforeModifier100"] = Plain(a.handMultBeforeModifier100), ["totalHandMult100"] = Plain(a.totalHandMult100), ["colorId"] = a.colorId ?? "", ["colorAdd100"] = Plain(a.colorAdd100), ["redGroupKey"] = Plain(a.redValue), ["redMemberIndices"] = List(V113Golden.RedMembers(a, cfg)), ["redCount"] = Plain(a.redCount), ["redPoolCount"] = Plain(a.redPoolCount),
                ["redBonusCount"] = Plain(a.redBonusCount), ["redMult100"] = Plain(a.redMult100), ["additiveEntries"] = a.additiveEntries.Select(x => (object)Row("kind", x.kind, "abilityId", x.abilityId, "emitterId", x.emitterId ?? "", "stateOwnerId", x.stateOwnerId ?? "", "dieIndex", x.dieIndex, "amount100", x.amount100)).ToList(),
                ["additiveTotal100"] = Plain(a.additiveTotal100), ["enchantAdditiveCount"] = Plain(a.enchantAdditiveCount), ["multiplierFactors"] = Factors(a.multiplierFactors), ["triggeredMultiplierIds"] = List(a.triggeredMultiplierIds), ["controllerMultiplierNumerator"] = a.controllerMultiplierNumerator, ["controllerMultiplierDenominator"] = a.controllerMultiplierDenominator,
                ["globalFactors"] = Factors(a.globalFactors), ["triggeredSourceIds"] = List(a.triggeredSourceIds), ["triggeredControllerIds"] = List(a.triggeredControllerIds), ["repeatedScores"] = Plain(a.repeatedScores), ["repeatedScoresCounted"] = Plain(a.repeatedScoresCounted),
                ["sourceStars"] = a.sourceStars.Select(x => (object)Row("emitterId", x.emitterId, "abilityId", x.abilityId, "star", x.star)).ToList(),
                ["afterScorePlan"] = new Dictionary<string, object>
                {
                    ["earnedGold"] = Plain(p.earnedGold), ["goldSpent"] = Plain(p.goldSpent), ["copyFirstToSecond"] = p.copyFirstToSecond, ["dyeAllFacesRed"] = p.dyeAllFacesRed, ["growthNetDelta"] = Plain(p.growthNetDelta), ["growthIndices"] = List(p.growthIndices), ["redSpreadIndices"] = List(p.redSpreadIndices), ["blueSpreadIndices"] = List(p.blueSpreadIndices),
                    ["cultivationSourceBindings"] = (p.cultivationSourceBindings ?? new CultivationSourceBinding[0]).Select(x => (object)Row("abilityId", x.abilityId, "emitterId", x.emitterId, "stateOwnerId", x.stateOwnerId)).ToList(),
                    ["faceChanges"] = p.faceChanges.Select(x => (object)Row("sourceId", x.sourceId, "emitterId", x.emitterId, "stateOwnerId", x.stateOwnerId, "dieId", x.dieId, "faceId", x.faceId, "kind", x.kind, "amount", x.amount, "text", x.text ?? "")).ToList(),
                    ["growthChanges"] = p.growthChanges.Select(x => (object)Row("ownerInstanceId", x.ownerInstanceId, "abilityId", x.abilityId, "delta", x.delta, "reset", x.reset, "halve", x.halve)).ToList(),
                    ["upgradeHandId"] = p.upgradeHandId ?? "", ["upgradeRequested"] = Plain(p.upgradeRequested), ["upgradeApplied"] = Plain(p.upgradeApplied), ["nextPreviousPrimary"] = p.nextPreviousPrimary, ["nextColorOwnerIds"] = List(p.nextColorOwnerIds), ["randomFactorOwnerIds"] = List(p.randomFactorOwnerIds),
                    ["cannonRiskEmitterIds"] = List(p.cannonRiskEmitterIds), ["glassRiskDieIds"] = List(p.glassRiskDieIds), ["copyFirstToIndices"] = List(p.copyFirstToIndices), ["dyeAllFacesRedIndices"] = List(p.dyeAllFacesRedIndices), ["pipDeltaByDie"] = List(p.pipDeltaByDie)
                }
            };
        }

        // ---- plain JSON text (JsonUtility cannot write maps) ----

        /// <summary>Objects are written with their keys in order when `sorted`, else as they were added.</summary>
        public static string Json(object value, bool sorted = false) { var text = new StringBuilder(); Append(text, value, sorted); return text.ToString(); }
        private static void Append(StringBuilder text, object value, bool sorted)
        {
            if (value == null) text.Append("null");
            else if (value is string s) Quote(text, s);
            else if (value is bool b) text.Append(b ? "true" : "false");
            else if (value is long || value is int) text.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            else if (value is List<object> list) { text.Append('['); for (int i = 0; i < list.Count; i++) { if (i > 0) text.Append(','); Append(text, list[i], sorted); } text.Append(']'); }
            else if (value is Dictionary<string, object> map)
            {
                text.Append('{'); bool first = true;
                foreach (var pair in sorted ? map.OrderBy(x => x.Key, StringComparer.Ordinal) : (IEnumerable<KeyValuePair<string, object>>)map) { if (!first) text.Append(','); first = false; Quote(text, pair.Key); text.Append(':'); Append(text, pair.Value, sorted); }
                text.Append('}');
            }
            else throw new ArgumentException("Not a plain value: " + value.GetType());
        }
        private static void Quote(StringBuilder text, string s)
        {
            text.Append('"');
            foreach (char c in s) if (c == '"' || c == '\\') text.Append('\\').Append(c); else if (c < ' ') text.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)); else text.Append(c);
            text.Append('"');
        }
    }

    /// <summary>v1.1.7 R1: the entry above, tested on the p1.1.6 golden cases and on a sample in the p1.1.7 format.</summary>
    public sealed class V117ReferenceTests
    {
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = V117Hand.ReadConfig(); }

        /// <summary>What the entry writes is what the golden file holds, for every case of it: no field is left out or renamed.</summary>
        [Test] public void V117_TheEntryWritesTheWholeExpectedBlockOfEveryGoldenCase()
        {
            int n = 0; var wrong = new List<string>();
            foreach (var example in V113Golden.AllCases)
            {
                var written = V117Reference.Write(ScoreCalculator.Evaluate(V113Golden.Snapshot(example, cfg), cfg), cfg); n++;
                if (V117Reference.Json(written, true) != V117Reference.Json(Blanks(example.expected), true)) wrong.Add(example.id);
            }
            Assert.That(n, Is.EqualTo(V113Golden.AllCases.Length)); Assert.That(n, Is.GreaterThan(3000)); Assert.That(wrong.Take(10), Is.Empty, wrong.Count + " of " + n);
        }
        /// <summary>The optional ids the comparison reads as the same whether null or "" (V113Golden.E).</summary>
        private static object Blanks(object value, string key = null)
        {
            if (value == null && new[] { "chosenGroupId", "colorId", "emitterId", "stateOwnerId", "text", "upgradeHandId" }.Contains(key)) return "";
            if (value is List<object> list) return list.Select(x => Blanks(x)).ToList();
            return value is Dictionary<string, object> map ? map.ToDictionary(x => x.Key, x => Blanks(x.Value, x.Key)) : value;
        }

        private static string Face(string id, int pip, string color, string more = "") => "{\"faceId\":\"" + id + "\",\"pip\":" + pip + ",\"color\":\"" + color + "\",\"texture\":\"none\",\"gold\":false" + more + "}";
        private static string Eight(string more = "") => "[" + string.Join(",", Enumerable.Range(1, 8).Select(k => Face("E0" + k, k, k == 1 || k == 4 || k == 7 ? "red" : "blue", more))) + "]";
        private static string Die(int i, int side) => "{\"dieId\":\"D00" + i + "\",\"faceId\":\"E0" + side + "\",\"pip\":" + side + ",\"glass\":false,\"lifetime\":\"permanent\",\"faces\":" + Eight() + "}";
        private static string Case(string id, string trait, string expected, params int[] sides)
            => "{\"id\":\"" + id + "\",\"input\":{\"dice\":[" + string.Join(",", sides.Select((s, i) => Die(i + 1, s))) + "],\"pool\":[{\"dieId\":\"P1\",\"faceId\":\"E08\",\"pip\":8,\"color\":\"blue\"}],\"capacity\":5,\"rollsRemaining\":0,\"rollsUsed\":3,\"submissionsRemainingBefore\":2,\"permanentDiceCount\":6,"
             + "\"submissionOrdinal\":1,\"wallet\":0,\"redWave\":false,\"blueWave\":false,\"previousPrimary\":\"\",\"controllers\":[],\"handLevels\":[],\"colorLevels\":[],\"randomChoices\":[],\"stageKind\":\"normal\",\"modifierId\":\"\",\"disabledControllerIds\":[],\"stageHandsUsed\":[],\"inventoryCount\":0,"
             + "\"ordinaryControllerSlots\":5,\"scoreItemMultiplier\":0,\"stageScoreBefore\":\"0\",\"stageTarget\":\"160\",\"bindings\":null,\"debug\":false" + (trait == null ? "" : ",\"trait\":" + trait) + "}" + (expected == null ? "" : ",\"expected\":" + expected) + "}";
        // v1.2 (T-214): a file is written for the rules it is run on, p1.2.0 now.
        private static string Sample(params string[] cases) => "{\"schema\":\"v117-golden-1\",\"configVersion\":\"p1.2.0\",\"cases\":[" + string.Join(",", cases) + "],\"functions\":{\"probability\":[{\"id\":\"PV-1\",\"input\":{\"faces\":" + Eight(",\"weight\":1") + ",\"largeBuff\":true,\"smallBuff\":false,\"c34Stars\":[1],\"c35Stars\":[]},"
            + "\"expected\":{\"units\":[34314,34314,34314,167647,167647,167647,167647,226470]}}]}}";

        /// <summary>A file in the new format: sides E01 to E08, a trait with and without growth, no trait, a probability vector. The
        /// numbers are those of V117ScoreTests and V117DieKindTests.</summary>
        [Test] public void V117_TheEntryReadsEightSidedDiceAndATrait()
        {
            string file = Sample(Case("A", "{\"definitionId\":\"C81\",\"growth\":0}", null, 7, 8), Case("B", "{\"definitionId\":\"C81\",\"growth\":300}", null, 7, 8), Case("C", "null", null, 7, 8), Case("D", null, null, 7, 8), Case("E", "{\"definitionId\":\"C83\",\"growth\":0}", null, 4, 5, 6, 7, 8));
            var outcome = V117Reference.Run(file, cfg); Assert.That(outcome.differences, Is.Empty); Assert.That((outcome.cases, outcome.vectors, outcome.compared), Is.EqualTo((5, 1, 1)));
            var written = V113Golden.List(outcome.output["cases"]).Select(V113Golden.Obj).ToDictionary(c => (string)c["id"], c => V113Golden.Obj(c["expected"]));
            Assert.That(written.Values.Select(e => e["score"]), Is.EqualTo(new[] { "90", "135", "15", "15", "900" }));
            Assert.That(V113Golden.Strings(written["A"]["triggeredSourceIds"]), Is.EqualTo(new[] { "TRAIT" })); Assert.That(V113Golden.List(written["C"]["triggeredSourceIds"]), Is.Empty);
            Assert.That(V117Reference.Json(V113Golden.Obj(written["A"]["afterScorePlan"])["growthChanges"]), Is.EqualTo("[{\"ownerInstanceId\":\"TRAIT\",\"abilityId\":\"C81\",\"delta\":100,\"reset\":false,\"halve\":false}]"));
            // What it writes can be read again as the expected block, and then nothing differs.
            string again = Sample(Case("A", "{\"definitionId\":\"C81\",\"growth\":0}", V117Reference.Json(written["A"]), 7, 8));
            outcome = V117Reference.Run(again, cfg); Assert.That(outcome.differences, Is.Empty); Assert.That(outcome.compared, Is.EqualTo(2));
        }

        /// <summary>A wrong number, a missing field, an unknown one, a refused input and a wrong vector are each reported.</summary>
        [Test] public void V117_TheEntryReportsEveryDifference()
        {
            var right = V117Reference.Write(ScoreCalculator.Evaluate(V113Golden.Snapshot(new V113GoldenCase { id = "A", input = V113Golden.Obj(V113Golden.Obj(V112Json.Parse(Case("A", "{\"definitionId\":\"C81\",\"growth\":0}", null, 7, 8)))["input"]) }, cfg), cfg), cfg);
            Func<Action<Dictionary<string, object>>, List<string>> run = edit => { var e = new Dictionary<string, object>(right); edit(e); return V117Reference.Run(Sample(Case("A", "{\"definitionId\":\"C81\",\"growth\":0}", V117Reference.Json(e), 7, 8)), cfg).differences; };
            Assert.That(run(e => { }), Is.Empty); Assert.That(run(e => e["score"] = "91").Single(), Is.EqualTo("A score: expected 91 actual 90")); Assert.That(run(e => e.Remove("redMult100")).Single(), Does.Contain("redMult100")); Assert.That(run(e => e["other"] = 1L).Single(), Does.Contain("other"));
            Assert.That(run(e => e["triggeredSourceIds"] = new List<object>()).Single(), Does.StartWith("A triggeredSourceIds"));
            Assert.That(V117Reference.Run(Sample(Case("A", "{\"definitionId\":\"C999\",\"growth\":0}", null, 7, 8)), cfg).differences.Single(), Does.StartWith("A the game refuses the input"));
            Assert.That(V117Reference.Run(Sample().Replace("226470", "226471"), cfg).differences.Single(), Does.StartWith("PV-1 units")); Assert.That(V117Reference.Run(Sample().Replace("p1.2.0", "p1.1.7"), cfg).differences.Single(), Does.StartWith("configVersion"));
            Assert.Throws<InvalidDataException>(() => V117Reference.Run(Sample(Case("A", null, null, 7), Case("A", null, null, 8)), cfg));
        }

        /// <summary>The file entry of the host: its exit codes and what it writes.</summary>
        [Test] public void V117_TheEntryOfTheHost()
        {
            string folder = Path.Combine(Path.GetTempPath(), "dicecraft-v117-ref-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            try
            {
                string input = Path.Combine(folder, "in.json"), output = Path.Combine(folder, "out", "out.json"); var log = new StringWriter();
                File.WriteAllText(input, Sample(Case("A", null, null, 7, 8))); Assert.That(V117Reference.RunFile(input, output, cfg, log), Is.EqualTo(0)); Assert.That(log.ToString(), Does.Contain("CASES 1 VECTORS 1 COMPARED 1 DIFFERENCES 0")); Assert.That(File.ReadAllText(output), Does.Contain("\"score\":\"15\""));
                File.WriteAllText(input, Sample().Replace("226470", "1")); Assert.That(V117Reference.RunFile(input, output, cfg, log), Is.EqualTo(1));
                File.WriteAllText(input, "{\"cases\":[]}"); Assert.That(V117Reference.RunFile(input, output, cfg, log), Is.EqualTo(2), "nothing compared is no success");
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
