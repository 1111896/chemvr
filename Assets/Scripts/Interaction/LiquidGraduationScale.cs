using UnityEngine;
using TMPro;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// Lightweight graduated-cylinder scale generated from a LiquidContainer's
    /// calibrated surface range. It is visual-only and never changes volume math.
    /// </summary>
    [RequireComponent(typeof(ChemistryLab.LiquidContainer))]
    public sealed class LiquidGraduationScale : MonoBehaviour
    {
        [Range(2, 20)] public int majorMarks = 6;
        public float cylinderRadius = 0.11f;
        public float labelScale = 0.035f;
        public Color markColor = new Color(1f, 0.92f, 0.52f, 0.92f);

        private bool _generated;

        private void Awake() { }
        private void Start()
        {
            if (ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled) EnsureMarks();
        }

        public void EnsureMarks()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled) return;
            if (_generated) return;
            var container = GetComponent<ChemistryLab.LiquidContainer>();
            if (container == null) return;
            container.EnsureLiquidVisuals();
            if (!container.HasValidLiquidSurfaceCalibration)
                container.CalibrateLiquidSurface();

            Transform root = transform.Find("Graduation Scale");
            if (root == null)
            {
                root = new GameObject("Graduation Scale").transform;
                root.SetParent(transform, false);
            }
            if (root.childCount > 0) { _generated = true; return; }

            int count = Mathf.Max(2, majorMarks);
            for (int i = 0; i <= count; i++)
            {
                float normalized = (float)i / count;
                float y = Mathf.Lerp(container.minLiquidY, container.maxLiquidY, normalized);
                CreateTick(root, y, i == 0 || i == count || i % 2 == 0);
                if (i == 0 || i == count || i % 2 == 0)
                    CreateLabel(root, y, Mathf.RoundToInt(container.maxVolume * normalized) + " mL");
            }
            _generated = true;
        }

        private void CreateTick(Transform root, float y, bool major)
        {
            var tick = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tick.name = major ? "Major Tick" : "Minor Tick";
            tick.transform.SetParent(root, false);
            tick.transform.localPosition = new Vector3(cylinderRadius, y, 0f);
            tick.transform.localScale = new Vector3(major ? 0.035f : 0.02f, 0.004f, 0.002f);
            var col = tick.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            var renderer = tick.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = MakeMaterial(markColor);
        }

        private void CreateLabel(Transform root, float y, string value)
        {
            var label = new GameObject("Graduation Label", typeof(TextMeshPro));
            label.transform.SetParent(root, false);
            label.transform.localPosition = new Vector3(cylinderRadius + 0.045f, y, 0f);
            label.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            label.transform.localScale = Vector3.one * labelScale;
            var text = label.GetComponent<TextMeshPro>();
            text.text = value;
            text.font = ChemistryLab.UI.VRUIStyle.GetValidFontAsset();
            text.fontSize = 2.4f;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.color = markColor;
            text.enableWordWrapping = false;
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color };
            return material;
        }
    }
}
