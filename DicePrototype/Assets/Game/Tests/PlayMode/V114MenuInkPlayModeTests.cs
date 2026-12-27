using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private sealed class MenuInkGlyph114
        {
            public string path, text, character;
            public int index, batch, painted, unstable;
            public RectInt bounds;
            public Vector2Int strongestPixel;
            public Color32 ink, paper;
            public float contrast;
            [NonSerialized] public TextMeshProUGUI label;
            [NonSerialized] public int material, vertex;
            [NonSerialized] public Color32[] original;

            public void Show(bool visible)
            {
                var colours = label.textInfo.meshInfo[material].colors32;
                for (int k = 0; k < 4; k++)
                {
                    var c = original[k];
                    if (!visible) c.a = 0;
                    colours[vertex+k] = c;
                }
            }
        }

        [Serializable] private sealed class MenuInkPage114
        {
            public string source, unity, theme, state;
            public int width, height;
            public List<string> images = new List<string>();
            public List<MenuInkGlyph114> glyphs = new List<MenuInkGlyph114>();
        }

        // Isolate individual emitted glyphs. Adjacent SDF quads often overlap, including those
        // for the horizontal stroke 一. Only disjoint quads may share a hidden frame.
        [UnityTest] public IEnumerator PLAY_V114_M02_NativeMenuInkAcrossSaveStates()
        {
            string requested=Environment.GetEnvironmentVariable("V114_RES_THEME");
            string[] themes=string.IsNullOrEmpty(requested)?new[]{GameTheme.DefaultId}.Concat(Styles22i).ToArray():new[]{requested};
            string prior=app.ThemeId11;
            bool reduced=UiKit.ReducedMotion,clean=GameApp.CleanCapture11;
            string stamp=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            string Output(string theme)=>Path.GetFullPath(Path.Combine(Application.dataPath,"..","..","artifacts","cache",
                "v114","menu-ink",theme,Screen.width+"x"+Screen.height,stamp));
            var failures=new List<string>();
            try
            {
                GameApp.CleanCapture11=true;
                Assert.That(app.Session.State,Is.Null);
                foreach(bool saved in new[]{false,true})
                {
                    if(saved)
                    {
                        yield return MenuPress17("NewRun");
                        SeedField117().text="20261110";
                        yield return MenuPress17("StartNew");
                        yield return MenuPress17("Pause");
                        yield return MenuPress17("MainMenu");
                    }
                    foreach(string theme in themes)
                        yield return MeasureMenuInkPage114(theme,saved,Output(theme),failures);
                }
            }
            finally{UiKit.ReducedMotion=reduced;GameApp.CleanCapture11=clean;app.ApplyTheme11(prior);}
            foreach(string theme in themes)Debug.Log("V114_MENU_INK "+Output(theme));
            Assert.That(failures,Is.Empty,string.Join("\n",failures));
        }

        private IEnumerator MeasureMenuInkPage114(string theme, bool saved, string output, List<string> failures)
        {
            app.ApplyTheme11(theme);
            Assert.That(app.ThemeId11,Is.EqualTo(theme));
            UiKit.ReducedMotion=true;
            yield return Art073Settle(.75f);
            var page=new MenuInkPage114{source=IdentityHead20X(),unity=Application.unityVersion,
                theme=theme,state=saved?"saved":"empty",width=Screen.width,height=Screen.height};
            string dir=Path.Combine(output,page.state);
            Directory.CreateDirectory(dir);
            var primary=Button(saved?"ContinueRun":"NewRun").transform.Find("Label").GetComponent<TextMeshProUGUI>();
            primary.ForceMeshUpdate();
            var primaryGlyphs=primary.textInfo.characterInfo.Take(primary.textInfo.characterCount)
                .Where(c=>c.isVisible&&PrintedCharacter24(c.character)).ToList();
            Assert.That(primaryGlyphs,Is.Not.Empty,page.state+" primary action");
            CheckForegroundFont21(primary,primaryGlyphs,theme+" "+page.state,failures,TextRole.PrimaryButton);
            var groups=new List<List<MenuInkGlyph114>>();
            foreach(string id in new[]{"MenuWordmark","MenuPanel","MenuCardBack1","MenuCardBack2","BuildVersion"})
            foreach(var label in FindActive<RectTransform>(id).GetComponentsInChildren<TextMeshProUGUI>(false)
                .Where(t=>t.enabled&&!string.IsNullOrWhiteSpace(t.text)))
            {
                label.ForceMeshUpdate();
                var target=InkTargetFor114(label);
                if(label.isTextTruncated||target.evidence.characters.Count==0)failures.Add(page.state+" empty/truncated "+target.evidence.path);
                foreach(var shape in target.evidence.characters)
                {
                    var ch=label.textInfo.characterInfo.Take(label.textInfo.characterCount).Single(c=>c.index==shape.textIndex);
                    var g=new MenuInkGlyph114 {path=target.evidence.path,text=label.text,character=char.ConvertFromUtf32(shape.unicode),
                        index=shape.textIndex,bounds=shape.inspected,label=label,material=ch.materialReferenceIndex,vertex=ch.vertexIndex,
                        original=label.textInfo.meshInfo[ch.materialReferenceIndex].colors32.Skip(ch.vertexIndex).Take(4).ToArray()};
                    var halo=g.bounds;halo.xMin--;halo.yMin--;halo.xMax++;halo.yMax++;
                    var group=groups.FirstOrDefault(existing=>existing.All(other=>!other.bounds.Overlaps(halo)));
                    if(group==null){group=new List<MenuInkGlyph114>();groups.Add(group);}
                    g.batch=groups.IndexOf(group);group.Add(g);page.glyphs.Add(g);
                }
            }
            // V1.1.8 (D5): the menu's words were cut (no line about a save or a record that is not there), so the count of glyphs says
            // less than the parts that must be read: the word mark, the panel's title and buttons, both cards and the version.
            foreach(string part in new[]{"MenuWordmark/Subtitle","MenuWordmark/MenuRules","MenuPanel/MenuLabel","MenuPanel/NewRun","MenuPanel/MenuHandbook","MenuPanel/MenuSettings","MenuPanel/Quit",
                "MenuCardBack1/Name","MenuCardBack1/ShortText11","MenuCardBack2/Name","MenuCardBack2/ShortText11","BuildVersion/"}.Concat(saved?new[]{"MenuPanel/ContinueRun","MenuPanel/SavedSeed"}:new string[0]))
                Assert.That(page.glyphs.Any(g=>(g.path+"/").Contains("/"+part.TrimEnd('/')+"/")),Is.True,page.state+" reads "+part);
            Assert.That(page.glyphs.Count,Is.GreaterThan(60),"Both physical cards and the actual menu must render");
            Color32[] Capture(string name)
            {
                string file=Path.Combine(dir,name+".png");
                var pixels=GrabTextPixels114(file);
                page.images.Add(name+".png "+ExtraHash07(File.ReadAllBytes(file)));
                return pixels;
            }
            yield return new WaitForEndOfFrame();
            var on=Capture("on");
            foreach(var group in groups)
            {
                var labels=group.Select(g=>g.label).Distinct().ToArray();
                void Show(bool visible)
                {
                    foreach(var g in group)g.Show(visible);
                    foreach(var label in labels)label.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
                }
                Color32[] hidden;
                try
                {
                    Show(false);yield return new WaitForEndOfFrame();
                    hidden=Capture(group[0].batch+"-off");
                }
                finally{Show(true);}
                yield return new WaitForEndOfFrame();
                var restored=Capture(group[0].batch+"-restored");
                foreach(var g in group)
                {
                    for(int y=g.bounds.yMin;y<g.bounds.yMax;y++)
                    for(int x=g.bounds.xMin;x<g.bounds.xMax;x++)
                    {
                        int at=y*page.width+x;
                        if(Difference114(on[at],restored[at])>=22)g.unstable++;
                        if(Difference114(on[at],hidden[at])<22)continue;
                        g.painted++;
                        float contrast=GameApp.Contrast11(on[at],hidden[at]);
                        if(contrast<=g.contrast)continue;
                        g.contrast=contrast;g.strongestPixel=new Vector2Int(x,y);g.ink=on[at];g.paper=hidden[at];
                    }
                    if(g.unstable>0||g.contrast<GameApp.MinContrast11)
                        failures.Add(theme+" "+page.state+" "+g.path+"["+g.index+"] "+g.character+" actual contrast "+g.contrast.ToString("F2")+" unstable="+g.unstable);
                }
                on=restored;
            }
            File.WriteAllText(Path.Combine(dir,"measurements.json"),JsonUtility.ToJson(page,true));
        }

    }
}
