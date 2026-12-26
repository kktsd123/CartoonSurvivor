using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class PlayerStats
    {
        public const int MaxPassiveLevel = 5;
        private static readonly string[] PassiveNames = { "冰美式", "大号充电宝", "好运锦鲤", "防摔手机壳" };
        private static readonly string[] PassiveDescs =
        {
            "攻击冷却 -9%/级，满级搭配珍珠奶茶加特林进化",
            "攻击范围 +15%/级并提升穿透，搭配汽水手雷进化",
            "暴击率 +7%/级、暴伤 +15%/级，搭配霓虹滑板进化",
            "最大生命 +22/级、击退 +15%/级，搭配充电宝落雷进化"
        };

        public float MaxHp = 100f, MoveSpeed = 6.2f, DamageMult = 1f, CooldownMult = 1f, AreaMult = 1f;
        public float CritRate = 0.08f, CritMult = 1.6f, KnockbackMult = 1f;
        public int BonusProjectiles, BonusPierce;
        public Dictionary<PassiveType, int> Passives { get; } = new Dictionary<PassiveType, int>();
        private SaveData _lastSave;

        public void Recalculate(SaveData save)
        {
            SaveData src = save ?? _lastSave;
            if (save != null) _lastSave = save;

            MaxHp = 100f + (src != null ? src.GetTalentLevel(TalentType.MaxHp) * 15f : 0f);
            MoveSpeed = 6.2f * (1f + (src != null ? src.GetTalentLevel(TalentType.MoveSpeed) * 0.04f : 0f));
            DamageMult = 1f + (src != null ? src.GetTalentLevel(TalentType.Attack) * 0.08f : 0f);
            CooldownMult = Mathf.Max(0.45f, 1f - GetPassiveLevel(PassiveType.IcedAmericano) * 0.09f);

            int pbLv = GetPassiveLevel(PassiveType.MegaPowerBank);
            AreaMult = 1f + pbLv * 0.15f;
            BonusPierce = pbLv / 2;

            int koiLv = GetPassiveLevel(PassiveType.LuckyKoi);
            CritRate = Mathf.Min(0.85f, 0.08f + koiLv * 0.07f);
            CritMult = 1.6f + koiLv * 0.15f;
            BonusProjectiles = koiLv >= 5 ? 1 : 0;

            int caseLv = GetPassiveLevel(PassiveType.ShockproofCase);
            MaxHp += caseLv * 22f;
            KnockbackMult = 1f + caseLv * 0.15f;
        }

        public int GetPassiveLevel(PassiveType type) => Passives.TryGetValue(type, out int lv) ? lv : 0;

        public bool AddPassiveLevel(PassiveType type)
        {
            int cur = GetPassiveLevel(type);
            if (cur >= MaxPassiveLevel) return false;
            Passives[type] = cur + 1;
            Recalculate(_lastSave);
            return true;
        }

        public void ResetRunPassives(SaveData save) { Passives.Clear(); Recalculate(save); }
        public static string GetPassiveName(PassiveType type) => (int)type >= 0 && (int)type < PassiveNames.Length ? PassiveNames[(int)type] : type.ToString();
        public static string GetPassiveDesc(PassiveType type) => (int)type >= 0 && (int)type < PassiveDescs.Length ? PassiveDescs[(int)type] : string.Empty;
    }
}
