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
        private void SettlementField07(string name,object value)=>typeof(GameApp).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(app,value);
        private void SettlementTick07(float delta)=>typeof(GameApp).GetMethod("TickSettlementReveal07",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(app,new object[]{delta});
        private void PrepareRealSettlement07(int font,bool fastMode=false,bool reduce=false,bool instantMode=false)
        {
            SettlementField07("fast",fastMode);SettlementField07("reduced",reduce);SettlementField07("instant07",instantMode);UiKit.ReducedMotion=reduce;
            var scene=InformationScene07(Art07FixtureKind.MaximumTable);scene.target="1";scene.remainingSubmissions=3;
            ApplyInformationScene07(scene);Click("Submit");app.SkipVisual();
            Assert.That(app.table.IsTransitioning,Is.False,"Skip must finish the post-submit return to the pool before EndStage is clickable.");
            Click("EndStage");
            Assert.That(app.Session.State.phase,Is.EqualTo("StageSettlement"));
        }
        private void AssertSettlementInk07(TextMeshProUGUI text,Rect area)
        {
            text.ForceMeshUpdate();Assert.That(text.textInfo.characterCount,Is.GreaterThan(0),text.name);
            foreach(var character in text.textInfo.characterInfo.Take(text.textInfo.characterCount))
            {
                if(char.IsWhiteSpace(character.character)||character.character=='\n')continue;
                Assert.That(character.isVisible,Is.True,text.name+" missing visible glyph "+character.character);
                var lo=RectTransformUtility.WorldToScreenPoint(null,text.transform.TransformPoint(character.bottomLeft));
                var hi=RectTransformUtility.WorldToScreenPoint(null,text.transform.TransformPoint(character.topRight));
                Assert.That(lo.x,Is.GreaterThanOrEqualTo(area.xMin-1),text.name);Assert.That(lo.y,Is.GreaterThanOrEqualTo(area.yMin-1),text.name);
                Assert.That(hi.x,Is.LessThanOrEqualTo(area.xMax+1),text.name);Assert.That(hi.y,Is.LessThanOrEqualTo(area.yMax+1),text.name);
            }
        }
        [UnityTest] public IEnumerator PLAY_ART07_SETTLE_PaperCashStaggerPauseRedrawSkipAndFontsUseOneCommittedReceipt()
        {
            StartRun("70905");bool enabled=app.enabled;app.enabled=false;
            try
            {
                foreach(int font in new[]{100})
                {
                    PrepareRealSettlement07(font);var motion=app.GetComponent<Art07SettlementReveal>();Assert.That(motion,Is.Not.Null);Assert.That(motion.IsPlaying,Is.True);
                    string state=StateJson();var disk=File.ReadAllBytes(app.SaveLocation);int begins=motion.Begins;
                    var paper=FindActive<RectTransform>("Rewards");Assert.That(paper.sizeDelta,Is.EqualTo(font>=125?new Vector2(1120,780):new Vector2(880,620)));
                    Assert.That(FindActive<UnityEngine.UI.Image>("SettlementScrim07").color.a,Is.EqualTo(.35f).Within(.001));
                    var rows=new[]{"SettlementBaseReward","SettlementUnusedReward","SettlementInterest"}.Select(FindActive<TextMeshProUGUI>).ToArray();
                    Assert.That(rows.All(t=>t.GetComponentInParent<CanvasGroup>().alpha==0),Is.True);
                    yield return app.StartCoroutine(CaptureEdge07("settlement-font"+font+"-ms000"));
                    SettlementTick07(.18f);Assert.That(paper.localScale,Is.EqualTo(Vector3.one));
                    yield return app.StartCoroutine(CaptureEdge07("settlement-font"+font+"-ms180"));
                    SettlementTick07(.05f);Assert.That(rows[0].GetComponentInParent<CanvasGroup>().alpha,Is.EqualTo(.5f).Within(.01));Assert.That(rows[1].GetComponentInParent<CanvasGroup>().alpha,Is.Zero);
                    app.Refresh();Assert.That(motion.Begins,Is.EqualTo(begins));Assert.That(motion.Elapsed,Is.EqualTo(.23f).Within(.001));
                    Click("Pause");SettlementTick07(.5f);Assert.That(motion.Elapsed,Is.EqualTo(.23f).Within(.001));Click("Resume");
                    foreach(float mark in new[]{.28f,.38f,.48f,.60f,.74f})
                    {
                        SettlementTick07(mark-motion.Elapsed);Assert.That(motion.ActiveCoinCount,Is.InRange(0,5));
                        yield return app.StartCoroutine(CaptureEdge07("settlement-font"+font+"-ms"+Mathf.RoundToInt(mark*1000).ToString("D3")));
                        Assert.That(StateJson(),Is.EqualTo(state));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
                    }
                    Assert.That(motion.IsPlaying,Is.False);Assert.That(motion.ActiveCoinCount,Is.Zero);
                    foreach(var row in rows)AssertSettlementInk07(row,V06ScreenRect((RectTransform)row.transform.parent));
                    AssertSettlementInk07(FindActive<TextMeshProUGUI>("Cleared"),V06ScreenRect(paper));
                    app.Refresh();Assert.That(motion.Begins,Is.EqualTo(begins));Assert.That(motion.IsPlaying,Is.False);
                    long gold=app.Session.State.gold;int receiptCount=app.Session.State.processedReceipts.Count;Click("SettlementContinue");
                    Assert.That(app.Session.State.gold,Is.EqualTo(gold));Assert.That(app.Session.State.processedReceipts.Count,Is.EqualTo(receiptCount+1));
                }
                PrepareRealSettlement07(100);var current=app.GetComponent<Art07SettlementReveal>();string accepted=StateJson();var bytes=File.ReadAllBytes(app.SaveLocation);
                ExecuteEvents.Execute(FindActive<RectTransform>("SettlementScrim07").gameObject,new PointerEventData(EventSystem.current),ExecuteEvents.pointerClickHandler);
                Assert.That(current.IsPlaying,Is.False);Assert.That(StateJson(),Is.EqualTo(accepted));CollectionAssert.AreEqual(bytes,File.ReadAllBytes(app.SaveLocation));
                PrepareRealSettlement07(100);Click("SkipSettlementReveal07");Assert.That(current.IsPlaying,Is.False);
                PrepareRealSettlement07(100);current.SendMessage("OnApplicationFocus",false);Assert.That(current.IsPlaying,Is.False);Assert.That(current.ActiveCoinCount,Is.Zero);
                PrepareRealSettlement07(100);Click("Pause");SettlementField07("reduced",true);SettlementTick07(.016f);
                Assert.That(current.IsPlaying,Is.False,"Changing reduced motion while paused must finish existing travel without losing the committed result.");Click("Resume");
            }
            finally{app.enabled=enabled;UiKit.ReducedMotion=false;}
        }
        [UnityTest] public IEnumerator PLAY_ART07_SETTLE_FastReducedInstantAndReopenNeverRewardOrReplay()
        {
            StartRun("70906");bool enabled=app.enabled;app.enabled=false;
            try
            {
                foreach(string mode in new[]{"Fast","Reduced","Instant"})
                {
                    PrepareRealSettlement07(100,mode=="Fast",mode=="Reduced",mode=="Instant");var motion=app.GetComponent<Art07SettlementReveal>();
                    string state=StateJson();var disk=File.ReadAllBytes(app.SaveLocation);
                    if(mode=="Fast"){Assert.That(motion.Duration,Is.LessThanOrEqualTo(.8f));SettlementTick07(.37f);}
                    else if(mode=="Reduced")
                    {
                        Assert.That(FindActive<RectTransform>("Rewards").localScale,Is.EqualTo(Vector3.one));SettlementTick07(.06f);Assert.That(motion.ActiveCoinCount,Is.Zero);
                        yield return app.StartCoroutine(CaptureEdge07("settlement-reduced-font100-ms060"));SettlementTick07(.06f);
                    }
                    Assert.That(motion.IsPlaying,Is.False);Assert.That(motion.ActiveCoinCount,Is.Zero);
                    yield return app.StartCoroutine(CaptureEdge07("settlement-"+mode.ToLowerInvariant()+"-font100-final"));
                    int begins=motion.Begins;Click("Pause");Click("MainMenu");
                    Assert.That(app.ResumeDebugWorkspace(),Is.True);if(HasActive("RunDebugScene"))Click("RunDebugScene");else Click("CloseDialog");
                    Assert.That(motion.IsPlaying,Is.False);Assert.That(motion.Begins,Is.EqualTo(begins));
                    Assert.That(StateJson(),Is.EqualTo(state));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
                }
            }
            finally{app.enabled=enabled;UiKit.ReducedMotion=false;}
        }
        // v1.1 (DEV_PLAN 4.5, tasks W03 + W09): replaces PLAY_ART07_LEGACY_ExactVersionReadOnlyDetailsAndNewRunCancellationKeepOldBytes.
        // The old-version explanation, its "旧版本存档" menu state and "保留备份并开始新局" no longer exist by the user's decision
        // (2026-11-16 item 5): an incompatible save is deleted at startup without a reminder. What the old test protected and
        // still applies is kept here: nothing is loaded from the old file, the run starts only after the seed dialog is
        // confirmed, cancelling that dialog writes nothing, and the menu text renders completely at every text scale.
        // The deletion itself is implemented by AtomicSaveStore (W03); this test checks it end to end.
        // V1.1.7 (S2, F8, decision D8): one closable line on the menu's paper says that the run was removed; there is still no
        // page, no toast and no copy. The menu without a save is checked after that line is closed.
        [UnityTest] public IEnumerator PLAY_V11_OLDSAVE_IncompatibleSaveIsRemovedWithoutReminderAndMenuShowsNoSave()
        {
            string file=app.SaveLocation;byte[] old=System.Text.Encoding.UTF8.GetBytes("{\"schema\":3,\"config\":\"p0.5.0\",\"payload\":\"{}\",\"sha256\":\"legacy-fixture\"}");
            string archive=file+".legacy-schema3-0123456789abcdef";
            File.WriteAllBytes(file,old);File.WriteAllBytes(file+".backup",old);File.WriteAllBytes(archive,old);
            yield return LoadBootstrap();
            Assert.That(app.Session.State,Is.Null,"Nothing is restored from an incompatible save.");
            Assert.That(HasActive("Dialog")||HasActive("LoadIssueDetails07")||HasActive("LegacyNewRun07"),Is.False,"No old-save reminder or explanation.");
            string notice=(string)typeof(GameApp).GetProperty("notice",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(app);
            Assert.That(notice,Is.Null.Or.Empty,"No toast about the old save.");
            Assert.That(HasActive("VersionNotice117"),Is.True);Click("DismissVersionNotice117");Assert.That(HasActive("VersionNotice117"),Is.False);
            Assert.That(File.Exists(file)||File.Exists(file+".backup")||File.Exists(archive),Is.False,"The incompatible active save, its backup and the earlier archive copy are deleted at startup.");
            Assert.That(Directory.GetFiles(saveDirectory,"*.legacy-schema*"),Is.Empty);
            Assert.That(HasActive("ContinueRun"),Is.False);Assert.That(InformationButton07("NewRun"),Is.EqualTo("开始新的一局"));
            Assert.That(InformationText07("SavedSeed"),Is.EqualTo("暂无存档 · 开始你的第一局"));
            foreach(int font in new[]{100})
            {
                app.Refresh();Canvas.ForceUpdateCanvases();
                AssertSettlementInk07(FindActive<TextMeshProUGUI>("SavedSeed"),V06ScreenRect(FindActive<RectTransform>("MenuPanel")));
                AssertSettlementInk07(Button("NewRun").GetComponentInChildren<TextMeshProUGUI>(),V06ScreenRect((RectTransform)Button("NewRun").transform));
                yield return app.StartCoroutine(CaptureEdge07("old-save-removed-menu-font"+font));
            }
            Click("NewRun");FindActive<TMP_InputField>("SeedInput").text="123";Click("CloseDialog");
            Assert.That(app.Session.State,Is.Null);Assert.That(File.Exists(file),Is.False,"Cancelling the seed dialog writes nothing.");
            Click("NewRun");FindActive<TMP_InputField>("SeedInput").text="123";Click("StartNew");
            Assert.That(app.Session.State,Is.Not.Null);Assert.That(app.Session.State.seed,Is.EqualTo(123u));Assert.That(File.Exists(file),Is.True);
        }
    }
}
