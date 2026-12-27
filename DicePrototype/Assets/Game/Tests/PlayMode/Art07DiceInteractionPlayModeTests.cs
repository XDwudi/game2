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
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private void DiceInteractionTick07(float seconds)=>typeof(GameApp).GetMethod("TickDiceInteraction07",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(app,new object[]{seconds});
        private void DiceInteractionField07(string name,object value)=>typeof(GameApp).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app,value);
        private Vector3 DiceInteractionPosition07(string id)=>app.table.GetFaceOrientation(id).parent.parent.position;
        private void DiceInteractionInvariant07(string state,byte[] bytes)
        {Assert.That(StateJson(),Is.EqualTo(state));CollectionAssert.AreEqual(bytes,File.ReadAllBytes(app.SaveLocation));}

        private static void DiceInteractionColor07(Color actual,Color expected,string context)
        {
            string precise=$"{context}: actual({actual.r:R},{actual.g:R},{actual.b:R},{actual.a:R}) expected({expected.r:R},{expected.g:R},{expected.b:R},{expected.a:R})";
            Debug.Log(precise);
            // MPB's native color conversion can round one float ULP. This is < 1/3900 of an 8-bit channel.
            for(int channel=0;channel<4;channel++)Assert.That(actual[channel],Is.EqualTo(expected[channel]).Within(.000001f),precise+" channel "+channel);
        }
        private void DiceInteractionBothClocks07(float seconds)
        {app.table.TickLayoutTransitions07(seconds);DiceInteractionTick07(seconds);}
        // V1.1.8 (B1): the clock of the dice between the pool and the tray, driven by hand like the other two.
        private void DiceFlightTick118(float seconds)=>typeof(GameApp).GetMethod("TickFlights118",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(app,new object[]{seconds});
        private Vector2 DiceFlightPoint118(DiceTable at,string id)
        {
            Vector2 view=at.viewCamera.WorldToViewportPoint(at.GetFaceOrientation(id).parent.parent.position);
            return Vector2.Scale(view,new Vector2(Screen.width,Screen.height));
        }

        [UnityTest] public IEnumerator PLAY_ART07_DICEINTERACT_HoverAnd120Up80DownUseActualContourAndSixPixelLift()
        {
            foreach(int font in new[]{100})
            {
                yield return DiceLabelBegin07(font);DiceLabelApply07(10,true);yield return new WaitForSecondsRealtime(.25f);
                app.enabled=false;app.table.enabled=false;
                try
                {
                    string id=app.Session.State.dice[0].dieId,state=StateJson();byte[] bytes=File.ReadAllBytes(app.SaveLocation);
                    var pointer=FindActive<DiePointer>("Die_"+id);var data=new PointerEventData(EventSystem.current);
                    var contour=app.table.GetFaceOrientation(id).Find("InkContour").GetComponent<MeshRenderer>();var props=new MaterialPropertyBlock();
                    ExecuteEvents.Execute(pointer.gameObject,data,ExecuteEvents.pointerEnterHandler);contour.GetPropertyBlock(props);
                    DiceInteractionColor07(props.GetColor("_BaseColor"),UiKit.Paper,"hover font"+font);
                    yield return CaptureEdge07("dice-interact-hover-font"+font);
                    ExecuteEvents.Execute(pointer.gameObject,data,ExecuteEvents.pointerExitHandler);contour.GetPropertyBlock(props);DiceInteractionColor07(props.GetColor("_BaseColor"),UiKit.Ink,"exit font"+font);
                    // V1.1.8 (A2, B1): a click no longer lifts the die by six units where it lies; it carries the die to its place in the
                    // tray in 0.20 s, over an arc of 46 units, and it settles there in 0.12 s. A second click brings it back the same
                    // way. The intent stays: the movement is of the real die, with fixed times, and ends exactly where it began.
                    Vector3 before=DiceInteractionPosition07(id);Vector2 from=DiceFlightPoint118(app.table,id);var aloft=app.ScreenDiceLayer114.Dice;
                    void Flight(Vector2 start,string way)
                    {
                        Assert.That(app.DiceFlying118,Is.True,way);Assert.That(app.table.GetFaceOrientation(id).gameObject.activeInHierarchy,Is.False,way+": one die is drawn, not two");
                        DiceFlightTick118(.10f);Assert.That(app.DiceFlying118,Is.True,way);
                        Vector2 end=DiceFlightPoint118(app.table,id),middle=DiceFlightPoint118(aloft,id),expected=(start+end)*.5f+new Vector2(0,46*app.canvas.scaleFactor);
                        Assert.That(Vector2.Distance(start,end),Is.GreaterThan(120*app.canvas.scaleFactor),way+": from the pool to the tray");
                        Assert.That(Vector2.Distance(middle,expected),Is.LessThan(3*app.canvas.scaleFactor),way+": half way, over the arc: "+middle+" vs "+expected);
                    }
                    void Landing(string way)
                    {
                        DiceFlightTick118(.1001f);Assert.That(app.DiceFlying118,Is.False,way);Assert.That(app.table.GetFaceOrientation(id).gameObject.activeInHierarchy,Is.True,way);
                        Assert.That(app.table.LayoutDurationFor07(id),Is.EqualTo(.12f),way);Assert.That(app.table.LayoutPlayingFor07(id),Is.True,way);
                        app.table.TickLayoutTransitions07(.1201f);Assert.That(app.table.LayoutPlayingFor07(id),Is.False,way);
                    }
                    ClickDie(id);CollectionAssert.AreEqual(new[]{id},app.Session.PendingIds);Flight(from,"to the tray");
                    yield return CaptureEdge07("dice-interact-flight100-font"+font);
                    Landing("to the tray");Rect place=V06ScreenRect(FindActive<RectTransform>("Slot0"));
                    foreach(var part in app.table.GetFaceOrientation(id).GetComponentsInChildren<Renderer>(false).Where(r=>r.enabled).Select(DiceLabelRendererRect07))
                        Assert.That(part.xMin>=place.xMin-.5f&&part.xMax<=place.xMax+.5f&&part.yMin>=place.yMin-.5f&&part.yMax<=place.yMax+.5f,Is.True,"The die stands inside its place of the tray: "+part+" in "+place);
                    yield return CaptureEdge07("dice-interact-seated-font"+font);
                    Vector2 seated=DiceFlightPoint118(app.table,id);ClickDie(id);Assert.That(app.Session.PendingIds,Is.Empty);Flight(seated,"back to the pool");Landing("back to the pool");
                    Assert.That(Vector3.Distance(DiceInteractionPosition07(id),before),Is.LessThan(.00001f));
                    DiceInteractionInvariant07(state,bytes);
                }
                finally{app.enabled=true;app.table.enabled=true;}
            }
        }

        private void DiceInteractionC53Scene07()
        {
            var current=app.Session.State;var scene=Art07Fixtures.Create(app.Config,Art07FixtureKind.SharedHalf,current.nextItemSerial,current.nextDieSerial);
            scene.sourceRunId=current.sourceRunId;scene.orderedLockedIds.Clear();foreach(var d in scene.currentResults)d.isLocked=false;
            scene.currentResults[0].currentPip=3;scene.currentResults[0].remoteOverride=true;scene.currentResults[0].currentColor="blue";scene.redWave=true;scene.randomOverrides.Clear();
            var result=app.Send(new SessionCommand{kind=CommandKind.ApplyDebugScene,debugScene=scene});Assert.That(result.accepted,Is.True,result.error);
            if(HasActive("RunDebugScene"))Click("RunDebugScene");if(HasActive("CloseDialog"))Click("CloseDialog");
        }
        [UnityTest] public IEnumerator PLAY_ART07_DICEINTERACT_LockCommitsOnceThen25msStagger180msAndOnlyThenRevealsFrozenPreview()
        {
            yield return DiceLabelBegin07(100);DiceInteractionC53Scene07();yield return new WaitForSecondsRealtime(.25f);
            string[] ids=app.Session.State.dice.Select(d=>d.dieId).ToArray();ClickDie(ids[0]);Click("Confirm");app.SkipVisual();yield return null;
            app.enabled=false;app.table.enabled=false;
            try
            {
                string[] ordered={ids[3],ids[1],ids[2]};foreach(string id in ordered)ClickDie(id);DiceFlightTick118(.2001f);app.table.TickLayoutTransitions07(.1201f);
                // V1.1.8 (A5): what is selected counts in the score at once, so the score before the lock is the one with these dice.
                string oldScore=FindActive<TextMeshProUGUI>("FinalScore").text;
                string oldSnapshot=JsonUtility.ToJson(app.Session.PreviewSelectionSnapshot());
                // V1.1.8 (B2): the dice stand in their places already; locking lifts each in turn and sets it down where it was.
                var positions=ordered.Select(DiceInteractionPosition07).ToArray();var before=app.Session.State;
                Click("Confirm");var after=app.Session.State;
                Assert.That(after.actionSequence,Is.EqualTo(before.actionSequence+1));Assert.That(after.processedReceipts.Count,Is.EqualTo(before.processedReceipts.Count+1));
                CollectionAssert.AreEqual(new[]{ids[0]}.Concat(ordered),after.hand.orderedLockedIds);
                Assert.That(app.Session.PendingIds,Is.Empty);Assert.That(app.LockVisualPlaying07,Is.True);Assert.That(app.IsBusy,Is.True);
                Assert.That(app.LockVisualDuration07,Is.EqualTo(.23f).Within(.000001f));
                string committed=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
                Assert.That(File.ReadAllText(app.SaveLocation),Does.Contain(ordered[0]),"Commit is already on disk before the first movement frame.");
                var frozen=typeof(GameApp).GetMethod("DisplayScoreSnapshot07",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(app,null);
                Assert.That(JsonUtility.ToJson(frozen),Is.EqualTo(oldSnapshot),"Freeze actual current/color/permanent snapshot, not recomputed physical faces.");
                Assert.That(FindActive<TextMeshProUGUI>("FinalScore").text,Is.EqualTo(oldScore));
                // §10 keeps all three controls on the table. Real pointer clicks must be inert during the lock.
                CollectionAssert.AreEquivalent(new[]{"Confirm","Submit","Roll"},W11ShownActions("Confirm","Submit","Roll","Clear"));
                foreach(string action in new[]{"Confirm","Submit","Roll"})
                {
                    Assert.That(Button(action).IsInteractable(),Is.False,action);
                    Art071PointerClick(action);
                }
                DiceInteractionInvariant07(committed,disk);
                var duplicateAction=app.Send(new SessionCommand{kind=CommandKind.Submit});Assert.That(duplicateAction.accepted,Is.False);
                DiceInteractionBothClocks07(.01f);Assert.That(Vector3.Distance(DiceInteractionPosition07(ordered[0]),positions[0]),Is.GreaterThan(0));
                Assert.That(DiceInteractionPosition07(ordered[1]),Is.EqualTo(positions[1]));Assert.That(DiceInteractionPosition07(ordered[2]),Is.EqualTo(positions[2]));
                yield return CaptureEdge07("dice-interact-lock010-first-only");
                AssertPoolMotionLabels07();
                DiceInteractionBothClocks07(.02f);Assert.That(Vector3.Distance(DiceInteractionPosition07(ordered[1]),positions[1]),Is.GreaterThan(0));Assert.That(DiceInteractionPosition07(ordered[2]),Is.EqualTo(positions[2]));
                float paused=app.LockVisualElapsed07;Click("Pause");DiceInteractionTick07(.3f);Assert.That(app.LockVisualElapsed07,Is.EqualTo(paused));Click("CloseDialog");
                app.Refresh();Assert.That(app.LockVisualElapsed07,Is.EqualTo(paused));Assert.That(FindActive<TextMeshProUGUI>("FinalScore").text,Is.EqualTo(oldScore));
                DiceInteractionBothClocks07(.15f);Assert.That(app.table.LockProgress07(ordered[0]),Is.EqualTo(1));Assert.That(app.table.LockProgress07(ordered[2]),Is.LessThan(1));
                DiceInteractionBothClocks07(.049f);Assert.That(app.LockVisualPlaying07,Is.True);Assert.That(FindActive<TextMeshProUGUI>("FinalScore").text,Is.EqualTo(oldScore));
                yield return CaptureEdge07("dice-interact-lock229-last-not-finished");
                AssertPoolMotionLabels07();
                DiceInteractionBothClocks07(.0011f);Assert.That(app.IsBusy,Is.False);Assert.That(app.LockVisualPlaying07,Is.False);
                Assert.That(app.table.IsTransitioning,Is.False,"At 230ms all actual locked and unlocked pool geometry must be final.");
                // V1.1.8 (A5): locking changes no number: the player saw this score when the dice were selected.
                Assert.That(FindActive<TextMeshProUGUI>("FinalScore").text,Is.EqualTo(oldScore));
                Assert.That(JsonUtility.ToJson(app.Session.PreviewSnapshot()),Is.EqualTo(oldSnapshot),"What is locked now is what was selected.");
                Assert.That(app.Session.PreviewScoreRange().isRandom,Is.True,"C53 must remain an unrevealed range during a lock action.");
                DiceInteractionInvariant07(committed,disk);yield return CaptureEdge07("dice-interact-lock230-preview-updated");AssertPoolMotionLabels07();
            }
            finally{if(app.IsBusy)app.SkipVisual();app.enabled=true;app.table.enabled=true;}
        }

        private void AssertPoolMotionLabels07()
        {
            // V1.1 (W11, B4): a pool die's marks are shape badges at its corner, not a text label under it. While the locked
            // dice fly and the pool re-flows the badges are not drawn (their final places would hang over a sliding
            // neighbour); once the dice settle every badge is back and clear of every other die and of its own die's body.
            var state=app.Session.State;
            var pool=state.dice.Where(d=>!state.hand.orderedLockedIds.Contains(d.dieId)).Select(d=>d.dieId).ToArray();
            if(app.LockVisualPlaying07)
            {
                foreach(string id in pool)Assert.That(W11Badges(id),Is.Empty,"Moving pool die "+id+" must not leave a mark over the sliding row.");
                return;
            }
            foreach(string id in pool)
            {
                CollectionAssert.AreEqual(W11ExpectedBadges(id),W11Badges(id).Select(b=>b.GetComponent<Play11Badge>().Kind).ToArray(),"Settled pool die "+id+" shows its marks again.");
                W11AssertBadgesClear(id,"settled pool");
            }
        }

        [UnityTest] public IEnumerator PLAY_ART07_DICEINTERACT_FirstRollDotsNeverLoopAndFastReducedSkipFocusDoNotCommitAgain()
        {
            yield return DiceLabelBegin07(100);DiceLabelApply07(10,false);yield return new WaitForSecondsRealtime(.25f);
            app.enabled=false;
            try
            {
                // V1.1 (W11, PLAY_LAYOUT 2): the first throw reads "掷骰" (V1.1.8 D1: its key is the small letter in the corner); the real remaining count is the resources panel's
                // "还能掷" value beside the tray. Both keep every glyph.
                var ready=Button("Roll").transform.Find("Label").GetComponent<TextMeshProUGUI>();
                Assert.That(ready.text,Is.EqualTo("掷骰"));
                var budget=FindActive<TextMeshProUGUI>("RollBudgetValue");Assert.That(budget.text,Is.EqualTo(app.Session.State.hand.rollsRemaining.ToString()));
                foreach(var label in new[]{ready,budget})
                {
                    label.ForceMeshUpdate();
                    foreach(var glyph in label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c=>!char.IsWhiteSpace(c.character)))
                        Assert.That(glyph.isVisible,Is.True,"Ready roll label and the remaining count must retain every glyph.");
                }
                yield return CaptureEdge07("dice-interact-ready-real-roll-budget");
                Click("Roll");Assert.That(app.IsBusy,Is.True);var dots=FindActive<Art07RollButtonDots>("Roll");Assert.That(dots.IsShowing,Is.True);Assert.That(dots.VisibleStep,Is.Zero);
                string state=StateJson();byte[] bytes=File.ReadAllBytes(app.SaveLocation);
                DiceInteractionTick07(.091f);Assert.That(dots.VisibleStep,Is.EqualTo(3));yield return CaptureEdge07("dice-interact-roll-dots091");
                DiceInteractionTick07(.1f);Assert.That(dots.IsShowing,Is.False);DiceInteractionTick07(.2f);Assert.That(dots.IsShowing,Is.False,"Finite feedback cannot wrap or restart during the remaining roll.");
                app.Refresh();Assert.That(FindActive<Art07RollButtonDots>("Roll").IsShowing,Is.False);app.SkipVisual();DiceInteractionInvariant07(state,bytes);
            }
            finally{if(app.IsBusy)app.SkipVisual();app.enabled=true;}
            foreach(string mode in new[]{"fast","reduced","instant","skip","focus"})
            {
                DiceInteractionField07("fast",mode=="fast");DiceInteractionField07("reduced",mode=="reduced");DiceInteractionField07("instant07",mode=="instant");UiKit.ReducedMotion=mode=="reduced";
                DiceLabelApply07(10,true);yield return new WaitForSecondsRealtime(.25f);app.enabled=false;app.table.enabled=false;
                try
                {
                    string[] ids=app.Session.State.dice.Take(3).Select(d=>d.dieId).ToArray();foreach(string id in ids)ClickDie(id);app.table.TickLayoutTransitions07(.12f);
                    long sequence=app.Session.ActionSequence;Click("Confirm");Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence+1));
                    string state=StateJson();byte[] bytes=File.ReadAllBytes(app.SaveLocation);
                    if(mode=="reduced"||mode=="instant")Assert.That(app.IsBusy,Is.False,"Reduced/Instant must show final geometry without sliding.");
                    else if(mode=="fast")
                    {
                        Assert.That(app.LockVisualDuration07,Is.EqualTo(.115f).Within(.000001f),"fast lock duration");
                        DiceInteractionBothClocks07(.05f);Assert.That(app.IsBusy,Is.True,"fast lock 50ms");
                        DiceInteractionBothClocks07(.0651f);Assert.That(app.IsBusy,Is.False,"fast lock 115.1ms");
                        foreach(string id in ids){Assert.That(app.table.LockProgress07(id),Is.EqualTo(1),"fast locked die "+id);Assert.That(app.table.LayoutPlayingFor07(id),Is.False,"fast locked geometry "+id);}
                        // Other, unlocked pool dice retain their existing normal 180ms reflow. Drive their real clock too.
                        DiceInteractionBothClocks07(.065f);
                    }
                    else if(mode=="skip"){DiceInteractionBothClocks07(.04f);app.SkipVisual();}
                    else {DiceInteractionBothClocks07(.04f);app.SendMessage("OnApplicationFocus",false,SendMessageOptions.RequireReceiver);}
                    Assert.That(app.LockVisualPlaying07,Is.False,mode+" lock presentation must finish");
                    Assert.That(app.IsBusy,Is.False,mode+" session must become interactive");
                    string moving=string.Join(",",app.Session.State.dice.Where(d=>app.table.LayoutPlayingFor07(d.dieId)).Select(d=>d.dieId+"="+app.table.LayoutElapsedFor07(d.dieId).ToString("R")+"/"+app.table.LayoutDurationFor07(d.dieId).ToString("R")));
                    Debug.Log("DICE_FINAL "+mode+" moving="+moving);
                    Assert.That(app.table.IsTransitioning,Is.False,mode+" all actual geometry must be final; moving="+moving);
                    foreach(string id in ids)Assert.That(app.table.LockProgress07(id),Is.EqualTo(1));
                    DiceInteractionInvariant07(state,bytes);yield return CaptureEdge07("dice-interact-lock-final-"+mode);
                }
                finally{if(app.IsBusy)app.SkipVisual();app.enabled=true;app.table.enabled=true;}
            }
        }
    }
}
