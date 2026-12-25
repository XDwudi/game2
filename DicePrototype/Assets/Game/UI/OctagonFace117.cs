using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    /// <summary>
    /// V1.1.7 N1-D: the flat face of an eight-sided die, a square with its four corners cut off, so that the two kinds of
    /// dice are told apart by the shape of a tile as well as by its numeral. It is an Image without a sprite: whatever reads
    /// the colour of a surface (contrast, hover tints) reads this one like any other. One mesh: the fill, a line of its own
    /// colour along the edge and a one-pixel fade outside it, because the cut corners are slanted and the interface is drawn
    /// without anti-aliasing. With fillCenter off only the line is drawn (gold rim, chosen face).
    /// </summary>
    public sealed class OctagonFace117 : Image
    {
        /// <summary>How much of a side a cut corner takes (a regular octagon has .293).</summary>
        public const float Cut = .27f;
        private float line;
        private Color edge = Color.clear;
        private float extraCut;

        /// <summary>A filled face in <paramref name="fill"/> with a line of <paramref name="lineWidth"/> units in <paramref name="lineColor"/>.</summary>
        public static OctagonFace117 Face(RectTransform r, Color fill, Color lineColor, float lineWidth) => Set(r, fill, lineColor, lineWidth, true, 0);

        /// <summary>An open ring around a face of the size <paramref name="faceSize"/>, parallel to its cut corners.</summary>
        public static OctagonFace117 Ring(RectTransform r, Color lineColor, float lineWidth, float faceSize)
        {
            // A parallel line d units outside the face cuts (2 - sqrt 2) d more off each corner than the face does.
            float size = r.sizeDelta.x, outside = (size - faceSize) * .5f;
            return Set(r, lineColor, lineColor, lineWidth, false, Cut * faceSize + (2 - Mathf.Sqrt(2)) * outside - Cut * size);
        }

        private static OctagonFace117 Set(RectTransform r, Color fill, Color lineColor, float lineWidth, bool filled, float extra)
        {
            var face = UiKit.Component<OctagonFace117>(r.gameObject);
            face.sprite = null; face.type = Type.Sliced; face.fillCenter = filled; face.color = fill; face.raycastTarget = false;
            face.edge = lineColor; face.line = Mathf.Max(0, lineWidth); face.extraCut = extra;
            face.SetVerticesDirty();
            return face;
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = rectTransform.rect;
            if (r.width <= 1 || r.height <= 1) return;
            float half = .5f / Mathf.Max(.1f, canvas != null ? canvas.rootCanvas.scaleFactor : 1); // half a screen pixel
            float cut = Cut * Mathf.Min(r.width, r.height) + extraCut;
            Color fill = color, none = line > 0 ? edge : fill; none.a = 0;
            Loop(mesh, r, cut, -half, none);
            if (line > 0)
            {
                Loop(mesh, r, cut, half, edge);
                Loop(mesh, r, cut, Mathf.Max(half, line - half), edge);
            }
            Color inside = fill; if (!fillCenter) inside.a = 0;
            Loop(mesh, r, cut, line + half, inside);
            int loops = mesh.currentVertCount / 8;
            for (int loop = 0; loop + 1 < loops; loop++)
                for (int i = 0; i < 8; i++)
                {
                    int a = loop * 8 + i, b = loop * 8 + (i + 1) % 8;
                    mesh.AddTriangle(a, a + 8, b + 8); mesh.AddTriangle(b + 8, b, a);
                }
            if (!fillCenter) return;
            int first = (loops - 1) * 8;
            for (int i = 1; i < 7; i++) mesh.AddTriangle(first, first + i, first + i + 1);
        }

        // The eight corners, clockwise from the left end of the top side, "inset" units inside the outline.
        private static void Loop(VertexHelper mesh, Rect r, float cut, float inset, Color tint)
        {
            float x0 = r.xMin + inset, x1 = r.xMax - inset, y0 = r.yMin + inset, y1 = r.yMax - inset, c = Mathf.Max(0, cut - (2 - Mathf.Sqrt(2)) * inset);
            var vertex = UIVertex.simpleVert; vertex.color = tint;
            void Add(float x, float y) { vertex.position = new Vector3(x, y); mesh.AddVert(vertex); }
            Add(x0 + c, y1); Add(x1 - c, y1); Add(x1, y1 - c); Add(x1, y0 + c); Add(x1 - c, y0); Add(x0 + c, y0); Add(x0, y0 + c); Add(x0, y1 - c);
        }
    }
}
