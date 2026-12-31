using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.6 acceptance E07 as rewritten by docs/specs/v116/RULES_DELTA.md 13.1 A30 (approved by the user 2026-12-15):
    /// the main line changes only through the listed changes. Under the control configuration (no diamond upgrade: weight 0
    /// and no guarantee; the 25-card unique list; no boomerang cap; the old C151 values; the p1.1.5 targets) the two
    /// 24-stage traces the p1.1.5 release replayed from its unpacked build give, after every command, the same canonical
    /// state as the p1.1.5 release code. The p1.1.5 side is the reference E07ControlReplayV116.json, written by
    /// tools/v116_e07_reference.py from the release commit; the canonical text is E07ControlReplay.cs.
    /// </summary>
    public sealed class V116E07ControlReplayTests : SessionTestSupport
    {
        private const string ReferencePath = "DicePrototype/Assets/Game/Data/E07ControlReplayV116.json";
        private const string CanonicaliserPath = "DicePrototype/Assets/Game/Tests/EditMode/Session/E07ControlReplay.cs";
        private const string ConfigPath = "DicePrototype/Assets/Game/Data/P0Config.json";

        private static string Repo(string relative)
        {
#if UNITY_5_3_OR_NEWER
            return Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "..", "..", relative));
#else
            return Path.Combine(Directory.GetCurrentDirectory(), relative);
#endif
        }
        private static Dictionary<string, object> reference;
        private static Dictionary<string, object> Reference()
        {
            if (reference != null) return reference;
            var root = Obj(E07ControlReplay.Json.Parse(File.ReadAllText(Repo(ReferencePath))));
            if ((string)root["schema"] != "v116-e07-control-1") throw new InvalidOperationException("Unexpected E07 reference schema.");
            return reference = root;
        }
        private static Dictionary<string, object> Obj(object v) => (Dictionary<string, object>)v;
        private static List<object> List(object v) => (List<object>)v;
        private static string[] Strings(object v) => List(v).Select(x => (string)x).ToArray();

        /// <summary>The release configuration as a new object, not yet validated (validation caches the diamond reading).</summary>
        private static GameConfig Load()
        {
            string json = GameConfig.PrepareJsonForUnity(File.ReadAllText(Repo(ConfigPath)));
#if UNITY_5_3_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<GameConfig>(json);
#else
            return System.Text.Json.JsonSerializer.Deserialize<GameConfig>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }
        /// <summary>A30's control: the release configuration with exactly these items taken back. Text fields stay as released
        /// (no state holds them).</summary>
        private static GameConfig Control()
        {
            var c = Load(); var p115 = Obj(Reference()["control"]);
            c.Loot(GameConfig.DiamondLootKindId).weight = 0;
            c.diamondLoot.guaranteeFirstCycle = 0; c.diamondLoot.guaranteeLastCycle = 0;
            c.shop.uniqueControllerIds = Strings(p115["uniqueControllerIds"]);
            c.Controller("C158").parameters.maxRepeatedScores = int.MaxValue; // p1.1.5 had no cap
            var c151 = Obj(p115["C151"]);
            c.Controller("C151").parameters.additivePerEmptyOrdinarySlot100 = checked((int)(long)c151["additivePerEmptyOrdinarySlot100"]);
            c.Controller("C151").parameters.multiplierPerEmptyOrdinarySlot100 = checked((int)(long)c151["multiplierPerEmptyOrdinarySlot100"]);
            var targets = Obj(p115["normalTargets"]);
            foreach (var d in c.difficulties) d.normalTargets = Strings(targets[d.id]);
            return c;
        }

        [Test]
        public void ControlConfigurationLoadsOnlyThroughTheTestEntry()
        {
            var control = Control();
            Assert.Throws<InvalidOperationException>(() => control.Validate(), "the release check must refuse the control");
            Assert.Throws<InvalidOperationException>(() => new GameSession(control, new MemorySaveStore()), "the public session must refuse the control");
            Assert.DoesNotThrow(() => GameSession.ForE07Control(Control(), new MemorySaveStore()));
            Assert.Throws<InvalidOperationException>(() => Load().ValidateE07Control(), "the control entry must refuse the release configuration");
            // Each control item alone is refused by the release check; the control entry refuses a control that keeps L7.
            Assert.Throws<InvalidOperationException>(() => { var c = Load(); c.Loot(GameConfig.DiamondLootKindId).weight = 0; c.Validate(); });
            Assert.Throws<InvalidOperationException>(() => { var c = Load(); c.diamondLoot.guaranteeFirstCycle = 0; c.diamondLoot.guaranteeLastCycle = 0; c.Validate(); });
            Assert.Throws<InvalidOperationException>(() => { var c = Load(); c.shop.uniqueControllerIds = c.shop.uniqueControllerIds.Take(25).ToArray(); c.Validate(); });
            Assert.Throws<InvalidOperationException>(() => { var c = Control(); c.Loot(GameConfig.DiamondLootKindId).weight = 10; c.ValidateE07Control(); });
            Assert.Throws<InvalidOperationException>(() => { var c = Control(); c.diamondLoot.guaranteeFirstCycle = 4; c.diamondLoot.guaranteeLastCycle = 7; c.ValidateE07Control(); });
        }

        [Test]
        public void ControlTakesBackOnlyTheListedValues()
        {
            var p115 = Obj(Reference()["control"]);
            Assert.That(Strings(p115["uniqueControllerIds"]), Is.EqualTo(cfg.shop.uniqueControllerIds.Take(25).ToArray()), "p1.1.5's list is the release list without C74, C82, C86, C149");
            var c151 = Obj(p115["C151"]);
            Assert.That((long)c151["additivePerEmptyOrdinarySlot100"], Is.EqualTo(125)); Assert.That((long)c151["multiplierPerEmptyOrdinarySlot100"], Is.EqualTo(125));
            Assert.That(cfg.Controller("C151").parameters.additivePerEmptyOrdinarySlot100, Is.EqualTo(150)); Assert.That(cfg.Controller("C151").parameters.multiplierPerEmptyOrdinarySlot100, Is.EqualTo(150));
            // The W6 curves kept stages 1-7 and raised the rest (W6_CALIBRATION.md).
            var targets = Obj(p115["normalTargets"]);
            Assert.That(targets.Keys.OrderBy(k => k, StringComparer.Ordinal), Is.EqualTo(cfg.difficulties.Select(d => d.id).OrderBy(k => k, StringComparer.Ordinal)));
            foreach (var d in cfg.difficulties)
            {
                var old = Strings(targets[d.id]); Assert.That(old.Length, Is.EqualTo(24), d.id);
                for (int i = 0; i < 24; i++)
                {
                    var was = ExactScoreMath.Parse(old[i]); var now = ExactScoreMath.Parse(d.normalTargets[i]);
                    if (i < 7) Assert.That(now, Is.EqualTo(was), d.id + " stage " + (i + 1)); else Assert.That(now >= was, Is.True, d.id + " stage " + (i + 1));
                }
            }
        }

        /// <summary>4-c: a window written 0-0 is no guarantee. With L7 at weight 0 an L7 in the plan could only come from the
        /// guarantee; under the release configuration every plan has one in cycles 4-7.</summary>
        [Test]
        public void EmptyGuaranteeWindowDrawsNothing()
        {
            var control = Control();
            for (uint seed = 5000; seed < 5020; seed++)
            {
                var s = GameSession.ForE07Control(control, new MemorySaveStore());
                var c = Command(s, CommandKind.NewRun); c.seed = seed; c.difficultyId = seed % 2 == 0 ? "D1" : "D3";
                Assert.That(s.Execute(c).accepted, Is.True);
                Assert.That(s.State.cycles.Select(x => x.lootKind), Has.None.EqualTo(GameConfig.DiamondLootKindId), "control, seed " + seed);
                var r = New(seed);
                Assert.That(r.State.cycles.Skip(3).Take(4).Select(x => x.lootKind), Has.Some.EqualTo(GameConfig.DiamondLootKindId), "release, seed " + seed);
            }
        }

        [Test]
        public void CanonicalTextIsTheOneTheReferenceUsed()
        {
            string text = File.ReadAllText(Repo(CanonicaliserPath));
            Assert.That(E07ControlReplay.FileHash(text), Is.EqualTo((string)Obj(Reference()["source"])["canonicaliserSha256"]),
                "E07ControlReplay.cs changed after the reference was written: run tools/v116_e07_reference.py write and review the change");
        }

        /// <summary>v1.1.7 (T-106): E07ControlReplay.Run with one thing taken out of the text: the field `trait` p1.1.7 added,
        /// while it holds nothing. The canonicaliser and the reference are not touched (the reference pins the hash of the
        /// canonicaliser), so this is written here.</summary>
        private static List<E07ControlReplay.Step> Run(GameSession session, string traceJson)
        {
            var steps = new List<E07ControlReplay.Step>(); int n = 0;
            foreach (var raw in List(Obj(E07ControlReplay.Json.Parse(traceJson))["steps"]))
            {
                n++; var c = P116Recordings.Command(Obj(raw), "e07_" + n, session.State == null ? 0 : session.State.actionSequence);
                if (c.kind == CommandKind.ConfirmLocks) foreach (var id in c.dieIds) session.TogglePending(id);
                var r = session.Execute(c); string outcome = r.accepted ? "ok" : "no:" + r.error;
                string text = n + " " + c.kind + " " + outcome + "\n " + P116Recordings.AsBefore(E07ControlReplay.StateText(session.State)).Replace("trait=null;", "") + "\n";
                steps.Add(new E07ControlReplay.Step { index = n, kind = c.kind.ToString(), outcome = outcome, hash = P116Recordings.Sha256(text) });
                if (!r.accepted) break;
            }
            return steps;
        }

        [TestCase(0)]
        [TestCase(1)]
        public void P115TraceReplaysUnderTheControl(int index)
        {
            var trace = Obj(List(Reference()["traces"])[index]);
            string text = File.ReadAllText(Repo((string)trace["file"]));
            Assert.That(E07ControlReplay.FileHash(text), Is.EqualTo((string)trace["sha256"]), "the trace file changed");
            var expected = List(trace["steps"]).Select(Obj).ToList();
            Assert.That(expected.Count, Is.EqualTo((long)trace["stepCount"]));

            var session = GameSession.ForE07Control(Control(), new MemorySaveStore());
            var actual = Run(session, text);
            int same = 0;
            while (same < Math.Min(actual.Count, expected.Count) && actual[same].kind == (string)expected[same]["kind"] && actual[same].outcome == (string)expected[same]["outcome"] && actual[same].hash == (string)expected[same]["hash"]) same++;
            if (same < expected.Count)
            {
                string got = same < actual.Count ? actual[same].kind + " " + actual[same].outcome + " " + actual[same].hash : "<trace ended>";
                Assert.Fail((string)trace["file"] + ": step " + (same + 1) + " differs. Expected " + expected[same]["kind"] + " " + expected[same]["outcome"] + " " + expected[same]["hash"] + ", got " + got);
            }
            Assert.That(actual.Count, Is.EqualTo(expected.Count));
            var end = session.State;
            Assert.That(end.phase, Is.EqualTo((string)trace["finalPhase"])); Assert.That(end.stage.stageId, Is.EqualTo((string)trace["finalStageId"]));
            Assert.That(end.difficultyId, Is.EqualTo((string)trace["difficultyId"]));
        }
    }
}
