using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DiceCraft.Core.Tests
{
    /// <summary>
    /// v1.1.7 R1: writes a submission in one line for the rules tests of docs/specs/v117/RULES_DELTA.md 2 and 3. A die is
    /// "E7b": the eight-sided standard die (E) or the six-sided one (F), lying on its side 7, with that side painted blue
    /// (b) or red (r). After it: "*" every side has the colour of the side that is up, "=" every side has its pip, "$" the
    /// side that is up is gold, "!" the die is glass. A card is "C83", with ":2" for its diamond. Nothing here scores.
    /// </summary>
    internal static class V117Hand
    {
        public static GameConfig ReadConfig()
        {
            string json = File.ReadAllText(Path.Combine(Application.dataPath, "Game", "Data", "P0Config.json")); GameConfig.ValidateJson(json);
            var cfg = JsonUtility.FromJson<GameConfig>(GameConfig.PrepareJsonForUnity(json)); cfg.Validate(); return cfg;
        }
        private static string[] Words(string text) => (text ?? "").Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
        public static FaceState[] Standard(GameConfig cfg, char prefix) => DiceFactory.StandardFaces(cfg.DieKind(prefix == 'E' ? "d8" : "d6"));

        public static SubmissionDie Die(GameConfig cfg, string spec, string id)
        {
            var faces = Standard(cfg, spec[0]); var up = faces.Single(f => f.faceId == spec[0] + "0" + spec[1]); up.baseColor = spec[2] == 'r' ? "red" : "blue"; string marks = spec.Substring(3);
            if (marks.Contains("*")) foreach (var f in faces) f.baseColor = up.baseColor;
            if (marks.Contains("=")) foreach (var f in faces) f.permanentPip = up.permanentPip;
            if (marks.Contains("$")) up.isGold = true;
            return new SubmissionDie { dieId = id, faceId = up.faceId, currentPip = up.permanentPip, currentColor = up.baseColor, isGold = up.isGold, isGlass = marks.Contains("!"), lifetime = "permanent",
                permanentSixFaceSum = faces.Sum(f => f.permanentPip), permanentFacesCopy = faces };
        }
        public static ControllerInstance[] Cards(string cards) => Words(cards).Select((c, i) => new ControllerInstance { definitionId = c.Split(':')[0], star = c.Contains(":") ? 2 : 1, instanceId = "c" + (i + 1), acquiredSerial = i + 1, enchantmentId = "none" }).ToArray();
        public static TraitState Trait(string id, long growth = 0) { if (id == null) return null; var trait = new TraitState { definitionId = id }; trait.state.growth = growth; return trait; }

        /// <summary>The frozen submission: no rolls left, every level 0, the second submission of a stage, five card slots, eight
        /// permanent dice (so every hand type is open), a bar as wide as the hand (at least five).</summary>
        public static SubmissionSnapshot Snapshot(GameConfig cfg, string dice, string cards = "", string pool = "", string boss = null, TraitState trait = null)
        {
            var submitted = Words(dice).Select((d, i) => Die(cfg, d, "D" + (i + 1))).ToArray();
            return new SubmissionSnapshot
            {
                configVersion = cfg.configVersion, dice = submitted, capacity = Math.Max(cfg.initialSubmitCapacity, submitted.Length), permanentDiceCount = 8, ordinaryControllerSlots = 5,
                submissionOrdinalBefore = 1, submissionsRemainingBefore = 2, modifierId = boss, stageKind = boss == null ? "normal" : "boss", equippedControllers = Cards(cards), trait = trait,
                poolDice = Words(pool).Select((d, i) => { var x = Die(cfg, d, "P" + (i + 1)); return new PoolDie { dieId = x.dieId, faceId = x.faceId, currentPip = x.currentPip, currentColor = x.currentColor }; }).ToArray()
            };
        }
    }
}
