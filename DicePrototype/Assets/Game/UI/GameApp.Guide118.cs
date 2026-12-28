using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8 (docs/specs/v118/DEV_PLAN.md, C): the first run teaches by doing. Seven steps, one sentence each: the page goes into
    // shade except what the step is about, and a hand shows the move. Doing it is what goes on to the next step. Later, five
    // things are explained once, the first time they are met. View state only: nothing here sends a command.
    public sealed partial class GameApp
    {
        public const int GuideTarget118=0,GuideRoll118=1,GuidePick118=2,GuideReroll118=3,GuideSubmit118=4,GuideScore118=5,GuideBuy118=6,GuideSteps118=7;
        private const float GuideShade118=.62f;
        private bool guide07;
        private int guideStep07;
        private bool guideTargetRead118,guideSubmitted118,guideScoreRead118;
        /// <summary>The step that is on the screen, or -1.</summary>
        public int GuideStep118=>guide07&&guideShown118&&tip118==0?guideStep07:-1;

        // ---------------------------------------------------------------- once each (the tips after the guide)
        public const string TipsKey118="art118.tips";
        public const int TipOrder118=1,TipItem118=2,TipBoss118=4,TipPressure118=8,TipHands118=16,TipsAll118=31;
        private int tip118;
        /// <summary>The tip that is on the screen (one of the Tip constants), or 0.</summary>
        public int Tip118=>guideShown118?tip118:0;

        private void InitializeGuide07()
        {
            guide07=PlayerPrefs.GetInt("art07.guideSeen",0)==0;guideStep07=0;ForgetGuideSteps118();
            // Who has seen a guide before V1.1.8 knows the game: the tips stay away until the guide is asked for again.
            if(!guide07&&!PlayerPrefs.HasKey(TipsKey118))PlayerPrefs.SetInt(TipsKey118,TipsAll118);
        }
        private void ForgetGuideSteps118(){guideTargetRead118=guideSubmitted118=guideScoreRead118=false;}
        private void ShowGuide07(){CloseModal();guide07=true;guideStep07=0;ForgetGuideSteps118();PlayerPrefs.SetInt(TipsKey118,0);PlayerPrefs.Save();Refresh();}
        private void AdvanceGuide07(CommandKind kind,bool boughtCard=false)
        {
            if(!guide07)return;
            if(kind==CommandKind.NewRun){guideStep07=0;ForgetGuideSteps118();}
            if(kind==CommandKind.Roll)guideTargetRead118=true;
            if(kind==CommandKind.Submit)guideSubmitted118=true;
            if(boughtCard||kind==CommandKind.LeaveShop&&guideStep07==GuideBuy118)EndGuide07();
        }
        /// <summary>Whether this purchase took a card off the shelf (loot and gift groups are not the shelf).</summary>
        private bool BoughtShelfCard117(SessionCommand cmd)=>cmd.kind==CommandKind.Buy&&presentationBefore07?.shop?.offers!=null&&
            presentationBefore07.shop.offers.Any(o=>o.offerId==cmd.offerId&&o.category=="controller"&&string.IsNullOrEmpty(o.groupId));
        /// <summary>跳过教程: no guide and no tips from here on; the handbook brings both back.</summary>
        private void DismissGuide07(){EndGuide07();PlayerPrefs.SetInt(TipsKey118,TipsAll118);PlayerPrefs.Save();Refresh();}
        private void EndGuide07()
        {
            guide07=false;PlayerPrefs.SetInt("art07.guideSeen",1);
            if(!PlayerPrefs.HasKey(TipsKey118))PlayerPrefs.SetInt(TipsKey118,0);
            PlayerPrefs.Save();
        }

        // ---------------------------------------------------------------- what to say
        private sealed class Scene118
        {
            public string text,next;public readonly List<Rect> open=new List<Rect>();
            public Vector2? hand,carryTo;public bool anywhere;
        }
        private bool guideHeld118; // the table was busy, or a dialog open, when the page was drawn: the guide looks again afterwards
        private void DrawGuide07()
        {
            tip118=0;guideHeld118=IsBusy||modal;
            if(inMenu||modal||ViewState==null||IsDebugWorkspace&&!CleanCapture11||IsBusy||Session.HasPendingSave){HideGuide118();return;}
            var scene=guide07?GuideScene118():null;
            // The hint line speaks when the guide does not; a tip waits until that line is quiet.
            if(scene==null&&!DrawBoundaryTip07()&&!guide07)scene=TipScene118();
            if(scene==null||scene.open.Count==0){tip118=0;HideGuide118();return;}
            DrawScene118(scene);
        }
        private Scene118 GuideScene118()
        {
            var s=ViewState;var scene=new Scene118();
            if(s.phase=="Shop")
            {
                // The boss's loot page and the face picker are pages of their own.
                if(LootPage15||Session.IsLootPending||FacePickActive14)return null;
                guideStep07=GuideBuy118;
                var cards=s.shop.offers.Where(o=>o.category=="controller"&&string.IsNullOrEmpty(o.groupId)&&!o.sold).ToArray();
                var pick=cards.FirstOrDefault(o=>string.IsNullOrEmpty(ShopAvailability14(o)));
                var card=pick==null?null:GuideElement07("Offer_"+pick.offerId);
                if(card==null)
                {
                    scene.text="卡牌整局有效，攒够金币再来买";scene.next="知道了";scene.anywhere=true;
                    Open118(scene,GuideElement07("ControllerShelf"));return scene;
                }
                scene.text="卡牌整局有效，拖进来就买下";Open118(scene,card);scene.open.Add(S14.build);
                scene.hand=GuideBounds07(card).center;scene.carryTo=new Vector2(S14.build.x+220,Mathf.Min(S14.build.center.y,1074-GuideHand118.Size.y+GuideHand118.Tip.y));
                return scene;
            }
            if(!PlayPhase11)return null;
            var hand=s.hand;
            if(guideSubmitted118)
            {
                // After the first hand: where its score came from. Then the guide is quiet until the shop.
                var row=GuideElement07("ScorePanel");
                if(guideScoreRead118||row==null||hand.hasRolled)return null;
                guideStep07=GuideScore118;scene.text="得分 = 基础分 × 牌型倍率\n一样的越多，倍率越高";scene.next="继续";scene.anywhere=true;
                scene.open.Add(GuideSpread118(row));return scene;
            }
            if(!hand.hasRolled)
            {
                if(!guideTargetRead118&&hand.orderedLockedIds.Count==0)
                {
                    guideStep07=GuideTarget118;scene.text="打到 "+CompactScore(s.stage.target)+" 分，就过关";scene.next="继续";scene.anywhere=true;
                    Open118(scene,topScoreFrame11);
                    if(topScoreFrame11!=null){var r=GuideBounds07(topScoreFrame11);scene.hand=new Vector2(r.center.x+40,r.yMax-8);}
                    return scene;
                }
                guideStep07=GuideRoll118;scene.text="先掷一次骰子";return Press118(scene,"Roll");
            }
            var tray=hand.orderedLockedIds.Concat(Session.PendingIds).ToArray();
            bool first=hand.rollsRemaining>=Session.InitialRolls-1;
            // With nothing kept yet (the dice thrown again without a choice) the guide asks for dice before it speaks of submitting.
            bool fresh=first||tray.Length==0;
            var want=GuideDice118(tray,fresh,out bool alike);
            int free=s.stage.capacity-tray.Length;
            if(want.Length>0&&free>0)
            {
                guideStep07=fresh?GuidePick118:GuideSubmit118;
                scene.text=!fresh?"又有一样的，也拖进来":alike?"把点数一样的拖进提交栏，点一下也行":"把点数最大的拖进提交栏，点一下也行";
                foreach(string id in want)Open118(scene,GuideElement07("Die_"+id));
                scene.open.Add(L11.rail);
                scene.hand=dieCenters.TryGetValue(want[0],out var at)?at:(Vector2?)null;
                if(traySlots118.TryGetValue(tray.Length,out var slot))scene.carryTo=slot.center;
                return scene;
            }
            if(confirmLocks118&&Session.PendingIds.Length>0)
            {
                // With 单独确认锁定 on, neither 重掷 nor 提交 takes a selected die: 锁定 is the step to take.
                guideStep07=first?GuideReroll118:GuideSubmit118;scene.text="按“锁定”，把选中的骰子留下";return Press118(scene,"Confirm");
            }
            if(first&&CanRoll118){guideStep07=GuideReroll118;scene.text="其余的再掷一次，凑更多一样的";return Press118(scene,"Roll");}
            guideStep07=GuideSubmit118;
            scene.text=CanRoll118?"满意就提交；不满意，还能再掷 "+hand.rollsRemaining+" 次":"凑好了，提交计分";
            if(CanRoll118)Open118(scene,GuideElement07("Roll"));
            return Press118(scene,"Submit");
        }
        /// <summary>The dice of the pool the guide asks for: after the first throw the largest group of equal pips (or, without a
        /// pair, the highest die), as long as the player follows it; after a later throw what matches the dice that are kept.</summary>
        private string[] GuideDice118(string[] tray,bool first,out bool alike)
        {
            alike=true;var results=ViewState.hand.currentResults.Where(r=>r.hasRolled&&visibleDice.Contains(r.dieId)).ToArray();
            int Pip(DieHandState r)=>r.currentPip;
            if(!first)
            {
                var kept=ViewState.hand.currentResults.Where(r=>tray.Contains(r.dieId)).GroupBy(Pip).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Key).FirstOrDefault();
                return kept==null?Array.Empty<string>():results.Where(r=>!tray.Contains(r.dieId)&&Pip(r)==kept.Key).Select(r=>r.dieId).ToArray();
            }
            if(ViewState.hand.orderedLockedIds.Count>0||results.Length==0)return Array.Empty<string>();
            var group=results.GroupBy(Pip).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Key).First();
            alike=group.Count()>1;
            var ids=alike?group.Select(r=>r.dieId).ToArray():new[]{results.OrderByDescending(Pip).First().dieId};
            return tray.All(ids.Contains)?ids.Where(id=>!tray.Contains(id)).ToArray():Array.Empty<string>();
        }
        private Scene118 TipScene118()
        {
            var s=ViewState;int seen=PlayerPrefs.GetInt(TipsKey118,TipsAll118);if(seen==TipsAll118)return null;
            bool Due(int tip)=>(seen&tip)==0;
            Scene118 Say(int tip,string text,params RectTransform[] targets)
            {
                var scene=new Scene118{text=text,next="知道了",anywhere=true};
                foreach(var target in targets)Open118(scene,target);
                if(scene.open.Count==0)return null;
                tip118=tip;return scene;
            }
            if(s.phase=="StagePreview")
            {
                // Both choices are lit: the tip compares them, so it may cover neither.
                Button Choice(string name)=>main.GetComponentsInChildren<Button>(false).FirstOrDefault(b=>b.name==name);
                Button plain=Choice("Normal"),risk=Choice("Risk");
                return Due(TipPressure118)&&risk!=null&&risk.interactable?Say(TipPressure118,"高压挑战目标更高，给的金币也更多",(RectTransform)risk.transform,(RectTransform)plain?.transform):null;
            }
            if(PlayPhase11)
            {
                if(Due(TipBoss118)&&BossActive11)return Say(TipBoss118,"首领有减益，只在这一关生效",GuideElement07("StageCard11"));
                if(Due(TipItem118)&&s.inventory.Count>0)
                    return Say(TipItem118,"道具用完就没了，点一下看用法",main.Cast<Transform>().Where(t=>t.gameObject.activeSelf&&t.name.StartsWith("Item_",StringComparison.Ordinal)).Select(t=>(RectTransform)t).ToArray());
                return null;
            }
            if(s.phase!="Shop"||LootPage15||Session.IsLootPending||FacePickActive14)return null;
            if(Due(TipOrder118)&&s.controllers.Count>=2)
                return Say(TipOrder118,"有些卡牌看左右位置，拖动可以换顺序",s.controllers.Select(c=>FindTransactionRect07("Controller_"+c.instanceId)).ToArray());
            if(Due(TipHands118)&&ZonePageOffers117(HandsZone117).Any(o=>!o.sold))
                return Say(TipHands118,"牌型升级整局有效，先升常打的牌型",FindTransactionRect07(HandsZone117));
            return null;
        }
        private void ReadTip118()
        {
            if(tip118==0)return;
            PlayerPrefs.SetInt(TipsKey118,PlayerPrefs.GetInt(TipsKey118,TipsAll118)|tip118);PlayerPrefs.Save();tip118=0;Refresh();
        }
        private void NextGuide118()
        {
            if(tip118!=0){ReadTip118();return;}
            if(!guide07)return;
            if(guideStep07==GuideTarget118)guideTargetRead118=true;
            else if(guideStep07==GuideScore118)guideScoreRead118=true;
            else if(guideStep07==GuideBuy118)EndGuide07();
            Refresh();
        }
        private void Open118(Scene118 scene,RectTransform target)
        {if(target!=null&&target.gameObject.activeInHierarchy)scene.open.Add(GuideBounds07(target));}
        private Scene118 Press118(Scene118 scene,string button)
        {
            var target=GuideElement07(button);if(target==null)return null;
            Open118(scene,target);var r=GuideBounds07(target);scene.hand=new Vector2(r.center.x+r.width*.24f,r.center.y+(r.yMax>1000?-16:6));return scene;
        }
        /// <summary>The bounds of everything a panel shows (a panel can be wider than what stands in it).</summary>
        private Rect GuideSpread118(RectTransform panel)
        {
            var rects=panel.Cast<Transform>().Where(t=>t.gameObject.activeSelf).Select(t=>GuideBounds07((RectTransform)t)).ToArray();
            return rects.Length==0?GuideBounds07(panel):Rect.MinMaxRect(rects.Min(r=>r.xMin),rects.Min(r=>r.yMin),rects.Max(r=>r.xMax),rects.Max(r=>r.yMax));
        }

        // ---------------------------------------------------------------- the layer
        private RectTransform guideLayer118;private CanvasGroup guideGroup118;private SpotShade118 guideShade118;private bool guideShown118;
        /// <summary>The guide's page over the screen: under it are the page and its dice, above it only dialogs.</summary>
        public RectTransform GuideLayer118=>guideLayer118;
        private void HideGuide118(){guideShown118=false;if(guideGroup118!=null)guideGroup118.blocksRaycasts=false;}
        private void DrawScene118(Scene118 scene)
        {
            if(guideLayer118==null)
            {
                guideLayer118=UiKit.Rect(canvas.transform,"GuideLayer118",0,0,1920,1080);guideGroup118=UiKit.Component<CanvasGroup>(guideLayer118.gameObject);guideGroup118.alpha=0;
                guideShade118=UiKit.Component<SpotShade118>(UiKit.Rect(guideLayer118,"Shade118",0,0,1920,1080).gameObject);
            }
            guideLayer118.anchoredPosition=main.anchoredPosition;
            if(overlay!=null){guideLayer118.SetAsLastSibling();overlay.SetAsLastSibling();}
            UiKit.Clear(guideLayer118);
            var shade=UiKit.Rect(guideLayer118,"Shade118",0,0,1920,1080);shade.SetAsFirstSibling();
            guideShade118=UiKit.Component<SpotShade118>(shade.gameObject);guideShade118.color=new Color(UiKit.Shadow.r,UiKit.Shadow.g,UiKit.Shadow.b,GuideShade118);
            if(!guideShown118)guideShade118.Forget();
            guideShown118=true;guideGroup118.blocksRaycasts=true;guideGroup118.interactable=true;
            var open=SpotShade118.Merge(scene.open.Select(r=>Rect.MinMaxRect(r.xMin-8,r.yMin-8,r.xMax+8,r.yMax+8)));
            guideShade118.Open(open,Motion118?.24f:0);
            if(scene.anywhere)
            {
                // Something to read: a click anywhere goes on.
                var all=UiKit.Box(guideLayer118,"GuideAnywhere118",0,0,1920,1080,Color.clear,true);var button=UiKit.Component<Button>(all.gameObject);
                button.transition=Selectable.Transition.None;button.targetGraphic=all.GetComponent<Image>();button.onClick.RemoveAllListeners();button.onClick.AddListener(NextGuide118);
            }
            for(int i=0;i<open.Length;i++)
            {
                var ring=UiKit.Ring(guideLayer118,"GuideRing118_"+i,open[i].x-4,open[i].y-4,open[i].width+8,open[i].height+8,UiKit.Gold);
                ring.GetComponent<Image>().raycastTarget=false;UiKit.Component<Art072Pulse>(ring.gameObject).Configure(UiKit.Gold);
            }
            var clear=open.ToList();Vector2? tip=scene.carryTo??scene.hand;
            if(scene.hand.HasValue)
            {
                clear.Add(GuideHand118.Covers(tip.Value));
                // The hand travels: the bubble keeps clear of the whole way, not only of its two ends.
                if(scene.carryTo.HasValue)for(int i=0;i<12;i++)clear.Add(GuideHand118.Covers(Vector2.Lerp(scene.hand.Value,tip.Value,i/12f)));
            }
            DrawBubble118(scene,open,clear);
            if(!scene.hand.HasValue)return;
            var hand=UiKit.Box(guideLayer118,"GuideHand118",0,0,GuideHand118.Size.x,GuideHand118.Size.y,Color.white);
            var show=UiKit.Component<GuideHand118>(hand.gameObject);
            if(scene.carryTo.HasValue)show.Carry(scene.hand.Value,scene.carryTo.Value,!Motion118);else show.Tap(scene.hand.Value,!Motion118);
        }
        private void DrawBubble118(Scene118 scene,Rect[] open,List<Rect> clear)
        {
            const float side=30,foot=64;bool steps=guide07&&tip118==0;
            var paper=UiKit.PaperFrame(guideLayer118,"FirstRunGuide",0,0,600,200,UiKit.Paper,UiKit.Ink,true);
            var frame=FrameInsets11(paper.GetComponent<Image>());
            var words=UiKit.Text(paper,"GuideBody",scene.text,side,0,1200,60,30,LabelOn11(paper,UiKit.Ink),TextAlignmentOptions.TopLeft);
            words.textWrappingMode=TextWrappingModes.NoWrap;words.overflowMode=TextOverflowModes.Overflow;words.lineSpacing=8;
            var need=words.GetPreferredValues(scene.text,Mathf.Infinity,Mathf.Infinity);
            float dotsW=steps?GuideSteps118*22:0,skipW=steps?148:0,nextW=scene.next!=null?148:0;
            float rowW=dotsW+(skipW>0?skipW+20:0)+(nextW>0?nextW+12:0);
            float w=Mathf.Max(Mathf.Ceil(need.x),rowW)+2*side,h=frame.w+18+Mathf.Ceil(need.y)+16+foot+frame.y+8;
            var place=PlaceBubble118(w,h,open,clear);
            paper.anchoredPosition=new Vector2(place.x,-place.y);paper.sizeDelta=new Vector2(w,h);
            words.rectTransform.anchoredPosition=new Vector2(side,-(frame.w+18));words.rectTransform.sizeDelta=new Vector2(w-2*side,need.y+4);
            float rowY=h-frame.y-8-foot;
            if(steps)
                for(int i=0;i<GuideSteps118;i++)
                {
                    bool here=i==guideStep07;float d=here?16:10;
                    var dot=UiKit.Box(paper,"GuideDot118_"+i,side+i*22+8-d*.5f,rowY+foot*.5f-d*.5f,d,d,i<=guideStep07?CueOn11(paper,UiKit.Primary):Alpha14(UiKit.Ink,.28f)).GetComponent<Image>();
                    dot.sprite=UiKit.Template("ui_pip_dot");dot.preserveAspect=true;dot.raycastTarget=false;
                }
            float right=w-side+8;
            if(nextW>0)
            {
                right-=nextW;
                var next=Primary16(paper,"GuideNext118",scene.next,right,rowY+2,nextW,60,NextGuide118);
                next.GetComponentInChildren<TextMeshProUGUI>().fontSize=24;right-=12;
            }
            if(steps)SolidButton11(paper,"DismissGuide","跳过教程",right-skipW,rowY+2,skipW,60,DismissGuide07,true,21);
            UiKit.Component<GuidePop118>(paper.gameObject).Play((guide07?"g"+guideStep07:"t"+tip118)+scene.text,Motion118);
        }
        /// <summary>The place nearest to what is shown that covers neither it nor the hand.</summary>
        private static Vector2 PlaceBubble118(float w,float h,Rect[] open,List<Rect> clear)
        {
            var about=open[0].center;Vector2 best=new Vector2((1920-w)*.5f,(1080-h)*.5f);float near=float.PositiveInfinity;
            for(float y=24;y+h<=1064;y+=10)
                for(float x=24;x+w<=1896;x+=12)
                {
                    var here=new Rect(x-16,y-16,w+32,h+32);if(clear.Any(r=>here.Overlaps(r)))continue;
                    float dx=here.center.x-about.x,dy=here.center.y-about.y,distance=dx*dx+dy*dy;
                    if(distance<near){near=distance;best=new Vector2(x,y);}
                }
            return best;
        }
        /// <summary>The guide steps back while the player carries something, and is away while the table is busy.</summary>
        private void TickGuide118(float seconds)
        {
            if(guideHeld118&&!IsBusy&&!modal&&!inMenu)DrawGuide07();
            if(guideGroup118==null)return;
            bool there=guideShown118&&!modal&&!inMenu&&!IsBusy;
            float goal=!there?0:draggedDie07!=null||IsControllerDragging?.35f:1;
            guideGroup118.blocksRaycasts=there&&draggedDie07==null&&!IsControllerDragging;
            guideGroup118.alpha=Motion118?Mathf.MoveTowards(guideGroup118.alpha,goal,seconds/.16f):goal;
            if(!guideShown118&&guideGroup118.alpha<=0&&guideLayer118.childCount>0)UiKit.Clear(guideLayer118);
        }
    }

    /// <summary>The bubble of the guide grows in when it has something new to say.</summary>
    public sealed class GuidePop118:MonoBehaviour
    {
        private string said;private float elapsed=-1;
        public void Play(string what,bool moving)
        {
            bool fresh=said!=what;said=what;transform.localScale=Vector3.one;
            if(!moving){elapsed=-1;return;}
            if(fresh)elapsed=0;
            if(elapsed>=0)Apply();
        }
        private void LateUpdate(){if(elapsed<0)return;elapsed+=Time.unscaledDeltaTime;Apply();}
        private void Apply()
        {
            float t=Mathf.Clamp01(elapsed/.18f),back=1+.10f*Mathf.Sin(t*Mathf.PI);
            transform.localScale=Vector3.one*(Mathf.Lerp(.92f,1,t)*(t<1?back:1));
            if(t>=1){elapsed=-1;transform.localScale=Vector3.one;}
        }
        private void OnDisable(){elapsed=-1;transform.localScale=Vector3.one;}
    }
}
