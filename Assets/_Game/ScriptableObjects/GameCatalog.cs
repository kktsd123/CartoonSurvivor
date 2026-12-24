using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    [CreateAssetMenu(menuName = "CartoonSurvivor/Game Catalog", fileName = "GameCatalog")]
    public class GameCatalog : ScriptableObject
    {
        public List<StageConfig> stages = new List<StageConfig>();
        public List<WeaponConfig> weapons = new List<WeaponConfig>();
        public List<EnemyConfig> enemies = new List<EnemyConfig>();
    }
}
