using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Play 自动截图器（EditorPrefs 持久化阶段，可跨进 Play 的 domain reload）。
/// run.flag：进播放 → 截菜单 vr_play.png → 进入高危实验 → 自动完成风险二次确认、
/// 等待危险模拟结束 → 截3D站点 vr_lab.png → 退出。
/// stage: 0空闲 1进入中 2待截菜单 3实验中(自动确认+等待) 4已截3D待退出
/// </summary>
[InitializeOnLoad]
public static class PlayCaptureOnce
{
    private const string Key = "chemvr_cap_stage";
    private const int LabIndex = 6;
    private static int _frames;
    private static int _confirms;
    private static readonly StringBuilder Diag = new StringBuilder();

    static PlayCaptureOnce()
    {
        EditorApplication.update += Tick;
        EditorApplication.playModeStateChanged += OnChanged;
    }

    private static int Stage
    {
        get => EditorPrefs.GetInt(Key, 0);
        set => EditorPrefs.SetInt(Key, value);
    }

    private static string Root => Directory.GetParent(Application.dataPath).FullName;
    private static string MenuPath => Path.Combine(Root, "vr_play.png");
    private static string LabPath => Path.Combine(Root, "vr_lab.png");

    private static void Tick()
    {
        if (Stage == 0)
        {
            string flag = Path.Combine(Root, "run.flag");
            if (File.Exists(flag))
            {
                try { File.Delete(flag); } catch { }
                Stage = 1;
                EditorApplication.EnterPlaymode();
            }
            return;
        }

        if (Stage == 1)
        {
            if (!EditorApplication.isPlaying) return;
            Stage = 2; _frames = 0;
        }

        if (EditorApplication.isPlaying && Stage == 2)
        {
            _frames++;
            if (_frames >= 80)
            {
                if (File.Exists(MenuPath)) { try { File.Delete(MenuPath); } catch { } }
                ScreenCapture.CaptureScreenshot(MenuPath);
                EnterExperiment(LabIndex);
                Stage = 3; _frames = 0; _confirms = 0;
            }
            return;
        }

        if (EditorApplication.isPlaying && Stage == 3)
        {
            _frames++;
            // 每25帧尝试确认一次风险（二次确认需要两次），最多5次
            if (_frames % 25 == 0) ConfirmDanger();
            // 等待警告处理 + 危险后果模拟(约8秒) + 3D渲染，后台帧慢，给足360帧
            if (_frames >= 360)
            {
                if (File.Exists(LabPath)) { try { File.Delete(LabPath); } catch { } }
                ScreenCapture.CaptureScreenshot(LabPath);
                File.WriteAllText(Path.Combine(Root, "capture_diag.txt"), Diag.ToString());
                Stage = 4; _frames = 0;
            }
            return;
        }

        if (EditorApplication.isPlaying && Stage == 4)
        {
            _frames++;
            if (_frames >= 140 && File.Exists(LabPath))
                EditorApplication.ExitPlaymode();
        }
    }

    private static System.Type FindType(string name) =>
        System.AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(a => { try { return a.GetTypes(); } catch { return new System.Type[0]; } })
            .FirstOrDefault(x => x.Name == name);

    private static void EnterExperiment(int index)
    {
        try
        {
            var t = FindType("ExperimentFlowController");
            var flow = Object.FindObjectOfType(t);
            t.GetMethod("SelectExperiment", new[] { typeof(int) })?.Invoke(flow, new object[] { index });
        }
        catch (System.Exception e) { Debug.LogWarning("进入实验失败: " + e.Message); }
    }

    private static void ConfirmDanger()
    {
        try
        {
            var t = FindType("DangerWarningController");
            var ctrl = Object.FindObjectOfType(t);
            if (ctrl == null) return;
            var awaiting = (bool)(t.GetMethod("IsAwaitingConfirmation")?.Invoke(ctrl, null) ?? false);
            // 首次：记录正文绑定诊断
            if (_confirms == 0)
            {
                var ev = t.GetMethod("GetCurrentDangerEvent")?.Invoke(ctrl, null);
                var msgField = ev?.GetType().GetField("message")?.GetValue(ev);
                Diag.AppendLine("event.message = [" + msgField + "]");
                var cmt = t.GetField("criticalMessageText",
                    System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance);
                var tmp = cmt?.GetValue(ctrl);
                if (tmp != null)
                {
                    var tmpT = tmp.GetType();
                    string text = (string)tmpT.GetProperty("text")?.GetValue(tmp);
                    var mb = (MonoBehaviour)tmp;
                    Diag.AppendLine("criticalMessageText obj=" + mb.gameObject.name +
                        " active=" + mb.gameObject.activeInHierarchy + " text=[" + text + "]");
                }
                else Diag.AppendLine("criticalMessageText = NULL（未绑定）");
            }
            if (awaiting && _confirms < 5)
            {
                t.GetMethod("ConfirmProceed")?.Invoke(ctrl, null);
                _confirms++;
                Diag.AppendLine("第" + _confirms + "次确认，frame=" + _frames);
            }
        }
        catch (System.Exception e) { Diag.AppendLine("确认异常: " + e.Message); }
    }

    private static void OnChanged(PlayModeStateChange c)
    {
        if (c == PlayModeStateChange.EnteredEditMode && Stage == 4)
        {
            Stage = 0;
            Debug.Log("[PlayCaptureOnce] 完成：vr_play.png / vr_lab.png");
        }
        if (c == PlayModeStateChange.EnteredPlayMode) { _frames = 0; _confirms = 0; }
    }
}
