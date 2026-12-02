using System;
using System.Collections;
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
        private static int EnamelCount114(Mesh mesh)
        {
            var v=mesh.vertices; var n=mesh.normals; var c=mesh.colors32; var t=mesh.triangles;
            bool Ink(int i) => c[i].r==c[i].g && c[i].g==c[i].b && c[i].r>0 && c[i].r<255;
            var triangles=Enumerable.Range(0,t.Length/3).Select(i=>new[]{t[i*3],t[i*3+1],t[i*3+2]}).ToArray();
            // Each bowl bottom has exactly one vertex shared by all 24 triangles in its circular fan.
            var centers=Enumerable.Range(0,v.Length).Where(i=>Ink(i) && triangles.Count(a=>a.Contains(i))==24).ToArray();
            Assert.That(centers,Is.Not.Empty);
            foreach(int center in centers)
            {
                var fan=triangles.Where(a=>a.Contains(center)).ToArray();
                float span=0;
                foreach(var tri in fan)
                {
                    int k=Array.IndexOf(tri,center);
                    var a=v[tri[(k+1)%3]]-v[center];var b=v[tri[(k+2)%3]]-v[center];
                    Assert.That(a.magnitude,Is.EqualTo(.056f).Within(.00001f));
                    Assert.That(Mathf.Abs(a.z),Is.LessThan(.00001f));
                    float angle=Vector2.SignedAngle(a,b); Assert.That(angle,Is.GreaterThan(0)); span+=angle;
                }
                Assert.That(span,Is.EqualTo(360).Within(.01f));
                var wall=Enumerable.Range(0,v.Length).Where(i=>Ink(i) &&
                    Mathf.Abs(((Vector2)(v[i]-v[center])).magnitude-.075f)<.0001f &&
                    v[i].z>v[center].z).ToArray();
                Assert.That(wall,Has.Length.EqualTo(24));
                foreach(int i in wall)
                {
                    Assert.That(Vector3.Angle(Vector3.forward,n[i]),Is.EqualTo(35).Within(.1f));
                    Assert.That(Vector2.Dot(v[i]-v[center],n[i]),Is.LessThan(0),"Wall normal slopes inward.");
                }
            }
            return centers.Length;
        }

        // A face-on photograph of the actual die separates material changes from layout, text and the felt.
        private sealed class FaceProbe114 : IDisposable
        {
            readonly Camera camera;
            readonly RenderTexture target, oldTarget;
            readonly Texture2D readback;
            readonly GameObject node;
            readonly Transform pose;
            readonly Transform[] transforms;
            readonly int[] oldLayers;
            public FaceProbe114(Transform die)
            {
                pose=die; transforms=die.parent.parent.GetComponentsInChildren<Transform>(true);
                oldLayers=transforms.Select(x=>x.gameObject.layer).ToArray();
                foreach(var x in transforms)x.gameObject.layer=31;
                node=new GameObject("FaceProbe114");camera=node.AddComponent<Camera>();camera.enabled=false;
                camera.orthographic=true;camera.aspect=1;camera.orthographicSize=.6f;
                camera.nearClipPlane=.1f;camera.farClipPlane=10;camera.cullingMask=1<<31;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.transform.SetPositionAndRotation(pose.position+pose.up*3,Quaternion.LookRotation(-pose.up,pose.forward));
                target=new RenderTexture(160,160,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                target.Create();readback=new Texture2D(160,160,TextureFormat.RGBA32,false,true);oldTarget=RenderTexture.active;
            }
            public Color32[] Capture(Color background)
            {
                camera.backgroundColor=background;
                RenderPipeline.SubmitRenderRequest(camera,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,160,160),0,0);
                readback.Apply(false,false);return readback.GetPixels32();
            }
            public Color Sample(Color32[] pixels,float x,float z)
            {
                return SampleLocal(pixels,new Vector3(x,.5f,z));
            }
            public void LookAtBevel()
            {
                var direction=pose.TransformDirection(new Vector3(1,1,0).normalized);
                camera.transform.SetPositionAndRotation(pose.position+direction*3,Quaternion.LookRotation(-direction,pose.forward));
            }
            public Color SampleLocal(Color32[] pixels,Vector3 local)
            {
                var point=camera.WorldToViewportPoint(pose.TransformPoint(local));
                int px=Mathf.Clamp(Mathf.FloorToInt(point.x*160),0,159),py=Mathf.Clamp(Mathf.FloorToInt(point.y*160),0,159);
                return pixels[py*160+px];
            }
            public void Dispose()
            {
                for(int i=0;i<transforms.Length;i++)if(transforms[i]!=null)transforms[i].gameObject.layer=oldLayers[i];
                RenderTexture.active=oldTarget;target.Release();
                UnityEngine.Object.Destroy(readback);UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(node);
            }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE04_FaceCoatingCoversTheFaceAndItsHalfBevel()
        {
            var die=DiceFactory.CreateStandard(app.Config,114004);
            var center=new Vector2(960,540);
            app.table.ShowPreview(die,center,Quaternion.identity,1);
            var pose=app.table.GetFaceOrientation("$die-preview");
            using(var gpu=new FaceProbe114(pose))
            {
                var plain=gpu.Capture(UiKit.Felt);
                die.faces[0].isGold=true;app.table.ShowPreview(die,center,Quaternion.identity,1);
                var gold=gpu.Capture(UiKit.Felt);
                int body=0,coated=0,bevel=0,bevelCoated=0;
                for(int y=-18;y<=18;y++)for(int x=-18;x<=18;x++)
                {
                    float u=x*.025f,w=y*.025f;
                    if(Mathf.Abs(u)>.35f && Mathf.Abs(w)>.35f)continue;
                    var after=gpu.Sample(gold,u,w);var before=gpu.Sample(plain,u,w);
                    bool isGold=after.r>after.g*1.03f && after.g>after.b*1.32f && after.b<before.b*.88f;
                    if(Mathf.Max(Mathf.Abs(u),Mathf.Abs(w))<=.35f){body++;if(isGold)coated++;}
                    else {bevel++;if(isGold)bevelCoated++;}
                }
                Assert.That((float)coated/body,Is.GreaterThanOrEqualTo(.8f),"Interior gold pixels.");
                Assert.That((float)bevelCoated/bevel,Is.GreaterThanOrEqualTo(.8f),"Coating continues into the bevel.");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE04_CoatedGlassKeepsItsChosenFaceFinishAndGlassHalfBevel()
        {
            var die=DiceFactory.CreateStandard(app.Config,114094);
            var face=die.faces[0];
            die.isGlass=true;face.isGold=true;
            var center=new Vector2(960,540);
            app.table.ShowPreview(die,center,Quaternion.identity,1);
            using(var gpu=new FaceProbe114(app.table.GetFaceOrientation("$die-preview")))
            {
                var plain=gpu.Capture(UiKit.Felt);
                face.texture="smooth";app.table.ShowPreview(die,center,Quaternion.identity,1);
                var smooth=gpu.Capture(UiKit.Felt);
                face.texture="rough";app.table.ShowPreview(die,center,Quaternion.identity,1);
                var rough=gpu.Capture(UiKit.Felt);
                // Top face UV=(x,-z). The known window is clear of the pip and gold border.
                float glossy=0,matt=0;int samples=0;
                for(int i=-3;i<=3;i++)for(int j=-2;j<=2;j++)
                {
                    float x=-.19f+.013f*i,z=-.265f+.008f*j;
                    glossy+=Light114(gpu.Sample(smooth,x,z))-Light114(gpu.Sample(plain,x,z));
                    matt+=Light114(gpu.Sample(plain,x,z))-Light114(gpu.Sample(rough,x,z));
                    samples++;
                }
                TestContext.WriteLine("gold glaze/window mean delta="+glossy/samples+" rough/window="+matt/samples);
                Assert.That(glossy/samples,Is.GreaterThan(.035f),"Glaze must change the gold reflection");
                Assert.That(matt/samples,Is.GreaterThan(.02f),"Rough gold must break the window reflection");
                // The 0.14-radius bevel connects the plated +Y face and its unplated +X neighbour.
                face.texture="smooth";app.table.ShowPreview(die,center,Quaternion.identity,1);
                gpu.LookAtBevel();var black=gpu.Capture(Color.black);var white=gpu.Capture(Color.white);
                float Transmission(float angle)
                {
                    float a=angle*Mathf.Deg2Rad;
                    var local=new Vector3(.36f+.14f*Mathf.Sin(a),.36f+.14f*Mathf.Cos(a),0);
                    return Light114(gpu.SampleLocal(white,local)-gpu.SampleLocal(black,local));
                }
                Assert.That(Transmission(20),Is.LessThan(.05f),"Opaque metal to its half of the bevel");
                Assert.That(Transmission(70),Is.GreaterThan(.20f),"See the background through the glass half");
            }
            yield return null;
        }

        private static float Light114(Color c)=>.2126f*c.r+.7152f*c.g+.0722f*c.b;
        private static float Contrast114(Color a,Color b)
        {
            float l=Light114(a),r=Light114(b);
            return (Mathf.Max(l,r)+.05f)/(Mathf.Min(l,r)+.05f);
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE05_RedAndBlueEnamelReadableOnEveryFinish()
        {
            var die=DiceFactory.CreateStandard(app.Config,114005);
            var center=new Vector2(960,540);
            app.table.ShowPreview(die,center,Quaternion.identity,1);
            var pose=app.table.GetFaceOrientation("$die-preview");
            using(var gpu=new FaceProbe114(pose))
            {
                var failures=new System.Collections.Generic.List<string>();
                foreach(string finish in new[]{"none","smooth","rough","gold","glass"})
                {
                    var face=die.faces[0];face.isGold=finish=="gold";die.isGlass=finish=="glass";
                    face.texture=finish=="smooth"||finish=="rough"?finish:"none";
                    foreach(string color in new[]{"red","blue"})
                    {
                        face.baseColor=color;app.table.ShowPreview(die,center,Quaternion.identity,1);
                        var pixels=gpu.Capture(UiKit.Felt);
                        Color pip=gpu.Sample(pixels,0,0);
                        // The pip silhouette includes its outer lip; sample the lip as well as the enamel.
                        Color lip=gpu.Sample(pixels,.079f,0), back=gpu.Sample(pixels,.12f,0);
                        float well=Contrast114(pip,back),rim=Contrast114(lip,back);
                        bool hue=color=="red"?pip.r>pip.b:pip.b>pip.r;
                        string row=finish+"/"+color+" well="+well.ToString("F4")+" rim="+rim.ToString("F4")+" hue="+hue;
                        TestContext.WriteLine(row);
                        if(Mathf.Max(well,rim)<3 || !hue)failures.Add(row);
                    }
                }
                Assert.That(failures,Is.Empty,string.Join("\n",failures));
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE06_GlassPassesBackgroundColourOnWorldAndPremultipliedUi()
        {
            var die=DiceFactory.CreateStandard(app.Config,114006);die.isGlass=true;
            app.table.ShowPreview(die,new Vector2(960,540),Quaternion.identity,1);
            using(var gpu=new FaceProbe114(app.table.GetFaceOrientation("$die-preview")))
            {
                var black=gpu.Capture(Color.black);var white=gpu.Capture(Color.white);
                Color delta=gpu.Sample(white,.12f,.12f)-gpu.Sample(black,.12f,.12f);
                Assert.That(Light114(delta),Is.GreaterThanOrEqualTo(.25f),"World glass transmits at least a quarter of background light.");
            }
            app.ShowDiceStyleLegend073();yield return Art073Settle();
            var layer=app.UiDiceLayer073;
            var glass=layer.Dice.GetFaceOrientation("$static-preview:style-4");
            var spot=layer.View.WorldToScreenPoint(glass.TransformPoint(new Vector3(.12f,.5f,.12f)));
            var modalRoot=FindActive<RectTransform>("StyleCell4");
            var patch=UiKit.Box(modalRoot,"BackgroundProbe",0,0,modalRoot.rect.width,modalRoot.rect.height,Color.black)
                .GetComponent<UnityEngine.UI.Image>();
            var values=new Color[4];
            try
            {
                for(int i=0;i<4;i++)
                {
                    patch.color=i%2==0?Color.black:Color.white;
                    layer.Image.color=i<2?Color.clear:Color.white;
                    yield return new WaitForEndOfFrame();
                    var shot=ScreenCapture.CaptureScreenshotAsTexture();
                    try {values[i]=shot.GetPixel(Mathf.RoundToInt(spot.x),Mathf.RoundToInt(spot.y)).linear;}
                    finally {UnityEngine.Object.Destroy(shot);}
                }
                float control=Light114(values[1]-values[0]);
                Assert.That(control,Is.GreaterThan(.5f),"The reference patch must be visibly behind this pixel.");
                Assert.That(Light114(values[3]-values[2])/control,Is.GreaterThanOrEqualTo(.25f));
            }
            finally {layer.Image.color=Color.white;UnityEngine.Object.Destroy(patch.gameObject);}
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE07_ThemeChangesInvalidateFaceMeshesAndRuleColours()
        {
            var die=DiceFactory.CreateStandard(app.Config,114007);die.faces[0].isGold=true;
            Mesh previous=null;
            string[] sequence = { "default", "swiss", "sancai", "comic", "deco", "glass", "swiss", "glass", "sancai", "default" };
            for(int i=0;i<sequence.Length;i++)
            {
                app.ApplyTheme11(sequence[i], false);
                app.table.ShowPreview(die,new Vector2(960,540),Quaternion.identity,1);
                var pose=app.table.GetFaceOrientation("$die-preview");
                var mesh=pose.Find("Face_F01").GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh,Is.Not.SameAs(previous));previous=mesh;
                var body = pose.Find("Body").GetComponent<MeshRenderer>();
                Assert.That(body.sharedMaterial.shader.name, Is.EqualTo("DiceCraft/Art114/Body"));
                var block=new MaterialPropertyBlock();
                body.GetPropertyBlock(block);
                Assert.That(block.GetFloatArray("_FaceFlags114")[0],Is.EqualTo(4));
                var expectedLip=sequence[i]!=GameTheme.DefaultId && QualitySettings.activeColorSpace==ColorSpace.Linear
                    ? UiKit.Ink.linear : UiKit.Ink;
                Assert.That(mesh.colors.Any(c=>Vector4.Distance(c,expectedLip)<.002f),Is.True);
                var profile=ThemeRegistry.Current.Dice;
                Assert.That(profile,Is.Not.Null);
                if (sequence[i] == GameTheme.DefaultId)
                    Assert.That(block.HasColor("_BaseColor"), Is.False, "Return to the bound CP1 body colour.");
                else
                {
                    Assert.That(ThemePalette.TryHex(profile.body, out var tint), Is.True);
                    Assert.That(Vector4.Distance(block.GetColor("_BaseColor"),tint), Is.LessThan(.003f));
                    Assert.That(block.GetFloat("_DotPitch114"),Is.EqualTo(profile.dotPitch));
                }
                Assert.That(app.ThemeId11, Is.EqualTo(sequence[i]));
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE08_GoldHighlightStopsForReducedMotionAndCaptures()
        {
            var die=DiceFactory.CreateStandard(app.Config,114008);die.faces[0].isGold=true;
            app.table.ShowPreview(die,new Vector2(960,540),Quaternion.identity,1);
            var pose=app.table.GetFaceOrientation("$die-preview");
            CheckDrawnBody114(pose, app.ThemeId11);
            var flags = new MaterialPropertyBlock();
            pose.Find("Body").GetComponent<MeshRenderer>().GetPropertyBlock(flags);
            Assert.That(flags.GetFloatArray("_FaceFlags114")[0], Is.EqualTo(4), "A real gold face is visible to the probe");
            using(var gpu=new FaceProbe114(pose))
            {
                bool priorReduced=app.table.ReducedMotion, priorUi=UiKit.ReducedMotion, priorPaused=app.table.Paused;
                bool priorStartup=GameApp.SuppressStartupDisplay, priorCapture=GameApp.CleanCapture11;
                try
                {
                    Assert.That(Time.captureFramerate, Is.Zero, "Recorded frames would independently suppress the live phase");
                    GameApp.SuppressStartupDisplay=false;
                    GameApp.CleanCapture11=false;
                    UiKit.ReducedMotion=false;
                    app.table.ReducedMotion=false;
                    app.table.Paused=false;
                    double deadline=Time.realtimeSinceStartupAsDouble+7;
                    do { yield return null; }
                    while (Shader.GetGlobalFloat("_GoldPhase114")<0 && Time.realtimeSinceStartupAsDouble<deadline);
                    Assert.That(Shader.GetGlobalFloat("_GoldPhase114"), Is.InRange(0f,1f), "The unsuppressed gold clock must actually run");
                    Color32[] still = null;
                    foreach(bool reduced in new[]{true,false})
                    {
                        app.table.ReducedMotion=reduced;
                        UiKit.ReducedMotion=reduced;
                        GameApp.CleanCapture11=!reduced;
                        yield return null;
                        Assert.That(Shader.GetGlobalFloat("_GoldPhase114"),Is.EqualTo(-1));
                        var first=gpu.Capture(UiKit.Felt);
                        Assert.That(first.Any(pixel => ByteGap114(pixel, first[0]) > 8), Is.True, "The capture contains a rendered die");
                        yield return new WaitForSecondsRealtime(.12f);
                        CollectionAssert.AreEqual(first,gpu.Capture(UiKit.Felt));
                        if (still != null) CollectionAssert.AreEqual(still, first, "Both freeze paths draw the same gold face");
                        still=first;
                        TestContext.WriteLine("theme=" + app.ThemeId11 + " reduced=" + reduced + " cleanCapture=" + GameApp.CleanCapture11 + " identical pixels=" + first.Length);
                    }
                }
                finally
                {
                    app.table.ReducedMotion=priorReduced;
                    app.table.Paused=priorPaused;
                    UiKit.ReducedMotion=priorUi;
                    GameApp.CleanCapture11=priorCapture;
                    GameApp.SuppressStartupDisplay=priorStartup;
                }
            }
        }
    }
}
