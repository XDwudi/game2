using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class ActionFrame114
        {
            public string group, name, sha256;
            public int width, height;
        }
        [Serializable] private sealed class ActionTour114
        {
            public string phase, source, theme, unity, runtime, tests, config;
            public List<ActionFrame114> frames = new List<ActionFrame114>();
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CAPTURE02_FixedCameraActionsAndCardGesture()
        {
            bool clean=GameApp.CleanCapture11;GameApp.CleanCapture11=true;
            try {yield return CaptureInteraction114();}
            finally {GameApp.CleanCapture11=clean;}
        }

        private IEnumerator CaptureInteraction114()
        {
            string phase = typeof(PageButton15).GetProperty("PointerReadyAt") == null ? "before" : "sample";
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", ReviewFolder114("artifacts/cache/v114/interaction"), phase,
                Screen.width + "x" + Screen.height, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")));
            Directory.CreateDirectory(root);
            var manifest = new ActionTour114 { phase = phase, source = ReviewHead114(), theme = app.ThemeId11, unity = Application.unityVersion,
                runtime = typeof(GameApp).Module.ModuleVersionId.ToString(), tests = GetType().Module.ModuleVersionId.ToString(),
                config = app.Config.configVersion };
            IEnumerator Frame(string group, string name)
            {
                yield return new WaitForEndOfFrame();
                AssertPlayerFrame114();
                var image = ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    byte[] bytes = image.EncodeToPNG();
                    var folder = Directory.CreateDirectory(Path.Combine(root, group));
                    File.WriteAllBytes(Path.Combine(folder.FullName, name + ".png"), bytes);
                    using (var hash = SHA256.Create())
                        manifest.frames.Add(new ActionFrame114 { group = group, name = name, width = image.width, height = image.height,
                            sha256 = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant() });
                }
                finally { UnityEngine.Object.Destroy(image); }
            }
            StartRun("114603");
            W11Apply(W11Scene(new[] { "C154" }, new[] { 1, 2, 3, 4, 5 }, "bbbbb", 0, false));
            yield return W11Settle();
            yield return Frame("actions", "01-ready");
            Click("Roll");
            yield return Frame("actions", "02-rolling");
            yield return WaitForIdle();
            yield return Frame("actions", "03-rolled");
            string id = app.Session.State.dice[0].dieId;
            ClickDie(id);
            yield return Frame("actions", "04-pending");
            Click("Confirm");
            yield return WaitForIdle();
            yield return Frame("actions", "05-locked");
            ClickDie(id);
            yield return Frame("actions", "06-unlock");

            var state = OrdinaryShop114();
            Equip09(state, "C56", "C41", "C09", "C54");
            yield return LoadOrdinaryShop114(state);
            string first = app.Session.State.controllers[0].instanceId;
            var source = FindActive<RectTransform>("Controller_" + first);
            var last = FindActive<RectTransform>("Controller_" + app.Session.State.controllers.Last().instanceId);
            var grabbed = new Vector3(source.rect.width * .29f, -source.rect.height * .61f);
            Vector2 start = RectTransformUtility.WorldToScreenPoint(null, source.TransformPoint(grabbed));
            Vector2 end = RectTransformUtility.WorldToScreenPoint(null, last.TransformPoint(new Vector3(last.rect.xMax - 7, last.rect.center.y)));
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pressPosition = start };
            for (int i = 1; i <= 30; i++)
            {
                float t = i / 30f;
                pointer.position = Vector2.Lerp(start, end, t) + Vector2.up * Mathf.Sin(t * 2 * Mathf.PI) * 18 * app.canvas.scaleFactor;
                if (i == 1) ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.beginDragHandler);
                ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.dragHandler);
                yield return null;
                if (i == 1 || i == 16) yield return Frame("drag", i == 1 ? "01-picked" : "02-moving");
            }
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.endDragHandler);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(app.Session.State.controllers.Last().instanceId, Is.EqualTo(first));
            yield return Frame("drag", "03-landed");
            Assert.That(manifest.frames.Count, Is.EqualTo(9));
            File.WriteAllText(Path.Combine(root, "manifest.json"), JsonUtility.ToJson(manifest, true));
        }
    }
}
