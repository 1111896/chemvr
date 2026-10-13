using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Presentation-only lighting and backdrop pass for the desktop mirror.
    /// It leaves the authored lab and headset camera untouched, while giving
    /// the competition capture a darker, higher-contrast hero composition.
    /// </summary>
    public sealed class ChemVRVisualPolish : MonoBehaviour
    {
        private static ChemVRVisualPolish _instance;
        private Renderer _accentRenderer;
        private Material _accentMaterial;
        private float _pulsePhase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<ChemVRVisualPolish>() != null) return;
            GameObject host = new GameObject("ChemVR Visual Polish");
            DontDestroyOnLoad(host);
            _instance = host.AddComponent<ChemVRVisualPolish>();
        }

        private void Start()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            ApplyWorldGrade();
            CreateHeroBackdrop();
            CreateHeroLights();
            CreateGridFloor();
            CreateAmbientParticles();
            if (GameObject.Find("ChemVR Hero Backdrop Accent") != null)
            {
                _accentRenderer = GameObject.Find("ChemVR Hero Backdrop Accent").GetComponent<Renderer>();
                if (_accentRenderer != null) _accentMaterial = _accentRenderer.sharedMaterial;
            }
        }

        private void Update()
        {
            if (_accentMaterial == null) return;
            _pulsePhase += Time.unscaledDeltaTime * 1.8f;
            float pulse = (Mathf.Sin(_pulsePhase) + 1f) * 0.5f;
            float emission = 1.2f + pulse * 0.9f;
            if (_accentMaterial.HasProperty("_EmissionColor"))
            {
                _accentMaterial.SetColor("_EmissionColor", new Color(0.1f, 0.78f, 0.88f, 1f) * emission);
            }
        }

        private static void ApplyWorldGrade()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.08f, 0.13f, 0.17f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.18f, 0.23f, 0.25f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.035f, 0.05f, 0.06f, 1f);
            RenderSettings.reflectionIntensity = 0.72f;

            Camera camera = Camera.main;
            if (camera != null && !XRSettings.isDeviceActive)
            {
                camera.fieldOfView = 48f;
                camera.backgroundColor = new Color(0.025f, 0.045f, 0.06f, 1f);
            }

            Light[] lights = FindObjectsOfType<Light>(true);
            foreach (Light light in lights)
            {
                if (light == null) continue;
                if (light.type == LightType.Directional) light.intensity = Mathf.Min(light.intensity, 0.72f);
                else if (light.type == LightType.Area) light.intensity = Mathf.Min(light.intensity, 1.1f);
            }
        }

        private static void CreateHeroBackdrop()
        {
            if (GameObject.Find("ChemVR Hero Backdrop") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            GameObject backdrop = GameObject.CreatePrimitive(PrimitiveType.Cube);
            backdrop.name = "ChemVR Hero Backdrop";
            backdrop.transform.position = center + new Vector3(0f, 1.08f, 1.18f);
            backdrop.transform.localScale = new Vector3(3.2f, 1.45f, 0.04f);
            Collider collider = backdrop.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            SetMaterial(backdrop, new Color(0.065f, 0.14f, 0.18f, 1f), 0.28f);

            GameObject accent = GameObject.CreatePrimitive(PrimitiveType.Cube);
            accent.name = "ChemVR Hero Backdrop Accent";
            accent.transform.position = center + new Vector3(0f, 0.63f, 1.14f);
            accent.transform.localScale = new Vector3(3.2f, 0.012f, 0.012f);
            Collider accentCollider = accent.GetComponent<Collider>();
            if (accentCollider != null) Destroy(accentCollider);
            SetMaterial(accent, new Color(0.1f, 0.78f, 0.88f, 1f), 1.9f);
        }

        private static void CreateHeroLights()
        {
            if (GameObject.Find("ChemVR Hero Key Light") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            CreatePointLight("ChemVR Hero Key Light", center + new Vector3(-0.7f, 1.75f, -0.65f), new Color(0.62f, 0.9f, 1f, 1f), 2.0f, 2.8f);
            CreatePointLight("ChemVR Hero Fill Light", center + new Vector3(0.85f, 1.25f, -0.1f), new Color(1f, 0.58f, 0.28f, 1f), 1.15f, 2.0f);
            CreatePointLight("ChemVR Hero Rim Light", center + new Vector3(0f, 1.8f, 0.75f), new Color(0.14f, 0.78f, 0.92f, 1f), 1.4f, 1.6f);
        }

        /// <summary>
        /// 实验桌下方的氛围科技网格地面（半透明青色细线），给评委视角提供
        /// “数字实验室”的空间纵深，同时不遮挡实验器材。
        /// </summary>
        private static void CreateGridFloor()
        {
            if (GameObject.Find("ChemVR Grid Floor") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            GameObject grid = GameObject.CreatePrimitive(PrimitiveType.Quad);
            grid.name = "ChemVR Grid Floor";
            grid.transform.position = new Vector3(center.x, 0.015f, center.z);
            grid.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            grid.transform.localScale = new Vector3(4.4f, 4.4f, 1f);
            Collider collider = grid.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            Renderer renderer = grid.GetComponent<Renderer>();
            if (renderer == null) return;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");
            if (shader == null) return;

            Material material = new Material(shader);
            material.name = "ChemVR Grid Floor Material";
            Texture2D gridTexture = CreateGridTexture(256, 256);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", gridTexture);
            material.color = new Color(0.05f, 0.55f, 0.62f, 0.30f);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.1f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.02f, 0.22f, 0.26f, 1f));
            }
            material.renderQueue = 3000;
            if (material.HasProperty("_Mode"))
            {
                material.SetFloat("_Mode", 3f);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            renderer.sharedMaterial = material;
        }

        private static Texture2D CreateGridTexture(int width, int height)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.name = "ChemVR Grid Texture";
            texture.wrapMode = TextureWrapMode.Repeat;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color line = new Color(0.35f, 0.95f, 1f, 0.85f);
            int spacing = 32;
            int thickness = 2;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool onLine = x % spacing < thickness || y % spacing < thickness;
                    texture.SetPixel(x, y, onLine ? line : clear);
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>实验桌上方缓慢漂浮的青色氛围粒子（尘埃），增强科技感纵深感。</summary>
        private static void CreateAmbientParticles()
        {
            if (GameObject.Find("ChemVR Ambient Particles") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            GameObject go = new GameObject("ChemVR Ambient Particles");
            go.transform.position = center + new Vector3(0f, 0.5f, 0f);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            // 先停止再配置，避免在播放状态下修改 duration 触发 Unity 报错
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.startColor = new Color(0.4f, 0.9f, 1f, 0.35f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.07f);
            main.maxParticles = 90;
            main.duration = float.PositiveInfinity;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 4f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.6f, 1.4f, 2.4f);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.4f, 0.9f, 1f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.6f, 0.9f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = gradient;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
        }

        private static void CreatePointLight(string name, Vector3 position, Color color, float intensity, float range)
        {
            GameObject go = new GameObject(name);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        private static void SetMaterial(GameObject target, Color color, float emission)
        {
            Renderer renderer = target.GetComponent<Renderer>();
            if (renderer == null) return;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Unlit/Color");
            if (shader == null) return;
            Material material = new Material(shader);
            material.color = color;
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.42f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emission);
            }
            renderer.sharedMaterial = material;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
