using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 实验室生动化运行时导演（精简重构版）。
    /// 只保留两类真正加分的氛围，且不修改任何已统一的灯光、不生成杂乱大屏/标题：
    /// ① 房间级空气尘埃（漂浮微尘，覆盖整个实验室，增加空间层次与真实感）
    /// ② 酒精灯火焰（场景中 Alcohol Lamp 自动点燃并摇曳；无则安全跳过）
    /// 纯视觉层，不触碰交互/实验逻辑。
    /// </summary>
    public sealed class ChemVRLivelinessDirector : MonoBehaviour
    {
        private static ChemVRLivelinessDirector _instance;
        private ParticleSystem _lampFlame;
        private float _flameTimer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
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
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            CreateRoomDust();
            AttachLampFlame();
            Debug.Log("[ChemVR][生动] 精简生动化导演就绪：酒精灯火焰 " + (_lampFlame != null));
        }

        private void Update()
        {
            // 酒精灯火焰摇曳
            if (_lampFlame != null)
            {
                _flameTimer += Time.deltaTime * 6f;
                var main = _lampFlame.main;
                main.startSize = new ParticleSystem.MinMaxCurve(
                    0.028f + 0.006f * Mathf.Sin(_flameTimer),
                    0.05f + 0.008f * Mathf.Sin(_flameTimer * 1.4f + 1f));
            }
        }

        // ---------------- ① 房间级空气尘埃 ----------------

        private void CreateRoomDust()
        {
            if (GameObject.Find("ChemVR Room Dust") != null) return;

            var go = new GameObject("ChemVR Room Dust");
            // 覆盖整个房间（房间约 17.5×17.5，中心约 (-1.5, ?, 8)）
            go.transform.position = new Vector3(-1.5f, 2.1f, 8f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.007f, 0.018f);
            main.startColor = new Color(0.85f, 0.94f, 1f, 0.14f);
            main.maxParticles = 160;
            main.gravityModifier = 0.005f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(9f);

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 3.6f, 18f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.3f);
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.4f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.9f, 0.97f, 1f, 1f), 0f), new GradientColorKey(new Color(0.7f, 0.9f, 1f, 1f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.16f, 0.45f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ps.Play(true);
        }

        // ---------------- ② 酒精灯火焰 ----------------

        private void AttachLampFlame()
        {
            GameObject lamp = GameObject.Find("Alcohol Lamp");
            if (lamp == null)
            {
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

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }
    }
}
