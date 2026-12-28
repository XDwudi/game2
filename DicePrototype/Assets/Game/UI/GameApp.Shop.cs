using System;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        // V1.1 W14: the A3 shop page (SHOP_LAYOUT.md); v0.73's single page and v0.7's tabs are gone.
        private void Shop()=>Shop14();
        private Sprite[] contentIndexSource073;
        private System.Collections.Generic.Dictionary<string,Sprite> contentIndex073;
        // v0.73: indexed once per icon set. The former scan read every sprite name (a native call and a new
        // string each) for every card on every redraw.
        private Sprite ContentSprite071(string id)
        {
            if(string.IsNullOrEmpty(id)||contentIcons==null)return null;
            // V1.1: the active theme's own illustration wins; a theme without one keeps the default art.
            var themed=ThemeRegistry.Current?.ContentArt("illustration_"+id);
            if(themed!=null)return themed;
            if(contentIndex073==null||!ReferenceEquals(contentIndexSource073,contentIcons))
            {
                contentIndexSource073=contentIcons;contentIndex073=new System.Collections.Generic.Dictionary<string,Sprite>(contentIcons.Length,StringComparer.OrdinalIgnoreCase);
                foreach(var sprite in contentIcons)if(sprite!=null&&!contentIndex073.ContainsKey(sprite.name))contentIndex073.Add(sprite.name,sprite);
            }
            if(contentIndex073.TryGetValue("illustration_"+id,out var art)&&art!=null)return art;
            if(contentIndex073.TryGetValue(id,out art)&&art!=null)return art;
            return contentIndex073.TryGetValue("icon_"+id,out art)&&art!=null?art:null;
        }

        private void Icon(Transform p,string id,float x,float y,float size)
        {
            var sprite=ContentSprite071(id);
            var r=UiKit.Rect(p,"Icon_"+id,x,y,size,size);
            if(sprite!=null)
            {
                var image=UiKit.Component<UnityEngine.UI.Image>(r.gameObject);image.sprite=sprite;image.color=Color.white;image.raycastTarget=false;image.preserveAspect=true;
                if((id=="C09"||id=="C46")&&!sprite.name.StartsWith("illustration_",StringComparison.OrdinalIgnoreCase))
                {
                    // Fixed multipliers are live, legible type inside the authored emblem.
                    float bx=id=="C09"?.34f:.26f,by=id=="C09"?.29f:.34f,bw=id=="C09"?.30f:.48f,bh=.30f;
                    var badge=UiKit.Box(r,"MultiplierBadge",size*bx,size*by,size*bw,size*bh,UiKit.Paper);
                    var number=UiKit.Text(badge,"Multiplier",id=="C09"?"×4":"×3",0,0,size*bw,size*bh,size*.16f,UiKit.Ink,TextAlignmentOptions.Midline);
                    number.fontSize=size*.16f;number.textWrappingMode=TextWrappingModes.NoWrap;
                }
            }
            else
            {
                // A visible, identified fallback cannot be confused with another content item.
                // v1.1 (W09): it shows the first character of the name, never the content id.
                var old=r.GetComponent<UnityEngine.UI.Image>();if(old!=null){old.sprite=null;old.color=Color.clear;old.raycastTarget=false;}
                UiKit.Outline(r,"Missing",2,2,size-4,size-4,UiKit.Muted);
                UiKit.Text(r,"Id",MissingIconLabel11(id),2,2,size-4,size-4,Math.Min(22,size/4),UiKit.Muted,TextAlignmentOptions.Center);
            }
        }
        private void ShowOwned(OwnedItem item,bool selling)
        {
            PageBackFromBuild119();var home=pageBack119;
            var p=Art07Modal(NameOf(item.contentId),480,180,960,720);PageBack119(p,960);DetailArt119(p,item.contentId,"道具",24,104,184);
            TermChips119(p,GoodTerms119(item.contentId),new Rect(24,352,184,252),()=>{pageBack119=home;ShowOwned(item,selling);});
            var list=PaperDetailScroll071(p,"ItemDetail",240,104,696,492);float y=0;
            DetailGood119(list,item.contentId,ref y,664);
            // v1.1.1 (W7b, RULES_DELTA 8): the key ring has no command of its own. Its 使用 asks the player to point at a
            // locked die; the 撤回 button there sends UnlockDie, and the rules pick the source. Whether it can be used
            // now is the session's unlock quote.
            bool keyRing=item.contentId=="I13";
            string reason=selling?null:ItemRefusal117(item);
            if(!selling)DetailRows118(list,"UseState","现在",new[]{reason??(Config.Consumable(item.contentId).initialUses>1?"可以用，还剩 "+item.usesRemaining+" 次":"可以用，用完就消失")},ref y,664); // p1.1.1 (W7a): the key ring has several uses
            if(keyRing&&!selling)DetailRows118(list,"Usage111","怎么用",KeyRingUsage111(item).Split('\n'),ref y,664);
            DetailRows118(list,"Rules118","说明",MoreRows118(item.contentId),ref y,664);
            list.sizeDelta=new Vector2(list.sizeDelta.x,y+16);
            if(selling)
            {
                UiKit.Button(p,"Sell","卖出 +1 金币",24,628,912,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.Sell,itemInstanceId=item.instanceId});},!IsBusy);
                UiKit.Outline(p,"SellOutline",24,628,912,64,UiKit.Red,2);
            }
            else UiKit.ActionButton(p,"Use",reason!=null?"现在不能用":keyRing?"去选要撤回的骰子":"使用",24,628,912,64,()=>
            {
                if(keyRing)ArmKeyRing111();
                else if(item.contentId=="I03")RemoteTargets(item);
                else{CloseModal();Send(new SessionCommand{kind=CommandKind.UseItem,itemInstanceId=item.instanceId});}
            },UiKit.Paper,reason==null);
        }
        private const string UnavailableShopReason16="这件商品暂时不能购买。";

        private static bool LastDieRemovalBlocked16(ShopOffer offer,string reason)=>
            reason==GameSession.ServiceUnavailable&&offer?.category=="service"&&offer.contentId=="O04";

        private string NewDieLimit16(ShopOffer offer,string reason)
        {
            if(reason!=GameSession.NewDieUnavailable||offer?.category!="new_die"||offer.die==null||ViewState==null)return null;
            if(ViewState.dice.Count(d=>d.lifetime=="permanent")>=Config.maxPermanentDice)return "骰子已满 "+Config.maxPermanentDice+" 颗";
            if(ViewState.dice.Count>=Config.maxActiveDice)return "骰子已满 "+Config.maxActiveDice+" 颗";
            return null;
        }

        private string PlayerShopReason16(string reason,ShopOffer offer,string dieId=null,string faceId=null)
        {
            switch(reason)
            {
                case "商品不存在。":return "商品不存在或已售罄。";
                case "请选择永久骰子。":return "请选择骰子。";
                case "普通卡牌栏位或总张数已满，可先出售卡牌。":
                    return ViewState?.controllers.Count>=Config.maxControllerInstances
                        ?"卡牌已满 "+Config.maxControllerInstances+" 张，先卖掉一张。":"卡牌栏位已满，先卖掉一张。";
                case "道具栏位已满，可先出售道具。":return "道具栏已满，先卖掉一件。";
                case "牌型已满级，或当前容量/永久骰数量不足。":return "这个牌型已满级，或骰子/提交栏不够。";
                case GameSession.UpgradeTargetRejected:return SelectedUpgradeReason16(offer,dieId,faceId);
                case GameSession.SelfStudyLimitReached:return "本店指定升级已用完";
                // v1.1.1 (W7b): the self-selected die upgrade and the one-or-two-faces target, in the player's words.
                case GameSession.SelfDieUpgradeLimitReached:return "本店自选改造已用完";
                case GameSession.UpgradeFaceCountRejected:return "选同一颗骰子的 1 个或 2 个不同的面。";
                case GameSession.UpgradeSingleFaceOnly:return "这种改造一次只能选 1 个面。";
                case GameSession.UpgradeTakesWholeDie:return "这种改造改的是整颗骰子，不用选面。";
                case GameSession.UpgradeFacesInconsistent:return UnavailableShopReason16;
                case GameSession.NewDieUnavailable:
                    string limit=NewDieLimit16(offer,reason);
                    return limit==null?UnavailableShopReason16:limit+"。";
                case GameSession.ServiceUnavailable:
                    if(LastDieRemovalBlocked16(offer,reason))return "至少要留 1 颗骰子。";
                    if(offer?.category!="service")return UnavailableShopReason16;
                    switch(offer.contentId)
                    {
                        case "O11":return "没有可以附魔的卡牌。";
                        case "O07":return "已购买";
                        case "O01":case "O02":case "O05":case "O06":case "O08":case "O10":
                            return "这项服务已用到上限。";
                        default:return UnavailableShopReason16;
                    }
                case "商品类别无效。":case "没有可用附魔候选。":case "附魔抽样未覆盖票值。":
                case "本商店已经生成。":case "未知战利品种类。":case "当前没有商店。":case "没有活动挑战。":
                case "卡牌报价实例无效。":case "卡牌附魔不合法。":case "折现报价无效。":case "未知商品类型。":
                case "没有可以附魔的卡牌。":case "服务不能以此方式购买。":case GameSession.UnknownDieUpgrade:case "没有合法的卡牌候选。":
                    return UnavailableShopReason16;
                default:return reason;
            }
        }

        private void QueueCommandRejection16(SessionCommand cmd,string reason)
        {
            string shown=null;
            if(cmd.kind==CommandKind.Buy||cmd.kind==CommandKind.Sell||cmd.kind==CommandKind.Study||cmd.kind==CommandKind.RefreshControllers||cmd.kind==CommandKind.CustomDieUpgrade)
            {
                // v1.1.1 (W7b): a self-selected upgrade has no offer; its stand-in carries the upgrade id for the wording.
                var offer=cmd.kind==CommandKind.CustomDieUpgrade?new ShopOffer{offerId="",contentId=cmd.upgradeId,category="die_upgrade",groupId=""}:ViewState?.shop?.offers.FirstOrDefault(o=>o.offerId==cmd.offerId);
                string formatted=PlayerShopReason16(reason,offer,cmd.targetDieId,CommandFaces111(cmd).FirstOrDefault());
                if(formatted!=reason)shown=formatted;
                if(shown==UnavailableShopReason16)Debug.LogWarning("商店操作被拒："+reason);
            }
            QueueFormattedNotice16(reason,true,shown);
        }

        private void InspectOffer(ShopOffer offer)
        {
            // V1.1 W14 (SHOP_LAYOUT 7): the shelf's face upgrades and 删除骰子 are chosen on the table; a gift group's face
            // upgrade (铁匠铺, the loot's 骰面工坊) keeps the dice sheet until W15.
            if(string.IsNullOrEmpty(offer.groupId)&&(offer.category=="die_upgrade"||offer.contentId=="O04")&&ViewState.phase=="Shop"){BeginFacePick14(offer);return;}
            if(!string.IsNullOrEmpty(offer.groupId)&&offer.category=="die_upgrade"){InspectLootUpgrade15(offer);return;}
            // v1.1 (G3): a card you already own is bought like any other; the copy is added, nothing is replaced.
            if(offer.category=="new_die")
            {
                ShowNewDieOffer07(offer);return;
            }
            if (offer.category == "controller" && CardDetails114(offer.controller, offer, false)) return;
            var p=Art07Modal(NameOf(offer.contentId),480,180,960,720);
            bool hand=offer.category=="hand_upgrade";
            if(hand)HandArt119(p,offer.contentId,24,104,184);else DetailArt119(p,offer.contentId,KindWord119(offer.contentId)??"商品",24,104,184);
            TermChips119(p,hand?HandTerms119(offer.contentId):GoodTerms119(offer.contentId),new Rect(24,352,184,252),()=>InspectOffer(offer));
            var list=PaperDetailScroll071(p,"OfferDetail",240,104,696,492);float y=0;
            if(hand)DetailHand118(list,offer,ref y,664);
            else
            {
                DetailGood119(list,offer.contentId,ref y,664);
                DetailRows118(list,"Rules118","说明",MoreRows118(offer.contentId),ref y,664);
            }
            if(offer.category=="controller")
            {
                Art07DetailSection(list,"Enchant","附魔",EnchantLabel(offer.controller.enchantmentId),ref y,672,true);
                string offerState=Art07OfferState(offer.controller,forDetails:true);
                Art07DetailSection(list,"Capacity","买下后",ControllerPurchaseText(offer)+(offerState.Length==0?"":"\n"+offerState),ref y,672,true);
            }
            // V1.1 W14 (UI_REWRITES Shop.cs:134): what the purchase does, in the player's words.
            else DetailRows118(list,"Category","买下后",new[]{offer.category=="consumable"?$"放进道具栏（现在 {ViewState.inventory.Count}/{ViewState.consumableSlots}）":"马上生效，整局有效"},ref y,664);
            string error=PlayerShopReason16(Session.PurchaseError(offer.offerId),offer);
            // v1.1 (W09): gold with thousands separators, "金币" instead of 余额 (text proposal 2.2); W14: 价格：5 金币（你有 7）.
            DetailRows118(list,"Price","价格",new[]{!string.IsNullOrEmpty(offer.groupId)?"免费":Session.GetOfferPrice(offer)+" 金币（你有 "+PlayerNumberFormat.Gold(ViewState.gold)+"）",error},ref y,664);
            list.sizeDelta=new Vector2(list.sizeDelta.x,y+16);
            UiKit.ActionButton(p,"ConfirmPurchase",offer.sold?(string.IsNullOrEmpty(offer.groupId)?"已购买":"已领取"):!string.IsNullOrEmpty(offer.groupId)?"免费领取":"花 "+Session.GetOfferPrice(offer)+" 金币购买",24,628,912,64,()=>{CloseModal();Send(new SessionCommand{kind=CommandKind.Buy,offerId=offer.offerId});},UiKit.Gold,error==null&&!IsBusy);
        }
        private void ShowStudy() => StudyPicker114();
        private void TargetDie(ShopOffer offer,string selectedDie,float scrollPosition=1)
        {
            DrawDiceSheet07(selectedDie,offer,null,scrollPosition);
        }
        private void PreviewFacePurchase(ShopOffer offer,DieInstance die,string faceId)
        {
            DrawDiceSheet07(die.dieId,offer,faceId,1);
        }
    }
}
