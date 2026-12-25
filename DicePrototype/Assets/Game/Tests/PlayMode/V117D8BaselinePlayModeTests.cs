using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.7 A2 (docs/specs/v117/briefs/A2_D8_VIEW.md, A2-1): six-sided dice stay pixel for pixel the same. The walk uses
    /// six-sided dice only and the same scenes, camera and poses every time; it is captured before and after the change under
    /// two labels (DICECRAFT_A2_LABEL) and compared outside Unity by evidence/v117/ui/a2/a2_compare.py. Reduced motion is on, so a
    /// picture depends on the drawn state alone; the rolling poses are set to fixed times of the real roll.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static string A2Folder(string kind)
        {
            string label=Environment.GetEnvironmentVariable("DICECRAFT_A2_LABEL");if(string.IsNullOrWhiteSpace(label))label="suite";
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","artifacts","cache","v117","a2",kind,label,Screen.width+"x"+Screen.height));
            Directory.CreateDirectory(dir);return dir;
        }
        private IEnumerator A2Shot(string dir,string name)
        {
            Canvas.ForceUpdateCanvases();yield return new WaitForEndOfFrame();
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            try{File.WriteAllBytes(Path.Combine(dir,name+".png"),texture.EncodeToPNG());}
            finally{UnityEngine.Object.Destroy(texture);}
        }
        /// <summary>The table camera alone (felt and dice, no interface), rendered at once from the poses as they are now.</summary>
        private void A2TableShot(string dir,string name)
        {
            var target=new RenderTexture(Screen.width,Screen.height,24,RenderTextureFormat.ARGB32){antiAliasing=4};target.Create();
            var image=new Texture2D(target.width,target.height,TextureFormat.RGBA32,false);var active=RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(app.table.viewCamera,new RenderPipeline.StandardRequest{destination=target});
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply(false,false);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG());
            }
            finally{RenderTexture.active=active;target.Release();UnityEngine.Object.Destroy(target);UnityEngine.Object.Destroy(image);}
        }
        private static Vector2 A2Cell(int i)=>new Vector2(150+i%8*231,230+i/8*300);
        private static DieHandState A2Hand(DieInstance die,int face,bool locked=false)=>new DieHandState{dieId=die.dieId,currentFaceId=die.faces[face].faceId,
            currentPip=die.faces[face].permanentPip,currentColor=die.faces[face].baseColor,hasRolled=true,isLocked=locked};
        /// <summary>One die per finish: plain, gold, smooth, rough, glass, temporary, weighted, and three combinations.</summary>
        private static void A2Finish(DieInstance die,int kind)
        {
            foreach(var f in die.faces)
            {
                if(kind==1||kind==7||kind==8)f.isGold=true;
                if(kind==2||kind==7)f.texture="smooth";
                if(kind==3||kind==8)f.texture="rough";
                if(kind==6)f.baseWeight=1+(Array.IndexOf(die.faces,f)+1)%5;
            }
            if(kind==4||kind==9)die.isGlass=true;
            if(kind==9){die.faces[0].isGold=true;die.faces[0].texture="smooth";die.faces[1].texture="rough";}
            if(kind==5)die.lifetime="stage_temporary";
        }
        private DieInstance[] A2Dice(int count,string prefix)=>Enumerable.Range(0,count).Select(i=>
        {
            var die=DiceFactory.CreateStandard(app.Config,i+1);die.dieId=prefix+i.ToString("00");A2Finish(die,i%10);return die;
        }).ToArray();
        /// <summary>Puts the running roll at an exact time and draws that pose (the table's own Update, driven once).</summary>
        private void A2RollAt(float seconds)
        {
            const BindingFlags hidden=BindingFlags.NonPublic|BindingFlags.Instance;
            typeof(DiceTable).GetField("elapsed",hidden).SetValue(app.table,seconds-Time.unscaledDeltaTime);
            typeof(DiceTable).GetMethod("Update",hidden).Invoke(app.table,null);
        }
        private static readonly float[] A2RollTimes={.06f,.25f,.43f,.62f,.79f};
        /// <summary>The next frame on which A2RollAt puts the roll at exactly those times. It takes the frame's length off and
        /// Update adds it again; for some lengths (most over 0.12 s) the sum is one rounding step away, and at 60 ms two of these
        /// dice lie in one another with their tops level, where one step decides which of them a pixel shows.</summary>
        private static IEnumerator A2ExactFrame()
        {
            bool Exact()
            {
                float frame=Time.unscaledDeltaTime;
                foreach(float at in A2RollTimes){float start=(float)(at-frame);if((float)(start+frame)!=at)return false;}
                return true;
            }
            int waited=0;while(!Exact()&&waited<2000){waited++;yield return null;}
            Assert.That(Exact(),Is.True,"a frame that gives the roll times exactly");
        }

        [UnityTest] public IEnumerator PLAY_V117_A2_1_SixSidedWalk()
        {
            Assert.That(Screen.width==1920&&Screen.height==1080||Screen.width==1280&&Screen.height==720,Is.True,"Capture at actual 1920x1080 or 1280x720.");
            string dir=A2Folder("d6");foreach(string old in Directory.GetFiles(dir,"*.png"))File.Delete(old);
            bool hadPreview=PlayerPrefs.HasKey(ThemeRegistry.PreviewKey);int preview=PlayerPrefs.GetInt(ThemeRegistry.PreviewKey,0);
            string savedTheme=PlayerPrefs.GetString(ThemeRegistry.PreferenceKey,GameTheme.DefaultId);
            IEnumerator Each(string screen)
            {
                foreach(string theme in MaterialThemes114){app.ApplyTheme11(theme);yield return Art073Settle(.45f);yield return A2Shot(dir,theme+"-"+screen);}
            }
            try
            {
                PlayerPrefs.SetInt(ThemeRegistry.PreviewKey,1);PlayerPrefs.SetInt("reduced",1);GameApp.CleanCapture11=true;
                yield return LoadBootstrap();
                Assert.That(UiKit.ReducedMotion,Is.True,"The walk runs with reduced motion.");
                yield return Each("01-menu");
                Click("NewRun");yield return Each("02-new-run");Click("CloseDialog");
                StartRun("72005");Click("StartStage");yield return Each("03-unthrown");
                // Ten dice of every finish: three locked, one chosen.
                var scene=W11Scene(W11Cards3,new[]{6,6,5,3,1,4,2,6,5,1},"bbrbrbbrbb",3,true,items:3,capacity:8);
                for(int i=0;i<scene.dice.Count;i++)if(i!=5)A2Finish(scene.dice[i],i);
                W11Apply(scene);app.Session.TogglePending(app.Session.State.dice[6].dieId);app.Refresh();yield return W11Settle();
                yield return Each("04-ten-dice");
                Click("Clear");
                // The dice page is opened afresh in each style: a style change redraws the play screen under an open page.
                foreach(string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme);yield return Art073Settle(.3f);
                    Click("ViewDice");yield return Art073Settle(.45f);yield return A2Shot(dir,theme+"-05-dice-page");
                    Click("Face_F04");yield return Art073Settle(.45f);yield return A2Shot(dir,theme+"-06-dice-page-face4");
                    Click("Target_"+app.Session.State.dice[7].dieId);yield return null;Click("Face_F06");yield return Art073Settle(.45f);
                    yield return A2Shot(dir,theme+"-07-dice-page-gold-smooth");Click("CloseDialog");yield return null;
                }
                app.ShowDiceStyleLegend073();yield return Each("08-dice-styles");Click("CloseDialog");
                // The table alone: every face up, every finish up, then the same dice in a tilted static pose and in a roll.
                foreach(string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme);yield return Art073Settle(.3f);
                    app.table.Hide();var dice=A2Dice(24,"A2G");
                    for(int i=0;i<24;i++)app.table.Display(dice[i],A2Hand(dice[i],i%6,i%7==3),A2Cell(i),i<8?1.3f:i<16?1.1f:.82f,i%7==5);
                    app.table.FinishRoll();app.table.FinishLayoutTransitions();A2TableShot(dir,theme+"-20-table-rest");
                    app.table.Hide();
                    for(int i=0;i<24;i++)app.table.ShowStaticPreview07("A2P"+i,dice[i],A2Cell(i),Quaternion.Euler(20+i*37,25+i*53,15+i*71),1.25f);
                    A2TableShot(dir,theme+"-21-table-tilted");app.table.HidePreview();yield return null;yield return A2ExactFrame();
                    bool still=app.table.ReducedMotion,stillUi=UiKit.ReducedMotion;
                    try
                    {
                        app.table.ReducedMotion=UiKit.ReducedMotion=false;
                        app.table.Hide();
                        for(int i=0;i<24;i++)app.table.Display(dice[i],A2Hand(dice[i],i%6),A2Cell(i),1.1f);
                        for(int i=0;i<24;i++)app.table.Display(dice[i],A2Hand(dice[i],(i+1+i/6)%6),A2Cell((i+3)%24),1.1f);
                        app.table.BeginRoll(.9f);
                        foreach(float at in A2RollTimes){A2RollAt(at);A2TableShot(dir,theme+"-22-table-roll-"+Mathf.RoundToInt(at*1000).ToString("000"));}
                        app.table.FinishRoll();A2TableShot(dir,theme+"-23-table-rolled");
                    }
                    finally{app.table.ReducedMotion=still;UiKit.ReducedMotion=stillUi;}
                    app.table.Hide();app.Refresh();yield return null;
                }
                // The run end shows the dice of the run.
                foreach(string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme);yield return IdentityEndStage20X(app.Config.stages.Length-1);
                    Click("SettlementContinue");yield return WaitForIdle();yield return Art073Settle(.6f);
                    Assert.That(app.Session.State.phase,Is.EqualTo("RunWon"));
                    typeof(GameApp).GetField("runSeconds07",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(app,754f);
                    app.Refresh();yield return Art073Settle(.3f);yield return A2Shot(dir,theme+"-09-run-won");
                }
                // The shop with dice for sale and dice owned of every finish, then the face pick.
                var shop=W14ShopFixture(true);for(int i=0;i<shop.dice.Count;i++)if(i!=5)A2Finish(shop.dice[i],i);
                AddBoundaryOffer(shop,"pick-gold","die_upgrade","U06");shop.shop.offers.RemoveAll(o=>o.category=="die_upgrade"&&o.offerId!="pick-gold");
                yield return W14Load(shop);
                yield return Each("10-shop");
                string die=app.Session.State.dice.OrderBy(d=>d.createdSerial).First().dieId;
                Click("Buy_pick-gold");yield return Each("11-facepick-s1");
                Click("Target_"+die);yield return Each("12-facepick-s2");
                Click("Face_F02");yield return Each("13-facepick-s3");Click("CancelFacePick14");
            }
            finally
            {
                GameApp.CleanCapture11=false;app.ApplyTheme11(GameTheme.DefaultId);
                if(hadPreview)PlayerPrefs.SetInt(ThemeRegistry.PreviewKey,preview);else PlayerPrefs.DeleteKey(ThemeRegistry.PreviewKey);
                PlayerPrefs.SetString(ThemeRegistry.PreferenceKey,savedTheme);PlayerPrefs.Save();
            }
            int count=Directory.GetFiles(dir,"*.png").Length;
            Assert.That(count,Is.EqualTo(MaterialThemes114.Length*21),"Every picture in every style.");
            TestContext.WriteLine("A2-1 "+count+" pictures in "+dir);
        }
    }
}
