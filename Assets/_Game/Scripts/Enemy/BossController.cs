using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// 360-degree Arena Boss controller implementing all 3 urban bosses with flashy VFX & SFX:
    /// 1. ClawMachine (巨型抓娃娃机霸王): 3 staggered circular red telegraphs -> claw slam shockwaves + plush minion ring.
    /// 2. SightseeingBus (暴走双层观光巴士): full-width rotated lane telegraph -> turbo 2D rush + 12-way radial paper ring.
    /// 3. NeonDjMech (巨型DJ音箱机甲): 16-way expanding neon soundwave ring + 4 circular disco pillar telegraphs.
    /// </summary>
    public class BossController : EnemyBase
    {
        public override bool IsBoss => true;
        protected override float EffectiveKnockbackResistance => 0.92f;
        protected override float MaxStunDuration => 0.15f;

        private readonly List<TelegraphZone> _bossTelegraphs = new List<TelegraphZone>();
        private float _patternCooldown = 1.6f;
        private int _patternStep;
        private bool _isRushing;
        private Vector2 _rushDir = Vector2.left;
        private float _rushTimer;
        private float _trailTimer;

        public override void Init(EnemyConfig config, float hpMult, bool isElite, Vector3 spawnPos)
        {
            base.Init(config, hpMult, false, spawnPos);
            _bossTelegraphs.Clear();
            _patternCooldown = 1.4f;
            _patternStep = 0;
            _isRushing = false;
            _rushTimer = 0f;
            _trailTimer = 0f;

            transform.position = new Vector3(
                Mathf.Clamp(spawnPos.x, GameManager.ArenaMinX + 1.2f, GameManager.ArenaMaxX - 1.2f),
                Mathf.Clamp(spawnPos.y, GameManager.ArenaMinY + 1.0f, GameManager.ArenaMaxY - 1.0f),
                0f);
        }

        public override void DespawnSilently()
        {
            CancelAllBossTelegraphs();
            IsDead = true;
            _isReleased = true;
            Destroy(gameObject);
        }

        protected override void OnBehaviorUpdate(float dt, SideScrollerPlayer player)
        {
            if (Config == null)
            {
                return;
            }

            switch (Config.bossPattern)
            {
                case BossPatternType.ClawMachine:
                    UpdateClawMachine(dt, player);
                    break;
                case BossPatternType.SightseeingBus:
                    UpdateSightseeingBus(dt, player);
                    break;
                case BossPatternType.NeonDjMech:
                    UpdateNeonDjMech(dt, player);
                    break;
                default:
                    UpdateClawMachine(dt, player);
                    break;
            }
        }

        private void UpdateClawMachine(float dt, SideScrollerPlayer player)
        {
            Vector2 toPlayer = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.right;

            if (dist > 4.6f)
            {
                Move2D(dir * Config.moveSpeed, dt, 0.75f, false);
            }
            else if (dist < 2.2f)
            {
                Move2D(-dir * (Config.moveSpeed * 0.6f), dt, 0.6f, false);
            }
            else
            {
                Vector2 orbit = new Vector2(-dir.y, dir.x);
                Move2D(orbit * (Config.moveSpeed * 0.55f), dt, 0.65f, false);
            }

            _patternCooldown -= dt;
            if (_patternCooldown > 0f)
            {
                return;
            }

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null)
            {
                _patternCooldown = 2f;
                return;
            }

            if (_patternStep % 3 != 2)
            {
                // Pattern A: 3 staggered circular red claw-slam telegraphs near player!
                Vector3 playerPos = player.transform.position;
                Vector2[] offsets =
                {
                    Vector2.zero,
                    new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(-1.8f, 1.8f)),
                    new Vector2(Random.Range(-2.8f, 2.8f), Random.Range(-2.0f, 2.0f))
                };

                for (int i = 0; i < offsets.Length; i++)
                {
                    Vector3 target = new Vector3(
                        Mathf.Clamp(playerPos.x + offsets[i].x, GameManager.ArenaMinX + 1.3f, GameManager.ArenaMaxX - 1.3f),
                        Mathf.Clamp(playerPos.y + offsets[i].y, GameManager.ArenaMinY + 1.1f, GameManager.ArenaMaxY - 1.1f),
                        0f);
                    float delay = 0.95f + i * 0.28f;
                    TrackTelegraph(spawner.SpawnTelegraph(target, new Vector2(3.4f, 3.4f), delay, () => ExecuteClawSlam(target), 0f, true));
                }

                _patternCooldown = 3.0f;
            }
            else
            {
                // Pattern B: Summon plush minion ring around boss!
                SpawnBossMinionRing(spawner, 4);
                if (_vfx != null)
                {
                    _vfx.TriggerSquash(1.34f, 0.74f);
                }
                _patternCooldown = 3.2f;
            }

            _patternStep++;
        }

        private void ExecuteClawSlam(Vector3 targetPos)
        {
            if (IsDead || _isReleased)
            {
                return;
            }

            Color slamCol = new Color(1f, 0.36f, 0.22f);
            Projectile.SpawnLightningBolt(targetPos, slamCol, 0.72f, 0.24f);
            VfxManager.Instance?.SpawnShockwave(targetPos, 2.3f, slamCol, 0.36f);
            VfxManager.Instance?.SpawnBurstSparks(targetPos, new Color(1f, 0.78f, 0.24f), 14, 7.0f, 0.36f);
            SoundManager.Instance?.PlayExplosion();

            if (GameManager.Instance != null && GameManager.Instance.CameraRig != null)
            {
                GameManager.Instance.CameraRig.Shake(0.28f, 0.24f);
                GameManager.Instance.CameraRig.PunchFov(-1.8f, 0.16f);
            }

            if (_vfx != null)
            {
                _vfx.TriggerSquash(1.34f, 0.72f);
            }

            SideScrollerPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && !player.IsInvulnerable)
            {
                Vector2 delta = (Vector2)player.transform.position - (Vector2)targetPos;
                float r = 1.72f + player.HitRadius;
                if (delta.sqrMagnitude <= r * r)
                {
                    Vector2 kbDir = delta.sqrMagnitude > 0.0004f ? delta.normalized : Vector2.right;
                    player.TakeDamage(Config.contactDamage * 1.45f, kbDir);
                }
            }
        }

        private void UpdateSightseeingBus(float dt, SideScrollerPlayer player)
        {
            if (_isRushing)
            {
                _rushTimer -= dt;
                float rushSpeed = Mathf.Max(14.5f, Config.moveSpeed * Mathf.Max(3.5f, Config.chargeSpeedMultiplier));
                Vector3 nextPos = transform.position + (Vector3)(_rushDir * (rushSpeed * dt));

                bool hitWall = nextPos.x <= GameManager.ArenaMinX + 0.9f || nextPos.x >= GameManager.ArenaMaxX - 0.9f ||
                               nextPos.y <= GameManager.ArenaMinY + 0.8f || nextPos.y >= GameManager.ArenaMaxY - 0.8f;

                nextPos.x = Mathf.Clamp(nextPos.x, GameManager.ArenaMinX + 0.85f, GameManager.ArenaMaxX - 0.85f);
                nextPos.y = Mathf.Clamp(nextPos.y, GameManager.ArenaMinY + 0.75f, GameManager.ArenaMaxY - 0.75f);
                transform.position = nextPos;

                _trailTimer -= dt;
                if (_trailTimer <= 0f)
                {
                    _trailTimer = 0.045f;
                    VfxManager.Instance?.SpawnTrailDot(transform.position, new Color(1f, 0.42f, 0.16f), 0.75f, 0.22f);
                    VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.75f, 0.20f), 3, 4.5f, 0.22f);
                }

                if (_rushTimer <= 0f || hitWall)
                {
                    _isRushing = false;
                    _patternCooldown = 1.9f;
                    VfxManager.Instance?.SpawnShockwave(transform.position, 2.2f, new Color(1f, 0.50f, 0.18f), 0.30f);
                    if (_vfx != null)
                    {
                        _vfx.TriggerSquash(0.76f, 1.26f);
                    }
                }
                return;
            }

            Vector2 toPlayer = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.right;

            if (dist > 5.5f)
            {
                Move2D(dir * Config.moveSpeed, dt, 0.9f, false);
            }
            else if (_vfx != null)
            {
                _vfx.UpdateWalkBounce(false);
            }

            _patternCooldown -= dt;
            if (_patternCooldown > 0f)
            {
                return;
            }

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null)
            {
                _patternCooldown = 2f;
                return;
            }

            if (_patternStep % 2 == 0)
            {
                // Pattern A: Full-width rotated lane telegraph aimed at player -> turbo 2D rush!
                _rushDir = dir;
                if (_sr != null && Mathf.Abs(_rushDir.x) > 0.02f)
                {
                    _sr.flipX = _rushDir.x < 0f;
                }
                if (_vfx != null)
                {
                    _vfx.TriggerSquash(0.84f, 1.18f);
                }

                float laneLen = 18f;
                Vector3 laneCenter = transform.position + (Vector3)(_rushDir * (laneLen * 0.45f));
                float rotDeg = Mathf.Atan2(_rushDir.y, _rushDir.x) * Mathf.Rad2Deg;
                TrackTelegraph(spawner.SpawnTelegraph(laneCenter, new Vector2(laneLen, 1.85f), 1.1f, BeginBusRush, rotDeg, false));
                _patternCooldown = 3.5f;
            }
            else
            {
                // Pattern B: 12-way radial paper bullet ring!
                FirePaperRing(spawner, 12);
                _patternCooldown = 2.4f;
            }

            _patternStep++;
        }

        private void BeginBusRush()
        {
            if (IsDead || _isReleased)
            {
                return;
            }

            _isRushing = true;
            _rushTimer = 1.05f;
            SoundManager.Instance?.PlayDash();
            if (GameManager.Instance != null && GameManager.Instance.CameraRig != null)
            {
                GameManager.Instance.CameraRig.Shake(0.24f, 0.35f);
            }
            if (_vfx != null)
            {
                _vfx.TriggerSquash(1.38f, 0.72f);
            }
        }

        private void FirePaperRing(LaneEnemySpawner spawner, int count)
        {
            Vector3 origin = transform.position;
            float speed = Mathf.Max(5.2f, Config.projectileSpeed * 0.92f);
            Color flyerColor = new Color(1f, 0.76f, 0.18f);
            float startDeg = Random.Range(0f, 30f);

            for (int i = 0; i < count; i++)
            {
                float rad = (startDeg + i * (360f / count)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                spawner.SpawnEnemyShot(origin, dir * speed, Config.contactDamage * 0.9f * _stageDmgMult, flyerColor, 0.27f, EnemyShotVisualKind.Soda);
            }

            VfxManager.Instance?.SpawnShockwave(origin, 2.2f, flyerColor, 0.30f);
            VfxManager.Instance?.SpawnBurstSparks(origin, flyerColor, 10, 5.8f, 0.30f);
            SoundManager.Instance?.PlayExplosion();
            if (_vfx != null)
            {
                _vfx.TriggerSquash(1.28f, 0.78f);
            }
        }

        private void UpdateNeonDjMech(float dt, SideScrollerPlayer player)
        {
            Vector2 toPlayer = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toPlayer.magnitude;
            Vector2 dir = dist > 0.001f ? toPlayer / dist : Vector2.right;

            if (dist > 5.2f)
            {
                Move2D(dir * Config.moveSpeed, dt, 0.95f, false);
            }
            else if (dist < 2.6f)
            {
                Move2D(-dir * (Config.moveSpeed * 0.6f), dt, 0.75f, false);
            }
            else
            {
                Vector2 orbit = new Vector2(-dir.y, dir.x);
                Move2D(orbit * (Config.moveSpeed * 0.6f), dt, 0.8f, false);
            }

            _patternCooldown -= dt;
            if (_patternCooldown > 0f)
            {
                return;
            }

            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null)
            {
                _patternCooldown = 2f;
                return;
            }

            if (_patternStep % 2 == 0)
            {
                // Pattern A: Expanding 16-way neon soundwave ring!
                FireSoundwaveRing(spawner, 16);
                _patternCooldown = 2.5f;
            }
            else
            {
                // Pattern B: 4 circular disco neon-pillar red telegraphs!
                SpawnDiscoPillars(spawner, player);
                _patternCooldown = 3.2f;
            }

            _patternStep++;
        }

        private void FireSoundwaveRing(LaneEnemySpawner spawner, int count)
        {
            Vector3 origin = transform.position;
            float speed = Mathf.Max(5.6f, Config.projectileSpeed * 0.92f);
            Color cyan = new Color(0.18f, 0.96f, 1f);
            Color magenta = new Color(1f, 0.24f, 0.76f);
            float startDeg = _patternStep * 11f;

            for (int i = 0; i < count; i++)
            {
                float rad = (startDeg + i * (360f / count)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Color c = (i % 2 == 0) ? cyan : magenta;
                spawner.SpawnEnemyShot(origin, dir * speed, Config.contactDamage * _stageDmgMult, c, 0.30f, EnemyShotVisualKind.Vinyl);
            }

            VfxManager.Instance?.SpawnShockwave(origin, 3.0f, magenta, 0.36f);
            VfxManager.Instance?.SpawnShockwave(origin, 2.0f, cyan, 0.26f);
            VfxManager.Instance?.SpawnBurstSparks(origin, cyan, 12, 6.4f, 0.32f);
            SoundManager.Instance?.PlayExplosion();
            if (_vfx != null)
            {
                _vfx.TriggerSquash(1.34f, 0.74f);
            }
        }

        private void SpawnDiscoPillars(LaneEnemySpawner spawner, SideScrollerPlayer player)
        {
            Vector3 p = player.transform.position;
            Vector3[] centers =
            {
                ClampPillar(p),
                ClampPillar(p + new Vector3(-3.8f, 1.8f, 0f)),
                ClampPillar(p + new Vector3(3.8f, 1.8f, 0f)),
                ClampPillar(p + new Vector3(Random.Range(-2.5f, 2.5f), -2.4f, 0f))
            };

            for (int i = 0; i < centers.Length; i++)
            {
                Vector3 pos = centers[i];
                TrackTelegraph(spawner.SpawnTelegraph(pos, new Vector2(3.2f, 3.2f), 1.15f, () => DetonateDiscoPillar(pos), 0f, true));
            }
        }

        private static Vector3 ClampPillar(Vector3 pos)
        {
            return new Vector3(
                Mathf.Clamp(pos.x, GameManager.ArenaMinX + 1.4f, GameManager.ArenaMaxX - 1.4f),
                Mathf.Clamp(pos.y, GameManager.ArenaMinY + 1.2f, GameManager.ArenaMaxY - 1.2f),
                0f);
        }

        private void DetonateDiscoPillar(Vector3 pillarPos)
        {
            if (IsDead || _isReleased)
            {
                return;
            }

            Color neon = new Color(0.95f, 0.24f, 1f);
            Color cyan = new Color(0.24f, 0.96f, 1f);
            Projectile.SpawnLightningBolt(pillarPos, neon, 0.85f, 0.28f);
            VfxManager.Instance?.SpawnShockwave(pillarPos, 2.1f, cyan, 0.34f);
            VfxManager.Instance?.SpawnBurstSparks(pillarPos, neon, 12, 6.6f, 0.34f);
            SoundManager.Instance?.PlayExplosion();

            if (GameManager.Instance != null && GameManager.Instance.CameraRig != null)
            {
                GameManager.Instance.CameraRig.Shake(0.22f, 0.22f);
                GameManager.Instance.CameraRig.PunchFov(-1.6f, 0.14f);
            }

            SideScrollerPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && !player.IsInvulnerable)
            {
                Vector2 delta = (Vector2)player.transform.position - (Vector2)pillarPos;
                float r = 1.62f + player.HitRadius;
                if (delta.sqrMagnitude <= r * r)
                {
                    Vector2 kbDir = delta.sqrMagnitude > 0.0004f ? delta.normalized : Vector2.right;
                    player.TakeDamage(Config.contactDamage * 1.4f, kbDir);
                }
            }
        }

        private void SpawnBossMinionRing(LaneEnemySpawner spawner, int count)
        {
            StageConfig stage = GameManager.Instance != null ? GameManager.Instance.CurrentStage : null;
            EnemyConfig minionCfg = stage != null ? stage.bossMinionEnemy : null;
            if (minionCfg == null && stage != null && stage.waves != null && stage.waves.Count > 0 && stage.waves[0].entries.Count > 0)
            {
                minionCfg = stage.waves[0].entries[0].enemy;
            }

            if (minionCfg == null)
            {
                return;
            }

            VfxManager.Instance?.SpawnShockwave(transform.position, 2.8f, new Color(1f, 0.65f, 0.24f), 0.35f);
            for (int i = 0; i < count; i++)
            {
                float rad = (i * (360f / count)) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(
                    Mathf.Clamp(transform.position.x + Mathf.Cos(rad) * 2.0f, GameManager.ArenaMinX + 0.8f, GameManager.ArenaMaxX - 0.8f),
                    Mathf.Clamp(transform.position.y + Mathf.Sin(rad) * 1.8f, GameManager.ArenaMinY + 0.8f, GameManager.ArenaMaxY - 0.8f),
                    0f);
                spawner.SpawnMinion(minionCfg, pos, 1.15f);
                VfxManager.Instance?.SpawnBurstSparks(pos, new Color(1f, 0.80f, 0.26f), 5, 4.5f, 0.25f);
            }
        }

        private void TrackTelegraph(TelegraphZone zone)
        {
            if (zone != null)
            {
                _bossTelegraphs.Add(zone);
            }
        }

        private void CancelAllBossTelegraphs()
        {
            for (int i = 0; i < _bossTelegraphs.Count; i++)
            {
                if (_bossTelegraphs[i] != null)
                {
                    _bossTelegraphs[i].Cancel();
                }
            }
            _bossTelegraphs.Clear();
        }

        protected override void OnDeath()
        {
            CancelAllBossTelegraphs();
            CancelActiveTelegraph();

            if (_sr != null && _sr.enabled && _sr.sprite != null)
            {
                Vector3 visScale = _visualRoot != null ? _visualRoot.lossyScale : Vector3.one;
                VfxManager.Instance?.SpawnDeathPop(transform.position, visScale, _sr.sprite, _sr.flipX, _lastHitDir);
            }

            VfxManager.Instance?.SpawnInkSplashDecal(transform.position, new Color(1f, 0.24f, 0.72f, 0.44f), 2.5f, 3.0f);
            VfxManager.Instance?.SpawnScreenClearWave(transform.position);
            SoundManager.Instance?.PlayExplosion();
            DamagePopup.Spawn(transform.position + new Vector3(0f, 1.1f, 0f), "BOSS 击败!", new Color(1f, 0.86f, 0.18f), true);

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.TriggerHitstop(0.038f, 0.14f, 0.15f);

                if (gm.Spawner != null)
                {
                    gm.Spawner.OnEnemyDied(this);

                    int totalExp = Config != null ? Config.expValue : 150;
                    int totalGold = 45;
                    int orbCount = 9;
                    int goldPerOrb = totalGold / orbCount;
                    int goldRemainder = totalGold % orbCount;
                    for (int i = 0; i < orbCount; i++)
                    {
                        float rad = (i * (360f / orbCount)) * Mathf.Deg2Rad;
                        Vector3 burstPos = transform.position + new Vector3(Mathf.Cos(rad) * 1.3f, Mathf.Sin(rad) * 1.1f, 0f);
                        int orbGold = goldPerOrb + (i < goldRemainder ? 1 : 0);
                        gm.Spawner.SpawnExpOrb(burstPos, Mathf.Max(1, totalExp / orbCount), orbGold);
                    }
                }

                gm.RegisterKill(this);
                gm.NotifyBossDefeated();
            }

            _isReleased = true;
            Destroy(gameObject);
        }
    }
}
