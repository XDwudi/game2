using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private Vector2[] WindowHullW1(string id)
        {
            var pose = app.table.GetFaceOrientation(id);
            Assert.That(pose != null && pose.gameObject.activeInHierarchy, Is.True, id);
            CheckSupport114(pose);
            // D01 uses actual body, pips and rim. D02 also measures the visible ink contour if enabled.
            var vertices = DieWorldVertices114(pose).AsEnumerable();
            var contour = pose.Find("InkContour");
            if (contour != null && contour.gameObject.activeInHierarchy && contour.GetComponent<MeshRenderer>().enabled)
                vertices = vertices.Concat(Geometry114(contour.GetComponent<MeshFilter>().sharedMesh).Select(contour.TransformPoint));
            var points = vertices.Select(v => (Vector2)app.table.viewCamera.WorldToScreenPoint(v))
                .Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToArray();
            List<Vector2> Chain(IEnumerable<Vector2> sorted)
            {
                var side = new List<Vector2>();
                foreach (var p in sorted)
                {
                    while (side.Count >= 2)
                    {
                        var a = side[side.Count-2]; var b = side[side.Count-1];
                        if ((b.x-a.x)*(p.y-a.y) > (b.y-a.y)*(p.x-a.x)) break;
                        side.RemoveAt(side.Count-1);
                    }
                    side.Add(p);
                }
                side.RemoveAt(side.Count-1);
                return side;
            }
            var hull = Chain(points).Concat(Chain(points.Reverse())).ToArray();
            Assert.That(hull.Length, Is.GreaterThan(2), id);
            Assert.That(hull.All(p => p.x >= 0 && p.x <= Screen.width && p.y >= 0 && p.y <= Screen.height), Is.True, id+" clipped by screen");
            return hull;
        }

        // Positive-area convex intersection. Touching edges have zero area.
        private static bool TouchesInkW1(Vector2[] a, Vector2[] b)
        {
            bool Separates(Vector2[] polygon)
            {
                for (int i=0; i<polygon.Length; ++i)
                {
                    var edge = polygon[(i+1)%polygon.Length]-polygon[i];
                    if (edge.sqrMagnitude == 0) continue;
                    var axis = new Vector2(-edge.y, edge.x);
                    if (a.Max(p=>Vector2.Dot(p,axis))<=b.Min(p=>Vector2.Dot(p,axis)) ||
                        b.Max(p=>Vector2.Dot(p,axis))<=a.Min(p=>Vector2.Dot(p,axis))) return true;
                }
                return false;
            }
            return !Separates(a) && !Separates(b);
        }

        private static Vector2[] RectHullW1(Rect r) => new[] {r.min,new Vector2(r.xMin,r.yMax),r.max,new Vector2(r.xMax,r.yMin)};

        private static void ClearOutlineW1(Vector2[] hull, Transform frame, string die)
        {
            var rim = frame.GetComponent<Image>();
            if (rim != null && rim.type == Image.Type.Sliced)
            {
                Assert.That(Painted114(rim) && rim.sprite != null && !rim.fillCenter, Is.True, die + " needs a visible hollow tray");
                var mesh = rim.canvasRenderer.GetMesh();
                var vertices = mesh.vertices.Select(v => RectTransformUtility.WorldToScreenPoint(null, frame.TransformPoint(v))).ToArray();
                var indices = mesh.triangles;
                int checkedTriangles = 0;
                for (int i = 0; i < indices.Length; i += 3)
                {
                    var triangle = new[] { vertices[indices[i]], vertices[indices[i+1]], vertices[indices[i+2]] };
                    if (Mathf.Abs(Cross114(triangle[0], triangle[1], triangle[2])) < .0001f) continue;
                    checkedTriangles++;
                    Assert.That(TouchesInkW1(hull, triangle), Is.False, die + " intersects the nine-slice rim");
                }
                Assert.That(checkedTriangles, Is.GreaterThanOrEqualTo(8), die + " has fewer than four rendered rim strips");
                return;
            }
            foreach (string side in new[]{"Top","Bottom","Left","Right"})
            {
                var graphic=frame.Find(side)?.GetComponent<Image>();
                Assert.That(graphic!=null && Painted114(graphic),Is.True,die+" missing drawn "+frame.name+"/"+side);
                Assert.That(TouchesInkW1(hull,RectHullW1(V06ScreenRect(graphic.rectTransform))),Is.False,die+" intersects "+frame.name+"/"+side);
            }
        }

        [UnityTest] public IEnumerator PLAY_V114_DICE01_RealNewRunAndCommittedUpgradeMeshStayInTheirFrames()
        {
            Click("NewRun"); yield return Art073Settle(.5f);
            var tray = FindActive<RectTransform>("DiceTrayFrame");
            Assert.That(app.Config.initialDiceCount,Is.EqualTo(5));
            for(int i=0;i<app.Config.initialDiceCount;++i)
            {
                string id="$static-preview:new-run-"+i;
                var hull=WindowHullW1(id);
                Assert.That(hull.All(p=>V06ScreenRect(tray).Contains(p)),Is.True,id+" outside new-run tray");
                ClearOutlineW1(hull,tray,id);
            }
            Click("CloseDialog");
            yield return W14Load(W14ShopFixture(false)); // Actual offers generated by the ordinary session.
            FinalOptions07("Normal",false);
            var state=app.Session.State;
            var offer=state.shop.offers.First(o=>o.category=="die_upgrade" && string.IsNullOrEmpty(o.groupId)
                && state.dice.Any(d=>d.faces.Any(f=>app.Session.IsUpgradeTargetLegal(o.contentId,d.dieId,f.faceId))));
            var die=state.dice.First(d=>d.faces.Any(f=>app.Session.IsUpgradeTargetLegal(offer.contentId,d.dieId,f.faceId)));
            Click("Buy_"+offer.offerId); Click("Target_"+die.dieId);
            Assert.That(app.FacePickDie14,Is.EqualTo(die.dieId));
            if(app.FacePickStep14=="S2")
            {
                var face=die.faces.First(f=>app.Session.IsUpgradeTargetLegal(offer.contentId,die.dieId,f.faceId));
                Click("Face_"+face.faceId);
            }
            Assert.That(app.FacePickStep14,Is.EqualTo("S3"));
            long sequence=app.Session.ActionSequence;
            bool enabled=app.enabled;
            try
            {
                app.enabled=false; // Freeze only auto-ticking. The real button commits, and the real transaction owns the mesh.
                Click("ConfirmPurchase");
                Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence+1));
                Assert.That(app.Session.State.processedReceipts.Last().command.targetDieId,Is.EqualTo(die.dieId));
                var clock=UpgradeTransactionClock07();
                Assert.That(clock.Kind,Is.EqualTo("die_upgrade"));
                foreach(float fraction in new[]{.05f,.50f,.90f})
                {
                    clock.Tick(Math.Max(0,clock.Duration*fraction-clock.Elapsed),false);
                    Assert.That(clock.IsPlaying,Is.True);
                    var hull=WindowHullW1("$die-preview");
                    var outer=FindActive<RectTransform>("PhysicalUpgrade07").Find("Frame");
                    Assert.That(hull.All(p=>V06ScreenRect((RectTransform)outer).Contains(p)),Is.True,"upgrade preview leaves frame");
                    ClearOutlineW1(hull,outer,"upgrade "+fraction);
                }
                yield return DiceShot114("w1-generated-upgrade");
            }
            finally { app.enabled=enabled; }
        }

        private static Color32[] FrameW1(string directory,string name)
        {
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(directory,name+".png"),shot.EncodeToPNG()); return shot.GetPixels32(); }
            finally { UnityEngine.Object.Destroy(shot); }
        }

        [UnityTest] public IEnumerator PLAY_V114_DICE02_MultipleLockedDiceClearPaintedRingsCardsBadgesAndLips()
        {
            yield return W14Load(W14ShopFixture(false));
            var card=app.Session.State.shop.offers.First(o=>o.category=="controller" && !o.sold && app.Session.PurchaseError(o.offerId)==null);
            Click("Buy_"+card.offerId); yield return TransactionDone07();
            Assert.That(app.Session.State.controllers.Any(c=>c.instanceId==card.controller.instanceId),Is.True);
            Click("LeaveShop"); yield return WaitForIdle(); Click("StartStage"); yield return WaitForIdle();
            bool assist=W11ColorAssist;
            var savedAlpha=new Dictionary<CanvasRenderer,float>();
            try
            {
                SettlementField07("colorAssist07",true); app.Refresh();
                Click("Roll"); app.SkipVisual(); yield return WaitForIdle(); yield return WaitInteractionLayout07();
                var locked=app.Session.State.dice.Take(3).Select(d=>d.dieId).ToArray();
                Assert.That(locked.Length,Is.EqualTo(3));
                foreach(var id in locked) ClickDie(id);
                Click("Confirm"); yield return WaitForIdle(); yield return WaitInteractionLayout07(); yield return Art073Settle(.45f);
                CollectionAssert.AreEqual(locked,app.Session.State.hand.orderedLockedIds);
                var all=app.Session.State.dice.Select(d=>d.dieId).ToArray();
                var hulls=all.ToDictionary(id=>id,WindowHullW1);
                var roots=new List<RectTransform>();
                void Add(string name) => roots.Add(FindActive<RectTransform>(name));
                Add("Tray11"); Add("TrayAccent11"); Add("LockedTray071"); Add("StageCard11");
                if(HasActive("TrayAccentInner11")) Add("TrayAccentInner11");
                for(int i=0;HasActive("ControllerEmpty"+i);i++) Add("ControllerEmpty"+i);
                foreach(var item in app.Session.State.controllers) Add("Controller_"+item.instanceId);
                for(int i=0;i<app.Session.State.stage.capacity;i++) { Add("Slot"+i); Add("SlotIndex"+i); }
                foreach(var id in all)
                {
                    var badges=W11Badges(id);
                    Assert.That(badges.Any(b=>b.name=="ColorBadge11_"+id),Is.True,id+" needs an actual colour badge");
                    roots.AddRange(badges);
                    foreach(var badge in badges)
                    {
                        // Procedural shape has no texture cutouts. Test its emitted triangles, not its enclosing rectangle.
                        var mesh=badge.GetComponent<Graphic>().canvasRenderer.GetMesh();
                        var p=mesh.vertices.Select(v=>RectTransformUtility.WorldToScreenPoint(null,badge.TransformPoint(v))).ToArray();
                        var indices=mesh.triangles;
                        Assert.That(indices.Length,Is.GreaterThan(0),badge.name);
                        for(int n=0;n<indices.Length;n+=3)
                        {
                            var tri=new[]{p[indices[n]],p[indices[n+1]],p[indices[n+2]]};
                            if(Mathf.Abs((tri[1].x-tri[0].x)*(tri[2].y-tri[0].y)-(tri[1].y-tri[0].y)*(tri[2].x-tri[0].x))<.0001f)continue;
                            foreach(var other in hulls)Assert.That(TouchesInkW1(other.Value,tri),Is.False,other.Key+" / "+badge.name);
                        }
                    }
                }
                for(int i=0;i<locked.Length;i++)
                {
                    string id=locked[i]; var hull=hulls[id];
                    var lip=FindActive<RectTransform>("SlotTray073_"+i);
                    Assert.That(hull.Min(p=>p.y)-V06ScreenRect(lip).yMax,Is.GreaterThanOrEqualTo(6*app.canvas.scaleFactor),id+" front lip");
                    roots.Add(lip); Add("LockMark"+i); Add("LockedGrip_"+id);
                }
                // Labels attached to a die and its selection ring remain drawn in both images (§5 D02).
                var graphics=roots.SelectMany(r=>r.GetComponentsInChildren<Graphic>(false)).Distinct().Where(Painted114).ToArray();
                Assert.That(roots.All(r=>r.GetComponentsInChildren<Graphic>(false).Any(Painted114)),Is.True,"Every named UI group must be drawn");
                string dir=Path.Combine(DiceWindowFolder114(),"w1-locked");
                Directory.CreateDirectory(dir);
                Color32[] on,off,restored;
                float previousScale=Time.timeScale;
                try
                {
                    // URP drives the felt's light sweep from Time.time. Hold its actual phase while
                    // toggling the Canvas, including where MSAA resolves felt at the die silhouette.
                    Time.timeScale=0;
                    yield return new WaitForEndOfFrame();
                    double phase=Time.timeAsDouble;
                    on=FrameW1(dir,"on");
                    foreach(var g in graphics) { var cr=g.canvasRenderer; savedAlpha[cr]=cr.GetAlpha(); cr.SetAlpha(0); }
                    yield return new WaitForEndOfFrame();
                    Assert.That(Time.timeAsDouble,Is.EqualTo(phase),"hidden control must share the rendered phase");
                    off=FrameW1(dir,"off");
                    foreach(var pair in savedAlpha) pair.Key.SetAlpha(pair.Value);
                    yield return new WaitForEndOfFrame();
                    Assert.That(Time.timeAsDouble,Is.EqualTo(phase),"restored control must share the rendered phase");
                    restored=FrameW1(dir,"restored");
                }
                finally {Time.timeScale=previousScale;}
                foreach(var lip in roots.Where(r=>r.name.StartsWith("SlotTray073_",StringComparison.Ordinal)))
                {
                    var bounds=V06ScreenRect(lip); bool changed=false;
                    for(int y=Mathf.CeilToInt(bounds.yMin);!changed&&y<Mathf.FloorToInt(bounds.yMax);y++)
                    for(int x=Mathf.CeilToInt(bounds.xMin);!changed&&x<Mathf.FloorToInt(bounds.xMax);x++)
                    {
                        int at=y*Screen.width+x;
                        changed=Difference114(on[at],off[at])>0&&Difference114(on[at],restored[at])==0;
                    }
                    Assert.That(changed,Is.True,"No stable painted difference at "+lip.name);
                }
                foreach(var pair in hulls)
                {
                    var hull=pair.Value.ToList(); int inside=0,changed=0,unstable=0;
                    int left=Mathf.FloorToInt(hull.Min(p=>p.x)),right=Mathf.CeilToInt(hull.Max(p=>p.x));
                    int bottom=Mathf.FloorToInt(hull.Min(p=>p.y)),top=Mathf.CeilToInt(hull.Max(p=>p.y));
                    for(int y=bottom;y<top;y++)
                    for(int x=left;x<right;x++)
                    {
                        if(!W11Inside(hull,new Vector2(x+.5f,y+.5f)))continue;
                        inside++;int at=y*Screen.width+x;
                        if(Difference114(on[at],restored[at])>0)unstable++;
                        if(Difference114(on[at],off[at])>0)changed++;
                    }
                    TestContext.WriteLine(pair.Key+" hull="+inside+" changed="+changed+" unstable="+unstable);
                    Assert.That(inside,Is.GreaterThan(0),pair.Key);
                    Assert.That(unstable,Is.Zero,pair.Key+" source changed during UI isolation");
                    Assert.That(changed,Is.Zero,pair.Key+" painted UI enters the projected contour");
                }
            }
            finally
            {
                foreach(var pair in savedAlpha)if(pair.Key!=null)pair.Key.SetAlpha(pair.Value);
                SettlementField07("colorAssist07",assist);app.Refresh();
            }
        }
    }
}
