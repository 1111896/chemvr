using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChemistryLab.Environment
{
    /// <summary>
    /// Shared visual pass for the eight authored experiment stations.
    /// This deliberately stays presentation-only: no colliders, interaction
    /// components, experiment state, or station visibility are changed.
    /// </summary>
    public sealed class ChemVREightExperimentPolish : MonoBehaviour
    {
        private struct Theme
        {
            public string id;
            public string[] names;
            public Color accent;

            public Theme(string experimentId, Color color, params string[] stationNames)
            {
                id = experimentId;
                accent = color;
                names = stationNames;
            }
        }

        private static readonly Theme[] Themes =
        {
            new Theme("exp_acid_dilution", new Color(1.00f, 0.44f, 0.18f), "Station_AcidDilution"),
            new Theme("exp_neutralization", new Color(0.90f, 0.30f, 0.72f), "Station_Neutralization"),
            new Theme("exp_precipitation", new Color(0.16f, 0.76f, 0.96f), "Station_Precipitation"),
            new Theme("exp_gas_generation", new Color(0.22f, 0.58f, 0.96f), "Station_CarbonDioxide"),
            new Theme("exp_catalyst_decomposition", new Color(0.58f, 0.86f, 0.28f), "Station_Catalyst"),
            new Theme("exp_chlorine_preparation", new Color(0.70f, 0.90f, 0.24f), "Station_Chlorine", "ChlorineStation"),
            new Theme("exp_sodium_water", new Color(1.00f, 0.52f, 0.14f), "Station_SodiumWater", "SodiumStation"),
            new Theme("exp_flame_test", new Color(0.72f, 0.38f, 1.00f), "Station_FlameTest")
        };

        private readonly List<Light> _stationLights = new List<Light>();
        private float _pulse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindObjectOfType<ChemVREightExperimentPolish>() != null) return;
            new GameObject("ChemVR Eight Experiment Polish").AddComponent<ChemVREightExperimentPolish>();
        }

        private void Start()
        {
            ApplyEnvironmentGrade();
            ApplyStationThemes();
            ApplyEquipmentMaterials();
            ApplyWorldSpacePanelScale();
        }

        private void Update()
        {
            _pulse += Time.unscaledDeltaTime * 1.35f;
            float breathing = 0.92f + Mathf.Sin(_pulse) * 0.08f;
            for (int i = 0; i < _stationLights.Count; i++)
            {
                Light light = _stationLights[i];
                if (light != null) light.intensity = light.intensity * 0.995f + breathing * 0.012f;
            }
        }

        private static void ApplyEnvironmentGrade()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.38f, 0.42f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.54f, 0.56f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.15f, 0.17f, 1f);
            RenderSettings.ambientIntensity = 1.05f;
            RenderSettings.reflectionIntensity = 0.82f;
            RenderSettings.fog = false;

            Camera camera = Camera.main;
            if (camera != null)
            {
                camera.backgroundColor = new Color(0.12f, 0.16f, 0.18f, 1f);
                camera.fieldOfView = Mathf.Clamp(camera.fieldOfView, 48f, 58f);
            }

            foreach (Light light in FindObjectsOfType<Light>(true))
            {
                if (light == null) continue;
                if (light.type == LightType.Directional)
                {
                    light.color = new Color(0.86f, 0.93f, 0.94f, 1f);
                    light.intensity = Mathf.Clamp(light.intensity, 0.72f, 1.25f);
                    light.shadows = LightShadows.Soft;
                }
                else if (light.type == LightType.Area)
                {
                    light.intensity = Mathf.Clamp(light.intensity, 0.65f, 1.8f);
                }
            }
        }

        private void ApplyStationThemes()
        {
            for (int i = 0; i < Themes.Length; i++)
            {
                Theme theme = Themes[i];
                Transform station = FindByNames(theme.names);
                if (station == null) continue;

                TintStationRenderers(station, theme.accent);
                CreateStationLight(station, theme.accent, i);
            }
        }

        private static Transform FindByNames(string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                GameObject found = GameObject.Find(names[i]);
                if (found != null) return found.transform;
            }
            return null;
        }

        private void CreateStationLight(Transform station, Color color, int index)
        {
            string name = "ChemVR Station Key Light " + index;
            if (GameObject.Find(name) != null) return;

            Bounds bounds = CalculateBounds(station);
            GameObject lightObject = new GameObject(name);
            lightObject.transform.position = bounds.center + new Vector3(0f, Mathf.Max(0.9f, bounds.extents.y + 0.55f), -0.35f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = Color.Lerp(color, Color.white, 0.28f);
            light.intensity = 0.78f;
            light.range = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) * 2.3f, 1.8f, 3.5f);
            light.shadows = LightShadows.None;
            _stationLights.Add(light);
        }

        private static Bounds CalculateBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(root.position, new Vector3(1.6f, 1f, 1.2f));

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void TintStationRenderers(Transform station, Color accent)
        {
            foreach (Renderer renderer in station.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                string name = renderer.gameObject.name ?? string.Empty;
                if (name.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("Label", StringComparison.OrdinalIgnoreCase) < 0) continue;

                Material material = renderer.material;
                if (material.HasProperty("_Color"))
                {
                    Color baseColor = material.color;
                    material.color = Color.Lerp(baseColor, accent, 0.55f);
                }
                if (material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", accent * 0.75f);
                }
            }
        }

        private static void ApplyEquipmentMaterials()
        {
            foreach (Renderer renderer in FindObjectsOfType<Renderer>(true))
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                string name = renderer.gameObject.name.ToLowerInvariant();
                if (name.IndexOf("chemvr glassware", StringComparison.Ordinal) >= 0 ||
                    name.Contains("beaker") || name.Contains("flask") || name.Contains("burette") ||
                    name.Contains("cylinder") || name.Contains("test tube"))
                {
                    Material material = renderer.material;
                    if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.72f);
                    if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.08f);
                }
                else if (name.Contains("table") || name.Contains("bench") || name.Contains("desk"))
                {
                    Material material = renderer.material;
                    if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.48f);
                    if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.12f);
                }
            }
        }

        private static void ApplyWorldSpacePanelScale()
        {
            GameObject ui = GameObject.Find("VR_LabUI");
            if (ui == null) return;

            RectTransform rect = ui.GetComponent<RectTransform>();
            if (rect == null) return;
            // The authored canvas is intentionally broad for editor setup.
            // A smaller physical footprint keeps the eight stations visible.
            rect.localScale = Vector3.one * 0.00135f;
        }
    }
}
