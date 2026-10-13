using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 编辑模式一次性扫描当前场景：列出所有 Renderer（含包围盒尺寸/材质）、所有 Light，
/// 标记异常巨大/异常位置的物体。编译/加载后自动执行，结果写到项目根 vr_scene_probe.txt。
/// 也可通过菜单 ChemVR/扫描VR场景 手动触发。
/// </summary>
[InitializeOnLoad]
public static class VrSceneProbe
{
    private static bool _runOnce;

    static VrSceneProbe()
    {
        EditorApplication.delayCall += AutoRun;
    }

    private static void AutoRun()
    {
        if (_runOnce) return;
        _runOnce = true;
        // 延迟到编辑器加载完成
        Scan();
    }

    [MenuItem("ChemVR/扫描VR场景")]
    public static void MenuScan()
    {
        _runOnce = true;
        Scan();
        Debug.Log("[VrSceneProbe] 扫描完成，见 vr_scene_probe.txt");
    }

    private static void Scan()
    {
        var sb = new StringBuilder();
        string scene = EditorSceneManager.GetActiveScene().name;
        sb.AppendLine($"场景: {scene}");
        sb.AppendLine();

        // ---- Renderers ----
        var renderers = Object.FindObjectsOfType<Renderer>(true);
        sb.AppendLine($"=== Renderer 共 {renderers.Length} 个（按包围盒体积降序，前 60）===");
        var list = new System.Collections.Generic.List<(Renderer r, Bounds b, float vol, string path)>();
        foreach (var r in renderers)
        {
            var b = r.bounds;
            float vol = b.size.x * b.size.y * b.size.z;
            list.Add((r, b, vol, HierPath(r.transform)));
        }
        list.Sort((a, b) => b.vol.CompareTo(a.vol));
        int shown = 0;
        foreach (var e in list)
        {
            if (shown++ >= 60) break;
            var r = e.r;
            string mats = "";
            foreach (var m in r.sharedMaterials)
                mats += (m == null ? "<null>" : m.name) + ";";
            string flag = "";
            if (e.b.size.x > 6f || e.b.size.y > 6f || e.b.size.z > 6f) flag += " [巨大!]";
            if (Mathf.Abs(e.b.center.y) > 8f) flag += " [Y异常!]";
            sb.AppendLine($"{e.path}  type={r.GetType().Name} active={r.gameObject.activeInHierarchy}");
            sb.AppendLine($"    size=({e.b.size.x:F2},{e.b.size.y:F2},{e.b.size.z:F2}) center=({e.b.center.x:F1},{e.b.center.y:F1},{e.b.center.z:F1}){flag}");
            sb.AppendLine($"    mats={mats}");
        }

        // ---- Lights ----
        var lights = Object.FindObjectsOfType<Light>(true);
        sb.AppendLine();
        sb.AppendLine($"=== Light 共 {lights.Length} 个 ===");
        var realtime = 0;
        foreach (var l in lights)
        {
            if (l.lightmapBakeType == LightmapBakeType.Realtime) realtime++;
            sb.AppendLine($"{HierPath(l.transform)} type={l.type} bake={l.lightmapBakeType} active={l.gameObject.activeInHierarchy}");
            sb.AppendLine($"    color=({l.color.r:F2},{l.color.g:F2},{l.color.b:F2}) intensity={l.intensity:F2} range={l.range:F1} shadows={l.shadows}");
        }
        sb.AppendLine();
        sb.AppendLine($"实时灯数量: {realtime}（建议≤2，其余烘焙）");

        // ---- Cameras ----
        var cams = Object.FindObjectsOfType<Camera>(true);
        sb.AppendLine();
        sb.AppendLine($"=== Camera 共 {cams.Length} 个 ===");
        foreach (var c in cams)
            sb.AppendLine($"{HierPath(c.transform)} active={c.gameObject.activeInHierarchy} pos={c.transform.position} fov={c.fieldOfView}");

        string root = Directory.GetParent(Application.dataPath).FullName;
        File.WriteAllText(Path.Combine(root, "vr_scene_probe.txt"), sb.ToString());
        Debug.Log("[VrSceneProbe] wrote vr_scene_probe.txt");
    }

    private static string HierPath(Transform t)
    {
        var parts = new System.Collections.Generic.List<string>();
        while (t != null) { parts.Add(t.name); t = t.parent; }
        parts.Reverse();
        return string.Join("/", parts);
    }
}
