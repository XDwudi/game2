using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 N1-A, N1-B (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md): the run's trait on the play and shop pages.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        /// <summary>A hand of every set with a trait that triggers it and one that does not (the face of each die, from 1); the
        /// elite set's trait counts the permanent dice, so every hand of three triggers it. "oct" is left out until A2 draws an
        /// eight-sided die on the table (the page cannot open before): its words are checked by V117TraitViewTests.</summary>
        private static readonly (string set, int[] hit, int[] miss)[] TraitHands117 =
        {
            ("red", new[] { 1, 2, 4, 4, 5 }, new[] { 3, 3, 5, 6, 6 }), ("elite", new[] { 2, 3, 5 }, null),
            ("ladder", new[] { 1, 1, 1, 1, 1 }, new[] { 1, 1, 4, 4, 4 }), ("pairs", new[] { 2, 2, 3, 3, 5 }, new[] { 2, 2, 3, 4, 5 }),
            ("gold", new[] { 6, 2, 3, 3, 5 }, new[] { 5, 2, 3, 3, 5 }),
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
            W7bHold116(x, cards); var set = app.Config.startingSets.Single(q => q.id == x.startingSetId);
            x.controllerSlotPurchases = set.maxOrdinaryControllerSlots - set.initialControllerSlots; x.controllerSlots = set.maxOrdinaryControllerSlots;
        }
        /// <summary>The first hand of a set's run with every die thrown and locked on the given faces.</summary>
        private RunState TraitHand117(string set, int[] faces, Action<RunState> edit = null, params string[] cards)
        {
            var s = SetRun117(set); Core116(s, CommandKind.StartStage); Core116(s, CommandKind.Roll);
            return W7bEdit116(s, x =>
            {
                Assert.That(faces.Length, Is.EqualTo(x.dice.Count), set);
                if (cards.Length > 0) SetHold117(x, cards);
                x.hand.currentResults.Clear(); x.hand.orderedLockedIds.Clear(); x.phase = "Selecting";
                for (int i = 0; i < x.dice.Count; i++)
                {
                    var face = x.dice[i].faces[faces[i] - 1];
                    x.hand.currentResults.Add(new DieHandState { dieId = x.dice[i].dieId, currentFaceId = face.faceId, currentPip = face.permanentPip, currentColor = face.baseColor, hasRolled = true, isLocked = true });
                    x.hand.orderedLockedIds.Add(x.dice[i].dieId);
                }
                edit?.Invoke(x);
            }).State;
        }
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
    }
}
