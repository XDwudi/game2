using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.7 (docs/specs/v117/RULES_DELTA.md 9 R-2): what a session does with eight-sided dice against the independent
    /// reference of the package G1 (GoldenFunctionsV117.json, tools/v117_golden.py; docs/specs/v117/G1_NOTES.md). Every vector is
    /// played: the hand is submitted, the stage is ended, the item is used, the face is upgraded. The vectors `newDie` and the
    /// made faces of `specialDice` name random tickets no seed gives, so here only their price is compared; the dice a run
    /// really makes were recomputed by the reference from their own tickets (G1_NOTES 8).
    /// </summary>
    public sealed class V117GoldenFunctionTests : SessionTestSupport
    {
        private static Dictionary<string, object> Obj(object value) => (Dictionary<string, object>)value;
        private static Dictionary<string, object>[] Rows(object value) => ((List<object>)value).Select(Obj).ToArray();
        private static int Int(Dictionary<string, object> map, string key) => (int)(long)map[key];
        private static int[] Ints(object value) => ((List<object>)value).Select(x => (int)(long)x).ToArray();
        private static string[] Strings(object value) => ((List<object>)value).Select(x => (string)x).ToArray();
        private static Dictionary<string, object> functions;
        private static IEnumerable<(string id, Dictionary<string, object> input, Dictionary<string, object> expected)> Vectors(string kind, int count)
        {
            if (functions == null)
            {
#if UNITY_5_3_OR_NEWER
                string path = Path.Combine(UnityEngine.Application.dataPath, "Game/Data/GoldenFunctionsV117.json");
#else
                string path = Path.Combine(Directory.GetCurrentDirectory(), "DicePrototype/Assets/Game/Data/GoldenFunctionsV117.json");
#endif
                var root = Obj(V112GoldenUnlockTests.Json.Parse(File.ReadAllText(path))); Assert.That((string)root["configVersion"], Is.EqualTo("p1.1.7")); functions = Obj(root["functions"]);
            }
            var rows = Rows(functions[kind]); Assert.That(rows.Length, Is.EqualTo(count), kind); return rows.Select(r => ((string)r["id"], Obj(r["input"]), Obj(r["expected"])));
        }
        private static FaceState Face(Dictionary<string, object> f) => new FaceState { faceId = (string)f["faceId"], permanentPip = Int(f, "pip"), baseColor = (string)f["color"], texture = f.ContainsKey("texture") ? (string)f["texture"] : "none", isGold = f.ContainsKey("gold") && (bool)f["gold"], baseWeight = f.ContainsKey("weight") ? Int(f, "weight") : 1 };
        private static string Text(FaceState f) => f.faceId + " " + f.permanentPip + " " + f.baseColor + " " + f.texture + (f.isGold ? " gold" : "") + " x" + f.baseWeight;
        private static string[] Texts(IEnumerable<FaceState> faces) => faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(Text).ToArray();
        private static string[] Texts(object faces) => Texts(Rows(faces).Select(Face));
        private DieInstance Die(Dictionary<string, object> d, int serial) { var die = DiceFactory.CreateStandard(cfg, serial); Assert.That((string)d["dieId"], Is.EqualTo(die.dieId)); die.faces = Rows(d["faces"]).Select(Face).ToArray(); die.isGlass = (bool)d["glass"]; die.lifetime = (string)d["lifetime"]; return die; }
        private DieInstance Kind(string kind, int serial) { var die = DiceFactory.CreateStandard(cfg, serial); die.faces = DiceFactory.StandardFaces(cfg.DieKind(kind)); return die; }
        private DieInstance Pips(int[] pips, int serial) { var die = Kind(pips.Length == 8 ? "d8" : "d6", serial); for (int i = 0; i < pips.Length; i++) die.faces.Single(f => f.faceId.EndsWith("0" + (i + 1), StringComparison.Ordinal)).permanentPip = pips[i]; return die; }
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
        private static RandomRecord[] Draws(CommandResult r, string kind) => r.receipt.randomResults.Where(x => x.kind == kind).ToArray();
        /// <summary>The first hand of a stage, rolled out: these dice with these sides up, the first `locked` of them locked in order.</summary>
        private GameSession Table(DieInstance[] dice, string[] up, int locked, Action<RunState> edit)
        {
            var s = New(); Do(s, CommandKind.StartStage);
            return Edit(s, x =>
            {
                x.phase = "Selecting"; x.hand.hasRolled = true; x.hand.rollsUsed = 1; x.hand.rollsRemaining = 0; x.dice.Clear(); x.hand.currentResults.Clear(); x.hand.orderedLockedIds.Clear(); x.dice.AddRange(dice); x.nextDieSerial = dice.Length + 1;
                foreach (var d in dice) if (d.lifetime != "permanent") d.createdStageId = x.stage.stageId;
                edit?.Invoke(x);
                for (int i = 0; i < dice.Length; i++)
                {
                    var f = dice[i].faces.Single(q => q.faceId == up[i]); x.hand.currentResults.Add(new DieHandState { dieId = dice[i].dieId, currentFaceId = f.faceId, currentPip = f.permanentPip, currentColor = f.baseColor, hasRolled = true, isLocked = i < locked });
                    if (i < locked) x.hand.orderedLockedIds.Add(dice[i].dieId);
                }
            });
        }
        /// <summary>The cards of a vector, in their order; the reference's name of each by the instance the run made.</summary>
        private Dictionary<string, string> Hold(RunState x, Dictionary<string, object>[] cards)
        {
            Equip(x, cards.Select(c => (string)c["definitionId"]).ToArray()); var names = new Dictionary<string, string>();
            for (int i = 0; i < cards.Length; i++) { x.controllers[i].star = Int(cards[i], "star"); if (cards[i].ContainsKey("cultivationFacesChanged")) x.controllers[i].state.cultivationFacesChanged = Int(cards[i], "cultivationFacesChanged"); names.Add((string)cards[i]["instanceId"], x.controllers[i].instanceId); }
            return names;
        }
        private static void SameDice(string id, RunState after, Dictionary<string, object>[] wanted)
        {
            foreach (var want in wanted)
            {
                string die = (string)want["dieId"]; var got = after.dice.Single(d => d.dieId == die); Assert.That(Texts(got.faces), Is.EqualTo(Texts(want["faces"])), id + " " + die);
                Assert.That((got.isGlass, got.lifetime), Is.EqualTo(((bool)want["glass"], (string)want["lifetime"])), id + " " + die);
            }
        }

        /// <summary>2.2: the submission is the last one of a stage it cannot win, so the hand stays to be read.</summary>
        [Test] public void V117_TheFacesAfterASubmissionAgree()
        {
            foreach (var v in Vectors("afterScore", 36))
            {
                var dice = Rows(v.input["dice"]); var all = dice.Concat(Rows(v.input["pool"])).ToArray(); Dictionary<string, string> names = null;
                var s = Table(all.Select((d, i) => Die(d, i + 1)).ToArray(), all.Select(d => (string)d["faceId"]).ToArray(), dice.Length, x =>
                {
                    names = Hold(x, Rows(v.input["controllers"])); x.stage.submissionOrdinal = Int(v.input, "submissionOrdinal"); x.stage.remainingSubmissions = 1; x.stage.target = "99999999"; x.effectRngState = SeedFor(100, 99);
                });
                Do(s, CommandKind.Submit); var after = s.State; Assert.That(after.phase, Is.EqualTo("RunFailed"), v.id); var wanted = Rows(v.expected["dice"]).Concat(Rows(v.expected["pool"])).ToArray(); SameDice(v.id, after, wanted);
                foreach (var want in wanted) Assert.That(after.hand.currentResults.Single(r => r.dieId == (string)want["dieId"]).currentFaceId, Is.EqualTo((string)want["faceId"]), v.id + " side up");
                Assert.That(after.dice.SelectMany(d => d.faces.Where(f => f.cultivated).Select(f => d.dieId + "/" + f.faceId)).OrderBy(x => x, StringComparer.Ordinal), Is.EqualTo(Rows(v.expected["rewrittenFaces"]).SelectMany(r => Strings(r["faceIds"]).Select(f => (string)r["dieId"] + "/" + f)).OrderBy(x => x, StringComparer.Ordinal)), v.id + " rewritten");
                foreach (var count in Rows(v.expected["cultivationFacesChanged"])) Assert.That(after.controllers.Single(c => c.instanceId == names[(string)count["instanceId"]]).state.cultivationFacesChanged, Is.EqualTo(Int(count, "after")), v.id + " count");
            }
        }

        /// <summary>2.2-a at the end of a stage: C120 before C121, whatever their places.</summary>
        [Test] public void V117_TheFacesAfterAStageAgree()
        {
            foreach (var v in Vectors("stageEndFaces", 6))
            {
                var dice = Rows(v.input["dice"]); var s = Table(dice.Select((d, i) => Die(d, i + 1)).ToArray(), dice.Select(d => (string)d["faceId"]).ToArray(), 0, x => { Hold(x, Rows(v.input["sources"])); x.stage.score = x.stage.target; x.stage.qualified = true; });
                Do(s, CommandKind.EndStage); SameDice(v.id, s.State, Rows(v.expected["dice"]));
            }
        }

        /// <summary>C115 improves three faces; a vector gives the first of them, the later ones are left out of the comparison.</summary>
        [Test] public void V117_TheRandomUpgradesAgree()
        {
            foreach (var v in Vectors("randomUpgrades", 3))
            {
                var dice = Rows(v.input["dice"]); var steps = Rows(v.expected["steps"]); var tickets = ((List<object>)v.input["tickets"]).Select(Ints).ToArray(); var pairs = new List<int>();
                for (int i = 0; i < steps.Length; i++) pairs.AddRange(new[] { Int(steps[i], "faceCandidates"), tickets[i][0], Strings(steps[i]["legalUpgradeIds"]).Length, tickets[i][1] });
                var s = Table(dice.Select((d, i) => Die(d, i + 1)).ToArray(), dice.Select(d => (string)d["faceId"]).ToArray(), 0, x => { Equip(x, "C115"); x.stage.score = x.stage.target; x.stage.qualified = true; x.effectRngState = SeedFor(pairs.ToArray()); });
                var r = Do(s, CommandKind.EndStage); var faces = Draws(r, "C115Face"); var upgrades = Draws(r, "C115Upgrade"); Assert.That(faces.Length, Is.EqualTo(3));
                for (int i = 0; i < steps.Length; i++)
                    Assert.That((faces[i].range, faces[i].rawTicket, faces[i].rawValue, upgrades[i].range, upgrades[i].rawTicket, upgrades[i].rawValue), Is.EqualTo((Int(steps[i], "faceCandidates"), tickets[i][0], (string)steps[i]["dieId"] + "/" + (string)steps[i]["faceId"], Strings(steps[i]["legalUpgradeIds"]).Length, tickets[i][1], (string)steps[i]["upgradeId"])), v.id + " step " + (i + 1));
                var later = new HashSet<string>(faces.Skip(steps.Length).Select(f => f.rawValue));
                foreach (var want in Rows(v.expected["dice"]))
                {
                    string die = (string)want["dieId"]; Func<IEnumerable<FaceState>, string[]> kept = f => Texts(f.Where(q => !later.Contains(die + "/" + q.faceId))); Assert.That(kept(s.State.dice.Single(d => d.dieId == die).faces), Is.EqualTo(kept(Rows(want["faces"]).Select(Face))), v.id + " " + die);
                }
            }
        }

        /// <summary>U08, U09 and U11 at the shop: what may be chosen, and the faces afterwards.</summary>
        [Test] public void V117_TheUpgradesOfAFaceAgree()
        {
            foreach (var v in Vectors("faceUpgrade", 13))
            {
                string upgrade = (string)v.input["upgradeId"]; var targets = Strings(v.input["targetFaceIds"]); var s = Edit(Shop(), x => { x.gold = 100; x.dice[0].faces = Rows(v.input["faces"]).Select(Face).ToArray(); }); string die = s.State.dice[0].dieId;
                Assert.That(s.CustomDieUpgradeError(upgrade, die, targets) == null, Is.EqualTo((bool)v.expected["legal"]), v.id); var r = Command(s, CommandKind.CustomDieUpgrade); r.upgradeId = upgrade; r.targetDieId = die; r.targetFaceIds = targets;
                Assert.That(s.Execute(r).accepted, Is.EqualTo((bool)v.expected["legal"]), v.id); Assert.That(Texts(s.State.dice.Single(d => d.dieId == die).faces), Is.EqualTo(Texts(v.expected["faces"])), v.id);
            }
        }

        /// <summary>2.5-d: the price, with each premium that is named; the prices of the dice of `newDie` with them.</summary>
        [Test] public void V117_ThePricesOfNewDiceAgree()
        {
            var s = New(); var names = new[] { ("highSum", "高点数 +"), ("smallSum", "小点数 +"), ("maxRepeat", "重复点数 +"), ("sameColor", "颜色集中 +") };
            foreach (var v in Vectors("dieQuote", 16))
            {
                var die = Kind((string)v.expected["kind"], 1); die.faces = Rows(v.input["faces"]).Select(Face).ToArray(); var reasons = new List<string>(); var premiums = Obj(v.expected["premiums"]); Assert.That(s.QuoteNewDie(die, reasons), Is.EqualTo(Int(v.expected, "price")), v.id);
                Assert.That(reasons.Skip(1), Is.EqualTo(names.Where(n => Int(premiums, n.Item1) > 0).Select(n => n.Item2 + Int(premiums, n.Item1))), v.id);
            }
            foreach (var v in Vectors("newDie", 8)) { var die = Kind((string)v.expected["kind"], 1); die.faces = Rows(v.expected["faces"]).Select(Face).ToArray(); Assert.That(s.QuoteNewDie(die), Is.EqualTo(Int(v.expected, "price")), v.id); }
        }

        /// <summary>2.4-b: the ticket of C137 when a stage starts with these dice.</summary>
        [Test] public void V117_TheStarPipsAgree()
        {
            foreach (var v in Vectors("starPip", 7))
            {
                // v1.2 (RULES_DELTA 3.4; T-214): with eight-sided and six-sided dice held only 1 to 6 are printed most often, so SP-03,
                // SP-04 and SP-07 are superseded: six candidates, and the tickets 6 and 7 are no more.
                bool superseded = v.id == "SP-03" || v.id == "SP-04" || v.id == "SP-07"; int range = superseded ? 6 : Int(v.expected, "candidates"), ticket = Int(v.input, "ticket"), star = superseded ? ticket + 1 : Int(v.expected, "starPip"); var kinds = Strings(v.input["heldDieKinds"]);
                Assert.That(kinds.Distinct().Count() > 1, Is.EqualTo(superseded), v.id); if (ticket >= range) { star -= 6; ticket -= 6; }
                var s = Edit(New(), x => { Equip(x, "C137"); x.dice.Clear(); x.dice.AddRange(kinds.Select((k, i) => Kind(k, i + 1))); x.nextDieSerial = kinds.Length + 1; x.effectRngState = SeedFor(range, ticket); });
                var draw = Draws(Do(s, CommandKind.StartStage), "C137Star").Single(); Assert.That((draw.range, draw.rawTicket, s.State.controllers[0].state.starPip), Is.EqualTo((range, ticket, star)), v.id);
            }
        }

        /// <summary>2.3-d: I03 on a die of the kind and a six-sided one that is asked for a 1.</summary>
        [Test] public void V117_ThePipsOfTheRemoteAgree()
        {
            foreach (var v in Vectors("remotePip", 8))
            {
                string item = null; var s = Edit(New(), x => { x.dice.Clear(); x.dice.Add(Kind((string)v.input["kind"], 1)); x.dice.Add(Kind("d6", 2)); x.nextDieSerial = 3; item = AddItem(x, "I03"); }); Do(s, CommandKind.StartStage);
                var c = Command(s, CommandKind.UseItem); c.itemInstanceId = item; c.dieIds = new[] { "D001", "D002" }; c.targetPips = new[] { Int(v.input, "pip"), 1 }; Assert.That(s.Execute(c).accepted, Is.EqualTo((bool)v.expected["legal"]), v.id);
                if ((bool)v.expected["legal"]) Assert.That(s.State.hand.currentResults.Single(r => r.dieId == "D001").currentPip, Is.EqualTo(Int(v.input, "pip")), v.id);
            }
        }

        /// <summary>2.3-c: I04 with these dice left in the pool; one more die is locked, its 8 or 6 does not help.</summary>
        [Test] public void V117_TheLargePipItemAgrees()
        {
            foreach (var v in Vectors("largePipItem", 6))
            {
                var pool = ((List<object>)v.input["poolDice"]).Select(Ints).ToArray(); var dice = new[] { Kind("d8", 1) }.Concat(pool.Select((p, i) => Pips(p, i + 2))).ToArray(); string item = null;
                var s = Table(dice, dice.Select(d => d.faces[0].faceId).ToArray(), 1, x => { x.hand.rollsRemaining = (bool)v.input["canRoll"] ? 1 : 0; item = AddItem(x, "I04"); });
                var c = Command(s, CommandKind.UseItem); c.itemInstanceId = item; var r = s.Execute(c); Assert.That(r.accepted, Is.EqualTo((bool)v.expected["legal"]), v.id); if (!r.accepted) Assert.That(r.error, Is.EqualTo(GameSession.NoHighestFace), v.id);
            }
        }
    }
}