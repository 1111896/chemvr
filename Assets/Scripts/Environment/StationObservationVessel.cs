using ChemistryLab.Interaction;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChemistryLab.Stations
{
    /// <summary>Connects the display glassware selected for observing the authored lab reactions.</summary>
    public sealed class StationObservationVessel : MonoBehaviour
    {
        public LiquidContainer Container { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain") return;
            Bind("exp_precipitation", "beaker", false, LiquidType.None);
            Bind("exp_neutralization", "erlenmeyer", true, LiquidType.SodiumHydroxide);
            Bind("exp_gas_generation", "erlenmeyer", true, LiquidType.None);
            Bind("exp_catalyst_decomposition", "erlenmeyer", true, LiquidType.HydrogenPeroxide);
        }

        private static void Bind(string experiment, string glassName, bool tapered, LiquidType initialType)
        {
            var station = ChemVRStationRef.FindStation(experiment);
            Transform rack = station != null ? station.transform.Find("Glassware") : null;
            if (rack == null) return;
            foreach (Transform glass in rack)
            {
                if (glass.name.IndexOf(glassName, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (glass.GetComponent<StationObservationVessel>() != null) return;
                var glassRenderers = glass.GetComponentsInChildren<MeshRenderer>(true);
                if (glassRenderers.Length == 0) return;
                Bounds b = glassRenderers[0].bounds;
                foreach (MeshRenderer renderer in glassRenderers) b.Encapsulate(renderer.bounds);
                if (b.size.y < 0.045f || Mathf.Min(b.size.x, b.size.z) < 0.025f) return;
                var shader = Shader.Find("ChemVR/Liquid");
                if (shader == null) return;

                if (experiment == "exp_gas_generation")
                {
                    // The original prop intersects the divider; the front center
                    // is behind the nameplate, so use the adjacent clear bay.
                    Vector3 shift = station.transform.TransformDirection(new Vector3(0.11f, 0.032f, 0.31f));
                    glass.position += shift;
                    b.center += shift;
                }

                var fill = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                fill.name = "Reaction Observation Liquid";
                fill.layer = glass.gameObject.layer;
                fill.transform.SetParent(glass, false);
                fill.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.055f, b.center.z);
                fill.transform.rotation = Quaternion.identity;
                Vector3 scale = glass.lossyScale;
                float height = b.size.y * (tapered ? 0.38f : 0.65f);
                float width = Mathf.Min(b.size.x, b.size.z) * (tapered ? 0.76f : 0.84f);
                fill.transform.localScale = new Vector3(width / Mathf.Max(0.001f, Mathf.Abs(scale.x)),
                    height * 0.5f / Mathf.Max(0.001f, Mathf.Abs(scale.y)), width / Mathf.Max(0.001f, Mathf.Abs(scale.z)));
                var collider = fill.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                var rendererFill = fill.GetComponent<MeshRenderer>();
                var material = new Material(shader) { name = "ChemVR Observation Liquid (Runtime)" };
                rendererFill.sharedMaterial = material;
                var marker = glass.gameObject.AddComponent<StationObservationVessel>();
                marker._material = material;
                var container = glass.GetComponent<LiquidContainer>() ?? glass.gameObject.AddComponent<LiquidContainer>();
                marker.Container = container;
                container.liquidRenderer = rendererFill;
                container.liquidMeshTransform = fill.transform;
                container.minLiquidY = 0f;
                container.maxLiquidY = height * 0.5f / Mathf.Max(0.001f, Mathf.Abs(scale.y));
                container.type = initialType;
                container.volume = initialType == LiquidType.None ? 0f : container.maxVolume * 0.32f;
                container.liquidColor = initialType == LiquidType.None ? Color.clear : new Color(0.87f, 0.94f, 1f, 0.25f);
                container.EnsureLiquidVisuals();
                container.UpdateVisuals();
                if (glass.GetComponent<PourReceiver>() == null)
                    glass.gameObject.AddComponent<PourReceiver>();
                Debug.Log($"[ChemVR][Station] Bound observation vessel {glass.name} ({experiment}) at {b.center:F3}.");
                return;
            }
        }

        private Material _material;
        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
