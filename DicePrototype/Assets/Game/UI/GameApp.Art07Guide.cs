using DiceCraft.Core;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.8: the paper guide of V0.7 to V1.1.7 has gone (GameApp.Guide118 has its place). What stays here: where a named element
    // of the screen stands, and the one-time hints of the hint line.
    public sealed partial class GameApp
    {
        private string boundaryTip07;
        public const string ZeroRollHintKey07="art07.hint.zero_rolls",RandomHintKey07="art07.hint.c53_preview",QualifiedHintKey07="art07.hint.qualified_continue";
        private RectTransform GuideElement07(string name)
        {
            for(int i=0;i<main.childCount;i++)
            {
                var child=main.GetChild(i) as RectTransform;
                if(child!=null&&child.gameObject.activeInHierarchy&&child.name==name)return child;
            }
            return null;
        }
        private Rect GuideBounds07(RectTransform rect)
        {
            var corners=new Vector3[4];rect.GetWorldCorners(corners);
            Vector2 low=new Vector2(float.MaxValue,float.MaxValue),high=new Vector2(float.MinValue,float.MinValue);
            for(int i=0;i<4;i++)
            {
                Vector3 local=main.InverseTransformPoint(corners[i]);var point=new Vector2(local.x,-local.y);
                low=Vector2.Min(low,point);high=Vector2.Max(high,point);
            }
            // S2 (F5): cards that are still rising into the shop count at their resting place, or the arrow would end inside them.
            Vector2 rest=main.TryGetComponent<Art07ShopEntrance>(out var entrance)?entrance.ToRest117(rect):Vector2.zero;
            if(main.TryGetComponent<Art07StageCardsMotion>(out var stages))rest+=stages.ToRest118(rect);
            return Rect.MinMaxRect(low.x+rest.x,low.y-rest.y,high.x+rest.x,high.y-rest.y);
        }
        private bool DrawBoundaryTip07()
        {
            if(inMenu||modal||ViewState==null||IsDebugWorkspace||IsBusy||Session.HasPendingSave)return false;
            if(ViewState.phase!="HandReady"&&ViewState.phase!="Selecting"){boundaryTip07=null;return false;}
            bool zero=ViewState.hand!=null&&ViewState.hand.hasRolled&&ViewState.hand.rollsRemaining==0;
            bool random=ViewSources.Any(source=>source.abilityId=="C53");
            bool qualified=ViewState.stage.qualified&&ViewState.stage.remainingSubmissions>0;
            if(boundaryTip07==ZeroRollHintKey07&&!zero||boundaryTip07==RandomHintKey07&&!random||boundaryTip07==QualifiedHintKey07&&!qualified)boundaryTip07=null;
            if(string.IsNullOrEmpty(boundaryTip07))
            {
                if(zero&&PlayerPrefs.GetInt(ZeroRollHintKey07,0)==0)boundaryTip07=ZeroRollHintKey07;
                else if(random&&PlayerPrefs.GetInt(RandomHintKey07,0)==0)boundaryTip07=RandomHintKey07;
                else if(qualified&&PlayerPrefs.GetInt(QualifiedHintKey07,0)==0)boundaryTip07=QualifiedHintKey07;
            }
            if(string.IsNullOrEmpty(boundaryTip07) || main.Find("Clear")?.gameObject.activeSelf == true)return false;
            // v1.1 (W09): the card is named, not shown by its id C53.
            string body=boundaryTip07==ZeroRollHintKey07?"不能再掷了，选好骰子就提交":boundaryTip07==RandomHintKey07?"提交时抽取"+NameOf("C53")+"的得分倍率":"已达标！继续提交，或结束本关领奖励";
            // Reuse the hint line. No paper card covers dice, score, or the action buttons.
            var reason=main.Find("ActionReason")?.GetComponent<TextMeshProUGUI>();
            if(reason==null)return false;
            // V1.1 (W11): the hint tab sits left of the action buttons; the close button takes its right end.
            var hint=L11.hint;
            reason.rectTransform.sizeDelta=new Vector2(hint.width-32-68,hint.height-12);
            reason.text=BalancedLines11(reason,"提示："+body,hint.width-32-68);reason.color=LabelOn11(main.Find("ActionReasonUnderlay") as RectTransform,UiKit.Gold);
            UiKit.ActionButton(main,"DismissBoundaryHint07","×",hint.xMax-70,hint.y+(hint.height-60)*.5f,60,60,DismissBoundaryTip07,UiKit.Paper);
            return true;
        }
        private void DismissBoundaryTip07()
        {
            if(string.IsNullOrEmpty(boundaryTip07))return;
            PlayerPrefs.SetInt(boundaryTip07,1);PlayerPrefs.Save();boundaryTip07=null;Refresh();
        }
    }
}
