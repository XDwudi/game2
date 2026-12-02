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
            Actions(false, true, false);
            var clear = (RectTransform)Button("Clear").transform;
            Assert.That(clear.rect.height * app.canvas.scaleFactor, Is.GreaterThanOrEqualTo(40));
            yield return CaptureInteraction114("actions", "04-pending");
            using (var keyboard = new RoutedKeyboard())
            {
                long beforeRoll = app.Session.ActionSequence;
                yield return keyboard.Press(UnityEngine.InputSystem.Key.R);
                Assert.That(app.Session.ActionSequence, Is.EqualTo(beforeRoll));
                Assert.That(app.Session.PendingIds, Is.EquivalentTo(new[] { id }));
            }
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
            Assert.That(Button("Confirm").GetComponentInChildren<TMPro.TextMeshProUGUI>().text, Does.StartWith("撤回"));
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
                        var mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>();
                        try
                        {
                            var down = new UnityEngine.InputSystem.LowLevel.MouseState { position = input.position, buttons = 2 };
                            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, down);
                            yield return null;
                            down.buttons = 0;
                            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, down);
                            yield return null;
                        }
                        finally { UnityEngine.InputSystem.InputSystem.RemoveDevice(mouse); }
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
            StartCardGesture114(from, to, true);
            var order = new [] { cards[1], cards[0], cards[2], cards[3] };
            int oldCapacity = app.Session.EffectiveCapacity;
            int newCapacity = app.Session.CapacityForOrder(order.Select(c => c.instanceId).ToArray());
            Assert.That(oldCapacity, Is.Not.EqualTo(newCapacity));
            var copied = ControllerRules.ResolveSources(order).Single(s => s.emitterId == cards[0].instanceId);
            var message = FindActive<RectTransform>("DragConsequence114").GetComponentInChildren<TMPro.TextMeshProUGUI>().text;
            Assert.That(message, Does.Contain(oldCapacity + " → " + newCapacity).And.Contain(app.Config.Controller(copied.abilityId).displayName));
            app.CancelControllerDrag();
            from = FindActive<RectTransform>("Controller_" + cards[2].instanceId);
            to = FindActive<RectTransform>("Controller_" + cards[3].instanceId);
            StartCardGesture114(from, to, true);
            Assert.That(HasActive("DragConsequence114"), Is.False);
            Assert.That(app.Session.ActionSequence, Is.EqualTo(seq));
            app.CancelControllerDrag();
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
