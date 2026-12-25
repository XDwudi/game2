using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using DiceCraft.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 S2 (docs/specs/v117/briefs/S2_FIXES.md): what the fixes state in data, sources and build settings.
    /// The screens are checked by V117FixesPlayModeTests, the texts of the generator by tests/test_v117_config.py.</summary>
    public sealed class V117FixesTests
    {
        /// <summary>V072DevBuild.DebugAccessSymbol: the local look-at builds define it.</summary>
        private const string DebugAccessSymbol = "DICE_DEBUG_ACCESS";
        private GameConfig cfg;

        [SetUp]
        public void Load()
        {
            cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(File.ReadAllText("Assets/Game/Data/P0Config.json")));
            cfg.Validate();
        }

        [Test]
        public void S2_F3_RedGroupTitlesFollowTheExaminationRanks()
        {
            var titles = cfg.redRewards.ToDictionary(r => r.count);
            Assert.That(titles[3].title, Is.EqualTo("探花"));
            Assert.That(titles[4].title, Is.EqualTo("榜眼"));
            Assert.That(titles[5].title, Is.EqualTo("状元"));
            // The factors are those of p1.1.6: the third, the second, the first of the examination pay ×2, ×3, ×4.5.
            CollectionAssert.AreEqual(new[] { 200, 300, 450 }, new[] { 3, 4, 5 }.Select(count => titles[count].factor100));
        }

        /// <summary>F4: a card is counted in 张 and an item in 件, in the sentences written in the interface's own sources too.</summary>
        [Test]
        public void S2_F4_InterfaceStringsCountCardsAndItemsInTheirOwnWords()
        {
            var wrong = new Regex("[0-9一二两三四五几每这那该]\\s*(个|张)[^“”，。；、：]{0,4}道具(?!栏|位)|[0-9一二两三四五几每这那该]\\s*(个|件)[^“”，。；、：]{0,4}卡牌(?!栏|位)|每件(?!道具)");
            var found = Directory.GetFiles("Assets/Game/UI", "*.cs").Concat(Directory.GetFiles("Assets/Game/Runtime", "*.cs", SearchOption.AllDirectories))
                .SelectMany(path => File.ReadAllLines(path).Select((line, i) => (path, line, i)))
                .Where(x => !x.line.TrimStart().StartsWith("//", StringComparison.Ordinal))
                .SelectMany(x => Regex.Matches(x.line.Split(new[] { " // " }, StringSplitOptions.None)[0], "\"[^\"]*\"").Cast<Match>().Where(m => wrong.IsMatch(m.Value)).Select(m => Path.GetFileName(x.path) + ":" + (x.i + 1) + " " + m.Value))
                .ToArray();
            Assert.That(found, Is.Empty, string.Join("\n", found));
        }

        // ------------------------------------------------------------------ F6
        /// <summary>The packages for players are built from these two profiles by PrototypeBuild.BuildActiveProfile: neither is a
        /// Development build, and neither (nor the project) defines the symbol that builds the debug entrance in.</summary>
        [Test]
        public void S2_F6_ReleaseProfilesAreNotDevelopmentBuildsAndDefineNoDebugAccess()
        {
            foreach (string name in new[] { "Windows_x64", "macOS_Universal" })
            {
                string path = "Assets/Settings/BuildProfiles/" + name + ".asset";
                var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(path);
                Assert.That(profile, Is.Not.Null, path);
                string yaml = File.ReadAllText(path);
                Assert.That(Regex.Matches(yaml, "m_Development: \\d").Cast<Match>().Select(m => m.Value).ToArray(), Is.EqualTo(new[] { "m_Development: 0" }), path);
                Assert.That(yaml, Does.Contain("m_AllowDebugging: 0").And.Contain("m_ConnectProfiler: 0"), path);
                Assert.That(profile.scriptingDefines, Is.Empty, path);
            }
            string project = File.ReadAllText("ProjectSettings/ProjectSettings.asset");
            Assert.That(project, Does.Not.Contain(DebugAccessSymbol));
            string release = File.ReadAllText("Assets/Game/Editor/PrototypeBuild.cs");
            Assert.That(release, Does.Not.Contain("BuildOptions.Development").And.Not.Contain(DebugAccessSymbol).And.Not.Contain("extraScriptingDefines"));
        }

        [Test]
        public void S2_F6_TheDebugEntranceHasOneSwitchThatIsOffByDefault()
        {
            string code = File.ReadAllText("Assets/Game/Runtime/DebugAccess117.cs").Replace("\r\n", "\n");
            var on = Regex.Match(code, "#if (?<when>[^\n]+)\n[^\n]*BuiltIn = true;\n#else\n[^\n]*BuiltIn = false;\n#endif");
            Assert.That(on.Success, Is.True, "Off unless the build asks for it.");
            Assert.That(on.Groups["when"].Value, Is.EqualTo("UNITY_EDITOR || DEVELOPMENT_BUILD || " + DebugAccessSymbol));
            // Every way in asks that switch: the row, the keys, the unlocking.
            string text = File.ReadAllText("Assets/Game/UI/GameApp.Text11.cs"), debug = File.ReadAllText("Assets/Game/UI/GameApp.Debug.cs"), modals = File.ReadAllText("Assets/Game/UI/GameApp.Modals.cs");
            foreach (var (source, member) in new[] { (text, "public void RevealDebugAccess11()"), (text, "private bool DebugAccessVisible11"), (text, "private bool DebugRevealChord11("), (debug, "public bool UnlockDebug(") })
            {
                int at = source.IndexOf(member, StringComparison.Ordinal);
                Assert.That(at, Is.GreaterThanOrEqualTo(0), member);
                Assert.That(source.Substring(at, Math.Min(260, source.Length - at)), Does.Contain("DebugAccess117.Available"), member);
            }
            Assert.That(modals, Does.Contain("if(DebugAccess117.Available)DebugAccess(p);"));
        }

        // ------------------------------------------------------------------ F9
        /// <summary>A line that starts with a full-width bracket looks indented: the shelf's own words never break there, and where
        /// the configured sentence would, the shelf has such words.</summary>
        [Test]
        public void S2_F9_ShelfWordsDoNotStartALineWithABracket()
        {
            foreach (var pair in GameApp.ShelfWords117) Assert.That(pair.Value, Does.Not.Contain("\n（"), pair.Key);
        }
    }
}
