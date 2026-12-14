using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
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
        private bool _cameraWasDriven;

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
            if (_demoActive) return;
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
            AutoPourDemo.CancelCurrentPour();
            RestoreCamera();
        }

        private void RestoreCamera()
        {
            if (!_cameraWasDriven) return;
            if (_cam == null) _cam = Camera.main;
            if (_cam == null) return;
            if (_mouse != null) _mouse.SetInputEnabled(true);
            _cam.transform.position = _savedCamPos;
            _cam.transform.rotation = _savedCamRot;
            _cameraWasDriven = false;
        }

        private IEnumerator DemoRoutine()
        {
            yield return null; // 等场景稳定
            _cam = Camera.main;
            _mouse = FindObjectOfType<DesktopMouseLabController>();
            if (_cam == null) { StopDemo(); yield break; }

            _savedCamPos = _cam.transform.position;
            _savedCamRot = _cam.transform.rotation;

            // VR 头显相机由 OpenXR 跟踪，不允许演示导演直接改 Camera
            // Transform；否则结束演示后可能只剩天空/地面。VR 仍执行步骤，
            // 只跳过固定机位接管。
            bool driveCamera = !IsXRDisplayActive();
            _cameraWasDriven = driveCamera;
            if (driveCamera)
            {
                ComputeFixedCamera(out _fixedCamPos, out _fixedCamRot);

                // 桌面演示才接管相机
                if (_mouse != null) _mouse.SetInputEnabled(false);
                float t = 0f;
                Vector3 startPos = _cam.transform.position;
                Quaternion startRot = _cam.transform.rotation;
                while (t < 1f)
                {
                    t += Time.unscaledDeltaTime / 2.2f;
                    if (t > 1f) t = 1f;
                    _cam.transform.position = Vector3.Lerp(startPos, _fixedCamPos, t);
                    _cam.transform.rotation = Quaternion.Slerp(startRot, _fixedCamRot, t);
                    yield return null;
                }
            }

            // 自动执行步骤
            int guard = 0;
            while (_demoActive && _flow != null && _flow.IsExperimentActive && guard++ < 64)
            {
                ExperimentStepData step = _flow.GetCurrentStepData();
                if (step == null) break;

                // 等待步骤切换动画间隔
                yield return new WaitForSecondsRealtime(1.2f);
                if (!_demoActive || _flow == null || !_flow.IsExperimentActive) break;

                string action = step.requiredAction ?? "inspect";
                if (action == "inspect")
                {
                    _flow.CheckAction("inspect", null, null);
                    yield return new WaitForSecondsRealtime(1.0f);
                }
                else if (action == "stir")
                {
                    yield return PlayStirAndWait(step);
                }
                else if (action == "pour")
                {
                    LiquidType source = step.requiredLiquidA ?? LiquidType.Water;
                    LiquidType target = ResolveDemoTargetType(step);
                    int pourStepIndex = _flow.CurrentStepIndex;
                    bool pourCompleted = false;
                    // The pour is asynchronous and takes about four seconds.
                    // Wait for its visual/chemistry work before advancing flow;
                    // otherwise the next step cancels this coroutine mid-pour.
                    yield return AutoPourDemo.PlayPourAndWait(source, target, success => pourCompleted = success);
                    if (!_demoActive || _flow == null || !_flow.IsExperimentActive) break;
                    if (!pourCompleted)
                    {
                        Debug.LogWarning("[ChemVR][Demo] 倒液演示未完成，停止自动推进，避免跳过危险确认或无效操作。");
                        break;
                    }

                    // ExperimentMonitor normally advances on the completed
                    // pour. Keep a fallback for scenes running flexible control
                    // without its flow callback, but never double-advance.
                    if (_flow.CurrentStepIndex == pourStepIndex)
                        _flow.CheckAction("pour", source, target);
                    yield return new WaitForSecondsRealtime(0.8f);
                }
                else
                {
                    _flow.CompleteCurrentStep(step.scoreWeight);
                    yield return new WaitForSecondsRealtime(1.0f);
                }
            }

            yield return new WaitForSecondsRealtime(1.0f);
            StopDemo();
        }

        private IEnumerator PlayStirAndWait(ExperimentStepData step)
        {
            LiquidContainer target = FindActiveContainer(step != null && step.requiredLiquidB.HasValue
                ? step.requiredLiquidB.Value
                : LiquidType.DiluteSulfuricAcid);
            GameObject rod = null;

            if (target != null)
            {
                rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rod.name = "ChemVR Demo Stirring Rod";
                Collider collider = rod.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                rod.transform.localScale = new Vector3(0.022f, 0.38f, 0.022f);
                rod.transform.position = target.transform.position + Vector3.up * 0.32f;
                Renderer renderer = rod.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Shader shader = Shader.Find("Standard");
                    if (shader != null)
                        renderer.sharedMaterial = new Material(shader) { color = new Color(0.78f, 0.84f, 0.88f, 0.9f) };
                }

                Vector3 center = target.transform.position + Vector3.up * 0.14f;
                float elapsed = 0f;
                const float duration = 2.4f;
                while (elapsed < duration && _demoActive)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float angle = elapsed * Mathf.PI * 4.2f;
                    float radius = 0.075f;
                    rod.transform.position = center + new Vector3(
                        Mathf.Cos(angle) * radius,
                        0.20f + Mathf.Sin(angle * 0.5f) * 0.025f,
                        Mathf.Sin(angle) * radius);
                    rod.transform.rotation = Quaternion.Euler(
                        Mathf.Sin(angle) * 16f,
                        angle * Mathf.Rad2Deg,
                        Mathf.Cos(angle) * 16f);
                    target.OnStir(1.25f);
                    yield return null;
                }
            }

            if (rod != null) Destroy(rod);
            if (_demoActive && _flow != null && _flow.IsExperimentActive)
                _flow.CheckAction("stir", null, step != null ? step.requiredLiquidB : null);
            yield return new WaitForSecondsRealtime(0.6f);
        }

        private static LiquidContainer FindActiveContainer(LiquidType type)
        {
            ExperimentFlowController flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow == null) flow = FindObjectOfType<ExperimentFlowController>();
            string experimentId = flow != null && flow.CurrentExperiment != null
                ? flow.CurrentExperiment.id
                : string.Empty;
            ChemistryLab.Stations.ChemVRStationRef station = string.IsNullOrEmpty(experimentId)
                ? null
                : ChemistryLab.Stations.ChemVRStationRef.FindStation(experimentId);
            if (station != null)
            {
                LiquidContainer[] stationContainers = station.GetComponentsInChildren<LiquidContainer>(true);
                LiquidContainer stationFallback = null;
                for (int i = 0; i < stationContainers.Length; i++)
                {
                    LiquidContainer container = stationContainers[i];
                    if (container == null || container.type != type || !container.gameObject.activeInHierarchy) continue;
                    if (container.volume > 0.01f) return container;
                    if (stationFallback == null) stationFallback = container;
                }
                if (stationFallback != null) return stationFallback;
            }

            LiquidContainer[] containers = FindObjectsOfType<LiquidContainer>(true);
            LiquidContainer fallback = null;
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer container = containers[i];
                if (container == null || container.type != type) continue;
                if (container.gameObject.activeInHierarchy && container.volume > 0.01f) return container;
                if (fallback == null && container.gameObject.activeInHierarchy) fallback = container;
            }
            return fallback;
        }

        private LiquidType ResolveDemoTargetType(ExperimentStepData step)
        {
            if (step == null) return LiquidType.None;
            if (step.requiredLiquidB.HasValue && step.requiredLiquidB.Value != LiquidType.None)
                return step.requiredLiquidB.Value;

            string experimentId = _flow != null && _flow.CurrentExperiment != null
                ? _flow.CurrentExperiment.id
                : string.Empty;
            if (experimentId == "exp_neutralization" &&
                step.requiredLiquidA == LiquidType.Phenolphthalein)
                return LiquidType.SodiumHydroxide;
            if (experimentId == "exp_chlorine_preparation" &&
                step.requiredLiquidA == LiquidType.HydrochloricAcid)
                return LiquidType.PotassiumPermanganate;
            return LiquidType.None;
        }

        private static bool IsXRDisplayActive()
        {
            if (Application.platform == RuntimePlatform.Android) return true;
            if (!XRSettings.isDeviceActive) return false;
            var displays = new List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
                if (displays[i] != null && displays[i].running) return true;
            return false;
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
