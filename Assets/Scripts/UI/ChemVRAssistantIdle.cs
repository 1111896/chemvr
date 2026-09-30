using UnityEngine;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 实验助教待机动画：整体缓慢浮动、头部左右环视、护目镜与胸牌发光脉动、
    /// 手臂轻微上下摆动（像正在演示实验）。纯视觉组件，缺对象全部安全跳过。
    /// </summary>
    public sealed class ChemVRAssistantIdle : MonoBehaviour
    {
        private Transform _head;
        private Transform _leftArm;
        private Transform _rightArm;
        private Renderer[] _glowRenderers;
        private float _phase;

        private void Start()
        {
            _head = transform.Find("Head");
            _leftArm = transform.Find("Left Arm");
            _rightArm = transform.Find("Right Arm");
            if (_head == null || _leftArm == null || _rightArm == null)
            {
                _head = _leftArm = _rightArm = null;
            }
            _glowRenderers = GetComponentsInChildren<Renderer>(true);
        }

        private void Update()
        {
            _phase += Time.unscaledDeltaTime * 1.2f;

            // 整体浮动
            Vector3 pos = transform.position;
            pos.y += Mathf.Sin(_phase * 0.9f) * 0.006f;
            transform.position = pos;

            // 头部环视 + 看向玩家/反应容器（平滑、限角）
            if (_head != null)
            {
                float lookYaw = Mathf.Sin(_phase * 0.45f) * 16f;
                Vector3 focusPoint = FindFocusPoint();
                if (focusPoint != Vector3.zero)
                {
                    Vector3 dir = focusPoint - transform.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.0001f)
                    {
                        float worldYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                        float localYaw = worldYaw - transform.eulerAngles.y;
                        localYaw = Mathf.Clamp(Mathf.Repeat(localYaw + 180f, 360f) - 180f, -38f, 38f);
                        lookYaw = Mathf.Lerp(lookYaw, localYaw, 2.5f * Time.unscaledDeltaTime);
                    }
                }
                _head.localRotation = Quaternion.Euler(4f + 2f * Mathf.Sin(_phase * 0.6f), lookYaw, 0f);
            }

            // 手臂演示摆动 + 反应时抬起指向容器
            var telemetry = ReactionVisualDirector.CurrentTelemetry;
            bool reacting = telemetry != null &&
                            string.Equals(telemetry.operation, "reaction", System.StringComparison.OrdinalIgnoreCase) &&
                            telemetry.reactionProgress < 0.99f;
            if (_leftArm != null)
            {
                _leftArm.localRotation = Quaternion.Euler(18f + 7f * Mathf.Sin(_phase), 0f, 14f);
            }
            if (_rightArm != null)
            {
                if (reacting)
                {
                    // 抬起右臂做"请看"演示手势，轻微上下摆动
                    _rightArm.localRotation = Quaternion.Euler(-58f + 4f * Mathf.Sin(_phase * 2f), 0f, -16f);
                }
                else
                {
                    _rightArm.localRotation = Quaternion.Euler(24f + 8f * Mathf.Sin(_phase + 1.6f), 0f, -16f);
                }
            }

            // 发光脉动（护目镜/胸牌/徽章）
            float pulse = 1.35f + 0.35f * Mathf.Sin(_phase * 1.6f);
            foreach (var renderer in _glowRenderers)
            {
                if (renderer == null) continue;
                Material material = renderer.sharedMaterial;
                if (material == null || !material.HasProperty("_EmissionColor")) continue;
                Color emission = material.GetColor("_EmissionColor");
                material.SetColor("_EmissionColor", emission * pulse);
            }
        }

        /// <summary>
        /// 关注点：反应进行中优先看向正在反应的容器，否则看向玩家（找不到则返回零向量）。
        /// 只读遥测，纯视觉。
        /// </summary>
        private static Vector3 FindFocusPoint()
        {
            var telemetry = ReactionVisualDirector.CurrentTelemetry;
            if (telemetry != null &&
                string.Equals(telemetry.operation, "reaction", System.StringComparison.OrdinalIgnoreCase) &&
                telemetry.reactionProgress < 0.99f &&
                !string.IsNullOrEmpty(telemetry.focusedObject))
            {
                GameObject container = GameObject.Find(telemetry.focusedObject);
                if (container != null) return container.transform.position + new Vector3(0f, 0.25f, 0f);
            }
            Camera cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }
    }
}
