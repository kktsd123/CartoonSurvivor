using System.Collections.Generic;
using UnityEngine;

namespace CartoonSurvivor
{
    public class UrbanParallaxBg : MonoBehaviour
    {
        private SpriteRenderer _outerFillRenderer;
        private SpriteRenderer _customBgRenderer;
        private readonly List<SpriteRenderer> _curbRailRenderers = new List<SpriteRenderer>();

        private Color _baseNeonColor = new Color(1f, 0.70f, 0.22f, 1f);
        private bool _built;

        private void Awake()
        {
            EnsureBuilt();
        }

        public void ApplyTheme(StageConfig stage)
        {
            EnsureBuilt();

            Color rim = stage != null ? stage.skyTopColor : new Color(0.08f, 0.11f, 0.22f);
            Color neon = stage != null ? stage.shopAccentColor : new Color(1.0f, 0.72f, 0.20f);
            _baseNeonColor = neon;

            if (_outerFillRenderer != null)
            {
                _outerFillRenderer.color = rim;
            }

            int stageIndex = stage != null ? Mathf.Clamp(stage.stageIndex, 1, SaveData.MaxStageCount) : 1;
            Sprite bgSprite = Resources.Load<Sprite>($"Art/bg_stage{stageIndex}");

            if (bgSprite != null && _customBgRenderer != null)
            {
                _customBgRenderer.sprite = bgSprite;
                _customBgRenderer.color = Color.white;
                _customBgRenderer.gameObject.SetActive(true);

                // Cover 28.8 x 16.2 world units (16:9) so tilted 3D perspective edge-peek never reveals void
                Vector3 sprSize = bgSprite.bounds.size;
                float coverW = CameraFollow2D.BgHalfWidth * 2f;
                float coverH = CameraFollow2D.BgHalfHeight * 2f;
                float coverScale = Mathf.Max(coverW / Mathf.Max(0.1f, sprSize.x), coverH / Mathf.Max(0.1f, sprSize.y));
                _customBgRenderer.transform.localScale = new Vector3(coverScale, coverScale, 1f);
            }
            else if (_customBgRenderer != null)
            {
                _customBgRenderer.gameObject.SetActive(false);
            }

            Color subtleCurb = neon;
            subtleCurb.a = 0.56f;
            SetColorAll(_curbRailRenderers, subtleCurb);
        }

        public void UpdateParallax(float cameraX)
        {
            EnsureBuilt();
            float pulse = 0.84f + 0.16f * Mathf.Sin(Time.time * 2.4f);
            Color curbCol = Color.Lerp(_baseNeonColor, Color.white, (pulse - 0.84f) * 1.2f);
            curbCol.a = 0.46f + 0.14f * pulse;
            SetColorAll(_curbRailRenderers, curbCol);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            Sprite rect = ProceduralArt.GetRectSprite();

            // Ultra-wide safety backdrop quad so no aspect ratio ever shows Unity's default blue clear color
            _outerFillRenderer = CreateSpriteUnder(transform, "OuterSafetyBackdrop", rect, Vector3.zero, new Vector3(64f, 44f, 1f), -101);
            _outerFillRenderer.color = new Color(0.08f, 0.11f, 0.22f, 1f);

            // Full-color 16:9 urban plaza map on Z=0
            var customGo = new GameObject("CustomPlazaBackdrop");
            customGo.transform.SetParent(transform, false);
            customGo.transform.localPosition = Vector3.zero;
            _customBgRenderer = customGo.AddComponent<SpriteRenderer>();
            _customBgRenderer.sortingOrder = -100;
            _customBgRenderer.color = Color.white;
            customGo.SetActive(false);

            // Subtle glowing neon playable-curb boundary rail marking exact ArenaMin/Max bounds
            var curbRoot = new GameObject("PlayableCurbBoundary");
            curbRoot.transform.SetParent(transform, false);

            const float curbThick = 0.14f;
            const float pad = 0.42f;
            float bxMin = GameManager.ArenaMinX - pad;
            float bxMax = GameManager.ArenaMaxX + pad;
            float byMin = GameManager.ArenaMinY - pad;
            float byMax = GameManager.ArenaMaxY + pad;
            float cx = (bxMin + bxMax) * 0.5f;
            float cy = (byMin + byMax) * 0.5f;
            float bw = bxMax - bxMin;
            float bh = byMax - byMin;

            var curbInk = new Color(0.06f, 0.07f, 0.11f, 0.85f);
            CreateSolidUnder(curbRoot.transform, "CurbN_Ink", rect, new Vector3(cx, byMax, 0f), new Vector3(bw + 0.32f, 0.30f, 1f), -51, curbInk);
            CreateSolidUnder(curbRoot.transform, "CurbS_Ink", rect, new Vector3(cx, byMin, 0f), new Vector3(bw + 0.32f, 0.30f, 1f), -51, curbInk);
            CreateSolidUnder(curbRoot.transform, "CurbW_Ink", rect, new Vector3(bxMin, cy, 0f), new Vector3(0.30f, bh + 0.32f, 1f), -51, curbInk);
            CreateSolidUnder(curbRoot.transform, "CurbE_Ink", rect, new Vector3(bxMax, cy, 0f), new Vector3(0.30f, bh + 0.32f, 1f), -51, curbInk);

            _curbRailRenderers.Add(CreateSpriteUnder(curbRoot.transform, "NeonRailN", rect, new Vector3(cx, byMax, 0f), new Vector3(bw, curbThick, 1f), -50));
            _curbRailRenderers.Add(CreateSpriteUnder(curbRoot.transform, "NeonRailS", rect, new Vector3(cx, byMin, 0f), new Vector3(bw, curbThick, 1f), -50));
            _curbRailRenderers.Add(CreateSpriteUnder(curbRoot.transform, "NeonRailW", rect, new Vector3(bxMin, cy, 0f), new Vector3(curbThick, bh, 1f), -50));
            _curbRailRenderers.Add(CreateSpriteUnder(curbRoot.transform, "NeonRailE", rect, new Vector3(bxMax, cy, 0f), new Vector3(curbThick, bh, 1f), -50));

            ApplyTheme(null);
        }

        private static SpriteRenderer CreateSpriteUnder(Transform parent, string objName, Sprite sprite, Vector3 pos, Vector3 scale, int sortingOrder)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            return sr;
        }

        private static void CreateSolidUnder(Transform parent, string objName, Sprite sprite, Vector3 pos, Vector3 scale, int sortingOrder, Color col)
        {
            var sr = CreateSpriteUnder(parent, objName, sprite, pos, scale, sortingOrder);
            sr.color = col;
        }

        private static void SetColorAll(List<SpriteRenderer> list, Color col)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null) list[i].color = col;
            }
        }
    }
}
