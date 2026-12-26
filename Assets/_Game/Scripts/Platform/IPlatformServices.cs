using System;
using UnityEngine;

namespace CartoonSurvivor
{
    [Serializable]
    public class SaveData
    {
        public const int TalentCount = 8, MaxStageCount = 5, PrimaryWeaponCount = 4, TacticalSkillCount = 4, TacticalSkillMaxLevel = 5;

        public int unlockedStage = 1, gold, equippedWeapon = 0, equippedSkill = 0, version = 1;
        public int[] talentLevels = new int[TalentCount];
        public int[] ownedWeapons = new int[] { 0 };
        public int[] ownedSkills = new int[] { 0 };
        public int[] skillLevels = new int[] { 1, 0, 0, 0 };
        public bool firstRunTrialDone = false;

        private static readonly int[] TalentMaxLv = { 10, 10, 5, 5, 5, 5, 5, 5 };
        private static readonly int[] TalentBaseCost = { 50, 50, 70, 70, 80, 80, 90, 100 };
        private static readonly int[] TalentStepCost = { 45, 45, 60, 60, 70, 70, 80, 90 };
        private static readonly string[] TalentNames = { "改装扳手", "加厚卫衣", "潮牌跑鞋", "加班补贴", "超级磁铁", "盲盒雷达", "闪避反击", "开局空投" };
        private static readonly string[] TalentDescs =
        {
            "攻击+8%/级，主武器弹速与暴伤+4%/级",
            "生命+15/级，局外技能效果+8%/级",
            "移速+4%/级，滑板伤害+12%/级(满级+1)",
            "金币+10%/级，汽水雷伤害+12%/范围+10%",
            "吸附+35%/级，落雷伤害+12%/级(3级+1道)",
            "空投油桶加速，局外技能冷却-6%/级",
            "闪避留电雷反击，闪避冷却-6%/级",
            "开局充能，3级送副武器，满级送盲盒"
        };

        private static readonly int[] WeaponPrices = { 0, 1800, 5500, 12000 };
        private static readonly string[] WeaponNames = { "战术手枪", "突击步枪", "暴走机枪", "巴雷特重狙" };
        private static readonly string[] WeaponDescs =
        {
            "入门手枪，射速较慢伤害偏低，10发弹匣1.05秒快换",
            "均衡3连发突击步枪，30发弹匣1.45秒换弹，可引爆爆裂追击",
            "单发偏低但极速狂暴扫射，80发弹鼓2.25秒换弹",
            "极慢射速超高单发穿甲重狙，5发重弹2.40秒换弹+重顿帧"
        };
        private static readonly string[] WeaponArtPaths = { "Art/icon_weapon_pistol", "Art/icon_weapon_rifle", "Art/icon_weapon_minigun", "Art/icon_weapon_barrett" };
        private static readonly string[] WeaponHeroPaths = { "Art/hero_pistol", "Art/hero_rifle", "Art/hero_minigun", "Art/hero_barrett" };
        private static readonly string[] WeaponUltNames = { "绝命枪斗术", "火雨覆盖", "弹幕风暴", "天罚巨炮" };
        private static readonly string[] WeaponUltDescs =
        {
            "3连360度高暴击穿甲枪斗弹幕，附带1秒无敌残影",
            "呼叫8轮烈焰空袭轰炸，引爆油桶并触发爆裂追击",
            "2秒无敌过载狂转，双螺旋巨弹清弹击退全场敌潮",
            "蓄力发射全屏轨道穿甲巨炮，必暴处决对首领额外+40%伤"
        };

        private static readonly int[] SkillPrices = { 0, 1200, 2400, 3800 };
        private static readonly float[] SkillBaseCds = { 30f, 28f, 35f, 35f };
        private static readonly string[] SkillNames = { "急救医疗包", "电磁震撼弹", "狂暴肾上腺素", "防爆力场盾" };
        private static readonly string[] SkillTags = { "续航保命 · 联动[加厚卫衣]", "清弹控场 · 联动[超级磁铁]", "破盾爆发 · 联动[改装扳手]", "反伤抗压 · 联动[闪避反击]" };
        private static readonly string[] SkillArtPaths = { "Art/icon_skill_medkit", "Art/icon_skill_emp", "Art/icon_skill_adrenaline", "Art/icon_skill_shield" };
        private static readonly int[][] SkillUpgradeCosts = { new[] { 300, 500, 750, 1100 }, new[] { 450, 700, 1000, 1400 }, new[] { 600, 900, 1300, 1800 }, new[] { 750, 1100, 1550, 2100 } };

        public void EnsureValid()
        {
            unlockedStage = Mathf.Clamp(unlockedStage, 1, MaxStageCount);
            if (gold < 0) gold = 0;
            if (version < 1) version = 1;
            EnsureSize(ref talentLevels, TalentCount);
            EnsureOwned(ref ownedWeapons, ref equippedWeapon, PrimaryWeaponCount);
            EnsureOwned(ref ownedSkills, ref equippedSkill, TacticalSkillCount);
            EnsureSize(ref skillLevels, TacticalSkillCount);
            for (int i = 0; i < TacticalSkillCount; i++)
                skillLevels[i] = Contains(ownedSkills, i) ? Mathf.Clamp(skillLevels[i] <= 0 ? 1 : skillLevels[i], 1, TacticalSkillMaxLevel) : 0;
        }

        private static void EnsureSize(ref int[] arr, int count)
        {
            if (arr != null && arr.Length >= count) return;
            var resized = new int[count];
            if (arr != null) Array.Copy(arr, resized, Mathf.Min(arr.Length, count));
            arr = resized;
        }

        private static void EnsureOwned(ref int[] owned, ref int equipped, int maxCount)
        {
            if (owned == null || owned.Length == 0) owned = new[] { 0 };
            else if (!Contains(owned, 0)) owned = AppendSorted(owned, 0);
            equipped = Mathf.Clamp(equipped, 0, maxCount - 1);
            if (!Contains(owned, equipped)) equipped = 0;
        }

        private static bool Contains(int[] arr, int val)
        {
            if (arr == null) return val == 0;
            for (int i = 0; i < arr.Length; i++) if (arr[i] == val) return true;
            return false;
        }

        private static int[] AppendSorted(int[] arr, int val)
        {
            var next = new int[arr.Length + 1];
            Array.Copy(arr, next, arr.Length);
            next[arr.Length] = val;
            Array.Sort(next);
            return next;
        }

        public bool OwnsWeapon(int id) { EnsureValid(); return Contains(ownedWeapons, id); }
        public void AddOwnedWeapon(int id) { EnsureValid(); if (ValidIdx(id, PrimaryWeaponCount) && !Contains(ownedWeapons, id)) ownedWeapons = AppendSorted(ownedWeapons, id); }
        public bool OwnsSkill(int id) { EnsureValid(); return Contains(ownedSkills, id); }
        public void AddOwnedSkill(int id)
        {
            EnsureValid();
            if (!ValidIdx(id, TacticalSkillCount)) return;
            if (!Contains(ownedSkills, id)) ownedSkills = AppendSorted(ownedSkills, id);
            skillLevels[id] = Mathf.Max(1, skillLevels[id]);
        }

        public int GetTacticalSkillLevel(int id) { EnsureValid(); return ValidIdx(id, TacticalSkillCount) && Contains(ownedSkills, id) ? Mathf.Clamp(skillLevels[id], 1, TacticalSkillMaxLevel) : 0; }
        public void SetTacticalSkillLevel(int id, int lv) { EnsureValid(); if (ValidIdx(id, TacticalSkillCount)) skillLevels[id] = Contains(ownedSkills, id) ? Mathf.Clamp(lv, 1, TacticalSkillMaxLevel) : 0; }

        public int GetTacticalSkillUpgradeCost(int id)
        {
            int lv = GetTacticalSkillLevel(id);
            return ValidIdx(id, SkillUpgradeCosts.Length) && lv >= 1 && lv < TacticalSkillMaxLevel ? SkillUpgradeCosts[id][lv - 1] : 0;
        }

        public int GetTalentLevel(TalentType t) { EnsureValid(); return ValidIdx((int)t, talentLevels.Length) ? Mathf.Clamp(talentLevels[(int)t], 0, GetTalentMaxLevel(t)) : 0; }
        public void SetTalentLevel(TalentType t, int lv) { EnsureValid(); if (ValidIdx((int)t, talentLevels.Length)) talentLevels[(int)t] = Mathf.Clamp(lv, 0, GetTalentMaxLevel(t)); }
        public int GetTalentMaxLevel(TalentType t) => ValidIdx((int)t, TalentMaxLv.Length) ? TalentMaxLv[(int)t] : 5;
        public int GetTalentUpgradeCost(TalentType t) => GetTalentUpgradeCostAtLevel(t, GetTalentLevel(t));

        public int GetTalentUpgradeCostAtLevel(TalentType t, int lv)
        {
            if (lv < 0 || lv >= GetTalentMaxLevel(t)) return 0;
            int idx = (int)t;
            return ValidIdx(idx, TalentBaseCost.Length) ? TalentBaseCost[idx] + lv * TalentStepCost[idx] : 80 + lv * 70;
        }

        public int GetTotalTalentGoldSpent()
        {
            EnsureValid();
            int total = 0;
            for (int i = 0; i < TalentCount; i++)
                for (int k = 0, lv = GetTalentLevel((TalentType)i); k < lv; k++)
                    total += GetTalentUpgradeCostAtLevel((TalentType)i, k);
            return total;
        }

        public int ResetAllTalentsAndRefund()
        {
            EnsureValid();
            int refund = GetTotalTalentGoldSpent();
            for (int i = 0; i < TalentCount; i++) talentLevels[i] = 0;
            gold += refund;
            return refund;
        }

        public string GetTalentName(TalentType t) => ValidIdx((int)t, TalentNames.Length) ? TalentNames[(int)t] : "局外强化";
        public string GetTalentDesc(TalentType t) => ValidIdx((int)t, TalentDescs.Length) ? TalentDescs[(int)t] : string.Empty;

        public static int GetPrimaryWeaponPrice(int id) => ValidIdx(id, WeaponPrices.Length) ? WeaponPrices[id] : 0;
        public static string GetPrimaryWeaponName(int id) => ValidIdx(id, WeaponNames.Length) ? WeaponNames[id] : WeaponNames[0];
        public static string GetPrimaryWeaponDesc(int id) => ValidIdx(id, WeaponDescs.Length) ? WeaponDescs[id] : string.Empty;
        public static string GetPrimaryWeaponArtPath(int id) => ValidIdx(id, WeaponArtPaths.Length) ? WeaponArtPaths[id] : WeaponArtPaths[0];
        public static string GetPrimaryWeaponHeroArtPath(int id) => ValidIdx(id, WeaponHeroPaths.Length) ? WeaponHeroPaths[id] : WeaponHeroPaths[0];
        public static string GetPrimaryWeaponUltimateName(int id) => ValidIdx(id, WeaponUltNames.Length) ? WeaponUltNames[id] : WeaponUltNames[0];
        public static string GetPrimaryWeaponUltimateDesc(int id) => ValidIdx(id, WeaponUltDescs.Length) ? WeaponUltDescs[id] : string.Empty;

        public static int GetTacticalSkillPrice(int id) => ValidIdx(id, SkillPrices.Length) ? SkillPrices[id] : 0;
        public static string GetTacticalSkillName(int id) => ValidIdx(id, SkillNames.Length) ? SkillNames[id] : SkillNames[0];
        public static string GetTacticalSkillDesc(int id) => GetTacticalSkillDescAtLevel(id, 1);
        public static string GetTacticalSkillSynergyTag(int id) => ValidIdx(id, SkillTags.Length) ? SkillTags[id] : "战术支援";
        public static string GetTacticalSkillArtPath(int id) => ValidIdx(id, SkillArtPaths.Length) ? SkillArtPaths[id] : SkillArtPaths[0];
        public static float GetTacticalSkillCooldown(int id) => GetTacticalSkillCooldownAtLevel(id, 1);
        public static float GetTacticalSkillCooldownAtLevel(int id, int lv) =>
            Mathf.Max(12f, (ValidIdx(id, SkillBaseCds.Length) ? SkillBaseCds[id] : 30f) - (Mathf.Clamp(lv, 1, TacticalSkillMaxLevel) - 1) * 2f);

        public static string GetTacticalSkillDescAtLevel(int id, int lv)
        {
            int s = Mathf.Clamp(lv, 1, TacticalSkillMaxLevel) - 1;
            switch (id)
            {
                case 0: return s >= 2 ? $"回复{35 + s * 8}%生命，附带2秒减伤护盾，受加厚卫衣强化" : $"回复{35 + s * 8}%生命(3级附2秒护盾)，受加厚卫衣强化";
                case 1: return $"清弹震晕{5.2f + s * 0.5f:0.0}米敌群{2.2f + s * 0.5f:0.0}秒(伤害{100 + s * 28}%)，受磁铁强化";
                case 2: return $"{7.0f + s * 1.2f:0.0}秒狂暴：攻速+{45 + s * 7}%、暴击+{20 + s * 4}%，受扳手强化";
                case 3: return s >= 2 ? $"{4.5f + s * 0.8f:0.0}秒无敌力场(反伤{100 + s * 30}%)，结束引爆震荡波" : $"{4.5f + s * 0.8f:0.0}秒无敌力场(反伤{100 + s * 30}%，3级结束引爆)";
                default: return string.Empty;
            }
        }

        private static bool ValidIdx(int idx, int len) => idx >= 0 && idx < len;
    }

    public interface IAdService { void ShowRewardedAd(string placement, Action<bool> onComplete); }
    public interface ISaveStorage { SaveData Load(); void Save(SaveData data); }
}
