using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>
    /// Adapts committed p0.6.0 receipts. It never calls Evaluate, Execute, or any RNG.
    /// Attribution supplements absent from the legacy trace are documented in README.md.
    /// </summary>
    public static class PresentationReceiptAdapter
    {
        // §2.5-e: units2 is the one-star ticket. Only a legacy draw without a position has one value for everyone.
        internal static int DrawUnits2(GameConfig config, AbilitySource source, RandomMultiplierChoice draw)
            => draw.position < 0 ? draw.units2 : ControllerRules.Parameters(config, source).factorUnits2[draw.position];

        public static PresentationReceipt BuildCommitted(CommandResult result, RunState before, RunState after, GameConfig config)
        {
            if (result == null || !result.accepted || result.pendingSave || result.noChange || result.duplicate || result.receipt == null)
                throw new ArgumentException("Only a new successfully saved command may start a presentation.");
            return Build(result.receipt, before, after, config);
        }

        public static PresentationReceipt Build(CommandReceipt receipt, RunState before, RunState after, GameConfig config)
        {
            if (receipt == null || after == null || config == null) throw new ArgumentNullException();
            if (string.IsNullOrEmpty(receipt.commandId)) throw new ArgumentException("Missing committed receipt ID.");
            var builder = new Builder(receipt, before, after, config);
            return builder.Build();
        }

        /// <summary>Safe text-only final-state fallback if a historical receipt cannot be fully explained.</summary>
        public static PresentationReceipt Fallback(CommandReceipt receipt, RunState before, RunState after, string reason)
        {
            if (receipt == null || after == null) throw new ArgumentNullException();
            string score = receipt.submission?.breakdown?.score ?? receipt.score ?? "0";
            var events = new[] { new PresentationEvent(receipt.commandId + "/final", 0, PresentationPhase.FinalScore, "final_score", after: score, detail: reason) };
            return new PresentationReceipt(receipt.commandId, after.runId, receipt.submission?.snapshot?.handId ?? before?.hand?.handId,
                score, new ExactFraction(1, 1), before?.stage?.score ?? "0", after.stage?.score ?? "0", after.stage?.target ?? "0",
                before?.stage?.qualified ?? false, after.stage?.qualified ?? false, events, receipt.submission != null, after.phase, reason, receipt.submission?.snapshot?.stageTarget);
        }

        private sealed class Builder
        {
            private readonly CommandReceipt receipt;
            private readonly RunState before, after;
            private readonly GameConfig cfg;
            private readonly List<PresentationEvent> events = new List<PresentationEvent>();
            private SubmissionSnapshot snap;
            private ScoreBreakdown score;
            private AbilitySource[] sources = Array.Empty<AbilitySource>();
            private readonly Dictionary<string, FaceState[]> permanent = new Dictionary<string, FaceState[]>(StringComparer.Ordinal);
            public Builder(CommandReceipt receipt, RunState before, RunState after, GameConfig cfg)
            { this.receipt = receipt; this.before = before; this.after = after; this.cfg = cfg; }
            public PresentationReceipt Build()
            {
                Add(PresentationPhase.Receipt, "committed", afterValue: receipt.phase);
                var multiplier = new ExactFraction(1, 1);
                if (receipt.submission != null)
                {
                    snap = receipt.submission.snapshot; score = receipt.submission.breakdown;
                    if (snap == null || score == null) throw new ArgumentException("Incomplete submission receipt.");
                    sources = ControllerRules.ResolveSources(ControllerRules.Resolve(snap), snap.mimicBindings, snap.disabledControllerIds, snap.trait); // v1.1.7: the trait is a source of its own ("TRAIT")
                    // p1.0.0: the item multiplier and the boss half-score factor are part of the total multiplier.
                    // p1.1.1: hand x red group x (1 + bonus) x cards x item x boss, so base x multiplier is the score
                    // before the floor (ScoreFactors111 is the one list every readout uses).
                    multiplier = ScoreFactors111.Multiplier(score, true);
                    BuildScoring();
                    // p1.1.1: no card can zero a hand any more (C49 without a five halves it), so the total needs no note.
                    Add(PresentationPhase.FinalScore, "final_score", beforeValue: "0", afterValue: score.score,
                        audio: ScorePresentationTier.Resolve(score.score, ExactScoreMath.SaveDecimal(multiplier.Numerator), ExactScoreMath.SaveDecimal(multiplier.Denominator)) >= 3 ? "SFX_SCORE_BURST" : "SFX_SCORE_STEP");
                }
                else if (before != null)
                    sources = ControllerRules.ResolveSources(before.controllers.ToArray(), before.stage?.mimicBindings, before.stage != null && before.stage.started && !before.stage.settled ? before.stage.disabledControllerIds.Concat(before.hand?.disabledControllerIds ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).ToArray() : null, before.trait);   // p1.1.2: stage list and the hand list
                BuildPostEffects();
                // This is a committed hand-boundary grant, not a scoring contribution.
                // A normal non-qualifying Submit also creates a new hand; retaining an
                // explicit event prevents its TargetState beat from being omitted.
                if (after.hand != null && after.hand.handId != before?.hand?.handId &&
                    after.hand.rollBonusSourceIds.Length > 0)
                    Add(PresentationPhase.TargetState, "hand_roll_bonus",
                        operand: checked(after.hand.rollBonusSourceIds.Length * cfg.enchantRules.rollBonus).ToString(CultureInfo.InvariantCulture),
                        afterValue: after.hand.rollsRemaining.ToString(CultureInfo.InvariantCulture),
                        detail: after.hand.handId, sourceEmitters: after.hand.rollBonusSourceIds);
                if (!(before?.stage?.qualified ?? false) && (after.stage?.qualified ?? false))
                    Add(PresentationPhase.TargetState, "qualified", beforeValue: "false", afterValue: "true", audio: "SFX_QUALIFIED");
                // A Run result is shown only once the actual Continue command has entered that result phase.
                // v1.1.6 (W7a): and the run's stop in endless mode (GameSession.EndlessEndedPhase).
                if ((after.phase == "RunWon" || after.phase == "RunFailed" || after.phase == GameSession.EndlessEndedPhase) && before?.phase != after.phase)
                    Add(PresentationPhase.TargetState, "run_result", beforeValue: before?.phase, afterValue: after.phase, audio: "SFX_RUN_END");
                return new PresentationReceipt(receipt.commandId, after.runId, snap?.handId ?? before?.hand?.handId,
                    score?.score ?? receipt.score ?? "0", multiplier, before?.stage?.score ?? "0", after.stage?.score ?? "0", after.stage?.target ?? "0",
                    before?.stage?.qualified ?? false, after.stage?.qualified ?? false, events, snap != null, after.phase, handTarget: snap?.stageTarget);
            }

            private void BuildScoring()
            {
                // Explicit frozen value/group ownership; never infer trigger from score increase.
                foreach (var source in sources.Where(Hit))
                {
                    IEnumerable<int> indices = Array.Empty<int>(); string family = null;
                    switch (source.abilityId)
                    {
                        case "C12": indices = Enumerable.Range(0, snap.dice.Length).Where(i => snap.dice[i].currentPip != score.effectivePips[i]); family = "effective_pip"; break;
                        case "C03": if (!snap.redWave && snap.dice[0].currentColor != score.effectiveColors[0]) indices = new[] { 0 }; family = "effective_color"; break;
                        case "C24":
                            if (score.redGroupingMode == "one_as_four") indices = Enumerable.Range(0, snap.dice.Length).Where(i => score.effectiveColors[i] == "red" && score.effectivePips[i] == cfg.Controller("C24").parameters.redGroupKeyFrom);
                            family = "red_group_key"; break;
                        case "C25":
                            if (score.redGroupingMode == "all_red" && Enumerable.Range(0, snap.dice.Length).Where(i => score.effectiveColors[i] == "red").Select(i => score.effectivePips[i]).Distinct().Count() > 1)
                                indices = Enumerable.Range(0, snap.dice.Length).Where(i => score.effectiveColors[i] == "red");
                            family = "red_group_merge"; break;
                        case "C29":
                            if (score.straightMult100 > 0 && !HandEvaluator.HasStraight(score.effectivePips, cfg.minStraightLength)) indices = Enumerable.Range(0, snap.dice.Length);
                            family = "short_straight"; break;
                    }
                    var targets = indices.ToArray();
                    if (family != null && targets.Length > 0)
                        Add(PresentationPhase.DiceContributions, family, source, targets.Select(i => snap.dice[i].dieId), targets.Select(i => snap.dice[i].faceId),
                            beforeValue: string.Join(",", targets.Select(i => family == "effective_color" ? snap.dice[i].currentColor : snap.dice[i].currentPip.ToString(CultureInfo.InvariantCulture))),
                            afterValue: family == "short_straight" ? "straight" : family == "red_group_merge" ? "all_red" : family == "red_group_key" ? "one_as_four" : string.Join(",", targets.Select(i => family == "effective_color" ? score.effectiveColors[i] : score.effectivePips[i].ToString(CultureInfo.InvariantCulture))), chain: true, scoring: true);
                }
                var trace = ScoreExplanation.Build(snap, score, cfg);
                for (int i = 0; i < trace.dice.Length; i++)
                {
                    var die = snap.dice[i]; var dt = trace.dice[i];
                    Add(PresentationPhase.DiceContributions, "die_pips", dice: new[] { die.dieId }, faces: new[] { die.faceId }, afterValue: score.effectivePips[i].ToString(CultureInfo.InvariantCulture), scoring: true);
                    foreach (var step in dt.steps)
                    {
                        var source = sources.FirstOrDefault(s => s.emitterId == step.emitterId);
                        Add(PresentationPhase.DiceContributions, step.kind, source, new[] { die.dieId }, new[] { die.faceId }, step.before, step.operand, step.after, step.operation,
                            chain: source != null && step.before != step.after, scoring: true);
                    }
                }
                foreach (var step in trace.global)
                {
                    if (step.kind == "floor") continue; // Only the receipt's final floor is displayed.
                    if (step.kind == "controller_base" && step.emitterId == null)
                    {
                        var owners = sources.Where(s => s.abilityId == step.sourceId && Hit(s)).ToArray();
                        if (owners.Length == 0) throw new ArgumentException("Base contribution has no frozen source.");
                        var current = ExactFraction.Parse(step.before);
                        int divisor = ControllerRules.ModifierHas(cfg, snap.modifierId, "BaseAddHalf") ? 2 : 1;
                        BigInteger remainder = 0;
                        foreach (var source in owners)
                        {
                            // These five steps are rounded once per ability. Carry an odd half to the next
                            // source in card order so each prefix agrees with the frozen whole-hand arithmetic.
                            var amount = BaseAmount(source) + remainder;
                            var each = new ExactFraction(BigInteger.DivRem(amount, divisor, out remainder), 1);
                            var next = current + each;
                            Add(PresentationPhase.BaseAndStructure, step.kind, source, beforeValue: current.ToString(), operand: each.ToString(), afterValue: next.ToString(), operation: "+", chain: each.Numerator != 0, scoring: true);
                            current = next;
                        }
                        if (current.ToString() != step.after) throw new ArgumentException("Base contribution attribution does not sum to receipt.");
                        continue;
                    }
                    if (step.kind == "additive") { AddAdditive(step); continue; }
                    var emitter = sources.FirstOrDefault(s => s.emitterId == step.emitterId);
                    var phase = step.kind == "controller" ? PresentationPhase.ControllerAndEnchant : PresentationPhase.BaseAndStructure;
                    bool meaningful = step.operation == "+" ? ExactFraction.Parse(step.operand).Numerator != 0 : step.operation == "×" && step.operand != "1";
                    Add(phase, step.kind, emitter, beforeValue: step.before, operand: step.operand, afterValue: step.after, operation: step.operation,
                        chain: emitter != null && meaningful, scoring: true, audio: phase == PresentationPhase.ControllerAndEnchant ? "SFX_CARD_TRIGGER" : "SFX_SCORE_STEP");
                }
                foreach (var choice in snap.resolvedRandomChoices ?? Array.Empty<RandomMultiplierChoice>())
                {
                    var owner = sources.FirstOrDefault(s => s.emitterId == choice.ownerInstanceId && s.abilityId == "C53");
                    if (owner == null) continue; // A disabled card has no draw to reveal.
                    var linked = sources.Where(s => s.abilityId == "C53" && s.stateOwnerId == choice.ownerInstanceId).Select(s => s.emitterId).ToArray();
                    var random = receipt.randomResults.FirstOrDefault(r => r.kind == "C53" && r.sourceId == choice.ownerInstanceId);
                    var draw = new ExactFraction(DrawUnits2(cfg, owner, choice), 2).ToString();
                    Add(PresentationPhase.ControllerAndEnchant, "random_reveal", owner, operand: draw, afterValue: draw,
                        detail: random?.overridden == true ? "调试指定分支" : "已提交随机结果", sourceEmitters: linked);
                }
            }

            private BigInteger BaseAmount(AbilitySource source)
            {
                var p = ControllerRules.Parameters(cfg, source);
                switch (source.abilityId)
                {
                    case "C27": return (BigInteger)score.pairKinds * p.baseAddPerDistinctPairedPip;
                    case "C44": return (BigInteger)snap.wallet * p.baseAddPerFrozenGold;
                    case "C48": return (BigInteger)(snap.capacity - snap.dice.Length) * p.baseAddPerEmptySubmitSlot;
                    case "C50": return p.baseAdd;
                    case "C160": return (BigInteger)score.retriggerEvents * p.baseAddPerRetrigger;
                    default: throw new ArgumentException("Unrecognized aggregate base contribution.");
                }
            }

            /// <summary>
            /// p1.1.1 (RULES_DELTA 2 step 9, 13): the bonus line. Every bonus is one "+" event on the running bonus total A
            /// (exact fractions: +1.5 is "3/2") - "color" and "gold" without a card, "controller_additive" and
            /// "enchantment_additive" from the card that gave it (these count for the chain and light the card) - and
            /// then one "additive" event multiplies the running score by 1 + A. The line is shown with the cards when a
            /// card contributed, otherwise with the hand and the red group; it is emitted even when A is 0 (x1).
            /// </summary>
            private void AddAdditive(ScoreStep step)
            {
                var running = new ExactFraction(0, 1); bool fromCards = false;
                foreach (var entry in step.entries ?? Array.Empty<AdditiveEntry>())
                {
                    var amount = ScoreFactors111.Bonus(entry.amount100); var next = running + amount;
                    var owner = entry.emitterId == null ? null : sources.FirstOrDefault(s => s.emitterId == entry.emitterId);
                    bool card = owner != null; fromCards |= card;
                    string family = entry.kind == "color" ? "color" : entry.kind == "gold" ? "gold" : entry.kind == "enchantment" ? "enchantment_additive" : "controller_additive";
                    var die = entry.kind == "gold" && entry.dieIndex >= 0 && entry.dieIndex < snap.dice.Length ? snap.dice[entry.dieIndex] : null;
                    Add(card ? PresentationPhase.ControllerAndEnchant : PresentationPhase.BaseAndStructure, family, owner,
                        die == null ? null : new[] { die.dieId }, die == null ? null : new[] { die.faceId },
                        running.ToString(), amount.ToString(), next.ToString(), "+", detail: entry.kind == "color" ? entry.abilityId : null,
                        chain: card, scoring: true, audio: card ? "SFX_CARD_TRIGGER" : "SFX_SCORE_STEP");
                    running = next;
                }
                Add(fromCards ? PresentationPhase.ControllerAndEnchant : PresentationPhase.BaseAndStructure, "additive",
                    beforeValue: step.before, operand: step.operand, afterValue: step.after, operation: step.operation, scoring: true, audio: "SFX_SCORE_STEP");
            }
            private bool Hit(AbilitySource source) => score != null && score.triggeredSourceIds.Contains(source.emitterId);
            private void BuildPostEffects()
            {
                foreach (var d in before?.dice ?? new List<DieInstance>()) permanent[d.dieId] = d.faces.Select(f => f.Clone()).ToArray();
                if (snap != null) foreach (var d in snap.dice.Where(d => d.permanentFacesCopy != null)) permanent[d.dieId] = d.permanentFacesCopy.Select(f => f.Clone()).ToArray();
                foreach (var effect in receipt.effects ?? new List<EffectRecord>())
                {
                    var abilities = (effect.sourceId ?? "").Split('+');
                    var owners = sources.Where(s => abilities.Contains(s.abilityId) && (score == null || Hit(s))).ToArray();
                    string explicitEmitter = effect.kind == "ControllerDestroyed" || effect.kind == "FundAccrued" || effect.kind == "ControllerGrown" || effect.kind == "ControllerGrowthHalved"
                        || effect.kind == "StarPipDrawn" || effect.kind == "TurnoverGrown" ? effect.detail
                        // p1.1.1: FaceCultivated names "emitter:real owner"; the card that did the rewrite is the emitter.
                        : effect.kind == "ControllerSacrificed" || effect.kind == "FaceCultivated" ? (effect.detail ?? "").Split(':')[0] : null;
                    if (explicitEmitter != null) owners = sources.Where(s => s.emitterId == explicitEmitter).ToArray();
                    string ownerId = null, old = effect.oldValue.ToString(CultureInfo.InvariantCulture), value = effect.newValue.ToString(CultureInfo.InvariantCulture), family = effect.kind;
                    string audio = null; string[] dice = effect.dieId == null ? Array.Empty<string>() : new[] { effect.dieId };
                    string[] faces = effect.faceId == null ? Array.Empty<string>() : new[] { effect.faceId };
                    switch (effect.kind)
                    {
                        case "DieCopied":
                            old = FaceSummary(effect.dieId);
                            if (effect.otherDieId != null && permanent.TryGetValue(effect.otherDieId, out var copied)) permanent[effect.dieId] = copied.Select(f => f.Clone()).ToArray();
                            value = FaceSummary(effect.dieId); audio = "SFX_DYE_COPY"; break;
                        case "DieDyed":
                            old = FaceSummary(effect.dieId); if (permanent.TryGetValue(effect.dieId, out var dyed)) foreach (var face in dyed) face.baseColor = effect.detail;
                            value = FaceSummary(effect.dieId); audio = old == value ? null : "SFX_DYE_COPY"; break;
                        case "FaceDyed":
                            var dyeFace = Face(effect.dieId, effect.faceId); old = dyeFace?.baseColor; value = effect.detail;
                            if (dyeFace != null) dyeFace.baseColor = value; audio = old == value ? null : "SFX_DYE_COPY"; break;
                        case "FaceValueChanged":
                            var pipFace = Face(effect.dieId, effect.faceId); if (pipFace != null) pipFace.permanentPip = checked((int)effect.newValue);
                            audio = effect.newValue > effect.oldValue ? "SFX_GROW" : null; break;
                        case "HandGrown": audio = effect.newValue > effect.oldValue ? "SFX_GROW" : null; break;
                        case "SubmissionIncome": audio = effect.newValue > 0 ? "SFX_COIN" : null; break;
                        case "FundAccrued":
                            old = before?.controllers.FirstOrDefault(c => c.instanceId == effect.detail)?.state.fundAccrual.ToString(CultureInfo.InvariantCulture) ?? "0";
                            audio = null; break; // A changed sale quote is never wallet income.
                        case "ActiveColorChanged":
                            int split = (effect.detail ?? "").LastIndexOf(':');
                            if (split >= 0) { ownerId = effect.detail.Substring(0, split); value = effect.detail.Substring(split + 1); }
                            old = before?.controllers.FirstOrDefault(c => c.instanceId == ownerId)?.state.activeColor ?? snap?.equippedControllers.FirstOrDefault(c => c.instanceId == ownerId)?.state.activeColor;
                            owners = sources.Where(s => s.abilityId == "C45" && s.stateOwnerId == ownerId).ToArray(); break;
                        case "ControllerDestroyed": case "DieBroken": audio = "SFX_BREAK"; break;
                        case "TemporaryDieExpired": audio = null; break;
                    }
                    // Keep a source group where p0.6 recorded only an ability ID. Do not invent a last writer.
                    var single = owners.Length == 1 ? owners[0] : null;
                    Add(PresentationPhase.PostScore, family, single, dice, faces, old, null, value,
                        detail: effect.detail, audio: audio, sourceEmitters: owners.Select(s => s.emitterId), ownerOverride: ownerId, committedEffect: effect);
                }
                if (receipt.settlement != null)
                    Add(PresentationPhase.PostScore, "stage_income", beforeValue: receipt.settlement.goldBefore.ToString(CultureInfo.InvariantCulture),
                        operand: (receipt.settlement.goldAfter - receipt.settlement.goldBefore).ToString(CultureInfo.InvariantCulture), afterValue: receipt.settlement.goldAfter.ToString(CultureInfo.InvariantCulture), operation: "+", audio: "SFX_COIN");
            }
            private FaceState Face(string die, string face) => die != null && permanent.TryGetValue(die, out var list) ? list.FirstOrDefault(f => f.faceId == face) : null;
            private string FaceSummary(string die) => die != null && permanent.TryGetValue(die, out var list) ? string.Join(";", list.Select(f => f.faceId + ":" + f.permanentPip + ":" + f.baseColor)) : null;
            private void Add(PresentationPhase phase, string family, AbilitySource source = null, IEnumerable<string> dice = null, IEnumerable<string> faces = null,
                string beforeValue = null, string operand = null, string afterValue = null, string operation = null, string detail = null, bool chain = false, bool scoring = false,
                string audio = null, IEnumerable<string> sourceEmitters = null, string ownerOverride = null, EffectRecord committedEffect = null)
            {
                int ordinal = events.Count;
                events.Add(new PresentationEvent(receipt.commandId + "/" + ordinal.ToString("D4", CultureInfo.InvariantCulture), ordinal, phase, family,
                    source?.emitterId, ownerOverride ?? source?.stateOwnerId, source?.abilityId, sourceEmitters, dice, faces, beforeValue, operand, afterValue, operation, detail, chain, scoring, audio, committedEffect));
            }
        }
    }
}
