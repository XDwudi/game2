using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class ContextCatalog114 { public ContextCopy114[] cards; }
        [Serializable] private sealed class ContextCopy114 { public string id,faceValue,faceText,effect; public string[] tips,more; }

        private static ContextCopy114 ContextCopyFor114()
        {
            var catalog=JsonUtility.FromJson<ContextCatalog114>(Resources.Load<TextAsset>("Data/CardText114").text);
            var copy=catalog.cards.Single(c=>c.id=="C47");
            Assert.That(copy.tips.Length,Is.EqualTo(2));
            Assert.That(copy.more.Length,Is.GreaterThan(0));
            return copy;
        }

        // These stream states give an actual unenchanted C47 from each offer generator.
        // A held unique multiplier cannot also appear on the same shelf or in its loot.
        private RunState GeneratedCardContext114(bool loot)
        {
            var state=loot?BeforeBossLoot15("L1"):W14ShopFixture(false);
            state.shopRngState=new GameRng(loot?16u:12u).State;
            var session=new GameSession(app.Config,new MemorySaveStore(),state);
            CoreShopStep(session,loot?CommandKind.Continue:CommandKind.RefreshControllers);
            var after=session.State;
            var offer=C47ContextOffer114(after,loot);
            Assert.That(offer.controller.enchantmentId,Is.EqualTo("none"));
            Assert.That(offer.sold,Is.False);
            Assert.That(session.GetOfferNetPrice(offer),loot?Is.Zero:Is.GreaterThan(0));
            return after;
        }

        private static ShopOffer C47ContextOffer114(RunState state,bool loot) => state.shop.offers.Single(o=>
            o.category=="controller" && o.contentId=="C47" && (loot?o.groupId=="LOOT":string.IsNullOrEmpty(o.groupId)));

        private static string UnwrapContext114(string text) => text.Replace("\r","").Replace("\n","");

        private IEnumerator ReadCardTip114(Button anchor,ContextCopy114 copy,string scope,string hand,string sale,
            List<string[]> common)
        {
            yield return TipAppendix(anchor.transform);
            var sheet=FindActive<RectTransform>("ContentTooltip");
            yield return new WaitForEndOfFrame();
            Canvas.ForceUpdateCanvases();
            var rows=sheet.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>t.transform.parent==sheet)
                .OrderBy(t=>t.transform.GetSiblingIndex()).ToArray();
            var expected=new List<KeyValuePair<string,string>>();
            void Row(string id,string text) => expected.Add(new KeyValuePair<string,string>(id,text));
            Row("Name",app.Config.Controller(copy.id).displayName+" · 稀有");
            Row("State",copy.faceValue.Replace(" 得分 ","  得分 "));
            Row("Description",copy.effect);
            for(int i=0;i<copy.tips.Length;i++)Row("Tip114_"+i,copy.tips[i]);
            if(hand!=null)Row("ThisHand114",hand);
            if(sale!=null)Row("Sale114",sale);
            Row("More","点击看全部");
            Assert.That(rows.Select(r=>r.name),Is.EqualTo(expected.Select(r=>r.Key)),scope);
            Assert.That(rows.Select(r=>r.text),Is.EqualTo(expected.Select(r=>r.Value)),scope);
            Assert.That(rows.Count(r=>r.name.StartsWith("Tip114_")),Is.LessThanOrEqualTo(3),scope);
            Assert.That(rows.Any(r=>copy.more.Contains(r.text)),Is.False,scope+" has no detail-only tip");
            common.Add(rows.Where(r=>r.name!="ThisHand114" && r.name!="Sale114")
                .Select(r=>r.name+"\n"+r.text).ToArray());
            var order=app.canvas.GetComponentsInChildren<Graphic>(false).OrderBy(g=>g.depth).ToArray();
            var errors=new List<string>();
            var panel=V06ScreenRect(sheet);
            Assert.That(panel.xMin,Is.GreaterThanOrEqualTo(-1.5f));
            Assert.That(panel.yMin,Is.GreaterThanOrEqualTo(-1.5f));
            Assert.That(panel.xMax,Is.LessThanOrEqualTo(Screen.width+1.5f));
            Assert.That(panel.yMax,Is.LessThanOrEqualTo(Screen.height+1.5f));
            float previousBottom=0;
            foreach(var row in rows)
            {
                var glyphs=W13GlyphCheck(row,scope,order,errors);
                Assert.That(glyphs,Is.Not.Empty,scope+" "+row.name);
                Assert.That(row.textInfo.lineInfo.Take(row.textInfo.lineCount).All(line=>line.visibleCharacterCount>0),
                    Is.True,scope+" blank TMP line inside "+row.name);
                float top=-row.rectTransform.anchoredPosition.y;
                Assert.That(top-previousBottom,Is.InRange(-.5f,18f),scope+" gap preceding "+row.name);
                previousBottom=top+row.rectTransform.rect.height;
                Assert.That(glyphs.All(r=>r.xMin>=panel.xMin-1.5f && r.xMax<=panel.xMax+1.5f &&
                    r.yMin>=panel.yMin-1.5f && r.yMax<=panel.yMax+1.5f),Is.True,scope+" "+row.name+" outside paper");
            }
            Assert.That(sheet.rect.height-previousBottom,Is.InRange(0f,18f),scope+" trailing space");
            Assert.That(errors,Is.Empty,string.Join("\n",errors));
            yield return ShotCard114("c04-"+scope);
            yield return EndTipAppendix(anchor.transform);
            Assert.That(HasActive("ContentTooltip"),Is.False,scope+" pointer exit");
        }

        [UnityTest] public IEnumerator PLAY_V114_CARD04_RealPlayShelfOwnedAndL1CardTooltipsAgree()
        {
            var copy=ContextCopyFor114();
            var common=new List<string[]>();
            app.ApplyTheme11(GameTheme.DefaultId);
            var scene=FxScene07(s=>FxControllers07(s,"C47"));
            var played=scene.controllers.Single();
            yield return W11Settle();
            var preview=app.Session.PreviewScoreRange();
            Assert.That(preview,Is.Not.Null);
            Assert.That(preview.minimum.triggeredSourceIds,Does.Contain(played.instanceId));
            yield return ReadCardTip114(Button("Controller_"+played.instanceId),copy,"play","预计生效",null,common);

            yield return W14Load(GeneratedCardContext114(false));app.ApplyTheme11(GameTheme.DefaultId);
            FinalOptions07("Instant",true);yield return W11Settle();
            var paid=C47ContextOffer114(app.Session.State,false);
            yield return ReadCardTip114(Button("Offer_"+paid.offerId),copy,"shelf",null,null,common);
            Click("Offer_"+paid.offerId);Click("ConfirmPurchase");yield return WaitForIdle();yield return W11Settle();
            var held=app.Session.State.controllers.Single(c=>c.instanceId==paid.controller.instanceId);
            string sale="卖价 "+app.Session.GetControllerSalePrice(held.instanceId)+" 金币";
            var tile=Button("Controller_"+held.instanceId);
            Assert.That(tile.transform.IsChildOf(FindActive<Transform>("Build14")),Is.True);
            yield return ReadCardTip114(tile,copy,"owned",null,sale,common);

            yield return W14Load(GeneratedCardContext114(true));app.ApplyTheme11(GameTheme.DefaultId);
            FinalOptions07("Instant",true);yield return W11Settle();
            Assert.That(app.Session.IsLootPending,Is.True);
            Assert.That(app.Session.State.shop.groups.Single(g=>g.groupId=="LOOT").kind,Is.EqualTo("L1"));
            var free=C47ContextOffer114(app.Session.State,true);
            yield return ReadCardTip114(Button("Offer_"+free.offerId),copy,"loot-L1",null,null,common);
            Assert.That(common.Count,Is.EqualTo(4));
            foreach(var actual in common.Skip(1))CollectionAssert.AreEqual(common[0],actual);
        }

        private sealed class CardDrawing114
        {
            public Sprite[] sprites;
            public Color[] colors;
            public Image.Type[] types;
            public string[] words;
        }

        private CardDrawing114 PrintedCardContext114(Transform root,ContextCopy114 copy)
        {
            string[] art={"Face","RarityFrame13","RarityGem13","Icon_"+copy.id,"ValueBadge13","ValueBadge131"};
            var images=art.Select(path=>root.Find(path)?.GetComponent<Image>()).ToArray();
            for(int i=0;i<art.Length;i++)
            {
                Assert.That(images[i],Is.Not.Null,root.name+" "+art[i]);
                Assert.That(images[i].gameObject.activeInHierarchy&&images[i].enabled,Is.True,art[i]);
                Assert.That(images[i].sprite,Is.Not.Null,art[i]);
            }
            Assert.That(images[3].preserveAspect,Is.True);
            string[] names={"Name","State","State1","ShortText11"};
            var labels=names.Select(id=>root.Find(id).GetComponent<TextMeshProUGUI>()).ToArray();
            var words=labels.Select(label=>UnwrapContext114(label.text)).ToArray();
            CollectionAssert.AreEqual(new[]{app.Config.Controller(copy.id).displayName,"加成 +0.6","得分 ×1.05",copy.faceText},words);
            var order=app.canvas.GetComponentsInChildren<Graphic>(false).OrderBy(g=>g.depth).ToArray();
            var errors=new List<string>();
            foreach(var t in labels)Assert.That(W13GlyphCheck(t,root.name,order,errors),Is.Not.Empty,t.name);
            Assert.That(errors,Is.Empty,string.Join("\n",errors));
            float[] vertical={V06ScreenRect(labels[0].rectTransform).center.y,V06ScreenRect(images[3].rectTransform).center.y,
                V06ScreenRect(labels[1].rectTransform).center.y,V06ScreenRect(labels[2].rectTransform).center.y,
                V06ScreenRect(labels[3].rectTransform).center.y};
            Assert.That(vertical.Zip(vertical.Skip(1),(upper,lower)=>upper>lower).All(v=>v),Is.True,root.name+" printed order");
            return new CardDrawing114 {sprites=images.Select(i=>i.sprite).ToArray(),colors=images.Select(i=>i.color).ToArray(),
                types=images.Select(i=>i.type).ToArray(),words=words};
        }

        [UnityTest] public IEnumerator PLAY_V114_CARD05_ActualShelfAndDetailUseOneDesignAndOneQuote()
        {
            yield return W14Load(GeneratedCardContext114(false));app.ApplyTheme11(GameTheme.DefaultId);
            yield return W11Settle();
            var copy=ContextCopyFor114();
            var offer=C47ContextOffer114(app.Session.State,false);
            var shelf=Button("Offer_"+offer.offerId);
            string quote=app.Session.GetOfferNetPrice(offer).ToString(CultureInfo.InvariantCulture);
            var number=shelf.GetComponentsInChildren<TextMeshProUGUI>(false).Single(t=>t.name=="Price");
            Assert.That(number.text,Is.EqualTo(quote));
            var drawing=PrintedCardContext114(shelf.transform,copy);
            yield return ShotCard114("c05-shelf");
            Click(shelf.name);yield return W11Settle();
            var detail=FindActive<RectTransform>("DetailCard");
            var actual=PrintedCardContext114(detail,copy);
            CollectionAssert.AreEqual(drawing.sprites,actual.sprites,"the same actual sheet, ring, gem, illustration and chip sprites");
            CollectionAssert.AreEqual(drawing.types,actual.types);
            CollectionAssert.AreEqual(drawing.colors,actual.colors);
            CollectionAssert.AreEqual(drawing.words,actual.words);
            Assert.That(detail.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t=>t.name=="Price"||t.name=="PriceWord13"),Is.False);
            var dialog=FindActive<RectTransform>("Dialog");
            var labels=dialog.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>!string.IsNullOrWhiteSpace(t.text)).ToArray();
            // A '7' in C47's mechanic is unrelated to its seven-gold offer. Look for a quote/price,
            // not a repeated numeral, and include scroll content even before scrolling it into view.
            var literal=new Regex(@"(?:价格|买价|售价|支付)\s*[：:]?\s*\d+|(?<!\d)"+Regex.Escape(quote)+@"\s*金币");
            var matches=labels.SelectMany(t=>literal.Matches(t.text).Cast<Match>().Select(m=>(label:t,text:m.Value))).ToArray();
            Assert.That(matches.Length,Is.EqualTo(1),string.Join(" / ",matches.Select(m=>m.label.name+"="+m.text)));
            var body=matches[0].label;
            Assert.That(body.name,Is.EqualTo("PriceBody"));
            Assert.That(matches[0].text,Is.EqualTo("价格 "+quote));
            Assert.That(body.text,Does.Contain(PlayerNumberFormat.Gold(app.Session.State.gold)+" 金币"));
            Assert.That(labels.Single(t=>t.name=="Rules114Body").text.Split('\n'),Is.EqualTo(copy.tips.Concat(copy.more)));
            yield return ShotCard114("c05-detail");
            var scroll=FindActive<ScrollRect>("OfferDetail");
            scroll.StopMovement();scroll.verticalNormalizedPosition=0;Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();
            var bounds=V06ScreenRect(scroll.viewport);
            var ink=W11bGlyphRects(body);
            Assert.That(ink,Is.Not.Empty);
            Assert.That(ink.All(r=>r.yMin>=bounds.yMin-1.5f && r.yMax<=bounds.yMax+1.5f &&
                r.xMin>=bounds.xMin-1.5f && r.xMax<=bounds.xMax+1.5f),Is.True,"right-hand quote is reachable in real viewport");
            yield return ShotCard114("c05-price");
        }
    }
}
