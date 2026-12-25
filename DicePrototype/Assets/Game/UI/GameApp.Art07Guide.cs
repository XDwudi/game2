using DiceCraft.Core;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private bool guide07;
        private int guideStep07;
        private string guideIdentity07;
        private Art07PanelMotion guideTail07;
        private bool guideInline07;
        private string boundaryTip07;
        public const string ZeroRollHintKey07="art07.hint.zero_rolls",RandomHintKey07="art07.hint.c53_preview",QualifiedHintKey07="art07.hint.qualified_continue";
        private void InitializeGuide07(){guide07=PlayerPrefs.GetInt("art07.guideSeen",0)==0;guideStep07=0;}
        private void ShowGuide07(){CloseModal();guide07=true;guideStep07=0;guideIdentity07=null;Refresh();}
        // V1.1.7 (S2, F5): four steps that say why, not five button names: see the target, roll and keep, make a hand and submit,
        // buy the first card. Each moves on with the player's own action; the last one ends when a card is bought.
        private const int GuideTarget117=0,GuideRoll117=1,GuideHand117=2,GuideBuy117=3;
        private void AdvanceGuide07(CommandKind kind,bool boughtCard=false)
        {
            if(!guide07)return;
            if(kind==CommandKind.NewRun)guideStep07=GuideTarget117;
            if(kind==CommandKind.Roll&&guideStep07==GuideTarget117)guideStep07=GuideRoll117;
            if(kind==CommandKind.ConfirmLocks&&guideStep07<=GuideRoll117)guideStep07=GuideHand117;
            if(kind==CommandKind.Submit&&guideStep07<=GuideHand117)guideStep07=GuideBuy117;
            if(boughtCard)EndGuide07();
        }
        /// <summary>Whether this purchase took a card off the shelf (loot and gift groups are not the shelf).</summary>
        private bool BoughtShelfCard117(SessionCommand cmd)=>cmd.kind==CommandKind.Buy&&presentationBefore07?.shop?.offers!=null&&
            presentationBefore07.shop.offers.Any(o=>o.offerId==cmd.offerId&&o.category=="controller"&&string.IsNullOrEmpty(o.groupId));
        private void DismissGuide07()
        {
            EndGuide07();Refresh();
            if(guideDockTailHold07)StartCoroutine(ReleaseGuideDock07());
        }
        /// <summary>Ends the guide for good (closed, or its last step done); the paper that is open fades.</summary>
        private void EndGuide07()
        {
            var paper=GuideElement07("FirstRunGuide");
            if(paper!=null)
            {
                if(guideTail07==null)
                {
                    var tail=UiKit.Rect(canvas.transform,"GuideFadeTail07",0,0,1920,1080);
                    guideTail07=UiKit.Component<Art07PanelMotion>(tail.gameObject);
                }
                guideTail07.CaptureExit(paper,.08f,reduced);
            }
            guideDockTailHold07=guideDocked07;guide07=false;guideIdentity07=null;PlayerPrefs.SetInt("art07.guideSeen",1);PlayerPrefs.Save();
        }
        private void DrawGuide07()
        {
            guideInline07=false;guideDocked07=false;
            if(guideDockTailHold07&&!guide07&&!inMenu&&!modal&&ViewState!=null){ApplyGuideDock07(ViewState.phase=="Shop");guideInline07=true;}
            if(DrawBoundaryTip07())return;
            // v1.1 (text proposal 5 #5): practice from the handbook shows the guide like an ordinary run; the debug workspace does not.
            if(!guide07||inMenu||modal||ViewState==null||IsDebugWorkspace||IsBusy)return;
            bool shop=ViewState.phase=="Shop";
            if(!shop&&ViewState.phase!="HandReady"&&ViewState.phase!="Selecting")return;
            // The boss's loot page and the face picker are pages of their own.
            if(shop&&(LootPage15||Session.IsLootPending||facePick14!=null))return;
            var hand=ViewState.hand;
            if(shop)guideStep07=GuideBuy117;
            else
            {
                if(guideStep07==GuideBuy117)return;
                if(hand!=null&&hand.hasRolled&&guideStep07<GuideRoll117)guideStep07=GuideRoll117;
                if(hand!=null&&hand.orderedLockedIds.Count>0&&guideStep07<GuideHand117)guideStep07=GuideHand117;
            }
            string title=GuideTitle117(guideStep07),body=GuideBody117(guideStep07);
            var obstacles=GuideObstacles07();
            RectTransform target=GuideTarget07(obstacles,out Rect targetBounds,out bool arrowFirst);
            if(target==null)return;
            const float w=400;float h=GuideHeight16;
            Rect paperBounds;
            // V1.1 W14: where the approaches to the target are few (the shop, the top bar), the arrow takes its spot first and the
            // paper then keeps clear of it (otherwise the paper could take the only free approach and leave no arrow).
            var paperObstacles=obstacles;
            if(arrowFirst){var spot=DrawGuideArrow07(targetBounds,obstacles,null,guideStep07,false);if(spot.HasValue)paperObstacles=new List<Rect>(obstacles){spot.Value};}
            if(!TryGuidePaper07(w,h,targetBounds,paperObstacles,out paperBounds,shop))
            {DrawGuideFallback07(targetBounds,obstacles,title,body,shop);return;}
            // One short arrow is anchored at the actual target, not at a guessed
            // paper-card coordinate. It does not draw a connector across HUD/dice.
            DrawGuideArrow07(targetBounds,obstacles,paperBounds,guideStep07);
            DrawGuidePaper07(paperBounds,title,body,shop);
        }
        private static string GuideTitle117(int step)=>(step+1)+" / 4  "+new[]{"看目标","掷骰留骰","凑牌型提交","买第一张卡"}[step];
        /// <summary>What a step says: at most two lines of the paper, the words of the buttons, numbers of the running stage.</summary>
        private string GuideBody117(int step)
        {
            var s=ViewState;
            switch(step)
            {
                case GuideTarget117:return "本关打到 "+CompactScore(s.stage.target)+" 分就过关，还能提交 "+s.stage.remainingSubmissions+" 手。先按“掷骰”。";
                case GuideRoll117:
                    if(s.phase=="HandReady")return "按“掷骰”开始这一手，还能掷 "+s.hand.rollsRemaining+" 次。";
                    return s.hand.rollsRemaining>0?"点想留的骰子，按“锁定”；其余按“重掷”，还能掷 "+s.hand.rollsRemaining+" 次。":"点想留的骰子，按“锁定”。这一手不能再掷了。";
                case GuideHand117:return "点数凑成牌型，倍率更高。\n按“提交”，只算锁定的骰子。";
                default:return "卡牌整局有效，变强主要靠它。\n挑一张按“购买”。";
            }
        }
        /// <summary>What a step points at, and the part of it the arrow aims at.</summary>
        private RectTransform GuideTarget07(List<Rect> obstacles,out Rect aim,out bool arrowFirst)
        {
            aim=default;arrowFirst=false;RectTransform target;
            switch(guideStep07)
            {
                case GuideTarget117:
                    // The target number stands inside the score frame of the top bar; the arrow comes from below the frame.
                    target=topScoreFrame11;arrowFirst=true;
                    if(target==null||!target.gameObject.activeInHierarchy)return null;
                    aim=GuideBounds07(target);
                    var number=target.Find("Target")?.GetComponent<TextMeshProUGUI>();
                    if(number!=null&&GlyphBox11(number,out var ink)){float x=GuideBounds07(number.rectTransform).x;aim=Rect.MinMaxRect(x+ink.xMin,aim.yMin,x+ink.xMax,aim.yMax);}
                    return target;
                case GuideRoll117:target=GuideElement07(ViewState.phase=="HandReady"?"Roll":"Die_"+visibleDice.FirstOrDefault());break;
                case GuideHand117:target=GuideElement07("Submit");break;
                default:arrowFirst=true;target=GuideCard117(obstacles);break;
            }
            if(target!=null)aim=GuideBounds07(target);
            return target;
        }
        /// <summary>The card of the shelf the last step points at: the first one that can be bought now and has room for the
        /// arrow in the header above it, then any card with that room, then the first card, then the shelf.</summary>
        private RectTransform GuideCard117(List<Rect> obstacles)
        {
            var cards=ViewState.shop.offers.Where(o=>o.category=="controller"&&string.IsNullOrEmpty(o.groupId)&&!o.sold)
                .OrderBy(o=>string.IsNullOrEmpty(ShopAvailability14(o))?0:1).Select(o=>GuideElement07("Offer_"+o.offerId)).Where(card=>card!=null).ToArray();
            return cards.FirstOrDefault(card=>DrawGuideArrow07(GuideBounds07(card),obstacles,null,GuideBuy117,false,true).HasValue)??cards.FirstOrDefault()??GuideElement07("ControllerShelf");
        }
        private void DrawGuidePaper07(Rect bounds,string title,string body,bool shop)
        {
            const float w=400;float h=GuideHeight16;
            var paper=UiKit.Frame(main,"FirstRunGuide",bounds.x,bounds.y,w,h,UiKit.Paper,UiKit.Ink);
            float close=Mathf.Max(60,40/Mathf.Max(.1f,canvas.scaleFactor));
            // Leave the paper’s printed bottom border clear at both heights.
            float textWidth=w-close-40;
            var heading=UiKit.Text(paper,"GuideTitle",title,16,1,textWidth,46,21,LabelOn11(paper,UiKit.Ink));
            var description=UiKit.Text(paper,"GuideBody",body,16,47,textWidth,h-56,20,LabelOn11(paper,UiKit.Ink));
            description.textWrappingMode=TextWrappingModes.Normal;description.overflowMode=TextOverflowModes.Overflow;
            description.text=WrapParagraph21(description,body,textWidth); // S2 (F5): whole words at the ends of the lines
            // V1.1.7 (N1-E 4): the title over two lines of text stands as far from the paper's upper edge as from its lower one. With
            // one line the title keeps that place.
            if(GlyphBox11(heading,out var titleInk)&&GlyphBox11(description,out var bodyInk))
            {
                const float between=14;var frame=FrameInsets11(paper.GetComponent<Image>());
                float words=bodyInk.height+Mathf.Max(0,2-description.textInfo.lineCount)*description.textInfo.lineInfo[0].lineHeight;
                float top=frame.w+Mathf.Max(2,(h-frame.w-frame.y-titleInk.height-between-words)*.5f);
                heading.rectTransform.anchoredPosition=new Vector2(16,-(top-titleInk.yMin));
                description.rectTransform.anchoredPosition=new Vector2(16,-(top+titleInk.height+between-bodyInk.yMin));
            }
            UiKit.ActionButton(paper,"DismissGuide","×",w-close-8,6,close,close,DismissGuide07,UiKit.Paper);
            AnimateGuide07(paper,shop);
        }
        private void AnimateGuide07(RectTransform paper,bool shop)
        {
            string identity=ViewState.runId+"/"+guideStep07+"/"+shop+"/"+guideInline07;
            bool fresh=guideIdentity07!=identity;guideIdentity07=identity;
            if(fresh&&guideTail07!=null)guideTail07.CancelTail();
            UiKit.Component<Art07PanelMotion>(paper.gameObject).Enter(.12f,.08f,fresh,reduced);
        }
        private void DrawGuideFallback07(Rect target,List<Rect> obstacles,string title,string body,bool shop)
        {
            // Keep the existing notice-suspension flag; the rendered content is a full paper.
            guideInline07=true;guideDocked07=true;
            Rect bounds=ApplyGuideDock07(shop);
            // Re-read live obstacles after the local reflow. The arrow stays a
            // short mark at the real action target; it never crosses card text.
            DrawGuideArrow07(target,GuideObstacles07(),bounds,guideStep07);
            DrawGuidePaper07(bounds,title,body,shop);
        }

        private RectTransform GuideElement07(string name)
        {
            for(int i=0;i<main.childCount;i++)
            {
                var child=main.GetChild(i) as RectTransform;
                if(child!=null&&child.gameObject.activeInHierarchy&&child.name==name)return child;
            }
            return null;
        }
        private Rect GuideBounds07(RectTransform rect)
        {
            var corners=new Vector3[4];rect.GetWorldCorners(corners);
            Vector2 low=new Vector2(float.MaxValue,float.MaxValue),high=new Vector2(float.MinValue,float.MinValue);
            for(int i=0;i<4;i++)
            {
                Vector3 local=main.InverseTransformPoint(corners[i]);var point=new Vector2(local.x,-local.y);
                low=Vector2.Min(low,point);high=Vector2.Max(high,point);
            }
            // S2 (F5): cards that are still rising into the shop count at their resting place, or the arrow would end inside them.
            Vector2 rest=main.TryGetComponent<Art07ShopEntrance>(out var entrance)?entrance.ToRest117(rect):Vector2.zero;
            return Rect.MinMaxRect(low.x+rest.x,low.y-rest.y,high.x+rest.x,high.y-rest.y);
        }
        private Rect GuideDieBounds07(string id,Rect hit)
        {
            var orientation=table.GetFaceOrientation(id);
            if(orientation==null||table.viewCamera==null)return hit;
            Rect result=hit;
            foreach(var renderer in orientation.GetComponentsInChildren<Renderer>(false))
            {
                if(!renderer.enabled)continue;Bounds b=renderer.bounds;
                for(int i=0;i<8;i++)
                {
                    Vector3 world=b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                    Vector3 screen=table.viewCamera.WorldToScreenPoint(world);if(screen.z<=0)continue;
                    Vector2 point=ScreenToDesign(screen);result=Rect.MinMaxRect(Mathf.Min(result.xMin,point.x),Mathf.Min(result.yMin,point.y),Mathf.Max(result.xMax,point.x),Mathf.Max(result.yMax,point.y));
                }
            }
            return result;
        }
        /// <summary>S2 (F5): the empty and the closed places of the shop stay visible too: the paper lies where nothing is drawn.</summary>
        private static readonly string[] GuidePlaces117={"EmptyControllerOffer","ClosedCardSlot117_","ClosedItemSlot117_","OwnedItemEmpty","OwnedDieCell"};
        private List<Rect> GuideObstacles07()
        {
            var result=new List<Rect>();
            foreach(var button in main.GetComponentsInChildren<Button>(false))result.Add(GuideBounds07((RectTransform)button.transform));
            foreach(var rect in main.GetComponentsInChildren<RectTransform>(false))
                if(rect.name.StartsWith("Product_")||rect.name=="SelfStudy"||GuidePlaces117.Any(place=>rect.name.StartsWith(place,System.StringComparison.Ordinal)))result.Add(GuideBounds07(rect));
            foreach(var text in main.GetComponentsInChildren<TextMeshProUGUI>(false))
                if(!string.IsNullOrWhiteSpace(text.text))result.Add(GuideBounds07(text.rectTransform));
            foreach(var die in dieCenters)
            {
                var hit=GuideElement07("Die_"+die.Key);if(hit!=null)result.Add(GuideDieBounds07(die.Key,GuideBounds07(hit)));
            }
            return result;
        }
        private static bool GuideClear07(Rect rect,List<Rect> obstacles,float gap=6)
        {
            rect=Rect.MinMaxRect(rect.xMin-gap,rect.yMin-gap,rect.xMax+gap,rect.yMax+gap);
            foreach(var blocked in obstacles)if(rect.Overlaps(blocked))return false;
            return true;
        }
        private static bool TryGuidePaper07(float width,float height,Rect target,List<Rect> obstacles,out Rect result,bool shop=false)
        {
            result=default;float best=float.PositiveInfinity;
            // Search only the table; numbers and navigation are never sacrificed (they are obstacles). V1.1 (W11): the play
            // screen starts under its top bar. S2 (F5): the shop is searched whole, down to the foot of 我的构筑.
            for(float y=shop?24:96;y+height<=(shop?1064:1056);y+=16)
                for(float x=24;x+width<=1896;x+=16)
                {
                    var candidate=new Rect(x,y,width,height);if(!GuideClear07(candidate,obstacles,8))continue;
                    float distance=(candidate.center-target.center).sqrMagnitude;
                    if(distance>=best)continue;best=distance;result=candidate;
                }
            return !float.IsPositiveInfinity(best);
        }
        /// <summary>Draws one arrow at the first free approach to the target (or, with <paramref name="draw"/> false, only finds
        /// it); returns its bounds, or null when every approach is blocked. S2 (F5): it is as long as the free room allows, and
        /// the steps that point into a full page (the top bar, the shelf) stand on their side of the target.</summary>
        private Rect? DrawGuideArrow07(Rect target,List<Rect> obstacles,Rect? paper,int step,bool draw=true,bool headerOnly=false)
        {
            bool die=step==GuideRoll117&&ViewState.phase!="HandReady";
            Vector2[] directions=die?new[]{Vector2.right,Vector2.left,Vector2.down,Vector2.up}:
                step==GuideTarget117?new[]{Vector2.up}:headerOnly?new[]{Vector2.down}:
                new[]{Vector2.down,Vector2.up,Vector2.right,Vector2.left};
            foreach(float length in step==GuideHand117?new[]{24f,12f,8f}:new[]{44f,34f,24f,12f,8f})foreach(var direction in directions)
            {
                if(headerOnly&&length<24)return null;
                Vector2 tip=direction==Vector2.down?new Vector2(target.center.x,target.yMin-4):
                    direction==Vector2.up?new Vector2(target.center.x,target.yMax+4):
                    direction==Vector2.right?new Vector2(target.xMin-4,target.center.y):new Vector2(target.xMax+4,target.center.y);
                // Design-space Y points down. Vector2.down represents the arrow
                // from above, so convert its direction before drawing the lines.
                Vector2 travel=new Vector2(direction.x,-direction.y),start=tip-travel*length,normal=new Vector2(-travel.y,travel.x);
                float head=Mathf.Min(14,length*.6f),wing=length<24?6:10,line=length<24?3:5;
                Vector2 a=tip-travel*head+normal*wing,b=tip-travel*head-normal*wing;
                Vector2 min=Vector2.Min(Vector2.Min(start,tip),Vector2.Min(a,b))-Vector2.one*2,max=Vector2.Max(Vector2.Max(start,tip),Vector2.Max(a,b))+Vector2.one*2;
                var bounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
                if(bounds.xMin<8||bounds.xMax>1912||bounds.yMin<8||bounds.yMax>1072||paper.HasValue&&bounds.Overlaps(paper.Value)||!GuideClear07(bounds,obstacles,0))continue;
                if(!draw)return bounds;
                // On the shelf's header strip the hue moves as far as the style's strip needs (CueOn11).
                Color ink=step==GuideBuy117&&main.Find("ControllerShelf/HeaderStrip") is RectTransform strip?CueOn11(strip,UiKit.Gold):UiKit.Gold;
                var arrow=UiKit.Rect(main,"GuideArrow",bounds.x,bounds.y,bounds.width,bounds.height);
                Vector2 origin=bounds.position,back=travel*(line*.7f); // the stem ends inside the head, not past its point
                GuideArrowLine07(arrow,"Stem",start-origin,tip-back-origin,line,ink);GuideArrowLine07(arrow,"HeadA",a-origin,tip-origin,line,ink);GuideArrowLine07(arrow,"HeadB",b-origin,tip-origin,line,ink);
                // A geometry marker, not a hit target: regression tests check
                // that the actual tip terminates outside the live target edge.
                UiKit.Rect(arrow,"GuideArrowTip",tip.x-origin.x,tip.y-origin.y,0,0);
                return bounds;
            }
            return null;
        }
        private static void GuideArrowLine07(Transform parent,string name,Vector2 from,Vector2 to,float width,Color ink)
        {
            Vector2 delta=to-from,center=(from+to)*.5f;
            var line=UiKit.Box(parent,name,center.x,center.y,delta.magnitude,width,ink);
            line.pivot=new Vector2(.5f,.5f);line.localRotation=Quaternion.Euler(0,0,-Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
        }
        private bool DrawBoundaryTip07()
        {
            if(inMenu||modal||ViewState==null||IsDebugWorkspace||IsBusy||Session.HasPendingSave)return false;
            if(ViewState.phase!="HandReady"&&ViewState.phase!="Selecting"){boundaryTip07=null;return false;}
            bool zero=ViewState.hand!=null&&ViewState.hand.hasRolled&&ViewState.hand.rollsRemaining==0;
            bool random=ViewSources.Any(source=>source.abilityId=="C53");
            bool qualified=ViewState.stage.qualified&&ViewState.stage.remainingSubmissions>0;
            if(boundaryTip07==ZeroRollHintKey07&&!zero||boundaryTip07==RandomHintKey07&&!random||boundaryTip07==QualifiedHintKey07&&!qualified)boundaryTip07=null;
            if(string.IsNullOrEmpty(boundaryTip07))
            {
                if(zero&&PlayerPrefs.GetInt(ZeroRollHintKey07,0)==0)boundaryTip07=ZeroRollHintKey07;
                else if(random&&PlayerPrefs.GetInt(RandomHintKey07,0)==0)boundaryTip07=RandomHintKey07;
                else if(qualified&&PlayerPrefs.GetInt(QualifiedHintKey07,0)==0)boundaryTip07=QualifiedHintKey07;
            }
            if(string.IsNullOrEmpty(boundaryTip07) || main.Find("Clear")?.gameObject.activeSelf == true)return false;
            // v1.1 (W09): the card is named, not shown by its id C53.
            string body=boundaryTip07==ZeroRollHintKey07?"不能再掷了，还能锁定、排序、提交":boundaryTip07==RandomHintKey07?"提交时抽取"+NameOf("C53")+"的得分倍率":"已达标！继续提交，或结束本关领奖励";
            // Reuse the hint line. No paper card covers dice, score, or the action buttons.
            var reason=main.Find("ActionReason")?.GetComponent<TextMeshProUGUI>();
            if(reason==null)return false;
            // V1.1 (W11): the hint tab sits left of the action buttons; the close button takes its right end.
            var hint=L11.hint;
            reason.rectTransform.sizeDelta=new Vector2(hint.width-32-68,hint.height-12);
            reason.text=BalancedLines11(reason,"提示："+body,hint.width-32-68);reason.color=LabelOn11(main.Find("ActionReasonUnderlay") as RectTransform,UiKit.Gold);
            UiKit.ActionButton(main,"DismissBoundaryHint07","×",hint.xMax-70,hint.y+(hint.height-60)*.5f,60,60,DismissBoundaryTip07,UiKit.Paper);
            return true;
        }
        private void DismissBoundaryTip07()
        {
            if(string.IsNullOrEmpty(boundaryTip07))return;
            PlayerPrefs.SetInt(boundaryTip07,1);PlayerPrefs.Save();boundaryTip07=null;Refresh();
        }
    }
}
