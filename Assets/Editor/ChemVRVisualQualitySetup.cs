#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ChemistryLab.Core;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// ChemVR Built-in Render Pipeline 视觉质量工具。
    /// 所有操作幂等，只修改材质、灯光、探针、LOD 和视觉组件。
    /// </summary>
    public static class ChemVRVisualQualitySetup
    {
        private const string Root = "Assets/ChemVRAssets/VisualQuality";
        private const string ProfileRoot = Root + "/Profiles";
        private const string MaterialRoot = Root + "/Materials";
        private const string ResourcesProfileRoot = "Assets/Resources/ChemVR/VisualQuality";
        private const string ScenePath = "Assets/Scenes/ChemVRMain.unity";

        private static readonly string[] MaterialRoots =
        {
            "Assets/3D Laboratory Environment with Appratus",
            "Assets/ChemVRAssets",
            "Assets/Apparatus"
        };

        /// <summary>一键配置写实实验室视觉质量。</summary>
        [MenuItem("ChemVR/Visual Quality/Setup Realistic Lab", priority = 10)]
        public static void SetupRealisticLab()
        {
            OpenMainSceneIfNeeded();
            EnsureFolders();
            ConfigureBuiltinPipeline();
            CreateQualityProfiles();
            ConvertMaterialAssets();
            ConvertSceneMaterialAssignments();
            RemoveLegacyScienceFictionObjects();
            RepairMissingMaterials();
            SetupActiveSceneLighting();
            EnsureConservativeLodGroups();
            EnsureScenePostProcess();
            SaveSceneAndAssets();
            Debug.Log("[ChemVR][VisualQuality] Built-in Realistic Lab 配置完成。");
        }

        /// <summary>兼容已有操作习惯。</summary>
        [MenuItem("ChemVR/Visual Quality/Setup Ultimate Lab", priority = 20)]
        public static void SetupUltimateLab()
        {
            SetupRealisticLab();
        }

        /// <summary>清除所有 SRP 绑定，确认项目使用 Built-in。</summary>
        [MenuItem("ChemVR/Visual Quality/Configure Built-in Pipeline", priority = 12)]
        public static void ConfigureBuiltinPipeline()
        {
            GraphicsSettings.defaultRenderPipeline = null;
            QualitySettings.renderPipeline = null;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadowDistance = 42f;
            QualitySettings.shadowCascades = 4;
            QualitySettings.shadowResolution = ShadowResolution.High;
            QualitySettings.realtimeReflectionProbes = true;
            QualitySettings.pixelLightCount = 4;
            QualitySettings.lodBias = 1.5f;
            QualitySettings.softParticles = true;
            Debug.Log("[ChemVR][VisualQuality] 已确认使用 Built-in Render Pipeline。");
        }

        /// <summary>修复场景中的空材质槽。</summary>
        [MenuItem("ChemVR/Visual Quality/Repair Materials", priority = 25)]
        public static void RepairMaterialsMenu()
        {
            OpenMainSceneIfNeeded();
            int repaired = RepairMissingMaterials();
            SaveSceneAndAssets();
            Debug.Log($"[ChemVR][VisualQuality] 已修复空材质槽：{repaired}");
        }

        /// <summary>按双端预算设置并执行 Built-in GI 烘焙。</summary>
        [MenuItem("ChemVR/Visual Quality/Bake Lighting", priority = 30)]
        public static void BakeLighting()
        {
            OpenMainSceneIfNeeded();
            ConfigureBuiltinLighting();
            Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand;
            Lightmapping.Bake();
            SaveSceneAndAssets();
            Debug.Log("[ChemVR][VisualQuality] Built-in 光照烘焙已请求。");
        }

        /// <summary>为大型静态渲染器创建单级保守 LOD。</summary>
        [MenuItem("ChemVR/Visual Quality/Generate Conservative LODs", priority = 35)]
        public static void GenerateConservativeLods()
        {
            OpenMainSceneIfNeeded();
            int created = EnsureConservativeLodGroups();
            SaveSceneAndAssets();
            Debug.Log($"[ChemVR][VisualQuality] 已生成保守 LODGroup：{created}");
        }

        /// <summary>输出材质、探针、LOD、UV2 和 Built-in 管线验证报告。</summary>
        [MenuItem("ChemVR/Visual Quality/Validate Scene", priority = 40)]
        public static void ValidateScene()
        {
            OpenMainSceneIfNeeded();

            List<string> errors = new List<string>();
            List<string> warnings = new List<string>();
            if (GraphicsSettings.currentRenderPipeline != null ||
                GraphicsSettings.defaultRenderPipeline != null)
                errors.Add("项目仍绑定 Scriptable Render Pipeline，必须保持 Built-in。");
            if (Shader.Find("Standard") == null)
                errors.Add("找不到 Built-in Standard Shader。");
            if (Shader.Find("ChemVR/Glass") == null)
                errors.Add("找不到 ChemVR/Glass。");
            if (Shader.Find("ChemVR/Liquid") == null)
                errors.Add("找不到 ChemVR/Liquid。");

            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            int missingMaterials = 0;
            int suspiciousMaterials = 0;
            int noLod = 0;
            int noUv2 = 0;
            Dictionary<string, int> unsupportedByShader =
                new Dictionary<string, int>(StringComparer.Ordinal);

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null)
                    {
                        missingMaterials++;
                        continue;
                    }

                    string shaderName = material.shader != null
                        ? material.shader.name
                        : "<missing>";
                    if (IsUnsupportedMaterialShader(shaderName))
                    {
                        suspiciousMaterials++;
                        if (!unsupportedByShader.ContainsKey(shaderName))
                            unsupportedByShader[shaderName] = 0;
                        unsupportedByShader[shaderName]++;
                    }
                }

                if (renderer.GetComponentInParent<LODGroup>() == null &&
                    renderer.gameObject.isStatic &&
                    !IsUiRenderer(renderer) &&
                    renderer.bounds.size.magnitude > 0.75f)
                    noLod++;

                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                if (filter != null && filter.sharedMesh != null &&
                    filter.sharedMesh.uv2 == null)
                    noUv2++;
            }

            if (missingMaterials > 0)
                errors.Add($"缺失材质引用：{missingMaterials}");
            suspiciousMaterials += CountSuspiciousMaterialAssets();
            if (suspiciousMaterials > 0)
                warnings.Add($"可疑或非目标材质：{suspiciousMaterials}");
            if (noLod > 0)
                warnings.Add($"较大渲染器未配置 LOD：{noLod}");
            if (noUv2 > 0)
                warnings.Add($"网格未提供 UV2：{noUv2}（需要烘焙的对象应在导入设置生成）。");
            if (UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(true).Length == 0)
                errors.Add("场景没有 ReflectionProbe。");
            if (UnityEngine.Object.FindObjectsOfType<LightProbeGroup>(true).Length == 0)
                errors.Add("场景没有 LightProbeGroup。");
            if (UnityEngine.Object.FindObjectsOfType<ChemistryLab.VFX.SimpleBloom>(true).Length == 0)
                warnings.Add("场景没有 SimpleBloom，运行时 Director 会按质量档位自动挂载。");

            string reportPath = "Logs/ChemVR-VisualQuality-Validate.txt";
            Directory.CreateDirectory("Logs");
            File.WriteAllLines(reportPath, new[]
            {
                "ChemVR Visual Quality Validation",
                "Pipeline: Built-in Render Pipeline",
                "Scene: " + SceneManager.GetActiveScene().name,
                "Errors: " + errors.Count,
                "Warnings: " + warnings.Count,
                "Renderers: " + renderers.Length,
                "MissingMaterials: " + missingMaterials,
                "UnsupportedMaterials: " + suspiciousMaterials,
                "",
                "[Errors]"
            }.Concat(errors)
             .Concat(new[] { "", "[Warnings]" })
             .Concat(warnings)
             .Concat(new[] { "", "[Unsupported Shader Breakdown]" })
             .Concat(unsupportedByShader
                 .OrderByDescending(pair => pair.Value)
                 .Select(pair => pair.Value + " x " + pair.Key))
             .ToArray());

            if (errors.Count == 0)
                Debug.Log($"[ChemVR][VisualQuality] Validate Scene 通过，警告 {warnings.Count} 项。报告：{reportPath}");
            else
                Debug.LogError($"[ChemVR][VisualQuality] Validate Scene 有 {errors.Count} 个错误，报告：{reportPath}");
        }

        /// <summary>恢复 Built-in 绑定并保存场景。</summary>
        [MenuItem("ChemVR/Visual Quality/Revert to Built-in", priority = 90)]
        public static void RevertToBuiltin()
        {
            ConfigureBuiltinPipeline();
            SaveSceneAndAssets();
        }

        private static void SetupActiveSceneLighting()
        {
            ConfigureBuiltinLighting();
            EnsureFluorescentLights();
            EnsureProbeCoverage();
        }

        private static void ConfigureBuiltinLighting()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.72f, 0.76f, 0.78f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.57f, 0.58f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.27f, 0.27f, 1f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.fog = false;
            RenderSettings.subtractiveShadowColor = new Color(0.55f, 0.58f, 0.6f, 1f);

            Light[] lights = UnityEngine.Object.FindObjectsOfType<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light == null) continue;
                if (light.type == LightType.Directional)
                {
                    light.color = new Color(0.93f, 0.97f, 1f);
                    light.intensity = Mathf.Clamp(light.intensity, 0.65f, 1.15f);
                    light.shadows = LightShadows.Soft;
                }
                else if (light.type == LightType.Point || light.type == LightType.Spot)
                {
                    light.shadows = LightShadows.None;
                }
            }
        }

        private static void EnsureFluorescentLights()
        {
            Vector3[] positions =
            {
                new Vector3(-2.5f, 3.1f, -1.2f),
                new Vector3(0f, 3.1f, -1.2f),
                new Vector3(2.5f, 3.1f, -1.2f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                string name = "ChemVR Fluorescent " + (i + 1);
                GameObject go = GameObject.Find(name);
                if (go == null)
                {
                    go = new GameObject(name);
                    Undo.RegisterCreatedObjectUndo(go, "Create ChemVR Fluorescent Light");
                }

                go.transform.position = positions[i];
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                Light light = go.GetComponent<Light>();
                if (light == null) light = go.AddComponent<Light>();
                light.type = LightType.Area;
                light.color = new Color(0.86f, 0.95f, 1f);
                light.intensity = 450f;
                light.range = 8f;
                light.areaSize = new Vector2(2.5f, 2.5f);
                light.shadows = LightShadows.None;
                EditorUtility.SetDirty(go);
            }
        }

        private static void EnsureProbeCoverage()
        {
            Bounds bounds = CalculateSceneBounds();
            ReflectionProbe[] probes =
                UnityEngine.Object.FindObjectsOfType<ReflectionProbe>(true);
            if (probes.Length == 0)
            {
                Vector3 size = bounds.size + new Vector3(2f, 1.5f, 2f);
                for (int i = 0; i < 3; i++)
                {
                    GameObject go = new GameObject("ChemVR Reflection Probe " + (i + 1));
                    Undo.RegisterCreatedObjectUndo(go, "Create ChemVR Reflection Probe");
                    go.transform.position = bounds.center +
                        new Vector3((i - 1) * size.x * 0.3f, 0.9f, 0f);
                    ReflectionProbe probe = go.AddComponent<ReflectionProbe>();
                    probe.mode = ReflectionProbeMode.Baked;
                    probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
                    probe.boxProjection = true;
                    probe.size = size;
                    probe.hdr = true;
                    EditorUtility.SetDirty(go);
                }
            }

            if (UnityEngine.Object.FindObjectsOfType<LightProbeGroup>(true).Length == 0)
            {
                GameObject go = new GameObject("ChemVR Light Probes");
                Undo.RegisterCreatedObjectUndo(go, "Create ChemVR Light Probes");
                LightProbeGroup group = go.AddComponent<LightProbeGroup>();
                Vector3[] positions = new Vector3[18];
                int index = 0;
                for (int y = 0; y < 2; y++)
                {
                    for (int z = 0; z < 3; z++)
                    {
                        for (int x = 0; x < 3; x++)
                        {
                            positions[index++] = bounds.center + new Vector3(
                                Mathf.Lerp(-0.45f, 0.45f, x / 2f) * bounds.size.x,
                                Mathf.Lerp(-0.35f, 0.35f, y) * Mathf.Max(bounds.size.y, 1f),
                                Mathf.Lerp(-0.45f, 0.45f, z / 2f) * bounds.size.z);
                        }
                    }
                }

                group.probePositions = positions;
                EditorUtility.SetDirty(go);
            }
        }

        private static Bounds CalculateSceneBounds()
        {
            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            if (renderers.Length == 0)
                return new Bounds(Vector3.zero, new Vector3(16f, 5f, 16f));

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                if (renderers[i] != null) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void EnsureScenePostProcess()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            ChemistryLab.VFX.SimpleBloom bloom =
                camera.GetComponent<ChemistryLab.VFX.SimpleBloom>();
            if (bloom == null) bloom = camera.gameObject.AddComponent<ChemistryLab.VFX.SimpleBloom>();
            bloom.threshold = 1.2f;
            bloom.intensity = 0.12f;
            bloom.blurIterations = 2;
            bloom.downsample = 2;
            bloom.enableTonemapping = true;
            EditorUtility.SetDirty(camera);
        }

        private static int EnsureConservativeLodGroups()
        {
            int created = 0;
            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null ||
                    !renderer.gameObject.isStatic ||
                    IsUiRenderer(renderer) ||
                    renderer.bounds.size.magnitude <= 0.75f ||
                    renderer.GetComponentInParent<LODGroup>() != null)
                    continue;

                LODGroup group = renderer.gameObject.GetComponent<LODGroup>();
                if (group == null)
                {
                    group = renderer.gameObject.AddComponent<LODGroup>();
                    created++;
                }

                group.SetLODs(new[] { new LOD(0.02f, new[] { renderer }) });
                group.RecalculateBounds();
                EditorUtility.SetDirty(group);
            }

            return created;
        }

        private static void ConvertMaterialAssets()
        {
            Shader standard = Shader.Find("Standard");
            Shader glass = Shader.Find("ChemVR/Glass");
            Shader liquid = Shader.Find("ChemVR/Liquid");
            if (standard == null) return;

            string[] guids = AssetDatabase.FindAssets("t:Material", MaterialRoots);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null) continue;

                string key = (material.name + " " + path).ToLowerInvariant();
                Color color = GetColor(material, "_Color", "_BaseColor", Color.white);
                float metallic = GetFloat(material, "_Metallic", 0f);
                float smoothness = GetFloat(material, "_Glossiness",
                    GetFloat(material, "_Smoothness", 0.5f));
                Texture mainTex = GetTexture(material, "_MainTex", "_BaseMap");
                Texture normalTex = GetTexture(material, "_BumpMap", "_NormalMap");
                Texture maskTex = GetTexture(material, "_MetallicGlossMap", "_MaskMap");

                Shader target = standard;
                if (IsLiquidName(key) && liquid != null) target = liquid;
                else if (IsGlassName(key) && glass != null) target = glass;
                else if (path.IndexOf("/VFX/Materials/", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    target = Shader.Find("Particles/Standard Unlit") ??
                             Shader.Find("Legacy Shaders/Particles/Alpha Blended") ??
                             standard;
                }

                if (material.shader == null ||
                    IsUnsupportedShader(material.shader.name, path) ||
                    material.shader.name.IndexOf("Universal Render Pipeline",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    material.shader = target;

                SetColorIfPresent(material, "_Color",
                    IsGlassName(key) ? new Color(color.r, color.g, color.b,
                        Mathf.Clamp(color.a, 0.08f, 0.3f)) : color);
                SetFloatIfPresent(material, "_Metallic", metallic);
                SetFloatIfPresent(material, "_Glossiness", smoothness);
                SetFloatIfPresent(material, "_Smoothness", smoothness);
                SetTextureIfPresent(material, "_MainTex", mainTex);
                SetTextureIfPresent(material, "_BumpMap", normalTex);
                SetTextureIfPresent(material, "_MetallicGlossMap", maskTex);
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
            }
        }

        private static void ConvertSceneMaterialAssignments()
        {
            Shader standard = Shader.Find("Standard");
            Shader glass = Shader.Find("ChemVR/Glass");
            Shader liquid = Shader.Find("ChemVR/Liquid");
            if (standard == null) return;

            HashSet<Material> processed = new HashSet<Material>();
            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || !processed.Add(material)) continue;
                    string key = (material.name + " " + renderer.gameObject.name)
                        .ToLowerInvariant();
                    if (material.shader == null ||
                        material.shader.name.IndexOf("Universal Render Pipeline",
                            StringComparison.OrdinalIgnoreCase) >= 0 ||
                        IsUnsupportedShader(material.shader.name, string.Empty))
                    {
                        material.shader = IsLiquidName(key) && liquid != null
                            ? liquid
                            : IsGlassName(key) && glass != null ? glass : standard;
                        material.enableInstancing = true;
                        EditorUtility.SetDirty(material);
                    }
                }
            }
        }

        private static int CountSuspiciousMaterialAssets()
        {
            int count = 0;
            string[] guids = AssetDatabase.FindAssets("t:Material", MaterialRoots);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                string name = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                if (name.Contains("lambert") ||
                    name.Contains("default-material") ||
                    name.Contains("default material") ||
                    name == "new material")
                    count++;
            }

            return count;
        }

        private static int RepairMissingMaterials()
        {
            EnsureFolder(MaterialRoot);
            Material fallback = EnsureMaterial(
                MaterialRoot + "/ChemVRLabFallback.mat",
                "Standard", new Color(0.72f, 0.76f, 0.76f, 1f), 0.05f, 0.42f);
            Material glass = EnsureMaterial(
                MaterialRoot + "/ChemVRLabGlassFallback.mat",
                "ChemVR/Glass", new Color(0.78f, 0.9f, 1f, 0.16f), 0f, 0.96f);
            Material liquid = EnsureMaterial(
                MaterialRoot + "/ChemVRLabLiquidFallback.mat",
                "ChemVR/Liquid", new Color(0.18f, 0.55f, 1f, 0.72f), 0f, 0.92f);

            int repaired = 0;
            Renderer[] renderers = UnityEngine.Object.FindObjectsOfType<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                Material[] materials = renderer.sharedMaterials;
                bool changed = false;
                string key = renderer.gameObject.name.ToLowerInvariant();
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    if (materials[slot] != null) continue;
                    materials[slot] = IsLiquidName(key)
                        ? liquid : IsGlassName(key) ? glass : fallback;
                    repaired++;
                    changed = true;
                }

                if (changed) renderer.sharedMaterials = materials;
            }

            return repaired;
        }

        private static Material EnsureMaterial(
            string path, string shaderName, Color color, float metallic, float smoothness)
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find(shaderName) ?? Shader.Find("Standard");
                material = new Material(shader);
                material.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(material, path);
            }

            SetColorIfPresent(material, "_Color", color);
            SetColorIfPresent(material, "_BaseColor", color);
            SetFloatIfPresent(material, "_Metallic", metallic);
            SetFloatIfPresent(material, "_Glossiness", smoothness);
            SetFloatIfPresent(material, "_Smoothness", smoothness);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void RemoveLegacyScienceFictionObjects()
        {
            string[] names =
            {
                "ChemVR Grid Floor",
                "FloorGridGlow",
                "ReflectiveFloor",
                "ChemVR Hero Backdrop Accent",
                "ChemVR URP Global Volume"
            };

            GameObject[] objects = Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(go => go != null && go.scene.IsValid() &&
                    (names.Contains(go.name) || go.name.StartsWith("NeonLight_") ||
                     go.name.StartsWith("NeonTube")))
                .ToArray();
            for (int i = 0; i < objects.Length; i++)
                Undo.DestroyObjectImmediate(objects[i]);
        }

        private static void OpenMainSceneIfNeeded()
        {
            if (!string.Equals(SceneManager.GetActiveScene().name, "ChemVRMain",
                StringComparison.OrdinalIgnoreCase))
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        private static void SaveSceneAndAssets()
        {
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateQualityProfiles()
        {
            CreateProfile("Ultimate", ChemVRVisualQualityTier.Ultimate, 1f, 4,
                true, true, 1f, 4, 0.14f, true);
            CreateProfile("Premium", ChemVRVisualQualityTier.Premium, 0.9f, 2,
                true, false, 0.55f, 2, 0.08f, false);
            CreateProfile("DesktopCapture", ChemVRVisualQualityTier.DesktopCapture, 1f, 4,
                true, true, 1f, 4, 0.14f, true);
        }

        private static void CreateProfile(
            string name, ChemVRVisualQualityTier tier, float scale, int msaa,
            bool hdr, bool probes, float particles, int lights, float bloom,
            bool standaloneBloom)
        {
            EnsureFolder(ProfileRoot);
            EnsureFolder(ResourcesProfileRoot);
            string path = ProfileRoot + "/" + name + ".asset";
            ChemVRVisualQualityProfile profile =
                AssetDatabase.LoadAssetAtPath<ChemVRVisualQualityProfile>(path);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<ChemVRVisualQualityProfile>();
                profile.name = "ChemVR" + name + "Profile";
                AssetDatabase.CreateAsset(profile, path);
            }

            profile.tier = tier;
            profile.renderScale = scale;
            profile.msaaSamples = msaa;
            profile.hdr = hdr;
            profile.depthTexture = true;
            profile.realtimeReflectionProbes = probes;
            profile.screenSpaceAmbientOcclusion = tier != ChemVRVisualQualityTier.Premium;
            profile.volumetricLight = tier != ChemVRVisualQualityTier.Premium;
            profile.caustics = tier != ChemVRVisualQualityTier.Premium;
            profile.fixedFoveatedRendering = tier == ChemVRVisualQualityTier.Premium;
            profile.particleMultiplier = particles;
            profile.additionalLightLimit = lights;
            profile.bloomThreshold = 1.2f;
            profile.bloomIntensity = bloom;
            profile.useBuiltinPostProcess = true;
            profile.enableAcesTonemapping = true;
            profile.bloomOnStandalone = standaloneBloom;
            profile.opaqueTexture = false;
            profile.useUrpOpaqueTexture = false;
            profile.useUrpVolume = false;
            EditorUtility.SetDirty(profile);

            string resourcePath = ResourcesProfileRoot + "/" + name + ".asset";
            ChemVRVisualQualityProfile resource =
                AssetDatabase.LoadAssetAtPath<ChemVRVisualQualityProfile>(resourcePath);
            if (resource == null)
                AssetDatabase.CopyAsset(path, resourcePath);
            else
            {
                EditorUtility.CopySerialized(profile, resource);
                EditorUtility.SetDirty(resource);
            }
        }

        private static Texture GetTexture(Material material, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (material.HasProperty(names[i]))
                {
                    Texture texture = material.GetTexture(names[i]);
                    if (texture != null) return texture;
                }
            }

            return null;
        }

        private static Color GetColor(
            Material material, string first, string second, Color fallback)
        {
            if (material.HasProperty(first)) return material.GetColor(first);
            if (material.HasProperty(second)) return material.GetColor(second);
            return fallback;
        }

        private static float GetFloat(Material material, string name, float fallback)
        {
            return material.HasProperty(name) ? material.GetFloat(name) : fallback;
        }

        private static void SetColorIfPresent(Material material, string name, Color value)
        {
            if (material != null && material.HasProperty(name))
                material.SetColor(name, value);
        }

        private static void SetFloatIfPresent(Material material, string name, float value)
        {
            if (material != null && material.HasProperty(name))
                material.SetFloat(name, value);
        }

        private static void SetTextureIfPresent(Material material, string name, Texture value)
        {
            if (material != null && value != null && material.HasProperty(name))
                material.SetTexture(name, value);
        }

        private static bool IsGlassName(string name)
        {
            return name.Contains("glass") || name.Contains("beaker") ||
                   name.Contains("flask") || name.Contains("funnel") ||
                   name.Contains("dropper") || name.Contains("tube") ||
                   name.Contains("cylinder") || name.Contains("烧杯") ||
                   name.Contains("烧瓶") || name.Contains("试管") ||
                   name.Contains("量筒");
        }

        private static bool IsLiquidName(string name)
        {
            return name.Contains("liquid") || name.Contains("water") ||
                   name.Contains("acid") || name.Contains("solution") ||
                   name.Contains("溶液") || name.Contains("液体");
        }

        private static bool IsUnsupportedShader(string shaderName, string assetPath)
        {
            if (string.IsNullOrEmpty(shaderName) ||
                shaderName == "Hidden/InternalErrorShader" ||
                shaderName.IndexOf("Universal Render Pipeline",
                    StringComparison.OrdinalIgnoreCase) >= 0)
                return true;

            if (shaderName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
                shaderName == "Mobile/Diffuse")
                return true;

            return assetPath.StartsWith(
                       "Assets/3D Laboratory Environment with Appratus/",
                       StringComparison.OrdinalIgnoreCase) &&
                   shaderName != "Standard" &&
                   shaderName != "ChemVR/Glass" &&
                   shaderName != "ChemVR/Liquid" &&
                   !shaderName.StartsWith("Particles/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsUnsupportedMaterialShader(string shaderName)
        {
            return string.IsNullOrEmpty(shaderName) ||
                   shaderName == "<missing>" ||
                   shaderName == "Hidden/InternalErrorShader" ||
                   shaderName.IndexOf("Universal Render Pipeline",
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   shaderName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
                   shaderName == "Mobile/Diffuse";
        }

        private static bool IsUiRenderer(Renderer renderer)
        {
            string name = renderer.gameObject.name.ToLowerInvariant();
            return name.Contains("canvas") || name.Contains("text") ||
                   name.Contains("tmp") || name.Contains("hand") ||
                   name.Contains("controller") || name.Contains("pointer") ||
                   name.Contains("ray");
        }

        private static void EnsureFolders()
        {
            EnsureFolder(Root);
            EnsureFolder(ProfileRoot);
            EnsureFolder(MaterialRoot);
            EnsureFolder(ResourcesProfileRoot);
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif
