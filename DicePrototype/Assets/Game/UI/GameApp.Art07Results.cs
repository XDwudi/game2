using System;
using System.Linq;
using System.Numerics;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        private string runClockId07;
        private float runSeconds07,clockSaveElapsed07;
        private bool runClockKnown07;
        private int resultDicePage07;
        private string resultDiceKey07;
        private void StartRunClock07()
        {
            SaveRunClock07();
            runClockId07=Session.StateView.runId;runSeconds07=0;runClockKnown07=true;
            if(!releaseReplay116){PlayerPrefs.SetFloat("art07.runSeconds."+runClockId07,0);PlayerPrefs.Save();}
        }
        private void TickRunClock07()
        {
            if(ViewState==null||inMenu||modal)return;
            SyncRunClock07();
            if(DiceCraft.Presentation.EndlessView116.IsRunOver(ViewState.phase))return; // v1.1.6 (W7a): the clock stops in EndlessEnded too
            runSeconds07+=Time.unscaledDeltaTime;clockSaveElapsed07+=Time.unscaledDeltaTime;
            if(clockSaveElapsed07>=30)SaveRunClock07();
        }
        private void SyncRunClock07()
        {
            if(ViewState==null||runClockId07==ViewState.runId)return;
            SaveRunClock07();runClockId07=ViewState.runId;
            runClockKnown07=PlayerPrefs.HasKey("art07.runSeconds."+runClockId07);
            runSeconds07=PlayerPrefs.GetFloat("art07.runSeconds."+runClockId07,0);
        }
        private void SaveRunClock07()
        {if(!releaseReplay116&&runClockKnown07&&runClockId07!=null){PlayerPrefs.SetFloat("art07.runSeconds."+runClockId07,runSeconds07);PlayerPrefs.Save();}clockSaveElapsed07=0;}
        private string[] ResultStatisticRows07()
        {
            BigInteger total=0,max=0,multN=0,multD=1;string best=null;
            foreach(var record in ViewState.processedReceipts.Where(r=>r.command.kind==CommandKind.Submit))
            {
                var b=record.submission.breakdown;var score=ExactScoreMath.Parse(b.score);total+=score;if(score>max){max=score;best=NameOf(b.primaryHandId);}
                // v1.1.1 (W7a): the hand's own multiplier = hand x red group x (1 + bonus) x cards (ScoreFactors111), as before without item and boss.
                var m=DiceCraft.Presentation.ScoreFactors111.Multiplier(b,false);BigInteger n=m.Numerator,d=m.Denominator;
                if(n*multD>multN*d){multN=n;multD=d;}
            }
            if(multN>0){var gcd=BigInteger.GreatestCommonDivisor(multN,multD);multN/=gcd;multD/=gcd;}
            // v1.1 (W09): a decimal multiplier; practice (from the handbook) has its own labels instead of the debug ones.
            string time=runClockKnown07&&runClockId07==ViewState.runId?TimeSpan.FromSeconds(runSeconds07).ToString(@"hh\:mm\:ss"):IsPracticeRun11?"练习不计时":ViewState.debugWorkspace?"调试时长未记录":"未记录";
            string kind=IsPracticeRun11?" · 练习模式 · 不计成绩":ViewState.isDebug?" · 调试对局 · 不计普通成绩":"";
            // v1.1.5 (UPDATE_PLAN 5.5): the run's difficulty, and the tier this run opened when it was the first clear.
            if(!IsPracticeRun11&&RunDifficultyName115(ViewState)!="")kind=" · 难度 "+RunDifficultyName115(ViewState)+kind+UnlockNotice115(ViewState);
            return new[]{CompactScore(total.ToString()),RunHighestHand111,PlayerNumberFormat.Times(multN,multD),time,kind.StartsWith(" · ",StringComparison.Ordinal)?kind.Substring(3):kind,RunClearRatio111,best}; // v1.1.1 (W7b): the run's own records (RunState)
        }
        private void DrawRunResult07()
        {
            SyncRunClock07(); SaveRunClock07();
            bool won = ViewState.phase == "RunWon";
            // v1.1.6 (W7a): a run that stopped in endless mode ("通关 · 无尽止步第 N 关"): the failure page's reason and place,
            // the won page's stamp and reveal, one more statistic and the record line.
            bool stopped = ViewState.phase == GameSession.EndlessEndedPhase;
            float top = 160, height = 760;
            var paper = UiKit.PaperFrame(main, "RunResult", 64, top, 1368, height, UiKit.Paper);
            Color ink = LabelOn11(paper, UiKit.Ink), muted = LabelOn11(paper, PaperMuted071);
            var title = NoWrap11(UiKit.Text(paper, "EndTitle", won ? "24 关全部通过" : stopped ? DiceCraft.Presentation.EndlessView116.StoppedTitle(ViewState.endlessStoppedAt) : "这一局结束了",
                40, 32, 860, 90, 58, ink));
            title.fontStyle = FontStyles.Bold; UiKit.Role(title, TextRole.ScreenTitle);
            if (stopped) { float titleW = title.GetPreferredValues(title.text).x; if (titleW > 856) title.fontSize *= 856 / titleW; }
            TextMeshProUGUI message;
            if (won)
            {
                // A debug terminal checkpoint may omit its active modifier. The run-end seal always belongs to tier four.
                var modifier = Config.bossModifiers.FirstOrDefault(m => m.id == ViewState.stage.modifierId && m.tier == 4)?.id
                    ?? Config.bossModifiers.First(m => m.tier == 4).id;
                BossEmblem15(paper, "BossEmblem15", modifier, 920, 24, 176);
                message = UiKit.Text(paper, "EndMessage", "这一桌，属于你的构筑。", 40, 128, 860, 44, 26, ink);
            }
            else
            {
                bool noDice = ViewState.failureReason == "NoDice", noPermanent = ViewState.failureReason == "NoPermanentDice";
                string reason = noDice ? "没有骰子可用了。" : noPermanent ? "永久骰用完了。" : "提交次数用完了。";
                string tag = noDice ? "骰子用完" : noPermanent ? "没有骰子" : "未达标";
                float tagH = 56;
                var reasonTag = UiKit.Rect(paper, "FailureReasonTag", 40, 136, 220, tagH);
                UiKit.Outline(reasonTag, "PrintedTag", 0, 0, 220, tagH, UiKit.Danger, 2);
                UiKit.Text(reasonTag, "Label", tag, 4, 0, 212, tagH, 21, CueOn11(paper, UiKit.Danger), TextAlignmentOptions.Center);
                var delta = BigInteger.Max(0, ExactScoreMath.Parse(ViewState.stage.target) - ExactScoreMath.Parse(ViewState.stage.score));
                // v1.1.2 (RULES_DELTA 4.6): under 独木桥 the stage score was the best single hand.
                bool bestHand = !ViewState.stage.modifierNullified && ControllerRules.ModifierHas(Config, ViewState.stage.modifierId, "BestHandOnly");
                string gap = CompactScore(delta.ToString());
                gap = (gap.StartsWith("约", StringComparison.Ordinal) ? "" : " ") + gap + (char.IsDigit(gap[gap.Length - 1]) || gap.EndsWith(">", StringComparison.Ordinal) ? " 分。" : "分。");
                string second = noPermanent ? "\n这一关过了，但没有永久骰，开不了下一关。" : (bestHand ? "\n最高的一手离目标还差" : "\n离目标还差") + gap;
                // v1.1.6 (W7a, M3 T-03): stopped after clearing a stage without a permanent die left: the next stage could not start.
                if (stopped && noPermanent) second = "\n" + StageLabel116(ViewState.stage.stageIndex) + "过了，但没有永久骰，开不了下一关。";
                // The stopped page keeps the stamp's corner free (the message ends at 1096).
                message = UiKit.Text(paper, "EndMessage", reason + second, 276, 136, stopped ? 820 : 1052, 96, 26, ink);
                if (stopped) DrawEndlessStopLines116(paper, 236, ink, muted);
                else
                {
                    // v1.1.6 (W7a): place, chapter and kind through StageTable (was Config.stages[index].chapter).
                    int index = ViewState.stage.stageIndex;
                    UiKit.Text(paper, "EndWhere15", StageLabel116(index) + " · " + CycleLabel116(index) + " · " + StageKindLabel10(index, ViewState.stage.risk),
                        40, 236, 1288, 36, 22, muted);
                }
            }
            var values = ResultStatisticRows07();
            // v1.1.1 (W7b, RULES_DELTA 13 row 4): five cells. 本局最高单手 is the run's own record (RunState), and
            // 最高过关倍数 is new; the cells share the row (three and two per row with enlarged text).
            // V1.1.8 (D5): 最高过关倍数 left the page (no player asked what it was); the best hand says which hand it was.
            string[] names = {"EndTotalScore","EndMaximumScore","EndMaximumMultiplier","EndDuration"};
            string[] labels = {"总得分","最强一手"+(values[6]==null?"":" · "+values[6]),"最高倍率","用时"};
            string[] shown = {values[0],values[1],values[2],values[3]};
            // v1.1.6 (W7a): the stopped page adds the endless stages the run cleared (RunState.EndlessStagesCleared).
            if (stopped)
            {
                names = names.Concat(new[]{"EndEndlessCleared116"}).ToArray();
                labels = labels.Concat(new[]{DiceCraft.Presentation.EndlessView116.ClearedCaption}).ToArray();
                shown = shown.Concat(new[]{ViewState.EndlessStagesCleared().ToString(System.Globalization.CultureInfo.InvariantCulture)}).ToArray();
            }
            var groups = new RectTransform[names.Length+2];
            float statsY = won ? 236 : 300;
            int perRow = names.Length; float cellGap = 12;
            for (int i = 0; i < names.Length; i++)
            {
                float w = Mathf.Floor((1288 - (perRow-1)*cellGap) / perRow), h = 112;
                float x = 40 + (i % perRow) * (w + cellGap), y = statsY + 0;
                var cell = Surface11(paper, names[i], x, y, w, h, "ui_chip_formula", Color.Lerp(UiKit.Paper,UiKit.Ink,.06f));
                UiKit.Text(cell, "Caption", labels[i], 16, 8, w-32, 34, 20, LabelOn11(cell, muted));
                var number = NoWrap11(UiKit.Text(cell, "Value", shown[i], 16, 42, w-32, 61, 34, LabelOn11(cell, ink), TextAlignmentOptions.MidlineLeft));
                number.fontStyle = FontStyles.Bold;
                // The number face is for numbers: not for 未记录, nor for the dash of a run that cleared no stage.
                if (names[i] != "EndDuration" || runClockKnown07) UiKit.Role(number, TextRole.BigNumber);
                float measured = number.GetPreferredValues(number.text).x;
                if (measured > w-32) number.fontSize *= (w-32)/measured;
                UiKit.FitNumberInk21(number);
                groups[i] = cell;
            }
            float buildY = won ? 372 : 424;
            groups[names.Length] = ResultBuild15(paper, buildY);
            // V1.1.9 (F): the run's seed at the right end of the line under the build, with a button that copies it: the same seed
            // and the same choices play the same run again (new run, 种子).
            float seedY = won ? 552 : 576, seedW = SeedChip119(paper, 1328, seedY, 60);
            var seed = NoWrap11(UiKit.Text(paper, "EndStats", values[4], 40, seedY, 1288 - seedW - 24, 60, 22, muted, TextAlignmentOptions.MidlineLeft));
            float statsW = seed.GetPreferredValues(seed.text).x; if (statsW > 1288 - seedW - 24) seed.fontSize = Mathf.Max(19.5f, seed.fontSize * (1288 - seedW - 24) / statsW);
            groups[names.Length+1] = seed.rectTransform;
            float by = 648, bh = 80;
            Primary16(paper, "Again", "再开一局", 40, by, 360, bh, ShowNewRun07);
            SolidButton11(paper, "EndBreakdown", "查看构筑", 424, by, 300, bh, ShowControllerOrder, true, 23);
            SolidButton11(paper, "ReturnMenu", "返回主菜单", 748, by, 300, bh, ReturnMenu, true, 23);
            ResultDice15(top, height, won);
            var reveal = UiKit.Component<Art07ScreenReveal>(main.gameObject);
            string key = ViewState.runId + ":" + ViewState.phase + ":" + ViewState.processedReceipts.LastOrDefault()?.commandId;
            // v1.1.6 (W7a): a run that stopped in endless mode is a clear: it keeps the won page's stamp and reveal ("无尽止步").
            if (won || stopped)
            {
                foreach(var t in new[]{title,message}) { var g=t.GetComponent<CanvasGroup>(); if(g!=null)g.alpha=1; }
                reveal.BindAfterStamp(key, groups);
                var stamp = UiKit.Rect(paper, "RunVictorySeal07", 1112, 62, 216, 100);
                UiKit.Outline(stamp, "PrintedSeal", 0, 0, 216, 100, UiKit.Gold, 3);
                UiKit.Outline(stamp, "InnerSeal", 7, 7, 202, 86, UiKit.Gold, UiKit.Hairline115); // v1.1.5 (review round 6): drawn at 720p too
                UiKit.Text(stamp, "SealLabel", stopped ? "无尽止步" : "全关完成", 12, 18, 192, 64, 24, ink, TextAlignmentOptions.Center);
                reveal.BindStamp(key, stamp);
                var skip = SolidButton11(paper, "SkipResultReveal", "显示全部", 1068, by, 260, bh, CompleteRunResult07, true, 23);
                reveal.ShowWhilePlaying15(skip.gameObject);
            }
            else reveal.Bind(key, .12f, new[]{title.rectTransform,message.rectTransform}.Concat(groups).ToArray());
            if (won) DrawEndlessOffer116(); // v1.1.6 (W7a): "进入无尽" under the page (not in practice)
        }

        /// <summary>"种子 1234 · 复制" as one button whose right end is at <paramref name="right"/>; returns its width.</summary>
        private float SeedChip119(RectTransform paper, float right, float y, float h)
        {
            string number = ViewState.seed.ToString(System.Globalization.CultureInfo.InvariantCulture); const string copy = "复制", done = "已复制";
            float em = UiKit.ReadableSize114(22, 16), word = PreferredWidth11("种子", em), digits = Mathf.Ceil(PreferredWidth11(number, em) * 1.08f), end = PreferredWidth11(done, em), w = 16 + 28 + 8 + word + 12 + digits + 22 + 26 + 8 + end + 16;
            var b = UiKit.FlatButton(paper, "CopySeed119", "", right - w, y, w, h, () =>
            {
                GUIUtility.systemCopyBuffer = number;
                var chip = paper.Find("CopySeed119"); chip.Find("Copy").GetComponent<TextMeshProUGUI>().text = done; chip.Find("CopyIcon119").GetComponent<Image>().sprite = InfoSprite119("Icons/i_check");
            });
            var face = (Image)b.targetGraphic; face.sprite = UiKit.Template("ui_frame_block"); face.type = face.sprite != null ? Image.Type.Sliced : Image.Type.Simple; face.color = Color.Lerp(UiKit.Paper, UiKit.Gold, .34f);
            var ink = LabelOn11(face, UiKit.Ink); float x = 16;
            Glyph119(b.transform, "SeedIcon119", "seed", x, (h - 28) * .5f, 28, ink); x += 36;
            NoWrap11(UiKit.Text(b.transform, "SeedWord", "种子", x, 0, word + 2, h, em, ink, TextAlignmentOptions.MidlineLeft)); x += word + 12;
            var value = NoWrap11(UiKit.Text(b.transform, "EndSeed119", number, x, 0, digits + 2, h, em, ink, TextAlignmentOptions.MidlineLeft)); value.fontStyle = FontStyles.Bold; x += digits + 10;
            UiKit.Box(b.transform, "SeedRule", x, 12, 2, h - 24, Alpha14(ink, .35f)); x += 12;
            Glyph119(b.transform, "CopyIcon119", "copy", x, (h - 26) * .5f, 26, ink); x += 34;
            NoWrap11(UiKit.Text(b.transform, "Copy", copy, x, 0, end + 2, h, em, ink, TextAlignmentOptions.MidlineLeft));
            return w;
        }
        private RectTransform ResultBuild15(RectTransform paper, float y)
        {
            float titleH = 40, tileH = 104;
            var build = UiKit.Rect(paper, "EndBuild", 40, y, 1288, titleH + tileH);
            var title = UiKit.Text(build, "Heading", "构筑", 0, 0, 1288, titleH, 22, LabelOn11(paper,UiKit.Ink));
            title.fontStyle = FontStyles.Bold; UiKit.Role(title,TextRole.SectionTitle);
            // V1.1.7 N1B B4: the trait has the first place, as in the shop's build row; the cards keep their numbers.
            float lead = HasTrait117 ? 104 : 0;
            if (lead > 0) DrawTraitCard117(build,0,titleH,100,tileH,CardSize13.Tile);
            var held = ViewState.controllers;
            if (held.Count == 0) UiKit.Text(build,"Empty","没有卡牌",lead > 0 ? lead + 12 : 0,titleH,lead > 0 ? 1276 - lead : 1288,tileH,21,LabelOn11(paper,PaperMuted071),lead > 0 ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.TopLeft);
            else TileRow13(held.Count,(i,px) =>
            {
                var c = held[i];
                var face = new CardFace13{contentId=c.definitionId,instance=c,enchantment=c.enchantmentId,ordinal=i+1,namePx=px};
                return DrawCard13(build,"Controller_"+c.instanceId,lead+104*i,titleH,100,tileH,face,CardSize13.Tile,()=>ShowController(c,false),true);
            });
            return build;
        }

        private void ResultDice15(float y, float height, bool won)
        {
            var submitted = ViewState.lastSubmission?.snapshot?.dice;
            int count = won ? ViewState.dice.Count : submitted?.Length ?? 0;
            string key = ViewState.runId + ":" + ViewState.phase + ":" + ViewState.actionSequence;
            if (key != resultDiceKey07) { resultDiceKey07=key; resultDicePage07=0; }
            const int perPage=10;
            int pages = Mathf.Max(1, (count + perPage - 1) / perPage);
            resultDicePage07 = Mathf.Clamp(resultDicePage07,0,pages-1);
            float headerH = 68;
            var panel = Surface11(main,"ResultDice15",1464,y,424,height,"ui_section_panel",UiKit.Section(UiKit.Panel));
            var cap = Surface11(panel,"HeaderStrip",8,8,408,headerH-8,"ui_section_header",UiKit.Caption(UiKit.PanelLight));
            float titleW = pages > 1 ? 222 : 378;
            FitLine13(cap,"LastDiceTitle",won ? "你的骰子 · " + count + " 颗" : "最后一手的提交骰",12,4,titleW,22,LabelOn11(cap),TextAlignmentOptions.MidlineLeft,true,role:TextRole.SectionTitle);
            if (pages > 1)
            {
                SolidButton11(cap,"ResultDicePrevious","‹",234,4,52,headerH-20,()=>{resultDicePage07--;Refresh();},resultDicePage07>0,22);
                NoWrap11(UiKit.Text(cap,"ResultDicePage",(resultDicePage07+1)+"/"+pages,288,4,57,headerH-20,19.5f,LabelOn11(cap),TextAlignmentOptions.Center));
                SolidButton11(cap,"ResultDiceNext","›",346,4,52,headerH-20,()=>{resultDicePage07++;Refresh();},resultDicePage07+1<pages,22);
            }
            int shown = Mathf.Min(perPage, count - resultDicePage07 * perPage);
            // The ordinary eight-die case uses four 130-high rows. When a valid nine/ten-die
            // page needs a fifth row, share the space above the previous-hand button.
            int rows = Math.Max(4,(shown+1)/2);
            float rowH = Mathf.Min(130,(height - headerH - 94)/rows);
            for(int i=0;i<shown;i++)
            {
                int index = i + perPage * resultDicePage07;
                DieInstance die; string faceId;
                if (won)
                {
                    die = ViewState.dice[index];
                    string last = submitted?.FirstOrDefault(d=>d.dieId==die.dieId)?.faceId;
                    faceId = (die.faces.FirstOrDefault(f=>f.faceId==last)??die.faces[0]).faceId;
                }
                else
                {
                    var d = submitted[index]; if(d.permanentFacesCopy==null)continue;
                    die = new DieInstance{dieId="$result"+index,createdSerial=index,lifetime=d.lifetime,isGlass=d.isGlass,
                        faces=d.permanentFacesCopy.Select(f=>f.Clone()).ToArray()};
                    // Reconstruct the submitted face as actually scored, including temporary pip/colour.
                    faceId=d.faceId;
                    var face=die.faces.First(f=>f.faceId==faceId); face.permanentPip=d.currentPip; face.baseColor=d.currentColor;
                }
                DieView073(panel,"ResultDie15_"+index,"result-"+die.dieId,die,16+(i%2)*196,headerH+8+(i/2)*rowH,196,rowH,
                    .9f,false,false,null,null,null,DiceTable.FaceIndex(faceId));
            }
            if(ViewState.lastSubmission!=null) SolidButton11(panel,"PreviousSubmission","上一手明细",24,height-72,376,56,
                ()=>ShowBreakdown(ViewState.lastSubmission.snapshot,ViewState.lastSubmission.breakdown),!IsBusy,21);
        }

    }
}
