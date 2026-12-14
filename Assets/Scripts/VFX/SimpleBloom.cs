using UnityEngine;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// Built-in Render Pipeline 下的轻量 Bloom 与 ACES 近似调色。
    /// 只使用临时 RenderTexture，不使用 GrabPass，适合 XR 单通道立体渲染。
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class SimpleBloom : MonoBehaviour
    {
        /// <summary>亮部提取阈值。</summary>
        [Range(0f, 2f)]
        public float threshold = 1.1f;

        /// <summary>叠加回原图的 Bloom 强度。</summary>
        [Range(0f, 0.35f)]
        public float intensity = 0.12f;

        /// <summary>高斯模糊迭代次数。</summary>
        [Range(1, 4)]
        public int blurIterations = 2;

        /// <summary>亮部纹理降采样倍率。</summary>
        [Range(1, 4)]
        public int downsample = 2;

        /// <summary>是否在 Bloom 合成后应用 ACES 近似映射。</summary>
        public bool enableTonemapping = true;

        private Material _bloomMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled)
                return;

            GameObject go = new GameObject("ChemVR Built-in Post Process Helper");
            go.AddComponent<BloomHelper>();
        }

        private sealed class BloomHelper : MonoBehaviour
        {
            private void Start()
            {
                Invoke(nameof(Attach), 1.2f);
            }

            private void Attach()
            {
                Camera camera = Camera.main;
                if (camera != null && camera.GetComponent<SimpleBloom>() == null)
                    camera.gameObject.AddComponent<SimpleBloom>();

                Destroy(gameObject);
            }
        }

        private void Awake()
        {
            Shader bloomShader = Resources.Load<Shader>("ChemVRBloom");
            if (bloomShader != null)
            {
                _bloomMaterial = new Material(bloomShader)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
            else
            {
                Debug.LogWarning("[ChemVR][Bloom] 未找到 ChemVRBloom，屏幕后处理已禁用。");
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (_bloomMaterial == null || source == null || destination == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            int scale = Mathf.Clamp(downsample, 1, 4);
            int width = Mathf.Max(1, source.width / scale);
            int height = Mathf.Max(1, source.height / scale);

            _bloomMaterial.SetFloat("_Threshold", threshold);
            _bloomMaterial.SetFloat("_Intensity", intensity);

            RenderTexture combined = RenderTexture.GetTemporary(
                source.width, source.height, 0, source.format);

            if (intensity > 0.001f)
            {
                RenderTexture bright = RenderTexture.GetTemporary(
                    width, height, 0, source.format);
                RenderTexture blurA = RenderTexture.GetTemporary(
                    width, height, 0, source.format);
                RenderTexture blurB = RenderTexture.GetTemporary(
                    width, height, 0, source.format);

                Graphics.Blit(source, bright, _bloomMaterial, 0);
                Graphics.Blit(bright, blurA);
                int iterations = Mathf.Clamp(blurIterations, 1, 4);
                for (int i = 0; i < iterations; i++)
                {
                    Graphics.Blit(blurA, blurB, _bloomMaterial, 1);
                    Graphics.Blit(blurB, blurA, _bloomMaterial, 2);
                }

                Graphics.Blit(source, combined);
                Graphics.Blit(blurA, combined, _bloomMaterial, 3);

                RenderTexture.ReleaseTemporary(blurB);
                RenderTexture.ReleaseTemporary(blurA);
                RenderTexture.ReleaseTemporary(bright);
            }
            else
            {
                Graphics.Blit(source, combined);
            }

            if (enableTonemapping)
                Graphics.Blit(combined, destination, _bloomMaterial, 4);
            else
                Graphics.Blit(combined, destination);

            RenderTexture.ReleaseTemporary(combined);
        }

        private void OnDestroy()
        {
            if (_bloomMaterial != null)
                Destroy(_bloomMaterial);
        }
    }
}
