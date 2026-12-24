using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class SideScrollerPlayer : MonoBehaviour
    {
        private const float DashDuration = 0.22f;
        private const float DashInvulnDuration = 0.30f;
        private const float DashCooldownDuration = 1.60f;
        private const float DashSpeedMultiplier = 2.65f;
        private const float PostHitInvulnDuration = 0.35f;
        private const float AfterimageInterval = 0.04f;

        [Header("Optional Custom Art (Swap later to replace placeholder)")]
        public Sprite customHeroSprite;
        public Color heroBodyColor = new Color(0.22f, 0.68f, 1f);
        public Color heroAccentColor = new Color(1f, 0.84f, 0.20f);

        public PlayerStats Stats { get; } = new PlayerStats();
        public float CurrentHp { get; private set; } = 100f;
        public int FacingDir { get; private set; } = 1;
        public Vector2 LookDir { get; private set; } = Vector2.right;
        public Vector2 MoveAimDir { get; private set; } = Vector2.right;
        public bool IsDashing { get; private set; }
        public bool IsInvulnerable => _invulnTimer > 0f || IsDashing ||
            (GameManager.Instance != null && GameManager.Instance.IsRiotShieldActive);
        public float DashCooldownNormalized => _dashCooldownTimer > 0f
            ? Mathf.Clamp01(_dashCooldownTimer / Mathf.Max(0.2f, _activeDashCooldownDuration))
            : 0f;
        public float HitRadius => 0.45f;

        private SpriteRenderer _spriteRenderer;
        private Transform _visualRoot;
        private SpriteRenderer _shieldAuraSr;
        private GameObject _reloadBarRoot;
        private SpriteRenderer _reloadBarFill;
        private GameObject _model3D;
        private Animator _modelAnimator;
        private HitFlashAndSquash _visualFx;
        private Vector3 _baseScale = new Vector3(1.05f, 1.05f, 1f);
        private float _footDustTimer;

        private PrimaryWeaponType _equippedWeaponVisual = PrimaryWeaponType.Pistol;
        private bool _isAiming;
        private bool _hasExternalAimTarget;
        private Vector2 _aimDir = Vector2.right;
        private Vector2 _touchMoveVector;
        private Vector2 _dashDir = Vector2.right;
        private float _dashTimer;
        private float _dashCooldownTimer;
        private float _activeDashCooldownDuration = DashCooldownDuration;
        private float _afterimageTimer;
        private float _invulnTimer;
        private Vector2 _knockbackVel;
        private float _lastKnownMaxHp = 100f;

        private void Awake()
        {
            EnsureVisuals();
        }

        private void EnsureVisuals()
        {
            // Keep hero sprite on a dedicated VisualBody child so hop/recoil/jolt never jitter the shadow or root collider.
            if (_visualRoot == null)
            {
                Transform existingVis = transform.Find("VisualBody");
                if (existingVis != null)
                {
                    _visualRoot = existingVis;
                }
                else
                {
                    var visGo = new GameObject("VisualBody");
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

            if (_spriteRenderer == null)
            {
                _spriteRenderer = _visualRoot.GetComponent<SpriteRenderer>();
                if (_spriteRenderer == null)
                {
                    _spriteRenderer = _visualRoot.gameObject.AddComponent<SpriteRenderer>();
                }
            }

            if (_model3D == null)
            {
                _model3D = Model3DLoader.TryAttachModel3D(_visualRoot, "hero_player", 1.55f, out _modelAnimator);
            }

            bool hasModel3D = _model3D != null;
            if (hasModel3D)
            {
                _spriteRenderer.enabled = false;
                _baseScale = Vector3.one;
            }
            else
            {
                _spriteRenderer.enabled = true;
                if (customHeroSprite == null)
                {
                    customHeroSprite = Resources.Load<Sprite>("Art/hero_player");
                }

                bool hasCustomArt = customHeroSprite != null;
                _spriteRenderer.sprite = hasCustomArt
                    ? customHeroSprite
                    : ProceduralArt.GetShape(PlaceholderShape.HeroCapsule, heroBodyColor, heroAccentColor);
                _spriteRenderer.color = Color.white;
                _spriteRenderer.sortingOrder = 10;

                if (hasCustomArt)
                {
                    float normScale = 1.48f / Mathf.Max(0.1f, customHeroSprite.bounds.size.y);
                    _baseScale = new Vector3(normScale, normScale, 1f);
                }
                else
                {
                    _baseScale = new Vector3(1.05f, 1.05f, 1f);
                }
            }

            transform.localScale = Vector3.one;
            _visualRoot.localScale = _baseScale;

            Transform existingShadow = transform.Find("FootShadow");
            if (existingShadow == null)
            {
                var shadowGo = new GameObject("FootShadow");
                shadowGo.transform.SetParent(transform, false);
                shadowGo.transform.localPosition = new Vector3(0f, -0.58f, 0f);
                shadowGo.transform.localScale = new Vector3(0.95f, 0.32f, 1f);
                var shadowSr = shadowGo.AddComponent<SpriteRenderer>();
                shadowSr.sprite = ProceduralArt.GetCircleSprite();
                shadowSr.color = new Color(0f, 0f, 0f, 0.38f);
                shadowSr.sortingOrder = 4;
            }
            else
            {
                existingShadow.localPosition = new Vector3(0f, -0.58f, 0f);
                existingShadow.localScale = new Vector3(0.95f, 0.32f, 1f);
            }

            Transform existingAura = transform.Find("HeroAura");
            if (existingAura == null)
            {
                var auraGo = new GameObject("HeroAura");
                auraGo.transform.SetParent(transform, false);
                auraGo.transform.localPosition = Vector3.zero;
                auraGo.transform.localScale = new Vector3(1.75f, 1.75f, 1f);
                var auraSr = auraGo.AddComponent<SpriteRenderer>();
                auraSr.sprite = ProceduralArt.GetGlowSprite();
                auraSr.color = new Color(0.24f, 0.86f, 1f, 0.22f);
                auraSr.sortingOrder = 5;
            }
            else
            {
                existingAura.localPosition = Vector3.zero;
                existingAura.localScale = new Vector3(1.75f, 1.75f, 1f);
            }

            if (_visualFx == null)
            {
                _visualFx = GetComponent<HitFlashAndSquash>();
                if (_visualFx == null)
                {
                    _visualFx = gameObject.AddComponent<HitFlashAndSquash>();
                }
            }
            float standeePitchX = hasModel3D ? 0f : CameraFollow2D.StandeeTiltX;
            _visualFx.Bind(_spriteRenderer, Color.white, _baseScale, _visualRoot, MotionStyle.HeroRun, standeePitchX);

            Transform leftoverCone = transform.Find("AimSightCone");
            if (leftoverCone != null)
            {
                Destroy(leftoverCone.gameObject);
            }
            EnsureShieldAuraVisual();
            EnsureReloadBarVisual();
        }

        private void EnsureReloadBarVisual()
        {
            if (_reloadBarRoot != null) return;
            Transform existing = transform.Find("ReloadBar");
            if (existing != null)
            {
                _reloadBarRoot = existing.gameObject;
                Transform fillTr = existing.Find("Fill");
                if (fillTr != null) _reloadBarFill = fillTr.GetComponent<SpriteRenderer>();
                _reloadBarRoot.SetActive(false);
                return;
            }

            _reloadBarRoot = new GameObject("ReloadBar");
            _reloadBarRoot.transform.SetParent(transform, false);
            _reloadBarRoot.transform.localPosition = new Vector3(0f, 0.98f, 0f);

            Sprite rect = ProceduralArt.GetRectSprite();

            GameObject bgGo = new GameObject("Bg");
            bgGo.transform.SetParent(_reloadBarRoot.transform, false);
            SpriteRenderer bgSr = bgGo.AddComponent<SpriteRenderer>();
            bgSr.sprite = rect;
            bgSr.color = new Color(0.06f, 0.08f, 0.14f, 0.88f);
            bgSr.sortingOrder = 52;
            bgGo.transform.localScale = new Vector3(0.92f, 0.13f, 1f);

            GameObject fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(_reloadBarRoot.transform, false);
            _reloadBarFill = fillGo.AddComponent<SpriteRenderer>();
            _reloadBarFill.sprite = rect;
            _reloadBarFill.color = new Color(0.24f, 0.94f, 1f, 1f);
            _reloadBarFill.sortingOrder = 53;
            fillGo.transform.localScale = new Vector3(0.84f, 0.08f, 1f);

            _reloadBarRoot.SetActive(false);
        }

        private void EnsureShieldAuraVisual()
        {
            if (_shieldAuraSr != null) return;
            Transform existing = transform.Find("RiotShieldAura");
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
                _shieldAuraSr = go.GetComponent<SpriteRenderer>();
            }
            else
            {
                go = new GameObject("RiotShieldAura");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localScale = Vector3.one * 2.35f;
                _shieldAuraSr = go.AddComponent<SpriteRenderer>();
                _shieldAuraSr.sprite = ProceduralArt.GetRingSprite();
                _shieldAuraSr.color = new Color(0.20f, 0.96f, 1f, 0.85f);
                _shieldAuraSr.sortingOrder = 22;
            }
            if (go != null) go.SetActive(false);
        }

        public void SetEquippedWeaponVisual(PrimaryWeaponType weapon)
        {
            EnsureVisuals();
            _equippedWeaponVisual = weapon;
            if (_model3D != null || _spriteRenderer == null)
            {
                return;
            }

            string path = SaveData.GetPrimaryWeaponHeroArtPath((int)weapon);
            Sprite loaded = Resources.Load<Sprite>(path);
            if (loaded == null)
            {
                loaded = Resources.Load<Sprite>("Art/hero_player");
            }

            if (loaded != null)
            {
                customHeroSprite = loaded;
                _spriteRenderer.sprite = loaded;
                float normScale = 1.48f / Mathf.Max(0.1f, loaded.bounds.size.y);
                _baseScale = new Vector3(normScale, normScale, 1f);
            }
            else
            {
                _spriteRenderer.sprite = ProceduralArt.GetShape(PlaceholderShape.HeroCapsule, heroBodyColor, heroAccentColor);
                _baseScale = new Vector3(1.05f, 1.05f, 1f);
            }

            _spriteRenderer.color = Color.white;
            if (_visualRoot != null)
            {
                _visualRoot.localScale = _baseScale;
            }
            if (_visualFx != null)
            {
                _visualFx.UpdateBaseScale(_baseScale);
                _visualFx.TriggerSquash(1.28f, 0.78f);
            }
        }

        public bool IsTargetInSight(Vector3 targetPos, float halfAngleDeg = 58f)
        {
            Vector2 delta = (Vector2)targetPos - (Vector2)transform.position;
            float sqrDist = delta.sqrMagnitude;
            if (sqrDist < 0.0001f)
            {
                return true;
            }

            Vector2 look = LookDir.sqrMagnitude > 0.001f ? LookDir.normalized : new Vector2(FacingDir, 0f);
            float dot = Vector2.Dot(look, delta / Mathf.Sqrt(sqrDist));
            if (sqrDist < 1.15f * 1.15f)
            {
                return dot >= 0.05f;
            }

            return dot >= Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
        }

        public void TurnLookToward(Vector2 targetDir, float dt, float maxTurnDegPerSec = 620f)
        {
            if (targetDir.sqrMagnitude < 0.0001f || dt <= 0f)
            {
                return;
            }

            Vector2 desired = targetDir.normalized;
            Vector2 current = LookDir.sqrMagnitude > 0.001f ? LookDir.normalized : new Vector2(FacingDir, 0f);
            float signedAngle = Vector2.SignedAngle(current, desired);
            float stepDeg = Mathf.MoveTowards(0f, signedAngle, maxTurnDegPerSec * dt);
            float rad = stepDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            LookDir = new Vector2(current.x * cos - current.y * sin, current.x * sin + current.y * cos).normalized;
            if (LookDir.sqrMagnitude < 0.001f)
            {
                LookDir = desired;
            }

            if (Mathf.Abs(LookDir.x) > 0.05f)
            {
                FacingDir = LookDir.x >= 0f ? 1 : -1;
            }
        }

        public bool IsAimAligned(Vector2 targetDir, float maxAngleDeg = 24f)
        {
            if (targetDir.sqrMagnitude < 0.0001f)
            {
                return true;
            }

            Vector2 look = LookDir.sqrMagnitude > 0.001f ? LookDir.normalized : new Vector2(FacingDir, 0f);
            return Vector2.Dot(look, targetDir.normalized) >= Mathf.Cos(maxAngleDeg * Mathf.Deg2Rad);
        }

        public void SetAimState(bool isAiming, Vector2 aimDir, PrimaryWeaponType weapon)
        {
            _isAiming = isAiming;
            _hasExternalAimTarget = isAiming;
            if (isAiming && aimDir.sqrMagnitude > 0.001f)
            {
                _aimDir = aimDir.normalized;
            }
            else if (LookDir.sqrMagnitude > 0.001f)
            {
                _aimDir = LookDir.normalized;
            }

            if (Mathf.Abs(LookDir.x) > 0.05f)
            {
                FacingDir = LookDir.x >= 0f ? 1 : -1;
            }

            if (_visualFx != null)
            {
                bool locked = isAiming && IsAimAligned(_aimDir, 24f);
                _visualFx.SetAimPosture(isAiming, locked ? _aimDir : LookDir, weapon);
            }
        }

        public Vector3 GetMuzzleWorldPos(Vector2 aimDir)
        {
            Vector2 dir = aimDir.sqrMagnitude > 0.001f
                ? aimDir.normalized
                : (LookDir.sqrMagnitude > 0.001f ? LookDir.normalized : new Vector2(FacingDir, 0f));

            float muzzleOffset;
            switch (_equippedWeaponVisual)
            {
                case PrimaryWeaponType.Pistol: muzzleOffset = 0.62f; break;
                case PrimaryWeaponType.Rifle: muzzleOffset = 0.74f; break;
                case PrimaryWeaponType.Minigun: muzzleOffset = 0.76f; break;
                case PrimaryWeaponType.Barrett: muzzleOffset = 0.94f; break;
                default: muzzleOffset = 0.68f; break;
            }

            return transform.position + (Vector3)(dir * muzzleOffset) + new Vector3(0f, 0.12f, 0f);
        }

        public void TriggerShootRecoil(Vector2 fireDir, float strength = 1f)
        {
            if (_visualFx != null)
            {
                _visualFx.TriggerShootRecoil(fireDir, strength);
            }
        }

        public void SetMoveVector(Vector2 dir)
        {
            _touchMoveVector = dir.sqrMagnitude > 1f ? dir.normalized : dir;
        }

        public void TriggerDash()
        {
            if (Time.timeScale <= 0f) return;
            if (GameManager.Instance != null &&
                GameManager.Instance.State != GameState.Playing &&
                GameManager.Instance.State != GameState.BossWarning)
            {
                return;
            }

            if (IsDashing || _dashCooldownTimer > 0f) return;

            Vector3 preDashPos = transform.position;
            _dashDir = MoveAimDir.sqrMagnitude > 0.01f ? MoveAimDir.normalized : new Vector2(FacingDir, 0f);
            IsDashing = true;
            _dashTimer = DashDuration;
            _afterimageTimer = 0f;
            _invulnTimer = Mathf.Max(_invulnTimer, DashInvulnDuration);
            int dashMineLv = GameManager.Instance != null && GameManager.Instance.Save != null
                ? GameManager.Instance.Save.GetTalentLevel(TalentType.DashMine)
                : 0;
            _activeDashCooldownDuration = DashCooldownDuration * Mathf.Max(0.65f, 1f - dashMineLv * 0.06f);
            _dashCooldownTimer = _activeDashCooldownDuration;
            _knockbackVel = Vector2.zero;

            if (_visualFx != null)
            {
                _visualFx.TriggerSquash(1.50f, 0.62f);
                _visualFx.TriggerShootRecoil(-_dashDir, 1.35f);
            }

            SoundManager.Instance?.PlayDash();
            VfxManager.Instance?.SpawnShockwave(preDashPos, 1.85f, new Color(0.2f, 0.95f, 1f), 0.26f);
            VfxManager.Instance?.SpawnBurstSparks(preDashPos, new Color(0.2f, 0.95f, 1f), 6, 4.8f, 0.24f);
            SpawnDashAfterimage();
            TryDetonateDashMine(preDashPos);
        }

        private void TryDetonateDashMine(Vector3 minePos)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.Save == null) return;

            int mineLv = gm.Save.GetTalentLevel(TalentType.DashMine);
            if (mineLv <= 0) return;

            float radius = 2.2f + mineLv * 0.28f;
            float dmg = (26f + mineLv * 14f) * (Stats != null ? Stats.DamageMult : 1f);
            Color electroCyan = new Color(0.18f, 0.96f, 1f);

            VfxManager.Instance?.SpawnShockwave(minePos, radius, electroCyan, 0.34f);
            VfxManager.Instance?.SpawnBurstSparks(minePos, new Color(0.35f, 0.98f, 1f), 12, 6.6f, 0.30f);
            SoundManager.Instance?.PlayShockwave();

            if (gm.Spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = gm.Spawner.ActiveEnemies;
                bool triggeredElectro = false;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead) continue;

                    Vector2 delta = (Vector2)e.transform.position - (Vector2)minePos;
                    float hitR = radius + e.HitRadius;
                    if (delta.sqrMagnitude > hitR * hitR) continue;

                    bool wetSynergy = e.IsWet;
                    float hitDmg = wetSynergy ? dmg * 1.85f : dmg;
                    Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * 4.4f : Vector2.right * 4.4f;

                    if (wetSynergy)
                    {
                        triggeredElectro = true;
                        e.ConsumeWet();
                        VfxManager.Instance?.SpawnLightningArc(minePos, e.transform.position, electroCyan, 0.24f);
                        DamagePopup.Spawn(e.transform.position + new Vector3(0f, 1.0f, 0f), "超载电爆!", electroCyan, true);
                    }

                    e.TakeDamage2D(hitDmg, wetSynergy, kb, 0f, 0.45f);
                }

                if (triggeredElectro)
                {
                    gm.NotifyElementalSynergy("超载电爆");
                }
            }

            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated) continue;
                float hitR = radius + barrel.HitRadius;
                if (((Vector2)barrel.transform.position - (Vector2)minePos).sqrMagnitude <= hitR * hitR)
                {
                    barrel.TakeHit(dmg);
                }
            }
        }

        public void ResetForStage(SaveData save)
        {
            EnsureVisuals();
            Stats.ResetRunPassives(save);
            _lastKnownMaxHp = Stats.MaxHp;
            CurrentHp = Stats.MaxHp;
            FacingDir = 1;
            LookDir = Vector2.right;
            MoveAimDir = Vector2.right;
            _isAiming = false;
            _hasExternalAimTarget = false;
            _aimDir = Vector2.right;
            IsDashing = false;
            _touchMoveVector = Vector2.zero;
            _dashDir = Vector2.right;
            _dashTimer = 0f;
            _dashCooldownTimer = 0f;
            _activeDashCooldownDuration = DashCooldownDuration;
            _afterimageTimer = 0f;
            _invulnTimer = 0f;
            _knockbackVel = Vector2.zero;

            transform.position = Vector3.zero;
            PrimaryWeaponType activeWeapon = GameManager.Instance != null
                ? GameManager.Instance.ActivePrimaryWeapon
                : (PrimaryWeaponType)(save != null ? save.equippedWeapon : 0);
            SetEquippedWeaponVisual(activeWeapon);
            if (_spriteRenderer != null)
            {
                _spriteRenderer.flipX = false;
                _spriteRenderer.color = Color.white;
            }
            if (_visualFx != null)
            {
                _visualFx.ResetVisual();
            }
            if (_shieldAuraSr != null)
            {
                _shieldAuraSr.gameObject.SetActive(false);
            }
            if (_reloadBarRoot != null)
            {
                _reloadBarRoot.SetActive(false);
            }
        }

        public void SyncMaxHpBonus()
        {
            if (Stats.MaxHp > _lastKnownMaxHp)
            {
                float delta = Stats.MaxHp - _lastKnownMaxHp;
                CurrentHp = Mathf.Min(Stats.MaxHp, CurrentHp + delta);
            }
            _lastKnownMaxHp = Stats.MaxHp;
            CurrentHp = Mathf.Clamp(CurrentHp, 0f, Stats.MaxHp);
        }

        public void TakeDamage(float rawDamage, Vector2 knockbackDir)
        {
            if (GameManager.Instance != null && GameManager.Instance.GmGodMode) return;
            if (rawDamage <= 0f || IsInvulnerable || CurrentHp <= 0f) return;
            if (GameManager.Instance != null &&
                GameManager.Instance.State != GameState.Playing &&
                GameManager.Instance.State != GameState.BossWarning)
            {
                return;
            }

            CurrentHp = Mathf.Max(0f, CurrentHp - rawDamage);
            _invulnTimer = Mathf.Max(_invulnTimer, PostHitInvulnDuration);

            if (knockbackDir.sqrMagnitude > 0.001f)
            {
                _knockbackVel = knockbackDir.normalized * 5.2f;
            }

            if (_visualFx != null)
            {
                _visualFx.TriggerHitReact(knockbackDir, false);
            }

            SoundManager.Instance?.PlayPlayerHit();
            VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.28f, 0.32f), 8, 5.2f, 0.28f);
            DamagePopup.Spawn(transform.position + Vector3.up * 0.72f, $"-{Mathf.RoundToInt(rawDamage)}", new Color(1f, 0.28f, 0.28f));

            if (GameManager.Instance != null && GameManager.Instance.CameraRig != null)
            {
                GameManager.Instance.CameraRig.Shake(0.20f, 0.16f);
            }

            if (CurrentHp <= 0f)
            {
                GameManager.Instance?.NotifyPlayerDied();
            }
        }

        public void HealPercent(float pct)
        {
            if (pct <= 0f) return;
            float heal = Stats.MaxHp * pct;
            CurrentHp = Mathf.Min(Stats.MaxHp, CurrentHp + heal);
            DamagePopup.Spawn(transform.position + Vector3.up * 0.78f, $"+{Mathf.RoundToInt(heal)}", new Color(0.30f, 1f, 0.48f));
        }

        public void GrantTempInvuln(float seconds)
        {
            if (seconds <= 0f) return;
            _invulnTimer = Mathf.Max(_invulnTimer, seconds);
        }

        public void SpawnUltimateAfterimage()
        {
            SpawnDashAfterimage();
        }

        public void TriggerUltimatePose(float squashX, float squashY, Vector2 recoilDir, float recoilStrength)
        {
            if (_visualFx != null)
            {
                _visualFx.TriggerSquash(squashX, squashY);
                if (recoilDir.sqrMagnitude > 0.001f)
                {
                    _visualFx.TriggerShootRecoil(recoilDir, recoilStrength);
                }
            }
        }

        public void ReviveFullHp()
        {
            SyncMaxHpBonus();

            // Safety sync so the in-game rooster weapon pose can never drift from ActivePrimaryWeapon.
            if (_equippedWeaponVisual != GameManager.Instance.ActivePrimaryWeapon)
            {
                SetEquippedWeaponVisual(GameManager.Instance.ActivePrimaryWeapon);
            }
            CurrentHp = Stats.MaxHp;
            IsDashing = false;
            _dashTimer = 0f;
            _dashCooldownTimer = 0f;
            _afterimageTimer = 0f;
            _invulnTimer = 1.5f;
            _knockbackVel = Vector2.zero;

            if (_visualFx != null)
            {
                _visualFx.ResetVisual();
            }
        }

        private void SpawnDashAfterimage()
        {
            if (_spriteRenderer == null) return;
            Vector3 imgPos = _visualRoot != null ? _visualRoot.position : transform.position;
            Vector3 imgScale = _visualRoot != null ? _visualRoot.lossyScale : transform.localScale;
            VfxManager.Instance?.SpawnAfterimage(
                imgPos,
                imgScale,
                _spriteRenderer.sprite,
                _spriteRenderer.flipX);
        }

        private void Update()
        {
            if (GameManager.Instance == null || Time.timeScale <= 0f) return;
            GameState state = GameManager.Instance.State;
            if (state != GameState.Playing && state != GameState.BossWarning)
            {
                if (_visualFx != null) _visualFx.UpdateWalkBounce(false);
                return;
            }

            SyncMaxHpBonus();

            // Safety sync so the in-game rooster weapon pose can never drift from ActivePrimaryWeapon.
            if (_equippedWeaponVisual != GameManager.Instance.ActivePrimaryWeapon)
            {
                SetEquippedWeaponVisual(GameManager.Instance.ActivePrimaryWeapon);
            }

            float dt = Time.deltaTime;
            if (_dashCooldownTimer > 0f) _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - dt);
            if (_invulnTimer > 0f) _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);

            // 360-degree Keyboard (WASD / Arrows) + VirtualJoystick input
            Vector2 keyInput = Vector2.zero;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) keyInput.x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) keyInput.x += 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) keyInput.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) keyInput.y -= 1f;
            if (keyInput.sqrMagnitude > 1f) keyInput.Normalize();

            Vector2 moveInput = _touchMoveVector.sqrMagnitude > 0.01f ? _touchMoveVector : keyInput;
            if (moveInput.sqrMagnitude > 0.01f && !IsDashing)
            {
                Vector2 normMove = moveInput.normalized;
                MoveAimDir = normMove;
                if (!_hasExternalAimTarget)
                {
                    TurnLookToward(normMove, dt, 540f);
                }
            }

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift))
            {
                TriggerDash();
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                GameManager.Instance?.TryUseTacticalSkill();
            }

            if (Input.GetKeyDown(KeyCode.R))
            {
                GameManager.Instance?.TryManualReload();
            }

            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Q))
            {
                GameManager.Instance?.TryCastUltimate();
            }

            float speedBuffMult = GameManager.Instance.IsAdrenalineActive ? 1.25f : 1f;
            Vector2 velocity;
            if (IsDashing)
            {
                _dashTimer -= dt;
                _afterimageTimer += dt;
                if (_afterimageTimer >= AfterimageInterval)
                {
                    _afterimageTimer -= AfterimageInterval;
                    SpawnDashAfterimage();
                }

                velocity = _dashDir * (Stats.MoveSpeed * speedBuffMult * DashSpeedMultiplier);
                if (_dashTimer <= 0f)
                {
                    IsDashing = false;
                }
            }
            else
            {
                velocity = moveInput * (Stats.MoveSpeed * speedBuffMult) + _knockbackVel;
                _knockbackVel = Vector2.MoveTowards(_knockbackVel, Vector2.zero, 18f * dt);
            }

            Vector3 pos = transform.position;
            pos.x = Mathf.Clamp(pos.x + velocity.x * dt, GameManager.ArenaMinX, GameManager.ArenaMaxX);
            pos.y = Mathf.Clamp(pos.y + velocity.y * dt, GameManager.ArenaMinY, GameManager.ArenaMaxY);
            pos.z = 0f;
            transform.position = pos;

            // World-space reload progress bar above hero's head ONLY while reloading.
            if (_reloadBarRoot != null)
            {
                bool reloading = GameManager.Instance.IsPrimaryReloading;
                if (_reloadBarRoot.activeSelf != reloading)
                {
                    _reloadBarRoot.SetActive(reloading);
                }
                if (reloading && _reloadBarFill != null)
                {
                    float p = Mathf.Clamp01(GameManager.Instance.PrimaryReloadProgress);
                    float w = 0.84f * Mathf.Max(0.02f, p);
                    _reloadBarFill.transform.localScale = new Vector3(w, 0.08f, 1f);
                    _reloadBarFill.transform.localPosition = new Vector3(-0.42f + w * 0.5f, 0f, 0f);
                    _reloadBarFill.color = Color.Lerp(new Color(0.22f, 0.94f, 1f), new Color(1f, 0.88f, 0.22f), p);
                }
            }

            // RiotShield visual aura & close-contact pushback.
            bool shieldOn = GameManager.Instance.IsRiotShieldActive;
            if (_shieldAuraSr != null)
            {
                if (_shieldAuraSr.gameObject.activeSelf != shieldOn)
                {
                    _shieldAuraSr.gameObject.SetActive(shieldOn);
                }
                if (shieldOn)
                {
                    float pulse = 2.25f + 0.18f * Mathf.Sin(Time.time * 12f);
                    _shieldAuraSr.transform.localScale = new Vector3(pulse, pulse, 1f);
                    _shieldAuraSr.color = new Color(0.22f, 0.96f, 1f, 0.65f + 0.25f * Mathf.Sin(Time.time * 12f));

                    LaneEnemySpawner spawner = GameManager.Instance.Spawner;
                    if (spawner != null)
                    {
                        IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
                        for (int i = enemies.Count - 1; i >= 0; i--)
                        {
                            EnemyBase e = enemies[i];
                            if (e == null || e.IsDead) continue;
                            Vector2 delta = (Vector2)e.transform.position - (Vector2)pos;
                            float pushR = 1.85f + e.HitRadius;
                            if (delta.sqrMagnitude < pushR * pushR && delta.sqrMagnitude > 0.0001f)
                            {
                                Vector2 pushDir = delta.normalized;
                                e.transform.position += (Vector3)(pushDir * (7.5f * dt));
                            }
                        }
                    }
                }
            }

            if (_model3D != null)
            {
                float targetYaw = FacingDir >= 0 ? 90f : -90f;
                _model3D.transform.localRotation = Quaternion.Lerp(
                    _model3D.transform.localRotation,
                    Quaternion.Euler(0f, targetYaw, 0f),
                    Mathf.Clamp01(dt * 16f));
                if (_modelAnimator != null)
                {
                    _modelAnimator.speed = IsDashing ? 1.8f : (moveInput.sqrMagnitude > 0.01f ? 1.15f : 0.7f);
                }
            }
            else if (_spriteRenderer != null)
            {
                _spriteRenderer.flipX = FacingDir < 0;

                // Semi-transparent blink visual during dash & invulnerability frames
                Color c = _spriteRenderer.color;
                if (IsInvulnerable)
                {
                    float blink = Mathf.PingPong(Time.time * 24f, 1f);
                    c.a = IsDashing ? 0.58f : Mathf.Lerp(0.38f, 0.92f, blink);
                }
                else
                {
                    c.a = 1f;
                }
                _spriteRenderer.color = c;
            }

            if (_visualFx != null)
            {
                bool isMoving = !IsDashing && moveInput.sqrMagnitude > 0.01f;
                _visualFx.UpdateWalkBounce(isMoving, Stats.MoveSpeed / 6.2f, moveInput.x);

                if (isMoving)
                {
                    _footDustTimer -= dt;
                    if (_footDustTimer <= 0f)
                    {
                        _footDustTimer = 0.14f;
                        VfxManager.Instance?.SpawnFootDust(transform.position);
                    }
                }
                else
                {
                    _footDustTimer = 0.04f;
                }
            }
        }
    }
}
