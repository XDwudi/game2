using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using DiceCraft.Core;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private bool handbookColors,handbookRules09,handbookStars116;
        private string[][] HandbookRules09 => new string[][]
        {
            // v1.1 (text proposal 5 #6): the order ScoreCalculator applies. v1.1.1 (W7a): hand x red group x (1 + all bonuses) x cards x item x boss.
            new[]{"计分顺序","点数合计（含再计一次）＋各种加值 ＝ 基础分；再依次乘以牌型倍率、红组倍率、加成（1 ＋ 全部加成之和）和各张卡牌的得分倍率；用了道具“灵光一闪”时再 ×2，首领减益让得分减半时再 ×0.5；最后向下取整一次。"},
            new[]{"成长值","卡面上标着“加成 +X”“牌型倍率 +X”“得分 ×N”或“基础分 +N”的成长卡会随对局变强，越靠后的章买到的成长卡起步值越高。成长发生在触发它的那次计分之后，所以触发成长的那一手用的还是成长前的数值。卖出或损毁就失去成长值；同名的几张卡牌各自成长；百变模仿使用被模仿那张卡的成长值，但自己不成长。"},
            new[]{"再计一次","指定的提交骰把自己的计分再加进基础分一次，逐骰加值和玻璃的 ×"+Config.glassContributionMultiplier+" 都一并重复；黄金面的加成不重复。多个来源可以叠加成再计多次。不改变牌型、红组和骰子数量。"},
            new[]{"留池骰","本手投出后没有锁进提交栏的骰子。它们不计分，但板凳深度、厚积薄发、幕后推手、空城计和场外红人会读取它们的数量、点数和颜色。骰子比提交栏多时，留什么在池里也是一种选择。"},
            new[]{"牌型倍率加值","全红、全蓝和 2233、散兵游勇、顺水推舟、成双成对、三足鼎立把数值直接加在牌型倍率上，之后仍会被红组、加成和卡牌的得分倍率继续放大。"},
            new[]{"投掷次数","一锤定音要求只投 1 次就提交；越挫越勇从第 2 次投掷起每次加分；孤注一掷要求把投掷次数用完；熟能生巧每投 1 次成长一点。"},
            new[]{"栏位",$"卡牌栏位开局 {Config.StartingSet(ViewState?.startingSetId).initialControllerSlots} 个，商店服务“扩充栏位”最多加到 {Config.StartingSet(ViewState?.startingSetId).maxOrdinaryControllerSlots} 个。带“不占栏位”附魔的卡牌不占栏位，排在最左边的一张养成卡也不占；所有卡牌合计最多 {Config.maxControllerInstances} 张。"},
            // v1.1.3 (RULES_DELTA 6.2): the altar no longer destroys a neighbour; it grows from the shop's first card sale.
            new[]{"祭坛","每家店第一次卖出卡牌时成长，按被卖卡的基础价计算（不含附魔加价）；卖掉祭坛本身不算。祭坛不会摧毁任何卡牌。"}
        };
        private void DrawHandbookRules09(Transform p,RectTransform paper)
        {
            var frame=FrameInsets11(paper.GetComponent<UnityEngine.UI.Image>());
            float top=Mathf.Max(144,-paper.anchoredPosition.y+frame.w+2);
            float bottom=Mathf.Min(864,-paper.anchoredPosition.y+paper.rect.height-frame.y-2);
            var list=UiKit.Scroll(p,"HandbookScroll",24,top,1456,bottom-top,720);float y=8;
            // p1.0.0: the cycle, boss and face-growth rules follow the v0.9 rows on the same page.
            var rules=HandbookRules09.Concat(HandbookRules10()).Concat(HandbookRules111()).ToArray();
            for(int i=0;i<rules.Length;i++)
            {
                var title=UiKit.Text(list,"Rule09Title"+i,rules[i][0],16,y,1400,44,26,UiKit.Ink);title.fontStyle=FontStyles.Bold;y+=FitHeight(title,44)+2;
                var body=UiKit.Text(list,"Rule09Body"+i,rules[i][1],16,y,1400,60,22,PaperMuted071);y+=FitHeight(body,60)+10;
                UiKit.Box(list,"Rule09Divider"+i,16,y,1400,UiKit.Hairline115,PaperMuted071);y+=14;
            }
            list.sizeDelta=new Vector2(list.sizeDelta.x,Math.Max(720,y+8));
        }
        public void ShowHandbook()
        {
            if(Config==null||IsBusy||IsControllerDragging||Session?.HasPendingSave==true)return;
            var s=ViewState;
            int capacity=s==null?Config.initialSubmitCapacity:s.stage.started&&s.phase!="Shop"?s.stage.capacity:Session.EffectiveCapacity;
            var allRows=HandbookRules.Build(Config,s?.handLevels??new System.Collections.Generic.List<HandLevel>(),s?.colorLevels??new System.Collections.Generic.List<HandLevel>(),
                s?.controllers??new System.Collections.Generic.List<ControllerInstance>(),capacity,s?.dice.Count(d=>d.lifetime=="permanent")??Config.initialDiceCount,
                s?.dice.Count??Config.initialDiceCount,s==null?null:ViewBindings,s?.isDebug??false);
            var rows=allRows.Where(r=>r.category==(handbookColors?"color":"hand"))
                .OrderByDescending(r=>r.handId=="scatter"?-1:r.category=="color"?0:Config.Hand(r.handId).structuralPriority).ToArray();
            var p=Art07Modal("牌型手册",208,96,1504,888,"handbook16");
            UiKit.Button(p,"Tutorial","练习模式",688,12,352,60,()=>{CloseModal();BeginTutorial();});
            UiKit.Button(p,"ReviewGuide","重新查看引导",1056,12,336,60,ShowGuide07);
            // p0.9.0: a third page explains growth, retriggers, pool dice, hand multiplier adds and slots.
            // v1.1.6 (W7c): a fourth tab, "星级与合成"; the four tabs share the 1456-unit row.
            void Tab(string id,string caption,float x,Action choose,bool selected)
            {
                var button=UiKit.FlatButton(p,id,caption,x,76,352,60,choose,true,selected);
                if(selected)
                    button.transform.Find("Label").GetComponent<TextMeshProUGUI>().color=CueOn11((UnityEngine.UI.Image)button.targetGraphic,UiKit.Gold);
            }
            Tab("HandbookHands","牌型",24,()=>{handbookColors=false;handbookRules09=false;handbookStars116=false;ShowHandbook();},!handbookColors&&!handbookRules09&&!handbookStars116);
            Tab("HandbookColors","颜色与红组",392,()=>{handbookColors=true;handbookRules09=false;handbookStars116=false;ShowHandbook();},handbookColors&&!handbookRules09&&!handbookStars116);
            Tab("HandbookRules09","进阶规则",760,()=>{handbookRules09=true;handbookStars116=false;ShowHandbook();},handbookRules09&&!handbookStars116);
            Tab("HandbookStars116",DiceCraft.Presentation.CardFaceView116.HandbookTab,1128,()=>{handbookStars116=true;ShowHandbook();},handbookStars116);
            var paper=UiKit.PaperFrame(p,"HandbookPaper",16,140,1472,732,UiKit.Paper);
            if(handbookStars116){DrawHandbookStars116(p,paper);Canvas.ForceUpdateCanvases();return;}
            if(handbookRules09){DrawHandbookRules09(p,paper);Canvas.ForceUpdateCanvases();return;}
            var preview=Session?.PreviewScoreRange()?.minimum;
            if(!handbookColors)
            {
                float rowHeight=88;
                var list=UiKit.Scroll(p,"HandbookScroll",24,144,1456,616,7*rowHeight);
                for(int i=0;i<rows.Length;i++)
                {
                    var r=rows[i];float x=(i/7)*736,y=(i%7)*rowHeight;
                    var row=UiKit.FlatButton(list,"HandbookRow_"+r.handId,"",x,y,712,rowHeight-4,()=>{art07HandSelection=r.handId;ShowHandbook();});
                    row.targetGraphic.color=art07HandSelection==r.handId?new Color(.08f,.18f,.18f,.12f):Color.clear;
                    bool primary=preview!=null&&(preview.primaryHandId==r.handId||(r.handId=="scatter"&&(preview.primaryHandId=="none"||preview.primaryHandId=="scatter")));
                    bool chosen=preview!=null&&(preview.chosenGroupId==r.handId||(r.handId=="straight"&&preview.straightMult100>0));
                    if(primary)UiKit.Box(row.transform,"Structure",3,8,3,rowHeight-20,UiKit.Gold);
                    UiKit.Text(row.transform,"Name",r.displayName,12,8,350,42,24,UiKit.Ink);
                    string levelText=r.maxLevel==0?"不能升级":"Lv."+r.level+" / "+r.maxLevel;
                    UiKit.Text(row.transform,"Level",levelText,390,8,306,42,20,PaperMuted071,TextAlignmentOptions.TopRight);
                    var numbers=r.example.Where(char.IsDigit).Select(c=>c-'0').Where(n=>n>=1&&n<=6).ToArray();
                    if (chosen)
                    {
                        var chip=Surface11(row.transform,"ScoringHand",214,8,168,42,"ui_chip_label",UiKit.Gold);
                        FitLine13(chip,"Label","本手计分",6,0,156,19.5f,LabelOn11(chip),TextAlignmentOptions.Center,false);
                    }
                    float bottom=46;
                    for(int n=0;n<numbers.Length;n++)Art07PipTile(row.transform,"Example"+n,numbers[n],UiKit.Ink,12+n*34,bottom,30);
                    string multiplierText="×"+Factor(r.currentMult100),reachableText=r.canForm?"凑得出":"凑不出";
                    UiKit.Text(row.transform,"Multiplier",multiplierText,316,bottom-2,208,40,22,UiKit.Ink);
                    UiKit.Text(row.transform,"Reachable",reachableText,534,bottom,162,38,19.5f,PaperMuted071,TextAlignmentOptions.TopRight);
                    // v1.1.2 (RULES_DELTA 4.3, W7 U7): under LevelsDown / ZeroLevels a hand scores below its real level.
                    string levels=r.maxLevel==0?null:LevelsNote112(ViewModifier112,r.level);
                    if(levels!=null)HandbookLevelsNote112(row.transform,paper,levels,r.displayName,levelText,multiplierText,reachableText,chosen,bottom);
                }
                var selected=rows.FirstOrDefault(r=>r.handId==art07HandSelection)??rows[0];
                art07HandSelection=selected.handId;
                // v1.1.5 (RULES_DELTA 2.3): scatter is an upgradable hand like the others.
                string requirement = "不能升级";
                {
                    int permanent = Config.Hand(selected.handId).requirePermanentDice;
                    requirement = $"至少提交 {selected.minimumDice} 颗"
                        + (permanent > 0 ? $" · 需要 {permanent} 颗永久骰" : "")
                        + " · " + selected.upgradeReason;
                }
                string explanation = selected.displayName + "：" + selected.condition + "\n" + requirement;
                if (!string.IsNullOrEmpty(selected.formReason)) explanation += "\n" + selected.formReason;
                var frame = FrameInsets11(paper.GetComponent<UnityEngine.UI.Image>());
                float left = Mathf.Max(40, 16 + frame.x + 2);
                float top = 768;
                var selection = UiKit.Text(p,"HandbookSelection",explanation,left,top,1464-left,96,20,UiKit.Ink);
                selection.alignment = TextAlignmentOptions.TopLeft;
            }
            else
            {
                // W9a fix: the list stays inside the paper's drawn frame, as the rules page does (DrawHandbookRules09). With
                // the taller p1.1.1 colour rows a line scrolled to the list's top edge was painted over the thicker deco and
                // sancai frame.
                var frame=FrameInsets11(paper.GetComponent<UnityEngine.UI.Image>());
                float listTop=Mathf.Max(144,-paper.anchoredPosition.y+frame.w+2),listBottom=Mathf.Min(864,-paper.anchoredPosition.y+paper.rect.height-frame.y-2);
                var list=UiKit.Scroll(p,"HandbookScroll",24,listTop,1456,listBottom-listTop,Math.Max(listBottom-listTop,720));
                // v1.1.1 (W9a fix): the colour rule now reads "…0 级加成 +X，每级再 +Y，最高 12 级；它和卡牌、黄金面、附魔的加成加在
                // 一起。" plus the reason line: at 150 % that is three lines, taller than the 220-unit row left it (it overflowed).
                float sectionHeight=164;
                for(int i=0;i<rows.Length;i++)
                {
                    var r=rows[i];bool red=r.handId=="all_red";var card=UiKit.Box(list,"HandbookRow_"+r.handId,0,i*sectionHeight,1432,sectionHeight-12,Color.clear);
                    UiKit.Box(card,"ColorMark",4,16,4,sectionHeight-44,red?UiKit.Red:UiKit.Blue);
                    UiKit.Box(card,"Divider",16,sectionHeight-14,1400,UiKit.Hairline115,PaperMuted071); // v1.1.5 (RULES_DELTA 2.1): a colour is a term of the hand multiplier (the row's baseAdd100 / addPerLevel100 / currentAdd100; its multiplier fields are 0)
                    string colorName=(red?"● ":"◆ ")+r.displayName+"   Lv."+r.level;
                    UiKit.Text(card,"Name",colorName,20,16,640,54,28,UiKit.Ink);
                    // v1.1.2 (W7 U7): the level the colour scores at in this stage, beside its real one.
                    string levels=LevelsNote112(ViewModifier112,r.level);
                    if(levels!=null)
                    {
                        float noteX=20+PreferredWidth11(colorName,28)+16,size=Body11(13);
                        NoWrap11(UiKit.Text(card,"LevelsNote112",levels,noteX,16+Mathf.Max(0,(Line11(28)-Line11(size))*.5f),PreferredWidth11(levels,size)+2,Line11(size),size,CueOn11(paper,UiKit.Boss)));
                    }
                    UiKit.Text(card,"Value","牌型倍率 "+Bonus111(r.currentAdd100)+(r.level<r.maxLevel?"（下一级 "+Bonus111(r.currentAdd100+r.addPerLevel100)+"）":"（已满级）"),724,16,680,54,28,UiKit.Ink,TextAlignmentOptions.TopRight);
                    UiKit.Text(card,"Rule","提交的骰子全是"+(red?"红色":"蓝色")+"即可（1 颗也算）。0 级牌型倍率 "+Bonus111(r.baseAdd100)+"，每级再 "+Bonus111(r.addPerLevel100)+"，最高 "+r.maxLevel+" 级；它加在牌型倍率上，与牌型相加。\n"+(r.canForm?"":r.formReason+" · ")+r.upgradeReason,20,80,1380,sectionHeight-88,23,PaperMuted071);
                }
                float redTop=sectionHeight*2+16;
                UiKit.Text(list,"RedTitle","红组倍率",12,redTop,1380,64,30,UiKit.Ink);
                var redRule=UiKit.Text(list,"RedRule","同一点数的红骰越多倍率越高（取最大的一组）。它是单独的倍率，和全红/全蓝的牌型倍率分开算。",12,redTop+72,1380,64,24,PaperMuted071);
                // W9a fix: at 150 % this p1.1.1 sentence takes two lines; the rule grows and the table below moves down with it.
                float redExtra=Mathf.Max(0,FitHeight(redRule,64)-64);redTop+=redExtra;
                for(int i=0;i<Config.redRewards.Length;i++)
                {
                    var reward=Config.redRewards[i];int col=i%4,row=i/4;
                    var entry=UiKit.Box(list,"RedReward"+i,col*356,redTop+152+row*76,336,68,new Color(0,0,0,.04f));
                    UiKit.Text(entry,"Value",reward.count+" 颗  ×"+Factor(reward.factor100),8,8,320,52,25,UiKit.Ink,TextAlignmentOptions.Center);
                }
                string sources=NameOf("C24")+"："+ShortText11("C24")+"\n"+NameOf("C25")+"："+ShortText11("C25");
                float sourceTop=redTop+152+((Config.redRewards.Length+3)/4)*76+16;
                var text=UiKit.Text(list,"GroupingSources",sources,12,sourceTop,1380,140,23,PaperMuted071);
                list.sizeDelta=new Vector2(list.sizeDelta.x,sourceTop+FitHeight(text,140)+20);
            }
            Canvas.ForceUpdateCanvases();
        }

        // v1.1.6 (DIAMOND_PARAMS C34 / C35): the points of every source at the star it reads (one star 25, diamond 100), as the
        // session rolls; one-star sources give what the count of sources gave before.
        private int[] FaceProbability(DieInstance die) => ProbabilityCalculator.BuildUnitsForBias(die.faces,false,false,Config,
            ViewState==null?0:ProbabilityCalculator.NetBiasPoints(Config,ViewSources));
        private string EnchantShort(string id) => /* v1.1.1 (W7a): amounts from the configuration; the score enchantment adds to the bonus line, it no longer doubles */ id=="slotless"?"不占栏位":id=="base10"?"基础分 +"+Config.enchantRules.baseAdd:id=="mult2"?"加成 "+Bonus111(Config.enchantRules.scoreAdd100):id=="submit1"?"提交 +"+Config.enchantRules.submissionBonus:id=="roll1"?"投掷次数 +"+Config.enchantRules.rollBonus:"无附魔";
        private string EnchantLabel(string id) => id=="slotless"?"不占栏位：不占卡牌栏位（仍算在 "+Config.maxControllerInstances+" 张上限里）":id=="base10"?EnchantShort(id)+"：这张卡生效时基础分 +"+Config.enchantRules.baseAdd:id=="mult2"?EnchantShort(id)+"：这张卡生效时加成 "+Bonus111(Config.enchantRules.scoreAdd100):id=="submit1"?"每关提交 +"+Config.enchantRules.submissionBonus:id=="roll1"?"每手投掷次数 +"+Config.enchantRules.rollBonus:"无附魔";
        /// <summary>V1.1 (W13): an enchantment's badge by name through the theme lookup (UiKit.Template: the active style's own
        /// badge_enchant_*, else the default template); the serialized list is only the last fallback, so a style's badges
        /// show wherever a badge is drawn.</summary>
        private Sprite EnchantSprite(string id)
            =>UiKit.Template("badge_enchant_"+id)
              ??enchantIcons?.FirstOrDefault(s=>s!=null&&s.name=="badge_enchant_"+id)
              ??enchantIcons?.FirstOrDefault(s=>s!=null&&s.name=="Enchant_"+id);
        private void EnchantBadge(Transform parent,string id,float x,float y,float size,string name="EnchantFrame")
        {
            if(string.IsNullOrEmpty(id)||id=="none")return;
            var sprite=EnchantSprite(id);
            var box=UiKit.Rect(parent,name,x-2,y-2,size+4,size+4);
            if(sprite!=null){var image=UiKit.Component<UnityEngine.UI.Image>(UiKit.Rect(box,"Badge",2,2,size,size).gameObject);image.sprite=sprite;image.raycastTarget=false;image.preserveAspect=true;}
            else UiKit.Text(box,"Symbol",id=="slotless"?"−":id=="base10"?"+"+Config.enchantRules.baseAdd:id=="mult2"?Bonus111(Config.enchantRules.scoreAdd100):"+1",0,0,size+4,size+4,16,UiKit.Ink,TextAlignmentOptions.Center);
        }
        private string ControllerPurchaseText(ShopOffer offer)
        {
            // v1.1 (G3): the new copy is added to what you hold; nothing is replaced or traded in.
            // v1.1.6 (W7b, RULES_DELTA 3-f, 8): the held copies and a merge are the session's (DuplicateCardView): a card that
            // merges says the cards and slots after the merge ("买下后：共 6 → 5 张，空出 1 个栏位"); any other card is added.
            bool gift=!string.IsNullOrEmpty(offer.groupId);
            var duplicate=DuplicateOf116(offer.offerId);var merge=MergeLines116(offer);
            var final=ViewState.controllers.Select(c=>c.Clone()).ToList();
            final.Add(offer.controller);
            // V1.1 W14 (UI_REWRITES Shop.cs:132, D2): "买下后：卡牌栏位 0 → 1 / 5 · 共 1/10 张" and the price as a sum.
            int basis=Config.Controller(offer.contentId).buyPrice,price=Session.GetOfferPrice(offer);
            long enchant=offer.controller==null||offer.controller.enchantmentId=="none"?0:ControllerRules.EnchantPrice(offer.controller.enchantmentId,Config),cut=basis+enchant-price;
            string held=DiceCraft.Presentation.ShopLootView116.HeldLine(duplicate,gift);
            return (merge!=null?merge.count+$"（卡牌栏位 {merge.slotsBefore} → {merge.slotsAfter} / {ViewState.controllerSlots}）\n":
                $"卡牌栏位 {ControllerRules.OrdinaryUsed(ViewState.controllers,Config)} → {ControllerRules.OrdinaryUsed(final,Config)} / {ViewState.controllerSlots} · 共 {final.Count}/{Config.maxControllerInstances} 张\n")+
                (enchant>0||cut>0?$"价格 {price} = {basis}"+(enchant>0?$" + 附魔 {enchant}":"")+(cut>0?$" − 砍价 {cut}":""):$"价格 {price}")+
                (held==null?"":"\n"+held);
        }
        private void ShowController(ControllerInstance item,bool selling)
        {
            if(IsBusy)return;controllerOrderPanel=false;
            if (CardDetails114(item, null, selling)) return;
            var p=Art07Modal(NameOf(item.definitionId),480,180,960,720);
            var card=UiKit.Frame(p,"DetailCard",24,104,184,272,UiKit.Paper,UiKit.Ink);
            DrawControllerRarity07(card,item.definitionId,false,184,272);
            Icon(card,item.definitionId,20,70,144);
            // v1.1 (W09): the position printed on the card ("第 2 张"), never its instance id.
            UiKit.Text(card,"Identity",CardPosition11(ViewState.controllers,item.instanceId)??"",8,222,168,40,18,UiKit.Ink,TextAlignmentOptions.Center);
            // v1.1.6 (W7c): every enchantment in the order gained (this page is the fallback when the card has no catalog entry).
            var enchants=item.Enchantments();
            for(int i=0;i<enchants.Length;i++)EnchantBadge(card,enchants[i],132-i*44,10,40,i==0?"EnchantFrame":"EnchantFrame"+i);
            var source=ViewSources.FirstOrDefault(x=>x.emitterId==item.instanceId);
            var list=PaperDetailScroll071(p,"ControllerDetail",232,104,704,500);float y=0;
            var def=Config.Controller(item.definitionId);
            string rules=ShortText11(item.definitionId);
            if(!string.IsNullOrWhiteSpace(def.details) && def.details!=rules)rules+="\n"+def.details;
            Art07DetailSection(list,"Skill","效果",rules,ref y,672,true);
            Art07DetailSection(list,"Enchantment","附魔",enchants.Length==0?EnchantLabel("none"):string.Join("\n",enchants.Select(EnchantLabel)),ref y,672,true);
            var scoring=enchants.Where(e=>e=="base10"||e=="mult2").ToArray();
            if(scoring.Length>0&&(source?.abilityId==null||!Config.Controller(source.abilityId).scoreEnchantEligible))
                Art07DetailSection(list,"NoScoreTrigger","附魔不会触发","这张卡不参与计分，所以“"+string.Join("”“",scoring.Select(EnchantShort))+"”附魔不会触发。",ref y,672,true);
            string current=ControllerStateLabel(item,true);
            if(source?.abilityId=="C53")
            {
                if(item.definitionId!="C53")current+="\n"+Config.Controller("C53").details;
                var last=ViewState.lastSubmission;
                var draw=last?.snapshot?.resolvedRandomChoices?.FirstOrDefault(q=>q.ownerInstanceId==source.stateOwnerId);
                if(draw!=null)current+="\n上一手抽到 "+PlayerNumberFormat.Times(draw.units2,2)+"（下一次重新抽）";
            }
            if(!string.IsNullOrWhiteSpace(current))Art07DetailSection(list,"Current","当前状态",current.Trim(),ref y,672,true);
            var preview=Session.PreviewScoreRange();
            string trigger=preview==null?"锁定骰子后显示是否生效":preview.isRandom?"含随机结果，提交后才知道":preview.minimum.triggeredSourceIds.Contains(item.instanceId)?"会生效":"不会生效";
            Art07DetailSection(list,"Trigger","这一手",trigger,ref y,672,true);
            // V1.1 W14 (UI_REWRITES V05.cs:172, 176; D5): the sale price in words, with the same-shop cap shown when it applies.
            Art07DetailSection(list,"Price","交易",SaleText14(item, forDetails:true),ref y,672,true);
            list.sizeDelta=new Vector2(list.sizeDelta.x,y+16);
            if(selling)
            {
                UiKit.Button(p,"SellController",DiceCraft.Presentation.ShopLootView116.SellButton(Session.GetControllerSalePrice(item.instanceId),Session.GetControllerSaleBonus(item.instanceId)),24,628,912,64,()=>Art07ConfirmControllerSale(item)); // v1.1.6 (W7b): with a diamond 回收大王's gold
                UiKit.Outline(p,"SellOutline",24,628,912,64,UiKit.Red,2);
            }
            else if(!CanReorderControllers)UiKit.Text(p,"HeldRule","卖卡请到商店，调序也可在选关页进行",24,628,912,64,24,UiKit.Muted);
        }
        // Keep existing viewport geometry and hierarchy; the paper is a non-raycasting
        // sibling behind the content, so scrolling, focus and footer actions stay intact.
        private RectTransform PaperDetailScroll071(Transform parent,string name,float x,float y,float width,float height)
        {
            UiKit.PaperFrame(parent,name+"Paper",x-12,y-12,width+24,height+24,UiKit.Paper);
            return UiKit.Scroll(parent,name,x,y,width,height,height);
        }
        private void Art07DetailSection(Transform parent,string id,string heading,string text,ref float y,float width,bool onPaper=false)
        {
            // Dark amber remains a section accent on warm paper; warning/action colors
            // outside this content panel keep their existing semantic treatment.
            UiKit.Text(parent,id+"Title",heading,0,y,width,44,23,onPaper?new Color(.42f,.25f,.10f):UiKit.Gold);y+=48;
            var body=UiKit.Text(parent,id+"Body",text,0,y,width,40,24,onPaper?UiKit.Ink:UiKit.Paper);y+=FitHeight(body,40)+28;
        }
        private void Art07ConfirmControllerSale(ControllerInstance item)
        {
            var p=Art07Modal("卖出 "+NameOf(item.definitionId)+"？",600,332,720,416);
            long price=Session.GetControllerSalePrice(item.instanceId),bonus=Session.GetControllerSaleBonus(item.instanceId); // v1.1.6 (W7b): a diamond 回收大王's gold on top
            var list=UiKit.Scroll(p,"SaleDetails",24,90,672,214,214);
            var text=UiKit.Text(list,"Loss","卖价 "+price+" 金币"+DiceCraft.Presentation.ShopLootView116.SaleBonusNote(bonus,NameOf("C140"))+(item.Enchantments().Length==0?"":"\n附魔一起失去："+EnchantsShort116(item))+"\n改造过的骰面保留。",0,0,640,200,25,UiKit.Paper);
            list.sizeDelta=new Vector2(list.sizeDelta.x,FitHeight(text,200));
            UiKit.Button(p,"CancelSale","取消",24,326,312,64,()=>ShowController(item,true));
            UiKit.Button(p,"ConfirmSale",DiceCraft.Presentation.ShopLootView116.SellButton(price,bonus),360,326,336,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.Sell,itemInstanceId=item.instanceId});});
            UiKit.Outline(p,"ConfirmOutline",360,326,336,64,UiKit.Red,2);
        }
        [Serializable]private sealed class BuildIdentity{public string sourceCommit=null,goldenCaseSetSha256=null,releaseVersion=null,artVersion=null;}
        private void ShowBuildVersion()
        {
            var asset=Resources.Load<TextAsset>("BuildIdentity");var identity=asset==null?new BuildIdentity():JsonUtility.FromJson<BuildIdentity>(asset.text);
            var p=Art07Modal("版本与构建",480,280,960,520);
            string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(configAsset.text))).Replace("-","").ToLowerInvariant();
            string tech=$"美术 {ArtVersion} / 发行 {identity.releaseVersion??"开发中"}\n玩法 {Config.configVersion} / 存档 schema {Config.saveSchemaVersion}\nUnity {Application.unityVersion} / {Application.platform}\n源码 {identity.sourceCommit??"开发工作树（未冻结）"}\n配置 SHA-256\n{hash}\n黄金样例 SHA-256\n{identity.goldenCaseSetSha256??"未写入构建身份"}";
            string release=string.IsNullOrWhiteSpace(identity.releaseVersion)?"开发中":identity.releaseVersion;
            string commit=identity.sourceCommit;
            string build=!string.IsNullOrEmpty(commit)&&commit.Length>=8&&commit.Take(8).All(Uri.IsHexDigit)?commit.Substring(0,8):"开发中";
            string unity=string.Join(".",Application.unityVersion.Split('.').Take(2));
            string summary=$"游戏版本 {release}（规则 {Config.configVersion}）\n构建 {build}\n存档格式 {Config.saveSchemaVersion} · {Application.platform} · Unity {unity}";
            UiKit.Text(p,"BuildIdentity",summary,24,104,912,200,25,LabelOn11(p));
            UiKit.Button(p,"CopyBuildIdentity16","复制完整技术信息",24,328,912,64,()=>
            {
                GUIUtility.systemCopyBuffer=tech;
                p.Find("CopyBuildIdentity16/Label").GetComponent<TextMeshProUGUI>().text="已复制";
            });
            var credits=UiKit.Scroll(p,"BuildCredits16",24,400,912,100,100);
            var credit=UiKit.Text(credits,"FontCredits16",FontCredits16,0,0,892,100,19.5f,LabelOn11(p,UiKit.Muted));
            float creditH=Mathf.Ceil(credit.GetPreferredValues(credit.text,892,Mathf.Infinity).y)+8;
            credit.rectTransform.sizeDelta=new Vector2(892,creditH);
            credits.sizeDelta=new Vector2(credits.sizeDelta.x,Mathf.Max(100,creditH));
        }
    }
}
