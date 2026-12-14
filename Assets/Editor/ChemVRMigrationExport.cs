#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ChemistryLab;
using ChemistryLab.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Exports resolved Unity objects for the Unreal migration without saving source assets.</summary>
public static class ChemVRMigrationExport
{
    [Serializable] private sealed class AssetEntry
    {
        public string path, guid, type;
        public string[] dependencies;
    }
    [Serializable] private sealed class AssetList { public AssetEntry[] assets; }
    [Serializable] private sealed class MeshPart { public int[] triangles; }
    [Serializable] private sealed class MeshData
    {
        public string path, name, guid;
        public long localId;
        public Vector3[] vertices, normals;
        public Vector4[] tangents;
        public Vector2[] uv, uv2;
        public Color[] colors;
        public MeshPart[] submeshes;
    }
    [Serializable] private sealed class TextureBinding { public string name, path; public Vector2 scale, offset; }
    [Serializable] private sealed class NumberBinding { public string name; public float value; }
    [Serializable] private sealed class ColorBinding { public string name; public Color value; }
    [Serializable] private sealed class MaterialData
    {
        public string path, name, shader;
        public TextureBinding[] textures;
        public NumberBinding[] numbers;
        public ColorBinding[] colors;
    }
    [Serializable] private sealed class ColliderData
    {
        public string type;
        public bool trigger, enabled;
        public Vector3 center, size;
        public float radius, height;
    }
    [Serializable] private sealed class ObjectData
    {
        public string hierarchy, parent, meshPath, meshName, stationId;
        public long meshLocalId;
        public Vector3 position, scale;
        public Quaternion rotation;
        public bool active;
        public string[] materials, components;
        public ColliderData[] colliders;
        public float volumeMl, capacityMl, temperatureC, minLiquidY, maxLiquidY;
        public string reagent, liquidTransform;
    }
    [Serializable] private sealed class SceneData { public string scene; public ObjectData[] objects; }
    [Serializable] private sealed class CourseList { public ExperimentDefinition[] experiments; }

    public static void Export()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ChemVRUnreal", "Migration", "UnityExport"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "Meshes"));
        Directory.CreateDirectory(Path.Combine(root, "Materials"));
        string[] paths = AssetDatabase.GetAllAssetPaths().Where(p => p.StartsWith("Assets/", StringComparison.Ordinal) &&
            !p.StartsWith("Assets/Samples/", StringComparison.Ordinal) && !AssetDatabase.IsValidFolder(p)).OrderBy(p => p).ToArray();
        Write(root, "assets.json", new AssetList { assets = paths.Select(p => new AssetEntry {
            path = p, guid = AssetDatabase.AssetPathToGUID(p), type = AssetDatabase.GetMainAssetTypeAtPath(p)?.FullName ?? "Unknown",
            dependencies = AssetDatabase.GetDependencies(p, false).Where(d => d != p).ToArray()
        }).ToArray() });
        foreach (string path in paths)
        {
            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Mesh mesh && path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase)) ExportMesh(root, path, mesh);
                if (asset is Material material) ExportMaterial(root, path, material);
            }
        }

        Scene source = EditorSceneManager.OpenScene("Assets/Scenes/ChemVRMain.unity", OpenSceneMode.Single);
        var transforms = source.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
        var objects = new List<ObjectData>();
        foreach (Transform tr in transforms)
        {
            var filter = tr.GetComponent<MeshFilter>();
            Mesh mesh = filter != null ? filter.sharedMesh : null;
            var renderer = tr.GetComponent<Renderer>();
            var liquid = tr.GetComponent<LiquidContainer>();
            string guid = "";
            long localId = 0;
            if (mesh != null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out guid, out localId);
            var station = tr.GetComponentInParent<ChemistryLab.Stations.ChemVRStationRef>();
            objects.Add(new ObjectData {
                hierarchy = Hierarchy(tr), parent = tr.parent != null ? Hierarchy(tr.parent) : "", position = tr.position,
                rotation = tr.rotation, scale = tr.lossyScale, active = tr.gameObject.activeInHierarchy,
                meshPath = mesh != null ? AssetDatabase.GetAssetPath(mesh) : "", meshName = mesh != null ? mesh.name : "", meshLocalId = localId,
                stationId = station != null ? station.experimentId : "", materials = renderer != null ? renderer.sharedMaterials.Select(m => m != null ? AssetDatabase.GetAssetPath(m) : "").ToArray() : Array.Empty<string>(),
                components = tr.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().FullName).ToArray(),
                colliders = tr.GetComponents<Collider>().Select(ColliderInfo).ToArray(),
                volumeMl = liquid != null ? liquid.volume : 0, capacityMl = liquid != null ? liquid.maxVolume : 0,
                temperatureC = liquid != null ? liquid.temperature : 22, reagent = liquid != null ? liquid.type.ToString() : "None",
                minLiquidY = liquid != null ? liquid.minLiquidY : 0, maxLiquidY = liquid != null ? liquid.maxLiquidY : 0,
                liquidTransform = liquid != null && liquid.liquidMeshTransform != null ? Hierarchy(liquid.liquidMeshTransform) : ""
            });
        }
        Write(root, "scene.json", new SceneData { scene = source.path, objects = objects.ToArray() });
        var flow = transforms.Select(t => t.GetComponent<ExperimentFlowController>()).FirstOrDefault(f => f != null);
        if (flow == null) throw new InvalidOperationException("ChemVRMain has no experiment controller.");
        if (flow.availableExperiments == null || flow.availableExperiments.Length == 0) flow.InitializeDefaultExperiments();
        Write(root, "courses.json", new CourseList { experiments = flow.availableExperiments });
        File.WriteAllText(Path.Combine(root, "complete.json"), "{\"status\":\"exported\",\"sceneObjects\":" + objects.Count + ",\"assetCount\":" + paths.Length + "}");
        Debug.Log("[ChemVR Migration] Export complete: " + root);
    }

    private static void ExportMesh(string root, string path, Mesh mesh)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh, out string guid, out long localId);
        var parts = Enumerable.Range(0, mesh.subMeshCount).Select(i => new MeshPart { triangles = mesh.GetTriangles(i) }).ToArray();
        Write(Path.Combine(root, "Meshes"), Safe(guid + "_" + localId) + ".json", new MeshData {
            path = path, name = mesh.name, guid = guid, localId = localId, vertices = mesh.vertices, normals = mesh.normals,
            tangents = mesh.tangents, uv = mesh.uv, uv2 = mesh.uv2, colors = mesh.colors, submeshes = parts
        });
    }

    private static void ExportMaterial(string root, string path, Material material)
    {
        var textures = new List<TextureBinding>();
        var numbers = new List<NumberBinding>();
        var colors = new List<ColorBinding>();
        Shader shader = material.shader;
        if (shader != null) for (int i = 0; i < ShaderUtil.GetPropertyCount(shader); i++)
        {
            string name = ShaderUtil.GetPropertyName(shader, i);
            switch (ShaderUtil.GetPropertyType(shader, i))
            {
                case ShaderUtil.ShaderPropertyType.TexEnv:
                    Texture texture = material.GetTexture(name);
                    if (texture != null) textures.Add(new TextureBinding { name = name, path = AssetDatabase.GetAssetPath(texture), scale = material.GetTextureScale(name), offset = material.GetTextureOffset(name) });
                    break;
                case ShaderUtil.ShaderPropertyType.Color: colors.Add(new ColorBinding { name = name, value = material.GetColor(name) }); break;
                case ShaderUtil.ShaderPropertyType.Float:
                case ShaderUtil.ShaderPropertyType.Range: numbers.Add(new NumberBinding { name = name, value = material.GetFloat(name) }); break;
            }
        }
        Write(Path.Combine(root, "Materials"), Safe(AssetDatabase.AssetPathToGUID(path)) + ".json", new MaterialData {
            path = path, name = material.name, shader = shader != null ? shader.name : "", textures = textures.ToArray(), numbers = numbers.ToArray(), colors = colors.ToArray()
        });
    }

    private static ColliderData ColliderInfo(Collider collider)
    {
        var data = new ColliderData { type = collider.GetType().Name, trigger = collider.isTrigger, enabled = collider.enabled };
        if (collider is BoxCollider box) { data.center = box.center; data.size = box.size; }
        if (collider is SphereCollider sphere) { data.center = sphere.center; data.radius = sphere.radius; }
        if (collider is CapsuleCollider capsule) { data.center = capsule.center; data.radius = capsule.radius; data.height = capsule.height; }
        return data;
    }
    private static string Hierarchy(Transform tr) => tr.parent == null ? tr.name : Hierarchy(tr.parent) + "/" + tr.name;
    private static string Safe(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));
    private static void Write(string root, string name, object data) => File.WriteAllText(Path.Combine(root, name), JsonUtility.ToJson(data, true));
}
#endif
