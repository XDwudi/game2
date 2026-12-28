using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8 (docs/specs/v118/DEEP_PAGES.md): what the deeper pages share. A hand is shown by its dice, a level by what it
    // multiplies, a chance by the height of a column; the words say only what the picture cannot.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- hands and colours
        /// <summary>Three faces that stand for "any dice of this colour".</summary>
        private static readonly int[] ColourExample118={2,5,3};
        private int[] ExampleOf118(HandbookRow row)=>row.category=="color"?ColourExample118:ExampleNumbers117(row.example);
        private static Color PipOf118(HandbookRow row)=>HandPip117(row.handId,row.category=="color");
        /// <summary>What a hand multiplies by, or what a colour adds to it, at a level: "×4.5", "+2".</summary>
        private string LevelValue118(HandbookRow row,int level)
            =>row.category=="color"?Bonus111(row.baseAdd100+(long)level*row.addPerLevel100)
                :"×"+Factor(HandEvaluator.Multiplier100(Config.Hand(row.handId),level,row.maxLevel));

        /// <summary>A flat block with the style's soft corners, for steps, chips and strips on paper.</summary>
        private static RectTransform Block118(Transform parent,string name,float x,float y,float w,float h,Color fill)
        {
            var box=UiKit.Box(parent,name,x,y,w,h,fill);var image=box.GetComponent<Image>();
            image.sprite=UiKit.Template("ui_frame_block");image.type=image.sprite!=null?Image.Type.Sliced:Image.Type.Simple;
            image.pixelsPerUnitMultiplier=1;image.raycastTarget=false;return box;
        }
        private static Color Tint118(float ink)=>Color.Lerp(UiKit.Paper,UiKit.Ink,ink);

        /// <summary>Dice faces in one row, or in two when there are more than <paramref name="single"/>; no tile is larger than
        /// <paramref name="largest"/>. Returns the size of what was drawn.</summary>
        private Vector2 Tiles118(Transform parent,string name,int[] numbers,Color pip,Rect r,float largest,bool centre,int single=5)
        {
            var box=UiKit.Rect(parent,name,r.x,r.y,r.width,r.height);
            if(numbers.Length==0)return Vector2.zero;
            int perRow=numbers.Length>single?(numbers.Length+1)/2:numbers.Length,lines=(numbers.Length+perRow-1)/perRow;
            float gap=largest>=44?7:4;
            float tile=Mathf.Floor(Mathf.Min(largest,Mathf.Min((r.width-(perRow-1)*gap)/perRow,(r.height-(lines-1)*gap)/lines)));
            float w=perRow*tile+(perRow-1)*gap,h=lines*tile+(lines-1)*gap,x0=centre?(r.width-w)*.5f:0,y0=(r.height-h)*.5f;
            for(int i=0;i<numbers.Length;i++)Art07PipTile(box,"HandTile14_"+i,numbers[i],pip,x0+(i%perRow)*(tile+gap),y0+(i/perRow)*(tile+gap),tile,i);
            return new Vector2(w,h);
        }

        /// <summary>The next levels as steps: the present one and up to three more, each with what it is worth. The lit step is
        /// the present level in the handbook and the one on sale in the shop (<paramref name="gain"/> levels up in a loot).</summary>
        private void Steps118(Transform parent,HandbookRow row,Rect r,bool buying,int gain=1)
        {
            const float gap=8;float w=(r.width-3*gap)/4;int count=Mathf.Clamp(row.maxLevel-row.level+1,1,4);
            for(int i=0;i<count;i++)
            {
                int level=row.level+i;bool lit=i==(buying?Mathf.Min(gain,count-1):0);
                var step=Block118(parent,"LevelStep118_"+i,r.x+i*(w+gap),r.y,w,r.height,lit?UiKit.Gold:Tint118(i==0?.18f:.08f));
                // On the lit block the clearest ink, which is white on a red accent.
                var ink=lit?LabelOn11(step):LabelOn11(step,UiKit.Ink);
                var caption=PickerText114(step,"Caption",i>0?level+" 级":level>0?"现在 "+level+" 级":"现在",new Rect(4,8,w-8,28),19.5f,ink,singleLine:true);
                var value=PickerText114(step,"Value",LevelValue118(row,level),new Rect(4,36,w-8,r.height-42),27,ink,true,true);
                caption.alignment=value.alignment=TextAlignmentOptions.Center;
            }
            if(count==1)PickerText114(parent,"LevelTop118","已经满级",new Rect(r.x+w+gap+8,r.y,r.width-w-gap-8,r.height),22,parent.TryGetComponent<Image>(out var ground)&&ground.sprite!=null?LabelOn11(ground,UiKit.Ink):UiKit.Ink);
        }

        /// <summary>The page of a hand or colour on a shelf or in a loot: what the upgrade changes, the levels it passes as steps,
        /// and what the hand is.</summary>
        private void DetailHand118(Transform list,ShopOffer offer,ref float y,float width)
        {
            var row=HandbookRows118().First(r=>r.handId==offer.contentId);
            // The shop stops at the rules' own cap in every run; a debug run's rows go on to the workspace's 100.
            row.maxLevel=Math.Max(row.level,row.category=="color"?Config.maxColorLevel:Config.Hand(row.handId).maxLevel);
            int gain=Math.Max(1,offer.levels),next=Math.Min(row.maxLevel,row.level+gain);
            DetailHeading118(list,"Skill","效果",ref y,width);var s=SheetOn119((RectTransform)list,PaperOf119(list),0,y,width,true);
            Change119(s,"SkillBody",offer.sold?"已升到 "+row.level+" 级，牌型倍率 "+LevelValue118(row,row.level):"升到 "+next+" 级，牌型倍率 "+LevelValue118(row,row.level)+" → "+LevelValue118(row,next));y=s.y+4;
            Steps118(list,row,new Rect(0,y,width,88),!offer.sold,gain);y+=88+24;
            string each=row.category=="color"?Bonus111(row.addPerLevel100):"+"+Factor(Config.Hand(row.handId).incrementPerLevel100);
            DetailRows118(list,"Rules118","说明",new[]{offer.sold?null:HandNotPlayableText113(row.handId),row.condition,HandNote118(row).TrimEnd('。'),
                "每升 1 级，牌型倍率 "+each+"，最高 "+row.maxLevel+" 级"},ref y,width);
        }

        /// <summary>The sentence under a hand that its picture cannot say: how it counts beside the other hands.</summary>
        private static string HandNote118(HandbookRow row)
            =>row.category=="color"?"和牌型的倍率加在一起。"
                :row.handId=="straight"?"能和同点牌型一起算，倍率相加。"
                :row.handId=="scatter"?"红组和卡牌照样生效。":"同时凑出几种同点牌型时，只算倍率最高的一种。";

        // ---------------------------------------------------------------- the chance of every face
        /// <summary>One column a face: the chance before as a pale block, after as a solid one in front of it, both from the same
        /// ground. The face that changes most has its two numbers above it.</summary>
        private void ChanceColumns118(Transform parent,DieInstance die,DieInstance after,Rect r,Color ink)
        {
            int[] was=FaceProbability(die),now=FaceProbability(after);int n=die.faces.Length;
            float pitch=r.width/n,tile=Mathf.Min(46,pitch-8),bar=Mathf.Min(44,pitch-10),head=36,foot=r.y+r.height-tile-10,room=foot-r.y-head;
            float top=Mathf.Max(1,Mathf.Max(was.Max(),now.Max()));int most=0;
            for(int i=1;i<n;i++)if(Mathf.Abs(now[i]-was[i])>Mathf.Abs(now[most]-was[most]))most=i;
            for(int i=0;i<n;i++)
            {
                float centre=r.x+(i+.5f)*pitch,h0=room*was[i]/top,h1=room*now[i]/top;bool changed=i==most&&now[i]!=was[i];
                UiKit.Box(parent,"ChanceBefore118_"+i,centre-bar*.5f,foot-h0,bar,h0,Tint118(.24f));
                UiKit.Box(parent,"ChanceAfter118_"+i,centre-bar*.28f,foot-h1,bar*.56f,h1,changed?now[i]>was[i]?UiKit.Teal:UiKit.Danger:Tint118(.62f));
                SmallFace117(parent,after.faces[i],"ChanceFace118_"+i,centre-tile*.5f,foot+8,tile,ink);
            }
            UiKit.Box(parent,"ChanceGround118",r.x,foot,r.width,2,Tint118(.62f));
            string change=PlayerNumberFormat.Percent(was[most],10000)+" → "+PlayerNumberFormat.Percent(now[most],10000);
            float size=UiKit.ReadableSize114(21,16),w=PreferredWidth11(change,size)+14,x=Mathf.Clamp(r.x+(most+.5f)*pitch-w*.5f,r.x,r.x+r.width-w);
            float peak=foot-room*Mathf.Max(was[most],now[most])/top;
            var label=NoWrap11(UiKit.Text(parent,"ChanceChange118",change,x,peak-Line11(size)-2,w,Line11(size),size,ink,TextAlignmentOptions.Center));
            label.fontStyle=FontStyles.Bold;
        }

        // ---------------------------------------------------------------- details: a sentence and its rows
        /// <summary>The rows of a configured text ("a；b"), one entry each.</summary>
        private static string[] Rows118(string details)
            =>string.IsNullOrWhiteSpace(details)?Array.Empty<string>():details.Split('；').Where(row=>row.Length>0).ToArray();
        /// <summary>The heading of a part: its picture, its word and a rule to the edge of the paper (V1.1.9).</summary>
        private static void DetailHeading118(Transform list,string id,string heading,ref float y,float width)
        {
            var ground=PaperOf119(list);var tint=CueOn11(ground,PaperHeading118);
            var title=UiKit.Text(list,id+"Title",heading,36,y,width-36,36,21,tint,TextAlignmentOptions.MidlineLeft);title.fontStyle=FontStyles.Bold;float h=Mathf.Max(36,FitHeight(title,0));
            Glyph119(list,id+"TitleIcon119",SectionIcon119(id),0,y+(h-28)*.5f,28,tint);
            float after=36+title.GetPreferredValues(heading).x+14;if(after<width-20)UiKit.Box(list,id+"TitleRule119",after,y+h*.5f,width-after,UiKit.Hairline115,Alpha14(tint,.4f));
            y+=h+6;
        }
        /// <summary>Short rows under one heading, each behind the picture of what it is about, so that a rule is found without
        /// reading the ones before it. The rows are one text with a line each.</summary>
        private void DetailRows118(Transform list,string id,string heading,IEnumerable<string> rows,ref float y,float width)
        {
            var lines=(rows??Enumerable.Empty<string>()).Where(row=>!string.IsNullOrWhiteSpace(row)).ToArray();
            if(lines.Length==0)return;
            DetailHeading118(list,id,heading,ref y,width);
            y+=IconLines119(list,id+"Body",id,lines,0,y,width,22,PaperOf119(list),null,false)+22;
        }
        /// <summary>Lines of text in one label, each behind its picture; returns the height. <paramref name="balance"/> breaks the
        /// lines at words (the label's text then has the breaks in it).</summary>
        private float IconLines119(Transform parent,string id,string section,string[] lines,float x,float y,float width,float size,Image ground,Func<int,Color?> tints,bool balance)
        {
            const float indent=40,mark=28;var tint=CueOn11(ground,PaperHeading118);
            var body=UiKit.Text(parent,id,string.Join("\n",lines),x+indent,y,width-indent,34,UiKit.ReadableSize114(size,16),LabelOn11(ground,UiKit.Ink));body.paragraphSpacing=balance?0:34;
            Marks119(body,new NumberMarks119(tint));int[] starts=null;
            if(balance)
            {
                var broken=lines.Select(line=>WrapParagraph21(body,line,width-indent-4)).ToArray();starts=new int[lines.Length];
                for(int i=1;i<broken.Length;i++)starts[i]=starts[i-1]+broken[i-1].Count(c=>c=='\n')+1;
                body.text=string.Join("\n",broken);body.lineSpacing=12;
            }
            float height=FitHeight(body,34);body.ForceMeshUpdate();
            var info=body.textInfo;int row=0;
            for(int i=0;i<info.lineCount&&row<lines.Length;i++)
            {
                int first=info.lineInfo[i].firstCharacterIndex;
                if(starts!=null?i!=starts[row]:first>0&&info.characterInfo[first-1].character!='\n')continue;
                float middle=(info.lineInfo[i].ascender+info.lineInfo[i].descender)*.5f;string icon=RowIcon119(section,lines[row]);
                var colour=tints?.Invoke(row)??(icon=="check"?CueOn11(ground,UiKit.Teal):icon=="ban"&&(section=="UseState"||section=="Current"||section=="Price")?CueOn11(ground,UiKit.Danger):tint);
                Glyph119(parent,id+"RowIcon119_"+row++,icon,x+2,y-middle-mark*.5f,mark,colour);
            }
            return height;
        }
    }
}
