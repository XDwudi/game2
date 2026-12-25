using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// V1.1.7 S1 (docs/specs/v117/briefs/S1_SHOP_LAYOUT.md): the parts of the regrouped shop that need no screen: which zone
    /// shows which goods, the tags of the services, the shelf's own words against the configuration, and the layout of a die's
    /// faces for six and for eight faces.
    /// </summary>
    public sealed class V117ShopZoneTests
    {
        private GameConfig cfg;
        [OneTimeSetUp] public void Load() { cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate(); }

        [TestCase("controller", "ControllerShelf")]
        [TestCase("hand_upgrade", "ShopHands")]
        [TestCase("color_upgrade", "ShopHands")]
        [TestCase("consumable", "ShopItems")]
        [TestCase("service", "ShopServices")]
        [TestCase("new_die", "DiceCounter")]
        [TestCase("die_upgrade", "FaceCounter")]
        [TestCase("enchantment", null)]
        public void S1_EveryKindOfGoodHasOneZone(string category, string zone)
        {
            Assert.That(GameApp.ShopZoneOf117(category), Is.EqualTo(zone));
            if (zone != null && zone != GameApp.CardsZone117) Assert.That(GameApp.GoodsZones117, Does.Contain(zone));
        }

        /// <summary>Brief requirement 2: permanent for O01, O02, O05-O08 and O10; at once for O04, O09 and O11. O03 (a new die,
        /// sold in 买骰子) is never on the service shelf; it is judged so that every configured service is.</summary>
        [Test] public void S1_ServiceTagsAreTheOnesOfTheBrief()
        {
            string[] permanent = { "O01", "O02", "O05", "O06", "O07", "O08", "O10" }, atOnce = { "O03", "O04", "O09", "O11" };
            Assert.That(cfg.services.Select(s => s.id), Is.EquivalentTo(permanent.Concat(atOnce)), "every service is judged");
            foreach (string id in permanent) Assert.That(GameApp.ServiceTag117(id), Is.EqualTo("本局永久"), id);
            foreach (string id in atOnce) Assert.That(GameApp.ServiceTag117(id), Is.EqualTo("立即生效"), id);
        }

        /// <summary>The shorter words of the square cells, the plaques and the face bars name goods that exist, take at most two lines, and
        /// carry no number that the good's configured rules do not have.</summary>
        [Test] public void S1_ShelfWordsCarryTheNumbersOfTheConfiguration()
        {
            foreach (var c in cfg.consumables) Assert.That(GameApp.ShelfWords117.ContainsKey(c.id), Is.True, c.id + " has words for a small cell");
            foreach (var pair in GameApp.ShelfWords117)
            {
                var item = cfg.consumables.FirstOrDefault(c => c.id == pair.Key); var upgrade = cfg.diceUpgrades.FirstOrDefault(u => u.id == pair.Key); var service = cfg.services.FirstOrDefault(s => s.id == pair.Key);
                Assert.That(item != null || upgrade != null || service != null, Is.True, pair.Key + " is an item, a service or a face upgrade");
                string rules = item != null ? item.shortText + item.details : upgrade != null ? upgrade.shortText + upgrade.details : service.shortText + service.details;
                Assert.That(pair.Value.Split('\n').Length, Is.LessThanOrEqualTo(2), pair.Key);
                var known = Regex.Matches(rules, @"\d+(\.\d+)?").Cast<Match>().Select(m => m.Value).ToArray();
                foreach (Match number in Regex.Matches(pair.Value, @"\d+(\.\d+)?")) Assert.That(known, Does.Contain(number.Value), pair.Key + " says " + number.Value + "; the rules: " + rules);
                // N1B B5: a number with a sign has it in the rules too (U08 adds what U09 takes away).
                foreach (Match signed in Regex.Matches(pair.Value, @"[+−×]\d+(\.\d+)?")) Assert.That(rules.Replace(" ", ""), Does.Contain(signed.Value), pair.Key + " says " + signed.Value + "; the rules: " + rules);
            }
            foreach (string id in new[] { "U08", "U09" }) Assert.That(GameApp.ShelfWords117.ContainsKey(id), Is.True, id + " is told by the shelf's own words");
        }

        [TestCase(6, false, 6, 1)]
        [TestCase(6, true, 3, 2)]
        [TestCase(8, false, 4, 2)]
        [TestCase(8, true, 4, 2)]
        [TestCase(4, false, 4, 1)]
        [TestCase(20, true, 10, 2)]
        public void S1_FacesOfADieInRows(int faces, bool block, int perRow, int rows)
        {
            Assert.That(GameApp.FacesPerRow117(faces, block), Is.EqualTo(perRow));
            Assert.That(GameApp.FaceRows117(faces, block), Is.EqualTo(rows));
            Assert.That(perRow * rows, Is.GreaterThanOrEqualTo(faces), "every face has a place");
        }

        [Test] public void S1_FaceBlockFitsItsAreaForSixAndEightFaces()
        {
            const float w = 124, h = 80, gap = 4;
            foreach (int faces in new[] { 6, 8 })
            {
                float tile = GameApp.FaceBlockTile117(faces, w, h, gap); int perRow = GameApp.FacesPerRow117(faces, true), rows = GameApp.FaceRows117(faces, true);
                Assert.That(tile, Is.GreaterThanOrEqualTo(24), faces + " faces stay readable");
                Assert.That(perRow * tile + (perRow - 1) * gap, Is.LessThanOrEqualTo(w), faces + " faces across");
                Assert.That(rows * tile + (rows - 1) * gap, Is.LessThanOrEqualTo(h), faces + " faces down");
            }
        }
    }
}
