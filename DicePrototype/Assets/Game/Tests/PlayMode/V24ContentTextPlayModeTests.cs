using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        // Fixed expectations come from CONTENT_REWRITES, the W10 wording overrides and P0Config p1.1.0.
        // These tests deliberately do not use the formatter or runtime configuration as the text oracle.
        // V1.1.8 (TEXT_GUIDE): every sentence below was rewritten and is written out here again.
        // p1.1.1 (W9a): C51 (a bonus card now) and U01 (two faces at one price) carry the p1.1.1 wording of tools/v111_config.py.
        private const string StaffShort24 = "加成 +1；每家店第一次卖出卡牌后再 +0.8。";
        // p1.1.3: the altar no longer destroys cards, so the note stops naming it (TEST_CHANGES T-UI-15).
        private const string StaffRules24 = "卡牌自毁不算卖出；越靠后的章买到，起步越高；“百变模仿”与这张卡共用成长"; // V1.1.7 (S2, F2): the growth cards say so
        private const string BlueShort24 = "提交里没有红骰时，得分 ×3。";
        private const string WaveShort24 = "本手提交的骰子全部算红色。";
        private const string WaveRules24 = "锁定骰子后才能用；只影响本手计分，骰面颜色不变；每手只能用一种浪潮";
        private const string SlotShort24 = "道具栏 +1 格，最多 5 格。";
        private const string SlotRules24 = "";
        private const string SmoothShort24 = "这一面变光滑，对面更难掷出。";
        private const string SmoothRules24 = "标准六面骰的对面从 16.7% 降到 13.3%；对面的概率 ×0.8，其余各面 ×1.04"; // p1.1.7 (RULES_DELTA v117; N1-E 6): a die may have eight faces

        [UnityTest] public IEnumerator PLAY_V24_TX06_ShopOffersAndOwnedDetailsDisplayApprovedContent()
        {
            var fixture = ShopBoundaryFixture();
            fixture.shop.offers.Clear();
            fixture.controllers.Clear();
            fixture.inventory.Clear();
            var owned = BoundaryController(fixture, "C51");
            fixture.controllers.Add(owned);
            string wave = BoundaryItem(fixture, "I01");
            var cases = new[]
            {
                (id:"C51", category:"controller", name:"人员流动", price:4, brief:StaffShort24, rules:StaffRules24),
                (id:"C02", category:"controller", name:"蓝色疯狂", price:7, brief:BlueShort24, rules:""),
                (id:"I01", category:"consumable", name:"红色浪潮", price:1, brief:WaveShort24, rules:WaveRules24), // p1.1.1: 1 gold (was 2)
                (id:"O01", category:"service", name:"扩充道具栏", price:2, brief:SlotShort24, rules:SlotRules24),
                (id:"U01", category:"die_upgrade", name:"光滑骰面", price:1, brief:SmoothShort24, rules:SmoothRules24)
            };
            foreach (var sample in cases) AddBoundaryOffer(fixture, sample.id, sample.category, sample.id);
            yield return W14Load(fixture);
            string state = StateJson();
            byte[] save = File.ReadAllBytes(app.SaveLocation);
            foreach (var sample in cases)
            {
                bool card = sample.category == "controller";
                yield return PageToOffer14(sample.id);
                var row = FindActive<RectTransform>((card ? "Offer_" : "Product_") + sample.id);
                CheckContent24(row, "Buy_" + sample.id + "/Price", sample.price.ToString());
                if (card) CheckContent24(row, "ShortText11", sample.id == "C51" ? "每家店首次卖卡 +0.8" : "提交里没有红骰");
                yield return CheckOfferTip24(card ? row : row.Find("Inspect"), sample.name, sample.brief,
                    sample.rules, retired: sample.id == "C02" ? "非空提交没有有效红面时，整手得分×3。" : null,
                    cardId: card ? sample.id : null);
                if (sample.id == "U01")
                {
                    yield return OpenBoundaryOffer(sample.id);
                    Assert.That(app.FacePickStep14, Is.EqualTo("S1"));
                    yield return VisibleTargetClick("CancelFacePick14");
                    continue;
                }
                yield return OpenBoundaryOffer(sample.id);
                yield return Art073Settle(.2f);
                var dialog = FindActive<RectTransform>("Dialog");
                CheckContent24(dialog, "DialogTitle", sample.name);
                CheckEffect119(dialog.Find("OfferDetail/Viewport/Content"), "SkillBody", sample.brief, sample.name); // V1.1.9: the sentence in parts
                if (sample.rules.Length > 0)
                    CheckContent24(dialog, "OfferDetail/Viewport/Content/" + (card ? "Rules114Body" : "Rules118Body"), sample.rules.Replace("；",""));
                var scroll = dialog.Find("OfferDetail").GetComponent<ScrollRect>();
                scroll.verticalNormalizedPosition = 0;
                Canvas.ForceUpdateCanvases();
                if (card)
                {
                    string printed = RenderedContent24(dialog, "OfferDetail/Viewport/Content/PriceBody");
                    Assert.That(printed, Does.Contain(PrintedContent24("价格 " + sample.price)));
                    Assert.That(printed, Does.Contain(PrintedContent24("你有 200 金币")));
                }
                else CheckContent24(dialog, "OfferDetail/Viewport/Content/PriceBody", sample.price + " 金币（你有 200）");
                Click("CloseDialog");
            }
            yield return LegacyVisibleClick07(Button("Controller_" + owned.instanceId));
            yield return Art073Settle(.2f);
            var held = FindActive<RectTransform>("Dialog");
            CheckEffect119(held.Find("ControllerDetail/Viewport/Content"), "SkillBody", StaffShort24, "staff");
            CheckContent24(held, "ControllerDetail/Viewport/Content/Rules114Body", StaffRules24.Replace("；",""));
            Click("CloseDialog");
            var inventoryButton = Button("ShopItem_" + wave);
            yield return CheckOfferTip24(inventoryButton.transform, "红色浪潮", WaveShort24, WaveRules24, existingState: "卖出得 1 金币");
            yield return LegacyVisibleClick07(inventoryButton);
            yield return Art073Settle(.2f);
            var item = FindActive<RectTransform>("Dialog");
            CheckEffect119(item.Find("ItemDetail/Viewport/Content"), "SkillBody", WaveShort24, "wave");
            CheckContent24(item, "ItemDetail/Viewport/Content/Rules118Body", WaveRules24.Replace("；",""));
            Click("CloseDialog");
            Assert.That(StateJson(), Is.EqualTo(state));
            CollectionAssert.AreEqual(save, File.ReadAllBytes(app.SaveLocation));
            yield return PageToOffer14("O01");
            yield return BuyBoundaryOffer("O01");
            Assert.That(app.Session.State.gold, Is.EqualTo(198));
            Assert.That(app.LastTransactionSummary07, Is.EqualTo("已购买 扩充道具栏（−2 金币）"));
        }

        [UnityTest] public IEnumerator PLAY_V114_TEXT03_ConsumableHoverShowsThreeRulesAndClickShowsTheInteraction()
        {
            var fixture = ShopBoundaryFixture();
            fixture.shop.offers.Clear();
            fixture.inventory.Clear();
            var cases = new[] {
                (id:"I10", name:"蓝色浪潮", rules:WaveRules24, extra:"“首当其冲”的那颗也算蓝色"),
                (id:"I13", name:"钥匙串", rules:"朝上的面不变，还能投掷就能重掷；没用完的次数一直留着，用完才空出道具栏；有“回心转意”时，先用它的免费次数", extra:"")
            };
            foreach (var item in cases)
            {
                AddBoundaryOffer(fixture,item.id,"consumable",item.id);
                string instance = BoundaryItem(fixture,item.id);
                if (item.id == "I13") fixture.inventory.Single(i => i.instanceId == instance).usesRemaining = 3;
            }
            yield return W14Load(fixture);
            foreach (var item in cases)
            {
                var definition = app.Config.Consumable(item.id);
                Assert.That(definition.details, Is.EqualTo(item.rules + (item.extra.Length == 0 ? "" : "；" + item.extra)), item.id);
                string rows = definition.details.Replace("；", "");
                yield return PageToOffer14(item.id);
                var row = FindActive<RectTransform>("Product_" + item.id);
                yield return CheckOfferTip24(row.Find("Inspect"),item.name,definition.shortText,item.rules,retired:item.extra);
                yield return OpenBoundaryOffer(item.id);
                yield return Art073Settle(.2f);
                CheckEffect119(FindActive<RectTransform>("Dialog").Find("OfferDetail/Viewport/Content"),"SkillBody",definition.shortText,item.name);
                CheckContent24(FindActive<RectTransform>("Dialog"),"OfferDetail/Viewport/Content/Rules118Body",rows);
                Click("CloseDialog");
                string instance = fixture.inventory.Single(i => i.contentId == item.id).instanceId;
                var held = Button("ShopItem_" + instance);
                yield return CheckOfferTip24(held.transform,item.name,definition.shortText,item.rules,retired:item.extra);
                yield return LegacyVisibleClick07(held);
                yield return Art073Settle(.2f);
                CheckEffect119(FindActive<RectTransform>("Dialog").Find("ItemDetail/Viewport/Content"),"SkillBody",definition.shortText,item.name);
                var held24=FindActive<ScrollRect>("ItemDetail");held24.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
                CheckContent24(FindActive<RectTransform>("Dialog"),"ItemDetail/Viewport/Content/Rules118Body",rows);
                Click("CloseDialog");
            }
        }

        [UnityTest] public IEnumerator PLAY_V24_TX06_HandUpgradePreservesPriceLevelsAndActualMultiplier()
        {
            var fixture = ShopBoundaryFixture();
            fixture.shop.offers.Clear();
            fixture.handLevels.Single(h => h.handId == "pair").level = 2;
            AddBoundaryOffer(fixture, "pair", "hand_upgrade", "pair");
            yield return W14Load(fixture);
            // pair starts at x2.00 (p1.1.5: x2.5), gains x0.75 (p1.1.5: x1) per level and costs its base price + shop.upgradePricePerExistingLevel per
            // existing level: 2 + 2 x 1 = 4 in p1.1.1 (RULES_DELTA 3.1; it was 2 + 2 x 2 = 6).
            string price = (app.Config.Hand("pair").baseUpgradePrice + 2 * app.Config.shop.upgradePricePerExistingLevel).ToString();
            // p1.1.5 (RULES_DELTA 2.3; TEST_CHANGES T-040): pair starts at x2.5 and gains x1 per level, so level 2 -> 3 is
            // x4.5 -> x5.5 (p1.1.4: x3.5 -> x4.25, +0.75 per level); the values are read from the configuration.
            var pair = app.Config.Hand("pair");
            string preview = "升到 3 级 · ×" + PlayerNumberFormat.Ratio(pair.baseMult100 + 2L * pair.incrementPerLevel100, 100)
                + " → ×" + PlayerNumberFormat.Ratio(pair.baseMult100 + 3L * pair.incrementPerLevel100, 100);
            // p1.1.1 (W7a; RULES_DELTA 3.1): hands go up to level 12 (was 8); the value is read from the configuration.
            string effect = "整局有效。每升 1 级，牌型倍率 +" + PlayerNumberFormat.Ratio(pair.incrementPerLevel100, 100) + "，最高 " + pair.maxLevel + " 级。";
            var row = FindActive<RectTransform>("Product_pair");
            CheckContent24(row, "Buy_pair/Price", price);
            yield return CheckOfferTip24(row.Find("Inspect"), "一对", preview, effect);
            yield return OpenBoundaryOffer("pair");
            yield return Art073Settle(.2f);
            var dialog = FindActive<RectTransform>("Dialog");
            CheckContent24(dialog, "DialogTitle", "一对");
            // V1.1.8 (DEEP_PAGES 4): the page says the change itself, shows the levels as steps and what the hand is.
            // V1.1.9: the number before and the number after are two blocks.
            CheckContent24(dialog, "OfferDetail/Viewport/Content/SkillBody", "升到 3 级，牌型倍率"); string[] change = preview.Substring(preview.IndexOf('×')).Split(new[] { " → " }, StringSplitOptions.None);
            CheckContent24(dialog, "OfferDetail/Viewport/Content/SkillBodyFrom", change[0]); CheckContent24(dialog, "OfferDetail/Viewport/Content/SkillBodyTo", change[1]);
            for (int step = 0; step < 4; step++) CheckContent24(dialog, "OfferDetail/Viewport/Content/LevelStep118_" + step + "/Value", "×" + PlayerNumberFormat.Ratio(pair.baseMult100 + (2L + step) * pair.incrementPerLevel100, 100));
            Assert.That(dialog.Find("OfferDetail/Viewport/Content/Rules118Body").GetComponent<TextMeshProUGUI>().text, Does.Contain("每升 1 级，牌型倍率 +" + PlayerNumberFormat.Ratio(pair.incrementPerLevel100, 100) + "，最高 " + pair.maxLevel + " 级"));
            var scroll = dialog.Find("OfferDetail").GetComponent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            CheckContent24(dialog, "OfferDetail/Viewport/Content/PriceBody", price + " 金币（你有 200）");
            Assert.That(app.Session.State.handLevels.Single(h => h.handId == "pair").level, Is.EqualTo(2));
        }

        [UnityTest] public IEnumerator PLAY_V24_TX06_DiceShopAndRewardDetailsUseTheirOwnTerms()
        {
            var shop = ShopBoundaryFixture();
            var candidate = shop.shop.offers.First(o => o.category == "new_die" && string.IsNullOrEmpty(o.groupId));
            yield return W14Load(shop);
            yield return OpenBoundaryOffer(candidate.offerId);
            yield return Art073Settle(.2f);
            var detail = FindActive<RectTransform>("Dialog");
            CheckContent24(detail, "DialogTitle", "购买骰子");
            CheckContent24(detail, "CandidateNotice", "拖动旋转查看六个面");
            var rules = detail.GetComponentsInChildren<TextMeshProUGUI>().Single(t => t.name == "CandidateRules");
            // p1.1.3 (RULES_DELTA 4): a full set of dice replaces one (TEST_CHANGES T-UI-11).
            CheckContent24(rules.transform.parent, rules.name, "买 1 颗新骰子，永久加入骰池。每店有 2 颗可选满 8 颗时要换掉 1 颗，换掉的不退钱");
            CheckContent24(detail, "ConfirmPurchase/Label", "花 " + candidate.basePrice + " 金币购买");
            Click("CloseDialog");

            var loot = LootShop24("L4");
            var upgrade = UpgradeQuote24(loot, "LOOT", "U01");
            yield return W14Load(loot);
            yield return LegacyVisibleClick07(Button("Product_" + upgrade.offerId));
            yield return Art073Settle(.2f);
            detail = FindActive<RectTransform>("Dialog");
            CheckContent24(detail, "DialogTitle", "光滑骰面");
            CheckEffect119(detail.Find("OfferDetail/Viewport/Content"), "SkillBody", SmoothShort24, "smooth");
            CheckContent24(detail, "OfferDetail/Viewport/Content/Rules118Body", SmoothRules24.Replace("；",""));
            CheckContent24(detail, "ConfirmPurchase/Label", "免费领取");
            Click("CloseDialog");

            var gift = LootShop24("L5");
            var freeDie = GroupOffers24(gift).First(o => o.category == "new_die");
            yield return W14Load(gift);
            yield return LegacyVisibleClick07(Button("Product_" + freeDie.offerId));
            yield return Art073Settle(.2f);
            detail = FindActive<RectTransform>("Dialog");
            CheckContent24(detail, "DialogTitle", "领取骰子");
            int dice = gift.dice.Count(d => d.lifetime == "permanent");
            CheckContent24(detail, "Source", "领取后：骰子 " + dice + " → " + (dice + 1) + " 颗（提交栏仍是 " + app.Session.EffectiveCapacity + " 格）");
            CheckContent24(detail, "CandidateNotice", "拖动旋转查看六个面");
            CheckContent24(detail, "ConfirmPurchase/Label", "免费领取");
            var giftRules = detail.GetComponentsInChildren<TextMeshProUGUI>().SingleOrDefault(t => t.name == "CandidateRules");
            if (giftRules != null) Assert.That(giftRules.text, Does.Not.Contain("每店有 2 颗可选"));
        }

        [UnityTest] public IEnumerator PLAY_V24_TX07_LongShelfTooltipsShowEveryGlyphAndLeaveTheCardClickable()
        {
            var shop = ShopBoundaryFixture();
            shop.shop.offers.Clear();
            shop.gold = 0;
            AddBoundaryOffer(shop, "long-card", "controller", "C07");
            AddBoundaryOffer(shop, "long-service", "service", "O08");
            yield return W14Load(shop);
            var card = app.Config.Controller("C07");
            var service = app.Config.Service("O08");
            foreach (int scale in new[]{100})
            {
                RefreshLayout11();
                yield return W11Settle();
                foreach (var sample in new[]{
                    (row:"Offer_long-card", child:"", name:card.displayName, brief:card.shortText, rules:card.details, state:"无附魔"),
                    (row:"Product_long-service", child:"Inspect", name:service.displayName, brief:service.shortText, rules:service.details, state:"还差 " + service.baseBuyPrice)
                })
                {
                    var row = FindActive<RectTransform>(sample.row);
                    var anchor = sample.child.Length == 0 ? row : row.Find(sample.child);
                    yield return CheckOfferTip24(anchor, sample.name, sample.brief, sample.rules, existingState:sample.state,
                        cardId: sample.child.Length == 0 ? card.id : null,
                        whileOpen:(tip, pointer) =>
                        {
                            var area=V06ScreenRect(tip);
                            float pad=24*app.canvas.scaleFactor-.6f;
                            Assert.That(area.xMin,Is.GreaterThanOrEqualTo(pad));
                            Assert.That(area.yMin,Is.GreaterThanOrEqualTo(pad));
                            Assert.That(area.xMax,Is.LessThanOrEqualTo(Screen.width-pad));
                            Assert.That(area.yMax,Is.LessThanOrEqualTo(Screen.height-pad));
                            foreach(var label in tip.GetComponentsInChildren<TextMeshProUGUI>(false))
                            {
                                Assert.That(label.isTextTruncated,Is.False,label.name);
                                foreach(var glyph in W11bGlyphRects(label))
                                    Assert.That(Art073Inside(glyph,area,1),Is.True,label.name+" "+glyph+" outside "+area);
                            }
                            var hits = new List<RaycastResult>();
                            EventSystem.current.RaycastAll(pointer,hits);
                            Assert.That(hits,Is.Not.Empty);
                            Assert.That(hits.Any(hit=>hit.gameObject.transform.IsChildOf(tip)),Is.False);
                            var button=hits[0].gameObject.GetComponentInParent<Button>();
                            Assert.That(button,Is.EqualTo(anchor.GetComponent<Button>()));
                            ExecuteEvents.Execute(button.gameObject,pointer,ExecuteEvents.pointerClickHandler);
                        });
                    Assert.That(DialogLabel("DialogTitle"),Is.EqualTo(sample.name));
                    Click("CloseDialog");
                }
            }
        }

        private IEnumerator CheckOfferTip24(Transform anchor, string title, string brief, string rules,
            string retired = null, string existingState = null, Action<RectTransform,PointerEventData> whileOpen = null, string cardId = null)
        {
            Assert.That(anchor, Is.Not.Null, title);
            Assert.That(anchor.GetComponent<Art07HoverTip>(), Is.Not.Null, title);
            var rect = (RectTransform)anchor;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, title);
            Assert.That(hits[0].gameObject.GetComponentInParent<Art07HoverTip>(), Is.EqualTo(anchor.GetComponent<Art07HoverTip>()), title);
            ExecuteEvents.Execute(anchor.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            yield return new WaitForSecondsRealtime(.45f);
            Canvas.ForceUpdateCanvases();
            var tip = FindActive<RectTransform>("ContentTooltip");
            if (cardId != null)
            {
                var copy = JsonUtility.FromJson<ContextCatalog114>(Resources.Load<TextAsset>("Data/CardText114").text)
                    .cards.Single(c => c.id == cardId);
                // V1.1.9: the name alone, its rarity a tag; the effect in parts.
                CheckContent24(tip,"Name",title); Assert.That(Tags119(tip), Is.Not.Empty, cardId);
                CheckEffect119(tip,"Description",copy.effect,cardId);
                // UiKit pools the tooltip and retains inactive rows from the preceding card.
                var activeLabels = tip.GetComponentsInChildren<TextMeshProUGUI>(false);
                Assert.That(activeLabels.Count(label => label.transform.parent == tip &&
                    label.name.StartsWith("Tip114_", StringComparison.Ordinal)), Is.EqualTo(copy.tips.Length), cardId);
                for (int i=0;i<copy.tips.Length;i++) CheckContent24(tip,"Tip114_"+i,copy.tips[i]);
                if (copy.more.Length > 0) CheckContent24(tip,"More","点开看详情");
                else Assert.That(activeLabels.Any(label => label.name == "More"), Is.False, cardId);
                if (retired != null) Assert.That(string.Join("",activeLabels.Select(x => x.text)), Does.Not.Contain(retired));
                Assert.That(activeLabels.Any(label => label.name == "Enchantment114"), Is.False,
                    cardId + ": unenchanted stock prints no enchantment badge");
            }
            else
            {
                CheckContent24(tip, "Name", title);
                // V1.1.9 (DEV_PLAN C): the sentence in parts (a change as the number before and the number after), then a row a rule, then
                // how it stands now: in reach, sold, what it brings.
                int arrow = brief.IndexOf(" → ", StringComparison.Ordinal);
                if (arrow < 0) CheckEffect119(tip, "Description", brief, title);
                else
                {
                    int number = brief.LastIndexOf(' ', arrow - 1) + 1;
                    CheckContent24(tip, "Description", brief.Substring(0, number).TrimEnd(' ', '·')); CheckContent24(tip, "DescriptionFrom", brief.Substring(number, arrow - number)); CheckContent24(tip, "DescriptionTo", brief.Substring(arrow + 3));
                }
                string Rows(string start) => string.Concat(tip.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t.transform.parent == tip && t.name.StartsWith(start, StringComparison.Ordinal)).Select(t => RenderedContent24(tip, t.name)));
                string state = Rows("Standing119"), copy = Rows("Tip114_") + state;
                Assert.That(copy, Does.Contain(PrintedContent24(rules.Replace("；", ""))), title);
                Assert.That(copy, Does.Not.Contain(PrintedContent24(brief)), title + " says its sentence once");
                if (!string.IsNullOrEmpty(retired)) Assert.That(copy, Does.Not.Contain(PrintedContent24(retired)), title);
                if (existingState != null) Assert.That(state, Does.Contain(PrintedContent24(existingState)), title);
            }
            whileOpen?.Invoke(tip, pointer);
            ExecuteEvents.Execute(anchor.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            yield return new WaitForSecondsRealtime(.10f);
            Assert.That(HasActive("ContentTooltip"), Is.False, title);
        }

        private static string PrintedContent24(string value) => new string(value.Where(PrintedCharacter24).ToArray());

        private static void CheckContent24(Transform scope, string path, string expected)
        {
            Assert.That(RenderedContent24(scope, path), Is.EqualTo(PrintedContent24(expected)), scope.name + "/" + path);
        }

        private static string RenderedContent24(Transform scope, string path)
        {
            var node = scope.Find(path);
            Assert.That(node, Is.Not.Null, scope.name + "/" + path);
            var text = node.GetComponent<TextMeshProUGUI>();
            Assert.That(text != null && text.isActiveAndEnabled, Is.True, scope.name + "/" + path);
            text.ForceMeshUpdate();
            if (!string.IsNullOrWhiteSpace(text.text))
                Assert.That(text.color.a * text.canvasRenderer.GetInheritedAlpha(), Is.GreaterThan(.05f), path);
            Assert.That(text.isTextTruncated, Is.False, path);
            var clip = new Rect(0, 0, Screen.width, Screen.height);
            var scroll = text.GetComponentInParent<ScrollRect>();
            if (scroll != null) clip = V06ScreenRect(scroll.viewport);
            var glyphs = text.textInfo.characterInfo.Take(text.textInfo.characterCount)
                .Where(c => c.isVisible && c.color.a > 0 && PrintedCharacter24(c.character));
            return new string(glyphs.Where(c => clip.Overlaps(GlyphArea24(text.transform, c))).Select(c => c.character).ToArray());
        }
    }
}
