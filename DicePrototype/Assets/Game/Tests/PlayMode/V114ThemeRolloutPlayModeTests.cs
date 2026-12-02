using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine.TestTools;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly string[] MaterialThemes114 = { "default", "swiss", "sancai", "comic", "deco", "glass" };
        private string geometryTheme114;

        private IEnumerator InGeometryTheme114(string theme, IEnumerator measurement)
        {
            geometryTheme114 = theme;
            PlayerPrefs.SetString(ThemeRegistry.PreferenceKey, theme);
            SelectMaterialTheme114(theme);
            yield return Art073Settle(.2f);
            CheckDrawnBody114(app.table.GetFaceOrientation("$menu0"), theme);
            yield return measurement;
            Assert.That(app.ThemeId11, Is.EqualTo(theme), "Theme at the end of the measured player journey");
        }

        private void CheckDrawnBody114(Transform pose, string theme)
        {
            Assert.That(pose, Is.Not.Null);
            var body = pose.Find("Body").GetComponent<MeshRenderer>();
            Assert.That(body.enabled && body.gameObject.activeInHierarchy, Is.True, pose.name);
            Assert.That(body.sharedMaterial.shader.name, Is.EqualTo("DiceCraft/Art114/Body"));
            var properties = new MaterialPropertyBlock();
            body.GetPropertyBlock(properties);
            if (theme == GameTheme.DefaultId)
                Assert.That(properties.HasColor("_BaseColor"), Is.False, "Bound default colour");
            else
            {
                var profile = ThemeRegistry.Find(theme).Dice;
                Assert.That(properties.GetFloat("_DotPitch114"), Is.EqualTo(profile.dotPitch), theme);
                if (body.sharedMaterial == app.table.printedAppearance114.ceramic)
                {
                    Assert.That(ThemePalette.TryHex(profile.body, out var tint), Is.True);
                    Assert.That(Vector4.Distance(properties.GetColor("_BaseColor"), tint), Is.LessThan(.003f), theme);
                }
            }
        }

        private string DiceWindowFolder114()
        {
            string window = Screen.width + "x" + Screen.height;
            if (geometryTheme114 == null)
                return Path.GetFullPath(Path.Combine(Application.dataPath, ReviewFolder114("../../artifacts/cache/v114/dice"), window));
            string root = Environment.GetEnvironmentVariable("V114_GEOMETRY_EVIDENCE");
            if (string.IsNullOrEmpty(root))
                root = Path.Combine(Application.dataPath, "../../artifacts/cache/v114/theme-rollout/geometry");
            string method = TestContext.CurrentContext.Test.MethodName.Replace("PLAY_V114_THEMEGEOM_", "");
            return Path.Combine(Path.GetFullPath(root), ReviewHead114(), geometryTheme114, window, ThemeRun114, method);
        }

        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_M01_TrayAndCards([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_MENU01_DefaultRealDiceStayInsideTrayClearOfAllFourCards());
        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_D01_LandingAndRotation([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_DICE01_VisibleMeshAboveFeltAndRotatingPreviewKeepsItsCentre());
        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_D01_NewRunAndUpgrade([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_DICE01_RealNewRunAndCommittedUpgradeMeshStayInTheirFrames());
        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_D02_LockedDie([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_DICE02_LockedProjectionClearsTrayAndBadgeColumn());
        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_D02_PaintedUi([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_DICE02_MultipleLockedDiceClearPaintedRingsCardsBadgesAndLips());
        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_D03_ContactShadow([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_DICE03_ShadowTouchesTheProjectedFootprint());
        [UnityTest] public IEnumerator PLAY_V114_THEMEGEOM_D08_StaticGold([ValueSource(nameof(MaterialThemes114))] string theme)
            => InGeometryTheme114(theme, PLAY_V114_DICE08_GoldHighlightStopsForReducedMotionAndCaptures());

        private void SelectMaterialTheme114(string theme)
        {
            app.ApplyTheme11(theme);
            Assert.That(app.ThemeId11, Is.EqualTo(theme));
            Assert.That(ThemeRegistry.Current.Dice, Is.Not.Null);
            TestContext.WriteLine("V114 material theme="+theme+" profile="+JsonUtility.ToJson(ThemeRegistry.Current.Dice));
        }

        [UnityTest] public IEnumerator PLAY_V114_THEMES_D04_FullCoating([ValueSource(nameof(MaterialThemes114))]string theme)
        {
            SelectMaterialTheme114(theme);
            yield return PLAY_V114_DICE04_FaceCoatingCoversTheFaceAndItsHalfBevel();
        }
        [UnityTest] public IEnumerator PLAY_V114_THEMES_D04_LayeredGlass([ValueSource(nameof(MaterialThemes114))]string theme)
        {
            SelectMaterialTheme114(theme);
            yield return PLAY_V114_DICE04_CoatedGlassKeepsItsChosenFaceFinishAndGlassHalfBevel();
        }
        [UnityTest] public IEnumerator PLAY_V114_THEMES_D05_BothEnamelsOnFiveFinishes([ValueSource(nameof(MaterialThemes114))]string theme)
        {
            SelectMaterialTheme114(theme);
            yield return PLAY_V114_DICE05_RedAndBlueEnamelReadableOnEveryFinish();
        }
        [UnityTest] public IEnumerator PLAY_V114_THEMES_D06_WorldAndUiGlass([ValueSource(nameof(MaterialThemes114))]string theme)
        {
            SelectMaterialTheme114(theme);
            yield return PLAY_V114_DICE06_GlassPassesBackgroundColourOnWorldAndPremultipliedUi();
        }
        [UnityTest] public IEnumerator PLAY_V114_THEMES_D07_FreshAndReusedPixels([ValueSource(nameof(MaterialThemes114))]string theme)
        {
            // Warm the exact same face in all five other palettes and return to this one ten times in total.
            var sequence=new List<string> {theme};
            for (int round=0;round<2;round++)
                foreach (var other in MaterialThemes114.Where(id=>id!=theme)) {sequence.Add(other);sequence.Add(theme);}
            yield return FreshFacePixels114(sequence.ToArray(), sequence.Count-1);
        }

        [UnityTest] public IEnumerator PLAY_V114_THEMES_D09_EightVisibleLegendStates([ValueSource(nameof(MaterialThemes114))]string theme)
        {
            SelectMaterialTheme114(theme);
            app.ShowDiceStyleLegend073();
            yield return Art073Settle(.8f);
            var layer=app.UiDiceLayer073;
            Assert.That(layer.Dice.ActiveVisualCount,Is.EqualTo(8));
            string output=Environment.GetEnvironmentVariable("V114_MATERIAL_EVIDENCE");
            if (string.IsNullOrEmpty(output)) output=Path.Combine(Application.dataPath,"../../artifacts/cache/v114/theme-rollout/materials");
            string folder=Path.Combine(Path.GetFullPath(output),ReviewHead114(),theme,Screen.width+"x"+Screen.height,ThemeRun114);
            Directory.CreateDirectory(folder);
            var initialTint=layer.Image.color;
            Texture2D view=null, hidden=null, restored=null;
            var titles=new[]{"普通","光滑","粗糙","黄金","玻璃","多种叠加","临时","锁定"};
            var flags=new[]{0,1,2,4,0,5,0,0};
            var rows=new List<string>();
            try
            {
                yield return new WaitForEndOfFrame();view=ScreenCapture.CaptureScreenshotAsTexture();
                // The layer sets enabled again every LateUpdate. Tint controls the actual composed image.
                layer.Image.color=Color.clear;
                yield return new WaitForEndOfFrame();hidden=ScreenCapture.CaptureScreenshotAsTexture();
                layer.Image.color=initialTint;
                yield return new WaitForEndOfFrame();restored=ScreenCapture.CaptureScreenshotAsTexture();
                foreach(var entry in new[]{("on",view),("hidden",hidden),("restored",restored)})
                {
                    var data=entry.Item2.EncodeToPNG();File.WriteAllBytes(Path.Combine(folder,entry.Item1+".png"),data);
                    rows.Add(entry.Item1+" sha256="+HashBytes114(data));
                }
                var a=view.GetPixels32();var b=hidden.GetPixels32();var c=restored.GetPixels32();
                var block=new MaterialPropertyBlock();
                for(int i=0;i<8;i++)
                {
                    var cell=FindActive<RectTransform>("StyleCell"+i);
                    Assert.That(cell.Find("NameChip/Name").GetComponent<TextMeshProUGUI>().text,Is.EqualTo(titles[i]));
                    var pose=layer.Dice.GetFaceOrientation("$static-preview:style-"+i);
                    var body=pose.Find("Body").GetComponent<MeshRenderer>();
                    Assert.That(body.sharedMaterial.shader.name,Is.EqualTo("DiceCraft/Art114/Body"));
                    Assert.That(body.sharedMaterial.GetFloat("_Glass"),Is.EqualTo(i==4||i==5 ? 1 : 0));
                    body.GetPropertyBlock(block);
                    Assert.That(block.GetFloat("_Temporary114"),Is.EqualTo(i==6 ? 1 : 0));
                    var actual=block.GetFloatArray("_FaceFlags114");
                    CollectionAssert.AreEqual(i==5 ? new[]{5f,1f,0f,0f,1f,0f} : Enumerable.Repeat((float)flags[i],6).ToArray(),actual);
                    var outline=pose.Find("InkContour").GetComponent<MeshRenderer>();
                    outline.GetPropertyBlock(block);
                    Assert.That(block.GetFloat("_PixelWidth"),Is.EqualTo(ThemeRegistry.Current.Dice.width));
                    if (i==6||i==7) Assert.That(cell.Find("Tag").GetComponent<UnityEngine.UI.Image>().sprite.name,
                        Is.EqualTo(i==6?"ui_tag_clock":"ui_tag_lock"));
                    if (i==7) Assert.That(cell.Find("Tray").gameObject.activeInHierarchy,Is.True);
                    var points=DieWorldVertices114(pose).Select(v=>layer.View.WorldToScreenPoint(v)).ToArray();
                    int x0=Mathf.Max(0,Mathf.FloorToInt(points.Min(v=>v.x))),x1=Mathf.Min(view.width,Mathf.CeilToInt(points.Max(v=>v.x)));
                    int y0=Mathf.Max(0,Mathf.FloorToInt(points.Min(v=>v.y))),y1=Mathf.Min(view.height,Mathf.CeilToInt(points.Max(v=>v.y)));
                    int changed=0,steady=0;
                    for (int y=y0;y<y1;y++) for(int x=x0;x<x1;x++)
                    {
                        int n=y*view.width+x;
                        if (ByteGap114(a[n],b[n])>8) {changed++; if (ByteGap114(a[n],c[n])<=4) steady++;}
                    }
                    rows.Add(titles[i]+" rect(bottom-left)="+x0+","+y0+","+x1+","+y1+" drawn="+changed+" restored="+steady);
                    if (i==0 || i==3 || i==5)
                    {
                        for(int f=0;f<6;f++)
                        {
                            var face=pose.Find("Face_F"+(f+1).ToString("00"));
                            if (Vector3.Dot(face.forward,layer.View.transform.position-face.position)<=0) continue;
                            var colors=new List<Color>();
                            for(int u=-3;u<=3;u++) for(int v=-3;v<=3;v++)
                            {
                                // Skip the nine possible wells and their raised rims.
                                float x=u*.1f+.05f,y=v*.1f+.05f;
                                float dx=Mathf.Min(Mathf.Abs(x),Mathf.Abs(Mathf.Abs(x)-.22f));
                                float dy=Mathf.Min(Mathf.Abs(y),Mathf.Abs(Mathf.Abs(y)-.22f));
                                if (dx*dx+dy*dy<.095f*.095f) continue;
                                var screen=layer.View.WorldToScreenPoint(face.TransformPoint(new Vector3(x,y,0)));
                                int px=Mathf.RoundToInt(screen.x),py=Mathf.RoundToInt(screen.y);
                                if(px<x0||px>=x1||py<y0||py>=y1) continue;
                                int n=py*view.width+px;
                                if (ByteGap114(a[n],b[n])>8 && ByteGap114(a[n],c[n])<=4) colors.Add(a[n]);
                            }
                            if(colors.Count==0)continue;
                            float saturation=0,warm=0;
                            foreach(var rgb in colors)
                            {
                                Color.RGBToHSV(rgb,out float hue,out float sat,out _);saturation+=sat;
                                if(hue>=.045f && hue<=.18f && sat>=.15f) warm++;
                            }
                            rows.Add(titles[i]+"/F"+(f+1)+" coating="+actual[f]+" validBodySamples="+colors.Count+
                                " meanSaturation="+(saturation/colors.Count).ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+
                                " warmGoldHueSamples="+warm);
                        }
                    }
                    Assert.That(changed,Is.GreaterThan((x1-x0)*(y1-y0)*.08f),titles[i]+" projects real dice pixels");
                    Assert.That(steady,Is.GreaterThanOrEqualTo(changed*.98f),titles[i]+" same visible die after restoring");
                }
            }
            finally
            {
                layer.Image.color=initialTint;
                rows.Insert(0,"source="+ReviewHead114()+" theme="+theme+" config="+app.Config.configVersion+" Unity="+Application.unityVersion+
                    " runtime="+typeof(GameApp).Module.ModuleVersionId+" tests="+GetType().Module.ModuleVersionId);
                File.WriteAllLines(Path.Combine(folder,"visible-dice.txt"),rows);
                foreach(var item in new[]{view,hidden,restored}) if(item!=null) UnityEngine.Object.Destroy(item);
                TestContext.WriteLine(folder);
            }
        }

        private static int ByteGap114(Color32 a,Color32 b) =>
            Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));

        private static string ReviewTheme114
        {
            get
            {
                string theme=Environment.GetEnvironmentVariable("V114_REVIEW_THEME");
                if (string.IsNullOrEmpty(theme)) return GameTheme.DefaultId;
                Assert.That(ThemeRegistry.Find(theme), Is.Not.Null, "V114_REVIEW_THEME must name an installed theme.");
                return theme;
            }
        }

        private static readonly string ThemeRun114 = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        private static string ReviewHead114()
        {
            string envHead=Environment.GetEnvironmentVariable("V114_REVIEW_SOURCE");
            string local=IdentityHead20X();
            if (string.IsNullOrEmpty(envHead)) return local;
            Assert.That(envHead, Does.Match("^[0-9a-f]{40}$"));
            if (System.Text.RegularExpressions.Regex.IsMatch(local??"", "^[0-9a-f]{40}$"))
                Assert.That(envHead, Is.EqualTo(local), "The checkout changed during capture.");
            return envHead;
        }

        private static string ReviewFolder114(string path)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("V114_REVIEW_THEME"))) return path;
            string root=Environment.GetEnvironmentVariable("V114_THEME_EVIDENCE");
            if (string.IsNullOrEmpty(root)) root=Path.Combine(Application.dataPath,"../../artifacts/cache/v114/theme-rollout/captures");
            string source=ReviewHead114();
            Assert.That(source, Does.Match("^[0-9a-f]{40}$"), "Provide the exact checkout HEAD when using a linked worktree.");
            return Path.Combine(Path.GetFullPath(root), source, ReviewTheme114, ThemeRun114, Path.GetFileName(path));
        }
    }
}
