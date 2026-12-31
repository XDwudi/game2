using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.7 R1 (docs/specs/v117/RULES_DELTA.md 2): eight-sided dice in the session. What changes a die keeps to the highest
    /// pip of its kind, C07 turns a die into the other kind, the items and C137 read the kinds that are there, the shop and
    /// C116 make eight-sided dice only for a set that sells them. Every number is worked out by hand from the rule text. A hand
    /// is written as "E7 F3": the eight-sided standard die lying on its side 7, then a six-sided one on its side 3.
    /// </summary>
    public sealed class V117DiceSessionTests : SessionTestSupport
    {
        private static readonly string[] SixIds = { "F01", "F02", "F03", "F04", "F05", "F06" }, EightIds = { "E01", "E02", "E03", "E04", "E05", "E06", "E07", "E08" };
        private static string[] Words(string text) => (text ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        private static uint SeedFor(params int[] rangeTicketPairs)
        {
            for (uint seed = 1; seed < 20000000; seed++)
            {
                var rng = new GameRng(seed); bool match = true;
                for (int i = 0; match && i < rangeTicketPairs.Length; i += 2) match = rng.NextIndex(rangeTicketPairs[i]) == rangeTicketPairs[i + 1];
                if (match) return seed;
            }
            throw new InvalidOperationException("No seed found.");
        }
        private DieInstance Die(char prefix, int serial)
        {
            var d = DiceFactory.CreateStandard(cfg, serial); if (prefix == 'E') d.faces = DiceFactory.StandardFaces(cfg.DieKind("d8")); return d;
        }
        private static FaceState Side(DieInstance d, int number) => d.faces.Single(f => f.faceId.EndsWith("0" + number, StringComparison.Ordinal));
        private static FaceState Side(GameSession s, int die, int number) => Side(s.State.dice.Single(d => d.dieId == "D00" + die), number);
        private static int[] Pips(DieInstance d) => d.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => f.permanentPip).ToArray();
        private static int[] Pips(GameSession s, int die) => Pips(s.State.dice.Single(d => d.dieId == "D00" + die));
        private static void Paint(DieInstance d, params int[] pips) { for (int i = 0; i < pips.Length; i++) Side(d, i + 1).permanentPip = pips[i]; }
        /// <summary>Cards by id, ":2" for a diamond.</summary>
        private void Hold(RunState x, string cards) { var ids = Words(cards); Equip(x, ids.Select(c => c.Split(':')[0]).ToArray()); for (int i = 0; i < ids.Length; i++) if (ids[i].Contains(":")) x.controllers[i].star = 2; }
        /// <summary>The first hand of stage 1 of a debug run, rolled out to these dice (D001 on): the first `locked` are locked in
        /// order (all of them when it is negative), no roll is left. The edit runs before the results are read off the dice.</summary>
        private GameSession Deal(string dice, string cards = "", int locked = -1, Action<RunState> edit = null)
        {
            var s = Edit(New(), x => Hold(x, cards)); Do(s, CommandKind.StartStage); var words = Words(dice); int n = locked < 0 ? words.Length : locked;
            return Edit(s, x =>
            {
                x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.dice.Clear(); x.hand.currentResults.Clear(); x.hand.orderedLockedIds.Clear();
                for (int i = 0; i < words.Length; i++) x.dice.Add(Die(words[i][0], i + 1)); x.nextDieSerial = words.Length + 1; edit?.Invoke(x);
                for (int i = 0; i < words.Length; i++)
                {
                    var up = Side(x.dice[i], words[i][1] - '0'); x.hand.currentResults.Add(new DieHandState { dieId = x.dice[i].dieId, currentFaceId = up.faceId, currentPip = up.permanentPip, currentColor = up.baseColor, hasRolled = true, isLocked = i < n });
                    if (i < n) x.hand.orderedLockedIds.Add(x.dice[i].dieId);
                }
            });
        }
        /// <summary>The hand in progress reaches the target and the stage ends (the settlement of stage 1).</summary>
        private CommandResult Settle(ref GameSession s, Action<RunState> edit = null) { s = Edit(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; edit?.Invoke(x); }); return Do(s, CommandKind.EndStage); }
        private static RandomRecord[] Draws(CommandResult r, params string[] kinds) => r.receipt.randomResults.Where(x => kinds.Contains(x.kind)).ToArray();
        private static string FaceText(FaceState f) => f.faceId + ":" + f.permanentPip + f.baseColor[0] + f.baseWeight + f.texture + (f.isGold ? "$" : "");

        // ---- 2.2-a: each kind has its own highest pip ----

        [Test] public void V117_EngravingStopsAtTheHighestPipOfTheKind()
        {
            var s = Edit(Shop(), x => { x.gold = 100; x.dice[1].faces = Die('E', 1).faces; });
            Assert.That(s.LegalUpgradeFaces("U08", "D001"), Is.EqualTo(new[] { "F01", "F02", "F03", "F04", "F05" })); Assert.That(s.LegalUpgradeFaces("U08", "D002"), Is.EqualTo(new[] { "E01", "E02", "E03", "E04", "E05", "E06", "E07" }));
            // Engraving a 7, then the 8 that comes of it; a 6 of an eight-sided die goes to 7; a 6 of a six-sided one stays.
            Do(s, CommandKind.CustomDieUpgrade, c => { c.upgradeId = "U08"; c.targetDieId = "D002"; c.targetFaceIds = new[] { "E06", "E07" }; }); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 7, 8, 8 }));
            var again = Edit(s, x => x.shop.selfDieUpgradeUsed = 0); Assert.That(again.LegalUpgradeFaces("U08", "D002"), Is.EqualTo(new[] { "E01", "E02", "E03", "E04", "E05", "E06" }));
            Assert.That(again.CustomDieUpgradeError("U08", "D002", new[] { "E07" }), Is.EqualTo(GameSession.UpgradeTargetRejected)); Assert.That(again.CustomDieUpgradeError("U08", "D001", new[] { "F06" }), Is.EqualTo(GameSession.UpgradeTargetRejected)); Assert.That(again.CustomDieUpgradeError("U08", "D001", new[] { "F05" }), Is.Null);
            // The mirror of an eight-sided die writes the opposite side: 2 lies opposite 7 (2.1-b).
            Do(again, CommandKind.CustomDieUpgrade, c => { c.upgradeId = "U11"; c.targetDieId = "D002"; c.targetFaceIds = new[] { "E02" }; }); Assert.That(FaceText(Side(again, 2, 7)), Is.EqualTo("E07:2b1none")); Assert.That(Pips(again, 2), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 7, 2, 8 }));
        }

        [Test] public void V117_C36AndC37KeepToTheKind()
        {
            var s = Deal("E8 E7 F6", "C36"); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 8).permanentPip, Side(s, 2, 7).permanentPip, Side(s, 3, 6).permanentPip), Is.EqualTo((8, 8, 6)));
            s = Deal("F5 F6 E6", "C36"); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 5).permanentPip, Side(s, 2, 6).permanentPip, Side(s, 3, 6).permanentPip), Is.EqualTo((6, 6, 7)));
            // The diamond adds 3 to every submitted die: 6 + 3 stops at 8, 4 + 3 = 7 on both kinds becomes 6 on the six-sided one.
            s = Deal("E6 F4 E4 E1", "C36:2"); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 6).permanentPip, Side(s, 2, 4).permanentPip, Side(s, 3, 4).permanentPip, Side(s, 4, 1).permanentPip), Is.EqualTo((8, 6, 7, 4)));
            s = Deal("E8 F6 E1", "C37"); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 8).permanentPip, Side(s, 2, 6).permanentPip, Side(s, 3, 1).permanentPip), Is.EqualTo((7, 5, 1)));
        }

        [Test] public void V117_C126KeepsToTheKind()
        {
            var s = Deal("F1 E7 F5 E3 E8", "C126", 1); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 1).permanentPip, Side(s, 2, 7).permanentPip, Side(s, 3, 5).permanentPip, Side(s, 4, 3).permanentPip, Side(s, 5, 8).permanentPip), Is.EqualTo((1, 8, 6, 5, 8)));
            s = Deal("F1 E3 F2 E1", "C126:2", 1); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 1).permanentPip, Side(s, 2, 3).permanentPip, Side(s, 3, 2).permanentPip, Side(s, 4, 1).permanentPip), Is.EqualTo((1, 8, 6, 8)));
        }

        /// <summary>C120: the three lowest faces of each permanent die that can still rise, +1; the diamond does it four times.</summary>
        [Test] public void V117_C120KeepsToTheKind()
        {
            Action<RunState> dice = x => { Paint(x.dice[1], 8, 7, 8, 8, 8, 8, 7, 8); Paint(x.dice[2], 6, 6, 6, 5, 6, 6); };
            var s = Deal("E1 E1 F1 F1", "C120", 1, dice); Settle(ref s);
            Assert.That(Pips(s, 1), Is.EqualTo(new[] { 2, 3, 4, 4, 5, 6, 7, 8 })); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 8, 8, 8, 8, 8, 8, 8, 8 })); Assert.That(Pips(s, 3), Is.EqualTo(new[] { 6, 6, 6, 6, 6, 6 })); Assert.That(Pips(s, 4), Is.EqualTo(new[] { 2, 3, 4, 4, 5, 6 }));
            // 1 2 3 4 5 6 7 8 -> 2 3 4 4.. -> 3 4 5 4 (2, 3 and the first 4) -> 4 (E01), 5 (E02, the first 4), 5 (E04) -> 5 (E01), 6 (E02, the first 5), 6 (E03).
            s = Deal("E1 E1 F1", "C120:2", 1, x => { Paint(x.dice[1], 7, 7, 7, 7, 8, 8, 8, 8); Paint(x.dice[2], 6, 6, 6, 6, 6, 5); }); Settle(ref s);
            Assert.That(Pips(s, 1), Is.EqualTo(new[] { 5, 6, 6, 5, 5, 6, 7, 8 })); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 8, 8, 8, 8, 8, 8, 8, 8 })); Assert.That(Pips(s, 3), Is.EqualTo(new[] { 6, 6, 6, 6, 6, 6 }));
            s = Deal("E1 F1", "C121", 1); Settle(ref s); Assert.That(Pips(s, 1), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 5, 6, 7 })); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 2, 3, 3, 4, 5 }));
        }

        /// <summary>C115 on golden red faces: the other colour is always possible, the engraving below the highest pip of the kind.</summary>
        [Test] public void V117_C115EngravesUpToTheHighestPipOfTheKind()
        {
            bool eight = false, seven = false, six = false, engraved = false;
            for (uint seed = 1; seed <= 60; seed++)
            {
                var s = Deal("E1 F1", "C115", 1, x => { foreach (var f in x.dice.SelectMany(d => d.faces)) { f.baseColor = "red"; f.isGold = true; } x.effectRngState = new GameRng(seed * 7919).State; });
                var before = s.State; var r = Settle(ref s); var faces = Draws(r, "C115Face"); var upgrades = Draws(r, "C115Upgrade");
                Assert.That(faces.Select(f => f.range), Is.EqualTo(new[] { 14, 13, 12 })); Assert.That(upgrades.Length, Is.EqualTo(3));
                for (int i = 0; i < 3; i++)
                {
                    var key = faces[i].rawValue.Split('/'); var old = before.dice.Single(d => d.dieId == key[0]).faces.Single(f => f.faceId == key[1]); var now = s.State.dice.Single(d => d.dieId == key[0]).faces.Single(f => f.faceId == key[1]); int highest = key[1][0] == 'E' ? 8 : 6;
                    Assert.That(upgrades[i].range, Is.EqualTo(old.permanentPip == highest ? 1 : 2), key[1]); Assert.That(now.permanentPip, Is.EqualTo(old.permanentPip + (upgrades[i].rawValue == "U08" ? 1 : 0)));
                    eight |= key[1] == "E08"; six |= key[1] == "F06"; seven |= key[1] == "E07"; engraved |= key[1] == "E07" && upgrades[i].rawValue == "U08";
                }
            }
            Assert.That(eight && seven && six && engraved, Is.True, "every edge case came up");
        }

        // ---- 2.2-b: C127 ----

        [Test] public void V117_C127WritesAtMostTheHighestPipOfTheTarget()
        {
            var s = Deal("E8 F3", "C127", -1, x => { Side(x.dice[0], 8).isGold = true; Side(x.dice[0], 8).texture = "smooth"; }); Do(s, CommandKind.Submit);
            var written = Side(s, 2, 3); Assert.That((written.permanentPip, written.baseColor, written.isGold, written.texture), Is.EqualTo((6, "blue", true, "smooth"))); Assert.That(s.State.dice[1].faces.Select(f => f.faceId), Is.EqualTo(SixIds), "only the side changes, not the kind"); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 2, 6, 4, 5, 6 }));
            s = Deal("E7 F2", "C127"); Do(s, CommandKind.Submit); Assert.That((Side(s, 2, 2).permanentPip, Side(s, 2, 2).baseColor), Is.EqualTo((6, "red")));
            s = Deal("F5 E8", "C127"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 7, 5 }));
            s = Deal("E8 E1 F1 E2", "C127:2"); Do(s, CommandKind.Submit); Assert.That((Side(s, 2, 1).permanentPip, Side(s, 3, 1).permanentPip, Side(s, 4, 2).permanentPip), Is.EqualTo((8, 6, 8)));
        }

        // ---- 2.2-c: C07 across the kinds ----

        [Test] public void V117_C07TurnsTheSecondDieIntoTheKindOfTheFirst()
        {
            foreach (bool eightFirst in new[] { true, false })
            {
                var s = Deal(eightFirst ? "E7 F3" : "F3 E7", "C07", -1, x => { var f = x.dice[0]; Side(f, 2).texture = "smooth"; Side(f, 5).isGold = true; Side(f, 5).baseWeight = 2; Side(f, 6).permanentPip = 1; f.isGlass = true; x.dice[1].dataRevision = 4; x.effectRngState = SeedFor(100, 99); });
                var first = s.State.dice[0]; var r = Do(s, CommandKind.Submit); var second = s.State.dice[1]; int sides = eightFirst ? 8 : 6;
                Assert.That(second.faces.Select(f => f.faceId), Is.EqualTo(eightFirst ? EightIds : SixIds)); Assert.That(second.faces.Select(FaceText), Is.EqualTo(first.faces.Select(FaceText)));
                Assert.That((second.dieId, second.createdSerial, second.lifetime, second.isGlass, second.dataRevision), Is.EqualTo(("D002", 2, "permanent", true, 5)), "number, serial and lifetime stay");
                // Every face that came is one rewrite: it carries the mark and counts for the card.
                Assert.That(second.faces.All(f => f.cultivated), Is.True); Assert.That(s.State.dice[0].faces.Any(f => f.cultivated), Is.False); Assert.That(s.State.controllers[0].state.cultivationFacesChanged, Is.EqualTo(sides));
                Assert.That(r.receipt.effects.Count(e => e.kind == "FaceCultivated" && e.sourceId == "C07" && e.dieId == "D002"), Is.EqualTo(sides)); Assert.That(r.receipt.effects.Count(e => e.kind == "DieCopied"), Is.EqualTo(1));
                Assert.That(() => new GameSession(cfg, new MemorySaveStore(), s.State), Throws.Nothing);
            }
        }
        /// <summary>The die of this hand's record then shows the side the first die shows. The hand is still there when the last
        /// submission has not reached the target.</summary>
        [Test] public void V117_AfterC07TheHandShowsTheFirstDiesSide()
        {
            foreach (string dice in new[] { "E7 F3", "F3 E7" })
            {
                var s = Deal(dice, "C07", -1, x => { x.stage.remainingSubmissions = 1; x.stage.target = "99999999"; }); Do(s, CommandKind.Submit); Assert.That(s.State.phase, Is.EqualTo("RunFailed")); var results = s.State.hand.currentResults;
                Assert.That((results[1].dieId, results[1].currentFaceId, results[1].currentPip, results[1].currentColor), Is.EqualTo(("D002", results[0].currentFaceId, results[0].currentPip, results[0].currentColor)), dice);
                Assert.That(results[1].currentFaceId, Is.EqualTo(dice[0] == 'E' ? "E07" : "F03"));
            }
        }
        [Test] public void V117_C07WithinAKindCopiesFaceByFace()
        {
            var s = Deal("E7 E3", "C07", -1, x => { Side(x.dice[0], 5).permanentPip = 8; Side(x.dice[0], 1).texture = "rough"; }); var first = s.State.dice[0]; Do(s, CommandKind.Submit);
            Assert.That(s.State.dice[1].faces.Select(FaceText), Is.EqualTo(first.faces.Select(FaceText))); Assert.That(s.State.dice[1].faces.Where(f => f.cultivated).Select(f => f.faceId), Is.EqualTo(new[] { "E01", "E05" }), "only what really changed"); Assert.That(s.State.controllers[0].state.cultivationFacesChanged, Is.EqualTo(2));
        }
        [Test] public void V117_ADiamondC07TurnsEveryOtherDie()
        {
            // D002 and D003 change kind (8 faces each), D004 only its side 5 (5 -> 8): 17 rewrites.
            var s = Deal("E7 F3 F4 E2", "C07:2", -1, x => Side(x.dice[0], 5).permanentPip = 8); Do(s, CommandKind.Submit); foreach (int die in new[] { 2, 3, 4 }) Assert.That(Pips(s, die), Is.EqualTo(new[] { 1, 2, 3, 4, 8, 6, 7, 8 }), "D00" + die);
            Assert.That(s.State.dice.Skip(1).Select(d => d.faces.Count(f => f.cultivated)), Is.EqualTo(new[] { 8, 8, 1 })); Assert.That(s.State.controllers[0].state.cultivationFacesChanged, Is.EqualTo(Math.Min(17, cfg.cultivationFacesPerSaleBonus * cfg.cultivationMaxSaleBonus)));
        }
        /// <summary>A temporary die stays temporary; its faces are no permanent rewrite and carry no mark.</summary>
        [Test] public void V117_C07OnATemporaryDie()
        {
            foreach (string dice in new[] { "E7 F3", "F3 E7" })
            {
                var s = Deal(dice, "C07", -1, x => { x.dice[1].lifetime = "stage_temporary"; x.dice[1].createdStageId = x.stage.stageId; }); Do(s, CommandKind.Submit); var second = s.State.dice[1];
                Assert.That(second.faces.Length, Is.EqualTo(dice[0] == 'E' ? 8 : 6)); Assert.That(second.lifetime, Is.EqualTo("stage_temporary")); Assert.That(second.faces.Any(f => f.cultivated), Is.False); Assert.That(s.State.controllers[0].state.cultivationFacesChanged, Is.Zero);
            }
        }
        /// <summary>
        /// The other face effects of the same submission on a die C07 has just turned. RULES_DELTA 2.2 does not say it; this is
        /// the reading listed in docs/specs/v117/R1_NOTES.md: what was planned for the side that was up lands on the side that is
        /// up now, for its opposite on the opposite of that, and the highest pip is the new kind's.
        /// </summary>
        [Test] public void V117_LaterChangesOfTheSameHandLandOnTheTurnedDie()
        {
            var s = Deal("E7 F6", "C07 C36"); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 7).permanentPip, Side(s, 2, 7).permanentPip), Is.EqualTo((8, 8)), "copied first, then +1 up to 8");
            s = Deal("F6 E7", "C07 C36"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }), "6 is the highest now");
            s = Deal("E7 F2", "C07 C122:2"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 5, 3, 4, 5, 6, 5, 8 }), "5 on the side up (7) and on its opposite (2)");
            s = Deal("E8 F3", "C07 C127"); Do(s, CommandKind.Submit); Assert.That(Side(s, 2, 8).permanentPip, Is.EqualTo(8), "C127 writes the first die's 8");
            s = Deal("E7 F2", "C07 C38"); Do(s, CommandKind.Submit); Assert.That((Side(s, 1, 7).baseColor, Side(s, 2, 7).baseColor), Is.EqualTo(("blue", "blue")));
        }

        // ---- 2.2-d, 2.2-e ----

        [Test] public void V117_C123OnSevenAndEight()
        {
            var s = Deal("E7 E8 F6 F5 E4", "C123"); Do(s, CommandKind.Submit); Assert.That(new[] { Side(s, 1, 7), Side(s, 2, 8), Side(s, 3, 6), Side(s, 4, 5), Side(s, 5, 4) }.Select(f => f.permanentPip), Is.EqualTo(new[] { 5, 6, 4, 3, 3 }));
            // The diamond moves the opposite side too: 2 stays under the 7, 1 rises under the 8, 3 stays under the 6.
            s = Deal("E7 E8 E6", "C123:2"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 1), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6, 5, 8 })); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 2, 2, 3, 4, 5, 6, 7, 6 })); Assert.That(Pips(s, 3), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 4, 7, 8 }));
        }
        [Test] public void V117_C119DiamondRewritesTheWholeEightSidedDie()
        {
            var s = Deal("E7 F1 E3", "C119:2"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 1), Is.EqualTo(Enumerable.Repeat(7, 8))); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 })); Assert.That(Pips(s, 3), Is.EqualTo(Enumerable.Repeat(3, 8)));
            s = Deal("E8 F2", "C119"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 1), Is.EqualTo(new[] { 8, 8, 3, 4, 5, 6, 7, 8 })); Assert.That(Pips(s, 2), Is.EqualTo(new[] { 2, 2, 2, 4, 5, 6 }));
            s = Deal("F6 E4", "C119:2"); Do(s, CommandKind.Submit); Assert.That(Pips(s, 1), Is.EqualTo(Enumerable.Repeat(6, 6))); Assert.That(Pips(s, 2), Is.EqualTo(Enumerable.Repeat(4, 8)));
        }

        // ---- 2.3-c, 2.3-d: the items ----

        private GameSession BeforeRoll(string dice, string item, out string id, Action<RunState> edit = null)
        {
            string added = null; var words = Words(dice); var s = Edit(New(), x => { x.dice.Clear(); for (int i = 0; i < words.Length; i++) x.dice.Add(Die(words[i][0], i + 1)); x.nextDieSerial = words.Length + 1; added = AddItem(x, item); edit?.Invoke(x); }); Do(s, CommandKind.StartStage); id = added; return s;
        }
        private CommandResult Use(GameSession s, string item, string[] dice = null, params int[] pips) { var c = Command(s, CommandKind.UseItem); c.itemInstanceId = item; c.dieIds = dice; c.targetPips = pips; return s.Execute(c); }

        [Test] public void V117_I03ReachesTheHighestPipOfEachDie()
        {
            var s = BeforeRoll("E F E F", "I03", out string item); var pair = new[] { "D001", "D002" };
            Assert.That(Use(s, item, pair, 8, 7).error, Is.EqualTo("目标点数必须为1至6。")); Assert.That(Use(s, item, pair, 9, 6).error, Is.EqualTo("目标点数必须为1至8。")); Assert.That(Use(s, item, pair, 0, 6).error, Is.EqualTo("目标点数必须为1至8。")); Assert.That(Use(s, item, new[] { "D002", "D004" }, 6, 8).error, Is.EqualTo("目标点数必须为1至6。"));
            Assert.That(s.State.inventory.Count, Is.EqualTo(1)); Assert.That(s.State.hand.hasRolled, Is.False);
            Assert.That(Use(s, item, pair, 8, 6).accepted, Is.True); var results = s.State.hand.currentResults.ToDictionary(r => r.dieId); Assert.That((results["D001"].currentPip, results["D002"].currentPip, results["D001"].remoteOverride), Is.EqualTo((8, 6, true))); Assert.That(s.State.inventory, Is.Empty);
            s = BeforeRoll("E E", "I03", out item); Assert.That(Use(s, item, pair, 7, 1).accepted, Is.True); Assert.That(s.State.hand.currentResults.Select(r => r.currentPip), Is.EqualTo(new[] { 7, 1 }));
            Lock(s, "D001", "D002"); Do(s, CommandKind.Submit); Assert.That(s.State.lastSubmission.snapshot.dice.Select(d => d.currentPip), Is.EqualTo(new[] { 7, 1 }), "an asked pip counts whatever side is up");
        }

        [Test] public void V117_I04LooksForTheHighestPipOfTheKind()
        {
            var s = BeforeRoll("E E", "I04", out string item, x => { foreach (var d in x.dice) Side(d, 8).permanentPip = 6; }); Assert.That(Use(s, item).error, Is.EqualTo(GameSession.NoHighestFace), "6 and 7 are not the highest of an eight-sided die");
            s = BeforeRoll("E F", "I04", out item, x => Side(x.dice[0], 8).permanentPip = 6); Assert.That(Use(s, item).accepted, Is.True, "the six-sided die has a 6");
            Assert.That(s.ProbabilityUnits("D001"), Is.EqualTo(Enumerable.Repeat(125000, 8))); Assert.That(s.ProbabilityUnits("D002"), Is.EqualTo(new[] { 153846, 153846, 153846, 153846, 153846, 230770 }));
            s = BeforeRoll("E F", "I04", out item, x => Side(x.dice[1], 6).permanentPip = 5); Assert.That(Use(s, item).accepted, Is.True); Assert.That(s.ProbabilityUnits("D001"), Is.EqualTo(new[] { 117647, 117647, 117647, 117647, 117647, 117647, 117647, 176471 })); Assert.That(s.ProbabilityUnits("D002"), Is.EqualTo(new[] { 166667, 166667, 166667, 166667, 166666, 166666 }));
            s = BeforeRoll("F F", "I04", out item, x => { foreach (var d in x.dice) Side(d, 6).permanentPip = 5; }); Assert.That(Use(s, item).error, Is.EqualTo(GameSession.NoHighestFace));
        }

        // ---- 2.4-b: the star pip of C137 ----

        // v1.2 (RULES_DELTA v12 3.4; T-208): the candidates are the pips printed most often. Two six-sided dice and one eight-sided
        // one print 1 to 6 three times and 7 and 8 once, so the range is 6; only eight-sided dice alone still reach 8.
        [Test] public void V117_TheStarPipReachesTheHighestPipAmongTheDice()
        {
            Func<string, RandomRecord> star = dice => { var words = Words(dice); var s = Edit(New(), x => { Hold(x, "C137"); x.dice.Clear(); for (int i = 0; i < words.Length; i++) x.dice.Add(Die(words[i][0], i + 1)); x.nextDieSerial = words.Length + 1; }); var trace = Draws(Do(s, CommandKind.StartStage), "C137Star").Single(); Assert.That(s.State.controllers[0].state.starPip, Is.EqualTo(trace.rawTicket + 1)); return trace; };
            Assert.That((star("F F F").range, star("F E F").range, star("E E").range), Is.EqualTo((6, 6, 8)));
            // A star of 7 or 8 outlives the eight-sided die it was drawn for; more than 8 is no pip.
            var stage = Deal("F1 F2", "C137", -1, x => x.controllers[0].state.starPip = 8); Assert.That(stage.State.controllers[0].state.starPip, Is.EqualTo(8)); Assert.That(() => Deal("E1 E2", "C137", -1, x => x.controllers[0].state.starPip = 9), Throws.Exception);
        }

        // ---- 2.5-a to 2.5-d: random dice ----

        private GameSession NewSet(string set, uint seed) { var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = seed; c.startingSetId = set; }); return s; }
        /// <summary>The stage in progress of a normal run reaches its target; it is settled and left for the shop.</summary>
        private CommandResult Clear(ref GameSession s, out CommandResult settled)
        {
            Do(s, CommandKind.StartStage); s = EditNormal(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; if (ExactScoreMath.Compare(x.stage.score, x.highestHandScore) > 0) x.highestHandScore = x.stage.score; if (x.submissionOrdinalGlobal == 0) x.submissionOrdinalGlobal = 1; });
            settled = Do(s, CommandKind.EndStage); return Do(s, CommandKind.Continue);
        }
        private void Leave(GameSession s) { if (s.IsLootPending) Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.groupId == "LOOT" && o.category == "gold").offerId); Do(s, CommandKind.LeaveShop); }
        /// <summary>One made die against its own draws, in the order the rules give them.</summary>
        private void CheckMade(DieInstance die, RandomRecord[] draws, ref int at, bool kinds, HashSet<string> seen)
        {
            var w = cfg.generation.newDieTemplateWeights; var template = draws[at++]; Assert.That((template.kind, template.range), Is.EqualTo(("DieTemplate", 100))); string form = template.rawTicket < w.random ? "random" : template.rawTicket < w.random + w.low ? "low" : "high"; bool eight = false;
            if (kinds) { var kind = draws[at++]; Assert.That((kind.kind, kind.sourceId, kind.range), Is.EqualTo(("DieKind", "O03", 100))); eight = kind.rawTicket + 1 <= 50; Assert.That(kind.appliedValue, Is.EqualTo(eight ? "d8" : "d6")); }
            Assert.That(die.faces.Select(f => f.faceId), Is.EqualTo(eight ? EightIds : SixIds)); int low = form == "high" ? eight ? 5 : 4 : 1, range = form == "random" ? eight ? 8 : 6 : eight ? 4 : 3;
            foreach (var f in die.faces)
            {
                var pip = draws[at++]; var color = draws[at++]; Assert.That((pip.kind, pip.sourceId, pip.range), Is.EqualTo(("DiePip", f.faceId, range))); Assert.That((color.kind, color.sourceId, color.range), Is.EqualTo(("DieColor", f.faceId, 100)));
                Assert.That((f.permanentPip, f.baseColor, f.texture, f.isGold, f.baseWeight), Is.EqualTo((low + pip.rawTicket, color.rawTicket < 40 ? "red" : "blue", "none", false, 1)));
            }
            seen.Add((eight ? "d8 " : "d6 ") + form);
        }
        private static readonly string[] DieDraws = { "DieTemplate", "DieKind", "DiePip", "DieColor" };

        [Test] public void V117_TheShopMakesEightSidedDiceForTheOctSet()
        {
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                var s = NewSet("oct", seed); var r = Clear(ref s, out _); var offers = s.State.shop.offers.Where(o => o.category == "new_die").ToArray(); var draws = Draws(r, DieDraws); int at = 0; Assert.That(draws.All(d => d.stream == "shop"), Is.True); Assert.That(offers, Is.Not.Empty);
                foreach (var o in offers) { CheckMade(o.die, draws, ref at, true, seen); Assert.That(o.basePrice, Is.EqualTo(s.QuoteNewDie(o.die))); }
                Assert.That(at, Is.EqualTo(draws.Length));
            }
            Assert.That(seen.OrderBy(x => x, StringComparer.Ordinal), Is.EqualTo(new[] { "d6 high", "d6 low", "d6 random", "d8 high", "d8 low", "d8 random" }));
        }
        /// <summary>2.5-a: a set that sells none draws no ticket for the kind.</summary>
        [Test] public void V117_TheOtherSetsDrawNothingForTheKind()
        {
            foreach (string set in new[] { "std", "red", "elite", "ladder", "pairs", "gold" })
                for (uint seed = 1; seed <= 6; seed++)
                {
                    var seen = new HashSet<string>(); var s = NewSet(set, seed); var r = Clear(ref s, out _); var draws = Draws(r, DieDraws); int at = 0; foreach (var o in s.State.shop.offers.Where(o => o.category == "new_die")) CheckMade(o.die, draws, ref at, false, seen); Assert.That(at, Is.EqualTo(draws.Length)); Assert.That(seen, Is.Not.Empty);
                }
        }
        /// <summary>C116 makes its die the same way, from the effect stream; what the run then holds is a legal normal run.</summary>
        [Test] public void V117_C116MakesDiceOfTheSet()
        {
            foreach (string set in new[] { "oct", "std" })
            {
                var seen = new HashSet<string>();
                for (uint seed = 1; seed <= 12; seed++)
                {
                    var s = EditNormal(NewSet(set, seed), x => Hold(x, "C116:2")); for (int i = 0; i < 2; i++) { Clear(ref s, out _); Leave(s); } int had = s.State.dice.Count; Clear(ref s, out var settled);
                    var draws = Draws(settled, DieDraws); int at = 0; Assert.That(draws.All(d => d.stream == "effect"), Is.True); foreach (var d in s.State.dice.Skip(had)) CheckMade(d, draws, ref at, set == "oct", seen); Assert.That(at, Is.EqualTo(draws.Length)); Assert.That(s.State.dice.Count, Is.EqualTo(8), "room for three of the four"); Assert.That(s.State.isDebug, Is.False);
                }
                Assert.That(seen.Count, Is.EqualTo(set == "oct" ? 6 : 3));
            }
        }
        /// <summary>2.5-d: 3 gold, +1 each from 40 up, 22 down, three alike and six of a colour.</summary>
        [Test] public void V117_ThePriceOfAnEightSidedDie()
        {
            var s = New(); Func<string, int, int> price = (pips, red) => { var d = Die(pips.Length == 8 ? 'E' : 'F', 1); for (int i = 0; i < pips.Length; i++) { Side(d, i + 1).permanentPip = pips[i] - '0'; Side(d, i + 1).baseColor = i < red ? "red" : "blue"; } return s.QuoteNewDie(d); };
            Assert.That(price("12345678", 3), Is.EqualTo(3), "36, two alike at most, 3 and 5"); Assert.That(price("12345678", 2), Is.EqualTo(4), "six blue"); Assert.That(price("12345678", 6), Is.EqualTo(4), "six red"); Assert.That(price("12345678", 5), Is.EqualTo(3));
            Assert.That(price("12885672", 4), Is.EqualTo(3), "39"); Assert.That(price("13885672", 4), Is.EqualTo(4), "40"); Assert.That(price("11223346", 4), Is.EqualTo(4), "22"); Assert.That(price("11223347", 4), Is.EqualTo(3), "23");
            Assert.That(price("11134567", 4), Is.EqualTo(4), "28, three alike"); Assert.That(price("55555555", 4), Is.EqualTo(5), "40, alike"); Assert.That(price("88888888", 8), Is.EqualTo(6)); Assert.That(price("11111111", 0), Is.EqualTo(6));
            // A six-sided die keeps its own lines: 24, 13, three alike, five of a colour.
            Assert.That(price("123456", 2), Is.EqualTo(3)); Assert.That(price("345461", 2), Is.EqualTo(3), "23"); Assert.That(price("345561", 2), Is.EqualTo(4), "24"); Assert.That(price("111226", 3), Is.EqualTo(5), "13, three alike"); Assert.That(price("123456", 5), Is.EqualTo(4));
        }

        // ---- 2.5-e, 2.5-f: special and temporary dice ----

        /// <summary>The settlement of a boss stage with L5 planned, then its shop, in a debug run whose permanent dice carry
        /// sixteen 8s, eight 7s and six different others: the first one-pip die takes the 8, the second the 7, the third the next.</summary>
        [Test] public void V117_SpecialDiceOfSevenAndEightAreEightSided()
        {
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 24; seed++)
            {
                var s = Selecting(new[] { 4, 4, 4, 4, 4 }, new[] { "red", "red", "red", "red", "red" }); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
                s = Edit(s, x =>
                {
                    var def = cfg.stages[2]; x.stage.stageIndex = 2; x.stage.stageId = def.stageId; x.stage.stageKind = def.stageKind; x.stage.target = cfg.StageNormalTarget(x.difficultyId, 2); x.stage.score = x.stage.target; x.stage.settlementId = x.runId + "/" + def.stageId;
                    x.lastStageSettlement.settlementId = x.stage.settlementId; x.lastStageSettlement.stageId = def.stageId; x.lastStageSettlement.score = x.stage.score; x.lastStageSettlement.target = x.stage.target; x.lastStageSettlement.stageKind = def.stageKind;
                    x.debugCapacityOverride = 0; x.cycles[0].lootKind = "L5"; x.dice = new[] { 'E', 'E', 'E', 'F' }.Select((p, i) => Die(p, i + 1)).ToList(); for (int i = 0; i < 3; i++) foreach (var f in x.dice[i].faces) f.permanentPip = i < 2 ? 8 : 7; x.nextDieSerial = 5; x.shopRngState = new GameRng(seed * 104729).State;
                });
                var r = Do(s, CommandKind.Continue); var dice = s.State.shop.offers.Where(o => o.groupId == "LOOT" && o.category == "new_die").ToArray(); var gold = Draws(r, "SpecialGold"); var templates = Draws(r, "SpecialTemplate").Select(t => t.rawValue).ToArray(); int onePip = 0, goldAt = 0; Assert.That((dice.Length, templates.Length), Is.EqualTo((3, 3)));
                for (int i = 0; i < 3; i++)
                {
                    var d = dice[i].die; Assert.That(dice[i].basePrice, Is.EqualTo(s.QuoteNewDie(d))); Assert.That(d.faces.All(f => f.texture == "none" && f.baseWeight == (f.isGold ? 2 : 1)), Is.True);
                    if (templates[i] == "2") { Assert.That(d.faces.Select(f => f.faceId + f.permanentPip + f.baseColor), Is.EqualTo(Die('F', 1).faces.Select(f => f.faceId + f.permanentPip + f.baseColor)), "the gilded die is the standard six-sided one"); Assert.That(d.faces.All(f => f.isGold), Is.True); seen.Add("gilded"); continue; }
                    // Rank 3 is a pip of the six-sided die: each of its six stands on one side, so the highest of them, 6, leads.
                    int pip = new[] { 8, 7, 6 }[onePip++]; bool eight = pip > 6; Assert.That(d.faces.Select(f => f.faceId), Is.EqualTo(eight ? EightIds : SixIds), "pip " + pip); Assert.That(d.faces.All(f => f.permanentPip == pip), Is.True);
                    if (templates[i] == "0")
                    {
                        int first = gold[goldAt].rawTicket, second = gold[goldAt + 1].rawTicket; Assert.That((gold[goldAt].range, gold[goldAt + 1].range), Is.EqualTo(eight ? (8, 7) : (6, 5))); goldAt += 2; if (second >= first) second++;
                        Assert.That(d.faces.Select((f, k) => f.isGold ? k : -1).Where(k => k >= 0), Is.EqualTo(new[] { first, second }.OrderBy(k => k)));
                    }
                    else Assert.That(d.faces.Any(f => f.isGold), Is.False);
                    if (templates[i] == "1") Assert.That(d.faces.All(f => f.baseColor == "red"), Is.True); Assert.That(d.isGlass, Is.EqualTo(templates[i] == "3"));
                    seen.Add(templates[i] + (eight ? " d8" : " d6"));
                }
                Assert.That(goldAt, Is.EqualTo(gold.Length));
            }
            Assert.That(seen.OrderBy(x => x, StringComparer.Ordinal), Is.EqualTo(new[] { "0 d6", "0 d8", "1 d6", "1 d8", "3 d6", "3 d8", "gilded" }));
        }

        [Test] public void V117_TemporaryDiceStaySixSided()
        {
            string item = null; var s = EditNormal(NewSet("oct", 3), x => { Hold(x, "C136"); item = AddItem(x, "I02"); }); Do(s, CommandKind.StartStage); Do(s, CommandKind.UseItem, c => c.itemInstanceId = item);
            var temporary = s.State.dice.Where(d => d.lifetime == "stage_temporary").ToArray(); Assert.That(temporary.Length, Is.EqualTo(2)); foreach (var d in temporary) Assert.That(d.faces.Select(FaceText), Is.EqualTo(Die('F', 1).faces.Select(FaceText))); Assert.That(s.State.dice.Count(d => d.faces.Length == 8), Is.EqualTo(5));
        }
    }
}
