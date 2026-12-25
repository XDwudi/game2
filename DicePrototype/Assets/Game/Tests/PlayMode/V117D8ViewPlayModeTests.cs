using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.7 A2 (docs/specs/v117/briefs/A2_D8_VIEW.md): the eight-sided die on the table. It lands on every face, upright and
    /// flat, with the number the rules gave it; a copy that changes the kind of a die changes the model once; faces are picked
    /// and dice clicked as on a six-sided die; ten of them cost no more to draw. Geometry against the model files is in
    /// V117D8GeometryTests (EditMode); pictures in V117D8PicturesPlayModeTests.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private DieInstance A2Eight(int serial,string id=null)
        {
            var die=DiceFactory.CreateStandard(app.Config,serial);die.faces=DiceFactory.StandardFaces(app.Config.DieKind(GameConfig.EightSidedKindId));
            if(id!=null)die.dieId=id;return die;
        }
        /// <summary>Makes one die of a scene eight-sided; a thrown one lies on the face with this number.</summary>
        private void A2MakeEight(DebugScene scene,int index,int number)
        {
            var die=scene.dice[index];die.faces=DiceFactory.StandardFaces(app.Config.DieKind(GameConfig.EightSidedKindId));
            var result=scene.currentResults?.FirstOrDefault(r=>r.dieId==die.dieId);if(result==null)return;
            var face=die.faces[number-1];result.currentFaceId=face.faceId;result.currentPip=face.permanentPip;result.currentColor=face.baseColor;
        }
        private static void A2FaceUpright(Camera camera,Transform face,float most,string what)
        {
            Vector2 at=camera.WorldToScreenPoint(face.position),top=camera.WorldToScreenPoint(face.position+face.up*.1f),right=camera.WorldToScreenPoint(face.position-face.right*.1f);
            Assert.That(Vector2.Angle(top-at,Vector2.up),Is.LessThan(most),what+": the top of the numeral points up the screen");
            Assert.That(right.x-at.x,Is.GreaterThan(0),what+": its right is on the right");
        }

        /// <summary>A2-2: eight faces, both roll clips, six styles. During the roll no die sinks into the felt; at rest the face
        /// the rules chose is level and up, its numeral is the rolled pip in the rolled colour and stands upright.</summary>
        [UnityTest,Timeout(600000)] public IEnumerator PLAY_V117_A2_2_EveryFaceLandsUprightWithItsNumber()
        {
            StartRun("72005");Click("StartStage");yield return null;
            var table=app.table;var camera=table.viewCamera;string dir=A2Folder("d8");string savedTheme=app.ThemeId11;
            Assert.That(table.ImportedRollClipCount,Is.EqualTo(2));
            bool still=table.ReducedMotion,stillUi=UiKit.ReducedMotion;float lowEight=float.MaxValue,lowSix=float.MaxValue;
            try
            {
                foreach(string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme);yield return Art073Settle(.3f);
                    table.ReducedMotion=UiKit.ReducedMotion=false;
                    for(int clip=0;clip<2;clip++)
                    {
                        table.Hide();var dice=new List<DieInstance>();var hands=new List<DieHandState>();
                        for(int i=0;i<16;i++)
                        {
                            // Odd and even serials take the two clips. The numbers on the faces are not the numbers of the faces.
                            var die=i<8?A2Eight(2*(i+1)+clip,"A2U"+clip+i):DiceFactory.CreateStandard(app.Config,2*(i+1)+clip);if(i>=8)die.dieId="A2U"+clip+i;
                            int n=die.faces.Length;if(i<8)for(int f=0;f<n;f++){die.faces[f].permanentPip=(f*3+i)%8+1;die.faces[f].baseColor=(f+i)%2==0?"red":"blue";}
                            dice.Add(die);hands.Add(A2Hand(die,i%n));table.Display(die,A2Hand(die,(i+3)%n),A2Cell(i),1.1f);
                        }
                        for(int i=0;i<16;i++)table.Display(dice[i],hands[i],A2Cell(i<8?(i+1)%8:8+(i-7)%8),1.1f);
                        table.BeginRoll(.9f);
                        float Gap(int i)
                        {
                            var pose=table.GetFaceOrientation(dice[i].dieId);Vector3 up=Quaternion.Inverse(pose.rotation)*Vector3.up;float size=pose.lossyScale.x;
                            float reach=i<8?DieShape117.OctahedronReach(up):.36f*(Mathf.Abs(up.x)+Mathf.Abs(up.y)+Mathf.Abs(up.z))+.14f;
                            return pose.position.y-size*reach-table.FeltHeight114;
                        }
                        foreach(int ms in new[]{40,80,120,180,240,300,360,420,480,540,600,660,720,780,825})
                        {
                            A2RollAt(ms/1000f);
                            for(int i=0;i<16;i++)if(i<8)lowEight=Mathf.Min(lowEight,Gap(i));else lowSix=Mathf.Min(lowSix,Gap(i));
                            if(clip==0&&(ms==240||ms==420||ms==600))A2TableShot(dir,theme+"-22-table-roll-"+ms);
                        }
                        Assert.That(table.IsRolling,Is.True);A2RollAt(.95f);Assert.That(table.IsRolling,Is.False);
                        for(int i=0;i<16;i++)Assert.That(Gap(i),Is.EqualTo(.004f).Within(.0006f),theme+" die "+i+" rests on the felt");
                        for(int i=0;i<8;i++)
                        {
                            string what=theme+" clip "+clip+" face "+hands[i].currentFaceId;var pose=table.GetFaceOrientation(dice[i].dieId);
                            Assert.That(table.DrawnShape117(dice[i].dieId).KindId,Is.EqualTo(app.Config.KindOf(dice[i].faces).id));
                            var up=pose.Cast<Transform>().Where(t=>t.name.StartsWith("Face_",StringComparison.Ordinal)).OrderByDescending(t=>t.forward.y).ToArray();
                            Assert.That(up.Length,Is.EqualTo(8));Assert.That(up[0].name,Is.EqualTo("Face_"+hands[i].currentFaceId),what);
                            Assert.That(up[0].forward.y,Is.GreaterThan(.99999f),what+" is level");
                            Assert.That(up[0].GetComponent<MeshFilter>().sharedMesh.name,Does.StartWith("Pips_"+hands[i].currentPip+"_Plain_"),what);
                            Assert.That(hands[i].currentPip,Is.EqualTo(dice[i].faces[i].permanentPip),what);
                            var block=new MaterialPropertyBlock();var renderer=up[0].GetComponent<MeshRenderer>();renderer.GetPropertyBlock(block);
                            Assert.That(renderer.enabled,Is.True,what);
                            // The block keeps the colour in linear space, so it comes back rounded.
                            Vector4 ink=block.GetColor("_BaseColor"),wanted=hands[i].currentColor=="red"?UiKit.Red:UiKit.Blue;Assert.That((ink-wanted).magnitude,Is.LessThan(.002f),what);
                            A2FaceUpright(camera,up[0],25,what);
                        }
                        A2TableShot(dir,theme+"-23-table-rolled-clip"+clip);
                    }
                }
                TestContext.WriteLine("A2-2 lowest point over the felt during a roll, die size 1.1: eight-sided "+lowEight.ToString("F4")+", six-sided "+lowSix.ToString("F4"));
                Assert.That(lowEight,Is.GreaterThanOrEqualTo(Mathf.Min(0,lowSix)-.0005f),"An eight-sided die sinks no deeper than a six-sided one.");
            }
            finally{table.ReducedMotion=still;UiKit.ReducedMotion=stillUi;app.ApplyTheme11(savedTheme);}
        }

        /// <summary>A2, 2: locked, not yet thrown and turned to a face, the numeral stands upright too.</summary>
        [UnityTest] public IEnumerator PLAY_V117_A2_2_NumeralsStandUprightAtRestLockedAndInPreview()
        {
            StartRun("72005");Click("StartStage");yield return null;
            var table=app.table;var camera=table.viewCamera;table.Hide();Assert.That(table.RestVariety11,Is.True);
            var seen=new HashSet<int>();
            for(int i=0;i<40;i++)
            {
                var die=A2Eight(i+1,"A2R"+i);table.Display(die,new DieHandState{dieId=die.dieId,currentFaceId="E01"},A2Cell(i%24),1);
                var pose=table.GetFaceOrientation(die.dieId);int top=table.FacingFace117(die,pose.rotation);
                var level=pose.Cast<Transform>().Where(t=>t.name.StartsWith("Face_",StringComparison.Ordinal)).OrderByDescending(t=>t.forward.y).First();
                seen.Add(DiceTable.FaceIndex(level.name.Substring(5)));Assert.That(level.forward.y,Is.GreaterThan(.99999f));A2FaceUpright(camera,level,35,"unthrown "+i+" "+level.name+" facing "+top);
            }
            Assert.That(seen.Count,Is.EqualTo(8),"Unthrown dice lie on every face.");
            for(int f=0;f<8;f++)
            {
                var die=A2Eight(f+1,"A2L"+f);table.Display(die,A2Hand(die,f,true),A2Cell(f),.95f);table.FinishLayoutTransitions();
                A2FaceUpright(camera,table.GetFaceOrientation(die.dieId).Find("Face_"+die.faces[f].faceId),25,"locked "+f);
                table.ShowPreview(die,new Vector2(804,408),table.FaceToCamera073(die,f),1.6f);
                var face=table.GetFaceOrientation("$die-preview").Find("Face_"+die.faces[f].faceId);A2FaceUpright(camera,face,15,"turned to "+f);
                Assert.That(table.PreviewFacingFace073(),Is.EqualTo(f));
                Assert.That(Vector3.Dot(face.forward,-camera.transform.forward),Is.GreaterThan(.85f));
                // The face under the pointer is the face drawn there, for every face the viewer sees.
                foreach(Transform other in table.GetFaceOrientation("$die-preview"))
                {
                    if(!other.name.StartsWith("Face_",StringComparison.Ordinal)||Vector3.Dot(other.forward,-camera.transform.forward)<.05f)continue;
                    Assert.That(table.TryPickPreviewFace073(camera.WorldToScreenPoint(other.position),out int picked),Is.True,other.name);
                    Assert.That("Face_"+die.faces[picked].faceId,Is.EqualTo(other.name));
                }
                Assert.That(table.TryPickPreviewFace073(camera.WorldToScreenPoint(face.position+camera.transform.right*1.6f),out _),Is.False,"beside the die");
                table.HidePreview();
                // A thumbnail asks with the angles of a cube; the chosen face still looks at the viewer, clearly more than any other.
                table.ShowStaticPreview07("a2-thumb",die,new Vector2(804,408),table.FaceToCamera073(die,f,-27f,33f),.8f);Assert.That(table.FacingFace073("a2-thumb"),Is.EqualTo(f),"thumbnail "+f);
                var facing=table.GetFaceOrientation("$static-preview:a2-thumb").Cast<Transform>().Where(t=>t.name.StartsWith("Face_",StringComparison.Ordinal)).Select(t=>Vector3.Dot(t.forward,-camera.transform.forward)).OrderByDescending(v=>v).ToArray();
                Assert.That(facing[0]-facing[1],Is.GreaterThan(.25f));table.HideStaticPreview073("a2-thumb");
            }
            app.Refresh();yield return null;
        }

        private List<string> kindsDrawn117;
        private IEnumerator A2WatchKinds(string id)
        {
            kindsDrawn117=new List<string>();double limit=Time.realtimeSinceStartupAsDouble+20;
            while(Time.realtimeSinceStartupAsDouble<limit)
            {
                yield return new WaitForEndOfFrame();
                string kind=app.table.DrawnShape117(id)?.KindId;
                if(kind!=null&&(kindsDrawn117.Count==0||kindsDrawn117[kindsDrawn117.Count-1]!=kind))kindsDrawn117.Add(kind);
                if(!app.PresentationPlaying07)yield break;
            }
            Assert.Fail("The presentation did not end.");
        }

        /// <summary>A2, 8: 骰子复制 between the kinds. The model changes once, in the after-score step, and never back; at every
        /// speed the die ends as the committed one; the replay starts from the old die again.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2_8_ACopyOfTheOtherKindChangesTheModelOnce()
        {
            StartRun("72005");
            foreach(bool toEight in new[]{true,false})
                foreach(var (speed,reduced) in new[]{("Normal",false),("Fast",false),("Normal",true)})
                {
                    string what=(toEight?"d6 to d8 ":"d8 to d6 ")+speed+(reduced?" reduced":"");
                    var scene=FxScene07(s=>
                    {
                        FxControllers07(s,"C07");s.submissionOrdinal=0;s.orderedLockedIds=s.orderedLockedIds.Take(2).ToList();
                        for(int i=0;i<s.currentResults.Count;i++)s.currentResults[i].isLocked=i<2;
                        A2MakeEight(s,toEight?0:1,8);
                    });
                    if(HasActive("RunDebugScene"))Click("RunDebugScene");FinalOptions07(speed,reduced);
                    string source=scene.dice[0].dieId,target=scene.dice[1].dieId,old=toEight?"d6":"d8",now=toEight?"d8":"d6";
                    app.Refresh();yield return WaitForIdle();Assert.That(app.table.DrawnShape117(target).KindId,Is.EqualTo(old),what);
                    var submit=app.Send(new SessionCommand{kind=CommandKind.Submit});Assert.That(submit.accepted,Is.True,submit.error);
                    Assert.That(submit.receipt.effects.Count(e=>e.kind=="DieCopied"&&e.dieId==target&&e.otherDieId==source),Is.EqualTo(1),what);
                    Assert.That(app.Config.KindOf(app.Session.State.dice.Single(d=>d.dieId==target).faces).id,Is.EqualTo(now),what);
                    yield return A2WatchKinds(target);CollectionAssert.AreEqual(new[]{old,now},kindsDrawn117,what);
                    Assert.That(app.CommittedPresentationDetails07.Single(line=>line.StartsWith("骰子复制完成",StringComparison.Ordinal)),Does.Contain(toEight?"第 8 面 8 点蓝":"第 6 面 6 点蓝"),what);
                    app.SkipVisual();yield return null;Assert.That(app.table.DrawnShape117(target).KindId,Is.EqualTo(now),what+" after the hand");
                    Assert.That(app.ReplayLastPresentation07(),Is.True);yield return A2WatchKinds(target);
                    CollectionAssert.AreEqual(new[]{old,now},kindsDrawn117,what+" replay");app.SkipVisual();yield return null;
                    Assert.That(app.table.DrawnShape117(target).KindId,Is.EqualTo(now));
                }
            FinalOptions07("Normal",false);
        }

        /// <summary>A2, 10: a die takes clicks on as large an area whichever kind it is, and its drawn body lies inside it.</summary>
        [UnityTest] public IEnumerator PLAY_V117_A2_10_HotZonesAreAsLargeAsOnASixSidedDie()
        {
            StartRun("72005");Click("StartStage");
            foreach(bool rolled in new[]{true,false})foreach(int count in new[]{5,8,10})
            {
                Dictionary<string,Vector2> Sizes(bool eight)
                {
                    var scene=W11Scene(W11Cards3,Enumerable.Range(0,count).Select(i=>i%6+1).ToArray(),"rb",rolled?2:0,rolled);
                    if(eight)for(int i=0;i<count;i++)A2MakeEight(scene,i,i%8+1);
                    W11Apply(scene);app.table.FinishLayoutTransitions();var result=new Dictionary<string,Vector2>();
                    for(int i=0;i<count;i++)
                    {
                        string id=scene.dice[i].dieId;var hit=FindActive<RectTransform>("Die_"+id);result[i.ToString()]=hit.sizeDelta;
                        if(!eight||!app.table.TryOctahedronScreenBounds117(id,out var low,out var high))continue;
                        var area=ScreenRect115(hit);float slack=2f*Screen.height/1080f;
                        if(i<(rolled?2:0))Assert.That(low.x>=area.xMin-slack&&high.x<=area.xMax+slack,Is.True,"locked "+i+" "+low+high+" in "+area);
                        else Assert.That(low.x>=area.xMin-slack&&high.x<=area.xMax+slack&&low.y>=area.yMin-slack&&high.y<=area.yMax+slack,Is.True,"die "+i+" of "+count+" "+low+high+" in "+area);
                    }
                    return result;
                }
                var six=Sizes(false);yield return null;var eightSizes=Sizes(true);yield return null;
                CollectionAssert.AreEqual(six,eightSizes,count+" dice, rolled "+rolled);
            }
        }

        /// <summary>A2, 11: ten eight-sided dice on screen against ten six-sided ones, in turns in one run, because the machine has
        /// other work: the middle frame time of the one is at most 1.15 times that of the other.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2_11_TenEightSidedDiceDrawAsFast()
        {
            const int rounds=8,warmup=40,frames=120;StartRun("114010");Click("StartStage");app.ApplyTheme11(GameTheme.DefaultId);
            int oldRate=Application.targetFrameRate,oldSync=QualitySettings.vSyncCount;var ratios=new List<double>();var times=new[]{new List<double>(),new List<double>()};
            double Middle(List<double> x){var s=x.OrderBy(v=>v).ToArray();return s[s.Length/2];}
            try
            {
                Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
                for(int round=0;round<rounds;round++)
                {
                    var block=new[]{new List<double>(),new List<double>()};
                    foreach(int kind in round%2==0?new[]{0,1}:new[]{1,0})
                    {
                        var scene=W11Scene(W11Cards3,new[]{6,6,5,3,1,4,2,6,5,1},"bbrbrbbrbb",0,true,capacity:8);
                        if(kind==1)for(int i=0;i<10;i++)A2MakeEight(scene,i,i%8+1);
                        for(int i=0;i<10;i++){scene.dice[i].isGlass=i==5;foreach(var f in scene.dice[i].faces){f.isGold=i<2;f.texture=i==2||i==3?"rough":i==4?"smooth":"none";}}
                        W11Apply(scene);yield return W11Settle();Assert.That(app.table.ActiveVisualCount,Is.EqualTo(10));
                        Assert.That(app.table.DrawnShape117(scene.dice[0].dieId).KindId,Is.EqualTo(kind==1?"d8":"d6"));
                        for(int i=0;i<warmup;i++)yield return null;
                        long previous=System.Diagnostics.Stopwatch.GetTimestamp();
                        for(int i=0;i<frames;i++){yield return null;long now=System.Diagnostics.Stopwatch.GetTimestamp();block[kind].Add((now-previous)*1000d/System.Diagnostics.Stopwatch.Frequency);previous=now;}
                        times[kind].AddRange(block[kind]);
                    }
                    ratios.Add(Middle(block[1])/Middle(block[0]));
                }
            }
            finally{QualitySettings.vSyncCount=oldSync;Application.targetFrameRate=oldRate;}
            double ratio=Middle(times[1])/Middle(times[0]);
            TestContext.WriteLine("A2-11 middle frame "+Screen.width+"x"+Screen.height+": six-sided "+Middle(times[0]).ToString("F3")+" ms, eight-sided "+Middle(times[1]).ToString("F3")+" ms, ratio "+ratio.ToString("F3")
                +"; per round "+string.Join(" ",ratios.Select(r=>r.ToString("F3"))));
            Assert.That(ratio,Is.LessThanOrEqualTo(1.15),"ten eight-sided dice");
        }

        /// <summary>The set of eight-sided dice from the new-run panel to the shop, through the real buttons. The seed is one the
        /// same simple play (lock everything at the first throw) wins the first stage with.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2_TheEightSidedSetPlaysFromTheNewRunPanelToTheShop()
        {
            uint seed=0;
            for(uint candidate=1;candidate<400&&seed==0;candidate++)
            {
                var session=new GameSession(app.Config,new MemorySaveStore());
                CommandResult Do(CommandKind kind)=>session.Execute(new SessionCommand{kind=kind,commandId="a2-"+session.State?.actionSequence,expectedActionSequence=session.State?.actionSequence??0,seed=candidate,startingSetId="oct",difficultyId="D1"});
                Assert.That(Do(CommandKind.NewRun).accepted,Is.True);Do(CommandKind.StartStage);
                for(int hand=0;hand<6&&session.State.phase!="StageSettlement"&&session.State.phase!="RunFailed";hand++)
                {
                    if(!Do(CommandKind.Roll).accepted)break;
                    foreach(var d in session.State.dice)session.TogglePending(d.dieId);
                    if(!Do(CommandKind.ConfirmLocks).accepted||!Do(CommandKind.Submit).accepted)break;
                    if(System.Numerics.BigInteger.Parse(session.State.stage.score)>=System.Numerics.BigInteger.Parse(session.State.stage.target)){seed=candidate;break;}
                }
            }
            Assert.That(seed,Is.Not.Zero,"a seed that wins the first stage");TestContext.WriteLine("seed "+seed);
            WriteRecords116(s=>s.NoteRun(Won116("std","D1")));yield return OpenNewRun116();
            Click("StartingSet_oct");yield return Art073Settle(.4f);
            Assert.That(Enumerable.Range(0,5).All(i=>app.table.DrawnShape117("$static-preview:new-run-"+i)?.KindId=="d8"),Is.True,"the tray shows the set's dice");
            // On top of each: the face the set's cell shows for it (NewRunView116), with its number.
            var telling=NewRunView116.Set(app.Config,new FormalRecordStore(app.FormalRecordLocation111),"oct","oct").faces;Assert.That(telling.Length,Is.EqualTo(5));
            for(int i=0;i<5;i++)
            {
                var top=app.table.GetFaceOrientation("$static-preview:new-run-"+i).Cast<Transform>().Where(t=>t.name.StartsWith("Face_",StringComparison.Ordinal)).OrderByDescending(t=>t.forward.y).First();
                Assert.That(top.name,Is.EqualTo("Face_"+telling[i][0].faceId));Assert.That(top.GetComponent<MeshFilter>().sharedMesh.name,Does.StartWith("Pips_"+telling[i][0].permanentPip+"_"));
            }
            SeedField117().text=seed.ToString();Click("StartNew");yield return WaitForIdle();
            Assert.That((app.Session.State.startingSetId,app.Session.State.isDebug),Is.EqualTo(("oct",false)));
            Click("StartStage");yield return WaitForIdle();int hands=0;
            while(BigScore117(app.Session.State.stage.score)<BigScore117(app.Session.State.stage.target)&&hands<6)
            {
                Click("Roll");yield return WaitForIdle();yield return W11Settle();
                var state=app.Session.State;
                foreach(var result in state.hand.currentResults)
                {
                    var pose=app.table.GetFaceOrientation(result.dieId);var top=pose.Cast<Transform>().Where(t=>t.name.StartsWith("Face_",StringComparison.Ordinal)).OrderByDescending(t=>t.forward.y).First();
                    Assert.That(top.name,Is.EqualTo("Face_"+result.currentFaceId));Assert.That(top.GetComponent<MeshFilter>().sharedMesh.name,Does.StartWith("Pips_"+result.currentPip+"_"));
                    Assert.That(app.Session.TogglePending(result.dieId),Is.True);
                }
                app.Refresh();Click("Confirm");yield return W11Settle();Click("Submit");hands++;
                app.SkipVisual();yield return W11Settle();
            }
            Assert.That(hands,Is.GreaterThan(0));
            if(app.Session.State.phase!="StageSettlement"){var end=app.Send(new SessionCommand{kind=CommandKind.EndStage});Assert.That(end.accepted,Is.True,end.error);app.SkipVisual();yield return W11Settle();}
            Click("SettlementContinue");yield return WaitForIdle();yield return Art073Settle(.6f);
            Assert.That(app.Session.State.phase,Is.EqualTo("Shop"));
            foreach(var die in app.Session.State.dice)Assert.That(app.Config.KindOf(die.faces).id,Is.EqualTo("d8"));
            TestContext.WriteLine("hands "+hands+", score "+app.Session.State.stage.score+", offers "+string.Join(" ",app.Session.State.shop.offers.Where(o=>o.category=="new_die").Select(o=>o.die.faces.Length)));
        }
        private static System.Numerics.BigInteger BigScore117(string value)=>System.Numerics.BigInteger.Parse(value);
    }
}
