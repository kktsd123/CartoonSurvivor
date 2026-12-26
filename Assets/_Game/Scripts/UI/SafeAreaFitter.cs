using UnityEngine;

namespace CartoonSurvivor
{
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rt;
        private Rect _lastSafe;
        private Vector2Int _lastScreen;
        private ScreenOrientation _lastOrient;
        private bool _applied;

        private void Awake() { _rt = GetComponent<RectTransform>(); ApplySafeArea(); }
        private void OnEnable() { if (_rt == null) _rt = GetComponent<RectTransform>(); ApplySafeArea(); }

        private void Update()
        {
            if (!_applied || _lastSafe != Screen.safeArea || _lastScreen.x != Screen.width
                || _lastScreen.y != Screen.height || _lastOrient != Screen.orientation)
                ApplySafeArea();
        }

        public void ApplySafeArea()
        {
            if (_rt == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect safe = Screen.safeArea;
            _lastSafe = safe;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            _lastOrient = Screen.orientation;
            _applied = true;
            if (safe.width <= 0f || safe.height <= 0f) return;

            _rt.anchorMin = new Vector2(Mathf.Clamp01(safe.xMin / Screen.width), Mathf.Clamp01(safe.yMin / Screen.height));
            _rt.anchorMax = new Vector2(Mathf.Clamp01(safe.xMax / Screen.width), Mathf.Clamp01(safe.yMax / Screen.height));
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }
    }
}
