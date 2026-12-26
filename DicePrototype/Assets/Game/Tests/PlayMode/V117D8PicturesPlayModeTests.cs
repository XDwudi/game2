using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 A2-3 and A2-4: both kinds of dice side by side on every screen that shows dice, and every finish of the
    /// eight-sided die. Pictures go to artifacts/cache/v117/a2/d8; the ones handed over are copied to evidence/v117/ui/a2.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        /// <summary>The text of a hover over a die, shown at once.</summary>
        private void A2Hover(string holder)
        {
            var view=holder.StartsWith("Product_",StringComparison.Ordinal)?FindActive<RectTransform>(holder).GetComponentInChildren<Art073DieView>().transform:FindActive<Transform>(holder);
            view.GetComponent<Art07HoverTip>().show();
        }
        /// <summary>Ten glass dice at the size of a hand of ten: the eight numbers of an eight-sided die, then two six-sided ones.</summary>
        private DebugScene A2GlassScene()
        {
            var scene=W11Scene(W11Cards3,new[]{6,6,5,3,1,4,2,6,5,4},"bbrbrbbrbr",0,true,items:3,capacity:8);
            for(int i=0;i<10;i++){if(i<8)A2MakeEight(scene,i,i+1);foreach(var f in scene.dice[i].faces){f.isGold=false;f.texture="none";}scene.dice[i].isGlass=true;}
            return scene;
        }

        /// <summary>A debug run of the eight-sided set in the shop after a stage: half of its new dice are eight-sided. Of the dice
        /// held, every second one is six-sided. loot: the reward of the boss (L5: special dice) instead of the plain shop.</summary>
        private RunState A2OctShop(uint seed,string loot=null)
        {
            var first=new GameSession(app.Config,new MemorySaveStore());
            var start=first.Execute(new SessionCommand{kind=CommandKind.NewRun,commandId="a2-oct-"+seed,seed=seed,startingSetId="oct",difficultyId="D1"});Assert.That(start.accepted,Is.True,start.error);
            var fixture=first.State;fixture.isDebug=true;fixture.debugWorkspace=true;fixture.trait=null;
            if(loot!=null){fixture.cycles[0].lootKind=loot;fixture.cycles[0].modifierId="B11";}
            // L5 makes a die eight-sided only when the number it copies is 7 or 8, so 8 is the most frequent number there and 4 the second.
            foreach(var d in fixture.dice)for(int f=0;f<d.faces.Length;f++){d.faces[f].permanentPip=loot!=null&&f<5?8:4;d.faces[f].baseColor="red";}
            var memory=new MemorySaveStore();var session=new GameSession(app.Config,memory,fixture);
            for(int stage=0;stage<(loot==null?1:3);stage++)
            {
                if(stage>0){CoreShopStep(session,CommandKind.Continue);CoreShopStep(session,CommandKind.LeaveShop);}
                CoreShopStep(session,CommandKind.StartStage);var s=session.State;s.stage.target="1";session=new GameSession(app.Config,memory,s);
                CoreShopStep(session,CommandKind.Roll);foreach(var d in session.State.dice)Assert.That(session.TogglePending(d.dieId),Is.True);
                CoreShopStep(session,CommandKind.ConfirmLocks);CoreShopStep(session,CommandKind.Submit);CoreShopStep(session,CommandKind.EndStage);
            }
            CoreShopStep(session,CommandKind.Continue);var shop=session.State;Assert.That(shop.phase,Is.EqualTo("Shop"));shop.gold=200;
            while(shop.dice.Count<app.Config.maxPermanentDice)shop.dice.Add(DiceFactory.CreateStandard(app.Config,shop.nextDieSerial++));
            for(int i=0;i<shop.dice.Count;i++)
            {
                shop.dice[i].faces=i%2==0?DiceFactory.StandardFaces(app.Config.DieKind(GameConfig.EightSidedKindId)):DiceFactory.CreateStandard(app.Config,shop.dice[i].createdSerial).faces;
                if(i>1)A2Finish(shop.dice[i],new[]{1,1,2,3,4,6}[(i-2)%6]);
            }
            return shop;
        }
        private RunState A2MixedShop(string loot,Func<DieInstance[],bool> wanted)
        {
            for(uint seed=1;seed<200;seed++)
            {
                var shop=A2OctShop(seed,loot);var dice=shop.shop.offers.Where(o=>o.category=="new_die"&&(loot==null||o.groupId=="LOOT")).Select(o=>o.die).ToArray();
                if(wanted(dice))return shop;
            }
            Assert.Fail("no shop with both kinds");return null;
        }
        private static bool BothKinds117(DieInstance[] dice)=>dice.Any(d=>d.faces.Length==8)&&dice.Any(d=>d.faces.Length==6);
        /// <summary>Ten dice, eight- and six-sided in turn, with every finish on both.</summary>
        private DebugScene A2MixedScene(bool rolled,int locked)
        {
            var scene=W11Scene(W11Cards3,new[]{6,6,5,3,1,4,2,6,5,1},"bbrbrbbrbb",locked,rolled,items:3,capacity:8);
            for(int i=0;i<10;i+=2)A2MakeEight(scene,i,new[]{8,7,3,5,2}[i/2]);
            int[] finish={0,0,1,1,2,3,3,4,4,6};for(int i=0;i<10;i++)A2Finish(scene.dice[i],finish[i]);
            scene.dice[8].lifetime="permanent";return scene;
        }

        [UnityTest,Timeout(1800000)] public IEnumerator PLAY_V117_A2_3_BothKindsOnEveryScreen()
        {
            Assert.That(Screen.width==1920&&Screen.height==1080||Screen.width==1280&&Screen.height==720,Is.True,"Capture at actual 1920x1080 or 1280x720.");
            string dir=A2Folder("d8");string savedTheme=app.ThemeId11;GameApp.CleanCapture11=true;
            try
            {
                foreach(string theme in MaterialThemes114)
                {
                    // The default style shows every screen; the other five the new-run panel, a hand, the shop and the face pick.
                    bool all=theme==GameTheme.DefaultId;
                    IEnumerator Shot(string name){yield return A2Shot(dir,theme+"-"+name);}
                    // Every style starts at the main menu of a game never played.
                    foreach(string file in Directory.GetFiles(saveDirectory,"*",SearchOption.AllDirectories))File.Delete(file);yield return LoadBootstrap();
                    app.ApplyTheme11(theme);
                    WriteRecords116(s=>s.NoteRun(Won116("std","D1")));yield return OpenNewRun116();
                    Click("StartingSet_oct");yield return Art073Settle(.5f);yield return Shot("01-new-run");Click("CloseDialog");yield return null;
                    StartRun("72005");Click("StartStage");yield return null;
                    W11Apply(A2MixedScene(false,0));yield return W11Settle();yield return Shot("02-unthrown");
                    var mixed=A2MixedScene(true,3);W11Apply(mixed);app.Session.TogglePending(mixed.dice[6].dieId);app.Refresh();yield return W11Settle();yield return Shot("03-play");
                    Click("Clear");W11Apply(A2GlassScene());yield return W11Settle();yield return Shot("24-play-glass");
                    if(all)
                    {
                    W11Apply(mixed);yield return W11Settle();
                    // My dice: the eight-sided die, one of its faces chosen, a gold one, and a six-sided one in the same list.
                    Click("ViewDice");yield return Art073Settle(.45f);yield return Shot("04-dice-page");
                    Assert.That(FindActive<TMPro.TextMeshProUGUI>("FacingHint073").text,Is.EqualTo("八面骰 · 相对的面：1 和 8、2 和 7、3 和 6、4 和 5"));
                    Click("Face_E07");yield return Art073Settle(.45f);Assert.That(app.table.PreviewFacingFace073(),Is.EqualTo(6));yield return Shot("05-dice-page-face7");
                    Click("Target_"+mixed.dice[2].dieId);yield return Art073Settle(.45f);yield return Shot("06-dice-page-gold");
                    Click("Target_"+mixed.dice[3].dieId);yield return Art073Settle(.45f);
                    Assert.That(FindActive<TMPro.TextMeshProUGUI>("FacingHint073").text,Is.EqualTo("相对的面：1 和 6、2 和 5、3 和 4"));yield return Shot("07-dice-page-six");
                    Click("CloseDialog");yield return null;
                    // Five eight-sided dice at their largest, one of them told where to land by 遥控骰子.
                    var five=W11Scene(W11Cards3,new[]{1,2,3,4,5},"rb",0,true,items:0);for(int i=0;i<5;i++)A2MakeEight(five,i,new[]{8,6,3,7,4}[i]);
                    five.inventory.Add(new OwnedItem{instanceId="ITEM_"+(app.Session.State.nextItemSerial+20).ToString("D5"),contentId="I03"});
                    W11Apply(five);yield return W11Settle();yield return Shot("08-play-five");
                    OpenRemoteItem();yield return null;Click("RemoteDie"+five.dice[0].dieId);yield return Art073Settle(.4f);yield return Shot("09-remote");Click("CloseDialog");yield return null;
                    // The same item over a hand of six- and eight-sided dice.
                    var ten=A2MixedScene(true,0);ten.inventory.Add(new OwnedItem{instanceId="ITEM_"+(app.Session.State.nextItemSerial+20).ToString("D5"),contentId="I03"});ten.inventory.RemoveAll(o=>o.contentId!="I03");
                    W11Apply(ten);yield return W11Settle();OpenRemoteItem();yield return null;Click("RemoteDie"+ten.dice[0].dieId);Click("RemoteDie"+ten.dice[1].dieId);yield return Art073Settle(.4f);yield return Shot("25-remote-ten");Click("CloseDialog");yield return null;
                    // 骰子复制 turns a six-sided die into an eight-sided one after the score.
                    var copy=FxScene07(s=>{FxControllers07(s,"C07");s.submissionOrdinal=0;s.orderedLockedIds=s.orderedLockedIds.Take(2).ToList();for(int i=0;i<s.currentResults.Count;i++)s.currentResults[i].isLocked=i<2;A2MakeEight(s,0,8);});
                    if(HasActive("RunDebugScene"))Click("RunDebugScene");FinalOptions07("Normal",false);app.Refresh();yield return W11Settle();yield return Shot("10-copy-before");
                    var submit=app.Send(new SessionCommand{kind=CommandKind.Submit});Assert.That(submit.accepted,Is.True,submit.error);
                    yield return WaitFxPhase07(PresentationPhase.PostScore);yield return Art073Settle(.2f);yield return Shot("11-copy-after");
                    Assert.That(app.table.DrawnShape117(copy.dice[1].dieId).KindId,Is.EqualTo("d8"));app.SkipVisual();yield return null;
                    // The dice of a finished run.
                    var win=IdentityWinningHand20X(app.Config.stages.Length-1);foreach(int i in new[]{0,2,4})A2MakeEight(win,i,4);
                    W11Apply(win);yield return W11Settle();var last=app.Send(new SessionCommand{kind=CommandKind.Submit});Assert.That(last.accepted,Is.True,last.error);app.SkipVisual();yield return W11Settle();
                    if(app.Session.State.phase!="StageSettlement"){var end=app.Send(new SessionCommand{kind=CommandKind.EndStage});Assert.That(end.accepted,Is.True,end.error);app.SkipVisual();yield return W11Settle();}
                    Click("SettlementContinue");yield return WaitForIdle();yield return Art073Settle(.6f);if(HasActive("SkipResultReveal"))Click("SkipResultReveal");yield return Art073Settle(.3f);
                    Assert.That(app.Session.State.phase,Is.EqualTo("RunWon"));yield return Shot("12-run-won");
                    }
                    // The shop of the eight-sided set, both kinds for sale and held; the face pick; a new die for an old one.
                    var shop=A2MixedShop(null,BothKinds117);AddBoundaryOffer(shop,"pick-gold","die_upgrade","U06");AddBoundaryOffer(shop,"pick-carve","die_upgrade","U08");
                    shop.shop.offers.RemoveAll(o=>o.category=="die_upgrade"&&!o.offerId.StartsWith("pick-",StringComparison.Ordinal));
                    yield return W14Load(shop);if(app.ThemeId11!=theme){app.ApplyTheme11(theme);yield return Art073Settle(.45f);}
                    yield return Shot("13-shop");
                    var held=app.Session.State.dice.OrderBy(d=>d.createdSerial).ToArray();var eight=held.First(d=>d.faces.Length==8);
                    A2Hover("OwnedDie_"+eight.dieId);yield return Art073Settle(.3f);yield return Shot("26-tip-owned");FindActive<Transform>("OwnedDie_"+eight.dieId).GetComponent<Art07HoverTip>().hide();
                    string selling="Product_"+app.Session.State.shop.offers.First(o=>o.category=="new_die"&&o.die.faces.Length==8).offerId;
                    A2Hover(selling);yield return Art073Settle(.3f);yield return Shot("27-tip-offer");FindActive<RectTransform>(selling).GetComponentInChildren<Art073DieView>().GetComponent<Art07HoverTip>().hide();
                    Click("Buy_pick-gold");yield return Art073Settle(.45f);yield return Shot("14-facepick-s1");
                    Click("Target_"+eight.dieId);yield return Art073Settle(.45f);yield return Shot("15-facepick-s2");
                    // The big die stays inside its place, under the title bar and over its name.
                    var place=ScreenRect115(FindActive<RectTransform>("FacePickDie14"));var ui=app.UiDice073;
                    Assert.That(ui.TryOctahedronScreenBounds117("$static-preview:facepick-"+eight.dieId,out var dieLow,out var dieHigh),Is.True);
                    Assert.That(dieLow.x>=place.xMin&&dieLow.y>=place.yMin&&dieHigh.x<=place.xMax&&dieHigh.y<=place.yMax,Is.True,"die "+dieLow+dieHigh+" in "+place);
                    Click("Face_E03");yield return Art073Settle(.45f);yield return Shot("16-facepick-s3");Click("CancelFacePick14");yield return null;
                    Click("Buy_pick-carve");Click("Target_"+eight.dieId);Click("Face_E07");yield return Art073Settle(.45f);yield return Shot("17-facepick-carve-7");
                    Click("ConfirmPurchase");yield return WaitForIdle();yield return Art073Settle(.4f);
                    Assert.That(app.Session.State.dice.Single(d=>d.dieId==eight.dieId).faces[6].permanentPip,Is.EqualTo(8));yield return Shot("18-shop-after-carve");
                    foreach(int sides in new[]{8,6})
                    {
                        var offer=app.Session.State.shop.offers.First(o=>o.category=="new_die"&&o.die.faces.Length==sides);var old=app.Session.State.dice.First(d=>d.faces.Length!=sides);
                        Click("Buy_"+offer.offerId);Assert.That(app.FacePickStep14,Is.EqualTo("S1"));if(sides==8){yield return Art073Settle(.45f);yield return Shot("19-replace-s1");}
                        Click("Target_"+old.dieId);yield return Art073Settle(.45f);yield return Shot(sides==8?"20-replace-six-by-eight":"21-replace-eight-by-six");Click("CancelFacePick14");yield return null;
                    }
                    // My dice all of glass, one of them with three gold faces: the longest name there is, on both sides of the arrow.
                    var glassy=A2LongNamesShop();
                    yield return W14Load(glassy);if(app.ThemeId11!=theme){app.ApplyTheme11(theme);yield return Art073Settle(.45f);}
                    yield return Shot("28-shop-glass");
                    Click("Buy_"+glassy.shop.offers.First(o=>o.category=="new_die"&&o.die.faces.Length==8).offerId);yield return Art073Settle(.45f);yield return Shot("29-replace-long-s1");
                    Click("Target_"+glassy.dice[5].dieId);yield return Art073Settle(.45f);yield return Shot("29-replace-long-s3");Click("CancelFacePick14");yield return null;
                    yield return W14Load(A2MixedShop("L5",BothKinds117));if(app.ThemeId11!=theme){app.ApplyTheme11(theme);yield return Art073Settle(.45f);}
                    Assert.That(app.LootPage15,Is.True);yield return Shot("22-loot");
                    // The editor of the debug workspace has a column for every face.
                    if(!all)continue;
                    app.ShowDebugPanel();Click("DebugTab1");yield return Art073Settle(.3f);yield return Shot("23-debug-dice");
                }
            }
            finally{GameApp.CleanCapture11=false;app.ApplyTheme11(savedTheme);}
        }

        /// <summary>Each die is drawn as a solid of its own kind, on the screen, around the place it was given, and clear of the others.</summary>
        private void A2EveryDieIsWhole(List<(DieInstance die,Vector2 at)> drawn,string scope)
        {
            var bodies=new List<Rect>();float unit=Screen.width/1920f;
            foreach(var (die,at) in drawn)
            {
                string what=scope+": "+die.dieId;Assert.That(app.table.DrawnShape117(die.dieId)?.KindId,Is.EqualTo(die.faces.Length==8?"d8":"d6"),what);
                Rect body=A2BodyRect(die);var place=new Vector2(at.x*unit,Screen.height-at.y*unit);
                Assert.That(body.xMin>=0&&body.yMin>=0&&body.xMax<=Screen.width&&body.yMax<=Screen.height,Is.True,what+" on the screen: "+body);
                Assert.That(Mathf.Min(body.width,body.height),Is.GreaterThan(40*unit),what+": "+body);Assert.That(body.Contains(place),Is.True,what+": "+body+" around "+place);
                foreach(var other in bodies)Assert.That(body.Overlaps(other),Is.False,what+": "+body+" and "+other);bodies.Add(body);
            }
            Assert.That(bodies,Has.Count.EqualTo(16),scope);
        }
        /// <summary>A2-4: the finishes of the eight-sided die beside those of the six-sided one, large and at the size of a hand of
        /// ten. In a row: plain red, plain blue, gold, smooth, rough, glass, temporary, weighted. The pictures are for the eye; asserted
        /// is that every die of the row is drawn as the solid it is, whole on the screen, at its place and apart from its neighbours.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2_4_FinishesOfAnEightSidedDie()
        {
            StartRun("72005");Click("StartStage");yield return null;string dir=A2Folder("d8");string savedTheme=app.ThemeId11;
            // finish, face up: red 1, blue 8 and red 7 of a standard eight-sided die; the six-sided die beside it shows its 1, 6 and 3.
            // The weighted die shows its 4, which carries the most weight marks.
            var rows=new[]{(0,0),(0,7),(1,2),(2,3),(3,6),(4,7),(5,5),(6,3)};
            try
            {
                foreach(string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme);yield return Art073Settle(.3f);
                    foreach(bool large in new[]{true,false})
                    {
                        app.table.Hide();var drawn=new List<(DieInstance die,Vector2 at)>();
                        for(int i=0;i<rows.Length;i++)
                            foreach(bool eight in new[]{true,false})
                            {
                                var die=eight?A2Eight(i+1,"A2F8"+i):DiceFactory.CreateStandard(app.Config,i+1);if(!eight)die.dieId="A2F6"+i;A2Finish(die,rows[i].Item1);
                                var at=large?new Vector2(150+i*231,eight?330:700):new Vector2(480+i*136,eight?470:610);
                                app.table.Display(die,A2Hand(die,eight?rows[i].Item2:Math.Min(5,rows[i].Item2)),at,large?1.9f:.95f);drawn.Add((die,at));
                            }
                        app.table.FinishRoll();app.table.FinishLayoutTransitions();A2EveryDieIsWhole(drawn,theme+(large?" large":" actual size"));
                        A2TableShot(dir,theme+(large?"-30-finishes-large":"-31-finishes-actual"));
                    }
                    app.table.Hide();
                    // Held in the hand: gold, smooth, glass and weighted dice turned, as on the dice page.
                    for(int i=0;i<8;i++){var die=A2Eight(i+1);A2Finish(die,rows[i].Item1);app.table.ShowStaticPreview07("A2H"+i,die,new Vector2(240+i%4*480,300+i/4*480),app.table.FaceToCamera073(die,rows[i].Item2),2.4f);}
                    A2TableShot(dir,theme+"-32-finishes-turned");app.table.HidePreview();app.Refresh();yield return null;
                }
            }
            finally{app.ApplyTheme11(savedTheme);}
        }

        /// <summary>A2, 9: glass dice break after the hand. The first two shatter into the usual fragments, an eight-sided die
        /// like a six-sided one; the third, eight-sided, leaves the outline of its own body.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2_9_AnEightSidedGlassDieShatters()
        {
            StartRun("72005");string dir=A2Folder("d8");
            var scene=FxScene07(s=>
            {
                FxControllers07(s,"C30");A2MakeEight(s,0,8);A2MakeEight(s,2,6);foreach(int i in new[]{0,1,2}){s.dice[i].isGlass=true;s.randomOverrides.Add(new DebugRandomOverride{kind="Glass",sourceId=s.dice[i].dieId,value="break"});}
            });
            if(HasActive("RunDebugScene"))Click("RunDebugScene");FinalOptions07("Normal",false);app.Refresh();yield return W11Settle();yield return A2Shot(dir,"default-40-glass-before");
            var submit=app.Send(new SessionCommand{kind=CommandKind.Submit});Assert.That(submit.accepted,Is.True,submit.error);
            Assert.That(submit.receipt.effects.Count(e=>e.kind=="DieBroken"),Is.EqualTo(3));
            yield return WaitFxPhase07(PresentationPhase.PostScore);
            CollectionAssert.AreEquivalent(scene.dice.Take(3).Select(d=>d.dieId),app.ShatteredDice111);CollectionAssert.AreEqual(new[]{scene.dice[2].dieId},app.BrokenOutlineIds07);
            Assert.That(LiveFx07("fx_dice_break"),Has.Length.EqualTo(2));
            for(int i=0;i<6;i++){yield return A2Shot(dir,"default-41-glass-"+i);yield return new WaitForSecondsRealtime(.06f);}
            app.SkipVisual();yield return null;Assert.That(app.Session.State.dice.Any(d=>d.dieId==scene.dice[0].dieId),Is.False);
        }
    }
}
