using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    // Round the actual nine-slice vertices, including each inner edge. The layout and
    // its hit target keep their design-space bounds. Rotated and world canvases retain
    // their projected geometry.
    [DisallowMultipleComponent]
    public sealed class PixelFrame114 : BaseMeshEffect
    {
        public static void Attach(Image image)
        {
            var component = image.GetComponent<PixelFrame114>();
            if (component == null) component = image.gameObject.AddComponent<PixelFrame114>();
            component.enabled = true;
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            var image = graphic as Image;
            if (!IsActive() || image == null || image.type != Image.Type.Sliced || image.sprite == null) return;
            var canvas = image.canvas;
            if (canvas == null || canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay) return;
            var rect = image.rectTransform;
            if (Mathf.Abs(rect.right.y) > .0001f || Mathf.Abs(rect.up.x) > .0001f) return;
            Matrix4x4 toScreen = rect.localToWorldMatrix, toLocal = rect.worldToLocalMatrix;
            // Beneath 1080p a single broad stair in a bevel can span several screen pixels.
            // Compress the corner quads without changing the outer rectangle or its hit area.
            var sprite = image.overrideSprite;
            bool compact = sprite != null && (sprite.name == "ui_chip_formula" || sprite.name == "ui_button_bevel");
            float corner = compact ? Mathf.Lerp(.5f, 1f, Mathf.InverseLerp(.84f, 1f, canvas.rootCanvas.scaleFactor)) : 1f;
            // The comic step shows the authored black strip below the button. Compressing
            // its lower slice brings white source texels into that exposed band at 720p.
            bool keepInkFoot = compact && image.name == "Step" && sprite.name == "ui_button_bevel" &&
                ThemeRegistry.Current?.ArtSource.Id == "comic";
            Rect bounds = rect.rect;
            var vertex = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref vertex, i);
                if (corner < 1f)
                {
                    Vector3 pos = vertex.position;
                    pos.x = CompactSide(pos.x, bounds.xMin, bounds.xMax, corner);
                    if (!keepInkFoot || pos.y >= bounds.center.y)
                        pos.y = CompactSide(pos.y, bounds.yMin, bounds.yMax, corner);
                    vertex.position = pos;
                }
                Vector3 physical = toScreen.MultiplyPoint3x4(vertex.position);
                physical.x = Mathf.Round(physical.x);
                physical.y = Mathf.Round(physical.y);
                vertex.position = toLocal.MultiplyPoint3x4(physical);
                mesh.SetUIVertex(vertex, i);
            }
        }

        private static float CompactSide(float value, float lower, float upper, float scale)
        {
            float middle = (lower + upper) * .5f;
            if (Mathf.Abs(value - middle) < .001f) return value;
            return Mathf.Lerp(value < middle ? lower : upper, value, scale);
        }
    }
}
