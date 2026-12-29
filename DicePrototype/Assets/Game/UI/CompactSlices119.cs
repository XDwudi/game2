using System.Collections.Generic;
using UnityEngine;

namespace DiceCraft
{
    /// <summary>
    /// V1.1.9: a nine-sliced surface for small blocks. The middle of a side is one colour along its whole length (432 px here); on a
    /// chip 20 units long it is squeezed twenty times, so the graphics card reads that side from a small, blurred copy of the
    /// picture and an outline smears to grey between two crisp corners. The same picture with a middle of a few pixels is
    /// squeezed no more than its corners. Made once for each picture; one whose middle is not plain is left as it is.
    /// </summary>
    internal static class CompactSlices119
    {
        private const int Middle = 8;
        private static readonly Dictionary<Sprite, Sprite> made = new Dictionary<Sprite, Sprite>();

        public static Sprite Of(Sprite source)
        {
            if (source == null) return null;
            if (made.TryGetValue(source, out var known) && known != null) return known;
            return made[source] = Make(source) ?? source;
        }

        private static Sprite Make(Sprite source)
        {
            Vector4 b = source.border; int left = Mathf.RoundToInt(b.x), low = Mathf.RoundToInt(b.y), right = Mathf.RoundToInt(b.z), high = Mathf.RoundToInt(b.w);
            var pixels = GameApp.SpritePixels11(source, out int w, out int h); if (pixels == null) return null;
            int cutX = w - left - right - Middle, cutY = h - low - high - Middle;
            if (left <= 0 || low <= 0 || right <= 0 || high <= 0 || cutX <= 0 || cutY <= 0) return null;
            bool Same(Color32 p, Color32 q) => Mathf.Abs(p.r - q.r) + Mathf.Abs(p.g - q.g) + Mathf.Abs(p.b - q.b) + Mathf.Abs(p.a - q.a) <= 4;
            for (int y = 0; y < h; y++) for (int x = left + 1; x < w - right; x++) if (!Same(pixels[y * w + x], pixels[y * w + left])) return null;
            for (int x = 0; x < w; x++) for (int y = low + 1; y < h - high; y++) if (!Same(pixels[y * w + x], pixels[low * w + x])) return null;
            int nw = w - cutX, nh = h - cutY; var small = new Color32[nw * nh];
            for (int y = 0; y < nh; y++) for (int x = 0; x < nw; x++) small[y * nw + x] = pixels[(y < low + Middle ? y : y + cutY) * w + (x < left + Middle ? x : x + cutX)];
            var texture = new Texture2D(nw, nh, TextureFormat.RGBA32, true, false) { name = source.texture.name, filterMode = source.texture.filterMode, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(small); texture.Apply(true, false);
            var sprite = Sprite.Create(texture, new Rect(0, 0, nw, nh), new Vector2(.5f, .5f), source.pixelsPerUnit, 0, SpriteMeshType.FullRect, b);
            sprite.name = source.name; sprite.hideFlags = HideFlags.HideAndDontSave; return sprite;
        }
    }
}
