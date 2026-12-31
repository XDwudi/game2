using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    // V1.1.5 (docs/specs/v115/UPDATE_PLAN.md 5.5; acceptance V115-D02, V115-D05): the difficulty choice of the new-run dialog.
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly string[] Tiers115 = { "D1", "D2", "D3", "D4", "D5" };

        /// <summary>Writes the formal record file the dialog reads and drops the cached store so the next read sees it.</summary>
        private void WriteDifficultyRecord115(int cleared)
        {
            File.WriteAllText(app.FormalRecordLocation111, "{\"schema\":1,\"historicalHighestHandScore\":\"0\",\"highestDifficultyCleared\":" + cleared + "}\n");
            typeof(GameApp).GetField("formalRecords111", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, null);
        }
        private RectTransform DifficultyCard115(string id)
        {
            var matches = app.canvas.GetComponentsInChildren<RectTransform>(false).Where(r => r.name == "Difficulty_" + id && r.gameObject.activeInHierarchy).ToArray();
            Assert.That(matches.Length, Is.EqualTo(1), "Expected one active difficulty card " + id);
            return matches[0];
        }
        private static string CardText115(RectTransform card, string child) => card.Find(child).GetComponent<TextMeshProUGUI>().text;
        private Rect ScreenRect115(RectTransform r)
        {
            var corners = new Vector3[4]; r.GetWorldCorners(corners);
            Camera cam = app.canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : app.canvas.worldCamera;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
        private static bool Inside115(Rect inner, Rect outer, float slack = 1f)
            => inner.xMin >= outer.xMin - slack && inner.yMin >= outer.yMin - slack && inner.xMax <= outer.xMax + slack && inner.yMax <= outer.yMax + slack;

        [UnityTest] public IEnumerator PLAY_V115_D02_ANewPlayerCanOnlyStartTheFirstTier()
        {
            Click("NewRun"); yield return null;
            var first = Button("Difficulty_D1"); Assert.That(first.interactable, Is.True);
            Assert.That(CardText115(DifficultyCard115("D1"), "DifficultyState"), Is.EqualTo("✓ 已选择"));
            foreach (string id in Tiers115.Skip(1))
            {
                var card = DifficultyCard115(id);
                Assert.That(card.GetComponent<Button>(), Is.Null, id + " is locked: no button");
                Assert.That(card.GetComponentsInChildren<Graphic>(true).Any(g => g.raycastTarget), Is.False, id + " takes no click");
                string previous = app.Config.difficulties[Array.IndexOf(Tiers115, id) - 1].displayName;
                Assert.That(CardText115(card, "DifficultyState"), Is.EqualTo("通关" + previous + "后解锁"), id);
            }
            Click("StartNew"); yield return null;
            Assert.That(app.Session.State.difficultyId, Is.EqualTo("D1"));
            Assert.That(app.Session.State.stage.target, Is.EqualTo(app.Config.StageNormalTarget("D1", 0)));
        }

        [UnityTest] public IEnumerator PLAY_V115_D02_AClearedTierOpensTheNextAndTheChoiceIsRemembered()
        {
            WriteDifficultyRecord115(1);
            Assert.That(app.DifficultyUnlocked115("D2"), Is.True); Assert.That(app.DifficultyUnlocked115("D3"), Is.False);
            Click("NewRun"); yield return null;
            Assert.That(CardText115(DifficultyCard115("D1"), "DifficultyState"), Is.EqualTo("✓ 已选择"), "a new player's remembered tier is the first");
            Click("Difficulty_D2"); yield return null;
            Assert.That(CardText115(DifficultyCard115("D2"), "DifficultyState"), Is.EqualTo("✓ 已选择"));
            Assert.That(CardText115(DifficultyCard115("D1"), "DifficultyState"), Is.EqualTo("已通关"));
            Assert.That(DifficultyCard115("D3").GetComponent<Button>(), Is.Null, "D3 stays locked");
            Click("StartNew"); yield return null;
            Assert.That(app.Session.State.difficultyId, Is.EqualTo("D2"));
            Assert.That(app.Session.State.stage.target, Is.EqualTo(app.Config.StageNormalTarget("D2", 0)));
            Assert.That(PlayerPrefs.GetString(GameApp.DifficultyPref115), Is.EqualTo("D2"));
            Assert.That(app.DefaultNewRunDifficulty115, Is.EqualTo("D2"), "the next dialog preselects the remembered tier");
            WriteDifficultyRecord115(0);
            Assert.That(app.DefaultNewRunDifficulty115, Is.EqualTo("D1"), "a remembered tier that is locked again falls back to the first");
        }

        /// <summary>The label is drawn on screen: active, not cut off, every glyph visible, inside the window.</summary>
        private void VisibleText115(TextMeshProUGUI label, string what)
        {
            Assert.That(label != null && label.isActiveAndEnabled && !label.canvasRenderer.cull, Is.True, what + " is drawn");
            label.ForceMeshUpdate();
            Assert.That(label.isTextTruncated, Is.False, what + " is cut off: " + label.text);
            var ink = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c => !char.IsWhiteSpace(c.character)).ToArray();
            Assert.That(ink.Length > 0 && ink.All(c => c.isVisible), Is.True, what + " draws every glyph");
            Assert.That(Inside115(ScreenRect115(label.rectTransform), new Rect(0, 0, Screen.width, Screen.height)), Is.True, what + " is inside the window");
        }

        // V115-D06 part A: the run's tier in the stage preview, the pause menu, the run result and the menu record line. A
        // debug win shows the tier but opens nothing (V115-D02). Part B, the unlock notice after a real formal win, runs on a
        // winning simulator trace of the final curves (W9 replay and its PlayMode twin), so it is not here.
        [UnityTest] public IEnumerator PLAY_V115_D06_TheRunsTierShowsInThePreviewThePauseMenuTheResultAndTheMenuRecord()
        {
            WriteDifficultyRecord115(1);
            app.Refresh(); yield return null;
            string first = app.Config.Difficulty("D1").displayName, second = app.Config.Difficulty("D2").displayName;
            var record = FindActive<TextMeshProUGUI>("MenuRecord111");
            // V1.1.8 (D5): without a best hand the line is the cleared tier alone.
            Assert.That(record.text, Is.EqualTo("最高通关 " + first)); VisibleText115(record, "menu record");
            Click("NewRun"); yield return null;
            Click("Difficulty_D2"); yield return null;
            SeedField117().text = "11506";
            Click("StartNew"); yield return null; yield return null;
            Assert.That((app.Session.State.difficultyId, app.Session.State.phase), Is.EqualTo(("D2", "StagePreview")));
            // V1.1.8 (D2): the tier is named once, over the rules of the run; the goals say the goal.
            var heading = FindActive<TextMeshProUGUI>("RulesHeading114");
            Assert.That(heading.text, Is.EqualTo("本局规则 · " + second)); VisibleText115(heading, "stage preview rules");
            var goals = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.name == "GoalLabel" && t.isActiveAndEnabled).ToArray();
            Assert.That(goals.Length, Is.Positive);
            foreach (var goal in goals) { Assert.That(goal.text, Does.StartWith("目标分数").And.Not.Contain(second)); VisibleText115(goal, "stage preview goal"); }
            Click("Pause"); yield return null;
            var info = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).Single(t => t.name == "Info" && t.text.StartsWith("进度已保存", StringComparison.Ordinal));
            Assert.That(info.text, Does.EndWith("\n难度 " + second)); VisibleText115(info, "pause menu");
            Click("CloseDialog"); yield return null;
            // A debug win of this run: the result names the tier, the record does not move.
            var scene = InformationScene07(Art07FixtureKind.MaximumTable); scene.stageIndex = 23; scene.target = "1"; scene.remainingSubmissions = 1;
            ApplyInformationScene07(scene);
            Assert.That(app.Session.State.difficultyId, Is.EqualTo("D2"), "the debug copy keeps the run's tier");
            Click("Submit"); app.SkipVisual();
            if (app.Session.State.phase == "StageSettlement") Click("SettlementContinue");
            Assert.That(app.Session.State.phase, Is.EqualTo("RunWon"));
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return null;
            var stats = FindActive<TextMeshProUGUI>("EndStats");
            Assert.That(stats.text, Does.StartWith("难度 " + second)); Assert.That(stats.text, Does.Not.Contain("已解锁"));
            VisibleText115(stats, "run result");
            Assert.That((app.DifficultyUnlocked115("D2"), app.DifficultyUnlocked115("D3")), Is.EqualTo((true, false)), "a debug win opens nothing");
        }

        [Serializable] private sealed class TraceStep115
        {
            public string kind, offerId, itemInstanceId, targetDieId, targetFaceId, handId, upgradeId, difficultyId;
            public string[] dieIds, controllerIds, targetFaceIds; public int[] targetPips; public bool risk; public uint seed;
        }
        [Serializable] private sealed class Trace115 { public uint seed; public string configVersion, difficultyId, terminalPhase; public TraceStep115[] steps; }

        // V115-D06 part B and V115-D02: a real formal first-tier win - the simulator's full winning trace of seed 5000 at D1
        // on the final curves (evidence/v115/balance/trace_p115_D1_5000.json) - sent through the game's own command path,
        // the decisive submission clicked. The result page says the second tier opened, the record says one tier cleared,
        // the menu shows it and the next dialog offers D2.
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V115_D06_AFormalFirstTierWinOpensTheSecondTierAndSaysSo()
        {
            // p1.1.6 (TEST_CHANGES P-01): the same seed-5000 D1 run recorded by the simulator on the p1.1.6 configuration.
            // p1.1.7 (v117 TEST_CHANGES P1-01): the first-tier release trace of p1.1.7 (tools/v117_record_traces.py), whatever its seed.
            // p1.2.0 (v12 TEST_CHANGES T-229): the first-tier release trace of p1.2.0 (tools/v12_record_traces.py).
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v12", "balance", "p120_D1_std_main.json"));
            var trace = JsonUtility.FromJson<Trace115>(File.ReadAllText(path));
            Assert.That((trace.configVersion, trace.difficultyId, trace.terminalPhase), Is.EqualTo((app.Config.configVersion, "D1", "RunWon")));
            WriteDifficultyRecord115(0);
            Click("NewRun"); yield return null;
            SeedField117().text = trace.seed.ToString();
            Click("StartNew"); yield return null;
            Assert.That((app.Session.State.difficultyId, app.Session.State.isDebug, app.Session.State.seed), Is.EqualTo(("D1", false, trace.seed)));
            int last = Array.FindLastIndex(trace.steps, s => s.kind == "Submit");
            Assert.That(last, Is.GreaterThan(1));
            for (int i = 1; i < last; i++)
            {
                var step = trace.steps[i];
                var kind = (CommandKind)Enum.Parse(typeof(CommandKind), step.kind);
                if (kind == CommandKind.ConfirmLocks)
                    foreach (string id in step.dieIds ?? Array.Empty<string>()) Assert.That(app.Session.TogglePending(id), Is.True, "select " + id + " at step " + i);
                var result = app.Send(new SessionCommand { kind = kind, seed = step.seed, risk = step.risk, offerId = step.offerId, itemInstanceId = step.itemInstanceId,
                    targetDieId = step.targetDieId, targetFaceId = step.targetFaceId, handId = step.handId, dieIds = step.dieIds ?? Array.Empty<string>(),
                    targetPips = step.targetPips ?? Array.Empty<int>(), controllerIds = step.controllerIds ?? Array.Empty<string>(), upgradeId = step.upgradeId,
                    targetFaceIds = step.targetFaceIds ?? Array.Empty<string>() });
                Assert.That(result.accepted, Is.True, kind + " at step " + i + ": " + result.error);
                app.SkipVisual();
                if (i % 40 == 0) yield return null;
            }
            Assert.That(app.Session.State.stage.stageIndex, Is.EqualTo(23), "the decisive submission of the last stage is next");
            Assert.That(Button("Submit").interactable, Is.True, "phase " + app.Session.State.phase);
            Assert.That(app.DifficultyUnlocked115("D2"), Is.False, "nothing opens before the win");
            Click("Submit"); app.SkipVisual(); yield return null;
            // p1.1.6 (TEST_CHANGES P-01): the p1.1.6 run reached the last target with submissions left and ended the stage
            // itself (the trace's EndStage step); the p1.1.5 run had used its last submission. The player does the same here.
            if (trace.steps[last + 1].kind == "EndStage")
            {
                Assert.That((app.Session.State.phase, app.Session.State.stage.qualified), Is.EqualTo(("HandReady", true)), "the last target is met");
                Click("EndStage"); app.SkipVisual(); yield return null;
            }
            if (app.Session.State.phase == "StageSettlement") { Click("SettlementContinue"); app.SkipVisual(); yield return null; }
            Assert.That(app.Session.State.phase, Is.EqualTo("RunWon"));
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return null;
            string first = app.Config.Difficulty("D1").displayName, second = app.Config.Difficulty("D2").displayName;
            var stats = FindActive<TextMeshProUGUI>("EndStats");
            Assert.That(stats.text, Does.StartWith("难度 " + first)); Assert.That(stats.text, Does.Contain(" · 已解锁 " + second));
            VisibleText115(stats, "run result");
            Assert.That((app.DifficultyUnlocked115("D2"), app.DifficultyUnlocked115("D3")), Is.EqualTo((true, false)));
            Assert.That(app.HighestDifficultyCleared115, Is.EqualTo(1));
            Assert.That(app.DefaultNewRunDifficulty115, Is.EqualTo("D1"), "the remembered tier stays the one played until the player picks D2");
        }

        [UnityTest] public IEnumerator PLAY_V115_D05_TheDifficultyRowFitsTheDialogAndEveryTextStaysInItsCard()
        {
            WriteDifficultyRecord115(2);
            Click("NewRun"); yield return null; yield return new WaitForEndOfFrame();
            Canvas.ForceUpdateCanvases();
            var dialog = app.canvas.GetComponentsInChildren<RectTransform>(false).Single(r => r.name == "Dialog" && r.Find("DifficultyRow115") != null);
            Rect dialogRect = ScreenRect115(dialog), start = ScreenRect115(Button("StartNew").GetComponent<RectTransform>());
            Assert.That(Inside115(dialogRect, new Rect(0, 0, Screen.width, Screen.height)), Is.True, "the dialog fits the screen: " + dialogRect);
            var rects = Tiers115.Select(id => ScreenRect115(DifficultyCard115(id))).ToArray();
            for (int i = 0; i < rects.Length; i++)
            {
                Assert.That(Inside115(rects[i], dialogRect), Is.True, Tiers115[i] + " inside the dialog");
                Assert.That(rects[i].Overlaps(start), Is.False, Tiers115[i] + " clear of the start button");
                for (int j = i + 1; j < rects.Length; j++) Assert.That(rects[i].Overlaps(rects[j]), Is.False, Tiers115[i] + " / " + Tiers115[j]);
                var card = DifficultyCard115(Tiers115[i]);
                foreach (var text in card.GetComponentsInChildren<TextMeshProUGUI>(false))
                {
                    text.ForceMeshUpdate();
                    Assert.That(text.isTextOverflowing, Is.False, Tiers115[i] + "/" + text.name + " overflows: " + text.text);
                    Assert.That(text.textInfo.characterCount, Is.GreaterThan(0), Tiers115[i] + "/" + text.name + " draws nothing");
                    var bounds = text.textBounds; var box = text.rectTransform.rect;
                    Assert.That(bounds.min.x >= box.xMin - 1 && bounds.max.x <= box.xMax + 1 && bounds.min.y >= box.yMin - 1 && bounds.max.y <= box.yMax + 1, Is.True,
                        Tiers115[i] + "/" + text.name + " ink leaves its box: " + text.text);
                    Assert.That(Inside115(ScreenRect115(text.rectTransform), rects[i]), Is.True, Tiers115[i] + "/" + text.name + " box leaves the card");
                }
            }
            // One emphasised button on screen: the start button.
            Assert.That(Button("StartNew").interactable, Is.True);
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v115", "screens"));
            Directory.CreateDirectory(folder);
            // The dialog fades in over about 0.2 s; capture the settled frame.
            float settle = Time.realtimeSinceStartup + 0.8f; while (Time.realtimeSinceStartup < settle) yield return null;
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(folder, "newrun-" + Screen.width + "x" + Screen.height + "-" + (ThemeRegistry.Current?.Id ?? "default") + ".png"), shot.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(shot); }
        }
    }
}
