using System.Collections.Generic;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Presentation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.7 N1 (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md, N1-A, N1-B): the run's trait on the player's screens. Its words come
    // from TraitView117 and its numbers from the rules; it is in no card list, so nothing here looks it up by an instance id.
    public sealed partial class GameApp
    {
        /// <summary>The name of the source of a step, a bonus entry or an event: "特性·卡名" for the trait, else the name of the
        /// card, item or boss effect as before.</summary>
        private string SourceName117(string sourceId, string contentId)
            => TraitView117.IsTrait(sourceId) ? TraitView117.SourceName(Config, sourceId, contentId) : NameOf(contentId);

        /// <summary>The highest pip among the dice held, for the handbook's rows (0 without a run: the rules read it as 6).</summary>
        private int HighestPip117 => ViewState == null || ViewState.dice.Count == 0 ? 0 : ViewState.dice.Max(d => Config.MaxPip(d));

        /// <summary>The abilities that triggered in a score, each once, the trait first under its own name. A held card with the
        /// trait's ability is listed besides it only when that card triggered as well.</summary>
        private IEnumerable<string> TriggeredNames117(ScoreBreakdown b)
        {
            var ids = b.triggeredControllerIds.AsEnumerable();
            var trait = b.triggeredSourceIds.Any(TraitView117.IsTrait) ? b.sourceStars?.FirstOrDefault(s => TraitView117.IsTrait(s.emitterId)) : null;
            if (trait != null)
            {
                yield return SourceName117(trait.emitterId, trait.abilityId);
                if (!b.sourceStars.Any(s => s.abilityId == trait.abilityId && s.emitterId != trait.emitterId && b.triggeredSourceIds.Contains(s.emitterId)))
                    ids = ids.Where(id => id != trait.abilityId);
            }
            foreach (string id in ids) yield return NameOf(id) + (id == "C158" && b.repeatedScoresCounted == 0 ? BoomerangCount116(b) : "");
        }

        /// <summary>How many sources acted in the last hand: "生效 3 张", or "生效 3 项" in a run with a trait, which the rules count
        /// among them and which is no card (N1B B3).</summary>
        private string ActedCount117(int count) => "生效 " + count + (HasTrait117 ? " 项" : " 张");

        // ---------------------------------------------------------------- the trait card (N1-B)
        /// <summary>What a trait is, in one line: the first line of its hover and of its details.</summary>
        public const string TraitRule117 = "整局有效，不占栏位，不能卖";
        /// <summary>The trait card's object on the play, preview, shop, loot and result pages.</summary>
        public const string TraitCardName117 = "TraitCard117";
        private bool HasTrait117 => ControllerRules.HasTrait(ViewState?.trait);
        /// <summary>The plate and the line round it: the shop's service plaque (S1), not a card's paper and rarity frame.</summary>
        private static Color TraitPlate117 => Color.Lerp(UiKit.Ink, UiKit.Gold, .14f);
        private static Color TraitEdge117 => Color.Lerp(UiKit.Ink, UiKit.Gold, .65f);

        /// <summary>The trait as the hover and the details read a card: its card at one star, its own state, the source id
        /// "TRAIT". Null without a trait. Never put in a list of cards.</summary>
        private ControllerInstance TraitItem117()
            => !HasTrait117 ? null : new ControllerInstance { instanceId = ControllerRules.TraitSourceId, definitionId = ViewState.trait.definitionId, state = ViewState.trait.state };
        /// <summary>The face of the trait card. A trait that grows prints what it reads now (halved while a boss halves growth),
        /// as a held card does; the others print their card's fixed words.</summary>
        private CardFace13 TraitFace117()
            => new CardFace13 { contentId = ViewState.trait.definitionId, trait = true, value = TraitView117.Reading(Config, ViewState.trait, GrowthHalved111) };

        /// <summary>
        /// The trait at the left end of "我的卡牌". It is a button that opens its details and nothing else: it has no drag handlers,
        /// no number and no price, and a dragged card looks only at the places of cards, so none can be put left of it. Its rect is
        /// registered under the source id, so the performance marks and lifts it like a card.
        /// </summary>
        private Button DrawTraitCard117(Transform parent, float x, float y, float w, float h, CardSize13 size, bool inDialog = false)
        {
            var b = DrawCard13(parent, TraitCardName117, x, y, w, h, TraitFace117(), size, ShowTrait117, !IsBusy);
            controllerRects[ControllerRules.TraitSourceId] = (RectTransform)b.transform;
            string id = ViewState.trait.definitionId;
            Art07AttachTooltip(b, ControllerRules.TraitSourceId, TraitView117.Name(Config, id), TraitRule117, ShortText11(id), ShowTrait117, inDialog: inDialog);
            return b;
        }
        private void ShowTrait117()
        {
            if (IsBusy || !HasTrait117) return;
            PageBackFromBuild119(); CardDetails114(TraitItem117(), null, false);
        }

        /// <summary>The trait's plate in place of the card paper, as large as the paper that a card of this size shows inside its
        /// shadow; returns the area its content keeps to.</summary>
        private static Rect TraitPaper117(Button b, float w, float h, bool tile)
        {
            var face = (Image)b.targetGraphic; var plate = UiKit.Template("ui_frame_block");
            if (plate != null) { face.sprite = plate; face.type = Image.Type.Sliced; }
            face.pixelsPerUnitMultiplier = 2; face.color = TraitPlate117;
            var paper = tile ? new Rect(1, 1, w - 4, h - 4) : new Rect(3, 3, w - 9, h - 10);
            face.rectTransform.anchoredPosition = new Vector2(paper.x, -paper.y); face.rectTransform.sizeDelta = paper.size;
            var ring = UiKit.Ring(b.transform, "TraitEdge117", paper.x, paper.y, paper.width, paper.height, TraitEdge117).GetComponent<Image>(); ring.pixelsPerUnitMultiplier = tile ? 2 : 1;
            float pad = tile ? 4 : 7;
            return new Rect(paper.x + pad, paper.y + pad, paper.width - 2 * pad, paper.height - 2 * pad);
        }
        /// <summary>The tag "特性": in one line, or its two characters under each other where the row is only a tile wide.</summary>
        private static Rect TraitTag117(Transform card, bool stacked, System.Func<Vector2, Vector2> place)
            => CardTag116(card, "Trait", stacked ? TraitView117.Word.Insert(1, "\n") : TraitView117.Word, UiKit.Gold, UiKit.Ink, place);

        /// <summary>The trait in the shop's build row, a tile's size: the tag down the left side, its picture, its reading over
        /// the picture's foot when it grows, its name.</summary>
        private void DrawTraitTile117(Transform t, CardFace13 card, Rect inner, string title)
        {
            var frame = (Image)t.GetComponent<Button>().targetGraphic;
            var name = FitLine13(t, "Name", title, inner.x, 0, inner.width, 20, LabelOn11(frame, UiKit.TextColor), TextAlignmentOptions.Center, true);
            if (title.Length > 1 && GlyphBox11(name, out var ink) && ink.width > inner.width)
            {
                name.characterSpacing = -Mathf.Min(6, (ink.width - inner.width) * 100 / (name.fontSize * (title.Length - 1)));
                if (GlyphBox11(name, out ink) && ink.width > inner.width) name.characterHorizontalScale = inner.width / ink.width;
            }
            float bottom = inner.yMax, nameH = GlyphBox11(name, out ink) ? ink.height : 0, over = 0;
            if (nameH > 0) bottom = inner.yMax - nameH - 3;
            // N1C: a style with a thick panel frame leaves a low row (comic, deco); in a 720p window the tag then reached into the
            // name. What is missing comes from the plate's padding: up to 4 units above the tag, then up to 2 under the name.
            var tag = TraitTag117(t, true, s => { over = Mathf.Max(0, inner.y + 1 + s.y + 1 - (inner.yMax - 1 - nameH)); return new Vector2(inner.x + 1, inner.y + 1 - Mathf.Min(over, 4)); });
            if (nameH > 0) { float drop = Mathf.Clamp(over - 4, 0, 2); CenterLabelInk24(name, inner.yMax - nameH - 1 + drop, inner.yMax - 1 + drop); }
            float x = tag.xMax + 3, w = inner.xMax - 1 - x, top = inner.y + 1, art = Mathf.Min(w, bottom - top);
            var box = new Rect(x + (w - art) * .5f, top + (bottom - top - art) * .5f, art, art);
            UiKit.Outline(t, "TraitArt117", box.x, box.y, box.width, box.height, TraitEdge117, UiKit.Hairline115);
            CardArt13(t, card, box.x + 1, box.y + 1, art - 2, true);
            string value = TileValue114(DynamicValue114(card)); if (string.IsNullOrEmpty(value)) return;
            const float strip = 22; float y = box.yMax - strip;
            var number = TileInk114(BadgeTint114(card.value, false), out var band);
            UiKit.Box(t, "TileValue114", box.x, y, box.width, strip, band);
            var label = NoWrap11(UiKit.Text(t, "State", value, box.x, y, box.width, strip, 19.5f, number, TextAlignmentOptions.Center));
            label.fontStyle = FontStyles.Bold;
            if (GlyphBox11(label, out var digits) && digits.width > box.width - 3) label.characterHorizontalScale = (box.width - 3) / digits.width;
            CenterLabelInk24(label, y, box.yMax);
        }
    }
}
