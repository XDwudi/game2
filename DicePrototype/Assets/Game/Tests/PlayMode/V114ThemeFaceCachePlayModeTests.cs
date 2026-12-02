using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        // Same die, displayed in the scene's existing preview. The comparison table starts with
        // empty caches under the active palette and uses the identical material bindings and camera.
        [UnityTest]
        public IEnumerator PLAY_V114_A7_SameFaceMatchesFreshThemePixelsAfterTenSwitches() =>
            FreshFacePixels114(MaterialThemes114);

        private IEnumerator FreshFacePixels114(string[] themes, int transitions=10)
        {
            var die = DiceFactory.CreateStandard(app.Config, 114007);
            var face = die.faces[0];
            face.permanentPip = 5;
            face.baseColor = "red";
            face.isGold = true;
            face.texture = "rough";
            string before = app.ThemeId11;
            string evidence = Environment.GetEnvironmentVariable("DICE_A7_EVIDENCE");
            if (!string.IsNullOrEmpty(evidence)) Directory.CreateDirectory(evidence);
            var failures = new List<string>();
            var center = new Vector2(960, 540);
            try
            {
                for (int step = 0; step <= transitions; step++)
                {
                    string theme = themes[step % themes.Length];
                    app.ApplyTheme11(theme, false);
                    var warm = app.table;
                    warm.ShowPreview(die, center, Quaternion.identity, 1);
                    var faceOnTable = warm.GetFaceOrientation("$die-preview").Find("Face_F01");
                    var control = new GameObject("FreshThemeFaceControl").AddComponent<DiceTable>();
                    try
                    {
                        control.viewCamera = warm.viewCamera;
                        control.designRoot = warm.designRoot;
                        control.bodyMesh = warm.bodyMesh;
                        control.bodyMaterial = warm.bodyMaterial;
                        control.glassMaterial = warm.glassMaterial;
                        control.faceMaterial = warm.faceMaterial;
                        control.outlineMaterial = warm.outlineMaterial;
                        control.styleMaterial = warm.styleMaterial;
                        control.castShadows = warm.castShadows;
                        control.ShowPreview(die, center, Quaternion.identity, 1);
                        var reference = control.GetFaceOrientation("$die-preview").Find("Face_F01");
                        string stem = step.ToString("D2") + "-" + theme;
                        var actual = PhotographA7(faceOnTable, evidence, stem + "-actual");
                        var cold = PhotographA7(reference, evidence, stem + "-reference");
                        int marked = cold.Count(c => DistanceA7(c, cold[0]) > 12);
                        Assert.That(marked, Is.GreaterThan(100), "The camera must see the rendered face.");
                        int changed = Enumerable.Range(0, cold.Length).Count(i => DistanceA7(actual[i], cold[i]) > 3);
                        int middle = 64 * 128 + 64;
                        string row = $"{stem} marked={marked} different={changed} middle={actual[middle]} reference={cold[middle]}";
                        Debug.Log("A7 " + row);
                        if (changed > 0) failures.Add(row);
                    }
                    finally
                    {
                        control.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(control.gameObject);
                    }
                    yield return null;
                }
            }
            finally { app.ApplyTheme11(before); }
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }

        private static int DistanceA7(Color32 a, Color32 b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

        private static Color32[] PhotographA7(Transform face, string evidence, string name)
        {
            const int size = 128;
            var cameraObject = new GameObject("ReadFacePixelsA7");
            var camera = cameraObject.AddComponent<Camera>();
            var target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var readback = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            int oldLayer = face.gameObject.layer;
            var oldTarget = RenderTexture.active;
            try
            {
                Assert.That(face.GetComponent<MeshRenderer>().enabled, Is.True, face.name);
                face.gameObject.layer = 31;
                camera.enabled = false;
                camera.cullingMask = 1 << 31;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.orthographic = true;
                camera.orthographicSize = .51f;
                camera.aspect = 1;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 4;
                camera.transform.SetPositionAndRotation(face.position + face.forward * 2, Quaternion.LookRotation(-face.forward, face.up));
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                readback.Apply(false, false);
                if (!string.IsNullOrEmpty(evidence)) File.WriteAllBytes(Path.Combine(evidence, name + ".png"), readback.EncodeToPNG());
                return readback.GetPixels32();
            }
            finally
            {
                RenderTexture.active = oldTarget;
                face.gameObject.layer = oldLayer;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.Destroy(readback);
                UnityEngine.Object.Destroy(cameraObject);
            }
        }
    }
}
