using UnityEngine;

namespace CartoonSurvivor
{
    [CreateAssetMenu(menuName = "CartoonSurvivor/Weapon Config", fileName = "WeaponConfig")]
    public class WeaponConfig : ScriptableObject
    {
        public string id = "boba_gatling";
        public string displayName = "珍珠奶茶加特林";
        [TextArea] public string description = "自动瞄准最近目标高频连射，可叠加散射与穿透";
        public WeaponType weaponType = WeaponType.BobaGatling;
        public bool isMainWeapon;
        public int maxLevel = 5;

        [Header("Combat Values")]
        public float baseCooldown = 0.42f;
        public float baseDamage = 18f;
        public float damagePerLevel = 6f;
        public float cooldownReductionPerLevel = 0.06f;
        public float projectileSpeed = 14f;
        public int baseProjectileCount = 1;
        public int basePierce = 1;
        public float splashRadius = 0f;
        public float knockback = 2.0f;
        public float range = 12f;

        [Header("Evolution")]
        public string evolvedName = "全糖暴走机枪";
        [TextArea] public string evolvedDescription = "弹幕翻倍并贯穿整条街道，附带高额暴击";
        public PassiveType requiredPassive = PassiveType.IcedAmericano;

        [Header("Visuals (Swap projectileSprite later to replace placeholder)")]
        public Sprite projectileSprite;
        public Color projectileColor = new Color(0.98f, 0.80f, 0.24f);
        public Color evolvedColor = new Color(1f, 0.32f, 0.58f);
        public float projectileScale = 0.42f;
    }
}
