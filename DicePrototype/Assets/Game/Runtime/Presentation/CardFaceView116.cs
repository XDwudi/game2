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
        public const string HandbookTab = "星级与合成";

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
            => star == 2 ? UniqueWord + " · 不能重复持有" : UniqueWord + " · 不能重复持有，不能合成；可由首领奖励“" + UpgradeLootName(cfg) + "”升为" + DiamondWord;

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
        /// exact in thousandths); otherwise the usual two-decimal text of PlayerNumberFormat.</summary>
        public static string Times(BigInteger numerator, BigInteger denominator)
        {
            string value = Decimal3(numerator, denominator);
            if (value.StartsWith("≈", StringComparison.Ordinal)) return "≈×" + value.Substring(1);
            if (value.StartsWith("约 ", StringComparison.Ordinal)) return "约 ×" + value.Substring(2);
            return "×" + value;
        }
        /// <summary>A ratio with a third decimal only when it is exact in thousandths and not in hundredths ("1.375");
        /// every other value as PlayerNumberFormat.Ratio writes it.</summary>
        public static string Decimal3(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero) return "—";
            if (denominator.Sign < 0) { numerator = -numerator; denominator = -denominator; }
            var thousandths = BigInteger.DivRem(BigInteger.Abs(numerator) * 1000, denominator, out var remainder);
            if (!remainder.IsZero || (thousandths % 10).IsZero || thousandths >= BigInteger.Pow(10, 15)) return PlayerNumberFormat.Ratio(numerator, denominator);
            var whole = BigInteger.DivRem(thousandths, 1000, out var fraction);
            return (numerator.Sign < 0 ? "−" : "") + whole.ToString("N0", CultureInfo.InvariantCulture) + "." + ((int)fraction).ToString("000", CultureInfo.InvariantCulture);
        }

        // ---------------------------------------------------------------- the handbook page "星级与合成"
        /// <summary>
        /// The four sections of the handbook page (title, body): the star and the automatic merge, unique cards, the starting
        /// sets (each set's configured name and text) and endless mode (the won page's three lines, EndlessView116.OfferRules).
        /// </summary>
        public static string[][] HandbookPage(GameConfig cfg)
        {
            string copies = Numeral(cfg.diamondRules.mergeCopies), loot = UpgradeLootName(cfg);
            var sets = (cfg.startingSets ?? Array.Empty<StartingSetDefinition>()).Where(s => s != null)
                .Select(s => s.displayName + "：" + s.shortText);
            return new[]
            {
                new[] { "星级与自动合成", "卡牌有一星和" + DiamondWord + "两种星级。同名的一星卡（" + UniqueWord + "卡除外）凑满" + copies + "张时立刻自动合成一张" + DiamondWord
                    + "卡，留在最左边那张的位置：三张上不同的附魔都留在" + DiamondWord + "卡上（重复的折成金币），成长值取最高的一份。" + DiamondWord
                    + "卡的效果更强，不再合成，也不能再升级。一星卡的悬停说明里有它的" + PreviewTitle + "。" },
                new[] { UniqueWord + "卡", "整手乘法卡都是" + UniqueWord + "卡，卡面上有“" + UniqueWord + "”标签：不能重复持有，所以不能合成；只能由首领奖励“" + loot
                    + "”升为" + DiamondWord + "。持有时，商店和战利品不再给出同名的卡。" },
                new[] { "起始骰组", "开局的骰子由骰组决定：\n" + string.Join("\n", sets) },
                new[] { "无尽模式", "通关后可以进入无尽模式：\n" + string.Join("\n", EndlessView116.OfferRules.Select((rule, i) => (i + 1).ToString(CultureInfo.InvariantCulture) + ". " + rule)) },
            };
        }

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
