using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>diag3.flag：诊断 wall collider / 站点布局 / 推荐出生点，输出 diag3.txt。</summary>
[InitializeOnLoad]
public static class Diag3Probe
{
    private static int _frames;
    private static bool _run;
    static Diag3Probe() { EditorApplication.update += Tick; }
    private static string Root => Directory.GetParent(Application.dataPath).FullName;

    private static void Tick()
    {
        if (!_run)
        {
            if (File.Exists(Path.Combine(Root, "diag3.flag")))
            {
                try { File.Delete(Path.Combine(Root, "diag3.flag")); } catch { }
                _run = true;
            }
            return;
        }
        if (++_frames < 30) return;
        EditorApplication.update -= Tick;
        Run();
    }

    private static void Run()
    {
        var sb = new StringBuilder();

        sb.AppendLine("===== Wall / 墙与大型 Collider =====");
        foreach (var col in Object.FindObjectsOfType<Collider>(true))
        {
            string n = col.gameObject.name;
            bool big = col.bounds.size.sqrMagnitude > 25f;
            if (n.IndexOf("wall", System.StringComparison.OrdinalIgnoreCase) < 0 && !big) continue;
            string mat = "";
            var r = col.GetComponent<Renderer>();
            if (r && r.sharedMaterial) mat = " mat=" + r.sharedMaterial.name + " color=" + Hex(r.sharedMaterial.color);
            sb.AppendLine(PathName(col.transform) + " type=" + col.GetType().Name +
                " isTrigger=" + col.isTrigger + " center=" + Vec(col.bounds.center) +
                " size=" + Vec(col.bounds.size) + mat);
        }

        sb.AppendLine("\n===== Floor =====");
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
        {
            if (r.gameObject.name.IndexOf("floor", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            sb.AppendLine(PathName(r.transform) + " center=" + Vec(r.bounds.center) + " size=" + Vec(r.bounds.size));
        }

        sb.AppendLine("\n===== Stations / 站点 Platform =====");
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name.IndexOf("Platform", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                t.name.IndexOf("Station_", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            sb.AppendLine(PathName(t) + " pos=" + Vec(t.position));
        }

        // 出生点候选：在若干候选位置检测 0.3m 内是否有非 trigger collider
        sb.AppendLine("\n===== 出生点候选（人眼高，0.3m球检测，忽略trigger）=====");
        Vector3[] cands = {
            new Vector3(-2.1f,2.33f,8.3f), new Vector3(-2.1f,1.6f,8.3f),
            new Vector3(-2.1f,2.33f,4f), new Vector3(-2.1f,2.33f,12f),
            new Vector3(2f,2.33f,8.3f), new Vector3(-6f,2.33f,8.3f),
            new Vector3(0f,2.33f,3f), new Vector3(0f,2.33f,5f)
        };
        foreach (var p in cands)
        {
            var cols = Physics.OverlapSphere(p, 0.3f);
            string blocked = "";
            foreach (var c in cols)
                if (!c.isTrigger && c.transform.root.name != "XR Origin (VR)")
                    blocked += PathName(c.transform) + ";";
            sb.AppendLine(Vec(p) + (blocked == "" ? "  [空闲]" : "  受阻=" + blocked));
        }

        File.WriteAllText(Path.Combine(Root, "diag3.txt"), sb.ToString());
        Debug.Log("[Diag3Probe] 完成 diag3.txt");
    }

    private static string PathName(Transform t)
    { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    private static string Vec(Vector3 v) => "(" + v.x.ToString("0.0") + "," + v.y.ToString("0.0") + "," + v.z.ToString("0.0") + ")";
    private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
}
