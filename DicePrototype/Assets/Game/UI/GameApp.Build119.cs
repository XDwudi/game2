using System;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.9 (docs/specs/v119/DEV_PLAN.md B2): everything the run is built from on one page. It is the page behind "我的构筑" on the
    // table and before a stage, and the page "查看构筑" at the end of a run: the cards as they look on the table, ten places, at the right the trait, the
    // items and the hands that were raised, each by its dice.
    public sealed partial class GameApp
    {
        /// <summary>Set while a detail page was opened from the build page: the detail then has a button back to it.</summary>
        private Action pageBack119;
        private void PageBackFromBuild119() { pageBack119 = controllerOrderPanel ? ShowControllerOrder : pageBack119; controllerOrderPanel = false; }
        /// <summary>The way back from a detail page to the build page, beside the closing cross.</summary>
        private void PageBack119(RectTransform panel, float width)
        {
            var back = pageBack119; if (back == null) return;
            UiKit.Button(panel, "PageBack119", "返回构筑", width - 88 - 16 - 208, 12, 208, 64, () => { pageBack119 = null; back(); });
        }

        /// <summary>The button that opens the page: on the table beside 查看骰子, and on the page before a stage.</summary>
        private void DrawViewBuild119(float x, float y, float w, float h)
        {
            var button = SolidButton11(main, "ViewBuild119", "我的构筑", x, y, w, h, () => { if (!modal && !IsBusy) ShowControllerOrder(); }, !IsBusy, 22);
            const float mark = 34; var label = IconLabel119(button, w); float left = 14;
            if (w > 240)
            {
                // On the wide button the picture stands beside the words, both in the middle.
                float text = Mathf.Ceil(PreferredWidth11(label.text, label.fontSize)) + 4; left = Mathf.Floor((w - mark - 12 - text) * .5f); label.alignment = TextAlignmentOptions.MidlineLeft;
                label.rectTransform.anchoredPosition = new Vector2(left + mark + 12, label.rectTransform.anchoredPosition.y); label.rectTransform.sizeDelta = new Vector2(text, label.rectTransform.sizeDelta.y);
            }
            Glyph119(button.transform, "Icon119", "card", left, (h - mark) * .5f, mark, label.color);
        }
        /// <summary>The label of a half-width button in the middle of what its picture leaves.</summary>
        private static TextMeshProUGUI IconLabel119(Button button, float w)
        {
            var label = NoWrap11(button.transform.Find("Label").GetComponent<TextMeshProUGUI>()); var r = label.rectTransform;
            r.anchoredPosition = new Vector2(52, r.anchoredPosition.y); r.sizeDelta = new Vector2(w - 60, r.sizeDelta.y); return label;
        }

        private const int BuildPlaces119 = 10;
        public void ShowControllerOrder()
        {
            controllerOrderPanel = true; pageBack119 = null; controllerRects.Clear();
            const float width = 1660, height = 952, top = 92, foot = 24, side = 448, gap = 12; float areaH = height - top - foot;
            var p = Art07Modal("我的构筑", 130, 64, width, height, "build119"); var ground = p.GetComponent<Image>(); var cards = ViewState.controllers; bool move = CanReorderControllers && cards.Count > 1;
            var title = p.Find("DialogTitle").GetComponent<TextMeshProUGUI>(); float x = 24 + Mathf.Ceil(title.GetPreferredValues(title.text).x) + 28;
            string hint = move ? "拖动卡牌调整顺序，从左到右计分" : cards.Count > 0 ? "点卡牌看详情" : "";
            var hint119 = NoWrap11(UiKit.Text(p, "OrderHint", hint, x, 8, width - 112 - x, 80, UiKit.ReadableSize114(22, 16), LabelOn11(ground, UiKit.Muted), title.alignment));
            hint119.ForceMeshUpdate(); title.ForceMeshUpdate(); // on the title's own line
            hint119.rectTransform.anchoredPosition += new Vector2(0, Baseline119(title) - Baseline119(hint119));

            // ---- the cards: five a row, as large as on the table and a little larger pictures
            float listW = width - 24 - side - 28 - 24, cardW = Mathf.Floor((listW - 18 - 4 * gap) / 5), buttons = move ? 64 : 0;
            float rowH = Mathf.Floor((areaH - gap) / 2), cardH = Mathf.Min(rowH - buttons, 392);
            int places = Mathf.Max(BuildPlaces119, cards.Count), rows = (places + 4) / 5;
            var list = UiKit.Scroll(p, "OrderList", 24, top, listW, areaH, Mathf.Max(areaH, rows * rowH + (rows - 1) * gap));
            for (int i = 0; i < places; i++)
            {
                float cx = i % 5 * (cardW + gap), cy = i / 5 * (rowH + gap);
                if (i >= cards.Count)
                {
                    var empty = UiKit.Rect(list, "BuildPlace119_" + i, cx + 6, cy + 6, cardW - 12, cardH - 12); UiKit.Component<DashedFrame117>(empty.gameObject).Configure(Alpha14(LabelOn11(ground), .3f), 2);
                    continue;
                }
                var c = cards[i]; string state = CardState07(c);
                var face = new CardFace13 { contentId = c.definitionId, instance = c, enchantment = c.enchantmentId, ordinal = i + 1, disabled = DisabledNow10(c.instanceId), artMost = 148 };
                CardValue13(state, out face.value, out face.valueWarning);
                var b = DrawCard13(list, "OrderCard" + c.instanceId, cx, cy, cardW, cardH, face, CardSize13.Table, () => ShowController(c, ViewState.phase == "Shop"), true);
                AttachControllerDrag(b, c);
                Art07AttachTooltip(b, c.instanceId, NameOf(c.definitionId), PlayerRules11(c.definitionId), "", () => ShowController(c, ViewState.phase == "Shop"), inDialog: true);
                if (!move) continue;
                float half = (cardW - 8) / 2;
                BuildArrow119(list, "MoveLeft" + c.instanceId, "‹", cx, cy + cardH + 2, half, i > 0, () => MoveController(c.instanceId, -1));
                BuildArrow119(list, "MoveRight" + c.instanceId, "›", cx + half + 8, cy + cardH + 2, half, i < cards.Count - 1, () => MoveController(c.instanceId, 1));
            }
            if (cards.Count == 0) UiKit.Text(list, "EmptyControllers", "还没有卡牌", 0, areaH * .5f - 40, listW - 18, 80, 28, LabelOn11(ground, UiKit.Muted), TextAlignmentOptions.Center);

            // ---- the trait, the items, the hands
            float sx = width - 24 - side, y = top;
            if (HasTrait117)
            {
                BuildHeading119(p, "Trait", "trait", TraitView117.Word, sx, ref y, side);
                DrawTraitCard117(p, sx, y, side, 124, CardSize13.Compact, true); y += 124 + 18;
            }
            var bag = ViewState.inventory; int slots = Math.Max(ViewState.consumableSlots, bag.Count);
            BuildHeading119(p, "Items", "bag", "道具 " + bag.Count + "/" + ViewState.consumableSlots, sx, ref y, side);
            int perRow = Mathf.Clamp(slots, 5, 7); float cell = Mathf.Min(80, Mathf.Floor((side - (perRow - 1) * 8) / perRow));
            for (int i = 0; i < Mathf.Min(slots, perRow); i++)
            {
                float ix = sx + i * (cell + 8);
                if (i >= bag.Count) { Surface11(p, "BuildItemEmpty119_" + i, ix, y, cell, cell, "ui_slot_inventory", UiKit.PanelLight); continue; }
                var item = bag[i]; var b = UiKit.Button(p, "BuildItem119_" + item.instanceId, "", ix, y, cell, cell, () => ShowOwned(item, ViewState.phase == "Shop"));
                ItemCell117(b); Icon(b.transform, item.contentId, 8, 6, cell - 16); ItemUses111(b.transform, item, cell, 5, 12);
                Art07AttachTooltip(b, item.instanceId, NameOf(item.contentId), PlayerRules11(item.contentId, hover: true), "", () => ShowOwned(item, ViewState.phase == "Shop"), inDialog: true, content: item.contentId);
            }
            y += cell + 18;
            BuildHands119(p, new Rect(sx, y, side, height - foot - y));
        }
        /// <summary>The baseline of a label's first line in its parent, up is more.</summary>
        private static float Baseline119(TextMeshProUGUI label) => label.textInfo.lineCount == 0 ? 0 : label.rectTransform.anchoredPosition.y - label.rectTransform.rect.yMax + label.textInfo.lineInfo[0].baseline;
        private void BuildArrow119(Transform parent, string name, string sign, float x, float y, float w, bool enabled, Action click)
        {
            var b = UiKit.FlatButton(parent, name, sign, x, y, w, 60, click, enabled); var label = b.transform.Find("Label")?.GetComponent<TextMeshProUGUI>(); if (label != null) label.fontSize = 34;
        }
        private void BuildHeading119(RectTransform p, string id, string icon, string text, float x, ref float y, float w)
        {
            var ground = p.GetComponent<Image>(); var ink = LabelOn11(ground, UiKit.TextColor); float em = UiKit.ReadableSize114(23, 16), h = Line11(em);
            Glyph119(p, "BuildIcon119_" + id, icon, x, y + (h - 28) * .5f, 28, CueOn11(ground, UiKit.Gold));
            var label = NoWrap11(UiKit.Text(p, "BuildTitle119_" + id, text, x + 38, y, w - 38, h, em, ink, TextAlignmentOptions.MidlineLeft)); label.fontStyle = FontStyles.Bold; y += h + 6;
        }
        /// <summary>The hands and colours raised in this run, the highest level first: name and level, the dice, what it is worth.</summary>
        private void BuildHands119(RectTransform p, Rect r)
        {
            var raised = HandbookRows118().Where(row => row.level > 0).OrderByDescending(row => row.level).ThenBy(row => row.category == "color" ? 1 : 0).ToArray(); float y = r.y;
            BuildHeading119(p, "Hands", "hand", raised.Length == 0 ? "牌型升级" : "升级过的牌型", r.x, ref y, r.width); float room = r.yMax - y;
            if (raised.Length == 0)
            {
                NoWrap11(UiKit.Text(p, "BuildHandsNone119", "还没有升级过牌型", r.x, y, r.width, 40, UiKit.ReadableSize114(20, 16), LabelOn11(p.GetComponent<Image>(), UiKit.Muted), TextAlignmentOptions.MidlineLeft)); return;
            }
            const float line = 62, gap = 6; float need = raised.Length * (line + gap) - gap; bool scrolls = need > room;
            var list = UiKit.Scroll(p, "BuildHands119", r.x, y, r.width, room, Mathf.Max(room, need)); float w = r.width - 18;
            for (int i = 0; i < raised.Length; i++)
            {
                var row = raised[i]; var plate = Block118(list, "BuildHand119_" + row.handId, 0, i * (line + gap), w, line, UiKit.Paper); var ink = LabelOn11(plate, UiKit.Ink);
                PickerText114(plate, "Name", row.displayName.Split(' ')[0], new Rect(14, 4, 122, 30), 21, ink, true, true);
                PickerText114(plate, "Level", row.level + " 级", new Rect(14, 32, 122, 26), 19.5f, PaperMuted071, singleLine: true);
                Tiles118(plate, "Dice", ExampleOf118(row), PipOf118(row), new Rect(138, 8, w - 138 - 96, line - 16), 34, false, 8);
                PickerText114(plate, "Value", LevelValue118(row, row.level), new Rect(w - 92, 0, 80, line), 25, ink, true, true).alignment = TextAlignmentOptions.MidlineRight;
            }
        }
    }
}
