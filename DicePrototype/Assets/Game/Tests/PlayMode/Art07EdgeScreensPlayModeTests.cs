using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private IEnumerator CaptureEdge07(string id)
        {
            yield return new WaitForSecondsRealtime(.22f);
            yield return new WaitForEndOfFrame();
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            Assert.That(texture,Is.Not.Null);Assert.That(texture.width,Is.EqualTo(Screen.width));
            string output=Path.Combine(saveDirectory,"art07-edge-screens");Directory.CreateDirectory(output);
            File.WriteAllBytes(Path.Combine(output,id+".png"),texture.EncodeToPNG());Object.Destroy(texture);
            File.WriteAllText(Path.Combine(output,id+".json"),JsonUtility.ToJson(new EdgeCapture07{screen=id,width=Screen.width,height=Screen.height,
                frame=Time.frameCount,unity=Application.unityVersion,mvid=typeof(GameApp).Module.ModuleVersionId.ToString(),stateHash=GameSession.StateHash(app.Session.State),
                phase=app.Session.State?.phase,savePath=app.SaveLocation},true));
            TestContext.WriteLine("Actual rendered screen (pending visual review): "+Path.Combine(output,id+".png"));
        }
        [System.Serializable] private sealed class EdgeCapture07
        {public string screen,unity,mvid,stateHash,phase,savePath;public int width,height,frame;public bool isolatedArtTest=true;}

        [UnityTest] public IEnumerator PLAY_ART07_ResultReloadIgnoresNonSubmitPlaceholdersAndPreservesExactStatistics()
        {
            // Reach a normal terminal Run through real UI commands and actual atomic writes.
            // Exhausting all rolls and submitting one die per hand stays below stage 1's target.
            StartRun("70991");Click("StartStage");
            string ordinaryClockKey="art07.runSeconds."+app.Session.State.runId;
            var clockKeys=new System.Collections.Generic.HashSet<string>{ordinaryClockKey};
            try
            {
            // p1.1.1 (W7a): the best multiplier is kept in hundredths, because a lone die's colour is a bonus of +0.25 or
            // +0.5 (x1.25 / x1.5) and no longer a whole colour multiplier. p1.1.5: the hand multiplier x2 or x2.5 (below).
            long expectedTotal=0,expectedMaximum=0,expectedMultiplier=0;
            for(int hand=0;hand<3;hand++)
            {
                while(app.Session.State.hand.rollsRemaining>0){Click("Roll");app.SkipVisual();}
                var lowest=app.Session.State.hand.currentResults.OrderBy(d=>d.currentPip).First();
                ClickDie(lowest.dieId);Click("Confirm");app.SkipVisual();
                var preview=app.Session.PreviewScore();
                // p1.1.5 (RULES_DELTA 2.1-2.3; TEST_CHANGES T-027): a lone die is a scatter, and its colour (one die is always all
                // blue or all red) is a term of the hand multiplier: H = scatter level 0 + that colour's level 0 (x2 blue, x2.5
                // red). The bonus line is empty (colorAdd100 is always 0), so the hand's multiplier is H itself.
                // p1.1.4 had H = x1 and the colour's level-0 bonus (+0.25 / +0.5) as the only bonus.
                Assert.That(preview.primaryHandId,Is.EqualTo("scatter"));
                Assert.That(preview.scatterMult100,Is.EqualTo(app.Config.Hand("scatter").baseMult100));Assert.That(preview.colorHandMult100,Is.EqualTo(app.Config.Color(preview.colorId).baseAdd100));
                Assert.That(preview.totalHandMult100,Is.EqualTo(app.Config.Hand("scatter").baseMult100+app.Config.Color(preview.colorId).baseAdd100));Assert.That(preview.redMult100,Is.EqualTo(100));
                Assert.That(preview.controllerMultiplierNumerator,Is.EqualTo("1"));Assert.That(preview.controllerMultiplierDenominator,Is.EqualTo("1"));
                Assert.That(preview.enchantAdditiveCount,Is.Zero);Assert.That(preview.colorAdd100,Is.Zero);Assert.That(preview.additiveTotal100,Is.Zero);
                Click("Submit");app.SkipVisual();
                var committed=app.Session.State.processedReceipts.Last();Assert.That(committed.command.kind,Is.EqualTo(CommandKind.Submit));
                long value=long.Parse(committed.score,System.Globalization.CultureInfo.InvariantCulture);
                expectedTotal+=value;expectedMaximum=System.Math.Max(expectedMaximum,value);expectedMultiplier=System.Math.Max(expectedMultiplier,preview.totalHandMult100*(100+preview.additiveTotal100)/100);
            }
            Assert.That(app.Session.State.phase,Is.EqualTo("RunFailed"));Assert.That(app.Session.State.isDebug,Is.False);
            Assert.That(app.Session.State.processedReceipts.Count(r=>r.command.kind==CommandKind.Submit),Is.EqualTo(3));
            string ordinaryPath=app.SaveLocation;byte[] ordinary=File.ReadAllBytes(ordinaryPath);
            var store=new AtomicSaveStore(ordinaryPath,app.Config,SaveSlotPolicy.Normal);var loaded=store.Load();
            Assert.That(loaded,Is.Not.Null);Assert.That(store.LastLoadNotice,Is.Null);
            // This is the real Unity serialization boundary, not a hand-built null object.
            Assert.That(loaded.processedReceipts.Any(r=>r.command.kind!=CommandKind.Submit&&r.submission?.breakdown!=null&&string.IsNullOrEmpty(r.submission.breakdown.score)),Is.True);
            string stateHash=GameSession.StateHash(loaded);long sequence=loaded.actionSequence;
            var ordinarySnapshot=JsonUtility.ToJson(loaded);
            AssertResultReloadStatistics07(expectedTotal,expectedMaximum,expectedMultiplier);
            Assert.That(app.UnlockDebug("XD is god"),Is.True);Assert.That(app.EnterDebugWorkspace(),Is.True);
            clockKeys.Add("art07.runSeconds."+app.Session.State.runId);
            Assert.That(PlayerPrefs.HasKey(ordinaryClockKey),Is.True,"A new normal Run has an existing persisted clock before leaving it.");
            // The departed Run already has a clock key; give it a deterministic recorded duration.
            // The active debug clock remains independent, so returning cannot reset this value.
            PlayerPrefs.SetFloat(ordinaryClockKey,3661.25f);PlayerPrefs.Save();
            Assert.DoesNotThrow(()=>app.ReturnNormalWorkspace(),"Returning from debug must ignore non-Submit receipt placeholders, not parse their empty decimal fields.");
            Assert.That(ResultValue15("EndDuration"),Is.EqualTo("01:01:01"),"The first returned result frame must synchronize the ordinary clock before drawing.");
            Assert.That(PlayerPrefs.GetFloat(ordinaryClockKey),Is.EqualTo(3661.25f));
            yield return null;
            Assert.That(app.SaveLocation,Is.EqualTo(ordinaryPath));Assert.That(app.IsDebugWorkspace,Is.False);
            Assert.That(GameSession.StateHash(app.Session.State),Is.EqualTo(stateHash));Assert.That(app.Session.State.actionSequence,Is.EqualTo(sequence));
            Assert.That(StateJson(),Is.EqualTo(ordinarySnapshot));CollectionAssert.AreEqual(ordinary,File.ReadAllBytes(ordinaryPath));
            AssertResultReloadStatistics07(expectedTotal,expectedMaximum,expectedMultiplier);
            yield return app.StartCoroutine(CaptureEdge07("S18-normal-terminal-return"));
            // Cold Bootstrap/Continue reaches the same statistics without a duplicate command.
            yield return LoadBootstrap();Click("ContinueRun");
            Assert.That(ResultValue15("EndDuration"),Is.EqualTo("01:01:01"),"Cold Continue must use the persisted duration on its first result frame, before Update.");
            Assert.That(PlayerPrefs.GetFloat(ordinaryClockKey),Is.EqualTo(3661.25f));
            yield return null;
            Assert.That(app.Session.State.phase,Is.EqualTo("RunFailed"));Assert.That(StateJson(),Is.EqualTo(ordinarySnapshot));
            AssertResultReloadStatistics07(expectedTotal,expectedMaximum,expectedMultiplier);
            CollectionAssert.AreEqual(ordinary,File.ReadAllBytes(ordinaryPath));
            yield return app.StartCoroutine(CaptureEdge07("S18-normal-terminal-cold-reload"));
            // A legacy Run with no recorded clock must remain unknown; viewing it is not a new Run.
            Assert.That(app.UnlockDebug("XD is god"),Is.True);Assert.That(app.EnterDebugWorkspace(),Is.True);
            clockKeys.Add("art07.runSeconds."+app.Session.State.runId);
            PlayerPrefs.DeleteKey(ordinaryClockKey);PlayerPrefs.Save();app.ReturnNormalWorkspace();
            Assert.That(ResultValue15("EndDuration"),Is.EqualTo("未记录"));
            Assert.That(PlayerPrefs.HasKey(ordinaryClockKey),Is.False);
            app.Refresh();yield return null;
            Assert.That(ResultValue15("EndDuration"),Is.EqualTo("未记录"));
            Assert.That(PlayerPrefs.HasKey(ordinaryClockKey),Is.False);
            yield return LoadBootstrap();Click("ContinueRun");
            Assert.That(ResultValue15("EndDuration"),Is.EqualTo("未记录"));
            Assert.That(PlayerPrefs.HasKey(ordinaryClockKey),Is.False);
            Assert.That(StateJson(),Is.EqualTo(ordinarySnapshot));CollectionAssert.AreEqual(ordinary,File.ReadAllBytes(ordinaryPath));
            AssertResultReloadStatistics07(expectedTotal,expectedMaximum,expectedMultiplier);
            yield return app.StartCoroutine(CaptureEdge07("S18-normal-terminal-no-clock"));
            // Filtering by command kind must not turn a damaged real Submit into zero.
            var damaged=loaded.Clone();damaged.processedReceipts.First(r=>r.command.kind==CommandKind.Submit).submission.breakdown.score="";
            var rejected=Assert.Catch<System.Exception>(()=>app.Session.ValidateState(damaged));Assert.That(rejected.GetType().Name,Is.EqualTo("RuleViolation"));
            CollectionAssert.AreEqual(ordinary,File.ReadAllBytes(ordinaryPath));
            }
            finally
            {
                // These GUID Run keys were created by this isolated test. Prevent OnDestroy
                // from writing one back after cleanup; no production timer state is tested below.
                if(app!=null)SettlementField07("runClockKnown07",false);
                foreach(string key in clockKeys)PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }
        private string ResultValue15(string name)
        {
            var text=FindActive<RectTransform>(name).Find("Value").GetComponent<TextMeshProUGUI>();
            text.ForceMeshUpdate();return text.GetParsedText();
        }
        private void AssertResultReloadStatistics07(long total,long maximum,long multiplier100)
        {
            Assert.That(ResultValue15("EndTotalScore"),Is.EqualTo(total.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(ResultValue15("EndMaximumScore"),Is.EqualTo(maximum.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)));
            Assert.That(ResultValue15("EndMaximumMultiplier"),Is.EqualTo(PlayerNumberFormat.Times(multiplier100,100)));
            // p1.1.5 (UPDATE_PLAN 5.5; TEST_CHANGES T-027): a formal run's result names its difficulty after the seed.
            Assert.That(app.Session.State.difficultyId,Is.Not.Empty);
            Assert.That(FindActive<TextMeshProUGUI>("EndStats").text,Is.EqualTo("种子 "+app.Session.State.seed+" · "+app.Config.Difficulty(app.Session.State.difficultyId).displayName));
        }

        [UnityTest] public IEnumerator PLAY_ART07_ResultScreensUseRealTerminalCommandsAndPreserveExactReceipts()
        {
            StartRun("70781");
            Assert.That(app.UnlockDebug("XD is god"),Is.True);Assert.That(app.EnterDebugWorkspace(),Is.True);Click("CloseDialog");
            foreach(string kind in new[]{"win","submissions","temporary","no-dice"})
            {
                var state=app.Session.State;var scene=Art07Fixtures.Create(app.Config,Art07FixtureKind.G147,state.nextItemSerial,state.nextDieSerial);
                scene.sourceRunId=state.sourceRunId;var growth=scene.controllers[0].Clone();scene.controllers.Clear();scene.target=kind=="submissions"?"999999999":"1";
                scene.stageIndex=kind=="win"?23:0;scene.remainingSubmissions=1;
                if(kind=="win")
                {
                    growth.definitionId="C36";scene.controllers.Add(growth);scene.capacityOverride=6;
                    foreach(var current in scene.currentResults.Take(2))
                    {
                        scene.dice.Single(d=>d.dieId==current.dieId).faces.Single(f=>f.faceId==current.currentFaceId).permanentPip=3;
                        current.currentPip=3;
                    }
                    var extra=DiceFactory.CreateStandard(app.Config,scene.dice.Max(d=>d.createdSerial)+1);scene.dice.Add(extra);
                    var face=extra.faces[0];scene.currentResults.Add(new DieHandState{dieId=extra.dieId,currentFaceId=face.faceId,currentPip=face.permanentPip,currentColor=face.baseColor,hasRolled=true});
                }
                if(kind=="temporary")foreach(var die in scene.dice)die.lifetime="stage_temporary";
                if(kind=="no-dice")NoDiceScene111(scene); // p1.1.1: the glass die breaks after a submission (V15ResultsAndEntryPlayModeTests)
                var applied=app.Send(new SessionCommand{kind=CommandKind.ApplyDebugScene,debugScene=scene});Assert.That(applied.accepted,Is.True,applied.error);
                Click("Submit");app.SkipVisual();if(app.Session.State.phase=="StageSettlement")Click("SettlementContinue");
                Assert.That(app.Session.State.phase,Is.EqualTo(kind=="win"?"RunWon":"RunFailed"));
                Assert.That(FindActive<TextMeshProUGUI>("EndTitle").text,Is.EqualTo(kind=="win"?"24 关全部通过":"这一局结束了"));
                string message=FindActive<TextMeshProUGUI>("EndMessage").text;
                if(kind=="submissions")Assert.That(message,Does.Contain("提交次数用完"));
                if(kind=="temporary")Assert.That(message,Does.StartWith("已过关，永久骰用完了\n"));
                if(kind=="no-dice")Assert.That(message,Does.Contain("没有骰子可用了"));
                Assert.That(FindActive<TextMeshProUGUI>("EndStats").text,Does.Contain("调试对局"));
                Assert.That(ResultValue15("EndDuration"),Does.Not.Contain("未记录").Or.EqualTo("调试时长未记录"));
                if(kind=="win")
                {
                    if(HasActive("SkipResultReveal"))Click("SkipResultReveal"); yield return null; Assert.That(app.Session.State.dice.Count,Is.EqualTo(6));Assert.That(app.Session.State.lastSubmission.snapshot.dice,Has.Length.EqualTo(5));
                    Assert.That(FindActive<TextMeshProUGUI>("LastDiceTitle").text,Does.Contain("你的骰子"));
                    foreach(var die in app.Session.State.dice)Assert.That(app.UiDice073.GetFaceOrientation("$static-preview:result-"+die.dieId)?.gameObject.activeInHierarchy,Is.True,die.dieId+" must be visible in the final dice set.");
                    var grown=app.Session.State.processedReceipts.SelectMany(r=>r.effects).Where(e=>e.kind=="FaceValueChanged"&&e.sourceId=="C36"&&e.oldValue==3&&e.newValue==4).ToArray();
                    Assert.That(grown,Has.Length.EqualTo(2));
                    foreach(var effect in grown)
                    {
                        Assert.That(app.Session.State.lastSubmission.snapshot.dice.Single(d=>d.dieId==effect.dieId).permanentFacesCopy.Single(f=>f.faceId==effect.faceId).permanentPip,Is.EqualTo(3));
                        var mesh=app.UiDice073.GetFaceOrientation("$static-preview:result-"+effect.dieId).Find("Face_"+effect.faceId).GetComponent<MeshFilter>().sharedMesh;
                        Assert.That(mesh.name,Does.StartWith("Pips_4_"),"Final display must use the committed permanent upgrade, not the score snapshot.");
                    }
                }
                else
                {
                    Assert.That(HasActive("FailureReasonTag"),Is.True);
                    // The v0.71 result is a printed paper receipt: its title uses
                    // ink while the reason tag continues to carry failure state.
                    var paper=FindActive<RectTransform>("RunResult").GetComponent<UnityEngine.UI.Image>();
                    Assert.That(paper,Is.Not.Null);Assert.That(paper.sprite,Is.SameAs(UiKit.Template("ui_paper_panel")));
                    Assert.That(paper.type,Is.EqualTo(UnityEngine.UI.Image.Type.Sliced));Assert.That(paper.fillCenter,Is.True);
                    Assert.That(FindActive<TextMeshProUGUI>("EndTitle").color,Is.EqualTo(UiKit.Ink));
                }
                string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
                yield return CaptureEdge07("S18-"+kind);
                Click("EndBreakdown");Click("CloseDialog");
                Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            }
        }

        [UnityTest] public IEnumerator PLAY_ART07_DebugPasswordEntryDoesNotChangeOrdinaryRunBeforeExplicitCopy()
        {
            StartRun("70782");Click("StartStage");string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
            Click("Pause");Click("Settings");Click("SettingsTab2");
            // v1.1 (W09, text proposal 5 #2): the password row is hidden until the developer reveals it (Ctrl+Shift+D).
            Assert.That(HasActive("DebugPassword"),Is.False);app.RevealDebugAccess11();
            var field=FindActive<TMP_InputField>("DebugPassword");field.text="xd is god";Click("UnlockDebug");
            Assert.That(app.DebugUnlocked,Is.False);Assert.That(FindActive<TextMeshProUGUI>("DebugPasswordError").text,Does.Contain("口令不匹配"));
            yield return null;field.text="XD is god";Click("UnlockDebug");
            Assert.That(app.DebugUnlocked,Is.True);Assert.That(app.IsDebugWorkspace,Is.False);
            Assert.That(Button("CopyCurrentToDebug").interactable,Is.True);Assert.That(Button("BlankDebug").interactable,Is.True);Assert.That(Button("LoadDebugScene").interactable,Is.True);
            Assert.That(FindActive<TextMeshProUGUI>("Version").text,Does.Contain("debug-run.json"));
            yield return CaptureEdge07("S20-debug-entry");
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            Click("CloseDialog");Assert.That(app.IsDebugWorkspace,Is.False);
        }

        [UnityTest] public IEnumerator PLAY_ART07_FirstRunGuideFollowsRealActionsAndShopWithoutMutatingRules()
        {
            PlayerPrefs.SetInt("art07.guideSeen",0);yield return LoadBootstrap();StartRun("70783");Click("StartStage");
            Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text,Does.StartWith("1 / 4"));
            yield return CaptureEdge07("S19-guide-roll");
            // V1.1.7 (S2, F5): choosing a die belongs to the step of keeping it; the step moves on with the lock.
            Click("Roll");app.SkipVisual();Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text,Does.StartWith("2 / 4"));
            ClickDie("D001");Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text,Does.StartWith("2 / 4"));
            Click("Confirm");yield return WaitForIdle();Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text,Does.StartWith("3 / 4"));
            yield return CaptureEdge07("S19-guide-submit");
            string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);Click("DismissGuide");
            Assert.That(HasActive("FirstRunGuide"),Is.False);Assert.That(PlayerPrefs.GetInt("art07.guideSeen"),Is.EqualTo(1));
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            // The last step runs on a genuine shop reached from a normal, explicitly marked test fixture.
            var fixture=NewBoundaryFixture("art07-guide-shop");fixture.isDebug=false;fixture.debugWorkspace=false;
            // A legal upgraded-dice fixture; retain the real stage target/reward, then earn the score.
            foreach(var die in fixture.dice)foreach(var face in die.faces){face.permanentPip=6;face.baseColor="blue";}
            new AtomicSaveStore(app.SaveLocation,app.Config,SaveSlotPolicy.Normal).Save(fixture);
            PlayerPrefs.SetInt("art07.guideSeen",0);yield return LoadBootstrap();Click("ContinueRun");Click("StartStage");Click("Roll");app.SkipVisual();
            foreach(var die in app.Session.State.dice)ClickDie(die.dieId);Click("Confirm");yield return WaitForIdle();Click("Submit");app.SkipVisual();Assert.That(app.Session.CanEndStage,Is.True);Click("EndStage");Click("SettlementContinue");
            Assert.That(app.Session.State.phase,Is.EqualTo("Shop"));Assert.That(FindActive<TextMeshProUGUI>("GuideTitle").text,Does.StartWith("4 / 4"));
            yield return CaptureEdge07("S19-guide-shop");
        }
    }
}
