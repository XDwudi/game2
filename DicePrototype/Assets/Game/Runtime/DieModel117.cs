using UnityEngine;

namespace DiceCraft
{
    /// <summary>
    /// V1.1.7 (A2): the imported eight-sided die (Assets/Art/Art117/Dice): its blank body and one mesh per numeral. The asset is
    /// made by Art07AssetLibrary.ImportEightSidedDie117 and ships through its Resources folder.
    /// </summary>
    public sealed class DieModel117 : ScriptableObject
    {
        public const string ResourceName = "DieModel117_d8";
        public Mesh body;
        /// <summary>numerals[n - 1] is the numeral n, its origin at the middle of the face.</summary>
        public Mesh[] numerals;

        /// <summary>
        /// Turns an imported numeral into the frame of a face (+Z out of the die, +Y to the top of the numeral). Measured on
        /// the numerals 2 and 3 (A2_NOTES 3): they come in upright and not mirrored, with their front to -Z, so half a turn
        /// around their upright axis does it.
        /// </summary>
        public static readonly Quaternion NumeralTurn = new Quaternion(0, 1, 0, 0);

        private static DieModel117 eight;
        public static DieModel117 Eight
        {
            get
            {
                if (eight == null) eight = Resources.Load<DieModel117>(ResourceName);
                if (eight == null) throw new MissingReferenceException("The eight-sided die model is missing: " + ResourceName);
                return eight;
            }
        }
    }
}
