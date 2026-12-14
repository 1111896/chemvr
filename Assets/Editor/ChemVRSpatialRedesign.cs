#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChemistryLab.Stations;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChemistryLab.EditorTools
{
    public static class ChemVRSpatialRedesign
    {
        private const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        private const string GeneratedRootName = "ChemVR Spatial Redesign";
        private const string AssetRoot = "Assets/ChemVRAssets/Laboratory/SpatialRedesign";
        private const string MaterialRoot = AssetRoot + "/Materials";
        private const string MeshRoot = AssetRoot + "/Meshes";
        private static readonly Color Teal = new Color(0.16f, 0.40f, 0.39f);
        private static readonly Color Amber = new Color(0.78f, 0.49f, 0.21f);

        private sealed class StationSpec
        {
            public string objectName;
            public string code;
            public string title;
            public bool caution;
            public Vector2 fallback;

            public StationSpec(string name, string id, string label, bool warning, float x, float z)
            {
                objectName = name;
                code = id;
                title = label;
                caution = warning;
                fallback = new Vector2(x, z);
            }
        }

        private static readonly StationSpec[] Stations =
        {
            new StationSpec("Station_AcidDilution", "01", "ACID DILUTION", true, -4.6f, 4.1f),
            new StationSpec("Station_Chlorine", "02", "CHLORINE", true, -2.0f, 4.1f),
            new StationSpec("Station_SodiumWater", "03", "SODIUM + WATER", true, 0.6f, 4.1f),
            new StationSpec("Station_Neutralization", "04", "NEUTRALIZATION", false, 3.2f, 4.1f),
            new StationSpec("Station_Precipitation", "05", "PRECIPITATION", false, -4.6f, 7.1f),
            new StationSpec("Station_CarbonDioxide", "06", "GAS GENERATION", false, -2.0f, 7.1f),
            new StationSpec("Station_Catalyst", "07", "CATALYSIS", false, 0.6f, 7.1f),
            new StationSpec("Station_FlameTest", "08", "FLAME TEST", true, 3.2f, 7.1f)
        };

        [MenuItem("ChemVR/Lab Remodel/Build Spatial Redesign", priority = 5)]
        private static void BuildFromMenu()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Lab Remodel", "Stop Play mode before rebuilding the lab.", "OK");
                return;
            }

            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            BuildCurrentScene();
        }

        public static void BuildMainSceneFromCommandLine()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildCurrentScene();
        }

        private static void BuildCurrentScene()
        {
            EnsureFolders();
            GameObject previous = GameObject.Find(GeneratedRootName);
            if (previous != null) Undo.DestroyObjectImmediate(previous);

            Material floor = CreateTexturedMaterial(
                "ChemVR Porcelain Safety Tile",
                "Assets/3D Laboratory Environment with Appratus/Materials/Laboratory03_Floor_BaseMap.mat",
                new Color(0.88f, 0.91f, 0.88f), 0.03f, 0.18f);
            Material casework = CreateTexturedMaterial(
                "ChemVR Pale Ash Casework",
                "Assets/3D Laboratory Environment with Appratus/Materials/Laboratory03_Wood_BaseMap.mat",
                new Color(0.82f, 0.87f, 0.82f), 0.07f, 0.24f);
            Material bench = CreateMaterial("ChemVR Satin Ceramic", new Color(0.83f, 0.88f, 0.86f), 0.04f, 0.3f);
            Material graphite = CreateMaterial("ChemVR Architectural Graphite", new Color(0.17f, 0.23f, 0.23f), 0.48f, 0.37f);
            Material metal = CreateMaterial("ChemVR Brushed Stainless", new Color(0.55f, 0.63f, 0.62f), 0.72f, 0.42f);
            Material teal = CreateMaterial("ChemVR Mineral Teal", Teal, 0.12f, 0.3f);
            Material amber = CreateMaterial("ChemVR Safety Ochre", Amber, 0.08f, 0.32f);
            Material diffuser = CreateMaterial("ChemVR Softbox Diffuser", new Color(0.83f, 0.91f, 0.88f), 0f, 0.28f);
            if (diffuser.HasProperty("_EmissionColor"))
            {
                diffuser.EnableKeyword("_EMISSION");
                diffuser.SetColor("_EmissionColor", new Color(0.34f, 0.52f, 0.47f));
                EditorUtility.SetDirty(diffuser);
            }

            ApplySurfaceMaterials(floor, casework, bench);
            GameObject authoredBackdrop = GameObject.Find("ChemVR Backdrop");
            Renderer backdropRenderer = authoredBackdrop != null ? authoredBackdrop.GetComponent<Renderer>() : null;
            if (backdropRenderer != null) backdropRenderer.sharedMaterial = teal;
            GameObject root = new GameObject(GeneratedRootName);
            Undo.RegisterCreatedObjectUndo(root, "Build ChemVR Spatial Redesign");

            var batches = new Dictionary<Material, BoxMeshBuilder>();
            foreach (Material material in new[] { graphite, metal, teal, amber, diffuser })
                batches.Add(material, new BoxMeshBuilder());

            BuildRoomDetails(batches[graphite], batches[metal], batches[teal], batches[amber], batches[diffuser]);
            BuildStationDetails(batches, root.transform);
            SaveBatches(root.transform, batches);
            BuildSignage(root.transform, batches, teal, amber);
            GameObjectUtility.SetStaticEditorFlags(root,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic |
                StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.ContributeGI);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Debug.Log("[ChemVR][SpatialRedesign] Modern teaching-lab shell, eight station details, and finish materials saved.");
        }

        private static void ApplySurfaceMaterials(Material floor, Material casework, Material bench)
        {
            int floors = 0, stations = 0, cabinets = 0, rings = 0;
            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !renderer.gameObject.scene.IsValid()) continue;

                string objectName = renderer.gameObject.name;
                if (objectName.IndexOf("StationRing", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    renderer.enabled = false;
                    rings++;
                }

                Bounds bounds = renderer.bounds;
                if (objectName.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    !objectName.Equals("Runtime Interactive Lab Floor", StringComparison.OrdinalIgnoreCase) &&
                    bounds.size.x > 10f && bounds.size.z > 10f && bounds.center.y < 0.25f)
                {
                    renderer.sharedMaterial = floor;
                    floors++;
                    continue;
                }

                string path = HierarchyPath(renderer.transform);
                if ((objectName == "Platform" || objectName == "DeskTop") &&
                    path.IndexOf("ChemVR Mentor Stations", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    renderer.sharedMaterial = bench;
                    stations++;
                    continue;
                }

                if (path.IndexOf("table with drawers", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    objectName.StartsWith("pCube", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains("Beaker", StringComparison.OrdinalIgnoreCase) &&
                    !path.Contains("Glass", StringComparison.OrdinalIgnoreCase))
                {
                    renderer.sharedMaterial = casework;
                    cabinets++;
                }
            }

            if (floors == 0) Debug.LogWarning("[ChemVR][SpatialRedesign] Large authored floor renderer was not found; tile finish was not applied.");
            Debug.Log($"[ChemVR][SpatialRedesign] Finishes: floors={floors}, station platforms={stations}, casework={cabinets}, visual-only rings hidden={rings}.");
        }

        private static string HierarchyPath(Transform transform)
        {
            return transform.parent == null ? transform.name : HierarchyPath(transform.parent) + "/" + transform.name;
        }

        private static void BuildRoomDetails(
            BoxMeshBuilder graphite, BoxMeshBuilder metal, BoxMeshBuilder teal,
            BoxMeshBuilder amber, BoxMeshBuilder diffuser)
        {
            // A quiet perimeter service rail and three compact rear-wall service panels.
            graphite.AddBox(new Vector3(-2f, 2.26f, 16.31f), new Vector3(14.4f, 0.12f, 0.07f));
            graphite.AddBox(new Vector3(-10.82f, 2.26f, 8.15f), new Vector3(0.07f, 0.12f, 12.3f));
            graphite.AddBox(new Vector3(6.49f, 2.26f, 8.15f), new Vector3(0.07f, 0.12f, 12.3f));
            metal.AddBox(new Vector3(-2f, 2.35f, 16.26f), new Vector3(13.7f, 0.024f, 0.026f));

            for (int i = 0; i < 3; i++)
            {
                float x = -7.2f + i * 5.2f;
                graphite.AddBox(new Vector3(x, 2.48f, 16.29f), new Vector3(0.92f, 0.29f, 0.12f));
                metal.AddBox(new Vector3(x, 2.52f, 16.22f), new Vector3(0.07f, 0.12f, 0.022f));
                teal.AddBox(new Vector3(x + 0.22f, 2.50f, 16.22f), new Vector3(0.11f, 0.11f, 0.02f));
            }

            // Soft, repeated laboratory luminaires; the existing ceiling grid remains visible.
            for (int i = 0; i < Stations.Length; i++)
            {
                Vector2 center = StationCenter(Stations[i]);
                float y = 3.84f;
                graphite.AddBox(new Vector3(center.x, y, center.y), new Vector3(1.35f, 0.09f, 0.76f));
                metal.AddBox(new Vector3(center.x, y - 0.051f, center.y), new Vector3(1.24f, 0.018f, 0.65f));
                diffuser.AddBox(new Vector3(center.x, y - 0.063f, center.y), new Vector3(1.12f, 0.012f, 0.53f));
                graphite.AddBox(new Vector3(center.x, y - 0.072f, center.y), new Vector3(0.018f, 0.006f, 0.45f));
            }

            // Low, continuous wall kick plates visually ground the room without changing its shell.
            graphite.AddBox(new Vector3(-2f, 0.095f, 16.31f), new Vector3(16.9f, 0.15f, 0.06f));
            graphite.AddBox(new Vector3(-10.82f, 0.095f, 8.15f), new Vector3(0.06f, 0.15f, 15.8f));
            graphite.AddBox(new Vector3(6.49f, 0.095f, 8.15f), new Vector3(0.06f, 0.15f, 15.8f));
            teal.AddBox(new Vector3(-2f, 0.19f, 16.27f), new Vector3(16.8f, 0.025f, 0.025f));
        }

        private static void BuildStationDetails(Dictionary<Material, BoxMeshBuilder> batches, Transform root)
        {
            BoxMeshBuilder graphite = batches[FindBatchMaterial(batches, "Graphite")];
            BoxMeshBuilder metal = batches[FindBatchMaterial(batches, "Stainless")];
            Material teal = FindBatchMaterial(batches, "MineralTeal");
            Material amber = FindBatchMaterial(batches, "SafetyOchre");

            for (int i = 0; i < Stations.Length; i++)
            {
                StationSpec spec = Stations[i];
                Bounds platform = GetPlatformBounds(spec);
                float halfX = Mathf.Max(1.05f, platform.extents.x + 0.12f);
                float halfZ = Mathf.Max(0.67f, platform.extents.z + 0.12f);
                float y = 0.072f;
                float leg = 0.40f;
                BoxMeshBuilder inlay = batches[spec.caution ? amber : teal];

                for (int xSign = -1; xSign <= 1; xSign += 2)
                {
                    for (int zSign = -1; zSign <= 1; zSign += 2)
                    {
                        inlay.AddBox(new Vector3(platform.center.x + xSign * (halfX - leg * 0.5f), y,
                            platform.center.z + zSign * (halfZ - 0.015f)), new Vector3(leg, 0.012f, 0.028f));
                        inlay.AddBox(new Vector3(platform.center.x + xSign * (halfX - 0.015f), y,
                            platform.center.z + zSign * (halfZ - leg * 0.5f)), new Vector3(0.028f, 0.012f, leg));
                    }
                }

                float signZ = platform.center.z + platform.extents.z - 0.02f;
                float signY = Mathf.Max(1.16f, platform.max.y + 0.18f);
                graphite.AddBox(new Vector3(platform.center.x, signY, signZ), new Vector3(0.78f, 0.24f, 0.045f));
                batches[spec.caution ? amber : teal].AddBox(
                    new Vector3(platform.center.x, signY + 0.104f, signZ + 0.025f), new Vector3(0.76f, 0.018f, 0.012f));
                for (int post = -1; post <= 1; post += 2)
                    metal.AddBox(new Vector3(platform.center.x + post * 0.28f, signY - 0.18f, signZ),
                        new Vector3(0.025f, 0.13f, 0.025f));

                GameObject textObject = new GameObject("Station " + spec.code + " Nameplate");
                textObject.transform.SetParent(root, false);
                textObject.transform.position = new Vector3(platform.center.x, signY + 0.005f, signZ + 0.024f);
                TextMeshPro text = textObject.AddComponent<TextMeshPro>();
                text.text = spec.title;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(0.92f, 0.96f, 0.94f);
                text.fontSize = 17f;
                text.enableAutoSizing = true;
                text.fontSizeMin = 8f;
                text.fontSizeMax = 17f;
                text.margin = new Vector4(0.025f, 0.015f, 0.025f, 0.015f);
                textObject.transform.localScale = new Vector3(-0.025f, 0.025f, 0.025f);
                text.rectTransform.sizeDelta = new Vector2(29.6f, 8f);
                text.margin = new Vector4(1f, 0.6f, 1f, 0.6f);
                text.raycastTarget = false;
                textObject.isStatic = true;
            }
        }

        private static Material FindBatchMaterial(Dictionary<Material, BoxMeshBuilder> batches, string name)
        {
            return batches.Keys.First(material => material.name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static Vector2 StationCenter(StationSpec spec)
        {
            Bounds bounds = GetPlatformBounds(spec);
            return new Vector2(bounds.center.x, bounds.center.z);
        }

        private static Bounds GetPlatformBounds(StationSpec spec)
        {
            GameObject station = GameObject.Find(spec.objectName);
            if (station != null)
            {
                Renderer platform = station.GetComponentsInChildren<Renderer>(true)
                    .FirstOrDefault(renderer => renderer.gameObject.name == "Platform");
                if (platform != null) return platform.bounds;
            }

            return new Bounds(new Vector3(spec.fallback.x, 0.5f, spec.fallback.y), new Vector3(2f, 0.9f, 1.15f));
        }

        private static void BuildSignage(Transform root, Dictionary<Material, BoxMeshBuilder> batches, Material teal, Material amber)
        {
            GameObject backing = new GameObject("ChemVR wall identity sign");
            backing.transform.SetParent(root, false);
            backing.transform.position = new Vector3(-2f, 3.10f, 16.245f);
            TextMeshPro title = backing.AddComponent<TextMeshPro>();
            title.text = "CHEMVR  /  IMMERSIVE CHEMISTRY LAB";
            title.alignment = TextAlignmentOptions.Center;
            title.color = new Color(0.91f, 0.96f, 0.94f);
            title.fontSize = 26f;
            title.enableAutoSizing = true;
            title.fontSizeMin = 18f;
            title.fontSizeMax = 26f;
            backing.transform.localScale = Vector3.one * 0.025f;
            title.rectTransform.sizeDelta = new Vector2(176f, 16.8f);
            title.raycastTarget = false;
            backing.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            // The logo panel sits flush to the far-wall finish and remains dark, legible, and low-glare.
            batches[teal].AddBox(new Vector3(-2f, 3.10f, 16.29f), new Vector3(4.65f, 0.56f, 0.055f));
            batches[amber].AddBox(new Vector3(-2f, 2.81f, 16.255f), new Vector3(4.65f, 0.025f, 0.018f));
        }

        private static void SaveBatches(Transform root, Dictionary<Material, BoxMeshBuilder> batches)
        {
            foreach (KeyValuePair<Material, BoxMeshBuilder> batch in batches)
            {
                if (batch.Value.BoxCount == 0) continue;
                string safeName = batch.Key.name.Replace(" ", "");
                string path = MeshRoot + "/ChemVR_" + safeName + ".asset";
                Mesh mesh = batch.Value.Build("ChemVR " + batch.Key.name + " Geometry");
                mesh.name = Path.GetFileNameWithoutExtension(path);
                Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (saved == null)
                {
                    AssetDatabase.CreateAsset(mesh, path);
                    saved = mesh;
                }
                else
                {
                    EditorUtility.CopySerialized(mesh, saved);
                    saved.name = mesh.name;
                    UnityEngine.Object.DestroyImmediate(mesh);
                    EditorUtility.SetDirty(saved);
                }

                GameObject child = new GameObject("Architecture " + batch.Key.name);
                child.transform.SetParent(root, false);
                child.isStatic = true;
                MeshFilter filter = child.AddComponent<MeshFilter>();
                MeshRenderer renderer = child.AddComponent<MeshRenderer>();
                filter.sharedMesh = saved;
                renderer.sharedMaterial = batch.Key;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            string path = MaterialRoot + "/" + name.Replace(" ", "") + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null) throw new InvalidOperationException("Built-in Standard shader is unavailable.");
                material = new Material(shader) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find("Standard");
            material.color = color;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material CreateTexturedMaterial(string name, string sourcePath, Color color, float metallic, float smoothness)
        {
            string path = MaterialRoot + "/" + name.Replace(" ", "") + ".mat";
            Material source = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null) throw new InvalidOperationException("Built-in Standard shader is unavailable.");
                material = new Material(shader) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }

            material.shader = Shader.Find("Standard");
            material.color = color;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            material.enableInstancing = true;
            if (source != null)
            {
                if (source.HasProperty("_MainTex")) material.mainTexture = source.mainTexture;
                if (source.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", source.GetTexture("_BumpMap"));
                if (source.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", source.GetFloat("_BumpScale"));
                if (source.mainTexture != null) material.mainTextureScale = source.mainTextureScale;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void EnsureFolders()
        {
            EnsureFolder("Assets/ChemVRAssets/Laboratory");
            EnsureFolder(AssetRoot);
            EnsureFolder(MaterialRoot);
            EnsureFolder(MeshRoot);
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }

        private sealed class BoxMeshBuilder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();
            public int BoxCount { get; private set; }

            public void AddBox(Vector3 center, Vector3 size)
            {
                Vector3 h = size * 0.5f;
                AddFace(new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z),
                    new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z), Vector3.forward, center);
                AddFace(new Vector3(h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, -h.z),
                    new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z), Vector3.back, center);
                AddFace(new Vector3(h.x, -h.y, h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z), Vector3.right, center);
                AddFace(new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, h.z),
                    new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y, -h.z), Vector3.left, center);
                AddFace(new Vector3(-h.x, h.y, h.z), new Vector3(h.x, h.y, h.z),
                    new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z), Vector3.up, center);
                AddFace(new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z),
                    new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z), Vector3.down, center);
                BoxCount++;
            }

            private void AddFace(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector3 center)
            {
                int start = vertices.Count;
                vertices.Add(center + a); vertices.Add(center + b); vertices.Add(center + c); vertices.Add(center + d);
                for (int i = 0; i < 4; i++) normals.Add(normal);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(1f, 0f));
                uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(0f, 1f));
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }

            public Mesh Build(string meshName)
            {
                var mesh = new Mesh { name = meshName };
                if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
#endif
