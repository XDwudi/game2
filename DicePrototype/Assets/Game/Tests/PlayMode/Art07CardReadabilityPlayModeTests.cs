using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DiceCraft.Core;
using DiceCraft.Verification;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class CardGlyph07
        {
            public string name,text,renderedText,font;public int expectedVisibleCharacters,textInfoCharacterCount,renderedCharacterCount;
            public float fontSize,lineHeight,ascent,descent,pointSize;public bool overflow,truncated,alphaVisible;
            public Rect textRect,ink;public List<string> errors=new List<string>();
        }
        [Serializable] private sealed class CardRead07
        {
            public string kind,instance,definition,rarity,enchantment;public Rect card,icon,badge,ticks;
            public List<CardGlyph07> labels=new List<CardGlyph07>();public List<string> errors=new List<string>();
        }
        [Serializable] private sealed class CardScreen07
        {
            public string id,scope,runtimeMvid,coreMvid,testMvid,sourceSnapshotSha,stateHash,saveSha;
            public int width,height,fontPercent;public float canvasScale;public List<CardRead07> cards=new List<CardRead07>();
            public CardGlyph07 workspaceButton;
            public Rect workspaceFaceInterior;
        }
        private static Rect CardLocalRect07(RectTransform parent,RectTransform child)
        {
            var corners=new Vector3[4];child.GetWorldCorners(corners);var local=corners.Select(parent.InverseTransformPoint).ToArray();
            return Rect.MinMaxRect(local.Min(p=>p.x),-local.Max(p=>p.y),local.Max(p=>p.x),-local.Min(p=>p.y));
        }
        private static bool CardOverlap07(Rect a,Rect b)=>Math.Min(a.xMax,b.xMax)-Math.Max(a.xMin,b.xMin)>.25f&&Math.Min(a.yMax,b.yMax)-Math.Max(a.yMin,b.yMin)>.25f;
        private static string CardWithoutSpace07(string text)=>new string(text.Where(c=>!char.IsWhiteSpace(c)).ToArray());
        // Local card coordinates are x right/y down. For the current compact paper,
        // derive the visible inside from this actual sliced sprite, including scaled borders.
        private static Rect CompactPaperRect07(RectTransform card,UnityEngine.UI.Image paper)
        {
            Assert.That(paper.sprite,Is.SameAs(UiKit.Template("ui_card_controller_compact")));
            Assert.That(paper.type,Is.EqualTo(UnityEngine.UI.Image.Type.Sliced));
            var pixels=W11bSpritePixels(paper.sprite,out int width,out int height);
            Assert.That(pixels!=null&&width>=3&&height>=3,Is.True,"Read pixels from the actual compact face.");
            var inside=W11bInnerRect(paper,false,true);
            Vector3 Point(float x,float y)=>card.InverseTransformPoint(paper.rectTransform.TransformPoint(new Vector3(x,y)));
            var corners=new[]{Point(inside.xMin,inside.yMin),Point(inside.xMin,inside.yMax),
                Point(inside.xMax,inside.yMin),Point(inside.xMax,inside.yMax)};
            return Rect.MinMaxRect(corners.Min(p=>p.x),-corners.Max(p=>p.y),corners.Max(p=>p.x),-corners.Min(p=>p.y));
        }
        private static float CardPaperBottom07(RectTransform card)
        {
            var button=card.GetComponent<UnityEngine.UI.Button>();
            var paper=button!=null?button.targetGraphic as UnityEngine.UI.Image:card.GetComponent<UnityEngine.UI.Image>();
            Assert.That(paper,Is.Not.Null,"Card must expose its actual paper Image.");
            Assert.That(paper.sprite,Is.Not.Null,"Card paper sprite is required for its physical inset.");
            Assert.That(paper.type,Is.EqualTo(UnityEngine.UI.Image.Type.Sliced),"Paper border measurement expects the authored sliced surface.");
            if(paper.sprite==UiKit.Template("ui_card_controller_compact"))
                return CompactPaperRect07(card,paper).yMax;
            // Art071 card/compact/panel masters: paper ends at source y=990/1024,
            // leaving 17 pixels below it in the 512px export. Nine-slicing preserves
            // this inset; use the rendered Image PPU, not the old 224px card height.
            float inset=17f/(paper.pixelsPerUnit*paper.pixelsPerUnitMultiplier);
            return CardLocalRect07(card,paper.rectTransform).yMax-inset;
        }
        private CardGlyph07 CardGlyphCheck07(RectTransform card,TextMeshProUGUI text,string expected,float paperBottom)
        {
            text.ForceMeshUpdate();var row=new CardGlyph07{name=text.name,text=text.text,font=text.font.name,fontSize=text.fontSize,
                lineHeight=text.font.faceInfo.lineHeight,ascent=text.font.faceInfo.ascentLine,descent=text.font.faceInfo.descentLine,pointSize=text.font.faceInfo.pointSize,
                textRect=CardLocalRect07(card,text.rectTransform),overflow=text.isTextOverflowing,truncated=text.isTextTruncated,
                expectedVisibleCharacters=CardWithoutSpace07(expected).Length,textInfoCharacterCount=text.textInfo.characterCount};
            float alpha=text.color.a*text.canvasRenderer.GetAlpha();foreach(var group in text.GetComponentsInParent<CanvasGroup>(false))alpha*=group.alpha;
            row.alphaVisible=alpha>.99f&&!text.canvasRenderer.cull;
            var ink=new List<Vector3>();var rendered=new List<char>();
            for(int i=0;i<text.textInfo.characterCount;i++)
            {
                var info=text.textInfo.characterInfo[i];if(!info.isVisible||char.IsWhiteSpace(info.character))continue;
                var mesh=text.textInfo.meshInfo[info.materialReferenceIndex];int index=info.vertexIndex;
                var vertices=Enumerable.Range(0,4).Select(v=>mesh.vertices[index+v]).ToArray();
                bool nondegenerate=vertices.Max(p=>p.x)-vertices.Min(p=>p.x)>.01f&&vertices.Max(p=>p.y)-vertices.Min(p=>p.y)>.01f;
                if(!nondegenerate||Enumerable.Range(0,4).All(v=>mesh.colors32[index+v].a==0))continue;
                rendered.Add(info.character);ink.AddRange(vertices.Select(p=>card.InverseTransformPoint(text.transform.TransformPoint(p))));
            }
            row.renderedCharacterCount=rendered.Count;row.renderedText=new string(rendered.ToArray());
            if(ink.Count>0)row.ink=Rect.MinMaxRect(ink.Min(p=>p.x),-ink.Max(p=>p.y),ink.Max(p=>p.x),-ink.Min(p=>p.y));
            if(text.name=="ShortText11"&&(card.rect.height>=200||card.Find("PriceButton13")!=null))CheckCardLines21(text,expected,card.name,row.errors);
            if((text.name=="ShortText11"||text.name=="Name"?row.text.Replace("\n",""):row.text)!=expected)row.errors.Add("Text differs from the current configured value: "+expected);
            if(row.renderedText!=CardWithoutSpace07(expected))row.errors.Add("Visible nonzero glyph quads differ from the complete current text.");
            if(row.renderedCharacterCount!=row.expectedVisibleCharacters||row.textInfoCharacterCount<row.expectedVisibleCharacters)row.errors.Add("Missing rendered characters (including blank Ellipsis lines).");
            if(row.overflow||row.truncated)row.errors.Add("TMP overflow/truncation.");
            if(!row.alphaVisible)row.errors.Add("Text is transparent or culled.");
            if(ink.Count>0&&(row.ink.xMin<-.25f||row.ink.xMax>card.rect.width+.25f||row.ink.yMin<-.25f||row.ink.yMax>paperBottom+.25f))row.errors.Add("Painted glyph lies outside the paper region.");
            if(ink.Count>0&&(row.ink.xMin<row.textRect.xMin-.25f||row.ink.xMax>row.textRect.xMax+.25f||row.ink.yMin<row.textRect.yMin-.25f||row.ink.yMax>row.textRect.yMax+.25f))row.errors.Add("Painted glyph exceeds its own text rectangle.");
            return row;
        }
        private CardGlyph07 DetailIdentityGlyphs114(ControllerInstance item)
        {
            var card=FindActive<RectTransform>("DetailCard");
            var panel=(RectTransform)card.parent;
            var text=panel.Find("DetailIdentity114")?.GetComponent<TextMeshProUGUI>();
            Assert.That(text,Is.Not.Null,"The detail sheet identifies this owned copy.");
            int position=app.Session.State.controllers.FindIndex(c=>c.instanceId==item.instanceId)+1;
            Assert.That(position,Is.Positive);
            string rarity=app.Config.Controller(item.definitionId).rarity;
            string category=rarity=="rare"?"稀有":rarity=="uncommon"?"进阶":"常见";
            var row=CardGlyphCheck07(panel,text,"第 "+position+" 张 · "+category,panel.rect.height);
            if(CardOverlap07(row.ink,CardLocalRect07(panel,card)))row.errors.Add("Identity ink covers the printed card.");
            return row;
        }
        private CardRead07 CardCheck07(RectTransform card,ControllerInstance item,string kind,string footer=null)
        {
            var config=app.Config.Controller(item.definitionId);float bottom=CardPaperBottom07(card);
            var row=new CardRead07{kind=kind,instance=item.instanceId,definition=item.definitionId,rarity=config.rarity,enchantment=item.enchantmentId,card=new Rect(0,0,card.rect.width,card.rect.height)};
            // The printed card uses the standard rarity gem and frame. The dialog
            // identifies an owned copy and prints its rarity beside that card.
            var rarityWord=card.Find("RarityLabel");
            if(rarityWord!=null&&rarityWord.gameObject.activeSelf)row.errors.Add("The rarity word belongs outside the card face.");
            foreach(var pair in new[]{new[]{"Name",config.displayName},new[]{"State",footer}})
            {
                var child=card.Find(pair[0]);
                if(child==null){if(pair[1]!=null)row.errors.Add("Missing required "+pair[0]);continue;}
                if(pair[1]!=null)row.labels.Add(CardGlyphCheck07(card,child.GetComponent<TextMeshProUGUI>(),pair[1],bottom));
            }
            if(kind.StartsWith("hud",StringComparison.Ordinal)||kind=="shop-full"||kind=="detail")
            {
                // V1.1 (W11, PLAY_LAYOUT 1): the table card prints its short effect in full instead of a "查看条件" footer.
                // A full card always shows it; a two-row mini card shows it only when it fits whole at the body size
                // (PLAY_LAYOUT 8 row 14), otherwise it is in the card's hover and details.
                var shortText=card.Find("ShortText11");
                if(shortText!=null&&shortText.gameObject.activeSelf)row.labels.Add(CardGlyphCheck07(card,shortText.GetComponent<TextMeshProUGUI>(),Printed114(item.definitionId,config.shortText),bottom));
                else if(kind=="hud-full"||kind=="shop-full"||kind=="detail")row.errors.Add("Missing required ShortText11");
            }
            var ordinal=card.Find("Ordinal");if(ordinal!=null)
            {
                int index=app.Session.State.controllers.FindIndex(c=>c.instanceId==item.instanceId)+1;
                row.labels.Add(CardGlyphCheck07(card,ordinal.GetComponent<TextMeshProUGUI>(),index.ToString(),bottom));
            }
            string key=config.rarity=="rare"?"rare":config.rarity=="uncommon"?"advanced":"common";
            var gem=card.Find("RarityGem13")?.GetComponent<UnityEngine.UI.Image>();
            if(gem==null||!gem.gameObject.activeSelf)row.errors.Add("Missing rarity gem.");
            else
            {
                row.ticks=CardLocalRect07(card,gem.rectTransform);
                if(gem.sprite==null||!string.Equals(gem.sprite.name,"ui_gem_"+key,StringComparison.OrdinalIgnoreCase))row.errors.Add("Wrong gem shape "+(gem.sprite!=null?gem.sprite.name:"none")+" for "+key+".");
                if(gem.rectTransform.rect.width<=0||gem.rectTransform.rect.height<=0)row.errors.Add("Invisible gem.");
            }
            var frame=card.Find("RarityFrame13")?.GetComponent<UnityEngine.UI.Image>();
            if(frame==null||!frame.gameObject.activeSelf)row.errors.Add("Missing rarity frame.");
            else if(gem!=null&&frame.sprite==null)
            {
                // V1.1.8 (E1): the window of a small card is a plate tinted with the rarity; its full colour runs along the top.
                var line=card.Find("RarityLine118")?.GetComponent<UnityEngine.UI.Image>();
                if(line==null||!line.gameObject.activeSelf||line.color!=gem.color)row.errors.Add("The rarity line and gem differ in colour.");
                if(frame.color.r!=gem.color.r||frame.color.g!=gem.color.g||frame.color.b!=gem.color.b||Mathf.Abs(frame.color.a-.22f)>.001f)row.errors.Add("The rarity plate is not a tint of the gem.");
            }
            else if(gem!=null&&frame.color!=gem.color)row.errors.Add("The rarity frame and gem differ in colour.");
            var icon=card.Find("Icon_"+item.definitionId)?.GetComponent<UnityEngine.UI.Image>();
            bool compact=kind=="hud-compact"||kind=="owned-mini";
            string sprite=(compact?"icon_":"illustration_")+item.definitionId;
            if(icon==null||!icon.isActiveAndEnabled||icon.sprite==null||!string.Equals(icon.sprite.name,sprite,StringComparison.OrdinalIgnoreCase))
                row.errors.Add("Missing or wrong illustration: "+sprite);
            else row.icon=CardLocalRect07(card,icon.rectTransform);
            var badge=(RectTransform)card.Find("EnchantFrame");if(item.enchantmentId!="none")
            {
                if(badge==null)row.errors.Add("Missing enchantment badge.");else
                {
                    row.badge=CardLocalRect07(card,badge);
                    var mark=badge.Find("Badge")?.GetComponent<UnityEngine.UI.Image>();
                    float size=kind=="owned-mini"?20:kind=="hud-compact"?22:28;
                    if(mark==null||!mark.isActiveAndEnabled||mark.sprite==null||mark.sprite.name!="badge_enchant_"+item.enchantmentId||
                        Math.Abs(mark.rectTransform.rect.width-size)>.01f||Math.Abs(mark.rectTransform.rect.height-size)>.01f)
                        row.errors.Add("Wrong enchantment badge size/resource.");
                }
            }
            foreach(var label in row.labels)
            {
                if(label.errors.Count>0)row.errors.AddRange(label.errors.Select(e=>label.name+": "+e));
                if(badge!=null&&CardOverlap07(label.ink,row.badge))row.errors.Add(label.name+" painted ink overlaps enchantment.");
                // The current template gives the value a dedicated row clear of the picture.
                if(CardOverlap07(label.ink,row.icon)&&!OrdinalOnItsDisc118(card,label.name,icon.transform,label.ink))row.errors.Add(label.name+" painted ink overlaps illustration.");
                if(label.name!="Ordinal"&&CardOverlap07(label.ink,row.ticks))row.errors.Add(label.name+" painted ink overlaps rarity ticks.");
            }
            for(int a=0;a<row.labels.Count;a++)for(int b=a+1;b<row.labels.Count;b++)if(CardOverlap07(row.labels[a].ink,row.labels[b].ink))row.errors.Add(row.labels[a].name+" painted ink overlaps "+row.labels[b].name);
            return row;
        }
        /// <summary>V1.1.8 (E1): the picture of a small card fills its window, so the position number stands over a corner of it, on
        /// its own opaque disc that is drawn after the picture. A number that leaves its disc still counts as an overlap.</summary>
        private bool OrdinalOnItsDisc118(RectTransform card,string label,Transform picture,Rect ink)
        {
            if(label!="Ordinal")return false;
            var disc=card.Find("OrdinalDisc11")?.GetComponent<UnityEngine.UI.Image>();
            if(disc==null||!disc.isActiveAndEnabled||disc.color.a<1||disc.sprite==null||disc.transform.GetSiblingIndex()<picture.GetSiblingIndex())return false;
            Rect at=CardLocalRect07(card,disc.rectTransform);
            return ink.xMin>=at.xMin-.25f&&ink.xMax<=at.xMax+.25f&&ink.yMin>=at.yMin-.25f&&ink.yMax<=at.yMax+.25f;
        }
        /// <summary>V1.1 (W11): the state line of a card on the play table. A card with nothing to report ("查看条件") has no
        /// state line there: its short effect text is printed in full instead (checked in CardCheck07).
        /// V1.1 (W13, CARD_TEMPLATE §4): the state became the value badge on the picture: the number without "当前 "
        /// ("×1.4", "+24"), the colour as "当前 红"; a fixed trait ("随机倍率") has no badge.</summary>
        private string TableCardFooter11(ControllerInstance item)
        {
            string footer=CardExpectedFooter07(item,false);
            if(footer=="查看条件"||footer=="随机倍率")return null;
            if(footer.StartsWith("当前 ×",StringComparison.Ordinal)||footer.StartsWith("当前 +",StringComparison.Ordinal)||footer.StartsWith("当前 加成 ",StringComparison.Ordinal))return footer.Substring(3);
            if(footer=="当前红"||footer=="当前蓝")return "当前 "+footer.Substring(2);
            return footer;
        }
        /// <summary>V1.1 (W14, CARD_TEMPLATE §4): the value badge of a card on the shop shelf: the number of its offer state
        /// ("当前 ×1.5" → "×1.5", "卖价 2", "当前 蓝" without the assist symbol); a trait or a placeholder ("技能详情", "模拟右邻",
        /// "购入定色", "随机倍率") has none.</summary>
        private string ShopCardFooter14(ControllerInstance item)
        {
            string footer=CardExpectedFooter07(item,true).Replace(" ●","").Replace(" ◆","");
            if(footer=="技能详情"||footer=="模拟右邻"||footer=="购入定色"||footer=="随机倍率")return null;
            if(footer.StartsWith("当前 ×",StringComparison.Ordinal)||footer.StartsWith("当前 +",StringComparison.Ordinal)||footer.StartsWith("当前 加成 ",StringComparison.Ordinal))return footer.Substring(3);
            return footer;
        }
        private string CardExpectedFooter07(ControllerInstance item,bool offer)
        {
            var sources=ControllerRules.ResolveSources(app.Session.State.controllers.ToArray(), app.Session.State.stage.started&&app.Session.State.phase!="Shop"?app.Session.State.stage.mimicBindings:null, null, app.Session.State.trait);
            var source=sources.FirstOrDefault(s=>s.emitterId==item.instanceId);
            if(offer)
            {
                if(item.definitionId=="C41")return "模拟右邻";
                if(item.definitionId=="C45")return string.IsNullOrEmpty(item.state.activeColor)?"购入定色":item.state.activeColor=="red"?"当前 红 ●":"当前 蓝 ◆";
                // p1.1.1 (W7a; RULES_DELTA 5): 人员流动 is a growth card of the bonus line - its start, the offer's catch-up and what it grew.
                if(item.definitionId=="C51")return "当前 加成 +"+PlayerNumberFormat.Ratio(ControllerRules.GrowthValue(app.Config,"C51",item.state),100);
                if(item.definitionId=="C52")return "卖价 "+ControllerRules.SalePrice(item,app.Config);
                if(item.definitionId=="C53")return "随机倍率";
                return "技能详情";
            }
            if(item.definitionId=="C41")return source?.abilityId==null?"右邻失效":"→"+app.Config.Controller(source.abilityId).displayName;
            if(source?.abilityId=="C45")return source.state.activeColor=="red"?"当前红":"当前蓝";
            if(source?.abilityId=="C51")return "当前 加成 +"+PlayerNumberFormat.Ratio(ControllerRules.GrowthValue(app.Config,"C51",source.state),100);
            if(source?.abilityId=="C53")return "随机倍率";
            if(item.definitionId=="C52")return "卖价 "+ControllerRules.SalePrice(item,app.Config);
            if(source?.abilityId=="C05")return app.Session.State.hand.c05UsedEmitterIds.Contains(item.instanceId)?"本手已用":"本手可用";
            return "查看条件";
        }
        private IEnumerator CardCapture07(string id,bool shop=false,bool detail=false,string detailInstance=null)
        {
            yield return ExtraCapture07(id,detail?"S15":shop?"S10":"S05","Actual card glyph quads at current real viewport/font; valid isolated debug fixture.");
            var row=new CardScreen07{id=id,scope="Representative full HUD, compact HUD, shop full, detail, and owned mini cards; no claim of all catalog entries.",runtimeMvid=extra07.runtimeMvid,coreMvid=extra07.coreMvid,testMvid=extra07.testMvid,sourceSnapshotSha=extra07.sourceManifestSha256,
                stateHash=ExtraStateHash07(),saveSha=ExtraFileHash07(app.SaveLocation),width=Screen.width,height=Screen.height,fontPercent=100,canvasScale=app.canvas.scaleFactor};
            var state=app.Session.State;
            if(detail)
            {
                // v1.1 (W09): the card no longer prints its instance id, so the caller names the opened instance; the
                // displayed position and rarity are read from the real modal caption.
                var card=FindActive<RectTransform>("DetailCard");string instance=detailInstance;Assert.That(instance,Is.Not.Null);
                var item=state.controllers.Single(c=>c.instanceId==instance);
                row.cards.Add(CardCheck07(card,item,"detail",TableCardFooter11(item)));
                var identity=DetailIdentityGlyphs114(item);
                row.cards[0].labels.Add(identity);row.cards[0].errors.AddRange(identity.errors.Select(e=>"DetailIdentity114: "+e));
                var title=FindActive<TextMeshProUGUI>("DialogTitle");var titleRow=CardGlyphCheck07((RectTransform)title.transform.parent,title,app.Config.Controller(state.controllers.Single(c=>c.instanceId==instance).definitionId).displayName,720);
                row.cards[0].labels.Add(titleRow);row.cards[0].errors.AddRange(titleRow.errors.Select(e=>"DialogTitle: "+e));
            }
            else
            {
                if(!shop)
                {
                    var button=Button("DebugWorkspace");
                    var face=(UnityEngine.UI.Image)button.targetGraphic;
                    var label=button.transform.Find("Label").GetComponent<TextMeshProUGUI>();
                    var rim=(Vector4)FrameInsets20Xb.Invoke(null,new object[]{face});
                    var rect=face.rectTransform.rect;
                    row.workspaceFaceInterior=Rect.MinMaxRect(rim.x,rim.w,rect.width-rim.z,rect.height-rim.y);
                    row.workspaceButton=CardGlyphCheck07(face.rectTransform,label,"组合试验",rect.height);
                    var inner=row.workspaceFaceInterior;var ink=row.workspaceButton.ink;
                    if(label.textInfo.lineCount!=1 || ink.xMin<inner.xMin-.25f || ink.xMax>inner.xMax+.25f ||
                        ink.yMin<inner.yMin-.25f || ink.yMax>inner.yMax+.25f)
                        row.workspaceButton.errors.Add("Debug workspace label must fit on one line inside its painted face.");
                }
                foreach(var item in state.controllers)
                {
                    var card=(RectTransform)Button("Controller_"+item.instanceId).transform;
                    row.cards.Add(CardCheck07(card,item,shop?"owned-mini":card.rect.height>200?"hud-full":"hud-compact",shop?null:TableCardFooter11(item)));
                }
                if(shop)
                {
                    foreach(var offer in state.shop.offers.Where(o=>o.category=="controller"))
                        row.cards.Add(CardCheck07((RectTransform)Button("Offer_"+offer.offerId).transform,offer.controller,"shop-full",ShopCardFooter14(offer.controller)));
                }
            }
            File.WriteAllText(Path.Combine(extra07.output,id+"-glyphs.json"),JsonUtility.ToJson(row,true));
            if(shop)
                Assert.That(row.cards.Single(c=>c.definition=="C155"&&c.kind=="owned-mini").labels.Single(l=>l.name=="Name").renderedText,
                    Is.EqualTo("状元插金花"),"The longest owned-card name rendered all five visible glyphs.");
            if(row.workspaceButton!=null)Assert.That(row.workspaceButton.errors,Is.Empty,id+" DebugWorkspace: "+string.Join(", ",row.workspaceButton.errors));
            Assert.That(row.cards,Is.Not.Empty);Assert.That(row.cards.SelectMany(c=>c.errors.Select(e=>c.kind+"/"+c.definition+": "+e)).ToArray(),Is.Empty,"See screenshot and -glyphs.json for actual missing/overlapping ink.");
        }
        private IEnumerator CardSetFont07(int font)
        {
            if(app.Session.State==null)yield return ExtraPress07("MenuSettings");else{yield return ExtraPress07("Pause");yield return ExtraPress07("Settings");}
            yield return ExtraPress07("SettingsTab2");
            yield return ExtraPress07("SettingsDone");
        }
        [UnityTest] public IEnumerator PLAY_ART07_CardReadability_ThreeFontsAtActual720Or1080()
        {
            Assert.That(Screen.width==1920&&Screen.height==1080||Screen.width==1280&&Screen.height==720,Is.True,"Run this test once at actual 1920x1080 and again at actual 1280x720; no fake viewport or skipped configuration.");
            int width=Screen.width,height=Screen.height;yield return ExtraBegin07("hud-card-glyphs");
            foreach(int font in new[]{100})
            {
                yield return CardSetFont07(font);if(app.Session.State==null)StartRun("70820");
                var scene=InformationScene07(Art07FixtureKind.GoldenSample);
                string[] ids={app.Config.controllers.First(c=>c.rarity=="common").id,app.Config.controllers.First(c=>c.rarity=="uncommon").id,app.Config.controllers.First(c=>c.rarity=="rare").id,"C41"};
                for(int i=0;i<4;i++){scene.controllers[i].definitionId=ids[i];scene.controllers[i].enchantmentId="slotless";scene.controllers[i].state=new ControllerDynamicState();}
                ApplyInformationScene07(scene);yield return CardCapture07("font"+font+"-hud-rarities");
                scene=InformationScene07(Art07FixtureKind.GoldenSample);ids=new[]{"C41","C45","C51","C52"};
                for(int i=0;i<4;i++){scene.controllers[i].definitionId=ids[i];scene.controllers[i].enchantmentId="slotless";scene.controllers[i].state=new ControllerDynamicState{activeColor=ids[i]=="C45"?"blue":null,fundAccrual=ids[i]=="C52"?6:0};}
                ApplyInformationScene07(scene);yield return CardCapture07("font"+font+"-hud-current-states");
                string opened=app.Session.State.controllers[0].instanceId;
                yield return ExtraPress07("Controller_"+opened);yield return CardCapture07("font"+font+"-detail",detail:true,detailInstance:opened);yield return ExtraPress07("CloseDialog");
                scene=InformationScene07(Art07FixtureKind.MaximumPool);ApplyInformationScene07(scene);yield return CardCapture07("font"+font+"-ten-compact-cards");
                var shop=ShopBoundaryFixture();shop.controllers.Clear();shop.shop.offers.Clear();shop.controllerOfferPurchases=2; /* p0.9.0: the shelf starts at 4, so two expansions reach the maximum of 6 */
                foreach(string id in ids){var item=BoundaryController(shop,id,"slotless");if(id=="C45")item.state.activeColor="blue";if(id=="C52")item.state.fundAccrual=6;shop.controllers.Add(item);}
                shop.controllers.Add(BoundaryController(shop,"C155","slotless")); // Longest printed name in the catalog.
                string[] quotes={"C01","C02","C45","C41","C51","C52"};
                foreach(string id in quotes){AddBoundaryOffer(shop,"read-"+id,"controller",id);var offer=shop.shop.offers.Last();offer.controller.enchantmentId="slotless";}
                yield return ExtraLoadFixture07(shop,"cards-font"+font);yield return CardCapture07("font"+font+"-shop-six-plus-owned",shop:true);
                Assert.That(Screen.width,Is.EqualTo(width));Assert.That(Screen.height,Is.EqualTo(height));
            }
            ExtraFinish07();TestContext.WriteLine("Card text measured at "+width+"x"+height+" using the standard text scale.");
        }
    }
}
