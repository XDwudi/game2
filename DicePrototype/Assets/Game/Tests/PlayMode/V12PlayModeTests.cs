using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>V1.2 (docs/specs/v12/DEV_PLAN.md, acceptance A10): what the rules of this version changed on the pages.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        /// <summary>The 23 cards whose rules changed (docs/specs/v12/RULES_DELTA.md, sections 2 and 3).</summary>
        private static readonly string[] Changed12 =
        {
            "C06", "C19", "C27", "C46", "C49", "C50", "C57", "C63", "C69", "C70", "C76", "C91",
            "C102", "C104", "C105", "C108", "C135", "C137", "C142", "C146", "C148", "C153", "C161",
        };
        /// <summary>The places of the tray, from the left: as many as the submission takes, side by side in the window, each at least 40 px.</summary>
        private void CheckTray12(int places, string scope, List<string> errors)
        {
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < places; i++) if (!HasActive("Slot" + i)) { errors.Add(scope + ": place " + (i + 1) + " is missing"); return; }
            if (HasActive("Slot" + places)) errors.Add(scope + ": more than " + places + " places");
            var boxes = Enumerable.Range(0, places).Select(i => V06ScreenRect(FindActive<RectTransform>("Slot" + i))).ToArray();
            for (int i = 0; i < places; i++)
            {
                if (boxes[i].width < 39.5f || boxes[i].height < 39.5f) errors.Add(scope + ": place " + (i + 1) + " is " + boxes[i].size);
                if (!Inside115(boxes[i], new Rect(0, 0, Screen.width, Screen.height))) errors.Add(scope + ": place " + (i + 1) + " leaves the window");
                if (i > 0 && (boxes[i].xMin < boxes[i - 1].xMax - 1 || W13Overlap(boxes[i - 1], boxes[i]))) errors.Add(scope + ": places " + i + " and " + (i + 1) + " overlap");
            }
        }

        /// <summary>A10: the changed cards at one star and as diamonds, five at a time beside the ladder set's trait, and the set's sixth place in
        /// the tray, empty and with a straight of six in it: in the six styles every word whole and nothing over anything.</summary>
        [UnityTest, Timeout(1200000)] public IEnumerator PLAY_V12_A10_TheChangedCardsAndTheSixthPlaceAreWholeInSixStyles()
        {
            AssertWindow116(); PlayerPrefs.SetInt("reduced", 1); var errors = new List<string>(); int faces = 0;
            yield return WithShopStyles117(Run);
            Assert.That(faces, Is.EqualTo(2 * ScreenThemes24.Length * Changed12.Length)); Assert.That(errors, Is.Empty, string.Join("\n", errors));
            IEnumerator Run()
            {
                foreach (int star in new[] { 1, 2 })
                    for (int from = 0; from < Changed12.Length; from += 5)
                    {
                        string[] some = Changed12.Skip(from).Take(5).ToArray(); string part = "star" + star + "-" + (from / 5 + 1);
                        yield return ContinueFormal116(SetAt117("ladder", "Play", 1, some.Select(id => star == 2 ? id + "*" : id).ToArray()).State); app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117();
                        foreach (string theme in ScreenThemes24)
                        {
                            yield return InStyle117(theme); yield return NoToast117(); string scope = part + " " + theme; var held = HeldCards117(); Assert.That(held.Length, Is.EqualTo(some.Length), scope);
                            CheckTraitCard117(scope, errors); CheckTray12(6, scope, errors);
                            for (int i = 0; i < held.Length; i++)
                            {
                                faces++; string name = app.Config.Controller(some[i]).displayName; WholeTexts117(held[i], scope + " " + some[i], errors);
                                if (!held[i].GetComponentsInChildren<TextMeshProUGUI>(false).Any(t => t.text == name)) errors.Add(scope + " " + some[i] + ": has not its name " + name);
                            }
                            yield return Shot119("v12-cards-" + part + "-" + theme);
                        }
                    }
                yield return ContinueFormal116(TraitHand117("ladder", new[] { 1, 1, 4, 1, 4, 6 }, null, "C142", "C159")); app.SkipVisual(); yield return Art073Settle(1f); yield return NoToast117();
                Assert.That(app.Session.State.hand.orderedLockedIds.Count, Is.EqualTo(6));
                foreach (string theme in ScreenThemes24)
                {
                    yield return InStyle117(theme); yield return NoToast117(); CheckTray12(6, "six dice " + theme, errors);
                    for (int i = 0; i < 6; i++) WholeTexts117(FindActive<RectTransform>("Slot" + i), "six dice " + theme + " place " + (i + 1), errors);
                    yield return Shot119("v12-six-" + theme);
                }
            }
        }
    }
}
