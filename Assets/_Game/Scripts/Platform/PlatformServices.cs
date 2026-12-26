using System;
using System.IO;
using UnityEngine;

namespace CartoonSurvivor
{
    public class MockAdService : IAdService
    {
        public void ShowRewardedAd(string placement, Action<bool> onComplete)
        {
            if (WeChatBridge.IsWeChat)
            {
                string unitId = GameManager.Instance?.Backend != null ? GameManager.Instance.Backend.GetAdUnitId(placement) : string.Empty;
                WeChatBridge.ShowRewardedAd(unitId, onComplete);
                return;
            }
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
                string json = WeChatBridge.IsWeChat ? WeChatBridge.StorageGet(WeChatStorageKey) : string.Empty;
#if WEIXINMINIGAME
                if (string.IsNullOrEmpty(json)) json = PlayerPrefs.GetString(WeChatStorageKey, string.Empty);
#else
                if (string.IsNullOrEmpty(json) && File.Exists(_filePath)) json = File.ReadAllText(_filePath);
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
            string json = JsonUtility.ToJson(data, false);
            try
            {
                if (WeChatBridge.IsWeChat) { WeChatBridge.StorageSet(WeChatStorageKey, json); return; }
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
