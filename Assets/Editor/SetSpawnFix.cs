using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>spawn.flag：把出生点移到钠水台正前方，锁眼高1.65、相机微俯10°正对台面，自动保存。</summary>
[InitializeOnLoad]
public static class SetSpawnFix
{
    private static int _frames;
    private static bool _run;
    static SetSpawnFix() { EditorApplication.update += Tick; }
    private static string Root => Directory.GetParent(Application.dataPath).FullName;

    private const float EyeHeight = 1.65f;
    private const float Pitch = 10f;
    // 钠水台 Platform(0.6,0.5,4.1)，玩家站 z=6.4 面向 -z
    private static readonly Vector3 TargetOrigin = new Vector3(0.6f, 0f, 6.4f);

    private static void Tick()
    {
        if (!_run)
        {
            if (File.Exists(Path.Combine(Root, "spawn.flag")))
            {
                try { File.Delete(Path.Combine(Root, "spawn.flag")); } catch { }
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
        var xr = GameObject.Find("XR Origin (VR)")?.transform;
        var cam = Object.FindObjectOfType<Camera>();
        if (xr == null || cam == null) { sb.AppendLine("缺少 XR/Camera"); Write(sb); return; }
        var offset = xr.Find("Camera Offset");

        // dump 层级局部变换
        sb.AppendLine("XR localPos=" + Vec(xr.position) + " rot=" + xr.eulerAngles.ToString("0"));
        if (offset) sb.AppendLine("Offset localPos=" + Vec(offset.localPosition) + " localRot=" + offset.localEulerAngles.ToString("0"));
        sb.AppendLine("Camera localPos=" + Vec(cam.transform.localPosition) + " localRot=" + cam.transform.localEulerAngles.ToString("0"));

        // 1) 移 XR Origin 到目标（x,z）
        xr.position = new Vector3(TargetOrigin.x, xr.position.y, TargetOrigin.z);
        // 2) Offset yaw=180（面向 -z），pitch 归零
        if (offset) offset.localRotation = Quaternion.Euler(0f, 180f, 0f);
        // 3) 相机局部 pitch=10（微俯）、roll/yaw 归零
        cam.transform.localRotation = Quaternion.Euler(Pitch, 0f, 0f);

        // 4) 锁眼高：调整 XR.y 使相机世界 y = EyeHeight
        float dy = EyeHeight - cam.transform.position.y;
        xr.position += Vector3.up * dy;

        Vector3 eye = cam.transform.position;
        sb.AppendLine("--- 设置后 ---");
        sb.AppendLine("XR=" + Vec(xr.position) + " 眼位=" + Vec(eye) + " forward=" + Vec(cam.transform.forward));

        // 穿模复检
        bool blocked = false;
        foreach (var c in Physics.OverlapSphere(eye, 0.12f))
        {
            if (c.isTrigger || c.transform.root == xr) continue;
            sb.AppendLine("  [穿模] " + PathName(c.transform)); blocked = true;
        }
        sb.AppendLine(blocked ? "仍受阻" : "无穿模 ✓");
        if (Physics.Raycast(eye, cam.transform.forward, out var hit, 40f))
            sb.AppendLine("forward 命中 " + PathName(hit.transform) + " 距离=" + hit.distance.ToString("0.00"));

        var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        sb.AppendLine("已保存");
        Write(sb);
    }

    private static void Write(StringBuilder sb)
    {
        File.WriteAllText(Path.Combine(Root, "spawn_report.txt"), sb.ToString());
        Debug.Log("[SetSpawnFix] 完成");
    }
    private static string PathName(Transform t)
    { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    private static string Vec(Vector3 v) => "(" + v.x.ToString("0.00") + "," + v.y.ToString("0.00") + "," + v.z.ToString("0.00") + ")";
}
