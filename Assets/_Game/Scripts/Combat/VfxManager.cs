using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// 100% pooled American Street Comic / Graffiti Neon VFX manager
    /// (neon arcade shockwave rings, comic-pop starbursts & spray splatters, bright muzzle flashes,
    /// double-outlined electric lightning arcs, chromatic neon dash afterimages, colorful graffiti
    /// ground spray decals, level-up novas, and screen-clear neon waves).
    /// Zero GC allocations during combat, WeChat Mini Game & WebGL safe.
    /// </summary>
    public class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }

        private const string PiecePoolKey = "Vfx.Piece";
        private const int MaxActiveDecals = 24;

        private static readonly Color ComicOutline = new Color(0.08f, 0.05f, 0.18f, 0.88f);
        private static readonly Color StreetCyan = new Color(0.16f, 0.94f, 1.0f, 0.96f);
        private static readonly Color StreetMagenta = new Color(1.0f, 0.22f, 0.72f, 0.96f);
        private static readonly Color StreetGold = new Color(1.0f, 0.88f, 0.18f, 0.98f);

        private readonly List<VfxPiece> _activePieces = new List<VfxPiece>();
        private readonly List<VfxPiece> _activeDecals = new List<VfxPiece>();
        private int _trailCounter;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ClearAll()
        {
            for (int i = _activePieces.Count - 1; i >= 0; i--)
            {
                if (_activePieces[i] != null)
                {
                    _activePieces[i].ReleaseNow();
                }
            }
            _activePieces.Clear();
            _activeDecals.Clear();
        }

        /// <summary>
        /// Layered calligraphy ink-brush shockwave: outer bold black rotating ink brush ring
        /// + inner neon brush ring + subtle glow + 4 flying black ink splatter droplets.
        /// </summary>
        public void SpawnShockwave(Vector3 pos, float maxRadius, Color color, float duration = 0.35f)
        {
            SoundManager.Instance?.PlayShockwave();
            SpawnShockwaveInternal(pos, maxRadius, color, duration, false, true);
        }

        /// <summary>
        /// Mixes 50% bold black/ink-navy comic ink splatters + 50% bright neon starburst/splatter highlights.
        /// </summary>
        public void SpawnBurstSparks(Vector3 pos, Color color, int count = 8, float speed = 5.5f, float lifetime = 0.32f)
        {
            SpawnBurstSparksInternal(pos, color, count, speed, lifetime, false);
        }

        /// <summary>
        /// Directional comic hit-impact pop (white-hot flash star right on contact + flying hit sparks).
        /// </summary>
        public void SpawnHitImpact(Vector3 pos, Vector2 hitDir, Color color, bool isCrit)
        {
            Vector2 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Random.insideUnitCircle.normalized;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            // Crisp white-hot overbright flash star right on the hit point (pops on every sprite color!)
            VfxPiece flash = AcquirePiece();
            flash.InitFlash(
                pos,
                ProceduralArt.GetStarSprite(),
                isCrit ? new Color(1f, 0.96f, 0.58f, 0.98f) : new Color(1f, 1f, 1f, 0.92f),
                Vector3.one * (isCrit ? 0.65f : 0.42f),
                Vector3.one * (isCrit ? 1.55f : 0.95f),
                angle + Random.Range(-25f, 25f),
                isCrit ? 0.11f : 0.075f,
                79,
                Random.Range(-240f, 240f),
                false);

            // Directional comic impact slash streak along hit vector
            VfxPiece slash = AcquirePiece();
            slash.InitFlash(
                pos + (Vector3)(dir * 0.18f),
                ProceduralArt.GetStarSprite(),
                isCrit ? StreetGold : color,
                new Vector3(isCrit ? 1.05f : 0.68f, isCrit ? 0.34f : 0.22f, 1f),
                new Vector3(isCrit ? 1.75f : 1.10f, 0.08f, 1f),
                angle,
                isCrit ? 0.12f : 0.085f,
                77,
                0f,
                false);

            // Directional sparks blasting away from the shot
            int sparkCount = isCrit ? 7 : 3;
            Sprite star = ProceduralArt.GetStarSprite();
            Sprite pop = ProceduralArt.GetInkSplatterSprite();
            for (int i = 0; i < sparkCount; i++)
            {
                float spread = Random.Range(-48f, 48f) * Mathf.Deg2Rad;
                float cos = Mathf.Cos(spread), sin = Mathf.Sin(spread);
                Vector2 sDir = new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
                float spd = (isCrit ? 7.6f : 5.4f) * Random.Range(0.7f, 1.35f);

                VfxPiece sp = AcquirePiece();
                sp.InitSpark(
                    pos,
                    (i % 2 == 0) ? star : pop,
                    (i == 0) ? Color.white : (isCrit ? StreetGold : color),
                    sDir * spd,
                    Random.Range(isCrit ? 0.26f : 0.18f, isCrit ? 0.48f : 0.34f),
                    Random.Range(0.14f, isCrit ? 0.28f : 0.22f),
                    Random.Range(-520f, 520f),
                    78,
                    false);
            }

            if (isCrit)
            {
                SpawnShockwaveInternal(pos, 1.10f, StreetGold, 0.20f, false, false);
            }
        }

        /// <summary>
        /// Pooled enemy knockback death-pop ghost: flashes bright white-gold, flies back spinning & shrinking!
        /// </summary>
        public void SpawnDeathPop(Vector3 pos, Vector3 scale, Sprite sprite, bool flipX, Vector2 knockbackDir)
        {
            if (sprite == null) return;
            Vector2 dir = knockbackDir.sqrMagnitude > 0.001f
                ? knockbackDir.normalized
                : new Vector2(Random.value < 0.5f ? -1f : 1f, Random.Range(0.2f, 0.7f)).normalized;

            VfxPiece pop = AcquirePiece();
            pop.InitDeathPop(
                pos,
                sprite,
                new Color(1f, 0.94f, 0.72f, 0.95f),
                scale * 1.12f,
                flipX,
                dir * Random.Range(5.8f, 8.6f) + Vector2.up * 1.4f,
                (dir.x >= 0f ? -1f : 1f) * Random.Range(420f, 680f),
                0.24f,
                46);
        }

        /// <summary>
        /// Small grounded cartoon footstep dust puff behind sprinting feet.
        /// </summary>
        public void SpawnFootDust(Vector3 pos)
        {
            VfxPiece dust = AcquirePiece();
            dust.InitFlash(
                pos + new Vector3(Random.Range(-0.12f, 0.12f), -0.42f, 0f),
                ProceduralArt.GetCircleSprite(),
                new Color(0.92f, 0.95f, 1f, 0.42f),
                Vector3.one * 0.18f,
                Vector3.one * 0.44f,
                0f,
                0.22f,
                6,
                0f,
                false);
        }

        /// <summary>
        /// Sharp neon comic-pop starburst muzzle flash + vivid street flare backing.
        /// </summary>
        public void SpawnMuzzleFlash(Vector3 pos, Vector2 dir, Color color)
        {
            float angle = dir.sqrMagnitude > 0.0001f
                ? Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg
                : 0f;

            VfxPiece popBack = AcquirePiece();
            popBack.InitFlash(
                pos,
                ProceduralArt.GetInkSplatterSprite(),
                new Color(color.r, color.g, color.b, 0.92f),
                new Vector3(0.42f, 0.42f, 1f),
                new Vector3(1.05f, 0.88f, 1f),
                angle + Random.Range(-22f, 22f),
                0.11f,
                73,
                Random.Range(-150f, 150f),
                false);

            VfxPiece star = AcquirePiece();
            star.InitFlash(
                pos,
                ProceduralArt.GetStarSprite(),
                Color.Lerp(color, Color.white, 0.70f),
                new Vector3(0.44f, 0.44f, 1f),
                new Vector3(0.96f, 0.72f, 1f),
                angle,
                0.095f,
                76,
                0f,
                false);

            VfxPiece glow = AcquirePiece();
            glow.InitFlash(
                pos,
                ProceduralArt.GetGlowSprite(),
                new Color(color.r, color.g, color.b, 0.68f),
                new Vector3(0.50f, 0.50f, 1f),
                new Vector3(1.18f, 1.18f, 1f),
                0f,
                0.11f,
                71,
                0f,
                false);
        }

        /// <summary>
        /// Thick dark-ink outer jagged stroke + electric neon inner bolt + white hot core + ink-brush impact ring.
        /// </summary>
        public void SpawnLightningArc(Vector3 from, Vector3 to, Color color, float duration = 0.22f)
        {
            Vector3 diff = to - from;
            float totalLen = diff.magnitude;
            if (totalLen < 0.05f)
            {
                return;
            }

            Vector3 dir = diff / totalLen;
            Vector3 perp = new Vector3(-dir.y, dir.x, 0f);
            int segments = Mathf.Clamp(Mathf.RoundToInt(totalLen * 1.4f), 3, 7);
            float jitterAmp = Mathf.Clamp(totalLen * 0.13f, 0.18f, 0.58f);

            Vector3 prev = from;
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                Vector3 next = Vector3.Lerp(from, to, t);
                if (i < segments)
                {
                    float offset = Random.Range(-jitterAmp, jitterAmp);
                    next += perp * offset;
                }

                // Crisp dark-comic rim -> electric neon body -> razor white core.
                SpawnBeamSegment(prev, next, ComicOutline, 0.34f, duration * 1.05f, 74);
                SpawnBeamSegment(prev, next, color, 0.25f, duration, 76);
                SpawnBeamSegment(prev, next, Color.white, 0.11f, duration * 0.85f, 78);
                prev = next;
            }

            SpawnShockwaveInternal(to, 1.15f, color, Mathf.Max(0.20f, duration), false, false);
            SpawnBurstSparksInternal(to, Color.Lerp(color, Color.white, 0.3f), 5, 4.6f, 0.24f, false);
        }

        /// <summary>
        /// Colossal full-screen Barrett orbital railgun mega-beam (dark comic outline -> blazing crimson -> gold -> hot white core + 4 shockwave rings along path).
        /// </summary>
        public void SpawnRailgunBeam(Vector3 origin, Vector2 dir, float length, float width, Color outerColor, float duration = 0.44f)
        {
            Vector2 norm = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            Vector3 end = origin + (Vector3)(norm * Mathf.Max(2f, length));

            SpawnBeamSegment(origin, end, ComicOutline, width * 1.18f, duration * 1.05f, 75);
            SpawnBeamSegment(origin, end, outerColor, width * 0.88f, duration, 77);
            SpawnBeamSegment(origin, end, StreetGold, width * 0.50f, duration * 0.90f, 79);
            SpawnBeamSegment(origin, end, Color.white, width * 0.24f, duration * 0.78f, 81);

            for (int i = 0; i < 4; i++)
            {
                float t = 0.12f + i * 0.25f;
                Vector3 ringPos = Vector3.Lerp(origin, end, t);
                SpawnShockwaveInternal(ringPos, 2.2f + i * 0.35f, i % 2 == 0 ? outerColor : StreetGold, duration * 0.85f, false, false);
                SpawnBurstSparksInternal(ringPos, StreetGold, 6, 7.2f, 0.34f, false);
            }
        }

        /// <summary>
        /// Vibrant Spider-Verse / street-neon chromatic dash afterimage (electric cyan ghost + hot-magenta pop spark).
        /// </summary>
        public void SpawnAfterimage(Vector3 pos, Vector3 scale, Sprite sprite, bool flipX)
        {
            if (sprite == null)
            {
                sprite = ProceduralArt.GetCircleSprite();
            }

            VfxPiece ghost = AcquirePiece();
            ghost.InitAfterimage(
                pos,
                sprite,
                new Color(StreetCyan.r, StreetCyan.g, StreetCyan.b, 0.66f),
                scale,
                flipX,
                0.24f,
                8);

            // Offset hot-magenta comic spark trailing the street dash.
            VfxPiece popFleck = AcquirePiece();
            Vector3 offset = new Vector3(Random.Range(-0.24f, 0.24f), Random.Range(-0.24f, 0.24f), 0f);
            popFleck.InitFlash(
                pos + offset,
                ProceduralArt.GetStarSprite(),
                new Color(StreetMagenta.r, StreetMagenta.g, StreetMagenta.b, 0.78f),
                Vector3.one * 0.34f,
                Vector3.one * 0.68f,
                Random.Range(0f, 360f),
                0.20f,
                7,
                Random.Range(-180f, 180f),
                false);
        }

        /// <summary>
        /// Epic black-ink brush burst ring + golden neon brush ring + 18 mixed black-ink & gold splatters.
        /// </summary>
        public void SpawnLevelUpNova(Vector3 pos)
        {
            Color gold = new Color(1f, 0.86f, 0.18f, 1f);
            Color cyan = new Color(0.24f, 0.96f, 1f, 1f);
            SpawnShockwaveInternal(pos, 5.6f, gold, 0.54f, true, false);
            SpawnShockwaveInternal(pos, 3.8f, cyan, 0.42f, true, false);
            SpawnBurstSparksInternal(pos, gold, 18, 7.5f, 0.56f, true);
        }

        /// <summary>
        /// Massive arena-sweeping bold black calligraphy brush ring + blazing cyan/magenta rings + 24 ink-and-neon splatters.
        /// </summary>
        public void SpawnScreenClearWave(Vector3 pos)
        {
            SoundManager.Instance?.PlayShockwave();
            Color cyan = new Color(0.20f, 0.96f, 1f, 1f);
            Color magenta = new Color(1f, 0.26f, 0.72f, 1f);
            Color gold = new Color(1f, 0.88f, 0.22f, 1f);

            SpawnShockwaveInternal(pos, 14.5f, cyan, 0.56f, false, false);
            SpawnShockwaveInternal(pos, 11.4f, magenta, 0.48f, false, false);
            SpawnShockwaveInternal(pos, 8.4f, gold, 0.38f, false, false);
            SpawnBurstSparksInternal(pos, cyan, 12, 9.6f, 0.46f, false);
            SpawnBurstSparksInternal(pos, magenta, 12, 8.2f, 0.42f, false);
        }

        /// <summary>
        /// Alternates crisp neon glow core with bright comic starburst flecks along projectile paths.
        /// </summary>
        public void SpawnTrailDot(Vector3 pos, Color color, float scale = 0.34f, float duration = 0.15f)
        {
            _trailCounter++;
            bool starPop = (_trailCounter % 3) == 0;

            VfxPiece dot = AcquirePiece();
            if (starPop)
            {
                dot.InitFlash(
                    pos,
                    ProceduralArt.GetStarSprite(),
                    Color.Lerp(color, Color.white, 0.45f),
                    Vector3.one * (scale * 0.90f),
                    Vector3.one * (scale * 0.28f),
                    Random.Range(0f, 360f),
                    duration * 1.05f,
                    53,
                    Random.Range(-220f, 220f),
                    false);
            }
            else
            {
                dot.InitFlash(
                    pos,
                    ProceduralArt.GetGlowSprite(),
                    new Color(color.r, color.g, color.b, 0.72f),
                    Vector3.one * scale,
                    Vector3.one * (scale * 0.20f),
                    0f,
                    duration,
                    52,
                    0f,
                    false);
            }
        }

        /// <summary>
        /// Pooled street-graffiti spray paint decal at sortingOrder -10 that fades cleanly after duration seconds.
        /// </summary>
        public void SpawnInkSplashDecal(Vector3 pos, Color tint, float scale = 0.9f, float duration = 2.2f)
        {
            while (_activeDecals.Count >= MaxActiveDecals)
            {
                VfxPiece oldest = _activeDecals[0];
                _activeDecals.RemoveAt(0);
                if (oldest != null)
                {
                    oldest.ReleaseNow();
                }
            }

            // Ensure any legacy near-black tint upgrades cleanly to vibrant street graffiti neon.
            Color sprayTint = tint;
            if (sprayTint.r + sprayTint.g + sprayTint.b < 0.35f)
            {
                Color pick = (_trailCounter++ % 3) switch
                {
                    0 => StreetCyan,
                    1 => StreetMagenta,
                    _ => StreetGold
                };
                sprayTint = new Color(pick.r, pick.g, pick.b, Mathf.Clamp(tint.a, 0.26f, 0.44f));
            }

            VfxPiece decal = AcquirePiece();
            decal.InitDecal(
                pos,
                ProceduralArt.GetInkSplatterSprite(),
                sprayTint,
                Mathf.Max(0.25f, scale),
                Random.Range(0f, 360f),
                Mathf.Max(0.4f, duration),
                -10);
            _activeDecals.Add(decal);
        }

        private void SpawnShockwaveInternal(Vector3 pos, float maxRadius, Color color, float duration, bool useUnscaledTime, bool withPopDroplets)
        {
            float d = Mathf.Max(0.1f, duration);
            float diameter = Mathf.Max(0.4f, maxRadius * 2f);
            Sprite streetRing = ProceduralArt.GetInkBrushRingSprite();
            float startRot = Random.Range(0f, 360f);
            float spinDir = Random.value < 0.5f ? 1f : -1f;

            // 1. Outer vibrant street-neon geometric energy ring.
            VfxPiece outerRing = AcquirePiece();
            outerRing.InitFlash(
                pos,
                streetRing,
                new Color(color.r, color.g, color.b, 0.96f),
                Vector3.one * 0.30f,
                Vector3.one * (diameter * 1.08f),
                startRot,
                d * 1.04f,
                67,
                spinDir * 175f,
                useUnscaledTime);

            // 2. Inner white-hot comic flash ring counter-rotating sharply.
            VfxPiece coreRing = AcquirePiece();
            Color brightCore = Color.Lerp(color, Color.white, 0.65f);
            coreRing.InitFlash(
                pos,
                streetRing,
                new Color(brightCore.r, brightCore.g, brightCore.b, 0.92f),
                Vector3.one * 0.22f,
                Vector3.one * (diameter * 0.90f),
                startRot + 45f,
                d * 0.92f,
                69,
                -spinDir * 130f,
                useUnscaledTime);

            // 3. Soft bright neon glow pulse inside.
            VfxPiece glow = AcquirePiece();
            glow.InitFlash(
                pos,
                ProceduralArt.GetGlowSprite(),
                new Color(color.r, color.g, color.b, 0.42f),
                Vector3.one * (diameter * 0.22f),
                Vector3.one * (diameter * 0.85f),
                0f,
                d * 0.78f,
                65,
                0f,
                useUnscaledTime);

            // 4. 4 flying vibrant comic-pop stars / graffiti sparks around the ring.
            if (withPopDroplets)
            {
                Sprite star = ProceduralArt.GetStarSprite();
                Sprite pop = ProceduralArt.GetInkSplatterSprite();
                float baseAngle = Random.Range(0f, 90f);
                float dropletSpeed = Mathf.Clamp(maxRadius * 2.2f, 3.2f, 8.0f);
                for (int i = 0; i < 4; i++)
                {
                    float rad = (baseAngle + i * 90f + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                    Vector2 vel = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * dropletSpeed;
                    VfxPiece drop = AcquirePiece();
                    drop.InitSpark(
                        pos,
                        (i % 2 == 0) ? star : pop,
                        (i % 2 == 0) ? brightCore : color,
                        vel,
                        Random.Range(0.24f, 0.42f),
                        d * Random.Range(0.85f, 1.15f),
                        Random.Range(-380f, 380f),
                        70,
                        useUnscaledTime);
                }
            }
        }

        private void SpawnBurstSparksInternal(Vector3 pos, Color color, int count, float speed, float lifetime, bool useUnscaledTime)
        {
            int n = Mathf.Clamp(count, 1, 28);
            Sprite star = ProceduralArt.GetStarSprite();
            Sprite pop = ProceduralArt.GetInkSplatterSprite();
            float step = 360f / n;
            Color brightPop = Color.Lerp(color, Color.white, 0.52f);
            Color accentNeon = (color.r > 0.75f && color.b < 0.45f) ? StreetCyan : StreetGold;

            for (int i = 0; i < n; i++)
            {
                float angleDeg = i * step + Random.Range(-step * 0.38f, step * 0.38f);
                float rad = angleDeg * Mathf.Deg2Rad;
                float spd = speed * Random.Range(0.62f, 1.38f);
                Vector2 vel = new Vector2(Mathf.Cos(rad) * spd, Mathf.Sin(rad) * spd);

                // 100% vibrant street-comic sparks: crisp starbursts + colorful graffiti pops.
                Sprite spr = (i % 2 == 0) ? star : pop;
                Color c;
                if (i % 3 == 0)
                {
                    c = brightPop;
                }
                else if (i % 5 == 0)
                {
                    c = accentNeon;
                }
                else
                {
                    c = color;
                }

                float sz = Random.Range(0.28f, 0.54f);
                int order = (i % 2 == 0) ? 75 : 73;

                VfxPiece spark = AcquirePiece();
                spark.InitSpark(
                    pos,
                    spr,
                    c,
                    vel,
                    sz,
                    lifetime * Random.Range(0.8f, 1.25f),
                    Random.Range(-480f, 480f),
                    order,
                    useUnscaledTime);
            }
        }

        private void SpawnBeamSegment(Vector3 a, Vector3 b, Color color, float width, float duration, int sortingOrder)
        {
            Vector3 diff = b - a;
            float len = Mathf.Max(0.08f, diff.magnitude);
            float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
            Vector3 mid = (a + b) * 0.5f;

            VfxPiece seg = AcquirePiece();
            seg.InitFlash(
                mid,
                ProceduralArt.GetRectSprite(),
                color,
                new Vector3(len + width * 0.35f, width, 1f),
                new Vector3(len + width * 0.35f, width * 0.12f, 1f),
                angle,
                duration,
                sortingOrder,
                0f,
                false);
        }

        private VfxPiece AcquirePiece()
        {
            VfxPiece piece = PoolManager.Instance != null
                ? PoolManager.Instance.Get<VfxPiece>(PiecePoolKey, CreatePiece)
                : CreatePiece();
            piece.BindOwner(this);
            if (!_activePieces.Contains(piece))
            {
                _activePieces.Add(piece);
            }
            return piece;
        }

        private static VfxPiece CreatePiece()
        {
            GameObject go = new GameObject("VfxPiece");
            VfxPiece p = go.AddComponent<VfxPiece>();
            p.EnsureRenderer();
            return p;
        }

        internal void UnregisterPiece(VfxPiece piece)
        {
            _activePieces.Remove(piece);
            _activeDecals.Remove(piece);
        }

        internal class VfxPiece : MonoBehaviour
        {
            private enum PieceMode
            {
                Flash,
                Spark,
                Decal
            }

            private SpriteRenderer _sr;
            private VfxManager _owner;
            private PieceMode _mode;
            private Vector2 _velocity;
            private Vector3 _startScale;
            private Vector3 _endScale;
            private Color _startColor;
            private float _spinSpeed;
            private float _elapsed;
            private float _duration;
            private bool _useUnscaledTime;
            private bool _isReleased;

            public void EnsureRenderer()
            {
                if (_sr == null)
                {
                    _sr = GetComponent<SpriteRenderer>();
                    if (_sr == null)
                    {
                        _sr = gameObject.AddComponent<SpriteRenderer>();
                    }
                }
            }

            public void BindOwner(VfxManager owner)
            {
                _owner = owner;
            }

            public void InitFlash(
                Vector3 pos,
                Sprite sprite,
                Color color,
                Vector3 startScale,
                Vector3 endScale,
                float rotationDeg,
                float duration,
                int sortingOrder,
                float spinSpeed,
                bool useUnscaledTime)
            {
                EnsureRenderer();
                _isReleased = false;
                _mode = PieceMode.Flash;
                _useUnscaledTime = useUnscaledTime;
                _velocity = Vector2.zero;
                _spinSpeed = spinSpeed;
                _elapsed = 0f;
                _duration = Mathf.Max(0.04f, duration);
                _startScale = startScale;
                _endScale = endScale;
                _startColor = color;

                transform.position = new Vector3(pos.x, pos.y, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
                transform.localScale = startScale;

                _sr.sprite = sprite;
                _sr.color = color;
                _sr.flipX = false;
                _sr.sortingOrder = sortingOrder;
            }

            public void InitSpark(
                Vector3 pos,
                Sprite sprite,
                Color color,
                Vector2 velocity,
                float startSize,
                float duration,
                float spinSpeed,
                int sortingOrder,
                bool useUnscaledTime)
            {
                EnsureRenderer();
                _isReleased = false;
                _mode = PieceMode.Spark;
                _useUnscaledTime = useUnscaledTime;
                _velocity = velocity;
                _spinSpeed = spinSpeed;
                _elapsed = 0f;
                _duration = Mathf.Max(0.06f, duration);
                _startScale = Vector3.one * startSize;
                _endScale = Vector3.one * 0.03f;
                _startColor = color;

                transform.position = new Vector3(pos.x, pos.y, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                transform.localScale = _startScale;

                _sr.sprite = sprite;
                _sr.color = color;
                _sr.flipX = false;
                _sr.sortingOrder = sortingOrder;
            }

            public void InitAfterimage(
                Vector3 pos,
                Sprite sprite,
                Color color,
                Vector3 scale,
                bool flipX,
                float duration,
                int sortingOrder)
            {
                EnsureRenderer();
                _isReleased = false;
                _mode = PieceMode.Flash;
                _useUnscaledTime = false;
                _velocity = Vector2.zero;
                _spinSpeed = 0f;
                _elapsed = 0f;
                _duration = Mathf.Max(0.06f, duration);
                _startScale = scale;
                _endScale = scale * 0.88f;
                _startColor = color;

                transform.position = new Vector3(pos.x, pos.y, 0f);
                transform.rotation = Quaternion.identity;
                transform.localScale = scale;

                _sr.sprite = sprite;
                _sr.color = color;
                _sr.flipX = flipX;
                _sr.sortingOrder = sortingOrder;
            }

            public void InitDeathPop(
                Vector3 pos,
                Sprite sprite,
                Color color,
                Vector3 scale,
                bool flipX,
                Vector2 velocity,
                float spinSpeed,
                float duration,
                int sortingOrder)
            {
                EnsureRenderer();
                _isReleased = false;
                _mode = PieceMode.Spark;
                _useUnscaledTime = false;
                _velocity = velocity;
                _spinSpeed = spinSpeed;
                _elapsed = 0f;
                _duration = Mathf.Max(0.10f, duration);
                _startScale = scale;
                _endScale = scale * 0.14f;
                _startColor = color;

                transform.position = new Vector3(pos.x, pos.y, 0f);
                transform.rotation = Quaternion.identity;
                transform.localScale = scale;

                _sr.sprite = sprite;
                _sr.color = color;
                _sr.flipX = flipX;
                _sr.sortingOrder = sortingOrder;
            }

            public void InitDecal(
                Vector3 pos,
                Sprite sprite,
                Color tint,
                float targetScale,
                float rotationDeg,
                float duration,
                int sortingOrder)
            {
                EnsureRenderer();
                _isReleased = false;
                _mode = PieceMode.Decal;
                _useUnscaledTime = false;
                _velocity = Vector2.zero;
                _spinSpeed = 0f;
                _elapsed = 0f;
                _duration = Mathf.Max(0.4f, duration);
                _startScale = Vector3.one * (targetScale * 0.45f);
                _endScale = Vector3.one * targetScale;
                _startColor = tint;

                transform.position = new Vector3(pos.x, pos.y, 0f);
                transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);
                transform.localScale = _startScale;

                _sr.sprite = sprite;
                _sr.color = tint;
                _sr.flipX = false;
                _sr.sortingOrder = sortingOrder;
            }

            private void Update()
            {
                if (_isReleased)
                {
                    return;
                }

                float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                if (dt <= 0f)
                {
                    return;
                }

                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / _duration);
                float easeOut = 1f - (1f - t) * (1f - t);

                if (_mode == PieceMode.Spark)
                {
                    transform.position += (Vector3)(_velocity * dt);
                    _velocity = Vector2.Lerp(_velocity, Vector2.zero, Mathf.Clamp01(dt * 6f));
                    transform.Rotate(0f, 0f, _spinSpeed * dt);
                    transform.localScale = Vector3.Lerp(_startScale, _endScale, t * t);

                    Color c = _startColor;
                    c.a = Mathf.Lerp(_startColor.a, 0f, t);
                    _sr.color = c;
                }
                else if (_mode == PieceMode.Decal)
                {
                    // Quick comic splat pop-in (first 8%), hold steady, then fade smoothly over the last 45%.
                    float popT = Mathf.Clamp01(t / 0.08f);
                    transform.localScale = Vector3.Lerp(_startScale, _endScale, 1f - (1f - popT) * (1f - popT));

                    float alpha = t > 0.55f ? Mathf.Lerp(_startColor.a, 0f, (t - 0.55f) / 0.45f) : _startColor.a;
                    Color c = _startColor;
                    c.a = alpha;
                    _sr.color = c;
                }
                else
                {
                    if (Mathf.Abs(_spinSpeed) > 0.1f)
                    {
                        transform.Rotate(0f, 0f, _spinSpeed * dt);
                    }
                    transform.localScale = Vector3.Lerp(_startScale, _endScale, easeOut);

                    Color c = _startColor;
                    c.a = Mathf.Lerp(_startColor.a, 0f, t);
                    _sr.color = c;
                }

                if (_elapsed >= _duration)
                {
                    ReleaseNow();
                }
            }

            public void ReleaseNow()
            {
                if (_isReleased)
                {
                    return;
                }
                _isReleased = true;

                if (_owner != null)
                {
                    _owner.UnregisterPiece(this);
                    _owner = null;
                }

                if (PoolManager.Instance != null)
                {
                    PoolManager.Instance.Release(PiecePoolKey, this);
                }
                else
                {
                    Destroy(gameObject);
                }
            }
        }
    }
}
