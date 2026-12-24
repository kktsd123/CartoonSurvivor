using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Pooled glowing EXP + Gold orb for 360-degree top-down arena:
    /// quick pop-bounce in place (0.45s), then swoops smoothly to player (or immediate magnet if close)
    /// with ascending pitch SFX + sparkle burst. Supports 80-orb merge cap.
    /// </summary>
    public class ExpOrb : MonoBehaviour
    {
        public const string PoolKey = "Enemy.ExpOrb";

        private enum Phase
        {
            PopBounce,
            Idle,
            Magnet
        }

        private const float BasePickupRadius = 2.1f;

        private SpriteRenderer _sr;
        private SpriteRenderer _haloSr;
        private LaneEnemySpawner _owner;
        private int _exp;
        private int _gold;
        private Phase _phase;
        private Vector3 _originPos;
        private Vector2 _scatterOffset;
        private float _phaseTimer;
        private float _magnetSpeed;
        private float _baseScale = 0.28f;
        private Color _orbColor;
        private bool _isReleased;

        public void Init(Vector3 spawnPos, int exp, int gold, LaneEnemySpawner owner)
        {
            EnsureVisuals();

            _isReleased = false;
            _owner = owner;
            _exp = Mathf.Max(0, exp);
            _gold = Mathf.Max(0, gold);
            _phase = Phase.PopBounce;
            _phaseTimer = 0f;
            _magnetSpeed = 10.5f;

            _originPos = new Vector3(
                Mathf.Clamp(spawnPos.x, GameManager.ArenaMinX + 0.4f, GameManager.ArenaMaxX - 0.4f),
                Mathf.Clamp(spawnPos.y, GameManager.ArenaMinY + 0.4f, GameManager.ArenaMaxY - 0.4f),
                0f);
            float ang = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(0.25f, 0.72f);
            _scatterOffset = new Vector2(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist);
            transform.position = _originPos;

            RefreshVisual();
        }

        private void EnsureVisuals()
        {
            if (_sr == null)
            {
                _sr = GetComponent<SpriteRenderer>();
                if (_sr == null)
                {
                    _sr = gameObject.AddComponent<SpriteRenderer>();
                }
            }

            if (_haloSr == null)
            {
                GameObject haloGo = new GameObject("Halo");
                haloGo.transform.SetParent(transform, false);
                haloGo.transform.localPosition = Vector3.zero;
                haloGo.transform.localScale = Vector3.one * 2.1f;
                _haloSr = haloGo.AddComponent<SpriteRenderer>();
                _haloSr.sprite = ProceduralArt.GetGlowSprite();
                _haloSr.sortingOrder = 14;
            }
        }

        public void MergeValue(int addExp, int addGold)
        {
            _exp += Mathf.Max(0, addExp);
            _gold += Mathf.Max(0, addGold);
            RefreshVisual();
        }

        private void RefreshVisual()
        {
            bool isRich = _exp >= 40 || _gold >= 10;
            _baseScale = isRich ? 0.42f : 0.28f;
            _orbColor = isRich
                ? new Color(1f, 0.84f, 0.18f, 1f)
                : new Color(0.22f, 0.94f, 1f, 1f);

            _sr.sprite = ProceduralArt.GetShape(PlaceholderShape.Diamond, _orbColor, Color.white);
            _sr.color = Color.white;
            _sr.sortingOrder = 15;
            transform.localScale = Vector3.one * _baseScale;

            if (_haloSr != null)
            {
                _haloSr.color = new Color(_orbColor.r, _orbColor.g, _orbColor.b, 0.45f);
            }
        }

        private void Update()
        {
            if (_isReleased)
            {
                return;
            }

            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                return;
            }

            if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat)
            {
                ReleaseNow();
                return;
            }

            if (gm.State != GameState.Playing && gm.State != GameState.BossWarning)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            SideScrollerPlayer player = gm.Player;
            if (player == null)
            {
                ReleaseNow();
                return;
            }

            float magnetMult = gm.Save != null ? (1f + gm.Save.GetTalentLevel(TalentType.Magnet) * 0.35f) : 1f;
            float pickupRadius = BasePickupRadius * magnetMult;
            bool forceGlobalMagnet = gm.GlobalMagnetRemaining > 0f;

            switch (_phase)
            {
                case Phase.PopBounce:
                    _phaseTimer += dt;
                    float t = Mathf.Clamp01(_phaseTimer / 0.40f);
                    float hopY = Mathf.Sin(t * Mathf.PI) * 0.48f;
                    Vector3 pos = _originPos + new Vector3(_scatterOffset.x * t, _scatterOffset.y * t + hopY, 0f);
                    pos.x = Mathf.Clamp(pos.x, GameManager.ArenaMinX + 0.35f, GameManager.ArenaMaxX - 0.35f);
                    pos.y = Mathf.Clamp(pos.y, GameManager.ArenaMinY + 0.35f, GameManager.ArenaMaxY - 0.35f);
                    transform.position = pos;

                    float distToPlayerSqr = ((Vector2)player.transform.position - (Vector2)pos).sqrMagnitude;
                    if (_phaseTimer >= 0.16f && (forceGlobalMagnet || distToPlayerSqr <= pickupRadius * pickupRadius))
                    {
                        _phase = Phase.Magnet;
                    }
                    else if (_phaseTimer >= 0.40f)
                    {
                        _originPos = pos;
                        _phase = Phase.Idle;
                    }
                    break;

                case Phase.Idle:
                    _phaseTimer += dt;
                    float bob = Mathf.Sin(_phaseTimer * 5.2f) * 0.06f;
                    transform.position = _originPos + new Vector3(0f, bob, 0f);
                    float idleDistSqr = ((Vector2)player.transform.position - (Vector2)_originPos).sqrMagnitude;
                    if (forceGlobalMagnet || idleDistSqr <= pickupRadius * pickupRadius)
                    {
                        _phase = Phase.Magnet;
                    }
                    break;

                case Phase.Magnet:
                    Vector3 target = player.transform.position;
                    Vector3 toPlayer = target - transform.position;
                    float distSqr = toPlayer.sqrMagnitude;
                    if (distSqr <= 0.58f * 0.58f)
                    {
                        if (_exp > 0)
                        {
                            gm.AddExp(_exp);
                        }
                        if (_gold > 0)
                        {
                            gm.AddGold(_gold);
                        }

                        SoundManager.Instance?.PlayExpPickup();
                        VfxManager.Instance?.SpawnBurstSparks(target, _orbColor, 3, 3.8f, 0.20f);
                        ReleaseNow();
                        return;
                    }

                    _magnetSpeed = Mathf.Min(26f, _magnetSpeed + 26f * dt);
                    transform.position += toPlayer.normalized * (_magnetSpeed * dt);
                    float pulse = 1f + 0.14f * Mathf.Sin(Time.time * 16f);
                    transform.localScale = Vector3.one * (_baseScale * pulse);
                    break;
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
                _owner.UnregisterExpOrb(this);
                _owner = null;
            }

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

    /// <summary>
    /// Pooled sky-dropped urban supply crate landing at a 2D plaza point with a pulsing neon beacon ring.
    /// Breaks when hit by player projectiles or touched by player.
    /// </summary>
    public class SupplyCrate : MonoBehaviour
    {
        public const string PoolKey = "Enemy.SupplyCrate";
        public static readonly List<SupplyCrate> ActiveCrates = new List<SupplyCrate>();

        private static bool _crateArtLoaded;
        private static Sprite _cachedCrateArt;

        private SpriteRenderer _boxSr;
        private SpriteRenderer _chuteSr;
        private SpriteRenderer _beaconSr;
        private Transform _boxTransform;
        private LaneEnemySpawner _owner;
        private SupplyDropKind _kind;
        private Vector3 _targetPos;
        private float _dropHeight;
        private float _elapsed;
        private float _boxBaseScale = 0.92f;
        private bool _landed;
        private bool _isReleased;
        private Color _bodyColor;

        public float HitRadius => 0.68f;
        public bool IsBroken { get; private set; }

        public void Init(Vector3 targetPos, SupplyDropKind kind, LaneEnemySpawner owner)
        {
            EnsureVisuals();

            _isReleased = false;
            IsBroken = false;
            _owner = owner;
            _kind = kind;
            _elapsed = 0f;

            _targetPos = new Vector3(
                Mathf.Clamp(targetPos.x, GameManager.ArenaMinX + 1.4f, GameManager.ArenaMaxX - 1.4f),
                Mathf.Clamp(targetPos.y, GameManager.ArenaMinY + 1.1f, GameManager.ArenaMaxY - 1.1f),
                0f);
            transform.position = _targetPos;
            transform.localScale = Vector3.one;
            transform.rotation = Quaternion.identity;

            // LuckyBlindBox from an elite drops quickly right onto the spot; airdrops parachute from above.
            _dropHeight = kind == SupplyDropKind.LuckyBlindBox ? 1.6f : 5.2f;
            _landed = false;

            GetCrateColors(kind, out _bodyColor, out Color accentColor);
            if (!_crateArtLoaded)
            {
                _crateArtLoaded = true;
                _cachedCrateArt = Resources.Load<Sprite>("Art/crate_blindbox");
            }

            if (_cachedCrateArt != null)
            {
                _boxSr.sprite = _cachedCrateArt;
                _boxSr.color = Color.white;
                float rawH = Mathf.Max(0.1f, _cachedCrateArt.bounds.size.y);
                _boxBaseScale = 1.05f / rawH;
                _chuteSr.transform.localPosition = new Vector3(0f, rawH * 0.65f, 0f);
                _chuteSr.transform.localScale = new Vector3(rawH * 0.95f, rawH * 0.45f, 1f);
            }
            else
            {
                _boxSr.sprite = ProceduralArt.GetShape(PlaceholderShape.Crate, _bodyColor, accentColor);
                _boxSr.color = Color.white;
                _boxBaseScale = 0.92f;
                _chuteSr.transform.localPosition = new Vector3(0f, 0.82f, 0f);
                _chuteSr.transform.localScale = new Vector3(1.15f, 0.55f, 1f);
            }

            _boxTransform.localPosition = new Vector3(0f, _dropHeight, 0f);
            _boxTransform.localScale = Vector3.one * _boxBaseScale;
            _boxTransform.localRotation = Quaternion.identity;

            _chuteSr.gameObject.SetActive(true);
            _chuteSr.color = accentColor;

            _beaconSr.color = new Color(_bodyColor.r, _bodyColor.g, _bodyColor.b, 0.85f);
            _beaconSr.transform.localScale = Vector3.one * 1.4f;

            if (!ActiveCrates.Contains(this))
            {
                ActiveCrates.Add(this);
            }
        }

        private void EnsureVisuals()
        {
            if (_boxTransform == null)
            {
                GameObject boxGo = new GameObject("CrateVisual");
                boxGo.transform.SetParent(transform, false);
                _boxTransform = boxGo.transform;
                _boxSr = boxGo.AddComponent<SpriteRenderer>();
                _boxSr.sortingOrder = 26;
            }

            if (_chuteSr == null)
            {
                GameObject chute = new GameObject("Parachute");
                chute.transform.SetParent(_boxTransform, false);
                chute.transform.localPosition = new Vector3(0f, 0.82f, 0f);
                chute.transform.localScale = new Vector3(1.15f, 0.55f, 1f);
                _chuteSr = chute.AddComponent<SpriteRenderer>();
                _chuteSr.sprite = ProceduralArt.GetCircleSprite();
                _chuteSr.sortingOrder = 25;
            }

            if (_beaconSr == null)
            {
                GameObject beacon = new GameObject("BeaconRing");
                beacon.transform.SetParent(transform, false);
                beacon.transform.localPosition = Vector3.zero;
                _beaconSr = beacon.AddComponent<SpriteRenderer>();
                _beaconSr.sprite = ProceduralArt.GetRingSprite();
                _beaconSr.sortingOrder = 7;
            }
        }

        private void Update()
        {
            if (_isReleased || IsBroken)
            {
                return;
            }

            GameManager gm = GameManager.Instance;
            if (gm == null)
            {
                return;
            }

            if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat)
            {
                ReleaseNow();
                return;
            }

            if (gm.State != GameState.Playing && gm.State != GameState.BossWarning)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _elapsed += dt;

            // Pulsing beacon ring on the plaza floor.
            float beaconPulse = 1.25f + 0.35f * Mathf.Sin(_elapsed * 7f);
            _beaconSr.transform.localScale = new Vector3(beaconPulse, beaconPulse, 1f);
            _beaconSr.color = new Color(_bodyColor.r, _bodyColor.g, _bodyColor.b, 0.45f + 0.35f * Mathf.Sin(_elapsed * 7f));

            if (!_landed)
            {
                _dropHeight = Mathf.Max(0f, _dropHeight - 3.6f * dt);
                float swayX = Mathf.Sin(_elapsed * 4.5f) * 0.25f * Mathf.Clamp01(_dropHeight / 3f);
                _boxTransform.localPosition = new Vector3(swayX, _dropHeight, 0f);
                _boxTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_elapsed * 4.5f) * 8f);

                if (_dropHeight <= 0.01f)
                {
                    _landed = true;
                    _boxTransform.localPosition = Vector3.zero;
                    _boxTransform.localRotation = Quaternion.identity;
                    _chuteSr.gameObject.SetActive(false);
                    VfxManager.Instance?.SpawnShockwave(_targetPos, 1.4f, _bodyColor, 0.28f);
                }
            }
            else
            {
                float bounce = 1f + 0.07f * Mathf.Sin(_elapsed * 7f);
                _boxTransform.localScale = new Vector3(_boxBaseScale * bounce, _boxBaseScale / bounce, 1f);
            }

            // Player touching the crate opens it immediately once close to ground.
            SideScrollerPlayer player = gm.Player;
            if (player != null && _dropHeight <= 1.2f)
            {
                Vector2 delta = (Vector2)player.transform.position - (Vector2)transform.position;
                float touchDist = HitRadius + player.HitRadius + 0.2f;
                if (delta.sqrMagnitude <= touchDist * touchDist)
                {
                    BreakCrate();
                }
            }
        }

        public void BreakCrate()
        {
            if (IsBroken || _isReleased)
            {
                return;
            }
            IsBroken = true;

            VfxManager.Instance?.SpawnInkSplashDecal(transform.position, new Color(_bodyColor.r, _bodyColor.g, _bodyColor.b, 0.42f), 1.30f, 2.0f);
            VfxManager.Instance?.SpawnShockwave(transform.position, 2.4f, _bodyColor, 0.34f);
            VfxManager.Instance?.SpawnBurstSparks(transform.position, _bodyColor, 14, 6.8f, 0.38f);
            SoundManager.Instance?.PlayExplosion();
            DamagePopup.Spawn(transform.position + new Vector3(0f, 0.6f, 0f), GetCrateLabel(_kind), _bodyColor, true);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.TriggerSupplyDrop(_kind);
            }

            ReleaseNow();
        }

        public void ReleaseNow()
        {
            if (_isReleased)
            {
                return;
            }
            _isReleased = true;
            ActiveCrates.Remove(this);

            if (_owner != null)
            {
                _owner.UnregisterSupplyCrate(this);
                _owner = null;
            }

            if (PoolManager.Instance != null)
            {
                PoolManager.Instance.Release(PoolKey, this);
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private static void GetCrateColors(SupplyDropKind kind, out Color body, out Color accent)
        {
            switch (kind)
            {
                case SupplyDropKind.ScreenClearSpeaker:
                    body = new Color(0.55f, 0.28f, 0.95f);
                    accent = new Color(0.32f, 0.92f, 1f);
                    break;
                case SupplyDropKind.RapidFireDrink:
                    body = new Color(1f, 0.48f, 0.14f);
                    accent = new Color(1f, 0.92f, 0.32f);
                    break;
                case SupplyDropKind.PancakeHeal:
                    body = new Color(0.26f, 0.82f, 0.42f);
                    accent = new Color(1f, 0.96f, 0.72f);
                    break;
                case SupplyDropKind.MagnetPulse:
                    body = new Color(0.18f, 0.88f, 1f);
                    accent = new Color(1f, 0.28f, 0.42f);
                    break;
                case SupplyDropKind.LuckyBlindBox:
                default:
                    body = new Color(1f, 0.78f, 0.15f);
                    accent = new Color(1f, 0.30f, 0.62f);
                    break;
            }
        }

        private static string GetCrateLabel(SupplyDropKind kind)
        {
            switch (kind)
            {
                case SupplyDropKind.ScreenClearSpeaker: return "清屏音响";
                case SupplyDropKind.RapidFireDrink: return "双倍火力";
                case SupplyDropKind.PancakeHeal: return "煎饼回血";
                case SupplyDropKind.MagnetPulse: return "超级磁铁";
                case SupplyDropKind.LuckyBlindBox: return "幸运盲盒";
                default: return "补给空投";
            }
        }
    }

    /// <summary>
    /// Interactive wasteland explodable red oil barrel: shoot to trigger massive chain-reaction blast!
    /// </summary>
    public class OilBarrel : MonoBehaviour
    {
        public const string PoolKey = "Enemy.OilBarrel";
        public static readonly List<OilBarrel> ActiveBarrels = new List<OilBarrel>();

        private static bool _barrelArtLoaded;
        private static Sprite _cachedBarrelArt;

        private SpriteRenderer _sr;
        private SpriteRenderer _ringSr;
        private LaneEnemySpawner _owner;
        private float _hp;
        private float _elapsed;
        private float _baseScale = 1f;
        private bool _isReleased;

        public float HitRadius => 0.65f;
        public bool IsDetonated { get; private set; }

        public void Init(Vector3 pos, LaneEnemySpawner owner)
        {
            EnsureVisuals();
            _owner = owner;
            _isReleased = false;
            IsDetonated = false;
            _hp = 18f;
            _elapsed = 0f;

            transform.position = new Vector3(
                Mathf.Clamp(pos.x, GameManager.ArenaMinX + 1.4f, GameManager.ArenaMaxX - 1.4f),
                Mathf.Clamp(pos.y, GameManager.ArenaMinY + 1.1f, GameManager.ArenaMaxY - 1.1f),
                0f);
            transform.localScale = Vector3.one;

            if (!_barrelArtLoaded)
            {
                _barrelArtLoaded = true;
                _cachedBarrelArt = Resources.Load<Sprite>("Art/prop_oil_barrel");
            }

            if (_cachedBarrelArt != null)
            {
                _sr.sprite = _cachedBarrelArt;
                _sr.color = Color.white;
                float rawH = Mathf.Max(0.1f, _cachedBarrelArt.bounds.size.y);
                _baseScale = 1.15f / rawH;
            }
            else
            {
                _sr.sprite = ProceduralArt.GetShape(PlaceholderShape.Crate, new Color(0.95f, 0.22f, 0.22f), new Color(1f, 0.85f, 0.16f));
                _sr.color = Color.white;
                _baseScale = 0.92f;
            }

            _sr.transform.localScale = Vector3.one * _baseScale;
            _sr.transform.localRotation = Quaternion.Euler(CameraFollow2D.StandeeTiltX, 0f, 0f);
            _ringSr.color = new Color(1f, 0.32f, 0.18f, 0.72f);

            if (!ActiveBarrels.Contains(this))
            {
                ActiveBarrels.Add(this);
            }
        }

        private void EnsureVisuals()
        {
            if (_sr == null)
            {
                GameObject vis = new GameObject("BarrelVisual");
                vis.transform.SetParent(transform, false);
                _sr = vis.AddComponent<SpriteRenderer>();
                _sr.sortingOrder = 24;
            }

            if (_ringSr == null)
            {
                GameObject ring = new GameObject("HazardRing");
                ring.transform.SetParent(transform, false);
                ring.transform.localPosition = new Vector3(0f, -0.15f, 0f);
                _ringSr = ring.AddComponent<SpriteRenderer>();
                _ringSr.sprite = ProceduralArt.GetRingSprite();
                _ringSr.sortingOrder = 7;
            }
        }

        public void TakeHit(float damage)
        {
            if (IsDetonated || _isReleased) return;
            _hp -= Mathf.Max(10f, damage);
            _sr.transform.localScale = new Vector3(_baseScale * 1.25f, _baseScale * 0.80f, 1f);
            VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.65f, 0.16f), 4, 4.2f, 0.18f);
            if (_hp <= 0f)
            {
                Detonate(false);
            }
        }

        public void Detonate(bool isChain)
        {
            if (IsDetonated || _isReleased) return;
            IsDetonated = true;

            Vector3 center = transform.position;
            GameManager gm = GameManager.Instance;
            int radarLv = gm != null && gm.Save != null ? gm.Save.GetTalentLevel(TalentType.Radar) : 0;
            float blastRadius = 4.2f + radarLv * 0.28f;
            float stageScale = gm != null && gm.CurrentStage != null ? (1f + (gm.CurrentStage.stageIndex - 1) * 0.55f) : 1f;
            float playerMult = gm != null && gm.Player != null && gm.Player.Stats != null ? gm.Player.Stats.DamageMult : 1f;
            float blastDamage = (195f + radarLv * 30f) * stageScale * playerMult;

            Color fireOrange = new Color(1f, 0.42f, 0.12f);
            Color fireGold = new Color(1f, 0.86f, 0.22f);
            VfxManager.Instance?.SpawnInkSplashDecal(center, new Color(1f, 0.34f, 0.12f, 0.44f), 2.1f, 2.4f);
            VfxManager.Instance?.SpawnShockwave(center, blastRadius, fireOrange, 0.40f);
            VfxManager.Instance?.SpawnShockwave(center, blastRadius * 0.68f, fireGold, 0.28f);
            VfxManager.Instance?.SpawnBurstSparks(center, fireOrange, 18, 8.6f, 0.42f);
            SoundManager.Instance?.PlayExplosion();
            DamagePopup.Spawn(center + new Vector3(0f, 0.85f, 0f), isChain ? "连环爆破!" : "油桶爆破!", fireGold, true);

            if (gm != null)
            {
                gm.TriggerHitstop(0.032f, 0.18f, 0.24f);
                gm.CameraRig?.PunchFov(-2.0f, 0.16f);

                if (gm.Spawner != null)
                {
                    IReadOnlyList<EnemyBase> enemies = gm.Spawner.ActiveEnemies;
                    for (int i = enemies.Count - 1; i >= 0; i--)
                    {
                        EnemyBase e = enemies[i];
                        if (e == null || e.IsDead) continue;
                        Vector2 delta = (Vector2)e.transform.position - (Vector2)center;
                        float r = blastRadius + e.HitRadius;
                        if (delta.sqrMagnitude <= r * r)
                        {
                            Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * 6.2f : Vector2.right * 6.2f;
                            e.ApplyBurn(4.0f, blastDamage * 0.08f);
                            e.TakeDamage2D(blastDamage, true, kb, 0f, 0.35f);
                        }
                    }
                }
            }

            // Chain-detonate nearby oil barrels
            for (int i = ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel other = ActiveBarrels[i];
                if (other == null || other == this || other.IsDetonated) continue;
                float d2 = ((Vector2)other.transform.position - (Vector2)center).sqrMagnitude;
                if (d2 <= (blastRadius + 0.8f) * (blastRadius + 0.8f))
                {
                    other.Detonate(true);
                }
            }

            ReleaseNow();
        }

        private void Update()
        {
            if (_isReleased || IsDetonated) return;
            GameManager gm = GameManager.Instance;
            if (gm == null) return;
            if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat)
            {
                ReleaseNow();
                return;
            }
            if (gm.State != GameState.Playing && gm.State != GameState.BossWarning) return;

            float dt = Time.deltaTime;
            _elapsed += dt;
            _sr.transform.localScale = Vector3.Lerp(_sr.transform.localScale, Vector3.one * _baseScale, Mathf.Clamp01(dt * 12f));
            float pulse = 1.20f + 0.22f * Mathf.Sin(_elapsed * 6.5f);
            _ringSr.transform.localScale = new Vector3(pulse, pulse * 0.65f, 1f);
            _ringSr.color = new Color(1f, 0.30f, 0.16f, 0.42f + 0.32f * Mathf.Sin(_elapsed * 6.5f));
        }

        public void ReleaseNow()
        {
            if (_isReleased) return;
            _isReleased = true;
            ActiveBarrels.Remove(this);
            if (_owner != null)
            {
                _owner.UnregisterOilBarrel(this);
                _owner = null;
            }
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
