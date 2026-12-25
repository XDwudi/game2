using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;

namespace DiceCraft
{
    // V1.1.7 N1 (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md, N1-A): the run's trait on the player's screens. Its words come from
    // TraitView117 and its numbers from the rules; it is in no card list, so nothing here looks it up by an instance id.
    public sealed partial class GameApp
    {
        /// <summary>The name of the source of a step, a bonus entry or an event: "特性·卡名" for the trait, else the name of the
        /// card, item or boss effect as before.</summary>
        private string SourceName117(string sourceId, string contentId)
            => TraitView117.IsTrait(sourceId) ? TraitView117.SourceName(Config, sourceId, contentId) : NameOf(contentId);

        /// <summary>The highest pip among the dice held, for the handbook's rows (0 without a run: the rules read it as 6).</summary>
        private int HighestPip117 => ViewState == null || ViewState.dice.Count == 0 ? 0 : ViewState.dice.Max(d => Config.MaxPip(d));

        /// <summary>The abilities that triggered in a score, each once, the trait first under its own name. A held card with the
        /// trait's ability is listed besides it only when that card triggered as well.</summary>
        private IEnumerable<string> TriggeredNames117(ScoreBreakdown b)
        {
            var ids = b.triggeredControllerIds.AsEnumerable();
            var trait = b.triggeredSourceIds.Any(TraitView117.IsTrait) ? b.sourceStars?.FirstOrDefault(s => TraitView117.IsTrait(s.emitterId)) : null;
            if (trait != null)
            {
                yield return SourceName117(trait.emitterId, trait.abilityId);
                if (!b.sourceStars.Any(s => s.abilityId == trait.abilityId && s.emitterId != trait.emitterId && b.triggeredSourceIds.Contains(s.emitterId)))
                    ids = ids.Where(id => id != trait.abilityId);
            }
            foreach (string id in ids) yield return NameOf(id) + (id == "C158" && b.repeatedScoresCounted == 0 ? BoomerangCount116(b) : "");
        }
    }
}
