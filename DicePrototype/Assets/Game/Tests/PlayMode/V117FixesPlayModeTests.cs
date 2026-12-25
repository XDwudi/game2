using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 S2 (docs/specs/v117/briefs/S2_FIXES.md): the fixes F1-F9 on the real screens. Pictures go to
    /// artifacts/cache/v117/s2; the ones handed over are copied to evidence/v117/ui/s2.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static string FixOutput117
        {
            get
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v117", "s2", Screen.width + "x" + Screen.height));
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private IEnumerator FixShot117(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(FixOutput117, name + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        // ================================================================== F1: the outcome wheel
        /// <summary>Submits a hand with one 错乱乘积 of the given star whose real draw is this position, and holds the
        /// presentation where its wheel has come to rest.</summary>
        private Art07PrefabView StoppedWheel117(int star, int position)
        {
            var scene = InformationScene07(Art07FixtureKind.SharedHalf);
            scene.controllers.RemoveAt(0);
            scene.controllers[0].star = star;
            scene.randomOverrides.Clear();
            scene.effectRngState = Enumerable.Range(1, 5000).Select(i => (uint)i).First(state => new GameRng(state).NextIndex(9) == position);
            ApplyInformationScene07(scene);
            var result = app.Send(new SessionCommand { kind = CommandKind.Submit });
            Assert.That(result.accepted, Is.True, result.error);
            Assert.That(result.receipt.submission.snapshot.resolvedRandomChoices.Single().position, Is.EqualTo(position));
            app.enabled = false;
            W11HoldAt(PresentationPhase.ControllerAndEnchant, .6f);
            var wheel = LiveFx07("fx_random_reveal").Single();
            wheel.GetComponentInChildren<WheelDisc117>().Follow();
            Canvas.ForceUpdateCanvases();
            return wheel;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F1_WheelStopsOnTheMultiplierItPrints()
        {
            StartRun("117001");
            string[][] printed = { new[] { "0.5", "1", "1", "1.5", "2", "2", "3", "3", "4" }, new[] { "1", "1", "1", "1.5", "2", "2", "3", "3", "4" } };
            foreach (int star in new[] { 1, 2 })
            {
                int[] units = app.Config.Controller("C53").ParametersFor(star).factorUnits2;
                CollectionAssert.AreEqual(printed[star - 1], units.Select(u => PlayerNumberFormat.Ratio(u, 2)), "The config's table, star " + star);
                for (int position = 0; position < 9; position++)
                {
                    try
                    {
                        var wheel = StoppedWheel117(star, position);
                        string at = "star " + star + ", position " + position;
                        var labels = wheel.uprightWheelLabels.Select(l => l.GetComponent<TextMeshProUGUI>()).ToArray();
                        CollectionAssert.AreEqual(printed[star - 1], labels.Select(l => l.text), at);
                        // The wedge that stopped under the pointer is the highest one on the screen, and it prints what the hand scored.
                        var top = labels.OrderByDescending(l => l.transform.position.y).First();
                        Assert.That(top, Is.SameAs(labels[position]), at);
                        Assert.That(wheel.GetComponentInChildren<WheelDisc117>().Lit, Is.EqualTo(position), at);
                        Assert.That("×" + top.text, Is.EqualTo(wheel.value.text), at);
                        var factor = app.Session.State.lastSubmission.breakdown.multiplierFactors.Single(f => f.abilityId == "C53");
                        Assert.That(long.Parse(factor.numerator) * 2, Is.EqualTo(units[position] * long.Parse(factor.denominator)), at + ": the factor the hand scored");
                    }
                    finally { app.enabled = true; }
                    app.SkipVisual();
                    yield return null;
                }
            }
        }

        /// <summary>S2-2: in each style every number of the wheel reads on the wedge drawn under it (4.5:1, measured on the
        /// picture with the numbers hidden), and the numbers keep apart.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PLAY_V117_S2_F1_WheelReadsInSixStyles()
        {
            var report = new List<string>();
            var failures = new List<string>();
            StartRun("117002");
            yield return WithShopStyles117(Run);
            File.WriteAllLines(Path.Combine(FixOutput117, "wheel-contrast.txt"), new[] { "PROBLEMS " + failures.Count }.Concat(failures).Concat(new[] { "" }).Concat(report));
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
            IEnumerator Run()
            {
                foreach (string theme in ScreenThemes24)
                {
                    app.ApplyTheme11(theme);
                    yield return W11Settle();
                    try
                    {
                        var wheel = StoppedWheel117(1, 3);
                        yield return FixShot117("f1-wheel-" + theme);
                        var labels = wheel.uprightWheelLabels.Select(l => l.GetComponent<TextMeshProUGUI>()).Concat(new[] { (TextMeshProUGUI)wheel.value }).ToArray();
                        var boxes = labels.Select(l => { l.ForceMeshUpdate(); return HeaderInk117(l.rectTransform); }).ToArray();
                        for (int a = 0; a < boxes.Length; a++) for (int b = a + 1; b < boxes.Length; b++)
                                if (Art073Overlap(boxes[a], boxes[b])) failures.Add(theme + ": " + labels[a].name + " touches " + labels[b].name);
                        foreach (var label in labels) label.enabled = false;
                        yield return new WaitForEndOfFrame();
                        var shot = ScreenCapture.CaptureScreenshotAsTexture();
                        foreach (var label in labels) label.enabled = true;
                        for (int i = 0; i < labels.Length; i++)
                        {
                            var under = new List<Color>();
                            for (int y = Mathf.CeilToInt(boxes[i].yMin); y < boxes[i].yMax; y++) for (int x = Mathf.CeilToInt(boxes[i].xMin); x < boxes[i].xMax; x++) under.Add(shot.GetPixel(x, y));
                            under.Sort((a, b) => GameApp.Luminance11(a).CompareTo(GameApp.Luminance11(b)));
                            Color fill = under[under.Count / 2];
                            float ratio = GameApp.Contrast11(labels[i].color, fill), height = boxes[i].height;
                            string line = theme + " " + labels[i].name + " " + labels[i].text + " #" + ColorUtility.ToHtmlStringRGB(labels[i].color) + " on #" + ColorUtility.ToHtmlStringRGB(fill) + " "
                                + ratio.ToString("0.00", CultureInfo.InvariantCulture) + ":1, " + height.ToString("0.0", CultureInfo.InvariantCulture) + " px high";
                            report.Add(line);
                            if (ratio < GameApp.MinContrast11) failures.Add(line);
                        }
                        UnityEngine.Object.Destroy(shot);
                    }
                    finally { app.enabled = true; }
                    app.SkipVisual();
                    yield return null;
                }
            }
        }
    }
}