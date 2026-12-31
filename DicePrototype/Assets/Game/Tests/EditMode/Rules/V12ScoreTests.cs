using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.2 (docs/specs/v12/RULES_DELTA.md 2, 3, acceptance R-2 to R-9): the 23 changed cards, scored hand by hand. Every number
    /// is worked out from the rule text; the arithmetic stands beside the row, as (sum of the dice, each times 1 + its
    /// retriggers) x (hand + colour + adds to the hand) x red group x (1 + bonuses) x factors, rounded down at the end. All
    /// levels are 0: scatter x1, pair x2.5, two pair x4, trips x5, quads x8, straight x10, five to eight of a kind x12,
    /// x18, x27, x40; a straight adds to the hand of a pair beside it; all blue adds 1 and all red 1.5 to the hand; a red group
    /// of 3, 4, 5, 6, 7, 8 is x2, x3, x4.5, x6, x8, x11; each roll left adds 3 to the sum. Dice are written as in V117Hand. The independent reference (docs/specs/v12/briefs/G1_GOLDEN.md) is compared in V12GoldenTests.
    /// </summary>
    public sealed class V12ScoreTests
    {
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = V117Hand.ReadConfig(); }

        private sealed class Row
        {
            public string name, dice, cards, score, pool = "", boss;
            /// <summary>What each die gives before its retriggers, and how often it scores again.</summary>
            public string adds, again;
            /// <summary>The factors of the cards in their order, "c1:C69:2/1"; null: not looked at.</summary>
            public string factors;
            public Action<SubmissionSnapshot> edit;
        }
        private static Row R(string name, string dice, string cards, string adds, string again, string score, string pool = "", string boss = null, string factors = null, Action<SubmissionSnapshot> edit = null)
            => new Row { name = name, dice = dice, cards = cards, adds = adds, again = again, score = score, pool = pool, boss = boss, factors = factors, edit = edit };

        /// <summary>The first submission of a stage, the last one, both at once; so many rolls thrown; so many rolls left.</summary>
        private static readonly Action<SubmissionSnapshot> First = s => s.submissionOrdinalBefore = 0, Last = s => s.submissionsRemainingBefore = 1, Only = s => { s.submissionOrdinalBefore = 0; s.submissionsRemainingBefore = 1; };
        private static Action<SubmissionSnapshot> Used(int rolls) => s => s.rollsUsed = rolls;
        private static Action<SubmissionSnapshot> Left(int rolls) => s => s.rollsRemaining = rolls;

        private const string Run5 = "F1r F2b F3b F4b F5b", Run6 = Run5 + " F6b";

        private static readonly Row[] Rows =
        {
            // ---- R-2: C142, 1 + 2 x (run - needed) more scores for the dice of the straight ----
            R("C142-five", Run5, "C142", "1,2,3,4,5", "1,1,1,1,1", "600"),                               // 15 x 2 x 10 x 2
            R("C142-six", Run6, "C142", "1,2,3,4,5,6", "3,3,3,3,3,3", "1680"),                           // 21 x 4 x 10 x 2
            R("C142-five-diamond", Run5, "C142:2", "1,2,3,4,5", "1,1,1,1,1", "750"),                     // 30 x 10 x 2.5
            R("C142-six-diamond", Run6, "C142:2", "1,2,3,4,5,6", "3,3,3,3,3,3", "2100"),                 // 84 x 10 x 2.5
            R("C142-seven-diamond", "E1r E2b E3b E4b E5b E6b E7b", "C142:2", "1,2,3,4,5,6,7", "5,5,5,5,5,5,5", "4200"), // 28 x 6 x 10 x 2.5
            R("C142-four-with-C29", "F1r F2b F3b F4b", "C142 C29", "1,2,3,4", "1,1,1,1", "400"),         // four are enough: 10 x 2 x 10 x 2
            R("C142-five-with-C29", Run5, "C142 C29", "1,2,3,4,5", "3,3,3,3,3", "1200"),                 // one pip more than needed: 15 x 4 x 10 x 2
            R("C142-six-with-C29", Run6, "C142 C29", "1,2,3,4,5,6", "5,5,5,5,5,5", "2520"),              // 21 x 6 x 10 x 2
            R("C142-five-with-two-C29", Run5, "C142 C29 C29", "1,2,3,4,5", "5,5,5,5,5", "1800"),         // three are enough: 15 x 6 x 10 x 2
            R("C142-three-with-C29-diamond", "F1r F2b F3b", "C142 C29:2", "1,2,3", "3,3,3", "1920"),     // two are enough: 6 x 4 x 10 x 2 x (1 + 3)
            R("C142-no-straight", "F1r F2b F3b F4b", "C142", "1,2,3,4", "0,0,0,0", "10"),
            R("C142-a-second-5", Run5 + " F5r", "C142", "1,2,3,4,5,5", "1,1,1,1,1,0", "875"),            // (15 x 2 + 5) x (10 + 2.5) x 2
            R("C142-twice", Run5, "C142 C142", "1,2,3,4,5", "2,2,2,2,2", "1800"),                        // 15 x 3 x 10 x 2 x 2
            R("C142-copied", Run6, "C41 C142", "1,2,3,4,5,6", "6,6,6,6,6,6", "5880"),                    // 21 x 7 x 10 x 2 x 2

            // ---- R-3: C69, a factor from five red dice on; C146, x1.3 from six on; each once a hand, at the leftmost source ----
            R("C69-two", "F2r F2r F1b", "C69", "2,2,1", "0,0,0", "12", factors: ""),                     // 5 x 2.5
            R("C69-three", "F2r F2r F2r F1b", "C69", "2,2,2,1", "2,2,2,0", "190", factors: ""),          // 19 x 5 x 2
            R("C69-four", "F2r F2r F2r F2r F1b", "C69", "2,2,2,2,1", "2,2,2,2,0", "600", factors: ""),   // 25 x 8 x 3
            R("C69-five", "F2r F2r F2r F2r F2r F1b", "C69", "2,2,2,2,2,1", "2,2,2,2,2,0", "3348", factors: "c1:C69:2/1"), // 31 x 12 x 4.5 x 2
            R("C69-six", "F2r F2r F2r F2r F2r F2r F1b", "C69", "2,2,2,2,2,2,1", "2,2,2,2,2,2,0", "11988", factors: "c1:C69:3/1"), // 37 x 18 x 6 x 3
            R("C69-seven", "F2r F2r F2r F2r F2r F2r F2r F1b", "C69", "2,2,2,2,2,2,2,1", "2,2,2,2,2,2,2,0", "37152", factors: "c1:C69:4/1"), // 43 x 27 x 8 x 4
            R("C69-eight", "F2r F2r F2r F2r F2r F2r F2r F2r", "C69", "2,2,2,2,2,2,2,2", "2,2,2,2,2,2,2,2", "109560", factors: "c1:C69:5/1"), // 48 x (40 + 1.5) x 11 x 5
            R("C69-nine-reads-eight", "F2r F2r F2r F2r F2r F2r F2r F2r", "C69 C73", "2,2,2,2,2,2,2,2", "2,2,2,2,2,2,2,2", "109560", "F1r", factors: "c1:C69:5/1"),
            R("C69-pool-reds-count", "F2r F2r F2r F1b", "C69 C73", "2,2,2,1", "2,2,2,0", "855", "F4r F1r", factors: "c1:C69:2/1"), // 19 x 5 x 4.5 x 2
            R("C69-five-diamond", "F2r F2r F2r F2r F2r F1b", "C69:2", "2,2,2,2,2,1", "8,8,8,8,8,0", "9828", factors: "c1:C69:2/1"), // 91 x 12 x 4.5 x 2
            R("C69-twice", "F2r F2r F2r F2r F2r F1b", "C69 C69", "2,2,2,2,2,1", "4,4,4,4,4,0", "5508", factors: "c1:C69:2/1"), // 51 x 12 x 4.5 x 2
            R("C69-copied", "F2r F2r F2r F2r F2r F1b", "C41 C69", "2,2,2,2,2,1", "4,4,4,4,4,0", "5508", factors: "c1:C69:2/1"),
            R("C69-with-a-diamond", "F2r F2r F2r F2r F2r F1b", "C10 C69 C69:2", "2,2,2,2,2,16", "10,10,10,10,10,0", "13608", factors: "c2:C69:2/1"), // (110 + 16) x 12 x 4.5 x 2
            R("C69-halved", "F2r F2r F2r F2r F2r F1b", "C69", "2,2,2,2,2,1", "2,2,2,2,2,0", "2511", "", "B29", "c1:C69:3/2"), // x2 becomes x1.5
            R("C146-count-3", "F2r F2r F1b", "C146", "2,2,1", "0,0,0", "25", factors: ""),               // 5 x 2.5 x 2
            R("C146-count-5", "F2r F2r F2r F2r F1b", "C146", "2,2,2,2,1", "0,0,0,0,0", "324", factors: ""), // 9 x 8 x 4.5
            R("C146-count-6", "F2r F2r F2r F2r F2r F1b", "C146", "2,2,2,2,2,1", "0,0,0,0,0,0", "1029", factors: "c1:C146:13/10"), // 11 x 12 x 6 x 1.3 = 1029.6
            R("C146-count-7", "F2r F2r F2r F2r F2r F2r F1b", "C146", "2,2,2,2,2,2,1", "0,0,0,0,0,0,0", "2433", factors: "c1:C146:13/10"), // 13 x 18 x 8 x 1.3 = 2433.6
            R("C146-count-8", "F2r F2r F2r F2r F2r F2r F2r F1b", "C146", "2,2,2,2,2,2,2,1", "0,0,0,0,0,0,0,0", "5791", factors: "c1:C146:13/10"), // 15 x 27 x 11 x 1.3 = 5791.5
            R("C146-count-9", "F2r F2r F2r F2r F2r F2r F2r F2r", "C146", "2,2,2,2,2,2,2,2", "0,0,0,0,0,0,0,0", "9495", factors: "c1:C146:13/10"), // 16 x 41.5 x 11 x 1.3 = 9495.2
            R("C146-diamond-count-5", "F2r F2r F2r F1b", "C146:2", "2,2,2,1", "0,0,0,0", "157", factors: ""), // 7 x 5 x 4.5 = 157.5
            R("C146-diamond-count-6", "F2r F2r F2r F2r F1b", "C146:2", "2,2,2,2,1", "0,0,0,0,0", "561", factors: "c1:C146:13/10"), // 9 x 8 x 6 x 1.3 = 561.6
            R("C146-twice", "F2r F2r F2r F2r F2r F1b", "C146 C146", "2,2,2,2,2,1", "0,0,0,0,0,0", "1029", factors: "c1:C146:13/10"),
            R("C146-copied", "F2r F2r F2r F2r F2r F1b", "C41 C146", "2,2,2,2,2,1", "0,0,0,0,0,0", "1029", factors: "c1:C146:13/10"),
            R("C146-halved", "F2r F2r F2r F2r F2r F1b", "C146", "2,2,2,2,2,1", "0,0,0,0,0,0", "910", "", "B29", "c1:C146:23/20"), // x1.3 becomes x1.15: 792 x 1.15 = 910.8
            R("C146-no-red", "F2b F2b F1b", "C146", "2,2,1", "0,0,0", "17", factors: ""),                // 5 x (2.5 + 1)
            R("C69-and-C146-four", "F2r F2r F2r F2r F1b", "C69 C146", "2,2,2,2,1", "2,2,2,2,0", "1800", factors: "c1:C69:2/1"), // counts 5: 25 x 8 x 4.5 x 2
            R("C69-and-C146-five", "F2r F2r F2r F2r F2r F1b", "C146 C69", "2,2,2,2,2,1", "2,2,2,2,2,0", "8704", factors: "c1:C146:13/10 c2:C69:3/1"), // counts 6: 31 x 12 x 6 x 3 x 1.3 = 8704.8

            // ---- R-5: six adds that lie on one die ----
            // C108: the first die, its own pip x 2 (x 8). The numbers of these six are the calibrated ones (CALIBRATION.md; T-234).
            R("C108-one", "F5b", "C108", "15", "0", "30"),                                                   // all blue: 15 x 2
            R("C108-two", "F5b F2r", "C108", "15,2", "0,0", "17"),
            R("C108-first-sealed", "F5b F2r", "C108", "0,2", "0,0", "2", "", "B13"),
            R("C108-last-sealed", "F2r F5b", "C108", "6,0", "0,0", "6", "", "B13"),
            R("C108-halved", "F5b F2r", "C108", "10,2", "0,0", "12", "", "B39"),                             // 5 + 10 / 2
            R("C108-scored-again", "F5b F2r", "C108 C64", "15,2", "2,0", "47"),                              // 15 x 3 + 2
            R("C108-twice", "F5b F2r", "C108 C108", "25,2", "0,0", "27"),
            R("C108-copied", "F5b F2r", "C41 C108", "25,2", "0,0", "27"),
            R("C108-diamond", "F5b F2r", "C108:2", "45,2", "0,0", "47"),
            R("C108-effective-pip", "F5b F2r", "C12 C108", "18,2", "0,0", "20"),                             // the 5 counts as 6
            R("C108-glass", "F5b! F2r", "C108", "45,2", "0,0", "47"),                                        // (5 + 10) x 3
            // C70: the first die, 3 (12) for each die left in the pool.
            R("C70-one", "F5b", "C70", "11", "0", "22", "F1b F1b"),
            R("C70-two", "F5b F2r", "C70", "11,2", "0,0", "13", "F1b F1b"),
            R("C70-empty-pool", "F5b F2r", "C70", "5,2", "0,0", "7"),
            R("C70-first-sealed", "F5b F2r", "C70", "0,2", "0,0", "2", "F1b F1b", "B13"),
            R("C70-last-sealed", "F2r F5b", "C70", "8,0", "0,0", "8", "F1b F1b", "B13"),
            R("C70-halved", "F5b F2r", "C70", "8,2", "0,0", "10", "F1b F1b", "B39"),                         // 5 + 6 / 2
            R("C70-scored-again", "F5b F2r", "C70 C64", "11,2", "2,0", "35", "F1b F1b"),                     // 11 x 3 + 2
            R("C70-diamond", "F5b F2r", "C70:2", "29,2", "0,0", "31", "F1b F1b"),
            // C50: the last die, 10 (40).
            R("C50-one", "F5b", "C50", "15", "0", "30"),
            R("C50-two", "F5b F2r", "C50", "5,12", "0,0", "17"),
            R("C50-first-sealed", "F5b F2r", "C50", "0,12", "0,0", "12", "", "B13"),
            R("C50-last-sealed", "F2r F5b", "C50", "2,0", "0,0", "2", "", "B13"),
            R("C50-halved", "F5b F2r", "C50", "5,7", "0,0", "12", "", "B39"),
            R("C50-scored-again", "F5b F2r", "C50 C65", "5,12", "0,3", "53"),                                // 5 + 12 x 4
            R("C50-diamond", "F5b F2r", "C50:2", "5,42", "0,0", "47"),
            // C76: the middle die, 5 (20) for each roll after the first; the left one of the two of an even count.
            R("C76-one", "F5b", "C76", "15", "0", "30", edit: Used(3)),
            R("C76-two", "F5b F2r", "C76", "15,2", "0,0", "17", edit: Used(3)),
            R("C76-three", "F6b F2r F5b", "C76", "6,12,5", "0,0,0", "23", edit: Used(3)),
            R("C76-four", "F6b F2r F5b F4r", "C76", "6,12,5,4", "0,0,0,0", "27", edit: Used(3)),
            R("C76-second-roll", "F5b F2r", "C76", "10,2", "0,0", "12", edit: Used(2)),
            R("C76-first-roll", "F5b F2r", "C76", "5,2", "0,0", "7", edit: Used(1)),
            R("C76-middle-sealed", "F5b F2r", "C76", "0,2", "0,0", "2", "", "B13", edit: Used(3)),
            R("C76-other-sealed", "F2r F5b", "C76", "12,0", "0,0", "12", "", "B13", edit: Used(3)),
            R("C76-halved", "F5b F2r", "C76", "10,2", "0,0", "12", "", "B39", edit: Used(3)),                // 5 + 10 / 2
            R("C76-scored-again", "F5b F2r", "C76 C64", "15,2", "2,0", "47", edit: Used(3)),
            R("C76-diamond", "F5b F2r", "C76:2", "45,2", "0,0", "47", edit: Used(3)),
            // C06: the leftmost die of each pip, 6 (24).
            R("C06-one", "F5b", "C06", "11", "0", "22"),
            R("C06-two", "F5b F2r", "C06", "11,8", "0,0", "19"),
            R("C06-a-pair", "F5b F5r F2r", "C06", "11,5,8", "0,0,0", "60"),                                  // 24 x 2.5
            R("C06-pair-sealed", "F5b F5r F2r", "C06", "0,0,8", "0,0,0", "20", "", "B13"),
            R("C06-the-leftmost-sealed", "F5b F5r F2r", "C06", "0,5,8", "0,0,0", "32", "", "B05"),           // the add of the 5s was on the sealed one: 13 x 2.5
            R("C06-last-sealed", "F2r F5b", "C06", "8,0", "0,0", "8", "", "B13"),
            R("C06-halved", "F5b F2r", "C06", "8,5", "0,0", "13", "", "B39"),
            R("C06-scored-again", "F5b F2r", "C06 C64", "11,8", "2,0", "41"),                                // 11 x 3 + 8
            R("C06-diamond", "F5b F2r", "C06:2", "29,26", "0,0", "55"),
            // C27: the two leftmost dice of each pip shown twice or more, 4 (16) each.
            R("C27-one", "F5b", "C27", "5", "0", "10"),
            R("C27-two", "F5b F5r", "C27", "9,9", "0,0", "45"),                                              // 18 x 2.5
            R("C27-three", "F5b F5r F5b", "C27", "9,9,5", "0,0,0", "115"),                                   // 23 x 5
            R("C27-two-pairs", "F2b F3r F2r F3b", "C27", "6,7,6,7", "0,0,0,0", "104"),                       // 26 x 4
            R("C27-a-pair-sealed", "F5b F5r F2b F2r", "C27", "0,0,6,6", "0,0,0,0", "48", "", "B13"),         // 12 x 4
            R("C27-the-first-sealed", "F5b F5r", "C27", "0,9", "0,0", "22", "", "B05"),                      // 9 x 2.5
            R("C27-halved", "F5b F5r", "C27", "7,7", "0,0", "35", "", "B39"),
            R("C27-scored-again", "F5b F5r", "C27 C64", "9,9", "2,0", "90"),                                 // (27 + 9) x 2.5
            R("C27-diamond", "F5b F5r", "C27:2", "21,21", "0,0", "105"),

            // ---- R-6: six cards that score a die once more (a diamond four times) ----
            // C49: every 5.
            R("C49-two", "F5b F2r F5b", "C49", "5,2,5", "1,0,1", "220"),                                 // 22 x 2.5 x (1 + 3)
            R("C49-none", "F2b F3r", "C49", "2,3", "0,0", "2"),                                          // no 5: x0.5
            R("C49-diamond", "F5b F2r F5b", "C49:2", "5,2,5", "4,0,4", "1690"),                          // 52 x 2.5 x (1 + 12)
            R("C49-the-5-of-C12", "F5b F2r", "C12 C49", "6,2", "0,0", "4"),                              // the 5 counts as 6: x0.5
            // C153: the first die, on the first submission of the stage.
            R("C153-first", "F4b F1r", "C153", "4,1", "1,0", "72", edit: First),                         // 9 x (1 + 7)
            R("C153-second", "F4b F1r", "C153", "4,1", "0,0", "5"),
            R("C153-diamond", "F4b F1r", "C153:2", "4,1", "4,0", "609", edit: First),                    // 21 x (1 + 28)
            R("C153-copied", "F4b F1r", "C41 C153", "4,1", "2,0", "195", edit: First),                   // 13 x (1 + 14)
            // C91: the dice higher than their neighbours.
            R("C91-high-ends", "F6b F2r F5b F1r F4b", "C91", "6,2,5,1,4", "1,0,1,0,1", "115"),           // 33 x 3.5
            R("C91-low-start", "F2b F6r F1b F5r", "C91", "2,6,1,5", "0,1,0,1", "87"),                    // 25 x 3.5
            R("C91-two-dice", "F2b F6r", "C91", "2,6", "0,0", "8"),
            R("C91-not-alternating", "F1b F3r F4b", "C91", "1,3,4", "0,0,0", "8"),
            R("C91-equal-neighbours", "F2b F6r F6b", "C91", "2,6,6", "0,0,0", "35"),                     // 14 x 2.5
            R("C91-diamond", "F2b F6r F1b", "C91:2", "2,6,1", "0,4,0", "363"),                           // 33 x 11
            // C19: the lowest dice while the lowest pip is 1 or 2, two at most, from the left.
            R("C19-three-1s", "F3b F1b F1r F1b", "C19", "3,1,1,1", "0,1,1,0", "140"),                    // 8 x 5 x 3.5
            R("C19-a-2", "F2b F3r", "C19", "2,3", "1,0", "17"),                                          // 7 x 2.5
            R("C19-a-3", "F3b F4r", "C19", "3,4", "0,0", "7"),
            R("C19-the-1-of-C12", "F1b F3r", "C12 C19", "2,4", "1,0", "20"),                             // 1 counts as 2: 8 x 2.5
            R("C19-diamond", "F1b F3r", "C19:2", "1,3", "4,0", "88"),                                    // 8 x 11
            // C105: the two dice where red and blue meet.
            R("C105-two-and-two", "F2r F4r F5b F1b", "C105", "2,4,5,1", "0,1,1,0", "126"),               // 21 x 6
            R("C105-one-and-one", "F4r F5b", "C105", "4,5", "1,1", "108"),                               // 18 x 6
            R("C105-blue-first", "F5b F4r", "C105", "5,4", "0,0", "9"),
            R("C105-only-red", "F4r F5r", "C105", "4,5", "0,0", "22"),                                   // 9 x 2.5
            R("C105-diamond", "F4r F5b", "C105:2", "4,5", "4,4", "945"),                                 // 45 x 21
            // C148: the last die while rolls are left.
            R("C148-two-left", "F4r F5b", "C148", "4,5", "0,1", "60", edit: Left(2)),                    // (14 + 2 x 3) x (1 + 2)
            R("C148-none-left", "F4r F5b", "C148", "4,5", "0,0", "9"),
            R("C148-diamond", "F4r F5b", "C148:2", "4,5", "0,4", "315", edit: Left(2)),                  // (29 + 6) x (1 + 8)
            R("C148-carries-C50", "F4r F5b", "C148 C50", "4,15", "0,1", "120", edit: Left(2)),               // (4 + 30 + 6) x 3

            // ---- R-7: with C102 the last submission is also the first one, for cards ----
            R("C102-C153-last", "F4b F1r", "C102 C153", "4,1", "1,0", "153", edit: Last),                // 9 x (1 + 9 + 7)
            R("C102-C153-not-last", "F4b F1r", "C102 C153", "4,1", "0,0", "5"),
            R("C153-last-without-C102", "F4b F1r", "C153", "4,1", "0,0", "5", edit: Last),
            R("C102-C153-the-only-one", "F4b F1r", "C102 C153", "4,1", "1,0", "153", edit: Only),        // first and last at once: counted once
            R("C102-copied", "F4b F1r", "C41 C102 C153", "4,1", "1,0", "234", edit: Last),               // 9 x (1 + 9 + 9 + 7)
            R("C102-disabled", "F4b F1r", "C102 C153", "4,1", "0,0", "5", edit: s => { Last(s); s.disabledControllerIds = new[] { "c1" }; }),
            R("C102-diamond", "F4b F1r", "C102:2 C153", "4,1", "1,0", "396", edit: Last),                // 9 x (1 + 36 + 7)
            R("C102-B26-reads-the-real-order", "F4b F1r", "C102 C153", "4,1", "1,0", "153", "", "B26", edit: Last), // the boss halves the first one only
            R("C102-B26-the-only-one", "F4b F1r", "C102 C153", "4,1", "1,0", "76", "", "B26", edit: Only), // 153 / 2
            R("C102-B30-reads-the-real-order", "F4b F1r", "C102 C153", "4,1", "1,0", "76", "", "B30", edit: Last), // the boss halves from the second one on

            // ---- R-8: with C104 an alternating row counts as evenly coloured for C18 ----
            R("C104-C18-odd", "F2r F4b F1r", "C104 C18", "2,4,1", "0,0,0", "318"),                       // 7 x (1 + 1.5 + 1) x (1 + 7 + 5)
            R("C104-C18-even", "F2r F4b F1r F6b", "C104 C18", "2,4,1,6", "0,0,0,0", "591"),              // 13 x 3.5 x 13: C18 once
            R("C104-C18-not-alternating", "F2r F4r F1b", "C104 C18", "2,4,1", "0,0,0", "7"),
            R("C18-alone", "F2r F4b F1r", "C18", "2,4,1", "0,0,0", "7"),
            R("C104-C18-two-dice", "F2r F4b", "C104 C18", "2,4", "0,0", "126"),                          // C104 needs three; the colours are even: 6 x 3.5 x 6
            R("C104-disabled", "F2r F4b F1r", "C104 C18", "2,4,1", "0,0,0", "7", edit: s => s.disabledControllerIds = new[] { "c1" }),
            R("C104-diamond", "F2r F4b F1r", "C104:2 C18", "2,4,1", "0,0,0", "833"),                     // 24.5 x (1 + 28 + 5)
            R("C104-copied", "F2r F4b F1r", "C41 C104 C18", "2,4,1", "0,0,0", "490"),                    // 24.5 x (1 + 14 + 5)

            // ---- 3.3-c: C63 counts the dice of the hand and the pool, or the permanent dice if they are more ----
            R("C63-temporary-dice", "F5b F2r F1r", "C63", "5,2,1", "0,0,0", "28", "F1b F1b", edit: s => s.permanentDiceCount = 3), // five dice: 8 x (1 + 2.5)
            R("C63-more-permanent", "F5b F2r", "C63", "5,2", "0,0", "35"),                               // eight: 7 x (1 + 4)
            R("C63-diamond", "F5b F2r F1r", "C63:2", "5,2,1", "0,0,0", "88", "F1b F1b", edit: s => s.permanentDiceCount = 3), // 8 x (1 + 10)
        };

        public static IEnumerable Cases() { foreach (var row in Rows) yield return new TestCaseData(row.name).SetName("V12_" + row.name); }

        private SubmissionSnapshot Snapshot(Row row) { var snap = V117Hand.Snapshot(cfg, row.dice, row.cards, row.pool, row.boss); row.edit?.Invoke(snap); return snap; }
        private static string Join<T>(IEnumerable<T> values) => string.Join(",", values);

        [TestCaseSource(nameof(Cases))]
        public void V12_ScoresTheHand(string name)
        {
            var row = Rows.Single(r => r.name == name); var snap = Snapshot(row); var b = ScoreCalculator.Evaluate(snap, cfg);
            Assert.That(Join(b.pipContributions), Is.EqualTo(row.adds), "what each die gives"); Assert.That(Join(b.pipRetriggers), Is.EqualTo(row.again), "how often each scores again"); Assert.That(b.score, Is.EqualTo(row.score), "score");
            Assert.That(b.controllerBaseAdds, Is.Empty, "3.1: nothing here adds to the whole hand");
            if (row.factors != null) Assert.That(string.Join(" ", b.multiplierFactors.Select(f => f.emitterId + ":" + f.abilityId + ":" + f.numerator + "/" + f.denominator)), Is.EqualTo(row.factors), "factors");
            // The step-by-step account of the same hand ends at the same score, and a preview gives it too.
            var trace = ScoreExplanation.Build(snap, b, cfg); Assert.That(trace.global.Last().after, Is.EqualTo(b.score));
            for (int i = 1; i < trace.global.Length; i++) Assert.That(trace.global[i].before, Is.EqualTo(trace.global[i - 1].after), "step " + i);
            Assert.That(ScoreCalculator.Preview(snap, cfg).minimum.score, Is.EqualTo(b.score));
        }

        /// <summary>R-2, R-3, R-5, R-6: how many cases there are, so that a row taken out is noticed.</summary>
        [Test] public void V12_TheRequiredCoverageIsThere()
        {
            foreach (string card in new[] { "C108", "C70", "C50", "C76", "C06", "C27" })
                foreach (string kind in new[] { "one", "two", "halved", "scored-again", "diamond" }) Assert.That(Rows.Count(r => r.name == card + "-" + kind), Is.EqualTo(1), card + " " + kind);
            foreach (string card in new[] { "C108", "C70", "C50", "C76", "C06", "C27" }) Assert.That(Rows.Count(r => r.name.StartsWith(card + "-") && (r.boss == "B13" || r.boss == "B05")), Is.GreaterThanOrEqualTo(2), card + " with sealed dice");
            foreach (string card in new[] { "C49", "C153", "C91", "C19", "C105", "C148" })
            {
                var rows = Rows.Where(r => r.name.StartsWith(card + "-")).ToArray(); Assert.That(rows.Count(r => r.again.Contains("1")), Is.GreaterThanOrEqualTo(1), card); Assert.That(rows.Any(r => r.again.Contains("4") && r.cards.Contains(":2")), Is.True, card + " diamond"); Assert.That(rows.Any(r => r.again.All(c => c == '0' || c == ',')), Is.True, card + " not triggered");
            }
            foreach (string count in new[] { "two", "three", "four", "five", "six", "seven", "eight", "nine-reads-eight" }) Assert.That(Rows.Count(r => r.name == "C69-" + count), Is.EqualTo(1), count);
            Assert.That(Rows.Select(r => r.name).Distinct().Count(), Is.EqualTo(Rows.Length));
        }

        /// <summary>2-c, 2-d: a factor that multiplies once stays with the leftmost source that acts: a disabled one is none.</summary>
        [Test] public void V12_TheFactorMovesToTheLeftmostSourceThatActs()
        {
            foreach (string card in new[] { "C69", "C146" })
            {
                var snap = V117Hand.Snapshot(cfg, "F2r F2r F2r F2r F2r F2r", card + " " + card + " " + card); snap.disabledControllerIds = new[] { "c1" };
                Assert.That(ScoreCalculator.Evaluate(snap, cfg).multiplierFactors.Select(f => f.emitterId), Is.EqualTo(new[] { "c2" }), card);
            }
        }

        // ---- the growth a submission plans: R-4, R-9 ----

        private string Plan(string dice, string cards, string pool = "", Action<SubmissionSnapshot> edit = null, TraitState trait = null)
        {
            var snap = V117Hand.Snapshot(cfg, dice, cards, pool, null, trait); edit?.Invoke(snap);
            return string.Join(" ", ScoreCalculator.Evaluate(snap, cfg).afterScorePlan.growthChanges.Select(g => g.ownerInstanceId + ":" + g.abilityId + ":" + (g.halve ? "half" : g.delta.ToString())));
        }

        /// <summary>R-4: 0.8 for a red group of three, 0.2 more for each die beyond, eight counted at most; the count is the one of
        /// the red group factor, with the dice C73 and C146 add; a diamond grows by the same (its reading is x4).</summary>
        [Test] public void V12_C57GrowsWithTheRedGroup()
        {
            Assert.That(Plan("F2r F2r F1b", "C57"), Is.EqualTo("")); Assert.That(Plan("F2r F2r F2r F1b", "C57"), Is.EqualTo("c1:C57:80")); Assert.That(Plan("F2r F2r F2r F2r F1b", "C57"), Is.EqualTo("c1:C57:100"));
            Assert.That(Plan("F2r F2r F2r F2r F2r F2r F2r F2r", "C57"), Is.EqualTo("c1:C57:180"), "0.8 + 5 x 0.2"); Assert.That(Plan("F2r F2r F2r F2r F2r F2r F2r F2r", "C57 C146"), Is.EqualTo("c1:C57:180"), "nine count as eight");
            Assert.That(Plan("F2r F2r F2r F1b", "C57 C146"), Is.EqualTo("c1:C57:100")); Assert.That(Plan("F2r F2r F1b", "C57 C73", "F4r"), Is.EqualTo("c1:C57:80")); Assert.That(Plan("F2r F2r F2r F2r F1b", "C57:2"), Is.EqualTo("c1:C57:100"));
            var grown = V117Hand.Snapshot(cfg, "F2r F1b", "C57"); grown.equippedControllers[0].state.growth = 120; Assert.That(ScoreCalculator.Evaluate(grown, cfg).score, Is.EqualTo("9"), "3 x (1 + 1 + 1.2) = 9.6");
        }

        /// <summary>R-9, 3.6: a real C46 doubles what this submission makes the card on its right grow. C81 grows by 1 on three
        /// different pips, C161 by 0.25 for each other card that grows.</summary>
        [Test] public void V12_C46DoublesTheGrowthOfTheCardOnItsRight()
        {
            const string dice = "F1r F3b F6b";
            Assert.That(Plan(dice, "C46 C81"), Is.EqualTo("c2:C81:200")); Assert.That(Plan(dice, "C46:2 C81"), Is.EqualTo("c2:C81:200"), "a diamond doubles too"); Assert.That(Plan(dice, "C46 C81:2"), Is.EqualTo("c2:C81:200"));
            Assert.That(Plan(dice, "C81 C46"), Is.EqualTo("c1:C81:100"), "nothing on its right"); Assert.That(Plan(dice, "C46 C10 C81"), Is.EqualTo("c3:C81:100"), "only the next card"); Assert.That(Plan(dice, "C46 C46 C81"), Is.EqualTo("c3:C81:200"), "once: only one card stands on its left");
            Assert.That(Plan("F3b F3r", "C46 C81"), Is.EqualTo(""), "no growth, nothing to double");
            Assert.That(Plan(dice, "C41 C46 C81"), Is.EqualTo("c3:C81:200"), "3.6-a: the mimic is no real C46"); Assert.That(Plan(dice, "C46 C41 C81"), Is.EqualTo("c3:C81:100"), "the mimic on its right grows nothing");
            Assert.That(Plan(dice, "C46 C81", edit: s => s.disabledControllerIds = new[] { "c1" }), Is.EqualTo("c2:C81:100"), "disabled");
            // 3.6-d: C161 counts the cards that grew, not how much; on the right of C46 its own growth doubles.
            Assert.That(Plan(dice, "C46 C81 C161"), Is.EqualTo("c2:C81:200 c3:C161:25")); Assert.That(Plan(dice, "C81 C46 C161"), Is.EqualTo("c1:C81:100 c3:C161:50")); Assert.That(Plan(dice, "C46 C161 C81"), Is.EqualTo("c2:C161:50 c3:C81:100"));
            // A halving is no growth; the trait is no card.
            Action<SubmissionSnapshot> pairBefore = s => s.previousPrimaryHandId = "pair";
            Assert.That(Plan("F1r F3b", "C46 C54", edit: pairBefore), Is.EqualTo("c2:C54:half")); Assert.That(Plan("F3r F3b", "C46 C54", edit: pairBefore), Is.EqualTo("c2:C54:20"));
            Assert.That(Plan(dice, "C46 C10", trait: V117Hand.Trait("C81")), Is.EqualTo("TRAIT:C81:100"));
            // Its own bonus stays: 10 x (1 + 2 + 5 + 1) with C81 grown once.
            var snap = V117Hand.Snapshot(cfg, dice, "C46 C81"); snap.equippedControllers[1].state.growth = 100; Assert.That(ScoreCalculator.Evaluate(snap, cfg).score, Is.EqualTo("210"), "C81 adds to the hand: 10 x (1 + 5 + 1) x (1 + 2)");
        }

        /// <summary>R-7: C07 copies the first die on the last submission too while C102 acts; the plan names the dice.</summary>
        [Test] public void V12_C102MakesC07CopyOnTheLastSubmission()
        {
            Func<string, string, Action<SubmissionSnapshot>, string> copied = (dice, cards, edit) => { var snap = V117Hand.Snapshot(cfg, dice, cards); edit?.Invoke(snap); var plan = ScoreCalculator.Evaluate(snap, cfg).afterScorePlan; Assert.That(plan.copyFirstToSecond, Is.EqualTo(plan.copyFirstToIndices.Length > 0)); return Join(plan.copyFirstToIndices); };
            Assert.That(copied("F5b F2r", "C102 C07", Last), Is.EqualTo("1")); Assert.That(copied("F5b F2r", "C102 C07", null), Is.EqualTo("")); Assert.That(copied("F5b F2r", "C07", Last), Is.EqualTo(""), "without C102"); Assert.That(copied("F5b F2r", "C07", First), Is.EqualTo("1"));
            Assert.That(copied("F5b F2r F1b", "C102 C07", Last), Is.EqualTo(""), "a one-star C07 needs two dice"); Assert.That(copied("F5b F2r F1b", "C102 C07:2", Last), Is.EqualTo("1,2")); Assert.That(copied("F5b F2r", "C102 C07", Only), Is.EqualTo("1"));
        }

        /// <summary>3.5: the snapshot carries the items held and used up as one number; C135 adds 25 (100) for each to the hand.</summary>
        [Test] public void V12_C135AddsForEveryItemOfTheSnapshot()
        {
            Func<string, int, string> score = (cards, items) => { var snap = V117Hand.Snapshot(cfg, "F5b F2r", cards); snap.inventoryCount = items; return ScoreCalculator.Evaluate(snap, cfg).score; };
            Assert.That(score("C135", 0), Is.EqualTo("7")); Assert.That(score("C135", 1), Is.EqualTo("32")); Assert.That(score("C135", 3), Is.EqualTo("82")); Assert.That(score("C135:2", 3), Is.EqualTo("307"));
        }
    }
}
