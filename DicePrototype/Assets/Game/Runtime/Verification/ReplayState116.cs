using System;
using System.Linq;
using DiceCraft.Core;

namespace DiceCraft.Verification
{
    /// <summary>W9. The Player generates a random NewRun command id. Rebase that prefix on a detached
    /// snapshot only, including its derived shop, draw and settlement ids. Everything else is hashed
    /// exactly as it is in the committed command receipt (the receipt chain is not part of StateHash).</summary>
    internal static class ReplayState116
    {
        internal static string Hash(GameSession session)
        {
            RunState s = session.State;
            if (s == null || s.isDebug || s.debugWorkspace || string.IsNullOrEmpty(s.runId))
                throw new InvalidOperationException("Formal run required for release verification.");
            const string canonical = "RUN_trace-0";
            string id = s.runId;
            string Rebase(string text) => text != null && text.StartsWith(id + "/", StringComparison.Ordinal)
                ? canonical + text.Substring(id.Length) : text;
            s.runId = canonical;
            if (s.lastSubmission != null)
            {
                if (s.lastSubmission.snapshot.runId != id) throw new InvalidOperationException("Submission from another run.");
                s.lastSubmission.snapshot.runId = canonical;
            }
            s.stage.settlementId = Rebase(s.stage.settlementId);
            if (s.lastStageSettlement != null) s.lastStageSettlement.settlementId = Rebase(s.lastStageSettlement.settlementId);
            if (s.shop != null)
            {
                s.shop.generationId = Rebase(s.shop.generationId);
                foreach (var offer in s.shop.offers) offer.batchId = Rebase(offer.batchId);
            }
            foreach (var draw in s.lastRandomResults) draw.sourceId = Rebase(draw.sourceId);
            foreach (var effect in s.lastEffects) effect.detail = Rebase(effect.detail);
            return GameSession.StateHash(s);
        }

        // Only a third, ordinary-slot-consuming copy bought from the shelf qualifies for the full-row route.
        internal static string Purchase(GameConfig cfg, RunState before, string offerId, RunState after)
        {
            var offer = before.shop.offers.Single(o => o.offerId == offerId);
            if (offer.category == GameSession.DiamondUpgradeCategory && offer.groupId == "LOOT" &&
                after.lastEffects.Any(e => e.kind == "ControllerDiamondUpgraded" && e.sourceId == offer.contentId &&
                    e.detail == offer.targetInstanceId && e.oldValue == 1 && e.newValue == 2) &&
                after.controllers.Any(c => c.instanceId == offer.targetInstanceId && c.star == 2))
                return "diamond-upgrade";
            if (offer.category == "controller" && string.IsNullOrEmpty(offer.groupId) &&
                ControllerRules.OrdinaryUsed(before.controllers, cfg) == before.controllerSlots &&
                ControllerRules.OrdinaryUsed(before.controllers.Concat(new[] { offer.controller }), cfg) > before.controllerSlots &&
                after.lastEffects.Any(e => e.kind == "ControllersMerged" && e.sourceId == offer.contentId) &&
                after.controllers.Count == before.controllers.Count - 1 &&
                after.controllers.Count(c => c.alive && c.definitionId == offer.contentId && c.star == 2) ==
                    before.controllers.Count(c => c.alive && c.definitionId == offer.contentId && c.star == 2) + 1)
                return "merge-full";
            return "";
        }
    }
}
