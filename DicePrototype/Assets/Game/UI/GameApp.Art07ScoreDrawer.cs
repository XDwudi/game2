using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        // Primary S07 surface; all calculations come from the supplied frozen
        // snapshot/breakdown. The wide original reader is an explicit second view.
        /// <summary>The bonus line of the score drawer shows up to this many entries unfolded; more start folded.</summary>
        public const int BonusEntriesShown111=4;
        // The hand whose bonus entries the player opened (view state only; another hand starts folded again).
        private string bonusExpandedHand111;
        private void ShowBreakdown(SubmissionSnapshot snapshot,ScoreBreakdown b)
        {
            if(snapshot==null||b==null)return;
            // Cover the complete roll-count caption when the drawer opens, including its top ink.
            float y=384,h=536,x=ClearLeadingGlyphs114(496,y,y+h),w=1816-x;
            var p=Art07Modal("得分明细",x,y,w,h);
            // Art07Modal already starts the 160ms fade; set its original-spec
            // close time without restarting it, then unfold from the score edge.
            FadeModal07(p,false,.16f,.10f);
            UiKit.Component<Art07ScoreDrawerMotion>(p.gameObject).Begin(.16f,reduced);
            var trace=ScoreExplanation.Build(snapshot,b,Config);
            bool historical=ViewState.lastSubmission!=null&&snapshot.handId==ViewState.lastSubmission.snapshot.handId;
            string effects=ScoreEffects16(snapshot,historical);
            var list=UiKit.Scroll(p,"ScoreDrawerTable",24,96,w-48,h-184,h-184);
            float contentWidth=list.rect.width-16,cursor=6,viewportHeight=h-184,lastCompleteRow=0;
            var formula=UiKit.Text(list,"Formula",ScoreFormula07(b),8,cursor,contentWidth,80,29,UiKit.Gold);
            FitExact116(formula,ScoreFormula07(b,true)); // v1.1.6 (W7d, Q12): every digit while each number fits one line
            formula.textWrappingMode=TextWrappingModes.Normal;cursor+=FitHeight(formula,80)+20;
            const float gap=16;float sourceWidth=(contentWidth-gap*2)*.28f,calculationWidth=(contentWidth-gap*2)*.43f;
            float resultWidth=contentWidth-gap*2-sourceWidth-calculationWidth;
            float calculationX=sourceWidth+gap,resultX=calculationX+calculationWidth+gap;
            float headingHeight=48;
            UiKit.Text(list,"SourceColumnTitle","来源",8,cursor,sourceWidth,headingHeight,24,UiKit.Paper);
            UiKit.Text(list,"CalculationColumnTitle","计算式",8+calculationX,cursor,calculationWidth,headingHeight,24,UiKit.Paper);
            UiKit.Text(list,"ResultColumnTitle","结果",8+resultX,cursor,resultWidth,headingHeight,24,UiKit.Paper);
            cursor+=headingHeight+8;
            void Row(string id,string source,string calculation,string result,float font,Color sourceColor,string calculationCompact=null,string resultCompact=null)
            {
                font=UiKit.ReadableSize114(font,19);
                var row=UiKit.Rect(list,"ScoreRow_"+id,8,cursor,contentWidth,1);
                var a=UiKit.Text(row,"Source",source,0,0,sourceWidth,48,font,sourceColor);
                var c=UiKit.Text(row,"Calculation",calculation,calculationX,0,calculationWidth,48,font,UiKit.Muted);
                var r=UiKit.Text(row,"Result",result,resultX,0,resultWidth,48,font,UiKit.Gold);
                foreach(var cell in new[]{a,c,r}){cell.textWrappingMode=TextWrappingModes.Normal;cell.overflowMode=TextOverflowModes.Overflow;cell.enableAutoSizing=false;}
                // v1.1.6 (W7d, Q12): a column keeps every digit while each number fits it on one line, else the Q12 text.
                FitExact116(c,calculationCompact);FitExact116(r,resultCompact);
                float height=Math.Max(FitHeight(a,48),Math.Max(FitHeight(c,48),FitHeight(r,48)))+12;
                row.sizeDelta=new Vector2(contentWidth,height);
                UiKit.Box(row,"Rule",0,height-2,contentWidth,UiKit.Hairline115,UiKit.PanelLight);
                cursor+=height+8;
                if(cursor<=viewportHeight)lastCompleteRow=cursor;
            }
            for(int i=0;i<snapshot.dice.Length;i++)
            {
                var die=snapshot.dice[i];var face=die.permanentFacesCopy.Single(f=>f.faceId==die.faceId);
                // v1.1 (W09): "骰子 1 的第 3 面" instead of D001 / F03; colours without the R/B letters.
                Row("Die"+i,(i+1)+". "+DieFaceName11(die.dieId,die.faceId),
                    DiceLayers16(face,die.currentPip,die.currentColor,b.effectivePips[i],b.effectiveColors[i])+"\n六面合计 "+die.permanentSixFaceSum,
                    ScoreContribution16(b,i),25,UiKit.Paper);
                for(int j=0;j<trace.dice[i].steps.Length;j++)
                {
                    var step=trace.dice[i].steps[j];Row("Die"+i+"Step"+j,ScoreStepSource07(step,snapshot,b),ScoreStepCalculation07(step,snapshot),ScoreValue07(step.after),23,UiKit.Paper,ScoreStepCalculation07(step,snapshot,true),ScoreValue07(step.after,true));
                }
            }
            var title=UiKit.Text(list,"DrawerGlobalTitle","整手计算",8,cursor,contentWidth,48,28,UiKit.Gold);cursor+=FitHeight(title,48)+10;
            for(int i=0;i<trace.global.Length;i++)
            {
                var step=trace.global[i];Row("Global"+i,ScoreStepSource07(step,snapshot,b),ScoreStepCalculation07(step,snapshot),ScoreValue07(step.after),25,UiKit.Paper,ScoreStepCalculation07(step,snapshot,true),ScoreValue07(step.after,true));
                // v1.1.1 (RULES_DELTA 13): the bonus line is opened into its entries - every source and its amount, with
                // the running total A on the right; the line itself stays "×1" when there is no bonus.
                if(step.kind!="additive"||step.entries==null)continue;
                // v1.1.1 (W7b): with more than BonusEntriesShown111 entries the line starts folded; a button under it opens
                // and folds them for this hand. The line itself (the total and "×(1 + A)") is always there, and 逐步明细
                // always lists every entry.
                bool many=step.entries.Length>BonusEntriesShown111,open=!many||bonusExpandedHand111==snapshot.handId;
                if(many)
                {
                    string label=(open?"收起加成的 ":"展开加成的 ")+step.entries.Length+" 项";
                    // W9a fix: the drawer's labels keep their real size (no auto-sizing, never truncated), so the button is as
                    // wide as its word needs (at 150 % more than the 420 units it had), within the drawer.
                    // Its line is about 1.5 times the font tall, so the button grows with enlarged text too (49 units of label
                    // height clipped a 150 % line).
                    float toggleW=Mathf.Min(contentWidth-24,Mathf.Max(420,Mathf.Ceil(PreferredWidth11(label,23))+16+32));
                    float toggleH=Mathf.Max(56,Mathf.Ceil(23*1.5f)+11);
                    var toggle=UiKit.Button(list,"BonusToggle111",label,8+24,cursor,toggleW,toggleH,()=>
                    {
                        bonusExpandedHand111=open?null:snapshot.handId;
                        ShowBreakdown(snapshot,b);
                    });
                    var toggleLabel=toggle.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    if(toggleLabel!=null){toggleLabel.enableAutoSizing=false;toggleLabel.fontSize=23;toggleLabel.textWrappingMode=TextWrappingModes.NoWrap;toggleLabel.overflowMode=TextOverflowModes.Overflow;}
                    cursor+=toggleH+8;
                }
                if(!open)continue;
                long running=0;
                for(int j=0;j<step.entries.Length;j++)
                {
                    var entry=step.entries[j];long before=running;running+=entry.amount100;
                    Row("Global"+i+"Bonus"+j,"　"+BonusSource111(entry,snapshot),"加成 "+PlayerNumberFormat.Ratio(before,100)+" + "+PlayerNumberFormat.Ratio(entry.amount100,100),"加成 "+PlayerNumberFormat.Ratio(running,100),23,UiKit.Muted);
                }
            }
            string triggered=b.triggeredControllerIds.Length==0?"没有卡牌生效":string.Join(" · ",b.triggeredControllerIds.Select(NameOf));
            var footer=UiKit.Text(list,"Triggered",triggered+"\n复制、染色等永久效果在计分后才发生，不影响这一手的分数。"+(effects.Length>0?(historical?"\n\n计分后发生了：\n":"\n\n提交后会发生：\n")+effects:""),8,cursor+12,contentWidth,260,25,UiKit.Teal);
            list.sizeDelta=new Vector2(list.sizeDelta.x,cursor+FitHeight(footer,260)+36);
            if(lastCompleteRow>=viewportHeight*.6f && list.sizeDelta.y>viewportHeight)
            {
                // Open at a complete row boundary. The full table remains available via the scroll bar.
                var viewport=(RectTransform)list.parent;
                var scroll=(RectTransform)viewport.parent;
                var track=(RectTransform)scroll.Find("ScrollTrack");
                scroll.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,lastCompleteRow);
                viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,lastCompleteRow);
                track.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,lastCompleteRow-8);
            }
            float bw=(w-48-36)/4,by=h-76;
            // v1.1 (W09): the copied formula is the decimal readout ("≈" where rounded), so the label no longer says "精确".
            UiKit.Button(p,"CopyExactScore","复制公式",24,by,bw,64,()=>
            {
                GUIUtility.systemCopyBuffer=ScoreFormula07(b);
                var label=p.Find("CopyExactScore")?.GetComponentInChildren<TextMeshProUGUI>();if(label!=null)label.text="已复制";
            });
            UiKit.Button(p,"FullScoreDetails","逐步明细",24+bw+12,by,bw,64,()=>ShowBreakdownComplete07(snapshot,b));
            if(historical&&HasCommittedPresentationDetails07(snapshot.handId))UiKit.Button(p,"ReplayReceipt","重播动画",24+2*(bw+12),by,bw,64,()=>{CloseModal();ReplayLastPresentation07();},!IsBusy);
            if(historical&&HasCommittedPresentationDetails07(snapshot.handId))UiKit.Button(p,"ReceiptEffectsDetails","计分记录",24+3*(bw+12),by,bw,64,ShowCommittedPresentationDetails07,!IsBusy);
        }
        // W16b: only exact identity factors are omitted. The copied and visible formula use the same frozen score.
        private string ScoreFormula07(ScoreBreakdown b,bool compact=false)
        {
            // v1.1.1 (W7a): the factors are ScoreFactors111's (base, hand, red group, the bonus line 1 + A, cards, item,
            // boss), so what is written multiplies to the score before the floor.
            // v1.1.6 (W7d, Q12): compact is the Q12 text, for a box in which a number with every digit does not fit one line.
            int digits=compact?PlayerNumberFormat.FullDigits:PlayerNumberFormat.Unlimited;
            var formula = new System.Text.StringBuilder();
            foreach (var f in DiceCraft.Presentation.ScoreFactors111.List(b, true))
            {
                if (f.Key == "base") { formula.Append("基础 ").Append(PlayerNumberFormat.Exact(b.baseTotal??"0",digits)); continue; }
                formula.Append(" × ").Append(FactorLabel111(f)).Append(" ").Append(PlayerNumberFormat.Ratio(f.Numerator, f.Denominator, digits));
            }
            return formula.Append("\n= ").Append(PlayerNumberFormat.Exact(b.score??"0",digits)).Append("（最后去掉小数）").ToString();
        }

        private static string DiceLayers16(FaceState face,int rolled,string rolledColor,int? scored,string scoredColor)
        {
            bool differs=face.permanentPip!=rolled || face.baseColor!=rolledColor ||
                (scored.HasValue && (scored.Value!=rolled || scoredColor!=rolledColor));
            if (!differs) return "点数 "+rolled+" · "+ColorName07(rolledColor);
            string layer(int value,string color)=>value+" 点"+ColorName07(color)+"色";
            return "骰面原本 "+layer(face.permanentPip,face.baseColor)+" · 这次掷出 "+layer(rolled,rolledColor)+
                (scored.HasValue?" · 计分按 "+layer(scored.Value,scoredColor):"");
        }

        private string ScoreEffects16(SubmissionSnapshot snapshot,bool historical)
        {
            // p1.1.1 (W7a): a cultivation card's count is one line per card, after the lines of the faces it changed.
            string Lines(IEnumerable<EffectRecord> effects)=>string.Join("\n",effects.Where(e=>e.kind!="FaceCultivated").Select(effect=>EffectText(effect,snapshot)).Concat(CultivationSummary111(effects,snapshot)));
            if(!historical)return Lines(Session.PreviewSubmissionEffects());
            var receipt=ViewState.processedReceipts.LastOrDefault(r=>r.command?.kind==CommandKind.Submit && r.submission?.snapshot?.handId==snapshot.handId);
            return receipt?.effects==null?"":Lines(receipt.effects);
        }

        private static string ScoreContribution16(ScoreBreakdown score,int index)
            =>score.sealedDice!=null && index<score.sealedDice.Length && score.sealedDice[index]
                ?"被封印：计 0":"这颗骰子计 "+score.pipContributions[index]+" 分";
        /// <summary>An exact step value as a decimal with every digit kept (no abbreviation and no markup in the breakdown).</summary>
        // v1.1.6 (W7d, Q12): compact is the Q12 text, used where the exact number does not fit its box.
        private static string ScoreValue07(string exact,bool compact=false)=>PlayerNumberFormat.Exact(exact,compact?PlayerNumberFormat.FullDigits:PlayerNumberFormat.Unlimited);
        /// <summary>The calculation column of a step; v1.1.2 (W7 U8): "（减半）" after an operand BaseAddHalf or MultiplierHalf halved.</summary>
        private static string ScoreStepCalculation07(ScoreStep step,SubmissionSnapshot snapshot=null,bool compact=false)=>step.operation=="floor"?ScoreValue07(step.before,compact)+" → 去掉小数":ScoreValue07(step.before,compact)+" "+step.operation+" "+ScoreValue07(step.operand,compact)+(HalvedStep112(step,snapshot)?HalvedMark112:"");
    }
}
