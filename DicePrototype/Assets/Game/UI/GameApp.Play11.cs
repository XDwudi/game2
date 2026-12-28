using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1 task W11: the play screen golden sample (docs/specs/v11/PLAY_LAYOUT.md). Presentation only: every value comes
    // from the committed run state or the session's pure previews; no rule, save or random state is touched here.
    // Coordinates are 1920x1080 design units. Colours are read from UiKit at draw time (THEME_SPEC section 1); text sits on
    // a surface (top bar, panels, chips, cards), never directly on the table, so a light table theme stays readable.
    public sealed partial class GameApp
    {
        /// <summary>Captures only: hide the debug-workspace markers so a fixture scene shows what a player would see.</summary>
        public static bool CleanCapture11;

        private struct Layout11
        {
            public Rect top,cards,stage,tray,dice,chips,resources,submit,info,rail,settle,hint,roll,confirm,submitAction,end;
        }
        private static readonly Rect StageCardArea11=new Rect(1496,96,392,244);
        private Layout11 L11
        {
            get
            {
                float info=300;
                return new Layout11
                {
                    top=new Rect(16,12,1888,72),cards=new Rect(32,96,1448,244),stage=StageCardArea11,
                    tray=new Rect(32,352,1448,376),dice=new Rect(52,374,1408,276),chips=new Rect(52,660,1408,60),
                    resources=new Rect(1496,352,392,376),submit=new Rect(32,740,1448,202),
                    info=new Rect(32,740,info,202),rail=new Rect(32+info+12,740,1448-info-12,202),settle=new Rect(1496,740,392,202),
                    hint=new Rect(32,958,512,88),
                    // V1.1.8 (A6): 重掷 and 提交 are the two actions of a hand; 锁定 is a small one between them.
                    roll=new Rect(560,962,352,80), confirm=new Rect(928,962,184,80),
                    submitAction=new Rect(1128,962,352,80), end=new Rect(1496,962,392,80)
                };
            }
        }
        private bool PlayPhase11=>ViewState!=null&&(ViewState.phase=="HandReady"||ViewState.phase=="Selecting");
        // The top bar frames the stage select, the play screen and the stage settlement: when the last hand of a stage hands
        // over to the settlement, the score frame stays where the player was reading it.
        private bool FramePhase11=>PlayPhase11||ViewState?.phase=="StagePreview"||ViewState?.phase=="StageSettlement";
        /// <summary>Text drawn straight on the table felt (the trays are open frames): ink on a light felt, light text on a dark one.</summary>
        private static Color OnFelt11{get{var f=UiKit.Felt;return UiKit.OnFelt(.2126f*f.r+.7152f*f.g+.0722f*f.b>.5f?UiKit.Ink:UiKit.TextColor);}}
        private string StageKind11=>ViewState==null?"normal":Slot116(ViewState.stage.stageIndex)?.stageKind??"normal"; // v1.1.6 (W7a): through StageTable by the stage's place (it was clamped to stage 24)
        private bool StageRisk11=>ViewState!=null&&(ViewState.phase=="StagePreview"?PreviewRisk07:ViewState.stage.risk);
        /// <summary>Boss cues apply while its modifier is in force; a scapegoat that lifted it returns the table to normal.</summary>
        private bool BossActive11=>StageKind11=="boss"&&ViewState.phase!="StagePreview"&&!string.IsNullOrEmpty(ViewState.stage.modifierId)&&!ViewState.stage.modifierNullified;
        /// <summary>Pressure cues follow the accepted pressure challenge (target x1.5); a pressure stage played as the ordinary challenge looks ordinary.</summary>
        private bool PressureActive11=>StageKind11=="pressure"&&StageRisk11;
        private Color StageTint11=>BossActive11?UiKit.Boss:PressureActive11?UiKit.Pressure:UiKit.PanelLight;

        /// <summary>The player-facing short text of a content item (W10 shortText); the rule description stays for the details view.</summary>
        private string ShortText11(string id)
        {
            string text=null;
            if(string.IsNullOrEmpty(id))return "";
            if(id.StartsWith("C"))text=Config.Controller(id).shortText;
            else if(id.StartsWith("I"))text=Config.Consumable(id).shortText;
            else if(id.StartsWith("O"))text=Config.Service(id).shortText;
            else if(id.StartsWith("U"))text=Config.Upgrade(id).shortText;
            else if(id.StartsWith("B"))text=Config.Modifier(id).shortText;
            else if(id.StartsWith("L"))text=Config.Loot(id).shortText;
            if(!string.IsNullOrWhiteSpace(text))return text;
            string d=Description(id);int stop=d.IndexOf('。');return stop>0?d.Substring(0,stop+1):d;
        }
        // Shop and inventory rules use the authored short text once, followed by any extra rule.
        // Upgrade levels, gold offers and other synthetic descriptions keep their original live values.
        private string PlayerRules11(string id, bool hover = false)
        {
            if(string.IsNullOrEmpty(id))return "";
            string details;
            switch(id[0])
            {
                case 'C': details=Config.Controller(id).details;break;
                case 'I':
                    details=Config.Consumable(id).details;
                    if (hover && !string.IsNullOrEmpty(details))
                        details=string.Join("；",details.Split('；').Take(3));
                    break;
                case 'O': details=Config.Service(id).details;break;
                case 'U': details=Config.Upgrade(id).details;break;
                case 'L': details=Config.Loot(id).details;break;
                default: return Description(id);
            }
            string brief=ShortText11(id);
            // V1.1.8: a rule a line; the configuration joins them with "；".
            return string.IsNullOrWhiteSpace(details)||details==brief?brief:brief+"\n"+details.Replace("；","\n");
        }
        /// <summary>V1.1.8: the rules of a good after its first sentence, one entry each.</summary>
        private string[] MoreRows118(string id)=>PlayerRules11(id).Split('\n').Skip(1).ToArray();
        private string Details11(string id)
        {
            string text=null;
            if(id.StartsWith("C"))text=Config.Controller(id).details;
            else if(id.StartsWith("I"))text=Config.Consumable(id).details;
            else if(id.StartsWith("B"))text=Config.Modifier(id).details;
            return string.IsNullOrWhiteSpace(text)?Description(id):text.Replace("；","\n");
        }
        private static RectTransform Surface11(Transform parent,string name,float x,float y,float w,float h,string template,Color tint,bool raycast=false)
        {
            var r=UiKit.Box(parent,name,x,y,w,h,tint,raycast);var image=r.GetComponent<Image>();
            image.sprite=UiKit.Template(template);image.type=image.sprite!=null?Image.Type.Sliced:Image.Type.Simple;image.fillCenter=true;
            image.pixelsPerUnitMultiplier=1;
            PixelFrame114.Attach(image);
            return r;
        }
        /// <summary>A one-line label centred inside a tab's drawn frame; the tab grows downward as far as the text size needs
        /// (W11b: a label centred on the rect sat on the tab's lip at 125 % and 150 %).</summary>
        private static TextMeshProUGUI TabLabel11(RectTransform tab,string name,string text,float font,Color color,float padX=0)
        {
            var frame=FrameInsets11(tab.GetComponent<Image>());var size=tab.sizeDelta;
            tab.sizeDelta=new Vector2(size.x,Mathf.Max(size.y,Mathf.Ceil(font+frame.y+frame.w+4)));
            var box=ChipText11(tab);
            return NoWrap11(UiKit.Text(tab,name,text,box.x+padX,box.y,Mathf.Max(1,box.width-2*padX),box.height,font,color,TextAlignmentOptions.Center));
        }
        private static string Hex11(Color c)=>"#"+ColorUtility.ToHtmlStringRGB(c);
        private static TextMeshProUGUI NoWrap11(TextMeshProUGUI t){t.textWrappingMode=TextWrappingModes.NoWrap;t.overflowMode=TextOverflowModes.Overflow;return t;}

        // ================================================================ top bar (PLAY_LAYOUT 1, TopBar11)
        private TextMeshProUGUI topScore11;
        private RectTransform topScoreFrame11;
        private void TopBar11()
        {
            var s=ViewState;var l=L11;bool play=PlayPhase11||s.phase=="StageSettlement";
            // "Stats07" keeps the name of the old status column it replaces: the qualified stamp, the cold-load badge and
            // the settlement backdrop already address the run status HUD by this name.
            var bar=Surface11(main,"Stats07",l.top.x,l.top.y,l.top.width,l.top.height,"ui_topbar",UiKit.Panel);
            float right=l.top.xMax-8,pauseX=right-108,handX=pauseX-12-108;bool debug=DebugUnlocked&&IsDebugWorkspace&&!CleanCapture11;
            float clusterLeft=debug?handX-12-148:handX;
            float goldW=176,goldX=clusterLeft-16-goldW;
            // Stage tag: number on a chip tinted by stage kind. v1.1.6 (W7a): "无尽第 N 关" on a wider chip, shrunk to it when long.
            float tagW=Slot116(s.stage.stageIndex)?.IsEndless==true?232:160;
            var tag=Surface11(bar,"StageTag11",8,8,tagW,56,"ui_chip_formula",StageTint11);
            var stage=NoWrap11(UiKit.Text(tag,"StageLabel11",StageLabel116(s.stage.stageIndex),0,2,tagW,48,28,UiKit.TextColor,TextAlignmentOptions.Center));
            stage.fontStyle=FontStyles.Bold;UiKit.Role(stage,TextRole.StageNumber);stage.color=LabelOn11(tag);
            float stageW=stage.GetPreferredValues(stage.text).x;if(stageW>tagW-16)stage.fontSize*=(tagW-16)/stageW;
            // Eight chapter points and, under them, the chapter caption with the stage kind. The caption's glyphs end above the
            // bar's drawn bottom frame (read from the bar's art: the default bar has an inner line 15 units up), and the points
            // move up and shrink as far as the caption needs at the larger text sizes (W11b). v1.1.6 (W7a): endless: the group's 3 stages.
            float dotsX=8+tagW+20;int chapters=DiceCraft.Presentation.EndlessView116.ProgressPoints(Config,s.stage.stageIndex,out int chapter);
            string kindWord=StageKindLabel10(s.stage.stageIndex,StageRisk11);
            string kindColored=BossActive11||PressureActive11?"<color="+Hex11(CueOn11(bar,Color.Lerp(StageTint11,UiKit.TextColor,.25f)))+">"+kindWord+"</color>":kindWord;
            var caption=NoWrap11(UiKit.Text(bar,"Chapter",CycleLabel116(s.stage.stageIndex)+" · "+kindColored,dotsX,36,Mathf.Max(chapters*24+40,PreferredWidth11(CycleLabel116(s.stage.stageIndex)+" · "+kindWord,Body11(20))+4),32,Body11(20),LabelOn11(bar,UiKit.Muted)));
            caption.richText=true;caption.ForceMeshUpdate();
            var frameInsets=FrameInsets11(bar.GetComponent<Image>());
            float glyphTop=-caption.textBounds.max.y,glyphBottom=-caption.textBounds.min.y;
            float captionTop=Mathf.Min(36,l.top.height-frameInsets.y-2-glyphBottom);
            caption.rectTransform.anchoredPosition=new Vector2(dotsX,-captionTop);
            // The current point (and its ring, 3 units out) ends 3 units above the caption's glyphs; the ring stays inside
            // the bar's top frame.
            float dotsLimit=captionTop+glyphTop-6;
            float dotsTop=Mathf.Max(frameInsets.w+3,Mathf.Min(12,dotsLimit-20));
            float dotSize=Mathf.Clamp(dotsLimit-dotsTop,14,20);
            for(int i=0;i<chapters;i++)
            {
                bool done=i<chapter,current=i==chapter;float size=current?dotSize:dotSize*.7f;
                var dot=UiKit.Box(bar,"ChapterDot"+i,dotsX+i*24+(20-size)*.5f,dotsTop+(dotSize-size)*.5f,size,size,current?StageTint11:done?UiKit.Gold:UiKit.PanelLight).GetComponent<Image>();
                dot.sprite=UiKit.Template("ui_pip_dot");dot.preserveAspect=true;
                if(current){var ring=UiKit.Ring(bar,"ChapterCurrentRing11",dotsX+i*24+(20-dotSize)*.5f-3,dotsTop-3,dotSize+6,dotSize+6,UiKit.Paper);ring.GetComponent<Image>().pixelsPerUnitMultiplier=6;}
            }
            // Practice and the debug workspace keep their own label; an ordinary run leaves it empty.
            string edition=IsPracticeRun11?"练习模式":IsDebugWorkspace&&!CleanCapture11?"调试对局":"";
            float captionW=caption.GetPreferredValues(caption.text).x;
            NoWrap11(UiKit.Text(bar,"Edition",edition,dotsX+captionW+12,captionTop,140,32,20,LabelOn11(bar,IsDebugWorkspace?UiKit.Violet:UiKit.Gold)));
            // The score frame starts after the caption line (and its practice / debug label), so the two never touch.
            float editionW=edition.Length>0?PreferredWidth11(edition,20)+12:0;
            float frameX=Mathf.Max(dotsX+chapters*24+56,dotsX+captionW+editionW+20),frameRight=goldX-l.top.x-16-(play?284:0);
            if(play)DrawTopScore11(bar,frameX,Mathf.Min(560,frameRight-frameX));
            else
            {
                // Stage select: the stage has not started, its target is chosen on the cards below.
                topScore11=null;topScoreFrame11=null;
            }
            // Gold.
            var coin=UiKit.Box(bar,"MoneyIcon11",goldX-l.top.x+6,18,36,36,Color.white).GetComponent<Image>();coin.sprite=UiKit.Template("ui_icon_coin");coin.preserveAspect=true;coin.gameObject.SetActive(coin.sprite!=null);
            var money=NoWrap11(UiKit.Text(bar,"Money",PlayerNumberFormat.Gold(s.gold),goldX-l.top.x+48,6,goldW-48-44,60,34,LabelOn11(bar,UiKit.Gold),TextAlignmentOptions.MidlineRight));
            money.fontStyle=FontStyles.Bold;
            NoWrap11(UiKit.Text(bar,"MoneyLabel11","金币",goldX-l.top.x+goldW-42,6,42,60,Body11(20),LabelOn11(bar,UiKit.Muted),TextAlignmentOptions.MidlineLeft));
            if(IsDebugWorkspace&&!CleanCapture11)UiKit.Box(main,"DebugMark",0,0,1920,6,UiKit.Violet);
        }
        /// <summary>Score frame of the top bar: stage score / target and the progress bar. The stamp slot sits to its right.</summary>
        private void DrawTopScore11(RectTransform bar,float x,float w)
        {
            var s=ViewState;
            var frame=UiKit.Inset(bar,"StageScoreFrame",x,6,w,60);topScoreFrame11=frame;PixelFrame114.Attach(frame.GetComponent<Image>()); // S2 (F9): its short sides
            string shown=DisplayedStageScore11();
            // Right-aligned in its reserved width: while a total rolls in, the digits grow toward the left and stay next to "/".
            // V1.1.8 (E2, B3): the whole frame is the progress bar; the two numbers stand on it, centred. The fill keeps its hue only
            // as far as the numbers read on it (FillUnder118), so they need one colour for both the filled and the empty part.
            BigIntegerRatio11(shown,s.stage.target,out float ratio);
            var edge=FrameInsets11(frame.GetComponent<Image>());float barX=Mathf.Max(3,edge.x+1),barY=Mathf.Max(3,edge.w+1),barH=60-barY-Mathf.Max(3,edge.y+1);
            var track=UiKit.Progress(frame,"StageProgress072",barX,barY,w-barX-Mathf.Max(3,edge.z+1),barH,ratio,s.stage.qualified?UiKit.Gold:PressureActive11?UiKit.Pressure:UiKit.Blue,s.runId+"|"+s.stage.stageId);
            Color digits=LabelOn11(track,UiKit.TextColor);FillUnder118(track.Find("Fill").GetComponent<Image>(),digits);
            topScore11=NoWrap11(UiKit.Text(frame,"StageScore",CompactScore(shown),14,barY,w*.5f,barH,34,digits,TextAlignmentOptions.MidlineRight));
            topScore11.fontStyle=FontStyles.Bold;
            // While a total rolls in, reserve the width of the final stage score so the target never moves under it.
            string widest=IsPresenting07&&receipt07!=null&&lastPresentationAfter07?.stage?.stageId==s.stage.stageId?CompactScore(receipt07.StageScoreAfter):topScore11.text;
            float scoreW=Mathf.Min(w*.55f,Mathf.Max(topScore11.GetPreferredValues(topScore11.text).x,topScore11.GetPreferredValues(widest).x)+4);topScore11.rectTransform.sizeDelta=new Vector2(scoreW,barH);
            UiKit.Component<Art072ValuePop>(topScore11.gameObject).Configure(s.runId+"|"+s.stage.stageId+"|StageScore",shown);
            // The score pops (scale up to Art072ValuePop.Peak from its left edge) when it changes: the target starts after the
            // popped width, so the two numbers never touch.
            string goal="/ "+CompactScore(s.stage.target);float goalW=PreferredWidth11(goal,32)+4,room=w-(BestHandOnly112?0:80);
            float left=BestHandOnly112?14:Mathf.Max(14,(w-scoreW*Art072ValuePop.Peak-8-goalW)*.5f);
            topScore11.rectTransform.anchoredPosition=new Vector2(left,-barY);
            float targetX=left+scoreW*Art072ValuePop.Peak+8;
            var target=NoWrap11(UiKit.Text(frame,"Target",goal,targetX,barY,Mathf.Max(40,w-targetX-26),barH,32,digits,TextAlignmentOptions.MidlineLeft));
            DrawBestHandNote112(frame,target,w); // v1.1.2 (RULES_DELTA 8, W7 U6): "本关只算最高一手" under 独木桥
            ShineScoreBar118(track,s.runId+"|"+s.stage.stageId,ratio>=1);
            UiKit.Rect(bar,"QualifiedStampSlot07",x+w+12,10,272,52);
            // v1.1.5 (review round 6): also when this stage's stamp was hidden (leaving for the main menu hides it, and only a new
            // stamp would show it again), so a stage qualified before pause -> main menu -> continue keeps its check.
            if(s.stage.qualified&&(qualifiedStamp07==null||qualifiedStage07!=s.stage.stageId||!qualifiedStamp07.Shown))
            {
                var badge=UiKit.Frame(frame,"QualifiedSavedBadge07",w-40,16,28,28,UiKit.Gold,UiKit.Ink);
                UiKit.Text(badge,"Check","✓",-3,-3,34,34,UiKit.ReadableSize114(16, 22),LabelOn11(badge.Find("Fill") as RectTransform),TextAlignmentOptions.Center);
            }
        }
        /// <summary>Where a gold change pops on the play screen: in the top bar, in the slot right of the score frame (the
        /// qualified-stamp slot), just left of the gold readout. Clear of every button and text of the bar.</summary>
        private Vector2 TopCashPoint11()
        {
            var l=L11;
            if(topScoreFrame11==null||!topScoreFrame11.gameObject.activeInHierarchy)return new Vector2(l.top.center.x-110,l.top.y+7);
            var corners=new Vector3[4];topScoreFrame11.GetWorldCorners(corners);
            var right=ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null,corners[3]));
            return new Vector2(right.x+12,l.top.y+7);
        }
        private static void BigIntegerRatio11(string shown,string target,out float ratio)
        {
            var t=ExactScoreMath.Parse(target);var v=ExactScoreMath.Parse(shown);
            ratio=t.IsZero||t.Sign<0?1:(float)System.Numerics.BigInteger.Min(1000,System.Numerics.BigInteger.Max(0,v*1000/t))/1000f;
        }
        /// <summary>The stage score the top bar shows: during a scoring presentation the total rolls in from FinalScore on.</summary>
        private string DisplayedStageScore11()
        {
            if(IsPresenting07&&receipt07!=null&&lastPresentationAfter07?.stage?.stageId==ViewState.stage.stageId&&beat07!=null&&beat07.Phase>=DiceCraft.Presentation.PresentationPhase.FinalScore)
                return beat07.Phase>DiceCraft.Presentation.PresentationPhase.FinalScore?receipt07.StageScoreAfter:RolledStageScore11();
            if(QualifiedStampPlayingForCurrentStage07&&IsPresenting07&&lastPresentationAfter07?.stage?.stageId==ViewState.stage.stageId)return lastPresentationAfter07.stage.score;
            return ViewState.stage.score;
        }

        // ================================================================ play screen (PLAY_LAYOUT 1)
        private void Gameplay11()
        {
            var s=ViewState;
            DrawCards11();DrawStageCard11();DrawTray11();DrawResources11();DrawSubmit11();ScorePanel();DrawSettle11();DrawActions11();DrawCharmHint117();
        }

        // ---------------------------------------------------------------- cards (Cards11)
        private enum CardMode11{Full,Text,Mini}
        /// <summary>V1.1.9 (B1): the width of the trait's column when the cards stand in two rows.</summary>
        public const float TraitColumn119=156;
        private void DrawCards11()
        {
            // V1.1.7 N1-B: the trait has the first cell of the row; it is no card, so the counts and the slots leave it out.
            var s=ViewState;var l=L11;int count=s.controllers.Count,lead=HasTrait117?1:0,cells=count+lead;
            const float strip=56,gap=12;
            int empty=count>7?0:Math.Max(0,s.controllerSlots-ControllerRules.OrdinaryUsed(s.controllers,Config));
            float cardW=cells==0?0:Mathf.Min(216,(l.cards.width-empty*(strip+gap)-gap*(cells-1))/cells);
            // CP1 K3: seven slotless cards and seven empty slots can leave just 129 units per card. Below the
            // original full-size width, use the existing two-row layout for a diamond's name and tag. Keep every
            // empty slot visible after the last card; there are at most two cards in that row in this case.
            // The trait's name and tag need the same width.
            bool mini=cells>7 || (cells>=6 && cardW<180 && (lead>0 || s.controllers.Any(c=>c.star==2)));
            if(mini)
            {
                // V1.1.9 (B1): the trait stands in a narrow column of its own over both rows, so that the two rows of five are the
                // cards' alone and all ten are on the table. Only a debug workspace holds more than ten.
                float left=l.cards.x+(lead>0?TraitColumn119+gap:0),cw=(l.cards.xMax-left-4*gap)/5,ch=(l.cards.height-10)/2;int shown=count>10?9:count;
                if(lead>0)DrawTraitCard117(main,l.cards.x,l.cards.y,TraitColumn119,l.cards.height,CardSize13.Table);
                for(int i=0;i<shown;i++)DrawTableCard11(s.controllers[i],left+i%5*(cw+gap),l.cards.y+i/5*(ch+10),cw,ch,CardMode11.Mini);
                if(empty>0) DrawEmptySlots116(left+Math.Max(0,count-5)*(cw+gap),l.cards.y+ch+10,l.cards.xMax,ch,empty);
                if(count>10)
                {
                    var all=UiKit.Button(main,"AllControllerStates","全部 "+count+" 张卡牌 >",left+4*(cw+gap),l.cards.y+ch+10,cw,ch,ShowControllerOrder);
                    var label=all.GetComponentInChildren<TextMeshProUGUI>();label.fontSize=22;label.textWrappingMode=TextWrappingModes.NoWrap;
                }
                return;
            }
            float x=l.cards.x;
            if(lead>0){DrawTraitCard117(main,x,l.cards.y,cardW,l.cards.height,CardSize13.Table);x+=cardW+gap;}
            for(int i=0;i<count;i++){DrawTableCard11(s.controllers[i],x,l.cards.y,cardW,l.cards.height,CardMode11.Full);x+=cardW+gap;}
            DrawEmptySlots116(x,l.cards.y,l.cards.xMax,l.cards.height,empty);
        }
        private void DrawEmptySlots116(float x,float y,float right,float height,int empty)
        {
            const float strip=56,gap=12;
            for(int i=0;i<empty&&x+strip<=right+.5f;i++)
            {
                // V1.1.8 (E3): an empty place is a faint outline. The plus of V1.1 looked like a button and did nothing.
                Surface11(main,"ControllerEmpty"+i,x,y+8,strip,height-16,"ui_slot_inventory",new Color(1,1,1,.5f)).GetComponent<Image>().raycastTarget=false;
                x+=strip+gap;
            }
        }
        /// <summary>
        /// V1.1 (W13, CARD_TEMPLATE §2): a card of the play row is drawn by the card template: the full row's cards in the
        /// Table size, the text and mini cards (enlarged text, more than seven cards) in the Compact size. The state line
        /// became the value badge on the picture; the rarity word and ticks left the card face for its frame colour and
        /// gem (the rarity name stays in the hover and the details).
        /// </summary>
        private void DrawTableCard11(ControllerInstance item,float x,float y,float w,float h,CardMode11 mode)
        {
            string state=CardState07(item);
            var face=new CardFace13{contentId=item.definitionId,instance=item,enchantment=item.enchantmentId,ordinal=ViewState.controllers.IndexOf(item)+1,disabled=DisabledNow10(item.instanceId)};
            CardValue13(state,out face.value,out face.valueWarning);
            var b=DrawCard13(main,"Controller_"+item.instanceId,x,y,w,h,face,mode==CardMode11.Full?CardSize13.Table:CardSize13.Compact,()=>ShowController(item,false),!IsBusy);
            AttachControllerDrag(b,item);
            string info=Art07Rarity(item.definitionId)+(item.Enchantments().Length==0?"":" · "+EnchantsShort116(item))+(string.IsNullOrEmpty(face.value)?"":" · "+state.Replace("→ ","→")); // v1.1.6 (W7c): every enchantment
            // v1.1.2 (W7 U2): the hover says what a card disabled for this hand means.
            if(DisabledThisHand112(item.instanceId))info+="\n"+HandDisabledHover112;
            Art07AttachTooltip(b,item.instanceId,NameOf(item.definitionId),PlayerRules11(item.definitionId),info,()=>ShowController(item,false));
        }
        /// <summary>Height of one line of TMP text at this size and the current text scale (Noto Sans SC line height ~1.45 em).</summary>
        private static float Line11(float size)=>Mathf.Ceil(size*1.46f)+2;
        /// <summary>A body-text size that ends at no less than 19.5 design units after the text scale: 13 px at 1280x720 (AX-03).</summary>
        private static float Body11(float size)=>Mathf.Max(size,19.5f);

        // ---------------------------------------------------------------- stage card (StageCard11)
        private void DrawStageCard11()
        {
            var s=ViewState;var l=L11;string kind=StageKind11;
            float x=l.stage.x,y=l.stage.y,w=l.stage.width,h=l.stage.height;
            var card=Surface11(main,"StageCard11",x,y,w,h,"ui_stage_card",UiKit.Paper);
            float inner=StageInnerWidth11(w);
            bool boss=kind=="boss"&&!string.IsNullOrEmpty(s.stage.modifierId),lifted=boss&&s.stage.modifierNullified;
            Color tint=boss&&!lifted?UiKit.Boss:PressureActive11?UiKit.Pressure:UiKit.PanelLight;
            if(boss&&!lifted)DrawBossRings11(card,w,h);
            else if(PressureActive11)UiKit.Ring(card,"StageCardEdge11",5,5,w-18,h-20,UiKit.Pressure);
            float headerH=StageCardHeaderHeight11();
            // Everything stays inside the innermost frame line: in the default style the boss rings' inner edge is about 13
            // units in from the top and left, 21 from the right and 23 from the bottom (W11b: the reward line used to sit on
            // the bottom frame). V1.1 (W20Z2): the reward line reads that line from the drawn frame and rings (StageCardInside11).
            var header=Surface11(card,"StageCardHeader11",14,14,inner,headerH,"ui_chip_formula",tint);
            string title;
            if(boss)
            {
                // v1.1.2 (RULES_DELTA 2): the tier is a display mark named 开胃 / 考验 / 难关 / 终局 (was 一档 / 二档 / 三档).
                title=(lifted?"减益已解除 · ":"首领减益 · ")+BossTierWord112(Config.Modifier(s.stage.modifierId).tier);
            }
            // V1.1.8 (D1): the target stands in the top bar only; the card says what is special here and what the stage pays.
            else title=StageKindLabel10(s.stage.stageIndex,StageRisk11)+(kind!="pressure"?"":StageRisk11?" · 目标 ×1.5":" · 普通挑战");
            var section=StageCardHeading11(header,title,inner,headerH,LabelOn11(header));
            if(boss)
            {
                float top=14+headerH+6,boxH=h-26-top;
                var box=UiKit.Rect(card,"BossModifier10",14,top,inner,boxH);
                float emblemSize=72;
                BossEmblem15(box,"BossEmblem11",s.stage.modifierId,0,4,emblemSize,true,lifted);
                float colX=emblemSize+12,colW=inner-colX;
                var name=NoWrap11(UiKit.Text(box,"BossModifierName",NameOf(s.stage.modifierId),colX,0,colW,40,28,LabelOn11(card,lifted?PaperMuted071:UiKit.Ink)));
                name.fontStyle=FontStyles.Bold;UiKit.Role(name,TextRole.BossName);
                var body=UiKit.Text(box,"BossModifierText",ShortText11(s.stage.modifierId),colX,40,colW,40,20,LabelOn11(card,lifted?PaperMuted071:UiKit.Ink));
                body.lineSpacing=-14;body.enableAutoSizing=false;
                // v1.1.6 (W7a): the loot of this boss from the plan that holds the stage (a main-line cycle's or an endless
                // group's, as the session's PlanOf reads it); it was read from the main-line plan by stageIndex / 3, which an
                // endless stage overruns. Read from the state being drawn, as before.
                string loot=PlanOf116(s,s.stage.stageIndex)?.lootKind;
                // V1.1 (W20Z2): the reward line is a text line across the card like the title above it, so it starts at the
                // title's indent (12 units into the content) instead of under the emblem's edge, and it keeps 2 units inside
                // the innermost line the card draws, read from the drawn frame and the boss rings (StageCardInside11), on the
                // left, the right and below; until W20Z2 it began at the content's edge, on the inner ring of wider rings.
                var inside=StageCardInside11(card,boss&&!lifted,w,h,FrameInsets11,RingInsets13);
                var row=BossRewardRow11(section,inside,inner);
                float lootX=row.x,lootW=row.y;
                float lootRoom=Mathf.Min(boxH,inside.yMax-2-top);
                var lootText=UiKit.Text(box,"BossLoot11",string.IsNullOrEmpty(loot)?"终局首领 · 通关即胜利":"战利品："+ShortText11(loot),lootX,0,lootW,40,18,LabelOn11(card,lifted?PaperMuted071:Color.Lerp(UiKit.Ink,UiKit.Boss,.55f)));
                lootText.lineSpacing=-14;lootText.enableAutoSizing=false;
                // Measured layout: the reward line starts right under the name, effect and emblem (no gap held at the
                // bottom); when the three do not fit, the reward line, then the effect, then the name step down toward
                // the 19.5-unit body size (13 px at 720p, AX-03).
                float nameSize=28,bodySize=20,lootSize=Body11(18);
                float nameH=0,bodyH=0,lootH=0,lootTop=0;string bodyText=body.text,lootLine=lootText.text;
                for(int step=0;step<40;step++)
                {
                    name.fontSize=nameSize;body.fontSize=bodySize;lootText.fontSize=lootSize;
                    // Two-line effect and reward texts break at the punctuation nearest their middle (no one-word last line).
                    body.text=WrapParagraph21(body,bodyText,colW);lootText.text=WrapParagraph21(lootText,lootLine,lootW);
                    nameH=Mathf.Ceil(name.GetPreferredValues(name.text).y)+2;
                    bodyH=Mathf.Ceil(body.GetPreferredValues(body.text,colW,0).y)+2;
                    lootTop=Mathf.Max(4+emblemSize,nameH+bodyH)+6;
                    lootH=Mathf.Ceil(lootText.GetPreferredValues(lootText.text,lootW,0).y)+2;
                    if(lootTop+lootH<=lootRoom)break;
                    if(lootSize>19.5f)lootSize=Mathf.Max(19.5f,lootSize-1);
                    else if(bodySize>19.5f)bodySize=Mathf.Max(19.5f,bodySize-1);
                    else if(nameSize>19.5f)nameSize=Mathf.Max(19.5f,nameSize-1);
                    else break;
                }
                name.rectTransform.sizeDelta=new Vector2(colW,nameH);
                body.rectTransform.anchoredPosition=new Vector2(colX,-nameH);body.rectTransform.sizeDelta=new Vector2(colW,bodyH);
                lootText.rectTransform.anchoredPosition=new Vector2(lootX,-lootTop);lootText.rectTransform.sizeDelta=new Vector2(lootW,lootH);
                // With two multiline paragraphs the full TMP line boxes can be taller than the
                // card at the body-size floor. Pack their visible ink with a two-unit gap.
                if(lootTop+lootH>lootRoom&&GlyphBox11(name,out var nameInk)&&
                    GlyphBox11(body,out var bodyInk)&&GlyphBox11(lootText,out var lootInk))
                {
                    float bodyTop=nameInk.height+2-bodyInk.yMin;
                    float lootInkTop=Mathf.Max(4+emblemSize,bodyTop+bodyInk.yMax)+2;
                    name.rectTransform.anchoredPosition=new Vector2(colX,nameInk.yMin);
                    body.rectTransform.anchoredPosition=new Vector2(colX,-bodyTop);
                    lootText.rectTransform.anchoredPosition=new Vector2(lootX,lootInk.yMin-lootInkTop);
                }
                var open=HitArea073(card,"BossModifierOpen",0,0,w-8,h-10,()=>{if(!IsBusy)ShowCycle10();});
                // v1.1.2 (W7 U1): the card has no room for a fourth paragraph, so its hover carries the hint ("应对：…").
                Art07AttachTooltip(open,"boss-modifier",NameOf(s.stage.modifierId),WithBossHint112(InfoText119(s.stage.modifierId),lifted?null:s.stage.modifierId),lifted?"已解除":"本关生效",()=>{if(!IsBusy)ShowCycle10();},content:s.stage.modifierId);
                return;
            }
            // V1.1.8 (D1): the pay of the stage as a coin and its amount; the target has gone to the top bar.
            float lineSize=UiKit.ReadableSize114(Body11(20),17),payH=Line11(56),noteH=Line11(UiKit.ReadableSize114(19.5f));
            float spare=Mathf.Max(0,h-30-(14+headerH)-Line11(lineSize)-payH-noteH),ty=14+headerH+Mathf.Min(12,spare*.5f);
            var rewardLabel=NoWrap11(UiKit.Text(card,"StageRewardLabel11","过关奖励",14,ty,inner,Line11(lineSize),lineSize,LabelOn11(card,PaperMuted071),TextAlignmentOptions.Center));ty+=Line11(lineSize);
            int reward=s.stage.reward>0?s.stage.reward:StageReward116(s.stage.stageIndex,StageRisk11); // v1.1.6 (W7a): through StageTable
            string pay="+"+PlayerNumberFormat.Gold(reward);const float coin=50,coinGap=10;
            var goal=NoWrap11(UiKit.Text(card,"StageReward11",pay,14,ty,inner,payH,56,LabelOn11(card,PressureActive11?UiKit.Pressure:UiKit.Ink),TextAlignmentOptions.MidlineLeft));
            goal.fontStyle=FontStyles.Bold;UiKit.Role(goal,TextRole.BigNumber);
            float payW=Mathf.Ceil(goal.GetPreferredValues(pay).x)+4,payX=14+(inner-coin-coinGap-payW)*.5f;
            goal.rectTransform.anchoredPosition=new Vector2(payX+coin+coinGap,-ty);goal.rectTransform.sizeDelta=new Vector2(payW,payH);UiKit.FitNumberInk21(goal);
            var coinIcon=UiKit.Box(card,"StageRewardCoin11",payX,ty+(payH-coin)*.5f,coin,coin,Color.white).GetComponent<Image>();
            coinIcon.sprite=UiKit.Template("ui_icon_coin");coinIcon.preserveAspect=true;coinIcon.raycastTarget=false;ty+=payH;
            var noteLabel=NoWrap11(UiKit.Text(card,"StageNote11","每剩 1 次提交再 +"+Config.goldPerUnusedSubmission,14,ty,inner,noteH,UiKit.ReadableSize114(19.5f),LabelOn11(card,PaperMuted071),TextAlignmentOptions.Center));
            // At small windows the readable type grows. Move only the lines whose ink reaches the
            // drawn card/ring or the line below, retaining the normal spacing wherever it still fits.
            float inkBottom=StageCardInside11(card,PressureActive11,w,h,FrameInsets11,RingInsets13).yMax-2;
            foreach(var label in new[]{noteLabel,goal,rewardLabel})
            {
                if(!GlyphBox11(label,out var ink))continue;
                var pos=label.rectTransform.anchoredPosition;
                float overlap=-pos.y+ink.yMax-inkBottom;
                if(overlap<=0)break;
                pos.y+=overlap;
                label.rectTransform.anchoredPosition=pos;
                inkBottom=-pos.y+ink.yMin-2;
            }
            HitArea073(card,"StageCardOpen11",0,0,w-8,h-10,()=>{if(!IsBusy)ShowCycle10();});
        }
        private static float StageInnerWidth11(float width)=>width-36;

        private static float StageCardHeaderHeight11()=>Mathf.Max(40,Line11(Body11(22)));

        private static TextMeshProUGUI StageCardHeading11(RectTransform header,string title,float inner,float headerH,Color ink)
        {
            var section=NoWrap11(UiKit.Text(header,"StageCardTitle11",title,12,0,inner-24,headerH,Body11(22),ink,TextAlignmentOptions.MidlineLeft));
            UiKit.Role(section,TextRole.SectionTitle);
            return section;
        }

        private static void DrawBossRings11(RectTransform card,float w,float h)
        {
            UiKit.Ring(card,"StageCardEdge11",4,4,w-16,h-18,UiKit.Boss);
            UiKit.Ring(card,"StageCardEdgeInner11",9,9,w-26,h-28,new Color(UiKit.Boss.r,UiKit.Boss.g,UiKit.Boss.b,.55f));
        }

        private static Vector2 BossRewardRow11(TextMeshProUGUI section,Rect inside,float inner)
        {
            float titleInset=section.rectTransform.anchoredPosition.x+(GlyphBox11(section,out var ink)?Mathf.Max(0,ink.xMin):0);
            float x=Mathf.Max(titleInset+2,inside.xMin+2-14);
            return new Vector2(x,Mathf.Max(40,Mathf.Min(inner,inside.xMax-2-14)-x));
        }

        /// <summary>
        /// V1.1 (W20Z2): the inside of the innermost line the stage card draws, in the card's units (x right, y down from its
        /// top left): its own frame (FrameInsets11) and, when the boss frame is drawn, the bands of its two rings as drawn
        /// (RingInsets13, the measure of an open ring's band), so text keeps off a style's thicker frame or rings.
        /// </summary>
        private static Rect StageCardInside11(RectTransform card,bool rings,float w,float h,
            Func<Image,Vector4> frameInsets,Func<Image,Vector4> ringInsets)
        {
            var frame=frameInsets(card.GetComponent<Image>());
            float left=frame.x,top=frame.w,right=w-frame.z,bottom=h-frame.y;
            if(rings)foreach(string name in new[]{"StageCardEdge11","StageCardEdgeInner11"})
            {
                var ring=card.Find(name)?.GetComponent<Image>();if(ring==null||!ring.gameObject.activeSelf)continue;
                var r=ring.rectTransform;var band=ringInsets(ring);
                float x=r.anchoredPosition.x,y=-r.anchoredPosition.y;
                left=Mathf.Max(left,x+band.x);top=Mathf.Max(top,y+band.w);
                right=Mathf.Min(right,x+r.sizeDelta.x-band.z);bottom=Mathf.Min(bottom,y+r.sizeDelta.y-band.y);
            }
            return Rect.MinMaxRect(left,top,right,bottom);
        }

        // ---------------------------------------------------------------- dice tray (Tray11)
        private void DrawTray11()
        {
            var s=ViewState;var h=s.hand;var l=L11;
            var tray=Surface11(main,"Tray11",l.tray.x,l.tray.y,l.tray.width,l.tray.height,"ui_dice_tray",Color.Lerp(UiKit.Panel,UiKit.PanelLight,.55f));
            // Accent line just inside the rim: the stage kind speaks here (PLAY_LAYOUT 4).
            if(BossActive11)
            {
                UiKit.Ring(main,"TrayAccent11",l.tray.x+6,l.tray.y+6,l.tray.width-12,l.tray.height-12,UiKit.Boss);
                UiKit.Ring(main,"TrayAccentInner11",l.tray.x+10,l.tray.y+10,l.tray.width-20,l.tray.height-20,new Color(UiKit.Boss.r,UiKit.Boss.g,UiKit.Boss.b,.6f));
            }
            else if(PressureActive11)UiKit.Ring(main,"TrayAccent11",l.tray.x+7,l.tray.y+7,l.tray.width-14,l.tray.height-14,UiKit.Pressure).GetComponent<Image>().pixelsPerUnitMultiplier=1.6f;
            else UiKit.Ring(main,"TrayAccent11",l.tray.x+7,l.tray.y+7,l.tray.width-14,l.tray.height-14,new Color(UiKit.Ghost.r,UiKit.Ghost.g,UiKit.Ghost.b,.75f)).GetComponent<Image>().pixelsPerUnitMultiplier=1.6f;
            // Title tab on the rim: a caption strip (W20X, THEME_SPEC §2 caption; Panel when the theme sets none).
            var tab=Surface11(main,"PoolTab11",l.tray.x+24,l.tray.y-14,100,34,"ui_chip_formula",UiKit.Caption(UiKit.Panel));
            float titleSize=ThemeId11=="glass"?UiKit.ReadableSize114(20):Body11(20);
            TabLabel11(tab,"PoolTitle","骰池",titleSize,LabelOn11(tab,UiKit.Muted));
            var dice=s.dice.Where(d=>!h.orderedLockedIds.Contains(d.dieId)).OrderBy(d=>d.createdSerial).ToList();poolPage=Math.Min(poolPage,Math.Max(0,(dice.Count-1)/10));
            // Before the first throw of a hand the dice rest unlit (B4): a shade over the tray floor, no words.
            if(!h.hasRolled&&dice.Count>0){var veil=UiKit.Box(main,"PreRollVeil11",l.dice.x-4,l.dice.y-6,l.dice.width+8,l.dice.height+8,new Color(UiKit.Shadow.r,UiKit.Shadow.g,UiKit.Shadow.b,.32f));
            // V1.1.9: the whole floor inside the drawn frame, whose soft inner shadow is floor too; with the last hand's score on
            // the floor's lower row the veil ends above it.
            var rim=tray.GetComponent<Image>();var edge=Vector4.Min(FrameInsets11(rim),RingInsets13(rim));bool scored=s.lastSubmission?.breakdown!=null&&s.lastSubmission.snapshot?.stageId==s.stage.stageId;
            float under=scored?l.chips.y-8:l.tray.yMax-edge.y;veil.anchoredPosition=new Vector2(l.tray.x+edge.x,-(l.tray.y+edge.w));veil.sizeDelta=new Vector2(l.tray.width-edge.x-edge.z,under-l.tray.y-edge.w);
            veil.GetComponent<Image>().raycastTarget=false;}
            if(h.hasRolled&&ViewSources.Any(x=>x.abilityId=="C70"||x.abilityId=="C71"||x.abilityId=="C72"||x.abilityId=="C73"||x.abilityId=="C74"))
            {
                var rest=h.currentResults.Where(r=>r.hasRolled&&!r.isLocked).ToArray();
                // v1.1.2 (RULES_DELTA 4.8): under PipFlip the pool cards read the flipped pips, so the summary does too.
                bool flip=PipFlip112;int Pip(DieHandState r)=>flip?FlippedPip112(r):r.currentPip;
                string summaryText="留在骰池："+rest.Length+" 颗 · 点数和 "+rest.Sum(Pip)+" · 红 "+rest.Count(r=>r.currentColor=="red")+" 颗 · 6 点 "+rest.Count(r=>Pip(r)==6)+" 颗";
                // The pool summary is a tab on the rim like the title tab (W20Xb: caption, Panel when the theme sets none).
                float sw=500;var chip=Surface11(main,"PoolSummaryTab11",l.tray.xMax-24-sw,l.tray.y-14,sw,34,"ui_chip_formula",UiKit.Caption(UiKit.Panel));
                var label=TabLabel11(chip,"PoolSummary09",summaryText,Body11(19),LabelOn11(chip,UiKit.Teal),6);
                float extra=Mathf.Max(0,Mathf.Ceil(label.GetPreferredValues(summaryText).x)+2-label.rectTransform.rect.width);
                if(extra>0)
                {
                    chip.anchoredPosition+=Vector2.left*extra;
                    chip.sizeDelta+=Vector2.right*extra;
                    label.rectTransform.sizeDelta+=Vector2.right*extra;
                }
            }
            // One row of up to ten dice (a page). Five or fewer stand at about 1.5x the v1.0 size; more share the row's width
            // and still come out larger than the former second row (PLAY_LAYOUT 8: one row instead of two).
            int shown=Math.Min(10,dice.Count-poolPage*10);
            bool paged=dice.Count>10;float left=l.dice.x+(paged?72:0),width=l.dice.width-(paged?72:0);
            float cellW=Mathf.Min(272,width/Mathf.Max(1,shown)),scale=Mathf.Min(1.75f,(cellW-30)/101f);
            float start=left+(width-shown*cellW)*.5f,cy=l.dice.y+l.dice.height*.5f-10;
            var seated=Seated118();
            for(int j=0;j<shown;j++)
            {
                var d=dice[j+poolPage*10];
                var at=new Vector2(start+j*cellW+cellW*.5f,cy);
                // V1.1.8 (A2): a selected die stands in the tray; its place here stays, so nothing moves up and the digit keys keep their dice.
                if(Array.IndexOf(seated,d.dieId)>=0){DrawPoolGap118(d.dieId,at,scale);visibleDice.Add(d.dieId);continue;}
                DrawPoolDie11(d,h.currentResults.FirstOrDefault(r=>r.dieId==d.dieId),at,j,scale,cellW);
            }
            if(paged)
            {
                float pageSize=Mathf.Max(60,40/Mathf.Max(.1f,canvas.scaleFactor));
                UiKit.Button(main,"PoolPage",">",l.dice.x,l.dice.y+8,pageSize,pageSize,()=>{poolPage=(poolPage+1)%((dice.Count+9)/10);Refresh();});
                // W20Xb: the page tab looks like the tray's other two tabs (caption, Panel when the theme sets none).
                var tag=Surface11(main,"PoolPageTab11",l.dice.x,l.dice.y+12+pageSize,pageSize,36,"ui_chip_formula",UiKit.Caption(UiKit.Panel));
                TabLabel11(tag,"PoolPageIndex",(poolPage+1)+" / "+((dice.Count+9)/10),16,LabelOn11(tag,UiKit.Muted));
            }
        }
        /// <summary>The frame around a die of the pool as large as it is drawn: 已选, and the targets of 遥控骰子 (V1.1.7 A2B).</summary>
        private static Rect PoolDieFrame117(Vector2 center,float scale)=>new Rect(center.x-scale*53-10,center.y-scale*65-14,scale*106+20,scale*130+22);
        private float poolDieScale117=1;
        private void DrawPoolDie11(DieInstance die,DieHandState result,Vector2 center,int index,float scale,float cellW)
        {
            poolDieScale117=scale;
            bool selected=Session.PendingIds.Contains(die.dieId);
            // Orthographic camera 60 degrees down: the body projects about 101 x 127 design units per unit of scale at the
            // 18-degree turn, up to 139 x 136 for a resting die turned by up to 32 degrees (B4), plus the 6-unit pending lift.
            float w=Mathf.Min(cellW-6,scale*139+8),height=scale*136+14;
            table.Display(die,result,center,scale,selected);dieCenters[die.dieId]=center;dieScales118[die.dieId]=scale;
            var hit=UiKit.Box(main,"Die_"+die.dieId,center.x-w/2,center.y-height/2,w,height,Color.clear,true);
            var pointer=UiKit.Component<DiePointer>(hit.gameObject);string id=die.dieId;
            BindDieDrag118(pointer,die,result);
            UiKit.Component<Art07DieHover>(hit.gameObject).Bind(table,id,!selected&&!modal&&!IsBusy&&ViewState.phase=="Selecting");
            pointer.clicked=e=>{if(modal||IsBusy||draggedDie07!=null)return;if(e.button==UnityEngine.EventSystems.PointerEventData.InputButton.Right){ShowDie(id);return;}ToggleDie118(id);};
            visibleDice.Add(id);
            // Projected half-extents of a thrown die's body.
            float halfW=scale*53,halfH=scale*65;
            if(selected)
            {
                var around=PoolDieFrame117(center,scale);var ring=UiKit.Ring(main,"PendingRing"+id,around.x,around.y,around.width,around.height,UiKit.Gold);
                UiKit.Component<Art072Pulse>(ring.gameObject).Configure(UiKit.Gold);
                int order=Array.IndexOf(Session.PendingIds,id);
                if(order>=Math.Max(0,ViewState.stage.capacity-ViewState.hand.orderedLockedIds.Count))
                {
                    var corner=UiKit.Rect(main,"ExcessPending"+id,center.x-halfW-16,center.y-halfH-14,26,26);
                    for(int i=0;i<4;i++){var stripe=UiKit.Box(corner,"Stripe"+i,2+i*6,6,2,18,UiKit.Gold);stripe.localRotation=Quaternion.Euler(0,0,-40);}
                }
            }
            // W11b: the selection tag is 32 units (was 30) so the label fits inside its drawn frame, centred on it.
            // v1.1.2 (W7 U9): under PipFlip a thrown die also carries "按 x 计" beside or under it (PoolDieTags112).
            string flip=LockVisualPlaying07?null:FlipTag112(result);
            if(selected||flip!=null)PoolDieTags112(id,center,halfH,cellW,selected,Array.IndexOf(Session.PendingIds,id),flip);
            // While locked dice fly to the tray the pool re-flows under the badges' final places: they return when it settles.
            if(!LockVisualPlaying07)DieBadges11(die,result,center,halfW,halfH,true,false);
        }
        /// <summary>Shape badges around a die: colour (when thrown and colour assist is on), glass, stage-temporary (PLAY_LAYOUT 4).</summary>
        private void DieBadges11(DieInstance die,DieHandState result,Vector2 center,float halfW,float halfH,bool corner,bool locked,Rect? column=null)
        {
            string id=die.dieId;float size=locked?22:24;
            var shapes=new List<Play11Badge.Shape>();var fills=new List<Color>();
            if(result?.hasRolled==true&&colorAssist07){bool red=result.currentColor=="red";shapes.Add(red?Play11Badge.Shape.Circle:Play11Badge.Shape.Diamond);fills.Add(red?UiKit.Red:UiKit.Blue);}
            if(die.isGlass){shapes.Add(Play11Badge.Shape.Glass);fills.Add(Color.Lerp(UiKit.Blue,UiKit.Paper,.55f));}
            if(die.lifetime=="stage_temporary"){shapes.Add(Play11Badge.Shape.Clock);fills.Add(UiKit.Paper);}
            string[] names={"ColorBadge11_","GlassBadge11_","TempBadge11_"};
            var used=new HashSet<string>();
            for(int i=0;i<shapes.Count;i++)
            {
                string name=(shapes[i]==Play11Badge.Shape.Circle||shapes[i]==Play11Badge.Shape.Diamond?names[0]:shapes[i]==Play11Badge.Shape.Glass?names[1]:names[2])+id;used.Add(name);
                Vector2 p;
                // On a pool die each badge takes a corner of the die's box that its body leaves empty: top right ("骰子右上的
                //小形状角标"), then top left, then bottom right; never over the faces. In a slot they stack in the right column.
                if(column.HasValue)p=new Vector2(column.Value.x+(column.Value.width-size)*.5f,column.Value.y+i*(size+2));
                else
                {
                    float sx=i==1?-1:1,sy=i==2?1:-1;
                    p=new Vector2(center.x+sx*halfW*.72f-size*.5f,center.y+sy*halfH*.9f-size*.5f);
                }
                var r=UiKit.Rect(main,name,p.x,p.y,size,size);
                UiKit.Component<Play11Badge>(r.gameObject).Configure(shapes[i],fills[i],UiKit.Ink,UiKit.Paper);
            }
            foreach(string n in names)if(!used.Contains(n+id)){var stale=main.Find(n+id);if(stale!=null)stale.gameObject.SetActive(false);}
        }

        // ---------------------------------------------------------------- hand resources (Resources11)
        private void DrawResources11()
        {
            var s=ViewState;var l=L11;
            var panel=Surface11(main,"Resources11",l.resources.x,l.resources.y,l.resources.width,l.resources.height,"ui_panel_hud",Color.white);
            var budget=IsPresenting07&&beat07?.Phase==DiceCraft.Presentation.PresentationPhase.TargetState&&lastPresentationAfter07?.hand!=null&&lastPresentationAfter07.hand.handId!=lastPresentationBefore07?.hand?.handId?lastPresentationAfter07:s;
            float x=l.resources.x+14,w=l.resources.width-28;
            for(int i=0;i<2;i++)
            {
                bool roll=i==0;float y=l.resources.y+14+i*96;int amount=roll?budget.hand.rollsRemaining:budget.stage.remainingSubmissions;
                var well=UiKit.Inset(main,roll?"RollBudgetWell11":"SubmitBudgetWell11",x,y,w,86);
                var icon=UiKit.Rect(main,roll?"RollBudgetIcon":"SubmitBudgetIcon",x+14,y+25,36,36);
                if(roll){var cup=UiKit.Box(icon,amount==0?"EmptyCup":"Cup",0,0,36,36,amount==0?new Color(1,1,1,.38f):Color.white).GetComponent<Image>();cup.sprite=UiKit.Template("ui_icon_roll");cup.raycastTarget=false;cup.preserveAspect=true;var other=icon.Find(amount==0?"Cup":"EmptyCup");if(other!=null)other.gameObject.SetActive(false);}
                else if(UiKit.Template("ui_icon_submit") is Sprite submitSprite)
                {
                    var mark=UiKit.Box(icon,"SubmitMark",0,0,36,36,LabelOn11(well)).GetComponent<Image>();
                    mark.sprite=submitSprite;mark.preserveAspect=true;
                }
                else
                {
                    Color paper=LabelOn11(well),line=BestLabel11(paper,out _),cutout=RenderedFill11(well.GetComponent<Image>());
                    UiKit.Box(icon,"Ticket",2,6,32,24,paper);UiKit.Box(icon,"TicketLine1",8,12,20,2,line);UiKit.Box(icon,"TicketLine2",8,19,14,2,line);
                    UiKit.Box(icon,"LeftNotch",0,15,4,6,cutout);UiKit.Box(icon,"RightNotch",32,15,4,6,cutout);
                }
                NoWrap11(UiKit.Text(main,roll?"RollBudgetLabel":"SubmitBudgetLabel",roll?"还能掷":"还能提交",x+60,y,170,86,24,LabelOn11(well,UiKit.Muted),TextAlignmentOptions.MidlineLeft));
                var value=NoWrap11(UiKit.Text(main,roll?"RollBudgetValue":"SubmitBudgetValue",amount.ToString(),x+w-130,y,116,86,52,LabelOn11(well,amount==0?UiKit.Muted:roll?UiKit.Teal:UiKit.Gold),TextAlignmentOptions.MidlineRight));
                value.fontStyle=FontStyles.Bold;
                UiKit.Component<Art072ValuePop>(value.gameObject).Configure(budget.runId+"|"+budget.stage.stageId+"|"+(roll?budget.hand.handId:"submit"),amount.ToString());
            }
            DrawItems11(l);
        }
        private void DrawItems11(Layout11 l)
        {
            var s=ViewState;float x=l.resources.x+14,w=l.resources.width-28,y=l.resources.y+210;
            int slots=Math.Min(5,s.consumableSlots);
            bool noItems=ControllerRules.ModifierHas(Config,Session.CurrentModifierId,"NoItems")&&InStageView10;
            // One line tall at the current size (the body size at 125/150 %), above the item row at y + 34.
            float titleSize=Body11(20);
            NoWrap11(UiKit.Text(main,"ItemsTitle","道具 "+s.inventory.Count+" / "+s.consumableSlots+(noItems?ItemsForbiddenTitle117():""),x,y,w,Line11(titleSize),titleSize,LabelOn11(main.Find("Resources11") as RectTransform,noItems?Color.Lerp(UiKit.Muted,UiKit.Boss,.6f):UiKit.Muted)));
            float size=64,gap=Mathf.Min(12,(w-5*size)/4);
            for(int i=0;i<slots;i++)
            {
                float px=x+i*(size+gap),py=y+34;
                if(i>=s.inventory.Count){PixelFrame114.Attach(UiKit.Ring(main,"ItemEmpty"+i,px,py,size,size,UiKit.PanelLight).GetComponent<Image>());continue;} // S2 (F9): no smear in the middle of its sides
                var item=s.inventory[i];string refused=ItemRefusal117(item,out bool selection); // S2 (F7): lit when it can be used now, dimmed when the rules refuse it, both by the session's answer; N1-E 2: a selection only puts the lit edge out
                if(refused==null)ItemReady117(item,px,py,size);
                var b=UiKit.Button(main,"Item_"+item.instanceId,"",px,py,size,size,()=>ShowOwned(item,false),!IsBusy);
                ItemCell117(b);
                Icon(b.transform,item.contentId,6,5,size-12);
                if(refused!=null&&refused!=ItemWait117&&!selection)DimItem117(b);
                ItemUses111(b.transform,item,size,Mathf.Min(10,gap-1),6); // v1.1.1 (W7b): the key ring shows its 1 to 3 uses; W9b: off the icon, over the slot's corner (12 units to 查看骰子)
                Art07AttachTooltip(b,item.instanceId,NameOf(item.contentId),PlayerRules11(item.contentId,hover:true),refused??"现在能用",()=>ShowOwned(item,false),content:item.contentId);
                if(refused!=null&&!selection)
                {
                    var mark=UiKit.Frame(b.transform,"UnavailableLock",size-26,0,26,28,UiKit.Background,UiKit.PanelLight);
                    var symbol=UiKit.Box(mark,"Lock",3,3,20,22,Color.white).GetComponent<Image>();symbol.sprite=UiKit.Template("ui_icon_lock");symbol.raycastTarget=false;
                }
                if(refused==GameSession.ItemsForbidden)
                {
                    var slash=UiKit.Box(b.transform,"NoItemsSlash11",-4,size*.5f-2,size*1.3f,4,UiKit.Boss);slash.pivot=new Vector2(.5f,.5f);slash.anchoredPosition=new Vector2(size*.5f,-size*.5f);slash.localRotation=Quaternion.Euler(0,0,45);
                }
            }
            // V1.1.9 (B2): with ten cards beside the trait no cell says "全部 N 张" any more; the page of the whole build has its own button.
            float half=(w-8)*.5f;DrawViewDice11(x,y+34+size+12,half,60);DrawViewBuild119(x+half+8,y+34+size+12,half,60);
        }
        private void DrawViewDice11(float x,float y,float w,float h)
        {
            bool any=ViewState.dice.Count>0;
            var button=SolidButton11(main,"ViewDice","查看骰子",x,y,w,h,()=>{var first=ViewState.dice.OrderBy(d=>d.createdSerial).FirstOrDefault();if(first!=null)ShowDie(first.dieId);},any&&!IsBusy,22);
            IconLabel119(button,w);var icon=UiKit.Box(button.transform,"ViewDiceIcon",12,(h-40)*.5f,40,40,Color.white).GetComponent<Image>();if(!any||IsBusy){var faded=icon.color;faded.a=.5f;icon.color=faded;}
            icon.sprite=UiKit.Template("ui_icon_dice_view");icon.raycastTarget=false;icon.preserveAspect=true;icon.gameObject.SetActive(icon.sprite!=null);
            Art07AttachTooltip(button,"view-dice","查看骰子","查看你每颗骰子的每一面。","",null,content:"dice");
        }

        // ---------------------------------------------------------------- submission tray (Submit11)
        private void DrawSubmit11()
        {
            var s=ViewState;var h=s.hand;var l=L11;var seated=Seated118();
            var info=Surface11(main,"SubmitInfo11",l.info.x,l.info.y,l.info.width,l.info.height,"ui_panel_hud",Color.white);
            // V1.1.8: from the second hand on 上一手明细 stands under the words, which then move a little closer: two lines fit between the lock's rule and it.
            bool last=s.lastSubmission!=null;float ix=l.info.x+16,iw=l.info.width-32,y=l.info.y+(last?7:10);
            var title=NoWrap11(UiKit.Text(main,"SlotsTitle",$"提交栏 {h.orderedLockedIds.Count+seated.Length} / {s.stage.capacity}",ix,y,iw,36,24,LabelOn11(info,UiKit.TextColor),TextAlignmentOptions.MidlineLeft));
            y+=last?35:38;
            if(h.orderedLockedIds.Count>0)
            {
                // v1.1.1 (W7b, RULES_DELTA 8): with 回心转意 or a key ring a locked die can be taken back.
                var rule=UiKit.Text(main,"LockRule",LockRuleText111(),ix,y,iw,30,Body11(18),LabelOn11(info,UiKit.Gold));
                rule.ForceMeshUpdate();float rh=Mathf.Ceil(rule.GetPreferredValues(rule.text,iw,0).y)+2;rule.rectTransform.sizeDelta=new Vector2(iw,rh);y+=rh+(last?2:4);
            }
            submitHandTop11=y;
            // Expected hand block ("Hand") is drawn with the score row (ScorePanel), it changes with every beat.
            if(last)SolidButton11(main,"PreviousSubmission","上一手明细",ix,l.info.yMax-68,iw,60,()=>ShowBreakdown(ViewState.lastSubmission.snapshot,ViewState.lastSubmission.breakdown),!IsBusy,21);
            // The rail: an open tray frame; the dice show through its centre.
            var rail=Surface11(main,"LockedTray071",l.rail.x,l.rail.y,l.rail.width,l.rail.height,"ui_dice_tray",Color.Lerp(UiKit.Panel,UiKit.PanelLight,.55f));
            slotPage=Math.Min(slotPage,Math.Max(0,(s.stage.capacity-1)/8));int slots=Math.Min(8,s.stage.capacity-slotPage*8);
            // More than eight slots page; the page button then owns the rail's left end and the slots start after it.
            float pagerRoom=s.stage.capacity>8?72:0;
            // Slots run from just inside the rail's top rim to just above its bottom rim (W11b: 170, was 166).
            float inner=l.rail.width-48-pagerRoom,gap=slots>6?8:12,slotW=Mathf.Min(152,(inner-gap*(slots-1))/Math.Max(1,slots)),slotH=170;
            float sx=l.rail.x+24+pagerRoom+(inner-(slots*slotW+(slots-1)*gap))*.5f,sy=l.rail.y+16;
            var sealed10=SealedPreview10();
            float indexSize=UiKit.ReadableSize114(16, 19),indexH=Mathf.Max(34,Line11(indexSize)); // the number's box holds its line in a small window too
            for(int j=0;j<slots;j++)
            {
                int i=j+slotPage*8;float x=sx+j*(slotW+gap);bool locked=i<h.orderedLockedIds.Count;
                var place=new Rect(x,sy,slotW,slotH);traySlots118[i]=place;
                UiKit.Ring(main,"Slot"+i,x,sy,slotW,slotH,locked?Color.Lerp(UiKit.Gold,UiKit.Paper,.15f):new Color(UiKit.Ghost.r,UiKit.Ghost.g,UiKit.Ghost.b,.75f));
                var index=NoWrap11(UiKit.Text(main,"SlotIndex"+i,(i+1).ToString(),x+slotW-34,sy+20-indexH*.5f,30,indexH,indexSize,UiKit.OnFelt(UiKit.Muted),TextAlignmentOptions.Center));
                if(locked)
                {
                    var id=h.orderedLockedIds[i];var die=s.dice.First(d=>d.dieId==id);var result=h.currentResults.First(r=>r.dieId==id);
                    // A locked die (18-degree turn) projects about 101 x 127 units per unit of scale. It stands at the slot's
                    // left edge below the "+N" band (38 units) and stops at least six units above the slot's front lip, with a 4-unit gap to
                    // the right column (32: slot number, padlock, badges, grip): about 70 % of the slot's width with five
                    // slots and with eight (W11b). While a post-score change is shown the die steps back to 0.82
                    // (PostScoreCenter11) so the change text keeps its room.
                    float scale=SlotDieScale118(place);
                    Vector2 center=SlotDieCenter118(place,scale);
                    // A redraw during the post-score beats keeps a die that is showing its permanent change stepped back.
                    var post=PostScoreCenter11(new Rect(x,sy,slotW,slotH));
                    if(IsPresenting07&&beat07!=null&&beat07.Phase>=DiceCraft.Presentation.PresentationPhase.PostScore&&dieCenters.TryGetValue(id,out var shownAt)&&(shownAt-post).sqrMagnitude<.01f)
                    {scale=.82f;center=post;}
                    lockedSlotRects07[id]=place;
                    SlotLip118(i,place);
                    DrawSlotDie11(die,result,center,i,scale,place);
                    if(i<sealed10.Length&&sealed10[i])SealedMark11(x,sy,slotW,slotH,i);
                }
                else if(i-h.orderedLockedIds.Count<seated.Length)
                {
                    var id=seated[i-h.orderedLockedIds.Count];
                    SlotLip118(i,place);
                    DrawSeatedDie118(s.dice.First(d=>d.dieId==id),h.currentResults.First(r=>r.dieId==id),i,place);
                    if(i<sealed10.Length&&sealed10[i])SealedMark11(x,sy,slotW,slotH,i);
                }
                else
                {
                    // Three inset pips are a free-slot motif. Give them their own artwork and leave the slot number legible.
                    var empty = UiKit.Rect(main,"EmptySlot"+i,x+slotW*.5f-23,sy+82,46,10);
                    for (int pip = 0; pip < 3; pip++)
                    {
                        var mark = UiKit.Box(empty,"Pip"+pip,pip*18,0,10,10,UiKit.OnFelt(UiKit.PanelLight)).GetComponent<Image>();
                        mark.sprite = UiKit.Template("ui_pip_dot");
                    }
                }
            }
            if(s.stage.capacity>8)
            {
                float pageSize=Mathf.Max(60,40/Mathf.Max(.1f,canvas.scaleFactor));
                UiKit.Button(main,"SlotPage",">",l.rail.x+8,l.rail.y+12,pageSize,pageSize,()=>{slotPage=(slotPage+1)%((s.stage.capacity+7)/8);Refresh();});
                var tag=Surface11(main,"SlotPageTab11",l.rail.x+8,l.rail.y+16+pageSize,pageSize,34,"ui_chip_formula",UiKit.Panel);
                TabLabel11(tag,"SlotPageIndex",(slotPage+1)+" / "+((s.stage.capacity+7)/8),15,LabelOn11(tag,UiKit.Muted));
            }
        }
        private void SlotLip118(int index,Rect slot)
        {
            var lip=UiKit.Box(main,"SlotTray073_"+index,slot.x+4,slot.yMax-6,slot.width-8,20,Color.white).GetComponent<Image>();
            lip.sprite=UiKit.Template("ui_tray_front");lip.type=lip.sprite!=null?Image.Type.Sliced:Image.Type.Simple;lip.raycastTarget=false;lip.gameObject.SetActive(lip.sprite!=null);
        }
        private float submitHandTop11=788;
        // Reserve the filtered left edge of the default slot ring, including its last covered pixel at 720p.
        // The themed slot rings paint up to ten units inside their left edge after filtering.
        private float LockedDieLeftInset11 => ThemeId11 == GameTheme.DefaultId ? 6f : 12f;
        /// <summary>Where a locked die stands while its post-score permanent change is written beside it: scale 0.82 at the
        /// slot's left edge (the v0.7 size), leaving the change text the slot's right part.</summary>
        private Vector2 PostScoreCenter11(Rect slot)=>new Vector2(slot.x+LockedDieLeftInset11+50.5f*.82f,slot.y+102);
        /// <summary>Hit-local top-left of each locked die's grip (the foot of the slot's right column), set when the slot is drawn.</summary>
        private readonly Dictionary<string,Vector2> GripAt11=new Dictionary<string,Vector2>(StringComparer.Ordinal);
        private void DrawSlotDie11(DieInstance die,DieHandState result,Vector2 center,int index,float scale,Rect slot)
        {
            string id=die.dieId;
            // v1.1.1 (W7b, RULES_DELTA 7.3): a glass die that has shattered in the presentation on screen stays off the table.
            if(!DieShattered111(id))table.Display(die,result,center,scale,false);
            dieCenters[id]=center;dieScales118[id]=scale;
            // The die's hit is the slot below the "+N" band: the die and the right column with its grip (W11b).
            float hitX=slot.x+2,w=slot.width-6,hitY=slot.y+36,height=slot.height-38;
            var hit=UiKit.Box(main,"Die_"+id,hitX,hitY,w,height,Color.clear,true);
            var pointer=UiKit.Component<DiePointer>(hit.gameObject);
            BindDieDrag118(pointer,die,result); // V1.1.8 (A3)
            UiKit.Component<Art07DieHover>(hit.gameObject).Bind(table,id,false);
            // v1.1.1 (W7b): with an unlock source in hand the click selects the die for 撤回 (the action row then shows the
            // button or the reason); otherwise it opens the die's details as before.
            pointer.clicked=e=>{if(modal||IsBusy||draggedDie07!=null)return;if(UnlockClick111(id))return;ShowDie(id);};
            // Right column of the slot: number (in the band), padlock, the shape badges, and at its foot the narrow grip
            // (10 x 24, just above the slot's front lip), inside the same hit. The permanent-change label uses the column.
            Rect column=new Rect(slot.x+slot.width-32,slot.y+40,28,slot.height-48);
            GripAt11[id]=new Vector2(column.x+9-hitX,slot.y+slot.height-30-hitY);
            DrawLockedGrip07(hit,id);
            DrawLockMark07(column.x+3,slot.y+36,index,id);
            DrawUnlockMark111(id,slot);
            SlotFlipTag112(id,result,slot); // v1.1.2 (W7 U9): "按 x 计" in the slot's top band under PipFlip
            DieBadges11(die,result,center,0,0,false,true,new Rect(column.x,slot.y+66,column.width,slot.height-100));
            // The permanent-change label (PostScore beat) writes into this label, beside the die stepped back to 0.82; it is
            // empty otherwise.
            float labelX=PostScoreCenter11(slot).x+44;
            var label=UiKit.Text(main,"DieState"+id,"",labelX,slot.y+40,slot.xMax-4-labelX,slot.height-48,14,result?.currentColor=="red"?UiKit.Red:UiKit.Blue);
            label.textWrappingMode=TextWrappingModes.NoWrap;
        }
        private void SealedMark11(float x,float y,float w,float h,int index)
        {
            UiKit.Outline(main,"SealedSlot10_"+index,x+3,y+3,w-6,h-6,UiKit.Danger,2);
            // While the hand scores, the die's ticket in the same band says "封印"; one word, not two on top of each other.
            if(IsPresenting07)return;
            var tag=NoWrap11(UiKit.Text(main,"SealedTag10_"+index,"封印",x+8,y+6,56,Line11(Body11(16)),Body11(16),UiKit.Danger));tag.fontStyle=FontStyles.Bold;
        }

        // ---------------------------------------------------------------- settle panel (above EndStage)
        /// <summary>The stage the settle panel describes: the committed one from the post-score beats on, or from the moment
        /// the shown total reaches the target (rolling in at FinalScore, or under the qualified stamp); the shown one
        /// otherwise. So the panel never reads "离目标还差 0" (W11b).</summary>
        private RunState SettleState11()
        {
            var after=lastPresentationAfter07;
            if(!IsPresenting07||beat07==null||after?.stage==null||after.stage.stageId!=ViewState.stage.stageId)return ViewState;
            if(beat07.Phase>=DiceCraft.Presentation.PresentationPhase.PostScore)return after;
            if(after.stage.qualified&&ExactScoreMath.Parse(DisplayedStageScore11())>=ExactScoreMath.Parse(ViewState.stage.target))return after;
            return ViewState;
        }
        private void DrawSettle11()
        {
            // While a hand scores the panel follows the receipt: the gap counts down as the total rolls in (TickScore11) and
            // it shows the committed stage as soon as the rolling total reaches the target (never "离目标还差 0").
            var s=SettleState11();
            var l=L11;
            var panel=Surface11(main,"Settle11",l.settle.x,l.settle.y,l.settle.width,l.settle.height,"ui_panel_hud",Color.white);
            float x=l.settle.x+16,w=l.settle.width-32,y=l.settle.y+12;
            // Redrawn between beats without a full rebuild: the other variant's labels must go.
            foreach(string other in s.stage.qualified?new[]{"GoalGapLabel11","GoalGap11","GoalReward11"}:new[]{"Qualified","QualifiedReward0","QualifiedReward1","QualifiedReward2","QualifiedContinueIncome"})
            {var stale=main.Find(other);if(stale!=null)stale.gameObject.SetActive(false);}
            if(s.stage.qualified)
            {
                var r=Session.PreviewStageSettlement();
                // Every line as tall as its line at the current text size: four or five lines fit 150 % (AX-03).
                float head=24,line=Body11(19);
                NoWrap11(UiKit.Text(main,"Qualified",r==null?"已达标":"现在结束 +"+PlayerNumberFormat.Gold(r.goldAfter-r.goldBefore)+" 金币",x,y,w,Line11(head),head,LabelOn11(panel,UiKit.Gold)));
                y+=Line11(head)+2;
                if(r!=null)
                {
                    // v1.1 glossary (text proposal 2.2): 过关奖励, 剩余提交奖励, 利息.
                    string[] lines={"过关奖励  +"+PlayerNumberFormat.Gold(r.baseReward),"剩余提交奖励  +"+PlayerNumberFormat.Gold(r.unusedSubmissionReward),"利息  +"+PlayerNumberFormat.Gold(r.interest)};
                    // Keep the three W11 rows at large text sizes. Each receipt source has room on its own row.
                    foreach(var chip in SettlementRewardTerms15.ControllerChips(r))
                        lines[chip.id=="SettlementBounty10"?0:2]+="  ·  "+chip.Text;
                    for(int i=0;i<lines.Length;i++)NoWrap11(UiKit.Text(main,"QualifiedReward"+i,lines[i],x,y+i*Line11(line),w,Line11(line),line,LabelOn11(panel,UiKit.TextColor)));
                    y+=lines.Length*Line11(line)+2;
                }
                int income=ViewSources.Count(v=>v.abilityId=="C01")*Config.Controller("C01").parameters.goldPerValidSubmission;
                if(income>0)NoWrap11(UiKit.Text(main,"QualifiedContinueIncome","续交 "+NameOf("C01")+"  +"+income+" / 次",x,y,w,Line11(line),line,LabelOn11(panel,UiKit.Gold)));
                return;
            }
            // v1.1.2 (RULES_DELTA 4.6, 8): under 独木桥 one hand must reach the target alone, so the panel asks for the target
            // itself; decided from the state being drawn (the shown one or the one after the hand being scored).
            bool bestHand=BestHandOnlyIn112(s);
            var gap=ExactScoreMath.Parse(s.stage.target)-(bestHand?System.Numerics.BigInteger.Zero:ExactScoreMath.Parse(ReferenceEquals(s,ViewState)?DisplayedStageScore11():s.stage.score));if(gap.Sign<0)gap=0;
            // V1.1.8 (D1): what the stage pays stands on its card; the card of a boss has no room for it, so it stays here then.
            bool payHere=StageKind11=="boss";
            float labelSize=Body11(22),gapSize=payHere?44:60,labelH=Line11(labelSize),gapH=Line11(gapSize);
            if(!payHere){main.Find("GoalReward11")?.gameObject.SetActive(false);y+=Mathf.Clamp((l.settle.height-24-labelH-gapH)*.5f,0,16);}
            NoWrap11(UiKit.Text(main,"GoalGapLabel11",GoalGapLabel112(bestHand),x,y,w,labelH,labelSize,LabelOn11(panel,UiKit.Muted)));
            var value=NoWrap11(UiKit.Text(main,"GoalGap11",CompactScore(gap.ToString()),x,y+labelH,w,gapH,gapSize,PressureActive11?CueOn11(panel,UiKit.Pressure):LabelOn11(panel,UiKit.TextColor)));
            value.fontStyle=FontStyles.Bold;
            if(!payHere)return;
            int reward=s.stage.reward>0?s.stage.reward:StageReward116(s.stage.stageIndex,s.stage.risk); // v1.1.6 (W7a): through StageTable
            // v1.1.2 (RULES_DELTA 3.5): B04 NoReward was retired, so every stage quotes its rewards.
            string terms="过关 +"+reward+" 金币 · 每剩 1 次提交 +"+Config.goldPerUnusedSubmission;
            float noteY=y+labelH+gapH+2;
            var note=UiKit.Text(main,"GoalReward11",terms,x,noteY,w,l.settle.yMax-8-noteY,Body11(18),LabelOn11(panel,UiKit.Muted));
            note.lineSpacing=-10;
        }

        // ---------------------------------------------------------------- actions (Actions11, PLAY_LAYOUT 2)
        private bool rollingToSubmit114;
        private void FinishRollGuard114()
        {
            rollingToSubmit114 = false;
            GuardNextSubmit114();
        }
        private double submitPointerReady114;
        private void GuardNextSubmit114() => submitPointerReady114 = Time.realtimeSinceStartupAsDouble + .3;

        private void DrawActions11()
        {
            var s = ViewState;
            var h = s.hand;
            var l = L11;
            SyncUnlock111();
            // V1.1.8 (A4, A6, A7): what stands in the tray counts, locked or only selected; 重掷 and 提交 lock it first.
            int pending = Session.PendingIds.Length;
            int locked = h.orderedLockedIds.Count, inTray = locked + pending;
            int room = Math.Max(0, s.stage.capacity - locked);
            int toll = ViewRollToll112;
            bool busy = IsBusy || Session.HasPendingSave;
            bool throwsLeft = h.rollsRemaining > 0 && inTray < s.dice.Count;
            bool canRoll = CanRoll118, canSubmit = CanSubmit118;
            var unlock = !busy && pending == 0 && unlockPick111 != null ? UnlockQuote111(unlockPick111) : null;
            bool canLock = !busy && (unlock != null ? unlock.available : h.hasRolled && pending > 0 && pending <= room);
            bool choosing = unlock != null || pending > 0;

            string rollLabel = !h.hasRolled ? "掷骰" : inTray > 0 ? "重掷其余" : "重掷";
            string lockLabel = unlock == null ? "锁定" : !unlock.available ? "撤回" : unlock.sourceId == "C154" ? "免费撤回" : "撤回 · 剩 " + unlock.keyRingUses;
            string submitLabel = canSubmit ? "提交 " + inTray + " 颗" : "提交";
            string reason;
            if (busy)
                reason = IsPresenting07 ? "计分中…" : LockVisualPlaying07 ? "锁定中…" : TransactionVisualPlaying07 ? "" : "掷骰中…";
            else if (unlock != null)
                reason = unlock.available ? "撤回" + DieName11(unlockPick111) + "（" + UnlockCostText111(unlock) + "）" : "不能撤回" + DieName11(unlockPick111) + "：" + UnlockReason111(unlock);
            else if (pending > room)
                reason = "提交栏只剩 " + room + " 格，少选几颗";
            else if (pending > 0 && unlockPick111 != null && Session.UnlockQuoteIn(s, unlockPick111).available)
                reason = "要撤回" + DieName11(unlockPick111) + "，先取消选择";
            else if (pending > 0 && confirmLocks118)
                reason = "按“锁定”留下选中的骰子";
            else if (s.stage.qualified && s.stage.remainingSubmissions > 0)
                reason = !h.hasRolled && canRoll ? "已达标：掷骰继续，或结束本关" : "已达标：继续提交，或结束本关";
            else if (TollShort112(toll) && throwsLeft)
                reason = canSubmit ? "重掷缺 " + PlayerNumberFormat.Gold(toll - s.gold) + " 金币，提交计分"
                    : "重掷要 " + toll + " 金币，选骰子提交";
            else if (canSubmit)
                reason = inTray >= s.stage.capacity || !canRoll ? "提交计分" : "重掷其余的骰子，或直接提交";
            else if (!h.hasRolled)
                reason = throwsLeft ? "掷骰开始这一手" : "没有可掷的骰子了，提交吧";
            else
                reason = throwsLeft ? "点一下或拖动骰子，放进提交栏" : "不能再掷了，选骰子提交";
            if (!choosing && !IsPresenting07 && !string.IsNullOrEmpty(LastTransactionSummary07))
                reason = LastTransactionSummary07;
            if (!busy && !choosing) reason = UnlockHint111(reason);

            // One lit button: 重掷 while there is a throw left and a die to throw, else 提交; 锁定 only when it is the step to take.
            bool lockFirst = canLock && (unlock != null || confirmLocks118);
            bool rollFirst = !lockFirst && canRoll && inTray < s.stage.capacity;
            var roll = FixedAction114("Roll", rollLabel, l.roll, canRoll, rollFirst, () => PlayAction118(CommandKind.Roll), "Roll");
            RollToll112(roll, toll);
            var confirm = FixedAction114("Confirm", lockLabel, l.confirm, canLock, lockFirst, () =>
            {
                if (unlock != null) SendUnlock111(unlockPick111);
                else Send(new SessionCommand { kind = CommandKind.ConfirmLocks });
            }, "Lock");
            var submit = FixedAction114("Submit", submitLabel, l.submitAction, canSubmit, !lockFirst && !rollFirst && canSubmit,
                () => PlayAction118(CommandKind.Submit), "Submit");
            ((PageButton15)submit).PointerReadyAt = submitPointerReady114;
            mainButton118 = lockFirst ? "Confirm" : rollFirst ? "Roll" : canSubmit ? "Submit" : null;
            BindRollButtonFeedback07(feedbackAction114 == "Confirm" ? confirm : feedbackAction114 == "Submit" ? submit : roll);

            var tab = Surface11(main, "ActionReasonUnderlay", l.hint.x, l.hint.y, l.hint.width, l.hint.height, "ui_panel_hud", Color.white);
            float hintWidth = l.hint.width - 32 - (choosing ? 156 : 0);
            var hint = UiKit.Text(main, "ActionReason", reason, l.hint.x + 16, l.hint.y + 6, hintWidth, l.hint.height - 12, 21, LabelOn11(tab, UiKit.TextColor), TextAlignmentOptions.MidlineLeft);
            hint.enableAutoSizing = true;
            hint.fontSizeMin = 19.5f;
            hint.fontSizeMax = 21;
            if (choosing)
                SolidButton11(main, "Clear", "取消选择", l.hint.xMax - 158, l.hint.y + 14, 150, 60, () =>
                {
                    if (unlock != null) CancelUnlockPick111();
                    else ClearSelection118();
                }, !busy, 21);
            if (busy)
                SolidButton11(main, "Skip", "跳过演出", l.end.x, l.end.y, l.end.width, l.end.height, SkipVisual, true, 24);
            else
            {
                bool can = Session.CanEndStage;
                var end = UiKit.Button(main, "EndStage", can ? "结束本关" : "结束本关\n<size=82%>达标后可用</size>", l.end.x, l.end.y, l.end.width, l.end.height,
                    () => Send(new SessionCommand { kind = CommandKind.EndStage }), can);
                var label = end.GetComponentInChildren<TextMeshProUGUI>();
                label.richText = true;
                label.fontSize = UiKit.ReadableSize114(24, 19.5f);
                label.lineSpacing = -12;
                if (!can) label.rectTransform.anchoredPosition += new Vector2(0, 4); // V1.1.9: the second line stood on the button's lower edge
                if (can) label.color = LabelOn11(end.targetGraphic as Image, label.color);
                if (s.stage.qualified) UiKit.Ring(end.transform, "QualifiedGoldBorder", -4, -4, l.end.width + 8, l.end.height + 4, UiKit.Reward);
            }
        }

        private Button FixedAction114(string name, string label, Rect slot, bool enabled, bool primary, Action click, string keyAction)
        {
            var b = primary
                ? UiKit.ActionButton(main, name, label, slot.x, slot.y, slot.width, slot.height, click, UiKit.Primary, enabled, TextRole.PrimaryButton)
                : SolidButton11(main, name, label, slot.x, slot.y, slot.width, slot.height, click, enabled, 24);
            var text = b.GetComponentInChildren<TextMeshProUGUI>();
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.fontSize = primary ? 32 : 24; // V1.1.8 (E4)
            if (label.Contains(" · ") && text.GetPreferredValues(label, Mathf.Infinity, Mathf.Infinity).x > text.rectTransform.rect.width)
                text.text = label.Replace(" · ", "·");
            text.enableAutoSizing = true;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = 19.5f;
            text.color = LabelOn11(b.targetGraphic as Image, enabled && primary ? (Color?)null : text.color);
            // V1.1.8 (D1): the key stands small in the corner; the label says only what the button does.
            // In brackets: a lone capital is only 10 pixels high in a 720p window, the brackets give the line its 13.
            float keySize = Mathf.Max(Body11(15), UiKit.ReadableSize114(19.5f, 14.5f));
            var key = NoWrap11(UiKit.Text(b.transform, "Key118", "[" + Art07BindingLabel(keyAction) + "]", slot.width - 92, 5, 78, Line11(keySize), keySize, text.color, TextAlignmentOptions.TopRight));
            key.raycastTarget = false;
            return b;
        }


        // Hints keep their two-line punctuation preference while sharing the card vocabulary.
        private static string BalancedLines11(TextMeshProUGUI label,string text,float width)
            =>WrapBalanced21(label,text,width)??text;

        /// <summary>
        /// A second-level button with its own surface (dark unless the theme sets buttonSecondary). The v0.72 ghost button is
        /// an outline with light text: on a light table theme its text would stand on the table itself (THEME_SPEC 5), so
        /// play-screen buttons always carry a face. V1.1 (W20Y): the face is the theme's buttonSecondary, read at draw time;
        /// unset, it is lerp(background, panel, .55) as before. V1.1 (W20Y2): a disabled label takes the enabled labels' rule
        /// with muted as its own colour, LabelOn11(face, muted): muted where it reaches 4.5:1 on the face as drawn, else the
        /// readable pick (a light buttonSecondary's disabled face put plain muted at about 1.6:1). V1.1.8: a style with its own
        /// (light) buttonSecondary goes 97 % toward panelLight when disabled, where muted reads: at 25 % and at 75 % its label was
        /// the light pick, brighter than the dark label of a button that can be pressed.
        /// </summary>
        private UnityEngine.UI.Button SolidButton11(Transform parent,string name,string label,float x,float y,float w,float h,Action click,bool enabled,float font)
        {
            var b=UiKit.FlatButton(parent,name,label,x,y,w,h,click,enabled);
            var face=(Image)b.targetGraphic;face.sprite=UiKit.Template("ui_chip_formula");face.type=face.sprite!=null?Image.Type.Sliced:Image.Type.Simple;
            var tint=UiKit.ButtonSecondary(Color.Lerp(UiKit.Background,UiKit.Panel,.55f));if(!enabled)tint=Color.Lerp(tint,UiKit.PanelLight,UiKit.Palette.buttonSecondary.a>0?.97f:.25f);face.color=tint;
            var text=b.GetComponentInChildren<TextMeshProUGUI>();text.fontSize=font;text.color=enabled?LabelOn11(face,UiKit.TextColor):LabelOn11(face,UiKit.Muted);
            return b;
        }

        // ---------------------------------------------------------------- table mood (B2: boss stage)
        private float tableMoodShown11=-1;
        /// <summary>Boss stage: the felt darkens and a vignette closes in (felt shader properties, so dice and interface are untouched).</summary>
        private void ApplyTableMood11()
        {
            // V1.1 (W20X): the table picture follows the screen drawn in this same redraw (page_scene off the play layout).
            ApplyTablePicture11();
            float mood=!inMenu&&FramePhase11&&ViewState.phase!="StageSettlement"&&BossActive11?1:0;
            if (BossEntryPlaying15)
            {
                bossEntry15.Paint();
                BindBossEntryButtons15();
            }
            else SetTableMood11(mood);
        }
        private void SetTableMood11(float mood)
        {
            if(Mathf.Approximately(mood,tableMoodShown11))return;
            var felt=GameObject.Find("Art07Felt");if(felt==null)return;var r=felt.GetComponent<Renderer>();if(r==null)return;
            var props=new MaterialPropertyBlock();r.GetPropertyBlock(props);
            props.SetFloat("_Dim11",mood*.26f);props.SetFloat("_Vignette11",mood*.5f);r.SetPropertyBlock(props);
            tableMoodShown11=mood;
        }
        public float TableMood11=>tableMoodShown11<0?0:tableMoodShown11;
    }
}
