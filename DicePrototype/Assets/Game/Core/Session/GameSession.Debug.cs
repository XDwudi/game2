using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace DiceCraft.Core
{
    public sealed partial class GameSession
    {
        /// <param name="startingSetId">v1.1.6 (RULES_DELTA 9): the starting set of a blank workspace (empty: the standard set);
        /// a workspace copied from a run keeps that run's set. A scene can change it later (DebugScene.startingSetId).</param>
        public static GameSession CreateDebugWorkspace(GameConfig config, ISaveStore debugStore, RunState source = null, string startingSetId = null)
        {
            var result = new GameSession(config, debugStore);
            var snapshot = source == null ? result.CreateRun(new SessionCommand { commandId = "debug-blank", seed = 1, startingSetId = startingSetId }) : source.Clone();
            result.ValidateState(snapshot);
            snapshot.sourceRunId = source == null ? "blank" : source.runId;
            snapshot.runId = "DEBUG_" + Guid.NewGuid().ToString("N");
            snapshot.debugWorkspace = true; result.DropTrait(snapshot); // v1.1.7 (docs/specs/v117/RULES_DELTA.md 3-g): a workspace has no trait
            snapshot.actionSequence = 0; snapshot.processedReceipts.Clear(); snapshot.lastEffects.Clear(); snapshot.lastRandomResults.Clear();
            snapshot.lastSubmission = null;
            if (snapshot.stage.settled)
            {
                snapshot.stage.settlementId = snapshot.runId + "/" + snapshot.stage.stageId;
                snapshot.lastStageSettlement.settlementId = snapshot.stage.settlementId;
            }
            result.ValidateState(snapshot); result.state = snapshot;
            return result;
        }

        public DebugScene ExportDebugScene() { lock (gate) return state == null ? null : DebugScene.FromState(state); }

        public CommandResult AbandonPendingSave()
        {
            lock (gate)
            {
                if (pendingSaveState == null) return Reject("没有待放弃的存档。");
                pendingSaveState = null; pendingReceipt = null;
                return new CommandResult { accepted = true, noChange = true };
            }
        }

        private void ApplyDebugScene(RunState s, DebugScene input)
        {
            Check(s.debugWorkspace, "调试修改只能在独立调试工作区执行。");
            Check(input != null && input.configVersion == cfg.configVersion, "调试场景配置版本无效。");
            Check(input.dice != null && input.controllers != null && input.inventory != null && input.handLevels != null && input.colorLevels != null
                && input.orderedLockedIds != null && input.c05UsedEmitterIds != null && input.randomOverrides != null, "调试场景缺少集合。");
            Check(input.dice.Count >= 1 && input.dice.Count <= cfg.debug.maxDice && input.dice.All(x => x != null), "调试骰池必须为1至32颗。");
            Check(input.controllers.All(x => x != null) && input.inventory.All(x => x != null) && input.handLevels.All(x => x != null) && input.colorLevels.All(x => x != null), "调试场景存在空元素。");
            foreach (var die in input.dice) cfg.ValidateFaces(die.faces);
            Check(input.capacityOverride >= 1 && input.capacityOverride <= cfg.debug.maxSubmitCapacity, "调试提交容量必须为1至32。");
            Check(input.gold >= 0 && input.gold <= cfg.debug.maxEditableWallet && input.submissionOrdinalGlobal >= 0 && StageTable.IsMain(cfg, input.stageIndex), "调试钱包或关卡无效。");
            Check(input.remainingSubmissions >= -1 && input.remainingSubmissions <= cfg.debug.maxEditableBudget
                && input.rollsRemaining >= -1 && input.rollsRemaining <= cfg.debug.maxEditableBudget
                && input.submissionOrdinal >= 0 && input.submissionOrdinal <= cfg.debug.maxEditableBudget
                && input.stageRollBonus >= 0 && input.stageRollBonus <= cfg.debug.maxEditableBudget, "调试预算输入必须为0至999，-1仅表示使用默认预算。");
            // v1.1.6 (RULES_DELTA 9): the scene may name the run's starting set (empty keeps the workspace's); the slot purchases
            // are counted against that set's slots.
            Check(string.IsNullOrEmpty(input.startingSetId) || cfg.IsStartingSet(input.startingSetId), "调试场景的骰组无效。");
            var sceneSet = cfg.StartingSet(string.IsNullOrEmpty(input.startingSetId) ? s.startingSetId : input.startingSetId);
            Check(input.rollsUsed >= 0 && input.rollsUsed <= cfg.debug.maxEditableBudget && input.warIncomeCount >= 0 && input.warIncomeCount <= cfg.Controller("C97").parameters.maxTriggersPerStage
                && input.controllerSlotPurchases >= 0 && input.controllerSlotPurchases <= sceneSet.maxOrdinaryControllerSlots - sceneSet.initialControllerSlots, "调试场景的投掷次数、以战养战次数或栏位购买次数无效。");
            Check(input.randomOverrides.All(x => x != null), "调试随机覆盖不完整。");
            Check(string.IsNullOrEmpty(input.modifierId) || cfg.bossModifiers.Any(m => m.id == input.modifierId), "调试场景的首领减益无效。");
            Check(string.IsNullOrEmpty(input.difficultyId) || cfg.difficulties.Any(d => d.id == input.difficultyId), "调试场景的难度无效。");
            Check(input.itemCapacityBonus >= 0 && input.itemsUsedUp >= 0 && input.itemsUsedUp <= cfg.debug.maxEditableBudget && input.interestCapPurchases >= 0 && input.interestCapPurchases <= cfg.maxInterestPrincipalPurchases && !(input.redWave && input.blueWave)
                && (input.primaryHandsUsed == null || input.primaryHandsUsed.All(h => cfg.handDefinitions.Any(d => d.id == h))), "调试场景的首领或道具状态无效。");
            // Only a target already lost in the committed history may remain unresolved.
            var historicalMissing = s.stage == null ? Array.Empty<string>() : s.stage.destroyedControllerIds.ToArray();
            var draft = input.Clone();
            s.isDebug = true; s.debugCapacityOverride = draft.capacityOverride;
            if (!string.IsNullOrEmpty(draft.difficultyId)) s.difficultyId = draft.difficultyId;
            s.startingSetId = sceneSet.id;
            s.dice = draft.dice; s.controllers = draft.controllers; s.inventory = draft.inventory;
            // v1.1.1 section 8: an item given without a use count is as created (3 for a key ring, 1 otherwise); an
            // explicit count is kept and checked by ValidateState (1 to the configured uses).
            foreach (var item in s.inventory.Where(i => i.usesRemaining <= 0 && cfg.consumables.Any(c => c.id == i.contentId))) item.usesRemaining = Math.Max(1, cfg.Consumable(item.contentId).initialUses);
            s.handLevels = draft.handLevels; s.colorLevels = draft.colorLevels; s.gold = draft.gold;
            s.seed = draft.seed; s.diceRngState = draft.diceRngState; s.shopRngState = draft.shopRngState; s.effectRngState = draft.effectRngState;
            s.consumableSlots = draft.consumableSlots; s.itemDiscount = draft.itemDiscount;
            s.controllerOfferPurchases = draft.controllerOfferPurchases; s.consumableOfferPurchases = draft.consumableOfferPurchases; s.freeFirstRefreshOwned = draft.freeFirstRefreshOwned;
            s.previousPrimaryHandId = draft.previousPrimaryHandId; s.submissionOrdinalGlobal = draft.submissionOrdinalGlobal; s.randomOverrides = draft.randomOverrides;
            s.interestCapPurchases = draft.interestCapPurchases;
            // v1.1.1: the scene carries the records of the debug run itself; empty means the new-run values. Their
            // format and relations are checked by ValidateState like every other candidate.
            s.highestHandScore = string.IsNullOrEmpty(draft.highestHandScore) ? "0" : draft.highestHandScore;
            s.highestClearRatioNumerator = string.IsNullOrEmpty(draft.highestClearRatioNumerator) ? "0" : draft.highestClearRatioNumerator;
            s.highestClearRatioDenominator = string.IsNullOrEmpty(draft.highestClearRatioDenominator) ? "1" : draft.highestClearRatioDenominator;
            s.controllerSlotPurchases = draft.controllerSlotPurchases; s.controllerSlots = sceneSet.initialControllerSlots + draft.controllerSlotPurchases; s.failureReason = null; s.lastSubmission = null; s.lastStageSettlement = null; s.shop = null;
            s.nextDieSerial = Math.Max(s.nextDieSerial, checked(s.dice.Max(d => d.createdSerial) + 1));
            int maxController = s.controllers.Select(c => c.acquiredSerial).DefaultIfEmpty(0).Max();
            int maxItem = s.inventory.Select(i => ParseItemSerial(i.instanceId)).DefaultIfEmpty(0).Max();
            s.nextItemSerial = Math.Max(s.nextItemSerial, checked(Math.Max(maxController, maxItem) + 1));
            Check(!s.inventory.Any(i => s.consumedItemIds.Contains(i.instanceId)), "已消耗的实例ID不能复用；请创建新实例。");
            var stage = StageTable.At(cfg, draft.stageIndex);
            // v1.1.6 (M3): a scene is a stage of the main line, so the workspace leaves endless mode; DebugEndlessStage enters
            // it again and goes to an endless stage with the scene's cards and dice.
            s.endless = false; s.endlessStage = 0; s.endlessGroups = new List<CyclePlan>(); s.endlessEntryLoot = ""; s.endlessStoppedAt = 0;
            s.stage = new StageState {
                stageId = stage.stageId, stageIndex = draft.stageIndex, risk = draft.risk, target = draft.target, score = draft.score,
                capacity = draft.capacityOverride, reward = draft.risk ? stage.riskReward : stage.normalReward,
                stageKind = stage.stageKind, modifierId = draft.modifierId ?? "", itemCapacityBonus = draft.itemCapacityBonus,
                primaryHandsUsed = (draft.primaryHandsUsed ?? new List<string>()).Distinct(StringComparer.Ordinal).ToList(),
                disabledControllerIds = ControllerRules.DisabledBy(s.controllers, cfg, draft.modifierId),
                remainingSubmissions = draft.remainingSubmissions < 0 ? ControllerRules.SubmissionBudget(s.controllers, cfg, null, StageRules.For(cfg, draft.modifierId, ControllerRules.DisabledBy(s.controllers, cfg, draft.modifierId)), s.trait) : draft.remainingSubmissions,
                submissionOrdinal = draft.submissionOrdinal, stageRollBonus = draft.stageRollBonus, warIncomeCount = draft.warIncomeCount, started = true,
                controllerOrderSnapshot = s.controllers.Select(c => c.instanceId).ToArray(),
                mimicBindings = draft.mimicBindings ?? ControllerRules.FreezeBindings(s.controllers.ToArray()),
                destroyedControllerIds = historicalMissing.ToList(),
                submissionBonusSourceIds = s.controllers.Where(c => c.HasEnchantment("submit1")).Select(c => c.instanceId).ToArray(),
                qualified = ExactScoreMath.Compare(draft.score, draft.target) >= 0,
                // v1.1.1: a scene builds a stage in progress, so it may say that the record was already beaten in it.
                // Star pips come with the scene's controllers as given (1-8, or 0 = no value); applying a scene never draws.
                handRecordBroken = draft.handRecordBroken, itemsUsedUp = draft.itemsUsedUp
            };
            ValidateBindings(s);
            foreach (var die in s.dice.Where(d => d.lifetime == "stage_temporary")) die.createdStageId = stage.stageId;
            Check((draft.handDisabledControllerIds ?? new List<string>()).All(id => s.controllers.Any(c => c.instanceId == id)), "调试场景的本手失效卡牌不在装备中。");
            StartHand(s, (draft.handDisabledControllerIds ?? new List<string>()).Distinct(StringComparer.Ordinal).ToArray());
            if (draft.rollsRemaining >= 0) s.hand.rollsRemaining = draft.rollsRemaining;
            s.hand.redWave = draft.redWave; s.hand.largeBuff = draft.largeBuff; s.hand.smallBuff = draft.smallBuff; s.hand.blueWave = draft.blueWave; s.hand.doubleScore = draft.doubleScore;
            s.hand.c05UsedEmitterIds = draft.c05UsedEmitterIds; s.hand.unlockCardUsed = draft.unlockCardUsed; s.hand.unlockCardExtraUses = draft.unlockCardExtraUses;
            if (draft.currentResults != null)
            {
                Check(draft.currentResults.All(r => r != null), "调试当前结果不完整。");
                s.hand.currentResults = draft.currentResults;
                foreach (var r in s.hand.currentResults)
                {
                    var d = FindDie(s, r.dieId);
                    if (r.hasRolled)
                    {
                        var face = d.faces.FirstOrDefault(f => f.faceId == r.currentFaceId);
                        Check(face != null, "调试物理面ID无效。"); r.currentColor = face.baseColor;
                        if (!r.remoteOverride) r.currentPip = face.permanentPip;
                    }
                    r.isLocked = draft.orderedLockedIds.Contains(r.dieId);
                }
                s.hand.hasRolled = s.hand.currentResults.Any(r => r.hasRolled);
                s.hand.rollsUsed = s.hand.hasRolled ? Math.Max(1, draft.rollsUsed) : 0;
                s.hand.orderedLockedIds = draft.orderedLockedIds;
                s.phase = s.hand.hasRolled ? "Selecting" : "HandReady";
            }
            else Check(draft.orderedLockedIds.Count == 0, "没有当前结果时不能指定已锁骰。");
            s.lastEffects.Add(new EffectRecord { kind = "DebugSceneApplied", sourceId = s.sourceRunId, detail = draft.note, newValue = s.stage.capacity });
        }

        private static int ParseItemSerial(string id)
        {
            int n;
            Check(id != null && id.StartsWith("ITEM_", StringComparison.Ordinal) && int.TryParse(id.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out n), "物品实例ID格式无效。");
            return int.Parse(id.Substring(5), CultureInfo.InvariantCulture);
        }

        private bool ReorderControllers(RunState s, string[] order)
        {
            RequirePhase(s, "Shop", "StagePreview");
            Check(order != null && order.Length == s.controllers.Count && order.Distinct(StringComparer.Ordinal).Count() == order.Length
                && order.All(id => s.controllers.Any(c => c.instanceId == id)), "卡牌调序必须保留同一组实例。");
            if (order.SequenceEqual(s.controllers.Select(c => c.instanceId))) return false;
            s.controllers = order.Select(id => s.controllers.First(c => c.instanceId == id)).ToList();
            if (s.phase == "StagePreview") RefreshPreviewBudgets(s);
            SyncDiamondLoot(s); // v1.1.6 (RULES_DELTA 4-d): the diamond-upgrade candidates stand in card-row order
            s.lastEffects.Add(new EffectRecord { kind = "ControllersReordered", detail = string.Join(",", order) });
            return true;
        }

        private RandomRecord DrawRaw(RunState s, GameRng rng, string stream, string kind, string sourceId, int count)
        {
            uint before = rng.State; int ticket = rng.NextIndex(count);
            var record = new RandomRecord { stream = stream, kind = kind, sourceId = sourceId, beforeState = before, afterState = rng.State,
                range = count, rawTicket = ticket, rawValue = ticket.ToString(CultureInfo.InvariantCulture), appliedValue = ticket.ToString(CultureInfo.InvariantCulture) };
            s.lastRandomResults.Add(record); return record;
        }

        private string ApplyOverride(RunState s, RandomRecord record, string rawValue)
        {
            record.rawValue = rawValue; record.appliedValue = rawValue;
            if (s.isDebug && s.debugWorkspace)
            {
                var branch = s.randomOverrides.FirstOrDefault(x => x.kind == record.kind && x.sourceId == record.sourceId);
                if (branch != null) { record.overridden = true; record.appliedValue = branch.value; s.randomOverrides.Remove(branch); }
            }
            return record.appliedValue;
        }

        private bool DrawRisk(RunState s, GameRng rng, string kind, string id, int percent)
        {
            var record = DrawRaw(s, rng, "effect", kind, id, 100);
            return ApplyOverride(s, record, record.rawTicket < percent ? "break" : "keep") == "break";
        }

        private void ApplyPreviewOverrides(SubmissionSnapshot snapshot, RunState s)
        {
            if (!s.isDebug || !s.debugWorkspace) return;
            // v1.1.6 (RULES_DELTA 2.5-e): an override names a one-star value; its position is the first one of that value.
            snapshot.resolvedRandomChoices = s.randomOverrides.Where(x => x.kind == "C53")
                .Select(x => { int units = int.Parse(x.value, CultureInfo.InvariantCulture); return new RandomMultiplierChoice { ownerInstanceId = x.sourceId, units2 = units, position = Array.IndexOf(cfg.Controller("C53").parameters.factorUnits2, units) }; }).ToArray();
        }

        // Hash the complete committed rules state, excluding the receipt chain itself to avoid a self-reference.
        public static string StateHash(RunState snapshot)
        {
            var text = new StringBuilder(); AppendCanonical(text, snapshot);
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", "").ToLowerInvariant();
        }

        // Only the complete identity-free JsonUtility placeholder is semantically absent.
        // Do not discard a real or malformed payload merely because its offer category differs.
        private static bool EmptyOfferController(ControllerInstance c)
        {
            return c != null && string.IsNullOrEmpty(c.instanceId) && string.IsNullOrEmpty(c.definitionId)
                && c.enchantmentId == "none" && c.star == 1 && (c.extraEnchantmentIds == null || c.extraEnchantmentIds.Length == 0) && c.acquiredSerial == 0 && c.alive && c.state != null
                && string.IsNullOrEmpty(c.state.activeColor) && c.state.turnoverUnits2 == 3 && c.state.fundAccrual == 0 && c.state.growth == 0 && c.state.saleBonus == 0
                && c.state.growthCatchup == 0 && c.state.starPip == 0 && c.state.cultivationFacesChanged == 0 && c.state.scapegoatUses == 0;
        }
        private static bool EmptyOfferDie(DieInstance d)
        {
            return d != null && string.IsNullOrEmpty(d.dieId) && d.createdSerial == 0
                && string.IsNullOrEmpty(d.lifetime) && string.IsNullOrEmpty(d.createdStageId)
                && d.faces != null && d.faces.Length == 0 && !d.isGlass && d.dataRevision == 0;
        }

        private static readonly ConcurrentDictionary<Type, FieldInfo[]> canonicalFields = new ConcurrentDictionary<Type, FieldInfo[]>();
        private static FieldInfo[] CanonicalFields(Type type) => canonicalFields.GetOrAdd(type, t => t.GetFields(BindingFlags.Instance | BindingFlags.Public).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray());
        /// <summary>The canonical text of a value (internal: the tests compare it with the recordings of an older version).</summary>
        internal static void AppendCanonical(StringBuilder output, object value)
        {
            if (value == null) { output.Append("null;"); return; }
            if (value is string) { string s = (string)value; output.Append(s.Length).Append(':').Append(s).Append(';'); return; }
            var type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is decimal) { output.Append(Convert.ToString(value, CultureInfo.InvariantCulture)).Append(';'); return; }
            if (value is IEnumerable) { output.Append('['); foreach (var item in (IEnumerable)value) AppendCanonical(output, item); output.Append(']'); return; }
            output.Append('{');
            foreach (var field in CanonicalFields(type))
            {
                if (type == typeof(RunState) && field.Name == "processedReceipts") continue;
                // JsonUtility restores optional null strings as empty strings. Their rule meaning is
                // identical; numeric decimal fields are validated separately and cannot be empty.
                object fieldValue = field.GetValue(value);
                if (field.FieldType == typeof(string) && fieldValue == null) fieldValue = "";
                if (type == typeof(RunState))
                {
                    // JsonUtility also materializes null nested DTOs as default objects. An
                    // absent shop/hand/settlement has no identity; hash that semantic absence
                    // exactly as the original null. Active DTO identities are validated first.
                    if (field.Name == "shop" && fieldValue is ShopState shop && string.IsNullOrEmpty(shop.shopId) && !shop.generated) fieldValue = null;
                    if (field.Name == "hand" && fieldValue is HandState hand && string.IsNullOrEmpty(hand.handId)) fieldValue = null;
                    if (field.Name == "lastStageSettlement" && fieldValue is StageSettlement settlement && string.IsNullOrEmpty(settlement.settlementId)) fieldValue = null;
                }
                // v1.1.7 (RULES_DELTA 7-a): the same for a trait, in the run and in a frozen submission.
                if (fieldValue is TraitState trait && string.IsNullOrEmpty(trait.definitionId)) fieldValue = null;
                if (value is ShopOffer offer)
                {
                    if (field.Name == "controller" && offer.category != "controller" && EmptyOfferController(fieldValue as ControllerInstance)) fieldValue = null;
                    if (field.Name == "die" && offer.category != "new_die" && EmptyOfferDie(fieldValue as DieInstance)) fieldValue = null;
                }
                output.Append(field.Name).Append('='); AppendCanonical(output, fieldValue);
            }
            output.Append('}');
        }
    }
}
