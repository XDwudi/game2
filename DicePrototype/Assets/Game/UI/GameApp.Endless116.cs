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
    // v1.1.6 work package W7a (docs/specs/v116/briefs/W7A_ENDLESS_UI.md): the interface of endless mode. The won page offers
    // "进入无尽" (asked only of GameSession.EnterEndlessError), every stage label reads "无尽第 N 关" / "无尽第 c 组" past stage
    // 24 (through StageTable, EndlessView116), a run that stops in endless mode has its own result page, and the debug
    // workspace can jump to an endless stage (DebugEndlessStage). Nothing here works out a rule: stages, targets, groups and
    // plans are the session's; the record is FormalRecordStore's. The texts are W7a drafts; CP1 decides the wording.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- stage names (EndlessView116 over the config)
        private StageSlot Slot116(int index)=>EndlessView116.Slot(Config,index);
        private string StageLabel116(int index)=>EndlessView116.StageLabel(Config,index);
        private string CycleLabel116(int index)=>EndlessView116.CycleLabel(Config,index);
        private int StageReward116(int index,bool risk)=>EndlessView116.Reward(Config,index,risk);
        /// <summary>The boss plan of the cycle that holds the stage at a place, read from a state as the session's PlanOf
        /// reads it: a main-line cycle's, or once past stage 24 the endless group's (null when it is not planned).</summary>
        private CyclePlan PlanOf116(RunState s,int index)
        {
            var slot=Slot116(index);if(s==null||slot==null)return null;
            if(slot.IsEndless)return s.endlessGroups!=null&&slot.endlessGroup<=s.endlessGroups.Count?s.endlessGroups[slot.endlessGroup-1]:null;
            return s.cycles!=null&&slot.cycle<=s.cycles.Count?s.cycles[slot.cycle-1]:null;
        }
        /// <summary>The shop's cycle button: "查看本组" when the stage it leads to is an endless group's, else "查看本章".</summary>
        private string ShopCycleLabel116=>EndlessView116.NextStage(Config,ViewState)?.IsEndless==true?"查看本组":"查看本章";

        // ---------------------------------------------------------------- the won page's endless block
        /// <summary>The formal endless record of the run's set and difficulty as it was when the run entered endless mode,
        /// remembered by run id for this application session only (a restart forgets it, and nothing is then marked).</summary>
        private readonly Dictionary<string,int> endlessEntryRecord116=new Dictionary<string,int>(StringComparer.Ordinal);
        /// <summary>Test and review hook: whether the interface still knows a run's record at entering.</summary>
        public bool EndlessEntryRecordKnown116(string runId)=>runId!=null&&endlessEntryRecord116.ContainsKey(runId);
        /// <summary>The design rectangle of the endless block under the won page's paper (x, y, w, h).</summary>
        public static readonly Rect EndlessOfferRect116=new Rect(64,932,1824,136);
        /// <summary>V1.1.6 W8a: the default style's endless-entry picture (Assets/Art/Art11/Endless, bound in the Bootstrap scene
        /// like the loot pictures; tools/art_v11/install_art.py --endless).</summary>
        public Sprite endlessIllustration116;
        /// <summary>W8a: the picture's square in the endless block (design units, inside the block) and the gap before the text.</summary>
        public const float EndlessPictureSize116=112,EndlessPictureGap116=16;

        /// <summary>The style's own endless-entry picture (Resources/Themes/&lt;style&gt;/Art/illustration_endless, after CP1), else
        /// the default's; a style that draws the default's is logged like a missing loot picture.</summary>
        private Sprite EndlessPictureSprite116()
        {
            const string name="illustration_endless";
            var themed=ThemeRegistry.Current?.ContentArt(name);
            if(themed!=null)return themed;
            if(endlessIllustration116==null||ThemeId11!=GameTheme.DefaultId)RecordMissingArt15(name,endlessIllustration116==null?"placeholder":"default");
            return endlessIllustration116;
        }

        /// <summary>
        /// The block under the won page: the endless-entry picture (W8a) on the left, then the title and the three lines, and
        /// "进入无尽". Hidden in practice and outside the won state; a refused button says the session's reason. The other
        /// buttons stay on the page: not entering is "结束挑战". Without a picture the text starts at the block's padding.
        /// </summary>
        private void DrawEndlessOffer116()
        {
            var offer=EndlessView116.EndlessOffer(ViewState?.phase,Session.EnterEndlessError(),out string reason);
            if(offer==EndlessView116.Offer.Hidden)return;
            var r=EndlessOfferRect116;
            var panel=Surface11(main,"EndlessOffer116",r.x,r.y,r.width,r.height,"ui_section_panel",UiKit.Section(UiKit.Panel));
            const float pad=24,buttonW=376,buttonH=80;
            var sprite=EndlessPictureSprite116();
            float textX=pad;
            if(sprite!=null)
            {
                var picture=UiKit.Box(panel,"EndlessOfferPicture116",pad,(r.height-EndlessPictureSize116)*.5f,EndlessPictureSize116,EndlessPictureSize116,Color.white).GetComponent<Image>();
                picture.sprite=sprite;picture.type=Image.Type.Simple;picture.preserveAspect=true;picture.raycastTarget=false;
                textX=pad+EndlessPictureSize116+EndlessPictureGap116;
            }
            float textW=r.width-textX-pad*2-buttonW;
            var heading=NoWrap11(UiKit.Text(panel,"EndlessOfferTitle116",EndlessView116.OfferTitle,textX,6,textW,36,24,LabelOn11(panel,UiKit.Gold)));
            heading.fontStyle=FontStyles.Bold;UiKit.Role(heading,TextRole.SectionTitle);
            // Leave the themed frame clear even on the last rule (comic and art deco have a thick inner stroke).
            // Keep TMP's full 31-unit line box for Chinese ascenders/descenders. Move only the row centres.
            const float rulesTop=40, bottomInset=13, line=31;
            float size=Body11(20),step=(r.height-rulesTop-bottomInset-line)/(EndlessView116.OfferRules.Length-1);
            for(int i=0;i<EndlessView116.OfferRules.Length;i++)
            {
                var rule=NoWrap11(UiKit.Text(panel,"EndlessOfferRule116_"+(i+1),(i+1)+". "+EndlessView116.OfferRules[i],textX,rulesTop+i*step,textW,line,size,LabelOn11(panel,UiKit.TextColor),TextAlignmentOptions.MidlineLeft));
                float w=rule.GetPreferredValues(rule.text).x;if(w>textW)rule.fontSize*=textW/w;
            }
            bool open=offer==EndlessView116.Offer.Open;
            var button=Primary16(panel,"EnterEndless116",EndlessView116.EnterLabel,r.width-pad-buttonW,open?(r.height-buttonH)*.5f:10,buttonW,buttonH,EnterEndless116,open&&!IsBusy&&!Session.HasPendingSave);
            var label=button.GetComponentInChildren<TextMeshProUGUI>();label.fontSize=30;label.fontStyle=FontStyles.Bold;
            if(!open)
            {
                var why=NoWrap11(UiKit.Text(panel,"EndlessOfferReason116",reason,r.width-pad-buttonW,10+buttonH+4,buttonW,r.height-buttonH-18,Body11(19.5f),CueOn11(panel,UiKit.Danger),TextAlignmentOptions.Center));
                float w=why.GetPreferredValues(why.text).x;if(w>buttonW)why.fontSize*=buttonW/w;
            }
        }
        /// <summary>"进入无尽": remembers the record as it stands, then sends EnterEndless (the session draws the entry loot, plans
        /// group 1 and opens the shop before endless stage 1).</summary>
        private void EnterEndless116()
        {
            if(!StartupReady07||IsBusy||Session==null||Session.HasPendingSave||ViewState?.phase!="RunWon")return;
            if(Session.EnterEndlessError()!=null){Refresh();return;}
            var s=Session.StateView;
            int before=FormalRecords111.EndlessStagesCleared(s.startingSetId,s.difficultyId);
            var result=Send(new SessionCommand{kind=CommandKind.EnterEndless});
            if(result.accepted&&!result.duplicate)endlessEntryRecord116[s.runId]=before;
        }

        // ---------------------------------------------------------------- the page of a run that stopped in endless mode
        /// <summary>The record line and whether this run raised the record (W7a brief: compared with the value remembered at
        /// entering; nothing is marked without it, and a debug run never counts).</summary>
        private string EndlessRecordLine116(RunState s,out bool newRecord)
        {
            bool counts=!tutorial&&!s.isDebug&&!s.debugWorkspace;
            int best=FormalRecords111.EndlessStagesCleared(s.startingSetId,s.difficultyId);
            int? atEntry=endlessEntryRecord116.TryGetValue(s.runId??"",out int value)?value:(int?)null;
            string set=Config.IsStartingSet(s.startingSetId)?Config.StartingSet(s.startingSetId).displayName:"";
            return EndlessView116.RecordLine(set,RunDifficultyName115(s),best,atEntry,counts,out newRecord);
        }
        /// <summary>Under the stopped page's title: where it stopped (left) and the record (right), with "新纪录" when it rose.</summary>
        private void DrawEndlessStopLines116(RectTransform paper,float y,Color ink,Color muted)
        {
            var s=ViewState;
            bool risk=s.failureReason!="NoPermanentDice"&&s.stage.risk;
            var where=NoWrap11(UiKit.Text(paper,"EndWhere15",EndlessView116.StoppedWhere(Config,s.endlessStoppedAt,risk),40,y,620,36,22,muted));
            float whereW=where.GetPreferredValues(where.text).x;if(whereW>616)where.fontSize*=616/whereW;
            string text=EndlessRecordLine116(s,out bool rose);
            float x=680,w=648,tagW=rose?PreferredWidth11(EndlessView116.NewRecordMark,20)+24:0;
            var record=NoWrap11(UiKit.Text(paper,"EndlessRecord116",text,x,y,w-tagW-(rose?8:0),36,22,rose?ink:muted,TextAlignmentOptions.MidlineRight));
            float recordW=record.GetPreferredValues(record.text).x,room=w-tagW-(rose?8:0);if(recordW>room)record.fontSize*=room/recordW;
            if(rose)
            {
                var tag=UiKit.Rect(paper,"EndlessNewRecord116",x+w-tagW,y,tagW,36);
                UiKit.Outline(tag,"PrintedTag",0,0,tagW,36,UiKit.Gold,2);
                var mark=NoWrap11(UiKit.Text(tag,"Label",EndlessView116.NewRecordMark,2,0,tagW-4,36,20,CueOn11(paper,UiKit.Gold),TextAlignmentOptions.Center));
                mark.fontStyle=FontStyles.Bold;
            }
        }

        // ---------------------------------------------------------------- the debug workspace: jump to an endless stage
        private int debugEndlessTarget116=1;
        /// <summary>The phases DebugEndlessStage accepts (outside a hand); the session checks them again.</summary>
        private static bool DebugEndlessJumpPhase116(string phase)=>phase=="StagePreview"||phase=="StageSettlement"||phase=="Shop"||EndlessView116.IsRunOver(phase);
        private void DrawDebugEndlessJump116(Transform p,ref float y)
        {
            bool can=ViewState!=null&&DebugEndlessJumpPhase116(ViewState.phase)&&!IsBusy&&!Session.HasPendingSave;
            DebugField(p,"EndlessStage116","跳到无尽第 N 关 · 1–"+StageTable.MaxEndlessStage+"（保留卡牌与骰子，立即生效）",debugEndlessTarget116.ToString(),10,y,700,v=>debugEndlessTarget116=DebugInt(v,1,StageTable.MaxEndlessStage));
            UiKit.Button(p,"JumpEndless116",can?"跳到无尽第 "+debugEndlessTarget116+" 关":"一手之中不能跳关",750,y+33,700,48,JumpEndless116,can);
            y+=100;
        }
        private void JumpEndless116()
        {
            if(debugErrors.ContainsKey("EndlessStage116")){debugMessage="请先修正无尽关号。";ShowDebugPanel();return;}
            var result=Send(new SessionCommand{kind=CommandKind.DebugEndlessStage,endlessStage=debugEndlessTarget116});
            if(result.accepted){if(IsBusy)SkipVisual();LoadDebugDraft();debugMessage="已跳到无尽第 "+debugEndlessTarget116+" 关的选关页；卡牌与骰子保留。";}
            else debugMessage=result.error;
            ShowDebugPanel();
        }
    }
}
