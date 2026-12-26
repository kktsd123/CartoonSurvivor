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
        public string Title, Description, Tag;
        public Color BadgeColor;
    }

    public class AutoWeaponSystem : MonoBehaviour
    {
        private class WeaponSlot
        {
            public WeaponConfig Config;
            public int Level;
            public bool IsEvolved;
            public float CooldownTimer;
        }

        private readonly struct PrimarySpec
        {
            public readonly int Mag, PierceBonus;
            public readonly float Reload, BaseCd, MinCd, DmgMult, BonusCrit, Speed, EvoSpeedMult;
            public readonly float SpreadStep, WildSpread, Recoil, KbMult, HitR, Life, ScaleMult, RangeBonus;
            public readonly bool PyroBurst;
            public readonly Color ColorA, ColorB, FlashColor;

            public PrimarySpec(
                int mag, float reload, float baseCd, float minCd, float dmgMult, float bonusCrit,
                float speed, float evoSpeedMult, int pierceBonus, float spreadStep, float wildSpread,
                float recoil, float kbMult, float hitR, float life, float scaleMult, float rangeBonus,
                bool pyroBurst, Color colorA, Color colorB, Color flashColor)
            {
                Mag = mag; Reload = reload; BaseCd = baseCd; MinCd = minCd; DmgMult = dmgMult;
                BonusCrit = bonusCrit; Speed = speed; EvoSpeedMult = evoSpeedMult; PierceBonus = pierceBonus;
                SpreadStep = spreadStep; WildSpread = wildSpread; Recoil = recoil; KbMult = kbMult;
                HitR = hitR; Life = life; ScaleMult = scaleMult; RangeBonus = rangeBonus;
                PyroBurst = pyroBurst; ColorA = colorA; ColorB = colorB; FlashColor = flashColor;
            }
        }

        private static readonly PrimarySpec[] PrimarySpecs =
        {
            new PrimarySpec(10, 1.05f, 0.58f, 0.24f, 0.68f, 0.12f, 18.5f, 1.20f, 0, 8.0f, 0f, 0.55f, 1.00f, 0.28f, 1.65f, 1.00f, 0f, false,
                new Color(1f, 0.88f, 0.26f), new Color(0.24f, 0.96f, 1f), new Color(0.24f, 0.96f, 1f)),
            new PrimarySpec(30, 1.45f, 0.26f, 0.14f, 1.00f, 0.00f, 18.88f, 1.12f, 1, 6.5f, 0f, 0.85f, 1.05f, 0.29f, 1.65f, 1.02f, 1.5f, true,
                new Color(1f, 0.62f, 0.16f), new Color(1f, 0.88f, 0.28f), new Color(1f, 0.62f, 0.16f)),
            new PrimarySpec(80, 2.25f, 0.085f, 0.055f, 0.58f, 0.00f, 17.28f, 1.15f, 0, 7.5f, 8.5f, 1.12f, 0.90f, 0.26f, 1.55f, 0.96f, 0f, false,
                new Color(1f, 0.80f, 0.16f), new Color(1f, 0.44f, 0.14f), new Color(1f, 0.44f, 0.14f)),
            new PrimarySpec(5, 2.40f, 1.45f, 0.70f, 4.80f, 0.30f, 36.0f, 1.00f, 11, 3.5f, 0f, 1.55f, 2.20f, 0.36f, 1.25f, 1.45f, 11f, true,
                new Color(1f, 0.30f, 0.16f), new Color(1f, 0.90f, 0.28f), new Color(1f, 0.30f, 0.16f))
        };

        private static readonly float SightCos24 = Mathf.Cos(24f * Mathf.Deg2Rad);
        private static readonly PassiveType[] AllPassives =
            { PassiveType.IcedAmericano, PassiveType.MegaPowerBank, PassiveType.LuckyKoi, PassiveType.ShockproofCase };

        private GameCatalog _catalog;
        private SideScrollerPlayer _player;
        private readonly List<WeaponSlot> _owned = new List<WeaponSlot>();

        private PrimaryWeaponType _lastTrackedPrimary = PrimaryWeaponType.Pistol;
        private int _burstRemaining, _currentAmmo = 10, _maxAmmo = 10;
        private float _burstGapTimer, _minigunHeat, _barrettChargeTimer, _reloadTimer, _reloadDuration = 1.05f;
        private bool _barrettCharging, _hasPrimaryThreat, _isReloading;
        private WeaponSlot _burstSlot, _barrettSlot;
        private EnemyBase _barrettTarget, _lockedPrimaryEnemy;
        private Vector3 _barrettTargetPos;

        public int PrimaryCurrentAmmo => _currentAmmo;
        public int PrimaryMaxAmmo => _maxAmmo;
        public bool IsPrimaryReloading => _isReloading;
        public float PrimaryReloadProgress => _isReloading && _reloadDuration > 0.01f ? Mathf.Clamp01(1f - _reloadTimer / _reloadDuration) : 0f;

        private static PrimarySpec GetSpec(PrimaryWeaponType weapon) => PrimarySpecs[Mathf.Clamp((int)weapon, 0, PrimarySpecs.Length - 1)];

        public void ResetForStage(GameCatalog catalog, SideScrollerPlayer player)
        {
            _catalog = catalog;
            _player = player;
            _owned.Clear();
            ResetPrimaryWeaponStates();
            if (_catalog?.weapons == null || _catalog.weapons.Count == 0) return;

            WeaponConfig starter = _catalog.weapons[0];
            for (int i = 0; i < _catalog.weapons.Count; i++)
                if (_catalog.weapons[i] != null && _catalog.weapons[i].isMainWeapon) { starter = _catalog.weapons[i]; break; }
            if (starter != null) _owned.Add(new WeaponSlot { Config = starter, Level = 1, CooldownTimer = 0.18f });

            GameManager gm = GameManager.Instance;
            if (gm?.Save != null && gm.Save.GetTalentLevel(TalentType.Airdrop) >= 3)
            {
                List<WeaponConfig> subs = new List<WeaponConfig>(3);
                for (int i = 0; i < _catalog.weapons.Count; i++)
                    if (_catalog.weapons[i] != null && !_catalog.weapons[i].isMainWeapon && _catalog.weapons[i].weaponType != WeaponType.BobaGatling)
                        subs.Add(_catalog.weapons[i]);
                if (subs.Count > 0)
                    _owned.Add(new WeaponSlot { Config = subs[UnityEngine.Random.Range(0, subs.Count)], Level = 1, CooldownTimer = 0.45f });
            }
        }

        private void ResetPrimaryWeaponStates()
        {
            _burstRemaining = 0;
            _burstGapTimer = _minigunHeat = _barrettChargeTimer = _reloadTimer = 0f;
            _barrettCharging = _hasPrimaryThreat = _isReloading = false;
            _burstSlot = _barrettSlot = null;
            _barrettTarget = _lockedPrimaryEnemy = null;
            _barrettTargetPos = Vector3.zero;
            _lastTrackedPrimary = GameManager.Instance != null ? GameManager.Instance.ActivePrimaryWeapon : PrimaryWeaponType.Pistol;
            PrimarySpec spec = GetSpec(_lastTrackedPrimary);
            _maxAmmo = _currentAmmo = spec.Mag;
            _reloadDuration = spec.Reload;
        }

        public void TryManualReload()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.BossWarning)) return;
            if (!_isReloading && _currentAmmo < _maxAmmo) BeginReload(gm.ActivePrimaryWeapon);
        }

        private void BeginReload(PrimaryWeaponType weapon)
        {
            _isReloading = true;
            _burstRemaining = 0;
            _barrettCharging = false;
            _barrettTarget = null;
            _barrettSlot = null;
            float cdMult = _player?.Stats != null ? Mathf.Max(0.70f, _player.Stats.CooldownMult) : 1f;
            _reloadDuration = _reloadTimer = GetSpec(weapon).Reload * cdMult;
            SoundManager.Instance?.PlayWeaponSwitch();
        }

        private bool ConsumePrimaryRound(PrimaryWeaponType weapon)
        {
            if (_isReloading || _currentAmmo <= 0) { if (!_isReloading) BeginReload(weapon); return false; }
            if (--_currentAmmo <= 0) BeginReload(weapon);
            return true;
        }

        public string GetActiveSynergyBadgeText()
        {
            GameManager gm = GameManager.Instance;
            if (gm != null && gm.ActiveComboTimer > 0f && !string.IsNullOrEmpty(gm.ActiveComboBadge)) return $"街头合击: {gm.ActiveComboBadge}!";
            if (OwnsWeaponType(WeaponType.SodaGrenade) && OwnsWeaponType(WeaponType.PowerBankBolt)) return "街头合击就绪: 超载电爆";
            PrimaryWeaponType p = gm != null ? gm.ActivePrimaryWeapon : PrimaryWeaponType.Pistol;
            if (OwnsWeaponType(WeaponType.NeonSkateboard) && (p == PrimaryWeaponType.Rifle || p == PrimaryWeaponType.Barrett)) return "街头合击就绪: 爆裂追击";
            return HasComboUltimate() ? "组合技: " + GetActiveUltimateName() : string.Empty;
        }

        public bool HasComboUltimate() =>
            _owned.Count >= 3 || OwnsWeaponType(WeaponType.SodaGrenade) || OwnsWeaponType(WeaponType.NeonSkateboard) || OwnsWeaponType(WeaponType.PowerBankBolt);

        public string GetActiveUltimateName()
        {
            if (_owned.Count >= 3) return "都市终极狂潮";
            if (OwnsWeaponType(WeaponType.SodaGrenade)) return "汽水弹幕狂欢";
            if (OwnsWeaponType(WeaponType.NeonSkateboard)) return "烈焰风暴环";
            if (OwnsWeaponType(WeaponType.PowerBankBolt)) return "城市天雷矩阵";
            return "霓虹冲击波";
        }

        public string CastUltimate() =>
            GameManager.Instance != null ? SaveData.GetPrimaryWeaponUltimateName((int)GameManager.Instance.ActivePrimaryWeapon) : GetActiveUltimateName();

        private static UpgradeChoice MakeChoice(UpgradeChoiceKind kind, string title, string desc, string tag, Color col, WeaponConfig w = null, PassiveType p = PassiveType.IcedAmericano) =>
            new UpgradeChoice { Kind = kind, Weapon = w, Passive = p, Title = title, Description = desc, Tag = tag, BadgeColor = col };

        public List<UpgradeChoice> RollChoices(int count = 3)
        {
            var result = new List<UpgradeChoice>(count);
            var evolutions = new List<UpgradeChoice>();
            var pool = new List<UpgradeChoice>();

            for (int i = 0; i < _owned.Count; i++)
            {
                WeaponSlot s = _owned[i];
                if (s.Config == null || s.IsEvolved || s.Level < s.Config.maxLevel) continue;
                if (_player?.Stats != null && _player.Stats.GetPassiveLevel(s.Config.requiredPassive) >= 1)
                    evolutions.Add(MakeChoice(UpgradeChoiceKind.WeaponEvolve,
                        string.IsNullOrEmpty(s.Config.evolvedName) ? s.Config.displayName + "·超武" : s.Config.evolvedName,
                        string.IsNullOrEmpty(s.Config.evolvedDescription) ? "突破极限！弹幕威力与特效全面质变" : s.Config.evolvedDescription,
                        "超武进化", new Color(1f, 0.28f, 0.56f), s.Config, s.Config.requiredPassive));
            }

            if (_catalog?.weapons != null)
            {
                for (int i = 0; i < _catalog.weapons.Count; i++)
                {
                    WeaponConfig cfg = _catalog.weapons[i];
                    if (cfg == null) continue;
                    WeaponSlot s = FindSlot(cfg);
                    if (s == null)
                        pool.Add(MakeChoice(UpgradeChoiceKind.WeaponUnlockOrLevel, cfg.displayName,
                            cfg.description + (cfg.weaponType != WeaponType.BobaGatling ? " [解锁组合大招]" : string.Empty),
                            "新武器", new Color(0.22f, 0.72f, 1f), cfg));
                    else if (s.Level < cfg.maxLevel)
                        pool.Add(MakeChoice(UpgradeChoiceKind.WeaponUnlockOrLevel, cfg.displayName,
                            BuildWeaponUpgradeDesc(cfg, s.Level + 1), $"武器 Lv.{s.Level + 1}", new Color(1f, 0.72f, 0.16f), cfg));
                }
            }

            if (_player?.Stats != null)
            {
                for (int i = 0; i < AllPassives.Length; i++)
                {
                    int curLv = _player.Stats.GetPassiveLevel(AllPassives[i]);
                    if (curLv < PlayerStats.MaxPassiveLevel)
                        pool.Add(MakeChoice(UpgradeChoiceKind.PassiveLevel, PlayerStats.GetPassiveName(AllPassives[i]),
                            PlayerStats.GetPassiveDesc(AllPassives[i]), $"被动 Lv.{curLv + 1}", new Color(0.32f, 0.84f, 0.48f), null, AllPassives[i]));
                }
            }

            Shuffle(evolutions);
            Shuffle(pool);
            for (int i = 0; i < evolutions.Count && result.Count < count; i++) result.Add(evolutions[i]);
            for (int i = 0; i < pool.Count && result.Count < count; i++) result.Add(pool[i]);
            while (result.Count < count)
                result.Add(MakeChoice(UpgradeChoiceKind.HealAndGold, "豪华煎饼补给包", "立即回复 35% 最大生命值，并获得 40 金币", "补给", new Color(0.98f, 0.82f, 0.25f)));
            return result;
        }

        public void ApplyChoice(UpgradeChoice choice)
        {
            if (choice == null) return;
            switch (choice.Kind)
            {
                case UpgradeChoiceKind.WeaponUnlockOrLevel:
                    if (choice.Weapon == null) break;
                    WeaponSlot slot = FindSlot(choice.Weapon);
                    if (slot == null) _owned.Add(new WeaponSlot { Config = choice.Weapon, Level = 1, CooldownTimer = 0.05f });
                    else slot.Level = Mathf.Min(choice.Weapon.maxLevel, slot.Level + 1);
                    break;
                case UpgradeChoiceKind.WeaponEvolve:
                    WeaponSlot evo = choice.Weapon != null ? FindSlot(choice.Weapon) : null;
                    if (evo != null) { evo.IsEvolved = true; evo.CooldownTimer = 0f; GameManager.Instance?.ShowToast($"超武觉醒：{choice.Title}！"); }
                    break;
                case UpgradeChoiceKind.PassiveLevel:
                    _player?.Stats?.AddPassiveLevel(choice.Passive);
                    break;
                case UpgradeChoiceKind.HealAndGold:
                    _player?.HealPercent(0.35f);
                    GameManager.Instance?.AddGold(40);
                    break;
            }
        }

        public string GetLoadoutSummary()
        {
            GameManager gm = GameManager.Instance;
            string primaryName = SaveData.GetPrimaryWeaponName((int)(gm != null ? gm.ActivePrimaryWeapon : PrimaryWeaponType.Pistol));
            var sb = new StringBuilder(128);
            for (int i = 0; i < _owned.Count; i++)
            {
                WeaponSlot s = _owned[i];
                if (s.Config == null) continue;
                if (sb.Length > 0) sb.Append(" | ");
                bool isMain = s.Config.isMainWeapon || s.Config.weaponType == WeaponType.BobaGatling;
                if (s.IsEvolved) sb.Append("超·").Append(isMain ? primaryName : (string.IsNullOrEmpty(s.Config.evolvedName) ? s.Config.displayName : s.Config.evolvedName));
                else sb.Append(isMain ? primaryName : s.Config.displayName).Append(" Lv.").Append(s.Level);
            }
            if (_player?.Stats?.Passives != null)
            {
                foreach (KeyValuePair<PassiveType, int> kv in _player.Stats.Passives)
                {
                    if (kv.Value <= 0) continue;
                    if (sb.Length > 0) sb.Append(" | ");
                    sb.Append(PlayerStats.GetPassiveName(kv.Key)).Append(" Lv.").Append(kv.Value);
                }
            }
            return sb.ToString();
        }

        private void Update()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || (gm.State != GameState.Playing && gm.State != GameState.BossWarning) || _player == null) return;
            float baseDt = Time.deltaTime;
            if (baseDt <= 0f) return;

            PrimaryWeaponType activePrimary = gm.ActivePrimaryWeapon;
            if (activePrimary != _lastTrackedPrimary) ResetPrimaryWeaponStates();

            if (_isReloading && (_reloadTimer -= baseDt) <= 0f)
            {
                _isReloading = false;
                _reloadTimer = 0f;
                _currentAmmo = _maxAmmo;
                SoundManager.Instance?.PlayButtonClick();
            }

            LaneEnemySpawner spawner = gm.Spawner;
            float sightRange = activePrimary == PrimaryWeaponType.Barrett ? 17f : 13.5f;
            Vector3 threatPos = Vector3.zero;
            EnemyBase threatEnemy = null;
            _hasPrimaryThreat = spawner != null && TryFindBestPrimaryThreat(spawner, _player.transform.position, sightRange, out threatEnemy, out threatPos);

            bool aimLocked = false;
            if (_hasPrimaryThreat)
            {
                _lockedPrimaryEnemy = threatEnemy;
                Vector2 delta = (Vector2)threatPos - (Vector2)_player.transform.position;
                Vector2 aimDir = delta.sqrMagnitude > 0.0001f ? delta.normalized : _player.LookDir;
                _player.TurnLookToward(aimDir, baseDt, 620f);
                _player.SetAimState(true, aimDir, activePrimary);
                aimLocked = IsSightAligned(aimDir);
            }
            else if (!_barrettCharging)
            {
                _lockedPrimaryEnemy = null;
                _player.SetAimState(false, _player.LookDir, activePrimary);
            }

            _minigunHeat = activePrimary == PrimaryWeaponType.Minigun
                ? (_hasPrimaryThreat && aimLocked ? Mathf.MoveTowards(_minigunHeat, 1f, baseDt / 1.8f) : Mathf.MoveTowards(_minigunHeat, 0f, baseDt * 0.75f))
                : 0f;

            if (!_isReloading && _burstRemaining > 0 && _burstSlot != null && spawner != null && (_burstGapTimer -= baseDt) <= 0f)
            {
                _burstRemaining--;
                if (FirePrimaryVolley(_burstSlot, PrimaryWeaponType.Rifle, spawner, _player.transform.position))
                {
                    SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Rifle);
                    if (_isReloading || _currentAmmo <= 0) _burstRemaining = 0;
                }
                else _burstRemaining = 0;
                if (_burstRemaining > 0) _burstGapTimer = 0.065f;
            }

            if (!_isReloading && _barrettCharging && _barrettSlot != null && spawner != null) UpdateBarrettCharge(gm, spawner, baseDt);

            float dt = baseDt * (gm.RapidFireRemaining > 0f ? 2f : 1f) * (gm.IsAdrenalineActive ? gm.AdrenalineRateMult : 1f);
            for (int i = 0; i < _owned.Count; i++)
            {
                WeaponSlot slot = _owned[i];
                if (slot.Config == null || (slot.Config.weaponType == WeaponType.BobaGatling && _isReloading) || (_barrettCharging && slot == _barrettSlot)) continue;
                if ((slot.CooldownTimer -= dt) > 0f) continue;
                slot.CooldownTimer = TryFireWeapon(slot)
                    ? ComputeEffectiveCooldown(slot)
                    : (slot.Config.weaponType == WeaponType.BobaGatling && _hasPrimaryThreat ? 0.03f : 0.12f);
            }
        }

        private bool IsSightAligned(Vector2 dir) => Vector2.Dot(_player.LookDir, dir) >= SightCos24 && _player.IsAimAligned(dir, 24f);

        private float ComputeEffectiveCooldown(WeaponSlot slot)
        {
            WeaponConfig cfg = slot.Config;
            float scale = Mathf.Max(0.35f, (1f - cfg.cooldownReductionPerLevel * (slot.Level - 1)) * (_player?.Stats?.CooldownMult ?? 1f) * (slot.IsEvolved ? 0.76f : 1f));
            if (cfg.weaponType == WeaponType.BobaGatling)
            {
                PrimaryWeaponType primary = GameManager.Instance != null ? GameManager.Instance.ActivePrimaryWeapon : PrimaryWeaponType.Pistol;
                PrimarySpec spec = GetSpec(primary);
                float baseCd = primary == PrimaryWeaponType.Minigun ? Mathf.Lerp(0.135f, spec.BaseCd, _minigunHeat) : spec.BaseCd;
                return Mathf.Max(spec.MinCd, baseCd * scale);
            }
            return Mathf.Max(0.11f, cfg.baseCooldown * scale);
        }

        private float ComputeDamage(WeaponSlot slot, out bool isCrit, float bonusCritRate = 0f)
        {
            WeaponConfig cfg = slot.Config;
            float raw = (cfg.baseDamage + cfg.damagePerLevel * (slot.Level - 1)) * (slot.IsEvolved ? 1.45f : 1f);
            GameManager gm = GameManager.Instance;
            SaveData save = gm?.Save;
            PlayerStats stats = _player?.Stats;

            float dmgMult = stats != null ? stats.DamageMult : 1f;
            float critRate = (stats != null ? stats.CritRate : 0.08f) + bonusCritRate
                + (gm != null && gm.IsAdrenalineActive ? gm.AdrenalineCritBonus : 0f)
                + (slot.IsEvolved && cfg.weaponType == WeaponType.BobaGatling ? 0.16f : 0f);
            float critMult = stats != null ? stats.CritMult : 1.75f;

            if (save != null)
            {
                if (cfg.weaponType == WeaponType.BobaGatling) critMult += save.GetTalentLevel(TalentType.Attack) * 0.04f;
                else if (cfg.weaponType == WeaponType.NeonSkateboard) dmgMult *= 1f + save.GetTalentLevel(TalentType.MoveSpeed) * 0.12f;
                else if (cfg.weaponType == WeaponType.SodaGrenade) dmgMult *= 1f + save.GetTalentLevel(TalentType.GoldGain) * 0.12f;
                else if (cfg.weaponType == WeaponType.PowerBankBolt) dmgMult *= 1f + save.GetTalentLevel(TalentType.Magnet) * 0.12f;
            }

            isCrit = UnityEngine.Random.value < Mathf.Clamp01(critRate);
            return Mathf.Max(1f, raw * dmgMult * (isCrit ? critMult : 1f));
        }

        private bool TryFireWeapon(WeaponSlot slot)
        {
            LaneEnemySpawner spawner = GameManager.Instance?.Spawner;
            if (spawner == null) return false;
            WeaponConfig cfg = slot.Config;
            Vector3 origin = _player.transform.position;
            float areaMult = _player.Stats?.AreaMult ?? 1f, kbMult = _player.Stats?.KnockbackMult ?? 1f;
            int bonusProj = _player.Stats?.BonusProjectiles ?? 0;
            Color color = slot.IsEvolved ? cfg.evolvedColor : cfg.projectileColor;

            if (cfg.weaponType == WeaponType.BobaGatling)
            {
                PrimaryWeaponType primary = GameManager.Instance.ActivePrimaryWeapon;
                bool firedPrimary = FirePrimaryWeapon(slot, primary, spawner, origin);
                if (firedPrimary && primary != PrimaryWeaponType.Barrett) SoundManager.Instance?.PlayPrimaryShoot(primary);
                return firedPrimary;
            }

            bool fired = cfg.weaponType switch
            {
                WeaponType.SodaGrenade => FireSodaGrenade(slot, spawner, origin, areaMult, kbMult, bonusProj, color),
                WeaponType.NeonSkateboard => FireNeonSkateboard(slot, spawner, origin, areaMult, kbMult, bonusProj, color),
                WeaponType.PowerBankBolt => FirePowerBankBolt(slot, spawner, origin, areaMult, kbMult, bonusProj, color),
                _ => false
            };
            if (fired) SoundManager.Instance?.PlayShoot(cfg.weaponType);
            return fired;
        }

        private bool FirePrimaryWeapon(WeaponSlot slot, PrimaryWeaponType primary, LaneEnemySpawner spawner, Vector3 origin)
        {
            if (_isReloading) return false;
            if (primary == PrimaryWeaponType.Barrett) return BeginBarrettCharge(slot, spawner, origin);
            if (!FirePrimaryVolley(slot, primary, spawner, origin)) return false;
            if (primary == PrimaryWeaponType.Rifle && !_isReloading && _currentAmmo > 0)
            {
                _burstSlot = slot;
                _burstRemaining = Mathf.Min(2, _currentAmmo);
                _burstGapTimer = 0.065f;
            }
            return true;
        }

        private bool FirePrimaryVolley(WeaponSlot slot, PrimaryWeaponType primary, LaneEnemySpawner spawner, Vector3 origin)
        {
            if (_isReloading) return false;
            PrimarySpec spec = GetSpec(primary);
            if (!TryFindBestPrimaryThreat(spawner, origin, slot.Config.range + spec.RangeBonus, out _, out Vector3 targetPos))
            {
                _player.SetAimState(false, _player.LookDir, primary);
                return false;
            }
            Vector2 baseDir = ((Vector2)targetPos - (Vector2)origin).normalized;
            if (baseDir.sqrMagnitude < 0.001f) baseDir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            if (!IsSightAligned(baseDir) || !ConsumePrimaryRound(primary)) return false;
            _player.SetAimState(true, baseDir, primary);
            SpawnPrimaryProjectiles(slot, primary, spec, _player.GetMuzzleWorldPos(baseDir), baseDir);
            return true;
        }

        private void SpawnPrimaryProjectiles(WeaponSlot slot, PrimaryWeaponType primary, PrimarySpec spec, Vector3 muzzlePos, Vector2 baseDir)
        {
            WeaponConfig cfg = slot.Config;
            PlayerStats stats = _player.Stats;
            float areaMult = stats?.AreaMult ?? 1f, kbMult = stats?.KnockbackMult ?? 1f;
            int bonusProj = stats?.BonusProjectiles ?? 0, bonusPierce = stats?.BonusPierce ?? 0;
            float atkSpeedBonus = GameManager.Instance?.Save != null ? (1f + GameManager.Instance.Save.GetTalentLevel(TalentType.Attack) * 0.04f) : 1f;

            int projCount = primary == PrimaryWeaponType.Barrett
                ? Mathf.Clamp(1 + (slot.Level >= 5 ? 1 : 0) + (bonusProj > 0 ? 1 : 0) + (slot.IsEvolved ? 1 : 0), 1, 3)
                : Mathf.Clamp((slot.IsEvolved
                    ? Mathf.Max(cfg.baseProjectileCount + bonusProj + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0) + (primary == PrimaryWeaponType.Rifle ? 1 : 2),
                                (cfg.baseProjectileCount + bonusProj + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0)) * 2 - 1)
                    : cfg.baseProjectileCount + bonusProj + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0)), 1, primary == PrimaryWeaponType.Rifle ? 6 : 7);

            int pierce = primary == PrimaryWeaponType.Barrett
                ? 12 + bonusPierce + (slot.IsEvolved ? 6 : 0)
                : cfg.basePierce + spec.PierceBonus + bonusPierce + (slot.Level >= 4 ? 1 : 0) + (slot.IsEvolved ? 4 : 0);
            float speed = spec.Speed * (slot.IsEvolved ? spec.EvoSpeedMult : 1f) * atkSpeedBonus;
            float visualScale = cfg.projectileScale * areaMult * spec.ScaleMult * (slot.IsEvolved && primary != PrimaryWeaponType.Barrett ? 1.15f : 1f);
            float spreadStep = projCount > 1 ? spec.SpreadStep : 0f;

            VfxManager.Instance?.SpawnMuzzleFlash(muzzlePos, baseDir, spec.FlashColor);
            _player.TriggerShootRecoil(baseDir, spec.Recoil + (primary == PrimaryWeaponType.Minigun ? _minigunHeat * 0.25f : 0f));

            for (int i = 0; i < projCount; i++)
            {
                float angle = (i - (projCount - 1) * 0.5f) * spreadStep + (spec.WildSpread > 0f ? UnityEngine.Random.Range(-spec.WildSpread, spec.WildSpread) : 0f);
                Vector2 dir = RotateVector2(baseDir, angle);
                float dmg = ComputeDamage(slot, out bool isCrit, spec.BonusCrit) * spec.DmgMult;
                Projectile.SpawnPlayerProjectile(WeaponType.BobaGatling, muzzlePos, dir * speed, dmg, isCrit, pierce, 0f,
                    cfg.knockback * kbMult * spec.KbMult, spec.HitR * areaMult, spec.Life, slot.IsEvolved,
                    i % 2 == 0 ? spec.ColorA : spec.ColorB, cfg.projectileSprite, visualScale,
                    slot.IsEvolved ? 1 : 0, cfg.range + spec.RangeBonus, false, spec.PyroBurst);
            }
        }

        private bool BeginBarrettCharge(WeaponSlot slot, LaneEnemySpawner spawner, Vector3 origin)
        {
            if (_barrettCharging) return true;
            if (!TryFindBestPrimaryThreat(spawner, origin, Mathf.Max(16f, slot.Config.range + 4f), out EnemyBase targetEnemy, out Vector3 targetPos))
            {
                _player.SetAimState(false, _player.LookDir, PrimaryWeaponType.Barrett);
                return false;
            }
            Vector2 dir = ((Vector2)targetPos - (Vector2)origin).normalized;
            if (dir.sqrMagnitude < 0.001f) dir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            if (!IsSightAligned(dir)) return false;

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
            if (_barrettTarget != null && !_barrettTarget.IsDead) _barrettTargetPos = _barrettTarget.transform.position;
            else if (TryFindBestPrimaryThreat(spawner, origin, 18f, out EnemyBase relock, out Vector3 relockPos)) { _barrettTarget = relock; _barrettTargetPos = relockPos; }

            Vector2 dir = ((Vector2)_barrettTargetPos - (Vector2)origin).normalized;
            if (dir.sqrMagnitude < 0.001f) dir = _player.LookDir.sqrMagnitude > 0.01f ? _player.LookDir.normalized : Vector2.right;
            _player.TurnLookToward(dir, dt, 620f);
            _player.SetAimState(true, dir, PrimaryWeaponType.Barrett);

            if ((_barrettChargeTimer -= dt) > 0f || !IsSightAligned(dir)) return;

            WeaponSlot slot = _barrettSlot;
            _barrettCharging = false;
            _barrettTarget = null;
            _barrettSlot = null;
            if (slot?.Config == null || !ConsumePrimaryRound(PrimaryWeaponType.Barrett)) return;

            PrimarySpec spec = GetSpec(PrimaryWeaponType.Barrett);
            Vector3 muzzlePos = _player.GetMuzzleWorldPos(dir);
            VfxManager.Instance?.SpawnShockwave(muzzlePos, 2.2f, spec.ColorA, 0.26f);
            VfxManager.Instance?.SpawnBurstSparks(muzzlePos, spec.ColorB, 10, 7.5f, 0.26f);
            SpawnPrimaryProjectiles(slot, PrimaryWeaponType.Barrett, spec, muzzlePos, dir);
            SoundManager.Instance?.PlayPrimaryShoot(PrimaryWeaponType.Barrett);
            WeChatBridge.VibrateShort("heavy");
            gm.TriggerHitstop(0.036f, 0.14f, 0.20f);
            gm.CameraRig?.PunchFov(-2.0f, 0.16f);
            slot.CooldownTimer = ComputeEffectiveCooldown(slot);
        }

        private bool FireSodaGrenade(WeaponSlot slot, LaneEnemySpawner spawner, Vector3 origin, float areaMult, float kbMult, int bonusProj, Color color)
        {
            WeaponConfig cfg = slot.Config;
            EnemyBase primary = spawner.FindNearestEnemy(origin, cfg.range);
            if (primary == null && SupplyCrate.ActiveCrates.Count == 0) return false;

            int count = Mathf.Clamp(cfg.baseProjectileCount + (slot.Level >= 4 ? 1 : 0) + (slot.IsEvolved ? 1 : 0) + (bonusProj > 0 ? 1 : 0), 1, 4);
            int goldLv = GameManager.Instance?.Save != null ? GameManager.Instance.Save.GetTalentLevel(TalentType.GoldGain) : 0;
            float splash = Mathf.Max(1.75f, cfg.splashRadius) * (1f + 0.12f * (slot.Level - 1)) * areaMult * (slot.IsEvolved ? 1.28f : 1f) * (1f + goldLv * 0.10f);
            Vector2 recoilDir = _player.MoveAimDir.sqrMagnitude > 0.01f ? _player.MoveAimDir.normalized : Vector2.right;

            for (int i = 0; i < count; i++)
            {
                EnemyBase target = i == 0 ? primary : spawner.FindRandomEnemy(origin, cfg.range);
                Vector3 pos = target != null ? target.transform.position
                    : (SupplyCrate.ActiveCrates.Count > 0 && SupplyCrate.ActiveCrates[0] != null ? SupplyCrate.ActiveCrates[0].transform.position : origin + (Vector3)(recoilDir * 4.5f));
                if (i == 0)
                {
                    Vector2 toTarget = (Vector2)pos - (Vector2)origin;
                    if (toTarget.sqrMagnitude > 0.001f) recoilDir = toTarget.normalized;
                    _player.TriggerShootRecoil(recoilDir, 1.25f);
                }
                else pos += new Vector3(UnityEngine.Random.Range(-1.1f, 1.1f), UnityEngine.Random.Range(-0.9f, 0.9f), 0f);

                float dur = Mathf.Clamp(Vector2.Distance(origin, pos) / Mathf.Max(7.5f, cfg.projectileSpeed), 0.36f, 0.78f);
                Projectile.SpawnSodaGrenadeLob(origin, pos, dur, ComputeDamage(slot, out bool isCrit), isCrit, splash, cfg.knockback * kbMult, slot.IsEvolved, color, cfg.projectileSprite, cfg.projectileScale * areaMult);
            }
            return true;
        }

        private bool FireNeonSkateboard(WeaponSlot slot, LaneEnemySpawner spawner, Vector3 origin, float areaMult, float kbMult, int bonusProj, Color color)
        {
            WeaponConfig cfg = slot.Config;
            EnemyBase nearest = spawner.FindNearestEnemy(origin, cfg.range + 2f);
            if (nearest == null && SupplyCrate.ActiveCrates.Count == 0) return false;

            Vector2 baseDir = nearest != null ? ((Vector2)nearest.transform.position - (Vector2)origin).normalized
                : (_player.MoveAimDir.sqrMagnitude > 0.01f ? _player.MoveAimDir.normalized : Vector2.right);
            if (baseDir.sqrMagnitude < 0.001f) baseDir = Vector2.right;

            int spdLv = GameManager.Instance?.Save != null ? GameManager.Instance.Save.GetTalentLevel(TalentType.MoveSpeed) : 0;
            int launches = Mathf.Clamp(1 + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0) + (bonusProj > 0 ? 1 : 0) + (slot.IsEvolved ? 2 : 0) + (spdLv >= 5 ? 1 : 0), 1, 7);
            float speed = cfg.projectileSpeed * (slot.IsEvolved ? 1.42f : 1.05f);
            float range = Mathf.Min(8.5f, cfg.range * (0.72f + 0.06f * (slot.Level - 1)) * (slot.IsEvolved ? 1.15f : 1f));
            _player.TriggerShootRecoil(baseDir, 1.25f);

            for (int i = 0; i < launches; i++)
                Projectile.SpawnPlayerProjectile(WeaponType.NeonSkateboard, origin, RotateVector2(baseDir, i * (360f / launches)) * speed,
                    ComputeDamage(slot, out bool isCrit), isCrit, 999, Mathf.Max(1.55f, cfg.splashRadius) * areaMult, cfg.knockback * kbMult,
                    0.48f * areaMult, 3.0f, slot.IsEvolved, color, cfg.projectileSprite, cfg.projectileScale * areaMult * 1.18f, 0, range);
            return true;
        }

        private bool FirePowerBankBolt(WeaponSlot slot, LaneEnemySpawner spawner, Vector3 origin, float areaMult, float kbMult, int bonusProj, Color color)
        {
            WeaponConfig cfg = slot.Config;
            EnemyBase first = spawner.FindRandomEnemy(origin, cfg.range);
            if (first == null) return false;

            int magLv = GameManager.Instance?.Save != null ? GameManager.Instance.Save.GetTalentLevel(TalentType.Magnet) : 0;
            int strikes = Mathf.Clamp(cfg.baseProjectileCount + (slot.Level >= 3 ? 1 : 0) + (slot.Level >= 5 ? 1 : 0) + (bonusProj > 0 ? 1 : 0) + (slot.IsEvolved ? 2 : 0) + (magLv >= 3 ? 1 : 0), 1, 7);
            int chains = 1 + (slot.Level / 2) + (slot.IsEvolved ? 3 : 0);
            float splash = Mathf.Max(1.25f, cfg.splashRadius) * areaMult * (slot.IsEvolved ? 1.32f : 1f);
            Vector2 dir = (Vector2)first.transform.position - (Vector2)origin;
            _player.TriggerShootRecoil(dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.right, 1.0f);

            for (int i = 0; i < strikes; i++)
            {
                EnemyBase target = i == 0 ? first : spawner.FindRandomEnemy(origin, cfg.range);
                if (target != null && !target.IsDead)
                    Projectile.ExecutePowerBankStrike(target, ComputeDamage(slot, out bool isCrit), isCrit, splash, cfg.knockback * kbMult, chains, slot.IsEvolved, color);
            }
            return true;
        }

        private bool TryFindBestPrimaryThreat(LaneEnemySpawner spawner, Vector3 origin, float range, out EnemyBase enemyOut, out Vector3 targetPos)
        {
            enemyOut = null;
            targetPos = Vector3.zero;
            if (spawner == null || _player == null) return false;

            float rangeSqr = range * range, bestScore = float.MaxValue;
            Vector2 look = _player.LookDir.sqrMagnitude > 0.001f ? _player.LookDir.normalized : new Vector2(_player.FacingDir, 0f);
            EnemyBase bestEnemy = null;

            for (int i = 0; i < spawner.ActiveEnemies.Count; i++)
            {
                EnemyBase e = spawner.ActiveEnemies[i];
                if (e == null || e.IsDead) continue;
                Vector2 delta = (Vector2)e.transform.position - (Vector2)origin;
                float d2 = delta.sqrMagnitude;
                if (d2 > rangeSqr) continue;
                float dist = Mathf.Sqrt(d2);
                float score = dist - (dist > 0.001f ? Vector2.Dot(look, delta / dist) : 1f) * 1.15f - (e == _lockedPrimaryEnemy ? 0.65f : 0f);
                if (score < bestScore) { bestScore = score; bestEnemy = e; }
            }
            if (bestEnemy != null) { enemyOut = bestEnemy; targetPos = bestEnemy.transform.position; return true; }

            float bestD2 = rangeSqr;
            for (int i = 0; i < SupplyCrate.ActiveCrates.Count; i++)
            {
                SupplyCrate c = SupplyCrate.ActiveCrates[i];
                if (c != null && !c.IsBroken) { float d2 = ((Vector2)c.transform.position - (Vector2)origin).sqrMagnitude; if (d2 < bestD2) { bestD2 = d2; targetPos = c.transform.position; } }
            }
            if (bestD2 < rangeSqr) return true;
            for (int i = 0; i < OilBarrel.ActiveBarrels.Count; i++)
            {
                OilBarrel b = OilBarrel.ActiveBarrels[i];
                if (b != null && !b.IsDetonated) { float d2 = ((Vector2)b.transform.position - (Vector2)origin).sqrMagnitude; if (d2 < bestD2) { bestD2 = d2; targetPos = b.transform.position; } }
            }
            return bestD2 < rangeSqr;
        }

        private bool OwnsWeaponType(WeaponType type)
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i].Config != null && _owned[i].Config.weaponType == type) return true;
            return false;
        }

        private WeaponSlot FindSlot(WeaponConfig cfg)
        {
            for (int i = 0; i < _owned.Count; i++) if (_owned[i].Config == cfg) return _owned[i];
            return null;
        }

        private static string BuildWeaponUpgradeDesc(WeaponConfig cfg, int nextLv) => cfg.weaponType switch
        {
            WeaponType.BobaGatling => nextLv == 3 || nextLv == 5 ? $"伤害+{cfg.damagePerLevel:0}，弹道+1，射速提升"
                : (nextLv == 4 ? $"伤害+{cfg.damagePerLevel:0}，穿透+1，射速提升" : $"伤害+{cfg.damagePerLevel:0}，冷却缩短"),
            WeaponType.SodaGrenade => nextLv == 4 ? $"伤害+{cfg.damagePerLevel:0}，投掷数+1，爆炸减速范围扩大" : $"伤害+{cfg.damagePerLevel:0}，爆炸减速范围+12%",
            WeaponType.NeonSkateboard => nextLv == 3 || nextLv == 5 ? $"伤害+{cfg.damagePerLevel:0}，360度环形滑板数+1" : $"伤害+{cfg.damagePerLevel:0}，滑行射程与攻速提升",
            WeaponType.PowerBankBolt => nextLv == 3 || nextLv == 5 ? $"伤害+{cfg.damagePerLevel:0}，落雷数+1，链式电弧眩晕" : $"伤害+{cfg.damagePerLevel:0}，连锁跳跃与眩晕强化",
            _ => $"伤害+{cfg.damagePerLevel:0}，冷却缩短"
        };

        private static Vector2 RotateVector2(Vector2 v, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--) { int j = UnityEngine.Random.Range(0, i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }
    }
}
