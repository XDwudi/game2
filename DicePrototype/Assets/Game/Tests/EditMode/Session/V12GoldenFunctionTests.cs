using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.2 (docs/specs/v12/RULES_DELTA.md 3.4, 3.5, 3.7, 4, 5): what a session does against the independent reference
    /// (GoldenFunctionsV12.json, tools/v12_golden.py; docs/specs/v12/G1_NOTES.md). Every vector is played: items are used and
    /// sold, stages cleared, cards sold and bought. Only `focusPool` names shelves no seed gives, so it is compared with the
    /// written-out rule that V12SetSessionTests holds against the draws of real shops.
    /// </summary>
    public sealed class V12GoldenFunctionTests : V12SessionSupport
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
                string path = Path.Combine(UnityEngine.Application.dataPath, "Game/Data/GoldenFunctionsV12.json");
#else
                string path = Path.Combine(Directory.GetCurrentDirectory(), "DicePrototype/Assets/Game/Data/GoldenFunctionsV12.json");
#endif
                var root = Obj(V112GoldenUnlockTests.Json.Parse(File.ReadAllText(path))); Assert.That((string)root["configVersion"], Is.EqualTo("p1.2.0")); functions = Obj(root["functions"]);
            }
            var rows = Rows(functions[kind]); Assert.That(rows.Length, Is.EqualTo(count), kind); return rows.Select(r => ((string)r["id"], Obj(r["input"]), Obj(r["expected"])));
        }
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

        /// <summary>4-a: the faces of the five dice a ladder run starts with.</summary>
        [Test] public void V12_TheLadderDiceAgree()
        {
            var s = new GameSession(cfg, new MemorySaveStore()); Do(s, CommandKind.NewRun, c => { c.seed = 1; c.startingSetId = "ladder"; }); var dice = s.State.dice.OrderBy(d => d.createdSerial).ToArray();
            foreach (var v in Vectors("ladderDice", 5))
            {
                var die = dice[Int(v.input, "dieIndex")]; Assert.That(cfg.KindOf(die.faces).id, Is.EqualTo((string)v.expected["kind"]), v.id);
                Assert.That(die.faces.OrderBy(f => f.faceId, StringComparer.Ordinal).Select(f => (f.faceId, f.permanentPip, f.baseColor, f.texture, f.isGold, f.baseWeight)), Is.EqualTo(Rows(v.expected["faces"]).Select(f => ((string)f["faceId"], Int(f, "pip"), (string)f["color"], (string)f["texture"], (bool)f["gold"], Int(f, "weight")))), v.id);
            }
        }

        /// <summary>5: the cards a slot is drawn from, their weights and the cards some tickets name.</summary>
        [Test] public void V12_TheShelfSlotsAgree()
        {
            foreach (var v in Vectors("focusPool", 25))
            {
                string set = (string)v.input["setId"]; var pool = SlotPool(set, cfg.StartingSet(set).traitControllerId, Strings(v.input["heldIds"]), Strings(v.input["earlierIds"]).Concat(Strings(v.input["reservedIds"])), Int(v.input, "slotIndex"), Int(v.input, "slotCount"), (string)v.input["place"] == "shelf", (bool)v.input["afterBoss"], (bool)v.input["fromExpansion"], out string rule);
                Assert.That(rule, Is.EqualTo((string)v.expected["rule"]), v.id); Assert.That(pool.Select(c => (c.id, c.offerWeight)), Is.EqualTo(Rows(v.expected["candidates"]).Select(c => ((string)c["id"], Int(c, "weight")))), v.id); Assert.That((pool.Length, pool.Sum(c => c.offerWeight)), Is.EqualTo((Int(v.expected, "candidateCount"), Int(v.expected, "totalWeight"))), v.id);
                Assert.That(Ints(v.input["tickets"]).Select(t => pool.First(c => (t -= c.offerWeight) < 0).id), Is.EqualTo(Strings(v.expected["picks"])), v.id);
            }
        }

        /// <summary>3.4: the stage starts with these dice, a C136 on the left making the temporary ones; every ticket of a single C137.</summary>
        [Test] public void V12_TheStarsAgree()
        {
            foreach (var v in Vectors("starCandidates", 12))
            {
                var dice = Rows(v.input["dice"]); var held = dice.Where(d => (string)d["lifetime"] == "permanent").ToArray(); int made = dice.Length - held.Length; foreach (var d in dice.Skip(held.Length)) Assert.That(Ints(d["facePips"]), Is.EqualTo(Enumerable.Range(1, 6)), v.id);
                var holders = Rows(v.input["holders"]); var mimics = Rows(v.input["mimics"]); var names = holders.Concat(mimics).Select(h => (string)h["instanceId"]).OrderBy(n => n, StringComparer.Ordinal).ToArray(); var candidates = Ints(v.expected["candidates"]);
                Func<int[], RunState> start = tickets =>
                {
                    var s = Edit(New(), x =>
                    {
                        Equip(x, Enumerable.Repeat("C136", made).Concat(names.Select(n => mimics.Any(m => (string)m["instanceId"] == n) ? "C41" : "C137")).ToArray()); x.dice.Clear(); x.nextDieSerial = held.Length + 1; x.effectRngState = SeedFor(tickets.SelectMany(t => new[] { candidates.Length, t }).ToArray());
                        for (int i = 0; i < held.Length; i++)
                        {
                            var pips = Ints(held[i]["facePips"]); var die = DiceFactory.CreateStandard(cfg, i + 1); die.faces = DiceFactory.StandardFaces(cfg.DieKind(pips.Length == 8 ? "d8" : "d6")); for (int k = 0; k < pips.Length; k++) die.faces.Single(f => f.faceId.EndsWith("0" + (k + 1), StringComparison.Ordinal)).permanentPip = pips[k]; x.dice.Add(die);
                        }
                    });
                    var draws = Do(s, CommandKind.StartStage).receipt.randomResults.Where(r => r.kind == "C137Star").ToArray(); Assert.That(s.State.dice.Count, Is.EqualTo(dice.Length), v.id); Assert.That(draws.Select(d => (d.range, d.rawTicket)), Is.EqualTo(tickets.Select(t => (candidates.Length, t))), v.id); return s.State;
                };
                var after = start(holders.Select(h => Int(h, "ticket")).ToArray()); Assert.That(holders.Length, Is.EqualTo(Int(v.expected, "draws")), v.id);
                foreach (var want in Rows(v.expected["starPips"]))
                {
                    string card = after.controllers[made + Array.IndexOf(names, (string)want["instanceId"])].instanceId; var copied = after.stage.mimicBindings.FirstOrDefault(b => b.sourceInstanceId == card); if (copied != null) card = copied.targetInstanceId;
                    Assert.That(after.controllers.Single(c => c.instanceId == card).state.starPip, Is.EqualTo(Int(want, "starPip")), v.id);
                }
                if (names.Length == 1) for (int t = 0; t < candidates.Length; t++) Assert.That(start(new[] { t }).controllers[made].state.starPip, Is.EqualTo(candidates[t]), v.id + " ticket " + t);
            }
        }

        // ---- 3.5: the items held and used up ----

        private GameSession ToShop(GameSession s) { if (s.State.phase == "Shop") return s; s = Edit(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; }); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue); return s; }
        private GameSession ToStage(GameSession s) { if (s.State.phase != "Shop") return s; Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); return Edit(s, x => x.stage.target = "99999999"); }
        /// <summary>Uses the item at this place of the bar, the hand brought to where the item can be used.</summary>
        private GameSession Use(GameSession s, int index)
        {
            s = ToStage(s); string id = s.State.inventory[index].instanceId, kind = s.State.inventory[index].contentId;
            if (kind == "I02") { if (s.State.phase == "Selecting") Do(s, CommandKind.Submit); } // before the first roll of a hand
            else
            {
                if (s.State.phase == "HandReady") Do(s, CommandKind.Roll);
                s = Edit(s, x => { x.hand.orderedLockedIds.Clear(); foreach (var r in x.hand.currentResults) { r.isLocked = x.hand.orderedLockedIds.Count < 2; if (r.isLocked) x.hand.orderedLockedIds.Add(r.dieId); } });
            }
            if (kind == "I13") Do(s, CommandKind.UnlockDie, c => c.targetDieId = s.State.hand.orderedLockedIds[0]); else Do(s, CommandKind.UseItem, c => c.itemInstanceId = id); return s;
        }

        [Test] public void V12_TheItemsHeldAndUsedUpAgree()
        {
            foreach (var v in Vectors("heldItems", 10))
            {
                var s = Edit(Ready(), x => { foreach (string id in Strings(v.input["items"])) AddItem(x, id); x.consumableSlots = Int(v.input, "slots"); x.stage.target = "99999999"; }); var events = Rows(v.input["events"]); var steps = Rows(v.expected["steps"]); Assert.That(steps.Length, Is.EqualTo(events.Length), v.id);
                for (int i = 0; i < events.Length; i++)
                {
                    var e = events[i];
                    switch ((string)e["type"])
                    {
                        case "use": s = Use(s, Int(e, "index")); break;
                        case "gain": s = Edit(s, x => AddItem(x, (string)e["itemId"])); break;
                        case "sell": s = ToShop(s); Do(s, CommandKind.Sell, c => c.itemInstanceId = s.State.inventory[Int(e, "index")].instanceId); break;
                        case "nextStage": s = ToStage(ToShop(s)); break;
                        case "reload": s = new GameSession(cfg, new MemorySaveStore(), s.State); break;
                        default: Assert.Fail("Unknown event " + e["type"]); break;
                    }
                    var x1 = s.State; string why = v.id + " step " + (i + 1); Assert.That(x1.inventory.Select(o => (o.contentId, o.usesRemaining)), Is.EqualTo(Rows(steps[i]["bar"]).Select(o => ((string)o["itemId"], Int(o, "usesLeft")))), why);
                    Assert.That((x1.stage.itemsUsedUp, x1.inventory.Count + x1.stage.itemsUsedUp), Is.EqualTo((Int(steps[i], "itemsUsedUp"), Int(steps[i], "held"))), why);
                }
            }
        }

        // ---- 3.7: C161 rises with the growth of the others ----

        private sealed class Held { public string name, id, instance; public int star; public long growth, catchup; }
        private static Held Card(Dictionary<string, object> c) => new Held { name = (string)c["instanceId"], id = (string)c["definitionId"], star = Int(c, "star"), growth = (long)c["growth"], catchup = c.ContainsKey("growthCatchup") ? (long)c["growthCatchup"] : 0 };
        private void Put(RunState x, List<Held> row, params string[] more)
        {
            Equip(x, row.Select(r => r.id).Concat(more).ToArray()); for (int i = 0; i < row.Count; i++) { var c = x.controllers[i]; row[i].instance = c.instanceId; c.star = row[i].star; c.state.growth = row[i].growth; c.state.growthCatchup = row[i].catchup; }
        }
        private GameSession shop;
        private GameSession InShop(List<Held> row) => shop ?? (shop = Edit(Shop(), x => { x.gold = 200; Put(x, row); }));

        /// <summary>A stage with this row, cleared by a hand that beats the record of the run or not; with no submission left it settles
        /// by itself. C120, put at the end of the row, changes faces when the stage ends.</summary>
        private RunState ClearStage(List<Held> row, string kind, int left, bool record, bool faces)
        {
            var s = ShopAfterStage(kind == "boss" ? 1 : 0, x => { if (kind == "boss") x.cycles[0].modifierId = "B05"; Put(x, row, faces ? new[] { "C120" } : new string[0]); });
            Do(s, CommandKind.LeaveShop); if (kind == "pressure") Do(s, CommandKind.ChooseChallenge, c => c.risk = true); Do(s, CommandKind.StartStage);
            s = Edit(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; x.stage.remainingSubmissions = left + 1; x.highestHandScore = record ? "1" : "999999999999"; }); Do(s, CommandKind.Roll); Lock(s, s.State.dice[0].dieId); Do(s, CommandKind.Submit);
            Assert.That(s.State.stage.handRecordBroken, Is.EqualTo(record)); Assert.That(s.State.stage.settled, Is.EqualTo(left == 0)); if (left > 0) Do(s, CommandKind.EndStage); return s.State;
        }
        /// <summary>A pair of 2s submitted. C36, put at the end of the row, raises the faces shown; C43 raises the pair played twice running.</summary>
        private RunState SubmitHand(List<Held> row, bool faces, bool level, string[] off)
        {
            var s = Edit(Selecting(new[] { 2, 2 }), x => { foreach (var d in x.dice) d.faces[0].permanentPip = 2; Put(x, row, faces ? new[] { "C36" } : new string[0]); x.previousPrimaryHandId = level ? "pair" : "five_kind"; x.hand.disabledControllerIds = off.Select(n => row.Single(r => r.name == n).instance).ToArray(); });
            Do(s, CommandKind.Submit); return s.State;
        }
        /// <summary>One use of an item: I07, or one of the three uses of a key ring.</summary>
        private RunState UseOne(List<Held> row, string item, string[] off)
        {
            string id = null; var s = Edit(Selecting(new[] { 2, 2 }), x => { Put(x, row); id = AddItem(x, item); x.hand.disabledControllerIds = off.Select(n => row.Single(r => r.name == n).instance).ToArray(); });
            if (item == "I13") Do(s, CommandKind.UnlockDie, c => c.targetDieId = "D001"); else Do(s, CommandKind.UseItem, c => c.itemInstanceId = id); return s.State;
        }
        /// <summary>1 level: bought. 2 levels: the free upgrade of a boss's loot. 0: at the top level the shop sells no more.</summary>
        private RunState RaiseHand(List<Held> row, int levels)
        {
            if (levels == 2)
            {
                var s = ShopAfterStage(1, x => { x.cycles[0].modifierId = "B05"; x.cycles[0].lootKind = "L3"; }); Do(s, CommandKind.LeaveShop); Do(s, CommandKind.StartStage); s = Edit(s, x => { x.stage.score = x.stage.target; x.stage.qualified = true; }); Do(s, CommandKind.EndStage); Do(s, CommandKind.Continue);
                s = Edit(s, x => Put(x, row)); Do(s, CommandKind.Buy, c => c.offerId = s.State.shop.offers.First(o => o.category == "hand_upgrade" && o.levels == 2).offerId); return s.State;
            }
            string id = null; var bought = Edit(Shop(), x => { x.gold = 200; Put(x, row); id = PutOffer(x, "hand_upgrade", "pair"); if (levels == 0) x.handLevels.Single(h => h.handId == "pair").level = cfg.Hand("pair").maxLevel; });
            var buy = Command(bought, CommandKind.Buy); buy.offerId = id; Assert.That(bought.Execute(buy).accepted, Is.EqualTo(levels == 1)); return bought.State;
        }
        private RunState Play(Dictionary<string, object> e, List<Held> row, string item)
        {
            string type = (string)e["type"]; Func<string, bool> flag = k => e.ContainsKey(k) && (bool)e[k]; string[] off = e.ContainsKey("disabledIds") ? Strings(e["disabledIds"]) : new string[0];
            switch (type)
            {
                case "newShop": shop = null; return InShop(row).State;
                case "sellCard": Do(InShop(row), CommandKind.Sell, c => c.itemInstanceId = row.Single(r => r.name == (string)e["instanceId"]).instance); return shop.State;
                case "buyCard":
                {
                    var card = Card(Obj(e["card"])); string offer = null; shop = null; var s = Edit(InShop(row), x => { offer = PutOffer(x, "controller", card.id); x.shop.offers.Single(o => o.offerId == offer).controller.state.growthCatchup = card.catchup; x.controllerSlots = Math.Max(x.controllerSlots, row.Count + 1); });
                    Do(s, CommandKind.Buy, c => c.offerId = offer); card.instance = s.State.controllers.Last().instanceId; Assert.That(s.State.controllers.Last().definitionId, Is.EqualTo(card.id)); row.Add(card); shop = s; return s.State;
                }
                case "faceUpgrade":
                {
                    shop = null; string offer = null; var s = Edit(InShop(row), x => offer = PutOffer(x, "die_upgrade", "U01"));
                    if (Int(e, "faces") == 1) Do(s, CommandKind.Buy, c => { c.offerId = offer; c.targetDieId = "D001"; c.targetFaceId = "F02"; }); else Do(s, CommandKind.CustomDieUpgrade, c => { c.upgradeId = "U06"; c.targetDieId = "D001"; c.targetFaceIds = new[] { "F03", "F05" }; }); shop = null; return s.State;
                }
            }
            shop = null;
            switch (type)
            {
                case "handUpgrade": return RaiseHand(row, Int(e, "levelsGained"));
                case "stageClear": return ClearStage(row, (string)e["stageKind"], Int(e, "submissionsLeft"), flag("recordBroken"), flag("cardsChangedFaces"));
                case "countdown": return ClearStage(row, "normal", 0, false, false);
                case "submissionSettled": return SubmitHand(row, flag("cardsChangedFaces"), Int(e, "levelsGained") > 0, off);
                case "useItem": return UseOne(row, item, off);
                case "roll": { var s = Edit(Ready(), x => Put(x, row)); Do(s, CommandKind.Roll); return s.State; }
                case "altarSacrifice": { var s = Edit(New(), x => Put(x, row)); Do(s, CommandKind.StartStage); return s.State; }
                default: throw new ArgumentException("Unknown event " + type);
            }
        }

        [Test] public void V12_TheGrowthC161RisesWithAgrees()
        {
            foreach (var v in Vectors("companionGrowth", 39))
                foreach (string item in new[] { "I07", "I13" })
                {
                    var events = Rows(v.input["events"]); if (item == "I13" && events.All(e => (string)e["type"] != "useItem")) continue;
                    var row = Rows(v.input["controllers"]).Select(Card).ToList(); var steps = Rows(v.expected["steps"]); shop = null; Assert.That(steps.Length, Is.EqualTo(events.Length), v.id);
                    for (int i = 0; i < events.Length; i++)
                    {
                        var after = Play(events[i], row, item); var grown = new List<string>(); var lifted = new List<string>();
                        foreach (var card in row.ToArray())
                        {
                            var now = after.controllers.FirstOrDefault(c => c.instanceId == card.instance); if (now == null) { row.Remove(card); continue; }
                            long delta = now.state.growth - card.growth; card.growth = now.state.growth; if (delta != 0 && card.id != "C141") (card.id == "C161" ? lifted : grown).Add(card.name + " " + delta + " " + card.growth); // the reference counts the countdown of C141 as no growth
                        }
                        Func<string, string[]> want = key => Rows(steps[i][key]).Select(g => (string)g["instanceId"] + " " + g["delta"] + " " + g["growthAfter"]).OrderBy(x => x, StringComparer.Ordinal).ToArray(); string why = v.id + " step " + (i + 1) + " " + item;
                        Assert.That(grown.OrderBy(x => x, StringComparer.Ordinal), Is.EqualTo(want("grown")), why); Assert.That(lifted.OrderBy(x => x, StringComparer.Ordinal), Is.EqualTo(want("companions")), why);
                    }
                }
        }
    }
}
