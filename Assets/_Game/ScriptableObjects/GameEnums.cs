namespace CartoonSurvivor
{
    public enum GameState { MainMenu, Playing, LevelUp, BossWarning, Victory, Defeat }
    public enum EnemyArchetype { Chaser, Runner, Charger, Shooter, Tank }
    public enum BossPatternType { None, ClawMachine, SightseeingBus, NeonDjMech }
    public enum WeaponType { BobaGatling, SodaGrenade, NeonSkateboard, PowerBankBolt }
    public enum PassiveType { IcedAmericano, MegaPowerBank, LuckyKoi, ShockproofCase }

    public enum TalentType
    {
        Attack = 0, MaxHp = 1, MoveSpeed = 2, GoldGain = 3,
        Magnet = 4, Radar = 5, DashMine = 6, Airdrop = 7
    }

    public enum PrimaryWeaponType { Pistol = 0, Rifle = 1, Minigun = 2, Barrett = 3 }
    public enum TacticalSkillType { Medkit = 0, EmpBlast = 1, Adrenaline = 2, RiotShield = 3 }
    public enum EnemyShotVisualKind { Default = 0, Soda = 1, Laser = 2, Vinyl = 3 }
    public enum UpgradeChoiceKind { WeaponUnlockOrLevel, WeaponEvolve, PassiveLevel, HealAndGold }
    public enum SupplyDropKind { ScreenClearSpeaker, RapidFireDrink, PancakeHeal, LuckyBlindBox, MagnetPulse }

    public enum PlaceholderShape
    {
        HeroCapsule, TrashCan, Scooter, DeliveryBike, Drone,
        ShieldBot, BossBox, Circle, Diamond, Skateboard, Crate
    }
}
