using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Profiling;

namespace DiceCraft.Verification
{
    public sealed partial class Art073CaptureTour
    {
        [Serializable] private sealed class ReleaseReplayReport
        {
            public string schema="v11-windows-replay-1",status="running",error="",theme,buildGuid,buildIdentity,platform,
                playerDataPath,traceSha256,terminalPhase,unityVersion,artVersion,rulesVersion;
            // v1.1.5: the tier the run was started on (picked on the new-run dialog) and the formal record around the run.
            public string difficultyId="";public int clearedTierBefore=-1,clearedTierAfter=-1;
            public string startingSetId="",route="";
            public int setTierBefore=-1,setTierAfter=-1,endlessStoppedAt,endlessRecord;
            public List<string> stateHashes=new List<string>();
            public List<string> milestones=new List<string>();
            // v1.1.7: the start of the run as the session holds it (ReplayState117.Start), the trait as the new-run dialog, the
            // play page and the first shop print it (empty without a trait), the card slots taken then, and every mark as "step:mark".
            public string[] startDiceKinds=Array.Empty<string>();
            public string startTraitId="",newRunTrait="",traitCard="",shopCapacity="";
            public int startSlots=-1,startSlotsUsed=-1,startCards=-1,shopSlotsUsed=-1,shopSlots=-1;
            public List<string> marks=new List<string>();
            public bool isEditor;
            public int screenWidth,screenHeight,stepsSent,traceSteps,logErrors,finalStage;
            public string titleAtlasFormat="";
            public bool titleAtlasReadable;
            public int titleAtlasWidth,titleAtlasHeight,titleAtlasMipCount;
            public long titleAtlasTextureBytes,titleAtlasRuntimeBytes;
            public List<string> images;
            public List<ReplayTextFrame> textFrames;

            public void MeasureTitleAtlas(Texture2D atlas)
            {
                if(atlas==null)return;
                titleAtlasWidth=atlas.width;
                titleAtlasHeight=atlas.height;
                titleAtlasMipCount=atlas.mipmapCount;
                titleAtlasFormat=atlas.graphicsFormat.ToString();
                titleAtlasReadable=atlas.isReadable;
                titleAtlasRuntimeBytes=Profiler.GetRuntimeMemorySizeLong(atlas);
                // Storage of the texture data. The profiler also counts native object overhead.
                for(int mip=0;mip<titleAtlasMipCount;mip++)
                    titleAtlasTextureBytes+=GraphicsFormatUtility.ComputeMipmapSize(
                        Mathf.Max(1,atlas.width>>mip),Mathf.Max(1,atlas.height>>mip),atlas.graphicsFormat);
            }
        }
        private string releaseTheme;
        private int releaseLogErrors;
        [Serializable] private sealed class ReplayTextField
        {
            public string path, text;
        }
        [Serializable] private sealed class ReplayTextFrame
        {
            public ReplayScoreFocus scoreFocus;
            public string image;
            public List<ReplayTextField> fields=new List<ReplayTextField>();
        }
        private readonly List<ReplayTextFrame> releaseTextFrames=new List<ReplayTextFrame>();

        // Keep each live label alongside the pixels from the same end-of-frame.
        // Partially clipped labels retain their full parsed string for the reviewer.
        [Serializable] private sealed class ReplayScoreFocus
        {
            public string path,text,handId;
        }

        private void RecordReleaseText(Canvas canvas,string image,TextMeshProUGUI focus=null,
            UnityEngine.UI.ScrollRect scroll=null,string handId=null)
        {
            var frame=new ReplayTextFrame{image=image};
            var corners=new Vector3[4];
            foreach(var label in canvas.GetComponentsInChildren<TextMeshProUGUI>(false))
            {
                if(!label.isActiveAndEnabled||label.canvasRenderer.cull||label.color.a<=0||
                    label.canvasRenderer.GetInheritedAlpha()<=0||label.textInfo==null)continue;
                var targetCanvas=label.canvas;
                if(targetCanvas==null||!targetCanvas.isActiveAndEnabled)continue;
                var camera=targetCanvas.renderMode==RenderMode.ScreenSpaceOverlay?null:targetCanvas.worldCamera;
                label.rectTransform.GetWorldCorners(corners);
                var minimum=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
                var maximum=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
                foreach(var corner in corners)
                {
                    var pixel=RectTransformUtility.WorldToScreenPoint(camera,corner);
                    minimum=Vector2.Min(minimum,pixel);
                    maximum=Vector2.Max(maximum,pixel);
                }
                if(maximum.x<=0||maximum.y<=0||minimum.x>=Screen.width||minimum.y>=Screen.height)continue;
                bool drawn=false;
                for(int i=0;i<label.textInfo.characterCount;i++)
                    if(label.textInfo.characterInfo[i].isVisible){drawn=true;break;}
                if(!drawn)continue;
                string parsed=label.GetParsedText();
                if(string.IsNullOrWhiteSpace(parsed))continue;
                var names=new Stack<string>();
                for(var node=label.transform;node!=null&&node!=canvas.transform;node=node.parent)
                    names.Push(node.name);
                var field=new ReplayTextField{path=string.Join("/",names),text=parsed};
                frame.fields.Add(field);
                if(label==focus)
                {
                    RequireScoreTextInViewport(scroll,focus);
                    frame.scoreFocus=new ReplayScoreFocus{path=field.path,text=field.text,handId=handId};
                }
            }
            if(focus!=null&&frame.scoreFocus==null)throw new InvalidOperationException("The captured image has no visible score focus: "+image);
            releaseTextFrames.Add(frame);
        }

        private void CountReleaseLog(string message,string stackTrace,LogType type)
        {
            if(type==LogType.Exception||type==LogType.Assert||type==LogType.Error)
                Interlocked.Increment(ref releaseLogErrors);
        }

        private void OnDestroy()
        {
            if(releaseTheme!=null)Application.logMessageReceivedThreaded-=CountReleaseLog;
        }

        private IEnumerator DriveReleaseRun()
        {
            var measured=new ReleaseReplayReport{images=report.images,textFrames=releaseTextFrames,platform=Application.platform.ToString(),
                isEditor=Application.isEditor,buildGuid=Application.buildGUID,playerDataPath=Application.dataPath,
                unityVersion=Application.unityVersion,artVersion=GameApp.ArtVersion,
                buildIdentity=Resources.Load<TextAsset>("BuildIdentity")?.text};
            // Drive nested capture and settle iterators here, so a failure in either becomes a persisted failed run.
            var stack=new Stack<IEnumerator>();
            stack.Push(RunRelease(measured));
            while(stack.Count>0)
            {
                object current;
                try
                {
                    var top=stack.Peek();
                    if(!top.MoveNext()){stack.Pop();continue;}
                    current=top.Current;
                    if(current is IEnumerator child&&!(current is CustomYieldInstruction)){stack.Push(child);continue;}
                }
                catch(Exception ex){measured.error=ex.ToString();break;}
                yield return current;
            }
            measured.logErrors=Volatile.Read(ref releaseLogErrors);
            measured.status=measured.error.Length==0&&measured.logErrors==0?"completed":"failed";
            File.WriteAllText(Path.Combine(directory,"tour.json"),JsonUtility.ToJson(measured,true));
            Application.Quit(measured.status=="completed"?0:3);
        }

        private IEnumerator RunRelease(ReleaseReplayReport measured)
        {
            if(measured.isEditor||Application.platform!=RuntimePlatform.WindowsPlayer||string.IsNullOrEmpty(measured.buildIdentity))
                throw new InvalidOperationException("R-05 requires the Windows player with its embedded build identity.");
            if(string.IsNullOrWhiteSpace(releaseTheme)||string.IsNullOrEmpty(tracePath))
                throw new InvalidDataException("A theme and full release trace are required.");
            using(var stream=File.OpenRead(tracePath))
            using(var sha=SHA256.Create())
                measured.traceSha256=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
            var trace=JsonUtility.FromJson<Trace>(File.ReadAllText(tracePath));
            if(trace?.steps==null||trace.steps.Length<2||trace.steps[0].kind!="NewRun"||trace.steps[0].seed!=trace.seed||
                !(trace.route=="main"&&(trace.terminalPhase=="RunWon"||trace.terminalPhase=="RunFailed")||
                  trace.route=="endless"&&trace.terminalPhase==GameSession.EndlessEndedPhase||
                  trace.route=="through-three"&&trace.terminalPhase=="StagePreview"))
                throw new InvalidDataException("Expected a validated W9 main, endless, or third-stage replay.");
            measured.route=trace.route;
            GameApp app=null;
            float deadline=Time.realtimeSinceStartup+90;
            while((app=FindAnyObjectByType<GameApp>())==null||!app.StartupReady07)
            {
                if(Time.realtimeSinceStartup>=deadline)throw new TimeoutException("Player startup timed out.");
                yield return null;
            }
            var theme=ThemeRegistry.Find(releaseTheme);
            if(theme==null||theme.Preview||app.Config.configVersion!=trace.configVersion)
                throw new InvalidOperationException("Requested theme is unavailable to players, or trace rules differ.");
            if(Screen.width!=1920||Screen.height!=1080)
                throw new InvalidOperationException("R-05 requires an actual 1920x1080 player window.");
            yield return RunReleaseNavigation(app,trace,measured);
            measured.terminalPhase=app.ViewState.phase;
            measured.finalStage=app.ViewState.stage.stageIndex+1;
            measured.clearedTierAfter=app.HighestDifficultyCleared115;
            var record=new FormalRecordStore(app.FormalRecordLocation111);
            measured.setTierAfter=record.HighestDifficultyClearedIn(measured.startingSetId);
            measured.endlessStoppedAt=app.ViewState.endlessStoppedAt;
            measured.endlessRecord=record.EndlessStagesCleared(measured.startingSetId,measured.difficultyId);
            if(record.LastLoadIssue!=null||record.ReadBlocked||record.HighestDifficultyCleared!=measured.clearedTierAfter||
               record.HistoricalHighestHandScoreText!=app.ViewState.highestHandScore||
               measured.endlessRecord!=app.ViewState.EndlessStagesCleared())
                throw new InvalidDataException("Formal record differs from the completed release replay.");
            if(measured.terminalPhase!=trace.terminalPhase)throw new InvalidDataException("Terminal replay phase differs from validated trace.");
            yield return CaptureRelease(app,"final-"+measured.terminalPhase);
        }

        private IEnumerator RunReleaseNavigation(GameApp app,Trace trace,ReleaseReplayReport measured)
        {
            app.UseNormalReleaseCaptureSpeed11();
            app.ApplyTheme11(releaseTheme);
            measured.theme=app.ThemeId11;
            measured.rulesVersion=app.Config.configVersion;
            measured.traceSteps=trace.steps.Length-1;
            yield return Settle(app);
            yield return new WaitForEndOfFrame();
            measured.MeasureTitleAtlas(UiKit.TitleFont?.atlasTexture);
            measured.screenWidth=Screen.width;measured.screenHeight=Screen.height;
            var printedFrame=ReleaseNode<UnityEngine.UI.Image>(app,"MenuCardBack0");
            var themeFrame=UiKit.Template("ui_card_controller");
            if(themeFrame==null||printedFrame.sprite!=themeFrame)
                throw new InvalidOperationException("First menu image has a stale card-frame sprite for "+releaseTheme);
            ReleaseButton(app,"NewRun");
            yield return CaptureRelease(app,"menu");
            var menuState=ReleaseSnapshot(app);
            foreach(var page in new[]{("MenuHandbook","handbook","HandbookHands","CloseDialog"),
                                      ("MenuSettings","settings","SettingsTab0","SettingsDone")})
            {
                ClickRelease(app,page.Item1);
                yield return Settle(app);
                yield return CaptureReleaseControl(app,page.Item2,page.Item3);
                ClickRelease(app,page.Item4);
                yield return Settle(app);
                ReleaseButton(app,"NewRun");
                RequireReleaseSnapshot(app,menuState,page.Item2);
            }
            ClickRelease(app,"NewRun");
            yield return Settle(app);
            string set=string.IsNullOrEmpty(trace.steps[0].startingSetId)?GameConfig.StandardSetId:trace.steps[0].startingSetId;
            measured.startingSetId=set;
            measured.setTierBefore=new FormalRecordStore(app.FormalRecordLocation111).HighestDifficultyClearedIn(set);
            if(app.SelectedNewRunSet116!=set){ClickRelease(app,"StartingSet_"+set);yield return Settle(app);}
            ClickRelease(app,"MoreOptions117");yield return Settle(app); // v1.1.7 (N1-C): the seed is behind it
            var seed=ReleaseNode<TMPro.TMP_InputField>(app,"SeedInput");
            seed.Select();
            seed.text=trace.seed.ToString(CultureInfo.InvariantCulture);
            seed.DeactivateInputField();
            // v1.1.5 (UPDATE_PLAN 10): the trace's tier is picked on the dialog like a player would; a locked tier has no
            // button there, so ClickRelease refuses it (the replay tool seeds the isolated record for a higher tier).
            string tier=string.IsNullOrEmpty(trace.steps[0].difficultyId)?"D1":trace.steps[0].difficultyId;
            measured.difficultyId=tier;measured.clearedTierBefore=app.HighestDifficultyCleared115;
            if(app.SelectedNewRunDifficulty115!=tier){ClickRelease(app,"Difficulty_"+tier);yield return Settle(app);}
            string traitId=app.Config.StartingSet(set).traitControllerId??"";
            if(traitId.Length>0)
            {
                measured.newRunTrait=ReleaseNode<TextMeshProUGUI>(app,"StartTrait117").GetParsedText();
                if(!measured.newRunTrait.Contains(app.Config.Controller(traitId).displayName))
                    throw new InvalidOperationException("The new-run dialog does not name the trait of the set: "+measured.newRunTrait);
            }
            yield return CaptureReleaseControl(app,"new-run","StartNew");
            RequireReleaseSnapshot(app,menuState,"new-run before confirmation");
            ClickRelease(app,"StartNew");
            yield return Settle(app);
            if(app.ViewState?.phase!="StagePreview"||app.ViewState.seed!=trace.seed||app.ViewState.difficultyId!=tier||app.ViewState.startingSetId!=set)
                throw new InvalidOperationException("New run does not match the recorded seed, tier, set or opening.");
            VerifyReleaseStep116(app,trace.steps[0],measured,0);
            var start=ReplayState117.Start(app.Config,app.Session.State);
            VerifyStart117(trace,start);
            measured.startDiceKinds=start.startDiceKinds;measured.startTraitId=start.startTraitId;
            measured.startSlots=start.startSlots;measured.startSlotsUsed=start.startSlotsUsed;measured.startCards=start.startCards;
            if(start.startTraitId!=traitId)throw new InvalidOperationException("The run does not hold the trait of its set.");
            yield return CaptureRelease(app,"stage-preview");
            for(int i=1;i<trace.steps.Length;i++)
            {
                var step=trace.steps[i];
                var kind=(CommandKind)Enum.Parse(typeof(CommandKind),step.kind);
                if(kind==CommandKind.NewRun||kind==CommandKind.ApplyDebugScene||kind==CommandKind.DebugEndlessStage)
                    throw new InvalidDataException("Unexpected command in release replay: "+kind);
                // v1.1.5 (independent review round 6, F18): a player cannot go on while a stage receipt or the loot is still
                // revealing (the continue button only comes at its end), so the replay waits for it as well. It sent the last
                // Continue during the final boss receipt, which left that receipt's button on the result page.
                yield return WaitForReveals115(app,"step "+i);
                if(app.LootPage15&&!app.Session.IsLootPending&&
                   !(kind==CommandKind.Buy&&app.ViewState.shop.offers.Any(o=>o.offerId==step.offerId&&o.groupId=="LOOT")))
                {
                    var beforeShop=ReleaseSnapshot(app);
                    ClickRelease(app,"LootEnterShop15");
                    yield return Settle(app);
                    if(app.LootPage15)throw new InvalidOperationException("The resolved reward page did not return to the shop.");
                    RequireReleaseSnapshot(app,beforeShop,"return from loot");
                }
                if(kind==CommandKind.ConfirmLocks)
                {
                    foreach(string id in step.dieIds??Array.Empty<string>())
                        if(!app.Session.TogglePending(id))throw new InvalidOperationException("Could not select die at step "+i);
                    app.Refresh();
                    if(app.Session.PendingIds.Length>0&&seen.Add("play-pending"))
                    {
                        yield return Settle(app);
                        yield return CaptureReleaseControl(app,"play-pending","Confirm");
                        if(!System.Linq.Enumerable.SequenceEqual(app.Session.PendingIds,step.dieIds))
                            throw new InvalidOperationException("Pending dice changed before the recorded ConfirmLocks.");
                    }
                }
                var beforeBuy=kind==CommandKind.Buy||kind==CommandKind.CustomDieUpgrade?app.Session.State:null;
                if(kind==CommandKind.EnterEndless)
                    ClickRelease(app,"EnterEndless116");
                else if(kind==CommandKind.Buy&&!string.IsNullOrEmpty(step.purchase))
                {
                    string buy="Buy_"+step.offerId;
                    if(step.purchase=="diamond-upgrade")
                    {
                        for(int page=0;page<beforeBuy.controllers.Count&&
                            !app.canvas.GetComponentsInChildren<UnityEngine.UI.Button>(false).Any(b=>b.name==buy);page++)
                        {
                            ClickRelease(app,"DiamondNext116");
                            yield return Settle(app);
                        }
                    }
                    ClickRelease(app,buy);
                }
                else
                {
                    var result=app.Send(ReleaseCommand116(step,kind));
                    if(!result.accepted)throw new InvalidOperationException("Rejected "+kind+" at "+i+": "+result.error);
                }
                measured.stepsSent=i;
                if(kind==CommandKind.Submit&&seen.Add("play-scoring"))
                {
                    yield return CaptureReleaseScoring(app,app.Session.State.lastSubmission?.snapshot?.handId,measured.isEditor);
                }
                yield return SettleReleaseStep116(app,i);
                VerifyReleaseStep116(app,step,measured,i);
                var marks=ReplayState117.Marks(app.Config,beforeBuy,ReleaseCommand116(step,kind),app.Session.State);
                VerifyMarks117(trace,step,marks,i);
                foreach(string mark in marks)measured.marks.Add(i.ToString(CultureInfo.InvariantCulture)+":"+mark);
                string phase=app.ViewState.phase;
                if(phase=="HandReady"&&app.ViewState.stage.stageKind=="normal"&&seen.Add("trait-card117"))
                    measured.traitCard=TraitCardShown117(app,traitId);
                if(phase=="Shop"&&app.ViewState.stage.stageKind=="normal"&&!app.LootPage15&&seen.Add("capacity117"))
                {
                    if(TraitCardShown117(app,traitId)!=measured.traitCard)throw new InvalidOperationException("The shop shows another trait than the play page.");
                    measured.shopCapacity=ReleaseNode<TextMeshProUGUI>(app,"ControllerCapacity07").GetParsedText();
                    measured.shopSlotsUsed=ControllerRules.OrdinaryUsed(app.ViewState.controllers,app.Config);measured.shopSlots=app.ViewState.controllerSlots;
                    if(!measured.shopCapacity.Contains(measured.shopSlotsUsed+"/"+measured.shopSlots))
                        throw new InvalidOperationException("The shop counts other card slots than the rules: "+measured.shopCapacity);
                }
                if(seen.Add(phase+"/"+app.ViewState.stage.stageKind))
                    yield return CaptureRelease(app,phase+"-"+app.ViewState.stage.stageKind);
                if((trace.configVersion=="p1.1.4"||trace.configVersion=="p1.1.5"||trace.configVersion=="p1.1.6"||trace.configVersion=="p1.1.7"||trace.configVersion=="p1.2.0")&&phase=="Shop"&&app.ViewState.stage.stageKind=="normal"
                    &&!app.Session.IsLootPending&&seen.Add("study114"))
                {
                    var beforeShop=ReleaseSnapshot(app);
                    foreach(var (button,label,detail) in new[]{("Study","study114","StudyTitle114"),
                                                               ("CustomUpgrade111","custom-upgrade114","CustomTitle114")})
                    {
                        ClickRelease(app,button);
                        yield return Settle(app);
                        ReleaseNode<TextMeshProUGUI>(app,detail);
                        yield return CaptureReleaseControl(app,label,"CloseDialog");
                        ClickRelease(app,"CloseDialog");
                        yield return Settle(app);
                        ReleasePointer(app,button,out _);
                        RequireReleaseSnapshot(app,beforeShop,label);
                    }
                }
                if(phase=="HandReady"&&app.ViewState.stage.stageKind=="normal"&&seen.Add("pause"))
                {
                    var beforePause=ReleaseSnapshot(app);
                    ClickRelease(app,"Pause");
                    yield return Settle(app);
                    yield return CaptureReleaseControl(app,"pause","Resume");
                    ClickRelease(app,"Resume");
                    yield return Settle(app);
                    ReleaseButton(app,"Roll");
                    RequireReleaseSnapshot(app,beforePause,"pause");
                }
                if(kind==CommandKind.ConfirmLocks&&phase=="Selecting"&&app.ViewState.hand.orderedLockedIds.Count>0&&seen.Add("play-locked"))
                    yield return CaptureReleaseControl(app,"play-locked","Submit");
                if(kind==CommandKind.Submit&&phase=="HandReady"&&!seen.Contains("score-details"))
                {
                    var receipt=app.ViewState.lastSubmission;
                    var calculation=ScoreExplanation.Build(receipt.snapshot,receipt.breakdown,app.Config);
                    int factor=Array.FindIndex(calculation.global,s=>s.operation=="×"&&s.operand!="1");
                    if(factor>=0)
                    {
                        seen.Add("score-details");
                        var before=ReleaseSnapshot(app);
                        ClickRelease(app,"PreviousSubmission");
                        yield return Settle(app);
                        var formula=ReleaseNode<TMPro.TextMeshProUGUI>(app,"Formula");
                        var drawer=ReleaseNode<UnityEngine.UI.ScrollRect>(app,"ScoreDrawerTable");
                        ScrollTextIntoReleaseView(drawer,formula);
                        string originalFormula=formula.text;
                        if(!originalFormula.Contains("×")||!originalFormula.Contains("="))
                            throw new InvalidOperationException("The committed score drawer has no multiplier and result formula.");
                        yield return CaptureReleaseControl(app,"score-details","FullScoreDetails",formula,drawer,receipt.snapshot.handId);
                        ClickRelease(app,"FullScoreDetails");
                        yield return Settle(app);
                        if(ReleaseNode<TMPro.TextMeshProUGUI>(app,"Formula").text!=originalFormula)
                            throw new InvalidOperationException("The step reader belongs to a different score formula.");
                        var reader=ReleaseNode<UnityEngine.UI.ScrollRect>(app,"ScoreDetail");
                        var row=ReleaseNode<TMPro.TextMeshProUGUI>(app,"GlobalStep"+factor);
                        ScrollTextIntoReleaseView(reader,row);
                        if(!row.GetParsedText().Contains("×"))throw new InvalidOperationException("Selected score step is missing its multiplier.");
                        yield return CaptureReleaseControl(app,"score-steps","ScoreDrawerBack",row,reader,receipt.snapshot.handId);
                        ClickRelease(app,"ScoreDrawerBack");
                        yield return Settle(app);
                        ReleasePointer(app,"FullScoreDetails",out _);
                        ClickRelease(app,"CloseDialog");
                        yield return Settle(app);
                        ReleasePointer(app,"PreviousSubmission",out _);
                        RequireReleaseSnapshot(app,before,"score-details");
                    }
                }
                if(app.Session.IsLootPending&&seen.Add("loot"))
                {
                    if(!app.LootPage15)throw new InvalidOperationException("Loot is pending without its visible picker.");
                    yield return CaptureRelease(app,"loot");
                }
                if(kind==CommandKind.Buy)
                {
                    string purchase=ReplayState116.Purchase(app.Config,beforeBuy,step.offerId,app.Session.State);
                    if(purchase!=(step.purchase??""))throw new InvalidOperationException("Different purchase outcome at step "+i);
                    if(purchase.Length>0)
                    {
                        measured.milestones.Add(i.ToString(CultureInfo.InvariantCulture)+":"+purchase);
                        if(seen.Add(purchase))yield return CaptureRelease(app,purchase);
                    }
                }
                if(kind==CommandKind.EnterEndless)
                {
                    if(phase!="Shop"||!app.ViewState.endless||!app.LootPage15||!app.Session.IsLootPending)
                        throw new InvalidOperationException("No last-boss shop and pending loot on entering endless.");
                    measured.milestones.Add(i.ToString(CultureInfo.InvariantCulture)+":endless-entry");
                    yield return CaptureRelease(app,"endless-entry");
                }
            }
        }

        /// <summary>v1.1.7: a trace that says how its run started must start the same way here.</summary>
        private static void VerifyStart117(Trace trace,ReplayStart117 start)
        {
            if(trace.startDiceKinds==null||trace.startDiceKinds.Length==0)return; // V26 smoke prefix.
            var recorded=new ReplayStart117{startDiceKinds=trace.startDiceKinds,startTraitId=trace.startTraitId,startSlots=trace.startSlots,
                startSlotsUsed=trace.startSlotsUsed,startCards=trace.startCards};
            if(!recorded.Same(start))throw new InvalidDataException("The run starts differently. Expected "+recorded+", got "+start+".");
        }

        private static void VerifyMarks117(Trace trace,Step step,string[] marks,int index)
        {
            if(trace.startDiceKinds==null||trace.startDiceKinds.Length==0)return;
            if(!marks.SequenceEqual(step.marks??Array.Empty<string>()))
                throw new InvalidDataException($"Eight-sided dice at step {index} {step.kind}: expected [{string.Join(",",step.marks??Array.Empty<string>())}], got [{string.Join(",",marks)}].");
        }

        /// <summary>v1.1.7: the name on the trait card of the page, which is there exactly when the set has a trait.</summary>
        private static string TraitCardShown117(GameApp app,string traitId)
        {
            var cards=app.canvas.GetComponentsInChildren<UnityEngine.UI.Button>(false).Where(b=>b.name==GameApp.TraitCardName117).ToArray();
            if(cards.Length!=(traitId.Length>0?1:0))throw new InvalidOperationException("Trait cards on the page: "+cards.Length+", set trait '"+traitId+"'.");
            if(cards.Length==0)return "";
            string name=cards[0].GetComponentsInChildren<TextMeshProUGUI>(false).Single(t=>t.name=="Name").GetParsedText();
            if(name.Replace("\n","")!=app.Config.Controller(traitId).displayName)throw new InvalidOperationException("The trait card reads "+name+".");
            return name.Replace("\n","");
        }

        private static SessionCommand ReleaseCommand116(Step step,CommandKind kind)
        {
            return new SessionCommand
            {
                kind=kind,seed=step.seed,risk=step.risk,offerId=step.offerId,
                difficultyId=step.difficultyId,startingSetId=step.startingSetId,
                itemInstanceId=step.itemInstanceId,targetDieId=step.targetDieId,targetFaceId=step.targetFaceId,
                handId=step.handId,dieIds=step.dieIds??Array.Empty<string>(),targetPips=step.targetPips??Array.Empty<int>(),
                controllerIds=step.controllerIds??Array.Empty<string>(),
                upgradeId=step.upgradeId,targetFaceIds=step.targetFaceIds??Array.Empty<string>()
            };
        }

        private static void VerifyReleaseStep116(GameApp app,Step step,ReleaseReplayReport measured,int index)
        {
            if(measured.isEditor&&string.IsNullOrEmpty(step.stateHash))return; // V26 historical nine-command UI smoke.
            string actual=ReplayState116.Hash(app.Session);
            if(app.Session.ActionSequence!=index+1||app.ViewState.actionSequence!=index+1||app.Session.HasPendingSave||
               step.phase!=app.ViewState.phase||step.stage!=app.ViewState.stage.stageIndex+1||actual!=step.stateHash)
                throw new InvalidDataException($"W9 step {index} {step.kind} differs. Expected {step.phase}/{step.stage} {step.stateHash}, got {app.ViewState.phase}/{app.ViewState.stage.stageIndex+1} {actual}.");
            measured.stateHashes.Add(actual);
        }

        // For repeated commands wait for actual motion and a rendered frame rather than a fixed delay.
        // Retain the full entrance delay before the first capture of each page and before UI-only visits.
        private IEnumerator SettleReleaseStep116(GameApp app,int index)
        {
            double deadline=Time.realtimeSinceStartupAsDouble+30;
            yield return null;
            var entrance=app.canvas.GetComponentInChildren<Art07ShopEntrance>(false);
            bool Active()=>app.IsBusy||app.table.IsRolling||app.PresentationPlaying07||app.LockVisualPlaying07||
                app.TransactionVisualPlaying07||app.BossEntryPlaying15||app.StageCardExitPlaying07||
                app.SettlementRevealPlaying07||app.LootRevealPlaying15||GameApp.PagePointerGuard15||
                (entrance!=null&&entrance.isActiveAndEnabled&&entrance.IsPlaying);
            while(Active()&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(Active())throw new TimeoutException("Presentation still busy at step "+index);
            if(!seen.Contains(app.ViewState.phase+"/"+app.ViewState.stage.stageKind))yield return Settle(app);
            yield return new WaitForEndOfFrame();
            yield return null;
        }

#if UNITY_EDITOR
        // Run the exact trace decoder, command builder and hash normalizer in EditMode before building.
        // This checks the Unity/Core boundary only. It cannot replace the packaged UI replay.
        // v1.1.7: it was VerifyCoreTrace116; it reads the traces of the running configuration and checks their start and marks too.
        public static int VerifyCoreTrace117(GameConfig cfg,string json,string endpoint,int stage)
        {
            var trace=JsonUtility.FromJson<Trace>(json);
            var session=new GameSession(cfg,new MemorySaveStore());
            if(trace.configVersion!=cfg.configVersion||trace.terminalPhase!=endpoint)
                throw new InvalidDataException("Trace version or endpoint differs.");
            if(trace.startDiceKinds==null||trace.startDiceKinds.Length==0)throw new InvalidDataException("The trace does not say how its run started.");
            for(int i=0;i<trace.steps.Length;i++)
            {
                var step=trace.steps[i];
                var kind=(CommandKind)Enum.Parse(typeof(CommandKind),step.kind);
                var command=ReleaseCommand116(step,kind);
                command.expectedActionSequence=i;
                command.commandId=Guid.NewGuid().ToString("N");
                if(kind==CommandKind.ConfirmLocks)
                    foreach(var id in command.dieIds)
                        if(!session.TogglePending(id))throw new InvalidDataException("Illegal pending die at step "+i);
                var before=kind==CommandKind.Buy||kind==CommandKind.CustomDieUpgrade?session.State:null;
                var result=session.Execute(command);
                if(!result.accepted||result.noChange||result.duplicate||result.pendingSave)
                    throw new InvalidDataException($"Rejected {i} {kind}: {result.error}");
                var after=session.State;
                string hash=ReplayState116.Hash(session);
                if(after.phase!=step.phase||after.stage.stageIndex+1!=step.stage||hash!=step.stateHash)
                    throw new InvalidDataException($"W9 step {i} {kind} differs: expected {step.phase}/{step.stage} {step.stateHash}, got {after.phase}/{after.stage.stageIndex+1} {hash}.");
                if(kind==CommandKind.Buy&&ReplayState116.Purchase(cfg,before,command.offerId,after)!=(step.purchase??""))
                    throw new InvalidDataException("Purchase differs at step "+i);
                if(i==0)VerifyStart117(trace,ReplayState117.Start(cfg,after));
                else VerifyMarks117(trace,step,ReplayState117.Marks(cfg,before,command,after),i);
            }
            if(session.State.phase!=endpoint||session.State.stage.stageIndex+1!=stage)
                throw new InvalidDataException("Wrong terminal checkpoint.");
            return checked((int)session.ActionSequence);
        }

        // The PlayMode test creates an inactive component so MonoBehaviour.Start cannot launch
        // a tour or quit Unity. It invokes the very same renderer, pointers, command loop and exporter.
        public IEnumerator CaptureReleaseNavigationSmoke(GameApp app,string traceJson,string dest)
        {
            if(!Application.isEditor||gameObject.activeInHierarchy||app.Session.State!=null)
                throw new InvalidOperationException("Editor smoke requires an inactive driver and an isolated empty menu.");
            var trace=JsonUtility.FromJson<Trace>(traceJson);
            if(trace?.steps==null||trace.steps.Length<2||trace.steps[0].kind!="NewRun"||
                trace.steps[0].seed!=trace.seed||trace.configVersion!=app.Config.configVersion)
                throw new InvalidDataException("Invalid editor smoke prefix.");
            directory=dest;
            Directory.CreateDirectory(directory);
            releaseTheme=GameTheme.DefaultId;
            var measured=new ReleaseReplayReport{schema="v11-editor-navigation-smoke-1",isEditor=true,
                platform=Application.platform.ToString(),unityVersion=Application.unityVersion,
                images=report.images,textFrames=releaseTextFrames};
            try
            {
                yield return RunReleaseNavigation(app,trace,measured);
                if(!seen.Contains("score-details"))throw new InvalidOperationException("Smoke did not reach a real score multiplier.");
                measured.status="editor-smoke-completed";
            }
            finally { File.WriteAllText(Path.Combine(directory,"smoke.json"),JsonUtility.ToJson(measured,true)); }
        }
#endif

        private static void ScrollTextIntoReleaseView(UnityEngine.UI.ScrollRect scroll,TMPro.TextMeshProUGUI text)
        {
            if(!text.transform.IsChildOf(scroll.content))throw new InvalidOperationException("Score text is outside its own reader.");
            Canvas.ForceUpdateCanvases();
            var viewport=scroll.viewport;
            float travel=Mathf.Max(0,scroll.content.rect.height-viewport.rect.height);
            if(travel>0)
            {
                var center=viewport.InverseTransformPoint(text.transform.TransformPoint(text.rectTransform.rect.center));
                scroll.StopMovement();
                scroll.verticalNormalizedPosition=Mathf.Clamp01(scroll.verticalNormalizedPosition+(center.y-viewport.rect.center.y)/travel);
                Canvas.ForceUpdateCanvases();
            }
            RequireScoreTextInViewport(scroll,text);
        }

        private static void RequireScoreTextInViewport(UnityEngine.UI.ScrollRect scroll,TextMeshProUGUI text)
        {
            if(scroll==null||!text.transform.IsChildOf(scroll.content)||text.canvasRenderer.cull)
                throw new InvalidOperationException("Score focus is not visible in its reader.");
            var viewport=scroll.viewport;
            text.ForceMeshUpdate();
            int ink=0;
            for(int i=0;i<text.textInfo.characterCount;i++)
            {
                var glyph=text.textInfo.characterInfo[i];
                if(!glyph.isVisible)continue;
                ink++;
                foreach(var vertex in new[]{glyph.bottomLeft,glyph.topLeft,glyph.topRight,glyph.bottomRight})
                {
                    Vector2 pt=viewport.InverseTransformPoint(text.transform.TransformPoint(vertex));
                    if(!viewport.rect.Contains(pt))throw new InvalidOperationException("Clipped score glyph: "+text.name);
                }
            }
            if(ink==0||text.isTextTruncated||text.color.a*text.canvasRenderer.GetInheritedAlpha()<=0)
                throw new InvalidOperationException("The committed score text is not fully painted: "+text.name);
        }

        // UI-only visits must preserve the actual command sequence, state and serialized save.
        private static (long sequence,string state,byte[] save) ReleaseSnapshot(GameApp app)
        {
            var state=app.Session?.State;
            string file=app.SaveLocation;
            return (app.Session?.ActionSequence??0,state==null?"":JsonUtility.ToJson(state),
                !string.IsNullOrEmpty(file)&&File.Exists(file)?File.ReadAllBytes(file):null);
        }

        private static void RequireReleaseSnapshot(GameApp app,(long sequence,string state,byte[] save) before,string label)
        {
            var after=ReleaseSnapshot(app);
            bool sameBytes=before.save==null?after.save==null:
                after.save!=null&&System.Linq.Enumerable.SequenceEqual(before.save,after.save);
            if(before.sequence!=after.sequence||before.state!=after.state||!sameBytes)
                throw new InvalidOperationException("UI navigation changed the command sequence, run or save: "+label);
        }

        private static T ReleaseNode<T>(GameApp app,string name) where T:Component
        {
            T found=null;
            foreach(var candidate in app.canvas.GetComponentsInChildren<T>(false))
                if(candidate.name==name&&candidate.gameObject.activeInHierarchy)
                {
                    if(found!=null)throw new InvalidOperationException("Ambiguous live release control: "+name);
                    found=candidate;
                }
            return found!=null?found:throw new InvalidOperationException("Missing live release control: "+name);
        }

        private static UnityEngine.UI.Button ReleaseButton(GameApp app,string name)
        {
            var b=ReleaseNode<UnityEngine.UI.Button>(app,name);
            if(!b.isActiveAndEnabled||!b.IsInteractable())throw new InvalidOperationException("Disabled release control: "+name);
            return b;
        }

        private static UnityEngine.EventSystems.PointerEventData ReleasePointer(GameApp app,string name,out UnityEngine.UI.Button button)
        {
            if(!TryReleasePointer(app,name,out button,out var pointer,out string hit))
                throw new InvalidOperationException("Release control is not the foreground pointer target: "+hit);
            return pointer;
        }

        private static bool TryReleasePointer(GameApp app,string name,out UnityEngine.UI.Button button,
            out UnityEngine.EventSystems.PointerEventData pointer,out string hit)
        {
            Canvas.ForceUpdateCanvases();
            button=ReleaseButton(app,name);
            var rect=(RectTransform)button.transform;
            var events=UnityEngine.EventSystems.EventSystem.current;
            if(events==null)throw new InvalidOperationException("No player EventSystem: "+name);
            pointer=new UnityEngine.EventSystems.PointerEventData(events)
            {position=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center))};
            var hits=new List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(pointer,hits);
            string PathOf(Transform node)
            {
                var parts=new Stack<string>();
                for(;node!=null;node=node.parent)parts.Push(node.name);
                return string.Join("/",parts);
            }
            var graphic=button.GetComponent<UnityEngine.UI.Graphic>();
            string graphicState=graphic==null?"none":$"depth={graphic.depth}, culled={graphic.canvasRenderer.cull}, raycast={graphic.raycastTarget}";
            hit=$"frame={Time.frameCount} window={Screen.width}x{Screen.height} center={pointer.position:F1} target={PathOf(rect)} "
                +$"rootGraphic({graphicState}) "
                +"hits(front first)="+string.Join(" | ",hits.ConvertAll(h=>PathOf(h.gameObject.transform)));
            if(hits.Count==0)hit+="<none>";
            return hits.Count>0&&hits[0].gameObject.GetComponentInParent<UnityEngine.UI.Button>()==button;
        }

        private IEnumerator CaptureReleaseScoring(GameApp app,string handId,bool exerciseSkip)
        {
            bool Live()=>!string.IsNullOrEmpty(handId)&&app.PresentationPlaying07&&app.HasCommittedPresentationDetails07(handId);
            if(!Live())throw new InvalidOperationException("Submit did not start its committed scoring receipt: "+handId);
            var readings=new List<string>();
            string readingsPath=Path.Combine(directory,"play-scoring-pointer.txt");
            TryReleasePointer(app,"Skip",out _,out _,out string initial);
            readings.Add("submit "+handId+" "+initial);
            // Probe the actual composited frames. Only a live, foreground centre hit may enter the replay.
            double end=Time.realtimeSinceStartupAsDouble+Math.Max(3,2+app.PresentationDurationMilliseconds07/1000.0);
            Texture2D firstBlocked=null;
            try
            {
                while(Live()&&Time.realtimeSinceStartupAsDouble<end)
                {
                    yield return new WaitForEndOfFrame();
                    if(!Live())break;
                    bool reachable=TryReleasePointer(app,"Skip",out _,out _,out string hit);
                    readings.Add(app.CurrentPresentationPhase07+" "+hit);
                    if(!reachable)
                    {
                        if(firstBlocked==null)firstBlocked=ScreenCapture.CaptureScreenshotAsTexture();
                        continue;
                    }
                    if(app.ThemeId11!=releaseTheme)throw new InvalidOperationException("Theme changed during play-scoring.");
                    CaptureRenderedFrame("play-scoring",image=>RecordReleaseText(app.canvas,image));
                    if(exerciseSkip)
                    {
                        var before=ReleaseSnapshot(app);
                        ClickRelease(app,"Skip");
                        if(app.PresentationPlaying07)throw new InvalidOperationException("Foreground Skip did not finish live receipt "+handId);
                        RequireReleaseSnapshot(app,before,"skip "+handId);
                        readings.Add("foreground click finished "+handId+" at unchanged sequence "+before.sequence);
                    }
                    yield break;
                }
                throw new InvalidOperationException("Skip never reached the foreground during "+handId+": "+readings[readings.Count-1]);
            }
            finally
            {
                File.WriteAllLines(readingsPath,readings);
                if(firstBlocked!=null)
                {
                    try{File.WriteAllBytes(Path.Combine(directory,"diagnostic-blocked-skip.png"),firstBlocked.EncodeToPNG());}
                    finally{Destroy(firstBlocked);}
                }
            }
        }

        private static void ClickRelease(GameApp app,string name)
        {
            var pointer=ReleasePointer(app,name,out var button);
            button.OnPointerDown(pointer);button.OnPointerUp(pointer);button.OnPointerClick(pointer);
        }

        private IEnumerator CaptureReleaseControl(GameApp app,string label,string marker,TextMeshProUGUI focus=null,
            UnityEngine.UI.ScrollRect scroll=null,string handId=null)
        {
            ReleasePointer(app,marker,out _);
            yield return CaptureRelease(app,label,focus,scroll,handId);
            ReleasePointer(app,marker,out _);
        }

        private IEnumerator CaptureRelease(GameApp app,string label,TextMeshProUGUI focus=null,
            UnityEngine.UI.ScrollRect scroll=null,string handId=null)
        {
            if(app.ThemeId11!=releaseTheme)throw new InvalidOperationException("Theme changed before "+label);
            // These page-specific entrances keep animating after the scoring session is idle.
            var result=app.ViewState?.phase=="RunWon"||app.ViewState?.phase=="RunFailed"||app.ViewState?.phase==GameSession.EndlessEndedPhase
                ?app.canvas.GetComponentInChildren<Art07ScreenReveal>(false):null;
            bool Revealing()=>app.SettlementRevealPlaying07||app.LootRevealPlaying15||(result!=null&&result.IsPlaying);
            double deadline=Time.realtimeSinceStartupAsDouble+10;
            while(Revealing()&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(Revealing())throw new TimeoutException("Page reveal did not settle before "+label);
            yield return Capture(label,image=>
            {
                if(focus!=null&&(string.IsNullOrEmpty(handId)||app.ViewState?.lastSubmission?.snapshot?.handId!=handId))
                    throw new InvalidOperationException("Score focus is not linked to the current frozen receipt.");
                RecordReleaseText(app.canvas,image,focus,scroll,handId);
            });
            if(app.ThemeId11!=releaseTheme)throw new InvalidOperationException("Theme changed during "+label);
        }

        /// <summary>v1.1.5 (review round 6, F18): waits, as a player must, until no stage receipt or loot reveal is playing.</summary>
        private static IEnumerator WaitForReveals115(GameApp app,string at)
        {
            bool Revealing()=>app.SettlementRevealPlaying07||app.LootRevealPlaying15;
            double deadline=Time.realtimeSinceStartupAsDouble+10;
            while(Revealing()&&Time.realtimeSinceStartupAsDouble<deadline)yield return null;
            if(Revealing())throw new TimeoutException("A page reveal did not finish before "+at);
        }
    }
}

namespace DiceCraft
{
    public sealed partial class GameApp
    {
        // The tour has its own GameApp and saves. Keep ephemeral selection and elapsed time
        // out of the user's preferences, including on a failed command or abrupt process exit.
        private bool releaseReplay116;
        // Use the ordinary scoring timeline in this opt-in Windows verification process,
        // including when the user's saved preference is Instant. Do not write preferences.
        internal void UseNormalReleaseCaptureSpeed11()
        {
            releaseReplay116=true;
            instant07=false;
            fast=false;
            reduced=false;
            ApplyArtPreferences07();
            table.ReducedMotion=false;
        }
    }
}
