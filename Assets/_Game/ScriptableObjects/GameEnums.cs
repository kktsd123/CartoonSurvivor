using System;

namespace CartoonSurvivor
{
    public enum GameState
    {
        MainMenu,
        Playing,
        LevelUp,
        BossWarning,
        Victory,
        Defeat
    }

    public enum EnemyArchetype
    {
        Chaser,      // 暴走垃圾桶：地面直线逼近
        Runner,      // 失控平衡车：高速贴脸
        Charger,     // 横冲外卖电动车：红线预警后极速冲锋
        Shooter,     // 易拉罐怪/失控广告无人机：保持距离发射弹幕
        Tank         // 防暴盾牌机器保安：高血量抗击退
    }

    public enum BossPatternType
    {
        None,
        ClawMachine,    // 第1关：巨型抓娃娃机霸王（红框砸爪 + 吐玩偶）
        SightseeingBus, // 第2关：暴走双层观光巴士（全车道冲撞 + 纸片齐射）
        NeonDjMech      // 第3关：巨型DJ音箱机甲（音浪墙 + 三连灯柱红框）
    }

    public enum WeaponType
    {
        BobaGatling,      // 主武器：珍珠奶茶加特林
        SodaGrenade,      // 副武器A：碳酸汽水手雷
        NeonSkateboard,   // 副武器B：暴走霓虹滑板
        PowerBankBolt     // 副武器C：共享充电宝落雷
    }

    public enum PassiveType
    {
        IcedAmericano,    // 冰美式：攻速 / 冷却缩减
        MegaPowerBank,    // 大号充电宝：攻击范围 / 弹体尺寸
        LuckyKoi,         // 好运锦鲤：暴击率 / 暴击伤害
        ShockproofCase    // 防摔手机壳：最大生命 / 击退增强
    }

    public enum TalentType
    {
        Attack = 0,       // 改装扳手
        MaxHp = 1,        // 加厚卫衣
        MoveSpeed = 2,    // 潮牌跑鞋
        GoldGain = 3,     // 加班补贴
        Magnet = 4,       // 超级磁铁
        Radar = 5,        // 盲盒雷达
        DashMine = 6,     // 闪避反击
        Airdrop = 7       // 开局空投
    }

    public enum PrimaryWeaponType
    {
        Pistol = 0,       // 战术手枪（初始免费）
        Rifle = 1,        // 突击步枪
        Minigun = 2,      // 暴走机枪（新号首局免费试用）
        Barrett = 3       // 巴雷特重狙
    }

    public enum TacticalSkillType
    {
        Medkit = 0,       // 急救医疗包（初始免费）
        EmpBlast = 1,     // 电磁震撼弹
        Adrenaline = 2,   // 狂暴肾上腺素
        RiotShield = 3    // 防爆力场盾
    }

    public enum EnemyShotVisualKind
    {
        Default = 0,
        Soda = 1,         // 橙色气泡汽水球
        Laser = 2,        // 洋红霓虹广告激光镖
        Vinyl = 3         // 霓虹声波黑胶飞盘
    }

    public enum UpgradeChoiceKind
    {
        WeaponUnlockOrLevel,
        WeaponEvolve,
        PassiveLevel,
        HealAndGold
    }

    public enum SupplyDropKind
    {
        ScreenClearSpeaker, // 全场清屏音响
        RapidFireDrink,     // 双倍火力饮料 (10s)
        PancakeHeal,        // 煎饼果子回血 (30%)
        LuckyBlindBox,      // 幸运盲盒 (直接触发升级三选一)
        MagnetPulse         // 全屏磁铁脉冲 (吸附全场经验与金币)
    }

    public enum PlaceholderShape
    {
        HeroCapsule,
        TrashCan,
        Scooter,
        DeliveryBike,
        Drone,
        ShieldBot,
        BossBox,
        Circle,
        Diamond,
        Skateboard,
        Crate
    }
}
