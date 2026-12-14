using System;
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
            new Theme("exp_acid_dilution", new Color(0.78f, 0.49f, 0.21f), "Station_AcidDilution"),
            new Theme("exp_neutralization", new Color(0.20f, 0.49f, 0.47f), "Station_Neutralization"),
            new Theme("exp_precipitation", new Color(0.31f, 0.52f, 0.57f), "Station_Precipitation"),
            new Theme("exp_gas_generation", new Color(0.20f, 0.49f, 0.47f), "Station_CarbonDioxide"),
            new Theme("exp_catalyst_decomposition", new Color(0.44f, 0.55f, 0.43f), "Station_Catalyst"),
            new Theme("exp_chlorine_preparation", new Color(0.78f, 0.49f, 0.21f), "Station_Chlorine", "ChlorineStation"),
            new Theme("exp_sodium_water", new Color(0.78f, 0.49f, 0.21f), "Station_SodiumWater", "SodiumStation"),
            new Theme("exp_flame_test", new Color(0.78f, 0.49f, 0.21f), "Station_FlameTest")
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindObjectOfType<ChemVREightExperimentPolish>() != null) return;
            new GameObject("ChemVR Eight Experiment Polish").AddComponent<ChemVREightExperimentPolish>();
        }

        private void Start()
        {
            ApplyEnvironmentGrade();
            ApplyBackdropGrade();
            ApplyStationThemes();
            ApplyEquipmentMaterials();
            ApplyWorldSpacePanelScale();
        }

        private static void ApplyEnvironmentGrade()
        {
            if (ChemistryLab.Core.ChemVRVisualQualityDirector.IsVisualAuthorityActive)
                return;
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

        private static void ApplyBackdropGrade()
        {
            GameObject backdrop = GameObject.Find("ChemVR Backdrop");
            if (backdrop == null) return;

            if (IsCaptureMode())
                backdrop.SetActive(true);

            Renderer renderer = backdrop.GetComponent<Renderer>();
            if (renderer == null) return;

            Material material = renderer.material;
            if (material == null) return;
            // The authored backdrop texture is extremely dark in the
            // standalone player and reads as an empty black wall. Replace it
            // with a clean panel so the station props carry the focus.
            if (material.HasProperty("_MainTex"))
                material.mainTexture = null;
            if (material.HasProperty("_Color"))
                material.color = new Color(0.16f, 0.34f, 0.38f, 1f);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", 0.18f);
            if (material.HasProperty("_Glossiness"))
                material.SetFloat("_Glossiness", 0.62f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", new Color(0.018f, 0.07f, 0.08f, 1f));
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
            }
        }

        private static bool IsCaptureMode()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-chemvr-capture", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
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

        private static void TintStationRenderers(Transform station, Color accent)
        {
            foreach (Renderer renderer in station.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                string name = renderer.gameObject.name ?? string.Empty;
                if (string.Equals(name, "StationRing", StringComparison.OrdinalIgnoreCase))
                {
                    // This authored marker is a flattened sphere, not a ring;
                    // tinting it turns the work surface into a large neon disc.
                    renderer.enabled = false;
                    continue;
                }
                if (name.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("Glow", StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("Label", StringComparison.OrdinalIgnoreCase) < 0) continue;

                Material material = renderer.material;
                if (material.HasProperty("_Color"))
                {
                    Color baseColor = material.color;
                    material.color = Color.Lerp(baseColor, accent, 0.25f);
                }
                if (material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", accent * 0.12f);
                }
            }
        }

        private static void ApplyEquipmentMaterials()
        {
            var properties = new MaterialPropertyBlock();
            foreach (Renderer renderer in FindObjectsOfType<Renderer>(true))
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                string name = renderer.gameObject.name.ToLowerInvariant();
                bool isGlassware = name.IndexOf("chemvr glassware", StringComparison.Ordinal) >= 0 ||
                    name.Contains("beaker") || name.Contains("flask") || name.Contains("burette") ||
                    name.Contains("cylinder") || name.Contains("test tube");
                bool isBench = name.Contains("table") || name.Contains("bench") || name.Contains("desk");
                if (!isGlassware && !isBench) continue;

                renderer.GetPropertyBlock(properties);
                if (isGlassware)
                {
                    properties.SetFloat("_Glossiness", 0.72f);
                    properties.SetFloat("_Metallic", 0.08f);
                }
                else
                {
                    properties.SetFloat("_Glossiness", 0.35f);
                    properties.SetFloat("_Metallic", 0.06f);
                }
                renderer.SetPropertyBlock(properties);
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
