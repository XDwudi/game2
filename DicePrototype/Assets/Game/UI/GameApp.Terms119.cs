using System;
using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.9 (docs/specs/v119/DEV_PLAN.md D): the handbook's page of rule words, and the words at the foot of a detail page that
    // lead to it. The page is a board of words by subject with one of them explained beside it: its picture, its sentences a
    // row each, the cards that use it.
    public sealed partial class GameApp
    {
        private const string TermContent119 = "term:";
        private string term119 = "score";
        /// <summary>Reopens the page a term was opened from; the handbook then has a button back to it.</summary>
        private Action handbookBack119;

        private Term119[] TermsNow119() => Terms119.All(Config, Config.StartingSet(ViewState?.startingSetId), ViewState?.endless == true ? "查看本组" : "查看本章");
        private void OpenTerm119(string id, Action back) { term119 = id; OpenHandbook118(HandbookPage118.Rules); handbookBack119 = back; if (back != null) ShowHandbook(); }

        /// <summary>The boss of this chapter (or of this endless group) as a term of its own, or null.</summary>
        private Term119 BossTerm119()
        {
            string modifier = null, loot = null; bool endless = ViewState?.endless == true;
            if (endless && ViewState.stage != null)
            {
                var boss = Session.CycleView().FirstOrDefault(v => v.stageKind == "boss" && !string.IsNullOrEmpty(v.modifierId));
                if (boss != null) { modifier = boss.modifierId; loot = boss.lootKind; }
            }
            else if (ViewState?.cycles != null && ViewState.stage != null)
            {
                int cycle = Math.Min(ViewState.cycles.Count - 1, (ViewState.stage.stageIndex + (ViewState.stage.settled ? 1 : 0)) / 3);
                if (cycle >= 0) { modifier = ViewState.cycles[cycle].modifierId; loot = ViewState.cycles[cycle].lootKind; }
            }
            if (modifier == null) return null;
            var lines = InfoText119(modifier).Split('\n').ToList(); string hint = BossHint112(modifier); if (hint.Length > 0) lines.Add(hint);
            lines.Add(string.IsNullOrEmpty(loot) ? "这是最后一个首领，打过就通关。" : "战利品：" + NameOf(loot) + "。");
            return new Term119 { id = "now", group = Terms119.Stages, icon = "boss", name = (endless ? "本组首领 · " : "本章首领 · ") + NameOf(modifier), dice = Examples119.Of(modifier), lines = lines.ToArray() };
        }

        // ---------------------------------------------------------------- the page
        private void DrawHandbookTerms119(Transform p, RectTransform paper, Rect area)
        {
            const float gap = 16, detail = 520; float boardW = area.width - detail - gap; var all = TermsNow119().ToList(); var boss = BossTerm119(); if (boss != null) all.Add(boss);
            var here = all.FirstOrDefault(t => t.id == term119) ?? all[0];
            // Five words a row; a subject is a band of one or two rows with its sign at the left.
            const int columns = 5; const float head = 92, cellGap = 6, bandGap = 12, pad = 8; var groups = Terms119.Groups.Select(g => all.Where(t => t.group == g).ToArray()).ToArray();
            int rows = groups.Sum(g => (g.Length + columns - 1) / columns);
            float cellH = Mathf.Clamp(Mathf.Floor((area.height - (groups.Length - 1) * bandGap - groups.Length * 2 * pad - (rows - groups.Length) * cellGap) / rows), 60, 84), y = area.y;
            float cellW = Mathf.Floor((boardW - head - pad - (columns - 1) * cellGap) / columns);
            for (int g = 0; g < groups.Length; g++)
            {
                int lines = (groups[g].Length + columns - 1) / columns; float h = 2 * pad + lines * cellH + (lines - 1) * cellGap; var tint = TermTint119(Terms119.Groups[g]);
                var band = Block118(p, "TermBand119_" + g, area.x, y, boardW, h, Color.Lerp(UiKit.Paper, tint, .16f)); var ground = band.GetComponent<Image>(); var ink = CueOn11(ground, tint);
                Glyph119(band, "Icon119", Terms119.GroupIcon(Terms119.Groups[g]), (head - 44) * .5f, h * .5f - 42, 44, ink);
                PickerText114(band, "Name", Terms119.Groups[g], new Rect(0, h * .5f + 4, head, 36), 23, ink, true, true).alignment = TextAlignmentOptions.Center;
                for (int i = 0; i < groups[g].Length; i++)
                {
                    var t = groups[g][i]; bool lit = t == here; float x = area.x + head + i % columns * (cellW + cellGap), cy = y + pad + i / columns * (cellH + cellGap);
                    var cell = UiKit.FlatButton(p, "Term119_" + t.id, "", x, cy, cellW, cellH, () => { term119 = t.id; ShowHandbook(); });
                    var back = (Image)cell.targetGraphic; back.sprite = UiKit.Template("ui_frame_block"); back.type = back.sprite != null ? Image.Type.Sliced : Image.Type.Simple; back.color = lit ? tint : UiKit.Paper;
                    var print = lit ? LabelOn11(back) : LabelOn11(back, UiKit.Ink); const float mark = 30;
                    Glyph119(cell.transform, "Icon119", t.icon, 9, (cellH - mark) * .5f, mark, lit ? print : CueOn11(back, tint));
                    int dot = t.name.IndexOf(" · ", StringComparison.Ordinal);
                    PickerText114(cell.transform, "Name", dot > 0 ? t.name.Substring(0, dot) : t.name, new Rect(9 + mark + 7, 0, cellW - mark - 20, cellH), 21, print, lit, true);
                }
                y += h + bandGap;
            }
            DrawTerm119(p, here, new Rect(area.x + boardW + gap, area.y, detail, area.height));
        }
        private static Color TermTint119(string group) => group == Terms119.Score ? UiKit.Violet : group == Terms119.Dice ? UiKit.Blue : group == Terms119.Cards ? UiKit.Teal : UiKit.Boss;

        private void DrawTerm119(Transform p, Term119 t, Rect r)
        {
            var info = UiKit.PaperFrame(p, "HandbookDetail118", r.x, r.y, r.width, r.height, UiKit.Paper); var ground = info.GetComponent<Image>(); var frame = FrameInsets11(ground);
            float pad = Mathf.Max(28, frame.x + 14), top = Mathf.Max(24, frame.w + 12); var tint = TermTint119(t.group); var s = SheetOn119(info, ground, pad, top, r.width - 2 * pad, true);
            var plate = Block118(info, "TermPlate119", s.x, s.y, 68, 68, tint); Glyph119(plate, "Icon119", t.icon, 12, 12, 44, LabelOn11(plate.GetComponent<Image>()));
            PickerText114(info, "TermTitle119", t.name, new Rect(s.x + 84, s.y, s.width - 84, 68), 31, s.ink, true, true); s.y += 68 + 16;
            if (t.id == "score") DrawFactors119(s, r.height - Mathf.Max(20, frame.y + 10));
            if (t.dice != null) s.y += DiceRow119(info, "TermDice119", t.dice, new Rect(s.x + 3, s.y + 3, s.width - 6, 72), 72, s.ink).y + 20;
            for (int i = 0; i < t.lines.Length; i++) Row119(s, "TermLine119_" + i, t.lines[i], t.lines[i].StartsWith(BossHintLead112, StringComparison.Ordinal) ? "shield" : null, null, false, null, 23, 11);
            if (t.id == "enchant") foreach (string id in Config.enchantments.Select(e => e.id).Where(e => e != "none")) EnchantRow119(s, "TermEnchant119_" + id, id, 0);
            if (t.id != "now" && t.words.Length > 0) DrawTermCards119(s, t, r.height - Mathf.Max(20, frame.y + 10));
        }
        /// <summary>The cards whose printed effect or rules use the word: small pictures with the card's own hover.</summary>
        private void DrawTermCards119(Sheet119 s, Term119 t, float foot)
        {
            const float cell = 64, gap = 8; int perRow = Mathf.FloorToInt((s.width + gap) / (cell + gap)); if (foot - s.y < cell + 46) return;
            var ids = Config.controllers.Select(c => c.id).Where(id => { var copy = CardCopy116(id, 1); return copy != null && Terms119.Of(new[] { t }, copy.effect + " " + string.Join(" ", copy.tips) + (ControllerRules.HasGrowth(id) ? " 成长" : "") + (IsCultivation111(id) ? " 养成卡" : "") + (CardFaceView116.IsUnique(Config, id) ? " 唯一" : ""), 1).Length > 0; }).ToArray();
            if (ids.Length == 0 || t.id == "slot" || t.id == "stage" || t.id == "boss" || t.id == "diamond" || t.id == "trait") return;
            s.y += 4; Line119(s, "TermCardsLine119"); int rows = Mathf.Min(2, Mathf.FloorToInt((foot - s.y - 40 + gap) / (cell + gap))), most = rows * perRow; if (rows < 1) return;
            PickerText114(s.root, "TermCardsTitle119", "用到它的卡牌" + (ids.Length > most ? "（共 " + ids.Length + " 张）" : ""), new Rect(s.x, s.y, s.width, 32), 21, s.soft, true, true); s.y += 38;
            for (int i = 0; i < Mathf.Min(most, ids.Length); i++)
            {
                string id = ids[i]; var tint = RarityTint13(RarityKey13(id));
                var box = Block118(s.root, "TermCard119_" + i, s.x + i % perRow * (cell + gap), s.y + i / perRow * (cell + gap), cell, cell, Color.Lerp(UiKit.Paper, tint, .3f));
                Icon(box, id, 4, 4, cell - 8); var image = box.GetComponent<Image>(); image.raycastTarget = true;
                Art07AttachTooltip(image, SampleOwner119 + id, NameOf(id), "", "", null, "", true);
            }
        }
        /// <summary>A card shown only as an example: its hover is the card's own, as it is when it is bought.</summary>
        private const string SampleOwner119 = "sample:";
        private ControllerInstance SampleCard119(string owner)
            => owner.StartsWith(SampleOwner119, StringComparison.Ordinal) ? new ControllerInstance { instanceId = owner, definitionId = owner.Substring(SampleOwner119.Length), enchantmentId = "none", star = 1, state = new ControllerDynamicState() } : null;

        /// <summary>How a score is made, from top to bottom: a row a factor with its picture, its name, what goes into it and its
        /// number in one worked example.</summary>
        private void DrawFactors119(Sheet119 s, float foot)
        {
            var factors = ScoreFactors118(); string[] icons = { "base", "hand", "drop", "add", "mult", "star" };
            s.y += DiceRow119(s.root, "TermDice119", "r4 r4 r4 b2", new Rect(s.x, s.y, s.width, 52), 52, s.ink).y + 6;
            float need = Line11(UiKit.ReadableSize114(19.5f, 16)) + 6; PickerText114(s.root, "ScoreExample118", "再加一张“加成 +2”、一张“得分 ×1.5”的卡牌：", new Rect(s.x, s.y, s.width, need), 19.5f, s.soft, singleLine: true); s.y += need + 4;
            const float gap = 6; float h = Mathf.Clamp(Mathf.Floor((foot - s.y - 52 - (factors.Length - 1) * gap) / factors.Length), 56, 74);
            for (int i = 0; i < factors.Length; i++)
            {
                bool result = i == factors.Length - 1; var row = Block118(s.root, "ScoreFactor118_" + i, s.x, s.y, s.width, h, result ? UiKit.Gold : Tint118(.08f)); var ground = row.GetComponent<Image>();
                var ink = result ? LabelOn11(ground) : LabelOn11(ground, UiKit.Ink); float number = 116, text = s.width - 58 - number - 12;
                Glyph119(row, "Icon119", icons[i], 12, (h - 34) * .5f, 34, result ? ink : CueOn11(ground, TermTint119(Terms119.Score)));
                PickerText114(row, "Name", factors[i].name, new Rect(58, h * .5f - 31, text, 32), 22, ink, true, true);
                PickerText114(row, "Note", factors[i].note, new Rect(58, h * .5f, text, 28), 19.5f, ink, singleLine: true);
                PickerText114(row, "Value", (result ? "= " : i == 0 ? "" : "× ") + factors[i].value, new Rect(s.width - number - 12, 0, number, h), 28, ink, true, true).alignment = TextAlignmentOptions.MidlineRight;
                s.y += h + gap;
            }
            s.y += 6;
        }

        // ---------------------------------------------------------------- the words of a detail page
        /// <summary>The rule words a page uses, one under another: a hover explains the word, a click opens it in the handbook, which
        /// then leads back here.</summary>
        private void TermChips119(Transform panel, Term119[] terms, Rect r, Action back, int columns = 1)
        {
            const float gap = 4, h = 60; float w = (r.width - (columns - 1) * gap) / columns; int most = columns * Mathf.FloorToInt((r.height + gap) / (h + gap));
            for (int i = 0; i < Mathf.Min(most, terms.Length); i++)
            {
                var t = terms[i]; var tint = TermTint119(t.group); float x = r.x + i % columns * (w + gap), y = r.y + i / columns * (h + gap);
                var chip = UiKit.FlatButton(panel, "TermChip119_" + t.id, "", x, y, w, h, () => OpenTerm119(t.id, back)); var face = (Image)chip.targetGraphic;
                // The button keeps its full height for the finger; what is drawn is a flatter chip.
                face.sprite = UiKit.Template("ui_frame_block"); face.type = face.sprite != null ? Image.Type.Sliced : Image.Type.Simple; face.color = Color.Lerp(UiKit.Paper, tint, .22f);
                face.rectTransform.anchoredPosition = new Vector2(0, -5); face.rectTransform.sizeDelta = new Vector2(w, h - 10);
                var ink = LabelOn11(face, UiKit.Ink); float mark = columns > 1 ? 26 : 30; Glyph119(chip.transform, "Icon119", t.icon, 8, (h - mark) * .5f, mark, CueOn11(face, tint));
                var label = PickerText114(chip.transform, "Name", t.name, new Rect(8 + mark + 6, 5, w - mark - 18, h - 10), 20, ink, true, true);
                Art07AttachTooltip(chip, "term-" + t.id, t.name, string.Join("\n", t.lines), "", null, "", true, TermContent119 + t.id);
            }
        }

        // ---------------------------------------------------------------- the parts of a detail page
        private static Image PaperOf119(Transform list)
        {
            var scroll = list.GetComponentInParent<ScrollRect>(true); return scroll != null ? scroll.transform.parent.Find(scroll.name + "Paper")?.GetComponent<Image>() : null;
        }
        private static string SectionIcon119(string id)
        {
            switch (id)
            {
                case "Skill": return "star"; case "Current": case "UseState": return "check"; case "Usage111": return "info"; case "Enchantment": return "enchant"; case "Unique116": return "unique";
                case "MergePreview116": return "merge"; case "DiamondPreview116": return "diamond"; case "Price": return "coin"; case "TraitRule117": return "trait"; case "Category": return "bag"; default: return "book";
            }
        }
        /// <summary>The picture of one row of a section: a state by its answer, a price as money, a rule by what it is about.</summary>
        private static string RowIcon119(string section, string text)
        {
            switch (section)
            {
                case "UseState": return InfoIcon119.State(text);
                case "Price": return text.StartsWith("卖", StringComparison.Ordinal) ? "tag" : text.StartsWith("卡牌栏位", StringComparison.Ordinal) ? "slot" : text.IndexOf("金币", StringComparison.Ordinal) >= 0 || text.StartsWith("价格", StringComparison.Ordinal) ? "coin" : text.StartsWith("免费", StringComparison.Ordinal) ? "check" : InfoIcon119.Row(text);
                case "Current":
                    if (text.StartsWith("预计生效", StringComparison.Ordinal)) return "check"; if (text.StartsWith("已成长", StringComparison.Ordinal)) return "grow"; if (text.StartsWith("复制", StringComparison.Ordinal) || text.StartsWith("实际复制", StringComparison.Ordinal)) return "copy";
                    if (text.StartsWith("不会生效", StringComparison.Ordinal) || text.IndexOf("失效", StringComparison.Ordinal) >= 0) return "ban"; if (text.StartsWith("养成卡", StringComparison.Ordinal)) return "up"; if (text.StartsWith("卖价", StringComparison.Ordinal)) return "tag";
                    return text.IndexOf('+') >= 0 || text.IndexOf('×') >= 0 ? InfoIcon119.Value(text) : InfoIcon119.Row(text);
                case "Hand": return text.StartsWith("同时凑出", StringComparison.Ordinal) ? "cap" : text.StartsWith("要有", StringComparison.Ordinal) ? "lock" : text.IndexOf("相加", StringComparison.Ordinal) >= 0 || text.IndexOf("加在一起", StringComparison.Ordinal) >= 0 ? "add" : text.IndexOf("照样", StringComparison.Ordinal) >= 0 ? "shield" : text.IndexOf("牌型倍率", StringComparison.Ordinal) >= 0 ? "boss" : "hand";
                case "Enchantment": return "enchant"; case "Unique116": return "unique"; case "Category": return text.IndexOf("道具栏", StringComparison.Ordinal) >= 0 ? "bag" : "check"; case "TraitRule117": return "trait";
                default: return InfoIcon119.Row(text);
            }
        }
        /// <summary>The main part of a detail page: what the thing does, as in its hover and larger.</summary>
        private void DetailEffect119(Transform list, string heading, CardCopy114 copy, int star, ref float y, float width, Color? tint = null)
        {
            DetailHeading118(list, "Skill", heading, ref y, width); var s = SheetOn119((RectTransform)list, PaperOf119(list), 0, y, width, true); s.tint = tint;
            Effect119(s, copy, star, null, false, null, "SkillBody"); y = s.y + 14;
        }
        /// <summary>The picture of a page's subject on a plate of its kind's colour, the kind under it.</summary>
        private void DetailArt119(Transform panel, string content, string word, float x, float y, float size)
        {
            var tint = KindTint119(content); var plate = Block118(panel, "ArtPlate119", x, y, size, size, Color.Lerp(UiKit.Paper, tint, .26f)); Icon(plate, content, 8, 8, size - 16);
            KindTag119(panel, "KindTag119", word, KindIcon119(content), tint, x, y + size + 8, size);
        }
        /// <summary>What an item, a service or a face upgrade does, on its page.</summary>
        private void DetailGood119(Transform list, string content, ref float y, float width)
            => DetailEffect119(list, "效果", new CardCopy114 { id = content, effect = ShortText11(content), tips = Array.Empty<string>() }, 1, ref y, width);
        private Term119[] GoodTerms119(string content) => Terms119.Of(TermsNow119(), PlayerRules11(content), 4);
        private Term119[] HandTerms119(string hand)
        {
            string[] ids = Config.colorDefinitions.Any(d => d.id == hand) ? new[] { "hand", "red" } : hand == "straight" ? new[] { "hand", "straight" } : hand == "scatter" ? new[] { "hand", "scatter" } : new[] { "hand" };
            return TermsNow119().Where(t => ids.Contains(t.id)).ToArray();
        }
        /// <summary>A hand's dice on a plate, where a good has its picture.</summary>
        private void HandArt119(Transform panel, string hand, float x, float y, float size)
        {
            var row = HandbookRows118().First(r => r.handId == hand); bool color = row.category == "color"; var tint = color ? PipOf118(row) : UiKit.Violet;
            var plate = Block118(panel, "ArtPlate119", x, y, size, size, Color.Lerp(UiKit.Paper, tint, .2f)); var dice = ExampleOf118(row);
            Tiles118(plate, "HandDice118", dice, PipOf118(row), new Rect(10, 10, size - 20, size - 20), dice.Length > 4 ? 62 : 76, true, dice.Length > 6 ? 2 : 2);
            KindTag119(panel, "KindTag119", color ? "颜色升级" : "牌型升级", color ? "drop" : "hand", tint, x, y + size + 8, size);
        }
        private void KindTag119(Transform panel, string name, string word, string icon, Color tint, float x, float y, float w)
        {
            var tag = Block118(panel, name, x, y, w, 40, tint); var ink = LabelOn11(tag.GetComponent<Image>()); float em = UiKit.ReadableSize114(20, 16), text = PreferredWidth11(word, em) + 2, left = Mathf.Max(8, (w - text - 32) * .5f);
            Glyph119(tag, "Icon119", icon, left, 7, 26, ink); PickerText114(tag, "Name", word, new Rect(left + 32, 0, w - left - 36, 40), 20, ink, true, true);
        }
    }
}
