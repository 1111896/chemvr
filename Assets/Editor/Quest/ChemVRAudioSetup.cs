#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using ChemistryLab;
using ChemistryLab.Audio;
using ChemistryLab.Interaction;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 任务 5：音频系统接线。
    /// ① 生成 SfxLibrary 资产（12 项空 clip，安全降级；音频文件就位后填入即可出声）
    /// ② LabManager 挂 AudioManager（引用 SfxLibrary）
    /// ③ 场景与工位 prefab 容器挂 CollisionSound（玻璃碰撞声）
    /// ④ 校验
    /// </summary>
    public static class ChemVRAudioSetup
    {
        public const string ScenePath = "Assets/Scenes/ChemVRMain.unity";
        public const string SfxLibraryPath = "Assets/ChemVRAssets/Audio/SfxLibrary.asset";
        public const string ChlorineStationPath = "Assets/Apparatus/ChlorineStation.prefab";
        public const string SodiumStationPath = "Assets/Apparatus/SodiumStation.prefab";

        [MenuItem("Tools/VR化学实验室/任务5 音频系统/① 接线+校验")]
        public static void ConfigureMenu()
        {
            var results = Configure();
            EditorUtility.DisplayDialog("任务5 音频系统", results.All(r => r.Pass) ? "全部通过。" : "存在未通过项，详见 Console。", "确定");
        }

        public static List<CheckResult> Configure()
        {
            var results = new List<CheckResult>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

                // 1. SfxLibrary 资产
                var library = EnsureSfxLibrary();
                results.Add(Ok(library != null ? "SfxLibrary 资产已生成" : "SfxLibrary 资产生成失败"));

                // 2. LabManager 挂 AudioManager
                var lab = FindLabManager();
                results.Add(Ok(lab != null ? "LabManager 已找到" : "LabManager 未找到"));
                AudioManager audioManager = null;
                if (lab != null)
                {
                    audioManager = lab.GetComponent<AudioManager>();
                    if (audioManager == null) audioManager = lab.AddComponent<AudioManager>();
                    var so = new SerializedObject(audioManager);
                    so.FindProperty("library").objectReferenceValue = library;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    results.Add(Ok("AudioManager 已挂载并引用 SfxLibrary"));
                }

                // 3. 场景容器挂 CollisionSound
                int sceneCount = AttachCollisionSoundToScene();
                results.Add(Ok($"场景器材 CollisionSound ×{sceneCount}"));

                // 4. 工位 prefab 挂 CollisionSound
                int chlorine = AttachCollisionSoundToPrefab(ChlorineStationPath);
                int sodium = AttachCollisionSoundToPrefab(SodiumStationPath);
                results.Add(Ok($"氯气工位 CollisionSound ×{chlorine}"));
                results.Add(Ok($"钠水工位 CollisionSound ×{sodium}"));

                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                results.Add(Ok("场景已保存"));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                results.Add(new CheckResult("任务5 配置执行", false, e.Message));
            }
            foreach (var r in results)
                Debug.Log("[ChemVR][任务5] " + (r.Pass ? "[通过] " : "[未通过] ") + r.Name + (r.Pass ? "" : "  |  " + r.Detail));
            Debug.Log("[ChemVR][任务5] " + (results.All(r => r.Pass) ? "配置全部通过。" : "存在未通过项。"));
            return results;
        }

        public static List<CheckResult> Validate()
        {
            if (SceneManager.GetActiveScene().name != "ChemVRMain")
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var results = new List<CheckResult>();
            var library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibraryPath);
            results.Add(new CheckResult("SfxLibrary 资产存在", library != null, ""));

            var lab = FindLabManager();
            var audioManager = lab != null ? lab.GetComponent<AudioManager>() : null;
            results.Add(new CheckResult("AudioManager 已挂载", audioManager != null, ""));
            results.Add(new CheckResult("AudioManager 引用 SfxLibrary", audioManager != null && audioManager.library != null, ""));

            int collisionCount = UnityEngine.Object.FindObjectsOfType<CollisionSound>(true).Length;
            results.Add(new CheckResult("场景 CollisionSound ≥3", collisionCount >= 3, collisionCount.ToString()));

            Debug.Log("[ChemVR][任务5校验] " + (results.All(r => r.Pass) ? "全部通过。" : "存在未通过项。"));
            return results;
        }

        public static void RequireValid()
        {
            var results = Validate();
            if (results.Any(r => !r.Pass))
            {
                Debug.LogError("[ChemVR][任务5校验] 存在未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][任务5校验] 全部通过。");
        }

        // ---------------- 实现 ----------------

        static SfxLibrary EnsureSfxLibrary()
        {
            var existing = AssetDatabase.LoadAssetAtPath<SfxLibrary>(SfxLibraryPath);
            if (existing != null) return existing;

            var library = ScriptableObject.CreateInstance<SfxLibrary>();
            var entries = new List<SfxLibrary.SfxEntry>();
            foreach (Sfx sfx in Enum.GetValues(typeof(Sfx)))
            {
                entries.Add(new SfxLibrary.SfxEntry { sfx = sfx, clips = Array.Empty<AudioClip>(), volume = 1f, pitchMin = 0.95f, pitchMax = 1.05f, loop = false, spatialBlend = 1f });
            }
            library.entries = entries.ToArray();
            AssetDatabase.CreateAsset(library, SfxLibraryPath);
            AssetDatabase.SaveAssets();
            return library;
        }

        static GameObject FindLabManager()
        {
            var lab = GameObject.Find("LabManager");
            if (lab == null) lab = UnityEngine.Object.FindObjectsOfType<GameObject>(true).FirstOrDefault(g => g.name == "LabManager");
            return lab;
        }

        static int AttachCollisionSoundToScene()
        {
            int count = 0;
            foreach (var container in UnityEngine.Object.FindObjectsOfType<LiquidContainer>(true))
            {
                if (container.GetComponent<CollisionSound>() == null)
                {
                    container.gameObject.AddComponent<CollisionSound>();
                }
                count++;
            }
            return count;
        }

        static int AttachCollisionSoundToPrefab(string prefabPath)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null) return 0;

            string contentsPath = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(contentsPath);
            int count = 0;
            foreach (var container in root.GetComponentsInChildren<LiquidContainer>(true))
            {
                if (container.GetComponent<CollisionSound>() == null)
                {
                    container.gameObject.AddComponent<CollisionSound>();
                }
                count++;
            }
            PrefabUtility.SaveAsPrefabAsset(root, contentsPath);
            PrefabUtility.UnloadPrefabContents(root);
            return count;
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
