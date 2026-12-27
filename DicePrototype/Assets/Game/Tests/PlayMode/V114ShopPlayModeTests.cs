using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private IEnumerator PickerShot114(string label)
        {
            yield return new WaitForSecondsRealtime(.25f);
            yield return new WaitForEndOfFrame();
            string dir=Path.Combine(Application.dataPath,ReviewFolder114("../../artifacts/cache/v114/w5"),Screen.width+"x"+Screen.height);
            Directory.CreateDirectory(dir);
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(dir,label+".png"),image.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK_SwissPickerPaperKeepsCompleteBackgroundWords()
        {
            var fixture=W14ShopFixture(false);
            // p1.1.5 (TEST_CHANGES T-034): the probe is the five-character name 三条带一对 in the first goods row (OFFER_00007).
            // The three new cards changed this shop's draws: that row now holds 顺子 and 三条带一对 moved to OFFER_00008. The
            // two rows swap their contents, so the pickers meet the same word at the same place as before.
            var probe=fixture.shop.offers.Single(o=>o.offerId=="OFFER_00007");
            Assert.That(probe.category,Is.EqualTo("hand_upgrade"));
            var holder=fixture.shop.offers.SingleOrDefault(o=>o!=probe&&o.category=="hand_upgrade"&&string.IsNullOrEmpty(o.groupId)&&o.contentId=="full_house");
            if(holder!=null){holder.contentId=probe.contentId;var heldPrice=holder.basePrice;holder.basePrice=probe.basePrice;probe.basePrice=heldPrice;}
            else probe.basePrice=app.Config.Hand("full_house").baseUpgradePrice;
            probe.contentId="full_house";
            yield return W14Load(fixture);
            string prior = app.ThemeId11;
            try
            {
                app.ApplyTheme11("swiss");
                string folder = Path.Combine(ResolutionDir114, "picker-background", ReviewHead114(),
                    Screen.width+"x"+Screen.height, DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
                Directory.CreateDirectory(folder);
                IEnumerator Observe(string stage, bool pickerOpen)
                {
                    yield return W11Settle();
                    var shelf = W14Main.Find("ShopHands");
                    var title = shelf.Find("Product_OFFER_00007/Name").GetComponent<TextMeshProUGUI>();
                    var heading = shelf.Find("HandsTitle117").GetComponent<TextMeshProUGUI>();
                    // V1.1.7 (S1): in the narrow 牌型升级 zone the name ends left of the paper and stays whole; the line under it is
                    // the one the paper's edge would cut, so that line is the one that must be hidden whole.
                    var detail = shelf.Find("Product_OFFER_00007/ShortText11").GetComponent<TextMeshProUGUI>();
                    Assert.That(detail.text, Does.Contain(" → ×"));
                    Assert.That(title.text, Is.EqualTo("三条带一对"));
                    Assert.That(heading.text, Is.EqualTo("牌型升级"));
                    var frame = new ResolutionFrame114 { page=stage, theme=app.ThemeId11, width=Screen.width, height=Screen.height };
                    var capture = IsolateText114(new[]{title,heading,detail}, app.canvas.transform, frame, folder);
#if UNITY_EDITOR
                    // A visible selector cell can also paint across the hidden title's ROI.
                    // Preserve every live card's current pose for the three attribution frames.
                    var motions = app.canvas.GetComponentsInChildren<Art07ButtonMotion>(false);
                    Assert.That(motions, Does.Contain(title.GetComponentInParent<Art07ButtonMotion>()), stage);
                    var held = motions.Select(m=>m.HoldRenderedPoseForInk).ToArray();
                    try
                    {
                        foreach(var motion in motions) motion.HoldRenderedPoseForInk = true;
                        yield return capture;
                    }
                    finally
                    {
                        for(int i=0;i<motions.Length;i++) if(motions[i]) motions[i].HoldRenderedPoseForInk=held[i];
                    }
#else
                    yield return capture;
#endif
                    File.WriteAllText(Path.Combine(folder,stage+".json"), JsonUtility.ToJson(frame,true));
                    Assert.That(frame.issues, Is.Empty, stage+" "+string.Join("; ",frame.issues));
                    foreach (var label in new[]{title,heading,detail})
                    {
                        var own = frame.textAttribution.Single(t => t.path == ScenePath114(label.transform));
                        Assert.That(own.changedWhileRestored, Is.Zero, stage+" "+own.path);
                        Assert.That(own.truncated, Is.False, stage+" "+own.path);
                        Assert.That(own.characters.Count, Is.EqualTo(label.text.Count(c=>!char.IsWhiteSpace(c))));
                        // V1.1.8: the line is the change alone ("×6 → ×9.5") and may end left of the paper. It is whole then;
                        // where the paper reaches it, it is hidden whole. Never a cut one.
                        if (label==detail && pickerOpen)
                            Assert.That(own.characters.All(c=>c.inkPixels==0) || own.characters.All(c=>c.inkPixels>0), Is.True, stage+" has a cut-off background line");
                        else
                        {
                            Assert.That(own.characters.All(c=>c.inkPixels>0), Is.True, stage+" lost "+own.path);
                            if(label!=detail)Assert.That(frame.glyphs.Single(t=>t.path==own.path).inkHeight, Is.GreaterThanOrEqualTo(13), stage);
                        }
                    }
                }

                yield return Observe("shop",false);
                long sequence=app.Session.ActionSequence;
                Click("Study");yield return Observe("study",true);
                Click("StudyBuypair");
                Assert.That(Button("StudyConfirm114").interactable, Is.True);
                app.Refresh();yield return Observe("study-redrawn",true);
                Click("CloseDialog");yield return Observe("study-closed",false);
                Click("CustomUpgrade111");
                yield return Observe("custom",true);
                Click("CustomBuyU06");
                Assert.That(HasActive("CustomConfirm114"), Is.True);
                yield return Observe("custom-redrawn",true);
                Click("CloseDialog");yield return Observe("custom-closed",false);
                Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence));
                int used=app.Session.State.shop.selfStudyUsed, price=app.Session.GetStudyPrice("pair");
                long gold=app.Session.State.gold;
                Click("Study");Click("StudyBuypair");Click("StudyConfirm114");yield return WaitForIdle();
                Assert.That(app.Session.State.shop.selfStudyUsed, Is.EqualTo(used+1));
                Assert.That(app.Session.State.gold, Is.EqualTo(gold-price));
                yield return Observe("purchased",false);
            }
            finally { app.ApplyTheme11(prior); }
        }

        [Serializable] private sealed class PickerRect114
        {
            public string path, role, parentSpace;
            public Vector2[] screen, local;
            public bool raycastTarget;
        }
        [Serializable] private sealed class PickerGeometry114
        {
            public Rect paper;
            public List<PickerRect114> ordinary, open, closed;
        }
        // Store real hit rectangles and neighboring image/label rectangles independently
        // of the picker implementation. A shop card's face and its children sway together.
        private List<PickerRect114> PickerRects114()
        {
            var main=W14Main;
            var cam=TextCamera114(main.GetComponentInParent<Canvas>());
            var rows=new List<PickerRect114>();
            void Add(RectTransform rect,string role,bool raycast)
            {
                var parent=rect.parent;
                var face=parent && parent.GetComponent<Art07ButtonMotion>() ? parent.Find("Face") : null;
                var space=face && face!=rect ? face : parent;
                var corners=new Vector3[4];rect.GetWorldCorners(corners);
                rows.Add(new PickerRect114{path=ScenePath114(rect),role=role,parentSpace=ScenePath114(space),
                    screen=corners.Select(v=>RectTransformUtility.WorldToScreenPoint(cam,v)).ToArray(),
                    local=corners.Select(v=>(Vector2)space.InverseTransformPoint(v)).ToArray(),raycastTarget=raycast});
            }
            foreach(var graphic in main.GetComponentsInChildren<Graphic>(false))
            {
                if(graphic is TextMeshProUGUI t && !string.IsNullOrWhiteSpace(t.text))Add(t.rectTransform,"text",t.raycastTarget);
                if(graphic is Image image && image.sprite)Add(image.rectTransform,"image",image.raycastTarget);
            }
            foreach(var button in main.GetComponentsInChildren<UnityEngine.UI.Button>(false))
            {
                Add((RectTransform)button.transform,"button",false);
                if(button.targetGraphic)Add(button.targetGraphic.rectTransform,"hitGraphic",button.targetGraphic.raycastTarget);
            }
            return rows;
        }

        private sealed class PickerInkMask114
        {
            internal readonly HashSet<int> inside = new HashSet<int>();
            internal readonly HashSet<int> outside = new HashSet<int>();
            internal readonly Dictionary<int,(Color32 on,Color32 off)> fringe = new Dictionary<int,(Color32,Color32)>();
        }

        // Read the native on/off pair for a label whose ink changed. Physical pixel centers
        // distinguish a lost stroke under the paper from a changed antialiased pixel outside it.
        private static Dictionary<string,PickerInkMask114> PickerMasks114(ResolutionFrame114 frame, string folder,
            Rect paper, HashSet<string> paths)
        {
            var result = new Dictionary<string,PickerInkMask114>();
            Texture2D Read(string suffix)
            {
                var tex = new Texture2D(2,2,TextureFormat.RGBA32,false,true);
                Assert.That(ImageConversion.LoadImage(tex,File.ReadAllBytes(Path.Combine(folder,frame.page+suffix+".png"))),Is.True);
                Assert.That(new Vector2Int(tex.width,tex.height),Is.EqualTo(new Vector2Int(frame.width,frame.height)));
                return tex;
            }
            foreach(var group in frame.textAttribution.Where(t=>paths.Contains(t.path)).GroupBy(t=>t.batch))
            {
                int batch=group.Key;
                var on=Read(batch==0 ? "-on" : "-"+(batch-1)+"-restored");
                var off=Read("-"+batch+"-off");
                try
                {
                    foreach(var row in group)
                    {
                        var ink=new PickerInkMask114();
                        foreach(var c in row.characters)
                        {
                            var area=c.inspected;
                            if(area.width<=0 || area.height<=0)continue;
                            var a=on.GetPixels(area.x,area.y,area.width,area.height);
                            var b=off.GetPixels(area.x,area.y,area.width,area.height);
                            int found=0;
                            for(int j=0;j<a.Length;j++)
                            {
                                int x=area.x+j%area.width,y=area.y+j/area.width;
                                int difference=Difference114(a[j],b[j]);
                                if(difference==21 || difference==22)ink.fringe[y*frame.width+x]=((Color32)a[j],(Color32)b[j]);
                                if(difference<22)continue;
                                (paper.Contains(new Vector2(x+.5f,y+.5f))?ink.inside:ink.outside).Add(y*frame.width+x);
                                found++;
                            }
                            Assert.That(found,Is.EqualTo(c.inkPixels),frame.page+" PNG/attribution mismatch "+row.path+" #"+c.textIndex);
                        }
                        result.Add(row.path,ink);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(on); UnityEngine.Object.DestroyImmediate(off); }
            }
            return result;
        }

        private static bool NearPickerEdge114(TextMeshProUGUI label, Rect paper)
        {
            Rect box = ScreenAabb114(label.rectTransform, TextCamera114(label.canvas));
            float em = label.fontSize * label.canvas.rootCanvas.scaleFactor;
            bool Near(float lo, float hi, float p) => lo - em <= p && p <= hi + em;
            return (box.yMin - em <= paper.yMax && box.yMax + em >= paper.yMin &&
                    (Near(box.xMin, box.xMax, paper.xMin) || Near(box.xMin, box.xMax, paper.xMax))) ||
                   (box.xMin - em <= paper.xMax && box.xMax + em >= paper.xMin &&
                    (Near(box.yMin, box.yMax, paper.yMin) || Near(box.yMin, box.yMax, paper.yMax)));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK_BackgroundShelfWordsStayWholeThroughBothPickers(
            [ValueSource(nameof(MaterialThemes114))] string theme)
        {
            string prior=app.ThemeId11;
            bool priorClean=GameApp.CleanCapture11, priorMotion=UiKit.ReducedMotion, priorSway=Art07ButtonMotion.IdleSway072;
            var failures=new List<string>();
            string evidence=Environment.GetEnvironmentVariable("V114_RES_DIR");
            if(string.IsNullOrEmpty(evidence))evidence=Path.GetFullPath(Path.Combine(Application.dataPath,"../..","artifacts/cache/v114/resolution"));
            string folder=Path.Combine(evidence,"picker-shelf",ReviewHead114(),theme,
                Screen.width+"x"+Screen.height,DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
            Directory.CreateDirectory(folder);
            TestContext.WriteLine(folder);
            try
            {
                foreach (bool seeded in new[]{true,false})
                {
                    // The golden W14 shop is a debugger-created snapshot. The actual resolution
                    // run uses CleanCapture11 for the ordinary capacity text; keep the seeded run live.
                    GameApp.CleanCapture11 = seeded ? priorClean : true;
                    if (seeded)
                    {
                        var first=OrdinaryShop114();
                        Assert.That(first.seed,Is.EqualTo(5000u));
                        // p1.1.5 (TEST_CHANGES T-033): with C159-C161 in the card table the seed's first shelf is
                        // C21, C27, C101, C34 (W4 independent reference tools/v115_golden.py shelf(cfg, 5000, 1); the same
                        // procedure without the three new cards gives p1.1.4's C21, C29, C40, C114).
                        Assert.That(first.shop.offers.Where(o=>o.category=="controller").Take(2).Select(o=>o.contentId),
                            Is.EqualTo(new[]{"C21","C27"}));
                        yield return LoadOrdinaryShop114(first);
                    }
                    else yield return W14Load(W14ShopFixture(false));
                    app.ApplyTheme11(theme);
                    bool nativeSwissPose=seeded && theme=="swiss" && Screen.width==1600 && Screen.height==900;
                    UiKit.ReducedMotion = seeded ? (nativeSwissPose ? false : priorMotion) : true;
                    Art07ButtonMotion.IdleSway072 = nativeSwissPose || priorSway;
                    yield return W11Settle();
                    string word=seeded ? "每手能多交1颗" : "2233";
                    string field=seeded ? "ShortText11" : "Name";
                    TextMeshProUGUI[] Labels()
                    {
                        var title=W14Main.Find("ShopHands/HandsTitle117").GetComponent<TextMeshProUGUI>();
                        Assert.That(title.text,Is.EqualTo("牌型升级"));
                        var controls=new List<TextMeshProUGUI>{title};
                        foreach(string id in new[]{"ControllerCapacity07", "OwnedControllersTitle", "OwnedItemsTitle"})
                        {
                            // V1.1.8 (D6): the hint about the order appears with the second card; an empty label prints nothing.
                            var text=W14Main.Find("Build14/"+id).GetComponent<TextMeshProUGUI>();
                            if(id=="OwnedControllersTitle"&&string.IsNullOrWhiteSpace(text.text)){Assert.That(app.Session.State.controllers.Count,Is.LessThan(2),id);continue;}
                            controls.Add(text);
                        }
                        Assert.That(controls[1].text,Does.Contain("栏位"));
                        if(!seeded) Assert.That(controls[1].text,Does.StartWith("卡牌栏位 "),"ordinary W14 matrix label");
                        var offers=app.Session.State.shop.offers.Where(o=>o.category=="controller").Take(2).ToArray();
                        Assert.That(offers.Length,Is.EqualTo(2));
                        foreach(var offer in offers)
                        {
                            var card=W14Main.Find("Offer_"+offer.offerId);
                            var name=card.Find("Name").GetComponent<TextMeshProUGUI>();
                            var body=card.Find("ShortText11").GetComponent<TextMeshProUGUI>();
                            var expected=app.Config.Controller(offer.contentId);
                            Assert.That(name.text.Replace("\n",""),Is.EqualTo(expected.displayName));
                            Assert.That(body.text.Replace("\n","").Replace(" ",""),Is.EqualTo(expected.faceText.Replace(" ","")));
                            controls.Add(name);controls.Add(body);
                        }
                        Assert.That(controls.Single(t=>t.transform.parent.name=="Offer_OFFER_00001" && t.name==field).text.Replace("\n",""),Is.EqualTo(word));
                        return controls.ToArray();
                    }
                    long sequence=app.Session.ActionSequence;
                    foreach (string entry in new[]{"Study","CustomUpgrade111"})
                    {
                        string key=(seeded?"seed5000":"normal-fixture")+"-"+entry;
                        // At the positive end of its natural sway the Swiss 900p category used to
                        // disappear behind a paper starting at x=133.333 although its last ink
                        // center was at x=132.5. Open at that measured pose; never set its tilt.
                        TextMeshProUGUI marginal=null;
                        float angleBefore=0;
                        float Angle(TextMeshProUGUI text)
                        {
                            var corners=new Vector3[4];text.rectTransform.GetWorldCorners(corners);
                            var cam=TextCamera114(text.canvas);
                            var baseline=RectTransformUtility.WorldToScreenPoint(cam,corners[3])-
                                RectTransformUtility.WorldToScreenPoint(cam,corners[0]);
                            return Mathf.Atan2(baseline.y,baseline.x)*Mathf.Rad2Deg;
                        }
                        if(nativeSwissPose && entry=="CustomUpgrade111")
                        {
                            // V1.1.7 (S1): the good nearest the paper's left edge is the first bar of 牌型升级 (it was the first item's
                            // category label); its name is held at the same measured tilt.
                            marginal=W14Main.Find("ShopHands").Cast<Transform>().First(g=>g.gameObject.activeSelf&&g.name.StartsWith("Product_",StringComparison.Ordinal)).Find("Name").GetComponent<TextMeshProUGUI>();
                            Assert.That(app.Config.handDefinitions.Select(h=>h.displayName).Concat(app.Config.colorDefinitions.Select(c=>c.displayName)),Does.Contain(marginal.text));
                            float deadline=Time.realtimeSinceStartup+2*Art07ButtonMotion.IdleSwayPeriod072+1;
                            while((angleBefore=Angle(marginal))<.580f || angleBefore>.589f)
                            {
                                Assert.That(Time.realtimeSinceStartup,Is.LessThan(deadline),"natural Swiss shop tilt was "+angleBefore);
                                yield return new WaitForEndOfFrame();
                            }
                        }
                        var geometry=new PickerGeometry114 { ordinary=PickerRects114() };
                        var ordinary = new HashSet<string>(W14Main.GetComponentsInChildren<TextMeshProUGUI>(false)
                            .Where(t=>t.isActiveAndEnabled && !t.canvasRenderer.cull && t.canvasRenderer.GetInheritedAlpha()>.01f &&
                                t.color.a>.01f && !string.IsNullOrWhiteSpace(t.text)).Select(t=>ScenePath114(t.transform)));
                        Click(entry);
                        yield return W11Settle();
                        var required=Labels();
                        if(marginal)
                        {
                            float opened=Angle(marginal);
                            Assert.That(opened,Is.EqualTo(angleBefore).Within(.001f),"shop face retained at the paper-opening pose");
                            required=required.Concat(new[]{marginal}).ToArray();
                            File.WriteAllText(Path.Combine(folder,key+"-natural-pose.txt"),FormattableString.Invariant(
                                $"actualBeforeDegrees={angleBefore:R}\nactualOpenDegrees={opened:R}\nauthoredSwayLimit={Art07ButtonMotion.IdleSwayDegrees072:R}\n"));
                        }
                        var requiredPaths=new HashSet<string>(required.Select(t=>ScenePath114(t.transform)));
                        var sheet=FindActive<RectTransform>("PickerPaper114");
                        var paperBox=ScreenAabb114(sheet,TextCamera114(required[0].canvas));
                        geometry.paper=paperBox;geometry.open=PickerRects114();
                        var labels=required.Concat(W14Main.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>
                            ordinary.Contains(ScenePath114(t.transform)) && NearPickerEdge114(t,paperBox))).Distinct().ToArray();
                        var relative=labels.Select(t=>ScenePath114(t.transform).Substring(ScenePath114(W14Main).Length+1)).ToArray();
                        var actuallyPrinted=new Dictionary<string,int[]>();
                        var panel=FindActive<RectTransform>("Dialog");
                        var panelGroup=panel.GetComponent<CanvasGroup>() ?? panel.gameObject.AddComponent<CanvasGroup>();
                        float paperAlpha=panelGroup.alpha;
                        Assert.That(paperAlpha,Is.GreaterThan(.99f),key);
                        var texts=labels.Select(t=>t.GetComponent<CanvasGroup>()).ToArray();
                        var alpha=texts.Select(g=>g ? g.alpha : 1f).ToArray();
#if UNITY_EDITOR
                        // A selector cell can paint directly over a hidden shelf label. Hold its
                        // rendered pose too, so its lettering cannot contaminate that label's ROI.
                        var motions=app.canvas.GetComponentsInChildren<Art07ButtonMotion>(false);
                        var poses=motions.Select(m=>m.HoldRenderedPoseForInk).ToArray();
#endif
                        var shots=new List<ResolutionFrame114>();
                        IEnumerator Observe(string phase)
                        {
                            yield return new WaitForEndOfFrame();
                            var f=new ResolutionFrame114 {page=key+"-"+phase,theme=theme,width=Screen.width,height=Screen.height};
                            yield return IsolateText114(labels,app.canvas.transform,f,folder);
                            File.WriteAllText(Path.Combine(folder,f.page+".json"),JsonUtility.ToJson(f,true));
                            if(phase!="with-paper")failures.AddRange(f.issues.Select(s=>key+" "+phase+" "+s));
                            shots.Add(f);
                        }
                        try
                        {
#if UNITY_EDITOR
                            foreach(var m in motions)m.HoldRenderedPoseForInk=true;
#endif
                            yield return Observe("as-drawn");
                            // Expose only the measured labels, first behind the real paper, then
                            // without the paper at the identical held pose and scrim opacity.
                            foreach(var g in texts)if(g)g.alpha=1;
                            yield return Observe("with-paper");
                            panelGroup.alpha=0;
                            yield return Observe("without-paper");
                        }
                        finally
                        {
                            panelGroup.alpha=paperAlpha;
                            for(int i=0;i<texts.Length;i++)if(texts[i])texts[i].alpha=alpha[i];
#if UNITY_EDITOR
                            for(int i=0;i<motions.Length;i++)if(motions[i])motions[i].HoldRenderedPoseForInk=poses[i];
#endif
                        }
                        var drawn=shots[0].textAttribution.ToDictionary(t=>t.path);
                        var forced=shots[1].textAttribution.ToDictionary(t=>t.path);
                        var clearFrame=shots[2].textAttribution.ToDictionary(t=>t.path);
                        var opacity=labels.Select((t,i)=>(path:ScenePath114(t.transform),value:alpha[i])).ToDictionary(p=>p.path,p=>p.value);
                        bool SameInk(TextAttribution114 a,TextAttribution114 b) => a.characters.Select(c=>(c.ink,c.inkPixels))
                            .SequenceEqual(b.characters.Select(c=>(c.ink,c.inkPixels)));
                        var repeated=new HashSet<string>(forced.Keys.Where(p=>opacity[p]==1f &&
                            !SameInk(drawn[p],forced[p]) && drawn[p].characters.All(c=>c.inkPixels>0) &&
                            drawn[p].characters.Select(c=>(c.textIndex,c.inspected,c.ink)).SequenceEqual(
                                forced[p].characters.Select(c=>(c.textIndex,c.inspected,c.ink)))));
                        var changed=new HashSet<string>(forced.Keys.Where(path=>
                            forced[path].characters.Any(c=>c.inkPixels>0) && forced[path].characters.Where((c,i)=>
                                c.ink!=clearFrame[path].characters[i].ink || c.inkPixels!=clearFrame[path].characters[i].inkPixels).Any()));
                        changed.UnionWith(repeated);
                        var actualMasks=PickerMasks114(shots[0],folder,paperBox,repeated);
                        var forcedMasks=PickerMasks114(shots[1],folder,paperBox,changed);
                        var clearMasks=PickerMasks114(shots[2],folder,paperBox,changed);
                        var edgeRows=new List<string>{"label\tleft\tbottom\tright\ttop\tclearInsideAbsentWithPaper\tprintedOutsideWithPaper"};
                        var exterior=new List<string>{"label\tx\ty\tactualContrast\tforcedContrast\tsameHiddenRgb\tvisibleRgbDelta\toriginalAlpha"};
                        foreach(var label in labels)
                        {
                            string path=ScenePath114(label.transform);
                            var seen=shots.Select(f=>f.textAttribution.Single(t=>t.path==path)).ToArray();
                            var actual=seen[0].characters;var painted=seen[1].characters;var clear=seen[2].characters;
                            actuallyPrinted[path]=clear.Where(c=>c.inkPixels>0).Select(c=>c.textIndex).ToArray();
                            if(seen.Any(r=>r.changedWhileRestored!=0) || seen.Any(r=>r.truncated!=seen[2].truncated) ||
                                (requiredPaths.Contains(path) && seen[2].truncated))
                            {
                                failures.Add(key+" invalid measurement "+path+" "+
                                    string.Join(", ",seen.Select(r=>$"changed={r.changedWhileRestored} truncated={r.truncated}")));
                                continue;
                            }
                            if(requiredPaths.Contains(path))
                            {
                                Assert.That(clear.Count,Is.EqualTo(label.text.Count(c=>!char.IsWhiteSpace(c))),key);
                                Assert.That(clear.All(c=>c.inkPixels>0),Is.True,key+" missing baseline ink "+path);
                            }
                            // A naturally unprinted glyph on the shop is not new clipping by the paper.
                            // Compare each instance with its own forced-visible rendering at this pose.
                            int insideLost=0, outsideStillPrinted=0;
                            if(changed.Contains(path))
                            {
                                insideLost=clearMasks[path].inside.Count(px=>!forcedMasks[path].inside.Contains(px));
                                outsideStillPrinted=forcedMasks[path].outside.Count;
                                edgeRows.Add(FormattableString.Invariant($"{path}\t{paperBox.xMin:R}\t{paperBox.yMin:R}\t{paperBox.xMax:R}\t{paperBox.yMax:R}\t{insideLost}\t{outsideStillPrinted}"));
                            }
                            bool cut=insideLost>0 && outsideStillPrinted>0;
                            bool exteriorOnly=false;
                            if(repeated.Contains(path) && actualMasks[path].inside.SetEquals(forcedMasks[path].inside) &&
                                clearMasks[path].inside.SetEquals(forcedMasks[path].inside))
                            {
                                var a=actualMasks[path];var b=forcedMasks[path];
                                var diff=new HashSet<int>(a.outside);diff.SymmetricExceptWith(b.outside);
                                exteriorOnly=diff.Count>0;
                                foreach(var at in diff)
                                {
                                    if(!a.fringe.TryGetValue(at,out var p) || !b.fringe.TryGetValue(at,out var q))
                                    { exteriorOnly=false;continue; }
                                    int visible=Difference114(p.on,q.on);
                                    bool sameHidden=Difference114(p.off,q.off)==0;
                                    exteriorOnly &= sameHidden && visible==1;
                                    exterior.Add(FormattableString.Invariant($"{path}\t{at%Screen.width}\t{at/Screen.width}\t{Difference114(p.on,p.off)}\t{Difference114(q.on,q.off)}\t{sameHidden}\t{visible}\t{opacity[path]:R}"));
                                }
                            }
                            if(cut && painted.Any(c=>c.inkPixels>0))
                            {
                                if(actual.Any(c=>c.inkPixels>0))failures.Add(key+" still prints a cut word "+path+" "+label.text);
                            }
                            else if(!SameInk(seen[0],seen[1]) && !exteriorOnly)
                                failures.Add(key+" lost intact background ink "+path+" "+label.text);
                            if(label.name=="HandsTitle117" && !actual.All(c=>c.inkPixels>0))failures.Add(key+" lost the four-letter heading");
                            if(label==marginal && !actual.All(c=>c.inkPixels>0))failures.Add(key+" lost the complete naturally tilted "+label.text);
                        }
                        File.WriteAllLines(Path.Combine(folder,key+"-edge.tsv"),edgeRows);
                        File.WriteAllLines(Path.Combine(folder,key+"-exterior.tsv"),exterior);
                        Click("CloseDialog");yield return W11Settle();
                        geometry.closed=PickerRects114();
                        var shapeDir=Path.Combine(folder,"geometry");Directory.CreateDirectory(shapeDir);
                        File.WriteAllText(Path.Combine(shapeDir,key+".json"),JsonUtility.ToJson(geometry));
                        var reopened=relative.Select(path=>W14Main.Find(path).GetComponent<TextMeshProUGUI>()).ToArray();
                        var restored=new ResolutionFrame114 {page=key+"-closed",theme=theme,width=Screen.width,height=Screen.height};
#if UNITY_EDITOR
                        var closedMotions=reopened.SelectMany(t=>t.GetComponentsInParent<Art07ButtonMotion>()).Distinct().ToArray();
                        var closedPoses=closedMotions.Select(m=>m.HoldRenderedPoseForInk).ToArray();
                        try
                        {
                            foreach(var motion in closedMotions)motion.HoldRenderedPoseForInk=true;
                            yield return IsolateText114(reopened,app.canvas.transform,restored,folder);
                        }
                        finally
                        {
                            for(int i=0;i<closedMotions.Length;i++)if(closedMotions[i])closedMotions[i].HoldRenderedPoseForInk=closedPoses[i];
                        }
#else
                        yield return IsolateText114(reopened,app.canvas.transform,restored,folder);
#endif
                        File.WriteAllText(Path.Combine(folder,restored.page+".json"),JsonUtility.ToJson(restored,true));
                        failures.AddRange(restored.issues.Select(s=>key+" close "+s));
                        foreach(var label in restored.textAttribution)
                        {
                            var printed=new HashSet<int>(label.characters.Where(c=>c.inkPixels>0).Select(c=>c.textIndex));
                            Assert.That(actuallyPrinted[label.path].All(printed.Contains),Is.True,key+" missing restored ink "+label.path);
                            if(requiredPaths.Contains(label.path)) Assert.That(label.characters.All(c=>c.inkPixels>0),Is.True,key+" close "+label.path);
                        }
                    }
                    Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence));
                }
            }
            finally
            {
                GameApp.CleanCapture11=priorClean;app.ApplyTheme11(prior);UiKit.ReducedMotion=priorMotion;Art07ButtonMotion.IdleSway072=priorSway;
            }
            Assert.That(failures,Is.Empty,string.Join("\n",failures));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK01_StudySelectionAndQuote()
        {
            var fixture=ShopBoundaryFixture();
            yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            long gold=app.Session.State.gold, sequence=app.Session.ActionSequence;
            int used=app.Session.State.shop.selfStudyUsed, price=app.Session.GetStudyPrice("pair");
            Click("Study");Click("StudyBuypair");
            Assert.That(app.Session.State.gold,Is.EqualTo(gold));
            Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence));
            Assert.That(app.Session.State.shop.selfStudyUsed,Is.EqualTo(used));
            Assert.That(InformationText07("StudyTitle114"),Is.EqualTo(app.Config.Hand("pair").displayName));
            yield return PickerShot114("study");
            var confirmation = Button("StudyConfirm114").onClick;
            Click("StudyConfirm114");yield return WaitForIdle();
            confirmation.Invoke();
            yield return WaitForIdle();
            Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence+1));
            Assert.That(app.Session.State.gold,Is.EqualTo(gold-price));
            Assert.That(app.Session.State.shop.selfStudyUsed,Is.EqualTo(used+1));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK02_AllTenUpgradesShowPriceAndRealChange()
        {
            var fixture=ShopBoundaryFixture();
            yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            string stable=StateJson();
            Click("CustomUpgrade111");
            var options=app.Session.CustomDieUpgradeOptions(); Assert.That(options.Length,Is.EqualTo(10));
            var grid=FindActive<RectTransform>("CustomUpgradeList111");
            Assert.That(grid.GetComponentInParent<ScrollRect>(),Is.Null);
            var field=typeof(Art073DieView).GetField("die",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(var option in options)
            {
                var cell=(RectTransform)Button("CustomBuy"+option.upgradeId).transform;
                Assert.That(Art073Inside(V06ScreenRect(cell),V06ScreenRect(grid)),Is.True,option.upgradeId);
                Click(cell.name);yield return null;yield return new WaitForEndOfFrame();
                Assert.That(Button("CustomConfirm114").interactable,Is.EqualTo(option.error==null));
                Assert.That(option.hasTarget, Is.True, "The standard-die fixture must exercise " + option.upgradeId);
                if(option.upgradeId=="U01"||option.upgradeId=="U02"||option.upgradeId=="U10")
                {
                    // V1.1.8 (DEEP_PAGES 2): these change how likely a face is, which two pictures of the die cannot show: one column a
                    // face, before and after, drawn in the proportions of what the session commits.
                    Assert.That(HasActive("Before114")||HasActive("After114"),Is.False,option.upgradeId);
                    var chances=new GameSession(app.Config,new MemorySaveStore(),app.Session.State);
                    var own=chances.State.dice.Where(d=>d.lifetime=="permanent").OrderBy(d=>d.createdSerial).First(d=>chances.LegalUpgradeFaces(option.upgradeId,d.dieId).Length>0);
                    var bought=chances.Execute(new SessionCommand {commandId="preview-check-"+option.upgradeId,expectedActionSequence=chances.ActionSequence,
                        kind=CommandKind.CustomDieUpgrade,upgradeId=option.upgradeId,targetDieId=own.dieId,targetFaceIds=chances.LegalUpgradeFaces(option.upgradeId,own.dieId).Take(1).ToArray()});
                    Assert.That(bought.accepted,Is.True,option.upgradeId+" "+bought.error);
                    var probability=typeof(GameApp).GetMethod("FaceProbability",BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic);
                    int[] was=(int[])probability.Invoke(app,new object[]{own}),now=(int[])probability.Invoke(app,new object[]{chances.State.dice.Single(d=>d.dieId==own.dieId)});
                    Assert.That(now,Is.Not.EqualTo(was),option.upgradeId);float unit=0;
                    for(int i=0;i<own.faces.Length;i++)
                    {
                        float low=FindActive<RectTransform>("ChanceBefore118_"+i).rect.height,high=FindActive<RectTransform>("ChanceAfter118_"+i).rect.height;
                        if(i==0)unit=low/was[0];
                        Assert.That(low,Is.EqualTo(was[i]*unit).Within(.6f),option.upgradeId+" before, face "+i);Assert.That(high,Is.EqualTo(now[i]*unit).Within(.6f),option.upgradeId+" after, face "+i);
                        Assert.That(HasActive("ChanceFace118_"+i),Is.True,option.upgradeId+" face "+i);
                    }
                    int most=Enumerable.Range(0,was.Length).OrderByDescending(i=>Math.Abs(now[i]-was[i])).ThenBy(i=>i).First();
                    Assert.That(InformationText07("ChanceChange118"),Is.EqualTo(PlayerNumberFormat.Percent(was[most],10000)+" → "+PlayerNumberFormat.Percent(now[most],10000)),option.upgradeId);
                    continue;
                }
                var before=FindActive<Art073DieView>("Before114");
                var after=FindActive<Art073DieView>("After114");
                Assert.That(before.IsShown && after.IsShown,Is.True,option.upgradeId);
                var a=(DieInstance)field.GetValue(before);var b=(DieInstance)field.GetValue(after);
                var simulation = new GameSession(app.Config, new MemorySaveStore(), app.Session.State);
                var targets = option.maxSelectableFaces == 0 ? Array.Empty<string>() : simulation.LegalUpgradeFaces(option.upgradeId, a.dieId).Take(1).ToArray();
                var receipt = simulation.Execute(new SessionCommand {
                    commandId = "preview-check-" + option.upgradeId, expectedActionSequence = simulation.ActionSequence,
                    kind = CommandKind.CustomDieUpgrade, upgradeId = option.upgradeId, targetDieId = a.dieId, targetFaceIds = targets
                });
                Assert.That(receipt.accepted, Is.True, option.upgradeId + " " + receipt.error);
                var committed = simulation.State.dice.Single(d => d.dieId == a.dieId);
                Assert.That(b.isGlass, Is.EqualTo(committed.isGlass), option.upgradeId);
                CollectionAssert.AreEqual(committed.faces.Select(f => JsonUtility.ToJson(f)), b.faces.Select(f => JsonUtility.ToJson(f)), option.upgradeId);
                Assert.That(JsonUtility.ToJson(b),Is.Not.EqualTo(JsonUtility.ToJson(a)),option.upgradeId);
                if(option.upgradeId=="U06")
                {
                    Assert.That(b.faces.Count(f=>f.isGold),Is.EqualTo(a.faces.Count(f=>f.isGold)+1));
                    yield return PickerShot114("custom-upgrades");
                }
                if(option.upgradeId=="U05")Assert.That(b.isGlass,Is.True);
            }
            Assert.That(StateJson(),Is.EqualTo(stable));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK_U06_IllegalGoldFaceKeepsBothDiceUnchanged()
        {
            var fixture = ShopBoundaryFixture();
            var die = fixture.dice[0];
            die.faces[0].isGold = true;
            die.faces[0].baseWeight = 2;
            yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            string original = StateJson();
            Assert.That(app.Session.IsUpgradeTargetLegal("U06", die.dieId, "F01"), Is.False);
            Assert.That(app.Session.IsUpgradeTargetLegal("U06", die.dieId, "F02"), Is.True);
            Click("CustomUpgrade111"); Click("CustomBuyU06"); Click("CustomConfirm114");
            Click("Target_" + die.dieId); Click("Face_F01");
            foreach (int choices in new[]{1, 2})
            {
                if (choices == 2) { Click("AddFace14"); Click("Face_F02"); }
                yield return Art073Settle();
                Assert.That(app.FacePickStep14, Is.EqualTo("S3"));
                Assert.That(Button("ConfirmPurchase").interactable, Is.False);
                var field = typeof(Art073DieView).GetField("die", BindingFlags.Instance | BindingFlags.NonPublic);
                var before = (DieInstance)field.GetValue(FindActive<Art073DieView>("FacePickDie14"));
                var after = (DieInstance)field.GetValue(FindActive<Art073DieView>("After114"));
                CollectionAssert.AreEqual(before.faces.Select(f => JsonUtility.ToJson(f)), after.faces.Select(f => JsonUtility.ToJson(f)));
                Assert.That(InformationText07("PurchasePreviewBody"), Does.Contain("保持原样"));
                Assert.That(StateJson(), Is.EqualTo(original));
            }
            Click("CancelFacePick14");
            Assert.That(StateJson(), Is.EqualTo(original));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK03_BothPickersHaveOnePrimaryAndVisibleText()
        {
            yield return LoadBoundaryFixture(ShopBoundaryFixture());ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            foreach(var entry in new[]{"Study","CustomUpgrade111"})
            {
                Click(entry);yield return new WaitForSecondsRealtime(.25f);
                Canvas.ForceUpdateCanvases();
                var panel=FindActive<RectTransform>("Dialog");
                Assert.That(panel.GetComponentsInChildren<Button>().Count(b=>b.interactable&&W11PrimaryColoured(b.targetGraphic.color)),Is.EqualTo(1),entry);
                var failures=new List<string>();var drawOrder=app.canvas.GetComponentsInChildren<Graphic>(false);
                foreach(var label in panel.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>!string.IsNullOrWhiteSpace(t.text)))
                {
                    label.ForceMeshUpdate();
                    if (label.isTextTruncated || label.isTextOverflowing)
                        failures.Add($"{entry}/{label.name} '{label.text}' overflows {label.rectTransform.rect.size}, preferred {label.preferredWidth:F1} × {label.preferredHeight:F1}");
                    var ink=W13GlyphCheck(label,entry,drawOrder,failures);
                    Assert.That(ink.Count(),Is.GreaterThan(0),entry+"/"+label.name);
                    Assert.That(ink.All(rect=>Art073Inside(rect,V06ScreenRect(panel))),Is.True,label.name);
                }
                if (entry == "CustomUpgrade111")
                {
                    foreach (var option in app.Session.CustomDieUpgradeOptions())
                    {
                        string id = option.upgradeId;
                        var seen = new List<Rect>();
                        foreach (string part in new[] { "CustomName", "CustomPrice", "CustomNote", "CustomShort" })
                        {
                            // V1.1.8 (DEEP_PAGES 2): a reason stands only on an upgrade that cannot be bought.
                            if (part == "CustomNote" && !HasActive(part + id)) { Assert.That(option.error, Is.Null, id); continue; }
                            var glyphs = W11bGlyphRects(FindActive<TextMeshProUGUI>(part + id));
                            if (glyphs.Any(glyph => seen.Any(prior => prior.Overlaps(glyph))))
                                failures.Add($"{id}/{part} overlaps text in the same tile");
                            seen.AddRange(glyphs);
                        }
                    }
                }
                Assert.That(failures,Is.Empty,string.Join("\n",failures));
                Click("CloseDialog");yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK04_CustomTwoFacePreviewAndCancel()
        {
            var fixture=ShopBoundaryFixture();yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            string stable=StateJson();
            var die=app.ViewState.dice.OrderBy(d=>d.createdSerial).First(d=>app.Session.LegalUpgradeFaces("U03",d.dieId).Length>=2);
            var faces=app.Session.LegalUpgradeFaces("U03",die.dieId).Take(2).ToArray();
            Click("CustomUpgrade111");Click("CustomBuyU03");Click("CustomConfirm114");
            Assert.That(app.FacePickStep14,Is.EqualTo("S1"));yield return PickerShot114("face-S1");
            Click("Target_"+die.dieId);Assert.That(app.FacePickStep14,Is.EqualTo("S2"));yield return PickerShot114("face-S2");
            Click("Face_"+faces[0]);Click("AddFace14");Click("Face_"+faces[1]);
            Assert.That(app.FacePickStep14,Is.EqualTo("S3"));yield return PickerShot114("face-S3");
            Assert.That(FindActive<Art073DieView>("FacePickDie14").IsShown,Is.True);
            var rendered=FindActive<Art073DieView>("After114");Assert.That(rendered.IsShown,Is.True);
            var after=(DieInstance)typeof(Art073DieView).GetField("die",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(rendered);
            Assert.That(after.faces.Where(f=>faces.Contains(f.faceId)).All(f=>f.baseColor=="red"),Is.True);
            Click("CancelFacePick14");Assert.That(StateJson(),Is.EqualTo(stable));
        }
    }
}
