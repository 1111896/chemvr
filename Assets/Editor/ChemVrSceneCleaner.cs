using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ChemVR 场景视觉统一清理器（做减法）。
/// 仅当项目根存在 clean.flag 时，在编辑器加载后执行一次，然后删除 flag 并保存场景。
/// 职责：
///  1) 灯光统一：只保留 1 盏主方向光（带软阴影）+ 1 盏弱冷色轮廓补光；
///     禁用其余实时方向光/聚光灯；ChemVR 顶灯转为烘焙；保留资源包烘焙 Area Light。
///  2) 修正错误材质（桌子被赋成 water）。
///  3) 统一环境基调（环境光、雾、反射），消除发白/过曝。/// 输出 clean_report.txt。
/// </summary>
[InitializeOnLoad]
public static class ChemVrSceneCleaner
{
    private static int _frames;

    static ChemVrSceneCleaner()
    {
        _frames = 0;
        EditorApplication.update += WaitAndRun;
    }

    private static void WaitAndRun()
    {
        _frames++;
        // 等待场景与编译完全就绪（约30帧）
        if (_frames < 30) return;
        EditorApplication.update -= WaitAndRun;

        string root = Directory.GetParent(Application.dataPath).FullName;
        string flag = Path.Combine(root, "clean.flag");
        if (!File.Exists(flag)) return;
        try { File.Delete(flag); } catch { }
        Run(root);
    }

    private static void Run(string root)
    {
        var rep = new StringBuilder();
        rep.AppendLine("ChemVR 场景视觉统一报告");
        rep.AppendLine();

        // ---------- 1. 灯光统一 ----------
        var lights = Object.FindObjectsOfType<Light>(true);
        Light keptKey = null;
        Light keptRim = null;
        int disabledRealtime = 0;
        int convertedBaked = 0;

        foreach (var l in lights)
        {
            string n = l.gameObject.name;

            // 主方向光：优先 Polish Main Light
            if (n.Contains("Polish Main Light"))
            {
                keptKey = l;
                continue;
            }
            // 轮廓补光：Polish Rim Light（保留并调弱）
            if (n.Contains("Polish Rim Light"))
            {
                keptRim = l;
                continue;
            }
            // 其它方向光（Polish Fill 等）：禁用
            if (l.type == LightType.Directional)
            {
                l.gameObject.SetActive(false);
                disabledRealtime++;
                rep.AppendLine($"禁用多余方向光: {n}");
                continue;
            }
            // 实时聚光灯：全部禁用（室内照明由烘焙 Area Light 提供）
            if (l.type == LightType.Spot && l.lightmapBakeType == LightmapBakeType.Realtime)
            {
                l.gameObject.SetActive(false);
                disabledRealtime++;
                rep.AppendLine($"禁用实时聚光灯: {n} (原强度 {l.intensity:F2})");
                continue;
            }
            // ChemVR 实时顶灯：转为烘焙
            if (n.Contains("ChemVR Ceiling Light") && l.lightmapBakeType == LightmapBakeType.Realtime)
            {
                l.lightmapBakeType = LightmapBakeType.Baked;
                convertedBaked++;
                rep.AppendLine($"顶灯转烘焙: {n}");
                continue;
            }

        }

        // 配置唯一主方向光
        if (keptKey == null)
        {
            // 没有则创建
            var go = new GameObject("ChemVR Key Light");
            keptKey = go.AddComponent<Light>();
            keptKey.type = LightType.Directional;
        }
        keptKey.gameObject.SetActive(true);
        keptKey.lightmapBakeType = LightmapBakeType.Mixed;
        keptKey.color = new Color(1.00f, 0.965f, 0.90f);
        keptKey.intensity = 1.18f;
        keptKey.shadows = LightShadows.Soft;
        keptKey.shadowStrength = 0.85f;
        keptKey.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
        rep.AppendLine("主方向光已配置: 暖白 intensity1.18 软阴影 角度(52,-38)");

        // 配置弱冷色轮廓补光
        if (keptRim != null)
        {
            keptRim.gameObject.SetActive(true);
            keptRim.lightmapBakeType = LightmapBakeType.Realtime;
            keptRim.color = new Color(0.42f, 0.78f, 1.00f);
            keptRim.intensity = 0.32f;
            keptRim.shadows = LightShadows.None;
            keptRim.transform.rotation = Quaternion.Euler(18f, 120f, 0f);
            rep.AppendLine("轮廓补光已配置: 冷蓝 intensity0.32");
        }

        // ---------- 2. 修正错误材质 ----------
        Material wood = FindMat("Laboratory03_Wood_BaseMap");
        var renderers = Object.FindObjectsOfType<MeshRenderer>(true);
        int fixedMats = 0;
        foreach (var r in renderers)
        {
            if (!r.gameObject.name.ToLower().Contains("table") &&
                !Hier(r.transform).Contains("table with drawers")) continue;
            var shared = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < shared.Length; i++)
            {
                if (shared[i] != null && shared[i].name.ToLower() == "water")
                {
                    if (wood != null) { shared[i] = wood; changed = true; }
                }
            }
            if (changed) { r.sharedMaterials = shared; fixedMats++; rep.AppendLine($"修正桌子材质: {Hier(r.transform)}"); }
        }

        // ---------- 3. 环境基调 ----------
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.37f, 0.44f); // 冷灰，压平发白
        RenderSettings.ambientIntensity = 1.0f;
        RenderSettings.fog = false;
        // 适度降低默认反射强度，避免台面/地面死白高光
        RenderSettings.reflectionIntensity = 0.55f;
        rep.AppendLine("环境基调: Flat 冷灰环境光, 反射强度0.55（消除发白/过曝）");

        // 统计
        var after = Object.FindObjectsOfType<Light>(true);
        int realtimeNow = 0;
        foreach (var l in after)
            if (l.gameObject.activeInHierarchy && l.lightmapBakeType == LightmapBakeType.Realtime) realtimeNow++;
        rep.AppendLine();
        rep.AppendLine($"结果: 禁用实时灯 {disabledRealtime}, 顶灯转烘焙 {convertedBaked}, 修材质 {fixedMats}");
        rep.AppendLine($"当前活动实时灯: {realtimeNow}（主光为Mixed，补光1）");

        // ---------- 保存场景 ----------
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveOpenScenes();
        rep.AppendLine($"场景已保存: {saved}");

        File.WriteAllText(Path.Combine(root, "clean_report.txt"), rep.ToString());
        Debug.Log("[ChemVrSceneCleaner] 完成，见 clean_report.txt");
    }

    private static Material FindMat(string name)
    {
        string[] guids = AssetDatabase.FindAssets(name + " t:Material");
        foreach (var g in guids)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m != null && m.name == name) return m;
        }
        return null;
    }

    private static string Hier(Transform t)
    {
        var parts = new System.Collections.Generic.List<string>();
        while (t != null) { parts.Add(t.name); t = t.parent; }
        parts.Reverse();
        return string.Join("/", parts);
    }
}
