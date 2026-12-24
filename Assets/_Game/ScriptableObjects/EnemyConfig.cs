using UnityEngine;

namespace CartoonSurvivor
{
    [CreateAssetMenu(menuName = "CartoonSurvivor/Enemy Config", fileName = "EnemyConfig")]
    public class EnemyConfig : ScriptableObject
    {
        public string id = "trash_can";
        public string displayName = "暴走垃圾桶";
        public EnemyArchetype archetype = EnemyArchetype.Chaser;
        public BossPatternType bossPattern = BossPatternType.None;
        public bool isFlying;
        public float hoverHeight = 2.6f;

        [Header("Base Stats")]
        public float maxHp = 35f;
        public float moveSpeed = 2.4f;
        public float contactDamage = 10f;
        public float hitRadius = 0.55f;
        public float knockbackResistance = 0f;
        public int expValue = 12;
        public int goldValue = 2;

        [Header("Archetype Specifics")]
        public float attackRange = 5.5f;
        public float attackCooldown = 2.4f;
        public float projectileSpeed = 6.2f;
        public float chargeTelegraphSeconds = 0.75f;
        public float chargeSpeedMultiplier = 3.2f;

        [Header("Visuals (Swap customSprite later to replace placeholder)")]
        public Sprite customSprite;
        public PlaceholderShape shape = PlaceholderShape.TrashCan;
        public Color bodyColor = new Color(0.28f, 0.76f, 0.45f);
        public Color accentColor = new Color(0.95f, 0.96f, 0.98f);
        public Vector2 visualScale = Vector2.one;

        public bool IsBoss => bossPattern != BossPatternType.None;
    }
}
