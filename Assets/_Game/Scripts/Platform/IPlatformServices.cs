using System;
using UnityEngine;

namespace CartoonSurvivor
{
    [Serializable]
    public class SaveData
    {
        public const int TalentCount = 8;
        public const int MaxStageCount = 5;
        public const int PrimaryWeaponCount = 4;
        public const int TacticalSkillCount = 4;
        public const int TacticalSkillMaxLevel = 5;

        public int unlockedStage = 1;
        public int gold;
        public int[] talentLevels = new int[TalentCount];
        public int[] ownedWeapons = new int[] { 0 };
        public int equippedWeapon = 0;
        public int[] ownedSkills = new int[] { 0 };
        public int equippedSkill = 0;
        public int[] skillLevels = new int[] { 1, 0, 0, 0 };
        public bool firstRunTrialDone = false;
        public int version = 1;

        public void EnsureValid()
        {
            unlockedStage = Mathf.Clamp(unlockedStage, 1, MaxStageCount);
            if (gold < 0) gold = 0;
            if (version < 1) version = 1;

            if (talentLevels == null || talentLevels.Length < TalentCount)
            {
                var resized = new int[TalentCount];
                if (talentLevels != null)
                {
                    int copyLen = Mathf.Min(talentLevels.Length, TalentCount);
                    Array.Copy(talentLevels, resized, copyLen);
                }
                talentLevels = resized;
            }

            if (ownedWeapons == null || ownedWeapons.Length == 0)
            {
                ownedWeapons = new int[] { 0 };
            }
            else if (!OwnsWeaponRaw(0))
            {
                var next = new int[ownedWeapons.Length + 1];
                next[0] = 0;
                Array.Copy(ownedWeapons, 0, next, 1, ownedWeapons.Length);
                ownedWeapons = next;
            }

            equippedWeapon = Mathf.Clamp(equippedWeapon, 0, PrimaryWeaponCount - 1);
            if (!OwnsWeaponRaw(equippedWeapon))
            {
                equippedWeapon = 0;
            }

            if (ownedSkills == null || ownedSkills.Length == 0)
            {
                ownedSkills = new int[] { 0 };
            }
            else if (!OwnsSkillRaw(0))
            {
                var next = new int[ownedSkills.Length + 1];
                next[0] = 0;
                Array.Copy(ownedSkills, 0, next, 1, ownedSkills.Length);
                ownedSkills = next;
            }

            equippedSkill = Mathf.Clamp(equippedSkill, 0, TacticalSkillCount - 1);
            if (!OwnsSkillRaw(equippedSkill))
            {
                equippedSkill = 0;
            }

            if (skillLevels == null || skillLevels.Length < TacticalSkillCount)
            {
                var resized = new int[TacticalSkillCount];
                if (skillLevels != null)
                {
                    int copyLen = Mathf.Min(skillLevels.Length, TacticalSkillCount);
                    Array.Copy(skillLevels, resized, copyLen);
                }
                skillLevels = resized;
            }
            for (int i = 0; i < TacticalSkillCount; i++)
            {
                skillLevels[i] = OwnsSkillRaw(i)
                    ? Mathf.Clamp(skillLevels[i] <= 0 ? 1 : skillLevels[i], 1, TacticalSkillMaxLevel)
                    : 0;
            }
        }

        private bool OwnsWeaponRaw(int weaponId)
        {
            if (ownedWeapons == null) return weaponId == 0;
            for (int i = 0; i < ownedWeapons.Length; i++)
            {
                if (ownedWeapons[i] == weaponId) return true;
            }
            return false;
        }

        private bool OwnsSkillRaw(int skillId)
        {
            if (ownedSkills == null) return skillId == 0;
            for (int i = 0; i < ownedSkills.Length; i++)
            {
                if (ownedSkills[i] == skillId) return true;
            }
            return false;
        }

        public bool OwnsWeapon(int weaponId)
        {
            EnsureValid();
            return OwnsWeaponRaw(weaponId);
        }

        public void AddOwnedWeapon(int weaponId)
        {
            EnsureValid();
            if (weaponId < 0 || weaponId >= PrimaryWeaponCount || OwnsWeaponRaw(weaponId)) return;
            var next = new int[ownedWeapons.Length + 1];
            Array.Copy(ownedWeapons, next, ownedWeapons.Length);
            next[ownedWeapons.Length] = weaponId;
            Array.Sort(next);
            ownedWeapons = next;
        }

        public bool OwnsSkill(int skillId)
        {
            EnsureValid();
            return OwnsSkillRaw(skillId);
        }

        public void AddOwnedSkill(int skillId)
        {
            EnsureValid();
            if (skillId < 0 || skillId >= TacticalSkillCount) return;
            if (!OwnsSkillRaw(skillId))
            {
                var next = new int[ownedSkills.Length + 1];
                Array.Copy(ownedSkills, next, ownedSkills.Length);
                next[ownedSkills.Length] = skillId;
                Array.Sort(next);
                ownedSkills = next;
            }
            skillLevels[skillId] = Mathf.Max(1, skillLevels[skillId]);
        }

        public int GetTacticalSkillLevel(int skillId)
        {
            EnsureValid();
            if (skillId < 0 || skillId >= TacticalSkillCount || !OwnsSkillRaw(skillId)) return 0;
            return Mathf.Clamp(skillLevels[skillId], 1, TacticalSkillMaxLevel);
        }

        public void SetTacticalSkillLevel(int skillId, int level)
        {
            EnsureValid();
            if (skillId < 0 || skillId >= TacticalSkillCount) return;
            skillLevels[skillId] = OwnsSkillRaw(skillId)
                ? Mathf.Clamp(level, 1, TacticalSkillMaxLevel)
                : 0;
        }

        public int GetTacticalSkillUpgradeCost(int skillId)
        {
            int lv = GetTacticalSkillLevel(skillId);
            if (lv < 1 || lv >= TacticalSkillMaxLevel) return 0;
            int step = lv - 1;
            switch (skillId)
            {
                case 0: return new[] { 300, 500, 750, 1100 }[step];
                case 1: return new[] { 450, 700, 1000, 1400 }[step];
                case 2: return new[] { 600, 900, 1300, 1800 }[step];
                case 3: return new[] { 750, 1100, 1550, 2100 }[step];
                default: return 0;
            }
        }

        public int GetTalentLevel(TalentType t)
        {
            EnsureValid();
            int idx = (int)t;
            if (idx < 0 || idx >= talentLevels.Length) return 0;
            return Mathf.Clamp(talentLevels[idx], 0, GetTalentMaxLevel(t));
        }

        public void SetTalentLevel(TalentType t, int level)
        {
            EnsureValid();
            int idx = (int)t;
            if (idx < 0 || idx >= talentLevels.Length) return;
            talentLevels[idx] = Mathf.Clamp(level, 0, GetTalentMaxLevel(t));
        }

        public int GetTalentMaxLevel(TalentType t)
        {
            switch (t)
            {
                case TalentType.Attack: return 10;
                case TalentType.MaxHp: return 10;
                case TalentType.MoveSpeed: return 5;
                case TalentType.GoldGain: return 5;
                case TalentType.Magnet: return 5;
                case TalentType.Radar: return 5;
                case TalentType.DashMine: return 5;
                case TalentType.Airdrop: return 5;
                default: return 5;
            }
        }

        public int GetTalentUpgradeCostAtLevel(TalentType t, int lv)
        {
            if (lv < 0 || lv >= GetTalentMaxLevel(t)) return 0;

            switch (t)
            {
                case TalentType.Attack: return 50 + lv * 45;
                case TalentType.MaxHp: return 50 + lv * 45;
                case TalentType.MoveSpeed: return 70 + lv * 60;
                case TalentType.GoldGain: return 70 + lv * 60;
                case TalentType.Magnet: return 80 + lv * 70;
                case TalentType.Radar: return 80 + lv * 70;
                case TalentType.DashMine: return 90 + lv * 80;
                case TalentType.Airdrop: return 100 + lv * 90;
                default: return 80 + lv * 70;
            }
        }

        public int GetTalentUpgradeCost(TalentType t)
        {
            return GetTalentUpgradeCostAtLevel(t, GetTalentLevel(t));
        }

        public int GetTotalTalentGoldSpent()
        {
            EnsureValid();
            int total = 0;
            for (int i = 0; i < TalentCount; i++)
            {
                TalentType t = (TalentType)i;
                int lv = GetTalentLevel(t);
                for (int k = 0; k < lv; k++)
                {
                    total += GetTalentUpgradeCostAtLevel(t, k);
                }
            }
            return total;
        }

        public int ResetAllTalentsAndRefund()
        {
            EnsureValid();
            int refund = GetTotalTalentGoldSpent();
            for (int i = 0; i < TalentCount; i++)
            {
                talentLevels[i] = 0;
            }
            gold += refund;
            return refund;
        }

        public string GetTalentName(TalentType t)
        {
            switch (t)
            {
                case TalentType.Attack: return "改装扳手";
                case TalentType.MaxHp: return "加厚卫衣";
                case TalentType.MoveSpeed: return "潮牌跑鞋";
                case TalentType.GoldGain: return "加班补贴";
                case TalentType.Magnet: return "超级磁铁";
                case TalentType.Radar: return "盲盒雷达";
                case TalentType.DashMine: return "闪避反击";
                case TalentType.Airdrop: return "开局空投";
                default: return "局外强化";
            }
        }

        public string GetTalentDesc(TalentType t)
        {
            switch (t)
            {
                case TalentType.Attack: return "攻击+8%/级，主武器弹速与暴伤+4%/级";
                case TalentType.MaxHp: return "生命+15/级，局外技能效果+8%/级";
                case TalentType.MoveSpeed: return "移速+4%/级，滑板伤害+12%/级(满级+1)";
                case TalentType.GoldGain: return "金币+10%/级，汽水雷伤害+12%/范围+10%";
                case TalentType.Magnet: return "吸附+35%/级，落雷伤害+12%/级(3级+1道)";
                case TalentType.Radar: return "空投油桶加速，局外技能冷却-6%/级";
                case TalentType.DashMine: return "闪避留电雷反击，闪避冷却-6%/级";
                case TalentType.Airdrop: return "开局充能，3级送副武器，满级送盲盒";
                default: return string.Empty;
            }
        }

        public static int GetPrimaryWeaponPrice(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return 0;
                case 1: return 1800;
                case 2: return 5500;
                case 3: return 12000;
                default: return 0;
            }
        }

        public static string GetPrimaryWeaponName(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return "战术手枪";
                case 1: return "突击步枪";
                case 2: return "暴走机枪";
                case 3: return "巴雷特重狙";
                default: return "战术手枪";
            }
        }

        public static string GetPrimaryWeaponDesc(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return "入门手枪，射速较慢伤害偏低，10发弹匣1.05秒快换";
                case 1: return "均衡3连发突击步枪，30发弹匣1.45秒换弹，可引爆爆裂追击";
                case 2: return "单发偏低但极速狂暴扫射，80发弹鼓2.25秒换弹";
                case 3: return "极慢射速超高单发穿甲重狙，5发重弹2.40秒换弹+重顿帧";
                default: return string.Empty;
            }
        }

        public static string GetPrimaryWeaponArtPath(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return "Art/icon_weapon_pistol";
                case 1: return "Art/icon_weapon_rifle";
                case 2: return "Art/icon_weapon_minigun";
                case 3: return "Art/icon_weapon_barrett";
                default: return "Art/icon_weapon_pistol";
            }
        }

        public static string GetPrimaryWeaponHeroArtPath(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return "Art/hero_pistol";
                case 1: return "Art/hero_rifle";
                case 2: return "Art/hero_minigun";
                case 3: return "Art/hero_barrett";
                default: return "Art/hero_pistol";
            }
        }

        public static string GetPrimaryWeaponUltimateName(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return "绝命枪斗术";
                case 1: return "火雨覆盖";
                case 2: return "弹幕风暴";
                case 3: return "天罚巨炮";
                default: return "绝命枪斗术";
            }
        }

        public static string GetPrimaryWeaponUltimateDesc(int weaponId)
        {
            switch (weaponId)
            {
                case 0: return "3连360度高暴击穿甲枪斗弹幕，附带1秒无敌残影";
                case 1: return "呼叫8轮烈焰空袭轰炸，引爆油桶并触发爆裂追击";
                case 2: return "2秒无敌过载狂转，双螺旋巨弹清弹击退全场敌潮";
                case 3: return "蓄力发射全屏轨道穿甲巨炮，必暴处决对首领额外+40%伤";
                default: return string.Empty;
            }
        }

        public static int GetTacticalSkillPrice(int skillId)
        {
            switch (skillId)
            {
                case 0: return 0;
                case 1: return 1200;
                case 2: return 2400;
                case 3: return 3800;
                default: return 0;
            }
        }

        public static string GetTacticalSkillName(int skillId)
        {
            switch (skillId)
            {
                case 0: return "急救医疗包";
                case 1: return "电磁震撼弹";
                case 2: return "狂暴肾上腺素";
                case 3: return "防爆力场盾";
                default: return "急救医疗包";
            }
        }

        public static string GetTacticalSkillDesc(int skillId)
        {
            return GetTacticalSkillDescAtLevel(skillId, 1);
        }

        public static string GetTacticalSkillSynergyTag(int skillId)
        {
            switch (skillId)
            {
                case 0: return "续航保命 · 联动[加厚卫衣]";
                case 1: return "清弹控场 · 联动[超级磁铁]";
                case 2: return "破盾爆发 · 联动[改装扳手]";
                case 3: return "反伤抗压 · 联动[闪避反击]";
                default: return "战术支援";
            }
        }

        public static string GetTacticalSkillDescAtLevel(int skillId, int lv)
        {
            int clamped = Mathf.Clamp(lv, 1, TacticalSkillMaxLevel);
            switch (skillId)
            {
                case 0:
                    int healPct = 35 + (clamped - 1) * 8;
                    return clamped >= 3
                        ? $"回复{healPct}%生命，附带2秒减伤护盾，受加厚卫衣强化"
                        : $"回复{healPct}%生命(3级附2秒护盾)，受加厚卫衣强化";
                case 1:
                    float stun = 2.2f + (clamped - 1) * 0.5f;
                    float rad = 5.2f + (clamped - 1) * 0.5f;
                    int dmgPct = 100 + (clamped - 1) * 28;
                    return $"清弹震晕{rad:0.0}米敌群{stun:0.0}秒(伤害{dmgPct}%)，受磁铁强化";
                case 2:
                    float aDur = 7.0f + (clamped - 1) * 1.2f;
                    int rof = 45 + (clamped - 1) * 7;
                    int crit = 20 + (clamped - 1) * 4;
                    return $"{aDur:0.0}秒狂暴：攻速+{rof}%、暴击+{crit}%，受扳手强化";
                case 3:
                    float sDur = 4.5f + (clamped - 1) * 0.8f;
                    int refPct = 100 + (clamped - 1) * 30;
                    return clamped >= 3
                        ? $"{sDur:0.0}秒无敌力场(反伤{refPct}%)，结束引爆震荡波"
                        : $"{sDur:0.0}秒无敌力场(反伤{refPct}%，3级结束引爆)";
                default:
                    return string.Empty;
            }
        }

        public static float GetTacticalSkillCooldown(int skillId)
        {
            return GetTacticalSkillCooldownAtLevel(skillId, 1);
        }

        public static float GetTacticalSkillCooldownAtLevel(int skillId, int lv)
        {
            int clamped = Mathf.Clamp(lv, 1, TacticalSkillMaxLevel);
            float baseCd;
            switch (skillId)
            {
                case 0: baseCd = 30f; break;
                case 1: baseCd = 28f; break;
                case 2: baseCd = 35f; break;
                case 3: baseCd = 35f; break;
                default: baseCd = 30f; break;
            }
            return Mathf.Max(12f, baseCd - (clamped - 1) * 2f);
        }

        public static string GetTacticalSkillArtPath(int skillId)
        {
            switch (skillId)
            {
                case 0: return "Art/icon_skill_medkit";
                case 1: return "Art/icon_skill_emp";
                case 2: return "Art/icon_skill_adrenaline";
                case 3: return "Art/icon_skill_shield";
                default: return "Art/icon_skill_medkit";
            }
        }
    }

    public interface IAdService
    {
        void ShowRewardedAd(string placement, Action<bool> onComplete);
    }

    public interface ISaveStorage
    {
        SaveData Load();
        void Save(SaveData data);
    }
}
