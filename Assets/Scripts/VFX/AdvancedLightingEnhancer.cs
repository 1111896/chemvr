using UnityEngine;
using System.Collections;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 高级灯光氛围增强器：实验台聚光、霓虹边缘光、动态阴影、
    /// 反应时灯光联动（放热变暖、产气变绿）、屏幕空间光晕模拟。
    /// 纯视觉层，营造高水平3D游戏的灯光氛围。
    /// </summary>
    public class AdvancedLightingEnhancer : MonoBehaviour
    {
        private static AdvancedLightingEnhancer _instance;
        private readonly System.Collections.Generic.List<Light> _spotLights = new System.Collections.Generic.List<Light>();
        private readonly System.Collections.Generic.List<Light> _neonLights = new System.Collections.Generic.List<Light>();
        private Light _mainSpot;
        private bool _enhanced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<AdvancedLightingEnhancer>() != null) return;
            var go = new GameObject("AdvancedLightingEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AdvancedLightingEnhancer>();
            _instance.Invoke(nameof(Enhance), 1f);
        }

        private void Enhance()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_enhanced) return;
            _enhanced = true;

            CreateMainSpotlight();
            CreateNeonAccentLights();
            CreateTableSpotlights();
            StartCoroutine(DynamicLightPulse());

            Debug.Log("[ChemVR][灯光] 高级灯光氛围增强完成");
        }

        /// <summary>主聚光灯：从上方照亮实验台，带软阴影</summary>
        private void CreateMainSpotlight()
        {
            var go = new GameObject("MainLabSpotlight");
            go.transform.position = new Vector3(0f, 3.5f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            _mainSpot = go.AddComponent<Light>();
            _mainSpot.type = LightType.Spot;
            _mainSpot.color = new Color(0.95f, 0.97f, 1f);
            _mainSpot.intensity = 2.5f;
            _mainSpot.range = 6f;
            _mainSpot.spotAngle = 70f;
            _mainSpot.shadows = LightShadows.Soft;
            _mainSpot.shadowStrength = 0.6f;
            _mainSpot.shadowBias = 0.05f;
        }

        /// <summary>霓虹边缘光：青色/品红色氛围灯，营造科技感</summary>
        private void CreateNeonAccentLights()
        {
            // 左墙青色霓虹
            CreateNeonLight(new Vector3(-2.8f, 1.5f, 0f), new Color(0f, 0.8f, 1f), 1.2f, 4f);
            // 右墙品红霓虹
            CreateNeonLight(new Vector3(2.8f, 1.5f, 0f), new Color(1f, 0.2f, 0.6f), 0.8f, 4f);
            // 后方蓝色霓虹
            CreateNeonLight(new Vector3(0f, 2f, -2.8f), new Color(0.3f, 0.5f, 1f), 1f, 5f);
        }

        private void CreateNeonLight(Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject("NeonLight_" + color.ToString());
            go.transform.position = pos;

            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;

            _neonLights.Add(light);

            // 霓虹灯管视觉（发光立方体）
            var tube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tube.name = "NeonTube";
            tube.transform.SetParent(go.transform);
            tube.transform.localPosition = Vector3.zero;
            tube.transform.localScale = new Vector3(0.03f, 1.2f, 0.03f);
            var mat = new Material(Shader.Find("Standard"));
            mat.color = color * 0.5f;
            mat.SetColor("_EmissionColor", color * 2f);
            mat.EnableKeyword("_EMISSION");
            mat.SetFloat("_Metallic", 0.5f);
            mat.SetFloat("_Glossiness", 0.8f);
            tube.GetComponent<Renderer>().material = mat;
            Destroy(tube.GetComponent<Collider>());
        }

        /// <summary>实验台聚光：每张桌子上方一个暖光聚光灯</summary>
        private void CreateTableSpotlights()
        {
            Vector3[] tablePositions = {
                new(0f, 2.8f, 1.2f),
                new(-1.8f, 2.8f, 0f),
                new(1.8f, 2.8f, 0f)
            };

            foreach (var pos in tablePositions)
            {
                var go = new GameObject("TableSpotlight");
                go.transform.position = pos;
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.color = new Color(1f, 0.95f, 0.85f);
                light.intensity = 1.8f;
                light.range = 4f;
                light.spotAngle = 45f;
                light.shadows = LightShadows.Hard;
                light.shadowStrength = 0.4f;

                _spotLights.Add(light);
            }
        }

        /// <summary>动态灯光脉动：霓虹灯呼吸、主光微闪</summary>
        private IEnumerator DynamicLightPulse()
        {
            while (true)
            {
                float t = Time.unscaledTime;

                // 主聚光微闪（模拟灯光不稳）
                if (_mainSpot != null)
                {
                    _mainSpot.intensity = 2.5f + Mathf.Sin(t * 3f) * 0.08f + Mathf.Sin(t * 7.3f) * 0.04f;
                }

                // 霓虹灯呼吸
                for (int i = 0; i < _neonLights.Count; i++)
                {
                    if (_neonLights[i] != null)
                    {
                        float baseIntensity = i == 0 ? 1.2f : i == 1 ? 0.8f : 1f;
                        _neonLights[i].intensity = baseIntensity * (0.85f + Mathf.Sin(t * 1.5f + i * 2f) * 0.15f);
                    }
                }

                // 实验台聚光微变化
                for (int i = 0; i < _spotLights.Count; i++)
                {
                    if (_spotLights[i] != null)
                    {
                        _spotLights[i].intensity = 1.8f + Mathf.Sin(t * 2f + i * 1.5f) * 0.1f;
                    }
                }

                yield return null;
            }
        }

        /// <summary>反应时灯光联动（放热变暖、产气变绿）</summary>
        public void SetReactionLightColor(Color color, float intensityBoost = 1.5f)
        {
            if (_mainSpot != null)
            {
                StartCoroutine(TransitionLightColor(_mainSpot, color, intensityBoost, 0.5f));
            }
        }

        private IEnumerator TransitionLightColor(Light light, Color targetColor, float targetIntensity, float duration)
        {
            Color startColor = light.color;
            float startIntensity = light.intensity;
            float timer = 0f;

            while (timer < duration)
            {
                timer += Time.deltaTime;
                float t = timer / duration;
                light.color = Color.Lerp(startColor, targetColor, t);
                light.intensity = Mathf.Lerp(startIntensity, targetIntensity, t);
                yield return null;
            }

            // 保持2秒后恢复
            yield return new WaitForSeconds(2f);

            timer = 0f;
            while (timer < duration)
            {
                timer += Time.deltaTime;
                float t = timer / duration;
                light.color = Color.Lerp(targetColor, new Color(0.95f, 0.97f, 1f), t);
                light.intensity = Mathf.Lerp(targetIntensity, 2.5f, t);
                yield return null;
            }
        }
    }
}
