using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Base enemy controller for 360-degree 2.5D perspective urban plaza arena supporting all 5 archetypes:
    /// Chaser, Runner (flanker + sparks), Charger (rotated 2D lane TelegraphZone dash),
    /// Shooter (wind-up anticipation + recoil + ad_drone multi-shot spread), and Tank/Elite (aura + HP bar).
    /// Animates a dedicated VisualBody child so hop/hover/recoil never jitter MiniHpBar or AuraRing.
    /// </summary>
    public class EnemyBase : MonoBehaviour
    {
        public const string PoolKey = "Enemy.Normal";
        private static readonly Dictionary<string, Sprite> _artSpriteCache = new Dictionary<string, Sprite>();

        private enum ChargeState
        {
            Approach,
            Telegraphing,
            Dashing,
            Recover
        }

        public EnemyConfig Config { get; protected set; }
        public float CurrentHp { get; protected set; }
        public float MaxHp { get; protected set; }
        public bool IsDead { get; protected set; }
        public bool IsElite { get; protected set; }
        public virtual bool IsBoss => false;
        public float HitRadius { get; protected set; }

        protected Transform _visualRoot;
        protected SpriteRenderer _sr;
        protected SpriteRenderer _auraSr;
        protected HitFlashAndSquash _vfx;
        protected SpriteRenderer _hpBg;
        protected SpriteRenderer _hpFill;
        protected GameObject _hpRoot;
        protected GameObject _attachedModel3D;
        protected Animator _modelAnimator;

        protected float _aliveTime;
        protected float _slowTimer;
        protected float _stunTimer;
        protected float _wetTimer;
        protected float _burnTimer;
        protected float _burnDps;
        protected float _burnTickTimer;
        protected float _stageSpeedMult = 1f;
        protected float _stageDmgMult = 1f;
        protected float _contactCooldown;
        protected float _actionCooldown;
        protected Vector2 _knockbackVel;
        protected Vector2 _lastHitDir = Vector2.right;
        protected bool _isReleased;
        protected Color _deathColor = new Color(0.32f, 0.88f, 0.52f);

        public bool IsWet => _wetTimer > 0f;
        public bool IsBurning => _burnTimer > 0f;

        private enum MeleeAttackPhase { None, Windup, Strike, Recover }
        private MeleeAttackPhase _meleePhase;
        private float _meleeTimer;
        private Vector2 _meleeDir = Vector2.right;
        private float _meleeCooldown;

        private ChargeState _chargeState;
        private Vector2 _chargeDir = Vector2.left;
        private float _chargeTimer;
        private float _orbitSign = 1f;
        private float _sparkTimer;
        private bool _isWindingUpShot;
        private float _shootWindupTimer;
        private TelegraphZone _activeTelegraph;
        private float _auraBaseScale = 1.32f;

        protected virtual float EffectiveKnockbackResistance
        {
            get
            {
                if (Config == null)
                {
                    return 0f;
                }
                float res = Mathf.Clamp01(Config.knockbackResistance);
                if (Config.archetype == EnemyArchetype.Tank)
                {
                    res = Mathf.Max(res, 0.7f);
                }
                return res;
            }
        }

        protected virtual float MaxStunDuration => 1.5f;

        protected void EnsureComponents()
        {
            // Keep enemy sprite on a dedicated VisualBody child so hop/hover/jolt never jitter MiniHpBar or AuraRing.
            if (_visualRoot == null)
            {
                Transform existingVis = transform.Find("VisualBody");
                if (existingVis != null)
                {
                    _visualRoot = existingVis;
                }
                else
                {
                    GameObject visGo = new GameObject("VisualBody");
                    visGo.transform.SetParent(transform, false);
                    visGo.transform.localPosition = Vector3.zero;
                    _visualRoot = visGo.transform;
                }
            }

            SpriteRenderer rootSr = GetComponent<SpriteRenderer>();
            if (rootSr != null)
            {
                rootSr.enabled = false;
            }

            if (_sr == null)
            {
                _sr = _visualRoot.GetComponent<SpriteRenderer>();
                if (_sr == null)
                {
                    _sr = _visualRoot.gameObject.AddComponent<SpriteRenderer>();
                }
            }

            if (_vfx == null)
            {
                _vfx = GetComponent<HitFlashAndSquash>();
                if (_vfx == null)
                {
                    _vfx = gameObject.AddComponent<HitFlashAndSquash>();
                }
            }

            if (_auraSr == null)
            {
                GameObject auraGo = new GameObject("AuraRing");
                auraGo.transform.SetParent(transform, false);
                auraGo.transform.localPosition = new Vector3(0f, -0.05f, 0f);
                auraGo.transform.localScale = Vector3.one * 1.35f;
                _auraSr = auraGo.AddComponent<SpriteRenderer>();
                _auraSr.sprite = ProceduralArt.GetInkBrushRingSprite();
                _auraSr.sortingOrder = 16;
                auraGo.SetActive(false);
            }

            if (_hpRoot == null && !IsBoss)
            {
                _hpRoot = new GameObject("MiniHpBar");
                _hpRoot.transform.SetParent(transform, false);
                _hpRoot.transform.localPosition = new Vector3(0f, 0.78f, 0f);

                Sprite rect = ProceduralArt.GetRectSprite();

                GameObject bgGo = new GameObject("Bg");
                bgGo.transform.SetParent(_hpRoot.transform, false);
                _hpBg = bgGo.AddComponent<SpriteRenderer>();
                _hpBg.sprite = rect;
                _hpBg.color = new Color(0.08f, 0.08f, 0.12f, 0.85f);
                _hpBg.sortingOrder = 48;
                bgGo.transform.localScale = new Vector3(0.95f, 0.13f, 1f);

                GameObject fillGo = new GameObject("Fill");
                fillGo.transform.SetParent(_hpRoot.transform, false);
                _hpFill = fillGo.AddComponent<SpriteRenderer>();
                _hpFill.sprite = rect;
                _hpFill.color = new Color(1f, 0.28f, 0.32f, 1f);
                _hpFill.sortingOrder = 49;
                fillGo.transform.localScale = new Vector3(0.88f, 0.08f, 1f);
            }
        }

        private Sprite ResolveCustomSprite(EnemyConfig config)
        {
            if (config == null)
            {
                return null;
            }
            if (config.customSprite != null)
            {
                return config.customSprite;
            }
            if (string.IsNullOrEmpty(config.id))
            {
                return null;
            }

            if (_artSpriteCache.TryGetValue(config.id, out Sprite cached))
            {
                return cached;
            }

            string path = MapEnemyArtResourcePath(config.id, IsBoss);
            Sprite loaded = !string.IsNullOrEmpty(path) ? Resources.Load<Sprite>(path) : null;
            _artSpriteCache[config.id] = loaded;
            return loaded;
        }

        private static string MapEnemyArtResourcePath(string id, bool isBoss)
        {
            switch (id)
            {
                case "runaway_scooter": return "Art/enemy_scooter";
                case "soda_can_shooter": return "Art/enemy_soda_can";
                case "trash_can": return "Art/enemy_trash_can";
                case "delivery_bike": return "Art/enemy_delivery_bike";
                case "ad_drone": return "Art/enemy_ad_drone";
                case "shield_bot": return "Art/enemy_shield_bot";
                case "plush_minion": return "Art/enemy_plush_minion";
                default:
                    if (id.StartsWith("boss_") || id.StartsWith("enemy_"))
                    {
                        return "Art/" + id;
                    }
                    return (isBoss ? "Art/boss_" : "Art/enemy_") + id;
            }
        }

        private MotionStyle ResolveMotionStyle(EnemyConfig config)
        {
            if (config == null)
            {
                return MotionStyle.ChaserHop;
            }
            if (config.isFlying || config.id == "ad_drone" || config.bossPattern == BossPatternType.NeonDjMech)
            {
                return MotionStyle.HoverFloat;
            }
            if (config.archetype == EnemyArchetype.Runner ||
                config.archetype == EnemyArchetype.Charger ||
                config.bossPattern == BossPatternType.SightseeingBus)
            {
                return MotionStyle.ZoomLean;
            }
            if (config.archetype == EnemyArchetype.Tank || config.bossPattern == BossPatternType.ClawMachine)
            {
                return MotionStyle.HeavyStomp;
            }
            return MotionStyle.ChaserHop;
        }

        public virtual void Init(EnemyConfig config, float hpMult, bool isElite, Vector3 spawnPos)
        {
            EnsureComponents();

            Config = config;
            IsElite = isElite;
            IsDead = false;
            _isReleased = false;

            float baseHp = config != null ? config.maxHp : 30f;
            MaxHp = Mathf.Max(1f, baseHp * Mathf.Max(0.1f, hpMult));
            CurrentHp = MaxHp;

            float eliteScale = isElite ? 1.35f : 1f;
            Vector2 cfgScale = config != null ? config.visualScale : Vector2.one;
            HitRadius = (config != null ? config.hitRadius : 0.55f) * eliteScale;
            transform.position = new Vector3(spawnPos.x, spawnPos.y, 0f);
            transform.localScale = Vector3.one;

            Color bodyColor = config != null ? config.bodyColor : new Color(0.3f, 0.8f, 0.45f);
            Color accentColor = config != null ? config.accentColor : Color.white;
            _deathColor = bodyColor;

            if (isElite && !IsBoss)
            {
                accentColor = new Color(1f, 0.85f, 0.2f);
            }

            float targetHeight;
            if (IsBoss)
            {
                targetHeight = 2.75f;
            }
            else if (isElite)
            {
                targetHeight = 1.75f * Mathf.Clamp(cfgScale.y, 0.9f, 1.2f);
            }
            else
            {
                targetHeight = 1.25f * Mathf.Clamp(cfgScale.y, 0.65f, 1.35f);
            }

            if (_attachedModel3D != null)
            {
                Destroy(_attachedModel3D);
                _attachedModel3D = null;
                _modelAnimator = null;
            }

            bool using3DModel = false;
            if (IsBoss && config != null && !string.IsNullOrEmpty(config.id))
            {
                _attachedModel3D = Model3DLoader.TryAttachModel3D(_visualRoot, config.id, targetHeight, out _modelAnimator);
                using3DModel = _attachedModel3D != null;
            }

            Sprite resolvedArt = ResolveCustomSprite(config);
            Vector3 finalScale;

            if (using3DModel)
            {
                _sr.enabled = false;
                finalScale = Vector3.one;
            }
            else if (resolvedArt != null)
            {
                _sr.enabled = true;
                _sr.sprite = resolvedArt;
                _sr.color = Color.white;

                float rawH = Mathf.Max(0.1f, resolvedArt.bounds.size.y);
                float uniformScale = targetHeight / rawH;
                finalScale = new Vector3(uniformScale, uniformScale, 1f);
            }
            else
            {
                _sr.enabled = true;
                PlaceholderShape shape = config != null ? config.shape : PlaceholderShape.TrashCan;
                _sr.sprite = ProceduralArt.GetShape(shape, bodyColor, accentColor);
                _sr.color = Color.white;
                finalScale = new Vector3(
                    Mathf.Max(0.25f, cfgScale.x) * eliteScale,
                    Mathf.Max(0.25f, cfgScale.y) * eliteScale,
                    1f);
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
                    _auraSr.color = IsBoss
                        ? new Color(1f, 0.24f, 0.34f, 0.86f)
                        : (isElite ? new Color(1f, 0.84f, 0.16f, 0.88f) : new Color(0.24f, 0.82f, 1f, 0.70f));
                    _auraBaseScale = targetHeight * (IsBoss ? 1.15f : 1.08f);
                    _auraSr.transform.localScale = Vector3.one * _auraBaseScale;
                }
            }

            MotionStyle style = ResolveMotionStyle(config);
            float pitchX = using3DModel ? 0f : CameraFollow2D.StandeeTiltX;
            _vfx.Bind(_sr, Color.white, finalScale, _visualRoot, style, pitchX);

            _aliveTime = 0f;
            _slowTimer = 0f;
            _stunTimer = 0f;
            _wetTimer = 0f;
            _burnTimer = 0f;
            _burnDps = 0f;
            _burnTickTimer = 0.45f;
            _stageSpeedMult = 1f;
            _stageDmgMult = 1f;
            _contactCooldown = 0.2f;
            _actionCooldown = config != null ? Random.Range(0.45f, Mathf.Max(0.75f, config.attackCooldown * 0.75f)) : 1.2f;
            _knockbackVel = Vector2.zero;
            _lastHitDir = Vector2.right;
            _chargeState = ChargeState.Approach;
            _chargeTimer = 0f;
            _meleePhase = MeleeAttackPhase.None;
            _meleeTimer = 0f;
            _meleeCooldown = Random.Range(0.55f, 1.35f);
            _orbitSign = Random.value < 0.5f ? 1f : -1f;
            _sparkTimer = 0.18f;
            _isWindingUpShot = false;
            _shootWindupTimer = 0f;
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

        public void ConsumeWet()
        {
            _wetTimer = 0f;
        }

        public void ConsumeBurn()
        {
            _burnTimer = 0f;
        }

        public virtual void TakeDamage2D(float amount, bool isCrit, Vector2 knockbackVec, float slowSeconds = 0f, float stunSeconds = 0f)
        {
            if (IsDead || _isReleased)
            {
                return;
            }

            float dmg = Mathf.Max(1f, amount);
            CurrentHp -= dmg;

            Vector2 hitDir = knockbackVec.sqrMagnitude > 0.0004f
                ? knockbackVec.normalized
                : ((GameManager.Instance != null && GameManager.Instance.Player != null)
                    ? ((Vector2)transform.position - (Vector2)GameManager.Instance.Player.transform.position).normalized
                    : Vector2.right);
            if (hitDir.sqrMagnitude < 0.001f)
            {
                hitDir = Vector2.right;
            }
            _lastHitDir = hitDir;

            // Same-frame unified impact: hit-react + knockback + directional flash/sparks + SFX + popup + crit hitstop.
            if (_vfx != null)
            {
                _vfx.TriggerHitReact(hitDir, isCrit);
            }

            if (knockbackVec.sqrMagnitude > 0.0004f)
            {
                float resist = EffectiveKnockbackResistance;
                _knockbackVel += knockbackVec * ((1f - resist) * 3.3f);
                if (_knockbackVel.sqrMagnitude > 13.5f * 13.5f)
                {
                    _knockbackVel = _knockbackVel.normalized * 13.5f;
                }
            }

            Color impactColor = isCrit ? new Color(1f, 0.86f, 0.18f) : _deathColor;
            VfxManager.Instance?.SpawnHitImpact(transform.position, hitDir, impactColor, isCrit);
            SoundManager.Instance?.PlayHit(isCrit);

            Color popupColor = isCrit ? new Color(1f, 0.86f, 0.16f) : Color.white;
            DamagePopup.Spawn(transform.position + new Vector3(0f, 0.55f, 0f), Mathf.RoundToInt(dmg).ToString(), popupColor, isCrit);

            if (slowSeconds > 0f)
            {
                _slowTimer = Mathf.Max(_slowTimer, slowSeconds);
            }

            if (stunSeconds > 0f)
            {
                _stunTimer = Mathf.Max(_stunTimer, Mathf.Min(stunSeconds, MaxStunDuration));
            }

            RefreshHpBar();

            if (CurrentHp <= 0f)
            {
                CurrentHp = 0f;
                IsDead = true;
                OnDeath();
            }
            else if (isCrit)
            {
                // Hitstop first, then micro camera shake ("先停后抖").
                GameManager.Instance?.TriggerHitstop(0.024f, 0.06f, 0.07f);
            }
        }

        public void ForceKillByScreenClear()
        {
            if (IsDead || _isReleased || IsBoss)
            {
                return;
            }

            CurrentHp = 0f;
            IsDead = true;
            DamagePopup.Spawn(transform.position + new Vector3(0f, 0.5f, 0f), "清屏!", new Color(0.32f, 0.94f, 1f), true);
            VfxManager.Instance?.SpawnShockwave(transform.position, 1.15f, new Color(0.32f, 0.94f, 1f), 0.24f);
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
            if (IsDead || _isReleased)
            {
                return;
            }

            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.BossWarning))
            {
                return;
            }

            SideScrollerPlayer player = gm.Player;
            if (player == null)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _aliveTime += dt;

            if (_slowTimer > 0f)
            {
                _slowTimer -= dt;
            }

            if (_wetTimer > 0f)
            {
                _wetTimer -= dt;
            }

            if (_burnTimer > 0f)
            {
                _burnTimer -= dt;
                _burnTickTimer -= dt;
                if (_burnTickTimer <= 0f)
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

            if (_contactCooldown > 0f)
            {
                _contactCooldown -= dt;
            }

            if (_meleeCooldown > 0f)
            {
                _meleeCooldown -= dt;
            }

            if (_auraSr != null && _auraSr.gameObject.activeSelf)
            {
                float pulse = _auraBaseScale * (1f + 0.08f * Mathf.Sin(_aliveTime * 6.5f));
                _auraSr.transform.localScale = new Vector3(pulse, pulse, 1f);
                _auraSr.transform.Rotate(0f, 0f, (IsBoss ? -55f : 65f) * dt);
            }

            if (_knockbackVel.sqrMagnitude > 0.01f)
            {
                Vector3 p = transform.position + (Vector3)(_knockbackVel * dt);
                p = ClampEnemyPos(p);
                transform.position = p;
                _knockbackVel = Vector2.Lerp(_knockbackVel, Vector2.zero, Mathf.Clamp01(dt * 10f));
            }
            else
            {
                _knockbackVel = Vector2.zero;
            }

            if (_stunTimer > 0f)
            {
                _stunTimer -= dt;
                if (_vfx != null)
                {
                    _vfx.UpdateWalkBounce(false);
                }
                return;
            }

            OnBehaviorUpdate(dt, player);
            CheckPlayerContact(player);
        }

        protected virtual void OnBehaviorUpdate(float dt, SideScrollerPlayer player)
        {
            if (Config == null)
            {
                return;
            }

            float speedMult = (_slowTimer > 0f ? 0.52f : 1f) * _stageSpeedMult;
            float moveSpeed = Config.moveSpeed * speedMult;
            Vector2 toPlayer = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dirToPlayer = dist > 0.001f ? toPlayer / dist : Vector2.right;

            switch (Config.archetype)
            {
                case EnemyArchetype.Charger:
                    UpdateCharger(dt, moveSpeed, dist, dirToPlayer);
                    break;

                case EnemyArchetype.Shooter:
                    UpdateShooter(dt, moveSpeed, player, dist, dirToPlayer);
                    break;

                case EnemyArchetype.Runner:
                    UpdateRunner(dt, moveSpeed, player, dist, dirToPlayer);
                    break;

                case EnemyArchetype.Tank:
                    UpdateShieldTank(dt, moveSpeed, player, dist, dirToPlayer);
                    break;

                case EnemyArchetype.Chaser:
                default:
                    UpdateChaserBite(dt, moveSpeed, player, dist, dirToPlayer);
                    break;
            }
        }

        private void UpdateChaserBite(float dt, float moveSpeed, SideScrollerPlayer player, float dist, Vector2 dirToPlayer)
        {
            // Trash can: brief wind-up chomp -> sudden forward bite lunge + comic chomp arc!
            switch (_meleePhase)
            {
                case MeleeAttackPhase.Windup:
                    _meleeTimer -= dt;
                    Move2D(-_meleeDir * (moveSpeed * 0.35f), dt, 0.5f, false);
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Strike;
                        _meleeTimer = 0.24f;
                        if (_vfx != null) _vfx.TriggerSquash(1.42f, 0.68f);
                        VfxManager.Instance?.SpawnHitImpact(transform.position + (Vector3)(_meleeDir * 0.55f), _meleeDir, new Color(0.32f, 0.96f, 0.52f), false);
                    }
                    return;

                case MeleeAttackPhase.Strike:
                    _meleeTimer -= dt;
                    Move2D(_meleeDir * (moveSpeed * 2.55f), dt, 1.8f, false);
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Recover;
                        _meleeTimer = 0.32f;
                        _meleeCooldown = 2.0f;
                    }
                    return;

                case MeleeAttackPhase.Recover:
                    _meleeTimer -= dt;
                    if (_vfx != null) _vfx.UpdateWalkBounce(false);
                    if (_meleeTimer <= 0f) _meleePhase = MeleeAttackPhase.None;
                    return;
            }

            Move2D(dirToPlayer * moveSpeed, dt, 1.0f, true);
            if (_meleeCooldown <= 0f && dist <= 2.35f && IsInsideArena(transform.position))
            {
                _meleePhase = MeleeAttackPhase.Windup;
                _meleeTimer = 0.24f;
                _meleeDir = dirToPlayer;
                if (_vfx != null)
                {
                    _vfx.TriggerSquash(0.76f, 1.28f);
                    _vfx.TriggerHitFlash(0.08f);
                }
            }
        }

        private void UpdateShieldTank(float dt, float moveSpeed, SideScrollerPlayer player, float dist, Vector2 dirToPlayer)
        {
            // Shield bot: raises shield telegraph -> heavy ground shield-slam with red shockwave ring!
            switch (_meleePhase)
            {
                case MeleeAttackPhase.Windup:
                    _meleeTimer -= dt;
                    if (_vfx != null) _vfx.UpdateWalkBounce(false);
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Recover;
                        _meleeTimer = 0.45f;
                        _meleeCooldown = 2.8f;

                        Vector3 slamCenter = transform.position + (Vector3)(_meleeDir * 0.65f);
                        float slamRadius = IsElite ? 2.25f : 1.75f;
                        VfxManager.Instance?.SpawnShockwave(slamCenter, slamRadius, new Color(1f, 0.28f, 0.24f), 0.30f);
                        VfxManager.Instance?.SpawnBurstSparks(slamCenter, new Color(1f, 0.72f, 0.18f), 8, 5.2f, 0.26f);
                        if (_vfx != null) _vfx.TriggerSquash(1.38f, 0.68f);

                        if (player != null && !player.IsInvulnerable)
                        {
                            Vector2 d = (Vector2)player.transform.position - (Vector2)slamCenter;
                            float hitR = slamRadius + player.HitRadius;
                            if (d.sqrMagnitude <= hitR * hitR)
                            {
                                Vector2 kb = d.sqrMagnitude > 0.001f ? d.normalized : _meleeDir;
                                player.TakeDamage(Config.contactDamage * 1.25f * _stageDmgMult, kb);
                            }
                        }
                    }
                    return;

                case MeleeAttackPhase.Recover:
                    _meleeTimer -= dt;
                    if (_vfx != null) _vfx.UpdateWalkBounce(false);
                    if (_meleeTimer <= 0f) _meleePhase = MeleeAttackPhase.None;
                    return;
            }

            Move2D(dirToPlayer * moveSpeed, dt, 0.72f, true);
            if (_meleeCooldown <= 0f && dist <= 2.35f && IsInsideArena(transform.position))
            {
                _meleePhase = MeleeAttackPhase.Windup;
                _meleeTimer = 0.42f;
                _meleeDir = dirToPlayer;
                if (_vfx != null)
                {
                    _vfx.TriggerSquash(0.80f, 1.30f);
                    _vfx.TriggerHitFlash(0.14f);
                }
                VfxManager.Instance?.SpawnShockwave(transform.position, 1.2f, new Color(1f, 0.34f, 0.22f), 0.34f);
            }
        }

        private void UpdateRunner(float dt, float moveSpeed, SideScrollerPlayer player, float dist, Vector2 dirToPlayer)
        {
            bool isPlush = Config != null && Config.id == "plush_minion";

            // Scooter: charge-up drift ram with sparks | Plush minion: quick pounce leap with pink slash!
            switch (_meleePhase)
            {
                case MeleeAttackPhase.Windup:
                    _meleeTimer -= dt;
                    Move2D(-_meleeDir * (moveSpeed * 0.25f), dt, 0.6f, false);
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Strike;
                        _meleeTimer = isPlush ? 0.26f : 0.36f;
                        if (_vfx != null) _vfx.TriggerSquash(1.42f, 0.65f);
                        if (isPlush)
                        {
                            VfxManager.Instance?.SpawnHitImpact(transform.position + (Vector3)(_meleeDir * 0.45f), _meleeDir, new Color(1f, 0.44f, 0.78f), false);
                        }
                    }
                    return;

                case MeleeAttackPhase.Strike:
                    _meleeTimer -= dt;
                    Move2D(_meleeDir * (moveSpeed * (isPlush ? 2.25f : 1.95f)), dt, 2.0f, false);
                    _sparkTimer -= dt;
                    if (_sparkTimer <= 0f)
                    {
                        _sparkTimer = 0.055f;
                        Color tr = isPlush ? new Color(1f, 0.44f, 0.78f) : new Color(1f, 0.78f, 0.16f);
                        VfxManager.Instance?.SpawnTrailDot(transform.position, tr, 0.34f, 0.16f);
                    }
                    if (_meleeTimer <= 0f)
                    {
                        _meleePhase = MeleeAttackPhase.Recover;
                        _meleeTimer = 0.35f;
                        _meleeCooldown = isPlush ? 1.8f : 2.5f;
                    }
                    return;

                case MeleeAttackPhase.Recover:
                    _meleeTimer -= dt;
                    if (_vfx != null) _vfx.UpdateWalkBounce(false);
                    if (_meleeTimer <= 0f) _meleePhase = MeleeAttackPhase.None;
                    return;
            }

            float flankAngle = Mathf.Sin(_aliveTime * 3.5f + GetInstanceID() * 0.1f) * 22f * Mathf.Deg2Rad;
            float cos = Mathf.Cos(flankAngle);
            float sin = Mathf.Sin(flankAngle);
            Vector2 moveDir = new Vector2(
                dirToPlayer.x * cos - dirToPlayer.y * sin,
                dirToPlayer.x * sin + dirToPlayer.y * cos);

            Move2D(moveDir * moveSpeed, dt, 1.45f, true);

            _sparkTimer -= dt;
            if (_sparkTimer <= 0f)
            {
                _sparkTimer = 0.22f;
                VfxManager.Instance?.SpawnTrailDot(transform.position, _deathColor, 0.28f, 0.14f);
            }

            float triggerDist = isPlush ? 2.85f : 3.55f;
            if (_meleeCooldown <= 0f && dist <= triggerDist && IsInsideArena(transform.position))
            {
                _meleePhase = MeleeAttackPhase.Windup;
                _meleeTimer = isPlush ? 0.22f : 0.28f;
                _meleeDir = dirToPlayer;
                if (_vfx != null)
                {
                    _vfx.TriggerSquash(0.75f, 1.30f);
                    _vfx.TriggerHitFlash(0.09f);
                }
            }
        }

        private void UpdateCharger(float dt, float moveSpeed, float dist, Vector2 dirToPlayer)
        {
            switch (_chargeState)
            {
                case ChargeState.Approach:
                    _actionCooldown -= dt;
                    Move2D(dirToPlayer * moveSpeed, dt, 1.1f, true);

                    if (_actionCooldown <= 0f && dist <= Config.attackRange && IsInsideArena(transform.position))
                    {
                        _chargeState = ChargeState.Telegraphing;
                        _chargeDir = dirToPlayer;
                        if (_sr != null && Mathf.Abs(_chargeDir.x) > 0.02f)
                        {
                            _sr.flipX = _chargeDir.x < 0f;
                        }
                        if (_vfx != null)
                        {
                            _vfx.UpdateWalkBounce(false);
                            _vfx.TriggerSquash(0.82f, 1.18f);
                        }

                        float laneLen = Mathf.Clamp(Config.attackRange + 2.4f, 4.5f, 8.5f);
                        Vector3 zoneCenter = transform.position + (Vector3)(_chargeDir * (laneLen * 0.5f));
                        float rotDeg = Mathf.Atan2(_chargeDir.y, _chargeDir.x) * Mathf.Rad2Deg;

                        LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
                        float telegraphSec = Mathf.Max(0.38f, Config.chargeTelegraphSeconds);
                        if (spawner != null)
                        {
                            _activeTelegraph = spawner.SpawnTelegraph(
                                zoneCenter,
                                new Vector2(laneLen, 0.95f),
                                telegraphSec,
                                BeginChargeDash,
                                rotDeg,
                                false);
                        }
                        else
                        {
                            _chargeTimer = telegraphSec;
                        }
                    }
                    break;

                case ChargeState.Telegraphing:
                    if (_activeTelegraph == null)
                    {
                        _chargeTimer -= dt;
                        if (_chargeTimer <= 0f)
                        {
                            BeginChargeDash();
                        }
                    }
                    break;

                case ChargeState.Dashing:
                    _chargeTimer -= dt;
                    float dashSpeed = Config.moveSpeed * Mathf.Max(2.2f, Config.chargeSpeedMultiplier);
                    Move2D(_chargeDir * dashSpeed, dt, 2.0f, false);

                    _sparkTimer -= dt;
                    if (_sparkTimer <= 0f)
                    {
                        _sparkTimer = 0.055f;
                        VfxManager.Instance?.SpawnTrailDot(transform.position, new Color(1f, 0.45f, 0.16f), 0.42f, 0.16f);
                    }

                    if (_chargeTimer <= 0f)
                    {
                        _chargeState = ChargeState.Recover;
                        _chargeTimer = 0.55f;
                        _actionCooldown = Mathf.Max(1.7f, Config.attackCooldown);
                        if (_vfx != null)
                        {
                            _vfx.TriggerSquash(1.25f, 0.78f);
                        }
                    }
                    break;

                case ChargeState.Recover:
                    _chargeTimer -= dt;
                    if (_vfx != null)
                    {
                        _vfx.UpdateWalkBounce(false);
                    }
                    if (_chargeTimer <= 0f)
                    {
                        _chargeState = ChargeState.Approach;
                    }
                    break;
            }
        }

        private void BeginChargeDash()
        {
            _activeTelegraph = null;
            if (IsDead || _isReleased)
            {
                return;
            }

            _chargeState = ChargeState.Dashing;
            _chargeTimer = 0.56f;
            if (_vfx != null)
            {
                _vfx.TriggerSquash(1.36f, 0.72f);
            }
        }

        private void UpdateShooter(float dt, float moveSpeed, SideScrollerPlayer player, float dist, Vector2 dirToPlayer)
        {
            if (_sr != null && Mathf.Abs(dirToPlayer.x) > 0.02f)
            {
                _sr.flipX = dirToPlayer.x < 0f;
            }

            float preferMin = Config.attackRange * 0.52f;
            float preferMax = Config.attackRange * 0.92f;
            Vector2 tangent = new Vector2(-dirToPlayer.y, dirToPlayer.x) * _orbitSign;

            Vector2 desiredVel;
            if (dist > preferMax)
            {
                desiredVel = (dirToPlayer + tangent * 0.25f).normalized * moveSpeed;
            }
            else if (dist < preferMin)
            {
                desiredVel = (-dirToPlayer * 0.75f + tangent * 0.55f).normalized * moveSpeed;
            }
            else
            {
                desiredVel = tangent * (moveSpeed * 0.65f);
            }

            // Slow down slightly during the 0.28s firing anticipation wind-up so the player clearly reads the telegraph!
            if (_isWindingUpShot)
            {
                Move2D(desiredVel * 0.32f, dt, 0.75f, true);
                _shootWindupTimer -= dt;
                if (_shootWindupTimer <= 0f)
                {
                    _isWindingUpShot = false;
                    _actionCooldown = Mathf.Max(0.85f, Config.attackCooldown);
                    FireShooterVolley(dirToPlayer);
                }
                return;
            }

            Move2D(desiredVel, dt, 0.95f, true);

            _actionCooldown -= dt;
            if (_actionCooldown <= 0f && dist <= Config.attackRange * 1.25f && IsInsideArena(transform.position))
            {
                _isWindingUpShot = true;
                _shootWindupTimer = 0.28f;
                Color warnColor = Config.isFlying ? new Color(1f, 0.26f, 0.78f) : new Color(1f, 0.62f, 0.16f);
                if (_vfx != null)
                {
                    _vfx.TriggerSquash(1.28f, 1.28f);
                    _vfx.TriggerHitFlash(0.12f);
                }
                VfxManager.Instance?.SpawnBurstSparks(transform.position + (Vector3)(dirToPlayer * 0.35f), warnColor, 4, 2.8f, 0.22f);
            }
        }

        private void FireShooterVolley(Vector2 dirToPlayer)
        {
            float shotSpeed = Mathf.Max(3.6f, Config.projectileSpeed * Mathf.Lerp(1f, _stageSpeedMult, 0.55f));
            bool isDrone = Config.isFlying || Config.id == "ad_drone";
            EnemyShotVisualKind visKind = isDrone ? EnemyShotVisualKind.Laser : EnemyShotVisualKind.Soda;
            Color shotColor = isDrone ? new Color(1f, 0.22f, 0.78f) : new Color(1f, 0.56f, 0.14f);
            float shotRadius = isDrone ? 0.25f : 0.30f;
            float dmg = Config.contactDamage * _stageDmgMult;
            Vector3 muzzle = transform.position + (Vector3)(dirToPlayer * 0.42f);

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;

            if (isDrone)
            {
                // Flying ad_drone fires a crisp 2-shot magenta laser spread (±11°), or 3-shot if Elite / Stage 4+!
                bool triple = IsElite || (GameManager.Instance != null && GameManager.Instance.CurrentStage != null && GameManager.Instance.CurrentStage.stageIndex >= 4);
                float[] angles = triple ? new[] { -14f, 0f, 14f } : new[] { -11f, 11f };
                for (int i = 0; i < angles.Length; i++)
                {
                    Vector2 shotDir = Rotate2D(dirToPlayer, angles[i]);
                    SpawnSingleEnemyShot(spawner, muzzle, shotDir * (shotSpeed * 1.12f), dmg, shotColor, shotRadius, visKind);
                }
            }
            else
            {
                SpawnSingleEnemyShot(spawner, muzzle, dirToPlayer * shotSpeed, dmg, shotColor, shotRadius, visKind);
            }

            // Same-frame muzzle flash + visible recoil kick!
            VfxManager.Instance?.SpawnMuzzleFlash(muzzle, dirToPlayer, shotColor);
            if (_vfx != null)
            {
                _vfx.TriggerShootRecoil(dirToPlayer, 1.15f);
            }
        }

        private static void SpawnSingleEnemyShot(
            LaneEnemySpawner spawner, Vector3 pos, Vector2 vel, float dmg, Color col, float radius,
            EnemyShotVisualKind visKind = EnemyShotVisualKind.Default)
        {
            if (spawner != null)
            {
                spawner.SpawnEnemyShot(pos, vel, dmg, col, radius, visKind);
            }
            else
            {
                Projectile.SpawnEnemyShot(pos, vel, dmg, col, radius, 6f, visKind);
            }
        }

        private static Vector2 Rotate2D(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        protected void Move2D(Vector2 velocity, float dt, float bounceScale, bool applySeparation)
        {
            Vector2 sep = applySeparation ? ComputeSoftSeparation() : Vector2.zero;
            Vector2 totalMove = (velocity + sep) * dt;

            Vector3 pos = transform.position + (Vector3)totalMove;
            pos = ClampEnemyPos(pos);
            transform.position = pos;

            if (_sr != null && Mathf.Abs(velocity.x) > 0.04f)
            {
                _sr.flipX = velocity.x < 0f;
            }

            if (_vfx != null)
            {
                _vfx.UpdateWalkBounce(velocity.sqrMagnitude > 0.01f, bounceScale, velocity.x);
            }
        }

        private Vector2 ComputeSoftSeparation()
        {
            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null)
            {
                return Vector2.zero;
            }

            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
            Vector2 myPos = transform.position;
            Vector2 push = Vector2.zero;
            float myR = HitRadius;

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase other = enemies[i];
                if (other == null || other == this || other.IsDead)
                {
                    continue;
                }

                Vector2 diff = myPos - (Vector2)other.transform.position;
                float minDist = (myR + other.HitRadius) * 0.82f;
                float d2 = diff.sqrMagnitude;
                if (d2 > 0.0001f && d2 < minDist * minDist)
                {
                    float d = Mathf.Sqrt(d2);
                    push += (diff / d) * ((minDist - d) * 3.8f);
                }
            }

            if (push.sqrMagnitude > 3.5f * 3.5f)
            {
                push = push.normalized * 3.5f;
            }
            return push;
        }

        protected Vector3 ClampEnemyPos(Vector3 pos)
        {
            float margin = 1.6f;
            pos.x = Mathf.Clamp(pos.x, GameManager.ArenaMinX - margin, GameManager.ArenaMaxX + margin);
            pos.y = Mathf.Clamp(pos.y, GameManager.ArenaMinY - margin, GameManager.ArenaMaxY + margin);
            pos.z = 0f;
            return pos;
        }

        protected static bool IsInsideArena(Vector3 pos)
        {
            return pos.x >= GameManager.ArenaMinX - 0.1f &&
                   pos.x <= GameManager.ArenaMaxX + 0.1f &&
                   pos.y >= GameManager.ArenaMinY - 0.1f &&
                   pos.y <= GameManager.ArenaMaxY + 0.1f;
        }

        protected void CheckPlayerContact(SideScrollerPlayer player)
        {
            if (_contactCooldown > 0f || player == null || player.IsInvulnerable || Config == null)
            {
                return;
            }

            Vector2 delta = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = HitRadius + player.HitRadius;
            if (delta.sqrMagnitude <= dist * dist)
            {
                Vector2 kbDir = delta.sqrMagnitude > 0.0004f ? delta.normalized : Vector2.right;
                player.TakeDamage(Config.contactDamage * _stageDmgMult, kbDir);
                _contactCooldown = 0.55f;
            }
        }

        protected void RefreshHpBar()
        {
            if (_hpRoot == null || _hpFill == null)
            {
                return;
            }

            bool show = !IsBoss && !IsDead && (IsElite || CurrentHp < MaxHp);
            _hpRoot.SetActive(show);
            if (!show)
            {
                return;
            }

            float pct = Mathf.Clamp01(CurrentHp / Mathf.Max(1f, MaxHp));
            float fullWidth = 0.88f;
            float w = fullWidth * pct;
            _hpFill.transform.localScale = new Vector3(Mathf.Max(0.01f, w), 0.08f, 1f);
            _hpFill.transform.localPosition = new Vector3((w - fullWidth) * 0.5f, 0f, 0f);
            _hpFill.color = IsElite ? new Color(1f, 0.78f, 0.14f) : new Color(1f, 0.28f, 0.32f);
        }

        protected void CancelActiveTelegraph()
        {
            if (_activeTelegraph != null)
            {
                _activeTelegraph.Cancel();
                _activeTelegraph = null;
            }
        }

        protected virtual void OnDeath()
        {
            CancelActiveTelegraph();

            // Launch white-gold spinning knockback death-pop ghost instead of abrupt vanish!
            if (_sr != null && _sr.enabled && _sr.sprite != null)
            {
                Vector3 visScale = _visualRoot != null ? _visualRoot.lossyScale : Vector3.one;
                VfxManager.Instance?.SpawnDeathPop(transform.position, visScale, _sr.sprite, _sr.flipX, _lastHitDir);
            }

            // Vibrant street graffiti spray decal on the plaza + comic starburst burst!
            Color burstCol = IsElite ? new Color(1f, 0.84f, 0.18f) : _deathColor;
            VfxManager.Instance?.SpawnInkSplashDecal(
                transform.position,
                new Color(burstCol.r, burstCol.g, burstCol.b, 0.36f),
                IsElite ? 1.50f : 0.95f,
                1.9f);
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

                int exp = Config != null ? Config.expValue : 10;
                int gold;
                if (IsElite)
                {
                    exp *= 3;
                    gold = 15;
                }
                else
                {
                    gold = Random.value < 0.20f ? 1 : 0;
                }
                spawner.SpawnExpOrb(transform.position, exp, gold);

                if (IsElite)
                {
                    spawner.SpawnSupplyCrate(transform.position, SupplyDropKind.LuckyBlindBox);
                }
            }

            if (gm != null)
            {
                gm.RegisterKill(this);
            }

            ReleaseNormalToPool();
        }

        private void ReleaseNormalToPool()
        {
            if (_isReleased || IsBoss)
            {
                return;
            }
            _isReleased = true;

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
