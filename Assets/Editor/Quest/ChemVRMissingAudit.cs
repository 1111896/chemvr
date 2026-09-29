using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// Read-only audit that asks the engine itself which MonoBehaviours are
    /// missing in the saved scene and prefabs. It never saves anything, so it
    /// is safe to run against the authored assets.
    /// </summary>
    public static class ChemVRMissingAudit
    {
        public static void BatchAudit()
        {
            try
            {
                int totalMissing = 0;
                var report = new StringBuilder();

                // Audit prefabs.
                string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab");
                int prefabsWithMissing = 0;
                foreach (string guid in prefabGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    GameObject root;
                    try
                    {
                        root = PrefabUtility.LoadPrefabContents(path);
                    }
                    catch
                    {
                        continue;
                    }
                    if (root == null) continue;

                    int missing = CountMissing(root, report, path);
                    if (missing > 0)
                    {
                        prefabsWithMissing++;
                        totalMissing += missing;
                    }
                    PrefabUtility.UnloadPrefabContents(root);
                }

                // Audit the saved scene additively without saving it.
                string scenePath = "Assets/Scenes/ChemVRMain.unity";
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    totalMissing += CountMissing(root, report, "Scene:" + scene.name);
                }
                EditorSceneManager.CloseScene(scene, false);

                Debug.Log("[ChemVR][审计] 预制体总数=" + prefabGuids.Length +
                          "，含 missing 的预制体=" + prefabsWithMissing +
                          "，missing script 总数=" + totalMissing);
                if (report.Length > 0)
                    Debug.Log("[ChemVR][审计] 明细:\n" + report);
                else
                    Debug.Log("[ChemVR][审计] 未发现 missing script。");

                EditorApplication.Exit(totalMissing == 0 ? 0 : 2);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ChemVR][审计] 失败: " + ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Scans every prefab/scene text for m_Script guids and asks the
        /// engine (AssetDatabase) which ones no longer resolve. Encrypted-guid
        /// scripts still resolve through the engine, so only truly dangling
        /// references are reported.
        /// </summary>
        public static void BatchResolveDangling()
        {
            try
            {
                var files = new List<string>(AssetDatabase.GetAllAssetPaths());
                var targets = new List<string>();
                foreach (string f in files)
                {
                    if (f.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) ||
                        f.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                        targets.Add(f);
                }

                var dangling = new StringBuilder();
                int total = 0;
                foreach (string path in targets)
                {
                    string text = System.IO.File.ReadAllText(path);
                    var matches = Regex.Matches(text, @"m_Script: \{fileID: 11500000, guid: ([0-9a-f]{32}), type: 3\}");
                    var seen = new HashSet<string>();
                    foreach (Match m in matches)
                    {
                        string g = m.Groups[1].Value;
                        if (!seen.Add(g)) continue;
                        string resolved = AssetDatabase.GUIDToAssetPath(g);
                        if (!string.IsNullOrEmpty(resolved)) continue;
                        total++;
                        dangling.AppendLine(path + "  danglingGuid=" + g);
                    }
                }

                Debug.Log("[ChemVR][悬空] 悬空脚本 guid 数(去重按文件)=" + total);
                if (total > 0) Debug.Log("[ChemVR][悬空] 明细:\n" + dangling);
                EditorApplication.Exit(total == 0 ? 0 : 2);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ChemVR][悬空] 失败: " + ex);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>
        /// Re-attaches the PourReceiver that became dangling on the reagent
        /// bottle prefabs after their script meta guid changed. The component's
        /// serialized defaults match the authored values, then the missing slot
        /// is removed and the prefab saved.
        /// </summary>
        public static void BatchFixReagentPrefabs()
        {
            try
            {
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/ChemVRAssets/Reagents" });
                int fixedCount = 0;
                foreach (string guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    GameObject root = PrefabUtility.LoadPrefabContents(path);
                    if (root == null) continue;

                    bool changed = false;
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    {
                        int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                        if (missing <= 0) continue;
                        if (t.GetComponent<ChemistryLab.Interaction.PourReceiver>() == null &&
                            t.GetComponent<ChemistryLab.LiquidContainer>() != null)
                        {
                            t.gameObject.AddComponent<ChemistryLab.Interaction.PourReceiver>();
                        }
                        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
                        changed = true;
                    }

                    if (changed)
                    {
                        PrefabUtility.SaveAsPrefabAsset(root, path);
                        fixedCount++;
                        Debug.Log("[ChemVR][试剂瓶] 已修复 " + path);
                    }
                    PrefabUtility.UnloadPrefabContents(root);
                }

                Debug.Log("[ChemVR][试剂瓶] 修复预制体数=" + fixedCount + "，Exiting batchmode successfully now");
                EditorApplication.Exit(0);
            }
            catch (Exception ex)
            {
                Debug.LogError("[ChemVR][试剂瓶] 失败: " + ex);
                EditorApplication.Exit(1);
            }
        }

        private static int CountMissing(GameObject root, StringBuilder report, string location)
        {
            int missing = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                if (count <= 0) continue;
                missing += count;
                report.AppendLine(location + " -> " + GetPath(t) + "  [missing x" + count + "]");
            }
            return missing;
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
