using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class SideScrollerPlayer : MonoBehaviour
    {
        private const float DashDuration = 0.22f, DashInvulnDuration = 0.30f, DashCooldownDuration = 1.60f;
        private const float DashSpeedMultiplier = 2.65f, PostHitInvulnDuration = 0.35f, AfterimageInterval = 0.04f;
        private static readonly float[] MuzzleOffsets = { 0.62f, 0.74f, 0.76f, 0.94f };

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
        public bool IsInvulnerable => _invulnTimer > 0f || IsDashing || (GameManager.Instance?.IsRiotShieldActive ?? false);
        public float DashCooldownNormalized => _dashCooldownTimer > 0f ? Mathf.Clamp01(_dashCooldownTimer / Mathf.Max(0.2f, _activeDashCooldown)) : 0f;
        public float HitRadius => 0.45f;

        private Vector2 NormLook => LookDir.sqrMagnitude > 0.001f ? LookDir.normalized : new Vector2(FacingDir, 0f);
        private SpriteRenderer _sr, _shieldAuraSr, _reloadBarFill;
        private Transform _visualRoot;
        private GameObject _reloadBarRoot;
        private HitFlashAndSquash _visualFx;
        private Vector3 _baseScale = new Vector3(1.05f, 1.05f, 1f);
        private PrimaryWeaponType _equippedWeaponVisual = PrimaryWeaponType.Pistol;
        private bool _hasExternalAimTarget;
        private Vector2 _aimDir = Vector2.right, _touchMoveVector, _dashDir = Vector2.right, _knockbackVel;
        private float _footDustTimer, _dashTimer, _dashCooldownTimer, _afterimageTimer, _invulnTimer;
        private float _activeDashCooldown = DashCooldownDuration, _lastKnownMaxHp = 100f;

        private void Awake() => EnsureVisuals();

        private static Transform GetOrAddChild(Transform parent, string name)
        {
            Transform tr = parent.Find(name);
            if (tr != null) return tr;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private SpriteRenderer EnsureChildSprite(string name, Vector3 pos, Vector3 scale, Sprite sp, Color col, int order, Transform parent = null)
        {
            Transform tr = GetOrAddChild(parent != null ? parent : transform, name);
            tr.localPosition = pos;
            tr.localScale = scale;
            var sr = tr.GetComponent<SpriteRenderer>() ?? tr.gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.color = col;
            sr.sortingOrder = order;
            return sr;
        }

        private void EnsureVisuals()
        {
            _visualRoot ??= GetOrAddChild(transform, "VisualBody");
            if (TryGetComponent(out SpriteRenderer rootSr)) rootSr.enabled = false;
            _sr = _visualRoot.GetComponent<SpriteRenderer>() ?? _visualRoot.gameObject.AddComponent<SpriteRenderer>();
            _sr.enabled = true;
            ApplyHeroSprite(customHeroSprite ??= Resources.Load<Sprite>("Art/hero_player"));
            transform.localScale = Vector3.one;
            _visualRoot.localScale = _baseScale;
            EnsureChildSprite("FootShadow", new Vector3(0f, -0.58f, 0f), new Vector3(0.95f, 0.32f, 1f), ProceduralArt.GetCircleSprite(), new Color(0f, 0f, 0f, 0.38f), 4);
            EnsureChildSprite("HeroAura", Vector3.zero, new Vector3(1.75f, 1.75f, 1f), ProceduralArt.GetGlowSprite(), new Color(0.24f, 0.86f, 1f, 0.22f), 5);
            _visualFx = GetComponent<HitFlashAndSquash>() ?? gameObject.AddComponent<HitFlashAndSquash>();
            _visualFx.Bind(_sr, Color.white, _baseScale, _visualRoot, MotionStyle.HeroRun, CameraFollow2D.StandeeTiltX);

            if (_shieldAuraSr == null)
            {
                _shieldAuraSr = EnsureChildSprite("RiotShieldAura", Vector3.zero, Vector3.one * 2.35f, ProceduralArt.GetRingSprite(), new Color(0.20f, 0.96f, 1f, 0.85f), 22);
                _shieldAuraSr.gameObject.SetActive(false);
            }
            if (_reloadBarRoot == null)
            {
                Transform bar = GetOrAddChild(transform, "ReloadBar");
                bar.localPosition = new Vector3(0f, 0.98f, 0f);
                Sprite rect = ProceduralArt.GetRectSprite();
                EnsureChildSprite("Bg", Vector3.zero, new Vector3(0.92f, 0.13f, 1f), rect, new Color(0.06f, 0.08f, 0.14f, 0.88f), 52, bar);
                _reloadBarFill = EnsureChildSprite("Fill", Vector3.zero, new Vector3(0.84f, 0.08f, 1f), rect, new Color(0.24f, 0.94f, 1f, 1f), 53, bar);
                (_reloadBarRoot = bar.gameObject).SetActive(false);
            }
        }

        private void ApplyHeroSprite(Sprite loaded)
        {
            _sr.sprite = loaded != null ? (customHeroSprite = loaded) : ProceduralArt.GetShape(PlaceholderShape.HeroCapsule, heroBodyColor, heroAccentColor);
            float norm = loaded != null ? 1.48f / Mathf.Max(0.1f, loaded.bounds.size.y) : 1.05f;
            _baseScale = new Vector3(norm, norm, 1f);
            _sr.color = Color.white;
            _sr.sortingOrder = 10;
        }

        public void SetEquippedWeaponVisual(PrimaryWeaponType weapon)
        {
            EnsureVisuals();
            _equippedWeaponVisual = weapon;
            if (_sr == null) return;
            ApplyHeroSprite(Resources.Load<Sprite>(SaveData.GetPrimaryWeaponHeroArtPath((int)weapon)) ?? Resources.Load<Sprite>("Art/hero_player"));
            if (_visualRoot != null) _visualRoot.localScale = _baseScale;
            if (_visualFx != null) { _visualFx.UpdateBaseScale(_baseScale); _visualFx.TriggerSquash(1.28f, 0.78f); }
        }

        public bool IsTargetInSight(Vector3 targetPos, float halfAngleDeg = 58f)
        {
            Vector2 delta = (Vector2)targetPos - (Vector2)transform.position;
            float d2 = delta.sqrMagnitude;
            if (d2 < 0.0001f) return true;
            float dot = Vector2.Dot(NormLook, delta / Mathf.Sqrt(d2));
            return d2 < 1.15f * 1.15f ? dot >= 0.05f : dot >= Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
        }

        public void TurnLookToward(Vector2 targetDir, float dt, float maxTurnDegPerSec = 620f)
        {
            if (targetDir.sqrMagnitude < 0.0001f || dt <= 0f) return;
            Vector2 desired = targetDir.normalized, cur = NormLook;
            float rad = Mathf.MoveTowards(0f, Vector2.SignedAngle(cur, desired), maxTurnDegPerSec * dt) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            LookDir = new Vector2(cur.x * cos - cur.y * sin, cur.x * sin + cur.y * cos).normalized;
            if (LookDir.sqrMagnitude < 0.001f) LookDir = desired;
            if (Mathf.Abs(LookDir.x) > 0.05f) FacingDir = LookDir.x >= 0f ? 1 : -1;
        }

        public bool IsAimAligned(Vector2 targetDir, float maxAngleDeg = 24f) =>
            targetDir.sqrMagnitude < 0.0001f || Vector2.Dot(NormLook, targetDir.normalized) >= Mathf.Cos(maxAngleDeg * Mathf.Deg2Rad);

        public void SetAimState(bool isAiming, Vector2 aimDir, PrimaryWeaponType weapon)
        {
            _hasExternalAimTarget = isAiming;
            _aimDir = isAiming && aimDir.sqrMagnitude > 0.001f ? aimDir.normalized : NormLook;
            if (Mathf.Abs(LookDir.x) > 0.05f) FacingDir = LookDir.x >= 0f ? 1 : -1;
            _visualFx?.SetAimPosture(isAiming, isAiming && IsAimAligned(_aimDir, 24f) ? _aimDir : LookDir, weapon);
        }

        public Vector3 GetMuzzleWorldPos(Vector2 aimDir)
        {
            Vector2 dir = aimDir.sqrMagnitude > 0.001f ? aimDir.normalized : NormLook;
            return transform.position + (Vector3)(dir * MuzzleOffsets[Mathf.Clamp((int)_equippedWeaponVisual, 0, MuzzleOffsets.Length - 1)]) + new Vector3(0f, 0.12f, 0f);
        }

        public void TriggerShootRecoil(Vector2 fireDir, float strength = 1f) => _visualFx?.TriggerShootRecoil(fireDir, strength);
        public void SetMoveVector(Vector2 dir) => _touchMoveVector = dir.sqrMagnitude > 1f ? dir.normalized : dir;
        public void GrantTempInvuln(float seconds) { if (seconds > 0f) _invulnTimer = Mathf.Max(_invulnTimer, seconds); }
        public void SpawnUltimateAfterimage() => SpawnDashAfterimage();

        public void TriggerUltimatePose(float squashX, float squashY, Vector2 recoilDir, float recoilStrength)
        {
            _visualFx?.TriggerSquash(squashX, squashY);
            if (recoilDir.sqrMagnitude > 0.001f) _visualFx?.TriggerShootRecoil(recoilDir, recoilStrength);
        }

        public void TriggerDash()
        {
            GameManager gm = GameManager.Instance;
            if (Time.timeScale <= 0f || IsDashing || _dashCooldownTimer > 0f) return;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.BossWarning) return;
            Vector3 prePos = transform.position;
            _dashDir = MoveAimDir.sqrMagnitude > 0.01f ? MoveAimDir.normalized : new Vector2(FacingDir, 0f);
            IsDashing = true;
            _dashTimer = DashDuration;
            _afterimageTimer = 0f;
            _invulnTimer = Mathf.Max(_invulnTimer, DashInvulnDuration);
            int mineLv = gm?.Save?.GetTalentLevel(TalentType.DashMine) ?? 0;
            _dashCooldownTimer = _activeDashCooldown = DashCooldownDuration * Mathf.Max(0.65f, 1f - mineLv * 0.06f);
            _knockbackVel = Vector2.zero;
            TriggerUltimatePose(1.50f, 0.62f, -_dashDir, 1.35f);
            SoundManager.Instance?.PlayDash();
            Color cyan = new Color(0.2f, 0.95f, 1f);
            VfxManager.Instance?.SpawnShockwave(prePos, 1.85f, cyan, 0.26f);
            VfxManager.Instance?.SpawnBurstSparks(prePos, cyan, 6, 4.8f, 0.24f);
            SpawnDashAfterimage();
            if (mineLv > 0 && gm != null)
                gm.TriggerElectricBlast(prePos, 2.2f + mineLv * 0.28f, (26f + mineLv * 14f) * (Stats?.DamageMult ?? 1f), 0.45f, 4.4f, true);
        }

        public void ResetForStage(SaveData save)
        {
            EnsureVisuals();
            Stats.ResetRunPassives(save);
            _lastKnownMaxHp = CurrentHp = Stats.MaxHp;
            FacingDir = 1;
            LookDir = MoveAimDir = _aimDir = _dashDir = Vector2.right;
            _hasExternalAimTarget = IsDashing = false;
            _touchMoveVector = _knockbackVel = Vector2.zero;
            _dashTimer = _dashCooldownTimer = _afterimageTimer = _invulnTimer = 0f;
            _activeDashCooldown = DashCooldownDuration;
            transform.position = Vector3.zero;
            SetEquippedWeaponVisual(GameManager.Instance != null ? GameManager.Instance.ActivePrimaryWeapon : (PrimaryWeaponType)(save?.equippedWeapon ?? 0));
            if (_sr != null) { _sr.flipX = false; _sr.color = Color.white; }
            _visualFx?.ResetVisual();
            _shieldAuraSr?.gameObject.SetActive(false);
            _reloadBarRoot?.SetActive(false);
        }

        public void SyncMaxHpBonus()
        {
            if (Stats.MaxHp > _lastKnownMaxHp) CurrentHp = Mathf.Min(Stats.MaxHp, CurrentHp + (Stats.MaxHp - _lastKnownMaxHp));
            _lastKnownMaxHp = Stats.MaxHp;
            CurrentHp = Mathf.Clamp(CurrentHp, 0f, Stats.MaxHp);
        }

        public void TakeDamage(float rawDamage, Vector2 knockbackDir)
        {
            GameManager gm = GameManager.Instance;
            if (rawDamage <= 0f || IsInvulnerable || CurrentHp <= 0f || (gm != null && gm.GmGodMode)) return;
            if (gm != null && gm.State != GameState.Playing && gm.State != GameState.BossWarning) return;
            CurrentHp = Mathf.Max(0f, CurrentHp - rawDamage);
            _invulnTimer = Mathf.Max(_invulnTimer, PostHitInvulnDuration);
            if (knockbackDir.sqrMagnitude > 0.001f) _knockbackVel = knockbackDir.normalized * 5.2f;
            _visualFx?.TriggerHitReact(knockbackDir, false);
            SoundManager.Instance?.PlayPlayerHit();
            WeChatBridge.VibrateShort("medium");
            VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.28f, 0.32f), 8, 5.2f, 0.28f);
            DamagePopup.Spawn(transform.position + Vector3.up * 0.72f, $"-{Mathf.RoundToInt(rawDamage)}", new Color(1f, 0.28f, 0.28f));
            gm?.CameraRig?.Shake(0.20f, 0.16f);
            if (CurrentHp <= 0f) gm?.NotifyPlayerDied();
        }

        public void HealPercent(float pct)
        {
            if (pct <= 0f) return;
            float heal = Stats.MaxHp * pct;
            CurrentHp = Mathf.Min(Stats.MaxHp, CurrentHp + heal);
            DamagePopup.Spawn(transform.position + Vector3.up * 0.78f, $"+{Mathf.RoundToInt(heal)}", new Color(0.30f, 1f, 0.48f));
        }

        public void ReviveFullHp()
        {
            SyncMaxHpBonus();
            CurrentHp = Stats.MaxHp;
            IsDashing = false;
            _dashTimer = _dashCooldownTimer = _afterimageTimer = 0f;
            _invulnTimer = 1.5f;
            _knockbackVel = Vector2.zero;
            _visualFx?.ResetVisual();
        }

        private void SpawnDashAfterimage()
        {
            if (_sr != null)
                VfxManager.Instance?.SpawnAfterimage(_visualRoot != null ? _visualRoot.position : transform.position,
                    _visualRoot != null ? _visualRoot.lossyScale : transform.localScale, _sr.sprite, _sr.flipX);
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || Time.timeScale <= 0f) return;
            if (gm.State != GameState.Playing && gm.State != GameState.BossWarning) { _visualFx?.UpdateWalkBounce(false); return; }
            SyncMaxHpBonus();
            if (_equippedWeaponVisual != gm.ActivePrimaryWeapon) SetEquippedWeaponVisual(gm.ActivePrimaryWeapon);
            float dt = Time.deltaTime;
            _dashCooldownTimer = Mathf.Max(0f, _dashCooldownTimer - dt);
            _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);

            float kx = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float ky = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            Vector2 key = new Vector2(kx, ky);
            Vector2 moveInput = _touchMoveVector.sqrMagnitude > 0.01f ? _touchMoveVector : (key.sqrMagnitude > 1f ? key.normalized : key);
            if (moveInput.sqrMagnitude > 0.01f && !IsDashing)
            {
                MoveAimDir = moveInput.normalized;
                if (!_hasExternalAimTarget) TurnLookToward(MoveAimDir, dt, 540f);
            }
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift)) TriggerDash();
            if (Input.GetKeyDown(KeyCode.F)) gm.TryUseTacticalSkill();
            if (Input.GetKeyDown(KeyCode.R)) gm.TryManualReload();
            if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Q)) gm.TryCastUltimate();

            float speed = Stats.MoveSpeed * (gm.IsAdrenalineActive ? 1.25f : 1f);
            Vector2 velocity;
            if (IsDashing)
            {
                if ((_afterimageTimer += dt) >= AfterimageInterval) { _afterimageTimer -= AfterimageInterval; SpawnDashAfterimage(); }
                velocity = _dashDir * (speed * DashSpeedMultiplier);
                if ((_dashTimer -= dt) <= 0f) IsDashing = false;
            }
            else
            {
                velocity = moveInput * speed + _knockbackVel;
                _knockbackVel = Vector2.MoveTowards(_knockbackVel, Vector2.zero, 18f * dt);
            }

            Vector3 pos = new Vector3(
                Mathf.Clamp(transform.position.x + velocity.x * dt, GameManager.ArenaMinX, GameManager.ArenaMaxX),
                Mathf.Clamp(transform.position.y + velocity.y * dt, GameManager.ArenaMinY, GameManager.ArenaMaxY), 0f);
            transform.position = pos;
            UpdateOverlays(gm, pos, dt);

            if (_sr != null)
            {
                _sr.flipX = FacingDir < 0;
                _sr.color = new Color(_sr.color.r, _sr.color.g, _sr.color.b,
                    IsInvulnerable ? (IsDashing ? 0.58f : Mathf.Lerp(0.38f, 0.92f, Mathf.PingPong(Time.time * 24f, 1f))) : 1f);
            }
            if (_visualFx != null)
            {
                bool moving = !IsDashing && moveInput.sqrMagnitude > 0.01f;
                _visualFx.UpdateWalkBounce(moving, Stats.MoveSpeed / 6.2f, moveInput.x);
                if (moving && (_footDustTimer -= dt) <= 0f) { _footDustTimer = 0.14f; VfxManager.Instance?.SpawnFootDust(pos); }
                else if (!moving) _footDustTimer = 0.04f;
            }
        }

        private void UpdateOverlays(GameManager gm, Vector3 pos, float dt)
        {
            if (_reloadBarRoot != null)
            {
                bool reloading = gm.IsPrimaryReloading;
                if (_reloadBarRoot.activeSelf != reloading) _reloadBarRoot.SetActive(reloading);
                if (reloading && _reloadBarFill != null)
                {
                    float p = Mathf.Clamp01(gm.PrimaryReloadProgress), w = 0.84f * Mathf.Max(0.02f, p);
                    _reloadBarFill.transform.localScale = new Vector3(w, 0.08f, 1f);
                    _reloadBarFill.transform.localPosition = new Vector3(-0.42f + w * 0.5f, 0f, 0f);
                    _reloadBarFill.color = Color.Lerp(new Color(0.22f, 0.94f, 1f), new Color(1f, 0.88f, 0.22f), p);
                }
            }
            if (_shieldAuraSr == null) return;
            bool shieldOn = gm.IsRiotShieldActive;
            if (_shieldAuraSr.gameObject.activeSelf != shieldOn) _shieldAuraSr.gameObject.SetActive(shieldOn);
            if (!shieldOn) return;
            float s = Mathf.Sin(Time.time * 12f), pulse = 2.25f + 0.18f * s;
            _shieldAuraSr.transform.localScale = new Vector3(pulse, pulse, 1f);
            _shieldAuraSr.color = new Color(0.22f, 0.96f, 1f, 0.65f + 0.25f * s);
            if (gm.Spawner == null) return;
            IReadOnlyList<EnemyBase> enemies = gm.Spawner.ActiveEnemies;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead) continue;
                Vector2 delta = (Vector2)e.transform.position - (Vector2)pos;
                float pushR = 1.85f + e.HitRadius;
                if (delta.sqrMagnitude < pushR * pushR && delta.sqrMagnitude > 0.0001f)
                    e.transform.position += (Vector3)(delta.normalized * (7.5f * dt));
            }
        }
    }
}
