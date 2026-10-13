using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ChemistryLab.Core;

namespace ChemistryLab
{
    public class Visualizer : MonoBehaviour
    {
        [Header("Particle Systems")]
        public ParticleSystem splashParticles;
        public ParticleSystem explosionParticles;
        public ParticleSystem gasLeakageParticles;
        public ParticleSystem bubblingParticles;
        public ParticleSystem precipitationParticles;
        public ParticleSystem colorChangeParticles;
        public ParticleSystem heatParticles;

        [Header("Screen Effects")]
        public Image screenFlashImage;

        [Header("Pool Settings")]
        public int poolSizePerEffect = 5;
        public float effectLifetime = 5f;

        private readonly Dictionary<string, Queue<ParticleSystem>> _pools = new();
        private readonly List<ActiveEffect> _activeEffects = new();

        private class ActiveEffect { public ParticleSystem ps; public float spawnTime; public string poolKey; }

        void Awake() { ServiceLocator.Register(this); }
        void OnDestroy() => ServiceLocator.Unregister<Visualizer>();

        void Start()
        {
            if (ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled)
            {
                EnsureDefaultEffectTemplates();
                InitializePools();
            }
        }

        void Update()
        {
            for (int i = _activeEffects.Count - 1; i >= 0; i--)
            {
                if (Time.time - _activeEffects[i].spawnTime > effectLifetime)
                {
                    Return(_activeEffects[i]);
                    _activeEffects.RemoveAt(i);
                }
            }
        }

        private void EnsureDefaultEffectTemplates()
        {
            if (splashParticles == null) splashParticles = CreateSimpleEffect("Default Splash", Color.white);
            if (explosionParticles == null) explosionParticles = CreateSimpleEffect("Default Explosion", Color.red);
            if (gasLeakageParticles == null) gasLeakageParticles = CreateSimpleEffect("Default Gas", Color.white);
            if (bubblingParticles == null) bubblingParticles = CreateSimpleEffect("Default Bubbles", Color.white);
            if (precipitationParticles == null) precipitationParticles = CreateSimpleEffect("Default Precipitation", Color.white);
            if (colorChangeParticles == null) colorChangeParticles = CreateSimpleEffect("Default Color Change", Color.cyan);
            if (heatParticles == null) heatParticles = CreateSimpleEffect("Default Heat", new Color(1f, 0.5f, 0.1f, 1f));
        }

        private ParticleSystem CreateSimpleEffect(string effectName, Color color)
        {
            var effectGo = new GameObject(effectName);
            effectGo.transform.SetParent(transform, false);

            var ps = effectGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 0.8f;
            main.startSpeed = 0.35f;
            main.startSize = 0.05f;
            main.startColor = color;
            main.loop = false;
            main.playOnAwake = false;

            var emission = ps.emission;
            emission.rateOverTime = 35f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.06f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                Shader particleShader = Shader.Find("Sprites/Default");
                if (particleShader == null) particleShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (particleShader != null)
                {
                    var material = new Material(particleShader) { color = color };
                    material.mainTexture = CreateSoftCircleTexture();
                    material.EnableKeyword("_ALPHABLEND_ON");
                    material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.renderQueue = 3000;
                    renderer.sharedMaterial = material;
                }
            }

            effectGo.SetActive(false);
            return ps;
        }

        private static Texture2D CreateSoftCircleTexture()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.SmoothStep(0.55f, 1f, radius)));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void InitializePools()
        {
            if (splashParticles) CreatePool("splash", splashParticles);
            if (explosionParticles) CreatePool("explosion", explosionParticles);
            if (gasLeakageParticles) CreatePool("gas", gasLeakageParticles);
            if (bubblingParticles) CreatePool("bubble", bubblingParticles);
            if (precipitationParticles) CreatePool("precipitation", precipitationParticles);
            if (colorChangeParticles) CreatePool("colorChange", colorChangeParticles);
            if (heatParticles) CreatePool("heat", heatParticles);
        }

        private void CreatePool(string key, ParticleSystem template)
        {
            var pool = new Queue<ParticleSystem>();
            for (int i = 0; i < poolSizePerEffect; i++)
            {
                var ps = Instantiate(template, transform);
                ps.gameObject.SetActive(false);
                pool.Enqueue(ps);
            }
            _pools[key] = pool;
        }

        private ParticleSystem Take(string key, Vector3 pos)
        {
            if (!_pools.ContainsKey(key) || _pools[key].Count == 0) return null;
            var ps = _pools[key].Dequeue();
            ps.transform.position = pos;
            ps.gameObject.SetActive(true);
            ps.Clear();
            ps.Play();
            _activeEffects.Add(new ActiveEffect { ps = ps, spawnTime = Time.time, poolKey = key });
            return ps;
        }

        private void Return(ActiveEffect e) { e.ps.Stop(); e.ps.gameObject.SetActive(false); if (_pools.ContainsKey(e.poolKey)) _pools[e.poolKey].Enqueue(e.ps); }

        public void PlaySplashingEffect(Vector3 pos, Color c) { var p = Take("splash", pos); if (p) { var m = p.main; m.startColor = c; } }
        public void PlayExplosionEffect(Vector3 pos, Color c) { Take("explosion", pos); StartCoroutine(FlashScreen(Color.red)); }
        public void PlayGasLeakage(Vector3 pos, Color c) { Take("gas", pos); }
        public void PlayBubblingEffect(Vector3 pos, Color c) { Take("bubble", pos); }
        public void PlayPrecipitationEffect(Vector3 pos, Color c) { Take("precipitation", pos); }
        public void PlayColorChangeEffect(Vector3 pos, Color c) { Take("colorChange", pos); }
        public void PlayHeatEffect(Vector3 pos) { Take("heat", pos); }

        private IEnumerator FlashScreen(Color color)
        {
            if (screenFlashImage == null) yield break;
            screenFlashImage.color = color;
            screenFlashImage.gameObject.SetActive(true);
            float d = 0.5f, e = 0;
            while (e < d) { e += Time.unscaledDeltaTime; var c = screenFlashImage.color; c.a = 1f - (e / d); screenFlashImage.color = c; yield return null; }
            screenFlashImage.gameObject.SetActive(false);
        }
    }
}
