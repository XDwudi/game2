using System;
using System.Collections.Generic;
using System.Linq;

namespace DiceCraft.Core
{
    // V1.1.8 (DEV_PLAN A2, A5): the selected dice stand in the submission tray before they are locked. The session answers
    // what that hand would be; nothing here is a command, a random draw or a change of the committed state.
    public sealed partial class GameSession
    {
        /// <summary>Free places of the submission tray: how many of the selected dice a lock would take now.</summary>
        private int FreePlaces118 => Math.Max(0, state.stage.capacity - state.hand.orderedLockedIds.Count);

        /// <summary>
        /// Replaces the whole selection, in tray order. False, with the selection as it was, when a die cannot be selected
        /// (the same conditions as <see cref="TogglePending"/>) or is named twice.
        /// </summary>
        public bool SelectPending(IReadOnlyList<string> orderedDieIds)
        {
            lock (gate)
            {
                if (orderedDieIds == null || busy || pendingSaveState != null || state == null || state.phase != "Selecting") return false;
                if (orderedDieIds.Distinct(StringComparer.Ordinal).Count() != orderedDieIds.Count) return false;
                foreach (string id in orderedDieIds)
                {
                    var result = state.hand.currentResults.FirstOrDefault(x => x.dieId == id);
                    if (result == null || !result.hasRolled || result.isLocked) return false;
                }
                pending.Clear(); pending.AddRange(orderedDieIds);
                return true;
            }
        }

        /// <summary>
        /// The submission as it would be frozen if the selected dice were locked now (those that find a place, in order).
        /// With nothing selected this is <see cref="PreviewSnapshot"/>.
        /// </summary>
        public SubmissionSnapshot PreviewSelectionSnapshot()
        {
            lock (gate)
            {
                if (state == null || state.hand == null || state.phase != "Selecting") return null;
                var chosen = pending.Take(FreePlaces118).ToArray();
                if (chosen.Length == 0) return PreviewSnapshot();
                // Freezing only reads the state and copies what it keeps, so the order is lent to it and put back at once.
                var locked = state.hand.orderedLockedIds;
                state.hand.orderedLockedIds = locked.Concat(chosen).ToList();
                try { return FreezeSubmission(state); }
                finally { state.hand.orderedLockedIds = locked; }
            }
        }

        /// <summary>The expected score of <see cref="PreviewSelectionSnapshot"/>: the range the same dice show once they are locked.</summary>
        public ScorePreview PreviewSelectionRange()
        {
            lock (gate)
            {
                var snapshot = PreviewSelectionSnapshot();
                if (snapshot == null) return null;
                ApplyPreviewOverrides(snapshot, state);
                return ScoreCalculator.Preview(snapshot, cfg);
            }
        }
    }
}
