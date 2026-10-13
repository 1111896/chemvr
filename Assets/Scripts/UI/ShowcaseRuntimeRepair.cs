using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Repairs invalid runtime-created materials in the deterministic showcase
    /// without changing authored materials that already render correctly.
    /// </summary>
    public sealed class ShowcaseRuntimeRepair : MonoBehaviour
    {
        private static ShowcaseRuntimeRepair _instance;
        private bool _captureMode;
        private float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<ShowcaseRuntimeRepair>() != null) return;
            var go = new GameObject("ChemVR Showcase Runtime Repair");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ShowcaseRuntimeRepair>();
        }

        public static void SetCaptureMode(bool enabled)
        {
            if (_instance == null)
            {
                var go = new GameObject("ChemVR Showcase Runtime Repair");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<ShowcaseRuntimeRepair>();
            }
            _instance._captureMode = enabled;
            if (enabled) _instance.RepairAll();
        }

        public static Material CreateParticleMaterial(Color color)
        {
            Shader shader = FindSupportedShader("Particles/Standard Unlit", "Legacy Shaders/Particles/Alpha Blended", "Sprites/Default", "Unlit/Color", "Standard");
            if (shader == null) return null;
            var material = new Material(shader) { color = color };
            Texture2D softCircle = CreateSoftCircleTexture();
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", softCircle);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", softCircle);
            if (material.HasProperty("_TintColor")) material.SetColor("_TintColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            material.renderQueue = 3000;
            return material;
        }

        private static Texture2D CreateSoftCircleTexture()
        {
            const int size = 48;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.name = "ChemVR Soft Particle";
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, radius));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void Update()
        {
            if (!_captureMode || Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + 0.25f;
            RepairAll();
        }

        private void RepairAll()
        {
            Renderer[] renderers = FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !NeedsRepair(renderer.sharedMaterial)) continue;
                Color color = ResolveColor(renderer.sharedMaterial, renderer);
                Material replacement = renderer is ParticleSystemRenderer
                    ? CreateParticleMaterial(color)
                    : CreateSolidMaterial(color);
                if (replacement != null) renderer.sharedMaterial = replacement;
            }

            ParticleSystemRenderer[] particles = FindObjectsOfType<ParticleSystemRenderer>(true);
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] == null) continue;
                if (particles[i].sharedMaterial != null && HasParticleTexture(particles[i].sharedMaterial)) continue;
                Color particleColor = Color.white;
                if (particles[i].sharedMaterial != null && particles[i].sharedMaterial.HasProperty("_Color"))
                    particleColor = particles[i].sharedMaterial.color;
                Material replacement = CreateParticleMaterial(particleColor);
                if (replacement != null) particles[i].sharedMaterial = replacement;
            }
        }

        private static bool HasParticleTexture(Material material)
        {
            if (material == null) return false;
            if (material.HasProperty("_MainTex")) return material.GetTexture("_MainTex") != null;
            if (material.HasProperty("_BaseMap")) return material.GetTexture("_BaseMap") != null;
            return false;
        }

        private static Material CreateSolidMaterial(Color color)
        {
            Shader shader = FindSupportedShader("Standard", "Unlit/Color", "Sprites/Default");
            if (shader == null) return null;
            var material = new Material(shader) { color = color };
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        private static bool NeedsRepair(Material material)
        {
            if (material == null || material.shader == null) return true;
            Shader shader = material.shader;
            if (!shader.isSupported || shader.name.Contains("InternalError")) return true;
            Color color;
            try { color = material.color; }
            catch { return false; }
            return color.r > 0.92f && color.b > 0.92f && color.g < 0.08f;
        }

        private static Color ResolveColor(Material material, Renderer renderer)
        {
            try
            {
                if (material != null && material.HasProperty("_Color")) return material.color;
            }
            catch { }
            return renderer is ParticleSystemRenderer ? Color.white : new Color(0.28f, 0.38f, 0.42f, 1f);
        }

        private static Shader FindSupportedShader(params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                Shader shader = Shader.Find(names[i]);
                if (shader != null && shader.isSupported) return shader;
            }
            return null;
        }
    }
}
