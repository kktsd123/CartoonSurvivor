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
            public Color32 Body;
            public Color32 Accent;

            public bool Equals(ShapeKey other)
            {
                return Shape == other.Shape
                    && Body.r == other.Body.r && Body.g == other.Body.g && Body.b == other.Body.b && Body.a == other.Body.a
                    && Accent.r == other.Accent.r && Accent.g == other.Accent.g && Accent.b == other.Accent.b && Accent.a == other.Accent.a;
            }

            public override bool Equals(object obj) => obj is ShapeKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = (int)Shape * 397;
                    h = (h * 397) ^ (Body.r | (Body.g << 8) | (Body.b << 16) | (Body.a << 24));
                    h = (h * 397) ^ (Accent.r | (Accent.g << 8) | (Accent.b << 16) | (Accent.a << 24));
                    return h;
                }
            }
        }

        private const int TexSize = 64;
        private static readonly Color32 InkColor = new Color32(24, 24, 34, 255);
        private static readonly Color32 HighlightColor = new Color32(255, 255, 255, 110);

        private static readonly Dictionary<ShapeKey, Sprite> ShapeCache = new Dictionary<ShapeKey, Sprite>();
        private static Sprite _rectSprite;
        private static Sprite _circleSprite;
        private static Sprite _glowSprite;
        private static Sprite _ringSprite;
        private static Sprite _starSprite;
        private static Sprite _inkBrushRingSprite;
        private static Sprite _inkSplatterSprite;
        private static Sprite _comicPanelSprite;
        private static Sprite _comicButtonSprite;
        private static Sprite _comicBarFillSprite;
        private static Sprite _halftoneTileSprite;

        public static Sprite GetRectSprite()
        {
            if (_rectSprite != null) return _rectSprite;

            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ProcArt_Rect"
            };
            var px = new Color32[16];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);

            _rectSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            _rectSprite.name = "ProcArt_Rect";
            return _rectSprite;
        }

        public static Sprite GetCircleSprite()
        {
            if (_circleSprite != null) return _circleSprite;

            var buf = new Color32[TexSize * TexSize];
            FillCircle(buf, 32f, 32f, 29f, new Color32(255, 255, 255, 255));
            _circleSprite = BakeSprite(buf, "ProcArt_Circle", FilterMode.Bilinear);
            return _circleSprite;
        }

        public static Sprite GetGlowSprite()
        {
            if (_glowSprite != null) return _glowSprite;

            var buf = new Color32[TexSize * TexSize];
            float cx = (TexSize - 1) * 0.5f;
            float maxR = TexSize * 0.48f;

            for (int y = 0; y < TexSize; y++)
            {
                int row = y * TexSize;
                float dy = y - cx;
                for (int x = 0; x < TexSize; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= maxR) continue;
                    float n = 1f - dist / maxR;
                    byte a = (byte)Mathf.Clamp(Mathf.Pow(n, 2.15f) * 255f, 0f, 255f);
                    buf[row + x] = new Color32(255, 255, 255, a);
                }
            }

            _glowSprite = BakeSprite(buf, "ProcArt_Glow", FilterMode.Bilinear);
            return _glowSprite;
        }

        public static Sprite GetRingSprite()
        {
            if (_ringSprite != null) return _ringSprite;

            var buf = new Color32[TexSize * TexSize];
            float cx = (TexSize - 1) * 0.5f;
            float ringR = 26.5f;
            float halfBand = 3.2f;

            for (int y = 0; y < TexSize; y++)
            {
                int row = y * TexSize;
                float dy = y - cx;
                for (int x = 0; x < TexSize; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float diff = Mathf.Abs(dist - ringR);
                    if (diff >= halfBand * 1.9f) continue;

                    float alpha = diff <= halfBand * 0.55f
                        ? 1f
                        : Mathf.Clamp01(1f - (diff - halfBand * 0.55f) / (halfBand * 1.35f));
                    byte a = (byte)Mathf.Clamp(Mathf.Pow(alpha, 1.4f) * 255f, 0f, 255f);
                    buf[row + x] = new Color32(255, 255, 255, a);
                }
            }

            _ringSprite = BakeSprite(buf, "ProcArt_Ring", FilterMode.Bilinear);
            return _ringSprite;
        }

        public static Sprite GetStarSprite()
        {
            if (_starSprite != null) return _starSprite;

            var buf = new Color32[TexSize * TexSize];
            float cx = (TexSize - 1) * 0.5f;
            float maxR = 29f;

            for (int y = 0; y < TexSize; y++)
            {
                int row = y * TexSize;
                float dy = Mathf.Abs(y - cx);
                for (int x = 0; x < TexSize; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist >= maxR) continue;

                    // 4-point crisp cartoon starburst: bright spikes along X/Y axes + radiant core
                    float spikeX = Mathf.Max(0f, 1f - dx / maxR) * Mathf.Max(0f, 1f - dy / (4.5f + (1f - dx / maxR) * 6f));
                    float spikeY = Mathf.Max(0f, 1f - dy / maxR) * Mathf.Max(0f, 1f - dx / (4.5f + (1f - dy / maxR) * 6f));
                    float core = Mathf.Max(0f, 1f - dist / 11f);
                    float val = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(spikeX, spikeY) * 1.25f));
                    if (val <= 0.02f) continue;

                    byte a = (byte)Mathf.Clamp(Mathf.Pow(val, 0.85f) * 255f, 0f, 255f);
                    buf[row + x] = new Color32(255, 255, 255, a);
                }
            }

            _starSprite = BakeSprite(buf, "ProcArt_Star", FilterMode.Bilinear);
            return _starSprite;
        }

        /// <summary>
        /// American Street Comic / Graffiti Neon shockwave ring: crisp segmented geometric ring
        /// with sharp outer comic notches and inner highlight arc (no calligraphy brush wash).
        /// </summary>
        public static Sprite GetInkBrushRingSprite()
        {
            if (_inkBrushRingSprite != null) return _inkBrushRingSprite;

            const int size = 128;
            var buf = new Color32[size * size];
            float cx = (size - 1) * 0.5f;

            // 1. Crisp geometric street-arcade double energy ring with dynamic speed-arc breaks
            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                float dy = y - cx;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist < 34f || dist > 62f) continue;

                    float angle = Mathf.Atan2(dy, dx);
                    // Crisp main neon ring at R=50 + thin inner accent arc at R=41
                    float mainDiff = Mathf.Abs(dist - 50.5f);
                    float mainHalf = 4.4f + 1.1f * Mathf.Cos(angle * 4f);
                    float mainAlpha = Mathf.Clamp01(1f - Mathf.Max(0f, mainDiff - (mainHalf - 1.2f)) / 1.5f);

                    // 4 clean geometric comic-speed notch gaps along the outer band
                    float sector = Mathf.Abs(Mathf.Sin(angle * 2f + 0.35f));
                    if (sector < 0.14f) mainAlpha *= 0.25f;

                    float innerDiff = Mathf.Abs(dist - 40.5f);
                    float innerAlpha = Mathf.Clamp01(1f - Mathf.Max(0f, innerDiff - 1.0f) / 1.3f) * 0.72f;
                    // Alternating dashed neon segments on inner ring
                    if (Mathf.Sin(angle * 6f) < -0.1f) innerAlpha = 0f;

                    float alpha = Mathf.Clamp01(Mathf.Max(mainAlpha, innerAlpha));
                    if (alpha > 0.04f)
                    {
                        byte a = (byte)Mathf.Clamp(alpha * 255f, 0f, 255f);
                        buf[row + x] = new Color32(255, 255, 255, a);
                    }
                }
            }

            // 2. Crisp geometric comic pop-dots around the outer perimeter
            for (int i = 0; i < 8; i++)
            {
                float a = i * (Mathf.PI * 0.25f) + 0.18f;
                float fx = cx + Mathf.Cos(a) * 58.0f;
                float fy = cx + Mathf.Sin(a) * 58.0f;
                FillCircleSized(buf, size, fx, fy, (i % 2 == 0) ? 2.8f : 1.9f, new Color32(255, 255, 255, 245));
            }

            _inkBrushRingSprite = BakeSprite(buf, size, "ProcArt_StreetRing", FilterMode.Bilinear);
            return _inkBrushRingSprite;
        }

        /// <summary>
        /// American Street Graffiti paint-spray & comic-pop starburst sprite (vibrant when tinted).
        /// </summary>
        public static Sprite GetInkSplatterSprite()
        {
            if (_inkSplatterSprite != null) return _inkSplatterSprite;

            const int size = 128;
            var buf = new Color32[size * size];
            float cx = (size - 1) * 0.5f;

            // 1. Sharp 8-spike comic-pop starburst / street graffiti splash core
            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                float dy = y - cx;
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > 56f) continue;

                    float angle = Mathf.Atan2(dy, dx);
                    float spikes = Mathf.Abs(Mathf.Cos(angle * 4f + 0.2f));
                    float radius = 21f + 22f * Mathf.Pow(spikes, 1.55f) + 4.5f * Mathf.Sin(angle * 3f);

                    float edge = radius - dist;
                    if (edge <= -1.4f) continue;

                    float alpha = Mathf.Clamp01((edge + 1.4f) / 2.2f);
                    byte a = (byte)Mathf.Clamp(alpha * 255f, 0f, 255f);
                    buf[row + x] = new Color32(255, 255, 255, a);
                }
            }

            // 2. Clean circular street-graffiti spray dots around the pop core
            Vector3[] drops =
            {
                new Vector3(cx + 45f, cx + 18f, 5.2f),
                new Vector3(cx - 43f, cx + 26f, 4.6f),
                new Vector3(cx - 34f, cx - 39f, 5.6f),
                new Vector3(cx + 35f, cx - 37f, 4.2f),
                new Vector3(cx + 4f,  cx + 49f, 3.8f),
                new Vector3(cx - 6f,  cx - 49f, 3.6f)
            };

            for (int i = 0; i < drops.Length; i++)
            {
                FillCircleSized(buf, size, drops[i].x, drops[i].y, drops[i].z, new Color32(255, 255, 255, 250));
            }

            _inkSplatterSprite = BakeSprite(buf, size, "ProcArt_GraffitiPop", FilterMode.Bilinear);
            return _inkSplatterSprite;
        }

        /// <summary>
        /// 9-sliced American Street Comic panel: rounded white tintable interior + subtle top sheen
        /// + thick pure-black ink outline + hard-edge bottom-right comic drop shadow.
        /// </summary>
        public static Sprite GetComicPanelSprite()
        {
            if (_comicPanelSprite != null) return _comicPanelSprite;

            const int size = 96;
            var buf = new Color32[size * size];
            const float radius = 14f;
            const float border = 4.2f;
            const float shadowX = 5f;
            const float shadowY = 5f;

            // Main box sits inside [0 .. size-shadowX] x [shadowY .. size]
            float minX = 1f, maxX = size - 1f - shadowX;
            float minY = 1f + shadowY, maxY = size - 1f;
            float cx = (minX + maxX) * 0.5f;
            float cy = (minY + maxY) * 0.5f;
            float halfW = (maxX - minX) * 0.5f;
            float halfH = (maxY - minY) * 0.5f;

            var blackInk = new Color32(10, 12, 18, 255);
            var shadowCol = new Color32(8, 10, 16, 235);

            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    float dMain = RoundedBoxSdf(x - cx, y - cy, halfW, halfH, radius);
                    float dShadow = RoundedBoxSdf(x - (cx + shadowX), y - (cy - shadowY), halfW, halfH, radius);

                    if (dMain <= 0.6f)
                    {
                        float aa = Mathf.Clamp01(0.6f - dMain);
                        if (dMain >= -border)
                        {
                            buf[row + x] = new Color32(blackInk.r, blackInk.g, blackInk.b, (byte)(255f * aa));
                        }
                        else
                        {
                            // Subtle vertical comic shading (brighter top, slightly grounded bottom)
                            float vNorm = Mathf.InverseLerp(minY + border, maxY - border, y);
                            byte shade = (byte)Mathf.RoundToInt(Mathf.Lerp(232f, 255f, Mathf.Clamp01(vNorm)));
                            // Subtle corner inner highlight near top edge
                            if (vNorm > 0.88f) shade = 255;
                            buf[row + x] = new Color32(shade, shade, 255, 255);
                        }
                    }
                    else if (dShadow <= 0.6f)
                    {
                        float aa = Mathf.Clamp01(0.6f - dShadow);
                        buf[row + x] = new Color32(shadowCol.r, shadowCol.g, shadowCol.b, (byte)(shadowCol.a * aa));
                    }
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "ProcArt_ComicPanel9"
            };
            tex.SetPixels32(buf);
            tex.Apply(false, true);
            _comicPanelSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(22f, 25f, 25f, 22f));
            _comicPanelSprite.name = "ProcArt_ComicPanel9";
            return _comicPanelSprite;
        }

        /// <summary>
        /// 9-sliced Brawl-Stars style chunky tactile comic button: glossy top highlight strip,
        /// 3D darker bottom bevel lip, thick black ink outline, and crisp comic drop shadow.
        /// </summary>
        public static Sprite GetComicButtonSprite()
        {
            if (_comicButtonSprite != null) return _comicButtonSprite;

            const int size = 96;
            var buf = new Color32[size * size];
            const float radius = 15f;
            const float border = 4.2f;
            const float shadowX = 4f;
            const float shadowY = 5f;

            float minX = 1f, maxX = size - 1f - shadowX;
            float minY = 1f + shadowY, maxY = size - 1f;
            float cx = (minX + maxX) * 0.5f;
            float cy = (minY + maxY) * 0.5f;
            float halfW = (maxX - minX) * 0.5f;
            float halfH = (maxY - minY) * 0.5f;

            var blackInk = new Color32(10, 12, 18, 255);
            var shadowCol = new Color32(8, 10, 16, 240);

            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    float dMain = RoundedBoxSdf(x - cx, y - cy, halfW, halfH, radius);
                    float dShadow = RoundedBoxSdf(x - (cx + shadowX), y - (cy - shadowY), halfW, halfH, radius);

                    if (dMain <= 0.6f)
                    {
                        float aa = Mathf.Clamp01(0.6f - dMain);
                        if (dMain >= -border)
                        {
                            buf[row + x] = new Color32(blackInk.r, blackInk.g, blackInk.b, (byte)(255f * aa));
                        }
                        else
                        {
                            float innerMinY = minY + border;
                            float innerMaxY = maxY - border;
                            float vNorm = Mathf.InverseLerp(innerMinY, innerMaxY, y);

                            if (vNorm < 0.17f)
                            {
                                // Chunky 3D bottom lip bevel (auto-darkens any button tint)
                                buf[row + x] = new Color32(172, 178, 194, 255);
                            }
                            else if (vNorm > 0.78f && dMain < -(border + 2.5f))
                            {
                                // Bright glossy arcade top sheen bar
                                buf[row + x] = new Color32(255, 255, 255, 255);
                            }
                            else
                            {
                                byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(226f, 246f, vNorm));
                                buf[row + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 6), 255);
                            }
                        }
                    }
                    else if (dShadow <= 0.6f)
                    {
                        float aa = Mathf.Clamp01(0.6f - dShadow);
                        buf[row + x] = new Color32(shadowCol.r, shadowCol.g, shadowCol.b, (byte)(shadowCol.a * aa));
                    }
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "ProcArt_ComicButton9"
            };
            tex.SetPixels32(buf);
            tex.Apply(false, true);
            _comicButtonSprite = Sprite.Create(
                tex,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(22f, 26f, 24f, 22f));
            _comicButtonSprite.name = "ProcArt_ComicButton9";
            return _comicButtonSprite;
        }

        /// <summary>
        /// Glossy comic striped fill texture for HP/EXP/Boss bars.
        /// </summary>
        public static Sprite GetComicBarFillSprite()
        {
            if (_comicBarFillSprite != null) return _comicBarFillSprite;

            const int w = 64, h = 32;
            var buf = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float vNorm = y / (float)(h - 1);
                for (int x = 0; x < w; x++)
                {
                    bool stripe = ((x + y) / 8) % 2 == 0;
                    float baseVal = stripe ? 252f : 226f;
                    if (vNorm > 0.72f) baseVal = 255f;
                    else if (vNorm < 0.22f) baseVal *= 0.80f;
                    byte c = (byte)Mathf.Clamp(Mathf.RoundToInt(baseVal), 0, 255);
                    buf[row + x] = new Color32(c, c, c, 255);
                }
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                name = "ProcArt_ComicBarFill"
            };
            tex.SetPixels32(buf);
            tex.Apply(false, true);
            _comicBarFillSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 64f);
            _comicBarFillSprite.name = "ProcArt_ComicBarFill";
            return _comicBarFillSprite;
        }

        /// <summary>
        /// Repeating Spider-Verse / street-comic Ben-Day halftone dot pattern for subtle UI backdrops.
        /// </summary>
        public static Sprite GetHalftoneTileSprite()
        {
            if (_halftoneTileSprite != null) return _halftoneTileSprite;

            const int size = 32;
            var buf = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                int row = y * size;
                for (int x = 0; x < size; x++)
                {
                    // Staggered Ben-Day dot grid (16px pitch)
                    float gx = (x % 16) - 7.5f;
                    float gy = (y % 16) - 7.5f;
                    float d1 = Mathf.Sqrt(gx * gx + gy * gy);

                    float gx2 = ((x + 8) % 16) - 7.5f;
                    float gy2 = ((y + 8) % 16) - 7.5f;
                    float d2 = Mathf.Sqrt(gx2 * gx2 + gy2 * gy2);

                    float d = Mathf.Min(d1, d2);
                    if (d < 2.8f)
                    {
                        float aa = Mathf.Clamp01((2.8f - d) / 1.0f);
                        buf[row + x] = new Color32(255, 255, 255, (byte)(aa * 28f));
                    }
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
                name = "ProcArt_HalftoneTile"
            };
            tex.SetPixels32(buf);
            tex.Apply(false, true);
            _halftoneTileSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
            _halftoneTileSprite.name = "ProcArt_HalftoneTile";
            return _halftoneTileSprite;
        }

        private static float RoundedBoxSdf(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            float outLen = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outLen + inDist - r;
        }

        public static Sprite GetShape(PlaceholderShape shape, Color bodyColor, Color accentColor)
        {
            var key = new ShapeKey
            {
                Shape = shape,
                Body = (Color32)bodyColor,
                Accent = (Color32)accentColor
            };

            if (ShapeCache.TryGetValue(key, out Sprite cached) && cached != null)
            {
                return cached;
            }

            var buf = new Color32[TexSize * TexSize];
            Color32 body = key.Body;
            Color32 accent = key.Accent;

            // Real artwork in Resources/Art/ covers hero, enemies, bosses, projectiles, and crates;
            // keep Diamond (ExpOrb) + cartoon circle fallback for ultra-light WeChat build footprint.
            if (shape == PlaceholderShape.Diamond)
            {
                DrawDiamond(buf, body, accent);
            }
            else
            {
                DrawCartoonCircle(buf, body, accent);
            }

            ApplyCartoonOutline(buf, 2, InkColor);
            Sprite sprite = BakeSprite(buf, $"ProcArt_{shape}", FilterMode.Bilinear);
            ShapeCache[key] = sprite;
            return sprite;
        }

        private static void DrawDiamond(Color32[] buf, Color32 body, Color32 accent)
        {
            FillDiamond(buf, 32, 32, 24, 24, body);
            FillDiamond(buf, 32, 32, 12, 12, accent);
            FillCircle(buf, 26f, 39f, 3f, HighlightColor);
        }

        private static void DrawCartoonCircle(Color32[] buf, Color32 body, Color32 accent)
        {
            FillCircle(buf, 32f, 32f, 24f, body);
            FillCircle(buf, 32f, 32f, 12f, accent);
            FillCircle(buf, 23f, 41f, 4.5f, HighlightColor);
        }

        private static void FillCircle(Color32[] buf, float cx, float cy, float radius, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius));
            int x1 = Mathf.Min(TexSize - 1, Mathf.CeilToInt(cx + radius));
            int y1 = Mathf.Min(TexSize - 1, Mathf.CeilToInt(cy + radius));
            float r2 = radius * radius;

            for (int py = y0; py <= y1; py++)
            {
                int row = py * TexSize;
                float dy = py - cy;
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px - cx;
                    if (dx * dx + dy * dy <= r2)
                    {
                        BlendPixel(ref buf[row + px], col);
                    }
                }
            }
        }

        private static void FillDiamond(Color32[] buf, int cx, int cy, int rx, int ry, Color32 col)
        {
            int x0 = Mathf.Max(0, cx - rx);
            int y0 = Mathf.Max(0, cy - ry);
            int x1 = Mathf.Min(TexSize - 1, cx + rx);
            int y1 = Mathf.Min(TexSize - 1, cy + ry);

            for (int py = y0; py <= y1; py++)
            {
                int row = py * TexSize;
                float ny = Mathf.Abs(py - cy) / (float)ry;
                for (int px = x0; px <= x1; px++)
                {
                    float nx = Mathf.Abs(px - cx) / (float)rx;
                    if (nx + ny <= 1f)
                    {
                        BlendPixel(ref buf[row + px], col);
                    }
                }
            }
        }

        private static void ApplyCartoonOutline(Color32[] buf, int thickness, Color32 outlineColor)
        {
            var copy = new Color32[buf.Length];
            Array.Copy(buf, copy, buf.Length);
            int t2 = thickness * thickness;

            for (int y = 0; y < TexSize; y++)
            {
                int row = y * TexSize;
                for (int x = 0; x < TexSize; x++)
                {
                    if (copy[row + x].a > 12) continue;

                    bool nearOpaque = false;
                    for (int oy = -thickness; oy <= thickness && !nearOpaque; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= TexSize) continue;
                        int nRow = ny * TexSize;
                        for (int ox = -thickness; ox <= thickness; ox++)
                        {
                            if (ox * ox + oy * oy > t2) continue;
                            int nx = x + ox;
                            if (nx < 0 || nx >= TexSize) continue;
                            if (copy[nRow + nx].a > 128)
                            {
                                nearOpaque = true;
                                break;
                            }
                        }
                    }

                    if (nearOpaque)
                    {
                        buf[row + x] = outlineColor;
                    }
                }
            }
        }

        private static void BlendPixel(ref Color32 dst, Color32 src)
        {
            if (src.a == 255)
            {
                dst = src;
                return;
            }
            if (src.a == 0) return;

            float a = src.a / 255f;
            float inv = 1f - a;
            dst = new Color32(
                (byte)Mathf.Clamp(src.r * a + dst.r * inv, 0, 255),
                (byte)Mathf.Clamp(src.g * a + dst.g * inv, 0, 255),
                (byte)Mathf.Clamp(src.b * a + dst.b * inv, 0, 255),
                (byte)Mathf.Clamp(Mathf.Max(dst.a, src.a), 0, 255));
        }

        private static void FillCircleSized(Color32[] buf, int size, float cx, float cy, float radius, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1f));
            int x1 = Mathf.Min(size - 1, Mathf.CeilToInt(cx + radius + 1f));
            int y1 = Mathf.Min(size - 1, Mathf.CeilToInt(cy + radius + 1f));

            for (int py = y0; py <= y1; py++)
            {
                int row = py * size;
                float dy = py - cy;
                for (int px = x0; px <= x1; px++)
                {
                    float dx = px - cx;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > radius + 1f) continue;
                    float aa = Mathf.Clamp01((radius + 0.6f - d) / 1.2f);
                    var c = new Color32(col.r, col.g, col.b, (byte)(col.a * aa));
                    BlendPixel(ref buf[row + px], c);
                }
            }
        }

        private static Sprite BakeSprite(Color32[] pixels, string spriteName, FilterMode filterMode)
        {
            return BakeSprite(pixels, TexSize, spriteName, filterMode);
        }

        private static Sprite BakeSprite(Color32[] pixels, int size, string spriteName, FilterMode filterMode)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = filterMode,
                wrapMode = TextureWrapMode.Clamp,
                name = spriteName
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);

            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.name = spriteName;
            return sprite;
        }
    }
}
