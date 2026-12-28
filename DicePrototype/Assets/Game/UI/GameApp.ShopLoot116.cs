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
    // v1.1.6 work package W7b (docs/specs/v116/briefs/W7B_SHOP_LOOT.md): the shop and the boss loot draw what the session
    // says about duplicates (DuplicateCardView, RULES_DELTA 8): a tag inside the rarity frame of every card on offer whose
    // copies are held ("已有 1 张", "购买即合成钻石" / "选择即合成钻石", "已有钻石") and a border along the card's edge, static for
    // one-star copies and flowing for a card that merges when it is taken; the merge it would trigger in its hover and
    // details; the merge and the diamond upgrade as they happen (the copies fly to the card that stays, which turns into a
    // diamond); the diamond upgrade's picker with each candidate before and after. Fixed geometry in the theme's palette.
    // Nothing here decides what can be bought or works out a merge: ShopLootView116 holds the words, the session the data.
    public sealed partial class GameApp
    {
        /// <summary>The session's message when a card does not fit (slots or the ten-card limit; RULES_DELTA 3-f lifts it for a merge).</summary>
        private const string RowFull116 = "普通卡牌栏位或总张数已满，可先出售卡牌。";

        /// <summary>The session's reminder data of a card on offer in the state on screen (unsold offers only; RULES_DELTA 8).</summary>
        private DuplicateCardView DuplicateOf116(string offerId)
        {
            if (ViewState == null || Session == null || string.IsNullOrEmpty(offerId) || ViewState.phase != "Shop") return null;
            return Session.DuplicateCardViewsIn(ViewState).FirstOrDefault(v => v != null && v.offerId == offerId);
        }
        /// <summary>The merge a card on offer would trigger, in words (null when it does not merge).</summary>
        private ShopLootView116.MergeLines MergeLines116(ShopOffer offer)
        {
            if (offer == null || offer.category != "controller" || offer.sold) return null;
            var view = DuplicateOf116(offer.offerId);
            if (view == null || !view.wouldMerge) return null;
            return ShopLootView116.Preview(Config, ViewState.controllers, view, CardCopy116(offer.contentId, 2)?.effect, EnchantShort, !string.IsNullOrEmpty(offer.groupId));
        }
        /// <summary>Puts the reminder of a card on offer on its face (not for a sold card or a closed loot group).</summary>
        private void ReminderFace116(CardFace13 face, ShopOffer offer, bool closed)
        {
            face.reminderTag = null; face.reminderLevel = ReminderLevel116.None;
            if (offer == null || offer.sold || closed || offer.category != "controller") return;
            var view = DuplicateOf116(offer.offerId);
            face.reminderLevel = ShopLootView116.Level(view);
            face.reminderTag = ShopLootView116.Tag(view, !string.IsNullOrEmpty(offer.groupId));
        }

        // ---------------------------------------------------------------- the tag and the border
        // Swiss uses the same grey for Teal and Muted. Use ink for Held there, retaining grey for DiamondOnly.
        private Color HeldAccent116 => ThemeId11 == "swiss" ? UiKit.Ink : UiKit.Teal;
        private Color ReminderFill116(CardFace13 card)
        {
            Color fill = card.reminderLevel == ReminderLevel116.Merge ? UiKit.Gold :
                card.reminderLevel == ReminderLevel116.Held ? HeldAccent116 : UiKit.Muted;
            return card.disabled ? Dim13(fill) : fill;
        }
        /// <summary>
        /// The reminder tag in a row of its own under the name, inside the rarity frame (Shop and Table sizes; the picture
        /// below takes the rest): a chip in the case's colour (teal for held copies, gold for a merge, the muted tone for a
        /// diamond only) with its words at the 16-pixel floor. Returns the height it takes.
        /// </summary>
        private float ReminderTag116(Transform t, CardFace13 card, float x, float y, float w)
        {
            float size = UiKit.ReadableSize114(19.5f, 16), h = Mathf.Ceil(size * 1.3f) + 6;
            Color fill = ReminderFill116(card);
            float chipW = Mathf.Min(w, Mathf.Ceil(PreferredWidth11(card.reminderTag, size)) + 20);
            var chip = Surface11(t, "ReminderTag116", x + (w - chipW) * .5f, y + 1, chipW, h, "ui_chip_label", fill);
            var image = chip.GetComponent<Image>();
            var label = NoWrap11(UiKit.Text(chip, "ReminderTagLabel116", card.reminderTag, 0, 0, chipW, h, size, LabelOn11(image), TextAlignmentOptions.TopLeft));
            label.fontStyle = FontStyles.Bold;
            if (GlyphBox11(label, out var ink))
            {
                var frame = FrameInsets11(image);
                float room = chipW - frame.x - frame.z - 4;
                if (ink.width > room) { label.characterHorizontalScale = Mathf.Max(.82f, room / ink.width); GlyphBox11(label, out ink); }
                // The words' ink is centred on the chip's paper.
                float cx = frame.x + (chipW - frame.x - frame.z) * .5f, cy = frame.w + (h - frame.w - frame.y) * .5f;
                label.rectTransform.anchoredPosition = new Vector2(cx - ink.center.x, ink.center.y - cy);
            }
            return h + 3;
        }
        /// <summary>
        /// The reminder border along the card's edge, over the outer band of its own frame: held one-star copies a static
        /// teal outline; a card that merges a thicker gold band between two ink hairlines with light running round it
        /// (ReminderShimmer116, unscaled time, so every presentation speed shows it; still under reduced motion). Drawn last,
        /// it takes no clicks.
        /// </summary>
        private void ReminderBorder116(Transform card, CardFace13 face, float w, float h)
        {
            var level = face.reminderLevel;
            if (level != ReminderLevel116.Held && level != ReminderLevel116.Merge) return;
            bool merge = level == ReminderLevel116.Merge;
            float line = Mathf.Max(merge ? 5f : 3f, (merge ? 3f : 2f) * UiKit.Hairline115), hair = UiKit.Hairline115;
            var root = UiKit.Rect(card, "ReminderBorder116", 0, 0, w, h);
            if (!merge)
            {
                UiKit.Outline(root, "Edge", 0, 0, w, h, HeldAccent116, line);
                if (ThemeId11 == "swiss" || ThemeId11 == "deco")
                    UiKit.Outline(root, "Contrast", line, line, w - 2 * line, h - 2 * line,
                        ThemeId11 == "swiss" ? UiKit.Paper : UiKit.Ink, hair);
                return;
            }
            // The merge's gold band runs between two ink hairlines, so it stands out on a gold card frame too (deco, sancai).
            UiKit.Outline(root, "InkOuter", 0, 0, w, h, UiKit.Ink, hair);
            UiKit.Outline(root, "Edge", hair, hair, w - 2 * hair, h - 2 * hair, UiKit.Gold, line);
            UiKit.Outline(root, "InkInner", hair + line, hair + line, w - 2 * (hair + line), h - 2 * (hair + line), UiKit.Ink, hair);
            var light = UiKit.Rect(root, "ReminderShimmer116", hair, hair, w - 2 * hair, h - 2 * hair);
            var bars = new RectTransform[4];
            for (int i = 0; i < 4; i++) bars[i] = UiKit.Box(light, "Light" + i, 0, 0, 1, 1, Alpha14(UiKit.Paper, .9f));
            UiKit.Component<ReminderShimmer116>(light.gameObject).Configure(bars, w - 2 * hair, h - 2 * hair, line, reduced || UiKit.ReducedMotion);
        }

        // ---------------------------------------------------------------- the merge and the diamond upgrade as they happen
        private readonly Dictionary<string, Rect> mergeFrom116 = new Dictionary<string, Rect>(StringComparer.Ordinal);
        /// <summary>A rectangle of the main view in design units (top-left origin), from its corners on the screen.</summary>
        private Rect DesignRect116(RectTransform r)
        {
            var corners = new Vector3[4]; r.GetWorldCorners(corners);
            var a = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[1])); var b = ScreenToDesign(RectTransformUtility.WorldToScreenPoint(null, corners[3]));
            return new Rect(a.x, a.y, b.x - a.x, b.y - a.y);
        }
        /// <summary>Before a purchase or claim is sent: where each held card is drawn (the copies of a merge fly from there).</summary>
        private void RememberMergeSources116(SessionCommand cmd)
        {
            mergeFrom116.Clear();
            if (cmd == null || cmd.kind != CommandKind.Buy || ViewState?.phase != "Shop") return;
            foreach (var c in ViewState.controllers)
            {
                var r = FindTransactionRect07("Controller_" + c.instanceId);
                if (r != null) mergeFrom116[c.instanceId] = DesignRect116(r);
            }
        }
        /// <summary>The receipt of a merge or a diamond upgrade in the committed state's effects; null for any other purchase.</summary>
        private string MergeSummary116(RunState after)
            => after == null ? null : ShopLootView116.MergeReceipt(Config, after.lastEffects, NameOf, EnchantShort) ?? ShopLootView116.UpgradeReceipt(after.lastEffects, NameOf);
        /// <summary>The receipt also stays a moment as a notice once the shop is idle again (every speed, "立即" too).</summary>
        private void QueueMergeNotice116(SessionCommand cmd, CommandResult result, RunState after)
        {
            if (cmd == null || cmd.kind != CommandKind.Buy || result == null || result.duplicate) return;
            string text = MergeSummary116(after);
            if (!string.IsNullOrEmpty(text)) QueueNotice07(text);
        }
        /// <summary>A card standing in for one of the copies while they fly (a tile, or the card on offer at its size). It
        /// takes no clicks and reads as an offer, so its value is the copy's own.</summary>
        private RectTransform MergeStandIn116(Transform parent, string name, ControllerInstance card, Rect at, bool tile)
        {
            var copy = card.Clone(); copy.instanceId = "merge-stand-in-" + card.instanceId;
            var face = new CardFace13 { contentId = copy.definitionId, instance = copy, enchantment = copy.enchantmentId };
            var b = DrawCard13(parent, name, at.x, at.y, at.width, at.height, face, tile ? CardSize13.Tile : CardSize13.Shop, null, false);
            var group = UiKit.Component<CanvasGroup>(b.gameObject); group.alpha = 1; group.blocksRaycasts = false; group.interactable = false;
            return (RectTransform)b.transform;
        }
        private static void PlaceAt116(RectTransform view, Rect from, Rect to, float f)
        {
            float scale = Mathf.Lerp(1, Mathf.Min(to.width / Mathf.Max(1, from.width), to.height / Mathf.Max(1, from.height)), f);
            var centre = Vector2.Lerp(from.center, to.center, f);
            view.localScale = new Vector3(scale, scale, 1);
            view.anchoredPosition = new Vector2(centre.x - from.width * scale * .5f, -(centre.y - from.height * scale * .5f));
        }
        /// <summary>The normal timings of the merge (seconds; Fast halves them, reduced motion and Instant drop the flight).</summary>
        public const float MergeFlyStart116 = .08f, MergeFlyEnd116 = .50f, MergeFlashEnd116 = .78f, MergeDuration116 = .80f, UpgradeFlashStart116 = .05f, UpgradeDuration116 = .45f;
        /// <summary>
        /// A purchase or claim that merged (ControllersMerged) or upgraded a card (ControllerDiamondUpgraded): the copies
        /// fly from where they were drawn (the other held copy from its tile, the card taken from the shelf or the loot) to
        /// the tile of the card that stays, a gold flash, and the real diamond tile appears where they meet; a caption says
        /// what merged. An upgrade has one card and does not fly. The run is already committed: this only draws stand-ins
        /// over the redrawn shop, so skipping (or "立即", which never starts it) leaves the same screen as watching it.
        /// </summary>
        private bool BeginMergeTransaction116(SessionCommand cmd, CommandResult result, RunState before, RunState after)
        {
            var effects = (IEnumerable<EffectRecord>)result?.receipt?.effects ?? after.lastEffects;
            var merged = effects.FirstOrDefault(e => e != null && e.kind == "ControllersMerged");
            var upgraded = effects.FirstOrDefault(e => e != null && e.kind == "ControllerDiamondUpgraded");
            if (merged == null && upgraded == null) return false;
            string keptId = merged != null ? (merged.detail ?? "").Split(':')[0] : upgraded.detail;
            var target = FindTransactionRect07("Controller_" + keptId);
            var kept = before.controllers.FirstOrDefault(c => c.instanceId == keptId);
            if (target == null || kept == null) { CompleteTransactionVisual07(); return true; }
            Rect to = DesignRect116(target);
            var root = UiKit.Rect(transactionReadout07, "MergeMotion116", 0, 0, 1920, 1080);
            var rootGroup = UiKit.Component<CanvasGroup>(root.gameObject); rootGroup.alpha = 1; rootGroup.blocksRaycasts = false; rootGroup.interactable = false;
            var flights = new List<KeyValuePair<RectTransform, Rect>>();
            var keptView = MergeStandIn116(root, "MergeKept116", kept, to, true);
            if (merged != null)
            {
                var gone = (merged.detail ?? "").Split(':').Skip(1).ToArray();
                for (int i = 0; i < gone.Length; i++)
                {
                    var held = before.controllers.FirstOrDefault(c => c.instanceId == gone[i]);
                    Rect from; RectTransform view;
                    if (held != null)
                    {
                        from = mergeFrom116.TryGetValue(held.instanceId, out var r) ? r : to;
                        view = MergeStandIn116(root, "MergeFly116_" + i, held, from, true);
                    }
                    else
                    {
                        // The card taken: its offer is still drawn where it was (sold, or not chosen in a closed loot group).
                        var offer = before.shop?.offers.FirstOrDefault(o => o.offerId == cmd.offerId);
                        var card = FindTransactionRect07("Offer_" + cmd.offerId);
                        from = card != null ? DesignRect116(card) : to;
                        view = offer?.controller == null ? null : MergeStandIn116(root, "MergeFly116_" + i, offer.controller, from, false);
                    }
                    if (view != null) flights.Add(new KeyValuePair<RectTransform, Rect>(view, from));
                }
            }
            string head = merged != null ? (MergeSummary116(after) ?? "").Split(new[] { " · " }, StringSplitOptions.None)[0] : ShopLootView116.UpgradeReceipt(effects, NameOf);
            var caption = MergeCaption116(root, head, to);
            var flash = UiKit.Rect(root, "MergeFlash116", to.x, to.y, to.width, to.height);
            UiKit.Outline(flash, "Ring", 0, 0, to.width, to.height, UiKit.Gold, 4);
            var flashGroup = UiKit.Component<CanvasGroup>(flash.gameObject); flashGroup.alpha = 0;
            flash.pivot = new Vector2(.5f, .5f); flash.anchoredPosition = new Vector2(to.center.x, -to.center.y);
            bool fly = merged != null;
            float flyStart = fly ? MergeFlyStart116 : 0, flyEnd = fly ? MergeFlyEnd116 : UpgradeFlashStart116, flashEnd = fly ? MergeFlashEnd116 : UpgradeDuration116 - .05f, total = fly ? MergeDuration116 : UpgradeDuration116;
            bool still = reduced;
            Action<float> tick = time =>
            {
                float f = still ? 1 : Mathf.SmoothStep(0, 1, Mathf.InverseLerp(flyStart, flyEnd, time));
                float fade = still ? Mathf.InverseLerp(0, total, time) : Mathf.InverseLerp(flyEnd, flashEnd, time);
                foreach (var flight in flights) { PlaceAt116(flight.Key, flight.Value, to, f); flight.Key.GetComponent<CanvasGroup>().alpha = 1 - fade; }
                keptView.GetComponent<CanvasGroup>().alpha = 1 - fade;
                flashGroup.alpha = time < flyEnd ? 0 : 1 - fade;
                float grow = still ? 1 : 1 + .18f * fade; flash.localScale = new Vector3(grow, grow, 1);
                caption.GetComponent<CanvasGroup>().alpha = time >= total ? 0 : 1;
            };
            transactionMotion07.Begin(fly ? "merge116" : "diamond_upgrade116", total, 0, false, fast, reduced, CompleteTransactionVisual07, tick, halfFast: true);
            transactionMotion07.TrackReveal(target, flyEnd, Mathf.Max(.05f, flashEnd - flyEnd));
            return true;
        }
        /// <summary>The caption while the copies merge: "三张 少数派 合成钻石 少数派" ("少数派 升为钻石"), in the build row right of its
        /// last card when the row has the room before the items, otherwise just above the card that stays.</summary>
        private RectTransform MergeCaption116(RectTransform root, string text, Rect to)
        {
            float size = UiKit.ReadableSize114(22, 16), w = Mathf.Min(1400, Mathf.Ceil(PreferredWidth11(text, size)) + 40), h = Mathf.Ceil(size * 1.46f) + 20;
            float x = Mathf.Clamp(to.center.x - w * .5f, 24, 1896 - w), y = Mathf.Max(24, to.y - h - 12);
            float rowEnd = to.xMax;
            foreach (var c in ViewState.controllers) { var tile = FindTransactionRect07("Controller_" + c.instanceId); if (tile != null) rowEnd = Mathf.Max(rowEnd, DesignRect116(tile).xMax); }
            var items = FindTransactionRect07("OwnedItemsTitle");
            float limit = items != null ? DesignRect116(items).xMin - 16 : S14.build.xMax - 16;
            if (rowEnd + 16 + w <= limit) { x = rowEnd + 16; y = to.center.y - h * .5f; }
            var panel = UiKit.Frame(root, "MergeCaption116", x, y, w, h, UiKit.Paper, UiKit.Gold);
            var label = NoWrap11(UiKit.Text(panel, "MergeCaptionText116", text, 0, 0, w, h, size, LabelOn11(panel, UiKit.Ink), TextAlignmentOptions.Center));
            label.fontStyle = FontStyles.Bold;
            UiKit.Component<CanvasGroup>(panel.gameObject).alpha = 1;
            return panel;
        }

        // ---------------------------------------------------------------- the diamond upgrade's picker (RULES_DELTA 4-d)
        private int diamondPage116;
        private string diamondPageKey116;
        public int DiamondUpgradePage116 => diamondPage116;
        /// <summary>The top of the loot panel's cash-out row when the group is a diamond upgrade: at the panel's foot, so the
        /// candidates have the panel's height.</summary>
        private static float DiamondCashY116(Rect area) => area.height - 60 - 18;
        private const float DiamondTileW116 = 100, DiamondTileH116 = 104, DiamondArrow116 = 32, DiamondButton116 = 180;
        private float DiamondColumn116(float width) => Mathf.Floor((width - (12 + DiamondTileW116 + 12) - (8 + DiamondArrow116 + 8) - (DiamondTileW116 + 12) - (16 + DiamondButton116 + 12)) * .5f);
        private float DiamondHeadSize116 => UiKit.ReadableSize114(19.5f, 16);
        private float DiamondBodySize116 => UiKit.ReadableSize114(20, 16);
        /// <summary>
        /// The candidates of a diamond upgrade, one row each: the card now (a tile) with its one-star effect, an arrow, the
        /// same card as a diamond with the catalog's diamond effect, and its button. Every held one-star card is a candidate,
        /// unique cards too (the session's offers). Rows never overlap: as many as fit, the rest on pages.
        /// </summary>
        private void DrawDiamondUpgrade116(RectTransform panel, ShopGroup group, ShopOffer[] choices, Rect area, List<RectTransform> cards)
        {
            string key = ViewState.shop.generationId + "/" + group.groupId;
            if (diamondPageKey116 != key) { diamondPageKey116 = key; diamondPage116 = 0; }
            float left = 24, width = area.width - 48, top = ShopHead14 + 8, bottom = DiamondCashY116(area) - 12, gap = 8;
            if (choices.Length == 0)
            {
                var none = UiKit.Text(panel, "LootOnlyCash15", ShopLootView116.NoCandidate, 64, 190, area.width - 128, 90, 24, LabelOn11(panel), TextAlignmentOptions.Center);
                none.text = BalancedLines11(none, none.text, area.width - 128);
                return;
            }
            float column = DiamondColumn116(width), rowH = DiamondTileH116 + 16;
            var measure = UiKit.Text(panel, "DiamondMeasure116", "", 0, 0, column, 10, DiamondBodySize116, Color.clear);
            foreach (var o in choices)
                foreach (int star in new[] { 1, 2 })
                {
                    string effect = CardCopy116(o.contentId, star)?.effect ?? "";
                    float body = Mathf.Ceil(measure.GetPreferredValues(effect, column, 0).y) + 2;
                    rowH = Mathf.Max(rowH, 10 + Line11(DiamondHeadSize116) + 2 + body + 10);
                }
            measure.gameObject.SetActive(false);
            rowH = Mathf.Ceil(rowH);
            int perPage = Mathf.Max(1, Mathf.FloorToInt((bottom - top + gap) / (rowH + gap)));
            int pages = Mathf.Max(1, Mathf.CeilToInt(choices.Length / (float)perPage));
            diamondPage116 = Mathf.Clamp(diamondPage116, 0, pages - 1);
            var shown = choices.Skip(diamondPage116 * perPage).Take(perPage).ToArray();
            for (int i = 0; i < shown.Length; i++) cards.Add(DiamondRow116(panel, shown[i], group, left, top + i * (rowH + gap), width, rowH, column));
            if (pages <= 1) return;
            // Pages: at the right end of the cash-out row.
            float y = DiamondCashY116(area), right = area.width - 24;
            ShopButton14(panel, "DiamondNext116", "›", right - 60, y, 60, 60, () => { diamondPage116 = Math.Min(pages - 1, diamondPage116 + 1); Refresh(); }, diamondPage116 < pages - 1 && !IsBusy, null, 26); right -= 60 + 8;
            string pageText = "第 " + (diamondPage116 + 1) + "/" + pages + " 页"; float pw = ShopLabelWidth14(pageText, 19.5f);
            FitLine13(panel, "DiamondPage116", pageText, right - pw, y + (60 - Line11(19.5f)) * .5f, pw, 19.5f, LabelOn11(panel), TextAlignmentOptions.Center, false); right -= pw + 8;
            ShopButton14(panel, "DiamondPrev116", "‹", right - 60, y, 60, 60, () => { diamondPage116 = Math.Max(0, diamondPage116 - 1); Refresh(); }, diamondPage116 > 0 && !IsBusy, null, 26);
        }
        private RectTransform DiamondRow116(RectTransform panel, ShopOffer offer, ShopGroup group, float x, float y, float w, float h, float column)
        {
            bool unselected = group.closed && !offer.sold;
            var owned = ViewState.controllers.FirstOrDefault(c => c.instanceId == offer.targetInstanceId);
            var card = owned ?? new ControllerInstance { definitionId = offer.contentId, instanceId = offer.targetInstanceId ?? offer.offerId };
            var row = Surface11(panel, "Product_" + offer.offerId, x, y, w, h, "ui_frame_block", UiKit.Paper);
            Color ink = LabelOn11(row, UiKit.Ink), muted = LabelOn11(row, PaperMuted071);
            float tileY = (h - DiamondTileH116) * .5f, cx = 12;
            // L7 changes only the star. Give the comparison copy its own id so that DrawCard13
            // cannot resolve its growth from the live source. Inspect only the currently held side.
            void DrawComparison(string name, int star, float left)
            {
                bool held = owned != null && owned.star == star;
                var shown = card;
                if (!held)
                {
                    shown = card.Clone();
                    shown.star = star;
                    shown.instanceId = (star == 1 ? "one-star-preview-" : "diamond-preview-") + card.instanceId;
                }
                var face = new CardFace13 { contentId = shown.definitionId, instance = shown, enchantment = shown.enchantmentId };
                Action inspect = held ? () => { if (!IsBusy) ShowController(owned, false); } : (Action)null;
                var tile = DrawCard13(row, name, left, tileY, DiamondTileW116, DiamondTileH116, face, CardSize13.Tile, inspect, held && !IsBusy);
                if (held) Art07AttachTooltip(tile, owned.instanceId, NameOf(owned.definitionId), ShortText11(owned.definitionId), "", inspect);
                else if (tile.TryGetComponent<Art07HoverTip>(out var stale))
                {
                    // Buttons are pooled. A row can switch which side has the live tooltip.
                    stale.show = null;
                    stale.hide = null;
                }
            }
            DrawComparison("DiamondBefore116", 1, cx);
            cx += DiamondTileW116 + 12;
            bool unique = CardFaceView116.IsUnique(Config, card.definitionId);
            DiamondColumnText116(row, "Before", ShopLootView116.BeforeHeading + (unique ? " · " + CardFaceView116.UniqueWord : ""), CardCopy116(card.definitionId, 1)?.effect, cx, column, h, ink, muted);
            cx += column + 8;
            var arrow = UiKit.Box(row, "DiamondArrow116", cx, (h - DiamondArrow116) * .5f, DiamondArrow116, DiamondArrow116, muted).GetComponent<Image>();
            arrow.sprite = UiKit.Template("ui_icon_arrow"); arrow.preserveAspect = true; arrow.raycastTarget = false;
            cx += DiamondArrow116 + 8;
            DrawComparison("DiamondAfter116", 2, cx);
            cx += DiamondTileW116 + 12;
            DiamondColumnText116(row, "After", ShopLootView116.AfterHeading, CardCopy116(card.definitionId, 2)?.effect, cx, column, h, ink, muted);
            string reason = offer.sold ? null : ShopAvailability14(offer);
            bool can = !offer.sold && !unselected && string.IsNullOrEmpty(reason) && !IsBusy && !Session.HasPendingSave;
            string word = offer.sold ? "已升级" : unselected ? "未选" : string.IsNullOrEmpty(reason) ? "升为钻石" : reason;
            ShopButton14(row, "Buy_" + offer.offerId, word, w - 12 - DiamondButton116, (h - 60) * .5f, DiamondButton116, 60, () => Art07BuyOffer(offer), can);
            var alpha = UiKit.Component<CanvasGroup>(row.gameObject);
            // The unchosen comparisons remain on screen with live numbers. Keep the value
            // strips readable against the rarity rings while making the selected row stand out.
            alpha.alpha = unselected ? .65f : 1f; alpha.interactable = !unselected; alpha.blocksRaycasts = !unselected;
            return row;
        }
        private void DiamondColumnText116(RectTransform row, string id, string heading, string effect, float x, float width, float h, Color ink, Color muted)
        {
            float headSize = DiamondHeadSize116, headH = Line11(headSize);
            var title = FitLine13(row, "Diamond" + id + "Title116", heading, x, 10, width, headSize, muted, TextAlignmentOptions.MidlineLeft, true);
            var body = UiKit.Text(row, "Diamond" + id + "Effect116", effect ?? "", x, 10 + headH + 2, width, Mathf.Max(1, h - headH - 22), DiamondBodySize116, ink, TextAlignmentOptions.TopLeft);
            body.textWrappingMode = TextWrappingModes.Normal; Marks119(body, new NumberMarks119(CueOn11(row, PaperHeading118)));
            body.text = WrapLines21(body, effect ?? "", width, int.MaxValue) ?? effect ?? "";
            body.rectTransform.sizeDelta = new Vector2(width, Mathf.Ceil(body.GetPreferredValues(body.text, width, 0).y) + 2);
            title.rectTransform.sizeDelta = new Vector2(width, headH);
        }
    }

    /// <summary>
    /// v1.1.6 (W7b): the light that runs round the border of a card that merges when it is taken: one bar on each side,
    /// moving clockwise on unscaled time (so the "快速" and "立即" speeds show it as well), still under reduced motion.
    /// Decorative only: the bars take no clicks and nothing waits for them.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class ReminderShimmer116 : MonoBehaviour
    {
        public const float Period = 1.6f, Length = .3f, StillPhase = .35f;
        private RectTransform[] bars;
        private float width, height, line;
        private bool still;
        public float Phase { get; private set; }
        public bool Still => still;
        public void Configure(RectTransform[] lights, float w, float h, float thickness, bool reduce)
        {
            bars = lights; width = w; height = h; line = thickness; still = reduce;
            foreach (var bar in bars) { var image = bar.GetComponent<Image>(); if (image != null) image.raycastTarget = false; }
            Apply(still ? StillPhase : Mathf.Repeat(Time.unscaledTime / Period, 1));
        }
        private void Update() { if (!still && bars != null) Apply(Mathf.Repeat(Time.unscaledTime / Period, 1)); }
        /// <summary>One bar per side at phase <paramref name="t"/> (0..1), each a third of its side, clipped to the side.</summary>
        private void Apply(float t)
        {
            Phase = t;
            void Bar(int i, bool horizontal, float side, float start, float fixedAt)
            {
                float a = Mathf.Clamp(start, 0, side), b = Mathf.Clamp(start + Length * side, 0, side), size = Mathf.Max(0, b - a);
                var r = bars[i]; r.gameObject.SetActive(size > .5f);
                r.anchoredPosition = horizontal ? new Vector2(a, -fixedAt) : new Vector2(fixedAt, -a);
                r.sizeDelta = horizontal ? new Vector2(size, line) : new Vector2(line, size);
            }
            float along(float side) => t * (1 + Length) * side - Length * side;
            Bar(0, true, width, along(width), 0);                                         // top, left to right
            Bar(1, false, height, along(height), width - line);                           // right, top to bottom
            Bar(2, true, width, width - along(width) - Length * width, height - line);    // bottom, right to left
            Bar(3, false, height, height - along(height) - Length * height, 0);           // left, bottom to top
        }
    }
}
