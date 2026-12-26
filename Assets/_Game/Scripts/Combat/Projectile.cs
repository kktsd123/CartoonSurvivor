using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class Projectile : MonoBehaviour
    {
        public const string PoolKey = "Combat.Projectile";
        public static readonly List<Projectile> ActiveProjectiles = new List<Projectile>();

        private static bool _projArtLoaded;
        private static Sprite _cachedBobaArt, _cachedSodaArt, _cachedSkateArt;
        private static Sprite _cachedEnemySodaArt, _cachedEnemyLaserArt, _cachedEnemyVinylArt;

        private enum Mode { PlayerWeapon, EnemyShot }

        private Transform _visualRoot;
        private SpriteRenderer _sr, _haloSr, _shadowSr;
        private readonly HashSet<int> _hitIds = new HashSet<int>();

        private Mode _mode;
        private WeaponType _weaponType;
        private EnemyShotVisualKind _enemyVisualKind;
        private bool _triggersPyroBurst, _isCrit, _isEvolved, _isSubCluster, _returning, _isReleased;
        private Vector2 _velocity;
        private Vector3 _arcStart, _arcTarget;
        private float _arcDuration, _arcHeight, _damage, _splashRadius, _knockback, _hitRadius;
        private float _elapsed, _maxLifetime, _maxRange, _traveledDistance, _fireTickTimer, _trailTimer, _baseScale;
        private int _pierceRemaining, _bounceRemaining;
        private Color _baseColor;

        private static Projectile Acquire() =>
            PoolManager.Instance != null ? PoolManager.Instance.Get<Projectile>(PoolKey, CreateInstance) : CreateInstance();

        private static Projectile CreateInstance()
        {
            Projectile p = new GameObject("Projectile").AddComponent<Projectile>();
            p.EnsureVisuals();
            return p;
        }

        private static SpriteRenderer MakePart(Transform parent, string name, Sprite spr, int order, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.sortingOrder = order;
            return sr;
        }

        private void EnsureVisuals()
        {
            if (_visualRoot == null)
            {
                _sr = MakePart(transform, "Visual", null, 56, Vector3.one);
                _visualRoot = _sr.transform;
            }
            _haloSr ??= MakePart(_visualRoot, "Halo", ProceduralArt.GetGlowSprite(), 54, Vector3.one * 2.15f);
            if (_shadowSr == null)
            {
                _shadowSr = MakePart(transform, "GroundShadow", ProceduralArt.GetCircleSprite(), 6, new Vector3(0.55f, 0.28f, 1f));
                _shadowSr.color = new Color(0f, 0f, 0f, 0.32f);
                _shadowSr.gameObject.SetActive(false);
            }
        }

        public static void ClearAll()
        {
            for (int i = ActiveProjectiles.Count - 1; i >= 0; i--) ActiveProjectiles[i]?.ReleaseNow();
            ActiveProjectiles.Clear();
        }

        public static int ClearEnemyProjectilesInRadius(Vector3 center, float radius)
        {
            float rSqr = radius * radius;
            int cleared = 0;
            for (int i = ActiveProjectiles.Count - 1; i >= 0; i--)
            {
                Projectile p = ActiveProjectiles[i];
                if (p == null || p._isReleased || p._mode != Mode.EnemyShot) continue;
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
            WeaponType weaponType, Vector3 startPos, Vector2 velocity, float damage, bool isCrit, int pierce,
            float splashRadius, float knockback, float hitRadius, float maxLifetime, bool isEvolved, Color color,
            Sprite customSprite, float visualScale, int bounceCount = 0, float maxRange = 10f,
            bool isSubCluster = false, bool triggersPyroBurst = false)
        {
            Projectile p = Acquire();
            p.InitPlayerProjectile(weaponType, startPos, velocity, damage, isCrit, pierce, splashRadius,
                knockback, hitRadius, maxLifetime, isEvolved, color, customSprite, visualScale,
                bounceCount, maxRange, isSubCluster, triggersPyroBurst);
            return p;
        }

        public static Projectile SpawnSodaGrenadeLob(
            Vector3 startPos, Vector3 targetPos, float flightDuration, float damage, bool isCrit,
            float splashRadius, float knockback, bool isEvolved, Color color, Sprite customSprite,
            float visualScale, bool isSubCluster = false)
        {
            Projectile p = Acquire();
            p.InitSodaGrenadeLob(startPos, targetPos, flightDuration, damage, isCrit, splashRadius,
                knockback, isEvolved, color, customSprite, visualScale, isSubCluster);
            return p;
        }

        public static Projectile SpawnEnemyShot(
            Vector3 startPos, Vector2 velocity, float damage, Color color, float radius = 0.25f,
            float maxLifetime = 6f, EnemyShotVisualKind visualKind = EnemyShotVisualKind.Default)
        {
            Projectile p = Acquire();
            p.InitEnemyShot(startPos, velocity, damage, color, radius, maxLifetime, visualKind);
            return p;
        }

        public static void SpawnLightningBolt(Vector3 groundPos, Color color, float width = 0.34f, float duration = 0.22f) =>
            VfxManager.Instance?.SpawnLightningArc(new Vector3(groundPos.x + Random.Range(-0.55f, 0.55f), groundPos.y + 6.5f, 0f), groundPos, color, duration);

        public static void SpawnLightningArc(Vector3 fromPos, Vector3 toPos, Color color, float width = 0.18f, float duration = 0.20f) =>
            VfxManager.Instance?.SpawnLightningArc(fromPos, toPos, color, duration);

        public static void ExecutePowerBankStrike(
            EnemyBase primaryTarget, float damage, bool isCrit, float splashRadius,
            float knockback, int chainCount, bool isEvolved, Color color)
        {
            if (primaryTarget == null || primaryTarget.IsDead) return;
            Vector3 strikePos = primaryTarget.transform.position;
            float stunSec = isEvolved ? 0.65f : 0.42f;
            Color electroCyan = new Color(0.18f, 0.96f, 1f);

            SpawnLightningBolt(strikePos, color, isEvolved ? 0.48f : 0.34f, 0.24f);
            VfxManager.Instance?.SpawnShockwave(strikePos, Mathf.Max(1.35f, splashRadius), color, 0.32f);
            VfxManager.Instance?.SpawnBurstSparks(strikePos, Color.Lerp(color, Color.white, 0.35f), isEvolved ? 10 : 6, 5.5f, 0.28f);

            HashSet<int> chained = new HashSet<int> { primaryTarget.GetInstanceID() };
            bool electro = primaryTarget.IsWet;
            if (electro)
            {
                primaryTarget.ConsumeWet();
                VfxManager.Instance?.SpawnShockwave(strikePos, Mathf.Max(2.6f, splashRadius * 1.45f), electroCyan, 0.36f);
                DamagePopup.Spawn(strikePos + new Vector3(0f, 1.05f, 0f), "超载电爆!", electroCyan, true);
                GameManager.Instance?.NotifyElementalSynergy("超载电爆");
                chainCount += 3;
            }
            primaryTarget.TakeDamage2D(electro ? damage * 2.0f : damage, isCrit || electro, Vector2.zero, 0f, stunSec);

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null) return;
            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;

            if (splashRadius > 0.2f)
            {
                float sqrSplash = splashRadius * splashRadius;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead || e == primaryTarget) continue;
                    Vector2 delta = (Vector2)e.transform.position - (Vector2)strikePos;
                    if (delta.sqrMagnitude <= sqrSplash)
                        e.TakeDamage2D(damage * 0.55f, false, delta.sqrMagnitude > 0.001f ? delta.normalized * (knockback * 0.5f) : Vector2.zero, 0f, stunSec * 0.6f);
                }
            }

            Vector3 curPos = strikePos;
            float chainR2 = (isEvolved ? 6.8f : 5.4f) * (isEvolved ? 6.8f : 5.4f);
            float chainDmg = damage * (isEvolved ? 0.85f : 0.72f);
            for (int c = 0; c < chainCount; c++)
            {
                EnemyBase next = null;
                float bestD2 = chainR2;
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyBase cand = enemies[i];
                    if (cand == null || cand.IsDead || chained.Contains(cand.GetInstanceID())) continue;
                    float d2 = ((Vector2)cand.transform.position - (Vector2)curPos).sqrMagnitude;
                    if (d2 < bestD2) { bestD2 = d2; next = cand; }
                }
                if (next == null) break;

                chained.Add(next.GetInstanceID());
                Vector3 nextPos = next.transform.position;
                bool wet = next.IsWet;
                if (wet)
                {
                    next.ConsumeWet();
                    DamagePopup.Spawn(nextPos + new Vector3(0f, 0.95f, 0f), "超载电爆!", electroCyan, true);
                    GameManager.Instance?.NotifyElementalSynergy("超载电爆");
                }
                VfxManager.Instance?.SpawnLightningArc(curPos, nextPos, wet ? electroCyan : color, 0.22f);
                next.TakeDamage2D(wet ? chainDmg * 2.0f : chainDmg, wet || (isCrit && isEvolved), Vector2.zero, 0f, stunSec * 0.75f);
                curPos = nextPos;
            }
        }

        public void InitPlayerProjectile(
            WeaponType weaponType, Vector3 startPos, Vector2 velocity, float damage, bool isCrit, int pierce,
            float splashRadius, float knockback, float hitRadius, float maxLifetime, bool isEvolved, Color color,
            Sprite customSprite, float visualScale, int bounceCount = 0, float maxRange = 10f,
            bool isSubCluster = false, bool triggersPyroBurst = false)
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
            Vector3 startPos, Vector3 targetPos, float flightDuration, float damage, bool isCrit,
            float splashRadius, float knockback, bool isEvolved, Color color, Sprite customSprite,
            float visualScale, bool isSubCluster = false)
        {
            float dur = Mathf.Clamp(flightDuration, 0.28f, 0.90f);
            PrepareBase(Mode.PlayerWeapon, startPos, color, dur + 0.1f);
            _weaponType = WeaponType.SodaGrenade;
            _arcStart = new Vector3(startPos.x, startPos.y, 0f);
            _arcTarget = new Vector3(
                Mathf.Clamp(targetPos.x, GameManager.ArenaMinX + 0.5f, GameManager.ArenaMaxX - 0.5f),
                Mathf.Clamp(targetPos.y, GameManager.ArenaMinY + 0.5f, GameManager.ArenaMaxY - 0.5f), 0f);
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

        private void ConfigurePlayerSprite(WeaponType weaponType, Sprite customSprite, Color color, bool isEvolved)
        {
            EnsureProjectileArtLoaded();
            Sprite art = customSprite != null ? customSprite : weaponType switch
            {
                WeaponType.BobaGatling => _cachedBobaArt,
                WeaponType.SodaGrenade => _cachedSodaArt,
                WeaponType.NeonSkateboard => _cachedSkateArt,
                _ => null
            };

            float visualScale = _baseScale;
            if (art != null)
            {
                _sr.sprite = art;
                _sr.color = Color.white;
                float targetSize = weaponType == WeaponType.NeonSkateboard ? (isEvolved ? 1.30f : 1.15f)
                    : (weaponType == WeaponType.SodaGrenade ? (_isSubCluster ? 0.60f : (isEvolved ? 0.90f : 0.80f)) : (isEvolved ? 0.76f : 0.65f));
                visualScale = targetSize / Mathf.Max(0.1f, art.bounds.size.y);
            }
            else
            {
                _sr.sprite = ProceduralArt.GetCircleSprite();
                _sr.color = Color.Lerp(color, Color.white, 0.35f);
            }

            _sr.sortingOrder = 56;
            _haloSr.sortingOrder = 54;
            _haloSr.color = new Color(color.r, color.g, color.b, isEvolved ? 0.76f : 0.56f);
            _haloSr.transform.localScale = Vector3.one * (art != null ? Mathf.Max(1.35f, art.bounds.size.y * (isEvolved ? 1.55f : 1.32f)) : (isEvolved ? 2.45f : 2.0f));
            _visualRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            _visualRoot.localScale = Vector3.one * visualScale;
        }

        public void InitEnemyShot(
            Vector3 startPos, Vector2 velocity, float damage, Color color, float radius = 0.25f,
            float maxLifetime = 6f, EnemyShotVisualKind visualKind = EnemyShotVisualKind.Default)
        {
            PrepareBase(Mode.EnemyShot, startPos, color, maxLifetime);
            _enemyVisualKind = visualKind;
            _velocity = velocity;
            _damage = damage;
            _hitRadius = Mathf.Max(0.16f, radius);
            _trailTimer = 0.06f;

            EnsureProjectileArtLoaded();
            Sprite art = visualKind switch
            {
                EnemyShotVisualKind.Soda => _cachedEnemySodaArt,
                EnemyShotVisualKind.Laser => _cachedEnemyLaserArt,
                EnemyShotVisualKind.Vinyl => _cachedEnemyVinylArt,
                _ => null
            };

            if (art != null)
            {
                _sr.sprite = art;
                _sr.color = Color.white;
                float rawH = Mathf.Max(0.1f, art.bounds.size.y);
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

            Quaternion rot = (visualKind == EnemyShotVisualKind.Laser && _velocity.sqrMagnitude > 0.001f)
                ? Quaternion.Euler(0f, 0f, Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg)
                : Quaternion.identity;
            _visualRoot.SetLocalPositionAndRotation(Vector3.zero, rot);
            _visualRoot.localScale = Vector3.one * _baseScale;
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
            transform.SetPositionAndRotation(new Vector3(pos.x, pos.y, 0f), Quaternion.identity);
            transform.localScale = Vector3.one;
            if (!ActiveProjectiles.Contains(this)) ActiveProjectiles.Add(this);
        }

        private void TickTrail(float dt, float interval, Vector3 pos, Color col, float scale, float dur)
        {
            if ((_trailTimer -= dt) <= 0f)
            {
                _trailTimer = interval;
                VfxManager.Instance?.SpawnTrailDot(pos, col, scale, dur);
            }
        }

        private void Update()
        {
            if (_isReleased) return;
            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat) { ReleaseNow(); return; }
                if (gm.State != GameState.Playing && gm.State != GameState.BossWarning) return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _elapsed += dt;
            if (_mode == Mode.EnemyShot) UpdateEnemyShot(dt);
            else UpdatePlayerWeapon(dt);
        }

        private void UpdateEnemyShot(float dt)
        {
            transform.position += (Vector3)(_velocity * dt);
            _visualRoot.localScale = Vector3.one * (_baseScale * (1f + 0.10f * Mathf.Sin(_elapsed * 18f)));
            if (_enemyVisualKind == EnemyShotVisualKind.Vinyl) _visualRoot.Rotate(0f, 0f, 760f * dt);
            else if (_enemyVisualKind == EnemyShotVisualKind.Soda) _visualRoot.Rotate(0f, 0f, -280f * dt);

            TickTrail(dt, _enemyVisualKind == EnemyShotVisualKind.Laser ? 0.045f : 0.075f, transform.position, _baseColor, _hitRadius * 1.45f, 0.14f);

            SideScrollerPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && !player.IsInvulnerable)
            {
                Vector2 delta = (Vector2)transform.position - (Vector2)player.transform.position;
                float hitDist = _hitRadius + player.HitRadius;
                if (delta.sqrMagnitude <= hitDist * hitDist)
                {
                    Vector2 kbDir = _velocity.sqrMagnitude > 0.0025f ? _velocity.normalized : (delta.sqrMagnitude > 0.0004f ? -delta.normalized : Vector2.right);
                    player.TakeDamage(_damage, kbDir);
                    VfxManager.Instance?.SpawnShockwave(transform.position, 0.85f, _baseColor, 0.20f);
                    VfxManager.Instance?.SpawnBurstSparks(transform.position, _baseColor, 6, 4.8f, 0.24f);
                    ReleaseNow();
                    return;
                }
            }
            if (_elapsed >= _maxLifetime || IsFarOutsideArena(transform.position)) ReleaseNow();
        }

        private void UpdatePlayerWeapon(float dt)
        {
            if (_weaponType == WeaponType.SodaGrenade) { UpdateSodaGrenade(dt); return; }
            if (_weaponType == WeaponType.NeonSkateboard) { UpdateNeonSkateboard(dt); return; }

            Vector3 step = (Vector3)(_velocity * dt);
            transform.position += step;
            _traveledDistance += step.magnitude;
            TickTrail(dt, _isEvolved ? 0.028f : 0.045f, transform.position, _baseColor, _baseScale * (_isEvolved ? 0.95f : 0.75f), 0.13f);

            CheckCrateHit();
            if (_isReleased) return;

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase enemy = enemies[i];
                    if (enemy == null || enemy.IsDead) continue;
                    int id = enemy.GetInstanceID();
                    if (_hitIds.Contains(id)) continue;

                    float hitDist = _hitRadius + enemy.HitRadius;
                    if (((Vector2)enemy.transform.position - (Vector2)transform.position).sqrMagnitude <= hitDist * hitDist)
                    {
                        _hitIds.Add(id);
                        Vector2 kbDir = _velocity.sqrMagnitude > 0.001f ? _velocity.normalized : Vector2.right;
                        bool triggerPyro = (_triggersPyroBurst || _pierceRemaining >= 2) && enemy.IsBurning;
                        enemy.TakeDamage2D(_damage, _isCrit || triggerPyro, kbDir * _knockback);
                        if (triggerPyro) { enemy.ConsumeBurn(); TriggerPyroArmorBurst(enemy.transform.position, _damage * 1.35f, spawner); }

                        if (--_pierceRemaining <= 0)
                        {
                            if (_bounceRemaining > 0 && TryBounceToNextEnemy(spawner)) { _bounceRemaining--; _pierceRemaining = 1; break; }
                            ReleaseNow();
                            return;
                        }
                    }
                }
            }
            if (_elapsed >= _maxLifetime || IsFarOutsideArena(transform.position)) ReleaseNow();
        }

        private void UpdateSodaGrenade(float dt)
        {
            float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.1f, _arcDuration));
            transform.position = Vector3.Lerp(_arcStart, _arcTarget, t);
            float arcSin = Mathf.Sin(t * Mathf.PI);
            _visualRoot.localPosition = new Vector3(0f, arcSin * _arcHeight, 0f);
            _visualRoot.Rotate(0f, 0f, -460f * dt);

            float shadowScale = Mathf.Lerp(0.62f, 0.30f, arcSin);
            _shadowSr.transform.localScale = new Vector3(shadowScale, shadowScale * 0.5f, 1f);
            TickTrail(dt, 0.045f, transform.position + _visualRoot.localPosition, _baseColor, _baseScale * 0.72f, 0.16f);

            if (t >= 1f || _elapsed >= _maxLifetime) ExplodeSodaGrenade();
        }

        private void ExplodeSodaGrenade()
        {
            Vector3 blastPos = transform.position;
            float radius = Mathf.Max(1.25f, _splashRadius);
            float slowTime = _isEvolved ? 2.6f : 1.8f;

            VfxManager.Instance?.SpawnInkSplashDecal(blastPos, new Color(_baseColor.r, _baseColor.g, _baseColor.b, 0.38f), _isSubCluster ? 0.85f : 1.55f, 1.9f);
            VfxManager.Instance?.SpawnShockwave(blastPos, radius, _baseColor, 0.34f);
            VfxManager.Instance?.SpawnShockwave(blastPos, radius * 0.65f, Color.Lerp(_baseColor, Color.white, 0.5f), 0.24f);
            VfxManager.Instance?.SpawnBurstSparks(blastPos, _baseColor, _isSubCluster ? 6 : 12, 6.2f, 0.34f);
            SoundManager.Instance?.PlayExplosion();

            CameraFollow2D cam = (!_isSubCluster && GameManager.Instance != null) ? GameManager.Instance.CameraRig : null;
            if (cam != null) { cam.Shake(0.14f, 0.15f); cam.PunchFov(-1.8f, 0.15f); }

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead) continue;
                    Vector2 delta = (Vector2)e.transform.position - (Vector2)blastPos;
                    float eff = radius + e.HitRadius * 0.65f;
                    if (delta.sqrMagnitude <= eff * eff)
                    {
                        e.ApplyWet(4.2f);
                        e.TakeDamage2D(_damage, _isCrit, (delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.right) * _knockback, slowTime, 0f);
                    }
                }
            }

            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel b = OilBarrel.ActiveBarrels[i];
                if (b != null && !b.IsDetonated && ((Vector2)b.transform.position - (Vector2)blastPos).sqrMagnitude <= (radius + b.HitRadius) * (radius + b.HitRadius))
                    b.Detonate(false);
            }
            for (int i = SupplyCrate.ActiveCrates.Count - 1; i >= 0; i--)
            {
                SupplyCrate c = SupplyCrate.ActiveCrates[i];
                if (c != null && !c.IsBroken && ((Vector2)c.transform.position - (Vector2)blastPos).sqrMagnitude <= (radius + c.HitRadius) * (radius + c.HitRadius))
                    c.BreakCrate();
            }

            if (_isEvolved && !_isSubCluster)
            {
                float startAng = Random.Range(0f, 360f);
                for (int i = 0; i < 3; i++)
                {
                    float rad = (startAng + i * 120f) * Mathf.Deg2Rad;
                    SpawnSodaGrenadeLob(blastPos, blastPos + new Vector3(Mathf.Cos(rad) * 2.1f, Mathf.Sin(rad) * 1.9f, 0f),
                        0.34f, _damage * 0.52f, false, radius * 0.68f, _knockback * 0.6f, true, _baseColor, null, _baseScale * 0.72f, true);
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
                if (_traveledDistance >= _maxRange ||
                    pos.x <= GameManager.ArenaMinX + 0.35f || pos.x >= GameManager.ArenaMaxX - 0.35f ||
                    pos.y <= GameManager.ArenaMinY + 0.35f || pos.y >= GameManager.ArenaMaxY - 0.35f)
                {
                    _returning = true;
                    _hitIds.Clear();
                    VfxManager.Instance?.SpawnShockwave(pos, 1.25f, _baseColor, 0.22f);
                }
            }
            else
            {
                Vector3 targetPos = player != null ? player.transform.position : transform.position - (Vector3)_velocity.normalized * 6f;
                Vector2 toTarget = (Vector2)(targetPos - transform.position);
                float dist = toTarget.magnitude;
                if (player != null && dist <= 0.72f) { ReleaseNow(); return; }
                if (dist > 0.001f) transform.position += (Vector3)((toTarget / dist) * (speed * 1.22f * dt));
            }

            _visualRoot.Rotate(0f, 0f, (_isEvolved ? 920f : 680f) * dt);
            TickTrail(dt, 0.038f, transform.position, _isEvolved ? new Color(1f, 0.42f, 0.16f) : _baseColor, _baseScale * 1.05f, 0.18f);
            CheckCrateHit();

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase enemy = enemies[i];
                    if (enemy == null || enemy.IsDead) continue;
                    int id = enemy.GetInstanceID();
                    if (_hitIds.Contains(id)) continue;

                    Vector2 delta = (Vector2)enemy.transform.position - (Vector2)transform.position;
                    float hitDist = _hitRadius + enemy.HitRadius;
                    if (delta.sqrMagnitude <= hitDist * hitDist)
                    {
                        _hitIds.Add(id);
                        enemy.ApplyBurn(4.2f, _damage * 0.22f);
                        enemy.TakeDamage2D(_damage, _isCrit, (delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.right) * _knockback);
                        VfxManager.Instance?.SpawnBurstSparks(enemy.transform.position, _baseColor, 5, 4.8f, 0.22f);
                    }
                }

                if ((_fireTickTimer -= dt) <= 0f)
                {
                    _fireTickTimer = _isEvolved ? 0.18f : 0.34f;
                    float burstRadius = _isEvolved ? Mathf.Max(1.65f, _splashRadius) : 1.05f;
                    VfxManager.Instance?.SpawnShockwave(transform.position, burstRadius, _isEvolved ? new Color(1f, 0.38f, 0.14f) : _baseColor, 0.22f);
                    if (_isEvolved)
                    {
                        for (int i = enemies.Count - 1; i >= 0; i--)
                        {
                            EnemyBase e = enemies[i];
                            if (e == null || e.IsDead) continue;
                            float r = burstRadius + e.HitRadius;
                            if (((Vector2)e.transform.position - (Vector2)transform.position).sqrMagnitude <= r * r)
                            {
                                e.ApplyBurn(4.2f, _damage * 0.20f);
                                e.TakeDamage2D(_damage * 0.45f, false, Vector2.zero);
                            }
                        }
                    }
                }
            }
            if (_elapsed >= _maxLifetime) ReleaseNow();
        }

        private bool TryBounceToNextEnemy(LaneEnemySpawner spawner)
        {
            EnemyBase best = null;
            float bestD2 = 7.5f * 7.5f;
            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead || _hitIds.Contains(e.GetInstanceID())) continue;
                float d2 = ((Vector2)e.transform.position - (Vector2)transform.position).sqrMagnitude;
                if (d2 < bestD2) { bestD2 = d2; best = e; }
            }
            if (best == null) return false;

            _velocity = ((Vector2)best.transform.position - (Vector2)transform.position).normalized * Mathf.Max(9f, _velocity.magnitude);
            UpdateHeadingRotation();
            return true;
        }

        private static void TriggerPyroArmorBurst(Vector3 center, float blastDmg, LaneEnemySpawner spawner)
        {
            Color pyroOrange = new Color(1f, 0.46f, 0.12f);
            const float blastRadius = 2.45f;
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
                    e.TakeDamage2D(blastDmg, true, (delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.right) * 3.2f);
            }
        }

        private bool ConsumePropPierce()
        {
            if (_weaponType == WeaponType.BobaGatling && --_pierceRemaining <= 0) ReleaseNow();
            return true;
        }

        private bool CheckCrateHit()
        {
            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel b = OilBarrel.ActiveBarrels[i];
                if (b == null || b.IsDetonated) continue;
                float d = _hitRadius + b.HitRadius;
                if (((Vector2)b.transform.position - (Vector2)transform.position).sqrMagnitude <= d * d)
                {
                    b.TakeHit(_damage);
                    return ConsumePropPierce();
                }
            }
            for (int i = SupplyCrate.ActiveCrates.Count - 1; i >= 0; i--)
            {
                SupplyCrate c = SupplyCrate.ActiveCrates[i];
                if (c == null || c.IsBroken) continue;
                float d = _hitRadius + c.HitRadius;
                if (((Vector2)c.transform.position - (Vector2)transform.position).sqrMagnitude <= d * d)
                {
                    c.BreakCrate();
                    return ConsumePropPierce();
                }
            }
            return false;
        }

        private void UpdateHeadingRotation()
        {
            _visualRoot.localRotation = (_velocity.sqrMagnitude > 0.001f && _weaponType != WeaponType.NeonSkateboard && _weaponType != WeaponType.SodaGrenade)
                ? Quaternion.Euler(0f, 0f, Mathf.Atan2(_velocity.y, _velocity.x) * Mathf.Rad2Deg)
                : Quaternion.identity;
        }

        private static bool IsFarOutsideArena(Vector3 pos) =>
            pos.x < GameManager.ArenaMinX - 3.5f || pos.x > GameManager.ArenaMaxX + 3.5f ||
            pos.y < GameManager.ArenaMinY - 3.5f || pos.y > GameManager.ArenaMaxY + 3.5f;

        public void ReleaseNow()
        {
            if (_isReleased) return;
            _isReleased = true;
            ActiveProjectiles.Remove(this);
            if (PoolManager.Instance != null) PoolManager.Instance.Release(PoolKey, this);
            else Destroy(gameObject);
        }
    }
}
