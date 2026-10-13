using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// D1 场景冻结清理器（一次性，freeze.flag 触发）。
/// 删除已保存在场景中的历史遗留“自动生成体”，禁用废弃旧桌，保留承载传送的 Floor。
/// 只处理明确命名的对象，安全；输出 freeze_report.txt 并保存场景。
/// </summary>
[InitializeOnLoad]
public static class ChemVrFreezeCleaner
{
    private static int _frames;
    static ChemVrFreezeCleaner() { EditorApplication.update += Wait; }
    private static void Wait()
    {
        _frames++;
        if (_frames < 40) return;
        EditorApplication.update -= Wait;
        string root = Directory.GetParent(Application.dataPath).FullName;
        string flag = Path.Combine(root, "freeze.flag");
        if (!File.Exists(flag)) return;
        try { File.Delete(flag); } catch { }
        Run(root);
    }

    // 明确为“自动生成、可安全删除”的对象名（精确匹配）
    private static readonly string[] DeleteExact =
    {
        "ChemVR Hero Key Light","ChemVR Hero Fill Light","ChemVR Hero Rim Light",
        "ChemVR Ambient Data Wall","ChemVR Ambient Data Glow","ChemVR Ambient Data Text",
        "ChemVR Title Plate","ChemVR Light Beams","ChemVR Dust Motes",
        "ChemVR Focus Light","ChemVR Reaction Flash Light"
    };
    // 多余的自动 host（LabManager 上已有同名导演实例）
    private static readonly string[] DeleteHosts =
    {
        "ChemVR Reaction Visual Director","ChemVR Liveliness Director"
    };
        // 废弃旧桌：禁用（不删）；Floor 保留（传送区域）
        private const string OldTable = "Runtime Interactive Lab Table";

    private static void Run(string root)
    {
        var rep = new StringBuilder();
        rep.AppendLine("D1 场景冻结清理报告");
        rep.AppendLine();

        int deleted = 0;

        // 遍历所有根物体下的对象（含 inactive）
        var all = Object.FindObjectsOfType<Transform>(true);
        // 先处理删除（用 DestroyImmediate，避免遍历中变动，先收集）
        var toDelete = new System.Collections.Generic.List<GameObject>();
        foreach (var t in all)
        {
            string n = t.gameObject.name;
            bool match = System.Array.IndexOf(DeleteExact, n) >= 0;
            // host 仅当它是独立根、且不是 LabManager 子物体时删
            if (!match && System.Array.IndexOf(DeleteHosts, n) >= 0 && t.parent == null)
                match = true;
            if (match) toDelete.Add(t.gameObject);
        }
        foreach (var go in toDelete)
        {
            rep.AppendLine($"删除自动生成体: {go.name}  active={go.activeSelf}");
            Object.DestroyImmediate(go);
            deleted++;
        }

        // 禁用废弃旧桌
        var old = GameObject.Find(OldTable);
        if (old != null && old.activeSelf)
        {
            old.SetActive(false);
            rep.AppendLine($"禁用废弃旧桌: {OldTable}（Floor 与传送保留）");
        }

        // 统计灯光
        var lights = Object.FindObjectsOfType<Light>(true);
        int realtimeOn = 0;
        foreach (var l in lights)
            if (l.gameObject.activeInHierarchy && l.lightmapBakeType == LightmapBakeType.Realtime) realtimeOn++;
        rep.AppendLine();
        rep.AppendLine($"结果: 删除 {deleted} 个自动生成体；当前活动实时灯 {realtimeOn}");

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveOpenScenes();
        rep.AppendLine($"场景已保存: {saved}");

        File.WriteAllText(Path.Combine(root, "freeze_report.txt"), rep.ToString());
        Debug.Log("[ChemVrFreezeCleaner] 完成，见 freeze_report.txt");
    }

}
