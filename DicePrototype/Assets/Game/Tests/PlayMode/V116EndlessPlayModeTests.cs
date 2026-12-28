using System;
using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.6 work package W7a (docs/specs/v116/briefs/W7A_ENDLESS_UI.md, acceptance W7A-1, -2, -3, -5, -7): endless mode
    /// in the real interface at the window size of the run (1920x1080 or 1280x720). A formal run reaches the won state by
    /// edits of its state (the session tests' way: every stage is cleared by setting its score to its target), is loaded
    /// through the main menu's "继续对局", enters endless mode by the won page's button, plays endless stages 1-7 (two
    /// bosses, their loot, the shops between, the third group's boss in its preview) and stops at stage 8 by real
    /// submissions. Every screen is checked against the session (stage, group, kind, target, boss) and for being visible
    /// (drawn, not cut, every glyph shown, in its box and in the window). Screenshots go to evidence/v117/ui/regress/w7a/ (p1.1.7: not tracked).
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        // ---- a formal run played by edits of its state (the scoring is not what these tests are about) ------------------
        private int commands116;
        private CommandResult Core116(GameSession s, CommandKind kind, Action<SessionCommand> configure = null)
        {
            var c = new SessionCommand { commandId = "w7a-" + (++commands116), expectedActionSequence = s.State == null ? 0 : s.State.actionSequence, kind = kind };
            configure?.Invoke(c); var r = s.Execute(c); Assert.That(r.accepted, Is.True, kind + ": " + r.error); return r;
        }
        /// <summary>The stage in progress reaches its target (and the run's records follow, as a hand would): an edit of the
        /// formal state, validated by a new session as the session tests do it.</summary>
        private GameSession Qualified116(RunState state)
        {
            var x = state.Clone();
            x.stage.score = x.stage.target; x.stage.qualified = true;
            if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score;
            if (x.submissionOrdinalGlobal == 0) x.submissionOrdinalGlobal = 1;
            return new GameSession(app.Config, new MemorySaveStore(), x);
        }
        private static string LootGold116(RunState s) => s.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold").offerId;
        /// <summary>A formal standard-set run at a tier, through stage 24 to the won state.</summary>
        private RunState FormalWon116(uint seed, string difficulty = "D1")
        {
            var s = new GameSession(app.Config, new MemorySaveStore()); Core116(s, CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = difficulty; });
            for (int i = 0; i < 24; i++)
            {
                Core116(s, CommandKind.StartStage); s = Qualified116(s.State); Core116(s, CommandKind.EndStage); Core116(s, CommandKind.Continue);
                if (s.State.phase == "Shop") { if (s.IsLootPending) { string loot = LootGold116(s.State); Core116(s, CommandKind.Buy, c => c.offerId = loot); } Core116(s, CommandKind.LeaveShop); }
            }
            Assert.That((s.State.phase, s.State.isDebug, s.State.endless), Is.EqualTo(("RunWon", false, false)));
            return s.State;
        }
        private void SaveNormal116(RunState s) => new AtomicSaveStore(Path.Combine(saveDirectory, "active-run.json"), app.Config, SaveSlotPolicy.Normal).Save(s);
        /// <summary>Writes the run as the normal save, starts the game again and continues it from the main menu.</summary>
        private IEnumerator ContinueFormal116(RunState s)
        {
            SaveNormal116(s); yield return LoadBootstrap();
            Click("ContinueRun"); yield return Art073Settle(.3f);
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return null;
        }
        /// <summary>The player clears the endless stage in progress: the state reaches its target by an edit, is written to the
        /// run's save and read back by the same application ("返回普通对局" reads the normal save), so what the interface
        /// remembers (the record at entering) stays.</summary>
        private IEnumerator QualifyInPlace116()
        {
            var q = Qualified116(app.Session.State).State; SaveNormal116(q); app.ReturnNormalWorkspace(); yield return null;
            Assert.That((app.Session.State.phase, app.Session.State.stage.qualified, app.Session.State.isDebug), Is.EqualTo(("HandReady", true, false)));
        }
        /// <summary>After "开始…关": the command's visuals and a boss stage's entrance (the stage card slides in) have finished.</summary>
        private IEnumerator StageStarted116()
        {
            yield return WaitForIdle(); app.SkipVisual();
            double limit = Time.realtimeSinceStartupAsDouble + 4;
            while (app.BossEntryPlaying15 && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Assert.That(app.BossEntryPlaying15, Is.False, "the boss entrance finished");
            Canvas.ForceUpdateCanvases(); yield return null;
        }
        /// <summary>The boss loot is cashed out (the shop's own command) and the shop page opened.</summary>
        private IEnumerator ResolveLoot116()
        {
            app.SkipVisual(); yield return null;
            if (app.Session.IsLootPending)
            {
                var r = app.Send(new SessionCommand { kind = CommandKind.Buy, offerId = LootGold116(app.Session.State) }); Assert.That(r.accepted, Is.True, r.error);
                app.SkipVisual(); yield return null;
            }
            if (HasActive("LootEnterShop15")) { Click("LootEnterShop15"); yield return null; }
            yield return Art073Settle(.3f);
            Assert.That((app.Session.State.phase, app.LootPage15), Is.EqualTo(("Shop", false)));
        }
        /// <summary>Real hands at the stage just started, until its submissions are used up (the targets of endless mode are far
        /// beyond them): the run stops there.</summary>
        private IEnumerator StopBySubmissions116()
        {
            for (int guard = 0; guard < 60 && (app.Session.State.phase == "HandReady" || app.Session.State.phase == "Selecting"); guard++)
            {
                var s = app.Session.State;
                if (s.hand.orderedLockedIds.Count == 0)
                {
                    if (!s.hand.currentResults.Any(r => r.hasRolled && !r.isLocked)) { var rolled = app.Send(new SessionCommand { kind = CommandKind.Roll }); Assert.That(rolled.accepted, Is.True, rolled.error); app.SkipVisual(); }
                    var die = app.Session.State.hand.currentResults.First(r => r.hasRolled && !r.isLocked);
                    Assert.That(app.Session.TogglePending(die.dieId), Is.True);
                    var locked = app.Send(new SessionCommand { kind = CommandKind.ConfirmLocks }); Assert.That(locked.accepted, Is.True, locked.error); app.SkipVisual();
                }
                var submitted = app.Send(new SessionCommand { kind = CommandKind.Submit }); Assert.That(submitted.accepted, Is.True, submitted.error); app.SkipVisual();
                yield return null;
            }
            Assert.That(app.Session.State.phase, Is.EqualTo(GameSession.EndlessEndedPhase));
            app.SkipVisual(); yield return Art073Settle(.3f);
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return null;
        }

        // ---- "看得见": drawn, not cut, every glyph shown, inside its box and the window --------------------------------
        private void Visible116(TextMeshProUGUI label, string what)
        {
            VisibleText115(label, what);
            var r = label.rectTransform.rect; var b = label.textBounds;
            Assert.That(b.min.x >= r.xMin - 1.5f && b.max.x <= r.xMax + 1.5f, Is.True, what + " stays in its box: text " + b.min.x + ".." + b.max.x + ", box " + r.xMin + ".." + r.xMax + " (" + label.text + ")");
        }
        private TextMeshProUGUI Child116(string parent, string child)
            => FindActive<Transform>(parent).GetComponentsInChildren<TextMeshProUGUI>(false).Single(t => t.name == child && t.gameObject.activeInHierarchy);
        private static string Flat116(string text) => (text ?? "").Replace("\n", "").Replace(" ", "");
        private string W7aShots116 => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v117", "ui", "regress", "w7a"));
        private IEnumerator Shot116(string name)
        {
            // A passing notice ("已读取存档…") fades after about two seconds; the review picture waits for it.
            double limit = Time.realtimeSinceStartupAsDouble + 4;
            while ((HasActive("Toast") || HasActive("ToastSecond")) && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { Directory.CreateDirectory(W7aShots116); File.WriteAllBytes(Path.Combine(W7aShots116, name + "-" + Screen.width + "x" + Screen.height + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }

        // ---- the screens, each against the session -----------------------------------------------------------------
        /// <summary>The won page's endless block: inside the window, clear of the result sheet and the dice panel, every text
        /// visible and inside the block; the button open or refused with the session's reason.</summary>
        private void AssertEndlessOffer116(bool open, string reason)
        {
            Assert.That(app.Session.State.phase, Is.EqualTo("RunWon"));
            var block = FindActive<RectTransform>("EndlessOffer116"); var area = ScreenRect115(block);
            Assert.That(Inside115(area, new Rect(0, 0, Screen.width, Screen.height)), Is.True, "the endless block is inside the window: " + area);
            foreach (string other in new[] { "RunResult", "ResultDice15" }) Assert.That(area.Overlaps(ScreenRect115(FindActive<RectTransform>(other))), Is.False, "the endless block clears " + other);
            var texts = new[] { "EndlessOfferTitle116", "EndlessOfferRule116_1", "EndlessOfferRule116_2", "EndlessOfferRule116_3" }.Select(n => Child116("EndlessOffer116", n)).ToList();
            Assert.That(texts[0].text, Is.EqualTo("无尽模式"));
            for (int i = 0; i < 3; i++) Assert.That(texts[i + 1].text, Is.EqualTo((i + 1) + ". " + EndlessView116.OfferRules[i]));
            var button = Button("EnterEndless116"); texts.Add(button.transform.Find("Label").GetComponent<TextMeshProUGUI>());
            Assert.That(texts.Last().text, Is.EqualTo("进入无尽"));
            Assert.That(button.interactable, Is.EqualTo(open), "the button follows EnterEndlessError()");
            Assert.That(Inside115(ScreenRect115((RectTransform)button.transform), area), Is.True, "the button is inside the block");
            if (!open) { var why = Child116("EndlessOffer116", "EndlessOfferReason116"); Assert.That(why.text, Is.EqualTo(reason)); texts.Add(why); }
            else Assert.That(HasActive("EndlessOfferReason116"), Is.False);
            foreach (var t in texts) { Visible116(t, t.name); Assert.That(Inside115(ScreenRect115(t.rectTransform), area), Is.True, t.name + " inside the block"); }
            // V1.1.6 W8a: the endless-entry picture on the block's left (the block keeps its rectangle), drawn whole and opaque,
            // and every text and the button to its right, clear of it.
            var picture = FindActive<UnityEngine.UI.Image>("EndlessOfferPicture116"); var picRect = ScreenRect115(picture.rectTransform);
            Assert.That(picture.sprite, Is.Not.Null.And.SameAs(app.endlessIllustration116), "the default style's endless-entry picture");
            Assert.That(picture.preserveAspect && picture.canvasRenderer.GetInheritedAlpha() > .99f, Is.True, "drawn whole and opaque");
            Assert.That(Inside115(picRect, area), Is.True, "the picture is inside the block: " + picRect + " in " + area);
            Assert.That(Mathf.Min(picRect.width, picRect.height), Is.GreaterThanOrEqualTo(GameApp.EndlessPictureSize116 * Screen.height / 1080f - 1), "the picture keeps its size");
            foreach (var t in texts) Assert.That(ScreenRect115(t.rectTransform).Overlaps(picRect), Is.False, t.name + " is clear of the picture");
            Assert.That(ScreenRect115((RectTransform)button.transform).Overlaps(picRect), Is.False, "the button is clear of the picture");
            Assert.That(picRect.xMax, Is.LessThanOrEqualTo(ScreenRect115(texts[0].rectTransform).xMin + .5f), "the title starts right of the picture");
            // The page keeps its own buttons: not entering is "结束挑战".
            foreach (string b in new[] { "Again", "EndBreakdown", "ReturnMenu" }) Assert.That(HasActive(b), Is.True, b);
        }
        private void AssertPreview116(int n)
        {
            var s = app.Session.State; int index = StageTable.IndexOfEndlessStage(app.Config, n); var slot = StageTable.At(app.Config, index);
            Assert.That((s.phase, s.endlessStage, s.stage.stageIndex), Is.EqualTo(("StagePreview", n, index)));
            var start = Button("StartStage").transform.Find("Label").GetComponent<TextMeshProUGUI>();
            Assert.That(start.GetParsedText(), Is.EqualTo("开始无尽第 " + n + " 关")); Visible116(start, "start button");
            var tag = FindActive<TextMeshProUGUI>("StageLabel11"); Assert.That(tag.text, Is.EqualTo("无尽第 " + n + " 关")); Visible116(tag, "top bar stage");
            var caption = FindActive<TextMeshProUGUI>("Chapter"); Assert.That(caption.GetParsedText(), Is.EqualTo("无尽第 " + slot.endlessGroup + " 组 · " + EndlessView116.KindLabel(app.Config, index, false))); VisibleText115(caption, "top bar group");
            Assert.That(HasActive("ChapterDot2") && !HasActive("ChapterDot3"), Is.True, "three points: the stages of the group");
            var view = app.Session.CycleView();
            Assert.That(view.Select(v => v.stageIndex), Is.EqualTo(Enumerable.Range(index - (n - 1) % 3, 3)));
            for (int i = 0; i < 3; i++)
            {
                var v = view[i]; string card = "CycleCard" + i;
                var title = Child116(card, "Title"); Assert.That(title.text, Is.EqualTo(EndlessView116.StageLabel(app.Config, v.stageIndex))); Visible116(title, card + " title");
                Assert.That(Child116(card, "KindTag").text, Is.EqualTo(v.stageKind == "boss" ? "首领" : v.stageKind == "pressure" ? "高压" : "普通"));
                if (v.stageKind == "boss")
                {
                    Assert.That(v.modifierId, Is.EqualTo(s.endlessGroups[slot.endlessGroup - 1].modifierId), "the group's boss");
                    var name = Child116(card, "ModifierName"); Assert.That(name.text, Is.EqualTo(app.Config.Modifier(v.modifierId).displayName)); VisibleText115(name, card + " boss");
                    Assert.That(Flat116(Child116(card, "Loot").text), Does.StartWith(Flat116("战利品 · " + app.Config.Loot(v.lootKind).displayName)), "an endless boss brings loot, never \"终局首领\"");
                    Assert.That(Child116(card, "Goal").text, Is.EqualTo(PlayerNumberFormat.Exact(v.bossTarget)));
                }
                else if (v.stageKind == "normal") Assert.That(Child116(card, "Goal").text, Is.EqualTo(PlayerNumberFormat.Exact(v.normalTarget)));
                else
                {
                    // The pressure card's two options: the normal target and the challenge's (both the session's).
                    var options = FindActive<Transform>(card).GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.name == "OptionInfo").Select(t => Flat116(t.text)).ToArray();
                    string normal = Flat116("目标 " + PlayerNumberFormat.Exact(v.normalTarget)), risk = Flat116("目标 " + PlayerNumberFormat.Exact(v.riskTarget));
                    Assert.That(options.Any(o => o.Contains(normal)) && options.Any(o => o.Contains(risk)), Is.True, card + " options: " + string.Join(" | ", options));
                }
            }
            Assert.That(view.Single(v => v.current).stageIndex, Is.EqualTo(index));
            Assert.That(s.stage.target, Is.EqualTo(slot.IsBoss ? view.Single(v => v.stageIndex == index).bossTarget : view.Single(v => v.stageIndex == index).normalTarget));
            var strip = FindActive<RectTransform>("ChapterStrip16");
            var heads = Enumerable.Range(0, 8).Select(k => strip.Find("StageChapter" + k).GetComponent<TextMeshProUGUI>()).ToArray();
            Assert.That(heads.Select(h => h.text), Has.Member("无尽第 " + slot.endlessGroup + " 组"));
            foreach (var h in heads) Visible116(h, "strip " + h.text);
        }
        private void AssertPlay116(int n)
        {
            var s = app.Session.State; int index = StageTable.IndexOfEndlessStage(app.Config, n); var slot = StageTable.At(app.Config, index);
            Assert.That((s.phase, s.stage.stageIndex, s.stage.stageKind), Is.EqualTo(("HandReady", index, slot.stageKind)));
            var tag = FindActive<TextMeshProUGUI>("StageLabel11"); Assert.That(tag.text, Is.EqualTo("无尽第 " + n + " 关")); Visible116(tag, "top bar stage");
            Assert.That(FindActive<TextMeshProUGUI>("Chapter").GetParsedText(), Does.StartWith("无尽第 " + slot.endlessGroup + " 组 · "));
            if (slot.IsBoss)
            {
                Assert.That(s.stage.modifierId, Is.EqualTo(s.endlessGroups[slot.endlessGroup - 1].modifierId));
                Assert.That(FindActive<TextMeshProUGUI>("BossModifierName").text, Is.EqualTo(app.Config.Modifier(s.stage.modifierId).displayName));
                var loot = FindActive<TextMeshProUGUI>("BossLoot11");
                Assert.That(Flat116(loot.text), Does.StartWith("战利品："), "the group's loot, not \"终局首领\"");
                Assert.That(s.endlessGroups[slot.endlessGroup - 1].lootKind, Is.Not.Empty);
                VisibleText115(loot, "boss loot line");
            }
            else
            {
                // V1.1.8 (D1): the target stands in the top bar only, the pay on the card as a coin and its amount.
                var goal = FindActive<TextMeshProUGUI>("Target"); Assert.That(goal.text, Is.EqualTo("/ " + PlayerNumberFormat.Exact(s.stage.target))); VisibleText115(goal, "stage goal");
                Assert.That(FindActive<TextMeshProUGUI>("StageReward11").text, Is.EqualTo("+" + slot.normalReward));
            }
        }
        private void AssertSettlement116(int n)
        {
            var s = app.Session.State; var slot = StageTable.At(app.Config, s.stage.stageIndex);
            Assert.That((s.phase, s.endlessStage, s.stage.settled), Is.EqualTo(("StageSettlement", n, true)));
            var title = FindActive<TextMeshProUGUI>("Cleared"); Assert.That(title.text, Is.EqualTo("无尽第 " + n + " 关完成")); Visible116(title, "settlement title");
            var kind = Child116("SettleKind15", "Label"); Assert.That(kind.text, Is.EqualTo(EndlessView116.KindLabel(app.Config, s.stage.stageIndex, s.stage.risk))); VisibleText115(kind, "settlement kind");
            var action = Button("SettlementContinue").transform.Find("Label").GetComponent<TextMeshProUGUI>();
            Assert.That(action.text, Is.EqualTo(slot.IsBoss ? "选择战利品" : "进入商店"), "an endless boss is never the last one");
            Assert.That(HasActive("FinalBossNote15"), Is.False);
            if (slot.IsBoss) Assert.That(s.lastStageSettlement.lootKind, Is.Not.Empty);
        }
        private void AssertShop116(int nextEndless)
        {
            var s = app.Session.State; int next = StageTable.IndexOfEndlessStage(app.Config, nextEndless);
            Assert.That((s.phase, s.stage.stageIndex + 1), Is.EqualTo(("Shop", next)));
            var v = app.Session.CycleView().Single(x => x.stageIndex == next);
            string word = v.stageKind == "boss" ? "首领" : v.stageKind == "pressure" ? "高压" : "普通", target = v.stageKind == "boss" ? v.bossTarget : v.normalTarget;
            var title = FindActive<TextMeshProUGUI>("ShopTitle"); Assert.That(title.text, Is.EqualTo("商店 · 无尽第 " + nextEndless + " 关前")); VisibleText115(title, "shop title");
            var line = FindActive<TextMeshProUGUI>("NextStage14");
            Assert.That(Flat116(line.text), Is.EqualTo(Flat116("下一关：无尽第 " + nextEndless + " 关 · " + word + " · 目标 " + PlayerNumberFormat.Exact(target) + (v.stageKind == "pressure" ? " 起" : ""))));
            VisibleText115(line, "next stage line");
            Assert.That(HasActive("BossMark14"), Is.EqualTo(v.stageKind == "boss"));
            Assert.That(Button("ViewCycle").transform.Find("Label").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("查看本组"));
        }
        private void AssertStopped116(int stoppedAt, int cleared, string recordLine, bool newRecord)
        {
            var s = app.Session.State;
            Assert.That((s.phase, s.endlessStoppedAt, s.EndlessStagesCleared()), Is.EqualTo((GameSession.EndlessEndedPhase, stoppedAt, cleared)));
            var title = FindActive<TextMeshProUGUI>("EndTitle"); Assert.That(title.text, Is.EqualTo("通关 · 无尽止步第 " + stoppedAt + " 关")); Visible116(title, "stopped title");
            Assert.That(HasActive("FailureReasonTag"), Is.True);
            var message = FindActive<TextMeshProUGUI>("EndMessage"); Assert.That(message.text, Does.StartWith("提交次数用完了。\n离目标还差").And.EndsWith("分。")); VisibleText115(message, "reason");
            var where = FindActive<TextMeshProUGUI>("EndWhere15"); Assert.That(where.text, Is.EqualTo(EndlessView116.StoppedWhere(app.Config, stoppedAt, s.stage.risk))); Visible116(where, "where it stopped");
            Assert.That(where.text, Does.StartWith("无尽第 " + stoppedAt + " 关 · 第 " + ((stoppedAt - 1) / 3 + 1) + " 组 · "));
            var record = FindActive<TextMeshProUGUI>("EndlessRecord116"); Assert.That(record.text, Is.EqualTo(recordLine)); Visible116(record, "record line");
            Assert.That(HasActive("EndlessNewRecord116"), Is.EqualTo(newRecord), "新纪录");
            var paper = ScreenRect115(FindActive<RectTransform>("RunResult")); var seal = ScreenRect115(FindActive<RectTransform>("RunVictorySeal07"));
            var lines = new[] { ScreenRect115(record.rectTransform), ScreenRect115(where.rectTransform), ScreenRect115(message.rectTransform) };
            foreach (var r in lines) { Assert.That(Inside115(r, paper), Is.True, "on the sheet: " + r); Assert.That(r.Overlaps(seal), Is.False, "clear of the stamp: " + r); }
            Assert.That(ScreenRect115(record.rectTransform).Overlaps(ScreenRect115(where.rectTransform)), Is.False);
            if (newRecord)
            {
                var tag = FindActive<RectTransform>("EndlessNewRecord116"); var mark = tag.GetComponentInChildren<TextMeshProUGUI>();
                Assert.That(mark.text, Is.EqualTo("新纪录")); Visible116(mark, "new record mark");
                Assert.That(Inside115(ScreenRect115(tag), paper) && !ScreenRect115(tag).Overlaps(ScreenRect115(record.rectTransform)), Is.True, "the mark sits beside the record on the sheet");
            }
            var cell = FindActive<RectTransform>("EndEndlessCleared116");
            Assert.That(cell.Find("Caption").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("打过的无尽关数"));
            var value = cell.Find("Value").GetComponent<TextMeshProUGUI>(); Assert.That(value.text, Is.EqualTo(cleared.ToString())); VisibleText115(value, "endless stages cleared");
            Assert.That(FindActive<TextMeshProUGUI>("SealLabel").text, Is.EqualTo("无尽止步"));
            foreach (string b in new[] { "Again", "EndBreakdown", "ReturnMenu" }) Assert.That(HasActive(b), Is.True, b);
            Assert.That(HasActive("EndlessOffer116"), Is.False);
        }
        private string RecordLine116(int best, string difficulty = "D1")
            => "无尽最远（" + app.Config.StartingSet("std").displayName + " · " + app.Config.Difficulty(difficulty).displayName + "）：打过 " + best + " 关";

        // ---- W7A-1, W7A-2 (formal), W7A-3 (new record), W7A-7 ---------------------------------------------------------
        /// <summary>
        /// W7A-1: from the won page into endless mode, endless stages 1-7 cleared (the bosses of groups 1 and 2 with their loot,
        /// the shops between, group 3's boss in its preview), the run stopped at stage 8: every screen names the stage, group,
        /// kind, target and boss the session holds, nothing reads past a table. W7A-2: the block of a formal won run is open and
        /// visible. W7A-3: the stopped page with a new record (none before entering). W7A-7: the five CP1 screenshots.
        /// </summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7A_1_AFormalRunEntersEndlessClearsSevenStagesAndStopsAtTheEighth()
        {
            Assert.That(Screen.width == 1920 && Screen.height == 1080 || Screen.width == 1280 && Screen.height == 720, "run in a fixed 1080p or 720p window");
            var won = FormalWon116(11601);
            yield return ContinueFormal116(won);
            AssertEndlessOffer116(true, null);
            Assert.That(app.FormalRecordLocation111, Does.StartWith(saveDirectory));
            yield return Art073Settle(.3f); yield return Shot116("won-endless-offer");
            string runId = app.Session.State.runId;
            Click("EnterEndless116"); yield return WaitForIdle();
            Assert.That((app.Session.State.phase, app.Session.State.endless, app.Session.State.stage.stageIndex), Is.EqualTo(("Shop", true, 23)));
            Assert.That(app.EndlessEntryRecordKnown116(runId), Is.True, "the record at entering is remembered");
            yield return ResolveLoot116();
            AssertShop116(1);
            for (int n = 1; n <= 7; n++)
            {
                Click("LeaveShop"); yield return WaitForIdle(); yield return Art073Settle(.2f);
                AssertPreview116(n);
                if (n == 3) yield return Shot116("endless-stage-preview");
                Click("StartStage"); yield return StageStarted116();
                AssertPlay116(n);
                yield return QualifyInPlace116();
                AssertPlay116(n);
                Click("EndStage"); yield return WaitForIdle();
                if (app.SettlementRevealPlaying07) Click("SkipSettlementReveal07");
                yield return Art073Settle(.2f);
                AssertSettlement116(n);
                if (n == 3) yield return Shot116("endless-settlement");
                Click("SettlementContinue"); yield return WaitForIdle();
                yield return ResolveLoot116();
                AssertShop116(n + 1);
                if (n == 3) yield return Shot116("endless-shop");
            }
            Assert.That(app.Session.State.endlessGroups.Count, Is.EqualTo(3), "group 3 was planned when group 2's boss was settled");
            Click("LeaveShop"); yield return WaitForIdle(); yield return Art073Settle(.2f);
            AssertPreview116(8);
            Click("StartStage"); yield return StageStarted116();
            yield return StopBySubmissions116();
            Assert.That(app.EndlessEntryRecordKnown116(runId), Is.True);
            AssertStopped116(8, 7, RecordLine116(7), true);
            yield return Shot116("endless-stopped");
            // The main menu names the save's stage, and "继续" returns to the same page.
            Click("ReturnMenu"); yield return Art073Settle(.3f);
            var saved = FindActive<TextMeshProUGUI>("SavedSeed"); Assert.That(saved.text, Does.StartWith("无尽第 8 关 · ")); VisibleText115(saved, "menu save line");
            Click("ContinueRun"); yield return Art073Settle(.3f); if (HasActive("SkipResultReveal")) Click("SkipResultReveal"); yield return null;
            AssertStopped116(8, 7, RecordLine116(7), true);
        }

        /// <summary>
        /// W7A-3 (no new record, and a restart): with a record of 99 stages before entering, a run that stops at stage 1 shows
        /// the record without "新纪录". A second run that clears stage 1 (raising the record from 0 to 1), then has the game
        /// restarted (the interface forgets the record at entering) and stops at stage 2 shows its record without the mark:
        /// it is not guessed.
        /// </summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7A_3_TheRecordLineMarksANewRecordOnlyWhenItKnowsTheRecordAtEntering()
        {
            new FormalRecordStore(Path.Combine(saveDirectory, FormalRecordStore.FileName)).RaiseEndless("std", "D1", 99);
            yield return ContinueFormal116(FormalWon116(11602));
            AssertEndlessOffer116(true, null);
            Click("EnterEndless116"); yield return WaitForIdle(); yield return ResolveLoot116();
            Click("LeaveShop"); yield return WaitForIdle(); AssertPreview116(1);
            Click("StartStage"); yield return StageStarted116();
            yield return StopBySubmissions116();
            AssertStopped116(1, 0, RecordLine116(99), false);

            // The second run plays the second tier, whose record starts at 0: it rises to 1, but the game restarts in between.
            yield return ContinueFormal116(FormalWon116(11603, "D2"));
            Assert.That(app.Session.State.phase, Is.EqualTo("RunWon"));
            Click("EnterEndless116"); yield return WaitForIdle(); yield return ResolveLoot116();
            string runId = app.Session.State.runId; Assert.That(app.EndlessEntryRecordKnown116(runId), Is.True);
            Click("LeaveShop"); yield return WaitForIdle();
            Click("StartStage"); yield return StageStarted116();
            yield return QualifyInPlace116();
            Click("EndStage"); yield return WaitForIdle(); if (app.SettlementRevealPlaying07) Click("SkipSettlementReveal07");
            Click("SettlementContinue"); yield return WaitForIdle(); yield return ResolveLoot116();
            yield return LoadBootstrap(); Click("ContinueRun"); yield return Art073Settle(.3f);
            Assert.That(app.EndlessEntryRecordKnown116(runId), Is.False, "a restart forgets the record at entering");
            AssertShop116(2);
            Click("LeaveShop"); yield return WaitForIdle(); AssertPreview116(2);
            Click("StartStage"); yield return StageStarted116();
            yield return StopBySubmissions116();
            AssertStopped116(2, 1, RecordLine116(1, "D2"), false);
        }

        // ---- W7A-2: refused and practice -------------------------------------------------------------------------------
        /// <summary>A won scene at stage 24 in the debug workspace or practice (the scene's dice are all stage dice when asked,
        /// so none survives the settlement).</summary>
        private IEnumerator WinScene116(bool temporaryDice)
        {
            var s = app.Session.State;
            var scene = Art07Fixtures.Create(app.Config, Art07FixtureKind.G147, s.nextItemSerial, s.nextDieSerial);
            scene.sourceRunId = s.sourceRunId; scene.controllers.Clear(); scene.stageIndex = 23; scene.target = "1"; scene.remainingSubmissions = 1;
            if (temporaryDice) foreach (var die in scene.dice) die.lifetime = "stage_temporary";
            var applied = app.Send(new SessionCommand { kind = CommandKind.ApplyDebugScene, debugScene = scene }); Assert.That(applied.accepted, Is.True, applied.error);
            app.SkipVisual(); if (HasActive("RunDebugScene")) Click("RunDebugScene");
            var submitted = app.Send(new SessionCommand { kind = CommandKind.Submit }); Assert.That(submitted.accepted, Is.True, submitted.error); app.SkipVisual(); yield return null;
            if (app.Session.State.phase == "StageSettlement") { if (app.SettlementRevealPlaying07) Click("SkipSettlementReveal07"); Click("SettlementContinue"); yield return WaitForIdle(); }
            Assert.That(app.Session.State.phase, Is.EqualTo("RunWon"));
            yield return Art073Settle(.2f); if (HasActive("SkipResultReveal")) Click("SkipResultReveal"); yield return null;
        }
        /// <summary>
        /// W7A-2: when EnterEndlessError() is not empty the button is refused and says the session's reason (a debug win
        /// without a permanent die); practice shows no block at all; a debug win with dice may enter (the session allows it).
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7A_2_TheEndlessBlockIsRefusedWithTheSessionsReasonAndAbsentInPractice()
        {
            StartRun("11604");
            Assert.That(app.UnlockDebug("XD is god"), Is.True); Assert.That(app.EnterDebugWorkspace(), Is.True); Click("CloseDialog");
            yield return WinScene116(true);
            Assert.That(app.Session.State.dice.Count(d => d.lifetime == "permanent"), Is.Zero);
            Assert.That(app.Session.EnterEndlessError(), Is.EqualTo(GameSession.EndlessNeedsDice));
            AssertEndlessOffer116(false, GameSession.EndlessNeedsDice);
            yield return WinScene116(false);
            Assert.That(app.Session.EnterEndlessError(), Is.Null, "a debug workspace may enter");
            AssertEndlessOffer116(true, null);
            Click("ReturnMenu"); yield return Art073Settle(.2f);
            Click("MenuHandbook"); Click("Tutorial"); yield return Art073Settle(.2f);
            Assert.That(app.Session.State.debugWorkspace && string.IsNullOrEmpty(app.Session.State.sourceRunId), Is.True, "practice");
            yield return WinScene116(false);
            Assert.That(app.Session.EnterEndlessError(), Is.EqualTo(GameSession.EndlessNotInPractice));
            Assert.That(HasActive("EndlessOffer116") || HasActive("EnterEndless116"), Is.False, "practice offers no endless mode");
        }

        // ---- W7A-5: the debug workspace's jump -------------------------------------------------------------------------
        /// <summary>
        /// W7A-5: the debug panel jumps the workspace to endless stage 1, a group's boss (stage 6) and a stage of group 31
        /// (stage 92); the stage select of each shows the stage, group, kind, targets and boss the session holds. In a hand the
        /// jump is not offered.
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7A_5_TheDebugWorkspaceJumpsToEndlessStages()
        {
            StartRun("11605");
            Assert.That(app.UnlockDebug("XD is god"), Is.True); Assert.That(app.EnterDebugWorkspace(), Is.True);
            foreach (int n in new[] { 1, 6, 92 })
            {
                if (!HasActive("DebugNav5")) app.ShowDebugPanel();
                Click("DebugNav5"); yield return null;
                var field = FindActive<TMP_InputField>("EndlessStage116"); field.text = n.ToString(); yield return null;
                Click("JumpEndless116"); yield return WaitForIdle();
                Assert.That((app.Session.State.phase, app.Session.State.endlessStage), Is.EqualTo(("StagePreview", n)), "jumped to " + n);
                Click("RunDebugScene"); yield return Art073Settle(.2f);
                AssertPreview116(n);
                if (n == 92) Assert.That(FindActive<TextMeshProUGUI>("Chapter").GetParsedText(), Does.StartWith("无尽第 31 组"));
                var preview = app.Session.State.stage;
                app.ShowDebugPanel(); Click("DebugNav5"); yield return null;
                var status = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.text.StartsWith("无尽第 " + n + " 关 · StagePreview", StringComparison.Ordinal));
                Assert.That(status, Is.Not.Null, "the read-only state names the endless stage");
                Assert.That(preview.stageIndex, Is.EqualTo(StageTable.IndexOfEndlessStage(app.Config, n)));
                Click("RunDebugScene"); yield return null;
            }
            Click("StartStage"); yield return WaitForIdle(); app.SkipVisual();
            app.ShowDebugPanel(); Click("DebugNav5"); yield return null;
            Assert.That(Button("JumpEndless116").interactable, Is.False, "not in a hand");
            Click("RunDebugScene"); yield return null;
        }
    }
}
