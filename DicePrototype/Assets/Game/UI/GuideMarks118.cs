using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace DiceCraft
{
    /// <summary>V1.1.8 (DEV_PLAN C): the page in shade, with soft-edged openings over what the guide talks about. It never takes
    /// a click: the page under it stays in use.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class SpotShade118 : MaskableGraphic
    {
        public const float Feather = 14, Corner = 16, Outside = 2400;
        private const int Arc = 6;
        private Rect[] from = new Rect[0], to = new Rect[0], now = new Rect[0];
        private float elapsed = 1, seconds = 1;
        public Rect[] Openings => to;

        /// <summary>Opens the shade over <paramref name="rects"/> (design units, y down); it slides there from where it is open now.</summary>
        public void Open(Rect[] rects, float duration)
        {
            raycastTarget = false;
            var next = Merge(rects);
            if (next.SequenceEqual(to) && next.Length > 0) return;
            from = next.Select((r, i) => now.Length == 0 ? Grown(r, 90) : now[Mathf.Min(i, now.Length - 1)]).ToArray();
            to = next; elapsed = 0; seconds = duration;
            Step(duration <= 0 ? 1 : 0);
        }
        public void Forget() { now = to = from = new Rect[0]; elapsed = 1; }
        private void LateUpdate() { if (elapsed < 1) Step(Time.unscaledDeltaTime / Mathf.Max(.001f, seconds)); }
        private void Step(float part)
        {
            elapsed = Mathf.Clamp01(elapsed + part);
            float t = 1 - (1 - elapsed) * (1 - elapsed) * (1 - elapsed);
            now = to.Select((r, i) => new Rect(Vector2.Lerp(from[i].position, r.position, t), Vector2.Lerp(from[i].size, r.size, t))).ToArray();
            SetVerticesDirty();
        }
        private static Rect Grown(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);

        /// <summary>Openings whose soft edges would meet become one.</summary>
        public static Rect[] Merge(IEnumerable<Rect> rects)
        {
            var list = rects.ToList();
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < list.Count && !again; i++)
                    for (int j = i + 1; j < list.Count && !again; j++)
                    {
                        if (!Grown(list[i], Feather).Overlaps(Grown(list[j], Feather))) continue;
                        Rect a = list[i], b = list[j];
                        list[i] = Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
                        list.RemoveAt(j); again = true;
                    }
            }
            return list.ToArray();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            // While two openings slide past each other their cells may meet; they are merged for that frame.
            var cells = Merge(now).Select(r => Grown(r, Feather)).ToArray();
            float left = -Outside, right = 1920 + Outside, top = -Outside, bottom = 1080 + Outside;
            var rows = cells.SelectMany(c => new[] { c.yMin, c.yMax }).Concat(new[] { top, bottom }).Where(y => y >= top && y <= bottom).Distinct().OrderBy(y => y).ToArray();
            for (int i = 0; i + 1 < rows.Length; i++)
            {
                float y0 = rows[i], y1 = rows[i + 1], mid = (y0 + y1) * .5f, x = left;
                foreach (var cell in cells.Where(c => c.yMin < mid && c.yMax > mid).OrderBy(c => c.xMin))
                {
                    if (cell.xMin > x) Quad(mesh, x, y0, cell.xMin, y1);
                    x = Mathf.Max(x, cell.xMax);
                }
                if (x < right) Quad(mesh, x, y0, right, y1);
            }
            foreach (var cell in cells) Edge(mesh, cell);
        }
        private void Quad(VertexHelper mesh, float x0, float y0, float x1, float y1)
        {
            int at = mesh.currentVertCount;
            Add(mesh, x0, y0, 1); Add(mesh, x1, y0, 1); Add(mesh, x1, y1, 1); Add(mesh, x0, y1, 1);
            mesh.AddTriangle(at, at + 1, at + 2); mesh.AddTriangle(at + 2, at + 3, at);
        }
        private void Add(VertexHelper mesh, float x, float y, float strength)
        {
            var v = UIVertex.simpleVert; var tint = color; tint.a *= strength; v.color = tint; v.position = new Vector3(x, -y); mesh.AddVert(v);
        }
        // The soft edge: from clear at the opening's rounded border to full shade at the border of its cell.
        private void Edge(VertexHelper mesh, Rect cell)
        {
            var open = Grown(cell, -Feather); float r = Mathf.Min(Corner, Mathf.Min(open.width, open.height) * .5f), R = r + Feather;
            var centres = new[] { new Vector2(open.xMax - r, open.yMin + r), new Vector2(open.xMax - r, open.yMax - r), new Vector2(open.xMin + r, open.yMax - r), new Vector2(open.xMin + r, open.yMin + r) };
            var corners = new[] { new Vector2(cell.xMax, cell.yMin), new Vector2(cell.xMax, cell.yMax), new Vector2(cell.xMin, cell.yMax), new Vector2(cell.xMin, cell.yMin) };
            int first = mesh.currentVertCount, points = 4 * (Arc + 1);
            for (int q = 0; q < 4; q++)
                for (int k = 0; k <= Arc; k++)
                {
                    float angle = (q * 90 - 90 + 90f * k / Arc) * Mathf.Deg2Rad; var way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var inner = centres[q] + way * r; var outer = centres[q] + way * R;
                    Add(mesh, inner.x, inner.y, 0); Add(mesh, outer.x, outer.y, 1);
                }
            for (int i = 0; i < points; i++)
            {
                int a = first + i * 2, b = first + (i + 1) % points * 2;
                mesh.AddTriangle(a, a + 1, b + 1); mesh.AddTriangle(b + 1, b, a);
            }
            for (int q = 0; q < 4; q++)
            {
                int tip = mesh.currentVertCount; Add(mesh, corners[q].x, corners[q].y, 1);
                for (int k = 0; k < Arc; k++) { int a = first + (q * (Arc + 1) + k) * 2 + 1; mesh.AddTriangle(tip, a, a + 2); }
            }
        }
    }

    /// <summary>V1.1.8 (DEV_PLAN C and E7): a hand that shows what to do: it taps a place, or carries something from one place to
    /// another. The picture is drawn from capsules here, so every style has it. Under reduced motion the hand stands still.</summary>
    public sealed class GuideHand118 : MonoBehaviour
    {
        /// <summary>The hand's size on the screen, and where its finger tip is inside that.</summary>
        public static readonly Vector2 Size = new Vector2(112, 132), Tip = new Vector2(38, 10);
        private static Sprite picture;
        private Image image; private Vector2 from, to; private bool carry, still; private float started;
        /// <summary>Near the foot of the page the hand comes from above, so that it is not cut off.</summary>
        private static bool FromAbove(Vector2 at) => at.y - Tip.y + Size.y > 1080;
        /// <summary>The place the hand covers when it points at <paramref name="at"/>.</summary>
        public static Rect Covers(Vector2 at) => FromAbove(at) ? new Rect(at + Tip - Size, Size) : new Rect(at - Tip, Size);
        public Vector2 PointsAt => to;
        public bool Carries => carry;

        public void Tap(Vector2 at, bool reduced) => Begin(at, at, false, reduced);
        public void Carry(Vector2 start, Vector2 end, bool reduced) => Begin(start, end, true, reduced);
        private void Begin(Vector2 start, Vector2 end, bool carries, bool reduced)
        {
            bool same = isActiveAndEnabled && carry == carries && (from - start).sqrMagnitude < 1 && (to - end).sqrMagnitude < 1 && still == reduced;
            image = GetComponent<Image>(); image.sprite = Picture(); image.preserveAspect = true; image.raycastTarget = false;
            from = start; to = end; carry = carries; still = reduced;
            var rect = (RectTransform)transform; rect.pivot = new Vector2(Tip.x / Size.x, 1 - Tip.y / Size.y); rect.sizeDelta = Size;
            if (!same) started = Time.unscaledTime;
            Apply();
        }
        private void LateUpdate() { if (image != null) Apply(); }
        private void Apply()
        {
            var at = to; float press = 0, alpha = 1;
            if (!still)
            {
                float time = Time.unscaledTime - started;
                if (!carry)
                {
                    // A tap: down and up twice a cycle, then a rest.
                    float t = Mathf.Repeat(time, 1.7f);
                    press = t < .9f ? Mathf.Pow(Mathf.Sin(t / .45f * Mathf.PI * .5f), 2) : 0;
                    at += new Vector2(10, 16) * ((FromAbove(to) ? -1 : 1) * (1 - press));
                }
                else
                {
                    // Appear at the start, press, carry, let go, fade.
                    float t = Mathf.Repeat(time, 2.1f);
                    float go = Mathf.Clamp01((t - .45f) / .85f); go = go * go * (3 - 2 * go);
                    press = Mathf.Clamp01((t - .2f) / .2f) * (1 - Mathf.Clamp01((t - 1.4f) / .15f));
                    alpha = Mathf.Clamp01(t / .15f) * (1 - Mathf.Clamp01((t - 1.7f) / .25f));
                    at = Vector2.Lerp(from, to, go) + new Vector2(8, 12) * (1 - press);
                }
            }
            var rect = (RectTransform)transform;
            rect.anchoredPosition = new Vector2(at.x, -at.y); rect.localScale = Vector3.one * (1 - .08f * press); rect.localRotation = Quaternion.Euler(0, 0, FromAbove(to) ? 180 : 0);
            image.color = new Color(1, 1, 1, alpha);
        }

        // ---------------------------------------------------------------- the picture
        private struct Bone { public Vector2 a, b; public float r; public Bone(float ax, float ay, float bx, float by, float radius) { a = new Vector2(ax, ay); b = new Vector2(bx, by); r = radius; } }
        // Design units inside Size, y down: the pointing finger, three folded ones, the thumb, the back of the hand, the cuff.
        private static readonly Bone[] Fingers =
        {
            new Bone(38, 20, 38, 70, 10.5f), new Bone(58, 56, 58, 80, 10), new Bone(76, 61, 76, 82, 9.5f), new Bone(92, 68, 92, 86, 8.5f)
        };
        private static readonly Bone[] Palm = { new Bone(12, 74, 34, 98, 9.5f), new Bone(52, 92, 76, 92, 24.5f), new Bone(40, 82, 40, 96, 12.5f) };
        private static readonly Bone Cuff = new Bone(50, 118, 78, 118, 9);
        private static float Far(Vector2 p, Bone b)
        {
            Vector2 pa = p - b.a, ba = b.b - b.a; float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(.0001f, ba.sqrMagnitude));
            return (pa - ba * h).magnitude - b.r;
        }
        private static Sprite Picture()
        {
            if (picture != null) return picture;
            const int scale = 2; int w = (int)Size.x * scale, h = (int)Size.y * scale; var pixels = new Color32[w * h];
            Color ink = new Color(.09f, .08f, .12f), skin = new Color(1, .985f, .94f), cloth = new Color(.98f, .77f, .27f); const float line = 3.6f;
            for (int py = 0; py < h; py++)
                for (int px = 0; px < w; px++)
                {
                    var p = new Vector2((px + .5f) / scale, (h - py - .5f) / scale);
                    float fingers = Fingers.Min(b => Far(p, b)), hand = Mathf.Min(fingers, Palm.Min(b => Far(p, b))), cuff = Far(p, Cuff), all = Mathf.Min(hand, cuff);
                    float shade = Mathf.Min(Fingers.Min(b => Far(p - new Vector2(3, 5), b)), Mathf.Min(Palm.Min(b => Far(p - new Vector2(3, 5), b)), Far(p - new Vector2(3, 5), Cuff)));
                    Color c = new Color(0, 0, 0, .35f * Mathf.Clamp01((line + 2 - shade) / 5));
                    c = Over(c, ink, Soft(line - all, scale)); c = Over(c, cloth, Soft(-cuff, scale)); c = Over(c, ink, Soft(line - hand, scale) * Soft(p.y - 100, scale));
                    c = Over(c, skin, Soft(-hand, scale));
                    // The folds between the bent fingers.
                    foreach (float x in new[] { 48.4f, 67.4f, 84.6f }) c = Over(c, ink, Soft(1.3f - Far(p, new Bone(x, 60, x, 82, .2f)), scale) * Soft(-hand, scale));
                    pixels[py * w + px] = c;
                }
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "GuideHand118", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels); texture.Apply(false, true);
            picture = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f), 100); picture.name = "GuideHand118"; picture.hideFlags = HideFlags.HideAndDontSave;
            return picture;
        }
        private static float Soft(float inside, int scale) => Mathf.Clamp01(inside * scale + .5f);
        private static Color Over(Color under, Color top, float amount)
        {
            float a = amount + under.a * (1 - amount); if (a <= 0) return Color.clear;
            var c = (top * amount + under * (under.a * (1 - amount))) / a; c.a = a; return c;
        }
    }
}
