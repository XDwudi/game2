using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 N1-A, N1-B (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md): the run's trait on the play and shop pages.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        /// <summary>A hand of every set with a trait that triggers it and one that does not (the face of each die, from 1); the
        /// elite set's trait counts the permanent dice: its own three trigger it, and with three more bought it does not. The ladder
        /// dice of v1.2 (1/6, 2/3, 2/3, 4/5, 4/5) show 1 2 3 4 5, then 1 2 3 5 5 (TEST_CHANGES T-232).</summary>
        private static readonly (string set, int[] hit, int[] miss)[] TraitHands117 =
        {
            ("red", new[] { 1, 2, 4, 4, 5 }, new[] { 3, 3, 5, 6, 6 }), ("elite", new[] { 2, 3, 5 }, new[] { 2, 3, 5, 5, 6, 1 }),
            ("ladder", new[] { 1, 1, 4, 1, 4 }, new[] { 1, 1, 4, 4, 4 }), ("pairs", new[] { 2, 2, 3, 3, 5 }, new[] { 2, 2, 3, 4, 5 }),
            ("gold", new[] { 6, 2, 3, 3, 5 }, new[] { 5, 2, 3, 3, 5 }), ("oct", new[] { 1, 3, 5, 7, 8 }, new[] { 7, 7, 1, 3, 5 }),
        };

        /// <summary>A formal standard run with these cards: in the shop after stage 1, at the next stage's preview, or in that stage.</summary>
        private RunState StandardRun117(string phase, params string[] cards)
        {
            var s = W7bEdit116(W7bShop116(), x =>
            {
                if (cards.Length > 0) W7bHold116(x, cards);
                W7bShelf116(x, "C56", "C57", "C20", "C21");
                x.shop.offers.RemoveAll(o => o.contentId == "U08");
            });
            if (phase != "Shop") Core116(s, CommandKind.LeaveShop);
            if (phase == "Play") Core116(s, CommandKind.StartStage);
            return s.State;
        }
        /// <summary>A formal run of a starting set at tier 1, before its first stage.</summary>
        private GameSession SetRun117(string set, uint seed = 11705)
        {
            var s = new GameSession(app.Config, new MemorySaveStore()); Core116(s, CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = "D1"; c.startingSetId = set; }); return s;
        }
        /// <summary>These cards held (W7bHold116's notation) in the slots of the run's own set, all of them bought.</summary>
        private void SetHold117(RunState x, params string[] cards)
        {
            // As many as the set has slots for keep theirs, whatever the configuration gives it; the rest take none.
            var set = app.Config.startingSets.Single(q => q.id == x.startingSetId); int taken = 0;
            W7bHold116(x, cards.Select(c => c.Contains(":") || ++taken <= set.maxOrdinaryControllerSlots ? c : c + ":slotless").ToArray());
            x.controllerSlotPurchases = set.maxOrdinaryControllerSlots - set.initialControllerSlots; x.controllerSlots = set.maxOrdinaryControllerSlots;
        }
        /// <summary>The first hand of a set's run with every die thrown and as many as the submission takes locked, on the given
        /// faces; more faces than the set has dice add standard dice to it.</summary>
        private RunState TraitHand117(string set, int[] faces, Action<RunState> edit = null, params string[] cards)
        {
            var s = SetRun117(set); if (faces.Length > s.State.dice.Count) s = W7bEdit116(s, x => { while (x.dice.Count < faces.Length) x.dice.Add(DiceFactory.CreateStandard(app.Config, x.nextDieSerial++)); });
            Core116(s, CommandKind.StartStage); Core116(s, CommandKind.Roll);
            return Locked117(s, faces, x => { if (cards.Length > 0) SetHold117(x, cards); edit?.Invoke(x); }).State;
        }
        /// <summary>The hand in progress with every die thrown on the given faces (from 1) and as many as the submission takes locked.</summary>
        private GameSession Locked117(GameSession s, int[] faces, Action<RunState> edit = null)
            => W7bEdit116(s, x =>
            {
                Assert.That(faces.Length, Is.EqualTo(x.dice.Count), x.startingSetId);
                x.hand.currentResults.Clear(); x.hand.orderedLockedIds.Clear(); x.phase = "Selecting";
                for (int i = 0; i < x.dice.Count; i++)
                {
                    var face = x.dice[i].faces[faces[i] - 1]; bool locked = i < x.stage.capacity;
                    x.hand.currentResults.Add(new DieHandState { dieId = x.dice[i].dieId, currentFaceId = face.faceId, currentPip = face.permanentPip, currentColor = face.baseColor, hasRolled = true, isLocked = locked });
                    if (locked) x.hand.orderedLockedIds.Add(x.dice[i].dieId);
                }
                edit?.Invoke(x);
            });
        /// <summary>The page shows no passing notice any more (at most ten seconds).</summary>
        private IEnumerator NoToast117()
        {
            double limit = Time.realtimeSinceStartupAsDouble + 10;
            while ((HasActive("Toast") || HasActive("ToastSecond")) && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Assert.That(HasActive("Toast") || HasActive("ToastSecond"), Is.False, "the notice left");
        }
        private string[] Texts117(Transform root) => root.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.isActiveAndEnabled && !string.IsNullOrEmpty(t.text)).Select(t => t.text).ToArray();

        /// <summary>N1-6: a standard run has no trait, so its play, preview and shop pages show nothing of one and leave no room for
        /// it. The pictures (std-*.png) are the ones compared pixel by pixel with those of the version before the trait card.</summary>
        [UnityTest, Timeout(400000)] public IEnumerator PLAY_V117_N1_StandardSetShowsNothingOfATrait()
        {
            PlayerPrefs.SetInt("reduced", 1);
            string[] four = { "C46", "C10", "C13", "C08" }, ten = { "C46", "C10", "C13", "C08", "C06", "C12", "C20", "C21:slotless", "C57:slotless", "C56:slotless" };
            foreach (string phase in new[] { "Shop", "Preview", "Play" })
                foreach (var (name, cards) in new[] { ("empty", new string[0]), ("four", four), ("ten", ten) })
                {
                    yield return ContinueFormal116(StandardRun117(phase, cards));
                    app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117(); yield return Art073Settle(.2f);
                    Assert.That(app.Session.State.startingSetId, Is.EqualTo(GameConfig.StandardSetId));
                    Assert.That(app.canvas.GetComponentsInChildren<Transform>(false).Any(t => t.name.IndexOf("Trait", StringComparison.Ordinal) >= 0), Is.False, phase + " " + name);
                    yield return TraitShot117("std-" + phase.ToLowerInvariant() + "-" + name);
                }
        }

        /// <summary>N1-A, N1-2: in the score drawer, the step-by-step list and the record of the performance the trait is named by
        /// TraitView117 ("特性·卡名") wherever the hand it stands in triggered it, and nowhere else; no source is unnamed.</summary>
        [UnityTest, Timeout(400000)] public IEnumerator PLAY_V117_N1_TheTraitIsNamedInTheScoreDetailsAndThePerformance()
        {
            PlayerPrefs.SetInt("reduced", 1); const string T = ControllerRules.TraitSourceId;
            foreach (var row in TraitHands117)
                foreach (var faces in new[] { row.hit, row.miss })
                {
                    if (faces == null) continue; bool hits = faces == row.hit; string why = row.set + (hits ? " triggered" : " not triggered");
                    yield return ContinueFormal116(TraitHand117(row.set, faces)); app.SkipVisual(); yield return null;
                    string card = app.Session.State.trait.definitionId, name = TraitView117.Name(app.Config, card), plain = app.Config.Controller(card).displayName;
                    Click("Submit"); app.SkipVisual(); yield return Art073Settle(.3f);
                    var last = app.Session.State.lastSubmission; Assert.That(last, Is.Not.Null, why); var b = last.breakdown;
                    Assert.That(b.triggeredSourceIds.Contains(T), Is.EqualTo(hits), why);
                    // The performance: the event of its own names its source; a trait on the hand multiplier shows as its growth.
                    var events = app.CommittedPresentationDetails07; bool grows = ControllerRules.HasGrowth(card);
                    Assert.That(events.Count(e => e.Contains(name)), hits ? (IResolveConstraint)Is.EqualTo(1) : Is.EqualTo(0), why + ": " + string.Join(" | ", events));
                    Assert.That(events.Any(e => e.Contains("来源未记录") || e.Contains("卡牌 ") || e.Replace(name, "").Contains(plain)), Is.False, why + ": " + string.Join(" | ", events));
                    if (hits && grows) Assert.That(events.Single(e => e.Contains(name)), Does.Contain(TraitView117.Reading(app.Config, app.Session.State.trait, false)), why);
                    // The drawer, then every step.
                    Click("PreviousSubmission"); yield return Art073Settle(.3f);
                    foreach (string list in new[] { "ScoreDrawerTable", "ScoreDetail" })
                    {
                        if (list == "ScoreDetail") { Click("FullScoreDetails"); yield return Art073Settle(.3f); }
                        var texts = Texts117(FindActive<ScrollRect>(list).transform); string all = why + " " + list + ": " + string.Join(" | ", texts);
                        // The footer lists what triggered; the step it stands in (or, for C25, the footer alone) names it again.
                        Assert.That(texts.Any(t => t.StartsWith(name, StringComparison.Ordinal) || t.Contains(name)), Is.EqualTo(hits), all);
                        Assert.That(texts.Count(t => t.Contains(name)), hits ? (IResolveConstraint)Is.GreaterThanOrEqualTo(card == "C25" ? 1 : 2) : Is.EqualTo(0), all);
                        Assert.That(texts.Any(t => t.Replace(name, "").Contains(plain)), Is.False, all);
                        if (!hits) Assert.That(texts.Any(t => t.Contains("没有卡牌生效")), Is.True, all);
                    }
                    Click("CloseDialog"); yield return null;
                }
        }

        // ---------------------------------------------------------------- the trait card (N1-B)
        /// <summary>A formal run of a set after clearing <paramref name="stages"/> stages (their loot cashed out, nothing bought):
        /// the shop with these cards held and on the shelf, or the next stage's preview, or that stage begun.</summary>
        private GameSession SetAt117(string set, string phase, int stages, string[] cards, Action<RunState> edit = null)
        {
            var s = SetRun117(set);
            for (int i = 0; i < stages; i++)
            {
                if (i > 0) Core116(s, CommandKind.LeaveShop);
                Core116(s, CommandKind.StartStage); s = Qualified116(s.State); Core116(s, CommandKind.EndStage); Core116(s, CommandKind.Continue);
                if (s.IsLootPending) { string loot = LootGold116(s.State); Core116(s, CommandKind.Buy, c => c.offerId = loot); }
            }
            Assert.That((s.State.phase, s.State.isDebug, s.State.startingSetId), Is.EqualTo(("Shop", false, set)));
            s = W7bEdit116(s, x =>
            {
                if (cards.Length > 0) SetHold117(x, cards);
                // (Later shops give a card that grows a catch-up of their chapter: their own shelf stays.)
                if (stages == 1) { W7bShelf116(x, "C56", "C57", "C20", "C21"); x.shop.offers.RemoveAll(o => o.contentId == "U08"); }
                edit?.Invoke(x);
            });
            if (phase != "Shop") Core116(s, CommandKind.LeaveShop);
            if (phase == "Play") Core116(s, CommandKind.StartStage);
            return s;
        }
        /// <summary>The held cards on the page (not the parts drawn inside them).</summary>
        private RectTransform[] HeldCards117() => app.Session.State.controllers.Select(c => "Controller_" + c.instanceId)
            .SelectMany(name => app.canvas.GetComponentsInChildren<Button>(false).Where(b => b.name == name)).Select(b => (RectTransform)b.transform).ToArray();
        private RectTransform[] TraitCards117() => app.canvas.GetComponentsInChildren<Button>(false).Where(b => b.name == GameApp.TraitCardName117).Select(b => (RectTransform)b.transform).ToArray();

        /// <summary>The trait card on a page with held cards: one, at the left end of the row, no larger than a card (or, beside two rows of cards, as high as both and narrower than a card), with its tag
        /// and its card's name and words, nothing of a card that is held (number, rarity, "唯一", price), every glyph whole.</summary>
        private void CheckTraitCard117(string scope, List<string> errors)
        {
            Canvas.ForceUpdateCanvases(); var state = app.Session.State; var cards = TraitCards117();
            if (cards.Length != 1) { errors.Add(scope + ": " + cards.Length + " trait cards"); return; }
            var card = cards[0]; var box = V06ScreenRect(card); var held = HeldCards117(); float unit = app.canvas.scaleFactor;
            // V1.1.9 (B1): cards that would get too narrow beside the trait stand in two rows, so that ten of them fit; the trait card is beside both rows
            // (the second may hold empty places alone).
            var boxes = held.Select(V06ScreenRect).ToArray(); var row = boxes.Concat(app.canvas.GetComponentsInChildren<RectTransform>(false).Where(t => held.Length > 0 && t.name.StartsWith("ControllerEmpty", StringComparison.Ordinal)).Select(V06ScreenRect)).ToArray();
            bool two = row.Length > 0 && row.Max(b => b.yMax) - row.Min(b => b.yMax) > 40 * unit; float rows = two ? 244 * unit : 0;
            if (two && Mathf.Abs(box.height - rows) > 2) errors.Add(scope + ": the trait card " + box + " is not as high as the two rows, " + rows);
            foreach (var other in boxes)
            {
                if (box.width > other.width + 1 || !two && box.height > other.height + 1) errors.Add(scope + ": the trait card " + box + " is larger than a card " + other);
                if (W13Overlap(box, other)) errors.Add(scope + ": the trait card " + box + " overlaps a card " + other);
                if (other.xMin < box.xMin - 1 || Mathf.Abs(other.yMax - box.yMax) < 2 && other.xMin < box.xMax || other.yMax > box.yMax + 1) errors.Add(scope + ": a card " + other + " stands before the trait card " + box);
            }
            if (held.Length == 0 && (box.width > 216 * unit + 1 || box.height > 244 * unit + 1)) errors.Add(scope + ": the trait card alone is " + box);
            string definition = state.trait.definitionId, name = app.Config.Controller(definition).displayName;
            var texts = card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)).ToArray(); string all = string.Join(" | ", texts.Select(t => t.name + "=" + t.text));
            if (texts.Count(t => t.name == "TraitTagLabel116" && t.text.Replace("\n", "") == TraitView117.Word) != 1) errors.Add(scope + ": no tag: " + all);
            if (texts.Count(t => t.name == "Name" && t.text == name) != 1) errors.Add(scope + ": the name is not " + name + ": " + all);
            if (texts.Any(t => t.text.Contains("唯一") || t.name.StartsWith("Ordinal", StringComparison.Ordinal) || t.text.Contains("售价"))) errors.Add(scope + ": something of a held card: " + all);
            foreach (string part in new[] { "UniqueTag116", "RarityFrame13", "RarityGem13", "OrdinalDisc13" })
                if (card.GetComponentsInChildren<Transform>(false).Any(t => t.name == part)) errors.Add(scope + ": the trait card has " + part);
            string reading = TraitView117.Reading(app.Config, state.trait, app.Session.CurrentTrait().reading != app.Session.CurrentTrait().fullReading);
            if (reading != null && !texts.Any(t => t.name.StartsWith("State", StringComparison.Ordinal) && (t.text == reading || reading.EndsWith(" " + t.text, StringComparison.Ordinal)))) errors.Add(scope + ": the reading " + reading + " is not printed: " + all);
            // Its tag is at the top left, over nothing that is read.
            var tag = card.GetComponentsInChildren<RectTransform>(false).Single(t => t.name == "TraitTag116"); var tagBox = V06ScreenRect(tag);
            if (!Inside115(tagBox, box) || tagBox.center.x > box.center.x || tagBox.yMax < box.center.y) errors.Add(scope + ": the tag " + tagBox + " is not at the top left of " + box);
            var order = app.canvas.GetComponentsInChildren<Graphic>(false);
            foreach (var t in texts)
            {
                var ink = W13GlyphCheck(t, scope, order, errors);
                if (t.fontSize * t.rectTransform.lossyScale.y < 13 - .01f) errors.Add(scope + ": " + t.name + " '" + t.text + "' is " + t.fontSize * t.rectTransform.lossyScale.y + " px");
                if (ink.Any(g => !Inside115(g, box, .5f))) errors.Add(scope + ": " + t.name + " '" + t.text + "' leaves the card");
                if (t.name != "TraitTagLabel116" && ink.Any(g => W13Overlap(g, tagBox))) errors.Add(scope + ": the tag covers " + t.name + " '" + t.text + "'");
            }
        }

        /// <summary>N1-2, N1-3: the trait card stands left of the cards on the play, preview, shop and loot pages with none, four
        /// and ten cards held; the counts, the empty slots and the numbers of the cards are those of the cards alone.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_N1_TheTraitCardStandsLeftOfTheCardsAndTakesNoSlot()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>();
            string[] none = { }, four = { "C46", "C10", "C13", "C08" }, seven = { "C46", "C10", "C13", "C08", "C06", "C12:slotless", "C20:slotless" }, ten = { "C46", "C10", "C13", "C08", "C06", "C12", "C20:slotless", "C21:slotless", "C57:slotless", "C56:slotless" };
            var pages = new List<(string set, string phase, string name, string[] cards)>();
            foreach (string phase in new[] { "Shop", "Preview", "Play" }) foreach (var (name, cards) in new[] { ("empty", none), ("four", four), ("seven", seven), ("ten", ten) }) pages.Add(("ladder", phase, name, cards));
            foreach (string set in new[] { "red", "elite", "pairs", "gold" }) foreach (string phase in new[] { "Shop", "Play" }) foreach (var (name, cards) in new[] { ("four", four), ("ten", ten) }) pages.Add((set, phase, name, cards));
            foreach (var page in pages)
            {
                string scope = page.set + "-" + page.phase.ToLowerInvariant() + "-" + page.name;
                yield return ContinueFormal116(SetAt117(page.set, page.phase, 1, page.cards).State); app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117(); yield return Art073Settle(.2f);
                CheckTraitCard117(scope, errors);
                var state = app.Session.State; int count = state.controllers.Count, used = ControllerRules.OrdinaryUsed(state.controllers, app.Config), shown = HeldCards117().Length;
                Assert.That(count, Is.EqualTo(page.cards.Length), scope); Assert.That(state.controllers.Any(c => c.definitionId == state.trait.definitionId), Is.False, scope);
                if (shown != count) errors.Add(scope + ": " + shown + " of " + count + " cards shown");
                foreach (var (card, i) in HeldCards117().Select((c, i) => (c, i)))
                    if (!card.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t => t.name == "Ordinal" && t.text == (i + 1).ToString())) errors.Add(scope + ": card " + (i + 1) + " has not its number");
                if (page.phase == "Shop")
                {
                    string line = FindActive<TextMeshProUGUI>("ControllerCapacity07").text, expected = "卡牌栏位 " + used + "/" + state.controllerSlots + " · 共 " + count + "/" + app.Config.maxControllerInstances + " 张";
                    if (!line.StartsWith(expected, StringComparison.Ordinal)) errors.Add(scope + ": the count reads " + line + ", expected " + expected);
                }
                else
                {
                    int empty = app.canvas.GetComponentsInChildren<RectTransform>(false).Count(t => t.name.StartsWith("ControllerEmpty", StringComparison.Ordinal));
                    if (empty != (count > 7 ? 0 : state.controllerSlots - used)) errors.Add(scope + ": " + empty + " empty slots, " + used + " of " + state.controllerSlots + " used");
                }
                yield return TraitShot117("trait-" + scope);
            }
            // The page of a boss's loot has the same row.
            yield return ContinueFormal116(SetAt117("ladder", "Shop", 1, four, x => W7bLoot116(x, "L1", "C56", "C57", "C21")).State);
            app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117(); CheckTraitCard117("ladder-loot-four", errors); yield return TraitShot117("trait-ladder-loot-four");
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>N1-3: the trait card has nothing to drag, no sale and no place among the cards that a card, a loot or the order
        /// panel can take; a card dropped on it becomes the first card and still stands right of it.</summary>
        [UnityTest, Timeout(400000)] public IEnumerator PLAY_V117_N1_TheTraitCardIsNotDraggedSoldOrChosen()
        {
            PlayerPrefs.SetInt("reduced", 1); string[] four = { "C46", "C10", "C13", "C08" };
            foreach (string phase in new[] { "Shop", "Preview" })
            {
                yield return ContinueFormal116(SetAt117("red", phase, 1, four).State); app.SkipVisual(); yield return Art073Settle(.5f);
                var card = TraitCards117().Single(); var ids = app.Session.State.controllers.Select(c => c.instanceId).ToArray(); long sequence = app.Session.ActionSequence; string trait = app.Session.State.trait.definitionId;
                foreach (var handler in card.GetComponents<IEventSystemHandler>()) Assert.That(handler is IBeginDragHandler || handler is IDragHandler || handler is IDropHandler, Is.False, phase + " " + handler);
                // The same gesture that moves a card (StartCardGesture114) leaves the trait where it is.
                var last = FindActive<RectTransform>("Controller_" + ids[3]);
                var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pressPosition = V06ScreenRect(card).center, position = V06ScreenRect(last).center };
                Assert.That(Art071RaycastTarget(pointer.pressPosition), Is.SameAs(card.gameObject), phase);
                ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.beginDragHandler); ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.dragHandler);
                Assert.That(app.IsControllerDragging, Is.False, phase); ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.endDragHandler); yield return null;
                Assert.That((app.Session.ActionSequence, app.Session.State.trait.definitionId), Is.EqualTo((sequence, trait)), phase);
                // A card dropped on the trait's left half goes before the first card, not before the trait.
                var drag = StartCardGesture114(FindActive<RectTransform>("Controller_" + ids[2]), card, false);
                ExecuteEvents.Execute(FindActive<RectTransform>("Controller_" + ids[2]).gameObject, drag, ExecuteEvents.endDragHandler); yield return Art073Settle(.5f);
                Assert.That(app.Session.State.controllers.Select(c => c.instanceId), Is.EqualTo(new[] { ids[2], ids[0], ids[1], ids[3] }), phase); Assert.That(app.Session.State.trait.definitionId, Is.EqualTo(trait));
                var errors = new List<string>(); CheckTraitCard117(phase + " after the drag", errors); Assert.That(errors, Is.Empty, string.Join("\n", errors));
                // Its details sell nothing, and no picker or panel lists it.
                Click(GameApp.TraitCardName117); yield return Art073Settle(.3f);
                Assert.That(HasActive("SellController") || HasActive("HeldRule"), Is.False, phase); Assert.That(Texts117(FindActive<RectTransform>("Dialog")).Any(t => t.Contains("卖出") || t.Contains("交易") || t.Contains("附魔") || t.Contains("唯一")), Is.False, phase);
                Click("CloseDialog"); yield return Art073Settle(.2f);
                app.ShowControllerOrder(); yield return Art073Settle(.3f);
                Assert.That(FindActive<RectTransform>("OrderList").GetComponentsInChildren<Transform>(false).Any(t => t.name.Contains(ControllerRules.TraitSourceId) || t.name == GameApp.TraitCardName117), Is.False, phase);
                Click("CloseDialog"); yield return null;
            }
            // The diamond upgrade, the one offer aimed at a card: every held card, not the trait.
            yield return ContinueFormal116(SetAt117("red", "Shop", 1, four, x => W7bDiamondLoot116(x)).State); app.SkipVisual(); yield return Art073Settle(.5f);
            Assert.That(app.Session.State.shop.offers.Where(o => !string.IsNullOrEmpty(o.targetInstanceId)).Select(o => o.targetInstanceId), Is.EqualTo(app.Session.State.controllers.Select(c => c.instanceId)));
            Assert.That(app.canvas.GetComponentsInChildren<TextMeshProUGUI>(false).Count(t => t.text == app.Config.Controller("C25").displayName), Is.EqualTo(1), "only the trait card itself bears the name");
        }

        /// <summary>N1-2: the hover and the details of the trait card have its name, the line of what a trait is first, its card's
        /// one-star words and, for a trait that grows, what it reads now.</summary>
        [UnityTest, Timeout(400000)] public IEnumerator PLAY_V117_N1_TheTraitsHoverAndDetailsReadAsItsCardAtOneStar()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>();
            foreach (string set in TraitHands117.Select(t => t.set))
                foreach (string phase in new[] { "Shop", "Play" })
                {
                    yield return ContinueFormal116(SetAt117(set, phase, 1, new[] { "C46", "C10" }, x => { if (ControllerRules.HasGrowth(x.trait.definitionId)) x.trait.state.growth = 3 * app.Config.Controller(x.trait.definitionId).parameters.growthEvent; }).State);
                    app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117(); string scope = set + "-" + phase.ToLowerInvariant();
                    var trait = app.Session.State.trait; string name = TraitView117.Name(app.Config, trait.definitionId), effect = CardEffect117(trait.definitionId), reading = TraitView117.Reading(app.Config, trait, false);
                    var card = TraitCards117().Single(); var pointer = new PointerEventData(EventSystem.current) { position = V06ScreenRect(card).center };
                    ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                    double limit = Time.unscaledTimeAsDouble + 2; while (!HasActive("ContentTooltip") && Time.unscaledTimeAsDouble < limit) yield return null; yield return Art073Settle(.3f);
                    var sheet = FindActive<RectTransform>("ContentTooltip"); var rows = sheet.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)).OrderByDescending(t => V06ScreenRect(t.rectTransform).yMax).ToArray(); string all = scope + ": " + string.Join(" | ", rows.Select(t => t.text));
                    Assert.That(rows[0].text, Is.EqualTo(name), all); Assert.That(rows[1].text.Replace("\n", ""), Is.EqualTo(GameApp.TraitRule117), all);
                    Assert.That(EffectMissing119(sheet, effect, "Description", reading), Is.Empty, all); // V1.1.9: the effect in parts
                    if (reading != null) Assert.That(rows.Any(t => t.text.Replace("\n", "") == reading), Is.True, all + " / " + reading);
                    Assert.That(rows.Any(t => t.text.Contains("唯一") || t.text.Contains("钻石") || t.text.Contains("售价") || t.text.Contains("再得") || t.text.Contains("普通")), Is.False, all);
                    var order = app.canvas.GetComponentsInChildren<Graphic>(false); foreach (var row in rows) W13GlyphCheck(row, scope + " hover", order, errors);
                    if (!Inside115(V06ScreenRect(sheet), new Rect(0, 0, Screen.width, Screen.height), 0)) errors.Add(scope + ": the hover leaves the screen");
                    yield return TraitShot117("hover-" + scope);
                    ExecuteEvents.Execute(card.gameObject, pointer, ExecuteEvents.pointerExitHandler); yield return Art073Settle(.3f);
                    Click(GameApp.TraitCardName117); yield return Art073Settle(.4f);
                    var texts = Texts117(FindActive<RectTransform>("Dialog")).Select(t => t.Replace("\n", "")).ToArray(); all = scope + " details: " + string.Join(" | ", texts);
                    Assert.That(texts, Does.Contain(name), all); Assert.That(texts, Does.Contain(GameApp.TraitRule117), all); Assert.That(EffectMissing119(PageText119(), effect, "SkillBody"), Is.Empty, all);
                    if (reading != null) Assert.That(texts.Any(t => t.Contains(reading.Substring(reading.IndexOf('+')))), Is.True, all + " / " + reading);
                    Assert.That(texts.Any(t => t.Contains("钻石") || t.Contains("唯一") || t.Contains("附魔") || t.Contains("售价")), Is.False, all);
                    // N1C: the whole text stands on the paper, nothing of it cut at the foot.
                    var paper = FindActive<RectTransform>("ControllerDetail").GetComponent<ScrollRect>(); float past = paper.content.rect.height - paper.viewport.rect.height;
                    if (past > .5f) errors.Add(scope + ": the details run " + past.ToString("F0") + " units past the paper");
                    yield return TraitShot117("details-" + scope); Click("CloseDialog"); yield return Art073Settle(.2f);
                }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
        /// <summary>N1B B3: the row of the last hand counts what acted: "项" in a run with a trait, which is one of them, and "张" in
        /// one without, as before.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V117_N1_TheResultRowCountsItemsInARunWithATrait()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>(); var counts = new Dictionary<string, int>();
            foreach (string set in new[] { GameConfig.StandardSetId, "pairs" })
            {
                yield return ContinueFormal116(TraitHand117(set, new[] { 2, 2, 3, 3, 5 }, null, "C53")); app.SkipVisual(); yield return null;
                Click("Submit"); app.SkipVisual(); yield return Art073Settle(.5f); yield return NoToast117();
                var caption = FindActive<TextMeshProUGUI>("FormulaCaptionText11"); var said = System.Text.RegularExpressions.Regex.Match(caption.text, "^上一手 · 生效 ([1-9][0-9]*) (张|项)$");
                Assert.That(said.Success, Is.True, set + ": " + caption.text); Assert.That(said.Groups[2].Value, Is.EqualTo(set == GameConfig.StandardSetId ? "张" : "项"), set + ": " + caption.text);
                counts[set] = int.Parse(said.Groups[1].Value); W13GlyphCheck(caption, set, app.canvas.GetComponentsInChildren<Graphic>(false), errors); yield return TraitShot117("result-row-" + set);
            }
            Assert.That(counts["pairs"], Is.EqualTo(counts[GameConfig.StandardSetId] + 1), "the same hand and card, and the trait"); Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>Real hands of one die each until the run is over (its target is far beyond them).</summary>
        private GameSession PlayedOut117(GameSession s)
        {
            for (int guard = 0; guard < 60 && (s.State.phase == "HandReady" || s.State.phase == "Selecting"); guard++)
            {
                if (s.State.hand.orderedLockedIds.Count == 0)
                {
                    if (!s.State.hand.currentResults.Any(r => r.hasRolled && !r.isLocked)) Core116(s, CommandKind.Roll);
                    Assert.That(s.TogglePending(s.State.hand.currentResults.First(r => r.hasRolled && !r.isLocked).dieId), Is.True); Core116(s, CommandKind.ConfirmLocks);
                }
                Core116(s, CommandKind.Submit);
            }
            return s;
        }
        /// <summary>A formal run of a set that is over: won after stage 24, failed at stage 11, or stopped at endless stage 1.</summary>
        private RunState Over117(string set, string kind, string[] cards)
        {
            if (kind == "failed") return PlayedOut117(SetAt117(set, "Play", 10, cards)).State;
            var s = SetAt117(set, "Play", 23, cards); s = Qualified116(s.State); Core116(s, CommandKind.EndStage); Core116(s, CommandKind.Continue); if (kind == "won") return s.State;
            Core116(s, CommandKind.EnterEndless); if (s.IsLootPending) { string loot = LootGold116(s.State); Core116(s, CommandKind.Buy, c => c.offerId = loot); }
            Core116(s, CommandKind.LeaveShop); Core116(s, CommandKind.StartStage); return PlayedOut117(s).State;
        }

        /// <summary>N1B B4: on the three pages that end a run (won, failed, stopped in endless mode) the build row starts with the
        /// trait card, with ten cards and with none; it opens its details. A standard run's row is as it was: its cards from the left
        /// edge, and nothing of a trait. (A2B: the eight-sided set too, and the dice beside the build on every page.)</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V117_N1_TheResultPagesBuildStartsWithTheTrait()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>();
            string[] ten = { "C46", "C10", "C13", "C08", "C06", "C12", "C20:slotless", "C21:slotless", "C57:slotless", "C56:slotless" };
            foreach (string set in new[] { GameConfig.StandardSetId, "ladder", "gold", "oct" })
                foreach (var (kind, phase) in new[] { ("won", "RunWon"), ("failed", "RunFailed"), ("stopped", GameSession.EndlessEndedPhase) })
                    foreach (var cards in new[] { ten, new string[0] })
                    {
                        string scope = "result-" + set + "-" + kind + (cards.Length == 0 ? "-empty" : "-ten"); bool has = set != GameConfig.StandardSetId;
                        yield return ContinueFormal116(Over117(set, kind, cards)); app.SkipVisual(); yield return Art073Settle(.6f); yield return NoToast117(); yield return Art073Settle(.2f);
                        Assert.That((app.Session.State.phase, app.Session.State.controllers.Count), Is.EqualTo((phase, cards.Length)), scope);
                        yield return TraitShot117(scope); CheckResultDice117(scope, set == "oct" ? 8 : 6, errors);
                        var build = FindActive<RectTransform>("EndBuild"); var row = V06ScreenRect(build); var paper = V06ScreenRect(FindActive<RectTransform>("RunResult")); float unit = app.canvas.scaleFactor;
                        var tiles = build.GetComponentsInChildren<Button>(false).Select(b => (RectTransform)b.transform).ToArray(); var boxes = tiles.Select(V06ScreenRect).ToArray();
                        if (tiles.Length != cards.Length + (has ? 1 : 0)) errors.Add(scope + ": " + tiles.Length + " tiles for " + cards.Length + " cards");
                        for (int i = 0; i < boxes.Length; i++)
                        {
                            if (!Inside115(boxes[i], row) || !Inside115(boxes[i], paper)) errors.Add(scope + ": " + tiles[i].name + " " + boxes[i] + " leaves the row " + row);
                            for (int j = i + 1; j < boxes.Length; j++) if (W13Overlap(boxes[i], boxes[j])) errors.Add(scope + ": " + tiles[i].name + " overlaps " + tiles[j].name);
                        }
                        var order = app.canvas.GetComponentsInChildren<Graphic>(false); foreach (var text in build.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text))) W13GlyphCheck(text, scope, order, errors);
                        var held = HeldCards117(); for (int i = 0; i < held.Length; i++) if (Mathf.Abs(V06ScreenRect(held[i]).xMin - row.xMin - ((has ? 104 : 0) + 104 * i) * unit) > 1) errors.Add(scope + ": card " + (i + 1) + " starts at " + V06ScreenRect(held[i]).xMin);
                        var empty = build.GetComponentsInChildren<TextMeshProUGUI>(false).SingleOrDefault(t => t.name == "Empty"); if ((empty != null) != (cards.Length == 0) || empty != null && empty.text != "没有卡牌") errors.Add(scope + ": the line of a run without cards is " + empty?.text);
                        if (!has)
                        {
                            Assert.That(app.canvas.GetComponentsInChildren<Transform>(false).Any(t => t.name.IndexOf("Trait", StringComparison.Ordinal) >= 0), Is.False, scope);
                            if (empty != null && Mathf.Abs(V06ScreenRect(empty.rectTransform).xMin - row.xMin) > 1) errors.Add(scope + ": the line moved"); continue;
                        }
                        CheckTraitCard117(scope, errors); if (TraitCards117().Length != 1) continue; var card = V06ScreenRect(TraitCards117().Single());
                        if (Mathf.Abs(card.xMin - row.xMin) > 1) errors.Add(scope + ": the trait card is not at the left end"); if (empty != null && W11bGlyphRects(empty).Min(g => g.xMin) < card.xMax + 4 * unit) errors.Add(scope + ": the line does not stand right of the trait card");
                        Click(GameApp.TraitCardName117); yield return Art073Settle(.3f); string definition = app.Session.State.trait.definitionId;
                        var texts = Texts117(FindActive<RectTransform>("Dialog")).Select(t => t.Replace("\n", "")).ToArray(); Assert.That(texts, Does.Contain(TraitView117.Name(app.Config, definition)), scope); Assert.That(texts, Does.Contain(GameApp.TraitRule117), scope); Assert.That(EffectMissing119(PageText119(), CardEffect117(definition), "SkillBody"), Is.Empty, scope); // V1.1.9: the effect in parts
                        Assert.That(HasActive("SellController") || HasActive("HeldRule"), Is.False, scope); Click("CloseDialog"); yield return Art073Settle(.2f);
                    }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
        /// <summary>The dice on the right of a results page: all dice of a won run, else those of the last hand. Each is drawn as the
        /// kind it is, turned with the face it lay on to the viewer (the number and colour that were scored; its first face when the
        /// last hand did not hold it), inside its place.</summary>
        private void CheckResultDice117(string scope, int sides, List<string> errors)
        {
            var state = app.Session.State; bool won = state.phase == "RunWon"; var hand = state.lastSubmission?.snapshot?.dice; var table = app.UiDice073; var camera = table.viewCamera;
            Assert.That(FindActive<TextMeshProUGUI>("LastDiceTitle").text, Is.EqualTo(won ? "你的骰子 · " + state.dice.Count + " 颗" : "最后一手的提交骰"), scope);
            int count = won ? state.dice.Count : hand?.Length ?? 0; Assert.That(count, Is.GreaterThan(0), scope); var boxes = new List<Rect>();
            for (int i = 0; i < Math.Min(10, count); i++)
            {
                var last = won ? hand?.FirstOrDefault(d => d.dieId == state.dice[i].dieId) : hand[i]; var faces = won ? state.dice[i].faces : last.permanentFacesCopy;
                string face = last != null ? last.faceId : faces[0].faceId; int index = DiceTable.FaceIndex(face); var state0 = faces.First(f => f.faceId == face); int pip = won ? state0.permanentPip : last.currentPip;
                string key = "result-" + (won ? state.dice[i].dieId : "$result" + i), id = "$static-preview:" + key, what = scope + " die " + (i + 1);
                var place = ScreenRect115(FindActive<RectTransform>("ResultDie15_" + i)); boxes.Add(place); var shape = table.DrawnShape117(id);
                if (faces.Length != sides) errors.Add(what + ": " + faces.Length + " faces"); if (shape == null) { errors.Add(what + ": not drawn"); continue; }
                if (shape.KindId != app.Config.KindOf(faces).id) errors.Add(what + ": drawn as " + shape.KindId);
                if (table.FacingFace073(key) != index) errors.Add(what + ": shows face " + (table.FacingFace073(key) + 1) + ", lay on " + face);
                var drawn = table.GetFaceOrientation(id).Find("Face_" + face); string mesh = drawn == null ? "none" : drawn.GetComponent<MeshFilter>().sharedMesh.name; if (!mesh.StartsWith("Pips_" + pip + "_", StringComparison.Ordinal)) errors.Add(what + ": " + face + " shows " + mesh + " for " + pip);
                if (sides != 8 || drawn == null) continue;
                A2FaceUpright(camera, drawn, 15, what);
                if (!table.TryOctahedronScreenBounds117(id, out var low, out var high)) errors.Add(what + ": no outline"); else if (low.x < place.xMin - 1 || low.y < place.yMin - 1 || high.x > place.xMax + 1 || high.y > place.yMax + 1) errors.Add(what + ": " + low + " to " + high + " leaves its place " + place);
            }
            for (int i = 0; i < boxes.Count; i++) for (int j = i + 1; j < boxes.Count; j++) if (W13Overlap(boxes[i], boxes[j])) errors.Add(scope + ": dice " + (i + 1) + " and " + (j + 1) + " overlap");
        }
        private string CardEffect117(string id)
        {
            var copy = typeof(GameApp).GetMethod("CardCopy116", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static).Invoke(app, new object[] { id, 1 });
            return (string)copy.GetType().GetField("effect").GetValue(copy);
        }

        /// <summary>N1-2: when the hand triggers the trait, its card is marked and lifted and bears the value's badge as a card does,
        /// and it acts before the cards; a hand that does not trigger it leaves it still.</summary>
        [UnityTest, Timeout(400000)] public IEnumerator PLAY_V117_N1_TheTraitCardActsAsTheLeftmostCard()
        {
            const string T = ControllerRules.TraitSourceId; string badge = "CardBadge11_" + T;
            foreach (var row in TraitHands117)
                foreach (var faces in new[] { row.hit, row.miss })
                {
                    if (faces == null) continue; bool hits = faces == row.hit; string scope = row.set + (hits ? " triggered" : " not triggered");
                    PlayerPrefs.SetInt("reduced", 0); yield return ContinueFormal116(TraitHand117(row.set, faces, null, "C53")); app.SkipVisual(); yield return Art073Settle(.4f);
                    string card = app.Session.State.trait.definitionId, name = TraitView117.Name(app.Config, card), other = app.Config.Controller("C53").displayName; string held = "CardBadge11_" + app.Session.State.controllers[0].instanceId;
                    Click("Submit"); float trait = -1, first = -1, start = Time.realtimeSinceStartup; bool shot = false; double limit = Time.realtimeSinceStartupAsDouble + 25;
                    do
                    {
                        if (trait < 0 && HasActive(badge)) trait = Time.realtimeSinceStartup - start;
                        if (first < 0 && HasActive(held)) first = Time.realtimeSinceStartup - start;
                        if (trait >= 0 && !shot)
                        {
                            shot = true; var box = V06ScreenRect(TraitCards117().Single()); var mark = V06ScreenRect(FindActive<RectTransform>(badge));
                            Assert.That(mark.center.x > box.xMin && mark.xMax <= box.xMax + 8 && mark.center.y <= box.yMax + 8 && mark.center.y >= box.yMin, Is.True, scope + ": the badge " + mark + " is not on the trait card " + box);
                            yield return Art073Settle(.12f); yield return TraitShot117("acts-" + row.set);
                        }
                        yield return null;
                    }
                    while (app.IsBusy && Time.realtimeSinceStartupAsDouble < limit);
                    Assert.That(app.IsBusy, Is.False, scope); yield return Art073Settle(.3f);
                    var events = app.CommittedPresentationDetails07.ToList(); string all = scope + ": " + string.Join(" | ", events); int mine = events.FindIndex(e => e.Contains(name)), theirs = events.FindIndex(e => e.Contains(other));
                    Assert.That(mine >= 0, Is.EqualTo(hits), all); Assert.That(theirs, Is.GreaterThanOrEqualTo(0), all);
                    // A trait with a factor of its own bears its badge, before the card's; C25 groups the dice and the growing ones add to
                    // the hand's multiplier, which a card of theirs shows without a badge as well.
                    bool factor = card == "C86" || card == "C89" || card == "C103";
                    if (hits && factor) { Assert.That(trait, Is.GreaterThanOrEqualTo(0), all); Assert.That(first < 0 || trait <= first, Is.True, all + " / " + trait + " " + first); Assert.That(mine, Is.LessThan(theirs), all); }
                    if (!hits) Assert.That(trait, Is.LessThan(0), all);
                }
        }

        /// <summary>N1-B: under the boss that halves growth the trait's reading is halved with those of the cards, and under the one
        /// that halves the cards' factors its factor is; the pages say what the rules use.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_N1_TheHalvingBossesChangeTheTraitLikeACard()
        {
            PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>();
            Func<string, int, Action<RunState>> boss = (id, cycle) => x => { var same = x.cycles.FirstOrDefault(c => c.modifierId == id); if (same != null) same.modifierId = x.cycles[cycle].modifierId; x.cycles[cycle].modifierId = id; };
            // 返璞归真 (B35), stage 24: 顺水推舟 and a held card that grows (C56) both read the grown part at half.
            yield return ContinueFormal116(SetAt117("ladder", "Play", 23, new[] { "C56", "C10" }, x =>
            {
                boss("B35", 7)(x); x.trait.state.growth = 8 * app.Config.Controller("C83").parameters.growthEvent; x.controllers[0].state.growth = 8 * app.Config.Controller("C56").parameters.growthEvent;
            }).State);
            yield return StageStarted116(); yield return Art073Settle(.5f); yield return NoToast117();
            var now = app.Session.State; var view = app.Session.CurrentTrait(); Assert.That(app.Session.CurrentModifierId, Is.EqualTo("B35")); Assert.That(view.reading, Is.LessThan(view.fullReading));
            string halved = TraitView117.Reading(app.Config, now.trait, true), full = TraitView117.Reading(app.Config, now.trait, false); Assert.That(halved, Is.Not.EqualTo(full));
            CheckTraitCard117("B35", errors);
            string State(RectTransform card) => string.Join(" ", card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.name.StartsWith("State", StringComparison.Ordinal)).Select(t => t.text));
            Assert.That(State(TraitCards117().Single()), Is.EqualTo(halved));
            Func<bool, string> held = half => (string)typeof(GameApp).GetMethod("GrowthShown111", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(string), typeof(long) }, null).Invoke(app, new object[] { "C56", ControllerRules.GrowthValue(app.Config, "C56", now.controllers[0].state, half) });
            string printed = State(FindActive<RectTransform>("Controller_" + now.controllers[0].instanceId)); Assert.That(held(true), Is.Not.EqualTo(held(false)));
            Assert.That(printed, Does.Contain(held(true).Substring(held(true).IndexOf('+'))), "the held card reads its grown part at half as well");
            yield return TraitShot117("boss-B35");
            // 凡人 (B29), stage 12: 三三得九 multiplies by 1.5 instead of 2, as the step says; its printed words are a card's and stay.
            var s = SetAt117("pairs", "Play", 11, new[] { "C10" }, x => boss("B29", 3)(x)); Core116(s, CommandKind.Roll);
            yield return ContinueFormal116(Locked117(s, new[] { 2, 2, 3, 3, 5 }).State); app.SkipVisual(); yield return Art073Settle(.5f);
            Assert.That(app.Session.CurrentModifierId, Is.EqualTo("B29")); CheckTraitCard117("B29", errors);
            Click("Submit"); app.SkipVisual(); yield return Art073Settle(.3f); string mine = TraitView117.Name(app.Config, "C86");
            var events = app.CommittedPresentationDetails07; Assert.That(events.Count(e => e.Contains(mine) && e.Contains("1.5")), Is.EqualTo(1), string.Join(" | ", events));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
    }
}
