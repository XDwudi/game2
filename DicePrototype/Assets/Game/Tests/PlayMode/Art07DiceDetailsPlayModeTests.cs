using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [UnityTest]
        public IEnumerator PLAY_V114_DiceProbabilityRows_ViewDiceShowsBothGroupings()
        {
            var fixture = NewBoundaryFixture("v114-probability-rows");
            var die = fixture.dice.Single(d => d.dieId == "D001");
            // A legal duplicated one, and no two. The grouped and physical lists must disagree.
            for (int i = 0; i < 6; i++) die.faces[i].permanentPip = i == 1 ? 1 : i + 1;
            yield return LoadBoundaryFixture(fixture);
            ResumeBoundaryFixture(); Click("StartStage"); Click("ViewDice");
            var physical = app.Session.ProbabilityUnits(die.dieId);
            int[] grouped = { physical[0]+physical[1], 0, physical[2], physical[3], physical[4], physical[5] };
            yield return W11Settle();
            CheckProbabilityRows114(die, false, grouped);
            Click("ProbabilityGroups"); yield return W11Settle();
            CheckProbabilityRows114(die, true, physical);
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DiceProbabilityRows_RetainedComparisonShowsBothGroupings()
        {
            var fixture = ShopBoundaryFixture();
            fixture.shop.offers.Clear();
            AddBoundaryOffer(fixture, "probability-plane", "die_upgrade", "U09");
            var die = fixture.dice.Single(d => d.dieId == "D001");
            for (int i = 0; i < 6; i++) die.faces[i].permanentPip = i + 1;
            yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture();
            var live = StateJson();
            var units = app.Session.ProbabilityUnits(die.dieId);
            var copy = new GameSession(app.Config, new MemorySaveStore(), app.Session.State);
            var bought = copy.Execute(new SessionCommand { kind = CommandKind.Buy, commandId = "probability-plane",
                expectedActionSequence = copy.ActionSequence, offerId = "probability-plane", targetDieId = die.dieId, targetFaceId = "F06" });
            Assert.That(bought.accepted, Is.True, bought.error);
            Assert.That(copy.State.dice.Single(d => d.dieId == die.dieId).faces[5].permanentPip, Is.EqualTo(5));
            var after = copy.ProbabilityUnits(die.dieId);
            int[] grouped = { after[0], after[1], after[2], after[3], after[4]+after[5], 0 };
            // W14 owns today's shop picker. Exercise the retained sheet comparison separately.
            var preview = typeof(GameApp).GetMethod("PreviewFacePurchase",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.That(preview, Is.Not.Null);
            preview.Invoke(app, new object[] { fixture.shop.offers.Single(), die, "F06" });
            yield return W11Settle();
            CheckProbabilityRows114(die, false, grouped, units);
            Click("ProbabilityGroups"); yield return W11Settle();
            CheckProbabilityRows114(die, true, after, units);
            Assert.That(StateJson(), Is.EqualTo(live));
        }

        private void CheckProbabilityRows114(DieInstance die, bool expanded, int[] shown, int[] prior = null)
        {
            var scroll = FindActive<UnityEngine.UI.ScrollRect>("FaceProbabilities");
            Assert.That(scroll.viewport.GetComponent<UnityEngine.UI.Mask>().isActiveAndEnabled, Is.True);
            var clip = V06ScreenRect(scroll.viewport);
            var footer = FindActive<RectTransform>(prior == null ? "DoneDiceDetail" : "ConfirmPurchase");
            Assert.That(clip.yMin, Is.GreaterThanOrEqualTo(V06ScreenRect(footer).yMax));
            float previousBottom = clip.yMax;
            for (int i = 0; i < 6; i++)
            {
                var row = i + 1;
                var track = scroll.content.Find("EmptyBar"+row).GetComponent<UnityEngine.UI.Image>();
                var bar = scroll.content.Find("ProbabilityBar"+row).GetComponent<UnityEngine.UI.Image>();
                var trackRect = V06ScreenRect(track.rectTransform);
                Assert.That(track.isActiveAndEnabled && bar.isActiveAndEnabled, Is.True);
                Assert.That(trackRect.width, Is.Positive);
                Assert.That(trackRect.height, Is.Positive);
                Assert.That(trackRect.yMin, Is.GreaterThanOrEqualTo(clip.yMin-.01f), "track "+row+" below mask");
                Assert.That(trackRect.xMin, Is.GreaterThanOrEqualTo(clip.xMin-.01f));
                Assert.That(trackRect.xMax, Is.LessThanOrEqualTo(clip.xMax+.01f));
                var barRect = V06ScreenRect(bar.rectTransform);
                Assert.That(barRect.xMin, Is.EqualTo(trackRect.xMin).Within(.01f));
                Assert.That(barRect.yMin, Is.EqualTo(trackRect.yMin).Within(.01f));
                Assert.That(barRect.height, Is.EqualTo(trackRect.height).Within(.01f));
                Assert.That(barRect.width, Is.EqualTo(trackRect.width*shown[i]/app.Config.probabilityUnits).Within(.01f));
                if (shown[i] == 0) Assert.That(bar.rectTransform.rect.width, Is.Zero);
                string percent = PlayerNumberFormat.Percent(100L * shown[i], app.Config.probabilityUnits);
                if (prior != null) percent = PlayerNumberFormat.Percent(100L * prior[i], app.Config.probabilityUnits)+" → "+percent;
                void CheckText(string name, string expected)
                {
                    var label = scroll.content.Find(name+row).GetComponent<TextMeshProUGUI>();
                    Assert.That(label.text, Is.EqualTo(expected));
                    Assert.That(label.isActiveAndEnabled && !label.canvasRenderer.cull, Is.True, name+row);
                    label.ForceMeshUpdate();
                    Assert.That(label.isTextTruncated, Is.False);
                    var glyphs = W11bGlyphRects(label);
                    Assert.That(glyphs.Count, Is.EqualTo(expected.Count(c => !char.IsWhiteSpace(c))));
                    // Reuse the established 1.5-pixel margin for TMP's padded glyph quads.
                    foreach (var glyph in glyphs)
                        Assert.That(glyph.xMin >= clip.xMin-1.5f && glyph.xMax <= clip.xMax+1.5f &&
                            glyph.yMin >= trackRect.yMax-1.5f && glyph.yMax <= previousBottom+1.5f,
                            Is.True, name+row+" "+expected+" glyph "+glyph+" outside its visible row in "+clip);
                }
                CheckText("ProbabilityLabel", expanded ? GameApp.FaceName11(die.faces[i].faceId) : row+" 点");
                CheckText("ProbabilityValue", percent);
                previousBottom = trackRect.yMin;
            }
        }

        [UnityTest]
        public IEnumerator PLAY_W16B_BlueWaveDieSheetNamesTheCommittedSourceOfColor()
        {
            var initial=NewBoundaryFixture("w16b-blue-wave");
            foreach(var f in initial.dice[0].faces){f.baseColor="red";f.texture="none";}
            initial.dice[0].faces[0].baseWeight=2;
            BoundaryItem(initial,"I10");
            yield return LoadBoundaryFixture(initial);ResumeBoundaryFixture();Click("StartStage");Click("Roll");app.SkipVisual();
            ClickDie("D001");Click("Confirm");yield return WaitForIdle();
            var item=app.Session.State.inventory.First(i=>i.contentId=="I10");
            Click("Item_"+item.instanceId);Click("Use");yield return WaitForIdle();
            var disk=File.ReadAllBytes(app.SaveLocation);string state=StateJson();
            ClickDie("D001");
            var wave=app.Config.Consumable("I10");
            Assert.That(InformationText07("ValueSourcesBody"),Does.Contain(wave.displayName+"："+wave.shortText));
            Assert.That(InformationText07("ProbabilitySourcesBody"),Is.EqualTo("骰面的权重。右边的概率已经算上。"));
            Assert.That(InformationText07("LayersBody"),Does.Contain("红色").And.Contain("蓝色"));
            Click("CloseDialog");Assert.That(StateJson(),Is.EqualTo(state));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
        }

        [UnityTest]
        public IEnumerator PLAY_Art07_DiceNetSeparatesPermanentRemoteAndEffectiveAndKeepsZeroProbabilityEmpty()
        {
            var fixture=NewBoundaryFixture("art07-dice-net");
            fixture.controllers.Add(BoundaryController(fixture,"C12"));BoundaryItem(fixture,"I03");
            foreach(var face in fixture.dice[0].faces){face.permanentPip=1;face.baseColor="blue";}
            yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();Click("StartStage");
            Click("ViewDice");
            Assert.That(FindActive<TextMeshProUGUI>("LayersBody").text,Is.EqualTo("还没掷"));
            Click("CloseDialog");
            OpenRemoteItem();ChooseRemoteTargets();Click("RemotePipD001_3");Click("RemoteConfirm");app.SkipVisual();
            Click("ViewDice");
            Assert.That(FindActive<TextMeshProUGUI>("LayersBody").text,Is.EqualTo("骰面原本 1 点蓝色 · 这次掷出 3 点蓝色"));
            Assert.That(FindActive<TextMeshProUGUI>("ValueSourcesBody").text,Does.Contain("遥控骰子指定了点数"));
            Click("CloseDialog");
            ClickDie("D001");Click("Confirm");yield return WaitForIdle();string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
            ClickDie("D001");
            var dialog=FindActive<RectTransform>("Dialog");
            Assert.That(dialog.anchoredPosition,Is.EqualTo(new Vector2(208,-96)));
            Assert.That(dialog.sizeDelta,Is.EqualTo(new Vector2(1504,888)));
            // Six pip tiles in physical order turn the real die; this fixture gives every face one blue pip.
            string[] ids={"F01","F02","F03","F04","F05","F06"};
            for(int i=0;i<ids.Length;i++)
            {
                var face=FindActive<RectTransform>("Face_"+ids[i]);
                Assert.That(face.sizeDelta,Is.EqualTo(new Vector2(64,64)));
                Assert.That(face.anchoredPosition,Is.EqualTo(new Vector2(i*96,0)),"Face button order: "+ids[i]);
                Assert.That(face.Cast<Transform>().Count(t=>t.name.StartsWith("Pip")&&t.gameObject.activeSelf),Is.EqualTo(1));
            }
            Assert.That(app.canvas.GetComponentsInChildren<RectTransform>(false).Any(r=>r.name=="ExampleFace"||r.name=="Die119"),Is.False,"The dice sheet must not draw flat face tiles.");
            string layers=FindActive<TextMeshProUGUI>("LayersBody").text;
            // v1.1 (W09, TX-02): colours without the English initials R/B.
            Assert.That(layers,Is.EqualTo("骰面原本 1 点蓝色 · 这次掷出 3 点蓝色 · 计分按 4 点蓝色"));
            Assert.That(FindActive<TextMeshProUGUI>("ValueSourcesBody").text,Does.Contain("遥控骰子指定了点数（骰面本身不变）"));
            var current=app.Session.State.hand.currentResults.Single(r=>r.dieId=="D001");
            Assert.That(FindActive<Transform>("Face_"+current.currentFaceId).Find("CurrentFace").gameObject.activeSelf,Is.True);
            Assert.That(FindActive<RectTransform>("ProbabilityBar2").rect.width,Is.Zero,"A truly impossible permanent number has an empty bar.");
            Assert.That(FindActive<TextMeshProUGUI>("ProbabilityValue2").text,Is.EqualTo("0%"));
            Click("Face_F05");
            Assert.That(FindActive<Transform>("Face_F05").Find("Selected14").gameObject.activeSelf,Is.True);
            // The real die turns to the chosen face (instantly under reduced motion, otherwise within 0.18 s).
            double turnDeadline=Time.realtimeSinceStartupAsDouble+2;while(app.SheetTurning073&&Time.realtimeSinceStartupAsDouble<turnDeadline)yield return null;
            Assert.That(app.SheetFacingFace073,Is.EqualTo(4),"Face 5 must look at the player after its button is pressed.");
            Assert.That(FindActive<TextMeshProUGUI>("FacingFace073").text,Does.StartWith("第 5 面"));
            var rotate=FindActive<DiePointer>("RotatePreview");
            ExecuteEvents.Execute(rotate.gameObject,new PointerEventData(EventSystem.current){delta=new Vector2(80,40)},ExecuteEvents.dragHandler);
            Click("ProbabilityGroups");Click("CloseDialog");
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            Assert.That(HasActive("Die_D001"),Is.True,"Closing the preview must restore the real board.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator PLAY_Art07_AbandonUnsavedRollRestoresCheckpointWithoutReplayingOrReplacingCandidate()
        {
            StartRun("70707");Click("StartStage");
            string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);long sequence=app.Session.State.actionSequence;
            UnityEngine.Events.UnityEvent abandonedButton;
            using(var locked=new FileStream(app.SaveLocation,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                Click("Roll");Assert.That(app.Session.HasPendingSave,Is.True);Assert.That(app.IsBusy,Is.False);
                Assert.That(StateJson(),Is.EqualTo(before));
                Assert.That(FindActive<TextMeshProUGUI>("DialogTitle").text,Is.EqualTo("本次结果尚未保存"));
                abandonedButton=Button("AbandonPendingSave").onClick;Click("AbandonPendingSave");
                Assert.That(app.Session.HasPendingSave,Is.False);Assert.That(StateJson(),Is.EqualTo(before));
                Assert.That(HasActive("Dialog"),Is.False);Assert.That(Button("Roll").interactable,Is.True);
                CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            }
            abandonedButton.Invoke();Assert.That(StateJson(),Is.EqualTo(before));
            Click("Roll");Assert.That(app.Session.State.actionSequence,Is.EqualTo(sequence+1));
            Assert.That(app.Session.HasPendingSave,Is.False);app.SkipVisual();
            Assert.That(JsonUtility.ToJson(new AtomicSaveStore(app.SaveLocation,app.Config).Load()),Is.EqualTo(StateJson()));
            yield return null;
        }
    }
}
