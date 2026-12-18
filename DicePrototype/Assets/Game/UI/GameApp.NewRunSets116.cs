using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // v1.1.6 work package W7d (DEV_PLAN 5, 9.4, Q8, Q9; RULES_DELTA 9.3; M2_NOTES 6): the starting sets on the new-run panel.
    // Six cells (3 x 2): the set's name, whether it is chosen, open or closed, its record (the highest tier open and cleared)
    // or how it opens, its one-line text and the card it starts with. A closed set can be seen and not chosen. Choosing a set
    // shows its dice and their faces in the tray and its own ladder below; the last choice is remembered like the tier.
    // Every state comes from the formal record through NewRunView116; the dice and the rules come from the session.
    public sealed partial class GameApp
    {
        public const string StartingSetPref116 = "DiceCraft.NewRunStartingSet116";
        private string newRunSet116;

        /// <summary>The set the new-run dialog preselects: the remembered one while it is open, else the standard set.</summary>
        public string DefaultNewRunSet116
        {
            get
            {
                string remembered = PlayerPrefs.GetString(StartingSetPref116, GameConfig.StandardSetId);
                return Config.IsStartingSet(remembered) && !string.IsNullOrEmpty(remembered) && FormalRecords111.IsStartingSetUnlocked(remembered) ? remembered : GameConfig.StandardSetId;
            }
        }
        public string SelectedNewRunSet116 => newRunSet116 ?? DefaultNewRunSet116;

        /// <summary>Remembers the set a new run started with (RULES_DELTA 9.3-d). Practice never calls this.</summary>
        private static void RememberNewRunSet116(string setId)
        {
            PlayerPrefs.SetString(StartingSetPref116, setId); PlayerPrefs.Save();
        }

        /// <summary>The height of a set cell: the name line, the record, two lines of text and the start card at the readable size.</summary>
        private static float StartingSetCellHeight116 => Mathf.Ceil(12 + 38 + 4 * Line11(UiKit.ReadableSize114(17, LabelEm115)));

        /// <summary>The label and the six set cells from (x, y) across the given width; returns the bottom of the grid.</summary>
        private float DrawStartingSets116(RectTransform dialog, float x, float y, float width, string selectedSetId)
        {
            var label = UiKit.Text(dialog, "StartingSetLabel116", "骰组 · 先选骰组，再选难度", x, y, width, 36, 20, UiKit.Ink, TextAlignmentOptions.MidlineLeft); label.fontStyle = FontStyles.Bold;
            var sets = NewRunView116.Sets(Config, FormalRecords111, selectedSetId);
            const int columns = 3; const float gap = 12;
            float cellW = (width - (columns - 1) * NewRunSetGap116) / columns, cellH = StartingSetCellHeight116, top = y + 44;
            for (int i = 0; i < sets.Length; i++)
                StartingSetCell116(dialog, sets[i], x + (i % columns) * (cellW + NewRunSetGap116), top + (i / columns) * (cellH + gap), cellW, cellH);
            int rows = (sets.Length + columns - 1) / columns;
            return top + rows * cellH + (rows - 1) * gap;
        }

        private void StartingSetCell116(RectTransform dialog, NewRunView116.SetView v, float x, float y, float w, float h)
        {
            const float inset = 14, nameH = 38;
            bool selected = v.state == NewRunView116.SelectedMark;
            Color fill = selected ? Color.Lerp(UiKit.Paper, UiKit.Gold, .45f) : v.unlocked ? Color.Lerp(UiKit.Paper, UiKit.Ink, .12f) : Color.Lerp(UiKit.Paper, UiKit.Ink, .30f);
            RectTransform cell; Image face;
            if (v.unlocked)
            {
                var button = UiKit.FlatButton(dialog, "StartingSet_" + v.id, "", x, y, w, h, () => ChooseNewRunSet116(v.id), true, selected);
                cell = (RectTransform)button.transform; face = (Image)button.targetGraphic;
                face.sprite = UiKit.Template("ui_frame_block"); face.color = fill;
                var empty = button.transform.Find("Label"); if (empty != null) empty.gameObject.SetActive(false);
            }
            else
            {
                cell = Surface11(dialog, "StartingSet_" + v.id, x, y, w, h, "ui_frame_block", fill);
                face = cell.GetComponent<Image>();
            }
            // A closed set reads muted, but every label still meets 4.5:1 (as the locked tiers).
            Color ink = v.unlocked ? LabelOn11(face) : CueOn11(face, Color.Lerp(LabelOn11(face), fill, .35f));
            float small = UiKit.ReadableSize114(17, LabelEm115), line = Line11(small), inner = w - 2 * inset;
            var name = NoWrap11(UiKit.Text(cell, "SetName", v.name, inset, 4, inner - 130, nameH, 24, ink, TextAlignmentOptions.MidlineLeft));
            name.fontStyle = FontStyles.Bold;
            var state = NoWrap11(UiKit.Text(cell, "SetState", v.state, w - inset - 130, 4, 130, nameH, small, ink, TextAlignmentOptions.MidlineRight));
            state.enableAutoSizing = true; state.fontSizeMin = UiKit.ReadableSize114(14, LabelEm115); state.fontSizeMax = small;
            float ty = 4 + nameH;
            NoWrap11(UiKit.Text(cell, "SetRecord", v.record, inset, ty, inner, line, small, ink, TextAlignmentOptions.MidlineLeft)); ty += line;
            var text = UiKit.Text(cell, "SetText", v.text, inset, ty, inner, 2 * line, small, ink, TextAlignmentOptions.TopLeft);
            text.text = WrapParagraph21(text, v.text, inner); ty += 2 * line;
            if (v.startCards.Length > 0) NoWrap11(UiKit.Text(cell, "SetCards", v.startCards, inset, ty, inner, line, small, ink, TextAlignmentOptions.MidlineLeft));
            if (!v.unlocked) foreach (var graphic in cell.GetComponentsInChildren<Graphic>(true)) graphic.raycastTarget = false;
        }

        /// <summary>Chooses an open set: the dialog shows its dice and ladder; a tier that is not open in it falls back.</summary>
        private void ChooseNewRunSet116(string setId)
        {
            if (!FormalRecords111.IsStartingSetUnlocked(setId)) return;
            newRunSet116 = setId;
            if (!DifficultyUnlocked116(setId, SelectedNewRunDifficulty115)) newRunDifficulty115 = RememberedDifficultyIn116(setId);
            OpenNewRunPanel07();
        }
    }
}
