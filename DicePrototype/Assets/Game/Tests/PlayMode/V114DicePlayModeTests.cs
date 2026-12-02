using System;
using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private static Vector3[] Geometry114(Mesh mesh)
        {
            if (mesh.isReadable) return mesh.vertices;
#if UNITY_EDITOR
            using (var data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
            using (var positions = new Unity.Collections.NativeArray<Vector3>(mesh.vertexCount, Unity.Collections.Allocator.Temp))
            {
                data[0].GetVertices(positions);
                return positions.ToArray();
            }
#else
            throw new InvalidOperationException("The tested body must expose its source vertices.");
#endif
        }

        private Vector3[] DieWorldVertices114(Transform pose)
        {
            Assert.That(pose, Is.Not.Null);
            if (geometryTheme114 != null) CheckDrawnBody114(pose, geometryTheme114);
            var vertices = pose.GetComponentsInChildren<MeshFilter>(false)
                .Where(f => f.name != "InkContour" && f.sharedMesh != null && f.GetComponent<MeshRenderer>().enabled)
                .SelectMany(f => Geometry114(f.sharedMesh).Select(v => f.transform.TransformPoint(v))).ToArray();
            Assert.That(vertices, Is.Not.Empty, pose.name);
            return vertices;
        }

        private void CheckSupport114(Transform pose)
        {
            float low = DieWorldVertices114(pose).Min(v => v.y);
            Assert.That(low, Is.GreaterThanOrEqualTo(app.table.FeltHeight114 - .001f), pose.parent.parent.name);
        }

        private IEnumerator DiceShot114(string name)
        {
            yield return new WaitForEndOfFrame();
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string dir=DiceWindowFolder114();
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG());
            }
            finally { UnityEngine.Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE01_VisibleMeshAboveFeltAndRotatingPreviewKeepsItsCentre()
        {
            for(int i=0;i<3;i++) CheckSupport114(app.table.GetFaceOrientation("$menu"+i));
            yield return DiceShot114("menu-empty");
            Click("NewRun");
            yield return Art073Settle();
            for(int i=0;i<app.Config.initialDiceCount;i++) CheckSupport114(app.table.GetFaceOrientation("$static-preview:new-run-"+i));
            yield return DiceShot114("new-run");
            Click("CloseDialog"); StartRun("114001"); Click("StartStage"); Click("Roll"); app.SkipVisual();
            yield return WaitForIdle(); yield return WaitInteractionLayout07();
            foreach(var die in app.Session.State.dice) CheckSupport114(app.table.GetFaceOrientation(die.dieId));
            yield return DiceShot114("pool");
            string id=app.Session.State.dice[0].dieId;
            ClickDie(id); Click("Confirm"); yield return WaitForIdle(); yield return WaitInteractionLayout07();
            CheckSupport114(app.table.GetFaceOrientation(id));
            yield return DiceShot114("locked-row");
            Click("ViewDice"); yield return Art073Settle();
            var preview=app.table.GetFaceOrientation("$die-preview");
            CheckSupport114(preview);
            yield return DiceShot114("inspect");
            Vector3 center=preview.position;
            var dieView=app.Session.State.dice[0];
            foreach(var rotation in new[]{Quaternion.Euler(18,35,4),Quaternion.Euler(45,65,35),
                Quaternion.Euler(110,12,83),Quaternion.Euler(-72,80,31),Quaternion.Euler(-43,26,-60)})
            {
                var screenPoint=app.table.viewCamera.WorldToScreenPoint(center);
                var local=app.table.designRoot.InverseTransformPoint(screenPoint);
                app.table.ShowPreview(dieView,new Vector2(local.x,-local.y),rotation,2.15f);
                Assert.That(Vector3.Distance(preview.position,center),Is.LessThan(.0001f));
                CheckSupport114(preview);
            }
            // The same world preview supports the larger rotated before/after die used by face upgrades.
            app.table.ShowPreview(dieView,new Vector2(960,540),Quaternion.Euler(37,42,15),2f);
            CheckSupport114(preview);
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DICE02_LockedProjectionClearsTrayAndBadgeColumn()
        {
            StartRun("114002"); Click("StartStage"); Click("Roll"); app.SkipVisual(); yield return WaitForIdle();
            string id=app.Session.State.dice[0].dieId;
            ClickDie(id); Click("Confirm"); yield return WaitForIdle(); yield return WaitInteractionLayout07();
            var points=DieWorldVertices114(app.table.GetFaceOrientation(id)).Select(v=>app.table.viewCamera.WorldToScreenPoint(v)).ToArray();
            var lip=V06ScreenRect(FindActive<RectTransform>("SlotTray073_0"));
            var slot=V06ScreenRect(FindActive<RectTransform>("Slot0"));
            var bounds=Rect.MinMaxRect(points.Min(p=>p.x), points.Min(p=>p.y), points.Max(p=>p.x), points.Max(p=>p.y));
            float scale=app.canvas.scaleFactor;
            Assert.That(bounds.yMin-lip.yMax,Is.GreaterThanOrEqualTo(6*scale),"Actual body and rim vertices above the front lip.");
            Assert.That(bounds.xMax,Is.LessThan(slot.xMax-32*scale),"No projected vertex enters the badge and lock column.");
            Assert.That(bounds.xMin,Is.GreaterThan(slot.xMin));
            Assert.That(bounds.yMax,Is.LessThan(slot.yMax));
        }
        [UnityTest]
        public IEnumerator PLAY_V114_DICE03_ShadowTouchesTheProjectedFootprint()
        {
            StartRun("114003"); Click("StartStage"); yield return WaitForIdle();
            app.table.Hide();
            var die=DiceFactory.CreateStandard(app.Config,114003);
            app.table.Display(die,null,new Vector2(960,540),1.75f);
            app.table.FinishRoll(); yield return null;
            var pose=app.table.GetFaceOrientation(die.dieId);
            var body=pose.Find("Body").GetComponent<MeshRenderer>();
            var camera=app.table.viewCamera;
            var points=DieWorldVertices114(pose).Select(v=>(Vector2)camera.WorldToScreenPoint(v)).OrderBy(p=>p.x).ThenBy(p=>p.y).ToArray();
            var edge=new System.Collections.Generic.List<Vector2>();
            foreach(var p in points)
            {
                while(edge.Count>=2)
                {
                    var a=edge[edge.Count-2]; var b=edge[edge.Count-1];
                    if((b.x-a.x)*(p.y-b.y)>(b.y-a.y)*(p.x-b.x)) break;
                    edge.RemoveAt(edge.Count-1);
                }
                edge.Add(p);
            }
            var target=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
            target.Create();
            var texture=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false,true);
            var oldTarget=RenderTexture.active; var oldMode=body.shadowCastingMode;
            Color32[] Sample(UnityEngine.Rendering.ShadowCastingMode mode)
            {
                body.shadowCastingMode=mode;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target; texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                texture.Apply(false,false);return texture.GetPixels32();
            }
            try
            {
                var empty=Sample(UnityEngine.Rendering.ShadowCastingMode.Off);
                var shaded=Sample(UnityEngine.Rendering.ShadowCastingMode.On);
                int near=0, dark=0;
                int range=Mathf.CeilToInt(4*app.canvas.scaleFactor);
                var samples = geometryTheme114 == null ? null : new System.Text.StringBuilder("screen_x,screen_y,off_r,off_g,off_b,on_r,on_g,on_b\n");
                for(int j=1;j<edge.Count;j++)
                {
                    var a=edge[j-1]; var b=edge[j];
                    for(int x=Mathf.CeilToInt(a.x);x<b.x;x++)
                    {
                        int foot=Mathf.FloorToInt(Mathf.Lerp(a.y,b.y,(x-a.x)/(b.x-a.x)));
                        for(int y=foot-range;y<foot;y++)
                        {
                            if(x<0||x>=target.width||y<0||y>=target.height)continue;
                            int index=y*target.width+x;
                            var before=empty[index]; var after=shaded[index];
                            float light=.2126f*before.r+.7152f*before.g+.0722f*before.b;
                            float shadow=.2126f*after.r+.7152f*after.g+.0722f*after.b;
                            near++; if(light>0 && shadow<=light*.92f)dark++;
                            samples?.AppendLine($"{x},{y},{before.r},{before.g},{before.b},{after.r},{after.g},{after.b}");
                        }
                    }
                }
                if (samples != null)
                {
                    string dir = DiceWindowFolder114();
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir,"contact-linear8.csv"),samples.ToString());
                    int left=Mathf.Clamp(Mathf.FloorToInt(edge.Min(p=>p.x))-1,0,target.width-1);
                    int bottom=Mathf.Clamp(Mathf.FloorToInt(edge.Min(p=>p.y))-range-1,0,target.height-1);
                    int right=Mathf.Clamp(Mathf.CeilToInt(edge.Max(p=>p.x))+1,left+1,target.width);
                    int top=Mathf.Clamp(Mathf.CeilToInt(edge.Max(p=>p.y))+1,bottom+1,target.height);
                    var crop=new Texture2D(right-left,top-bottom,TextureFormat.RGBA32,false,true);
                    try
                    {
                        void SaveCrop(string name,Color32[] pixels)
                        {
                            var area=new Color32[crop.width*crop.height];
                            for(int row=0;row<crop.height;row++)
                                Array.Copy(pixels,(bottom+row)*target.width+left,area,row*crop.width,crop.width);
                            crop.SetPixels32(area);crop.Apply(false,false);
                            File.WriteAllBytes(Path.Combine(dir,name+"-linear8.png"),crop.EncodeToPNG());
                        }
                        SaveCrop("caster-off",empty);SaveCrop("caster-on",shaded);
                        TestContext.WriteLine($"Linear8 crop (lower-left coordinates) x={left} y={bottom} width={crop.width} height={crop.height}");
                    }
                    finally { UnityEngine.Object.Destroy(crop); }
                }
                TestContext.WriteLine("Contact shadow: " + dark + "/" + near + " samples darkened by at least 8% within " + range + " screen pixels.");
                Assert.That(near,Is.GreaterThan(0));
                Assert.That(dark,Is.GreaterThan(0),"Measured at least 8% darkness within four design pixels of the die.");
            }
            finally
            {
                body.shadowCastingMode=oldMode;RenderTexture.active=oldTarget;target.Release();
                UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(texture);
            }
        }

    }
}
