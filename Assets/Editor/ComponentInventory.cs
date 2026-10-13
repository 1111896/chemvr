using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 扫描场景中实际挂载的全部 MonoBehaviour，按脚本类型分组计数并给示例物体。
/// 标记“自动视觉叠加嫌疑类”（Enhancer/Director/Attacher/Builder/Procedural/Polish/
/// Aesthetics/Showcase/Repair/Cues/Bootstrap/Manager/Layout/Wizard/Display/Stage/
/// Atmosphere/Idle/Demo 等）。输出 component_inventory.txt。
/// </summary>
[InitializeOnLoad]
public static class ComponentInventory
{
    private static int _frames;
    static ComponentInventory() { EditorApplication.update += Wait; }
    private static void Wait()
    {
        _frames++;
        if (_frames < 40) return;
        EditorApplication.update -= Wait;
        Run();
    }

    private static void Run()
    {
        var root = Directory.GetParent(Application.dataPath).FullName;
        var all = Object.FindObjectsOfType<MonoBehaviour>(true);

        var groups = new Dictionary<string, List<MonoBehaviour>>();
        foreach (var m in all)
        {
            if (m == null) continue;
            string t = m.GetType().Name;
            if (!groups.ContainsKey(t)) groups[t] = new List<MonoBehaviour>();
            groups[t].Add(m);
        }

        string[] sus = { "Enhancer","Director","Attacher","Builder","Procedural","Polish",
            "Aesthetics","Showcase","Repair","Cues","Bootstrap","Manager","Layout","Wizard",
            "Display","Stage","Atmosphere","Idle","Demo","Factory","Theme","Bloom","Bridge" };

        var sb = new StringBuilder();
        sb.AppendLine($"场景 MonoBehaviour 类型共 {groups.Count} 种，实例 {all.Length} 个");
        sb.AppendLine();
        sb.AppendLine("===== 自动视觉叠加嫌疑类（按实例数降序）=====");
        var susGroups = groups
            .Where(g => sus.Any(s => g.Key.Contains(s)))
            .OrderByDescending(g => g.Value.Count);
        foreach (var g in susGroups)
        {
            var active = g.Value.Count(x => x != null && x.isActiveAndEnabled);
            sb.AppendLine($"[{g.Value.Count} 实例/{active}启用] {g.Key}");
            sb.AppendLine($"    例: {Hier(g.Value[0].transform)}");
        }
        sb.AppendLine();
        sb.AppendLine("===== 其余功能类（按实例数降序）=====");
        var rest = groups
            .Where(g => !sus.Any(s => g.Key.Contains(s)))
            .OrderByDescending(g => g.Value.Count);
        foreach (var g in rest)
        {
            sb.AppendLine($"[{g.Value.Count}] {g.Key}  例: {Hier(g.Value[0].transform)}");
        }

        File.WriteAllText(Path.Combine(root, "component_inventory.txt"), sb.ToString());
        Debug.Log("[ComponentInventory] 完成，见 component_inventory.txt");
    }

    private static string Hier(Transform t)
    {
        var parts = new List<string>();
        while (t != null) { parts.Add(t.name); t = t.parent; }
        parts.Reverse();
        return string.Join("/", parts);
    }
}
