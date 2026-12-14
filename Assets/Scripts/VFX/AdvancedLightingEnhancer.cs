using UnityEngine;
using System.Collections;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 高级灯光氛围增强器：实验台聚光、低亮度导光、动态阴影、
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
            if (ChemistryLab.Core.ChemVRVisualQualityDirector.IsVisualAuthorityActive) return;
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
            CreateTableSpotlights();

            Debug.Log("[ChemVR][灯光] Built-in 实验室补充光完成");
        }

        /// <summary>主聚光灯：从上方照亮实验台，带软阴影</summary>
        private void CreateMainSpotlight()
        {
            var go = new GameObject("MainLabSpotlight");
            go.transform.position = new Vector3(0f, 3.5f, 0f);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            _mainSpot = go.AddComponent<Light>();
            _mainSpot.type = LightType.Spot;
            _mainSpot.color = new Color(0.96f, 0.98f, 1f);
            _mainSpot.intensity = 1.05f;
            _mainSpot.range = 7f;
            _mainSpot.spotAngle = 78f;
            _mainSpot.shadows = LightShadows.Soft;
            _mainSpot.shadowStrength = 0.6f;
            _mainSpot.shadowBias = 0.05f;
        }

        /// <summary>低亮度导光：青绿安全色、琥珀任务色和冷色轮廓光</summary>
        private void CreateNeonAccentLights()
        {
            // 低亮度的青绿安全导光，避免把实验室变成霓虹舞台。
            CreateNeonLight(new Vector3(-2.8f, 1.5f, 0f), new Color(0.12f, 0.82f, 0.72f), 0.42f, 3.5f);
            // 右侧用暖琥珀作为任务灯补光；危险状态由反应特效单独使用红色。
            CreateNeonLight(new Vector3(2.8f, 1.5f, 0f), new Color(1f, 0.58f, 0.18f), 0.28f, 3.2f);
            // 后方保留一条很弱的冷色轮廓光，拉开空间层次。
            CreateNeonLight(new Vector3(0f, 2f, -2.8f), new Color(0.2f, 0.52f, 0.58f), 0.3f, 4f);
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
            var shader = Shader.Find("Standard") ??
                         Shader.Find("Unlit/Color");
            if (shader == null) return;
            var mat = new Material(shader);
            mat.color = color * 0.5f;
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", color * 1.2f);
                mat.EnableKeyword("_EMISSION");
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.5f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.8f);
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
                light.intensity = 0.58f;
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
                    _mainSpot.intensity = 1.05f + Mathf.Sin(t * 3f) * 0.03f + Mathf.Sin(t * 7.3f) * 0.015f;
                }

                // 霓虹灯呼吸
                for (int i = 0; i < _neonLights.Count; i++)
                {
                    if (_neonLights[i] != null)
                    {
                        float baseIntensity = i == 0 ? 0.32f : i == 1 ? 0.20f : 0.22f;
                        _neonLights[i].intensity = baseIntensity * (0.85f + Mathf.Sin(t * 1.5f + i * 2f) * 0.15f);
                    }
                }

                // 实验台聚光微变化
                for (int i = 0; i < _spotLights.Count; i++)
                {
                    if (_spotLights[i] != null)
                    {
                        _spotLights[i].intensity = 0.58f + Mathf.Sin(t * 2f + i * 1.5f) * 0.03f;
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
                light.color = Color.Lerp(targetColor, new Color(0.96f, 0.98f, 1f), t);
                light.intensity = Mathf.Lerp(targetIntensity, 1.05f, t);
                yield return null;
            }
        }
    }
}
