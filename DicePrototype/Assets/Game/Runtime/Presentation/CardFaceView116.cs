using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>
    /// v1.1.6 work package W7c (docs/specs/v116/briefs/W7C_CARD_FACE.md): what a card face, its hover and its details say
    /// about the star, the unique label, the enchantments and the diamond reading. Display only: the star is the
    /// instance's <c>star</c>, the enchantments its <c>Enchantments()</c> in the order gained, "unique" is
    /// <see cref="ControllerRules.IsUniqueController"/>, the held one-star copies are <see cref="ControllerRules.MergeCopies"/>
    /// and every reading comes from the rules (<see cref="ControllerRules.GrowthReading"/>,
    /// <see cref="ControllerRules.GrowthMultiplier"/>, <see cref="ControllerRules.TryGrowthReading"/>). A diamond's printed
    /// words come from the card-copy catalog's <c>diamond</c> object (W2T). The texts here are W7c drafts; CP1 decides.
    /// Pure logic (no Unity objects): the .NET presentation host compiles it too.
    /// </summary>
    public static class CardFaceView116
    {
        /// <summary>The catalog's <c>diamond</c> object of a card (CardText114.json, written by tools/v116_config.py).</summary>
        [Serializable]
        public sealed class DiamondText
        {
            public string faceValue, faceText, effect;
            public string[] tips, more;
        }
        /// <summary>One card of the catalog as the presentation host and the EditMode tests read it.</summary>
        [Serializable]
        public sealed class CatalogCard
        {
            public string id, faceValue, faceText, effect;
            public string[] tips, more;
            public DiamondText diamond;
        }
        [Serializable]
        public sealed class Catalog
        {
            public CatalogCard[] cards;
        }

        public const string DiamondWord = "钻石";
        public const string UniqueWord = "唯一";
        public const string PreviewTitle = "钻石效果预览";
        public const string HandbookTab = "卡牌与骰组";

        public static bool IsDiamond(ControllerInstance card) => card != null && card.star == 2;
        public static bool IsUnique(GameConfig cfg, string definitionId)
            => cfg != null && !string.IsNullOrEmpty(definitionId) && definitionId[0] == 'C' && ControllerRules.IsUniqueController(definitionId, cfg);

        /// <summary>Every enchantment of a card in the order it was gained (RULES_DELTA 11-a); empty without any.</summary>
        public static string[] Enchantments(ControllerInstance card)
            => card == null ? Array.Empty<string>() : card.Enchantments().Where(e => !string.IsNullOrEmpty(e) && e != "none").ToArray();

        /// <summary>
        /// "再有 1 张自动合成钻石" for a held one-star card that is not unique when the row holds one copy fewer of it than a
        /// merge takes (the rules' MergeCopies and diamondRules.mergeCopies); null otherwise (a shop or loot offer, a
        /// diamond, a unique card, a single copy, or a debug row holding more copies than a merge takes).
        /// </summary>
        public static string MergeHint(GameConfig cfg, IEnumerable<ControllerInstance> row, ControllerInstance card)
        {
            if (cfg == null || row == null || card == null || card.star != 1 || IsUnique(cfg, card.definitionId)) return null;
            var copies = ControllerRules.MergeCopies(row, card.definitionId, cfg);
            if (!copies.Any(c => c.instanceId == card.instanceId)) return null;
            int missing = cfg.diamondRules.mergeCopies - copies.Length;
            return missing == 1 ? "再有 1 张自动合成" + DiamondWord : null;
        }

        /// <summary>"三张同名自动合成" (the number is diamondRules.mergeCopies).</summary>
        public static string MergeRule(GameConfig cfg) => Numeral(cfg.diamondRules.mergeCopies) + "张同名自动合成";
        /// <summary>The heading of a one-star card's diamond preview: "钻石效果预览 · 三张同名自动合成", only the title for a
        /// unique card (it never merges; the unique line says how it becomes a diamond).</summary>
        public static string PreviewHeading(GameConfig cfg, bool unique) => unique ? PreviewTitle : PreviewTitle + " · " + MergeRule(cfg);
        /// <summary>The name of the boss loot that upgrades a card (config lootKinds L7).</summary>
        public static string UpgradeLootName(GameConfig cfg)
            => cfg?.lootKinds?.FirstOrDefault(l => l != null && l.id == GameConfig.DiamondLootKindId)?.displayName ?? "钻石升级";
        /// <summary>The unique line: a one-star card says how it can still become a diamond; a diamond only that it is unique.</summary>
        public static string UniqueNote(GameConfig cfg, int star)
            => star == 2 ? "只能有一张" : "只能有一张，所以不能合成；首领战利品“" + UpgradeLootName(cfg) + "”能把它升为" + DiamondWord;

        // ---------------------------------------------------------------- readings (the rules' numbers in the card's words)
        /// <summary>
        /// What a growth card or 昙花一现 reads now at a star, in the card's own words ("加成 +10.4", "得分 ×1.375", "基础分 +60",
        /// "牌型倍率 +16", C135's base per item, C148's per-roll bonus and its grown part); null for a card without such a
        /// reading. Every number is the rules': GrowthReading / GrowthMultiplier for the growth cards (the grown part halved
        /// first when <paramref name="halved"/>), TryGrowthReading for C141. The fixed parts of C135 and C148 are the
        /// parameters of the star read (ParametersFor), as the one-star text adds the one-star parameter.
        /// </summary>
        public static string GrowthReading(GameConfig cfg, string abilityId, int star, ControllerDynamicState state, bool halved)
        {
            if (cfg == null || string.IsNullOrEmpty(abilityId) || state == null) return null;
            if (abilityId == "C141")
                return ControllerRules.TryGrowthReading(cfg, abilityId, star, state, halved, out long left) ? "加成 " + Bonus(Math.Max(0, left)) : null;
            if (!ControllerRules.HasGrowth(abilityId)) return null;
            var source = new AbilitySource { abilityId = abilityId, star = star, state = state };
            if (ControllerRules.IsGrowthMultiplier(abilityId))
            {
                ControllerRules.GrowthMultiplier(cfg, source, halved, out var numerator, out var denominator);
                return "得分 " + Times(numerator, denominator);
            }
            long reading = ControllerRules.GrowthReading(cfg, source, halved);
            var p = cfg.Controller(abilityId).ParametersFor(star);
            if (ControllerRules.IsGrowthBase(abilityId)) return "基础分 +" + reading.ToString(CultureInfo.InvariantCulture);
            if (ControllerRules.IsGrowthHandAdd(abilityId)) return "牌型倍率 " + Bonus(reading);
            if (ControllerRules.IsGrowthPerItemBase(abilityId)) return "基础分 +" + checked(p.baseAddPerItem + reading).ToString(CultureInfo.InvariantCulture);
            if (abilityId == "C148") return "每剩1次投掷 " + Bonus(p.additivePerUnusedRoll100) + "，另 " + Bonus(reading);
            return "加成 " + Bonus(reading);
        }
        /// <summary>
        /// What a growth card has grown at a star ("+1.6", "+0.225", "+12"): the rules' reading of its state less the reading
        /// of the same card with nothing grown and no catch-up. Null for a card without growth.
        /// </summary>
        public static string GrowthGain(GameConfig cfg, string abilityId, int star, ControllerDynamicState state, bool halved)
        {
            if (cfg == null || string.IsNullOrEmpty(abilityId) || state == null || !ControllerRules.HasGrowth(abilityId)) return null;
            var now = new AbilitySource { abilityId = abilityId, star = star, state = state };
            var start = new AbilitySource { abilityId = abilityId, star = star, state = new ControllerDynamicState() };
            if (ControllerRules.IsGrowthMultiplier(abilityId))
            {
                ControllerRules.GrowthMultiplier(cfg, now, halved, out var n1, out var d1);
                ControllerRules.GrowthMultiplier(cfg, start, false, out var n0, out var d0);
                var gain = n1 * d0 - n0 * d1;
                return (gain.Sign < 0 ? "−" : "+") + Decimal3(BigInteger.Abs(gain), d1 * d0);
            }
            long units = checked(ControllerRules.GrowthReading(cfg, now, halved) - ControllerRules.GrowthReading(cfg, start, false));
            bool points = ControllerRules.IsGrowthBase(abilityId) || ControllerRules.IsGrowthPerItemBase(abilityId);
            return (units < 0 ? "−" : "+") + (points ? Math.Abs(units).ToString(CultureInfo.InvariantCulture) : PlayerNumberFormat.Ratio(Math.Abs(units), 100));
        }

        /// <summary>A bonus in hundredths with its sign: 1040 -> "+10.4".</summary>
        public static string Bonus(long amount100) => "+" + PlayerNumberFormat.Ratio(amount100, 100);
        /// <summary>A multiplier with up to three decimals when it is exact there ("×1.375"; the diamond growth multipliers are
        /// exact in thousandths); otherwise the usual two-decimal text. v1.1.6 (W7d, Q12): the rule lives in
        /// PlayerNumberFormat, so the score details and every other multiplier write it the same way.</summary>
        public static string Times(BigInteger numerator, BigInteger denominator) => PlayerNumberFormat.Times(numerator, denominator);
        /// <summary>A ratio with a third decimal only when it is exact in thousandths and not in hundredths ("1.375");
        /// every other value as PlayerNumberFormat.Ratio writes it. v1.1.6 (W7d): PlayerNumberFormat.Ratio itself.</summary>
        public static string Decimal3(BigInteger numerator, BigInteger denominator) => PlayerNumberFormat.Ratio(numerator, denominator);

        // ---------------------------------------------------------------- the handbook page "卡牌与骰组"
        /// <summary>The section of HandbookPage the starting sets' rows stand under.</summary>
        public const int HandbookSetsIndex = 2;
        /// <summary>
        /// The four sections of the handbook page (title, body): merging, unique cards, the starting sets (their rows are
        /// HandbookSets) and endless mode (the won page's three lines, EndlessView116.OfferRules).
        /// </summary>
        public static string[][] HandbookPage(GameConfig cfg)
        {
            string copies = Numeral(cfg.diamondRules.mergeCopies), loot = UpgradeLootName(cfg);
            return new[]
            {
                new[] { "合成" + DiamondWord + "卡", copies + "张同名的一星卡，立刻合成一张更强的" + DiamondWord + "卡。附魔都留下，重复的换成金币；成长取最高的一份。" },
                new[] { UniqueWord + "卡", "带“" + UniqueWord + "”标签的卡只能有一张，所以不能合成。首领战利品“" + loot + "”可以把它升为" + DiamondWord + "。" },
                new[] { "起始骰组", "骰组决定开局的骰子、特性和代价。特性整局有效，不占栏位，也不能卖。" + NewRunView116.ShopFocusText(cfg) },
                new[] { "无尽模式", "通关后可以接着打，会记下打到第几关。\n" + string.Join("\n", EndlessView116.OfferRules) },
            };
        }
        /// <summary>One row for each starting set: its name, its dice, and its trait and cost as the new-run panel writes them.</summary>
        public static string[][] HandbookSets(GameConfig cfg)
            => (cfg.startingSets ?? Array.Empty<StartingSetDefinition>()).Where(s => s != null)
                .Select(s => new[] { s.displayName, s.shortText, NewRunView116.TraitLine(cfg, s.id) + " · " + NewRunView116.CostLine(cfg, s.id)
                    + (NewRunView116.CapacityText(cfg, s.id).Length == 0 ? "" : " · " + NewRunView116.CapacityText(cfg, s.id)) }).ToArray();

        private static string Numeral(int n)
        {
            switch (n)
            {
                case 2: return "两";
                case 3: return "三";
                case 4: return "四";
                case 5: return "五";
                default: return n.ToString(CultureInfo.InvariantCulture) + " ";
            }
        }
    }
}
