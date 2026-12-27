using System;
using System.Collections;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    // V1.1.5 (docs/specs/v115/UPDATE_PLAN.md 9.1; acceptance V115-U01, V115-U02): scatter is an upgradable hand, a colour is
    // a term of the hand multiplier, and the score details show the colour in the hand step and one row each for 回音壁 and
    // 步步高升.
    public sealed partial class GameplayPlayModeTests
    {
        private TextMeshProUGUI Label115(Transform root, string child)
        {
            var label = root.Find(child)?.GetComponent<TextMeshProUGUI>();
            Assert.That(label, Is.Not.Null, root.name + "/" + child);
            return label;
        }

        [UnityTest] public IEnumerator PLAY_V115_U01_ScatterIsOneUpgradableHandAndColoursReadAsHandMultiplier()
        {
            StartRun("11509");
            var scatter = app.Config.Hand("scatter");
            // The hand table: one scatter row, x1 (V1.1.8: no level is printed until there is one).
            app.ShowHandbook(); yield return null;
            var rows = app.canvas.GetComponentsInChildren<RectTransform>(false).Where(r => r.name == "HandbookRow_scatter").ToArray();
            Assert.That(rows.Length, Is.EqualTo(1), "exactly one scatter row");
            Assert.That(rows[0].Find("Level") == null || !rows[0].Find("Level").gameObject.activeSelf, Is.True);
            Assert.That(Label115(rows[0], "Multiplier").text, Is.EqualTo("×1"));
            Click("HandbookRow_scatter"); yield return null;
            var selection = FindActive<TextMeshProUGUI>("HandbookSelection");
            Assert.That(FindActive<TextMeshProUGUI>("HandTitle118").text, Is.EqualTo(scatter.displayName));
            Assert.That(selection.text.Replace("\n", ""), Does.StartWith("什么牌型都没凑成时，算散点")); Assert.That(selection.text, Does.Not.Contain("不能升级"));
            VisibleText115(selection, "scatter explanation");
            // The colour page: each colour adds to the hand multiplier.
            Click("HandbookColors"); yield return null;
            foreach (string id in new[] { "all_red", "all_blue" })
            {
                var row = FindActive<RectTransform>("HandbookRow_" + id); var c = app.Config.Color(id);
                var value = Label115(row, "Value");
                // V1.1.8 (DEEP_PAGES 3.2): the levels are steps; the lit one is the present.
                Assert.That(value.text, Is.EqualTo("加到牌型倍率上"), id);
                for (int step = 0; step < 4; step++)
                    Assert.That(row.Find("LevelStep118_" + step + "/Value").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("+" + PlayerNumberFormat.Ratio(c.baseAdd100 + step * c.addPerLevel100, 100)), id + " " + step);
                Assert.That(Label115(row, "Rule").text.Replace("\n", ""), Does.Contain("和牌型的倍率加在一起"), id);
                VisibleText115(value, id + " value");
            }
            Click("CloseDialog"); yield return null;
            // The shop's 指定升级: scatter is one more hand tile, colours change their hand-multiplier add.
            var scene = InformationScene07(Art07FixtureKind.MaximumTable); scene.stageIndex = 0; scene.target = "1"; scene.remainingSubmissions = 1; scene.gold = 60;
            ApplyInformationScene07(scene);
            Click("Submit"); app.SkipVisual();
            if (app.Session.State.phase == "StageSettlement") Click("SettlementContinue");
            app.SkipVisual(); yield return null;
            Assert.That(app.Session.State.phase, Is.EqualTo("Shop"));
            Click("Study"); yield return null; Canvas.ForceUpdateCanvases();
            var tiles = app.canvas.GetComponentsInChildren<RectTransform>(false).Where(r => r.name == "StudyBuyscatter").ToArray();
            Assert.That(tiles.Length, Is.EqualTo(1), "exactly one scatter tile");
            Assert.That(tiles[0].Find("StudyLevelscatter") == null || !tiles[0].Find("StudyLevelscatter").gameObject.activeSelf, Is.True, "no level is printed until there is one");
            Assert.That(Label115(tiles[0], "StudyChangescatter").text, Does.StartWith("×1 → ×" + PlayerNumberFormat.Ratio(scatter.baseMult100 + scatter.incrementPerLevel100, 100)));
            VisibleText115(Label115(tiles[0], "StudyChangescatter"), "scatter tile");
            foreach (string id in new[] { "all_red", "all_blue" })
            {
                var change = Label115(FindActive<RectTransform>("StudyBuy" + id), "StudyChange" + id);
                Assert.That(change.text, Does.Match(@"^\+\S+ → \+\S+$"), id);
                VisibleText115(change, id + " tile");
            }
            Click("StudyBuyscatter"); yield return null;
            Assert.That(FindActive<TextMeshProUGUI>("StudyEffect114").text, Is.EqualTo("牌型倍率"));
            var steps = FindActive<RectTransform>("StudyDetail114"); Assert.That(steps.Find("LevelStep118_0/Value").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("×1"));
            Assert.That(steps.Find("LevelStep118_1/Value").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("×" + PlayerNumberFormat.Ratio(scatter.baseMult100 + scatter.incrementPerLevel100, 100)));
        }

        [UnityTest] public IEnumerator PLAY_V115_U02_TheScoreDetailsPutTheColourInTheHandStepAndListEchoWallAndClimb()
        {
            StartRun("11508");
            Assert.That(app.Send(new SessionCommand { kind = CommandKind.StartStage }).accepted, Is.True); app.SkipVisual();
            Assert.That(app.Send(new SessionCommand { kind = CommandKind.Roll }).accepted, Is.True); app.SkipVisual(); yield return null;
            Assert.That(app.UnlockDebug("XD is god"), Is.True); Assert.That(app.EnterDebugWorkspace(), Is.True);
            // Five red dice showing 1-5, all locked in order: a five-long straight, all red. 首当其冲 retriggers the first
            // die (one retrigger event: 回音壁 +25 base), 步步高升 multiplies a straight of exactly the required length by 1.5.
            var scene = app.Session.ExportDebugScene();
            Assert.That(scene.dice.Count, Is.EqualTo(5));
            var ids = scene.dice.Select(d => d.dieId).ToList();
            for (int i = 0; i < ids.Count; i++) foreach (var f in scene.dice[i].faces) { f.permanentPip = i + 1; f.baseColor = "red"; f.isGold = false; }
            scene.orderedLockedIds.Clear();
            foreach (var r in scene.currentResults.OrderBy(r => ids.IndexOf(r.dieId))) { r.currentPip = ids.IndexOf(r.dieId) + 1; r.currentColor = "red"; r.isLocked = true; scene.orderedLockedIds.Add(r.dieId); }
            int serial = app.Session.State.nextItemSerial;
            scene.controllers.Clear();
            foreach (string id in new[] { "C03", "C159", "C160" })
            {
                scene.controllers.Add(new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = "none", state = new ControllerDynamicState() });
                serial++;
            }
            scene.target = "100000"; scene.remainingSubmissions = 2; scene.modifierId = "";
            ApplyInformationScene07(scene); yield return null;
            Click("Submit"); app.SkipVisual(); yield return null;
            var b = app.Session.State.lastSubmission.breakdown;
            Assert.That((b.primaryHandId, b.colorId, b.colorHandMult100, b.retriggerEvents, b.retriggerBaseAdd), Is.EqualTo(("straight", "all_red", 150, 1L, 25L)));
            Assert.That(b.additiveEntries == null || b.additiveEntries.All(e => e.kind != "color"), Is.True, "no colour entry in the bonus line");
            Click("PreviousSubmission"); yield return null;
            Click("FullScoreDetails"); yield return null; Canvas.ForceUpdateCanvases();
            var global = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.name.StartsWith("GlobalStep", StringComparison.Ordinal)).ToArray();
            var hand = global.Where(t => t.text.StartsWith("牌型倍率", StringComparison.Ordinal)).ToArray();
            Assert.That(hand.Length, Is.EqualTo(1), string.Join(" | ", global.Select(t => t.text)));
            Assert.That(hand[0].text, Does.Contain("（含 " + app.Config.Color("all_red").displayName + " +1.5）"));
            Assert.That(global.Count(t => t.text.StartsWith(app.Config.Controller("C160").displayName, StringComparison.Ordinal)), Is.EqualTo(1), "one 回音壁 row");
            Assert.That(global.Count(t => t.text.StartsWith(app.Config.Controller("C159").displayName, StringComparison.Ordinal)), Is.EqualTo(1), "one 步步高升 row");
            Assert.That(global.Where(t => t.name.Contains("Bonus")).All(t => !t.text.Contains(app.Config.Color("all_red").displayName)), Is.True, "no colour under the bonus line");
            foreach (var label in hand.Concat(global.Where(t => t.text.Contains(app.Config.Controller("C160").displayName))))
            {
                label.ForceMeshUpdate();
                Assert.That(label.isActiveAndEnabled && !label.isTextTruncated, Is.True, label.text);
            }
            // The rebuilt total is the score (ScoreExplanation throws on any mismatch; the last step lands on the score).
            var trace = ScoreExplanation.Build(app.Session.State.lastSubmission.snapshot, b, app.Config);
            Assert.That(ExactFraction.Parse(trace.global.Last().after).ToString(), Is.EqualTo(ExactFraction.Parse(b.score).ToString()));
            Click("CloseDialog"); yield return null;
        }
    }
}
