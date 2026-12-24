using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Pooled unified 360-degree top-down projectile with glowing core, neon halo,
    /// sparkling trail, and juicy VfxManager + SoundManager hooks.
    /// Pure Transform movement + lightweight distance checks (no 2D physics overhead).
    /// </summary>
    public class Projectile : MonoBehaviour
    {
        public const string PoolKey = "Combat.Projectile";
        public static readonly List<Projectile> ActiveProjectiles = new List<Projectile>();

        private static bool _projArtLoaded;
        private static Sprite _cachedBobaArt;
        private static Sprite _cachedSodaArt;
        private static Sprite _cachedSkateArt;
        private static Sprite _cachedEnemySodaArt;
        private static Sprite _cachedEnemyLaserArt;
        private static Sprite _cachedEnemyVinylArt;

        private enum Mode
        {
            PlayerWeapon,
            EnemyShot
        }

        private Transform _visualRoot;
        private SpriteRenderer _sr;
        private SpriteRenderer _haloSr;
        private SpriteRenderer _shadowSr;
        private readonly HashSet<int> _hitIds = new HashSet<int>();

        private Mode _mode;
        private WeaponType _weaponType;
        private EnemyShotVisualKind _enemyVisualKind;
        private bool _triggersPyroBurst;
        private Vector2 _velocity;
        private Vector3 _arcStart;
        private Vector3 _arcTarget;
        private float _arcDuration;
        private float _arcHeight;
        private float _damage;
        private bool _isCrit;
        private int _pierceRemaining;
        private int _bounceRemaining;
        private float _splashRadius;
        private float _knockback;
        private float _hitRadius;
        private float _elapsed;
        private float _maxLifetime;
        private float _maxRange;
        private float _traveledDistance;
        private bool _isEvolved;
        private bool _isSubCluster;
        private bool _returning;
        private float _fireTickTimer;
        private float _trailTimer;
        private Color _baseColor;
        private float _baseScale;
        private bool _isReleased;

        private static Projectile Acquire()
        {
            return PoolManager.Instance != null
                ? PoolManager.Instance.Get<Projectile>(PoolKey, CreateInstance)
                : CreateInstance();
        }

        private static Projectile CreateInstance()
        {
            GameObject go = new GameObject("Projectile");
            Projectile p = go.AddComponent<Projectile>();
            p.EnsureVisuals();
            return p;
        }

        private void EnsureVisuals()
        {
            if (_visualRoot == null)
            {
                GameObject vis = new GameObject("Visual");
                vis.transform.SetParent(transform, false);
                _visualRoot = vis.transform;
                _sr = vis.AddComponent<SpriteRenderer>();
                _sr.sortingOrder = 56;
            }

            if (_haloSr == null)
            {
                GameObject halo = new GameObject("Halo");
                halo.transform.SetParent(_visualRoot, false);
                halo.transform.localPosition = Vector3.zero;
                halo.transform.localScale = Vector3.one * 2.15f;
                _haloSr = halo.AddComponent<SpriteRenderer>();
                _haloSr.sprite = ProceduralArt.GetGlowSprite();
                _haloSr.sortingOrder = 54;
            }

            if (_shadowSr == null)
            {
                GameObject shadow = new GameObject("GroundShadow");
                shadow.transform.SetParent(transform, false);
                shadow.transform.localPosition = Vector3.zero;
                shadow.transform.localScale = new Vector3(0.55f, 0.28f, 1f);
                _shadowSr = shadow.AddComponent<SpriteRenderer>();
                _shadowSr.sprite = ProceduralArt.GetCircleSprite();
                _shadowSr.color = new Color(0f, 0f, 0f, 0.32f);
                _shadowSr.sortingOrder = 6;
                _shadowSr.gameObject.SetActive(false);
            }
        }

        public static void ClearAll()
        {
            for (int i = ActiveProjectiles.Count - 1; i >= 0; i--)
            {
                if (ActiveProjectiles[i] != null)
                {
                    ActiveProjectiles[i].ReleaseNow();
                }
            }
            ActiveProjectiles.Clear();
        }

        public static int ClearEnemyProjectilesInRadius(Vector3 center, float radius)
        {
            float rSqr = radius * radius;
            int cleared = 0;
            for (int i = ActiveProjectiles.Count - 1; i >= 0; i--)
            {
                Projectile p = ActiveProjectiles[i];
                if (p == null || p._isReleased || p._mode != Mode.EnemyShot)
                {
                    continue;
                }
                if (((Vector2)p.transform.position - (Vector2)center).sqrMagnitude <= rSqr)
                {
                    VfxManager.Instance?.SpawnBurstSparks(p.transform.position, new Color(0.22f, 0.94f, 1f), 3, 3.6f, 0.18f);
                    p.ReleaseNow();
                    cleared++;
                }
            }
            return cleared;
        }

        public static Projectile SpawnPlayerProjectile(
            WeaponType weaponType,
            Vector3 startPos,
            Vector2 velocity,
            float damage,
            bool isCrit,
            int pierce,
            float splashRadius,
            float knockback,
            float hitRadius,
            float maxLifetime,
            bool isEvolved,
            Color color,
            Sprite customSprite,
            float visualScale,
            int bounceCount = 0,
            float maxRange = 10f,
            bool isSubCluster = false,
            bool triggersPyroBurst = false)
        {
            Projectile p = Acquire();
            p.InitPlayerProjectile(
                weaponType, startPos, velocity, damage, isCrit, pierce, splashRadius,
                knockback, hitRadius, maxLifetime, isEvolved, color, customSprite,
                visualScale, bounceCount, maxRange, isSubCluster, triggersPyroBurst);
            return p;
        }

        public static Projectile SpawnSodaGrenadeLob(
            Vector3 startPos,
            Vector3 targetPos,
            float flightDuration,
            float damage,
            bool isCrit,
            float splashRadius,
            float knockback,
            bool isEvolved,
            Color color,
            Sprite customSprite,
            float visualScale,
            bool isSubCluster = false)
        {
            Projectile p = Acquire();
            p.InitSodaGrenadeLob(
                startPos, targetPos, flightDuration, damage, isCrit, splashRadius,
                knockback, isEvolved, color, customSprite, visualScale, isSubCluster);
            return p;
        }

        public static Projectile SpawnEnemyShot(
            Vector3 startPos,
            Vector2 velocity,
            float damage,
            Color color,
            float radius = 0.25f,
            float maxLifetime = 6f,
            EnemyShotVisualKind visualKind = EnemyShotVisualKind.Default)
        {
            Projectile p = Acquire();
            p.InitEnemyShot(startPos, velocity, damage, color, radius, maxLifetime, visualKind);
            return p;
        }

        public static void SpawnLightningBolt(Vector3 groundPos, Color color, float width = 0.34f, float duration = 0.22f)
        {
            Vector3 skyPos = new Vector3(groundPos.x + Random.Range(-0.55f, 0.55f), groundPos.y + 6.5f, 0f);
            VfxManager.Instance?.SpawnLightningArc(skyPos, groundPos, color, duration);
        }

        public static void SpawnLightningArc(Vector3 fromPos, Vector3 toPos, Color color, float width = 0.18f, float duration = 0.20f)
        {
            VfxManager.Instance?.SpawnLightningArc(fromPos, toPos, color, duration);
        }

        /// <summary>
        /// Instant sky-to-target jagged neon lightning + chain arcs + electric shockwave + stun.
        /// </summary>
        public static void ExecutePowerBankStrike(
            EnemyBase primaryTarget,
            float damage,
            bool isCrit,
            float splashRadius,
            float knockback,
            int chainCount,
            bool isEvolved,
            Color color)
        {
            if (primaryTarget == null || primaryTarget.IsDead)
            {
                return;
            }

            Vector3 strikePos = primaryTarget.transform.position;
            float stunSec = isEvolved ? 0.65f : 0.42f;

            SpawnLightningBolt(strikePos, color, isEvolved ? 0.48f : 0.34f, 0.24f);
            VfxManager.Instance?.SpawnShockwave(strikePos, Mathf.Max(1.35f, splashRadius), color, 0.32f);
            VfxManager.Instance?.SpawnBurstSparks(strikePos, Color.Lerp(color, Color.white, 0.35f), isEvolved ? 10 : 6, 5.5f, 0.28f);

            HashSet<int> chained = new HashSet<int>();
            chained.Add(primaryTarget.GetInstanceID());

            // Real-time Street Combo: Wet (SodaGrenade) + Lightning (PowerBankBolt) => 「超载电爆」!
            bool electroSynergy = primaryTarget.IsWet;
            float hitDamage = electroSynergy ? damage * 2.0f : damage;
            bool hitCrit = isCrit || electroSynergy;
            if (electroSynergy)
            {
                primaryTarget.ConsumeWet();
                Color electroCyan = new Color(0.18f, 0.96f, 1f);
                VfxManager.Instance?.SpawnShockwave(strikePos, Mathf.Max(2.6f, splashRadius * 1.45f), electroCyan, 0.36f);
                DamagePopup.Spawn(strikePos + new Vector3(0f, 1.05f, 0f), "超载电爆!", electroCyan, true);
                GameManager.Instance?.NotifyElementalSynergy("超载电爆");
                chainCount += 3;
            }

            primaryTarget.TakeDamage2D(hitDamage, hitCrit, Vector2.zero, 0f, stunSec);

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null)
            {
                return;
            }

            // Electric zap splash around primary target.
            if (splashRadius > 0.2f)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                float sqrSplash = splashRadius * splashRadius;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead || e == primaryTarget)
                    {
                        continue;
                    }
                    Vector2 delta = (Vector2)e.transform.position - (Vector2)strikePos;
                    if (delta.sqrMagnitude <= sqrSplash)
                    {
                        Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * (knockback * 0.5f) : Vector2.zero;
                        e.TakeDamage2D(damage * 0.55f, false, kb, 0f, stunSec * 0.6f);
                    }
                }
            }

            // Chain jump lightning arcs to nearby enemies in 360 degrees.
            Vector3 currentPos = strikePos;
            float chainRange = isEvolved ? 6.8f : 5.4f;
            float chainRangeSqr = chainRange * chainRange;
            float chainDmg = damage * (isEvolved ? 0.85f : 0.72f);

            for (int c = 0; c < chainCount; c++)
            {
                EnemyBase next = null;
                float bestDistSqr = chainRangeSqr;
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyBase candidate = enemies[i];
                    if (candidate == null || candidate.IsDead || chained.Contains(candidate.GetInstanceID()))
                    {
                        continue;
                    }
                    float d2 = ((Vector2)candidate.transform.position - (Vector2)currentPos).sqrMagnitude;
                    if (d2 < bestDistSqr)
                    {
                        bestDistSqr = d2;
                        next = candidate;
                    }
                }

                if (next == null)
                {
                    break;
                }

                chained.Add(next.GetInstanceID());
                Vector3 nextPos = next.transform.position;
                bool chainWet = next.IsWet;
                if (chainWet)
                {
                    next.ConsumeWet();
                    DamagePopup.Spawn(nextPos + new Vector3(0f, 0.95f, 0f), "超载电爆!", new Color(0.18f, 0.96f, 1f), true);
                    GameManager.Instance?.NotifyElementalSynergy("超载电爆");
                }
                VfxManager.Instance?.SpawnLightningArc(currentPos, nextPos, chainWet ? new Color(0.18f, 0.96f, 1f) : color, 0.22f);
                next.TakeDamage2D(chainWet ? chainDmg * 2.0f : chainDmg, chainWet || (isCrit && isEvolved), Vector2.zero, 0f, stunSec * 0.75f);
                currentPos = nextPos;
            }
        }

        public void InitPlayerProjectile(
            WeaponType weaponType,
            Vector3 startPos,
            Vector2 velocity,
            float damage,
            bool isCrit,
            int pierce,
            float splashRadius,
            float knockback,
            float hitRadius,
            float maxLifetime,
            bool isEvolved,
            Color color,
            Sprite customSprite,
            float visualScale,
            int bounceCount = 0,
            float maxRange = 10f,
            bool isSubCluster = false,
            bool triggersPyroBurst = false)
        {
            PrepareBase(Mode.PlayerWeapon, startPos, color, maxLifetime);

            _weaponType = weaponType;
            _triggersPyroBurst = triggersPyroBurst;
            _velocity = velocity;
            _arcStart = startPos;
            _arcTarget = startPos + (Vector3)(velocity * 0.6f);
            _arcDuration = 0.55f;
            _arcHeight = isSubCluster ? 1.15f : 2.0f;
            _damage = damage;
            _isCrit = isCrit;
            _pierceRemaining = Mathf.Max(1, pierce);
            _bounceRemaining = Mathf.Max(0, bounceCount);
            _splashRadius = Mathf.Max(0f, splashRadius);
            _knockback = knockback;
            _hitRadius = Mathf.Max(0.18f, hitRadius);
            _maxRange = Mathf.Max(2f, maxRange);
            _traveledDistance = 0f;
            _isEvolved = isEvolved;
            _isSubCluster = isSubCluster;
            _returning = false;
            _fireTickTimer = 0.14f;
            _trailTimer = 0.03f;
            _baseScale = Mathf.Max(0.20f, visualScale);

            ConfigurePlayerSprite(weaponType, customSprite, color, isEvolved);
            _shadowSr.gameObject.SetActive(weaponType == WeaponType.SodaGrenade);
            UpdateHeadingRotation();
        }

        public void InitSodaGrenadeLob(
            Vector3 startPos,
            Vector3 targetPos,
            float flightDuration,
            float damage,
            bool isCrit,
            float splashRadius,
            float knockback,
            bool isEvolved,
            Color color,
            Sprite customSprite,
            float visualScale,
            bool isSubCluster = false)
        {
            float dur = Mathf.Clamp(flightDuration, 0.28f, 0.90f);
            PrepareBase(Mode.PlayerWeapon, startPos, color, dur + 0.1f);

            _weaponType = WeaponType.SodaGrenade;
            _arcStart = new Vector3(startPos.x, startPos.y, 0f);
            _arcTarget = new Vector3(
                Mathf.Clamp(targetPos.x, GameManager.ArenaMinX + 0.5f, GameManager.ArenaMaxX - 0.5f),
                Mathf.Clamp(targetPos.y, GameManager.ArenaMinY + 0.5f, GameManager.ArenaMaxY - 0.5f),
                0f);
            _arcDuration = dur;
            _arcHeight = isSubCluster ? 1.05f : 2.15f;
            _velocity = ((Vector2)(_arcTarget - _arcStart)) / dur;
            _damage = damage;
            _isCrit = isCrit;
            _pierceRemaining = 1;
            _bounceRemaining = 0;
            _splashRadius = Mathf.Max(1.2f, splashRadius);
            _knockback = knockback;
            _hitRadius = 0.36f;
            _maxRange = 12f;
            _traveledDistance = 0f;
            _isEvolved = isEvolved;
            _isSubCluster = isSubCluster;
            _returning = false;
            _trailTimer = 0.04f;
            _baseScale = Mathf.Max(0.24f, visualScale);

            ConfigurePlayerSprite(WeaponType.SodaGrenade, customSprite, color, isEvolved);
            _shadowSr.gameObject.SetActive(true);
        }

        private static void EnsureProjectileArtLoaded()
        {
            if (_projArtLoaded) return;
            _projArtLoaded = true;
            _cachedBobaArt = Resources.Load<Sprite>("Art/proj_boba_bullet");
            _cachedSodaArt = Resources.Load<Sprite>("Art/proj_soda_grenade");
            _cachedSkateArt = Resources.Load<Sprite>("Art/proj_neon_skateboard");
            _cachedEnemySodaArt = Resources.Load<Sprite>("Art/proj_enemy_soda");
            _cachedEnemyLaserArt = Resources.Load<Sprite>("Art/proj_enemy_laser");
            _cachedEnemyVinylArt = Resources.Load<Sprite>("Art/proj_enemy_vinyl");
        }

        private static Sprite GetFallbackProjectileArt(WeaponType weaponType)
        {
            EnsureProjectileArtLoaded();
            switch (weaponType)
            {
                case WeaponType.BobaGatling: return _cachedBobaArt;
                case WeaponType.SodaGrenade: return _cachedSodaArt;
                case WeaponType.NeonSkateboard: return _cachedSkateArt;
                default: return null;
            }
        }

        private static Sprite GetEnemyShotArt(EnemyShotVisualKind kind)
        {
            EnsureProjectileArtLoaded();
            switch (kind)
            {
                case EnemyShotVisualKind.Soda: return _cachedEnemySodaArt;
                case EnemyShotVisualKind.Laser: return _cachedEnemyLaserArt;
                case EnemyShotVisualKind.Vinyl: return _cachedEnemyVinylArt;
                default: return null;
            }
        }

        private void ConfigurePlayerSprite(WeaponType weaponType, Sprite customSprite, Color color, bool isEvolved)
        {
            Sprite artSprite = customSprite != null ? customSprite : GetFallbackProjectileArt(weaponType);
            float visualScale = _baseScale;

            if (artSprite != null)
            {
                _sr.sprite = artSprite;
                _sr.color = Color.white;

                float rawH = Mathf.Max(0.1f, artSprite.bounds.size.y);
                float targetSize;
                if (weaponType == WeaponType.NeonSkateboard)
                {
                    targetSize = isEvolved ? 1.30f : 1.15f;
                }
                else if (weaponType == WeaponType.SodaGrenade)
                {
                    targetSize = _isSubCluster ? 0.60f : (isEvolved ? 0.90f : 0.80f);
                }
                else
                {
                    targetSize = isEvolved ? 0.76f : 0.65f;
                }
                visualScale = targetSize / rawH;
            }
            else
            {
                _sr.sprite = ProceduralArt.GetCircleSprite();
                _sr.color = Color.Lerp(color, Color.white, 0.35f);
            }

            _sr.sortingOrder = 56;
            _haloSr.sortingOrder = 54;
            _haloSr.color = new Color(color.r, color.g, color.b, isEvolved ? 0.76f : 0.56f);
            float haloScale = artSprite != null
                ? Mathf.Max(1.35f, artSprite.bounds.size.y * (isEvolved ? 1.55f : 1.32f))
                : (isEvolved ? 2.45f : 2.0f);
            _haloSr.transform.localScale = Vector3.one * haloScale;

            _visualRoot.localPosition = Vector3.zero;
            _visualRoot.localScale = Vector3.one * visualScale;
            _visualRoot.localRotation = Quaternion.identity;
        }

        public void InitEnemyShot(
            Vector3 startPos,
            Vector2 velocity,
            float damage,
            Color color,
            float radius = 0.25f,
            float maxLifetime = 6f,
            EnemyShotVisualKind visualKind = EnemyShotVisualKind.Default)
        {
            PrepareBase(Mode.EnemyShot, startPos, color, maxLifetime);

            _enemyVisualKind = visualKind;
            _velocity = velocity;
            _damage = damage;
            _hitRadius = Mathf.Max(0.16f, radius);
            _trailTimer = 0.06f;

            Sprite enemyArt = GetEnemyShotArt(visualKind);
            if (enemyArt != null)
            {
                _sr.sprite = enemyArt;
                _sr.color = Color.white;
                float rawH = Mathf.Max(0.1f, enemyArt.bounds.size.y);
                float targetH = visualKind == EnemyShotVisualKind.Vinyl ? 0.92f : (visualKind == EnemyShotVisualKind.Laser ? 0.78f : 0.72f);
                _baseScale = targetH / rawH;
                _haloSr.transform.localScale = Vector3.one * Mathf.Max(1.25f, rawH * 1.45f);
            }
            else
            {
                _sr.sprite = ProceduralArt.GetCircleSprite();
                _sr.color = Color.Lerp(color, Color.white, 0.35f);
                _baseScale = _hitRadius * 2.15f;
                _haloSr.transform.localScale = Vector3.one * 2.35f;
            }

            _sr.sortingOrder = 62;
            _haloSr.sortingOrder = 60;
            _haloSr.color = new Color(color.r, color.g, color.b, 0.62f);

            _shadowSr.gameObject.SetActive(false);
            _visualRoot.localPosition = Vector3.zero;
            _visualRoot.localScale = Vector3.one * _baseScale;
            if (visualKind == EnemyShotVisualKind.Laser && _velocity.sqrMagnitude > 0.001f)
            {
                float ang = Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg;
                _visualRoot.localRotation = Quaternion.Euler(0f, 0f, ang);
            }
            else
            {
                _visualRoot.localRotation = Quaternion.identity;
            }
        }

        private void PrepareBase(Mode mode, Vector3 pos, Color color, float maxLifetime)
        {
            EnsureVisuals();

            _isReleased = false;
            _mode = mode;
            _elapsed = 0f;
            _maxLifetime = Mathf.Max(0.05f, maxLifetime);
            _baseColor = color;
            _hitIds.Clear();

            transform.position = new Vector3(pos.x, pos.y, 0f);
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (!ActiveProjectiles.Contains(this))
            {
                ActiveProjectiles.Add(this);
            }
        }

        private void Update()
        {
            if (_isReleased)
            {
                return;
            }

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat)
                {
                    ReleaseNow();
                    return;
                }

                if (gm.State != GameState.Playing && gm.State != GameState.BossWarning)
                {
                    return;
                }
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _elapsed += dt;

            if (_mode == Mode.EnemyShot)
            {
                UpdateEnemyShot(dt);
            }
            else
            {
                UpdatePlayerWeapon(dt);
            }
        }

        private void UpdateEnemyShot(float dt)
        {
            transform.position += (Vector3)(_velocity * dt);
            float pulse = 1f + 0.10f * Mathf.Sin(_elapsed * 18f);
            _visualRoot.localScale = Vector3.one * (_baseScale * pulse);

            if (_enemyVisualKind == EnemyShotVisualKind.Vinyl)
            {
                _visualRoot.Rotate(0f, 0f, 760f * dt);
            }
            else if (_enemyVisualKind == EnemyShotVisualKind.Soda)
            {
                _visualRoot.Rotate(0f, 0f, -280f * dt);
            }

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = _enemyVisualKind == EnemyShotVisualKind.Laser ? 0.045f : 0.075f;
                VfxManager.Instance?.SpawnTrailDot(transform.position, _baseColor, _hitRadius * 1.45f, 0.14f);
            }

            SideScrollerPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && !player.IsInvulnerable)
            {
                Vector2 delta = (Vector2)transform.position - (Vector2)player.transform.position;
                float hitDist = _hitRadius + player.HitRadius;
                if (delta.sqrMagnitude <= hitDist * hitDist)
                {
                    Vector2 kbDir = _velocity.sqrMagnitude > 0.0025f
                        ? _velocity.normalized
                        : (delta.sqrMagnitude > 0.0004f ? -delta.normalized : Vector2.right);
                    player.TakeDamage(_damage, kbDir);
                    VfxManager.Instance?.SpawnShockwave(transform.position, 0.85f, _baseColor, 0.20f);
                    VfxManager.Instance?.SpawnBurstSparks(transform.position, _baseColor, 6, 4.8f, 0.24f);
                    ReleaseNow();
                    return;
                }
            }

            if (_elapsed >= _maxLifetime || IsFarOutsideArena(transform.position))
            {
                ReleaseNow();
            }
        }

        private void UpdatePlayerWeapon(float dt)
        {
            if (_weaponType == WeaponType.SodaGrenade)
            {
                UpdateSodaGrenade(dt);
                return;
            }

            if (_weaponType == WeaponType.NeonSkateboard)
            {
                UpdateNeonSkateboard(dt);
                return;
            }

            // 360-degree BobaGatling neon tracer shot.
            Vector3 step = (Vector3)(_velocity * dt);
            transform.position += step;
            _traveledDistance += step.magnitude;

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = _isEvolved ? 0.028f : 0.045f;
                VfxManager.Instance?.SpawnTrailDot(transform.position, _baseColor, _baseScale * (_isEvolved ? 0.95f : 0.75f), 0.13f);
            }

            CheckCrateHit();
            if (_isReleased)
            {
                return;
            }

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase enemy = enemies[i];
                    if (enemy == null || enemy.IsDead)
                    {
                        continue;
                    }

                    int id = enemy.GetInstanceID();
                    if (_hitIds.Contains(id))
                    {
                        continue;
                    }

                    Vector2 delta = (Vector2)enemy.transform.position - (Vector2)transform.position;
                    float hitDist = _hitRadius + enemy.HitRadius;
                    if (delta.sqrMagnitude <= hitDist * hitDist)
                    {
                        _hitIds.Add(id);
                        Vector2 kbDir = _velocity.sqrMagnitude > 0.001f ? _velocity.normalized : Vector2.right;
                        bool triggerPyro = (_triggersPyroBurst || _pierceRemaining >= 2) && enemy.IsBurning;
                        enemy.TakeDamage2D(_damage, _isCrit || triggerPyro, kbDir * _knockback);

                        // Real-time Elemental Synergy: Burning (NeonSkateboard) + Piercing Rifle/Barrett => 「爆燃穿甲」!
                        if (triggerPyro)
                        {
                            enemy.ConsumeBurn();
                            TriggerPyroArmorBurst(enemy.transform.position, _damage * 1.35f, spawner);
                        }

                        _pierceRemaining--;
                        if (_pierceRemaining <= 0)
                        {
                            if (_bounceRemaining > 0 && TryBounceToNextEnemy(spawner))
                            {
                                _bounceRemaining--;
                                _pierceRemaining = 1;
                                break;
                            }

                            ReleaseNow();
                            return;
                        }
                    }
                }
            }

            if (_elapsed >= _maxLifetime || IsFarOutsideArena(transform.position))
            {
                ReleaseNow();
            }
        }

        private void UpdateSodaGrenade(float dt)
        {
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _arcDuration));
            Vector3 groundPos = Vector3.Lerp(_arcStart, _arcTarget, t);
            transform.position = groundPos;

            float height = Mathf.Sin(t * Mathf.PI) * _arcHeight;
            _visualRoot.localPosition = new Vector3(0f, height, 0f);
            _visualRoot.Rotate(0f, 0f, -460f * dt);

            float shadowScale = Mathf.Lerp(0.62f, 0.30f, Mathf.Sin(t * Mathf.PI));
            _shadowSr.transform.localScale = new Vector3(shadowScale, shadowScale * 0.5f, 1f);

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.045f;
                VfxManager.Instance?.SpawnTrailDot(transform.position + _visualRoot.localPosition, _baseColor, _baseScale * 0.72f, 0.16f);
            }

            if (t >= 1f || _elapsed >= _maxLifetime)
            {
                ExplodeSodaGrenade();
            }
        }

        private void ExplodeSodaGrenade()
        {
            Vector3 blastPos = transform.position;
            float radius = Mathf.Max(1.25f, _splashRadius);
            float slowTime = _isEvolved ? 2.6f : 1.8f;

            // Double street-neon comic shockwave + vibrant graffiti spray decal + fizz sparks + boom SFX.
            VfxManager.Instance?.SpawnInkSplashDecal(blastPos, new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0.38f), _isSubCluster ? 0.85f : 1.55f, 1.9f);
            VfxManager.Instance?.SpawnShockwave(blastPos, radius, _baseColor, 0.34f);
            VfxManager.Instance?.SpawnShockwave(blastPos, radius * 0.65f, Color.Lerp(_baseColor, Color.white, 0.5f), 0.24f);
            VfxManager.Instance?.SpawnBurstSparks(blastPos, _baseColor, _isSubCluster ? 6 : 12, 6.2f, 0.34f);
            SoundManager.Instance?.PlayExplosion();

            if (!_isSubCluster && GameManager.Instance != null && GameManager.Instance.CameraRig != null)
            {
                GameManager.Instance.CameraRig.Shake(0.14f, 0.15f);
                GameManager.Instance.CameraRig.PunchFov(-1.8f, 0.15f);
            }

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase enemy = enemies[i];
                    if (enemy == null || enemy.IsDead)
                    {
                        continue;
                    }
                    Vector2 delta = (Vector2)enemy.transform.position - (Vector2)blastPos;
                    float effective = radius + enemy.HitRadius * 0.65f;
                    if (delta.sqrMagnitude <= effective * effective)
                    {
                        Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * _knockback : Vector2.right * _knockback;
                        enemy.ApplyWet(4.2f);
                        enemy.TakeDamage2D(_damage, _isCrit, kb, slowTime, 0f);
                    }
                }
            }

            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel != null && !barrel.IsDetonated)
                {
                    float d2 = ((Vector2)barrel.transform.position - (Vector2)blastPos).sqrMagnitude;
                    float r = radius + barrel.HitRadius;
                    if (d2 <= r * r)
                    {
                        barrel.Detonate(false);
                    }
                }
            }

            for (int i = SupplyCrate.ActiveCrates.Count - 1; i >= 0; i--)
            {
                SupplyCrate crate = SupplyCrate.ActiveCrates[i];
                if (crate != null && !crate.IsBroken)
                {
                    float d2 = ((Vector2)crate.transform.position - (Vector2)blastPos).sqrMagnitude;
                    float r = radius + crate.HitRadius;
                    if (d2 <= r * r)
                    {
                        crate.BreakCrate();
                    }
                }
            }

            // Evolved cluster split: 3 secondary radial cluster grenades.
            if (_isEvolved && !_isSubCluster)
            {
                float startAng = Random.Range(0f, 360f);
                for (int i = 0; i < 3; i++)
                {
                    float rad = (startAng + i * 120f) * Mathf.Deg2Rad;
                    Vector3 clusterTarget = blastPos + new Vector3(Mathf.Cos(rad) * 2.1f, Mathf.Sin(rad) * 1.9f, 0f);
                    SpawnSodaGrenadeLob(
                        blastPos,
                        clusterTarget,
                        0.34f,
                        _damage * 0.52f,
                        false,
                        radius * 0.68f,
                        _knockback * 0.6f,
                        true,
                        _baseColor,
                        null,
                        _baseScale * 0.72f,
                        true);
                }
            }

            ReleaseNow();
        }

        private void UpdateNeonSkateboard(float dt)
        {
            SideScrollerPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            float speed = Mathf.Max(6.5f, _velocity.magnitude);

            if (!_returning)
            {
                Vector3 step = (Vector3)(_velocity * dt);
                transform.position += step;
                _traveledDistance += step.magnitude;

                Vector3 pos = transform.position;
                bool hitEdge = pos.x <= GameManager.ArenaMinX + 0.35f || pos.x >= GameManager.ArenaMaxX - 0.35f ||
                               pos.y <= GameManager.ArenaMinY + 0.35f || pos.y >= GameManager.ArenaMaxY - 0.35f;

                if (_traveledDistance >= _maxRange || hitEdge)
                {
                    _returning = true;
                    _hitIds.Clear();
                    VfxManager.Instance?.SpawnShockwave(pos, 1.25f, _baseColor, 0.22f);
                }
            }
            else
            {
                Vector3 targetPos = player != null
                    ? player.transform.position
                    : transform.position - (Vector3)_velocity.normalized * 6f;
                Vector2 toTarget = (Vector2)(targetPos - transform.position);
                float dist = toTarget.magnitude;

                if (player != null && dist <= 0.72f)
                {
                    ReleaseNow();
                    return;
                }

                if (dist > 0.001f)
                {
                    Vector2 dir = toTarget / dist;
                    transform.position += (Vector3)(dir * (speed * 1.22f * dt));
                }
            }

            // Fast neon spin!
            _visualRoot.Rotate(0f, 0f, (_isEvolved ? 920f : 680f) * dt);

            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.038f;
                Color trailCol = _isEvolved ? new Color(1f, 0.42f, 0.16f) : _baseColor;
                VfxManager.Instance?.SpawnTrailDot(transform.position, trailCol, _baseScale * 1.05f, 0.18f);
            }

            CheckCrateHit();

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase enemy = enemies[i];
                    if (enemy == null || enemy.IsDead)
                    {
                        continue;
                    }

                    int id = enemy.GetInstanceID();
                    if (_hitIds.Contains(id))
                    {
                        continue;
                    }

                    Vector2 delta = (Vector2)enemy.transform.position - (Vector2)transform.position;
                    float hitDist = _hitRadius + enemy.HitRadius;
                    if (delta.sqrMagnitude <= hitDist * hitDist)
                    {
                        _hitIds.Add(id);
                        Vector2 kbDir = delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.right;
                        enemy.ApplyBurn(4.2f, _damage * 0.22f);
                        enemy.TakeDamage2D(_damage, _isCrit, kbDir * _knockback);
                        VfxManager.Instance?.SpawnBurstSparks(enemy.transform.position, _baseColor, 5, 4.8f, 0.22f);
                    }
                }

                // Fiery flame-trail shockwave ticks along the skateboard path.
                _fireTickTimer -= dt;
                if (_fireTickTimer <= 0f)
                {
                    _fireTickTimer = _isEvolved ? 0.18f : 0.34f;
                    Color flameCol = _isEvolved ? new Color(1f, 0.38f, 0.14f) : _baseColor;
                    float burstRadius = _isEvolved ? Mathf.Max(1.65f, _splashRadius) : 1.05f;
                    VfxManager.Instance?.SpawnShockwave(transform.position, burstRadius, flameCol, 0.22f);

                    if (_isEvolved)
                    {
                        for (int i = enemies.Count - 1; i >= 0; i--)
                        {
                            EnemyBase enemy = enemies[i];
                            if (enemy == null || enemy.IsDead)
                            {
                                continue;
                            }
                            Vector2 delta = (Vector2)enemy.transform.position - (Vector2)transform.position;
                            float r = burstRadius + enemy.HitRadius;
                            if (delta.sqrMagnitude <= r * r)
                            {
                                enemy.ApplyBurn(4.2f, _damage * 0.20f);
                                enemy.TakeDamage2D(_damage * 0.45f, false, Vector2.zero);
                            }
                        }
                    }
                }
            }

            if (_elapsed >= _maxLifetime)
            {
                ReleaseNow();
            }
        }

        private bool TryBounceToNextEnemy(LaneEnemySpawner spawner)
        {
            EnemyBase best = null;
            float bestDistSqr = 7.5f * 7.5f;
            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead || _hitIds.Contains(e.GetInstanceID()))
                {
                    continue;
                }
                float d2 = ((Vector2)e.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (d2 < bestDistSqr)
                {
                    bestDistSqr = d2;
                    best = e;
                }
            }

            if (best == null)
            {
                return false;
            }

            float speed = Mathf.Max(9f, _velocity.magnitude);
            Vector2 dir = ((Vector2)best.transform.position - (Vector2)transform.position).normalized;
            _velocity = dir * speed;
            UpdateHeadingRotation();
            return true;
        }

        private static void TriggerPyroArmorBurst(Vector3 center, float blastDmg, LaneEnemySpawner spawner)
        {
            Color pyroOrange = new Color(1f, 0.46f, 0.12f);
            float blastRadius = 2.45f;
            VfxManager.Instance?.SpawnShockwave(center, blastRadius, pyroOrange, 0.30f);
            VfxManager.Instance?.SpawnBurstSparks(center, new Color(1f, 0.82f, 0.20f), 10, 6.5f, 0.30f);
            SoundManager.Instance?.PlayExplosion();
            DamagePopup.Spawn(center + new Vector3(0f, 1.05f, 0f), "爆裂追击!", pyroOrange, true);
            GameManager.Instance?.NotifyElementalSynergy("爆裂追击");

            if (spawner == null) return;
            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead) continue;
                Vector2 delta = (Vector2)e.transform.position - (Vector2)center;
                float r = blastRadius + e.HitRadius;
                if (delta.sqrMagnitude <= r * r)
                {
                    Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * 3.2f : Vector2.right * 3.2f;
                    e.TakeDamage2D(blastDmg, true, kb);
                }
            }
        }

        private bool CheckCrateHit()
        {
            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated) continue;
                Vector2 bDelta = (Vector2)barrel.transform.position - (Vector2)transform.position;
                float bDist = _hitRadius + barrel.HitRadius;
                if (bDelta.sqrMagnitude <= bDist * bDist)
                {
                    barrel.TakeHit(_damage);
                    if (_weaponType == WeaponType.BobaGatling)
                    {
                        _pierceRemaining--;
                        if (_pierceRemaining <= 0)
                        {
                            ReleaseNow();
                        }
                    }
                    return true;
                }
            }

            for (int i = SupplyCrate.ActiveCrates.Count - 1; i >= 0; i--)
            {
                SupplyCrate crate = SupplyCrate.ActiveCrates[i];
                if (crate == null || crate.IsBroken)
                {
                    continue;
                }

                Vector2 delta = (Vector2)crate.transform.position - (Vector2)transform.position;
                float hitDist = _hitRadius + crate.HitRadius;
                if (delta.sqrMagnitude <= hitDist * hitDist)
                {
                    crate.BreakCrate();
                    if (_weaponType == WeaponType.BobaGatling)
                    {
                        _pierceRemaining--;
                        if (_pierceRemaining <= 0)
                        {
                            ReleaseNow();
                        }
                    }
                    return true;
                }
            }
            return false;
        }

        private void UpdateHeadingRotation()
        {
            if (_velocity.sqrMagnitude > 0.001f && _weaponType != WeaponType.NeonSkateboard && _weaponType != WeaponType.SodaGrenade)
            {
                float angle = Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg;
                _visualRoot.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
            else
            {
                _visualRoot.localRotation = Quaternion.identity;
            }
        }

        private static bool IsFarOutsideArena(Vector3 pos)
        {
            return pos.x < GameManager.ArenaMinX - 3.5f ||
                   pos.x > GameManager.ArenaMaxX + 3.5f ||
                   pos.y < GameManager.ArenaMinY - 3.5f ||
                   pos.y > GameManager.ArenaMaxY + 3.5f;
        }

        public void ReleaseNow()
        {
            if (_isReleased)
            {
                return;
            }
            _isReleased = true;
            ActiveProjectiles.Remove(this);

            if (PoolManager.Instance != null)
            {
                PoolManager.Instance.Release(PoolKey, this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
