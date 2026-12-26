using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>What the independent review of V1.1.7 found (docs/specs/v117/Q1_REVIEW.md), one case per point that is seen on a page.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        /// <summary>Q1-2: a dashed place among the items is one that can still be opened. With three places open there is one row and
        /// none is left; with four, the fifth; with all five open, none, though the two rows have room for a sixth.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V117_Q1_ADashedItemPlaceCanStillBeOpened()
        {
            var shop = app.Config.shop; var errors = new List<string>(); var items = app.Config.consumables.Select(c => c.id).ToArray();
            for (int open = shop.initialConsumableOffers; open <= shop.maxConsumableOffers; open++)
            {
                var fixture = W14ShopFixture(false); fixture.shop.offers.RemoveAll(o => o.category == "consumable"); fixture.consumableOfferPurchases = open - shop.initialConsumableOffers;
                for (int i = 0; i < open; i++) AddBoundaryOffer(fixture, "q1-" + items[i], "consumable", items[i]);
                yield return W14Load(fixture); yield return NoToast117();
                var dashed = app.canvas.GetComponentsInChildren<RectTransform>(false).Where(t => t.name.StartsWith("ClosedItemSlot117_", StringComparison.Ordinal)).Select(t => t.name).ToArray();
                int row = open <= 3 ? 3 : shop.maxConsumableOffers;
                if (!dashed.SequenceEqual(Enumerable.Range(open, row - open).Select(i => "ClosedItemSlot117_" + i))) errors.Add(open + " places open: dashed " + string.Join(", ", dashed));
                CheckZones117("q1-items-" + open, errors); yield return TraitShot117("q1-items-" + open);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>Q1, the doubtful point: the table under a settlement that is drawn again from the save shows the cards as the last
        /// hand met them, and the trait of the same moment (顺水推舟 grew with that very hand).</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V117_Q1_ASavedSettlementShowsTheTraitAsTheHandMetIt()
        {
            PlayerPrefs.SetInt("reduced", 1);
            var s = new GameSession(app.Config, new MemorySaveStore(), TraitHand117("ladder", TraitHands117.Single(r => r.set == "ladder").hit)); Core116(s, CommandKind.Submit);
            if (!s.State.stage.qualified) s = Qualified116(s.State); Core116(s, CommandKind.EndStage); Assert.That(s.State.phase, Is.EqualTo("StageSettlement"));
            string met = TraitView117.Reading(app.Config, s.State.lastSubmission.snapshot.trait, false), grown = TraitView117.Reading(app.Config, s.State.trait, false); Assert.That(met, Is.Not.EqualTo(grown), "the hand made it grow");
            SaveNormal116(s.State); yield return LoadBootstrap(); Click("ContinueRun");
            Transform table = null; double limit = Time.realtimeSinceStartupAsDouble + 5;
            while ((table = app.canvas.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SavedSettlementBoardStaging07")) == null && Time.realtimeSinceStartupAsDouble < limit) yield return null;
            Assert.That(table, Is.Not.Null, "the table is drawn again"); Assert.That(app.SettlementBackdropFromHistory07, Is.True);
            var card = table.GetComponentsInChildren<Button>(true).Single(b => b.name == GameApp.TraitCardName117);
            Assert.That(card.GetComponentsInChildren<TextMeshProUGUI>(true).Where(t => t.name.StartsWith("State", StringComparison.Ordinal)).Select(t => t.text), Is.EqualTo(new[] { met }));
            yield return Art073Settle(.5f); yield return TraitShot117("q1-saved-settlement");
        }
    }
}
