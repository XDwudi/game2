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
            Assert.That(expected, Does.Contain("点数是 7、8 时做成八面骰"));
            Assert.That(expected, Does.Contain("你永久骰面出现最多、第二多、第三多的点数"));
            Assert.That(expected, Does.Contain("并列时大点数优先，种类不够就沿用最后一名"));
            Assert.That(expected, Does.Contain("永久骰已满 8 颗时，领新骰要换掉一颗"));
            Assert.That(expected, Does.Contain("鎏金六面全金，不占同点骰的名次"));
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
            ReadAppendix(audit, "L5", "stage", FindActive<RectTransform>("ContentTooltip"), "Description", expected);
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
            ReadAppendix(audit, "L5", "receipt", FindActive<RectTransform>("ContentTooltip"), "State", expected);
            yield return EndTipAppendix(receiptHit);
            Click("SettlementContinue");
            yield return WaitForIdle();
            yield return W11Settle();
            Assert.That(app.LootPage15, Is.True);
            ReadAppendix(audit, "L5", "reward", FindActive<RectTransform>("LootInfo15"), "LootDetails15", expected);
            TestContext.Out.WriteLine(JsonUtility.ToJson(audit, true));
            Assert.That(audit.fields.Count, Is.EqualTo(3));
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
