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
    /// 实验室 2D 贴图增强（生动化第三轮）：
    /// ① 导入 AI 生成的纹理资产（桌面/地板/背景墙）
    /// ② 应用到桌面最大面 renderer（实例材质，不污染资产）
    /// ③ 应用到地面（按名字与高度定位，找不到则跳过）
    /// ④ 数据墙后方新增远景背景 Quad（景深贴图）
    /// 全部只改视觉层，不触碰交互逻辑。
    /// </summary>
    public static class ChemVRTextureSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string TexturesDir = "Assets/ChemVRAssets/Textures";
        public const string TableDiffuse = TexturesDir + "/LabTable_Diffuse.jpg";
        public const string FloorDiffuse = TexturesDir + "/LabFloor_Diffuse.jpg";
        public const string BackdropDiffuse = TexturesDir + "/LabBackdrop_Diffuse.jpg";

        [MenuItem("Tools/VR化学实验室/生动化/⑤ 应用 2D 贴图增强")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("贴图增强", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/生动化/⑥ 校验贴图")]
        public static void ValidateMenu()
        {
            var results = Validate();
            EditorUtility.DisplayDialog("贴图校验", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                int imported = ImportTextures();
                results.Add(Ok($"贴图资产导入 ×{imported}"));

                bool table = ApplyToTable();
                results.Add(new CheckResult("桌面贴图应用", table, ""));

                bool floor = ApplyToFloor();
                results.Add(new CheckResult("地面贴图应用", floor, floor ? "" : "未定位到地面对象，跳过（不阻塞）"));

                bool backdrop = EnsureBackdrop();
                results.Add(new CheckResult("远景背景 Quad", backdrop, ""));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                results.Add(Ok("场景与资产已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("贴图增强执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][贴图] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][贴图] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();

            var tableTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TableDiffuse);
            var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorDiffuse);
            var backdropTex = AssetDatabase.LoadAssetAtPath<Texture2D>(BackdropDiffuse);
            results.Add(new CheckResult("桌面贴图资产", tableTex != null, ""));
            results.Add(new CheckResult("地板贴图资产", floorTex != null, ""));
            results.Add(new CheckResult("背景贴图资产", backdropTex != null, ""));

            GameObject backdrop = GameObject.Find("ChemVR Backdrop");
            results.Add(new CheckResult("远景背景 Quad", backdrop != null && backdrop.GetComponent<Renderer>() != null, ""));

            Debug.Log("[ChemVR][贴图校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][贴图校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][贴图校验] 全部通过。");
        }

        // ---------------- 导入 ----------------

        static int ImportTextures()
        {
            EnsureFolder(TexturesDir);
            int count = 0;
            string[] paths = { TableDiffuse, FloorDiffuse, BackdropDiffuse };
            foreach (string path in paths)
            {
                if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
                {
                    AssetDatabase.ImportAsset(path);
                }
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer != null)
                {
                    importer.maxTextureSize = 1024;
                    importer.isReadable = false;
                    importer.SaveAndReimport();
                }
                count++;
            }
            return count;
        }

        // ---------------- 应用 ----------------

        static bool ApplyToTable()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TableDiffuse);
            if (tex == null) return false;
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            if (table == null) return false;

            var renderers = table.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer target = null;
            float best = -1f;
            foreach (var renderer in renderers)
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                Bounds bounds = renderer.bounds;
                float area = bounds.size.x * bounds.size.z;
                if (area > best) { best = area; target = renderer; }
            }
            if (target == null) return false;

            // 实例材质（不污染共享资产）
            Material instance = new Material(target.sharedMaterial) { name = "ChemVR Table Top (instanced)" };
            if (instance.HasProperty("_MainTex"))
            {
                instance.SetTexture("_MainTex", tex);
                if (instance.HasProperty("_BaseMap")) instance.SetTexture("_BaseMap", tex);
            }
            target.sharedMaterial = instance;
            return true;
        }

        static bool ApplyToFloor()
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorDiffuse);
            if (tex == null) return false;

            foreach (var renderer in UnityEngine.Object.FindObjectsOfType<MeshRenderer>(true))
            {
                if (renderer == null || renderer.sharedMaterial == null) continue;
                string name = renderer.gameObject.name;
                if (name.IndexOf("Floor", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    if (renderer.bounds.center.y > 0.5f) continue; // 只认接近地面的
                    Material instance = new Material(renderer.sharedMaterial) { name = "ChemVR Floor (instanced)" };
                    if (instance.HasProperty("_MainTex"))
                    {
                        instance.SetTexture("_MainTex", tex);
                        if (instance.HasProperty("_BaseMap")) instance.SetTexture("_BaseMap", tex);
                    }
                    renderer.sharedMaterial = instance;
                    return true;
                }
            }
            return false;
        }

        static bool EnsureBackdrop()
        {
            if (GameObject.Find("ChemVR Backdrop") != null) return true;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(BackdropDiffuse);
            if (tex == null) return false;

            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Texture");
            var material = new Material(shader) { name = "ChemVR Backdrop Material" };
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", tex);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", tex);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0f);
            material.color = new Color(0.65f, 0.7f, 0.75f, 1f);

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "ChemVR Backdrop";
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);

            // 数据墙后方，增加景深
            GameObject dataWall = GameObject.Find("ChemVR Ambient Data Wall");
            Vector3 pos = dataWall != null
                ? dataWall.transform.position + new Vector3(0f, 0f, 0.9f)
                : new Vector3(0f, 1.9f, 2.3f);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(4.6f, 2.8f, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return true;
        }

        // ---------------- 工具 ----------------

        static void EnsureFolder(string path)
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

        static CheckResult Ok(string name) => new CheckResult(name, true, "");

        public class CheckResult
        {
            public string Name;
            public bool Pass;
            public string Detail;
            public CheckResult(string name, bool pass, string detail)
            {
                Name = name; Pass = pass; Detail = detail;
            }
        }
    }
}
#endif
