using System;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.5 (docs/specs/v115/RULES_DELTA.md 8, UPDATE_PLAN 5.5): the difficulty choice of a new run. Five option cards
    // under the new-run dialog: name, state (cleared / open / locked behind the tier before), one line of description and
    // the stage-24 target. A locked tier is greyed and takes no click. The last choice is remembered in the player
    // preferences; a new player starts at the first tier. The unlock record lives in FormalRecordStore.
    // v1.1.6 (W7d, DEV_PLAN Q8; RULES_DELTA 9.3-b): the five cards are the chosen starting set's own ladder (NewRunView116
    // reads every state from the formal record) and each card adds the set's farthest endless run at that tier.
    public sealed partial class GameApp
    {
        public const string DifficultyPref115 = "DiceCraft.NewRunDifficulty115";
        private string newRunDifficulty115;
        private const float DifficultyGap115 = 16;
        /// <summary>The smallest physical em (pixels) of a card's small labels, above the 13 px floor of SC-05 and RES02.</summary>
        private const float LabelEm115 = 14;

        /// <summary>Whether a tier of the standard set can be chosen now (tier 1 always; tier n once tier n - 1 is cleared).</summary>
        public bool DifficultyUnlocked115(string difficultyId) => FormalRecords111.IsDifficultyUnlocked(FormalRecordStore.DifficultyTier(difficultyId));
        /// <summary>v1.1.6 (RULES_DELTA 9.3-a, 9.3-b): whether a tier of a starting set can be chosen now (the record says).</summary>
        public bool DifficultyUnlocked116(string setId, string difficultyId) => FormalRecords111.IsDifficultyUnlocked(setId, FormalRecordStore.DifficultyTier(difficultyId));
        /// <summary>The standard set's highest cleared tier.</summary>
        public int HighestDifficultyCleared115 => FormalRecords111.HighestDifficultyCleared;
        /// <summary>The tier the new-run dialog preselects: the remembered one while it is still open in the preselected set, else the first.</summary>
        public string DefaultNewRunDifficulty115 => RememberedDifficultyIn116(DefaultNewRunSet116);
        public string SelectedNewRunDifficulty115 => newRunDifficulty115 ?? DefaultNewRunDifficulty115;
        private string RememberedDifficultyIn116(string setId)
        {
            string remembered = PlayerPrefs.GetString(DifficultyPref115, GameConfig.DefaultDifficultyId);
            return Config.difficulties.Any(d => d.id == remembered) && DifficultyUnlocked116(setId, remembered) ? remembered : GameConfig.DefaultDifficultyId;
        }

        /// <summary>The label and the five option cards of the chosen set's ladder, laid out across the dialog from (x, y).</summary>
        private void DrawDifficultyRow115(RectTransform dialog, float x, float y)
        {
            // UiKit pools elements by name under their parent: a redraw rents the same row and its cards again.
            string setId = SelectedNewRunSet116;
            var ladder = NewRunView116.Ladder(Config, FormalRecords111, setId);
            float width = NewRunPanelW116 - 2 * x, cardW = (width - (ladder.Length - 1) * DifficultyGap115) / ladder.Length, cardH = DifficultyCardHeight116;
            var row = UiKit.Rect(dialog, "DifficultyRow115", x, y, width, 40 + cardH);
            var label = UiKit.Text(row, "DifficultyLabel", "难度 · " + Config.StartingSet(setId).displayName + "的阶梯", 0, 0, 800, 36, 20, UiKit.Ink, TextAlignmentOptions.MidlineLeft); label.fontStyle = FontStyles.Bold;
            string selected = SelectedNewRunDifficulty115;
            for (int i = 0; i < ladder.Length; i++)
                DifficultyOption115(row, ladder[i], i * (cardW + DifficultyGap115), 40, cardW, cardH, selected, dialog, x, y);
        }

        /// <summary>A card's height: title, two lines of description, the final target and the endless record at the readable sizes.</summary>
        private static float DifficultyCardHeight116
        {
            get
            {
                float small = UiKit.ReadableSize114(17, LabelEm115), target = UiKit.ReadableSize114(18, LabelEm115);
                return Mathf.Ceil(44 + 2 * Line11(small) + 2 * TargetLine116(target) + 12);
            }
        }

        /// <summary>The box of a final-target or endless line: the line height of its size, at least 36 units (the 34-unit box of V1.1.5 plus room).</summary>
        private static float TargetLine116(float size) => Mathf.Max(36, Line11(size) + 2);

        private void DifficultyOption115(RectTransform row, NewRunView116.TierView v, float x, float y, float w, float h, string selectedId, RectTransform dialog, float rowX, float rowY)
        {
            const float inset = 14, titleH = 38;
            bool unlocked = v.unlocked, selected = unlocked && v.id == selectedId;
            Color fill = selected ? Color.Lerp(UiKit.Paper, UiKit.Gold, .45f) : unlocked ? Color.Lerp(UiKit.Paper, UiKit.Ink, .12f) : Color.Lerp(UiKit.Paper, UiKit.Ink, .30f);
            RectTransform card; Image face;
            if (unlocked)
            {
                var button = UiKit.FlatButton(row, "Difficulty_" + v.id, "", x, y, w, h, () =>
                {
                    newRunDifficulty115 = v.id; DrawDifficultyRow115(dialog, rowX, rowY);
                }, true, selected);
                card = (RectTransform)button.transform; face = (Image)button.targetGraphic;
                face.sprite = UiKit.Template("ui_frame_block"); face.color = fill;
                var empty = button.transform.Find("Label"); if (empty != null) empty.gameObject.SetActive(false);
            }
            else
            {
                card = Surface11(row, "Difficulty_" + v.id, x, y, w, h, "ui_frame_block", fill);
                face = card.GetComponent<Image>();
            }
            // A locked tier reads muted, but every label still meets 4.5:1 (CueOn11 moves the muted ink just far enough).
            Color ink = unlocked ? LabelOn11(face) : CueOn11(face, Color.Lerp(LabelOn11(face), fill, .35f));
            var title = NoWrap11(UiKit.Text(card, "DifficultyName", v.name, inset, 4, 110, titleH, 24, ink, TextAlignmentOptions.MidlineLeft));
            title.fontStyle = FontStyles.Bold;
            // W9C: in small windows the 17 / 18-unit labels drew an 11.3 / 12 px em (1280x720), below the 13 px floor of
            // SC-05 and RES02. They keep their sizes at 1920x1080 and grow to a 14 px em where the canvas shrinks (21 units
            // at 1280x720).
            float small = UiKit.ReadableSize114(17, LabelEm115), targetSize = UiKit.ReadableSize114(18, LabelEm115);
            string state = selected ? NewRunView116.SelectedMark : v.state;
            var status = NoWrap11(UiKit.Text(card, "DifficultyState", state, w - inset - 180, 4, 180, titleH, small, ink, TextAlignmentOptions.MidlineRight));
            status.enableAutoSizing = true; status.fontSizeMin = UiKit.ReadableSize114(14, LabelEm115); status.fontSizeMax = small;
            var description = UiKit.Text(card, "DifficultyText", v.text, inset, titleH + 6, w - 2 * inset, 2 * Line11(small), small, ink, TextAlignmentOptions.TopLeft);
            // CP1 (2026-12-07): the signed descriptions break between whole words (Data/LineBreakWords), the way the
            // card texts do, instead of wherever TMP runs out of room ("构/筑", "新/卡" in the CP1 screenshots).
            description.text = WrapParagraph21(description, v.text, w - 2 * inset);
            // v1.1.6 (W7d, Q12): the final target through PlayerNumberFormat ("18 亿"; was every digit, and at 1280x720 the
            // fifth tier's "1,800,000,000" left its box).
            float line = TargetLine116(targetSize);
            NoWrap11(UiKit.Text(card, "DifficultyFinal", v.finalTarget, inset, h - 2 * line - 6, w - 2 * inset, line, targetSize, ink, TextAlignmentOptions.MidlineLeft));
            NoWrap11(UiKit.Text(card, "DifficultyEndless116", v.endlessText, inset, h - line - 6, w - 2 * inset, line, targetSize, ink, TextAlignmentOptions.MidlineLeft));
            if (!unlocked) foreach (var graphic in card.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        /// <summary>Remembers the tier a new run started with, so the next dialog preselects it.</summary>
        private static void RememberNewRunDifficulty115(string difficultyId)
        {
            PlayerPrefs.SetString(DifficultyPref115, difficultyId); PlayerPrefs.Save();
        }

        /// <summary>" · 一档" after a target label in the stage preview; empty in practice or without a run.</summary>
        private string DifficultyTag115 => tutorial || RunDifficultyName115(ViewState) == "" ? "" : " · " + RunDifficultyName115(ViewState);
        private string unlockRun115, unlockSet116; private int unlockTier115; private bool unlockSets116;
        /// <summary>" · 已解锁 二档" on the result page of the run whose clear opened that tier (none after the last tier).
        /// v1.1.6 (W7d): the tier of the run's own starting set (" · 已解锁 赤红骰组 二档"), and " · 其余骰组已开放" after
        /// the standard set's first clear (RULES_DELTA 9.3-a).</summary>
        private string UnlockNotice115(RunState state)
            // v1.1.6 (W7a): also on the page of that run once it stopped in endless mode (it is a clear of its tier).
            => state != null && (state.phase == "RunWon" || state.phase == GameSession.EndlessEndedPhase) && state.runId == unlockRun115 && unlockTier115 >= 1
                ? NewRunView116.UnlockNotice(Config, unlockSet116, unlockTier115, unlockSets116) : "";
        /// <summary>The display name of the run's difficulty ("一档"), or empty without a run.</summary>
        public string RunDifficultyName115(RunState state)
            => state == null || string.IsNullOrEmpty(state.difficultyId) ? "" : Config.difficulties.FirstOrDefault(d => d.id == state.difficultyId)?.displayName ?? "";
    }
}
