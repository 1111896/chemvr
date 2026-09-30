using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 实验室生动化运行时导演：让实验室“活”起来——
    /// ① 场景补光呼吸（动态光，模拟实验室内灯光微闪/环境生机）
    /// ② 背景数据墙（桌面后方发光信息屏，滚动化学式与实时数据）
    /// ③ 酒精灯火焰（场景中 Alcohol Lamp 自动点燃并摇曳）
    /// ④ 桌面边缘青色光束粒子（数字实验室氛围，与网格地板呼应）
    /// 纯视觉层，不修改任何交互/实验逻辑；缺对象时全部安全跳过。
    /// </summary>
    public sealed class ChemVRLivelinessDirector : MonoBehaviour
    {
        private static ChemVRLivelinessDirector _instance;
        private readonly List<Light> _breathLights = new List<Light>();
        private readonly List<float> _baseIntensities = new List<float>();
        private readonly List<Color> _baseColors = new List<Color>();
        private float _reactionWarmth;

        private TextMeshPro _dataText;
        private readonly string[] _dataFacts =
        {
            "H2SO4 + H2O  ->  EXOTHERMIC  |  T +38 C",
            "NaOH  pH 13.4  |  SAFETY: GOGGLES + GLOVES",
            "CL2  YELLOW-GREEN GAS  |  FUME HOOD REQUIRED",
            "NA + H2O  ->  EXPLOSIVE  |  TWEEZERS ONLY",
            "REACTION PROGRESS 72%  |  LEARNER 2024001",
            "H2O2 + MNO2  ->  O2 BUBBLES  |  CATALYST",
            "FLAME TEST: CU -> GREEN  |  K -> VIOLET",
            "VENTILATION 95%  |  AIR QUALITY NOMINAL"
        };
        private int _factIndex;
        private float _factTimer;

        private ParticleSystem _lampFlame;
        private float _flameTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (_instance != null || FindObjectOfType<ChemVRLivelinessDirector>() != null) return;
            var host = new GameObject("ChemVR Liveliness Director");
            DontDestroyOnLoad(host);
            host.AddComponent<ChemVRLivelinessDirector>();
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void Start()
        {
            InitBreathLights();
            CreateDataWall();
            AttachLampFlame();
            CreateLightBeams();
            CreateDustMotes();
            CreateTitlePlate();
            Debug.Log("[ChemVR][生动] 生动化导演就绪：动态光 " + _breathLights.Count +
                      " 盏、数据墙 " + (_dataText != null) + "、酒精灯火焰 " + (_lampFlame != null));
        }

        private void Update()
        {
            float t = Time.unscaledTime;

            // 反应联动：反应中灯光泛暖（模拟反应放热氛围），结束后平滑恢复
            var telemetry = ReactionVisualDirector.CurrentTelemetry;
            bool reacting = telemetry != null &&
                            string.Equals(telemetry.operation, "reaction", System.StringComparison.OrdinalIgnoreCase) &&
                            telemetry.reactionProgress < 0.99f;
            _reactionWarmth = reacting
                ? Mathf.Min(1f, _reactionWarmth + Time.unscaledDeltaTime * 2f)
                : Mathf.Max(0f, _reactionWarmth - Time.unscaledDeltaTime * 0.6f);
            Color warm = new Color(1f, 0.55f, 0.28f, 1f);

            // ① 呼吸光
            for (int i = 0; i < _breathLights.Count; i++)
            {
                var light = _breathLights[i];
                if (light == null) continue;
                float phase = t * 0.85f + i * 1.9f;
                light.intensity = _baseIntensities[i] * (1f + 0.16f * Mathf.Sin(phase)) * (1f + 0.35f * _reactionWarmth);
                if (light.color != _baseColors[i])
                {
                    light.color = Color.Lerp(_baseColors[i], warm, _reactionWarmth * 0.7f);
                }
            }

            // ② 数据墙轮播
            if (_dataText != null)
            {
                _factTimer += Time.deltaTime;
                if (_factTimer > 6f)
                {
                    _factTimer = 0f;
                    _factIndex = (_factIndex + 1) % _dataFacts.Length;
                    _dataText.text = _dataFacts[_factIndex];
                }
            }

            // ③ 火焰摇曳
            if (_lampFlame != null)
            {
                _flameTimer += Time.deltaTime * 6f;
                var main = _lampFlame.main;
                main.startSize = new ParticleSystem.MinMaxCurve(
                    0.028f + 0.006f * Mathf.Sin(_flameTimer),
                    0.05f + 0.008f * Mathf.Sin(_flameTimer * 1.4f + 1f));
            }
        }

        // ---------------- ① 动态光 ----------------

        private void InitBreathLights()
        {
            foreach (var light in FindObjectsOfType<Light>(true))
            {
                if (light == null) continue;
                if (light.gameObject.name.StartsWith("ChemVR Polish", StringComparison.Ordinal) ||
                    light.gameObject.name.StartsWith("ChemVR Ceiling", StringComparison.Ordinal) ||
                    light.gameObject.name.StartsWith("ChemVR Ambient", StringComparison.Ordinal))
                {
                    _breathLights.Add(light);
                    _baseIntensities.Add(light.intensity);
                    _baseColors.Add(light.color);
                }
            }
            if (_breathLights.Count < 3)
            {
                // 兜底：把场景现有 Directional/Point 纳入一部分，保证有呼吸效果
                foreach (var light in FindObjectsOfType<Light>(true))
                {
                    if (light == null || light.type == LightType.Area) continue;
                    if (_breathLights.Contains(light)) continue;
                    if (_breathLights.Count >= 4) break;
                    _breathLights.Add(light);
                    _baseIntensities.Add(light.intensity);
                    _baseColors.Add(light.color);
                }
            }
        }

        // ---------------- ② 数据墙 ----------------

        private void CreateDataWall()
        {
            GameObject wall = GameObject.Find("ChemVR Ambient Data Wall");
            Vector3 center = Vector3.zero;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            if (table != null) center = table.transform.position;
            else center = new Vector3(0f, 0.8f, 1.45f);

            if (wall == null)
            {
                wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "ChemVR Ambient Data Wall";
                var collider = wall.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                wall.transform.position = center + new Vector3(0f, 1.1f, 1.2f);
                wall.transform.localScale = new Vector3(3.4f, 1.5f, 0.05f);
                var renderer = wall.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
                    if (shader != null)
                    {
                        var mat = new Material(shader) { name = "ChemVR Data Wall Material" };
                        mat.color = new Color(0.045f, 0.10f, 0.13f, 0.96f);
                        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.55f);
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(0.02f, 0.12f, 0.15f, 1f));
                        }
                        renderer.sharedMaterial = mat;
                    }
                }
            }

            // 发光横条
            if (GameObject.Find("ChemVR Ambient Data Glow") == null)
            {
                var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glow.name = "ChemVR Ambient Data Glow";
                var glowCollider = glow.GetComponent<Collider>();
                if (glowCollider != null) Destroy(glowCollider);
                glow.transform.position = center + new Vector3(0f, 0.68f, 1.17f);
                glow.transform.localScale = new Vector3(3.4f, 0.014f, 0.014f);
                var glowRenderer = glow.GetComponent<Renderer>();
                if (glowRenderer != null)
                {
                    Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
                    if (shader != null)
                    {
                        var mat = new Material(shader) { name = "ChemVR Ambient Data Glow Material" };
                        mat.color = new Color(0.12f, 0.8f, 0.9f, 1f);
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(0.1f, 0.9f, 1f, 1f) * 1.8f);
                        }
                        glowRenderer.sharedMaterial = mat;
                    }
                }
            }

            // 文本：新建 TMP，挂到面板前
            if (_dataText == null)
            {
                var go = new GameObject("ChemVR Ambient Data Text");
                go.transform.SetParent(wall.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.02f, -0.12f);
                go.transform.localRotation = Quaternion.identity;
                var tmp = go.AddComponent<TextMeshPro>();
                tmp.fontSize = 0.16f;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(0.7f, 0.95f, 1f, 0.92f);
                tmp.enableWordWrapping = false;
                tmp.text = _dataFacts[0];
                _dataText = tmp;
            }
        }

        // ---------------- ③ 酒精灯火焰 ----------------

        private void AttachLampFlame()
        {
            GameObject lamp = GameObject.Find("Alcohol Lamp");
            if (lamp == null)
            {
                // 兼容：名字可能是嵌套子对象
                foreach (var candidate in FindObjectsOfType<Transform>(true))
                {
                    if (candidate != null && candidate.name.IndexOf("Alcohol Lamp", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        lamp = candidate.gameObject;
                        break;
                    }
                }
            }
            if (lamp == null) return;
            if (lamp.GetComponentInChildren<ParticleSystem>() != null) return;

            var go = new GameObject("ChemVR Alcohol Flame");
            go.transform.SetParent(lamp.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.055f);
            main.startColor = new Color(1f, 0.55f, 0.12f, 0.95f);
            main.maxParticles = 60;
            main.gravityModifier = 0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(14f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 10f;
            shape.radius = 0.012f;
            shape.randomDirectionAmount = 0.18f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.6f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.25f)));

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.95f, 0.4f, 1f), 0f),
                    new GradientColorKey(new Color(1f, 0.6f, 0.15f, 1f), 0.45f),
                    new GradientColorKey(new Color(0.95f, 0.2f, 0.04f, 1f), 0.85f),
                    new GradientColorKey(new Color(0.85f, 0.12f, 0.02f, 1f), 1f)
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.4f);
            noise.frequency = 0.55f;
            noise.damping = true;

            ps.Play(true);
            _lampFlame = ps;
        }

        // ---------------- ④ 光束粒子 ----------------

        private void CreateLightBeams()
        {
            if (GameObject.Find("ChemVR Light Beams") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            var go = new GameObject("ChemVR Light Beams");
            go.transform.position = center + new Vector3(0f, 0.02f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            main.startColor = new Color(0.25f, 0.85f, 1f, 0.28f);
            main.maxParticles = 40;
            main.gravityModifier = -0.05f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(3f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.2f, 0.02f, 2.2f);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.25f, 0.85f, 1f, 1f), 0f), new GradientColorKey(new Color(0.4f, 0.95f, 1f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.32f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ps.Play(true);
        }

        // ---------------- ⑤ 光束微尘 ----------------

        private void CreateDustMotes()
        {
            if (GameObject.Find("ChemVR Dust Motes") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            var go = new GameObject("ChemVR Dust Motes");
            go.transform.position = center + new Vector3(0f, 1.0f, 0.3f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.startColor = new Color(0.85f, 0.95f, 1f, 0.16f);
            main.maxParticles = 90;
            main.gravityModifier = 0.01f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(6f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.0f, 1.1f, 2.0f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.35f);
            noise.frequency = 0.4f;
            noise.scrollSpeed = 0.5f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.9f, 0.97f, 1f, 1f), 0f), new GradientColorKey(new Color(0.7f, 0.9f, 1f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.18f, 0.4f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ps.Play(true);
        }

        // ---------------- ⑥ 场景标题铭牌 ----------------

        private void CreateTitlePlate()
        {
            if (GameObject.Find("ChemVR Title Plate") != null) return;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            Vector3 center = table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);

            var go = new GameObject("ChemVR Title Plate");
            go.transform.position = center + new Vector3(0f, 0.94f, 1.05f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.fontSize = 0.14f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.55f, 0.95f, 1f, 0.9f);
            tmp.enableWordWrapping = false;
            tmp.text = "AI+VR 高危化学实验虚拟仿真平台  |  HIGH-RISK CHEMISTRY VR LAB";
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
