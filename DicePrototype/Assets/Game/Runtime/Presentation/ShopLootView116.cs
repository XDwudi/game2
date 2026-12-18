using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>The four cases of the duplicate-card reminder (DEV_PLAN 4.5, RULES_DELTA 8).</summary>
    public enum ReminderLevel116
    {
        /// <summary>No copy of the card is held.</summary>
        None,
        /// <summary>One-star copies are held and taking this one does not merge: a static outline, "已有 n 张".</summary>
        Held,
        /// <summary>Taking this one merges at once: the flowing border, "购买即合成钻石" / "选择即合成钻石".</summary>
        Merge,
        /// <summary>Only a diamond of the card is held: "已有钻石", no border.</summary>
        DiamondOnly,
    }

    /// <summary>
    /// v1.1.6 work package W7b (docs/specs/v116/briefs/W7B_SHOP_LOOT.md): what the shop and the boss loot say about
    /// duplicates, the merge a card would trigger, the merge and the diamond upgrade that happened, and the displays that
    /// used to be written for one star only. Display only: every count, every merge and every amount is the session's
    /// (DuplicateCardView, MergePreview, the receipt's effects, GetControllerSalePrice / GetControllerSaleBonus,
    /// UnlockView, StageEntryView) or the rules' (ControllerRules); nothing here decides what can be bought. The texts are
    /// W7b drafts; CP1 decides. Pure logic (no Unity objects): the .NET presentation host compiles it too.
    /// </summary>
    public static class ShopLootView116
    {
        public const string MergeWordShop = "购买即合成钻石";
        public const string MergeWordLoot = "选择即合成钻石";
        public const string DiamondHeldWord = "已有钻石";

        // ---------------------------------------------------------------- the reminder (DEV_PLAN 4.5)
        /// <summary>
        /// The case of a card on offer, read from the session's view of it: Merge when taking it merges at once (8-c), Held
        /// when one-star copies are held (a diamond held beside them does not change that: the one-star count is shown),
        /// DiamondOnly when only a diamond is held. A debug workspace never merges (M1B_NOTES M-04): its copies show Held.
        /// </summary>
        public static ReminderLevel116 Level(DuplicateCardView view)
        {
            if (view == null) return ReminderLevel116.None;
            if (view.wouldMerge) return ReminderLevel116.Merge;
            if (view.ownedOneStar > 0) return ReminderLevel116.Held;
            return view.ownsDiamond ? ReminderLevel116.DiamondOnly : ReminderLevel116.None;
        }
        /// <summary>The tag of a card on offer: "已有 1 张", "购买即合成钻石" (a loot card: "选择即合成钻石"), "已有钻石"; null
        /// without a held copy.</summary>
        public static string Tag(DuplicateCardView view, bool loot)
        {
            switch (Level(view))
            {
                case ReminderLevel116.Held: return "已有 " + view.ownedOneStar.ToString(CultureInfo.InvariantCulture) + " 张";
                case ReminderLevel116.Merge: return loot ? MergeWordLoot : MergeWordShop;
                case ReminderLevel116.DiamondOnly: return DiamondHeldWord;
                default: return null;
            }
        }

        // ---------------------------------------------------------------- "购买即合成" (RULES_DELTA 8-d)
        /// <summary>The lines of the merge an offer would trigger, in the order the hover and the details print them.</summary>
        public sealed class MergeLines
        {
            public string heading, effect, enchantments, cashOut, growth, count;
            public int slotsBefore, slotsAfter, cardsBefore, cardsAfter;
            public string[] All => new[] { heading, effect, enchantments, cashOut, growth, count }.Where(t => !string.IsNullOrEmpty(t)).ToArray();
        }
        /// <summary>
        /// The card row after the merge the preview describes: the two copies that leave are gone, the kept one is a
        /// diamond with the preview's enchantments. Only the preview's data is used (nothing of the merge is worked out here).
        /// </summary>
        public static List<ControllerInstance> RowAfterMerge(IEnumerable<ControllerInstance> row, MergePreview preview)
        {
            var removed = new HashSet<string>(preview.removedInstanceIds ?? Array.Empty<string>(), StringComparer.Ordinal);
            var after = new List<ControllerInstance>();
            foreach (var c in row)
            {
                if (c == null || removed.Contains(c.instanceId)) continue;
                if (c.instanceId != preview.keptInstanceId) { after.Add(c); continue; }
                var diamond = c.Clone(); diamond.star = 2; diamond.SetEnchantments(preview.enchantmentIds ?? Array.Empty<string>());
                after.Add(diamond);
            }
            return after;
        }
        /// <summary>
        /// The words of the merge an offer would trigger (8-d): the diamond's effect (the catalog's <c>diamond.effect</c>,
        /// passed in), the enchantments left on it, the gold of the repeated ones, the growth state it takes with its diamond
        /// reading (the rules' words for that state), and the cards and ordinary slots before and after
        /// ("买下后：共 6 → 5 张，空出 1 个栏位"). Null unless the view says the offer merges.
        /// </summary>
        public static MergeLines Preview(GameConfig cfg, IList<ControllerInstance> row, DuplicateCardView view, string diamondEffect,
            Func<string, string> enchantShort, bool loot)
        {
            if (cfg == null || row == null || view == null || !view.wouldMerge || view.mergePreview == null) return null;
            var p = view.mergePreview;
            var lines = new MergeLines { heading = loot ? MergeWordLoot : MergeWordShop };
            if (!string.IsNullOrEmpty(diamondEffect)) lines.effect = "合成后：" + diamondEffect;
            var kept = p.enchantmentIds ?? Array.Empty<string>();
            lines.enchantments = "钻石卡上的附魔：" + (kept.Length == 0 ? "无" : string.Join("、", kept.Select(enchantShort)));
            var cash = p.cashOut ?? Array.Empty<MergeCashOut>();
            if (p.cashOutGold > 0 || cash.Length > 0)
                lines.cashOut = "重复的附魔折成 " + p.cashOutGold.ToString(CultureInfo.InvariantCulture) + " 金币（" + string.Join("、", cash.Select(c => enchantShort(c.enchantmentId))) + "）";
            if (p.hasReading)
            {
                string reading = CardFaceView116.GrowthReading(cfg, view.definitionId, 2, new ControllerDynamicState { growth = p.growth, growthCatchup = p.growthCatchup }, false);
                if (!string.IsNullOrEmpty(reading)) lines.growth = "成长值取三张中最高的一份，钻石读数 " + reading;
            }
            lines.cardsBefore = row.Count; lines.cardsAfter = p.controllerCountAfter;
            lines.slotsBefore = ControllerRules.OrdinaryUsed(row, cfg);
            lines.slotsAfter = ControllerRules.OrdinaryUsed(RowAfterMerge(row, p), cfg);
            lines.count = CountLine(loot, lines.cardsBefore, lines.cardsAfter, lines.slotsBefore - lines.slotsAfter);
            return lines;
        }
        /// <summary>"买下后：共 6 → 5 张，空出 1 个栏位" (a loot card: "选择后"); "栏位不变" when no ordinary slot is freed.</summary>
        public static string CountLine(bool loot, int before, int after, int freed)
            => (loot ? "选择后" : "买下后") + "：共 " + before.ToString(CultureInfo.InvariantCulture) + " → " + after.ToString(CultureInfo.InvariantCulture) + " 张，"
               + (freed > 0 ? "空出 " + freed.ToString(CultureInfo.InvariantCulture) + " 个栏位" : "栏位不变");
        /// <summary>
        /// The held copies in the purchase text, from the session's view (8-a, 8-b): "已有 1 张同名卡牌；买下后共 2 张，每张各自
        /// 生效。" for one-star copies only (the V1.1 words), the diamond named beside them, the merge said for a merging card.
        /// Null without a held copy.
        /// </summary>
        public static string HeldLine(DuplicateCardView view, bool loot)
        {
            string take = loot ? "领取" : "买下";
            switch (Level(view))
            {
                case ReminderLevel116.Merge:
                    return "已有 " + view.ownedOneStar.ToString(CultureInfo.InvariantCulture) + " 张同名一星卡；" + take + "后三张自动合成一张钻石卡" + (view.ownsDiamond ? "（已有的钻石卡不变）" : "") + "。";
                case ReminderLevel116.Held:
                    if (view.ownsDiamond) return "已有同名钻石卡和 " + view.ownedOneStar.ToString(CultureInfo.InvariantCulture) + " 张一星卡；" + take + "后每张各自生效。";
                    return "已有 " + view.ownedOneStar.ToString(CultureInfo.InvariantCulture) + " 张同名卡牌；" + take + "后共 " + (view.ownedOneStar + 1).ToString(CultureInfo.InvariantCulture) + " 张，每张各自生效。";
                case ReminderLevel116.DiamondOnly:
                    return "已有同名钻石卡；" + take + "的一星卡与它各自生效。";
                default: return null;
            }
        }

        // ---------------------------------------------------------------- the receipts (RULES_DELTA 3-g, 4-d)
        /// <summary>
        /// The receipt of a merge from its effects (M1B_NOTES 2): "三张 少数派 合成钻石 少数派", then the enchantments left on the
        /// diamond and those turned into gold. Null when the effects hold no merge.
        /// </summary>
        public static string MergeReceipt(GameConfig cfg, IEnumerable<EffectRecord> effects, Func<string, string> nameOf, Func<string, string> enchantShort)
        {
            var list = (effects ?? Enumerable.Empty<EffectRecord>()).Where(e => e != null).ToArray();
            var merged = list.FirstOrDefault(e => e.kind == "ControllersMerged");
            if (merged == null) return null;
            string name = nameOf(merged.sourceId);
            var parts = new List<string> { Numeral(cfg.diamondRules.mergeCopies) + "张 " + name + " 合成钻石 " + name };
            var kept = list.Where(e => e.kind == "MergeEnchantmentKept").Select(e => enchantShort(e.sourceId)).ToArray();
            if (kept.Length > 0) parts.Add("留下的附魔：" + string.Join("、", kept));
            var cashed = list.Where(e => e.kind == GameSession.MergeCashEffect).ToArray();
            if (cashed.Length > 0) parts.Add("折现的附魔：" + string.Join("、", cashed.Select(e => enchantShort(e.sourceId))) + "（+" + cashed.Sum(e => e.newValue).ToString(CultureInfo.InvariantCulture) + " 金币）");
            return string.Join(" · ", parts);
        }
        /// <summary>The receipt of a diamond upgrade (ControllerDiamondUpgraded): "少数派 升为钻石"; null without one.</summary>
        public static string UpgradeReceipt(IEnumerable<EffectRecord> effects, Func<string, string> nameOf)
        {
            var up = (effects ?? Enumerable.Empty<EffectRecord>()).FirstOrDefault(e => e != null && e.kind == "ControllerDiamondUpgraded");
            return up == null ? null : nameOf(up.sourceId) + " 升为钻石";
        }

        // ---------------------------------------------------------------- the diamond upgrade's picker (RULES_DELTA 4-d)
        /// <summary>"升级前 · 一星" and "升级后 · 钻石", the two headings of a candidate.</summary>
        public const string BeforeHeading = "升级前 · 一星", AfterHeading = "升级后 · 钻石";
        /// <summary>Why a diamond upgrade has no candidate: only the cash-out is left.</summary>
        public const string NoCandidate = "没有一星卡可以升级（钻石卡不能再升级），只能折现。";

        // ---------------------------------------------------------------- the displays that were one-star only (M1B_NOTES 13)
        /// <summary>
        /// The sale of a held card in words: "卖价 5 金币", and with a diamond 回收大王 acting the gold it pays on top
        /// (GetControllerSaleBonus, RULES_DELTA 2.6-e): "卖价 5 金币，另得 3 金币（钻石回收大王）".
        /// </summary>
        public static string SaleBonusNote(long bonus, string recyclerName)
            => bonus > 0 ? "，另得 " + bonus.ToString(CultureInfo.InvariantCulture) + " 金币（钻石" + recyclerName + "）" : "";
        /// <summary>The gold a sale pays in all: the price and the bonus ("卖出 +8 金币").</summary>
        public static string SellButton(long price, long bonus) => "卖出 +" + (price + bonus).ToString(CultureInfo.InvariantCulture) + " 金币";
        /// <summary>
        /// What one FundAccrued effect added (RULES_DELTA 2.3-e: one star +3, diamond +12): the amount of the C52 source the
        /// emitter has (SessionAmount, at the star that source reads: a mimic reads as 2.5 says); the one-star amount when
        /// the emitter is not found.
        /// </summary>
        public static long FundStep(GameConfig cfg, IEnumerable<AbilitySource> sources, string emitterId)
        {
            var source = (sources ?? Enumerable.Empty<AbilitySource>()).FirstOrDefault(s => s != null && s.abilityId == "C52" && s.emitterId == emitterId);
            return source != null ? ControllerRules.SessionAmount(cfg, source) : cfg.Controller("C52").ParametersFor(1).sellPriceAddPerSuccessfulStageFinalize;
        }
        /// <summary>
        /// The temporary-die item I02 cannot be used because the dice are full: the same limits the session checks (the cap of
        /// all dice, and in a normal run the temporary cap, 4 with a diamond 雇佣兵 held: ControllerRules.TemporaryDiceCap).
        /// Null when there is room.
        /// </summary>
        public static string TemporaryDiceFull(GameConfig cfg, RunState s)
        {
            int all = s.isDebug ? cfg.debug.maxDice : cfg.maxActiveDice, cap = ControllerRules.TemporaryDiceCap(cfg, s.controllers);
            bool full = s.dice.Count >= all || (!s.isDebug && s.dice.Count(d => d.lifetime == "stage_temporary") >= cap);
            if (!full) return null;
            return s.isDebug ? "骰子已到上限（总数最多 " + all.ToString(CultureInfo.InvariantCulture) + " 颗）。"
                : "骰子已到上限（临时骰最多 " + cap.ToString(CultureInfo.InvariantCulture) + " 颗，总数最多 " + all.ToString(CultureInfo.InvariantCulture) + " 颗）。";
        }
        /// <summary>The key ring's note on 回心转意: its free unlocks a hand (UnlockView.freeUnlocksPerHand while one is in
        /// effect), or both stars' allowances from the configuration when none is.</summary>
        public static string KeyRingFreeNote(GameConfig cfg, string cardName, int freeUnlocksPerHand)
        {
            if (freeUnlocksPerHand > 0) return "持有" + cardName + "时先用它每手 " + freeUnlocksPerHand.ToString(CultureInfo.InvariantCulture) + " 次的免费撤回。";
            var def = cfg.Controller("C154");
            return "持有" + cardName + "时先用它的免费撤回（每手 " + def.ParametersFor(1).freeUnlocksPerHand.ToString(CultureInfo.InvariantCulture) + " 次，钻石 " + def.ParametersFor(2).freeUnlocksPerHand.ToString(CultureInfo.InvariantCulture) + " 次）。";
        }
        /// <summary>The source of a free unlock in its receipt: "本手的免费次数已用" when none is left (the V1.1.1 words), "本手的
        /// 免费撤回还剩 1 次" while a diamond's second one is (UnlockView.freeUnlocksLeft after the command).</summary>
        public static string FreeUnlockUsed(int freeUnlocksLeft)
            => freeUnlocksLeft > 0 ? "本手的免费撤回还剩 " + freeUnlocksLeft.ToString(CultureInfo.InvariantCulture) + " 次" : "本手的免费次数已用";
        /// <summary>回心转意's state line in a hand: "本手免费撤回可用" for one a hand (the V1.1.1 words), "本手免费撤回剩 2 次" for
        /// more, "本手免费撤回已用" when none is left and one was used; null otherwise.</summary>
        public static string FreeUnlockState(UnlockView view, bool used)
        {
            if (view != null && view.freeAvailable)
                return view.freeUnlocksPerHand > 1 ? "本手免费撤回剩 " + view.freeUnlocksLeft.ToString(CultureInfo.InvariantCulture) + " 次" : "本手免费撤回可用";
            return used ? "本手免费撤回已用" : null;
        }
        /// <summary>The scapegoat in the stage's preview (StageEntryView.scapegoatUsesLeft): it destroys itself, or lifts the
        /// modifier and keeps some uses.</summary>
        public static string ScapegoatNote(int usesLeft, bool boss)
        {
            if (usesLeft <= 0) return boss ? "替罪羊会在本关开始时解除这个减益" : "替罪羊会在本关开始时自毁，解除首领减益。";
            string left = "之后还能再用 " + usesLeft.ToString(CultureInfo.InvariantCulture) + " 次";
            return boss ? "替罪羊会在本关开始时解除这个减益，" + left : "替罪羊会在本关开始时解除首领减益，" + left + "。";
        }
        /// <summary>The words of RecycleBonus and ScapegoatKept (M1B_NOTES 8, N-06); null for any other effect.</summary>
        public static string EffectWords(EffectRecord e, Func<string, string> nameOf)
        {
            if (e == null) return null;
            if (e.kind == GameSession.RecycleBonusEffect) return "钻石" + nameOf("C140") + "：卖卡另得 " + e.newValue.ToString(CultureInfo.InvariantCulture) + " 金币";
            if (e.kind == GameSession.ScapegoatKeptEffect) return "钻石" + nameOf("C131") + "：解除首领减益，还能再用 " + e.newValue.ToString(CultureInfo.InvariantCulture) + " 次";
            return null;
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
