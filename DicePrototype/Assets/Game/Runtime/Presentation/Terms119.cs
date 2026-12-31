using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>One rule word of the handbook: its picture, its name and what it means, a sentence a row.</summary>
    public sealed class Term119
    {
        public string id, group, icon, name;
        /// <summary>Example dice as Examples119 writes them, or null.</summary>
        public string dice;
        public string[] lines;
        /// <summary>The words by which a printed text uses the term.</summary>
        public string[] words = Array.Empty<string>();
    }

    /// <summary>
    /// V1.1.9 (docs/specs/v119/DEV_PLAN.md D): the rules by their words. A card says the word ("再计", "留池骰"); what it means is written
    /// here once. Every number comes from the configuration.
    /// </summary>
    public static class Terms119
    {
        public const string Score = "计分", Dice = "骰子", Cards = "卡牌", Stages = "关卡";
        public static readonly string[] Groups = { Score, Dice, Cards, Stages };
        public static string GroupIcon(string group) => group == Score ? "star" : group == Dice ? "dice" : group == Cards ? "card" : "flag";

        /// <param name="cycle">The button that shows the chapter: "查看本章" or, in endless mode, "查看本组".</param>
        public static Term119[] All(GameConfig cfg, StartingSetDefinition set, string cycle)
        {
            string Name(string id) => id[0] == 'C' ? cfg.Controller(id).displayName : id[0] == 'I' ? cfg.Consumable(id).displayName : cfg.Service(id).displayName;
            string Plus(long hundredths) => CardFaceView116.Bonus(hundredths);
            var risk = cfg.stages.First(stage => stage.riskEnabled); string focus = NewRunView116.ShopFocusText(cfg);
            string cultivation = string.Join("、", cfg.controllers.Where(c => c.isCultivation).Select(c => c.displayName));
            return new[]
            {
                new Term119 { id = "score", group = Score, icon = "star", name = "得分", lines = new[] { "从上往下依次相乘，最后去掉小数。" } },
                new Term119 { id = "base", group = Score, icon = "base", name = "基础分", dice = "r4* b2* b6*", words = new[] { "基础分", "计分 ×", "计分 +" },
                    lines = new[] { "提交的骰子，点数加在一起。", "卡牌的“基础分 +X”和“计分 +X”也加在这里。" } },
                new Term119 { id = "hand", group = Score, icon = "hand", name = "牌型倍率", dice = "r4* b4* b4* b2", words = new[] { "牌型倍率" },
                    lines = new[] { "看提交的骰子组成什么牌型。", "全红、全蓝的倍率也加在这里。", "在商店升级牌型，倍率更高。" } },
                new Term119 { id = "red", group = Score, icon = "drop", name = "红组", dice = "r4* r4* r4* b4", words = new[] { "红组" },
                    lines = new[] { "点数相同的红骰越多，得分乘得越多。", "只看最多的一组。", "和全红、全蓝分开算。" } },
                new Term119 { id = "add", group = Score, icon = "add", name = "加成", words = new[] { "加成" },
                    lines = new[] { "所有“加成 +X”先加在一起，再乘一次。", "例：+2、+1.5、+0.5 合计 4，得分就 ×5。" } },
                new Term119 { id = "mult", group = Score, icon = "mult", name = "得分倍率", words = new[] { "得分 ×", "得分倍率", "得分随机" },
                    lines = new[] { "写着“得分 ×N”的，每张各自乘一次。", "例：一张 ×2、一张 ×1.5，得分就 ×3。" } },
                new Term119 { id = "again", group = Score, icon = "again", name = "再计", dice = "r4* b2 b6", words = new[] { "再计" },
                    lines = new[] { "再计 1 次，这颗骰子的分就再加一遍。", "玻璃骰的 ×" + cfg.glassContributionMultiplier + " 也一起算。", "可以叠加很多次。", "牌型、红组和黄金面的加成不变。" } },
                new Term119 { id = "straight", group = Score, icon = "order", name = "顺子", dice = "b1* r2* b3* b4* b5*", words = new[] { "顺子" },
                    lines = new[] { cfg.minStraightLength + " 颗连续的点数；6 和 1 不相连。", "能和同点牌型一起算，倍率相加。" } },
                new Term119 { id = "scatter", group = Score, icon = "random", name = "散点", dice = "b1 r3 b6", words = new[] { "散点" },
                    lines = new[] { "没有组成任何牌型。", "红组和卡牌照样生效。" } },

                new Term119 { id = "pool", group = Dice, icon = "pool", name = "留池骰", dice = "b4 r4 | b2* r5*", words = new[] { "留池", "骰池" },
                    lines = new[] { "留在骰池、没有提交的骰子。", "它们不计分。", "有些卡牌会看它们的数量、点数和颜色。" } },
                new Term119 { id = "rolls", group = Dice, icon = "roll", name = "剩余投掷", words = new[] { "每剩 1 次投掷", "没用完的投掷", "剩余投掷" },
                    lines = new[] { "没用完的投掷也值钱：提交时每剩 1 次，基础分 +" + cfg.bonusPerUnusedRoll + "。" } },
                new Term119 { id = "gold", group = Dice, icon = "gold", name = "黄金面", dice = "r4g* b2 b6g*", words = new[] { "黄金", "镀金" },
                    lines = new[] { "提交时，每个黄金面加成 " + Plus(cfg.goldAdd100) + "。", "新镀金的面权重 +" + cfg.gildedFaceWeightDelta + "，更容易掷出。", "颜色不变。" } },
                new Term119 { id = "glass", group = Dice, icon = "glass", name = "玻璃骰", words = new[] { "玻璃" },
                    lines = new[] { "整颗骰子计分 ×" + cfg.glassContributionMultiplier + "。", "提交后有 " + cfg.glassBreakPercent + "% 会碎，碎掉就永久消失。", "没提交时不会碎。" } },
                new Term119 { id = "weight", group = Dice, icon = "weight", name = "权重", words = new[] { "权重", "掷出的概率", "对面的概率", "更容易掷出" },
                    lines = new[] { "权重越高，越容易掷出这一面，最高 " + cfg.maxFaceWeight + "。", "配重、镀金和一些卡牌会提高权重。", "右下角有小三角的面，更容易掷出。" } },
                new Term119 { id = "temp", group = Dice, icon = "clock", name = "临时骰", words = new[] { "临时骰" },
                    lines = new[] { "只在本关有，过关就消失。", "不占永久骰的数量，最多 " + cfg.maxTemporaryDice + " 颗；有的卡牌能提高。", "升级大牌型要看永久骰，临时骰不算。" } },
                new Term119 { id = "tray", group = Dice, icon = "submit", name = "提交栏", words = new[] { "提交栏" },
                    lines = new[] { "一次能提交几颗骰子，看提交栏有几格。", "开局 " + (cfg.initialSubmitCapacity + set.submitCapacityDelta) + " 格，最多 " + cfg.maxSubmitCapacity + " 格。" }.Concat(TraySets(cfg, set)).ToArray() },
                new Term119 { id = "set", group = Dice, icon = "dice", name = "起始骰组",
                    lines = new[] { "开局选一套，决定起始的骰子、特性和代价。" }.Concat(focus.Length == 0 ? new string[0] : new[] { focus }).ToArray() },
                new Term119 { id = "seal", group = Dice, icon = "cross", name = "封印", dice = "b6x r4 b2", words = new[] { "封印" },
                    lines = new[] { "被封印的骰子不计分。", "仍算牌型、颜色、红组和位置。" } },

                new Term119 { id = "grow", group = Cards, icon = "grow", name = "成长", words = new[] { "成长", "每次生效再", "以后再" },
                    lines = new[] { "有些卡牌会越来越强。", "提交时涨的，从下一手开始算。", "掷骰、用道具时涨的，这一手就算。", "卖掉就没了；同名的卡牌各自成长。" } },
                new Term119 { id = "cultivation", group = Cards, icon = "up", name = "养成卡", words = new[] { "养成卡" },
                    lines = new[] { "会永久改写骰面的卡牌。", "每改写 " + cfg.cultivationFacesPerSaleBonus + " 个面，卖价 +1，最多 +" + cfg.cultivationMaxSaleBonus + "。", "最左边的一张不占卡牌栏位。", "共有 " + cfg.controllers.Count(c => c.isCultivation) + " 张：" + cultivation + "。" } },
                new Term119 { id = "enchant", group = Cards, icon = "enchant", name = "附魔", words = new[] { "附魔" },
                    lines = new[] { "附在一张卡牌上的额外效果。", "卖掉这张卡牌，附魔也没了。" } },
                new Term119 { id = "diamond", group = Cards, icon = "diamond", name = CardFaceView116.DiamondWord, words = new[] { "钻石" },
                    lines = new[] { CardFaceView116.MergeRule(cfg) + "，变成更强的一张。", "附魔都留下，重复的换成金币。", "成长取最高的一份。" } },
                new Term119 { id = "unique", group = Cards, icon = "unique", name = CardFaceView116.UniqueWord, words = new[] { "唯一" },
                    lines = new[] { "这张卡只能有一张，所以不能合成。", "首领战利品“" + CardFaceView116.UpgradeLootName(cfg) + "”可以把它升为" + CardFaceView116.DiamondWord + "。" } },
                new Term119 { id = "slot", group = Cards, icon = "slot", name = "卡牌栏位", words = new[] { "栏位" },
                    lines = new[] { "开局 " + set.initialControllerSlots + " 个，最多 " + set.maxOrdinaryControllerSlots + " 个。", "带“不占栏位”附魔的卡牌不占。", "最左边的一张养成卡也不占。", "所有卡牌加起来最多 " + cfg.maxControllerInstances + " 张。" } },
                new Term119 { id = "off", group = Cards, icon = "ban", name = "失效", words = new[] { "失效" },
                    lines = new[] { "技能、附魔和成长都暂停，也不能被模仿。", "仍占栏位，仍算一张卡牌。", "“" + cfg.Modifier("B25").displayName + "”每手重新抽一张。" } },
                new Term119 { id = "trait", group = Cards, icon = "trait", name = "特性", words = new[] { "特性" },
                    lines = new[] { "起始骰组自带，整局有效。", "不占卡牌栏位，也不能卖。" } },

                new Term119 { id = "stage", group = Stages, icon = "flag", name = "每章三关", words = new[] { "高压关", "普通关" },
                    lines = new[] { "普通关、高压关、首领关各一。", "高压关可以接受挑战：目标 ×1.5，过关奖励从 " + risk.normalReward + " 变成 " + risk.riskReward + " 金币。" } },
                new Term119 { id = "boss", group = Stages, icon = "boss", name = "首领减益", words = new[] { "首领", "减益" },
                    lines = new[] { "首领关带一个减益，每章开始就定好。", "在商店的“" + cycle + "”里能看到。", "“" + Name("I08") + "”和“" + Name("C131") + "”可以解除，“" + Name("O09") + "”可以重抽。" } },
                new Term119 { id = "loot", group = Stages, icon = "gift", name = "战利品", words = new[] { "战利品" },
                    lines = new[] { "打过首领后，先选战利品，再进商店。", "也可以整组换成 " + cfg.lootGoldValue + " 金币。" } },
                new Term119 { id = "shop", group = Stages, icon = "shop", name = "商店", words = new[] { "商店", "货架" },
                    lines = new[] { "每过一关进一次商店，每次的货都不同。", "可以花金币刷新卡牌。" }
                        .Concat(set.shopFocusIds.Length == 0 ? new string[0] : new[] { "打完首领关，有 1 格只卖这套骰组用得上的卡。" }).ToArray() },
                new Term119 { id = "reward", group = Stages, icon = "coin", name = "过关金币", words = new[] { "过关奖励", "过关得", "过关时" },
                    lines = new[] { "过关奖励。", "没用完的提交次数，每次 " + cfg.goldPerUnusedSubmission + " 金币。", "再加上利息。" } },
                new Term119 { id = "interest", group = Stages, icon = "clock", name = "利息", words = new[] { "利息" },
                    lines = new[] { "每存 " + cfg.interestDivisor + " 金币，过关得 1 金币。", "每关最多 " + cfg.maxInterestPrincipal / cfg.interestDivisor + " 金币。", "“" + Name("O10") + "”和一些卡牌能提高。" } },
                new Term119 { id = "endless", group = Stages, icon = "endless", name = "无尽模式", words = new[] { "无尽" },
                    lines = new[] { "通关后可以接着打，会记下打到第几关。" }.Concat(EndlessView116.OfferRules).ToArray() },
            };
        }

        /// <summary>v1.2: the sets whose submission tray is longer, a sentence each. For the set of the run the number above has the
        /// cells already.</summary>
        private static IEnumerable<string> TraySets(GameConfig cfg, StartingSetDefinition own)
            => cfg.startingSets.Where(s => s.submitCapacityDelta > 0).Select(s => s.id == own.id ? "其中 " + s.submitCapacityDelta + " 格是" + s.displayName + "多给的。" : s.displayName + "多 " + s.submitCapacityDelta + " 格。");

        // The words that say most about a card first; "加成" and "基础分" are on most cards.
        private static readonly string[] Order =
        {
            "again", "pool", "cultivation", "grow", "red", "gold", "glass", "seal", "temp", "rolls", "straight", "scatter", "weight", "interest", "unique", "trait",
            "off", "boss", "loot", "reward", "endless", "stage", "tray", "slot", "shop", "enchant", "diamond", "hand", "mult", "add", "base"
        };
        /// <summary>The terms a text uses, the most telling first.</summary>
        public static Term119[] Of(IEnumerable<Term119> all, string text, int most, params string[] also)
            => all.Where(t => also.Contains(t.id) || t.words.Any(w => (text ?? "").IndexOf(w, StringComparison.Ordinal) >= 0))
                .OrderBy(t => { int i = Array.IndexOf(Order, t.id); return i < 0 ? Order.Length : i; }).Take(most).ToArray();
    }
}
