using System;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.1 task W7b (RULES_DELTA 12.1 and 13 row 4): the run's own records on the settlement and result pages, and
    // the formal all-time highest hand on the main menu. The run's values are the session's; the all-time value lives
    // in FormalRecordStore, outside the run save, and only formal runs feed it.
    public sealed partial class GameApp
    {
        private FormalRecordStore formalRecords111;
        /// <summary>The formal record file beside the run save (the same folder the save and the display settings use).</summary>
        private FormalRecordStore FormalRecords111
        {
            get
            {
                string path=Path.Combine(SaveDirectoryOverride??Application.persistentDataPath,FormalRecordStore.FileName);
                if(formalRecords111==null||formalRecords111.RecordPath!=path)
                {
                    formalRecords111=new FormalRecordStore(path);
                    if(formalRecords111.LastLoadIssue!=null)Debug.LogWarning("历史记录文件读取有问题，已按可用的部分继续："+formalRecords111.LastLoadIssue);
                }
                // v1.1.5 (review round 5): a file another program held at the load is read again once it can be, so the menu and
                // the new-run panel do not keep tiers locked until the next formal command. Nothing is done when nothing was held.
                formalRecords111.Recheck();
                return formalRecords111;
            }
        }
        /// <summary>The all-time highest single hand of formal runs, as an exact decimal string ("0" before the first).</summary>
        public string HistoricalHighestHandScore111=>FormalRecords111.HistoricalHighestHandScore.ToString();
        public string FormalRecordLocation111=>FormalRecords111.RecordPath;
        /// <summary>
        /// Takes a committed state's highest hand into the formal record (idempotent: the maximum). Called after every
        /// accepted command and after a save is restored. Nothing is noted while the run save is still pending, and a
        /// debug workspace, a debug run and practice never count.
        /// </summary>
        private void NoteFormalRecord111(RunState state)
        {
            if(state==null||Session==null||Session.HasPendingSave)return;
            var store=FormalRecords111;
            // v1.1.6 (W7d, M2_NOTES 6): compared within the run's own starting set (ClearedSetByLastNote names it); the other
            // sets open with the standard set's first clear (RULES_DELTA 9.3-a).
            string set=string.IsNullOrEmpty(state.startingSetId)?GameConfig.StandardSetId:state.startingSetId;
            int clearedBefore=store.HighestDifficultyClearedIn(set);bool setsBefore=store.IsStartingSetUnlocked(GameConfig.StartingSetIds.Last());
            store.NoteRun(state,tutorial);
            // v1.1.5: remember which run opened a tier, so its result page can say so. ClearedByLastNote is this run's own
            // clear: a write also takes a higher record found in the file, which is not this run's doing.
            if(store.ClearedByLastNote>clearedBefore&&store.ClearedSetByLastNote==set)
            {
                unlockRun115=state.runId;unlockTier115=store.ClearedByLastNote;unlockSet116=set;
                unlockSets116=set==GameConfig.StandardSetId&&!setsBefore&&store.IsStartingSetUnlocked(GameConfig.StartingSetIds.Last());
            }
            if(store.LastWriteIssue!=null)Debug.LogWarning("历史记录没能写入，下次操作时重试："+store.LastWriteIssue);
            // v1.1.5 (review round 6): written, but without the record's lock; another copy of the game is not kept out.
            if(store.LastLockIssue!=null)Debug.LogWarning("历史记录的锁文件打不开，这次没有加锁就写入了："+store.LastLockIssue);
        }

        // ---------------------------------------------------------------- texts
        private string RunHighestHand111=>CompactScore(ViewState?.highestHandScore??"0");
        private string RunClearRatio111=>RunRecords111.ClearRatio(ViewState)??"—";
        private const string RecordMark111="本关新纪录";

        // ---------------------------------------------------------------- main menu
        /// <summary>"历史最高单手 12,345" on the menu panel, under its buttons.</summary>
        private void DrawMenuRecord111(RectTransform panel,float y)
        {
            var best=FormalRecords111.HistoricalHighestHandScore;
            string text="历史最高单手 "+(best.IsZero?"暂无记录":CompactScore(best.ToString()));
            // v1.1.5 (UPDATE_PLAN 5.5): the highest cleared difficulty on the same line.
            // v1.1.6 (W7d, M2_NOTES 6): of the saved run's starting set, else of the set the next new run preselects; a set
            // other than the standard one is named (" · 最高通关 一档（赤红骰组）").
            text+=DiceCraft.Presentation.NewRunView116.MenuCleared(Config,FormalRecords111,ViewState?.startingSetId??DefaultNewRunSet116);
            var label=FitLine13(panel,"MenuRecord111",text,48,y,520,UiKit.ReadableSize114(22,20),LabelOn11(panel,UiKit.Ink),TextAlignmentOptions.Center,true);
            label.raycastTarget=false;
        }

        // ---------------------------------------------------------------- stage settlement
        /// <summary>Two lines beside 明细 on the settlement sheet: the run's highest hand and highest clear ratio, each
        /// marked when this stage raised it.</summary>
        private void DrawSettlementRecords111(RectTransform sheet,float leftW,Color ink,Color muted)
        {
            float buttonW=220,x=32+buttonW+24,w=leftW-buttonW-24,size=20,line=Line11(Body11(size));
            float y=538+(60-2*line)*.5f;
            bool hand=RunRecords111.HandRecordBroken(ViewState),ratio=RunRecords111.ClearRatioBroken(ViewState);
            var first=FitLine13(sheet,"SettleRecordHand111","本局最高单手 "+RunHighestHand111+(hand?" · "+RecordMark111:""),x,y,w,size,hand?ink:muted,TextAlignmentOptions.MidlineRight,hand);
            var second=FitLine13(sheet,"SettleRecordRatio111","最高过关倍数 "+RunClearRatio111+(ratio?" · "+RecordMark111:""),x,y+line,w,size,ratio?ink:muted,TextAlignmentOptions.MidlineRight,ratio);
            first.raycastTarget=false;second.raycastTarget=false;
        }
    }
}
