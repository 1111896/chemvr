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
    /// 实验室程序化建模（生动化大改第二轮）：
    /// ① Lathe 旋转体生成 5 类精细玻璃器皿 prefab（锥形瓶/圆底烧瓶/试管/分液漏斗/量筒）
    /// ② 风格化实验助教人形（白大褂胶囊人 + 发光护目镜/胸牌，带待机动画组件）
    /// ③ 安全器材装饰（灭火器/洗眼器/急救箱）
    /// 全部代码程序化生成，无需外部 3D 资产；不修改任何交互逻辑。
    /// </summary>
    public static class ChemVRLabPropsSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string GlassMaterialPath = "Assets/ChemVRAssets/Materials/ChemVRGlass.mat";
        public const string PropsDir = "Assets/ChemVRAssets/Props";
        public const string PropsMeshesDir = "Assets/ChemVRAssets/Props/Meshes";
        public const string PropsPrefabsDir = "Assets/ChemVRAssets/Props/Prefabs";

        [MenuItem("Tools/VR化学实验室/生动化/③ 一键生成精细器皿+助教+安全器材")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("程序化建模", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        [MenuItem("Tools/VR化学实验室/生动化/④ 校验建模")]
        public static void ValidateMenu()
        {
            var results = Validate();
            EditorUtility.DisplayDialog("建模校验", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                int meshes = EnsureLatheMeshes();
                results.Add(Ok($"Lathe 精细器皿 mesh 资产 ×{meshes}"));

                int prefabs = EnsureGlasswarePrefabs();
                results.Add(Ok($"玻璃器皿 prefab ×{prefabs}"));

                int instances = InstantiateGlassware();
                results.Add(Ok($"玻璃器皿场景实例 ×{instances}"));

                int props = EnsureAssistantAndProps();
                results.Add(Ok($"实验助教 + 安全器材对象 ×{props}"));

                int hubs = EnsureAtmosphereHub();
                results.Add(Ok($"反应氛围增强中心 ×{hubs}"));

                int labels = EnsureTeachingLabels();
                results.Add(Ok($"教学标识标签 ×{labels}"));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                results.Add(Ok("场景与资产已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("程序化建模执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][建模] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][建模] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();

            var ids = new[] { "erlenmeyer_flask", "round_bottom_flask", "test_tube", "separatory_funnel", "graduated_cylinder",
                              "beaker", "burette", "florence_flask", "evaporating_dish" };
            int meshCount = 0, prefabCount = 0;
            foreach (string id in ids)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(PropsMeshesDir + "/" + id + ".asset") != null) meshCount++;
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PropsPrefabsDir + "/" + id + ".prefab") != null) prefabCount++;
            }
            results.Add(new CheckResult("Lathe mesh 资产 ≥9", meshCount >= 9, meshCount.ToString()));
            results.Add(new CheckResult("器皿 prefab ≥9", prefabCount >= 9, prefabCount.ToString()));
            results.Add(new CheckResult("器皿场景实例 ≥9", GlasswareInstanceCount() >= 9, GlasswareInstanceCount().ToString()));
            results.Add(new CheckResult("实验助教存在", GameObject.Find("ChemVR Lab Assistant") != null, ""));
            results.Add(new CheckResult("反应氛围中心", GameObject.Find("ChemVR Atmosphere Hub") != null &&
                                          GameObject.Find("ChemVR Atmosphere Hub").GetComponent<ChemVRReactionAtmosphere>() != null, ""));
            results.Add(new CheckResult("教学标识 ≥12", TeachingLabelCount() >= 12, TeachingLabelCount().ToString()));
            results.Add(new CheckResult("助教动画组件", GameObject.Find("ChemVR Lab Assistant") != null &&
                                          GameObject.Find("ChemVR Lab Assistant").GetComponent<ChemVRAssistantIdle>() != null, ""));
            results.Add(new CheckResult("安全器材 ≥2", SafetyPropCount() >= 2, SafetyPropCount().ToString()));

            Debug.Log("[ChemVR][建模校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][建模校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][建模校验] 全部通过。");
        }

        static int SafetyPropCount()
        {
            int count = 0;
            if (GameObject.Find("ChemVR Fire Extinguisher") != null) count++;
            if (GameObject.Find("ChemVR Eye Wash Station") != null) count++;
            if (GameObject.Find("ChemVR First Aid Kit") != null) count++;
            return count;
        }

        static int TeachingLabelCount()
        {
            int count = 0;
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            {
                if (go == null) continue;
                if (go.name.StartsWith("ChemVR Glassware ") && go.transform.Find(go.name + " Label") != null) count++;
            }
            string[] safety = { "ChemVR Fire Extinguisher", "ChemVR Eye Wash Station", "ChemVR First Aid Kit" };
            foreach (string s in safety)
            {
                GameObject go = GameObject.Find(s);
                if (go != null && go.transform.Find(s + " Label") != null) count++;
            }
            return count;
        }

        // ---------------- ① Lathe 旋转体 ----------------

        static int EnsureLatheMeshes()
        {
            EnsureFolder(PropsMeshesDir);
            int count = 0;
            count += EnsureMesh("erlenmeyer_flask", ErlenmeyerProfile(), 26, true, false);
            count += EnsureMesh("round_bottom_flask", RoundBottomProfile(), 26, true, false);
            count += EnsureMesh("test_tube", TestTubeProfile(), 22, true, false);
            count += EnsureMesh("separatory_funnel", SeparatoryFunnelProfile(), 26, true, false);
            count += EnsureMesh("graduated_cylinder", GraduatedCylinderProfile(), 24, true, false);
            count += EnsureMesh("beaker", BeakerProfile(), 26, true, false);
            count += EnsureMesh("burette", BuretteProfile(), 22, true, false);
            count += EnsureMesh("florence_flask", FlorenceProfile(), 26, true, false);
            count += EnsureMesh("evaporating_dish", EvaporatingDishProfile(), 26, true, false);
            return count;
        }

        static int EnsureMesh(string id, Vector2[] profile, int segments, bool closedBottom, bool closedTop)
        {
            string path = PropsMeshesDir + "/" + id + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return 1;
            Mesh mesh = BuildLatheMesh(id, profile, segments, closedBottom, closedTop);
            AssetDatabase.CreateAsset(mesh, path);
            return 1;
        }

        static Mesh BuildLatheMesh(string name, Vector2[] profile, int segments, bool closedBottom, bool closedTop)
        {
            int rings = profile.Length;
            var verts = new List<Vector3>(rings * segments + (closedBottom ? segments : 0) + (closedTop ? segments : 0));
            var uvs = new List<Vector2>(verts.Capacity);
            var tris = new List<int>(rings * segments * 6);

            for (int i = 0; i < rings; i++)
            {
                float y = profile[i].y;
                float r = Mathf.Max(0f, profile[i].x);
                for (int s = 0; s < segments; s++)
                {
                    float a = s / (float)segments * 2f * Mathf.PI;
                    verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                    uvs.Add(new Vector2(s / (float)segments, i / (float)(rings - 1)));
                }
            }

            for (int i = 0; i < rings - 1; i++)
            {
                for (int s = 0; s < segments; s++)
                {
                    int a = i * segments + s;
                    int b = i * segments + (s + 1) % segments;
                    int c = (i + 1) * segments + s;
                    int d = (i + 1) * segments + (s + 1) % segments;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            if (closedBottom)
            {
                int center = verts.Count;
                verts.Add(new Vector3(0f, profile[0].y, 0f));
                uvs.Add(new Vector2(0.5f, 0f));
                for (int s = 0; s < segments; s++)
                {
                    int a = s;
                    int b = (s + 1) % segments;
                    tris.Add(center); tris.Add(b); tris.Add(a);
                }
            }

            if (closedTop)
            {
                int center = verts.Count;
                verts.Add(new Vector3(0f, profile[rings - 1].y, 0f));
                uvs.Add(new Vector2(0.5f, 1f));
                int baseIdx = (rings - 1) * segments;
                for (int s = 0; s < segments; s++)
                {
                    int a = baseIdx + s;
                    int b = baseIdx + (s + 1) % segments;
                    tris.Add(center); tris.Add(a); tris.Add(b);
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Vector2[] ErlenmeyerProfile() => new[]
        {
            new Vector2(0.44f, 0f), new Vector2(0.44f, 0.05f), new Vector2(0.47f, 0.08f),
            new Vector2(0.47f, 0.58f), new Vector2(0.38f, 0.66f), new Vector2(0.26f, 0.76f),
            new Vector2(0.17f, 0.85f), new Vector2(0.13f, 0.92f), new Vector2(0.125f, 0.97f),
            new Vector2(0.15f, 1f)
        };

        static Vector2[] RoundBottomProfile() => new[]
        {
            new Vector2(0.02f, 0f), new Vector2(0.16f, 0.05f), new Vector2(0.28f, 0.15f),
            new Vector2(0.35f, 0.28f), new Vector2(0.36f, 0.40f), new Vector2(0.30f, 0.50f),
            new Vector2(0.20f, 0.56f), new Vector2(0.10f, 0.58f), new Vector2(0.075f, 0.64f),
            new Vector2(0.07f, 0.72f), new Vector2(0.085f, 0.74f)
        };

        static Vector2[] TestTubeProfile() => new[]
        {
            new Vector2(0.09f, 0f), new Vector2(0.13f, 0.015f), new Vector2(0.145f, 0.05f),
            new Vector2(0.145f, 0.86f), new Vector2(0.135f, 0.92f), new Vector2(0.155f, 0.96f)
        };

        static Vector2[] SeparatoryFunnelProfile() => new[]
        {
            new Vector2(0f, 0f), new Vector2(0.09f, 0.04f), new Vector2(0.19f, 0.14f),
            new Vector2(0.25f, 0.27f), new Vector2(0.25f, 0.40f), new Vector2(0.17f, 0.48f),
            new Vector2(0.12f, 0.52f), new Vector2(0.10f, 0.60f), new Vector2(0.075f, 0.72f),
            new Vector2(0.065f, 0.80f), new Vector2(0.075f, 0.82f)
        };

        static Vector2[] GraduatedCylinderProfile() => new[]
        {
            new Vector2(0.30f, 0f), new Vector2(0.34f, 0.015f), new Vector2(0.35f, 0.03f),
            new Vector2(0.35f, 0.86f), new Vector2(0.31f, 0.90f), new Vector2(0.33f, 0.96f),
            new Vector2(0.345f, 1f)
        };

        static Vector2[] BeakerProfile() => new[]
        {
            new Vector2(0.30f, 0f), new Vector2(0.35f, 0.02f), new Vector2(0.35f, 0.90f),
            new Vector2(0.33f, 0.94f), new Vector2(0.38f, 0.99f), new Vector2(0.38f, 1f)
        };

        static Vector2[] BuretteProfile() => new[]
        {
            new Vector2(0f, 0f), new Vector2(0.055f, 0.02f), new Vector2(0.075f, 0.08f),
            new Vector2(0.075f, 0.30f), new Vector2(0.07f, 0.86f), new Vector2(0.065f, 0.92f),
            new Vector2(0.07f, 0.95f)
        };

        static Vector2[] FlorenceProfile() => new[]
        {
            new Vector2(0.26f, 0f), new Vector2(0.33f, 0.05f), new Vector2(0.36f, 0.18f),
            new Vector2(0.35f, 0.32f), new Vector2(0.26f, 0.40f), new Vector2(0.15f, 0.44f),
            new Vector2(0.105f, 0.47f), new Vector2(0.095f, 0.66f), new Vector2(0.10f, 0.70f)
        };

        static Vector2[] EvaporatingDishProfile() => new[]
        {
            new Vector2(0.10f, 0f), new Vector2(0.24f, 0.03f), new Vector2(0.36f, 0.11f),
            new Vector2(0.41f, 0.20f), new Vector2(0.44f, 0.22f), new Vector2(0.44f, 0.24f)
        };

        // ---------------- ② 器皿 prefab ----------------

        static int EnsureGlasswarePrefabs()
        {
            EnsureFolder(PropsPrefabsDir);
            Material glass = AssetDatabase.LoadAssetAtPath<Material>(GlassMaterialPath);
            if (glass == null) return 0;
            int count = 0;
            count += EnsureGlasswarePrefab("erlenmeyer_flask", glass, new Vector3(0.24f, 0.24f, 0.24f));
            count += EnsureGlasswarePrefab("round_bottom_flask", glass, new Vector3(0.26f, 0.26f, 0.26f));
            count += EnsureGlasswarePrefab("test_tube", glass, new Vector3(0.17f, 0.17f, 0.17f));
            count += EnsureGlasswarePrefab("separatory_funnel", glass, new Vector3(0.20f, 0.20f, 0.20f));
            count += EnsureGlasswarePrefab("graduated_cylinder", glass, new Vector3(0.22f, 0.22f, 0.22f));
            count += EnsureGlasswarePrefab("beaker", glass, new Vector3(0.26f, 0.26f, 0.26f));
            count += EnsureGlasswarePrefab("burette", glass, new Vector3(0.14f, 0.14f, 0.14f));
            count += EnsureGlasswarePrefab("florence_flask", glass, new Vector3(0.22f, 0.22f, 0.22f));
            count += EnsureGlasswarePrefab("evaporating_dish", glass, new Vector3(0.24f, 0.24f, 0.24f));
            return count;
        }

        static int EnsureGlasswarePrefab(string id, Material glass, Vector3 scale)
        {
            string prefabPath = PropsPrefabsDir + "/" + id + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return 1;

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(PropsMeshesDir + "/" + id + ".asset");
            if (mesh == null) return 0;

            var go = new GameObject("ChemVR Prop " + id);
            go.transform.localScale = scale;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = glass;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return 1;
        }

        // ---------------- ③ 器皿场景实例 ----------------

        static int InstantiateGlassware()
        {
            int count = 0;
            Vector3 center = TableCenter();
            var placements = new[]
            {
                new { id = "erlenmeyer_flask", name = "ChemVR Glassware Erlenmeyer", pos = center + new Vector3(-0.62f, 0.10f, -0.05f) },
                new { id = "test_tube", name = "ChemVR Glassware Test Tube", pos = center + new Vector3(-0.42f, 0.085f, -0.05f) },
                new { id = "round_bottom_flask", name = "ChemVR Glassware Round Flask", pos = center + new Vector3(0.42f, 0.09f, -0.05f) },
                new { id = "separatory_funnel", name = "ChemVR Glassware Funnel", pos = center + new Vector3(0.62f, 0.10f, -0.05f) },
                new { id = "graduated_cylinder", name = "ChemVR Glassware Cylinder", pos = center + new Vector3(0.78f, 0.085f, -0.05f) },
                new { id = "beaker", name = "ChemVR Glassware Beaker", pos = center + new Vector3(-0.68f, 0.09f, 0.18f) },
                new { id = "florence_flask", name = "ChemVR Glassware Florence", pos = center + new Vector3(-0.44f, 0.085f, 0.18f) },
                new { id = "burette", name = "ChemVR Glassware Burette", pos = center + new Vector3(0.44f, 0.08f, 0.18f) },
                new { id = "evaporating_dish", name = "ChemVR Glassware Dish", pos = center + new Vector3(0.68f, 0.085f, 0.18f) }
            };
            foreach (var placement in placements)
            {
                if (GameObject.Find(placement.name) != null) { count++; continue; }
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PropsPrefabsDir + "/" + placement.id + ".prefab");
                if (prefab == null) continue;
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.name = placement.name;
                instance.transform.position = placement.pos;
                count++;
            }
            return count;
        }

        static int GlasswareInstanceCount()
        {
            int count = 0;
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>(true))
            {
                if (t != null && t.gameObject != null && t.gameObject.name.StartsWith("ChemVR Glassware", StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        // ---------------- ④ 助教 + 安全器材 ----------------

        static int EnsureAssistantAndProps()
        {
            int count = 0;
            Vector3 center = TableCenter();

            // 助教
            if (GameObject.Find("ChemVR Lab Assistant") == null)
            {
                GameObject assistant = BuildAssistant();
                assistant.transform.position = center + new Vector3(0f, 0.02f, 0.82f);
                assistant.AddComponent<ChemVRAssistantIdle>();
                count++;
            }

            // 灭火器（桌面左后方）
            if (GameObject.Find("ChemVR Fire Extinguisher") == null)
            {
                GameObject extinguisher = BuildFireExtinguisher();
                extinguisher.transform.position = center + new Vector3(-1.45f, 0.04f, 0.9f);
                count++;
            }

            // 洗眼器（桌面右后方）
            if (GameObject.Find("ChemVR Eye Wash Station") == null)
            {
                GameObject eyeWash = BuildEyeWash();
                eyeWash.transform.position = center + new Vector3(1.45f, 0.02f, 0.9f);
                count++;
            }

            // 急救箱（数据墙右侧）
            if (GameObject.Find("ChemVR First Aid Kit") == null)
            {
                GameObject kit = BuildFirstAidKit();
                kit.transform.position = center + new Vector3(1.35f, 0.72f, 1.12f);
                count++;
            }

            return count;
        }

        static Vector3 TableCenter()
        {
            GameObject table = GameObject.Find("Runtime Interactive Lab Table");
            return table != null ? table.transform.position : new Vector3(0f, 0.8f, 1.45f);
        }

        static int EnsureAtmosphereHub()
        {
            const string hubName = "ChemVR Atmosphere Hub";
            if (GameObject.Find(hubName) != null) return 1;

            var hub = new GameObject(hubName);
            Vector3 center = TableCenter();
            hub.transform.position = center + new Vector3(0f, 0.42f, 0.10f);
            hub.AddComponent<ChemVRReactionAtmosphere>();
            return 1;
        }

        // ---------------- ④ 教学标识系统（国赛教学维度：器皿/安全器材 TMP 标签） ----------------

        static int EnsureTeachingLabels()
        {
            int count = 0;
            var glassNames = new Dictionary<string, string>
            {
                { "Erlenmeyer", "锥形瓶 Erlenmeyer Flask" },
                { "Test Tube", "试管 Test Tube" },
                { "Round Flask", "圆底烧瓶 Round-bottom Flask" },
                { "Funnel", "分液漏斗 Separatory Funnel" },
                { "Cylinder", "量筒 Graduated Cylinder" },
                { "Beaker", "烧杯 Beaker" },
                { "Burette", "滴定管 Burette" },
                { "Florence", "平底烧瓶 Florence Flask" },
                { "Dish", "蒸发皿 Evaporating Dish" }
            };
            foreach (var go in UnityEngine.Object.FindObjectsOfType<GameObject>(true))
            {
                if (go == null || !go.name.StartsWith("ChemVR Glassware ")) continue;
                foreach (var kv in glassNames)
                {
                    if (!go.name.Contains(kv.Key)) continue;
                    if (EnsureLabel(go, go.name + " Label", kv.Value, 0.5f * go.transform.localScale.y + 0.07f)) count++;
                    break;
                }
            }

            var safety = new[]
            {
                new { Name = "ChemVR Fire Extinguisher", Text = "灭火器 FIRE EXTINGUISHER", Y = 0.55f },
                new { Name = "ChemVR Eye Wash Station", Text = "洗眼器 EYE WASH STATION", Y = 0.45f },
                new { Name = "ChemVR First Aid Kit", Text = "急救箱 FIRST AID KIT", Y = 0.40f }
            };
            foreach (var s in safety)
            {
                GameObject go = GameObject.Find(s.Name);
                if (go == null) continue;
                if (EnsureLabel(go, s.Name + " Label", s.Text, s.Y)) count++;
            }
            return count;
        }

        static bool EnsureLabel(GameObject host, string labelName, string text, float localY)
        {
            if (host == null) return false;
            if (host.transform.Find(labelName) != null) return false;

            var go = new GameObject(labelName);
            go.transform.SetParent(host.transform, false);
            go.transform.localPosition = new Vector3(0f, localY, 0f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.fontSize = 0.034f;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.55f, 0.95f, 1f, 0.82f);
            tmp.enableWordWrapping = false;
            tmp.text = text;
            return true;
        }

        static GameObject BuildAssistant()
        {
            var root = new GameObject("ChemVR Lab Assistant");

            // 腿
            CreateCapsule(root.transform, "Left Leg", new Vector3(-0.06f, 0.42f, 0f), new Vector3(0.09f, 0.42f, 0.09f), WhiteMaterial(0.9f));
            CreateCapsule(root.transform, "Right Leg", new Vector3(0.06f, 0.42f, 0f), new Vector3(0.09f, 0.42f, 0.09f), WhiteMaterial(0.9f));
            // 躯干（白大褂）
            CreateCapsule(root.transform, "Torso", new Vector3(0f, 0.82f, 0f), new Vector3(0.26f, 0.34f, 0.17f), WhiteMaterial(0.96f));
            // 腰带
            CreateCube(root.transform, "Belt", new Vector3(0f, 0.62f, 0f), new Vector3(0.28f, 0.03f, 0.19f), CyanGlowMaterial());
            // 胸牌
            CreateCube(root.transform, "Badge", new Vector3(0f, 0.92f, 0.10f), new Vector3(0.10f, 0.05f, 0.01f), CyanGlowMaterial());
            // 手臂
            Transform leftArm = CreateCapsule(root.transform, "Left Arm", new Vector3(-0.20f, 0.92f, 0f), new Vector3(0.05f, 0.30f, 0.05f), LightCyanMaterial());
            Transform rightArm = CreateCapsule(root.transform, "Right Arm", new Vector3(0.20f, 0.92f, 0f), new Vector3(0.05f, 0.30f, 0.05f), LightCyanMaterial());
            leftArm.localRotation = Quaternion.Euler(24f, 0f, 14f);
            rightArm.localRotation = Quaternion.Euler(30f, 0f, -16f);
            // 手
            CreateSphere(root.transform, "Left Hand", new Vector3(-0.30f, 0.72f, 0.05f), 0.035f, WhiteMaterial(1f));
            CreateSphere(root.transform, "Right Hand", new Vector3(0.28f, 0.68f, 0.05f), 0.035f, WhiteMaterial(1f));
            // 头
            CreateSphere(root.transform, "Head", new Vector3(0f, 1.28f, 0f), 0.075f, WhiteMaterial(0.96f));
            // 护目镜
            CreateCube(root.transform, "Goggles Left", new Vector3(-0.045f, 1.30f, 0.065f), new Vector3(0.045f, 0.03f, 0.015f), CyanGlowMaterial());
            CreateCube(root.transform, "Goggles Right", new Vector3(0.045f, 1.30f, 0.065f), new Vector3(0.045f, 0.03f, 0.015f), CyanGlowMaterial());
            // 护目镜带
            CreateCube(root.transform, "Goggle Strap", new Vector3(0f, 1.32f, -0.055f), new Vector3(0.16f, 0.015f, 0.015f), CyanGlowMaterial());
            // 白帽
            CreateSphere(root.transform, "Cap", new Vector3(0f, 1.37f, 0f), 0.08f, WhiteMaterial(0.97f));

            return root;
        }

        static Transform CreateCapsule(Transform parent, string name, Vector3 pos, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static Transform CreateCube(Transform parent, string name, Vector3 pos, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static Transform CreateSphere(Transform parent, string name, Vector3 pos, float radius, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(radius * 2f, radius * 2f, radius * 2f);
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static Material WhiteMaterial(float glossiness)
        {
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { name = "ChemVR Prop White" };
            mat.color = new Color(0.92f, 0.94f, 0.95f, 1f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", glossiness);
            return mat;
        }

        static Material LightCyanMaterial()
        {
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { name = "ChemVR Prop Light Cyan" };
            mat.color = new Color(0.72f, 0.9f, 0.95f, 1f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.7f);
            return mat;
        }

        static Material CyanGlowMaterial()
        {
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            var mat = new Material(shader) { name = "ChemVR Prop Glow" };
            mat.color = new Color(0.2f, 0.85f, 0.95f, 1f);
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(0.15f, 0.95f, 1f, 1f) * 1.5f);
            }
            return mat;
        }

        static GameObject BuildFireExtinguisher()
        {
            var root = new GameObject("ChemVR Fire Extinguisher");
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");

            var redMat = new Material(shader) { name = "ChemVR Extinguisher Red" };
            redMat.color = new Color(0.85f, 0.15f, 0.12f, 1f);
            if (redMat.HasProperty("_Glossiness")) redMat.SetFloat("_Glossiness", 0.55f);

            var darkMat = new Material(shader) { name = "ChemVR Extinguisher Dark" };
            darkMat.color = new Color(0.16f, 0.17f, 0.18f, 1f);

            CreateCylinder(root.transform, "Body", new Vector3(0f, 0.32f, 0f), new Vector3(0.11f, 0.32f, 0.11f), redMat);
            CreateCylinder(root.transform, "Neck", new Vector3(0f, 0.66f, 0f), new Vector3(0.06f, 0.05f, 0.06f), darkMat);
            CreateCylinder(root.transform, "Handle", new Vector3(0.02f, 0.73f, 0f), new Vector3(0.02f, 0.04f, 0.03f), darkMat);
            CreateCube(root.transform, "Label", new Vector3(0f, 0.40f, 0.055f), new Vector3(0.06f, 0.09f, 0.005f), WhiteMaterial(0.3f));
            return root;
        }

        static GameObject BuildEyeWash()
        {
            var root = new GameObject("ChemVR Eye Wash Station");
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            var cyanMat = new Material(shader) { name = "ChemVR Eyewash Cyan" };
            cyanMat.color = new Color(0.45f, 0.82f, 0.88f, 1f);
            if (cyanMat.HasProperty("_Glossiness")) cyanMat.SetFloat("_Glossiness", 0.5f);
            var whiteMat = WhiteMaterial(0.4f);

            CreateCube(root.transform, "Basin", new Vector3(0f, 0.55f, 0f), new Vector3(0.34f, 0.10f, 0.22f), whiteMat);
            CreateCylinder(root.transform, "Pipe", new Vector3(0f, 0.75f, 0f), new Vector3(0.035f, 0.18f, 0.035f), cyanMat);
            CreateCube(root.transform, "Head L", new Vector3(-0.12f, 0.86f, 0f), new Vector3(0.04f, 0.10f, 0.04f), cyanMat);
            CreateCube(root.transform, "Head R", new Vector3(0.12f, 0.86f, 0f), new Vector3(0.04f, 0.10f, 0.04f), cyanMat);
            return root;
        }

        static GameObject BuildFirstAidKit()
        {
            var root = new GameObject("ChemVR First Aid Kit");
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Color");
            var whiteMat = WhiteMaterial(0.35f);
            var redMat = new Material(shader) { name = "ChemVR FirstAid Red" };
            redMat.color = new Color(0.82f, 0.12f, 0.12f, 1f);

            CreateCube(root.transform, "Box", new Vector3(0f, 0.04f, 0f), new Vector3(0.30f, 0.08f, 0.16f), whiteMat);
            CreateCube(root.transform, "Cross V", new Vector3(0f, 0.04f, 0.081f), new Vector3(0.05f, 0.05f, 0.002f), redMat);
            CreateCube(root.transform, "Cross H", new Vector3(0f, 0.04f, 0.081f), new Vector3(0.08f, 0.03f, 0.002f), redMat);
            return root;
        }

        static Transform CreateCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var collider = go.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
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
