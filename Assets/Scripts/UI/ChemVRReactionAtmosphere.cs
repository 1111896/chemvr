using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 实验反应氛围增强（纯视觉层，不触碰任何交互逻辑）：
    /// 只读 ReactionVisualDirector.CurrentTelemetry，当实验处于反应中（operation=reaction
    /// 且 progress&lt;1）时：工位上方呈现沸腾气泡/蒸汽白雾/青色反应光晕，
    /// 并将"容器内气泡"粒子挂到正在反应的容器液面上（真实冒泡）；
    /// 反应结束平滑消退。所有粒子运行时创建，缺依赖全部安全跳过。
    /// </summary>
    public sealed class ChemVRReactionAtmosphere : MonoBehaviour
    {
        private ParticleSystem _bubbles;
        private ParticleSystem _steam;
        private ParticleSystem _glow;
        private ParticleSystem _containerBubbles;
        private Transform _containerAnchor;
        private float _intensity;
        private float _phase;

        private void Start()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            _bubbles = BuildParticle("Atmosphere Bubbles", new Color(0.85f, 0.95f, 1f, 0.55f), 0.035f, 1.4f);
            _steam = BuildParticle("Atmosphere Steam", new Color(0.92f, 0.94f, 0.96f, 0.30f), 0.16f, 2.4f);
            _glow = BuildParticle("Atmosphere Glow", new Color(0.30f, 0.85f, 1f, 0.28f), 0.10f, 1.0f);
            _containerBubbles = BuildParticle("Atmosphere In-Container Bubbles", new Color(0.9f, 0.97f, 1f, 0.6f), 0.025f, 0.9f);
            ConfigureBubbles(_bubbles, 1.1f, 0.16f, 0.5f, 30);
            ConfigureSteam(_steam, 1.6f, 0.9f, 0.2f, 12);
            ConfigureGlow(_glow, 1.4f, 0.7f, 0.4f, 8);
            ConfigureContainerBubbles(_containerBubbles, 8f, 0.085f, 0.5f, 16);

            ReactionVisualDirector.OnTelemetryChanged += OnTelemetry;
        }

        private void OnTelemetry(ReactionTelemetrySnapshot snapshot)
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            bool reacting = snapshot != null &&
                            string.Equals(snapshot.operation, "reaction", System.StringComparison.OrdinalIgnoreCase) &&
                            snapshot.reactionProgress < 0.99f;
            if (!reacting) return;
            _intensity = 1f;

            if (_containerBubbles != null)
            {
                Transform anchor = null;
                if (!string.IsNullOrEmpty(snapshot.focusedObject))
                {
                    GameObject target = GameObject.Find(snapshot.focusedObject);
                    if (target != null)
                    {
                        var liquid = target.GetComponentInChildren<LiquidContainer>();
                        anchor = liquid != null && liquid.liquidMeshTransform != null
                            ? liquid.liquidMeshTransform
                            : target.transform;
                    }
                }
                _containerAnchor = anchor;
                if (anchor != null)
                {
                    _containerBubbles.transform.SetParent(anchor, false);
                    _containerBubbles.transform.localPosition = new Vector3(0f, 0.01f, 0f);
                    _containerBubbles.transform.localScale = Vector3.one;
                }
                else
                {
                    _containerBubbles.transform.SetParent(null, false);
                    Vector3 center = transform.position;
                    _containerBubbles.transform.position = center + new Vector3(0f, 0.35f, 0f);
                }
            }
        }

        private void Update()
        {
            var t = ReactionVisualDirector.CurrentTelemetry;
            bool reacting = t != null &&
                            string.Equals(t.operation, "reaction", System.StringComparison.OrdinalIgnoreCase) &&
                            t.reactionProgress < 0.99f;
            if (reacting) _intensity = 1f;
            else _intensity = Mathf.Max(0f, _intensity - Time.unscaledDeltaTime * 0.5f);

            _phase += Time.unscaledDeltaTime * 2f;
            float breathe = 0.85f + 0.15f * Mathf.Sin(_phase);
            SetActive(_bubbles, _intensity > 0.05f);
            SetActive(_steam, _intensity > 0.05f);
            SetActive(_glow, _intensity > 0.05f);
            SetActive(_containerBubbles, _intensity > 0.05f && _containerAnchor != null);
            if (_glow != null) _glow.transform.localScale = Vector3.one * (1f + _intensity * 0.5f * breathe);
        }

        static void SetActive(ParticleSystem ps, bool active)
        {
            if (ps == null) return;
            var emission = ps.emission;
            if (emission.enabled != active) emission.enabled = active;
        }

        static ParticleSystem BuildParticle(string name, Color color, float size, float life)
        {
            var go = new GameObject(name);
            go.transform.SetParent(null, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = color;
            main.startSize = size;
            main.startLifetime = life;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = 400;

            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            Material material = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended") ??
                                             Shader.Find("Particles/Standard Unlit") ??
                                             Shader.Find("Sprites/Default"));
            if (material != null && material.HasProperty("_Color")) material.SetColor("_Color", color);
            renderer.sharedMaterial = material;
            return ps;
        }

        static void ConfigureBubbles(ParticleSystem ps, float rate, float radius, float height, int burst)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.angle = 4f;
            shape.radius = radius;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.15f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.95f, 1f, 1f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.75f, 0.25f), new GradientAlphaKey(0f, 1f) });
            color.color = grad;
        }

        static void ConfigureContainerBubbles(ParticleSystem ps, float rate, float radius, float height, int burst)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.angle = 2f;
            shape.radius = radius;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.2f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.97f, 1f, 1f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.8f, 0.2f), new GradientAlphaKey(0f, 1f) });
            color.color = grad;
        }

        static void ConfigureSteam(ParticleSystem ps, float rate, float radius, float height, int burst)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.angle = 12f;
            shape.radius = radius;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(1f, 1.9f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(0.95f, 0.96f, 0.97f, 1f), 0f), new GradientColorKey(new Color(0.92f, 0.94f, 0.96f, 1f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.35f), new GradientAlphaKey(0f, 1f) });
            color.color = grad;
        }

        static void ConfigureGlow(ParticleSystem ps, float rate, float radius, float height, int burst)
        {
            if (ps == null) return;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.angle = 20f;
            shape.radius = radius;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.8f), new Keyframe(1f, 1.4f)));
            var color = ps.colorOverLifetime;
            color.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(new Color(0.35f, 0.9f, 1f, 1f), 0f), new GradientColorKey(new Color(0.2f, 0.7f, 1f, 1f), 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.35f, 0.3f), new GradientAlphaKey(0f, 1f) });
            color.color = grad;
        }

        private void OnDestroy()
        {
            ReactionVisualDirector.OnTelemetryChanged -= OnTelemetry;
            if (_bubbles != null && _bubbles.gameObject != null) Destroy(_bubbles.gameObject);
            if (_steam != null && _steam.gameObject != null) Destroy(_steam.gameObject);
            if (_glow != null && _glow.gameObject != null) Destroy(_glow.gameObject);
            if (_containerBubbles != null && _containerBubbles.gameObject != null) Destroy(_containerBubbles.gameObject);
        }
    }
}
