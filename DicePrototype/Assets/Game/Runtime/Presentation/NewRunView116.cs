using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>
    /// v1.1.6 work package W7d (docs/specs/v116/briefs/W7D_NEWRUN_NUMBERS_DEBUG.md; DEV_PLAN 5, Q8, Q9; RULES_DELTA 9.3;
    /// M2_NOTES 6): what the new-run panel says about the starting sets and their own difficulty ladders. The interface works
    /// none of it out: whether a set and a tier are open and what was cleared come from the formal record
    /// (<see cref="FormalRecordStore.IsStartingSetUnlocked"/>, <see cref="FormalRecordStore.HighestUnlockedTier"/>,
    /// <see cref="FormalRecordStore.IsDifficultyUnlocked(string, int)"/>, <see cref="FormalRecordStore.HighestDifficultyClearedIn"/>,
    /// <see cref="FormalRecordStore.EndlessStagesCleared"/>); a set's dice, start cards, roll budget and card slots come from
    /// the session itself (a NewRun of that set on a memory store, <see cref="Preview"/>). Names and one-line texts are the
    /// configuration's (<c>displayName</c>, <c>shortText</c>; CP1 names the sets). Texts here are W7d drafts; CP1 decides.
    /// Pure logic (no Unity objects): the .NET presentation host compiles it too.
    /// </summary>
    public static class NewRunView116
    {
        public const string SelectedMark = "✓ 已选择";
        public const string OpenWord = "可选";
        public const string ClosedWord = "未开放";
        public const string ClearedWord = "已通关";
        public const string NoEndless = "无尽最远 —";
        /// <summary>v1.1.7 (N1-C): what stands in place of a trait and of a cost where the set has none.</summary>
        public const string NoTrait = "没有特性", NoCost = "没有代价";

        /// <summary>One starting set as its cell in the panel shows it.</summary>
        public sealed class SetView
        {
            public string id, name, text;
            public bool unlocked;
            /// <summary>The highest tier that can be chosen (0 while the set is closed) and the highest cleared (0: none).</summary>
            public int highestUnlockedTier, highestCleared;
            /// <summary>"✓ 已选择", "可选" or "未开放".</summary>
            public string state;
            /// <summary>The record line of an open set ("最高通关 一档 · 已开到 二档") or how a closed one opens.</summary>
            public string record;
            /// <summary>"开局卡：顺水推舟" (empty when the set gives no card; no set of p1.1.7 does).</summary>
            public string startCards;
            /// <summary>v1.1.7 (RULES_DELTA v117 3, 4): the card whose one-star ability the set brings as its trait, and "特性·红运当头";
            /// both empty for a set without one.</summary>
            public string traitId, trait;
            /// <summary>"栏位 4，最多 6".</summary>
            public string slots;
            /// <summary>v1.1.7 (N1-C): "特性 红运当头" or "没有特性"; "代价 少 1 个卡牌栏位" or "没有代价".</summary>
            public string traitLine, costLine;
            /// <summary>v1.1.7 (N1-C): the starting dice as the cell draws them (<see cref="TellingFaces"/>).</summary>
            public FaceState[][] faces;
        }

        /// <summary>One tier of a set's own ladder as its card shows it.</summary>
        public sealed class TierView
        {
            public string id, name, text, finalTarget;
            public int tier;
            public bool unlocked, cleared;
            /// <summary>"已通关", "可选", "通关一档后解锁", "骰组未开放" (the panel writes "✓ 已选择" over the chosen one).</summary>
            public string state;
            /// <summary>The endless stages a formal run of this set cleared at this tier (0: none recorded).</summary>
            public int endless;
            public string endlessText;
        }

        /// <summary>The rules of a set's new run, read from the session that starts it.</summary>
        public sealed class StartView
        {
            public string setId;
            public DieInstance[] dice;
            public ControllerInstance[] startCards;
            /// <summary>v1.1.7: the trait the run starts with (null: none).</summary>
            public TraitState trait;
            public int rolls, submissions, slots, maxSlots;
            /// <summary>v1.2 (RULES_DELTA v12 4-b): the cells of the submission tray, and how many of them are the set's own.</summary>
            public int capacity, extraCapacity;
            public long gold;
            /// <summary>"初始 5 颗骰子".</summary>
            public string DiceLine => "初始 " + dice.Length.ToString(CultureInfo.InvariantCulture) + " 颗骰子";
        }

        public static string TierName(GameConfig cfg, int tier)
            => tier >= 1 && tier <= cfg.difficulties.Length ? cfg.difficulties[tier - 1].displayName : tier.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// v1.1.7 (RULES_DELTA v117 4-h): the set a remembered id (the player's preference) stands for: itself while the
        /// configuration knows it and it is open, else the standard set. A set an older version had ("blue", "crowd") reads as
        /// the standard set.
        /// </summary>
        public static string RememberedSet(GameConfig cfg, FormalRecordStore records, string remembered)
            => !string.IsNullOrEmpty(remembered) && cfg.IsStartingSet(remembered) && records.IsStartingSetUnlocked(remembered) ? remembered : GameConfig.StandardSetId;

        /// <summary>The sets in the configuration's order (the standard set first; seven since p1.1.7), as the panel's cells show them.</summary>
        public static SetView[] Sets(GameConfig cfg, FormalRecordStore records, string selectedSetId)
            => cfg.startingSets.Where(s => s != null).Select(s => Set(cfg, records, s.id, selectedSetId)).ToArray();

        public static SetView Set(GameConfig cfg, FormalRecordStore records, string setId, string selectedSetId)
        {
            var set = cfg.StartingSet(setId);
            bool open = records.IsStartingSetUnlocked(set.id);
            int top = records.HighestUnlockedTier(set.id), cleared = records.HighestDifficultyClearedIn(set.id);
            string standard = cfg.StartingSet(GameConfig.StandardSetId).displayName;
            string record = !open ? standard + "通关任一档后开放"
                : cleared > 0 ? "最高通关 " + TierName(cfg, cleared) + " · 已开到 " + TierName(cfg, top)
                : "已开到 " + TierName(cfg, top);
            var cards = (set.startControllerIds ?? Array.Empty<string>()).Select(id => cfg.Controller(id).displayName).ToArray();
            return new SetView
            {
                id = set.id, name = set.displayName, text = set.shortText, unlocked = open, highestUnlockedTier = top, highestCleared = cleared,
                state = open && set.id == (string.IsNullOrEmpty(selectedSetId) ? GameConfig.StandardSetId : selectedSetId) ? SelectedMark : open ? OpenWord : ClosedWord,
                record = record, startCards = cards.Length == 0 ? "" : "开局卡：" + string.Join("、", cards),
                traitId = set.traitControllerId ?? "", trait = string.IsNullOrEmpty(set.traitControllerId) ? "" : TraitView117.Name(cfg, set.traitControllerId),
                slots = "栏位 " + set.initialControllerSlots.ToString(CultureInfo.InvariantCulture) + "，最多 " + set.maxOrdinaryControllerSlots.ToString(CultureInfo.InvariantCulture),
                traitLine = TraitLine(cfg, set.id), costLine = CostLine(cfg, set.id),
                faces = TellingFaces(cfg, set.dice.Select((d, i) => DiceFactory.CreateFromSet(cfg, i + 1, d)).ToArray(), set.traitControllerId),
            };
        }

        // ---- v1.1.7 (N1-C): a set's trait, its cost and its dice in one line each --------------------------------------
        /// <summary>"特性 红运当头", or "没有特性".</summary>
        public static string TraitLine(GameConfig cfg, string setId)
        {
            string trait = cfg.StartingSet(setId).traitControllerId;
            return string.IsNullOrEmpty(trait) ? NoTrait : TraitView117.Word + " " + cfg.Controller(trait).displayName;
        }
        /// <summary>What a set costs besides its slots: what its dice or its trait make harder.</summary>
        private static readonly Dictionary<string, string> OwnCosts = new Dictionary<string, string>
        {
            ["elite"] = "永久骰越多，倍率越低", ["ladder"] = "很难凑同点", ["pairs"] = "凑不出两组对子就没有加成", ["oct"] = "同点更难凑",
        };
        /// <summary>
        /// The cost of a set: its card slots where the start or the limit is not the standard set's, then its own cost; "没有代价"
        /// with neither. As many fewer at the start as at the limit is one number, "少 1 个卡牌栏位" (N1B B1); any other
        /// difference names both, "栏位 3 个，最多 4 个" (short: with "代价" and the semicolon it has one line of a cell at 720p). The
        /// numbers are the configuration's.
        /// </summary>
        public static string Cost(GameConfig cfg, string setId)
        {
            StartingSetDefinition set = cfg.StartingSet(setId), std = cfg.StartingSet(GameConfig.StandardSetId);
            string own = OwnCosts.TryGetValue(set.id, out var text) ? text : "";
            int fewer = std.initialControllerSlots - set.initialControllerSlots, limit = std.maxOrdinaryControllerSlots - set.maxOrdinaryControllerSlots;
            if (fewer == 0 && limit == 0) return own.Length == 0 ? NoCost : own;
            if (fewer == limit && fewer > 0) return "少 " + fewer.ToString(CultureInfo.InvariantCulture) + " 个卡牌栏位" + (own.Length == 0 ? "" : "；" + own);
            string slots = "栏位 " + set.initialControllerSlots.ToString(CultureInfo.InvariantCulture) + " 个，最多 " + set.maxOrdinaryControllerSlots.ToString(CultureInfo.InvariantCulture) + " 个";
            return own.Length == 0 ? "卡牌" + slots : slots + "；" + own;
        }
        /// <summary>"代价 很难凑同点", or "没有代价".</summary>
        public static string CostLine(GameConfig cfg, string setId) { string cost = Cost(cfg, setId); return cost == NoCost ? cost : "代价 " + cost; }

        /// <summary>
        /// The face, or the two faces, of each starting die that tell most about the set, in the dice's order: both values of a
        /// die that has only two (阶梯), its gold face (黄金), for eight-sided dice values up to 7 and 8, for the trait that
        /// asks for pairs two of one value, two of another and a single, and otherwise 1, 2, 3 ... in the die's own colours.
        /// Read from the dice and the trait, never from the set's id.
        /// </summary>
        public static FaceState[][] TellingFaces(GameConfig cfg, DieInstance[] dice, string traitId)
        {
            int[] eight = { 1, 3, 5, 7, 8 }, pairs = { 2, 2, 5, 5, 1 };
            return dice.Select((die, i) =>
            {
                var values = die.faces.GroupBy(f => f.permanentPip).Select(g => g.First()).OrderBy(f => f.permanentPip).ToArray();
                if (values.Length <= 2) return values;
                var gold = die.faces.FirstOrDefault(f => f.isGold); if (gold != null) return new[] { gold };
                bool octagon = cfg.KindOf(die.faces).id == GameConfig.EightSidedKindId;
                int wanted = octagon ? eight[i % eight.Length] : traitId == "C86" ? pairs[i % pairs.Length] : i + 1;
                return new[] { values.FirstOrDefault(f => f.permanentPip == wanted) ?? values[i % values.Length] };
            }).ToArray();
        }

        /// <summary>The five tiers of one set's ladder (RULES_DELTA 9.3-b: tier 1 once the set is open, tier n + 1 after tier n).</summary>
        public static TierView[] Ladder(GameConfig cfg, FormalRecordStore records, string setId)
        {
            var set = cfg.StartingSet(setId);
            bool open = records.IsStartingSetUnlocked(set.id);
            int cleared = records.HighestDifficultyClearedIn(set.id);
            var views = new List<TierView>();
            foreach (var d in cfg.difficulties)
            {
                int tier = FormalRecordStore.DifficultyTier(d.id);
                bool unlocked = records.IsDifficultyUnlocked(set.id, tier);
                int endless = records.EndlessStagesCleared(set.id, d.id);
                string state = open && tier <= cleared ? ClearedWord : unlocked ? OpenWord
                    : !open ? "骰组未开放" : "通关" + TierName(cfg, tier - 1) + "后解锁";
                views.Add(new TierView
                {
                    id = d.id, name = d.displayName, text = d.shortText, tier = tier, unlocked = unlocked, cleared = open && tier <= cleared, state = state,
                    finalTarget = "终关目标 " + PlayerNumberFormat.Exact(d.normalTargets[d.normalTargets.Length - 1]),
                    endless = endless, endlessText = endless > 0 ? "无尽最远 打过 " + endless.ToString(CultureInfo.InvariantCulture) + " 关" : NoEndless,
                });
            }
            return views.ToArray();
        }

        /// <summary>
        /// The session's own new run of a set (seed 1, tier 1, a memory store): its dice, start cards, roll and submission
        /// budget before the first stage, gold and card slots. The faces of the starting dice do not depend on the seed.
        /// </summary>
        public static StartView Preview(GameConfig cfg, string setId)
        {
            var session = new GameSession(cfg, new MemorySaveStore());
            var result = session.Execute(new SessionCommand { kind = CommandKind.NewRun, commandId = "w7d-preview-" + setId, expectedActionSequence = 0, seed = 1, difficultyId = GameConfig.DefaultDifficultyId, startingSetId = setId });
            if (!result.accepted) throw new ArgumentException(result.error);
            var s = session.State;
            return new StartView
            {
                setId = s.startingSetId, dice = s.dice.Select(d => d.Clone()).ToArray(), startCards = s.controllers.Select(c => c.Clone()).ToArray(), trait = s.trait?.Clone(),
                rolls = session.InitialRolls, submissions = session.InitialSubmissions, gold = s.gold, slots = s.controllerSlots,
                maxSlots = cfg.StartingSet(s.startingSetId).maxOrdinaryControllerSlots,
                capacity = session.EffectiveCapacity, extraCapacity = cfg.StartingSet(s.startingSetId).submitCapacityDelta,
            };
        }

        /// <summary>The rules lines under the tray: rolls, submissions and gold of the set's new run, and its card slots (v1.1.7,
        /// N1-C: two lines, under the trait's and the cost's).</summary>
        public static string RulesText(StartView start)
            => "每手最多掷 " + start.rolls.ToString(CultureInfo.InvariantCulture) + " 次 · 每关 " + start.submissions.ToString(CultureInfo.InvariantCulture)
                + " 次提交 · 起始金币 " + start.gold.ToString(CultureInfo.InvariantCulture) + "\n卡牌栏位开局 " + start.slots.ToString(CultureInfo.InvariantCulture)
                + " 个，最多 " + start.maxSlots.ToString(CultureInfo.InvariantCulture) + " 个 · 提交栏 " + start.capacity.ToString(CultureInfo.InvariantCulture) + " 格"
                + (start.extraCapacity > 0 ? "，多 " + start.extraCapacity.ToString(CultureInfo.InvariantCulture) + " 格" : "");

        // ---- v1.2 (RULES_DELTA v12 5, 6-b): what a set adds beside its dice, trait and slots ------------------------------
        /// <summary>What the shop after a boss does for the sets that have a list; empty while no set has one. Said once for all
        /// of them, over the cells of the panel and in the handbook: it reads the same for every such set.</summary>
        public static string ShopFocusText(GameConfig cfg)
            => cfg.startingSets.Any(s => s != null && s.shopFocusIds != null && s.shopFocusIds.Length > 0)
                ? "除" + cfg.StartingSet(GameConfig.StandardSetId).displayName + "外，打完首领关，商店有 1 格只卖这套骰组用得上的卡。" : "";
        /// <summary>"提交栏多 1 格", or empty.</summary>
        public static string CapacityText(GameConfig cfg, string setId)
        {
            int more = cfg.StartingSet(setId).submitCapacityDelta;
            return more > 0 ? "提交栏多 " + more.ToString(CultureInfo.InvariantCulture) + " 格" : "";
        }

        /// <summary>
        /// The menu's "最高通关" part for a set: " · 最高通关 一档" for the standard set as before, " · 最高通关 一档（赤红骰组）"
        /// for another; empty before the set's first clear.
        /// </summary>
        public static string MenuCleared(GameConfig cfg, FormalRecordStore records, string setId)
        {
            var set = cfg.StartingSet(setId);
            int cleared = records.HighestDifficultyClearedIn(set.id);
            if (cleared <= 0) return "";
            return " · 最高通关 " + TierName(cfg, cleared) + (set.id == GameConfig.StandardSetId ? "" : "（" + set.displayName + "）");
        }

        /// <summary>
        /// The result page's unlock notice after the note that cleared a tier of a set: " · 已解锁 二档" for the standard set
        /// as before (and " · 其余骰组已开放" after its first clear, 9.3-a), " · 已解锁 赤红骰组 二档" for another set; empty
        /// after the last tier.
        /// </summary>
        public static string UnlockNotice(GameConfig cfg, string setId, int clearedTier, bool otherSetsOpened)
        {
            var set = cfg.StartingSet(setId);
            string notice = clearedTier >= 1 && clearedTier < cfg.difficulties.Length
                ? " · 已解锁 " + (set.id == GameConfig.StandardSetId ? "" : set.displayName + " ") + TierName(cfg, clearedTier + 1) : "";
            return notice + (otherSetsOpened ? " · 其余骰组已开放" : "");
        }
    }
}
