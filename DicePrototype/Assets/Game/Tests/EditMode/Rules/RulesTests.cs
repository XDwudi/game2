using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // p1.1.3 (W4): the 160 vectors of the first golden file are the carried L08- inputs of GoldenScoresV113.json
    // (ids V112-V111-L08-G001...), rescored under p1.1.3 and compared by V113Golden (V113GoldenTests.cs). p1.1.2 had them
    // as V111-L08-... in GoldenScoresV112.json, p1.1.1 as the L08- slice of GoldenScoresV111.json (frozen at
    // tools/balance_sim/baseline/).

    public class RulesTests
    {
        private GameConfig config;
        private static string DataPath(string name) => Path.Combine(Application.dataPath, "Game", "Data", name);
        private static GameConfig ReadConfig()
        {
            string json = File.ReadAllText(DataPath("P0Config.json"));
            GameConfig.ValidateJson(json);
            var result = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json));
            result.Validate();
            return result;
        }
        [SetUp] public void Setup() { config = ReadConfig(); }
        public static IEnumerable Goldens()
        {
            // p1.1.2 (W4b): the same 160 inputs, rescored under p1.1.2 by the independent reference (ids V111-L08-G001...);
            // the test names keep the ids of the first file (GOLD-G001...).
            foreach (var item in V113Golden.Carried("L08-")) yield return new TestCaseData(item.id).SetName("GOLD-" + item.originId);
        }

        // The name is historical: the comparison now covers every expected field of the p1.1.2 file (33 fields and
        // the 19 fields of the post-score plan), see V113Golden.ExpectedFieldNames.
        [TestCaseSource(nameof(Goldens))]
        public void Golden_All21Fields_Plan14_AndNoMutation(string id)
        {
            V113Golden.AssertCase(V113Golden.Case(id), config, out _); // also asserts that scoring did not mutate the snapshot
        }

        [Test]
        public void GoldenFile_HasExactly160UniqueCases()
        {
            var cases = V113Golden.Carried("L08-");
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 160).Select(i => "G" + i.ToString("D3")), cases.Select(c => c.originId));
            Assert.That(cases.All(c => c.v111Id == "L08-" + c.originId && c.id == "V112-V111-" + c.v111Id && c.v111Source == "GoldenScores.p0.8.0.json" && c.originFile.EndsWith("/GoldenScores.p0.8.0.json", StringComparison.Ordinal)), Is.True);
        }
        [Test]
        public void GoldenJson_PreservesNullEmptyAndNonemptyGroupIdsExactly()
        {
            var cases = V113Golden.List(V113Golden.Obj(V112Json.Parse("{\"cases\":[{\"expected\":{\"chosenGroupId\":null}},{\"expected\":{\"chosenGroupId\":\"\"}},{\"expected\":{\"chosenGroupId\":\"pair\"}}]}"))["cases"])
                .Select(c => V113Golden.Obj(V113Golden.Obj(c)["expected"])).ToArray();
            Assert.That(cases[0]["chosenGroupId"], Is.Null);
            Assert.That(cases[1]["chosenGroupId"], Is.EqualTo(""));
            Assert.That(cases[2]["chosenGroupId"], Is.EqualTo("pair"));
        }
        private static int CountNulls(object value)
            => value == null ? 1 : value is System.Collections.Generic.Dictionary<string, object> map ? map.Values.Sum(v => CountNulls(v)) : value is System.Collections.Generic.List<object> list ? list.Sum(v => CountNulls(v)) : 0;
        // p1.1.2 file: a missing optional id is an empty string; null is written only where the field notes give it a
        // meaning. In `cases`: "bindings" (a mimic copies its right neighbour), a binding without a target, the card ids
        // of an additive entry that has no card behind it (colour, gold face), and derivedFrom.origin of a carried
        // p1.1.1 input that had no older source (the p1.1.1 new and matrix cases). In `functions`: relaxDistance when the
        // window test falls back to every unused regular modifier and the ticket of a hand that draws none (the
        // stageScoreAfter vectors have no null). In `unlock`: no free-unlock card, the source of a refused command or of a
        // new hand, and the use counts of the free unlock. Every null token of the raw text must be one of those.
        [Test]
        public void GoldenJson_AllOriginalNullTokensAreAccountedFor()
        {
            string json = File.ReadAllText(DataPath(V113Golden.FileName));
            int allNulls = Regex.Matches(json, ":\\s*null(?=\\s*[,}])").Count;
            // p1.1.3 file: derivedFrom.origin is null for the carried p1.1.2 new cases (no older input; the p1.1.1 lineage
            // names its p1.1.1 input there), and handChecks.capacityBeforeItems is null where a hand check has no capacity
            // to compare (W4 field notes).
            int adjacency = 0, unbound = 0, cardless = 0, origins = 0, functionNulls = 0, unlockNulls = 0, beforeItems = 0;
            Action<object> entries = block =>
            {
                if (block == null || !V113Golden.Obj(block).ContainsKey("additiveEntries")) return;
                foreach (var entry in V113Golden.List(V113Golden.Obj(block)["additiveEntries"]).Select(V113Golden.Obj))
                {
                    string kind = V113Golden.Str(entry, "kind"); bool noCard = kind == "color" || kind == "gold";
                    Assert.That(entry["emitterId"] == null, Is.EqualTo(noCard), kind + " emitterId"); Assert.That(entry["stateOwnerId"] == null, Is.EqualTo(noCard), kind + " stateOwnerId");
                    if (noCard) cardless += 2;
                }
            };
            // p1.1.6 file (W4 G-01; TEST_CHANGES M1A): every case of the file is counted, the new p1.1.6 cases included; a
            // carried input whose p1.1.5 label is "new" has no older input either (derivedFrom.origin null).
            foreach (var example in V113Golden.AllCases)
            {
                if (example.IsFromV115 && !example.IsFromV114 && !example.IsFromV112)
                {
                    origins++; Assert.That(example.source, Is.EqualTo("new"), example.id + " has an older source but no origin");
                }
                if (example.input["bindings"] == null) adjacency++; else unbound += V113Golden.Obj(example.input["bindings"]).Values.Count(v => v == null);
                entries(example.expected);
                if (example.handChecks != null && example.handChecks.ContainsKey("expected")) entries(example.handChecks["expected"]);
                if (example.IsFromV112 && !example.IsCarried)
                {
                    origins++; Assert.That(example.v112Source, Is.EqualTo("new"), example.id + " has an older source but no origin");
                }
                // p1.1.5 (W4 G-01; TEST_CHANGES T-015): derivedFrom.origin is null for the p1.1.4 file's own new cases (the
                // p1.1.3 Z cases), which had no older input.
                if (example.IsFromV114 && example.v114Source == "new")
                {
                    origins++; Assert.That(example.IsFromV112, Is.False, example.id + " has an older source but no origin");
                }
                if (example.IsCarried && example.originId == null)
                    Assert.That(example.v111Source == "new" || example.v111Source == "matrix", Is.True, example.id + " has an older source but no origin");
                if (example.handChecks != null && example.handChecks.ContainsKey("capacityBeforeItems") && example.handChecks["capacityBeforeItems"] == null) beforeItems++;
                Assert.That(example.expected["chosenGroupId"], Is.Not.Null, example.id); Assert.That(example.expected["colorId"], Is.Not.Null, example.id);
                Assert.That(V113Golden.Obj(example.expected["afterScorePlan"])["upgradeHandId"], Is.Not.Null, example.id);
                Assert.That(example.input["previousPrimary"], Is.Not.Null, example.id);
                Assert.That(example.expected["primaryHandId"], Is.Not.Null.And.Not.Empty, example.id); Assert.That(example.expected["score"], Is.Not.Null.And.Not.Empty, example.id);
            }
            foreach (var vector in V113Golden.Functions.Values.SelectMany(v => v))
            {
                int allowed = 0; var i = vector.input; var e = vector.expected;
                // p1.1.6: the kinds left to later work packages are not compared here; their nulls (no room limit, no paid
                // price, not merged in this shop, no readings) are those of the file's field notes and are only counted.
                // sellPrice (compared since M1A): paidPrice is null for a card that was not bought in the open shop, and
                // mergedThisShopFrom / mergedPartPrices for a card that was not merged there.
                // mergeResult (compared since M1B-1): readings is null for a card that is not a growth card.
                // grantCount, giftOffer (compared since M1B-2): room is null where no limit of the session is in play.
                if (V113Golden.DeferredFunctionKinds.Contains(vector.kind) || vector.kind == "sellPrice" || vector.kind == "mergeResult" || vector.kind == "grantCount" || vector.kind == "giftOffer") { functionNulls += CountNulls(i) + CountNulls(e); continue; }
                if (vector.kind == "windowCandidates" && e["relaxDistance"] == null) { allowed++; Assert.That(V113Golden.Flag(e, "allRemaining"), Is.True, vector.id); }
                if (vector.kind == "handDisableCandidates" && i["ticket"] == null) { allowed++; Assert.That(V113Golden.Num(e, "ticketCount"), Is.Zero, vector.id); }
                Assert.That(CountNulls(i) + CountNulls(e), Is.EqualTo(allowed), vector.id + " has a null outside the documented places");
                functionNulls += allowed;
            }
            foreach (var raw in V113Golden.UnlockVectors)
            {
                var vector = V113Golden.Obj(raw); var input = V113Golden.Obj(vector["input"]); int allowed = 0;
                if (V113Golden.Obj(input["state"])["unlockCardSourceId"] == null) allowed++;
                allowed += V113Golden.List(input["commands"]).Select(V113Golden.Obj).Count(c => c.ContainsKey("unlockCardSourceId") && c["unlockCardSourceId"] == null);
                foreach (var result in V113Golden.List(V113Golden.Obj(vector["expected"])["results"]).Select(V113Golden.Obj))
                {
                    if (result["source"] == null) { allowed++; Assert.That(!V113Golden.Flag(result, "accepted") || V113Golden.Str(result, "op") != "unlock", Is.True, V113Golden.Str(vector, "id") + " an accepted unlock without a source"); continue; }
                    var source = V113Golden.Obj(result["source"]);
                    if (V113Golden.Str(source, "sourceId") == "C154") { allowed += 2; Assert.That(source["usesBefore"] == null && source["usesAfter"] == null, Is.True, V113Golden.Str(vector, "id")); }
                }
                Assert.That(CountNulls(vector), Is.EqualTo(allowed), V113Golden.Str(vector, "id") + " has a null outside the documented places");
                unlockNulls += allowed;
            }
            Assert.That(adjacency, Is.GreaterThan(0)); Assert.That(unbound, Is.GreaterThan(0)); Assert.That(cardless, Is.GreaterThan(0)); Assert.That(origins, Is.GreaterThan(0));
            Assert.That(functionNulls, Is.GreaterThan(0)); Assert.That(unlockNulls, Is.GreaterThan(0));
            Assert.That(adjacency + unbound + cardless + origins + functionNulls + unlockNulls + beforeItems, Is.EqualTo(allNulls), "A null token outside the documented places.");
        }
        [Test]
        public void V115_Configuration_Contains187SupportedItemsAnd14Hands2Colors()
        {
            Assert.That(config.controllers.Length + config.consumables.Length + config.services.Length + config.diceUpgrades.Length, Is.EqualTo(187)); // RULES_DELTA 5 and 9: 153 + 13 + 11 + 10
            Assert.That(config.handDefinitions.Length, Is.EqualTo(14)); // RULES_DELTA 2.3: 13 existing hands + scatter
            Assert.That(config.colorDefinitions.Length, Is.EqualTo(2));
        }
        [Test]
        public void Configuration_RejectsMissingZeroOrFalseFields()
        {
            string json = File.ReadAllText(DataPath("P0Config.json"));
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(json.Replace("\"index\": 0", "\"wrongIndex\": 0")));
            Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(json.Replace("\"purchasedDiceChangeCapacity\": false,", "")));
        }
        [Test]
        public void Configuration_RejectsUnknownMissingDuplicateIds()
        {
            config.controllers[0].id = "C99";
            Assert.Throws<InvalidOperationException>(() => config.Validate());
            config = ReadConfig(); config.controllers[0].id = "C02";
            Assert.Throws<InvalidOperationException>(() => config.Validate());
            config = ReadConfig(); config.consumables = config.consumables.Take(6).ToArray();
            Assert.Throws<InvalidOperationException>(() => config.Validate());
        }
        [TestCase("{}")]
        [TestCase("{\"configVersion\":null}")]
        [TestCase("{\"a\":1,\"a\":2}")]
        [TestCase("{\"a\":1,}")]
        [TestCase("[]")]
        public void Configuration_RejectsMalformedOrIncompleteJson(string json)
            => Assert.Throws<ArgumentException>(() => GameConfig.ValidateJson(json));
        [Test]
        public void Configuration_RejectsInvalidWeightsAndFaces()
        {
            config.smoothOtherWeight100 = 0;
            Assert.Throws<InvalidOperationException>(() => config.Validate());
            config = ReadConfig(); config.diceDefinition.faces[0].pipValue = 7;
            Assert.Throws<InvalidOperationException>(() => config.Validate());
        }

        [TestCase("none", false, false, new[] { 166667, 166667, 166667, 166667, 166666, 166666 })]
        [TestCase("smooth", false, false, new[] { 173334, 173334, 173333, 173333, 173333, 133333 })]
        [TestCase("rough", false, false, new[] { 160000, 160000, 160000, 160000, 160000, 200000 })]
        [TestCase("none", true, false, new[] { 153846, 153846, 153846, 153846, 153846, 230770 })]
        [TestCase("none", true, true, new[] { 214286, 142857, 142857, 142857, 142857, 214286 })]
        public void Probability_FiveContractVectors(string texture, bool large, bool small, int[] expected)
        {
            var faces = DiceFactory.CreateStandard(config, 1).faces;
            faces[0].texture = texture;
            CollectionAssert.AreEqual(expected, ProbabilityCalculator.BuildUnits(faces, large, small, config));
        }
        [Test]
        public void Probability_All2916TextureAndBuffCombinations()
        {
            var faces = DiceFactory.CreateStandard(config, 1).faces;
            string[] textures = { "none", "smooth", "rough" };
            int tested = 0, minimum = int.MaxValue;
            for (int pattern = 0; pattern < 729; pattern++)
            {
                int rest = pattern;
                for (int face = 0; face < 6; face++) { faces[face].texture = textures[rest % 3]; rest /= 3; }
                for (int buffs = 0; buffs < 4; buffs++)
                {
                    int[] units = ProbabilityCalculator.BuildUnits(faces, (buffs & 1) != 0, (buffs & 2) != 0, config);
                    Assert.That(units.Sum(), Is.EqualTo(1000000), "Pattern " + pattern + " buffs " + buffs);
                    Assert.That(units.Min(), Is.GreaterThanOrEqualTo(1));
                    minimum = Math.Min(minimum, units.Min()); tested++;
                }
            }
            Assert.That(tested, Is.EqualTo(2916));
#if UNITY_5_3_OR_NEWER
            TestContext.WriteLine("2916 combinations; smallest face allocation = " + minimum);
#else
            Console.WriteLine("2916 combinations; smallest face allocation = " + minimum);
#endif
        }
        [Test]
        public void Probability_TieBreakUsesPhysicalFaceId_NotArrayOrder()
        {
            var faces = DiceFactory.CreateStandard(config, 1).faces.Reverse().ToArray();
            CollectionAssert.AreEqual(new[] { 166666, 166666, 166667, 166667, 166667, 166667 }, ProbabilityCalculator.BuildUnits(faces, false, false, config));
        }
        [Test]
        public void Probability_RepeatedPreviewDoesNotCompoundOrMutate()
        {
            var die = DiceFactory.CreateStandard(config, 1);
            for (int i = 0; i < 6; i++) die.faces[i].texture = i % 2 == 0 ? "smooth" : "rough";
            string before = JsonUtility.ToJson(die);
            int[] expected = ProbabilityCalculator.BuildUnits(die.faces, true, true, config);
            for (int i = 0; i < 20; i++) CollectionAssert.AreEqual(expected, ProbabilityCalculator.BuildUnits(die.faces, true, true, config));
            Assert.That(JsonUtility.ToJson(die), Is.EqualTo(before));
        }
        [Test]
        public void Probability_UsesPermanentPips()
        {
            var die = DiceFactory.CreateStandard(config, 1);
            foreach (var face in die.faces) face.permanentPip = 1;
            // A remote display of 6 is deliberately absent from physical probability inputs.
            CollectionAssert.AreEqual(ProbabilityCalculator.BuildUnits(die.faces, false, false, config), ProbabilityCalculator.BuildUnits(die.faces, true, false, config));
        }
        [Test]
        public void Probability_RejectsIllegalPhysicalData()
        {
            var die = DiceFactory.CreateStandard(config, 1);
            die.faces[1].faceId = "F01";
            Assert.Throws<InvalidOperationException>(() => ProbabilityCalculator.BuildUnits(die.faces, false, false, config));
        }
        [Test]
        public void Rng_ExactFirstFiveOutputs()
        {
            var rng = new GameRng(1);
            CollectionAssert.AreEqual(new uint[] { 270369, 67634689, 2647435461, 307599695, 2398689233 }, Enumerable.Range(0, 5).Select(_ => rng.NextNonZeroUInt()).ToArray());
        }
        [Test]
        public void Rng_RejectionSamplingContractAndClone()
        {
            var rng = new GameRng(1);
            var clone = rng.Clone();
            for (int i = 0; i < 500; i++)
            {
                uint limit = (uint.MaxValue / 1000000u) * 1000000u, u;
                do { u = clone.NextNonZeroUInt() - 1; } while (u >= limit);
                Assert.That(rng.NextIndex(1000000), Is.EqualTo((int)(u % 1000000u)));
                Assert.That(rng.State, Is.EqualTo(clone.State));
            }
            Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextIndex(0));
            Assert.That(new GameRng(0).State, Is.EqualTo(0x9E3779B9u));
        }
        [Test]
        public void Rng_SeedOnlyAcceptsUintDecimal()
        {
            Assert.That(GameRng.TryParseSeed("4294967295", out uint value), Is.True); Assert.That(value, Is.EqualTo(uint.MaxValue));
            foreach (string invalid in new[] { "", "-1", "+1", "1.0", "word", "4294967296", " 1" }) Assert.That(GameRng.TryParseSeed(invalid, out _), Is.False, invalid);
        }
        [Test]
        public void FactoryAndClone_HaveNoSharedMutableFaces()
        {
            var first = DiceFactory.CreateStandard(config, 1);
            var second = DiceFactory.CreateStandard(config, 2);
            var clone = first.Clone();
            first.faces[0].permanentPip = 6;
            Assert.That(second.faces[0].permanentPip, Is.EqualTo(1));
            Assert.That(clone.faces[0].permanentPip, Is.EqualTo(1));
            Assert.That(config.diceDefinition.faces[0].pipValue, Is.EqualTo(1));
        }
        [Test]
        public void Score_RejectsEmptyDuplicateOverCapacityAndInvalidLevels()
        {
            var example = V113Golden.Case("V112-V111-L08-G001"); // p1.1.3 (W4): the same first vector, read from the p1.1.3 file
            var snapshot = V113Golden.Snapshot(example, config);
            Assert.DoesNotThrow(() => ScoreCalculator.Evaluate(snapshot, config), "The template itself must be legal.");
            snapshot.dice = Array.Empty<SubmissionDie>();
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(snapshot, config));
            snapshot = V113Golden.Snapshot(example, config); snapshot.dice = new[] { snapshot.dice[0], snapshot.dice[0] };
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(snapshot, config));
            snapshot = V113Golden.Snapshot(example, config); snapshot.capacity = 0;
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(snapshot, config));
            snapshot = V113Golden.Snapshot(example, config); snapshot.handLevels = new[] { new HandLevel { handId = "pair", level = 13 } }; // p1.1.1: the normal cap is 12
            Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(snapshot, config));
        }
        [Test]
        public void Score_EqualUpgradedMultipliersPreferHigherStructuralRank()
        {
            var snapshot = new SubmissionSnapshot
            {
                capacity = 6,
                // RULES_DELTA 2.3: level 2 full house is 6 + 2 x 3.5; level 2 quads is 8 + 2 x 2.5. Both are 13.
                handLevels = new[] { new HandLevel { handId = "full_house", level = 2 }, new HandLevel { handId = "quads", level = 2 } },
                dice = new[] { 4, 4, 4, 4, 2, 2 }.Select((p, i) => new SubmissionDie
                {
                    dieId = "D" + (i + 1).ToString("D3"),
                    faceId = "F01",
                    currentPip = p,
                    currentColor = "blue",
                    permanentSixFaceSum = 21
                }).ToArray()
            };
            var actual = ScoreCalculator.Evaluate(snapshot, config);
            Assert.That(actual.chosenGroupId, Is.EqualTo("quads"));
            Assert.That(actual.groupMult100, Is.EqualTo(1300));
            Assert.That(actual.score, Is.EqualTo("280")); // 20 x (13 + 1 for all blue)
        }
    }
}
