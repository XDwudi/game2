using System;
using System.Linq;

namespace DiceCraft.Core
{
    [Serializable]
    public sealed class ControllerInstance
    {
        public string instanceId, definitionId;
        public string enchantmentId = "none";
        // v1.1.6 (docs/specs/v116/RULES_DELTA.md 2.1, 11-a): the star level, 1 or 2 (2 = a diamond card), and the card's
        // enchantments as an ordered list without "none" and without repeats: `enchantmentId` is the first one ("none"
        // for a card without any) and `extraEnchantmentIds` the ones after it, in the order they were gained. A card with
        // one enchantment reads and saves exactly as before.
        public int star = 1;
        public string[] extraEnchantmentIds = Array.Empty<string>();
        public int acquiredSerial;
        // acquiredSerial is the schema's creation serial; keep the established persistent key.
        public int createdSerial { get => acquiredSerial; set => acquiredSerial = value; }
        public bool alive = true;
        public ControllerDynamicState state = new ControllerDynamicState();
        // Nonserialized compatibility alias for generic content presentation.
        public string contentId { get => definitionId; set => definitionId = value; }
        public ControllerInstance Clone() { var copy = (ControllerInstance)MemberwiseClone(); copy.state = state?.Clone(); copy.extraEnchantmentIds = (string[])(extraEnchantmentIds ?? Array.Empty<string>()).Clone(); return copy; }
        /// <summary>v1.1.6 (RULES_DELTA 11-a): every enchantment of the card in order; empty for a card without any.</summary>
        public string[] Enchantments()
        {
            if (string.IsNullOrEmpty(enchantmentId) || enchantmentId == "none") return Array.Empty<string>();
            return extraEnchantmentIds == null || extraEnchantmentIds.Length == 0 ? new[] { enchantmentId } : new[] { enchantmentId }.Concat(extraEnchantmentIds).ToArray();
        }
        /// <summary>v1.1.6 (RULES_DELTA 11-b): the card carries this enchantment (each kind counts once per card).</summary>
        public bool HasEnchantment(string id) => id != null && id != "none" && (enchantmentId == id || (extraEnchantmentIds != null && Array.IndexOf(extraEnchantmentIds, id) >= 0));
        /// <summary>v1.1.6: sets the ordered list (first -> enchantmentId, the rest -> extraEnchantmentIds); empty = none.</summary>
        public void SetEnchantments(params string[] ids)
        {
            var list = ids ?? Array.Empty<string>();
            enchantmentId = list.Length == 0 ? "none" : list[0]; extraEnchantmentIds = list.Skip(1).ToArray();
        }
    }

    [Serializable]
    public sealed class ControllerDynamicState
    {
        public string activeColor;
        public int turnoverUnits2 = 3;
        public long fundAccrual;
        // v0.9: permanent growth counter (0.05 steps for multiplier cards, raw points for base-add cards) and the
        // resale bonus granted by C99. Both stay with the real instance and are lost when it is sold or destroyed.
        // v1.1.1: `growth` is what the card has grown through its events, in hundredths for additive and multiplier
        // growth cards and in whole points for base growth cards (C141 counts cleared stages in it, 0-3).
        public long growth;
        public long saleBonus;
        // v1.1.1: head start fixed when the card was offered in a later shop cycle (same unit as growth); the star pip
        // drawn for a real C137 when a stage starts (0 = none yet); permanent faces a cultivation card has rewritten (0-24).
        public long growthCatchup;
        public int starPip;
        public int cultivationFacesChanged;
        // v1.1.6 (RULES_DELTA 12-c, DIAMOND_PARAMS C131): the boss modifiers this scapegoat has lifted. A one-star card
        // destroys itself at its first use, so only a diamond ever holds a value above 0 (1 to uses - 1).
        public int scapegoatUses;
        public ControllerDynamicState Clone() => (ControllerDynamicState)MemberwiseClone();
    }
    /// <summary>
    /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 3, 7-a): the trait a starting set brings: the one-star ability of a card that is
    /// not a card. Of the state only `growth` is used. Null stands for "no trait"; JsonUtility cannot store a null object and
    /// gives back one without a definition, which every reader treats the same (<see cref="ControllerRules.HasTrait"/>).
    /// </summary>
    [Serializable]
    public sealed class TraitState
    {
        public string definitionId;
        public ControllerDynamicState state = new ControllerDynamicState();
        public TraitState Clone() { var copy = (TraitState)MemberwiseClone(); copy.state = state?.Clone(); return copy; }
    }
    /// <summary>v1.1.6 (RULES_DELTA 3-e): a repeated enchantment that a merge turned into gold: which one, on which of
    /// the three cards it stood, and the gold (its premium divided by the resale divisor, rounded down).</summary>
    [Serializable]
    public sealed class MergeCashOut
    {
        public string enchantmentId, fromInstanceId;
        public long gold;
        public MergeCashOut Clone() => (MergeCashOut)MemberwiseClone();
    }
    /// <summary>
    /// v1.1.6 (RULES_DELTA 3-c to 3-e): what merging three same-name one-star cards gives, worked out from the three cards
    /// in card-row order without touching them. The leftmost card is kept (its instance id and place), the other two are
    /// removed. enchantmentIds is the list on the diamond (each kind once, left to right, per card in the order gained) and
    /// enchantmentFrom the card each of them came from; cashOut the repeats turned into gold. growth / growthCatchup are
    /// taken separately from the cards named in growthFrom / growthCatchupFrom (the largest of each; for C141 the fewest
    /// cleared stages; the leftmost on a tie), every other state from otherStateFrom (the kept card), with the sale
    /// bonuses and the funds added up and the largest cultivation count.
    /// </summary>
    [Serializable]
    public sealed class MergeResult
    {
        public string definitionId, keptInstanceId;
        public string[] removedInstanceIds = Array.Empty<string>();
        public string[] enchantmentIds = Array.Empty<string>(), enchantmentFrom = Array.Empty<string>();
        public MergeCashOut[] cashOut = Array.Empty<MergeCashOut>();
        public long cashOutGold;
        public long growth, growthCatchup, saleBonus, fund;
        public int cultivationFacesChanged, starPip;
        public string activeColor;
        public string growthFrom, growthCatchupFrom, otherStateFrom;
        public MergeResult Clone()
        {
            var c = (MergeResult)MemberwiseClone();
            c.removedInstanceIds = (string[])removedInstanceIds.Clone(); c.enchantmentIds = (string[])enchantmentIds.Clone(); c.enchantmentFrom = (string[])enchantmentFrom.Clone();
            c.cashOut = cashOut.Select(x => x.Clone()).ToArray(); return c;
        }
    }
    [Serializable]
    public sealed class MimicBinding
    {
        public string sourceInstanceId, targetInstanceId;
        public MimicBinding Clone() => (MimicBinding)MemberwiseClone();
    }
    [Serializable]
    public sealed class RandomMultiplierChoice
    {
        public string ownerInstanceId;
        public int units2;
        // v1.1.6 (RULES_DELTA 2.5-e): the position drawn in C53's table (0-8). Every source of this owner looks it up in
        // the table of the star it reads; units2 stays the one-star value at that position. -1 = not recorded (a choice
        // written before p1.1.6 or by hand): every source then reads units2 itself.
        public int position = -1;
        public RandomMultiplierChoice Clone() => (RandomMultiplierChoice)MemberwiseClone();
    }
    [Serializable]
    public sealed class AbilitySource
    {
        public string emitterId, emitterDefinitionId, abilityId, stateOwnerId, enchantmentId;
        public ControllerDynamicState state;
        public int orderIndex;
        // v1.1.6 (RULES_DELTA 2.2-a, 2.5): the star this source reads its ability at (0 without an ability): the card's own
        // star, or for a mimic one star unless every mimic of its chain is a diamond and then the star of the card at
        // the end. enchantmentIds are all enchantments of the emitter (a mimic copies none); enchantmentId is the first.
        public int star;
        public string[] enchantmentIds = Array.Empty<string>();
        public bool HasEnchantment(string id) => enchantmentIds != null && Array.IndexOf(enchantmentIds, id) >= 0;
    }

    [Serializable]
    public sealed class FaceState
    {
        public string faceId;
        public int permanentPip;
        public string baseColor;
        public int baseWeight = 1;
        public string texture = "none";
        public bool isGold;
        // v1.1.1: a card has rewritten this permanent face at least once; never cleared afterwards.
        public bool cultivated;
        public FaceState Clone() => (FaceState)MemberwiseClone();
    }

    [Serializable]
    public sealed class DieInstance
    {
        public string dieId;
        public int createdSerial;
        public string lifetime;
        public string createdStageId;
        public FaceState[] faces;
        public bool isGlass;
        public int dataRevision;

        public DieInstance Clone()
        {
            var result = (DieInstance)MemberwiseClone();
            result.faces = faces.Select(f => f.Clone()).ToArray();
            return result;
        }
    }

    [Serializable]
    public sealed class SubmissionDie
    {
        public string dieId, faceId;
        // v1.1.7 (RULES_DELTA 2.1): permanentSixFaceSum keeps its name and means the sum of ALL printed faces of the die.
        public int currentPip, permanentSixFaceSum;
        public string currentColor;
        public bool isGold, isGlass;
        public FaceState[] permanentFacesCopy;
        public string lifetime;
        public SubmissionDie Clone()
        {
            var result = (SubmissionDie)MemberwiseClone();
            result.permanentFacesCopy = permanentFacesCopy?.Select(f => f.Clone()).ToArray();
            return result;
        }
    }

    /// <summary>v0.9: a rolled, surviving die that was left in the pool instead of being submitted.</summary>
    [Serializable]
    public sealed class PoolDie
    {
        public string dieId, faceId, currentColor;
        public int currentPip;
        public PoolDie Clone() => (PoolDie)MemberwiseClone();
    }

    [Serializable]
    public sealed class HandLevel
    {
        public string handId;
        public int level;
        public HandLevel Clone() => (HandLevel)MemberwiseClone();
    }

    [Serializable]
    public sealed class SubmissionSnapshot
    {
        public string runId, stageId, handId, configVersion;
        public SubmissionDie[] dice;
        public int capacity, rollsRemaining, submissionOrdinalBefore;
        public bool redWave, debug;
        public long wallet;
        public string previousPrimaryHandId;
        public string[] equippedControllerIds = Array.Empty<string>();
        public ControllerInstance[] equippedControllers = Array.Empty<ControllerInstance>();
        public HandLevel[] handLevels = Array.Empty<HandLevel>();
        public HandLevel[] colorLevels = Array.Empty<HandLevel>();
        // Null means preview adjacency; empty means a frozen map with no bindings.
        public MimicBinding[] mimicBindings;
        public RandomMultiplierChoice[] resolvedRandomChoices = Array.Empty<RandomMultiplierChoice>();
        // v0.9 frozen context: rolls thrown this hand, submissions left before this one, owned permanent dice, pool dice.
        public int rollsUsed, submissionsRemainingBefore, permanentDiceCount;
        public PoolDie[] poolDice = Array.Empty<PoolDie>();
        // v1.0 frozen context: stage kind, the active boss modifier (empty when none or nullified), controllers disabled
        // for this stage, primary hands already scored this stage, inventory size, ordinary slots, item effects.
        public string stageKind, modifierId;
        public string[] disabledControllerIds = Array.Empty<string>(), stageHandsUsed = Array.Empty<string>();
        public int inventoryCount, ordinaryControllerSlots, scoreItemMultiplier;
        public bool blueWave;
        // v1.1.1 frozen context: the stage score before this submission and the effective stage target, as decimal
        // strings. Null or empty means 0 and 1; a snapshot with an effective C156 source must state both.
        public string stageScoreBefore, stageTarget;
        // v1.1.7 (RULES_DELTA 7-b): the trait of the run as it was when the hand was submitted (null: none). It is a source of
        // its own, before every card; the card list above never holds it.
        public TraitState trait;
        public SubmissionSnapshot Clone()
        {
            var result = (SubmissionSnapshot)MemberwiseClone();
            result.dice = dice?.Select(d => d.Clone()).ToArray();
            result.equippedControllerIds = (string[])(equippedControllerIds ?? Array.Empty<string>()).Clone();
            result.equippedControllers = (equippedControllers ?? Array.Empty<ControllerInstance>()).Select(c => c.Clone()).ToArray();
            result.handLevels = (handLevels ?? Array.Empty<HandLevel>()).Select(h => h.Clone()).ToArray();
            result.colorLevels = (colorLevels ?? Array.Empty<HandLevel>()).Select(h => h.Clone()).ToArray();
            result.mimicBindings = mimicBindings?.Select(b => b.Clone()).ToArray();
            result.resolvedRandomChoices = (resolvedRandomChoices ?? Array.Empty<RandomMultiplierChoice>()).Select(c => c.Clone()).ToArray();
            result.poolDice = (poolDice ?? Array.Empty<PoolDie>()).Select(d => d.Clone()).ToArray();
            result.disabledControllerIds = (string[])(disabledControllerIds ?? Array.Empty<string>()).Clone();
            result.stageHandsUsed = (string[])(stageHandsUsed ?? Array.Empty<string>()).Clone();
            result.trait = trait?.Clone();
            return result;
        }
    }

    [Serializable]
    public sealed class ScoreBreakdown
    {
        public int[] effectivePips;
        public long[] pipContributions;
        public string[] effectiveColors, matchedGroupIds;
        public string chosenGroupId, primaryHandId, colorId;
        public string pipSum;
        public int unusedRollBonus;
        public int groupMult100, straightMult100, totalHandMult100;
        public int redValue, redCount, redMult100;
        public string controllerMultiplierNumerator, controllerMultiplierDenominator;
        public int pairKinds, pairBaseAdd, emptySlotBaseAdd, steadyBaseAdd, enchantBaseAdd, enchantBaseCount;
        public string walletBaseAdd, baseTotal;
        public bool redRewardCapped;
        public string redGroupingMode, scoreNumerator, scoreDenominator;
        public string[] triggeredMultiplierIds, triggeredControllerIds, triggeredSourceIds;
        public MultiplierFactor[] multiplierFactors;
        public AfterScorePlan afterScorePlan;
        public string score;
        // v0.9: per-die retrigger counts (pipSum = sum of contribution x (1 + retriggers)), hand multiplier add,
        // pool dice merged into the red group, and the base adds of the v0.9 controllers in source order.
        public int[] pipRetriggers = Array.Empty<int>();
        public RetriggerEntry[] retriggerEntries = Array.Empty<RetriggerEntry>();
        public int handMultAdd100, redPoolCount;
        public ControllerBaseAdd[] controllerBaseAdds = Array.Empty<ControllerBaseAdd>();
        // v1.0: dice sealed by the boss modifier (contribution 0), factors outside the controller chain (item x2,
        // boss half), the hand multiplier before NoRepeatHand / HandHalf, and the extra red count from C146.
        public bool[] sealedDice = Array.Empty<bool>();
        public MultiplierFactor[] globalFactors = Array.Empty<MultiplierFactor>();
        public int handMultBeforeModifier100, redBonusCount;
        // v1.1.1: the additive zone. colorAdd100 is the colour bonus actually applied; additiveEntries lists every
        // bonus in order (colour, gold faces, card abilities, score enchantments); the score is multiplied by
        // (100 + additiveTotal100) / 100; enchantAdditiveCount is the number of score-enchantment entries.
        public int colorAdd100, enchantAdditiveCount;
        public long additiveTotal100;
        public AdditiveEntry[] additiveEntries = Array.Empty<AdditiveEntry>();
        // v1.1.5 (docs/specs/v115/RULES_DELTA.md 2, 3, 5): the scatter and colour terms of the hand multiplier (both already in
        // totalHandMult100; colorAdd100 is always 0 now), the longest run L and the run a straight needed (Lreq), and the
        // retrigger events of unsealed dice with C160's whole-hand base add (after BaseAddHalf, already in baseTotal).
        public int scatterMult100, colorHandMult100, straightRunLength, straightRequiredLength;
        public long retriggerEvents, retriggerBaseAdd;
        // v1.1.6 (docs/specs/v116/RULES_DELTA.md 6.1-c, 2.5): the repeated scores C158 counts (retriggers of unsealed dice
        // plus C94's count per unsealed die) and how many of them it takes (at most its cap), whether or not a C158 is
        // held; and the star level each source with an ability reads, in card order.
        public int repeatedScores, repeatedScoresCounted;
        public SourceStar[] sourceStars = Array.Empty<SourceStar>();
        public ScoreBreakdown Clone()
        {
            var result = (ScoreBreakdown)MemberwiseClone();
            result.effectivePips = (int[])effectivePips.Clone();
            result.pipContributions = (long[])pipContributions.Clone();
            result.effectiveColors = (string[])effectiveColors.Clone();
            result.matchedGroupIds = (string[])matchedGroupIds.Clone();
            result.triggeredMultiplierIds = (string[])triggeredMultiplierIds.Clone();
            result.triggeredControllerIds = (string[])triggeredControllerIds.Clone();
            result.triggeredSourceIds = (string[])triggeredSourceIds.Clone();
            result.multiplierFactors = multiplierFactors.Select(f => f.Clone()).ToArray();
            result.afterScorePlan = afterScorePlan.Clone();
            result.pipRetriggers = (int[])(pipRetriggers ?? Array.Empty<int>()).Clone();
            result.retriggerEntries = (retriggerEntries ?? Array.Empty<RetriggerEntry>()).Select(a => a.Clone()).ToArray();
            result.controllerBaseAdds = (controllerBaseAdds ?? Array.Empty<ControllerBaseAdd>()).Select(a => a.Clone()).ToArray();
            result.sealedDice = (bool[])(sealedDice ?? Array.Empty<bool>()).Clone();
            result.globalFactors = (globalFactors ?? Array.Empty<MultiplierFactor>()).Select(f => f.Clone()).ToArray();
            result.additiveEntries = (additiveEntries ?? Array.Empty<AdditiveEntry>()).Select(e => e.Clone()).ToArray();
            result.sourceStars = (sourceStars ?? Array.Empty<SourceStar>()).Select(e => e.Clone()).ToArray();
            return result;
        }
    }

    /// <summary>v1.1.6 (RULES_DELTA 2.5): the star level a source reads its ability at: 1 or 2. A mimic reads one star
    /// unless every mimic of its chain is a diamond, and then the star of the card it copies.</summary>
    [Serializable]
    public sealed class SourceStar
    {
        public string emitterId, abilityId;
        public int star;
        public SourceStar Clone() => (SourceStar)MemberwiseClone();
    }
    [Serializable]
    public sealed class MultiplierFactor
    {
        public string emitterId, abilityId, stateOwnerId, numerator, denominator;
        public MultiplierFactor Clone() => (MultiplierFactor)MemberwiseClone();
    }
    /// <summary>v1.1.1: one bonus of the additive zone. kind is color, gold, controller or enchantment; abilityId is the
    /// colour id, U06, the card ability id or mult2. emitterId and stateOwnerId are null without a card source.
    /// dieIndex is the zero-based submitted index of a gold face and -1 otherwise (JsonUtility has no nullable int).
    /// amount100 is the bonus in hundredths and always positive.</summary>
    [Serializable]
    public sealed class AdditiveEntry
    {
        public string kind, abilityId, emitterId, stateOwnerId;
        public int dieIndex = -1;
        public long amount100;
        public AdditiveEntry Clone() => (AdditiveEntry)MemberwiseClone();
    }
    /// <summary>v1.1.1: a triggered source of one of the older face rewrites (C07, C26, C36, C37, C15, C38), so the
    /// session can credit the real owner's cultivation count.</summary>
    [Serializable]
    public sealed class CultivationSourceBinding
    {
        public string abilityId, emitterId, stateOwnerId;
        public CultivationSourceBinding Clone() => (CultivationSourceBinding)MemberwiseClone();
    }
    [Serializable]
    public sealed class AfterScorePlan
    {
        public GrowthChange[] growthChanges = Array.Empty<GrowthChange>();
        public int earnedGold;
        public bool copyFirstToSecond;
        public int[] redSpreadIndices = Array.Empty<int>();
        public bool dyeAllFacesRed;
        public int growthNetDelta;
        public int[] growthIndices = Array.Empty<int>(), blueSpreadIndices = Array.Empty<int>();
        public string upgradeHandId;
        public int upgradeRequested, upgradeApplied;
        public string nextPreviousPrimary;
        public string[] nextColorOwnerIds = Array.Empty<string>(), randomFactorOwnerIds = Array.Empty<string>(), cannonRiskEmitterIds = Array.Empty<string>();
        // v1.0: permanent face changes applied in order after the older effects, and gold spent by C138.
        public FaceChange[] faceChanges = Array.Empty<FaceChange>();
        public int goldSpent;
        // v1.1.1: submitted dice that were glass when frozen, in submission order (the session draws their break
        // tickets), and the sources behind the older face rewrites in the order those rewrites are applied.
        public string[] glassRiskDieIds = Array.Empty<string>();
        public CultivationSourceBinding[] cultivationSourceBindings = Array.Empty<CultivationSourceBinding>();
        // v1.1.6 (RULES_DELTA 7-d; W4 reading G-06): the complete targets of the older rewrites, diamond sources included.
        // copyFirstToIndices: the submitted dice C07 turns into copies of the first one; dyeAllFacesRedIndices: the
        // submitted dice whose six faces C26 dyes red; pipDeltaByDie: the net pip change of C36 / C37 on the face-up side
        // of each submitted die (one entry per die). growthNetDelta and growthIndices keep describing the one-star
        // sources alone; copyFirstToSecond and dyeAllFacesRed say that C07 / C26 act at all.
        public int[] copyFirstToIndices = Array.Empty<int>(), dyeAllFacesRedIndices = Array.Empty<int>(), pipDeltaByDie = Array.Empty<int>();
        public AfterScorePlan Clone()
        {
            var c = (AfterScorePlan)MemberwiseClone();
            c.copyFirstToIndices = (int[])(copyFirstToIndices ?? Array.Empty<int>()).Clone(); c.dyeAllFacesRedIndices = (int[])(dyeAllFacesRedIndices ?? Array.Empty<int>()).Clone(); c.pipDeltaByDie = (int[])(pipDeltaByDie ?? Array.Empty<int>()).Clone();
            c.redSpreadIndices = (int[])redSpreadIndices.Clone(); c.growthIndices = (int[])growthIndices.Clone(); c.blueSpreadIndices = (int[])blueSpreadIndices.Clone();
            c.nextColorOwnerIds = (string[])nextColorOwnerIds.Clone(); c.randomFactorOwnerIds = (string[])randomFactorOwnerIds.Clone(); c.cannonRiskEmitterIds = (string[])cannonRiskEmitterIds.Clone();
            c.growthChanges = (growthChanges ?? Array.Empty<GrowthChange>()).Select(g => g.Clone()).ToArray();
            c.faceChanges = (faceChanges ?? Array.Empty<FaceChange>()).Select(f => f.Clone()).ToArray();
            c.glassRiskDieIds = (string[])(glassRiskDieIds ?? Array.Empty<string>()).Clone();
            c.cultivationSourceBindings = (cultivationSourceBindings ?? Array.Empty<CultivationSourceBinding>()).Select(b => b.Clone()).ToArray(); return c;
        }
    }
    [Serializable]
    public sealed class ControllerBaseAdd
    {
        public string emitterId, abilityId, stateOwnerId, amount;
        public ControllerBaseAdd Clone() => (ControllerBaseAdd)MemberwiseClone();
    }
    [Serializable]
    public sealed class RetriggerEntry
    {
        public string emitterId, abilityId, stateOwnerId;
        public int dieIndex, count;
        public RetriggerEntry Clone() => (RetriggerEntry)MemberwiseClone();
    }
    /// <summary>v0.9: growth applied to a real controller instance after this submission is scored.
    /// v1.1.1: delta is in the unit of the card (hundredths, or whole points for base growth cards).
    /// v1.1.7 (RULES_DELTA 3-e): ownerInstanceId is ControllerRules.TraitSourceId for the trait's own growth.</summary>
    [Serializable]
    public sealed class GrowthChange
    {
        public string ownerInstanceId, abilityId;
        public long delta;
        public bool reset;
        // v1.1.1: halve the grown part (growth = growth / 2, rounded down) instead of adding; `reset` is no longer produced.
        public bool halve;
        public GrowthChange Clone() => (GrowthChange)MemberwiseClone();
    }
    /// <summary>v1.0: one permanent change to a die face, produced from the frozen snapshot and applied by the session.
    /// kind: pipDelta, pipSet, color, gold, texture, weightDelta.</summary>
    [Serializable]
    public sealed class FaceChange
    {
        public string sourceId, emitterId, dieId, faceId, kind, text;
        public int amount;
        // v1.1.1: the real instance whose ability this is (the copied card for a mimic); it earns the cultivation count.
        public string stateOwnerId;
        public FaceChange Clone() => (FaceChange)MemberwiseClone();
    }
    [Serializable]
    public sealed class ScorePreview
    {
        public ScoreBreakdown minimum, maximum;
        public bool isRandom;
        public string[] randomOwnerIds;
    }

    public static class DiceFactory
    {
        public static DieInstance CreateStandard(GameConfig config, int serial,
            string lifetime = "permanent", string stageId = "")
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (serial <= 0) throw new ArgumentOutOfRangeException(nameof(serial));
            if (lifetime != "permanent" && lifetime != "stage_temporary")
                throw new ArgumentException("Unknown die lifetime.", nameof(lifetime));
            return new DieInstance
            {
                dieId = "D" + serial.ToString("D3", System.Globalization.CultureInfo.InvariantCulture),
                createdSerial = serial,
                lifetime = lifetime,
                createdStageId = stageId,
                isGlass = config.diceDefinition.isGlass,
                dataRevision = 0,
                faces = config.diceDefinition.faces.Select(f => new FaceState
                {
                    faceId = f.faceId,
                    permanentPip = f.pipValue,
                    baseColor = f.colorId,
                    baseWeight = f.baseWeight,
                    texture = f.texture,
                    isGold = f.isGold
                }).ToArray()
            };
        }

        /// <summary>
        /// v1.1.6 (RULES_DELTA 9.1-c): a permanent die of a starting set at the start of a run. The set gives the pip and
        /// colour of the faces in id order; every face has weight 1 and no texture, and the die is not glass. The serial
        /// and id are made the way <see cref="CreateStandard"/> makes them, so the standard set gives the same dice.
        /// v1.1.7 (RULES_DELTA 2.1, 4-c): the number of faces decides the kind (F01..F06 or E01..E08), and a face may start
        /// gold; such a face keeps weight 1 (gilding adds its weight only when a run gilds a face).
        /// </summary>
        public static DieInstance CreateFromSet(GameConfig config, int serial, StartingSetDie die)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var kind = die == null || die.faces == null ? null : config.dieKinds.FirstOrDefault(k => k.faceCount == die.faces.Length);
            if (kind == null) throw new ArgumentException("A starting-set die has the faces of one kind of die.", nameof(die));
            if (serial <= 0) throw new ArgumentOutOfRangeException(nameof(serial));
            return new DieInstance
            {
                dieId = "D" + serial.ToString("D3", System.Globalization.CultureInfo.InvariantCulture),
                createdSerial = serial,
                lifetime = "permanent",
                createdStageId = "",
                isGlass = false,
                dataRevision = 0,
                faces = die.faces.Select((f, i) => new FaceState
                {
                    faceId = kind.FaceId(i + 1),
                    permanentPip = f.pipValue,
                    baseColor = f.colorId,
                    baseWeight = 1,
                    texture = "none",
                    isGold = f.isGold
                }).ToArray()
            };
        }

        /// <summary>v1.1.7 (RULES_DELTA 2.1): the standard faces of a kind: face k shows k, red where the kind says so.</summary>
        public static FaceState[] StandardFaces(DieKindDefinition kind)
            => Enumerable.Range(1, kind.faceCount).Select(k => new FaceState { faceId = kind.FaceId(k), permanentPip = k, baseColor = kind.redPips.Contains(k) ? "red" : "blue", baseWeight = 1, texture = "none", isGold = false }).ToArray();
    }
}
