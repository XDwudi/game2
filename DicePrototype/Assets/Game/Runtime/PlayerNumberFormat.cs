using System;
using System.Globalization;
using System.Numerics;

namespace DiceCraft
{
    /// <summary>
    /// v1.1 (task W09, text proposal section 3): the single place that turns exact rule numbers into player text.
    /// Ratios show at most two decimals with trailing zeros removed, and "≈" when the decimal is rounded.
    /// Integer parts use thousands separators from four digits. Display only: rule values and saves keep their exact
    /// reduced fractions.
    /// v1.1.6 (W7d, DEV_PLAN Q12, user 2026-12-11): large numbers are written with the Chinese units 亿 (10^8), 万亿 (10^12)
    /// and 亿亿 (10^16): an integer part below <see cref="UnitThreshold"/> is written in full as before ("86,000,000"); from
    /// it on the number takes at most four significant digits with trailing zeros removed and the largest unit it reaches
    /// ("7.4 亿", "19 亿", "4,100 亿", "3.6 万亿"), with "约 " in front when that rounded it ("约 41 亿"). From 10^20 on it
    /// is "约 m×10^n" as before (three significant digits, the exponent as a TextMeshProUGUI superscript). A ratio that is
    /// exact in thousandths but not in hundredths keeps its third decimal ("×1.375", the W7c card-face rule); every other
    /// decimal is the two-decimal text with "≈" as before.
    /// </summary>
    public static class PlayerNumberFormat
    {
        /// <summary>
        /// The default fullDigits: no limit of its own below the unit threshold. (Before Q12 an integer part longer than
        /// this was written "约 m×10^n".) A caller with a narrow box may pass fewer digits: the units then start at
        /// 10^fullDigits when that is lower than the threshold, and may begin with 万 (10^4).
        /// </summary>
        public const int FullDigits = 15;
        /// <summary>Never abbreviate: exact breakdown views, where every digit stays readable and no markup is allowed.</summary>
        public const int Unlimited = int.MaxValue;
        /// <summary>
        /// Q12: the first integer part written with a unit (default 1 亿 = 10^8). CP1 compares this with
        /// <see cref="WanUnitThreshold"/> (from 100 万 with 万: "180 万", "8,600 万"); switching is this one constant.
        /// </summary>
        public const long UnitThreshold = 100_000_000;
        /// <summary>The CP1 alternative threshold: from 1,000,000 the numbers are written with 万.</summary>
        public const long WanUnitThreshold = 1_000_000;
        /// <summary>From 10^ScientificExponent on the text is "约 m×10^n".</summary>
        public const int ScientificExponent = 20;
        /// <summary>The significant digits of a number written with a unit.</summary>
        public const int UnitSignificantDigits = 4;
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
        // 万, 亿, 万亿, 亿亿 from the smallest; 万 is used only when the threshold (or a narrow caller) starts below 1 亿.
        private static readonly string[] UnitNames = { "万", "亿", "万亿", "亿亿" };
        private static readonly BigInteger[] Units = { BigInteger.Pow(10, 4), BigInteger.Pow(10, 8), BigInteger.Pow(10, 12), BigInteger.Pow(10, 16) };
        private static readonly BigInteger ScientificFrom = BigInteger.Pow(10, ScientificExponent);

        public static string Integer(BigInteger value, int fullDigits = FullDigits) => Ratio(value, BigInteger.One, fullDigits);
        /// <summary>
        /// Gold keeps every digit (the V1.1 wallet design, PLAY_ART07_ShopWalletExactDigits…): Q12 names targets, scores, the
        /// score breakdown and the high-score readouts, not gold, which stays far below 1 亿 in play. Coordinator's ruling of
        /// 2026-12-18 on W7d (W7D_NOTES, coordinator review); CP1 may change it.
        /// </summary>
        public static string Gold(long value) => Integer(value, Unlimited);

        /// <summary>numerator/denominator as player text (Q12): see the class summary.</summary>
        public static string Ratio(BigInteger numerator, BigInteger denominator, int fullDigits = FullDigits)
            => Ratio(numerator, denominator, fullDigits, UnitThreshold);

        /// <summary>
        /// The same with an explicit unit threshold (the CP1 sample of the two thresholds, and tests). The units start at
        /// the lower of <paramref name="unitFrom"/> and 10^fullDigits; <see cref="Unlimited"/> writes every digit.
        /// </summary>
        public static string Ratio(BigInteger numerator, BigInteger denominator, int fullDigits, BigInteger unitFrom)
        {
            if (denominator.IsZero) return "—";
            if (denominator.Sign < 0) { numerator = -numerator; denominator = -denominator; }
            bool negative = numerator.Sign < 0;
            var magnitude = BigInteger.Abs(numerator);
            string small = Decimals(magnitude, denominator, negative, out var roundedWhole);
            if (fullDigits == Unlimited) return small;
            var from = fullDigits >= 0 && fullDigits < 40 ? BigInteger.Min(unitFrom, BigInteger.Pow(10, fullDigits)) : unitFrom;
            if (from < Units[0]) from = Units[0];
            if (roundedWhole < from) return small;
            if (magnitude >= ScientificFrom * denominator) return Scientific(magnitude, denominator, negative);
            return WithUnit(magnitude, denominator, negative);
        }

        /// <summary>An exact rule string ("n" or "n/d") as player text; any other value (colour, list) is returned unchanged.</summary>
        public static string Exact(string value, int fullDigits = FullDigits)
            => TryParseExact(value, out var numerator, out var denominator) ? Ratio(numerator, denominator, fullDigits) : value;

        /// <summary>A multiplier with its sign: "×3.9", "×1.375", "≈×0.33", "约 ×42.95 亿". The approximation mark always comes first.</summary>
        public static string Times(BigInteger numerator, BigInteger denominator, int fullDigits = FullDigits)
        {
            string value = Ratio(numerator, denominator, fullDigits);
            if (value.StartsWith("≈", StringComparison.Ordinal)) return "≈×" + value.Substring(1);
            if (value.StartsWith("约 ", StringComparison.Ordinal)) return "约 ×" + value.Substring(2);
            return "×" + value;
        }
        public static string Times(string value, int fullDigits = FullDigits)
            => TryParseExact(value, out var numerator, out var denominator) ? Times(numerator, denominator, fullDigits) : "×" + value;

        /// <summary>A probability: numerator/denominator percent with one decimal and no trailing zero ("16.7%", "0%").</summary>
        public static string Percent(BigInteger numerator, BigInteger denominator)
        {
            if (denominator.IsZero) return "—";
            if (denominator.Sign < 0) { numerator = -numerator; denominator = -denominator; }
            bool negative = numerator.Sign < 0;
            var tenths = BigInteger.DivRem(BigInteger.Abs(numerator) * 10, denominator, out var remainder);
            if (remainder * 2 >= denominator) tenths += 1;
            var whole = BigInteger.DivRem(tenths, 10, out var digit);
            if (tenths.IsZero) negative = false;
            return (negative ? "−" : "") + whole.ToString("N0", Invariant) + (digit.IsZero ? "" : "." + digit.ToString(Invariant)) + "%";
        }

        public static bool TryParseExact(string value, out BigInteger numerator, out BigInteger denominator)
        {
            numerator = BigInteger.Zero; denominator = BigInteger.One;
            if (string.IsNullOrEmpty(value)) return false;
            var parts = value.Split('/');
            if (parts.Length > 2) return false;
            if (!BigInteger.TryParse(parts[0], NumberStyles.AllowLeadingSign, Invariant, out numerator)) return false;
            if (parts.Length == 2 && (!BigInteger.TryParse(parts[1], NumberStyles.None, Invariant, out denominator) || denominator.IsZero)) return false;
            return true;
        }

        private static int Digits(BigInteger value) => value.IsZero ? 1 : BigInteger.Abs(value).ToString(Invariant).Length;

        // Every digit of the integer part: a third decimal when the value is exact in thousandths but not in hundredths,
        // otherwise at most two decimals ("≈" when rounded, half up). roundedWhole is the integer part as written.
        private static string Decimals(BigInteger magnitude, BigInteger denominator, bool negative, out BigInteger roundedWhole)
        {
            var thousandths = BigInteger.DivRem(magnitude * 1000, denominator, out var rest);
            if (rest.IsZero && !(thousandths % 10).IsZero)
            {
                roundedWhole = BigInteger.DivRem(thousandths, 1000, out var fraction);
                return (negative ? "−" : "") + roundedWhole.ToString("N0", Invariant) + "." + ((int)fraction).ToString("000", Invariant);
            }
            var scaled = BigInteger.DivRem(magnitude * 100, denominator, out var remainder);
            bool exact = remainder.IsZero;
            if (remainder * 2 >= denominator) scaled += 1;
            roundedWhole = BigInteger.DivRem(scaled, 100, out var cents);
            if (scaled.IsZero) negative = false;
            string text = roundedWhole.ToString("N0", Invariant);
            if (!cents.IsZero) text += "." + ((int)cents).ToString("00", Invariant).TrimEnd('0');
            return (exact ? "" : "≈") + (negative ? "−" : "") + text;
        }

        // Q12: four significant digits of the largest unit the value reaches, half up; a value that rounds up to 10,000 of a
        // unit moves to the next one (9,999.6 亿 -> 1 万亿; 10,000 亿亿 is 10^20 and goes to the scientific form).
        private static string WithUnit(BigInteger magnitude, BigInteger denominator, bool negative)
        {
            int k = Units.Length - 1;
            while (k > 0 && magnitude < Units[k] * denominator) k--;
            while (true)
            {
                var unit = Units[k] * denominator;
                int integerDigits = Digits(magnitude / unit);
                int decimals = Math.Max(0, UnitSignificantDigits - integerDigits);
                var power = BigInteger.Pow(10, decimals);
                var scaled = BigInteger.DivRem(magnitude * power, unit, out var remainder);
                bool exact = remainder.IsZero;
                if (remainder * 2 >= unit) scaled += 1;
                var whole = BigInteger.DivRem(scaled, power, out var fraction);
                if (whole >= Units[0])
                {
                    if (k == Units.Length - 1) return Scientific(magnitude, denominator, negative);
                    k++; continue;
                }
                string text = whole.ToString("N0", Invariant);
                if (decimals > 0 && !fraction.IsZero) text += "." + fraction.ToString("D" + decimals, Invariant).TrimEnd('0');
                return (exact ? "" : "约 ") + (negative ? "−" : "") + text + " " + UnitNames[k];
            }
        }

        // Three significant digits, rounded half up; the decimal point of the mantissa follows the same trimming rule.
        private static string Scientific(BigInteger magnitude, BigInteger denominator, bool negative)
        {
            int exponent = Digits(magnitude / denominator) - 1;
            if (exponent < 2) exponent = 2;
            var unit = denominator * BigInteger.Pow(10, exponent - 2);
            var hundredths = (magnitude * 2 + unit) / (unit * 2);
            if (hundredths >= 1000) { hundredths /= 10; exponent++; }
            var whole = BigInteger.DivRem(hundredths, 100, out var cents);
            string mantissa = whole.ToString(Invariant) + (cents.IsZero ? "" : "." + ((int)cents).ToString("00", Invariant).TrimEnd('0'));
            return "约 " + (negative ? "−" : "") + mantissa + "×10<sup>" + exponent.ToString(Invariant) + "</sup>";
        }
    }
}
