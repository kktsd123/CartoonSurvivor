using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class EnemyBase : MonoBehaviour
    {
        public const string PoolKey = "Enemy.Normal";
        private static readonly Dictionary<string, Sprite> _artSpriteCache = new Dictionary<string, Sprite>();

        private enum ChargeState { Approach, Telegraphing, Dashing, Recover }
        private enum MeleeAttackPhase { None, Windup, Strike, Recover }

        public EnemyConfig Config { get; protected set; }
        public float CurrentHp { get; protected set; }
        public float MaxHp { get; protected set; }
        public bool IsDead { get; protected set; }
        public bool IsElite { get; protected set; }
        public virtual bool IsBoss => false;
        public float HitRadius { get; protected set; }
        public bool IsWet => _wetTimer > 0f;
        public bool IsBurning => _burnTimer > 0f;

        protected Transform _visualRoot;
        protected SpriteRenderer _sr, _auraSr, _hpBg, _hpFill;
        protected HitFlashAndSquash _vfx;
        protected GameObject _hpRoot;

        protected float _aliveTime, _slowTimer, _stunTimer, _wetTimer, _burnTimer, _burnDps, _burnTickTimer;
        protected float _stageSpeedMult = 1f, _stageDmgMult = 1f, _contactCooldown, _actionCooldown;
        protected Vector2 _knockbackVel, _lastHitDir = Vector2.right;
        protected bool _isReleased;
        protected Color _deathColor = new Color(0.32f, 0.88f, 0.52f);

        private MeleeAttackPhase _meleePhase;
        private float _meleeTimer, _meleeCooldown;
        private Vector2 _meleeDir = Vector2.right;
        private ChargeState _chargeState;
        private Vector2 _chargeDir = Vector2.left;
        private float _chargeTimer, _orbitSign = 1f, _sparkTimer, _shootWindupTimer, _auraBaseScale = 1.32f;
        private bool _isWindingUpShot;
        private TelegraphZone _activeTelegraph;

        protected virtual float EffectiveKnockbackResistance =>
            Config == null ? 0f : (Config.archetype == EnemyArchetype.Tank ? Mathf.Max(Mathf.Clamp01(Config.knockbackResistance), 0.7f) : Mathf.Clamp01(Config.knockbackResistance));

        protected virtual float MaxStunDuration => 1.5f;

        private static SpriteRenderer MakeChildSr(Transform parent, string name, Sprite spr, Color col, int order, Vector3 pos, Vector3 scale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = spr;
            sr.color = col;
            sr.sortingOrder = order;
            return sr;
        }

        protected void EnsureComponents()
        {
            if (_visualRoot == null)
            {
                _visualRoot = transform.Find("VisualBody");
                if (_visualRoot == null)
                {
                    GameObject visGo = new GameObject("VisualBody");
                    visGo.transform.SetParent(transform, false);
                    _visualRoot = visGo.transform;
                }
            }
            SpriteRenderer rootSr = GetComponent<SpriteRenderer>();
            if (rootSr != null) rootSr.enabled = false;

            _sr ??= _visualRoot.GetComponent<SpriteRenderer>() ?? _visualRoot.gameObject.AddComponent<SpriteRenderer>();
            _vfx ??= GetComponent<HitFlashAndSquash>() ?? gameObject.AddComponent<HitFlashAndSquash>();

            if (_auraSr == null)
            {
                _auraSr = MakeChildSr(transform, "AuraRing", ProceduralArt.GetInkBrushRingSprite(), Color.white, 16, new Vector3(0f, -0.05f, 0f), Vector3.one * 1.35f);
                _auraSr.gameObject.SetActive(false);
            }
            if (_hpRoot == null && !IsBoss)
            {
                _hpRoot = new GameObject("MiniHpBar");
                _hpRoot.transform.SetParent(transform, false);
                _hpRoot.transform.localPosition = new Vector3(0f, 0.78f, 0f);
                Sprite rect = ProceduralArt.GetRectSprite();
                _hpBg = MakeChildSr(_hpRoot.transform, "Bg", rect, new Color(0.08f, 0.08f, 0.12f, 0.85f), 48, Vector3.zero, new Vector3(0.95f, 0.13f, 1f));
                _hpFill = MakeChildSr(_hpRoot.transform, "Fill", rect, new Color(1f, 0.28f, 0.32f, 1f), 49, Vector3.zero, new Vector3(0.88f, 0.08f, 1f));
            }
        }

        private Sprite ResolveCustomSprite(EnemyConfig config)
        {
            if (config == null) return null;
            if (config.customSprite != null) return config.customSprite;
            if (string.IsNullOrEmpty(config.id)) return null;
            if (_artSpriteCache.TryGetValue(config.id, out Sprite cached)) return cached;

            string path = config.id switch
            {
                "runaway_scooter" => "Art/enemy_scooter",
                "soda_can_shooter" => "Art/enemy_soda_can",
                _ => (config.id.StartsWith("boss_") || config.id.StartsWith("enemy_")) ? "Art/" + config.id : (IsBoss ? "Art/boss_" : "Art/enemy_") + config.id
            };
            Sprite loaded = Resources.Load<Sprite>(path);
            _artSpriteCache[config.id] = loaded;
            return loaded;
        }

        private static MotionStyle ResolveMotionStyle(EnemyConfig config)
        {
            if (config == null) return MotionStyle.ChaserHop;
            if (config.isFlying || config.id == "ad_drone" || config.bossPattern == BossPatternType.NeonDjMech) return MotionStyle.HoverFloat;
            if (config.archetype == EnemyArchetype.Runner || config.archetype == EnemyArchetype.Charger || config.bossPattern == BossPatternType.SightseeingBus) return MotionStyle.ZoomLean;
            if (config.archetype == EnemyArchetype.Tank || config.bossPattern == BossPatternType.ClawMachine) return MotionStyle.HeavyStomp;
            return MotionStyle.ChaserHop;
        }

        public virtual void Init(EnemyConfig config, float hpMult, bool isElite, Vector3 spawnPos)
        {
            EnsureComponents();
            Config = config;
            IsElite = isElite;
            IsDead = _isReleased = false;

            MaxHp = Mathf.Max(1f, (config != null ? config.maxHp : 30f) * Mathf.Max(0.1f, hpMult));
            CurrentHp = MaxHp;

            float eliteScale = isElite ? 1.35f : 1f;
            Vector2 cfgScale = config != null ? config.visualScale : Vector2.one;
            HitRadius = (config != null ? config.hitRadius : 0.55f) * eliteScale;
            transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
            transform.localScale = Vector3.one;

            Color bodyColor = config != null ? config.bodyColor : new Color(0.3f, 0.8f, 0.45f);
            Color accentColor = (isElite && !IsBoss) ? new Color(1f, 0.85f, 0.2f) : (config != null ? config.accentColor : Color.white);
            _deathColor = bodyColor;

            float targetHeight = IsBoss ? 2.75f
                : (isElite ? 1.75f * Mathf.Clamp(cfgScale.y, 0.9f, 1.2f) : 1.25f * Mathf.Clamp(cfgScale.y, 0.65f, 1.35f));

            Sprite resolvedArt = ResolveCustomSprite(config);
            Vector3 finalScale;
            _sr.enabled = true;
            _sr.color = Color.white;
            if (resolvedArt != null)
            {
                _sr.sprite = resolvedArt;
                float s = targetHeight / Mathf.Max(0.1f, resolvedArt.bounds.size.y);
                finalScale = new Vector3(s, s, 1f);
            }
            else
            {
                _sr.sprite = ProceduralArt.GetShape(config != null ? config.shape : PlaceholderShape.TrashCan, bodyColor, accentColor);
                finalScale = new Vector3(Mathf.Max(0.25f, cfgScale.x) * eliteScale, Mathf.Max(0.25f, cfgScale.y) * eliteScale, 1f);
                targetHeight = Mathf.Max(0.9f, finalScale.y);
            }

            _sr.sortingOrder = IsBoss ? 34 : (isElite ? 28 : 22);
            _sr.flipX = false;

            if (_hpRoot != null)
            {
                _hpRoot.transform.localScale = Vector3.one;
                _hpRoot.transform.localPosition = new Vector3(0f, targetHeight * 0.56f + 0.14f, 0f);
            }
            if (_auraSr != null)
            {
                bool showAura = IsBoss || isElite || (config != null && config.archetype == EnemyArchetype.Tank);
                _auraSr.gameObject.SetActive(showAura);
                if (showAura)
                {
                    _auraSr.color = IsBoss ? new Color(1f, 0.24f, 0.34f, 0.86f)
                        : (isElite ? new Color(1f, 0.84f, 0.16f, 0.88f) : new Color(0.24f, 0.82f, 1f, 0.70f));
                    _auraBaseScale = targetHeight * (IsBoss ? 1.15f : 1.08f);
                    _auraSr.transform.localScale = Vector3.one * _auraBaseScale;
                }
            }

            _vfx.Bind(_sr, Color.white, finalScale, _visualRoot, ResolveMotionStyle(config), CameraFollow2D.StandeeTiltX);

            _aliveTime = _slowTimer = _stunTimer = _wetTimer = _burnTimer = _burnDps = _chargeTimer = _meleeTimer = _shootWindupTimer = 0f;
            _burnTickTimer = 0.45f;
            _stageSpeedMult = _stageDmgMult = 1f;
            _contactCooldown = 0.2f;
            _actionCooldown = config != null ? Random.Range(0.45f, Mathf.Max(0.75f, config.attackCooldown * 0.75f)) : 1.2f;
            _knockbackVel = Vector2.zero;
            _lastHitDir = Vector2.right;
            _chargeState = ChargeState.Approach;
            _meleePhase = MeleeAttackPhase.None;
            _meleeCooldown = Random.Range(0.55f, 1.35f);
            _orbitSign = Random.value < 0.5f ? 1f : -1f;
            _sparkTimer = 0.18f;
            _isWindingUpShot = false;
            CancelActiveTelegraph();
            RefreshHpBar();
        }

        public void SetStageDifficultyScale(float speedMult, float dmgMult)
        {
            _stageSpeedMult = Mathf.Max(0.75f, speedMult);
            _stageDmgMult = Mathf.Max(0.75f, dmgMult);
        }

        public void ApplyWet(float seconds)
        {
            if (IsDead || _isReleased) return;
            _wetTimer = Mathf.Max(_wetTimer, seconds);
            _slowTimer = Mathf.Max(_slowTimer, Mathf.Min(seconds, 2.5f));
        }

        public void ApplyBurn(float seconds, float dps)
        {
            if (IsDead || _isReleased) return;
            _burnTimer = Mathf.Max(_burnTimer, seconds);
            _burnDps = Mathf.Max(_burnDps, dps);
        }

        public void ConsumeWet() => _wetTimer = 0f;
        public void ConsumeBurn() => _burnTimer = 0f;

        public virtual void TakeDamage2D(float amount, bool isCrit, Vector2 knockbackVec, float slowSeconds = 0f, float stunSeconds = 0f)
        {
            if (IsDead || _isReleased) return;
            float dmg = Mathf.Max(1f, amount);
            CurrentHp -= dmg;

            Vector2 hitDir = knockbackVec.sqrMagnitude > 0.0004f
                ? knockbackVec.normalized
                : ((GameManager.Instance != null && GameManager.Instance.Player != null)
                    ? ((Vector2)transform.position - (Vector2)GameManager.Instance.Player.transform.position).normalized
                    : Vector2.right);
            if (hitDir.sqrMagnitude < 0.001f) hitDir = Vector2.right;
            _lastHitDir = hitDir;

            _vfx?.TriggerHitReact(hitDir, isCrit);
            if (knockbackVec.sqrMagnitude > 0.0004f)
            {
                _knockbackVel += knockbackVec * ((1f - EffectiveKnockbackResistance) * 3.3f);
                if (_knockbackVel.sqrMagnitude > 13.5f * 13.5f) _knockbackVel = _knockbackVel.normalized * 13.5f;
            }

            VfxManager.Instance?.SpawnHitImpact(transform.position, hitDir, isCrit ? new Color(1f, 0.86f, 0.18f) : _deathColor, isCrit);
            SoundManager.Instance?.PlayHit(isCrit);
            DamagePopup.Spawn(transform.position + new Vector3(0f, 0.55f, 0f), Mathf.RoundToInt(dmg).ToString(), isCrit ? new Color(1f, 0.86f, 0.16f) : Color.white, isCrit);

            if (slowSeconds > 0f) _slowTimer = Mathf.Max(_slowTimer, slowSeconds);
            if (stunSeconds > 0f) _stunTimer = Mathf.Max(_stunTimer, Mathf.Min(stunSeconds, MaxStunDuration));
            RefreshHpBar();

            if (CurrentHp <= 0f) { CurrentHp = 0f; IsDead = true; OnDeath(); }
            else if (isCrit) GameManager.Instance?.TriggerHitstop(0.024f, 0.06f, 0.07f);
        }

        public void ForceKillByScreenClear()
        {
            if (IsDead || _isReleased || IsBoss) return;
            CurrentHp = 0f;
            IsDead = true;
            Color cyan = new Color(0.32f, 0.94f, 1f);
            DamagePopup.Spawn(transform.position + new Vector3(0f, 0.5f, 0f), "清屏!", cyan, true);
            VfxManager.Instance?.SpawnShockwave(transform.position, 1.15f, cyan, 0.24f);
            OnDeath();
        }

        public virtual void DespawnSilently()
        {
            CancelActiveTelegraph();
            IsDead = true;
            ReleaseNormalToPool();
        }

        private void Update()
        {
            if (IsDead || _isReleased) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.BossWarning)) return;
            SideScrollerPlayer player = gm.Player;
            if (player == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _aliveTime += dt;
            if (_slowTimer > 0f) _slowTimer -= dt;
            if (_wetTimer > 0f) _wetTimer -= dt;
            if (_contactCooldown > 0f) _contactCooldown -= dt;
            if (_meleeCooldown > 0f) _meleeCooldown -= dt;

            if (_burnTimer > 0f)
            {
                _burnTimer -= dt;
                if ((_burnTickTimer -= dt) <= 0f)
                {
                    _burnTickTimer = 0.50f;
                    VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.45f, 0.12f), 2, 2.4f, 0.18f);
                    if (_burnDps > 0.5f)
                    {
                        TakeDamage2D(_burnDps * 0.5f, false, Vector2.zero);
                        if (IsDead || _isReleased) return;
                    }
                }
            }

            if (_auraSr != null && _auraSr.gameObject.activeSelf)
            {
                float pulse = _auraBaseScale * (1f + 0.08f * Mathf.Sin(_aliveTime * 6.5f));
                _auraSr.transform.localScale = new Vector3(pulse, pulse, 1f);
                _auraSr.transform.Rotate(0f, 0f, (IsBoss ? -55f : 65f) * dt);
            }

            if (_knockbackVel.sqrMagnitude > 0.01f)
            {
                transform.position = ClampEnemyPos(transform.position + (Vector3)(_knockbackVel * dt));
                _knockbackVel = Vector2.Lerp(_knockbackVel, Vector2.zero, Mathf.Clamp01(dt * 10f));
            }
            else _knockbackVel = Vector2.zero;

            if (_stunTimer > 0f)
            {
                _stunTimer -= dt;
                _vfx?.UpdateWalkBounce(false);
                return;
            }

            OnBehaviorUpdate(dt, player);
            CheckPlayerContact(player);
        }

        protected virtual void OnBehaviorUpdate(float dt, SideScrollerPlayer player)
        {
            if (Config == null) return;
            float moveSpeed = Config.moveSpeed * (_slowTimer > 0f ? 0.52f : 1f) * _stageSpeedMult;
            Vector2 toPlayer = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.right;

            switch (Config.archetype)
            {
                case EnemyArchetype.Charger: UpdateCharger(dt, moveSpeed, dist, dir); break;
                case EnemyArchetype.Shooter: UpdateShooter(dt, moveSpeed, dist, dir); break;
                case EnemyArchetype.Runner: UpdateRunner(dt, moveSpeed, dist, dir); break;
                case EnemyArchetype.Tank: UpdateShieldTank(dt, moveSpeed, player, dist, dir); break;
                default: UpdateChaserBite(dt, moveSpeed, dist, dir); break;
            }
        }

        private void BeginMeleeWindup(Vector2 dir, float windupDur, float sqX, float sqY, float flashDur)
        {
            _meleePhase = MeleeAttackPhase.Windup;
            _meleeTimer = windupDur;
            _meleeDir = dir;
            if (_vfx != null) { _vfx.TriggerSquash(sqX, sqY); _vfx.TriggerHitFlash(flashDur); }
        }

        private bool TickMeleeLunge(
            float dt, float moveSpeed, float backMult, float backBounce, float strikeDur, float strikeMult,
            float strikeBounce, float sqY, bool hitVfx, float hitOffset, Color hitCol, bool strikeTrail,
            Color trailCol, float recDur, float cooldown)
        {
            switch (_meleePhase)
            {
                case MeleeAttackPhase.Windup:
                    _meleeTimer -= dt;
                    Move2D(-_meleeDir * (moveSpeed * backMult), dt, backBounce, false);
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Strike;
                        _meleeTimer = strikeDur;
                        _vfx?.TriggerSquash(1.42f, sqY);
                        if (hitVfx) VfxManager.Instance?.SpawnHitImpact(transform.position + (Vector3)(_meleeDir * hitOffset), _meleeDir, hitCol, false);
                    }
                    return true;

                case MeleeAttackPhase.Strike:
                    _meleeTimer -= dt;
                    Move2D(_meleeDir * (moveSpeed * strikeMult), dt, strikeBounce, false);
                    if (strikeTrail && (_sparkTimer -= dt) <= 0f)
                    {
                        _sparkTimer = 0.055f;
                        VfxManager.Instance?.SpawnTrailDot(transform.position, trailCol, 0.34f, 0.16f);
                    }
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Recover;
                        _meleeTimer = recDur;
                        _meleeCooldown = cooldown;
                    }
                    return true;

                case MeleeAttackPhase.Recover:
                    _meleeTimer -= dt;
                    _vfx?.UpdateWalkBounce(false);
                    if (_meleeTimer <= 0f) _meleePhase = MeleeAttackPhase.None;
                    return true;

                default:
                    return false;
            }
        }

        private void UpdateChaserBite(float dt, float moveSpeed, float dist, Vector2 dir)
        {
            if (TickMeleeLunge(dt, moveSpeed, 0.35f, 0.5f, 0.24f, 2.55f, 1.8f, 0.68f, true, 0.55f, new Color(0.32f, 0.96f, 0.52f), false, Color.white, 0.32f, 2.0f))
                return;
            Move2D(dir * moveSpeed, dt, 1.0f, true);
            if (_meleeCooldown <= 0f && dist <= 2.35f && IsInsideArena(transform.position))
                BeginMeleeWindup(dir, 0.24f, 0.76f, 1.28f, 0.08f);
        }

        private void UpdateShieldTank(float dt, float moveSpeed, SideScrollerPlayer player, float dist, Vector2 dir)
        {
            if (_meleePhase == MeleeAttackPhase.Windup)
            {
                _meleeTimer -= dt;
                _vfx?.UpdateWalkBounce(false);
                if (_meleeTimer <= 0f)
                {
                    _meleePhase = MeleeAttackPhase.Recover;
                    _meleeTimer = 0.45f;
                    _meleeCooldown = 2.8f;

                    Vector3 slamCenter = transform.position + (Vector3)(_meleeDir * 0.65f);
                    float slamRadius = IsElite ? 2.25f : 1.75f;
                    VfxManager.Instance?.SpawnShockwave(slamCenter, slamRadius, new Color(1f, 0.28f, 0.24f), 0.30f);
                    VfxManager.Instance?.SpawnBurstSparks(slamCenter, new Color(1f, 0.72f, 0.18f), 8, 5.2f, 0.26f);
                    _vfx?.TriggerSquash(1.38f, 0.68f);

                    if (player != null && !player.IsInvulnerable)
                    {
                        Vector2 d = (Vector2)player.transform.position - (Vector2)slamCenter;
                        float hitR = slamRadius + player.HitRadius;
                        if (d.sqrMagnitude <= hitR * hitR)
                            player.TakeDamage(Config.contactDamage * 1.25f * _stageDmgMult, d.sqrMagnitude > 0.001f ? d.normalized : _meleeDir);
                    }
                }
                return;
            }
            if (_meleePhase == MeleeAttackPhase.Recover)
            {
                _meleeTimer -= dt;
                _vfx?.UpdateWalkBounce(false);
                if (_meleeTimer <= 0f) _meleePhase = MeleeAttackPhase.None;
                return;
            }

            Move2D(dir * moveSpeed, dt, 0.72f, true);
            if (_meleeCooldown <= 0f && dist <= 2.35f && IsInsideArena(transform.position))
            {
                BeginMeleeWindup(dir, 0.42f, 0.80f, 1.30f, 0.14f);
                VfxManager.Instance?.SpawnShockwave(transform.position, 1.2f, new Color(1f, 0.34f, 0.22f), 0.34f);
            }
        }

        private void UpdateRunner(float dt, float moveSpeed, float dist, Vector2 dir)
        {
            bool isPlush = Config != null && Config.id == "plush_minion";
            Color pink = new Color(1f, 0.44f, 0.78f);
            if (TickMeleeLunge(dt, moveSpeed, 0.25f, 0.6f, isPlush ? 0.26f : 0.36f, isPlush ? 2.25f : 1.95f, 2.0f, 0.65f,
                isPlush, 0.45f, pink, true, isPlush ? pink : new Color(1f, 0.78f, 0.16f), 0.35f, isPlush ? 1.8f : 2.5f))
                return;

            Vector2 moveDir = Rotate2D(dir, Mathf.Sin(_aliveTime * 3.5f + GetInstanceID() * 0.1f) * 22f);
            Move2D(moveDir * moveSpeed, dt, 1.45f, true);
            if ((_sparkTimer -= dt) <= 0f) { _sparkTimer = 0.22f; VfxManager.Instance?.SpawnTrailDot(transform.position, _deathColor, 0.28f, 0.14f); }

            if (_meleeCooldown <= 0f && dist <= (isPlush ? 2.85f : 3.55f) && IsInsideArena(transform.position))
                BeginMeleeWindup(dir, isPlush ? 0.22f : 0.28f, 0.75f, 1.30f, 0.09f);
        }

        private void UpdateCharger(float dt, float moveSpeed, float dist, Vector2 dir)
        {
            switch (_chargeState)
            {
                case ChargeState.Approach:
                    _actionCooldown -= dt;
                    Move2D(dir * moveSpeed, dt, 1.1f, true);
                    if (_actionCooldown <= 0f && dist <= Config.attackRange && IsInsideArena(transform.position))
                    {
                        _chargeState = ChargeState.Telegraphing;
                        _chargeDir = dir;
                        if (_sr != null && Mathf.Abs(_chargeDir.x) > 0.02f) _sr.flipX = _chargeDir.x < 0f;
                        if (_vfx != null) { _vfx.UpdateWalkBounce(false); _vfx.TriggerSquash(0.82f, 1.18f); }

                        float laneLen = Mathf.Clamp(Config.attackRange + 2.4f, 4.5f, 8.5f);
                        Vector3 zoneCenter = transform.position + (Vector3)(_chargeDir * (laneLen * 0.5f));
                        float rotDeg = Mathf.Atan2(_chargeDir.y, _chargeDir.x) * Mathf.Rad2Deg;
                        float telegraphSec = Mathf.Max(0.38f, Config.chargeTelegraphSeconds);
                        LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
                        if (spawner != null) _activeTelegraph = spawner.SpawnTelegraph(zoneCenter, new Vector2(laneLen, 0.95f), telegraphSec, BeginChargeDash, rotDeg, false);
                        else _chargeTimer = telegraphSec;
                    }
                    break;

                case ChargeState.Telegraphing:
                    if (_activeTelegraph == null && (_chargeTimer -= dt) <= 0f) BeginChargeDash();
                    break;

                case ChargeState.Dashing:
                    _chargeTimer -= dt;
                    Move2D(_chargeDir * (Config.moveSpeed * Mathf.Max(2.2f, Config.chargeSpeedMultiplier)), dt, 2.0f, false);
                    if ((_sparkTimer -= dt) <= 0f) { _sparkTimer = 0.055f; VfxManager.Instance?.SpawnTrailDot(transform.position, new Color(1f, 0.45f, 0.16f), 0.42f, 0.16f); }
                    if (_chargeTimer <= 0f)
                    {
                        _chargeState = ChargeState.Recover;
                        _chargeTimer = 0.55f;
                        _actionCooldown = Mathf.Max(1.7f, Config.attackCooldown);
                        _vfx?.TriggerSquash(1.25f, 0.78f);
                    }
                    break;

                case ChargeState.Recover:
                    _chargeTimer -= dt;
                    _vfx?.UpdateWalkBounce(false);
                    if (_chargeTimer <= 0f) _chargeState = ChargeState.Approach;
                    break;
            }
        }

        private void BeginChargeDash()
        {
            _activeTelegraph = null;
            if (IsDead || _isReleased) return;
            _chargeState = ChargeState.Dashing;
            _chargeTimer = 0.56f;
            _vfx?.TriggerSquash(1.36f, 0.72f);
        }

        private void UpdateShooter(float dt, float moveSpeed, float dist, Vector2 dir)
        {
            if (_sr != null && Mathf.Abs(dir.x) > 0.02f) _sr.flipX = dir.x < 0f;
            Vector2 tangent = new Vector2(-dir.y, dir.x) * _orbitSign;
            Vector2 desiredVel = dist > Config.attackRange * 0.92f ? (dir + tangent * 0.25f).normalized * moveSpeed
                : (dist < Config.attackRange * 0.52f ? (-dir * 0.75f + tangent * 0.55f).normalized * moveSpeed : tangent * (moveSpeed * 0.65f));

            if (_isWindingUpShot)
            {
                Move2D(desiredVel * 0.32f, dt, 0.75f, true);
                if ((_shootWindupTimer -= dt) <= 0f)
                {
                    _isWindingUpShot = false;
                    _actionCooldown = Mathf.Max(0.85f, Config.attackCooldown);
                    FireShooterVolley(dir);
                }
                return;
            }

            Move2D(desiredVel, dt, 0.95f, true);
            if ((_actionCooldown -= dt) <= 0f && dist <= Config.attackRange * 1.25f && IsInsideArena(transform.position))
            {
                _isWindingUpShot = true;
                _shootWindupTimer = 0.28f;
                if (_vfx != null) { _vfx.TriggerSquash(1.28f, 1.28f); _vfx.TriggerHitFlash(0.12f); }
                VfxManager.Instance?.SpawnBurstSparks(transform.position + (Vector3)(dir * 0.35f),
                    Config.isFlying ? new Color(1f, 0.26f, 0.78f) : new Color(1f, 0.62f, 0.16f), 4, 2.8f, 0.22f);
            }
        }

        private void FireShooterVolley(Vector2 dir)
        {
            float shotSpeed = Mathf.Max(3.6f, Config.projectileSpeed * Mathf.Lerp(1f, _stageSpeedMult, 0.55f));
            bool isDrone = Config.isFlying || Config.id == "ad_drone";
            EnemyShotVisualKind visKind = isDrone ? EnemyShotVisualKind.Laser : EnemyShotVisualKind.Soda;
            Color shotColor = isDrone ? new Color(1f, 0.22f, 0.78f) : new Color(1f, 0.56f, 0.14f);
            float shotRadius = isDrone ? 0.25f : 0.30f, dmg = Config.contactDamage * _stageDmgMult;
            Vector3 muzzle = transform.position + (Vector3)(dir * 0.42f);

            if (isDrone)
            {
                bool triple = IsElite || (GameManager.Instance != null && GameManager.Instance.CurrentStage != null && GameManager.Instance.CurrentStage.stageIndex >= 4);
                float[] angles = triple ? new[] { -14f, 0f, 14f } : new[] { -11f, 11f };
                for (int i = 0; i < angles.Length; i++)
                    Projectile.SpawnEnemyShot(muzzle, Rotate2D(dir, angles[i]) * (shotSpeed * 1.12f), dmg, shotColor, shotRadius, 6f, visKind);
            }
            else
            {
                Projectile.SpawnEnemyShot(muzzle, dir * shotSpeed, dmg, shotColor, shotRadius, 6f, visKind);
            }

            VfxManager.Instance?.SpawnMuzzleFlash(muzzle, dir, shotColor);
            _vfx?.TriggerShootRecoil(dir, 1.15f);
        }

        private static Vector2 Rotate2D(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        protected void Move2D(Vector2 velocity, float dt, float bounceScale, bool applySeparation)
        {
            Vector2 sep = applySeparation ? ComputeSoftSeparation() : Vector2.zero;
            transform.position = ClampEnemyPos(transform.position + (Vector3)((velocity + sep) * dt));
            if (_sr != null && Mathf.Abs(velocity.x) > 0.04f) _sr.flipX = velocity.x < 0f;
            _vfx?.UpdateWalkBounce(velocity.sqrMagnitude > 0.01f, bounceScale, velocity.x);
        }

        private Vector2 ComputeSoftSeparation()
        {
            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null) return Vector2.zero;

            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
            Vector2 myPos = transform.position, push = Vector2.zero;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase other = enemies[i];
                if (other == null || other == this || other.IsDead) continue;
                Vector2 diff = myPos - (Vector2)other.transform.position;
                float minDist = (HitRadius + other.HitRadius) * 0.82f, d2 = diff.sqrMagnitude;
                if (d2 > 0.0001f && d2 < minDist * minDist)
                {
                    float d = Mathf.Sqrt(d2);
                    push += (diff / d) * ((minDist - d) * 3.8f);
                }
            }
            return push.sqrMagnitude > 3.5f * 3.5f ? push.normalized * 3.5f : push;
        }

        protected Vector3 ClampEnemyPos(Vector3 pos) => new Vector3(
            Mathf.Clamp(pos.x, GameManager.ArenaMinX - 1.6f, GameManager.ArenaMaxX + 1.6f),
            Mathf.Clamp(pos.y, GameManager.ArenaMinY - 1.6f, GameManager.ArenaMaxY + 1.6f), 0f);

        protected static bool IsInsideArena(Vector3 pos) =>
            pos.x >= GameManager.ArenaMinX - 0.1f && pos.x <= GameManager.ArenaMaxX + 0.1f &&
            pos.y >= GameManager.ArenaMinY - 0.1f && pos.y <= GameManager.ArenaMaxY + 0.1f;

        protected void CheckPlayerContact(SideScrollerPlayer player)
        {
            if (_contactCooldown > 0f || player == null || player.IsInvulnerable || Config == null) return;
            Vector2 delta = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = HitRadius + player.HitRadius;
            if (delta.sqrMagnitude <= dist * dist)
            {
                player.TakeDamage(Config.contactDamage * _stageDmgMult, delta.sqrMagnitude > 0.0004f ? delta.normalized : Vector2.right);
                _contactCooldown = 0.55f;
            }
        }

        protected void RefreshHpBar()
        {
            if (_hpRoot == null || _hpFill == null) return;
            bool show = !IsBoss && !IsDead && (IsElite || CurrentHp < MaxHp);
            _hpRoot.SetActive(show);
            if (!show) return;

            float w = 0.88f * Mathf.Clamp01(CurrentHp / Mathf.Max(1f, MaxHp));
            _hpFill.transform.localScale = new Vector3(Mathf.Max(0.01f, w), 0.08f, 1f);
            _hpFill.transform.localPosition = new Vector3((w - 0.88f) * 0.5f, 0f, 0f);
            _hpFill.color = IsElite ? new Color(1f, 0.78f, 0.14f) : new Color(1f, 0.28f, 0.32f);
        }

        protected void CancelActiveTelegraph()
        {
            if (_activeTelegraph == null) return;
            _activeTelegraph.Cancel();
            _activeTelegraph = null;
        }

        protected virtual void OnDeath()
        {
            CancelActiveTelegraph();
            if (_sr != null && _sr.enabled && _sr.sprite != null)
                VfxManager.Instance?.SpawnDeathPop(transform.position, _visualRoot != null ? _visualRoot.lossyScale : Vector3.one, _sr.sprite, _sr.flipX, _lastHitDir);

            Color burstCol = IsElite ? new Color(1f, 0.84f, 0.18f) : _deathColor;
            VfxManager.Instance?.SpawnInkSplashDecal(transform.position, new Color(burstCol.r, burstCol.g, burstCol.b, 0.36f), IsElite ? 1.50f : 0.95f, 1.9f);
            VfxManager.Instance?.SpawnShockwave(transform.position, IsElite ? 2.4f : 1.05f, burstCol, IsElite ? 0.36f : 0.22f);
            VfxManager.Instance?.SpawnBurstSparks(transform.position, burstCol, IsElite ? 16 : 8, IsElite ? 7.2f : 5.4f, IsElite ? 0.40f : 0.28f);

            GameManager gm = GameManager.Instance;
            if (IsElite)
            {
                SoundManager.Instance?.PlayExplosion();
                gm?.TriggerHitstop(0.038f, 0.14f, 0.15f);
            }

            LaneEnemySpawner spawner = gm != null ? gm.Spawner : null;
            if (spawner != null)
            {
                spawner.OnEnemyDied(this);
                int exp = (Config != null ? Config.expValue : 10) * (IsElite ? 3 : 1);
                int gold = IsElite ? 15 : (Random.value < 0.20f ? 1 : 0);
                spawner.SpawnExpOrb(transform.position, exp, gold);
                if (IsElite) spawner.SpawnSupplyCrate(transform.position, SupplyDropKind.LuckyBlindBox);
            }

            gm?.RegisterKill(this);
            ReleaseNormalToPool();
        }

        private void ReleaseNormalToPool()
        {
            if (_isReleased || IsBoss) return;
            _isReleased = true;
            if (PoolManager.Instance != null) PoolManager.Instance.Release(PoolKey, this);
            else Destroy(gameObject);
        }
    }
}
