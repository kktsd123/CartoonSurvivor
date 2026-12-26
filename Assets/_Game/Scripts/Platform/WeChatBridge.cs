using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CartoonSurvivor
{
    public class WeChatBridge : MonoBehaviour
    {
        private const string ObjName = "[WeChatBridge]";
        private static WeChatBridge _inst;
        private Action<string> _onLogin;
        private Action<bool> _onAd;

#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int CSWX_IsWeChat();
        [DllImport("__Internal")] private static extern void CSWX_InitShareMenu(string title);
        [DllImport("__Internal")] private static extern void CSWX_ShareMessage(string title);
        [DllImport("__Internal")] private static extern void CSWX_Login(string go, string method);
        [DllImport("__Internal")] private static extern string CSWX_StorageGet(string key);
        [DllImport("__Internal")] private static extern void CSWX_StorageSet(string key, string val);
        [DllImport("__Internal")] private static extern void CSWX_ShowRewardedAd(string unitId, string go, string method);
        [DllImport("__Internal")] private static extern void CSWX_VibrateShort(string style);
        [DllImport("__Internal")] private static extern float CSWX_GetCapsuleRightInset();
#endif

        public static bool IsWeChat
        {
            get
            {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
                try { return CSWX_IsWeChat() == 1; } catch { return false; }
#else
                return false;
#endif
            }
        }

        private static WeChatBridge Ensure()
        {
            if (_inst != null) return _inst;
            var go = GameObject.Find(ObjName) ?? new GameObject(ObjName);
            DontDestroyOnLoad(go);
            return _inst = go.GetComponent<WeChatBridge>() ?? go.AddComponent<WeChatBridge>();
        }

        public static void InitShareMenu(string title)
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) CSWX_InitShareMenu(title ?? "都市割草大作战");
#endif
        }

        public static void ShareMessage(string title)
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) { CSWX_ShareMessage(title ?? "都市割草大作战"); return; }
#endif
            GameManager.Instance?.ShowToast("战绩分享文案已生成：" + title);
        }

        public static void Login(Action<string> onCode)
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) { var b = Ensure(); b._onLogin = onCode; CSWX_Login(ObjName, nameof(OnWxLoginCallback)); return; }
#endif
            onCode?.Invoke(string.Empty);
        }

        public static string StorageGet(string key)
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) return CSWX_StorageGet(key);
#endif
            return string.Empty;
        }

        public static void StorageSet(string key, string val)
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) CSWX_StorageSet(key, val ?? string.Empty);
#endif
        }

        public static void ShowRewardedAd(string adUnitId, Action<bool> onComplete)
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) { var b = Ensure(); b._onAd = onComplete; CSWX_ShowRewardedAd(adUnitId ?? string.Empty, ObjName, nameof(OnWxAdCallback)); return; }
#endif
            onComplete?.Invoke(true);
        }

        public static void VibrateShort(string style = "medium")
        {
            if (SoundManager.Instance != null && SoundManager.Instance.IsMuted) return;
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) CSWX_VibrateShort(style ?? "medium");
#endif
        }

        public static float GetCapsuleRightInsetRatio()
        {
#if (UNITY_WEBGL || WEIXINMINIGAME) && !UNITY_EDITOR
            if (IsWeChat) { float r = CSWX_GetCapsuleRightInset(); return r > 0.01f ? r : 0.125f; }
#endif
#if WEIXINMINIGAME && !UNITY_EDITOR
            return 0.125f;
#else
            return 0f;
#endif
        }

        private void OnWxLoginCallback(string code) { var cb = _onLogin; _onLogin = null; cb?.Invoke(code ?? string.Empty); }
        private void OnWxAdCallback(string ok) { var cb = _onAd; _onAd = null; cb?.Invoke(ok == "1"); }
    }
}
