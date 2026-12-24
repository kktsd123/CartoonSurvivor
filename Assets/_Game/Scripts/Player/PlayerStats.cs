using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class PlayerStats
    {
        public const int MaxPassiveLevel = 5;

        public float MaxHp = 100f;
        public float MoveSpeed = 6.2f;
        public float DamageMult = 1f;
        public float CooldownMult = 1f;
        public float AreaMult = 1f;
        public float CritRate = 0.08f;
        public float CritMult = 1.6f;
        public float KnockbackMult = 1f;
        public int BonusProjectiles = 0;
        public int BonusPierce = 0;

        public Dictionary<PassiveType, int> Passives { get; } = new Dictionary<PassiveType, int>();

        private SaveData _lastSave;

        public void Recalculate(SaveData save)
        {
            if (save != null)
            {
                _lastSave = save;
            }
            SaveData src = save ?? _lastSave;

            MaxHp = 100f;
            MoveSpeed = 6.2f;
            DamageMult = 1f;
            CooldownMult = 1f;
            AreaMult = 1f;
            CritRate = 0.08f;
            CritMult = 1.6f;
            KnockbackMult = 1f;
            BonusProjectiles = 0;
            BonusPierce = 0;

            if (src != null)
            {
                DamageMult += src.GetTalentLevel(TalentType.Attack) * 0.08f;
                MaxHp += src.GetTalentLevel(TalentType.MaxHp) * 15f;
                MoveSpeed *= 1f + src.GetTalentLevel(TalentType.MoveSpeed) * 0.04f;
            }

            int americanoLv = GetPassiveLevel(PassiveType.IcedAmericano);
            if (americanoLv > 0)
            {
                CooldownMult = Mathf.Max(0.45f, 1f - americanoLv * 0.09f);
            }

            int powerBankLv = GetPassiveLevel(PassiveType.MegaPowerBank);
            if (powerBankLv > 0)
            {
                AreaMult = 1f + powerBankLv * 0.15f;
                BonusPierce = powerBankLv / 2;
            }

            int koiLv = GetPassiveLevel(PassiveType.LuckyKoi);
            if (koiLv > 0)
            {
                CritRate = Mathf.Min(0.85f, CritRate + koiLv * 0.07f);
                CritMult += koiLv * 0.15f;
                if (koiLv >= 5) BonusProjectiles += 1;
            }

            int caseLv = GetPassiveLevel(PassiveType.ShockproofCase);
            if (caseLv > 0)
            {
                MaxHp += caseLv * 22f;
                KnockbackMult = 1f + caseLv * 0.15f;
            }
        }

        public int GetPassiveLevel(PassiveType type)
        {
            return Passives.TryGetValue(type, out int lv) ? lv : 0;
        }

        public bool AddPassiveLevel(PassiveType type)
        {
            int cur = GetPassiveLevel(type);
            if (cur >= MaxPassiveLevel) return false;

            Passives[type] = cur + 1;
            Recalculate(_lastSave);
            return true;
        }

        public void ResetRunPassives(SaveData save)
        {
            Passives.Clear();
            Recalculate(save);
        }

        public static string GetPassiveName(PassiveType type)
        {
            switch (type)
            {
                case PassiveType.IcedAmericano: return "冰美式";
                case PassiveType.MegaPowerBank: return "大号充电宝";
                case PassiveType.LuckyKoi: return "好运锦鲤";
                case PassiveType.ShockproofCase: return "防摔手机壳";
                default: return type.ToString();
            }
        }

        public static string GetPassiveDesc(PassiveType type)
        {
            switch (type)
            {
                case PassiveType.IcedAmericano: return "攻击冷却 -9%/级，满级搭配珍珠奶茶加特林进化";
                case PassiveType.MegaPowerBank: return "攻击范围 +15%/级并提升穿透，搭配汽水手雷进化";
                case PassiveType.LuckyKoi: return "暴击率 +7%/级、暴伤 +15%/级，搭配霓虹滑板进化";
                case PassiveType.ShockproofCase: return "最大生命 +22/级、击退 +15%/级，搭配充电宝落雷进化";
                default: return string.Empty;
            }
        }
    }
}
