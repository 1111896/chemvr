using UnityEngine;
using System.Collections;
using ChemistryLab.Core;

namespace ChemistryLab.Chemistry
{
    /// <summary>
    /// 浓硫酸稀释反应特效：酸入水时放热、溶液升温、水面蒸汽、烧杯发光。
    /// 挂到含浓硫酸的 LiquidContainer 上，监听 onLiquidChanged。
    /// </summary>
    [RequireComponent(typeof(LiquidContainer))]
    public class AcidDilutionEffect : MonoBehaviour
    {
        [Tooltip("蒸汽粒子系统（可选）")]
        public ParticleSystem steamParticles;
        [Tooltip("放热强度")]
        public float heatIntensity = 1.5f;

        private LiquidContainer _container;
        private Light _heatLight;
        private bool _reacting;

        void Awake()
        {
            _container = GetComponent<LiquidContainer>();
            if (_container != null) _container.onLiquidChanged += OnLiquidChanged;
        }

        void OnDestroy()
        {
            if (_container != null) _container.onLiquidChanged -= OnLiquidChanged;
        }

        private void OnLiquidChanged(LiquidContainer container)
        {
            // 检测到浓硫酸 + 水混合 → 触发稀释放热
            bool hasAcid = container.type == LiquidType.ConcentratedSulfuricAcid ||
                           container.type == LiquidType.DiluteSulfuricAcid;
            bool hasWater = container.type == LiquidType.Water ||
                            container.type == LiquidType.DiluteSulfuricAcid;

            if (hasAcid && hasWater && container.volume > 20f && !_reacting)
            {
                StartCoroutine(PlayDilutionHeat());
            }
        }

        private IEnumerator PlayDilutionHeat()
        {
            _reacting = true;
            Debug.Log("[ChemVR][稀释] 浓硫酸稀释放热反应开始");

            // 创建放热光源（橙红色）
            _heatLight = new GameObject("DilutionHeatLight").AddComponent<Light>();
            _heatLight.transform.position = transform.position + Vector3.up * 0.1f;
            _heatLight.type = LightType.Point;
            _heatLight.color = new Color(1f, 0.5f, 0.2f);
            _heatLight.range = 1.5f;
            _heatLight.intensity = 0f;

            // 播放蒸汽
            if (steamParticles != null) steamParticles.Play();

            // 温度飙升
            float startTemp = _container != null ? _container.temperature : 25f;
            float targetTemp = startTemp + 38f; // 浓硫酸稀释升温约38度

            float duration = 4f;
            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                float progress = timer / duration;
                float intensity = Mathf.Sin(progress * Mathf.PI) * heatIntensity;

                // 光源脉动
                if (_heatLight != null)
                {
                    _heatLight.intensity = intensity * (0.8f + Random.Range(-0.15f, 0.15f));
                }

                // 温度上升
                if (_container != null)
                {
                    _container.temperature = Mathf.Lerp(startTemp, targetTemp, progress);
                }

                // 烧杯发光
                var renderer = GetComponent<Renderer>();
                if (renderer != null && renderer.material.HasProperty("_EmissionColor"))
                {
                    renderer.material.EnableKeyword("_EMISSION");
                    renderer.material.SetColor("_EmissionColor", new Color(1f, 0.4f, 0.1f) * intensity * 0.3f);
                }

                // 程序化蒸汽粒子
                if (steamParticles == null && Random.value < 15f * Time.deltaTime)
                {
                    SpawnSteamParticle();
                }

                yield return null;
            }

            // 清理
            if (_heatLight != null) Destroy(_heatLight.gameObject);
            if (steamParticles != null) steamParticles.Stop();

            // 烧杯发光恢复
            var r = GetComponent<Renderer>();
            if (r != null && r.material.HasProperty("_EmissionColor"))
            {
                r.material.SetColor("_EmissionColor", Color.black);
            }

            _reacting = false;
            Debug.Log("[ChemVR][稀释] 稀释放热完成，最终温度: " + (_container != null ? _container.temperature : 0) + "°C");
        }

        private void SpawnSteamParticle()
        {
            GameObject steam = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            steam.transform.position = transform.position + Vector3.up * 0.15f +
                new Vector3(Random.Range(-0.05f, 0.05f), 0, Random.Range(-0.05f, 0.05f));
            steam.transform.localScale = Vector3.one * Random.Range(0.02f, 0.05f);

            var renderer = steam.GetComponent<Renderer>();
            renderer.material = new Material(Shader.Find("Standard"));
            renderer.material.color = new Color(1f, 1f, 1f, 0.3f);
            renderer.material.SetFloat("_Mode", 3);

            var collider = steam.GetComponent<Collider>();
            if (collider != null) Destroy(collider);

            StartCoroutine(SteamRise(steam));
        }

        private IEnumerator SteamRise(GameObject steam)
        {
            float life = Random.Range(1f, 2f);
            float timer = 0f;
            Vector3 start = steam.transform.position;
            while (timer < life)
            {
                timer += Time.deltaTime;
                if (steam == null) yield break;
                steam.transform.position = start + Vector3.up * (timer / life * 0.4f) +
                    new Vector3(Mathf.Sin(timer * 4f) * 0.03f, 0, Mathf.Cos(timer * 3f) * 0.02f);
                steam.transform.localScale *= 1.02f;
                var renderer = steam.GetComponent<Renderer>();
                if (renderer != null)
                {
                    Color c = renderer.material.color;
                    c.a = Mathf.Max(0, 0.3f * (1f - timer / life));
                    renderer.material.color = c;
                }
                yield return null;
            }
            if (steam != null) Destroy(steam);
        }
    }
}
