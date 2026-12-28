using System;
using System.Collections;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        // R11: C94 contributes four repeated scores per die at two stars, but no retrigger events.
        // Four dice and C66 on three low pips give 19. Five give 20, + C03 gives 21, + diamond C66 gives 40.
        private void BoomerangScene116(int repeats, int star, bool halved = false)
        {
            var cards = repeats == 0 ? new[] { "C158" } : star == 0 ? new[] { "C94" }
                : repeats == 20 ? new[] { "C94", "C158" } : new[] { "C94", repeats == 21 ? "C03" : "C66", "C158" };
            int[] pips = repeats == 19 ? new[] { 1, 2, 3, 4, 5 } : new[] { 1, 2, 3, 2, 1 };
            var scene = W11Scene(cards, pips, "bbbbb", repeats == 19 ? 4 : 5, true,
                stageIndex: halved ? 5 : 3, modifier: halved ? "B29" : "", target: "99999999", items: 0);
            foreach (var card in scene.controllers)
                card.star = card.definitionId == "C158" ? star : card.definitionId == "C94" || repeats == 40 ? 2 : 1;
            W11Apply(scene);
            var b = app.Session.PreviewScoreRange().minimum;
            Assert.That(b.repeatedScores, Is.EqualTo(repeats));
            Assert.That(b.repeatedScoresCounted, Is.EqualTo(Math.Min(20, repeats)));
        }

        private TextMeshProUGUI BoomerangRow116(string prefix, string expected)
        {
            var rows = V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false)
                .Where(t => t.name.StartsWith(prefix, StringComparison.Ordinal) && t.text.Contains("回旋镖")).ToArray();
            Assert.That(rows.Length, Is.EqualTo(1), prefix + " " + expected);
            var row = rows.Single();
            Assert.That(row.text, Does.Contain(expected));
            V112ScrollTo(row.rectTransform);
            VisibleText115(row, prefix + " " + expected);
            return row;
        }

        [UnityTest] public IEnumerator PLAY_V116_R11_OppositePipCountBelongsToTheOtherCardsStar()
        {
            StartRun("116112");
            foreach (int star in new[] { 1, 2 })
            {
                BoomerangScene116(20, star);
                var card = app.Session.State.controllers.Single(c => c.definitionId == "C158");
                Click("Controller_" + card.instanceId); yield return W11Settle();
                var rules = FindActive<TextMeshProUGUI>("Rules114Body");
                Assert.That(rules.text.Replace("\n", ""), Does.Contain("“表里如一”让每颗骰子多算 1 次，钻石 4 次"));
                Assert.That(rules.text.Replace("\n", ""), Does.Contain(star == 1 ? "8 次约 ×2.48" : "8 次约 ×3.06"));
                Assert.That(ShownLabel119(PageText119(), "State", star == 1 ? "得分 ×1.12" : "得分 ×1.15"), Is.Not.Null); // V1.1.9: the number in a block
                V112ScrollTo(rules.rectTransform); VisibleText115(rules, "C158 and diamond C94");
                Click("CloseDialog"); yield return null;
            }
        }

        [UnityTest] public IEnumerator PLAY_V116_R11_PreviewShowsActualAndCountedScoresForBothStars()
        {
            StartRun("116111");
            foreach (int star in new[] { 1, 2 })
            foreach (int repeats in new[] { 19, 20, 21, 40 })
            {
                BoomerangScene116(repeats, star);
                string before = StateJson();
                string power = (star == 1 ? " ×1.12^" : " ×1.15^") + Math.Min(20, repeats);
                string expected = "回旋镖" + power + (repeats > 20 ? $"（重复计分 {repeats} 次，按 20 次计）" : $"（计入 {repeats} 次）");
                Click("Factor0"); yield return W11Settle();
                var row = BoomerangRow116("Source", expected);
                Assert.That(row.text.Contains("按 20 次计"), Is.EqualTo(repeats > 20));
                Click("FullScoreDetails"); yield return W11Settle();
                BoomerangRow116("GlobalStep", expected);
                Click("CloseDialog"); yield return null;
                Assert.That(StateJson(), Is.EqualTo(before), "preview must be read-only");
            }
            // One-star mimic beside its diamond owner. Both use the same count, with distinct bases and positions.
            var mixed = W11Scene(new[] { "C94", "C41", "C158" }, new[] { 1, 2, 3, 4, 5 }, "bbbbb", 5, true, items: 0);
            mixed.controllers[0].star = mixed.controllers[2].star = 2;
            W11Apply(mixed);
            Click("Factor0"); yield return W11Settle();
            var sources = V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false)
                .Where(t => t.name == "Source" && t.text.Contains("回旋镖")).Select(t => t.text).ToArray();
            Assert.That(sources, Is.EquivalentTo(new[] { "回旋镖 ×1.12^20（计入 20 次）（第 2 张，复制第 3 张）", "回旋镖 ×1.15^20（计入 20 次）（第 3 张）" }));
            Click("CloseDialog"); yield return null;
        }

        [UnityTest] public IEnumerator PLAY_V116_R11_LastHandAndReceiptKeepCountsWhenTheWholeFactorIsHalved()
        {
            StartRun("116112");
            foreach (int star in new[] { 1, 2 })
            foreach (bool halved in new[] { false, true })
            {
                BoomerangScene116(21, star, halved);
                Click("Submit"); app.SkipVisual(); yield return W11Settle();
                Assert.That(app.Session.State.lastSubmission.breakdown.repeatedScores, Is.EqualTo(21));
                string before = StateJson();
                string power = star == 1 ? " ×1.12^20" : " ×1.15^20";
                string reduced = star == 1 ? "5.32" : "8.68"; // (1 + step^20) / 2
                const string count = "（重复计分 21 次，按 20 次计）";
                string expected = "回旋镖" + (halved ? "" : power) + count;
                Click("PreviousSubmission"); yield return W11Settle();
                var source = BoomerangRow116("Source", expected);
                string calculation = Label115(source.transform.parent, "Calculation").text;
                Assert.That(calculation.Contains("（减半）"), Is.EqualTo(halved));
                if (halved) Assert.That(calculation, Does.Contain(" × ≈" + reduced + "（减半）"));
                Click("FullScoreDetails"); yield return W11Settle();
                var line = BoomerangRow116("GlobalStep", expected);
                if (halved) Assert.That(line.text, Does.Contain(" × ≈" + reduced + "（减半）"));
                Click("ReceiptEffectsDetails"); yield return W11Settle();
                BoomerangRow116("Event", "回旋镖" + (halved ? " ≈×" + reduced + "（减半）" : power) + count);
                Click("CloseDialog"); yield return null;
                string[] records = app.CommittedPresentationDetails07;
                Assert.That(app.ReplayLastPresentation07(), Is.True);
                app.SkipVisual(); yield return W11Settle();
                Assert.That(app.CommittedPresentationDetails07, Is.EqualTo(records));
                Assert.That(StateJson(), Is.EqualTo(before), "history and replay must be read-only");
            }
        }

        [UnityTest] public IEnumerator PLAY_V116_R11_ZeroRepeatsHaveNoFactorAndNoCardHasNoNote()
        {
            StartRun("116113");
            foreach (int star in new[] { 1, 2, 0 })
            {
                BoomerangScene116(star == 0 ? 20 : 0, star);
                Click("Factor0"); yield return W11Settle();
                foreach (bool full in new[] { false, true })
                {
                    if (full) { Click("FullScoreDetails"); yield return W11Settle(); }
                    string footer = FindActive<TextMeshProUGUI>("Triggered").text;
                    if (star == 0) Assert.That(footer, Does.Not.Contain("回旋镖"));
                    else Assert.That(footer, Does.Contain("回旋镖（计入 0 次）"));
                    Assert.That(V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false)
                        .Where(t => t.name != "Triggered" && t.text.Contains("回旋镖")), Is.Empty);
                }
                Click("CloseDialog"); yield return null;
            }
        }
    }
}
