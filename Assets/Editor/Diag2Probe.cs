using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>diag2.flag 触发：诊断 CriticalPanel 子树 / 雾 / 主相机穿模，输出 diag2.txt。</summary>
[InitializeOnLoad]
public static class Diag2Probe
{
    private static int _frames;
    private static bool _run;

    static Diag2Probe() { EditorApplication.update += Tick; }

    private static string Root => Directory.GetParent(Application.dataPath).FullName;

    private static void Tick()
    {
        if (!_run)
        {
            if (File.Exists(Path.Combine(Root, "diag2.flag")))
            {
                try { File.Delete(Path.Combine(Root, "diag2.flag")); } catch { }
                _run = true; _frames = 0;
            }
            return;
        }
        _frames++;
        if (_frames < 30) return;
        EditorApplication.update -= Tick;
        Run();
    }

    private static void Run()
    {
        var sb = new StringBuilder();

        // 1. CriticalPanel 子树
        sb.AppendLine("===== Critical / Warning Panel 子树 =====");
        var all = Object.FindObjectsOfType<Transform>(true);
        foreach (var t in all)
        {
            if (t.name.IndexOf("Critical", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                t.name.IndexOf("WarningPanel", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            Dump(t, sb, 0);
        }

        // 2. 雾
        sb.AppendLine("\n===== RenderSettings 雾 / 环境 =====");
        sb.AppendLine("fog enabled=" + RenderSettings.fog + " mode=" + RenderSettings.fogMode +
            " density=" + RenderSettings.fogDensity +
            " start=" + RenderSettings.fogStartDistance + " end=" + RenderSettings.fogEndDistance);
        sb.AppendLine("fogColor=" + ColorToHex(RenderSettings.fogColor));
        sb.AppendLine("ambientMode=" + RenderSettings.ambientMode +
            " ambientLight=" + ColorToHex(RenderSettings.ambientLight) +
            " reflectionIntensity=" + RenderSettings.reflectionIntensity);

        // 3. 相机穿模
        sb.AppendLine("\n===== 相机 =====");
        foreach (var cam in Object.FindObjectsOfType<Camera>(true))
        {
            var tr = cam.transform;
            sb.AppendLine("Camera '" + cam.gameObject.name + "' enabled=" + cam.enabled +
                " pos=" + Vec(tr.position) + " near=" + cam.nearClipPlane + " far=" + cam.farClipPlane +
                " fov=" + cam.fieldOfView);
            if (!cam.enabled) continue;
            // 相机位置是否在 collider 内
            var overlaps = Physics.OverlapSphere(tr.position, 0.05f);
            foreach (var col in overlaps)
                sb.AppendLine("  [穿模] 相机在 Collider 内: " + PathName(col.transform) +
                    " layer=" + LayerMask.LayerToName(col.gameObject.layer));
            // 向前射线
            if (Physics.Raycast(tr.position, tr.forward, out var hit, 30f))
                sb.AppendLine("  forward 命中: " + PathName(hit.transform) +
                    " 距离=" + hit.distance.ToString("0.00") + " layer=" + LayerMask.LayerToName(hit.collider.gameObject.layer));
            else sb.AppendLine("  forward 30m内无碰撞");
        }

        // 4. DangerExperienceOverlay
        sb.AppendLine("\n===== DangerExperience / Overlay =====");
        foreach (var t in all)
        {
            if (t.name.IndexOf("DangerExperience", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                t.name.IndexOf("Overlay", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            var img = t.GetComponent<UnityEngine.UI.Image>();
            sb.AppendLine(PathName(t) + " active=" + t.gameObject.activeInHierarchy +
                (img ? " imageColor=" + ColorToHex(img.color) : ""));
        }

        File.WriteAllText(Path.Combine(Root, "diag2.txt"), sb.ToString());
        Debug.Log("[Diag2Probe] 完成 diag2.txt");
    }

    private static void Dump(Transform t, StringBuilder sb, int d)
    {
        string pad = new string(' ', d * 2);
        string tmp = "";
        var txt = t.GetComponent<TMPro.TMP_Text>();
        if (txt) tmp = " TMP text=[" + txt.text + "] color=" + ColorToHex(txt.color) +
            " active=" + t.gameObject.activeInHierarchy;
        var rt = t as RectTransform;
        string size = rt ? " size=" + rt.rect.width.ToString("0") + "x" + rt.rect.height.ToString("0") : "";
        sb.AppendLine(pad + "- " + t.name + size + tmp);
        for (int i = 0; i < t.childCount; i++) Dump(t.GetChild(i), sb, d + 1);
    }

    private static string PathName(Transform t)
    {
        string s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
    private static string Vec(Vector3 v) => "(" + v.x.ToString("0.00") + "," + v.y.ToString("0.00") + "," + v.z.ToString("0.00") + ")";
    private static string ColorToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
}
