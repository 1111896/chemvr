#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ChemistryLab.EditorTools
{
    /// <summary>
    /// 一键修复：meta GUID 修复后（见 scripts/repair-meta-guids.ps1），
    /// 串行重跑各配置器，把因 GUID 损坏丢失的功能组件重新挂回场景与工位预制体。
    /// 顺序：器材工位 → 倾倒(PourReceiver/清洁布) → 音频 → 裸手 → Shader/VFX。
    /// </summary>
    public static class ChemVRRepairAll
    {
        [MenuItem("Tools/VR化学实验室/0. 一键修复全部（重挂组件）")]
        public static void RunAllMenu()
        {
            int failures = RunAll();
            EditorUtility.DisplayDialog("ChemVR 一键修复",
                failures == 0 ? "全部组件已重挂并通过。" : $"存在 {failures} 个未通过项，详见 Console。",
                "确定");
        }

        /// <summary>供批处理/菜单调用，返回未通过项总数。</summary>
        public static int RunAll()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var stages = new List<KeyValuePair<string, IList>>
            {
                new KeyValuePair<string, IList>("任务3 器材工位", ChemVRApparatusSetup.Configure()),
                new KeyValuePair<string, IList>("任务4 倾倒系统", ChemVRPourSetup.Configure()),
                new KeyValuePair<string, IList>("任务5 音频系统", ChemVRAudioSetup.Configure()),
                new KeyValuePair<string, IList>("任务7 裸手追踪", ChemVRHandsSetup.Configure()),
                new KeyValuePair<string, IList>("任务6 Shader/VFX", ChemVRShaderSetup.Configure())
            };

            int failures = 0;
            foreach (var stage in stages)
            {
                int stageFailures = 0;
                foreach (var item in stage.Value)
                {
                    var field = item.GetType().GetField("Pass");
                    bool pass = field != null && (bool)field.GetValue(item);
                    if (!pass) stageFailures++;
                }
                failures += stageFailures;
                Debug.Log("[ChemVR][一键修复] " + stage.Key + (stageFailures == 0 ? " 完成。" : $" 有 {stageFailures} 个未通过项。"));
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[ChemVR][一键修复] " + (failures == 0 ? "全部通过。" : $"存在 {failures} 个未通过项。"));
            return failures;
        }

        /// <summary>批处理入口：重挂全部组件，存在未通过项时以退出码 1 终止。</summary>
        public static void BatchRunAll()
        {
            int failures = RunAll();
            if (failures > 0)
            {
                Debug.LogError($"[ChemVR][一键修复] {failures} 个未通过项，终止。");
                EditorApplication.Exit(1);
            }
            Debug.Log("[ChemVR][一键修复] Exiting batchmode successfully now");
            EditorApplication.Exit(0);
        }
    }
}
#endif
