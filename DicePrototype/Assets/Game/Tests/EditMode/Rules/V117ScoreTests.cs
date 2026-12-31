using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 2.4, 3, acceptance 9.1): scored hands with eight-sided dice and with a trait.
    /// Every score is worked out by hand from the rule text; the arithmetic stands beside the row, as
    /// floor(base x (hand + colour + adds to the hand) x red group x (1 + bonuses) x factors). All levels are 0: scatter x1,
    /// pair x2.5, two pair x4, trips x5, full house x6, three pair x7, quads x8, straight x10, five of a kind x12, four pair
    /// x14; all blue adds 1 and all red 1.5 to the hand; a red group of 3, 4, 5 is x2, x3, x4.5. The independent reference
    /// (written by someone else from the rule text alone) is compared through V117ReferenceTests and the host's --score.
    /// </summary>
    public sealed class V117ScoreTests
    {
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = V117Hand.ReadConfig(); }

        private sealed class Row
        {
            public string name, dice, cards = "", pool = "", boss, trait; public long growth; public string score; public int permanent = 8;
            /// <summary>Whether the trait took part (rows with a trait).</summary>
            public bool triggered;
        }
        private static Row R(string name, string dice, string cards, string score, string pool = "", string boss = null) => new Row { name = name, dice = dice, cards = cards, score = score, pool = pool, boss = boss };

        /// <summary>2.4: the table, row by row: with a 7 and with an 8 at least once each, triggered and not.</summary>
        private static readonly Row[] Table =
        {
            // C12: 7 counts as 8, 8 stays.
            R("C12-7", "E7b E2r", "C12", "10"),                          // 8 + 2
            R("C12-7-and-8", "E7b E8r", "C12", "40"),                    // 8, 8: a pair, 16 x 2.5
            R("C12-8", "E8b E2r", "C12", "10"),                          // unchanged
            // C13, C14: 7 is odd, 8 is not.
            R("C13-7-and-8", "E7b E8r", "C13", "23"),                    // (7 + 8) + 8
            R("C13-two-7", "E7b E7r", "C13", "75"),                      // 30 x 2.5
            R("C14-7", "E7b E3r", "C14", "50"),                          // 10 x (1 + 4)
            R("C14-8", "E7b E8r", "C14", "15"),                          // an 8: not all odd
            // C144, B13: 8 is even, 7 is odd.
            R("C144-8", "E8b E2r", "C144", "50"),                        // 10 x (1 + 4)
            R("C144-7", "E7b E8r", "C144", "15"),
            R("B13-7-and-8", "E7b E8r", "", "8", "", "B13"),             // the 7 is sealed
            R("B13-7-1-8", "E7b E1r E8b", "", "8", "", "B13"),
            // C34 (+5 each) and B16 (sealed): 4 and above, so 7 and 8 too.
            R("C34-7-and-8", "E7b E8r", "C34", "25"),                    // 15 + 2 x 5
            R("C34-8-and-3", "E8b E3r", "C34", "16"),                    // 11 + 5
            R("B16-7", "E7b E3r", "", "3", "", "B16"),
            R("B16-8", "E8b E2r", "", "2", "", "B16"),
            // C17, C35, C66: 1, 2, 3 only.
            R("C17-7-and-8", "E7b E8r", "C17", "15"),
            R("C17-7-and-3", "E7b E3r", "C17", "19"),                    // 10 + 9
            R("C35-7-and-8", "E7b E8r", "C35", "15"),
            R("C35-8-and-1", "E8b E1r", "C35", "14"),                    // 9 + 5
            R("C66-7-and-8", "E7b E8r", "C66", "15"),
            R("C66-8-and-3", "E8b E3r", "C66", "14"),                    // 8 + 3 x 2
            // C67: 2, 4, 6 only; an 8 is not one of them.
            R("C67-7-and-8", "E8b E7r", "C67", "15"),
            R("C67-8-and-6", "E8b E6r", "C67", "20"),                    // 8 + 6 x 2
            // C20: only a last 6. C71: only a 6 in the pool.
            R("C20-last-8", "E6b E8r", "C20", "14"),
            R("C20-last-7", "E6b E7r", "C20", "13"),
            R("C20-last-6", "E8b E6r", "C20", "80"),                     // 8 + (6 + 30) x 2
            R("C71-pool-7-and-8", "E1r E2b", "C71", "3", "E7b E8r"),
            R("C71-pool-6-and-8", "E1r E2b", "C71", "4", "E6b E8r"),     // 3 x 1.5
            // C49: only 5.
            R("C49-7-and-8", "E7b E8r", "C49", "7"),                     // no 5: 15 x 0.5
            R("C49-5-and-8", "E5b E8r", "C49", "45"),                    // (13 + 5) x (1 + 1.5): the 5 scores again (v1.2 3.2; T-212)
            // C155: only 4s and 1s.
            R("C155-three-4-and-8", "E4r E4b E4b E8b", "C155", "100"),   // 20 x 5
            R("C155-four-4-and-7", "E4r E4b E4b E4b E7b", "C155", "368"), // 23 x 8 x 2
            R("C155-four-4-and-8", "E4r E4b E4b E4b E8b", "C155", "384"), // 24 x 8 x 2
            // C80: two dice that add up to 7; a 7 or an 8 has no partner.
            R("C80-7-and-8", "E7b E8r", "C80", "15"),
            R("C80-7-8-and-1-6", "E1b E6r E7b E8b", "C80", "59"),        // (1 + 6) x 2 + 15 + 30
            // C24: only a red 1 reads as a red 4 (+10); a red 7 stays a 7.
            R("C24-red-7", "E1r E4r E4r E7r", "C24", "208"),             // (16 + 10) x (2.5 + 1.5) x 2: three red 4s
            R("C24-blue-8", "E1r E4r E4r E8b", "C24", "135"),            // (17 + 10) x 2.5 x 2
            // C92, C93: every side of the die.
            R("C92-7", "E7b* E8r", "C92", "52"),                         // (7 + 15) x 2 + 8
            R("C92-8", "E8r* E7b", "C92", "53"),                         // (8 + 15) x 2 + 7
            R("C92-standard", "E7b E8r", "C92", "15"),
            R("C93-8", "E8r= E7b", "C93", "31"),                         // 8 x 3 + 7
            R("C93-7", "E7b= E8r", "C93", "29"),                         // 7 x 3 + 8
            R("C93-standard", "E7b E8r", "C93", "15"),
            // Straights with C142 (x2, its dice twice) and C159 (x1.5, +2 per pip beyond five): five to eight in a row.
            R("run-5-4to8-C142", "E4b E5r E6b E7b E8b", "C142", "1200"), // 60 x 10 x 2
            R("run-5-4to8-C159", "E4b E5r E6b E7b E8b", "C159", "450"),  // 30 x 10 x 1.5
            R("run-5-4to8", "E4b E5r E6b E7b E8b", "C142 C159", "1800"), // 60 x 10 x 2 x 1.5
            R("run-5-1to5", "E1r E2b E3b E4b E5b", "C142 C159", "900"),  // 30 x 10 x 3
            R("run-6-3to8", "E3b E4r E5b E6b E7b E8b", "C142 C159", "9240"),       // 33 x 4 x 10 x 2 x 3.5: C142 scores six in a row three more times (v1.2 2-a; T-213)
            R("run-6-2to7", "E7b E2r E5b E3b E6b E4b", "C142 C159", "7560"),       // 27 x 4 x 10 x 2 x 3.5
            R("run-7-2to8", "E2r E3b E4b E5b E6b E7b E8b", "C142 C159", "23100"),  // 35 x 6 x 10 x 2 x 5.5
            R("run-7-1to7", "E1r E2b E3b E4b E5b E6b E7b", "C142 C159", "18480"),  // 28 x 6 x 10 x 2 x 5.5
            R("run-8", "E1r E2b E3b E4b E5b E6b E7b E8b", "C142 C159", "43200"),   // 36 x 8 x 10 x 2 x 7.5
            R("run-8-mixed-kinds", "E8b F1r E7b F2b F6b F3b F5b F4b", "C142 C159", "43200"),
            R("run-4-is-none", "E5b E6r E7b E8b", "C142 C159", "26"),    // four in a row: scatter
            // Cards that read the pip as it is: B05, C108, C72, C33.
            R("B05-8", "E7b E8r", "", "7", "", "B05"),                   // the highest is sealed
            R("B05-two-8", "E8b E7r E8r", "", "37", "", "B05"),          // the left 8 is sealed: 15 x 2.5
            R("C108-7", "E7b E8r", "C108", "29"),                        // 15 + 7 x 2 (v12 3.1; T-234)
            R("C108-8", "E8b E7r", "C108", "31"),                        // 15 + 8 x 2
            R("C72-7-and-8", "E1r E2b", "C72", "48", "E7b E8r"),         // 3 + 15 x 3
            R("C72-8", "E1r E2b", "C72", "27", "E8b"),                   // 3 + 8 x 3
            R("C33-7", "E7b E4r", "C33", "33"),                          // 7 - 4 = 3: 11 x 3
            R("C33-8", "E8b E5r", "C33", "39"),                          // 13 x 3
            R("C33-8-and-6", "E8b E6r", "C33", "14"),
            // C94: the printed pip of the opposite side (E3 - E6, E7 - E2, E8 - E1).
            R("C94", "E3b E7r", "C94", "18"),                            // (3 + 6) + (7 + 2)
            R("C94-8", "E8b E2r", "C94", "18"),                          // (8 + 1) + (2 + 7)
            // C137 is read from the card's state: see the test below.
            // 2.4-c: red 7s are a group of their own.
            R("red-7", "E7r E7r E7r E8b", "", "290"),                    // 29 x 5 x 2
            R("red-7-and-8-apart", "E7r E7r E8r E8b", "", "120"),        // 30 x 4: the largest red group is 2
            R("red-8", "E8r E8r E8r E7b", "", "310"),                    // 31 x 5 x 2
            // 2.4-a, B40: 9 - x on an eight-sided die, 7 - x on a six-sided one, submitted and in the pool.
            R("B40-1-and-7", "E1b E7r", "", "10", "", "B40"),            // 8 + 2
            R("B40-pool-C72", "E8r E2b", "C72", "17", "E7b E8b", "B40"), // 1 + 7 + (2 + 1) x 3
            R("B40-C34", "E1b E8r", "C34", "14", "", "B40"),             // 8 + 1, the 8 gets +5
            R("B40-C94-reads-the-printed-pip", "E1b F1r", "C94", "28", "", "B40"), // (8 + 8) + (6 + 6)
        };

        /// <summary>9.1: hands of both kinds of dice.</summary>
        private static readonly Row[] Mixed =
        {
            R("scatter", "F6b E8r", "", "14"),
            R("pair", "F6b E6r", "", "30"),                              // 12 x 2.5
            R("trips", "F1b E1r F1b", "", "15"),
            R("two-pair", "F2b E2r F3b E3b", "", "40"),
            R("full-house", "F2b E2r F3b E3b E3b", "", "78"),            // 13 x 6
            R("quads", "F5b E5r E5b F5b", "", "160"),
            R("five-kind", "F5b E5r F5b E5b E5b", "", "300"),
            R("straight-4to8", "F4b F5b E6r E7b E8b", "", "300"),
            R("straight-1to5", "F1b F2r F3b F4b E5b", "", "150"),
            R("straight-any-order", "E8b F4r E7b F5b F6b", "", "300"),
            R("two-red-4", "F4r E4r F4b", "", "60"),                     // 12 x 5, a red group of 2 is x1
            R("three-red-4", "F4r E4r E4r", "", "156"),                  // 12 x (5 + 1.5) x 2
            R("three-red-6-and-a-red-7", "F6r E6r E6r E7r", "", "325"),  // 25 x (5 + 1.5) x 2
            R("all-blue", "F6b E8b", "", "28"),                          // 14 x (1 + 1)
            R("all-blue-four", "F5b E6b E7b E8b", "", "52"),
            R("C29-run-of-four", "F5b F6r E7b E8b", "C29", "260"),
            R("C12", "F5r E7b", "C12", "14"),                            // 6 + 8
            R("C13", "F5r E7b", "C13", "28"),
            R("C14", "F5r E7b", "C14", "60"),                            // 12 x 5
            R("C144", "F6r E8b", "C144", "70"),
            R("C34", "F4r E8b", "C34", "22"),
            R("C67", "F6r E8b E4b", "C67", "28"),                        // 12 + 8 + 8
            R("C20", "E8r F6b", "C20", "80"),
            R("C49", "E5r F5b", "C49", "200"),                           // 20 x 2.5 x (1 + 3): both 5s score again (T-212)
            R("C80-across-kinds", "F6r E1b E8b", "C80", "52"),           // 7 x 2 + 8 + 30
            R("C80-two-pairs", "F3r E4b F2b E5b", "C80", "88"),          // 14 x 2 + 60
            R("C06", "F6r E7b E8b", "C06", "39"),                        // 21 + 3 x 6
            R("B05", "F6b E8r", "", "6", "", "B05"),
            R("B13", "F5b E7r E8b", "", "8", "", "B13"),
            R("B16", "F3b E4r E8b", "", "3", "", "B16"),
            R("B40-scatter", "F2b E2r", "", "12", "", "B40"),            // 5 + 7
            R("B40-pair", "F3b E5r", "", "20", "", "B40"),               // 4, 4: 8 x 2.5
            R("B40-same-side", "F1b E1r", "", "14", "", "B40"),          // 6 + 8
            R("B40-ones", "F6b E8r", "", "5", "", "B40"),                // 1, 1: 2 x 2.5
            R("B40-pool", "F1b E2r", "C72", "31", "F6r E8b E5b", "B40"), // 6 + 7 + (1 + 1 + 4) x 3
            R("B40-pool-C71", "F1b E2r", "C71", "29", "F1r E3b E1b", "B40"), // the F1 and the E3 read 6, the E1 reads 8: 13 x 1.5 x 1.5
            R("C33", "E8b F5r", "C33", "39"),
            R("C108", "E8b F1r", "C108", "25"),                          // 9 + 16
            R("C94", "F3b E8r", "C94", "16"),                            // (3 + 4) + (8 + 1)
            R("C92-one-of-each", "F6r* E7b*", "C92", "86"),              // (6 + 15) x 2 + (7 + 15) x 2
            R("glass-and-gold", "E8b! F6r$", "", "45"),                  // (8 x 3 + 6) x (1 + 0.5)
        };

        private static Row T(string set, string name, string dice, string score, bool triggered, string cards = "", string boss = null, long growth = 0, int permanent = 8)
            => new Row { name = set + "-" + name, trait = set, dice = dice, cards = cards, score = score, triggered = triggered, boss = boss, growth = growth, permanent = permanent };
        /// <summary>3, 9.1: every trait triggered and not (at least three of each), next to cards of its family, and under the
        /// bosses that halve growth (B35), hand multipliers of cards (B29).</summary>
        private static readonly Row[] Traits =
        {
            // C25: every red die is one group, whatever its pip.
            T("C25", "three-reds", "F1r F2r F4r", "35", true),           // 7 x (1 + 1.5) x 2
            T("C25", "three-reds-and-a-blue", "F1r F2r F4r F5b", "24", true), // 12 x 2
            T("C25", "four-reds", "F1r F1r F2r F4r F5b", "97", true),    // 13 x 2.5 x 3
            T("C25", "red-7-and-8", "E7r E8r F1r F5b", "42", true),      // 21 x 2
            T("C25", "no-red", "F5b F6b", "22", false),                  // 11 x (1 + 1)
            T("C25", "no-red-pair", "F5b F5b", "35", false),             // 10 x (2.5 + 1)
            T("C25", "no-red-one", "E8b", "16", false),
            T("C25", "with-C146", "F1r F2r F4r F5b", "36", true, "C146"), // one more in the group: 12 x 3
            // C103: at most five, four, three permanent dice.
            T("C103", "three", "F2b F3r", "25", true, permanent: 3),
            T("C103", "four", "F2b F3r", "15", true, permanent: 4),
            T("C103", "five", "F2b F3r", "7", true, permanent: 5),       // 5 x 1.5
            T("C103", "six", "F2b F3r", "5", false, permanent: 6),
            T("C103", "seven", "F2b F3r", "5", false, permanent: 7),
            T("C103", "eight", "F2b F3r", "5", false),
            T("C103", "with-C157", "F2b F3r", "100", true, "C157", permanent: 3), // 5 x 5 x (2 + 2)
            // C83: a straight adds 20 to the hand.
            T("C83", "1to5", "F1r F2b F3b F4b F5b", "450", true),        // 15 x (10 + 20)
            T("C83", "2to6", "F2r F3b F4b F5b F6b", "600", true),
            T("C83", "4to8", "E4r E5b E6b E7b E8b", "900", true),
            T("C83", "four-in-a-row", "F1r F2b F3b F4b", "10", false),
            T("C83", "pair", "F3r F3b", "15", false),
            T("C83", "scatter", "E7b E8r", "15", false),
            T("C83", "with-C29", "F1r F2b F3b F4b", "300", true, "C29"), // four are enough: 10 x (10 + 20)
            T("C83", "with-C159", "F1r F2b F3b F4b F5b", "675", true, "C159"),
            T("C83", "grown-three-times", "F1r F2b F3b F4b F5b", "517", true, growth: 450),    // 15 x (10 + 24.5) = 517.5
            T("C83", "growth-halved", "F1r F2b F3b F4b F5b", "483", true, "", "B35", 450),     // 15 x (10 + 22.25) = 483.75
            T("C83", "growth-halved-odd", "F2r F3b F4b F5b F6b", "615", true, "", "B35", 150), // 20 x (10 + 20.75)
            // C86: two, three, four pip values twice each.
            T("C86", "two-pair", "F2b F2r F3b F3b", "80", true),         // 10 x 4 x 2
            T("C86", "full-house", "F2b F2r F3b F3b F3b", "156", true),  // 13 x 6 x 2
            T("C86", "three-pair", "F1r F1b F2b F2b F3b F3b", "336", true), // 12 x 7 x 4
            T("C86", "four-pair", "E5b E5r E6b E6b E7b E7b E8b E8b", "5824", true), // 52 x 14 x 8
            T("C86", "pair", "F2b F2r", "10", false),
            T("C86", "trips", "F3b F3r F3b", "45", false),
            T("C86", "five-kind", "F5b F5r F5b F5b F5b", "300", false),
            T("C86", "with-C11", "F2b F2r F3b F3b", "160", true, "C11"), // 10 x (4 + 4) x 2
            T("C86", "halved", "F2b F2r F3b F3b", "60", true, "", "B29"), // x2 becomes x1.5
            T("C86", "halved-three-pair", "F1r F1b F2b F2b F3b F3b", "210", true, "", "B29"), // x4 becomes x2.5: 12 x 7 x 2.5
            // C89: x1.3 for every gold face submitted (each also adds 0.5).
            T("C89", "one-gold", "F6r$ F3b", "17", true),                // 9 x 1.5 x 1.3 = 17.55
            T("C89", "two-gold", "F6r$ F6b$", "101", true),              // 12 x 2.5 x 2 x 1.69 = 101.4
            T("C89", "three-gold", "F6r$ F6b$ F6b$", "494", true),       // 18 x 5 x 2.5 x 2.197 = 494.325
            T("C89", "no-gold", "F6r F3b", "9", false),
            T("C89", "no-gold-pair", "F6r F6b", "30", false),
            T("C89", "no-gold-8", "E8b F1r", "9", false),
            T("C89", "halved", "F6r$ F3b", "15", true, "", "B29"),       // x1.3 becomes x1.15: 13.5 x 1.15 = 15.525
            T("C89", "with-C02", "F6b$ F3b", "105", true, "C02"),        // 9 x 2 x 1.5 x 1.3 x 3 = 105.3
            // C81: all pips different adds 5 to the hand.
            T("C81", "7-and-8", "E7b E8r", "90", true),                  // 15 x (1 + 5)
            T("C81", "one-die", "E8r", "60", true),                      // 8 x (1 + 1.5 + 5)
            T("C81", "five", "E1r E3b E5b E7b E8b", "144", true),        // 24 x 6
            T("C81", "pair-of-7", "E7b E7r", "35", false),
            T("C81", "pair-of-8-and-1", "E8b E8r E1b", "42", false),     // 17 x 2.5
            T("C81", "trips", "E3b E3r E3b", "45", false),
            T("C81", "with-C06", "E7b E8r", "162", true, "C06"),         // (15 + 12) x 6
            T("C81", "with-C83", "E4r E5b E6b E7b E8b", "1050", true, "C83"), // 30 x (10 + 5 + 20)
            T("C81", "grown-three-times", "E7b E8r", "135", true, growth: 300), // 15 x (1 + 8)
            T("C81", "growth-halved", "E7b E8r", "112", true, "", "B35", 300),  // 15 x (1 + 6.5) = 112.5
            T("C81", "growth-halved-once", "E7b E8r", "97", true, "", "B35", 100), // 15 x (1 + 5.5) = 97.5
            // C41, C47, C151, C152 do not see it.
            T("C86", "C41-last-copies-nothing", "F2b F2r F3b F3b", "80", true, "C41"),
            T("C86", "C41-copies-the-card-on-its-right", "F2b F2r F3b F3b", "240", true, "C41 C11"), // 10 x (4 + 4 + 4) x 2
            T("C86", "C47-counts-one-card", "F2b F3r", "8", false, "C47"),    // 5 x 1.6 x 1.05 = 8.4 (two would give 12)
            T("C86", "C151-counts-four-empty-slots", "F2b F3r", "177", false, "C151"), // 5 x 7 x 1.5^4 = 177.1875
            T("C81", "C152-counts-one-common-card", "E7b E8r", "198", true, "C152 C10"), // 90 x (1 + 1.2)
        };

        public static IEnumerable TableCases() => Cases(Table, "V117_24_");
        public static IEnumerable MixedCases() => Cases(Mixed, "V117_MIXED_");
        public static IEnumerable TraitCases() => Cases(Traits, "V117_TRAIT_");
        private static IEnumerable Cases(Row[] rows, string prefix) { foreach (var row in rows) yield return new TestCaseData(row.name).SetName(prefix + row.name); }

        private ScoreBreakdown Score(Row row, out SubmissionSnapshot snap)
        {
            snap = V117Hand.Snapshot(cfg, row.dice, row.cards, row.pool, row.boss, V117Hand.Trait(row.trait, row.growth)); snap.permanentDiceCount = row.permanent;
            var b = ScoreCalculator.Evaluate(snap, cfg); Assert.That(b.score, Is.EqualTo(row.score), row.name);
            // The step-by-step account of the same hand ends at the same score, and a preview gives it too.
            var trace = ScoreExplanation.Build(snap, b, cfg); Assert.That(trace.global.Last().after, Is.EqualTo(b.score), row.name);
            for (int i = 1; i < trace.global.Length; i++) Assert.That(trace.global[i].before, Is.EqualTo(trace.global[i - 1].after), row.name + " step " + i);
            Assert.That(ScoreCalculator.Preview(snap, cfg).minimum.score, Is.EqualTo(b.score), row.name);
            return b;
        }
        [TestCaseSource(nameof(TableCases))] public void V117_Table24(string name) => Score(Table.Single(r => r.name == name), out _);
        [TestCaseSource(nameof(MixedCases))] public void V117_MixedKinds(string name) => Score(Mixed.Single(r => r.name == name), out _);

        [TestCaseSource(nameof(TraitCases))]
        public void V117_Trait(string name)
        {
            var row = Traits.Single(r => r.name == name); var b = Score(row, out var snap);
            Assert.That(b.triggeredSourceIds.Contains("TRAIT"), Is.EqualTo(row.triggered), name);
            if (row.triggered) { Assert.That(b.triggeredSourceIds[0], Is.EqualTo("TRAIT"), "3-c: left of every card"); Assert.That(b.sourceStars[0].star, Is.EqualTo(1)); Assert.That(b.sourceStars[0].emitterId, Is.EqualTo("TRAIT")); }
            // The trait scores what its card does, held as the leftmost card, unless a card in the row counts cards.
            if (!snap.equippedControllers.Any(c => new[] { "C41", "C47", "C151", "C152" }.Contains(c.definitionId)))
            {
                var held = snap.Clone(); held.trait = null;
                held.equippedControllers = new[] { new ControllerInstance { definitionId = row.trait, instanceId = "held", acquiredSerial = 99, enchantmentId = "none", state = new ControllerDynamicState { growth = row.growth } } }.Concat(held.equippedControllers).ToArray();
                Assert.That(ScoreCalculator.Evaluate(held, cfg).score, Is.EqualTo(b.score), name + " as a card");
            }
        }

        /// <summary>9.1: how many cases there are, so that a row taken out is noticed.</summary>
        [Test] public void V117_TheRequiredCoverageIsThere()
        {
            Func<string, bool> both = dice => dice.Contains("E") && dice.Contains("F");
            Assert.That(Mixed.Count(r => both(r.dice)), Is.GreaterThanOrEqualTo(30)); Assert.That(Mixed.Select(r => r.dice + r.cards + r.boss + r.pool).Distinct().Count(), Is.EqualTo(Mixed.Length));
            foreach (string card in new[] { "C12", "C13", "C14", "C144", "B13", "C34", "B16", "C17", "C35", "C66", "C67", "C20", "C71", "C49", "C155", "C80", "C24", "C92", "C93", "C142", "C159", "B05", "C108", "C72", "C33", "C94", "B40" })
            {
                var rows = Table.Where(r => r.cards.Split(' ').Contains(card) || r.boss == card).ToArray();
                Assert.That(rows.Length, Is.GreaterThanOrEqualTo(2), card); Assert.That(rows.Any(r => (r.dice + r.pool).Contains("E7")), Is.True, card + " with a 7"); Assert.That(rows.Any(r => (r.dice + r.pool).Contains("E8")), Is.True, card + " with an 8");
            }
            foreach (int length in new[] { 5, 6, 7, 8 }) Assert.That(Table.Count(r => r.name.StartsWith("run-" + length) && r.cards == "C142 C159"), Is.GreaterThanOrEqualTo(2), "straights of " + length);
            foreach (string trait in new[] { "C25", "C103", "C83", "C86", "C89", "C81" })
            {
                Assert.That(Traits.Count(r => r.trait == trait && r.triggered && r.cards == "" && r.boss == null), Is.GreaterThanOrEqualTo(3), trait); Assert.That(Traits.Count(r => r.trait == trait && !r.triggered && r.cards == ""), Is.GreaterThanOrEqualTo(3), trait + " not triggered");
                Assert.That(Traits.Any(r => r.trait == trait && r.triggered && r.cards != ""), Is.True, trait + " next to a card");
            }
            foreach (string boss in new[] { "B35", "B29" }) Assert.That(Traits.Count(r => r.boss == boss), Is.GreaterThanOrEqualTo(2), boss);
            Assert.That(cfg.startingSets.Select(s => s.traitControllerId).Where(id => id != ""), Is.EquivalentTo(Traits.Select(r => r.trait).Distinct()), "every trait of the release");
        }

        /// <summary>2.4-b: the star pip of C137 on dice of either kind.</summary>
        [Test] public void V117_TheStarPipMayBeSevenOrEight()
        {
            Func<int, string, string> score = (star, dice) => { var snap = V117Hand.Snapshot(cfg, dice, "C137"); snap.equippedControllers[0].state.starPip = star; return ScoreCalculator.Evaluate(snap, cfg).score; };
            Assert.That(score(7, "E7b E8r"), Is.EqualTo("44")); // (7 x 2 + 8) x (1 + 1) (v12 3.4; T-234)
            Assert.That(score(8, "E8b E8r"), Is.EqualTo("240")); // 32 x 2.5 x (1 + 2)
            Assert.That(score(8, "E7b F6r"), Is.EqualTo("13")); Assert.That(score(6, "F6b E6r"), Is.EqualTo("180")); // 24 x 2.5 x 3
            Assert.Throws<ArgumentException>(() => score(9, "E7b E8r"));
        }

        /// <summary>3-b, 3-e: what the trait grows by, under its own owner id; C161 counts cards only; a card of the same name
        /// (only a hand-written snapshot has one) grows on its own.</summary>
        [Test] public void V117_TheTraitGrowsInThePlanAndC161DoesNotCountIt()
        {
            Func<string, string, string, GrowthChange[]> plan = (trait, dice, cards) => ScoreCalculator.Evaluate(V117Hand.Snapshot(cfg, dice, cards, trait: V117Hand.Trait(trait)), cfg).afterScorePlan.growthChanges;
            Func<GrowthChange[], string> text = changes => string.Join(" ", changes.Select(g => g.ownerInstanceId + ":" + g.abilityId + ":" + g.delta + (g.halve || g.reset ? "!" : "")));
            Assert.That(text(plan("C83", "F1r F2b F3b F4b F5b", "")), Is.EqualTo("TRAIT:C83:150")); Assert.That(text(plan("C83", "F1r F2b", "")), Is.EqualTo(""));
            Assert.That(text(plan("C81", "E7b E8r", "")), Is.EqualTo("TRAIT:C81:100")); Assert.That(text(plan("C81", "E8b E8r", "")), Is.EqualTo(""));
            foreach (string id in new[] { "C25", "C103", "C86", "C89" }) Assert.That(text(plan(id, "F1r$ F1r$ F2r$ F2r$", "")), Is.EqualTo(""), id + " does not grow");
            Assert.That(text(plan("C81", "E7b E8r", "C161")), Is.EqualTo("TRAIT:C81:100"), "3-b: the trait is no card that grew");
            Assert.That(text(plan("C81", "E1r E3b E5b", "C14 C161")), Is.EqualTo("TRAIT:C81:100 c1:C14:20 c2:C161:25"), "one card grew");
            Assert.That(text(plan("C81", "E1r E3b E5b", "C81 C161")), Is.EqualTo("TRAIT:C81:100 c1:C81:100 c2:C161:25"));
        }

        /// <summary>3-c, 3-f: the trait is a source of one star without enchantments that no disabled list reaches; it is not in the
        /// row of cards, so a mimic does not copy it, wherever the mimic stands and whatever its binding says.</summary>
        [Test] public void V117_TheTraitIsASourceAndNotACard()
        {
            var trait = V117Hand.Trait("C83", 300); var cards = V117Hand.Cards("C41 C10");
            var sources = ControllerRules.ResolveSources(cards, null, new[] { "TRAIT", "c2" }, trait);
            Assert.That(sources.Select(s => s.emitterId + ":" + (s.abilityId ?? "-")), Is.EqualTo(new[] { "TRAIT:C83", "c1:-", "c2:-" }), "c2 is disabled, so the mimic has nothing to copy; the trait is never disabled");
            Assert.That((sources[0].stateOwnerId, sources[0].emitterDefinitionId, sources[0].star, sources[0].state.growth), Is.EqualTo(("TRAIT", "C83", 1, 300L))); foreach (var e in cfg.enchantments) Assert.That(sources[0].HasEnchantment(e.id), Is.False, e.id);
            sources[0].state.growth = 0; Assert.That(trait.state.growth, Is.EqualTo(300), "a source holds a copy");
            Assert.That(ControllerRules.ResolveSources(V117Hand.Cards("C10 C41"), null, null, trait).Select(s => s.emitterId + ":" + (s.abilityId ?? "-")), Is.EqualTo(new[] { "TRAIT:C83", "c1:C10", "c2:-" }));
            Assert.That(ControllerRules.ResolveSources(cards, new[] { new MimicBinding { sourceInstanceId = "c1", targetInstanceId = "TRAIT" } }, null, trait).Select(s => s.emitterId + ":" + (s.abilityId ?? "-")), Is.EqualTo(new[] { "TRAIT:C83", "c1:-", "c2:C10" }), "a binding to it names no card, so the mimic copies nothing");
            foreach (var none in new[] { null, new TraitState() }) Assert.That(ControllerRules.ResolveSources(cards, null, null, none).Select(s => s.emitterId), Is.EqualTo(new[] { "c1", "c2" }));
            // A frozen submission that carries something else than a trait is refused.
            Action<Action<SubmissionSnapshot>> refused = edit => { var snap = V117Hand.Snapshot(cfg, "E7b E8r", "C10", trait: V117Hand.Trait("C81")); edit(snap); Assert.Throws<ArgumentException>(() => ScoreCalculator.Evaluate(snap, cfg)); };
            refused(s => s.trait.definitionId = "C999"); refused(s => s.trait.definitionId = "C04"); refused(s => s.trait.state = null); refused(s => s.equippedControllers[0].instanceId = "TRAIT");
        }

        /// <summary>2.1: the pips, the sides and the sum of a frozen die belong to its kind.</summary>
        [Test] public void V117_AFrozenDieBelongsToOneKind()
        {
            Func<Action<SubmissionSnapshot>, TestDelegate> with = edit => () => { var snap = V117Hand.Snapshot(cfg, "E8b F6r", "", "E7b F5r"); edit(snap); ScoreCalculator.Evaluate(snap, cfg); };
            Assert.DoesNotThrow(with(s => { })); Assert.DoesNotThrow(with(s => s.dice[1].currentPip = 5));
            foreach (var edit in new Action<SubmissionSnapshot>[]
            {
                s => s.dice[1].currentPip = 7, s => s.dice[0].currentPip = 9, s => s.dice[0].currentPip = 0, s => s.dice[0].faceId = "E09", s => s.dice[0].faceId = "G01", s => s.dice[0].permanentSixFaceSum = 7, s => s.dice[0].permanentSixFaceSum = 65,
                s => s.dice[1].permanentSixFaceSum = 37, s => s.dice[1].permanentSixFaceSum = 5, s => s.poolDice[1].currentPip = 7, s => s.poolDice[0].currentPip = 9, s => s.poolDice[0].faceId = "F09"
            }) Assert.Throws<ArgumentException>(with(edit));
        }

        // ---- 2.2: the changes a submission plans ----

        private string Changes(string dice, string cards, string pool = "") => string.Join(" ", ScoreCalculator.Evaluate(V117Hand.Snapshot(cfg, dice, cards, pool), cfg).afterScorePlan.faceChanges.Select(c => c.dieId + "." + c.faceId + ":" + c.kind + (c.text ?? "") + (c.kind == "color" ? "" : c.amount.ToString())));

        /// <summary>2.2-d (coordinator's decision of 2026-12-24): C119 writes the pip that is up on two other sides of the first and
        /// the last die at one star, on either kind; its diamond on every other side: five of a six-sided die, seven of an
        /// eight-sided one.</summary>
        [Test] public void V117_C119WritesEveryOtherSideWithADiamond()
        {
            Assert.That(Changes("E8b E3r E1b", "C119"), Is.EqualTo("D1.E01:pipSet8 D1.E02:pipSet8 D3.E02:pipSet1 D3.E03:pipSet1"), "one star, eight-sided: two sides");
            Assert.That(Changes("F6b E3r F1b", "C119"), Is.EqualTo("D1.F01:pipSet6 D1.F02:pipSet6 D3.F02:pipSet1 D3.F03:pipSet1"), "one star, six-sided: two sides");
            string eight = Changes("E8b E3r E1b", "C119:2");
            Assert.That(eight.Split(' ').Count(c => c.StartsWith("D1.")), Is.EqualTo(7)); Assert.That(eight, Does.StartWith("D1.E01:pipSet8 D1.E02:pipSet8 D1.E03:pipSet8 D1.E04:pipSet8 D1.E05:pipSet8 D1.E06:pipSet8 D1.E07:pipSet8"));
            string mixed = Changes("F6b E3r", "C119:2"); Assert.That(mixed.Split(' ').Count(c => c.StartsWith("D1.")), Is.EqualTo(5), "a diamond on a six-sided die: five"); Assert.That(mixed.Split(' ').Count(c => c.StartsWith("D2.")), Is.EqualTo(7));
        }

        /// <summary>2.2-e: the opposite side of either kind (C118), 2.2-b: C127 across the kinds, 2.2-a: C126's diamond.</summary>
        [Test] public void V117_PlannedSidesFollowTheKindOfTheDie()
        {
            Assert.That(Changes("E3b F2r E8r", "C118"), Is.EqualTo("D1.E06:colorblue D2.F05:colorred D3.E01:colorred"));
            // C127: pip, colour, texture, gold of the first side onto the last die; 7 and 8 become 6 on a six-sided die.
            Assert.That(Changes("E8b F2r", "C127"), Is.EqualTo("D2.F02:pipSet6 D2.F02:colorblue D2.F02:texturenone0 D2.F02:gold0"));
            Assert.That(Changes("E7r$ F2b", "C127"), Is.EqualTo("D2.F02:pipSet6 D2.F02:colorred D2.F02:texturenone0 D2.F02:gold1"));
            Assert.That(Changes("F6b E2r", "C127"), Is.EqualTo("D2.E02:pipSet6 D2.E02:colorblue D2.E02:texturenone0 D2.E02:gold0")); Assert.That(Changes("E8b E2r", "C127"), Does.StartWith("D2.E02:pipSet8 "));
            Assert.That(Changes("E8b F2r E1b", "C127:2").Split(' ').Where(c => c.Contains("pipSet")), Is.EqualTo(new[] { "D2.F02:pipSet6", "D3.E01:pipSet8" }), "a diamond, onto every other die");
            Assert.That(Changes("E1b F2r", "C126", "E3b F3b"), Is.EqualTo("P1.E03:pipDelta2 P2.F03:pipDelta2")); Assert.That(Changes("E1b F2r", "C126:2", "E3b F3b"), Is.EqualTo("P1.E03:pipSet8 P2.F03:pipSet6"));
        }
    }
}
