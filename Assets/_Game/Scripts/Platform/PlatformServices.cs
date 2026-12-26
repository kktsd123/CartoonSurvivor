using System;
using System.IO;
using UnityEngine;

namespace CartoonSurvivor
{
    public class MockAdService : IAdService
    {
        public void ShowRewardedAd(string placement, Action<bool> onComplete)
        {
            // shortcut: WeChat rewarded video stub until WeChatWASM SDK is imported.
            Debug.Log($"[AdService] ShowRewardedAd placement={placement} -> rewarded=true");
            onComplete?.Invoke(true);
        }
    }

    public class JsonFileSaveStorage : ISaveStorage
    {
        private const string WeChatStorageKey = "cartoon_survivor_save_v1";
        private readonly string _filePath;

        public JsonFileSaveStorage() => _filePath = Path.Combine(Application.persistentDataPath, "save.json");

        public SaveData Load()
        {
            SaveData data = null;
            try
            {
#if WEIXINMINIGAME
                string json = PlayerPrefs.GetString(WeChatStorageKey, string.Empty);
#else
                string json = File.Exists(_filePath) ? File.ReadAllText(_filePath) : string.Empty;
#endif
                if (!string.IsNullOrEmpty(json)) data = JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception ex) { Debug.LogWarning($"[JsonFileSaveStorage] Load failed, using defaults: {ex.Message}"); }
            (data ?? (data = new SaveData())).EnsureValid();
            return data;
        }

        public void Save(SaveData data)
        {
            if (data == null) return;
            data.EnsureValid();
            string json = JsonUtility.ToJson(data, true);
            try
            {
#if WEIXINMINIGAME
                PlayerPrefs.SetString(WeChatStorageKey, json); PlayerPrefs.Save();
#else
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(_filePath, json);
#endif
            }
            catch (Exception ex) { Debug.LogWarning($"[JsonFileSaveStorage] Save failed: {ex.Message}"); }
        }
    }
}
