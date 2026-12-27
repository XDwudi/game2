using System;
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>
    /// V1.1.7 A2B (docs/specs/v117/briefs/A2B_POLISH.md): a die's name says its kind where it stands by itself; the light edge
    /// of a numeral on glass; the faces of a six-sided die on a loot card have an edge; the frame of a target of 遥控骰子 goes
    /// around the die. The mesh of the wide edge is measured in V117D8GeometryTests.
    /// </summary>
    public sealed partial class GameplayPlayModeTests
    {
        private const string Kind117="八面骰 · ";
        /// <summary>The name of a die without its kind: what a six-sided die is called, and the words after 八面骰.</summary>
        private string A2Words(DieInstance die)
        {
            var marks=(GenerationConfig)typeof(GameApp).GetMethod("Marks117",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(app,new object[]{die});
            return GameApp.DieTitle14(die,marks).title;
        }
        private string A2Name(DieInstance die)=>(die.faces.Length==8?Kind117:"")+A2Words(die);
        /// <summary>The shop of the eight-sided set where names are at their longest: six dice held are eight-sided and glass, one
        /// of them with three gold faces; the two dice for sale are eight-sided and differ in nothing but their sums, so each says every
        /// word a die for sale has.</summary>
        private RunState A2LongNamesShop()
        {
            var shop=A2MixedShop(null,BothKinds117);shop.dice=shop.dice.OrderBy(d=>d.createdSerial).ToList();
            for(int i=0;i<shop.dice.Count;i++)
            {
                var d=shop.dice[i];d.isGlass=true;
                d.faces=i<6?DiceFactory.StandardFaces(app.Config.DieKind(GameConfig.EightSidedKindId)):DiceFactory.CreateStandard(app.Config,d.createdSerial).faces;
                for(int f=0;f<3&&i==5;f++)d.faces[f*2].isGold=true;
            }
            var sold=shop.shop.offers.Where(o=>o.category=="new_die").ToArray();Assert.That(sold.Length,Is.EqualTo(2));
            for(int k=0;k<sold.Length;k++)
            {
                var o=sold[k];o.die.faces=DiceFactory.StandardFaces(app.Config.DieKind(GameConfig.EightSidedKindId));
                for(int f=0;f<8;f++){o.die.faces[f].permanentPip=f==7?7-k:8;o.die.faces[f].baseColor=f%2==0?"red":"blue";}
                o.basePrice=app.Session.QuoteNewDie(o.die);
            }
            return shop;
        }
        private static string A2Flat(string text)=>text.Replace("\n"," · ").Replace(" ·  · "," · ");

        /// <summary>A2B-1, B1: the hovers of 我的骰子 and of the dice for sale, the replacement and the face-pick panel name an
        /// eight-sided die as one; six-sided names are what they were; the cards themselves keep the short name. Names that need it
        /// take two lines, no smaller than 19.5 units, and cover nothing.</summary>
        [UnityTest,Timeout(600000)] public IEnumerator PLAY_V117_A2B_1_ANameByItselfSaysTheKind()
        {
            var failures=new List<string>();string savedTheme=app.ThemeId11;int wrapped=0,exchanged=0;
            try
            {
                foreach(string theme in new[]{GameTheme.DefaultId,"swiss","comic"})
                {
                    foreach(bool longest in new[]{false,true})
                    {
                        var fixture=longest?A2LongNamesShop():A2MixedShop(null,BothKinds117);
                        fixture.shop.offers.RemoveAll(o=>o.category=="die_upgrade"||o.category=="service");
                        AddBoundaryOffer(fixture,"kind-glass","die_upgrade","U05");AddBoundaryOffer(fixture,"kind-remove","service","O04");
                        yield return W14Load(fixture);app.ApplyTheme11(theme);yield return Art073Settle(.3f);
                        string scope=theme+(longest?" longest":" mixed");
                        var held=app.Session.State.dice.OrderBy(d=>d.createdSerial).ToArray();
                        var offers=app.Session.State.shop.offers.Where(o=>o.category=="new_die").ToArray();
                        void Tip(Transform target,string wanted,bool eight,string what)
                        {
                            var hover=target.GetComponent<Art07HoverTip>();Assert.That(hover,Is.Not.Null,what);hover.show();Canvas.ForceUpdateCanvases();
                            var tip=FindActive<RectTransform>("ContentTooltip");var name=tip.Find("Name").GetComponent<TextMeshProUGUI>();name.ForceMeshUpdate();
                            Assert.That(A2Flat(name.text),Is.EqualTo(wanted),what);
                            Assert.That(name.fontSize,Is.GreaterThanOrEqualTo(19.5f),what);Assert.That(name.textInfo.lineCount,Is.LessThanOrEqualTo(2),what);
                            if(name.textInfo.lineCount>1){wrapped++;Assert.That(eight,Is.True,what+": a six-sided name keeps its one line");}
                            var box=V06ScreenRect(tip);var tiles=V06ScreenRect((RectTransform)tip.Find("FaceStrip14"));
                            foreach(var glyph in W11bGlyphRects(name))
                            {
                                if(!Art073Inside(glyph,box))failures.Add(what+": the name leaves the hover");
                                if(glyph.yMin<tiles.yMax-.5f)failures.Add(what+": the name covers the faces");
                            }
                            foreach(var text in tip.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>t!=name&&!string.IsNullOrWhiteSpace(t.text)))
                                if(W11bGlyphRects(text).Any(r=>!Art073Inside(r,box)))failures.Add(what+": "+text.name+" leaves the hover");
                            hover.hide();
                        }
                        for(int i=0;i<Math.Min(8,held.Length);i++)
                        {
                            var view=FindActive<Transform>("OwnedDie_"+held[i].dieId);
                            Tip(view,"第 "+(i+1)+" 颗 · "+A2Name(held[i]),held[i].faces.Length==8,scope+" 我的骰子 "+(i+1));
                        }
                        var names=GameApp.DieTitles14(offers.Select(o=>o.die).ToArray(),app.Config.generation);
                        foreach(var offer in offers)
                        {
                            // The words of dice for sale side by side can be more than those of the die alone (the next word tells two apart).
                            var card=FindActive<RectTransform>("Product_"+offer.offerId);bool eight=offer.die.faces.Length==8;
                            var target=card.GetComponentInChildren<Art073DieView>().transform;var hover=target.GetComponent<Art07HoverTip>();hover.show();
                            string shown=A2Flat(FindActive<RectTransform>("ContentTooltip").Find("Name").GetComponent<TextMeshProUGUI>().text);hover.hide();
                            if(eight)Assert.That(shown,Does.StartWith(Kind117+A2Words(offer.die)),scope);
                            else Assert.That(shown,Does.StartWith(A2Words(offer.die)).And.Not.Contain("八面骰"),scope);
                            Tip(target,shown,eight,scope+" 商品 "+offer.offerId);
                            Assert.That(card.GetComponentsInChildren<TextMeshProUGUI>(false).Any(t=>t.text.Contains("八面骰")),Is.False,scope+": the card keeps its short name");
                        }
                        // Replacing: every kind by every kind that is here.
                        foreach(var offer in offers.GroupBy(o=>o.die.faces.Length).Select(g=>g.First()))
                            foreach(var old in new[]{longest?held[5]:held.First(d=>d.faces.Length==8),held.First(d=>d.faces.Length==6)})
                            {
                                string what=scope+" "+old.faces.Length+" → "+offer.die.faces.Length;int at=Array.IndexOf(held,old)+1;
                                Click("Buy_"+offer.offerId);yield return null;Assert.That(app.FacePickStep14,Is.EqualTo("S1"),what);
                                Assert.That(A2Flat(FindActive<TextMeshProUGUI>("FacePickShort14").text),Is.EqualTo("新骰子："+A2Name(offer.die)),what);
                                W14CheckTexts(what+" S1",failures,"FacePick14");W14ButtonsInside("FacePick14",what+" S1",failures);
                                Click("Target_"+old.dieId);yield return null;Assert.That(app.FacePickStep14,Is.EqualTo("S3"),what);
                                Same("PurchasePreviewBody","第 "+at+" 颗 · "+A2Name(old)+" → "+A2Name(offer.die),what);
                                Same("FacePickDieLabel14","第 "+at+" 颗 · "+A2Name(old),what);
                                // On two lines, the old die is on the first and the new one on the second.
                                var rows=FindActive<TextMeshProUGUI>("PurchasePreviewBody").text.Split('\n');
                                if(rows.Length>1&&(old.faces.Length==8||offer.die.faces.Length==8)){exchanged++;Assert.That(rows[1],Does.StartWith("→ "),what);}
                                Panel(what+" S3");Click("CancelFacePick14");yield return null;
                            }
                        foreach(string id in new[]{"kind-glass","kind-remove"})
                            foreach(var die in new[]{held.First(d=>d.faces.Length==8),held.First(d=>d.faces.Length==6)})
                            {
                                if(longest&&id=="kind-glass")continue; // all of them are glass already
                                string what=scope+" "+id+" "+die.faces.Length;string label="第 "+(Array.IndexOf(held,die)+1)+" 颗 · "+A2Name(die);
                                if(id=="kind-glass"&&die.isGlass)continue;
                                Click("Buy_"+id);Click("Target_"+die.dieId);yield return null;
                                Same("PurchasePreviewBody",id=="kind-glass"?label+" → 玻璃骰":"删除 "+label,what);Panel(what);Click("CancelFacePick14");yield return null;
                            }
                        void Same(string label,string wanted,string what)
                        {
                            // A line may end at one of the name's own separators, which is then not drawn.
                            string Bare(string text)=>text.Replace("\n","").Replace(" ","").Replace("·","");
                            var text=FindActive<TextMeshProUGUI>(label);text.ForceMeshUpdate();Assert.That(Bare(text.text),Is.EqualTo(Bare(wanted)),what);
                            Assert.That(text.fontSize,Is.GreaterThanOrEqualTo(19.5f),what);Assert.That(text.textInfo.lineCount,Is.LessThanOrEqualTo(2),what+" "+label);
                            Assert.That(text.text.Split('\n').Any(line=>line.EndsWith("八",StringComparison.Ordinal)||line.EndsWith("八面",StringComparison.Ordinal)),Is.False,what+": 八面骰 stays in one piece");
                        }
                        void Panel(string what)
                        {
                            W14CheckTexts(what,failures,"FacePick14");W14ButtonsInside("FacePick14",what,failures);
                            var panel=FindActive<RectTransform>("FacePick14");var texts=panel.GetComponentsInChildren<TextMeshProUGUI>(false).Where(t=>t.enabled&&!string.IsNullOrWhiteSpace(t.text)).ToArray();
                            var boxes=texts.Select(t=>W11bGlyphRects(t)).ToArray();
                            for(int a=0;a<texts.Length;a++)for(int b=a+1;b<texts.Length;b++)
                                if(boxes[a].Any(p=>boxes[b].Any(q=>W13Overlap(p,q))))failures.Add(what+": "+texts[a].name+" and "+texts[b].name+" overlap");
                        }
                    }
                }
            }
            finally{app.ApplyTheme11(savedTheme);}
            Assert.That(exchanged,Is.GreaterThan(0),"The longest exchange needs two lines.");
            // At 1280x720 a name is at least 16 pixels (24 units) high, and the longest needs its second line.
            if(Screen.height==720)Assert.That(wrapped,Is.GreaterThan(0),"The longest names are long enough to need the second line.");
            Assert.That(failures,Is.Empty,string.Join("\n",failures.Take(20)));
        }

        private string A2FaceMesh(string id,string face)=>app.table.GetFaceOrientation(id).Find("Face_"+face).GetComponent<MeshFilter>().sharedMesh.name;
        /// <summary>A2B-1, B2: only the faces of an eight-sided glass die that are not gold carry the wide edge; six-sided glass
        /// dice are drawn from the very meshes of other six-sided dice.</summary>
        [UnityTest] public IEnumerator PLAY_V117_A2B_2_OnlyAnEightSidedGlassDieHasTheWideEdge()
        {
            StartRun("72005");Click("StartStage");yield return null;string savedTheme=app.ThemeId11;var table=app.table;
            try
            {
                foreach(string theme in MaterialThemes114)
                {
                    app.ApplyTheme11(theme);yield return Art073Settle(.2f);table.Hide();
                    var dice=new List<DieInstance>();
                    for(int i=0;i<4;i++)
                    {
                        var die=i<2?A2Eight(i+1,"A2W"+i):DiceFactory.CreateStandard(app.Config,i+1);die.dieId="A2W"+i;die.isGlass=i%2==1;
                        die.faces[0].isGold=true;die.faces[1].baseWeight=3;dice.Add(die);table.Display(die,A2Hand(die,2),A2Cell(i),1);
                    }
                    for(int k=1;k<=8;k++)
                    {
                        string face="E0"+k;bool gold=k==1;string plain=A2FaceMesh("A2W0",face),glass=A2FaceMesh("A2W1",face);
                        Assert.That(plain,Does.StartWith("Pips_"+k+(gold?"_Gold_":"_Plain_")).And.EndWith("_117"),theme);
                        Assert.That(glass,gold?(NUnit.Framework.Constraints.IResolveConstraint)Is.EqualTo(plain):Is.EqualTo(plain+"Glass"),theme);
                    }
                    for(int k=1;k<=6;k++)
                    {
                        Mesh Of(string id)=>table.GetFaceOrientation(id).Find("Face_F0"+k).GetComponent<MeshFilter>().sharedMesh;
                        Assert.That(Of("A2W3"),Is.SameAs(Of("A2W2")),theme+" six-sided face "+k);
                    }
                    // Turned into an ordinary die, it is drawn like one again.
                    dice[1].isGlass=false;table.Display(dice[1],A2Hand(dice[1],2),A2Cell(1),1);Assert.That(A2FaceMesh("A2W1","E03"),Does.EndWith("_117"),theme);
                }
            }
            finally{app.ApplyTheme11(savedTheme);app.Refresh();}
        }

        /// <summary>A2B-1, B3: on a loot card the faces of both kinds stand in the same two rows, and a six-sided face has an edge
        /// around its paper.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2B_3_TheFacesOnALootCardHaveAnEdge()
        {
            string savedTheme=app.ThemeId11;var fixture=A2MixedShop("L5",BothKinds117);int golden=0,ringless=0;
            try
            {
                foreach(string theme in MaterialThemes114)
                {
                    yield return W14Load(fixture);app.ApplyTheme11(theme);yield return Art073Settle(.3f);Assert.That(app.LootPage15,Is.True);
                    var sizes=new List<Vector2>();
                    foreach(var offer in app.Session.State.shop.offers.Where(o=>o.groupId=="LOOT"&&o.category=="new_die"))
                    {
                        var card=FindActive<RectTransform>("Product_"+offer.offerId);var block=(RectTransform)card.Find("FaceStrip14");Assert.That(block,Is.Not.Null);
                        int faces=offer.die.faces.Length;string what=theme+" "+faces;
                        var tiles=offer.die.faces.Select(f=>(RectTransform)block.Find("FaceTile14_"+f.faceId)).ToArray();Assert.That(tiles.All(t=>t!=null),Is.True,what);
                        Assert.That(tiles.Select(t=>Mathf.Round(t.anchoredPosition.y)).Distinct().Count(),Is.EqualTo(2),what+": two rows");
                        sizes.AddRange(tiles.Select(t=>t.sizeDelta));
                        foreach(var tile in tiles.Where(_=>faces==6))
                        {
                            var paper=(RectTransform)tile.Find("FacePaper117");Assert.That(paper,Is.Not.Null,what);
                            var outer=V06ScreenRect(tile);var inner=V06ScreenRect(paper);
                            Assert.That(new[]{inner.xMin-outer.xMin,outer.xMax-inner.xMax,inner.yMin-outer.yMin,outer.yMax-inner.yMax}.Min(),Is.GreaterThan(.95f),what+": an edge of a pixel all around");
                            Color a=tile.GetComponent<Image>().color,b=paper.GetComponent<Image>().color;Assert.That(a.a,Is.GreaterThan(.5f),what);
                            // Ink around a plain face; around a gold one the gold rim itself, and no ring over it.
                            bool gold=offer.die.faces.Single(f=>tile.name=="FaceTile14_"+f.faceId).isGold;
                            if(gold){golden++;Assert.That(((Vector4)(a-UiKit.Gold)).magnitude,Is.LessThan(.01f),what);Assert.That(tile.Find("GoldRim14"),Is.Null,what);}
                            else{ringless++;Assert.That(Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b),Is.GreaterThan(1),what+": darker than the paper");}
                        }
                        // The die is still there, over its faces, with its name and the sum under them.
                        var die=V06ScreenRect((RectTransform)card.GetComponentInChildren<Art073DieView>().transform);var row=V06ScreenRect(block);
                        // Its view has a margin of 8 units around the picture (OfferDiePreview14), and the row 2 above it.
                        Assert.That(die.yMin+8*app.canvas.scaleFactor,Is.GreaterThanOrEqualTo(row.yMax-.5f),what);Assert.That(die.height/app.canvas.scaleFactor,Is.GreaterThanOrEqualTo(60),what);
                        Assert.That(string.Concat(card.GetComponentsInChildren<TextMeshProUGUI>(false).Select(t=>t.text)).Replace("\n",""),Does.Contain("点数和 "+offer.die.faces.Sum(f=>f.permanentPip)),what);
                    }
                    Assert.That(sizes.Distinct().Count(),Is.EqualTo(1),theme+": every face the same size");
                }
                Assert.That(golden,Is.GreaterThan(0));Assert.That(ringless,Is.GreaterThan(0));
            }
            finally{app.ApplyTheme11(savedTheme);}
        }

        /// <summary>The body of a die as it is drawn, in pixels: an eight-sided one exactly, a six-sided one as the rounded cube.</summary>
        private Rect A2BodyRect(DieInstance die)
        {
            if(app.table.TryOctahedronScreenBounds117(die.dieId,out var low,out var high))return Rect.MinMaxRect(low.x,low.y,high.x,high.y);
            var pose=app.table.GetFaceOrientation(die.dieId);var camera=app.table.viewCamera;var inverse=Quaternion.Inverse(pose.rotation);
            float Reach(Vector3 way){var d=inverse*way;return pose.lossyScale.x*(.36f*(Mathf.Abs(d.x)+Mathf.Abs(d.y)+Mathf.Abs(d.z))+.14f);}
            Vector2 at=camera.WorldToScreenPoint(pose.position),right=camera.WorldToScreenPoint(pose.position+camera.transform.right*Reach(camera.transform.right)),top=camera.WorldToScreenPoint(pose.position+camera.transform.up*Reach(camera.transform.up));
            var half=new Vector2(right.x-at.x,top.y-at.y);return new Rect(at-half,half*2);
        }
        /// <summary>A2B-1, B4: the frame of a target of 遥控骰子 is the frame of a selected die and goes around the die as drawn, for
        /// both kinds and every number of dice; the dialog stays where it was.</summary>
        [UnityTest,Timeout(300000)] public IEnumerator PLAY_V117_A2B_4_TheRemoteFrameGoesAroundTheDie()
        {
            StartRun("72005");Click("StartStage");yield return null;string savedTheme=app.ThemeId11;
            try
            {
                foreach(string theme in new[]{GameTheme.DefaultId,"comic"})
                {
                    app.ApplyTheme11(theme);yield return Art073Settle(.3f);
                    foreach(int count in new[]{2,5,8,10})
                    {
                        var scene=W11Scene(W11Cards3,Enumerable.Range(0,count).Select(i=>i%6+1).ToArray(),"rb",0,true,items:0);for(int i=0;i<count;i+=2)A2MakeEight(scene,i,i%8+1);
                        scene.inventory.Add(new OwnedItem{instanceId="ITEM_"+(app.Session.State.nextItemSerial+20).ToString("D5"),contentId="I03"});
                        W11Apply(scene);yield return W11Settle();string what=theme+" "+count;
                        // The place of the first die in the pool, to compare with (V1.1.8 A2: a selected die stands in the tray, so its own
                        // frame is no longer around the die in the pool).
                        var place=V06ScreenRect(FindActive<RectTransform>("Die_"+scene.dice[0].dieId));
                        OpenRemoteItem();yield return W11Settle();
                        var frames=new List<Rect>();
                        foreach(var die in scene.dice)
                        {
                            var board=FindActive<RectTransform>("RemoteBoard"+die.dieId);var frame=V06ScreenRect(board);var body=A2BodyRect(die);
                            Assert.That(frame.xMin<=body.xMin&&frame.xMax>=body.xMax&&frame.yMin<=body.yMin&&frame.yMax>=body.yMax,Is.True,what+" "+die.faces.Length+"-sided: "+body+" in "+frame);
                            var edge=V06ScreenRect((RectTransform)board.Find("TargetEdge"));Assert.That((edge.min-frame.min).magnitude+(edge.max-frame.max).magnitude,Is.LessThan(1),what+": the drawn edge is the frame");
                            if(frames.Any(f=>f.Overlaps(frame)))Assert.Fail(what+": two targets overlap");frames.Add(frame);
                        }
                        Assert.That((frames[0].center-place.center).magnitude,Is.LessThan(14*app.canvas.scaleFactor),what+": around the die's own place");
                        Assert.That(frames[0].width<=place.width+24*app.canvas.scaleFactor&&frames[0].height<=place.height+24*app.canvas.scaleFactor,Is.True,what+": no wider than that place");
                        var dialog=FindActive<RectTransform>("Dialog");Assert.That(dialog.anchoredPosition,Is.EqualTo(new Vector2(496,-496)));Assert.That(dialog.sizeDelta,Is.EqualTo(new Vector2(1280,400)));
                        // A click on the frame chooses the die, and the frame keeps its place.
                        Click("RemoteBoard"+scene.dice[0].dieId);yield return null;var again=V06ScreenRect(FindActive<RectTransform>("RemoteBoard"+scene.dice[0].dieId));
                        Assert.That((again.min-frames[0].min).magnitude,Is.LessThan(.1f),what);Click("CloseDialog");yield return null;
                    }
                }
            }
            finally{app.ApplyTheme11(savedTheme);}
        }
    }
}
