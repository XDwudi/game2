using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// V1.1.6 work package W8a (docs/specs/v116/briefs/W8A_DEFAULT_ART_TEXT.md, acceptance W8A-3): the line breaks of the
    /// p1.1.6 texts. A list of numbers of one unit ("1、2、4点") and a large number with its Q12 unit ("3.4 亿", "1,235 万亿")
    /// never end a line in their middle, nor do the new lexicon words; lists without a unit keep their breaks after the commas.
    /// Every text is wrapped at every width from its widest unbreakable piece to its whole width, two to six lines, balanced
    /// and not, with a fixed advance (a CJK character one em, the rest about half), so the rules are checked apart from fonts.
    /// </summary>
    public sealed class V116LineBreakTests
    {
        [Serializable] private sealed class Lexicon { public int version; public string[] words; }
        private LineBreak21 breaker;
        private string[] words;
        private GameConfig cfg;

        [OneTimeSetUp] public void Load()
        {
            var data = JsonUtility.FromJson<Lexicon>(Resources.Load<TextAsset>("Data/LineBreakWords").text);
            words = data.words; breaker = new LineBreak21(words);
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/P0Config.json")))); cfg.Validate();
        }

        private static float Em(char c) => c >= 0x2E80 ? 1f : c == ' ' ? .3f : .55f;

        /// <summary>Every layout the breaker gives for the text (null results, where the cap cannot be met, are left out).
        /// <paramref name="wordBreaks"/>: also the layouts under a finite line cap that may break inside a lexicon word when
        /// nothing else meets the cap (LineBreak21's second pass); numbers and their units are never broken, even there.</summary>
        private IEnumerable<string[]> Layouts(string text, bool wordBreaks = true)
        {
            float whole = text.Sum(Em);
            for (float width = 2; width <= whole + .5f; width += .25f)
                foreach (int lines in new[] { 2, 3, 4, 6, int.MaxValue })
                    foreach (bool balanced in new[] { false, true })
                    {
                        if (!wordBreaks && !balanced && lines != int.MaxValue) continue;
                        string wrapped = breaker.Wrap(text, width, lines, Em, balanced);
                        if (wrapped != null) yield return wrapped.Split('\n');
                    }
        }

        /// <summary>No line of any layout ends inside <paramref name="piece"/> (the piece is in the text once or more). A lexicon
        /// word is checked in the layouts that keep words whole (<see cref="Layouts"/>).</summary>
        private void NeverSplit(string text, string piece, List<string> errors, bool word = false)
        {
            Assert.That(text, Does.Contain(piece), "the test text holds the piece");
            int layouts = 0;
            foreach (var lines in Layouts(text, !word))
            {
                layouts++;
                if (string.Concat(lines) != text) { errors.Add(text + ": the layout loses text: " + string.Join(" / ", lines)); continue; }
                int at = 0;
                for (int i = 0; i < lines.Length - 1; i++)
                {
                    at += lines[i].Length;
                    for (int start = text.IndexOf(piece, StringComparison.Ordinal); start >= 0; start = text.IndexOf(piece, start + 1, StringComparison.Ordinal))
                        if (at > start && at < start + piece.Length) errors.Add(text + ": \"" + piece + "\" split: " + string.Join(" / ", lines));
                }
            }
            Assert.That(layouts, Is.GreaterThan(0), text + " has layouts");
        }

        [Test] public void W8A_3_TheRedSetsNumberListAndEverySetsTextStayWhole()
        {
            var errors = new List<string>();
            var red = cfg.StartingSet("red").shortText;
            NeverSplit(red, "1、2、4 点", errors); // V1.1.8: the texts have a space between words and numbers
            // The W7d screenshot broke after "1、2、": some layout of two lines must exist that keeps the list.
            Assert.That(Layouts(red).Any(l => l.Length == 2), Is.True);
            foreach (var set in cfg.startingSets)
                foreach (string word in words.Where(w => set.shortText.Contains(w)))
                    NeverSplit(set.shortText, word, errors, true);
            Assert.That(errors.Distinct().Take(20), Is.Empty, string.Join("\n", errors.Distinct().Take(20)));
        }

        [TestCase("提交栏第1、3、5、7格的骰子被封印；牌型倍率减半。", "第1、3、5、7格")]
        [TestCase("提交的1、2、3点骰子，每颗再计1次。", "1、2、3点")]
        [TestCase("红蓝红蓝红会染红第 2、4 颗", "第 2、4 颗")]
        [TestCase("标准骰的 1、4 点红，其余蓝", "1、4 点")]
        public void W8A_3_ANumberListWithAUnitStaysWhole(string text, string piece)
        {
            var errors = new List<string>(); NeverSplit(text, piece, errors);
            Assert.That(errors.Distinct().Take(20), Is.Empty, string.Join("\n", errors.Distinct().Take(20)));
        }

        // V1.1.8: the endless lines as they read now; 止步 and 无尽 left them, and the lexicon keeps only words of the wrapped texts.
        [TestCase("目标越来越高，打不过就结束；这一局仍算通关。", "通关")]
        [TestCase("每 3 关一组，首领的减益轮完一遍才会重复。", "减益")]
        [TestCase("选1张一星卡牌升为钻石卡。唯一卡也可以选。", "钻石")]
        [TestCase("5颗八面骰，点数1～8；商店里的新骰子有一半是八面骰。", "八面骰")] // p1.1.7: 板凳深度 left the texts with its set
        [TestCase("这一面点数+1，六面骰上限6，八面骰上限8。", "六面骰")]
        [TestCase("5颗标准骰，6点都是黄金面。", "标准骰")]
        public void W8A_3_TheNewLexiconWordsStayWhole(string text, string word)
        {
            Assert.That(words, Does.Contain(word), "the lexicon has " + word);
            var errors = new List<string>(); NeverSplit(text, word, errors, true);
            Assert.That(errors.Distinct().Take(20), Is.Empty, string.Join("\n", errors.Distinct().Take(20)));
        }

        [TestCase("下一关：无尽第 4 关，普通关，目标 3.4 亿，过关奖励更多", "3.4 亿")]
        [TestCase("本局最高单手约 1,235 万亿分，再往下一组就是新纪录", "1,235 万亿")]
        [TestCase("这一手打出了约 1,235 亿亿分，远远超过目标", "1,235 亿亿")]
        [TestCase("从 100 万起写单位时，这一格是约 1,235 万分", "1,235 万")]
        [TestCase("没有空格的写法1.4亿也不在数和单位之间断开", "1.4亿")]
        [TestCase("打过的无尽关数：第3组的首领关之后结束", "第3组")]
        public void W8A_3_ALargeNumberStaysWithItsUnit(string text, string piece)
        {
            var errors = new List<string>(); NeverSplit(text, piece, errors);
            Assert.That(errors.Distinct().Take(20), Is.Empty, string.Join("\n", errors.Distinct().Take(20)));
        }

        /// <summary>Lists without a unit after them keep their breaks: the pairs and arrows of the face panels still wrap after a
        /// comma when they must.</summary>
        [TestCase("1 配 6、2 配 5、3 配 4", "6、2 配 5、3")]
        [TestCase("5 点红面 → 随机变成 1、2、3、4、6 之一", "1、2、3、4、6")]
        public void W8A_3_ListsWithoutAUnitStillBreakAfterTheirCommas(string text, string piece)
        {
            int start = text.IndexOf(piece, StringComparison.Ordinal);
            bool found = Layouts(text).Any(lines =>
            {
                int at = 0;
                for (int i = 0; i < lines.Length - 1; i++)
                {
                    at += lines[i].Length;
                    if (at > start && at < start + piece.Length && text[at - 1] == '、') return true;
                }
                return false;
            });
            Assert.That(found, Is.True, text + " can still break after a comma inside " + piece);
        }
    }
}
