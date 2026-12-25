using System;
using System.Linq;

namespace DiceCraft.Core
{
    /// <summary>v1.1.7 (docs/specs/v117/RULES_DELTA.md 2.1): six-sided and eight-sided dice side by side. The kind of a die is
    /// read from its face ids and stored nowhere; every rule that asks "how high can this die show" asks here.</summary>
    public sealed partial class GameConfig
    {
        public const string SixSidedKindId = "d6", EightSidedKindId = "d8";
        /// <summary>A die kind by id.</summary>
        public DieKindDefinition DieKind(string id) => Required(dieKinds, k => k.id, id);
        /// <summary>The highest pip any kind of die can show (8): the bound of a value that belongs to no single die.</summary>
        public int HighestPip => dieKinds.Max(k => k.maxPip);

        /// <summary>The kind a face id belongs to (F01-F06: d6, E01-E08: d8). Unknown ids are refused.</summary>
        public DieKindDefinition KindOfFace(string faceId)
        {
            if (dieKinds == null) throw new InvalidOperationException("Configuration is not loaded.");
            foreach (var kind in dieKinds) if (FaceNumber(kind, faceId) > 0) return kind;
            throw new ArgumentException("Unknown face ID: " + faceId);
        }

        /// <summary>The kind of a die: its faces are exactly the ids of one kind, in any order; anything else is refused.</summary>
        public DieKindDefinition KindOf(FaceState[] faces)
        {
            Check(faces != null && faces.Length > 0 && faces.All(f => f != null), "Missing/wrong entry count.");
            DieKindDefinition kind = null;
            foreach (var k in dieKinds) if (FaceNumber(k, faces[0].faceId) > 0) kind = k;
            Check(kind != null, "Missing, duplicate or unknown ID.");
            Check(faces.Length == kind.faceCount, "Missing/wrong entry count.");
            int seen = 0;
            foreach (var f in faces)
            {
                int number = FaceNumber(kind, f.faceId);
                Check(number > 0 && (seen & (1 << number)) == 0, "Missing, duplicate or unknown ID.");
                seen |= 1 << number;
            }
            return kind;
        }

        /// <summary>The highest pip a face of this die may carry (2.2-a): 6 or 8.</summary>
        public int MaxPip(DieInstance die)
        {
            if (die == null) throw new ArgumentNullException(nameof(die));
            return KindOf(die.faces).maxPip;
        }

        /// <summary>The highest pip of the die a frozen face belongs to. A frozen pool die written by hand without a face id
        /// reads as six-sided, which is what every such snapshot meant before p1.1.7.</summary>
        public int MaxPipOfFace(string faceId) => string.IsNullOrEmpty(faceId) ? maxPipValue : KindOfFace(faceId).maxPip;

        /// <summary>The opposite face (2.1-b): face k lies opposite face n + 1 - k of a die with n faces, whatever they show.</summary>
        public string Opposite(string faceId)
        {
            var kind = KindOfFace(faceId);
            return kind.FaceId(kind.faceCount + 1 - FaceNumber(kind, faceId));
        }

        /// <summary>How many of the other faces a C119 source rewrites on a die with `faceCount` faces. The parameter counts faces
        /// of a six-sided die: one star writes 2, on either kind; the diamond's 5 is every other face of a d6 and means
        /// "every other face", so on a d8 it is 7 (coordinator's decision of 2026-12-24, RULES_DELTA 2.2-d).</summary>
        public int OtherFacesRewritten(int facesPerDie, int faceCount) => facesPerDie >= DieKind(SixSidedKindId).faceCount - 1 ? faceCount - 1 : facesPerDie;

        /// <summary>1..faceCount for an id of this kind, 0 for anything else.</summary>
        internal static int FaceNumber(DieKindDefinition kind, string faceId)
        {
            if (faceId == null || faceId.Length != 3 || faceId[0] != kind.faceIdPrefix[0] || faceId[1] != '0') return 0;
            int number = faceId[2] - '0';
            return number >= 1 && number <= kind.faceCount ? number : 0;
        }
    }
}
