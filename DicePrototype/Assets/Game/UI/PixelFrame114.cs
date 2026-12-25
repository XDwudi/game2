using UnityEngine;
using UnityEngine.Sprites;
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
            KeepMiddleSharp117(mesh, image, sprite);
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

        /// <summary>
        /// V1.1.7 (S2, F9). The frames are 512-pixel masters whose middle slices are 432 pixels long. On a small surface (a
        /// 60-unit item cell, the short side of a low panel) that length was squeezed into some 20 units: the GPU then reads a
        /// far coarser mip level for the middle slices than for the corners, their edge and the transparent rim run together, and
        /// a blurred cross lies over the cell. A middle slice now reads no more pixels a unit than its corners: the centre part
        /// of its length. The frames do not change along an edge (checked on all six styles), so nothing is lost by that.
        /// </summary>
        private static void KeepMiddleSharp117(VertexHelper mesh, Image image, Sprite sprite)
        {
            if (sprite == null || sprite.packed || mesh.currentVertCount % 4 != 0) return;
            Vector4 outer = DataUtility.GetOuterUV(sprite), inner = DataUtility.GetInnerUV(sprite);
            float density = image.pixelsPerUnit * image.pixelsPerUnitMultiplier; // master pixels a unit, as in the corners
            if (density <= 0 || outer.z <= outer.x || outer.w <= outer.y) return;
            float perUnitX = density * (outer.z - outer.x) / sprite.rect.width, perUnitY = density * (outer.w - outer.y) / sprite.rect.height;
            var quad = new UIVertex[4];
            for (int i = 0; i < mesh.currentVertCount; i += 4)
            {
                Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity, uvLow = low, uvHigh = high;
                for (int k = 0; k < 4; k++)
                {
                    mesh.PopulateUIVertex(ref quad[k], i + k);
                    Vector2 at = quad[k].position, uv = quad[k].uv0;
                    low = Vector2.Min(low, at); high = Vector2.Max(high, at); uvLow = Vector2.Min(uvLow, uv); uvHigh = Vector2.Max(uvHigh, uv);
                }
                bool x = Middle117(uvLow.x, uvHigh.x, outer.x, inner.x, inner.z, outer.z) && uvHigh.x - uvLow.x > (high.x - low.x) * perUnitX;
                bool y = Middle117(uvLow.y, uvHigh.y, outer.y, inner.y, inner.w, outer.w) && uvHigh.y - uvLow.y > (high.y - low.y) * perUnitY;
                if (!x && !y) continue;
                Vector2 centre = (uvLow + uvHigh) * .5f, half = new Vector2((high.x - low.x) * perUnitX, (high.y - low.y) * perUnitY) * .5f;
                for (int k = 0; k < 4; k++)
                {
                    Vector4 uv = quad[k].uv0;
                    if (x) uv.x = centre.x + (uv.x < centre.x ? -half.x : half.x);
                    if (y) uv.y = centre.y + (uv.y < centre.y ? -half.y : half.y);
                    quad[k].uv0 = uv;
                    mesh.SetUIVertex(quad[k], i + k);
                }
            }
        }

        /// <summary>Whether a slice runs from the inner edge of one border to the inner edge of the other.</summary>
        private static bool Middle117(float from, float to, float outerLow, float innerLow, float innerHigh, float outerHigh)
        {
            const float same = .0001f;
            return innerLow > outerLow + same && innerHigh < outerHigh - same && Mathf.Abs(from - innerLow) < same && Mathf.Abs(to - innerHigh) < same;
        }

        private static float CompactSide(float value, float lower, float upper, float scale)
        {
            float middle = (lower + upper) * .5f;
            if (Mathf.Abs(value - middle) < .001f) return value;
            return Mathf.Lerp(value < middle ? lower : upper, value, scale);
        }
    }
}
