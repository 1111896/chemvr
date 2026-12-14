using UnityEngine;

namespace ChemistryLab.Environment
{
    /// <summary>
    /// 程序化天空盒生成器：运行时生成科技感渐变天空盒材质，
    /// 深蓝→青色的垂直渐变，带微弱星点/噪点，营造未来实验室氛围。
    /// 自动应用到场景。
    /// </summary>
    public class ProceduralSkybox : MonoBehaviour
    {
        private static ProceduralSkybox _instance;
        private bool _applied;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (ChemistryLab.Core.ChemVRVisualQualityDirector.IsVisualAuthorityActive) return;
            if (_instance != null || FindObjectOfType<ProceduralSkybox>() != null) return;
            var go = new GameObject("ProceduralSkybox");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ProceduralSkybox>();
            _instance.Invoke(nameof(Apply), 0.5f);
        }

        private void Apply()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_applied) return;
            _applied = true;

            Texture2D hdri = Resources.Load<Texture2D>("ChemVR_VintageMeasuringLab");
            Shader panoramicShader = Resources.Load<Shader>("ChemVRPanoramic");
            if (panoramicShader == null) panoramicShader = Shader.Find("Skybox/Panoramic");
            if (hdri != null && panoramicShader != null)
            {
                Material hdriMaterial = new Material(panoramicShader);
                hdriMaterial.name = "ChemVR Vintage Measuring Lab HDRI";
                hdriMaterial.SetTexture("_Tex", hdri);
                // The source panorama is intentionally bright. A restrained
                // grade keeps glass highlights readable without washing out
                // the mentor and safety overlays in the desktop mirror.
                // The panorama is used as a restrained room backdrop, not as
                // the key light. A cooler grade keeps the windows from
                // clipping white while the authored bench remains readable.
                hdriMaterial.SetColor("_Tint", new Color(0.54f, 0.63f, 0.66f, 1f));
                hdriMaterial.SetFloat("_Exposure", 0.22f);
                hdriMaterial.SetFloat("_Rotation", 18f);
                RenderSettings.skybox = hdriMaterial;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = 0.52f;
                RenderSettings.reflectionIntensity = 0.42f;
                Debug.Log("[ChemVR][天空盒] 已应用 Vintage Measuring Lab HDRI");
                return;
            }

            // HDRI 不可用时，继续使用程序化天空盒回退。
            Texture2D skyTex = GenerateSkyTexture(512, 512);

            // 创建天空盒材质（用6面天空盒Shader）
            Shader skyboxShader = Shader.Find("Skybox/6 Sided");
            if (skyboxShader == null)
            {
                // 回退：用渐变背景色
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.08f, 0.12f, 0.18f);
                Debug.Log("[ChemVR][天空盒] 6面天空盒Shader不可用，使用环境光替代");
                return;
            }

            Material skyboxMat = new Material(skyboxShader);
            // 6面都用同一张渐变纹理（简单但有效）
            skyboxMat.SetTexture("_FrontTex", skyTex);
            skyboxMat.SetTexture("_BackTex", skyTex);
            skyboxMat.SetTexture("_LeftTex", skyTex);
            skyboxMat.SetTexture("_RightTex", skyTex);
            skyboxMat.SetTexture("_UpTex", GenerateTopTexture(512, 512));
            skyboxMat.SetTexture("_DownTex", GenerateBottomTexture(512, 512));
            skyboxMat.SetFloat("_Exposure", 0.9f);
            skyboxMat.SetFloat("_Rotation", 0f);

            RenderSettings.skybox = skyboxMat;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.85f;
            RenderSettings.reflectionIntensity = 0.6f;

            Debug.Log("[ChemVR][天空盒] 程序化科技感天空盒已应用");
        }

        /// <summary>生成侧面渐变纹理：深蓝→青色→深蓝</summary>
        private Texture2D GenerateSkyTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height);
            Color[] pixels = new Color[width * height];

            Color topColor = new Color(0.02f, 0.05f, 0.12f);    // 深蓝
            Color midColor = new Color(0.05f, 0.12f, 0.22f);    // 中蓝
            Color bottomColor = new Color(0.08f, 0.18f, 0.28f); // 青蓝

            for (int y = 0; y < height; y++)
            {
                float t = (float)y / height;
                Color c;
                if (t < 0.5f)
                    c = Color.Lerp(topColor, midColor, t * 2f);
                else
                    c = Color.Lerp(midColor, bottomColor, (t - 0.5f) * 2f);

                // 添加微弱噪点
                float noise = Random.Range(-0.01f, 0.01f);
                c += new Color(noise, noise, noise);

                // 添加微弱水平条纹（模拟远处光带）
                if (Mathf.Abs(t - 0.3f) < 0.02f) c += new Color(0f, 0.05f, 0.1f);
                if (Mathf.Abs(t - 0.7f) < 0.015f) c += new Color(0f, 0.03f, 0.08f);

                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>生成顶面纹理：深黑蓝带微弱星点</summary>
        private Texture2D GenerateTopTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height);
            Color[] pixels = new Color[width * height];
            Color baseColor = new Color(0.01f, 0.02f, 0.05f);

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = baseColor;
                // 随机星点
                if (Random.value < 0.002f)
                {
                    float brightness = Random.Range(0.3f, 0.8f);
                    pixels[i] = new Color(brightness * 0.7f, brightness * 0.85f, brightness, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>生成底面纹理：深灰</summary>
        private Texture2D GenerateBottomTexture(int width, int height)
        {
            Texture2D tex = new Texture2D(width, height);
            Color[] pixels = new Color[width * height];
            Color baseColor = new Color(0.05f, 0.06f, 0.08f);

            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = baseColor;
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }
    }
}
