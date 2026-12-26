using System;
using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class TelegraphZone : MonoBehaviour
    {
        public const string PoolKey = "Combat.TelegraphZone";
        public static readonly List<TelegraphZone> ActiveZones = new List<TelegraphZone>();

        private SpriteRenderer _bgRenderer, _fillRenderer, _topBorder, _bottomBorder;
        private Vector2 _size;
        private float _duration, _elapsed;
        private Action _onComplete;
        private bool _isCircle, _isReleased;

        public static TelegraphZone Spawn(Vector3 centerPos, Vector2 size, float duration, Action onComplete, float rotationDeg = 0f, bool isCircle = false)
        {
            TelegraphZone z = PoolManager.Instance != null ? PoolManager.Instance.Get<TelegraphZone>(PoolKey, CreateInstance) : CreateInstance();
            z.Init(centerPos, size, duration, onComplete, rotationDeg, isCircle);
            return z;
        }

        public static void CancelAll()
        {
            for (int i = ActiveZones.Count - 1; i >= 0; i--) ActiveZones[i]?.Cancel();
            ActiveZones.Clear();
        }

        private static TelegraphZone CreateInstance()
        {
            TelegraphZone z = new GameObject("TelegraphZone").AddComponent<TelegraphZone>();
            z.BuildVisuals();
            return z;
        }

        private void BuildVisuals()
        {
            Sprite rect = ProceduralArt.GetRectSprite();
            _bgRenderer = CreatePart("Bg", rect, 6);
            _fillRenderer = CreatePart("Fill", rect, 7);
            _topBorder = CreatePart("TopBorder", rect, 8);
            _bottomBorder = CreatePart("BottomBorder", rect, 8);
        }

        private SpriteRenderer CreatePart(string name, Sprite sprite, int order)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = order;
            return sr;
        }

        private static void SetupPart(SpriteRenderer sr, Sprite s, float y, float w, float h, bool active = true)
        {
            sr.gameObject.SetActive(active);
            if (!active) return;
            sr.sprite = s;
            sr.transform.localPosition = new Vector3(0f, y, 0f);
            sr.transform.localScale = new Vector3(w, h, 1f);
        }

        public void Init(Vector3 centerPos, Vector2 size, float duration, Action onComplete, float rotationDeg = 0f, bool isCircle = false)
        {
            if (_bgRenderer == null) BuildVisuals();
            _isReleased = false; _isCircle = isCircle; _elapsed = 0f; _onComplete = onComplete;
            _size = new Vector2(Mathf.Max(0.4f, size.x), Mathf.Max(0.25f, size.y));
            _duration = Mathf.Max(0.05f, duration);
            transform.SetPositionAndRotation(new Vector3(centerPos.x, centerPos.y, 0f), Quaternion.Euler(0f, 0f, isCircle ? 0f : rotationDeg));
            transform.localScale = Vector3.one;

            if (isCircle)
            {
                float d = Mathf.Max(_size.x, _size.y);
                Sprite c = ProceduralArt.GetCircleSprite();
                SetupPart(_bgRenderer, c, 0f, d, d);
                SetupPart(_fillRenderer, c, 0f, 0.05f, 0.05f);
                SetupPart(_topBorder, ProceduralArt.GetRingSprite(), 0f, d, d);
                SetupPart(_bottomBorder, null, 0f, 0f, 0f, false);
            }
            else
            {
                Sprite r = ProceduralArt.GetRectSprite();
                float bt = Mathf.Clamp(_size.y * 0.08f, 0.05f, 0.14f), by = (_size.y - bt) * 0.5f;
                SetupPart(_bgRenderer, r, 0f, _size.x, _size.y);
                SetupPart(_fillRenderer, r, 0f, 0.02f, _size.y);
                SetupPart(_topBorder, r, by, _size.x, bt);
                SetupPart(_bottomBorder, r, -by, _size.x, bt);
            }
            if (!ActiveZones.Contains(this)) ActiveZones.Add(this);
        }

        public void Cancel() { _onComplete = null; ReleaseSelf(); }

        private void Update()
        {
            if (_isReleased) return;
            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.State == GameState.MainMenu || gm.State == GameState.Victory || gm.State == GameState.Defeat) { Cancel(); return; }
                if (gm.State != GameState.Playing && gm.State != GameState.BossWarning) return;
            }
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _elapsed += dt;
            float p = Mathf.Clamp01(_elapsed / _duration);
            if (_isCircle)
            {
                float fd = Mathf.Max(0.05f, Mathf.Max(_size.x, _size.y) * p);
                _fillRenderer.transform.localScale = new Vector3(fd, fd, 1f);
            }
            else
            {
                _fillRenderer.transform.localScale = new Vector3(Mathf.Max(0.02f, _size.x * p), _size.x >= _size.y * 1.4f ? _size.y : Mathf.Max(0.02f, _size.y * p), 1f);
            }

            float pulse = 0.5f + 0.5f * Mathf.Sin(_elapsed * 22f);
            _bgRenderer.color = new Color(1f, 0.12f, 0.16f, Mathf.Lerp(0.18f, 0.36f, pulse));
            _fillRenderer.color = new Color(1f, Mathf.Lerp(0.28f, 0.08f, p), 0.16f, Mathf.Lerp(0.35f, 0.72f, p));
            Color bc = Color.Lerp(new Color(1f, 0.25f, 0.2f, 0.95f), new Color(1f, 0.90f, 0.25f, 1f), pulse);
            _topBorder.color = bc;
            if (!_isCircle) _bottomBorder.color = bc;

            if (_elapsed >= _duration) { Action cb = _onComplete; _onComplete = null; ReleaseSelf(); cb?.Invoke(); }
        }

        private void ReleaseSelf()
        {
            if (_isReleased) return;
            _isReleased = true;
            ActiveZones.Remove(this);
            if (PoolManager.Instance != null) PoolManager.Instance.Release(PoolKey, this); else Destroy(gameObject);
        }
    }
}
