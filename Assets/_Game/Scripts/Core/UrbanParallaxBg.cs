using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class UrbanParallaxBg : MonoBehaviour
    {
        private SpriteRenderer _outerFill, _customBg;
        private readonly List<SpriteRenderer> _curbRails = new List<SpriteRenderer>();
        private Color _baseNeon = new Color(1f, 0.70f, 0.22f, 1f);
        private bool _built;

        private void Awake() => EnsureBuilt();

        public void ApplyTheme(StageConfig stage)
        {
            EnsureBuilt();
            _baseNeon = stage != null ? stage.shopAccentColor : new Color(1.0f, 0.72f, 0.20f);
            if (_outerFill != null) _outerFill.color = stage != null ? stage.skyTopColor : new Color(0.08f, 0.11f, 0.22f);

            int idx = stage != null ? Mathf.Clamp(stage.stageIndex, 1, SaveData.MaxStageCount) : 1;
            Sprite bg = Resources.Load<Sprite>($"Art/bg_stage{idx}");
            if (_customBg != null)
            {
                _customBg.gameObject.SetActive(bg != null);
                if (bg != null)
                {
                    _customBg.sprite = bg;
                    _customBg.color = Color.white;
                    Vector3 sz = bg.bounds.size;
                    float sc = Mathf.Max((CameraFollow2D.BgHalfWidth * 2f) / Mathf.Max(0.1f, sz.x),
                        (CameraFollow2D.BgHalfHeight * 2f) / Mathf.Max(0.1f, sz.y));
                    _customBg.transform.localScale = new Vector3(sc, sc, 1f);
                }
            }
            SetCurbColor(new Color(_baseNeon.r, _baseNeon.g, _baseNeon.b, 0.56f));
        }

        public void UpdateParallax(float cameraX)
        {
            EnsureBuilt();
            float pulse = 0.84f + 0.16f * Mathf.Sin(Time.time * 2.4f);
            Color curb = Color.Lerp(_baseNeon, Color.white, (pulse - 0.84f) * 1.2f);
            curb.a = 0.46f + 0.14f * pulse;
            SetCurbColor(curb);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            Sprite rect = ProceduralArt.GetRectSprite();
            _outerFill = MakeSprite(transform, "OuterSafetyBackdrop", rect, Vector3.zero, new Vector3(64f, 44f, 1f), -101, new Color(0.08f, 0.11f, 0.22f, 1f));
            _customBg = MakeSprite(transform, "CustomPlazaBackdrop", null, Vector3.zero, Vector3.one, -100, Color.white);
            _customBg.gameObject.SetActive(false);

            var root = new GameObject("PlayableCurbBoundary").transform;
            root.SetParent(transform, false);
            const float t = 0.14f, pad = 0.42f;
            float x0 = GameManager.ArenaMinX - pad, x1 = GameManager.ArenaMaxX + pad, y0 = GameManager.ArenaMinY - pad, y1 = GameManager.ArenaMaxY + pad;
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f, bw = x1 - x0, bh = y1 - y0;
            var ink = new Color(0.06f, 0.07f, 0.11f, 0.85f);
            AddCurb(root, "N", rect, new Vector3(cx, y1, 0f), new Vector3(bw + 0.32f, 0.30f, 1f), new Vector3(bw, t, 1f), ink);
            AddCurb(root, "S", rect, new Vector3(cx, y0, 0f), new Vector3(bw + 0.32f, 0.30f, 1f), new Vector3(bw, t, 1f), ink);
            AddCurb(root, "W", rect, new Vector3(x0, cy, 0f), new Vector3(0.30f, bh + 0.32f, 1f), new Vector3(t, bh, 1f), ink);
            AddCurb(root, "E", rect, new Vector3(x1, cy, 0f), new Vector3(0.30f, bh + 0.32f, 1f), new Vector3(t, bh, 1f), ink);
            ApplyTheme(null);
        }

        private void AddCurb(Transform root, string tag, Sprite rect, Vector3 pos, Vector3 inkS, Vector3 railS, Color ink)
        {
            MakeSprite(root, "Curb" + tag + "_Ink", rect, pos, inkS, -51, ink);
            _curbRails.Add(MakeSprite(root, "NeonRail" + tag, rect, pos, railS, -50, Color.white));
        }

        private static SpriteRenderer MakeSprite(Transform p, string name, Sprite sp, Vector3 pos, Vector3 sc, int order, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(p, false); go.transform.localPosition = pos; go.transform.localScale = sc;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp; sr.sortingOrder = order; sr.color = col;
            return sr;
        }

        private void SetCurbColor(Color col) { for (int i = 0; i < _curbRails.Count; i++) if (_curbRails[i] != null) _curbRails[i].color = col; }
    }
}
