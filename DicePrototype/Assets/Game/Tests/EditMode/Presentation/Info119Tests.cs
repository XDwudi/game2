using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// V1.1.9 (docs/specs/v119/DEV_PLAN.md C, D): the sheets take a printed effect apart into numbers, conditions and rules.
    /// Nothing of a text may be lost on the way, every picture a sheet asks for must be there, and the terms of the handbook
    /// say the numbers of the configuration.
    /// </summary>
    public sealed class Info119Tests
    {
        private GameConfig cfg; private CardFaceView116.Catalog catalog;
        [SetUp] public void Setup()
        {
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate();
            catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Data/CardText114.json")));
        }
        private IEnumerable<(string id, int star, string effect, string[] rows)> Effects()
        {
            foreach (var card in catalog.cards)
            {
                yield return (card.id, 1, card.effect, card.tips.Concat(card.more).ToArray());
                yield return (card.id, 2, card.diamond.effect, card.diamond.tips.Concat(card.diamond.more).ToArray());
            }
        }
        /// <summary>The same of everything that is no card: what it does, and its rules one by one as the sheets list them.</summary>
        private IEnumerable<(string id, string effect, string[] rows)> Others()
        {
            string[] Rows(string details) => (details ?? "").Split('；', '\n').Select(t => t.Trim()).Where(t => t.Length > 0).ToArray();
            foreach (var item in cfg.consumables) yield return (item.id, item.shortText, Rows(item.details));
            foreach (var service in cfg.services) yield return (service.id, service.shortText, Rows(service.details));
            foreach (var upgrade in cfg.diceUpgrades) yield return (upgrade.id, upgrade.shortText, Rows(upgrade.details));
            foreach (var boss in cfg.bossModifiers) yield return (boss.id, boss.shortText, Rows(boss.details));
            foreach (var loot in cfg.lootKinds) yield return (loot.id, loot.shortText, Rows(loot.details));
        }
        private Term119[] Terms(string set = null, string cycle = "查看本章") => Terms119.All(cfg, cfg.StartingSet(set), cycle);
        private static Sprite Picture(string icon) => Resources.Load<Sprite>("Info119/Icons/i_" + icon);

        /// <summary>Every word and number of every card's effect, at both stars, and of every item, service, upgrade, boss and prize is in
        /// the parts in the same order.</summary>
        [Test] public void V119_C_PartsKeepEveryWordOfEveryEffect()
        {
            int seen = 0;
            foreach (var (id, star, effect, _) in Effects())
            {
                var parts = EffectParts119.Of(effect);
                Assert.That(parts, Is.Not.Empty, id + "#" + star);
                Assert.That(EffectParts119.Flat(parts), Is.EqualTo(EffectParts119.Flat(effect)), id + "#" + star);
                foreach (var part in parts) Assert.That(part.when.Length + part.values.Count, Is.GreaterThan(0), id + "#" + star);
                seen++;
            }
            Assert.That(seen, Is.EqualTo(cfg.controllers.Count() * 2)); seen = 0;
            foreach (var (id, effect, _) in Others())
            {
                Assert.That(effect, Is.Not.Null.And.Not.Empty, id); var parts = EffectParts119.Of(effect); Assert.That(parts, Is.Not.Empty, id);
                Assert.That(EffectParts119.Flat(parts), Is.EqualTo(EffectParts119.Flat(effect)), id); seen++;
            }
            Assert.That(seen, Is.EqualTo(cfg.consumables.Count() + cfg.services.Count() + cfg.diceUpgrades.Count() + cfg.bossModifiers.Count() + cfg.lootKinds.Count()).And.GreaterThan(60));
        }

        /// <summary>The number of an effect is taken out of its sentence: worked examples of each shape of text.</summary>
        [Test] public void V119_C_PartsOfEachShape()
        {
            var one = EffectParts119.Of("提交里没有红骰时，得分 ×3。").Single();
            Assert.That((one.when, one.values.Single().Text, one.growth), Is.EqualTo(("提交里没有红骰时", "得分 ×3", false)));
            var grows = EffectParts119.Of("提交栏没放满时，加成 +2；每次生效再 +0.3。");
            Assert.That(grows.Select(p => p.growth), Is.EqualTo(new[] { false, true })); Assert.That(grows[1].Line, Is.EqualTo("每次生效再 +0.3"));
            var note = EffectParts119.Of("本关首次提交 2 颗点数不同时，后一颗变成前一颗。").Single();
            Assert.That(note.Note, Is.True); Assert.That(note.when, Is.EqualTo("本关首次提交 2 颗点数不同时，后一颗变成前一颗"));
            Assert.That(EffectParts119.Of("提交的奇数点都按大 1 点算，每颗计分再 +20。").SelectMany(p => p.values).Single().Text, Is.EqualTo("每颗计分再 +20"));
            var run = EffectParts119.Of("有顺子时得分 ×1.5，每多 1 个连续点数再 +2。");
            Assert.That(run.Select(p => p.when), Is.EqualTo(new[] { "有顺子时", "每多 1 个连续点数再" })); Assert.That(run[1].values.Single().Text, Is.EqualTo("得分倍率 +2"));
            Assert.That(EffectParts119.Of(null), Is.Empty); Assert.That(EffectParts119.Of(" "), Is.Empty);
        }

        /// <summary>The one line about a diamond is either the whole sentence or numbers that stand in it; it is never longer.</summary>
        [Test] public void V119_C_DiamondChangeSaysOnlyTheDiamondsNumbers()
        {
            foreach (var card in catalog.cards)
            {
                string change = EffectParts119.Change(card.effect, card.diamond.effect), whole = EffectParts119.Flat(card.diamond.effect);
                Assert.That(change, Is.Not.Empty, card.id); Assert.That(change.Length, Is.LessThanOrEqualTo(card.diamond.effect.Length), card.id);
                foreach (Match number in Regex.Matches(change, @"[+−×]\d[\d.]*%?")) Assert.That(whole, Does.Contain(number.Value), card.id + ": " + change);
                if (card.effect != card.diamond.effect) Assert.That(EffectParts119.Flat(change), Is.Not.EqualTo(EffectParts119.Flat(card.effect)), card.id);
            }
        }

        /// <summary>Every picture a sheet can ask for by a text of the game is in the build.</summary>
        [Test] public void V119_C_EveryIconExists()
        {
            var asked = new Dictionary<string, string>(StringComparer.Ordinal);
            void Ask(string icon, string text) { if (!asked.ContainsKey(icon)) asked[icon] = text; }
            foreach (var (_, _, effect, rows) in Effects())
            {
                foreach (var part in EffectParts119.Of(effect)) { Ask(InfoIcon119.Row(part.Line), part.Line); foreach (var value in part.values) Ask(InfoIcon119.Value(value.Text), value.Text); }
                foreach (string row in rows) Ask(InfoIcon119.Row(row), row);
            }
            foreach (var (_, effect, rows) in Others())
            {
                foreach (var part in EffectParts119.Of(effect)) { Ask(InfoIcon119.Row(part.Line), part.Line); foreach (var value in part.values) Ask(InfoIcon119.Value(value.Text), value.Text); }
                foreach (string row in rows) Ask(InfoIcon119.Row(row), row);
            }
            foreach (var card in catalog.cards) { Ask(InfoIcon119.Value(card.faceValue), card.faceValue); Ask(InfoIcon119.Value(card.diamond.faceValue), card.diamond.faceValue); }
            foreach (string text in cfg.bossModifiers.Select(m => m.details).Concat(cfg.bossModifiers.Select(m => m.shortText)).Where(t => !string.IsNullOrEmpty(t))) foreach (string row in text.Split('；')) Ask(InfoIcon119.Row(row), row);
            foreach (string state in new[] { "预计生效", "选好骰子后显示是否生效", "卖 3 金币", "本关生效", "本关只算最高一手", "−2 金", "本手不计分，关卡结算时改造骰面", "金币不够", "" }) Ask(InfoIcon119.State(state), state);
            foreach (var term in Terms()) Ask(term.icon, term.name); foreach (string group in Terms119.Groups) Ask(Terms119.GroupIcon(group), group);
            foreach (string fixedOne in new[] { "ban", "order", "lock", "gold", "boss", "gift", "coin", "dice", "hand", "bag", "shop", "tool", "info", "up", "grow", "enchant", "merge", "diamond", "slot", "tag", "trait", "shield", "seed", "copy", "undo" }) Ask(fixedOne, "a sheet");
            foreach (var icon in asked) Assert.That(Picture(icon.Key) != null, Is.True, "Info119/Icons/i_" + icon.Key + " for \"" + icon.Value + "\"");
            Assert.That(asked.Count, Is.GreaterThan(30));
        }

        /// <summary>v1.2 (RULES_DELTA v12 3.1): the number a card prints for certain dice has the picture of a die face and the colour of
        /// score points (GameApp.BadgeTint114 asks the same OnDice), wherever on the row the dice are.</summary>
        [Test] public void V12_ANumberThatLiesOnDiceLooksLikeOne()
        {
            foreach (string id in new[] { "C06", "C27", "C50", "C70", "C76", "C108" })
                foreach (string text in new[] { catalog.cards.Single(c => c.id == id).faceValue, catalog.cards.Single(c => c.id == id).diamond.faceValue })
                { Assert.That(InfoIcon119.OnDice(text), Is.True, id + ": " + text); Assert.That(InfoIcon119.Value(text), Is.EqualTo("face"), id + ": " + text); }
            // Every other printed number that names a place on the row is one too.
            foreach (var card in catalog.cards) foreach (string text in new[] { card.faceValue, card.diamond.faceValue }) if (Regex.IsMatch(text, "^(第.颗|首颗|中间|末颗|每颗) ?[+×]")) Assert.That(InfoIcon119.OnDice(text), Is.True, card.id + ": " + text);
            // On the sheet the number stands alone and the condition beside it.
            foreach (string id in new[] { "C06", "C27", "C50", "C70", "C76" }) { var part = EffectParts119.Of(catalog.cards.Single(c => c.id == id).effect).Single(); Assert.That(part.values.Single().kind, Does.EndWith("计分"), id); Assert.That(part.when, Is.Not.Empty.And.Not.Contains("计分"), id); }
        }

        /// <summary>Only what is refused or does nothing now has the sign of a prohibition.</summary>
        [Test] public void V119_C_AStateThatForbidsNothingHasNoProhibitionSign()
        {
            foreach (string calm in new[] { "预计生效", "现在能用", "免费", "选好骰子后显示是否生效", "卖 3 金币", "本关生效", "本关只算最高一手", "−2 金", "本手不计分，关卡结算时改造骰面" }) Assert.That(InfoIcon119.State(calm), Is.Not.EqualTo("ban"), calm);
            foreach (string no in new[] { "不会生效，还差条件", "本关失效", "金币不够", "卡牌栏位已满" }) Assert.That(InfoIcon119.State(no), Is.EqualTo("ban"), no);
            // A rule row: what counts too, a limit and a reassurance are no refusals.
            foreach (var (text, icon) in new[] { ("不带对子的顺子也算", "check"), ("本关失效的也算", "check"), ("四条只算 1 种点数", "cap"), ("每手只能用一种浪潮", "cap"), ("没提交时不会碎", "shield"), ("三条带一对、双三条也算，四条不算", "info"),
                ("不够 4 张时，有几张给几张", "info"), ("临时骰不算", "ban"), ("道具栏满了就不给", "ban"), ("放在最右边没有效果", "ban"),
                ("满 8 颗时要换掉 1 颗，换掉的不退钱", "info"), ("本店立刻多 1 张，卖掉的位置不补货", "tag"), ("加格数的卡失效时，提交栏也会变短", "submit") }) Assert.That(InfoIcon119.Row(text), Is.EqualTo(icon), text);
        }

        /// <summary>The example dice name content that exists, are written as the reader expects them and are drawn in every style.</summary>
        [Test] public void V119_D_ExampleDiceAreReadableAndDrawn()
        {
            foreach (string id in Examples119.Ids)
            {
                string content = id.Split('#')[0]; bool known = content[0] == 'C' ? cfg.controllers.Any(c => c.id == content) : content[0] == 'I' ? cfg.consumables.Any(c => c.id == content) : cfg.bossModifiers.Any(m => m.id == content);
                Assert.That(known, Is.True, id); var dice = Examples119.Read(Examples119.Of(content, id.EndsWith("#2", StringComparison.Ordinal) ? 2 : 1));
                Assert.That(dice.Count(d => d.what == 'd'), Is.InRange(1, 8), id);
            }
            Assert.That(Examples119.Of("C15", 1), Is.Not.EqualTo(Examples119.Of("C15", 2))); Assert.That(Examples119.Of("C01"), Is.Null); Assert.That(Examples119.Read(null), Is.Empty);
            Assert.Throws<FormatException>(() => Examples119.Read("x4"));
            // Only a card that speaks of the dice left behind shows dice apart from the submitted ones.
            foreach (var card in catalog.cards) foreach (int star in new[] { 1, 2 })
            {
                string dice = Examples119.Of(card.id, star), said = card.effect + string.Join("", card.tips) + string.Join("", card.more ?? Array.Empty<string>()); if (dice == null || dice.IndexOf('|') < 0) continue;
                Assert.That(said.Contains("留") || said.Contains("骰池") || said.Contains("没提交") || said.Contains("没有提交"), Is.True, card.id + ": " + said);
            }
            foreach (var theme in ThemeRegistry.All) for (int n = 1; n <= 8; n++) foreach (string colour in new[] { "red", "blue" })
                Assert.That(Resources.Load<Sprite>("Info119/Dice/" + theme.Id + "/die_" + colour + n) != null, Is.True, theme.Id + " " + colour + n);
        }

        /// <summary>The terms: each once, in one of the four groups, with a sentence, and with the configuration's numbers.</summary>
        [Test] public void V119_D_TermsSayTheConfiguredNumbers()
        {
            var terms = Terms(); Assert.That(terms.Select(t => t.id).Distinct().Count(), Is.EqualTo(terms.Length)); Assert.That(terms.Select(t => t.name).Distinct().Count(), Is.EqualTo(terms.Length));
            foreach (var term in terms)
            {
                Assert.That(Terms119.Groups, Does.Contain(term.group), term.id); Assert.That(term.lines, Is.Not.Empty, term.id); Assert.That(term.lines.All(l => !string.IsNullOrWhiteSpace(l)), Is.True, term.id);
                if (term.dice != null) Assert.That(Examples119.Read(term.dice), Is.Not.Empty, term.id);
            }
            string Said(string id) => string.Join(" ", terms.Single(t => t.id == id).lines);
            Assert.That(Said("glass"), Does.Contain("×" + cfg.glassContributionMultiplier).And.Contain(cfg.glassBreakPercent + "%"));
            Assert.That(Said("rolls"), Does.Contain("+" + cfg.bonusPerUnusedRoll)); Assert.That(Said("weight"), Does.Contain("最高 " + cfg.maxFaceWeight));
            Assert.That(Said("temp"), Does.Contain(cfg.maxTemporaryDice + " 颗")); Assert.That(Said("straight"), Does.Contain(cfg.minStraightLength + " 颗连续"));
            Assert.That(Said("interest"), Does.Contain("每存 " + cfg.interestDivisor + " 金币").And.Contain("最多 " + cfg.maxInterestPrincipal / cfg.interestDivisor + " 金币"));
            var set = cfg.StartingSet(null); Assert.That(Said("slot"), Does.Contain("开局 " + set.initialControllerSlots + " 个").And.Contain("最多 " + cfg.maxControllerInstances + " 张"));
            var risk = cfg.stages.First(s => s.riskEnabled); Assert.That(Said("stage"), Does.Contain(risk.normalReward + " 变成 " + risk.riskReward));
            foreach (var card in cfg.controllers.Where(c => c.isCultivation)) Assert.That(Said("cultivation"), Does.Contain(card.displayName));
            Assert.That(string.Join(" ", Terms(null, "查看本组").Single(t => t.id == "boss").lines), Does.Contain("查看本组"));
        }

        /// <summary>A card's page offers the terms its text uses, the most telling first, and no more than asked for.</summary>
        [Test] public void V119_D_TermsOfAText()
        {
            var all = Terms();
            Assert.That(Terms119.Of(all, "每有 1 颗留池骰，加成 +2；再计 1 次", 4).Select(t => t.id), Is.EqualTo(new[] { "again", "pool", "add" }));
            Assert.That(Terms119.Of(all, "加成 +2，得分 ×3，再计 1 次，红组，顺子", 2).Length, Is.EqualTo(2));
            Assert.That(Terms119.Of(all, "", 4, "trait").Select(t => t.id), Is.EqualTo(new[] { "trait" })); Assert.That(Terms119.Of(all, null, 4), Is.Empty);
            // A word with another meaning brings no term: "合成一个红组" is no diamond, a card that may break has no weight, spare submissions are no spare rolls.
            string[] Terms119Of(string id) { var e = Effects().First(x => x.id == id); return Terms119.Of(all, e.effect + " " + string.Join(" ", e.rows), 9).Select(t => t.id).ToArray(); }
            Assert.That(Terms119Of("C25"), Does.Not.Contain("diamond").And.Contain("red")); Assert.That(Terms119Of("C42"), Does.Not.Contain("weight")); Assert.That(Terms119Of("C34"), Does.Contain("weight"));
            Assert.That(Terms119Of("C59"), Does.Not.Contain("rolls")); Assert.That(Terms119Of("C148"), Does.Contain("rolls"));
            int with = Effects().Count(e => Terms119.Of(all, e.effect + " " + string.Join(" ", e.rows), 4).Length > 0);
            Assert.That(with, Is.GreaterThan(cfg.controllers.Count() * 2 * 4 / 5), "Most cards use a term.");
        }

        /// <summary>The hand over the score: the hand of the cards and the hand of the multiplier are named apart only when they are
        /// two hands; a straight that comes with the hand is one line, not a second hand.</summary>
        [Test] public void V119_A_HandLineNamesASecondHandOnlyWhenThereIsOne()
        {
            Assert.That(GameApp.HandLine119("三条", "three_kind", "三条", "three_kind"), Is.EqualTo("三条"));
            Assert.That(GameApp.HandLine119("三条带一对", "full_house", "三条带一对＋顺子", "full_house"), Is.EqualTo("三条带一对＋顺子"));
            Assert.That(GameApp.HandLine119("三条带一对", "full_house", "四条", "four_kind"), Is.EqualTo("三条带一对，按四条算"));
            Assert.That(GameApp.HandLine119("散点", null, "顺子", null), Is.EqualTo("散点，按顺子算"));
        }
    }
}
