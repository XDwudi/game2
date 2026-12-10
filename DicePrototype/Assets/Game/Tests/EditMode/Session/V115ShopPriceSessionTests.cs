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
    }
}
