using System;
using System.Linq;

namespace DiceCraft.Core
{
    /// <summary>
    /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 3, 7): the trait of a starting set, and what a set allows in its run. A trait is
    /// the one-star ability of a card without being a card: it takes part as the source "TRAIT", left of every card, and
    /// keeps only its own growth. The same-named card never appears in its run.
    /// </summary>
    public sealed partial class GameSession
    {
        public const string TraitRejected = "存档的特性与骰组不符。";
        public const string TraitStateRejected = "存档的特性状态无效。";
        public const string TraitCardRejected = "正常挑战里不能有与特性同名的卡牌。";
        public const string EightSidedRejected = "这套骰组里不能有八面骰。";

        /// <summary>4: the trait a run of this set starts with (null for the standard set).</summary>
        private static TraitState NewTrait(StartingSetDefinition set) => string.IsNullOrEmpty(set.traitControllerId) ? null : new TraitState { definitionId = set.traitControllerId };
        /// <summary>3-g: a debug workspace (and practice, which is one) has no trait. The budgets shown before a stage are quoted
        /// again without it; a stage in progress keeps the numbers it was given.</summary>
        private void DropTrait(RunState s)
        {
            if (!ControllerRules.HasTrait(s.trait)) return;
            s.trait = null; if (s.phase == "StagePreview") RefreshPreviewBudgets(s);
        }
        /// <summary>3-d: this card is the run's trait, so no shelf, loot or C112 offers it.</summary>
        private static bool IsTrait(RunState s, string definitionId) => ControllerRules.HasTrait(s.trait) && s.trait.definitionId == definitionId;
        /// <summary>2.4-b: the highest pip among the kinds of the dice held now (6, or 8 with an eight-sided die).</summary>
        private int HighestPipHeld(RunState s) => s.dice.Count == 0 ? cfg.maxPipValue : s.dice.Max(d => cfg.MaxPip(d));
        /// <summary>7-c: eight-sided dice belong to a run whose set starts with them or sells them.</summary>
        private bool AllowsEightSided(StartingSetDefinition set) => set.shopD8Percent > 0 || set.dice.Any(d => d.faces.Length == cfg.DieKind(GameConfig.EightSidedKindId).faceCount);
        private bool IsEightSided(DieInstance die) => cfg.KindOf(die.faces).id == GameConfig.EightSidedKindId;

        /// <summary>
        /// 7-c: the trait is the one the run's set names (none in a debug workspace); of its state only the growth is used, a
        /// whole number of the card's steps and 0 for a card that does not grow. In a normal run no die, on the table or for
        /// sale, is eight-sided unless the set has such dice, and no card held or on offer has the trait's name.
        /// </summary>
        private void ValidateTrait(RunState s)
        {
            string expected = s.debugWorkspace ? "" : RunSet(s).traitControllerId ?? ""; bool has = ControllerRules.HasTrait(s.trait);
            Check((has ? s.trait.definitionId : "") == expected, TraitRejected);
            if (s.trait != null)
            {
                var state = s.trait.state; Check(has ? state != null : state == null || state.growth == 0, TraitStateRejected);
                if (state != null)
                {
                    long step = has && ControllerRules.HasGrowth(s.trait.definitionId) ? cfg.Controller(s.trait.definitionId).parameters.growthEvent : 0;
                    Check(state.growth >= 0 && (step > 0 ? state.growth % step == 0 : state.growth == 0) && state.growthCatchup == 0 && state.saleBonus == 0 && state.fundAccrual == 0
                        && state.turnoverUnits2 == 3 && state.starPip == 0 && state.cultivationFacesChanged == 0 && state.scapegoatUses == 0 && string.IsNullOrEmpty(state.activeColor), TraitStateRejected);
                }
            }
            if (s.isDebug || s.debugWorkspace) return;
            Check(AllowsEightSided(RunSet(s)) || !s.dice.Any(IsEightSided), EightSidedRejected);
            if (has) Check(!Has(s, s.trait.definitionId), TraitCardRejected);
        }
        /// <summary>7-c for one offer of a normal run's shop.</summary>
        private void ValidateOfferForSet(RunState s, ShopOffer offer)
        {
            if (s.isDebug || s.debugWorkspace) return;
            if (offer.category == "new_die") Check(AllowsEightSided(RunSet(s)) || !IsEightSided(offer.die), EightSidedRejected);
            if (offer.category == "controller") Check(!IsTrait(s, offer.contentId), TraitCardRejected);
        }

        /// <summary>3-h, for the interface: the trait of the current run, or null without one.</summary>
        public TraitView CurrentTrait() { lock (gate) return TraitOf(state); }
        /// <summary>The same for a detached view of the state.</summary>
        public TraitView TraitIn(RunState view) { lock (gate) return TraitOf(view); }
        private TraitView TraitOf(RunState s)
        {
            if (s == null || !ControllerRules.HasTrait(s.trait)) return null;
            var view = new TraitView { definitionId = s.trait.definitionId, sourceId = ControllerRules.TraitSourceId, growth = s.trait.state.growth };
            view.hasReading = ControllerRules.TryTraitReading(cfg, s.trait, false, out view.fullReading);
            if (view.hasReading) ControllerRules.TryTraitReading(cfg, s.trait, Fx(s, "GrowthHalf"), out view.reading);
            return view;
        }
    }
}
