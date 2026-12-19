#if UNITY_EDITOR
using System.IO;
using DiceCraft.Verification;
using NUnit.Framework;
using UnityEngine;

namespace DiceCraft.Tests
{
    public sealed class V116ReleaseTraceTests : SessionTestSupport
    {
        [TestCase("D1_std_5000_main", "RunWon", 24, 322)]
        [TestCase("D3_std_5000_main", "RunWon", 24, 435)]
        [TestCase("D1_std_5347_endless", "EndlessEnded", 27, 519)]
        [TestCase("D1_red_5000_through-three", "StagePreview", 4, 34)]
        [TestCase("D1_blue_5000_through-three", "StagePreview", 4, 39)]
        [TestCase("D1_ladder_5000_through-three", "StagePreview", 4, 31)]
        [TestCase("D1_elite_5000_through-three", "StagePreview", 4, 56)]
        [TestCase("D1_crowd_5000_through-three", "StagePreview", 4, 33)]
        public void ReleaseCommandsMatchEveryCoreHash(string key, string phase, int stage, int count)
        {
            var path = Path.Combine(Application.dataPath, "..", "..", "evidence", "v116", "balance", "w9_" + key + ".json");
            Assert.That(Art073CaptureTour.VerifyCoreTrace116(cfg, File.ReadAllText(path), phase, stage), Is.EqualTo(count));
        }
    }
}
#endif
