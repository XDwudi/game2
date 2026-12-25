using System;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    /// <summary>
    /// V1.1.7 (S2, F1): the opaque disc under the outcome wheel's numbers: one wedge per drawn position, a hub for the
    /// result, a rim and a fixed pointer at the top. The prefab's wheel had no surface of its own, so its cream numbers stood
    /// on a cream card. One mesh that follows <see cref="Turning"/> (the transform the wheel turns); the wedge under the
    /// pointer is lit and <see cref="Lit"/> names it. Decorative, never a raycast target.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class WheelDisc117 : MaskableGraphic
    {
        private const int Steps = 6;
        private Color[] wedges = Array.Empty<Color>();
        private Color lit = Color.white, hub = Color.white, line = Color.white, edge = Color.black;
        private float hubRadius, drawnAngle = float.NaN;
        public Transform Turning { get; private set; }
        /// <summary>The position under the pointer; the wedges run counterclockwise from the top, as the labels do.</summary>
        public int Lit { get; private set; } = -1;
        public Color HubFill => hub;
        /// <summary>The colour drawn under the number of a position.</summary>
        public Color Fill(int position) => position == Lit ? lit : wedges[position];
        public Action<int> LitChanged;

        public void Configure(Transform turning, Color[] wedgeFills, Color litFill, Color hubFill, Color lineColour, Color edgeColour, float hubSize)
        {
            raycastTarget = false;
            color = Color.white;
            Turning = turning;
            wedges = wedgeFills;
            lit = litFill;
            hub = hubFill;
            line = lineColour;
            edge = edgeColour;
            hubRadius = hubSize;
            Lit = -1;
            Follow();
            SetVerticesDirty();
        }

        private void LateUpdate() => Follow();

        /// <summary>Reads the wheel's angle; the lit wedge changes with it.</summary>
        public void Follow()
        {
            if (Turning == null || wedges.Length == 0) return;
            float angle = Turning.localEulerAngles.z;
            if (angle == drawnAngle && Lit >= 0) return;
            drawnAngle = angle;
            float wedge = 360f / wedges.Length;
            int at = Mathf.RoundToInt(Mathf.Repeat(-angle, 360) / wedge) % wedges.Length;
            SetVerticesDirty();
            if (at == Lit) return;
            Lit = at;
            LitChanged?.Invoke(at);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (wedges.Length == 0) return;
            Rect r = rectTransform.rect;
            Vector2 c = r.center;
            float radius = Mathf.Min(r.width, r.height) * .5f, wedge = Mathf.PI * 2 / wedges.Length;
            float turn = float.IsNaN(drawnAngle) ? 0 : drawnAngle * Mathf.Deg2Rad;
            Disc(mesh, c, radius, line);
            for (int i = 0; i < wedges.Length; i++)
            {
                float middle = Mathf.PI / 2 + i * wedge + turn;
                // The line between two wedges is the rim's colour showing through: a gap of the same width at every radius.
                Wedge(mesh, c, hubRadius + 2, radius - 3, middle - wedge / 2, middle + wedge / 2, 1f, Fill(i));
            }
            Disc(mesh, c, hubRadius, hub);
            Pointer(mesh, c + Vector2.up * (radius + 9), 13, 17, edge);
            Pointer(mesh, c + Vector2.up * (radius + 7), 9, 12, line);
        }

        private static Vector2 At(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private static void Wedge(VertexHelper mesh, Vector2 c, float inner, float outer, float from, float to, float halfGap, Color fill)
        {
            int start = mesh.currentVertCount;
            for (int i = 0; i <= Steps; i++)
            {
                float t = i / (float)Steps;
                foreach (float radius in new[] { inner, outer })
                {
                    float gap = halfGap / radius;
                    mesh.AddVert(c + At(Mathf.Lerp(from + gap, to - gap, t)) * radius, fill, Vector2.zero);
                }
                if (i == 0) continue;
                int v = start + i * 2;
                mesh.AddTriangle(v - 2, v - 1, v + 1);
                mesh.AddTriangle(v - 2, v + 1, v);
            }
        }

        // A filled disc with a soft edge of one unit, so the rim does not step.
        private static void Disc(VertexHelper mesh, Vector2 c, float outer, Color fill)
        {
            const int segments = 48;
            int start = mesh.currentVertCount;
            Color clear = fill;
            clear.a = 0;
            mesh.AddVert(c, fill, Vector2.zero);
            for (int i = 0; i <= segments; i++)
            {
                Vector2 way = At(i * Mathf.PI * 2 / segments);
                mesh.AddVert(c + way * (outer - .5f), fill, Vector2.zero);
                mesh.AddVert(c + way * (outer + .5f), clear, Vector2.zero);
                if (i == 0) continue;
                int v = start + 1 + i * 2;
                mesh.AddTriangle(start, v - 2, v);
                mesh.AddTriangle(v - 2, v - 1, v + 1);
                mesh.AddTriangle(v - 2, v + 1, v);
            }
        }

        // A triangle that points down; its upper edge is centred on `top`.
        private static void Pointer(VertexHelper mesh, Vector2 top, float halfWidth, float height, Color fill)
        {
            int start = mesh.currentVertCount;
            mesh.AddVert(top + new Vector2(-halfWidth, 0), fill, Vector2.zero);
            mesh.AddVert(top + new Vector2(halfWidth, 0), fill, Vector2.zero);
            mesh.AddVert(top + new Vector2(0, -height), fill, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
        }
    }
}
