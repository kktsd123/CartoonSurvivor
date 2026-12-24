using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class GameManager : MonoBehaviour
    {
        public const float ArenaMinX = -9.2f;
        public const float ArenaMaxX = 9.2f;
        public const float ArenaMinY = -4.6f;
        public const float ArenaMaxY = 4.4f;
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
        public TacticalSkillType ActiveTacticalSkill => (TacticalSkillType)(Save != null ? Save.equippedSkill : 0);
        public float TacticalSkillCooldownRemaining { get; private set; }
        public float TacticalSkillCooldownDuration { get; private set; }
        public float TacticalSkillCooldownNormalized => TacticalSkillCooldownDuration > 0.01f
            ? Mathf.Clamp01(TacticalSkillCooldownRemaining / TacticalSkillCooldownDuration)
            : 0f;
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
        private bool _defeatFinishPending;
        private bool _bossWarningTriggered;
        private float _bossWarningTimer;
        private GameState _stateBeforeLevelUp = GameState.Playing;
        private Coroutine _hitstopRoutine;
        private Coroutine _ultimateRoutine;
        private float _lastHitstopTime = -10f;
        private bool _gmSandboxActive;
        private bool _riotShieldExplodeOnEnd;
        private float _riotShieldEndBlastDmg;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            InitializeServices();
            EnsureCatalog();
        }

        private void Start()
        {
            if (State == GameState.MainMenu)
            {
                SoundManager.Instance?.PlayBgm("bgm_menu", 0.30f);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void InitializeServices()
        {
            if (Ads == null) Ads = new MockAdService();
            if (Storage == null) Storage = new JsonFileSaveStorage();
            if (Save == null) Save = Storage.Load();
            Save.EnsureValid();
            if (State == GameState.MainMenu && !PendingAdTrialWeapon.HasValue)
            {
                ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
            }
            if (Backend == null)
            {
                Backend = GetComponent<BackendClient>();
                if (Backend == null)
                {
                    Backend = gameObject.AddComponent<BackendClient>();
                }
                Backend.Bootstrap(Save, ApplyAuthoritativeSave, () => OnSaveUpdated?.Invoke());
            }
        }

        private void ApplyAuthoritativeSave(SaveDataDto dto)
        {
            if (_gmSandboxActive || dto == null || Save == null) return;
            BackendClient.ApplyDtoToSave(dto, Save);
            Storage?.Save(Save);
            if (State == GameState.MainMenu && !PendingAdTrialWeapon.HasValue)
            {
                ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
            }
            if (Player != null)
            {
                Player.Stats.Recalculate(Save);
            }
            OnSaveUpdated?.Invoke();
        }

        public void EnsureCatalog()
        {
            InitializeServices();
            bool needsRebuild = Catalog == null || Catalog.stages == null || Catalog.stages.Count < SaveData.MaxStageCount;
            if (!needsRebuild)
            {
                for (int i = 0; i < Catalog.stages.Count; i++)
                {
                    StageConfig st = Catalog.stages[i];
                    if (st == null || st.waves == null || st.waves.Count < 15 || (i == 0 && st.clearGoldReward != 110))
                    {
                        needsRebuild = true;
                        break;
                    }
                }
            }
            if (needsRebuild)
            {
                Catalog = BuildDefaultUrbanCatalog();
            }
            else
            {
                BindResourcesArtToCatalog(Catalog);
            }
        }

        private static void BindResourcesArtToCatalog(GameCatalog catalog)
        {
            if (catalog == null) return;

            if (catalog.enemies != null)
            {
                for (int i = 0; i < catalog.enemies.Count; i++)
                {
                    EnemyConfig e = catalog.enemies[i];
                    if (e == null || e.customSprite != null) continue;
                    string path = GetEnemyArtResourcePath(e.id);
                    if (!string.IsNullOrEmpty(path))
                    {
                        e.customSprite = Resources.Load<Sprite>(path);
                    }
                }
            }

            if (catalog.weapons != null)
            {
                for (int i = 0; i < catalog.weapons.Count; i++)
                {
                    WeaponConfig w = catalog.weapons[i];
                    if (w == null || w.projectileSprite != null) continue;
                    string path = GetWeaponArtResourcePath(w.id);
                    if (!string.IsNullOrEmpty(path))
                    {
                        w.projectileSprite = Resources.Load<Sprite>(path);
                    }
                }
            }
        }

        private static string GetEnemyArtResourcePath(string enemyId)
        {
            switch (enemyId)
            {
                case "trash_can": return "Art/enemy_trash_can";
                case "runaway_scooter": return "Art/enemy_scooter";
                case "delivery_bike": return "Art/enemy_delivery_bike";
                case "soda_can_shooter": return "Art/enemy_soda_can";
                case "ad_drone": return "Art/enemy_ad_drone";
                case "shield_bot": return "Art/enemy_shield_bot";
                case "plush_minion": return "Art/enemy_plush_minion";
                case "boss_claw_machine": return "Art/boss_claw_machine";
                case "boss_sightseeing_bus": return "Art/boss_sightseeing_bus";
                case "boss_neon_dj_mech": return "Art/boss_neon_dj_mech";
                default: return null;
            }
        }

        private static string GetWeaponArtResourcePath(string weaponId)
        {
            switch (weaponId)
            {
                case "boba_gatling": return "Art/proj_boba_bullet";
                case "soda_grenade": return "Art/proj_soda_grenade";
                case "neon_skateboard": return "Art/proj_neon_skateboard";
                default: return null;
            }
        }

        private void ResolveSceneReferences()
        {
            if (Player == null) Player = FindObjectOfType<SideScrollerPlayer>();
            if (Weapons == null) Weapons = FindObjectOfType<AutoWeaponSystem>();
            if (Spawner == null) Spawner = FindObjectOfType<LaneEnemySpawner>();
            if (CameraRig == null) CameraRig = FindObjectOfType<CameraFollow2D>();
            if (ParallaxBg == null) ParallaxBg = FindObjectOfType<UrbanParallaxBg>();
        }

        private void Update()
        {
            if (State == GameState.Playing)
            {
                float dt = Time.deltaTime;
                ElapsedTime += dt;

                if (RapidFireRemaining > 0f)
                {
                    RapidFireRemaining = Mathf.Max(0f, RapidFireRemaining - dt);
                }

                if (GlobalMagnetRemaining > 0f)
                {
                    GlobalMagnetRemaining = Mathf.Max(0f, GlobalMagnetRemaining - dt);
                }

                if (ActiveComboTimer > 0f)
                {
                    ActiveComboTimer = Mathf.Max(0f, ActiveComboTimer - dt);
                    if (ActiveComboTimer <= 0f)
                    {
                        ActiveComboBadge = string.Empty;
                    }
                }

                if (TacticalSkillCooldownRemaining > 0f)
                {
                    TacticalSkillCooldownRemaining = Mathf.Max(0f, TacticalSkillCooldownRemaining - dt);
                }

                if (AdrenalineRemaining > 0f)
                {
                    AdrenalineRemaining = Mathf.Max(0f, AdrenalineRemaining - dt);
                }

                if (RiotShieldRemaining > 0f)
                {
                    RiotShieldRemaining = Mathf.Max(0f, RiotShieldRemaining - dt);
                    if (RiotShieldRemaining <= 0f && _riotShieldExplodeOnEnd)
                    {
                        _riotShieldExplodeOnEnd = false;
                        TriggerRiotShieldEndShockwave();
                    }
                }

                if (UltimateCharge < 100f)
                {
                    UltimateCharge = Mathf.Min(100f, UltimateCharge + 1.2f * dt);
                }

                if (!_bossWarningTriggered && CurrentStage != null &&
                    Spawner != null && (Spawner.IsBossWave || Spawner.ActiveBoss != null))
                {
                    _bossWarningTriggered = true;
                    _bossWarningTimer = 2.2f;
                    SetState(GameState.BossWarning);
                    SoundManager.Instance?.PlayBossWarning();
                    CameraRig?.Shake(0.28f, 0.45f);
                    string bossName = CurrentStage.bossEnemy != null ? CurrentStage.bossEnemy.displayName : "巨型都市首领";
                    ShowToast($"高能预警！首领「{bossName}」来袭！");
                }
            }
            else if (State == GameState.BossWarning)
            {
                float dt = Time.deltaTime;
                ElapsedTime += dt;
                if (RapidFireRemaining > 0f)
                {
                    RapidFireRemaining = Mathf.Max(0f, RapidFireRemaining - dt);
                }

                if (GlobalMagnetRemaining > 0f)
                {
                    GlobalMagnetRemaining = Mathf.Max(0f, GlobalMagnetRemaining - dt);
                }

                if (ActiveComboTimer > 0f)
                {
                    ActiveComboTimer = Mathf.Max(0f, ActiveComboTimer - dt);
                    if (ActiveComboTimer <= 0f)
                    {
                        ActiveComboBadge = string.Empty;
                    }
                }

                if (TacticalSkillCooldownRemaining > 0f)
                {
                    TacticalSkillCooldownRemaining = Mathf.Max(0f, TacticalSkillCooldownRemaining - dt);
                }

                if (AdrenalineRemaining > 0f)
                {
                    AdrenalineRemaining = Mathf.Max(0f, AdrenalineRemaining - dt);
                }

                if (RiotShieldRemaining > 0f)
                {
                    RiotShieldRemaining = Mathf.Max(0f, RiotShieldRemaining - dt);
                    if (RiotShieldRemaining <= 0f && _riotShieldExplodeOnEnd)
                    {
                        _riotShieldExplodeOnEnd = false;
                        TriggerRiotShieldEndShockwave();
                    }
                }

                if (UltimateCharge < 100f)
                {
                    UltimateCharge = Mathf.Min(100f, UltimateCharge + 1.2f * dt);
                }

                _bossWarningTimer -= dt;
                if (_bossWarningTimer <= 0f)
                {
                    SetState(GameState.Playing);
                }
            }
        }

        public void NotifyElementalSynergy(string synergyName)
        {
            if (string.IsNullOrEmpty(synergyName)) return;
            ActiveComboBadge = synergyName;
            ActiveComboTimer = 4.5f;
        }

        public void StartStage(int stageIndex)
        {
            FlushPendingDefeatFinish();
            EnsureCatalog();
            ResolveSceneReferences();

            CurrentStage = null;
            for (int i = 0; i < Catalog.stages.Count; i++)
            {
                if (Catalog.stages[i] != null && Catalog.stages[i].stageIndex == stageIndex)
                {
                    CurrentStage = Catalog.stages[i];
                    break;
                }
            }

            if (CurrentStage == null && Catalog.stages.Count > 0)
            {
                CurrentStage = Catalog.stages[0];
            }

            ElapsedTime = 0f;
            KillCount = 0;
            RunGold = 0;
            RunCollectedGold = 0;
            _runGoldBanked = 0;
            _defeatFinishPending = false;
            PlayerLevel = 1;
            CurrentExp = 0;
            ExpToNextLevel = 30;
            HasRevivedThisRun = false;
            HasDoubledGoldThisRun = false;
            TakeAllAdsRemaining = MaxTakeAllAdsPerRun;
            RapidFireRemaining = 0f;
            GlobalMagnetRemaining = 0f;
            ActiveComboTimer = 0f;
            ActiveComboBadge = string.Empty;
            TacticalSkillCooldownRemaining = 0f;
            TacticalSkillCooldownDuration = 0f;
            AdrenalineRemaining = 0f;
            AdrenalineRateMult = 1.45f;
            AdrenalineCritBonus = 0.20f;
            RiotShieldRemaining = 0f;
            _riotShieldExplodeOnEnd = false;
            _riotShieldEndBlastDmg = 0f;

            if (PendingAdTrialWeapon.HasValue)
            {
                ActivePrimaryWeapon = PendingAdTrialWeapon.Value;
                PendingAdTrialWeapon = null;
                IsFirstRunMinigunTrialActive = false;
            }
            else if (!Save.firstRunTrialDone &&
                     Save.equippedWeapon == (int)PrimaryWeaponType.Pistol &&
                     !Save.OwnsWeapon((int)PrimaryWeaponType.Minigun))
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
            _bossWarningTriggered = false;
            _bossWarningTimer = 0f;

            CancelHitstop();
            CancelUltimateRoutine();
            Time.timeScale = 1f;

            if (ParallaxBg != null) ParallaxBg.ApplyTheme(CurrentStage);
            if (Player != null) Player.ResetForStage(Save);
            if (CameraRig != null && Player != null) CameraRig.SetTarget(Player.transform);
            if (Weapons != null) Weapons.ResetForStage(Catalog, Player);
            if (Spawner != null)
            {
                Spawner.ClearAll();
                if (CurrentStage != null) Spawner.BeginStage(CurrentStage);
            }

            if (CurrentStage != null)
            {
                Backend?.StartRun(CurrentStage.stageIndex);
            }

            SetState(GameState.Playing);
            if (IsFirstRunMinigunTrialActive)
            {
                ShowToast("新手首局福利！免费体验【暴走机枪】！");
            }
            else if (CurrentStage != null)
            {
                ShowToast($"出发！第 {CurrentStage.stageIndex} 关：{CurrentStage.stageName}");
            }

            if (airdropLv >= 5 && Spawner != null)
            {
                Vector3 cratePos = Player != null
                    ? Player.transform.position + new Vector3(1.6f, 0.2f, 0f)
                    : new Vector3(1.6f, 0.2f, 0f);
                Spawner.SpawnSupplyCrate(cratePos, SupplyDropKind.LuckyBlindBox);
                ShowToast("开局空投满级！免费幸运盲盒已空降！");
            }
        }

        public void ReturnToMainMenu()
        {
            CancelHitstop();
            CancelUltimateRoutine();
            FlushPendingDefeatFinish();
            Time.timeScale = 1f;
            RapidFireRemaining = 0f;
            GlobalMagnetRemaining = 0f;
            ActiveComboTimer = 0f;
            ActiveComboBadge = string.Empty;
            TacticalSkillCooldownRemaining = 0f;
            TacticalSkillCooldownDuration = 0f;
            AdrenalineRemaining = 0f;
            RiotShieldRemaining = 0f;
            _riotShieldExplodeOnEnd = false;
            _riotShieldEndBlastDmg = 0f;
            if (Save != null)
            {
                ActivePrimaryWeapon = (PrimaryWeaponType)Save.equippedWeapon;
            }
            if (Spawner != null) Spawner.ClearAll();
            SetState(GameState.MainMenu);
        }

        public void AddExp(int amount)
        {
            if (amount <= 0) return;
            if (State != GameState.Playing && State != GameState.BossWarning) return;

            CurrentExp += amount;
            if (CurrentExp >= ExpToNextLevel)
            {
                CurrentExp -= ExpToNextLevel;
                PlayerLevel++;
                ExpToNextLevel = Mathf.RoundToInt(30f + (PlayerLevel - 1) * 18f + (PlayerLevel - 1) * (PlayerLevel - 1) * 2.5f);
                OpenLevelUpModal(false);
            }
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            InitializeServices();
            float gainMult = 1f + Save.GetTalentLevel(TalentType.GoldGain) * 0.10f;
            int finalGold = Mathf.Max(1, Mathf.RoundToInt(amount * gainMult));
            RunGold += finalGold;
            RunCollectedGold += finalGold;
        }

        public void RegisterKill(EnemyBase enemy)
        {
            KillCount++;
            UltimateCharge = Mathf.Min(100f, UltimateCharge + 5.5f);
        }

        public void TriggerHitstop(float duration = 0.028f, float followUpShakeDur = 0f, float followUpShakeAmp = 0f)
        {
            if (duration <= 0f) return;
            if (State != GameState.Playing && State != GameState.BossWarning) return;
            if (Time.timeScale < 0.95f) return;
            if (Time.unscaledTime - _lastHitstopTime < 0.16f) return;

            _lastHitstopTime = Time.unscaledTime;
            CancelHitstop();
            _hitstopRoutine = StartCoroutine(HitstopRoutine(duration, followUpShakeDur, followUpShakeAmp));
        }

        private IEnumerator HitstopRoutine(float duration, float followUpShakeDur, float followUpShakeAmp)
        {
            Time.timeScale = 0.06f;
            yield return new WaitForSecondsRealtime(duration);
            _hitstopRoutine = null;

            if ((State == GameState.Playing || State == GameState.BossWarning) && Time.timeScale > 0f)
            {
                Time.timeScale = 1f;
            }

            // "先停后抖": trigger follow-up camera shake + hit-zoom punch right as the hitstop freeze releases
            if (followUpShakeDur > 0f && followUpShakeAmp > 0f)
            {
                CameraRig?.Shake(followUpShakeAmp, followUpShakeDur);
                if (followUpShakeAmp >= 0.06f)
                {
                    CameraRig?.PunchFov(-1.5f, 0.13f);
                }
            }
        }

        private void CancelHitstop()
        {
            if (_hitstopRoutine != null)
            {
                StopCoroutine(_hitstopRoutine);
                _hitstopRoutine = null;
            }
        }

        private void CancelUltimateRoutine()
        {
            if (_ultimateRoutine != null)
            {
                StopCoroutine(_ultimateRoutine);
                _ultimateRoutine = null;
            }
        }

        public void TryManualReload()
        {
            Weapons?.TryManualReload();
        }

        public bool TryCastUltimate()
        {
            if (Time.timeScale <= 0f) return false;
            if (State != GameState.Playing && State != GameState.BossWarning) return false;
            if (!IsUltimateReady || Player == null) return false;

            UltimateCharge = 0f;
            PrimaryWeaponType weapon = ActivePrimaryWeapon;
            string ultName = SaveData.GetPrimaryWeaponUltimateName((int)weapon);

            SoundManager.Instance?.PlayUltimate();
            CancelUltimateRoutine();
            switch (weapon)
            {
                case PrimaryWeaponType.Pistol:
                    _ultimateRoutine = StartCoroutine(CastPistolUltimateRoutine(ultName));
                    break;
                case PrimaryWeaponType.Rifle:
                    _ultimateRoutine = StartCoroutine(CastRifleUltimateRoutine(ultName));
                    break;
                case PrimaryWeaponType.Minigun:
                    _ultimateRoutine = StartCoroutine(CastMinigunUltimateRoutine(ultName));
                    break;
                case PrimaryWeaponType.Barrett:
                default:
                    _ultimateRoutine = StartCoroutine(CastBarrettUltimateRoutine(ultName));
                    break;
            }

            ShowToast($"大招爆发：【{ultName}】！");
            return true;
        }

        private float GetUltimateBaseAtk()
        {
            float dmgMult = Player != null && Player.Stats != null ? Player.Stats.DamageMult : 1f;
            return 34f * dmgMult;
        }

        private IEnumerator CastPistolUltimateRoutine(string ultName)
        {
            // 「绝命枪斗术」: 1.0s invuln + 3 cyan-gold afterimages + 3 staggered 360° high-crit piercing star volleys (12 -> 16 -> 20).
            Color cyan = new Color(0.20f, 0.96f, 1f);
            Color gold = new Color(1f, 0.88f, 0.22f);
            Player?.GrantTempInvuln(1.0f);
            if (Player != null)
            {
                DamagePopup.Spawn(Player.transform.position + new Vector3(0f, 1.05f, 0f), ultName + "!", cyan, true);
            }

            int[] volleyCounts = { 12, 16, 20 };
            for (int v = 0; v < volleyCounts.Length; v++)
            {
                if (Player == null || (State != GameState.Playing && State != GameState.BossWarning)) break;

                Vector3 origin = Player.transform.position;
                float areaMult = Player.Stats != null ? Player.Stats.AreaMult : 1f;
                float baseCrit = (Player.Stats != null ? Player.Stats.CritRate : 0.08f) + 0.50f;
                float baseAtk = GetUltimateBaseAtk() * 1.65f;
                float spinOffset = v * 15f;

                Player.SpawnUltimateAfterimage();
                Player.TriggerUltimatePose(1.38f, 0.72f, new Vector2(v % 2 == 0 ? 1f : -1f, 0.25f), 1.15f);
                VfxManager.Instance?.SpawnShockwave(origin, (3.6f + v * 0.8f) * areaMult, v % 2 == 0 ? cyan : gold, 0.32f);
                VfxManager.Instance?.SpawnBurstSparks(origin, gold, 10, 7.2f, 0.28f);
                SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Pistol);
                CameraRig?.Shake(0.16f, 0.14f);
                CameraRig?.PunchFov(-1.2f, 0.12f);

                int count = volleyCounts[v];
                for (int i = 0; i < count; i++)
                {
                    float rad = (spinOffset + i * (360f / count)) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    bool isCrit = UnityEngine.Random.value < Mathf.Clamp01(baseCrit);
                    float dmg = baseAtk * (isCrit ? 2.0f : 1f);

                    Projectile.SpawnPlayerProjectile(
                        WeaponType.BobaGatling,
                        origin + (Vector3)(dir * 0.45f),
                        dir * 22f,
                        dmg,
                        isCrit,
                        5,
                        0f,
                        2.8f,
                        0.32f * areaMult,
                        1.4f,
                        true,
                        i % 2 == 0 ? cyan : gold,
                        null,
                        0.48f * areaMult,
                        1,
                        16f);
                }

                yield return new WaitForSeconds(0.24f);
            }

            _ultimateRoutine = null;
        }

        private IEnumerator CastRifleUltimateRoutine(string ultName)
        {
            // 「火雨覆盖」: skyward flare shockwave -> 8 staggered incendiary bombing zones (0.22s ring -> 3.2m AoE + Burn + OilBarrel + 「爆裂追击」).
            Color flareOrange = new Color(1f, 0.44f, 0.14f);
            Color emberGold = new Color(1f, 0.84f, 0.20f);
            if (Player != null)
            {
                Vector3 p = Player.transform.position;
                Player.TriggerUltimatePose(0.84f, 1.32f, Vector2.down, 1.2f);
                VfxManager.Instance?.SpawnShockwave(p, 4.2f, flareOrange, 0.36f);
                VfxManager.Instance?.SpawnBurstSparks(p, emberGold, 14, 7.8f, 0.34f);
                DamagePopup.Spawn(p + new Vector3(0f, 1.05f, 0f), ultName + "!", flareOrange, true);
                CameraRig?.PunchFov(-1.6f, 0.14f);
            }

            for (int strike = 0; strike < 8; strike++)
            {
                if (Player == null || (State != GameState.Playing && State != GameState.BossWarning)) break;

                Vector3 strikePos = PickRifleAirstrikePos(strike);
                float areaMult = Player.Stats != null ? Player.Stats.AreaMult : 1f;
                float blastRadius = 3.2f * areaMult;
                float blastDmg = GetUltimateBaseAtk() * 2.6f;

                TelegraphZone.Spawn(
                    strikePos,
                    new Vector2(blastRadius * 1.9f, blastRadius * 1.9f),
                    0.22f,
                    () => ExecuteIncendiaryStrike(strikePos, blastRadius, blastDmg),
                    0f,
                    true);

                yield return new WaitForSeconds(0.14f);
            }

            _ultimateRoutine = null;
        }

        private Vector3 PickRifleAirstrikePos(int strikeIndex)
        {
            if (Spawner != null)
            {
                if (strikeIndex == 0 && Spawner.ActiveBoss != null && !Spawner.ActiveBoss.IsDead)
                {
                    return Spawner.ActiveBoss.transform.position;
                }

                EnemyBase rnd = Spawner.FindRandomEnemy(Player != null ? Player.transform.position : Vector3.zero, 15f);
                if (rnd != null && !rnd.IsDead)
                {
                    return rnd.transform.position + new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), UnityEngine.Random.Range(-0.45f, 0.45f), 0f);
                }
            }

            Vector3 center = Player != null ? Player.transform.position : Vector3.zero;
            float ang = (strikeIndex * 45f + UnityEngine.Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
            float dist = UnityEngine.Random.Range(2.4f, 6.2f);
            return new Vector3(
                Mathf.Clamp(center.x + Mathf.Cos(ang) * dist, ArenaMinX + 1.0f, ArenaMaxX - 1.0f),
                Mathf.Clamp(center.y + Mathf.Sin(ang) * dist, ArenaMinY + 1.0f, ArenaMaxY - 1.0f),
                0f);
        }

        private void ExecuteIncendiaryStrike(Vector3 center, float blastRadius, float blastDmg)
        {
            if (State != GameState.Playing && State != GameState.BossWarning) return;

            Color fireOrange = new Color(1f, 0.42f, 0.12f);
            Color fireGold = new Color(1f, 0.86f, 0.22f);
            VfxManager.Instance?.SpawnInkSplashDecal(center, new Color(1f, 0.34f, 0.12f, 0.40f), 1.8f, 2.2f);
            VfxManager.Instance?.SpawnShockwave(center, blastRadius, fireOrange, 0.34f);
            VfxManager.Instance?.SpawnShockwave(center, blastRadius * 0.65f, fireGold, 0.24f);
            VfxManager.Instance?.SpawnBurstSparks(center, fireOrange, 14, 8.2f, 0.36f);
            SoundManager.Instance?.PlayExplosion();
            CameraRig?.Shake(0.18f, 0.16f);

            bool pyroTriggered = false;
            if (Spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = Spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead) continue;
                    Vector2 delta = (Vector2)e.transform.position - (Vector2)center;
                    float r = blastRadius + e.HitRadius;
                    if (delta.sqrMagnitude > r * r) continue;

                    bool wasBurning = e.IsBurning;
                    if (wasBurning)
                    {
                        pyroTriggered = true;
                        e.ConsumeBurn();
                        DamagePopup.Spawn(e.transform.position + new Vector3(0f, 1.0f, 0f), "爆裂追击!", fireGold, true);
                    }
                    e.ApplyBurn(4.5f, blastDmg * 0.18f);
                    Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * 5.2f : Vector2.right * 5.2f;
                    e.TakeDamage2D(wasBurning ? blastDmg * 1.45f : blastDmg, true, kb, 0f, 0.22f);
                }
            }

            if (pyroTriggered)
            {
                NotifyElementalSynergy("爆裂追击");
            }

            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated) continue;
                float r = blastRadius + barrel.HitRadius;
                if (((Vector2)barrel.transform.position - (Vector2)center).sqrMagnitude <= r * r)
                {
                    barrel.TakeHit(blastDmg);
                }
            }
        }

        private IEnumerator CastMinigunUltimateRoutine(string ultName)
        {
            // 「弹幕风暴」: 2.0s Overdrive Super-Spin + 2.0s invuln + twin rotating double-helix streams (~64 shells) + clears nearby enemy bullets + heavy radial knockback.
            Color neonMagenta = new Color(1f, 0.24f, 0.72f);
            Color neonGold = new Color(1f, 0.86f, 0.18f);
            Player?.GrantTempInvuln(2.0f);
            if (Player != null)
            {
                DamagePopup.Spawn(Player.transform.position + new Vector3(0f, 1.05f, 0f), ultName + "!", neonMagenta, true);
                VfxManager.Instance?.SpawnShockwave(Player.transform.position, 4.8f, neonMagenta, 0.42f);
                CameraRig?.PunchFov(-2.0f, 0.20f);
            }

            const int steps = 32;
            const float stepDelay = 2.0f / steps;
            for (int s = 0; s < steps; s++)
            {
                if (Player == null || (State != GameState.Playing && State != GameState.BossWarning)) break;

                Vector3 origin = Player.transform.position;
                float areaMult = Player.Stats != null ? Player.Stats.AreaMult : 1f;
                float dmg = GetUltimateBaseAtk() * 0.95f;
                float baseAngle = s * 22.5f;

                if (s % 4 == 0)
                {
                    Projectile.ClearEnemyProjectilesInRadius(origin, 4.8f);
                    VfxManager.Instance?.SpawnShockwave(origin, 3.6f * areaMult, s % 8 == 0 ? neonMagenta : neonGold, 0.24f);
                    CameraRig?.Shake(0.10f, 0.12f);
                }

                for (int arm = 0; arm < 2; arm++)
                {
                    float rad = (baseAngle + arm * 180f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                    Color c = (arm == 0) ? neonMagenta : neonGold;
                    Vector3 muzzle = origin + (Vector3)(dir * 0.62f);

                    Projectile.SpawnPlayerProjectile(
                        WeaponType.BobaGatling,
                        muzzle,
                        dir * 18.5f,
                        dmg,
                        s % 3 == 0,
                        4,
                        0f,
                        6.5f,
                        0.40f * areaMult,
                        1.45f,
                        true,
                        c,
                        null,
                        0.62f * areaMult,
                        0,
                        15f);
                }

                Vector2 kickDir = new Vector2(Mathf.Cos(baseAngle * Mathf.Deg2Rad), Mathf.Sin(baseAngle * Mathf.Deg2Rad));
                Player.TriggerUltimatePose(1.16f, 0.88f, kickDir, 1.05f);
                if (s % 2 == 0)
                {
                    SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Minigun);
                }

                yield return new WaitForSeconds(stepDelay);
            }

            _ultimateRoutine = null;
        }

        private IEnumerator CastBarrettUltimateRoutine(string ultName)
        {
            // 「天罚巨炮」: lock nearest Boss / highest-HP enemy -> 0.26s dramatic charge -> colossal 18m x 2.6m piercing railgun mega-beam (6.5x ATK, guaranteed CRIT, 1.4x vs Boss/Elite).
            Color railCrimson = new Color(1f, 0.20f, 0.26f);
            Color railGold = new Color(1f, 0.88f, 0.22f);
            Player?.GrantTempInvuln(0.55f);

            Vector3 origin = Player != null ? Player.transform.position : Vector3.zero;
            Vector2 dir = PickBarrettUltimateDir(origin);
            if (Player != null)
            {
                Player.TurnLookToward(dir, 1f, 3600f);
                Player.SetAimState(true, dir, PrimaryWeaponType.Barrett);
                Player.TriggerUltimatePose(1.18f, 0.84f, -dir, 0.85f);
                Vector3 chargePos = Player.GetMuzzleWorldPos(dir);
                VfxManager.Instance?.SpawnShockwave(chargePos, 2.2f, railCrimson, 0.26f);
                VfxManager.Instance?.SpawnBurstSparks(chargePos, railGold, 12, 5.8f, 0.26f);
                DamagePopup.Spawn(origin + new Vector3(0f, 1.05f, 0f), ultName + "!", railGold, true);
            }

            yield return new WaitForSeconds(0.26f);

            if (Player == null || (State != GameState.Playing && State != GameState.BossWarning))
            {
                _ultimateRoutine = null;
                yield break;
            }

            origin = Player.transform.position;
            dir = PickBarrettUltimateDir(origin);
            Player.TurnLookToward(dir, 1f, 3600f);
            Player.SetAimState(true, dir, PrimaryWeaponType.Barrett);
            Vector3 muzzlePos = Player.GetMuzzleWorldPos(dir);

            const float beamLength = 18f;
            const float halfWidth = 1.3f; // 2.6m wide corridor
            VfxManager.Instance?.SpawnRailgunBeam(muzzlePos, dir, beamLength, 2.2f, railCrimson, 0.46f);
            Player.TriggerUltimatePose(1.42f, 0.68f, dir, 1.8f);
            SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Barrett);
            SoundManager.Instance?.PlayExplosion();
            TriggerHitstop(0.11f, 0.28f, 0.36f);
            CameraRig?.Shake(0.45f, 0.36f);
            CameraRig?.PunchFov(-2.8f, 0.22f);

            float critMult = Player.Stats != null ? Player.Stats.CritMult : 1.75f;
            float baseBeamDmg = GetUltimateBaseAtk() * 6.5f * critMult;
            bool pyroTriggered = false;

            if (Spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = Spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead) continue;

                    Vector2 toE = (Vector2)e.transform.position - (Vector2)muzzlePos;
                    float along = Vector2.Dot(toE, dir);
                    if (along < -0.6f || along > beamLength + e.HitRadius) continue;

                    float perpDist = Mathf.Abs(toE.x * (-dir.y) + toE.y * dir.x);
                    if (perpDist > halfWidth + e.HitRadius) continue;

                    float dmg = (e.IsBoss || e.IsElite) ? baseBeamDmg * 1.4f : baseBeamDmg;
                    if (e.IsBurning)
                    {
                        pyroTriggered = true;
                        e.ConsumeBurn();
                        dmg *= 1.35f;
                        DamagePopup.Spawn(e.transform.position + new Vector3(0f, 1.05f, 0f), "爆裂追击!", railGold, true);
                    }

                    VfxManager.Instance?.SpawnShockwave(e.transform.position, 2.0f, railCrimson, 0.26f);
                    e.TakeDamage2D(dmg, true, dir * 8.0f, 0f, 0.65f);
                }
            }

            if (pyroTriggered)
            {
                NotifyElementalSynergy("爆裂追击");
            }

            for (int i = OilBarrel.ActiveBarrels.Count - 1; i >= 0; i--)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated) continue;
                Vector2 toB = (Vector2)barrel.transform.position - (Vector2)muzzlePos;
                float along = Vector2.Dot(toB, dir);
                if (along < -0.6f || along > beamLength + barrel.HitRadius) continue;
                float perpDist = Mathf.Abs(toB.x * (-dir.y) + toB.y * dir.x);
                if (perpDist <= halfWidth + barrel.HitRadius)
                {
                    barrel.Detonate(false);
                }
            }

            _ultimateRoutine = null;
        }

        private Vector2 PickBarrettUltimateDir(Vector3 origin)
        {
            if (Spawner != null)
            {
                if (Spawner.ActiveBoss != null && !Spawner.ActiveBoss.IsDead)
                {
                    Vector2 toBoss = (Vector2)Spawner.ActiveBoss.transform.position - (Vector2)origin;
                    if (toBoss.sqrMagnitude > 0.001f) return toBoss.normalized;
                }

                EnemyBase best = null;
                float highestHp = -1f;
                IReadOnlyList<EnemyBase> enemies = Spawner.ActiveEnemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead) continue;
                    if (e.CurrentHp > highestHp)
                    {
                        highestHp = e.CurrentHp;
                        best = e;
                    }
                }
                if (best != null)
                {
                    Vector2 toBest = (Vector2)best.transform.position - (Vector2)origin;
                    if (toBest.sqrMagnitude > 0.001f) return toBest.normalized;
                }
            }

            if (Player != null && Player.LookDir.sqrMagnitude > 0.001f)
            {
                return Player.LookDir.normalized;
            }
            return Vector2.right;
        }

        public void TriggerSupplyDrop(SupplyDropKind kind)
        {
            Vector3 playerPos = Player != null ? Player.transform.position : Vector3.zero;
            int radarLv = Save != null ? Save.GetTalentLevel(TalentType.Radar) : 0;
            if (radarLv > 0)
            {
                AddGold(radarLv * 6);
                if (kind != SupplyDropKind.LuckyBlindBox)
                {
                    AddExp(radarLv * 8);
                }
            }

            switch (kind)
            {
                case SupplyDropKind.ScreenClearSpeaker:
                    Spawner?.ClearNormalEnemies();
                    CameraRig?.Shake(0.38f, 0.34f);
                    SoundManager.Instance?.PlayExplosion();
                    VfxManager.Instance?.SpawnScreenClearWave(playerPos);
                    ShowToast("全场清屏音响！杂兵瞬间清空！");
                    break;

                case SupplyDropKind.RapidFireDrink:
                    RapidFireRemaining = 10f;
                    SoundManager.Instance?.PlayLevelUp();
                    VfxManager.Instance?.SpawnShockwave(playerPos, 2.8f, new Color(1f, 0.78f, 0.18f), 0.35f);
                    ShowToast("双倍火力饮料！10秒狂暴射速！");
                    break;

                case SupplyDropKind.PancakeHeal:
                    Player?.HealPercent(0.30f);
                    SoundManager.Instance?.PlayExpPickup();
                    VfxManager.Instance?.SpawnBurstSparks(playerPos, new Color(0.30f, 1f, 0.55f), 10, 4.5f, 0.35f);
                    ShowToast("煎饼果子回血！恢复 30% 生命！");
                    break;

                case SupplyDropKind.MagnetPulse:
                    GlobalMagnetRemaining = 3.8f;
                    SoundManager.Instance?.PlayLevelUp();
                    VfxManager.Instance?.SpawnShockwave(playerPos, 6.5f, new Color(0.18f, 0.92f, 1f), 0.42f);
                    ShowToast("超级磁铁脉冲！全场经验金币自动吸附！");
                    break;

                case SupplyDropKind.LuckyBlindBox:
                    ShowToast("幸运盲盒开启！免费升级三选一！");
                    OpenLevelUpModal(true);
                    break;
            }
        }

        private void OpenLevelUpModal(bool fromBlindBox)
        {
            if (State == GameState.LevelUp || State == GameState.Victory || State == GameState.Defeat) return;

            CancelHitstop();
            _stateBeforeLevelUp = State == GameState.BossWarning ? GameState.BossWarning : GameState.Playing;
            List<UpgradeChoice> choices = Weapons != null
                ? Weapons.RollChoices(3)
                : new List<UpgradeChoice>();

            SoundManager.Instance?.PlayLevelUp();
            if (Player != null)
            {
                VfxManager.Instance?.SpawnLevelUpNova(Player.transform.position);
            }

            Time.timeScale = 0f;
            SetState(GameState.LevelUp);
            OnLevelUpRequested?.Invoke(choices, fromBlindBox);
        }

        public void ApplyUpgradeChoice(UpgradeChoice choice, bool closeModal = true)
        {
            if (choice != null)
            {
                if (Weapons != null)
                {
                    Weapons.ApplyChoice(choice);
                }
                else if (choice.Kind == UpgradeChoiceKind.HealAndGold)
                {
                    Player?.HealPercent(0.25f);
                    AddGold(25);
                }

                if (Player != null)
                {
                    Player.Stats.Recalculate(Save);
                    Player.SyncMaxHpBonus();
                }
            }

            if (closeModal)
            {
                ResumeFromLevelUp();
            }
        }

        public void ApplyAllPendingChoices(List<UpgradeChoice> choices)
        {
            if (choices != null)
            {
                for (int i = 0; i < choices.Count; i++)
                {
                    ApplyUpgradeChoice(choices[i], false);
                }
            }

            TakeAllAdsRemaining = Mathf.Max(0, TakeAllAdsRemaining - 1);
            ResumeFromLevelUp();
            Backend?.ReportAdReward("levelup_take_all", Backend.ActiveRunId);
            ShowToast("全都要生效！三项强化全部获得！");
        }

        private void ResumeFromLevelUp()
        {
            Time.timeScale = 1f;
            SetState(_stateBeforeLevelUp);
        }

        public void RequestRefreshChoices(Action<List<UpgradeChoice>> onRefreshed)
        {
            InitializeServices();
            Ads.ShowRewardedAd("levelup_refresh", success =>
            {
                if (!success) return;
                Backend?.ReportAdReward("levelup_refresh", Backend.ActiveRunId);
                List<UpgradeChoice> fresh = Weapons != null
                    ? Weapons.RollChoices(3)
                    : new List<UpgradeChoice>();
                onRefreshed?.Invoke(fresh);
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
            CancelHitstop();
            SoundManager.Instance?.PlayDefeat();
            Time.timeScale = 1f;

            // Defer run/finish while revive is still possible so ad_revive does not hit error 6005.
            if (!HasRevivedThisRun && AdsEnabled && Backend != null && Backend.IsLoggedIn && !string.IsNullOrEmpty(Backend.ActiveRunId))
            {
                _defeatFinishPending = true;
            }
            else
            {
                SubmitRunFinish(false);
            }

            SetState(GameState.Defeat);
        }

        public void TryAdRevive()
        {
            if (HasRevivedThisRun || State != GameState.Defeat || !AdsEnabled) return;
            InitializeServices();

            Ads.ShowRewardedAd("ad_revive", success =>
            {
                if (!success) return;
                _defeatFinishPending = false;
                HasRevivedThisRun = true;
                Backend?.ReportAdReward("ad_revive", Backend.ActiveRunId);
                Time.timeScale = 1f;
                Player?.ReviveFullHp();
                Spawner?.ClearNormalEnemies();
                CameraRig?.Shake(0.28f, 0.25f);
                SoundManager.Instance?.PlayLevelUp();
                if (Player != null)
                {
                    VfxManager.Instance?.SpawnScreenClearWave(Player.transform.position);
                }
                SetState(GameState.Playing);
                ShowToast("广告复活成功！清场并满血回归！");
            });
        }

        public void TryAdDoubleGold(Action onSuccess)
        {
            if (HasDoubledGoldThisRun || !AdsEnabled) return;
            InitializeServices();

            Ads.ShowRewardedAd("ad_double_gold", success =>
            {
                if (!success) return;
                HasDoubledGoldThisRun = true;
                BankUnbankedRunGold();

                int bonus = Mathf.Max(0, RunGold);
                RunGold += bonus;
                Save.gold += bonus;
                _runGoldBanked += bonus;
                Storage.Save(Save);

                if (Backend != null && Backend.IsLoggedIn && !string.IsNullOrEmpty(Backend.ActiveRunId))
                {
                    if (_defeatFinishPending)
                    {
                        _defeatFinishPending = false;
                        SubmitRunFinish(false, () => ReportDoubleGoldReward(onSuccess));
                    }
                    else
                    {
                        ReportDoubleGoldReward(onSuccess);
                    }
                }

                ShowToast($"双倍金币生效！额外入账 +{bonus} 金币");
                onSuccess?.Invoke();
            });
        }

        private void ReportDoubleGoldReward(Action onSuccess)
        {
            string runId = !string.IsNullOrEmpty(Backend.LastFinishedRunId) ? Backend.LastFinishedRunId : Backend.ActiveRunId;
            Backend.ReportAdReward("ad_double_gold", runId, res =>
            {
                if (res != null && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                    onSuccess?.Invoke();
                }
            });
        }

        private void FlushPendingDefeatFinish()
        {
            if (_defeatFinishPending)
            {
                _defeatFinishPending = false;
                SubmitRunFinish(false);
            }
        }

        private void SubmitRunFinish(bool victory, Action onDone = null)
        {
            if (Backend == null || !Backend.IsLoggedIn || CurrentStage == null || string.IsNullOrEmpty(Backend.ActiveRunId))
            {
                onDone?.Invoke();
                return;
            }

            Backend.FinishRun(
                CurrentStage.stageIndex,
                victory,
                ElapsedTime,
                KillCount,
                RunCollectedGold,
                HasRevivedThisRun,
                res =>
                {
                    if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                    {
                        ApplyAuthoritativeSave(res.data.save);
                    }
                    onDone?.Invoke();
                },
                CurrentWaveNumber);
        }

        public bool TryUpgradeTalent(TalentType talent)
        {
            InitializeServices();
            int curLv = Save.GetTalentLevel(talent);
            int maxLv = Save.GetTalentMaxLevel(talent);
            if (curLv >= maxLv)
            {
                ShowToast($"{Save.GetTalentName(talent)} 已达满级！");
                return false;
            }

            int cost = Save.GetTalentUpgradeCost(talent);
            if (Save.gold < cost)
            {
                ShowToast($"金币不足！需要 {cost} 金币");
                return false;
            }

            Save.gold -= cost;
            Save.SetTalentLevel(talent, curLv + 1);
            Storage.Save(Save);

            if (Player != null)
            {
                Player.Stats.Recalculate(Save);
            }

            Backend?.UpgradeTalent((int)talent, res =>
            {
                if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                }
            });

            ShowToast($"{Save.GetTalentName(talent)} 升级至 Lv.{curLv + 1}！");
            return true;
        }

        public bool TryBuyPrimaryWeapon(int weaponId)
        {
            InitializeServices();
            if (weaponId < 0 || weaponId >= SaveData.PrimaryWeaponCount) return false;
            if (Save.OwnsWeapon(weaponId))
            {
                ShowToast($"已拥有【{SaveData.GetPrimaryWeaponName(weaponId)}】");
                return false;
            }

            int price = SaveData.GetPrimaryWeaponPrice(weaponId);
            if (Save.gold < price)
            {
                ShowToast($"金币不足！需要 {price} 金币");
                return false;
            }

            Save.gold -= price;
            Save.AddOwnedWeapon(weaponId);
            Save.equippedWeapon = weaponId;
            ActivePrimaryWeapon = (PrimaryWeaponType)weaponId;
            Storage.Save(Save);
            Player?.SetEquippedWeaponVisual(ActivePrimaryWeapon);
            SoundManager.Instance?.PlayWeaponSwitch();

            Backend?.BuyWeapon(weaponId, res =>
            {
                if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                }
            });

            OnSaveUpdated?.Invoke();
            ShowToast($"购买成功并已装备【{SaveData.GetPrimaryWeaponName(weaponId)}】！");
            return true;
        }

        public bool SelectPrimaryWeapon(int weaponId)
        {
            return TryEquipPrimaryWeapon(weaponId);
        }

        public bool TryEquipPrimaryWeapon(int weaponId)
        {
            InitializeServices();
            if (weaponId < 0 || weaponId >= SaveData.PrimaryWeaponCount || !Save.OwnsWeapon(weaponId))
            {
                ShowToast("尚未解锁该主武器！");
                return false;
            }

            Save.equippedWeapon = weaponId;
            ActivePrimaryWeapon = (PrimaryWeaponType)weaponId;
            Storage.Save(Save);
            Player?.SetEquippedWeaponVisual(ActivePrimaryWeapon);
            SoundManager.Instance?.PlayWeaponSwitch();

            Backend?.EquipWeapon(weaponId, res =>
            {
                if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                }
            });

            OnSaveUpdated?.Invoke();
            ShowToast($"已装备主武器【{SaveData.GetPrimaryWeaponName(weaponId)}】");
            return true;
        }

        public bool TryBuyTacticalSkill(int skillId)
        {
            InitializeServices();
            if (skillId < 0 || skillId >= SaveData.TacticalSkillCount) return false;
            if (Save.OwnsSkill(skillId))
            {
                ShowToast($"已拥有技能【{SaveData.GetTacticalSkillName(skillId)}】");
                return false;
            }

            int price = SaveData.GetTacticalSkillPrice(skillId);
            if (Save.gold < price)
            {
                ShowToast($"金币不足！需要 {price} 金币");
                return false;
            }

            Save.gold -= price;
            Save.AddOwnedSkill(skillId);
            Save.equippedSkill = skillId;
            Storage.Save(Save);
            SoundManager.Instance?.PlayWeaponSwitch();

            Backend?.BuySkill(skillId, res =>
            {
                if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                }
            });

            OnSaveUpdated?.Invoke();
            ShowToast($"解锁并装备技能【{SaveData.GetTacticalSkillName(skillId)}】！");
            return true;
        }

        public bool SelectTacticalSkill(int skillId)
        {
            InitializeServices();
            if (skillId < 0 || skillId >= SaveData.TacticalSkillCount || !Save.OwnsSkill(skillId))
            {
                ShowToast("尚未解锁该局外技能！");
                return false;
            }

            Save.equippedSkill = skillId;
            Storage.Save(Save);
            SoundManager.Instance?.PlayWeaponSwitch();

            Backend?.EquipSkill(skillId, res =>
            {
                if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                }
            });

            OnSaveUpdated?.Invoke();
            ShowToast($"已装备技能【{SaveData.GetTacticalSkillName(skillId)}】");
            return true;
        }

        public bool TryUpgradeTacticalSkill(int skillId)
        {
            InitializeServices();
            if (skillId < 0 || skillId >= SaveData.TacticalSkillCount) return false;
            if (!Save.OwnsSkill(skillId))
            {
                ShowToast("请先解锁该局外技能！");
                return false;
            }

            int curLv = Save.GetTacticalSkillLevel(skillId);
            if (curLv >= SaveData.TacticalSkillMaxLevel)
            {
                ShowToast($"【{SaveData.GetTacticalSkillName(skillId)}】已达满级！");
                return false;
            }

            int cost = Save.GetTacticalSkillUpgradeCost(skillId);
            if (Save.gold < cost)
            {
                ShowToast($"金币不足！需要 {cost} 金币");
                return false;
            }

            Save.gold -= cost;
            Save.SetTacticalSkillLevel(skillId, curLv + 1);
            Storage.Save(Save);
            SoundManager.Instance?.PlayLevelUp();

            Backend?.UpgradeSkill(skillId, res =>
            {
                if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                {
                    ApplyAuthoritativeSave(res.data.save);
                }
            });

            OnSaveUpdated?.Invoke();
            ShowToast($"【{SaveData.GetTacticalSkillName(skillId)}】升级至 Lv.{curLv + 1}！");
            return true;
        }

        private void TriggerRiotShieldEndShockwave()
        {
            if (Player == null) return;
            Vector3 center = Player.transform.position;
            Color cyan = new Color(0.20f, 0.96f, 1f);
            VfxManager.Instance?.SpawnShockwave(center, 4.6f, cyan, 0.38f);
            VfxManager.Instance?.SpawnBurstSparks(center, new Color(0.42f, 0.98f, 1f), 14, 7.2f, 0.34f);
            SoundManager.Instance?.PlayShockwave();
            DamagePopup.Spawn(center + new Vector3(0f, 0.9f, 0f), "力场引爆!", cyan, true);

            if (Spawner != null)
            {
                IReadOnlyList<EnemyBase> enemies = Spawner.ActiveEnemies;
                for (int i = enemies.Count - 1; i >= 0; i--)
                {
                    EnemyBase e = enemies[i];
                    if (e == null || e.IsDead) continue;
                    Vector2 delta = (Vector2)e.transform.position - (Vector2)center;
                    float r = 4.6f + e.HitRadius;
                    if (delta.sqrMagnitude <= r * r)
                    {
                        Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * 6.4f : Vector2.right * 6.4f;
                        e.TakeDamage2D(Mathf.Max(20f, _riotShieldEndBlastDmg), true, kb, 0f, 0.65f);
                    }
                }
            }
        }

        public bool TryUseTacticalSkill()
        {
            if (Time.timeScale <= 0f) return false;
            if (State != GameState.Playing && State != GameState.BossWarning) return false;
            if (!IsTacticalSkillReady || Player == null) return false;

            InitializeServices();
            TacticalSkillType skill = ActiveTacticalSkill;
            int lv = Mathf.Max(1, Save.GetTacticalSkillLevel((int)skill));
            int atkLv = Save.GetTalentLevel(TalentType.Attack);
            int maxHpLv = Save.GetTalentLevel(TalentType.MaxHp);
            int magnetLv = Save.GetTalentLevel(TalentType.Magnet);
            int radarLv = Save.GetTalentLevel(TalentType.Radar);
            int dashMineLv = Save.GetTalentLevel(TalentType.DashMine);
            Vector3 playerPos = Player.transform.position;

            switch (skill)
            {
                case TacticalSkillType.Medkit:
                    float healPct = (0.35f + (lv - 1) * 0.08f) * (1f + maxHpLv * 0.08f);
                    Player.HealPercent(healPct);
                    if (lv >= 3)
                    {
                        Player.GrantTempInvuln(2.0f);
                    }
                    VfxManager.Instance?.SpawnShockwave(playerPos, 3.0f + (lv - 1) * 0.25f, new Color(0.24f, 0.98f, 0.52f), 0.36f);
                    VfxManager.Instance?.SpawnBurstSparks(playerPos, new Color(0.32f, 1f, 0.58f), 12, 5.2f, 0.34f);
                    ShowToast(lv >= 3
                        ? $"【急救医疗包 Lv.{lv}】恢复 {Mathf.RoundToInt(healPct * 100f)}% 生命 + 2秒护盾！"
                        : $"【急救医疗包 Lv.{lv}】恢复 {Mathf.RoundToInt(healPct * 100f)}% 生命！");
                    break;

                case TacticalSkillType.EmpBlast:
                    float empRadius = (5.2f + (lv - 1) * 0.5f) * (1f + magnetLv * 0.08f);
                    float empStun = 2.2f + (lv - 1) * 0.5f;
                    float waveScale = 1f + Mathf.Max(0, CurrentWaveNumber - 1) * 0.06f;
                    int clearedShots = Projectile.ClearEnemyProjectilesInRadius(playerPos, empRadius + 1.3f);
                    Color empCyan = new Color(0.18f, 0.95f, 1f);
                    VfxManager.Instance?.SpawnShockwave(playerPos, empRadius + 1.1f, empCyan, 0.42f);
                    VfxManager.Instance?.SpawnShockwave(playerPos, empRadius * 0.72f, new Color(1f, 0.88f, 0.22f), 0.30f);
                    VfxManager.Instance?.SpawnBurstSparks(playerPos, empCyan, 16, 7.6f, 0.38f);
                    CameraRig?.Shake(0.24f, 0.22f);
                    if (Spawner != null)
                    {
                        float empDmg = 42f * (Player.Stats != null ? Player.Stats.DamageMult : 1f) *
                                       (1f + (lv - 1) * 0.28f) * (1f + magnetLv * 0.08f) * waveScale;
                        IReadOnlyList<EnemyBase> enemies = Spawner.ActiveEnemies;
                        bool electroTriggered = false;
                        for (int i = enemies.Count - 1; i >= 0; i--)
                        {
                            EnemyBase e = enemies[i];
                            if (e == null || e.IsDead) continue;
                            Vector2 delta = (Vector2)e.transform.position - (Vector2)playerPos;
                            float r = empRadius + e.HitRadius;
                            if (delta.sqrMagnitude <= r * r)
                            {
                                bool wetSynergy = e.IsWet;
                                if (wetSynergy)
                                {
                                    electroTriggered = true;
                                    e.ConsumeWet();
                                    VfxManager.Instance?.SpawnLightningArc(playerPos, e.transform.position, empCyan, 0.24f);
                                    DamagePopup.Spawn(e.transform.position + new Vector3(0f, 1.0f, 0f), "超载电爆!", empCyan, true);
                                }
                                Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * 4.8f : Vector2.right * 4.8f;
                                e.TakeDamage2D(wetSynergy ? empDmg * 1.85f : empDmg, wetSynergy, kb, 0f, empStun);
                            }
                        }
                        if (electroTriggered)
                        {
                            NotifyElementalSynergy("超载电爆");
                        }
                    }
                    ShowToast(clearedShots > 0
                        ? $"【电磁震撼弹 Lv.{lv}】清弹 {clearedShots} 发并震晕 {empStun:0.0}秒！"
                        : $"【电磁震撼弹 Lv.{lv}】震晕周围敌群 {empStun:0.0}秒！");
                    break;

                case TacticalSkillType.Adrenaline:
                    float adrenDur = (7.0f + (lv - 1) * 1.2f) * (1f + maxHpLv * 0.06f);
                    float adrenPotency = 1f + (lv - 1) * 0.15f + atkLv * 0.04f;
                    AdrenalineRateMult = 1f + 0.45f * adrenPotency;
                    AdrenalineCritBonus = 0.20f + (lv - 1) * 0.04f + atkLv * 0.015f;
                    AdrenalineRemaining = Mathf.Max(AdrenalineRemaining, adrenDur);
                    VfxManager.Instance?.SpawnShockwave(playerPos, 3.4f, new Color(1f, 0.56f, 0.14f), 0.36f);
                    VfxManager.Instance?.SpawnBurstSparks(playerPos, new Color(1f, 0.86f, 0.22f), 14, 6.6f, 0.36f);
                    CameraRig?.PunchFov(-1.6f, 0.15f);
                    ShowToast($"【狂暴肾上腺素 Lv.{lv}】{adrenDur:0.0}秒破盾爆发！射速+{Mathf.RoundToInt((AdrenalineRateMult - 1f) * 100f)}%！");
                    break;

                case TacticalSkillType.RiotShield:
                    float shieldDur = (4.5f + (lv - 1) * 0.8f) * (1f + maxHpLv * 0.06f);
                    float reflectDmg = 22f * (Player.Stats != null ? Player.Stats.DamageMult : 1f) *
                                       (1f + (lv - 1) * 0.30f) * (1f + dashMineLv * 0.14f);
                    RiotShieldRemaining = Mathf.Max(RiotShieldRemaining, shieldDur);
                    _riotShieldExplodeOnEnd = lv >= 3;
                    _riotShieldEndBlastDmg = reflectDmg * 1.85f;
                    VfxManager.Instance?.SpawnShockwave(playerPos, 3.8f, new Color(0.22f, 0.94f, 1f), 0.36f);
                    VfxManager.Instance?.SpawnBurstSparks(playerPos, new Color(0.42f, 0.96f, 1f), 12, 6.0f, 0.32f);
                    if (Spawner != null)
                    {
                        IReadOnlyList<EnemyBase> enemies = Spawner.ActiveEnemies;
                        for (int i = enemies.Count - 1; i >= 0; i--)
                        {
                            EnemyBase e = enemies[i];
                            if (e == null || e.IsDead) continue;
                            Vector2 delta = (Vector2)e.transform.position - (Vector2)playerPos;
                            if (delta.sqrMagnitude <= 4.4f * 4.4f)
                            {
                                Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * (7.2f + (lv - 1) * 0.5f) : Vector2.right * 7.2f;
                                e.TakeDamage2D(reflectDmg, lv >= 3, kb, 0f, 0.45f);
                            }
                        }
                    }
                    ShowToast(lv >= 3
                        ? $"【防爆力场盾 Lv.{lv}】{shieldDur:0.0}秒无敌反伤(结束引爆)！"
                        : $"【防爆力场盾 Lv.{lv}】展开 {shieldDur:0.0}秒无敌力场！");
                    break;
            }

            float baseCd = SaveData.GetTacticalSkillCooldownAtLevel((int)skill, lv);
            float finalCd = baseCd * Mathf.Max(0.65f, 1f - radarLv * 0.06f);
            TacticalSkillCooldownDuration = finalCd;
            TacticalSkillCooldownRemaining = finalCd;
            SoundManager.Instance?.PlayTacticalSkill(skill);
            return true;
        }

        public void GmUnlockAllSkills()
        {
            InitializeServices();
            _gmSandboxActive = true;
            for (int i = 0; i < SaveData.TacticalSkillCount; i++)
            {
                Save.AddOwnedSkill(i);
            }
            Storage.Save(Save);
            OnSaveUpdated?.Invoke();
            ShowToast("GM: 已解锁全部 4 个局外技能！");
        }

        public void TryAdWeaponTrial(int weaponId, Action onReady = null)
        {
            InitializeServices();
            if (weaponId < 0 || weaponId >= SaveData.PrimaryWeaponCount) return;
            if (!AdsEnabled)
            {
                ShowToast("广告服务暂不可用");
                return;
            }

            Ads.ShowRewardedAd("weapon_trial", success =>
            {
                if (!success) return;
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
            if (Save.GetTotalTalentGoldSpent() <= 0)
            {
                ShowToast("当前暂无已升级强化可重置");
                return;
            }
            if (!AdsEnabled)
            {
                ShowToast("广告服务暂不可用");
                return;
            }

            Ads.ShowRewardedAd("talent_reset", success =>
            {
                if (!success) return;
                int refund = Save.ResetAllTalentsAndRefund();
                Storage.Save(Save);
                if (Player != null)
                {
                    Player.Stats.Recalculate(Save);
                }

                Backend?.ReportAdReward("talent_reset", Backend.ActiveRunId, res =>
                {
                    if (res != null && res.code == 0 && res.data != null && res.data.save != null)
                    {
                        ApplyAuthoritativeSave(res.data.save);
                    }
                });

                OnSaveUpdated?.Invoke();
                ShowToast($"局外强化已重置！100% 返还 +{refund} 金币！");
                onDone?.Invoke();
            });
        }

        public void GmUnlockAllStages()
        {
            InitializeServices();
            _gmSandboxActive = true;
            Save.unlockedStage = SaveData.MaxStageCount;
            Storage.Save(Save);
            OnSaveUpdated?.Invoke();
            ShowToast("GM: 已解锁全部 5 关！");
        }

        public void GmAddGold(int amount)
        {
            InitializeServices();
            _gmSandboxActive = true;
            Save.gold = Mathf.Max(0, Save.gold + amount);
            Storage.Save(Save);
            OnSaveUpdated?.Invoke();
            ShowToast($"GM: 金币 +{amount}（当前 {Save.gold}）");
        }

        public void GmSwitchPrimaryWeapon(int weaponId)
        {
            InitializeServices();
            int clamped = Mathf.Clamp(weaponId, 0, SaveData.PrimaryWeaponCount - 1);
            PrimaryWeaponType picked = (PrimaryWeaponType)clamped;
            _gmSandboxActive = true;
            Save.AddOwnedWeapon(clamped);
            Save.equippedWeapon = clamped;
            Save.firstRunTrialDone = true;
            PendingAdTrialWeapon = null;
            ActivePrimaryWeapon = picked;
            Storage.Save(Save);
            Player?.SetEquippedWeaponVisual(picked);
            SoundManager.Instance?.PlayWeaponSwitch();
            OnSaveUpdated?.Invoke();
            ShowToast($"GM: 主武器切换为【{SaveData.GetPrimaryWeaponName(clamped)}】");
        }

        public void GmSummonBossNow()
        {
            if (State == GameState.Playing && Spawner != null)
            {
                Spawner.ForceSpawnBossNow();
                ShowToast("GM: 已立即召唤本关首领！");
            }
            else
            {
                ShowToast("GM: 仅可在战斗进行中召唤首领！");
            }
        }

        public void GmToggleGodMode()
        {
            GmGodMode = !GmGodMode;
            ShowToast(GmGodMode ? "GM: 无敌模式已开启！" : "GM: 无敌模式已关闭");
        }

        public void NotifyBossDefeated()
        {
            if (State == GameState.Victory) return;

            InitializeServices();
            Save.firstRunTrialDone = true;

            // Clear reward boosts RunGold for display/offline save, but is kept out of RunCollectedGold (server computes clearGold).
            if (CurrentStage != null && CurrentStage.clearGoldReward > 0)
            {
                float gainMult = 1f + Save.GetTalentLevel(TalentType.GoldGain) * 0.10f;
                int clearFinal = Mathf.Max(1, Mathf.RoundToInt(CurrentStage.clearGoldReward * gainMult));
                RunGold += clearFinal;
            }

            BankUnbankedRunGold();

            if (CurrentStage != null && Catalog != null)
            {
                int maxStage = Mathf.Max(1, Catalog.stages.Count);
                if (Save.unlockedStage <= CurrentStage.stageIndex)
                {
                    Save.unlockedStage = Mathf.Min(maxStage, CurrentStage.stageIndex + 1);
                }
            }

            Storage.Save(Save);
            SubmitRunFinish(true);
            CancelHitstop();
            SoundManager.Instance?.PlayVictory();
            if (Player != null)
            {
                VfxManager.Instance?.SpawnLevelUpNova(Player.transform.position);
            }
            Time.timeScale = 1f;
            SetState(GameState.Victory);
            string bossName = CurrentStage != null && CurrentStage.bossEnemy != null
                ? CurrentStage.bossEnemy.displayName
                : "首领";
            ShowToast($"通关成功！击败「{bossName}」");
        }

        public void ShowToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            OnToastMessage?.Invoke(msg);
        }

        private void BankUnbankedRunGold()
        {
            InitializeServices();
            int delta = RunGold - _runGoldBanked;
            if (delta > 0)
            {
                Save.gold += delta;
                _runGoldBanked += delta;
                Storage.Save(Save);
            }
        }

        private void SetState(GameState next)
        {
            State = next;
            if (SoundManager.Instance != null)
            {
                if (next == GameState.MainMenu)
                {
                    SoundManager.Instance.PlayBgm("bgm_menu", 0.30f);
                }
                else if (next == GameState.BossWarning)
                {
                    SoundManager.Instance.PlayBgm("bgm_boss", 0.36f);
                }
                else if (next == GameState.Playing)
                {
                    bool inBossFight = _bossWarningTriggered || (Spawner != null && Spawner.ActiveBoss != null && !Spawner.ActiveBoss.IsDead);
                    SoundManager.Instance.PlayBgm(inBossFight ? "bgm_boss" : "bgm_battle", inBossFight ? 0.36f : 0.32f);
                }
            }
            OnStateChanged?.Invoke(State);
        }

        public static GameCatalog BuildDefaultUrbanCatalog()
        {
            var catalog = ScriptableObject.CreateInstance<GameCatalog>();
            catalog.name = "GameCatalog";

            // --- 4 Urban Weapons (tuned for snappy 360-degree arena combat) ---
            var boba = CreateWeapon(
                "boba_gatling", "珍珠奶茶加特林",
                "360度自动瞄准最近目标高频连射珍珠弹，可叠加散射与穿透",
                WeaponType.BobaGatling, true, 5,
                0.36f, 18f, 6f, 0.05f, 16f, 1, 1, 0f, 1.8f, 13f,
                "全糖暴走机枪", "珍珠弹幕翻倍并贯穿全场，附带高额暴击冲击波",
                PassiveType.IcedAmericano,
                new Color(1.00f, 0.84f, 0.24f), new Color(1.00f, 0.28f, 0.62f), 0.42f);

            var soda = CreateWeapon(
                "soda_grenade", "碳酸汽水手雷",
                "360度抛投高压汽水罐，引爆范围冲击波并减速敌人",
                WeaponType.SodaGrenade, false, 5,
                1.90f, 34f, 11f, 0.06f, 10.5f, 1, 1, 2.5f, 2.5f, 11f,
                "超冰可乐炸弹", "巨幅霓虹爆炸并分裂3枚冰爽子雷，全场减速",
                PassiveType.MegaPowerBank,
                new Color(0.22f, 0.86f, 1.00f), new Color(0.18f, 0.46f, 1.00f), 0.52f);

            var skate = CreateWeapon(
                "neon_skateboard", "暴走霓虹滑板",
                "向周围发射旋转霓虹滑板贯穿怪群并回旋返程",
                WeaponType.NeonSkateboard, false, 5,
                2.15f, 28f, 9f, 0.06f, 12.0f, 1, 8, 0.7f, 2.8f, 11.5f,
                "烈焰回旋滑板", "超高速360度双程贯穿并在沿途留下霓虹烈焰环",
                PassiveType.LuckyKoi,
                new Color(1.00f, 0.28f, 0.74f), new Color(1.00f, 0.48f, 0.14f), 0.66f);

            var bolt = CreateWeapon(
                "powerbank_bolt", "共享充电宝落雷",
                "从天劈下高压霓虹闪电链，自动跳跃附近目标并短暂眩晕",
                WeaponType.PowerBankBolt, false, 5,
                1.75f, 36f, 12f, 0.06f, 22f, 1, 3, 1.6f, 1.2f, 13f,
                "超级快充天雷", "多道高压雷电连锁轰击，高额麻痹与爆发伤害",
                PassiveType.ShockproofCase,
                new Color(0.28f, 1.00f, 0.76f), new Color(0.96f, 1.00f, 0.24f), 0.54f);

            catalog.weapons.AddRange(new[] { boba, soda, skate, bolt });

            // --- 7 Urban Enemies ---
            var trashCan = CreateEnemy(
                "trash_can", "暴走垃圾桶", EnemyArchetype.Chaser, BossPatternType.None, false, 0f,
                30f, 2.3f, 9f, 0.52f, 0f, 10, 2,
                5.0f, 2.4f, 6.0f, 0.7f, 2.5f,
                PlaceholderShape.TrashCan, new Color(0.26f, 0.82f, 0.48f), new Color(0.96f, 0.98f, 1.00f), new Vector2(0.95f, 0.95f));

            var scooter = CreateEnemy(
                "runaway_scooter", "失控平衡车", EnemyArchetype.Runner, BossPatternType.None, false, 0f,
                22f, 4.0f, 10f, 0.48f, 0f, 12, 2,
                5.0f, 2.2f, 6.0f, 0.6f, 2.8f,
                PlaceholderShape.Scooter, new Color(0.20f, 0.84f, 1.00f), new Color(1.00f, 0.88f, 0.20f), new Vector2(0.90f, 0.90f));

            var deliveryBike = CreateEnemy(
                "delivery_bike", "横冲外卖电动车", EnemyArchetype.Charger, BossPatternType.None, false, 0f,
                44f, 2.7f, 15f, 0.58f, 0.2f, 18, 4,
                7.2f, 3.0f, 6.5f, 0.75f, 3.2f,
                PlaceholderShape.DeliveryBike, new Color(1.00f, 0.78f, 0.14f), new Color(1.00f, 0.34f, 0.18f), new Vector2(1.12f, 1.00f));

            var sodaCan = CreateEnemy(
                "soda_can_shooter", "易拉罐弹幕怪", EnemyArchetype.Shooter, BossPatternType.None, false, 0f,
                34f, 2.1f, 10f, 0.50f, 0.1f, 15, 3,
                7.4f, 1.85f, 6.2f, 0.7f, 2.5f,
                PlaceholderShape.TrashCan, new Color(0.98f, 0.24f, 0.34f), new Color(1.00f, 0.96f, 0.88f), new Vector2(0.88f, 0.92f));

            var adDrone = CreateEnemy(
                "ad_drone", "失控广告无人机", EnemyArchetype.Shooter, BossPatternType.None, true, 0f,
                38f, 2.5f, 11f, 0.52f, 0.15f, 18, 4,
                8.0f, 1.75f, 6.6f, 0.7f, 2.5f,
                PlaceholderShape.Drone, new Color(0.68f, 0.32f, 1.00f), new Color(0.20f, 0.98f, 1.00f), new Vector2(1.02f, 0.90f));

            var shieldBot = CreateEnemy(
                "shield_bot", "防暴盾牌机器保安", EnemyArchetype.Tank, BossPatternType.None, false, 0f,
                110f, 1.65f, 16f, 0.68f, 0.75f, 28, 6,
                5.5f, 2.6f, 6.0f, 0.8f, 2.4f,
                PlaceholderShape.ShieldBot, new Color(0.24f, 0.38f, 0.68f), new Color(1.00f, 0.74f, 0.18f), new Vector2(1.22f, 1.22f));

            var plushMinion = CreateEnemy(
                "plush_minion", "暴走抓机玩偶", EnemyArchetype.Runner, BossPatternType.None, false, 0f,
                18f, 3.6f, 8f, 0.40f, 0f, 6, 1,
                4.5f, 2.4f, 5.5f, 0.6f, 2.5f,
                PlaceholderShape.Circle, new Color(1.00f, 0.44f, 0.78f), new Color(1.00f, 0.94f, 0.82f), new Vector2(0.74f, 0.74f));

            // --- 3 Urban Bosses ---
            var bossClaw = CreateEnemy(
                "boss_claw_machine", "巨型抓娃娃机霸王", EnemyArchetype.Tank, BossPatternType.ClawMachine, false, 0f,
                950f, 1.75f, 22f, 1.25f, 0.95f, 120, 50,
                9.0f, 2.8f, 6.5f, 0.95f, 2.8f,
                PlaceholderShape.BossBox, new Color(1.00f, 0.38f, 0.68f), new Color(1.00f, 0.86f, 0.22f), new Vector2(2.3f, 2.4f));

            var bossBus = CreateEnemy(
                "boss_sightseeing_bus", "暴走双层观光巴士", EnemyArchetype.Charger, BossPatternType.SightseeingBus, false, 0f,
                1450f, 2.0f, 26f, 1.40f, 0.95f, 160, 70,
                10.0f, 2.6f, 7.2f, 1.0f, 3.6f,
                PlaceholderShape.BossBox, new Color(0.96f, 0.22f, 0.24f), new Color(1.00f, 0.84f, 0.20f), new Vector2(2.7f, 2.2f));

            var bossDj = CreateEnemy(
                "boss_neon_dj_mech", "巨型DJ音箱机甲", EnemyArchetype.Shooter, BossPatternType.NeonDjMech, false, 0f,
                2050f, 1.85f, 30f, 1.45f, 0.95f, 220, 100,
                10.5f, 2.4f, 7.4f, 0.9f, 3.2f,
                PlaceholderShape.BossBox, new Color(0.50f, 0.18f, 0.98f), new Color(0.18f, 0.98f, 1.00f), new Vector2(2.5f, 2.6f));

            catalog.enemies.AddRange(new[]
            {
                trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot, plushMinion,
                bossClaw, bossBus, bossDj
            });

            // --- 5 Urban & Wasteland Plaza Stages (15 progressive-HP waves each + Final Boss Wave) ---
            var stage1 = CreateStage(
                1, "深夜便利店夜市街", "暖黄路灯与15波递进失控怪潮",
                150f, 70f, 30f, 110,
                new Color(0.08f, 0.11f, 0.22f),
                new Color(0.18f, 0.22f, 0.38f),
                new Color(1.00f, 0.72f, 0.20f),
                new Color(0.17f, 0.19f, 0.26f),
                shieldBot, bossClaw, plushMinion,
                Build15ProgressiveWaves(1, 1.00f, trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot));

            var stage2 = CreateStage(
                2, "早高峰CBD商业广场", "玻璃幕墙与15波早高峰四向车流",
                160f, 75f, 32f, 170,
                new Color(0.16f, 0.32f, 0.54f),
                new Color(0.24f, 0.42f, 0.66f),
                new Color(0.18f, 0.92f, 1.00f),
                new Color(0.22f, 0.26f, 0.34f),
                shieldBot, bossBus, scooter,
                Build15ProgressiveWaves(2, 1.30f, trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot));

            var stage3 = CreateStage(
                3, "霓虹天台电音节", "赛博紫霓虹与15波音浪终局广场",
                170f, 80f, 30f, 240,
                new Color(0.11f, 0.05f, 0.24f),
                new Color(0.26f, 0.11f, 0.48f),
                new Color(1.00f, 0.22f, 0.78f),
                new Color(0.15f, 0.12f, 0.25f),
                shieldBot, bossDj, adDrone,
                Build15ProgressiveWaves(3, 1.70f, trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot));

            var stage4 = CreateStage(
                4, "狂沙荒野加油站", "炽烈沙暴、连环油桶与15波弹幕阵地",
                185f, 85f, 28f, 330,
                new Color(0.34f, 0.17f, 0.09f),
                new Color(0.56f, 0.28f, 0.13f),
                new Color(0.16f, 0.90f, 0.86f),
                new Color(0.32f, 0.22f, 0.16f),
                shieldBot, bossBus, deliveryBike,
                Build15ProgressiveWaves(4, 2.20f, trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot));

            var stage5 = CreateStage(
                5, "废土高速路障", "绯红落日废土与15波极限高压围剿",
                200f, 92f, 26f, 450,
                new Color(0.28f, 0.07f, 0.11f),
                new Color(0.48f, 0.14f, 0.16f),
                new Color(1.00f, 0.76f, 0.18f),
                new Color(0.22f, 0.15f, 0.16f),
                shieldBot, bossDj, adDrone,
                Build15ProgressiveWaves(5, 2.85f, trashCan, scooter, deliveryBike, sodaCan, adDrone, shieldBot));

            catalog.stages.AddRange(new[] { stage1, stage2, stage3, stage4, stage5 });
            BindResourcesArtToCatalog(catalog);
            return catalog;
        }

        private static List<WaveConfig> Build15ProgressiveWaves(
            int stageIndex,
            float stageBaseHp,
            EnemyConfig trashCan,
            EnemyConfig scooter,
            EnemyConfig deliveryBike,
            EnemyConfig sodaCan,
            EnemyConfig adDrone,
            EnemyConfig shieldBot)
        {
            float[] hpRamp =
            {
                1.00f, 1.12f, 1.26f, 1.42f, 1.60f,
                1.80f, 2.02f, 2.28f, 2.56f, 2.88f,
                3.22f, 3.60f, 4.02f, 4.48f, 5.00f
            };
            int[] baseCounts = { 8, 10, 11, 13, 14, 16, 17, 19, 20, 22, 24, 25, 27, 29, 32 };
            string[] waveTitles =
            {
                "街头先遣", "路口骚动", "滑板突袭", "弹幕初现", "精英压境",
                "车流失控", "空中警戒", "铁盾推进", "四面合围", "狂暴精英",
                "重甲洪流", "密集火力", "高压围剿", "终局前哨", "极限狂潮"
            };

            var waves = new List<WaveConfig>(15);
            for (int w = 0; w < 15; w++)
            {
                float progress = w / 14f;
                float interval = Mathf.Lerp(0.68f, 0.28f, progress);
                int perTick = w < 5 ? 2 : (w < 11 ? 3 : 4);
                int totalCount = baseCounts[w] + (stageIndex - 1) * 2;
                float hpMult = stageBaseHp * hpRamp[w];
                float ambush = Mathf.Lerp(0.20f, 0.50f, progress);

                var entries = new List<(EnemyConfig enemy, float weight)>();
                float rangedBoost = stageIndex >= 3 ? 0.6f : 0f;
                float heavyBoost = stageIndex >= 4 ? 0.5f : 0f;

                if (w < 3)
                {
                    entries.Add((trashCan, 2.4f));
                    entries.Add((scooter, 1.5f));
                    entries.Add((sodaCan, 1.4f + rangedBoost));
                    if (w >= 2 || stageIndex >= 2) entries.Add((adDrone, 1.2f + rangedBoost));
                }
                else if (w < 7)
                {
                    entries.Add((trashCan, 1.5f));
                    entries.Add((scooter, 1.7f));
                    entries.Add((sodaCan, 2.0f + rangedBoost));
                    entries.Add((adDrone, 1.8f + rangedBoost));
                    entries.Add((deliveryBike, 1.3f + heavyBoost));
                    if (w >= 5) entries.Add((shieldBot, 0.7f + heavyBoost));
                }
                else if (w < 11)
                {
                    entries.Add((scooter, 1.7f));
                    entries.Add((sodaCan, 2.3f + rangedBoost));
                    entries.Add((adDrone, 2.3f + rangedBoost));
                    entries.Add((deliveryBike, 1.9f + heavyBoost));
                    entries.Add((shieldBot, 1.3f + heavyBoost));
                }
                else
                {
                    entries.Add((scooter, 1.6f));
                    entries.Add((sodaCan, 2.5f + rangedBoost));
                    entries.Add((adDrone, 2.8f + rangedBoost));
                    entries.Add((deliveryBike, 2.4f + heavyBoost));
                    entries.Add((shieldBot, 2.0f + heavyBoost));
                }

                waves.Add(CreateWave(
                    waveTitles[w],
                    w * 12f,
                    (w + 1) * 12f,
                    interval,
                    perTick,
                    totalCount,
                    ambush,
                    hpMult,
                    entries.ToArray()));
            }
            return waves;
        }

        private static WeaponConfig CreateWeapon(
            string id, string displayName, string desc, WeaponType type, bool isMain, int maxLv,
            float cd, float dmg, float dmgPerLv, float cdRedPerLv, float speed, int count, int pierce,
            float splash, float kb, float range, string evoName, string evoDesc, PassiveType reqPassive,
            Color col, Color evoCol, float scale)
        {
            var cfg = ScriptableObject.CreateInstance<WeaponConfig>();
            cfg.name = id;
            cfg.id = id;
            cfg.displayName = displayName;
            cfg.description = desc;
            cfg.weaponType = type;
            cfg.isMainWeapon = isMain;
            cfg.maxLevel = maxLv;
            cfg.baseCooldown = cd;
            cfg.baseDamage = dmg;
            cfg.damagePerLevel = dmgPerLv;
            cfg.cooldownReductionPerLevel = cdRedPerLv;
            cfg.projectileSpeed = speed;
            cfg.baseProjectileCount = count;
            cfg.basePierce = pierce;
            cfg.splashRadius = splash;
            cfg.knockback = kb;
            cfg.range = range;
            cfg.evolvedName = evoName;
            cfg.evolvedDescription = evoDesc;
            cfg.requiredPassive = reqPassive;
            cfg.projectileColor = col;
            cfg.evolvedColor = evoCol;
            cfg.projectileScale = scale;
            return cfg;
        }

        private static EnemyConfig CreateEnemy(
            string id, string displayName, EnemyArchetype archetype, BossPatternType bossPattern,
            bool isFlying, float hoverHeight, float hp, float speed, float contactDmg, float hitRadius,
            float kbRes, int exp, int gold, float atkRange, float atkCd, float projSpeed,
            float chargeTelegraph, float chargeMult, PlaceholderShape shape, Color body, Color accent, Vector2 scale)
        {
            var cfg = ScriptableObject.CreateInstance<EnemyConfig>();
            cfg.name = id;
            cfg.id = id;
            cfg.displayName = displayName;
            cfg.archetype = archetype;
            cfg.bossPattern = bossPattern;
            cfg.isFlying = isFlying;
            cfg.hoverHeight = hoverHeight;
            cfg.maxHp = hp;
            cfg.moveSpeed = speed;
            cfg.contactDamage = contactDmg;
            cfg.hitRadius = hitRadius;
            cfg.knockbackResistance = kbRes;
            cfg.expValue = exp;
            cfg.goldValue = gold;
            cfg.attackRange = atkRange;
            cfg.attackCooldown = atkCd;
            cfg.projectileSpeed = projSpeed;
            cfg.chargeTelegraphSeconds = chargeTelegraph;
            cfg.chargeSpeedMultiplier = chargeMult;
            cfg.shape = shape;
            cfg.bodyColor = body;
            cfg.accentColor = accent;
            cfg.visualScale = scale;
            return cfg;
        }

        private static StageConfig CreateStage(
            int index, string stageName, string subtitle, float duration, float eliteTime,
            float supplyInterval, int clearGold, Color sky, Color skyline, Color accent, Color road,
            EnemyConfig elite, EnemyConfig boss, EnemyConfig bossMinion, List<WaveConfig> waves)
        {
            var cfg = ScriptableObject.CreateInstance<StageConfig>();
            cfg.name = $"Stage_{index}";
            cfg.stageIndex = index;
            cfg.stageName = stageName;
            cfg.subtitle = subtitle;
            cfg.durationSeconds = duration;
            cfg.eliteSpawnTime = eliteTime;
            cfg.supplyDropInterval = supplyInterval;
            cfg.clearGoldReward = clearGold;
            cfg.skyTopColor = sky;
            cfg.skylineColor = skyline;
            cfg.shopAccentColor = accent;
            cfg.roadColor = road;
            cfg.midEliteEnemy = elite;
            cfg.bossEnemy = boss;
            cfg.bossMinionEnemy = bossMinion;
            cfg.waves = waves;
            return cfg;
        }

        private static WaveConfig CreateWave(
            string waveName, float start, float end, float interval, int countPerTick, int totalCount,
            float leftAmbush, float hpMult, params (EnemyConfig enemy, float weight)[] entries)
        {
            var w = new WaveConfig
            {
                waveName = waveName,
                startTime = start,
                endTime = end,
                spawnInterval = interval,
                spawnCountPerTick = countPerTick,
                totalEnemyCount = totalCount,
                leftAmbushChance = leftAmbush,
                hpMultiplier = hpMult,
                entries = new List<WaveEntry>()
            };

            for (int i = 0; i < entries.Length; i++)
            {
                w.entries.Add(new WaveEntry
                {
                    enemy = entries[i].enemy,
                    weight = entries[i].weight
                });
            }

            return w;
        }
    }
}
