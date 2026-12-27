using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using DiceCraft.Core;
using DiceCraft.Presentation;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DiceCraft.Tests
{
    public sealed partial class GameplayPlayModeTests
    {
        [Serializable] private class SampleCopyProbe114 { public string id, faceValue, faceText; }
        [Serializable] private class CopyCatalogProbe114 { public SampleCopyProbe114[] cards; }
        private static SampleCopyProbe114[] Copies114() =>
            JsonUtility.FromJson<CopyCatalogProbe114>(Resources.Load<TextAsset>("Data/CardText114").text).cards;
        private string Printed114(string id,string fallback) =>
            app.Config.controllers.FirstOrDefault(c => c.id == id)?.faceText ?? fallback;

        private static IEnumerator ShotCard114(string name)
        {
            yield return new WaitForEndOfFrame();
            var image = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "artifacts", "cache", "v114", ReviewFolder114("w4"), Screen.width+"x"+Screen.height));
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, name+".png"), image.EncodeToPNG());
            }
            finally { UnityEngine.Object.Destroy(image); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD01_FourSizesHaveDistinctContentRegions()
        {
            StartRun("11401");
            app.ApplyTheme11(ReviewTheme114);
            var sampleIds = "C02 C09 C29 C41 C45 C47 C54 C56 C64 C100 C115 C137".Split(' ');
            var entries = Copies114().Where(c => sampleIds.Contains(c.id)).ToArray();
            Assert.That(entries.Select(c => c.id), Is.EquivalentTo(sampleIds));
            var faceType = typeof(GameApp).GetNestedType("CardFace13", BindingFlags.NonPublic);
            var draw = typeof(GameApp).GetMethod("DrawCard13", BindingFlags.NonPublic | BindingFlags.Instance);
            var gallery = UiKit.Rect(W14Main, "CardSamples114", 0, 0, 1920, 1080);
            var errors = new System.Collections.Generic.List<string>();
            try
            {
                foreach (var size in new[] { GameApp.CardSize13.Shop, GameApp.CardSize13.Table })
                {
                    var ordinary = Activator.CreateInstance(faceType, true);
                    faceType.GetField("contentId").SetValue(ordinary, "C48");
                    var card = (Button)draw.Invoke(app, new object[] { gallery, "OrdinaryC48", 0f, 0f, 220f, 310f, ordinary, size, null, true });
                    var printed = card.transform.Find("ShortText11").GetComponent<TextMeshProUGUI>().text.Replace("\n", "");
                    Assert.That(printed, Is.EqualTo(app.Config.Controller("C48").faceText), size + " uses the same C48 face as the cover");
                    UiKit.Clear(gallery);
                }
                foreach (GameApp.CardSize13 mode in Enum.GetValues(typeof(GameApp.CardSize13)))
                foreach (bool enchanted in new[]{false,true})
                {
                    UiKit.Clear(gallery);
                    UiKit.Box(gallery, "Backdrop", 0, 0, 1920, 1080, UiKit.Background);
                    UiKit.Text(gallery, "Size", mode + (enchanted ? " · 附魔" : " · 无附魔"), 40, 24, 1000, 64, 28, UiKit.TextColor);
                    float w=mode==GameApp.CardSize13.Tile?100:mode==GameApp.CardSize13.Compact?280:mode==GameApp.CardSize13.Shop?220:210;
                    float h=mode==GameApp.CardSize13.Tile?104:mode==GameApp.CardSize13.Compact?117:mode==GameApp.CardSize13.Shop?348:244;
                    for (int i = 0; i < entries.Length; i++)
                    {
                        var entry=entries[i];
                        var data=Activator.CreateInstance(faceType,true);
                        faceType.GetField("contentId").SetValue(data,entry.id);
                        faceType.GetField("enchantment").SetValue(data,enchanted?"slotless":"none");
                        if (mode==GameApp.CardSize13.Shop) faceType.GetField("price").SetValue(data,5L);
                        if (mode!=GameApp.CardSize13.Shop) faceType.GetField("ordinal").SetValue(data,i+1);
                        var card=(Button)draw.Invoke(app,new object[]{gallery,"Sample_"+entry.id,46+(i%6)*302f,118+(i/6)*430f,w,h,data,mode,null,true});
                        Canvas.ForceUpdateCanvases();
                        var image = card.transform.Find("Icon_"+entry.id) as RectTransform;
                        Assert.That(image,Is.Not.Null,entry.id);
                        if (mode!=GameApp.CardSize13.Shop)
                        {
                            var disc=(RectTransform)card.transform.Find("OrdinalDisc11");
                            var ordinal=card.transform.Find("Ordinal").GetComponent<TextMeshProUGUI>();
                            Assert.That(ordinal.text,Is.EqualTo((i+1).ToString()));
                            float nominal=mode==GameApp.CardSize13.Table?24:20;
                            var visibleDisc=V06ScreenRect(disc);
                            bool small=visibleDisc.width/disc.rect.width<.9999f;
                            Assert.That(disc.rect.height,Is.EqualTo(disc.rect.width));
                            if (!small) Assert.That(disc.rect.width,Is.EqualTo(nominal),mode+"/"+entry.id);
                            else
                            {
                                Assert.That(disc.rect.width,Is.GreaterThan(nominal),mode+"/"+entry.id);
                                var gem=(RectTransform)card.transform.Find("RarityGem13");
                                var cardName=card.transform.Find("Name").GetComponent<TextMeshProUGUI>();
                                if(Art073Overlap(visibleDisc,V06ScreenRect(gem),.5f)||
                                   W11bGlyphRects(cardName).Any(g=>Art073Overlap(visibleDisc,g,.5f)))
                                    errors.Add(mode+"/"+entry.id+" ordinal overlaps the rarity or name");
                            }
                        }
                        var title=card.transform.Find("Name").GetComponent<TextMeshProUGUI>();
                        Assert.That(title.text,Is.EqualTo(app.Config.Controller(entry.id).displayName));
                        if (mode==GameApp.CardSize13.Tile)
                        {
                            Assert.That(card.transform.Find("TileValue114")?.gameObject.activeSelf??false,Is.False,"Static samples should have no strip");
                            continue;
                        }
                        var chip=card.transform.Find("ValueBadge13") as RectTransform;
                        var state=card.transform.Find("State").GetComponent<TextMeshProUGUI>();
                        Assert.That(chip,Is.Not.Null);
                        string expectedValue=entry.faceValue.Split(new[]{" 得分 "},StringSplitOptions.None)[0];
                        Assert.That(state.text,Is.EqualTo(expectedValue));
                        var second=card.transform.Find("State1")?.GetComponent<TextMeshProUGUI>();
                        if(entry.id=="C47")Assert.That(second?.text,Is.EqualTo("得分 ×1.05"));
                        if (W13Overlap(V06ScreenRect(image), V06ScreenRect(chip))) errors.Add(mode+"/"+entry.id+" badge over picture");
                        var body=card.transform.Find("ShortText11")?.GetComponent<TextMeshProUGUI>();
                        if (mode!=GameApp.CardSize13.Compact)
                        {
                            Assert.That(body,Is.Not.Null);
                            Assert.That(body.text.Replace("\n",""),Is.EqualTo(entry.faceText));
                            if (W13Overlap(V06ScreenRect(body.rectTransform),V06ScreenRect(chip))) errors.Add(mode+"/"+entry.id+" badge over text");
                            float min=entry.id=="C47"?64:72;
                            if (image.rect.width<min-.001f)errors.Add(mode+"/"+entry.id+" picture "+image.rect.width+" < "+min);
                        }
                        var order=app.canvas.GetComponentsInChildren<Graphic>(false);
                        foreach(var label in card.GetComponentsInChildren<TextMeshProUGUI>(false))
                            if(!string.IsNullOrWhiteSpace(label.text)) W13GlyphCheck(label,mode+"/"+entry.id,order,errors);
                    }
                    yield return ShotCard114(mode+(enchanted?"-enchanted":"-plain"));
                }
                Assert.That(errors,Is.Empty,string.Join("\n",errors));
            }
            finally { UnityEngine.Object.Destroy(gallery.gameObject); }
        }

        // CARD01 includes the four shapes. This smaller six-style matrix isolates the 720p
        // full-shop C11 failure and both real double-value cards against their actual painted paper.
        [UnityTest]
        public IEnumerator PLAY_V114_CARD07_ValueBadgesStayOnPaintedPaper()
        {
            string prior = app.ThemeId11, head = IdentityHead20X();
            bool reduced = UiKit.ReducedMotion;
            var errors = new System.Collections.Generic.List<string>();
            var type = typeof(GameApp).GetNestedType("CardFace13", BindingFlags.NonPublic);
            var draw = typeof(GameApp).GetMethod("DrawCard13", BindingFlags.NonPublic | BindingFlags.Instance);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "artifacts/cache/v114/value-badge-ink",
                head, Screen.width+"x"+Screen.height, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")));
            Directory.CreateDirectory(dir);
            StartRun("11407");
            var sheet = UiKit.Rect(app.canvas.transform, "BadgeReview114", 0, 0, 1920, 1080);
            try
            {
                UiKit.ReducedMotion = true;
                foreach (var theme in ThemeRegistry.All)
                {
                    app.ApplyTheme11(theme.Id);
                    var labels = new System.Collections.Generic.List<Transform>();
                    var buttons = new System.Collections.Generic.List<Button>();
                    var clicks = new System.Collections.Generic.Dictionary<string,int>();
                    var report = new System.Collections.Generic.List<string> {head+" | Unity "+Application.unityVersion};
                    int start = errors.Count;
                    try
                    {
                        UiKit.Box(sheet, "Paper", 0, 0, 1920, 1080, UiKit.Panel);
                        int col = 0;
                        foreach (string id in new[]{"C11","C47","C151"})
                        {
                            int row = 0;
                            foreach (var mode in new[]{GameApp.CardSize13.Shop, GameApp.CardSize13.Table, GameApp.CardSize13.Compact})
                            {
                                var face = Activator.CreateInstance(type, true);
                                type.GetField("contentId").SetValue(face, id);
                                string name = "BadgeReview"+mode+id;
                                float w = mode==GameApp.CardSize13.Shop?220:mode==GameApp.CardSize13.Table?210:280;
                                float h = mode==GameApp.CardSize13.Shop?348:mode==GameApp.CardSize13.Table?244:117;
                                clicks.Add(name, 0);
                                var card = (Button)draw.Invoke(app, new object[]{sheet,name,140+col*500,50+row*365,w,h,face,mode,(Action)(()=>clicks[name]++),true});
                                buttons.Add(card);
                                var expected = app.Config.Controller(id).faceValue.Replace(" 得分 ", "\n得分 ").Split('\n');
                                for (int i=0; i<expected.Length; ++i)
                                {
                                    string suffix = i==0?"":i.ToString();
                                    var label = card.transform.Find("State"+suffix).GetComponent<TextMeshProUGUI>();
                                    Assert.That(label.text, Is.EqualTo(expected[i]), name);
                                    var surface = card.transform.Find("ValueBadge13"+suffix).GetComponent<Image>();
                                    Assert.That(surface.sprite, Is.SameAs(UiKit.Template("ui_chip_label")), name);
                                    labels.Add(label.transform);
                                }
                                row++;
                            }
                            col++;
                        }
                        Assert.That(labels.Count,Is.EqualTo(15),theme.Id);
                        // Newly created Graphics have no native draw depth before their first canvas submission.
                        // Render the whole gallery first, then raycast and click the same visible button instances.
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        yield return new WaitForEndOfFrame();
                        Assert.That(buttons.Count,Is.EqualTo(9),theme.Id);
                        foreach(var button in buttons)
                        {
                            var image=button.GetComponent<Image>();
                            var box=V06ScreenRect((RectTransform)button.transform);
                            report.Add(button.name+" center="+box.center+" canvas="+image.canvas.name+
                                " depth="+image.depth+" culled="+image.canvasRenderer.cull+" raycast="+image.raycastTarget);
                            Assert.That(image.canvas.rootCanvas,Is.SameAs(app.canvas.rootCanvas),button.name);
                            Assert.That(image.depth,Is.GreaterThanOrEqualTo(0),button.name+" never reached the real frame");
                            Art071PointerClick(button.name,box.center);
                            Assert.That(clicks[button.name],Is.EqualTo(1),button.name);
                        }
                        var prefix = Path.Combine(dir,theme.Id);
                        yield return Frame24(theme.Id+" card-values",prefix+"-on.png",labels.ToArray(),report,errors,
                            hiddenPath:prefix+"-hidden.png");
                        yield return new WaitForEndOfFrame();
                        GrabTextPixels114(prefix+"-restored.png");
                    }
                    finally
                    {
                        File.WriteAllLines(Path.Combine(dir,theme.Id+".txt"),report.Concat(errors.Skip(start)));
                        // Release the per-theme cards and their pool; keep the display root alive across frames.
                        UiKit.Release(sheet);
                    }
                }
            }
            finally
            {
                sheet.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(sheet.gameObject);
                UiKit.ReducedMotion=reduced;
                app.ApplyTheme11(prior);
            }
            Assert.That(errors,Is.Empty,string.Join("\n",errors));
        }

        [UnityTest]
        // v1.1.5 (TEST_CHANGES T-022): 153 cards with C159-C161; the per-card checks are unchanged.
        public IEnumerator PLAY_V115_CARD02_All153FacesUseConfiguredValuesAndText()
        {
            StartRun("11402");
            var copies = Copies114().ToDictionary(c => c.id);
            Assert.That(copies.Keys, Is.EquivalentTo(app.Config.controllers.Select(c => c.id)));
            Assert.That(copies.Count, Is.EqualTo(153));
            var faceType = typeof(GameApp).GetNestedType("CardFace13", BindingFlags.NonPublic);
            var draw = typeof(GameApp).GetMethod("DrawCard13", BindingFlags.NonPublic | BindingFlags.Instance);
            var view = UiKit.Rect(app.canvas.transform, "FaceContract114", 0, 0, 300, 360);
            try
            {
                foreach (var definition in app.Config.controllers)
                {
                    var copy = copies[definition.id];
                    Assert.That(copy.faceText, Is.EqualTo(definition.faceText), definition.id);
                    Assert.That(copy.faceValue, Is.EqualTo(definition.faceValue), definition.id);
                    foreach (var mode in new[] { GameApp.CardSize13.Table, GameApp.CardSize13.Shop, GameApp.CardSize13.Compact })
                    {
                        UiKit.Clear(view);
                        var face = Activator.CreateInstance(faceType, true);
                        faceType.GetField("contentId").SetValue(face, definition.id);
                        float width = mode == GameApp.CardSize13.Compact ? 280 : mode == GameApp.CardSize13.Shop ? 220 : 210;
                        float height = mode == GameApp.CardSize13.Compact ? 117 : mode == GameApp.CardSize13.Shop ? 348 : 244;
                        var card = (Button)draw.Invoke(app, new object[]{view, "Card_" + definition.id, 0f, 0f, width, height, face, mode, null, true});
                        string badge = card.transform.Find("State").GetComponent<TextMeshProUGUI>().text;
                        var second = card.transform.Find("State1");
                        if (second != null) badge += " " + second.GetComponent<TextMeshProUGUI>().text;
                        Assert.That(badge, Is.EqualTo(definition.faceValue), definition.id + "/" + mode);
                        var body = card.transform.Find("ShortText11");
                        if (mode != GameApp.CardSize13.Compact || body != null && body.gameObject.activeSelf)
                            Assert.That(body.GetComponent<TextMeshProUGUI>().text.Replace("\n",""), Is.EqualTo(definition.faceText), definition.id);
                    }
                    yield return null;
                }
            }
            finally { UnityEngine.Object.Destroy(view.gameObject); }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD_LongMimicNameFitsTheOwnedTileAtFullInkHeight([ValueSource(nameof(MaterialThemes114))] string theme)
        {
            var state = ShopBoundaryFixture();
            Equip09(state, "C41", "C155");
            yield return LoadBoundaryFixture(state); ResumeBoundaryFixture();
            yield return CapturePrintedMimic114(theme, "shop", "Build14", "C155", 5);
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD_LongMimicNameFitsTheResultTileAtFullInkHeight([ValueSource(nameof(MaterialThemes114))] string theme)
        {
            StartRun("20261122");
            Assert.That(app.UnlockDebug("XD is god"));
            Assert.That(app.EnterDebugWorkspace());
            Click("CloseDialog");
            yield return TerminalFixture15("win");
            if (HasActive("SkipResultReveal")) Click("SkipResultReveal");
            yield return CapturePrintedMimic114(theme, "result", "EndBuild", "C45", 4);
        }

        private IEnumerator CapturePrintedMimic114(string theme, string view, string build, string target, int characters)
        {
            string priorTheme = app.ThemeId11, state = ExtraStateHash07(), save = ExtraFileHash07(app.SaveLocation);
            string preference = PlayerPrefs.GetString(ThemeRegistry.PreferenceKey, "");
            bool hadPreference = PlayerPrefs.HasKey(ThemeRegistry.PreferenceKey);
            var sequence = app.Session.ActionSequence;
            var cards = app.Session.State.controllers;
            int i = cards.FindIndex(c => c.definitionId == "C41");
            Assert.That(i, Is.InRange(0, cards.Count - 2));
            Assert.That(cards[i+1].definitionId, Is.EqualTo(target));
            string instance = cards[i].instanceId, adjacent = cards[i+1].instanceId;
            string head = ReviewHead114(), resolution = Screen.width+"x"+Screen.height;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "../..", "artifacts/cache/v114"));
            string folder = Path.Combine(root, "mimic-tile", head, resolution, theme, view,
                DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
            Directory.CreateDirectory(folder);
            string file = view+"-long-mimic.png";
            TestContext.Out.WriteLine("Mimic tile native evidence: "+folder);
            try
            {
                app.ApplyTheme11(theme);
                yield return W11Settle();
                Assert.That(app.ThemeId11, Is.EqualTo(theme));
                var tile = (RectTransform)Button("Controller_"+instance).transform;
                Assert.That(tile.IsChildOf(FindActive<RectTransform>(build)), Is.True);
                yield return new WaitForEndOfFrame();
                var screen = ScreenCapture.CaptureScreenshotAsTexture();
                byte[] png;
                try { png = screen.EncodeToPNG(); }
                finally { UnityEngine.Object.Destroy(screen); }
                File.WriteAllBytes(Path.Combine(folder, file), png);
                if (theme == GameTheme.DefaultId)
                {
                    string legacy = Path.Combine(root, "w4", resolution);
                    Directory.CreateDirectory(legacy);
                    File.WriteAllBytes(Path.Combine(legacy, file), png);
                }
                using (var report = File.CreateText(Path.Combine(folder, "geometry.txt")))
                {
                    report.WriteLine(head+" "+Application.unityVersion+" "+resolution+" "+theme+" "+view);
                    report.WriteLine("runtime="+typeof(GameApp).Module.ModuleVersionId+" tests="+GetType().Module.ModuleVersionId+
                        " core="+typeof(GameSession).Module.ModuleVersionId+" png="+ExtraHash07(png));
                    report.WriteLine("source=C41/"+instance+" target="+target+"/"+adjacent+" state="+state+" save="+save);
                    var ring = tile.Find("RarityFrame13").GetComponent<Image>();
                    var face = (Image)tile.GetComponent<Button>().targetGraphic;
                    var skin = ThemeRegistry.Find(theme);
                    // V1.1.8 (E1): a small card has no ring over its picture. The window is a plate tinted with the rarity (22 %), whose
                    // full colour runs along its top; the gem has the same colour.
                    var gem = tile.Find("RarityGem13").GetComponent<Image>(); var line = tile.Find("RarityLine118").GetComponent<Image>();
                    var expectedFace = skin.IsDefault ? UiKit.Template("ui_card_controller_compact") : skin.Template("ui_card_controller_compact");
                    Assert.That(expectedFace, Is.Not.Null, theme);
                    Assert.That(ring.sprite, Is.Null, theme);
                    Assert.That((ring.color.r, ring.color.g, ring.color.b), Is.EqualTo((gem.color.r, gem.color.g, gem.color.b)), theme);
                    Assert.That(ring.color.a, Is.EqualTo(.22f).Within(.001f), theme); Assert.That(line.color, Is.EqualTo(gem.color), theme);
                    Assert.That(face.sprite, Is.SameAs(expectedFace), theme);
                    report.WriteLine("plate="+ring.rectTransform.rect.ToString("F3")+" rarity line="+line.rectTransform.rect.ToString("F3")+
                        " face slice="+face.sprite.border.ToString("F3")+" face-local paper="+W11bInnerRect(face,false,true).ToString("F3")+
                        " screen tile="+ExtraBounds07(tile).ToString("F3"));
                    CheckPrintedMimicTile114(tile, target, characters, report);
                }
#if UNITY_EDITOR
                var motion = tile.GetComponent<Art07ButtonMotion>();
                bool wasHeld = motion != null && motion.HoldRenderedPoseForInk;
                try
                {
                    if (motion != null) motion.HoldRenderedPoseForInk = true;
                    var labels = new[]{tile.Find("Name").GetComponent<TextMeshProUGUI>(),tile.Find("State").GetComponent<TextMeshProUGUI>()};
                    var ink = new ResolutionFrame114 { page = view+"-mimic", width = Screen.width, height = Screen.height };
                    yield return IsolateText114(labels, tile, ink, folder);
                    File.WriteAllText(Path.Combine(folder, "ink.json"), JsonUtility.ToJson(ink, true));
                    Assert.That(ink.glyphs.Count, Is.EqualTo(labels.Length), "Both the card name and copied name must print.");
                    Assert.That(ink.issues, Is.Empty, string.Join("\n", ink.issues));
                    foreach (var label in ink.textAttribution)
                        Assert.That(label.characters.All(c=>c.inkPixels>0), Is.True, label.path+" has a missing character");
                }
                finally { if (motion != null) motion.HoldRenderedPoseForInk = wasHeld; }
#endif
            }
            finally
            {
                app.ApplyTheme11(priorTheme);
                string stateAfter = ExtraStateHash07(), saveAfter = ExtraFileHash07(app.SaveLocation);
                bool preferenceUnchanged = PlayerPrefs.HasKey(ThemeRegistry.PreferenceKey) == hadPreference &&
                    PlayerPrefs.GetString(ThemeRegistry.PreferenceKey, "") == preference;
                if (!preferenceUnchanged)
                {
                    if (hadPreference) PlayerPrefs.SetString(ThemeRegistry.PreferenceKey, preference);
                    else PlayerPrefs.DeleteKey(ThemeRegistry.PreferenceKey);
                    PlayerPrefs.Save();
                }
                File.AppendAllText(Path.Combine(folder, "geometry.txt"), "restored theme="+app.ThemeId11+
                    " stored preference unchanged="+preferenceUnchanged+" state="+stateAfter+" save="+saveAfter+
                    " command sequence="+sequence+"/"+app.Session.ActionSequence+Environment.NewLine);
                Assert.That(app.ThemeId11, Is.EqualTo(priorTheme));
                Assert.That(preferenceUnchanged, Is.True, theme+" changed the stored theme choice");
                Assert.That(stateAfter, Is.EqualTo(state), theme+" changed the player's run");
                Assert.That(saveAfter, Is.EqualTo(save), theme+" changed the saved bytes");
                Assert.That(app.Session.ActionSequence, Is.EqualTo(sequence), theme+" issued a command");
            }
        }

        private void CheckPrintedMimicTile114(RectTransform tile, string target, int characters, TextWriter report)
        {
            var ring = (RectTransform)tile.Find("RarityFrame13");
            var strip = (RectTransform)tile.Find("TileValue114");
            var disc = (RectTransform)tile.Find("OrdinalDisc11");
            var band = CardLocalRect07(tile, strip);
            var name = tile.Find("Name").GetComponent<TextMeshProUGUI>();
            var nameInk = CardGlyphCheck07(tile, name, app.Config.Controller("C41").displayName, tile.rect.height);
            var value = tile.Find("State").GetComponent<TextMeshProUGUI>();
            value.ForceMeshUpdate();
            report.WriteLine("ring="+CardLocalRect07(tile, ring).ToString("F3")+" strip="+band.ToString("F3")+
                " ordinal="+CardLocalRect07(tile, disc).ToString("F3")+" name ink="+nameInk.ink.ToString("F3"));
            report.WriteLine(value.text+" font="+value.font.name+" size="+value.fontSize+
                " horizontal="+value.characterHorizontalScale+" tracking="+value.characterSpacing);
            var glyphs = value.textInfo.characterInfo.Take(value.textInfo.characterCount).ToArray();
            foreach (var glyph in glyphs)
            {
                var low = strip.InverseTransformPoint(value.transform.TransformPoint(glyph.bottomLeft));
                var high = strip.InverseTransformPoint(value.transform.TransformPoint(glyph.topRight));
                report.WriteLine("  "+glyph.character+" strip-local "+low.ToString("F3")+" to "+high.ToString("F3"));
            }
            Assert.That(strip.rect.width, Is.EqualTo(ring.rect.width).Within(.01f));
            Assert.That(strip.rect.height, Is.EqualTo(22).Within(.01f));
            // A swaying card rotates each painted child about the card centre. The two
            // bottom corners must still coincide in the painted frame's own coordinates.
            var worldCorners = new Vector3[4];
            strip.GetWorldCorners(worldCorners);
            var leftFoot = ring.InverseTransformPoint(worldCorners[0]);
            var rightFoot = ring.InverseTransformPoint(worldCorners[3]);
            report.WriteLine("strip bottom in ring space: "+leftFoot.ToString("F3")+" to "+rightFoot.ToString("F3"));
            Assert.That(leftFoot.x, Is.EqualTo(ring.rect.xMin).Within(.01f));
            Assert.That(rightFoot.x, Is.EqualTo(ring.rect.xMax).Within(.01f));
            Assert.That(leftFoot.y, Is.EqualTo(ring.rect.yMin).Within(.01f));
            Assert.That(rightFoot.y, Is.EqualTo(ring.rect.yMin).Within(.01f));
            Assert.That(CardOverlap07(band, CardLocalRect07(tile, disc)), Is.False);
            Assert.That(nameInk.errors, Is.Empty, "Owned C41 name");
            Assert.That(CardOverlap07(band, nameInk.ink), Is.False);
            Assert.That(value.text, Is.EqualTo(app.Config.Controller(target).displayName));
            Assert.That(value.fontSize, Is.GreaterThanOrEqualTo(19.5f));
            Assert.That(value.rectTransform.localScale.y, Is.EqualTo(1));
            Assert.That(value.characterHorizontalScale, Is.InRange(.82f, 1f));
            Assert.That(value.characterSpacing, Is.InRange(-6f, 0f));
            Assert.That(glyphs.Length, Is.EqualTo(characters));
            var bounds = ExtraBounds07(strip);
            foreach (var glyph in glyphs)
            {
                Assert.That(glyph.isVisible, Is.True);
                var localLow = strip.InverseTransformPoint(value.transform.TransformPoint(glyph.bottomLeft));
                var localHigh = strip.InverseTransformPoint(value.transform.TransformPoint(glyph.topRight));
                Assert.That(localLow.x, Is.GreaterThanOrEqualTo(strip.rect.xMin-.1f));
                Assert.That(localHigh.x, Is.LessThanOrEqualTo(strip.rect.xMax+.1f));
                Assert.That(localLow.y, Is.GreaterThanOrEqualTo(strip.rect.yMin-.1f));
                Assert.That(localHigh.y, Is.LessThanOrEqualTo(strip.rect.yMax+.1f));
                var left = RectTransformUtility.WorldToScreenPoint(null, value.rectTransform.TransformPoint(glyph.bottomLeft));
                var right = RectTransformUtility.WorldToScreenPoint(null, value.rectTransform.TransformPoint(glyph.topRight));
                Assert.That(left.x, Is.GreaterThanOrEqualTo(bounds.xMin-.1f));
                Assert.That(right.x, Is.LessThanOrEqualTo(bounds.xMax+.1f));
            }
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD_HoverReasonRemainsSpecificNextToRandomCard()
        {
            app.ApplyTheme11(ReviewTheme114);
            var scene = FxScene07(s => FxControllers07(s, "C02", "C53", "C115"));
            var red = app.Session.PreviewScoreRange();
            Assert.That(red.isRandom, Is.True);
            var first = scene.controllers[0];
            bool hits = red.minimum.triggeredSourceIds.Contains(first.instanceId);
            var cards = new[]{first, scene.controllers[2]};
            foreach (var item in cards)
            {
                var hover = Button("Controller_" + item.instanceId).GetComponent<Art07HoverTip>();
                hover.show();
                string reason = InformationText07("ThisHand114");
                if (item == first) Assert.That(reason, Is.EqualTo(hits ? "预计生效" : "不会生效，这次提交里有红骰"));
                else Assert.That(reason, Does.Contain("关卡结算"));
                hover.hide();
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD_C45_PostScoreKeepsMimicTargetAndRepaintsOwnerColour()
        {
            app.ApplyTheme11(ReviewTheme114);
            var scene = FxScene07(s => { FxControllers07(s, "C41", "C45"); s.effectRngState = 1; });
            var mimic = scene.controllers[0];
            var owner = scene.controllers[1];
            var source = FindActive<RectTransform>("Controller_" + mimic.instanceId);
            string target = source.Find("State").GetComponent<TextMeshProUGUI>().text;
            Assert.That(target, Is.EqualTo("→" + app.Config.Controller("C45").displayName));
            var result = app.Send(new SessionCommand { kind = CommandKind.Submit });
            Assert.That(result.accepted, Is.True, result.error);
            Assert.That(app.Session.State.controllers.Single(c => c.instanceId == owner.instanceId).state.activeColor, Is.EqualTo("red"));
            yield return WaitFxPhase07(PresentationPhase.PostScore);
            source = FindActive<RectTransform>("Controller_" + mimic.instanceId);
            var owned = FindActive<RectTransform>("Controller_" + owner.instanceId);
            Assert.That(source.Find("State").GetComponent<TextMeshProUGUI>().text, Is.EqualTo(target));
            Assert.That(owned.Find("State").GetComponent<TextMeshProUGUI>().text, Is.EqualTo("当前 红"));
            Assert.That(owned.Find("ValueBadge13").GetComponent<Image>().color, Is.EqualTo(UiKit.Red));
            app.SkipVisual();
        }

        [UnityTest]
        public IEnumerator PLAY_V114_CARD03_ShopAndHoverUseTheOwnedGrowthInstance()
        {
            var state=W14ShopFixture(false);
            state.controllers.Clear();
            var first=BoundaryController(state,"C56","slotless");
            var second=BoundaryController(state,"C56");
            first.state.growth=40;
            second.state.growth=120;
            state.controllers.Add(first);
            state.controllers.Add(second);
            yield return W14Load(state);
            app.ApplyTheme11(ReviewTheme114);
            yield return W11Settle();
            foreach(var c in new[]{first,second})
            {
                var card=Button("Controller_"+c.instanceId);
                string amount=c==first?"+1.4":"+2.2";
                var badge=card.transform.Find("State").GetComponent<TextMeshProUGUI>();
                Assert.That(badge.text,Is.EqualTo(amount));
                badge.ForceMeshUpdate();
                Assert.That(badge.textInfo.characterCount,Is.GreaterThan(0));
                var tip=card.GetComponent<Art07HoverTip>();
                tip.show();
                var panel=FindActive<RectTransform>("ContentTooltip");
                Assert.That(panel.Find("State").GetComponent<TextMeshProUGUI>().text,Is.EqualTo("加成 "+amount));
                Assert.That(panel.Find("Growth114").GetComponent<TextMeshProUGUI>().text,Is.EqualTo(c==first?"已成长 +0.4":"已成长 +1.2"));
                if(c==first) yield return ShotCard114("shop-growth-hover");
                tip.hide();
            }
            Click("Controller_"+first.instanceId);
            var detail=FindActive<RectTransform>("DetailCard");
            Assert.That(detail.Find("State").GetComponent<TextMeshProUGUI>().text,Is.EqualTo("加成 +1.4"));
            Assert.That(detail.Find("EnchantFrame/Badge"),Is.Not.Null);
            Assert.That(InformationText07("CurrentBody"),Does.Contain("已成长 +0.4"));
            yield return ShotCard114("shop-growth-detail");
        }
    }
}
