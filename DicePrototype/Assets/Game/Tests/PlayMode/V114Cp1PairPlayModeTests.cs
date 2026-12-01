using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly string[] Cp1CardIds114 = "C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".Split(' ');
        [Serializable] private sealed class Cp1Image114 { public string name, sha256; }
        [Serializable] private sealed class Cp1CardManifest114
        {
            public string phase, utc, head, unity, config, configHash, runtimeHash, testHash, runtimeMvid, testsMvid;
            public int width, height;
            public List<Cp1Image114> images = new List<Cp1Image114>();
        }

        private Cp1CardManifest114 BeginCp1Evidence114()
        {
            bool sample = typeof(GameApp).GetMethod("SampleCard114", BindingFlags.NonPublic | BindingFlags.Instance) != null;
            string phase = sample ? "sample" : "before";
            string requested = Environment.GetEnvironmentVariable("V114_CP1_PHASE");
            if (!string.IsNullOrEmpty(requested)) Assert.That(phase, Is.EqualTo(requested), "Runtime variant differs from the requested label.");
            string AssemblyHash(Assembly assembly)
            {
                string path=Path.Combine(Path.GetDirectoryName(Application.dataPath),"Library","ScriptAssemblies",assembly.GetName().Name+".dll");
                Assert.That(File.Exists(path), Is.True, path);
                return ExtraFileHash07(path);
            }
            var report = new Cp1CardManifest114 {
                phase=phase, utc=DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"), head=IdentityHead20X(),
                unity=Application.unityVersion, config=app.Config.configVersion, width=Screen.width, height=Screen.height,
                configHash=ExtraFileHash07(Path.Combine(Application.dataPath,"Game/Data/P0Config.json")),
                runtimeHash=AssemblyHash(typeof(GameApp).Assembly),testHash=AssemblyHash(GetType().Assembly),
                runtimeMvid=typeof(GameApp).Module.ModuleVersionId.ToString(),testsMvid=GetType().Module.ModuleVersionId.ToString()
            };
            foreach(var hash in new[]{report.configHash,report.runtimeHash,report.testHash})
                Assert.That(hash,Does.Match("^[0-9a-f]{64}$"),"Source or assembly hash missing");
            return report;
        }

        private IEnumerator CaptureCp1Evidence114(string group, string name, Cp1CardManifest114 manifest)
        {
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var shot=ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../..","artifacts/cache/v114",group,
                    manifest.phase,Screen.width+"x"+Screen.height,manifest.utc));
                Directory.CreateDirectory(dir);
                Assert.That(shot.width, Is.EqualTo(manifest.width));
                Assert.That(shot.height, Is.EqualTo(manifest.height));
                byte[] data=shot.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(dir,name+".png"), data);
                manifest.images.Add(new Cp1Image114 {name=name+".png",sha256=ExtraHash07(data)});
                File.WriteAllText(Path.Combine(dir,"manifest.json"),JsonUtility.ToJson(manifest,true));
            }
            finally { UnityEngine.Object.Destroy(shot); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CP1_Cards_AllSizesAndBothEnchantmentStates()
        {
            StartRun("114411"); app.ApplyTheme11(GameTheme.DefaultId,false);
            var manifest=BeginCp1Evidence114();
            var faceType=typeof(GameApp).GetNestedType("CardFace13",BindingFlags.NonPublic);
            var draw=typeof(GameApp).GetMethod("DrawCard13",BindingFlags.NonPublic|BindingFlags.Instance);
            bool wasClean=GameApp.CleanCapture11; GameApp.CleanCapture11=true;
            try
            {
                foreach(GameApp.CardSize13 size in Enum.GetValues(typeof(GameApp.CardSize13)))
                foreach(bool enchanted in new[]{false,true})
                {
                    var root=UiKit.Rect(W14Main,"SamePositionGallery114",0,0,1920,1080);
                    try
                    {
                        UiKit.Box(root,"Backdrop",0,0,1920,1080,UiKit.Background);
                        string caption=size==GameApp.CardSize13.Table?"桌面":size==GameApp.CardSize13.Shop?"商店":size==GameApp.CardSize13.Compact?"紧凑":"图块";
                        UiKit.Text(root,"Title",caption+(enchanted?" · 带附魔":" · 无附魔"),46,24,1000,64,28,UiKit.TextColor);
                        float w=size==GameApp.CardSize13.Tile?100:size==GameApp.CardSize13.Compact?280:size==GameApp.CardSize13.Shop?220:210;
                        float h=size==GameApp.CardSize13.Tile?104:size==GameApp.CardSize13.Compact?117:size==GameApp.CardSize13.Shop?348:244;
                        for(int i=0;i<Cp1CardIds114.Length;i++)
                        {
                            string id=Cp1CardIds114[i];
                            var face=Activator.CreateInstance(faceType,true);
                            faceType.GetField("contentId").SetValue(face,id);
                            faceType.GetField("enchantment").SetValue(face,enchanted?"slotless":"none");
                            if(size==GameApp.CardSize13.Shop)faceType.GetField("price").SetValue(face,5L);
                            else faceType.GetField("ordinal").SetValue(face,i+1);
                            float x=46+(i%6)*302f,y=118+(i/6)*430f;
                            UiKit.Text(root,"Label_"+id,id,x,y-43,136,38,22,UiKit.TextColor);
                            var card=(Button)draw.Invoke(app,new object[]{root,"Sample_"+id,x,y,w,h,face,size,null,true});
                            Assert.That(card.transform.Find("Icon_"+id),Is.Not.Null,id);
                        }
                        yield return CaptureCp1Evidence114("w4", size+(enchanted?"-enchanted":"-plain"),manifest);
                    }
                    finally { root.gameObject.SetActive(false); UnityEngine.Object.Destroy(root.gameObject); }
                }
                foreach(bool enchanted in new[]{false,true})
                for(int group=0;group<Cp1CardIds114.Length;group+=3)
                {
                    var fixture=ShopBoundaryFixture();
                    fixture.controllers.Clear();
                    foreach(string id in Cp1CardIds114.Skip(group).Take(3))
                    {
                        var item=BoundaryController(fixture,id,enchanted?"slotless":"none");
                        if(id=="C45")item.state.activeColor="blue";
                        if(id=="C56")item.state.growth=40;
                        fixture.controllers.Add(item);
                    }
                    yield return W14Load(fixture);
                    app.ApplyTheme11(GameTheme.DefaultId,false);yield return W11Settle();
                    foreach(var item in fixture.controllers)
                    {
                        string label=item.definitionId+(enchanted?"-enchanted":"-plain");
                        string owner="Controller_"+item.instanceId;
                        var tip=Button(owner).GetComponent<Art07HoverTip>();
                        Assert.That(tip,Is.Not.Null,owner);
                        tip.show();yield return new WaitForSecondsRealtime(.15f);
                        Assert.That(HasActive("ContentTooltip"),Is.True,owner);
                        yield return CaptureCp1Evidence114("w4",label+"-hover",manifest);
                        tip.hide();
                        Click(owner);yield return new WaitForSecondsRealtime(.22f);
                        Assert.That(HasActive("DetailCard"),Is.True,owner);
                        yield return CaptureCp1Evidence114("w4",label+"-detail",manifest);
                        Click("CloseDialog");yield return new WaitForSecondsRealtime(.14f);
                    }
                }
                Assert.That(manifest.images.Count,Is.EqualTo(56));
            }
            finally {GameApp.CleanCapture11=wasClean;}
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CP1_Picker_IdenticalNavigationAndThreeFaceSteps()
        {
            var fixture=ShopBoundaryFixture();yield return W14Load(fixture);
            var manifest=BeginCp1Evidence114();
            app.ApplyTheme11(GameTheme.DefaultId,false);
            var die=app.Session.State.dice.OrderBy(d=>d.createdSerial).First(d=>app.Session.LegalUpgradeFaces("U03",d.dieId).Length>=2);
            var faces=app.Session.LegalUpgradeFaces("U03",die.dieId).Take(2).ToArray();
            Click("Study");yield return W11Settle();
            // Old UI buys pair immediately. Its comparable state is the open list before any purchase.
            if(HasActive("StudyConfirm114")){Click("StudyBuypair");yield return W11Settle();}
            yield return CaptureCp1Evidence114("w5","study",manifest);
            Click("CloseDialog");Click("CustomUpgrade111");yield return W11Settle();
            if(HasActive("CustomConfirm114")){Click("CustomBuyU06");yield return W11Settle();}
            yield return CaptureCp1Evidence114("w5","custom-upgrades",manifest);
            Click("CustomBuyU03");if(HasActive("CustomConfirm114"))Click("CustomConfirm114");
            Assert.That(app.FacePickStep14,Is.EqualTo("S1"));yield return W11Settle();
            yield return CaptureCp1Evidence114("w5","face-S1",manifest);
            Click("Target_"+die.dieId);Assert.That(app.FacePickStep14,Is.EqualTo("S2"));yield return W11Settle();
            yield return CaptureCp1Evidence114("w5","face-S2",manifest);
            Click("Face_"+faces[0]);Click("AddFace14");Click("Face_"+faces[1]);
            Assert.That(app.FacePickStep14,Is.EqualTo("S3"));yield return W11Settle();
            yield return CaptureCp1Evidence114("w5","face-S3",manifest);
            Click("CancelFacePick14");
        }
    }
}
