using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DiceCraft.Core
{
    public sealed partial class GameSession
    {
        // v1.1.6 (RULES_DELTA 3-i, 2.6-d)
        public const string SameNameCopiesRejected = "正常挑战里同名的一星卡牌不能达到三张（三张会自动合成）。";
        public const string MergedSaleCapRejected = "本店合成的回收价上限记录无效。";
        // v1.1.6 (RULES_DELTA 9, 12-c)
        public const string StartingSetRejected = "存档的骰组无效。";
        public const string StartingColorLevelRejected = "颜色等级低于骰组的起始等级。";
        /// <summary>Validates a detached stable snapshot. Loading never draws or replays an event.</summary>
        public void ValidateState(RunState s)
        {
            Check(s != null && s.saveSchemaVersion == cfg.saveSchemaVersion && s.configVersion == cfg.configVersion, "存档版本不兼容，请开始新挑战。"); // v1.1: old-version saves are deleted, not kept
            Check(!string.IsNullOrEmpty(s.runId), "存档缺少挑战ID。");
            Check(!string.IsNullOrEmpty(s.difficultyId) && cfg.difficulties.Any(d => d.id == s.difficultyId), "存档的难度无效。"); // v1.1.5 (RULES_DELTA 8.3)
            Check(new[] { "StagePreview", "HandReady", "Selecting", "StageSettlement", "Shop", "RunWon", "RunFailed", EndlessEndedPhase }.Contains(s.phase), "存档阶段无效。");
            Check(s.gold >= 0 && s.actionSequence >= 0 && s.submissionOrdinalGlobal >= 0, "存档金币或操作序号无效。");
            Check(!s.isDebug || s.debugWorkspace, "调试存档必须属于独立工作区。");
            Check(s.debugWorkspace || (s.debugCapacityOverride == 0 && s.randomOverrides != null && s.randomOverrides.Count == 0), "普通存档不能包含实验覆盖。");
            Check(s.baseSubmitCapacity == cfg.initialSubmitCapacity, "基础提交容量无效。");
            // v1.1.6 (RULES_DELTA 9.1-a, 12-c): every run has a starting set the configuration knows; its slots start at the
            // set's and never pass the set's cap (the crowd set: 5 up to 6). A debug workspace keeps its own slot limits.
            Check(!string.IsNullOrEmpty(s.startingSetId) && cfg.IsStartingSet(s.startingSetId), StartingSetRejected);
            Check((s.controllerSlotPurchases >= 0 && s.controllerSlots == SetInitialSlots(s) + s.controllerSlotPurchases && s.controllerSlots <= SetMaxSlots(s)) || (s.isDebug && s.controllerSlots >= 1 && s.controllerSlots <= cfg.debug.maxControllerInstances), "卡牌栏位无效。");
            Check(s.consumableSlots >= cfg.initialConsumableSlots && s.consumableSlots <= (s.isDebug ? cfg.debug.maxConsumableInventory : cfg.maxConsumableSlots)
                && s.itemDiscount >= 0 && s.itemDiscount <= cfg.maxItemDiscount, "道具容量或折扣无效。");
            Check(s.controllerOfferPurchases >= 0 && s.controllerOfferPurchases <= cfg.shop.maxOfferExpansionPurchases
                && s.consumableOfferPurchases >= 0 && s.consumableOfferPurchases <= cfg.shop.maxOfferExpansionPurchases
                && ControllerOfferCount(s) <= cfg.shop.maxControllerOffers && ConsumableOfferCount(s) <= cfg.shop.maxConsumableOffers, "商店扩容状态无效。");
            Check(s.debugCapacityOverride >= 0 && s.debugCapacityOverride <= cfg.debug.maxSubmitCapacity && (s.isDebug || s.debugCapacityOverride == 0), "调试容量覆盖无效。");
            Check(s.nextDieSerial > 0 && s.nextItemSerial > 0 && s.nextOfferSerial > 0 && s.nextHandSerial > 0, "实例计数器无效。");
            Check(s.diceRngState != 0 && s.shopRngState != 0 && s.effectRngState != 0 && s.stageRngState != 0, "随机流状态无效。");
            ValidateCycles(s);
            Check(s.dice != null && s.controllers != null && s.inventory != null && s.handLevels != null && s.colorLevels != null && s.processedReceipts != null
                && s.lastEffects != null && s.lastRandomResults != null && s.randomOverrides != null && s.consumedItemIds != null, "存档缺少集合。");
            Check(s.dice.All(x => x != null) && s.dice.Count <= (s.isDebug ? cfg.debug.maxDice : cfg.maxActiveDice), "骰子数量无效。");
            // v1.1.6 (DIAMOND_PARAMS C136): the temporary dice go up to the diamond's cap (4) only while a diamond C136 is held.
            Check(s.isDebug || (PermanentCount(s) <= cfg.maxPermanentDice && s.dice.Count(x => x.lifetime == "stage_temporary") <= TemporaryDiceCap(s)), "普通骰池数量超限。");
            Check(s.dice.Select(x => x.dieId).Distinct(StringComparer.Ordinal).Count() == s.dice.Count && s.dice.Select(x => x.createdSerial).Distinct().Count() == s.dice.Count, "骰子身份重复。");
            foreach (var d in s.dice)
            {
                Check(d.createdSerial > 0 && d.createdSerial < s.nextDieSerial && d.dieId == "D" + d.createdSerial.ToString("D3"), "骰子身份无效。");
                Check((d.lifetime == "permanent" || d.lifetime == "stage_temporary") && d.dataRevision >= 0, "骰子寿命或版本无效。"); cfg.ValidateFaces(d.faces);
                Check(s.isDebug || d.faces.All(f => f.baseWeight <= cfg.maxFaceWeight), "骰面权重超过上限。");
            }
            ValidateTrait(s); // v1.1.7 (docs/specs/v117/RULES_DELTA.md 7-c)
            ControllerRules.ValidateEquipment(s.controllers, cfg, s.isDebug, s.controllerSlots);
            Check(s.controllers.All(c => c.alive && c.acquiredSerial > 0 && c.acquiredSerial < s.nextItemSerial && c.instanceId == "ITEM_" + c.acquiredSerial.ToString("D5")), "卡牌实例身份无效。");
            foreach (var c in s.controllers) ValidateDynamicState(c, false);
            // v1.1.6 (RULES_DELTA 11-c, 12-c): in a normal run a one-star card carries at most one enchantment and a diamond
            // at most as many as the copies that merge into one (3). Star levels and the list itself: ControllerRules.ValidateEquipment.
            // M3 (11-d): in endless mode every allowed kind (the kinds themselves are checked there too).
            Check(s.isDebug || s.controllers.All(c => c.Enchantments().Length <= ControllerRules.MaxEnchantments(cfg, c, s.endless)), "卡牌的附魔数量超过上限。");
            Check(s.inventory.Count <= (s.isDebug ? cfg.debug.maxConsumableInventory : s.consumableSlots)
                && s.inventory.All(x => x != null && cfg.consumables.Any(c => c.id == x.contentId)), "道具库存无效。");
            foreach (var item in s.inventory) { int serial = ParseItemSerial(item.instanceId); Check(serial > 0 && serial < s.nextItemSerial && item.instanceId == "ITEM_" + serial.ToString("D5"), "道具实例来源无效。"); }
            // v1.1.1 sections 8 and 12.1: a held item has 1 to its configured uses left (1-3 for a key ring, exactly 1 otherwise).
            Check(s.inventory.All(x => x.usesRemaining >= 1 && x.usesRemaining <= Math.Max(1, cfg.Consumable(x.contentId).initialUses)), "道具剩余次数无效。");
            // v1.1.1 section 9.3: a normal run never holds two copies of a unique multiplier card (a debug scene may).
            Check(s.isDebug || s.controllers.Where(c => c.alive && ControllerRules.IsUniqueController(c.definitionId, cfg)).GroupBy(c => c.definitionId, StringComparer.Ordinal).All(g => g.Count() == 1), "正常挑战不能持有两张同名的乘法卡。");
            // v1.1.6 (RULES_DELTA 3-i, 12-c): at the end of every command of a normal run the live one-star copies of a card
            // that is not unique are fewer than a merge takes (at most two); a debug workspace is exempt and never merges.
            Check(s.isDebug || s.controllers.Where(c => c.alive && c.star == 1 && !ControllerRules.IsUniqueController(c.definitionId, cfg)).GroupBy(c => c.definitionId, StringComparer.Ordinal).All(g => g.Count() < cfg.diamondRules.mergeCopies), SameNameCopiesRejected);
            var instances = s.controllers.Select(x => x.instanceId).Concat(s.inventory.Select(x => x.instanceId)).ToArray();
            Check(instances.Distinct(StringComparer.Ordinal).Count() == instances.Length, "物品实例身份重复。");
            Check(s.consumedItemIds.All(x => !string.IsNullOrEmpty(x)) && s.consumedItemIds.Distinct(StringComparer.Ordinal).Count() == s.consumedItemIds.Count
                && !s.inventory.Any(x => s.consumedItemIds.Contains(x.instanceId)), "已消耗道具重复存在。");
            Check(s.handLevels.Count == cfg.handDefinitions.Length && s.handLevels.All(x => x != null && cfg.handDefinitions.Any(h => h.id == x.handId)
                && x.level >= 0 && x.level <= (s.isDebug ? cfg.debug.maxHandLevel : cfg.maxHandLevel))
                && s.handLevels.Select(x => x.handId).Distinct().Count() == s.handLevels.Count, "牌型等级无效。");
            Check(s.colorLevels.Count == cfg.colorDefinitions.Length && s.colorLevels.All(x => x != null && cfg.colorDefinitions.Any(h => h.id == x.handId)
                && x.level >= 0 && x.level <= (s.isDebug ? cfg.debug.maxColorLevel : cfg.maxColorLevel))
                && s.colorLevels.Select(x => x.handId).Distinct().Count() == s.colorLevels.Count, "颜色等级无效。");
            // v1.1.6 (RULES_DELTA 9.2): a colour level never falls, so a normal run holds at least what its set started it at
            // (the blue set: all blue from level 2). A debug workspace sets levels as it likes.
            Check(s.isDebug || s.colorLevels.All(x => x.level >= cfg.StartingColorLevel(RunSet(s), x.handId)), StartingColorLevelRejected);
            Check(string.IsNullOrEmpty(s.previousPrimaryHandId) || s.previousPrimaryHandId == "scatter" || cfg.handDefinitions.Any(h => h.id == s.previousPrimaryHandId), "上一主牌型无效。");
            // v1.1.6 (RULES_DELTA 10.2): a stage past stage 24 only in a run that has entered endless mode.
            Check(s.stage != null && (StageTable.IsMain(cfg, s.stage.stageIndex) || (s.endless && s.stage.stageIndex > StageTable.FinalMainIndex(cfg) && s.stage.stageIndex <= StageTable.MaxEndlessIndex(cfg)))
                && s.stage.stageId == StageTable.At(cfg, s.stage.stageIndex).stageId, "关卡身份无效。");
            ValidateEndless(s);
            Check(ExactScoreMath.Parse(s.stage.target) > 0 && ExactScoreMath.Parse(s.stage.score) >= 0 && s.stage.remainingSubmissions >= 0
                && s.stage.submissionOrdinal >= 0 && s.stage.stageRollBonus >= 0 && s.stage.warIncomeCount >= 0 && s.stage.warIncomeCount <= cfg.Controller("C97").parameters.maxTriggersPerStage && (s.isDebug || s.stage.warIncomeCount <= s.stage.submissionOrdinal) && s.stage.capacity >= 1 && s.stage.capacity <= (s.isDebug ? cfg.debug.maxSubmitCapacity : cfg.maxSubmitCapacity), "关卡数值无效。");
            Check(s.stage.qualified == (ExactScoreMath.Compare(s.stage.score, s.stage.target) >= 0), "达标标记与累计分不一致。");
            Check(!s.stage.settled || (s.stage.qualified && s.stage.settlementId == s.runId + "/" + s.stage.stageId), "关卡结算身份无效。");
            var stageDef = Slot(s);
            Check(!s.stage.risk || stageDef.riskEnabled, "高压分支无效。");
            Check(s.isDebug || (s.stage.target == StageTarget(s, stageDef.index, s.stage.risk)
                && s.stage.reward == (s.stage.risk ? stageDef.riskReward : stageDef.normalReward)), "关卡目标或奖励与配置不符。");
            // v1.0 stage context
            Check((s.isDebug || (s.stage.stageKind ?? "") == stageDef.stageKind) && s.stage.disabledControllerIds != null && s.stage.primaryHandsUsed != null && s.stage.itemCapacityBonus >= 0, "关卡类型或首领状态缺失。");
            Check(string.IsNullOrEmpty(s.stage.modifierId) ? !s.stage.modifierNullified : cfg.bossModifiers.Any(m => m.id == s.stage.modifierId), "首领减益无效。");
            Check(s.isDebug || (s.stage.modifierId ?? "") == (stageDef.IsBoss ? PlanOf(s, stageDef.index).modifierId : ""), "首领减益与周期计划不符。");
            Check(s.stage.disabledControllerIds.Distinct(StringComparer.Ordinal).Count() == s.stage.disabledControllerIds.Length && (s.stage.disabledControllerIds.Length == 0 || (s.stage.started && !s.stage.modifierNullified && !string.IsNullOrEmpty(s.stage.modifierId))), "失效卡牌名单无效。");
            // v1.1.2 (RULES_DELTA 7.1, ruling A09; review W3 L2): no modifier fills the stage list in a normal run.
            Check(s.isDebug || s.stage.disabledControllerIds.Length == 0, "关卡失效名单无效。");
            // v1.1.2 (RULES_DELTA 4.6): under BestHandOnly the stage score is one hand's score, so it never exceeds the
            // run's highest single hand.
            Check(s.isDebug || !Fx(s, "BestHandOnly") || ExactScoreMath.Compare(s.stage.score, s.highestHandScore) <= 0, "首领减益“独木桥”下的本关得分无效。");
            Check(s.stage.settled || s.stage.disabledControllerIds.All(id => s.controllers.Any(c => c.instanceId == id) || s.stage.destroyedControllerIds.Contains(id)), "失效卡牌不在装备中。");
            Check(s.stage.primaryHandsUsed.Distinct(StringComparer.Ordinal).Count() == s.stage.primaryHandsUsed.Count && s.stage.primaryHandsUsed.All(h => cfg.handDefinitions.Any(d => d.id == h)), "本关主牌型记录无效。");
            Check(s.dice.Where(x => x.lifetime == "stage_temporary").All(x => x.createdStageId == s.stage.stageId), "临时骰来自其他关卡。");
            ValidateBindings(s);
            ValidateStageRecords(s);
            if (s.phase == "HandReady" || s.phase == "Selecting") ValidateActiveHand(s);
            if (s.phase == "StageSettlement" || s.phase == "Shop" || s.phase == "RunWon")
                Check(s.stage.settled && s.lastStageSettlement != null && s.lastStageSettlement.stageId == s.stage.stageId && s.stage.qualified, "结算阶段无效。");
            if (s.stage.settled)
            {
                var r = s.lastStageSettlement;
                Check(r != null && r.settlementId == s.stage.settlementId && r.stageId == s.stage.stageId && r.score == s.stage.score && r.target == s.stage.target
                    && r.remainingSubmissions == s.stage.remainingSubmissions, "结算回执不匹配。");
                long stageGold = cfg.Controller("C95").parameters.goldPerStage;
                Check(r.interestPrincipalCap >= cfg.maxInterestPrincipal && (r.interestPrincipalCap - cfg.maxInterestPrincipal) % cfg.interestDivisor == 0 && r.bountyIncome >= 0 && r.controllerIncome >= r.bountyIncome && (r.controllerIncome - r.bountyIncome) % stageGold == 0, "结算卡牌收益无效。");
                Check((r.stageKind ?? "") == StageKind(s) && (string.IsNullOrEmpty(r.lootKind) || cfg.lootKinds.Any(k => k.id == r.lootKind)) && (!r.rewardVoided || r.baseReward == 0), "结算首领信息无效。");
                Check(r.goldBefore >= 0 && r.pigSourceCount >= 0 && r.pig == (r.pigSourceCount > 0) && r.interestPrincipal == Math.Min(r.goldBefore, r.interestPrincipalCap)
                    && r.interest == checked((1L + r.pigSourceCount * cfg.Controller("C01").parameters.extraInterestPerTen) * (r.interestPrincipal / cfg.interestDivisor))
                    && r.unusedSubmissionReward == (r.rewardVoided ? 0 : checked((long)r.remainingSubmissions * cfg.goldPerUnusedSubmission))
                    && r.goldAfter == checked(r.goldBefore + r.baseReward + r.unusedSubmissionReward + r.interest + r.controllerIncome), "结算收益无效。");
            }
            if (s.phase == "RunWon") Check(stageDef.mainFinal, "非最终关不能胜利。");
            if (s.phase == "StageSettlement") Check(new[] { "Shop", "RunWon", "RunFailed", EndlessEndedPhase }.Contains(s.stage.settlementContinuation), "结算后继无效。");
            // v1.1.6 (RULES_DELTA 10.1-b): after stage 24 there is a shop only in endless mode.
            if (s.phase == "Shop") { Check((!stageDef.mainFinal || s.endless) && s.dice.Count > 0, "最终关或空骰组不能进入商店。"); ValidateShop(s, instances); }
            Check(s.processedReceipts.All(x => x != null && x.command != null && !string.IsNullOrEmpty(x.commandId) && x.commandId == x.command.commandId
                && x.actionSequence > 0 && x.actionSequence <= s.actionSequence && x.beforeSequence == x.actionSequence - 1 && x.effects != null && x.randomResults != null
                && x.goldBefore >= 0 && x.goldAfter >= 0 && !string.IsNullOrEmpty(x.stateHash)), "命令回执无效。");
            foreach (var r in s.processedReceipts) {
                if (r.checkedIn != null && r.checkedIn.Covers(cfg, s)) continue; // V1.1.9: committed and unchanged since its own check
                ExactScoreMath.Parse(r.score); ValidateRandomRecords(r.randomResults);
                if (r.command.kind == CommandKind.Submit) { Check(r.submission != null && r.submission.snapshot != null && r.submission.breakdown != null
                    && r.score == r.submission.breakdown.score && r.goldBefore == r.submission.snapshot.wallet, "提交回执缺少完整计分计划或冻结钱包不一致。"); ValidateSubmissionHistory(r.submission, s); }
            }
            Check(s.processedReceipts.Select(x => x.commandId).Distinct().Count() == s.processedReceipts.Count, "命令回执重复。");
            for (int i = 1; i < s.processedReceipts.Count; i++) Check(s.processedReceipts[i].actionSequence > s.processedReceipts[i - 1].actionSequence, "回执序号无序。");
            ValidateGoldChain(s);
            ValidateRandomRecords(s.lastRandomResults); ValidateRandomOverrides(s);
            if (s.lastSubmission != null) ValidateSubmissionHistory(s.lastSubmission, s);
        }

        /// <summary>v1.0: the cycle plan must be complete, legal for each cycle and free of repeats; the service counters in range.</summary>
        private void ValidateCycles(RunState s)
        {
            int cycles = StageTable.MainCycleCount(cfg);
            Check(s.cycles != null && s.cycles.Count == cycles && s.cycles.All(c => c != null), "周期计划缺失。");
            for (int i = 0; i < cycles; i++)
            {
                var plan = s.cycles[i]; var modifier = cfg.bossModifiers.FirstOrDefault(m => m.id == plan.modifierId); bool final = i == cycles - 1;
                // A debug workspace may plan any modifier for any cycle. v1.1.2 (RULES_DELTA 2): a normal run has a final
                // modifier in the last cycle and regular ones before it; the widened draw may go outside a window.
                Check(modifier != null && (s.isDebug || modifier.IsFinal == final), "周期计划里的首领减益无效。");
                Check(final ? string.IsNullOrEmpty(plan.lootKind) : cfg.lootKinds.Any(k => k.id == plan.lootKind), "周期计划里的战利品无效。");
            }
            Check(s.isDebug || s.cycles.Select(c => c.modifierId).Distinct(StringComparer.Ordinal).Count() == cycles, "周期计划里的首领减益重复。");
            Check(s.bossRerolls >= 0 && s.enchantTablePurchases >= 0 && s.interestCapPurchases >= 0 && s.interestCapPurchases <= cfg.maxInterestPrincipalPurchases, "服务购买次数无效。");
        }

        // v1.1.6 (RULES_DELTA 10, 12-c)
        public const string EndlessStateRejected = "无尽状态无效。";
        public const string EndlessPlanRejected = "无尽组计划与减益池或奖励规则不符。";
        /// <summary>
        /// v1.1.6 (RULES_DELTA 10, 12-c): the endless state. A run that has not entered endless mode has none of it. One that
        /// has is past stage 24's settlement (stage 24 itself only for the shop that comes with entering), its endless number
        /// is the current stage's, it holds the plan of every group up to the current one (and the next one once the current
        /// group's boss is settled and the run goes on), and it ends only as "stopped at stage N" for the stage that was not
        /// cleared (or the one after a cleared stage that left no permanent die). In a normal run the plans keep the rules of
        /// 10.3: modifiers from the pool, none twice within a round, a loot kind never the previous one's, a diamond upgrade
        /// in every closed segment; the loot of entering is not cycle 7's kind. A debug workspace may plan any known modifier.
        /// </summary>
        private void ValidateEndless(RunState s)
        {
            Check(s.endlessGroups != null && s.endlessGroups.All(p => p != null) && s.endlessStage >= 0 && s.endlessStoppedAt >= 0, EndlessStateRejected);
            int final = StageTable.FinalMainIndex(cfg);
            if (!s.endless)
            {
                Check(s.endlessStage == 0 && s.endlessGroups.Count == 0 && string.IsNullOrEmpty(s.endlessEntryLoot) && s.endlessStoppedAt == 0 && s.phase != EndlessEndedPhase && s.stage.stageIndex <= final, EndlessStateRejected);
                return;
            }
            var slot = Slot(s);
            Check(s.stage.stageIndex >= final && s.phase != "RunWon" && s.phase != "RunFailed" && s.endlessStage == slot.endlessStage
                && (slot.IsEndless || (s.stage.settled && s.phase == "Shop")), EndlessStateRejected);
            Check(cfg.lootKinds.Any(k => k.id == s.endlessEntryLoot), EndlessStateRejected);
            bool next = slot.IsEndless && slot.IsBoss && s.stage.settled && (s.phase == "Shop" || (s.phase == "StageSettlement" && s.stage.settlementContinuation == "Shop"));
            Check(s.endlessGroups.Count == (slot.IsEndless ? slot.endlessGroup + (next ? 1 : 0) : 1), EndlessStateRejected);
            // The end: only at the stage that was not cleared, or after a cleared one that left no permanent die.
            bool stoppedHere = s.phase == EndlessEndedPhase && slot.IsEndless && !s.stage.settled && s.endlessStoppedAt == slot.endlessStage;
            bool stoppedAfter = (s.phase == EndlessEndedPhase || (s.phase == "StageSettlement" && s.stage.settlementContinuation == EndlessEndedPhase))
                && slot.IsEndless && s.stage.settled && s.endlessStoppedAt == slot.endlessStage + 1;
            Check(s.endlessStoppedAt == 0 ? s.phase != EndlessEndedPhase && (!s.stage.settled || s.stage.settlementContinuation != EndlessEndedPhase) : stoppedHere || stoppedAfter, EndlessStateRejected);
            var pool = StageTable.EndlessModifierPool(cfg);
            for (int g = 1; g <= s.endlessGroups.Count; g++)
            {
                var plan = s.endlessGroups[g - 1];
                Check(cfg.bossModifiers.Any(m => m.id == plan.modifierId) && cfg.lootKinds.Any(k => k.id == plan.lootKind), EndlessPlanRejected);
                if (s.isDebug) continue;
                string previous = g == 1 ? s.endlessEntryLoot : s.endlessGroups[g - 2].lootKind;
                Check(pool.Any(m => m.id == plan.modifierId) && plan.lootKind != previous, EndlessPlanRejected);
                Check(g % Math.Max(1, cfg.endless.diamondLootGuaranteeEvery) != 0 || Enumerable.Range(g - Math.Max(1, cfg.endless.diamondLootGuaranteeEvery) + 1, Math.Max(1, cfg.endless.diamondLootGuaranteeEvery)).Any(k => s.endlessGroups[k - 1].lootKind == cfg.diamondLoot.kindId), EndlessPlanRejected);
            }
            if (!s.isDebug)
            {
                Check(s.endlessGroups.Select((p, i) => i / pool.Length + ":" + p.modifierId).Distinct(StringComparer.Ordinal).Count() == s.endlessGroups.Count, EndlessPlanRejected);
                Check(s.endlessEntryLoot != s.cycles[StageTable.MainCycleCount(cfg) - 2].lootKind, EndlessPlanRejected);
            }
        }

        /// <summary>
        /// v1.1.1 state owned by a stage in progress (sections 5.2, 5.3, 6, 12.1, 13): the run records, the record flag
        /// of the stage, the star pips, the cultivation marks and counts and the catch-up of growth cards. Ranges that
        /// depend only on the card (catch-up on growth cards only, star pip on C137 only, count 0-24 on cultivation cards
        /// only) are checked by ControllerRules.ValidateEquipment; this adds how the fields relate to each other.
        /// </summary>
        private void ValidateStageRecords(RunState s)
        {
            Func<string, bool> canonical = v => !string.IsNullOrEmpty(v) && v.All(ch => ch >= '0' && ch <= '9') && (v.Length == 1 || v[0] != '0');
            Check(canonical(s.highestHandScore) && canonical(s.highestClearRatioNumerator) && canonical(s.highestClearRatioDenominator), "本局纪录格式无效。");
            var high = ExactScoreMath.Parse(s.highestHandScore); var ratioN = ExactScoreMath.Parse(s.highestClearRatioNumerator); var ratioD = ExactScoreMath.Parse(s.highestClearRatioDenominator);
            Check(ratioD > 0 && System.Numerics.BigInteger.GreatestCommonDivisor(ratioN, ratioD) == 1, "最高过关倍数必须是约分后的分数，零为 0/1。");
            // A record flag needs a stage that has started and a record above zero; in a normal run it also needs a submission of this stage.
            Check(!s.stage.handRecordBroken || (s.stage.started && high > 0 && (s.isDebug || s.stage.submissionOrdinal > 0)), "本关刷新纪录的标记无效。");
            // v1.2 (RULES_DELTA 8-c): used-up items belong to a stage that has started; a normal run remembers each of them.
            Check(s.stage.itemsUsedUp >= 0 && (s.stage.started || s.stage.itemsUsedUp == 0) && (s.isDebug || s.stage.itemsUsedUp <= s.consumedItemIds.Count), "本关用掉的道具数无效。");
            if (!s.isDebug)
            {
                // A normal run only ever raises its records: no committed submission is above the highest hand, a run
                // without a valid submission has no record, and a settled stage is not above the best clear ratio.
                Check(s.submissionOrdinalGlobal > 0 || (high == 0 && ratioN == 0), "尚未提交的挑战不能有纪录。");
                Check(s.processedReceipts.Where(r => r != null && r.command != null && r.command.kind == CommandKind.Submit).All(r => ExactScoreMath.Parse(r.score) <= high), "本局最高单手低于已提交的得分。");
                Check(s.lastSubmission == null || s.lastSubmission.breakdown == null || ExactScoreMath.Parse(s.lastSubmission.breakdown.score) <= high, "本局最高单手低于最近一次提交。");
                Check(!s.stage.settled || ExactScoreMath.Parse(s.stage.score) * ratioD <= ratioN * ExactScoreMath.Parse(s.stage.target), "最高过关倍数低于已结算的关卡。");
                Check(s.stage.stageIndex > 0 || s.stage.settled || ratioN == 0, "第一关结算前不能有过关倍数。");
            }
            // Star pips: 0 outside a stage for every card; in a stage in progress every real C137 of a normal run has
            // drawn one (a debug scene may leave it at 0 = no value this stage). v1.1.7 (RULES_DELTA 7-c): 1 to 8 - the dice
            // that set the range may have left since the draw.
            bool inStage = InStage(s);
            foreach (var c in s.controllers)
                Check(c.definitionId != "C137" ? c.state.starPip == 0 : inStage ? (s.isDebug ? c.state.starPip >= 0 : c.state.starPip >= cfg.minPipValue) && c.state.starPip <= cfg.HighestPip : c.state.starPip == 0, "客串明星的本关点数无效。");
            // Cultivation marks: cards only mark faces of permanent dice. (A count cannot be tied to the marks that exist
            // now: marked faces leave with a removed or broken die, and one face can be rewritten many times.)
            Check(s.isDebug || s.dice.Where(d => d.lifetime == "stage_temporary").All(d => d.faces.All(f => !f.cultivated)), "临时骰不能带养成标记。");
            // Catch-up: (cycle - 1) whole steps of the card's growth kind, cycle 1..8 (section 5 and 9.1).
            if (!s.isDebug) foreach (var c in s.controllers) ValidateCatchup(c);
        }

        private void ValidateCatchup(ControllerInstance c)
        {
            if (c.state.growthCatchup == 0) return;
            int step = ControllerRules.IsGrowthAdditive(c.definitionId) ? cfg.growthCatchupPerCycle.additive : ControllerRules.IsGrowthMultiplier(c.definitionId) ? cfg.growthCatchupPerCycle.multiplier : ControllerRules.IsGrowthBase(c.definitionId) ? cfg.growthCatchupPerCycle.@base : 0;
            int cycles = StageTable.MainCycleCount(cfg); // a shop of endless mode takes cycle 8's catch-up (10.2-f), so this bound holds there too
            Check(step > 0 && c.state.growthCatchup % step == 0 && c.state.growthCatchup / step <= cycles - 1, "成长卡的起步补偿无效。");
        }

        private void ValidateDynamicState(ControllerInstance c, bool offer)
        {
            Check(c.state != null && c.state.fundAccrual >= 0 && c.state.fundAccrual % 3 == 0 && c.state.turnoverUnits2 >= 3, "卡牌动态状态无效。");
            Check(c.definitionId == "C41" || c.definitionId == "C52" || c.state.fundAccrual == 0, "非基金实例不能保存基金累计。");
            Check(c.definitionId == "C51" || c.state.turnoverUnits2 == 3, "非周转实例不能保存成长倍率。");
            Check(c.state.growth >= 0 && c.state.saleBonus >= 0 && (c.state.growth == 0 || ControllerRules.HasGrowthCounter(c.definitionId)), "卡牌成长值无效。");
            Check(c.definitionId == "C45" ? (offer ? string.IsNullOrEmpty(c.state.activeColor) : c.state.activeColor == "red" || c.state.activeColor == "blue") : string.IsNullOrEmpty(c.state.activeColor), "卡牌颜色状态无效。");
            if (offer) Check(c.state.fundAccrual == 0 && c.state.turnoverUnits2 == 3 && c.state.growth == 0 && c.state.saleBonus == 0 && c.state.scapegoatUses == 0, "商品不能继承旧实例状态。");
            // v1.1.1 section 5: an offer of a growth card may carry the catch-up of its shop cycle (written by W3b-2) and
            // nothing else of the new state: no star pip and no cultivation count before the card is owned.
            if (offer) Check(c.state.starPip == 0 && c.state.cultivationFacesChanged == 0 && c.state.growthCatchup >= 0 && (c.state.growthCatchup == 0 || ControllerRules.HasGrowth(c.definitionId)), "商品的成长补偿、明星点数或养成计数无效。");
        }

        /// <summary>
        /// v1.1.1 sections 5 and 9.1: every controller offer of a normal run (shelf, L1, L2) carries exactly the
        /// catch-up of the shop cycle it was generated in, which is the cycle of the open shop; 0 for a card that does
        /// not grow. A debug workspace may hold any whole, non-negative value on a growth card.
        /// </summary>
        private void ValidateOfferCatchup(RunState s, ControllerInstance c)
        {
            if (!s.isDebug) Check(c.state.growthCatchup == CatchupFor(c.definitionId, ShopCycle(s)), "商品的成长补偿与商店周期不符。");
        }

        private void ValidateBindings(RunState s)
        {
            Check(s.stage.mimicBindings != null && s.stage.controllerOrderSnapshot != null && s.stage.submissionBonusSourceIds != null && s.stage.destroyedControllerIds != null, "关卡来源快照缺失。");
            var ids = s.controllers.Select(c => c.instanceId).ToArray();
            Check(s.stage.controllerOrderSnapshot.Distinct().Count() == s.stage.controllerOrderSnapshot.Length
                && s.stage.destroyedControllerIds.Distinct().Count() == s.stage.destroyedControllerIds.Count, "关卡来源身份重复。");
            Check(s.stage.mimicBindings.All(b => b != null && !string.IsNullOrEmpty(b.sourceInstanceId))
                && s.stage.mimicBindings.Select(b => b.sourceInstanceId).Distinct().Count() == s.stage.mimicBindings.Length, "复制绑定身份无效。");
            // Settled stages retain historical bindings even after ordinary shop sales.
            if (!s.stage.settled)
                foreach (var b in s.stage.mimicBindings)
                {
                    Check(s.controllers.Any(c => c.instanceId == b.sourceInstanceId && c.definitionId == "C41") || s.stage.destroyedControllerIds.Contains(b.sourceInstanceId), "复制绑定来源无效。");
                    Check(string.IsNullOrEmpty(b.targetInstanceId) || ids.Contains(b.targetInstanceId) || s.stage.destroyedControllerIds.Contains(b.targetInstanceId), "复制绑定目标无效；仅合法损坏历史允许缺失。");
                }
            var map = s.stage.mimicBindings.ToDictionary(b => b.sourceInstanceId, b => b.targetInstanceId, StringComparer.Ordinal);
            foreach (var start in map.Keys)
            {
                var seen = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal); string current = start;
                while (!string.IsNullOrEmpty(current) && map.ContainsKey(current)) { Check(seen.Add(current) && seen.Count <= cfg.debug.maxControllerInstances, "复制绑定不能成环。"); current = map[current]; }
            }
        }

        private void ValidateActiveHand(RunState s)
        {
            Check(s.stage.started && !s.stage.settled && (s.isDebug || s.stage.remainingSubmissions > 0) && s.dice.Count > 0, "活动关卡无效。");
            Check(s.hand != null && s.hand.orderedLockedIds != null && s.hand.currentResults != null && s.hand.c05UsedEmitterIds != null && s.hand.rollBonusSourceIds != null, "手牌状态缺失。");
            Check(s.hand.rollsRemaining >= 0 && s.hand.rollsUsed >= 0 && s.hand.hasRolled == (s.hand.rollsUsed > 0) && !string.IsNullOrEmpty(s.hand.handId), "投掷预算无效。");
            Check(!(s.hand.redWave && s.hand.blueWave), "红色浪潮与蓝色浪潮不能同时生效。");
            // v1.1.1 section 8: the free unlock can only have been used after a roll, and in a normal run only while a
            // C154 source is in force (cards do not leave or change during a hand).
            // v1.1.6 (RULES_DELTA 7-d): at most the hand's allowance (the largest among the C154 sources: 1, or 2 for a
            // diamond); the count of further uses only exists once the first one is used.
            Check(s.hand.unlockCardExtraUses >= 0 && (s.hand.unlockCardExtraUses == 0 || s.hand.unlockCardUsed), "免费撤回标记无效。");
            Check(!s.hand.unlockCardUsed || (s.hand.hasRolled && (s.isDebug || FreeUnlocksUsed(s.hand) <= ControllerRules.FreeUnlocksPerHand(cfg, Sources(s)))), "免费撤回标记无效。");
            Check(s.hand.currentResults.Count == s.dice.Count && s.hand.currentResults.All(r => r != null && s.dice.Any(d => d.dieId == r.dieId))
                && s.hand.currentResults.Select(x => x.dieId).Distinct().Count() == s.dice.Count, "当前骰结果身份不匹配。");
            Check(s.hand.orderedLockedIds.Count <= s.stage.capacity && s.hand.orderedLockedIds.Distinct().Count() == s.hand.orderedLockedIds.Count
                && s.hand.orderedLockedIds.All(id => s.hand.currentResults.Any(r => r.dieId == id && r.isLocked && r.hasRolled)), "锁定数组无效。");
            Check(s.hand.currentResults.All(r => r.isLocked == s.hand.orderedLockedIds.Contains(r.dieId)), "锁定标志不一致。");
            foreach (var r in s.hand.currentResults.Where(x => x.hasRolled))
            {
                var die = FindDie(s, r.dieId); var face = die.faces.FirstOrDefault(f => f.faceId == r.currentFaceId);
                Check(r.currentPip >= cfg.minPipValue && r.currentPip <= cfg.MaxPip(die) && face != null && r.currentColor == face.baseColor, "当前物理面或覆盖值无效。");
            }
            Check(s.phase != "HandReady" || (!s.hand.hasRolled && s.hand.orderedLockedIds.Count == 0 && s.hand.currentResults.All(r => !r.hasRolled)), "首掷前状态不一致。");
            Check(s.phase != "Selecting" || (s.hand.hasRolled && s.hand.currentResults.All(r => r.hasRolled)), "选择阶段缺少投掷结果。");
            var c05 = Sources(s).Where(x => x.abilityId == "C05").Select(x => x.emitterId).ToArray();
            Check(s.hand.c05UsedEmitterIds.Distinct().Count() == s.hand.c05UsedEmitterIds.Count && s.hand.c05UsedEmitterIds.All(c05.Contains), "C05来源触发记录无效。");
            // v1.1.2 (RULES_DELTA 7.1): the per-hand list only exists under an active DisableRandomPerHand, holds at most
            // `amount` distinct cards of the current row, and none of them is on the stage list.
            var handOff = s.hand.disabledControllerIds;
            Check(handOff != null && handOff.Distinct(StringComparer.Ordinal).Count() == handOff.Length
                && handOff.All(id => s.controllers.Any(c => c.instanceId == id) || s.stage.destroyedControllerIds.Contains(id))
                && handOff.All(id => !s.stage.disabledControllerIds.Contains(id))
                && (handOff.Length == 0 || (s.isDebug || (Fx(s, "DisableRandomPerHand") && handOff.Length <= cfg.Modifier(s.stage.modifierId).amount))), "本手失效卡牌名单无效。");
        }

        private void ValidateShop(RunState s, string[] instances)
        {
            var shop = s.shop;
            Check(shop != null && shop.generated && shop.offers != null && !string.IsNullOrEmpty(shop.generationId) && shop.controllerRefreshCount >= 0
                && shop.controllerGeneration == shop.controllerRefreshCount && shop.selfStudyUsed >= 0 && shop.selfStudyUsed <= cfg.shop.selfStudyLimit
                && shop.selfDieUpgradeUsed >= 0 && shop.selfDieUpgradeUsed <= cfg.shop.selfDieUpgradeLimit && (shop.altarGrowthCount == 0 || shop.altarGrowthCount == 1), "商店状态无效。");
            Check(shop.offers.All(x => x != null && !string.IsNullOrEmpty(x.offerId)) && shop.offers.Select(x => x.offerId).Distinct().Count() == shop.offers.Count, "商品身份重复。");
            Check(shop.offers.Count(o => o.category == "controller" && Shelf(o)) <= ControllerOfferCount(s) && shop.offers.Count(o => o.category == "consumable" && Shelf(o)) <= ConsumableOfferCount(s), "商品格数量超限。");
            // v1.0 gift groups
            Check(shop.groups != null && shop.groups.All(g => g != null && !string.IsNullOrEmpty(g.groupId) && g.picks >= 1 && g.picked >= 0 && g.picked <= g.picks
                && (g.groupId == "LOOT" ? cfg.lootKinds.Any(k => k.id == g.kind) : g.groupId == "GIFT_" + g.kind && (g.kind == "C111" || g.kind == "C113")))
                && shop.groups.Select(g => g.groupId).Distinct(StringComparer.Ordinal).Count() == shop.groups.Count, "赠礼组无效。");
            Check(shop.offers.All(o => Shelf(o) ? o.category != "gold" && o.levels == 0 : shop.groups.Any(g => g.groupId == o.groupId) && o.levels >= 0), "赠礼报价无效。");
            Check(shop.acquiredControllerIds != null && shop.acquiredControllerIds.Distinct(StringComparer.Ordinal).Count() == shop.acquiredControllerIds.Count
                && shop.acquiredControllerIds.All(id => s.controllers.Any(c => c.instanceId == id)), "本店购入记录无效。");
            // v1.1 (user decision D on stacked C98 discounts): one paid price per card bought from this shop's shelf, between
            // 1 and the card's list price, and none for a card claimed as loot.
            Check(shop.paidControllerPrices != null && shop.paidControllerPrices.All(p => p != null && shop.acquiredControllerIds.Contains(p.instanceId))
                && shop.paidControllerPrices.Select(p => p.instanceId).Distinct(StringComparer.Ordinal).Count() == shop.paidControllerPrices.Count, "本店买价记录无效。");
            foreach (var p in shop.paidControllerPrices)
            {
                var bought = s.controllers.First(c => c.instanceId == p.instanceId);
                // v1.1.6: the bound is the card's list price now (a card can only gain value in the shop it was bought in).
                Check(p.paid >= 1 && p.paid <= ControllerRules.ListPrice(bought, cfg), "本店买价记录无效。");
            }
            foreach (var o in shop.offers.Where(o => o.category == "controller" && o.sold && o.controller != null && shop.acquiredControllerIds.Contains(o.controller.instanceId)))
                Check(Shelf(o) == shop.paidControllerPrices.Any(p => p.instanceId == o.controller.instanceId), "本店买价记录无效。");
            // v1.1.6 (RULES_DELTA 2.6-d): one resale cap per diamond merged in this shop and still held. Only a card that is
            // not unique merges, and each of its three parts resold for something, so the cap is never below zero.
            Check(shop.mergedSaleCaps != null && shop.mergedSaleCaps.All(p => p != null && p.paid >= 0
                    && s.controllers.Any(c => c.instanceId == p.instanceId && c.alive && c.star == 2 && !ControllerRules.IsUniqueController(c.definitionId, cfg)))
                && shop.mergedSaleCaps.Select(p => p.instanceId).Distinct(StringComparer.Ordinal).Count() == shop.mergedSaleCaps.Count, MergedSaleCapRejected);
            foreach (var g in shop.groups)
            {
                var own = shop.offers.Where(o => o.groupId == g.groupId).ToArray();
                Check(own.Count(o => o.sold) == g.picked && (!own.Any(o => o.sold && o.category == "gold") || g.picked == 1), "赠礼领取记录无效。");
                Check(!g.closed || g.picked >= 1, "赠礼组关闭状态无效。");
            }
            foreach (var o in shop.offers)
            {
                Check(o.category == "controller" || o.controller == null || EmptyOfferController(o.controller), "非卡牌报价携带了卡牌数据。");
                Check(o.category == "new_die" || o.die == null || EmptyOfferDie(o.die), "非新骰报价携带了骰子数据。");
                bool known = o.category == "controller" ? cfg.controllers.Any(x => x.id == o.contentId)
                    : o.category == "consumable" ? cfg.consumables.Any(x => x.id == o.contentId)
                    : o.category == "hand_upgrade" ? cfg.handDefinitions.Any(x => x.id == o.contentId) || cfg.colorDefinitions.Any(x => x.id == o.contentId)
                    : o.category == "die_upgrade" ? cfg.diceUpgrades.Any(x => x.id == o.contentId)
                    : o.category == "service" ? cfg.services.Any(x => x.id == o.contentId && x.id != "O03")
                    : o.category == "gold" ? o.contentId == "GOLD" && o.basePrice == cfg.lootGoldValue
                    // v1.1.6 (RULES_DELTA 4-d): a diamond-upgrade offer lies in the loot group of that kind and names a card.
                    : o.category == DiamondUpgradeCategory ? cfg.controllers.Any(x => x.id == o.contentId) && !string.IsNullOrEmpty(o.targetInstanceId)
                        && shop.groups.Any(g => g.groupId == o.groupId && g.groupId == "LOOT" && g.kind == GameConfig.DiamondLootKindId)
                    : o.category == "new_die" && o.contentId == "O03" && o.die != null;
                Check(o.category == DiamondUpgradeCategory || string.IsNullOrEmpty(o.targetInstanceId), "非钻石升级报价携带了目标卡牌。");
                Check(known && o.basePrice >= 0 && o.priceReasons != null && o.batchId == (Shelf(o) ? BatchId(shop, o.category) : shop.generationId + "/" + o.groupId), "商品定义或批次无效。");
                // v1.1.5 (independent review F08): a price paid only for a bought shelf offer, never negative.
                Check(o.paidPrice >= 0 && (o.sold || o.paidPrice == 0) && (Shelf(o) || o.paidPrice == 0), "商品买价无效。");
                if (o.category == "controller")
                {
                    var c = o.controller;
                    // v1.1.6 (RULES_DELTA 2.1-a, 11-d): a card on offer is one-star and carries at most one enchantment.
                    Check(c != null && c.star == 1 && (c.extraEnchantmentIds == null || c.extraEnchantmentIds.Length == 0), "卡牌商品的星级或附魔无效。");
                    Check(c != null && c.alive && c.definitionId == o.contentId && ControllerRules.IsEnchantmentLegal(c.definitionId, c.enchantmentId, cfg)
                        && c.acquiredSerial > 0 && c.acquiredSerial < s.nextItemSerial && c.instanceId == "ITEM_" + c.acquiredSerial.ToString("D5")
                        && o.basePrice == cfg.Controller(c.definitionId).buyPrice, "卡牌商品实例无效。");
                    ValidateDynamicState(c, true); ValidateOfferCatchup(s, c);
                }
                if (o.category == "new_die") { cfg.ValidateFaces(o.die.faces); Check(o.basePrice == QuoteNewDie(o.die), "新骰报价不匹配。"); }
                ValidateOfferForSet(s, o); // v1.1.7 (RULES_DELTA 7-c)
            }
            ValidatePaidPrices(s);
            // v1.1.6 (RULES_DELTA 4-d): while the diamond upgrade is unclaimed its candidates are exactly the live one-star
            // cards held now, in card-row order; once claimed, exactly one of its offers is taken and that card is a diamond.
            var diamondGroup = shop.groups.FirstOrDefault(g => g.groupId == "LOOT" && g.kind == GameConfig.DiamondLootKindId);
            if (diamondGroup != null)
            {
                var upgrades = shop.offers.Where(o => o.groupId == diamondGroup.groupId && o.category == DiamondUpgradeCategory).ToArray();
                Check(shop.offers.Where(o => o.groupId == diamondGroup.groupId).All(o => o.category == DiamondUpgradeCategory || o.category == "gold") && upgrades.Count(o => o.sold) <= 1, "钻石升级的候选无效。");
                // (A debug workspace edits its cards freely; a stale candidate there is refused when it is claimed.)
                if (!s.isDebug && !diamondGroup.closed && diamondGroup.picked == 0)
                    Check(upgrades.Select(o => o.targetInstanceId + "/" + o.contentId).SequenceEqual(s.controllers.Where(c => c.alive && c.star == 1).Select(c => c.instanceId + "/" + c.definitionId)), "钻石升级的候选与持有的一星卡牌不符。");
                // The upgraded card may have been sold since; while it is held it is a diamond of that definition.
                foreach (var taken in upgrades.Where(o => o.sold))
                    Check(s.controllers.All(c => c.instanceId != taken.targetInstanceId || (c.star == 2 && c.definitionId == taken.contentId)), "已领取的钻石升级与卡牌不符。");
            }
            else Check(shop.offers.All(o => o.category != DiamondUpgradeCategory), "钻石升级报价不在战利品里。");
            foreach (var category in new[] { "controller", "consumable", "hand_upgrade", "die_upgrade", "service" })
            { var offers = shop.offers.Where(o => o.category == category).ToArray(); Check(offers.Select(o => (o.groupId ?? "") + "/" + o.contentId).Distinct().Count() == offers.Length, "同批商品定义重复。"); }
            var cards = shop.offers.Where(o => o.category == "controller").Select(o => o.controller).ToArray();
            Check(cards.Select(c => c.instanceId).Distinct().Count() == cards.Length && shop.offers.Where(o => o.category == "controller" && !o.sold).All(o => !instances.Contains(o.controller.instanceId)), "商品实例与装备身份冲突。");
        }

        /// <summary>
        /// v1.1.5 (independent review round 7, F20): the gold runs on from one command to the next. Every command's receipt
        /// keeps the gold the run held before it and after it, and a run keeps all its receipts from its NewRun on, so in a run
        /// each receipt starts with what the one before left, and the last leaves what the run holds now. A purchase edited
        /// together with its own receipt (a lower price, the gold kept) passes the checks of that receipt alone but no longer
        /// joins the next one, or the wallet. A debug workspace starts without the receipts of the run it copies and may set
        /// any amount of gold, so only the receipts' own checks apply there.
        /// </summary>
        private static void ValidateGoldChain(RunState s)
        {
            if (s.debugWorkspace || s.processedReceipts.Count == 0) return;
            const string broken = "命令回执的金币前后不接。";
            for (int i = 1; i < s.processedReceipts.Count; i++) Check(s.processedReceipts[i].goldBefore == s.processedReceipts[i - 1].goldAfter, broken);
            Check(s.processedReceipts[s.processedReceipts.Count - 1].goldAfter == s.gold, broken);
        }

        /// <summary>
        /// v1.1.5 (independent review round 4, F10): what a bought offer shows is what its purchase charged. Every purchase
        /// leaves one "Purchased" effect (offer id, price, gold left) in the receipt of its Buy command and a run keeps its
        /// receipts, so a bought offer has exactly one and its paid price equals it, and an offer still for sale has none. A
        /// card bought from the shelf also keeps its price in the shop's card price list, which must agree. Only a debug
        /// workspace, which starts without the receipts of the run it copies, may hold a bought offer without one.
        /// </summary>
        private void ValidatePaidPrices(RunState s)
        {
            const string mismatch = "商品买价与购买回执不符。";
            var charged = new Dictionary<string, List<long>>(StringComparer.Ordinal);
            foreach (var r in s.processedReceipts)
            {
                if (r == null || r.effects == null) continue;
                var bought = r.effects.Where(e => e != null && e.kind == "Purchased").ToArray();
                if (bought.Length == 0) continue;
                // The purchase is the receipt's own: one per Buy command, for the offer that command named, paid from the gold
                // the command started with; what was there, less the price, plus any loot gold the purchase gave, is what was
                // left, as both the receipt and the purchase recorded it.
                var p = bought[0];
                // v1.1.6 (RULES_DELTA 3-e): a purchase that completed a merge also gave the gold of the repeated enchantments.
                long lootGold = r.effects.Where(e => e != null && (e.kind == "LootGold" || e.kind == MergeCashEffect)).Sum(e => e.newValue);
                Check(bought.Length == 1 && r.command != null && r.command.kind == CommandKind.Buy && p.detail != null && p.detail == r.command.offerId
                    && p.oldValue >= 0 && p.oldValue <= r.goldBefore && p.newValue == r.goldAfter && r.goldAfter == checked(r.goldBefore - p.oldValue + lootGold), mismatch);
                if (!charged.TryGetValue(p.detail, out var list)) charged[p.detail] = list = new List<long>();
                list.Add(p.oldValue);
            }
            foreach (var o in s.shop.offers)
            {
                charged.TryGetValue(o.offerId, out var prices);
                // A debug workspace (debugWorkspace; a copy of a normal run keeps isDebug false until its first command).
                Check(o.sold ? (prices == null ? s.debugWorkspace : prices.Count == 1 && prices[0] == o.paidPrice) : prices == null, mismatch);
                var card = o.category == "controller" && o.sold && o.controller != null ? s.shop.paidControllerPrices.FirstOrDefault(p => p.instanceId == o.controller.instanceId) : null;
                Check(card == null || card.paid == o.paidPrice, mismatch);
            }
        }

        private void ValidateRandomOverrides(RunState s)
        {
            Check(s.randomOverrides.All(x => x != null) && s.randomOverrides.Select(x => x.kind + "/" + x.sourceId).Distinct().Count() == s.randomOverrides.Count, "随机覆盖重复或缺失。");
            Check(s.randomOverrides.Count == 0 || (s.isDebug && s.debugWorkspace), "正常挑战不允许随机覆盖。");
            foreach (var o in s.randomOverrides)
            {
                if (o.kind == "C53") Check(s.controllers.Any(c => c.instanceId == o.sourceId && c.definitionId == "C53") && cfg.Controller("C53").parameters.factorUnits2.Any(u => u.ToString(System.Globalization.CultureInfo.InvariantCulture) == o.value), "C53覆盖必须指向真实所有者和合法倍率。");
                else if (o.kind == "C45") Check(s.controllers.Any(c => c.instanceId == o.sourceId && c.definitionId == "C45") && (o.value == "red" || o.value == "blue"), "C45覆盖无效。");
                else if (o.kind == "C42") Check(Sources(s).Any(c => c.emitterId == o.sourceId && c.abilityId == "C42") && (o.value == "break" || o.value == "keep"), "C42覆盖无效。");
                else if (o.kind == "Glass") Check(s.dice.Any(d => d.dieId == o.sourceId && d.isGlass) && (o.value == "break" || o.value == "keep"), "玻璃覆盖无效。");
                else throw new RuleViolation("未知随机覆盖类型。");
            }
        }

        private static void ValidateRandomRecords(System.Collections.Generic.IEnumerable<RandomRecord> records)
        {
            Check(records.All(r => r != null && new[] { "dice", "shop", "effect", "stage" }.Contains(r.stream) && r.beforeState != 0 && r.afterState != 0
                && r.range > 0 && r.rawTicket >= 0 && r.rawTicket < r.range && r.rawValue != null && r.appliedValue != null), "随机回执无效。");
        }

        private void ValidateSubmissionHistory(SubmissionRecord record, RunState s)
        {
            Check(record.snapshot != null && record.breakdown != null && record.snapshot.runId == s.runId && record.snapshot.configVersion == cfg.configVersion, "提交历史身份无效。");
            Check(record.snapshot.handLevels != null && record.snapshot.handLevels.Length == cfg.handDefinitions.Length
                && record.snapshot.colorLevels != null && record.snapshot.colorLevels.Length == cfg.colorDefinitions.Length
                && record.snapshot.equippedControllers != null && record.snapshot.mimicBindings != null && record.snapshot.resolvedRandomChoices != null, "提交历史必须保留完整等级和来源快照。");
            // v1.1.7 (RULES_DELTA 7-b): the trait is the run's for the whole run, so every frozen submission names the same one.
            Check(ControllerRules.HasTrait(record.snapshot.trait) ? IsTrait(s, record.snapshot.trait.definitionId) && record.snapshot.trait.state != null : !ControllerRules.HasTrait(s.trait), TraitRejected);
            Check(record.snapshot.dice != null && record.snapshot.dice.All(d => d != null), "提交历史骰面缺失。");
            foreach (var die in record.snapshot.dice)
            {
                cfg.ValidateFaces(die.permanentFacesCopy);
                var face = die.permanentFacesCopy.FirstOrDefault(f => f.faceId == die.faceId);
                Check(face != null && die.permanentSixFaceSum == die.permanentFacesCopy.Sum(f => f.permanentPip)
                    && die.isGold == face.isGold && die.currentColor == face.baseColor, "提交历史与冻结物理面不一致。");
            }
            var expected = ScoreCalculator.Evaluate(record.snapshot, cfg);
            var a = new StringBuilder(); var b = new StringBuilder(); AppendCanonical(a, record.breakdown); AppendCanonical(b, expected);
            Check(a.ToString() == b.ToString(), "提交历史明细与冻结快照不一致。");
        }
    }
}
