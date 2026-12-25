using System;
using DiceCraft.Core;
using UnityEngine;

namespace DiceCraft
{
    [Serializable]
    public sealed class DiceAppearance114
    {
        public Mesh mesh;
        public Material ceramic, glass, enamel, contour, finish;

        internal void Apply(DiceTable table)
        {
            table.bodyMesh = mesh;
            table.bodyMaterial = ceramic;
            table.glassMaterial = glass;
            table.faceMaterial = enamel;
            table.outlineMaterial = contour;
            table.styleMaterial = finish;
        }
    }

    public sealed partial class DiceTable
    {
        // Keep the serialized originals for editor rollback and for copying pre-1.1.4 scene bindings.
        public DiceAppearance114 printedAppearance114;
        private DiceAppearance114 originalAppearance114;
        private GameTheme drawnTheme114;
        private bool themeInitialized114, printed114;
        private float goldClock114;
        private Canvas scaleCanvas114;
        private static readonly int Phase114 = Shader.PropertyToID("_GoldPhase114");
        private static readonly int Scale114 = Shader.PropertyToID("_DiceScale114");
        private static readonly int Finishes114 = Shader.PropertyToID("_FaceFlags114");
        private static readonly int Temporary114 = Shader.PropertyToID("_Temporary114");
        private static readonly int Gold114 = Shader.PropertyToID("_Gold114");

        public void CopyDiceBindings114(DiceTable target)
        {
            target.printedAppearance114 = printedAppearance114;
            target.Rules117 = Rules117;
            if (originalAppearance114 != null) originalAppearance114.Apply(target);
            else
            {
                target.bodyMesh = bodyMesh; target.bodyMaterial = bodyMaterial; target.glassMaterial = glassMaterial;
                target.faceMaterial = faceMaterial; target.outlineMaterial = outlineMaterial; target.styleMaterial = styleMaterial;
            }
        }

        private void UpdateAppearance114()
        {
            var theme = ThemeRegistry.Current;
            if (themeInitialized114 && theme == drawnTheme114) return;
            if (themeInitialized114)
            {
                foreach (var meshes in new[] { faceMeshes, numeralMeshes117 })
                    for (int i = 0; i < meshes.Length; i++)
                    {
                        if (meshes[i] != null) Destroy(meshes[i]);
                        meshes[i] = null;
                    }
                cachedMeshCount = 0;
                foreach (var visual in visuals.Values) InvalidateFaces114(visual);
                foreach (var visual in spareVisuals) InvalidateFaces114(visual);
                foreach (var visual in spareOctahedra117) InvalidateFaces114(visual);
            }
            drawnTheme114 = theme;
            themeInitialized114 = true;
            if (printedAppearance114 != null && printedAppearance114.mesh != null)
            {
                if (originalAppearance114 == null)
                    originalAppearance114 = new DiceAppearance114 { mesh = bodyMesh, ceramic = bodyMaterial,
                        glass = glassMaterial, enamel = faceMaterial, contour = outlineMaterial, finish = styleMaterial };
                printedAppearance114.Apply(this);
            }
            printed114 = bodyMaterial != null && bodyMaterial.HasProperty(Gold114);
        }

        private static void InvalidateFaces114(Visual visual)
        {
            for (int i = 0; i < visual.faceKeys.Length; i++) { visual.faceKeys[i] = -1; visual.faceColors[i] = -1; }
        }

        private void UpdatePrintClock114()
        {
            if (!printed114 || !castShadows) return;
            if (scaleCanvas114 == null && designRoot != null) scaleCanvas114 = designRoot.GetComponentInParent<Canvas>();
            Shader.SetGlobalFloat(Scale114, scaleCanvas114 != null ? scaleCanvas114.scaleFactor : 1);
            bool still = ReducedMotion || UiKit.ReducedMotion || GameApp.SuppressStartupDisplay || GameApp.CleanCapture11 || Time.captureFramerate > 0;
            if (!still && !Paused) goldClock114 = Mathf.Repeat(goldClock114 + Time.unscaledDeltaTime, 5);
            Shader.SetGlobalFloat(Phase114, !still && goldClock114 < .6f ? goldClock114 / .6f : -1);
        }

        private GameTheme.DiceProfile ThemeDice114 => drawnTheme114 != null && !drawnTheme114.IsDefault ? drawnTheme114.Dice : null;
        private Color ContourInk114 => ThemeDice114?.ContourColor ?? UiKit.Ink;

        private static readonly int BodyTint114 = Shader.PropertyToID("_BaseColor");
        private static readonly int ShadowTint114 = Shader.PropertyToID("_Shade114");
        private static readonly int ShadeMode114 = Shader.PropertyToID("_ShadeMode114");
        private static readonly int HighlightMode114 = Shader.PropertyToID("_Highlight114");
        private static readonly int DotPitch114 = Shader.PropertyToID("_DotPitch114");
        private static readonly int DotStrength114 = Shader.PropertyToID("_DotStrength114");
        private static readonly int Reflection114 = Shader.PropertyToID("_Reflection114");
        private static readonly int Feather114 = Shader.PropertyToID("_Feather114");
        private static readonly int CenterLight114 = Shader.PropertyToID("_CenterLight114");
        private static readonly int ContourWidth114 = Shader.PropertyToID("_PixelWidth");

        private void BindPrintProperties114(Visual visual, DieInstance die, MaterialPropertyBlock block)
        {
            bool temporary = die.lifetime == "stage_temporary";
            block.SetFloat(Temporary114, temporary ? 1 : 0);
            if (printed114)
            {
                for (int i = 0; i < visual.finishFlags114.Length; i++)
                {
                    var face = die.faces[i];
                    visual.finishFlags114[i] = (face.isGold ? 4 : 0) +
                        (face.texture == "smooth" ? 1 : face.texture == "rough" ? 2 : 0);
                }
                block.SetFloat(Octahedron117, visual.shape.Octahedral ? 1 : 0);
                block.SetFloatArray(visual.shape.Octahedral ? Finishes117 : Finishes114, visual.finishFlags114);
                block.SetColor(Gold114, UiKit.Gold);
                var profile = ThemeDice114;
                if (profile != null)
                {
                    if (!die.isGlass) block.SetColor(BodyTint114, profile.BodyColor);
                    block.SetColor(ShadowTint114, profile.ShadowColor);
                    block.SetFloat(ShadeMode114, profile.ShadeMode);
                    block.SetFloat(HighlightMode114, profile.HighlightMode);
                    block.SetFloat(DotPitch114, profile.dotPitch);
                    block.SetFloat(DotStrength114, profile.dotStrength);
                    block.SetFloat(Reflection114, profile.reflection);
                    block.SetFloat(Feather114, profile.feather);
                    block.SetFloat(CenterLight114, profile.centerLight);
                }
            }
            if (contourProperties07 == null) contourProperties07 = new MaterialPropertyBlock();
            visual.outlineRenderer.GetPropertyBlock(contourProperties07);
            contourProperties07.SetFloat(Temporary114, temporary ? 1 : 0);
            if (printed114) contourProperties07.SetFloat(ContourWidth114, ThemeDice114?.width ?? 2f);
            contourProperties07.SetColor(BodyTint114, visual.hovered114 ? UiKit.Paper : ContourInk114);
            visual.outlineRenderer.SetPropertyBlock(contourProperties07);
        }
    }
}
