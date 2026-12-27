using System.Collections;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [UnityTest]
        public IEnumerator PLAY_V114_A12_FiveRealDiceFillTheFramedNewRunTray()
        {
            Click("NewRun");
            yield return Art073Settle(.6f);
            var frame = FindActive<RectTransform>("DiceTrayFrame");
            var img = frame.GetComponent<Image>();
            Assert.That(img.sprite, Is.EqualTo(UiKit.Template("ui_dice_tray")));
            Assert.That(img.sprite, Is.Not.Null);
            Assert.That(img.type, Is.EqualTo(Image.Type.Sliced));
            Assert.That(img.fillCenter, Is.False);
            Assert.That(img.raycastTarget, Is.False);
            Assert.That(app.Config.initialDiceCount, Is.EqualTo(5));
            Assert.That(app.table.ActiveVisualCount, Is.EqualTo(5));
            Rect tray = ExtraBounds07(frame);
            float scale = tray.height / frame.rect.height;
            Vector4 border = img.sprite.border * (scale / (img.pixelsPerUnit * img.pixelsPerUnitMultiplier));
            float margin = Mathf.Max(border.x, border.z);
            float innerHeight = tray.height - border.y - border.w;
            Assert.That(innerHeight / scale, Is.EqualTo(216).Within(.1f));
            float previousRight = tray.xMin + margin;
            for (int i = 0; i < 5; i++)
            {
                var pose = app.table.GetFaceOrientation("$static-preview:new-run-" + i);
                var points = DieWorldVertices114(pose).Select(v => app.table.viewCamera.WorldToScreenPoint(v)).ToArray();
                Rect box = Rect.MinMaxRect(points.Min(v => v.x), points.Min(v => v.y), points.Max(v => v.x), points.Max(v => v.y));
                Assert.That(box.xMin, Is.GreaterThanOrEqualTo(previousRight), "die " + i);
                Assert.That(box.xMax, Is.LessThan(tray.xMax - margin), "die " + i);
                Assert.That(box.yMin, Is.GreaterThan(tray.yMin + margin));
                Assert.That(box.yMax, Is.LessThan(tray.yMax - margin));
                Assert.That(box.height / innerHeight, Is.InRange(.53f, .65f), "projected height / inner tray height, die " + i);
                previousRight = box.xMax + 6 * scale;
            }
            SeedField117(); yield return null; yield return null; // v1.1.7 (N1-C): the seed is behind "更多选项"
            foreach (var key in new[] {"SeedInput", "RandomSeed", "MoreOptions117", "CloseDialog", "StartNew"})
            {
                var control = FindActive<RectTransform>(key);
                Assert.That(ExtraHit07(control.gameObject, ExtraBounds07(control).center), Is.True, key);
            }
            Click("RandomSeed");
            Assert.That(FindActive<TMP_InputField>("SeedInput").text, Is.Not.Empty);
            Click("CloseDialog");
            Assert.That(HasActive("StartNew"), Is.False);
        }

        [UnityTest]
        public IEnumerator PLAY_V114_T7_D5_FaceTilesMatchTheDieAndExplainTheWeightMark()
        {
            const string marker = "右下角的小三角：这一面更容易掷出";
            var fixture = NewBoundaryFixture("v114-faces");
            var die = fixture.dice[0];
            for (int i = 0; i < die.faces.Length; i++)
            {
                var face = die.faces[i];
                face.permanentPip = 6-i;
                face.baseColor = i%2==0 ? "blue" : "red";
                face.baseWeight = i==0 ? 5 : 1;
            }
            yield return LoadBoundaryFixture(fixture);
            ResumeBoundaryFixture();
            Click("StartStage");
            foreach (bool assist in new[] {false,true})
            {
                SettlementField07("colorAssist07", assist);
                Click("ViewDice");
                yield return Art073Settle();
                foreach (var face in die.faces)
                {
                    var button = Button("Face_" + face.faceId);
                    var dots = button.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith("Pip")).ToArray();
                    Assert.That(dots.Length, Is.EqualTo(face.permanentPip), face.faceId);
                    foreach (var dot in dots)
                    {
                        var image = dot.GetComponent<Image>();
                        Assert.That(image.color, Is.EqualTo(face.baseColor=="red" ? UiKit.Red : UiKit.Blue));
                        bool diamond = assist && face.baseColor=="blue";
                        Assert.That(Mathf.Abs(Mathf.DeltaAngle(dot.eulerAngles.z, diamond ? 45 : 0)), Is.LessThan(.05f));
                        Assert.That(image.sprite, Is.EqualTo(diamond ? null : UiKit.Template("ui_pip_dot")));
                    }
                }
                Click("Face_F01");
                yield return Art073Settle(.35f);
                Assert.That(app.SheetFacingFace073, Is.Zero);
                Assert.That(InformationText07("FacingFace073"), Does.Contain(marker));
                Click("Face_F02");
                yield return Art073Settle(.35f);
                Assert.That(InformationText07("FacingFace073"), Does.Not.Contain(marker));
                Click("CloseDialog");
            }
            app.ShowHandbook();
            Click("HandbookRules09");
            var lines = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false);
            Assert.That(lines.Any(t => t.name.StartsWith("Rule09Body") && t.text.Replace("\n","").Contains(marker.Replace("\n",""))), Is.True);
        }
    }
}
