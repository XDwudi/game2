using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>One p1.1.5 growth card earning its increment through the game's own commands, then the run carried on to the shop
    /// and to its end, so the table, the shop build, the hover and the result can be read after a real growth event.</summary>
    internal sealed class Growth115
    {
        public sealed class Spec
        {
            public string id;
            public string[] others = new string[0];
            public int[] pips = {4, 4, 6, 2, 5};
            public string colors = "rrbbr";
            public int lockCount = 5, remainingSubmissions = -1, rollsRemaining = -1;
            public string target = "1";
            public bool useItem;
            /// <summary>The growth this event adds (hundredths); null: the card's growthEvent.</summary>
            public long? increment;
        }

        public RunState table, shop, terminal;
        public string instanceId;
        public long before, after;

        private static CommandResult Act(GameSession session, CommandKind kind, DebugScene scene = null, string item = null, string offer = null)
        {
            var command = new SessionCommand {
                kind = kind, commandId = "g115-" + (session.ActionSequence + 1) + "-" + kind,
                expectedActionSequence = session.ActionSequence, seed = 11515, debugScene = scene, itemInstanceId = item, offerId = offer
            };
            var result = session.Execute(command);
            if (!result.accepted) throw new InvalidOperationException(kind + " in " + session.State?.phase + ": " + result.error);
            return result;
        }

        private static CommandResult LockAndSubmit(GameSession session, int count)
        {
            if (session.State.phase != "Selecting") Act(session, CommandKind.Roll);
            foreach (var roll in session.State.hand.currentResults.Where(d => d.hasRolled && !d.isLocked).Take(count).ToArray())
                if (!session.TogglePending(roll.dieId)) throw new InvalidOperationException("Cannot select " + roll.dieId);
            Act(session, CommandKind.ConfirmLocks);
            return Act(session, CommandKind.Submit);
        }

        public static Growth115 Run(GameConfig cfg, Spec spec)
        {
            var normal = new GameSession(cfg, new MemorySaveStore());
            Act(normal, CommandKind.NewRun); Act(normal, CommandKind.StartStage); Act(normal, CommandKind.Roll);
            var debug = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), normal.State);
            var scene = debug.ExportDebugScene();
            scene.target = spec.target;
            if (spec.remainingSubmissions > 0) { scene.remainingSubmissions = spec.remainingSubmissions; scene.submissionOrdinal = cfg.submissionsPerStage - spec.remainingSubmissions; }
            if (spec.rollsRemaining >= 0) scene.rollsRemaining = spec.rollsRemaining;
            for (int i = 0; i < scene.dice.Count; i++)
            {
                string color = spec.colors[i % spec.colors.Length] == 'b' ? "blue" : "red";
                foreach (var face in scene.dice[i].faces) { face.baseColor = color; face.permanentPip = spec.pips[i % spec.pips.Length]; }
                var rolled = scene.currentResults.Single(r => r.dieId == scene.dice[i].dieId);
                rolled.currentColor = color; rolled.currentPip = spec.pips[i % spec.pips.Length]; rolled.isLocked = false;
            }
            scene.orderedLockedIds.Clear();
            int serial = debug.State.nextItemSerial;
            scene.controllers.Clear();
            foreach (string id in new[]{spec.id}.Concat(spec.others))
                scene.controllers.Add(new ControllerInstance {
                    instanceId = "ITEM_" + (serial).ToString("D5"), acquiredSerial = serial++, definitionId = id, enchantmentId = "none", state = new ControllerDynamicState()
                });
            scene.inventory.Clear();
            string itemId = null;
            if (spec.useItem) { itemId = "ITEM_" + serial.ToString("D5"); scene.inventory.Add(new OwnedItem {instanceId = itemId, contentId = "I06"}); serial++; }
            Act(debug, CommandKind.ApplyDebugScene, scene);
            var session = new GameSession(cfg, new MemorySaveStore(), debug.State);
            var path = new Growth115 {instanceId = session.State.controllers.First(c => c.definitionId == spec.id).instanceId};
            path.before = session.State.controllers.Single(c => c.instanceId == path.instanceId).state.growth;
            CommandReceipt receipt;
            if (spec.useItem) receipt = Act(session, CommandKind.UseItem, item: itemId).receipt;
            else receipt = LockAndSubmit(session, spec.lockCount).receipt;
            var grown = receipt.effects.Where(e => e.kind == "ControllerGrown" && e.sourceId == spec.id && e.detail == path.instanceId).ToArray();
            if (grown.Length != 1) throw new InvalidOperationException(spec.id + ": " + grown.Length + " growth effects for the event");
            path.after = session.State.controllers.Single(c => c.instanceId == path.instanceId).state.growth;
            long increment = spec.increment ?? cfg.Controller(spec.id).parameters.growthEvent;
            if (grown[0].newValue - grown[0].oldValue != increment || path.after - path.before != increment)
                throw new InvalidOperationException(spec.id + ": grew " + (path.after - path.before) + " (" + grown[0].oldValue + " -> " + grown[0].newValue + "), expected " + increment);
            // To the shop, then to the run's end. The table view is the first new hand after the event (the next stage's when the
            // event closed the stage); single-die submissions then let the run fail.
            for (int guard = 0; guard < 120 && path.terminal == null; guard++)
            {
                var s = session.State;
                switch (s.phase)
                {
                    case "HandReady":
                        if (path.table == null) path.table = s;
                        if (path.shop == null && ExactScoreMath.Parse(s.stage.score) >= ExactScoreMath.Parse(s.stage.target)) Act(session, CommandKind.EndStage);
                        else Act(session, CommandKind.Roll);
                        break;
                    case "Selecting": LockAndSubmit(session, 1); break;
                    case "StageSettlement": Act(session, CommandKind.Continue); break;
                    case "Shop":
                        if (path.shop == null) path.shop = s;
                        // After a boss stage the loot comes first: cash it out (ItemAndSaveTests does the same).
                        if (session.IsLootPending) Act(session, CommandKind.Buy, offer: s.shop.offers.Single(o => o.groupId == "LOOT" && o.category == "gold").offerId);
                        else Act(session, CommandKind.LeaveShop);
                        break;
                    case "StagePreview": Act(session, CommandKind.StartStage); break;
                    case "RunFailed": case "RunWon": path.terminal = s; break;
                    default: throw new InvalidOperationException(spec.id + ": unexpected phase " + s.phase);
                }
            }
            if (path.table == null || path.shop == null || path.terminal == null) throw new InvalidOperationException(spec.id + ": a view is missing");
            return path;
        }
    }

    public sealed partial class GameplayPlayModeTests
    {
        private string GrowthWords115(string id, ControllerDynamicState state)
        {
            var p = app.Config.Controller(id).parameters;
            long value = ControllerRules.GrowthValue(app.Config, id, state);
            return ControllerRules.IsGrowthBase(id) ? "基础分 +" + value :
                ControllerRules.IsGrowthMultiplier(id) ? "得分 " + PlayerNumberFormat.Times(value, 100) :
                ControllerRules.IsGrowthHandAdd(id) ? "牌型倍率 +" + PlayerNumberFormat.Ratio(value, 100) :
                ControllerRules.IsGrowthPerItemBase(id) ? "基础分 +" + (p.baseAddPerItem + value) :
                id == "C148" ? "每剩1次投掷 +" + PlayerNumberFormat.Ratio(p.additivePerUnusedRoll100, 100) + "，另 +" + PlayerNumberFormat.Ratio(value, 100) :
                "加成 +" + PlayerNumberFormat.Ratio(value, 100);
        }

        /// <summary>V115-U03 (independent review round 1, F04): each p1.1.5 growth counter grows once through the game's own commands
        /// (a submission that meets its condition; 囤积居奇 by using an item; 水涨船高 by 2233 growing in the same submission). The
        /// grown value then reads the same, in the card's own words, on the table, in the shop build, in its hover and on the
        /// result page.</summary>
        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V115_U03_RealGrowthOfEachNewCounterReadsTheSameInAllFourViews()
        {
            var specs = new[]
            {
                new Growth115.Spec {id = "C11", pips = new[]{2, 2, 3, 3, 5}},
                new Growth115.Spec {id = "C81", pips = new[]{1, 2, 3, 4, 6}},
                new Growth115.Spec {id = "C83", pips = new[]{1, 2, 3, 4, 5}},
                new Growth115.Spec {id = "C84", pips = new[]{2, 2, 4, 5, 6}},
                new Growth115.Spec {id = "C85", pips = new[]{3, 3, 3, 5, 6}},
                new Growth115.Spec {id = "C08", lockCount = 1},
                new Growth115.Spec {id = "C14", pips = new[]{1, 3, 5, 1, 3}},
                new Growth115.Spec {id = "C18", pips = new[]{2, 4, 2, 4, 6}, colors = "rrbbr", lockCount = 4},
                new Growth115.Spec {id = "C28", pips = new[]{2, 2, 3, 3, 5}},
                new Growth115.Spec {id = "C40", pips = new[]{1, 2, 3, 6, 5}},
                new Growth115.Spec {id = "C75"},
                new Growth115.Spec {id = "C77", rollsRemaining = 0},
                new Growth115.Spec {id = "C102", remainingSubmissions = 1},
                new Growth115.Spec {id = "C144", pips = new[]{2, 4, 6, 2, 4}},
                new Growth115.Spec {id = "C148", increment = 2 * app.Config.Controller("C148").parameters.growthEvent},
                new Growth115.Spec {id = "C153"},
                new Growth115.Spec {id = "C156", target = "2"},
                new Growth115.Spec {id = "C161", others = new[]{"C11"}, pips = new[]{2, 2, 3, 3, 5}},
                new Growth115.Spec {id = "C135", useItem = true},
            };
            // Every growth card p1.1.5 added or turned into a growth card (UPDATE_PLAN 4.4 groups A and C, 4.5, 囤积居奇).
            Assert.That(specs.Select(s => s.id), Is.EquivalentTo(app.Config.controllers.Where(c => ControllerRules.HasGrowthCounter(c.id)).Select(c => c.id)
                .Except("C51 C54 C55 C56 C57 C58 C59 C60 C61 C62 C100 C125 C129 C132 C134 C141".Split(' '))));
            foreach (var spec in specs)
            {
                Growth115 path = null;
                try { path = Growth115.Run(app.Config, spec); }
                catch (Exception e) { Assert.Fail(spec.id + ": " + e.Message); }
                foreach (var (state, view) in new[]{(path.table, "table"), (path.shop, "shop"), (path.terminal, "result")})
                {
                    yield return LoadBoundaryFixture(state);
                    ResumeBoundaryFixture();
                    if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
                    yield return W11Settle();
                    if (state.phase == "RunFailed" || state.phase == "RunWon")
                    {
                        var reveal = FindActive<RectTransform>("RunResult").GetComponentInParent<Art07ScreenReveal>();
                        double deadline = Time.unscaledTimeAsDouble + 6;
                        while (reveal != null && reveal.IsPlaying && Time.unscaledTimeAsDouble < deadline) yield return null;
                    }
                    var card = app.Session.State.controllers.Single(c => c.instanceId == path.instanceId);
                    Assert.That(card.state.growth, Is.GreaterThanOrEqualTo(path.after), spec.id + " " + view + ": the grown value is kept");
                    string full = GrowthWords115(spec.id, card.state), amount = full.Substring(full.IndexOf(' ') + 1);
                    var owner = Button("Controller_" + path.instanceId);
                    VisibleGrowthText114(owner.transform, "State", view == "table" ? full : amount);
                    if (view != "shop") continue;
                    var hover = owner.GetComponent<Art07HoverTip>();
                    hover.show();
                    var sheet = FindActive<RectTransform>("ContentTooltip");
                    var motion = sheet.GetComponent<Art07PanelMotion>();
                    while (motion != null && motion.IsPlaying) yield return null;
                    VisibleGrowthText114(sheet, "State", full);
                    hover.hide();
                }
            }
        }
    }
}
