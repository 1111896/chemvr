using System;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// Loads the downloaded CC0 Poly Haven Chemistry Set as a visual display
    /// behind the interactive focus area. The imported set is presentation-only
    /// so its decorative colliders never compete with the live VR equipment.
    /// </summary>
    public sealed class ChemistrySetDisplay : MonoBehaviour
    {
        private const string ResourcePath = "ChemVRAssets/ChemistrySet/chemistry_set_1k";
        private GameObject _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (FindObjectOfType<ChemistrySetDisplay>() != null) return;
            var host = new GameObject("ChemVR Real Chemistry Set Display");
            host.AddComponent<ChemistrySetDisplay>();
        }

        private void Start()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            LoadDisplay();
        }

        private void LoadDisplay()
        {
            GameObject prefab = Resources.Load<GameObject>(ResourcePath);
            if (prefab == null)
            {
                Debug.LogWarning("[ChemistrySetDisplay] Chemistry Set FBX was not imported at Resources/" + ResourcePath);
                return;
            }

            _instance = Instantiate(prefab);
            _instance.name = "Real Chemistry Set · Poly Haven CC0";
            _instance.transform.SetParent(transform, false);

            Transform table = FindTable();
            Vector3 tablePosition = table != null ? table.position : new Vector3(0f, 0.4f, 1.45f);
            // Put the real set in the hero composition behind the live reaction
            // vessels instead of leaving it as a tiny background prop.
            _instance.transform.position = tablePosition + new Vector3(0.18f, 0.82f, 0.18f);
            _instance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            ApplyScaleToFootprint(0.92f, 0.78f);
            ApplyImportedMaterials();
            StripDecorativePhysics();
            ReplaceLiveContainerVisuals();
        }

        private Transform FindTable()
        {
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            return table != null ? table.transform : null;
        }

        private void ApplyScaleToFootprint(float targetWidth, float targetHeight)
        {
            Renderer[] renderers = _instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            float width = Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.z));
            float height = Mathf.Max(0.01f, bounds.size.y);
            float scale = Mathf.Min(targetWidth / width, targetHeight / height);
            _instance.transform.localScale = Vector3.one * scale;
            _instance.transform.position += Vector3.up * (height * scale * 0.5f);
        }

        private void ApplyImportedMaterials()
        {
            Texture2D diffuse = Resources.Load<Texture2D>("ChemVRAssets/ChemistrySet/Textures/chemistry_set_diff_1k");
            Texture2D normal = Resources.Load<Texture2D>("ChemVRAssets/ChemistrySet/Textures/chemistry_set_nor_gl_1k");
            if (diffuse == null) return;

            foreach (Renderer renderer in _instance.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                Material[] materials = renderer.materials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material == null) continue;
                    if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", diffuse);
                    if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", diffuse);
                    if (normal != null && material.HasProperty("_BumpMap"))
                    {
                        material.EnableKeyword("_NORMALMAP");
                        material.SetTexture("_BumpMap", normal);
                    }
                }
                renderer.materials = materials;
            }
        }

        private void StripDecorativePhysics()
        {
            foreach (Collider collider in _instance.GetComponentsInChildren<Collider>(true))
            {
                if (collider != null) Destroy(collider);
            }
            foreach (Rigidbody body in _instance.GetComponentsInChildren<Rigidbody>(true))
            {
                if (body != null) Destroy(body);
            }
            foreach (XRGrabInteractable grab in _instance.GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (grab != null) Destroy(grab);
            }
        }

        private void ReplaceLiveContainerVisuals()
        {
            Transform template = FindDeep(_instance.transform, "chemistry_set_beaker_med");
            if (template == null) template = FindDeep(_instance.transform, "chemistry_set_beaker_small");
            if (template == null) return;

            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer container = containers[i];
                if (container == null || !IsLiveContainer(container)) continue;
                GameObject glass = Instantiate(template.gameObject, container.transform);
                glass.name = "Real Glassware " + container.name;
                glass.transform.localPosition = Vector3.zero;
                glass.transform.localRotation = Quaternion.identity;
                glass.transform.localScale = Vector3.one;
                StripPhysicsFrom(glass);

                Renderer[] rootRenderers = container.GetComponents<Renderer>();
                for (int r = 0; r < rootRenderers.Length; r++)
                    if (rootRenderers[r] != null) rootRenderers[r].enabled = false;

                // Keep the real liquid visible inside the imported glassware,
                // but reduce the saturated primitive fill that previously
                // dominated the camera composition.
                if (container.liquidRenderer != null)
                {
                    Material liquidMaterial = container.liquidRenderer.material;
                    if (liquidMaterial != null)
                    {
                        Color muted = Color.Lerp(container.liquidColor, new Color(0.72f, 0.80f, 0.80f, 1f), 0.52f);
                        muted.a = Mathf.Min(muted.a, 0.52f);
                        liquidMaterial.color = muted;
                    }
                }
                if (container.liquidMeshTransform != null)
                    container.liquidMeshTransform.localScale *= 0.68f;

                Bounds bounds = GetBounds(glass);
                Bounds target = GetBounds(container.gameObject);
                float targetWidth = Mathf.Max(0.08f, Mathf.Max(target.size.x, target.size.z));
                float targetHeight = Mathf.Max(0.14f, target.size.y * 1.35f);
                float sourceWidth = Mathf.Max(0.01f, Mathf.Max(bounds.size.x, bounds.size.z));
                float sourceHeight = Mathf.Max(0.01f, bounds.size.y);
                float scale = Mathf.Min(targetWidth / sourceWidth, targetHeight / sourceHeight);
                glass.transform.localScale = Vector3.one * scale;
                glass.transform.localPosition = Vector3.up * (targetHeight * 0.08f);
            }
        }

        private static bool IsLiveContainer(LiquidContainer container)
        {
            string name = container.name ?? string.Empty;
            return name == "Water Beaker" || name == "Acid Beaker" || name == "Base Beaker" ||
                name.StartsWith("Focus Reagent", StringComparison.Ordinal);
        }

        private static Transform FindDeep(Transform root, string name)
        {
            if (root == null) return null;
            if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase)) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeep(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        private static Bounds GetBounds(GameObject go)
        {
            Renderer[] renderers = go != null ? go.GetComponentsInChildren<Renderer>(true) : null;
            if (renderers == null || renderers.Length == 0)
                return new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.one * 0.2f);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void StripPhysicsFrom(GameObject go)
        {
            foreach (Collider collider in go.GetComponentsInChildren<Collider>(true))
                if (collider != null) Destroy(collider);
            foreach (Rigidbody body in go.GetComponentsInChildren<Rigidbody>(true))
                if (body != null) Destroy(body);
            foreach (XRGrabInteractable grab in go.GetComponentsInChildren<XRGrabInteractable>(true))
                if (grab != null) Destroy(grab);
        }

        private void OnDestroy()
        {
            if (_instance != null) Destroy(_instance);
        }
    }
}
