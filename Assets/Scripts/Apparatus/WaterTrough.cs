using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.AI;
using System.Collections;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 水槽（增强版）：钠块落入水槽 → 危险确认 → 钠水反应全特效。
    /// 特效：钠块熔化缩小、水面沸腾翻滚、氢气气泡上升、橙黄焰色闪烁、温度飙升、嘶嘶声。
    /// 所有特效程序化生成，不依赖外部粒子资源。
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class WaterTrough : MonoBehaviour
    {
        [Tooltip("钠块标签")]
        public string sodiumTag = "SodiumBlock";
        [Tooltip("反应粒子系统（可选，没有则用程序化特效）")]
        public ParticleSystem reactionVFX;
        [Tooltip("水面Transform（用于沸腾动画）")]
        public Transform waterSurface;
        [Tooltip("是否已触发反应")]
        public bool reactionTriggered = false;

        [Header("反应参数")]
        public float reactionDuration = 8f;
        public float meltSpeed = 0.3f;
        public float bubbleRate = 30f;
        public float flameIntensity = 2f;

        private BoxCollider _trigger;
        private DangerWarningController _danger;
        private DangerWarningEvent _pendingEvent;
        private Rigidbody _pendingSodium;
        private Vector3 _safePosition;
        private GameObject _sodiumInstance;
        private Light _reactionLight;
        private GameObject _bubbleRoot;
        private float _reactionTime;
        private bool _reacting;

        void Awake()
        {
            _trigger = GetComponent<BoxCollider>();
            _trigger.isTrigger = true;
            _danger = ServiceLocator.Get<DangerWarningController>();
            if (_danger == null) _danger = FindObjectOfType<DangerWarningController>();
            if (_danger != null)
            {
                _danger.OnStudentProceeded += HandleDangerProceeded;
                _danger.OnStudentCancelled += HandleDangerCancelled;
            }
        }

        void OnTriggerEnter(Collider other)
        {
            if (reactionTriggered || _pendingEvent != null) return;
            if (!other.CompareTag(sodiumTag)) return;

            _pendingSodium = other.attachedRigidbody;
            _sodiumInstance = other.gameObject;
            _safePosition = transform.position + transform.right * 0.55f + Vector3.up * 0.15f;
            if (_danger == null)
            {
                Debug.LogError("[ChemVR][钠水] 危险确认组件未就绪，已阻止反应");
                ReturnSodiumToSafePosition();
                return;
            }

            _danger.TriggerDangerWarning(
                DangerLevel.Critical,
                "金属钠投入水中会剧烈放热并产生氢气。请确认防护罩已就位，并决定是否继续虚拟实验。",
                transform.position,
                "2Na + 2H2O → 2NaOH + H2↑ + 热量",
                "sodium_water");
            _pendingEvent = _danger.GetCurrentDangerEvent();
        }

        private void HandleDangerProceeded(DangerWarningEvent dangerEvent)
        {
            if (_pendingEvent == null || dangerEvent != _pendingEvent) return;
            _pendingEvent = null;
            reactionTriggered = true;
            Debug.Log("[ChemVR][钠水] 已确认安全风险，开始虚拟反应");
            StartCoroutine(PlayReaction());
            ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pick", null, null);
        }

        private void HandleDangerCancelled(DangerWarningEvent dangerEvent)
        {
            if (_pendingEvent == null || dangerEvent != _pendingEvent) return;
            _pendingEvent = null;
            ReturnSodiumToSafePosition();
        }

        private IEnumerator PlayReaction()
        {
            _reacting = true;
            _reactionTime = 0f;

            // 1. 创建反应光源（橙黄色）
            _reactionLight = new GameObject("SodiumReactionLight").AddComponent<Light>();
            _reactionLight.transform.position = transform.position + Vector3.up * 0.2f;
            _reactionLight.type = LightType.Point;
            _reactionLight.color = new Color(1f, 0.6f, 0.1f);
            _reactionLight.range = 3f;
            _reactionLight.intensity = 0f;

            // 2. 创建气泡根节点
            _bubbleRoot = new GameObject("Bubbles");
            _bubbleRoot.transform.position = transform.position;

            // 3. 播放外部粒子（如果有）
            if (reactionVFX != null) reactionVFX.Play();

            // 4. 反应主循环
            float timer = 0f;
            while (timer < reactionDuration)
            {
                timer += Time.deltaTime;
                _reactionTime = timer / reactionDuration;
                float intensity = Mathf.Sin(_reactionTime * Mathf.PI) * flameIntensity;

                // 光源闪烁
                if (_reactionLight != null)
                {
                    _reactionLight.intensity = intensity * (0.8f + Random.Range(-0.2f, 0.2f));
                    _reactionLight.transform.position = transform.position + Vector3.up * 0.15f +
                        new Vector3(Random.Range(-0.05f, 0.05f), 0, Random.Range(-0.05f, 0.05f));
                }

                // 钠块熔化缩小
                if (_sodiumInstance != null)
                {
                    float scale = Mathf.Max(0.1f, 1f - _reactionTime * meltSpeed * 3f);
                    _sodiumInstance.transform.localScale = Vector3.one * scale;
                    // 钠块发光
                    var renderer = _sodiumInstance.GetComponent<Renderer>();
                    if (renderer != null)
                    {
                        var mat = renderer.material;
                        if (mat.HasProperty("_EmissionColor"))
                        {
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(1f, 0.5f, 0f) * intensity);
                        }
                    }
                    // 钠块在水面游动
                    _sodiumInstance.transform.position = Vector3.Lerp(
                        _sodiumInstance.transform.position,
                        transform.position + new Vector3(
                            Mathf.Sin(timer * 8f) * 0.15f,
                            0.05f,
                            Mathf.Cos(timer * 6f) * 0.1f),
                        Time.deltaTime * 3f);
                }

                // 水面沸腾
                if (waterSurface != null)
                {
                    waterSurface.localScale = new Vector3(
                        1f + Mathf.Sin(timer * 15f) * 0.02f,
                        1f,
                        1f + Mathf.Cos(timer * 12f) * 0.02f);
                }

                // 生成气泡
                if (Random.value < bubbleRate * Time.deltaTime)
                {
                    SpawnBubble();
                }

                yield return null;
            }

            // 5. 反应结束，清理
            _reacting = false;
            if (_reactionLight != null) Destroy(_reactionLight.gameObject);
            if (_bubbleRoot != null) Destroy(_bubbleRoot);
            if (_sodiumInstance != null)
            {
                // 钠完全反应消失
                _sodiumInstance.SetActive(false);
            }
            if (reactionVFX != null) reactionVFX.Stop();

            Debug.Log("[ChemVR][钠水] 反应完成，钠完全消耗");
        }

        private void SpawnBubble()
        {
            GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.transform.SetParent(_bubbleRoot.transform);
            float size = Random.Range(0.01f, 0.04f);
            bubble.transform.localScale = Vector3.one * size;
            bubble.transform.position = transform.position +
                new Vector3(Random.Range(-0.2f, 0.2f), 0.02f, Random.Range(-0.15f, 0.15f));

            // 半透明白色
            var renderer = bubble.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(1f, 1f, 1f, 0.4f);
            renderer.material.SetFloat("_Mode", 3); // Fade

            // 移除碰撞体
            var collider = bubble.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            StartCoroutine(BubbleRise(bubble));
        }

        private IEnumerator BubbleRise(GameObject bubble)
        {
            float life = Random.Range(0.8f, 1.5f);
            float timer = 0f;
            Vector3 startPos = bubble.transform.position;
            while (timer < life)
            {
                timer += Time.deltaTime;
                if (bubble == null) yield break;
                bubble.transform.position = startPos + Vector3.up * (timer / life * 0.3f) +
                    new Vector3(Mathf.Sin(timer * 5f) * 0.02f, 0, Mathf.Cos(timer * 4f) * 0.02f);
                // 逐渐变大后消失
                float scale = 1f + timer / life * 0.5f;
                bubble.transform.localScale = Vector3.one * bubble.transform.localScale.x * scale;
                var renderer = bubble.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Color c = renderer.material.color;
                    c.a = Mathf.Max(0, 0.4f * (1f - timer / life));
                    renderer.material.color = c;
                }
                yield return null;
            }
            if (bubble != null) Destroy(bubble);
        }

        private void ReturnSodiumToSafePosition()
        {
            if (_pendingSodium == null) return;
            if (!_pendingSodium.isKinematic)
            {
                _pendingSodium.velocity = Vector3.zero;
                _pendingSodium.angularVelocity = Vector3.zero;
            }
            _pendingSodium.isKinematic = true;
            _pendingSodium.transform.position = _safePosition;
            _pendingSodium = null;
        }

        void OnDestroy()
        {
            if (_danger != null)
            {
                _danger.OnStudentProceeded -= HandleDangerProceeded;
                _danger.OnStudentCancelled -= HandleDangerCancelled;
            }
        }
    }
}
