#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// Binds Blender-authored meshes onto the existing ChemVR acid-dilution
    /// interaction objects. It never creates geometry or replaces colliders.
    /// </summary>
    public static class ChemVRBlenderAcidDilutionSetup
    {
        private const string AssetFolder = "Assets/ChemVRAssets/Laboratory/AcidDilutionBlender/";
        private const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        private const string PrefabPath = "Assets/Apparatus/AcidDilutionStation.prefab";

        private static readonly (string target, string mesh)[] SceneBindings =
        {
            ("BlenderPilotWorkbench_AcidDilution", "AcidDilutionWorkbench"),
            ("Water Beaker", "WaterBeaker"),
            ("Acid Beaker", "ReactionBeaker"),
            ("Base Beaker", "ReactionBeaker"),
            ("Graduated Cylinder", "GraduatedCylinder"),
            ("Stirring Rod", "StirringRod"),
            ("Reagent_Water", "WaterReagentBottle"),
            ("Reagent_ConcentratedSulfuricAcid", "SulfuricAcidBottle"),
            ("Reagent_SodiumHydroxide", "SodiumHydroxideBottle")
        };

        private static readonly (string target, string mesh)[] PrefabBindings =
        {
            ("AcidBench", "AcidDilutionWorkSurface"),
            ("WaterBeaker", "WaterBeaker"),
            ("AcidBottle", "SulfuricAcidBottle"),
            ("BaseBottle", "SodiumHydroxideBottle"),
            ("DiluteAcidBeaker", "ReactionBeaker"),
            ("StirringRod", "StirringRod")
        };

        [MenuItem("ChemVR/Blender/Bind Acid Dilution Models")]
        public static void BindAll()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Blender Acid Dilution", "Stop Play mode before binding the imported models.", "OK");
                return;
            }

            var modelMeshes = LoadMeshes();
            BindMainScene(modelMeshes);
            BindBackupPrefab(modelMeshes);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ChemVR][Blender] Acid-dilution Blender models are bound. Existing interaction components and colliders were retained.");
        }

        [MenuItem("ChemVR/Blender/Validate Acid Dilution Models")]
        public static void ValidateBindings()
        {
            var meshes = LoadMeshes();
            var failures = new List<string>();
            foreach (var binding in SceneBindings.Concat(PrefabBindings))
                if (!meshes.ContainsKey(binding.mesh)) failures.Add("Missing FBX mesh: " + binding.mesh);

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var binding in SceneBindings)
                {
                    GameObject target = scene.GetRootGameObjects()
                        .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                        .Select(transform => transform.gameObject)
                        .FirstOrDefault(gameObject => gameObject.name == binding.target);
                    ValidateTarget(target, binding, "Scene", true, failures);
                }
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }

            GameObject prefab = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                foreach (var binding in PrefabBindings)
                {
                    Transform target = prefab.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(transform => transform.name == binding.target);
                    ValidateTarget(target != null ? target.gameObject : null, binding, "Prefab", false, failures);
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefab);
            }

            if (failures.Count == 0)
                Debug.Log("[ChemVR][Blender] Validation passed: dedicated FBX meshes, scene/prefab bindings, colliders, grab interactables, and liquid visual references are intact.");
            else
                Debug.LogError("[ChemVR][Blender] Validation failed:\n" + string.Join("\n", failures));
        }

        [MenuItem("ChemVR/Blender/Write Acid Dilution Model Diagnostics")]
        public static void WriteModelDiagnostics()
        {
            var lines = new List<string>();
            foreach (var binding in SceneBindings.Concat(PrefabBindings).GroupBy(item => item.mesh).Select(group => group.First()))
            {
                string path = AssetFolder + binding.mesh + ".fbx";
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) { lines.Add(binding.mesh + " | missing model"); continue; }
                foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
                    if (filter.sharedMesh != null)
                        lines.Add($"{binding.mesh} | local={filter.transform.localPosition:F3} rotation={filter.transform.localEulerAngles:F2} scale={filter.transform.localScale:F3} boundsCenter={filter.sharedMesh.bounds.center:F3} boundsSize={filter.sharedMesh.bounds.size:F3} vertices={filter.sharedMesh.vertexCount}");
            }
            System.IO.File.WriteAllLines("Logs/ChemVR-Blender-ModelDiagnostics.txt", lines);
            Debug.Log("[ChemVR][Blender] Model diagnostics written: Logs/ChemVR-Blender-ModelDiagnostics.txt");
        }

        [MenuItem("ChemVR/Blender/Write Reaction Clip Diagnostics")]
        public static void WriteReactionClipDiagnostics()
        {
            string[] names = { "AcidIntoWater", "WaterIntoAcidSplash", "NeutralizationBlend" };
            var lines = new List<string>();
            foreach (string name in names)
            {
                string path = "Assets/Resources/ChemVR/VFX/Blender/" + name + ".fbx";
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().ToArray();
                lines.Add(name + " | root=" + (model != null ? model.name : "missing") + " | clips=" + clips.Length);
                foreach (AnimationClip clip in clips)
                {
                    string[] paths = AnimationUtility.GetCurveBindings(clip)
                        .Select(binding => binding.path)
                        .Distinct()
                        .ToArray();
                    lines.Add("  " + clip.name + " | legacy=" + clip.legacy + " | length=" + clip.length.ToString("F2") +
                        " | curvePaths=" + string.Join(",", paths));
                }
            }
            System.IO.File.WriteAllLines("Logs/ChemVR-Blender-ClipDiagnostics.txt", lines);
            Debug.Log("[ChemVR][Blender] Reaction clip diagnostics written: Logs/ChemVR-Blender-ClipDiagnostics.txt");
        }

        private static void ValidateTarget(GameObject target, (string target, string mesh) binding,
            string context, bool requireLiquidReferences, List<string> failures)
        {
            string label = context + "/" + binding.target;
            if (target == null)
            {
                failures.Add(label + ": object not found");
                return;
            }

            MeshFilter filter = target.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null ||
                !string.Equals(filter.sharedMesh.name, binding.mesh, StringComparison.OrdinalIgnoreCase))
                failures.Add(label + ": mesh is not bound to " + binding.mesh);

            if (binding.mesh == "AcidDilutionWorkbench" || binding.mesh == "AcidDilutionWorkSurface")
                return;

            if (target.GetComponentsInChildren<Collider>(true).Length == 0)
                failures.Add(label + ": collider missing");

            bool hasGrab = target.GetComponentsInChildren<Component>(true)
                .Any(component => component != null && component.GetType().Name == "XRGrabInteractable");
            if (!hasGrab)
                failures.Add(label + ": XR grab component missing");

            LiquidContainer liquid = target.GetComponent<LiquidContainer>();
            if (liquid != null)
            {
                bool hasEitherReference = liquid.liquidRenderer != null || liquid.liquidMeshTransform != null;
                bool hasBothReferences = liquid.liquidRenderer != null && liquid.liquidMeshTransform != null;
                if ((requireLiquidReferences && !hasBothReferences) ||
                    (hasEitherReference && (!hasBothReferences || liquid.liquidRenderer.gameObject == target)))
                    failures.Add(label + ": serialized liquid renderer/mesh references are missing or point at the vessel shell");
            }
        }

        private sealed class ImportedModel
        {
            public Mesh mesh;
            public Material[] materials;
        }

        private static Dictionary<string, ImportedModel> LoadMeshes()
        {
            var bindings = SceneBindings.Concat(PrefabBindings)
                .GroupBy(binding => binding.mesh, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First());
            var imported = new Dictionary<string, ImportedModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var binding in bindings)
            {
                string path = AssetFolder + binding.mesh + ".fbx";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null)
                {
                    Debug.LogError("[ChemVR][Blender] FBX model failed to import: " + path);
                    continue;
                }

                MeshFilter filter = model.GetComponentsInChildren<MeshFilter>(true)
                    .FirstOrDefault(candidate => candidate.sharedMesh != null &&
                        string.Equals(candidate.sharedMesh.name, binding.mesh, StringComparison.OrdinalIgnoreCase));
                if (filter == null)
                {
                    Debug.LogError("[ChemVR][Blender] Named mesh is missing from its dedicated FBX: " + binding.mesh);
                    continue;
                }

                MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                imported[binding.mesh] = new ImportedModel
                {
                    mesh = filter.sharedMesh,
                    materials = renderer != null ? renderer.sharedMaterials : Array.Empty<Material>()
                };
            }
            return imported;
        }

        private static void BindMainScene(Dictionary<string, ImportedModel> meshes)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

            foreach (var binding in SceneBindings)
                BindInScene(scene, binding.target, binding.mesh, meshes);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            if (opened)
                EditorSceneManager.CloseScene(scene, true);
        }

        private static void BindInScene(Scene scene, string objectName, string meshName, Dictionary<string, ImportedModel> meshes)
        {
            if (!meshes.TryGetValue(meshName, out ImportedModel model))
            {
                Debug.LogError("[ChemVR][Blender] FBX mesh not found: " + meshName);
                return;
            }

            GameObject target = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Select(transform => transform.gameObject)
                .FirstOrDefault(gameObject => gameObject.name == objectName);
            if (target == null)
            {
                Debug.LogWarning("[ChemVR][Blender] Scene object not found; skipped: " + objectName);
                return;
            }

            BindMesh(target, model);
        }

        private static void BindBackupPrefab(Dictionary<string, ImportedModel> meshes)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                foreach (var binding in PrefabBindings)
                {
                    if (!meshes.TryGetValue(binding.mesh, out ImportedModel model))
                    {
                        Debug.LogError("[ChemVR][Blender] FBX mesh not found: " + binding.mesh);
                        continue;
                    }

                    Transform targetTransform = root.GetComponentsInChildren<Transform>(true)
                        .FirstOrDefault(transform => transform.name == binding.target);
                    if (targetTransform == null)
                    {
                        Debug.LogWarning("[ChemVR][Blender] Prefab object not found; skipped: " + binding.target);
                        continue;
                    }

                    BindMesh(targetTransform.gameObject, model);
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void BindMesh(GameObject target, ImportedModel model)
        {
            Mesh mesh = model.mesh;
            MeshFilter filter = target.GetComponent<MeshFilter>();
            if (filter == null)
            {
                Debug.LogWarning("[ChemVR][Blender] No MeshFilter on " + target.name + "; existing object was left untouched.");
                return;
            }

            Undo.RecordObject(filter, "Bind Blender labware mesh");
            if (mesh.name == "AcidDilutionWorkSurface")
            {
                // The legacy work surface stored its dimensions in Transform scale;
                // the Blender mesh already carries its authored metre dimensions.
                Undo.RecordObject(target.transform, "Normalize Blender work surface scale");
                target.transform.localScale = Vector3.one;
            }

            filter.sharedMesh = mesh;
            MeshRenderer renderer = target.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                Undo.RecordObject(renderer, "Bind Blender labware materials");
                renderer.sharedMaterials = model.materials;
            }
            EditorUtility.SetDirty(filter);
            if (renderer != null) EditorUtility.SetDirty(renderer);
        }

    }
}
#endif
