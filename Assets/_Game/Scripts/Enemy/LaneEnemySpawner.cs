using System;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Drives 360-degree all-four-sides perimeter enemy spawning, periodic 360-degree surround ring bursts,
    /// mid-stage elite, arena airdrop supply crates, Boss encounter, and WeChat-friendly 80-orb EXP merge cap.
    /// </summary>
    public class LaneEnemySpawner : MonoBehaviour
    {
        private const int MaxActiveNormalEnemies = 52;
        private const int MaxActiveExpOrbs = 80;
        private const float SurroundBurstInterval = 35f;

        private readonly List<EnemyBase> _activeEnemies = new List<EnemyBase>();
        private readonly List<ExpOrb> _activeOrbs = new List<ExpOrb>();
        private readonly List<SupplyCrate> _activeCrates = new List<SupplyCrate>();
        private readonly List<OilBarrel> _activeBarrels = new List<OilBarrel>();

        private StageConfig _stage;
        private float _waveSpawnTimer;
        private float _supplyTimer;
        private float _barrelTimer;
        private float _surroundTimer;
        private bool _eliteWave5Spawned;
        private bool _eliteWave10Spawned;
        private bool _bossSpawned;
        private bool _inWaveTransition;
        private float _waveTransitionTimer;

        public IReadOnlyList<EnemyBase> ActiveEnemies => _activeEnemies;
        public BossController ActiveBoss { get; private set; }
        public int CurrentWaveNumber { get; private set; } = 1;
        public int TotalWaves { get; private set; } = 15;
        public int WaveSpawnedCount { get; private set; }
        public int WaveTargetCount { get; private set; }
        public int WaveRemainingEnemies { get; private set; }
        public bool IsBossWave { get; private set; }
        public string CurrentWaveName { get; private set; } = string.Empty;

        public void BeginStage(StageConfig stage)
        {
            ClearAll();
            _stage = stage;
            _waveSpawnTimer = 0.25f;
            _eliteWave5Spawned = false;
            _eliteWave10Spawned = false;
            _bossSpawned = false;
            _inWaveTransition = false;
            _waveTransitionTimer = 0f;

            TotalWaves = stage != null && stage.waves != null && stage.waves.Count > 0 ? stage.waves.Count : 15;
            CurrentWaveNumber = 1;
            IsBossWave = false;
            WaveSpawnedCount = 0;
            WaveConfig firstWave = GetWaveByNumber(1);
            WaveTargetCount = firstWave != null && firstWave.totalEnemyCount > 0 ? firstWave.totalEnemyCount : 8;
            CurrentWaveName = firstWave != null && !string.IsNullOrEmpty(firstWave.waveName) ? firstWave.waveName : "第1波";
            WaveRemainingEnemies = WaveTargetCount;

            float radarMult = GetRadarIntervalMultiplier();
            _supplyTimer = stage != null ? Mathf.Max(8f, stage.supplyDropInterval * 0.65f * radarMult) : 25f;
            _surroundTimer = SurroundBurstInterval;

            bool isWasteland = stage != null && stage.stageIndex >= 4;
            _barrelTimer = (isWasteland ? 13f : 28f) * radarMult;
            if (isWasteland)
            {
                SpawnOilBarrel(new Vector3(UnityEngine.Random.Range(-5.6f, -2.6f), UnityEngine.Random.Range(-2.0f, 2.2f), 0f));
                SpawnOilBarrel(new Vector3(UnityEngine.Random.Range(2.6f, 5.6f), UnityEngine.Random.Range(-2.2f, 2.0f), 0f));
            }
        }

        public void ClearAll()
        {
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                if (_activeEnemies[i] != null)
                {
                    _activeEnemies[i].DespawnSilently();
                }
            }
            _activeEnemies.Clear();

            if (ActiveBoss != null)
            {
                ActiveBoss.DespawnSilently();
                ActiveBoss = null;
            }

            for (int i = _activeOrbs.Count - 1; i >= 0; i--)
            {
                if (_activeOrbs[i] != null)
                {
                    _activeOrbs[i].ReleaseNow();
                }
            }
            _activeOrbs.Clear();

            for (int i = _activeCrates.Count - 1; i >= 0; i--)
            {
                if (_activeCrates[i] != null)
                {
                    _activeCrates[i].ReleaseNow();
                }
            }
            _activeCrates.Clear();

            for (int i = _activeBarrels.Count - 1; i >= 0; i--)
            {
                if (_activeBarrels[i] != null)
                {
                    _activeBarrels[i].ReleaseNow();
                }
            }
            _activeBarrels.Clear();

            Projectile.ClearAll();
            TelegraphZone.CancelAll();
            VfxManager.Instance?.ClearAll();
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || _stage == null || gm.State != GameState.Playing)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            // 1. Periodic airdrop supply crate inside reachable plaza interior.
            float radarMult = GetRadarIntervalMultiplier();
            if (_stage.supplyDropInterval > 0f)
            {
                _supplyTimer -= dt;
                if (_supplyTimer <= 0f)
                {
                    _supplyTimer = Mathf.Max(8f, _stage.supplyDropInterval * radarMult);
                    float dropX = UnityEngine.Random.Range(GameManager.ArenaMinX + 1.6f, GameManager.ArenaMaxX - 1.6f);
                    float dropY = UnityEngine.Random.Range(GameManager.ArenaMinY + 1.3f, GameManager.ArenaMaxY - 1.3f);
                    SpawnSupplyCrate(new Vector3(dropX, dropY, 0f), null);
                }
            }

            // 1b. Periodic explodable OilBarrel spawn (wasteland stages 4-5 have dense barrels).
            bool isWasteland = _stage.stageIndex >= 4;
            int maxBarrels = isWasteland ? 5 : 2;
            float baseBarrelInterval = isWasteland ? 13f : 28f;
            _barrelTimer -= dt;
            if (_barrelTimer <= 0f)
            {
                _barrelTimer = Mathf.Max(5f, baseBarrelInterval * radarMult);
                if (_activeBarrels.Count < maxBarrels)
                {
                    Vector3 barrelPos = PickInteriorSpawnPosAwayFromPlayer(gm);
                    SpawnOilBarrel(barrelPos);
                }
            }

            // 2. Mid-stage Elites on Wave 5 and Wave 10 (each drops LuckyBlindBox on kill).
            if (!IsBossWave && _stage.midEliteEnemy != null)
            {
                if (!_eliteWave5Spawned && CurrentWaveNumber >= 5 && WaveSpawnedCount >= Mathf.Max(3, WaveTargetCount / 3))
                {
                    _eliteWave5Spawned = true;
                    WaveConfig curW = GetWaveByNumber(CurrentWaveNumber);
                    float eliteHp = Mathf.Max(2.6f, (curW != null ? curW.hpMultiplier : 1.6f) * 2.2f);
                    Vector3 elitePos = ComputePerimeterSpawnPos();
                    SpawnEnemyInternal(_stage.midEliteEnemy, elitePos, eliteHp, true);
                    VfxManager.Instance?.SpawnShockwave(elitePos, 2.4f, new Color(1f, 0.82f, 0.16f), 0.4f);
                    gm.ShowToast($"第5波精英【{_stage.midEliteEnemy.displayName}】出没！击败掉落幸运盲盒！");
                }
                else if (!_eliteWave10Spawned && CurrentWaveNumber >= 10 && WaveSpawnedCount >= Mathf.Max(4, WaveTargetCount / 3))
                {
                    _eliteWave10Spawned = true;
                    WaveConfig curW = GetWaveByNumber(CurrentWaveNumber);
                    float eliteHp = Mathf.Max(4.2f, (curW != null ? curW.hpMultiplier : 2.88f) * 2.3f);
                    Vector3 elitePos = ComputePerimeterSpawnPos();
                    SpawnEnemyInternal(_stage.midEliteEnemy, elitePos, eliteHp, true);
                    VfxManager.Instance?.SpawnShockwave(elitePos, 2.8f, new Color(1f, 0.48f, 0.16f), 0.42f);
                    gm.ShowToast($"第10波强敌【{_stage.midEliteEnemy.displayName}】突袭！击败掉落幸运盲盒！");
                }
            }

            // 3. Wave progression mode (no countdown timer): clear all enemies in each wave -> Boss wave!
            if (!IsBossWave)
            {
                if (_inWaveTransition)
                {
                    WaveRemainingEnemies = 0;
                    _waveTransitionTimer -= dt;
                    if (_waveTransitionTimer <= 0f)
                    {
                        _inWaveTransition = false;
                        CurrentWaveNumber = Mathf.Min(TotalWaves, CurrentWaveNumber + 1);
                        WaveSpawnedCount = 0;
                        WaveConfig nextWave = GetWaveByNumber(CurrentWaveNumber);
                        WaveTargetCount = nextWave != null && nextWave.totalEnemyCount > 0 ? nextWave.totalEnemyCount : 24;
                        CurrentWaveName = nextWave != null && !string.IsNullOrEmpty(nextWave.waveName)
                            ? nextWave.waveName
                            : $"第{CurrentWaveNumber}波";
                        _waveSpawnTimer = 0.25f;
                        gm.ShowToast($"第 {CurrentWaveNumber}/{TotalWaves} 波：{CurrentWaveName}！");
                    }
                    return;
                }

                // Periodic 360-degree Surround Ring burst (capped to remaining wave quota).
                if (WaveSpawnedCount < WaveTargetCount)
                {
                    _surroundTimer -= dt;
                    if (_surroundTimer <= 0f)
                    {
                        _surroundTimer = SurroundBurstInterval;
                        TriggerSurroundRingBurst(gm);
                    }
                }

                // Continuous 4-side perimeter spawning up to WaveTargetCount.
                WaveConfig wave = GetWaveByNumber(CurrentWaveNumber);
                if (WaveSpawnedCount < WaveTargetCount)
                {
                    _waveSpawnTimer -= dt;
                    if (_waveSpawnTimer <= 0f)
                    {
                        if (wave != null && wave.entries != null && wave.entries.Count > 0)
                        {
                            _waveSpawnTimer = Mathf.Max(0.25f, wave.spawnInterval);
                            int count = Mathf.Max(1, wave.spawnCountPerTick);
                            for (int i = 0; i < count && WaveSpawnedCount < WaveTargetCount; i++)
                            {
                                if (CountNormalEnemies() >= MaxActiveNormalEnemies)
                                {
                                    break;
                                }
                                EnemyConfig picked = PickWeightedEnemy(wave.entries);
                                if (picked != null)
                                {
                                    Vector3 pos = ComputePerimeterSpawnPos();
                                    SpawnEnemyInternal(picked, pos, Mathf.Max(0.2f, wave.hpMultiplier), false);
                                    WaveSpawnedCount++;
                                }
                            }
                        }
                        else
                        {
                            _waveSpawnTimer = 0.8f;
                        }
                    }
                }

                int aliveNormal = CountNormalEnemies();
                WaveRemainingEnemies = Mathf.Max(0, (WaveTargetCount - WaveSpawnedCount) + aliveNormal);

                if (WaveSpawnedCount >= WaveTargetCount && aliveNormal == 0)
                {
                    Vector3 playerPos = gm.Player != null ? gm.Player.transform.position : Vector3.zero;
                    VfxManager.Instance?.SpawnShockwave(playerPos, 5.2f, new Color(0.26f, 0.96f, 1f), 0.40f);
                    SoundManager.Instance?.PlayLevelUp();

                    if (CurrentWaveNumber < TotalWaves)
                    {
                        gm.ShowToast($"第 {CurrentWaveNumber} 波清剿完成！");
                        if (CurrentWaveNumber == 4 || CurrentWaveNumber == 8 || CurrentWaveNumber == 12)
                        {
                            Vector3 dropPos = PickInteriorSpawnPosAwayFromPlayer(gm);
                            SpawnSupplyCrate(dropPos, null);
                        }
                        _inWaveTransition = true;
                        _waveTransitionTimer = 0.85f;
                    }
                    else
                    {
                        IsBossWave = true;
                        CurrentWaveName = "最终首领";
                        WaveRemainingEnemies = 1;
                        if (!_bossSpawned && _stage.bossEnemy != null)
                        {
                            _bossSpawned = true;
                            SpawnBoss(_stage.bossEnemy);
                        }
                    }
                }
            }
            else
            {
                WaveRemainingEnemies = (ActiveBoss != null && !ActiveBoss.IsDead) ? 1 : 0;

                // Light trickle of enemies during boss fight.
                _waveSpawnTimer -= dt;
                if (_waveSpawnTimer <= 0f)
                {
                    WaveConfig lastWave = GetWaveByNumber(TotalWaves);
                    if (lastWave != null && lastWave.entries != null && lastWave.entries.Count > 0)
                    {
                        _waveSpawnTimer = Mathf.Max(0.25f, lastWave.spawnInterval) * 2.8f;
                        if (CountNormalEnemies() < MaxActiveNormalEnemies)
                        {
                            EnemyConfig picked = PickWeightedEnemy(lastWave.entries);
                            if (picked != null)
                            {
                                SpawnEnemyInternal(picked, ComputePerimeterSpawnPos(), Mathf.Max(0.2f, lastWave.hpMultiplier), false);
                            }
                        }
                    }
                    else
                    {
                        _waveSpawnTimer = 2.0f;
                    }
                }
            }
        }

        private void TriggerSurroundRingBurst(GameManager gm)
        {
            WaveConfig wave = GetWaveByNumber(CurrentWaveNumber);
            if (wave == null || wave.entries == null || wave.entries.Count == 0)
            {
                return;
            }

            int remainingQuota = Mathf.Max(0, WaveTargetCount - WaveSpawnedCount);
            int ringCount = Mathf.Min(12, remainingQuota);
            if (ringCount <= 0)
            {
                return;
            }

            float rx = (GameManager.ArenaMaxX - GameManager.ArenaMinX) * 0.5f + 0.7f;
            float ry = (GameManager.ArenaMaxY - GameManager.ArenaMinY) * 0.5f + 0.7f;
            float cx = (GameManager.ArenaMinX + GameManager.ArenaMaxX) * 0.5f;
            float cy = (GameManager.ArenaMinY + GameManager.ArenaMaxY) * 0.5f;

            for (int i = 0; i < ringCount; i++)
            {
                if (CountNormalEnemies() >= MaxActiveNormalEnemies + 8)
                {
                    break;
                }

                EnemyConfig picked = PickWeightedEnemy(wave.entries);
                if (picked == null)
                {
                    continue;
                }

                float rad = (i * (360f / ringCount)) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(cx + Mathf.Cos(rad) * rx, cy + Mathf.Sin(rad) * ry, 0f);
                SpawnEnemyInternal(picked, pos, Mathf.Max(0.2f, wave.hpMultiplier), false);
                WaveSpawnedCount++;
            }

            Vector3 playerPos = gm.Player != null ? gm.Player.transform.position : Vector3.zero;
            VfxManager.Instance?.SpawnShockwave(playerPos, 6.5f, new Color(1f, 0.34f, 0.42f), 0.45f);
            gm.ShowToast("四面八方怪潮围攻！注意走位闪避！");
        }

        public EnemyBase FindNearestEnemy(Vector3 pos, float maxRange)
        {
            EnemyBase best = null;
            float bestDistSqr = maxRange * maxRange;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyBase e = _activeEnemies[i];
                if (e == null || e.IsDead)
                {
                    continue;
                }

                float d2 = ((Vector2)e.transform.position - (Vector2)pos).sqrMagnitude;
                if (d2 <= bestDistSqr)
                {
                    bestDistSqr = d2;
                    best = e;
                }
            }

            return best;
        }

        public EnemyBase FindRandomEnemy(Vector3 pos, float maxRange)
        {
            float maxRangeSqr = maxRange * maxRange;
            EnemyBase chosen = null;
            int validCount = 0;

            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyBase e = _activeEnemies[i];
                if (e == null || e.IsDead)
                {
                    continue;
                }

                float d2 = ((Vector2)e.transform.position - (Vector2)pos).sqrMagnitude;
                if (d2 <= maxRangeSqr)
                {
                    validCount++;
                    if (UnityEngine.Random.Range(0, validCount) == 0)
                    {
                        chosen = e;
                    }
                }
            }

            return chosen;
        }

        public void ClearNormalEnemies()
        {
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
            {
                EnemyBase e = _activeEnemies[i];
                if (e != null && !e.IsDead && !e.IsBoss)
                {
                    e.ForceKillByScreenClear();
                }
            }
        }

        public EnemyBase SpawnMinion(EnemyConfig config, Vector3 pos, float hpMult)
        {
            if (config == null || CountNormalEnemies() >= MaxActiveNormalEnemies + 8)
            {
                return null;
            }
            return SpawnEnemyInternal(config, pos, hpMult, false);
        }

        public void SpawnExpOrb(Vector3 pos, int exp, int gold)
        {
            if (exp <= 0 && gold <= 0)
            {
                return;
            }

            if (_activeOrbs.Count >= MaxActiveExpOrbs)
            {
                ExpOrb nearest = null;
                float bestDistSqr = float.MaxValue;
                for (int i = 0; i < _activeOrbs.Count; i++)
                {
                    ExpOrb o = _activeOrbs[i];
                    if (o == null)
                    {
                        continue;
                    }
                    float d2 = ((Vector2)o.transform.position - (Vector2)pos).sqrMagnitude;
                    if (d2 < bestDistSqr)
                    {
                        bestDistSqr = d2;
                        nearest = o;
                    }
                }

                if (nearest != null)
                {
                    nearest.MergeValue(exp, gold);
                    return;
                }
            }

            ExpOrb orb = PoolManager.Instance != null
                ? PoolManager.Instance.Get<ExpOrb>(ExpOrb.PoolKey, CreateExpOrb)
                : CreateExpOrb();
            orb.Init(pos, exp, gold, this);
            if (!_activeOrbs.Contains(orb))
            {
                _activeOrbs.Add(orb);
            }
        }

        public void SpawnSupplyCrate(Vector3 pos, SupplyDropKind? fixedKind = null)
        {
            SupplyDropKind kind = fixedKind ?? RollRandomSupplyKind();
            SupplyCrate crate = PoolManager.Instance != null
                ? PoolManager.Instance.Get<SupplyCrate>(SupplyCrate.PoolKey, CreateSupplyCrate)
                : CreateSupplyCrate();
            crate.Init(pos, kind, this);
            if (!_activeCrates.Contains(crate))
            {
                _activeCrates.Add(crate);
            }
        }

        public void SpawnOilBarrel(Vector3 pos)
        {
            OilBarrel barrel = PoolManager.Instance != null
                ? PoolManager.Instance.Get<OilBarrel>(OilBarrel.PoolKey, CreateOilBarrel)
                : CreateOilBarrel();
            barrel.Init(pos, this);
            if (!_activeBarrels.Contains(barrel))
            {
                _activeBarrels.Add(barrel);
            }
        }

        public void ForceSpawnBossNow()
        {
            if (_stage == null || _stage.bossEnemy == null || ActiveBoss != null)
            {
                return;
            }
            IsBossWave = true;
            CurrentWaveName = "最终首领";
            WaveRemainingEnemies = 1;
            _bossSpawned = true;
            SpawnBoss(_stage.bossEnemy);
        }

        public void SpawnEnemyShot(
            Vector3 pos,
            Vector2 velocity,
            float damage,
            Color color,
            float radius = 0.25f,
            EnemyShotVisualKind visualKind = EnemyShotVisualKind.Default)
        {
            Projectile.SpawnEnemyShot(pos, velocity, damage, color, radius, 6f, visualKind);
        }

        public TelegraphZone SpawnTelegraph(
            Vector3 pos,
            Vector2 size,
            float duration,
            Action onComplete,
            float rotationDeg = 0f,
            bool isCircle = false)
        {
            return TelegraphZone.Spawn(pos, size, duration, onComplete, rotationDeg, isCircle);
        }

        internal void OnEnemyDied(EnemyBase enemy)
        {
            _activeEnemies.Remove(enemy);
            if (ActiveBoss == enemy)
            {
                ActiveBoss = null;
            }
        }

        internal void UnregisterExpOrb(ExpOrb orb)
        {
            _activeOrbs.Remove(orb);
        }

        internal void UnregisterSupplyCrate(SupplyCrate crate)
        {
            _activeCrates.Remove(crate);
        }

        internal void UnregisterOilBarrel(OilBarrel barrel)
        {
            _activeBarrels.Remove(barrel);
        }

        private float GetRadarIntervalMultiplier()
        {
            GameManager gm = GameManager.Instance;
            int radarLv = gm != null && gm.Save != null ? gm.Save.GetTalentLevel(TalentType.Radar) : 0;
            return Mathf.Max(0.45f, 1f - radarLv * 0.10f);
        }

        private void GetStageDifficultyScale(out float speedMult, out float dmgMult)
        {
            int stageIndex = _stage != null ? Mathf.Max(1, _stage.stageIndex) : 1;
            speedMult = 1f + (stageIndex - 1) * 0.07f;
            dmgMult = 1f + (stageIndex - 1) * 0.22f;
        }

        private float GetStageBossHpMultiplier()
        {
            int stageIndex = _stage != null ? Mathf.Max(1, _stage.stageIndex) : 1;
            switch (stageIndex)
            {
                case 1: return 1.15f;
                case 2: return 1.65f;
                case 3: return 2.35f;
                case 4: return 3.30f;
                case 5: return 4.50f;
                default: return 1.15f + (stageIndex - 1) * 0.85f;
            }
        }

        private static Vector3 PickInteriorSpawnPosAwayFromPlayer(GameManager gm)
        {
            Vector3 playerPos = gm != null && gm.Player != null ? gm.Player.transform.position : Vector3.zero;
            Vector3 best = Vector3.zero;
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float x = UnityEngine.Random.Range(GameManager.ArenaMinX + 1.8f, GameManager.ArenaMaxX - 1.8f);
                float y = UnityEngine.Random.Range(GameManager.ArenaMinY + 1.4f, GameManager.ArenaMaxY - 1.4f);
                best = new Vector3(x, y, 0f);
                if (((Vector2)best - (Vector2)playerPos).sqrMagnitude >= 2.2f * 2.2f)
                {
                    break;
                }
            }
            return best;
        }

        private EnemyBase SpawnEnemyInternal(EnemyConfig config, Vector3 pos, float hpMult, bool isElite)
        {
            EnemyBase enemy = PoolManager.Instance != null
                ? PoolManager.Instance.Get<EnemyBase>(EnemyBase.PoolKey, CreateNormalEnemy)
                : CreateNormalEnemy();
            enemy.Init(config, hpMult, isElite, pos);
            GetStageDifficultyScale(out float speedMult, out float dmgMult);
            enemy.SetStageDifficultyScale(speedMult, dmgMult);
            if (!_activeEnemies.Contains(enemy))
            {
                _activeEnemies.Add(enemy);
            }
            return enemy;
        }

        private void SpawnBoss(EnemyConfig bossConfig)
        {
            if (ActiveBoss != null)
            {
                return;
            }

            GameManager gm = GameManager.Instance;
            Vector3 playerPos = gm != null && gm.Player != null ? gm.Player.transform.position : Vector3.zero;
            float spawnX = playerPos.x >= 0f ? GameManager.ArenaMinX + 2.0f : GameManager.ArenaMaxX - 2.0f;
            float spawnY = playerPos.y >= 0f ? GameManager.ArenaMinY + 1.6f : GameManager.ArenaMaxY - 1.6f;
            Vector3 bossPos = new Vector3(spawnX, spawnY, 0f);

            GameObject bossGo = new GameObject("Boss_" + bossConfig.id);
            BossController boss = bossGo.AddComponent<BossController>();
            float bossHpMult = GetStageBossHpMultiplier();
            GetStageDifficultyScale(out float speedMult, out float dmgMult);
            boss.Init(bossConfig, bossHpMult, false, bossPos);
            boss.SetStageDifficultyScale(speedMult, dmgMult);

            ActiveBoss = boss;
            _activeEnemies.Add(boss);

            VfxManager.Instance?.SpawnShockwave(bossPos, 4.2f, new Color(1f, 0.24f, 0.34f), 0.5f);
            VfxManager.Instance?.SpawnBurstSparks(bossPos, new Color(1f, 0.35f, 0.24f), 16, 7.5f, 0.45f);

            if (gm != null)
            {
                gm.ShowToast($"BOSS降临：{bossConfig.displayName}！");
                if (gm.CameraRig != null)
                {
                    gm.CameraRig.Shake(0.38f, 0.45f);
                }
            }
        }

        /// <summary>
        /// Spawns randomly just outside all 4 edges (Top / Bottom / Left / Right) of the fixed 16:9 plaza arena.
        /// </summary>
        private Vector3 ComputePerimeterSpawnPos()
        {
            int side = UnityEngine.Random.Range(0, 4);
            float pad = 1.05f;
            float x;
            float y;

            switch (side)
            {
                case 0: // Top
                    x = UnityEngine.Random.Range(GameManager.ArenaMinX, GameManager.ArenaMaxX);
                    y = GameManager.ArenaMaxY + pad;
                    break;
                case 1: // Bottom
                    x = UnityEngine.Random.Range(GameManager.ArenaMinX, GameManager.ArenaMaxX);
                    y = GameManager.ArenaMinY - pad;
                    break;
                case 2: // Left
                    x = GameManager.ArenaMinX - pad;
                    y = UnityEngine.Random.Range(GameManager.ArenaMinY, GameManager.ArenaMaxY);
                    break;
                default: // Right
                    x = GameManager.ArenaMaxX + pad;
                    y = UnityEngine.Random.Range(GameManager.ArenaMinY, GameManager.ArenaMaxY);
                    break;
            }

            return new Vector3(x, y, 0f);
        }

        private WaveConfig GetWaveByNumber(int waveNumber)
        {
            if (_stage == null || _stage.waves == null || _stage.waves.Count == 0)
            {
                return null;
            }

            int idx = Mathf.Clamp(waveNumber - 1, 0, _stage.waves.Count - 1);
            return _stage.waves[idx];
        }

        private static EnemyConfig PickWeightedEnemy(List<WaveEntry> entries)
        {
            float totalWeight = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] != null && entries[i].enemy != null && entries[i].weight > 0f)
                {
                    totalWeight += entries[i].weight;
                }
            }

            if (totalWeight <= 0f)
            {
                return null;
            }

            float roll = UnityEngine.Random.Range(0f, totalWeight);
            float acc = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                WaveEntry e = entries[i];
                if (e == null || e.enemy == null || e.weight <= 0f)
                {
                    continue;
                }
                acc += e.weight;
                if (roll <= acc)
                {
                    return e.enemy;
                }
            }

            return entries[entries.Count - 1].enemy;
        }

        private int CountNormalEnemies()
        {
            int count = 0;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                if (_activeEnemies[i] != null && !_activeEnemies[i].IsDead && !_activeEnemies[i].IsBoss)
                {
                    count++;
                }
            }
            return count;
        }

        private static SupplyDropKind RollRandomSupplyKind()
        {
            float r = UnityEngine.Random.value;
            if (r < 0.24f) return SupplyDropKind.PancakeHeal;
            if (r < 0.48f) return SupplyDropKind.RapidFireDrink;
            if (r < 0.68f) return SupplyDropKind.ScreenClearSpeaker;
            if (r < 0.86f) return SupplyDropKind.MagnetPulse;
            return SupplyDropKind.LuckyBlindBox;
        }

        private static EnemyBase CreateNormalEnemy()
        {
            GameObject go = new GameObject("Enemy");
            return go.AddComponent<EnemyBase>();
        }

        private static ExpOrb CreateExpOrb()
        {
            GameObject go = new GameObject("ExpOrb");
            return go.AddComponent<ExpOrb>();
        }

        private static SupplyCrate CreateSupplyCrate()
        {
            GameObject go = new GameObject("SupplyCrate");
            return go.AddComponent<SupplyCrate>();
        }

        private static OilBarrel CreateOilBarrel()
        {
            GameObject go = new GameObject("OilBarrel");
            return go.AddComponent<OilBarrel>();
        }
    }
}
