using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private DebugScene DiamondDrawScene116(int mimic, bool forced)
        {
            var scene = InformationScene07(Art07FixtureKind.SharedHalf);
            scene.controllers[1].star = 2;
            if (mimic == 0) scene.controllers.RemoveAt(0);
            else scene.controllers[0].star = mimic;
            if (!forced) scene.randomOverrides.Clear();
            ApplyInformationScene07(scene);
            return scene;
        }

        [UnityTest]
        public IEnumerator PLAY_W9_C53_AllNineDiamondRowsWithAndWithoutCopies()
        {
            StartRun("116530");
            int[] diamond = { 2, 2, 2, 3, 4, 4, 6, 6, 8 };
            string[] labels = { "×1", "×1", "×1", "×1.5", "×2", "×2", "×3", "×3", "×4" };
            foreach (int mimic in new[] { 0, 1, 2 })
            {
                DiamondDrawScene116(mimic, false);
                string before = StateJson();
                byte[] save = File.ReadAllBytes(app.SaveLocation);
                var range = app.Session.PreviewScoreRange();
                Click("RandomPreview");
                for (int i = 0; i < diamond.Length; i++)
                {
                    bool mixed = mimic == 1 && i == 0;
                    int copyUnits = mimic == 0 ? 2 : mixed ? 1 : diamond[i];
                    // SharedHalf uses blue 1..5 with two rolls left: (15 + 6) × 11, floor only after both factors.
                    string score = (231 * diamond[i] * copyUnits / 4).ToString();
                    Assert.That(InformationText07("RandomFactor" + i), Is.EqualTo(mixed ? "钻石 ×1\n一星 ×0.5" : labels[i]));
                    Assert.That(InformationText07("RandomScore" + i), Is.EqualTo(PlayerNumberFormat.Exact(score)));
                    if (i == 0) Assert.That(score, Is.EqualTo(range.minimum.score));
                    if (i == 8) Assert.That(score, Is.EqualTo(range.maximum.score));
                }
                Click("RandomBranch0");
                Assert.That(HasActive("CopyExactScore"), Is.True);
                Click("CloseDialog");
                Assert.That(StateJson(), Is.EqualTo(before));
                CollectionAssert.AreEqual(save, File.ReadAllBytes(app.SaveLocation));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PLAY_W9_C53_ForcedFirstSlotRevealsOnceAndRecordsEachReading()
        {
            StartRun("116531");
            foreach (int mimic in new[] { 1, 2 })
            {
                var scene = DiamondDrawScene116(mimic, true);
                FinalOptions07("Normal", false);
                yield return WaitForIdle();
                string owner = scene.controllers[1].instanceId;
                string before = StateJson();
                Click("RandomPreview");
                string forced = mimic == 1 ? "钻石 ×1，一星 ×0.5" : "×1";
                Assert.That(InformationText07("RandomOwner" + owner + "Body"), Does.Contain("仅下一次覆盖：" + forced));
                Assert.That(HasActive("RandomBranch0"), Is.False);
                Click("CloseDialog");
                Assert.That(StateJson(), Is.EqualTo(before));
                yield return null;
                var result = app.Send(new SessionCommand { kind = CommandKind.Submit });
                Assert.That(result.accepted, Is.True, result.error);
                Assert.That(result.receipt.submission.snapshot.resolvedRandomChoices.Single().position, Is.Zero);
                Assert.That(app.Session.State.randomOverrides, Is.Empty);
                yield return WaitFxPhase07(PresentationPhase.ControllerAndEnchant);
                Assert.That(LiveFx07("fx_random_reveal").Single().value.text, Is.EqualTo("×1"));
                string copy = mimic == 1 ? "×0.5" : "×1";
                var summary = app.canvas.GetComponentsInChildren<TextMeshProUGUI>().Single(t => t.name == "Text" && t.transform.parent.name == "Summary");
                Assert.That(summary.text, Does.Contain("合计 " + copy + "）"));
                if (mimic == 1)
                    Assert.That(app.CommittedPresentationDetails07.Any(line => line.Contains("#1 百变模仿 ×0.5") && line.Contains("#2 错乱乘积 ×1")), Is.True);
                app.SkipVisual();
                yield return WaitForIdle();
                Click("Controller_" + scene.controllers[0].instanceId);
                string detail = InformationText07("CurrentBody").Replace("，\n", "，");
                Assert.That(detail, Does.Contain("上一手抽到 " + copy + "（"));
                Assert.That(detail, Does.Contain(mimic == 1 ? "×0.5、×1.5、×4 各约 11%" : "×1 约 33%"));
                Click("CloseDialog");
                Click("Controller_" + owner);
                Assert.That(InformationText07("CurrentBody"), Does.Contain("上一手抽到 ×1（"));
                Click("CloseDialog");
            }
        }

        [UnityTest]
        public IEnumerator PLAY_W9_C53_DebugChoicesCycleOnlyValidLegacyValues()
        {
            StartRun("116532");
            var scene = DiamondDrawScene116(1, false);
            string button = "BranchC53" + scene.controllers[1].instanceId;
            string before = StateJson();
            app.ShowDebugPanel();
            Click("ReloadDebugDraft");
            Click("DebugTab4");
            foreach (string label in new[] { "第 2 格 · ×1", "第 5 格 · ×2", "第 7 格 · ×3", "第 9 格 · ×4",
                         "第 1 格 · 钻石 ×1，一星 ×0.5", "第 4 格 · ×1.5", "随机" })
            {
                Click(button);
                Assert.That(InformationButton07(button), Does.Contain(label));
                yield return null;
            }
            Assert.That(StateJson(), Is.EqualTo(before));
        }
    }
}
