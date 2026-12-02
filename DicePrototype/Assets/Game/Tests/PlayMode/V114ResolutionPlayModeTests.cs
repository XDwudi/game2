using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private class GlyphMetric114
        {
            public string path, text, font;
            public float fontSize, atlasPointSize, atlasPadding;
            public int visibleGlyphs, inkHeight;
            public List<int> lineInkHeights=new List<int>();
        }
        [Serializable] private class ImageMetric114
        {
            public string path, texture, sprite, format, assetGuid, assetPath, spriteGuid, textureKind;
            public int textureWidth, textureHeight, mipCount;
            public bool sliced, preserveAspect;
            public long runtimeBytes;
            public float downsample, upsample;
        }
        [Serializable] private class EdgeMetric114
        {
            public string path;
            public int x,y, transition;
            public int lane,bandStart,bandEnd;
            public float[] luminance, withoutSurface, withoutForeground;
            public int[] foregroundDifference;
            public int measurementVersion = 2;
            public int lighteningWidth = -1, lighteningStart = -1, lighteningEnd = -1;
            public int darkeningWidth = -1, darkeningStart = -1, darkeningEnd = -1;
            public List<int> excludedSteps = new List<int>();
        }
        [Serializable] private class OutlineSample114
        {
            public string dieId, ink, onSha, offSha, restoredSha, blackSha, whiteSha, colorSpace;
            public int coverageVersion=2, invalidControlPixels;
            public int x, y, width, height, threshold=18, unstablePixels;
            public float centerX,centerY,hitXMin;
            public int[] screenRows, lineWidths;
            public float[] coverageWidths;
        }
        [Serializable] private class ResolutionFrame114
        {
            public string page, unity, config, theme, screenshotSha256;
            public bool reducedMotion;
            public int width,height;
            public Rect safe,design;
            public float scale;
            public float diePixels, dieDesign, outlinePixels, outlineDesign;
            public float legacyOutlinePixels, legacyOutlineDesign;
            public OutlineSample114 outlineSample;
            public int checkedMargins;
            public List<string> issues=new List<string>(),hits=new List<string>();
            public List<GlyphMetric114> glyphs=new List<GlyphMetric114>();
            public int textBatchCount;
            public List<GlyphMetric114> legacyGlyphs=new List<GlyphMetric114>();
            public List<string> legacyTextIssues=new List<string>();
            public List<TextAttribution114> textAttribution=new List<TextAttribution114>();
            public List<ImageMetric114> images=new List<ImageMetric114>();
            public List<EdgeMetric114> edges=new List<EdgeMetric114>();
        }
        private string ResolutionDir114
        {
            get
            {
                string shared=Environment.GetEnvironmentVariable("V114_RES_DIR");
                return string.IsNullOrEmpty(shared) ? Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","artifacts","cache","v114","resolution","suite",Screen.width+"x"+Screen.height)) : Path.GetFullPath(shared);
            }
        }
        private static string ScenePath114(Transform item)
        {
            var parts=new Stack<string>();
            for(var node=item;node!=null;node=node.parent)parts.Push(node.name);
            return string.Join("/",parts);
        }

        private static Rect Intersection114(Rect a,Rect b) =>
            Rect.MinMaxRect(Mathf.Max(a.xMin,b.xMin),Mathf.Max(a.yMin,b.yMin),Mathf.Max(Mathf.Max(a.xMin,b.xMin),Mathf.Min(a.xMax,b.xMax)),Mathf.Max(Mathf.Max(a.yMin,b.yMin),Mathf.Min(a.yMax,b.yMax)));

        private static Rect Visible114(Graphic graphic)
        {
            Rect r=Intersection114(V06ScreenRect(graphic.rectTransform),new Rect(0,0,Screen.width,Screen.height));
            foreach (var mask in graphic.GetComponentsInParent<RectMask2D>()) r=Intersection114(r,V06ScreenRect((RectTransform)mask.transform));
            return r;
        }

        private static bool Painted114(Graphic graphic) =>
            graphic.enabled && graphic.gameObject.activeInHierarchy && !graphic.canvasRenderer.cull && graphic.canvasRenderer.GetInheritedAlpha()*graphic.color.a>.05f;

        private static int Difference114(Color32 a,Color32 b) =>
            Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));

        private static float Luma114(Color32 c) => .2126f*c.r+.7152f*c.g+.0722f*c.b;

        // Measure the vertical union of changed final-frame pixels per visible TMP line. A line containing
        // only a short character or a symbol is retained for review. Line spacing and SDF padding add no ink.
        private void MeasureText114(TextMeshProUGUI t,Color32[] original,Color32[] empty,ResolutionFrame114 frame)
        {
            if (string.IsNullOrWhiteSpace(t.text)) return;
            var r=Visible114(t);
            if (r.width<1||r.height<1) return;
            var result=new GlyphMetric114{path=ScenePath114(t.transform),text=t.text,font=t.font.name,fontSize=t.fontSize,atlasPointSize=t.font.faceInfo.pointSize,atlasPadding=t.font.atlasPadding};
            t.ForceMeshUpdate();
            var info=t.textInfo;
            var lower=Enumerable.Repeat(frame.height,info.lineCount).ToArray();
            var upper=Enumerable.Repeat(-1,info.lineCount).ToArray();
            for (int i=0;i<info.characterCount;++i)
            {
                var ch=info.characterInfo[i];
                if(!ch.isVisible||char.IsWhiteSpace(ch.character)) continue;
                var lo=t.transform.TransformPoint(ch.bottomLeft);var hi=t.transform.TransformPoint(ch.topRight);
                int x0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(Mathf.Min(lo.x,hi.x),r.xMin)),0,frame.width);
                int x1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(Mathf.Max(lo.x,hi.x),r.xMax)),0,frame.width);
                int y0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Max(Mathf.Min(lo.y,hi.y),r.yMin)),0,frame.height);
                int y1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Min(Mathf.Max(lo.y,hi.y),r.yMax)),0,frame.height);
                int first=y1,last=y0-1;
                for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++)
                {
                    int k=y*frame.width+x;
                    if(Difference114(original[k],empty[k])<22) continue;
                    first=Math.Min(first,y);last=Math.Max(last,y);
                }
                if(last<first)continue;
                result.visibleGlyphs++;
                lower[ch.lineNumber]=Math.Min(lower[ch.lineNumber],first);
                upper[ch.lineNumber]=Math.Max(upper[ch.lineNumber],last);
            }
            if(result.visibleGlyphs==0)return;
            for(int line=0;line<info.lineCount;line++)
                if(upper[line]>=lower[line])result.lineInkHeights.Add(upper[line]-lower[line]+1);
            result.inkHeight=result.lineInkHeights.Min();
            frame.glyphs.Add(result);
            if(result.inkHeight<13)frame.issues.Add("RES02 "+result.path+" shortest visible line ink "+result.inkHeight+"px");
        }

        private void MeasureImages114(ResolutionFrame114 frame,Transform visualRoot)
        {
            foreach (var image in visualRoot.GetComponentsInChildren<Image>(false))
            {
                if(!Painted114(image)||image.sprite==null)continue;
                var visible=Visible114(image);if(visible.width<1||visible.height<1)continue;
                var sprite=image.overrideSprite??image.sprite;
                var rect=V06ScreenRect(image.rectTransform);
                if(rect.width<=0||rect.height<=0)continue;
                var tex=sprite.texture;
                float sx=sprite.rect.width/rect.width,sy=sprite.rect.height/rect.height;
                var sliced=image.type==Image.Type.Sliced;
                if(sliced)
                {
                    // Nine-slice corners aren't stretched with the middle panel. Their sampling ratio comes
                    // from sprite PPU, canvas reference PPU, the instance multiplier and the surface transform.
                    float ratio=image.pixelsPerUnit*image.pixelsPerUnitMultiplier;
                    sx=ratio/Mathf.Abs(image.transform.lossyScale.x);sy=ratio/Mathf.Abs(image.transform.lossyScale.y);
                }
                else if(image.preserveAspect) sx=sy=Mathf.Max(sx,sy);
                float down=Mathf.Max(sx,sy),up=1/Mathf.Min(sx,sy);
                var m=new ImageMetric114{path=ScenePath114(image.transform),sprite=sprite.name,texture=tex.name,textureWidth=tex.width,textureHeight=tex.height,mipCount=tex.mipmapCount,format=tex.format.ToString(),runtimeBytes=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex),sliced=sliced,preserveAspect=image.preserveAspect,downsample=down,upsample=up};
                MeasureAsset114(m, tex, sprite);
                frame.images.Add(m);
                if(down>2.001f&&tex.mipmapCount<=1) frame.issues.Add("RES05 downsample "+m.path);
                if(up>1.251f)frame.issues.Add("RES05 upscale "+m.path);
            }
            foreach(var image in visualRoot.GetComponentsInChildren<RawImage>(false))
            {
                if(!Painted114(image)||image.texture==null)continue;
                var rect=V06ScreenRect(image.rectTransform);
                ExternalTexture114(frame,ScenePath114(image.transform),image.texture,
                    rect.width/Mathf.Max(.001f,Mathf.Abs(image.uvRect.width)),rect.height/Mathf.Max(.001f,Mathf.Abs(image.uvRect.height)));
            }
            if(frame.page=="14-illustrations")return;
            var felt=GameObject.Find("Art07Felt")?.GetComponent<Renderer>();
            if(felt==null||!felt.enabled||felt.sharedMaterial==null)return;
            var props=new MaterialPropertyBlock();felt.GetPropertyBlock(props);
            var texture=props.GetTexture("_TableMap")??felt.sharedMaterial.GetTexture("_TableMap");
            if(texture==null)return;
            float fit=Mathf.Min((float)frame.width/texture.width,(float)frame.height/texture.height);
            float w=texture.width*fit,h=texture.height*fit;
            ExternalTexture114(frame,"Art07Felt/_TableMap",texture,w,h);
            if(props.GetFloat("_ShowMenuTray17")>.5f)
            {
                var tray=props.GetTexture("_MenuTray17");
                if(tray!=null)ExternalTexture114(frame,"Art07Felt/_MenuTray17",tray,w*1060/1920,h*552/1080);
            }
        }

        private static void MeasureAsset114(ImageMetric114 metric, Texture texture, Sprite sprite)
        {
            metric.textureKind = texture is RenderTexture ? "render-texture" : "texture";
#if UNITY_EDITOR
            if (UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture, out string assetGuid, out long _))
            {
                metric.assetGuid = assetGuid;
                metric.assetPath = UnityEditor.AssetDatabase.GetAssetPath(texture);
            }
            if (sprite != null && UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string spriteGuid, out long _))
                metric.spriteGuid = spriteGuid;
#endif
        }

        private static void ExternalTexture114(ResolutionFrame114 frame,string path,Texture texture,float width,float height)
        {
            if(width<=0||height<=0)return;
            float sx=texture.width/width,sy=texture.height/height;
            var m=new ImageMetric114{path=path,texture=texture.name,sprite="",format=texture.graphicsFormat.ToString(),
                textureWidth=texture.width,textureHeight=texture.height,mipCount=texture.mipmapCount,
                runtimeBytes=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture),downsample=Mathf.Max(sx,sy),upsample=1/Mathf.Min(sx,sy)};
            MeasureAsset114(m, texture, null);
            frame.images.Add(m);
            if(m.downsample>2.001f&&m.mipCount<=1)frame.issues.Add("RES05 downsample "+path);
            if(m.upsample>1.251f)frame.issues.Add("RES05 upscale "+path);
        }

        // An ink edge is a single rise from dark to light. A second dark trough marks a
        // different stroke. Looking ahead for the maximum over both counts double ink as blur.
        private static int InkBand114(float[] profile, float[] without, out int bandStart, out int bandEnd)
        {
            bandStart = bandEnd = -1;
            int width = -1;
            for (int i = 0; i < profile.Length - 1;)
            {
                int low = i, peak = i;
                int next = i + 1;
                while (next < profile.Length && profile[next] >= profile[peak] - 3)
                {
                    if (profile[next] < profile[low] && peak == low) low = peak = next;
                    else if (profile[next] > profile[peak]) peak = next;
                    next++;
                }
                float contrast = profile[peak] - profile[low];
                // Edges still present at the same contrast with this image hidden belong to a
                // different graphic. Composited contrast and the raw control are both retained.
                if (contrast >= 45 && contrast - (without[peak] - without[low]) >= 10)
                {
                    float start = profile[low] + .15f * contrast, end = profile[low] + .85f * contrast;
                    int first = low + 1, last = peak;
                    while (first < peak && profile[first] <= start) first++;
                    while (last > first && profile[last - 1] >= end) last--;
                    if (last - first > width)
                    {
                        width = last - first;
                        bandStart = low; bandEnd = peak;
                    }
                }
                i = next;
            }
            return width;
        }

        private static bool FlatInk114(float[] values, int first)
        {
            if (first < 0 || first+2 >= values.Length) return false;
            float a=values[first], b=values[first+1], c=values[first+2];
            return Mathf.Max(a,Mathf.Max(b,c))-Mathf.Min(a,Mathf.Min(b,c)) <= 3;
        }

        private static void MeasureInkSides114(EdgeMetric114 edge)
        {
            float[] on=edge.luminance, hidden=edge.withoutSurface, clear=edge.withoutForeground;
            void Side(int first, int end, bool reverse, ref int best, ref int start, ref int finish)
            {
                int count=end-first;
                if (count < 2) return;
                var profile=new float[count]; var background=new float[count];
                for (int n=0;n<count;n++)
                {
                    int x=reverse ? end-1-n : first+n;
                    profile[n]=on[x]; background[n]=hidden[x];
                }
                int width=InkBand114(profile,background,out int low,out int peak);
                if (width <= best) return;
                best=width;
                start=reverse ? end-1-peak : first+low;
                finish=reverse ? end-1-low : first+peak;
            }
            // Separate the two flanks of a colour band. Do not join a long flat fill to an
            // independent high-contrast step that still occurs with the measured surface hidden.
            // A spatial step that disappears when later graphics are cleared belongs to them.
            // A uniform dimming overlay can still preserve the actual surface's edge and gradient.
            int begin=0;
            for (int i=1;i<=on.Length;i++)
            {
                if (i<on.Length)
                {
                    float delta=on[i]-on[i-1];
                    float direction=delta>=0 ? 1 : -1;
                    bool shared=direction*(hidden[i]-hidden[i-1])>=45 && (FlatInk114(on,i-3)||FlatInk114(on,i));
                    bool changed=edge.foregroundDifference[i]>3 || edge.foregroundDifference[i-1]>3;
                    bool foreground=changed && direction*(clear[i]-clear[i-1])<=3;
                    if (Mathf.Abs(delta)<=3 || (!shared && !foreground)) continue;
                    edge.excludedSteps.Add(i);
                }
                Side(begin,i,false,ref edge.lighteningWidth,ref edge.lighteningStart,ref edge.lighteningEnd);
                Side(begin,i,true,ref edge.darkeningWidth,ref edge.darkeningStart,ref edge.darkeningEnd);
                begin=i;
            }
            bool lighter=edge.lighteningWidth>=edge.darkeningWidth;
            edge.transition=lighter?edge.lighteningWidth:edge.darkeningWidth;
            edge.bandStart=lighter?edge.lighteningStart:edge.darkeningStart;
            edge.bandEnd=lighter?edge.lighteningEnd:edge.darkeningEnd;
        }

        private static EdgeMetric114 Edge114(ResolutionFrame114 frame, Image surface, string path, int lane,
            Color32[] pixels, Texture2D control, Texture2D withoutForeground)
        {
            Rect rect = V06ScreenRect(surface.rectTransform);
            Rect visible = Visible114(surface);
            int x = Mathf.RoundToInt(rect.xMin);
            int y = Mathf.RoundToInt(Mathf.Lerp(rect.yMin, rect.yMax, lane / 4f));
            // A cropped left edge cannot be attributed to this surface's left frame.
            if (x < 0 || y < 0 || x >= frame.width || y >= frame.height ||
                x < visible.xMin - 1 || y < visible.yMin || y >= visible.yMax) return null;
            var sprite = surface.overrideSprite ?? surface.sprite;
            int count;
            if (SolidKeyline114(surface))
            {
                // The physical strip is itself the renderer. Sample both adjacent surfaces when
                // it is switched off, including the pixels immediately outside its rectangle.
                x = Mathf.Max(0,Mathf.FloorToInt(rect.xMin)-5);
                count = Mathf.Min(frame.width-x,Mathf.CeilToInt(rect.xMax)+5-x);
            }
            else
            {
                float ratio = surface.pixelsPerUnit * surface.pixelsPerUnitMultiplier;
                float borderPixels = sprite.border.x / ratio * Mathf.Abs(surface.transform.lossyScale.x);
                count = Mathf.Min(frame.width-x,Mathf.CeilToInt(visible.xMax)-x,
                    Mathf.CeilToInt(Mathf.Min(rect.width*.4f,borderPixels+2)));
            }
            if (count < 4) return null;
            var record = new EdgeMetric114 {path = path, x = x, y = y, lane = lane,
                luminance = new float[count], withoutSurface = new float[count],
                withoutForeground = new float[count], foregroundDifference = new int[count]};
            var hidden = control.GetPixels(x, y, count, 1);
            var clear = withoutForeground.GetPixels(x, y, count, 1);
            for (int i = 0; i < count; i++)
            {
                record.luminance[i] = Luma114(pixels[y * frame.width + x + i]);
                record.withoutSurface[i] = Luma114((Color32)hidden[i]);
                record.withoutForeground[i] = Luma114((Color32)clear[i]);
                record.foregroundDifference[i] = Difference114(pixels[y*frame.width+x+i], (Color32)clear[i]);
            }
            MeasureInkSides114(record);
            return record;
        }

        private static bool SolidKeyline114(Image image)
        {
            if (image.sprite!=null || image.name!="Left") return false;
            var edge=image.transform.parent;
            return edge!=null && (edge.name=="ShelfKeyline114" || (edge.name=="Frame" && edge.parent?.name=="Dialog"));
        }

        private IEnumerator MeasureEdges114(ResolutionFrame114 frame, Transform visualRoot, Color32[] original)
        {
            var graphics=visualRoot.GetComponentsInChildren<Graphic>(false).Where(Painted114).ToArray();
            var targets = visualRoot.GetComponentsInChildren<Image>(false)
                .Where(i => Painted114(i) && (SolidKeyline114(i) ||
                    i.sprite != null && i.type == Image.Type.Sliced && Visible114(i).width > 65 * frame.scale))
                .Select(i => new {image = i, owner = i.GetComponentInParent<Button>()})
                .Where(p => p.owner == null || p.owner.targetGraphic == p.image)
                // The receipt sheet consumes clicks to finish its reveal. Its painted border is
                // the panel; the independent Details/Continue controls supply the button edges.
                .GroupBy(p => p.owner == null || (p.owner.name=="Rewards" && p.owner.transform==p.image.transform) ? "panel" : p.owner.name.StartsWith("Controller_") ||
                    p.owner.name.StartsWith("Offer_") ? "card" : "button").ToArray();
            foreach (var group in targets)
            {
                bool measured = false;
                // Foreground dialog first, then stable hierarchy order. Never replace a measured,
                // blurry edge with a sharper candidate. Keep all sampled lanes, including misses.
                foreach (var target in group.OrderByDescending(p => ScenePath114(p.image.transform).Contains("/ModalLayer/"))
                    .ThenBy(p=>SolidKeyline114(p.image)))
                {
                    var image = target.image;
                    string path = group.Key + "/" + ScenePath114(image.transform);
                    var renderer = image.canvasRenderer;
                    float alpha = renderer.GetAlpha();
                    Rect visible=Visible114(image);
                    var foreground=graphics.Where(g=>g!=image && g.canvas!=null && g.canvas.rootCanvas==image.canvas.rootCanvas &&
                            g.depth>image.depth && Visible114(g).Overlaps(visible))
                        .Select(g=>g.canvasRenderer).Distinct().ToDictionary(r=>r,r=>r.GetColor());
                    Texture2D control = null, withoutForeground = null;
                    try
                    {
                        renderer.SetAlpha(0);
                        yield return new WaitForEndOfFrame();
                        control = ScreenCapture.CaptureScreenshotAsTexture();
                        renderer.SetAlpha(alpha);
                        foreach (var layer in foreground.Keys) layer.SetAlpha(0);
                        yield return new WaitForEndOfFrame();
                        Assert.That(foreground.Keys.All(layer=>layer!=null && layer.GetAlpha()<=.001f),Is.True,
                            path+" foreground changed during the isolated capture");
                        withoutForeground = ScreenCapture.CaptureScreenshotAsTexture();
                        foreach (int lane in new[]{2, 1, 3})
                        {
                            var edge = Edge114(frame, image, path, lane, original, control, withoutForeground);
                            if (edge == null) continue;
                            frame.edges.Add(edge);
                            if (edge.transition < 0) continue;
                            measured = true;
                            if (edge.transition > 2) frame.issues.Add("RES06 " + path + " lane " + lane +
                                " transition " + edge.transition + "px");
                        }
                    }
                    finally
                    {
                        foreach (var layer in foreground) if (layer.Key!=null) layer.Key.SetColor(layer.Value);
                        if (withoutForeground != null) UnityEngine.Object.Destroy(withoutForeground);
                        if (control != null) UnityEngine.Object.Destroy(control);
                        if (renderer != null) renderer.SetAlpha(alpha);
                    }
                    if (measured) break;
                }
                if (!measured) frame.issues.Add("RES06 no attributable ink edge for " + group.Key);
            }
        }

        [Test]
        public void PLAY_V114_RES06_SeparateInkBandsAndRejectAnOccludingGraphic()
        {
            float[] trim = {39,2,53,58,58,56,2,76,76};
            Assert.That(InkBand114(trim, new float[trim.Length], out _, out _), Is.Zero, "two sharp lines");
            float[] blur = {0,0,20,40,60,80,100,100};
            Assert.That(InkBand114(blur, new float[blur.Length], out _, out _), Is.EqualTo(4), "one blurred edge");
            Assert.That(InkBand114(blur, blur, out _, out _), Is.EqualTo(-1), "ink belongs to another graphic");
            float[] flat = {15,19,23,25,26,26,26};
            Assert.That(InkBand114(flat, new float[flat.Length], out _, out _), Is.EqualTo(-1), "no qualifying ink");
        }

        [Test]
        public void PLAY_V114_RES06_BothInkFlanksRequireTheSameVisibleSurface()
        {
            EdgeMetric114 Measure(float[] on, float[] hidden, float[] clear=null)
            {
                clear=clear??on;
                var e=new EdgeMetric114 {luminance=on,withoutSurface=hidden,withoutForeground=clear,
                    foregroundDifference=on.Zip(clear,(a,b)=>Mathf.RoundToInt(Mathf.Abs(a-b))).ToArray()};
                MeasureInkSides114(e);return e;
            }
            float[] band={200,140,20,0,0,20,40,60,80,100,100};
            var two=Measure(band,new float[band.Length]);
            Assert.That(two.darkeningWidth,Is.EqualTo(1));
            Assert.That(two.lighteningWidth,Is.EqualTo(4));
            Assert.That(two.transition,Is.EqualTo(4),"retain the blurrier flank");
            var reverse=Measure(band.Reverse().ToArray(),new float[band.Length]);
            Assert.That(reverse.darkeningWidth,Is.EqualTo(4));
            Assert.That(reverse.lighteningWidth,Is.EqualTo(1));
            Assert.That(Measure(band,band).transition,Is.EqualTo(-1),"composited edge belongs to the background");
            // Real 720p shop button, rounded from the saved pixel profiles. The later light
            // jump occurs with the button hidden and must not lengthen its earlier one-pixel rim.
            float[] shop={58,1,43,47,47,47,47,47,47,47,47,237,238,238,238,238};
            float[] hidden={58,58,58,58,58,58,58,58,58,58,58,237,238,238,238,238};
            Assert.That(Measure(shop,hidden).transition,Is.Zero);
            float[] onlyOverlay={180,155,130,105,80,55};
            float[] flat=Enumerable.Repeat(180f,onlyOverlay.Length).ToArray();
            Assert.That(Measure(onlyOverlay,new float[onlyOverlay.Length],flat).transition,Is.EqualTo(-1));
            float[] realBlur={0,20,40,55,55,55,65,80,100};
            Assert.That(Measure(realBlur,new float[realBlur.Length]).transition,Is.GreaterThan(2),
                "a real soft surface edge with a plateau remains a finding");
            float[] dimmed=band.Select(v=>v*.75f).ToArray();
            Assert.That(Measure(dimmed,new float[band.Length],band).transition,Is.GreaterThan(2),
                "a uniform overlay still preserves the surface's soft flank");
        }

        private void Margin114(ResolutionFrame114 frame, Color32[] pixel)
        {
            var screen=new Rect(0,0,frame.width,frame.height);
            bool hasDialog=HasActive("Dialog");
            var scrims=app.canvas.GetComponentsInChildren<Image>(false).Where(i=>Painted114(i)&&i.name.StartsWith("Scrim",StringComparison.Ordinal)).Select(i=>V06ScreenRect(i.rectTransform)).ToArray();
            foreach(float x in new[]{2f,screen.width*.25f,screen.center.x,screen.width*.75f,screen.width-3})
            foreach(float y in new[]{2f,screen.height*.25f,screen.center.y,screen.height*.75f,screen.height-3})
            {
                var p=new Vector2(x,y);
                if(frame.design.Contains(p))continue;
                frame.checkedMargins++;
                var c=pixel[(int)y*frame.width+(int)x];
                if(c.r<6&&c.g<6&&c.b<6) frame.issues.Add("RES01 black margin "+p);
                if(hasDialog&&!scrims.Any(rect=>rect.Contains(p)))frame.issues.Add("RES01 modal scrim misses "+p);
            }
            const float tolerance=1.1f;
            if(Mathf.Abs(frame.safe.center.x-frame.design.center.x)>tolerance||Mathf.Abs(frame.safe.center.y-frame.design.center.y)>tolerance||
               frame.design.xMin<frame.safe.xMin-tolerance||frame.design.xMax>frame.safe.xMax+tolerance||
               frame.design.yMin<frame.safe.yMin-tolerance||frame.design.yMax>frame.safe.yMax+tolerance)
                frame.issues.Add("RES01 design extent "+frame.design+" / "+frame.safe);
            if(Mathf.Abs(frame.design.width/1920f-frame.design.height/1080f)>.001f)frame.issues.Add("RES01 design stretched");
        }

        private bool Hit114(ResolutionFrame114 frame,GameObject expected, bool click=false)
        {
            var rect=(RectTransform)expected.transform;
            var pointer=new PointerEventData(EventSystem.current){position=V06ScreenRect(rect).center,button=PointerEventData.InputButton.Left};
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(pointer,hits);
            var hit=hits.FirstOrDefault().gameObject;
            bool ok=hit!=null&&(hit==expected||hit.transform.IsChildOf(expected.transform));
            frame.hits.Add(expected.name+" => "+(hit!=null?ScenePath114(hit.transform):"(none)"));
            if(!ok)frame.issues.Add("RES04 miss "+expected.name);
            if(!ok)return false;
            var dispatch=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            if (dispatch!=expected) {frame.issues.Add("RES04 pointer handler mismatch "+expected.name);return false;}
            if(click)ExecuteEvents.Execute(dispatch,pointer,ExecuteEvents.pointerClickHandler);
            return true;
        }

        private static Color32[] OutlineRegion114(Color32[] screen,int screenWidth,OutlineSample114 sample)
        {
            var pixels=new Color32[sample.width*sample.height];
            for(int row=0;row<sample.height;row++)
                Array.Copy(screen,(sample.y+row)*screenWidth+sample.x,pixels,row*sample.width,sample.width);
            return pixels;
        }

        private static Color32[] CaptureOutlineRegion114(OutlineSample114 sample)
        {
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            try { return OutlineRegion114(shot.GetPixels32(),shot.width,sample); }
            finally { UnityEngine.Object.Destroy(shot); }
        }

        private static string SaveOutlineCrop114(string file,Color32[] pixels,OutlineSample114 sample)
        {
            var crop=new Texture2D(sample.width,sample.height,TextureFormat.RGBA32,false);
            try
            {
                crop.SetPixels32(pixels);crop.Apply(false,false);
                var png=crop.EncodeToPNG();File.WriteAllBytes(file,png);
                return ExtraHash07(png);
            }
            finally { UnityEngine.Object.Destroy(crop); }
        }

        private IEnumerator MeasureOutline114(ResolutionFrame114 frame,Color32[] original,Transform orientation,string dieId,string dir)
        {
            var outline=orientation.Find("InkContour").GetComponent<Renderer>();
            var saved=new MaterialPropertyBlock();
            outline.GetPropertyBlock(saved);
            var bounds=V06ScreenRect((RectTransform)FindActive<Transform>("Die_"+dieId));
            var center=app.table.viewCamera.WorldToScreenPoint(orientation.position);
            var sample=new OutlineSample114 {dieId=dieId, ink=ColorUtility.ToHtmlStringRGB(saved.GetColor("_BaseColor")),
                colorSpace=QualitySettings.activeColorSpace.ToString(),centerX=center.x,centerY=center.y,hitXMin=bounds.xMin,
                x=Mathf.Clamp((int)bounds.xMin,0,frame.width-1),
                screenRows=new int[5],lineWidths=new int[5],coverageWidths=new float[5]};
            frame.outlineSample=sample;
            sample.width=Math.Min(frame.width,(int)center.x)-sample.x;
            for(int j=-2;j<=2;j++)sample.screenRows[j+2]=Mathf.Clamp(Mathf.RoundToInt(center.y+j*frame.scale*3),0,frame.height-1);
            sample.y=sample.screenRows.Min();sample.height=sample.screenRows.Max()-sample.y+1;
            if(!outline.enabled || sample.width<=0)
            {
                frame.issues.Add("RES03 could not measure outline in capture");
                yield break;
            }

            var on=OutlineRegion114(original,frame.width,sample);
            var calibration=new MaterialPropertyBlock();
            outline.GetPropertyBlock(calibration);
            Color32[] off, black, white;
            try
            {
                outline.enabled=false;
                yield return new WaitForEndOfFrame();
                off=CaptureOutlineRegion114(sample);
                outline.enabled=true;
                calibration.SetColor("_BaseColor",Color.black);outline.SetPropertyBlock(calibration);
                yield return new WaitForEndOfFrame();
                black=CaptureOutlineRegion114(sample);
                calibration.SetColor("_BaseColor",Color.white);outline.SetPropertyBlock(calibration);
                yield return new WaitForEndOfFrame();
                white=CaptureOutlineRegion114(sample);
            }
            finally
            {
                outline.SetPropertyBlock(saved);
                outline.enabled=true;
            }
            yield return new WaitForEndOfFrame();
            var restored=CaptureOutlineRegion114(sample);
            // Screen PNGs have sRGB code values. Undo that transfer only for a linear-light renderer.
            var resolve=new float[256];
            for(int i=0;i<resolve.Length;i++)
            {
                float v=i/255f;
                resolve[i]=sample.colorSpace=="Linear" ? (v<=.04045f ? v/12.92f : Mathf.Pow((v+.055f)/1.055f,2.4f)) : v;
            }
            for(int lane=0;lane<sample.screenRows.Length;lane++)
            for(int x=0;x<sample.width;x++)
            {
                int at=(sample.screenRows[lane]-sample.y)*sample.width+x;
                var lo=black[at];var hi=white[at];
                bool visible=Difference114(on[at],off[at])>=sample.threshold;
                if(visible)sample.lineWidths[lane]++;
                if(Difference114(on[at],restored[at])>0)sample.unstablePixels++;
                if(hi.r<lo.r || hi.g<lo.g || hi.b<lo.b || (visible && Difference114(hi,lo)==0))sample.invalidControlPixels++;
                // Both paints use the real contour renderer, stencil, camera and MSAA samples. The unchanged
                // scene cancels. A quarter-covered edge sample contributes 0.25 pixels, even over bright die art.
                sample.coverageWidths[lane]+=((resolve[hi.r]-resolve[lo.r])+(resolve[hi.g]-resolve[lo.g])+(resolve[hi.b]-resolve[lo.b]))/3;
            }
            var visibleWidths=sample.lineWidths.Where(v=>v>0).OrderBy(v=>v).ToArray();
            if(visibleWidths.Length==0)frame.issues.Add("RES03 could not measure outline in capture");
            else
            {
                frame.legacyOutlinePixels=visibleWidths[visibleWidths.Length/2];
                frame.legacyOutlineDesign=frame.legacyOutlinePixels/frame.scale;
            }
            frame.outlinePixels=sample.coverageWidths.OrderBy(v=>v).ElementAt(2);
            frame.outlineDesign=frame.outlinePixels/frame.scale;
            if(sample.unstablePixels>0)frame.issues.Add("RES03 outline restore differs on "+sample.unstablePixels+" sampled pixels");
            if(sample.invalidControlPixels>0 || frame.outlinePixels<=0)frame.issues.Add("RES03 invalid outline coverage control");

            string folder=Path.Combine(dir,"outline",frame.page);Directory.CreateDirectory(folder);
            sample.onSha=SaveOutlineCrop114(Path.Combine(folder,"on.png"),on,sample);
            sample.offSha=SaveOutlineCrop114(Path.Combine(folder,"off.png"),off,sample);
            sample.blackSha=SaveOutlineCrop114(Path.Combine(folder,"black.png"),black,sample);
            sample.whiteSha=SaveOutlineCrop114(Path.Combine(folder,"white.png"),white,sample);
            sample.restoredSha=SaveOutlineCrop114(Path.Combine(folder,"restored.png"),restored,sample);
        }

        private IEnumerator ResolutionPage114(string page,bool pool=false)
        {
            yield return W11Settle();
            yield return new WaitForEndOfFrame();
            var first=ScreenCapture.CaptureScreenshotAsTexture();
            var visualRoot=page=="14-illustrations" ? FindActive<RectTransform>("ArtSample114") : app.canvas.transform;
            var texts=visualRoot.GetComponentsInChildren<TextMeshProUGUI>(false).Where(Painted114).ToArray();
            var frame=new ResolutionFrame114{page=page,unity=Application.unityVersion,config=app.Config.configVersion,theme=app.ThemeId11,reducedMotion=UiKit.ReducedMotion,width=first.width,height=first.height,scale=app.canvas.scaleFactor,safe=Screen.safeArea,design=V06ScreenRect(W14Main)};
            string dir=ResolutionDir114;Directory.CreateDirectory(dir);
            var png=first.EncodeToPNG();
            frame.screenshotSha256=ExtraHash07(png);
            File.WriteAllBytes(Path.Combine(dir,page+".png"),png);
            var original=first.GetPixels32();UnityEngine.Object.Destroy(first);
            Margin114(frame,original);MeasureImages114(frame,visualRoot);
            yield return MeasureEdges114(frame, visualRoot, original);
            if(frame.images.Count==0) frame.issues.Add("RES05 no visible sprite images");
            if(frame.edges.Count==0 && page!="14-illustrations")frame.issues.Add("RES06 no visible edge sample");
            if(pool)
            {
                var firstDie=app.Session.State.dice.First();
                var orientation=app.table.GetFaceOrientation(firstDie.dieId);
                var mesh=orientation.Find("Body").GetComponent<MeshFilter>();
                float min=float.PositiveInfinity,max=float.NegativeInfinity;
                Vector3[] vertices;
#if UNITY_EDITOR
                using(var data=UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh.sharedMesh))
                using(var coords=new Unity.Collections.NativeArray<Vector3>(mesh.sharedMesh.vertexCount,Unity.Collections.Allocator.Temp))
                {data[0].GetVertices(coords);vertices=coords.ToArray();}
#else
                vertices=mesh.sharedMesh.vertices;
#endif
                foreach(var p in vertices)
                {
                    float x=app.table.viewCamera.WorldToScreenPoint(mesh.transform.TransformPoint(p)).x;
                    min=Math.Min(min,x);max=Math.Max(max,x);
                }
                frame.diePixels=max-min;frame.dieDesign=frame.diePixels/frame.scale;
                yield return MeasureOutline114(frame,original,orientation,firstDie.dieId,dir);
            }
            foreach(var t in texts)t.enabled=false;
            Color32[] bare;
            try
            {
                yield return new WaitForEndOfFrame();
                var shot=ScreenCapture.CaptureScreenshotAsTexture();bare=shot.GetPixels32();UnityEngine.Object.Destroy(shot);
            }
            finally{foreach(var t in texts)if(t!=null)t.enabled=true;}
            Canvas.ForceUpdateCanvases();
            var legacy=new ResolutionFrame114{width=frame.width,height=frame.height};
            foreach(var t in texts)MeasureText114(t,original,bare,legacy);
            frame.legacyGlyphs=legacy.glyphs;
            frame.legacyTextIssues=legacy.issues;
            yield return IsolateText114(texts,visualRoot,frame);
            CheckCommercialInk114(frame);
            if(frame.glyphs.Count==0)frame.issues.Add("RES02 no visible text measured");
            if(pool)
            {
                var id=app.Session.State.dice[0].dieId;
                var die=FindActive<Transform>("Die_"+id).gameObject;
                if(Hit114(frame,die,true))
                {
                    if(!app.Session.PendingIds.Contains(id))frame.issues.Add("RES04 die click did not select it");
                    if(app.Session.PendingIds.Contains(id)) Hit114(frame,FindActive<Transform>("Die_"+id).gameObject,true);
                }
                if(Hit114(frame,Button("Controller_"+app.Session.State.controllers[0].instanceId).gameObject,true))
                {
                    if(!HasActive("DetailCard"))frame.issues.Add("RES04 card click did not open details");
                    if(HasActive("CloseDialog"))Click("CloseDialog");
                }
                if(Hit114(frame,Button("Pause").gameObject,true))
                {
                    if(!HasActive("Resume"))frame.issues.Add("RES04 corner click did not pause");
                    if(HasActive("Resume"))Click("Resume");
                }
            }
            File.WriteAllText(Path.Combine(dir,page+".json"),JsonUtility.ToJson(frame,true));
        }

        private IEnumerator ResolutionArt114()
        {
            var ids="C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".Split(' ');
            var root=UiKit.Rect(app.canvas.transform,"ArtSample114",0,0,1920,1080);
            root.anchoredPosition=W14Main.anchoredPosition;
            root.SetAsLastSibling();
            try
            {
                UiKit.Box(root,"Backdrop",0,0,1920,1080,UiKit.Background);
                var method=typeof(GameApp).GetMethod("ContentSprite071",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                for(int i=0;i<ids.Length;i++)
                {
                    float x=100+(i%6)*300,y=180+(i/6)*398;
                    var sprite=(Sprite)method.Invoke(app,new object[]{ids[i]});
                    Assert.That(sprite,Is.Not.Null,ids[i]);
                    var image=UiKit.Box(root,"Sample_"+ids[i],x,y,176,176,Color.white).GetComponent<Image>();
                    image.sprite=sprite;image.type=Image.Type.Simple;image.preserveAspect=true;
                    UiKit.Text(root,"ID_"+ids[i],ids[i],x,y+182,176,42,24,UiKit.TextColor,TextAlignmentOptions.Center);
                }
                yield return ResolutionPage114("14-illustrations");
            }
            finally {if(root!=null)UnityEngine.Object.Destroy(root.gameObject);}
        }
        [UnityTest] public IEnumerator PLAY_V114_RES01_RES02_RES03_RES04_RES05_RES06_WindowInspection()
        {
            bool clean=GameApp.CleanCapture11;GameApp.CleanCapture11=true;
            try { yield return RunResolutionMatrix114(); }
            finally { GameApp.CleanCapture11=clean; }
        }
        private IEnumerator RunResolutionMatrix114()
        {
            string phase=Environment.GetEnvironmentVariable("V114_RES_PHASE");
            string theme=Environment.GetEnvironmentVariable("V114_RES_THEME");
            if(string.IsNullOrEmpty(theme))theme=GameTheme.DefaultId;
            app.ApplyTheme11(theme);
            Assert.That(app.ThemeId11,Is.EqualTo(theme));
            string expected=Environment.GetEnvironmentVariable("V114_RES_SIZE");
            if(!string.IsNullOrEmpty(expected))Assert.That(Screen.width+"x"+Screen.height,Is.EqualTo(expected));
            bool previousMotion=UiKit.ReducedMotion;
            try
            {
                UiKit.ReducedMotion=true;
                yield return Art073Settle(.55f);
                yield return ResolutionPage114("00-menu");
            }
            finally { UiKit.ReducedMotion=previousMotion; }
            Click("NewRun");yield return ResolutionPage114("01-new-run");
            Click("CloseDialog");StartRun("11410");yield return ResolutionPage114("02-stage-select");
            FinalOptions07("Instant",true);
            int[] pips={4,4,4,4,2};
            W11Apply(W11Scene(W11Cards3,pips,"bbbbr",0,false));yield return ResolutionPage114("03-play-ready");
            W11Apply(W11Scene(W11Cards3,pips,"bbbbr",0,true));yield return ResolutionPage114("04-play-rolled",true);
            W11Apply(W11Scene(W11Cards3,pips,"bbbbr",3,true));yield return ResolutionPage114("05-play-locked");
            W11Invoke("ShowBreakdown",app.Session.PreviewSnapshot(),app.Session.PreviewScore());yield return ResolutionPage114("06-score");
            Click("CloseDialog");Click("ViewDice");yield return ResolutionPage114("07-dice");
            Click("CloseDialog");
            yield return LoadBoundaryFixture(BeforeBossLoot15("L1"));app.ApplyTheme11(theme);ResumeBoundaryFixture();FinalOptions07("Instant",true);
            if(app.SettlementRevealPlaying07)Click("SkipSettlementReveal07");
            yield return ResolutionPage114("08-settlement");
            Click("SettlementContinue");yield return WaitForIdle();yield return ResolutionPage114("09-loot");
            yield return W14Load(W14ShopFixture(false));app.ApplyTheme11(theme);yield return ResolutionPage114("10-shop");
            Click("Study");yield return ResolutionPage114("11-study");Click("CloseDialog");
            Click("CustomUpgrade111");yield return ResolutionPage114("12-custom");Click("CloseDialog");
            Click("Pause");Click("Settings");yield return ResolutionPage114("13-settings");Click("SettingsDone");
            if(HasActive("Resume"))Click("Resume");
            yield return ResolutionArt114();
            // The baseline is a measurement of existing defects. The external matrix compares the same metric files across
            // sizes and applies the relative-size thresholds, including negative findings and incomplete screenshots.
            var frames=Directory.GetFiles(ResolutionDir114,"??-*.json").Select(p=>JsonUtility.FromJson<ResolutionFrame114>(File.ReadAllText(p))).Where(f=>f.page!=null).ToArray();
            Assert.That(frames.Length,Is.EqualTo(15));
            var failed=frames.SelectMany(f=>f.issues.Select(s=>f.page+": "+s)).ToList();
            File.WriteAllLines(Path.Combine(ResolutionDir114,"issues.txt"),failed);
            if(phase!="before")
            {
                // RES05 inventories all scaling risks. The report checks their individual dispositions.
                bool requiredEdgeSize=theme==GameTheme.DefaultId&&new[]{"1280x720","1366x768","1600x900","2560x1440"}.Contains(Screen.width+"x"+Screen.height);
                var failures=frames.SelectMany(f=>f.issues.Where(issue=>!issue.StartsWith("RES05 downsample ")&&!issue.StartsWith("RES05 upscale ")&&(requiredEdgeSize||!issue.StartsWith("RES06 "))).Select(issue=>f.page+": "+issue)).ToList();
                Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(100)));
            }
        }
    }
}
