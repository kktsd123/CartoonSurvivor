using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CartoonSurvivor
{
    [Serializable]
    public class UpgradeChoice
    {
        public UpgradeChoiceKind Kind;
        public WeaponConfig Weapon;
        public PassiveType Passive;
        public string Title;
        public string Description;
        public string Tag;
        public Color BadgeColor;
    }

    /// <summary>
    /// Manages 360-degree auto-firing urban weapons, evolutions, 3-choice level-up rolls,
    /// and 1-button Active Ultimate / Weapon Combo Ultimates.
    /// </summary>
    public class AutoWeaponSystem : MonoBehaviour
    {
        private class WeaponSlot
        {
            public WeaponConfig Config;
            public int Level;
            public bool IsEvolved;
            public float CooldownTimer;
        }

        private GameCatalog _catalog;
        private SideScrollerPlayer _player;
        private readonly List<WeaponSlot> _owned = new List<WeaponSlot>();

        private PrimaryWeaponType _lastTrackedPrimary = PrimaryWeaponType.Pistol;
        private int _burstRemaining;
        private float _burstGapTimer;
        private WeaponSlot _burstSlot;
        private float _minigunHeat;
        private bool _barrettCharging;
        private float _barrettChargeTimer;
        private EnemyBase _barrettTarget;
        private Vector3 _barrettTargetPos;
        private WeaponSlot _barrettSlot;
        private EnemyBase _lockedPrimaryEnemy;
        private bool _hasPrimaryThreat;

        private int _currentAmmo = 10;
        private int _maxAmmo = 10;
        private bool _isReloading;
        private float _reloadTimer;
        private float _reloadDuration = 1.05f;

        public int PrimaryCurrentAmmo => _currentAmmo;
        public int PrimaryMaxAmmo => _maxAmmo;
        public bool IsPrimaryReloading => _isReloading;
        public float PrimaryReloadProgress => _isReloading && _reloadDuration > 0.01f
            ? Mathf.Clamp01(1f - _reloadTimer / _reloadDuration)
            : 0f;

        public void ResetForStage(GameCatalog catalog, SideScrollerPlayer player)
        {
            _catalog = catalog;
            _player = player;
            _owned.Clear();
            ResetPrimaryWeaponStates();

            if (_catalog == null || _catalog.weapons == null || _catalog.weapons.Count == 0)
            {
                return;
            }

            WeaponConfig starter = null;
            for (int i = 0; i < _catalog.weapons.Count; i++)
            {
                if (_catalog.weapons[i] != null && _catalog.weapons[i].isMainWeapon)
                {
                    starter = _catalog.weapons[i];
                    break;
                }
            }

            if (starter == null)
            {
                starter = _catalog.weapons[0];
            }

            if (starter != null)
            {
                _owned.Add(new WeaponSlot
                {
                    Config = starter,
                    Level = 1,
                    IsEvolved = false,
                    CooldownTimer = 0.18f
                });
            }

            // Airdrop Lv.3+: grant 1 random Lv.1 sub-weapon right at stage start!
            GameManager gm = GameManager.Instance;
            int airdropLv = gm != null && gm.Save != null ? gm.Save.GetTalentLevel(TalentType.Airdrop) : 0;
            if (airdropLv >= 3)
            {
                List<WeaponConfig> subCandidates = new List<WeaponConfig>(3);
                for (int i = 0; i < _catalog.weapons.Count; i++)
                {
                    WeaponConfig w = _catalog.weapons[i];
                    if (w != null && !w.isMainWeapon && w.weaponType != WeaponType.BobaGatling)
                    {
                        subCandidates.Add(w);
                    }
                }
                if (subCandidates.Count > 0)
                {
                    WeaponConfig bonusSub = subCandidates[UnityEngine.Random.Range(0, subCandidates.Count)];
                    _owned.Add(new WeaponSlot
                    {
                        Config = bonusSub,
                        Level = 1,
                        IsEvolved = false,
                        CooldownTimer = 0.45f
                    });
                }
            }
        }

        private void ResetPrimaryWeaponStates()
        {
            _burstRemaining = 0;
            _burstGapTimer = 0f;
            _burstSlot = null;
            _minigunHeat = 0f;
            _barrettCharging = false;
            _barrettChargeTimer = 0f;
            _barrettTarget = null;
            _barrettTargetPos = Vector3.zero;
            _barrettSlot = null;
            _lockedPrimaryEnemy = null;
            _hasPrimaryThreat = false;
            _lastTrackedPrimary = GameManager.Instance != null
                ? GameManager.Instance.ActivePrimaryWeapon
                : PrimaryWeaponType.Pistol;
            _maxAmmo = GetPrimaryMagSize(_lastTrackedPrimary);
            _currentAmmo = _maxAmmo;
            _isReloading = false;
            _reloadTimer = 0f;
            _reloadDuration = GetPrimaryBaseReloadTime(_lastTrackedPrimary);
        }

        private static int GetPrimaryMagSize(PrimaryWeaponType weapon)
        {
            switch (weapon)
            {
                case PrimaryWeaponType.Pistol: return 10;
                case PrimaryWeaponType.Rifle: return 30;
                case PrimaryWeaponType.Minigun: return 80;
                case PrimaryWeaponType.Barrett: return 5;
                default: return 10;
            }
        }

        private static float GetPrimaryBaseReloadTime(PrimaryWeaponType weapon)
        {
            switch (weapon)
            {
                case PrimaryWeaponType.Pistol: return 1.05f;
                case PrimaryWeaponType.Rifle: return 1.45f;
                case PrimaryWeaponType.Minigun: return 2.25f;
                case PrimaryWeaponType.Barrett: return 2.40f;
                default: return 1.05f;
            }
        }

        public void TryManualReload()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.BossWarning))
            {
                return;
            }
            if (_isReloading || _currentAmmo >= _maxAmmo)
            {
                return;
            }
            BeginReload(gm.ActivePrimaryWeapon);
        }

        private void BeginReload(PrimaryWeaponType weapon)
        {
            _isReloading = true;
            _burstRemaining = 0;
            _barrettCharging = false;
            _barrettTarget = null;
            _barrettSlot = null;

            float cdMult = _player != null && _player.Stats != null
                ? Mathf.Max(0.70f, _player.Stats.CooldownMult)
                : 1f;
            _reloadDuration = GetPrimaryBaseReloadTime(weapon) * cdMult;
            _reloadTimer = _reloadDuration;
            SoundManager.Instance?.PlayWeaponSwitch();
        }

        private bool ConsumePrimaryRound(PrimaryWeaponType weapon)
        {
            if (_isReloading || _currentAmmo <= 0)
            {
                if (!_isReloading) BeginReload(weapon);
                return false;
            }

            _currentAmmo = Mathf.Max(0, _currentAmmo - 1);
            if (_currentAmmo <= 0)
            {
                BeginReload(weapon);
            }
            return true;
        }

        public string GetActiveSynergyBadgeText()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.ActiveComboTimer > 0f && !string.IsNullOrEmpty(gm.ActiveComboBadge))
            {
                return $"街头合击: {gm.ActiveComboBadge}!";
            }

            if (OwnsWeaponType(WeaponType.SodaGrenade) && OwnsWeaponType(WeaponType.PowerBankBolt))
            {
                return "街头合击就绪: 超载电爆";
            }

            PrimaryWeaponType primary = gm != null ? gm.ActivePrimaryWeapon : PrimaryWeaponType.Pistol;
            if (OwnsWeaponType(WeaponType.NeonSkateboard) &&
                (primary == PrimaryWeaponType.Rifle || primary == PrimaryWeaponType.Barrett))
            {
                return "街头合击就绪: 爆裂追击";
            }

            if (HasComboUltimate())
            {
                return "组合技: " + GetActiveUltimateName();
            }

            return string.Empty;
        }

        public bool HasComboUltimate()
        {
            return _owned.Count >= 3 ||
                   OwnsWeaponType(WeaponType.SodaGrenade) ||
                   OwnsWeaponType(WeaponType.NeonSkateboard) ||
                   OwnsWeaponType(WeaponType.PowerBankBolt);
        }

        public string GetActiveUltimateName()
        {
            if (_owned.Count >= 3)
            {
                return "都市终极狂潮";
            }
            if (OwnsWeaponType(WeaponType.SodaGrenade))
            {
                return "汽水弹幕狂欢";
            }
            if (OwnsWeaponType(WeaponType.NeonSkateboard))
            {
                return "烈焰风暴环";
            }
            if (OwnsWeaponType(WeaponType.PowerBankBolt))
            {
                return "城市天雷矩阵";
            }
            return "霓虹冲击波";
        }

        /// <summary>
        /// Executes the currently active Ultimate / Combo Ultimate with maximum arcade VFX,
        /// returning its display title for UI toast feedback.
        /// </summary>
        public string CastUltimate()
        {
            string title = GetActiveUltimateName();
            if (_player == null)
            {
                return title;
            }

            Vector3 origin = _player.transform.position;
            float dmgMult = _player.Stats != null ? _player.Stats.DamageMult : 1f;
            float areaMult = _player.Stats != null ? _player.Stats.AreaMult : 1f;
            float baseUltDmg = 56f * dmgMult;
            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;

            if (_owned.Count >= 3)
            {
                // 都市终极狂潮: golden arena shockwave + 6 ring soda blasts + 8 fiery skateboards + 12-target chain lightning!
                VfxManager.Instance?.SpawnScreenClearWave(origin);
                DamageInRadius(spawner, origin, 8.5f * areaMult, baseUltDmg * 1.15f, 5.5f, true);
                CastRingSodaBlasts(origin, 6, 3.8f, baseUltDmg * 0.85f, 2.4f * areaMult);
                CastRadialSkateboards(origin, 8, baseUltDmg * 0.78f, areaMult, true);
                CastArenaLightningStorm(spawner, origin, 12, baseUltDmg * 0.95f, areaMult);
                SoundManager.Instance?.PlayExplosion();
            }
            else if (OwnsWeaponType(WeaponType.SodaGrenade))
            {
                // 汽水弹幕狂欢: 24 radial neon piercing bullets + 6 circular soda shockwave blasts!
                VfxManager.Instance?.SpawnShockwave(origin, 5.2f * areaMult, new Color(1f, 0.34f, 0.64f), 0.44f);
                VfxManager.Instance?.SpawnBurstSparks(origin, new Color(1f, 0.86f, 0.24f), 18, 8.2f, 0.42f);
                CastRadialNeonVolley(origin, 24, baseUltDmg * 0.75f, areaMult);
                CastRingSodaBlasts(origin, 6, 3.5f, baseUltDmg * 0.95f, 2.45f * areaMult);
                SoundManager.Instance?.PlayExplosion();
            }
            else if (OwnsWeaponType(WeaponType.NeonSkateboard))
            {
                // 烈焰风暴环: 8 huge piercing fiery neon skateboards in 360° boomerang ring + dual flame shockwaves!
                VfxManager.Instance?.SpawnShockwave(origin, 5.8f * areaMult, new Color(1f, 0.42f, 0.16f), 0.46f);
                VfxManager.Instance?.SpawnShockwave(origin, 3.8f * areaMult, new Color(1f, 0.85f, 0.20f), 0.34f);
                VfxManager.Instance?.SpawnBurstSparks(origin, new Color(1f, 0.50f, 0.16f), 20, 8.5f, 0.44f);
                DamageInRadius(spawner, origin, 4.6f * areaMult, baseUltDmg * 0.85f, 4.5f, true);
                CastRadialSkateboards(origin, 8, baseUltDmg * 0.95f, areaMult, true);
            }
            else if (OwnsWeaponType(WeaponType.PowerBankBolt))
            {
                // 城市天雷矩阵: strikes up to 12 enemies across arena with jagged sky lightning + chain arcs + stun rings!
                VfxManager.Instance?.SpawnShockwave(origin, 6.2f * areaMult, new Color(0.24f, 0.94f, 1f), 0.45f);
                VfxManager.Instance?.SpawnBurstSparks(origin, new Color(0.45f, 0.96f, 1f), 18, 7.8f, 0.40f);
                CastArenaLightningStorm(spawner, origin, 12, baseUltDmg * 1.15f, areaMult);
            }
            else
            {
                // 霓虹冲击波 (Base): huge expanding dual cyan-gold shockwave + 18 starburst sparks + heavy AOE damage & knockback!
                float blastRadius = 6.6f * areaMult;
                VfxManager.Instance?.SpawnShockwave(origin, blastRadius, new Color(0.20f, 0.96f, 1f), 0.48f);
                VfxManager.Instance?.SpawnShockwave(origin, blastRadius * 0.72f, new Color(1f, 0.86f, 0.22f), 0.36f);
                VfxManager.Instance?.SpawnBurstSparks(origin, new Color(1f, 0.88f, 0.24f), 18, 8.6f, 0.45f);
                DamageInRadius(spawner, origin, blastRadius, baseUltDmg * 1.35f, 6.5f, true);
            }

            GameManager.Instance?.CameraRig?.PunchFov(-2.2f, 0.18f);
            DamagePopup.Spawn(origin + new Vector3(0f, 0.95f, 0f), title + "!", new Color(1f, 0.86f, 0.18f), true);
            return title;
        }

        private void CastRadialNeonVolley(Vector3 origin, int count, float damage, float areaMult)
        {
            Color pink = new Color(1f, 0.28f, 0.64f);
            Color gold = new Color(1f, 0.86f, 0.22f);

            for (int i = 0; i < count; i++)
            {
                float rad = (i * (360f / count)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Color c = (i % 2 == 0) ? pink : gold;
                Projectile.SpawnPlayerProjectile(
                    WeaponType.BobaGatling,
                    origin + (Vector3)(dir * 0.45f),
                    dir * 16.5f,
                    damage,
                    true,
                    5,
                    0f,
                    2.6f,
                    0.34f * areaMult,
                    1.6f,
                    true,
                    c,
                    null,
                    0.50f * areaMult,
                    1,
                    14f);
            }
        }

        private void CastRingSodaBlasts(Vector3 origin, int count, float ringRadius, float damage, float splashRadius)
        {
            Color sodaCyan = new Color(0.24f, 0.96f, 0.85f);
            float startDeg = UnityEngine.Random.Range(0f, 60f);

            for (int i = 0; i < count; i++)
            {
                float rad = (startDeg + i * (360f / count)) * Mathf.Deg2Rad;
                Vector3 target = origin + new Vector3(Mathf.Cos(rad) * ringRadius, Mathf.Sin(rad) * ringRadius * 0.82f, 0f);
                Projectile.SpawnSodaGrenadeLob(
                    origin,
                    target,
                    0.34f + i * 0.03f,
                    damage,
                    true,
                    splashRadius,
                    3.2f,
                    false,
                    sodaCyan,
                    null,
                    0.52f,
                    false);
            }
        }

        private void CastRadialSkateboards(Vector3 origin, int count, float damage, float areaMult, bool evolved)
        {
            Color flame = new Color(1f, 0.36f, 0.16f);
            for (int i = 0; i < count; i++)
            {
                float rad = (i * (360f / count)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Projectile.SpawnPlayerProjectile(
                    WeaponType.NeonSkateboard,
                    origin,
                    dir * 13.5f,
                    damage,
                    true,
                    999,
                    2.0f * areaMult,
                    3.0f,
                    0.56f * areaMult,
                    2.8f,
                    evolved,
                    flame,
                    null,
                    0.68f * areaMult,
                    0,
                    7.5f);
            }
        }

        private void CastArenaLightningStorm(LaneEnemySpawner spawner, Vector3 origin, int maxTargets, float damage, float areaMult)
        {
            Color electric = new Color(0.32f, 0.92f, 1f);
            if (spawner == null || spawner.ActiveEnemies.Count == 0)
            {
                // Show epic arena lightning ring even if arena is momentarily clear.
                for (int i = 0; i < 6; i++)
                {
                    float rad = (i * 60f) * Mathf.Deg2Rad;
                    Vector3 pt = origin + new Vector3(Mathf.Cos(rad) * 4.5f, Mathf.Sin(rad) * 3.2f, 0f);
                    Projectile.SpawnLightningBolt(pt, electric, 0.5f, 0.28f);
                }
                return;
            }

            List<EnemyBase> targets = new List<EnemyBase>(maxTargets);
            IReadOnlyList<EnemyBase> active = spawner.ActiveEnemies;
            for (int i = 0; i < active.Count && targets.Count < maxTargets; i++)
            {
                EnemyBase e = active[i];
                if (e != null && !e.IsDead)
                {
                    targets.Add(e);
                }
            }

            Vector3 prevPos = origin;
            for (int i = 0; i < targets.Count; i++)
            {
                EnemyBase e = targets[i];
                if (e == null || e.IsDead)
                {
                    continue;
                }
                Vector3 pos = e.transform.position;
                VfxManager.Instance?.SpawnLightningArc(prevPos, pos, electric, 0.26f);
                Projectile.ExecutePowerBankStrike(e, damage, true, 1.85f * areaMult, 2.2f, 2, true, electric);
                prevPos = pos;
            }
        }

        private static void DamageInRadius(LaneEnemySpawner spawner, Vector3 center, float radius, float damage, float knockback, bool isCrit)
        {
            if (spawner == null)
            {
                return;
            }

            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
            for (int i = enemies.Count - 1; i >= 0; i--)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead)
                {
                    continue;
                }
                Vector2 delta = (Vector2)e.transform.position - (Vector2)center;
                float r = radius + e.HitRadius;
                if (delta.sqrMagnitude <= r * r)
                {
                    Vector2 kb = delta.sqrMagnitude > 0.001f ? delta.normalized * knockback : Vector2.right * knockback;
                    e.TakeDamage2D(damage, isCrit, kb, 0f, 0.35f);
                }
            }
        }

        public List<UpgradeChoice> RollChoices(int count = 3)
        {
            List<UpgradeChoice> result = new List<UpgradeChoice>(count);
            List<UpgradeChoice> evolutions = new List<UpgradeChoice>();
            List<UpgradeChoice> pool = new List<UpgradeChoice>();

            // 1. Eligible weapon evolutions (Lv >= maxLevel && requiredPassive >= 1).
            for (int i = 0; i < _owned.Count; i++)
            {
                WeaponSlot slot = _owned[i];
                if (slot.Config == null || slot.IsEvolved || slot.Level < slot.Config.maxLevel)
                {
                    continue;
                }

                if (_player != null && _player.Stats != null &&
                    _player.Stats.GetPassiveLevel(slot.Config.requiredPassive) >= 1)
                {
                    evolutions.Add(new UpgradeChoice
                    {
                        Kind = UpgradeChoiceKind.WeaponEvolve,
                        Weapon = slot.Config,
                        Passive = slot.Config.requiredPassive,
                        Title = string.IsNullOrEmpty(slot.Config.evolvedName)
                            ? slot.Config.displayName + "·超武"
                            : slot.Config.evolvedName,
                        Description = string.IsNullOrEmpty(slot.Config.evolvedDescription)
                            ? "突破极限！弹幕威力与特效全面质变"
                            : slot.Config.evolvedDescription,
                        Tag = "超武进化",
                        BadgeColor = new Color(1f, 0.28f, 0.56f)
                    });
                }
            }

            // 2. Weapon unlock or level up.
            if (_catalog != null && _catalog.weapons != null)
            {
                for (int i = 0; i < _catalog.weapons.Count; i++)
                {
                    WeaponConfig cfg = _catalog.weapons[i];
                    if (cfg == null)
                    {
                        continue;
                    }

                    WeaponSlot slot = FindSlot(cfg);
                    if (slot == null)
                    {
                        string desc = cfg.description;
                        if (cfg.weaponType == WeaponType.SodaGrenade ||
                            cfg.weaponType == WeaponType.NeonSkateboard ||
                            cfg.weaponType == WeaponType.PowerBankBolt)
                        {
                            desc = desc + " [解锁组合大招]";
                        }

                        pool.Add(new UpgradeChoice
                        {
                            Kind = UpgradeChoiceKind.WeaponUnlockOrLevel,
                            Weapon = cfg,
                            Title = cfg.displayName,
                            Description = desc,
                            Tag = "新武器",
                            BadgeColor = new Color(0.22f, 0.72f, 1f)
                        });
                    }
                    else if (slot.Level < cfg.maxLevel)
                    {
                        int nextLv = slot.Level + 1;
                        pool.Add(new UpgradeChoice
                        {
                            Kind = UpgradeChoiceKind.WeaponUnlockOrLevel,
                            Weapon = cfg,
                            Title = cfg.displayName,
                            Description = BuildWeaponUpgradeDesc(cfg, nextLv),
                            Tag = $"武器 Lv.{nextLv}",
                            BadgeColor = new Color(1f, 0.72f, 0.16f)
                        });
                    }
                }
            }

            // 3. Urban passives (4 types, max level 5).
            if (_player != null && _player.Stats != null)
            {
                PassiveType[] allPassives =
                {
                    PassiveType.IcedAmericano,
                    PassiveType.MegaPowerBank,
                    PassiveType.LuckyKoi,
                    PassiveType.ShockproofCase
                };

                for (int i = 0; i < allPassives.Length; i++)
                {
                    PassiveType p = allPassives[i];
                    int curLv = _player.Stats.GetPassiveLevel(p);
                    if (curLv < 5)
                    {
                        pool.Add(new UpgradeChoice
                        {
                            Kind = UpgradeChoiceKind.PassiveLevel,
                            Passive = p,
                            Title = PlayerStats.GetPassiveName(p),
                            Description = PlayerStats.GetPassiveDesc(p),
                            Tag = $"被动 Lv.{curLv + 1}",
                            BadgeColor = new Color(0.32f, 0.84f, 0.48f)
                        });
                    }
                }
            }

            Shuffle(evolutions);
            Shuffle(pool);

            for (int i = 0; i < evolutions.Count && result.Count < count; i++)
            {
                result.Add(evolutions[i]);
            }

            for (int i = 0; i < pool.Count && result.Count < count; i++)
            {
                result.Add(pool[i]);
            }

            while (result.Count < count)
            {
                result.Add(new UpgradeChoice
                {
                    Kind = UpgradeChoiceKind.HealAndGold,
                    Title = "豪华煎饼补给包",
                    Description = "立即回复 35% 最大生命值，并获得 40 金币",
                    Tag = "补给",
                    BadgeColor = new Color(0.98f, 0.82f, 0.25f)
                });
            }

            return result;
        }

        public void ApplyChoice(UpgradeChoice choice)
        {
            if (choice == null)
            {
                return;
            }

            switch (choice.Kind)
            {
                case UpgradeChoiceKind.WeaponUnlockOrLevel:
                    if (choice.Weapon != null)
                    {
                        WeaponSlot slot = FindSlot(choice.Weapon);
                        if (slot == null)
                        {
                            _owned.Add(new WeaponSlot
                            {
                                Config = choice.Weapon,
                                Level = 1,
                                IsEvolved = false,
                                CooldownTimer = 0.05f
                            });
                        }
                        else
                        {
                            slot.Level = Mathf.Min(choice.Weapon.maxLevel, slot.Level + 1);
                        }
                    }
                    break;

                case UpgradeChoiceKind.WeaponEvolve:
                    if (choice.Weapon != null)
                    {
                        WeaponSlot slot = FindSlot(choice.Weapon);
                        if (slot != null)
                        {
                            slot.IsEvolved = true;
                            slot.CooldownTimer = 0f;
                            if (GameManager.Instance != null)
                            {
                                GameManager.Instance.ShowToast($"超武觉醒：{choice.Title}！");
                            }
                        }
                    }
                    break;

                case UpgradeChoiceKind.PassiveLevel:
                    if (_player != null && _player.Stats != null)
                    {
                        _player.Stats.AddPassiveLevel(choice.Passive);
                    }
                    break;

                case UpgradeChoiceKind.HealAndGold:
                    if (_player != null)
                    {
                        _player.HealPercent(0.35f);
                    }
                    if (GameManager.Instance != null)
                    {
                        GameManager.Instance.AddGold(40);
                    }
                    break;
            }
        }

        public string GetLoadoutSummary()
        {
            GameManager gm = GameManager.Instance;
            PrimaryWeaponType activePrimary = gm != null ? gm.ActivePrimaryWeapon : PrimaryWeaponType.Pistol;
            string activePrimaryName = SaveData.GetPrimaryWeaponName((int)activePrimary);

            StringBuilder sb = new StringBuilder(128);
            for (int i = 0; i < _owned.Count; i++)
            {
                WeaponSlot slot = _owned[i];
                if (slot.Config == null)
                {
                    continue;
                }
                if (sb.Length > 0)
                {
                    sb.Append(" | ");
                }

                bool isPrimary = slot.Config.isMainWeapon || slot.Config.weaponType == WeaponType.BobaGatling;
                if (slot.IsEvolved)
                {
                    string name = isPrimary
                        ? activePrimaryName
                        : (string.IsNullOrEmpty(slot.Config.evolvedName) ? slot.Config.displayName : slot.Config.evolvedName);
                    sb.Append("超·").Append(name);
                }
                else
                {
                    string name = isPrimary ? activePrimaryName : slot.Config.displayName;
                    sb.Append(name).Append(" Lv.").Append(slot.Level);
                }
            }

            if (_player != null && _player.Stats != null && _player.Stats.Passives != null)
            {
                foreach (KeyValuePair<PassiveType, int> kv in _player.Stats.Passives)
                {
                    if (kv.Value <= 0)
                    {
                        continue;
                    }
                    if (sb.Length > 0)
                    {
                        sb.Append(" | ");
                    }
                    sb.Append(PlayerStats.GetPassiveName(kv.Key)).Append(" Lv.").Append(kv.Value);
                }
            }

            return sb.ToString();
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.BossWarning) || _player == null)
            {
                return;
            }

            float baseDt = Time.deltaTime;
            if (baseDt <= 0f)
            {
                return;
            }

            PrimaryWeaponType activePrimary = gm.ActivePrimaryWeapon;
            if (activePrimary != _lastTrackedPrimary)
            {
                ResetPrimaryWeaponStates();
                _lastTrackedPrimary = activePrimary;
            }

            // Advance magazine reload timer if currently reloading.
            if (_isReloading)
            {
                _reloadTimer -= baseDt;
                if (_reloadTimer <= 0f)
                {
                    _isReloading = false;
                    _reloadTimer = 0f;
                    _currentAmmo = _maxAmmo;
                    SoundManager.Instance?.PlayButtonClick();
                }
            }

            LaneEnemySpawner spawner = gm.Spawner;
            float sightRange = activePrimary == PrimaryWeaponType.Barrett ? 17f : 13.5f;
            Vector3 threatPos = Vector3.zero;
            EnemyBase threatEnemy = null;
            bool hasThreat = spawner != null &&
                             TryFindBestPrimaryThreat(spawner, _player.transform.position, sightRange, out threatEnemy, out threatPos);
            _hasPrimaryThreat = hasThreat;

            bool aimLocked = false;
            if (hasThreat)
            {
                _lockedPrimaryEnemy = threatEnemy;
                Vector2 dirToTarget = (Vector2)threatPos - (Vector2)_player.transform.position;
                Vector2 aimDir = dirToTarget.sqrMagnitude > 0.0001f ? dirToTarget.normalized : _player.LookDir;
                _player.TurnLookToward(aimDir, baseDt, 620f);
                _player.SetAimState(true, aimDir, activePrimary);
                aimLocked = Vector2.Dot(_player.LookDir, aimDir) >= Mathf.Cos(24f * Mathf.Deg2Rad) &&
                            _player.IsAimAligned(aimDir, 24f);
            }
            else if (!_barrettCharging)
            {
                _lockedPrimaryEnemy = null;
                _player.SetAimState(false, _player.LookDir, activePrimary);
            }

            if (activePrimary == PrimaryWeaponType.Minigun)
            {
                _minigunHeat = (hasThreat && aimLocked)
                    ? Mathf.MoveTowards(_minigunHeat, 1f, baseDt / 1.8f)
                    : Mathf.MoveTowards(_minigunHeat, 0f, baseDt * 0.75f);
            }
            else if (_minigunHeat > 0f)
            {
                _minigunHeat = 0f;
            }

            // Advance active Rifle 3-round burst follow-up rounds (only while sightline aligned and ammo remains).
            if (!_isReloading && _burstRemaining > 0 && _burstSlot != null && spawner != null)
            {
                _burstGapTimer -= baseDt;
                if (_burstGapTimer <= 0f)
                {
                    _burstRemaining--;
                    if (FireRifleVolleyRound(_burstSlot, spawner, _player.transform.position))
                    {
                        SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Rifle);
                        if (_isReloading || _currentAmmo <= 0)
                        {
                            _burstRemaining = 0;
                        }
                    }
                    else
                    {
                        _burstRemaining = 0;
                    }
                    if (_burstRemaining > 0)
                    {
                        _burstGapTimer = 0.065f;
                    }
                }
            }

            // Advance active Barrett aim-charge and release heavy sniper round.
            if (!_isReloading && _barrettCharging && _barrettSlot != null && spawner != null)
            {
                UpdateBarrettCharge(gm, spawner, baseDt);
            }

            float rapidMult = gm.RapidFireRemaining > 0f ? 2f : 1f;
            float adrenalineMult = gm.IsAdrenalineActive ? gm.AdrenalineRateMult : 1f;
            float dt = baseDt * rapidMult * adrenalineMult;

            for (int i = 0; i < _owned.Count; i++)
            {
                WeaponSlot slot = _owned[i];
                if (slot.Config == null)
                {
                    continue;
                }

                if (slot.Config.weaponType == WeaponType.BobaGatling && _isReloading)
                {
                    continue;
                }

                if (_barrettCharging && slot == _barrettSlot)
                {
                    continue;
                }

                slot.CooldownTimer -= dt;
                if (slot.CooldownTimer <= 0f)
                {
                    if (TryFireWeapon(slot))
                    {
                        slot.CooldownTimer = ComputeEffectiveCooldown(slot);
                    }
                    else
                    {
                        bool isPrimaryTurning = slot.Config.weaponType == WeaponType.BobaGatling && _hasPrimaryThreat;
                        slot.CooldownTimer = isPrimaryTurning ? 0.03f : 0.12f;
                    }
                }
            }
        }

        private float ComputeEffectiveCooldown(WeaponSlot slot)
        {
            WeaponConfig cfg = slot.Config;
            float lvScale = 1f - cfg.cooldownReductionPerLevel * (slot.Level - 1);
            float statMult = _player != null && _player.Stats != null ? _player.Stats.CooldownMult : 1f;
            float evolveMult = slot.IsEvolved ? 0.76f : 1f;
            float combinedScale = Mathf.Max(0.35f, lvScale * statMult * evolveMult);

            if (cfg.weaponType == WeaponType.BobaGatling)
            {
                PrimaryWeaponType primary = GameManager.Instance != null
                    ? GameManager.Instance.ActivePrimaryWeapon
                    : PrimaryWeaponType.Pistol;
                switch (primary)
                {
                    case PrimaryWeaponType.Pistol:
                        return Mathf.Max(0.24f, 0.58f * combinedScale);
                    case PrimaryWeaponType.Rifle:
                        return Mathf.Max(0.14f, 0.26f * combinedScale);
                    case PrimaryWeaponType.Minigun:
                        float minigunBase = Mathf.Lerp(0.135f, 0.085f, _minigunHeat);
                        return Mathf.Max(0.055f, minigunBase * combinedScale);
                    case PrimaryWeaponType.Barrett:
                        return Mathf.Max(0.70f, 1.45f * combinedScale);
                }
            }

            float cd = cfg.baseCooldown * combinedScale;
            return Mathf.Max(0.11f, cd);
        }

        private float ComputeDamage(WeaponSlot slot, out bool isCrit, float bonusCritRate = 0f)
        {
            WeaponConfig cfg = slot.Config;
            float raw = cfg.baseDamage + cfg.damagePerLevel * (slot.Level - 1);
            if (slot.IsEvolved)
            {
                raw *= 1.45f;
            }

            GameManager gm = GameManager.Instance;
            SaveData save = gm != null ? gm.Save : null;
            PlayerStats stats = _player != null ? _player.Stats : null;
            float dmgMult = stats != null ? stats.DamageMult : 1f;
            float critRate = (stats != null ? stats.CritRate : 0.08f) + bonusCritRate;
            float critMult = stats != null ? stats.CritMult : 1.75f;

            if (gm != null && gm.IsAdrenalineActive)
            {
                critRate += gm.AdrenalineCritBonus;
            }

            if (save != null)
            {
                switch (cfg.weaponType)
                {
                    case WeaponType.BobaGatling:
                        critMult += save.GetTalentLevel(TalentType.Attack) * 0.04f;
                        break;
                    case WeaponType.NeonSkateboard:
                        dmgMult *= 1f + save.GetTalentLevel(TalentType.MoveSpeed) * 0.12f;
                        break;
                    case WeaponType.SodaGrenade:
                        dmgMult *= 1f + save.GetTalentLevel(TalentType.GoldGain) * 0.12f;
                        break;
                    case WeaponType.PowerBankBolt:
                        dmgMult *= 1f + save.GetTalentLevel(TalentType.Magnet) * 0.12f;
                        break;
                }
            }

            if (slot.IsEvolved && cfg.weaponType == WeaponType.BobaGatling)
            {
                critRate += 0.16f;
            }

            isCrit = UnityEngine.Random.value < Mathf.Clamp01(critRate);
            float finalDmg = raw * dmgMult * (isCrit ? critMult : 1f);
            return Mathf.Max(1f, finalDmg);
        }

        private bool TryFireWeapon(WeaponSlot slot)
        {
            WeaponConfig cfg = slot.Config;
            LaneEnemySpawner spawner = GameManager.Instance != null ? GameManager.Instance.Spawner : null;
            if (spawner == null)
            {
                return false;
            }

            Vector3 origin = _player.transform.position;
            PlayerStats stats = _player.Stats;
            float areaMult = stats != null ? stats.AreaMult : 1f;
            float kbMult = stats != null ? stats.KnockbackMult : 1f;
            int bonusProj = stats != null ? stats.BonusProjectiles : 0;
            int bonusPierce = stats != null ? stats.BonusPierce : 0;
            Color color = slot.IsEvolved ? cfg.evolvedColor : cfg.projectileColor;

            bool fired = false;
            switch (cfg.weaponType)
            {
                case WeaponType.BobaGatling:
                    fired = FireBobaGatling(slot, spawner, origin, areaMult, kbMult, bonusProj, bonusPierce, color);
                    break;
                case WeaponType.SodaGrenade:
                    fired = FireSodaGrenade(slot, spawner, origin, areaMult, kbMult, bonusProj, color);
                    break;
                case WeaponType.NeonSkateboard:
                    fired = FireNeonSkateboard(slot, spawner, origin, areaMult, kbMult, bonusProj, color);
                    break;
                case WeaponType.PowerBankBolt:
                    fired = FirePowerBankBolt(slot, spawner, origin, areaMult, kbMult, bonusProj, color);
                    break;
            }

            if (fired)
            {
                if (cfg.weaponType == WeaponType.BobaGatling)
                {
                    PrimaryWeaponType activePrimary = GameManager.Instance != null
                        ? GameManager.Instance.ActivePrimaryWeapon
                        : PrimaryWeaponType.Pistol;
                    if (activePrimary != PrimaryWeaponType.Barrett)
                    {
                        SoundManager.Instance?.PlayPrimaryShoot(activePrimary);
                    }
                }
                else
                {
                    SoundManager.Instance?.PlayShoot(cfg.weaponType);
                }
            }

            return fired;
        }

        private bool FireBobaGatling(
            WeaponSlot slot,
            LaneEnemySpawner spawner,
            Vector3 origin,
            float areaMult,
            float kbMult,
            int bonusProj,
            int bonusPierce,
            Color color)
        {
            WeaponConfig cfg = slot.Config;
            GameManager gm = GameManager.Instance;
            PrimaryWeaponType primary = gm != null ? gm.ActivePrimaryWeapon : PrimaryWeaponType.Pistol;

            if (_isReloading)
            {
                return false;
            }

            if (primary == PrimaryWeaponType.Barrett)
            {
                return BeginBarrettCharge(slot, spawner, origin);
            }

            if (primary == PrimaryWeaponType.Rifle)
            {
                if (!FireRifleVolleyRound(slot, spawner, origin))
                {
                    return false;
                }
                if (!_isReloading && _currentAmmo > 0)
                {
                    _burstSlot = slot;
                    _burstRemaining = Mathf.Min(2, _currentAmmo);
                    _burstGapTimer = 0.065f;
                }
                return true;
            }

            Vector3 targetPos;
            if (!TryFindBestPrimaryThreat(spawner, origin, cfg.range, out _, out targetPos))
            {
                _player.SetAimState(false, _player.LookDir, primary);
                return false;
            }

            Vector2 baseDir = ((Vector2)targetPos - (Vector2)origin).normalized;
            if (baseDir.sqrMagnitude < 0.001f)
            {
                baseDir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            }

            // Strict Sightline Gate: wait until smooth TurnLookToward aligns gaze/body/barrel within 24 deg!
            if (Vector2.Dot(_player.LookDir, baseDir) < Mathf.Cos(24f * Mathf.Deg2Rad) || !_player.IsAimAligned(baseDir, 24f))
            {
                return false;
            }
            _player.SetAimState(true, baseDir, primary);

            int projCount = cfg.baseProjectileCount + bonusProj + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0);
            if (slot.IsEvolved)
            {
                projCount = Mathf.Max(projCount + 2, projCount * 2 - 1);
            }
            projCount = Mathf.Clamp(projCount, 1, 7);

            int pierce = cfg.basePierce + bonusPierce + (slot.Level >= 4 ? 1 : 0) + (slot.IsEvolved ? 4 : 0);
            int bounces = slot.IsEvolved ? 1 : 0;
            Vector3 muzzlePos = _player.GetMuzzleWorldPos(baseDir);
            float atkSpeedBonus = gm != null && gm.Save != null ? (1f + gm.Save.GetTalentLevel(TalentType.Attack) * 0.04f) : 1f;

            if (primary == PrimaryWeaponType.Minigun)
            {
                if (!ConsumePrimaryRound(PrimaryWeaponType.Minigun)) return false;

                // Minigun: low per-bullet dmg (0.58x), blistering rapid fire (0.085s), 80-round drum, slight wild spread ±8.5°.
                Color tracerGold = new Color(1f, 0.80f, 0.16f);
                Color tracerOrange = new Color(1f, 0.44f, 0.14f);
                float speed = cfg.projectileSpeed * (slot.IsEvolved ? 1.24f : 1.08f) * atkSpeedBonus;
                float visualScale = cfg.projectileScale * areaMult * (slot.IsEvolved ? 1.12f : 0.96f);
                float spreadStep = projCount > 1 ? 7.5f : 0f;

                VfxManager.Instance?.SpawnMuzzleFlash(muzzlePos, baseDir, tracerOrange);
                _player.TriggerShootRecoil(baseDir, 1.12f + _minigunHeat * 0.25f);

                for (int i = 0; i < projCount; i++)
                {
                    float baseOffset = (i - (projCount - 1) * 0.5f) * spreadStep;
                    float wildJitter = UnityEngine.Random.Range(-8.5f, 8.5f);
                    Vector2 dir = RotateVector2(baseDir, baseOffset + wildJitter);
                    float dmg = ComputeDamage(slot, out bool isCrit) * 0.58f;
                    Color shotColor = (i % 2 == 0) ? tracerGold : tracerOrange;

                    Projectile.SpawnPlayerProjectile(
                        WeaponType.BobaGatling,
                        muzzlePos,
                        dir * speed,
                        dmg,
                        isCrit,
                        pierce,
                        0f,
                        cfg.knockback * kbMult * 0.9f,
                        0.26f * areaMult,
                        1.55f,
                        slot.IsEvolved,
                        shotColor,
                        cfg.projectileSprite,
                        visualScale,
                        bounces,
                        cfg.range);
                }

                return true;
            }

            if (!ConsumePrimaryRound(PrimaryWeaponType.Pistol)) return false;

            // Pistol (default): starter sidearm — low dmg (0.68x), measured 0.58s fire interval, 10-round mag, fast 1.05s reload.
            Color pistolGold = new Color(1f, 0.88f, 0.26f);
            Color pistolCyan = new Color(0.24f, 0.96f, 1f);
            float pistolSpeed = 18.5f * (slot.IsEvolved ? 1.20f : 1f) * atkSpeedBonus;
            float pistolScale = cfg.projectileScale * areaMult * (slot.IsEvolved ? 1.16f : 1f);
            float pistolSpreadStep = projCount > 1 ? 8.0f : 0f;

            VfxManager.Instance?.SpawnMuzzleFlash(muzzlePos, baseDir, pistolCyan);
            _player.TriggerShootRecoil(baseDir, 0.55f);

            for (int i = 0; i < projCount; i++)
            {
                float offsetAngle = (i - (projCount - 1) * 0.5f) * pistolSpreadStep;
                Vector2 dir = RotateVector2(baseDir, offsetAngle);
                float dmg = ComputeDamage(slot, out bool isCrit, 0.12f) * 0.68f;
                Color shotColor = (i % 2 == 0) ? pistolGold : pistolCyan;

                Projectile.SpawnPlayerProjectile(
                    WeaponType.BobaGatling,
                    muzzlePos,
                    dir * pistolSpeed,
                    dmg,
                    isCrit,
                    pierce,
                    0f,
                    cfg.knockback * kbMult,
                    0.28f * areaMult,
                    1.65f,
                    slot.IsEvolved,
                    shotColor,
                    cfg.projectileSprite,
                    pistolScale,
                    bounces,
                    cfg.range);
            }

            return true;
        }

        private bool FireRifleVolleyRound(WeaponSlot slot, LaneEnemySpawner spawner, Vector3 origin)
        {
            if (_isReloading) return false;
            WeaponConfig cfg = slot.Config;
            if (!TryFindBestPrimaryThreat(spawner, origin, cfg.range + 1.2f, out _, out Vector3 targetPos))
            {
                _player.SetAimState(false, _player.LookDir, PrimaryWeaponType.Rifle);
                return false;
            }

            PlayerStats stats = _player.Stats;
            float areaMult = stats != null ? stats.AreaMult : 1f;
            float kbMult = stats != null ? stats.KnockbackMult : 1f;
            int bonusProj = stats != null ? stats.BonusProjectiles : 0;
            int bonusPierce = stats != null ? stats.BonusPierce : 0;

            Vector2 baseDir = ((Vector2)targetPos - (Vector2)origin).normalized;
            if (baseDir.sqrMagnitude < 0.001f)
            {
                baseDir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            }
            if (Vector2.Dot(_player.LookDir, baseDir) < Mathf.Cos(24f * Mathf.Deg2Rad) || !_player.IsAimAligned(baseDir, 24f))
            {
                return false;
            }
            if (!ConsumePrimaryRound(PrimaryWeaponType.Rifle)) return false;

            _player.SetAimState(true, baseDir, PrimaryWeaponType.Rifle);

            Vector3 muzzlePos = _player.GetMuzzleWorldPos(baseDir);
            Color rifleOrange = new Color(1f, 0.62f, 0.16f);
            Color rifleGold = new Color(1f, 0.88f, 0.28f);

            VfxManager.Instance?.SpawnMuzzleFlash(muzzlePos, baseDir, rifleOrange);
            _player.TriggerShootRecoil(baseDir, 0.85f);

            int projCount = cfg.baseProjectileCount + bonusProj + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0);
            if (slot.IsEvolved)
            {
                projCount = Mathf.Max(projCount + 1, projCount * 2 - 1);
            }
            projCount = Mathf.Clamp(projCount, 1, 6);

            int pierce = cfg.basePierce + 1 + bonusPierce + (slot.Level >= 4 ? 1 : 0) + (slot.IsEvolved ? 4 : 0);
            int bounces = slot.IsEvolved ? 1 : 0;
            float spreadStep = projCount > 1 ? 6.5f : 0f;
            GameManager gm = GameManager.Instance;
            float atkSpeedBonus = gm != null && gm.Save != null ? (1f + gm.Save.GetTalentLevel(TalentType.Attack) * 0.04f) : 1f;
            float speed = cfg.projectileSpeed * (slot.IsEvolved ? 1.32f : 1.18f) * atkSpeedBonus;
            float visualScale = cfg.projectileScale * areaMult * (slot.IsEvolved ? 1.15f : 1.02f);

            for (int i = 0; i < projCount; i++)
            {
                float offsetAngle = (i - (projCount - 1) * 0.5f) * spreadStep;
                Vector2 dir = RotateVector2(baseDir, offsetAngle);
                float dmg = ComputeDamage(slot, out bool isCrit) * 1.00f;
                Color shotColor = (i % 2 == 0) ? rifleOrange : rifleGold;

                Projectile.SpawnPlayerProjectile(
                    WeaponType.BobaGatling,
                    muzzlePos,
                    dir * speed,
                    dmg,
                    isCrit,
                    pierce,
                    0f,
                    cfg.knockback * kbMult * 1.05f,
                    0.29f * areaMult,
                    1.65f,
                    slot.IsEvolved,
                    shotColor,
                    cfg.projectileSprite,
                    visualScale,
                    bounces,
                    cfg.range + 1.5f,
                    false,
                    true);
            }

            return true;
        }

        private bool BeginBarrettCharge(WeaponSlot slot, LaneEnemySpawner spawner, Vector3 origin)
        {
            if (_barrettCharging)
            {
                return true;
            }

            float lockRange = Mathf.Max(16f, slot.Config.range + 4f);
            if (!TryFindBestPrimaryThreat(spawner, origin, lockRange, out EnemyBase targetEnemy, out Vector3 targetPos))
            {
                _player.SetAimState(false, _player.LookDir, PrimaryWeaponType.Barrett);
                return false;
            }

            Vector2 dir = ((Vector2)targetPos - (Vector2)origin).normalized;
            if (dir.sqrMagnitude < 0.001f) dir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            if (Vector2.Dot(_player.LookDir, dir) < Mathf.Cos(24f * Mathf.Deg2Rad) || !_player.IsAimAligned(dir, 24f))
            {
                return false;
            }

            _barrettCharging = true;
            _barrettChargeTimer = 0.26f;
            _barrettTarget = targetEnemy;
            _barrettTargetPos = targetPos;
            _barrettSlot = slot;

            _player.SetAimState(true, dir, PrimaryWeaponType.Barrett);
            return true;
        }

        private void UpdateBarrettCharge(GameManager gm, LaneEnemySpawner spawner, float dt)
        {
            Vector3 origin = _player.transform.position;
            if (_barrettTarget != null && !_barrettTarget.IsDead)
            {
                _barrettTargetPos = _barrettTarget.transform.position;
            }
            else if (TryFindBestPrimaryThreat(spawner, origin, 18f, out EnemyBase relock, out Vector3 relockPos))
            {
                _barrettTarget = relock;
                _barrettTargetPos = relockPos;
            }

            Vector2 dir = ((Vector2)_barrettTargetPos - (Vector2)origin).normalized;
            if (dir.sqrMagnitude < 0.001f)
            {
                dir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            }
            _player.TurnLookToward(dir, dt, 620f);
            _player.SetAimState(true, dir, PrimaryWeaponType.Barrett);

            _barrettChargeTimer -= dt;
            Vector3 muzzlePos = _player.GetMuzzleWorldPos(dir);

            if (_barrettChargeTimer > 0f)
            {
                return;
            }

            // Hold release until hero's gaze/barrel is strictly aligned within 24 deg.
            if (Vector2.Dot(_player.LookDir, dir) < Mathf.Cos(24f * Mathf.Deg2Rad) || !_player.IsAimAligned(dir, 24f))
            {
                return;
            }

            WeaponSlot slot = _barrettSlot;
            _barrettCharging = false;
            _barrettTarget = null;
            _barrettSlot = null;

            if (slot == null || slot.Config == null || !ConsumePrimaryRound(PrimaryWeaponType.Barrett))
            {
                return;
            }

            WeaponConfig cfg = slot.Config;
            PlayerStats stats = _player.Stats;
            float areaMult = stats != null ? stats.AreaMult : 1f;
            float kbMult = stats != null ? stats.KnockbackMult : 1f;
            int bonusProj = stats != null ? stats.BonusProjectiles : 0;
            int bonusPierce = stats != null ? stats.BonusPierce : 0;

            int projCount = 1 + (slot.Level >= 5 ? 1 : 0) + (bonusProj > 0 ? 1 : 0) + (slot.IsEvolved ? 1 : 0);
            projCount = Mathf.Clamp(projCount, 1, 3);
            float spreadStep = projCount > 1 ? 3.5f : 0f;
            int pierce = 12 + bonusPierce + (slot.IsEvolved ? 6 : 0);
            float atkSpeedBonus = gm != null && gm.Save != null ? (1f + gm.Save.GetTalentLevel(TalentType.Attack) * 0.04f) : 1f;
            Color sniperColor = new Color(1f, 0.30f, 0.16f);
            Color sniperCore = new Color(1f, 0.90f, 0.28f);

            VfxManager.Instance?.SpawnMuzzleFlash(muzzlePos, dir, sniperColor);
            VfxManager.Instance?.SpawnShockwave(muzzlePos, 2.2f, sniperColor, 0.26f);
            VfxManager.Instance?.SpawnBurstSparks(muzzlePos, sniperCore, 10, 7.5f, 0.26f);
            _player.TriggerShootRecoil(dir, 1.55f);

            for (int i = 0; i < projCount; i++)
            {
                float offsetAngle = (i - (projCount - 1) * 0.5f) * spreadStep;
                Vector2 shotDir = RotateVector2(dir, offsetAngle);
                float dmg = ComputeDamage(slot, out bool isCrit, 0.30f) * 4.80f;

                Projectile.SpawnPlayerProjectile(
                    WeaponType.BobaGatling,
                    muzzlePos,
                    shotDir * (36f * atkSpeedBonus),
                    dmg,
                    isCrit,
                    pierce,
                    0f,
                    cfg.knockback * kbMult * 2.2f,
                    0.36f * areaMult,
                    1.25f,
                    slot.IsEvolved,
                    i == 0 ? sniperColor : sniperCore,
                    cfg.projectileSprite,
                    cfg.projectileScale * areaMult * 1.45f,
                    slot.IsEvolved ? 1 : 0,
                    24f,
                    false,
                    true);
            }

            SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Barrett);
            gm.TriggerHitstop(0.036f, 0.14f, 0.20f);
            gm.CameraRig?.PunchFov(-2.0f, 0.16f);
            slot.CooldownTimer = ComputeEffectiveCooldown(slot);
        }

        private bool FireSodaGrenade(
            WeaponSlot slot,
            LaneEnemySpawner spawner,
            Vector3 origin,
            float areaMult,
            float kbMult,
            int bonusProj,
            Color color)
        {
            WeaponConfig cfg = slot.Config;
            int count = cfg.baseProjectileCount + (slot.Level >= 4 ? 1 : 0) + (slot.IsEvolved ? 1 : 0) + (bonusProj > 0 ? 1 : 0);
            count = Mathf.Clamp(count, 1, 4);

            EnemyBase primary = spawner.FindNearestEnemy(origin, cfg.range);
            if (primary == null && SupplyCrate.ActiveCrates.Count == 0)
            {
                return false;
            }

            int goldGainLv = GameManager.Instance != null && GameManager.Instance.Save != null
                ? GameManager.Instance.Save.GetTalentLevel(TalentType.GoldGain)
                : 0;
            float splash = Mathf.Max(1.75f, cfg.splashRadius) * (1f + 0.12f * (slot.Level - 1)) * areaMult * (slot.IsEvolved ? 1.28f : 1f) * (1f + goldGainLv * 0.10f);
            Vector2 recoilDir = _player.MoveAimDir.sqrMagnitude > 0.01f ? _player.MoveAimDir.normalized : Vector2.right;

            for (int i = 0; i < count; i++)
            {
                EnemyBase target = i == 0 ? primary : spawner.FindRandomEnemy(origin, cfg.range);
                Vector3 targetPos;
                if (target != null)
                {
                    targetPos = target.transform.position;
                }
                else if (SupplyCrate.ActiveCrates.Count > 0 && SupplyCrate.ActiveCrates[0] != null)
                {
                    targetPos = SupplyCrate.ActiveCrates[0].transform.position;
                }
                else
                {
                    targetPos = origin + (Vector3)(recoilDir * 4.5f);
                }

                if (i == 0)
                {
                    Vector2 toTarget = (Vector2)targetPos - (Vector2)origin;
                    if (toTarget.sqrMagnitude > 0.001f) recoilDir = toTarget.normalized;
                    _player.TriggerShootRecoil(recoilDir, 1.25f);
                }

                if (i > 0)
                {
                    targetPos += new Vector3(UnityEngine.Random.Range(-1.1f, 1.1f), UnityEngine.Random.Range(-0.9f, 0.9f), 0f);
                }

                float dist = Vector2.Distance(origin, targetPos);
                float flightDur = Mathf.Clamp(dist / Mathf.Max(7.5f, cfg.projectileSpeed), 0.36f, 0.78f);
                float dmg = ComputeDamage(slot, out bool isCrit);

                Projectile.SpawnSodaGrenadeLob(
                    origin,
                    targetPos,
                    flightDur,
                    dmg,
                    isCrit,
                    splash,
                    cfg.knockback * kbMult,
                    slot.IsEvolved,
                    color,
                    cfg.projectileSprite,
                    cfg.projectileScale * areaMult);
            }

            return true;
        }

        private bool FireNeonSkateboard(
            WeaponSlot slot,
            LaneEnemySpawner spawner,
            Vector3 origin,
            float areaMult,
            float kbMult,
            int bonusProj,
            Color color)
        {
            WeaponConfig cfg = slot.Config;
            EnemyBase nearest = spawner.FindNearestEnemy(origin, cfg.range + 2f);
            if (nearest == null && SupplyCrate.ActiveCrates.Count == 0)
            {
                return false;
            }

            Vector2 baseDir = nearest != null
                ? ((Vector2)nearest.transform.position - (Vector2)origin).normalized
                : (_player.MoveAimDir.sqrMagnitude > 0.01f ? _player.MoveAimDir.normalized : Vector2.right);
            if (baseDir.sqrMagnitude < 0.001f)
            {
                baseDir = Vector2.right;
            }

            int moveSpeedLv = GameManager.Instance != null && GameManager.Instance.Save != null
                ? GameManager.Instance.Save.GetTalentLevel(TalentType.MoveSpeed)
                : 0;
            int launches = 1 + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0) + (bonusProj > 0 ? 1 : 0) + (slot.IsEvolved ? 2 : 0) + (moveSpeedLv >= 5 ? 1 : 0);
            launches = Mathf.Clamp(launches, 1, 7);

            float speed = cfg.projectileSpeed * (slot.IsEvolved ? 1.42f : 1.05f);
            float range = Mathf.Min(8.5f, cfg.range * (0.72f + 0.06f * (slot.Level - 1)) * (slot.IsEvolved ? 1.15f : 1f));
            float splash = Mathf.Max(1.55f, cfg.splashRadius) * areaMult;
            float angleStep = 360f / launches;
            _player.TriggerShootRecoil(baseDir, 1.25f);

            for (int i = 0; i < launches; i++)
            {
                Vector2 dir = RotateVector2(baseDir, i * angleStep);
                float dmg = ComputeDamage(slot, out bool isCrit);

                Projectile.SpawnPlayerProjectile(
                    WeaponType.NeonSkateboard,
                    origin,
                    dir * speed,
                    dmg,
                    isCrit,
                    999,
                    splash,
                    cfg.knockback * kbMult,
                    0.48f * areaMult,
                    3.0f,
                    slot.IsEvolved,
                    color,
                    cfg.projectileSprite,
                    cfg.projectileScale * areaMult * 1.18f,
                    0,
                    range);
            }

            return true;
        }

        private bool FirePowerBankBolt(
            WeaponSlot slot,
            LaneEnemySpawner spawner,
            Vector3 origin,
            float areaMult,
            float kbMult,
            int bonusProj,
            Color color)
        {
            WeaponConfig cfg = slot.Config;
            int magnetLv = GameManager.Instance != null && GameManager.Instance.Save != null
                ? GameManager.Instance.Save.GetTalentLevel(TalentType.Magnet)
                : 0;
            int strikes = cfg.baseProjectileCount + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0) + (bonusProj > 0 ? 1 : 0) + (slot.IsEvolved ? 2 : 0) + (magnetLv >= 3 ? 1 : 0);
            strikes = Mathf.Clamp(strikes, 1, 7);

            EnemyBase firstTarget = spawner.FindRandomEnemy(origin, cfg.range);
            if (firstTarget == null)
            {
                return false;
            }

            int chains = 1 + (slot.Level / 2) + (slot.IsEvolved ? 3 : 0);
            float splash = Mathf.Max(1.25f, cfg.splashRadius) * areaMult * (slot.IsEvolved ? 1.32f : 1f);
            Vector2 strikeDir = (Vector2)firstTarget.transform.position - (Vector2)origin;
            _player.TriggerShootRecoil(strikeDir.sqrMagnitude > 0.001f ? strikeDir.normalized : Vector2.right, 1.0f);

            for (int i = 0; i < strikes; i++)
            {
                EnemyBase target = i == 0 ? firstTarget : spawner.FindRandomEnemy(origin, cfg.range);
                if (target == null || target.IsDead)
                {
                    continue;
                }

                float dmg = ComputeDamage(slot, out bool isCrit);
                Projectile.ExecutePowerBankStrike(
                    target,
                    dmg,
                    isCrit,
                    splash,
                    cfg.knockback * kbMult,
                    chains,
                    slot.IsEvolved,
                    color);
            }

            return true;
        }

        private bool TryFindBestPrimaryThreat(LaneEnemySpawner spawner, Vector3 origin, float range, out EnemyBase enemyOut, out Vector3 targetPos)
        {
            enemyOut = null;
            targetPos = Vector3.zero;
            if (spawner == null || _player == null)
            {
                return false;
            }

            float rangeSqr = range * range;
            Vector2 look = _player.LookDir.sqrMagnitude > 0.001f ? _player.LookDir.normalized : new Vector2(_player.FacingDir, 0f);
            EnemyBase bestEnemy = null;
            float bestScore = float.MaxValue;
            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead) continue;
                Vector2 delta = (Vector2)e.transform.position - (Vector2)origin;
                float d2 = delta.sqrMagnitude;
                if (d2 > rangeSqr) continue;

                float dist = Mathf.Sqrt(d2);
                float dot = dist > 0.001f ? Vector2.Dot(look, delta / dist) : 1f;
                // Prefer nearest threat; slight tie-breaker for enemies near LookDir and current locked target to prevent jitter.
                float score = dist - dot * 1.15f - (e == _lockedPrimaryEnemy ? 0.65f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestEnemy = e;
                }
            }

            if (bestEnemy != null)
            {
                enemyOut = bestEnemy;
                targetPos = bestEnemy.transform.position;
                return true;
            }

            float bestCrateDistSqr = rangeSqr;
            SupplyCrate bestCrate = null;
            for (int i = 0; i < SupplyCrate.ActiveCrates.Count; i++)
            {
                SupplyCrate crate = SupplyCrate.ActiveCrates[i];
                if (crate == null || crate.IsBroken) continue;
                float d2 = ((Vector2)crate.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 < bestCrateDistSqr)
                {
                    bestCrateDistSqr = d2;
                    bestCrate = crate;
                }
            }

            if (bestCrate != null)
            {
                targetPos = bestCrate.transform.position;
                return true;
            }

            float bestBarrelDistSqr = rangeSqr;
            OilBarrel bestBarrel = null;
            for (int i = 0; i < OilBarrel.ActiveBarrels.Count; i++)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated) continue;
                float d2 = ((Vector2)barrel.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 < bestBarrelDistSqr)
                {
                    bestBarrelDistSqr = d2;
                    bestBarrel = barrel;
                }
            }

            if (bestBarrel != null)
            {
                targetPos = bestBarrel.transform.position;
                return true;
            }

            return false;
        }

        private bool TryFindPrimarySightTarget(LaneEnemySpawner spawner, Vector3 origin, float range, out EnemyBase enemyOut, out Vector3 targetPos)
        {
            enemyOut = null;
            targetPos = Vector3.zero;
            if (spawner == null || _player == null)
            {
                return false;
            }

            float rangeSqr = range * range;
            EnemyBase bestEnemy = null;
            float bestEnemyDistSqr = rangeSqr;
            IReadOnlyList<EnemyBase> enemies = spawner.ActiveEnemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyBase e = enemies[i];
                if (e == null || e.IsDead) continue;
                float d2 = ((Vector2)e.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 <= bestEnemyDistSqr && _player.IsTargetInSight(e.transform.position))
                {
                    bestEnemyDistSqr = d2;
                    bestEnemy = e;
                }
            }

            if (bestEnemy != null)
            {
                enemyOut = bestEnemy;
                targetPos = bestEnemy.transform.position;
                return true;
            }

            float bestCrateDistSqr = rangeSqr;
            SupplyCrate bestCrate = null;
            for (int i = 0; i < SupplyCrate.ActiveCrates.Count; i++)
            {
                SupplyCrate crate = SupplyCrate.ActiveCrates[i];
                if (crate == null || crate.IsBroken) continue;
                float d2 = ((Vector2)crate.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 <= bestCrateDistSqr && _player.IsTargetInSight(crate.transform.position))
                {
                    bestCrateDistSqr = d2;
                    bestCrate = crate;
                }
            }

            if (bestCrate != null)
            {
                targetPos = bestCrate.transform.position;
                return true;
            }

            float bestBarrelDistSqr = rangeSqr;
            OilBarrel bestBarrel = null;
            for (int i = 0; i < OilBarrel.ActiveBarrels.Count; i++)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated) continue;
                float d2 = ((Vector2)barrel.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 <= bestBarrelDistSqr && _player.IsTargetInSight(barrel.transform.position))
                {
                    bestBarrelDistSqr = d2;
                    bestBarrel = barrel;
                }
            }

            if (bestBarrel != null)
            {
                targetPos = bestBarrel.transform.position;
                return true;
            }

            return false;
        }

        private bool TryFindAimTarget(LaneEnemySpawner spawner, Vector3 origin, float range, out Vector3 targetPos)
        {
            EnemyBase nearest = spawner.FindNearestEnemy(origin, range);
            if (nearest != null)
            {
                targetPos = nearest.transform.position;
                return true;
            }

            float bestDistSqr = range * range;
            SupplyCrate bestCrate = null;
            for (int i = 0; i < SupplyCrate.ActiveCrates.Count; i++)
            {
                SupplyCrate crate = SupplyCrate.ActiveCrates[i];
                if (crate == null || crate.IsBroken)
                {
                    continue;
                }
                float d2 = ((Vector2)crate.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 < bestDistSqr)
                {
                    bestDistSqr = d2;
                    bestCrate = crate;
                }
            }

            if (bestCrate != null)
            {
                targetPos = bestCrate.transform.position;
                return true;
            }

            OilBarrel bestBarrel = null;
            float bestBarrelDistSqr = range * range;
            for (int i = 0; i < OilBarrel.ActiveBarrels.Count; i++)
            {
                OilBarrel barrel = OilBarrel.ActiveBarrels[i];
                if (barrel == null || barrel.IsDetonated)
                {
                    continue;
                }
                float d2 = ((Vector2)barrel.transform.position - (Vector2)origin).sqrMagnitude;
                if (d2 < bestBarrelDistSqr)
                {
                    bestBarrelDistSqr = d2;
                    bestBarrel = barrel;
                }
            }

            if (bestBarrel != null)
            {
                targetPos = bestBarrel.transform.position;
                return true;
            }

            targetPos = Vector3.zero;
            return false;
        }

        private bool OwnsWeaponType(WeaponType type)
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i].Config != null && _owned[i].Config.weaponType == type)
                {
                    return true;
                }
            }
            return false;
        }

        private WeaponSlot FindSlot(WeaponConfig cfg)
        {
            for (int i = 0; i < _owned.Count; i++)
            {
                if (_owned[i].Config == cfg)
                {
                    return _owned[i];
                }
            }
            return null;
        }

        private static string BuildWeaponUpgradeDesc(WeaponConfig cfg, int nextLv)
        {
            switch (cfg.weaponType)
            {
                case WeaponType.BobaGatling:
                    return nextLv == 3 || nextLv == 5
                        ? $"伤害+{cfg.damagePerLevel:0}，弹道+1，射速提升"
                        : (nextLv == 4 ? $"伤害+{cfg.damagePerLevel:0}，穿透+1，射速提升" : $"伤害+{cfg.damagePerLevel:0}，冷却缩短");
                case WeaponType.SodaGrenade:
                    return nextLv == 4
                        ? $"伤害+{cfg.damagePerLevel:0}，投掷数+1，爆炸减速范围扩大"
                        : $"伤害+{cfg.damagePerLevel:0}，爆炸减速范围+12%";
                case WeaponType.NeonSkateboard:
                    return nextLv == 3 || nextLv == 5
                        ? $"伤害+{cfg.damagePerLevel:0}，360度环形滑板数+1"
                        : $"伤害+{cfg.damagePerLevel:0}，滑行射程与攻速提升";
                case WeaponType.PowerBankBolt:
                    return nextLv == 3 || nextLv == 5
                        ? $"伤害+{cfg.damagePerLevel:0}，落雷数+1，链式电弧眩晕"
                        : $"伤害+{cfg.damagePerLevel:0}，连锁跳跃与眩晕强化";
                default:
                    return $"伤害+{cfg.damagePerLevel:0}，冷却缩短";
            }
        }

        private static Vector2 RotateVector2(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                T tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
