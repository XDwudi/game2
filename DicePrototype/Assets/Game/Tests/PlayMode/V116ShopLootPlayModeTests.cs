using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>
    /// v1.1.6 work package W7b (docs/specs/v116/briefs/W7B_SHOP_LOOT.md, acceptance W7B-1 to W7B-6 and W7B-8): the shop and
    /// the boss loot of a formal run in the real interface, at the window size of the run (1920x1080 or 1280x720). A formal
    /// run reaches its shop by the session's commands (a stage cleared by an edit, the W7a way), the shop is set by an edit of
    /// the state (validated by a new session) and continued from the main menu. Every new mark is checked for being seen
    /// (drawn, inside its card and its rarity frame, clear of every printed glyph and every chip), every word against the
    /// session (DuplicateCardView, PurchaseError, the receipt) and the merge on screen against the merge the session made.
    /// Review pictures after CP1 go to evidence/v117/ui/regress/w7b/ (p1.1.7: not tracked); each is taken on a settled screen and the test asserts that.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        // ---- a formal shop, edited ------------------------------------------------------------------------------------
        /// <summary>A formal run of the standard set at the first tier in the shop after stage <paramref name="stages"/> (1 or 2).</summary>
        private GameSession W7bShop116(int stages = 1, uint seed = 11602)
        {
            var s = new GameSession(app.Config, new MemorySaveStore()); Core116(s, CommandKind.NewRun, c => { c.seed = seed; c.difficultyId = "D1"; });
            for (int i = 0; i < stages; i++)
            {
                if (i > 0) Core116(s, CommandKind.LeaveShop);
                Core116(s, CommandKind.StartStage); s = Qualified116(s.State); Core116(s, CommandKind.EndStage); Core116(s, CommandKind.Continue);
            }
            Assert.That((s.State.phase, s.State.isDebug), Is.EqualTo(("Shop", false)));
            return s;
        }
        /// <summary>The formal run after an edit. The gold of a formal run runs on from its last receipt (docs/specs/v117/R1_TEST_CHANGES.md
        /// T-101), so an edit that changes it makes that receipt leave what the run then holds.</summary>
        private GameSession W7bEdit116(GameSession s, Action<RunState> edit)
        {
            var x = s.State; long gold = x.gold; edit(x); Assert.That(x.isDebug, Is.False);
            if (x.gold != gold && x.processedReceipts.Count > 0) x.processedReceipts[x.processedReceipts.Count - 1].goldAfter = x.gold;
            return new GameSession(app.Config, new MemorySaveStore(), x);
        }
        /// <summary>The cards held: "C46" one star, "C46*" a diamond, "C46:slotless" with an enchantment; the slots follow.</summary>
        private void W7bHold116(RunState x, params string[] cards)
        {
            x.controllers.Clear();
            foreach (string card in cards)
            {
                string id = card.Split(':')[0].TrimEnd('*'); int serial = x.nextItemSerial++;
                var c = new ControllerInstance { definitionId = id, enchantmentId = card.Contains(":") ? card.Split(':')[1] : "none", acquiredSerial = serial, instanceId = "ITEM_" + serial.ToString("D5"), star = card.Split(':')[0].EndsWith("*", StringComparison.Ordinal) ? 2 : 1 };
                if (id == "C45") c.state.activeColor = "red";
                x.controllers.Add(c);
            }
            // Every ordinary slot bought, so a card that does not merge fits until the row is really full.
            x.controllerSlotPurchases = app.Config.maxOrdinaryControllerSlots - app.Config.initialControllerSlots; x.controllerSlots = app.Config.maxOrdinaryControllerSlots;
        }
        private string EnchantShort116(string id) => (string)typeof(GameApp).GetMethod("EnchantShort", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(app, new object[] { id });
        /// <summary>What a merge leaves in the run, without the command ids and the save's bookkeeping: cards with their star,
        /// enchantments and state, gold, the shelf's sold flags and the shop's records.</summary>
        private string W7bStateOf116()
        {
            var s = app.Session.State;
            return string.Join(";", s.controllers.Select(c => c.instanceId + ":" + c.definitionId + ":" + c.star + ":" + string.Join(",", c.Enchantments()) + ":" + c.state.growth + ":" + c.state.growthCatchup + ":" + c.state.saleBonus + ":" + c.state.fundAccrual))
                + "|" + s.gold + "|" + string.Join(",", s.shop.offers.Select(o => o.offerId + ":" + o.sold)) + "|" + string.Join(",", s.shop.acquiredControllerIds) + "|" + string.Join(",", s.shop.mergedSaleCaps.Select(p => p.instanceId + ":" + p.paid))
                + "|" + s.shopRngState + ":" + s.effectRngState + ":" + s.diceRngState + ":" + s.stageRngState;
        }
        private string[] W7bShelf116(RunState x, params string[] cards)
        {
            x.shop.offers.RemoveAll(o => o.category == "controller" && string.IsNullOrEmpty(o.groupId));
            x.controllerOfferPurchases = Math.Max(x.controllerOfferPurchases, cards.Length - app.Config.shop.initialControllerOffers);
            var ids = new List<string>();
            foreach (string card in cards)
            {
                string id = card.Split(':')[0]; int serial = x.nextItemSerial++;
                var offer = new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/controller/" + x.shop.controllerGeneration, category = "controller", contentId = id, basePrice = app.Config.Controller(id).buyPrice,
                    controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = card.Contains(":") ? card.Split(':')[1] : "none" } };
                x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            return ids.ToArray();
        }
        private string[] W7bLoot116(RunState x, string kind, params string[] cards)
        {
            x.shop.groups.RemoveAll(g => g.groupId == "LOOT"); x.shop.offers.RemoveAll(o => o.groupId == "LOOT");
            x.shop.groups.Add(new ShopGroup { groupId = "LOOT", kind = kind, picks = 1 }); var ids = new List<string>();
            Func<string, string, ShopOffer> make = (category, content) => new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = category, contentId = content, groupId = "LOOT" };
            foreach (string card in cards)
            {
                string id = card.Split(':')[0]; var offer = make("controller", id); int serial = x.nextItemSerial++; offer.basePrice = app.Config.Controller(id).buyPrice;
                offer.controller = new ControllerInstance { instanceId = "ITEM_" + serial.ToString("D5"), acquiredSerial = serial, definitionId = id, enchantmentId = card.Contains(":") ? card.Split(':')[1] : "none" };
                x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            var cash = make("gold", "GOLD"); cash.basePrice = app.Config.lootGoldValue; x.shop.offers.Add(cash); return ids.ToArray();
        }
        private string[] W7bDiamondLoot116(RunState x)
        {
            x.shop.groups.RemoveAll(g => g.groupId == "LOOT"); x.shop.offers.RemoveAll(o => o.groupId == "LOOT");
            x.shop.groups.Add(new ShopGroup { groupId = "LOOT", kind = GameConfig.DiamondLootKindId, picks = 1 }); var ids = new List<string>();
            foreach (var c in x.controllers.Where(c => c.alive && c.star == 1))
            {
                var offer = new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = GameSession.DiamondUpgradeCategory, contentId = c.definitionId, groupId = "LOOT", basePrice = app.Config.Controller(c.definitionId).buyPrice, targetInstanceId = c.instanceId };
                x.shop.offers.Add(offer); ids.Add(offer.offerId);
            }
            x.shop.offers.Add(new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/LOOT", category = "gold", contentId = "GOLD", groupId = "LOOT", basePrice = app.Config.lootGoldValue });
            return ids.ToArray();
        }
        private IEnumerator W7bOpen116(GameSession s)
        {
            yield return ContinueFormal116(s.State);
            Assert.That((app.Session.State.phase, app.Session.State.isDebug), Is.EqualTo(("Shop", false)));
            app.ApplyTheme11(GameTheme.DefaultId);
            yield return Art073Settle(.3f);
        }
        private string W7bShots116 => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "evidence", "v117", "ui", "regress", "w7b"));
        private IEnumerator ShotW7b116(string name, bool waitToasts = true, bool dialog = false)
        {
            yield return Settle116(waitToasts, dialog);
            Assert.That(app.TransactionVisualPlaying07, Is.False, "no transaction is playing over the picture");
            Canvas.ForceUpdateCanvases(); yield return new WaitForEndOfFrame();
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            try { Directory.CreateDirectory(W7bShots116); File.WriteAllBytes(Path.Combine(W7bShots116, name + "-" + Screen.width + "x" + Screen.height + ".png"), texture.EncodeToPNG()); }
            finally { UnityEngine.Object.Destroy(texture); }
        }
        private RectTransform Offer116(string offerId) => FindActive<RectTransform>("Offer_" + offerId);

        // ---- "看得见" for the reminder ----------------------------------------------------------------------------------
        /// <summary>
        /// The reminder of one card: the tag says <paramref name="tag"/> (or there is none), it is drawn whole, inside the card
        /// and inside its rarity frame, its words pass the glyph check (complete, in its box and on its chip, nothing drawn
        /// over them), and it covers no other glyph, chip, gem, badge, the unique tag, the star mark or the price button. The
        /// border is there for held copies and a merge only, along the card's edge, takes no clicks, and only a merge has the
        /// running light.
        /// </summary>
        private void CheckReminder116(RectTransform card, ReminderLevel116 level, string tag, string scope, List<string> errors)
        {
            var order = app.canvas.GetComponentsInChildren<Graphic>(false);
            var box = V06ScreenRect(card);
            var chip = Active116(card, "ReminderTag116");
            if (tag == null) { if (chip != null) errors.Add(scope + ": a tag where there should be none"); }
            else if (chip == null) errors.Add(scope + ": no tag, expected '" + tag + "'");
            else
            {
                var label = Active116(chip, "ReminderTagLabel116")?.GetComponent<TextMeshProUGUI>();
                if (label == null || label.text != tag) errors.Add(scope + ": the tag says '" + label?.text + "', expected '" + tag + "'");
                var r = V06ScreenRect((RectTransform)chip);
                if (!Inside115(r, box)) errors.Add(scope + ": the tag " + r + " is not inside the card " + box);
                var ring = Active116(card, "RarityFrame13");
                if (ring == null || !Inside115(r, V06ScreenRect((RectTransform)ring))) errors.Add(scope + ": the tag is not inside the rarity frame");
                if (label != null) W13GlyphCheck(label, scope + " tag", order, errors);
                foreach (var other in card.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => t != label && !string.IsNullOrWhiteSpace(t.text)))
                    if (W11bGlyphRects(other).Any(g => W13Overlap(g, r))) errors.Add(scope + ": the tag covers " + other.name + " '" + other.text + "'");
                foreach (var t in card.GetComponentsInChildren<RectTransform>(false).Where(t => t.name.StartsWith("ValueBadge13", StringComparison.Ordinal) || t.name == "RarityGem13" || t.name.StartsWith("Buy_", StringComparison.Ordinal)
                    || t.name.StartsWith("EnchantFrame", StringComparison.Ordinal) || t.name == "UniqueTag116" || t.name == "DiamondMark116"))
                    if (W13Overlap(r, V06ScreenRect(t))) errors.Add(scope + ": the tag covers " + t.name);
            }
            var border = Active116(card, "ReminderBorder116");
            bool bordered = level == ReminderLevel116.Held || level == ReminderLevel116.Merge;
            if (border == null) { if (bordered) errors.Add(scope + ": no border"); return; }
            if (!bordered) { errors.Add(scope + ": a border for " + level); return; }
            if (!Inside115(V06ScreenRect((RectTransform)border), box)) errors.Add(scope + ": the border is not along the card's edge");
            if (border.GetComponentsInChildren<Graphic>(false).Any(g => g.raycastTarget)) errors.Add(scope + ": the border takes clicks");
            bool light = Active116(border, "ReminderShimmer116") != null;
            if (light != (level == ReminderLevel116.Merge)) errors.Add(scope + ": the running light is " + (light ? "there" : "missing") + " for " + level);
        }

        // ---- W7B-1, W7B-2: the four cases on the shelf and in the loot --------------------------------------------------------
        /// <summary>
        /// W7B-1, W7B-2: a shelf with the four cases - 深蓝 not held, 少就是多 held once, 稳稳乘数 held twice (it merges), 就要奇数
        /// held only as a diamond - and 少数派 held as a diamond and once (the one-star count shows). Tags and borders are the
        /// session's case of each card and are seen; the two borders differ in measured pixels; the light runs at every
        /// speed and nothing waits for it; the merge's hover previews the merge. Then the loot of the same shop says
        /// "领取即合成钻石", a claim turns the shelf's copy into a merge at once, and a sale takes the reminder away.
        /// Writes "reminders-shelf", "merge-hover" and "reminders-loot".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_1_TheFourRemindersOnTheShelfAndInTheLoot()
        {
            AssertWindow116();
            string[] shelf = null, loot = null;
            var s = W7bEdit116(W7bShop116(), x =>
            {
                W7bHold116(x, "C46", "C46:slotless", "C10", "C13*", "C08*", "C08", "C57");
                shelf = W7bShelf116(x, "C56", "C10", "C46", "C13", "C08"); loot = W7bLoot116(x, "L2", "C12", "C57", "C06"); x.gold = 200;
            });
            // The loot first (it must be taken before the shelf): 红火 is held once, the others not.
            yield return W7bOpen116(s);
            Assert.That(app.LootPage15, Is.True);
            var errors = new List<string>();
            var lootCases = new[] { (loot[0], ReminderLevel116.None, (string)null), (loot[1], ReminderLevel116.Held, "已有 1 张"), (loot[2], ReminderLevel116.None, (string)null) };
            foreach (var c in lootCases) CheckReminder116(Offer116(c.Item1), c.Item2, c.Item3, "loot " + c.Item1, errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            Click("Buy_" + loot[1]); yield return WaitForIdle(); app.SkipVisual(); yield return null;
            Assert.That(app.Session.State.controllers.Count(c => c.definitionId == "C57"), Is.EqualTo(2));
            Click("LootEnterShop15"); yield return Art073Settle(.3f);
            Assert.That(app.LootPage15, Is.False);

            var cases = new[]
            {
                (shelf[0], ReminderLevel116.None, (string)null), (shelf[1], ReminderLevel116.Held, "已有 1 张"), (shelf[2], ReminderLevel116.Merge, "购买即合成钻石"),
                (shelf[3], ReminderLevel116.DiamondOnly, "已有钻石"), (shelf[4], ReminderLevel116.Held, "已有 1 张"),
            };
            foreach (var c in cases)
            {
                var view = app.Session.DuplicateCardViewOf(c.Item1);
                Assert.That(ShopLootView116.Level(view), Is.EqualTo(c.Item2), c.Item1);
                CheckReminder116(Offer116(c.Item1), c.Item2, c.Item3, "shelf " + view.definitionId, errors);
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            // The light runs on unscaled time at every speed ("立即" too) and takes no part in the command's timing.
            FinalOptions07("Instant", false); yield return null;
            var light = Offer116(shelf[2]).GetComponentInChildren<ReminderShimmer116>();
            Assert.That(light, Is.Not.Null); Assert.That(light.Still, Is.False);
            float phase = light.Phase; yield return new WaitForSecondsRealtime(.2f);
            Assert.That(light.Phase, Is.Not.EqualTo(phase).Within(.01f), "the light moves at the instant speed");
            Assert.That(app.IsBusy, Is.False);
            FinalOptions07("Normal", false); yield return Art073Settle(.3f);
            // Measured: the two borders, and a bordered card against one without (bands along the edges).
            yield return ShotW7b116("reminders-shelf");
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                int band = Mathf.Max(3, Mathf.RoundToInt(5f * Screen.height / 1080));
                float levels = BandDifference116(shot, V06ScreenRect(Offer116(shelf[1])), V06ScreenRect(Offer116(shelf[2])), band);
                float held = BandDifference116(shot, V06ScreenRect(Offer116(shelf[0])), V06ScreenRect(Offer116(shelf[1])), band);
                float none = BandDifference116(shot, V06ScreenRect(Offer116(shelf[0])), V06ScreenRect(Offer116(shelf[3])), band);
                TestContext.WriteLine("W7B-1 border bands (" + band + " px): held vs merge " + levels.ToString("P1", CultureInfo.InvariantCulture) + ", none vs held " + held.ToString("P1", CultureInfo.InvariantCulture) + ", none vs diamond only (control, no border on either) " + none.ToString("P1", CultureInfo.InvariantCulture));
                Assert.That(levels, Is.GreaterThanOrEqualTo(.25f), "the merge's border differs from the held copy's");
                Assert.That(held, Is.GreaterThanOrEqualTo(.25f), "a held copy's border differs from a card without one");
            }
            finally { UnityEngine.Object.Destroy(shot); }

            // The merge's hover (U02): the merge, not the plain preview, every line seen.
            var tip = Offer116(shelf[2]).GetComponent<Art07HoverTip>(); tip.show(); Canvas.ForceUpdateCanvases();
            var sheet = FindActive<RectTransform>("ContentTooltip");
            var lines = ShopLootView116.Preview(app.Config, app.Session.State.controllers, app.Session.DuplicateCardViewOf(shelf[2]), JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.Single(c => c.id == "C46").diamond.effect, EnchantShort116, false);
            Assert.That(Row116(sheet, "MergePreviewTitle116"), Is.EqualTo("购买即合成钻石"));
            Assert.That(Row116(sheet, "MergeEffect116"), Is.EqualTo(lines.effect));
            Assert.That(Row116(sheet, "MergeEnchantments116"), Is.EqualTo("钻石卡上的附魔：不占栏位"));
            Assert.That(Row116(sheet, "MergeCount116"), Is.EqualTo(lines.count));
            Assert.That(Row116(sheet, "DiamondPreview116"), Is.Null, "the merge replaces the plain preview");
            AssertHoverSeen116(sheet, "merge hover");
            yield return new WaitForSecondsRealtime(.25f); Assert.That(Active116(sheet, "MergeCount116"), Is.Not.Null, "the hover is still open");
            yield return ShotW7b116("merge-hover", false);
            tip.hide(); Canvas.ForceUpdateCanvases();
            // The details say it too.
            Click("Offer_" + shelf[2]); yield return null; Canvas.ForceUpdateCanvases();
            Assert.That(FindActive<TextMeshProUGUI>("MergePreview116Title").text, Is.EqualTo("购买即合成钻石"));
            Assert.That(FindActive<TextMeshProUGUI>("PriceBody").text, Does.Contain(lines.count).And.Contain("已有 2 张同名一星卡"));
            W11Invoke("CloseModal"); yield return null;

            // A sale: the shelf's 少就是多 loses its reminder at once.
            string c10 = app.Session.State.controllers.Single(c => c.definitionId == "C10").instanceId;
            var sold = app.Send(new SessionCommand { kind = CommandKind.Sell, itemInstanceId = c10 }); Assert.That(sold.accepted, Is.True, sold.error);
            app.SkipVisual(); yield return null; Canvas.ForceUpdateCanvases();
            CheckReminder116(Offer116(shelf[1]), ReminderLevel116.None, null, "after the sale", errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>
        /// W7B-1 in the loot: the loot of a boss shop with a card held twice (领取即合成钻石), once, only as a diamond, and not at all,
        /// seen; a claim of another card closes the group and every reminder leaves the cards not taken. Writes "reminders-loot".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_1_TheFourRemindersInTheLoot()
        {
            AssertWindow116();
            string[] loot = null;
            var s = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46", "C46:slotless", "C10", "C13*"); loot = W7bLoot116(x, "L2", "C46", "C10", "C13", "C56"); x.gold = 50; });
            yield return W7bOpen116(s);
            Assert.That(app.LootPage15, Is.True);
            var errors = new List<string>();
            var cases = new[] { (loot[0], ReminderLevel116.Merge, "领取即合成钻石"), (loot[1], ReminderLevel116.Held, "已有 1 张"), (loot[2], ReminderLevel116.DiamondOnly, "已有钻石"), (loot[3], ReminderLevel116.None, (string)null) };
            string prior = app.ThemeId11;
            try
            {
                foreach (string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme); Assert.That(app.ThemeId11, Is.EqualTo(theme)); yield return Art073Settle(.3f);
                    foreach (var c in cases) CheckReminder116(Offer116(c.Item1), c.Item2, c.Item3, theme + " loot " + c.Item1, errors);
                    yield return Settle116(true, false); yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        int band = Mathf.Max(3, Mathf.RoundToInt(5f * Screen.height / 1080));
                        float difference = BandDifference116(shot, V06ScreenRect(Offer116(loot[0])), V06ScreenRect(Offer116(loot[1])), band);
                        TestContext.WriteLine(theme + ": held vs merge loot " + difference.ToString("P1", CultureInfo.InvariantCulture));
                        if (difference < .2f) errors.Add(theme + ": loot borders differ by " + difference.ToString("P1", CultureInfo.InvariantCulture));
                    }
                    finally { UnityEngine.Object.Destroy(shot); }
                }
            }
            finally { app.ApplyTheme11(prior); }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            yield return ShotW7b116("reminders-loot");
            Click("Buy_" + loot[3]); yield return WaitForIdle(); app.SkipVisual(); yield return null; Canvas.ForceUpdateCanvases();
            foreach (var c in cases.Take(3)) CheckReminder116(Offer116(c.Item1), ReminderLevel116.None, null, "closed loot " + c.Item1, errors);
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>W7B-1 (six styles, at the size of the run): the shelf's four cases seen in every style, the two borders measured apart.</summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7B_1_SixStylesDrawTheReminders()
        {
            AssertWindow116();
            string[] shelf = null;
            var s = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46", "C46:slotless", "C10", "C13*"); shelf = W7bShelf116(x, "C56", "C10", "C46", "C13"); x.gold = 200; });
            yield return W7bOpen116(s);
            string prior = app.ThemeId11; var errors = new List<string>();
            try
            {
                foreach (string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme); Assert.That(app.ThemeId11, Is.EqualTo(theme)); yield return Art073Settle(.3f);
                    var cases = new[] { (shelf[0], ReminderLevel116.None, (string)null), (shelf[1], ReminderLevel116.Held, "已有 1 张"), (shelf[2], ReminderLevel116.Merge, "购买即合成钻石"), (shelf[3], ReminderLevel116.DiamondOnly, "已有钻石") };
                    foreach (var c in cases) CheckReminder116(Offer116(c.Item1), c.Item2, c.Item3, theme + " " + c.Item1, errors);
                    yield return Settle116(true, false); yield return new WaitForEndOfFrame();
                    var shot = ScreenCapture.CaptureScreenshotAsTexture();
                    try
                    {
                        int band = Mathf.Max(3, Mathf.RoundToInt(5f * Screen.height / 1080));
                        float levels = BandDifference116(shot, V06ScreenRect(Offer116(shelf[1])), V06ScreenRect(Offer116(shelf[2])), band);
                        TestContext.WriteLine(theme + ": held vs merge border band " + levels.ToString("P1", CultureInfo.InvariantCulture));
                        if (levels < .2f) errors.Add(theme + ": the two borders differ in only " + levels.ToString("P1", CultureInfo.InvariantCulture));
                        File.WriteAllBytes(Path.Combine(Directory.CreateDirectory(Path.Combine(W7bShots116, "styles")).FullName, "reminders-" + theme + "-" + Screen.width + "x" + Screen.height + ".png"), shot.EncodeToPNG());
                    }
                    finally { UnityEngine.Object.Destroy(shot); }
                }
            }
            finally { app.ApplyTheme11(prior); }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        /// <summary>U04: use a synthetic cross-group duplicate (the save validator accepts this, though the random
        /// shop excludes it). Claiming it turns the shelf copy into a merge; selling rewinds both states.
        /// K6 checks the very same offer in each state, with all ordinary slots open throughout.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_1_ClaimAndSaleUpdateTheSameOfferWithoutShrinkingItsArtAt720p()
        {
            AssertWindow116();
            string[] shelf = null, reward = null;
            var s = W7bEdit116(W7bShop116(), x =>
            {
                W7bHold116(x, "C10");
                shelf = W7bShelf116(x, "C10", "C56", "C46", "C13");
                reward = W7bLoot116(x, "L2", "C10", "C57", "C06");
                x.gold = 200;
            });
            yield return W7bOpen116(s);
            var errors = new List<string>();
            CheckReminder116(Offer116(reward[0]), ReminderLevel116.Held, "已有 1 张", "before claim", errors);
            Click("Buy_" + reward[0]); yield return WaitForIdle(); app.SkipVisual(); yield return null;
            Click("LootEnterShop15"); yield return Art073Settle(.3f);
            var art = new Dictionary<string, float>();
            for (int copies = 2; copies >= 0; copies--)
            {
                if (copies < 2)
                {
                    string id = app.Session.State.controllers.Last(c => c.definitionId == "C10").instanceId;
                    var sale = app.Send(new SessionCommand { kind = CommandKind.Sell, itemInstanceId = id });
                    Assert.That(sale.accepted, Is.True, sale.error);
                    app.SkipVisual(); yield return null; Canvas.ForceUpdateCanvases();
                }
                Assert.That(app.Session.State.controllers.Count(c => c.definitionId == "C10"), Is.EqualTo(copies));
                var level = copies == 2 ? ReminderLevel116.Merge : copies == 1 ? ReminderLevel116.Held : ReminderLevel116.None;
                string text = copies == 2 ? "购买即合成钻石" : copies == 1 ? "已有 1 张" : null;
                CheckReminder116(Offer116(shelf[0]), level, text, "immediate redraw " + copies, errors);
                yield return InEveryStyle116("after claim/sale " + copies, scope =>
                {
                    var card = Offer116(shelf[0]);
                    CheckReminder116(card, level, text, scope, errors);
                    var picture = (RectTransform)Active116(card, "Icon_C10");
                    Assert.That(picture, Is.Not.Null, scope);
                    if (copies == 2) art[app.ThemeId11] = picture.rect.height;
                    else if (Screen.height == 720)
                        Assert.That(picture.rect.height, Is.EqualTo(art[app.ThemeId11]).Within(.01f), scope + " unchanged picture");
                    if (copies == 0) return;
                    var sticker = (RectTransform)Active116(card, "ReminderTag116");
                    var imageBox = V06ScreenRect(picture); var stickerBox = V06ScreenRect(sticker);
                    Assert.That(stickerBox.Contains(imageBox.center), Is.False, scope + " picture centre is visible");
                    if (Screen.height == 1080)
                        Assert.That(stickerBox.yMin, Is.GreaterThanOrEqualTo(imageBox.yMax - 1), scope + " dedicated row");
                    else Assert.That(stickerBox.yMax, Is.GreaterThanOrEqualTo(imageBox.yMax - 1), scope + " upper edge");
                });
            }
            Assert.That(art.Keys, Is.EquivalentTo(MaterialThemes114));
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
        }

        // ---- W7B-3 (R04): a full row still takes the card that merges -------------------------------------------------------
        /// <summary>
        /// W7B-3: seven slots full - the card that merges says 购买 and is bought, the other says 卡牌栏位已满 until the merge frees a
        /// slot; ten cards - the other says 卡牌已满 10 张; neither fits - the shelf's title asks for a sale. The purchase text says
        /// the cards after the merge. Every word is the session's PurchaseError.
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_3_AFullRowStillTakesTheCardThatMerges()
        {
            AssertWindow116();
            string[] shelf = null;
            var s = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46", "C46", "C10", "C13", "C08", "C06", "C12"); shelf = W7bShelf116(x, "C46", "C57"); x.gold = 200; });
            yield return W7bOpen116(s);
            Assert.That(app.Session.PurchaseError(shelf[0]), Is.Null); Assert.That(app.Session.PurchaseError(shelf[1]), Is.Not.Null);
            Assert.That(PriceWord14(shelf[0]), Is.EqualTo("购买")); Assert.That(Button("Buy_" + shelf[0]).interactable, Is.True);
            Assert.That(PriceWord14(shelf[1]), Is.EqualTo("卡牌栏位已满")); Assert.That(Button("Buy_" + shelf[1]).interactable, Is.False);
            Assert.That(FindActive<TextMeshProUGUI>("ShelfCapacity071").text, Does.Not.Contain("先卖出一张再买"), "a card on sale can be bought");
            Click("Offer_" + shelf[0]); yield return null; Canvas.ForceUpdateCanvases();
            Assert.That(FindActive<TextMeshProUGUI>("PriceBody").text, Does.StartWith("买下后：共 7 → 6 张，空出 1 个栏位（卡牌栏位 7 → 6 / 7）"));
            Assert.That(Button("ConfirmPurchase").interactable, Is.True);
            W11Invoke("CloseModal"); yield return null;
            Click("Buy_" + shelf[0]); yield return WaitForIdle(); app.SkipVisual(); yield return null; Canvas.ForceUpdateCanvases();
            Assert.That((app.Session.State.controllers.Count, app.Session.State.controllers.Single(c => c.definitionId == "C46").star), Is.EqualTo((6, 2)));
            Assert.That(PriceWord14(shelf[1]), Is.EqualTo("购买"), "the slot the merge freed takes the other card");

            var ten = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46", "C46", "C10", "C13", "C08", "C06", "C12", "C20:slotless", "C21:slotless", "C57:slotless"); shelf = W7bShelf116(x, "C46", "C56"); x.gold = 200; });
            yield return W7bOpen116(ten);
            Assert.That(PriceWord14(shelf[0]), Is.EqualTo("购买")); Assert.That(PriceWord14(shelf[1]), Is.EqualTo("卡牌已满 " + app.Config.maxControllerInstances + " 张"));
            Click("Buy_" + shelf[0]); yield return WaitForIdle(); app.SkipVisual(); yield return null;
            Assert.That(app.Session.State.controllers.Count, Is.EqualTo(9));

            var none = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46", "C10", "C13", "C08", "C06", "C12", "C20"); shelf = W7bShelf116(x, "C56", "C57"); x.gold = 200; });
            yield return W7bOpen116(none);
            Assert.That(PriceWord14(shelf[0]), Is.EqualTo("卡牌栏位已满")); Assert.That(FindActive<TextMeshProUGUI>("ShelfCapacity071").text, Does.Contain("先卖出一张再买"));
        }

        // ---- W7B-4 (U02): the merge as it happens, at every speed ------------------------------------------------------------
        private string W7bScreenOf116()
        {
            // What the shop shows once the merge is over: the build row's cards with their star, the shelf card's state.
            var row = app.Session.State.controllers.Select(c => c.definitionId + ":" + (Active116(FindActive<RectTransform>("Controller_" + c.instanceId), "DiamondFrame116") != null ? "2" : "1"));
            return string.Join(",", row) + "|" + app.LastTransactionSummary07;
        }
        /// <summary>
        /// W7B-4: buying the third 稳稳乘数 (one held copy carries 基础分, the bought one 基础分 again, the other 加成) at Normal,
        /// Fast, reduced motion, Instant and Normal skipped: the preview said what the merge does (its enchantments, the gold of
        /// the repeat, the cards after it); the copies fly to the card that stays and it becomes a diamond; every way ends on the
        /// same state and the same screen, with the receipt "三张 稳稳乘数 合成钻石 稳稳乘数 …" as the summary and the notice.
        /// Writes "merge-mid" (Normal, halfway) and "merge-end".
        /// </summary>
        [UnityTest, Timeout(600000)] public IEnumerator PLAY_W7B_4_TheMergeEndsTheSameAtEverySpeed()
        {
            AssertWindow116();
            string hash = null, screen = null;
            foreach (string theme in MaterialThemes114)
            foreach (string mode in new[] { "Normal", "Fast", "Reduced", "Instant", "Skip" })
            {
                string[] shelf = null;
                var s = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46:base10", "C10", "C46:mult2", "C13"); shelf = W7bShelf116(x, "C46:base10", "C56"); x.gold = 200; });
                yield return W7bOpen116(s);
                app.ApplyTheme11(theme); yield return Art073Settle(.3f);
                FinalOptions07(mode == "Reduced" || mode == "Skip" ? "Normal" : mode, mode == "Reduced"); yield return Art073Settle(.2f);
                Assert.That(app.ThemeId11, Is.EqualTo(theme));
                TestContext.WriteLine("U02 " + theme + " / " + mode);
                if (mode == "Normal")
                {
                    var tip = Offer116(shelf[0]).GetComponent<Art07HoverTip>(); tip.show(); Canvas.ForceUpdateCanvases();
                    var sheet = FindActive<RectTransform>("ContentTooltip");
                    Assert.That(Row116(sheet, "MergePreviewTitle116"), Is.EqualTo("购买即合成钻石"));
                    Assert.That(Row116(sheet, "MergeCashOut116"), Does.StartWith("重复的附魔换成"));
                    AssertHoverSeen116(sheet, theme + " merge preview");
                    tip.hide(); Canvas.ForceUpdateCanvases();
                }
                string suffix = theme == GameTheme.DefaultId ? "" : "-" + theme;
                var view = app.Session.DuplicateCardViewOf(shelf[0]); Assert.That(view.wouldMerge, Is.True, mode);
                var lines = ShopLootView116.Preview(app.Config, app.Session.State.controllers, view, "", e => e, false);
                var before = app.Session.State; string kept = before.controllers[0].instanceId, other = before.controllers[2].instanceId;
                long gold = before.gold, price = app.Session.GetOfferPrice(before.shop.offers.Single(o => o.offerId == shelf[0]));
                Click("Buy_" + shelf[0]);
                var after = app.Session.State;
                Assert.That(after.controllers.Select(c => c.definitionId + ":" + c.star), Is.EqualTo(new[] { "C46:2", "C10:1", "C13:1" }), mode);
                Assert.That(after.controllers[0].instanceId, Is.EqualTo(kept), mode);
                Assert.That(after.controllers[0].Enchantments(), Is.EqualTo(view.mergePreview.enchantmentIds), mode);
                Assert.That(after.gold, Is.EqualTo(gold - price + view.mergePreview.cashOutGold), mode);
                Assert.That((lines.cardsAfter, lines.slotsAfter), Is.EqualTo((after.controllers.Count, ControllerRules.OrdinaryUsed(after.controllers, app.Config))), mode);
                string receipt = ShopLootView116.MergeReceipt(app.Config, after.lastEffects, id => app.Config.Controller(id).displayName, EnchantShort116);
                Assert.That(app.TransactionVisualPlaying07, Is.EqualTo(mode != "Instant"), mode);
                if (mode == "Normal")
                {
                    var motion = app.canvas.transform.Find("Art07TransactionMotion").GetComponent<Art07TransactionMotion>();
                    Assert.That(motion.Kind, Is.EqualTo("merge116")); Assert.That(motion.Duration, Is.EqualTo(GameApp.MergeDuration116).Within(.001f));
                    app.enabled = false;
                    try
                    {
                        var fly0 = FindActive<RectTransform>("MergeFly116_0"); var fly1 = FindActive<RectTransform>("MergeFly116_1"); var keptStandIn = FindActive<RectTransform>("MergeKept116");
                        var to = V06ScreenRect(FindActive<RectTransform>("Controller_" + kept));
                        var start0 = V06ScreenRect(fly0).center; var start1 = V06ScreenRect(fly1).center;
                        Assert.That(Vector2.Distance(start1, V06ScreenRect(Offer116(shelf[0])).center), Is.LessThan(3), "the card bought starts on the shelf");
                        Assert.That(Vector2.Distance(start0, to.center), Is.GreaterThan(10), "the other held copy starts at its own tile");
                        Assert.That(FindActive<RectTransform>("Controller_" + kept).GetComponent<CanvasGroup>().alpha, Is.Zero, "the diamond tile waits for the copies");
                        motion.Tick(.30f, false); Canvas.ForceUpdateCanvases();
                        var mid0 = V06ScreenRect(fly0).center; var mid1 = V06ScreenRect(fly1).center;
                        Assert.That(Vector2.Distance(mid1, to.center), Is.LessThan(Vector2.Distance(start1, to.center)), "halfway: the bought card is nearer the kept tile");
                        Assert.That(Vector2.Distance(mid1, to.center), Is.GreaterThan(5), "halfway: still on its way");
                        Assert.That(Vector2.Distance(mid0, to.center), Is.LessThan(Vector2.Distance(start0, to.center)));
                        Assert.That(FindActive<TextMeshProUGUI>("MergeCaptionText116").text, Is.EqualTo(receipt.Split(new[] { " · " }, StringSplitOptions.None)[0]));
                        Assert.That(keptStandIn.GetComponent<CanvasGroup>().alpha, Is.EqualTo(1).Within(.01f));
                        yield return new WaitForEndOfFrame();
                        var mid = ScreenCapture.CaptureScreenshotAsTexture();
                        try { Directory.CreateDirectory(W7bShots116); File.WriteAllBytes(Path.Combine(W7bShots116, "merge-mid" + suffix + "-" + Screen.width + "x" + Screen.height + ".png"), mid.EncodeToPNG()); }
                        finally { UnityEngine.Object.Destroy(mid); }
                        motion.Tick(.25f, false); Canvas.ForceUpdateCanvases();
                        Assert.That(Vector2.Distance(V06ScreenRect(fly1).center, to.center), Is.LessThan(3), "the copies meet at the kept tile");
                        motion.Tick(1, false);
                    }
                    finally { app.enabled = true; }
                }
                else if (mode == "Skip") app.SkipVisual();
                yield return WaitForIdle(); yield return null; Canvas.ForceUpdateCanvases();
                Assert.That(app.TransactionVisualPlaying07, Is.False, mode); Assert.That(HasActive("MergeMotion116"), Is.False, mode + ": nothing of the motion is left");
                var keptGroup = FindActive<RectTransform>("Controller_" + kept).GetComponent<CanvasGroup>();
                Assert.That(keptGroup == null ? 1 : keptGroup.alpha, Is.EqualTo(1), mode + ": the diamond tile is shown");
                Assert.That(app.Session.State.controllers.Any(c => c.instanceId == other), Is.False, mode);
                Assert.That(app.LastTransactionSummary07, Is.EqualTo(receipt), mode);
                Assert.That(receipt, Does.StartWith("三张 稳稳乘数 合成钻石 稳稳乘数"));
                // The receipt also shows as a notice once the shop is idle.
                double limit = Time.realtimeSinceStartupAsDouble + 2; while (!HasActive("Toast") && Time.realtimeSinceStartupAsDouble < limit) yield return null;
                Assert.That(FindActive<RectTransform>("Toast").GetComponentsInChildren<TextMeshProUGUI>().First(t => t.name == "Text").text, Does.StartWith("三张 稳稳乘数 合成钻石"), mode);
                string current = W7bStateOf116(), shown = W7bScreenOf116();
                if (hash == null) { hash = current; screen = shown; }
                Assert.That(current, Is.EqualTo(hash), mode + ": the same state");
                Assert.That(shown, Is.EqualTo(screen), mode + ": the same screen");
                if (mode == "Normal")
                {
                    var toast = FindActive<RectTransform>("Toast").GetComponent<CanvasGroup>(); Assert.That(toast.alpha, Is.EqualTo(1).Within(.001f), "the notice is fully in, not fading");
                    yield return ShotW7b116("merge-end" + suffix, false);
                }
            }
            app.ApplyTheme11(GameTheme.DefaultId);
        }

        /// <summary>
        /// W7B-4 (U02) for the longest words: the merge preview of the two cards that are not unique with the longest effect,
        /// rules and diamond effect, and of the growth card with the longest (its preview has every line: a repeated
        /// enchantment turned into gold, the growth reading, the cards after), stays whole inside the window.
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_4_TheLongestMergeHoversStayInTheWindow()
        {
            AssertWindow116();
            var catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards;
            Func<CardFaceView116.CatalogCard, int> length = c => (c.effect + string.Concat(c.tips) + c.diamond.effect).Length;
            var plain = catalog.Where(c => !app.Config.shop.uniqueControllerIds.Contains(c.id));
            var ids = plain.OrderByDescending(length).Take(2).Concat(plain.Where(c => ControllerRules.HasGrowth(c.id)).OrderByDescending(length).Take(1)).Select(c => c.id).Distinct().ToArray();
            foreach (string id in ids)
            {
                string[] shelf = null;
                var s = W7bEdit116(W7bShop116(), x => { W7bHold116(x, id + ":slotless", id); shelf = W7bShelf116(x, id + ":slotless"); x.gold = 200; });
                yield return W7bOpen116(s);
                var view = app.Session.DuplicateCardViewOf(shelf[0]); Assert.That(view.wouldMerge, Is.True, id);
                yield return WaitToasts116();
                var tip = Offer116(shelf[0]).GetComponent<Art07HoverTip>(); tip.show(); Canvas.ForceUpdateCanvases();
                var sheet = FindActive<RectTransform>("ContentTooltip");
                Assert.That(Row116(sheet, "MergeCashOut116"), Does.StartWith("重复的附魔换成"), id);
                Assert.That(Row116(sheet, "MergeCount116"), Does.StartWith("买下后：共 2 → 1 张"), id);
                if (ControllerRules.HasGrowth(id)) Assert.That(Row116(sheet, "MergeGrowth116"), Does.StartWith("成长取三张里最高的一份"), id);
                TestContext.WriteLine(id + ": hover " + V06ScreenRect(sheet) + " in a " + Screen.width + "x" + Screen.height + " window");
                AssertHoverSeen116(sheet, "merge hover " + id);
                tip.hide(); Canvas.ForceUpdateCanvases();
            }
        }

        // ---- W7B-5 (R05): the diamond upgrade's picker ----------------------------------------------------------------------
        /// <summary>
        /// W7B-5: nine one-star cards (连庄, a unique card, among them) and a diamond: nine candidates in rows, before and after
        /// side by side (the after tile is a diamond), never over each other, on pages; the unique card is a candidate; taking
        /// it plays the change into a diamond and the receipt says so. Holding only diamonds: no candidate, and the reason with
        /// the cash-out. Writes "diamond-upgrade-picker".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_5_TheDiamondUpgradeShowsEveryCandidateBeforeAndAfter()
        {
            AssertWindow116();
            var s = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46", "C54", "C10", "C13", "C08", "C06", "C12:slotless", "C20:slotless", "C57:slotless", "C56*"); W7bDiamondLoot116(x); });
            yield return W7bOpen116(s);
            Assert.That(app.LootPage15, Is.True);
            var candidates = app.Session.State.shop.offers.Where(o => o.category == GameSession.DiamondUpgradeCategory).ToArray();
            Assert.That(candidates.Length, Is.EqualTo(9)); Assert.That(candidates.Any(o => o.contentId == "C54"), Is.True, "the unique card is a candidate");
            var panel = FindActive<RectTransform>("LootChoices15"); var panelBox = V06ScreenRect(panel);
            var seen = new HashSet<string>(); var errors = new List<string>(); int pages = 0;
            for (int guard = 0; guard < 6; guard++)
            {
                pages++;
                var rows = candidates.Where(o => HasActive("Product_" + o.offerId)).Select(o => (o, FindActive<RectTransform>("Product_" + o.offerId))).ToArray();
                Assert.That(rows.Length, Is.GreaterThan(0));
                var order = app.canvas.GetComponentsInChildren<Graphic>(false);
                for (int i = 0; i < rows.Length; i++)
                {
                    var (offer, row) = rows[i]; var box = V06ScreenRect(row); seen.Add(offer.offerId); string at = "row " + offer.contentId;
                    if (!Inside115(box, panelBox)) errors.Add(at + ": outside the panel");
                    for (int j = i + 1; j < rows.Length; j++) if (W13Overlap(box, V06ScreenRect(rows[j].Item2))) errors.Add(at + " overlaps " + rows[j].Item1.contentId);
                    var beforeTile = Active116(row, "DiamondBefore116"); var afterTile = Active116(row, "DiamondAfter116");
                    if (beforeTile == null || afterTile == null) { errors.Add(at + ": a tile is missing"); continue; }
                    if (Active116(beforeTile, "DiamondFrame116") != null || Active116(afterTile, "DiamondFrame116") == null) errors.Add(at + ": before is one star, after is a diamond");
                    if (!Inside115(V06ScreenRect((RectTransform)beforeTile), box) || !Inside115(V06ScreenRect((RectTransform)afterTile), box)) errors.Add(at + ": a tile is outside its row");
                    var catalog = JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.Single(c => c.id == offer.contentId);
                    if (Row116(row, "DiamondBeforeEffect116")?.Replace("\n", "") != catalog.effect) errors.Add(at + ": before says '" + Row116(row, "DiamondBeforeEffect116") + "'");
                    if (Row116(row, "DiamondAfterEffect116")?.Replace("\n", "") != catalog.diamond.effect) errors.Add(at + ": after says '" + Row116(row, "DiamondAfterEffect116") + "'");
                    foreach (var label in row.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t => !string.IsNullOrWhiteSpace(t.text)))
                    {
                        W13GlyphCheck(label, at, order, errors);
                        if (!Inside115(V06ScreenRect(label.rectTransform), box, 2)) errors.Add(at + ": " + label.name + " is outside its row");
                    }
                }
                if (pages == 1) { Assert.That(errors, Is.Empty, string.Join("\n", errors)); yield return ShotW7b116("diamond-upgrade-picker"); }
                if (!HasActive("DiamondNext116") || !Button("DiamondNext116").interactable) break;
                Click("DiamondNext116"); yield return null; Canvas.ForceUpdateCanvases();
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            Assert.That(seen.Count, Is.EqualTo(9), "every candidate is on a page"); Assert.That(pages, Is.GreaterThan(1), "nine rows take more than one page");
            // The unique card: back to its page, then upgraded.
            var unique = candidates.Single(o => o.contentId == "C54");
            for (int guard = 0; guard < 6 && !HasActive("Product_" + unique.offerId); guard++) { Click("DiamondPrev116"); yield return null; }
            Click("Buy_" + unique.offerId); var motion = app.TransactionVisualKind07; yield return WaitForIdle(); yield return null;
            Assert.That(motion, Is.EqualTo("diamond_upgrade116"));
            Assert.That(app.Session.State.controllers.Single(c => c.definitionId == "C54").star, Is.EqualTo(2));
            Assert.That(app.LastTransactionSummary07, Is.EqualTo(app.Config.Controller("C54").displayName + " 升为钻石"));
            Assert.That(Active116(FindActive<RectTransform>("Controller_" + app.Session.State.controllers.Single(c => c.definitionId == "C54").instanceId), "DiamondFrame116"), Is.Not.Null);

            var only = W7bEdit116(W7bShop116(), x => { W7bHold116(x, "C46*", "C13*"); W7bDiamondLoot116(x); });
            yield return W7bOpen116(only);
            Assert.That(Text10("LootOnlyCash15").Replace("\n", ""), Is.EqualTo(ShopLootView116.NoCandidate));
            VisibleText115(FindActive<TextMeshProUGUI>("LootOnlyCash15"), "the reason");
            Assert.That(Button("LootCashOut15").interactable, Is.True);
        }

        /// <summary>W9 Q04, RULES_DELTA 2.3 and 4-d: the claimed L7 row still compares the original one-star
        /// reading with the diamond. Only the tile representing the held card opens its hover and details.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W9_L7_ClaimKeepsTheOneStarComparisonAndMovesInspectionToTheDiamond()
        {
            AssertWindow116();
            var s = W7bEdit116(W7bShop116(), x =>
            {
                // Choose the second 深蓝. A lookup by definition alone would bind the other copy.
                W7bHold116(x, "C56", "C56:base10", "C55");
                x.controllers[0].state.growth = 80;
                x.controllers[1].state.growth = 40;
                x.controllers[2].state.growth = 9;
                W7bDiamondLoot116(x);
            });
            yield return W7bOpen116(s);
            var original = app.Session.State;
            var target = original.controllers[1];
            string OfferId(ControllerInstance c) => original.shop.offers.Single(o => o.category == GameSession.DiamondUpgradeCategory && o.targetInstanceId == c.instanceId).offerId;
            var copy = JsonUtility.FromJson<CardFaceView116.Catalog>(Resources.Load<TextAsset>("Data/CardText114").text).cards.Single(c => c.id == "C56");
            // C56 starts at +1, C55 at +12. The same accumulated growth is read at four times its one-star value.
            var numbers = new[] { (one: "+1.8", two: "+7.2"), (one: "+1.4", two: "+5.6"), (one: "+21", two: "+84") };

            IEnumerator CheckComparison(bool claimed)
            {
                Assert.That(app.LootPage15, Is.True);
                var errors = new List<string>();
                var state = app.Session.State;
                Assert.That(state.controllers.Select(c => c.instanceId), Is.EqualTo(original.controllers.Select(c => c.instanceId)));
                for (int i = 0; i < original.controllers.Count; i++)
                {
                    var one = original.controllers[i];
                    var two = one.Clone(); two.star = 2;
                    bool selected = claimed && one.instanceId == target.instanceId;
                    var held = state.controllers[i];
                    Assert.That(held.star, Is.EqualTo(selected ? 2 : 1), one.instanceId);
                    Assert.That(held.state.growth, Is.EqualTo(one.state.growth), one.instanceId);
                    Assert.That(held.Enchantments(), Is.EqualTo(one.Enchantments()), one.instanceId);
                    var row = FindActive<RectTransform>("Product_" + OfferId(one));
                    var before = (RectTransform)Active116(row, "DiamondBefore116");
                    var after = (RectTransform)Active116(row, "DiamondAfter116");
                    Assert.That(before, Is.Not.Null, row.name); Assert.That(after, Is.Not.Null, row.name);
                    CheckCardMarks116(before, one, GameApp.CardSize13.Tile, row.name + " before", errors);
                    CheckCardMarks116(after, two, GameApp.CardSize13.Tile, row.name + " after", errors);
                    Assert.That(Row116(before, "State"), Is.EqualTo(numbers[i].one), row.name + " one star");
                    Assert.That(Row116(after, "State"), Is.EqualTo(numbers[i].two), row.name + " diamond");
                    var buy = Button("Buy_" + OfferId(one));
                    Assert.That(buy.IsInteractable(), Is.EqualTo(!claimed), row.name);
                    Assert.That(Row116((RectTransform)buy.transform, "Label"), Is.EqualTo(selected ? "已升级" : claimed ? "未选" : "升为钻石"));
                    if (claimed && !selected) Assert.That(row.GetComponent<CanvasGroup>().blocksRaycasts, Is.False, row.name);
                }
                Assert.That(errors, Is.Empty, string.Join("\n", errors));
                var chosen = FindActive<RectTransform>("Product_" + OfferId(target));
                Assert.That(Row116(chosen, "DiamondBeforeTitle116"), Is.EqualTo("升级前 · 一星"));
                Assert.That(Row116(chosen, "DiamondAfterTitle116"), Is.EqualTo("升级后 · 钻石"));
                Assert.That(Row116(chosen, "DiamondBeforeEffect116")?.Replace("\n", ""), Is.EqualTo(copy.effect));
                Assert.That(Row116(chosen, "DiamondAfterEffect116")?.Replace("\n", ""), Is.EqualTo(copy.diamond.effect));
                var preview = Active116(chosen, claimed ? "DiamondBefore116" : "DiamondAfter116");
                var live = Active116(chosen, claimed ? "DiamondAfter116" : "DiamondBefore116");
                Assert.That(preview.GetComponent<UnityEngine.UI.Button>().IsInteractable(), Is.False, preview.name);
                var stale = preview.GetComponent<Art07HoverTip>();
                Assert.That(stale == null || !stale.isActiveAndEnabled || stale.show == null, Is.True, preview.name + " retained a hover for the held card");
                var inspect = live.GetComponent<UnityEngine.UI.Button>();
                Assert.That(inspect.IsInteractable(), Is.True, live.name);
                var tip = live.GetComponent<Art07HoverTip>();
                Assert.That(tip != null && tip.isActiveAndEnabled && tip.show != null, Is.True, live.name);
                string reading = "加成 " + (claimed ? numbers[1].two : numbers[1].one);
                tip.show(); Canvas.ForceUpdateCanvases();
                var hover = FindActive<RectTransform>("ContentTooltip");
                Assert.That(Row116(hover, "State"), Is.EqualTo(reading));
                Assert.That(EffectMissing119(hover, claimed ? copy.diamond.effect : copy.effect, "Description", reading), Is.Empty); // V1.1.9: the effect in parts
                tip.hide();
                inspect.onClick.Invoke(); yield return null; Canvas.ForceUpdateCanvases();
                Assert.That(Text10("SkillTitle"), Is.EqualTo(claimed ? "效果 · 钻石" : "效果"));
                Assert.That(Text10("CurrentBody"), Does.Contain(reading).And.Not.Contain("当前"));
                W11Invoke("CloseModal"); yield return Settle116(true, false);
            }

            yield return CheckComparison(false);
            Click("Buy_" + OfferId(target)); yield return WaitForIdle(); yield return Settle116(true, false);
            var receipt = app.Session.State;
            Assert.That(receipt.gold, Is.EqualTo(original.gold));
            Assert.That(receipt.shop.groups.Single(g => g.groupId == "LOOT").closed, Is.True);
            Assert.That(receipt.shop.offers.Single(o => o.offerId == OfferId(target)).sold, Is.True);
            var upgrade = receipt.lastEffects.Single(e => e.kind == "ControllerDiamondUpgraded");
            Assert.That((upgrade.sourceId, upgrade.detail, upgrade.oldValue, upgrade.newValue), Is.EqualTo(("C56", target.instanceId, 1L, 2L)));
            Assert.That(app.LastTransactionSummary07, Is.EqualTo("深蓝 升为钻石"));
            yield return CheckComparison(true);
            yield return ShotW7b116("diamond-upgrade-claimed");
        }

        // ---- W7B-6: the displays that were one-star only, on screen -------------------------------------------------------------
        /// <summary>W7B-6 on screen: a sale with a diamond 回收大王 says and pays its 3 gold; a diamond 替罪羊's stage preview says
        /// the uses it keeps; the fund's settlement line says +12 for a diamond.</summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_6_TheDiamondDisplaysOnScreen()
        {
            AssertWindow116();
            var s = W7bEdit116(W7bShop116(), x => W7bHold116(x, "C140*", "C46"));
            yield return W7bOpen116(s);
            string card = app.Session.State.controllers[1].instanceId; long price = app.Session.GetControllerSalePrice(card), bonus = app.Session.GetControllerSaleBonus(card);
            Assert.That(bonus, Is.EqualTo(3));
            Click("Controller_" + card); yield return null; Canvas.ForceUpdateCanvases();
            Assert.That(FindActive<TextMeshProUGUI>("PriceBody").text, Does.Contain("卖价 " + price + " 金币，另得 3 金币（钻石回收大王）"));
            Click("SellController"); yield return null;
            Assert.That(Button("ConfirmSale").GetComponentInChildren<TextMeshProUGUI>().text, Is.EqualTo("卖出 +" + (price + 3) + " 金币"));
            long gold = app.Session.State.gold; Click("ConfirmSale"); yield return WaitForIdle();
            Assert.That(app.Session.State.gold, Is.EqualTo(gold + price + 3));

            // The scapegoat before the boss stage of the first chapter: a diamond keeps three uses.
            var goat = W7bEdit116(W7bShop116(2), x => W7bHold116(x, "C131*", "C52*"));
            yield return W7bOpen116(goat);
            Click("LeaveShop"); yield return WaitForIdle(); yield return Art073Settle(.3f);
            Assert.That(app.Session.State.phase, Is.EqualTo("StagePreview"));
            Assert.That(app.Session.EntryView().scapegoatUsesLeft, Is.EqualTo(3));
            Assert.That(Text10("ModifierLift").Replace("\n", ""), Is.EqualTo("替罪羊会在本关开始时解除这个减益，之后还能再用 3 次"));
            VisibleText115(FindActive<TextMeshProUGUI>("ModifierLift"), "the boss card's scapegoat line");
            Assert.That(Text10("ControllerOrderWarning").Replace("\n", ""), Does.Contain("替罪羊会在本关开始时解除首领减益，之后还能再用 3 次。"));
            // The boss stage cleared: the diamond fund's line says +12.
            Click("StartStage"); yield return WaitForIdle(); app.SkipVisual(); yield return null;
            var q = Qualified116(app.Session.State).State; SaveNormal116(q); app.ReturnNormalWorkspace(); yield return null;
            var ended = app.Send(new SessionCommand { kind = CommandKind.EndStage }); Assert.That(ended.accepted, Is.True, ended.error);
            app.SkipVisual(); yield return Art073Settle(.3f); if (HasActive("SkipSettlementReveal07")) Click("SkipSettlementReveal07"); yield return null;
            Assert.That(ended.receipt.effects.Single(e => e.kind == "FundAccrued").newValue, Is.EqualTo(12));
            for (int i = 0; i < 2 && !HasActive("FundGrowth"); i++) { Click("SettlementDetailsToggle15"); yield return null; Canvas.ForceUpdateCanvases(); }
            var fund = app.canvas.GetComponentsInChildren<TextMeshProUGUI>(true).FirstOrDefault(t => t.name == "FundGrowth" && t.gameObject.activeInHierarchy);
            Assert.That(fund, Is.Not.Null, "the settlement lists the fund"); Assert.That(fund.text, Does.Contain("卖价 +12"));
        }

        // ---- the 720p shop: 遥控骰子 keeps its text ---------------------------------------------------------------------------------
        /// <summary>
        /// The goods rows of the shop keep their short text at 1280x720 (W7a's picture showed 遥控骰子 with its name only): in a
        /// shop of six goods (two rows, as a shop usually has), the items on sale - 遥控骰子, the longest short text of the items,
        /// and 红色浪潮 - print their whole short text (since V1.1.7 the shelf's own words), seen. Writes "shop-goods".
        /// </summary>
        [UnityTest, Timeout(300000)] public IEnumerator PLAY_W7B_7_EveryItemRowKeepsItsText()
        {
            AssertWindow116();
            string[] items = { "I03", "I01" };
            var s = W7bEdit116(W7bShop116(), x =>
            {
                x.shop.offers.RemoveAll(o => o.category == "consumable" && string.IsNullOrEmpty(o.groupId));
                x.consumableOfferPurchases = Math.Max(x.consumableOfferPurchases, items.Length - app.Config.shop.initialConsumableOffers);
                foreach (string id in items) x.shop.offers.Add(new ShopOffer { offerId = "OFFER_" + (x.nextOfferSerial++).ToString("D5"), batchId = x.shop.generationId + "/consumable", category = "consumable", contentId = id, basePrice = app.Config.Consumable(id).baseBuyPrice });
                x.gold = 200;
            });
            yield return W7bOpen116(s);
            var order = app.canvas.GetComponentsInChildren<Graphic>(false); var errors = new List<string>();
            int goods = app.Session.State.shop.offers.Count(o => string.IsNullOrEmpty(o.groupId) && (o.category == "hand_upgrade" || o.category == "color_upgrade" || o.category == "consumable" || o.category == "service"));
            TestContext.WriteLine("goods on the shelf: " + goods);
            Assert.That(goods, Is.LessThanOrEqualTo(6), "two rows of goods");
            foreach (var offer in app.Session.State.shop.offers.Where(o => o.category == "consumable" && string.IsNullOrEmpty(o.groupId)))
            {
                var row = FindActive<RectTransform>("Product_" + offer.offerId);
                var body = Active116(row, "ShortText11")?.GetComponent<TextMeshProUGUI>();
                string expected = GameApp.ShelfWords117[offer.contentId].Replace("\n", ""); // V1.1.7 S1: an item cell says the shelf's own words; the hover keeps the configured sentence
                string Box(string child) { var t = row.Find(child) as RectTransform; return t == null ? "-" : V06ScreenRect(t) + (t.gameObject.activeSelf ? "" : " (hidden)"); }
                var any = row.Find("ShortText11")?.GetComponent<TextMeshProUGUI>();
                string where = offer.contentId + " row " + V06ScreenRect(row) + " name " + Box("Name") + " category " + Box("Category13") + " picture " + Box("RarityFrame13") + " price " + Box("Buy_" + offer.offerId)
                    + " text " + Box("ShortText11") + (any == null ? "" : " '" + any.text.Replace("\n", "/") + "' size " + any.fontSize + " lines " + any.textInfo.lineCount + " preferred " + any.GetPreferredValues(any.text, any.rectTransform.rect.width, 0));
                TestContext.WriteLine(where);
                if (body == null) { errors.Add(offer.contentId + ": no short text (" + where + ")"); continue; }
                if (body.text.Replace("\n", "") != expected) errors.Add(offer.contentId + ": says '" + body.text + "', expected '" + expected + "'");
                var glyphs = W13GlyphCheck(body, offer.contentId, order, errors);
                if (!Inside115(V06ScreenRect(body.rectTransform), V06ScreenRect(row), 2)) errors.Add(offer.contentId + ": the text is outside its row");
                foreach (string other in new[] { "Name", "Category13" })
                {
                    var label = Active116(row, other)?.GetComponent<TextMeshProUGUI>();
                    if (label != null && W11bGlyphRects(label).Any(g => glyphs.Any(b => W13Overlap(g, b)))) errors.Add(offer.contentId + ": the text runs into " + other);
                }
                var price = Active116(row, "Buy_" + offer.offerId);
                if (price != null && glyphs.Any(g => W13Overlap(g, V06ScreenRect((RectTransform)price)))) errors.Add(offer.contentId + ": the text runs under the price button");
            }
            Assert.That(errors, Is.Empty, string.Join("\n", errors));
            yield return ShotW7b116("shop-goods");
        }
    }
}
