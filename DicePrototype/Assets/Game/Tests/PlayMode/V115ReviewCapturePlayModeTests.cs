using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UObj = UnityEngine.Object;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.5 independent review round 1 (evidence/v115/review/round1-d8f2debd.md):
    /// - F02, V115-A01 / A02: the three new cards' art in every style where the player meets it: the play row's compact card,
    ///   the shop shelf and the card detail.
    /// - F05, V115-U01: scatter is an upgradable hand on the shop shelf, and scatter and the colours (a hand-multiplier term)
    ///   in the 牌型精研 loot.
    /// Each case asserts what it shows and saves the screens to artifacts/cache/v115/review-captures/&lt;width&gt;x&lt;height&gt;/
    /// for the reviewer; run at 1920x1080 and 1280x720.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static readonly string[] NewCards115 = {"C159", "C160", "C161"};
        private static string Capture115Folder
        {
            get
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v115", "review-captures", Screen.width + "x" + Screen.height));
                Directory.CreateDirectory(dir); return dir;
            }
        }

        private IEnumerator Shot115(string name, bool redraw = true)
        {
            bool clean = GameApp.CleanCapture11; GameApp.CleanCapture11 = true;
            try
            {
                if (redraw) app.Refresh();
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();
                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                try { Assert.That(texture.width, Is.EqualTo(Screen.width)); File.WriteAllBytes(Path.Combine(Capture115Folder, name + ".png"), texture.EncodeToPNG()); }
                finally { UObj.Destroy(texture); }
            }
            finally { GameApp.CleanCapture11 = clean; }
        }

        private Sprite Illustration115(string id) => (Sprite)typeof(GameApp).GetMethod("ContentSprite071", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, new object[]{id});

        /// <summary>The illustration the current style draws for the card: its own picture, never the default's in a style with art.</summary>
        private Sprite ExpectedIllustration115(string theme, string id)
        {
            var sprite = Illustration115(id);
            Assert.That(sprite, Is.Not.Null, theme + " " + id);
            Assert.That(sprite.texture.name, Is.EqualTo("illustration_" + id).IgnoreCase, theme + " " + id);
            if (theme != GameTheme.DefaultId)
                Assert.That(sprite, Is.Not.SameAs(app.contentIcons.Single(s => string.Equals(s.name, "illustration_" + id, StringComparison.OrdinalIgnoreCase))), theme + " draws its own " + id);
            return sprite;
        }

        /// <summary>An image under <paramref name="root"/> draws <paramref name="sprite"/>, whole, inside <paramref name="frame"/>.</summary>
        private static void DrawnInside115(Transform root, Sprite sprite, Rect frame, string at)
        {
            var images = root.GetComponentsInChildren<Image>(false).Where(i => i.sprite == sprite && i.gameObject.activeInHierarchy && i.color.a > .5f).ToArray();
            Assert.That(images, Is.Not.Empty, at + ": the picture is drawn");
            foreach (var image in images)
            {
                var box = V06ScreenRect(image.rectTransform);
                Assert.That(box.width > 4 && box.height > 4, Is.True, at + ": a visible picture, " + box);
                Assert.That(box.xMin >= frame.xMin - 1 && box.xMax <= frame.xMax + 1 && box.yMin >= frame.yMin - 1 && box.yMax <= frame.yMax + 1, Is.True,
                    at + ": the picture " + box + " stays in " + frame);
            }
        }

        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V115_A01_NewCardArtInThePlayRowTheShopShelfAndTheDetailOfEveryStyle()
        {
            yield return WithStyles22(() => Run());

            IEnumerator Run()
            {
                GameApp.CleanCapture11 = true;
                StartRun("115201");
                foreach (string theme in AllStyles9a)
                {
                    app.ApplyTheme11(theme); Assert.That(app.ThemeId11, Is.EqualTo(theme));
                    var icons = app.compactIcons13.Single(s => s.theme == theme);
                    // A short row draws each card's illustration; a full row of ten draws the compact cards' baked icons (W13a).
                    foreach (var (cards, compact) in new[]{
                        (new[]{"C159", "C160", "C161", "C24", "C08"}, false),
                        (new[]{"C159", "C160", "C161", "C24", "C08", "C46", "C50", "C55", "C45", "C41"}, true)})
                    {
                        var scene = W11Scene(cards, new[]{1, 2, 3, 4, 5}, "bbrbb", 2, true, items: 0);
                        if (compact) scene.controllers[8].state.activeColor = "red"; // C45 keeps the colour it was set to (W13TenCards does the same)
                        W11Apply(scene); yield return W11Settle();
                        foreach (var item in app.Session.State.controllers.Where(c => NewCards115.Contains(c.definitionId)))
                        {
                            string at = theme + (compact ? " compact row " : " play row ") + item.definitionId;
                            var card = Button("Controller_" + item.instanceId);
                            var image = card.transform.Find("Icon_" + item.definitionId)?.GetComponent<Image>();
                            Assert.That(image, Is.Not.Null, at);
                            var expected = compact ? icons.icons.Single(s => s.name == "icon_" + item.definitionId) : ExpectedIllustration115(theme, item.definitionId);
                            Assert.That(image.sprite, Is.SameAs(expected), at + ": the style's own " + (compact ? "compact icon" : "illustration"));
                            DrawnInside115(card.transform, image.sprite, V06ScreenRect((RectTransform)card.transform), at);
                        }
                        yield return Shot115("a01-" + (compact ? "compact-" : "play-") + theme);
                    }
                }
                // The shelf holds the three new cards only (W9aShop adds to the generated offers; three more would pass the shelf's maximum).
                var fixture = ShopBoundaryFixture();
                fixture.shop.offers.RemoveAll(o => o.category == "controller");
                foreach (string id in NewCards115) AddBoundaryOffer(fixture, "w9a-card-" + id, "controller", id);
                fixture.controllerOfferPurchases = Math.Max(0, NewCards115.Length - app.Config.shop.initialControllerOffers);
                fixture.controllers.Clear();
                foreach (string id in new[]{"C24", "C08", "C46"}) fixture.controllers.Add(BoundaryController(fixture, id));
                yield return W14Load(fixture);
                foreach (string theme in AllStyles9a)
                {
                    app.ApplyTheme11(theme); yield return Art073Settle(.3f);
                    foreach (string id in NewCards115)
                    {
                        string at = theme + " shelf " + id;
                        var offer = FindActive<RectTransform>("Offer_w9a-card-" + id);
                        DrawnInside115(offer, ExpectedIllustration115(theme, id), V06ScreenRect(offer), at);
                    }
                    yield return Shot115("a01-shop-" + theme);
                    foreach (string id in NewCards115)
                    {
                        yield return InspectOfferCard("w9a-card-" + id); yield return Art073Settle(.3f);
                        var dialog = FindActive<RectTransform>("Dialog");
                        string at = theme + " detail " + id;
                        DrawnInside115(dialog, ExpectedIllustration115(theme, id), V06ScreenRect(dialog), at);
                        string name = app.Config.Controller(id).displayName;
                        Assert.That(dialog.GetComponentsInChildren<TMP_Text>(false).Any(t => t.GetParsedText().Contains(name)), Is.True, at + ": the detail names " + name);
                        yield return Shot115("a01-detail-" + id + "-" + theme, false);
                        TryClick9a("CloseDialog"); yield return Art073Settle(.2f);
                    }
                }
                app.ApplyTheme11(GameTheme.DefaultId); yield return Art073Settle(.3f);
            }
        }

        [UnityTest, Timeout(900000)] public IEnumerator PLAY_V115_U01_ScatterOnTheShelfAndScatterAndColoursInTheHandLoot()
        {
            var failures = new List<string>();
            yield return WithStyles22(() => Run());
            Assert.That(failures, Is.Empty, string.Join("\n", failures.Take(40)));

            IEnumerator Run()
            {
                GameApp.CleanCapture11 = true;
                StartRun("115202");
                var scatter = app.Config.Hand("scatter");
                // The shelf: the shop's own six goods, its two upgrades being scatter and 全红 (PLAY_V112_U11 reads both colours).
                var shop = ShopBoundaryFixture();
                shop.shop.offers.RemoveAll(o => o.category == "hand_upgrade" && string.IsNullOrEmpty(o.groupId));
                AddBoundaryOffer(shop, "v115-scatter", "hand_upgrade", "scatter");
                shop.shop.offers.Add(new ShopOffer{offerId = "v115-red", batchId = shop.shop.generationId + "/hand_upgrade", category = "hand_upgrade", contentId = "all_red",
                    basePrice = app.Config.Color("all_red").baseUpgradePrice});
                Assert.That(shop.shop.offers.Count(o => string.IsNullOrEmpty(o.groupId) && (o.category == "hand_upgrade" || o.category == "consumable" || o.category == "service")), Is.EqualTo(6), "a shop's six goods");
                yield return W14Load(shop);
                var red = app.Config.Color("all_red");
                string scatterRow = "Lv.0 → Lv.1 · ×" + PlayerNumberFormat.Ratio(scatter.baseMult100, 100) + " → ×" + PlayerNumberFormat.Ratio(scatter.baseMult100 + scatter.incrementPerLevel100, 100);
                string redRow = "1 级 · 牌型倍率 +" + PlayerNumberFormat.Ratio(red.baseAdd100 + red.addPerLevel100, 100);
                foreach (string theme in AllStyles9a)
                {
                    app.ApplyTheme11(theme); RefreshLayout11(); yield return Art073Settle(.3f); Canvas.ForceUpdateCanvases();
                    foreach (var (offerId, expected) in new[]{("v115-scatter", scatterRow), ("v115-red", redRow)})
                    {
                        string at = theme + " shelf " + offerId;
                        var row = app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "Product_" + offerId && t.gameObject.activeInHierarchy);
                        if (row == null) { failures.Add(at + ": the row is not on the first page"); continue; }
                        var text = V112Child(row, "ShortText11");
                        if (text == null) { failures.Add(at + ": the row's text is hidden"); continue; }
                        if (text.text != expected && text.text != expected.Replace(" · ", "\n")) failures.Add(at + ": reads '" + text.text.Replace("\n", " / ") + "', expected '" + expected + "'");
                        var inside = V112Inside(row.GetComponent<Button>().targetGraphic.rectTransform);
                        var price = row.Find("Buy_" + offerId) as RectTransform;
                        if (price != null) inside = Rect.MinMaxRect(inside.xMin, inside.yMin, Mathf.Min(inside.xMax, V06ScreenRect(price).xMin), inside.yMax);
                        V112Visible(text, inside, at, failures);
                    }
                    yield return Shot115("u01-shelf-" + theme);
                }
                // Review F06: a bought row stays on the shelf and says where the hand or colour stands now, not the next level.
                app.ApplyTheme11(GameTheme.DefaultId); RefreshLayout11(); yield return Art073Settle(.3f);
                // Review round 3 F08: the price a bought row shows is what was paid, not the quote of the next level.
                var paid = new Dictionary<string, long>();
                foreach (string offerId in new[]{"v115-scatter", "v115-red"})
                {
                    long before = app.Session.ActionSequence, gold = app.Session.State.gold;
                    paid[offerId] = app.Session.GetOfferNetPrice(app.Session.State.shop.offers.Single(o => o.offerId == offerId));
                    Click("Buy_" + offerId); yield return WaitForIdle();
                    Assert.That(app.Session.ActionSequence, Is.EqualTo(before + 1), offerId + " is bought with one command");
                    Assert.That(app.Session.State.gold, Is.EqualTo(gold - paid[offerId]), offerId + " costs its quote");
                    var bought = app.Session.State.shop.offers.Single(o => o.offerId == offerId);
                    Assert.That(bought.paidPrice, Is.EqualTo(paid[offerId]), offerId + " keeps what was paid");
                    Assert.That(app.Session.GetOfferNetPrice(bought), Is.EqualTo(paid[offerId]), offerId + " is priced at what was paid once bought");
                }
                Assert.That(app.Session.State.handLevels.Single(l => l.handId == "scatter").level, Is.EqualTo(1));
                Assert.That(app.Session.State.colorLevels.Single(l => l.handId == "all_red").level, Is.EqualTo(1));
                string scatterBought = "当前 Lv.1 · ×" + PlayerNumberFormat.Ratio(scatter.baseMult100 + scatter.incrementPerLevel100, 100);
                string redBought = "当前 1 级 · 牌型倍率 +" + PlayerNumberFormat.Ratio(red.baseAdd100 + red.addPerLevel100, 100);
                foreach (string theme in AllStyles9a)
                {
                    app.ApplyTheme11(theme); RefreshLayout11(); yield return Art073Settle(.3f); Canvas.ForceUpdateCanvases();
                    foreach (var (offerId, expected) in new[]{("v115-scatter", scatterBought), ("v115-red", redBought)})
                    {
                        string at = theme + " bought " + offerId;
                        var row = app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "Product_" + offerId && t.gameObject.activeInHierarchy);
                        if (row == null) { failures.Add(at + ": the bought row is not on the first page"); continue; }
                        var text = V112Child(row, "ShortText11");
                        if (text == null) { failures.Add(at + ": the row's text is hidden"); continue; }
                        if (text.text != expected && text.text != expected.Replace(" · ", "\n")) failures.Add(at + ": reads '" + text.text.Replace("\n", " / ") + "', expected '" + expected + "'");
                        var inside = V112Inside(row.GetComponent<Button>().targetGraphic.rectTransform);
                        var price = row.Find("Buy_" + offerId) as RectTransform;
                        if (price != null) inside = Rect.MinMaxRect(inside.xMin, inside.yMin, Mathf.Min(inside.xMax, V06ScreenRect(price).xMin), inside.yMax);
                        V112Visible(text, inside, at, failures);
                        var number = price == null ? null : price.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.name == "Price");
                        var word = price == null ? null : price.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.name == "PriceWord13");
                        if (number == null || word == null) failures.Add(at + ": the price button lost its price or word");
                        else
                        {
                            if (number.text != paid[offerId].ToString(CultureInfo.InvariantCulture)) failures.Add(at + ": shows price " + number.text + ", paid " + paid[offerId]);
                            if (word.text != "已购买") failures.Add(at + ": the price word reads '" + word.text + "'");
                        }
                    }
                    yield return Shot115("f06-shelf-bought-" + theme);
                }
                // The 牌型精研 loot (L3): three hands or colours, each +2 levels; here scatter, 全蓝 and pair.
                var loot = LootShop24("L3");
                var group = GroupOffers24(loot);
                Assert.That(group.Length, Is.EqualTo(3)); Assert.That(group.All(o => o.category == "hand_upgrade"), Is.True);
                Assert.That(group.Select(o => o.levels).Distinct().Single(), Is.EqualTo(app.Config.lootHandLevels));
                var wanted = new[]{"scatter", "all_blue", "pair"};
                for (int i = 0; i < 3; i++)
                {
                    group[i].contentId = wanted[i];
                    group[i].basePrice = app.Config.colorDefinitions.Any(c => c.id == wanted[i]) ? app.Config.Color(wanted[i]).baseUpgradePrice : app.Config.Hand(wanted[i]).baseUpgradePrice;
                }
                yield return W14Load(loot);
                Assert.That(app.Session.State.shop.groups.Single(g => g.groupId == "LOOT").kind, Is.EqualTo("L3"));
                int gain = app.Config.lootHandLevels;
                var blue = app.Config.Color("all_blue");
                var expectedLoot = new Dictionary<string, string>
                {
                    [group[0].offerId] = "直接升级：Lv.0 → Lv." + gain + "倍率 ×" + PlayerNumberFormat.Ratio(scatter.baseMult100, 100) + " → ×" + PlayerNumberFormat.Ratio(scatter.baseMult100 + scatter.incrementPerLevel100 * gain, 100),
                    [group[1].offerId] = "直接升级：Lv.0 → Lv." + gain + "牌型倍率 +" + PlayerNumberFormat.Ratio(blue.baseAdd100, 100) + " → +" + PlayerNumberFormat.Ratio(blue.baseAdd100 + blue.addPerLevel100 * gain, 100),
                };
                foreach (string theme in AllStyles9a)
                {
                    app.ApplyTheme11(theme); RefreshLayout11(); yield return Art073Settle(.3f); Canvas.ForceUpdateCanvases();
                    foreach (var entry in expectedLoot)
                    {
                        string at = theme + " loot " + entry.Key;
                        var card = app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "Product_" + entry.Key && t.gameObject.activeInHierarchy);
                        if (card == null) { failures.Add(at + ": the loot card is not shown"); continue; }
                        var text = card.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.text.Replace("\n", "").StartsWith("直接升级", StringComparison.Ordinal));
                        if (text == null) { failures.Add(at + ": no upgrade text"); continue; }
                        if (text.text.Replace("\n", "") != entry.Value) failures.Add(at + ": reads '" + text.text.Replace("\n", " / ") + "', expected '" + entry.Value + "'");
                        V112Visible(text, V112Inside(card.GetComponent<Button>() != null ? card.GetComponent<Button>().targetGraphic.rectTransform : card), at, failures);
                    }
                    yield return Shot115("u01-loot-" + theme);
                }
                // Claiming scatter raises it by the loot's two levels.
                app.ApplyTheme11(GameTheme.DefaultId); RefreshLayout11(); yield return Art073Settle(.3f);
                long sequence = app.Session.ActionSequence;
                Click("Buy_" + group[0].offerId); yield return WaitForIdle();
                Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence + 1), "the claim is one command");
                Assert.That(app.Session.State.handLevels.Single(l => l.handId == "scatter").level, Is.EqualTo(gain), "scatter +" + gain + " levels from the loot");
                yield return Shot115("u01-loot-claimed-scatter");
                // Review F06: the claimed card (and its hover) says where scatter stands now ("Lv.0 → Lv.2" before the claim),
                // not "Lv.2 → Lv.4" from the new level; the two cards not chosen keep their change.
                string claimed = "已升级：当前 Lv." + gain + "倍率 ×" + PlayerNumberFormat.Ratio(scatter.baseMult100 + scatter.incrementPerLevel100 * gain, 100);
                foreach (string theme in AllStyles9a)
                {
                    app.ApplyTheme11(theme); RefreshLayout11(); yield return Art073Settle(.3f); Canvas.ForceUpdateCanvases();
                    string at = theme + " claimed " + group[0].offerId;
                    var card = app.canvas.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(t => t.name == "Product_" + group[0].offerId && t.gameObject.activeInHierarchy);
                    if (card == null) { failures.Add(at + ": the claimed card is not shown"); continue; }
                    var text = card.GetComponentsInChildren<TextMeshProUGUI>(false).FirstOrDefault(t => t.text.Replace("\n", "").StartsWith("已升级", StringComparison.Ordinal));
                    if (text == null) { failures.Add(at + ": no claimed text; the card reads '" + string.Join(" / ", card.GetComponentsInChildren<TextMeshProUGUI>(false).Select(t => t.text.Replace("\n", " "))) + "'"); continue; }
                    if (text.text.Replace("\n", "") != claimed) failures.Add(at + ": reads '" + text.text.Replace("\n", " / ") + "', expected '" + claimed + "'");
                    V112Visible(text, V112Inside(card.GetComponent<Button>() != null ? card.GetComponent<Button>().targetGraphic.rectTransform : card), at, failures);
                    if (card.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t => t.text.Contains("Lv." + gain + " → ")))
                        failures.Add(at + ": the claimed card still offers a change from Lv." + gain);
                    yield return Shot115("f06-loot-claimed-" + theme);
                }
            }
        }
    }
}
