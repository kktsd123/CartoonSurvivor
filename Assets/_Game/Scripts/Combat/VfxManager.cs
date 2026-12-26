using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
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

        private void Awake() { if (Instance != null && Instance != this) { Destroy(gameObject); return; } Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public void ClearAll()
        {
            for (int i = _activePieces.Count - 1; i >= 0; i--) _activePieces[i]?.ReleaseNow();
            _activePieces.Clear(); _activeDecals.Clear();
        }

        public void SpawnShockwave(Vector3 pos, float maxRadius, Color color, float duration = 0.35f)
        {
            SoundManager.Instance?.PlayShockwave();
            SpawnShockwaveInternal(pos, maxRadius, color, duration, false, true);
        }

        public void SpawnBurstSparks(Vector3 pos, Color color, int count = 8, float speed = 5.5f, float lifetime = 0.32f) =>
            SpawnBurstSparksInternal(pos, color, count, speed, lifetime, false);

        public void SpawnHitImpact(Vector3 pos, Vector2 hitDir, Color color, bool isCrit)
        {
            Vector2 dir = hitDir.sqrMagnitude > 0.001f ? hitDir.normalized : Random.insideUnitCircle.normalized;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            Sprite star = ProceduralArt.GetStarSprite(), pop = ProceduralArt.GetInkSplatterSprite();

            EmitFlash(pos, star, isCrit ? new Color(1f, 0.96f, 0.58f, 0.98f) : new Color(1f, 1f, 1f, 0.92f),
                Vector3.one * (isCrit ? 0.65f : 0.42f), Vector3.one * (isCrit ? 1.55f : 0.95f),
                angle + Random.Range(-25f, 25f), isCrit ? 0.11f : 0.075f, 79, Random.Range(-240f, 240f));
            EmitFlash(pos + (Vector3)(dir * 0.18f), star, isCrit ? StreetGold : color,
                new Vector3(isCrit ? 1.05f : 0.68f, isCrit ? 0.34f : 0.22f, 1f),
                new Vector3(isCrit ? 1.75f : 1.10f, 0.08f, 1f), angle, isCrit ? 0.12f : 0.085f, 77);

            int n = isCrit ? 7 : 3;
            for (int i = 0; i < n; i++)
            {
                float s = Random.Range(-48f, 48f) * Mathf.Deg2Rad, cos = Mathf.Cos(s), sin = Mathf.Sin(s);
                Vector2 sDir = new Vector2(dir.x * cos - dir.y * sin, dir.x * sin + dir.y * cos);
                EmitSpark(pos, i % 2 == 0 ? star : pop, i == 0 ? Color.white : (isCrit ? StreetGold : color),
                    sDir * ((isCrit ? 7.6f : 5.4f) * Random.Range(0.7f, 1.35f)),
                    Random.Range(isCrit ? 0.26f : 0.18f, isCrit ? 0.48f : 0.34f),
                    Random.Range(0.14f, isCrit ? 0.28f : 0.22f), Random.Range(-520f, 520f), 78);
            }
            if (isCrit) SpawnShockwaveInternal(pos, 1.10f, StreetGold, 0.20f, false, false);
        }

        public void SpawnDeathPop(Vector3 pos, Vector3 scale, Sprite sprite, bool flipX, Vector2 knockbackDir)
        {
            if (sprite == null) return;
            Vector2 dir = knockbackDir.sqrMagnitude > 0.001f ? knockbackDir.normalized : new Vector2(Random.value < 0.5f ? -1f : 1f, Random.Range(0.2f, 0.7f)).normalized;
            Vector3 s0 = scale * 1.12f;
            AcquirePiece().Setup(VfxPiece.PieceMode.Spark, pos, sprite, new Color(1f, 0.94f, 0.72f, 0.95f),
                s0, s0 * 0.14f, 0f, 0.24f, 46, dir * Random.Range(5.8f, 8.6f) + Vector2.up * 1.4f,
                (dir.x >= 0f ? -1f : 1f) * Random.Range(420f, 680f), flipX, false);
        }

        public void SpawnFootDust(Vector3 pos) =>
            EmitFlash(pos + new Vector3(Random.Range(-0.12f, 0.12f), -0.42f, 0f), ProceduralArt.GetCircleSprite(),
                new Color(0.92f, 0.95f, 1f, 0.42f), Vector3.one * 0.18f, Vector3.one * 0.44f, 0f, 0.22f, 6);

        public void SpawnMuzzleFlash(Vector3 pos, Vector2 dir, Color color)
        {
            float ang = dir.sqrMagnitude > 0.0001f ? Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg : 0f;
            EmitFlash(pos, ProceduralArt.GetInkSplatterSprite(), new Color(color.r, color.g, color.b, 0.92f), new Vector3(0.42f, 0.42f, 1f), new Vector3(1.05f, 0.88f, 1f), ang + Random.Range(-22f, 22f), 0.11f, 73, Random.Range(-150f, 150f));
            EmitFlash(pos, ProceduralArt.GetStarSprite(), Color.Lerp(color, Color.white, 0.70f), new Vector3(0.44f, 0.44f, 1f), new Vector3(0.96f, 0.72f, 1f), ang, 0.095f, 76);
            EmitFlash(pos, ProceduralArt.GetGlowSprite(), new Color(color.r, color.g, color.b, 0.68f), new Vector3(0.50f, 0.50f, 1f), new Vector3(1.18f, 1.18f, 1f), 0f, 0.11f, 71);
        }

        public void SpawnLightningArc(Vector3 from, Vector3 to, Color color, float duration = 0.22f)
        {
            Vector3 diff = to - from;
            float len = diff.magnitude;
            if (len < 0.05f) return;
            Vector3 dir = diff / len, perp = new Vector3(-dir.y, dir.x, 0f), prev = from;
            int segs = Mathf.Clamp(Mathf.RoundToInt(len * 1.4f), 3, 7);
            float jit = Mathf.Clamp(len * 0.13f, 0.18f, 0.58f);
            for (int i = 1; i <= segs; i++)
            {
                Vector3 next = Vector3.Lerp(from, to, (float)i / segs) + (i < segs ? perp * Random.Range(-jit, jit) : Vector3.zero);
                SpawnBeamSegment(prev, next, ComicOutline, 0.34f, duration * 1.05f, 74);
                SpawnBeamSegment(prev, next, color, 0.25f, duration, 76);
                SpawnBeamSegment(prev, next, Color.white, 0.11f, duration * 0.85f, 78);
                prev = next;
            }
            SpawnShockwaveInternal(to, 1.15f, color, Mathf.Max(0.20f, duration), false, false);
            SpawnBurstSparksInternal(to, Color.Lerp(color, Color.white, 0.3f), 5, 4.6f, 0.24f, false);
        }

        public void SpawnRailgunBeam(Vector3 origin, Vector2 dir, float length, float width, Color outerColor, float duration = 0.44f)
        {
            Vector3 end = origin + (Vector3)((dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right) * Mathf.Max(2f, length));
            SpawnBeamSegment(origin, end, ComicOutline, width * 1.18f, duration * 1.05f, 75);
            SpawnBeamSegment(origin, end, outerColor, width * 0.88f, duration, 77);
            SpawnBeamSegment(origin, end, StreetGold, width * 0.50f, duration * 0.90f, 79);
            SpawnBeamSegment(origin, end, Color.white, width * 0.24f, duration * 0.78f, 81);
            for (int i = 0; i < 4; i++)
            {
                Vector3 rp = Vector3.Lerp(origin, end, 0.12f + i * 0.25f);
                SpawnShockwaveInternal(rp, 2.2f + i * 0.35f, i % 2 == 0 ? outerColor : StreetGold, duration * 0.85f, false, false);
                SpawnBurstSparksInternal(rp, StreetGold, 6, 7.2f, 0.34f, false);
            }
        }

        public void SpawnAfterimage(Vector3 pos, Vector3 scale, Sprite sprite, bool flipX)
        {
            EmitFlash(pos, sprite != null ? sprite : ProceduralArt.GetCircleSprite(), new Color(StreetCyan.r, StreetCyan.g, StreetCyan.b, 0.66f), scale, scale * 0.88f, 0f, 0.24f, 8, 0f, false, flipX);
            EmitFlash(pos + new Vector3(Random.Range(-0.24f, 0.24f), Random.Range(-0.24f, 0.24f), 0f), ProceduralArt.GetStarSprite(),
                new Color(StreetMagenta.r, StreetMagenta.g, StreetMagenta.b, 0.78f), Vector3.one * 0.34f, Vector3.one * 0.68f, Random.Range(0f, 360f), 0.20f, 7, Random.Range(-180f, 180f));
        }

        public void SpawnLevelUpNova(Vector3 pos)
        {
            Color gold = new Color(1f, 0.86f, 0.18f, 1f), cyan = new Color(0.24f, 0.96f, 1f, 1f);
            SpawnShockwaveInternal(pos, 5.6f, gold, 0.54f, true, false);
            SpawnShockwaveInternal(pos, 3.8f, cyan, 0.42f, true, false);
            SpawnBurstSparksInternal(pos, gold, 18, 7.5f, 0.56f, true);
        }

        public void SpawnScreenClearWave(Vector3 pos)
        {
            SoundManager.Instance?.PlayShockwave();
            Color cyan = new Color(0.20f, 0.96f, 1f, 1f), mag = new Color(1f, 0.26f, 0.72f, 1f), gold = new Color(1f, 0.88f, 0.22f, 1f);
            SpawnShockwaveInternal(pos, 14.5f, cyan, 0.56f, false, false);
            SpawnShockwaveInternal(pos, 11.4f, mag, 0.48f, false, false);
            SpawnShockwaveInternal(pos, 8.4f, gold, 0.38f, false, false);
            SpawnBurstSparksInternal(pos, cyan, 12, 9.6f, 0.46f, false);
            SpawnBurstSparksInternal(pos, mag, 12, 8.2f, 0.42f, false);
        }

        public void SpawnTrailDot(Vector3 pos, Color color, float scale = 0.34f, float duration = 0.15f)
        {
            if ((++_trailCounter % 3) == 0)
                EmitFlash(pos, ProceduralArt.GetStarSprite(), Color.Lerp(color, Color.white, 0.45f), Vector3.one * (scale * 0.90f), Vector3.one * (scale * 0.28f), Random.Range(0f, 360f), duration * 1.05f, 53, Random.Range(-220f, 220f));
            else
                EmitFlash(pos, ProceduralArt.GetGlowSprite(), new Color(color.r, color.g, color.b, 0.72f), Vector3.one * scale, Vector3.one * (scale * 0.20f), 0f, duration, 52);
        }

        public void SpawnInkSplashDecal(Vector3 pos, Color tint, float scale = 0.9f, float duration = 2.2f)
        {
            while (_activeDecals.Count >= MaxActiveDecals) { VfxPiece old = _activeDecals[0]; _activeDecals.RemoveAt(0); old?.ReleaseNow(); }
            Color spray = tint;
            if (spray.r + spray.g + spray.b < 0.35f)
            {
                Color p = (_trailCounter++ % 3) switch { 0 => StreetCyan, 1 => StreetMagenta, _ => StreetGold };
                spray = new Color(p.r, p.g, p.b, Mathf.Clamp(tint.a, 0.26f, 0.44f));
            }
            float ts = Mathf.Max(0.25f, scale);
            VfxPiece decal = AcquirePiece();
            decal.Setup(VfxPiece.PieceMode.Decal, pos, ProceduralArt.GetInkSplatterSprite(), spray, Vector3.one * (ts * 0.45f), Vector3.one * ts, Random.Range(0f, 360f), Mathf.Max(0.4f, duration), -10, Vector2.zero, 0f, false, false);
            _activeDecals.Add(decal);
        }

        private void SpawnShockwaveInternal(Vector3 pos, float maxRadius, Color color, float duration, bool unscaled, bool withDroplets)
        {
            float d = Mathf.Max(0.1f, duration), diam = Mathf.Max(0.4f, maxRadius * 2f);
            Sprite ring = ProceduralArt.GetInkBrushRingSprite();
            float rot = Random.Range(0f, 360f), spin = Random.value < 0.5f ? 1f : -1f;
            Color core = Color.Lerp(color, Color.white, 0.65f);

            EmitFlash(pos, ring, new Color(color.r, color.g, color.b, 0.96f), Vector3.one * 0.30f, Vector3.one * (diam * 1.08f), rot, d * 1.04f, 67, spin * 175f, unscaled);
            EmitFlash(pos, ring, new Color(core.r, core.g, core.b, 0.92f), Vector3.one * 0.22f, Vector3.one * (diam * 0.90f), rot + 45f, d * 0.92f, 69, -spin * 130f, unscaled);
            EmitFlash(pos, ProceduralArt.GetGlowSprite(), new Color(color.r, color.g, color.b, 0.42f), Vector3.one * (diam * 0.22f), Vector3.one * (diam * 0.85f), 0f, d * 0.78f, 65, 0f, unscaled);

            if (!withDroplets) return;
            Sprite star = ProceduralArt.GetStarSprite(), pop = ProceduralArt.GetInkSplatterSprite();
            float baseAng = Random.Range(0f, 90f), spd = Mathf.Clamp(maxRadius * 2.2f, 3.2f, 8.0f);
            for (int i = 0; i < 4; i++)
            {
                float rad = (baseAng + i * 90f + Random.Range(-18f, 18f)) * Mathf.Deg2Rad;
                EmitSpark(pos, i % 2 == 0 ? star : pop, i % 2 == 0 ? core : color, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * spd, Random.Range(0.24f, 0.42f), d * Random.Range(0.85f, 1.15f), Random.Range(-380f, 380f), 70, unscaled);
            }
        }

        private void SpawnBurstSparksInternal(Vector3 pos, Color color, int count, float speed, float lifetime, bool unscaled)
        {
            int n = Mathf.Clamp(count, 1, 28);
            Sprite star = ProceduralArt.GetStarSprite(), pop = ProceduralArt.GetInkSplatterSprite();
            float step = 360f / n;
            Color bright = Color.Lerp(color, Color.white, 0.52f), accent = (color.r > 0.75f && color.b < 0.45f) ? StreetCyan : StreetGold;
            for (int i = 0; i < n; i++)
            {
                float rad = (i * step + Random.Range(-step * 0.38f, step * 0.38f)) * Mathf.Deg2Rad;
                Color c = (i % 3 == 0) ? bright : ((i % 5 == 0) ? accent : color);
                EmitSpark(pos, i % 2 == 0 ? star : pop, c, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * (speed * Random.Range(0.62f, 1.38f)),
                    Random.Range(0.28f, 0.54f), lifetime * Random.Range(0.8f, 1.25f), Random.Range(-480f, 480f), i % 2 == 0 ? 75 : 73, unscaled);
            }
        }

        private void SpawnBeamSegment(Vector3 a, Vector3 b, Color color, float width, float duration, int order)
        {
            Vector3 diff = b - a;
            float len = Mathf.Max(0.08f, diff.magnitude) + width * 0.35f;
            EmitFlash((a + b) * 0.5f, ProceduralArt.GetRectSprite(), color, new Vector3(len, width, 1f), new Vector3(len, width * 0.12f, 1f), Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg, duration, order);
        }

        private void EmitFlash(Vector3 pos, Sprite spr, Color col, Vector3 s0, Vector3 s1, float rot, float dur, int order, float spin = 0f, bool unscaled = false, bool flipX = false) =>
            AcquirePiece().Setup(VfxPiece.PieceMode.Flash, pos, spr, col, s0, s1, rot, Mathf.Max(0.04f, dur), order, Vector2.zero, spin, flipX, unscaled);

        private void EmitSpark(Vector3 pos, Sprite spr, Color col, Vector2 vel, float startSize, float dur, float spin, int order, bool unscaled = false) =>
            AcquirePiece().Setup(VfxPiece.PieceMode.Spark, pos, spr, col, Vector3.one * startSize, Vector3.one * 0.03f, Random.Range(0f, 360f), Mathf.Max(0.06f, dur), order, vel, spin, false, unscaled);

        private VfxPiece AcquirePiece()
        {
            VfxPiece p = PoolManager.Instance != null ? PoolManager.Instance.Get<VfxPiece>(PiecePoolKey, CreatePiece) : CreatePiece();
            p.BindOwner(this);
            if (!_activePieces.Contains(p)) _activePieces.Add(p);
            return p;
        }

        private static VfxPiece CreatePiece() { VfxPiece p = new GameObject("VfxPiece").AddComponent<VfxPiece>(); p.EnsureRenderer(); return p; }
        internal void UnregisterPiece(VfxPiece piece) { _activePieces.Remove(piece); _activeDecals.Remove(piece); }

        internal class VfxPiece : MonoBehaviour
        {
            public enum PieceMode { Flash, Spark, Decal }
            private SpriteRenderer _sr;
            private VfxManager _owner;
            private PieceMode _mode;
            private Vector2 _velocity;
            private Vector3 _startScale, _endScale;
            private Color _startColor;
            private float _spinSpeed, _elapsed, _duration;
            private bool _useUnscaledTime, _isReleased;

            public void EnsureRenderer() => _sr ??= GetComponent<SpriteRenderer>() ?? gameObject.AddComponent<SpriteRenderer>();
            public void BindOwner(VfxManager owner) => _owner = owner;

            public void Setup(PieceMode mode, Vector3 pos, Sprite spr, Color col, Vector3 s0, Vector3 s1, float rotDeg, float dur, int order, Vector2 vel, float spin, bool flipX, bool unscaled)
            {
                EnsureRenderer();
                _isReleased = false; _mode = mode; _useUnscaledTime = unscaled; _velocity = vel; _spinSpeed = spin;
                _elapsed = 0f; _duration = dur; _startScale = s0; _endScale = s1; _startColor = col;
                transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, 0f), Quaternion.Euler(0f, 0f, rotDeg));
                transform.localScale = s0;
                _sr.sprite = spr; _sr.color = col; _sr.flipX = flipX; _sr.sortingOrder = order;
            }

            private void Update()
            {
                if (_isReleased) return;
                float dt = _useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
                if (dt <= 0f) return;

                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / _duration);
                Color c = _startColor;
                if (_mode == PieceMode.Spark)
                {
                    transform.position += (Vector3)(_velocity * dt);
                    _velocity = Vector2.Lerp(_velocity, Vector2.zero, Mathf.Clamp01(dt * 6f));
                    transform.Rotate(0f, 0f, _spinSpeed * dt);
                    transform.localScale = Vector3.Lerp(_startScale, _endScale, t * t);
                    c.a = Mathf.Lerp(_startColor.a, 0f, t);
                }
                else if (_mode == PieceMode.Decal)
                {
                    float pt = Mathf.Clamp01(t / 0.08f);
                    transform.localScale = Vector3.Lerp(_startScale, _endScale, 1f - (1f - pt) * (1f - pt));
                    c.a = t > 0.55f ? Mathf.Lerp(_startColor.a, 0f, (t - 0.55f) / 0.45f) : _startColor.a;
                }
                else
                {
                    if (Mathf.Abs(_spinSpeed) > 0.1f) transform.Rotate(0f, 0f, _spinSpeed * dt);
                    transform.localScale = Vector3.Lerp(_startScale, _endScale, 1f - (1f - t) * (1f - t));
                    c.a = Mathf.Lerp(_startColor.a, 0f, t);
                }
                _sr.color = c;
                if (_elapsed >= _duration) ReleaseNow();
            }

            public void ReleaseNow()
            {
                if (_isReleased) return;
                _isReleased = true;
                _owner?.UnregisterPiece(this); _owner = null;
                if (PoolManager.Instance != null) PoolManager.Instance.Release(PiecePoolKey, this); else Destroy(gameObject);
            }
        }
    }
}
