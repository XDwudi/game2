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
        /// <summary>The brown of a section's heading and of its dots on paper, one constant for every page.</summary>
        private static readonly Color PaperHeading118=new Color(.42f,.25f,.10f);
        // v1.1.6 (DIAMOND_PARAMS C34 / C35): the points of every source at the star it reads (one star 25, diamond 100), as the
        // session rolls; one-star sources give what the count of sources gave before.
        private int[] FaceProbability(DieInstance die) => ProbabilityCalculator.BuildUnitsForBias(die.faces,false,false,Config,
            ViewState==null?0:ProbabilityCalculator.NetBiasPoints(Config,ViewSources));
        private string EnchantShort(string id) => /* v1.1.1 (W7a): amounts from the configuration; the score enchantment adds to the bonus line, it no longer doubles */ id=="slotless"?"不占栏位":id=="base10"?"基础分 +"+Config.enchantRules.baseAdd:id=="mult2"?"加成 "+Bonus111(Config.enchantRules.scoreAdd100):id=="submit1"?"提交 +"+Config.enchantRules.submissionBonus:id=="roll1"?"投掷次数 +"+Config.enchantRules.rollBonus:"无附魔";
        private string EnchantLabel(string id) => id=="slotless"?"不占栏位（仍算在 "+Config.maxControllerInstances+" 张上限里）":id=="base10"?"这张卡生效时，基础分 +"+Config.enchantRules.baseAdd:id=="mult2"?"这张卡生效时，加成 "+Bonus111(Config.enchantRules.scoreAdd100):id=="submit1"?"每关提交次数 +"+Config.enchantRules.submissionBonus:id=="roll1"?"每手投掷次数 +"+Config.enchantRules.rollBonus:"无附魔";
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
            if(!string.IsNullOrWhiteSpace(def.details) && def.details!=rules)rules+="\n"+def.details.Replace("；","\n");
            Art07DetailSection(list,"Skill","效果",rules,ref y,672,true);
            Art07DetailSection(list,"Enchantment","附魔",enchants.Length==0?EnchantLabel("none"):string.Join("\n",enchants.Select(EnchantLabel)),ref y,672,true);
            var scoring=enchants.Where(e=>e=="base10"||e=="mult2").ToArray();
            if(scoring.Length>0&&(source?.abilityId==null||!Config.Controller(source.abilityId).scoreEnchantEligible))
                Art07DetailSection(list,"NoScoreTrigger","附魔不会触发","这张卡不参与计分，加分的附魔没有效果。",ref y,672,true);
            string current=RandomDetail116(source,ControllerStateLabel(item,true));
            if(!string.IsNullOrWhiteSpace(current))Art07DetailSection(list,"Current","当前状态",current.Trim(),ref y,672,true);
            var preview=Session.PreviewSelectionRange();
            string trigger=preview==null?"选好骰子后显示是否生效":preview.isRandom?"含随机结果，提交后才知道":preview.minimum.triggeredSourceIds.Contains(item.instanceId)?"会生效":"不会生效";
            Art07DetailSection(list,"Trigger","这一手",trigger,ref y,672,true);
            // V1.1 W14 (UI_REWRITES V05.cs:172, 176; D5): the sale price in words, with the same-shop cap shown when it applies.
            Art07DetailSection(list,"Price","价格",SaleText14(item, forDetails:true),ref y,672,true);
            list.sizeDelta=new Vector2(list.sizeDelta.x,y+16);
            if(selling)
            {
                UiKit.Button(p,"SellController",DiceCraft.Presentation.ShopLootView116.SellButton(Session.GetControllerSalePrice(item.instanceId),Session.GetControllerSaleBonus(item.instanceId)),24,628,912,64,()=>Art07ConfirmControllerSale(item)); // v1.1.6 (W7b): with a diamond 回收大王's gold
                UiKit.Outline(p,"SellOutline",24,628,912,64,UiKit.Red,2);
            }
            else if(!CanReorderControllers)UiKit.Text(p,"HeldRule","卖卡要到商店；调顺序可以在选关页或商店",24,628,912,64,24,UiKit.Muted);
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
            UiKit.Text(parent,id+"Title",heading,0,y,width,44,23,onPaper?PaperHeading118:UiKit.Gold);y+=48;
            var body=UiKit.Text(parent,id+"Body",text,0,y,width,40,24,onPaper?UiKit.Ink:UiKit.Paper);y+=FitHeight(body,40)+28;
        }
        private void Art07ConfirmControllerSale(ControllerInstance item,bool dragged=false)
        {
            var p=Art07Modal("卖出 "+NameOf(item.definitionId)+"？",600,332,720,416);
            long price=Session.GetControllerSalePrice(item.instanceId),bonus=Session.GetControllerSaleBonus(item.instanceId); // v1.1.6 (W7b): a diamond 回收大王's gold on top
            var list=UiKit.Scroll(p,"SaleDetails",24,90,672,214,214);
            var text=UiKit.Text(list,"Loss","卖掉就拿不回来。"+(bonus>0?"\n卖价 "+price+" 金币"+DiceCraft.Presentation.ShopLootView116.SaleBonusNote(bonus,NameOf("C140")):"")+(item.Enchantments().Length==0?"":"\n附魔一起失去："+EnchantsShort116(item)),0,0,640,200,25,UiKit.Paper);
            list.sizeDelta=new Vector2(list.sizeDelta.x,FitHeight(text,200));
            UiKit.Button(p,"CancelSale","取消",24,326,312,64,()=>{if(dragged)CloseModal();else ShowController(item,true);}); // V1.1.8 (A9): a dragged card came from the row, not from its page
            UiKit.Button(p,"ConfirmSale",DiceCraft.Presentation.ShopLootView116.SellButton(price,bonus),360,326,336,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.Sell,itemInstanceId=item.instanceId});});
            UiKit.Outline(p,"ConfirmOutline",360,326,336,64,UiKit.Red,2);
        }
        [Serializable]private sealed class BuildIdentity{public string sourceCommit=null,goldenCaseSetSha256=null,releaseVersion=null,artVersion=null;}
        private void ShowBuildVersion()
        {
            var asset=Resources.Load<TextAsset>("BuildIdentity");var identity=asset==null?new BuildIdentity():JsonUtility.FromJson<BuildIdentity>(asset.text);
            var p=Art07Modal("关于",480,280,960,520);
            string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(configAsset.text))).Replace("-","").ToLowerInvariant();
            string tech=$"美术 {ArtVersion} / 发行 {identity.releaseVersion??"开发中"}\n玩法 {Config.configVersion} / 存档 schema {Config.saveSchemaVersion}\nUnity {Application.unityVersion} / {Application.platform}\n源码 {identity.sourceCommit??"开发工作树（未冻结）"}\n配置 SHA-256\n{hash}\n黄金样例 SHA-256\n{identity.goldenCaseSetSha256??"未写入构建身份"}";
            string release=string.IsNullOrWhiteSpace(identity.releaseVersion)?"开发中":identity.releaseVersion;
            string commit=identity.sourceCommit;
            string build=!string.IsNullOrEmpty(commit)&&commit.Length>=8&&commit.Take(8).All(Uri.IsHexDigit)?commit.Substring(0,8):"开发中";
            string unity=string.Join(".",Application.unityVersion.Split('.').Take(2));
            string summary=$"游戏版本 {release}（规则 {Config.configVersion}）\n构建 {build}\n存档格式 {Config.saveSchemaVersion} · {Application.platform} · Unity {unity}";
            if(ViewState!=null)summary+="\n这一局的种子 "+ViewState.seed; // V1.1.8 (D5): the seed left the pause and the result page
            UiKit.Text(p,"BuildIdentity",summary,24,100,912,216,25,LabelOn11(p));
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
