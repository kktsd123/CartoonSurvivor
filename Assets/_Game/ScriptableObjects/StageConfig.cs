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
        public float startTime = 0f;
        public float endTime = 45f;
        public float spawnInterval = 1.2f;
        public int spawnCountPerTick = 2;
        public int totalEnemyCount = 24;
        [Range(0f, 0.5f)] public float leftAmbushChance = 0f;
        public float hpMultiplier = 1f;
        public List<WaveEntry> entries = new List<WaveEntry>();
    }

    [CreateAssetMenu(menuName = "CartoonSurvivor/Stage Config", fileName = "StageConfig")]
    public class StageConfig : ScriptableObject
    {
        public int stageIndex = 1;
        public string stageName = "深夜便利店夜市街";
        public string subtitle = "暖黄路灯与失控街区";
        public float durationSeconds = 150f; // 2.5 min wave + Boss
        public float eliteSpawnTime = 75f;
        public float supplyDropInterval = 38f;
        public int clearGoldReward = 120;

        [Header("Urban Theme Palette")]
        public Color skyTopColor = new Color(0.11f, 0.14f, 0.28f);
        public Color skylineColor = new Color(0.18f, 0.22f, 0.38f);
        public Color shopAccentColor = new Color(1.0f, 0.68f, 0.22f);
        public Color roadColor = new Color(0.24f, 0.26f, 0.31f);

        [Header("Enemies & Boss")]
        public List<WaveConfig> waves = new List<WaveConfig>();
        public EnemyConfig midEliteEnemy;
        public EnemyConfig bossEnemy;
        public EnemyConfig bossMinionEnemy;
    }
}
