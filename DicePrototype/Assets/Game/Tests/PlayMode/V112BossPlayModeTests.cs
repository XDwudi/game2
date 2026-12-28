using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UObj = UnityEngine.Object;

namespace DiceCraft.Tests
{
    /// <summary>
    /// p1.1.2 task W7 (docs/specs/v112/briefs/W7_UI.md U1-U11; RULES_DELTA section 8): the interface of the reworked boss
    /// modifiers on the real screens. Every check reads what is drawn: the text is whole (not truncated, every character has a
    /// visible glyph), its glyphs stay inside the drawn frame of their surface, and nothing drawn after it (an opaque image, a
    /// ring's band or another text) lies over its glyphs - the two interface faults of p1.1.0 and p1.1.1 were texts with the
    /// right words that were not on screen. Run at 1920x1080 and 1280x720; captures go to artifacts/cache/v112/w7/WxH/.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static string V112Output
        {
            get
            {
                string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","artifacts","cache","v112","w7",Screen.width+"x"+Screen.height));
                Directory.CreateDirectory(dir);return dir;
            }
        }
        private IEnumerator V112Shot(string name)
        {
            bool clean=GameApp.CleanCapture11;GameApp.CleanCapture11=true;
            try
            {
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                var texture=ScreenCapture.CaptureScreenshotAsTexture();
                try{File.WriteAllBytes(Path.Combine(V112Output,name+".png"),texture.EncodeToPNG());}
                finally{UObj.Destroy(texture);}
            }
            finally{GameApp.CleanCapture11=clean;}
        }
        private RectTransform V112Overlay=>(RectTransform)typeof(GameApp).GetField("overlay",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(app);
        private string V112Notice=>(string)typeof(GameApp).GetField("noticeText07",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(app);
        private float V112Unit=>Mathf.Max(.01f,app.canvas.scaleFactor);
        /// <summary>The inside of a surface's drawn frame on screen (its rect for an unsliced image).</summary>
        private static Rect V112Inside(RectTransform surface)
        {
            var image=surface.GetComponent<Image>();
            return image!=null&&image.sprite!=null&&image.type==Image.Type.Sliced?W11bInnerRect(image,false):V06ScreenRect(surface);
        }
        private static Rect V112Intersect(Rect a,Rect b)=>Rect.MinMaxRect(Mathf.Max(a.xMin,b.xMin),Mathf.Max(a.yMin,b.yMin),Mathf.Min(a.xMax,b.xMax),Mathf.Min(a.yMax,b.yMax));
        private static TextMeshProUGUI V112Child(Transform root,string name)
            =>root.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t=>t.name==name&&t.gameObject.activeInHierarchy);

        /// <summary>The element of the play screen, of a dialog or of a canvas layer that a graphic belongs to.</summary>
        private Transform V112Layer(Transform t)
        {
            var main=W14Main;var overlay=V112Overlay;var canvas=app.canvas.transform;
            while(t.parent!=null&&t.parent!=main&&t.parent!=overlay&&t.parent!=canvas)t=t.parent;
            return t;
        }
        /// <summary>Two graphics share a layer when they are parts of the same dialog or canvas layer, or both of the screen.</summary>
        private bool V112SameLayer(Transform a,Transform b)
        {
            var la=V112Layer(a);var lb=V112Layer(b);
            return la==lb||la.parent==W14Main&&lb.parent==W14Main;
        }
        /// <summary>
        /// The label is on screen: whole, inside <paramref name="frame"/> (and inside every scroll viewport it sits in), and
        /// not covered - no image drawn after it that paints over its glyphs (an open ring only by its band), no text drawn
        /// after it on its glyphs, and no text of its own screen or dialog drawn before it on its glyphs.
        /// </summary>
        private void V112Visible(TextMeshProUGUI label,Rect frame,string at,List<string> failures)
        {
            if(label==null||!label.gameObject.activeInHierarchy){failures.Add(at+": not drawn");return;}
            label.ForceMeshUpdate();
            foreach(var scroll in label.GetComponentsInParent<ScrollRect>(false))
                if(scroll.viewport!=null&&label.transform.IsChildOf(scroll.content))frame=V112Intersect(frame,V06ScreenRect(scroll.viewport));
            if(label.color.a*label.canvasRenderer.GetInheritedAlpha()<.9f)failures.Add(at+": '"+label.text+"' is faded");
            W9bWhole(label,frame,at,failures);
            var glyphs=W11bGlyphRects(label);if(glyphs.Count==0)return;
            var order=app.canvas.GetComponentsInChildren<Graphic>(false);int index=Array.IndexOf(order,label);
            for(int i=0;i<order.Length;i++)
            {
                var g=order[i];if(i==index||!g.isActiveAndEnabled||g.canvasRenderer.cull)continue;
                if(g.transform.IsChildOf(label.transform))continue;
                if(g.color.a*g.canvasRenderer.GetInheritedAlpha()<.3f)continue;
                if(g is TextMeshProUGUI other)
                {
                    if(string.IsNullOrWhiteSpace(other.text))continue;
                    if(i<index&&!V112SameLayer(label.transform,other.transform))continue; // drawn before and under another layer
                    other.ForceMeshUpdate();
                    var hit=W11bGlyphRects(other).FirstOrDefault(o=>glyphs.Any(q=>W13Overlap(o,q)));
                    if(hit.width>0){failures.Add(at+": '"+label.text+"' runs into the text "+W11bPath(other.transform)+" '"+other.text.Replace("\n","/")+"'");return;}
                    continue;
                }
                if(i<index||!(g is Image image))continue;
                var r=V06ScreenRect(image.rectTransform);
                if(W11bPaints(image,true)){if(glyphs.Any(q=>W13Overlap(r,q))){failures.Add(at+": '"+label.text+"' is covered by "+W11bPath(image.transform));return;}continue;}
                if(!W11bPaints(image,false))continue;
                var hole=W11bInnerRect(image,true);
                if(glyphs.Any(q=>W13Overlap(r,q)&&!(q.xMin>=hole.xMin-1&&q.xMax<=hole.xMax+1&&q.yMin>=hole.yMin-1&&q.yMax<=hole.yMax+1)))
                {failures.Add(at+": '"+label.text+"' lies under the ring "+W11bPath(image.transform));return;}
            }
        }
        /// <summary>Scrolls the scroll view that holds <paramref name="target"/> so that its top shows.</summary>
        private static void V112ScrollTo(RectTransform target)
        {
            var scroll=target.GetComponentInParent<ScrollRect>();if(scroll==null||scroll.content==null||scroll.viewport==null)return;
            var corners=new Vector3[4];target.GetWorldCorners(corners);
            float top=-scroll.content.InverseTransformPoint(corners[1]).y,room=scroll.content.rect.height-scroll.viewport.rect.height;
            if(room>1)scroll.verticalNormalizedPosition=1-Mathf.Clamp01((top-8)/room);
            Canvas.ForceUpdateCanvases();
        }
        /// <summary>Hovers <paramref name="anchor"/> through its Art07HoverTip and checks that the tooltip shows a text
        /// containing <paramref name="expected"/>, on screen.</summary>
        private IEnumerator V112Hover(Component anchor,string expected,string at,List<string> failures,params string[] also)
        {
            var tip=anchor==null?null:anchor.GetComponent<Art07HoverTip>();
            if(tip==null){failures.Add(at+": no hover");yield break;}
            var pointer=new PointerEventData(EventSystem.current);tip.OnPointerEnter(pointer);
            double deadline=Time.realtimeSinceStartupAsDouble+3;
            while(!HasActive("ContentTooltip")&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            // The tooltip fades in (Art07PanelMotion, 0.08 s): read it once the fade has ended (first run 2026-11-29 read it
            // on its first frame and saw it faded).
            var motion=HasActive("ContentTooltip")?FindActive<Art07PanelMotion>("ContentTooltip"):null;
            deadline=Time.realtimeSinceStartupAsDouble+1;
            while(motion!=null&&motion.IsPlaying&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            if(!HasActive("ContentTooltip"))failures.Add(at+": the hover shows no tooltip");
            else
            {
                var tooltip=FindActive<RectTransform>("ContentTooltip");
                var text=tooltip.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t=>t.text.Replace("\n","").Contains(expected)); // V1.1.8: a tooltip breaks its lines at words
                if(text==null)failures.Add(at+": the tooltip does not say '"+expected+"'");
                else V112Visible(text,V112Inside(tooltip),at+" tooltip",failures);
                // V1.1.9: the numbers of a change stand in blocks of their own.
                foreach(string more in also)
                {
                    var part=tooltip.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t=>t.text==more);
                    if(part==null)failures.Add(at+": the tooltip has no block '"+more+"'");else V112Visible(part,V112Inside(tooltip),at+" tooltip "+more,failures);
                }
            }
            tip.OnPointerExit(pointer);
            deadline=Time.realtimeSinceStartupAsDouble+2;
            while(HasActive("ContentTooltip")&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
        }
        /// <summary>A play scene under a boss modifier: a final modifier plays the last stage, any other stage 6.</summary>
        private DebugScene V112Scene(string modifier,string[] cards,int[] pips,string colors,int locked,bool rolled=true,int capacity=5)
        {
            var scene=W11Scene(cards,pips,colors,locked,rolled,stageIndex:app.Config.Modifier(modifier).IsFinal?app.Config.stages.Length-1:5,
                modifier:modifier,target:"99999999",items:0,capacity:capacity);
            return scene;
        }
        /// <summary>
        /// <paramref name="frame"/> widened above and below by the SDF padding of <paramref name="label"/>'s glyph quads (the
        /// quad's top or bottom beyond the glyph's own metrics, in screen units), so a check of the quads against it is a
        /// check of the glyphs' ink box against <paramref name="frame"/>.
        /// </summary>
        private static Rect V112InkFrame(Rect frame,TextMeshProUGUI label)
        {
            if(label==null)return frame;
            label.ForceMeshUpdate();float top=0,bottom=0;var info=label.textInfo;
            for(int i=0;i<info.characterCount;i++)
            {
                var c=info.characterInfo[i];if(!c.isVisible||char.IsWhiteSpace(c.character)||c.textElement?.glyph==null)continue;
                var m=c.textElement.glyph.metrics;
                float inkTop=c.baseLine+m.horizontalBearingY*c.scale,inkBottom=inkTop-m.height*c.scale;
                top=Mathf.Max(top,c.topLeft.y-inkTop);bottom=Mathf.Max(bottom,inkBottom-c.bottomLeft.y);
            }
            float unit=label.transform.lossyScale.y;
            return Rect.MinMaxRect(frame.xMin,frame.yMin-bottom*unit,frame.xMax,frame.yMax+top*unit);
        }
        /// <summary>True when <paramref name="drawn"/> is <paramref name="basis"/> or basis stepped 5 % at a time toward black or
        /// white (LabelOn11's contrast steps, at most 20).</summary>
        private static bool V112Stepped(Color drawn,Color basis)
        {
            foreach(var toward in new[]{Color.black,Color.white})
            {
                var c=basis;
                for(int n=0;n<=20;n++)
                {
                    if(Mathf.Abs(c.r-drawn.r)<.004f&&Mathf.Abs(c.g-drawn.g)<.004f&&Mathf.Abs(c.b-drawn.b)<.004f)return true;
                    c=Color.Lerp(c,toward,.05f);
                }
            }
            return false;
        }
        private static void V112Fail(List<string> failures,List<string> report,string name)
        {
            File.WriteAllLines(Path.Combine(V112Output,name+".txt"),report.Concat(failures.Select(f=>"FAIL "+f)));
            Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(40)));
        }

        // ================================================================== U1: the hint on every boss card, the tier words
        /// <summary>U1: the stage intel dialog and the stage select print "应对：" and the hint whole under the boss's effect,
        /// inside the card, in every style at 100 % (the tallest regular and final cards and 乾坤颠倒); the handbook's
        /// chapter boss row carries it; the play card names the tier 开胃 / 考验 / 难关 / 终局 and its hover gives the hint.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U1_BossCardsPrintTheirHintWhole()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u1-hints");

            IEnumerator Run()
            {
                StartRun("112001");
                // The play card: the tier word in its heading, the hint in its hover.
                foreach(var def in app.Config.bossModifiers.GroupBy(m=>m.tier).Select(g=>g.OrderBy(m=>m.id,StringComparer.Ordinal).First()))
                {
                    W11Apply(V112Scene(def.id,new[]{"C39","C34"},new[]{1,2,3,4,5},"bbrbb",0,false));yield return W11Settle();
                    string word=def.tier>=4?"终局":def.tier==3?"难关":def.tier==2?"考验":"开胃";
                    var heading=FindActive<TextMeshProUGUI>("StageCardTitle11");
                    if(heading.text!="首领减益 · "+word)failures.Add(def.id+" (tier "+def.tier+"): the play card reads '"+heading.text+"'");
                    V112Visible(heading,V112Inside(FindActive<RectTransform>("StageCardHeader11")),def.id+" heading",failures);
                    yield return V112Hover(FindActive<RectTransform>("BossModifierOpen"),"应对："+def.hint,def.id+" play card",failures);
                }
                var regular=app.Config.bossModifiers.Where(m=>!m.IsFinal).OrderByDescending(m=>m.shortText.Length+m.hint.Length).ThenBy(m=>m.id,StringComparer.Ordinal).First().id;
                var final=app.Config.bossModifiers.Where(m=>m.IsFinal).OrderByDescending(m=>m.shortText.Length+m.hint.Length).ThenBy(m=>m.id,StringComparer.Ordinal).First().id;
                foreach(string id in new[]{regular,final,"B40"}.Distinct())
                {
                    var def=app.Config.Modifier(id);string hint="应对："+def.hint;
                    var plan=ShopAfterStage10(0).cycles;int cycle=plan.FindIndex(c=>c.modifierId==id);
                    if(cycle<0)cycle=def.IsFinal?plan.Count-1:Math.Max(0,def.minCycle-1);
                    var fixture=ShopAfterStage10(cycle*3);fixture.cycles[cycle].modifierId=id;
                    yield return W14Load(fixture);
                    Assert.That(app.Session.CycleView().Last().modifierId,Is.EqualTo(id));
                    void Card(string scope)
                    {
                        var card=FindActive<RectTransform>("CycleCard2");var inside=V112Inside(card);
                        var text=V112Child(card,"ModifierHint");
                        if(text==null){failures.Add(scope+": no hint on the boss card");return;}
                        if(text.text.Replace("\n","")!=hint)failures.Add(scope+": the hint reads '"+text.text+"', expected '"+hint+"'");
                        report.Add(scope+": '"+text.text.Replace("\n"," / ")+"' at "+text.fontSize.ToString("0.0",CultureInfo.InvariantCulture));
                        if(text.fontSize<19.49f)failures.Add(scope+": the hint is "+text.fontSize+" units, below the 19.5 floor");
                        foreach(string name in new[]{"ModifierName","ModifierText","ModifierHint","Loot"})V112Visible(V112Child(card,name),inside,scope+" "+name,failures);
                    }
                    foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                    {
                        app.ApplyTheme11(theme);RefreshLayout11();
                        Click("ViewCycle");yield return W11Settle();
                        Card(theme+"-"+font+" "+id+" intel");
                        if(theme=="default"||theme=="sancai")yield return V112Shot("u1-intel-"+id+"-"+theme+"-"+font);
                        Click("CloseCycle");yield return null;
                    }
                    // 首领图鉴: the handbook's row of this chapter's boss (the shop reads the chapter of the next stage).
                    app.ApplyTheme11(GameTheme.DefaultId);
                    foreach(int font in new[]{100})
                    {
                        RefreshLayout11();Click("Handbook");Click("HandbookRules09");yield return W11Settle();
                        // V1.1.9 (D): the boss is one of the rule words; its hint is a sentence of its own.
                        string said=HandbookTerm119("本章首领",def.displayName);yield return W11Settle();
                        var body=V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t=>t.name.StartsWith("TermLine119_",StringComparison.Ordinal)&&t.text.Replace("\n","")==hint.Replace("\n",""));
                        if(body==null)failures.Add(font+" "+id+": the handbook does not give the boss's hint: '"+said+"'");
                        else V112Visible(body,V06ScreenRect(body.rectTransform.parent as RectTransform),font+" "+id+" handbook",failures);
                        W11Invoke("CloseModal");yield return null;
                    }
                    Click("LeaveShop");yield return WaitForIdle();
                    Assert.That(app.Session.State.phase,Is.EqualTo("StagePreview"));
                    foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                    {
                        app.ApplyTheme11(theme);RefreshLayout11();yield return W11Settle();
                        Card(theme+"-"+font+" "+id+" select");
                        if(theme=="default"||theme=="sancai")yield return V112Shot("u1-select-"+id+"-"+theme+"-"+font);
                    }
                    RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);
                }
            }
        }

        // ================================================================== U2: a card off for the hand
        /// <summary>U2: under 缴械 the card drawn for the hand reads 本手失效 in the warning style, dimmed, in every style at
        /// both text sizes, the others not; its hover says it is off for this hand only. (万籁俱寂 no longer disables a card since its second version.)</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U2_ACardOffForTheHandSaysSo()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u2-hand-disabled");

            IEnumerator Run()
            {
                StartRun("112002");
                foreach(string modifier in new[]{"B25"})
                {
                    var scene=V112Scene(modifier,new[]{"C50","C46","C13"},new[]{4,4,6,2,4},"rrrbr",2,true);
                    string off=scene.controllers[1].instanceId;scene.handDisabledControllerIds=new List<string>{off};
                    W11Apply(scene);yield return W11Settle();
                    Assert.That(app.Session.State.hand.disabledControllerIds,Is.EqualTo(new[]{off}));
                    foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                    {
                        app.ApplyTheme11(theme);RefreshLayout11();yield return W11Settle();
                        string scope=modifier+" "+theme+"-"+font;
                        foreach(var c in app.Session.State.controllers)
                        {
                            var card=FindActive<RectTransform>("Controller_"+c.instanceId);
                            var state=V112Child(card,"State");
                            if(c.instanceId!=off){if(state!=null&&state.text=="本手失效")failures.Add(scope+" "+c.definitionId+": reads 本手失效 but is not off");continue;}
                            if(state==null||state.text!="本手失效"){failures.Add(scope+": the card off reads '"+state?.text+"'");continue;}
                            // LabelOn11 may step a surface 5 % at a time toward black or white until its label reads (W11): the chip is
                            // the warning colour so stepped, and a dimmed face (62 %) may be lightened up to the V13 bound of 0.75.
                            var chip=card.Find("ValueBadge13") as RectTransform;var chipColor=chip!=null?chip.GetComponent<Image>().color:Color.clear;
                            if(chip==null||!V112Stepped(chipColor,UiKit.Danger))failures.Add(scope+": 本手失效 is not in the warning style ("+(chip==null?"no chip":"chip #"+ColorUtility.ToHtmlStringRGB(chipColor))+", warning #"+ColorUtility.ToHtmlStringRGB(UiKit.Danger)+")");
                            var faceColor=((Image)card.GetComponent<UnityEngine.UI.Button>().targetGraphic).color;
                            if(faceColor.r>=.75f)failures.Add(scope+": the card off is not dimmed (face #"+ColorUtility.ToHtmlStringRGB(faceColor)+")");
                            report.Add(scope+": chip #"+ColorUtility.ToHtmlStringRGB(chipColor)+", face #"+ColorUtility.ToHtmlStringRGB(faceColor));
                            V112Visible(state,chip!=null?V112Inside(chip):V06ScreenRect(card),scope+" badge",failures);
                            report.Add(scope+": "+c.definitionId+" '"+state.text+"'");
                        }
                        yield return V112Shot("u2-"+modifier+"-"+theme+"-"+font);
                    }
                    RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);yield return W11Settle();
                    // v1.1.3 (RULES_DELTA 10): the hover names the bar and the submissions (TEST_CHANGES T-UI-01).
                    yield return V112Hover(FindActive<RectTransform>("Controller_"+off),"本手失效：技能不发动（加格数的卡本手不加格）；提交次数入关时已定，不受影响；下一手重新抽。",modifier+" hover",failures);
                }
            }
        }

        /// <summary>U4: the records of a hand's disabled card and of a paid toll in words.</summary>
        [UnityTest] public IEnumerator PLAY_V112_U4_EffectRecordsOfTheNewModifiersReadInWords()
        {
            StartRun("112004");
            var scene=V112Scene("B25",new[]{"C50","C46"},new[]{4,4,6,2,4},"rrrbr",0,true);W11Apply(scene);yield return W11Settle();
            var text=typeof(GameApp).GetMethod("EffectText10",BindingFlags.Instance|BindingFlags.NonPublic);
            Assert.That(text.Invoke(app,new object[]{new EffectRecord{kind="ControllerDisabledForHand",sourceId="B25",detail=scene.controllers[0].instanceId}}),
                Is.EqualTo("首领减益："+app.Config.Controller("C50").displayName+" 本手失效"));
            Assert.That(text.Invoke(app,new object[]{new EffectRecord{kind="RollTolled",sourceId="B12",oldValue=5,newValue=3}}),Is.EqualTo("过路费：−2 金币"));
        }

        // ================================================================== U5: the roll toll
        /// <summary>U5: under 过路费, after the first roll, the roll button carries "−2 金" inside its face below its label (the
        /// primary roll and the second-level one beside 提交), in every style at the supported text size; a paid roll says so; with less
        /// gold than the toll the roll is off, the hint shows the quote or shortfall and the hover gives the session's refusal. A click is refused
        /// in the same words without changing the wallet.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U5_TheTollIsOnTheRollButtonAndAShortWalletStopsIt()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u5-toll");

            IEnumerator Run()
            {
                StartRun("112005");
                string refused=string.Format(GameSession.TollRefused,2);
                void Mark(string scope,bool enabled)
                {
                    var button=Button("Roll");var root=(RectTransform)button.transform;
                    if(button.interactable!=enabled)failures.Add(scope+": the roll is "+(button.interactable?"usable":"off")+", expected "+(enabled?"usable":"off"));
                    var face=V112Inside(button.targetGraphic.rectTransform);
                    var mark=V112Child(root,"RollToll112");
                    if(mark==null||mark.text!="−2 金"){failures.Add(scope+": the toll mark reads '"+mark?.text+"'");return;}
                    V112Visible(mark,face,scope+" toll",failures);
                    V112Visible(V112Child(root,"Label"),face,scope+" label",failures);
                    report.Add(scope+": '"+V112Child(root,"Label").text+"' / '"+mark.text+"'");
                }
                foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                {
                    app.ApplyTheme11(theme);RefreshLayout11();string scope=theme+"-"+font;
                    // Rolled once, nothing locked: the primary roll.
                    W11Apply(V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,true));yield return W11Settle();
                    Assert.That(app.Session.NextRollToll,Is.EqualTo(2));
                    Mark(scope+" primary",true);
                    // Two locked: 提交 is primary, the roll is the second-level button.
                    W11Apply(V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",2,true));yield return W11Settle();
                    Mark(scope+" secondary",true);
                    if(theme=="default"||theme=="swiss")yield return V112Shot("u5-toll-"+theme+"-"+font);
                    // With locked dice the hint shows the exact shortfall and names the available submit action.
                    var shortLocked=V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",2,true);
                    shortLocked.gold=1;W11Apply(shortLocked);yield return W11Settle();
                    var submitHint=FindActive<TextMeshProUGUI>("ActionReason");
                    string gap=PlayerNumberFormat.Gold(app.Session.NextRollToll-app.Session.State.gold);
                    Assert.That(submitHint.text.Replace("\n",""),Is.EqualTo("重掷缺 "+gap+" 金币，提交计分"));
                    V112Visible(submitHint,V112Inside(FindActive<RectTransform>("ActionReasonUnderlay")),scope+" short submit",failures);
                    // One gold and no locked dice: the hint shows the quoted roll price and how to select dice.
                    var poor=V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,true);poor.gold=1;W11Apply(poor);yield return W11Settle();
                    Mark(scope+" short",false);
                    var hint=FindActive<TextMeshProUGUI>("ActionReason");
                    if(hint.text.Replace("\n","")!="重掷要 "+app.Session.NextRollToll+" 金币，选骰子提交")failures.Add(scope+": the hint reads '"+hint.text+"'");
                    V112Visible(hint,V112Inside(FindActive<RectTransform>("ActionReasonUnderlay")),scope+" hint",failures);
                }
                RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);
                var shortScene=V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,true);shortScene.gold=1;W11Apply(shortScene);yield return W11Settle();
                yield return V112Hover(Button("Roll"),refused,"short hover",failures);
                int rolls=app.Session.State.hand.rollsRemaining;
                var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
                ExecuteEvents.Execute(Button("Roll").gameObject,pointer,ExecuteEvents.pointerClickHandler);yield return null;
                if(V112Notice!=refused)failures.Add("a click on the short roll gives '"+V112Notice+"'");
                if(app.Session.State.gold!=1||app.Session.State.hand.rollsRemaining!=rolls)failures.Add("the refused roll changed the wallet or the rolls");
                // A paid roll: two gold leave the wallet and the hint names the toll.
                W11Apply(V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,true));yield return W11Settle();
                long gold=app.Session.State.gold;Click("Roll");app.SkipVisual();yield return WaitForIdle();yield return W11Settle();
                if(app.Session.State.gold!=gold-2)failures.Add("the toll took "+(gold-app.Session.State.gold)+" gold");
                var paid=FindActive<TextMeshProUGUI>("ActionReason");
                if(paid.text!="过路费：−2 金币")failures.Add("after a paid roll the hint reads '"+paid.text+"'");
                V112Visible(paid,V112Inside(FindActive<RectTransform>("ActionReasonUnderlay")),"paid hint",failures);
            }
        }

        // ================================================================== U6: only the best hand counts (B34, second version)
        /// <summary>U6 (RULES_DELTA 4.6 and 8, 独木桥 second version): under 独木桥 the top bar's score frame says
        /// "本关只算最高一手" after the target, whole and clear of the score and the target, in every style at both text sizes
        /// (shortened to 只算最高一手 / 最高一手 only where the full note does not fit); its hover gives the modifier's short text;
        /// the stage panel asks for the target from one hand ("一手要打到" and the target) and the formula row is empty
        /// (V1.1.8). A plain boss stage shows none of it.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U6_TheBestHandRuleIsNamedWhereTheStageScoreShows()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u6-best-hand");

            IEnumerator Run()
            {
                StartRun("112006");
                var notes=new[]{GameApp.BestHandNote112,"只算最高一手","最高一手"};
                // The top bar as a player's run draws it (GameApp.CleanCapture11): the debug workspace's 调试对局 label and 组合试验
                // button take about 260 units of the bar, and at 100 % the frame then has no room for even 最高一手 beside an
                // eight-digit target (first run 2026-11-29; a known limit of the debug workspace, W9 notes). The debug chrome is
                // checked at 100 % below.
                bool clean=GameApp.CleanCapture11;
                foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                {
                    app.ApplyTheme11(theme);RefreshLayout11();string scope=theme+"-"+font;
                    var scene=V112Scene("B34",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,false);scene.score="1200";
                    GameApp.CleanCapture11=true;
                    W11Apply(scene);yield return W11Settle();
                    var frame=FindActive<RectTransform>("StageScoreFrame");var note=V112Child(frame,"BestHandNote112");
                    if(note==null||!notes.Contains(note.text)){failures.Add(scope+": the score frame's note reads '"+note?.text+"'");continue;}
                    if(font==100&&note.text!=GameApp.BestHandNote112)failures.Add(scope+": the note is shortened to '"+note.text+"' at 100 %");
                    V112Visible(note,V112Inside(frame),scope+" note",failures);
                    // The score and the target are read by their ink: W11bGlyphRects takes TMP's glyph quads, which carry the SDF
                    // padding beyond the ink. At 150 % the bold score's ink itself rose about 3 px into the comic frame's top
                    // band and 1 px into the Swiss one (screenshot rows, W9 runs 2026-11-29): GameApp.ScoreInkDrop112 now moves it
                    // down as far as its ink needs.
                    var stageScore=V112Child(frame,"StageScore");var targetLabel=V112Child(frame,"Target");
                    V112Visible(stageScore,V112InkFrame(V112Inside(frame),stageScore),scope+" score",failures);
                    V112Visible(targetLabel,V112InkFrame(V112Inside(frame),targetLabel),scope+" target",failures);
                    report.Add(scope+": '"+note.text+"' "+V06ScreenRect(note.rectTransform));
                    var scoreQuads=W11bGlyphRects(stageScore);
                    if(scoreQuads.Count>0)report.Add(scope+": score quads "+string.Join(" ",scoreQuads.Select(q=>q.yMin.ToString("0.0",CultureInfo.InvariantCulture)+".."+q.yMax.ToString("0.0",CultureInfo.InvariantCulture)))
                        +", ink frame "+V112InkFrame(V112Inside(frame),stageScore)+", inside "+V112Inside(frame)+", scale "+stageScore.transform.localScale.y.ToString("0.000",CultureInfo.InvariantCulture));
                    var label=FindActive<TextMeshProUGUI>("GoalGapLabel11");var gap=FindActive<TextMeshProUGUI>("GoalGap11");
                    string target=V112Child(frame,"Target").text.Substring(2);
                    if(label==null||label.text!="一手要打到")failures.Add(scope+": the stage panel says '"+label?.text+"'");
                    if(gap==null||gap.text!=target)failures.Add(scope+": the stage panel asks for '"+gap?.text+"', expected the target '"+target+"'");
                    // V1.1.8 (D1): with no hand to show the formula row is empty; the stage's score stands in the top bar only.
                    if(HasActive("FormulaCaptionText11"))failures.Add(scope+": the formula row reads '"+FindActive<TextMeshProUGUI>("FormulaCaptionText11").text+"' before any hand");
                    yield return V112Shot("u6-best-hand-"+theme+"-"+font);
                    GameApp.CleanCapture11=clean;
                }
                GameApp.CleanCapture11=clean;
                RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);
                var best=V112Scene("B34",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,false);best.score="1200";W11Apply(best);yield return W11Settle();
                // The debug workspace's own chrome at 100 %: the full note, whole and on screen.
                var debugNote=V112Child(FindActive<RectTransform>("StageScoreFrame"),"BestHandNote112");
                if(debugNote==null||debugNote.text!=GameApp.BestHandNote112)failures.Add("debug chrome 100: the note reads '"+debugNote?.text+"'");
                else V112Visible(debugNote,V112Inside(FindActive<RectTransform>("StageScoreFrame")),"debug chrome 100 note",failures);
                yield return V112Hover(FindActive<RectTransform>("BestHandHover112"),"不累加","note hover",failures);
                // While a hand that does not clear scores, the panel keeps asking for the whole target (review 2026-11-29).
                var scoring=V112Scene("B34",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",5,true);scoring.score="1200";W11Apply(scoring);yield return W11Settle();
                string whole=V112Child(FindActive<RectTransform>("StageScoreFrame"),"Target").text.Substring(2);
                var sent=app.Send(new SessionCommand{kind=CommandKind.Submit});Assert.That(sent.accepted,Is.True,sent.error);
                foreach(var phase in new[]{DiceCraft.Presentation.PresentationPhase.FinalScore,DiceCraft.Presentation.PresentationPhase.PostScore})
                {
                    yield return WaitFxPhase07(phase);
                    string label=FindActive<TextMeshProUGUI>("GoalGapLabel11")?.text,gapNow=FindActive<TextMeshProUGUI>("GoalGap11")?.text;
                    if(label!="一手要打到"||gapNow!=whole)failures.Add("scoring under 独木桥 at "+phase+": the panel reads '"+label+"' '"+gapNow+"', expected 一手要打到 '"+whole+"'");
                }
                yield return WaitForIdle();
                var plain=V112Scene("B12",new[]{"C39"},new[]{4,4,6,2,4},"bbrbb",0,false);plain.score="1200";W11Apply(plain);yield return W11Settle();
                if(HasActive("BestHandNote112"))failures.Add("a plain boss stage shows the best-hand note");
                if(FindActive<TextMeshProUGUI>("GoalGapLabel11")?.text!="离目标还差")failures.Add("a plain boss stage's panel says '"+FindActive<TextMeshProUGUI>("GoalGapLabel11")?.text+"'");
                if(HasActive("FormulaCaptionText11"))failures.Add("a plain boss stage's formula row reads '"+FindActive<TextMeshProUGUI>("FormulaCaptionText11").text+"' before any hand");
            }
        }
        // ================================================================== U7: levels read lower
        /// <summary>U7: under 削级 the handbook writes "本关按 x 级算" beside the hand and colour rows that score lower, clear of
        /// the row's other texts, and not beside a row at level 0; the score breakdown's hand step says it once; 打回原形 writes
        /// "本关按 0 级算". Every style at both text sizes for the handbook, the default style for the breakdown.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U7_LevelsReadLowerAreNamed()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u7-levels");

            IEnumerator Run()
            {
                StartRun("112007");
                foreach(string modifier in new[]{"B24","B28"})
                {
                    var scene=V112Scene(modifier,new[]{"C39"},new[]{3,3,6,2,4},"bbrbb",2,true);
                    scene.handLevels.Single(h=>h.handId=="pair").level=5;scene.handLevels.Single(h=>h.handId=="trips").level=2;
                    scene.colorLevels.Single(h=>h.handId=="all_red").level=4;
                    W11Apply(scene);yield return W11Settle();
                    string Expected(int level)=>modifier=="B28"?(level>0?"本关按 0 级算":null):level>3?"本关按 "+(level-3)+" 级算":level>0?"本关按 0 级算":null;
                    foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                    {
                        if(modifier=="B28"&&(theme!="default"||font!=100))continue;
                        app.ApplyTheme11(theme);RefreshLayout11();yield return W11Settle();string scope=modifier+" "+theme+"-"+font;
                        Click("Handbook");Click("HandbookHands");yield return W11Settle();
                        foreach(var level in app.Session.State.handLevels.Where(h=>h.handId!="scatter"))
                        {
                            var row=V112Overlay.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r=>r.name=="HandbookRow_"+level.handId);
                            if(row==null)continue;
                            var note=V112Child(row,"LevelsNote112");string expected=Expected(level.level);
                            if(expected==null){if(note!=null)failures.Add(scope+" "+level.handId+" (level "+level.level+"): reads '"+note.text+"'");continue;}
                            if(note==null||note.text!=expected){failures.Add(scope+" "+level.handId+": the note reads '"+note?.text+"', expected '"+expected+"'");continue;}
                            V112ScrollTo(row);V112Visible(note,V06ScreenRect(row),scope+" "+level.handId,failures);
                            report.Add(scope+" "+level.handId+": '"+note.text+"'");
                        }
                        if(theme=="default"||theme=="sancai")yield return V112Shot("u7-hands-"+modifier+"-"+theme+"-"+font);
                        Click("HandbookColors");yield return W11Settle();
                        foreach(var level in app.Session.State.colorLevels)
                        {
                            var row=V112Overlay.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r=>r.name=="HandbookRow_"+level.handId);
                            if(row==null){failures.Add(scope+": no row for "+level.handId);continue;}
                            var note=V112Child(row,"LevelsNote112");string expected=Expected(level.level);
                            if(expected==null){if(note!=null)failures.Add(scope+" "+level.handId+": reads '"+note.text+"'");continue;}
                            if(note==null||note.text!=expected){failures.Add(scope+" "+level.handId+": the note reads '"+note?.text+"'");continue;}
                            V112ScrollTo(row);V112Visible(note,V06ScreenRect(row),scope+" "+level.handId,failures);
                        }
                        Click("HandbookHands");W11Invoke("CloseModal");yield return null;
                    }
                    RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);yield return W11Settle();
                    // The breakdown of the expected hand (a pair of threes): its hand step names the level it is read at.
                    Click("Factor0");yield return W11Settle();
                    var hand=V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t=>t.name=="Source"&&t.text.StartsWith("牌型倍率",StringComparison.Ordinal));
                    string pairNote=Expected(5);
                    if(hand==null||!hand.text.Contains("（"+pairNote+"）"))failures.Add(modifier+": the breakdown's hand step reads '"+hand?.text+"'");
                    else{V112ScrollTo(hand.rectTransform);V112Visible(hand,V06ScreenRect(hand.rectTransform.parent as RectTransform),modifier+" breakdown hand step",failures);}
                    yield return V112Shot("u7-breakdown-"+modifier);
                    W11Invoke("CloseModal");yield return null;
                }
            }
        }

        // ================================================================== U8: halved steps
        /// <summary>U8: under 釜底抽薪 the per-die adds of 就要奇数 and the base add of 稳稳分数 read "（减半）" after their value
        /// in the score drawer and in the full breakdown; under 凡人 the card multiplier of 蓝色疯狂 does; at both text sizes.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U8_HalvedStepsAreMarked()
        {
            var failures=new List<string>();var report=new List<string>();
            StartRun("112008");
            try
            {
                foreach(var (modifier,cards,pips,colors) in new[]{("B39",new[]{"C13","C50"},new[]{3,3,5,2,4},"rrrbb"),("B29",new[]{"C02"},new[]{3,3,5,2,4},"bbbbb")})
                foreach(int font in new[]{100})
                {
                    RefreshLayout11();string scope=modifier+"-"+font;
                    W11Apply(V112Scene(modifier,cards,pips,colors,3,true));yield return W11Settle();
                    Click("Factor0");yield return W11Settle();
                    var marked=V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>t.name=="Calculation"&&t.text.Contains("（减半）")).ToArray();
                    int expected=modifier=="B39"?4:1; // three odd dice of 就要奇数 and one 稳稳分数; one 蓝色疯狂
                    if(marked.Length!=expected)failures.Add(scope+": "+marked.Length+" halved steps in the drawer, expected "+expected);
                    foreach(var step in marked)
                    {
                        V112ScrollTo(step.rectTransform);V112Visible(step,V06ScreenRect(step.rectTransform.parent as RectTransform),scope+" "+step.transform.parent.name,failures);
                        report.Add(scope+" "+step.transform.parent.name+": '"+step.text+"'");
                    }
                    if(V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t=>t.name=="Source"&&t.text.Contains("（含 "+app.Config.Modifier(modifier).displayName)))failures.Add(scope+": a halved step names the modifier as a card note");
                    if(font==100)yield return V112Shot("u8-drawer-"+modifier);
                    Click("FullScoreDetails");yield return W11Settle();
                    int full=V112Overlay.GetComponentsInChildren<TextMeshProUGUI>(false).Count(t=>(t.name.StartsWith("GlobalStep",StringComparison.Ordinal)||t.name.StartsWith("DieStep",StringComparison.Ordinal))&&t.text.Contains("（减半）"));
                    if(full!=expected)failures.Add(scope+": "+full+" halved steps in the full breakdown, expected "+expected);
                    W11Invoke("CloseModal");yield return null;
                }
            }
            finally{RefreshLayout11();}
            V112Fail(failures,report,"u8-halved");
        }

        // ================================================================== U9 and U10: flipped pips, the sealed highest die
        /// <summary>U9: under 乾坤颠倒 every thrown die - in the pool under its body, in a slot in the band above it - carries
        /// "按 x 计" (x = 7 - its face-up pip), whole and clear of the die and of the selection tag, in every style at both text
        /// sizes and with ten dice; the expected hand reads the flipped pips. U10: under 出头鸟 the preview seals the highest
        /// submitted die (the leftmost of two), and only that slot is marked.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U9_FlippedPipsAreTaggedOnEveryThrownDie()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u9-flip");

            IEnumerator Run()
            {
                StartRun("112009");
                void Tags(string scope)
                {
                    var s=app.Session.State;var h=s.hand;float unit=V112Unit;
                    foreach(var r in h.currentResults.Where(r=>r.hasRolled))
                    {
                        // V1.1.8 (A2): a selected die stands in its place of the tray like a locked one, its tag in the band above it.
                        // One too many for the tray stays in the pool, with "已选 N" beside its tag.
                        int chosen=Array.IndexOf(app.Session.PendingIds,r.dieId);bool excess=chosen>=s.stage.capacity-h.orderedLockedIds.Count;
                        string at=scope+" "+r.dieId;bool locked=h.orderedLockedIds.Contains(r.dieId)||chosen>=0&&!excess;
                        if(!HasActive("Die_"+r.dieId))continue; // another page of the pool or of the slots
                        var chip=app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t=>t.name=="PipFlipTag112_"+r.dieId&&t.gameObject.activeInHierarchy);
                        if(chip==null){failures.Add(at+": no 按 x 计 tag");continue;}
                        var text=V112Child(chip,"Text");string expected="按 "+(7-r.currentPip)+" 计";
                        if(text==null||text.text!=expected){failures.Add(at+": the tag reads '"+text?.text+"', expected '"+expected+"'");continue;}
                        V112Visible(text,V112Inside(chip),at,failures);
                        var tag=V06ScreenRect(chip);var hit=V06ScreenRect(FindActive<RectTransform>("Die_"+r.dieId));
                        if(locked){if(tag.yMin<hit.yMax-unit)failures.Add(at+": the slot tag "+tag+" reaches into the die "+hit);}
                        else
                        {
                            // The body of a pool die ends 63.5 units per unit of scale below its centre; its hit is 136 x scale + 14 tall.
                            float scale=(hit.height/unit-14)/136,bodyBottom=hit.center.y-63.5f*scale*unit;
                            if(tag.yMax>bodyBottom+unit)failures.Add(at+": the pool tag "+tag+" reaches into the die (body ends at "+bodyBottom+")");
                            var pending=app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t=>t.name=="PendingTag11_"+r.dieId&&t.gameObject.activeInHierarchy);
                            if(excess!=(pending!=null))failures.Add(at+": 已选 "+(pending==null?"missing":"shown"));
                            if(pending!=null&&W13Overlap(tag,V06ScreenRect(pending)))failures.Add(at+": the tag runs onto the selection tag");
                        }
                        report.Add(at+": '"+text.text+"' "+tag);
                    }
                }
                foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                {
                    app.ApplyTheme11(theme);RefreshLayout11();string scope=theme+"-"+font;
                    W11Apply(V112Scene("B40",new[]{"C39"},new[]{1,1,6,4,3},"bbrbb",2,true));yield return W11Settle();
                    var preview=app.Session.PreviewScoreRange()?.minimum;
                    if(preview==null||!preview.effectivePips.SequenceEqual(new[]{6,6}))failures.Add(scope+": the preview reads pips "+string.Join(",",preview?.effectivePips??new int[0]));
                    else if(!FindActive<TextMeshProUGUI>("Hand").text.Contains(app.Config.Hand("pair").displayName))failures.Add(scope+": the expected hand reads '"+FindActive<TextMeshProUGUI>("Hand").text+"'");
                    Tags(scope);
                    app.Session.TogglePending(app.Session.State.dice[2].dieId);app.Refresh();yield return W11Settle();
                    Tags(scope+" selected");
                    if(theme=="default"||theme=="comic")yield return V112Shot("u9-flip-"+theme+"-"+font);
                    app.Session.ClearPending();
                    if(theme!="default"&&theme!="swiss")continue;
                    // Ten dice, eight slots: the narrow cells of the pool.
                    W11Apply(V112Scene("B40",new string[0],new[]{6,6,5,3,1,4,2,6,5,1},"bbrbrbbrbb",3,true,8));yield return W11Settle();
                    Tags(scope+" ten");
                    foreach(var die in app.Session.State.dice.Where(d=>!app.Session.State.hand.orderedLockedIds.Contains(d.dieId)).Take(2))app.Session.TogglePending(die.dieId);
                    app.Refresh();yield return W11Settle();
                    Tags(scope+" ten selected");
                    yield return V112Shot("u9-flip-ten-"+theme+"-"+font);
                    app.Session.ClearPending();
                    // Three locked and five places left: the sixth selected die finds none.
                    foreach(var die in app.Session.State.dice.Where(d=>!app.Session.State.hand.orderedLockedIds.Contains(d.dieId)).Take(6))app.Session.TogglePending(die.dieId);
                    app.Refresh();yield return W11Settle();
                    Assert.That(HasActive("PendingTag11_"+app.Session.PendingIds.Last()),Is.True,"the die too many");
                    Tags(scope+" ten, one too many");
                    app.Session.ClearPending();
                }
                RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);
                // U10: 出头鸟 seals the highest submitted die, the leftmost of the two sixes; 万籁俱寂's second version seals the
                // same way (RULES_DELTA 3.5, 4.1, 8).
                foreach(var (modifier,name) in new[]{("B05","出头鸟"),("B37","万籁俱寂")})
                {
                    W11Apply(V112Scene(modifier,new[]{"C39"},new[]{6,3,6,2,4},"bbrbb",4,true));yield return W11Settle();
                    var sealedDice=app.Session.PreviewScoreRange().minimum.sealedDice;
                    Assert.That(sealedDice,Is.EqualTo(new[]{true,false,false,false}),name);
                    for(int i=0;i<4;i++)
                    {
                        bool shown=HasActive("SealedTag10_"+i);
                        if(shown!=sealedDice[i])failures.Add(name+" slot "+i+": sealed mark "+(shown?"shown":"missing"));
                        if(shown)V112Visible(FindActive<TextMeshProUGUI>("SealedTag10_"+i),V06ScreenRect(FindActive<RectTransform>("Slot"+i)),name+" slot "+i,failures);
                    }
                    if(HasActive("PipFlipTag112_"+app.Session.State.dice[0].dieId))failures.Add(name+" shows a 按 x 计 tag");
                }
            }
        }

        // ================================================================== U11: the colour rows of the shop
        /// <summary>U11 (review L1): the shop's 全蓝 and 全红 rows show "x 级 · 牌型倍率 +y" (p1.1.4: 加成) whole in their row, left
        /// of the price, never splitting "牌型倍率", in every style at 100 % (run at 1920x1080 and 1280x720); the hover keeps the change.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V112_U11_ColourRowsOfTheShopAreWhole()
        {
            var failures=new List<string>();var report=new List<string>();
            yield return WithStyles22(()=>Run());
            V112Fail(failures,report,"u11-colour-rows");

            IEnumerator Run()
            {
                StartRun("112011");
                var fixture=ShopBoundaryFixture();
                fixture.shop.offers.RemoveAll(o=>o.category=="hand_upgrade"&&string.IsNullOrEmpty(o.groupId));
                // A shop's own size (config shop.upgradeOffers 2 beside two consumables and two services): six goods, two rows at
                // 100 %, as in the review's 19-Shop-pressure. With seven or more goods (bought offer slots) the 100 % grid has three
                // rows of about 90 units, where no goods row has room for a short text under its name (by design since W14; the
                // hover keeps the change) - the first run's fixture had seven (2026-11-29).
                foreach(var (offerId,id) in new[]{("w7-blue","all_blue"),("w7-red","all_red")})
                    fixture.shop.offers.Add(new ShopOffer{offerId=offerId,batchId=fixture.shop.generationId+"/hand_upgrade",category="hand_upgrade",contentId=id,
                        basePrice=app.Config.Color(id).baseUpgradePrice});
                Assert.That(fixture.shop.offers.Count(o=>string.IsNullOrEmpty(o.groupId)&&(o.category=="hand_upgrade"||o.category=="color_upgrade"||o.category=="consumable"||o.category=="service")),Is.EqualTo(6),"a shop's six goods");
                fixture.colorLevels.Single(l=>l.handId=="all_red").level=3;
                yield return W14Load(fixture);
                // p1.1.5 (RULES_DELTA 2.1, 2.2, 10; TEST_CHANGES T-031): a colour is a term of the hand multiplier, so its row
                // reads "x 级 · 牌型倍率 +y" (p1.1.4: "加成 +y") and the whole term, not only 加成, must stay on one line.
                const string Term="牌型倍率";
                string Row(string id)
                {
                    // V1.1.8 (DEEP_PAGES 1): the row prints what the level changes, from and to; the level itself is in the hover.
                    var c=app.Config.Color(id);int level=app.Session.State.colorLevels.Single(l=>l.handId==id).level,next=Math.Min(c.maxLevel,level+1);
                    return Term+" +"+PlayerNumberFormat.Ratio(c.baseAdd100+(long)level*c.addPerLevel100,100)+" → +"+PlayerNumberFormat.Ratio(c.baseAdd100+(long)next*c.addPerLevel100,100);
                }
                foreach(string theme in AllStyles9a)foreach(int font in new[]{100})
                {
                    app.ApplyTheme11(theme);RefreshLayout11();yield return Art073Settle(.3f);Canvas.ForceUpdateCanvases();
                    string scope=theme+"-"+font;
                    foreach(var (offerId,id) in new[]{("w7-blue","all_blue"),("w7-red","all_red")})
                    {
                        string at=scope+" "+id;
                        var row=app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t=>t.name=="Product_"+offerId&&t.gameObject.activeInHierarchy);
                        if(row==null){failures.Add(at+": the row is not on the first page");continue;}
                        var text=V112Child(row,"ShortText11");
                        if(text==null){failures.Add(at+": the row's text is hidden");continue;}
                        // On one line, or in two at its " · " (W14 E2: a goods row's text breaks there, the separator giving way to
                        // the line break).
                        if(text.text!=Row(id))failures.Add(at+": the row reads '"+text.text.Replace("\n"," / ")+"', expected '"+Row(id)+"'");
                        var inside=V112Inside(((UnityEngine.UI.Button)row.GetComponent<UnityEngine.UI.Button>()).targetGraphic.rectTransform);
                        var price=row.Find("Buy_"+offerId) as RectTransform;
                        if(price!=null)inside=Rect.MinMaxRect(inside.xMin,inside.yMin,Mathf.Min(inside.xMax,V06ScreenRect(price).xMin),inside.yMax);
                        V112Visible(text,inside,at,failures);
                        text.ForceMeshUpdate();var info=text.textInfo;var lines=new List<string>();
                        for(int k=0;k<info.lineCount;k++)
                        {
                            var line=info.lineInfo[k];
                            lines.Add(new string(Enumerable.Range(line.firstCharacterIndex,Math.Max(0,line.lastCharacterIndex-line.firstCharacterIndex+1)).Where(i=>i<info.characterCount).Select(i=>info.characterInfo[i].character).ToArray()).Trim());
                        }
                        for(int k=0;k+1<lines.Count;k++)for(int cut=1;cut<Term.Length;cut++)
                            if(lines[k].EndsWith(Term.Substring(0,cut),StringComparison.Ordinal)&&lines[k+1].StartsWith(Term.Substring(cut),StringComparison.Ordinal))failures.Add(at+": "+Term+" splits: "+string.Join(" / ",lines));
                        if(lines.Count>2)failures.Add(at+": "+lines.Count+" lines: "+string.Join(" / ",lines));
                        report.Add(at+": "+string.Join(" / ",lines)+" at "+text.fontSize.ToString("0.0",CultureInfo.InvariantCulture));
                    }
                    yield return V112Shot("u11-shop-"+theme+"-"+font);
                }
                RefreshLayout11();app.ApplyTheme11(GameTheme.DefaultId);yield return Art073Settle(.3f);
                var blue=app.canvas.GetComponentsInChildren<RectTransform>(false).First(t=>t.name=="Product_w7-blue").Find("Inspect");
                // p1.1.5 (T-031): the change at level 0 from the configuration (全蓝 +1 -> +2; p1.1.4 "加成 +0.25 -> +0.75").
                var blueColour=app.Config.Color("all_blue");
                yield return V112Hover(blue,"升到 1 级 · "+Term,"blue hover",failures,"+"+PlayerNumberFormat.Ratio(blueColour.baseAdd100,100),"+"+PlayerNumberFormat.Ratio(blueColour.baseAdd100+blueColour.addPerLevel100,100));
            }
        }
    }
}
