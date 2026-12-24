using System;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    /// <summary>
    /// Pooled red flashing ground/lane or circular warning telegraph with inner progress fill.
    /// Supports rotated 360-degree charger/bus lanes and glowing circular boss impact zones.
    /// </summary>
    public class TelegraphZone : MonoBehaviour
    {
        public const string PoolKey = "Combat.TelegraphZone";
        public static readonly List<TelegraphZone> ActiveZones = new List<TelegraphZone>();

        private SpriteRenderer _bgRenderer;
        private SpriteRenderer _fillRenderer;
        private SpriteRenderer _topBorder;
        private SpriteRenderer _bottomBorder;

        private Vector2 _size;
        private float _duration;
        private float _elapsed;
        private Action _onComplete;
        private bool _isCircle;
        private bool _isReleased;

        public static TelegraphZone Spawn(
            Vector3 centerPos,
            Vector2 size,
            float duration,
            Action onComplete,
            float rotationDeg = 0f,
            bool isCircle = false)
        {
            TelegraphZone zone = PoolManager.Instance != null
                ? PoolManager.Instance.Get<TelegraphZone>(PoolKey, CreateInstance)
                : CreateInstance();
            zone.Init(centerPos, size, duration, onComplete, rotationDeg, isCircle);
            return zone;
        }

        public static void CancelAll()
        {
            for (int i = ActiveZones.Count - 1; i >= 0; i--)
            {
                if (ActiveZones[i] != null)
                {
                    ActiveZones[i].Cancel();
                }
            }
            ActiveZones.Clear();
        }

        private static TelegraphZone CreateInstance()
        {
            GameObject go = new GameObject("TelegraphZone");
            TelegraphZone zone = go.AddComponent<TelegraphZone>();
            zone.BuildVisuals();
            return zone;
        }

        private void BuildVisuals()
        {
            Sprite rect = ProceduralArt.GetRectSprite();

            _bgRenderer = CreatePart("Bg", rect, 6, new Color(1f, 0.12f, 0.16f, 0.24f));
            _fillRenderer = CreatePart("Fill", rect, 7, new Color(1f, 0.22f, 0.18f, 0.56f));
            _topBorder = CreatePart("TopBorder", rect, 8, new Color(1f, 0.35f, 0.25f, 0.92f));
            _bottomBorder = CreatePart("BottomBorder", rect, 8, new Color(1f, 0.35f, 0.25f, 0.92f));
        }

        private SpriteRenderer CreatePart(string childName, Sprite sprite, int sortingOrder, Color color)
        {
            GameObject child = new GameObject(childName);
            child.transform.SetParent(transform, false);
            SpriteRenderer sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            sr.color = color;
            return sr;
        }

        public void Init(
            Vector3 centerPos,
            Vector2 size,
            float duration,
            Action onComplete,
            float rotationDeg = 0f,
            bool isCircle = false)
        {
            if (_bgRenderer == null)
            {
                BuildVisuals();
            }

            _isReleased = false;
            _isCircle = isCircle;
            _size = new Vector2(Mathf.Max(0.4f, size.x), Mathf.Max(0.25f, size.y));
            _duration = Mathf.Max(0.05f, duration);
            _elapsed = 0f;
            _onComplete = onComplete;

            transform.position = new Vector3(centerPos.x, centerPos.y, 0f);
            transform.rotation = Quaternion.Euler(0f, 0f, isCircle ? 0f : rotationDeg);
            transform.localScale = Vector3.one;

            if (isCircle)
            {
                float diameter = Mathf.Max(_size.x, _size.y);
                _bgRenderer.sprite = ProceduralArt.GetCircleSprite();
                _bgRenderer.transform.localPosition = Vector3.zero;
                _bgRenderer.transform.localScale = new Vector3(diameter, diameter, 1f);

                _fillRenderer.sprite = ProceduralArt.GetCircleSprite();
                _fillRenderer.transform.localPosition = Vector3.zero;
                _fillRenderer.transform.localScale = new Vector3(0.05f, 0.05f, 1f);

                _topBorder.gameObject.SetActive(true);
                _topBorder.sprite = ProceduralArt.GetRingSprite();
                _topBorder.transform.localPosition = Vector3.zero;
                _topBorder.transform.localScale = new Vector3(diameter, diameter, 1f);

                _bottomBorder.gameObject.SetActive(false);
            }
            else
            {
                Sprite rect = ProceduralArt.GetRectSprite();
                _bgRenderer.sprite = rect;
                _bgRenderer.transform.localPosition = Vector3.zero;
                _bgRenderer.transform.localScale = new Vector3(_size.x, _size.y, 1f);

                _fillRenderer.sprite = rect;
                _fillRenderer.transform.localPosition = Vector3.zero;
                _fillRenderer.transform.localScale = new Vector3(0.02f, _size.y, 1f);

                float borderThickness = Mathf.Clamp(_size.y * 0.08f, 0.05f, 0.14f);
                _topBorder.gameObject.SetActive(true);
                _topBorder.sprite = rect;
                _topBorder.transform.localPosition = new Vector3(0f, (_size.y - borderThickness) * 0.5f, 0f);
                _topBorder.transform.localScale = new Vector3(_size.x, borderThickness, 1f);

                _bottomBorder.gameObject.SetActive(true);
                _bottomBorder.sprite = rect;
                _bottomBorder.transform.localPosition = new Vector3(0f, -(_size.y - borderThickness) * 0.5f, 0f);
                _bottomBorder.transform.localScale = new Vector3(_size.x, borderThickness, 1f);
            }

            if (!ActiveZones.Contains(this))
            {
                ActiveZones.Add(this);
            }
        }

        public void Cancel()
        {
            _onComplete = null;
            ReleaseSelf();
        }

        private void Update()
        {
            if (_isReleased)
            {
                return;
            }

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat)
                {
                    Cancel();
                    return;
                }

                if (gm.State != GameState.Playing && gm.State != GameState.BossWarning)
                {
                    return;
                }
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _elapsed += dt;
            float progress = Mathf.Clamp01(_elapsed / _duration);

            if (_isCircle)
            {
                float diameter = Mathf.Max(_size.x, _size.y);
                float fillD = Mathf.Max(0.05f, diameter * progress);
                _fillRenderer.transform.localScale = new Vector3(fillD, fillD, 1f);
            }
            else if (_size.x >= _size.y * 1.4f)
            {
                _fillRenderer.transform.localScale = new Vector3(Mathf.Max(0.02f, _size.x * progress), _size.y, 1f);
            }
            else
            {
                _fillRenderer.transform.localScale = new Vector3(
                    Mathf.Max(0.02f, _size.x * progress),
                    Mathf.Max(0.02f, _size.y * progress),
                    1f);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsed * 22f);
            _bgRenderer.color = new Color(1f, 0.12f, 0.16f, Mathf.Lerp(0.18f, 0.36f, pulse));
            _fillRenderer.color = new Color(1f, Mathf.Lerp(0.28f, 0.08f, progress), 0.16f, Mathf.Lerp(0.35f, 0.72f, progress));
            Color borderColor = Color.Lerp(new Color(1f, 0.25f, 0.2f, 0.95f), new Color(1f, 0.90f, 0.25f, 1f), pulse);
            _topBorder.color = borderColor;
            if (!_isCircle)
            {
                _bottomBorder.color = borderColor;
            }

            if (_elapsed >= _duration)
            {
                Action callback = _onComplete;
                _onComplete = null;
                ReleaseSelf();
                callback?.Invoke();
            }
        }

        private void ReleaseSelf()
        {
            if (_isReleased)
            {
                return;
            }
            _isReleased = true;
            ActiveZones.Remove(this);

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
