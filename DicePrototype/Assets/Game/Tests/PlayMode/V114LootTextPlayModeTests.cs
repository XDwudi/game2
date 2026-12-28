using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [UnityTest]
        public IEnumerator PLAY_V114_N1_L5RankTextAtStageReceiptAndRewardMatchesGeneratedDice()
        {
            string expected = app.Config.Loot("L5").details;
            // v1.1.5: the L5 text is unchanged (TEST_CHANGES T-020). p1.1.6 (v116 TEST_CHANGES P-03): the L5 definition is
            // field for field the p1.1.5 one (checked against ad76e25c7). p1.1.7 (RULES_DELTA v117 2.5-e): one sentence joined it,
            // pinned below. N1-E 5: no version is pinned any more; the states of this test carry the configuration's own.
            // V1.1.8 (TEXT_GUIDE): the same rules in short rows; ties and the eight-sided dice are seen on the dice offered.
            Assert.That(expected, Does.Contain("精铸、朱红、琉璃都是整颗同点，点数按你骰面上最多的几种定"));
            Assert.That(expected, Does.Contain("精铸两面金，朱红全红，琉璃是玻璃骰"));
            Assert.That(expected, Does.Contain("永久骰满 8 颗时，领 1 颗要换掉 1 颗"));
            Assert.That(expected, Does.Contain("鎏金六面全金"));
            var audit = new AppendixRun();
            var stage = NewBoundaryFixture("w114-l5-stage");
            stage.cycles[0].modifierId = "B11";
            stage.cycles[0].lootKind = "L5"; Assert.That(stage.configVersion, Is.EqualTo(app.Config.configVersion));
            yield return LoadBoundaryFixture(stage);
            ResumeBoundaryFixture();
            app.ApplyTheme11(GameTheme.DefaultId);
            yield return W11Settle();
            var stageHit = W14Main.Find("CycleCard2/LootDetails16");
            Assert.That(stageHit, Is.Not.Null);
            yield return TipAppendix(stageHit);
            // V1.1.9 (DEV_PLAN C): the rules a row each, on the stage card's hover, the receipt's and the loot page.
            ReadTips119(audit, "L5", "stage", FindActive<RectTransform>("ContentTooltip"), app.Config.Loot("L5").details);
            yield return EndTipAppendix(stageHit);

            // This fixture plays three stages via GameSession and contains only permanent fours.
            // It reaches a genuine boss receipt and generates the candidates only on Continue.
            yield return LoadBoundaryFixture(BeforeBossLoot15("L5"));
            ResumeBoundaryFixture();
            FinalOptions07("Instant", false);
            app.ApplyTheme11(GameTheme.DefaultId);
            if (app.SettlementRevealPlaying07) app.SkipVisual();
            yield return W11Settle();
            var receiptHit = FindActive<RectTransform>("LootHover15");
            yield return TipAppendix(receiptHit);
            ReadTips119(audit, "L5", "receipt", FindActive<RectTransform>("ContentTooltip"), app.Config.Loot("L5").details);
            yield return EndTipAppendix(receiptHit);
            Click("SettlementContinue");
            yield return WaitForIdle();
            yield return W11Settle();
            Assert.That(app.LootPage15, Is.True);
            ReadTips119(audit, "L5", "reward", FindActive<RectTransform>("LootInfo15"), app.Config.Loot("L5").details, "LootDetails15_", "LootDetails15");
            TestContext.Out.WriteLine(JsonUtility.ToJson(audit, true));
            Assert.That(audit.fields.Count, Is.EqualTo(3 * app.Config.Loot("L5").details.Split('；').Length));
            FinishAppendix(audit);

            var dice = app.Session.State.shop.offers.Where(o => o.groupId == "LOOT" && o.category == "new_die")
                .Select(o => o.die).ToArray();
            Assert.That(dice.Length, Is.EqualTo(3));
            foreach (var die in dice)
            {
                var pips = die.faces.Select(f => f.permanentPip).ToArray();
                if (die.faces.All(f => f.isGold))
                    Assert.That(pips, Is.EquivalentTo(Enumerable.Range(1, 6)));
                else
                    Assert.That(pips, Is.EqualTo(Enumerable.Repeat(4, 6)), "Every same-pip candidate reuses the last available rank.");
            }
        }
    }
}
