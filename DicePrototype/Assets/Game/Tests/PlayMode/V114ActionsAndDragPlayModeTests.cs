using System.Collections;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private IEnumerator CaptureInteraction114(string group, string label)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "artifacts/cache/v114",
                    ReviewFolder114(group), Screen.width + "x" + Screen.height));
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, label + ".png"), shot.EncodeToPNG());
            }
            finally { Object.Destroy(shot); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_ACT02_RepeatedPointerClicksStayOnTheRollSlot()
        {
            StartRun("114602");
            W11Apply(W11Scene(W11Cards3, new[] { 1, 2, 3, 4, 5 }, "bbbbb", 0, false));
            yield return W11Settle();
            var roll = (RectTransform)Button("Roll").transform;
            Vector2 point = RectTransformUtility.WorldToScreenPoint(null, roll.TransformPoint(roll.rect.center));
            int used = app.Session.State.hand.rollsUsed;
            int budget = app.Session.State.hand.rollsRemaining;
            for (int i = 0; i < 10; i++)
            {
                Art071PointerClick("Roll", point);
                yield return WaitForIdle();
                Assert.That(app.Session.PendingIds, Is.Empty);
                Assert.That(app.Session.State.hand.orderedLockedIds, Is.Empty);
                Assert.That(app.Session.State.lastSubmission, Is.Null);
            }
            Assert.That(app.Session.State.hand.rollsUsed, Is.EqualTo(used + budget));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_ACT03_ACT04_FixedActionsAndPointerOnlyGuard()
        {
            StartRun("114603");
            W11Apply(W11Scene(new[] { "C154" }, new[] { 1, 2, 3, 4, 5 }, "bbbbb", 0, false));
            yield return W11Settle();
            void Actions(bool roll, bool confirm, bool submit)
            {
                CheckActionSlots114();
                Assert.That(Button("Roll").interactable, Is.EqualTo(roll));
                Assert.That(Button("Confirm").interactable, Is.EqualTo(confirm));
                Assert.That(Button("Submit").interactable, Is.EqualTo(submit));
            }
            Actions(true, false, false);
            yield return CaptureInteraction114("actions", "01-ready");
            Click("Roll");
            Actions(false, false, false);
            Assert.That(Button("Roll").GetComponent<Art07RollButtonDots>().IsShowing, Is.True);
            yield return CaptureInteraction114("actions", "02-rolling");
            yield return WaitForIdle();
            Actions(true, false, false);
            yield return CaptureInteraction114("actions", "03-rolled");
            string id = app.Session.State.dice[0].dieId;
            ClickDie(id);
            // V1.1.8 (A4): a selected die stands in the tray, and each of the three actions can follow.
            Actions(true, true, true);
            var clear = (RectTransform)Button("Clear").transform;
            Assert.That(clear.rect.height * app.canvas.scaleFactor, Is.GreaterThanOrEqualTo(40));
            yield return CaptureInteraction114("actions", "04-pending");
            using (var keyboard = new RoutedKeyboard())
            {
                long beforeRoll = app.Session.ActionSequence;
                yield return keyboard.Press(UnityEngine.InputSystem.Key.R);
                // V1.1.8 (A4): R keeps what is selected and throws the rest: a lock and a roll, in that order.
                for (float limit = Time.realtimeSinceStartup + 3; app.Session.ActionSequence < beforeRoll + 2 && Time.realtimeSinceStartup < limit;) yield return null;
                yield return WaitForIdle();
                Assert.That(app.Session.ActionSequence, Is.EqualTo(beforeRoll + 2));
                Assert.That(app.Session.State.processedReceipts.TakeLast(2).Select(r => r.command.kind), Is.EqualTo(new[] { CommandKind.ConfirmLocks, CommandKind.Roll }));
                Assert.That(app.Session.PendingIds, Is.Empty);
                Assert.That(app.Session.State.hand.orderedLockedIds, Is.EqualTo(new[] { id }));
            }
            ClickDie(app.Session.State.dice[1].dieId);
            Click("Confirm");
            Assert.That(Button("Confirm").GetComponent<Art07RollButtonDots>().IsShowing, Is.True);
            app.SkipVisual();
            Actions(true, false, true);
            long seq = app.Session.ActionSequence;
            Art071PointerClick("Submit");
            Assert.That(app.Session.ActionSequence, Is.EqualTo(seq), "Immediately after locking, a pointer cannot submit.");
            yield return CaptureInteraction114("actions", "05-locked");
            ClickDie(id);
            Actions(true, true, true);
            Assert.That(Button("Confirm").GetComponentInChildren<TMPro.TextMeshProUGUI>().text, Is.EqualTo("免费撤回"));
            yield return CaptureInteraction114("actions", "06-unlock");
            Click("Clear");
            // Arm again and use the configured keyboard route before the pointer guard expires.
            Click("Roll");
            Assert.That(Button("Roll").GetComponent<Art07RollButtonDots>().IsShowing, Is.True, "re-roll feedback");
            app.SkipVisual();
            using (var keyboard = new RoutedKeyboard())
                yield return keyboard.Press(UnityEngine.InputSystem.Key.Enter);
            Assert.That(app.Session.State.lastSubmission, Is.Not.Null);
            Assert.That(Button("Submit").GetComponent<Art07RollButtonDots>(), Is.Not.Null, "submit feedback attached to the pressed slot");
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DRAG01_PressedPointFollowsThePointerAcrossThirtyFrames()
        {
            var state = ShopBoundaryFixture();
            Equip09(state, "C56", "C41", "C09", "C54");
            yield return LoadBoundaryFixture(state);
            ResumeBoundaryFixture();
            yield return W11Settle();
            string first = app.Session.State.controllers[0].instanceId;
            string last = app.Session.State.controllers.Last().instanceId;
            var source = FindActive<RectTransform>("Controller_" + first);
            var target = FindActive<RectTransform>("Controller_" + last);
            Vector3 grab = new Vector3(source.rect.width * .29f, -source.rect.height * .61f);
            Vector2 start = RectTransformUtility.WorldToScreenPoint(null, source.TransformPoint(grab));
            Vector2 end = RectTransformUtility.WorldToScreenPoint(null, target.TransformPoint(new Vector3(target.rect.xMax - 7, target.rect.center.y)));
            var e = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pressPosition = start };
            long seq = app.Session.ActionSequence;
            for (int frame = 1; frame <= 30; frame++)
            {
                float t = frame / 30f;
                e.position = Vector2.Lerp(start, end, t) + Vector2.up * Mathf.Sin(t * Mathf.PI * 2) * 18 * app.canvas.scaleFactor;
                if (frame == 1) ExecuteEvents.Execute(source.gameObject, e, ExecuteEvents.beginDragHandler);
                ExecuteEvents.Execute(source.gameObject, e, ExecuteEvents.dragHandler);
                yield return null;
                Assert.That(app.IsControllerDragging, Is.True);
                Vector2 actual = RectTransformUtility.WorldToScreenPoint(null, source.TransformPoint(grab));
                Assert.That(Vector2.Distance(actual, e.position) / app.canvas.scaleFactor, Is.LessThanOrEqualTo(2), "frame " + frame);
                Assert.That(app.Session.ActionSequence, Is.EqualTo(seq));
                if (frame == 1 || frame == 16) yield return CaptureInteraction114("drag", frame == 1 ? "01-picked" : "02-moving");
            }
            ExecuteEvents.Execute(source.gameObject, e, ExecuteEvents.endDragHandler);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(app.IsControllerDragging, Is.False);
            Assert.That(app.Session.State.controllers.Last().instanceId, Is.EqualTo(first));
            Assert.That(app.Session.ActionSequence, Is.EqualTo(seq + 1));
            yield return CaptureInteraction114("drag", "03-landed");
        }

        private PointerEventData StartCardGesture114(RectTransform source, RectTransform destination, bool after)
        {
            var press = RectTransformUtility.WorldToScreenPoint(null, source.TransformPoint(source.rect.center));
            var local = new Vector2(after ? destination.rect.xMax - 5 : destination.rect.xMin + 5, destination.rect.center.y);
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                pressPosition = press,
                position = RectTransformUtility.WorldToScreenPoint(null, destination.TransformPoint(local))
            };
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.dragHandler);
            Assert.That(app.IsControllerDragging, Is.True);
            return pointer;
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DRAG02_RearrangementAtTwoSevenAndTenCardsAndThreeCancellationRoutes()
        {
            string[] definitions = { "C02", "C09", "C29", "C41", "C45", "C47", "C54", "C56", "C64", "C115" };
            foreach (int count in new[] { 2, 7, 10 })
            {
                var state = ShopBoundaryFixture();
                Equip09(state, definitions.Take(count).ToArray());
                var colourCard = state.controllers.SingleOrDefault(card => card.definitionId == "C45");
                if (colourCard != null) colourCard.state.activeColor = "blue";
                foreach (var extra in state.controllers.Skip(state.controllerSlots)) extra.enchantmentId = ControllerRules.SlotlessEnchantmentId;
                yield return LoadBoundaryFixture(state);
                ResumeBoundaryFixture();
                yield return W11Settle();
                foreach (int index in new[] { count - 1, 0, count / 2 })
                {
                    var ids = app.Session.State.controllers.Select(c => c.instanceId).ToList();
                    int from = index == 0 ? count - 1 : 0;
                    var src = FindActive<RectTransform>("Controller_" + ids[from]);
                    var dest = FindActive<RectTransform>("Controller_" + ids[index]);
                    Vector2 rest = dest.anchoredPosition;
                    long seq = app.Session.ActionSequence;
                    var input = StartCardGesture114(src, dest, from < index);
                    yield return new WaitForSecondsRealtime(.14f);
                    Assert.That(FindActive<RectTransform>("DragVacancy114").anchoredPosition, Is.EqualTo(rest));
                    var moved = ids[from];
                    ids.RemoveAt(from);
                    ids.Insert(index, moved);
                    ExecuteEvents.Execute(src.gameObject, input, ExecuteEvents.endDragHandler);
                    yield return new WaitForSecondsRealtime(.14f);
                    CollectionAssert.AreEqual(ids, app.Session.State.controllers.Select(c => c.instanceId));
                    Assert.That(app.Session.ActionSequence, Is.EqualTo(seq + 1));
                }

                foreach (string cancel in new[] { "outside", "escape", "right" })
                {
                    var ids = app.Session.State.controllers.Select(c => c.instanceId).ToArray();
                    long seq = app.Session.ActionSequence;
                    var src = FindActive<RectTransform>("Controller_" + ids[0]);
                    var dest = FindActive<RectTransform>("Controller_" + ids[1]);
                    var input = StartCardGesture114(src, dest, true);
                    if (cancel == "outside")
                    {
                        input.position = new Vector2(2, 2);
                        ExecuteEvents.Execute(src.gameObject, input, ExecuteEvents.endDragHandler);
                    }
                    else if (cancel == "escape")
                    {
                        using (var keyboard = new RoutedKeyboard()) yield return keyboard.Press(UnityEngine.InputSystem.Key.Escape);
                    }
                    else
                    {
                        // v1.1.5 (T-047): the right click is routed to the game whatever window has focus, as the Esc step's
                        // RoutedKeyboard is. Without it the click reached the game only while the Game view had focus, and the
                        // 1080p run of freeze b8b8d2e2 failed on this step twice while the editor window was in the background.
                        var settings = UnityEngine.InputSystem.InputSystem.settings;
                        var routing = settings.editorInputBehaviorInPlayMode; var background = settings.backgroundBehavior;
                        var previous = UnityEngine.InputSystem.Mouse.current;
                        settings.editorInputBehaviorInPlayMode = UnityEngine.InputSystem.InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
                        var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>(); mouse.MakeCurrent();
                        try
                        {
                            var down = new UnityEngine.InputSystem.LowLevel.MouseState { position = input.position, buttons = 2 };
                            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, down);
                            yield return null;
                            down.buttons = 0;
                            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, down);
                            yield return null;
                        }
                        finally
                        {
                            UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse);
                            settings.editorInputBehaviorInPlayMode = routing; settings.backgroundBehavior = background;
                            if (previous != null && previous.added) previous.MakeCurrent();
                        }
                    }
                    yield return new WaitForSecondsRealtime(.14f);
                    Assert.That(app.IsControllerDragging, Is.False, cancel);
                    CollectionAssert.AreEqual(ids, app.Session.State.controllers.Select(c => c.instanceId), cancel);
                    Assert.That(app.Session.ActionSequence, Is.EqualTo(seq), cancel);
                }
            }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DRAG03_PreviewUsesTheSessionCapacityAndChangedMimicTarget()
        {
            var state = ShopBoundaryFixture();
            Equip09(state, "C41", "C21", "C02", "C09");
            yield return LoadBoundaryFixture(state);
            ResumeBoundaryFixture();
            yield return W11Settle();
            var cards = app.Session.State.controllers;
            var from = FindActive<RectTransform>("Controller_" + cards[0].instanceId);
            var to = FindActive<RectTransform>("Controller_" + cards[1].instanceId);
            long seq = app.Session.ActionSequence;
            var pointer = StartCardGesture114(from, to, true);
            var order = new [] { cards[1], cards[0], cards[2], cards[3] };
            int oldCapacity = app.Session.EffectiveCapacity;
            int newCapacity = app.Session.CapacityForOrder(order.Select(c => c.instanceId).ToArray());
            Assert.That(oldCapacity, Is.Not.EqualTo(newCapacity));
            var copied = ControllerRules.ResolveSources(order, null, null, null).Single(s => s.emitterId == cards[0].instanceId);
            var paper = FindActive<RectTransform>("DragConsequence114");
            var label = paper.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            var message = label.text;
            Assert.That(message, Does.Contain(oldCapacity + " → " + newCapacity).And.Contain(app.Config.Controller(copied.abilityId).displayName));
            foreach (var next in new[] { cards[2], cards[1] })
            {
                var slot = FindActive<RectTransform>("Controller_" + next.instanceId);
                pointer.position = RectTransformUtility.WorldToScreenPoint(null, slot.TransformPoint(
                    new Vector2(slot.rect.xMax - 5, slot.rect.center.y)));
                ExecuteEvents.Execute(from.gameObject, pointer, ExecuteEvents.dragHandler);
                Assert.That(FindActive<RectTransform>("DragConsequence114"), Is.SameAs(paper));
                Assert.That(paper.GetComponentInChildren<TMPro.TextMeshProUGUI>(), Is.SameAs(label));
            }
            app.CancelControllerDrag();
            Assert.That(paper.gameObject.activeSelf, Is.False);
            StartCardGesture114(to, from, false);
            Assert.That(FindActive<RectTransform>("DragConsequence114"), Is.SameAs(paper));
            Assert.That(app.canvas.GetComponentsInChildren<RectTransform>(true).Count(r => r.name == "DragConsequence114"),
                Is.EqualTo(1), "One paper serves multiple vacancies and different dragged cards.");
            app.CancelControllerDrag();
            from = FindActive<RectTransform>("Controller_" + cards[2].instanceId);
            to = FindActive<RectTransform>("Controller_" + cards[3].instanceId);
            StartCardGesture114(from, to, true);
            Assert.That(HasActive("DragConsequence114"), Is.False);
            Assert.That(app.Session.ActionSequence, Is.EqualTo(seq));
            app.CancelControllerDrag();
        }

        [UnityTest]
        public IEnumerator PLAY_V114_DRAG04_ChangedOrderHintPrintsInsideTheSafeArea([ValueSource(nameof(MaterialThemes114))] string theme)
        {
            var state = ShopBoundaryFixture();
            Equip09(state, "C21", "C41", "C02", "C09");
            yield return LoadBoundaryFixture(state);
            ResumeBoundaryFixture();
            string prior = app.ThemeId11;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "artifacts/cache/v114/drag-geometry",
                ReviewHead114(), Screen.width+"x"+Screen.height, theme, System.DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ")));
            Directory.CreateDirectory(folder);
            TestContext.Out.WriteLine("Drag hint original frames: "+folder);
            var issues = new System.Collections.Generic.List<string>();
            try
            {
                app.ApplyTheme11(theme);
                yield return W11Settle();
                Assert.That(app.ThemeId11, Is.EqualTo(theme));
                yield return InspectDragHint114("Controller_", 1, 0, "bottom-left", folder, issues);
                app.ShowControllerOrder();
                yield return W11Settle();
                yield return InspectDragHint114("OrderCard", 0, 2, "upper-right", folder, issues);
                yield return W11Settle();
                yield return InspectDragHint114("OrderCard", 0, 1, "unchanged", folder, issues);
            }
            finally
            {
                if (app.IsControllerDragging) app.CancelControllerDrag();
                app.ApplyTheme11(prior);
            }
            Assert.That(issues, Is.Empty, string.Join("\n", issues));
        }

        private IEnumerator InspectDragHint114(string prefix, int from, int to, string stage, string folder,
            System.Collections.Generic.List<string> issues)
        {
            var original = app.Session.State.controllers.ToList();
            var proposed = original.ToList();
            var moving = proposed[from];
            proposed.RemoveAt(from);
            proposed.Insert(to, moving);
            var expected = proposed.Select(c=>c.instanceId).ToArray();
            long sequence = app.Session.ActionSequence;
            var source = FindActive<RectTransform>(prefix+moving.instanceId);
            var target = FindActive<RectTransform>(prefix+original[to].instanceId);
            bool left = stage == "bottom-left", changed = stage != "unchanged";
            if (left) Assert.That(source.IsChildOf(FindActive<RectTransform>("Build14")), Is.True);
            Vector2 grab = new Vector2(left ? source.rect.xMax-15 : source.rect.xMin+15, source.rect.yMax-14);
            Vector2 ScreenPoint(RectTransform t, Vector2 local) => RectTransformUtility.WorldToScreenPoint(null,t.TransformPoint(local));
            Vector2 press = ScreenPoint(source, grab);
            Assert.That(Art071RaycastTarget(press), Is.EqualTo(source.gameObject), stage+" physical press");
            float dx = to > from ? target.rect.xMax-8 : target.rect.xMin+8;
            Vector2 finalPoint = ScreenPoint(target, new Vector2(dx, left ? target.rect.yMin+9 : target.rect.center.y));
            Vector2 firstPoint = ScreenPoint(target, new Vector2(Mathf.Lerp(target.rect.center.x,dx,.35f), target.rect.center.y));
            var pointer = new PointerEventData(EventSystem.current)
            {
                button=PointerEventData.InputButton.Left, pressPosition=press, position=firstPoint
            };
            ExecuteEvents.Execute(source.gameObject,pointer,ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(source.gameObject,pointer,ExecuteEvents.dragHandler);
            Assert.That(app.IsControllerDragging,Is.True,stage);
            Assert.That(HasActive("DragConsequence114"),Is.EqualTo(changed),stage+" first position");
            if (Vector2.Distance(ScreenPoint(source,grab),pointer.position)/app.canvas.scaleFactor > 2)
                issues.Add(stage+" pressed point moved at first position");
            pointer.position=finalPoint; // Move within the same live insertion region without rebuilding the fixture.
            ExecuteEvents.Execute(source.gameObject,pointer,ExecuteEvents.dragHandler);
            yield return new WaitForSecondsRealtime(.16f);
            float grabError = Vector2.Distance(ScreenPoint(source,grab),pointer.position)/app.canvas.scaleFactor;
            if (grabError > 2) issues.Add(stage+" pressed point moved "+grabError+" design units");
            Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence),stage+" preview issued a command");
            int capacity = app.Session.CapacityForOrder(expected);
            string Mimic(System.Collections.Generic.List<ControllerInstance> order) =>
                ControllerRules.ResolveSources(order.ToArray(), null, null, null).Single(s=>s.emitterDefinitionId=="C41").abilityId;
            if (changed)
            {
                Assert.That(capacity,Is.Not.EqualTo(app.Session.EffectiveCapacity));
                Assert.That(Mimic(proposed),Is.Not.EqualTo(Mimic(original)));
                string expectedText = "提交栏 "+app.Session.EffectiveCapacity+" → "+capacity+" 格\n"+
                    app.Config.Controller("C41").displayName+" → "+app.Config.Controller(Mimic(proposed)).displayName;
                var hint=FindActive<RectTransform>("DragConsequence114");
                var label=hint.GetComponentInChildren<TMPro.TextMeshProUGUI>();
                Assert.That(label.text,Is.EqualTo(expectedText),stage+" session consequences");
                Rect safe=Intersection114(Screen.safeArea,new Rect(0,0,Screen.width,Screen.height));
                Rect paper=ScreenAabb114(hint,null), card=ScreenAabb114(source,null);
                var ink=new ResolutionFrame114 {page=stage,theme=app.ThemeId11,width=Screen.width,height=Screen.height,
                    scale=app.canvas.scaleFactor,safe=safe};
                yield return IsolateText114(new[]{label},app.canvas.transform,ink,folder);
                File.WriteAllText(Path.Combine(folder,stage+"-ink.json"),JsonUtility.ToJson(ink,true));
                File.WriteAllText(Path.Combine(folder,stage+"-placement.txt"),
                    "screen bottom-left origin (physical pixels)\nsafe="+safe.ToString("F3")+"\ncard="+card.ToString("F3")+
                    "\npaper="+paper.ToString("F3")+"\npress="+press.ToString("F3")+"\nfirst="+firstPoint.ToString("F3")+
                    "\nfinal="+finalPoint.ToString("F3")+"\ngrab error (design units)="+grabError+"\n"+expectedText);
                if (paper.xMin < safe.xMin-.01f || paper.xMax > safe.xMax+.01f ||
                    paper.yMin < safe.yMin-.01f || paper.yMax > safe.yMax+.01f)
                    issues.Add(stage+" paper "+paper+" leaves safe area "+safe);
                if (left ? paper.center.y <= card.yMax : paper.center.y >= card.yMin)
                    issues.Add(stage+" expected the hint "+(left?"above the bottom card":"below the upper card")+"; "+paper+" / "+card);
                var attributed=ink.textAttribution.Single();
                var printed=attributed.characters;
                if (attributed.truncated || attributed.changedWhileRestored!=0 ||
                    !printed.Select(c=>c.unicode).SequenceEqual(expectedText.Where(c=>!char.IsWhiteSpace(c)).Select(c=>(int)c)) ||
                    printed.Any(c=>c.inkPixels<=0 || c.inspected!=c.emitted || c.ink.xMin<safe.xMin || c.ink.xMax>safe.xMax ||
                                     c.ink.yMin<safe.yMin || c.ink.yMax>safe.yMax))
                    issues.Add(stage+" missing, clipped or unstable hint ink; "+attributed.visibility);
                if (ink.glyphs.Count!=1 || ink.glyphs[0].lineInkHeights.Count!=2)
                    issues.Add(stage+" both consequence lines must print in full");
                issues.AddRange(ink.issues.Select(issue=>stage+" "+issue));
            }
            else
            {
                Assert.That(capacity,Is.EqualTo(app.Session.EffectiveCapacity));
                Assert.That(Mimic(proposed),Is.EqualTo(Mimic(original)));
                Assert.That(HasActive("DragConsequence114"),Is.False,stage);
            }
            ExecuteEvents.Execute(source.gameObject,pointer,ExecuteEvents.endDragHandler);
            yield return new WaitForSecondsRealtime(.16f);
            Assert.That(app.IsControllerDragging,Is.False,stage);
            Assert.That(HasActive("DragConsequence114"),Is.False,stage+" after release");
            CollectionAssert.AreEqual(expected,app.Session.State.controllers.Select(c=>c.instanceId),stage);
            Assert.That(app.Session.ActionSequence,Is.EqualTo(sequence+1),stage+" one commit");
        }

        [UnityTest]
        public IEnumerator PLAY_V114_ACT05_DecoSubmitAndUndoPrintBothCountersOfHui()
        {
            StartRun("114603");
            W11Apply(W11Scene(new[] { "C154" }, new[] { 1, 2, 3, 4, 5 }, "bbbbb", 0, false));
            string prior = app.ThemeId11;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "artifacts/cache/v114/deco-hotkey",
                ReviewHead114(), Screen.width+"x"+Screen.height, System.DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ")));
            Directory.CreateDirectory(folder);
            var issues = new System.Collections.Generic.List<string>();
            try
            {
                app.ApplyTheme11("deco");
                yield return W11Settle();
                Assert.That(app.ThemeId11, Is.EqualTo("deco"));
                Click("Roll");
                yield return WaitForIdle();
                var ids = app.Session.State.dice.Take(3).Select(d => d.dieId).ToArray();
                Assert.That(ids.Length, Is.EqualTo(3));
                foreach (var id in ids) ClickDie(id);
                Click("Confirm");
                yield return WaitForIdle();
                // V1.1.8 (A7): one lit button. 重掷 has it while a throw is left, so the throws are used up first.
                while (app.Session.State.hand.rollsRemaining > 0) { Click("Roll"); yield return WaitForIdle(); }
                yield return W11Settle();
                yield return DecoActionGlyph114("Submit", "提交 3 颗", '提', "locked", folder, issues);
                ClickDie(ids[0]);
                yield return W11Settle();
                yield return DecoActionGlyph114("Confirm", "免费撤回", '撤', "unlock", folder, issues);
            }
            finally { app.ApplyTheme11(prior); }
            TestContext.Out.WriteLine("U+56DE full-window on/off/restored evidence: "+folder);
            Assert.That(issues, Is.Empty, string.Join("\n", issues));
        }

        private IEnumerator DecoActionGlyph114(string control, string text, char neighbour, string state, string folder,
            System.Collections.Generic.List<string> issues)
        {
            var button = Button(control);
            Assert.That(button.interactable, Is.True, state);
            var label = button.GetComponentInChildren<TMPro.TextMeshProUGUI>();
            Assert.That(label.text, Is.EqualTo(text));
            var title = Resources.Load<TMPro.TMP_FontAsset>("Themes/deco/Fonts/title");
            Assert.That(title, Is.Not.Null);
            Assert.That(label.font, Is.SameAs(title), state+" retains the theme's primary role");
            var frame = new ResolutionFrame114 {page=state, theme=app.ThemeId11, width=Screen.width, height=Screen.height,
                scale=app.canvas.scaleFactor, safe=Screen.safeArea};
            yield return IsolateText114(new[]{label}, app.canvas.transform, frame, folder);
            File.WriteAllText(Path.Combine(folder, state+"-ink.json"), JsonUtility.ToJson(frame,true));
            var evidence = frame.textAttribution.Single();
            // V1.1.8 (D1): the key left the label for the button's corner, so of the two labels only 撤回 still has the character.
            if (!text.Contains("回"))
            {
                if (evidence.truncated || evidence.changedWhileRestored != 0 || evidence.characters.Any(c => c.inspected.width > 0 && c.inkPixels == 0)) issues.Add(text);
                issues.AddRange(frame.issues.Select(i=>state+" "+i)); yield break;
            }
            var hui = evidence.characters.Single(c => c.unicode == '回');
            var chars = label.textInfo.characterInfo.Take(label.textInfo.characterCount).Where(c=>c.isVisible).ToArray();
            var owner = chars.Single(c=>c.character=='回').fontAsset;
            var other = chars.Single(c=>c.character==neighbour).fontAsset;
            var on = PngPicture20Xb(Path.Combine(folder,state+"-on.png"));
            var off = PngPicture20Xb(Path.Combine(folder,state+"-"+evidence.batch+"-off.png"));
            var holes = DecoEnclosedPaper114(on, off, hui.ink);
            string result = text+" U+56DE "+hui.ink+" ink="+hui.inkPixels+" enclosed areas=["+string.Join(",",holes)+
                "] changed on restore="+evidence.changedWhileRestored+" owner="+owner.name+" adjacent "+neighbour+"="+other.name;
            File.WriteAllText(Path.Combine(folder,state+"-counters.txt"),result);
            if (evidence.truncated || evidence.changedWhileRestored!=0 || hui.inspected!=hui.emitted || hui.inkPixels==0 ||
                holes.Count(a=>a>=4)!=2 || owner!=title.fallbackFontAssetTable.First() || other!=title)
                issues.Add(result);
            issues.AddRange(frame.issues.Select(i=>state+" "+i));
        }

        // Count the enclosed background components in this glyph's native on/off difference.
        private static int[] DecoEnclosedPaper114(Picture20Xb on, Picture20Xb off, RectInt box)
        {
            var paper = new System.Collections.Generic.HashSet<Vector2Int>();
            foreach (var p in box.allPositionsWithin)
                if (Difference114(on.px[p.y*on.w+p.x],off.px[p.y*off.w+p.x])<22) paper.Add(p);
            var enclosed = new System.Collections.Generic.List<int>();
            var neighbours = new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right};
            var queue = new System.Collections.Generic.Queue<Vector2Int>();
            while (paper.Count>0)
            {
                var seed=paper.First(); paper.Remove(seed); queue.Enqueue(seed);
                bool outside=false;
                int area=0;
                while (queue.Count>0)
                {
                    var p=queue.Dequeue(); area++;
                    outside |= p.x==box.xMin || p.x==box.xMax-1 || p.y==box.yMin || p.y==box.yMax-1;
                    foreach (var d in neighbours) if (paper.Remove(p+d)) queue.Enqueue(p+d);
                }
                if (!outside) enclosed.Add(area);
            }
            return enclosed.OrderByDescending(a=>a).ToArray();
        }

        [UnityTest]
        public IEnumerator PLAY_V114_R05_FullPoolReplacementCommitsFromTheFacePickPanel()
        {
            var fixture = ShopBoundaryFixture();
            while (fixture.dice.Count < app.Config.maxPermanentDice)
                fixture.dice.Add(DiceFactory.CreateStandard(app.Config, fixture.nextDieSerial++));
            var offer = fixture.shop.offers.First(o => o.category == "new_die" && string.IsNullOrEmpty(o.groupId));
            var survivorIds = fixture.dice.Skip(1).Select(d => d.dieId).ToArray();
            string outgoing = fixture.dice[0].dieId;
            yield return LoadBoundaryFixture(fixture);
            ResumeBoundaryFixture();
            long before = app.Session.State.gold;
            long price = app.Session.GetOfferPrice(offer);
            Click("Buy_" + offer.offerId);
            Click("Target_" + outgoing);
            Assert.That(app.FacePickStep14, Is.EqualTo("S3"));
            Click("ConfirmPurchase");
            yield return WaitForIdle();
            var state = app.Session.State;
            Assert.That(state.dice.Count, Is.EqualTo(app.Config.maxPermanentDice));
            Assert.That(state.dice.Any(d => d.dieId == outgoing), Is.False);
            Assert.That(survivorIds.All(id => state.dice.Any(d => d.dieId == id)), Is.True);
            var added = state.dice.Single(d => !survivorIds.Contains(d.dieId));
            CollectionAssert.AreEqual(offer.die.faces.Select(JsonUtility.ToJson), added.faces.Select(JsonUtility.ToJson));
            Assert.That(state.gold, Is.EqualTo(before - price));
            Assert.That(state.shop.offers.Single(o => o.offerId == offer.offerId).sold, Is.True);
            Assert.That(state.shopRngState, Is.EqualTo(fixture.shopRngState));
        }

        [UnityTest]
        public IEnumerator PLAY_V114_R05_DisarmedCapacityCardChangesTheVisibleSlots()
        {
            int cycle = ShopAfterStage10(0).cycles.FindIndex(c => c.modifierId == "B25");
            if (cycle < 0) cycle = app.Config.Modifier("B25").minCycle - 1;
            var fixture = ShopAfterStage10(cycle * 3 + 1);
            fixture.debugCapacityOverride = 0;
            fixture.cycles[cycle].modifierId = "B25";
            Equip09(fixture, "C21");
            var session = new GameSession(app.Config, new MemorySaveStore(), fixture);
            CoreShopStep(session, CommandKind.LeaveShop);
            yield return LoadBoundaryFixture(session.State);
            ResumeBoundaryFixture();
            int before = app.Session.EffectiveCapacity;
            Click("StartStage");
            yield return WaitForIdle();
            CollectionAssert.AreEqual(new[] { fixture.controllers.Single().instanceId }, app.Session.State.hand.disabledControllerIds);
            int slots = app.Session.EffectiveCapacity;
            Assert.That(slots, Is.EqualTo(before - app.Config.Controller("C21").parameters.capacityDelta));
            for (int i = 0; i < slots; i++) Assert.That(HasActive("Slot" + i), Is.True);
            Assert.That(HasActive("Slot" + slots), Is.False);
            Assert.That(Text10("SlotsTitle"), Does.EndWith("/ " + slots));
        }
    }
}
