using System;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.5 (docs/specs/v115/RULES_DELTA.md 8, UPDATE_PLAN 5.5): the difficulty choice of a new run. Five option cards
    // under the new-run dialog: name, state (cleared / open / locked behind the tier before), one line of description and
    // the stage-24 target. A locked tier is greyed and takes no click. The last choice is remembered in the player
    // preferences; a new player starts at the first tier. The unlock record lives in FormalRecordStore.
    public sealed partial class GameApp
    {
        public const string DifficultyPref115 = "DiceCraft.NewRunDifficulty115";
        private string newRunDifficulty115;
        private const float DifficultyCardW115 = 240, DifficultyCardH115 = 172, DifficultyGap115 = 14;
        /// <summary>The smallest physical em (pixels) of a card's small labels, above the 13 px floor of SC-05 and RES02.</summary>
        private const float LabelEm115 = 14;

        /// <summary>Whether a tier can be chosen now (tier 1 always; tier n once tier n - 1 is cleared).</summary>
        public bool DifficultyUnlocked115(string difficultyId) => FormalRecords111.IsDifficultyUnlocked(FormalRecordStore.DifficultyTier(difficultyId));
        public int HighestDifficultyCleared115 => FormalRecords111.HighestDifficultyCleared;
        /// <summary>The tier the new-run dialog preselects: the remembered one while it is still open, else the first.</summary>
        public string DefaultNewRunDifficulty115
        {
            get
            {
                string remembered = PlayerPrefs.GetString(DifficultyPref115, GameConfig.DefaultDifficultyId);
                return Config.difficulties.Any(d => d.id == remembered) && DifficultyUnlocked115(remembered) ? remembered : GameConfig.DefaultDifficultyId;
            }
        }
        public string SelectedNewRunDifficulty115 => newRunDifficulty115 ?? DefaultNewRunDifficulty115;

        private string DifficultyState115(DifficultyDefinition d)
        {
            int tier = FormalRecordStore.DifficultyTier(d.id);
            if (tier <= HighestDifficultyCleared115) return "已通关";
            if (DifficultyUnlocked115(d.id)) return "可选";
            var previous = Config.difficulties.FirstOrDefault(x => FormalRecordStore.DifficultyTier(x.id) == tier - 1);
            return "通关" + (previous?.displayName ?? "上一档") + "后解锁";
        }

        /// <summary>The label and the five option cards, laid out across the dialog from (x, y).</summary>
        private void DrawDifficultyRow115(RectTransform dialog, float x, float y)
        {
            // UiKit pools elements by name under their parent: a redraw rents the same row and its cards again.
            float width = Config.difficulties.Length * DifficultyCardW115 + (Config.difficulties.Length - 1) * DifficultyGap115;
            var row = UiKit.Rect(dialog, "DifficultyRow115", x, y, width, 40 + DifficultyCardH115);
            var label = UiKit.Text(row, "DifficultyLabel", "难度", 0, 0, 400, 36, 20, UiKit.Ink, TextAlignmentOptions.MidlineLeft); label.fontStyle = FontStyles.Bold;
            string selected = SelectedNewRunDifficulty115;
            for (int i = 0; i < Config.difficulties.Length; i++)
                DifficultyOption115(row, Config.difficulties[i], i * (DifficultyCardW115 + DifficultyGap115), 40, selected, dialog, x, y);
        }

        private void DifficultyOption115(RectTransform row, DifficultyDefinition d, float x, float y, string selectedId, RectTransform dialog, float rowX, float rowY)
        {
            const float inset = 14, w = DifficultyCardW115, h = DifficultyCardH115, titleH = 38;
            bool unlocked = DifficultyUnlocked115(d.id), selected = unlocked && d.id == selectedId;
            Color fill = selected ? Color.Lerp(UiKit.Paper, UiKit.Gold, .45f) : unlocked ? Color.Lerp(UiKit.Paper, UiKit.Ink, .12f) : Color.Lerp(UiKit.Paper, UiKit.Ink, .30f);
            RectTransform card; Image face;
            if (unlocked)
            {
                var button = UiKit.FlatButton(row, "Difficulty_" + d.id, "", x, y, w, h, () =>
                {
                    newRunDifficulty115 = d.id; DrawDifficultyRow115(dialog, rowX, rowY);
                }, true, selected);
                card = (RectTransform)button.transform; face = (Image)button.targetGraphic;
                face.sprite = UiKit.Template("ui_frame_block"); face.color = fill;
                var empty = button.transform.Find("Label"); if (empty != null) empty.gameObject.SetActive(false);
            }
            else
            {
                card = Surface11(row, "Difficulty_" + d.id, x, y, w, h, "ui_frame_block", fill);
                face = card.GetComponent<Image>();
            }
            // A locked tier reads muted, but every label still meets 4.5:1 (CueOn11 moves the muted ink just far enough).
            Color ink = unlocked ? LabelOn11(face) : CueOn11(face, Color.Lerp(LabelOn11(face), fill, .35f));
            var title = NoWrap11(UiKit.Text(card, "DifficultyName", d.displayName, inset, 4, 110, titleH, 24, ink, TextAlignmentOptions.MidlineLeft));
            title.fontStyle = FontStyles.Bold;
            // W9C: in small windows the 17 / 18-unit labels drew an 11.3 / 12 px em (1280x720), below the 13 px floor of
            // SC-05 and RES02. They keep their sizes at 1920x1080 and grow to a 14 px em where the canvas shrinks (21 units
            // at 1280x720, where the longest state and the 4.6-hundred-million final target still fit their boxes).
            float small = UiKit.ReadableSize114(17, LabelEm115), targetSize = UiKit.ReadableSize114(18, LabelEm115);
            string state = selected ? "✓ 已选择" : DifficultyState115(d);
            var status = NoWrap11(UiKit.Text(card, "DifficultyState", state, w - inset - 150, 4, 150, titleH, small, ink, TextAlignmentOptions.MidlineRight));
            status.enableAutoSizing = true; status.fontSizeMin = UiKit.ReadableSize114(14, LabelEm115); status.fontSizeMax = small;
            var description = UiKit.Text(card, "DifficultyText", d.shortText, inset, titleH + 6, w - 2 * inset, 70, small, ink, TextAlignmentOptions.TopLeft);
            // CP1 (2026-12-07): the signed descriptions break between whole words (Data/LineBreakWords), the way the
            // card texts do, instead of wherever TMP runs out of room ("构/筑", "新/卡" in the CP1 screenshots).
            description.text = WrapParagraph21(description, d.shortText, w - 2 * inset);
            string finalTarget = d.normalTargets[d.normalTargets.Length - 1];
            NoWrap11(UiKit.Text(card, "DifficultyFinal", "终关目标 " + CompactScore(finalTarget), inset, h - 42, w - 2 * inset, 34, targetSize, ink, TextAlignmentOptions.MidlineLeft));
            if (!unlocked) foreach (var graphic in card.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        /// <summary>Remembers the tier a new run started with, so the next dialog preselects it.</summary>
        private static void RememberNewRunDifficulty115(string difficultyId)
        {
            PlayerPrefs.SetString(DifficultyPref115, difficultyId); PlayerPrefs.Save();
        }

        /// <summary>" · 一档" after a target label in the stage preview; empty in practice or without a run.</summary>
        private string DifficultyTag115 => tutorial || RunDifficultyName115(ViewState) == "" ? "" : " · " + RunDifficultyName115(ViewState);
        private string unlockRun115; private int unlockTier115;
        /// <summary>" · 已解锁 二档" on the result page of the run whose clear opened that tier (none after the last tier).</summary>
        private string UnlockNotice115(RunState state)
            // v1.1.6 (W7a): also on the page of that run once it stopped in endless mode (it is a clear of its tier).
            => state != null && (state.phase == "RunWon" || state.phase == GameSession.EndlessEndedPhase) && state.runId == unlockRun115 && unlockTier115 >= 2 && unlockTier115 <= Config.difficulties.Length
                ? " · 已解锁 " + Config.difficulties[unlockTier115 - 1].displayName : "";
        /// <summary>The display name of the run's difficulty ("一档"), or empty without a run.</summary>
        public string RunDifficultyName115(RunState state)
            => state == null || string.IsNullOrEmpty(state.difficultyId) ? "" : Config.difficulties.FirstOrDefault(d => d.id == state.difficultyId)?.displayName ?? "";
    }
}
