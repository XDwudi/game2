using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8 (docs/specs/v118/DEEP_PAGES.md 3): the handbook. Five pages: the hands with one of them large; the two colours and
    // the red group; how a hand is scored, as one line of factors; the kinds of dice; merging, unique cards and the starting
    // sets. A rule is here once, and a card's own rules are on the card.
    public sealed partial class GameApp
    {
        private enum HandbookPage118{Hands,Colors,Rules,Dice,Cards}
        private HandbookPage118 handbookPage118;
        private static readonly (HandbookPage118 page,string button,string caption)[] HandbookTabs118=
        {
            (HandbookPage118.Hands,"HandbookHands","牌型"),(HandbookPage118.Colors,"HandbookColors","颜色与红组"),
            (HandbookPage118.Rules,"HandbookRules09","得分与规则"),(HandbookPage118.Dice,"HandbookDice118","骰子"),
            (HandbookPage118.Cards,"HandbookStars116",CardFaceView116.HandbookTab),
        };
        private void OpenHandbook118(HandbookPage118 page){handbookPage118=page;ShowHandbook();}
        /// <summary>The kinds of dice, from the page of your dice.</summary>
        public void ShowDiceStyleLegend073()=>OpenHandbook118(HandbookPage118.Dice);

        public void ShowHandbook()
        {
            if(Config==null||IsBusy||IsControllerDragging||Session?.HasPendingSave==true)return;
            var p=Art07Modal("手册",208,96,1504,888,"handbook16");
            UiKit.Button(p,"Tutorial","练习模式",688,12,352,60,()=>{CloseModal();BeginTutorial();});
            UiKit.Button(p,"ReviewGuide","重看教程",1056,12,336,60,ShowGuide07);
            const float gap=12;float width=(1456-(HandbookTabs118.Length-1)*gap)/HandbookTabs118.Length;
            for(int i=0;i<HandbookTabs118.Length;i++)
            {
                var tab=HandbookTabs118[i];bool here=tab.page==handbookPage118;
                var button=UiKit.FlatButton(p,tab.button,tab.caption,24+i*(width+gap),76,width,60,()=>OpenHandbook118(tab.page),true,here);
                if(here)button.transform.Find("Label").GetComponent<TextMeshProUGUI>().color=CueOn11((Image)button.targetGraphic,UiKit.Gold);
            }
            var paper=UiKit.PaperFrame(p,"HandbookPaper",16,140,1472,732,UiKit.Paper);
            // The page inside the paper's drawn frame, which is thicker in some styles.
            var frame=FrameInsets11(paper.GetComponent<Image>());
            float x0=16+Mathf.Max(18,frame.x+8),x1=1488-Mathf.Max(18,frame.z+8),y0=140+Mathf.Max(16,frame.w+6),y1=872-Mathf.Max(16,frame.y+6);
            var area=new Rect(x0,y0,x1-x0,y1-y0);
            switch(handbookPage118)
            {
                case HandbookPage118.Hands:DrawHandbookHands118(p,paper,area);break;
                case HandbookPage118.Colors:DrawHandbookColors118(p,paper,area);break;
                case HandbookPage118.Rules:DrawHandbookRules118(p,paper,area);break;
                case HandbookPage118.Dice:DrawDiceStyles118(p,area);break;
                default:DrawHandbookCards118(p,area);break;
            }
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>Every hand and colour as this run has them; the start values from the main menu.</summary>
        private HandbookRow[] HandbookRows118()
        {
            var s=ViewState;
            int capacity=s==null?Config.initialSubmitCapacity:s.stage.started&&s.phase!="Shop"?s.stage.capacity:Session.EffectiveCapacity;
            return HandbookRules.Build(Config,s?.handLevels??new List<HandLevel>(),s?.colorLevels??new List<HandLevel>(),
                s?.controllers??new List<ControllerInstance>(),capacity,s?.dice.Count(d=>d.lifetime=="permanent")??Config.initialDiceCount,
                s?.dice.Count??Config.initialDiceCount,s==null?null:ViewBindings,s?.isDebug??false,s?.trait,HighestPip117);
        }

        // ---------------------------------------------------------------- 牌型
        private void DrawHandbookHands118(Transform p,RectTransform paper,Rect area)
        {
            // From the easy hands to the hard ones (V1.1.8 D6).
            var rows=HandbookRows118().Where(r=>r.category=="hand").OrderBy(r=>r.handId=="scatter"?0:Config.Hand(r.handId).structuralPriority).ToArray();
            var preview=Session?.PreviewSelectionRange()?.minimum;
            const float gap=8,detail=500;const int lines=7;
            float listW=area.width-detail-16,columnW=(listW-gap)/2,height=Mathf.Floor((area.height-(lines-1)*gap)/lines);
            var list=UiKit.Scroll(p,"HandbookScroll",area.x,area.y,listW,area.height,area.height);
            bool Primary(HandbookRow r)=>preview!=null&&(preview.primaryHandId==r.handId||r.handId=="scatter"&&(preview.primaryHandId=="none"||preview.primaryHandId=="scatter"));
            // The page opens on the hand of the dice chosen now, else on the easiest one.
            var selected=rows.FirstOrDefault(r=>r.handId==art07HandSelection)??rows.FirstOrDefault(Primary)??rows[Mathf.Min(1,rows.Length-1)];
            for(int i=0;i<rows.Length;i++)
            {
                var r=rows[i];
                var row=UiKit.FlatButton(list,"HandbookRow_"+r.handId,"",i/lines*(columnW+gap),i%lines*(height+gap),columnW,height,()=>{art07HandSelection=r.handId;ShowHandbook();});
                var back=(Image)row.targetGraphic;back.sprite=UiKit.Template("ui_frame_block");back.type=back.sprite!=null?Image.Type.Sliced:Image.Type.Simple;
                back.color=Tint118(.07f);
                if(r==selected)
                {
                    // The chosen row looks like a chosen cell of the upgrade pages; a full gold face would read as the page's main button.
                    UiKit.Box(row.transform,"SelectionWash118",3,3,columnW-6,height-6,new Color(UiKit.Gold.r,UiKit.Gold.g,UiKit.Gold.b,.16f)).GetComponent<Image>().raycastTarget=false;
                    UiKit.Outline(row.transform,"Selection118",0,0,columnW,height,UiKit.Gold,3);
                }
                bool chosen=preview!=null&&(preview.chosenGroupId==r.handId||r.handId=="straight"&&preview.straightMult100>0);
                if(Primary(r))UiKit.Box(row.transform,"Structure",4,10,4,height-20,UiKit.Teal);
                // A hand the dice or the tray cannot make now is printed pale; the panel says why.
                Color full=LabelOn11(back,UiKit.Ink),print=r.canForm||r==selected?full:PaperMuted071;
                float nameW=PreferredWidth11(r.displayName,24)*1.04f+4,x=16;
                PickerText114(row.transform,"Name",r.displayName,new Rect(x,6,Mathf.Min(nameW,210),36),24,print,true,true);x+=Mathf.Min(nameW,210)+8;
                if(r.level>0)
                {
                    string level=r.level+" 级";float w=PreferredWidth11(level,UiKit.ReadableSize114(19.5f))+6;
                    PickerText114(row.transform,"Level",level,new Rect(x,7,w,36),19.5f,print,singleLine:true);x+=w+6;
                }
                var times=PickerText114(row.transform,"Multiplier","×"+Factor(r.currentMult100),new Rect(columnW-130,6,116,40),28,print,true,true);times.alignment=TextAlignmentOptions.MidlineRight;
                if(chosen)
                {
                    var chip=Block118(row.transform,"ScoringHand",x,9,100,32,UiKit.Teal);
                    PickerText114(chip,"Label","本手计分",new Rect(4,0,92,32),19.5f,LabelOn11(chip,UiKit.Paper),singleLine:true).alignment=TextAlignmentOptions.Center;
                }
                var numbers=ExampleOf118(r);float tile=Mathf.Min(34,height-54);
                for(int n=0;n<numbers.Length;n++)Art07PipTile(row.transform,"Example"+n,numbers[n],r.canForm?UiKit.Ink:PaperMuted071,16+n*(tile+3),height-tile-9,tile);
                // v1.1.2 (RULES_DELTA 4.3): under LevelsDown / ZeroLevels a hand scores below its real level.
                string note=LevelsNote112(ViewModifier112,r.level);
                if(note!=null)
                {
                    float left=16+numbers.Length*(tile+3)+6;
                    PickerText114(row.transform,"LevelsNote112",note,new Rect(left,height-42,columnW-14-left,34),19.5f,CueOn11(back,UiKit.Boss),singleLine:true).alignment=TextAlignmentOptions.MidlineRight;
                }
            }
            DrawHandDetail118(p,selected,new Rect(area.x+listW+16,area.y,detail,area.height));
        }
        private void DrawHandDetail118(Transform p,HandbookRow row,Rect r)
        {
            var info=UiKit.PaperFrame(p,"HandbookDetail118",r.x,r.y,r.width,r.height,UiKit.Paper);
            var ink=LabelOn11(info,UiKit.Ink);const float pad=34;float w=r.width-2*pad;
            PickerText114(info,"HandTitle118",row.displayName,new Rect(pad,28,w,50),34,ink,true,true);
            Tiles118(info,"HandDice118",ExampleOf118(row),PipOf118(row),new Rect(pad,94,w,150),78,true);
            PickerText114(info,"HandValueTitle118","牌型倍率",new Rect(pad,262,w,34),21,ink,true);
            Steps118(info,row,new Rect(pad,302,w,88),false);
            string levels=LevelsNote112(ViewModifier112,row.level),reach=row.canForm?null:row.formReason+"。";
            int permanent=Config.Hand(row.handId).requirePermanentDice;
            var lines=new List<string>{row.condition+"。",HandNote118(row)};
            if(permanent>0)lines.Add("要有 "+permanent+" 颗永久骰才能升级，临时骰不算。");
            // Under a boss that cuts the levels the lit step is not what this stage pays: say the number it does pay.
            if(levels!=null)lines.Add(levels+"，牌型倍率 "+LevelValue118(row,ScoringLevel112(ViewModifier112,row.level))+"。");
            var words=UiKit.Text(info,"HandbookSelection","",pad,408,w,40,22,ink);words.paragraphSpacing=14;
            words.text=string.Join("\n",lines.Select(line=>WrapParagraph21(words,line,w-4)));float y=408+FitHeight(words,40)+6;
            if(reach!=null)
            {
                var why=UiKit.Text(info,"HandReach118","",pad,y,w,40,22,CueOn11(info,UiKit.Danger));why.fontStyle=FontStyles.Bold;
                why.text=WrapParagraph21(why,reach,w-8);FitHeight(why,40);
            }
        }

        // ---------------------------------------------------------------- 颜色与红组
        private void DrawHandbookColors118(Transform p,RectTransform paper,Rect area)
        {
            var list=UiKit.Scroll(p,"HandbookScroll",area.x,area.y,area.width,area.height,area.height);
            var rows=HandbookRows118().Where(r=>r.category=="color").ToArray();
            const float gap=16,cardH=326;float cardW=(area.width-gap)/2;
            for(int i=0;i<rows.Length;i++)
            {
                var r=rows[i];bool red=r.handId=="all_red";
                var card=UiKit.PaperFrame(list,"HandbookRow_"+r.handId,i*(cardW+gap),0,cardW,cardH,UiKit.Paper);
                var ink=LabelOn11(card,UiKit.Ink);const float pad=34;float w=cardW-2*pad;
                UiKit.Box(card,"ColorMark",18,34,6,cardH-68,red?UiKit.Red:UiKit.Blue);
                PickerText114(card,"Name",(red?"● ":"◆ ")+r.displayName,new Rect(pad,26,200,50),32,ink,true,true);
                Tiles118(card,"ColorDice118",ColourExample118,red?UiKit.Red:UiKit.Blue,new Rect(cardW-pad-190,24,190,56),56,true);
                var rule=UiKit.Text(card,"Rule",r.condition+"。"+HandNote118(r),pad,92,w,34,22,ink);
                rule.text=WrapParagraph21(rule,rule.text,w-4);float y=92+FitHeight(rule,34)+4;
                string levels=LevelsNote112(ViewModifier112,r.level);
                if(levels!=null)PickerText114(card,"LevelsNote112",levels,new Rect(pad+w-170,y+4,170,34),19.5f,CueOn11(card,UiKit.Boss),singleLine:true).alignment=TextAlignmentOptions.MidlineRight;
                if(!r.canForm)PickerText114(card,"Reach118",r.formReason,new Rect(pad,y+4,w-(levels==null?0:180),34),19.5f,CueOn11(card,UiKit.Danger),singleLine:true);
                else PickerText114(card,"Value","加到牌型倍率上",new Rect(pad,y+4,300,34),21,ink,true);
                Steps118(card,r,new Rect(pad,cardH-34-88,w,88),false);
            }
            float top=cardH+22;
            var title=PickerText114(list,"RedTitle","红组倍率",new Rect(8,top,260,46),30,UiKit.Ink,true,true);
            var redRule=UiKit.Text(list,"RedRule","",190,top,area.width-200,46,22,PaperMuted071,TextAlignmentOptions.MidlineLeft);
            redRule.text=WrapParagraph21(redRule,"点数相同的红骰越多，得分乘得越多。只看最多的一组，和全红、全蓝分开算。",area.width-210);
            DrawRedGroups118(list,new Rect(8,top+58,area.width-16,area.height-top-62));
        }
        /// <summary>The red group's multiplier by its size as columns from one ground; the sizes that multiply by one share the
        /// first column. A card that changes how the group is counted is named under it.</summary>
        private void DrawRedGroups118(Transform list,Rect r)
        {
            string held=ViewState==null?"":string.Join("　",new[]{"C24","C25"}.Where(id=>ViewSources.Any(s=>s.abilityId==id)).Select(id=>NameOf(id)+"："+ShortText11(id)));
            float notes=held.Length>0?34:0,foot=r.y+r.height-notes-36,room=foot-r.y-38;
            int first=0;while(first+1<Config.redRewards.Length&&Config.redRewards[first+1].factor100<=100)first++;
            int count=Config.redRewards.Length-first;float pitch=r.width/count,top=Config.redRewards.Max(x=>x.factor100);
            for(int i=0;i<count;i++)
            {
                var reward=Config.redRewards[first+i];float centre=r.x+(i+.5f)*pitch,h=room*reward.factor100/top;
                var group=UiKit.Rect(list,"RedReward"+(first+i),r.x+i*pitch,r.y,pitch,r.height-notes);
                UiKit.Box(group,"Column",pitch*.5f-48,foot-h-r.y,96,h,reward.factor100>100?UiKit.Red:Tint118(.3f));
                PickerText114(group,"Value","×"+Factor(reward.factor100),new Rect(0,foot-h-r.y-38,pitch,36),24,UiKit.Ink,true,true).alignment=TextAlignmentOptions.Center;
                PickerText114(group,"Count",(i==0&&first>0?"0~":"")+reward.count+" 颗",new Rect(0,foot-r.y+4,pitch,32),20,UiKit.Ink,singleLine:true).alignment=TextAlignmentOptions.Center;
            }
            UiKit.Box(list,"RedGround118",r.x,foot,r.width,2,Tint118(.62f));
            if(held.Length>0)PickerText114(list,"GroupingSources",held,new Rect(r.x,r.y+r.height-32,r.width,32),19.5f,UiKit.Ink,singleLine:true);
        }

        // ---------------------------------------------------------------- 得分与规则
        /// <summary>The factors of a score with one hand worked out: three red fours and a blue two, a card with +2 and one with ×1.5.
        /// The hand's and the red group's numbers are the configuration's.</summary>
        private (string name,string value,string note)[] ScoreFactors118()
        {
            const int points=14,red=3;const double bonus=2,card=1.5;
            double hand=Config.Hand("trips").baseMult100/100.0,group=Config.redRewards.First(r=>r.count==red).factor100/100.0;
            // The signs between the blocks are the multiplications.
            string Number(double value)=>PlayerNumberFormat.Ratio((long)Math.Round(value*100),100);
            return new[]
            {
                ("基础分",points.ToString(),"骰子点数相加，再加卡牌给的分"),
                ("牌型倍率",Number(hand),"三条；全红、全蓝也加在这里"),
                ("红组倍率",Number(group),red+" 颗同点的红骰"),
                ("加成",Number(1+bonus),"1 加上所有“加成 +X”"),
                ("得分倍率",Number(card),"每张“得分 ×N”各乘一次"),
                ("得分",Math.Floor(points*hand*group*(1+bonus)*card).ToString("0"),"最后去掉小数"),
            };
        }
        private string[][] HandbookRules118()
        {
            var set=Config.StartingSet(ViewState?.startingSetId);var risk=Config.stages.First(stage=>stage.riskEnabled);
            string chapter=ViewState?.endless==true?"查看本组":"查看本章",adviser=NameOf("O10");
            var rows=new List<string[]>
            {
                new[]{"加成","所有“加成 +X”先加在一起，再乘一次：+2、+1.5、+0.5 合计 4，得分就 ×5。写着“得分 ×N”的卡牌，每张各自再乘一次。"},
                new[]{"再计","再计 1 次，就是这颗骰子的分再加一遍，玻璃骰的 ×"+Config.glassContributionMultiplier+" 也一起算。可以叠加很多次；牌型、红组和黄金面的加成不变。"},
                new[]{"留池骰","留在骰池、没有提交的骰子。它们不计分，但有些卡牌会看它们的数量、点数和颜色。"},
                new[]{"没用完的投掷","提交时每剩 1 次投掷，基础分 +"+Config.bonusPerUnusedRoll+"。"},
                new[]{"成长","有些卡牌会越来越强。提交时涨的，从下一手开始算；掷骰、用道具时涨的，这一手就算。卖掉就没了；同名的卡牌各自成长。"},
                new[]{"每章三关",$"普通关、高压关、首领关各一。高压关可以接受挑战：目标 ×1.5，过关奖励从 {risk.normalReward} 变成 {risk.riskReward} 金币。"},
                new[]{"首领减益",$"首领关带一个减益，每章开始就定好，在商店的“{chapter}”里能看到。破咒符、替罪羊可以解除，贿赂首领可以重抽。过关后先选战利品，也可以整组换成 {Config.lootGoldValue} 金币。"},
                new[]{"封印","被封印的骰子不计分，仍算牌型、颜色、红组和位置。"},
                new[]{"失效的卡牌","技能、附魔和成长都暂停，也不能被模仿；仍占栏位，仍算一张卡牌。每手重新抽。"},
                new[]{"过关的金币",$"过关奖励，加上没用完的提交次数（每次 {Config.goldPerUnusedSubmission} 金币），再加利息：每存 {Config.interestDivisor} 金币得 1 金币，每关最多 {Config.maxInterestPrincipal/Config.interestDivisor} 金币，“{adviser}”和一些卡牌能提高。"},
                new[]{"卡牌栏位",$"开局 {set.initialControllerSlots} 个，最多 {set.maxOrdinaryControllerSlots} 个。带“不占栏位”附魔的卡牌不占，最左边的一张养成卡也不占。所有卡牌加起来最多 {Config.maxControllerInstances} 张。"},
                new[]{"养成卡","会永久改写骰面的卡牌。每改写 "+Config.cultivationFacesPerSaleBonus+" 个面，卖价 +1，最多 +"+Config.cultivationMaxSaleBonus+"。有这些："+string.Join("、",Config.controllers.Where(c=>c.isCultivation).Select(c=>c.displayName))+"。"},
                new[]{"权重","权重越高，越容易掷出这一面，最高 "+Config.maxFaceWeight+"。配重、镀金和一些卡牌会提高权重。\n"+WeightMarkHint114},
            };
            // The boss of this chapter (or of this endless group), with what to do about it on a line of its own.
            string modifier=null,loot=null;bool endless=ViewState?.endless==true;
            if(endless&&ViewState.stage!=null)
            {
                var boss=Session.CycleView().FirstOrDefault(v=>v.stageKind=="boss"&&!string.IsNullOrEmpty(v.modifierId));
                if(boss!=null){modifier=boss.modifierId;loot=boss.lootKind;}
            }
            else if(ViewState?.cycles!=null&&ViewState.stage!=null)
            {
                int cycle=Math.Min(ViewState.cycles.Count-1,(ViewState.stage.stageIndex+(ViewState.stage.settled?1:0))/3);
                if(cycle>=0){modifier=ViewState.cycles[cycle].modifierId;loot=ViewState.cycles[cycle].lootKind;}
            }
            if(modifier!=null)
                rows.Insert(0,new[]{(endless?"本组首领 · ":"本章首领 · ")+NameOf(modifier),
                    WithBossHint112(ShortText11(modifier)+(string.IsNullOrEmpty(loot)?"这是最后一个首领，打过就通关。":"战利品："+NameOf(loot)+"。"),modifier)});
            return rows.ToArray();
        }
        private void DrawHandbookRules118(Transform p,RectTransform paper,Rect area)
        {
            var list=UiKit.Scroll(p,"HandbookScroll",area.x,area.y,area.width,area.height,area.height);
            // The line of factors.
            const float sign=34,blockH=170;var factors=ScoreFactors118();float w=(area.width-16-(factors.Length-1)*sign)/factors.Length;
            for(int i=0;i<factors.Length;i++)
            {
                bool result=i==factors.Length-1;float x=i*(w+sign);
                var block=Block118(list,"ScoreFactor118_"+i,x,0,w,blockH,result?UiKit.Gold:Tint118(.09f));var ink=result?LabelOn11(block):LabelOn11(block,UiKit.Ink);
                PickerText114(block,"Name",factors[i].name,new Rect(6,10,w-12,34),23,ink,true,true).alignment=TextAlignmentOptions.Center;
                PickerText114(block,"Value",factors[i].value,new Rect(6,46,w-12,54),38,ink,true,true).alignment=TextAlignmentOptions.Center;
                var note=UiKit.Text(block,"Note","",10,102,w-20,60,19.5f,ink,TextAlignmentOptions.Top);note.text=WrapParagraph21(note,factors[i].note,w-24);
                if(i>0)PickerText114(list,"FactorSign118_"+i,result?"=":"×",new Rect(x-sign,56,sign,50),30,UiKit.Ink,true).alignment=TextAlignmentOptions.Center;
            }
            var example=PickerText114(list,"ScoreExample118","例：提交红 4、红 4、红 4、蓝 2，有一张“加成 +2”和一张“得分 ×1.5”的卡牌。",new Rect(8,blockH+8,area.width-24,36),20,PaperMuted071,singleLine:true);
            // The rules in two columns, each at the top of the shorter one.
            const float gap=16;float columnW=(area.width-16-gap)/2,top=blockH+58;var end=new[]{top,top};var rows=HandbookRules118();
            for(int i=0;i<rows.Length;i++)
            {
                int column=end[0]<=end[1]?0:1;float x=column*(columnW+gap),y=end[column];
                var card=Block118(list,"Rule09Card"+i,x,y,columnW,100,Tint118(.05f));
                var title=UiKit.Text(card,"Rule09Title"+i,rows[i][0],20,12,columnW-40,36,24,UiKit.Ink);title.fontStyle=FontStyles.Bold;
                float inside=12+FitHeight(title,36)+2;
                var body=UiKit.Text(card,"Rule09Body"+i,"",20,inside,columnW-40,40,21,LabelOn11(card,UiKit.Ink));
                body.text=WrapParagraph21(body,rows[i][1],columnW-44);inside+=FitHeight(body,40)+12;
                card.sizeDelta=new Vector2(columnW,inside);end[column]=y+inside+12;
            }
            list.sizeDelta=new Vector2(list.sizeDelta.x,Mathf.Max(area.height,Mathf.Max(end[0],end[1])+4));
        }

        // ---------------------------------------------------------------- 骰子
        private static readonly string[] StyleNames073={"普通","光滑","粗糙","黄金","玻璃","多种叠加","临时","锁定"};
        /// <summary>One real die for every finish side by side. The sample dice are throwaway copies; nothing touches a run.</summary>
        private void DrawDiceStyles118(Transform p,Rect area)
        {
            string[] notes=
            {
                "没有特别的效果。",ShortText11("U01"),ShortText11("U02"),ShortText11("U06"),
                ShortText11("U05"),"黄金、光滑和玻璃可以叠在同一颗骰子上。","只在本关有，过关就消失，不占永久骰的数量。","已经锁进提交栏，这一手不再掷。"
            };
            const float gap=12;float w=(area.width-3*gap)/4,h=(area.height-gap)/2;
            for(int i=0;i<8;i++)
            {
                var die=DiceFactory.CreateStandard(Config,i+1);die.dieId="STYLE"+i;
                if(i==5)
                {
                    // Front F01 shows gold and glaze together. At rest a neighbouring glazed glass face
                    // and a plain glass face remain visible. Gold and texture are per-face, glass per die.
                    foreach(var face in die.faces)
                    {
                        face.isGold=face.faceId=="F01";
                        face.texture=face.isGold||face.faceId=="F02"||face.faceId=="F05"?"smooth":"none";
                    }
                }
                else
                {
                    if(i==1)foreach(var f in die.faces)f.texture="smooth";
                    if(i==3)foreach(var f in die.faces)f.isGold=true;
                }
                if(i==2)foreach(var f in die.faces)f.texture="rough";
                if(i==4||i==5)die.isGlass=true;
                if(i==6)die.lifetime="stage_temporary";
                var cell=UiKit.Box(p,"StyleCell"+i,area.x+i%4*(w+gap),area.y+i/4*(h+gap),w,h,Color.white);var back=cell.GetComponent<Image>();
                // V1.1 (W20X): a theme's section tint, as on the shop's sections; untinted when it sets none.
                back.sprite=UiKit.Template("ui_section_panel");back.type=back.sprite!=null?Image.Type.Sliced:Image.Type.Simple;back.color=back.sprite!=null?UiKit.Section(Color.white):UiKit.Background;
                DieShadow073(cell,"Shadow",w*.5f,194,170);
                if(i==7)
                {
                    var tray=UiKit.Box(cell,"Tray",(w-266)*.5f,190,266,34,Color.white).GetComponent<Image>();tray.sprite=UiKit.Template("ui_tray_front");tray.type=tray.sprite!=null?Image.Type.Sliced:Image.Type.Simple;
                    float numberSize=UiKit.ReadableSize114(17,18),numberH=Mathf.Max(34,Line11(numberSize));
                    UiKit.Text(tray.transform,"Number","1",6,17-numberH*.5f,36,numberH,numberSize,LabelOn11(tray,UiKit.Muted),TextAlignmentOptions.Center);
                    // The bar of this style is as black as the cell behind it: an edge shows where it is.
                    if(ThemeId11=="swiss")UiKit.Outline(tray.transform,"TrayEdge118",0,0,266,34,UiKit.Muted,2);
                }
                DieView073(cell,"StyleDie","style-"+i,die,(w-240)*.5f,14,240,196,1.5f,true,false);
                if(i==6||i==7)
                {
                    var tag=UiKit.Box(cell,"Tag",w*.5f+73,130,64,64,Color.white).GetComponent<Image>();tag.sprite=UiKit.Template(i==6?"ui_tag_clock":"ui_tag_lock");tag.raycastTarget=false;
                }
                var label=UiKit.Box(cell,"NameChip",(w-130)*.5f,228,130,40,Color.white).GetComponent<Image>();label.sprite=UiKit.Template("ui_chip_label");label.type=label.sprite!=null?Image.Type.Sliced:Image.Type.Simple;
                var name=UiKit.Text(label.transform,"Name",StyleNames073[i],0,0,130,40,22,LabelOn11(label,UiKit.Ink),TextAlignmentOptions.Center);name.fontStyle=FontStyles.Bold;
                var note=UiKit.Text(cell,"Note","",16,274,w-32,60,19.5f,LabelOn11(back,UiKit.Muted),TextAlignmentOptions.Top);
                note.lineSpacing=-6;note.text=WrapParagraph21(note,notes[i],w-36);
            }
        }

        // ---------------------------------------------------------------- 卡牌与骰组
        private void DrawHandbookCards118(Transform p,Rect area)
        {
            var list=UiKit.Scroll(p,"HandbookScroll",area.x,area.y,area.width,area.height,area.height);
            const float gap=24;float leftW=Mathf.Floor((area.width-16-gap)*.46f),rightX=leftW+gap,rightW=area.width-16-rightX;
            var words=CardFaceView116.HandbookPage(Config);float y=0;
            // Three of one card and the diamond they become, printed as the game prints them.
            const float cardW=128,cardH=136,step=104;float x=8;
            for(int i=0;i<Config.diamondRules.mergeCopies;i++)DrawSampleCard118(list,"MergeCard118_"+i,x+i*step,6,cardW,cardH,1);
            float after=x+(Config.diamondRules.mergeCopies-1)*step+cardW;
            PickerText114(list,"MergeArrow118","→",new Rect(after+8,44,56,60),40,UiKit.Ink,true).alignment=TextAlignmentOptions.Center;
            DrawSampleCard118(list,"MergeCard118_diamond",after+72,0,cardW+8,cardH+12,2);
            y=cardH+30;
            for(int i=0;i<words.Length;i++)
            {
                if(i==CardFaceView116.HandbookSetsIndex)continue;
                y=DrawHandbookWords118(list,i,words[i],8,y,leftW-16)+14;
            }
            float right=DrawHandbookWords118(list,CardFaceView116.HandbookSetsIndex,words[CardFaceView116.HandbookSetsIndex],rightX,0,rightW)+6;
            var sets=CardFaceView116.HandbookSets(Config);float rowH=Mathf.Max(74,Mathf.Floor((area.height-right-(sets.Length-1)*6)/Mathf.Max(1,sets.Length)));
            for(int i=0;i<sets.Length;i++)
            {
                var row=Block118(list,"HandbookSet118_"+i,rightX,right,rightW,rowH,Tint118(.05f));var ink=LabelOn11(row,UiKit.Ink);float line=(rowH-68)*.5f;
                PickerText114(row,"Name",sets[i][0],new Rect(18,line,132,34),23,ink,true,true);
                PickerText114(row,"Dice",sets[i][1],new Rect(156,line,rightW-172,34),20,ink,singleLine:true);
                PickerText114(row,"Terms",sets[i][2],new Rect(18,line+34,rightW-34,34),19.5f,PaperMuted071,singleLine:true);
                right+=rowH+6;
            }
            list.sizeDelta=new Vector2(list.sizeDelta.x,Mathf.Max(area.height,Mathf.Max(y,right)));
        }
        private float DrawHandbookWords118(Transform list,int index,string[] words,float x,float y,float width)
        {
            var title=UiKit.Text(list,"Stars116Title"+index,words[0],x,y,width,38,25,UiKit.Ink);title.fontStyle=FontStyles.Bold;y+=FitHeight(title,38)+2;
            var body=UiKit.Text(list,"Stars116Body"+index,"",x,y,width,36,21,PaperMuted071);
            body.text=WrapParagraph21(body,words[1],width-4);return y+FitHeight(body,36);
        }
        /// <summary>The card of the merging picture: a common one that pays gold, the same at one star and as a diamond.</summary>
        private void DrawSampleCard118(Transform parent,string name,float x,float y,float w,float h,int star)
        {
            var sample=new ControllerInstance{instanceId="HANDBOOK118_"+star,definitionId="C01",enchantmentId="none",star=star};
            var card=DrawCard13(parent,name,x,y,w,h,new CardFace13{contentId="C01",instance=sample},CardSize13.Tile,null,false);
            foreach(var graphic in card.GetComponentsInChildren<Graphic>(true))graphic.raycastTarget=false;
        }
    }
}
