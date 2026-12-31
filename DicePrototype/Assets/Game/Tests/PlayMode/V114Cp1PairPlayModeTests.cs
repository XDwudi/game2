using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly string[] Cp1CardIds114 = "C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".Split(' ');
        // Replay the normal first shop. Only the cards under review are substituted by the callers.
        private RunState OrdinaryShop114()
        {
            string path=Path.Combine(Application.dataPath,"../..","evidence/v113/balance/trace_p113_5000.json");
            var trace=JsonUtility.FromJson<ReceiptTrace15>(File.ReadAllText(path));
            var session=new GameSession(app.Config,new MemorySaveStore());
            int serial=0;
            foreach(var step in trace.steps)
            {
                var kind=(CommandKind)Enum.Parse(typeof(CommandKind),step.kind);
                Assert.That(kind,Is.Not.EqualTo(CommandKind.ApplyDebugScene));
                if(kind==CommandKind.ConfirmLocks)
                    foreach(string dieId in step.dieIds)Assert.That(session.TogglePending(dieId),Is.True,dieId);
                var result=session.Execute(new SessionCommand {kind=kind,seed=trace.seed,commandId="cp1-normal-"+(++serial),
                    expectedActionSequence=session.State==null?0:session.State.actionSequence,
                    risk=step.risk,offerId=step.offerId,dieIds=step.dieIds??Array.Empty<string>()});
                Assert.That(result.accepted,Is.True,kind+" "+result.error);
                if(session.State.phase=="Shop")return session.State;
            }
            throw new InvalidOperationException("Ordinary replay never entered the shop.");
        }

        private IEnumerator LoadOrdinaryShop114(RunState fixture)
        {
            Assert.That(fixture.isDebug||fixture.debugWorkspace,Is.False);
            string path=Path.Combine(saveDirectory,"active-run.json");
            new AtomicSaveStore(path,app.Config,SaveSlotPolicy.Normal).Save(fixture);
            yield return LoadBootstrap();
            Click("ContinueRun");
            Assert.That(app.IsDebugWorkspace,Is.False);
            Assert.That(app.Session.State.phase,Is.EqualTo("Shop"));
            yield return W11Settle();
        }

        private void AssertPlayerFrame114()
        {
            Assert.That(app.canvas.GetComponentsInChildren<TMPro.TMP_Text>(false)
                .Where(t=>t.enabled && t.color.a>0 && t.canvasRenderer.GetAlpha()>0)
                .Select(t=>t.text??"").Where(t=>t.Contains("调试配置")||t.Contains("（调试）")),Is.Empty);
        }
        [Serializable] private sealed class Cp1Image114 { public string name, sha256; }
        [Serializable] private sealed class GalleryInstance114
        {
            public string id, enchantment, instance, offerId, offerInstance, heldValue, offeredValue, verb;
            public long quote;
            [NonSerialized] public readonly Dictionary<GameApp.CardSize13,Button> rendered = new Dictionary<GameApp.CardSize13,Button>();
        }
        [Serializable] private sealed class Cp1CardManifest114
        {
            public string phase, theme, utc, head, unity, config, configHash, runtimeHash, testHash, runtimeMvid, testsMvid;
            public int width, height;
            public List<Cp1Image114> images = new List<Cp1Image114>();
            public List<GalleryInstance114> gallery = new List<GalleryInstance114>();
        }

        private Cp1CardManifest114 BeginCp1Evidence114()
        {
            var current = typeof(GameApp).GetMethod("CardText114", BindingFlags.NonPublic | BindingFlags.Instance);
            var original = typeof(GameApp).GetMethod("SampleCard114", BindingFlags.NonPublic | BindingFlags.Instance);
            // A CP1 binary contains the sample method but returns null for the five pre-rollout styles.
            bool sample = current != null ? current.Invoke(app,new object[]{"C29"}) != null
                : original != null && original.Invoke(app,new object[]{"C29",false}) != null;
            string phase = sample ? "sample" : "before";
            string requested = Environment.GetEnvironmentVariable("V114_CP1_PHASE");
            if (!string.IsNullOrEmpty(requested)) Assert.That(phase, Is.EqualTo(requested), "Runtime variant differs from the requested label.");
            string AssemblyHash(Assembly assembly)
            {
                string path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Library","ScriptAssemblies",assembly.GetName().Name+".dll");
                Assert.That(File.Exists(path), Is.True, path);
                return ExtraFileHash07(path);
            }
            var report = new Cp1CardManifest114 {
                phase=phase, theme=app.ThemeId11, utc=DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"), head=ReviewHead114(),
                unity=Application.unityVersion, config=app.Config.configVersion, width=Screen.width, height=Screen.height,
                configHash=ExtraFileHash07(Path.Combine(Application.dataPath,"Game/Data/P0Config.json")),
                runtimeHash=AssemblyHash(typeof(GameApp).Assembly),testHash=AssemblyHash(GetType().Assembly),
                runtimeMvid=typeof(GameApp).Module.ModuleVersionId.ToString(),testsMvid=GetType().Module.ModuleVersionId.ToString()
            };
            foreach(var hash in new[]{report.configHash,report.runtimeHash,report.testHash})
                Assert.That(hash,Does.Match("^[0-9a-f]{64}$"),"Source or assembly hash missing");
            return report;
        }

        private IEnumerator CaptureCp1Evidence114(string group, string name, Cp1CardManifest114 manifest, RectTransform gallery=null)
        {
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                AssertPlayerFrame114();
                if(group=="w4" && (name.EndsWith("-plain")||name.EndsWith("-enchanted")))
                    CheckGalleryPixels114(gallery,shot);
                string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../..","artifacts/cache/v114",ReviewFolder114(group),
                    manifest.phase,Screen.width+"x"+Screen.height,manifest.utc));
                Directory.CreateDirectory(dir);
                Assert.That(shot.width, Is.EqualTo(manifest.width));
                Assert.That(shot.height, Is.EqualTo(manifest.height));
                byte[] data=shot.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(dir,name+".png"), data);
                manifest.images.Add(new Cp1Image114 {name=name+".png",sha256=ExtraHash07(data)});
                File.WriteAllText(Path.Combine(dir,"manifest.json"),JsonUtility.ToJson(manifest,true));
            }
            finally { UnityEngine.Object.Destroy(shot); }
        }

        private static void CheckGalleryPixels114(RectTransform gallery, Texture2D shot)
        {
            Assert.That(gallery!=null && gallery.gameObject.activeInHierarchy,Is.True,"Gallery was cleared before the screenshot.");
            var pixels=shot.GetPixels32();
            foreach(string id in Cp1CardIds114)
            {
                var icon=gallery.Find("Sample_"+id+"/Icon_"+id) as RectTransform;
                Assert.That(icon!=null && icon.gameObject.activeInHierarchy,Is.True,id+" must remain on the captured board");
                Rect r=V06ScreenRect(icon);
                Assert.That(r.width>8 && r.height>8 && r.xMin>=0 && r.xMax<=shot.width && r.yMin>=0 && r.yMax<=shot.height,Is.True,id+" icon fits the real frame");
                byte low=255,high=0;
                for(int iy=1;iy<=9;iy++)
                for(int ix=1;ix<=9;ix++)
                {
                    int x=Mathf.FloorToInt(r.xMin+r.width*ix/10),y=Mathf.FloorToInt(r.yMin+r.height*iy/10);
                    var pixel=pixels[y*shot.width+x];
                    byte light=(byte)((54*pixel.r+183*pixel.g+19*pixel.b)>>8);
                    if(light<low)low=light;if(light>high)high=light;
                }
                Assert.That(high-low,Is.GreaterThan(12),id+" rendered illustration differs from a flat background");
            }
        }

        private static string GalleryLabel114(Transform root, string name)
        {
            var labels=root.GetComponentsInChildren<TMPro.TMP_Text>(false);
            var match=labels.Where(t=>t.name==name).ToArray();
            Assert.That(match.Length,Is.EqualTo(1),root.name+" expects one active "+name+
                "; visible TMP nodes: "+string.Join(", ",labels.Select(t=>t.name)));
            return match[0].text;
        }

        private static void CheckGalleryLabels114(Button card, GalleryInstance114 row, GameApp.CardSize13 size)
        {
            string context=row.id+" "+size+" "+row.enchantment;
            if(size==GameApp.CardSize13.Shop)
            {
                Assert.That(GalleryLabel114(card.transform,"Price"),Is.EqualTo(row.quote.ToString()),context);
                Assert.That(GalleryLabel114(card.transform,"PriceWord13"),Is.EqualTo(row.verb),context);
            }
            if(row.id!="C56")return;
            bool tile=size==GameApp.CardSize13.Tile;
            Assert.That(card.transform.Find(tile?"TileValue114":"ValueBadge13"),Is.Not.Null,context);
            string expected=size==GameApp.CardSize13.Shop?"加成 +1":tile?"+1.4":"加成 +1.4";
            Assert.That(GalleryLabel114(card.transform,"State"),Is.EqualTo(expected),context);
        }

        private Button DrawGalleryCard114(Transform parent, MethodInfo draw, object face, int i, GameApp.CardSize13 size)
        {
            float w=size==GameApp.CardSize13.Tile?100:size==GameApp.CardSize13.Compact?280:size==GameApp.CardSize13.Shop?220:210;
            float h=size==GameApp.CardSize13.Tile?104:size==GameApp.CardSize13.Compact?117:size==GameApp.CardSize13.Shop?348:244;
            float x=46+(i%6)*302f,y=118+(i/6)*430f;
            return (Button)draw.Invoke(app,new object[]{parent,"Sample_"+Cp1CardIds114[i],x,y,w,h,face,size,null,true});
        }

        private IEnumerator CollectGalleryInstances114(Cp1CardManifest114 manifest, Type faceType, MethodInfo draw, Transform retained)
        {
            const BindingFlags method = BindingFlags.Instance|BindingFlags.NonPublic;
            var make=typeof(GameApp).GetMethod("InstanceFace114",method);
            Assert.That(make,Is.Not.Null,"The sample gallery must use the production held/offer view model.");
            foreach(string enchantment in new[]{"none","slotless"})
            for(int offset=0;offset<Cp1CardIds114.Length;offset+=3)
            {
                var fixture=OrdinaryShop114();
                fixture.controllers.Clear();
                var shelf=fixture.shop.offers.Where(o=>o.category=="controller" && !o.sold).Take(3).ToArray();
                Assert.That(shelf.Length,Is.EqualTo(3));
                for(int i=0;i<3;i++)
                {
                    string id=Cp1CardIds114[offset+i];
                    var held=BoundaryController(fixture,id,enchantment);
                    if(id=="C45")held.state.activeColor="blue";
                    if(id=="C56")held.state.growth=40;
                    fixture.controllers.Add(held);
                    shelf[i].contentId=id;
                    shelf[i].basePrice=app.Config.Controller(id).buyPrice;
                    shelf[i].controller=BoundaryController(fixture,id,enchantment);
                }
                yield return LoadOrdinaryShop114(fixture);
                app.ApplyTheme11(ReviewTheme114,false);
                yield return W11Settle();
                var parents=new Dictionary<GameApp.CardSize13,RectTransform>();
                foreach(GameApp.CardSize13 size in Enum.GetValues(typeof(GameApp.CardSize13)))
                    parents.Add(size,UiKit.Rect(app.canvas.transform,"CP1Source114_"+size,0,0,1920,1080));
                foreach(var held in app.Session.State.controllers)
                {
                    string id=held.definitionId;
                    string offerId=shelf.Single(o=>o.contentId==id).offerId;
                    var offer=app.Session.State.shop.offers.Single(o=>o.offerId==offerId);
                    var liveShelf=Button("Offer_"+offerId).transform;
                    object heldFace=make.Invoke(app,new object[]{held,true});
                    object shelfFace=make.Invoke(app,new object[]{offer.controller,false});
                    var row=new GalleryInstance114 { id=id,enchantment=enchantment,instance=held.instanceId,
                        offerId=offerId,offerInstance=offer.controller.instanceId,
                        quote=app.Session.GetOfferNetPrice(offer),verb=GalleryLabel114(liveShelf,"PriceWord13") };
                    row.heldValue=(string)faceType.GetField("value").GetValue(heldFace);
                    row.offeredValue=(string)faceType.GetField("value").GetValue(shelfFace);
                    Assert.That(GalleryLabel114(liveShelf,"Price"),Is.EqualTo(row.quote.ToString()),id+" live shelf quote");
                    Assert.That(row.verb,Is.Not.Empty,id+" live shelf verb");
                    faceType.GetField("price").SetValue(shelfFace,row.quote);
                    if(row.verb!="购买")faceType.GetField("availability").SetValue(shelfFace,row.verb);
                    if(id=="C56")
                    {
                        Assert.That(held.state.growth,Is.EqualTo(40));
                        Assert.That(row.heldValue,Is.EqualTo("加成 +1.4"));
                        Assert.That(GalleryLabel114(Button("Controller_"+held.instanceId).transform,"State"),Is.EqualTo("+1.4"));
                    }
                    int index=Array.IndexOf(Cp1CardIds114,id);
                    faceType.GetField("ordinal").SetValue(heldFace,index+1);
                    foreach(GameApp.CardSize13 size in Enum.GetValues(typeof(GameApp.CardSize13)))
                    {
                        // DrawCard13 re-reads the instance using this session's live roster and emitters.
                        // Retain the produced controls, never the view models across a scene transition.
                        // UiKit reuses role:name within one original parent even after a reparent.
                        // Each size needs its own pool so a subsequent Tile cannot clear the Shop's Price.
                        var card=DrawGalleryCard114(parents[size],draw,size==GameApp.CardSize13.Shop?shelfFace:heldFace,index,size);
                        CheckGalleryLabels114(card,row,size);
                        card.transform.SetParent(retained,false);
                        row.rendered.Add(size,card);
                    }
                    Assert.That(row.rendered.Values.Distinct().Count(),Is.EqualTo(4),id);
                    manifest.gallery.Add(row);
                }
            }
            Assert.That(manifest.gallery.Count,Is.EqualTo(2*Cp1CardIds114.Length));
        }

        // CARD_FACE_TEXT appendix A requires a real hover for each omitted condition/example.
        // The signed first sentence is deliberately independent of runtime CardText114.
        private static readonly string[][] FourteenApproved114 =
        {
            new[]{"C05", "再来三次", "投掷用完、只剩 1~2 颗没锁时，投掷次数 +3。"},
            new[]{"C07", "骰子复制", "本关首次提交 2 颗点数不同时，后一颗变成前一颗。"},
            // p1.1.5 (TEST_CHANGES T-032): C36, C37, C40, C84 and C85 changed their rules (RULES_DELTA 4.1, 4.3, 4.6); their
            // first sentences are the p1.1.5 ones of docs/specs/v115/CARD_TEXT.md (首句, draft until CP1). The other nine are
            // unchanged p1.1.4 sentences.
            // V1.1.8 (TEXT_GUIDE): all fourteen sentences were rewritten; they are written out here, not read from the configuration.
            // V1.1.7 (S2, F2): those nine now read like the card itself: one card, one first sentence (the shortText of the
            // configuration). Until then the hover worded the same rule in another way (text proposal 2.4 #5).
            new[]{"C36", "不断成长", "提交 2 颗以上时，前三颗朝上的面永久 +1 点。"},
            new[]{"C37", "缩小射线", "提交 2 颗以上时，前三颗朝上的面永久 −1 点。"},
            new[]{"C40", "不断增加", "前三颗等距递增（如 2-4-6）时，加成 +4.5。"},
            new[]{"C73", "场外红人", "提交里有红骰时，留池红骰也算进红组。"},
            new[]{"C84", "成双成对", "恰好 2 颗同点，牌型倍率 +3；每次生效再 +0.5。"},
            new[]{"C85", "三足鼎立", "恰好 3 颗同点，牌型倍率 +4；每次生效再 +0.5。"},
            new[]{"C97", "以战养战", "一手得分达到本关目标的一半时，金币 +3。"},
            new[]{"C110", "百宝袋", "每关开始时，获得 1 件随机道具。"},
            new[]{"C111", "杂货郎", "每家店送一次道具三选一。"},
            new[]{"C116", "招兵买马", "每过一个首领关，获得 1 颗随机新骰子。"},
            new[]{"C138", "一掷千金", "每次提交花 2 金币，得分 ×2.5。"},
            new[]{"C146", "锦上添红", "红组按多 1 颗算；有 6 颗以上时，得分 ×1.3。"}, // v1.2 (RULES_DELTA v12 2-d; TEST_CHANGES T-231)
        };

        [Serializable] private sealed class FourteenCardImage114
        {
            public string id, offerId, instance, anchor, name, approved, printed, png, sha256, ink, inkSha256;
            public Rect paper;
            public float designWidth;
            public int[] physicalLineHeights;
        }

        [Serializable] private sealed class FourteenHoverBook114
        {
            public Cp1CardManifest114 window;
            public List<FourteenCardImage114> cards = new List<FourteenCardImage114>();
            public bool complete;
        }

        [UnityTest, Timeout(240000)]
        public IEnumerator PLAY_V114_FOURTEEN_ApprovedFirstSentencesOnActualShelfHover(
            [ValueSource(nameof(MaterialThemes114))] string theme)
        {
            StartRun("114414");
            app.ApplyTheme11(theme,false);
            yield return W11Settle();
            var book=new FourteenHoverBook114 {window=BeginCp1Evidence114()};
            Assert.That(book.window.theme,Is.EqualTo(theme));
            Assert.That(book.window.head,Does.Match("^[0-9a-f]{40}$"));
            var root=Environment.GetEnvironmentVariable("V114_FOURTEEN_EVIDENCE");
            if(string.IsNullOrWhiteSpace(root)) root=Path.Combine(Application.dataPath,"../..","artifacts/cache/v114/h14");
            string folder=Path.GetFullPath(Path.Combine(root,book.window.head.Substring(0,8),theme,
                Screen.width+"x"+Screen.height,book.window.utc));
            Directory.CreateDirectory(folder);
            string manifest=Path.Combine(folder,"manifest.json");
            TestContext.Out.WriteLine("Fourteen actual shelf hovers: "+manifest);
            var failures=new List<string>();
            var baseline=OrdinaryShop114();
            bool oldClean=GameApp.CleanCapture11;
            GameApp.CleanCapture11=true;
            try
            {
                for(int i=0;i<FourteenApproved114.Length;i+=4)
                {
                    var batch=FourteenApproved114.Skip(i).Take(4).ToArray();
                    var fixture=baseline.Clone();
                    fixture.shop.offers.Clear();
                    foreach(var row in batch) AddBoundaryOffer(fixture,row[0],"controller",row[0]);
                    yield return LoadOrdinaryShop114(fixture);
                    app.ApplyTheme11(theme,false);
                    yield return W11Settle();
                    Assert.That(app.ThemeId11,Is.EqualTo(theme));
                    foreach(var row in batch)
                    {
                        string id=row[0], title=row[1], approved=row[2];
                        var offer=app.Session.State.shop.offers.Single(q=>q.offerId==id);
                        Assert.That(offer.category,Is.EqualTo("controller"));
                        Assert.That(offer.controller.definitionId,Is.EqualTo(id));
                        long before=app.Session.ActionSequence;
                        yield return PageToOffer14(id);
                        var anchor=FindActive<RectTransform>("Offer_"+id);
                        yield return TipAppendix(anchor); // real topmost raycast + pointerEnter + 0.46 seconds
                        var sheet=FindActive<RectTransform>("ContentTooltip");
                        var name=sheet.Find("Name").GetComponent<TMPro.TextMeshProUGUI>();
                        // V1.1.9 (DEV_PLAN C): the first sentence is shown in parts, its numbers in blocks; together they say all of it.
                        var effect=EffectLabels119(sheet,approved,"Description",out string missing);
                        if(missing.Length>0)failures.Add(id+" "+missing);
                        Canvas.ForceUpdateCanvases();
                        AssertPlayerFrame114();
                        var area=V06ScreenRect(sheet);
                        var frame=new ResolutionFrame114 {page=id,width=Screen.width,height=Screen.height,
                            scale=app.canvas.scaleFactor,theme=theme,config=app.Config.configVersion,unity=Application.unityVersion};
                        yield return IsolateText114(effect,app.canvas.transform,frame,folder);
                        string png=id+"-on.png";
                        frame.screenshotSha256=ExtraFileHash07(Path.Combine(folder,png));
                        var inks=effect.Select(e=>frame.textAttribution.Single(t=>t.path==ScenePath114(e.transform))).ToArray();
                        var glyphs=inks.SelectMany(q=>q.characters).Where(g=>g.inkPixels>0).ToArray();
                        var lineHeights=inks.SelectMany(q=>q.characters.Where(g=>g.inkPixels>0).GroupBy(g=>g.line).OrderBy(g=>g.Key)
                            .Select(line=>line.Max(g=>g.ink.yMax)-line.Min(g=>g.ink.yMin))).ToArray();
                        if(lineHeights.Length==0 || lineHeights.Any(height=>height<13))
                            failures.Add(id+" physical first-sentence line ink below 13 px: "+string.Join(",",lineHeights));
                        string said=string.Join(" / ",effect.Select(e=>e.text.Replace("\n","")));
                        if(name.text!=title)
                            failures.Add(id+" actual name / first sentence: "+name.text+" / "+said);
                        if(sheet.rect.width!=440 || area.xMin<24*frame.scale-.6f || area.yMin<24*frame.scale-.6f ||
                            area.xMax>Screen.width-24*frame.scale+.6f || area.yMax>Screen.height-24*frame.scale+.6f)
                            failures.Add(id+" tooltip outside the existing shelf safe area: "+area);
                        var chars=string.Join(" / ",inks.Select(q=>string.Concat(q.characters.Where(g=>g.inkPixels>0).OrderBy(g=>g.textIndex).Select(g=>char.ConvertFromUtf32(g.unicode)))));
                        if(inks.Any(q=>q.truncated || q.changedWhileRestored!=0) || chars!=string.Join(" / ",effect.Select(e=>PrintedContent24(e.text))) ||
                            glyphs.Any(g=>g.ink.xMin<area.xMin || g.ink.xMax>area.xMax ||
                                g.ink.yMin<area.yMin || g.ink.yMax>area.yMax))
                            failures.Add(id+" actual printed first sentence: "+chars);
                        var order=app.canvas.GetComponentsInChildren<Graphic>(false).OrderBy(g=>g.depth).ToArray();
                        foreach(var label in sheet.GetComponentsInChildren<TMPro.TextMeshProUGUI>(false))
                            foreach(var rect in W13GlyphCheck(label,id,order,failures))
                                if(!Art073Inside(rect,area,1)) failures.Add(id+" "+label.name+" glyph outside paper: "+rect);
                        string sidecar=id+"-ink.json";
                        File.WriteAllText(Path.Combine(folder,sidecar),JsonUtility.ToJson(frame,true));
                        book.cards.Add(new FourteenCardImage114 {id=id,offerId=offer.offerId,instance=offer.controller.instanceId,
                            anchor=ScenePath114(anchor),name=name.text,approved=approved,printed=said,paper=area,
                            designWidth=sheet.rect.width,physicalLineHeights=lineHeights,png=png,sha256=frame.screenshotSha256,
                            ink=sidecar,inkSha256=ExtraFileHash07(Path.Combine(folder,sidecar))});
                        yield return EndTipAppendix(anchor);
                        Assert.That(HasActive("ContentTooltip"),Is.False,id+" pointer exit");
                        Assert.That(app.Session.ActionSequence,Is.EqualTo(before),id+" hover is read-only");
                        File.WriteAllText(manifest,JsonUtility.ToJson(book,true));
                    }
                }
                Assert.That(book.cards.Select(c=>c.id),Is.EqualTo(FourteenApproved114.Select(r=>r[0])));
                Assert.That(failures,Is.Empty,string.Join("\n",failures));
                book.complete=true;
            }
            finally
            {
                GameApp.CleanCapture11=oldClean;
                File.WriteAllText(manifest,JsonUtility.ToJson(book,true));
            }
        }


        [UnityTest]
        public IEnumerator PLAY_V114_CP1_Cards_AllSizesAndBothEnchantmentStates()
        {
            StartRun("114411"); app.ApplyTheme11(ReviewTheme114,false);
            yield return W11Settle();
            var manifest=BeginCp1Evidence114();
            var faceType=typeof(GameApp).GetNestedType("CardFace13",BindingFlags.NonPublic);
            var draw=typeof(GameApp).GetMethod("DrawCard13",BindingFlags.NonPublic|BindingFlags.Instance);
            bool wasClean=GameApp.CleanCapture11; GameApp.CleanCapture11=true;
            GameObject retained=null;
            try
            {
                // W10's archived originals used definition-only faces and a fixed price of five.
                // Only the candidate adds the saved, live-instance coverage described in its manifest.
                if(manifest.phase=="sample")
                {
                    retained=new GameObject("CP1 saved-instance gallery",typeof(RectTransform));
                    retained.SetActive(false);
                    UnityEngine.Object.DontDestroyOnLoad(retained);
                    yield return CollectGalleryInstances114(manifest,faceType,draw,retained.transform);
                }
                foreach(GameApp.CardSize13 size in Enum.GetValues(typeof(GameApp.CardSize13)))
                foreach(bool enchanted in new[]{false,true})
                {
                    // A pooled name cannot be reused within the frame that destroys its previous board.
                    var root=UiKit.Rect(app.canvas.transform,"SamePositionGallery114_"+size+"_"+enchanted,0,0,1920,1080);
                    root.anchoredPosition=W14Main.anchoredPosition;
                    root.SetAsLastSibling();
                    try
                    {
                        UiKit.Box(root,"Backdrop",0,0,1920,1080,UiKit.Background);
                        string caption=size==GameApp.CardSize13.Table?"桌面":size==GameApp.CardSize13.Shop?"商店":size==GameApp.CardSize13.Compact?"紧凑":"图块";
                        UiKit.Text(root,"Title",caption+(enchanted?" · 带附魔":" · 无附魔"),46,24,1000,64,28,UiKit.TextColor);
                        for(int i=0;i<Cp1CardIds114.Length;i++)
                        {
                            string id=Cp1CardIds114[i];
                            string enchantment=enchanted?"slotless":"none";
                            var row=manifest.gallery.SingleOrDefault(r=>r.id==id && r.enchantment==enchantment);
                            bool shop=size==GameApp.CardSize13.Shop;
                            float x=46+(i%6)*302f,y=118+(i/6)*430f;
                            UiKit.Text(root,"Label_"+id,id,x,y-43,136,38,22,UiKit.TextColor);
                            Button card;
                            if(manifest.phase=="sample")
                            {
                                Assert.That(row,Is.Not.Null,id);
                                card=row.rendered[size];
                                Assert.That(card!=null,Is.True,id+" "+size+" retained rendering");
                                card.transform.SetParent(root,false);
                            }
                            else
                            {
                                object face=Activator.CreateInstance(faceType,true);
                                faceType.GetField("contentId").SetValue(face,id);
                                faceType.GetField("enchantment").SetValue(face,enchantment);
                                if(shop)faceType.GetField("price").SetValue(face,5L);
                                else faceType.GetField("ordinal").SetValue(face,i+1);
                                card=DrawGalleryCard114(root,draw,face,i,size);
                            }
                            Assert.That(card.transform.Find("Icon_"+id),Is.Not.Null,id);
                            if(row!=null)CheckGalleryLabels114(card,row,size);
                        }
                        yield return CaptureCp1Evidence114("w4", size+(enchanted?"-enchanted":"-plain"),manifest,root);
                    }
                    finally { if(root!=null){root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject);} }
                }
                foreach(bool enchanted in new[]{false,true})
                for(int group=0;group<Cp1CardIds114.Length;group+=3)
                {
                    var fixture=OrdinaryShop114();
                    fixture.controllers.Clear();
                    foreach(string id in Cp1CardIds114.Skip(group).Take(3))
                    {
                        var item=BoundaryController(fixture,id,enchanted?"slotless":"none");
                        if(id=="C45")item.state.activeColor="blue";
                        if(id=="C56")item.state.growth=40;
                        fixture.controllers.Add(item);
                    }
                    yield return LoadOrdinaryShop114(fixture);
                    app.ApplyTheme11(ReviewTheme114,false);yield return W11Settle();
                    foreach(var item in fixture.controllers)
                    {
                        string label=item.definitionId+(enchanted?"-enchanted":"-plain");
                        string owner="Controller_"+item.instanceId;
                        var tip=Button(owner).GetComponent<Art07HoverTip>();
                        Assert.That(tip,Is.Not.Null,owner);
                        tip.show();yield return new WaitForSecondsRealtime(.15f);
                        Assert.That(HasActive("ContentTooltip"),Is.True,owner);
                        yield return CaptureCp1Evidence114("w4",label+"-hover",manifest);
                        tip.hide();
                        Click(owner);yield return new WaitForSecondsRealtime(.22f);
                        Assert.That(HasActive("DetailCard"),Is.True,owner);
                        yield return CaptureCp1Evidence114("w4",label+"-detail",manifest);
                        Click("CloseDialog");yield return new WaitForSecondsRealtime(.14f);
                    }
                }
                Assert.That(manifest.images.Count,Is.EqualTo(56));
            }
            finally { if(retained!=null)UnityEngine.Object.Destroy(retained); GameApp.CleanCapture11=wasClean; }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CP1_Picker_IdenticalNavigationAndThreeFaceSteps()
        {
            bool clean=GameApp.CleanCapture11;GameApp.CleanCapture11=true;
            try {yield return CapturePicker114();}
            finally {GameApp.CleanCapture11=clean;}
        }

        private IEnumerator CapturePicker114()
        {
            var fixture=OrdinaryShop114();yield return LoadOrdinaryShop114(fixture);
            var manifest=BeginCp1Evidence114();
            app.ApplyTheme11(ReviewTheme114,false);
            var die=app.Session.State.dice.OrderBy(d=>d.createdSerial).First(d=>app.Session.LegalUpgradeFaces("U03",d.dieId).Length>=2);
            var faces=app.Session.LegalUpgradeFaces("U03",die.dieId).Take(2).ToArray();
            Click("Study");yield return W11Settle();
            // Old UI buys pair immediately. Its comparable state is the open list before any purchase.
            if(HasActive("StudyConfirm114")){Click("StudyBuypair");yield return W11Settle();}
            yield return CaptureCp1Evidence114("w5","study",manifest);
            Click("CloseDialog");Click("CustomUpgrade111");yield return W11Settle();
            if(HasActive("CustomConfirm114")){Click("CustomBuyU06");yield return W11Settle();}
            yield return CaptureCp1Evidence114("w5","custom-upgrades",manifest);
            Click("CustomBuyU03");if(HasActive("CustomConfirm114"))Click("CustomConfirm114");
            Assert.That(app.FacePickStep14,Is.EqualTo("S1"));yield return W11Settle();
            yield return CaptureCp1Evidence114("w5","face-S1",manifest);
            Click("Target_"+die.dieId);Assert.That(app.FacePickStep14,Is.EqualTo("S2"));yield return W11Settle();
            yield return CaptureCp1Evidence114("w5","face-S2",manifest);
            Click("Face_"+faces[0]);Click("AddFace14");Click("Face_"+faces[1]);
            Assert.That(app.FacePickStep14,Is.EqualTo("S3"));yield return W11Settle();
            yield return CaptureCp1Evidence114("w5","face-S3",manifest);
            Click("CancelFacePick14");
        }
    }
}
