using System.Text.RegularExpressions;
using TMPro;

namespace DiceCraft
{
    // v1.1.6 work package W7d (DEV_PLAN Q12, E08): the exact views (score drawer, step-by-step details) keep every digit of a
    // number while each number fits its box on one line; a box in which one does not takes the Q12 text instead. Both texts
    // come from PlayerNumberFormat (the exact one with PlayerNumberFormat.Unlimited); no screen writes a unit itself.
    public sealed partial class GameApp
    {
        // A number as PlayerNumberFormat writes it with every digit: an optional mark and sign, digits, separators, decimals.
        private static readonly Regex ExactNumber116 = new Regex(@"[≈−+]?[0-9][0-9,.]*", RegexOptions.CultureInvariant);

        /// <summary>Whether every number in the label's text fits the label's width on one line at its font.</summary>
        private static bool NumbersFit116(TextMeshProUGUI label)
        {
            float width = label.rectTransform.rect.width;
            if (width <= 0 || string.IsNullOrEmpty(label.text)) return true;
            foreach (Match number in ExactNumber116.Matches(label.text))
                if (label.GetPreferredValues(number.Value, float.PositiveInfinity, float.PositiveInfinity).x > width + .5f) return false;
            return true;
        }

        /// <summary>Puts the Q12 text in the label when its exact text has a number wider than the label.</summary>
        private static void FitExact116(TextMeshProUGUI label, string compact)
        {
            if (label != null && compact != null && !NumbersFit116(label)) label.text = compact;
        }
    }
}
