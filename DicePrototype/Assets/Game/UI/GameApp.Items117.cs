using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    /// <summary>
    /// v1.1.7 S2 (F7): the items of the play screen show whether they can be used now. The answer, and the words of a refusal, are
    /// the session's (GameSession.ItemUseError); the interface only adds that it is busy. A usable item is lit by a gold edge, a
    /// refused one is dimmed under its lock. On the first hand of a boss stage a usable 破咒符 is pointed out once.
    /// </summary>
    public sealed partial class GameApp
    {
        public const string CharmHintText117="现在可以解除本关首领的减益",CharmHintPref117="v117.charmHintClosed";
        private const string Charm117="I08",ItemWait117="等待当前操作完成。";
        private const float ItemDim117=.45f;

        /// <summary>Why this item cannot be used now, or null when it can. A drawn view that is not the live state (the frozen
        /// table behind the settlement) is asked about itself; a selection belongs to the live state only. N1-E 2: what the rules
        /// say of the item itself comes first; <paramref name="selection"/> is true when only the dice that are selected and not
        /// locked yet stand in the way.</summary>
        private string ItemRefusal117(OwnedItem item,out bool selection)
        {
            selection=false;if(IsBusy||Session.HasPendingSave)return ItemWait117;
            string refused=Session.ItemUseErrorIn(ViewState,item.instanceId);
            if(refused!=null||Session.PendingIds.Length==0)return refused;
            selection=true;return Session.ItemUseError(item.instanceId);
        }
        private string ItemRefusal117(OwnedItem item)=>ItemRefusal117(item,out _);
        /// <summary>N1-E 3: what the title of the items says of a stage that forbids them: 破咒符 while one that is held would be
        /// accepted now, else that they are forbidden. Asked of the rules alone, so it does not change while the interface is busy.</summary>
        private string ItemsForbiddenTitle117()=>ViewState.inventory.Any(i=>i.contentId==Charm117&&Session.ItemUseErrorIn(ViewState,i.instanceId)==null)?" · 只能用"+NameOf(Charm117):" · 本关禁用";
        /// <summary>The lit edge of a usable item: plain gold behind its cell, 4 units larger on every side (two neighbours stay 4
        /// units apart) with the corners notched. It takes no sprite of the style: around a cell of 64 units the open ring broke into
        /// dashes, and the comic style's block has a black edge of its own.</summary>
        private void ItemReady117(OwnedItem item,float x,float y,float size)
        {
            const float outside=4;bool pointed=item==CharmToPoint117();
            var gold=CueOn11(main.Find("Resources11") as RectTransform,UiKit.Gold);
            var edge=UiKit.Rect(main,"ItemReady117_"+item.instanceId,x-outside,y-outside,size+2*outside,size+2*outside);
            void Piece(string name,float px,float py,float w,float h)
            {
                var pulse=UiKit.Component<Art072Pulse>(UiKit.Box(edge,name,px,py,w,h,gold).gameObject);
                pulse.enabled=pointed;if(pointed)pulse.Configure(gold);
            }
            Piece("Middle",outside,0,size,size+2*outside);Piece("Left",0,outside,outside,size);Piece("Right",size+outside,outside,outside,size);
        }
        /// <summary>The cell and picture of a refused item. Its lock and its count are drawn afterwards and keep their colours.</summary>
        private static void DimItem117(Button cell)
        {
            foreach(var image in cell.GetComponentsInChildren<Image>(false)){var c=image.color;image.color=new Color(c.r*ItemDim117,c.g*ItemDim117,c.b*ItemDim117,c.a);}
        }

        // ---- the hint beside 破咒符 ----
        private string CharmStage117=>ViewState.runId+"|"+ViewState.stage.stageIndex;
        /// <summary>The 破咒符 to point out: the first one the session would accept now (it accepts one only before the first roll of
        /// a boss stage whose modifier is in force), unless the hint was closed in this stage.</summary>
        private OwnedItem CharmToPoint117()
        {
            if(!PlayPhase11)return null;
            foreach(var item in ViewState.inventory)
                if(item.contentId==Charm117)return ItemRefusal117(item)==null&&CharmHintClosed117!=CharmStage117?item:null;
            return null;
        }
        /// <summary>The stage whose hint was closed last, read from the preferences once: a read takes about 3 ms here, and the
        /// items are drawn on every refresh.</summary>
        private string CharmHintClosed117=>charmHintClosed117??(charmHintClosed117=PlayerPrefs.GetString(CharmHintPref117,""));
        private string charmHintClosed117;
        private void CloseCharmHint117()
        {
            charmHintClosed117=CharmStage117;PlayerPrefs.SetString(CharmHintPref117,charmHintClosed117);PlayerPrefs.Save();Refresh();
        }
        /// <summary>A small paper at the right end of the score strip, next to the items. Before the first roll of a stage the strip
        /// holds one centred line, and no die rests there.</summary>
        private void DrawCharmHint117()
        {
            if(CharmToPoint117()==null)return;
            var l=L11;const float h=76,icon=44,close=60,pad=14,gap=10;
            var paper=UiKit.Frame(main,"CharmHint117",0,0,10,h,UiKit.Paper,UiKit.Ink);
            var text=NoWrap11(UiKit.Text(paper,"CharmHintText117",CharmHintText117,pad+icon+gap,0,10,h-6,UiKit.ReadableSize114(23,17),LabelOn11(paper,UiKit.Ink),TextAlignmentOptions.MidlineLeft));
            text.fontStyle=FontStyles.Bold;
            float textW=Mathf.Ceil(text.GetPreferredValues(CharmHintText117).x)+2,w=pad+icon+gap+textW+gap+close+pad;
            text.rectTransform.sizeDelta=new Vector2(textW,h-6);
            paper.anchoredPosition=new Vector2(l.tray.xMax-4-w,-(l.chips.y-8));paper.sizeDelta=new Vector2(w,h);
            Icon(paper,Charm117,pad,(h-6-icon)*.5f,icon);
            UiKit.ActionButton(paper,"DismissCharmHint117","×",w-pad-close,(h-6-close)*.5f,close,close,CloseCharmHint117,UiKit.Paper);
        }
    }
}
