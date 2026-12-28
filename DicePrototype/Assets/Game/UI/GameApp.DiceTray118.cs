using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8 (docs/specs/v118/DEV_PLAN.md, A and B1): a selected die stands in the submission tray at once. A click or a drag
    // puts it there, a click or a drag takes it back; 重掷 and 提交 lock what stands there first. Presentation only: the
    // selection is the session's own pending list, and the commands sent are the same ConfirmLocks, Roll, Submit and Reorder.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- the setting (DEV_PLAN A6)
        public const string ConfirmLocksKey118="art118.confirmLocks";
        /// <summary>单独确认锁定: 重掷 and 提交 wait until the selected dice are locked with their own button (V1.1.7's way).</summary>
        private bool confirmLocks118;

        // ---------------------------------------------------------------- where dice stand
        private struct DiePose118{public Vector2 at;public float scale;}
        private readonly Dictionary<int,Rect> traySlots118=new Dictionary<int,Rect>();
        private readonly Dictionary<string,float> dieScales118=new Dictionary<string,float>(StringComparer.Ordinal);
        private static readonly string[] NoDice118=Array.Empty<string>();
        private bool SelectingPhase118=>PlayPhase11&&ViewState.phase=="Selecting"&&ViewState.hand!=null&&!IsPresenting07;
        /// <summary>The selected dice that stand in the tray, in order: as many as the tray has free places for.</summary>
        private string[] Seated118()
            =>!SelectingPhase118||Session.PendingIds.Length==0?NoDice118:Session.PendingIds.Take(Math.Max(0,ViewState.stage.capacity-ViewState.hand.orderedLockedIds.Count)).ToArray();
        /// <summary>A die of the tray: about 101 x 127 units per unit of scale, at the slot's left edge below the "+N" band (38
        /// units), clear of the front lip and of the right column.</summary>
        private float SlotDieScale118(Rect slot)=>Mathf.Min(1.1f,Mathf.Min((slot.width-36-LockedDieLeftInset11)/101f,(slot.height-6-6-38)/127f));
        private Vector2 SlotDieCenter118(Rect slot,float scale)=>new Vector2(slot.x+LockedDieLeftInset11+50.5f*scale,slot.y+38+63.5f*scale);
        private bool DiceMotion118=>!reduced&&!instant07;
        /// <summary>The interface dice of the screen layer (a dialog has its own table).</summary>
        private DiceTable AloftDice118=>uiDiceLayer073!=null?uiDiceLayer073.Dice:null;

        /// <summary>Turns the tray to the page a die stands on, when it has more than eight places.</summary>
        private void ShowSlotOf118(string id)
        {
            int order=Array.IndexOf(Session.PendingIds,id);
            if(order<0)return;
            int slot=ViewState.hand.orderedLockedIds.Count+order;
            if(slot<ViewState.stage.capacity)slotPage=slot/8;
        }

        // ---------------------------------------------------------------- selecting with a click or a key
        private void ToggleDie118(string id)
        {
            if(modal||IsBusy||draggedDie07!=null)return;
            var from=DiePoses118();
            if(!Session.TogglePending(id))return;
            ShowSlotOf118(id);
            SelectionChanged118(from);
        }
        private void ClearSelection118()
        {
            var from=DiePoses118();
            Session.ClearPending();
            SelectionChanged118(from);
        }
        private void SelectionChanged118(Dictionary<string,DiePose118> from)
        {
            presentationAudio07?.PlayCue("SFX_UI_PRESS");
            Refresh();
            Fly118(from);
        }

        // ---------------------------------------------------------------- lock, then roll or submit (A4)
        private CommandKind? chained118;
        private string chainedHand118;
        private bool CanRoll118
        {
            get
            {
                var s=ViewState;
                if(s?.hand==null||IsBusy||Session.HasPendingSave||confirmLocks118&&Session.PendingIds.Length>0)return false;
                int inTray=s.hand.orderedLockedIds.Count+Session.PendingIds.Length;
                return s.hand.rollsRemaining>0&&inTray<s.dice.Count&&inTray<=s.stage.capacity&&!TollShort112(ViewRollToll112);
            }
        }
        private bool CanSubmit118
        {
            get
            {
                var s=ViewState;
                if(s?.hand==null||IsBusy||Session.HasPendingSave||confirmLocks118&&Session.PendingIds.Length>0)return false;
                int inTray=s.hand.orderedLockedIds.Count+Session.PendingIds.Length;
                return s.hand.hasRolled&&inTray>0&&inTray<=s.stage.capacity&&s.stage.remainingSubmissions>0;
            }
        }
        /// <summary>The 重掷 and 提交 of the action row and of the keyboard. With dice selected they are locked first, by the same
        /// command the 锁定 button sends; the second command follows when the padlocks are on.</summary>
        private void PlayAction118(CommandKind kind)
        {
            if(Session.PendingIds.Length==0||confirmLocks118){Send(new SessionCommand{kind=kind});return;}
            if(IsBusy)return;
            if(kind==CommandKind.Roll?!CanRoll118:!CanSubmit118)
            {
                // Nothing may be locked for an action that cannot follow.
                QueueNotice07(CannotFollow118(kind),true);PlaySound("reject");Refresh();return;
            }
            chained118=kind;chainedHand118=ViewState.hand.handId;
            if(!Send(new SessionCommand{kind=CommandKind.ConfirmLocks}).accepted){chained118=null;return;}
            RunChained118();
        }
        private string CannotFollow118(CommandKind kind)
        {
            var s=ViewState;int over=s.hand.orderedLockedIds.Count+Session.PendingIds.Length-s.stage.capacity;
            if(over>0)return "提交栏放不下，少选 "+over+" 颗";
            if(kind!=CommandKind.Roll)return "现在不能提交";
            if(s.hand.rollsRemaining<=0)return "这一手不能再掷了";
            return TollShort112(ViewRollToll112)?"金币不够付过路费":"骰子都选进来了，直接提交";
        }
        /// <summary>Sends the second command of a pair once the first one is done. True when it was sent.</summary>
        private bool RunChained118()
        {
            if(!chained118.HasValue||IsBusy||modal)return false;
            if(inMenu){chained118=null;return false;}
            var kind=chained118.Value;chained118=null;
            if(Session.HasPendingSave||Session.StateView?.hand?.handId!=chainedHand118)return false;
            Send(new SessionCommand{kind=kind});
            return true;
        }

        // ---------------------------------------------------------------- a die in flight between the pool and the tray (B1)
        private sealed class Flight118
        {
            public DieInstance die;public DieHandState result;
            public DiePose118 from,now;public float elapsed,seconds,arc,lean;
        }
        private readonly Dictionary<string,Flight118> flights118=new Dictionary<string,Flight118>(StringComparer.Ordinal);
        private readonly List<string> landed118=new List<string>();
        public bool DiceFlying118=>flights118.Count>0;
        private Dictionary<string,DiePose118> DiePoses118()
        {
            var poses=new Dictionary<string,DiePose118>(StringComparer.Ordinal);
            foreach(var pair in dieCenters)
                poses[pair.Key]=flights118.TryGetValue(pair.Key,out var flight)?flight.now:new DiePose118{at=pair.Value,scale=dieScales118.TryGetValue(pair.Key,out float size)?size:1};
            return poses;
        }
        /// <summary>Starts a flight for every die that changed between the pool and the tray in the redraw just made. Dice that
        /// only moved up inside their own row keep the table's layout animation.</summary>
        private void Fly118(Dictionary<string,DiePose118> from,string dropped=null)
        {
            if(!DiceMotion118||modal||!SelectingPhase118||AloftDice118==null){FinishFlights118();return;}
            foreach(var pair in dieCenters)
            {
                if(!from.TryGetValue(pair.Key,out var start))continue;
                bool drop=pair.Key==dropped;
                if(!drop&&Mathf.Abs(start.at.y-pair.Value.y)<120)continue;
                var die=ViewState.dice.FirstOrDefault(d=>d.dieId==pair.Key);
                var result=ViewState.hand.currentResults.FirstOrDefault(r=>r.dieId==pair.Key);
                if(die==null||result==null)continue;
                float speed=fast?.5f:1;
                flights118[pair.Key]=new Flight118{die=die,result=result,from=start,now=start,seconds=(drop?.10f:.20f)*speed,arc=drop?0:46,lean=pair.Value.x>=start.at.x?-1:1};
            }
            TickFlights118(0);
        }
        private void TickFlights118(float seconds)
        {
            if(flights118.Count==0)return;
            if(modal||inMenu||AloftDice118==null){FinishFlights118();return;}
            landed118.Clear();
            foreach(var pair in flights118)
            {
                var flight=pair.Value;string id=pair.Key;
                if(!dieCenters.TryGetValue(id,out var to)||!dieScales118.TryGetValue(id,out float size)){landed118.Add(id);continue;}
                flight.elapsed+=seconds;
                float t=Mathf.Clamp01(flight.elapsed/Mathf.Max(.001f,flight.seconds)),eased=t*t*(3-2*t),hump=4*t*(1-t);
                flight.now=new DiePose118{at=Vector2.LerpUnclamped(flight.from.at,to,eased)-new Vector2(0,flight.arc*hump),scale=Mathf.LerpUnclamped(flight.from.scale,size,eased)*(1+(flight.arc>0?.14f:0)*hump)};
                if(t>=1){landed118.Add(id);continue;}
                table.Veil118(id,true);
                AloftDice118.DisplayAloft118(flight.die,flight.result,flight.now.at,flight.now.scale,flight.arc>0?flight.lean*11*hump:0,0);
            }
            foreach(string id in landed118)LandDie118(id,flights118[id].arc>0?1.12f:1.05f);
        }
        private void LandDie118(string id,float peak)
        {
            flights118.Remove(id);AloftDice118?.HideOne118(id);
            table.Veil118(id,false);table.Land118(id,peak,fast?.06f:.12f);
            int order=Array.IndexOf(Seated118(),id);
            if(order>=0&&traySlots118.TryGetValue(ViewState.hand.orderedLockedIds.Count+order,out var slot))GlowSlot118(slot);
        }
        /// <summary>Puts every flying die down where it belongs: before a command, a dialog or another screen.</summary>
        private void FinishFlights118()
        {
            if(flights118.Count==0)return;
            foreach(string id in flights118.Keys.ToArray()){flights118.Remove(id);AloftDice118?.HideOne118(id);table.Veil118(id,false);}
        }
        private void GlowSlot118(Rect slot)
        {
            var ring=UiKit.Ring(main,"SlotGlow118",slot.x-3,slot.y-3,slot.width+6,slot.height+6,UiKit.Gold);
            ring.GetComponent<Image>().raycastTarget=false;
            UiKit.Component<FadeOut118>(ring.gameObject).Play(UiKit.Gold,.28f);
        }

        // ---------------------------------------------------------------- a selected die in its slot (A2)
        private void DrawSeatedDie118(DieInstance die,DieHandState result,int index,Rect slot)
        {
            string id=die.dieId;float scale=SlotDieScale118(slot);var center=SlotDieCenter118(slot,scale);
            table.Display(die,result,center,scale,true);
            dieCenters[id]=center;dieScales118[id]=scale;
            var ring=UiKit.Ring(main,"PendingRing"+id,slot.x,slot.y,slot.width,slot.height,UiKit.Gold);
            UiKit.Component<Art072Pulse>(ring.gameObject).Configure(UiKit.Gold);
            var hit=UiKit.Box(main,"Die_"+id,slot.x+2,slot.y+36,slot.width-6,slot.height-38,Color.clear,true);
            var pointer=UiKit.Component<DiePointer>(hit.gameObject);
            pointer.clicked=e=>{if(modal||IsBusy||draggedDie07!=null)return;if(e.button==PointerEventData.InputButton.Right)ShowDie(id);else ToggleDie118(id);};
            BindDieDrag118(pointer,die,result);
            UiKit.Component<Art07DieHover>(hit.gameObject).Bind(table,id,!modal&&!IsBusy);
            SlotFlipTag112(id,result,slot);
            var column=new Rect(slot.x+slot.width-32,slot.y+40,28,slot.height-48);
            DieBadges11(die,result,center,0,0,false,true,new Rect(column.x,slot.y+66,column.width,slot.height-100));
        }
        /// <summary>The place a selected die left in the pool: a dashed outline; a click brings the die back.</summary>
        private void DrawPoolGap118(string id,Vector2 center,float scale)
        {
            float w=scale*88,h=scale*104;
            var gap=UiKit.Box(main,"PoolGap118_"+id,center.x-w*.5f,center.y-h*.5f+6,w,h,Color.clear,true);
            var line=UiKit.OnFelt(UiKit.Ghost);line.a*=.8f;
            UiKit.Component<DashedFrame117>(UiKit.Rect(gap,"Dashes",0,0,w,h).gameObject).Configure(line,2.5f);
            var pointer=UiKit.Component<DiePointer>(gap.gameObject);
            pointer.dragStart=pointer.dragged=pointer.dragEnd=null;
            pointer.clicked=e=>{if(e.button==PointerEventData.InputButton.Left)ToggleDie118(id);};
        }
        // ---------------------------------------------------------------- dragging (A1, A3)
        private sealed class Rider118
        {
            public DieInstance die;public DieHandState result;public int slot;
            public Vector2 center;public float scale,offset,speed;
            public RectTransform[] parts;public Vector2[] rests;
        }
        private sealed class Drag118
        {
            public string id;public DieInstance die;public DieHandState result;
            public bool locked,seated;public int source;
            public Vector2 grab,aim,at,speed;public float homeScale,scale,scaleSpeed,roll,rollSpeed,pitch,pitchSpeed;
            public int target=-1;public bool swap;
            public readonly List<Rider118> riders=new List<Rider118>();
        }
        private Drag118 drag118;
        /// <summary>The tray place (from 0) a dragged die would take if it were let go now, or -1.</summary>
        public int DragTarget118=>drag118?.target??-1;
        private bool CanDragDie118=>!modal&&!IsBusy&&draggedDie07==null&&Session!=null&&!Session.HasPendingSave&&SelectingPhase118;

        private void BindDieDrag118(DiePointer pointer,DieInstance die,DieHandState result)
        {
            string id=die.dieId;
            pointer.dragStart=e=>
            {
                if(e.button!=PointerEventData.InputButton.Left||!CanDragDie118||result==null||!result.hasRolled)return;
                e.eligibleForClick=false;BeginDieDrag118(die,result,ScreenToDesign(e.pressPosition));AimDieDrag118(ScreenToDesign(e.position));
            };
            pointer.dragged=e=>{if(draggedDie07==id)AimDieDrag118(ScreenToDesign(e.position));};
            pointer.dragEnd=e=>
            {
                if(draggedDie07!=id)return;
                e.eligibleForClick=false;AimDieDrag118(ScreenToDesign(e.position));DropDie118();
            };
        }
        private void BeginDieDrag118(DieInstance die,DieHandState result,Vector2 pressed)
        {
            FinishFlights118();table.FinishLayoutTransitions();
            string id=die.dieId;var locked=ViewState.hand.orderedLockedIds;var seated=Seated118();
            var center=dieCenters[id];float scale=dieScales118.TryGetValue(id,out float size)?size:1;
            // The die is held where it was gripped; a press far from it (a driven test pointer) holds it by its middle.
            var grab=center-pressed;if(grab.magnitude>160*scale)grab=Vector2.zero;
            var drag=new Drag118{id=id,die=die,result=result,locked=locked.Contains(id),seated=seated.Contains(id),grab=grab,aim=center,at=center,homeScale=scale,scale=scale};
            drag.source=drag.locked?locked.IndexOf(id):drag.seated?locked.Count+Array.IndexOf(seated,id):-1;
            draggedDie07=id;drag118=drag;
            var tray=locked.Concat(seated).ToArray();
            for(int i=0;i<tray.Length;i++)
            {
                if(tray[i]==id||!traySlots118.TryGetValue(i,out var slot)||!dieCenters.TryGetValue(tray[i],out var at))continue;
                var rider=new Rider118{die=ViewState.dice.First(d=>d.dieId==tray[i]),result=ViewState.hand.currentResults.First(r=>r.dieId==tray[i]),slot=i,center=at,scale=dieScales118.TryGetValue(tray[i],out float s)?s:1};
                rider.parts=SlotParts118(slot).ToArray();rider.rests=rider.parts.Select(p=>p.anchoredPosition).ToArray();
                drag.riders.Add(rider);
            }
            if(drag.source>=0&&traySlots118.TryGetValue(drag.source,out var own))
                foreach(var part in SlotParts118(own))if(part.name!="Die_"+id)part.gameObject.SetActive(false);
            if(drag.source<0)
            {
                DrawPoolGap118(id,center,scale);
                var l=L11;var invite=UiKit.Ring(main,"TrayInvite118",l.rail.x-3,l.rail.y-3,l.rail.width+6,l.rail.height+6,UiKit.Gold);
                UiKit.Component<Art072Pulse>(invite.gameObject).Configure(UiKit.Gold);
            }
            // The hit stays the drag's owner and keeps the pointer.
            main.Find("Die_"+id)?.SetAsLastSibling();
            table.SetHoveredDie07(id,false);
            presentationAudio07?.PlayCue("SFX_UI_PRESS");
            TickDieDrag118(0);
        }
        /// <summary>What travels with the die of a slot: everything drawn for it, not the slot's own frame, number and lip.</summary>
        private IEnumerable<RectTransform> SlotParts118(Rect slot)
        {
            for(int i=0;i<main.childCount;i++)
            {
                if(!(main.GetChild(i) is RectTransform part)||!part.gameObject.activeSelf)continue;
                if(part.name.StartsWith("Slot",StringComparison.Ordinal)||part.name.StartsWith("EmptySlot",StringComparison.Ordinal)||part.name.StartsWith("Sealed",StringComparison.Ordinal))continue;
                var size=part.sizeDelta;if(size.x>slot.width+24||size.y>slot.height+24)continue;
                var middle=new Vector2(part.anchoredPosition.x+size.x*(.5f-part.pivot.x),-part.anchoredPosition.y+size.y*(part.pivot.y-.5f));
                if(slot.Contains(middle))yield return part;
            }
        }
        private void AimDieDrag118(Vector2 pointer)
        {
            var drag=drag118;if(drag==null)return;
            drag.aim=pointer+drag.grab;
            int target=TraySlotAt118(drag,out bool swap);
            if(target==drag.target&&swap==drag.swap)return;
            drag.target=target;drag.swap=swap;
            var invite=main.Find("TrayInvite118");if(invite!=null)invite.gameObject.SetActive(drag.source<0&&target<0);
            var mark=main.Find("DropSlot118");
            if(target<0||!traySlots118.TryGetValue(target,out var slot)){if(mark!=null)mark.gameObject.SetActive(false);main.Find("DropSwap118")?.gameObject.SetActive(false);return;}
            var ring=UiKit.Ring(main,"DropSlot118",slot.x-4,slot.y-4,slot.width+8,slot.height+8,UiKit.Gold).GetComponent<Image>();
            ring.pixelsPerUnitMultiplier=.5f;
            if(swap){var tag=TagChip112("DropSwap118","替换",Mathf.Ceil(Body11(16)*1.25f)+6,Body11(16),UiKit.Gold,slot.width-8,out _);Place112(tag,new Vector2(slot.x+4,slot.y+2));}
            else main.Find("DropSwap118")?.gameObject.SetActive(false);
            if(drag.id!=null)main.Find("Die_"+drag.id)?.SetAsLastSibling();
        }
        /// <summary>The place under a dragged die. A locked die moves among the locked ones, a selected or a pool die among the
        /// selected ones behind them; into a full tray it takes the place of the selected die under it.</summary>
        private int TraySlotAt118(Drag118 drag,out bool swap)
        {
            swap=false;var l=L11;
            if(drag.aim.y<l.rail.y-60||drag.aim.y>l.rail.yMax+80||drag.aim.x<l.info.x||drag.aim.x>l.rail.xMax+60)return -1;
            int locked=ViewState.hand.orderedLockedIds.Count,low=0,high=locked-1;
            if(!drag.locked)
            {
                int others=Seated118().Count(id=>id!=drag.id),capacity=ViewState.stage.capacity;
                low=locked;high=locked+others;
                if(high>capacity-1){high=capacity-1;swap=others>0;}
                if(low>high){swap=false;return -1;}
            }
            int best=-1;float near=float.MaxValue;
            foreach(var pair in traySlots118)
            {
                if(pair.Key<low||pair.Key>high)continue;
                float distance=Mathf.Abs(pair.Value.center.x-drag.aim.x);
                if(distance<near){near=distance;best=pair.Key;}
            }
            if(best<0)swap=false;
            return best;
        }
        private void TickDieDrag118(float seconds)
        {
            var drag=drag118;if(drag==null)return;
            bool still=!DiceMotion118;var before=drag.at;
            float over=drag.target>=0&&traySlots118.TryGetValue(drag.target,out var slot)?SlotDieScale118(slot)*1.16f:drag.homeScale*1.08f;
            if(still){drag.at=drag.aim;drag.scale=over/1.08f;drag.roll=drag.pitch=0;}
            else if(seconds>0)
            {
                drag.at=Vector2.SmoothDamp(drag.at,drag.aim,ref drag.speed,.045f,Mathf.Infinity,seconds);
                drag.scale=Mathf.SmoothDamp(drag.scale,over,ref drag.scaleSpeed,.07f,Mathf.Infinity,seconds);
                var travel=(drag.at-before)/Mathf.Max(.001f,seconds);
                drag.roll=Mathf.SmoothDamp(drag.roll,Mathf.Clamp(-travel.x*.012f,-16,16),ref drag.rollSpeed,.08f,Mathf.Infinity,seconds);
                drag.pitch=Mathf.SmoothDamp(drag.pitch,Mathf.Clamp(-travel.y*.010f,-12,12),ref drag.pitchSpeed,.08f,Mathf.Infinity,seconds);
            }
            table.Veil118(drag.id,true);
            AloftDice118.DisplayAloft118(drag.die,drag.result,drag.at,drag.scale,drag.roll,drag.pitch);
            var shade=UiKit.Template("ui_die_shadow");
            if(shade!=null)
            {
                float w=118*drag.scale;
                var shadow=UiKit.Box(main,"DragShadow118",drag.at.x-w*.5f+12,drag.at.y+50*drag.scale-w*.25f+20,w,w*.5f,Color.white).GetComponent<Image>();
                shadow.sprite=shade;shadow.type=Image.Type.Simple;shadow.raycastTarget=false;
            }
            int k=slotPage*8; // the riders are the dice of the page of the tray that is shown (a debug tray has more than one)
            for(int i=0;i<8;i++){var dots=main.Find("EmptySlot"+(slotPage*8+i));if(dots!=null)dots.localScale=Vector3.one;}
            foreach(var rider in drag.riders)
            {
                int place=k++,gap=drag.target>=0?drag.target:drag.locked?drag.source:int.MaxValue;
                if(!drag.swap&&place>=gap)place++;
                // The three dots of an empty place step aside for the die that slides over them.
                if(place!=rider.slot){var dots=main.Find("EmptySlot"+place);if(dots!=null)dots.localScale=Vector3.zero;}
                float goal=traySlots118.TryGetValue(place,out var to)&&traySlots118.TryGetValue(rider.slot,out var home)?to.x-home.x:0;
                float moved=still?goal:seconds>0?Mathf.SmoothDamp(rider.offset,goal,ref rider.speed,.05f,Mathf.Infinity,seconds):rider.offset;
                if(Mathf.Approximately(moved,rider.offset))continue;
                rider.offset=moved;
                table.DisplayDragged(rider.die,rider.result,rider.center+new Vector2(moved,0),rider.scale);
                for(int i=0;i<rider.parts.Length;i++)rider.parts[i].anchoredPosition=rider.rests[i]+new Vector2(moved,0);
            }
        }
        private void DropDie118()
        {
            var drag=drag118;if(drag==null)return;
            var from=new Dictionary<string,DiePose118>(StringComparer.Ordinal){[drag.id]=new DiePose118{at=drag.at,scale=drag.scale}};
            int target=drag.target;
            EndDieDrag118();
            if(drag.locked)
            {
                if(target>=0&&target!=drag.source)
                {
                    var order=ViewState.hand.orderedLockedIds.ToList();order.RemoveAt(drag.source);order.Insert(target,drag.id);
                    // The session takes no command while dice are selected; the selection is put down for the reorder and taken up again.
                    var chosen=Session.PendingIds;Session.ClearPending();
                    float duration=table.LayoutDuration;table.LayoutDuration=.10f;
                    try{Send(new SessionCommand{kind=CommandKind.Reorder,dieIds=order.ToArray()});}finally{table.LayoutDuration=duration;}
                    // A save that failed takes no selection: it waits for the retry or the way back (TakeUpSelection118).
                    if(chosen.Length>0){if(Session.SelectPending(chosen))Refresh();else heldSelection118=chosen;}
                }
                else RedrawAfterDrag118();
            }
            else
            {
                var order=Session.PendingIds.Where(id=>id!=drag.id).ToList();
                if(target>=0)
                {
                    int at=target-ViewState.hand.orderedLockedIds.Count;
                    if(drag.swap&&at<order.Count)order[at]=drag.id;else order.Insert(Mathf.Clamp(at,0,order.Count),drag.id);
                }
                // A die that was too many for the tray stays selected when it is let go over the pool.
                else if(drag.source<0&&Session.PendingIds.Contains(drag.id))order=Session.PendingIds.ToList();
                Session.SelectPending(order);ShowSlotOf118(drag.id);
                presentationAudio07?.PlayCue("SFX_UI_PRESS");RedrawAfterDrag118();
            }
            Fly118(from,drag.id);
        }
        private string[] heldSelection118;
        /// <summary>The selection put down for a reorder whose save failed, once that save is settled; nothing in the menu.</summary>
        private void TakeUpSelection118()
        {
            if(heldSelection118==null||!inMenu&&Session.HasPendingSave)return;
            var held=heldSelection118;heldSelection118=null;
            if(!inMenu)Session.SelectPending(held);
        }
        private void RedrawAfterDrag118(){float duration=table.LayoutDuration;table.LayoutDuration=.10f;try{Refresh();}finally{table.LayoutDuration=duration;}}
        /// <summary>Ends the drag itself: nothing is sent and nothing is redrawn.</summary>
        private void EndDieDrag118()
        {
            var drag=drag118;drag118=null;draggedDie07=null;
            if(drag==null)return;
            AloftDice118?.HideOne118(drag.id);table.Veil118(drag.id,false);
        }
        private void CancelDieDrag07(bool redraw=true)
        {
            var drag=drag118;if(drag==null){draggedDie07=null;return;}
            var from=new Dictionary<string,DiePose118>(StringComparer.Ordinal){[drag.id]=new DiePose118{at=drag.at,scale=drag.scale}};
            EndDieDrag118();
            if(!redraw)return;
            RedrawAfterDrag118();Fly118(from,drag.id);
        }
    }

    /// <summary>V1.1.8: a mark that fades out and puts itself away. Under reduced motion it never shows.</summary>
    public sealed class FadeOut118:MonoBehaviour
    {
        private Graphic graphic;private Color color;private float seconds,elapsed=-1;
        public void Play(Color from,float duration)
        {
            graphic=GetComponent<Graphic>();color=from;seconds=Mathf.Max(.01f,duration);elapsed=0;
            if(UiKit.ReducedMotion){elapsed=-1;gameObject.SetActive(false);return;}
            Apply();
        }
        private void LateUpdate(){if(elapsed<0)return;elapsed+=Time.unscaledDeltaTime;Apply();}
        private void Apply()
        {
            float t=Mathf.Clamp01(elapsed/seconds);
            graphic.color=new Color(color.r,color.g,color.b,color.a*(1-t));
            if(t<1)return;
            elapsed=-1;gameObject.SetActive(false);
        }
        private void OnDisable(){elapsed=-1;}
    }
}
