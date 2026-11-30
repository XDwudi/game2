using System;
using System.Linq;
using NUnit.Framework;
using DiceCraft.Core;

namespace DiceCraft.Tests
{
    public sealed class ShopTests : SessionTestSupport
    {
        [TestCase(false,39)] [TestCase(true,40)] public void FLOW_E01_RewardUsesOldBalance(bool pig, int expected)
        {
            var s = Selecting(new[] { 4,4,4,4,4 }, new[] { "red","red","red","red","red" }, pig ? new[] { "C01" } : null);
            s = Edit(s, x => x.gold = 27); Do(s, CommandKind.Submit); Do(s, CommandKind.EndStage);
            Assert.That(s.State.gold, Is.EqualTo(expected)); Assert.That(s.State.lastStageSettlement.interest, Is.EqualTo(5)); Assert.That(s.State.lastStageSettlement.interestPrincipal, Is.EqualTo(25));
        }
        [Test] public void FLOW_E02_BuyingPigNeverChangesPriorSettlement()
        {
            string offer = null; var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x, "controller", "C01"); });
            long interest = s.State.lastStageSettlement.interest; Do(s, CommandKind.Buy, c => c.offerId = offer);
            Assert.That(s.State.lastStageSettlement.interest, Is.EqualTo(interest));
            Assert.That(s.Execute(Command(s, CommandKind.Continue)).accepted, Is.False);
        }
        [TestCase("C01")] [TestCase("C02")] [TestCase("C03")] [TestCase("C04")] [TestCase("C05")]
        [TestCase("C06")] [TestCase("C07")] [TestCase("C08")] [TestCase("C09")] [TestCase("C10")]
        [TestCase("C11")] [TestCase("C12")] [TestCase("C13")] [TestCase("C14")] [TestCase("C15")]
        [TestCase("C16")] [TestCase("C17")] [TestCase("C18")] [TestCase("C19")] [TestCase("C20")]
        [TestCase("C21")] [TestCase("C22")] [TestCase("C23")] [TestCase("C24")] [TestCase("C25")]
        [TestCase("C26")] [TestCase("C27")] [TestCase("C28")] [TestCase("C29")] [TestCase("C30")]
        [TestCase("C31")] [TestCase("C32")] [TestCase("C33")] [TestCase("C34")] [TestCase("C35")]
        [TestCase("C36")] [TestCase("C37")] [TestCase("C38")] [TestCase("C39")] [TestCase("C40")]
        [TestCase("C41")] [TestCase("C42")] [TestCase("C43")] [TestCase("C44")] [TestCase("C45")] [TestCase("C46")] [TestCase("C47")] [TestCase("C48")] [TestCase("C49")] [TestCase("C50")] [TestCase("C51")] [TestCase("C52")] [TestCase("C53")]
        // p0.9.0: the 50 new controllers
        [TestCase("C54")] [TestCase("C55")] [TestCase("C56")] [TestCase("C57")] [TestCase("C58")] [TestCase("C59")] [TestCase("C60")] [TestCase("C61")] [TestCase("C62")] [TestCase("C63")] [TestCase("C64")] [TestCase("C65")] [TestCase("C66")] [TestCase("C67")] [TestCase("C68")] [TestCase("C69")] [TestCase("C70")] [TestCase("C71")] [TestCase("C72")] [TestCase("C73")] [TestCase("C74")] [TestCase("C75")] [TestCase("C76")] [TestCase("C77")] [TestCase("C78")] [TestCase("C79")] [TestCase("C80")] [TestCase("C81")] [TestCase("C82")] [TestCase("C83")] [TestCase("C84")] [TestCase("C85")] [TestCase("C86")] [TestCase("C87")] [TestCase("C88")] [TestCase("C89")] [TestCase("C90")] [TestCase("C91")] [TestCase("C92")] [TestCase("C93")] [TestCase("C94")] [TestCase("C95")] [TestCase("C96")] [TestCase("C97")] [TestCase("C98")] [TestCase("C99")] [TestCase("C100")] [TestCase("C101")] [TestCase("C102")] [TestCase("C103")]
        public void CONTENT_ControllerPurchaseDuplicateAndSell(string id)
        {
            if (cfg.removedControllerIds.Contains(id)) {
                var invalid = Shop().State; Equip(invalid, id); Assert.That(() => new GameSession(cfg, new MemorySaveStore(), invalid), Throws.Exception); return;
            }
            string offer = null, second = null;
            var s = Edit(Shop(), x => { x.gold = 100; offer = PutOffer(x,"controller",id); second = offer; });
            var buy = Command(s, CommandKind.Buy); buy.offerId = offer;
            Assert.That(s.Execute(buy).accepted, Is.True); Assert.That(s.State.controllers.Single().contentId, Is.EqualTo(id));
            Assert.That(s.Execute(buy).duplicate, Is.True); Assert.That(s.State.gold, Is.EqualTo(100 - cfg.Controller(id).buyPrice));
            var bad = Command(s, CommandKind.Buy); bad.offerId = second; var before = s.State;
            Assert.That(s.Execute(bad).accepted, Is.False); AssertUnchanged(before,s.State);
            var instance = s.State.controllers.Single().instanceId; Do(s,CommandKind.Sell,c=>c.itemInstanceId=instance);
            Assert.That(s.State.gold, Is.EqualTo(before.gold + Math.Max(1, cfg.Controller(id).buyPrice / 2))); Assert.That(s.State.shop.offers.First(x=>x.offerId==offer).sold,Is.True);
        }
        [Test] public void FLOW_E03_ControllerFullRejectsWithoutRestocking()
        {
            string offer = null; var s = Edit(Shop(), x => { x.gold = 100; Equip(x,"C01","C02","C03","C06","C08"); offer = PutOffer(x,"controller","C05"); }); // p0.9.0: five ordinary slots
            var c = Command(s,CommandKind.Buy); c.offerId=offer; var before=s.State;
            Assert.That(s.Execute(c).accepted,Is.False); AssertUnchanged(before,s.State);
            int count=s.State.shop.offers.Count; Do(s,CommandKind.Sell,c2=>c2.itemInstanceId=s.State.controllers[0].instanceId);
            Assert.That(s.State.shop.offers.Count,Is.EqualTo(count)); Do(s,CommandKind.Buy,c2=>c2.offerId=offer);
        }
        [Test] public void FLOW_E04_SellOnceAndConsumedCannotSell()
        {
            string item=null; var s=Edit(Shop(),x=>item=AddItem(x,"I01")); var c=Command(s,CommandKind.Sell); c.itemInstanceId=item;
            long before = s.State.gold; Assert.That(s.Execute(c).accepted,Is.True); Assert.That(s.Execute(c).duplicate,Is.True);
            Assert.That(s.State.gold,Is.EqualTo(before+1)); c=Command(s,CommandKind.Sell); c.itemInstanceId=item; Assert.That(s.Execute(c).accepted,Is.False);
        }
        [Test] public void FLOW_E05_E06_DiscountChargesOldPriceOnceAndMinimumOne()
        {
            string discount=null,item=null; var s=Edit(Shop(),x=>{x.gold=100;x.itemDiscount=2;discount=PutOffer(x,"service","O02");item=PutOffer(x,"consumable","I04");});
            Do(s,CommandKind.Buy,c=>c.offerId=discount); Assert.That(s.State.gold,Is.EqualTo(99)); Assert.That(s.State.itemDiscount,Is.EqualTo(3));
            Assert.That(s.GetOfferPrice(s.State.shop.offers.First(x=>x.offerId==item)),Is.EqualTo(1)); Do(s,CommandKind.Buy,c=>c.offerId=item);
            var owned=s.State.inventory.Single(); Do(s,CommandKind.Sell,c=>c.itemInstanceId=owned.instanceId); Assert.That(s.State.gold,Is.EqualTo(99));
        }
        [Test] public void FLOW_E07_DiscountDoesNotAffectControllersOrUpgrades()
        {
            string cOffer=null,uOffer=null; var s=Edit(Shop(),x=>{x.gold=100;x.itemDiscount=3;cOffer=PutOffer(x,"controller","C10");uOffer=PutOffer(x,"die_upgrade","U06");});
            Do(s,CommandKind.Buy,c=>c.offerId=cOffer); Do(s,CommandKind.Buy,c=>{c.offerId=uOffer;c.targetDieId="D001";c.targetFaceId="F01";});
            Assert.That(s.State.gold,Is.EqualTo(94));
        }
        [TestCase("O01")] [TestCase("O02")] public void FLOW_E08_MaxedServiceRejects(string id)
        {
            string offer=null; var s=Edit(Shop(),x=>{x.gold=100;x.consumableSlots=5;x.itemDiscount=3;offer=PutOffer(x,"service",id);});
            var c=Command(s,CommandKind.Buy);c.offerId=offer;var before=s.State;Assert.That(s.Execute(c).accepted,Is.False);AssertUnchanged(before,s.State);
        }
        // v1.1.3 (RULES_DELTA 5): U07 is retired; its case left this list (TEST_CHANGES W3).
        [TestCase("U01")] [TestCase("U02")] [TestCase("U03")] [TestCase("U04")] [TestCase("U05")] [TestCase("U06")]
        public void CONTENT_UpgradeAppliesOnlyToTargetAndIsIdempotent(string id)
        {
            string offer=null;var s=Edit(Shop(),x=>{x.gold=100; x.dice[0].faces[0].baseColor=id=="U03"?"blue":"red"; offer=PutOffer(x,"die_upgrade",id);});
            // p1.1.1 section 7.1: U05 takes a die and no face; every other upgrade here takes the face F01.
            var c=Command(s,CommandKind.Buy);c.offerId=offer;c.targetDieId="D001";c.targetFaceId=id=="U05"?null:"F01";var before=s.State;
            Assert.That(s.Execute(c).accepted,Is.True);var after=s.State;Assert.That(s.Execute(c).duplicate,Is.True);AssertUnchanged(after,s.State);
            Assert.That(after.gold,Is.EqualTo(before.gold-cfg.Upgrade(id).buyPrice));Assert.That(after.dice[0].dataRevision,Is.EqualTo(before.dice[0].dataRevision+1));
            Assert.That(after.dice[1].faces[0].permanentPip,Is.EqualTo(before.dice[1].faces[0].permanentPip));
            switch(id){
                case "U01":Assert.That(after.dice[0].faces[0].texture,Is.EqualTo("smooth"));break;
                case "U02":Assert.That(after.dice[0].faces[0].texture,Is.EqualTo("rough"));break;
                case "U03":Assert.That(after.dice[0].faces[0].baseColor,Is.EqualTo("red"));break;
                case "U04":Assert.That(after.dice[0].faces[0].baseColor,Is.EqualTo("blue"));break;
                case "U05":Assert.That(after.dice[0].isGlass,Is.True);break;
                case "U06":Assert.That(after.dice[0].faces[0].isGold,Is.True);Assert.That(after.dice[0].faces[0].baseWeight,Is.EqualTo(before.dice[0].faces[0].baseWeight+1),"p1.1.1 section 7.2: a newly gilded face gains 1 weight");break;
            }
        }
        [TestCase("U01")] [TestCase("U02")] [TestCase("U03")] [TestCase("U04")] [TestCase("U05")] [TestCase("U06")]
        public void FLOW_E09_IdenticalUpgradeRejectsWithoutMoneyOrRandomness(string id)
        {
            string offer=null;var s=Edit(Shop(),x=>{x.gold=100;var f=x.dice[0].faces[0];f.texture=id=="U01"?"smooth":"rough";f.baseColor=id=="U03"?"red":"blue";f.isGold=true;x.dice[0].isGlass=true;offer=PutOffer(x,"die_upgrade",id);});
            var c=Command(s,CommandKind.Buy);c.offerId=offer;c.targetDieId="D001";c.targetFaceId="F01";var before=s.State;
            Assert.That(s.Execute(c).accepted,Is.False);AssertUnchanged(before,s.State);Assert.That(s.State.shop.offers.Last().sold,Is.False);
        }
        // v1.1.3 (RULES_DELTA 5): replaces FLOW_E10_TransformExcludesOldPipAndPreservesAttributes (U07 is retired). The
        // random transform is gone from the configuration, and no shelf, gift or self-selected list offers it.
        [Test] public void FLOW_E10_RetiredTransformIsNeverOffered()
        {
            Assert.That(cfg.removedUpgradeIds,Is.EqualTo(new[]{"U07"}));Assert.That(cfg.diceUpgrades.Select(u=>u.id),Has.No.Member("U07"));
            foreach(uint seed in Enumerable.Range(1,80).Select(x=>(uint)x)){
                var s=Selecting(new[]{4,4,4,4,4},new[]{"red","red","red","red","red"});Do(s,CommandKind.Submit);Do(s,CommandKind.EndStage);
                s=Edit(s,x=>x.shopRngState=new GameRng(seed).State);Do(s,CommandKind.Continue);
                Assert.That(s.State.shop.offers.Where(o=>o.category=="die_upgrade").Select(o=>o.contentId),Has.No.Member("U07"));
            }
            var shop=Shop();Assert.That(shop.CustomDieUpgradeOptions().Select(o=>o.upgradeId),Has.No.Member("U07"));
            Assert.That(shop.CustomDieUpgradeError("U07","D001",new[]{"F01"}),Is.Not.Null);
        }
        [Test] public void FLOW_E11_NewDiePreviewFixedAndPurchaseClones()
        {
            var s=Edit(Shop(),x=>x.gold=100);var offers=s.State.shop.offers.Where(x=>x.category=="new_die").ToArray();Assert.That(offers.Length,Is.EqualTo(2));
            var rng=s.State.shopRngState;var reloaded=new GameSession(cfg,new MemorySaveStore(),s.State);var again=reloaded.State.shop.offers.Where(x=>x.category=="new_die").ToArray();
            Assert.That(again.Select(x=>x.offerId),Is.EqualTo(offers.Select(x=>x.offerId)));Assert.That(again[0].die.faces.Select(x=>x.permanentPip),Is.EqualTo(offers[0].die.faces.Select(x=>x.permanentPip)));
            Do(s,CommandKind.Buy,c=>c.offerId=offers[0].offerId);Assert.That(s.State.baseSubmitCapacity,Is.EqualTo(5));Assert.That(s.State.dice.Count,Is.EqualTo(6));Assert.That(s.State.shopRngState,Is.EqualTo(rng));
            var exposed=s.State;exposed.dice.Last().faces[0].permanentPip=9;Assert.That(exposed.shop.offers.First(x=>x.offerId==offers[0].offerId).die.faces[0].permanentPip,Is.InRange(1,6));
            Assert.That(s.Execute(new SessionCommand{kind=CommandKind.Buy,commandId="again",expectedActionSequence=s.State.actionSequence,offerId=offers[0].offerId}).accepted,Is.False);
        }
        [Test] public void FLOW_E12_LastPermanentDieCannotBeDeletedEvenWithTemporaryDie()
        {
            string offer=null;var s=Edit(Shop(),x=>{x.gold=100;x.dice.RemoveRange(2,3);x.dice[1].lifetime="stage_temporary";x.dice[1].createdStageId=x.stage.stageId;offer=PutOffer(x,"service","O04");});
            var c=Command(s,CommandKind.Buy);c.offerId=offer;c.targetDieId="D001";var before=s.State;Assert.That(s.Execute(c).accepted,Is.False);AssertUnchanged(before,s.State);
        }
        // v1.1.3 (RULES_DELTA 3, 10): replaces FLOW_E15_C09RechecksDisplayedHandQualification. A smaller submission bar no
        // longer makes an upgrade illegal; the session reports the hand as not playable now and the purchase goes through.
        [Test] public void FLOW_E15_C09KeepsTheUpgradeAndReportsTheHandAsNotPlayableNow()
        {
            string cOffer=null,hOffer=null;var s=Edit(Shop(),x=>{x.gold=100;cOffer=PutOffer(x,"controller","C09");hOffer=PutOffer(x,"hand_upgrade","straight");x.handLevels.First(h=>h.handId=="straight").level=1;});
            Assert.That(s.HandNotPlayableNow("straight",out int need,out int bar,out int dice),Is.False);Assert.That((need,bar,dice),Is.EqualTo((5,5,5)));
            Do(s,CommandKind.Buy,c=>c.offerId=cOffer);
            Assert.That(s.HandNotPlayableNow("straight",out need,out bar,out dice),Is.True);Assert.That((need,bar,dice),Is.EqualTo((5,4,5)));
            Do(s,CommandKind.Buy,c=>c.offerId=hOffer);Assert.That(s.State.handLevels.First(h=>h.handId=="straight").level,Is.EqualTo(2));
            Assert.That(s.LegalStudyHands(),Has.Member("straight"));
        }
        [Test] public void ServicesO01O02O04AndNewDieCapacityRespectLimits()
        {
            string slots=null,discount=null,delete=null;var s=Edit(Shop(),x=>{x.gold=100;slots=PutOffer(x,"service","O01");discount=PutOffer(x,"service","O02");delete=PutOffer(x,"service","O04");});
            Do(s,CommandKind.Buy,c=>c.offerId=slots);Assert.That(s.State.consumableSlots,Is.EqualTo(3));
            Do(s,CommandKind.Buy,c=>c.offerId=discount);Assert.That(s.State.itemDiscount,Is.EqualTo(1));
            Do(s,CommandKind.Buy,c=>{c.offerId=delete;c.targetDieId="D001";});Assert.That(s.State.dice.Count,Is.EqualTo(4));Assert.That(s.State.baseSubmitCapacity,Is.EqualTo(5));
            foreach(var offer in s.State.shop.offers.Where(x=>x.category=="new_die").ToArray()) Do(s,CommandKind.Buy,c=>c.offerId=offer.offerId);
            Assert.That(s.State.baseSubmitCapacity,Is.EqualTo(5));Assert.That(s.State.dice.Count,Is.EqualTo(6));
        }
        [Test] public void SelfStudyAndRandomHandUseCurrentLevelAndEligibility()
        {
            string offer=null;var s=Edit(Shop(),x=>{x.gold=100;offer=PutOffer(x,"hand_upgrade","pair");});
            // p1.1.1 section 3.1: price = base 2 + current level x 1 (+1 for a self study). Shelf at level 0: 2 (gold 98);
            // study at level 1: 2 + 1 + 1 = 4 (gold 94); study at level 2: 2 + 2 + 1 = 5 (gold 89).
            Do(s,CommandKind.Buy,c=>c.offerId=offer);Assert.That(s.GetStudyPrice("pair"),Is.EqualTo(4));
            Do(s,CommandKind.Study,c=>c.handId="pair");Assert.That(s.State.gold,Is.EqualTo(94));Assert.That(s.State.handLevels.First(x=>x.handId=="pair").level,Is.EqualTo(2));
            Assert.That(s.GetStudyPrice("pair"),Is.EqualTo(5));
            Do(s,CommandKind.Study,c=>c.handId="pair");Assert.That(s.State.gold,Is.EqualTo(89));Assert.That(s.State.handLevels.First(x=>x.handId=="pair").level,Is.EqualTo(3));
            Assert.That(s.Execute(new SessionCommand{kind=CommandKind.Study,commandId="thirdstudy",expectedActionSequence=s.State.actionSequence,handId="pair"}).accepted,Is.False);
        }
        [Test] public void GeneratedShopHasExactCategoriesNoReplacementAndAffordableFirstController()
        {
            var s=Shop();var offers=s.State.shop.offers;
            foreach(var category in new[]{"controller","consumable","hand_upgrade","die_upgrade","service","new_die"}){
                int expected=category=="controller"?4:2; // p0.9.0: four controller offers, two services
                Assert.That(offers.Count(x=>x.category==category),Is.EqualTo(expected),category);
                if(category!="new_die") Assert.That(offers.Where(x=>x.category==category).Select(x=>x.contentId).Distinct().Count(),Is.EqualTo(expected));
            }
            Assert.That(cfg.Controller(offers.First(x=>x.category=="controller").contentId).buyPrice,Is.LessThanOrEqualTo(4));
        }
        [Test] public void ShopGoldDoesNotLimitPurchaseCountAndInventoryFullDoesNotEraseSupply()
        {
            var s=Edit(Shop(),x=>{x.gold=100;AddItem(x,"I01");AddItem(x,"I02");});int before=s.State.shop.offers.Count;
            var item=s.State.shop.offers.First(x=>x.category=="consumable");var c=Command(s,CommandKind.Buy);c.offerId=item.offerId;Assert.That(s.Execute(c).accepted,Is.False);
            Do(s,CommandKind.Sell,c2=>c2.itemInstanceId=s.State.inventory[0].instanceId);Do(s,CommandKind.Buy,c2=>c2.offerId=item.offerId);
            foreach(var offer in s.State.shop.offers.Where(x=>x.category=="controller").ToArray()) Do(s,CommandKind.Buy,c2=>c2.offerId=offer.offerId);
            Assert.That(s.State.shop.offers.Count,Is.EqualTo(before));Assert.That(s.State.controllers.Count,Is.EqualTo(4));
        }
        // v1.1.3 (RULES_DELTA 5): U07 is retired; its case left this list (TEST_CHANGES W3).
        [TestCase("U01")] [TestCase("U02")] [TestCase("U03")] [TestCase("U04")] [TestCase("U05")] [TestCase("U06")]
        public void CONTENT_UpgradeRejectsMissingTargetWithoutConsumingOffer(string id)
        {
            string offer=null;var s=Edit(Shop(),x=>{x.gold=100;offer=PutOffer(x,"die_upgrade",id);});
            var c=Command(s,CommandKind.Buy);c.offerId=offer;c.targetDieId="missing";c.targetFaceId="F01";var before=s.State;
            Assert.That(s.Execute(c).accepted,Is.False);AssertUnchanged(before,s.State);Assert.That(s.State.shop.offers.Last().sold,Is.False);
        }
        [Test] public void CONTENT_O03_FullPermanentPoolRejectsAndExistingCandidatesNeverRefresh()
        {
            var s=Edit(Shop(),x=>{x.gold=100;for(int i=6;i<=8;i++)x.dice.Add(DiceFactory.CreateStandard(cfg,i));x.nextDieSerial=9;});
            var offer=s.State.shop.offers.First(x=>x.category=="new_die");var c=Command(s,CommandKind.Buy);c.offerId=offer.offerId;var before=s.State;
            Assert.That(s.Execute(c).accepted,Is.False);AssertUnchanged(before,s.State);
            string deletion=null;s=Edit(s,x=>deletion=PutOffer(x,"service","O04"));
            Do(s,CommandKind.Buy,c2=>{c2.offerId=deletion;c2.targetDieId="D007";});
            Do(s,CommandKind.Buy,c2=>c2.offerId=offer.offerId);Assert.That(s.State.dice.Count,Is.EqualTo(8));Assert.That(s.State.baseSubmitCapacity,Is.EqualTo(5));
            Assert.That(s.State.shopRngState,Is.EqualTo(before.shopRngState));
        }
        [TestCase("O01")] [TestCase("O02")] [TestCase("O04")]
        public void CONTENT_ServiceDuplicateReceiptDoesNotRepeatMutation(string id)
        {
            string offer=null;var s=Edit(Shop(),x=>{x.gold=100;offer=PutOffer(x,"service",id);});
            var c=Command(s,CommandKind.Buy);c.offerId=offer;c.targetDieId="D001";Assert.That(s.Execute(c).accepted,Is.True);var after=s.State;
            Assert.That(s.Execute(c).duplicate,Is.True);AssertUnchanged(after,s.State);Assert.That(s.State.consumableSlots,Is.EqualTo(after.consumableSlots));Assert.That(s.State.itemDiscount,Is.EqualTo(after.itemDiscount));
        }
        [Test] public void SixthDieRequiresIndependentCapacityBeforeSixKindStudy()
        {
            var s=Edit(Shop(),x=>{x.gold=100;Equip(x,"C21");});Assert.That(s.LegalStudyHands(),Does.Not.Contain("six_kind"));
            var offer=s.State.shop.offers.First(x=>x.category=="new_die");Do(s,CommandKind.Buy,c=>c.offerId=offer.offerId);
            Assert.That(s.LegalStudyHands(),Does.Contain("six_kind"));Do(s,CommandKind.Study,c=>c.handId="six_kind");
            Assert.That(s.State.handLevels.First(x=>x.handId=="six_kind").level,Is.EqualTo(1));Assert.That(s.LegalStudyHands(),Does.Not.Contain("seven_kind"));
        }
    }
}
