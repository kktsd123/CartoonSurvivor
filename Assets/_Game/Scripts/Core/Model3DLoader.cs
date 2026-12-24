using UnityEngine;

namespace CartoonSurvivor
{
    public static class Model3DLoader
    {
        private static Shader _cachedLiteShader;

        public static GameObject TryAttachModel3D(Transform parent, string modelId, float targetWorldHeight, out Animator animator)
        {
            animator = null;
            if (parent == null || string.IsNullOrEmpty(modelId)) return null;

            GameObject prefab = Resources.Load<GameObject>("Models3D/" + modelId);
            if (prefab == null) return null;

            GameObject inst = Object.Instantiate(prefab, parent);
            inst.name = "Model3D_" + modelId;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers != null && renderers.Length > 0)
            {
                Bounds combined = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    combined.Encapsulate(renderers[i].bounds);
                }

                float h = Mathf.Max(0.05f, combined.size.y);
                float scale = Mathf.Max(0.1f, targetWorldHeight) / h;
                inst.transform.localScale = Vector3.one * scale;
                // Keep model feet seated near the ground shadow center
                inst.transform.localPosition = new Vector3(0f, -targetWorldHeight * 0.42f, 0f);

                Shader lite = GetLightweightShader();
                if (lite != null)
                {
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        Material[] mats = renderers[i].materials;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            Material mat = mats[m];
                            if (mat == null || mat.shader == null) continue;
                            string sName = mat.shader.name;
                            if (sName.Contains("Standard") || sName.Contains("Universal Render Pipeline"))
                            {
                                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex")
                                    : (mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null);
                                Color col = mat.HasProperty("_Color") ? mat.color
                                    : (mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white);
                                mat.shader = lite;
                                if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
                                if (mat.HasProperty("_Color")) mat.color = col;
                            }
                        }
                    }
                }
            }

            animator = inst.GetComponentInChildren<Animator>(true);
            return inst;
        }

        private static Shader GetLightweightShader()
        {
            if (_cachedLiteShader != null) return _cachedLiteShader;
            _cachedLiteShader = Shader.Find("Mobile/Diffuse");
            if (_cachedLiteShader == null) _cachedLiteShader = Shader.Find("Unlit/Texture");
            return _cachedLiteShader;
        }
    }
}
