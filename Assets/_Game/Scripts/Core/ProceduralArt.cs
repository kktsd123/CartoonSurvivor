using System;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public static class ProceduralArt
    {
        private struct ShapeKey : IEquatable<ShapeKey>
        {
            public PlaceholderShape Shape;
            public Color32 Body, Accent;
            public bool Equals(ShapeKey o) => Shape == o.Shape && Pack(Body) == Pack(o.Body) && Pack(Accent) == Pack(o.Accent);
            public override bool Equals(object obj) => obj is ShapeKey o && Equals(o);
            public override int GetHashCode() => unchecked((((int)Shape * 397 ^ Pack(Body)) * 397) ^ Pack(Accent));
            private static int Pack(Color32 c) => c.r | (c.g << 8) | (c.b << 16) | (c.a << 24);
        }

        private const int TexSize = 64;
        private static readonly Color32 InkColor = new Color32(24, 24, 34, 255);
        private static readonly Color32 HighlightColor = new Color32(255, 255, 255, 110);
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Dictionary<ShapeKey, Sprite> ShapeCache = new Dictionary<ShapeKey, Sprite>();
        private static Sprite _rect, _circle, _glow, _ring, _star, _brushRing, _splatter, _panel, _button, _barFill, _halftone;

        public static Sprite GetRectSprite()
        {
            if (_rect != null) return _rect;
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = White;
            return _rect = Bake(px, 4, 4, "ProcArt_Rect", FilterMode.Point, TextureWrapMode.Clamp, 4f);
        }

        public static Sprite GetCircleSprite() => _circle ?? (_circle = BakeAlpha(TexSize, "ProcArt_Circle", (dx, dy, d) => d <= 29f ? 1f : 0f));

        public static Sprite GetGlowSprite() => _glow ?? (_glow = BakeAlpha(TexSize, "ProcArt_Glow", (dx, dy, d) =>
            d < TexSize * 0.48f ? Mathf.Pow(1f - d / (TexSize * 0.48f), 2.15f) : 0f));

        public static Sprite GetRingSprite() => _ring ?? (_ring = BakeAlpha(TexSize, "ProcArt_Ring", (dx, dy, d) =>
        {
            float diff = Mathf.Abs(d - 26.5f);
            if (diff >= 6.08f) return 0f;
            float a = diff <= 1.76f ? 1f : Mathf.Clamp01(1f - (diff - 1.76f) / 4.32f);
            return Mathf.Pow(a, 1.4f);
        }));

        public static Sprite GetStarSprite() => _star ?? (_star = BakeAlpha(TexSize, "ProcArt_Star", (dx, dy, d) =>
        {
            if (d >= 29f) return 0f;
            float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
            float sx = Mathf.Max(0f, 1f - ax / 29f) * Mathf.Max(0f, 1f - ay / (4.5f + (1f - ax / 29f) * 6f));
            float sy = Mathf.Max(0f, 1f - ay / 29f) * Mathf.Max(0f, 1f - ax / (4.5f + (1f - ay / 29f) * 6f));
            float v = Mathf.Clamp01(Mathf.Max(Mathf.Max(0f, 1f - d / 11f), Mathf.Max(sx, sy) * 1.25f));
            return v > 0.02f ? Mathf.Pow(v, 0.85f) : 0f;
        }));

        public static Sprite GetInkBrushRingSprite()
        {
            if (_brushRing != null) return _brushRing;
            const int s = 128;
            var buf = FillAlpha(s, (dx, dy, d) =>
            {
                if (d < 34f || d > 62f) return 0f;
                float ang = Mathf.Atan2(dy, dx);
                float mA = Mathf.Clamp01(1f - Mathf.Max(0f, Mathf.Abs(d - 50.5f) - (3.2f + 1.1f * Mathf.Cos(ang * 4f))) / 1.5f);
                if (Mathf.Abs(Mathf.Sin(ang * 2f + 0.35f)) < 0.14f) mA *= 0.25f;
                float iA = Mathf.Sin(ang * 6f) < -0.1f ? 0f : Mathf.Clamp01(1f - Mathf.Max(0f, Mathf.Abs(d - 40.5f) - 1f) / 1.3f) * 0.72f;
                float a = Mathf.Clamp01(Mathf.Max(mA, iA));
                return a > 0.04f ? a : 0f;
            });
            float c = (s - 1) * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 0.25f) + 0.18f;
                FillCircle(buf, s, c + Mathf.Cos(a) * 58f, c + Mathf.Sin(a) * 58f, i % 2 == 0 ? 2.8f : 1.9f, new Color32(255, 255, 255, 245));
            }
            return _brushRing = Bake(buf, s, s, "ProcArt_StreetRing");
        }

        public static Sprite GetInkSplatterSprite()
        {
            if (_splatter != null) return _splatter;
            const int s = 128;
            var buf = FillAlpha(s, (dx, dy, d) =>
            {
                if (d > 56f) return 0f;
                float ang = Mathf.Atan2(dy, dx);
                float r = 21f + 22f * Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 4f + 0.2f)), 1.55f) + 4.5f * Mathf.Sin(ang * 3f);
                return r - d > -1.4f ? Mathf.Clamp01((r - d + 1.4f) / 2.2f) : 0f;
            });
            float c = (s - 1) * 0.5f;
            Vector3[] drops = { new Vector3(45, 18, 5.2f), new Vector3(-43, 26, 4.6f), new Vector3(-34, -39, 5.6f), new Vector3(35, -37, 4.2f), new Vector3(4, 49, 3.8f), new Vector3(-6, -49, 3.6f) };
            for (int i = 0; i < drops.Length; i++)
                FillCircle(buf, s, c + drops[i].x, c + drops[i].y, drops[i].z, new Color32(255, 255, 255, 250));
            return _splatter = Bake(buf, s, s, "ProcArt_GraffitiPop");
        }

        public static Sprite GetComicPanelSprite() => _panel ?? (_panel = Build9Slice("ProcArt_ComicPanel9", 14f, 5f, 5f, 235, new Vector4(22f, 25f, 25f, 22f), false));
        public static Sprite GetComicButtonSprite() => _button ?? (_button = Build9Slice("ProcArt_ComicButton9", 15f, 4f, 5f, 240, new Vector4(22f, 26f, 24f, 22f), true));

        public static Sprite GetComicBarFillSprite()
        {
            if (_barFill != null) return _barFill;
            const int w = 64, h = 32;
            var buf = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float vn = y / (float)(h - 1), v = ((x + y) / 8) % 2 == 0 ? 252f : 226f;
                byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(vn > 0.72f ? 255f : (vn < 0.22f ? v * 0.80f : v)), 0, 255);
                buf[y * w + x] = new Color32(c, c, c, 255);
            }
            return _barFill = Bake(buf, w, h, "ProcArt_ComicBarFill", FilterMode.Bilinear, TextureWrapMode.Repeat, 64f);
        }

        public static Sprite GetHalftoneTileSprite()
        {
            if (_halftone != null) return _halftone;
            const int s = 32;
            var buf = new Color32[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Min(Mathf.Sqrt(Sq((x % 16) - 7.5f) + Sq((y % 16) - 7.5f)),
                    Mathf.Sqrt(Sq(((x + 8) % 16) - 7.5f) + Sq(((y + 8) % 16) - 7.5f)));
                if (d < 2.8f) buf[y * s + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(2.8f - d) * 28f));
            }
            return _halftone = Bake(buf, s, s, "ProcArt_HalftoneTile", FilterMode.Bilinear, TextureWrapMode.Repeat, 32f);
        }

        public static Sprite GetShape(PlaceholderShape shape, Color bodyColor, Color accentColor)
        {
            var key = new ShapeKey { Shape = shape, Body = (Color32)bodyColor, Accent = (Color32)accentColor };
            if (ShapeCache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            var buf = new Color32[TexSize * TexSize];
            bool dia = shape == PlaceholderShape.Diamond;
            FillShape(buf, dia, 24, key.Body);
            FillShape(buf, dia, 12, key.Accent);
            FillCircle(buf, TexSize, dia ? 26f : 23f, dia ? 39f : 41f, dia ? 3f : 4.5f, HighlightColor, true);
            ApplyOutline(buf, 2, InkColor);
            return ShapeCache[key] = Bake(buf, TexSize, TexSize, $"ProcArt_{shape}");
        }

        private static Sprite Build9Slice(string name, float radius, float sx, float sy, byte shA, Vector4 border, bool isBtn)
        {
            const int s = 96;
            const float bw = 4.2f;
            var buf = new Color32[s * s];
            float minX = 1f, maxX = s - 1f - sx, minY = 1f + sy, maxY = s - 1f;
            float cx = (minX + maxX) * 0.5f, cy = (minY + maxY) * 0.5f, hw = (maxX - minX) * 0.5f, hh = (maxY - minY) * 0.5f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dMain = BoxSdf(x - cx, y - cy, hw, hh, radius), dSh = BoxSdf(x - (cx + sx), y - (cy - sy), hw, hh, radius);
                if (dMain <= 0.6f)
                {
                    if (dMain >= -bw) buf[y * s + x] = new Color32(10, 12, 18, (byte)(255f * Mathf.Clamp01(0.6f - dMain)));
                    else
                    {
                        float vn = Mathf.Clamp01(Mathf.InverseLerp(minY + bw, maxY - bw, y));
                        if (!isBtn) { byte g = vn > 0.88f ? (byte)255 : (byte)Mathf.RoundToInt(Mathf.Lerp(232f, 255f, vn)); buf[y * s + x] = new Color32(g, g, 255, 255); }
                        else if (vn < 0.17f) buf[y * s + x] = new Color32(172, 178, 194, 255);
                        else if (vn > 0.78f && dMain < -(bw + 2.5f)) buf[y * s + x] = White;
                        else { byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(226f, 246f, vn)); buf[y * s + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 6), 255); }
                    }
                }
                else if (dSh <= 0.6f) buf[y * s + x] = new Color32(8, 10, 16, (byte)(shA * Mathf.Clamp01(0.6f - dSh)));
            }
            return Bake(buf, s, s, name, FilterMode.Bilinear, TextureWrapMode.Clamp, 100f, border);
        }

        private static Color32[] FillAlpha(int s, Func<float, float, float, float> fn)
        {
            var buf = new Color32[s * s];
            float c = (s - 1) * 0.5f;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float a = fn(x - c, y - c, Mathf.Sqrt(Sq(x - c) + Sq(y - c)));
                if (a > 0f) buf[y * s + x] = new Color32(255, 255, 255, (byte)Mathf.Clamp(a * 255f, 0f, 255f));
            }
            return buf;
        }

        private static Sprite BakeAlpha(int s, string name, Func<float, float, float, float> fn) => Bake(FillAlpha(s, fn), s, s, name);
        private static float BoxSdf(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r), qy = Mathf.Abs(py) - (by - r);
            return Mathf.Sqrt(Sq(Mathf.Max(qx, 0f)) + Sq(Mathf.Max(qy, 0f))) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }
        private static float Sq(float v) => v * v;

        private static void FillShape(Color32[] buf, bool diamond, int r, Color32 col)
        {
            if (!diamond) { FillCircle(buf, TexSize, 32f, 32f, r, col, true); return; }
            for (int y = 32 - r; y <= 32 + r; y++)
            for (int x = 32 - r; x <= 32 + r; x++)
                if (Mathf.Abs(x - 32) + Mathf.Abs(y - 32) <= r) Blend(ref buf[y * TexSize + x], col);
        }

        private static void FillCircle(Color32[] buf, int s, float cx, float cy, float r, Color32 col, bool hard = false)
        {
            float pad = hard ? 0f : 1f;
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - r - pad)); y <= Mathf.Min(s - 1, Mathf.CeilToInt(cy + r + pad)); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - r - pad)); x <= Mathf.Min(s - 1, Mathf.CeilToInt(cx + r + pad)); x++)
            {
                float d = Mathf.Sqrt(Sq(x - cx) + Sq(y - cy));
                if (hard) { if (d <= r) Blend(ref buf[y * s + x], col); }
                else if (d <= r + 1f) Blend(ref buf[y * s + x], new Color32(col.r, col.g, col.b, (byte)(col.a * Mathf.Clamp01((r + 0.6f - d) / 1.2f))));
            }
        }

        private static void ApplyOutline(Color32[] buf, int t, Color32 outline)
        {
            var copy = (Color32[])buf.Clone();
            for (int y = 0; y < TexSize; y++)
            for (int x = 0; x < TexSize; x++)
                if (copy[y * TexSize + x].a <= 12)
                    for (int oy = -t; oy <= t; oy++)
                    for (int ox = -t; ox <= t; ox++)
                        if (ox * ox + oy * oy <= t * t && x + ox >= 0 && x + ox < TexSize && y + oy >= 0 && y + oy < TexSize && copy[(y + oy) * TexSize + x + ox].a > 128)
                        { buf[y * TexSize + x] = outline; oy = t + 1; break; }
        }

        private static void Blend(ref Color32 dst, Color32 src)
        {
            if (src.a == 255) { dst = src; return; }
            if (src.a == 0) return;
            float a = src.a / 255f, inv = 1f - a;
            dst = new Color32(
                (byte)Mathf.Clamp(src.r * a + dst.r * inv, 0, 255), (byte)Mathf.Clamp(src.g * a + dst.g * inv, 0, 255),
                (byte)Mathf.Clamp(src.b * a + dst.b * inv, 0, 255), (byte)Mathf.Max(dst.a, src.a));
        }

        private static Sprite Bake(Color32[] px, int w, int h, string name, FilterMode fm = FilterMode.Bilinear,
            TextureWrapMode wm = TextureWrapMode.Clamp, float ppu = 0f, Vector4? border = null)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = fm, wrapMode = wm, name = name };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            float usePpu = ppu > 0f ? ppu : w;
            var sp = border.HasValue
                ? Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), usePpu, 0, SpriteMeshType.FullRect, border.Value)
                : Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), usePpu);
            sp.name = name;
            return sp;
        }
    }
}
