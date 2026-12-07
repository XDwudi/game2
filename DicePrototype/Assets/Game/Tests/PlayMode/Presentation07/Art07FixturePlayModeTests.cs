using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using DiceCraft.Verification;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using TMPro;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [UnityTest] public IEnumerator PLAY_ART07_G147UsesPublicDebugCommandsAndPreservesNormalCheckpoint()
        {
            app.StartNew("20261031"); byte[] normal = File.ReadAllBytes(app.SaveLocation);
            var report = Art07Fixtures.Apply(app, Art07FixtureKind.G147);
            Assert.That(report.expectedValuesMatched, Is.True); Assert.That(report.previewScore, Is.EqualTo("69498")); /* p1.1.5 (T-026): 36 x 33 x 6.5 x 9; p1.1.4 79380, p1.1.0 181440 */ Assert.That(report.locked, Is.EqualTo(5));
            var receipt = Art07Fixtures.Submit(app, Art07FixtureKind.G147); string committed = GameSession.StateHash(app.Session.State);
            Assert.That(receipt.ChainCount, Is.EqualTo(4)); Assert.That(receipt.ComboTier, Is.EqualTo(4)); app.SkipVisual();
            Assert.That(GameSession.StateHash(app.Session.State), Is.EqualTo(committed));
            // The top tier keeps its own reproducible scene.
            var burst = Art07Fixtures.Apply(app, Art07FixtureKind.Burst08); Assert.That(burst.previewScore, Is.EqualTo("507546")); /* p1.1.5 (T-026): level 56, 36 x 241 x 6.5 x 9; p1.1.4 510300 at level 42, p1.1.0 596160 at level 20 */
            var top = Art07Fixtures.Submit(app, Art07FixtureKind.Burst08); Assert.That(top.ChainCount, Is.EqualTo(4)); Assert.That(top.ComboTier, Is.EqualTo(5)); app.SkipVisual();
            CollectionAssert.AreEqual(normal, File.ReadAllBytes(Path.Combine(saveDirectory, "active-run.json")));
            yield return null;
        }
        [UnityTest] public IEnumerator PLAY_ART07_AllDiagnosticScenesValidateThroughRealSession()
        {
            foreach (Art07FixtureKind kind in System.Enum.GetValues(typeof(Art07FixtureKind)))
            {
                var report = Art07Fixtures.Apply(app, kind); Assert.That(report.debugWorkspace && report.expectedValuesMatched, Is.True, kind.ToString());
                if (kind == Art07FixtureKind.MaximumTable || kind == Art07FixtureKind.MaximumPool)
                { Assert.That(app.Session.State.dice.Count(d => d.lifetime == "permanent"), Is.EqualTo(8)); Assert.That(ControllerRules.OrdinaryUsed(app.Session.State.controllers, app.Config), Is.EqualTo(4)); }
                if (kind == Art07FixtureKind.ZeroMultiplier)
                { var receipt = Art07Fixtures.Submit(app, kind); Assert.That(receipt.Events.Any(e => e.EffectFamily == "SubmissionIncome"), Is.True); app.SkipVisual(); }
                yield return null;
            }
        }
        [UnityTest] public IEnumerator PLAY_ART07_RealCommittedReceiptThreeSpeedsAndReducedMotionPreserveStateAndSaveBytes()
        {
            Art07Fixtures.Apply(app, Art07FixtureKind.G147); var receipt = Art07Fixtures.Submit(app, Art07FixtureKind.G147); app.SkipVisual();
            string state = GameSession.StateHash(app.Session.State); byte[] disk = File.ReadAllBytes(app.SaveLocation);
            foreach (PresentationSpeed speed in System.Enum.GetValues(typeof(PresentationSpeed))) foreach (bool reduced in new[] { false, true })
            {
                var player = new PresentationPlayer(); var sequence = PresentationSequence.Create(receipt, new PresentationOptions(speed, reduced));
                PresentationReceipt final = null; player.FinalStateRequested += r => final = r;
                player.Play(sequence); player.Clock.Paused = true; player.Tick(100); player.Clock.Paused = false; player.Tick(10);
                Assert.That(final.ScoreDecimal, Is.EqualTo("69498")); Assert.That(final.MultiplierNumeratorDecimal, Is.EqualTo("3861")); Assert.That(final.MultiplierDenominatorDecimal, Is.EqualTo("2")); /* p1.1.5 (T-026): 3861/2; p1.1.4 79380 and 2205, p1.1.0 181440 and 5040 */
                Assert.That(GameSession.StateHash(app.Session.State), Is.EqualTo(state)); CollectionAssert.AreEqual(disk, File.ReadAllBytes(app.SaveLocation));
                yield return null;
            }
        }
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_ART07_TwoHundredFullRendererReplaysKeepNodesMaterialsAndCommittedStateStable()
        {
            bool hadInstant = PlayerPrefs.HasKey("art07.instant"); int originalInstant = PlayerPrefs.GetInt("art07.instant", 0);
            try
            {
                Art07Fixtures.Apply(app, Art07FixtureKind.G147); Art07Fixtures.Submit(app, Art07FixtureKind.G147); app.SkipVisual();
                Click("Pause"); Click("Settings"); Click("SettingsTab2");
                int changes = 0;
                // v1.1 (W09, TX-02): the "Fast" option reads 快速.
                string fastLabel = GameApp.SpeedLabel11("Fast");
                while (!Button("Speed").GetComponentInChildren<TextMeshProUGUI>().text.StartsWith(fastLabel, System.StringComparison.Ordinal) && changes++ < 3) Click("Speed");
                Assert.That(Button("Speed").GetComponentInChildren<TextMeshProUGUI>().text, Does.StartWith(fastLabel)); Click("SettingsDone");
                string committed = GameSession.StateHash(app.Session.State); byte[] disk = File.ReadAllBytes(app.SaveLocation);
                IEnumerator Replay()
                {
                    Assert.That(app.ReplayLastPresentation07(), Is.True); Assert.That(app.PresentationDurationMilliseconds07, Is.GreaterThan(0).And.LessThanOrEqualTo(800));
                    double deadline = Time.realtimeSinceStartupAsDouble + 5;
                    while (app.PresentationPlaying07 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                    Assert.That(app.PresentationPlaying07, Is.False, "Full visual replay must finish without Skip or another rule command.");
                    Assert.That(GameSession.StateHash(app.Session.State), Is.EqualTo(committed));
                    yield return null;
                }
                yield return Replay(); yield return Replay();
                string[] nodes = app.canvas.GetComponentsInChildren<Transform>(true).Select(t => t.GetEntityId().ToString()).OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
                string Describe(Material m)
                {
                    var texture=m.HasProperty("_MainTex")?m.GetTexture("_MainTex"):null;
                    return m.name+" | shader="+(m.shader==null?"null":m.shader.name)+" | texture="+(texture==null?"null":texture.name+"/"+texture.GetEntityId());
                }
                var materialDescriptions=Resources.FindObjectsOfTypeAll<Material>().ToDictionary(m=>m.GetEntityId().ToString(),Describe);
                string[] materials = materialDescriptions.Keys.OrderBy(x => x, System.StringComparer.Ordinal).ToArray();
                for (int i = 0; i < 200; i++)
                {
                    yield return Replay();
                    CollectionAssert.AreEqual(nodes, app.canvas.GetComponentsInChildren<Transform>(true).Select(t => t.GetEntityId().ToString()).OrderBy(x => x, System.StringComparer.Ordinal).ToArray(), "Canvas node growth at replay " + i);
                    var currentMaterials=Resources.FindObjectsOfTypeAll<Material>();
                    string[] currentIds=currentMaterials.Select(m=>m.GetEntityId().ToString()).OrderBy(x=>x,System.StringComparer.Ordinal).ToArray();
                    if(!materials.SequenceEqual(currentIds))
                    {
                        foreach(var id in materials.Except(currentIds))TestContext.WriteLine("MATERIAL_REMOVED "+id+" "+materialDescriptions[id]);
                        foreach(var id in currentIds.Except(materials))TestContext.WriteLine("MATERIAL_ADDED "+id+" "+Describe(currentMaterials.Single(m=>m.GetEntityId().ToString()==id)));
                        foreach(var sub in app.canvas.GetComponentsInChildren<TMP_SubMeshUI>(true))
                            TestContext.WriteLine("TMP_SUBMESH "+sub.transform.parent.name+"/"+sub.name+" active="+sub.gameObject.activeInHierarchy+" fallback="+(sub.fallbackMaterial==null?"null":sub.fallbackMaterial.GetEntityId()+"/"+sub.fallbackMaterial.name));
                    }
                    CollectionAssert.AreEqual(materials,currentIds,"Material growth at replay " + i);
                }
                CollectionAssert.AreEqual(disk, File.ReadAllBytes(app.SaveLocation), "Read-only replay must not write the committed save.");
            }
            finally { if (hadInstant) PlayerPrefs.SetInt("art07.instant", originalInstant); else PlayerPrefs.DeleteKey("art07.instant"); }
        }
    }
}
