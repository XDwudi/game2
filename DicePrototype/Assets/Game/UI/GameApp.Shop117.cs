using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DiceCraft.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // V1.1.7 S1 (docs/specs/v117/briefs/S1_SHOP_LAYOUT.md): every kind of good has a zone of its own. The former 升级与服务
    // (ShopProducts) is three zones, 牌型升级 (ShopHands), 道具 (ShopItems) and 商店服务 (ShopServices); the former
    // 骰子与骰面 is two, 买骰子 (DiceCounter, the name the first-run guide points at) and 改骰面 (FaceCounter). The kinds
    // differ in shape as well as in the colour of their header: bars, square cells, dark plaques, die cards. Presentation
    // only: offers, prices, reasons and commands are the ones of the former rows. Object names inside a good are unchanged
    // (Product_, Buy_, Inspect, Name, ShortText11). A zone with more goods than it holds pages in its header.
    public sealed partial class GameApp
    {
        // ---------------------------------------------------------------- zones
        public const string CardsZone117="ControllerShelf",HandsZone117="ShopHands",ItemsZone117="ShopItems",ServicesZone117="ShopServices",
            DiceZone117="DiceCounter",FacesZone117="FaceCounter";
        /// <summary>The five zones split out of the two former goods sections, in reading order.</summary>
        public static readonly string[] GoodsZones117={HandsZone117,ItemsZone117,ServicesZone117,DiceZone117,FacesZone117};
        private const float HandsWidth117=404,ItemsWidth117=616,ServicesWidth117=368,NewDiceHeight117=254;
        private const float BarHeight117=118,StudyHeight117=73;
        /// <summary>The zone root that shows a kind of good, or null for a category the shelf never holds.</summary>
        public static string ShopZoneOf117(string category)
        {
            switch(category)
            {
                case "controller":return CardsZone117;
                case "hand_upgrade":case "color_upgrade":return HandsZone117;
                case "consumable":return ItemsZone117;
                case "service":return ServicesZone117;
                case "new_die":return DiceZone117;
                case "die_upgrade":return FacesZone117;
                default:return null;
            }
        }
        /// <summary>A zone's rectangle on the 1920 × 1080 page.</summary>
        public Rect ShopZoneRect117(string zone)
        {
            var l=S14;var g=l.goods;var d=l.dice;
            switch(zone)
            {
                case CardsZone117:return l.cards;
                case HandsZone117:return new Rect(g.x,g.y,HandsWidth117,g.height);
                case ItemsZone117:return new Rect(g.x+HandsWidth117+ShopGap14,g.y,ItemsWidth117,g.height);
                case ServicesZone117:return new Rect(g.xMax-ServicesWidth117,g.y,ServicesWidth117,g.height);
                case DiceZone117:return new Rect(d.x,d.y,d.width,NewDiceHeight117);
                case FacesZone117:return new Rect(d.x,d.y+NewDiceHeight117+ShopGap14,d.width,d.height-NewDiceHeight117-ShopGap14);
                default:return default;
            }
        }
        /// <summary>The header strip of a zone; null keeps the style's own caption tint. Palette colours only (SH-09).</summary>
        private static Color? ZoneTint117(string zone)
        {
            switch(zone)
            {
                case ItemsZone117:return Color.Lerp(UiKit.Ink,UiKit.Violet,.45f);
                case ServicesZone117:return Color.Lerp(UiKit.Ink,UiKit.Gold,.4f);
                case DiceZone117:case FacesZone117:return Color.Lerp(UiKit.Ink,UiKit.Teal,.45f);
                default:return null;
            }
        }
        /// <summary>The room for goods under a zone's header, inside the style's drawn frame (zone units).</summary>
        private static Rect ZoneBody117(RectTransform panel)
        {
            var f=FrameInsets11(panel.GetComponent<Image>());var size=panel.sizeDelta;
            return Rect.MinMaxRect(Mathf.Max(ShopPad14,f.x+2),ShopHead14,size.x-Mathf.Max(ShopPad14,f.z+2),size.y-Mathf.Max(ShopFoot14,f.y+2));
        }

        // ---------------------------------------------------------------- pages (only the debug workspace needs them)
        private readonly Dictionary<string,int> zonePages117=new Dictionary<string,int>(StringComparer.Ordinal);
        private static int ZonePerPage117(string zone)=>zone==ItemsZone117?6:2;
        private static string ZoneButtons117(string zone)=>zone==HandsZone117?"Hands":zone==ItemsZone117?"Items":zone==ServicesZone117?"Services":zone==FacesZone117?"Faces":"Counter";
        /// <summary>The goods of a zone (gift and loot groups are not on the shelf).</summary>
        private ShopOffer[] ZoneOffers117(string zone)=>ViewState.shop.offers.Where(o=>string.IsNullOrEmpty(o.groupId)&&ShopZoneOf117(o.category)==zone).ToArray();
        public int ShopZonePageCount117(string zone)=>Mathf.Max(1,Mathf.CeilToInt(ZoneOffers117(zone).Length/(float)ZonePerPage117(zone)));
        public int ShopZonePage117(string zone)=>zonePages117.TryGetValue(zone,out int page)?page:0;
        private ShopOffer[] ZonePageOffers117(string zone)
        {
            int page=zonePages117[zone]=Mathf.Clamp(ShopZonePage117(zone),0,ShopZonePageCount117(zone)-1),per=ZonePerPage117(zone);
            return ZoneOffers117(zone).Skip(page*per).Take(per).ToArray();
        }
        /// <summary>The page buttons of a zone, right to left from <paramref name="right"/>; the page text between them is the
        /// longest that leaves the title alone. Returns the right end of what is left of the header.</summary>
        private float ZonePager117(RectTransform panel,string zone,float left,float right)
        {
            int pages=ShopZonePageCount117(zone),page=ShopZonePage117(zone);if(pages<2)return right;
            string prefix=ZoneButtons117(zone);var strip=panel.Find("HeaderStrip") as RectTransform;
            void Go(int to){zonePages117[zone]=Mathf.Clamp(to,0,pages-1);Refresh();}
            ShopButton14(panel,prefix+"Next14","›",right-60,4,60,60,()=>Go(page+1),page<pages-1,null,26);right-=60+6;
            foreach(string text in new[]{"第 "+(page+1)+"/"+pages+" 页",(page+1)+"/"+pages})
            {
                float w=ShopLabelWidth14(text,UiKit.ReadableSize114(18));if(right-w-6-60<left)continue;
                NoWrap11(UiKit.Text(panel,prefix+"Page14",text,right-w,0,w,ShopHead14,UiKit.ReadableSize114(Body11(18)),LabelOn11(strip,UiKit.TextColor),TextAlignmentOptions.Center));
                right-=w+6;break;
            }
            ShopButton14(panel,prefix+"Prev14","‹",right-60,4,60,60,()=>Go(page-1),page>0,null,26);
            return right-60-12;
        }
        /// <summary>A few words beside a zone's title, drawn only when they fit whole.</summary>
        private void ZoneNote117(RectTransform panel,string name,string text,float titleRight,float right)
        {
            float size=UiKit.ReadableSize114(Body11(18)),x=titleRight+14,w=PreferredWidth11(text,size)+2;
            if(x+w>right)return;
            var strip=panel.Find("HeaderStrip") as RectTransform;var f=FrameInsets11(strip.GetComponent<Image>());
            var label=NoWrap11(UiKit.Text(panel,name,text,x,0,w,Line11(size),size,LabelOn11(strip,UiKit.Muted),TextAlignmentOptions.MidlineLeft));
            CenterLabelInk24(label,-strip.anchoredPosition.y+f.w,-strip.anchoredPosition.y+strip.sizeDelta.y-f.y);
        }
        private void ZoneEmpty117(RectTransform panel,string name,string text,Rect body)
            =>FitLine13(panel,name,text,body.x+8,body.y+8,body.width-16,18,LabelOn11(panel,UiKit.Muted),TextAlignmentOptions.MidlineLeft,false);
        /// <summary>A shelf position that is not open yet.</summary>
        private static void ClosedSlot117(RectTransform panel,string name,float x,float y,float w,float h,string note=null)
        {
            var slot=UiKit.Rect(panel,name,x,y,w,h);Color ink=LabelOn11(panel,UiKit.Muted);
            UiKit.Component<DashedFrame117>(slot.gameObject).Configure(Alpha14(ink,.55f),2);
            if(note==null)return;
            var label=FitLine13(slot,"ClosedNote117",note,8,0,w-16,20,ink,TextAlignmentOptions.Center,false);
            CenterLabelInk24(label,0,h);
        }

        // ---------------------------------------------------------------- one good
        /// <summary>The price button's data of a good (CardFace13): the live price, the reason it cannot be bought and the
        /// zone's verb.</summary>
        private CardFace13 GoodsFace117(ShopOffer offer,string verb)
            =>new CardFace13{contentId=offer.contentId,category=offer.category,price=Session.GetOfferNetPrice(offer),sold=offer.sold,disabled=offer.sold,
                availability=offer.sold?null:ShopAvailability14(offer),buy=()=>Art07BuyOffer(offer),buttonName="Buy_"+offer.offerId,buyWord=verb,wordScaleMin=.7f};
        /// <summary>The good's button "Product_…" with a zone's surface, half as thick a frame as a full card; <paramref
        /// name="inner"/> is the room inside that frame.</summary>
        private UnityEngine.UI.Button GoodsShell117(Transform parent,ShopOffer offer,Rect r,string template,Color tint,out Rect inner)
        {
            var b=UiKit.Button(parent,"Product_"+offer.offerId,"",r.x,r.y,r.width,r.height,()=>{if(!IsBusy)InspectOffer(offer);},!IsBusy);
            UiKit.CardSurface(b,true);
            var face=(Image)b.targetGraphic;var sprite=UiKit.Template(template);if(sprite!=null)face.sprite=sprite;
            face.type=Image.Type.Sliced;face.pixelsPerUnitMultiplier=2;face.color=offer.sold?Dim13(tint):tint;
            var f=FrameInsets11(face);
            inner=Rect.MinMaxRect(f.x+2,f.w+2,r.width-f.z-2,r.height-f.y-2);
            return b;
        }
        /// <summary>The hover and the click over a good's picture and words (the v0.73 name).</summary>
        private UnityEngine.UI.Button GoodsInspect117(Transform good,ShopOffer offer,Rect area,string tip,string state)
        {
            var inspect=HitArea073(good,"Inspect",area.x,area.y,Mathf.Max(1,area.width),Mathf.Max(1,area.height),()=>{if(!IsBusy)InspectOffer(offer);});
            if(tip!=null)Art07AttachTooltip(inspect,offer.offerId,NameOf(offer.contentId),tip,state??"",()=>InspectOffer(offer),content:offer.contentId);
            return inspect;
        }
        /// <summary>The width a price button needs for one row, its word at the readable size, within the two bounds.</summary>
        private float PriceWidth117(CardFace13 card,float least,float most)=>Mathf.Clamp(Mathf.Ceil(PriceRowWidth13(card,UiKit.ReadableSize114(20)))+20,least,most);
        /// <summary>Moves a label so that its drawn glyphs start at <paramref name="top"/>; returns where they end.</summary>
        private static float InkFrom117(TextMeshProUGUI label,float top)
        {
            if(!GlyphBox11(label,out var ink))return top;
            var rect=label.rectTransform;rect.anchoredPosition=new Vector2(rect.anchoredPosition.x,-(top-ink.yMin));
            return top+ink.height;
        }
        /// <summary>Line spacings of the words of a good (hundredths of the size), from open to close; the last two only when
        /// nothing else fits.</summary>
        private static readonly float[] ShelfLineSpacing117={-14,-22,-30,-38,-44};
        private static float ShelfText117(Transform good,IEnumerable<string> texts,Rect area,int maxLines,Color ink,TextAlignmentOptions align)
            =>ShelfText117(good,texts,new[]{area},maxLines,ink,align,out _);
        /// <summary>
        /// The words under a good's name: the first of <paramref name="texts"/> that is drawn whole inside the first of
        /// <paramref name="areas"/> (each a little larger than the one before, at the cost of the picture or of a gap), within
        /// its lines and at whole-word breaks. None fits: no words at all, the hover has them (SHOP_LAYOUT 2.3: never half a
        /// sentence). Returns the drawn height and which area was taken.
        /// </summary>
        private static float ShelfText117(Transform good,IEnumerable<string> texts,Rect[] areas,int maxLines,Color ink,TextAlignmentOptions align,out int taken)
        {
            float size=UiKit.ReadableSize114(Body11(18));var said=texts.Where(text=>!string.IsNullOrEmpty(text)).ToArray();
            var label=NoWrap11(UiKit.Text(good,"ShortText11","",areas[0].x,areas[0].y,areas[0].width,areas[0].height,size,ink,align));
            label.enableAutoSizing=false;label.characterHorizontalScale=1;
            // The first three areas with open lines, then with close lines, then the areas that cost the picture more.
            foreach(var (from,to,open,close) in new[]{(0,Math.Min(3,areas.Length),0,3),(0,Math.Min(3,areas.Length),3,5),(3,areas.Length,0,5)})
                for(taken=from;taken<to;taken++)
                {
                    var area=areas[taken];
                    foreach(string text in said)
                    {
                        // V1.1.8: a sentence that would have to split a word gives way to the shelf's own words, if there are any.
                        string wrapped=text.IndexOf('\n')<0&&maxLines>1?WrapMeasured21(label,text,area.width,2,size,true)??(text==said[said.Length-1]?WrapLines21(label,text,area.width,maxLines):null):WrapLines21(label,text,area.width,maxLines);
                        if(wrapped==null)continue;
                        // S2 (F9): a line that starts with a full-width bracket looks indented; words without a bracket go first.
                        if(wrapped.IndexOf("\n（",StringComparison.Ordinal)>=0&&said.Any(words=>words.IndexOf('（')<0))continue;
                        label.text=wrapped;
                        for(int step=open;step<close;step++)
                        {
                            label.lineSpacing=ShelfLineSpacing117[step];label.rectTransform.sizeDelta=new Vector2(area.width,area.height);
                            if(!GlyphBox11(label,out var box)||box.width>area.width+.5f)break;
                            if(box.height>area.height)continue;
                            // The label is laid from its top: moving its first line to the area's top moves its foot, so the box is
                            // made to end where the letters do.
                            label.rectTransform.anchoredPosition=new Vector2(area.x,label.rectTransform.anchoredPosition.y);
                            label.rectTransform.sizeDelta=new Vector2(area.width,Mathf.Ceil(box.yMax)+2);
                            InkFrom117(label,area.y);
                            return box.height;
                        }
                    }
                }
            taken=0;label.gameObject.SetActive(false);
            return 0;
        }
        /// <summary>The good's short sentence as the shelf prints it: the configured text without its closing full stop.</summary>
        private string ShelfSentence117(string id)=>ShortText11(id).TrimEnd('。');
        /// <summary>
        /// What an item cell and a face bar say, and what a plaque says where the configured sentence is too long for it (two
        /// lines of seven or eight characters at 720p). The hover and the details keep the full rules. Numbers here are
        /// checked against the configuration by V117ShopZoneTests.
        /// </summary>
        public static readonly IReadOnlyDictionary<string,string> ShelfWords117=new Dictionary<string,string>(StringComparer.Ordinal)
        {
            {"I01","本手提交的骰子\n全部算红色"},
            {"I02","本关多 1 颗\n临时骰子"},
            {"I03","给 2 颗骰子\n指定点数再掷"},
            {"I04","本手更容易\n掷出最大点数"},
            {"I05","本手更容易\n掷出 1 点"},
            {"I06","本关提交\n次数 +1"},
            {"I07","本关每手\n投掷次数 +1"},
            {"I08","解除本关\n首领的减益"},
            {"I09","本手提交时\n得分 ×2"},
            {"I10","本手提交的骰子\n全部算蓝色"},
            {"I11","第一颗锁定骰\n朝上的面镀金"},
            {"I12","本关提交栏\n+1 格"},
            {"I13","锁定的骰子放回\n骰池，可用 3 次"},
            {"O01","道具栏 +1 格"},
            {"O02","道具和商店服务\n便宜 1 金币"},
            {"O05","每家店多摆\n1 张卡牌"},
            {"O06","每家店多摆\n1 件道具"},
            {"O08","卡牌栏位 +1"},
            {"O10","每关利息上限\n+2 金币"},
            {"U01","这一面变光滑，\n对面更难掷出"},
            {"U02","这一面变粗糙，\n对面更容易掷出"},
            {"U05","玻璃骰：计分 ×3\n提交后 15% 碎掉"},
            {"U06","这一面镀金：\n提交时加成 +0.5"},
            {"U08","这一面点数 +1\n上限 6，八面骰 8"}, // N1-E 1: the configured sentence is too long for a bar
            {"U09","这一面点数 −1\n下限 1"}, // N1B B5: as U08
            {"U10","这一面权重 +1，\n更容易掷出"},
            {"U11","点数和颜色\n复制到对面"},
        };
        private IEnumerable<string> ShelfTexts117(string id)
        {
            yield return ShelfSentence117(id);
            if(ShelfWords117.TryGetValue(id,out string words))yield return words;
        }
        /// <summary>An item cell, small or tall, and a face bar have two short lines: the shelf's own words, the same in every
        /// style and window size.</summary>
        private IEnumerable<string> CellTexts117(string id)
        {
            if(ShelfWords117.TryGetValue(id,out string words))yield return words;
            yield return ShelfSentence117(id);
        }

        // ---------------------------------------------------------------- 牌型升级
        private void ShopHands117()
        {
            var zone=ShopZoneRect117(HandsZone117);
            var panel=Section14(main,HandsZone117,"HandsTitle117","牌型升级",zone,out float titleRight,tint:ZoneTint117(HandsZone117));
            var body=ZoneBody117(panel);var shown=ZonePageOffers117(HandsZone117);
            float right=ZonePager117(panel,HandsZone117,titleRight+14,zone.width-ShopPad14);
            ZoneNote117(panel,"HandsNote117","本局永久",titleRight,right);
            float barH=Mathf.Min(BarHeight117,Mathf.Floor((body.height-StudyHeight117-2*ShopRowGap14)/2));
            for(int i=0;i<shown.Length;i++)HandBar117(panel,shown[i],new Rect(body.x,body.y+i*(barH+ShopRowGap14),body.width,barH));
            if(shown.Length==0)ZoneEmpty117(panel,"HandsEmpty117","本店没有可升级的牌型",body);
            // 指定升级 along the foot: named like the dialog it opens; the surcharge comes from the configuration (W09).
            int left=Config.shop.selfStudyLimit-ViewState.shop.selfStudyUsed;
            string study=left<=0?"本店指定升级已用完":ViewState.shop.selfStudyUsed==0?"指定升级 · 自己选牌型 · 加价 "+Config.shop.selfStudyPremium:"指定升级 · 还剩 "+left+" 次";
            ShopButton14(panel,"Study",study,body.x,body.yMax-StudyHeight117,body.width,StudyHeight117,ShowStudy,left>0&&!IsBusy&&!Session.IsLootPending);
        }
        private struct HandOffer117 { public bool color; public string line,tip,notNow; }
        /// <summary>What a hand or colour upgrade says on its bar and in its hover. A bought bar stays on the shelf and says
        /// where the hand stands now (v1.1.5, F06); a hand that cannot be played now says so and can still be bought
        /// (v1.1.3, RULES_DELTA 3, 10).</summary>
        private HandOffer117 HandWords117(ShopOffer offer)
        {
            string id=offer.contentId;bool color=Config.colorDefinitions.Any(d=>d.id==id);
            int level=(color?ViewState.colorLevels:ViewState.handLevels).First(v=>v.handId==id).level;
            int basis=color?0:Config.Hand(id).baseMult100,step=color?0:Config.Hand(id).incrementPerLevel100;
            string from="×"+Factor(basis+step*level),to="×"+Factor(basis+step*(level+1));
            var words=new HandOffer117{color=color,notNow=HandNotPlayableText113(id)};
            // V1.1.8: a level is told once it is more than none.
            words.line=offer.sold?"已升到 "+level+" 级 · "+(color?ColorBonus111(id,level):from)
                :color?ColorUpgrade111(id,level):(level>0?level+" 级 ":"")+from+" → "+to;
            string change=offer.sold?words.line:"升到 "+(level+1)+" 级 · "+(color?ColorUpgrade111(id,level):from+" → "+to);
            words.tip=(words.notNow==null?"":words.notNow+"\n")+change+"\n"+PlayerRules11(id,hover:true);
            return words;
        }
        private void HandBar117(RectTransform panel,ShopOffer offer,Rect r)
        {
            var words=HandWords117(offer);var card=GoodsFace117(offer,"升级");
            var b=GoodsShell117(panel,offer,r,"ui_card_controller_compact",Color.white,out var inner);var t=b.transform;var face=(Image)b.targetGraphic;
            const float buttonW=140;card.priceWidth=buttonW;
            float buttonH=Mathf.Min(PriceButtonHeight13(card,buttonW),inner.height),bx=inner.xMax-buttonW-2,by=inner.center.y-buttonH*.5f;
            float x=inner.x+8,w=bx-10-x;
            // The hand as small dice in one row, its name, the change; "现在打不出" stands over the button, or in place of the
            // small dice when a two-row reason leaves no room there.
            // A colour's example stands before the name, and the change has two lines' room.
            float tileY=inner.y+3,tile=HandTiles117(t,offer.contentId,words.color,x,tileY,words.color?34:36,w,out float tilesW),bottom=tileY+tile;
            if(words.notNow!=null)
            {
                float size=UiKit.ReadableSize114(Body11(15)),line=Mathf.Ceil(size*1.1f);bool over=inner.height-buttonH>=line+3;
                if(over)by=inner.yMax-buttonH-1;else t.Find("Icon_"+offer.contentId)?.gameObject.SetActive(false);
                var tag=FitLine13(t,"Category13","现在打不出",over?bx:x,0,over?buttonW:w,15,LabelOn11(face,PaperMuted071),over?TextAlignmentOptions.Center:TextAlignmentOptions.MidlineLeft,false);
                if(over)CenterLabelInk24(tag,inner.y,by);else CenterLabelInk24(tag,tileY,bottom);
            }
            float nameX=words.color?x+tilesW+8:x;
            var name=FitLine13(t,"Name",NameOf(offer.contentId),nameX,0,x+w-nameX,21,LabelOn11(face,UiKit.Ink),TextAlignmentOptions.MidlineLeft,true);
            float nameH=GlyphBox11(name,out var nameInk)?nameInk.height:name.rectTransform.rect.height;
            if(words.color)
            {
                // On one line, or in two at its " · ": "牌型倍率 +2" never splits (U11).
                CenterLabelInk24(name,tileY,bottom);float room=inner.yMax-2-bottom-4,size=UiKit.ReadableSize114(Body11(18)),wide=PreferredWidth11(words.line,size)+2;
                // A change alone ("牌型倍率 +6 → +7.5" at 720p) has no " · " to break at: it is set up to a fifth narrower, as the hands' are.
                if(wide>w&&w>=wide*.8f&&words.line.IndexOf(" · ",StringComparison.Ordinal)<0)
                {
                    var one=NoWrap11(UiKit.Text(t,"ShortText11",words.line,x,0,w,Line11(size),size,LabelOn11(face,PaperMuted071),TextAlignmentOptions.MidlineLeft));
                    one.characterHorizontalScale=w/wide;
                    InkFrom117(one,bottom+4+(room-(GlyphBox11(one,out var oneInk)?oneInk.height:0))*.4f);
                    PriceButton13(t,card,bx,by,buttonW,buttonH);GoodsInspect117(t,offer,new Rect(0,0,bx-4,r.height),words.tip,card.availability);
                    return;
                }
                string line=wide<=w+2?words.line:words.line.Replace(" · ","\n");
                float h=ShelfText117(t,new[]{line},new Rect(x,bottom+4,w,room),2,LabelOn11(face,PaperMuted071),TextAlignmentOptions.TopLeft);
                if(h>0)InkFrom117(t.Find("ShortText11").GetComponent<TextMeshProUGUI>(),bottom+4+(room-h)*.4f);
            }
            else
            {
                // One line: a long change ("Lv.10 ×23 → ×24.5" at 720p) is set a little narrower rather than broken or cut. It is
                // digits and signs only, whose ink is lower than a Chinese letter's: 18 px of em for 13 px of ink (RES02).
                float size=UiKit.ReadableSize114(Body11(18),18);
                var text=NoWrap11(UiKit.Text(t,"ShortText11",words.line,x,0,w,Line11(size),size,LabelOn11(face,PaperMuted071),TextAlignmentOptions.MidlineLeft));
                text.characterHorizontalScale=Mathf.Clamp(w/Mathf.Max(1,PreferredWidth11(words.line,size)+2),.8f,1);
                float textH=GlyphBox11(text,out var textInk)?textInk.height:0,gap=Mathf.Clamp((inner.yMax-bottom-nameH-textH)/3f,2,9);
                InkFrom117(name,bottom+gap);InkFrom117(text,bottom+gap+nameH+gap);
            }
            PriceButton13(t,card,bx,by,buttonW,buttonH);
            GoodsInspect117(t,offer,new Rect(0,0,bx-4,r.height),words.tip,card.availability);
        }
        /// <summary>The pips of a hand's handbook example.</summary>
        private int[] HandNumbers117(string id)
        {
            var row=HandbookRules.Build(Config,ViewState.handLevels,ViewState.colorLevels,ViewState.controllers,Session.EffectiveCapacity,
                ViewState.dice.Count(d=>d.lifetime=="permanent"),ViewState.dice.Count,ViewBindings,ViewState.isDebug,ViewState.trait,HighestPip117).FirstOrDefault(x=>x.handId==id);
            return ExampleNumbers117(row?.example);
        }
        /// <summary>The pips named in a handbook example, up to the highest a die of any kind can show (N1-D).</summary>
        private int[] ExampleNumbers117(string example)=>(example??"").Where(char.IsDigit).Select(ch=>ch-'0').Where(n=>n>=1&&n<=Config.HighestPip).ToArray();
        private static Color HandPip117(string id,bool color)=>color?id=="all_red"?UiKit.Red:UiKit.Blue:UiKit.Ink;
        /// <summary>A hand's example in one row of dice, at most <paramref name="size"/> units each; returns their size.</summary>
        private float HandTiles117(Transform good,string id,bool color,float x,float y,float size,float width,out float drawn)
        {
            var numbers=color?ColourExample118:HandNumbers117(id);var box=UiKit.Rect(good,"Icon_"+id,x,y,width,size);drawn=0;if(numbers.Length==0)return size;
            const float gap=3;float tile=Mathf.Min(size,Mathf.Floor((width-(numbers.Length-1)*gap)/numbers.Length));
            for(int i=0;i<numbers.Length;i++)Art07PipTile(box,"HandTile14_"+i,numbers[i],HandPip117(id,color),i*(tile+gap),0,tile,i);
            drawn=numbers.Length*(tile+gap)-gap;return tile;
        }

        // ---------------------------------------------------------------- 道具
        private void ShopItems117()
        {
            var zone=ShopZoneRect117(ItemsZone117);
            var panel=Section14(main,ItemsZone117,"ItemsTitle117","道具",zone,out float titleRight,tint:ZoneTint117(ItemsZone117));
            var body=ZoneBody117(panel);var shown=ZonePageOffers117(ItemsZone117);
            float right=ZonePager117(panel,ItemsZone117,titleRight+14,zone.width-ShopPad14);
            string slots=ViewState.inventory.Count+(ViewState.debugWorkspace&&!CleanCapture11?"":"/"+ViewState.consumableSlots);
            ZoneNote117(panel,"ItemsNote117","用一次就没 · 道具栏 "+slots,titleRight,right);
            if(shown.Length==0){ZoneEmpty117(panel,"ItemsEmpty117","本店暂无道具",body);return;}
            // Three open positions or fewer: one row of tall cells. More: three by two. Positions that can still be opened are
            // dashed; the sixth never can (at most maxConsumableOffers) and stays empty (review Q1-2).
            int open=Math.Max(ZoneOffers117(ItemsZone117).Length,Config.shop.initialConsumableOffers+ViewState.consumableOfferPurchases);
            int cells=open<=3?3:6,rows=cells/3;const float gapX=8;
            float w=Mathf.Floor((body.width-2*gapX)/3),h=Mathf.Floor((body.height-(rows-1)*ShopRowGap14)/rows);
            for(int i=0;i<cells;i++)
            {
                var r=new Rect(body.x+(i%3)*(w+gapX),body.y+(i/3)*(h+ShopRowGap14),w,h);
                if(i<shown.Length)ItemCell117(panel,shown[i],r,rows==1);
                else if(i<Config.shop.maxConsumableOffers)ClosedSlot117(panel,"ClosedItemSlot117_"+i,r.x,r.y,r.width,r.height);
            }
        }
        private void ItemCell117(RectTransform panel,ShopOffer offer,Rect r,bool tall)
        {
            var card=GoodsFace117(offer,"购买");string id=offer.contentId;
            var b=GoodsShell117(panel,offer,r,"ui_card_item",Color.white,out var inner);var t=b.transform;var face=(Image)b.targetGraphic;
            AttachShelfDrag118(b,offer); // V1.1.8 (A9)
            Color ink=LabelOn11(face,UiKit.Ink),quiet=LabelOn11(face,PaperMuted071);float by=inner.yMax-PriceButtonMin14,top=inner.y+1,foot=by-3;
            if(tall)
            {
                var name=FitLine13(t,"Name",NameOf(id),inner.x,0,inner.width,22,ink,TextAlignmentOptions.Center,true,role:TextRole.CardName); // S2: a tall cell is a card, its name takes the card names' font (glass)
                float nameH=GlyphBox11(name,out var nameInk)?nameInk.height:name.rectTransform.rect.height;const float gap=9,least=64,most=132;
                // N1B B2: the shelf's own words here too, the same in both window sizes; seven characters need the small cell's width.
                float textH=ShelfText117(t,CellTexts117(id),new Rect(inner.x+2,0,inner.width-4,foot-top-least-nameH-2*gap),2,quiet,TextAlignmentOptions.Top);
                float art=Mathf.Clamp(foot-top-nameH-textH-2*gap,least,Mathf.Min(most,inner.width-16)),y=top+Mathf.Max(0,(foot-top-art-nameH-textH-2*gap)*.5f);
                CardArt13(t,card,inner.center.x-art*.5f,y,art,false);y+=art+gap;
                y=InkFrom117(name,y)+gap;
                if(textH>0)InkFrom117(t.Find("ShortText11").GetComponent<TextMeshProUGUI>(),y);
            }
            else
            {
                // The picture gives way to the two lines of words, never the other way round.
                var frame=FrameInsets11(face);top=frame.w+1;by=r.height-frame.y-PriceButtonMin14;foot=by-2;
                float[] arts={40,36,32,28,24};
                var rooms=arts.Select(a=>new Rect(inner.x+3,top+a+2,inner.width-5,foot-(top+a+2))).ToArray();
                float textH=ShelfText117(t,CellTexts117(id),rooms,2,quiet,TextAlignmentOptions.TopLeft,out int fit);
                float art=arts[fit],x=inner.x+art+7;
                CardArt13(t,card,inner.x+1,top,art,true);
                var name=FitLine13(t,"Name",NameOf(id),x,0,inner.xMax-2-x,21,ink,TextAlignmentOptions.MidlineLeft,true);
                CenterLabelInk24(name,top,top+art);
                if(textH>0)InkFrom117(t.Find("ShortText11").GetComponent<TextMeshProUGUI>(),rooms[fit].y+(rooms[fit].height-textH)*.5f);
            }
            PriceButton13(t,card,inner.x,by,inner.width,PriceButtonMin14);
            GoodsInspect117(t,offer,new Rect(0,0,r.width,by-2),PlayerRules11(id,hover:true),card.availability);
        }

        // ---------------------------------------------------------------- 商店服务
        /// <summary>The services whose effect is used up by the purchase; every other service lasts for the run.</summary>
        private static readonly HashSet<string> ServicesAtOnce117=new HashSet<string>(StringComparer.Ordinal){"O03","O04","O09","O11"};
        /// <summary>The small tag of a service: 本局永久, or 立即生效 when it does its one thing on purchase.</summary>
        public static string ServiceTag117(string id)=>ServicesAtOnce117.Contains(id)?"立即生效":"本局永久";
        private void ShopServices117()
        {
            var zone=ShopZoneRect117(ServicesZone117);
            var panel=Section14(main,ServicesZone117,"ServicesTitle117","商店服务",zone,out float titleRight,tint:ZoneTint117(ServicesZone117));
            var body=ZoneBody117(panel);var shown=ZonePageOffers117(ServicesZone117);
            float right=ZonePager117(panel,ServicesZone117,titleRight+14,zone.width-ShopPad14);
            ZoneNote117(panel,"ServicesNote117","买下就生效",titleRight,right);
            if(shown.Length==0)ZoneEmpty117(panel,"ServicesEmpty117","暂无服务",body);
            float h=Mathf.Floor((body.height-ShopRowGap14)/2);
            for(int i=0;i<shown.Length;i++)ServicePlaque117(panel,shown[i],new Rect(body.x,body.y+i*(h+ShopRowGap14),body.width,h));
        }
        private void ServicePlaque117(RectTransform panel,ShopOffer offer,Rect r)
        {
            var card=GoodsFace117(offer,"购买");string id=offer.contentId;
            var b=GoodsShell117(panel,offer,r,"ui_frame_block",Color.Lerp(UiKit.Ink,UiKit.Gold,.14f),out _);var t=b.transform;var face=(Image)b.targetGraphic;
            Color light=LabelOn11(face,UiKit.TextColor),quiet=LabelOn11(face,UiKit.Muted),edge=Color.Lerp(UiKit.Ink,UiKit.Gold,.65f);
            UiKit.Ring(t,"PlaqueEdge117",0,0,r.width,r.height,edge);
            const float pad=10,art=72;float by=r.height-7-PriceButtonMin14;
            CardArt13(t,card,pad,pad+1,art,false);
            float x=pad+art+12,w=r.width-pad-x;
            var name=FitLine13(t,"Name",NameOf(id),x,0,w,21,light,TextAlignmentOptions.MidlineLeft,true);
            float y=InkFrom117(name,pad-1);
            ShelfText117(t,ShelfTexts117(id),new[]{11f,8f,5f,3f}.Select(gap=>new Rect(x,y+gap,w,by-2-y-gap)).ToArray(),2,quiet,TextAlignmentOptions.TopLeft,out _);
            // The tag at the foot on the left, the price button on the right.
            string tag=ServiceTag117(id);float size=UiKit.ReadableSize114(Body11(16)),tagW=PreferredWidth11(tag,size)+18,tagH=Mathf.Ceil(size*1.3f)+6;
            float buttonW=PriceWidth117(card,128,r.width-2*pad-tagW-8);
            UiKit.Ring(t,"TagEdge117",pad,by+(PriceButtonMin14-tagH)*.5f,tagW,tagH,edge);
            var label=NoWrap11(UiKit.Text(t,"ServiceTag117",tag,pad,0,tagW,tagH,size,LabelOn11(face,UiKit.Gold),TextAlignmentOptions.Center));
            CenterLabelInk24(label,by+(PriceButtonMin14-tagH)*.5f,by+(PriceButtonMin14+tagH)*.5f);
            PriceButton13(t,card,r.width-pad-buttonW,by,buttonW,PriceButtonMin14);
            GoodsInspect117(t,offer,new Rect(0,0,r.width,by-2),PlayerRules11(id,hover:true),card.availability);
        }

        // ---------------------------------------------------------------- 买骰子
        private void ShopNewDice117()
        {
            var zone=ShopZoneRect117(DiceZone117);
            var panel=Section14(main,DiceZone117,"DiceCounterTitle","买骰子",zone,out float titleRight,tint:ZoneTint117(DiceZone117));
            var body=ZoneBody117(panel);var all=ZoneOffers117(DiceZone117);var shown=ZonePageOffers117(DiceZone117);
            float right=ZonePager117(panel,DiceZone117,titleRight+14,zone.width-ShopPad14);
            int owned=ViewState.dice.Count(d=>d.lifetime=="permanent");
            ZoneNote117(panel,"DiceNote117","我有 "+owned+(ViewState.debugWorkspace&&!CleanCapture11?"":"/"+Config.maxPermanentDice)+" 颗",titleRight,right);
            if(all.Length==0)
            {
                ZoneEmpty117(panel,"NoDiceOffers",owned>=Config.maxPermanentDice?"骰子已满 "+Config.maxPermanentDice+" 颗，本店不卖骰子":"本店没有新骰子",body);
                return;
            }
            var titles=DieTitles14(all.Select(o=>o.die).ToArray());
            const float gap=8;float w=Mathf.Floor((body.width-gap)/2);
            for(int i=0;i<shown.Length;i++)NewDieCard117(panel,shown[i],titles[Array.IndexOf(all,shown[i])],new Rect(body.x+i*(w+gap),body.y,w,body.height));
        }
        private void NewDieCard117(RectTransform panel,ShopOffer offer,DieName14 title,Rect r)
        {
            var card=GoodsFace117(offer,NewDieReplaces113(offer)?"替换":"购买");card.contentId="new_die";
            var b=GoodsShell117(panel,offer,r,"ui_card_controller_compact",Color.white,out var inner);var t=b.transform;var face=(Image)b.targetGraphic;
            Color ink=LabelOn11(face,UiKit.Ink);float by=inner.yMax-PriceButtonMin14,x=inner.x+6;
            float tagW=title.same?ShopLabelWidth14("同款",UiKit.ReadableSize114(16))+14:0;
            var name=FitLine13(t,"Name",title.plain,x,0,inner.xMax-4-x-(tagW>0?tagW+6:0),21,ink,TextAlignmentOptions.MidlineLeft,true);
            // Two words beside 同款 are wider than their room at 720p: set closer, then up to a fifth narrower, not under the tag.
            bool Wide()=>GlyphBox11(name,out var letters)&&letters.xMax>name.rectTransform.sizeDelta.x-1;
            if(title.same&&Wide())
            {
                name.text=title.plain.Replace(" · ","·");
                for(float scale=.98f;scale>=.8f&&Wide();scale-=.02f)name.characterHorizontalScale=scale;
            }
            float y=InkFrom117(name,inner.y+4);
            if(title.same)
            {
                // "同款": the second of two identical candidates (SHOP_LAYOUT 5.1).
                var tag=Surface11(t,"SameTag14",inner.xMax-4-tagW,inner.y+1,tagW,Mathf.Ceil(UiKit.ReadableSize114(16)*1.2f)+4,"ui_chip_label",UiKit.PanelLight);var box=ChipText11(tag);
                NoWrap11(UiKit.Text(tag,"SameTagText14","同款",box.x,box.y,box.width,box.height,UiKit.ReadableSize114(Body11(16)),LabelOn11(tag,UiKit.TextColor),TextAlignmentOptions.Center));
            }
            // The real die (drag turns it, a click opens the candidate's details) and all its faces beside it.
            var row=new Rect(x,y+6,inner.xMax-6-x,by-4-(y+6));
            float side=Mathf.Min(row.height,row.width*.4f);var view=OfferDiePreview14(t,new Rect(row.x,row.y+(row.height-side)*.5f,side,side),offer);
            FaceGrid117(t,offer.die,Rect.MinMaxRect(row.x+side+10,row.y,row.xMax,row.yMax),ink);
            PriceButton13(t,card,inner.x,by,inner.width,PriceButtonMin14);
            var dieRect=(RectTransform)view.transform;float left=dieRect.anchoredPosition.x+dieRect.sizeDelta.x+2;
            var inspect=GoodsInspect117(t,offer,new Rect(left,0,r.width-left,by-2),null,null);
            foreach(var target in new[]{inspect.gameObject,view.gameObject})DieTip14(target,"die-"+offer.offerId,KindWord117(offer.die)+title.title,offer.die,NewDieTipLines14(offer),"点开看详情",t);
        }

        // ---------------------------------------------------------------- 改骰面
        private void ShopFaces117()
        {
            var zone=ShopZoneRect117(FacesZone117);
            var panel=Section14(main,FacesZone117,"FacesTitle117","改骰面",zone,out float titleRight,tint:ZoneTint117(FacesZone117));
            var body=ZoneBody117(panel);var shown=ZonePageOffers117(FacesZone117);
            // v1.1.1 (W7b, RULES_DELTA 9.2): the self-selected upgrade; what is left of its allowance is the session's answer.
            int left=Session.CustomDieUpgradesRemainingIn(ViewState);string custom=CustomUpgradeEntryText111(left);
            float right=zone.width-ShopPad14,cw=ShopLabelWidth14(custom,ShopActionFont14())+28;
            ShopButton14(panel,"CustomUpgrade111",custom,right-cw,4,cw,60,ShowCustomUpgrades111,left>0&&!IsBusy&&!Session.IsLootPending);
            ZonePager117(panel,FacesZone117,titleRight+8,right-cw-8);
            if(shown.Length==0)ZoneEmpty117(panel,"NoUpgrades","本店暂无改造",body);
            float h=Mathf.Min(BarHeight117,Mathf.Floor((body.height-ShopRowGap14)/2));
            for(int i=0;i<shown.Length;i++)FaceBar117(panel,shown[i],new Rect(body.x,body.y+i*(h+ShopRowGap14),body.width,h));
        }
        private void FaceBar117(RectTransform panel,ShopOffer offer,Rect r)
        {
            var card=GoodsFace117(offer,"改造");string id=offer.contentId;
            var b=GoodsShell117(panel,offer,r,"ui_card_controller_compact",Color.white,out var inner);var t=b.transform;var face=(Image)b.targetGraphic;
            const float buttonW=136;card.priceWidth=buttonW;float buttonH=Mathf.Min(PriceButtonHeight13(card,buttonW),inner.height),bx=inner.xMax-buttonW-2;
            float art=Mathf.Min(76,inner.height-8);
            CardArt13(t,card,inner.x+6,inner.center.y-art*.5f,art,false);
            float x=inner.x+6+art+6,w=bx-8-x; // S2: with 10 a four-word name left one pixel beside the settings window
            var name=FitLine13(t,"Name",NameOf(id),x,0,w,21,LabelOn11(face,UiKit.Ink),TextAlignmentOptions.MidlineLeft,true);
            float nameH=GlyphBox11(name,out var nameInk)?nameInk.height:name.rectTransform.rect.height;const float gap=7;
            float textH=ShelfText117(t,CellTexts117(id),new Rect(x,0,w,inner.height-4-nameH-gap),3,LabelOn11(face,PaperMuted071),TextAlignmentOptions.TopLeft);
            float y=InkFrom117(name,inner.center.y-(nameH+(textH>0?gap+textH:0))*.5f);
            if(textH>0)InkFrom117(t.Find("ShortText11").GetComponent<TextMeshProUGUI>(),y+gap);
            PriceButton13(t,card,bx,inner.center.y-buttonH*.5f,buttonW,buttonH);
            GoodsInspect117(t,offer,new Rect(0,0,bx-4,r.height),PlayerRules11(id,hover:true),card.availability);
        }

        // ---------------------------------------------------------------- faces of a die
        /// <summary>How the faces of a die are laid out as tiles: up to six in one row on a strip, or three in a row on a
        /// block; a die with more faces (eight) takes two rows of half its faces in both.</summary>
        public static int FacesPerRow117(int faces,bool block)=>faces<=0?1:faces>6?(faces+1)/2:block?Mathf.Min(3,faces):faces;
        public static int FaceRows117(int faces,bool block)=>Mathf.Max(1,Mathf.CeilToInt(faces/(float)FacesPerRow117(faces,block)));
        /// <summary>The largest whole tile that lets every face of a die fit a block of this size.</summary>
        public static float FaceBlockTile117(int faces,float width,float height,float gap)
        {
            int perRow=FacesPerRow117(faces,true),rows=FaceRows117(faces,true);
            return Mathf.Max(1,Mathf.Floor(Mathf.Min((width-(perRow-1)*gap)/perRow,(height-(rows-1)*gap)/rows)));
        }
        /// <summary>All faces of a die as a block of pip tiles centred in <paramref name="area"/>.</summary>
        private void FaceGrid117(Transform parent,DieInstance die,Rect area,Color ink)
        {
            int count=die.faces.Length,perRow=FacesPerRow117(count,true),rows=FaceRows117(count,true);const float gap=4;
            float tile=Mathf.Min(40,FaceBlockTile117(count,area.width,area.height,gap)),w=perRow*tile+(perRow-1)*gap,h=rows*tile+(rows-1)*gap;
            var block=UiKit.Rect(parent,"FaceStrip14",area.x+(area.width-w)*.5f,area.y+(area.height-h)*.5f,w,h);
            for(int i=0;i<count;i++)SmallFace117(block,die.faces[i],"FaceTile14_"+die.faces[i].faceId,(i%perRow)*(tile+gap),(i/perRow)*(tile+gap),tile,ink);
        }
        /// <summary>One face as a small tile, the same on a shelf card, a loot card and the new-run panel (N1C C1): for a six-sided
        /// die a plain square with a hair of <paramref name="ink"/> around it, or 3 units of gold when the face is gold; the cut
        /// square with a numeral for an eight-sided one.</summary>
        private void SmallFace117(Transform parent,FaceState f,string name,float x,float y,float tile,Color ink)
        {
            if(EightSidedFace117(f)){var cut=UiKit.Rect(parent,name,x,y,tile,tile);FaceNumeral117(cut,OctagonFace117.Face(cut,UiKit.Paper,FaceLine117,UiKit.Hairline115),f,tile);return;}
            var plain=UiKit.Rect(parent,name,x,y,tile,tile);FaceBody119(plain,tile,f.isGold,ink);
            FacePips117(plain,f,tile,ring:false);
        }
        /// <summary>V1.1.9 (D): the face of a six-sided die drawn flat: lit from the upper left, round corners, a lower lip and a line
        /// around it; a gold face has a gold rim inside that line.</summary>
        private static void FaceBody119(RectTransform tile,float size,bool gold,Color ink)
        {
            void Layer(string name,string sprite,Color tint)
            {
                var image=UiKit.Box(tile,name,0,0,size,size,tint).GetComponent<Image>();image.sprite=InfoSprite119("Faces/"+sprite);image.type=Image.Type.Simple;image.pixelsPerUnitMultiplier=1;image.preserveAspect=false;
            }
            Layer("FacePaper117","face_body",Color.Lerp(UiKit.Paper,Color.white,.35f));if(gold)Layer("GoldRim119","face_rim",UiKit.Gold);
            // A plain face under 28 pixels (the shelf and the new-run cells in a small window) takes the wider line: the usual one
            // would be half a pixel of grey there.
            bool small=!gold&&size*16f/UiKit.ReadableSize114(0,16)<28;
            Layer("FaceLine119",small?"face_edge_small":"face_edge",gold?Color.Lerp(UiKit.Gold,Color.black,.55f):Alpha14(ink,.86f));
        }
        private RectTransform FaceTile117(Transform parent,FaceState f,string name,float x,float y,float tile)
        {
            if(EightSidedFace117(f)){var cut=UiKit.Rect(parent,name,x,y,tile,tile);OctagonFace117.Face(cut,UiKit.Paper,FaceLine117,UiKit.Hairline115);return cut;}
            // V1.1.9 (D): the same drawn face as on the shelf; a paper square was lost on the paper of a hover.
            var plain=UiKit.Rect(parent,name,x,y,tile,tile);FaceBody119(plain,tile,false,UiKit.Ink);return plain;
        }
        /// <summary>N1-D: whether a face belongs to an eight-sided die. The rules answer by the kind of the face.</summary>
        private bool EightSidedFace117(FaceState f)=>Config.KindOfFace(f.faceId).id==GameConfig.EightSidedKindId;
        /// <summary>The line along the edge of an eight-sided die's flat face: it shows the cut corners on paper too.</summary>
        private static Color FaceLine117=>Color.Lerp(UiKit.Paper,UiKit.Ink,.62f);
        /// <summary>One face drawn flat on a tile that is already there: the pips of a six-sided die (FacePips117), or the cut
        /// square and the numeral of an eight-sided one (N1-D), which hides the square surface of a button.</summary>
        private void FaceMarks117(RectTransform t,FaceState f,float tile)
        {
            if(!EightSidedFace117(f)){FacePips117(t,f,tile);return;}
            var face=t.GetComponent<OctagonFace117>();
            if(face==null)
            {
                var cut=UiKit.Rect(t,"Octagon117",0,0,tile,tile);face=OctagonFace117.Face(cut,UiKit.Paper,FaceLine117,UiKit.Hairline115);
                var button=t.GetComponent<UnityEngine.UI.Button>();
                if(button!=null){button.targetGraphic.gameObject.SetActive(false);button.targetGraphic=face;}
            }
            FaceNumeral117(t,face,f,tile);
        }
        /// <summary>
        /// The numeral of an eight-sided die's face, 1 to 8, in the face's colour as far as that reads on paper, its ink
        /// centred on the tile. With colour assist it stands on a pale mark, round on red and a diamond on blue, as the pips
        /// of a six-sided die are. A gold face has its rim along the cut corners.
        /// </summary>
        private void FaceNumeral117(RectTransform t,OctagonFace117 face,FaceState f,float tile)
        {
            bool red=f.baseColor=="red";Color pip=red?UiKit.Red:UiKit.Blue,fill=RenderedFill11(face);
            if(f.isGold)GoldRim117(t,tile);
            if(colorAssist07)
            {
                float size=red?tile*.80f:tile*.62f;var mark=UiKit.Box(t,"NumeralShape117",(tile-size)*.5f,(tile-size)*.5f,size,size,Alpha14(pip,.18f));
                var image=mark.GetComponent<Image>();image.raycastTarget=false;image.sprite=red?UiKit.Template("ui_pip_dot"):null;
                if(!red){mark.localRotation=Quaternion.Euler(0,0,45);mark.anchoredPosition=new Vector2(tile*.5f-size*.70711f,-tile*.5f);}
                fill=Color.Lerp(fill.linear,pip.linear,.18f).gamma;
            }
            for(int i=0;i<12&&Contrast11(pip,fill)<MinContrast11;i++)pip=Color.Lerp(pip,Color.black,.06f);
            float em=Mathf.Min(tile*.98f,UiKit.ReadableSize114(tile*.76f,18));
            var label=NoWrap11(UiKit.Text(t,"FaceNumeral117",f.permanentPip.ToString(CultureInfo.InvariantCulture),0,0,tile,tile,em,pip,TextAlignmentOptions.Center));
            label.fontStyle=FontStyles.Bold;
            if(GlyphBox11(label,out var ink))label.rectTransform.anchoredPosition=new Vector2(tile*.5f-ink.center.x,ink.center.y-tile*.5f);
        }
        private static void GoldRim117(RectTransform t,float tile)=>OctagonFace117.Ring(UiKit.Rect(t,"GoldRim14",-3,-3,tile+6,tile+6),UiKit.Gold,3,tile);
        /// <summary>The pips of one face in its colour (with colour assist, blue pips are diamonds) and the rim of a gold
        /// face, for a six-sided die. FaceMarks117 is the one place that chooses between pips and a numeral.</summary>
        private void FacePips117(RectTransform t,FaceState f,float tile,bool ring=true)
        {
            Color pip=f.baseColor=="red"?UiKit.Red:UiKit.Blue;bool diamond=colorAssist07&&f.baseColor!="red";
            float dot=Mathf.Max(5,tile*.21f);
            for(int i=0;i<12&&Contrast11(pip,UiKit.Paper)<MinContrast11;i++)pip=Color.Lerp(pip,Color.black,.06f); // V1.1.9: larger and as dark as the numerals beside them
            void Pip(float px,float py)
            {
                var p=UiKit.Box(t,"Pip"+px.ToString("0.00",CultureInfo.InvariantCulture)+"_"+py.ToString("0.00",CultureInfo.InvariantCulture),tile*px-dot*.5f,tile*py-dot*.5f,dot,dot,pip);
                var image=p.GetComponent<Image>();image.raycastTarget=false;
                // N1C: a box turns about its top left, so its place is set for the diamond's middle to be the pip's (it stood half a
                // pip too high beside the round ones).
                if(diamond){float side=dot*.84f;image.sprite=null;p.localRotation=Quaternion.Euler(0,0,45);p.sizeDelta=new Vector2(side,side);p.anchoredPosition=new Vector2(tile*px-side*.70711f,-tile*py);}
                else image.sprite=UiKit.Template("ui_pip_dot");
            }
            int v=f.permanentPip;
            if(v%2==1)Pip(.5f,.5f);
            if(v>=2){Pip(.28f,.28f);Pip(.72f,.72f);}
            if(v>=4){Pip(.28f,.72f);Pip(.72f,.28f);}
            if(v==6){Pip(.28f,.5f);Pip(.72f,.5f);}
            if(f.isGold&&ring)UiKit.Ring(t,"GoldRim14",-3,-3,tile+6,tile+6,UiKit.Gold);
        }
    }
}
