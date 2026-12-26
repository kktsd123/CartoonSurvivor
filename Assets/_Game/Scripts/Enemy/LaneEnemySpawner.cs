using System;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class LaneEnemySpawner : MonoBehaviour
    {
        private const int MaxActiveNormalEnemies = 52;
        private const int MaxActiveExpOrbs = 80;
        private const float SurroundBurstInterval = 35f;
        private static readonly float[] BossHpMults = { 1.15f, 1.65f, 2.35f, 3.30f, 4.50f };

        private readonly List<EnemyBase> _activeEnemies = new List<EnemyBase>();
        private readonly List<ExpOrb> _activeOrbs = new List<ExpOrb>();
        private readonly List<SupplyCrate> _activeCrates = new List<SupplyCrate>();
        private readonly List<OilBarrel> _activeBarrels = new List<OilBarrel>();

        private StageConfig _stage;
        private float _waveSpawnTimer, _supplyTimer, _barrelTimer, _surroundTimer, _waveTransitionTimer;
        private bool _eliteWave5Spawned, _eliteWave10Spawned, _bossSpawned, _inWaveTransition;

        public IReadOnlyList<EnemyBase> ActiveEnemies => _activeEnemies;
        public BossController ActiveBoss { get; private set; }
        public int CurrentWaveNumber { get; private set; } = 1;
        public int TotalWaves { get; private set; } = 15;
        public int WaveSpawnedCount { get; private set; }
        public int WaveTargetCount { get; private set; }
        public int WaveRemainingEnemies { get; private set; }
        public bool IsBossWave { get; private set; }
        public string CurrentWaveName { get; private set; } = string.Empty;

        private static T GetPooled<T>(string key, string goName) where T : Component =>
            PoolManager.Instance != null
                ? PoolManager.Instance.Get<T>(key, () => new GameObject(goName).AddComponent<T>())
                : new GameObject(goName).AddComponent<T>();

        private void ConfigureWave(int waveNum, int fallbackCount)
        {
            CurrentWaveNumber = waveNum; WaveSpawnedCount = 0; _waveSpawnTimer = 0.25f;
            WaveConfig w = GetWaveByNumber(waveNum);
            WaveTargetCount = w != null && w.totalEnemyCount > 0 ? w.totalEnemyCount : fallbackCount;
            CurrentWaveName = w != null && !string.IsNullOrEmpty(w.waveName) ? w.waveName : $"第{waveNum}波";
        }

        public void BeginStage(StageConfig stage)
        {
            ClearAll();
            _stage = stage;
            _eliteWave5Spawned = _eliteWave10Spawned = _bossSpawned = _inWaveTransition = IsBossWave = false;
            _waveTransitionTimer = 0f;
            TotalWaves = stage?.waves != null && stage.waves.Count > 0 ? stage.waves.Count : 15;
            ConfigureWave(1, 8);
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
            for (int i = _activeEnemies.Count - 1; i >= 0; i--) _activeEnemies[i]?.DespawnSilently();
            _activeEnemies.Clear();
            if (ActiveBoss != null) { ActiveBoss.DespawnSilently(); ActiveBoss = null; }
            for (int i = _activeOrbs.Count - 1; i >= 0; i--) _activeOrbs[i]?.ReleaseNow();
            _activeOrbs.Clear();
            for (int i = _activeCrates.Count - 1; i >= 0; i--) _activeCrates[i]?.ReleaseNow();
            _activeCrates.Clear();
            for (int i = _activeBarrels.Count - 1; i >= 0; i--) _activeBarrels[i]?.ReleaseNow();
            _activeBarrels.Clear();
            Projectile.ClearAll(); TelegraphZone.CancelAll(); VfxManager.Instance?.ClearAll();
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || _stage == null || gm.State != GameState.Playing) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            float radarMult = GetRadarIntervalMultiplier();
            if (_stage.supplyDropInterval > 0f && (_supplyTimer -= dt) <= 0f)
            {
                _supplyTimer = Mathf.Max(8f, _stage.supplyDropInterval * radarMult);
                SpawnSupplyCrate(new Vector3(UnityEngine.Random.Range(GameManager.ArenaMinX + 1.6f, GameManager.ArenaMaxX - 1.6f), UnityEngine.Random.Range(GameManager.ArenaMinY + 1.3f, GameManager.ArenaMaxY - 1.3f), 0f), null);
            }

            bool isWasteland = _stage.stageIndex >= 4;
            if ((_barrelTimer -= dt) <= 0f)
            {
                _barrelTimer = Mathf.Max(5f, (isWasteland ? 13f : 28f) * radarMult);
                if (_activeBarrels.Count < (isWasteland ? 5 : 2)) SpawnOilBarrel(PickInteriorSpawnPosAwayFromPlayer(gm));
            }

            if (!IsBossWave && _stage.midEliteEnemy != null)
            {
                if (!_eliteWave5Spawned && CurrentWaveNumber >= 5 && WaveSpawnedCount >= Mathf.Max(3, WaveTargetCount / 3))
                {
                    _eliteWave5Spawned = true;
                    SpawnMidElite(gm, 2.6f, 1.6f, 2.2f, 2.4f, new Color(1f, 0.82f, 0.16f), 0.4f, $"第5波精英【{_stage.midEliteEnemy.displayName}】出没！击败掉落幸运盲盒！");
                }
                else if (!_eliteWave10Spawned && CurrentWaveNumber >= 10 && WaveSpawnedCount >= Mathf.Max(4, WaveTargetCount / 3))
                {
                    _eliteWave10Spawned = true;
                    SpawnMidElite(gm, 4.2f, 2.88f, 2.3f, 2.8f, new Color(1f, 0.48f, 0.16f), 0.42f, $"第10波强敌【{_stage.midEliteEnemy.displayName}】突袭！击败掉落幸运盲盒！");
                }
            }

            if (!IsBossWave)
            {
                if (_inWaveTransition)
                {
                    WaveRemainingEnemies = 0;
                    if ((_waveTransitionTimer -= dt) <= 0f)
                    {
                        _inWaveTransition = false;
                        ConfigureWave(Mathf.Min(TotalWaves, CurrentWaveNumber + 1), 24);
                        gm.ShowToast($"第 {CurrentWaveNumber}/{TotalWaves} 波：{CurrentWaveName}！");
                    }
                    return;
                }

                if (WaveSpawnedCount < WaveTargetCount && (_surroundTimer -= dt) <= 0f) { _surroundTimer = SurroundBurstInterval; TriggerSurroundRingBurst(gm); }

                WaveConfig wave = GetWaveByNumber(CurrentWaveNumber);
                if (WaveSpawnedCount < WaveTargetCount && (_waveSpawnTimer -= dt) <= 0f)
                {
                    if (wave?.entries != null && wave.entries.Count > 0)
                    {
                        _waveSpawnTimer = Mathf.Max(0.25f, wave.spawnInterval);
                        for (int i = 0, n = Mathf.Max(1, wave.spawnCountPerTick); i < n && WaveSpawnedCount < WaveTargetCount && CountNormalEnemies() < MaxActiveNormalEnemies; i++)
                        {
                            EnemyConfig picked = PickWeightedEnemy(wave.entries);
                            if (picked != null) { SpawnEnemyInternal(picked, ComputePerimeterSpawnPos(), Mathf.Max(0.2f, wave.hpMultiplier), false); WaveSpawnedCount++; }
                        }
                    }
                    else _waveSpawnTimer = 0.8f;
                }

                int alive = CountNormalEnemies();
                WaveRemainingEnemies = Mathf.Max(0, (WaveTargetCount - WaveSpawnedCount) + alive);
                if (WaveSpawnedCount >= WaveTargetCount && alive == 0)
                {
                    VfxManager.Instance?.SpawnShockwave(gm.Player != null ? gm.Player.transform.position : Vector3.zero, 5.2f, new Color(0.26f, 0.96f, 1f), 0.40f);
                    SoundManager.Instance?.PlayLevelUp();
                    if (CurrentWaveNumber < TotalWaves)
                    {
                        gm.ShowToast($"第 {CurrentWaveNumber} 波清剿完成！");
                        if (CurrentWaveNumber == 4 || CurrentWaveNumber == 8 || CurrentWaveNumber == 12) SpawnSupplyCrate(PickInteriorSpawnPosAwayFromPlayer(gm), null);
                        _inWaveTransition = true; _waveTransitionTimer = 0.85f;
                    }
                    else
                    {
                        IsBossWave = true; CurrentWaveName = "最终首领"; WaveRemainingEnemies = 1;
                        if (!_bossSpawned && _stage.bossEnemy != null) { _bossSpawned = true; SpawnBoss(_stage.bossEnemy); }
                    }
                }
            }
            else
            {
                WaveRemainingEnemies = (ActiveBoss != null && !ActiveBoss.IsDead) ? 1 : 0;
                if ((_waveSpawnTimer -= dt) <= 0f)
                {
                    WaveConfig lw = GetWaveByNumber(TotalWaves);
                    if (lw?.entries != null && lw.entries.Count > 0)
                    {
                        _waveSpawnTimer = Mathf.Max(0.25f, lw.spawnInterval) * 2.8f;
                        EnemyConfig picked = CountNormalEnemies() < MaxActiveNormalEnemies ? PickWeightedEnemy(lw.entries) : null;
                        if (picked != null) SpawnEnemyInternal(picked, ComputePerimeterSpawnPos(), Mathf.Max(0.2f, lw.hpMultiplier), false);
                    }
                    else _waveSpawnTimer = 2.0f;
                }
            }
        }

        private void SpawnMidElite(GameManager gm, float minHp, float fallbackHp, float mult, float waveR, Color col, float dur, string toast)
        {
            WaveConfig curW = GetWaveByNumber(CurrentWaveNumber);
            Vector3 pos = ComputePerimeterSpawnPos();
            SpawnEnemyInternal(_stage.midEliteEnemy, pos, Mathf.Max(minHp, (curW != null ? curW.hpMultiplier : fallbackHp) * mult), true);
            VfxManager.Instance?.SpawnShockwave(pos, waveR, col, dur);
            gm.ShowToast(toast);
        }

        private void TriggerSurroundRingBurst(GameManager gm)
        {
            WaveConfig wave = GetWaveByNumber(CurrentWaveNumber);
            int ringCount = (wave?.entries != null && wave.entries.Count > 0) ? Mathf.Min(12, Mathf.Max(0, WaveTargetCount - WaveSpawnedCount)) : 0;
            if (ringCount <= 0) return;

            float rx = (GameManager.ArenaMaxX - GameManager.ArenaMinX) * 0.5f + 0.7f, ry = (GameManager.ArenaMaxY - GameManager.ArenaMinY) * 0.5f + 0.7f;
            float cx = (GameManager.ArenaMinX + GameManager.ArenaMaxX) * 0.5f, cy = (GameManager.ArenaMinY + GameManager.ArenaMaxY) * 0.5f;
            for (int i = 0; i < ringCount && CountNormalEnemies() < MaxActiveNormalEnemies + 8; i++)
            {
                EnemyConfig picked = PickWeightedEnemy(wave.entries);
                if (picked == null) continue;
                float rad = (i * (360f / ringCount)) * Mathf.Deg2Rad;
                SpawnEnemyInternal(picked, new Vector3(cx + Mathf.Cos(rad) * rx, cy + Mathf.Sin(rad) * ry, 0f), Mathf.Max(0.2f, wave.hpMultiplier), false);
                WaveSpawnedCount++;
            }
            VfxManager.Instance?.SpawnShockwave(gm.Player != null ? gm.Player.transform.position : Vector3.zero, 6.5f, new Color(1f, 0.34f, 0.42f), 0.45f);
            gm.ShowToast("四面八方怪潮围攻！注意走位闪避！");
        }

        public EnemyBase FindNearestEnemy(Vector3 pos, float maxRange)
        {
            EnemyBase best = null; float bestD2 = maxRange * maxRange;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyBase e = _activeEnemies[i];
                if (e == null || e.IsDead) continue;
                float d2 = ((Vector2)e.transform.position - (Vector2)pos).sqrMagnitude;
                if (d2 <= bestD2) { bestD2 = d2; best = e; }
            }
            return best;
        }

        public EnemyBase FindRandomEnemy(Vector3 pos, float maxRange)
        {
            float maxD2 = maxRange * maxRange; EnemyBase chosen = null; int valid = 0;
            for (int i = 0; i < _activeEnemies.Count; i++)
            {
                EnemyBase e = _activeEnemies[i];
                if (e != null && !e.IsDead && ((Vector2)e.transform.position - (Vector2)pos).sqrMagnitude <= maxD2 && UnityEngine.Random.Range(0, ++valid) == 0) chosen = e;
            }
            return chosen;
        }

        public void ClearNormalEnemies()
        {
            for (int i = _activeEnemies.Count - 1; i >= 0; i--)
                if (_activeEnemies[i] != null && !_activeEnemies[i].IsDead && !_activeEnemies[i].IsBoss) _activeEnemies[i].ForceKillByScreenClear();
        }

        public EnemyBase SpawnMinion(EnemyConfig config, Vector3 pos, float hpMult) =>
            (config == null || CountNormalEnemies() >= MaxActiveNormalEnemies + 8) ? null : SpawnEnemyInternal(config, pos, hpMult, false);

        public void SpawnExpOrb(Vector3 pos, int exp, int gold)
        {
            if (exp <= 0 && gold <= 0) return;
            if (_activeOrbs.Count >= MaxActiveExpOrbs)
            {
                ExpOrb nearest = null; float bestD2 = float.MaxValue;
                for (int i = 0; i < _activeOrbs.Count; i++)
                {
                    ExpOrb o = _activeOrbs[i];
                    if (o == null) continue;
                    float d2 = ((Vector2)o.transform.position - (Vector2)pos).sqrMagnitude;
                    if (d2 < bestD2) { bestD2 = d2; nearest = o; }
                }
                if (nearest != null) { nearest.MergeValue(exp, gold); return; }
            }
            ExpOrb orb = GetPooled<ExpOrb>(ExpOrb.PoolKey, "ExpOrb");
            orb.Init(pos, exp, gold, this);
            if (!_activeOrbs.Contains(orb)) _activeOrbs.Add(orb);
        }

        public void SpawnSupplyCrate(Vector3 pos, SupplyDropKind? fixedKind = null)
        {
            float r = UnityEngine.Random.value;
            SupplyDropKind kind = fixedKind ?? (r < 0.24f ? SupplyDropKind.PancakeHeal : (r < 0.48f ? SupplyDropKind.RapidFireDrink : (r < 0.68f ? SupplyDropKind.ScreenClearSpeaker : (r < 0.86f ? SupplyDropKind.MagnetPulse : SupplyDropKind.LuckyBlindBox))));
            SupplyCrate crate = GetPooled<SupplyCrate>(SupplyCrate.PoolKey, "SupplyCrate");
            crate.Init(pos, kind, this);
            if (!_activeCrates.Contains(crate)) _activeCrates.Add(crate);
        }

        public void SpawnOilBarrel(Vector3 pos)
        {
            OilBarrel barrel = GetPooled<OilBarrel>(OilBarrel.PoolKey, "OilBarrel");
            barrel.Init(pos, this);
            if (!_activeBarrels.Contains(barrel)) _activeBarrels.Add(barrel);
        }

        public void ForceSpawnBossNow()
        {
            if (_stage?.bossEnemy == null || ActiveBoss != null) return;
            IsBossWave = _bossSpawned = true; CurrentWaveName = "最终首领"; WaveRemainingEnemies = 1;
            SpawnBoss(_stage.bossEnemy);
        }

        public void SpawnEnemyShot(Vector3 pos, Vector2 velocity, float damage, Color color, float radius = 0.25f, EnemyShotVisualKind visualKind = EnemyShotVisualKind.Default) =>
            Projectile.SpawnEnemyShot(pos, velocity, damage, color, radius, 6f, visualKind);

        public TelegraphZone SpawnTelegraph(Vector3 pos, Vector2 size, float duration, Action onComplete, float rotationDeg = 0f, bool isCircle = false) =>
            TelegraphZone.Spawn(pos, size, duration, onComplete, rotationDeg, isCircle);

        internal void OnEnemyDied(EnemyBase enemy) { _activeEnemies.Remove(enemy); if (ActiveBoss == enemy) ActiveBoss = null; }
        internal void UnregisterExpOrb(ExpOrb orb) => _activeOrbs.Remove(orb);
        internal void UnregisterSupplyCrate(SupplyCrate crate) => _activeCrates.Remove(crate);
        internal void UnregisterOilBarrel(OilBarrel barrel) => _activeBarrels.Remove(barrel);

        private float GetRadarIntervalMultiplier() => Mathf.Max(0.45f, 1f - (GameManager.Instance?.Save != null ? GameManager.Instance.Save.GetTalentLevel(TalentType.Radar) : 0) * 0.10f);

        private void GetStageDifficultyScale(out float speedMult, out float dmgMult)
        {
            int idx = _stage != null ? Mathf.Max(1, _stage.stageIndex) : 1;
            speedMult = 1f + (idx - 1) * 0.07f; dmgMult = 1f + (idx - 1) * 0.22f;
        }

        private static Vector3 PickInteriorSpawnPosAwayFromPlayer(GameManager gm)
        {
            Vector3 p = gm?.Player != null ? gm.Player.transform.position : Vector3.zero, best = Vector3.zero;
            for (int i = 0; i < 6; i++)
            {
                best = new Vector3(UnityEngine.Random.Range(GameManager.ArenaMinX + 1.8f, GameManager.ArenaMaxX - 1.8f), UnityEngine.Random.Range(GameManager.ArenaMinY + 1.4f, GameManager.ArenaMaxY - 1.4f), 0f);
                if (((Vector2)best - (Vector2)p).sqrMagnitude >= 2.2f * 2.2f) break;
            }
            return best;
        }

        private EnemyBase SpawnEnemyInternal(EnemyConfig config, Vector3 pos, float hpMult, bool isElite)
        {
            EnemyBase enemy = GetPooled<EnemyBase>(EnemyBase.PoolKey, "Enemy");
            enemy.Init(config, hpMult, isElite, pos);
            GetStageDifficultyScale(out float spd, out float dmg);
            enemy.SetStageDifficultyScale(spd, dmg);
            if (!_activeEnemies.Contains(enemy)) _activeEnemies.Add(enemy);
            return enemy;
        }

        private void SpawnBoss(EnemyConfig bossConfig)
        {
            if (ActiveBoss != null) return;
            GameManager gm = GameManager.Instance;
            Vector3 p = gm?.Player != null ? gm.Player.transform.position : Vector3.zero;
            Vector3 bossPos = new Vector3(p.x >= 0f ? GameManager.ArenaMinX + 2.0f : GameManager.ArenaMaxX - 2.0f, p.y >= 0f ? GameManager.ArenaMinY + 1.6f : GameManager.ArenaMaxY - 1.6f, 0f);
            int idx = _stage != null ? Mathf.Max(1, _stage.stageIndex) : 1;
            float hpMult = idx <= BossHpMults.Length ? BossHpMults[idx - 1] : 1.15f + (idx - 1) * 0.85f;

            BossController boss = new GameObject("Boss_" + bossConfig.id).AddComponent<BossController>();
            GetStageDifficultyScale(out float spd, out float dmg);
            boss.Init(bossConfig, hpMult, false, bossPos);
            boss.SetStageDifficultyScale(spd, dmg);
            ActiveBoss = boss; _activeEnemies.Add(boss);

            VfxManager.Instance?.SpawnShockwave(bossPos, 4.2f, new Color(1f, 0.24f, 0.34f), 0.5f);
            VfxManager.Instance?.SpawnBurstSparks(bossPos, new Color(1f, 0.35f, 0.24f), 16, 7.5f, 0.45f);
            if (gm != null) { gm.ShowToast($"BOSS降临：{bossConfig.displayName}！"); gm.CameraRig?.Shake(0.38f, 0.45f); }
        }

        private static Vector3 ComputePerimeterSpawnPos() => UnityEngine.Random.Range(0, 4) switch
        {
            0 => new Vector3(UnityEngine.Random.Range(GameManager.ArenaMinX, GameManager.ArenaMaxX), GameManager.ArenaMaxY + 1.05f, 0f),
            1 => new Vector3(UnityEngine.Random.Range(GameManager.ArenaMinX, GameManager.ArenaMaxX), GameManager.ArenaMinY - 1.05f, 0f),
            2 => new Vector3(GameManager.ArenaMinX - 1.05f, UnityEngine.Random.Range(GameManager.ArenaMinY, GameManager.ArenaMaxY), 0f),
            _ => new Vector3(GameManager.ArenaMaxX + 1.05f, UnityEngine.Random.Range(GameManager.ArenaMinY, GameManager.ArenaMaxY), 0f)
        };

        private WaveConfig GetWaveByNumber(int waveNumber) =>
            (_stage?.waves == null || _stage.waves.Count == 0) ? null : _stage.waves[Mathf.Clamp(waveNumber - 1, 0, _stage.waves.Count - 1)];

        private static EnemyConfig PickWeightedEnemy(List<WaveEntry> entries)
        {
            float total = 0f;
            for (int i = 0; i < entries.Count; i++) if (entries[i]?.enemy != null && entries[i].weight > 0f) total += entries[i].weight;
            if (total <= 0f) return null;
            float roll = UnityEngine.Random.Range(0f, total), acc = 0f;
            for (int i = 0; i < entries.Count; i++)
            {
                WaveEntry e = entries[i];
                if (e?.enemy == null || e.weight <= 0f) continue;
                if (roll <= (acc += e.weight)) return e.enemy;
            }
            return entries[entries.Count - 1].enemy;
        }

        private int CountNormalEnemies()
        {
            int c = 0;
            for (int i = 0; i < _activeEnemies.Count; i++) if (_activeEnemies[i] != null && !_activeEnemies[i].IsDead && !_activeEnemies[i].IsBoss) c++;
            return c;
        }
    }
}
