using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace DiceCraft.Presentation.Tests
{
    /// <summary>
    /// Import contracts for the six themes' content illustrations, emblems and compact icons.
    /// </summary>
    public sealed class W22iArtImportTests
    {
        private static readonly string[] Styles={"swiss","sancai","comic","deco","glass"};
        /// <summary>p1.1.1 content ids (150 cards, 13 items, 11 services, 11 face upgrades); 184 until V1.1.1 W9a installed W8.</summary>
        private const int Content=187; // p1.1.5: C159, C160, C161 in (was 184 in p1.1.3/p1.1.4; v115 TEST_CHANGES T-045)
        private static readonly string[] Families={"seal","constraint","multiplier","cards","economy","target","final"};
        /// <summary>A Swiss trial illustration (W12) whose .meta the trial committed: the reference for every other picture.</summary>
        private const string Reference="Assets/Resources/Themes/swiss/Art/illustration_C08.png";
        private const string DefaultEmblems="Assets/Art/Art11/Emblems";
        private const string Icons="Assets/Art/Art11/Icons";

        private static string[] Pngs(string folder)=>Directory.GetFiles(folder,"*.png").Select(p=>p.Replace('\\','/')).OrderBy(p=>p,System.StringComparer.Ordinal).ToArray();

        private static void AssertArtImport(string asset,TextureImporter reference)
        {
            var importer=(TextureImporter)AssetImporter.GetAtPath(asset);Assert.That(importer,Is.Not.Null,asset);
            Assert.That(importer.textureType,Is.EqualTo(reference.textureType),asset);
            Assert.That(importer.spriteImportMode,Is.EqualTo(reference.spriteImportMode),asset);
            Assert.That(importer.spritePixelsPerUnit,Is.EqualTo(reference.spritePixelsPerUnit),asset);
            Assert.That(importer.spriteBorder,Is.EqualTo(reference.spriteBorder),asset);
            Assert.That(importer.maxTextureSize,Is.EqualTo(reference.maxTextureSize),asset);
            Assert.That(importer.textureCompression,Is.EqualTo(reference.textureCompression),asset);
            bool filtered=reference.mipmapEnabled||Path.GetFileName(asset)=="emblem_target.png";
            Assert.That(importer.mipmapEnabled,Is.EqualTo(filtered),asset);
            Assert.That(importer.sRGBTexture,Is.EqualTo(reference.sRGBTexture),asset);
            Assert.That(importer.alphaIsTransparency,Is.EqualTo(reference.alphaIsTransparency),asset);
            Assert.That(importer.filterMode,Is.EqualTo(filtered?FilterMode.Trilinear:FilterMode.Bilinear),asset);
            Assert.That(importer.wrapMode,Is.EqualTo(reference.wrapMode),asset);
            Assert.That(importer.npotScale,Is.EqualTo(reference.npotScale),asset);
            Assert.That(importer.isReadable,Is.EqualTo(reference.isReadable),asset);
            var standalone=importer.GetPlatformTextureSettings("Standalone");
            Assert.That(standalone.overridden,Is.EqualTo(reference.GetPlatformTextureSettings("Standalone").overridden),asset+": the Standalone override as the reference");
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(asset);Assert.That(texture,Is.Not.Null,asset);
            Assert.That(Mathf.Max(texture.width,texture.height),Is.LessThanOrEqualTo(reference.maxTextureSize),asset);
            int mipCount=filtered?1+Mathf.FloorToInt(Mathf.Log(Mathf.Max(texture.width,texture.height),2)):1;
            Assert.That(texture.mipmapCount,Is.EqualTo(mipCount),asset);
            // A compressed mip chain needs valid block dimensions at each level, including non-square artwork.
            bool blocks=true;
            for(int level=0;level<texture.mipmapCount;level++)
            {
                int width=Mathf.Max(1,texture.width>>level),height=Mathf.Max(1,texture.height>>level);
                if((width>4&&width%4!=0)||(height>4&&height%4!=0))blocks=false;
            }
            if(blocks)Assert.That(GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat),Is.True,asset+": "+texture.graphicsFormat);
            else
            {
                Assert.That(texture.graphicsFormat,Is.EqualTo(GraphicsFormat.R8G8B8A8_SRGB),asset+": "+texture.width+"x"+texture.height+" mip chain");
                uncompressed.Add(asset.Substring(asset.LastIndexOf('/')+1)+" "+texture.width+"x"+texture.height);
            }
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(asset),Is.Not.Null,asset+": a sprite");
        }
        private static readonly System.Collections.Generic.List<string> uncompressed=new System.Collections.Generic.List<string>();

        [Test] public void W22i_EveryInstalledPictureIsImportedLikeTheSwissTrialImages()
        {
            var reference=(TextureImporter)AssetImporter.GetAtPath(Reference);Assert.That(reference,Is.Not.Null,Reference);
            // The reference is the theme Art rule's own result (the trial .meta was written by V11ThemeImport).
            Assert.That(reference.textureType,Is.EqualTo(TextureImporterType.Sprite));Assert.That(reference.spritePixelsPerUnit,Is.EqualTo(100));
            Assert.That(reference.maxTextureSize,Is.EqualTo(512));Assert.That(reference.textureCompression,Is.EqualTo(TextureImporterCompression.CompressedHQ));
            Assert.That(reference.mipmapEnabled,Is.True);Assert.That(reference.wrapMode,Is.EqualTo(TextureWrapMode.Clamp));Assert.That(reference.filterMode,Is.EqualTo(FilterMode.Trilinear));
            Assert.That(reference.GetPlatformTextureSettings("Standalone").overridden,Is.False);
            var emblem=(TextureImporter)AssetImporter.GetAtPath(DefaultEmblems+"/emblem_seal.png");
            Assert.That(emblem,Is.Not.Null);
            Assert.That(emblem.maxTextureSize,Is.EqualTo(1024));Assert.That(emblem.mipmapEnabled,Is.False);
            Assert.That(emblem.filterMode,Is.EqualTo(FilterMode.Bilinear));
            Assert.That(emblem.textureCompression,Is.EqualTo(TextureImporterCompression.CompressedHQ));
            int checkedFiles=0;uncompressed.Clear();
            foreach(string style in Styles)
            {
                var pngs=Pngs("Assets/Resources/Themes/"+style+"/Art");
                var lootNames=Enumerable.Range(1,6).Select(n=>"illustration_L"+n).ToArray();
                var pictures=pngs.Select(Path.GetFileNameWithoutExtension).Where(n=>n.StartsWith("illustration_")).ToArray();
                Assert.That(pictures.Where(n=>n.StartsWith("illustration_L")), Is.EquivalentTo(lootNames), style+": six reward categories");
                var cards=pictures.Except(lootNames).ToArray();
                Assert.That(cards.Length,Is.EqualTo(Content),style+": card illustrations");
                Assert.That(cards,Is.EquivalentTo(Pngs(Icons+"/"+style).Select(p=>"illustration_"+Path.GetFileNameWithoutExtension(p).Substring("icon_".Length))),style+": every card icon has a matching card illustration");
                Assert.That(pngs.Where(p=>Path.GetFileName(p).StartsWith("emblem_")).Select(Path.GetFileNameWithoutExtension),
                    Is.EquivalentTo(Families.Select(f=>"emblem_"+f)),style+": emblems");
                Assert.That(pngs.Length,Is.EqualTo(Content+7+6),style+": nothing else");
                foreach(string asset in pngs){AssertArtImport(asset,Path.GetFileName(asset).StartsWith("illustration_")?reference:emblem);checkedFiles++;}
            }
            var emblems=Pngs(DefaultEmblems);
            Assert.That(emblems.Select(Path.GetFileNameWithoutExtension),Is.EquivalentTo(Families.Select(f=>"emblem_"+f)),"the default style's emblems");
            foreach(string asset in emblems){AssertArtImport(asset,emblem);checkedFiles++;}
            Assert.That(checkedFiles,Is.EqualTo(5*(Content+7+6)+7));
            TestContext.WriteLine("W22i: RGBA32 fallback after scaling: "+uncompressed.Count+": "+string.Join(", ",uncompressed));
        }

        /// <summary>p1.1.6 (RULES_DELTA v116 4-a; v116 TEST_CHANGES W8A-04): the default style draws seven rewards (L7 since W8a);
        /// the five other styles draw six until their L7 pictures come after CP1.</summary>
        private const int DefaultLoot=7,StyleLoot=6;

        [Test] public void V114_DefaultContentUsesTheSameSamplingAtEveryResolution()
        {
            var cards=Pngs("Assets/Art/Art071/Illustrations");
            var loot=Pngs("Assets/Art/Art11/Loot");
            Assert.That(cards.Length,Is.EqualTo(Content));
            Assert.That(loot.Length,Is.EqualTo(DefaultLoot));
            // V1.1.6 W8a: the won page's endless-entry picture is sampled like the default illustrations.
            var endless=Pngs("Assets/Art/Art11/Endless");
            Assert.That(endless.Select(Path.GetFileName),Is.EqualTo(new[]{"illustration_endless.png"}));
            foreach(string asset in cards.Concat(loot).Concat(endless))
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(asset);
                Assert.That(importer,Is.Not.Null,asset);
                Assert.That(importer.maxTextureSize,Is.EqualTo(512),asset);
                Assert.That(importer.mipmapEnabled,Is.True,asset);
                Assert.That(importer.filterMode,Is.EqualTo(FilterMode.Trilinear),asset);
                var sprite=AssetDatabase.LoadAssetAtPath<Sprite>(asset);
                Assert.That(sprite,Is.Not.Null,asset);
                var texture=sprite.texture;
                Assert.That(Mathf.Max(texture.width,texture.height),Is.LessThanOrEqualTo(512),asset);
                Assert.That(texture.mipmapCount,Is.GreaterThan(1),asset);
            }
        }

        [Test] public void V114_MeasureAllSixIllustrationSets()
        {
            foreach(string style in new[]{"default"}.Concat(Styles))
            {
                var pictures=style=="default"
                    ? Pngs("Assets/Art/Art071/Illustrations").Concat(Pngs("Assets/Art/Art11/Loot")).ToArray()
                    : Pngs("Assets/Resources/Themes/"+style+"/Art").Where(p=>Path.GetFileName(p).StartsWith("illustration_")).ToArray();
                Assert.That(pictures.Length,Is.EqualTo(Content+(style=="default"?DefaultLoot:StyleLoot)),style);
                long bytes=0,runtime=0;int compressed=0;
                foreach(string asset in pictures)
                {
                    var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
                    Assert.That(texture,Is.Not.Null,asset);
                    if(GraphicsFormatUtility.IsCompressedFormat(texture.graphicsFormat))compressed++;
                    for(int level=0;level<texture.mipmapCount;level++)
                        bytes+=GraphicsFormatUtility.ComputeMipmapSize(Mathf.Max(1,texture.width>>level),Mathf.Max(1,texture.height>>level),texture.graphicsFormat);
                    runtime+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture);
                }
                TestContext.WriteLine($"CONTENT114 theme={style} textures={pictures.Length} blockCompressed={compressed} textureDataBytes={bytes} editorObjectBytes={runtime}");
            }
        }

        [Test] public void W22i_EveryStyleHasItsBakedCompactIcons()
        {
            var reference=(TextureImporter)AssetImporter.GetAtPath(Icons+"/default/icon_C01.png");Assert.That(reference,Is.Not.Null);
            Assert.That(reference.mipmapEnabled,Is.True);Assert.That(reference.filterMode,Is.EqualTo(FilterMode.Trilinear));
            foreach(string style in new[]{"default"}.Concat(Styles))
            {
                var pngs=Pngs(Icons+"/"+style);
                Assert.That(pngs.Length,Is.EqualTo(Content),style+": one icon per content id");
                foreach(string asset in pngs)
                {
                    var importer=(TextureImporter)AssetImporter.GetAtPath(asset);Assert.That(importer,Is.Not.Null,asset);
                    Assert.That(importer.textureType,Is.EqualTo(reference.textureType),asset);Assert.That(importer.spriteImportMode,Is.EqualTo(reference.spriteImportMode),asset);
                    Assert.That(importer.mipmapEnabled,Is.EqualTo(reference.mipmapEnabled),asset);Assert.That(importer.filterMode,Is.EqualTo(reference.filterMode),asset);
                    Assert.That(importer.wrapMode,Is.EqualTo(reference.wrapMode),asset);Assert.That(importer.textureCompression,Is.EqualTo(reference.textureCompression),asset);
                    Assert.That(importer.maxTextureSize,Is.EqualTo(reference.maxTextureSize),asset);Assert.That(importer.isReadable,Is.EqualTo(reference.isReadable),asset);
                    Assert.That(importer.sRGBTexture,Is.EqualTo(reference.sRGBTexture),asset);Assert.That(importer.alphaIsTransparency,Is.EqualTo(reference.alphaIsTransparency),asset);
                }
            }
        }
    }
}
