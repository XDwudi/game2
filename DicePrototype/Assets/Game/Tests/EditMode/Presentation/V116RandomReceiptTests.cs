using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using DiceCraft.Core;

namespace DiceCraft.Presentation.Tests
{
    public sealed class V116RandomReceiptTests
    {
        private GameConfig cfg;

        [SetUp]
        public void Setup()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json"));
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json));
            cfg.Validate();
        }

        private static ControllerInstance Card(string id, int serial, int star = 1) =>
            new ControllerInstance { definitionId = id, instanceId = "c" + serial, acquiredSerial = serial, star = star };

        private SubmissionSnapshot Hand(int[] pips, params ControllerInstance[] cards) => new SubmissionSnapshot
        {
            runId = "run", handId = "hand", configVersion = cfg.configVersion, capacity = 5, wallet = 7,
            equippedControllers = cards, mimicBindings = ControllerRules.FreezeBindings(cards),
            dice = pips.Select((p, i) => new SubmissionDie { dieId = "d" + i, faceId = "F01",
                currentPip = p, currentColor = "blue", permanentSixFaceSum = 21 }).ToArray()
        };

        private PresentationReceipt Present(SubmissionSnapshot hand)
        {
            var result = ScoreCalculator.Evaluate(hand, cfg);
            var receipt = new CommandReceipt { commandId = "test", submission = new SubmissionRecord { snapshot = hand, breakdown = result } };
            string original = JsonUtility.ToJson(hand);
            var view = PresentationReceiptAdapter.Build(receipt, null, new RunState { runId = "run", phase = "HandReady" }, cfg);
            Assert.That(view.ScoreDecimal, Is.EqualTo(result.score));
            Assert.That(JsonUtility.ToJson(hand), Is.EqualTo(original));
            return view;
        }

        [TestCase(1, 2, 0, 1, "1/2", "1")]
        [TestCase(2, 2, 0, 1, "1", "1")]
        [TestCase(2, 1, 0, 1, "1/2", "1/2")]
        [TestCase(1, 2, 1, 2, "1", "1")]
        [TestCase(1, 2, 2, 2, "1", "1")]
        [TestCase(1, 2, 3, 3, "3/2", "3/2")]
        [TestCase(1, 2, 8, 8, "4", "4")]
        [TestCase(2, 2, -1, 1, "1/2", "1/2")]
        public void W9_C53_OneRevealAndSeparateFactors(int mimic, int owner, int position, int units2, string copyValue, string ownerValue)
        {
            var hand = Hand(new[] { 5 }, Card("C41", 1, mimic), Card("C53", 2, owner));
            hand.resolvedRandomChoices = new[] { new RandomMultiplierChoice { ownerInstanceId = "c2", position = position, units2 = units2 } };
            var view = Present(hand);
            var reveal = view.Events.Single(e => e.EffectFamily == "random_reveal");
            Assert.That(reveal.SourceEmitterIds, Is.EqualTo(new[] { "c1", "c2" }));
            Assert.That(reveal.Operand, Is.EqualTo(ownerValue));
            Assert.That(reveal.AfterValue, Is.EqualTo(ownerValue));
            Assert.That(view.Events.Where(e => e.EffectFamily == "controller").Select(e => e.Operand),
                Is.EqualTo(new[] { copyValue, ownerValue }));
        }

        [Test]
        public void W9_C53_SeparateOwnersChainAndBoss()
        {
            var hand = Hand(new[] { 5 }, Card("C41", 1, 2), Card("C41", 2), Card("C53", 3, 2), Card("C53", 4));
            hand.modifierId = "B29";
            hand.resolvedRandomChoices = new[]
            {
                new RandomMultiplierChoice { ownerInstanceId = "c3", position = 0, units2 = 1 },
                new RandomMultiplierChoice { ownerInstanceId = "c4", position = 8, units2 = 8 }
            };
            var view = Present(hand);
            var draws = view.Events.Where(e => e.EffectFamily == "random_reveal").ToArray();
            Assert.That(draws.Select(e => e.Operand), Is.EqualTo(new[] { "1", "4" }));
            Assert.That(draws[0].SourceEmitterIds, Is.EqualTo(new[] { "c1", "c2", "c3" }));
            Assert.That(draws[1].SourceEmitterIds, Is.EqualTo(new[] { "c4" }));
            Assert.That(view.Events.Where(e => e.EffectFamily == "controller").Select(e => e.Operand),
                Is.EqualTo(new[] { "1/2", "1/2", "1", "5/2" }));
        }

        [TestCase("C44", "14", "56", "7", "28")]
        [TestCase("C48", "15", "60", "7", "30")]
        [TestCase("C160", "25", "100", "12", "50")]
        public void W9_Base_OneStarAndDiamond(string ability, string low, string high, string halfLow, string halfHigh)
        {
            var a = Card(ability, 1);
            var b = Card(ability, 2, 2);
            var hand = ability == "C160" ? Hand(new[] { 4 }, a, b, Card("C68", 3)) : Hand(new[] { 1, 1, 3, 3 }, a, b);
            void Check(string first, string second)
            {
                var events = Present(hand).Events.Where(e => e.EffectFamily == "controller_base").ToArray();
                Assert.That(events.Select(e => e.EmitterId), Is.EqualTo(new[] { "c1", "c2" }));
                Assert.That(events.Select(e => e.Operand), Is.EqualTo(new[] { first, second }));
                Assert.That(events[0].AfterValue, Is.EqualTo(events[1].BeforeValue));
            }
            Check(low, high);
            hand.modifierId = "B39";
            Check(halfLow, halfHigh);
            a.definitionId = "C41";
            hand.mimicBindings = ControllerRules.FreezeBindings(hand.equippedControllers);
            Check(halfLow, halfHigh);
        }

        /// <summary>v1.2 (RULES_DELTA v12 3.1; T-221): six adds that used to stand on the whole hand's line lie on dice. The receipt
        /// shows each on its die, from the card or the mimic that gave it, halved one by one by the boss. The hand is 1 1 3 3 with
        /// two dice left in the pool after three rolls; C70's rate is calibrated, so it is read from the configuration.</summary>
        [TestCase("C27", 10, 40, new[] { 0, 1, 2, 3 })]
        [TestCase("C50", 30, 120, new[] { 3 })]
        [TestCase("C06", 12, 48, new[] { 0, 2 })]
        [TestCase("C108", 6, 24, new[] { 0 })]
        [TestCase("C76", 30, 120, new[] { 1 })]
        [TestCase("C70", -1, -1, new[] { 0 })]
        public void V12_AnAddThatLiesOnADieIsShownOnThatDie(string ability, int low, int high, int[] dice)
        {
            if (ability == "C70") { low = 2 * cfg.Controller(ability).parameters.baseAddPerPoolDie; high = 2 * cfg.Controller(ability).diamondParameters.baseAddPerPoolDie; Assert.That(low, Is.GreaterThan(1)); Assert.That(high, Is.GreaterThan(low)); }
            var a = Card(ability, 1); var b = Card(ability, 2, 2); var hand = Hand(new[] { 1, 1, 3, 3 }, a, b);
            hand.rollsUsed = 3; hand.poolDice = new[] { 4, 5 }.Select((p, i) => new PoolDie { dieId = "p" + i, faceId = "F01", currentPip = p, currentColor = "blue" }).ToArray();
            void Check(int first, int second)
            {
                var view = Present(hand); Assert.That(view.Events.Any(e => e.EffectFamily == "controller_base"), Is.False, "nothing on the whole hand's line");
                foreach (var row in new[] { (id: "c1", amount: first), (id: "c2", amount: second) })
                {
                    var events = view.Events.Where(e => e.EffectFamily == "contribution" && e.EmitterId == row.id).ToArray();
                    Assert.That(events.Select(e => e.TargetDieIds.Single()), Is.EqualTo(dice.Select(i => "d" + i)), row.id); Assert.That(events.Select(e => e.Operand), Is.All.EqualTo(row.amount.ToString()), row.id);
                }
            }
            Check(low, high); hand.modifierId = "B39"; Check(low / 2, high / 2);
            a.definitionId = "C41"; hand.mimicBindings = ControllerRules.FreezeBindings(hand.equippedControllers); Check(low / 2, high / 2);
        }

        [Test]
        public void W9_Base_OddHalvesUseTheFrozenWholeHandTotal()
        {
            var hand = Hand(new[] { 4 }, Card("C160", 1), Card("C160", 2, 2), Card("C160", 3), Card("C68", 4));
            hand.modifierId = "B39";
            Assert.That(Present(hand).Events.Where(e => e.EffectFamily == "controller_base").Select(e => e.Operand),
                Is.EqualTo(new[] { "12", "50", "13" }));
        }

        [Test]
        public void W9_Base_GoldIsNotNarrowedToInt64()
        {
            var hand = Hand(new[] { 4 }, Card("C44", 1, 2), Card("C44", 2));
            hand.wallet = long.MaxValue;
            Assert.That(Present(hand).Events.Where(e => e.EffectFamily == "controller_base").Select(e => e.Operand),
                Is.EqualTo(new[] { "73786976294838206456", "18446744073709551614" }));
        }
    }
}
