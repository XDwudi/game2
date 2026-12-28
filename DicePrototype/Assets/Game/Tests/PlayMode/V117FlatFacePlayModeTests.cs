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
    /// <summary>V1.1.7 N1-D (docs/specs/v117/briefs/N1_NEWRUN_TRAIT.md): the flat faces of an eight-sided die. Pictures of all N1
    /// cases go to artifacts/cache/v117/n1; the ones handed over are copied to evidence/v117/ui/n1.</summary>
    public sealed partial class GameplayPlayModeTests
    {
        private static string TraitOutput117
        {
            get
            {
                string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","artifacts","cache","v117","n1",Screen.width+"x"+Screen.height));
                Directory.CreateDirectory(dir);return dir;
            }
        }
        private IEnumerator TraitShot117(string name)
        {
            yield return new WaitForEndOfFrame();
            var texture=ScreenCapture.CaptureScreenshotAsTexture();
            try{File.WriteAllBytes(Path.Combine(TraitOutput117,name+".png"),texture.EncodeToPNG());}
            finally{UnityEngine.Object.Destroy(texture);}
        }
        private DieInstance EightSidedDie117()=>new DieInstance{dieId="D008",createdSerial=8,lifetime="permanent",faces=DiceFactory.StandardFaces(app.Config.DieKind(GameConfig.EightSidedKindId))};

        /// <summary>N1-D: a face of an eight-sided die is a square with its corners cut off and a numeral, 1 to 8 alike, in the
        /// strips (hover, details, face pick) and the block of a new die (the rules examples are pictures of dice since V1.1.9); a six-sided die keeps its
        /// pips. The numeral stands in the middle, is at least 13 pixels tall and reads at 4.5:1; gold, dimmed and chosen
        /// faces follow the cut corners; a chosen face can be clicked.</summary>
        [UnityTest] public IEnumerator PLAY_V117_N1_EightSidedFacesAreCutSquaresWithNumerals()
        {
            yield return W14Load(W14ShopFixture(false));
            const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
            var strip=typeof(GameApp).GetMethod("FaceStrip14",hidden);var block=typeof(GameApp).GetMethod("FaceGrid117",hidden);var example=typeof(GameApp).GetMethod("Art07PipTile",hidden);
            var six=app.Session.State.dice[0];var eight=EightSidedDie117();var special=EightSidedDie117();
            special.faces[2].isGold=special.faces[7].isGold=true;special.faces[1].texture="smooth";special.faces[4].texture="rough";
            string picked=null;
            foreach(bool assist in new[]{true,false})
            {
                SettlementField07("colorAssist07",assist);
                var panel=UiKit.Box(W14Main,"FlatFaces117",300,120,1100,620,UiKit.Paper);
                RectTransform Strip(DieInstance die,float x,float y,Action<string> pick=null,string selected=null,ICollection<string> legal=null)=>
                    (RectTransform)strip.Invoke(app,new object[]{UiKit.Rect(panel,"At"+x+"_"+y,x,y,560,160),die,0f,0f,48f,UiKit.Ink,pick,selected,"FaceTile14_",8f,null,legal});
                var plain=Strip(six,20,20);var numbers=Strip(eight,20,110);var marked=Strip(special,20,270);
                var pick=Strip(eight,20,430,id=>picked=id,"E08",new[]{"E01","E02","E08"});
                var grids=UiKit.Rect(panel,"Grids117",600,20,400,300);block.Invoke(app,new object[]{grids,eight,new Rect(0,0,124,80),UiKit.Ink});var grid=(RectTransform)grids.Find("FaceStrip14");
                var tiles=UiKit.Rect(panel,"Examples117",600,140,400,60);
                for(int v=1;v<=8;v++)example.Invoke(app,new object[]{tiles,"Example"+v,v,v%2==0?UiKit.Red:UiKit.Ink,(v-1)*44f,0f,40f,v,1f});
                yield return Art073Settle(.3f);

                Assert.That(plain.GetComponentsInChildren<OctagonFace117>(false),Is.Empty,"a six-sided die keeps its square tiles");
                Assert.That(plain.GetComponentsInChildren<TextMeshProUGUI>(false),Is.Empty,"and its pips");
                foreach(var (row,what) in new[]{(numbers,"strip"),(marked,"marked"),(pick,"pick"),(grid,"block")})
                {
                    var die=row==marked?special:eight;
                    foreach(var f in die.faces)
                    {
                        var tile=(RectTransform)row.Find("FaceTile14_"+f.faceId);string scope=what+" "+f.faceId+" assist "+assist;
                        Assert.That(tile.sizeDelta.x,Is.EqualTo(row==grid?tile.sizeDelta.y:48f),scope);
                        var face=tile.GetComponentsInChildren<OctagonFace117>(false).First(o=>o.fillCenter);
                        Assert.That(face.rectTransform.rect.size,Is.EqualTo(tile.rect.size),scope);
                        var label=tile.Find("FaceNumeral117").GetComponent<TextMeshProUGUI>();Assert.That(label.text,Is.EqualTo(f.permanentPip.ToString()),scope);
                        var ink=W11bGlyphRects(label).Single();var at=V06ScreenRect(tile);
                        Assert.That(Vector2.Distance(ink.center,at.center),Is.LessThan(1f),scope+" stands in the middle");
                        Assert.That(ink.height,Is.GreaterThanOrEqualTo(13f),scope+" height");
                        Assert.That(ink.xMin>=at.xMin&&ink.xMax<=at.xMax&&ink.yMin>=at.yMin&&ink.yMax<=at.yMax,Is.True,scope+" inside");
                        Assert.That(GameApp.Contrast11(label.color,UiKit.Paper),Is.GreaterThanOrEqualTo(GameApp.MinContrast11),scope+" contrast");
                        Assert.That(tile.GetComponentsInChildren<Image>(false).Any(i=>i.name.StartsWith("Pip",StringComparison.Ordinal)),Is.False,scope+" has no pips");
                        Assert.That(tile.Find("NumeralShape117")?.gameObject.activeSelf==true,Is.EqualTo(assist),scope+" shape cue");
                        Assert.That(tile.Find("GoldRim14")?.gameObject.activeSelf==true,Is.EqualTo(f.isGold),scope+" gold rim");
                        if(f.isGold)Assert.That(tile.Find("GoldRim14").GetComponent<OctagonFace117>().fillCenter,Is.False,scope);
                        if(row!=pick)continue;
                        Assert.That(tile.Find("Unavailable14")?.gameObject.activeSelf==true,Is.EqualTo(f.permanentPip>2&&f.permanentPip<8),scope+" dimmed");
                        Assert.That(tile.Find("Selected14")?.gameObject.activeSelf==true,Is.EqualTo(f.faceId=="E08"),scope+" ringed");
                        var button=tile.GetComponent<UnityEngine.UI.Button>();Assert.That(button.targetGraphic,Is.SameAs(face),scope);
                        Assert.That(tile.Find("Face").gameObject.activeSelf,Is.False,scope+" hides the square surface");
                    }
                }
                pick.Find("FaceTile14_E02").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();Assert.That(picked,Is.EqualTo("E02"));picked=null;
                // The rules examples: each number has its own picture of a die in its colour (V1.1.9; the picture of 7 and 8 is an eight-sided die).
                for(int v=1;v<=8;v++)
                {
                    var die=tiles.Cast<Transform>().Single(t=>t.gameObject.activeSelf&&t.name=="Example"+v).Find("Die119").GetComponent<Image>();
                    Assert.That(die.sprite!=null?die.sprite.name:null,Is.EqualTo("die_"+(v%2==0?"red":"blue")+v),"example "+v);
                }

                yield return new WaitForEndOfFrame();var shot=ScreenCapture.CaptureScreenshotAsTexture();
                try
                {
                    File.WriteAllBytes(Path.Combine(TraitOutput117,"flat-faces-assist-"+(assist?"on":"off")+".png"),shot.EncodeToPNG());
                    // The corner of a tile is the paper behind it; the middle of each side has the line.
                    var r=V06ScreenRect((RectTransform)numbers.Find("FaceTile14_E01"));
                    Color At(float x,float y)=>shot.GetPixel(Mathf.FloorToInt(r.xMin+x),Mathf.FloorToInt(r.yMin+y));
                    float Far(Color a,Color b)=>Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);
                    foreach(float x in new[]{2f,r.width-3f})foreach(float y in new[]{2f,r.height-3f})Assert.That(Far(At(x,y),UiKit.Paper),Is.LessThan(.05f),"corner "+x+","+y);
                    foreach(var p in new[]{new Vector2(r.width*.5f,0),new Vector2(r.width*.5f,r.height-1),new Vector2(0,r.height*.5f),new Vector2(r.width-1,r.height*.5f)})
                        Assert.That(new[]{-1f,0f,1f}.Max(d=>Far(At(p.x+(p.y>0&&p.y<r.height-1?d:0),p.y+(p.y>0&&p.y<r.height-1?0:d)),UiKit.Paper)),Is.GreaterThan(.4f),"line at "+p);
                }
                finally{UnityEngine.Object.Destroy(shot);}
                UnityEngine.Object.DestroyImmediate(panel.gameObject);
            }
        }
    }
}
