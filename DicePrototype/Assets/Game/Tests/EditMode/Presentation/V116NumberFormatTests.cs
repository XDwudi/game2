using System.Numerics;
using NUnit.Framework;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// v1.1.6 work package W7d (docs/specs/v116/briefs/W7D_NEWRUN_NUMBERS_DEBUG.md; acceptance W7D-4, DEV_PLAN Q12 and E08):
    /// the one entry that writes numbers as player text. Below 100 万 every digit as before; from 100 万 four significant digits
    /// with 万 / 亿 / 万亿 / 亿亿 and "约" when that rounded; from 10^20 "约 m×10^n"; a ratio exact in thousandths and not in
    /// hundredths keeps its third decimal. The expected texts are written out by hand: 9, 13, 17 and 21 digits, exact and
    /// rounded, negatives, the carry into the next unit, multipliers, narrow callers, the exact views and the CP1 threshold
    /// from 100 万. Pure logic; runs in the .NET presentation host as well.
    /// </summary>
    public sealed class V116NumberFormatTests
    {
        private static BigInteger N(string digits) => BigInteger.Parse(digits);
        private static string I(string digits) => PlayerNumberFormat.Integer(N(digits));

        [Test] public void W7D_4_BelowOneMillionEveryDigitIsWrittenAsBefore()
        {
            Assert.That(I("0"), Is.EqualTo("0"));
            Assert.That(I("999"), Is.EqualTo("999"));
            Assert.That(I("1000"), Is.EqualTo("1,000"));
            Assert.That(I("999999"), Is.EqualTo("999,999"), "the last number written in full");
            Assert.That(I("86000000"), Is.EqualTo("8,600 万"), "stage 24 of the first tier");
            Assert.That(I("99999999"), Is.EqualTo("约 1 亿"), "four significant digits carry into 亿");
            Assert.That(PlayerNumberFormat.Gold(1000010), Is.EqualTo("1,000,010"));
            Assert.That(PlayerNumberFormat.Gold(99999999), Is.EqualTo("99,999,999"));
            Assert.That(PlayerNumberFormat.Ratio(38961, 10), Is.EqualTo("3,896.1"));
            Assert.That(PlayerNumberFormat.Ratio(1, 3), Is.EqualTo("≈0.33"));
            Assert.That(PlayerNumberFormat.Ratio(243, 32), Is.EqualTo("≈7.59"), "7.59375 is not exact in thousandths");
        }

        [Test] public void W7D_4_NineDigitsTakeYi()
        {
            Assert.That(I("100000000"), Is.EqualTo("1 亿"));
            Assert.That(I("140000000"), Is.EqualTo("1.4 亿"));
            Assert.That(I("740000000"), Is.EqualTo("7.4 亿"));
            Assert.That(I("123400000"), Is.EqualTo("1.234 亿"), "four significant digits, exact");
            Assert.That(I("123456789"), Is.EqualTo("约 1.235 亿"), "rounded half up, marked 约");
            Assert.That(I("123440000"), Is.EqualTo("约 1.234 亿"));
            Assert.That(I("999999999"), Is.EqualTo("约 10 亿"), "rounds to 10.00 亿, trailing zeros removed");
            // Ten to twelve digits stay with 亿 up to 9,999 亿.
            Assert.That(I("1900000000"), Is.EqualTo("19 亿"));
            Assert.That(I("1800000000"), Is.EqualTo("18 亿"), "stage 24 of the fifth tier");
            Assert.That(I("4104000000"), Is.EqualTo("41.04 亿"));
            Assert.That(I("4100123456"), Is.EqualTo("约 41 亿"));
            Assert.That(I("410000000000"), Is.EqualTo("4,100 亿"));
            Assert.That(I("999940000000"), Is.EqualTo("约 9,999 亿"));
            Assert.That(I("999950000000"), Is.EqualTo("约 1 万亿"), "9,999.5 亿 rounds up to 10,000 亿: the next unit");
        }

        [Test] public void W7D_4_ThirteenDigitsTakeWanYi()
        {
            Assert.That(I("1000000000000"), Is.EqualTo("1 万亿"));
            Assert.That(I("3600000000000"), Is.EqualTo("3.6 万亿"));
            Assert.That(I("1234567890123"), Is.EqualTo("约 1.235 万亿"));
            Assert.That(I("1000000000000000"), Is.EqualTo("1,000 万亿"));
            Assert.That(I("999999999999999"), Is.EqualTo("约 1,000 万亿"), "was 999,999,999,999,999 (15 digits in full)");
        }

        [Test] public void W7D_4_SeventeenDigitsTakeYiYi()
        {
            Assert.That(I("10000000000000000"), Is.EqualTo("1 亿亿"));
            Assert.That(I("12345678901234567"), Is.EqualTo("约 1.235 亿亿"));
            Assert.That(I("25000000000000000000"), Is.EqualTo("2,500 亿亿"));
            Assert.That(I("12345678901234567890"), Is.EqualTo("约 1,235 亿亿"), "was 约 1.23×10^19");
            Assert.That(I("99999999999999999999"), Is.EqualTo("约 1×10<sup>20</sup>"), "9,999.99… 亿亿 rounds up to 10^20: the scientific form");
        }

        [Test] public void W7D_4_TwentyOneDigitsTakeTheScientificForm()
        {
            Assert.That(I("100000000000000000000"), Is.EqualTo("约 1×10<sup>20</sup>"));
            Assert.That(I("123456789012345678901"), Is.EqualTo("约 1.23×10<sup>20</sup>"));
            Assert.That(I("4560000000000000000000000"), Is.EqualTo("约 4.56×10<sup>24</sup>"));
        }

        [Test] public void W7D_4_NegativesKeepTheMarkFirst()
        {
            Assert.That(I("-86000000"), Is.EqualTo("−8,600 万"));
            Assert.That(I("-4100000000"), Is.EqualTo("−41 亿"));
            Assert.That(I("-4100123456"), Is.EqualTo("约 −41 亿"));
            Assert.That(I("-123456789012345678901"), Is.EqualTo("约 −1.23×10<sup>20</sup>"));
            Assert.That(PlayerNumberFormat.Ratio(-1, 2), Is.EqualTo("−0.5"));
            Assert.That(PlayerNumberFormat.Ratio(-11, 8), Is.EqualTo("−1.375"));
        }

        [Test] public void W7D_4_FractionsAboveOneYiAreRoundedLikeIntegers()
        {
            Assert.That(PlayerNumberFormat.Ratio(N("1234567891"), 10), Is.EqualTo("约 1.235 亿"));
            Assert.That(PlayerNumberFormat.Ratio(N("200000001"), 2), Is.EqualTo("约 1 亿"), "100,000,000.5 is not 1 亿 exactly");
            Assert.That(PlayerNumberFormat.Ratio(N("2800000000"), 2), Is.EqualTo("14 亿"), "a fraction that reduces to an exact number");
            Assert.That(PlayerNumberFormat.Ratio(N("999999999999"), 10000), Is.EqualTo("约 1 亿"), "99,999,999.9999 rounds to 100,000,000.00: written with the unit");
            Assert.That(PlayerNumberFormat.Exact("1800000000"), Is.EqualTo("18 亿"));
            Assert.That(PlayerNumberFormat.Exact("38961/10"), Is.EqualTo("3,896.1"));
            Assert.That(PlayerNumberFormat.Exact("red"), Is.EqualTo("red"));
        }

        [Test] public void W7D_4_MultipliersWriteAThirdDecimalOnlyWhenItIsExact()
        {
            Assert.That(PlayerNumberFormat.Times(11, 8), Is.EqualTo("×1.375"));
            Assert.That(PlayerNumberFormat.Times(9, 8), Is.EqualTo("×1.125"));
            Assert.That(PlayerNumberFormat.Times(1375, 1000), Is.EqualTo("×1.375"));
            Assert.That(PlayerNumberFormat.Times(13751, 10000), Is.EqualTo("≈×1.38"), "four decimals: the two-decimal rounding");
            Assert.That(PlayerNumberFormat.Times(3, 2), Is.EqualTo("×1.5"));
            Assert.That(PlayerNumberFormat.Times(1, 3), Is.EqualTo("≈×0.33"));
            Assert.That(PlayerNumberFormat.Times("39/10"), Is.EqualTo("×3.9"));
            Assert.That(PlayerNumberFormat.Times(N("1800000000"), 1), Is.EqualTo("×18 亿"));
            Assert.That(PlayerNumberFormat.Times(N("4294967296"), 1), Is.EqualTo("约 ×42.95 亿"));
            // The card-face rule of W7c is the same entry.
            Assert.That(CardFaceView116.Times(11, 8), Is.EqualTo(PlayerNumberFormat.Times(11, 8)));
            Assert.That(CardFaceView116.Decimal3(12167, 1000), Is.EqualTo("12.167"));
        }

        [Test] public void W7D_4_ANarrowCallerStartsTheUnitsAtItsDigits()
        {
            // A six-digit chip: units from 10^6, so 万 below 1 亿.
            Assert.That(PlayerNumberFormat.Integer(999999, 6), Is.EqualTo("999,999"));
            Assert.That(PlayerNumberFormat.Integer(1800000, 6), Is.EqualTo("180 万"));
            Assert.That(PlayerNumberFormat.Integer(1234567, 6), Is.EqualTo("约 123.5 万"));
            Assert.That(PlayerNumberFormat.Times(N("4294967296"), 1, 6), Is.EqualTo("约 ×42.95 亿"), "was 约 ×4.29×10^9");
            // Nine digits: the default threshold comes first.
            Assert.That(PlayerNumberFormat.Integer(N("123456789"), 9), Is.EqualTo("约 1.235 亿"));
            Assert.That(PlayerNumberFormat.Integer(N("99999999"), 9), Is.EqualTo("约 1 亿"));
        }

        [Test] public void W7D_4_ExactViewsKeepEveryDigit()
        {
            Assert.That(PlayerNumberFormat.Integer(N("12345678901234567890"), PlayerNumberFormat.Unlimited), Is.EqualTo("12,345,678,901,234,567,890"));
            Assert.That(PlayerNumberFormat.Integer(N("1800000000"), PlayerNumberFormat.Unlimited), Is.EqualTo("1,800,000,000"));
            Assert.That(PlayerNumberFormat.Ratio(11, 8, PlayerNumberFormat.Unlimited), Is.EqualTo("1.375"));
            Assert.That(PlayerNumberFormat.Ratio(N("10000000000"), 3, PlayerNumberFormat.Unlimited), Is.EqualTo("≈3,333,333,333.33"));
        }

        /// <summary>CP1 K1 selected the threshold from 100 万; the original threshold remains an explicit comparison.</summary>
        [Test] public void W7D_4_TheCp1ThresholdFromOneMillionUsesWan()
        {
            string W(string digits) => PlayerNumberFormat.Ratio(N(digits), 1, PlayerNumberFormat.FullDigits, 1000000);
            Assert.That(W("999999"), Is.EqualTo("999,999"));
            Assert.That(W("1000000"), Is.EqualTo("100 万"));
            Assert.That(W("1800000"), Is.EqualTo("180 万"));
            Assert.That(W("86000000"), Is.EqualTo("8,600 万"));
            Assert.That(W("12345678"), Is.EqualTo("约 1,235 万"));
            Assert.That(W("140000000"), Is.EqualTo("1.4 亿"));
            Assert.That(W("4100123456"), Is.EqualTo("约 41 亿"));
            Assert.That(PlayerNumberFormat.UnitThreshold, Is.EqualTo(1000000L));
            Assert.That(PlayerNumberFormat.Integer(1800000), Is.EqualTo("180 万"));
            Assert.That(PlayerNumberFormat.Ratio(1800000, 1, PlayerNumberFormat.FullDigits, 100000000), Is.EqualTo("1,800,000"));
            Assert.That(PlayerNumberFormat.Ratio(N("999999996"), 1000), Is.EqualTo("999,999.996"), "thousandths stay exact");
            Assert.That(PlayerNumberFormat.Ratio(N("9999999999"), 10000), Is.EqualTo("约 100 万"));
            Assert.That(I("99994999"), Is.EqualTo("约 9,999 万"));
            Assert.That(I("99995000"), Is.EqualTo("约 1 亿"));
        }
    }
}
