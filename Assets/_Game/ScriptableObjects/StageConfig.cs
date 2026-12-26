using System;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    [Serializable]
    public class WaveEntry
    {
        public EnemyConfig enemy;
        public float weight = 1f;
    }

    [Serializable]
    public class WaveConfig
    {
        public string waveName = "热身怪潮";
        public float startTime = 0f, endTime = 45f, spawnInterval = 1.2f, hpMultiplier = 1f;
        public int spawnCountPerTick = 2, totalEnemyCount = 24;
        [Range(0f, 0.5f)] public float leftAmbushChance = 0f;
        public List<WaveEntry> entries = new List<WaveEntry>();
    }

    [CreateAssetMenu(menuName = "CartoonSurvivor/Stage Config", fileName = "StageConfig")]
    public class StageConfig : ScriptableObject
    {
        public int stageIndex = 1, clearGoldReward = 120;
        public string stageName = "深夜便利店夜市街", subtitle = "暖黄路灯与失控街区";
        public float durationSeconds = 150f, eliteSpawnTime = 75f, supplyDropInterval = 38f;

        [Header("Urban Theme Palette")]
        public Color skyTopColor = new Color(0.11f, 0.14f, 0.28f);
        public Color skylineColor = new Color(0.18f, 0.22f, 0.38f);
        public Color shopAccentColor = new Color(1.0f, 0.68f, 0.22f);
        public Color roadColor = new Color(0.24f, 0.26f, 0.31f);

        [Header("Enemies & Boss")]
        public List<WaveConfig> waves = new List<WaveConfig>();
        public EnemyConfig midEliteEnemy, bossEnemy, bossMinionEnemy;
    }
}
