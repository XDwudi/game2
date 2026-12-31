using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // v1.1.6 work package W7d (DEV_PLAN 5, 9.4, Q8, Q9; RULES_DELTA 9.3; M2_NOTES 6): the starting sets on the new-run panel.
    // V1.1.7 N1-C: seven cells (4 + 3): the set's name and whether it is chosen, open or closed, its dice by their most telling
    // faces, its trait, its cost, and its record (the highest tier open and cleared) or how it opens. A closed set can be seen
    // and not chosen; the chosen one's text (the configuration's shortText) stands beside its name at the left. Choosing a set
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

        /// <summary>The label and the seven set cells from (x, y) across the given width, down to the ladder's rule.</summary>
        private void DrawStartingSets116(RectTransform dialog, float x, float y, float width, string selectedSetId)
        {
            var label = UiKit.Text(dialog, "StartingSetLabel116", "骰组 · 先选骰组，再选难度", x, y, width, 34, 20, UiKit.Ink, TextAlignmentOptions.MidlineLeft); label.fontStyle = FontStyles.Bold;
            // V1.2 (RULES_DELTA v12 6-b): what the shop does for a set, once over all of them, to the right of the label.
            string shop = NewRunView116.ShopFocusText(Config); float used = GlyphBox11(label, out var labelInk) ? labelInk.xMax + 24 : 320;
            if (shop.Length > 0) Condense117(NoWrap11(UiKit.Text(dialog, "StartingSetShop12", shop, x + used, y, width - used, 34, UiKit.ReadableSize114(18, LabelEm115), UiKit.Ink, TextAlignmentOptions.MidlineRight)), width - used);
            var sets = NewRunView116.Sets(Config, FormalRecords111, selectedSetId);
            int columns = Mathf.CeilToInt(sets.Length / 2f); float top = y + 36, cellW = (width - (columns - 1) * NewRunSetGap116) / columns, cellH = (648 - top - NewRunSetGap116) * .5f;
            for (int i = 0; i < sets.Length; i++)
                StartingSetCell116(dialog, sets[i], x + (i % columns) * (cellW + NewRunSetGap116), top + (i / columns) * (cellH + NewRunSetGap116), cellW, cellH);
        }

        private void StartingSetCell116(RectTransform dialog, NewRunView116.SetView v, float x, float y, float w, float h)
        {
            const float inset = 14, nameH = 38, facesH = 56;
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
            float small = UiKit.ReadableSize114(18, LabelEm115), line = Line11(small), inner = w - 2 * inset;
            var name = NoWrap11(UiKit.Text(cell, "SetName", v.name, inset, 5, inner - 104, nameH, 24, ink, TextAlignmentOptions.MidlineLeft));
            name.fontStyle = FontStyles.Bold;
            var state = NoWrap11(UiKit.Text(cell, "SetState", v.state, w - inset - 104, 5, 104, nameH, small, ink, TextAlignmentOptions.MidlineRight));
            DrawSetFaces117(cell, v.faces, inset, 5 + nameH + 2, inner, facesH);
            float ty = 5 + nameH + 2 + facesH + 4;
            var trait = NoWrap11(UiKit.Text(cell, "SetTrait117", v.traitLine, inset, ty, inner, line, small, ink, TextAlignmentOptions.TopLeft)); trait.fontStyle = FontStyles.Bold;
            ty += Mathf.Ceil(small * 1.4f);
            var cost = NoWrap11(UiKit.Text(cell, "SetCost117", "", inset, ty, inner, line, small, ink, TextAlignmentOptions.TopLeft)); cost.lineSpacing = -14;
            cost.text = CostLines117(cost, v.costLine, inner); Condense117(cost, inner);
            cost.rectTransform.sizeDelta = new Vector2(inner, Mathf.Ceil(cost.GetPreferredValues(cost.text, inner, Mathf.Infinity).y) + 2);
            // 17 units as in V1.1.6: at 16 the ink was 12 px in a 1600x900 window, under the 13 px of RES02.
            float foot = UiKit.ReadableSize114(17, 13.2f), footLine = Line11(foot);
            // V1.1.7 N1C: how a closed set opens is the smallest line of the cell and the one a new player needs: it is not muted.
            var record = NoWrap11(UiKit.Text(cell, "SetRecord", v.record, inset, h - footLine - 5, inner, footLine, foot, LabelOn11(face), TextAlignmentOptions.MidlineLeft)); Condense117(record, inner);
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
