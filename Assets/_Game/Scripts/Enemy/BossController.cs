using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class BossController : EnemyBase
    {
        public override bool IsBoss => true;
        protected override float EffectiveKnockbackResistance => 0.92f;
        protected override float MaxStunDuration => 0.15f;

        private readonly List<TelegraphZone> _bossTelegraphs = new List<TelegraphZone>();
        private float _patternCooldown = 1.6f, _rushTimer, _trailTimer;
        private int _patternStep;
        private bool _isRushing;
        private Vector2 _rushDir = Vector2.left;

        private static Vector3 ClampArena(Vector3 pos, float px, float py) => new Vector3(
            Mathf.Clamp(pos.x, GameManager.ArenaMinX + px, GameManager.ArenaMaxX - px),
            Mathf.Clamp(pos.y, GameManager.ArenaMinY + py, GameManager.ArenaMaxY - py), 0f);

        public override void Init(EnemyConfig config, float hpMult, bool isElite, Vector3 spawnPos)
        {
            base.Init(config, hpMult, false, spawnPos);
            _bossTelegraphs.Clear();
            _patternCooldown = 1.4f; _patternStep = 0; _isRushing = false; _rushTimer = _trailTimer = 0f;
            transform.position = ClampArena(spawnPos, 1.2f, 1.0f);
        }

        public override void DespawnSilently() { CancelAllBossTelegraphs(); IsDead = _isReleased = true; Destroy(gameObject); }

        protected override void OnBehaviorUpdate(float dt, SideScrollerPlayer player)
        {
            if (Config == null) return;
            if (Config.bossPattern == BossPatternType.SightseeingBus) UpdateSightseeingBus(dt, player);
            else if (Config.bossPattern == BossPatternType.NeonDjMech) UpdateNeonDjMech(dt, player);
            else UpdateClawMachine(dt, player);
        }

        private void OrbitOrKite(SideScrollerPlayer player, float dt, float minD, float maxD, float orbitMult, float bChase, float bBack, float bOrbit)
        {
            Vector2 toP = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toP.magnitude;
            Vector2 dir = dist > 0.001f ? toP / dist : Vector2.right;
            if (dist > maxD) Move2D(dir * Config.moveSpeed, dt, bChase, false);
            else if (dist < minD) Move2D(-dir * (Config.moveSpeed * 0.6f), dt, bBack, false);
            else Move2D(new Vector2(-dir.y, dir.x) * (Config.moveSpeed * orbitMult), dt, bOrbit, false);
        }

        private bool TickPatternReady(float dt, out LaneEnemySpawner spawner)
        {
            spawner = null;
            if ((_patternCooldown -= dt) > 0f) return false;
            spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null) { _patternCooldown = 2f; return false; }
            return true;
        }

        private void UpdateClawMachine(float dt, SideScrollerPlayer player)
        {
            OrbitOrKite(player, dt, 2.2f, 4.6f, 0.55f, 0.75f, 0.6f, 0.65f);
            if (!TickPatternReady(dt, out LaneEnemySpawner spawner)) return;

            if (_patternStep++ % 3 != 2)
            {
                Vector3 p = player.transform.position;
                Vector2[] offs = { Vector2.zero, new Vector2(Random.Range(-2.6f, 2.6f), Random.Range(-1.8f, 1.8f)), new Vector2(Random.Range(-2.8f, 2.8f), Random.Range(-2.0f, 2.0f)) };
                Color slam = new Color(1f, 0.36f, 0.22f), gold = new Color(1f, 0.78f, 0.24f);
                for (int i = 0; i < offs.Length; i++)
                {
                    Vector3 t = ClampArena(p + (Vector3)offs[i], 1.3f, 1.1f);
                    TrackTelegraph(spawner.SpawnTelegraph(t, new Vector2(3.4f, 3.4f), 0.95f + i * 0.28f,
                        () => ExecuteRadialStrike(t, slam, slam, gold, 0.72f, 0.24f, 2.3f, 14, 7.0f, 0.28f, 0.24f, -1.8f, 0.16f, 1.72f, 1.45f, true), 0f, true));
                }
                _patternCooldown = 3.0f;
            }
            else { SpawnBossMinionRing(spawner, 4); _vfx?.TriggerSquash(1.34f, 0.74f); _patternCooldown = 3.2f; }
        }

        private void UpdateSightseeingBus(float dt, SideScrollerPlayer player)
        {
            if (_isRushing)
            {
                _rushTimer -= dt;
                float spd = Mathf.Max(14.5f, Config.moveSpeed * Mathf.Max(3.5f, Config.chargeSpeedMultiplier));
                Vector3 next = transform.position + (Vector3)(_rushDir * (spd * dt));
                bool hitWall = next.x <= GameManager.ArenaMinX + 0.9f || next.x >= GameManager.ArenaMaxX - 0.9f ||
                               next.y <= GameManager.ArenaMinY + 0.8f || next.y >= GameManager.ArenaMaxY - 0.8f;
                transform.position = ClampArena(next, 0.85f, 0.75f);

                if ((_trailTimer -= dt) <= 0f)
                {
                    _trailTimer = 0.045f;
                    VfxManager.Instance?.SpawnTrailDot(transform.position, new Color(1f, 0.42f, 0.16f), 0.75f, 0.22f);
                    VfxManager.Instance?.SpawnBurstSparks(transform.position, new Color(1f, 0.75f, 0.20f), 3, 4.5f, 0.22f);
                }
                if (_rushTimer <= 0f || hitWall)
                {
                    _isRushing = false; _patternCooldown = 1.9f;
                    VfxManager.Instance?.SpawnShockwave(transform.position, 2.2f, new Color(1f, 0.50f, 0.18f), 0.30f);
                    _vfx?.TriggerSquash(0.76f, 1.26f);
                }
                return;
            }

            Vector2 toP = (Vector2)player.transform.position - (Vector2)transform.position;
            float dist = toP.magnitude;
            Vector2 dir = dist > 0.001f ? toP / dist : Vector2.right;
            if (dist > 5.5f) Move2D(dir * Config.moveSpeed, dt, 0.9f, false); else _vfx?.UpdateWalkBounce(false);

            if (!TickPatternReady(dt, out LaneEnemySpawner spawner)) return;
            if (_patternStep++ % 2 == 0)
            {
                _rushDir = dir;
                if (_sr != null && Mathf.Abs(_rushDir.x) > 0.02f) _sr.flipX = _rushDir.x < 0f;
                _vfx?.TriggerSquash(0.84f, 1.18f);
                TrackTelegraph(spawner.SpawnTelegraph(transform.position + (Vector3)(_rushDir * 8.1f), new Vector2(18f, 1.85f), 1.1f, BeginBusRush, Mathf.Atan2(_rushDir.y, _rushDir.x) * Mathf.Rad2Deg, false));
                _patternCooldown = 3.5f;
            }
            else
            {
                Color c = new Color(1f, 0.76f, 0.18f);
                FireRadialRing(spawner, 12, 5.2f, 0.9f, Random.Range(0f, 30f), c, c, 0.27f, EnemyShotVisualKind.Soda, 2.2f, 10, 5.8f, 1.28f, 0.78f);
                _patternCooldown = 2.4f;
            }
        }

        private void BeginBusRush()
        {
            if (IsDead || _isReleased) return;
            _isRushing = true; _rushTimer = 1.05f;
            SoundManager.Instance?.PlayDash();
            GameManager.Instance?.CameraRig?.Shake(0.24f, 0.35f);
            _vfx?.TriggerSquash(1.38f, 0.72f);
        }

        private void UpdateNeonDjMech(float dt, SideScrollerPlayer player)
        {
            OrbitOrKite(player, dt, 2.6f, 5.2f, 0.6f, 0.95f, 0.75f, 0.8f);
            if (!TickPatternReady(dt, out LaneEnemySpawner spawner)) return;

            if (_patternStep % 2 == 0)
            {
                Color cyan = new Color(0.18f, 0.96f, 1f), mag = new Color(1f, 0.24f, 0.76f);
                VfxManager.Instance?.SpawnShockwave(transform.position, 3.0f, mag, 0.36f);
                FireRadialRing(spawner, 16, 5.6f, 1f, _patternStep * 11f, cyan, mag, 0.30f, EnemyShotVisualKind.Vinyl, 2.0f, 12, 6.4f, 1.34f, 0.74f);
                _patternCooldown = 2.5f;
            }
            else
            {
                Vector3 p = player.transform.position;
                Vector3[] pts = { p, p + new Vector3(-3.8f, 1.8f, 0f), p + new Vector3(3.8f, 1.8f, 0f), p + new Vector3(Random.Range(-2.5f, 2.5f), -2.4f, 0f) };
                Color neon = new Color(0.95f, 0.24f, 1f), cyan = new Color(0.24f, 0.96f, 1f);
                for (int i = 0; i < pts.Length; i++)
                {
                    Vector3 pos = ClampArena(pts[i], 1.4f, 1.2f);
                    TrackTelegraph(spawner.SpawnTelegraph(pos, new Vector2(3.2f, 3.2f), 1.15f,
                        () => ExecuteRadialStrike(pos, neon, cyan, neon, 0.85f, 0.28f, 2.1f, 12, 6.6f, 0.22f, 0.22f, -1.6f, 0.14f, 1.62f, 1.4f, false), 0f, true));
                }
                _patternCooldown = 3.2f;
            }
            _patternStep++;
        }

        private void FireRadialRing(LaneEnemySpawner spawner, int count, float minSpd, float dmgMult, float startDeg, Color c1, Color c2, float r, EnemyShotVisualKind kind, float waveR, int sparks, float sparkSpd, float sqX, float sqY)
        {
            Vector3 origin = transform.position;
            float speed = Mathf.Max(minSpd, Config.projectileSpeed * 0.92f);
            for (int i = 0; i < count; i++)
            {
                float rad = (startDeg + i * (360f / count)) * Mathf.Deg2Rad;
                spawner.SpawnEnemyShot(origin, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * speed, Config.contactDamage * dmgMult * _stageDmgMult, i % 2 == 0 ? c1 : c2, r, kind);
            }
            VfxManager.Instance?.SpawnShockwave(origin, waveR, c1, 0.28f);
            VfxManager.Instance?.SpawnBurstSparks(origin, c1, sparks, sparkSpd, 0.31f);
            SoundManager.Instance?.PlayExplosion();
            _vfx?.TriggerSquash(sqX, sqY);
        }

        private void ExecuteRadialStrike(Vector3 pos, Color boltCol, Color waveCol, Color sparkCol, float boltW, float boltDur, float waveR, int sparks, float sparkSpd, float shakeA, float shakeD, float fov, float fovD, float hitR, float dmgMult, bool squashSelf)
        {
            if (IsDead || _isReleased) return;
            Projectile.SpawnLightningBolt(pos, boltCol, boltW, boltDur);
            VfxManager.Instance?.SpawnShockwave(pos, waveR, waveCol, 0.35f);
            VfxManager.Instance?.SpawnBurstSparks(pos, sparkCol, sparks, sparkSpd, 0.35f);
            SoundManager.Instance?.PlayExplosion();
            CameraFollow2D cam = GameManager.Instance != null ? GameManager.Instance.CameraRig : null;
            if (cam != null) { cam.Shake(shakeA, shakeD); cam.PunchFov(fov, fovD); }
            if (squashSelf) _vfx?.TriggerSquash(1.34f, 0.72f);

            SideScrollerPlayer player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null || player.IsInvulnerable) return;
            Vector2 delta = (Vector2)player.transform.position - (Vector2)pos;
            float r = hitR + player.HitRadius;
            if (delta.sqrMagnitude <= r * r) player.TakeDamage(Config.contactDamage * dmgMult, delta.sqrMagnitude > 0.0004f ? delta.normalized : Vector2.right);
        }

        private void SpawnBossMinionRing(LaneEnemySpawner spawner, int count)
        {
            StageConfig stage = GameManager.Instance != null ? GameManager.Instance.CurrentStage : null;
            EnemyConfig minion = stage != null ? stage.bossMinionEnemy : null;
            if (minion == null && stage?.waves != null && stage.waves.Count > 0 && stage.waves[0].entries.Count > 0) minion = stage.waves[0].entries[0].enemy;
            if (minion == null) return;

            VfxManager.Instance?.SpawnShockwave(transform.position, 2.8f, new Color(1f, 0.65f, 0.24f), 0.35f);
            for (int i = 0; i < count; i++)
            {
                float rad = (i * (360f / count)) * Mathf.Deg2Rad;
                Vector3 pos = ClampArena(transform.position + new Vector3(Mathf.Cos(rad) * 2.0f, Mathf.Sin(rad) * 1.8f, 0f), 0.8f, 0.8f);
                spawner.SpawnMinion(minion, pos, 1.15f);
                VfxManager.Instance?.SpawnBurstSparks(pos, new Color(1f, 0.80f, 0.26f), 5, 4.5f, 0.25f);
            }
        }

        private void TrackTelegraph(TelegraphZone zone) { if (zone != null) _bossTelegraphs.Add(zone); }

        private void CancelAllBossTelegraphs()
        {
            for (int i = 0; i < _bossTelegraphs.Count; i++) _bossTelegraphs[i]?.Cancel();
            _bossTelegraphs.Clear();
        }

        protected override void OnDeath()
        {
            CancelAllBossTelegraphs();
            CancelActiveTelegraph();
            if (_sr != null && _sr.enabled && _sr.sprite != null)
                VfxManager.Instance?.SpawnDeathPop(transform.position, _visualRoot != null ? _visualRoot.lossyScale : Vector3.one, _sr.sprite, _sr.flipX, _lastHitDir);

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
                    int orbExp = Mathf.Max(1, (Config != null ? Config.expValue : 150) / 9);
                    for (int i = 0; i < 9; i++)
                    {
                        float rad = (i * 40f) * Mathf.Deg2Rad;
                        gm.Spawner.SpawnExpOrb(transform.position + new Vector3(Mathf.Cos(rad) * 1.3f, Mathf.Sin(rad) * 1.1f, 0f), orbExp, 5);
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
