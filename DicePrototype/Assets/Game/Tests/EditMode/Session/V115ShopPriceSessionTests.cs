using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    /// <summary>
    /// V1.1.5 independent review round 3, F08 (evidence/v115/review/round3-7cbb7a85.md): a bought offer stays on the shelf,
    /// and its price was quoted again from the state its own purchase had changed, so a scatter upgrade bought for 2 showed
    /// 3 (the next level's price). A bought offer now keeps what was paid (<see cref="ShopOffer.paidPrice"/>), the session
    /// prices it at that, and a saved run keeps it. Goods whose own purchase raises their next price: a hand upgrade, a
    /// colour upgrade, the extra card slot (O08) and the advisor (O10).
    /// </summary>
    public sealed class V115ShopPriceSessionTests : SessionTestSupport
    {
        [TestCase("hand_upgrade", "scatter")]
        [TestCase("hand_upgrade", "all_red")]
        [TestCase("service", "O08")]
        [TestCase("service", "O10")]
        public void F08_ABoughtOfferIsPricedAtWhatWasPaidAndKeepsItThroughAReload(string category, string contentId)
        {
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x, category, contentId); });
            var quoted = s.State.shop.offers.Single(o => o.offerId == offer);
            int price = s.GetOfferPrice(quoted);
            Assert.That(price, Is.GreaterThan(0)); Assert.That(quoted.paidPrice, Is.Zero, "nothing is paid before the purchase");
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            var bought = s.State.shop.offers.Single(o => o.offerId == offer);
            Assert.That(s.State.gold, Is.EqualTo(100 - price), "the purchase costs its quote");
            Assert.That(bought.sold, Is.True); Assert.That(bought.paidPrice, Is.EqualTo(price));
            Assert.That(s.GetOfferPrice(bought), Is.EqualTo(price), "a bought offer is priced at what was paid");
            Assert.That(s.GetOfferNetPrice(bought), Is.EqualTo(price));
            // The same good offered again now costs more: its own purchase raised the level or the count.
            string next = null; var later = Edit(s, x => next = PutOffer(x, category, contentId));
            Assert.That(later.GetOfferPrice(later.State.shop.offers.Single(o => o.offerId == next)), Is.GreaterThan(price));
            var restored = new GameSession(cfg, new MemorySaveStore(), s.State);
            var reloaded = restored.State.shop.offers.Single(o => o.offerId == offer);
            Assert.That(reloaded.paidPrice, Is.EqualTo(price)); Assert.That(restored.GetOfferNetPrice(reloaded), Is.EqualTo(price), "a reload keeps what was paid");
        }

        [Test] public void F08_APaidPriceBelongsOnlyToABoughtShelfOffer()
        {
            const string invalid = "商品买价无效。";
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x, "hand_upgrade", "scatter"); });
            Assert.That(() => Edit(s, x => x.shop.offers.Single(o => o.offerId == offer).paidPrice = 2), Throws.Exception.With.Message.EqualTo(invalid), "an unsold offer has paid nothing");
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(() => Edit(s, x => x.shop.offers.Single(o => o.offerId == offer).paidPrice = -1), Throws.Exception.With.Message.EqualTo(invalid), "never negative");
            Assert.That(Edit(s, x => { }).State.shop.offers.Single(o => o.offerId == offer).paidPrice, Is.GreaterThan(0), "the sound record loads");
        }

        // Independent review round 4, F10 (evidence/v115/review/round4-b8b8d2e2.md): a restored run accepted any price that was
        // not negative for a bought offer, so a scatter upgrade bought for 2 could read 0, 3 or 2,147,483,647. The purchase's
        // own receipt holds the price charged, and the bought offer must show exactly that.
        private const string Mismatch = "商品买价与购买回执不符。";
        private static EffectRecord Purchase(RunState s, string offer) => s.processedReceipts.SelectMany(r => r.effects).Single(e => e.kind == "Purchased" && e.detail == offer);

        [Test] public void F10_ARestoredBoughtOfferShowsOnlyWhatItsReceiptCharged()
        {
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x, "hand_upgrade", "scatter"); });
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            int paid = s.State.shop.offers.Single(o => o.offerId == offer).paidPrice;
            Assert.That(Purchase(s.State, offer).oldValue, Is.EqualTo(paid), "the receipt holds the price charged");
            foreach (int edited in new[] { 0, paid - 1, paid + 1, int.MaxValue })
                Assert.That(() => Edit(s, x => x.shop.offers.Single(o => o.offerId == offer).paidPrice = edited), Throws.Exception.With.Message.EqualTo(Mismatch), "paid " + paid + ", edited to " + edited);
            // The receipt and the shelf must agree both ways: a receipt for an offer still for sale, or a second receipt.
            Assert.That(() => Edit(s, x => { var o = x.shop.offers.Single(y => y.offerId == offer); o.sold = false; o.paidPrice = 0; }), Throws.Exception.With.Message.EqualTo(Mismatch), "an offer for sale was not bought");
            Assert.That(() => Edit(s, x => x.processedReceipts.Last().effects.Add(Purchase(x, offer).Clone())), Throws.Exception.With.Message.EqualTo(Mismatch), "one purchase, one receipt");
            // The receipt is the purchase's own: changing its price with the offer's, or moving it to another command, does
            // not make a sound run, because the Buy command, its offer and its gold no longer add up.
            Assert.That(() => Edit(s, x => { x.shop.offers.Single(o => o.offerId == offer).paidPrice = 0; Purchase(x, offer).oldValue = 0; }), Throws.Exception.With.Message.EqualTo(Mismatch), "the gold paid was " + paid);
            Assert.That(() => Edit(s, x => { x.shop.offers.Single(o => o.offerId == offer).paidPrice = int.MaxValue; Purchase(x, offer).oldValue = int.MaxValue; }), Throws.Exception.With.Message.EqualTo(Mismatch), "more than the gold there was");
            Assert.That(() => Edit(s, x => { var e = Purchase(x, offer); x.processedReceipts.Single(r => r.effects.Contains(e)).effects.Remove(e); x.processedReceipts.First().effects.Add(e); }),
                Throws.Exception.With.Message.EqualTo(Mismatch), "a purchase belongs to its Buy command");
            var restored = new GameSession(cfg, new MemorySaveStore(), s.State);
            Assert.That(restored.GetOfferNetPrice(restored.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(paid), "the sound run loads");
        }

        [Test] public void F10_ACardBoughtFromTheShelfKeepsOnePriceInBothRecords()
        {
            string offer = null;
            var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x, "controller", "C02"); });
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            var bought = s.State.shop.offers.Single(o => o.offerId == offer);
            Assert.That(bought.paidPrice, Is.GreaterThan(1));
            Assert.That(s.State.shop.paidControllerPrices.Single(p => p.instanceId == bought.controller.instanceId).paid, Is.EqualTo(bought.paidPrice));
            Assert.That(() => Edit(s, x => x.shop.paidControllerPrices.Single(p => p.instanceId == bought.controller.instanceId).paid = bought.paidPrice - 1), Throws.Exception.With.Message.EqualTo(Mismatch));
            Assert.That(() => Edit(s, x => { x.shop.offers.Single(o => o.offerId == offer).paidPrice = bought.paidPrice - 1; x.shop.paidControllerPrices.Single(p => p.instanceId == bought.controller.instanceId).paid = bought.paidPrice - 1; }),
                Throws.Exception.With.Message.EqualTo(Mismatch), "both records changed together still disagree with the receipt");
        }

        [Test] public void F10_OnlyADebugWorkspaceHoldsABoughtOfferWithoutItsReceipt()
        {
            string offer = null;
            // T-049: the fixture's last receipt leaves the gold it gives the run, so the copy made normal below is a sound run.
            var s = Edit(Shop(), x => { x.gold = 100; x.processedReceipts.Last().goldAfter = x.gold; offer = PutOffer(x, "hand_upgrade", "scatter"); });
            Do(s, CommandKind.Buy, c => c.offerId = offer);
            int paid = s.State.shop.offers.Single(o => o.offerId == offer).paidPrice;
            // A debug workspace starts without the receipts of the run it copies; the bought offer keeps its price. The copy
            // is made from a normal run, as the game's debug panel does: until its first command it is not yet isDebug.
            var normal = Edit(s, x => x.isDebug = false);
            Assert.That(normal.State.isDebug, Is.False); Assert.That(normal.State.debugWorkspace, Is.False);
            var workspace = GameSession.CreateDebugWorkspace(cfg, new MemorySaveStore(), normal.State);
            Assert.That(workspace.State.isDebug, Is.False); Assert.That(workspace.State.debugWorkspace, Is.True);
            Assert.That(workspace.State.processedReceipts, Is.Empty);
            Assert.That(workspace.GetOfferNetPrice(workspace.State.shop.offers.Single(o => o.offerId == offer)), Is.EqualTo(paid));
            Assert.That(new GameSession(cfg, new MemorySaveStore(), workspace.State).State.shop.offers.Single(o => o.offerId == offer).paidPrice, Is.EqualTo(paid), "the copy reloads");
            // A normal run keeps every receipt, so a bought offer without one is not a sound save.
            Assert.That(() => Edit(s, x => { x.isDebug = false; foreach (var r in x.processedReceipts) r.effects.RemoveAll(e => e.kind == "Purchased" && e.detail == offer); }),
                Throws.Exception.With.Message.EqualTo(Mismatch));
        }

        // Independent review round 7, F20 (evidence/v115/review/round7-ad76e25c.md): a purchase edited together with its own
        // receipt (nothing paid, the receipt and the purchase keeping the gold there was) adds up on its own, so the run loaded
        // and the bought offer read 0. In a run the gold runs on from each command's receipt to the next and to the wallet.
        private const string Broken = "命令回执的金币前后不接。";
        /// <summary>
        /// A normal run (not a debug workspace) in the shop holding this much gold as if it had earned it: the fixture's shop is
        /// made in a debug copy, so the receipt of its last command is set to have left the gold the run holds.
        /// </summary>
        private GameSession NormalShop(int gold, System.Action<RunState> more) => Edit(Shop(), x =>
        {
            x.gold = gold; x.processedReceipts.Last().goldAfter = gold; x.isDebug = false; more(x);
        });
        /// <summary>The reviewer's edit of one purchase: it paid nothing, and its receipt and its purchase kept the gold there was.</summary>
        private static void PaidNothing(RunState x, string offer)
        {
            x.shop.offers.Single(o => o.offerId == offer).paidPrice = 0;
            var purchase = Purchase(x, offer); var receipt = x.processedReceipts.Single(r => r.effects.Contains(purchase));
            purchase.oldValue = 0; purchase.newValue = receipt.goldBefore; receipt.goldAfter = receipt.goldBefore;
        }

        [Test] public void F20_APurchaseEditedWithItsOwnReceiptNoLongerJoinsTheGoldAroundIt()
        {
            string first = null, second = null;
            var s = NormalShop(100, x => { first = PutOffer(x, "hand_upgrade", "scatter"); second = PutOffer(x, "hand_upgrade", "all_red"); });
            Assert.That((s.State.isDebug, s.State.debugWorkspace), Is.EqualTo((false, false)), "a normal run");
            Do(s, CommandKind.Buy, c => c.offerId = first); Do(s, CommandKind.Buy, c => c.offerId = second);
            int paid = s.State.shop.offers.Single(o => o.offerId == first).paidPrice;
            Assert.That(paid, Is.GreaterThan(0));
            var receipts = s.State.processedReceipts;
            for (int i = 1; i < receipts.Count; i++) Assert.That(receipts[i].goldBefore, Is.EqualTo(receipts[i - 1].goldAfter), "a played run's gold runs on");
            Assert.That(receipts.Last().goldAfter, Is.EqualTo(s.State.gold));
            Assert.That(new GameSession(cfg, new MemorySaveStore(), s.State).GetOfferNetPrice(s.State.shop.offers.Single(o => o.offerId == first)), Is.EqualTo(paid), "the sound run loads");
            // The first purchase edited: its receipt no longer leaves what the second one started from.
            Assert.That(() => Edit(s, x => { x.isDebug = false; PaidNothing(x, first); }), Throws.Exception.With.Message.EqualTo(Broken), "the first purchase paid " + paid);
            // The last purchase edited: its receipt no longer leaves what the run holds.
            Assert.That(() => Edit(s, x => { x.isDebug = false; PaidNothing(x, second); }), Throws.Exception.With.Message.EqualTo(Broken), "the last purchase");
            // Gold changed in any receipt, or in the wallet alone, breaks the run the same way.
            Assert.That(() => Edit(s, x => { x.isDebug = false; x.gold += 1; }), Throws.Exception.With.Message.EqualTo(Broken), "the wallet alone");
            Assert.That(() => Edit(s, x => { x.isDebug = false; x.processedReceipts[1].goldBefore += 1; }), Throws.Exception.With.Message.EqualTo(Broken), "an earlier receipt");
            // A debug workspace may set its gold: the receipts it keeps are its own, and the chain is not asked of it.
            Assert.That(Edit(s, x => { x.gold += 5; }).State.gold, Is.EqualTo(s.State.gold + 5));
        }
    }
}
