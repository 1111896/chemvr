using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab;
using ChemistryLab.Core;
using ChemistryLab.AI;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 固定机位自动演示：接管相机缓动到预设机位 + 禁用桌面键鼠输入，
    /// 自动遍历实验步骤（inspect/stir/pour + 危险自动确认 + 倒液动画），
    /// 用户在 HUD 大屏上看到步骤文字同步高亮，随时可退出恢复原视角。
    /// VR 下不接管头显，仅自动执行步骤。
    /// </summary>
    public class ChemVRDemoDirector : MonoBehaviour
    {
        public static ChemVRDemoDirector Instance { get; private set; }

        private ExperimentFlowController _flow;
        private DesktopMouseLabController _mouse;
        private Camera _cam;
        private bool _demoActive;
        private Coroutine _demoRoutine;

        private Vector3 _savedCamPos;
        private Quaternion _savedCamRot;
        private Vector3 _fixedCamPos;
        private Quaternion _fixedCamRot;

        private DangerWarningController _danger;
        private bool _dangerAutoArmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (Instance != null) return;
            var go = new GameObject("ChemVRDemoDirector");
            Instance = go.AddComponent<ChemVRDemoDirector>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            _flow = FindObjectOfType<ExperimentFlowController>();
            _danger = ServiceLocator.Get<DangerWarningController>();
            if (_danger == null) _danger = FindObjectOfType<DangerWarningController>();
            if (_danger != null) _danger.OnDangerWarning += HandleDangerWarning;
        }

        private void OnDestroy()
        {
            if (_danger != null) _danger.OnDangerWarning -= HandleDangerWarning;
            if (Instance == this) Instance = null;
        }

        public bool IsDemoActive => _demoActive;

        /// <summary>演示中危险确认弹窗 → 0.6s 后自动点“继续”。</summary>
        private void HandleDangerWarning(DangerWarningEvent dangerEvent)
        {
            if (!_demoActive || !_dangerAutoArmed) return;
            StartCoroutine(AutoConfirmDanger());
        }

        private IEnumerator AutoConfirmDanger()
        {
            yield return new WaitForSecondsRealtime(0.6f);
            if (_danger != null) _danger.ConfirmProceed();
        }

        public void StartDemo()
        {
            if (_demoActive || _flow == null) return;
            _flow = FindObjectOfType<ExperimentFlowController>();
            if (_flow == null || _flow.CurrentExperiment == null || !_flow.IsExperimentActive)
            {
                Debug.Log("[ChemVR][Demo] 请先选择并开始实验");
                return;
            }
            _demoActive = true;
            _dangerAutoArmed = true;
            if (_demoRoutine != null) StopCoroutine(_demoRoutine);
            _demoRoutine = StartCoroutine(DemoRoutine());
        }

        public void StopDemo()
        {
            if (!_demoActive) return;
            _demoActive = false;
            _dangerAutoArmed = false;
            if (_demoRoutine != null) { StopCoroutine(_demoRoutine); _demoRoutine = null; }
            RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            if (_mouse != null) _mouse.SetInputEnabled(true);
            _cam.transform.position = _savedCamPos;
            _cam.transform.rotation = _savedCamRot;
        }

        private IEnumerator DemoRoutine()
        {
            yield return null; // 等场景稳定
            _cam = Camera.main;
            _mouse = FindObjectOfType<DesktopMouseLabController>();
            if (_cam == null) { StopDemo(); yield break; }

            _savedCamPos = _cam.transform.position;
            _savedCamRot = _cam.transform.rotation;

            ComputeFixedCamera(out _fixedCamPos, out _fixedCamRot);

            // 接管相机
            if (_mouse != null) _mouse.SetInputEnabled(false);
            float t = 0f;
            Vector3 startPos = _cam.transform.position;
            Quaternion startRot = _cam.transform.rotation;
            while (t < 1f)
            {
                t += Time.deltaTime / 2.2f;
                if (t > 1f) t = 1f;
                _cam.transform.position = Vector3.Lerp(startPos, _fixedCamPos, t);
                _cam.transform.rotation = Quaternion.Slerp(startRot, _fixedCamRot, t);
                yield return null;
            }

            // 自动执行步骤
            int guard = 0;
            while (_demoActive && _flow != null && _flow.IsExperimentActive && guard++ < 64)
            {
                ExperimentStepData step = _flow.GetCurrentStepData();
                if (step == null) break;

                // 等待步骤切换动画间隔
                yield return new WaitForSecondsRealtime(1.2f);

                string action = step.requiredAction ?? "inspect";
                if (action == "inspect")
                {
                    _flow.CheckAction("inspect", null, null);
                }
                else if (action == "stir")
                {
                    _flow.CheckAction("stir", null, null);
                }
                else if (action == "pour")
                {
                    LiquidType source = step.requiredLiquidA ?? LiquidType.Water;
                    LiquidType target = step.requiredLiquidB ?? LiquidType.None;
                    // 视觉动画 + flow 验收（危险步骤由自动确认放行）
                    AutoPourDemo.PlayPour(source, target);
                    _flow.CheckAction("pour", source, target);
                }
                else
                {
                    _flow.CompleteCurrentStep(step.scoreWeight);
                }

                yield return new WaitForSecondsRealtime(2.6f);
            }

            yield return new WaitForSecondsRealtime(1.0f);
            StopDemo();
        }

        private void ComputeFixedCamera(out Vector3 pos, out Quaternion rot)
        {
            Vector3 center;

            // 优先：当前实验对应导师实验站
            string expId = _flow != null && _flow.CurrentExperiment != null ? _flow.CurrentExperiment.id : "";
            ChemistryLab.Stations.ChemVRStationRef station =
                ChemistryLab.Stations.ChemVRStationRef.FindStation(expId);
            if (station != null && station.focusPoint != null)
            {
                center = station.focusPoint.position;
            }
            else
            {
                // 回退：所有玻璃器皿的平均位置
                Vector3 sum = Vector3.zero;
                int n = 0;
                GameObject[] all = UnityEngine.Object.FindObjectsOfType<GameObject>(true);
                foreach (GameObject go in all)
                {
                    if (go == null || !go.name.StartsWith("ChemVR Glassware ")) continue;
                    sum += go.transform.position;
                    n++;
                }
                center = n == 0 ? new Vector3(0f, 1.0f, 0f) : sum / n;
            }

            // 机位：从桌面中心向 +Z 退 2.3 米，略高于桌面，俯视全台
            pos = new Vector3(center.x, center.y + 0.45f, center.z + 2.3f);
            rot = Quaternion.LookRotation((center + Vector3.up * 0.12f) - pos);
        }
    }
}
