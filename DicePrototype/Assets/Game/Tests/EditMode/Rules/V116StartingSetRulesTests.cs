using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    // p1.1.6 work package M2 (docs/specs/v116/RULES_DELTA.md 9): the rules-layer side of the starting sets. The session uses
    // these helpers to start a run (V116StartingSetSessionTests); here they are checked on their own.
    public sealed class V116StartingSetRulesTests
    {
        private static GameConfig Read() => JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game", "Data", "P0Config.json"))));
        private GameConfig cfg;
        [SetUp] public void Setup() { cfg = Read(); cfg.Validate(); }

        private static void Rejects(Action<GameConfig> edit, string why)
        {
            var c = Read(); edit(c);
            var e = Assert.Throws<InvalidOperationException>(() => c.Validate(), why);
            Assert.That(e.Message, Does.Contain(why));
        }

        /// <summary>9.1-c, 12-b: a die of a starting set is made from its pips and colours on F01..F06 with weight 1, no texture,
        /// no gold and no glass; the standard set's dice are exactly the dice diceDefinition makes, field by field.</summary>
        [Test]
        public void V116_Sets_ADieOfTheStandardSetIsTheStandardDie()
        {
            var std = cfg.StartingSet(GameConfig.StandardSetId); Assert.That(ReferenceEquals(std, cfg.StartingSet(null)), Is.True); Assert.That(ReferenceEquals(std, cfg.StartingSet("")), Is.True);
            for (int i = 0; i < std.dice.Length; i++)
            {
                var a = DiceFactory.CreateFromSet(cfg, i + 1, std.dice[i]); var b = DiceFactory.CreateStandard(cfg, i + 1);
                Assert.That((a.dieId, a.createdSerial, a.lifetime, a.createdStageId, a.isGlass, a.dataRevision), Is.EqualTo((b.dieId, b.createdSerial, b.lifetime, b.createdStageId, b.isGlass, b.dataRevision)));
                Assert.That(a.faces.Select(f => f.faceId + ":" + f.permanentPip + ":" + f.baseColor + ":" + f.baseWeight + ":" + f.texture + ":" + f.isGold + ":" + f.cultivated),
                    Is.EqualTo(b.faces.Select(f => f.faceId + ":" + f.permanentPip + ":" + f.baseColor + ":" + f.baseWeight + ":" + f.texture + ":" + f.isGold + ":" + f.cultivated)));
            }
            // T-210 (RULES_DELTA v12 4): the fourth ladder die is the one of 4 and 5, so it still shows both colours.
            var ladder = DiceFactory.CreateFromSet(cfg, 4, cfg.StartingSet("ladder").dice[3]);
            Assert.That(ladder.dieId, Is.EqualTo("D004")); Assert.That(ladder.faces.Select(f => f.permanentPip), Is.EqualTo(new[] { 4, 4, 4, 5, 5, 5 })); // T-104
            Assert.That(ladder.faces.Select(f => f.baseColor), Is.EqualTo(new[] { "red", "red", "red", "blue", "blue", "blue" }));
            Assert.Throws<ArgumentException>(() => DiceFactory.CreateFromSet(cfg, 1, new StartingSetDie { faces = new StartingSetFace[5] }));
            Assert.Throws<ArgumentOutOfRangeException>(() => DiceFactory.CreateFromSet(cfg, 0, std.dice[0]));
        }

        /// <summary>9.2: the lookups the session reads a set through.</summary>
        [Test]
        public void V116_Sets_TheLookupsReadTheSetsOfTheConfiguration()
        {
            Assert.That(GameConfig.StartingSetIds, Is.EqualTo(new[] { "std", "red", "elite", "ladder", "pairs", "gold", "oct" })); // T-104
            Assert.That(cfg.startingSets.Select(s => s.id), Is.EqualTo(GameConfig.StartingSetIds));
            foreach (string id in GameConfig.StartingSetIds) { Assert.That(cfg.IsStartingSet(id), Is.True, id); Assert.That(cfg.StartingSet(id).id, Is.EqualTo(id)); }
            Assert.That(cfg.IsStartingSet(null), Is.True, "no set is the standard set"); Assert.That(cfg.IsStartingSet(""), Is.True);
            foreach (string id in new[] { "purple", "STD", " std", "D1", "blue", "crowd" }) { Assert.That(cfg.IsStartingSet(id), Is.False, id); Assert.Throws<ArgumentException>(() => cfg.StartingSet(id), id); }
            // T-104 (RULES_DELTA v117 4-d): no set of p1.1.7 raises a colour; the lookup still reads a set that does.
            foreach (var set in cfg.startingSets) foreach (string color in new[] { "all_blue", "all_red" }) Assert.That(cfg.StartingColorLevel(set, color), Is.Zero, set.id);
            cfg.StartingSet("pairs").colorLevels.all_blue = 2;
            Assert.That(cfg.StartingColorLevel(cfg.StartingSet("pairs"), "all_blue"), Is.EqualTo(2)); Assert.That(cfg.StartingColorLevel(cfg.StartingSet("pairs"), "all_red"), Is.Zero);
            Assert.That(cfg.StartingColorLevel(cfg.StartingSet("std"), "all_blue"), Is.Zero); Assert.That(cfg.StartingColorLevel(null, "all_blue"), Is.Zero); Assert.That(cfg.StartingColorLevel(cfg.StartingSet("pairs"), "pair"), Is.Zero);
        }

        /// <summary>9.2 (elite): the set's rolls join the budget like the roll enchantment: added to the base, under a boss's
        /// delta, never below 1 before the stage's item rolls, and overridden by a boss's fixed rolls.</summary>
        [Test]
        public void V116_Sets_TheSetsRollsJoinTheBudgetAndFixedRollsOverrideThem()
        {
            var none = Array.Empty<ControllerInstance>();
            Assert.That(ControllerRules.RollBudget(none, cfg), Is.EqualTo(3)); Assert.That(ControllerRules.RollBudget(none, cfg, 0, null, null, 1), Is.EqualTo(4));
            Assert.That(ControllerRules.RollBudget(none, cfg, 2, null, null, 1), Is.EqualTo(6), "the stage's item rolls on top");
            var enchanted = new ControllerInstance { definitionId = "C01", instanceId = "c1", acquiredSerial = 1 }; enchanted.SetEnchantments(new[] { "roll1" });
            Assert.That(ControllerRules.RollBudget(new[] { enchanted }, cfg, 0, null, null, 1), Is.EqualTo(5));
            var fixedRolls = cfg.bossModifiers.Single(m => m.effects.Contains("RollsFixed"));
            Assert.That(ControllerRules.RollBudget(new[] { enchanted }, cfg, 0, null, StageRules.For(cfg, fixedRolls.id, Array.Empty<string>()), 1), Is.EqualTo(fixedRolls.amount));
            Assert.That(ControllerRules.RollBudget(none, cfg, 0, null, new StageRules { rollsDelta = -5 }, 1), Is.EqualTo(1), "never below one");
            Assert.That(ControllerRules.RollBudget(none, cfg, 0, null, new StageRules { rollsDelta = -1 }, 1), Is.EqualTo(3));
            Assert.That(ControllerRules.RollBudget(none, cfg, 0, null, new StageRules { silence = true }, 1), Is.EqualTo(4), "silence takes the enchantment's roll, not the set's");
        }

        /// <summary>9.1-c, 12-b: the configuration check holds the standard die to what a set's die is, so the standard set
        /// keeps starting with diceDefinition's dice.</summary>
        [Test]
        public void V116_Sets_TheCheckHoldsTheStandardDieToWhatASetsDieIs()
        {
            const string why = "The standard die must be what a starting set's die is";
            Rejects(c => c.diceDefinition.faces[2].baseWeight = 2, why);
            Rejects(c => c.diceDefinition.faces[0].texture = "smooth", why);
            Rejects(c => c.diceDefinition.faces[5].isGold = true, why);
            Rejects(c => c.diceDefinition.isGlass = true, why);
        }
    }
}
