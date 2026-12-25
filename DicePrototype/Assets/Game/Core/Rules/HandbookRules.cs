using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCraft.Core
{
    public sealed class HandbookRow
    {
        public string handId, category, displayName, condition, example, stackingRule, formReason, upgradeReason;
        public int level, maxLevel, baseMult100, incrementPerLevel100, currentMult100, minimumDice;
        // v1.1.5: a colour row is a term of the hand multiplier in hundredths (baseAdd100 / addPerLevel100 / currentAdd100);
        // its three hand multiplier fields stay 0.
        public int baseAdd100, addPerLevel100, currentAdd100;
        public bool canForm, upgradeEligible;
    }
    public static class HandbookRules
    {
        public static int MinimumDice(string id, IEnumerable<ControllerInstance> controllers, GameConfig cfg, MimicBinding[] bindings = null, TraitState trait = null)
        {
            if (id == "all_blue" || id == "all_red") return 1;
            // v1.1.5 (RULES_DELTA 3.1): every effective C29 source shortens the straight, down to C29's floor.
            return id == "straight" ? HandEvaluator.RequiredStraightLength(cfg, ControllerRules.ResolveSources(controllers.ToArray(), bindings, null, trait).Count(s => s.abilityId == "C29")) : cfg.Hand(id).minSubmittedDice;
        }
        public static HandbookRow[] Build(GameConfig cfg, IEnumerable<HandLevel> levels, IEnumerable<ControllerInstance> controllers, int capacity, int permanentDiceCount, int activeDiceCount)
            => Build(cfg, levels, Array.Empty<HandLevel>(), controllers, capacity, permanentDiceCount, activeDiceCount);
        /// <param name="trait">v1.1.7 (RULES_DELTA 3-c): the trait of the run counts like a card.</param>
        /// <param name="highestPip">v1.1.7: the highest pip among the dice held (6 without a d8; 0 reads as 6). Only the two rows
        /// that explain what C12 leaves over depend on it.</param>
        public static HandbookRow[] Build(GameConfig cfg, IEnumerable<HandLevel> levels, IEnumerable<HandLevel> colorLevels, IEnumerable<ControllerInstance> controllers, int capacity, int permanentDiceCount, int activeDiceCount, MimicBinding[] bindings = null, bool debug = false, TraitState trait = null, int highestPip = 0)
        {
            string evens = string.Join("、", Enumerable.Range(1, Math.Max(highestPip, cfg.maxPipValue) / 2).Select(k => k * 2)); int evenKinds = Math.Max(highestPip, cfg.maxPipValue) / 2;
            var owned = controllers.ToArray(); var sources = ControllerRules.ResolveSources(owned, bindings, null, trait); var upgrades = levels.ToDictionary(h => h.handId, h => h.level, StringComparer.Ordinal); var colors = colorLevels.ToDictionary(h => h.handId, h => h.level, StringComparer.Ordinal);
            // v1.1.5 (RULES_DELTA 2.3): scatter is a configured, upgradable hand (structural priority 0, so it comes first).
            var rows = new List<HandbookRow>();
            foreach (var h in cfg.handDefinitions.OrderBy(h => h.structuralPriority))
            {
                int level = upgrades.TryGetValue(h.id, out int saved) ? saved : 0, min = MinimumDice(h.id, owned, cfg, bindings, trait), max = debug ? cfg.debug.maxHandLevel : h.maxLevel;
                bool form = capacity >= min && activeDiceCount >= min; string reason = capacity < min ? "提交栏至少要 " + min + " 格" : activeDiceCount < min ? "至少要有 " + min + " 颗骰子" : "骰子和提交栏都够，能不能凑出看掷骰";
                if (h.id == "straight" && sources.Any(s => s.abilityId == "C12")) { form = false; reason = "有“不要奇数”时只会出现 " + evens + "，凑不成顺子"; }
                if (h.id == "four_pair" && evenKinds < 4 && sources.Any(s => s.abilityId == "C12")) { form = false; reason = "有“不要奇数”时只会出现 " + evens + "，凑不成四对子"; }
                bool eligible = level < max && capacity >= min && permanentDiceCount >= h.requirePermanentDice;
                rows.Add(new HandbookRow { handId = h.id, category = "hand", displayName = h.displayName, level = level, maxLevel = max, baseMult100 = h.baseMult100, incrementPerLevel100 = h.incrementPerLevel100, currentMult100 = HandEvaluator.Multiplier100(h, level, max), minimumDice = min, canForm = form, formReason = reason, upgradeEligible = eligible, upgradeReason = level >= max ? "已达最高等级" : capacity < min ? "提交栏不足" : permanentDiceCount < h.requirePermanentDice ? "永久骰不足；临时骰不计" : "可以升级", condition = Condition(h.id, min), example = Example(h.id, min), stackingRule = h.id == "straight" ? "与同点家族最高倍率相加；颜色也计入牌型倍率" : h.id == "scatter" ? "只在没有其他牌型时计入；颜色、红组和卡牌仍可生效" : "同点家族只取当前强化后最高倍率；结构主牌型按结构优先级" });
            }
            foreach (var c in cfg.colorDefinitions)
            {
                int level = colors.TryGetValue(c.id, out int saved) ? saved : 0, max = debug ? cfg.debug.maxColorLevel : c.maxLevel; bool form = activeDiceCount > 0 && capacity > 0;
                string reason = capacity < 1 ? "提交栏至少要 1 格" : activeDiceCount < 1 ? "至少要有 1 颗骰子" : ""; if (c.id == "all_blue" && sources.Any(s => s.abilityId == "C03")) { form = false; reason = "有“首当其冲”时第 1 颗总算红色，凑不成全蓝"; }
                rows.Add(new HandbookRow { handId = c.id, category = "color", displayName = c.displayName, level = level, maxLevel = max, baseAdd100 = c.baseAdd100, addPerLevel100 = c.addPerLevel100, currentAdd100 = HandEvaluator.ColorAdd100(c, level, max), minimumDice = 1, canForm = form, formReason = reason, upgradeEligible = level < max, upgradeReason = level < max ? "可以升级" : "已达最高等级", condition = "非空提交的全部骰子均为有效" + (c.id == "all_blue" ? "蓝色" : "红色"), example = c.id == "all_blue" ? "蓝6" : "红1", stackingRule = "计入牌型倍率，与牌型相加；不算主牌型" });
            }
            return rows.ToArray();
        }
        private static string Condition(string id, int minimum)
        {
            switch (id) { case "scatter": return "没有凑成任何牌型时"; case "two_pair": return "两种点数各 2 颗（4 颗相同不算两对）"; case "three_pair": return "三种点数各 2 颗"; case "four_pair": return "四种点数各 2 颗"; case "two_trips": return "两种点数各 3 颗（6 颗相同不算双三条）"; case "full_house": return "一种点数 3 颗以上，另一种 2 颗以上"; case "straight": return minimum + " 个连续点数（6 和 1 不相连）"; default: return "同一点数至少 " + minimum + " 颗"; }
        }
        private static string Example(string id, int minimum)
        {
            switch (id) { case "scatter": return "2、5"; case "two_pair": return "2、2、4、4"; case "three_pair": return "1、1、2、2、3、3"; case "four_pair": return "1、1、2、2、3、3、4、4"; case "two_trips": return "2、2、2、4、4、4"; case "full_house": return "2、2、2、5、5"; case "straight": return string.Join("、", Enumerable.Range(1, minimum)); default: return string.Join("、", Enumerable.Repeat("4", minimum)); }
        }
    }
}
