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
        [Serializable] private sealed class DiceCaptureImage114
        {
            public string file, sha256, crop, phase;
            public int sequence,activeWorld,activeUi,weight,marks=-1;
            public float minBodyY, feltY;
            public Vector2 weightFaceScreenCenter;
            public Vector2[] weightMarkScreenCenters;
        }
        [Serializable] private sealed class DiceCaptureList114
        {
            public bool completed;
            public string unity, source, runtimeMvid, testsMvid, configVersion, configSha256, shader, gpu, api, theme;
            public int width,height;
            public List<DiceCaptureImage114> images=new List<DiceCaptureImage114>();
        }
        private static string HashBytes114(byte[] bytes)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        }

        // An engraved mark is one isolated, all-ink triangle. Pip wells share vertices between
        // triangles. Identify by topology before looking at coordinates so mirrored marks fail here.
        private static Vector2[] ProjectWeightMarks114(Camera camera, Transform face, int weight, out Vector2 center)
        {
            Assert.That(face.GetComponent<MeshRenderer>().enabled, Is.True, face.name + " visible face");
            var mesh = face.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices; var normals = mesh.normals; var colors = mesh.colors;
            var indices = mesh.triangles;
            var uses = new int[vertices.Length];
            foreach (int index in indices) ++uses[index];
            center = camera.WorldToScreenPoint(face.position);
            var marks = new List<Vector2>();
            for (int t = 0; t < indices.Length; t += 3)
            {
                int a = indices[t], b = indices[t+1], c = indices[t+2];
                if (uses[a] != 1 || uses[b] != 1 || uses[c] != 1 ||
                    Vector4.Distance(colors[a], UiKit.Ink) >= .002f ||
                    Vector4.Distance(colors[b], UiKit.Ink) >= .002f ||
                    Vector4.Distance(colors[c], UiKit.Ink) >= .002f) continue;
                Assert.That(Vector3.Cross(vertices[b]-vertices[a], vertices[c]-vertices[a]).z,
                    Is.GreaterThan(0f), face.name + " outward mark winding");
                foreach (int index in new[]{a,b,c})
                {
                    Assert.That(Vector3.Dot(normals[index], Vector3.forward), Is.GreaterThan(.999f), face.name);
                    // The lowest possible pip centre is -0.22, and its outer lip radius is 0.083.
                    Assert.That(vertices[index].y, Is.LessThan(-.22f-.083f), face.name + " outside pip protection");
                    Vector3 p = camera.WorldToScreenPoint(face.TransformPoint(vertices[index]));
                    Assert.That(p.z, Is.GreaterThan(0f), face.name);
                    Assert.That(p.x, Is.GreaterThan(center.x), face.name + " right of physical face centre");
                    Assert.That(p.y, Is.LessThan(center.y), face.name + " below physical face centre");
                }
                Vector3 middle = (vertices[a]+vertices[b]+vertices[c])/3;
                marks.Add(camera.WorldToScreenPoint(face.TransformPoint(middle)));
            }
            Assert.That(marks.Count, Is.EqualTo(Math.Min(4,weight-1)), face.name + " weight " + weight);
            return marks.ToArray();
        }

        [UnityTest]
        public IEnumerator PLAY_V114_D05_WeightMarksProjectLowerRightOnEverySelectedFace()
        {
            var fixture = NewBoundaryFixture("v114-weight-mark-directions");
            var dice = fixture.dice.OrderBy(d => d.createdSerial).Take(5).ToArray();
            Assert.That(dice.Length, Is.EqualTo(5));
            for (int n = 0; n < dice.Length; ++n)
            for (int f = 0; f < 6; ++f)
            {
                var face = dice[n].faces[f];
                face.permanentPip = f+1; face.baseWeight = n+1; face.isGold = (n+f)%2 == 0;
            }
            yield return LoadBoundaryFixture(fixture);
            ResumeBoundaryFixture(); Click("StartStage"); Click("ViewDice");
            bool motion = UiKit.ReducedMotion;
            try
            {
                UiKit.ReducedMotion = true;
                yield return Art073Settle();
                for (int n = 0; n < dice.Length; ++n)
                {
                    Click("Target_" + dice[n].dieId);
                    foreach (var physical in dice[n].faces)
                    {
                        Click("Face_" + physical.faceId);
                        yield return null;
                        int f = DiceTable.FaceIndex(physical.faceId);
                        Assert.That(app.SheetFacingFace073, Is.EqualTo(f), physical.faceId);
                        Assert.That(app.table.PreviewFacingFace073(), Is.EqualTo(f), physical.faceId);
                        var face = app.table.GetFaceOrientation("$die-preview").Find("Face_" + physical.faceId);
                        var marks = ProjectWeightMarks114(app.table.viewCamera, face, n+1, out Vector2 center);
                        TestContext.WriteLine("V114_WEIGHT_PROJECTION " + physical.faceId + " weight=" + (n+1) +
                            " face=" + center.ToString("F2") + " marks=" + string.Join(" ", marks.Select(p=>p.ToString("F2"))));
                    }
                }
            }
            finally { UiKit.ReducedMotion = motion; }
        }

        // Compatible with p1.1.3 and the W1-only floor fix. Capture both sides using the same fixture
        // and camera. Each invocation gets a separate immutable directory, including incomplete runs.
        [UnityTest]
        public IEnumerator PLAY_V114_CAPTURE01_DefaultDiceCoverAndWeightReviewAlbum()
        {
            bool originalClean=GameApp.CleanCapture11;
            bool originalMotion=UiKit.ReducedMotion;
            var report=new DiceCaptureList114 { unity=Application.unityVersion,source=ReviewHead114(),
                runtimeMvid=typeof(GameApp).Module.ModuleVersionId.ToString(),testsMvid=GetType().Module.ModuleVersionId.ToString(),
                configVersion=app.Config.configVersion,configSha256=HashBytes114(app.configAsset.bytes),gpu=SystemInfo.graphicsDeviceName,
                api=SystemInfo.graphicsDeviceType.ToString(),width=Screen.width,height=Screen.height,theme=ReviewTheme114 };
            string dir=null;
            void Manifest(){File.WriteAllText(Path.Combine(dir,"manifest.json"),JsonUtility.ToJson(report,true));}
            void Save(DiceCaptureImage114 row,Texture2D image)
            {
                byte[] bytes=image.EncodeToPNG();row.sha256=HashBytes114(bytes); File.WriteAllBytes(Path.Combine(dir,row.file),bytes);
                report.images.Add(row);Manifest();
            }
            IEnumerator Shot(string name,Transform inspect=null,int weight=0)
            {
                yield return Art073Settle(.55f);Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
                var image=ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    var row=new DiceCaptureImage114 {file=name+".png",phase=app.Session?.State?.phase??"Menu",weight=weight,
                        sequence=(int)(app.Session?.ActionSequence??0),activeWorld=app.table.ActiveVisualCount,
                        activeUi=app.UiDice073!=null?app.UiDice073.ActiveVisualCount:0,
                        feltY=GameObject.Find("Art07Felt").transform.position.y};
                    Rect area=new Rect();
                    if(inspect!=null)
                    {
                        var filter=inspect.Find("Body").GetComponent<MeshFilter>();
                        Vector3[] vertices;
#if UNITY_EDITOR
                        using(var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh))
                        using(var v=new Unity.Collections.NativeArray<Vector3>(filter.sharedMesh.vertexCount,Unity.Collections.Allocator.Temp))
                        {data[0].GetVertices(v);vertices=v.ToArray();}
#else
                        vertices=filter.sharedMesh.vertices;
#endif
                        var world=vertices.Select(v=>filter.transform.TransformPoint(v)).ToArray();
                        row.minBodyY=world.Min(v=>v.y);
                        var screen=world.Select(v=>app.table.viewCamera.WorldToScreenPoint(v)).ToArray();
                        area=Rect.MinMaxRect(screen.Min(v=>v.x)-5,screen.Min(v=>v.y)-5,screen.Max(v=>v.x)+5,screen.Max(v=>v.y)+5);
                        if(weight>0 && report.shader=="DiceCraft/Art114/Body")
                        {
                            row.weightMarkScreenCenters=ProjectWeightMarks114(app.table.viewCamera, inspect.Find("Face_F01"),
                                weight, out row.weightFaceScreenCenter);
                            row.marks=row.weightMarkScreenCenters.Length;
                        }
                    }
                    Save(row,image);
                    if(inspect!=null)
                    {
                        int x=Mathf.Max(0,Mathf.FloorToInt(area.xMin)),y=Mathf.Max(0,Mathf.FloorToInt(area.yMin));
                        int w=Math.Min(image.width,Mathf.CeilToInt(area.xMax))-x,h=Math.Min(image.height,Mathf.CeilToInt(area.yMax))-y;
                        Assert.That(w,Is.GreaterThan(0));Assert.That(h,Is.GreaterThan(0));
                        var crop=new Texture2D(w,h,TextureFormat.RGBA32,false);
                        try
                        {
                            crop.SetPixels(image.GetPixels(x,y,w,h));crop.Apply();
                            Save(new DiceCaptureImage114{file=name+"-native-crop.png",crop=x+","+y+","+w+","+h,phase=row.phase,
                                weight=weight,marks=row.marks,minBodyY=row.minBodyY,feltY=row.feltY,
                                weightFaceScreenCenter=row.weightFaceScreenCenter,weightMarkScreenCenters=row.weightMarkScreenCenters},crop);
                        }
                        finally {UnityEngine.Object.Destroy(crop);}
                    }
                }
                finally {UnityEngine.Object.Destroy(image);}
            }
            try
            {
                GameApp.CleanCapture11=true;UiKit.ReducedMotion=true;PlayerPrefs.SetInt("reduced",1);
                app.ApplyTheme11(ReviewTheme114);yield return Art073Settle();
                report.shader=app.table.bodyMaterial.shader.name;
                dir=Path.GetFullPath(Path.Combine(Application.dataPath,ReviewFolder114("../../artifacts/cache/v114/cp1-dice"),
                    report.shader=="DiceCraft/Art114/Body"?"sample":"before",Screen.width+"x"+Screen.height,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
                Directory.CreateDirectory(dir);Manifest();
                yield return Shot("01-menu-empty",app.table.GetFaceOrientation("$menu0"));
                Click("NewRun");yield return null;
                yield return Shot("02-new-run",app.table.GetFaceOrientation("$static-preview:new-run-0"));
                Click("CloseDialog");StartRun("114101");Click("Pause");Click("MainMenu");
                yield return Shot("03-menu-saved",app.table.GetFaceOrientation("$menu1"));
                Click("ContinueRun");Click("StartStage");Click("Roll");app.SkipVisual();yield return WaitForIdle();yield return WaitInteractionLayout07();
                string first=app.Session.State.dice[0].dieId;
                yield return Shot("04-pool",app.table.GetFaceOrientation(first));
                ClickDie(first);Click("Confirm");yield return WaitForIdle();yield return WaitInteractionLayout07();
                yield return Shot("05-locked-row",app.table.GetFaceOrientation(first));
                Click("ViewDice");yield return Art073Settle();
                yield return Shot("06-inspect",app.table.GetFaceOrientation("$die-preview"));
                Click("StyleLegend073");yield return Art073Settle();
                Assert.That(app.UiDice073.ActiveVisualCount,Is.EqualTo(8));
                yield return Shot("07-eight-finishes");
                Click("CloseDialog");

                // Isolated canonical shop with a weighted, gilded F01. Changes apply only to the test save.
                var fixture=ShopBoundaryFixture();
                var owned=fixture.dice[0];var weighted=owned.faces.Single(f=>f.faceId=="F01");
                weighted.baseWeight=5;weighted.isGold=true;
                yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
                UiKit.ReducedMotion=true;yield return Art073Settle(.8f);
                yield return Shot("08-shop");
                var offer=app.Session.State.shop.offers.First(o=>o.category=="controller"&&!o.sold);
                Click("Offer_"+offer.offerId);yield return Shot("09-shop-under-dialog");
                Click("CloseDialog");yield return Art073Settle();
                var view=Art073Views("OwnedStrip").First(v=>v.Slot=="owned-"+owned.dieId);
                ExecuteEvents.Execute(view.gameObject,new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left},ExecuteEvents.pointerClickHandler);
                Click("Face_F01");yield return Art073Settle(.6f);
                Assert.That(app.SheetFacingFace073,Is.EqualTo(0));
                yield return Shot("10-weight-five",app.table.GetFaceOrientation("$die-preview"),weighted.baseWeight);
                report.completed=true;Manifest();TestContext.WriteLine("V114_CAPTURE01 "+dir);
            }
            finally {GameApp.CleanCapture11=originalClean;UiKit.ReducedMotion=originalMotion;}
        }
    }
}
