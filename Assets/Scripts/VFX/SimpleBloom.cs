using UnityEngine;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 简单Bloom后处理：内置渲染管线下的屏幕空间光晕效果。
    /// 提取亮部 → 高斯模糊 → 叠加回原图，让发光的器材/灯光/反应有光晕。
    /// 自动挂到主相机上。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class SimpleBloom : MonoBehaviour
    {
        [Range(0f, 1f)] public float threshold = 0.55f;
        [Range(0f, 3f)] public float intensity = 1.2f;
        [Range(1, 6)] public int blurIterations = 3;
        [Range(1, 4)] public int downsample = 2;

        private Material _bloomMaterial;
        private Camera _cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            var go = new GameObject("BloomHelper");
            go.AddComponent<BloomHelper>();
        }

        private class BloomHelper : MonoBehaviour
        {
            void Start()
            {
                Invoke(nameof(Attach), 1.2f);
            }

            void Attach()
            {
                var cam = Camera.main;
                if (cam != null && cam.GetComponent<SimpleBloom>() == null)
                {
                    cam.gameObject.AddComponent<SimpleBloom>();
                    Debug.Log("[ChemVR][Bloom] 后处理光晕已启用");
                }
                Destroy(gameObject);
            }
        }

        void Awake()
        {
            _cam = GetComponent<Camera>();
            Shader bloomShader = Resources.Load<Shader>("ChemVRBloom");
            if (bloomShader != null)
            {
                _bloomMaterial = new Material(bloomShader);
            }
            else
            {
                Debug.LogWarning("[ChemVR][Bloom] Bloom Shader未找到，后处理已禁用");
            }
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (_bloomMaterial == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            int width = source.width / downsample;
            int height = source.height / downsample;

            _bloomMaterial.SetFloat("_Threshold", threshold);
            _bloomMaterial.SetFloat("_Intensity", intensity);

            // Pass 0: 亮部提取
            RenderTexture bright = RenderTexture.GetTemporary(width, height, 0, source.format);
            Graphics.Blit(source, bright, _bloomMaterial, 0);

            // Pass 1+2: 高斯模糊（多轮）
            RenderTexture blurA = RenderTexture.GetTemporary(width, height, 0, source.format);
            RenderTexture blurB = RenderTexture.GetTemporary(width, height, 0, source.format);

            Graphics.Blit(bright, blurA);
            for (int i = 0; i < blurIterations; i++)
            {
                Graphics.Blit(blurA, blurB, _bloomMaterial, 1); // 水平
                Graphics.Blit(blurB, blurA, _bloomMaterial, 2); // 垂直
            }

            RenderTexture.ReleaseTemporary(blurB);
            RenderTexture.ReleaseTemporary(bright);

            // 叠加回原图
            Graphics.Blit(source, destination);
            Graphics.Blit(blurA, destination, _bloomMaterial, 3); // Additive叠加

            RenderTexture.ReleaseTemporary(blurA);
        }

        void OnDestroy()
        {
            if (_bloomMaterial != null) Destroy(_bloomMaterial);
        }
    }
}
