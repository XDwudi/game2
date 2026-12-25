using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    /// <summary>
    /// V1.1.7 S1: the dashed outline of a shelf position that is not open yet. One mesh of short bars along the rect's
    /// inside edge, so an empty position costs one element instead of forty boxes; decorative, never a raycast target.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DashedFrame117 : MaskableGraphic
    {
        private float line = 2, dash = 10, gap = 7;

        /// <summary>Draws the outline <paramref name="lineWidth"/> wide in <paramref name="tint"/> (design units).</summary>
        public void Configure(Color tint, float lineWidth)
        {
            raycastTarget = false;
            color = tint;
            line = Mathf.Max(1, lineWidth);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect r = GetPixelAdjustedRect();
            if (r.width <= 2 * line || r.height <= 2 * line) return;
            Side(mesh, r.width, (from, to) => { Bar(mesh, r.xMin + from, r.yMax - line, r.xMin + to, r.yMax); Bar(mesh, r.xMin + from, r.yMin, r.xMin + to, r.yMin + line); });
            Side(mesh, r.height, (from, to) => { Bar(mesh, r.xMin, r.yMin + from, r.xMin + line, r.yMin + to); Bar(mesh, r.xMax - line, r.yMin + from, r.xMax, r.yMin + to); });
        }

        // The dashes of a side are spread evenly so that both corners are drawn.
        private void Side(VertexHelper mesh, float length, System.Action<float, float> bar)
        {
            int count = Mathf.Max(2, Mathf.RoundToInt((length + gap) / (dash + gap)));
            float step = (length - dash) / (count - 1);
            for (int i = 0; i < count; i++) bar(i * step, Mathf.Min(length, i * step + dash));
        }

        private void Bar(VertexHelper mesh, float x0, float y0, float x1, float y1)
        {
            int at = mesh.currentVertCount;
            var vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = new Vector3(x0, y0); mesh.AddVert(vertex);
            vertex.position = new Vector3(x0, y1); mesh.AddVert(vertex);
            vertex.position = new Vector3(x1, y1); mesh.AddVert(vertex);
            vertex.position = new Vector3(x1, y0); mesh.AddVert(vertex);
            mesh.AddTriangle(at, at + 1, at + 2);
            mesh.AddTriangle(at + 2, at + 3, at);
        }
    }
}
