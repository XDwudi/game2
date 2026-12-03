using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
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
        private IEnumerator PickerShot114(string label)
        {
            yield return new WaitForSecondsRealtime(.25f);
            yield return new WaitForEndOfFrame();
            string dir=Path.Combine(Application.dataPath,ReviewFolder114("../../artifacts/cache/v114/w5"),Screen.width+"x"+Screen.height);
            Directory.CreateDirectory(dir);
            var image=ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(Path.Combine(dir,label+".png"),image.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK_SwissPickerPaperKeepsCompleteBackgroundWords()
        {
            yield return W14Load(W14ShopFixture(false));
            string prior = app.ThemeId11;
            try
            {
                app.ApplyTheme11("swiss");
                string folder = Path.Combine(ResolutionDir114, "picker-background", ReviewHead114(),
                    Screen.width+"x"+Screen.height, DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
                Directory.CreateDirectory(folder);
                IEnumerator Observe(string stage, bool pickerOpen)
                {
                    yield return W11Settle();
                    var shelf = W14Main.Find("ShopProducts");
                    var title = shelf.Find("Product_OFFER_00007/Name").GetComponent<TextMeshProUGUI>();
                    var heading = shelf.Find("ProductsTitle14").GetComponent<TextMeshProUGUI>();
                    Assert.That(title.text, Is.EqualTo("三条带一对"));
                    Assert.That(heading.text, Is.EqualTo("升级与服务"));
                    var frame = new ResolutionFrame114 { page=stage, theme=app.ThemeId11, width=Screen.width, height=Screen.height };
                    var capture = IsolateText114(new[]{title,heading}, app.canvas.transform, frame, folder);
#if UNITY_EDITOR
                    // The product row sways while the section heading stays still. Compare the three
                    // frames at the row's current pose, then return its motion to the prior state.
                    var motion = title.GetComponentInParent<Art07ButtonMotion>();
                    Assert.That(motion, Is.Not.Null, stage);
                    bool wasHeld = motion.HoldRenderedPoseForInk;
                    try
                    {
                        motion.HoldRenderedPoseForInk = true;
                        yield return capture;
                    }
                    finally { motion.HoldRenderedPoseForInk = wasHeld; }
#else
                    yield return capture;
#endif
                    File.WriteAllText(Path.Combine(folder,stage+".json"), JsonUtility.ToJson(frame,true));
                    Assert.That(frame.issues, Is.Empty, stage+" "+string.Join("; ",frame.issues));
                    foreach (var label in new[]{title,heading})
                    {
                        var own = frame.textAttribution.Single(t => t.path == ScenePath114(label.transform));
                        Assert.That(own.changedWhileRestored, Is.Zero, stage+" "+own.path);
                        Assert.That(own.truncated, Is.False, stage+" "+own.path);
                        Assert.That(own.characters.Count, Is.EqualTo(label.text.Length));
                        if (label==title && pickerOpen)
                            Assert.That(own.characters.All(c=>c.inkPixels==0), Is.True, stage+" has a cut-off background name");
                        else
                        {
                            Assert.That(own.characters.All(c=>c.inkPixels>0), Is.True, stage+" lost "+own.path);
                            Assert.That(frame.glyphs.Single(t=>t.path==own.path).inkHeight, Is.GreaterThanOrEqualTo(13), stage);
                        }
                    }
                }

                yield return Observe("shop",false);
                long sequence=app.Session.ActionSequence;
                Click("Study");yield return Observe("study",true);
                Click("StudyBuypair");
                Assert.That(Button("StudyConfirm114").interactable, Is.True);
                app.Refresh();yield return Observe("study-redrawn",true);
                Click("CloseDialog");yield return Observe("study-closed",false);
                Click("CustomUpgrade111");
                yield return Observe("custom",true);
                Click("CustomBuyU06");
                Assert.That(HasActive("CustomConfirm114"), Is.True);
                yield return Observe("custom-redrawn",true);
                Click("CloseDialog");yield return Observe("custom-closed",false);
                Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence));
                int used=app.Session.State.shop.selfStudyUsed, price=app.Session.GetStudyPrice("pair");
                long gold=app.Session.State.gold;
                Click("Study");Click("StudyBuypair");Click("StudyConfirm114");yield return WaitForIdle();
                Assert.That(app.Session.State.shop.selfStudyUsed, Is.EqualTo(used+1));
                Assert.That(app.Session.State.gold, Is.EqualTo(gold-price));
                yield return Observe("purchased",false);
            }
            finally { app.ApplyTheme11(prior); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK01_StudySelectionAndQuote()
        {
            var fixture=ShopBoundaryFixture();
            yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            long gold=app.Session.State.gold, sequence=app.Session.ActionSequence;
            int used=app.Session.State.shop.selfStudyUsed, price=app.Session.GetStudyPrice("pair");
            Click("Study");Click("StudyBuypair");
            Assert.That(app.Session.State.gold,Is.EqualTo(gold));
            Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence));
            Assert.That(app.Session.State.shop.selfStudyUsed,Is.EqualTo(used));
            Assert.That(InformationText07("StudyTitle114"),Is.EqualTo(app.Config.Hand("pair").displayName));
            yield return PickerShot114("study");
            var confirmation = Button("StudyConfirm114").onClick;
            Click("StudyConfirm114");yield return WaitForIdle();
            confirmation.Invoke();
            yield return WaitForIdle();
            Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence+1));
            Assert.That(app.Session.State.gold,Is.EqualTo(gold-price));
            Assert.That(app.Session.State.shop.selfStudyUsed,Is.EqualTo(used+1));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK02_AllTenUpgradesShowPriceAndRealChange()
        {
            var fixture=ShopBoundaryFixture();
            yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            string stable=StateJson();
            Click("CustomUpgrade111");
            var options=app.Session.CustomDieUpgradeOptions(); Assert.That(options.Length,Is.EqualTo(10));
            var grid=FindActive<RectTransform>("CustomUpgradeList111");
            Assert.That(grid.GetComponentInParent<ScrollRect>(),Is.Null);
            var field=typeof(Art073DieView).GetField("die",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(var option in options)
            {
                var cell=(RectTransform)Button("CustomBuy"+option.upgradeId).transform;
                Assert.That(Art073Inside(V06ScreenRect(cell),V06ScreenRect(grid)),Is.True,option.upgradeId);
                Click(cell.name);yield return null;yield return new WaitForEndOfFrame();
                Assert.That(Button("CustomConfirm114").interactable,Is.EqualTo(option.error==null));
                Assert.That(option.hasTarget, Is.True, "The standard-die fixture must exercise " + option.upgradeId);
                var before=FindActive<Art073DieView>("Before114");
                var after=FindActive<Art073DieView>("After114");
                Assert.That(before.IsShown && after.IsShown,Is.True,option.upgradeId);
                var a=(DieInstance)field.GetValue(before);var b=(DieInstance)field.GetValue(after);
                var simulation = new GameSession(app.Config, new MemorySaveStore(), app.Session.State);
                var targets = option.maxSelectableFaces == 0 ? Array.Empty<string>() : simulation.LegalUpgradeFaces(option.upgradeId, a.dieId).Take(1).ToArray();
                var receipt = simulation.Execute(new SessionCommand {
                    commandId = "preview-check-" + option.upgradeId, expectedActionSequence = simulation.ActionSequence,
                    kind = CommandKind.CustomDieUpgrade, upgradeId = option.upgradeId, targetDieId = a.dieId, targetFaceIds = targets
                });
                Assert.That(receipt.accepted, Is.True, option.upgradeId + " " + receipt.error);
                var committed = simulation.State.dice.Single(d => d.dieId == a.dieId);
                Assert.That(b.isGlass, Is.EqualTo(committed.isGlass), option.upgradeId);
                CollectionAssert.AreEqual(committed.faces.Select(f => JsonUtility.ToJson(f)), b.faces.Select(f => JsonUtility.ToJson(f)), option.upgradeId);
                Assert.That(JsonUtility.ToJson(b),Is.Not.EqualTo(JsonUtility.ToJson(a)),option.upgradeId);
                if(option.upgradeId=="U06")
                {
                    Assert.That(b.faces.Count(f=>f.isGold),Is.EqualTo(a.faces.Count(f=>f.isGold)+1));
                    yield return PickerShot114("custom-upgrades");
                }
                if(option.upgradeId=="U05")Assert.That(b.isGlass,Is.True);
            }
            Assert.That(StateJson(),Is.EqualTo(stable));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK_U06_IllegalGoldFaceKeepsBothDiceUnchanged()
        {
            var fixture = ShopBoundaryFixture();
            var die = fixture.dice[0];
            die.faces[0].isGold = true;
            die.faces[0].baseWeight = 2;
            yield return LoadBoundaryFixture(fixture); ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            string original = StateJson();
            Assert.That(app.Session.IsUpgradeTargetLegal("U06", die.dieId, "F01"), Is.False);
            Assert.That(app.Session.IsUpgradeTargetLegal("U06", die.dieId, "F02"), Is.True);
            Click("CustomUpgrade111"); Click("CustomBuyU06"); Click("CustomConfirm114");
            Click("Target_" + die.dieId); Click("Face_F01");
            foreach (int choices in new[]{1, 2})
            {
                if (choices == 2) { Click("AddFace14"); Click("Face_F02"); }
                yield return Art073Settle();
                Assert.That(app.FacePickStep14, Is.EqualTo("S3"));
                Assert.That(Button("ConfirmPurchase").interactable, Is.False);
                var field = typeof(Art073DieView).GetField("die", BindingFlags.Instance | BindingFlags.NonPublic);
                var before = (DieInstance)field.GetValue(FindActive<Art073DieView>("FacePickDie14"));
                var after = (DieInstance)field.GetValue(FindActive<Art073DieView>("After114"));
                CollectionAssert.AreEqual(before.faces.Select(f => JsonUtility.ToJson(f)), after.faces.Select(f => JsonUtility.ToJson(f)));
                Assert.That(InformationText07("PurchasePreviewBody"), Does.Contain("保持原样"));
                Assert.That(StateJson(), Is.EqualTo(original));
            }
            Click("CancelFacePick14");
            Assert.That(StateJson(), Is.EqualTo(original));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK03_BothPickersHaveOnePrimaryAndVisibleText()
        {
            yield return LoadBoundaryFixture(ShopBoundaryFixture());ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            foreach(var entry in new[]{"Study","CustomUpgrade111"})
            {
                Click(entry);yield return new WaitForSecondsRealtime(.25f);
                Canvas.ForceUpdateCanvases();
                var panel=FindActive<RectTransform>("Dialog");
                Assert.That(panel.GetComponentsInChildren<Button>().Count(b=>b.interactable&&W11PrimaryColoured(b.targetGraphic.color)),Is.EqualTo(1),entry);
                var failures=new List<string>();var drawOrder=app.canvas.GetComponentsInChildren<Graphic>(false);
                foreach(var label in panel.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>!string.IsNullOrWhiteSpace(t.text)))
                {
                    label.ForceMeshUpdate();
                    if (label.isTextTruncated || label.isTextOverflowing)
                        failures.Add($"{entry}/{label.name} '{label.text}' overflows {label.rectTransform.rect.size}, preferred {label.preferredWidth:F1} × {label.preferredHeight:F1}");
                    var ink=W13GlyphCheck(label,entry,drawOrder,failures);
                    Assert.That(ink.Count(),Is.GreaterThan(0),entry+"/"+label.name);
                    Assert.That(ink.All(rect=>Art073Inside(rect,V06ScreenRect(panel))),Is.True,label.name);
                }
                if (entry == "CustomUpgrade111")
                {
                    foreach (var option in app.Session.CustomDieUpgradeOptions())
                    {
                        string id = option.upgradeId;
                        var seen = new List<Rect>();
                        foreach (string part in new[] { "CustomName", "CustomPrice", "CustomNote", "CustomShort" })
                        {
                            var glyphs = W11bGlyphRects(FindActive<TextMeshProUGUI>(part + id));
                            if (glyphs.Any(glyph => seen.Any(prior => prior.Overlaps(glyph))))
                                failures.Add($"{id}/{part} overlaps text in the same tile");
                            seen.AddRange(glyphs);
                        }
                    }
                }
                Assert.That(failures,Is.Empty,string.Join("\n",failures));
                Click("CloseDialog");yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_PICK04_CustomTwoFacePreviewAndCancel()
        {
            var fixture=ShopBoundaryFixture();yield return LoadBoundaryFixture(fixture);ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            string stable=StateJson();
            var die=app.ViewState.dice.OrderBy(d=>d.createdSerial).First(d=>app.Session.LegalUpgradeFaces("U03",d.dieId).Length>=2);
            var faces=app.Session.LegalUpgradeFaces("U03",die.dieId).Take(2).ToArray();
            Click("CustomUpgrade111");Click("CustomBuyU03");Click("CustomConfirm114");
            Assert.That(app.FacePickStep14,Is.EqualTo("S1"));yield return PickerShot114("face-S1");
            Click("Target_"+die.dieId);Assert.That(app.FacePickStep14,Is.EqualTo("S2"));yield return PickerShot114("face-S2");
            Click("Face_"+faces[0]);Click("AddFace14");Click("Face_"+faces[1]);
            Assert.That(app.FacePickStep14,Is.EqualTo("S3"));yield return PickerShot114("face-S3");
            Assert.That(FindActive<Art073DieView>("FacePickDie14").IsShown,Is.True);
            var rendered=FindActive<Art073DieView>("After114");Assert.That(rendered.IsShown,Is.True);
            var after=(DieInstance)typeof(Art073DieView).GetField("die",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(rendered);
            Assert.That(after.faces.Where(f=>faces.Contains(f.faceId)).All(f=>f.baseColor=="red"),Is.True);
            Click("CancelFacePick14");Assert.That(StateJson(),Is.EqualTo(stable));
        }
    }
}
