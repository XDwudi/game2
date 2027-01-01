using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 N1-C (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md, N1-4, N1-5): the new-run panel of seven sets, and the seed
    /// behind "更多选项". What each cell and the chosen set's column show is checked by CheckNewRun116.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        /// <summary>The seed of the open new-run panel; "更多选项" is pressed first when it is closed.</summary>
        private TMP_InputField SeedField117()
        {
            if (!HasActive("SeedInput")) Click("MoreOptions117");
            return FindActive<TMP_InputField>("SeedInput");
        }

        /// <summary>N1-4: the panel of a new player (six sets closed) and of one who has every set open, with each set chosen.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_N1_TheSevenSetsAreSeenWithTheirDiceTraitAndCost()
        {
            AssertWindow116(); var errors = new List<string>();
            yield return OpenNewRun116(); CheckNewRun116("new player", "std", errors); yield return TraitShot117("newrun-locked");
            WriteRecords116(s => { s.NoteRun(Won116("std", "D1")); s.NoteRun(Won116("red", "D1")); s.NoteRun(Won116("red", "D2")); s.RaiseEndless("red", "D1", 7); });
            yield return OpenNewRun116();
            foreach (var set in app.Config.startingSets)
            {
                if (app.SelectedNewRunSet116 != set.id) { Click("StartingSet_" + set.id); yield return Art073Settle(.4f); }
                CheckNewRun116(set.id, set.id, errors); yield return TraitShot117("newrun-" + set.id);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>N1B B1: with the calibrated card slots every cost fits its cell and the left column, for a new player and with
        /// every set open and cleared (the longest record line). The eight-sided set has the longest cost.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_V117_N1_TheCostsFitWithTheCalibratedSlots()
        {
            AssertWindow116(); var errors = new List<string>();
            yield return OpenNewRun116(); CheckNewRun116("new player", "std", errors); yield return TraitShot117("newrun-cost-locked");
            WriteRecords116(s => { foreach (var set in app.Config.startingSets) s.NoteRun(Won116(set.id, "D1")); });
            yield return OpenNewRun116();
            foreach (var set in app.Config.startingSets)
            {
                if (app.SelectedNewRunSet116 != set.id) { Click("StartingSet_" + set.id); yield return Art073Settle(.4f); }
                CheckNewRun116("cleared, " + set.id, set.id, errors); yield return TraitShot117("newrun-cost-" + set.id);
                if (set.id == "elite") Assert.That(FindActive<TextMeshProUGUI>("StartCost117").text, Is.EqualTo("代价 少 3 个卡牌栏位；永久骰越多，倍率越低")); // T-235
                if (set.id == "elite") Assert.That(FindActive<TextMeshProUGUI>("StartRules").text, Does.EndWith("\n卡牌栏位开局 2 个，最多 4 个 · 提交栏 5 格"), "the rules line keeps the numbers themselves"); // T-219, T-235
                if (set.id == "oct") Assert.That(FindActive<TextMeshProUGUI>("StartCost117").text, Is.EqualTo("代价 少 3 个卡牌栏位；同点更难凑")); // T-235
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>N1-5: no seed on the panel at first; "更多选项" shows and hides it; a seed that is typed stays in sight, through a
        /// change of set as well, and is used; one that is no number is refused in words and starts nothing.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_V117_N1_TheSeedIsBehindMoreOptions()
        {
            string[] row = { "SeedInput", "RandomSeed", "SeedHelp16", "SeedLabel" }; bool Shown() { bool any = row.Any(HasActive); Assert.That(row.All(HasActive), Is.EqualTo(any), "the row is whole or away"); return any; }
            WriteRecords116(s => s.NoteRun(Won116("std", "D1"))); yield return OpenNewRun116();
            Assert.That(Shown(), Is.False); Assert.That(FindActive<TextMeshProUGUI>("Label", "MoreOptions117").text, Is.EqualTo("更多选项"));
            Click("MoreOptions117"); yield return null; Assert.That(Shown(), Is.True); var errors = new List<string>(); CheckNewRun116("open", "std", errors); yield return Art073Settle(.3f); yield return TraitShot117("newrun-more-open");
            Click("MoreOptions117"); yield return null; Assert.That(Shown(), Is.False, "pressed again without a seed it closes");
            // A typed seed: kept, and in sight.
            SeedField117().text = "11717"; Click("MoreOptions117"); yield return null; Assert.That(Shown(), Is.True); Assert.That(SeedField117().text, Is.EqualTo("11717"));
            Click("StartingSet_red"); yield return null; Assert.That(Shown(), Is.True); Assert.That(SeedField117().text, Is.EqualTo("11717"), "another set keeps the seed");
            // No number: the error stands where the sentence was, nothing starts, the words of the seed stay.
            SeedField117().text = "12x"; Click("StartNew"); yield return null;
            Assert.That(InformationText07("SeedError"), Is.EqualTo("种子只能是 0 到 4294967295 的整数。")); Assert.That(HasActive("SeedHelp16"), Is.False); Assert.That(app.Session.State, Is.Null); Assert.That(File.Exists(app.SaveLocation), Is.False);
            SeenLabel116(FindActive<TextMeshProUGUI>("SeedError"), "the error", errors); NoInkOverlap117(NewRunDialog116, "with the error", errors); yield return Art073Settle(.3f); yield return TraitShot117("newrun-seed-error");
            Click("MoreOptions117"); yield return null; Assert.That(HasActive("SeedInput"), Is.True, "a wrong seed is not put out of sight");
            SeedField117().text = "11717"; Click("StartNew"); yield return WaitForIdle(); Assert.That((app.Session.State.seed, app.Session.State.startingSetId), Is.EqualTo((11717u, "red")));
            // With a saved run the notice of what is overwritten stands above the start button, whether the row is open or not.
            Click("Pause"); yield return null; Click("MainMenu"); yield return Art073Settle(.3f); yield return OpenNewRun116(); Assert.That(Shown(), Is.False, "a new dialog starts closed");
            foreach (bool open in new[] { false, true })
            {
                if (open) { Click("MoreOptions117"); yield return null; }
                var notice = FindActive<TextMeshProUGUI>("Overwrite"); Assert.That(notice.text, Is.EqualTo("开始会覆盖第 1 关的存档（" + app.Session.State.gold + " 金币）。关闭可保留"));
                SeenLabel116(notice, "the notice, open " + open, errors); CheckNewRun116("saved run, open " + open, "red", errors);
                Assert.That(ScreenRect115(notice.rectTransform).Overlaps(ScreenRect115((RectTransform)Button("StartNew").transform)), Is.False);
            }
            yield return Art073Settle(.3f); yield return TraitShot117("newrun-saved-run");
            Click("MoreOptions117"); yield return null; Click("StartNew"); yield return WaitForIdle(); Assert.That(app.Session.State.startingSetId, Is.EqualTo("red"), "without a seed the run starts with a random one");
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }
        private T FindActive<T>(string name, string parent) where T : Component => FindActive<RectTransform>(parent).GetComponentsInChildren<T>(false).First(c => c.name == name);
    }
}
