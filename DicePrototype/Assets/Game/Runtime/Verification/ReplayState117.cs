using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;

namespace DiceCraft.Verification
{
    /// <summary>V1.1.7 P1 (docs/specs/v117/briefs/P1_DELIVERY.md 2.3): what a release trace says about a run besides its state
    /// hashes: how the run started, and which steps showed the eight-sided dice at work. The simulator that records a trace and
    /// the player that replays it both compile this file, so the two sides cannot disagree about what a mark means. Read-only.</summary>
    internal static class ReplayState117
    {
        /// <summary>An eight-sided die was bought from the shelf (the shop's new die); a face of a die was changed by an upgrade
        /// (shelf, loot, gift or self-selected), and the same on an eight-sided die.</summary>
        internal const string EightSidedBought = "d8-bought", FaceUpgraded = "face-upgraded", EightSidedFaceUpgraded = "d8-face-upgraded";
        /// <summary>A roll left an unlocked eight-sided die on 7 or 8; a submitted eight-sided die on 7 or 8 scored its pips.</summary>
        internal const string Rolled = "d8-rolled-", Scored = "d8-scored-";

        internal static string[] Marks(GameConfig cfg, RunState before, SessionCommand command, RunState after)
        {
            var marks = new List<string>();
            bool Eight(FaceState[] faces) => cfg.KindOf(faces).id == GameConfig.EightSidedKindId;
            if (command.kind == CommandKind.Buy || command.kind == CommandKind.CustomDieUpgrade)
            {
                var offer = command.kind == CommandKind.Buy ? before.shop.offers.Single(o => o.offerId == command.offerId) : null;
                if (offer != null && offer.category == "new_die" && string.IsNullOrEmpty(offer.groupId) && Eight(offer.die.faces)
                    && after.dice.Count(d => Eight(d.faces)) == before.dice.Count(d => Eight(d.faces)) + 1)
                    marks.Add(EightSidedBought);
                if (offer == null || offer.category == "die_upgrade")
                {
                    var asked = (command.targetFaceIds ?? Array.Empty<string>()).Concat(string.IsNullOrEmpty(command.targetFaceId) ? Array.Empty<string>() : new[] { command.targetFaceId }).Distinct().ToArray();
                    var old = before.dice.SingleOrDefault(d => d.dieId == command.targetDieId); var now = after.dice.SingleOrDefault(d => d.dieId == command.targetDieId);
                    if (asked.Length > 0 && old != null && now != null && asked.Any(id => Changed(old, now, id)))
                    {
                        marks.Add(FaceUpgraded);
                        if (Eight(old.faces) && Eight(now.faces)) marks.Add(EightSidedFaceUpgraded);
                    }
                }
            }
            else if (command.kind == CommandKind.Roll && after.hand != null)
            {
                for (int pip = 7; pip <= 8; pip++)
                    if (after.hand.currentResults.Any(r => r.hasRolled && !r.isLocked && r.currentPip == pip && Eight(after.dice.Single(d => d.dieId == r.dieId).faces)))
                        marks.Add(Rolled + pip);
            }
            else if (command.kind == CommandKind.Submit)
            {
                var last = after.lastSubmission;
                for (int pip = 7; pip <= 8; pip++)
                    if (last.snapshot.dice.Where((d, i) => d.currentPip == pip && last.breakdown.pipContributions[i] > 0 && Eight(d.permanentFacesCopy)).Any())
                        marks.Add(Scored + pip);
            }
            return marks.ToArray();
        }

        private static bool Changed(DieInstance old, DieInstance now, string faceId)
        {
            var a = old.faces.SingleOrDefault(f => f.faceId == faceId); var b = now.faces.SingleOrDefault(f => f.faceId == faceId);
            return a != null && b != null && (a.permanentPip != b.permanentPip || a.baseColor != b.baseColor || a.baseWeight != b.baseWeight || a.texture != b.texture || a.isGold != b.isGold);
        }

        /// <summary>The run as NewRun left it: the kind of every die in the order they were made, the trait's card id ("" without
        /// one), the card slots, how many of them are taken and how many cards are held. A trait that took a slot or stood in the
        /// card row would show in the last two.</summary>
        internal static ReplayStart117 Start(GameConfig cfg, RunState s) => new ReplayStart117
        {
            startDiceKinds = s.dice.OrderBy(d => d.createdSerial).Select(d => cfg.KindOf(d.faces).id).ToArray(),
            startTraitId = ControllerRules.HasTrait(s.trait) ? s.trait.definitionId : "",
            startSlots = s.controllerSlots,
            startSlotsUsed = ControllerRules.OrdinaryUsed(s.controllers, cfg),
            startCards = s.controllers.Count,
        };
    }

    [Serializable]
    internal sealed class ReplayStart117
    {
        public string[] startDiceKinds = Array.Empty<string>();
        public string startTraitId = "";
        public int startSlots = -1, startSlotsUsed = -1, startCards = -1;

        internal bool Same(ReplayStart117 other) => other != null && (startDiceKinds ?? Array.Empty<string>()).SequenceEqual(other.startDiceKinds ?? Array.Empty<string>())
            && (startTraitId ?? "") == (other.startTraitId ?? "") && startSlots == other.startSlots && startSlotsUsed == other.startSlotsUsed && startCards == other.startCards;
        public override string ToString() => $"dice [{string.Join(",", startDiceKinds)}], trait '{startTraitId}', slots {startSlotsUsed}/{startSlots}, cards {startCards}";
    }
}
