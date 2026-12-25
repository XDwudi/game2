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
    // p1.0.0 (docs/specs/v10/RULES_SPEC.md section 9): the three-stage cycle panel on the stage-select screen and in
    // the shop, the boss modifier readout in a stage, and the dialog for boss loot and controller gifts.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- shared state helpers
        private bool InStageView10 => ViewState?.stage!=null&&ViewState.stage.started&&!ViewState.stage.settled&&(ViewState.phase=="HandReady"||ViewState.phase=="Selecting");
        /// <summary>Controllers that have no effect in the hand being played. v1.1.2 (RULES_DELTA 4.4, 7.3): the stage list
        /// (always empty in a formal run) and then the cards DisableRandomPerHand drew for this hand, as the session reads them.</summary>
        private string[] ViewDisabled10
        {
            get
            {
                if(!InStageView10)return Array.Empty<string>();
                var stage=ViewState.stage.disabledControllerIds??Array.Empty<string>();var hand=ViewState.hand?.disabledControllerIds??Array.Empty<string>();
                return hand.Length==0?stage:stage.Concat(hand.Where(id=>!stage.Contains(id))).ToArray();
            }
        }
        private bool DisabledNow10(string instanceId)=>ViewDisabled10.Contains(instanceId);
        /// <summary>v1.1.2 (RULES_DELTA 3.5): no modifier disables cards by their place any more, so nothing is announced for
        /// the boss stage ahead and the order of the cards cannot avoid a disable.</summary>
        private bool DisabledNext10(string instanceId)=>false;
        /// <summary>What an owned controller sells for, including the recycler (C140).</summary>
        private long OwnedSalePrice10(ControllerInstance c)=>Session.ControllerSalePriceIn(ViewState,c);
        // v1.1.6 (W7a): the kind of the stage at its place, main line or endless, read through StageTable (it was clamped to
        // stage 24, which an endless stage is not).
        private string StageKindLabel10(int stageIndex,bool risk)=>EndlessView116.KindLabel(Config,stageIndex,risk);
        private string LootText10(string lootKind)=>string.IsNullOrEmpty(lootKind)?"终局首领 · 通关即胜利":NameOf(lootKind)+"："+Description(lootKind);

        // ---------------------------------------------------------------- sealed dice, must-fill, extra score factors
        /// <summary>Which locked dice the boss modifier seals in the hand as it stands (empty without a sealing modifier).</summary>
        private bool[] SealedPreview10()
        {
            if(!InStageView10||ViewState.phase!="Selecting"||Session.CurrentModifierId==null||ViewState.hand.orderedLockedIds.Count==0)return Array.Empty<bool>();
            return Session.PreviewScoreRange()?.minimum?.sealedDice??Array.Empty<bool>();
        }
        private void SealedMark10(float x,float y,float w,float h,int index)
        {
            UiKit.Outline(main,"SealedSlot10_"+index,x+3,y+3,w-6,h-6,UiKit.Danger,2);
            var tag=UiKit.Text(main,"SealedTag10_"+index,"封印",x+6,y+h-30,64,26,15,UiKit.Danger);tag.fontStyle=FontStyles.Bold;tag.textWrappingMode=TextWrappingModes.NoWrap;
        }
        // ---------------------------------------------------------------- in-stage boss readout
        private void DrawModifierChip10(Transform panel,float width)
        {
            if(!InStageView10||ViewState.stage.stageKind!="boss"||string.IsNullOrEmpty(ViewState.stage.modifierId))return;
            bool lifted=ViewState.stage.modifierNullified;string id=ViewState.stage.modifierId;
            // The readout sits in the free band of the left column, between the budget counters and the buttons. (Its first
            // version was a 164 px box lower down, which the previous-hand, handbook and pause buttons covered.) The text
            // shrinks to fit two lines; a click or hover gives the full stage intel.
            var box=UiKit.Frame(panel,"BossModifier10",12,709,width-24,67,Color.Lerp(UiKit.Background,UiKit.Danger,lifted?.04f:.16f),lifted?UiKit.PanelLight:UiKit.Danger);
            // The title row is 30 px for a 16 px face: a row shorter than the line height renders nothing at all in ellipsis mode.
            var title=UiKit.Text(box,"BossModifierName",(lifted?"减益已解除 · ":"首领减益 · ")+NameOf(id),10,0,width-44,30,16,lifted?UiKit.Muted:UiKit.Paper);
            title.fontStyle=FontStyles.Bold;title.textWrappingMode=TextWrappingModes.NoWrap;title.overflowMode=TextOverflowModes.Overflow;
            var body=UiKit.Text(box,"BossModifierText",Description(id),10,27,width-44,38,14,lifted?UiKit.Muted:UiKit.TextColor);
            body.enableAutoSizing=true;body.fontSizeMin=11;body.fontSizeMax=14;body.overflowMode=TextOverflowModes.Ellipsis;body.lineSpacing=-8;
            var open=HitArea073(box,"BossModifierOpen",0,0,width-24,67,()=>{if(!IsBusy)ShowCycle10();});
            Art07AttachTooltip(open,"boss-modifier",NameOf(id),WithBossHint112(Description(id),lifted?null:id),lifted?"已解除":"本关生效",()=>{if(!IsBusy)ShowCycle10();});
        }

        // The stage selector and the chapter intelligence dialog share the same three cards.
        private const float StageWidth16 = 472, StageContent16 = StageWidth16 - 48;
        private float StageHeight16 => 452;

        private void StagePreview10()
        {
            DrawCards11();
            var rules = Surface11(main, "PrepRules16", 1496, 96, 392, 244, "ui_stage_card", UiKit.Paper);
            string budgets = $"每手最多掷 {Session.InitialRolls} 次\n每关 {Session.InitialSubmissions} 次提交\n每次最多提交 {Session.EffectiveCapacity} 颗";
            UiKit.Text(rules, "RulesHeading114", "本局规则", 20, 16, 352, 48, 28, LabelOn11(rules, UiKit.Ink)).fontStyle = FontStyles.Bold;
            UiKit.Text(rules, "PreviewBudgets", budgets, 20, 74, 352, 146, 22, LabelOn11(rules, UiKit.Ink), TextAlignmentOptions.MidlineLeft);
            ChapterStrip16();
            DrawCycleCards10(main, 32, 448, true);
            StageEntryNotes16();
            StartStageButton16();
            BindStageCardsEntrance07();
        }

        private void ChapterStrip16()
        {
            float height = 84, headerH = 30, tickH = 32;
            var strip = Surface11(main, "ChapterStrip16", 32, 352, 1448, height, "ui_section_panel", UiKit.Section(UiKit.Panel));
            int stage = ViewState.stage.stageIndex;
            // v1.1.6 (W7a): in endless mode the eight columns are endless groups around the current one (the group of the
            // stage being previewed), titled "无尽第 c 组" and numbered with the endless stage numbers; the main line keeps
            // its eight chapters. Positions are the run's places either way (group c holds places 24 + 3(c - 1) onwards).
            var current = EndlessView116.Slot(Config, stage);
            bool endless = current != null && current.IsEndless;
            int columns = endless ? 8 : StageTable.MainCycleCount(Config), firstGroup = endless ? EndlessView116.FirstStripGroup(current.endlessGroup, columns) : 0;
            for (int chapter = 0; chapter < columns; chapter++)
            {
                float x = chapter * 181 + 8, tickY = 8 + headerH;
                int firstIndex = endless ? StageTable.IndexOfEndlessStage(Config, (firstGroup + chapter - 1) * 3 + 1) : chapter * 3;
                bool active = stage >= firstIndex && stage < firstIndex + 3;
                Color color = active ? CueOn11(strip, UiKit.Gold) : LabelOn11(strip, UiKit.Muted);
                var title = UiKit.Text(strip, "StageChapter" + chapter, EndlessView116.CycleLabel(Config, firstIndex), x, 8, 165, headerH, 19.5f, color, TextAlignmentOptions.Center);
                title.fontStyle = active ? FontStyles.Bold : FontStyles.Normal;
                for (int within = 0; within < 3; within++)
                {
                    int index = firstIndex + within;
                    Color fill = index == stage ? UiKit.Gold : index < stage ? Color.Lerp(UiKit.Felt, UiKit.Teal, .35f)
                        : within == 2 ? Color.Lerp(UiKit.Felt, UiKit.Danger, .28f) : UiKit.Felt;
                    // The tick names keep the column's place (0-23) so the main line's names stay as they were.
                    int tickId = chapter * 3 + within; var slot = endless ? EndlessView116.Slot(Config, index) : null;
                    var tick = Surface11(strip, "StageTick" + tickId, x + within * 56, tickY, 48, tickH, "ui_frame_block", fill);
                    tick.GetComponent<Image>().pixelsPerUnitMultiplier = 1.6f;
                    var number = NoWrap11(UiKit.Text(tick, "StageTickLabel" + tickId, index < stage ? "✓" : (slot != null ? slot.endlessStage : index + 1).ToString(),
                        0, 0, 48, tickH, UiKit.ReadableSize114(19.5f, 19), LabelOn11(tick), TextAlignmentOptions.Center));
                    // Endless stage numbers can have four digits: they shrink to the tick rather than run over it.
                    float measured = number.GetPreferredValues(number.text).x;
                    if (measured > 44) number.fontSize *= 44 / measured;
                }
                if (active) UiKit.Box(strip, "StageChapterRule" + chapter, x, tickY + tickH + 3, 165, 3, color);
            }
        }

        private void StageEntryNotes16()
        {
            const float width = 352, maxHeight = 612;
            var paper = Surface11(main, "EntryNotes16", 1496, 0, 392, maxHeight, "ui_stage_card", UiKit.Paper);
            var lines = new List<string> { "要调卡牌顺序，请在进关前完成" };
            string Victims(IEnumerable<string> ids) => string.Join("、", ids.Select(id => CardLabel11(id)));
            void Add(string text, Color cue) => lines.Add("<color=" + Hex11(CueOn11(paper, cue)) + ">" + text + "</color>");
            var entry = Session.EntryView();
            string doomed = Victims(ControllerRules.AltarPlan(ViewState.controllers).Select(p => p.Value));
            if (doomed.Length > 0) Add("开始本关时祭坛会摧毁：" + doomed + "。把祭坛放到最右边可以避免。", UiKit.Danger);
            // v1.1.2 (RULES_DELTA 3.5, 8): no boss modifier disables cards by their place, so the order cannot avoid one and
            // the old "调整顺序也许能避开" line is gone.
            if (entry != null && entry.scapegoat) Add(ShopLootView116.ScapegoatNote(entry.scapegoatUsesLeft, false), UiKit.Teal); // v1.1.6 (W7b): a diamond keeps uses
            var label = UiKit.Text(paper, "ControllerOrderWarning", string.Join("\n", lines), 20, 12, width, maxHeight, UiKit.ReadableSize114(19.5f), LabelOn11(paper, UiKit.Ink));
            float textH = Mathf.Ceil(label.GetPreferredValues(label.text, width, 0).y) + 2;
            float panelH = Mathf.Clamp(textH + 24, 58, maxHeight);
            paper.sizeDelta = new Vector2(392, panelH);
            paper.anchoredPosition = new Vector2(1496, panelH - 964);
            if (textH > panelH - 24)
            {
                var content = UiKit.Scroll(paper, "EntryNotesOverflow16", 20, 12, width, panelH - 24, textH);
                label.gameObject.SetActive(false);
                label = UiKit.Text(content, "ControllerOrderWarning", string.Join("\n", lines), 0, 0, width, textH, UiKit.ReadableSize114(19.5f), LabelOn11(paper, UiKit.Ink));
            }
            label.rectTransform.sizeDelta = new Vector2(width, textH);
        }

        private void StartStageButton16()
        {
            bool enabled = !IsBusy && !Session.HasPendingSave;
            // v1.1.6 (W7a): "开始无尽第 N 关" in endless mode.
            var button = UiKit.ActionButton(main, "StartStage", "开始" + EndlessView116.StageLabel(Config, ViewState.stage.stageIndex), 1496, 976, 392, 96, StartPreviewStage07, UiKit.Primary, enabled);
            var label = NoWrap11(button.transform.Find("Label").GetComponent<TextMeshProUGUI>());
            label.fontSize = 34;
            label.fontStyle = FontStyles.Bold;
            UiKit.Role(label, TextRole.PrimaryButton);
            label.color = LabelOn11((Image)button.targetGraphic, enabled ? (Color?)null : label.color, withIcon: enabled);
            float w = Mathf.Ceil(label.GetPreferredValues(label.text).x), arrow = 42;
            // A long endless number shrinks the label so label and arrow stay inside the button (16 units of margin).
            if (w + 10 + arrow > 392 - 16) { label.fontSize *= (392 - 16 - 10 - arrow) / w; w = Mathf.Ceil(label.GetPreferredValues(label.text).x); }
            float x = (392 - w - 10 - arrow) / 2;
            label.rectTransform.anchoredPosition = new Vector2(x, 0);
            label.rectTransform.sizeDelta = new Vector2(w + 2, 89);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            var icon = UiKit.Box(button.transform, "Arrow", x + w + 10, (89 - arrow) / 2, arrow, arrow, label.color).GetComponent<Image>();
            icon.sprite = UiKit.Template("ui_icon_arrow");
            icon.preserveAspect = true;
        }

        private void DrawCycleCards10(Transform parent, float x, float y, bool interactive)
        {
            var view = Session.CycleView();
            var entry = interactive ? Session.EntryView() : null;
            for (int i = 0; i < view.Length; i++)
            {
                var v = view[i];
                bool own = interactive && v.current;
                var p = UiKit.PaperFrame(parent, "CycleCard" + i, x + i * (StageWidth16 + 16), y, StageWidth16, StageHeight16, UiKit.Paper);
                if (v.current) UiKit.Ring(p, "CurrentCycleCard", -4, -4, StageWidth16 + 5, StageHeight16 + 4, UiKit.Gold);
                var kind = v.stageKind == "boss" ? UiKit.Boss : v.stageKind == "pressure" ? UiKit.Pressure : UiKit.Teal;
                UiKit.Box(p, "KindStrip", 24, 16, StageContent16, 4, kind);
                var title = NoWrap11(UiKit.Text(p, "Title", EndlessView116.StageLabel(Config, v.stageIndex), 24, 24, 280, 58, 30, LabelOn11(p, UiKit.Ink))); // v1.1.6 (W7a): "无尽第 N 关" in endless mode
                float titleW = title.GetPreferredValues(title.text).x;
                if (titleW > 278) title.fontSize *= 278 / titleW; // a long endless number stays in its box, left of the kind seal
                title.fontStyle = FontStyles.Bold;
                UiKit.Role(title, TextRole.StageNumber);
                float sealH = 44;
                var stamp = UiKit.Rect(p, "KindSeal", 330, 32, 116, sealH);
                if (v.stageKind != "normal") stamp.localRotation = Quaternion.Euler(0, 0, -6);
                Color cue = CueOn11(p, kind);
                UiKit.Outline(stamp, "StampBorder", 0, 0, 116, sealH, cue, 2);
                UiKit.Text(stamp, "KindTag", v.stageKind == "boss" ? "首领" : v.stageKind == "pressure" ? "高压" : "普通",
                    4, 0, 108, sealH, 19.5f, cue, TextAlignmentOptions.Center);
                UiKit.Box(p, "Rule", 24, 90, StageContent16, 2, Color.Lerp(UiKit.Ink, UiKit.Paper, .65f));
                if (v.stageKind == "pressure") PressureStage16(p, v, own);
                else if (v.stageKind == "boss") BossStage16(p, v, own, entry, !interactive);
                else NormalStage16(p, v, own);
                if (v.cleared)
                {
                    // Keep all body ink legible. Draw the cleared paper wash behind the labels and the status in the free foot.
                    var veil = UiKit.Box(p, "ClearedVeil", 6, 6, StageWidth16 - 12, StageHeight16 - 12, new Color(UiKit.Paper.r, UiKit.Paper.g, UiKit.Paper.b, .5f));
                    veil.SetAsFirstSibling();
                    var done = UiKit.Text(p, "Cleared", "✓ 已通过", 24, StageHeight16 - 58, StageContent16, 46, 19.5f, CueOn11(p, UiKit.Teal));
                    done.fontStyle = FontStyles.Bold;
                }
            }
        }

        private static void StageTarget16(RectTransform card, string target, float y, float h, float font)
        {
            var value = NoWrap11(UiKit.Text(card, "Goal", target, 24, y, StageContent16, h, font, LabelOn11(card, UiKit.Ink)));
            value.fontStyle = FontStyles.Bold;
            UiKit.Role(value, TextRole.BigNumber);
            float measured = value.GetPreferredValues(value.text).x;
            if (measured > StageContent16) value.fontSize *= StageContent16 / measured;
            UiKit.FitNumberInk21(value);
        }

        private void NormalStage16(RectTransform card, CycleStageView v, bool own)
        {
            Color ink = LabelOn11(card, UiKit.Ink);
            UiKit.Text(card, "GoalLabel", "目标分数" + DifficultyTag115, 24, 100, StageContent16, 30, 19.5f, ink);
            StageTarget16(card, CompactScore(tutorial && own ? "50" : v.normalTarget), 130, 82, 44);
            UiKit.Text(card, "Reward", $"过关奖励 {v.normalReward} 金币", 24, 216, StageContent16, 40, 23, ink);
            float y = 268;
            if (!own)
            {
                UiKit.Text(card, "NormalHint", "普通挑战", 24, y, StageContent16, 60, 19.5f, LabelOn11(card, UiKit.Muted));
                return;
            }
            var selected = UiKit.FlatButton(card, "Normal", "✓ 已选择", 24, y, StageContent16, 60, () => ChoosePreview07(false), true, true);
            var face = (Image)selected.targetGraphic;
            face.color = Color.Lerp(UiKit.Paper, UiKit.Gold, .45f);
            selected.transform.Find("Label").GetComponent<TextMeshProUGUI>().color = LabelOn11(face);
        }

        private void PressureStage16(RectTransform card, CycleStageView v, bool own)
        {
            bool risky = own ? PreviewRisk07 : v.risk;
            float y = 100;
            y += PressureOption16(card, "Normal", "普通挑战", v.normalTarget, v.normalReward, y, own, !risky, false) + 8;
            y += PressureOption16(card, "Risk", "高压挑战", v.riskTarget, v.riskReward, y, own, risky, true) + 8;
            string ratio = PlayerNumberFormat.Ratio(ExactScoreMath.Parse(v.riskTarget), ExactScoreMath.Parse(v.normalTarget));
            string hint = v.cleared ? v.risk ? "已完成高压挑战。" : "已按普通挑战通过。"
                : (v.current ? "" : "进关前选择") + $"高压挑战：目标 ×{ratio}，过关奖励 {v.riskReward} 金币（普通 {v.normalReward}）。";
            StageParagraph16(card, "PressureHint", hint, y, UiKit.ReadableSize114(19.5f), LabelOn11(card, UiKit.Muted));
        }

        private float PressureOption16(RectTransform card, string id, string title, string target, int reward, float y, bool interactive, bool selected, bool risk)
        {
            const float inset = 14, w = StageContent16, body = 19.5f;
            string left = "目标 " + CompactScore(target), right = $"奖励 {reward} 金币", info = left + " · " + right;
            bool split = PreferredWidth11(info, body) > w - 2 * inset;
            float h = split ? 142 : 86, titleH = 40;
            Color fill = selected ? Color.Lerp(UiKit.Paper, UiKit.Gold, .45f) : Color.Lerp(UiKit.Paper, UiKit.Ink, .12f);
            RectTransform row;
            Image face;
            if (interactive)
            {
                var button = UiKit.FlatButton(card, id, selected ? "✓ 已选择" : "选择挑战", 24, y, w, h, () => ChoosePreview07(risk), true, selected);
                row = (RectTransform)button.transform;
                face = (Image)button.targetGraphic;
                face.sprite = UiKit.Template("ui_frame_block");
                face.color = fill;
                var state = NoWrap11(row.Find("Label").GetComponent<TextMeshProUGUI>());
                state.fontSize = body;
                state.color = LabelOn11(face);
                state.alignment = TextAlignmentOptions.MidlineRight;
                state.rectTransform.anchoredPosition = new Vector2(w - 190 - inset, -3);
                state.rectTransform.sizeDelta = new Vector2(190, titleH);
            }
            else
            {
                row = Surface11(card, id + "Row", 24, y, w, h, "ui_frame_block", fill);
                face = row.GetComponent<Image>();
            }
            Color ink = LabelOn11(face);
            var heading = NoWrap11(UiKit.Text(row, "OptionTitle", title, inset, 3, 194, titleH, 22, ink, TextAlignmentOptions.MidlineLeft));
            heading.fontStyle = FontStyles.Bold;
            UiKit.Text(row, "OptionInfo", split ? left + "\n" + right : info, inset, titleH + 3, w - 2 * inset, h - titleH - 5, body, ink, TextAlignmentOptions.MidlineLeft);
            if (risk) UiKit.Box(row, "RiskMark", w - 6, 10, 4, h - 20, UiKit.Pressure);
            return h;
        }

        private static float StageParagraph16(RectTransform card, string name, string value, float y, float size, Color color)
        {
            var text = UiKit.Text(card, name, value, 24, y, StageContent16, 1, size, color);
            text.text = WrapParagraph21(text,value,StageContent16);
            float h = Mathf.Ceil(text.GetPreferredValues(text.text, StageContent16, 0).y) + 3;
            text.rectTransform.sizeDelta = new Vector2(StageContent16, h);
            return y + h;
        }

        private void BossStage16(RectTransform p, CycleStageView v, bool own, StageEntryView entry, bool inDialog)
        {
            bool goat = own && entry != null && entry.scapegoat, lifted = v.modifierNullified || goat;
            string target = BossTarget10(v, lifted);
            Color ink = LabelOn11(p, UiKit.Ink), muted = LabelOn11(p, UiKit.Muted);
            float y = StageParagraph16(p, "GoalLabel", target == v.normalTarget ? "目标分数" + DifficultyTag115 : "目标分数" + DifficultyTag115 + "（已含首领减益）", 100, 19.5f, muted);
            float goalH = Line11(36);
            StageTarget16(p, CompactScore(target), y, goalH, 36);
            y += goalH + 2;
            string prefix = lifted ? "首领减益（已解除）· " : "首领减益 · ";
            var tag = NoWrap11(UiKit.Text(p, "ModifierLabel", prefix, 24, y, StageContent16, 50, 19.5f, muted, TextAlignmentOptions.MidlineLeft));
            var name = NoWrap11(UiKit.Text(p, "ModifierName", NameOf(v.modifierId), 24, y, StageContent16, 50, 24, lifted ? muted : CueOn11(p, UiKit.Boss), TextAlignmentOptions.MidlineLeft));
            name.fontStyle = FontStyles.Bold;
            UiKit.Role(name, TextRole.BossName);
            float prefixW = Mathf.Ceil(tag.GetPreferredValues(prefix).x), nameW = Mathf.Ceil(name.GetPreferredValues(name.text).x);
            if (prefixW + nameW > StageContent16)
            {
                float factor = StageContent16 / (prefixW + nameW + 2);
                tag.fontSize *= factor;
                name.fontSize *= factor;
                prefixW = Mathf.Ceil(tag.GetPreferredValues(prefix).x);
            }
            float lineH = Mathf.Max(tag.GetPreferredValues(prefix).y, name.GetPreferredValues(name.text).y) + 4;
            tag.rectTransform.sizeDelta = new Vector2(prefixW, lineH);
            name.rectTransform.anchoredPosition = new Vector2(24 + prefixW, -y);
            name.rectTransform.sizeDelta = new Vector2(StageContent16 - prefixW, lineH);
            y += lineH;
            // v1.1.2 (RULES_DELTA 8, W7 U1): a line "应对：…" (the modifier's hint) follows its effect while the modifier will
            // apply. The paragraphs keep the 19.5-unit body size; only when they would run past the card's foot (the
            // "✓ 已通过" line when cleared) do they step down together, never below 19.5 units as drawn (AX-03).
            string hint = lifted ? "" : BossHint112(v.modifierId);
            string loot = string.IsNullOrEmpty(v.lootKind) ? "终局首领 · 通关即胜利" : "战利品 · " + NameOf(v.lootKind) + "：" + ShortText11(v.lootKind);
            float start = y, foot = StageHeight16 - (v.cleared ? 62 : 24), floor = Body11(13), size = 19.5f;
            for (int step = 0; ; step++)
            {
                y = start;
                float top = y;
                y = StageParagraph16(p, "ModifierText", ShortText11(v.modifierId), y, size, ink);
                StageTooltip16(p, "Modifier", v.modifierId, top, y - top, inDialog);
                if (hint.Length > 0) y = StageParagraph16(p, "ModifierHint", hint, y + 2, size, muted);
                if (goat) y = StageParagraph16(p, "ModifierLift", ShopLootView116.ScapegoatNote(entry.scapegoatUsesLeft, true), y + 2, size, CueOn11(p, UiKit.Teal)); // v1.1.6 (W7b)
                UiKit.Box(p, "LootRule", 24, y + 4, StageContent16, UiKit.Hairline115, Color.Lerp(UiKit.Ink, UiKit.Paper, .65f));
                top = y + 10;
                y = StageParagraph16(p, "Loot", loot, top, size, ink);
                if (!string.IsNullOrEmpty(v.lootKind)) StageTooltip16(p, "Loot", v.lootKind, top, y - top, inDialog);
                if (y <= foot || size <= floor || step > 12) break;
                size = Mathf.Max(floor, size - 1);
            }
        }

        private void StageTooltip16(RectTransform p, string role, string id, float y, float h, bool inDialog)
        {
            // Stage details are hover-only. A plain raycast surface keeps the text out of button navigation.
            var hit = UiKit.Box(p, role + "Details16", 24, y, StageContent16, h, Color.clear, true);
            // The loot text includes the current duplicate policy; boss cues keep their existing rule fallback.
            string extra = role == "Loot" ? Config.Loot(id).details : Details11(id);
            // V1.1.7 (S2, F2): a boss without extra rules has the short sentence as its whole text; it is said once.
            string brief = ShortText11(id);
            Art07AttachTooltip(hit, "stage-" + id, NameOf(id), extra, extra == brief ? "" : brief, null, "", inDialog);
        }

        private void ShowCycle10()
        {
            if (IsBusy) return;
            var view = Session.CycleView();
            if (view.Length == 0) return;
            // v1.1.6 (W7a): "关卡情报 · 无尽第 c 组" for an endless group, whose boss is planned when the group before it ends (10.3-c).
            bool endless = EndlessView116.Slot(Config, view[0].stageIndex)?.IsEndless == true;
            var p = Art07Modal("关卡情报 · " + EndlessView116.CycleLabel(Config, view[0].stageIndex), 150, 170, 1620, 740);
            DrawCycleCards10(p, 86, 96, false);
            // v1.1.2 (RULES_DELTA 3.5, 8): no modifier disables cards by their place, so the dialog no longer asks for a new
            // card order; the boss card above says how to prepare ("应对：…").
            string hint = endless ? "上一组首领关结算时确定本组首领减益。可提前调构筑，或用破咒符、替罪羊解除" : "章初确定首领减益。可提前调构筑，或用破咒符、替罪羊解除";
            UiKit.Text(p, "CycleHint", hint, 86, 560, 1448, 64, 20, LabelOn11(p, UiKit.Muted));
            var close = UiKit.ActionButton(p, "CloseCycle", "知道了", 660, 644, 300, 64, CloseModal, UiKit.Paper);
            close.transform.Find("Label").GetComponent<TextMeshProUGUI>().color = LabelOn11((Image)close.targetGraphic);
        }


        // ---------------------------------------------------------------- texts for new content
        private string ItemSummary10(string itemId,RunState before,RunState after)
        {
            switch(itemId)
            {
                case "I08":return "首领减益已解除";
                case "I09":return "下一次提交得分 ×2";
                case "I10":return "下一次提交全部算蓝色（骰面不变）";
                case "I11":return "第 1 颗锁定骰子朝上的面变成黄金面";
                case "I12":return "本关提交栏 +"+(after.stage.capacity-before.stage.capacity)+" 格";
                // p1.1.1 (W7a): the key ring keeps its remaining uses; choosing the die to unlock is W7b's interaction.
                case "I13":{var left=after.inventory.FirstOrDefault(i=>i.contentId=="I13");return "一颗已锁定的骰子放回了骰池"+(left==null?"（钥匙串已用完）":"（钥匙串还剩 "+left.usesRemaining+" 次）");}
                default:return "";
            }
        }
        private string ItemUnavailable10(OwnedItem item)
        {
            var s=ViewState;var h=s.hand;bool locked=h.hasRolled&&h.orderedLockedIds.Count>0;
            if(item.contentId!="I08"&&ControllerRules.ModifierHas(Config,Session.CurrentModifierId,"NoItems"))return "首领减益“徒手”：本关不能使用道具。";
            switch(item.contentId)
            {
                case "I08":return Session.CurrentModifierId==null?"只能在首领关、减益仍生效时使用。":s.phase!="HandReady"||s.stage.submissionOrdinal!=0||h.rollsUsed!=0?"本关第一次掷骰前才能用。":null;
                case "I09":return h.doubleScore?"本手已经生效。":null;
                case "I10":return !locked?"需要先掷骰并锁定至少 1 颗骰子。":h.blueWave?"本手已经生效。":h.redWave?"本手已经用了红色浪潮。":null;
                case "I11":
                    if(!locked)return "需要先掷骰并锁定至少 1 颗骰子。";
                    var first=h.currentResults.First(r=>r.dieId==h.orderedLockedIds[0]);
                    return s.dice.First(d=>d.dieId==first.dieId).faces.First(f=>f.faceId==first.currentFaceId).isGold?"第 1 颗锁定骰子朝上的面已经是黄金面。":null;
                case "I12":return s.stage.capacity>=(s.isDebug?Config.debug.maxSubmitCapacity:Config.maxSubmitCapacity)?$"提交栏已经是最多的 {(s.isDebug?Config.debug.maxSubmitCapacity:Config.maxSubmitCapacity)} 格。":null;
                case "I13":return !locked?"需要先掷骰并锁定至少 1 颗骰子。":KeyRingState111(); // v1.1.1 (W7b): the session's unlock quote
                default:return null;
            }
        }
        /// <summary>Effect records added by p1.0.0. Returns null for anything older.</summary>
        private string EffectText10(EffectRecord e)
        {
            switch(e.kind)
            {
                case "ModifierNullified":return NameOf(e.sourceId)+"：首领减益已解除";
                // v1.1.6 (W7b, M1B_NOTES 8): a diamond 回收大王's gold on a sale; a diamond 替罪羊 that keeps uses.
                case GameSession.RecycleBonusEffect:case GameSession.ScapegoatKeptEffect:return ShopLootView116.EffectWords(e,NameOf);
                // v1.1.2 (RULES_DELTA 7.3): the stage-wide record is kept for the debug entry only; a formal run disables
                // cards per hand and pays the toll per roll. GoldLost, GoldTaxed and HandDowngraded are no longer made.
                case "ControllerDisabled":return "首领减益："+NameOfInstance10(e.detail)+" 本关失效";
                case "ControllerDisabledForHand":return "首领减益："+NameOfInstance10(e.detail)+" 本手失效";
                case "RollTolled":return (string.IsNullOrEmpty(e.sourceId)?"过路费":NameOf(e.sourceId))+"：−"+(e.oldValue-e.newValue)+" 金币";
                case "GoldSpent":return "一掷千金 −"+(e.oldValue-e.newValue)+" 金币";
                // v1.1 (W09): dice and faces by name ("骰子 1 的第 2 面"), never by D001 / F02.
                case "FaceChanged":
                    {
                        string what=(e.detail??"").Split(':')[0],where=DieFaceName11(e.dieId,e.faceId);
                        string change=what=="pipDelta"||what=="pipSet"?"点数 "+e.oldValue+" → "+e.newValue:what=="color"?(e.newValue==1?"染红":"染蓝")+(e.oldValue==e.newValue?"（已是该色）":""):what=="gold"?(e.newValue==1?"镀金":"去掉黄金")+(e.oldValue==e.newValue?"（无变化）":""):what=="weightDelta"?"权重 "+e.oldValue+" → "+e.newValue+(e.oldValue==e.newValue?"（已到上限）":""):what=="texture"?"纹理变为"+((e.detail??"").EndsWith("smooth")?"光滑":(e.detail??"").EndsWith("rough")?"粗糙":"无")+(e.oldValue==e.newValue?"（无变化）":""):"权重 "+e.oldValue+" → "+e.newValue;
                        return NameOf(e.sourceId)+"："+where+" "+change;
                    }
                case "DieUpgraded":return NameOf(e.sourceId)+" · 完成";
                case "FaceTransformed":return DieFaceName11(e.dieId,e.faceId)+"：骰面点数 "+e.oldValue+" → "+e.newValue;
                case "FaceMirrored":return "镜像："+DieFaceName11(e.dieId,e.faceId)+" 变为 "+e.newValue+" 点"+(e.detail=="red"?"红":"蓝");
                case "DieAdded":return (string.IsNullOrEmpty(e.sourceId)?"":NameOf(e.sourceId)+"：")+"获得"+DieName11(e.dieId);
                case "ItemGranted":return "百宝袋：获得 "+NameOf((e.detail??"").Split(':').LastOrDefault());
                case "ControllerGranted":return "滥竽充数：获得 "+NameOf((e.detail??"").Split(':').LastOrDefault());
                case "ControllerExpired":return "昙花一现加成耗尽，已消失";
                // p1.1.1: every draw of 无心插柳 lands (no "missed" record), and nothing turns a die to glass at stage start.
                case "RandomUpgrade":return "无心插柳："+DieFaceName11(e.dieId,e.faceId)+" 获得 "+NameOf(e.detail);
                case "LootGold":return "战利品折现：+"+e.newValue+" 金币";
                // v1.1.6 (W7a, M3 T-07): in endless mode newValue is the run's cycle 8 + c, named "无尽第 c 组".
                case "BossRerolled":return "贿赂首领："+EndlessView116.RunCycleLabel(Config,e.newValue)+"的减益改为 "+NameOf((e.detail??"").Split(':').LastOrDefault());
                case "InterestCapRaised":
                    return long.TryParse(e.detail,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out long maximum)
                        ? "理财顾问：利息上限提高到每关 +"+PlayerNumberFormat.Gold(maximum)
                        : NameOf("O10")+"："+Config.Service("O10").details;
                default:return null;
            }
        }
        // v1.1 (W09): a card that is no longer owned is described, never shown by its instance id.
        private string NameOfInstance10(string instanceId)=>CardLabel11(instanceId);
        /// <summary>Handbook rows for the p1.0.0 mechanics, shown under the growth page.</summary>
        private string[][] HandbookRules10()
        {
            var rows=new List<string[]>
            {
                new[]{"每章三关",$"普通关、高压关、首领关各一。高压关开始前可以选高压挑战：目标 ×1.5，过关奖励 {Config.stages.First(stage=>stage.riskEnabled).riskReward} 金币（普通 {Config.stages.First(stage=>stage.riskEnabled).normalReward}）。首领关带一个减益，通关后先选战利品，再进商店。"},
                new[]{"首领减益","减益在每章开始时就定好，选关页和商店的“查看本章”都能看到。从本关开始到结算为止生效。替罪羊、破咒符可以解除它，贿赂首领可以重抽。"},
                new[]{"封印","封印骰计 0 分，仍算牌型、颜色、红组和位置"},
                new[]{"失效的卡牌","首领减益可以让一张卡牌本手失效：没有技能、附魔不触发，也不能被百变模仿复制；仍然占栏位，仍然计入控制欲和草根逆袭的张数。下一手重新抽。"},
                new[]{"战利品与赠礼",$"首领关通关后先选战利品：按种类可以拿 1 到 3 件，也可以整组折现 {Config.lootGoldValue} 金币。杂货郎、铁匠铺每家商店各送一次三选一。"},
                new[]{"骰面权重","权重越高，越容易掷出这一面。灌铅、配重和镀金可提高权重，上限 "+Config.maxFaceWeight+"\n"+WeightMarkHint114},
                // p1.1.1: 抛光匠 left this group (it grows with the run's best hand now); 无心插柳 rewrites at settlement.
                new[]{"骰面养成","点金手、表里同色、潜移默化、见五成群、二三其德、灌铅、养精蓄锐、移花接木在提交计分后永久改写骰面；拔苗助长、大事化小、无心插柳在每关结算时改写。"},
            };
            // v1.1.6 (W7a): in endless mode the boss of the group of the next stage, as the cycle panel shows it (the session's
            // CycleView reads the group's plan); the main line keeps its chapter plan below.
            if(ViewState?.endless==true&&ViewState.stage!=null)
            {
                var boss=Session.CycleView().FirstOrDefault(v=>v.stageKind=="boss"&&!string.IsNullOrEmpty(v.modifierId));
                if(boss!=null)rows.Add(new[]{"本组首领 · "+NameOf(boss.modifierId),WithBossHint112(ShortText11(boss.modifierId)+"　"+(string.IsNullOrEmpty(boss.lootKind)?"终局首领 · 通关即胜利":"战利品："+NameOf(boss.lootKind)+"："+ShortText11(boss.lootKind)),boss.modifierId)});
            }
            else if(ViewState?.cycles!=null&&ViewState.stage!=null)
            {
                int cycle=Math.Min(ViewState.cycles.Count-1,(ViewState.stage.stageIndex+(ViewState.stage.settled?1:0))/3);
                // v1.1.2 (W7 U1): the boss of this chapter with its hint on a line of its own.
                if(cycle>=0){var plan=ViewState.cycles[cycle];rows.Add(new[]{"本章首领 · "+NameOf(plan.modifierId),WithBossHint112(ShortText11(plan.modifierId)+"　"+(string.IsNullOrEmpty(plan.lootKind)?"终局首领 · 通关即胜利":"战利品："+NameOf(plan.lootKind)+"："+ShortText11(plan.lootKind)),plan.modifierId)});}
            }
            return rows.ToArray();
        }
    }
}
