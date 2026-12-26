using UnityEngine;

namespace CartoonSurvivor
{
    public class DamagePopup : MonoBehaviour
    {
        private const string PoolKey = "Combat.DamagePopup";
        private TextMesh _mainText, _shadowText;
        private Color _baseColor;
        private Vector3 _velocity;
        private float _elapsed, _duration, _targetScale;
        private bool _isReleased;

        public static void Spawn(Vector3 worldPos, string text, Color color, bool isCrit = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            DamagePopup p = PoolManager.Instance != null ? PoolManager.Instance.Get<DamagePopup>(PoolKey, CreateInstance) : CreateInstance();
            p.Init(worldPos, text, color, isCrit);
        }

        private static DamagePopup CreateInstance()
        {
            DamagePopup p = new GameObject("DamagePopup").AddComponent<DamagePopup>();
            Font font = GameUIController.GetBuiltinFont();
            p._mainText = MakeText(p.gameObject, font, 260);
            GameObject sh = new GameObject("Shadow");
            sh.transform.SetParent(p.transform, false);
            sh.transform.localPosition = new Vector3(0.035f, -0.035f, 0.01f);
            p._shadowText = MakeText(sh, font, 259);
            return p;
        }

        private static TextMesh MakeText(GameObject go, Font font, int order)
        {
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = font; tm.fontSize = 48; tm.characterSize = 0.065f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontStyle = FontStyle.Bold;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) { if (font != null && font.material != null) mr.sharedMaterial = font.material; mr.sortingOrder = order; }
            return tm;
        }

        private void Init(Vector3 worldPos, string text, Color color, bool isCrit)
        {
            _isReleased = false; _elapsed = 0f; _baseColor = color;
            _duration = isCrit ? 0.78f : 0.62f;
            _targetScale = isCrit ? 1.38f : 1.0f;
            _mainText.text = _shadowText.text = isCrit ? text + "!" : text;
            _mainText.color = color;
            _shadowText.color = new Color(0.05f, 0.05f, 0.08f, 0.92f);
            transform.position = new Vector3(worldPos.x + Random.Range(-0.35f, 0.35f), worldPos.y + Random.Range(0.05f, 0.28f), -0.5f);
            transform.localScale = Vector3.one * (_targetScale * 0.55f);
            _velocity = new Vector3(Random.Range(-0.55f, 0.55f), isCrit ? 2.45f : 1.9f, 0f);
        }

        private void Update()
        {
            if (_isReleased) return;
            float dt = Time.deltaTime;
            _elapsed += dt;
            transform.position += _velocity * dt;
            _velocity.y = Mathf.Lerp(_velocity.y, 0.25f, Mathf.Clamp01(dt * 4.5f));
            float t = Mathf.Clamp01(_elapsed / _duration);
            transform.localScale = Vector3.one * (t < 0.18f
                ? Mathf.Lerp(_targetScale * 0.55f, _targetScale * 1.15f, t / 0.18f)
                : Mathf.Lerp(_targetScale * 1.15f, _targetScale * 0.92f, (t - 0.18f) / 0.82f));
            float alpha = t > 0.58f ? Mathf.Lerp(1f, 0f, (t - 0.58f) / 0.42f) : 1f;
            _mainText.color = new Color(_baseColor.r, _baseColor.g, _baseColor.b, alpha);
            _shadowText.color = new Color(0.05f, 0.05f, 0.08f, alpha * 0.92f);
            if (_elapsed >= _duration)
            {
                _isReleased = true;
                if (PoolManager.Instance != null) PoolManager.Instance.Release(PoolKey, this); else Destroy(gameObject);
            }
        }
    }
}
