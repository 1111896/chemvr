#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChemistryLab.UI;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 实验室生动化（大改轮）场景配置：
    /// ① 场景级背景发光数据墙 + 青色发光条（非运行时，场景资产）
    /// ② 顶部氛围灯带（暖白 + 青色点光 ×4）
    /// ③ 地面环境微光（桌下青色泛光，配合运行时网格地板）
    /// ④ LabManager 挂载 ChemVRLivelinessDirector（动态光呼吸/数据墙轮播/酒精灯火焰/光束）
    /// 批处理入口 Configure() / RequireValid()，不修改任何交互逻辑。
    /// </summary>
    public static class ChemVRLivelinessSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string DirectorType = "ChemistryLab.UI.ChemVRLivelinessDirector";

        [MenuItem("Tools/VR化学实验室/生动化/① 一键配置氛围")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("实验室生动化", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/生动化/② 校验")]
        public static void ValidateMenu()
        {
            var results = Validate();
            EditorUtility.DisplayDialog("生动化校验", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                int wall = EnsureDataWall();
                results.Add(Ok($"背景数据墙 + 发光条（{wall} 组）"));

                int lights = EnsureCeilingLights();
                results.Add(Ok($"顶部氛围灯带 ×{lights}"));

                int ground = EnsureGroundGlow();
                results.Add(Ok($"地面泛光对象 ×{ground}"));

                bool director = EnsureDirector();
                results.Add(new CheckResult("LabManager 挂载 ChemVRLivelinessDirector", director, ""));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                results.Add(Ok("场景已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("生动化配置执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][生动化] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][生动化] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();

            results.Add(new CheckResult("背景数据墙存在", GameObject.Find("ChemVR Ambient Data Wall") != null, ""));
            results.Add(new CheckResult("发光条存在", GameObject.Find("ChemVR Ambient Data Glow") != null, ""));
            int lights = UnityEngine.Object.FindObjectsOfType<Light>(true).Count(l => l.gameObject.name.StartsWith("ChemVR Ceiling", StringComparison.Ordinal));
            results.Add(new CheckResult("顶部灯带 ≥3", lights >= 3, lights.ToString()));
            results.Add(new CheckResult("地面泛光存在", GameObject.Find("ChemVR Ground Glow") != null, ""));

            var lab = GameObject.Find("LabManager");
            bool director = lab != null && lab.GetComponent<ChemVRLivelinessDirector>() != null;
            results.Add(new CheckResult("LabManager 挂载生动化导演", director, ""));

            Debug.Log("[ChemVR][生动化校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][生动化校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][生动化校验] 全部通过。");
        }

        // ---------------- ① 背景数据墙 ----------------

        static Vector3 TableCenter()
        {
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            return table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);
        }

        static int EnsureDataWall()
        {
            int count = 0;
            Vector3 center = TableCenter();

            if (GameObject.Find("ChemVR Ambient Data Wall") == null)
            {
                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "ChemVR Ambient Data Wall";
                var collider = wall.GetComponent<Collider>();
                if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
                wall.transform.position = center + new Vector3(0f, 1.1f, 1.2f);
                wall.transform.localScale = new Vector3(3.4f, 1.5f, 0.05f);
                var renderer = wall.GetComponent<Renderer>();
                if (renderer != null)
                {
                    var mat = CreateDarkPanelMaterial("ChemVR Data Wall Material", new Color(0.045f, 0.10f, 0.13f, 0.96f),
                        new Color(0.02f, 0.12f, 0.15f, 1f));
                    renderer.sharedMaterial = mat;
                }
                count++;
            }

            if (GameObject.Find("ChemVR Ambient Data Glow") == null)
            {
                var glow = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glow.name = "ChemVR Ambient Data Glow";
                var glowCollider = glow.GetComponent<Collider>();
                if (glowCollider != null) UnityEngine.Object.DestroyImmediate(glowCollider);
                glow.transform.position = center + new Vector3(0f, 0.68f, 1.17f);
                glow.transform.localScale = new Vector3(3.4f, 0.014f, 0.014f);
                var glowRenderer = glow.GetComponent<Renderer>();
                if (glowRenderer != null)
                {
                    var mat = CreateDarkPanelMaterial("ChemVR Ambient Data Glow Material",
                        new Color(0.12f, 0.8f, 0.9f, 1f), new Color(0.1f, 0.9f, 1f, 1f) * 1.8f);
                    glowRenderer.sharedMaterial = mat;
                }
                count++;
            }
            return count;
        }

        static Material CreateDarkPanelMaterial(string name, Color color, Color emission)
        {
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            if (shader == null) return null;
            var material = new Material(shader) { name = name };
            material.color = color;
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.5f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }

        // ---------------- ② 顶部氛围灯带 ----------------

        static int EnsureCeilingLights()
        {
            int count = 0;
            Vector3 center = TableCenter();
            var specs = new[]
            {
                new { name = "ChemVR Ceiling Light A", offset = new Vector3(-1.15f, 1.95f, -0.4f), color = new Color(1f, 0.94f, 0.82f, 1f), intensity = 0.85f, range = 3.4f },
                new { name = "ChemVR Ceiling Light B", offset = new Vector3(0f, 1.98f, 0f), color = new Color(0.72f, 0.9f, 1f, 1f), intensity = 0.7f, range = 3.0f },
                new { name = "ChemVR Ceiling Light C", offset = new Vector3(1.15f, 1.95f, -0.4f), color = new Color(1f, 0.9f, 0.75f, 1f), intensity = 0.8f, range = 3.4f },
                new { name = "ChemVR Ceiling Light D", offset = new Vector3(0f, 1.9f, 0.55f), color = new Color(0.35f, 0.85f, 1f, 1f), intensity = 0.5f, range = 2.6f }
            };
            foreach (var spec in specs)
            {
                if (GameObject.Find(spec.name) != null) { count++; continue; }
                var go = new GameObject(spec.name);
                go.transform.position = center + spec.offset;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = spec.color;
                light.intensity = spec.intensity;
                light.range = spec.range;
                light.shadows = LightShadows.None;
                count++;
            }
            return count;
        }

        // ---------------- ③ 地面泛光 ----------------

        static int EnsureGroundGlow()
        {
            if (GameObject.Find("ChemVR Ground Glow") != null) return 1;
            Vector3 center = TableCenter();
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "ChemVR Ground Glow";
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            go.transform.position = new Vector3(center.x, 0.008f, center.z);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(5f, 5f, 1f);
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
                if (shader != null)
                {
                    var mat = new Material(shader) { name = "ChemVR Ground Glow Material" };
                    mat.color = new Color(0.03f, 0.10f, 0.12f, 0.55f);
                    if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);
                    if (mat.HasProperty("_EmissionColor"))
                    {
                        mat.EnableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", new Color(0.015f, 0.10f, 0.12f, 1f));
                    }
                    if (mat.HasProperty("_Mode"))
                    {
                        mat.SetFloat("_Mode", 3f);
                        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                        mat.SetInt("_ZWrite", 0);
                        mat.DisableKeyword("_ALPHATEST_ON");
                        mat.EnableKeyword("_ALPHABLEND_ON");
                        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    }
                    renderer.sharedMaterial = mat;
                }
            }
            return 1;
        }

        // ---------------- ④ 挂载导演 ----------------

        static bool EnsureDirector()
        {
            var lab = GameObject.Find("LabManager");
            if (lab == null) lab = new GameObject("LabManager");
            if (lab.GetComponent<ChemVRLivelinessDirector>() != null) return true;
            lab.AddComponent<ChemVRLivelinessDirector>();
            return true;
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
