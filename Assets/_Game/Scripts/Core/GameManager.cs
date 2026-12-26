using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class GameManager : MonoBehaviour
    {
        public const float ArenaMinX = -9.2f, ArenaMaxX = 9.2f, ArenaMinY = -4.6f, ArenaMaxY = 4.4f;
        public const int MaxTakeAllAdsPerRun = 2;
        public static GameManager Instance { get; private set; }

        [Header("Catalog & Scene References")]
        public GameCatalog Catalog;
        public SideScrollerPlayer Player;
        public AutoWeaponSystem Weapons;
        public LaneEnemySpawner Spawner;
        public CameraFollow2D CameraRig;
        public UrbanParallaxBg ParallaxBg;

        public GameState State { get; private set; } = GameState.MainMenu;
        public SaveData Save { get; private set; }
        public IAdService Ads { get; private set; }
        public ISaveStorage Storage { get; private set; }
        public BackendClient Backend { get; private set; }
        public bool AdsEnabled => Backend == null || Backend.AdsEnabled;
        public bool IsBackendOnline => Backend != null && Backend.IsLoggedIn;
        public StageConfig CurrentStage { get; private set; }

        public float ElapsedTime { get; private set; }
        public int KillCount { get; private set; }
        public int RunGold { get; private set; }
        public int RunCollectedGold { get; private set; }
        public int PlayerLevel { get; private set; } = 1;
        public int CurrentExp { get; private set; }
        public int ExpToNextLevel { get; private set; } = 30;
        public bool HasRevivedThisRun { get; private set; }
        public bool HasDoubledGoldThisRun { get; private set; }
        public int TakeAllAdsRemaining { get; private set; } = MaxTakeAllAdsPerRun;
        public PrimaryWeaponType ActivePrimaryWeapon { get; private set; } = PrimaryWeaponType.Pistol;
        public PrimaryWeaponType? PendingAdTrialWeapon { get; private set; }
        public bool IsFirstRunMinigunTrialActive { get; private set; }
        public float GlobalMagnetRemaining { get; private set; }
        public bool GmGodMode { get; private set; }
        public string ActiveComboBadge { get; private set; } = string.Empty;
        public float ActiveComboTimer { get; private set; }
        public string ActiveSynergyBadge => ActiveComboBadge;
        public string ActiveSynergyName => ActiveComboBadge;
        public float ActiveSynergyTimer => ActiveComboTimer;
        public TacticalSkillType ActiveTacticalSkill => (TacticalSkillType)(Save?.equippedSkill ?? 0);
        public float TacticalSkillCooldownRemaining { get; private set; }
        public float TacticalSkillCooldownDuration { get; private set; }
        public float TacticalSkillCooldownNormalized =>
            TacticalSkillCooldownDuration > 0.01f ? Mathf.Clamp01(TacticalSkillCooldownRemaining / TacticalSkillCooldownDuration) : 0f;
        public bool IsTacticalSkillReady => TacticalSkillCooldownRemaining <= 0f;
        public float AdrenalineRemaining { get; private set; }
        public bool IsAdrenalineActive => AdrenalineRemaining > 0f;
        public float AdrenalineRateMult { get; private set; } = 1.45f;
        public float AdrenalineCritBonus { get; private set; } = 0.20f;
        public float RiotShieldRemaining { get; private set; }
        public bool IsRiotShieldActive => RiotShieldRemaining > 0f;
        public int CurrentWaveNumber => Spawner != null ? Spawner.CurrentWaveNumber : 1;
        public int TotalWaves => Spawner != null ? Spawner.TotalWaves : 15;
        public int CurrentWaveRemainingEnemies => Spawner != null ? Spawner.WaveRemainingEnemies : 0;
        public bool IsBossWave => Spawner != null && Spawner.IsBossWave;
        public string CurrentWaveName => Spawner != null ? Spawner.CurrentWaveName : string.Empty;
        public int PrimaryCurrentAmmo => Weapons != null ? Weapons.PrimaryCurrentAmmo : 0;
        public int PrimaryMaxAmmo => Weapons != null ? Weapons.PrimaryMaxAmmo : 10;
        public bool IsPrimaryReloading => Weapons != null && Weapons.IsPrimaryReloading;
        public float PrimaryReloadProgress => Weapons != null ? Weapons.PrimaryReloadProgress : 0f;
        public float RapidFireRemaining { get; private set; }
        public float UltimateCharge { get; private set; }
        public bool IsUltimateReady => UltimateCharge >= 100f;
        public float UltimateNormalized => Mathf.Clamp01(UltimateCharge / 100f);

        public event Action<GameState> OnStateChanged;
        public event Action<List<UpgradeChoice>, bool> OnLevelUpRequested;
        public event Action<string> OnToastMessage;
        public event Action OnSaveUpdated;

        private int _runGoldBanked;
        private bool _defeatFinishPending, _bossWarningTriggered, _gmSandboxActive, _riotShieldExplodeOnEnd;
        private float _bossWarningTimer, _lastHitstopTime = -10f, _riotShieldEndBlastDmg;
        private GameState _stateBeforeLevelUp = GameState.Playing;
        private Coroutine _hitstopRoutine, _ultimateRoutine;

        private static readonly Dictionary<string, string> EnemyArtPaths = new Dictionary<string, string>
        {
            ["trash_can"] = "Art/enemy_trash_can", ["runaway_scooter"] = "Art/enemy_scooter",
            ["delivery_bike"] = "Art/enemy_delivery_bike", ["soda_can_shooter"] = "Art/enemy_soda_can",
            ["ad_drone"] = "Art/enemy_ad_drone", ["shield_bot"] = "Art/enemy_shield_bot",
            ["plush_minion"] = "Art/enemy_plush_minion", ["boss_claw_machine"] = "Art/boss_claw_machine",
            ["boss_sightseeing_bus"] = "Art/boss_sightseeing_bus", ["boss_neon_dj_mech"] = "Art/boss_neon_dj_mech"
        };
        private static readonly Dictionary<string, string> WeaponArtPaths = new Dictionary<string, string>
        {
            ["boba_gatling"] = "Art/proj_boba_bullet", ["soda_grenade"] = "Art/proj_soda_grenade", ["neon_skateboard"] = "Art/proj_neon_skateboard"
        };

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            InitializeServices();
            EnsureCatalog();
        }

        private void Start() { if (State == GameState.MainMenu) SoundManager.Instance?.PlayBgm("bgm_menu", 0.30f); }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void InitializeServices()
        {
            Ads ??= new MockAdService();
            Storage ??= new JsonFileSaveStorage();
            Save ??= Storage.Load();
            Save.EnsureValid();
            if (State == GameState.MainMenu && !PendingAdTrialWeapon.HasValue) ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
            if (Backend == null)
            {
                Backend = GetComponent<BackendClient>() ?? gameObject.AddComponent<BackendClient>();
                Backend.Bootstrap(Save, ApplyAuthoritativeSave, () => OnSaveUpdated?.Invoke());
            }
        }

        private void ApplyIfOk(int code, SaveDataDto dto) { if (code == 0 && dto != null) ApplyAuthoritativeSave(dto); }

        private void ApplyAuthoritativeSave(SaveDataDto dto)
        {
            if (_gmSandboxActive || dto == null || Save == null) return;
            BackendClient.ApplyDtoToSave(dto, Save);
            Storage?.Save(Save);
            if (State == GameState.MainMenu && !PendingAdTrialWeapon.HasValue) ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
            Player?.Stats.Recalculate(Save);
            OnSaveUpdated?.Invoke();
        }

        public void EnsureCatalog()
        {
            InitializeServices();
            bool rebuild = Catalog?.stages == null || Catalog.stages.Count < SaveData.MaxStageCount;
            for (int i = 0; !rebuild && i < Catalog.stages.Count; i++)
                rebuild = Catalog.stages[i]?.waves == null || Catalog.stages[i].waves.Count < 15 || (i == 0 && Catalog.stages[i].clearGoldReward != 110);
            if (rebuild) Catalog = BuildDefaultUrbanCatalog();
            else BindResourcesArtToCatalog(Catalog);
        }

        private static void BindResourcesArtToCatalog(GameCatalog catalog)
        {
            if (catalog?.enemies != null)
                foreach (EnemyConfig e in catalog.enemies)
                    if (e != null && e.customSprite == null && e.id != null && EnemyArtPaths.TryGetValue(e.id, out string p))
                        e.customSprite = Resources.Load<Sprite>(p);
            if (catalog?.weapons != null)
                foreach (WeaponConfig w in catalog.weapons)
                    if (w != null && w.projectileSprite == null && w.id != null && WeaponArtPaths.TryGetValue(w.id, out string p))
                        w.projectileSprite = Resources.Load<Sprite>(p);
        }

        private void ResolveSceneReferences()
        {
            Player ??= FindObjectOfType<SideScrollerPlayer>();
            Weapons ??= FindObjectOfType<AutoWeaponSystem>();
            Spawner ??= FindObjectOfType<LaneEnemySpawner>();
            CameraRig ??= FindObjectOfType<CameraFollow2D>();
            ParallaxBg ??= FindObjectOfType<UrbanParallaxBg>();
        }

        private static float Tick(float val, float dt) => val > 0f ? Mathf.Max(0f, val - dt) : 0f;

        private void Update()
        {
            if (State != GameState.Playing && State != GameState.BossWarning) return;
            float dt = Time.deltaTime;
            ElapsedTime += dt;
            RapidFireRemaining = Tick(RapidFireRemaining, dt);
            GlobalMagnetRemaining = Tick(GlobalMagnetRemaining, dt);
            TacticalSkillCooldownRemaining = Tick(TacticalSkillCooldownRemaining, dt);
            AdrenalineRemaining = Tick(AdrenalineRemaining, dt);
            if (ActiveComboTimer > 0f && (ActiveComboTimer = Tick(ActiveComboTimer, dt)) <= 0f) ActiveComboBadge = string.Empty;
            if (RiotShieldRemaining > 0f && (RiotShieldRemaining = Tick(RiotShieldRemaining, dt)) <= 0f && _riotShieldExplodeOnEnd)
            {
                _riotShieldExplodeOnEnd = false;
                if (Player != null)
                {
                    Vector3 c = Player.transform.position;
                    DamagePopup.Spawn(c + Vector3.up * 0.9f, "力场引爆!", new Color(0.20f, 0.96f, 1f), true);
                    TriggerElectricBlast(c, 4.6f, Mathf.Max(20f, _riotShieldEndBlastDmg), 0.65f, 6.4f, false);
                }
            }
            if (UltimateCharge < 100f) UltimateCharge = Mathf.Min(100f, UltimateCharge + 1.2f * dt);

            if (State == GameState.Playing)
            {
                if (!_bossWarningTriggered && CurrentStage != null && Spawner != null && (Spawner.IsBossWave || Spawner.ActiveBoss != null))
                {
                    _bossWarningTriggered = true;
                    _bossWarningTimer = 2.2f;
                    SetState(GameState.BossWarning);
                    SoundManager.Instance?.PlayBossWarning();
                    CameraRig?.Shake(0.28f, 0.45f);
                    ShowToast($"高能预警！首领「{CurrentStage.bossEnemy?.displayName ?? "巨型都市首领"}」来袭！");
                }
            }
            else if ((_bossWarningTimer -= dt) <= 0f) SetState(GameState.Playing);
        }

        public void NotifyElementalSynergy(string synergyName)
        {
            if (string.IsNullOrEmpty(synergyName)) return;
            ActiveComboBadge = synergyName;
            ActiveComboTimer = 4.5f;
        }

        private void ResetBuffTimers()
        {
            RapidFireRemaining = GlobalMagnetRemaining = ActiveComboTimer = 0f;
            TacticalSkillCooldownRemaining = TacticalSkillCooldownDuration = AdrenalineRemaining = RiotShieldRemaining = _riotShieldEndBlastDmg = 0f;
            ActiveComboBadge = string.Empty;
            AdrenalineRateMult = 1.45f;
            AdrenalineCritBonus = 0.20f;
            _riotShieldExplodeOnEnd = false;
        }

        public void StartStage(int stageIndex)
        {
            FlushPendingDefeatFinish();
            EnsureCatalog();
            ResolveSceneReferences();

            CurrentStage = Catalog.stages.Count > 0 ? Catalog.stages[0] : null;
            for (int i = 0; i < Catalog.stages.Count; i++)
                if (Catalog.stages[i] != null && Catalog.stages[i].stageIndex == stageIndex) { CurrentStage = Catalog.stages[i]; break; }

            ElapsedTime = _bossWarningTimer = 0f;
            KillCount = RunGold = RunCollectedGold = _runGoldBanked = CurrentExp = 0;
            PlayerLevel = 1;
            ExpToNextLevel = 30;
            _defeatFinishPending = HasRevivedThisRun = HasDoubledGoldThisRun = _bossWarningTriggered = false;
            TakeAllAdsRemaining = MaxTakeAllAdsPerRun;
            ResetBuffTimers();

            if (PendingAdTrialWeapon.HasValue)
            {
                ActivePrimaryWeapon = PendingAdTrialWeapon.Value;
                PendingAdTrialWeapon = null;
                IsFirstRunMinigunTrialActive = false;
            }
            else if (!Save.firstRunTrialDone && Save.equippedWeapon == (int)PrimaryWeaponType.Pistol && !Save.OwnsWeapon((int)PrimaryWeaponType.Minigun))
            {
                ActivePrimaryWeapon = PrimaryWeaponType.Minigun;
                IsFirstRunMinigunTrialActive = true;
            }
            else
            {
                ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
                IsFirstRunMinigunTrialActive = false;
            }

            int airdropLv = Save.GetTalentLevel(TalentType.Airdrop);
            UltimateCharge = Mathf.Min(100f, 35f + airdropLv * 13f);
            CancelCoroutines();
            Time.timeScale = 1f;

            ParallaxBg?.ApplyTheme(CurrentStage);
            Player?.ResetForStage(Save);
            if (CameraRig != null && Player != null) CameraRig.SetTarget(Player.transform);
            Weapons?.ResetForStage(Catalog, Player);
            if (Spawner != null) { Spawner.ClearAll(); if (CurrentStage != null) Spawner.BeginStage(CurrentStage); }
            if (CurrentStage != null) Backend?.StartRun(CurrentStage.stageIndex);

            SetState(GameState.Playing);
            ShowToast(IsFirstRunMinigunTrialActive ? "新手首局福利！免费体验【暴走机枪】！"
                : (CurrentStage != null ? $"出发！第 {CurrentStage.stageIndex} 关：{CurrentStage.stageName}" : string.Empty));
            if (airdropLv >= 5 && Spawner != null)
            {
                Spawner.SpawnSupplyCrate((Player != null ? Player.transform.position : Vector3.zero) + new Vector3(1.6f, 0.2f, 0f), SupplyDropKind.LuckyBlindBox);
                ShowToast("开局空投满级！免费幸运盲盒已空降！");
            }
        }

        public void ReturnToMainMenu()
        {
            CancelCoroutines();
            FlushPendingDefeatFinish();
            Time.timeScale = 1f;
            ResetBuffTimers();
            if (Save != null) ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
            Spawner?.ClearAll();
            SetState(GameState.MainMenu);
        }

        public void AddExp(int amount)
        {
            if (amount <= 0 || (State != GameState.Playing && State != GameState.BossWarning)) return;
            if ((CurrentExp += amount) < ExpToNextLevel) return;
            CurrentExp -= ExpToNextLevel;
            PlayerLevel++;
            ExpToNextLevel = Mathf.RoundToInt(30f + (PlayerLevel - 1) * 18f + (PlayerLevel - 1) * (PlayerLevel - 1) * 2.5f);
            OpenLevelUpModal(false);
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            InitializeServices();
            int finalGold = Mathf.Max(1, Mathf.RoundToInt(amount * (1f + Save.GetTalentLevel(TalentType.GoldGain) * 0.10f)));
            RunGold += finalGold;
            RunCollectedGold += finalGold;
        }

        public void RegisterKill(EnemyBase enemy) { KillCount++; UltimateCharge = Mathf.Min(100f, UltimateCharge + 5.5f); }
        public void TryManualReload() => Weapons?.TryManualReload();
        public void ShowToast(string msg) { if (!string.IsNullOrEmpty(msg)) OnToastMessage?.Invoke(msg); }

        public void TriggerHitstop(float duration = 0.028f, float followUpShakeDur = 0f, float followUpShakeAmp = 0f)
        {
            if (duration <= 0f || (State != GameState.Playing && State != GameState.BossWarning)) return;
            if (Time.timeScale < 0.95f || Time.unscaledTime - _lastHitstopTime < 0.16f) return;
            _lastHitstopTime = Time.unscaledTime;
            if (_hitstopRoutine != null) StopCoroutine(_hitstopRoutine);
            _hitstopRoutine = StartCoroutine(HitstopRoutine(duration, followUpShakeDur, followUpShakeAmp));
        }

        private IEnumerator HitstopRoutine(float duration, float shakeDur, float shakeAmp)
        {
            Time.timeScale = 0.06f;
            yield return new WaitForSecondsRealtime(duration);
            _hitstopRoutine = null;
            if ((State == GameState.Playing || State == GameState.BossWarning) && Time.timeScale > 0f) Time.timeScale = 1f;
            if (shakeDur > 0f && shakeAmp > 0f) { CameraRig?.Shake(shakeAmp, shakeDur); if (shakeAmp >= 0.06f) CameraRig?.PunchFov(-1.5f, 0.13f); }
        }

        private void CancelCoroutines()
        {
            if (_hitstopRoutine != null) { StopCoroutine(_hitstopRoutine); _hitstopRoutine = null; }
            if (_ultimateRoutine != null) { StopCoroutine(_ultimateRoutine); _ultimateRoutine = null; }
        }

        private bool IsCombatActive() => Player != null && (State == GameState.Playing || State == GameState.BossWarning);
        private float GetUltimateBaseAtk() => 34f * (Player?.Stats?.DamageMult ?? 1f);

        public bool TryCastUltimate()
        {
            if (Time.timeScale <= 0f || !IsCombatActive() || !IsUltimateReady) return false;
            UltimateCharge = 0f;
            PrimaryWeaponType weapon = ActivePrimaryWeapon;
            string ultName = SaveData.GetPrimaryWeaponUltimateName((int)weapon);
            SoundManager.Instance?.PlayUltimate();
            WeChatBridge.VibrateShort("heavy");
            if (_ultimateRoutine != null) StopCoroutine(_ultimateRoutine);
            _ultimateRoutine = weapon switch
            {
                PrimaryWeaponType.Pistol => StartCoroutine(CastPistolUltimateRoutine(ultName)),
                PrimaryWeaponType.Rifle => StartCoroutine(CastRifleUltimateRoutine(ultName)),
                PrimaryWeaponType.Minigun => StartCoroutine(CastMinigunUltimateRoutine(ultName)),
                _ => StartCoroutine(CastBarrettUltimateRoutine(ultName))
            };
            ShowToast($"大招爆发：【{ultName}】！");
            return true;
        }

        private IEnumerator CastPistolUltimateRoutine(string ultName)
        {
            Color cyan = new Color(0.20f, 0.96f, 1f), gold = new Color(1f, 0.88f, 0.22f);
            Player.GrantTempInvuln(1.0f);
            DamagePopup.Spawn(Player.transform.position + Vector3.up * 1.05f, ultName + "!", cyan, true);

            int[] counts = { 12, 16, 20 };
            for (int v = 0; v < counts.Length && IsCombatActive(); v++)
            {
                Vector3 origin = Player.transform.position;
                float area = Player.Stats?.AreaMult ?? 1f, critRate = Mathf.Clamp01((Player.Stats?.CritRate ?? 0.08f) + 0.50f);
                float baseAtk = GetUltimateBaseAtk() * 1.65f;
                Player.SpawnUltimateAfterimage();
                Player.TriggerUltimatePose(1.38f, 0.72f, new Vector2(v % 2 == 0 ? 1f : -1f, 0.25f), 1.15f);
                VfxManager.Instance?.SpawnShockwave(origin, (3.6f + v * 0.8f) * area, v % 2 == 0 ? cyan : gold, 0.32f);
                VfxManager.Instance?.SpawnBurstSparks(origin, gold, 10, 7.2f, 0.28f);
                SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Pistol);
                CameraRig?.Shake(0.16f, 0.14f);
                CameraRig?.PunchFov(-1.2f, 0.12f);

                for (int i = 0; i < counts[v]; i++)
                {
                    float rad = (v * 15f + i * (360f / counts[v])) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    bool crit = UnityEngine.Random.value < critRate;
                    Projectile.SpawnPlayerProjectile(WeaponType.BobaGatling, origin + (Vector3)(dir * 0.45f), dir * 22f,
                        baseAtk * (crit ? 2.0f : 1f), crit, 5, 0f, 2.8f, 0.32f * area, 1.4f, true,
                        i % 2 == 0 ? cyan : gold, null, 0.48f * area, 1, 16f);
                }
                yield return new WaitForSeconds(0.24f);
            }
            _ultimateRoutine = null;
        }

        private IEnumerator CastRifleUltimateRoutine(string ultName)
        {
            Color flare = new Color(1f, 0.44f, 0.14f), ember = new Color(1f, 0.84f, 0.20f);
            Vector3 p = Player.transform.position;
            Player.TriggerUltimatePose(0.84f, 1.32f, Vector2.down, 1.2f);
            VfxManager.Instance?.SpawnShockwave(p, 4.2f, flare, 0.36f);
            VfxManager.Instance?.SpawnBurstSparks(p, ember, 14, 7.8f, 0.34f);
            DamagePopup.Spawn(p + Vector3.up * 1.05f, ultName + "!", flare, true);
            CameraRig?.PunchFov(-1.6f, 0.14f);

            for (int strike = 0; strike < 8 && IsCombatActive(); strike++)
            {
                Vector3 pos = PickRifleAirstrikePos(strike);
                float rad = 3.2f * (Player.Stats?.AreaMult ?? 1f), dmg = GetUltimateBaseAtk() * 2.6f;
                TelegraphZone.Spawn(pos, new Vector2(rad * 1.9f, rad * 1.9f), 0.22f, () => ExecuteIncendiaryStrike(pos, rad, dmg), 0f, true);
                yield return new WaitForSeconds(0.14f);
            }
            _ultimateRoutine = null;
        }

        private Vector3 PickRifleAirstrikePos(int strikeIdx)
        {
            Vector3 c = Player != null ? Player.transform.position : Vector3.zero;
            if (Spawner != null)
            {
                if (strikeIdx == 0 && Spawner.ActiveBoss != null && !Spawner.ActiveBoss.IsDead) return Spawner.ActiveBoss.transform.position;
                EnemyBase rnd = Spawner.FindRandomEnemy(c, 15f);
                if (rnd != null && !rnd.IsDead)
                    return rnd.transform.position + new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), UnityEngine.Random.Range(-0.45f, 0.45f), 0f);
            }
            float ang = (strikeIdx * 45f + UnityEngine.Random.Range(-15f, 15f)) * Mathf.Deg2Rad, d = UnityEngine.Random.Range(2.4f, 6.2f);
            return new Vector3(Mathf.Clamp(c.x + Mathf.Cos(ang) * d, ArenaMinX + 1f, ArenaMaxX - 1f),
                Mathf.Clamp(c.y + Mathf.Sin(ang) * d, ArenaMinY + 1f, ArenaMaxY - 1f), 0f);
        }

        private void ExecuteIncendiaryStrike(Vector3 center, float blastRadius, float blastDmg)
        {
            if (State != GameState.Playing && State != GameState.BossWarning) return;
            Color fire = new Color(1f, 0.42f, 0.12f), gold = new Color(1f, 0.86f, 0.22f);
            VfxManager.Instance?.SpawnInkSplashDecal(center, new Color(1f, 0.34f, 0.12f, 0.40f), 1.8f, 2.2f);
            VfxManager.Instance?.SpawnShockwave(center, blastRadius, fire, 0.34f);
            VfxManager.Instance?.SpawnShockwave(center, blastRadius * 0.65f, gold, 0.24f);
            VfxManager.Instance?.SpawnBurstSparks(center, fire, 14, 8.2f, 0.36f);
            SoundManager.Instance?.PlayExplosion();
            CameraRig?.Shake(0.18f, 0.16f);

            bool pyro = false;
            if (Spawner != null)
            {
                for (int i = Spawner.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = Spawner.ActiveEnemies[i];
                    if (e == null || e.IsDead) continue;
                    Vector2 d = (Vector2)e.transform.position - (Vector2)center;
                    float r = blastRadius + e.HitRadius;
                    if (d.sqrMagnitude > r * r) continue;
                    bool burning = ConsumePyroIfBurning(e, gold, ref pyro);
                    e.ApplyBurn(4.5f, blastDmg * 0.18f);
                    e.TakeDamage2D(burning ? blastDmg * 1.45f : blastDmg, true, (d.sqrMagnitude > 0.001f ? d.normalized : Vector2.right) * 5.2f, 0f, 0.22f);
                }
            }
            if (pyro) NotifyElementalSynergy("爆裂追击");
            HitBarrelsInRadius(center, blastRadius, blastDmg);
        }

        private static bool ConsumePyroIfBurning(EnemyBase e, Color col, ref bool pyro)
        {
            if (!e.IsBurning) return false;
            pyro = true;
            e.ConsumeBurn();
            DamagePopup.Spawn(e.transform.position + Vector3.up, "爆裂追击!", col, true);
            return true;
        }

        private IEnumerator CastMinigunUltimateRoutine(string ultName)
        {
            Color magenta = new Color(1f, 0.24f, 0.72f), gold = new Color(1f, 0.86f, 0.18f);
            Player.GrantTempInvuln(2.0f);
            DamagePopup.Spawn(Player.transform.position + Vector3.up * 1.05f, ultName + "!", magenta, true);
            VfxManager.Instance?.SpawnShockwave(Player.transform.position, 4.8f, magenta, 0.42f);
            CameraRig?.PunchFov(-2.0f, 0.20f);

            for (int s = 0; s < 32 && IsCombatActive(); s++)
            {
                Vector3 origin = Player.transform.position;
                float area = Player.Stats?.AreaMult ?? 1f, dmg = GetUltimateBaseAtk() * 0.95f, baseAng = s * 22.5f;
                if (s % 4 == 0)
                {
                    Projectile.ClearEnemyProjectilesInRadius(origin, 4.8f);
                    VfxManager.Instance?.SpawnShockwave(origin, 3.6f * area, s % 8 == 0 ? magenta : gold, 0.24f);
                    CameraRig?.Shake(0.10f, 0.12f);
                }
                for (int arm = 0; arm < 2; arm++)
                {
                    float rad = (baseAng + arm * 180f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    Projectile.SpawnPlayerProjectile(WeaponType.BobaGatling, origin + (Vector3)(dir * 0.62f), dir * 18.5f,
                        dmg, s % 3 == 0, 4, 0f, 6.5f, 0.40f * area, 1.45f, true, arm == 0 ? magenta : gold, null, 0.62f * area, 0, 15f);
                }
                Player.TriggerUltimatePose(1.16f, 0.88f, new Vector2(Mathf.Cos(baseAng * Mathf.Deg2Rad), Mathf.Sin(baseAng * Mathf.Deg2Rad)), 1.05f);
                if (s % 2 == 0) SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Minigun);
                yield return new WaitForSeconds(2.0f / 32f);
            }
            _ultimateRoutine = null;
        }

        private IEnumerator CastBarrettUltimateRoutine(string ultName)
        {
            Color crimson = new Color(1f, 0.20f, 0.26f), gold = new Color(1f, 0.88f, 0.22f);
            Player.GrantTempInvuln(0.55f);
            Vector2 dir = AimBarrettAtThreat(Player.transform.position);
            Player.TriggerUltimatePose(1.18f, 0.84f, -dir, 0.85f);
            Vector3 chargePos = Player.GetMuzzleWorldPos(dir);
            VfxManager.Instance?.SpawnShockwave(chargePos, 2.2f, crimson, 0.26f);
            VfxManager.Instance?.SpawnBurstSparks(chargePos, gold, 12, 5.8f, 0.26f);
            DamagePopup.Spawn(Player.transform.position + Vector3.up * 1.05f, ultName + "!", gold, true);

            yield return new WaitForSeconds(0.26f);
            if (!IsCombatActive()) { _ultimateRoutine = null; yield break; }

            dir = AimBarrettAtThreat(Player.transform.position);
            Vector3 muzzle = Player.GetMuzzleWorldPos(dir);
            const float beamLen = 18f, halfW = 1.3f;
            VfxManager.Instance?.SpawnRailgunBeam(muzzle, dir, beamLen, 2.2f, crimson, 0.46f);
            Player.TriggerUltimatePose(1.42f, 0.68f, dir, 1.8f);
            SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Barrett);
            SoundManager.Instance?.PlayExplosion();
            TriggerHitstop(0.11f, 0.28f, 0.36f);
            CameraRig?.Shake(0.45f, 0.36f);
            CameraRig?.PunchFov(-2.8f, 0.22f);

            float baseDmg = GetUltimateBaseAtk() * 6.5f * (Player.Stats?.CritMult ?? 1.75f);
            bool pyro = false;
            if (Spawner != null)
            {
                for (int i = Spawner.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = Spawner.ActiveEnemies[i];
                    if (e == null || e.IsDead || !IsInCorridor(muzzle, dir, beamLen, halfW, e.transform.position, e.HitRadius)) continue;
                    float dmg = ((e.IsBoss || e.IsElite) ? baseDmg * 1.4f : baseDmg) * (ConsumePyroIfBurning(e, gold, ref pyro) ? 1.35f : 1f);
                    VfxManager.Instance?.SpawnShockwave(e.transform.position, 2.0f, crimson, 0.26f);
                    e.TakeDamage2D(dmg, true, dir * 8.0f, 0f, 0.65f);
                }
            }
            if (pyro) NotifyElementalSynergy("爆裂追击");
            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel b = OilBarrel.ActiveBarrels[i];
                if (b != null && !b.IsDetonated && IsInCorridor(muzzle, dir, beamLen, halfW, b.transform.position, b.HitRadius)) b.Detonate(false);
            }
            _ultimateRoutine = null;
        }

        private Vector2 AimBarrettAtThreat(Vector3 origin)
        {
            Vector2 dir = Player != null && Player.LookDir.sqrMagnitude > 0.001f ? Player.LookDir.normalized : Vector2.right;
            if (Spawner != null)
            {
                EnemyBase best = Spawner.ActiveBoss != null && !Spawner.ActiveBoss.IsDead ? Spawner.ActiveBoss : null;
                float maxHp = -1f;
                for (int i = 0; best == null && i < Spawner.ActiveEnemies.Count; i++)
                {
                    EnemyBase e = Spawner.ActiveEnemies[i];
                    if (e != null && !e.IsDead && e.CurrentHp > maxHp) { maxHp = e.CurrentHp; best = e; }
                }
                if (best != null) { Vector2 d = (Vector2)best.transform.position - (Vector2)origin; if (d.sqrMagnitude > 0.001f) dir = d.normalized; }
            }
            Player.TurnLookToward(dir, 1f, 3600f);
            Player.SetAimState(true, dir, PrimaryWeaponType.Barrett);
            return dir;
        }

        private static bool IsInCorridor(Vector3 origin, Vector2 dir, float len, float halfW, Vector3 pos, float r)
        {
            Vector2 v = (Vector2)pos - (Vector2)origin;
            float along = Vector2.Dot(v, dir);
            return along >= -0.6f && along <= len + r && Mathf.Abs(v.x * (-dir.y) + v.y * dir.x) <= halfW + r;
        }

        internal void TriggerElectricBlast(Vector3 center, float radius, float dmg, float stunSec, float kbForce, bool hitBarrels)
        {
            Color cyan = new Color(0.18f, 0.96f, 1f);
            VfxManager.Instance?.SpawnShockwave(center, radius, cyan, 0.34f);
            VfxManager.Instance?.SpawnBurstSparks(center, new Color(0.35f, 0.98f, 1f), 12, 6.6f, 0.30f);
            SoundManager.Instance?.PlayShockwave();

            if (Spawner != null)
            {
                bool electro = false;
                for (int i = Spawner.ActiveEnemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = Spawner.ActiveEnemies[i];
                    if (e == null || e.IsDead) continue;
                    Vector2 d = (Vector2)e.transform.position - (Vector2)center;
                    float r = radius + e.HitRadius;
                    if (d.sqrMagnitude > r * r) continue;
                    bool wet = e.IsWet;
                    if (wet)
                    {
                        electro = true;
                        e.ConsumeWet();
                        VfxManager.Instance?.SpawnLightningArc(center, e.transform.position, cyan, 0.24f);
                        DamagePopup.Spawn(e.transform.position + Vector3.up, "超载电爆!", cyan, true);
                    }
                    e.TakeDamage2D(wet ? dmg * 1.85f : dmg, wet, (d.sqrMagnitude > 0.001f ? d.normalized : Vector2.right) * kbForce, 0f, stunSec);
                }
                if (electro) NotifyElementalSynergy("超载电爆");
            }
            if (hitBarrels) HitBarrelsInRadius(center, radius, dmg);
        }

        private static void HitBarrelsInRadius(Vector3 center, float radius, float dmg)
        {
            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel b = OilBarrel.ActiveBarrels[i];
                if (b != null && !b.IsDetonated && ((Vector2)b.transform.position - (Vector2)center).sqrMagnitude <= (radius + b.HitRadius) * (radius + b.HitRadius))
                    b.TakeHit(dmg);
            }
        }

        public void TriggerSupplyDrop(SupplyDropKind kind)
        {
            Vector3 p = Player != null ? Player.transform.position : Vector3.zero;
            int radarLv = Save?.GetTalentLevel(TalentType.Radar) ?? 0;
            if (radarLv > 0) { AddGold(radarLv * 6); if (kind != SupplyDropKind.LuckyBlindBox) AddExp(radarLv * 8); }

            switch (kind)
            {
                case SupplyDropKind.ScreenClearSpeaker:
                    Spawner?.ClearNormalEnemies(); CameraRig?.Shake(0.38f, 0.34f); SoundManager.Instance?.PlayExplosion();
                    VfxManager.Instance?.SpawnScreenClearWave(p); ShowToast("全场清屏音响！杂兵瞬间清空！"); break;
                case SupplyDropKind.RapidFireDrink:
                    RapidFireRemaining = 10f; SoundManager.Instance?.PlayLevelUp();
                    VfxManager.Instance?.SpawnShockwave(p, 2.8f, new Color(1f, 0.78f, 0.18f), 0.35f); ShowToast("双倍火力饮料！10秒狂暴射速！"); break;
                case SupplyDropKind.PancakeHeal:
                    Player?.HealPercent(0.30f); SoundManager.Instance?.PlayExpPickup();
                    VfxManager.Instance?.SpawnBurstSparks(p, new Color(0.30f, 1f, 0.55f), 10, 4.5f, 0.35f); ShowToast("煎饼果子回血！恢复 30% 生命！"); break;
                case SupplyDropKind.MagnetPulse:
                    GlobalMagnetRemaining = 3.8f; SoundManager.Instance?.PlayLevelUp();
                    VfxManager.Instance?.SpawnShockwave(p, 6.5f, new Color(0.18f, 0.92f, 1f), 0.42f); ShowToast("超级磁铁脉冲！全场经验金币自动吸附！"); break;
                case SupplyDropKind.LuckyBlindBox:
                    ShowToast("幸运盲盒开启！免费升级三选一！"); OpenLevelUpModal(true); break;
            }
        }

        private void OpenLevelUpModal(bool fromBlindBox)
        {
            if (State == GameState.LevelUp || State == GameState.Victory || State == GameState.Defeat) return;
            if (_hitstopRoutine != null) { StopCoroutine(_hitstopRoutine); _hitstopRoutine = null; }
            _stateBeforeLevelUp = State == GameState.BossWarning ? GameState.BossWarning : GameState.Playing;
            SoundManager.Instance?.PlayLevelUp();
            if (Player != null) VfxManager.Instance?.SpawnLevelUpNova(Player.transform.position);
            Time.timeScale = 0f;
            SetState(GameState.LevelUp);
            OnLevelUpRequested?.Invoke(Weapons != null ? Weapons.RollChoices(3) : new List<UpgradeChoice>(), fromBlindBox);
        }

        public void ApplyUpgradeChoice(UpgradeChoice choice, bool closeModal = true)
        {
            if (choice != null)
            {
                if (Weapons != null) Weapons.ApplyChoice(choice);
                else if (choice.Kind == UpgradeChoiceKind.HealAndGold) { Player?.HealPercent(0.25f); AddGold(25); }
                if (Player != null) { Player.Stats.Recalculate(Save); Player.SyncMaxHpBonus(); }
            }
            if (closeModal) { Time.timeScale = 1f; SetState(_stateBeforeLevelUp); }
        }

        public void ApplyAllPendingChoices(List<UpgradeChoice> choices)
        {
            if (choices != null) for (int i = 0; i < choices.Count; i++) ApplyUpgradeChoice(choices[i], false);
            TakeAllAdsRemaining = Mathf.Max(0, TakeAllAdsRemaining - 1);
            Time.timeScale = 1f;
            SetState(_stateBeforeLevelUp);
            Backend?.ReportAdReward("levelup_take_all", Backend.ActiveRunId);
            ShowToast("全都要生效！三项强化全部获得！");
        }

        public void RequestRefreshChoices(Action<List<UpgradeChoice>> onRefreshed)
        {
            InitializeServices();
            Ads.ShowRewardedAd("levelup_refresh", ok =>
            {
                if (!ok) return;
                Backend?.ReportAdReward("levelup_refresh", Backend.ActiveRunId);
                onRefreshed?.Invoke(Weapons != null ? Weapons.RollChoices(3) : new List<UpgradeChoice>());
                ShowToast("已刷新升级选项！");
            });
        }

        public void NotifyPlayerDied()
        {
            if (State == GameState.Defeat || State == GameState.Victory) return;
            InitializeServices();
            Save.firstRunTrialDone = true;
            Storage.Save(Save);
            BankUnbankedRunGold();
            CancelCoroutines();
            SoundManager.Instance?.PlayDefeat();
            Time.timeScale = 1f;
            if (!HasRevivedThisRun && AdsEnabled && Backend != null && Backend.IsLoggedIn && !string.IsNullOrEmpty(Backend.ActiveRunId))
                _defeatFinishPending = true;
            else SubmitRunFinish(false);
            SetState(GameState.Defeat);
        }

        public void TryAdRevive()
        {
            if (HasRevivedThisRun || State != GameState.Defeat || !AdsEnabled) return;
            InitializeServices();
            Ads.ShowRewardedAd("ad_revive", ok =>
            {
                if (!ok) return;
                _defeatFinishPending = false;
                HasRevivedThisRun = true;
                Backend?.ReportAdReward("ad_revive", Backend.ActiveRunId);
                Time.timeScale = 1f;
                Player?.ReviveFullHp();
                Spawner?.ClearNormalEnemies();
                CameraRig?.Shake(0.28f, 0.25f);
                SoundManager.Instance?.PlayLevelUp();
                if (Player != null) VfxManager.Instance?.SpawnScreenClearWave(Player.transform.position);
                SetState(GameState.Playing);
                ShowToast("广告复活成功！清场并满血回归！");
            });
        }

        public void TryAdDoubleGold(Action onSuccess)
        {
            if (HasDoubledGoldThisRun || !AdsEnabled) return;
            InitializeServices();
            Ads.ShowRewardedAd("ad_double_gold", ok =>
            {
                if (!ok) return;
                HasDoubledGoldThisRun = true;
                BankUnbankedRunGold();
                int bonus = Mathf.Max(0, RunGold);
                RunGold += bonus; Save.gold += bonus; _runGoldBanked += bonus;
                Storage.Save(Save);
                if (Backend != null && Backend.IsLoggedIn && !string.IsNullOrEmpty(Backend.ActiveRunId))
                {
                    if (_defeatFinishPending) { _defeatFinishPending = false; SubmitRunFinish(false, () => ReportDoubleGoldReward(onSuccess)); }
                    else ReportDoubleGoldReward(onSuccess);
                }
                ShowToast($"双倍金币生效！额外入账 +{bonus} 金币");
                onSuccess?.Invoke();
            });
        }

        private void ReportDoubleGoldReward(Action onSuccess)
        {
            string runId = !string.IsNullOrEmpty(Backend.LastFinishedRunId) ? Backend.LastFinishedRunId : Backend.ActiveRunId;
            Backend.ReportAdReward("ad_double_gold", runId, res =>
            { if (res != null && res.code == 0 && res.data?.save != null) { ApplyAuthoritativeSave(res.data.save); onSuccess?.Invoke(); } });
        }

        private void FlushPendingDefeatFinish() { if (_defeatFinishPending) { _defeatFinishPending = false; SubmitRunFinish(false); } }

        private void SubmitRunFinish(bool victory, Action onDone = null)
        {
            if (Backend == null || !Backend.IsLoggedIn || CurrentStage == null || string.IsNullOrEmpty(Backend.ActiveRunId)) { onDone?.Invoke(); return; }
            Backend.FinishRun(CurrentStage.stageIndex, victory, ElapsedTime, KillCount, RunCollectedGold, HasRevivedThisRun,
                res => { if (res != null) ApplyIfOk(res.code, res.data?.save); onDone?.Invoke(); }, CurrentWaveNumber);
        }

        private bool TrySpendGold(int cost)
        {
            if (Save.gold < cost) { ShowToast($"金币不足！需要 {cost} 金币"); return false; }
            Save.gold -= cost;
            return true;
        }

        private bool CommitShopChange(string toast, bool switchSfx = true)
        {
            Storage.Save(Save);
            if (switchSfx) SoundManager.Instance?.PlayWeaponSwitch();
            OnSaveUpdated?.Invoke();
            ShowToast(toast);
            return true;
        }

        public bool TryUpgradeTalent(TalentType talent)
        {
            InitializeServices();
            int curLv = Save.GetTalentLevel(talent);
            if (curLv >= Save.GetTalentMaxLevel(talent)) { ShowToast($"{Save.GetTalentName(talent)} 已达满级！"); return false; }
            if (!TrySpendGold(Save.GetTalentUpgradeCost(talent))) return false;
            Save.SetTalentLevel(talent, curLv + 1);
            Storage.Save(Save);
            Player?.Stats.Recalculate(Save);
            Backend?.UpgradeTalent((int)talent, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
            ShowToast($"{Save.GetTalentName(talent)} 升级至 Lv.{curLv + 1}！");
            return true;
        }

        public bool TryBuyPrimaryWeapon(int weaponId)
        {
            InitializeServices();
            if (weaponId < 0 || weaponId >= SaveData.PrimaryWeaponCount) return false;
            if (Save.OwnsWeapon(weaponId)) { ShowToast($"已拥有【{SaveData.GetPrimaryWeaponName(weaponId)}】"); return false; }
            if (!TrySpendGold(SaveData.GetPrimaryWeaponPrice(weaponId))) return false;
            Save.AddOwnedWeapon(weaponId);
            Save.equippedWeapon = weaponId;
            Player?.SetEquippedWeaponVisual(ActivePrimaryWeapon = (PrimaryWeaponType)weaponId);
            Backend?.BuyWeapon(weaponId, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
            return CommitShopChange($"购买成功并已装备【{SaveData.GetPrimaryWeaponName(weaponId)}】！");
        }

        public bool SelectPrimaryWeapon(int weaponId) => TryEquipPrimaryWeapon(weaponId);

        public bool TryEquipPrimaryWeapon(int weaponId)
        {
            InitializeServices();
            if (weaponId < 0 || weaponId >= SaveData.PrimaryWeaponCount || !Save.OwnsWeapon(weaponId)) { ShowToast("尚未解锁该主武器！"); return false; }
            Save.equippedWeapon = weaponId;
            Player?.SetEquippedWeaponVisual(ActivePrimaryWeapon = (PrimaryWeaponType)weaponId);
            Backend?.EquipWeapon(weaponId, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
            return CommitShopChange($"已装备主武器【{SaveData.GetPrimaryWeaponName(weaponId)}】");
        }

        public bool TryBuyTacticalSkill(int skillId)
        {
            InitializeServices();
            if (skillId < 0 || skillId >= SaveData.TacticalSkillCount) return false;
            if (Save.OwnsSkill(skillId)) { ShowToast($"已拥有技能【{SaveData.GetTacticalSkillName(skillId)}】"); return false; }
            if (!TrySpendGold(SaveData.GetTacticalSkillPrice(skillId))) return false;
            Save.AddOwnedSkill(skillId);
            Save.equippedSkill = skillId;
            Backend?.BuySkill(skillId, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
            return CommitShopChange($"解锁并装备技能【{SaveData.GetTacticalSkillName(skillId)}】！");
        }

        public bool SelectTacticalSkill(int skillId)
        {
            InitializeServices();
            if (skillId < 0 || skillId >= SaveData.TacticalSkillCount || !Save.OwnsSkill(skillId)) { ShowToast("尚未解锁该局外技能！"); return false; }
            Save.equippedSkill = skillId;
            Backend?.EquipSkill(skillId, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
            return CommitShopChange($"已装备技能【{SaveData.GetTacticalSkillName(skillId)}】");
        }

        public bool TryUpgradeTacticalSkill(int skillId)
        {
            InitializeServices();
            if (skillId < 0 || skillId >= SaveData.TacticalSkillCount) return false;
            if (!Save.OwnsSkill(skillId)) { ShowToast("请先解锁该局外技能！"); return false; }
            int curLv = Save.GetTacticalSkillLevel(skillId);
            if (curLv >= SaveData.TacticalSkillMaxLevel) { ShowToast($"【{SaveData.GetTacticalSkillName(skillId)}】已达满级！"); return false; }
            if (!TrySpendGold(Save.GetTacticalSkillUpgradeCost(skillId))) return false;
            Save.SetTacticalSkillLevel(skillId, curLv + 1);
            SoundManager.Instance?.PlayLevelUp();
            Backend?.UpgradeSkill(skillId, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
            return CommitShopChange($"【{SaveData.GetTacticalSkillName(skillId)}】升级至 Lv.{curLv + 1}！", false);
        }

        public bool TryUseTacticalSkill()
        {
            if (Time.timeScale <= 0f || !IsCombatActive() || !IsTacticalSkillReady) return false;
            InitializeServices();
            TacticalSkillType skill = ActiveTacticalSkill;
            int lv = Mathf.Max(1, Save.GetTacticalSkillLevel((int)skill));
            int atkLv = Save.GetTalentLevel(TalentType.Attack), hpLv = Save.GetTalentLevel(TalentType.MaxHp);
            int magLv = Save.GetTalentLevel(TalentType.Magnet), radLv = Save.GetTalentLevel(TalentType.Radar), mineLv = Save.GetTalentLevel(TalentType.DashMine);
            Vector3 p = Player.transform.position;
            float dmgMult = Player.Stats?.DamageMult ?? 1f;

            switch (skill)
            {
                case TacticalSkillType.Medkit:
                    float healPct = (0.35f + (lv - 1) * 0.08f) * (1f + hpLv * 0.08f);
                    Player.HealPercent(healPct);
                    if (lv >= 3) Player.GrantTempInvuln(2.0f);
                    VfxManager.Instance?.SpawnShockwave(p, 3.0f + (lv - 1) * 0.25f, new Color(0.24f, 0.98f, 0.52f), 0.36f);
                    VfxManager.Instance?.SpawnBurstSparks(p, new Color(0.32f, 1f, 0.58f), 12, 5.2f, 0.34f);
                    ShowToast($"【急救医疗包 Lv.{lv}】恢复 {Mathf.RoundToInt(healPct * 100f)}% 生命" + (lv >= 3 ? " + 2秒护盾！" : "！"));
                    break;

                case TacticalSkillType.EmpBlast:
                    float empR = (5.2f + (lv - 1) * 0.5f) * (1f + magLv * 0.08f), stun = 2.2f + (lv - 1) * 0.5f;
                    int cleared = Projectile.ClearEnemyProjectilesInRadius(p, empR + 1.3f);
                    float empDmg = 42f * dmgMult * (1f + (lv - 1) * 0.28f) * (1f + magLv * 0.08f) * (1f + Mathf.Max(0, CurrentWaveNumber - 1) * 0.06f);
                    VfxManager.Instance?.SpawnShockwave(p, empR * 0.72f, new Color(1f, 0.88f, 0.22f), 0.30f);
                    CameraRig?.Shake(0.24f, 0.22f);
                    TriggerElectricBlast(p, empR, empDmg, stun, 4.8f, false);
                    ShowToast(cleared > 0 ? $"【电磁震撼弹 Lv.{lv}】清弹 {cleared} 发并震晕 {stun:0.0}秒！" : $"【电磁震撼弹 Lv.{lv}】震晕周围敌群 {stun:0.0}秒！");
                    break;

                case TacticalSkillType.Adrenaline:
                    float aDur = (7.0f + (lv - 1) * 1.2f) * (1f + hpLv * 0.06f);
                    AdrenalineRateMult = 1f + 0.45f * (1f + (lv - 1) * 0.15f + atkLv * 0.04f);
                    AdrenalineCritBonus = 0.20f + (lv - 1) * 0.04f + atkLv * 0.015f;
                    AdrenalineRemaining = Mathf.Max(AdrenalineRemaining, aDur);
                    VfxManager.Instance?.SpawnShockwave(p, 3.4f, new Color(1f, 0.56f, 0.14f), 0.36f);
                    VfxManager.Instance?.SpawnBurstSparks(p, new Color(1f, 0.86f, 0.22f), 14, 6.6f, 0.36f);
                    CameraRig?.PunchFov(-1.6f, 0.15f);
                    ShowToast($"【狂暴肾上腺素 Lv.{lv}】{aDur:0.0}秒破盾爆发！射速+{Mathf.RoundToInt((AdrenalineRateMult - 1f) * 100f)}%！");
                    break;

                case TacticalSkillType.RiotShield:
                    float sDur = (4.5f + (lv - 1) * 0.8f) * (1f + hpLv * 0.06f);
                    float refDmg = 22f * dmgMult * (1f + (lv - 1) * 0.30f) * (1f + mineLv * 0.14f);
                    RiotShieldRemaining = Mathf.Max(RiotShieldRemaining, sDur);
                    _riotShieldExplodeOnEnd = lv >= 3;
                    _riotShieldEndBlastDmg = refDmg * 1.85f;
                    VfxManager.Instance?.SpawnShockwave(p, 3.8f, new Color(0.22f, 0.94f, 1f), 0.36f);
                    VfxManager.Instance?.SpawnBurstSparks(p, new Color(0.42f, 0.96f, 1f), 12, 6.0f, 0.32f);
                    if (Spawner != null)
                        for (int i = Spawner.ActiveEnemies.Count - 1; i >= 0; i--)
                        {
                            EnemyBase e = Spawner.ActiveEnemies[i];
                            if (e == null || e.IsDead) continue;
                            Vector2 d = (Vector2)e.transform.position - (Vector2)p;
                            if (d.sqrMagnitude <= 4.4f * 4.4f)
                                e.TakeDamage2D(refDmg, lv >= 3, (d.sqrMagnitude > 0.001f ? d.normalized : Vector2.right) * (7.2f + (lv - 1) * 0.5f), 0f, 0.45f);
                        }
                    ShowToast(lv >= 3 ? $"【防爆力场盾 Lv.{lv}】{sDur:0.0}秒无敌反伤(结束引爆)！" : $"【防爆力场盾 Lv.{lv}】展开 {sDur:0.0}秒无敌力场！");
                    break;
            }

            TacticalSkillCooldownDuration = TacticalSkillCooldownRemaining =
                SaveData.GetTacticalSkillCooldownAtLevel((int)skill, lv) * Mathf.Max(0.65f, 1f - radLv * 0.06f);
            SoundManager.Instance?.PlayTacticalSkill(skill);
            WeChatBridge.VibrateShort("light");
            return true;
        }

        public void TryAdWeaponTrial(int weaponId, Action onReady = null)
        {
            InitializeServices();
            if (weaponId < 0 || weaponId >= SaveData.PrimaryWeaponCount) return;
            if (!AdsEnabled) { ShowToast("广告服务暂不可用"); return; }
            Ads.ShowRewardedAd("weapon_trial", ok =>
            {
                if (!ok) return;
                PendingAdTrialWeapon = (PrimaryWeaponType)weaponId;
                Backend?.ReportAdReward("weapon_trial", Backend.ActiveRunId);
                OnSaveUpdated?.Invoke();
                ShowToast($"武器试用就绪！本局开局携带【{SaveData.GetPrimaryWeaponName(weaponId)}】！");
                onReady?.Invoke();
            });
        }

        public void TryAdResetTalents(Action onDone = null)
        {
            InitializeServices();
            if (Save.GetTotalTalentGoldSpent() <= 0) { ShowToast("当前暂无已升级强化可重置"); return; }
            if (!AdsEnabled) { ShowToast("广告服务暂不可用"); return; }
            Ads.ShowRewardedAd("talent_reset", ok =>
            {
                if (!ok) return;
                int refund = Save.ResetAllTalentsAndRefund();
                Storage.Save(Save);
                Player?.Stats.Recalculate(Save);
                Backend?.ReportAdReward("talent_reset", Backend.ActiveRunId, res => { if (res != null) ApplyIfOk(res.code, res.data?.save); });
                OnSaveUpdated?.Invoke();
                ShowToast($"局外强化已重置！100% 返还 +{refund} 金币！");
                onDone?.Invoke();
            });
        }

        private void GmMutate(Action edit, Func<string> toast)
        {
            InitializeServices();
            _gmSandboxActive = true;
            edit();
            Storage.Save(Save);
            OnSaveUpdated?.Invoke();
            ShowToast(toast());
        }

        public void GmUnlockAllSkills() =>
            GmMutate(() => { for (int i = 0; i < SaveData.TacticalSkillCount; i++) Save.AddOwnedSkill(i); }, () => "GM: 已解锁全部 4 个局外技能！");

        public void GmUnlockAllStages() => GmMutate(() => Save.unlockedStage = SaveData.MaxStageCount, () => "GM: 已解锁全部 5 关！");
        public void GmAddGold(int amount) => GmMutate(() => Save.gold = Mathf.Max(0, Save.gold + amount), () => $"GM: 金币 +{amount}（当前 {Save.gold}）");

        public void GmSwitchPrimaryWeapon(int weaponId)
        {
            int clamped = Mathf.Clamp(weaponId, 0, SaveData.PrimaryWeaponCount - 1);
            GmMutate(() =>
            {
                Save.AddOwnedWeapon(clamped);
                Save.equippedWeapon = clamped;
                Save.firstRunTrialDone = true;
                PendingAdTrialWeapon = null;
                Player?.SetEquippedWeaponVisual(ActivePrimaryWeapon = (PrimaryWeaponType)clamped);
                SoundManager.Instance?.PlayWeaponSwitch();
            }, () => $"GM: 主武器切换为【{SaveData.GetPrimaryWeaponName(clamped)}】");
        }

        public void GmSummonBossNow()
        {
            if (State == GameState.Playing && Spawner != null) { Spawner.ForceSpawnBossNow(); ShowToast("GM: 已立即召唤本关首领！"); }
            else ShowToast("GM: 仅可在战斗进行中召唤首领！");
        }

        public void GmToggleGodMode() { GmGodMode = !GmGodMode; ShowToast(GmGodMode ? "GM: 无敌模式已开启！" : "GM: 无敌模式已关闭"); }

        public void NotifyBossDefeated()
        {
            if (State == GameState.Victory) return;
            InitializeServices();
            Save.firstRunTrialDone = true;
            if (CurrentStage != null && CurrentStage.clearGoldReward > 0)
                RunGold += Mathf.Max(1, Mathf.RoundToInt(CurrentStage.clearGoldReward * (1f + Save.GetTalentLevel(TalentType.GoldGain) * 0.10f)));
            BankUnbankedRunGold();
            if (CurrentStage != null && Catalog != null && Save.unlockedStage <= CurrentStage.stageIndex)
                Save.unlockedStage = Mathf.Min(Mathf.Max(1, Catalog.stages.Count), CurrentStage.stageIndex + 1);
            Storage.Save(Save);
            SubmitRunFinish(true);
            CancelCoroutines();
            SoundManager.Instance?.PlayVictory();
            WeChatBridge.VibrateShort("heavy");
            if (Player != null) VfxManager.Instance?.SpawnLevelUpNova(Player.transform.position);
            Time.timeScale = 1f;
            SetState(GameState.Victory);
            ShowToast($"通关成功！击败「{CurrentStage?.bossEnemy?.displayName ?? "首领"}」");
        }

        private void BankUnbankedRunGold()
        {
            InitializeServices();
            int delta = RunGold - _runGoldBanked;
            if (delta <= 0) return;
            Save.gold += delta;
            _runGoldBanked += delta;
            Storage.Save(Save);
        }

        private void SetState(GameState next)
        {
            State = next;
            if (SoundManager.Instance != null)
            {
                if (next == GameState.MainMenu) SoundManager.Instance.PlayBgm("bgm_menu", 0.30f);
                else if (next == GameState.BossWarning) SoundManager.Instance.PlayBgm("bgm_boss", 0.36f);
                else if (next == GameState.Playing)
                {
                    bool inBoss = _bossWarningTriggered || (Spawner?.ActiveBoss != null && !Spawner.ActiveBoss.IsDead);
                    SoundManager.Instance.PlayBgm(inBoss ? "bgm_boss" : "bgm_battle", inBoss ? 0.36f : 0.32f);
                }
            }
            OnStateChanged?.Invoke(State);
        }

        public static GameCatalog BuildDefaultUrbanCatalog()
        {
            var catalog = ScriptableObject.CreateInstance<GameCatalog>();
            catalog.name = "GameCatalog";

            catalog.weapons.AddRange(new[]
            {
                CreateWeapon("boba_gatling", "珍珠奶茶加特林", "360度自动瞄准最近目标高频连射珍珠弹，可叠加散射与穿透",
                    WeaponType.BobaGatling, true, 5, 0.36f, 18f, 6f, 0.05f, 16f, 1, 1, 0f, 1.8f, 13f,
                    "全糖暴走机枪", "珍珠弹幕翻倍并贯穿全场，附带高额暴击冲击波", PassiveType.IcedAmericano,
                    new Color(1f, 0.84f, 0.24f), new Color(1f, 0.28f, 0.62f), 0.42f),
                CreateWeapon("soda_grenade", "碳酸汽水手雷", "360度抛投高压汽水罐，引爆范围冲击波并减速敌人",
                    WeaponType.SodaGrenade, false, 5, 1.90f, 34f, 11f, 0.06f, 10.5f, 1, 1, 2.5f, 2.5f, 11f,
                    "超冰可乐炸弹", "巨幅霓虹爆炸并分裂3枚冰爽子雷，全场减速", PassiveType.MegaPowerBank,
                    new Color(0.22f, 0.86f, 1f), new Color(0.18f, 0.46f, 1f), 0.52f),
                CreateWeapon("neon_skateboard", "暴走霓虹滑板", "向周围发射旋转霓虹滑板贯穿怪群并回旋返程",
                    WeaponType.NeonSkateboard, false, 5, 2.15f, 28f, 9f, 0.06f, 12.0f, 1, 8, 0.7f, 2.8f, 11.5f,
                    "烈焰回旋滑板", "超高速360度双程贯穿并在沿途留下霓虹烈焰环", PassiveType.LuckyKoi,
                    new Color(1f, 0.28f, 0.74f), new Color(1f, 0.48f, 0.14f), 0.66f),
                CreateWeapon("powerbank_bolt", "共享充电宝落雷", "从天劈下高压霓虹闪电链，自动跳跃附近目标并短暂眩晕",
                    WeaponType.PowerBankBolt, false, 5, 1.75f, 36f, 12f, 0.06f, 22f, 1, 3, 1.6f, 1.2f, 13f,
                    "超级快充天雷", "多道高压雷电连锁轰击，高额麻痹与爆发伤害", PassiveType.ShockproofCase,
                    new Color(0.28f, 1f, 0.76f), new Color(0.96f, 1f, 0.24f), 0.54f)
            });

            var trashCan = CreateEnemy("trash_can", "暴走垃圾桶", EnemyArchetype.Chaser, BossPatternType.None, false,
                30f, 2.3f, 9f, 0.52f, 0f, 10, 2, 5.0f, 2.4f, 6.0f, 0.7f, 2.5f,
                PlaceholderShape.TrashCan, new Color(0.26f, 0.82f, 0.48f), new Color(0.96f, 0.98f, 1f), new Vector2(0.95f, 0.95f));
            var scooter = CreateEnemy("runaway_scooter", "失控平衡车", EnemyArchetype.Runner, BossPatternType.None, false,
                22f, 4.0f, 10f, 0.48f, 0f, 12, 2, 5.0f, 2.2f, 6.0f, 0.6f, 2.8f,
                PlaceholderShape.Scooter, new Color(0.20f, 0.84f, 1f), new Color(1f, 0.88f, 0.20f), new Vector2(0.90f, 0.90f));
            var deliveryBike = CreateEnemy("delivery_bike", "横冲外卖电动车", EnemyArchetype.Charger, BossPatternType.None, false,
                44f, 2.7f, 15f, 0.58f, 0.2f, 18, 4, 7.2f, 3.0f, 6.5f, 0.75f, 3.2f,
                PlaceholderShape.DeliveryBike, new Color(1f, 0.78f, 0.14f), new Color(1f, 0.34f, 0.18f), new Vector2(1.12f, 1.00f));
            var sodaCan = CreateEnemy("soda_can_shooter", "易拉罐弹幕怪", EnemyArchetype.Shooter, BossPatternType.None, false,
                34f, 2.1f, 10f, 0.50f, 0.1f, 15, 3, 7.4f, 1.85f, 6.2f, 0.7f, 2.5f,
                PlaceholderShape.TrashCan, new Color(0.98f, 0.24f, 0.34f), new Color(1f, 0.96f, 0.88f), new Vector2(0.88f, 0.92f));
            var adDrone = CreateEnemy("ad_drone", "失控广告无人机", EnemyArchetype.Shooter, BossPatternType.None, true,
                38f, 2.5f, 11f, 0.52f, 0.15f, 18, 4, 8.0f, 1.75f, 6.6f, 0.7f, 2.5f,
                PlaceholderShape.Drone, new Color(0.68f, 0.32f, 1f), new Color(0.20f, 0.98f, 1f), new Vector2(1.02f, 0.90f));
            var shieldBot = CreateEnemy("shield_bot", "防暴盾牌机器保安", EnemyArchetype.Tank, BossPatternType.None, false,
                110f, 1.65f, 16f, 0.68f, 0.75f, 28, 6, 5.5f, 2.6f, 6.0f, 0.8f, 2.4f,
                PlaceholderShape.ShieldBot, new Color(0.24f, 0.38f, 0.68f), new Color(1f, 0.74f, 0.18f), new Vector2(1.22f, 1.22f));
            var plushMinion = CreateEnemy("plush_minion", "暴走抓机玩偶", EnemyArchetype.Runner, BossPatternType.None, false,
                18f, 3.6f, 8f, 0.40f, 0f, 6, 1, 4.5f, 2.4f, 5.5f, 0.6f, 2.5f,
                PlaceholderShape.Circle, new Color(1f, 0.44f, 0.78f), new Color(1f, 0.94f, 0.82f), new Vector2(0.74f, 0.74f));
            var bossClaw = CreateEnemy("boss_claw_machine", "巨型抓娃娃机霸王", EnemyArchetype.Tank, BossPatternType.ClawMachine, false,
                950f, 1.75f, 22f, 1.25f, 0.95f, 120, 50, 9.0f, 2.8f, 6.5f, 0.95f, 2.8f,
                PlaceholderShape.BossBox, new Color(1f, 0.38f, 0.68f), new Color(1f, 0.86f, 0.22f), new Vector2(2.3f, 2.4f));
            var bossBus = CreateEnemy("boss_sightseeing_bus", "暴走双层观光巴士", EnemyArchetype.Charger, BossPatternType.SightseeingBus, false,
                1450f, 2.0f, 26f, 1.40f, 0.95f, 160, 70, 10.0f, 2.6f, 7.2f, 1.0f, 3.6f,
                PlaceholderShape.BossBox, new Color(0.96f, 0.22f, 0.24f), new Color(1f, 0.84f, 0.20f), new Vector2(2.7f, 2.2f));
            var bossDj = CreateEnemy("boss_neon_dj_mech", "巨型DJ音箱机甲", EnemyArchetype.Shooter, BossPatternType.NeonDjMech, false,
                2050f, 1.85f, 30f, 1.45f, 0.95f, 220, 100, 10.5f, 2.4f, 7.4f, 0.9f, 3.2f,
                PlaceholderShape.BossBox, new Color(0.50f, 0.18f, 0.98f), new Color(0.18f, 0.98f, 1f), new Vector2(2.5f, 2.6f));
            catalog.enemies.AddRange(new[] { trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot, plushMinion, bossClaw, bossBus, bossDj });

            var stageDefs = new (int idx, string name, string sub, float dur, float elite, float sup, int gold, float baseHp,
                Color sky, Color line, Color acc, Color road, EnemyConfig boss, EnemyConfig minion)[]
            {
                (1, "深夜便利店夜市街", "暖黄路灯与15波递进失控怪潮", 150f, 70f, 30f, 110, 1.00f,
                    new Color(0.08f, 0.11f, 0.22f), new Color(0.18f, 0.22f, 0.38f), new Color(1f, 0.72f, 0.20f), new Color(0.17f, 0.19f, 0.26f), bossClaw, plushMinion),
                (2, "早高峰CBD商业广场", "玻璃幕墙与15波早高峰四向车流", 160f, 75f, 32f, 170, 1.30f,
                    new Color(0.16f, 0.32f, 0.54f), new Color(0.24f, 0.42f, 0.66f), new Color(0.18f, 0.92f, 1f), new Color(0.22f, 0.26f, 0.34f), bossBus, scooter),
                (3, "霓虹天台电音节", "赛博紫霓虹与15波音浪终局广场", 170f, 80f, 30f, 240, 1.70f,
                    new Color(0.11f, 0.05f, 0.24f), new Color(0.26f, 0.11f, 0.48f), new Color(1f, 0.22f, 0.78f), new Color(0.15f, 0.12f, 0.25f), bossDj, adDrone),
                (4, "狂沙荒野加油站", "炽烈沙暴、连环油桶与15波弹幕阵地", 185f, 85f, 28f, 330, 2.20f,
                    new Color(0.34f, 0.17f, 0.09f), new Color(0.56f, 0.28f, 0.13f), new Color(0.16f, 0.90f, 0.86f), new Color(0.32f, 0.22f, 0.16f), bossBus, deliveryBike),
                (5, "废土高速路障", "绯红落日废土与15波极限高压围剿", 200f, 92f, 26f, 450, 2.85f,
                    new Color(0.28f, 0.07f, 0.11f), new Color(0.48f, 0.14f, 0.16f), new Color(1f, 0.76f, 0.18f), new Color(0.22f, 0.15f, 0.16f), bossDj, adDrone)
            };

            foreach (var d in stageDefs)
            {
                var st = ScriptableObject.CreateInstance<StageConfig>();
                st.name = $"Stage_{d.idx}"; st.stageIndex = d.idx; st.stageName = d.name; st.subtitle = d.sub;
                st.durationSeconds = d.dur; st.eliteSpawnTime = d.elite; st.supplyDropInterval = d.sup; st.clearGoldReward = d.gold;
                st.skyTopColor = d.sky; st.skylineColor = d.line; st.shopAccentColor = d.acc; st.roadColor = d.road;
                st.midEliteEnemy = shieldBot; st.bossEnemy = d.boss; st.bossMinionEnemy = d.minion;
                st.waves = Build15ProgressiveWaves(d.idx, d.baseHp, trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot);
                catalog.stages.Add(st);
            }

            BindResourcesArtToCatalog(catalog);
            return catalog;
        }

        private static List<WaveConfig> Build15ProgressiveWaves(
            int stageIdx, float stageBaseHp, EnemyConfig trashCan, EnemyConfig scooter,
            EnemyConfig deliveryBike, EnemyConfig sodaCan, EnemyConfig adDrone, EnemyConfig shieldBot)
        {
            float[] hpRamp = { 1.00f, 1.12f, 1.26f, 1.42f, 1.60f, 1.80f, 2.02f, 2.28f, 2.56f, 2.88f, 3.22f, 3.60f, 4.02f, 4.48f, 5.00f };
            int[] baseCounts = { 8, 10, 11, 13, 14, 16, 17, 19, 20, 22, 24, 25, 27, 29, 32 };
            string[] titles = { "街头先遣", "路口骚动", "滑板突袭", "弹幕初现", "精英压境", "车流失控", "空中警戒", "铁盾推进", "四面合围", "狂暴精英", "重甲洪流", "密集火力", "高压围剿", "终局前哨", "极限狂潮" };

            var waves = new List<WaveConfig>(15);
            float ranged = stageIdx >= 3 ? 0.6f : 0f, heavy = stageIdx >= 4 ? 0.5f : 0f;
            for (int w = 0; w < 15; w++)
            {
                float p = w / 14f;
                var entries = new List<WaveEntry>();
                void Add(EnemyConfig e, float wt) => entries.Add(new WaveEntry { enemy = e, weight = wt });
                if (w < 3) { Add(trashCan, 2.4f); Add(scooter, 1.5f); Add(sodaCan, 1.4f + ranged); if (w >= 2 || stageIdx >= 2) Add(adDrone, 1.2f + ranged); }
                else if (w < 7) { Add(trashCan, 1.5f); Add(scooter, 1.7f); Add(sodaCan, 2.0f + ranged); Add(adDrone, 1.8f + ranged); Add(deliveryBike, 1.3f + heavy); if (w >= 5) Add(shieldBot, 0.7f + heavy); }
                else if (w < 11) { Add(scooter, 1.7f); Add(sodaCan, 2.3f + ranged); Add(adDrone, 2.3f + ranged); Add(deliveryBike, 1.9f + heavy); Add(shieldBot, 1.3f + heavy); }
                else { Add(scooter, 1.6f); Add(sodaCan, 2.5f + ranged); Add(adDrone, 2.8f + ranged); Add(deliveryBike, 2.4f + heavy); Add(shieldBot, 2.0f + heavy); }

                waves.Add(new WaveConfig
                {
                    waveName = titles[w], startTime = w * 12f, endTime = (w + 1) * 12f,
                    spawnInterval = Mathf.Lerp(0.68f, 0.28f, p), spawnCountPerTick = w < 5 ? 2 : (w < 11 ? 3 : 4),
                    totalEnemyCount = baseCounts[w] + (stageIdx - 1) * 2, leftAmbushChance = Mathf.Lerp(0.20f, 0.50f, p),
                    hpMultiplier = stageBaseHp * hpRamp[w], entries = entries
                });
            }
            return waves;
        }

        private static WeaponConfig CreateWeapon(
            string id, string name, string desc, WeaponType type, bool isMain, int maxLv, float cd, float dmg, float dmgPerLv, float cdRed,
            float speed, int count, int pierce, float splash, float kb, float range, string evoName, string evoDesc, PassiveType reqPassive,
            Color col, Color evoCol, float scale)
        {
            var c = ScriptableObject.CreateInstance<WeaponConfig>();
            c.name = c.id = id; c.displayName = name; c.description = desc; c.weaponType = type; c.isMainWeapon = isMain; c.maxLevel = maxLv;
            c.baseCooldown = cd; c.baseDamage = dmg; c.damagePerLevel = dmgPerLv; c.cooldownReductionPerLevel = cdRed; c.projectileSpeed = speed;
            c.baseProjectileCount = count; c.basePierce = pierce; c.splashRadius = splash; c.knockback = kb; c.range = range;
            c.evolvedName = evoName; c.evolvedDescription = evoDesc; c.requiredPassive = reqPassive;
            c.projectileColor = col; c.evolvedColor = evoCol; c.projectileScale = scale;
            return c;
        }

        private static EnemyConfig CreateEnemy(
            string id, string name, EnemyArchetype arch, BossPatternType boss, bool fly, float hp, float spd, float dmg, float hitR,
            float kbRes, int exp, int gold, float atkR, float atkCd, float pSpd, float chgTel, float chgMult,
            PlaceholderShape shape, Color body, Color acc, Vector2 scale)
        {
            var c = ScriptableObject.CreateInstance<EnemyConfig>();
            c.name = c.id = id; c.displayName = name; c.archetype = arch; c.bossPattern = boss; c.isFlying = fly; c.maxHp = hp; c.moveSpeed = spd;
            c.contactDamage = dmg; c.hitRadius = hitR; c.knockbackResistance = kbRes; c.expValue = exp; c.goldValue = gold; c.attackRange = atkR;
            c.attackCooldown = atkCd; c.projectileSpeed = pSpd; c.chargeTelegraphSeconds = chgTel; c.chargeSpeedMultiplier = chgMult;
            c.shape = shape; c.bodyColor = body; c.accentColor = acc; c.visualScale = scale;
            return c;
        }
    }
}
