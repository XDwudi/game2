using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private void MeasureFirstHint16(string theme, int scale, string page, List<string> report, List<string> errors)
        {
            var label = FindActive<TextMeshProUGUI>("ActionReason");
            var frame = FindActive<Image>("ActionReasonUnderlay");
            var measured = HintLines20Xb(label, frame);
            // SC-12 uses distances to the theme sprite's inner frame in design units.
            float minimum = 0;

            string sample = System.FormattableString.Invariant(
                $"SC-12 {theme} {scale}% {page} lines={measured.lines} left={measured.left:F3} right={measured.right:F3} top={measured.top:F3} bottom={measured.lastLineBottom:F3} minimum={minimum:F1}");
            report.Add(sample);
            if (measured.lastLineBottom == float.MaxValue || !measured.inside || measured.lastLineBottom < minimum)
                errors.Add(sample + " " + label.text.Replace('\n', ' '));
        }

        // Run these tests at actual 1920x1080 and 1280x720 Game View sizes. V1.1.8 (C): the guide shades the page but for what a
        // step is about, says one sentence in a bubble, and a hand shows the move (until p1.1.7: a paper with a title and an arrow).
        [UnityTest]
        public IEnumerator PLAY_ART07_GuideLayoutAllFourActionsAvoidActualDiceAndHudAndPointAtLiveTargets()
        {
            PlayerPrefs.SetInt("art07.guideSeen",0);
            yield return LoadBootstrap();StartRun("70783");Click("StartStage");
            for(int step=GameApp.GuideTarget118;step<=GameApp.GuideReroll118;step++)
            {
                yield return new WaitForSecondsRealtime(.45f);
                Assert.That(app.GuideStep118,Is.EqualTo(step));
                string[] target=step==GameApp.GuideTarget118?new[]{"StageScoreFrame"}:step==GameApp.GuidePick118?new[]{"SubmitRail"}:new[]{"Roll"};
                GuideCheckLayout118(target);
                var bubble=FindActive<RectTransform>("FirstRunGuide");string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
                app.Refresh();yield return null;
                Assert.That(FindActive<RectTransform>("FirstRunGuide").localScale,Is.EqualTo(Vector3.one),"A redraw must not replay the entrance.");
                Assert.That(app.GuideLayer118.GetComponent<CanvasGroup>().alpha,Is.EqualTo(1).Within(.001));
                Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
                yield return CaptureEdge07("S19-guide-v118-"+(step+1));
                if(step==GameApp.GuideTarget118)Click("GuideNext118");
                else if(step==GameApp.GuideRoll118){Click("Roll");app.SkipVisual();yield return WaitForIdle();}
                else if(step==GameApp.GuidePick118)yield return GuideFollowPick118();
            }
            string closeState=StateJson();byte[] closeDisk=File.ReadAllBytes(app.SaveLocation);
            Click("DismissGuide");Assert.That(app.GuideStep118,Is.EqualTo(-1));Assert.That(PlayerPrefs.GetInt("art07.guideSeen"),Is.EqualTo(1));
            var layer=app.GuideLayer118.GetComponent<CanvasGroup>();yield return null;Assert.That(layer.blocksRaycasts,Is.False,"The shade lets go of the page at once.");
            Assert.That(Button("Submit").interactable,Is.True);
            yield return new WaitForSecondsRealtime(.3f);Assert.That(HasActive("FirstRunGuide")||HasActive("GuideHand118")||HasActive("Shade118"),Is.False);
            Assert.That(StateJson(),Is.EqualTo(closeState));CollectionAssert.AreEqual(closeDisk,File.ReadAllBytes(app.SaveLocation));
        }
        /// <summary>Does what the third step asks: takes the dice it opens, one after another.</summary>
        private IEnumerator GuideFollowPick118()
        {
            for(int i=0;i<8&&app.GuideStep118==GameApp.GuidePick118;i++)
            {
                var free=app.Session.State.hand.currentResults.Where(r=>!app.Session.PendingIds.Contains(r.dieId)).ToArray();var kept=app.Session.State.hand.currentResults.FirstOrDefault(r=>app.Session.PendingIds.Contains(r.dieId));
                int pip=kept?.currentPip??free.GroupBy(r=>r.currentPip).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Key).First().Key;
                ClickDie(free.First(r=>r.currentPip==pip).dieId);yield return WaitForIdle();yield return new WaitForSecondsRealtime(.35f);
            }
        }

        [UnityTest]
        public IEnumerator PLAY_ART07_GuideLayoutShopPaperLeavesPricesAndTabsVisibleAtStandardSize()
        {
            yield return GuideShop118("art07-guide-layout-shop");
            string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
            GuideCheckLayout118(GuideCard118(),"BuildRow");
            yield return CaptureEdge07("S19-guide-v118-shop");
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
        }
        /// <summary>A formal run of dice that all show 6, played through its first stage with the guide on, on its first shop.</summary>
        private IEnumerator GuideShop118(string id)
        {
            PlayerPrefs.SetInt("art07.guideSeen",0);
            var fixture=NewBoundaryFixture(id);fixture.isDebug=false;fixture.debugWorkspace=false;
            foreach(var die in fixture.dice)foreach(var face in die.faces){face.permanentPip=6;face.baseColor="blue";}
            new AtomicSaveStore(app.SaveLocation,app.Config,SaveSlotPolicy.Normal).Save(fixture);
            yield return LoadBootstrap();Click("ContinueRun");Click("StartStage");Click("Roll");app.SkipVisual();yield return WaitForIdle();
            foreach(var die in app.Session.State.dice)ClickDie(die.dieId);
            Click("Confirm");yield return WaitForIdle();Click("Submit");app.SkipVisual();Assert.That(app.Session.CanEndStage,Is.True);
            Click("EndStage");Click("SettlementContinue");yield return Art073Settle(1.2f);
            Assert.That(app.Session.State.phase,Is.EqualTo("Shop"));Assert.That(app.GuideStep118,Is.EqualTo(GameApp.GuideBuy118));
        }
        /// <summary>The card of the shelf the last step opens; it can be bought.</summary>
        private string GuideCard118()
        {
            var lit=GuideRings118();
            var cards=app.Session.State.shop.offers.Where(o=>o.category=="controller"&&string.IsNullOrEmpty(o.groupId)&&lit.Any(r=>r.Contains(GuideCheckScreenRect07(FindActive<RectTransform>("Offer_"+o.offerId)).center))).ToArray();
            Assert.That(cards.Length,Is.EqualTo(1),"The last step opens one card of the shelf.");Assert.That(app.Session.PurchaseError(cards[0].offerId),Is.Null,"It can be bought now.");
            return "Offer_"+cards[0].offerId;
        }

        [UnityTest]
        public IEnumerator PLAY_ART07_GuideLayoutManualReopenAtMaximumCapacityKeepsCompleteInlineHelpAndClose()
        {
            PlayerPrefs.SetInt("art07.guideSeen",1);
            var fixture=NewBoundaryFixture("art07-guide-max");fixture.isDebug=false;fixture.debugWorkspace=false;fixture.consumableSlots=5;
            while(fixture.dice.Count<8)fixture.dice.Add(DiceFactory.CreateStandard(app.Config,fixture.dice.Count+1));
            fixture.nextDieSerial=9;
            string[] ids={"C01","C02","C03","C06","C21","C22","C27","C28","C34","C35"};
            for(int i=0;i<ids.Length;i++)fixture.controllers.Add(BoundaryController(fixture,ids[i],i<4?"none":"slotless"));
            string first=BoundaryItem(fixture,"I02"),second=BoundaryItem(fixture,"I02");
            BoundaryItem(fixture,"I01");BoundaryItem(fixture,"I04");BoundaryItem(fixture,"I05");
            new AtomicSaveStore(app.SaveLocation,app.Config,SaveSlotPolicy.Normal).Save(fixture);
            yield return LoadBootstrap();Click("ContinueRun");Click("StartStage");
            Assert.That(app.Send(new SessionCommand{kind=CommandKind.UseItem,itemInstanceId=first}).accepted,Is.True);
            Assert.That(app.Send(new SessionCommand{kind=CommandKind.UseItem,itemInstanceId=second}).accepted,Is.True);
            Assert.That(app.Session.State.dice.Count,Is.EqualTo(10));Assert.That(app.Session.State.controllers.Count,Is.EqualTo(10));yield return Art073Settle(.5f);
            string before=StateJson();byte[] disk=File.ReadAllBytes(app.SaveLocation);
            Dictionary<string,Vector2> Places()=>app.canvas.GetComponentsInChildren<RectTransform>(false).Where(r=>r.name.StartsWith("Controller_")||r.name.StartsWith("Item_")||r.name.StartsWith("ItemEmpty")||r.name=="ItemsTitle"||r.name=="StageCard11").ToDictionary(r=>r.name,r=>r.anchoredPosition);
            var originalPositions=Places();
            Click("Handbook");Click("ReviewGuide");yield return new WaitForSecondsRealtime(.45f);
            Assert.That(app.GuideStep118,Is.EqualTo(GameApp.GuideTarget118));Assert.That(FindActive<TextMeshProUGUI>("GuideBody").text,Does.StartWith("打到 "));
            GuideCheckLayout118("StageScoreFrame");
            // V1.1.8: the guide lies over the page; the page itself keeps its layout.
            Assert.That(Places(),Is.EqualTo(originalPositions));
            typeof(GameApp).GetProperty("notice",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(app,"存档已读取");
            app.Refresh();yield return null;
            Assert.That(HasActive("Toast"),Is.False,"A later status toast cannot paint over the guide.");
            yield return CaptureEdge07("S19-guide-v118-full");
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
            Click("DismissGuide");Assert.That(app.GuideStep118,Is.EqualTo(-1));Assert.That(Button("Roll").interactable,Is.True);
            yield return new WaitForSecondsRealtime(.3f);Assert.That(Places(),Is.EqualTo(originalPositions));
            Assert.That(StateJson(),Is.EqualTo(before));CollectionAssert.AreEqual(disk,File.ReadAllBytes(app.SaveLocation));
        }

        private Rect[] GuideRings118()=>app.GuideLayer118.GetComponentsInChildren<RectTransform>(false).Where(r=>r.name.StartsWith("GuideRing118_",System.StringComparison.Ordinal)).Select(GuideCheckScreenRect07).ToArray();
        /// <summary>The open step: its bubble is on the screen with whole words and controls of 40 pixels, it covers neither what the step
        /// opens nor the hand nor a die that is open, every named target is open, and nothing drawn over the page but the controls and
        /// the shade takes a click.</summary>
        private void GuideCheckLayout118(params string[] targets)
        {
            Canvas.ForceUpdateCanvases();var paper=FindActive<RectTransform>("FirstRunGuide");Rect card=GuideCheckScreenRect07(paper);float unit=app.canvas.scaleFactor;
            Assert.That(card.xMin,Is.GreaterThanOrEqualTo(Screen.safeArea.xMin));Assert.That(card.xMax,Is.LessThanOrEqualTo(Screen.safeArea.xMax));
            Assert.That(card.yMin,Is.GreaterThanOrEqualTo(Screen.safeArea.yMin));Assert.That(card.yMax,Is.LessThanOrEqualTo(Screen.safeArea.yMax));
            var errors=new List<string>();WholeTexts117(paper,"guide",errors);Assert.That(errors,Is.Empty,string.Join("\n",errors));
            var body=FindActive<TextMeshProUGUI>("GuideBody");Assert.That(body.textInfo.lineCount,Is.InRange(1,2),body.text);
            foreach(var line in body.text.Split('\n'))Assert.That(line.Length,Is.LessThanOrEqualTo(28),line);
            foreach(var button in paper.GetComponentsInChildren<Button>(false))
            {
                Rect hit=GuideCheckScreenRect07((RectTransform)button.transform);
                Assert.That(hit.width,Is.GreaterThanOrEqualTo(39.9f),button.name);Assert.That(hit.height,Is.GreaterThanOrEqualTo(39.9f),button.name);
                Assert.That(GuideCheckScreenRect07(body.rectTransform).Overlaps(hit),Is.False,button.name+" lies over the words");
            }
            var rings=GuideRings118();Assert.That(rings,Is.Not.Empty);
            foreach(var ring in rings)Assert.That(card.Overlaps(ring),Is.False,"The bubble covers what the step is about.");
            foreach(string name in targets)
            {
                var rect=name=="BuildRow"?GuideDesign118(1920*.12f,1010):name=="SubmitRail"?GuideCheckScreenRect07(FindActive<RectTransform>("Slot0")).center:GuideCheckScreenRect07(FindActive<RectTransform>(name)).center;
                Assert.That(rings.Any(r=>r.Contains(rect)),Is.True,name+" is not open");
            }
            foreach(var die in app.Session.State.dice)
            {
                var orientation=app.table.GetFaceOrientation(die.dieId);if(orientation==null||!orientation.gameObject.activeInHierarchy)continue;
                foreach(var renderer in orientation.GetComponentsInChildren<Renderer>(false))
                {
                    if(!renderer.enabled)continue;var at=GuideCheckRendererRect07(renderer);
                    if(rings.Any(r=>r.Contains(at.center)))Assert.That(card.Overlaps(at),Is.False,"The bubble covers an open die "+die.dieId);
                }
            }
            if(HasActive("GuideHand118"))
            {
                var hand=FindActive<RectTransform>("GuideHand118");Assert.That(hand.GetComponentsInChildren<Graphic>(false).All(g=>!g.raycastTarget),Is.True,"The hand takes no click.");
                Assert.That(card.Overlaps(GuideCheckScreenRect07(hand)),Is.False,"The bubble and the hand are apart.");
            }
        }
        private Vector2 GuideDesign118(float x,float y)
        {
            var r=((RectTransform)app.GuideLayer118).rect;return RectTransformUtility.WorldToScreenPoint(null,app.GuideLayer118.TransformPoint(new Vector3(r.xMin+x,r.yMax-y,0)));
        }
        private static Rect GuideCheckScreenRect07(RectTransform transform)
        {
            var corners=new Vector3[4];transform.GetWorldCorners(corners);
            Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);
            foreach(var corner in corners){var p=RectTransformUtility.WorldToScreenPoint(null,corner);min=Vector2.Min(min,p);max=Vector2.Max(max,p);}
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        private Rect GuideCheckRendererRect07(Renderer renderer)
        {
            Bounds bounds=renderer.bounds;Vector2 min=new Vector2(float.MaxValue,float.MaxValue),max=new Vector2(float.MinValue,float.MinValue);
            for(int i=0;i<8;i++)
            {
                var p=app.table.viewCamera.WorldToScreenPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                min=Vector2.Min(min,p);max=Vector2.Max(max,p);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
    }
}
