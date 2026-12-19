using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace DiceCraft.Editor
{
    /// <summary>
    /// V1.1 import settings for theme files under Assets/Resources/Themes/&lt;id&gt;/ (docs/specs/v11/DEV_PLAN.md
    /// §4.6, THEME_SPEC). A UI sprite copies the pixels-per-unit and nine-slice border of the default sprite
    /// with the same name, so it drops into every UiKit surface without layout changes; the theme generator
    /// must therefore draw it at the default sprite's pixel size and border geometry. Illustrations match
    /// the default illustrations' sampling at every resolution.
    /// </summary>
    public sealed class V11ThemeImport:AssetPostprocessor
    {
        public const string Root="Assets/Resources/Themes/";
        // Newest art set first: the scene's template array lets the newest set win for each name.
        // Art11 holds the V1.1 play-screen surfaces (task W11: ui_dice_tray, ui_topbar, ui_chip_formula, ui_stage_card).
        private static readonly string[] DefaultFolders={"Assets/Art/Art11","Assets/Art/Art073","Assets/Art/Art072","Assets/Art/Art071","Assets/Art/Art07","Assets/Game/Art"};

        private void OnPreprocessTexture()
        {
            var importer=(TextureImporter)assetImporter;
            if(!assetPath.StartsWith(Root))
            {
                if(IsContentIllustration(assetPath))SetIllustrationSampling(importer);
                return;
            }
            string[] parts=assetPath.Substring(Root.Length).Split('/');
            if(parts.Length<2)return;
            string kind=parts.Length>=3?parts[1]:"";
            string name=Path.GetFileNameWithoutExtension(assetPath);
            importer.sRGBTexture=true;importer.alphaIsTransparency=true;importer.filterMode=FilterMode.Bilinear;
            if(kind=="Table"){TableRules(importer,name);return;}
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;
            if(kind=="UI")
            {
                // Surfaces stay uncompressed: thin ink lines and stepped corners band under block compression.
                importer.textureCompression=TextureImporterCompression.Uncompressed;
                bool found=DefaultSpriteSettings(name,out float ppu,out Vector4 border,out bool filtered);
                importer.spritePixelsPerUnit=found?ppu:200;
                importer.spriteBorder=found?border:Vector4.zero;
                if(filtered){importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;}
            }
            else if(kind=="Art")
            {
                V22iArtSetup.ArtRule(importer);
            }
            else
            {
                // preview.png and anything else at the theme root.
                importer.spritePixelsPerUnit=100;importer.maxTextureSize=1024;
                importer.textureCompression=TextureImporterCompression.CompressedHQ;
            }
        }

        private static readonly Regex IllustrationPath = new Regex(
            @"^Assets/(?:Art/Art071/Illustrations/illustration_[ciou][0-9]+|Art/Art11/Loot/illustration_L[0-9]+|Art/Art11/Endless/illustration_endless|Resources/Themes/(?:swiss|sancai|comic|deco|glass)/Art/illustration_(?:[CIOUL][0-9]+|endless))\.png$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool IsContentIllustration(string path) => IllustrationPath.IsMatch(path);

        internal static void SetIllustrationSampling(TextureImporter importer)
        {
            importer.maxTextureSize=512;
            importer.mipmapEnabled=true;
            importer.filterMode=FilterMode.Trilinear;
        }

        /// <summary>
        /// Table/*.png. V1.1 (W20Xb, THEME_SPEC §3.1): native size, never scaled to a power of two, like the default table
        /// (Assets/Art/Art071/Backgrounds/bg_table_scene.png). The felt shader fits _TableMap by the imported aspect ratio,
        /// so a 1920 x 1080 picture scaled to 2048 x 1024 was drawn squeezed into 960 rows between bands of the dim room.
        /// The table pictures (table_scene, page_scene) are sampled with screen-space derivatives: like the default table
        /// they have no mipmaps (with them a 720p view drew the half-size level). felt_tile is the tiled cloth (_BaseMap)
        /// and keeps its mipmaps and repeat.
        /// </summary>
        private static void TableRules(TextureImporter importer,string name)
        {
            bool tile=name=="felt_tile";
            importer.textureType=TextureImporterType.Default;importer.npotScale=TextureImporterNPOTScale.None;importer.mipmapEnabled=tile;
            importer.wrapMode=tile?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
            importer.maxTextureSize=4096;importer.textureCompression=TextureImporterCompression.CompressedHQ;
        }

        /// <summary>The path of the default sprite with this file name, newest art set first; null when there is none.
        /// V1.1 (W13): a file-system search. AssetDatabase.FindAssets(" t:Texture2D") cannot answer while every texture
        /// is being reimported (a new texture postprocessor, a fresh Library), and the theme copies then lost their
        /// border and pixels-per-unit.</summary>
        public static string DefaultSpritePath(string name)
        {
            foreach(string folder in DefaultFolders)
            {
                if(!Directory.Exists(folder))continue;
                foreach(string file in Directory.GetFiles(folder,name+".png",SearchOption.AllDirectories).OrderBy(p=>p,System.StringComparer.Ordinal))
                {
                    string path=file.Replace('\\','/');
                    if(Path.GetFileNameWithoutExtension(path)==name)return path;
                }
            }
            return null;
        }
        private static readonly Regex PpuLine=new Regex(@"^\s*spritePixelsToUnits:\s*([-\d.eE]+)\s*$",RegexOptions.Multiline);
        private static readonly Regex BorderLine=new Regex(@"^\s*spriteBorder:\s*\{x:\s*([-\d.eE]+),\s*y:\s*([-\d.eE]+),\s*z:\s*([-\d.eE]+),\s*w:\s*([-\d.eE]+)\}\s*$",RegexOptions.Multiline);
        /// <summary>The pixels-per-unit and nine-slice border of the default sprite with this name, read from its .meta file
        /// (the importer settings as committed), so the answer does not depend on the state of the asset database.</summary>
        public static bool DefaultSpriteSettings(string name,out float pixelsPerUnit,out Vector4 border)
            =>DefaultSpriteSettings(name,out pixelsPerUnit,out border,out _);

        private static bool DefaultSpriteSettings(string name,out float pixelsPerUnit,out Vector4 border,out bool filtered)
        {
            pixelsPerUnit=0;border=Vector4.zero;filtered=false;
            string path=DefaultSpritePath(name);if(path==null||!File.Exists(path+".meta"))return false;
            string meta=File.ReadAllText(path+".meta");
            var ppu=PpuLine.Match(meta);var b=BorderLine.Match(meta);if(!ppu.Success||!b.Success)return false;
            filtered=meta.Contains("enableMipMap: 1")&&meta.Contains("filterMode: 2");
            float F(Group g)=>float.Parse(g.Value,System.Globalization.CultureInfo.InvariantCulture);
            pixelsPerUnit=F(ppu.Groups[1]);border=new Vector4(F(b.Groups[1]),F(b.Groups[2]),F(b.Groups[3]),F(b.Groups[4]));
            return true;
        }
        /// <summary>The importer of the default sprite with this file name, newest art set first.</summary>
        public static TextureImporter DefaultImporter(string name)
        {
            string path=DefaultSpritePath(name);
            return path!=null?AssetImporter.GetAtPath(path) as TextureImporter:null;
        }

        /// <summary>Batch entry point: reimports every theme file with the rules above.</summary>
        public static void ReimportAll()
        {
            var paths=AssetDatabase.FindAssets("t:Texture2D",new[]{Root.TrimEnd('/')}).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            foreach(string path in paths)AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            Debug.Log("V11_THEME_REIMPORT textures="+paths.Length);
        }

        /// <summary>Batch entry point (W20Xb): applies the table rules to every theme's Table/*.png, saves them to the .meta
        /// files and reimports only those textures (run with -quit).</summary>
        public static void ReimportTables()
        {
            var paths=AssetDatabase.FindAssets("t:Texture2D",new[]{Root.TrimEnd('/')}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(p=>p.Substring(Root.Length).Split('/').Length==3&&p.Substring(Root.Length).Split('/')[1]=="Table").OrderBy(p=>p,System.StringComparer.Ordinal).ToArray();
            foreach(string path in paths)
            {
                var importer=(TextureImporter)AssetImporter.GetAtPath(path);
                TableRules(importer,Path.GetFileNameWithoutExtension(path));importer.SaveAndReimport();
            }
            Debug.Log("V11_THEME_REIMPORT_TABLES textures="+paths.Length+": "+string.Join(", ",paths));
        }
    }
}
