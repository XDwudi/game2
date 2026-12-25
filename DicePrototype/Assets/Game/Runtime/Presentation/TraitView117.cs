using DiceCraft.Core;

namespace DiceCraft.Presentation
{
    /// <summary>
    /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 3, 3-h): how the interface names a run's trait and what it reads now. A trait is
    /// not a card: it is in no card list, and its entries in a score breakdown, a receipt's events and the "ControllerGrown"
    /// effects carry the source id <see cref="ControllerRules.TraitSourceId"/> instead of a card's instance id. Every number is
    /// the rules' (the same functions a held card is read by). Pure logic: the .NET presentation host compiles it too.
    /// </summary>
    public static class TraitView117
    {
        public const string Word = "特性";

        /// <summary>An entry with this source id (emitterId, stateOwnerId) is the trait's, not a card's.</summary>
        public static bool IsTrait(string sourceId) => sourceId == ControllerRules.TraitSourceId;
        /// <summary>3-h: "特性·顺水推舟".</summary>
        public static string Name(GameConfig cfg, string cardId) => Word + "·" + cfg.Controller(cardId).displayName;
        /// <summary>The name of the source of a step, a bonus entry, a factor or an event: "特性·卡名" for the trait, else the card's name.</summary>
        public static string SourceName(GameConfig cfg, string sourceId, string abilityId) => IsTrait(sourceId) ? Name(cfg, abilityId) : cfg.Controller(abilityId).displayName;
        /// <summary>The name one part of a score step's note stands for ("C83:2000" -> "顺水推舟", "C83:2000:TRAIT" ->
        /// "特性·顺水推舟"): the hand step lists the cards that add to the hand multiplier this way (ScoreStep.note).</summary>
        public static string NoteName(GameConfig cfg, string notePart)
        {
            var parts = notePart.Split(':'); return SourceName(cfg, parts.Length > 2 ? parts[2] : null, parts[0]);
        }
        /// <summary>What a trait that grows reads now, in the words of its card at one star ("牌型倍率 +4.5", "加成 +1.6"); null
        /// without a trait or for one that does not grow. <paramref name="halved"/>: a boss halves growth now.</summary>
        public static string Reading(GameConfig cfg, TraitState trait, bool halved)
            => ControllerRules.HasTrait(trait) ? CardFaceView116.GrowthReading(cfg, trait.definitionId, 1, trait.state, halved) : null;
    }
}
