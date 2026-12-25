using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    /// <summary>V1.1.7 S1 (docs/specs/v117/briefs/S1_SHOP_LAYOUT.md): the shop with one zone per kind of good. Pictures go to
    /// artifacts/cache/v117/s1; the ones handed over are copied to evidence/v117/ui/s1.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static string ShopOutput117
        {
            get
            {
                string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","artifacts","cache","v117","s1",Screen.width+"x"+Screen.height));
                Directory.CreateDirectory(dir);return dir;
            }
        }
        private IEnumerator ShopShot117(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            try{File.WriteAllBytes(Path.Combine(ShopOutput117,name+".png"),texture.EncodeToPNG());}
            finally{UnityEngine.Object.Destroy(texture);}
        }
        private IEnumerator WithShopStyles117(Func<IEnumerator> run)
        {
            string saved=app.ThemeId11;bool clean=GameApp.CleanCapture11,hadPreview=PlayerPrefs.HasKey(ThemeRegistry.PreviewKey);int preview=PlayerPrefs.GetInt(ThemeRegistry.PreviewKey,0);
            try{PlayerPrefs.SetInt(ThemeRegistry.PreviewKey,1);GameApp.CleanCapture11=true;yield return run();}
            finally
            {
                GameApp.CleanCapture11=clean;app.ApplyTheme11(saved);
                if(hadPreview)PlayerPrefs.SetInt(ThemeRegistry.PreviewKey,preview);else PlayerPrefs.DeleteKey(ThemeRegistry.PreviewKey);
            }
        }
        private static readonly string[] AllZones117={"ControllerShelf","ShopHands","ShopItems","ShopServices","DiceCounter","FaceCounter"};
        /// <summary>S1-1: every good drawn lies inside the zone of its kind and touches no other zone.</summary>
        private void CheckZones117(string scope,List<string> failures)
        {
            Canvas.ForceUpdateCanvases();var zones=AllZones117.ToDictionary(z=>z,z=>V06ScreenRect((RectTransform)W14Main.Find(z)));
            foreach(var offer in app.Session.State.shop.offers.Where(o=>string.IsNullOrEmpty(o.groupId)))
            {
                string name=(offer.category=="controller"?"Offer_":"Product_")+offer.offerId,home=GameApp.ShopZoneOf117(offer.category);
                if(!HasActive(name)){failures.Add(scope+": "+name+" is not drawn");continue;}
                var at=V06ScreenRect(FindActive<RectTransform>(name));
                if(!Art073Inside(at,zones[home]))failures.Add(scope+": "+name+" leaves "+home);
                foreach(var other in zones.Where(z=>z.Key!=home))if(Art073Overlap(at,other.Value))failures.Add(scope+": "+name+" reaches into "+other.Key);
            }
        }

        /// <summary>S1-1, S1-2, S1-3: the early and the full shop in the six styles: goods in their zones, every text whole and
        /// inside its frame, no overlaps, buttons of 60 units, 下一关 the only primary button, readable contrast.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V117_S1_ZonesInSixStyles()
        {
            var failures=new List<string>();var contrast=new List<string>();var contrastFailures=new List<string>();
            yield return WithShopStyles117(Run);
            File.WriteAllLines(Path.Combine(ShopOutput117,"zones.txt"),new[]{"PROBLEMS "+failures.Count}.Concat(failures).Concat(new[]{"","CONTRAST "+contrastFailures.Count}).Concat(contrastFailures));
            Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(40)));
            Assert.That(contrastFailures,Is.Empty,string.Join("\n",contrastFailures.Take(40)));
            IEnumerator Run()
            {
                foreach(bool full in new[]{false,true})
                {
                    yield return W14Load(W14ShopFixture(full));string state=StateJson();
                    foreach(string theme in ScreenThemes24)
                    {
                        app.ApplyTheme11(theme);RefreshLayout11();yield return Art073Settle(.3f);
                        string scope=(full?"full":"early")+"-"+theme;
                        CheckZones117(scope,failures);W14CheckLayout(scope,failures);W14CheckTexts(scope,failures);
                        foreach(var offer in app.Session.State.shop.offers.Where(o=>string.IsNullOrEmpty(o.groupId)&&o.category!="controller"&&o.category!="new_die"))
                            if(FindActive<RectTransform>("Product_"+offer.offerId).Find("ShortText11")?.gameObject.activeSelf!=true)failures.Add(scope+": "+offer.contentId+" shows no words");
                        yield return W11bContrastPass(scope,contrast,contrastFailures,W14Main);
                        yield return ShopShot117("shop-"+scope);
                    }
                    Assert.That(StateJson(),Is.EqualTo(state));
                }
            }
        }

        /// <summary>S1-2: every item, service, face upgrade and hand the shelf can hold prints its name and words whole, in the
        /// small cells and bars of the full shop, bought and unbought, and no line ends inside a word of the lexicon. The width
        /// each text got is written down: V21WrapMatrix (FW-11) measures the shelf's words at these widths.</summary>
        [UnityTest,Timeout(900000)] public IEnumerator PLAY_V117_S1_EveryGoodKeepsItsWords()
        {
            var failures=new List<string>();var lines=new List<string>();
            var lexicon=JsonUtility.FromJson<Lexicon117>(Resources.Load<TextAsset>("Data/LineBreakWords").text).words;Assert.That(lexicon,Is.Not.Empty);
            yield return WithShopStyles117(Run);
            File.WriteAllLines(Path.Combine(ShopOutput117,"words.txt"),new[]{"PROBLEMS "+failures.Count}.Concat(failures).Concat(new[]{""}).Concat(lines));
            Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(40)));
            IEnumerator Run()
            {
                var items=app.Config.consumables.Select(c=>c.id).ToArray();var services=app.Config.services.Select(s=>s.id).Where(id=>id!="O03").ToArray();
                var faces=app.Config.diceUpgrades.Select(u=>u.id).ToArray();var hands=app.Config.handDefinitions.Select(h=>h.id).Concat(app.Config.colorDefinitions.Select(c=>c.id)).ToArray();
                int pages=new[]{Mathf.CeilToInt(items.Length/5f),Mathf.CeilToInt(services.Length/2f),Mathf.CeilToInt(faces.Length/2f),Mathf.CeilToInt(hands.Length/2f)}.Max();
                for(int page=0;page<pages;page++)
                {
                    var fixture=W14ShopFixture(true);fixture.shop.offers.RemoveAll(o=>o.category!="controller"&&o.category!="new_die"&&string.IsNullOrEmpty(o.groupId));
                    void Put(string[] ids,string category,int per){for(int i=0;i<per;i++){string id=ids[(page*per+i)%ids.Length];AddBoundaryOffer(fixture,"w117-"+id,category,id);}}
                    Put(items,"consumable",5);Put(services,"service",2);Put(faces,"die_upgrade",2);
                    for(int i=0;i<2;i++)
                    {
                        string id=hands[(page*2+i)%hands.Length];
                        if(!app.Config.colorDefinitions.Any(c=>c.id==id))AddBoundaryOffer(fixture,"w117-"+id,"hand_upgrade",id);
                        else fixture.shop.offers.Add(new ShopOffer{offerId="w117-"+id,batchId=fixture.shop.generationId+"/hand_upgrade",category="hand_upgrade",contentId=id,basePrice=app.Config.Color(id).baseUpgradePrice});
                    }
                    if(page%2==1)foreach(var o in fixture.shop.offers.Where(o=>o.category=="consumable"||o.category=="hand_upgrade")){o.sold=true;o.paidPrice=o.basePrice;}
                    yield return W14Load(fixture);
                    foreach(string theme in page==0?ScreenThemes24:new[]{"default","comic"})
                    {
                        app.ApplyTheme11(theme);RefreshLayout11();yield return Art073Settle(.2f);
                        string scope="page"+page+"-"+theme;CheckZones117(scope,failures);W14CheckTexts(scope,failures);
                        foreach(var offer in app.Session.State.shop.offers.Where(o=>o.offerId.StartsWith("w117-",StringComparison.Ordinal)))
                        {
                            var good=FindActive<RectTransform>("Product_"+offer.offerId);var text=good.Find("ShortText11")?.GetComponent<TextMeshProUGUI>();
                            if(text==null||!text.gameObject.activeInHierarchy){failures.Add(scope+": "+offer.contentId+" shows no words");continue;}
                            lines.Add(scope+" "+offer.contentId+" "+good.Find("Name").GetComponent<TextMeshProUGUI>().text.Replace("\n","/")+": "+text.text.Replace("\n","/")+" ("+text.lineSpacing+") w="+text.rectTransform.sizeDelta.x.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture));
                            foreach(string word in SplitWords117(text.text,lexicon))failures.Add(scope+": "+offer.contentId+" splits "+word+": "+text.text.Replace("\n"," / "));
                        }
                        yield return ShopShot117("words-"+scope);
                    }
                }
            }
        }

        /// <summary>N1B B2, B5: a tall item cell (three positions or fewer) says the shelf's own words of all thirteen items, the same
        /// at both window sizes, in two lines at most and none of one or two characters; the hover keeps the full rules. The two
        /// face upgrades that add and take a point say theirs in two lines too.</summary>
        [UnityTest,Timeout(600000)] public IEnumerator PLAY_V117_N1_TallItemCellsSayTheShelfsWords()
        {
            var failures=new List<string>();var items=app.Config.consumables.Select(c=>c.id).ToArray();const int per=3;Assert.That(items.Length,Is.EqualTo(13));
            for(int page=0;page*per<items.Length;page++)
            {
                var fixture=W14ShopFixture(false);fixture.shop.offers.RemoveAll(o=>o.category=="consumable"||o.category=="die_upgrade");
                fixture.consumableOfferPurchases=per-app.Config.shop.initialConsumableOffers;
                for(int i=0;i<per;i++){string id=items[(page*per+i)%items.Length];AddBoundaryOffer(fixture,"n1b-"+id,"consumable",id);}
                foreach(string id in new[]{"U08","U09"})AddBoundaryOffer(fixture,"n1b-"+id,"die_upgrade",id);
                yield return W14Load(fixture);yield return NoToast117();yield return Art073Settle(.2f);
                string scope="tall"+page;CheckZones117(scope,failures);W14CheckTexts(scope,failures);yield return TraitShot117("tall-items-"+page);
                foreach(var offer in app.Session.State.shop.offers.Where(o=>o.offerId.StartsWith("n1b-",StringComparison.Ordinal)))
                {
                    string id=offer.contentId,words=GameApp.ShelfWords117[id];var good=FindActive<RectTransform>("Product_"+offer.offerId);var text=good.Find("ShortText11")?.GetComponent<TextMeshProUGUI>();
                    if(text==null||!text.gameObject.activeInHierarchy){failures.Add(scope+": "+id+" shows no words");continue;}
                    text.ForceMeshUpdate();
                    if(text.text!=words||text.textInfo.lineCount!=words.Split('\n').Length||text.textInfo.lineCount>2)failures.Add(scope+": "+id+" says "+text.text.Replace("\n"," / ")+" in "+text.textInfo.lineCount+" lines, expected "+words.Replace("\n"," / "));
                    if(text.text.Split('\n').Any(line=>line.Count(ch=>!char.IsWhiteSpace(ch))<3))failures.Add(scope+": "+id+" has a line of one or two characters: "+text.text.Replace("\n"," / "));
                    if(offer.category!="consumable")continue;
                    if(good.sizeDelta.y<250)failures.Add(scope+": "+id+" is not in a tall cell but in one of "+good.sizeDelta);
                    // The hover: the configured sentence, whole.
                    var inspect=good.Find("Inspect").gameObject;var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=V06ScreenRect((RectTransform)inspect.transform).center};
                    UnityEngine.EventSystems.ExecuteEvents.Execute(inspect,pointer,UnityEngine.EventSystems.ExecuteEvents.pointerEnterHandler);
                    double limit=Time.unscaledTimeAsDouble+2;while(!HasActive("ContentTooltip")&&Time.unscaledTimeAsDouble<limit)yield return null;yield return null;
                    string rules=Flat116(string.Join("",Texts117(FindActive<RectTransform>("ContentTooltip")))),full=Flat116(app.Config.Consumable(id).shortText);
                    if(!rules.Contains(full))failures.Add(scope+": the hover of "+id+" reads "+rules+", without "+full);
                    UnityEngine.EventSystems.ExecuteEvents.Execute(inspect,pointer,UnityEngine.EventSystems.ExecuteEvents.pointerExitHandler);
                    limit=Time.unscaledTimeAsDouble+2;while(HasActive("ContentTooltip")&&Time.unscaledTimeAsDouble<limit)yield return null;
                }
            }
            Assert.That(failures,Is.Empty,string.Join("\n",failures));
        }

        [Serializable] private sealed class Lexicon117{public string[] words;}
        private static IEnumerable<string> SplitWords117(string wrapped,string[] lexicon)
        {
            string text=wrapped.Replace("\n","");int pos=0;
            foreach(string line in wrapped.Split('\n'))
            {
                pos+=line.Length;if(pos>=text.Length)yield break;
                foreach(string word in lexicon)for(int k=Math.Max(0,pos-word.Length+1);k<pos;k++)
                    if(k+word.Length>pos&&k+word.Length<=text.Length&&string.CompareOrdinal(text,k,word,0,word.Length)==0)yield return word;
            }
        }

        /// <summary>Requirement 7: a debug workspace can put more goods on the shelf than the zones hold: each zone pages with its
        /// own buttons, every good is on exactly one page, and no page overlaps or cuts a text.</summary>
        [UnityTest,Timeout(600000)] public IEnumerator PLAY_V117_S1_MoreGoodsThanAZoneHoldsPage()
        {
            var failures=new List<string>();var fixture=W14ShopFixture(true);fixture.isDebug=true;fixture.debugWorkspace=true;int added=0;
            // The session itself bounds the cards (six) and the items (five), also in a debug workspace; the other kinds are free.
            // A batch never repeats a definition.
            void More(string category,IEnumerable<string> ids)
            {
                var have=new HashSet<string>(fixture.shop.offers.Where(o=>o.category==category).Select(o=>o.contentId));
                foreach(string id in ids.Where(id=>!have.Contains(id)).Take(3).ToArray())AddBoundaryOffer(fixture,"w117-more-"+added++,category,id);
            }
            More("service",app.Config.services.Select(s=>s.id).Where(id=>id!="O03"));More("hand_upgrade",app.Config.handDefinitions.Select(h=>h.id));More("die_upgrade",app.Config.diceUpgrades.Select(u=>u.id));
            var die=fixture.shop.offers.First(o=>o.category=="new_die");
            for(int i=0;i<3;i++){var copy=JsonUtility.FromJson<ShopOffer>(JsonUtility.ToJson(die));copy.offerId="w117-more-"+added++;fixture.shop.offers.Add(copy);}
            yield return W14Load(fixture);
            Assert.That(app.ViewState.debugWorkspace,Is.True);
            foreach(string zone in GameApp.GoodsZones117)
            {
                var expected=app.Session.State.shop.offers.Where(o=>string.IsNullOrEmpty(o.groupId)&&GameApp.ShopZoneOf117(o.category)==zone).Select(o=>"Product_"+o.offerId).ToArray();
                string next=ShopPager117[zone]+"Next14",previous=ShopPager117[zone]+"Prev14",count=ShopPager117[zone]+"Page14";int pages=app.ShopZonePageCount117(zone);
                if(zone=="ShopItems"){Assert.That(expected.Length,Is.EqualTo(app.Config.shop.maxConsumableOffers));Assert.That(pages,Is.EqualTo(1));Assert.That(HasActive(next),Is.False);continue;}
                Assert.That(pages,Is.GreaterThan(1),zone);Assert.That(app.ShopZonePage117(zone),Is.Zero,zone);Assert.That(Button(previous).interactable,Is.False,previous);
                var seen=new List<string>();
                for(int page=0;page<pages;page++)
                {
                    Assert.That(app.ShopZonePage117(zone),Is.EqualTo(page),zone);
                    var panel=(RectTransform)W14Main.Find(zone);
                    var rows=panel.Cast<Transform>().Where(t=>t.gameObject.activeSelf&&t.name.StartsWith("Product_",StringComparison.Ordinal)).Cast<RectTransform>().ToArray();
                    seen.AddRange(rows.Select(r=>r.name));
                    foreach(var row in rows)if(!Art073Inside(V06ScreenRect(row),V06ScreenRect(panel)))failures.Add(zone+" page "+page+": "+row.name+" leaves its zone");
                    W14CheckTexts(zone+" page "+page,failures,zone);
                    var header=panel.Cast<Transform>().Where(t=>t.gameObject.activeSelf&&(t.name==next||t.name==previous||t.name==count||t.name.EndsWith("Title117",StringComparison.Ordinal)
                        ||t.name.EndsWith("Note117",StringComparison.Ordinal)||t.name=="DiceCounterTitle"||t.name=="CustomUpgrade111")).Cast<RectTransform>().ToArray();
                    for(int a=0;a<header.Length;a++)for(int b=a+1;b<header.Length;b++)
                        if(Art073Overlap(HeaderInk117(header[a]),HeaderInk117(header[b])))failures.Add(zone+" page "+page+": "+header[a].name+" overlaps "+header[b].name);
                    if(page+1<pages){Click(next);yield return Art073Settle(.1f);}
                }
                Assert.That(Button(next).interactable,Is.False,next);
                CollectionAssert.AreEquivalent(expected,seen,zone);
                if(zone=="FaceCounter")yield return ShopShot117("debug-last-pages");
                if(zone!="FaceCounter")continue;
                foreach(string back in GameApp.GoodsZones117)while(app.ShopZonePage117(back)>0){Click(ShopPager117[back]+"Prev14");yield return null;}
            }
            yield return ShopShot117("debug-first-pages");
            Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(40)));
        }
        /// <summary>A header button's rectangle, or the drawn letters of a header text.</summary>
        private Rect HeaderInk117(RectTransform r)
        {
            var label=r.GetComponent<TextMeshProUGUI>();if(label==null)return V06ScreenRect(r);
            var glyphs=W11bGlyphRects(label).ToArray();
            return Rect.MinMaxRect(glyphs.Min(g=>g.xMin),glyphs.Min(g=>g.yMin),glyphs.Max(g=>g.xMax),glyphs.Max(g=>g.yMax));
        }

        /// <summary>Requirement 5: a die with eight faces shows them as four by two, in the die card's block and in the strips of
        /// the hover and the face pick; six faces keep their one row on a strip.</summary>
        [UnityTest] public IEnumerator PLAY_V117_S1_EightFacesTakeTwoRows()
        {
            yield return W14Load(W14ShopFixture(false));
            var six=app.Session.State.dice[0];var eight=EightSidedDie117(); // N1-D: a real one (E01..E08); it was a d6 with invented ids F07 and F08
            var panel=UiKit.Rect(W14Main,"EightFaces117",0,0,400,300);
            var strip=typeof(GameApp).GetMethod("FaceStrip14",BindingFlags.Instance|BindingFlags.NonPublic);var block=typeof(GameApp).GetMethod("FaceGrid117",BindingFlags.Instance|BindingFlags.NonPublic);
            foreach(var (die,count) in new[]{(six,6),(eight,8)})
            {
                var row=(RectTransform)strip.Invoke(app,new object[]{panel,die,0f,0f,48f,Color.white,null,null,"FaceTile14_",8f,null,null});
                Check("strip",row,count,count==8?2:1);
                UnityEngine.Object.DestroyImmediate(row.gameObject);
                var area=new Rect(10,10,124,80);block.Invoke(app,new object[]{panel,die,area,Color.white});
                var grid=(RectTransform)panel.Find("FaceStrip14");Check("block",grid,count,2);
                var at=W14Design(grid);Assert.That(at.xMin>=area.xMin-.01f&&at.yMin>=area.yMin-.01f&&at.xMax<=area.xMax+.01f&&at.yMax<=area.yMax+.01f,Is.True,count+" faces leave their area: "+at);
                UnityEngine.Object.DestroyImmediate(grid.gameObject);
            }
            UnityEngine.Object.DestroyImmediate(panel.gameObject);
            void Check(string what,RectTransform box,int count,int rows)
            {
                var tiles=box.Cast<Transform>().Where(t=>t.gameObject.activeSelf&&t.name.StartsWith("FaceTile14_",StringComparison.Ordinal)).Cast<RectTransform>().Select(W14Design).ToArray();
                Assert.That(tiles.Length,Is.EqualTo(count),what);Assert.That(tiles.Select(r=>r.y).Distinct().Count(),Is.EqualTo(rows),what+" of "+count);
                for(int a=0;a<tiles.Length;a++)for(int b=a+1;b<tiles.Length;b++)Assert.That(tiles[a].Overlaps(tiles[b]),Is.False,what+" of "+count);
                foreach(var r in tiles)Assert.That(r.xMax<=box.sizeDelta.x+.01f&&r.yMax<=box.sizeDelta.y+.01f,Is.True,what+" of "+count+": "+r+" in "+box.sizeDelta);
            }
        }

        /// <summary>Requirement 11: the shop step of the first-run guide points at one zone only. V1.1.7 S2 (F5): that zone is 卡牌
        /// now (the first card), no longer 买骰子; the method keeps its name (the walk is PLAY_ART07_GuideLayoutShopPaper…).</summary>
        [UnityTest] public IEnumerator PLAY_V117_S1_GuidePointsAtTheDiceToBuy()
        {
            PlayerPrefs.SetInt("art07.guideSeen",0);
            var fixture=NewBoundaryFixture("v117-guide-shop");fixture.isDebug=false;fixture.debugWorkspace=false;
            foreach(var die in fixture.dice)foreach(var face in die.faces){face.permanentPip=6;face.baseColor="blue";}
            new AtomicSaveStore(app.SaveLocation,app.Config,SaveSlotPolicy.Normal).Save(fixture);
            yield return LoadBootstrap();Click("ContinueRun");Click("StartStage");Click("Roll");app.SkipVisual();
            foreach(var die in app.Session.State.dice)ClickDie(die.dieId);
            Click("Confirm");yield return WaitForIdle();Click("Submit");app.SkipVisual();Click("EndStage");Click("SettlementContinue");
            yield return new WaitForSecondsRealtime(.4f);
            Assert.That(app.Session.State.phase,Is.EqualTo("Shop"));GuideCheckLayout07(GuideCard117());
            // The tip is what points; the stem may lie over the edge of the zone beside it.
            Vector2 c=V06ScreenRect(FindActive<RectTransform>("GuideArrowTip")).center;
            float Away(string zone){var r=V06ScreenRect(FindActive<RectTransform>(zone));return Vector2.Distance(c,new Vector2(Mathf.Clamp(c.x,r.xMin,r.xMax),Mathf.Clamp(c.y,r.yMin,r.yMax)));}
            yield return ShopShot117("guide-shop");
            foreach(string zone in AllZones117.Where(z=>z!="ControllerShelf"))Assert.That(Away("ControllerShelf"),Is.LessThan(Away(zone)),"the arrow's tip is nearer to "+zone+" than to 卡牌");
        }

        /// <summary>Requirement 4: while a face is chosen the veil lies over the zones of the lower left, the panel stands in place
        /// of the two dice zones, and 我的骰子 and the panel are above the veil; cancelling brings every zone back.</summary>
        [UnityTest] public IEnumerator PLAY_V117_S1_FacePickVeilCoversTheZones()
        {
            bool clean=GameApp.CleanCapture11;GameApp.CleanCapture11=true;
            try
            {
                yield return W14Load(W14ShopFixture(true));
                var offer=app.Session.State.shop.offers.First(o=>o.category=="die_upgrade"&&app.Config.Upgrade(o.contentId).target=="Face");
                Click("Buy_"+offer.offerId);yield return Art073Settle(.3f);
                Assert.That(app.FacePickStep14,Is.EqualTo("S1"));
                int veil=FindActive<RectTransform>("FacePickVeil14").GetSiblingIndex();
                foreach(string zone in new[]{"ControllerShelf","ShopHands","ShopItems","ShopServices"})Assert.That(FindActive<RectTransform>(zone).GetSiblingIndex(),Is.LessThan(veil),zone+" is under the veil");
                foreach(string zone in new[]{"FacePick14","OwnedStrip"})Assert.That(FindActive<RectTransform>(zone).GetSiblingIndex(),Is.GreaterThan(veil),zone+" is above the veil");
                foreach(string zone in new[]{"DiceCounter","FaceCounter"})Assert.That(HasActive(zone),Is.False,zone+" gives its place to the panel");
                Assert.That(W14Design(FindActive<RectTransform>("FacePick14")),Is.EqualTo(W14DiceBand));
                var die=app.Session.State.dice.OrderBy(d=>d.createdSerial).First(d=>app.Session.LegalUpgradeFaces(offer.contentId,d.dieId).Any());
                Click("Target_"+die.dieId);yield return Art073Settle(.2f);Assert.That(app.FacePickStep14,Is.EqualTo("S2"));
                yield return ShopShot117("face-pick");
                Click("CancelFacePick14");yield return Art073Settle(.2f);
                foreach(string zone in AllZones117)Assert.That(HasActive(zone),Is.True,zone+" is back");
            }
            finally{GameApp.CleanCapture11=clean;}
        }
    }
}
