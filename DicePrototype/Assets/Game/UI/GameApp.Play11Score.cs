using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Vector2=UnityEngine.Vector2;
using Vector3=UnityEngine.Vector3;
using Quaternion=UnityEngine.Quaternion;

namespace DiceCraft
{
    // V1.1 task W11, PLAY_LAYOUT section 3 (B1): the score is shown where it is made. Each submitted die gets "+N" above it,
    // the hand name lands on the submission tray, triggered cards lift with their badge, the named formula chips at the
    // bottom of the dice tray light in order, and the total rolls into the top bar. Nothing is drawn over a submitted
    // die (AX-01); the high-score tiers light the top bar and the tray rims instead of a plate over the dice.
    // The beats, their timing and the speed settings are the existing PresentationSequence ones.
    public sealed partial class GameApp
    {
        private struct Factor11 { public int role; public string name,value; public Color tint; }
        /// <summary>
        /// The named factors of a score, in the order ScoreCalculator applies them. Factors of x1 are left out, as on the old
        /// celebration formula; roles keep their button names. v1.1.1 (W7a, RULES_DELTA 2 and 13): the list is
        /// ScoreFactors111's, so the chips multiply to the score before the final floor - Factor0 base, Factor1 hand,
        /// Factor3 red group, Factor5 the bonus line "加成 ×(1+A)" (it took the place of the colour chip Factor2 and of the
        /// enchantment chip: colour, gold faces, card bonuses and the score enchantment are its entries, shown when the
        /// chip is clicked), Factor4 the cards' multipliers, Factor6+ item and boss.
        /// </summary>
        private List<Factor11> Factors11(ScoreBreakdown b)
        {
            var list=new List<Factor11>();if(b==null)return list;int g=6;
            foreach(var f in ScoreFactors111.List(b,true))
            {
                string value=PlayerNumberFormat.Times(f.Numerator,f.Denominator,ChipDigits07);
                switch(f.Key)
                {
                    case "base":list.Add(new Factor11{role=0,name="基础分",value=PlayerNumberFormat.Integer(f.Numerator,9),tint=UiKit.Blue});break;
                    case "hand":
                        string hand=string.IsNullOrEmpty(b.chosenGroupId)?(b.straightMult100>0?"顺子":"牌型"):NameOf(b.chosenGroupId)+(b.straightMult100>0?"＋顺子":"");
                        list.Add(new Factor11{role=1,name=hand,value="×"+Factor(b.totalHandMult100),tint=UiKit.Red});break;
                    case "red":list.Add(new Factor11{role=3,name="红组",value="×"+Factor(b.redMult100),tint=UiKit.Red});break;
                    case "additive":list.Add(new Factor11{role=5,name="加成",value=value,tint=UiKit.Violet});break;
                    case "controller":list.Add(new Factor11{role=4,name="卡牌",value=value,tint=UiKit.Gold});break;
                    default:list.Add(new Factor11{role=g++,name=NameOf(f.SourceId),value=value,tint=f.Key=="boss"?UiKit.Boss:UiKit.Teal});break;
                }
            }
            return list;
        }
        /// <summary>True when a card or its enchantment added to the bonus line (then the line is shown with the cards).</summary>
        private static bool BonusFromCards11(ScoreBreakdown b)=>b?.additiveEntries!=null&&b.additiveEntries.Any(e=>!string.IsNullOrEmpty(e.emitterId));

        private enum Formula11Mode{Empty,Preview,Presenting,Stable,Recovered,LastHand}
        private int litChips11=-1;
        private float formulaLitAt11;
        /// <summary>V1.1: the score row at the bottom of the dice tray (and the expected hand on the submission tray).</summary>
        private void ScorePanel()
        {
            var s=ViewState;if(s?.hand==null||main==null)return;
            var l=L11;
            var row=UiKit.Rect(main,"ScorePanel",l.chips.x,l.chips.y,l.chips.width,l.chips.height);
            ScoreBreakdown b=null;ScorePreview preview=null;string caption;string total=null;Formula11Mode mode;
            bool recovered=RecoveredPresentationResultVisible07,stable=StablePresentationResultVisible07;
            stableSourceMarks07=0;
            // Card badges and tickets belong to one scored hand: they stay through its result and leave with it.
            if(!stable&&!IsPresenting07)ClearScore11();
            if(IsPresenting07&&receipt07!=null)
            {
                mode=Formula11Mode.Presenting;b=lastPresentationAfter07?.lastSubmission?.breakdown;caption=(presentationPlayer07.IsReplay?"重播 · ":"")+"计分中…";
            }
            else if(stable)
            {
                mode=Formula11Mode.Stable;b=s.lastSubmission?.breakdown;caption="上一手"+(receipt07.ChainCount>0?" · "+ActedCount117(receipt07.ChainCount):"");total=CompactScore(receipt07.ScoreDecimal);
            }
            else if(recovered)
            {
                mode=Formula11Mode.Recovered;b=s.lastSubmission.breakdown;caption="已恢复上一手结果";total=CompactScore(b.score);
            }
            else
            {
                preview=DisplayScorePreview07();b=preview?.minimum;
                if(b!=null){mode=Formula11Mode.Preview;caption=preview.isRandom?"随机结果范围":b.multiplierFactors.Any(f=>f.abilityId=="C53")?"预计 · 调试覆盖":"预计";total=preview.isRandom?CompactScore(b.score)+" — "+CompactScore(preview.maximum.score):CompactScore(b.score);}
                else if(s.lastSubmission?.snapshot?.stageId==s.stage.stageId&&s.lastSubmission.breakdown!=null){mode=Formula11Mode.LastHand;b=s.lastSubmission.breakdown;caption="上一手";total=CompactScore(b.score);}
                else{mode=Formula11Mode.Empty;caption="";}
            }
            // V1.1.8 (D1): with no hand to show the row is empty; the stage's score stands in the top bar.
            if(mode==Formula11Mode.Empty){receiptNumber07=null;DrawHand11(mode,b,preview);return;}
            // Caption chip.
            float capW=Mathf.Clamp(PreferredWidth11(caption,Body11(20))+32,96,330);
            var capChip=Surface11(row,"FormulaCaption11",0,0,capW,l.chips.height,"ui_chip_formula",Color.Lerp(UiKit.Background,UiKit.Panel,.5f));
            NoWrap11(UiKit.Text(capChip,"FormulaCaptionText11",caption,10,0,capW-20,l.chips.height,Body11(20),LabelOn11(capChip,mode==Formula11Mode.Presenting?UiKit.Gold:UiKit.Muted),TextAlignmentOptions.Center));
            DrawHand11(mode,b,preview);
            // Right end: the record / random / receipt button; the total follows the last factor.
            string detailName=mode==Formula11Mode.Presenting?"PresentationDetails07":mode==Formula11Mode.Stable?"StablePresentationDetails07":mode==Formula11Mode.Recovered?"RecoveredDetails07":preview!=null&&b.multiplierFactors.Any(f=>f.abilityId=="C53")?"RandomPreview":null;
            float detailW=detailName==null?0:132;
            string totalName=mode==Formula11Mode.Stable?"StableResultScore07":mode==Formula11Mode.Recovered?"RecoveredScore07":"FinalScore";
            bool final=mode!=Formula11Mode.Presenting||beat07!=null&&beat07.Phase>=PresentationPhase.FinalScore;
            string totalText=mode==Formula11Mode.Presenting?(final?CompactScore(beat07.Phase==PresentationPhase.FinalScore?CountedScore11():receipt07.ScoreDecimal):"?"):total;
            string tier=mode==Formula11Mode.Presenting&&final||mode==Formula11Mode.Stable?TierWord11():"";
            float tierW=tier.Length>0?PreferredWidth11(tier,Body11(19))+12:0;
            // V1.1.8: the number counts up in place, so the chip has the finished number's width from the start: with the first
            // counted number's a third digit ran out of the chip.
            float totalTextW=PreferredWidth11(totalText,32)+tierW;
            if(final&&mode==Formula11Mode.Presenting)totalTextW=Mathf.Max(totalTextW,PreferredWidth11(CompactScore(receipt07.ScoreDecimal),32)+tierW);
            float totalW=Mathf.Clamp(totalTextW+36,130,460);
            // A high combo (ComboTier 3..5) bursts on the total chip at FinalScore (fx_combo_burst with its ring, arcs and
            // stars, Art071ComboEdgeAccents). The chip then widens to the left of its number so those marks have room
            // beside the digits; the room is reserved for the whole presentation, so the factor chips never re-flow.
            int combo=mode==Formula11Mode.Presenting&&receipt07!=null?receipt07.ComboTier:0;
            float comboRoom=combo>=5?200:combo==4?100:combo==3?40:0;
            float right=l.chips.width-(detailW>0?detailW+8:0);
            string lead="",post=mode==Formula11Mode.Stable?StablePostSummary11(out lead):"";
            // V1.1.1 W9b: the losses lead the summary (PostSummaryParts07), and the room never drops below what shows them
            // whole ("1 颗玻璃骰碎了（提交栏格数不变）"), even past the usual cap; only the clauses after them may end in
            // the ellipsis.
            // The ellipsis TMP puts after the last whole character needs its own room after the losses.
            float postFont=Body11(18),keep=lead.Length>0?PreferredWidth11(lead+" …",postFont)+12:0;
            float postW=post.Length>0?Mathf.Min(Mathf.Max(360,keep),PreferredWidth11(post,postFont)+12):0,postMin=Mathf.Min(postW,Mathf.Max(160,keep));
            // Factor chips between the caption and the total, separated by "x" and closed by "=", then the total.
            float x0=capW+12;
            float font=26,sep=UiKit.ReadableSize114(30, 27),pad=34; // 10 before the name, 12 between, 12 after the value
            // Chip names are body text: the 19.5-unit minimum scaled by the text size, like the other text (W11b). They
            // never shrink. When the row is short of room the values and signs tighten first (values to 75 %), then the
            // post-score summary gives up width down to its minimum (it ends with an ellipsis; the record has it all), then
            // the rightmost factors show their value only. The base keeps its name; the breakdown (a click) names them all.
            float nameFont=UiKit.ReadableSize114(19.5f);
            var factors=Factors11(b);
            var named=Enumerable.Repeat(true,factors.Count).ToArray();
            float[] Widths()=>factors.Select((f,i)=>PreferredWidth11(f.value,font)+(named[i]?PreferredWidth11(f.name,nameFont)+pad:pad-6)).ToArray();
            float Available()=>right-(postW>0?postW+8:0)-totalW-comboRoom-x0-6;
            var widths=Widths();float need=widths.Sum()+sep*factors.Count;
            if(need>Available())
            {
                float squeeze=Mathf.Max(.75f,Available()/need);font*=squeeze;sep*=Mathf.Max(.7f,squeeze);pad=24;
                widths=Widths();need=widths.Sum()+sep*factors.Count;
                if(need>Available()&&postW>postMin)postW=Mathf.Max(postMin,postW-(need-Available()));
                // v1.1.2 (W7 U12, review L11): the hand chip gives up its name first - the hand is named on the submission
                // tray beside it - so at 150 % after a broken glass the bonus line keeps "加成"; then from the right.
                int hand=factors.FindIndex(f=>f.role==1);
                if(hand>=1&&need>Available()){named[hand]=false;widths=Widths();need=widths.Sum()+sep*factors.Count;}
                for(int i=factors.Count-1;i>=1&&need>Available();i--){if(!named[i])continue;named[i]=false;widths=Widths();need=widths.Sum()+sep*factors.Count;}
            }
            // After the hand (also when its presentation was skipped) the changes made after scoring stay readable beside
            // the record button: "提交收入 +1 · 永久改点 2 面" (v0.73 kept them in its result rail).
            if(post.Length>0)
            {
                right-=postW+8;
                var line=UiKit.Text(row,"StableResultFactors07",post,right+8,0,postW,l.chips.height,postFont,Color.Lerp(OnFelt11,UiKit.Felt,.2f),TextAlignmentOptions.MidlineRight);
                line.textWrappingMode=TextWrappingModes.NoWrap;line.overflowMode=TextOverflowModes.Ellipsis;
            }
            float totalX=Mathf.Min(right-totalW-comboRoom,x0+widths.Sum()+sep*factors.Count);
            float chipW=totalW+(final?comboRoom:0);
            var totalChip=Surface11(row,"FinalScoreChip11",totalX,0,chipW,l.chips.height,"ui_chip_formula",final?UiKit.Reward:Color.Lerp(UiKit.Background,UiKit.Panel,.5f));
            Color totalInk=LabelOn11(totalChip,final?(Color?)null:UiKit.Muted);
            var number=NoWrap11(UiKit.Text(totalChip,totalName,totalText,chipW-totalW+14,0,totalW-28-tierW,l.chips.height,32,totalInk,TextAlignmentOptions.MidlineRight));
            if(final&&art07NumberFont!=null&&mode!=Formula11Mode.Preview&&totalText.IndexOf(',')<0)number.font=art07NumberFont;
            if(tier.Length>0)NoWrap11(UiKit.Text(totalChip,"TierWord11",tier,chipW-14-PreferredWidth11(tier,Body11(19)),0,PreferredWidth11(tier,Body11(19))+2,l.chips.height,Body11(19),totalInk,TextAlignmentOptions.MidlineLeft));
            receiptNumber07=mode==Formula11Mode.Presenting?number:null;
            if(receiptNumber07!=null){number.rectTransform.pivot=new Vector2(1,.5f);number.rectTransform.anchoredPosition=new Vector2(chipW-14-tierW,-l.chips.height*.5f);receiptNumberOrigin07=number.rectTransform.anchoredPosition;}
            if(detailName!=null)
            {
                string label=detailName=="RecoveredDetails07"?"明细":detailName=="RandomPreview"?(b.multiplierFactors.Where(f=>f.abilityId=="C53").Select(f=>f.stateOwnerId).Distinct().Count()>1?"随机来源":preview.isRandom?"9 种结果":"覆盖来源"):"明细";
                Action click=detailName=="RecoveredDetails07"?(Action)(()=>ShowBreakdown(s.lastSubmission.snapshot,s.lastSubmission.breakdown)):detailName=="RandomPreview"?ShowRandomPreview07:ShowCommittedPresentationDetails07;
                var detail=SolidButton11(row,detailName,label,l.chips.width-detailW,0,detailW,l.chips.height,click,detailName!="RandomPreview"||!LockVisualPlaying07,Body11(18));
                var t=detail.GetComponentInChildren<TextMeshProUGUI>();t.textWrappingMode=TextWrappingModes.Normal;t.lineSpacing=-12;
            }
            float x=x0;int litCount=0;
            var snapshot=mode==Formula11Mode.Preview?DisplayScoreSnapshot07():s.lastSubmission?.snapshot;
            for(int i=0;i<factors.Count;i++)
            {
                var f=factors[i];bool lit=ChipLit11(mode,f.role,b);if(lit)litCount++;
                bool clickable=mode==Formula11Mode.Preview||mode==Formula11Mode.Stable||mode==Formula11Mode.Recovered||mode==Formula11Mode.LastHand;
                var bd=b;var chip=FormulaChip11(row,f,x,widths[i],l.chips.height,lit,font,nameFont,named[i],pad<30?8:12,clickable&&!LockVisualPlaying07,()=>ShowBreakdown(snapshot,bd));
                if(lit&&mode==Formula11Mode.Presenting&&litCount>litChips11&&litChips11>=0)UiKit.Component<Play11Pop>(chip.gameObject).Play((litCount-litChips11-1)*.06f);
                x+=widths[i];
                // The signs sit straight on the felt (the tray is an open frame): they take the felt's contrast colour.
                string sign=i<factors.Count-1?"×":"=";
                float signSize=UiKit.ReadableSize114(24, sign=="×"?21:46);
                var separator=NoWrap11(UiKit.Text(row,"FormulaSep11_"+i,sign,x,0,sep,l.chips.height,signSize,lit?OnFelt11:Color.Lerp(OnFelt11,UiKit.Felt,.45f),TextAlignmentOptions.Center));
                separator.characterHorizontalScale=Mathf.Min(1,sep/Mathf.Max(1,PreferredWidth11(sign,signSize)));
                x+=sep;
            }
            litChips11=mode==Formula11Mode.Presenting?litCount:-1;
            if(mode==Formula11Mode.Stable)StableCardBadges11();
        }
        /// <summary>The changes made after scoring, and in <paramref name="lead"/> its start up to the last loss clause ("" without one).</summary>
        private string StablePostSummary11(out string lead)
        {
            lead="";
            var post=receipt07?.Events.Where(e=>e.Phase==PresentationPhase.PostScore).ToArray();
            if(post==null||post.Length==0)return "";
            var parts=PostSummaryParts07(new PresentationBeat(PresentationPhase.PostScore,0,0,null,true,post),out int losses);
            // V1.1.8 (D1): the changes themselves, without the rules' word for them ("后置："); none, no line.
            if(losses>0)lead=string.Join(" · ",parts.Take(losses));
            return string.Join(" · ",parts);
        }
        private bool ChipLit11(Formula11Mode mode,int role,ScoreBreakdown b=null)
        {
            if(mode!=Formula11Mode.Presenting)return true;
            var phase=beat07?.Phase??PresentationPhase.Receipt;
            if(phase>=PresentationPhase.FinalScore)return true;
            if(phase==PresentationPhase.ControllerAndEnchant)return role<=5;
            // v1.1.1: the bonus line (role 5) lights with the cards when a card added to it, otherwise with the hand
            // and the red group - the phase PresentationReceiptAdapter gives its "additive" event.
            if(phase==PresentationPhase.BaseAndStructure)return role<=3||role==5&&!BonusFromCards11(b);
            return false;
        }
        private RectTransform FormulaChip11(Transform row,Factor11 f,float x,float w,float h,bool lit,float font,float nameFont,bool showName,float edge,bool clickable,Action click)
        {
            var button=UiKit.Button(row,"Factor"+f.role,f.value,x,0,w,h,click,clickable);
            var root=(RectTransform)button.transform;
            root.Find("Step").gameObject.SetActive(false);root.Find("Lip").gameObject.SetActive(false);
            var face=(Image)button.targetGraphic;face.sprite=UiKit.Template("ui_chip_formula");face.type=face.sprite!=null?Image.Type.Sliced:Image.Type.Simple;
            face.rectTransform.anchoredPosition=Vector2.zero;face.rectTransform.sizeDelta=new Vector2(w,h);
            face.color=lit?f.tint:Color.Lerp(UiKit.Background,UiKit.Panel,.5f);
            // W11b: name and value take the palette colour that reads on this chip as drawn (4.5:1).
            Color ink=lit?LabelOn11(face):LabelOn11(face,UiKit.Muted);
            float nameW=showName?PreferredWidth11(f.name,nameFont)+2:0;
            var name=NoWrap11(UiKit.Text(root,"Name",f.name,10,0,Mathf.Max(1,nameW),h,nameFont,ink,TextAlignmentOptions.MidlineLeft));
            name.fontSize=nameFont;name.gameObject.SetActive(showName);
            var label=root.Find("Label").GetComponent<TextMeshProUGUI>();
            label.text=f.value;label.color=ink;label.fontSize=font;label.alignment=TextAlignmentOptions.MidlineRight;label.textWrappingMode=TextWrappingModes.NoWrap;
            // The value takes everything right of the name up to the chip's inner edge (12 units, clear of a thick drawn border; 8 in a full row).
            label.rectTransform.anchoredPosition=new Vector2(10+nameW+(showName?2:0),0);label.rectTransform.sizeDelta=new Vector2(w-nameW-(showName?12:10)-edge,h);
            return root;
        }
        /// <summary>Width of a one-line text at a design size: the font's own glyph advances (main font, then its fallbacks),
        /// an em-based estimate only for a glyph no font has loaded yet. Rich-text tags count as text (a safe overestimate).</summary>
        private static float PreferredWidth11(string text,float size,TMP_FontAsset font=null)
        {
            if(string.IsNullOrEmpty(text))return 0;float w=0,px=size;
            foreach(char ch in text)
            {
                float advance=GlyphAdvance11(font??UiKit.Font,ch,px,0);
                w+=advance>=0?advance:(ch<0x2E80?(ch==' '?.3f:.62f):1f)*px;
            }
            return Mathf.Ceil(w)+1;
        }
        private static float GlyphAdvance11(TMP_FontAsset font,uint ch,float px,int depth)
        {
            if(font==null||depth>3)return -1;
            if(font.characterLookupTable!=null&&font.characterLookupTable.TryGetValue(ch,out var c)&&c.glyph!=null)
                return c.glyph.metrics.horizontalAdvance*c.scale*c.glyph.scale*px/Mathf.Max(1,font.faceInfo.pointSize)*(font.faceInfo.scale>0?font.faceInfo.scale:1);
            if(font.fallbackFontAssetTable!=null)foreach(var fallback in font.fallbackFontAssetTable){float a=GlyphAdvance11(fallback,ch,px,depth+1);if(a>=0)return a;}
            return -1;
        }
        /// <summary>The expected (or scored) hand on the submission tray: it "lands" when the hand beat starts.</summary>
        private void DrawHand11(Formula11Mode mode,ScoreBreakdown b,ScorePreview preview)
        {
            var l=L11;float ix=l.info.x+16,iw=l.info.width-32,top=submitHandTop11;
            float bottom=ViewState.lastSubmission!=null?l.info.yMax-72:l.info.yMax-12;float h=Mathf.Max(30,bottom-top);
            string text;Color color=UiKit.TextColor;float size=Body11(21);
            if(b==null)
            {
                text="";color=UiKit.Muted;size=Body11(18);
            }
            else
            {
                string primary=string.IsNullOrEmpty(b.primaryHandId)?"散点":NameOf(b.primaryHandId);
                string chosen=string.IsNullOrEmpty(b.chosenGroupId)?(b.straightMult100>0?"顺子":"散点"):NameOf(b.chosenGroupId)+(b.straightMult100>0?"＋顺子":"");
                string colorName=string.IsNullOrEmpty(b.colorId)?"混色":NameOf(b.colorId);
                string structure=HandLine119(primary,b.primaryHandId,chosen,b.chosenGroupId);
                if(mode==Formula11Mode.Presenting)
                {
                    bool landed=beat07!=null&&beat07.Phase>=PresentationPhase.BaseAndStructure;
                    text=landed?structure+"\n"+colorName:"";color=UiKit.Gold;size=26;
                }
                else if(mode==Formula11Mode.Preview)
                {
                    // p1.1.1 (W7a; RULES_DELTA 7.3): the locked glass dice are the ones this submission will judge
                    // (afterScorePlan.glassRiskDieIds); the expected hand says how many and at what chance.
                    int risk=b.afterScorePlan?.glassRiskDieIds?.Length??0;
                    // V1.1.8 (A5): the hand's name alone; that it is expected, and the range, the score row beside it says.
                    // It has a line of its own where three lines fit; above 上一手明细 it shares the colour's.
                    string chance=Session.GlassBreakPercentIn(ViewState)+"% 会碎";bool three=h>=81;
                    text=structure+"\n"+colorName+(risk==0?"":three?"\n"+risk+" 颗玻璃骰，"+(risk>1?"每颗 ":"")+chance:risk>1?" · "+risk+" 颗玻璃各 "+chance:" · 玻璃骰 "+chance);size=26;
                }
                else text=structure+"\n"+colorName;
            }
            // A line that is a little too long is set smaller, not broken in the middle of a word.
            float wide=0;foreach(string line in text.Split('\n'))wide=Mathf.Max(wide,PreferredWidth11(line,size));
            if(wide>iw)size=Mathf.Max(Body11(14),Mathf.Floor(size*iw/wide*2)*.5f);
            var hand=UiKit.Text(main,"Hand",text,ix,top,iw,h,size,LabelOn11(main.Find("SubmitInfo11") as RectTransform,color),TextAlignmentOptions.TopLeft);
            hand.lineSpacing=-10;hand.enableAutoSizing=true;hand.fontSizeMax=size;hand.fontSizeMin=Body11(14);
            if(mode==Formula11Mode.Presenting&&text.Length>0&&beat07?.Phase==PresentationPhase.BaseAndStructure)UiKit.Component<Play11Pop>(hand.gameObject).Play(0);
            // V1.1.8 (B2): the name gives a pop when the dice put in or taken out make another hand.
            if(mode==Formula11Mode.Preview||mode==Formula11Mode.Empty||mode==Formula11Mode.LastHand)UiKit.Component<Art072ValuePop>(hand.gameObject).Configure(ViewState.runId+"|"+ViewState.hand.handId,b==null||mode==Formula11Mode.LastHand?"":b.primaryHandId+"|"+b.chosenGroupId+"|"+b.colorId+"|"+(b.straightMult100>0));
        }
        /// <summary>The hand as one line: the cards look at the primary hand, the multiplier is the chosen one's. When both are the same
        /// hand and a straight comes with it, that is no second hand (V1.1.9: "三条带一对＋顺子").</summary>
        internal static string HandLine119(string primary,string primaryId,string chosen,string chosenId)
            =>primary==chosen||!string.IsNullOrEmpty(primaryId)&&primaryId==chosenId?chosen:primary+"，按"+chosen+"算";
        private string TierWord11()
        {
            if(receipt07==null)return "";
            int tier=HighScore073.Tier(receipt07.ScoreDecimal,receipt07.HandTarget,receipt07.ComboTier);
            // DEV_PLAN 4.1 item 5: the three banner tiers are named by what they mean. p1.1.1 (W7b, RULES_DELTA 13 row 5):
            // one, three and ten times the hand's frozen target; a hand below the target has no tier word.
            return tier==HighScore073.Burst?"十倍目标！":tier==HighScore073.Super?"三倍目标！":tier==HighScore073.High?"一手达标！":"";
        }
        private string CountedScore11()
        {
            if(receipt07==null||beat07==null||beat07.Phase!=PresentationPhase.FinalScore)return receipt07?.ScoreDecimal??"0";
            var options=presentationPlayer07.Sequence.Options;
            if(options.ReducedMotion||reduced||options.Speed!=PresentationSpeed.Normal||receipt07.ScoreDecimal.Length>15)return receipt07.ScoreDecimal;
            float t=Mathf.Clamp01((float)(presentationPlayer07.Clock.ElapsedMilliseconds-beat07.StartMs)/Mathf.Max(1,beat07.DurationMs*.8f));
            return HighScore073.CountValue(receipt07.ScoreDecimal,1-(1-t)*(1-t)*(1-t));
        }
        private string RolledStageScore11()
        {
            if(receipt07==null||beat07==null)return ViewState.stage.score;
            var options=presentationPlayer07.Sequence.Options;
            BigInteger from=ExactScoreMath.Parse(receipt07.StageScoreBefore),to=ExactScoreMath.Parse(receipt07.StageScoreAfter);
            if(options.ReducedMotion||options.Speed!=PresentationSpeed.Normal||to<=from)return receipt07.StageScoreAfter;
            float t=Mathf.Clamp01((float)(presentationPlayer07.Clock.ElapsedMilliseconds-beat07.StartMs)/Mathf.Max(1,beat07.DurationMs));
            int permille=Mathf.Clamp((int)((1-(1-t)*(1-t))*1000),0,1000);
            return ExactScoreMath.SaveDecimal(from+(to-from)*permille/1000);
        }

        // ---------------------------------------------------------------- source effects (score layer above the screen)
        private RectTransform score11Layer;
        private readonly Dictionary<string,RectTransform> cardBadges11=new Dictionary<string,RectTransform>(StringComparer.Ordinal);
        private readonly List<CardLift11> cardLifts11=new List<CardLift11>();
        private sealed class CardLift11{public RectTransform card;public Vector2 rest;public double startMs;}
        public int ScoreTickets11=>score11Layer==null?0:score11Layer.Cast<Transform>().Count(t=>t.gameObject.activeSelf&&t.name.StartsWith("DieTicket11_",StringComparison.Ordinal));
        public int ScoreCardBadges11=>score11Layer==null?0:score11Layer.Cast<Transform>().Count(t=>t.gameObject.activeSelf&&t.name.StartsWith("CardBadge11_",StringComparison.Ordinal));
        private RectTransform Score11Layer()
        {
            if(score11Layer==null)
            {
                score11Layer=UiKit.Rect(canvas.transform,"Score11Layer",0,0,1920,1080);
                var group=UiKit.Component<CanvasGroup>(score11Layer.gameObject);group.blocksRaycasts=false;group.interactable=false;
                // The tier words use glyphs outside the static atlas; this always-active, invisible text keeps their fallback
                // material alive across the replays (the 200-replay stability rule).
                var keeper=UiKit.Text(canvas.transform,"Score11Glyphs","一手达标！三倍十倍目标计分中…",0,0,8,8,20,Color.clear);
                keeper.textWrappingMode=TextWrappingModes.NoWrap;keeper.transform.SetSiblingIndex(0);
            }
            score11Layer.anchoredPosition=main.anchoredPosition;
            score11Layer.SetSiblingIndex(Math.Min(canvas.transform.childCount-1,main.GetSiblingIndex()+1));
            if(overlay!=null)overlay.SetAsLastSibling();
            return score11Layer;
        }
        private void ClearScore11()
        {
            foreach(var lift in cardLifts11)if(lift.card!=null)lift.card.anchoredPosition=lift.rest;
            cardLifts11.Clear();cardBadges11.Clear();litChips11=-1;
            if(score11Layer!=null)UiKit.Clear(score11Layer);
        }
        /// <summary>Per beat: "+N" over each scoring die in its slot, a badge on each card that took part, the gain in the top bar.</summary>
        private void PresentScoreBeat11(PresentationBeat beat)
        {
            if(receipt07==null||!receipt07.IsSubmission)return;
            var layer=Score11Layer();
            if(beat.Phase==PresentationPhase.DiceContributions||beat.Phase==PresentationPhase.FinalScore&&beat.IsAggregate&&presentationPlayer07.Sequence.Options.Speed==PresentationSpeed.Instant)
            {
                var sealedDice=lastPresentationAfter07?.lastSubmission?.breakdown?.sealedDice;var order=lastPresentationBefore07?.hand?.orderedLockedIds;
                int n=0;
                foreach(var group in beat.Events.Where(e=>e.Phase==PresentationPhase.DiceContributions).SelectMany(e=>e.TargetDieIds.Select(id=>new{Id=id,Event=e})).GroupBy(x=>x.Id))
                {
                    if(!lockedSlotRects07.TryGetValue(group.Key,out var slot)||!dieCenters.TryGetValue(group.Key,out var center))continue;
                    int index=order==null?-1:order.IndexOf(group.Key);bool isSealed=sealedDice!=null&&index>=0&&index<sealedDice.Length&&sealedDice[index];
                    var last=group.Last().Event;string value=isSealed?"封印":"+"+DisplayFraction07(last.AfterValue??last.Operand??"0");
                    // The ticket pops from its centre (up to Play11Pop's 1.12): it stays inside its slot at the peak too.
                    float w=Mathf.Clamp(PreferredWidth11(value,22)+24,64,Mathf.Max(64,(slot.width-6)/1.12f));
                    float tx=Mathf.Clamp(center.x-w*.5f,slot.x+2+w*.06f,slot.xMax-2-w*1.06f);
                    var ticket=Surface11(layer,"DieTicket11_"+group.Key,tx,slot.y+4,w,32,"ui_chip_formula",isSealed?UiKit.Danger:UiKit.Gold);
                    ticket.pivot=new Vector2(.5f,.5f);ticket.anchoredPosition=new Vector2(tx+w*.5f,-(slot.y+4+16));
                    var box=ChipText11(ticket);
                    NoWrap11(UiKit.Text(ticket,"Value",value,box.x,box.y,box.width,box.height,22,LabelOn11(ticket),TextAlignmentOptions.Center));
                    UiKit.Component<Play11Pop>(ticket.gameObject).Play(n++*.04f);
                }
            }
            foreach(string id in beat.Events.Where(e=>e.IsScoring&&e.CountsForChain).SelectMany(e=>e.SourceEmitterIds).Distinct(StringComparer.Ordinal))
                CardBadge11(layer,id,true);
            if(beat.Phase==PresentationPhase.FinalScore)TopGain11(layer);
            // The gain chip has been read by the time the post-score changes start; its slot then carries a gold change.
            if(beat.Phase>=PresentationPhase.PostScore){var gain=layer.Find("TopGain11");if(gain!=null)gain.gameObject.SetActive(false);}
        }
        /// <summary>The badge of a card that took part in this score: "+6×4", "×1.3"; the card lifts once as it appears.</summary>
        private void CardBadge11(Transform layer,string emitterId,bool animate)
        {
            if(cardBadges11.ContainsKey(emitterId)||!controllerRects.TryGetValue(emitterId,out var card)||card==null||!card.gameObject.activeInHierarchy)return;
            if(!TryCardBounds07(emitterId,out var bounds))return;
            string text=CardContribution11(emitterId);if(string.IsNullOrEmpty(text))return;
            float w=Mathf.Clamp(PreferredWidth11(text,20)+22,58,Mathf.Max(58,bounds.width-8)),h=32;
            float top=BadgeTop118(card,bounds,w,h);
            var badge=Surface11(layer,"CardBadge11_"+emitterId,bounds.xMax-w-4,top,w,h,"ui_chip_formula",UiKit.Reward);
            // Pinned at its top-right corner: the pop grows it into the card, never past the card's edge.
            badge.pivot=new Vector2(1,1);badge.anchoredPosition=new Vector2(bounds.xMax-4,-top);
            var box=ChipText11(badge);
            NoWrap11(UiKit.Text(badge,"Value",text,box.x,box.y,box.width,box.height,20,LabelOn11(badge),TextAlignmentOptions.Center));
            cardBadges11[emitterId]=badge;
            if(animate)
            {
                UiKit.Component<Play11Pop>(badge.gameObject).Play(0);
                if(!reduced&&presentationPlayer07!=null&&presentationPlayer07.Sequence?.Options.ReducedMotion==false)
                    cardLifts11.Add(new CardLift11{card=card,rest=card.anchoredPosition,startMs=presentationPlayer07.Clock.ElapsedMilliseconds});
            }
        }
        /// <summary>V1.1.8 (E6): where a badge at the card's right edge covers the least of what the card says: under the name (over
        /// the picture's corner), at the top, or at the foot.</summary>
        private float BadgeTop118(RectTransform card,Rect bounds,float w,float h)
        {
            var words=new List<Rect>();float under=bounds.yMin+2;
            foreach(var label in card.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if(string.IsNullOrWhiteSpace(label.text)||!GlyphBox11(label,out var ink))continue;
                var r=label.rectTransform.rect;
                Vector2 a=main.InverseTransformPoint(label.transform.TransformPoint(new Vector3(r.xMin+ink.xMin,r.yMax-ink.yMin))),b=main.InverseTransformPoint(label.transform.TransformPoint(new Vector3(r.xMin+ink.xMax,r.yMax-ink.yMax)));
                words.Add(Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(-a.y,-b.y),Mathf.Max(a.x,b.x),Mathf.Max(-a.y,-b.y)));
                if(label.name=="Name")under=words[words.Count-1].yMax+4;
            }
            float best=bounds.yMin+2,least=float.MaxValue;
            foreach(float y in new[]{under,bounds.yMin+2,bounds.yMax-h-2})
            {
                float top=Mathf.Clamp(y,bounds.yMin+2,bounds.yMax-h-2);var badge=new Rect(bounds.xMax-w-4,top,w,h);
                float covered=words.Sum(r=>Mathf.Max(0,Mathf.Min(r.xMax,badge.xMax)-Mathf.Max(r.xMin,badge.xMin))*Mathf.Max(0,Mathf.Min(r.yMax,badge.yMax)-Mathf.Max(r.yMin,badge.yMin)));
                if(covered<least-1){least=covered;best=top;}
            }
            return best;
        }
        /// <summary>Everything a card did to this score, summed per operation: "+6×4" (four +6), "+20", "×1.3".</summary>
        private string CardContribution11(string emitterId)
        {
            if(receipt07==null)return null;
            var events=receipt07.Events.Where(e=>e.IsScoring&&e.CountsForChain&&e.SourceEmitterIds.Contains(emitterId)&&!string.IsNullOrEmpty(e.Operand)).ToArray();
            // v1.1.1 (W7a): a bonus of the additive zone (the card's own or its score enchantment's) is not a base add:
            // it reads "加成+1.5" and is never summed with base points.
            bool Bonus(PresentationEvent e)=>e.EffectFamily=="controller_additive"||e.EffectFamily=="enchantment_additive";
            var adds=events.Where(e=>e.Operation=="+"&&!Bonus(e)).Select(e=>ExactFraction.Parse(e.Operand)).ToArray();
            var bonuses=events.Where(e=>e.Operation=="+"&&Bonus(e)).Select(e=>ExactFraction.Parse(e.Operand)).ToArray();
            var muls=events.Where(e=>e.Operation=="×").Select(e=>ExactFraction.Parse(e.Operand)).ToArray();
            if(muls.Length>0)
            {
                BigInteger num=1,den=1;foreach(var m in muls){num*=m.Numerator;den*=m.Denominator;}
                return PlayerNumberFormat.Times(num,den,ChipDigits07);
            }
            string bonus=null;
            if(bonuses.Length>0)
            {
                BigInteger num=0,den=1;foreach(var a in bonuses){num=num*a.Denominator+a.Numerator*den;den*=a.Denominator;}
                bonus="加成+"+PlayerNumberFormat.Ratio(num,den,6);
            }
            if(adds.Length>0)
            {
                bool same=adds.All(a=>a.Numerator==adds[0].Numerator&&a.Denominator==adds[0].Denominator);
                if(same&&adds.Length>1)return "+"+PlayerNumberFormat.Ratio(adds[0].Numerator,adds[0].Denominator,6)+"×"+adds.Length+(bonus==null?"":" "+bonus);
                BigInteger num=0,den=1;foreach(var a in adds){num=num*a.Denominator+a.Numerator*den;den*=a.Denominator;}
                return "+"+PlayerNumberFormat.Ratio(num,den,6)+(bonus==null?"":" "+bonus);
            }
            if(bonus!=null)return bonus;
            var other=receipt07.Events.FirstOrDefault(e=>e.IsScoring&&e.SourceEmitterIds.Contains(emitterId));
            return other==null?null:"✓";
        }
        /// <summary>After the presentation the badges stay on the cards that scored, until the next throw or lock.</summary>
        private void StableCardBadges11()
        {
            if(receipt07==null)return;var layer=Score11Layer();
            foreach(string id in receipt07.ScoringEmitterIds){CardBadge11(layer,id,false);if(cardBadges11.ContainsKey(id))stableSourceMarks07++;}
        }
        private void TopGain11(Transform layer)
        {
            if(topScoreFrame11==null||receipt07==null)return;
            var corners=new Vector3[4];topScoreFrame11.GetWorldCorners(corners);var a=ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null,corners[1]));var b=ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null,corners[3]));
            string text="+"+CompactScore(receipt07.ScoreDecimal);float w=Mathf.Clamp(PreferredWidth11(text,24)+28,90,260);
            var gain=Surface11(layer,"TopGain11",b.x+12,a.y+8,w,44,"ui_chip_formula",UiKit.Reward);
            var box=ChipText11(gain);
            NoWrap11(UiKit.Text(gain,"Value",text,box.x,box.y,box.width,box.height,24,LabelOn11(gain),TextAlignmentOptions.Center));
            UiKit.Component<Play11Pop>(gain.gameObject).Play(0);
        }
        /// <summary>Per frame while scoring: card lifts, the total counting up, the top-bar score rolling in.</summary>
        private void TickScore11()
        {
            if(!IsPresenting07)return;
            double now=presentationPlayer07.Clock.ElapsedMilliseconds;
            for(int i=cardLifts11.Count-1;i>=0;i--)
            {
                var lift=cardLifts11[i];if(lift.card==null){cardLifts11.RemoveAt(i);continue;}
                float t=(float)(now-lift.startMs)/280f;
                float offset=t>=1?0:10*Mathf.Sin(Mathf.Clamp01(t)*Mathf.PI);
                lift.card.anchoredPosition=lift.rest+Vector2.up*offset;
                if(t>=1){lift.card.anchoredPosition=lift.rest;cardLifts11.RemoveAt(i);}
            }
            if(beat07?.Phase==PresentationPhase.FinalScore)
            {
                if(receiptNumber07!=null){string counted=CompactScore(CountedScore11());if(receiptNumber07.text!=counted)receiptNumber07.text=counted;}
                if(topScore11!=null)
                {
                    string rolled=RolledStageScore11(),shown=CompactScore(rolled);
                    if(topScore11.text!=shown)
                    {
                        topScore11.text=shown;
                        // The settle panel's gap counts down with the rolling total; the moment the total reaches the target the
                        // panel turns to the end-now rewards (it never reads "离目标还差 0").
                        var gapText=main.Find("GoalGap11");
                        if(gapText!=null&&gapText.gameObject.activeSelf)
                        {
                            var g=ExactScoreMath.Parse(ViewState.stage.target)-ExactScoreMath.Parse(rolled);
                            // v1.1.2 (独木桥): the panel keeps asking for the whole target while the total rolls in.
                            if(g.Sign<=0)DrawSettle11();else if(!BestHandOnlyIn112(ViewState))gapText.GetComponent<TextMeshProUGUI>().text=CompactScore(g.ToString());
                        }
                        var fill=topScoreFrame11?.Find("StageProgress072/Fill");var ease=fill!=null?fill.GetComponent<Art072ProgressEase>():null;
                        if(ease!=null){BigIntegerRatio11(rolled,ViewState.stage.target,out float ratio);var track=(RectTransform)fill.parent;float height=track.rect.height,width=ratio<=0?0:Mathf.Max(height,track.rect.width*Mathf.Clamp01(ratio));ease.Configure(ViewState.runId+"|"+ViewState.stage.stageId,width,height);ShineScoreBar118(track,ViewState.runId+"|"+ViewState.stage.stageId,ratio>=1);}
                    }
                }
            }
        }
    }

    /// <summary>V1.1: a one-shot pop (scale 0.7 to 1.12 to 1) for a value that has just appeared. Decorative; rests at once under reduced motion.</summary>
    public sealed class Play11Pop:MonoBehaviour
    {
        public const float Duration=.2f;
        private float started=-1,delay;
        public bool Playing=>started>=0;
        public void Play(float wait)
        {
            if(UiKit.ReducedMotion){started=-1;transform.localScale=Vector3.one;return;}
            delay=Mathf.Max(0,wait);started=Time.unscaledTime;Apply();
        }
        private void LateUpdate(){if(started>=0)Apply();}
        private void Apply()
        {
            float t=(Time.unscaledTime-started-delay)/Duration;float scale;
            if(t<0)scale=.7f;else if(t>=1){scale=1;started=-1;}
            else scale=t<.6f?Mathf.Lerp(.7f,1.12f,t/.6f):Mathf.Lerp(1.12f,1f,(t-.6f)/.4f);
            transform.localScale=new Vector3(scale,scale,1);
        }
        private void OnDisable(){started=-1;transform.localScale=Vector3.one;}
    }
}
