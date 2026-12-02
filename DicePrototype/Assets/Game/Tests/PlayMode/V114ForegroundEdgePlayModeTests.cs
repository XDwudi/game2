using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class ForegroundStrip114
        {
            // Original GameView coordinates, lower-left. Pixels in each array are packed 0xRRGGBB, bottom row first.
            public int lane, x, y, width, height = 3, restoredDifferences, targetChangedPixels;
            public int[] on, off, restored;
            public int lightening15To85 = -1, darkening15To85 = -1;
            public int outer10To90 = -1, inner10To90 = -1;
            public int outerObserved10To90 = -1, innerObserved10To90 = -1;
            public float outerContrast, innerContrast, outerOwnedContrast, innerOwnedContrast;
        }

        [Serializable] private sealed class ForegroundTarget114
        {
            public string path, sprite;
            public bool solidFrame;
            public Rect rect;
            public int depth;
            public List<ForegroundStrip114> strips = new List<ForegroundStrip114>();
        }

        [Serializable] private sealed class ForegroundPage114
        {
            public string page, source, unity, config, runtimeMvid, testsMvid, screenshotSha256;
            public int width, height;
            public List<ForegroundTarget114> targets = new List<ForegroundTarget114>();
            public List<string> issues = new List<string>();
        }

        private static int[] ForegroundPixels114(Texture2D image, ForegroundStrip114 strip)
        {
            var block = image.GetPixels(strip.x, strip.y, strip.width, strip.height);
            var result = new int[block.Length];
            for (int i = 0; i < block.Length; i++)
            {
                Color32 c = block[i];
                result[i] = (c.r << 16) | (c.g << 8) | c.b;
            }
            return result;
        }

        private static float ForegroundLuma114(int rgb) =>
            Luma114(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));

        private static void InspectForeground114(ForegroundPage114 page, ForegroundTarget114 target,
            ForegroundStrip114 strip)
        {
            string name = target.path + " line " + strip.lane;
            int width = strip.width;
            var on = strip.on.Skip(width).Take(width).Select(ForegroundLuma114).ToArray();
            var off = strip.off.Skip(width).Take(width).Select(ForegroundLuma114).ToArray();
            strip.targetChangedPixels = strip.on.Where((rgb, i) => rgb != strip.off[i]).Count();
            strip.restoredDifferences = strip.on.Where((rgb, i) => rgb != strip.restored[i]).Count();
            if (strip.restoredDifferences != 0) page.issues.Add(name + " changed on restore");
            // The exact target is the only hidden renderer. Keep both original contrast/ownership thresholds.
            strip.lightening15To85 = InkBand114(on, off, out _, out _);
            strip.darkening15To85 = InkBand114(on.Reverse().ToArray(), off.Reverse().ToArray(), out _, out _);
            if (!target.solidFrame) return;  // Layer-specific card/section observations retain all outcomes.

            int left = Mathf.CeilToInt(target.rect.xMin - .5f) - strip.x;
            int right = Mathf.CeilToInt(target.rect.xMax - .5f) - 1 - strip.x;
            const int paper = 0xf4e8cb;
            for (int row = 0; row < strip.height; row++)
            {
                int start = width * row;
                for (int i = 0; i < width; i++)
                {
                    bool core = i >= left && i <= right;
                    bool changes = strip.on[start + i] != strip.off[start + i];
                    if (core && (strip.on[start + i] != paper || !changes))
                        page.issues.Add(name + " expected paper or hidden background absent at x=" + (strip.x + i));
                    if ((i < left - 1 || i > right + 1) && changes)
                        page.issues.Add(name + " unrelated pixel changed at x=" + (strip.x + i));
                }
                // Fixed references four pixels outside the projected solid ink. Retain every physical intermediate sample.
                int ReadFlank(int a, int b)
                {
                    int step = Math.Sign(b - a);
                    float baseL = ForegroundLuma114(strip.on[start + a]);
                    float delta = ForegroundLuma114(strip.on[start + b]) - baseL;
                    float hiddenDelta = ForegroundLuma114(strip.off[start + b]) - ForegroundLuma114(strip.off[start + a]);
                    int n = 0;
                    for (int i = a + step; i != b && delta != 0f; i += step)
                    {
                        float t = (ForegroundLuma114(strip.on[start + i]) - baseL) / delta;
                        if (t > .1f && t < .9f) n++;
                    }
                    float owned = Mathf.Sign(delta) * (delta - hiddenDelta);
                    if (row == 1)
                    {
                        int observed = Mathf.Abs(delta) > 0 ? n : -1;
                        if (a < left) { strip.outerObserved10To90 = observed; strip.outerContrast = Mathf.Abs(delta); strip.outerOwnedContrast = owned; }
                        else { strip.innerObserved10To90 = observed; strip.innerContrast = Mathf.Abs(delta); strip.innerOwnedContrast = owned; }
                    }
                    if (Mathf.Abs(delta) < 45 || owned < 10)
                    {
                        page.issues.Add(name + " insufficient visible or target-owned contrast at x=" + (strip.x + a));
                        return -1;
                    }
                    if (n > 2) page.issues.Add(name + " physical transition " + n + " px at x=" + (strip.x + a));
                    return n;
                }
                int outer = ReadFlank(left - 4, left);
                int inner = ReadFlank(right, right + 4);
                if (row == 1) { strip.outer10To90 = outer; strip.inner10To90 = inner; }
            }
            if (strip.lightening15To85 < 0 || strip.darkening15To85 < 0 ||
                strip.lightening15To85 > 2 || strip.darkening15To85 > 2)
                page.issues.Add(name + " original two-side widths " + strip.lightening15To85 + "/" + strip.darkening15To85);
        }

        private IEnumerator ForegroundPageCapture114(string dir, string page, List<string> failures, params string[] paths)
        {
            yield return W11Settle();
            var report = new ForegroundPage114
            {
                page = page, source = IdentityHead20X(), unity = Application.unityVersion, config = app.Config.configVersion,
                runtimeMvid = typeof(GameApp).Module.ModuleVersionId.ToString(), testsMvid = GetType().Module.ModuleVersionId.ToString(),
                width = Screen.width, height = Screen.height
            };
            yield return new WaitForEndOfFrame();
            var original = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                var bytes = original.EncodeToPNG();
                report.screenshotSha256 = ExtraHash07(bytes);
                File.WriteAllBytes(Path.Combine(dir, page + ".png"), bytes);
                foreach (string path in paths)
                {
                    // Both Box:Dialog and Rect:Dialog can remain in this parent pool.
                    // Match the complete scene path and the actual active, painted Image before hiding anything.
                    string fullPath = ScenePath114(app.canvas.transform) + "/" + path;
                    var matches = app.canvas.GetComponentsInChildren<Image>(true)
                        .Where(candidate => ScenePath114(candidate.transform) == fullPath).ToArray();
                    var active = matches.Where(Painted114).ToArray();
                    if (active.Length != 1)
                    {
                        report.issues.Add(fullPath + " expected one active painted renderer; found " + active.Length +
                            " among " + matches.Length + " matching pooled images");
                        continue;
                    }
                    var image = active[0];
                    var node = image.transform;
                    Rect r = V06ScreenRect(image.rectTransform);
                    var sprite = image.overrideSprite ?? image.sprite;
                    bool frame = path.EndsWith("/Frame/Left", StringComparison.Ordinal);
                    var target = new ForegroundTarget114 { path = ScenePath114(node), rect = r, sprite = sprite == null ? "" : sprite.name,
                        depth = image.depth, solidFrame = frame };
                    report.targets.Add(target);
                    int x = Mathf.Max(0, Mathf.FloorToInt(r.xMin) - 8);
                    float border = sprite == null ? r.width : sprite.border.x / (image.pixelsPerUnit * image.pixelsPerUnitMultiplier)
                        * Mathf.Abs(image.transform.lossyScale.x);
                    int end = Mathf.Min(Screen.width, Mathf.CeilToInt(r.xMin + border) + 9);
                    for (int lane = 1; lane <= 3; lane++)
                    {
                        int centerY = frame ? Screen.height - 1 - Mathf.RoundToInt(Screen.height * lane * (150f / 720f))
                            : Mathf.RoundToInt(Mathf.Lerp(r.yMin, r.yMax, lane / 4f));
                        var strip = new ForegroundStrip114 { lane = lane, x = x, y = centerY - 1, width = end - x };
                        if (centerY - 1 < 0 || centerY + 1 >= Screen.height || !Visible114(image).Contains(new Vector2(r.center.x, centerY)))
                        { report.issues.Add(path + " line " + lane + " outside visible target"); continue; }
                        strip.on = ForegroundPixels114(original, strip);
                        target.strips.Add(strip);
                    }
                    var renderer = image.canvasRenderer;
                    var tint = renderer.GetColor();
                    Texture2D hidden = null, restored = null;
                    try
                    {
                        renderer.SetAlpha(0);
                        yield return new WaitForEndOfFrame();
                        Assert.That(renderer.GetAlpha(), Is.LessThanOrEqualTo(.001f), path + " must stay hidden");
                        hidden = ScreenCapture.CaptureScreenshotAsTexture();
                        foreach (var strip in target.strips) strip.off = ForegroundPixels114(hidden, strip);
                        renderer.SetColor(tint);
                        yield return new WaitForEndOfFrame();
                        restored = ScreenCapture.CaptureScreenshotAsTexture();
                        foreach (var strip in target.strips)
                        {
                            strip.restored = ForegroundPixels114(restored, strip);
                            InspectForeground114(report, target, strip);
                        }
                    }
                    finally
                    {
                        renderer.SetColor(tint);
                        if (hidden != null) UnityEngine.Object.Destroy(hidden);
                        if (restored != null) UnityEngine.Object.Destroy(restored);
                    }
                }
            }
            finally { UnityEngine.Object.Destroy(original); }
            File.WriteAllText(Path.Combine(dir, page + ".json"), JsonUtility.ToJson(report, true));
            failures.AddRange(report.issues.Select(issue => page + ": " + issue));
        }

        [UnityTest] public IEnumerator PLAY_V114_S07_ForegroundOutlineAndSectionControls()
        {
            string size = Screen.width + "x" + Screen.height;
            string expected = Environment.GetEnvironmentVariable("V114_RES_SIZE");
            if (!string.IsNullOrEmpty(expected)) Assert.That(size, Is.EqualTo(expected));
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v114",
                "resolution", "foreground-s07", size, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
            Directory.CreateDirectory(dir);
            Debug.Log("V114_S07_FOREGROUND " + dir);
            var failures = new List<string>();
            bool clean = GameApp.CleanCapture11;
            GameApp.CleanCapture11 = true;
            try
            {
                app.ApplyTheme11(GameTheme.DefaultId);
                StartRun("11410");
                FinalOptions07("Instant", true);
                W11Apply(W11Scene(W11Cards3, new[] {4,4,4,4,2}, "bbbbr", 3, true));
                Click("ViewDice");
                yield return ForegroundPageCapture114(dir, "07-dice", failures, "ModalLayer/Dialog/Frame/Left");
                Click("CloseDialog");
                yield return LoadBoundaryFixture(BeforeBossLoot15("L1"));
                ResumeBoundaryFixture(); FinalOptions07("Instant", true);
                if (app.SettlementRevealPlaying07) Click("SkipSettlementReveal07");
                yield return W11Settle();
                Click("SettlementContinue"); yield return WaitForIdle();
                const string loot = "Screen/LootChoices15";
                const string gift = loot + "/Offer_OFFER_00043";
                yield return ForegroundPageCapture114(dir, "09-loot", failures, loot, gift + "/Face", gift + "/RarityFrame13");
                yield return W14Load(W14ShopFixture(false));
                const string offer = "Screen/Offer_OFFER_00001";
                yield return ForegroundPageCapture114(dir, "10-shop", failures, "Screen/ControllerShelf", offer + "/Face", offer + "/RarityFrame13");
                Click("Pause"); Click("Settings");
                yield return ForegroundPageCapture114(dir, "13-settings", failures, "ModalLayer/Dialog/Frame/Left");
            }
            finally { GameApp.CleanCapture11 = clean; }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
    }
}
