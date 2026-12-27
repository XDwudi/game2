using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private class GlyphStroke114
        {
            public int textIndex, line, unicode, inkPixels, inkHeight;
            public RectInt emitted, inspected, ink;
        }

        [Serializable] private class TextAttribution114
        {
            public string path, text, visibility, entityId;
            public int batch = -1, changedWhileRestored;
            public bool truncated;
            public List<string> masks = new List<string>(), laterGraphics = new List<string>();
            public List<GlyphStroke114> characters = new List<GlyphStroke114>();
        }

        private sealed class InkTarget114
        {
            public TextMeshProUGUI text;
            public List<CanvasRenderer> renderers;
            public RectInt bounds;
            public TextAttribution114 evidence;
        }

        private static Camera TextCamera114(Canvas canvas) =>
            canvas.rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.rootCanvas.worldCamera;

        private static Rect Enclose114(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            var lo = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            var hi = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
            return Rect.MinMaxRect(lo.x, lo.y, hi.x, hi.y);
        }

        private static Rect ScreenAabb114(RectTransform rect, Camera camera)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 Point(int index) => RectTransformUtility.WorldToScreenPoint(camera, corners[index]);
            return Enclose114(Point(0), Point(1), Point(2), Point(3));
        }

        // Clip only to enclosures. The real stencil shape, mask padding, alpha and antialiasing
        // are decided by the actual group-off render, not by treating the AABB as opaque ink.
        private static Rect TextClip114(Graphic g, Camera camera, List<string> maskPaths = null)
        {
            var bounds = new Rect(0, 0, Screen.width, Screen.height);
            var maskable = g as MaskableGraphic;
            if (maskable != null && !maskable.maskable) return bounds;
            for (var node = g.transform.parent; node != null; node = node.parent)
            {
                var rect = node.GetComponent<RectMask2D>();
                var stencil = node.GetComponent<Mask>();
                if (rect != null && rect.isActiveAndEnabled)
                {
                    bounds = Intersection114(bounds, ScreenAabb114((RectTransform)node, camera));
                    maskPaths?.Add("RectMask2D " + ScenePath114(node));
                }
                if (stencil != null && stencil.MaskEnabled())
                {
                    var maskGraphic = stencil.graphic;
                    if (maskGraphic != null)
                    {
                        bounds = Intersection114(bounds, ScreenAabb114(maskGraphic.rectTransform, camera));
                        maskPaths?.Add("Mask " + ScenePath114(node));
                    }
                }
                var canvas = node.GetComponent<Canvas>();
                if (canvas != null && canvas.overrideSorting) break;
            }
            return bounds;
        }

        private static RectInt Pixels114(Rect r)
        {
            if (r.width <= 0 || r.height <= 0) return new RectInt();
            int x = Mathf.FloorToInt(r.xMin), y = Mathf.FloorToInt(r.yMin);
            return new RectInt(x, y, Mathf.CeilToInt(r.xMax) - x, Mathf.CeilToInt(r.yMax) - y);
        }

        private static InkTarget114 InkTargetFor114(TextMeshProUGUI t)
        {
            var evidence = new TextAttribution114 {path=ScenePath114(t.transform), text=t.text,
                entityId=t.GetEntityId().ToString(), truncated=t.isTextTruncated};
            var target = new InkTarget114 {text=t, evidence=evidence, renderers=new List<CanvasRenderer> {t.canvasRenderer}};
            foreach (var sub in t.GetComponentsInChildren<TMP_SubMeshUI>(false))
                if (sub.GetComponentInParent<TextMeshProUGUI>() == t) target.renderers.Add(sub.canvasRenderer);

            var camera = TextCamera114(t.canvas);
            var clip = TextClip114(t, camera, evidence.masks);
            var screen = new Rect(0, 0, Screen.width, Screen.height);
            var info = t.textInfo;
            var all = new RectInt();
            for (int i = 0; i < info.characterCount; ++i)
            {
                var ch = info.characterInfo[i];
                if (!ch.isVisible || char.IsWhiteSpace(ch.character)) continue;
                var vertices = info.meshInfo[ch.materialReferenceIndex].vertices;
                Vector2 Point(int offset) => RectTransformUtility.WorldToScreenPoint(camera,
                    t.transform.TransformPoint(vertices[ch.vertexIndex + offset]));
                var quad = Enclose114(Point(0), Point(1), Point(2), Point(3));
                var inspected = Pixels114(Intersection114(quad, clip));
                evidence.characters.Add(new GlyphStroke114 {textIndex=ch.index, unicode=(int)(ch.textElement?.unicode ?? ch.character),
                    line=ch.lineNumber, emitted=Pixels114(quad), inspected=inspected});
                // Group on the entire rendered on-screen quad, before clipping. A conservative
                // one-pixel halo also separates AA on neighbouring pixel boundaries.
                var onScreen = Pixels114(Intersection114(quad, screen));
                if (onScreen.width == 0 || onScreen.height == 0) continue;
                if (all.width == 0) all = onScreen;
                else
                {
                    var lo = Vector2Int.Min(all.min, onScreen.min);
                    var hi = Vector2Int.Max(all.max, onScreen.max);
                    all = new RectInt(lo, hi - lo);
                }
            }
            if (all.width > 0) { all.xMin--; all.yMin--; all.xMax++; all.yMax++; }
            target.bounds = all;
            return target;
        }

        private static void AttributeText114(InkTarget114 target, Color32[] on, Color32[] off, Color32[] restored,
            ResolutionFrame114 frame)
        {
            var t = target.text;
            var e = target.evidence;
            var measured = new GlyphMetric114 {path=e.path,text=e.text,font=t.font.name,fontSize=t.fontSize,
                atlasPointSize=t.font.faceInfo.pointSize,atlasPadding=t.font.atlasPadding};
            bool maskCut = false;
            foreach (var g in e.characters)
            {
                var r = g.inspected;
                if (r != g.emitted) maskCut = true;
                int minX=r.xMax, maxX=r.xMin-1, minY=r.yMax, maxY=r.yMin-1;
                for (int y=r.yMin; y<r.yMax; ++y)
                for (int x=r.xMin; x<r.xMax; ++x)
                {
                    int at=y*frame.width+x;
                    if (Difference114(on[at], restored[at]) >= 22) ++e.changedWhileRestored;
                    if (Difference114(on[at], off[at]) < 22) continue;
                    ++g.inkPixels;
                    minX=Math.Min(minX,x); maxX=Math.Max(maxX,x);
                    minY=Math.Min(minY,y); maxY=Math.Max(maxY,y);
                }
                if (g.inkPixels == 0) continue;
                g.inkHeight=maxY-minY+1;
                g.ink=new RectInt(minX,minY,maxX-minX+1,g.inkHeight);
                ++measured.visibleGlyphs;
            }
            foreach (var line in e.characters.Where(g => g.inkPixels > 0).GroupBy(g => g.line).OrderBy(group => group.Key))
                measured.lineInkHeights.Add(line.Max(g => g.ink.yMax) - line.Min(g => g.ink.yMin));

            if (e.changedWhileRestored > 0)
            {
                e.visibility="unstable-pair";
                frame.issues.Add("RES02 unstable text attribution " + e.path + "; compare the all-on frames");
            }
            else if (measured.visibleGlyphs == 0) e.visibility="no-own-ink-at-threshold";
            else if (e.truncated || measured.visibleGlyphs < e.characters.Count) e.visibility="partial-character-coverage";
            else if (maskCut || e.laterGraphics.Count > 0) e.visibility="all-characters-contribute-check-overlap";
            else e.visibility="all-characters-contribute-no-obstruction";
            if (measured.visibleGlyphs == 0) return;
            measured.inkHeight=measured.lineInkHeights.Min();
            frame.glyphs.Add(measured);
            if (measured.inkHeight < 13)
                frame.issues.Add("RES02 " + e.path + " shortest visible line ink " + measured.inkHeight + "px");
        }

        private static Color32[] GrabTextPixels114(string file = null)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                if (file != null) System.IO.File.WriteAllBytes(file,texture.EncodeToPNG());
                return texture.GetPixels32();
            }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        private IEnumerator IsolateText114(TextMeshProUGUI[] texts, Transform visualRoot, ResolutionFrame114 frame, string pairedDirectory = null)
        {
            var batches = new List<List<InkTarget114>>();
            // Parent geometry and all child font atlases stay in place when the owning renderers are faded.
            Canvas.ForceUpdateCanvases();
            var graphics = visualRoot.GetComponentsInChildren<Graphic>(false).Where(Painted114)
                .Select(g => new {graphic=g, bounds=Pixels114(Intersection114(
                    ScreenAabb114(g.rectTransform, TextCamera114(g.canvas)), TextClip114(g, TextCamera114(g.canvas))))}).ToArray();
            foreach (var t in texts.Where(t => t != null && !string.IsNullOrWhiteSpace(t.text)))
            {
                t.ForceMeshUpdate();
                var target=InkTargetFor114(t);
                frame.textAttribution.Add(target.evidence);
                if (!target.evidence.characters.Any(g => g.inspected.width > 0 && g.inspected.height > 0))
                {
                    target.evidence.visibility="outside-viewport-or-no-rendered-characters";
                    continue;
                }
                foreach (var layer in graphics)
                {
                    var g = layer.graphic;
                    if (g.depth <= t.depth || target.renderers.Contains(g.canvasRenderer) ||
                        !target.bounds.Overlaps(layer.bounds)) continue;
                    if (target.evidence.characters.Any(c => c.inspected.Overlaps(layer.bounds)))
                        target.evidence.laterGraphics.Add(ScenePath114(g.transform));
                }
                var batch = batches.FirstOrDefault(group => group.All(other => !other.bounds.Overlaps(target.bounds)));
                if (batch == null) { batch = new List<InkTarget114>(); batches.Add(batch); }
                target.evidence.batch = batches.IndexOf(batch);
                batch.Add(target);
            }
            frame.textBatchCount=batches.Count;
            bool pairs=pairedDirectory!=null || (Environment.GetEnvironmentVariable("V114_RES_GLYPH_PAIRS") ?? "")
                .Split(',').Contains(frame.page);
            string pairDir=pairedDirectory ?? System.IO.Path.Combine(ResolutionDir114,"glyph-pairs");
            if (pairs) System.IO.Directory.CreateDirectory(pairDir);
            string Pair(string suffix) => !pairs ? null : System.IO.Path.Combine(pairDir,frame.page+"-"+suffix+".png");
            yield return new WaitForEndOfFrame();
            var on=GrabTextPixels114(Pair("on"));
            foreach (var batch in batches)
            {
                var colors = batch.SelectMany(target => target.renderers).Distinct()
                    .ToDictionary(renderer => renderer, renderer => renderer.GetColor());
                Color32[] off;
                try
                {
                    foreach (var renderer in colors.Keys) renderer.SetAlpha(0);
                    yield return new WaitForEndOfFrame();
                    if (colors.Keys.Any(renderer => renderer == null || renderer.GetAlpha() > .001f))
                        frame.issues.Add("RES02 batch alpha changed during isolated capture");
                    off=GrabTextPixels114(Pair(batch[0].evidence.batch+"-off"));
                }
                finally
                {
                    foreach (var pair in colors) if (pair.Key != null) pair.Key.SetColor(pair.Value);
                }
                yield return new WaitForEndOfFrame();
                var restored=GrabTextPixels114(Pair(batch[0].evidence.batch+"-restored"));
                foreach (var target in batch) AttributeText114(target,on,off,restored,frame);
                on=restored;
            }
            if(frame.page=="07-dice")
            {
                for(int row=1;row<=6;row++)
                {
                    var value=frame.textAttribution.SingleOrDefault(t=>t.path.EndsWith("/FaceProbabilities/Viewport/Content/ProbabilityValue"+row));
                    if(value==null||value.truncated||value.characters.Count==0||value.characters.Any(c=>c.inkPixels==0))
                        frame.issues.Add("RES02 incomplete printed probability, row "+row);
                }
            }
        }

        private void CheckCommercialInk114(ResolutionFrame114 frame)
        {
            if(frame.page=="10-shop")
            {
                // These descriptions were visible in the signed common shop at 720p before reflow.
                // p1.1.5 (TEST_CHANGES T-036): the list was the shop's two upgrades (full_house, all_red), I08, O04 and O08; its
                // other item, I07, has a two-line description that its 720p row does not show whole, by design. The three new
                // cards changed the upgrade draws (all_red is gone, straight came in), so the two upgrades are taken from the
                // shop itself (as many as shop.upgradeOffers); I08, O04 and O08 are still this shop's.
                var upgrades=app.Session.State.shop.offers.Where(o=>string.IsNullOrEmpty(o.groupId)&&(o.category=="hand_upgrade"||o.category=="color_upgrade")).ToArray();
                if(upgrades.Length!=app.Config.shop.upgradeOffers)frame.issues.Add("RES02 the common shop has "+upgrades.Length+" upgrades, expected "+app.Config.shop.upgradeOffers);
                foreach(var offer in upgrades.Concat(new[]{"I08","O04","O08"}.Select(id=>app.Session.State.shop.offers.Single(o=>o.contentId==id))))
                {
                    string id=offer.contentId;
                    string path="HUD/Screen/"+GameApp.ShopZoneOf117(offer.category)+"/Product_"+offer.offerId+"/ShortText11";
                    var label=frame.textAttribution.SingleOrDefault(t=>t.path==path);
                    if(label==null||label.truncated||label.characters.Count==0||label.characters.Any(c=>c.inkPixels==0))
                        frame.issues.Add("RES02 missing or incomplete shop description "+id+" "+path);
                }
            }
            if(frame.page!="12-custom")return;
            foreach(var choice in app.Session.CustomDieUpgradeOptions())
            {
                string id=choice.upgradeId;
                var tile=FindActive<RectTransform>("CustomBuy"+id);
                var face=V06ScreenRect((RectTransform)tile.Find("Face"));
                float inset=4*frame.scale;
                var space=Rect.MinMaxRect(face.xMin+inset,face.yMin+inset,face.xMax-inset,face.yMax-inset);
                var select=tile.Find("Selection114");
                if(select!=null&&select.gameObject.activeInHierarchy)
                {
                    Rect Strip(string side)=>V06ScreenRect((RectTransform)select.Find(side));
                    space=Intersection114(space,Rect.MinMaxRect(Strip("Left").xMax,Strip("Bottom").yMax,
                        Strip("Right").xMin,Strip("Top").yMin));
                }
                var min=new Vector2Int(Mathf.CeilToInt(space.xMin),Mathf.CeilToInt(space.yMin));
                var max=new Vector2Int(Mathf.FloorToInt(space.xMax),Mathf.FloorToInt(space.yMax));
                var inside=new RectInt(min,max-min);
                var drawn=new List<RectInt>();
                foreach(string role in new[]{"CustomName","CustomPrice","CustomNote","CustomShort"})
                {
                    string path=ScenePath114(tile)+"/"+role+id;
                    // V1.1.8 (DEEP_PAGES 2): the note is the reason an upgrade cannot be bought; one that can be bought has none.
                    if(role=="CustomNote"&&!(tile.Find(role+id) is Transform note&&note.gameObject.activeInHierarchy))
                    {
                        if(app.Session.CustomDieUpgradeOptions().Single(o=>o.upgradeId==id).error!=null)frame.issues.Add("RES02 no reason on an upgrade that cannot be bought "+path);
                        continue;
                    }
                    var label=frame.textAttribution.SingleOrDefault(t=>t.path==path);
                    if(label==null||label.truncated||label.characters.Count==0||label.characters.Any(c=>c.inkPixels==0))
                    {frame.issues.Add("RES02 incomplete upgrade-grid label "+path);continue;}
                    var ink=label.characters.Select(c=>c.ink).ToArray();
                    if(ink.Any(b=>b.xMin<inside.xMin||b.yMin<inside.yMin||b.xMax>inside.xMax||b.yMax>inside.yMax))
                        frame.issues.Add("RES02 upgrade text enters tile frame "+path);
                    if(ink.Any(b=>drawn.Any(other=>b.Overlaps(other))))
                        frame.issues.Add("RES02 upgrade labels overlap "+path);
                    int count=label.characters.Select(c=>c.line).Distinct().Count();
                    if(count>(role=="CustomShort"?2:1))frame.issues.Add("RES02 surplus upgrade label lines "+path+" "+count);
                    drawn.AddRange(ink);
                }
            }
        }

        [UnityTest] public IEnumerator PLAY_V114_RES02_AttributionPreservesOccludedAndClippedLabels()
        {
            var root=UiKit.Rect(app.canvas.transform,"AttributionFixture114",20,20,860,420);
            try
            {
                root.SetAsLastSibling();
                UiKit.Box(root,"Background",0,0,860,420,Color.black);
                TextMeshProUGUI Label(Transform where,string name,string word,float y) =>
                    UiKit.Text(where,name,word,0,y,320,68,32,Color.white,TextAlignmentOptions.MidlineLeft);
                var lower=Label(root,"Covered","相同文字",12);
                UiKit.Box(root,"OpaqueCover",0,10,350,80,Color.black);
                var upper=Label(root,"Front","相同文字",12);
                var stencil=UiKit.Box(root,"Stencil",0,100,68,70,Color.white);
                stencil.gameObject.AddComponent<Mask>().showMaskGraphic=false;
                var clipped=Label(stencil,"PartlyStencil","甲　　　乙",0);
                var rect=UiKit.Rect(root,"Rectangle",0,200,68,70);
                rect.gameObject.AddComponent<RectMask2D>();
                var clippedRect=Label(rect,"PartlyRect","甲　　　乙",0);
                var dot=UiKit.Text(root,"SmallDot","·",450,200,100,64,20,Color.white);
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                var frame=new ResolutionFrame114 {page="attribution-fixture",width=Screen.width,height=Screen.height};
                yield return IsolateText114(new[]{lower,upper,clipped,clippedRect,dot},root,frame);
                TextAttribution114 Find(TextMeshProUGUI t) => frame.textAttribution.Single(e=>e.entityId==t.GetEntityId().ToString());
                Assert.That(Find(upper).batch,Is.Not.EqualTo(Find(lower).batch));
                Assert.That(Find(lower).visibility,Is.EqualTo("no-own-ink-at-threshold"));
                Assert.That(Find(upper).visibility,Is.EqualTo("all-characters-contribute-no-obstruction"));
                foreach (var t in new[]{clipped,clippedRect})
                {
                    Assert.That(Find(t).visibility,Is.EqualTo("partial-character-coverage"));
                    Assert.That(Find(t).characters.Count(g=>g.inkPixels>0),Is.EqualTo(1));
                }
                Assert.That(frame.glyphs.Any(g=>g.path==Find(dot).path&&g.inkHeight>0),Is.True);
                if (Screen.width==1280 && Screen.height==720)
                    Assert.That(frame.issues.Any(item=>item.StartsWith("RES02 "+Find(dot).path+" shortest")),Is.True);
                Assert.That(frame.issues.Any(item=>item.Contains("unstable")||item.Contains("alpha changed")),Is.False);
            }
            finally {UnityEngine.Object.Destroy(root.gameObject);}
        }
    }
}
