using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCraft.Core
{
    public enum CommandKind { NewRun, ChooseChallenge, StartStage, Roll, ConfirmLocks, Reorder, UseItem, Submit, Continue, Buy, Sell, Study, LeaveShop, EndStage, ReorderControllers, RefreshControllers, ApplyDebugScene,
        // v1.1.1 (appended, so the stored numbers of the older kinds do not move): the shared unlock entry of C154 and
        // I13, and the self-selected die upgrade of a shop.
        UnlockDie, CustomDieUpgrade,
        // v1.1.6 (RULES_DELTA 10.1-b; appended): enter endless mode from the won state; and, in a debug workspace only, go to
        // the stage preview of endless stage `endlessStage` (docs/specs/v116/briefs/M3_ENDLESS.md, the debug interface).
        EnterEndless, DebugEndlessStage }

    [Serializable]
    public sealed class SessionCommand
    {
        public string commandId;
        public long expectedActionSequence;
        public CommandKind kind;
        public uint seed;
        public bool risk;
        // v1.1.5 (docs/specs/v115/RULES_DELTA.md 8.3): NewRun's difficulty, D1-D5; empty means D1.
        public string difficultyId;
        // v1.1.6 (docs/specs/v116/RULES_DELTA.md 9.1-a): NewRun's starting set (GameConfig.StartingSetIds); empty means "std".
        public string startingSetId;
        public string offerId, itemInstanceId, targetDieId, targetFaceId, handId;
        // v1.1.1 sections 7.1 and 12.1: the faces a die upgrade is applied to (one or two faces of targetDieId, none
        // for U05) and, for CustomDieUpgrade, which upgrade is bought. The old single targetFaceId still works and
        // means a one-element array; giving both with different content is rejected.
        public string upgradeId;
        public string[] targetFaceIds = Array.Empty<string>();
        public string[] dieIds = Array.Empty<string>();
        public string[] controllerIds = Array.Empty<string>();
        public DebugScene debugScene;
        public int[] targetPips = Array.Empty<int>();
        // v1.1.6 (M3): DebugEndlessStage's endless stage number (1-based); 0 for every other command.
        public int endlessStage;
        public SessionCommand Clone() { var c = (SessionCommand)MemberwiseClone(); c.dieIds = dieIds == null ? null : (string[])dieIds.Clone(); c.controllerIds = controllerIds == null ? null : (string[])controllerIds.Clone(); c.targetPips = targetPips == null ? null : (int[])targetPips.Clone(); c.targetFaceIds = targetFaceIds == null ? null : (string[])targetFaceIds.Clone(); c.debugScene = debugScene == null ? null : debugScene.Clone(); return c; }
    }

    [Serializable]
    public sealed class OwnedItem
    {
        public string instanceId, contentId;
        // v1.1.1 sections 8 and 12.1: uses left. A key ring (I13) is created with 3 and lives at 1-3; every other
        // item is created with 1 and lives at 1. An item that reaches 0 leaves the inventory for consumedItemIds.
        public int usesRemaining = 1;
        public OwnedItem Clone() { return (OwnedItem)MemberwiseClone(); }
    }

    [Serializable]
    public sealed class DieHandState
    {
        public string dieId, currentFaceId, currentColor;
        public int currentPip;
        public bool hasRolled, isLocked, remoteOverride;
        public DieHandState Clone() { return (DieHandState)MemberwiseClone(); }
    }

    [Serializable]
    public sealed class HandState
    {
        public string handId;
        public int rollsUsed, rollsRemaining;
        public bool hasRolled, redWave, largeBuff, smallBuff;
        // v1.0 items: I10 blue wave and I09 double score for the next valid submission of this hand.
        public bool blueWave, doubleScore;
        // v1.1.1 section 8: the one free unlock of this hand (C154, shared by every copy and mimic) has been used.
        public bool unlockCardUsed;
        // v1.1.6 (RULES_DELTA 7-d, DIAMOND_PARAMS C154): the free unlocks of a hand are the largest allowance among the C154
        // sources (one star 1, diamond 2). unlockCardUsed says that the first one is used; this counts the ones after it.
        public int unlockCardExtraUses;
        public bool c05Used { get { return c05UsedEmitterIds.Count > 0; } }
        public List<string> c05UsedEmitterIds = new List<string>();
        public string[] rollBonusSourceIds = Array.Empty<string>();
        // v1.1.2 (RULES_DELTA 4.4, 7.1): the cards DisableRandomPerHand drew for this hand only.
        public string[] disabledControllerIds = Array.Empty<string>();
        public List<string> orderedLockedIds = new List<string>();
        public List<DieHandState> currentResults = new List<DieHandState>();
        public HandState Clone()
        {
            var c = (HandState)MemberwiseClone();
            c.orderedLockedIds = new List<string>(orderedLockedIds);
            c.currentResults = currentResults.Select(x => x.Clone()).ToList();
            c.c05UsedEmitterIds = new List<string>(c05UsedEmitterIds);
            c.rollBonusSourceIds = (string[])rollBonusSourceIds.Clone();
            c.disabledControllerIds = (string[])(disabledControllerIds ?? Array.Empty<string>()).Clone();
            return c;
        }
    }

    [Serializable]
    public sealed class StageState
    {
        public string stageId;
        public int stageIndex, capacity, remainingSubmissions, submissionOrdinal, stageRollBonus, reward, warIncomeCount;
        public string target = "0", score = "0";
        public string[] controllerOrderSnapshot = Array.Empty<string>();
        public string[] submissionBonusSourceIds = Array.Empty<string>();
        public MimicBinding[] mimicBindings = Array.Empty<MimicBinding>();
        public List<string> destroyedControllerIds = new List<string>();
        public bool risk, started, qualified, settled;
        public string settlementContinuation, settlementId;
        // v1.0: stage kind, the boss modifier assigned to this stage (empty unless a boss stage), whether it was
        // nullified, the controllers it disables, primary hands already scored here, capacity added by items.
        public string stageKind, modifierId;
        public bool modifierNullified;
        public string[] disabledControllerIds = Array.Empty<string>();
        public List<string> primaryHandsUsed = new List<string>();
        public int itemCapacityBonus; // capacity added by I12 this stage; rules read stage.capacity, this is kept for the debug scene round trip
        // v1.1.1 section 5.2: a submission of this stage beat the run's highest single hand. Cleared when a stage is
        // prepared, kept until the next one; a real C125 grows once at a successful settlement while it is set.
        public bool handRecordBroken;
        // v1.2 (RULES_DELTA 3.5, 8-a): the items used up (gone from the inventory by use, not by sale) in this stage. C135 counts
        // them as held until the next stage is prepared.
        public int itemsUsedUp;
        public StageState Clone() { var c = (StageState)MemberwiseClone(); c.controllerOrderSnapshot = (string[])controllerOrderSnapshot.Clone(); c.disabledControllerIds = (string[])disabledControllerIds.Clone(); c.primaryHandsUsed = new List<string>(primaryHandsUsed); c.submissionBonusSourceIds = (string[])submissionBonusSourceIds.Clone(); c.mimicBindings = mimicBindings.Select(x => new MimicBinding { sourceInstanceId = x.sourceInstanceId, targetInstanceId = x.targetInstanceId }).ToArray(); c.destroyedControllerIds = new List<string>(destroyedControllerIds); return c; }
    }

    [Serializable]
    public sealed class ShopOffer
    {
        public string offerId, batchId, category, contentId;
        public int basePrice;
        public bool sold;
        public DieInstance die;
        public ControllerInstance controller;
        public string[] priceReasons = Array.Empty<string>();
        // v1.0: a free offer belongs to a gift group (boss loot or a controller gift); levels is the number of hand
        // levels a free hand upgrade grants (0 means 1).
        public string groupId;
        public int levels;
        // v1.1.5 (independent review round 3, F08): what was paid when the offer was bought (0 while unsold and for a free
        // claim). A bought offer stays on the shelf; its price is no longer quoted from the state, which its own purchase
        // may have changed (a hand's level, a service's count, a discount).
        public int paidPrice;
        // v1.1.6 (RULES_DELTA 4-d): for a diamond-upgrade offer (category "diamond_upgrade", contentId = the card's
        // definition), the owned one-star card it would turn into a diamond. Empty for every other offer.
        public string targetInstanceId;
        public ShopOffer Clone()
        {
            var c = (ShopOffer)MemberwiseClone();
            c.die = die == null ? null : die.Clone();
            c.controller = controller == null ? null : controller.Clone();
            c.priceReasons = (string[])priceReasons.Clone();
            return c;
        }
    }

    [Serializable]
    public sealed class ShopState
    {
        public string shopId, generationId;
        public bool generated;
        public int selfStudyUsed, controllerRefreshCount, controllerGeneration, turnoverGrowthCount;
        // v1.1.1 section 9.2: successful self-selected die upgrades in this shop (0..selfDieUpgradeLimit). A refresh,
        // a reload and shelf upgrades neither use nor reset it.
        public int selfDieUpgradeUsed;
        // v1.1.3 (RULES_DELTA 6.2): 1 once a card sale of this shop has grown the altars (C100); at most one per shop.
        public int altarGrowthCount;
        public List<ShopOffer> offers = new List<ShopOffer>();
        public List<ShopGroup> groups = new List<ShopGroup>();
        // v1.0: controllers acquired in this shop (bought, or claimed as loot or a gift). C140 pays the full list price
        // only for controllers that are not in this list, so C140 adds no buy-and-resell profit within one shop.
        public List<string> acquiredControllerIds = new List<string>();
        // v1.1 (user decision D on stacked C98 discounts): the price actually paid for each controller bought from the
        // shelf of this shop. Until the player leaves the shop, such a card resells for at most this price, so no number
        // of C98 copies makes a buy-then-sell profit. Free loot is not listed. A subset of acquiredControllerIds.
        public List<ShopPaidPrice> paidControllerPrices = new List<ShopPaidPrice>();
        // v1.1.6 (RULES_DELTA 2.6-d, 3-k): for each diamond card merged in this shop and still held, the sum of what its
        // three parts resold for just before the merge (`paid` holds that sum). Until the player leaves the shop the diamond
        // resells for at most this, so a discounted third copy plus the merge is never a profitable trade. The diamond
        // keeps the kept card's entries in the two lists above; those of the two removed cards are dropped.
        public List<ShopPaidPrice> mergedSaleCaps = new List<ShopPaidPrice>();
        public ShopState Clone() { var c = (ShopState)MemberwiseClone(); c.offers = offers.Select(x => x.Clone()).ToList(); c.groups = groups.Select(x => x.Clone()).ToList(); c.acquiredControllerIds = new List<string>(acquiredControllerIds); c.paidControllerPrices = paidControllerPrices?.Select(x => x?.Clone()).ToList(); c.mergedSaleCaps = mergedSaleCaps?.Select(x => x?.Clone()).ToList(); return c; }
    }

    /// <summary>v1.1: what the player paid for one controller instance bought in the shop that is open.</summary>
    [Serializable]
    public sealed class ShopPaidPrice
    {
        public string instanceId;
        public long paid;
        public ShopPaidPrice Clone() { return (ShopPaidPrice)MemberwiseClone(); }
    }

    /// <summary>v1.0: a group of free offers. kind is a loot kind id (L1..L7) or the granting controller definition (C111, C113).</summary>
    [Serializable]
    public sealed class ShopGroup
    {
        public string groupId, kind;
        public int picks, picked;
        public bool closed;
        public ShopGroup Clone() { return (ShopGroup)MemberwiseClone(); }
    }

    /// <summary>v1.0: the boss modifier and loot kind of one three-stage cycle, drawn when the run is created.</summary>
    [Serializable]
    public sealed class CyclePlan
    {
        public string modifierId, lootKind;
        public CyclePlan Clone() { return (CyclePlan)MemberwiseClone(); }
    }

    [Serializable]
    public sealed class EffectRecord
    {
        public string kind, sourceId, dieId, faceId, otherDieId, detail;
        public long oldValue, newValue;
        public EffectRecord Clone() { return (EffectRecord)MemberwiseClone(); }
    }

    [Serializable]
    public sealed class StageSettlement
    {
        public string settlementId, stageId;
        public long goldBefore, unusedSubmissionReward, interest, interestPrincipal, goldAfter, controllerIncome, interestPrincipalCap;
        public int baseReward, remainingSubmissions, pigSourceCount;
        public string score = "0", target = "0";
        public bool risk, pig;
        // v1.0: rewards voided by the boss modifier, the bounty part of controllerIncome (C133), loot waiting in the shop.
        public bool rewardVoided;
        public long bountyIncome;
        public string stageKind, lootKind;
        public StageSettlement Clone() { return (StageSettlement)MemberwiseClone(); }
    }

    [Serializable]
    public sealed class SubmissionRecord
    {
        public SubmissionSnapshot snapshot;
        public ScoreBreakdown breakdown;
        public SubmissionRecord Clone() { return new SubmissionRecord { snapshot = SessionCopies.Snapshot(snapshot), breakdown = SessionCopies.Breakdown(breakdown) }; }
    }

    [Serializable]
    public sealed class CommandReceipt
    {
        public string commandId, phase, message, stateHash, score = "0";
        public long actionSequence, beforeSequence, goldBefore, goldAfter;
        public List<RandomRecord> randomResults = new List<RandomRecord>();
        public SubmissionRecord submission;
        public StageSettlement settlement;
        public SessionCommand command;
        public List<EffectRecord> effects = new List<EffectRecord>();
        /// <summary>V1.1.9: the run this receipt was checked in, once a session has committed it. From then on nobody changes
        /// it, so it is not checked, copied or written out again with every command. It is no data: it is never saved, and a
        /// copy, which its owner may change, does not have it.</summary>
        [NonSerialized] internal CheckedHistory checkedIn;
        /// <summary>V1.1.9: a session's own committed receipt (see <see cref="IHistorySaveStore"/>), not a copy of one.</summary>
        public bool IsCommitted => checkedIn != null;
        public CommandReceipt Clone() { var c = (CommandReceipt)MemberwiseClone(); c.checkedIn = null; c.command = command == null ? null : command.Clone(); c.effects = effects.Select(x => x.Clone()).ToList(); c.randomResults = randomResults.Select(x => x.Clone()).ToList(); c.submission = submission?.Clone(); c.settlement = settlement?.Clone(); return c; }
    }

    /// <summary>V1.1.9: what the check of a receipt depended on besides the receipt itself.</summary>
    internal sealed class CheckedHistory
    {
        private readonly GameConfig config; private readonly string runId, traitId;
        public CheckedHistory(GameConfig cfg, RunState s) { config = cfg; runId = s.runId; traitId = TraitOf(s); }
        private static string TraitOf(RunState s) => s.trait?.definitionId ?? "";
        public bool Covers(GameConfig cfg, RunState s) => ReferenceEquals(config, cfg) && runId == s.runId && traitId == TraitOf(s);
    }

    [Serializable]
    public sealed class RunState
    {
        public string runId, configVersion, phase, failureReason, sourceRunId, previousPrimaryHandId;
        public int saveSchemaVersion, baseSubmitCapacity, controllerSlots, consumableSlots, itemDiscount;
        public int controllerOfferPurchases, consumableOfferPurchases, debugCapacityOverride, controllerSlotPurchases;
        // v1.0: cycle plan stream and purchase counters of the services O09, O10, O11.
        public int bossRerolls, interestCapPurchases, enchantTablePurchases;
        public uint stageRngState;
        public List<CyclePlan> cycles = new List<CyclePlan>();
        public bool freeFirstRefreshOwned, debugWorkspace;
        public int nextDieSerial, nextItemSerial, nextOfferSerial, nextHandSerial;
        public long actionSequence, gold, submissionOrdinalGlobal;
        public uint seed, diceRngState, shopRngState, effectRngState;
        public bool isDebug;
        // v1.1.5 (RULES_DELTA 8): the difficulty of the run, fixed at NewRun; every stage target is read through it.
        public string difficultyId;
        // v1.1.6 (RULES_DELTA 9.1-a, 12-c): the starting set of the run, fixed at NewRun. Its dice, cards and colour levels
        // are given at the start; its rolls per hand and card slots are read through it for the whole run.
        public string startingSetId;
        // v1.1.7 (docs/specs/v117/RULES_DELTA.md 3, 7-a): the trait the starting set brings, fixed at NewRun (its growth is the
        // only thing that changes). Null when the set has none, and always in a practice run or a debug workspace. It is not a
        // card: no rule that counts, picks or limits cards sees it. JsonUtility gives a missing one back as an object without a
        // definition; ControllerRules.HasTrait reads both the same way.
        public TraitState trait;
        // v1.1.1 sections 5.2 and 13: the highest score of a single submission of this run, and the highest
        // "final stage score / effective target" of a cleared stage as a reduced fraction. Canonical decimal strings;
        // a new run starts at 0 and 0/1. A debug workspace keeps its own values; the formal all-time record is not here.
        public string highestHandScore = "0", highestClearRatioNumerator = "0", highestClearRatioDenominator = "1";
        // v1.1.6 (RULES_DELTA 10, 12-c): endless mode. `endless`: EnterEndless was accepted (it stays set to the end of the
        // run). `endlessStage`: the endless number of the current stage (1 = the first stage after stage 24; 0 while the
        // current stage is on the main line). `endlessGroups`: the plan of every endless group drawn so far, group c at
        // c - 1 (its boss modifier and the loot kind after its boss). `endlessEntryLoot`: the kind of the loot that comes
        // with entering (stage 24's, 10.1-b). `endlessStoppedAt`: N of "cleared - endless stopped at stage N" once the run
        // has ended in endless mode, 0 before.
        public bool endless;
        public int endlessStage;
        public List<CyclePlan> endlessGroups = new List<CyclePlan>();
        public string endlessEntryLoot = "";
        public int endlessStoppedAt;
        public List<DieInstance> dice = new List<DieInstance>();
        public List<ControllerInstance> controllers = new List<ControllerInstance>();
        public List<OwnedItem> inventory = new List<OwnedItem>();
        public List<HandLevel> handLevels = new List<HandLevel>();
        public List<HandLevel> colorLevels = new List<HandLevel>();
        public List<DebugRandomOverride> randomOverrides = new List<DebugRandomOverride>();
        public List<RandomRecord> lastRandomResults = new List<RandomRecord>();
        public List<string> consumedItemIds = new List<string>();
        public List<CommandReceipt> processedReceipts = new List<CommandReceipt>();
        public List<EffectRecord> lastEffects = new List<EffectRecord>();
        public StageState stage;
        public HandState hand;
        public ShopState shop;
        public SubmissionRecord lastSubmission;
        public StageSettlement lastStageSettlement;

        public RunState Clone() => Clone(false);
        /// <summary>V1.1.9: a detached copy that shares the committed receipts themselves (the list is its own). For the
        /// session and for readers that change nothing in the history.</summary>
        public RunState CloneSharingHistory() => Clone(true);
        /// <summary>V1.1.9: this state without its receipts, sharing everything else; only to be read.</summary>
        public RunState WithoutHistory() { var c = (RunState)MemberwiseClone(); c.processedReceipts = new List<CommandReceipt>(); return c; }
        private RunState Clone(bool shareHistory)
        {
            var c = (RunState)MemberwiseClone();
            c.dice = dice.Select(x => x.Clone()).ToList();
            c.cycles = cycles.Select(x => x.Clone()).ToList();
            c.endlessGroups = endlessGroups?.Select(x => x?.Clone()).ToList();
            c.controllers = controllers.Select(x => x.Clone()).ToList(); c.trait = trait?.Clone();
            c.inventory = inventory.Select(x => x.Clone()).ToList();
            c.handLevels = handLevels.Select(x => new HandLevel { handId = x.handId, level = x.level }).ToList();
            c.colorLevels = colorLevels.Select(x => x.Clone()).ToList();
            c.randomOverrides = randomOverrides.Select(x => x.Clone()).ToList();
            c.lastRandomResults = lastRandomResults.Select(x => x.Clone()).ToList();
            c.consumedItemIds = new List<string>(consumedItemIds);
            c.processedReceipts = processedReceipts.Select(x => shareHistory && x.IsCommitted ? x : x.Clone()).ToList();
            c.lastEffects = lastEffects.Select(x => x.Clone()).ToList();
            c.stage = stage == null ? null : stage.Clone(); c.hand = hand == null ? null : hand.Clone(); c.shop = shop == null ? null : shop.Clone();
            c.lastSubmission = lastSubmission == null ? null : lastSubmission.Clone();
            c.lastStageSettlement = lastStageSettlement == null ? null : lastStageSettlement.Clone();
            return c;
        }

        /// <summary>
        /// v1.1.6 (RULES_DELTA 10.4-b, A25): the endless stages this run has cleared: 0 before it entered endless mode; once
        /// it has ended there, N - 1 for "stopped at stage N"; in between, the current endless stage when it is settled and
        /// the one before it otherwise. The formal record keeps the largest such number per starting set and difficulty.
        /// </summary>
        public int EndlessStagesCleared()
        {
            if (!endless) return 0;
            if (endlessStoppedAt > 0) return endlessStoppedAt - 1;
            if (endlessStage <= 0 || stage == null) return 0;
            return stage.settled ? endlessStage : endlessStage - 1;
        }
    }

    /// <summary>v1.0 read-only row of the cycle panel (stage select screen and the shop's stage button).</summary>
    public sealed class CycleStageView
    {
        public int stageIndex, normalReward, riskReward;
        public string stageKind, normalTarget, riskTarget, bossTarget, modifierId, lootKind;
        public bool cleared, current, risk, modifierNullified;
    }

    /// <summary>v1.0: what entering the previewed stage will do (scapegoat, disabled controllers, actual target).</summary>
    public sealed class StageEntryView
    {
        public bool scapegoat;
        /// <summary>v1.1.6 (DIAMOND_PARAMS C131): the uses the scapegoat keeps after this stage; 0 = it destroys itself here.</summary>
        public int scapegoatUsesLeft;
        public string modifierId, target;
        public string[] disabledControllerIds = Array.Empty<string>();
    }

    /// <summary>v1.1.7 (RULES_DELTA 3, 3-h): the trait of a run for the interface. It has no price, no place and no enchantment.</summary>
    public sealed class TraitView
    {
        /// <summary>The card whose one-star ability it is, and the id its entries carry in a score breakdown and in the
        /// "ControllerGrown" effects (<see cref="ControllerRules.TraitSourceId"/>).</summary>
        public string definitionId, sourceId;
        /// <summary>What it has grown so far, in the unit of the card.</summary>
        public long growth;
        /// <summary>The trait of a growth card reads this now (start value + growth), by the function that reads a held card;
        /// `reading` is what the next submission uses (halved while GrowthHalf is in force), `fullReading` without that modifier.</summary>
        public bool hasReading;
        public long reading, fullReading;
    }

    /// <summary>v1.1.1 section 8: what UnlockDie would do right now, for the interface. Nothing is changed or drawn.</summary>
    public sealed class UnlockView
    {
        /// <summary>True when the command would be accepted for the asked die (or, without a die, for some locked die).</summary>
        public bool available;
        /// <summary>"C154" (the free unlock of the hand), "I13" (a key ring) or "" when there is no usable source.</summary>
        public string sourceId = "";
        /// <summary>The leftmost C154 source or the key ring that would pay.</summary>
        public string sourceInstanceId = "";
        /// <summary>The free unlock of this hand is still there (an effective C154 source and not used yet).</summary>
        public bool freeAvailable;
        /// <summary>v1.1.6 (RULES_DELTA 7-d): the free unlocks a hand has now (the largest allowance among the effective C154
        /// sources: 0, 1 or 2) and how many of them are left.</summary>
        public int freeUnlocksPerHand, freeUnlocksLeft;
        /// <summary>Key rings are held but the boss modifier forbids items.</summary>
        public bool keyRingBlocked;
        /// <summary>Uses left on the key ring that would be used next (the earliest one in the inventory), 0 without one; and on all key rings together.</summary>
        public int keyRingUses, keyRingUsesTotal;
        /// <summary>Why it is not available; null when it is.</summary>
        public string error;
    }

    /// <summary>v1.1.1 section 9.2: one row of the self-selected die upgrade list of the open shop.</summary>
    public sealed class DieUpgradeOption
    {
        public string upgradeId;
        /// <summary>What it costs right now: max(1, base + premium + C98 sources).</summary>
        public int price;
        /// <summary>How many faces of one die it takes: 0 = a whole die (U05), 1 or 2.</summary>
        public int maxSelectableFaces;
        /// <summary>Some permanent die has a legal target.</summary>
        public bool hasTarget;
        /// <summary>Why it cannot be bought right now whatever the target (loot pending, no allowance left, no gold, no target); null when it can.</summary>
        public string error;
    }

    /// <summary>
    /// v1.1.6 (RULES_DELTA 8): what the interface needs to mark a card on offer (a shelf card or a card of the boss loot)
    /// that the player already holds. The session counts; the interface only shows. Nothing here changes a price or a rule.
    /// </summary>
    public sealed class DuplicateCardView
    {
        public string offerId, definitionId;
        /// <summary>8-a: live one-star copies of this card held now (0, 1 or 2 in a normal run).</summary>
        public int ownedOneStar;
        /// <summary>8-b: a live diamond of this card is held.</summary>
        public bool ownsDiamond;
        /// <summary>8-c: buying or claiming it now merges at once (a normal run, not a unique card, two one-star copies held).</summary>
        public bool wouldMerge;
        /// <summary>8-d: the merge that would happen; null unless <see cref="wouldMerge"/>.</summary>
        public MergePreview mergePreview;
    }

    /// <summary>v1.1.6 (RULES_DELTA 8-d): the merge an offer would trigger, worked out without changing or drawing anything.</summary>
    public sealed class MergePreview
    {
        /// <summary>The card that stays (the leftmost copy) and its 0-based place in the card row, before and after the merge.</summary>
        public string keptInstanceId;
        public int keptIndex;
        /// <summary>The two copies that leave: the other held copy, then the card on offer (by the instance id of its offer).</summary>
        public string[] removedInstanceIds = Array.Empty<string>();
        /// <summary>The enchantments left on the diamond, in order, and the gold the repeated ones turn into (3-e).</summary>
        public string[] enchantmentIds = Array.Empty<string>();
        public MergeCashOut[] cashOut = Array.Empty<MergeCashOut>();
        public long cashOutGold;
        /// <summary>The growth state the diamond takes (3-d) and the copy each part comes from; the card on offer is named by its offer instance id.</summary>
        public long growth, growthCatchup;
        public string growthFrom, growthCatchupFrom;
        /// <summary>The diamond's reading from that state (2.3-b, 2.3-c), in the unit of the card; only when <see cref="hasReading"/> (a growth card or C141).</summary>
        public bool hasReading;
        public long diamondReading;
        /// <summary>Cards held after the merge: one fewer than before the offer is taken (3-c).</summary>
        public int controllerCountAfter;
    }

    public sealed class CommandResult
    {
        public bool accepted, duplicate, pendingSave, noChange;
        public string error;
        public CommandReceipt receipt;
    }

    /// <summary>The adapter must atomically persist the full snapshot or throw. It must not mutate it.</summary>
    public interface ISaveStore { void Save(RunState snapshot); }

    /// <summary>V1.1.9: a store that is given the session's own committed receipts instead of copies, so that it can tell what
    /// it has written before. It must not change them. Every other store still gets a complete copy.</summary>
    public interface IHistorySaveStore : ISaveStore { }

    public sealed class MemorySaveStore : ISaveStore
    {
        public RunState Saved { get; private set; }
        public void Save(RunState snapshot) { Saved = snapshot.Clone(); }
    }

    internal static class SessionCopies
    {
        public static SubmissionSnapshot Snapshot(SubmissionSnapshot s)
        {
            return s == null ? null : s.Clone();
        }

        public static ScoreBreakdown Breakdown(ScoreBreakdown b)
        {
            return b == null ? null : b.Clone();
        }
    }
}
