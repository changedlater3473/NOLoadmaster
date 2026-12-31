using System.Collections.Generic;
using UnityEngine;

namespace Loadmaster
{
    /// <summary>Solid, nose up shapes made from the game's thin drawings of its weapons.</summary>
    internal static class Shapes
    {
        private static readonly Dictionary<Sprite, Sprite?> Made = new Dictionary<Sprite, Sprite?>();

        /// <summary>Its size is in panel units: at most wide by high, with a black rim around it.</summary>
        internal static Sprite? Of(Sprite icon, float wide, float high)
        {
            if (Made.TryGetValue(icon, out Sprite? made) && (made == null || made.texture != null)) return made;
            return Made[icon] = Make(icon, wide, high);
        }

        private const float Fine = 3f; // pixels a unit

        private static Sprite? Make(Sprite icon, float wide, float high)
        {
            Vector2 low = Vector2.one, top = Vector2.zero; // the part of the texture that is this drawing
            foreach (Vector2 v in icon.uv)
            {
                low = Vector2.Min(low, v);
                top = Vector2.Max(top, v);
            }
            Vector2 part = top - low;
            if (part.x <= 0f || part.y <= 0f) return null;
            float shrink = Mathf.Min(1f, 512f / Mathf.Max(part.x * icon.texture.width, part.y * icon.texture.height));
            int w = Mathf.Max(8, Mathf.RoundToInt(part.x * icon.texture.width * shrink)), h = Mathf.Max(8, Mathf.RoundToInt(part.y * icon.texture.height * shrink));

            RenderTexture before = RenderTexture.active, rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color32[] px;
            try
            {
                Graphics.Blit(icon.texture, rt, part, low); // the game's own texture can not be read directly
                RenderTexture.active = rt;
                copy.ReadPixels(new Rect(0f, 0f, w, h), 0, 0, false);
                px = copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(copy);
            }

            int solid = 0;
            foreach (Color32 c in px) if (c.a > 200) solid++;
            bool onGround = solid > 0.9f * px.Length; // then the drawing is what is bright, else what is not see-through
            var ink = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) ink[i] = onGround ? Mathf.Max(px[i].r, px[i].g, px[i].b) > 90 : px[i].a > 90;

            if (!(Drawing.Solid(ink, w, h, wide, high, Fine) is { } s)) return null;
            var t = new Texture2D(s.W, s.H, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var paint = new Color32[s.W * s.H];
            for (int i = 0; i < paint.Length; i++) paint[i] = new Color32(s.White[i], s.White[i], s.White[i], s.Alpha[i]);
            t.SetPixels32(paint);
            t.Apply(false, true);
            Sprite shape = Sprite.Create(t, new Rect(0f, 0f, s.W, s.H), new Vector2(0.5f, 0.5f), Fine);
            shape.hideFlags = HideFlags.HideAndDontSave;
            return shape;
        }

        internal static Vector2 Size(Sprite shape) => shape.rect.size / Fine;
    }
}
