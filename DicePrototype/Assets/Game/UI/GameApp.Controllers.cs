using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private readonly Dictionary<string,RectTransform> controllerRects=new Dictionary<string,RectTransform>();
        private string draggedController;
        private int controllerInsertion=-1;
        private RectTransform dragGhost, dragBlocker;
        private bool controllerOrderPanel;
        public bool IsControllerDragging => draggedController!=null||shelf118!=null;
        private bool CanReorderControllers => ViewState!=null&&(ViewState.phase=="Shop"||ViewState.phase=="StagePreview")&&!IsBusy&&!Session.HasPendingSave;
        private MimicBinding[] ViewBindings => ViewState.stage.started&&ViewState.phase!="Shop"&&ViewState.phase!="StagePreview"?ViewState.stage.mimicBindings:null;
        private AbilitySource[] controllerSourceCache;
        private AbilitySource[] ViewSources => controllerSourceCache??(controllerSourceCache=ControllerRules.ResolveSources(ViewState.controllers.ToArray(), ViewBindings, ViewDisabled10, ViewState.trait));
        /// <summary>v0.9: the current value of a held card whose value changes, or null for other abilities. v1.1.1 (W7a):
        /// in the card's own words - "加成 +1.5", "得分 ×1.25", "基础分 +15", "本关明星点数 4" (CardValue111).</summary>
        private string GrowthText09(string abilityId,ControllerDynamicState state,int star=1)=>CardValue111(abilityId,state,true,star);
        /// <summary>v0.9 C100: before a stage starts, the controllers the altars will destroy when it does.</summary>
        private System.Collections.Generic.HashSet<string> AltarVictims09()
        {
            var victims=new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            if(ViewState==null||(ViewState.phase!="Shop"&&ViewState.phase!="StagePreview"))return victims;
            foreach(var pair in ControllerRules.AltarPlan(ViewState.controllers))victims.Add(pair.Value);
            return victims;
        }
        private string ControllerStateLabel(ControllerInstance c,bool detail=false)
        {
            var source=ViewSources.FirstOrDefault(s=>s.emitterId==c.instanceId);
            // v1.1.2 (W7 U2, U3): a card drawn by DisableRandomPerHand is off for this hand only; no disable is announced
            // ahead of a boss stage, so no reorder hint goes with it (the altar's stays).
            string text=AltarVictims09().Contains(c.instanceId)?"下一关开始时被左侧的祭坛摧毁（可拖动调序避开）":DisabledThisHand112(c.instanceId)?HandDisabledHover112:DisabledNow10(c.instanceId)?"本关被首领减益封住，没有任何效果":"";
            if(c.definitionId=="C41")
            {
                var target=(ViewBindings??ControllerRules.FreezeBindings(ViewState.controllers)).FirstOrDefault(b=>b.sourceInstanceId==c.instanceId)?.targetInstanceId;
                // v1.1 (W09): the copied card is named (by its position when needed), never shown by instance id.
                var neighbor=ViewState.controllers.FirstOrDefault(x=>x.instanceId==target);
                string copy;
                if(source?.abilityId!=null)
                {
                    bool chain=source.stateOwnerId!=target;
                    copy=detail && chain && neighbor!=null
                        ?"右边："+CardPosition11(ViewState.controllers,target)+" "+NameOf(neighbor.definitionId)
                            +"\n实际复制："+CardPosition11(ViewState.controllers,source.stateOwnerId)+" "+NameOf(source.abilityId)
                        :detail?"复制：右边的"+NameOf(source.abilityId):"复制："+NameOf(source.abilityId);
                    if(detail && (source.abilityId=="C45" || GrowthText09(source.abilityId,source.state)!=null))
                        copy+="\n成长与状态来自："+CardPosition11(ViewState.controllers,source.stateOwnerId);
                }
                else copy=string.IsNullOrEmpty(target)?"右边没有卡":
                    ViewState.stage?.destroyedControllerIds?.Contains(target)==true?"复制对象已损坏":"右边的卡不能复制";
                text=string.IsNullOrEmpty(text)?copy:text+" · "+copy;
            }
            if(source?.abilityId=="C45")text+=(text.Length>0?" · ":"")+(source.state.activeColor=="red"?"当前红":"当前蓝");
            // v1.1.1: 人员流动 is an ordinary growth card now; every changing value reads in the card's own words.
            // v1.1.6 (W7c): at the star the source reads (a one-star mimic of a diamond reads one star, RULES_DELTA 2.5).
            string growth=CurrentValue111(GrowthText09(source?.abilityId,source?.state,source?.star??1));
            if(growth!=null)text+=(text.Length>0?" · ":"")+growth;
            if(detail&&growth!=null&&ControllerRules.HasGrowth(source.abilityId))
            {
                long catchup=source.state.growthCatchup;
                if(catchup>0)text+="（含买入时的起步补偿 "+(source.star==2?CardFaceView116.GrowthGain(Config,source.abilityId,2,new ControllerDynamicState{growthCatchup=catchup},false):GrowthStep111(source.abilityId,catchup))+"）";
                if(GrowthHalved111&&source.state.growth>0)text+="\n首领减益：本关长出的部分只算一半";
            }
            // v1.1.1 section 6: the cultivation tag, the free slot and the faces rewritten; the real resale price beside them.
            string cultivation=detail?CultivationText111(c):IsCultivation111(c.definitionId)?(ControllerRules.FreeCultivationInstanceId(ViewState.controllers,Config)==c.instanceId?"养成卡 · 不占栏位":"养成卡"):null;
            if(cultivation!=null)text+=(text.Length>0?(detail?"\n":" · "):"")+cultivation;
            bool cultivationPrice=IsCultivation111(c.definitionId)&&(c.state?.cultivationFacesChanged??0)>=Config.cultivationFacesPerSaleBonus;
            if(c.state!=null&&(c.state.saleBonus>0||cultivationPrice)&&c.definitionId!="C52"&&c.definitionId!="C41")text+=(text.Length>0?" · ":"")+"卖价 "+OwnedSalePrice10(c);
            if(source?.abilityId=="C05")text+=(text.Length>0?" · ":"")+(ViewState.hand?.c05UsedEmitterIds.Contains(c.instanceId)==true?"本手已用":"本手可用");
            if(source?.abilityId=="C43")text+=(text.Length>0?" · ":"")+"上次 "+NameOf(ViewState.previousPrimaryHandId);
            if(c.definitionId=="C52"||c.definitionId=="C41")text+=(text.Length>0?" · ":"")+"卖价 "+OwnedSalePrice10(c);
            return text;
        }
        private string CompactControllerState(ControllerInstance item)
        {string state=ControllerStateLabel(item);return state.Length==0?"":" · "+(state.Length>10?state.Substring(0,10)+"…":state);}
        private sealed class DragSlot114
        {
            public string id;
            public RectTransform card;
            public Transform parent;
            public int sibling;
            public Vector2 rest, start, target;
            public Rect bounds;
            public RectTransform viewport;
            public TextMeshProUGUI ordinal;
        }

        private readonly List<DragSlot114> dragSlots114 = new List<DragSlot114>();
        private Vector2 grabbed114, landingFrom114;
        private RectTransform emptySlot114, consequence114;
        private string[] dropOrder114;
        private bool landing114;
        private int sourceSlot114;
        private double shuffleAt114, landingAt114;

        private void AttachControllerDrag(UnityEngine.UI.Button button, ControllerInstance item)
        {
            var card = (RectTransform)button.transform;
            controllerRects[item.instanceId] = card;
            var pointer = UiKit.Component<DiePointer>(button.gameObject);
            pointer.clicked = pointer.dragStart = pointer.dragged = pointer.dragEnd = null;
            if (!CanReorderControllers)
            {
                // V1.1.8 (A8): in a stage the order is fixed; a drag says so instead of doing nothing.
                if (PlayPhase11) pointer.dragStart = e => RefuseCardDrag118(card, e);
                return;
            }
            void Drag(PointerEventData e)
            {
                if (e.button != PointerEventData.InputButton.Left || landing114 || !CanReorderControllers) return;
                if (draggedController == null)
                {
                    if ((ScreenToDesign(e.position) - ScreenToDesign(e.pressPosition)).sqrMagnitude <= 64) return;
                    BeginControllerDrag114(item, card, e);
                }
                if (draggedController == item.instanceId) UpdateControllerDrag(e);
            }
            pointer.dragStart = Drag;
            pointer.dragged = Drag;
            pointer.dragEnd = e =>
            {
                if (draggedController != item.instanceId || landing114) return;
                UpdateControllerDrag(e);
                e.eligibleForClick = false;
                if (sellHover118)
                {
                    // V1.1.8 (A9): the card goes back to its place and the sale asks as it does from the card's page.
                    CancelControllerDrag();
                    Art07ConfirmControllerSale(item, true);
                    return;
                }
                LandController114(controllerInsertion);
            };
        }

        private Vector2 OverlayPosition114(Vector3 world)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, RectTransformUtility.WorldToScreenPoint(null, world), null, out var p);
            return p;
        }

        private void BeginControllerDrag114(ControllerInstance item, RectTransform card, PointerEventData e)
        {
            draggedController = item.instanceId;
            e.eligibleForClick = false;
            dragSlots114.Clear();
            foreach (var owned in ViewState.controllers)
            {
                if (!controllerRects.TryGetValue(owned.instanceId, out var r) || !r.gameObject.activeInHierarchy) continue;
                var corners = new Vector3[4];
                r.GetWorldCorners(corners);
                var top = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[1]));
                var bottom = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[3]));
                var scroll = r.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                dragSlots114.Add(new DragSlot114 { id = owned.instanceId, card = r, parent = r.parent, sibling = r.GetSiblingIndex(),
                    rest = r.anchoredPosition, start = r.anchoredPosition, target = r.anchoredPosition,
                    bounds = Rect.MinMaxRect(top.x, top.y, bottom.x, bottom.y), viewport = scroll != null ? scroll.viewport : null,
                    ordinal = r.Find("Ordinal")?.GetComponent<TextMeshProUGUI>() });
            }
            sourceSlot114 = dragSlots114.FindIndex(slot => slot.id == item.instanceId && slot.card == card);
            if (sourceSlot114 < 0)
            {
                // A rebuilt or closed panel may still own a queued pointer event.
                draggedController = null;
                dragSlots114.Clear();
                return;
            }
            controllerInsertion = sourceSlot114;
            var source = dragSlots114[sourceSlot114];
            RectTransformUtility.ScreenPointToLocalPointInRectangle(card, e.pressPosition, null, out grabbed114);
            if (art07Tooltip != null) art07Tooltip.gameObject.SetActive(false);
            // The card itself moves, preserving its exact art, value, enchantment and text.
            emptySlot114 = Surface11(source.parent, "DragVacancy114", source.rest.x, -source.rest.y, card.rect.width, card.rect.height, "ui_slot_inventory", UiKit.PanelLight);
            dragBlocker = UiKit.Box(overlay, "DragBlocker", 0, 0, 1920, 1080, Color.clear, true);
            dragGhost = card;
            ShowSellPlate118(item);
            card.SetParent(overlay, false);
            card.SetAsLastSibling();
            // V1.1.8 (A8): the card grows and swings with its own speed (SwingCard118), not at a fixed angle.
            HoldCard118(OverlayPointer118(e));
            CardShadow118(card);
        }

        private void UpdateControllerDrag(PointerEventData e)
        {
            heldPointer118 = OverlayPointer118(e);
            SwingCard118(dragGhost, grabbed114, heldScale118, 0);
            var point = ScreenToDesign(e.position);
            AimSellPlate118(point);
            int target = -1;
            for (int i = 0; i < dragSlots114.Count; i++)
            {
                var slot = dragSlots114[i];
                if (slot.viewport != null && !RectTransformUtility.RectangleContainsScreenPoint(slot.viewport, e.position)) continue;
                var area = slot.bounds;
                if (point.y < area.yMin || point.y > area.yMax || point.x < area.xMin || point.x > area.xMax)
                {
                    // The narrow gap between neighbours belongs to the same insertion boundary.
                    if (i + 1 >= dragSlots114.Count || point.y < area.yMin || point.y > area.yMax ||
                        point.x <= area.xMax || point.x >= dragSlots114[i + 1].bounds.xMin ||
                        Mathf.Abs(area.yMin - dragSlots114[i + 1].bounds.yMin) > 2) continue;
                }
                int boundary = point.x > area.center.x ? i + 1 : i;
                target = boundary > sourceSlot114 ? boundary - 1 : boundary;
                break;
            }
            // V1.1.7 N1-B: over the trait, or the gap right of it, a card goes before the first card; nothing goes before the trait.
            if (target < 0 && TryCardBounds07(ControllerRules.TraitSourceId, out var trait) && point.y >= trait.yMin && point.y <= trait.yMax && point.x >= trait.xMin && point.x <= dragSlots114[0].bounds.xMin) target = 0;
            SetControllerVacancy114(target);
            if (consequence114 != null && consequence114.gameObject.activeSelf) PositionDragConsequence114();
        }

        private void PositionDragConsequence114()
        {
            // The lifted card swings and grows; the paper stands by the card as it hangs at rest, so its words hold still.
            Vector2 low = heldPointer118 + (dragGhost.rect.min - grabbed114) * HeldSize118;
            float top = heldPointer118.y + (dragGhost.rect.yMax - grabbed114.y) * HeldSize118;
            const float gap = 5;
            Rect safe = overlay.rect;
            Vector2 size = consequence114.rect.size;
            float x = Mathf.Clamp(low.x, safe.xMin + gap, safe.xMax - gap - size.x);
            float below = low.y - gap;
            float y = below - size.y >= safe.yMin + gap ? below : top + gap + size.y;
            y = Mathf.Clamp(y, safe.yMin + gap + size.y, safe.yMax - gap);
            consequence114.anchoredPosition = new Vector2(x - safe.xMin, y - safe.yMax);
        }

        private void SetControllerVacancy114(int target)
        {
            if (target == controllerInsertion) return;
            controllerInsertion = target;
            int vacancy = target < 0 ? sourceSlot114 : target;
            var order = dragSlots114.ToList();
            var moving = order[sourceSlot114];
            order.RemoveAt(sourceSlot114);
            order.Insert(vacancy, moving);
            for (int i = 0; i < order.Count; i++)
            {
                var slot = order[i];
                if (slot.ordinal != null) slot.ordinal.text = (i + 1).ToString();
                slot.start = slot.card.anchoredPosition;
                slot.target = dragSlots114[i].rest;
            }
            emptySlot114.anchoredPosition = dragSlots114[vacancy].rest;
            shuffleAt114 = Time.unscaledTimeAsDouble;
            TickControllerDrag114();
            UpdateDragConsequence114(target);
        }

        private string[] CandidateOrder114(int index)
        {
            var ids = ViewState.controllers.Select(c => c.instanceId).ToList();
            string neighbour = dragSlots114[index].id;
            if (neighbour != draggedController)
            {
                ids.Remove(draggedController);
                ids.Insert(ids.IndexOf(neighbour) + (index > sourceSlot114 ? 1 : 0), draggedController);
            }
            return ids.ToArray();
        }

        private void UpdateDragConsequence114(int target)
        {
            if (consequence114 != null) consequence114.gameObject.SetActive(false);
            if (target < 0 || target == sourceSlot114) return;
            string[] ids = CandidateOrder114(target);
            var cards = ids.Select(id => ViewState.controllers.First(c => c.instanceId == id)).ToList();
            var changes = new List<string>();
            int capacity = Session.CapacityForOrder(ids);
            if (capacity != Session.EffectiveCapacity) changes.Add("提交栏 " + Session.EffectiveCapacity + " → " + capacity + " 格");
            var original = ControllerRules.ResolveSources(ViewState.controllers.ToArray(), null, null, ViewState.trait);
            foreach (var mimic in ControllerRules.ResolveSources(cards.ToArray(), null, null, ViewState.trait).Where(s => s.emitterDefinitionId == "C41"))
            {
                var prior = original.FirstOrDefault(s => s.emitterId == mimic.emitterId);
                if (prior?.stateOwnerId != mimic.stateOwnerId || prior?.abilityId != mimic.abilityId)
                    changes.Add(NameOf("C41") + " → " + (mimic.abilityId == null ? "无" : NameOf(mimic.abilityId)));
            }
            if (changes.Count == 0) return;
            consequence114 = UiKit.PaperFrame(overlay, "DragConsequence114", 0, 0, 320, 34 * changes.Count + 12, UiKit.Paper);
            UiKit.Text(consequence114, "Change", string.Join("\n", changes), 8, 4, 304, 34 * changes.Count, 20, LabelOn11(consequence114, UiKit.Ink));
        }

        private void LandController114(int target)
        {
            if (landing114) return;
            if (target < 0) SetControllerVacancy114(-1);
            landing114 = true;
            dropOrder114 = target >= 0 ? CandidateOrder114(target) : null;
            controllerInsertion = target >= 0 ? target : sourceSlot114;
            landingAt114 = Time.unscaledTimeAsDouble;
            landingFrom114 = dragGhost.anchoredPosition;
            HideSellPlate118();
            if (consequence114 != null) consequence114.gameObject.SetActive(false);
            TickControllerDrag114();
        }

        private void TickControllerDrag114()
        {
            if (dragGhost == null || !IsControllerDragging) return;
            float move = reduced ? 1 : Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - shuffleAt114) / .12));
            foreach (var slot in dragSlots114)
                if (slot.card != dragGhost) slot.card.anchoredPosition = Vector2.Lerp(slot.start, slot.target, move);
            if (!landing114) return;
            var dest = dragSlots114[controllerInsertion];
            float t = reduced ? 1 : Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - landingAt114) / .10));
            var stationary = (RectTransform)dest.parent;
            Vector2 local = new Vector2(stationary.rect.xMin, stationary.rect.yMax) + dest.rest;
            dragGhost.anchoredPosition = Vector2.Lerp(landingFrom114, OverlayPosition114(stationary.TransformPoint(local)), t);
            dragGhost.localRotation = Quaternion.Euler(0, 0, reduced ? 0 : heldRoll118 * (1 - t));
            dragGhost.localScale = Vector3.one * (reduced ? 1 : Mathf.Lerp(heldScale118, 1, t));
            if (t < 1) return;
            var result = dropOrder114;
            CancelControllerDrag();
            if (result != null) CommitControllerOrder(result);
        }

        /// <summary>V1.1.8: the swing of the held card, once per frame.</summary>
        private void SwingController118(float seconds)
        {
            if (dragGhost == null || landing114) return;
            SwingCard118(dragGhost, grabbed114, HeldSize118, seconds);
            if (consequence114 != null && consequence114.gameObject.activeSelf) PositionDragConsequence114();
        }

        public void CancelControllerDrag()
        {
            CancelShelfDrag118();
            HideSellPlate118();
            if (dragGhost != null && dragSlots114.Count > 0)
            {
                var origin = dragSlots114[sourceSlot114];
                dragGhost.SetParent(origin.parent, false);
                dragGhost.SetSiblingIndex(origin.sibling);
                dragGhost.localScale = Vector3.one;
                dragGhost.localRotation = Quaternion.identity;
                dragGhost.Find("DragShadow114")?.gameObject.SetActive(false);
                for (int i = 0; i < dragSlots114.Count; i++)
                {
                    var slot = dragSlots114[i];
                    slot.card.anchoredPosition = slot.rest;
                    if (slot.ordinal != null) slot.ordinal.text = (i + 1).ToString();
                }
            }
            if (consequence114 != null) consequence114.gameObject.SetActive(false);
            if (emptySlot114 != null) emptySlot114.gameObject.SetActive(false);
            if (dragBlocker != null) dragBlocker.gameObject.SetActive(false);
            dragSlots114.Clear();
            dragGhost = null;
            consequence114 = null;
            draggedController = null;
            controllerInsertion = -1;
            dropOrder114 = null;
            landing114 = false;
        }

        private void CommitControllerOrder(string[] ids)
        {
            bool reopen=controllerOrderPanel;
            if(ids.SequenceEqual(ViewState.controllers.Select(c=>c.instanceId)))return;
            var result=Send(new SessionCommand{kind=CommandKind.ReorderControllers,controllerIds=ids});
            if(result.accepted){PlaySound("reorder");if(reopen)ShowControllerOrder();}
        }
        private void MoveController(string id,int direction)
        {
            if(!CanReorderControllers)return;var ids=ViewState.controllers.Select(c=>c.instanceId).ToList();int index=ids.IndexOf(id),to=index+direction;
            if(index<0||to<0||to>=ids.Count)return;ids.RemoveAt(index);ids.Insert(to,id);CommitControllerOrder(ids.ToArray());
        }
        public void ShowControllerOrder()
        {
            controllerOrderPanel=true;controllerRects.Clear();
            var p=OpenModal("卡牌顺序");
            UiKit.Text(p,"OrderHint",CanReorderControllers?"拖到空位放下，Esc 或右键取消；顺序从左到右":"在商店或选关页调整顺序",40,94,1500,70,24,UiKit.Muted);
            var list=UiKit.Scroll(p,"OrderList",40,180,1500,535,Math.Max(535,((ViewState.controllers.Count+2)/3)*175));
            for(int i=0;i<ViewState.controllers.Count;i++)
            {
                var c=ViewState.controllers[i];float x=(i%3)*490,y=(i/3)*175;
                var b=UiKit.Button(list,"OrderCard"+c.instanceId,NameOf(c.definitionId)+(c.star==2?" · "+CardFaceView116.DiamondWord:"")+" · "+EnchantsShort116(c)+"\n"+ControllerStateLabel(c),x,y,470,105,()=>ShowController(c,ViewState.phase=="Shop"));
                var label = b.GetComponentInChildren<TextMeshProUGUI>();
                label.fontSize = 21;
                label.rectTransform.offsetMin += new Vector2(54, 0);
                var ordinal = UiKit.Text(b.transform, "Ordinal", (i + 1).ToString(), 8, 8, 42, 42, 21, LabelOn11(b.targetGraphic as UnityEngine.UI.Image), TextAlignmentOptions.Center);
                ordinal.raycastTarget = false;
                AttachControllerDrag(b,c);
                UiKit.Button(list,"MoveLeft"+c.instanceId,"←",x,y+115,225,60,()=>MoveController(c.instanceId,-1),CanReorderControllers&&i>0);
                UiKit.Button(list,"MoveRight"+c.instanceId,"→",x+245,y+115,225,60,()=>MoveController(c.instanceId,1),CanReorderControllers&&i<ViewState.controllers.Count-1);
            }
            if(ViewState.controllers.Count==0)UiKit.Text(list,"EmptyControllers","当前没有卡牌。",20,20,1400,80,28,UiKit.Muted);
        }
        private void OnApplicationFocus(bool focused){if(!focused){FinishLootReveal15();CancelControllerDrag();CancelDieDrag07();if(IsBusy)SkipVisual();}}
    }
}
