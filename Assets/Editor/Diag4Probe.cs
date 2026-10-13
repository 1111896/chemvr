using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>diag4.flag：诊断 StationRing / 全部灯光 / lightmap / 台面材质，输出 diag4.txt。</summary>
[InitializeOnLoad]
public static class Diag4Probe
{
    private static int _frames;
    private static bool _run;
    static Diag4Probe() { EditorApplication.update += Tick; }
    private static string Root => Directory.GetParent(Application.dataPath).FullName;

    private static void Tick()
    {
        if (!_run)
        {
            if (File.Exists(Path.Combine(Root, "diag4.flag")))
            { try { File.Delete(Path.Combine(Root, "diag4.flag")); } catch { } _run = true; }
            return;
        }
        if (++_frames < 30) return;
        EditorApplication.update -= Tick; Run();
    }

    private static void Run()
    {
        var sb = new StringBuilder();

        // 1. Station_SodiumWater 子树（StationRing）
        sb.AppendLine("===== Station_SodiumWater =====");
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            if (PathName(t).IndexOf("Station_SodiumWater", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (t.childCount > 0) continue; // 只在叶子打印，避免过多；但ring单独打
            PrintObj(t, sb);
        }
        // StationRing 详细
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name != "StationRing") continue;
            sb.AppendLine("-- StationRing " + PathName(t));
            sb.AppendLine("   active=" + t.gameObject.activeInHierarchy + " lossyScale=" + t.lossyScale.ToString("0.0"));
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                sb.AppendLine("   renderer " + r.gameObject.name + " mat=" + (r.sharedMaterial? r.sharedMaterial.name:"<null>") +
                    " color=" + Hex(MatColor(r.sharedMaterial)) + " bounds=" + Bounds(r.bounds));
        }

        // 2. 全部灯光
        sb.AppendLine("\n===== Lights =====");
        foreach (var l in Object.FindObjectsOfType<Light>(true))
        {
            sb.AppendLine(PathName(l.transform) + " " + l.type + " bake=" + l.lightmapBakeType +
                " active=" + l.gameObject.activeInHierarchy + " color=" + Hex(l.color) +
                " intensity=" + l.intensity.ToString("0.00") + " shadows=" + l.shadows +
                " pos=" + Vec(l.transform.position) + " range=" + l.range.ToString("0.0"));
        }

        // 3. lightmap
        sb.AppendLine("\n===== Lightmap =====");
        sb.AppendLine("lightmaps count=" + (LightmapSettings.lightmaps?.Length ?? 0) +
            " isBaking=" + Lightmapping.isRunning);
        var data = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().GetRootGameObjects();
        int baked = 0;
        foreach (var r in Object.FindObjectsOfType<MeshRenderer>())
            if (r.lightmapIndex >= 0) baked++;
        sb.AppendLine("meshRenderers with lightmapIndex>=0: " + baked);

        // 4. 台面/Platform 材质
        sb.AppendLine("\n===== Platform / 台面材质 =====");
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name != "Platform") continue;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                sb.AppendLine(PathName(r.transform) + " shader=" + r.sharedMaterial?.shader.name +
                    " color=" + Hex(MatColor(r.sharedMaterial)));
        }

        File.WriteAllText(Path.Combine(Root, "diag4.txt"), sb.ToString());
        Debug.Log("[Diag4] 完成");
    }

    private static void PrintObj(Transform t, StringBuilder sb)
    {
        string extra = "";
        var r = t.GetComponent<Renderer>();
        if (r) extra = " [R mat=" + r.sharedMaterial?.name + "]";
        var l = t.GetComponent<Light>();
        if (l) extra += " [L " + l.type + " " + l.intensity.ToString("0.0") + " bake=" + l.lightmapBakeType + "]";
        sb.AppendLine(PathName(t) + extra);
    }
    private static Color MatColor(Material m) => m ? m.color : Color.magenta;
    private static string Bounds(Bounds b) => Vec(b.center) + " size=" + Vec(b.size);
    private static string PathName(Transform t)
    { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    private static string Vec(Vector3 v) => "(" + v.x.ToString("0.0") + "," + v.y.ToString("0.0") + "," + v.z.ToString("0.0") + ")";
    private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGBA(c);
}
