using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    internal sealed class C56Journey114
    {
        public RunState table, shop, terminal;
        public CommandReceipt submission;
        public string instanceId;

        private static CommandResult Act(GameSession session, CommandKind kind, DebugScene scene = null)
        {
            var command = new SessionCommand {
                kind = kind, commandId = "growth-" + (session.ActionSequence + 1) + "-" + kind,
                expectedActionSequence = session.ActionSequence, seed = 11456, debugScene = scene
            };
            var result = session.Execute(command);
            if (!result.accepted) throw new InvalidOperationException(kind + " in " + session.State?.phase + ": " + result.error);
            return result;
        }

        public static RunState CommonStart(GameConfig cfg)
        {
            var normal = new GameSession(cfg, new MemorySaveStore());
            Act(normal, CommandKind.NewRun);
            Act(normal, CommandKind.StartStage);
            Act(normal, CommandKind.Roll);
            var debug = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), normal.State);
            var scene = debug.ExportDebugScene();
            scene.target = "1";
            scene.remainingSubmissions = 2;
            string blue = scene.dice[0].dieId;
            foreach (var die in scene.dice)
            foreach (var face in die.faces)
            {
                face.baseColor = die.dieId == blue ? "blue" : "red";
                face.permanentPip = 1;
            }
            scene.orderedLockedIds.Clear();
            foreach (var rolled in scene.currentResults)
            {
                rolled.currentColor = rolled.dieId == blue ? "blue" : "red";
                rolled.currentPip = 1;
                rolled.isLocked = false;
            }
            int serial = debug.State.nextItemSerial;
            scene.controllers.Clear();
            scene.controllers.Add(new ControllerInstance {
                instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = "C56",
                enchantmentId = "none", state = new ControllerDynamicState()
            });
            Act(debug, CommandKind.ApplyDebugScene, scene);
            return debug.State;
        }

        private static void LockColor(GameSession session, string color)
        {
            var roll = session.State.hand.currentResults.First(d => !d.isLocked && d.currentColor == color);
            if (!session.TogglePending(roll.dieId)) throw new InvalidOperationException("Cannot select " + roll.dieId);
            Act(session, CommandKind.ConfirmLocks);
        }

        public static C56Journey114 Branch(GameConfig cfg, RunState start, bool grow)
        {
            var session = new GameSession(cfg, new MemorySaveStore(), start);
            var path = new C56Journey114 { instanceId = start.controllers.Single().instanceId };
            LockColor(session, grow ? "blue" : "red");
            path.submission = Act(session, CommandKind.Submit).receipt;
            path.table = session.State;
            Act(session, CommandKind.EndStage);
            Act(session, CommandKind.Continue);
            path.shop = session.State;
            Act(session, CommandKind.LeaveShop);
            Act(session, CommandKind.StartStage);
            // Red-only, single-pip submissions cannot grow C56 or qualify the next stage.
            int limit = session.State.stage.remainingSubmissions;
            for (int hand = 0; hand < limit && session.State.phase == "HandReady"; hand++)
            {
                Act(session, CommandKind.Roll);
                LockColor(session, "red");
                Act(session, CommandKind.Submit);
            }
            if (session.State.phase == "StageSettlement") Act(session, CommandKind.Continue);
            path.terminal = session.State;
            if (path.table.phase != "HandReady" || path.shop.phase != "Shop" || path.terminal.phase != "RunFailed")
                throw new InvalidOperationException("Unexpected phases: " + path.table.phase + ", " + path.shop.phase + ", " + path.terminal.phase);
            return path;
        }
    }

    public sealed partial class GameplayPlayModeTests
    {
        private static void VisibleGrowthText114(Transform root, string child, string expected)
        {
            var label = root.Find(child)?.GetComponent<TextMeshProUGUI>();
            Assert.That(label != null && label.isActiveAndEnabled, Is.True, root.name + "/" + child);
            label.ForceMeshUpdate();
            Assert.That(label.GetParsedText().Replace("\n", ""), Is.EqualTo(expected), child);
            Assert.That(label.isTextTruncated, Is.False, child);
            var ink = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c => !char.IsWhiteSpace(c.character)).ToArray();
            Assert.That(ink.Length, Is.Positive);
            Assert.That(ink.All(c => c.isVisible), Is.True, child);
            Assert.That(label.canvasRenderer.cull, Is.False, child);
            var center = RectTransformUtility.WorldToScreenPoint(null, label.rectTransform.TransformPoint(label.rectTransform.rect.center));
            Assert.That(new Rect(0, 0, Screen.width, Screen.height).Contains(center), Is.True, child + " is outside the window");
            foreach (var group in label.GetComponentsInParent<CanvasGroup>())
                Assert.That(group.alpha, Is.GreaterThan(.01f), child + " is under a hidden group");
        }

        private static void VisibleGrowthBand114(Transform card, string name)
        {
            var band = card.Find(name)?.GetComponent<Image>();
            Assert.That(band != null && band.isActiveAndEnabled && !band.canvasRenderer.cull, Is.True, name);
            Assert.That(band.color.a * band.canvasRenderer.GetInheritedAlpha(), Is.GreaterThan(.1f), name);
        }

        private static Color[] ReadGrowthStrip114(RectInt area)
        {
            var frame = ScreenCapture.CaptureScreenshotAsTexture();
            try { return frame.GetPixels(area.x, Screen.height - area.yMax, area.width, area.height); }
            finally { UnityEngine.Object.Destroy(frame); }
        }

        private static IEnumerator CheckGrowthTileInk114(Transform card, string view)
        {
            var label = card.Find("State").GetComponent<TextMeshProUGUI>();
            var cue = (Color32)UiKit.Violet;
            Assert.That((Color32)label.color, Is.EqualTo(cue), view + " C56 is additive");
            var band = card.Find("TileValue114").GetComponent<Image>();
            Assert.That(band.color.a, Is.InRange(.01f, .999f), view + " ink strip must remain translucent");
            yield return new WaitForEndOfFrame();
            var area = GrowthPixels114(label.rectTransform);
            var drawn = ReadGrowthStrip114(area);
            Color[] background;
            try
            {
                label.enabled = false;
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                background = ReadGrowthStrip114(area);
            }
            finally { label.enabled = true; Canvas.ForceUpdateCanvases(); }

            int count = 0;
            float weakest = float.MaxValue;
            for (int i = 0; i < drawn.Length; i++)
            {
                Color32 p = drawn[i], under = background[i];
                // Full-coverage stroke cores, within six sRGB codes of the category ink.
                if (Math.Abs(p.r - cue.r) > 6 || Math.Abs(p.g - cue.g) > 6 || Math.Abs(p.b - cue.b) > 6) continue;
                if (p.Equals(under)) continue;
                count++;
                weakest = Mathf.Min(weakest, GameApp.Contrast11(p, under));
            }
            string sample = view + " " + label.text + " #" + ColorUtility.ToHtmlStringRGB(cue)
                + " alpha=" + ((Color32)band.color).a + "/255, stroke cores=" + count + ", minimum=" + weakest.ToString("0.000") + ":1";
            TestContext.Out.WriteLine(sample);
            Assert.That(count, Is.GreaterThanOrEqualTo(3), sample);
            Assert.That(weakest, Is.GreaterThanOrEqualTo(GameApp.MinContrast11), sample);
        }

        private IEnumerator LoadGrowthView114(RunState checkpoint, string instance, long delta)
        {
            yield return LoadBoundaryFixture(checkpoint);
            ResumeBoundaryFixture();
            app.ApplyTheme11(ReviewTheme114);
            if (checkpoint.phase == "Selecting") FinalOptions07("Instant", true);
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return W11Settle();
            if (checkpoint.phase == "RunFailed")
            {
                var reveal = FindActive<RectTransform>("RunResult").GetComponentInParent<Art07ScreenReveal>();
                double deadline = Time.unscaledTimeAsDouble + 6;
                while (reveal != null && reveal.IsPlaying && Time.unscaledTimeAsDouble < deadline) yield return null;
                Assert.That(reveal != null && reveal.IsPlaying, Is.False, "Final result tiles must finish their entrance");
            }
            var live = app.Session.State;
            Assert.That(GameSession.StateHash(live), Is.EqualTo(GameSession.StateHash(checkpoint)));
            Assert.That(live.runId, Is.EqualTo(checkpoint.runId));
            Assert.That(live.actionSequence, Is.EqualTo(checkpoint.actionSequence));
            Assert.That(live.phase, Is.EqualTo(checkpoint.phase));
            var card = live.controllers.Single(c => c.instanceId == instance);
            Assert.That(card.definitionId, Is.EqualTo("C56"));
            Assert.That(card.state.growth, Is.EqualTo(delta));
            Assert.That(ControllerRules.GrowthValue(app.Config, card.definitionId, card.state), Is.EqualTo(100 + delta));
        }

        // Use the same legal instance IDs and the same two counters on all three pages.
        // The C56 journey below additionally earns its increment with a submitted hand.
        [UnityTest]
        // v1.1.5 (UPDATE_PLAN V115-U03, TEST_CHANGES T-019): 35 counters - the 16 of p1.1.4, the five hand-multiplier growth
        // cards, the thirteen conditional additive ones (水涨船高 among them) and 囤积居奇 - each in the words of its kind.
        public IEnumerator PLAY_V115_U03_All35CountersAgreeOnTableShopHoverAndResult()
        {
            var ids = ("C51 C54 C55 C56 C57 C58 C59 C60 C61 C62 C100 C125 C129 C132 C134 C141"
                + " C11 C81 C83 C84 C85 C08 C14 C18 C28 C40 C75 C77 C102 C144 C148 C153 C156 C161 C135").Split(' ');
            Assert.That(ids.Length, Is.EqualTo(35));
            Assert.That(ids, Is.EquivalentTo(app.Config.controllers.Where(c => ControllerRules.HasGrowthCounter(c.id)).Select(c => c.id)));
            var start = C56Journey114.CommonStart(app.Config);
            var path = C56Journey114.Branch(app.Config, start, false);
            var bases = new[]{path.table, path.shop, path.terminal};
            int serial = bases.Max(s => s.nextItemSerial);
            for (int offset = 0; offset < ids.Length; offset += 4)
            foreach (bool advanced in new[]{false, true})
            foreach (var snapshot in bases)
            {
                var state = snapshot.Clone();
                state.nextItemSerial = serial;
                var expected = new Dictionary<string,string>();
                foreach (string id in ids.Skip(offset).Take(4))
                {
                    var item = id == "C56" ? state.controllers.Single(c => c.definitionId == id) : BoundaryController(state, id);
                    var p = app.Config.Controller(id).parameters;
                    long increment = id == "C141" ? 1 : id == "C100" ? ControllerRules.AltarGrowthStep(app.Config,"C02") : p.growthEvent;
                    Assert.That(increment, Is.Positive, id);
                    item.state.growth = advanced ? increment : 0;
                    if (id != "C56") state.controllers.Add(item);
                    long value = id == "C141" ? p.initialAdditive100 - item.state.growth * p.decayPerClear100 :
                        p.growthStart + item.state.growth;
                    string amount = ControllerRules.IsGrowthBase(id) ? "基础分 +" + value :
                        ControllerRules.IsGrowthMultiplier(id) ? "得分 " + PlayerNumberFormat.Times(value, 100) :
                        ControllerRules.IsGrowthHandAdd(id) ? "牌型倍率 +" + PlayerNumberFormat.Ratio(value, 100) :
                        ControllerRules.IsGrowthPerItemBase(id) ? "基础分 +" + (p.baseAddPerItem + value) :           // per item, as its face
                        id == "C148" ? "每剩1次投掷 +" + PlayerNumberFormat.Ratio(p.additivePerUnusedRoll100, 100) + "，另 +" + PlayerNumberFormat.Ratio(value, 100) :
                        "加成 +" + PlayerNumberFormat.Ratio(value, 100);
                    expected.Add(item.instanceId,amount);
                }
                yield return LoadBoundaryFixture(state);
                ResumeBoundaryFixture();
                if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
                yield return W11Settle();
                if (state.phase == "RunFailed")
                {
                    var reveal = FindActive<RectTransform>("RunResult").GetComponentInParent<Art07ScreenReveal>();
                    while (reveal != null && reveal.IsPlaying) yield return null;
                }
                foreach (var entry in expected)
                {
                    var card = Button("Controller_" + entry.Key);
                    string amount = entry.Value.Substring(entry.Value.IndexOf(' ') + 1);
                    VisibleGrowthText114(card.transform, "State", state.phase == "HandReady" ? entry.Value : amount);
                    if (state.phase != "Shop") continue;
                    var hover = card.GetComponent<Art07HoverTip>();
                    hover.show();
                    var sheet = FindActive<RectTransform>("ContentTooltip");
                    var motion = sheet.GetComponent<Art07PanelMotion>();
                    while (motion != null && motion.IsPlaying) yield return null;
                    VisibleGrowthText114(sheet, "State", entry.Value);
                    hover.hide();
                }
            }
        }

        [Serializable] private sealed class GrowthFrame114
        {
            public string file, sha256, branch, view, phase, stateHash, runId, instanceId, label, growthLabel;
            public int acquiredSerial;
            public long sequence, growth, currentHundredths;
            public RectInt labelPixels, growthLabelPixels, ownerPixels;
        }

        [Serializable] private sealed class GrowthTour114
        {
            public string test, source, utc, unity, config, configHash, cardTextHash, runtimeHash, testHash, runtimeMvid, testsMvid, origin;
            public int width, height;
            public bool completed;
            public List<GrowthFrame114> frames = new List<GrowthFrame114>();
        }

        private static RectInt GrowthPixels114(RectTransform rect)
        {
            var box = V06ScreenRect(rect);
            int left = Mathf.Clamp(Mathf.FloorToInt(box.xMin), 0, Screen.width);
            int right = Mathf.Clamp(Mathf.CeilToInt(box.xMax), left, Screen.width);
            int top = Mathf.Clamp(Screen.height - Mathf.CeilToInt(box.yMax), 0, Screen.height);
            int bottom = Mathf.Clamp(Screen.height - Mathf.FloorToInt(box.yMin), top, Screen.height);
            return new RectInt(left, top, right-left, bottom-top);
        }

        private IEnumerator CaptureGrowthView114(string folder, GrowthTour114 tour, bool grow, string view, Transform owner, string instance)
        {
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var current = app.Session.State;
            var card = current.controllers.Single(c => c.instanceId == instance);
            string expected = grow ? "+1.4" : "+1";
            string displayed = view == "table" || view == "hover" ? "加成 " + expected : expected;
            VisibleGrowthText114(owner, "State", displayed);
            var label = owner.Find("State").GetComponent<TextMeshProUGUI>();
            var growthLabel = view == "hover" ? owner.Find("Growth114").GetComponent<TextMeshProUGUI>() : null;
            if (growthLabel != null) VisibleGrowthText114(owner, "Growth114", grow ? "已成长 +0.4" : "已成长 +0");
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                Assert.That(image.width, Is.EqualTo(tour.width));
                Assert.That(image.height, Is.EqualTo(tour.height));
                string branch = grow ? "grown" : "control";
                string file = branch+"-"+view+".png";
                byte[] png = image.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(folder, file), png);
                tour.frames.Add(new GrowthFrame114 {
                    file=file, sha256=ExtraHash07(png), branch=branch, view=view, phase=current.phase,
                    stateHash=GameSession.StateHash(current), runId=current.runId, instanceId=card.instanceId,
                    acquiredSerial=card.acquiredSerial, sequence=current.actionSequence, growth=card.state.growth,
                    currentHundredths=ControllerRules.GrowthValue(app.Config, card.definitionId, card.state),
                    label=label.GetParsedText().Replace("\n",""), growthLabel=growthLabel!=null?growthLabel.GetParsedText().Replace("\n",""):"",
                    labelPixels=GrowthPixels114(label.rectTransform), ownerPixels=GrowthPixels114((RectTransform)owner),
                    growthLabelPixels=growthLabel!=null?GrowthPixels114(growthLabel.rectTransform):new RectInt()
                });
                File.WriteAllText(Path.Combine(folder,"manifest.json"),JsonUtility.ToJson(tour,true));
            }
            finally { UnityEngine.Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD03_C56OneBlueSubmissionChangesAllFourOwnedViews()
        {
            var target = Environment.GetEnvironmentVariable("V114_C56_EVIDENCE");
            if (string.IsNullOrWhiteSpace(target)) { yield return RunGrowthViews114(null, null); yield break; }
            var meta = BeginCp1Evidence114();
            var tour = new GrowthTour114 {
                test=nameof(PLAY_V114_CARD03_C56OneBlueSubmissionChangesAllFourOwnedViews), source=meta.head, utc=meta.utc,
                unity=meta.unity, config=meta.config, configHash=meta.configHash, runtimeHash=meta.runtimeHash,
                testHash=meta.testHash, runtimeMvid=meta.runtimeMvid, testsMvid=meta.testsMvid, width=meta.width, height=meta.height,
                cardTextHash=ExtraFileHash07(Path.Combine(Application.dataPath,"Resources/Data/CardText114.json"))
            };
            var folder = Path.Combine(ReviewFolder114(Path.GetFullPath(target)), tour.width+"x"+tour.height, tour.utc);
            Directory.CreateDirectory(folder);
            bool clean = GameApp.CleanCapture11;
            GameApp.CleanCapture11 = true;
            try
            {
                yield return RunGrowthViews114(folder, tour);
                Assert.That(tour.frames.Count, Is.EqualTo(8));
                tour.completed=true;
            }
            finally
            {
                GameApp.CleanCapture11=clean;
                File.WriteAllText(Path.Combine(folder,"manifest.json"),JsonUtility.ToJson(tour,true));
            }
        }

        private IEnumerator RunGrowthViews114(string folder, GrowthTour114 tour)
        {
            var start = C56Journey114.CommonStart(app.Config);
            string origin = GameSession.StateHash(start);
            if (tour!=null) tour.origin=origin;
            string instance = start.controllers.Single().instanceId;
            yield return LoadGrowthView114(start, instance, 0);
            VisibleGrowthText114(Button("Controller_" + instance).transform, "State", "加成 +1");
            foreach (bool grow in new[] { false, true })
            {
                var branch = C56Journey114.Branch(app.Config, start, grow);
                Assert.That(GameSession.StateHash(start), Is.EqualTo(origin), "Both paths start with the same unmodified instance.");
                var growth = branch.submission.effects.Where(e => e.kind == "ControllerGrown" && e.sourceId == "C56" && e.detail == instance).ToArray();
                Assert.That(growth.Length, Is.EqualTo(grow ? 1 : 0));
                if (grow)
                {
                    Assert.That(growth[0].oldValue, Is.EqualTo(0));
                    Assert.That(growth[0].newValue, Is.EqualTo(40));
                }
                long delta = grow ? 40 : 0;
                string amount = grow ? "+1.4" : "+1";
                yield return LoadGrowthView114(branch.table, instance, delta);
                var tableCard = Button("Controller_" + instance).transform;
                VisibleGrowthBand114(tableCard, "ValueBadge13");
                VisibleGrowthText114(tableCard, "State", "加成 " + amount);
                if(tour!=null) yield return CaptureGrowthView114(folder,tour,grow,"table",tableCard,instance);

                yield return LoadGrowthView114(branch.shop, instance, delta);
                var shopCard = Button("Controller_" + instance);
                Assert.That(shopCard.transform.IsChildOf(FindActive<RectTransform>("Build14")), Is.True, "Ordinary shop build");
                VisibleGrowthBand114(shopCard.transform, "TileValue114");
                VisibleGrowthText114(shopCard.transform, "State", amount);
                if(tour!=null) yield return CaptureGrowthView114(folder,tour,grow,"shop",shopCard.transform,instance);
                yield return CheckGrowthTileInk114(shopCard.transform, "Shop");
                var tile = (RectTransform)shopCard.transform;
                var pointer = new PointerEventData(EventSystem.current) {
                    position = RectTransformUtility.WorldToScreenPoint(null, tile.TransformPoint(tile.rect.center))
                };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Assert.That(hits.Count, Is.Positive);
                Assert.That(hits[0].gameObject.transform.IsChildOf(tile), Is.True, "Shop hover must reach the owned C56 tile");
                ExecuteEvents.Execute(shopCard.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                double deadline = Time.unscaledTimeAsDouble + 2;
                while (!HasActive("ContentTooltip") && Time.unscaledTimeAsDouble < deadline) yield return null;
                var tooltip = FindActive<RectTransform>("ContentTooltip");
                var fade = tooltip.GetComponent<Art07PanelMotion>();
                Assert.That(fade, Is.Not.Null, "The tooltip must have its production entry motion");
                while (fade.IsPlaying && Time.unscaledTimeAsDouble < deadline) yield return null;
                Assert.That(fade.IsPlaying, Is.False, "The tooltip entrance did not finish before its visible readback");
                Assert.That(fade.Alpha, Is.GreaterThanOrEqualTo(.99f), "The tooltip must be fully drawn");
                Canvas.ForceUpdateCanvases();
                VisibleGrowthText114(tooltip, "State", "加成 " + amount);
                VisibleGrowthText114(tooltip, "Growth114", grow ? "已成长 +0.4" : "已成长 +0");
                if(tour!=null) yield return CaptureGrowthView114(folder,tour,grow,"hover",tooltip,instance);
                Assert.That(Active116(tooltip, "ValueBlock1191"), Is.Null, "C56 has one current-value block");
                yield return HoverBadge114(tooltip,shopCard.transform,"",UiKit.Violet);
                ExecuteEvents.Execute(shopCard.gameObject, pointer, ExecuteEvents.pointerExitHandler);

                yield return LoadGrowthView114(branch.terminal, instance, delta);
                var terminalCard = Button("Controller_" + instance).transform;
                Assert.That(terminalCard.IsChildOf(FindActive<RectTransform>("EndBuild")), Is.True, "Final result build");
                VisibleGrowthBand114(terminalCard, "TileValue114");
                VisibleGrowthText114(terminalCard, "State", amount);
                if(tour!=null) yield return CaptureGrowthView114(folder,tour,grow,"result",terminalCard,instance);
                yield return CheckGrowthTileInk114(terminalCard, "RunFailed");
            }
        }
    }
}
