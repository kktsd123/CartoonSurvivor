using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Pooled world-space floating damage/status popup using built-in TextMesh
    /// (zero Canvas overhead, crisp 2D sorting, WeChat Mini Game friendly).
    /// </summary>
    public class DamagePopup : MonoBehaviour
    {
        private const string PoolKey = "Combat.DamagePopup";

        private TextMesh _mainText;
        private TextMesh _shadowText;
        private Color _baseColor;
        private Vector3 _velocity;
        private float _elapsed;
        private float _duration;
        private float _targetScale;
        private bool _isReleased;

        private static Font GetBuiltinFont() => GameUIController.GetBuiltinFont();

        public static void Spawn(Vector3 worldPos, string text, Color color, bool isCrit = false)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            DamagePopup popup;
            if (PoolManager.Instance != null)
            {
                popup = PoolManager.Instance.Get<DamagePopup>(PoolKey, CreateInstance);
            }
            else
            {
                popup = CreateInstance();
            }

            popup.Init(worldPos, text, color, isCrit);
        }

        private static DamagePopup CreateInstance()
        {
            GameObject go = new GameObject("DamagePopup");
            DamagePopup popup = go.AddComponent<DamagePopup>();
            popup.BuildVisuals();
            return popup;
        }

        private void BuildVisuals()
        {
            Font font = GetBuiltinFont();

            _mainText = gameObject.AddComponent<TextMesh>();
            _mainText.font = font;
            _mainText.fontSize = 48;
            _mainText.characterSize = 0.065f;
            _mainText.anchor = TextAnchor.MiddleCenter;
            _mainText.alignment = TextAlignment.Center;
            _mainText.fontStyle = FontStyle.Bold;

            MeshRenderer mainMr = GetComponent<MeshRenderer>();
            if (mainMr != null)
            {
                if (font != null && font.material != null)
                {
                    mainMr.sharedMaterial = font.material;
                }
                mainMr.sortingOrder = 260;
            }

            GameObject shadowGo = new GameObject("Shadow");
            shadowGo.transform.SetParent(transform, false);
            shadowGo.transform.localPosition = new Vector3(0.035f, -0.035f, 0.01f);

            _shadowText = shadowGo.AddComponent<TextMesh>();
            _shadowText.font = font;
            _shadowText.fontSize = 48;
            _shadowText.characterSize = 0.065f;
            _shadowText.anchor = TextAnchor.MiddleCenter;
            _shadowText.alignment = TextAlignment.Center;
            _shadowText.fontStyle = FontStyle.Bold;
            _shadowText.color = new Color(0.05f, 0.05f, 0.08f, 0.9f);

            MeshRenderer shadowMr = shadowGo.GetComponent<MeshRenderer>();
            if (shadowMr != null)
            {
                if (font != null && font.material != null)
                {
                    shadowMr.sharedMaterial = font.material;
                }
                shadowMr.sortingOrder = 259;
            }
        }

        private void Init(Vector3 worldPos, string text, Color color, bool isCrit)
        {
            _isReleased = false;
            _elapsed = 0f;
            _duration = isCrit ? 0.78f : 0.62f;
            _baseColor = color;
            _targetScale = isCrit ? 1.38f : 1.0f;

            string display = isCrit ? text + "!" : text;
            _mainText.text = display;
            _mainText.color = color;
            _shadowText.text = display;
            _shadowText.color = new Color(0.05f, 0.05f, 0.08f, 0.92f);

            float jitterX = Random.Range(-0.35f, 0.35f);
            float jitterY = Random.Range(0.05f, 0.28f);
            transform.position = new Vector3(worldPos.x + jitterX, worldPos.y + jitterY, -0.5f);
            transform.localScale = Vector3.one * (_targetScale * 0.55f);

            _velocity = new Vector3(Random.Range(-0.55f, 0.55f), isCrit ? 2.45f : 1.9f, 0f);
        }

        private void Update()
        {
            if (_isReleased)
            {
                return;
            }

            float dt = Time.deltaTime;
            _elapsed += dt;

            transform.position += _velocity * dt;
            _velocity.y = Mathf.Lerp(_velocity.y, 0.25f, Mathf.Clamp01(dt * 4.5f));

            float t = Mathf.Clamp01(_elapsed / _duration);
            float popScale = t < 0.18f
                ? Mathf.Lerp(_targetScale * 0.55f, _targetScale * 1.15f, t / 0.18f)
                : Mathf.Lerp(_targetScale * 1.15f, _targetScale * 0.92f, (t - 0.18f) / 0.82f);
            transform.localScale = Vector3.one * popScale;

            float alpha = t > 0.58f ? Mathf.Lerp(1f, 0f, (t - 0.58f) / 0.42f) : 1f;
            Color c = _baseColor;
            c.a = alpha;
            _mainText.color = c;
            _shadowText.color = new Color(0.05f, 0.05f, 0.08f, alpha * 0.92f);

            if (_elapsed >= _duration)
            {
                ReleaseSelf();
            }
        }

        private void ReleaseSelf()
        {
            if (_isReleased)
            {
                return;
            }
            _isReleased = true;

            if (PoolManager.Instance != null)
            {
                PoolManager.Instance.Release(PoolKey, this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
