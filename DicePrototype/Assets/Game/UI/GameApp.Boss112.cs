using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // p1.1.2 task W7 (docs/specs/v112/RULES_DELTA.md section 8; docs/specs/v112/briefs/W7_UI.md U1-U12): the interface of
    // the reworked boss modifiers. Presentation only: the toll is the session's quote (RollTollIn and its refusal text),
    // the best-hand note reads the modifier in force, halved steps and effective pips come from the frozen
    // breakdown, and the scoring level and the flipped pip follow the formulas the brief gives (max(0, level - amount),
    // 7 - the face-up pip). Nothing here changes a rule, a save or a random stream.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- the modifier in force on the shown state
        /// <summary>The boss modifier of the stage being shown while it is in force (started, not settled, not lifted).</summary>
        private string ViewModifier112=>InStageView10&&!ViewState.stage.modifierNullified&&!string.IsNullOrEmpty(ViewState.stage.modifierId)?ViewState.stage.modifierId:null;
        private bool ViewFx112(string effect)=>ControllerRules.ModifierHas(Config,ViewModifier112,effect);

        // ---------------------------------------------------------------- U1: the prepared answer and the tier word
        public const string BossHintLead112="应对：";
        /// <summary>"应对：" and the modifier's hint, or "" without one.</summary>
        private string BossHint112(string modifierId)
        {
            if(string.IsNullOrEmpty(modifierId))return "";
            string hint=Config.Modifier(modifierId).hint;
            return string.IsNullOrWhiteSpace(hint)?"":BossHintLead112+hint;
        }
        /// <summary>A text about a modifier followed by its hint on a line of its own.</summary>
        private string WithBossHint112(string text,string modifierId)
        {
            string hint=BossHint112(modifierId);
            return hint.Length==0?text??"":string.IsNullOrEmpty(text)?hint:text+"\n"+hint;
        }
        /// <summary>RULES_DELTA 2: the display tier of a modifier (its window's start), never a draw weight.</summary>
        public static string BossTierWord112(int tier)=>tier>=4?"终局":tier==3?"难关":tier==2?"考验":"开胃";

        // ---------------------------------------------------------------- U2: cards disabled for this hand
        public const string HandDisabledState112="本手失效";
        // v1.1.3 (RULES_DELTA 2, 10): the bar follows the hand (a disabled card that widens it does not), the submissions
        // were fixed when the stage began.
        public const string HandDisabledHover112="本手失效：技能不发动（加格数的卡本手不加格）；提交次数入关时已定，不受影响；下一手重新抽。";
        /// <summary>The cards DisableRandomPerHand drew for the hand being shown (empty outside a stage).</summary>
        private string[] HandDisabled112=>InStageView10&&ViewState.hand?.disabledControllerIds!=null?ViewState.hand.disabledControllerIds:Array.Empty<string>();
        private bool DisabledThisHand112(string instanceId)=>HandDisabled112.Contains(instanceId)&&!ViewState.stage.disabledControllerIds.Contains(instanceId);

        // ---------------------------------------------------------------- U5: the roll toll
        /// <summary>What the next roll of the shown hand costs (the session's quote; 0 for the first roll of a hand).</summary>
        private int ViewRollToll112=>ViewState==null||Session==null?0:Session.RollTollIn(ViewState);
        private bool TollShort112(int toll)=>toll>0&&ViewState!=null&&ViewState.gold<toll;
        private static string TollRefusedText112(int toll)=>string.Format(GameSession.TollRefused,toll);
        public static string TollMark112(int toll)=>"−"+toll+" 金";
        /// <summary>
        /// The roll button with a toll: its label keeps the upper part of the face (one line, stepping down to the
        /// 19.5-unit floor when it must) and "−2 金" takes the lower part. Without gold for the toll the button cannot be
        /// used: its hover gives the session's refusal, and a click on it sends the roll, which the session refuses with
        /// the same words (the usual rejection notice). Without a toll the pooled button is left as drawn.
        /// </summary>
        private void RollToll112(UnityEngine.UI.Button button,int toll)
        {
            if(button==null)return;
            // The button is pooled by name: a toll drawn on it before leaves its click, hover and auto-sizing behind.
            var pointer=button.GetComponent<DiePointer>();if(pointer!=null)pointer.clicked=null;
            var tip=button.GetComponent<Art07HoverTip>();if(tip!=null)tip.show=null;
            var root=(RectTransform)button.transform;var face=(RectTransform)button.targetGraphic.transform;
            var label=root.Find("Label").GetComponent<TextMeshProUGUI>();
            label.enableAutoSizing=false;
            if(toll<=0)return;
            // The mark keeps the 19.5-unit body size; its line ends on the inside of the face's drawn bottom frame (at least 2
            // units above the foot: comic's ink base is thicker, first PlayMode run 2026-11-29), the label is centred in the band
            // above it (3 units below the face's top).
            float w=root.sizeDelta.x,faceH=face.sizeDelta.y,size=Body11(13),line=Line11(size);
            float foot=Mathf.Max(2,FrameInsets11(button.targetGraphic as Image).y);
            float markY=faceH-line-foot,mainH=Mathf.Max(24,markY+1-3);
            label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Overflow;
            float max=label.fontSize;label.enableAutoSizing=true;label.fontSizeMax=max;label.fontSizeMin=Mathf.Min(max,19.5f);
            label.alignment=TextAlignmentOptions.Center;
            label.rectTransform.anchoredPosition=new Vector2(8,-3);label.rectTransform.sizeDelta=new Vector2(w-16,mainH);
            var mark=NoWrap11(UiKit.Text(root,"RollToll112",TollMark112(toll),8,markY,w-16,line,size,label.color,TextAlignmentOptions.Center));
            mark.fontStyle=FontStyles.Bold;
            bool shortOfGold=TollShort112(toll);
            Art07AttachTooltip(button,"roll-toll",NameOf(ViewState.stage.modifierId),shortOfGold?TollRefusedText112(toll):"这一次投掷先付 "+toll+" 金币。",TollMark112(toll),null,"");
            if(shortOfGold)UiKit.Component<DiePointer>(button.gameObject).clicked=e=>{if(!modal&&!IsBusy)Send(new SessionCommand{kind=CommandKind.Roll});};
        }

        // ---------------------------------------------------------------- U6: only the best hand counts (B34, second version)
        // RULES_DELTA 4.6 and 8: under BestHandOnly the stage score is the best single hand of the stage. Where the stage
        // score is shown in the stage it says so; a hand's own score is shown as always.
        public const string BestHandNote112="本关只算最高一手";
        private static readonly string[] BestHandNotes112={BestHandNote112,"只算最高一手","最高一手"};
        /// <summary>True while BestHandOnly is in force on the shown stage.</summary>
        private bool BestHandOnly112=>ViewFx112("BestHandOnly");
        /// <summary>True when BestHandOnly governs the stage of <paramref name="s"/>: started and not lifted. Read from the
        /// state being drawn, so the settle panel drawn from the state after a hand (review 2026-11-29, finding 1) says the
        /// same as the shown one.</summary>
        private bool BestHandOnlyIn112(RunState s)=>s?.stage!=null&&s.stage.started&&!s.stage.modifierNullified&&ControllerRules.ModifierHas(Config,s.stage.modifierId,"BestHandOnly");
        /// <summary>
        /// "本关只算最高一手" in the top bar's score frame, in the band of the score and the target: right-aligned before the
        /// qualified badge's place and after the target's text. Where the full note does not fit it shortens (只算最高一手,
        /// 最高一手). Its hover gives the modifier's short text.
        /// </summary>
        private void DrawBestHandNote112(RectTransform frame,TextMeshProUGUI target,float w,bool c)
        {
            if(!BestHandOnly112||frame==null||target==null)return;
            float size=Body11(c?14:17),h=Line11(size);
            float left=target.rectTransform.anchoredPosition.x+Mathf.Ceil(target.GetPreferredValues(target.text).x)+12,right=w-44;
            // Without room for even the shortest note it is left out (the stage panel still asks for the whole target);
            // it never runs into the target, the qualified badge or the frame's edge.
            string text=BestHandNotes112.FirstOrDefault(n=>PreferredWidth11(n,size)+2<=right-left);
            if(text==null)return;
            float tw=PreferredWidth11(text,size)+2,x=right-tw,y=Mathf.Max(0,(48-h)*.5f);
            var note=NoWrap11(UiKit.Text(frame,"BestHandNote112",text,x,y,tw,h,size,CueOn11(frame,UiKit.Boss),TextAlignmentOptions.MidlineRight));
            var hover=UiKit.Box(frame,"BestHandHover112",x,y,tw,h,Color.clear,true);
            Art07AttachTooltip(hover,"best-hand-only",NameOf(ViewState.stage.modifierId),ShortText11(ViewState.stage.modifierId),BestHandNote112,null,"");
        }
        /// <summary>
        /// v1.1.2 (W9, first PlayMode run 2026-11-29): at 150 % text the bold stage score's digits rose about 3 units into the
        /// drawn top band of the comic score frame (1 in the Swiss one), their baseline above the target's. The score moves
        /// down as far as its ink needs to clear that band by 1 unit, never closer than 1 unit to the progress bar at 48;
        /// where its ink already clears the band nothing moves. Measured by the glyphs' own metrics (their ink), not TMP's
        /// quads, which carry the SDF padding.
        /// </summary>
        private static void ScoreInkDrop112(RectTransform frame,TextMeshProUGUI score)
        {
            if(frame==null||score==null)return;
            score.ForceMeshUpdate();var info=score.textInfo;
            float y=-score.rectTransform.anchoredPosition.y,top=float.MaxValue,bottom=float.MinValue;
            for(int i=0;i<info.characterCount;i++)
            {
                var ch=info.characterInfo[i];if(!ch.isVisible||ch.textElement?.glyph==null)continue;
                var m=ch.textElement.glyph.metrics;float inkTop=ch.baseLine+m.horizontalBearingY*ch.scale;
                top=Mathf.Min(top,y-inkTop);bottom=Mathf.Max(bottom,y-(inkTop-m.height*ch.scale));
            }
            if(top==float.MaxValue)return;
            float drop=Mathf.Min(FrameInsets11(frame.GetComponent<Image>()).w+1-top,47-bottom);
            if(drop>0)score.rectTransform.anchoredPosition+=new Vector2(0,-drop);
        }
        /// <summary>The words the stage panel uses for what is still missing: under BestHandOnly one hand must reach the
        /// target on its own, so the panel names the target itself instead of the difference.</summary>
        public static string GoalGapLabel112(bool bestHandOnly)=>bestHandOnly?"一手要打到":"离目标还差";
        // ---------------------------------------------------------------- U7: levels read lower in this stage
        /// <summary>The level a hand or colour of real level <paramref name="level"/> scores at under the modifier.</summary>
        private int ScoringLevel112(string modifierId,int level)
        {
            if(string.IsNullOrEmpty(modifierId))return level;
            if(ControllerRules.ModifierHas(Config,modifierId,"ZeroLevels"))return 0;
            if(ControllerRules.ModifierHas(Config,modifierId,"LevelsDown"))return Math.Max(0,level-Config.Modifier(modifierId).amount);
            return level;
        }
        /// <summary>"本关按 x 级计算" when the modifier makes the level score lower, null otherwise.</summary>
        private string LevelsNote112(string modifierId,int level)
        {
            int at=ScoringLevel112(modifierId,level);
            return at==level?null:"本关按 "+at+" 级计算";
        }
        /// <summary>The note of the hand step of a frozen score: the primary hand's level, else the scoring group's.</summary>
        private string HandStepLevelsNote112(SubmissionSnapshot snapshot,ScoreBreakdown b)
        {
            if(snapshot==null||b==null||string.IsNullOrEmpty(snapshot.modifierId))return null;
            foreach(string id in new[]{b.primaryHandId,b.chosenGroupId})
            {
                if(string.IsNullOrEmpty(id))continue;
                var level=snapshot.handLevels?.FirstOrDefault(h=>h!=null&&h.handId==id);if(level==null)continue;
                string note=LevelsNote112(snapshot.modifierId,level.level);if(note!=null)return note;
            }
            return null;
        }
        /// <summary>
        /// The note beside a hand row of the handbook, on the row's top line between the name (or the 本手计分 chip) and
        /// the level, in the 19.5-unit body size; when that space is too narrow it takes the bottom line before 凑得出.
        /// </summary>
        private void HandbookLevelsNote112(Transform row,RectTransform paper,string note,string name,string level,string multiplier,string reachable,bool chosen,float bottom)
        {
            float size=Body11(13),w=PreferredWidth11(note,size)+2,h=Line11(size);
            float right=696-PreferredWidth11(level,20)-12,left=Mathf.Max(12+PreferredWidth11(name,24)+12,chosen?390:0);
            float x=right-w,y=8;
            if(x<left)
            {
                right=696-PreferredWidth11(reachable,19.5f)-12;left=316+PreferredWidth11(multiplier,22)+12;
                x=Mathf.Max(left,right-w);y=bottom;
            }
            NoWrap11(UiKit.Text(row,"LevelsNote112",note,x,y,w,h,size,CueOn11(paper,UiKit.Boss),TextAlignmentOptions.TopLeft));
        }

        // ---------------------------------------------------------------- U8: halved steps of the score breakdown
        public const string HalvedMark112="（减半）";
        /// <summary>A step BaseAddHalf or MultiplierHalf halved: its note is the frozen modifier id (RULES_DELTA 7.3).</summary>
        private static bool HalvedStep112(ScoreStep step,SubmissionSnapshot snapshot)
        {
            if(step==null||string.IsNullOrEmpty(step.note))return false;
            if(snapshot!=null&&!string.IsNullOrEmpty(snapshot.modifierId))return step.note==snapshot.modifierId;
            return step.note.IndexOf(':')<0&&step.note.StartsWith("B",StringComparison.Ordinal);
        }

        // ---------------------------------------------------------------- U9: pips read upside down
        private bool PipFlip112=>ViewFx112("PipFlip");
        private int FlippedPip112(int pip)=>Config.minPipValue+Config.maxPipValue-pip;
        /// <summary>"按 x 计" for a thrown die while PipFlip is in force (x = 7 - its face-up pip), null otherwise.</summary>
        private string FlipTag112(DieHandState result)=>PipFlip112&&result!=null&&result.hasRolled?"按 "+FlippedPip112(result.currentPip)+" 计":null;
        /// <summary>A one-line tag chip whose text is a child named "Text", as wide as the text and the chip's drawn frame
        /// need (at most <paramref name="maxW"/>); the caller places it.</summary>
        private RectTransform TagChip112(string name,string text,float h,float size,Color tint,float maxW,out float w)
        {
            var chip=Surface11(main,name,0,0,40,h,"ui_chip_label",tint);
            var frame=FrameInsets11(chip.GetComponent<Image>());
            w=Mathf.Min(maxW,PreferredWidth11(text,size)+frame.x+frame.z+10);
            chip.sizeDelta=new Vector2(w,h);
            var box=ChipText11(chip);float line=Line11(size);
            NoWrap11(UiKit.Text(chip,"Text",text,box.x,(h-line)*.5f,box.width,line,size,LabelOn11(chip,UiKit.TextColor),TextAlignmentOptions.Center));
            return chip;
        }
        private static void Place112(RectTransform r,Vector2 at)=>r.anchoredPosition=new Vector2(at.x,-at.y);
        /// <summary>
        /// The tags under a pool die: "已选 n" when it is selected and "按 x 计" under PipFlip. Alone, a tag stands centred
        /// under the die where the selection tag always stood; both stand side by side when the cell has room for them, and
        /// one above the other otherwise (lifted only as far as the score row below needs).
        /// </summary>
        private void PoolDieTags112(string id,Vector2 center,float halfH,float cellW,bool selected,int order,string flip)
        {
            bool c=Large11;var l=L11;
            float tagH=c?36:32,size=Body11(c?14:17),flipW=0;
            string pending="已选 "+(order+1);
            var flipChip=flip==null?null:TagChip112("PipFlipTag112_"+id,flip,tagH,size,UiKit.Boss,cellW-8,out flipW);
            float pendingW=Mathf.Min(cellW-8,c?120:96);
            float y=center.y+halfH+10;
            Vector2 pendingAt=new Vector2(center.x-pendingW*.5f,y),flipAt=new Vector2(center.x-flipW*.5f,y);
            if(selected&&flip!=null)
            {
                // The selection tag gives up its spare width first (down to its text and 24 units of frame and air).
                float narrow=Mathf.Min(pendingW,Mathf.Max(PreferredWidth11(pending,size)+24,cellW-8-flipW-4));
                if(narrow+4+flipW<=cellW-8)
                {
                    pendingW=narrow;float x0=center.x-(pendingW+4+flipW)*.5f;
                    pendingAt=new Vector2(x0,y);flipAt=new Vector2(x0+pendingW+4,y);
                }
                else
                {
                    float top=center.y+halfH+6,lift=Mathf.Max(0,top+tagH+2+tagH-(l.chips.y-2));
                    pendingAt=new Vector2(center.x-pendingW*.5f,top-lift);flipAt=new Vector2(center.x-flipW*.5f,top-lift+tagH+2);
                }
            }
            if(selected)
            {
                var tag=Surface11(main,"PendingTag11_"+id,pendingAt.x,pendingAt.y,pendingW,tagH,"ui_chip_formula",UiKit.Gold);var box=ChipText11(tag);
                NoWrap11(UiKit.Text(main,"Pending"+id,pending,pendingAt.x+box.x,pendingAt.y+box.y,box.width,box.height,size,LabelOn11(tag),TextAlignmentOptions.Center));
            }
            if(flipChip!=null){Place112(flipChip,flipAt);flipChip.SetAsLastSibling();}
        }
        /// <summary>"按 x 计" in a locked die's slot: the slot's top band, left of the slot number, as the 可撤回 tag sits. It
        /// gives way to the "+N" tickets while a hand scores and to the 可撤回 tag of the same slot.</summary>
        private void SlotFlipTag112(string id,DieHandState result,Rect slot)
        {
            string flip=FlipTag112(result);
            if(flip==null||IsPresenting07||UnlockTagShown112(id))return;
            float size=Body11(13),h=Mathf.Ceil(size*UiKit.FontScale*1.25f)+6;
            Place112(TagChip112("PipFlipTag112_"+id,flip,h,size,UiKit.Boss,slot.width-38,out _),new Vector2(slot.x+4,slot.y+36-h));
        }
        /// <summary>True when DrawUnlockMark111 puts its 可撤回 tag in this die's slot band.</summary>
        private bool UnlockTagShown112(string dieId)=>UnlockPhase111&&!IsBusy&&unlockPick111!=dieId&&unlockArmed111&&UnlockQuote111(dieId).available;

        // ---------------------------------------------------------------- U11: the colour rows of the shop
        /// <summary>"1 级 · 加成 +1.25": the level a colour upgrade buys and its bonus there (capped at the colour's maximum).</summary>
        private string ColorUpgradeRow112(string colorId,int level)
        {
            int next=Math.Min(Config.Color(colorId).maxLevel,level+1);
            return next+" 级 · "+ColorBonus111(colorId,next);
        }

        // ---------------------------------------------------------------- U3/U4: one-line summaries of a command
        /// <summary>The toll a roll paid, or the cards a new hand lost, as the action row's line after the command.</summary>
        private string BossEffectSummary112(CommandResult result)
        {
            var effects=result?.receipt?.effects;if(effects==null)return "";
            return string.Join(" · ",effects.Where(e=>e.kind=="RollTolled"||e.kind=="ControllerDisabledForHand").Select(EffectText10).Where(t=>!string.IsNullOrEmpty(t)));
        }
    }
}
