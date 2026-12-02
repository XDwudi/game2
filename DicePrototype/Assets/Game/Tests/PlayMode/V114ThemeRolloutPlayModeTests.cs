using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        private static string ReviewTheme114
        {
            get
            {
                string theme=Environment.GetEnvironmentVariable("V114_REVIEW_THEME");
                if (string.IsNullOrEmpty(theme)) return GameTheme.DefaultId;
                Assert.That(ThemeRegistry.Find(theme), Is.Not.Null, "V114_REVIEW_THEME must name an installed theme.");
                return theme;
            }
        }

        private static readonly string ThemeRun114 = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ");
        private static string ReviewHead114()
        {
            string envHead=Environment.GetEnvironmentVariable("V114_REVIEW_SOURCE");
            string local=IdentityHead20X();
            if (string.IsNullOrEmpty(envHead)) return local;
            Assert.That(envHead, Does.Match("^[0-9a-f]{40}$"));
            if (System.Text.RegularExpressions.Regex.IsMatch(local??"", "^[0-9a-f]{40}$"))
                Assert.That(envHead, Is.EqualTo(local), "The checkout changed during capture.");
            return envHead;
        }

        private static string ReviewFolder114(string path)
        {
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("V114_REVIEW_THEME"))) return path;
            string root=Environment.GetEnvironmentVariable("V114_THEME_EVIDENCE");
            if (string.IsNullOrEmpty(root)) root=Path.Combine(Application.dataPath,"../../artifacts/cache/v114/theme-rollout/captures");
            string source=ReviewHead114();
            Assert.That(source, Does.Match("^[0-9a-f]{40}$"), "Provide the exact checkout HEAD when using a linked worktree.");
            return Path.Combine(Path.GetFullPath(root), source, ReviewTheme114, ThemeRun114, Path.GetFileName(path));
        }
    }
}
