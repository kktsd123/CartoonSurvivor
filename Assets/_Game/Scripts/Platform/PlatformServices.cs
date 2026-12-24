using System;
using System.IO;
using UnityEngine;

namespace CartoonSurvivor
{
    public class MockAdService : IAdService
    {
        public void ShowRewardedAd(string placement, Action<bool> onComplete)
        {
#if WEIXINMINIGAME
            // WeChat Mini Game rewarded video adapter hook (replace once WeChatWASM SDK is imported):
            // var ad = WeChatWASM.WX.CreateRewardedVideoAd(new WeChatWASM.WXCreateRewardedVideoAdParam { adUnitId = "adunit-xxxx" });
            // ad.OnClose(res => onComplete?.Invoke(res != null && res.isEnded));
            // ad.Show();
            Debug.Log($"[WeChatAdStub] ShowRewardedAd placement={placement} -> fallback rewarded=true");
            onComplete?.Invoke(true);
#else
            Debug.Log($"[MockAdService] ShowRewardedAd placement={placement} -> rewarded=true");
            onComplete?.Invoke(true);
#endif
        }
    }

    public class JsonFileSaveStorage : ISaveStorage
    {
        private const string WeChatStorageKey = "cartoon_survivor_save_v1";
        private readonly string _filePath;

        public JsonFileSaveStorage()
        {
            _filePath = Path.Combine(Application.persistentDataPath, "save.json");
        }

        public SaveData Load()
        {
            SaveData data = null;

#if WEIXINMINIGAME
            // WeChat Mini Game WX.Storage adapter stub (replace with WeChatWASM.WX.StorageGetStringSync when SDK is imported):
            try
            {
                string raw = PlayerPrefs.GetString(WeChatStorageKey, string.Empty);
                if (!string.IsNullOrEmpty(raw))
                {
                    data = JsonUtility.FromJson<SaveData>(raw);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JsonFileSaveStorage] WeChat fallback load failed: {ex.Message}");
            }
#else
            try
            {
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    if (!string.IsNullOrEmpty(json))
                    {
                        data = JsonUtility.FromJson<SaveData>(json);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JsonFileSaveStorage] Load failed, using defaults: {ex.Message}");
            }
#endif

            if (data == null)
            {
                data = new SaveData();
            }

            data.EnsureValid();
            return data;
        }

        public void Save(SaveData data)
        {
            if (data == null) return;
            data.EnsureValid();
            string json = JsonUtility.ToJson(data, true);

#if WEIXINMINIGAME
            // WeChat Mini Game WX.Storage adapter stub (replace with WeChatWASM.WX.StorageSetStringSync when SDK is imported):
            try
            {
                PlayerPrefs.SetString(WeChatStorageKey, json);
                PlayerPrefs.Save();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JsonFileSaveStorage] WeChat fallback save failed: {ex.Message}");
            }
#else
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[JsonFileSaveStorage] Save failed: {ex.Message}");
            }
#endif
        }
    }
}
