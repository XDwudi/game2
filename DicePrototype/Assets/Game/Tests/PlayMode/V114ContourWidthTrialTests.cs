using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class WidthLane114
        {
            public int j, y, minX, endX, changed, rightChanged, restoreDelta;
            public float bodyLeft, bodyRight;
            public int[] difference;
        }

        [Serializable] private sealed class WidthProbe114
        {
            public string unity, shader, shaderSha, config, die, onSha, offSha, restoredSha;
            public int width, height, medianPhysical;
            public float scale, medianDesign, materialPixels, globalScale, projectionX, projectionY;
            public Rect hit;
            public Vector3 center;
            public List<WidthLane114> lanes = new List<WidthLane114>();
        }

        private static Texture2D TakeWidthFrame114(string dir, string name, out string hash)
        {
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            var png = frame.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(dir, name+".png"), png);
            hash = ExtraHash07(png);
            return frame;
        }

        // Intersect the actual projected body triangles with the row's pixel centres.
        private static void ProbeBodyEdges114(MeshFilter body, Camera camera, WidthProbe114 probe)
        {
            var mesh = body.sharedMesh;
            using var meshes = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var vertices = new NativeArray<Vector3>(mesh.vertexCount, Allocator.Temp);
            var data = meshes[0];
            data.GetVertices(vertices);
            var screen = vertices.ToArray().Select(p => camera.WorldToScreenPoint(body.transform.TransformPoint(p))).ToArray();
            foreach (var row in probe.lanes) { row.bodyLeft = float.MaxValue; row.bodyRight = float.MinValue; }
            for (int sub = 0; sub < data.subMeshCount; sub++)
            {
                var descriptor = data.GetSubMesh(sub);
                Assert.That(descriptor.topology, Is.EqualTo(MeshTopology.Triangles));
                using var ids = new NativeArray<int>(descriptor.indexCount, Allocator.Temp);
                data.GetIndices(ids, sub);
                for (int i = 0; i < ids.Length; i += 3)
                for (int edge = 0; edge < 3; edge++)
                {
                    var a = screen[ids[i+edge]]; var b = screen[ids[i+(edge+1)%3]];
                    foreach (var row in probe.lanes)
                    {
                        float y = row.y + .5f;
                        if (y < Mathf.Min(a.y,b.y) || y >= Mathf.Max(a.y,b.y)) continue;
                        float x = a.x + (b.x-a.x)*(y-a.y)/(b.y-a.y);
                        row.bodyLeft = Mathf.Min(row.bodyLeft,x);
                        row.bodyRight = Mathf.Max(row.bodyRight,x);
                    }
                }
            }
            Assert.That(probe.lanes.All(r => r.bodyLeft < probe.center.x && r.bodyRight > probe.center.x), Is.True);
        }

        [UnityTest] public IEnumerator PLAY_PROBE114_ContourFiveLanesAndProjectedBodyEdges()
        {
            bool clean = GameApp.CleanCapture11;
            GameApp.CleanCapture11 = true;
            Renderer outline = null;
            bool originalEnabled = false;
            Texture2D on = null, off = null, restored = null;
            try
            {
                app.ApplyTheme11(GameTheme.DefaultId);
                Click("NewRun"); yield return W11Settle(); Click("CloseDialog");
                StartRun("11410"); yield return W11Settle(); FinalOptions07("Instant",true);
                int[] pips = {4,4,4,4,2};
                W11Apply(W11Scene(W11Cards3,pips,"bbbbr",0,false)); yield return W11Settle();
                W11Apply(W11Scene(W11Cards3,pips,"bbbbr",0,true)); yield return W11Settle();
                yield return new WaitForEndOfFrame();
                var id = app.Session.State.dice.First().dieId;
                var orientation = app.table.GetFaceOrientation(id);
                var camera = app.table.viewCamera;
                outline = orientation.Find("InkContour").GetComponent<Renderer>();
                originalEnabled = outline.enabled;
                Assert.That(originalEnabled, Is.True);
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath,"../../cache/v114/res-work/upscale/contour/windows",
                    Screen.width+"x"+Screen.height,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
                Directory.CreateDirectory(dir); TestContext.WriteLine("V114_CONTOUR "+dir);
                var shader = outline.sharedMaterial.shader;
                var asset = UnityEditor.AssetDatabase.GetAssetPath(shader);
                var p = new WidthProbe114 { unity=Application.unityVersion, shader=shader.name, shaderSha=ExtraHash07(File.ReadAllBytes(asset)),
                    config=app.Config.configVersion, die=id, width=Screen.width, height=Screen.height, scale=app.canvas.scaleFactor,
                    materialPixels=outline.sharedMaterial.GetFloat("_PixelWidth"), globalScale=Shader.GetGlobalFloat("_DiceScale114"),
                    projectionX=camera.projectionMatrix.m00, projectionY=camera.projectionMatrix.m11,
                    hit=V06ScreenRect((RectTransform)FindActive<Transform>("Die_"+id)), center=camera.WorldToScreenPoint(orientation.position) };
                on = TakeWidthFrame114(dir,"on",out p.onSha);
                outline.enabled=false; yield return new WaitForEndOfFrame();
                off = TakeWidthFrame114(dir,"without-contour",out p.offSha);
                outline.enabled=originalEnabled; yield return new WaitForEndOfFrame();
                restored = TakeWidthFrame114(dir,"restored",out p.restoredSha);
                var a=on.GetPixels32(); var b=off.GetPixels32(); var c=restored.GetPixels32();
                int left=Mathf.Clamp((int)p.hit.xMin,0,p.width-1),right=Math.Min(p.width,Mathf.CeilToInt(p.hit.xMax));
                for (int j=-2;j<=2;j++)
                {
                    int y=Mathf.Clamp(Mathf.RoundToInt(p.center.y+j*p.scale*3),0,p.height-1);
                    var row=new WidthLane114 { j=j,y=y,minX=left,endX=right,difference=new int[right-left] };
                    for(int x=left;x<right;x++)
                    {
                        int i=y*p.width+x,delta=Difference114(a[i],b[i]);
                        row.difference[x-left]=delta;
                        row.restoreDelta=Math.Max(row.restoreDelta,Difference114(a[i],c[i]));
                        if(delta<18) continue;
                        if(x<(int)p.center.x) row.changed++; else row.rightChanged++;
                    }
                    p.lanes.Add(row);
                }
                ProbeBodyEdges114(orientation.Find("Body").GetComponent<MeshFilter>(),camera,p);
                var counts=p.lanes.Where(r=>r.changed>0).Select(r=>r.changed).OrderBy(v=>v).ToArray();
                if(counts.Length>0) p.medianPhysical=counts[counts.Length/2];
                p.medianDesign=p.medianPhysical/p.scale;
                File.WriteAllText(Path.Combine(dir,"measurement.json"),JsonUtility.ToJson(p,true));
                Assert.That(p.lanes.All(r=>r.restoreDelta==0), Is.True,"The physical pixel profiles changed after restoring the contour");
                Assert.That(counts.Length, Is.GreaterThan(0),"No contour pixels reached the existing 18-level threshold");
            }
            finally
            {
                if(outline!=null) outline.enabled=originalEnabled;
                foreach(var tex in new[]{on,off,restored}) if(tex!=null) UnityEngine.Object.Destroy(tex);
                GameApp.CleanCapture11=clean;
            }
        }
    }
}
