using System;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.7 N1-C (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md): the new-run panel with seven sets, each with its dice, its trait
    // and its cost in its cell; the chosen set's words under its dice; the seed behind "更多选项". What a set says and which face
    // of a die tells most come from NewRunView116.
    public sealed partial class GameApp
    {
        /// <summary>The seed row is open: the player opened it, or a seed is typed (a seed in use is never out of sight).</summary>
        private bool newRunMore117;

        /// <summary>A line that is a little too long for its room: narrower glyphs, down to four fifths.</summary>
        private static void Condense117(TextMeshProUGUI label, float width)
        {
            // By the letters' places and not by their ink, so that a full stop at the end keeps its room.
            label.ForceMeshUpdate(); float places = label.textBounds.max.x - label.rectTransform.rect.xMin;
            if (places > width) { label.characterHorizontalScale = Mathf.Max(.8f, (width - 1) / places); label.ForceMeshUpdate(); }
        }

        /// <summary>A set's cost in its cell (N1B B1): on one line, or in two, broken at the semicolon and nowhere else, as long as
        /// Condense117 can make both fit; whole-word lines for a sentence that has no such break.</summary>
        private static string CostLines117(TextMeshProUGUI label, string line, float width)
        {
            float size = label.fontSize; if (PreferredWidth11(line, size) <= width) return line;
            int cut = line.IndexOf('；') + 1;
            if (cut > 0 && cut < line.Length && Mathf.Max(PreferredWidth11(line.Substring(0, cut), size), PreferredWidth11(line.Substring(cut), size)) * .8f < width - 1) return line.Insert(cut, "\n");
            return WrapParagraph21(label, line, width);
        }

        /// <summary>
        /// The dice of a set in its cell, one place each, five places to the cell's width: the most telling face, or both values
        /// one above the other for a die that has only two. A closed set's are as strong as an open one's (its
        /// numerals would not meet 4.5:1 faded); its cell is darker and its words are muted. A darker plate under the paper tiles makes each read as a square, a gold one under gold faces.
        /// </summary>
        private void DrawSetFaces117(RectTransform cell, FaceState[][] dice, float x, float y, float width, float height)
        {
            var row = UiKit.Rect(cell, "SetFaces117", x, y, width, height); var group = UiKit.Component<CanvasGroup>(row.gameObject);
            group.alpha = 1; group.blocksRaycasts = false; group.interactable = false;
            float pitch = width / Mathf.Max(5, dice.Length);
            for (int i = 0; i < dice.Length; i++)
            {
                int n = dice[i].Length; float tile = Mathf.Floor(Mathf.Min(pitch - 7, (height - 4 - 2 * (n - 1)) / n)), h = n * tile + 2 * (n - 1);
                float left = i * pitch + 2, top = Mathf.Floor((height - h) * .5f);
                if (!EightSidedFace117(dice[i][0])) UiKit.Box(row, "SetFacePlate117_" + i, left - 2, top - 2, tile + 4, h + 4, dice[i][0].isGold ? UiKit.Gold : Color.Lerp(UiKit.Paper, UiKit.Ink, .5f));
                for (int f = 0; f < n; f++) FaceMarks117(FaceTile117(row, dice[i][f], "SetFace117_" + i + "_" + f, left, top + f * (tile + 2), tile), dice[i][f], tile);
            }
        }

        /// <summary>
        /// The tray of a set with eight-sided dice: their telling faces, drawn flat and large. It stands in for the 3D dice until
        /// the table can draw an eight-sided die (package A2 replaces it; registered in docs/specs/v117/N1_NOTES.md).
        /// </summary>
        private void DrawFlatTray117(RectTransform dialog, FaceState[][] dice)
        {
            var tray = NewRunTray114; float pitch = (tray.width - 2 * NewRunRim114) / dice.Length, tile = Mathf.Floor(Mathf.Min(pitch - 16, .55f * tray.height));
            for (int i = 0; i < dice.Length; i++)
            {
                float x = Mathf.Round(tray.x + NewRunRim114 + pitch * (i + .5f) - tile * .5f), y = Mathf.Round(tray.center.y - tile * .5f);
                FaceMarks117(FaceTile117(dialog, dice[i][0], "NewRunFlatDie117_" + i, x, y, tile), dice[i][0], tile);
            }
        }

        /// <summary>The chosen set's words from y down: its trait and what that does, its cost, and the rules of its new run.</summary>
        private void DrawStartWords117(RectTransform dialog, NewRunView116.StartView start, float x, float y, float width)
        {
            float size = UiKit.ReadableSize114(20, LabelEm115), line = Line11(size), step = Mathf.Ceil(size * 1.4f);
            var trait = NoWrap11(UiKit.Text(dialog, "StartTrait117", NewRunView116.TraitLine(Config, start.setId), x, y, width, line, size + 1, UiKit.Ink)); trait.fontStyle = FontStyles.Bold; y += step + 2;
            if (ControllerRules.HasTrait(start.trait))
            {
                var effect = UiKit.Text(dialog, "StartTraitText117", "", x, y, width, line, size, UiKit.Ink); string words = CardCopy116(start.trait.definitionId, 1).effect;
                effect.text = PreferredWidth11(words, size) <= width ? words : WrapParagraph21(effect, words, width);
                int lines = effect.text.Split('\n').Length; effect.rectTransform.sizeDelta = new Vector2(width, lines * line); y += lines * step;
            }
            var cost = NoWrap11(UiKit.Text(dialog, "StartCost117", NewRunView116.CostLine(Config, start.setId), x, y, width, line, size, UiKit.Ink)); Condense117(cost, width); y += step;
            var rules = UiKit.Text(dialog, "StartRules", NewRunView116.RulesText(start), x, y, width, 2 * line, size, UiKit.Ink); rules.lineSpacing = -4;
        }

        /// <summary>What starting does to the saved run, always in sight above the start button, and the length of a run at the left.</summary>
        private void DrawNewRunNotices117(RectTransform dialog, float y)
        {
            float size = UiKit.ReadableSize114(20, LabelEm115), line = Line11(size), width = NewRunPanelW116 - 48;
            // v1.1.6 (W7a): the main line's size through StageTable; the save's stage by its name ("无尽第 N 关" in endless mode).
            string rules = "共 " + StageTable.MainStageCount(Config) + " 关（" + StageTable.MainCycleCount(Config) + " 章）。进度会自动保存。";
            if (ViewState == null) { NoWrap11(UiKit.Text(dialog, "Overwrite", rules, 24, y, width, line, size, UiKit.Ink)); return; }
            NoWrap11(UiKit.Text(dialog, "RulesSummary", rules, 24, y, 760, line, size, UiKit.Ink));
            var notice = NoWrap11(UiKit.Text(dialog, "Overwrite", "开始会覆盖" + StageLabel116(ViewState.stage.stageIndex) + "的存档（" + PlayerNumberFormat.Gold(ViewState.gold) + " 金币）。关闭可保留", 800, y, width - 776, line, size, UiKit.Ink, TextAlignmentOptions.TopRight));
            notice.fontStyle = FontStyles.Bold;
        }

        /// <summary>
        /// The bottom left: "更多选项", closed at first. Open, the seed, a random one and one sentence, which gives way to the
        /// error of a seed that is no number. With a seed typed the row stays open.
        /// </summary>
        private void DrawMoreOptions117(RectTransform dialog, string seed, float y)
        {
            bool open = newRunMore117 || !string.IsNullOrWhiteSpace(seed); newRunMore117 = open; seedField = null;
            // The bevelled button of the random seed: an outlined edge on a whole pixel, which V1.1.4 RES06 reads on this page.
            var more = UiKit.Button(dialog, "MoreOptions117", "更多选项", 24, y - 4, 198, 72, () =>
            {
                newRunMore117 = !newRunMore117 || !string.IsNullOrWhiteSpace(NewRunSeed117); OpenNewRunPanel07();
            });
            var face = (Image)more.targetGraphic;
            var label = more.transform.Find("Label").GetComponent<TextMeshProUGUI>(); label.color = LabelOn11(face); label.fontSize = UiKit.ReadableSize114(21, LabelEm115);
            label.rectTransform.anchoredPosition = new Vector2(20, 0); label.rectTransform.sizeDelta = new Vector2(126, 65); label.alignment = TextAlignmentOptions.MidlineLeft; NoWrap11(label);
            // A plus while the row is closed, a minus while it is open.
            UiKit.Box(more.transform, "MoreMark117", 156, 31, 21, 3, label.color);
            if (!open) { UiKit.Box(more.transform, "MoreMarkUpright117", 165, 22, 3, 21, label.color); return; }
            float size = UiKit.ReadableSize114(20, LabelEm115), line = Line11(size); var paper = dialog.Find("PaperBottom") as RectTransform;
            var title = NoWrap11(UiKit.Text(dialog, "SeedLabel", "种子（可选）", 240, y + (64 - line) * .5f, 132, line, size, UiKit.Ink)); title.fontStyle = FontStyles.Bold;
            seedField = UiKit.Input(dialog, "SeedInput", "留空则随机", seed, 378, y, 342, 64);
            seedField.placeholder.color = LabelOn11((RectTransform)seedField.transform, UiKit.Muted);
            var random = UiKit.Button(dialog, "RandomSeed", "", 738, y - 4, 72, 72, () =>
            {
                var bytes = new byte[4]; using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                seedField.text = BitConverter.ToUInt32(bytes, 0).ToString(System.Globalization.CultureInfo.InvariantCulture);
            });
            var icon = UiKit.Box(random.transform, "RandomIcon", 20, 18, 32, 32, UiKit.Ink).GetComponent<Image>();
            icon.sprite = UiKit.Template("ui_icon_refresh"); icon.raycastTarget = false;
            NoWrap11(UiKit.Text(dialog, "SeedHelp16", "用同一种子并做相同选择，可重玩同一局", 828, y + (64 - line) * .5f, 420, line, size, LabelOn11(paper, PaperMuted071)));
        }
        private string NewRunSeed117 => seedField != null && seedField.gameObject.activeInHierarchy ? seedField.text : "";
        /// <summary>A seed that is no number: the row is opened if it was not and says so where its sentence was.</summary>
        private void ShowSeedError117(RectTransform dialog, float y)
        {
            if (seedField == null) { newRunMore117 = true; DrawMoreOptions117(dialog, "", y); }
            dialog.Find("SeedHelp16")?.gameObject.SetActive(false); float size = UiKit.ReadableSize114(20, LabelEm115), line = Line11(size);
            var error = NoWrap11(UiKit.Text(dialog, "SeedError", SeedError16, 828, y + (64 - line) * .5f, 420, line, size, CueOn11(dialog.Find("PaperBottom") as RectTransform, UiKit.Danger))); error.fontStyle = FontStyles.Bold; Condense117(error, 420);
            seedField.ActivateInputField();
        }
    }
}
