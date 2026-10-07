using UnityEngine;
using ChemistryLab.Core;
using ChemistryLab.AI;
using System.Collections;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 氯气发生器（增强版）：盐酸倒入含高锰酸钾的烧瓶 → 检查通风橱 → 生成氯气。
    /// 特效：烧瓶内冒泡、黄绿色气体沿导管上升、尾气吸收瓶冒泡、反应光源。
    /// 所有特效程序化生成，不依赖外部粒子资源。
    /// </summary>
    [RequireComponent(typeof(LiquidContainer))]
    public class ChlorineGenerator : MonoBehaviour
    {
        [Tooltip("通风橱（未开拦截制氯）")]
        public ChlorineFumeHood hood;
        [Tooltip("氯气粒子（可选，没有则用程序化特效）")]
        public ParticleSystem chlorineParticles;
        [Tooltip("尾气吸收瓶（NaOH溶液）")]
        public Transform absorptionFlask;
        [Tooltip("导管末端位置")]
        public Transform tubeEnd;
        [Tooltip("发生器位置")]
        public Transform reportPosition;

        [Header("反应参数")]
        public float reactionDuration = 10f;
        public float gasColorIntensity = 0.6f;

        private LiquidContainer _flask;
        private bool _reactionStarted;
        private GameObject _gasRoot;
        private Light _reactionLight;
        private bool _reacting;

        void Awake()
        {
            _flask = GetComponent<LiquidContainer>();
            if (_flask != null) _flask.onLiquidChanged += OnFlaskChanged;
        }

        void OnDestroy()
        {
            if (_flask != null) _flask.onLiquidChanged -= OnFlaskChanged;
        }

        private void OnFlaskChanged(LiquidContainer container)
        {
            if (container.type != LiquidType.HydrochloricAcid) return;
            if (container.volume < 10f) return;

            Vector3 pos = reportPosition != null ? reportPosition.position : transform.position;

            if (hood != null && !hood.IsOpen)
            {
                _reactionStarted = false;
                var danger = ServiceLocator.Get<DangerWarningController>();
                if (danger != null)
                {
                    danger.TriggerDangerWarning(
                        DangerLevel.Critical,
                        "通风橱未开启！禁止直接制备氯气：氯气有毒，必须在通风橱内进行。",
                        pos,
                        "2KMnO4+16HCl→2KCl+2MnCl2+5Cl2↑+8H2O",
                        "氯气泄漏");
                }
                else
                {
                    Debug.LogError("[ChemVR][氯气] 未开通风橱制氯气被拦截（DangerWarningController不可用）");
                }
                return;
            }

            if (chlorineParticles != null && !chlorineParticles.isPlaying)
            {
                chlorineParticles.Play();
            }

            if (!_reactionStarted)
            {
                _reactionStarted = true;
                StartCoroutine(PlayChlorineReaction());
                ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pour", LiquidType.HydrochloricAcid, LiquidType.PotassiumPermanganate);
            }
        }

        private IEnumerator PlayChlorineReaction()
        {
            _reacting = true;
            Debug.Log("[ChemVR][氯气] 开始制氯反应");

            // 1. 创建黄绿色反应光源
            _reactionLight = new GameObject("ChlorineLight").AddComponent<Light>();
            _reactionLight.transform.position = transform.position + Vector3.up * 0.3f;
            _reactionLight.type = LightType.Point;
            _reactionLight.color = new Color(0.4f, 0.8f, 0.3f); // 黄绿色
            _reactionLight.range = 2f;
            _reactionLight.intensity = 0f;

            // 2. 创建气体根节点
            _gasRoot = new GameObject("ChlorineGas");
            _gasRoot.transform.position = transform.position;

            float timer = 0f;
            while (timer < reactionDuration)
            {
                timer += Time.deltaTime;
                float progress = timer / reactionDuration;
                float intensity = Mathf.Sin(progress * Mathf.PI) * gasColorIntensity;

                // 光源脉动
                if (_reactionLight != null)
                {
                    _reactionLight.intensity = intensity * (0.6f + Random.Range(-0.1f, 0.1f));
                }

                // 烧瓶内冒泡
                if (Random.value < 20f * Time.deltaTime)
                {
                    SpawnBubbleInFlask();
                }

                // 氯气沿导管上升（黄绿色粒子）
                if (Random.value < 15f * Time.deltaTime)
                {
                    SpawnChlorineGas();
                }

                // 尾气吸收瓶冒泡
                if (absorptionFlask != null && Random.value < 10f * Time.deltaTime)
                {
                    SpawnAbsorptionBubble();
                }

                yield return null;
            }

            // 清理
            _reacting = false;
            if (_reactionLight != null) Destroy(_reactionLight.gameObject);
            if (_gasRoot != null) Destroy(_gasRoot);
            if (chlorineParticles != null) chlorineParticles.Stop();

            Debug.Log("[ChemVR][氯气] 制氯反应完成");
        }

        private void SpawnBubbleInFlask()
        {
            GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.transform.SetParent(_gasRoot.transform);
            float size = Random.Range(0.008f, 0.025f);
            bubble.transform.localScale = Vector3.one * size;
            bubble.transform.position = transform.position +
                new Vector3(Random.Range(-0.03f, 0.03f), 0.05f, Random.Range(-0.03f, 0.03f));

            var renderer = bubble.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(0.7f, 0.9f, 0.6f, 0.5f);
            renderer.material.SetFloat("_Mode", 3);

            var collider = bubble.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            StartCoroutine(BubbleRise(bubble, 0.15f, 0.6f));
        }

        private void SpawnChlorineGas()
        {
            GameObject gas = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            gas.transform.SetParent(_gasRoot.transform);
            float size = Random.Range(0.02f, 0.06f);
            gas.transform.localScale = Vector3.one * size;

            // 从烧瓶顶部沿导管方向上升
            Vector3 start = transform.position + Vector3.up * 0.2f;
            if (tubeEnd != null)
            {
                gas.transform.position = start;
                StartCoroutine(GasFlowTo(gas, tubeEnd.position, 1.5f));
            }
            else
            {
                gas.transform.position = start + Vector3.up * Random.Range(0f, 0.3f);
                StartCoroutine(GasDissipate(gas));
            }

            var renderer = gas.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(0.5f, 0.8f, 0.3f, 0.4f); // 黄绿色
            renderer.material.SetFloat("_Mode", 3);

            var collider = gas.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
        }

        private void SpawnAbsorptionBubble()
        {
            GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.transform.SetParent(_gasRoot.transform);
            float size = Random.Range(0.01f, 0.03f);
            bubble.transform.localScale = Vector3.one * size;
            bubble.transform.position = absorptionFlask.position +
                new Vector3(Random.Range(-0.02f, 0.02f), 0.02f, Random.Range(-0.02f, 0.02f));

            var renderer = bubble.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(0.8f, 0.9f, 1f, 0.5f);
            renderer.material.SetFloat("_Mode", 3);

            var collider = bubble.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            StartCoroutine(BubbleRise(bubble, 0.1f, 0.8f));
        }

        private IEnumerator BubbleRise(GameObject bubble, float height, float life)
        {
            float timer = 0f;
            Vector3 start = bubble.transform.position;
            while (timer < life)
            {
                timer += Time.deltaTime;
                if (bubble == null) yield break;
                bubble.transform.position = start + Vector3.up * (timer / life * height) +
                    new Vector3(Mathf.Sin(timer * 6f) * 0.01f, 0, 0);
                var renderer = bubble.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Color c = renderer.material.color;
                    c.a = Mathf.Max(0, c.a * (1f - timer / life));
                    renderer.material.color = c;
                }
                yield return null;
            }
            if (bubble != null) Destroy(bubble);
        }

        private IEnumerator GasFlowTo(GameObject gas, Vector3 target, float duration)
        {
            float timer = 0f;
            Vector3 start = gas.transform.position;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                if (gas == null) yield break;
                gas.transform.position = Vector3.Lerp(start, target, timer / duration) +
                    new Vector3(Mathf.Sin(timer * 8f) * 0.01f, 0, Mathf.Cos(timer * 6f) * 0.01f);
                var renderer = gas.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Color c = renderer.material.color;
                    c.a = Mathf.Max(0, 0.4f * (1f - timer / duration));
                    renderer.material.color = c;
                }
                yield return null;
            }
            if (gas != null) Destroy(gas);
        }

        private IEnumerator GasDissipate(GameObject gas)
        {
            float timer = 0f;
            float life = 1.5f;
            Vector3 start = gas.transform.position;
            while (timer < life)
            {
                timer += Time.deltaTime;
                if (gas == null) yield break;
                gas.transform.position = start + Vector3.up * (timer / life * 0.3f);
                gas.transform.localScale *= 1.01f;
                var renderer = gas.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Color c = renderer.material.color;
                    c.a = Mathf.Max(0, 0.4f * (1f - timer / life));
                    renderer.material.color = c;
                }
                yield return null;
            }
            if (gas != null) Destroy(gas);
        }

        public void ForceReactionCheck()
        {
            if (_flask != null) OnFlaskChanged(_flask);
        }
    }
}
