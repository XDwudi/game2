#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.7 P1 (docs/specs/v117/briefs/P1_DELIVERY.md 2.3): the packaged replay's own code plays the first shop of two release
    /// traces through the real pages: the eight-sided set up to the purchase of a new eight-sided die, and the red set. It checks
    /// what p1.1.7 added to that code (set and trait on the new-run dialog, trait card, card slots, marks of the eight-sided
    /// dice) before a package exists. It writes smoke.json next to its pictures in artifacts/ and replaces no packaged replay.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class SmokeStep117 { public string kind, phase; public string[] marks; }
        [Serializable] private sealed class SmokeTrace117 { public SmokeStep117[] steps; public string[] startDiceKinds; public string startTraitId; public int startSlots; }
        [Serializable] private sealed class SmokeReport117
        {
            public string status, startingSetId, startTraitId, newRunTrait, traitCard, shopCapacity;
            public string[] startDiceKinds, marks, images; public int stepsSent, startSlots, startSlotsUsed, startCards, shopSlots, shopSlotsUsed;
        }

        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_P1_ThePackagedReplayPlaysTheEightSidedSet() => ReplaySmoke117("oct", "d8-bought");
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_P1_ThePackagedReplayPlaysASetWithATrait() => ReplaySmoke117("red", null);

        private IEnumerator ReplaySmoke117(string set, string mark)
        {
            string name = "p117_D1_" + set + (set == "oct" ? "_main" : "_through-three") + ".json";
            string json = File.ReadAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v119", "balance", name))).Replace("\r\n", "\n");
            var trace = JsonUtility.FromJson<SmokeTrace117>(json);
            int last = mark == null ? Array.FindIndex(trace.steps, s => s.kind == "LeaveShop") : Array.FindIndex(trace.steps, s => s.marks != null && s.marks.Contains(mark));
            Assert.That(last, Is.GreaterThan(5), name);
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v117", "replay-smoke", set + "-" + Screen.width + "x" + Screen.height + "-" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffffffZ")));
            WriteRecords116(s => s.NoteRun(Won116("std", "D1"))); // opens the six other sets
            app.Refresh(); yield return W11Settle();
            var host = new GameObject("InactiveReleaseSmokeDriver117"); host.SetActive(false);
            try
            {
                yield return host.AddComponent<Art073CaptureTour>().CaptureReleaseNavigationSmoke(app, FirstSteps117(json, last + 1), root);
                var report = JsonUtility.FromJson<SmokeReport117>(File.ReadAllText(Path.Combine(root, "smoke.json")));
                var row = app.Config.StartingSet(set); string trait = app.Config.Controller(row.traitControllerId).displayName;
                Assert.That((report.status, report.stepsSent, report.startingSetId), Is.EqualTo(("editor-smoke-completed", last, set)));
                Assert.That(report.startDiceKinds, Is.EqualTo(trace.startDiceKinds)); Assert.That(report.startDiceKinds.Distinct(), Is.EqualTo(new[] { set == "oct" ? "d8" : "d6" }));
                Assert.That((report.startTraitId, report.startSlots, report.startSlotsUsed, report.startCards), Is.EqualTo((row.traitControllerId, row.initialControllerSlots, 0, 0)), "the trait takes no slot");
                Assert.That(report.newRunTrait, Does.Contain(trait)); Assert.That(report.traitCard, Is.EqualTo(trait));
                Assert.That(report.shopCapacity, Does.Contain(report.shopSlotsUsed + "/" + report.shopSlots));
                Assert.That(report.marks, Is.EqualTo(trace.steps.Take(last + 1).SelectMany((s, i) => (s.marks ?? new string[0]).Select(m => i + ":" + m))));
                Assert.That(app.Session.State.trait.definitionId, Is.EqualTo(row.traitControllerId)); Assert.That(app.Session.State.phase, Is.EqualTo(trace.steps[last].phase));
                foreach (string page in new[] { "new-run", "HandReady-normal", "Shop-normal" }) Assert.That(report.images.Count(i => i.EndsWith("-" + page + ".png")), Is.EqualTo(1), page);
                TestContext.Out.WriteLine("Replay smoke " + root);
            }
            finally { UnityEngine.Object.Destroy(host); }
        }

        /// <summary>The recording with its first steps only: the lines of the later ones are cut out, the rest stays as recorded.</summary>
        private static string FirstSteps117(string json, int count)
        {
            const string open = "\n  \"steps\": [\n", end = "\n    }", close = "\n  ]";
            int start = json.IndexOf(open, StringComparison.Ordinal); Assert.That(start, Is.GreaterThan(0), "the recorder's own layout");
            int at = start; for (int i = 0; i < count; i++) at = json.IndexOf(end, at + 1, StringComparison.Ordinal);
            string cut = json.Substring(0, at + end.Length) + json.Substring(json.IndexOf(close, at, StringComparison.Ordinal));
            Assert.That(JsonUtility.FromJson<SmokeTrace117>(cut).steps.Length, Is.EqualTo(count));
            return cut;
        }
    }
}
#endif
