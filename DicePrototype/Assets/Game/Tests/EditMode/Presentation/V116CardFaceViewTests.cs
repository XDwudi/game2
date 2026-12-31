using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.6 work package W7c (docs/specs/v116/briefs/W7C_CARD_FACE.md; acceptance W7C-1 to W7C-5): what the card face, its
    /// hover, its details and the handbook say about stars, unique cards, enchantments and diamond readings
    /// (CardFaceView116). Every reading is checked against the rules' own numbers (ControllerRules), worked out here with
    /// decimal arithmetic rather than through the display code; every text against the configuration and the card-copy
    /// catalog. Pure logic (no Unity objects); runs in the .NET presentation host as well.
    /// </summary>
    public sealed class V116CardFaceViewTests
    {
        private GameConfig cfg;
        private CardFaceView116.Catalog catalog;
        [SetUp] public void Setup()
        {
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate();
            catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/CardText114.json")));
        }
        private static ControllerInstance Card(string id, int star, string instance = null, params string[] enchants)
        {
            var c = new ControllerInstance { definitionId = id, instanceId = instance ?? "ITEM_" + id, star = star, state = new ControllerDynamicState() };
            c.SetEnchantments(enchants); return c;
        }
        /// <summary>The 35 cards with a growth or countdown reading: every growth card and 昙花一现.</summary>
        private string[] GrowthCards => cfg.controllers.Select(c => c.id).Where(id => ControllerRules.HasGrowth(id) || id == "C141").ToArray();

        // ---------------------------------------------------------------- W7C-1: the diamond words
        /// <summary>W7C-1: every card of the configuration has its diamond words in the catalog (the face reads them as they
        /// are), and the one-star words differ from them where the diamond is stronger in number.</summary>
        [Test] public void W7C_1_EveryCardHasItsDiamondWordsInTheCatalog()
        {
            var byId = catalog.cards.ToDictionary(c => c.id);
            Assert.That(byId.Keys, Is.EquivalentTo(cfg.controllers.Select(c => c.id)));
            foreach (var card in catalog.cards)
            {
                Assert.That(card.diamond, Is.Not.Null, card.id);
                foreach (string field in new[] { card.diamond.faceValue, card.diamond.faceText, card.diamond.effect })
                    Assert.That(field, Is.Not.Null.And.Not.Empty, card.id);
                Assert.That(card.diamond.tips, Is.Not.Null, card.id); Assert.That(card.diamond.more, Is.Not.Null, card.id);
            }
            // The three-decimal face of the unique growth multipliers is written as it is (W2T_NOTES 7.4).
            foreach (string id in new[] { "C54", "C58", "C100", "C125" }) Assert.That(byId[id].diamond.faceValue, Is.EqualTo("得分 ×1.375 ▲"), id);
            Assert.That(byId["C01"].diamond.faceValue, Is.EqualTo("金币 +4"));
        }

        // ---------------------------------------------------------------- W7C-2: the enchantments
        /// <summary>W7C-2: the face lists every enchantment in the order gained (RULES_DELTA 11-a) - none, one, three, five.</summary>
        [Test] public void W7C_2_EveryEnchantmentInTheOrderGained()
        {
            Assert.That(CardFaceView116.Enchantments(Card("C56", 1)), Is.Empty);
            Assert.That(CardFaceView116.Enchantments(Card("C56", 1, null, "mult2")), Is.EqualTo(new[] { "mult2" }));
            Assert.That(CardFaceView116.Enchantments(Card("C56", 2, null, "roll1", "base10", "slotless")), Is.EqualTo(new[] { "roll1", "base10", "slotless" }));
            var five = Card("C56", 2, null, "submit1", "mult2", "roll1", "slotless", "base10");
            Assert.That(CardFaceView116.Enchantments(five), Is.EqualTo(five.Enchantments()));
            Assert.That(CardFaceView116.Enchantments(five), Is.EqualTo(new[] { "submit1", "mult2", "roll1", "slotless", "base10" }));
            Assert.That(CardFaceView116.Enchantments(null), Is.Empty);
        }

        // ---------------------------------------------------------------- W7C-3: hover and details
        /// <summary>
        /// W7C-3: the four cases of the hover and the details. A one-star card that is not unique previews its diamond with
        /// "三张同名自动合成"; a unique one-star card says it cannot be held twice or merged and how it becomes a diamond; a
        /// diamond is named a diamond and has no preview; two held one-star copies both say "再有 1 张自动合成钻石" (the rules'
        /// MergeCopies), and nothing else does: one copy, a diamond beside a copy, a unique card, an offer, a debug row of three.
        /// </summary>
        [Test] public void W7C_3_TheHoverAndDetailWordsOfTheFourCases()
        {
            Assert.That(cfg.diamondRules.mergeCopies, Is.EqualTo(3));
            Assert.That(CardFaceView116.PreviewHeading(cfg, false), Is.EqualTo("钻石效果预览 · 三张同名自动合成"));
            Assert.That(CardFaceView116.PreviewHeading(cfg, true), Is.EqualTo("钻石效果预览"));
            string loot = cfg.Loot(GameConfig.DiamondLootKindId).displayName;
            Assert.That(loot, Is.EqualTo("钻石升级"));
            Assert.That(CardFaceView116.UniqueNote(cfg, 1), Is.EqualTo("只能有一张，所以不能合成；首领战利品“钻石升级”能把它升为钻石"));
            Assert.That(CardFaceView116.UniqueNote(cfg, 2), Is.EqualTo("只能有一张"));
            Assert.That(CardFaceView116.IsUnique(cfg, "C54") && CardFaceView116.IsUnique(cfg, "C149") && !CardFaceView116.IsUnique(cfg, "C56") && !CardFaceView116.IsUnique(cfg, "C45"), Is.True);
            Assert.That(cfg.shop.uniqueControllerIds.Count(id => CardFaceView116.IsUnique(cfg, id)), Is.EqualTo(29));

            var a = Card("C56", 1, "A"); var b = Card("C56", 1, "B"); var other = Card("C08", 1, "O");
            var row = new List<ControllerInstance> { a, other, b };
            Assert.That(CardFaceView116.MergeHint(cfg, row, a), Is.EqualTo("再有 1 张自动合成钻石"));
            Assert.That(CardFaceView116.MergeHint(cfg, row, b), Is.EqualTo("再有 1 张自动合成钻石"));
            Assert.That(CardFaceView116.MergeHint(cfg, row, other), Is.Null, "a single copy");
            var diamond = Card("C56", 2, "D"); var withDiamond = new List<ControllerInstance> { diamond, a };
            Assert.That(CardFaceView116.MergeHint(cfg, withDiamond, a), Is.Null, "a diamond is not a one-star copy");
            Assert.That(CardFaceView116.MergeHint(cfg, row.Append(diamond), diamond), Is.Null, "a diamond never merges");
            var unique = Card("C54", 1, "U"); var unique2 = Card("C54", 1, "V");
            Assert.That(CardFaceView116.MergeHint(cfg, new[] { unique, unique2 }, unique), Is.Null, "a unique card never merges (debug rows may hold two)");
            var offer = Card("C56", 1, "OFFER");
            Assert.That(CardFaceView116.MergeHint(cfg, row, offer), Is.Null, "an offer is not held");
            var three = new[] { a, b, Card("C56", 1, "C") };
            Assert.That(CardFaceView116.MergeHint(cfg, three, a), Is.Null, "a debug row of three copies does not merge");
            var dead = Card("C56", 1, "X"); dead.alive = false;
            Assert.That(CardFaceView116.MergeHint(cfg, new[] { a, dead }, a), Is.Null, "a destroyed copy does not count");
        }

        // ---------------------------------------------------------------- W7C-4 (U03): the 35 diamond readings
        private static string Dec(decimal value)
        {
            string s = Math.Abs(value).ToString("#,0.###", CultureInfo.InvariantCulture);
            return (value < 0 ? "−" : "") + s;
        }
        /// <summary>The words a card prints for a diamond reading, written from the rules' number in this test.</summary>
        private string Expected(string id, ControllerDynamicState state, bool halved)
        {
            var p = cfg.Controller(id).ParametersFor(2);
            if (id == "C141") { Assert.That(ControllerRules.TryGrowthReading(cfg, id, 2, state, halved, out long left), Is.True); return "加成 +" + Dec(Math.Max(0, left) / 100m); }
            var source = new AbilitySource { abilityId = id, star = 2, state = state };
            if (ControllerRules.IsGrowthMultiplier(id))
            {
                ControllerRules.GrowthMultiplier(cfg, source, halved, out var n, out var d);
                return "得分 ×" + Dec((decimal)n / (decimal)d);
            }
            long r = ControllerRules.GrowthReading(cfg, source, halved);
            if (ControllerRules.IsGrowthBase(id)) return "基础分 +" + r;
            if (ControllerRules.IsGrowthHandAdd(id)) return "牌型倍率 +" + Dec(r / 100m);
            if (ControllerRules.IsGrowthPerItemBase(id)) return "基础分 +" + (p.baseAddPerItem + r);
            if (id == "C148") return "每剩1次投掷 +" + Dec(p.additivePerUnusedRoll100 / 100m) + "，另 +" + Dec(r / 100m);
            return "加成 +" + Dec(r / 100m);
        }
        /// <summary>
        /// W7C-4 (U03), card by card: the 35 growth and countdown cards as diamonds - nothing grown, grown with a catch-up,
        /// and the same under the boss effect that halves the grown part - print the rules' diamond reading. The reading is
        /// the diamond one (four times the one-star reading for a card that is not unique, 1 + 1.5 x (g - 1) for a unique
        /// growth multiplier), and it is what the face, the hover and the details show (they all ask CardFaceView116).
        /// </summary>
        [Test] public void W7C_4_U03_EachGrowthCardsDiamondPrintsTheRulesDiamondReading()
        {
            var cards = GrowthCards;
            Assert.That(cards, Has.Length.EqualTo(35));
            Assert.That(cards.Count(id => ControllerRules.IsGrowthMultiplier(id)), Is.EqualTo(4));
            int checkedStates = 0;
            foreach (string id in cards)
            {
                var states = id == "C141"
                    ? new[] { new ControllerDynamicState(), new ControllerDynamicState { growth = 1 }, new ControllerDynamicState { growth = 3 } }
                    : new[] { new ControllerDynamicState(), new ControllerDynamicState { growth = 37, growthCatchup = 20 }, new ControllerDynamicState { growth = 140 } };
                foreach (var state in states)
                foreach (bool halved in new[] { false, true })
                {
                    string shown = CardFaceView116.GrowthReading(cfg, id, 2, state, halved);
                    Assert.That(shown, Is.EqualTo(Expected(id, state, halved)), id + " growth " + state.growth + " catch-up " + state.growthCatchup + " halved " + halved);
                    checkedStates++;
                    // The diamond reading itself, against the one-star reading of the same state.
                    if (id == "C141")
                    {
                        ControllerRules.TryGrowthReading(cfg, id, 1, state, halved, out long one); ControllerRules.TryGrowthReading(cfg, id, 2, state, halved, out long two);
                        Assert.That(two, Is.EqualTo(4 * one), id);
                    }
                    else if (ControllerRules.IsGrowthMultiplier(id))
                    {
                        long g = ControllerRules.GrowthValue(cfg, id, state, halved);
                        ControllerRules.GrowthMultiplier(cfg, new AbilitySource { abilityId = id, star = 2, state = state }, halved, out var n, out var d);
                        Assert.That((decimal)n / (decimal)d, Is.EqualTo(1 + 1.5m * (g / 100m - 1)), id);
                    }
                    else
                    {
                        long one = ControllerRules.GrowthValue(cfg, id, state, halved);
                        Assert.That(ControllerRules.GrowthReading(cfg, new AbilitySource { abilityId = id, star = 2, state = state }, halved), Is.EqualTo(4 * one), id);
                        if (one != 0) Assert.That(shown, Is.Not.EqualTo(CardFaceView116.GrowthReading(cfg, id, 1, state, halved)), id + ": the diamond does not print the one-star reading");
                    }
                }
            }
            Assert.That(checkedStates, Is.EqualTo(35 * 3 * 2));
            // Examples written out (W2T_NOTES 7.4: ×1.375 and +0.225 print as they are).
            Assert.That(CardFaceView116.GrowthReading(cfg, "C54", 2, new ControllerDynamicState(), false), Is.EqualTo("得分 ×1.375"));
            Assert.That(CardFaceView116.GrowthReading(cfg, "C54", 2, new ControllerDynamicState { growth = 15 }, false), Is.EqualTo("得分 ×1.6"));
            Assert.That(CardFaceView116.GrowthReading(cfg, "C56", 2, new ControllerDynamicState { growth = 40 }, false), Is.EqualTo("加成 +5.6"));
            Assert.That(CardFaceView116.GrowthReading(cfg, "C55", 2, new ControllerDynamicState { growth = 9 }, false), Is.EqualTo("基础分 +84"));
            Assert.That(CardFaceView116.GrowthReading(cfg, "C141", 2, new ControllerDynamicState { growth = 1 }, false), Is.EqualTo("加成 +12"));
            Assert.That(CardFaceView116.GrowthReading(cfg, "C01", 2, new ControllerDynamicState(), false), Is.Null, "a card without a reading");
        }

        /// <summary>W7C-4: what a diamond has grown, in its own reading ("已成长"): its reading less the reading with nothing grown.</summary>
        [Test] public void W7C_4_TheGrownPartOfADiamondIsInItsOwnReading()
        {
            Assert.That(CardFaceView116.GrowthGain(cfg, "C56", 2, new ControllerDynamicState { growth = 40 }, false), Is.EqualTo("+1.6"));
            Assert.That(CardFaceView116.GrowthGain(cfg, "C56", 1, new ControllerDynamicState { growth = 40 }, false), Is.EqualTo("+0.4"));
            Assert.That(CardFaceView116.GrowthGain(cfg, "C54", 2, new ControllerDynamicState { growth = 15 }, false), Is.EqualTo("+0.225"));
            Assert.That(CardFaceView116.GrowthGain(cfg, "C55", 2, new ControllerDynamicState { growth = 9, growthCatchup = 3 }, false), Is.EqualTo("+48"));
            Assert.That(CardFaceView116.GrowthGain(cfg, "C55", 2, new ControllerDynamicState { growth = 9, growthCatchup = 3 }, true), Is.EqualTo("+28"), "the grown part halved first (4 x (3 + 4))");
            Assert.That(CardFaceView116.GrowthGain(cfg, "C01", 2, new ControllerDynamicState(), false), Is.Null);
            Assert.That(CardFaceView116.Times(11, 8), Is.EqualTo("×1.375"));
            Assert.That(CardFaceView116.Times(3, 2), Is.EqualTo("×1.5"));
            Assert.That(CardFaceView116.Times(1, 3), Is.EqualTo("≈×0.33"));
            Assert.That(CardFaceView116.Decimal3(12167, 1000), Is.EqualTo("12.167"));
            Assert.That(CardFaceView116.Decimal3(27225, 10000), Is.EqualTo("≈2.72"), "four decimals stay the two-decimal rounding");
        }

        // ---------------------------------------------------------------- W7C-5: the handbook page
        /// <summary>W7C-5: the page "星级与合成" has its four sections; the starting sets are the seven configured names and texts;
        /// the endless lines are the won page's three (W7a).</summary>
        [Test] public void W7C_5_TheHandbookPageHasItsFourSections()
        {
            var page = CardFaceView116.HandbookPage(cfg);
            Assert.That(page.Select(r => r[0]), Is.EqualTo(new[] { "合成钻石卡", "唯一卡", "起始骰组", "无尽模式" }));
            Assert.That(page[0][1], Does.Contain("三张同名的一星卡").And.Contain("钻石卡").And.Contain("成长取最高的一份"));
            Assert.That(page[1][1], Does.Contain("带“唯一”标签").And.Contain("只能有一张").And.Contain("“钻石升级”"));
            Assert.That(cfg.startingSets, Has.Length.EqualTo(7)); // v1.1.7 (RULES_DELTA v117 4; T-108)
            // V1.1.8: the sets are their own rows (name, dice, trait and cost), not lines of the section's paragraph.
            var sets = CardFaceView116.HandbookSets(cfg); Assert.That(sets, Has.Length.EqualTo(7));
            for (int i = 0; i < 7; i++) Assert.That((sets[i][0], sets[i][1]), Is.EqualTo((cfg.startingSets[i].displayName, cfg.startingSets[i].shortText)), cfg.startingSets[i].id);
            // v1.1.7 (review Q1-3): each line goes on with the set's trait and its cost, so no two sets read the same.
            Assert.That(sets.Select(r => r[1] + r[2]).Distinct().Count(), Is.EqualTo(7));
            for (int i = 0; i < 7; i++) Assert.That(sets[i][2], Is.EqualTo(NewRunView116.TraitLine(cfg, cfg.startingSets[i].id) + " · " + NewRunView116.CostLine(cfg, cfg.startingSets[i].id) + (cfg.startingSets[i].id == "ladder" ? " · 提交栏多 1 格" : ""))); // v1.2 (RULES_DELTA v12 6-b; T-219)
            Assert.That(page[2][1], Does.Contain("除标准骰组外，打完首领关，商店有 1 格只卖这套骰组用得上的卡。")); // v1.2 (RULES_DELTA v12 5, 6-b)
            Assert.That(page[2][1], Does.Contain("特性整局有效，不占栏位，也不能卖。"));
            foreach (string rule in EndlessView116.OfferRules) Assert.That(page[3][1].Split('\n'), Does.Contain(rule));
            Assert.That(page.Concat(sets).SelectMany(r => r).Any(t => t.Contains("调试") || t.Contains("周期") || t.Contains("槽")), Is.False, "no developer or retired word");
        }
    }
}
