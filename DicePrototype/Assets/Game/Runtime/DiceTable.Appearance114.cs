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
        // Only the default style opts into the CP1 sample. The serialized originals remain available
        // to the other themes and to the editor's rollback command.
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
                for (int i = 0; i < faceMeshes.Length; i++)
                {
                    if (faceMeshes[i] != null) Destroy(faceMeshes[i]);
                    faceMeshes[i] = null;
                }
                cachedMeshCount = 0;
                foreach (var visual in visuals.Values) InvalidateFaces114(visual);
                foreach (var visual in spareVisuals) InvalidateFaces114(visual);
            }
            drawnTheme114 = theme;
            themeInitialized114 = true;
            if (printedAppearance114 != null && printedAppearance114.mesh != null)
            {
                if (originalAppearance114 == null)
                    originalAppearance114 = new DiceAppearance114 { mesh = bodyMesh, ceramic = bodyMaterial,
                        glass = glassMaterial, enamel = faceMaterial, contour = outlineMaterial, finish = styleMaterial };
                (theme == null || theme.IsDefault ? printedAppearance114 : originalAppearance114).Apply(this);
            }
            printed114 = bodyMaterial != null && bodyMaterial.HasProperty(Gold114);
        }

        private static void InvalidateFaces114(Visual visual)
        {
            for (int i = 0; i < 6; i++) { visual.faceKeys[i] = -1; visual.faceColors[i] = -1; }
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

        private void BindPrintProperties114(Visual visual, DieInstance die, MaterialPropertyBlock block)
        {
            bool temporary = die.lifetime == "stage_temporary";
            block.SetFloat(Temporary114, temporary ? 1 : 0);
            if (printed114)
            {
                for (int i = 0; i < 6; i++)
                {
                    var face = die.faces[i];
                    visual.finishFlags114[i] = (face.isGold ? 4 : 0) +
                        (face.texture == "smooth" ? 1 : face.texture == "rough" ? 2 : 0);
                }
                block.SetFloatArray(Finishes114, visual.finishFlags114);
                block.SetColor(Gold114, UiKit.Gold);
            }
            if (contourProperties07 == null) contourProperties07 = new MaterialPropertyBlock();
            visual.outlineRenderer.GetPropertyBlock(contourProperties07);
            contourProperties07.SetFloat(Temporary114, temporary ? 1 : 0);
            contourProperties07.SetColor("_BaseColor", visual.hovered114 ? UiKit.Paper : UiKit.Ink);
            visual.outlineRenderer.SetPropertyBlock(contourProperties07);
        }
    }
}
