using System;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8 (docs/specs/v118/DEV_PLAN.md, A8 and A9): a held card swings from the point it is held at; a card of the shelf is
    // bought by dragging it into 我的构筑 and an owned card sold by dragging it onto the 卖出 plate (which asks as before).
    // Presentation only: the commands are the ones the 购买 and 卖出 buttons send.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- the swing of a held card
        private Vector2 heldPointer118,heldBefore118;
        private float heldRoll118,heldRollSpeed118,heldScale118=1,heldScaleSpeed118;
        private const float HeldSize118=1.08f;
        private void HoldCard118(Vector2 pointer){heldPointer118=heldBefore118=pointer;heldRoll118=heldRollSpeed118=heldScaleSpeed118=0;heldScale118=1;}
        /// <summary>Turns a held card by its own speed, around the held point: that point stays under the pointer.</summary>
        private void SwingCard118(RectTransform card,Vector2 grab,float size,float seconds)
        {
            if(reduced){heldRoll118=0;heldScale118=size<1?size:1;}
            else if(seconds>0)
            {
                float speed=(heldPointer118.x-heldBefore118.x)/seconds;
                heldRoll118=Mathf.SmoothDamp(heldRoll118,Mathf.Clamp(-speed*.011f,-14,14),ref heldRollSpeed118,.09f,Mathf.Infinity,seconds);
                heldScale118=Mathf.SmoothDamp(heldScale118,size,ref heldScaleSpeed118,.05f,Mathf.Infinity,seconds);
                heldBefore118=heldPointer118;
            }
            card.localRotation=Quaternion.Euler(0,0,heldRoll118);card.localScale=Vector3.one*heldScale118;
            card.anchoredPosition=heldPointer118-(Vector2)(card.localRotation*Vector3.Scale(grab,card.localScale));
        }
        private RectTransform CardShadow118(RectTransform card)
        {
            var shade=UiKit.Box(card,"DragShadow114",6,9,card.rect.width,card.rect.height,UiKit.Shadow);
            shade.SetAsFirstSibling();return shade;
        }
        private Vector2 OverlayPointer118(PointerEventData e)
        {RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay,e.position,null,out var p);return p;}

        // ---------------------------------------------------------------- a card that may not move (A8)
        /// <summary>In a stage the order is fixed: a drag shakes the card and says so.</summary>
        private void RefuseCardDrag118(RectTransform card,PointerEventData e)
        {
            if(e.button!=PointerEventData.InputButton.Left||IsBusy||modal&&!controllerOrderPanel)return;
            e.eligibleForClick=false;
            if(art07Tooltip!=null)art07Tooltip.gameObject.SetActive(false);
            UiKit.Component<CardShake118>(card.gameObject).Play(card.anchoredPosition);
            PlaySound("reject");QueueNotice07("对局中不能换顺序",true);
        }

        // ---------------------------------------------------------------- the 卖出 plate (A9)
        private RectTransform sellPlate118;private bool sellHover118;
        private Rect SellRect118=>S14.leave;
        private void ShowSellPlate118(ControllerInstance item)
        {
            sellPlate118=null;sellHover118=false;
            if(ViewState.phase!="Shop"||modal||FacePickActive14)return;
            var r=SellRect118;long gold=Session.GetControllerSalePrice(item.instanceId)+Session.GetControllerSaleBonus(item.instanceId);
            sellPlate118=Surface11(overlay,"SellPlate118",r.x,r.y,r.width,r.height,"ui_section_panel",UiKit.Section(UiKit.Panel));
            var ring=UiKit.Ring(sellPlate118,"Ring",-3,-3,r.width+6,r.height+6,UiKit.Gold);UiKit.Component<Art072Pulse>(ring.gameObject).Configure(UiKit.Gold);
            PlateWords118(sellPlate118,"卖出","+"+PlayerNumberFormat.Gold(gold),true);
        }
        /// <summary>The word and, after a coin, the amount, centred on a plate.</summary>
        private void PlateWords118(RectTransform plate,string word,string amount,bool coin)
        {
            const float size=30,icon=36,gap=10;Vector2 box=plate.sizeDelta;float line=Line11(size);Color ink=LabelOn11(plate,UiKit.TextColor);
            var label=NoWrap11(UiKit.Text(plate,"Word",word,0,(box.y-line)*.5f,box.x,line,size,ink,TextAlignmentOptions.MidlineLeft));
            float wordW=label.GetPreferredValues(word).x,amountW=0;TextMeshProUGUI number=null;
            if(amount!=null)
            {
                number=NoWrap11(UiKit.Text(plate,"Amount",amount,0,(box.y-line)*.5f,box.x,line,size,CueOn11(plate,UiKit.Gold),TextAlignmentOptions.MidlineLeft));
                amountW=number.GetPreferredValues(amount).x;
            }
            float all=wordW+(coin?gap+icon:0)+(amount!=null?gap+amountW:0),x=(box.x-all)*.5f;
            label.rectTransform.anchoredPosition=new Vector2(x,label.rectTransform.anchoredPosition.y);x+=wordW+gap;
            if(coin)
            {
                var image=UiKit.Box(plate,"Coin",x,(box.y-icon)*.5f,icon,icon,Color.white).GetComponent<Image>();
                image.sprite=UiKit.Template("ui_icon_coin");image.preserveAspect=true;image.raycastTarget=false;x+=icon+gap;
            }
            if(number!=null)number.rectTransform.anchoredPosition=new Vector2(x,number.rectTransform.anchoredPosition.y);
        }
        private void AimSellPlate118(Vector2 point)
        {
            if(sellPlate118==null)return;
            var r=SellRect118;bool over=point.x>=r.x-12&&point.x<=r.xMax+16&&point.y>=r.y-16;
            if(over==sellHover118)return;
            sellHover118=over;
            sellPlate118.GetComponent<Image>().color=over?Color.Lerp(UiKit.Section(UiKit.Panel),UiKit.Gold,.28f):UiKit.Section(UiKit.Panel);
            var ink=LabelOn11(sellPlate118,UiKit.TextColor);sellPlate118.Find("Word").GetComponent<TextMeshProUGUI>().color=ink;
            sellPlate118.Find("Amount").GetComponent<TextMeshProUGUI>().color=CueOn11(sellPlate118,UiKit.Gold);
            if(over)presentationAudio07?.PlayCue("SFX_UI_PRESS");
        }
        private void HideSellPlate118(){if(sellPlate118!=null)sellPlate118.gameObject.SetActive(false);sellPlate118=null;sellHover118=false;}

        // ---------------------------------------------------------------- a good of the shelf (A9)
        private sealed class ShelfDrag118
        {
            public ShopOffer offer;public RectTransform card;public Transform parent;public int sibling;public Vector2 rest,grab;
            public string refusal;public bool over,landing;public float landed;public Vector2 landFrom;public float landRoll,landScale;
        }
        private ShelfDrag118 shelf118,dropped118;
        public bool ShelfDragging118=>shelf118!=null;
        /// <summary>Makes a card or an item of the shelf something that can be carried into 我的构筑.</summary>
        private void AttachShelfDrag118(Component good,ShopOffer offer)
        {
            var card=(RectTransform)good.transform;var pointer=UiKit.Component<DiePointer>(good.gameObject);
            pointer.clicked=pointer.dragStart=pointer.dragged=pointer.dragEnd=null;
            if(offer.sold)return;
            pointer.dragStart=e=>
            {
                if(e.button!=PointerEventData.InputButton.Left||modal||IsBusy||shelf118!=null||draggedController!=null||Session.HasPendingSave||FacePickActive14)return;
                e.eligibleForClick=false;BeginShelfDrag118(offer,card,e);AimShelf118(e);
            };
            pointer.dragged=e=>{if(shelf118!=null&&shelf118.card==card&&!shelf118.landing)AimShelf118(e);};
            pointer.dragEnd=e=>{if(shelf118==null||shelf118.card!=card||shelf118.landing)return;e.eligibleForClick=false;AimShelf118(e);DropShelf118();};
        }
        private void BeginShelfDrag118(ShopOffer offer,RectTransform card,PointerEventData e)
        {
            // The entrance and the hover may still hold the card; it is taken from where it rests.
            if(main.TryGetComponent<Art07ShopEntrance>(out var entrance)&&entrance.IsPlaying)entrance.Complete();
            if(art07Tooltip!=null)art07Tooltip.gameObject.SetActive(false);
            var d=shelf118=new ShelfDrag118{offer=offer,card=card,parent=card.parent,sibling=card.GetSiblingIndex(),rest=card.anchoredPosition,refusal=ShopAvailability14(offer)};
            RectTransformUtility.ScreenPointToLocalPointInRectangle(card,e.pressPosition,null,out d.grab);
            HoldCard118(OverlayPointer118(e));
            var gap=UiKit.Rect(card.parent,"ShelfGap118",d.rest.x,-d.rest.y,card.rect.width,card.rect.height);
            UiKit.Component<DashedFrame117>(gap.gameObject).Configure(Alpha14(UiKit.OnFelt(UiKit.Muted),.7f),2);
            dragBlocker=UiKit.Box(overlay,"DragBlocker",0,0,1920,1080,Color.clear,true);
            var b=S14.build;bool can=string.IsNullOrEmpty(d.refusal);Color tint=can?UiKit.Gold:UiKit.Danger;
            var ring=UiKit.Ring(overlay,"BuyZone118",b.x-3,b.y-3,b.width+6,b.height+6,tint);UiKit.Component<Art072Pulse>(ring.gameObject).Configure(tint);
            DrawBuyHint118();
            card.SetParent(overlay,false);card.SetAsLastSibling();CardShadow118(card);
            presentationAudio07?.PlayCue("SFX_UI_PRESS");
        }
        private void DrawBuyHint118()
        {
            var d=shelf118;var b=S14.build;bool can=string.IsNullOrEmpty(d.refusal);
            string text=can?(d.over?"松手买下":"拖到这里买下"):d.refusal.StartsWith("还差",StringComparison.Ordinal)?d.refusal+" 金币":d.refusal;
            const float size=24;float w=PreferredWidth11(text,size)+56;
            var chip=Surface11(overlay,"BuyHint118",b.center.x-w*.5f,b.y-30,w,48,"ui_chip_formula",can?UiKit.Gold:UiKit.Danger);
            TabLabel11(chip,"Text",text,size,LabelOn11(chip,UiKit.Ink));
            if(d.card.parent==overlay)d.card.SetAsLastSibling();
        }
        private void AimShelf118(PointerEventData e)
        {
            var d=shelf118;heldPointer118=OverlayPointer118(e);SwingCard118(d.card,d.grab,heldScale118,0);
            var b=S14.build;var point=ScreenToDesign(e.position);bool over=point.y>=b.y-28&&point.x<=b.xMax+16;
            if(over==d.over)return;
            d.over=over;DrawBuyHint118();if(over&&string.IsNullOrEmpty(d.refusal))presentationAudio07?.PlayCue("SFX_UI_PRESS");
        }
        private void TickShelfDrag118(float seconds,bool cancel)
        {
            var d=shelf118;if(d==null)return;
            if(cancel&&!d.landing)LandShelf118();
            if(!d.landing){SwingCard118(d.card,d.grab,d.over?.62f:1.05f,seconds);return;}
            d.landed+=seconds;float t=reduced?1:Mathf.Clamp01(d.landed/.14f),eased=1-(1-t)*(1-t);
            var parent=(RectTransform)d.parent;
            Vector2 home=OverlayPosition114(parent.TransformPoint(new Vector2(parent.rect.xMin,parent.rect.yMax)+d.rest));
            d.card.anchoredPosition=Vector2.Lerp(d.landFrom,home,eased);d.card.localRotation=Quaternion.Euler(0,0,d.landRoll*(1-eased));d.card.localScale=Vector3.one*Mathf.Lerp(d.landScale,1,eased);
            if(t>=1)CancelShelfDrag118();
        }
        private void LandShelf118()
        {
            var d=shelf118;d.landing=true;d.landed=0;d.landFrom=d.card.anchoredPosition;d.landRoll=heldRoll118;d.landScale=heldScale118;ClearShelfMarks118(true);
        }
        private void DropShelf118()
        {
            var d=shelf118;
            if(!d.over){LandShelf118();return;}
            if(!string.IsNullOrEmpty(d.refusal)){PlaySound("reject");LandShelf118();return;}
            // The purchase is shown from where the card was let go: the committed picture is taken there (PrepareTransactionVisual07),
            // then the card goes back to its place under the redraw.
            ClearShelfMarks118(false);shelf118=null;dropped118=d;
            try{Art07BuyOffer(d.offer);}finally{ReturnDropped118();}
        }
        private void ReturnDropped118(){var d=dropped118;dropped118=null;if(d!=null)ReturnShelfCard118(d);}
        private static void ReturnShelfCard118(ShelfDrag118 d)
        {
            if(d.card==null||d.parent==null)return;
            d.card.SetParent(d.parent,false);d.card.SetSiblingIndex(d.sibling);
            d.card.anchoredPosition=d.rest;d.card.localRotation=Quaternion.identity;d.card.localScale=Vector3.one;
            d.card.Find("DragShadow114")?.gameObject.SetActive(false);
            d.parent.Find("ShelfGap118")?.gameObject.SetActive(false);
        }
        private void ClearShelfMarks118(bool keepBlocker)
        {
            overlay.Find("BuyZone118")?.gameObject.SetActive(false);overlay.Find("BuyHint118")?.gameObject.SetActive(false);
            if(!keepBlocker&&dragBlocker!=null)dragBlocker.gameObject.SetActive(false);
        }
        private void CancelShelfDrag118()
        {
            var d=shelf118;if(d==null)return;
            shelf118=null;ClearShelfMarks118(false);ReturnShelfCard118(d);
        }
    }

    /// <summary>V1.1.8: a short sideways shake of a card that may not be moved. Under reduced motion the card stands still.</summary>
    public sealed class CardShake118:MonoBehaviour
    {
        private const float Seconds=.32f;
        private Vector2 rest;private float elapsed=-1;
        public bool Playing=>elapsed>=0;
        public void Play(Vector2 at)
        {
            if(elapsed<0)rest=at;
            elapsed=UiKit.ReducedMotion?-1:0;
        }
        private void LateUpdate()
        {
            if(elapsed<0)return;
            elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/Seconds);
            ((RectTransform)transform).anchoredPosition=rest+new Vector2(Mathf.Sin(t*Mathf.PI*6)*9*(1-t),0);
            if(t>=1){elapsed=-1;((RectTransform)transform).anchoredPosition=rest;}
        }
        private void OnDisable(){if(elapsed<0)return;elapsed=-1;((RectTransform)transform).anchoredPosition=rest;}
    }
}
