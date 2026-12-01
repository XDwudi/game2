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
            public float[] luminance;
        }
        [Serializable] private class ResolutionFrame114
        {
            public string page, unity, config, screenshotSha256;
            public int width,height;
            public Rect safe,design;
            public float scale;
            public float diePixels, dieDesign, outlinePixels, outlineDesign;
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

        // Measure the inside edge of the first ink band halfway down a panel/button/card. Preserve the physical
        // luminance profile even when the sample has no qualifying light-dark-light band for a reviewer to inspect.
        private static void Edge114(ResolutionFrame114 frame, string path,Rect r, Color32[] pixels)
        {
            int x=Mathf.Clamp(Mathf.RoundToInt(r.xMin),0,frame.width-1),y=Mathf.Clamp(Mathf.RoundToInt(r.center.y),0,frame.height-1);
            int count=Math.Min(Mathf.CeilToInt(Math.Min(r.width*.4f,36*frame.scale)),frame.width-x);
            if(count<4)return;
            var record=new EdgeMetric114{path=path,x=x,y=y,transition=-1,luminance=new float[count]};
            for(int i=0;i<count;i++)record.luminance[i]=Luma114(pixels[y*frame.width+x+i]);
            float[] v=record.luminance;
            for(int i=1;i<v.Length-2&&record.transition<0;i++)
            {
                int end=Math.Min(v.Length-1,i+Mathf.CeilToInt(7*frame.scale)+2);
                float low=v[i],high=v.Skip(i+1).Take(end-i).Max();
                if(high-low<45||v[i]>v[i-1]+3)continue;
                float start=low+(high-low)*.15f,finish=low+(high-low)*.85f;
                int j=i+1;while(j<=end&&v[j]<=start)j++;
                int begin=j;while(j<=end&&v[j]<finish)j++;
                if(j<=end)record.transition=j-begin;
            }
            frame.edges.Add(record);
            if(record.transition<0)frame.issues.Add("RES06 no scorable edge at "+path);
            else if(record.transition>2)frame.issues.Add("RES06 "+path+" transition "+record.transition+"px");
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

        private IEnumerator ResolutionPage114(string page,bool pool=false)
        {
            yield return W11Settle();
            yield return new WaitForEndOfFrame();
            var first=ScreenCapture.CaptureScreenshotAsTexture();
            var visualRoot=page=="14-illustrations" ? W14Main.Find("ArtSample114") : app.canvas.transform;
            var texts=visualRoot.GetComponentsInChildren<TextMeshProUGUI>(false).Where(Painted114).ToArray();
            var frame=new ResolutionFrame114{page=page,unity=Application.unityVersion,config=app.Config.configVersion,width=first.width,height=first.height,scale=app.canvas.scaleFactor,safe=Screen.safeArea,design=V06ScreenRect(W14Main)};
            string dir=ResolutionDir114;Directory.CreateDirectory(dir);
            var png=first.EncodeToPNG();
            frame.screenshotSha256=ExtraHash07(png);
            File.WriteAllBytes(Path.Combine(dir,page+".png"),png);
            var original=first.GetPixels32();UnityEngine.Object.Destroy(first);
            Margin114(frame,original);MeasureImages114(frame,visualRoot);
            var edgeTargets=visualRoot.GetComponentsInChildren<Image>(false)
                .Where(i=>Painted114(i)&&i.sprite!=null&&i.type==Image.Type.Sliced&&Visible114(i).width>65*frame.scale)
                .Select(i=>new{image=i,owner=i.GetComponentInParent<Button>()})
                .Where(p=>p.owner==null||p.owner.targetGraphic==p.image)
                .GroupBy(p=>p.owner==null?"panel":p.owner.name.StartsWith("Controller_")||p.owner.name.StartsWith("Offer_")?"card":"button");
            foreach(var group in edgeTargets)
            {
                var target=group.First().image;
                Edge114(frame,group.Key+"/"+ScenePath114(target.transform),V06ScreenRect(target.rectTransform),original);
            }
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
                var outline=orientation.Find("InkContour").GetComponent<Renderer>();
                bool enabled=outline.enabled;
                outline.enabled=false;
                try
                {
                    yield return new WaitForEndOfFrame();
                    var noLine=ScreenCapture.CaptureScreenshotAsTexture();
                    var without=noLine.GetPixels32();UnityEngine.Object.Destroy(noLine);
                    var bounds=V06ScreenRect((RectTransform)FindActive<Transform>("Die_"+firstDie.dieId));
                    var c=app.table.viewCamera.WorldToScreenPoint(orientation.position);
                    var widths=new List<int>();
                    for(int j=-2;j<=2;j++)
                    {
                        int y=Mathf.Clamp(Mathf.RoundToInt(c.y+j*frame.scale*3),0,frame.height-1);
                        int line=0;
                        for(int x=Mathf.Clamp((int)bounds.xMin,0,frame.width-1);x<Math.Min(frame.width,(int)c.x);x++)
                        {
                            int k=y*frame.width+x;if(Difference114(original[k],without[k])>=18)line++;
                        }
                        if(line>0)widths.Add(line);
                    }
                    if(widths.Count>0){widths.Sort();frame.outlinePixels=widths[widths.Count/2];frame.outlineDesign=frame.outlinePixels/frame.scale;}
                    else frame.issues.Add("RES03 could not measure outline in capture");
                }
                finally{outline.enabled=enabled;}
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
            var root=UiKit.Rect(W14Main,"ArtSample114",0,0,1920,1080);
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
            finally {UnityEngine.Object.Destroy(root.gameObject);}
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
            app.ApplyTheme11(string.IsNullOrEmpty(theme)?GameTheme.DefaultId:theme);
            string expected=Environment.GetEnvironmentVariable("V114_RES_SIZE");
            if(!string.IsNullOrEmpty(expected))Assert.That(Screen.width+"x"+Screen.height,Is.EqualTo(expected));
            yield return ResolutionPage114("00-menu");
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
            yield return LoadBoundaryFixture(BeforeBossLoot15("L1"));ResumeBoundaryFixture();FinalOptions07("Instant",true);
            if(app.SettlementRevealPlaying07)Click("SkipSettlementReveal07");
            yield return ResolutionPage114("08-settlement");
            Click("SettlementContinue");yield return WaitForIdle();yield return ResolutionPage114("09-loot");
            yield return W14Load(W14ShopFixture(false));yield return ResolutionPage114("10-shop");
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
                bool requiredEdgeSize=new[]{"1280x720","1366x768","1600x900","2560x1440"}.Contains(Screen.width+"x"+Screen.height);
                var failures=frames.SelectMany(f=>f.issues.Where(issue=>!issue.StartsWith("RES05 downsample ")&&!issue.StartsWith("RES05 upscale ")&&(requiredEdgeSize||!issue.StartsWith("RES06 "))).Select(issue=>f.page+": "+issue)).ToList();
                Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(100)));
            }
        }
    }
}
