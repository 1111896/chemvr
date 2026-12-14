using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 高级反应特效增强器：屏幕震动、镜头光晕、粒子爆发、
    /// 危险操作屏幕边缘红色警告、实验完成庆祝效果。
    /// 纯视觉层，通过事件或静态方法触发。
    /// </summary>
    public class AdvancedReactionVFX : MonoBehaviour
    {
        private static AdvancedReactionVFX _instance;
        private Camera _mainCam;
        private Vector3 _originalCamPos;
        private Quaternion _originalCamRot;
        private bool _isShaking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null || FindObjectOfType<AdvancedReactionVFX>() != null) return;
            var go = new GameObject("AdvancedReactionVFX");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<AdvancedReactionVFX>();
        }

        void Start()
        {
            _mainCam = Camera.main;
            if (_mainCam != null)
            {
                _originalCamPos = _mainCam.transform.localPosition;
                _originalCamRot = _mainCam.transform.localRotation;
            }
        }

        /// <summary>触发屏幕震动</summary>
        public static void Shake(float duration = 0.3f, float magnitude = 0.05f)
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled || IsXRDisplayActive()) return;
            if (_instance != null) _instance.StartCoroutine(_instance.DoShake(duration, magnitude));
        }

        /// <summary>触发危险警告（桌面模式下屏幕边缘红色闪烁）</summary>
        public static void DangerWarning(float duration = 1f)
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled || IsXRDisplayActive()) return;
            if (_instance != null) _instance.StartCoroutine(_instance.DoDangerWarning(duration));
        }

        /// <summary>触发实验完成庆祝（桌面模式下彩带与闪光）</summary>
        public static void Celebrate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled || IsXRDisplayActive()) return;
            if (_instance != null) _instance.StartCoroutine(_instance.DoCelebrate());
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

        /// <summary>触发反应爆发（粒子+闪光+震动）</summary>
        public static void ReactionBurst(Vector3 position, Color color, float intensity = 1f)
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (_instance != null) _instance.StartCoroutine(_instance.DoReactionBurst(position, color, intensity));
        }

        private IEnumerator DoShake(float duration, float magnitude)
        {
            if (_isShaking || _mainCam == null) yield break;
            _isShaking = true;

            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float t = timer / duration;
                float currentMag = magnitude * (1f - t);

                _mainCam.transform.localPosition = _originalCamPos +
                    new Vector3(
                        Random.Range(-1f, 1f) * currentMag,
                        Random.Range(-1f, 1f) * currentMag,
                        Random.Range(-1f, 1f) * currentMag * 0.5f
                    );

                yield return null;
            }

            _mainCam.transform.localPosition = _originalCamPos;
            _isShaking = false;
        }

        private IEnumerator DoDangerWarning(float duration)
        {
            // 创建屏幕边缘红色警告（用一个全屏Quad）
            if (_mainCam == null) yield break;

            var shader = FindShader(true);
            if (shader == null) yield break;

            var warningGo = new GameObject("DangerWarningOverlay");
            warningGo.transform.SetParent(_mainCam.transform, false);
            warningGo.transform.localPosition = new Vector3(0, 0, 0.1f);
            warningGo.transform.localScale = new Vector3(2f, 2f, 1f);

            var meshFilter = warningGo.AddComponent<MeshFilter>();
            meshFilter.mesh = CreatePlaneMesh();
            var renderer = warningGo.AddComponent<MeshRenderer>();
            var mat = new Material(shader);
            mat.color = new Color(1f, 0f, 0f, 0f);
            renderer.material = mat;

            float timer = 0f;
            while (timer < duration)
            {
                timer += Time.unscaledDeltaTime;
                float pulse = Mathf.Sin(timer * 10f) * 0.5f + 0.5f;
                mat.color = new Color(1f, 0f, 0f, pulse * 0.3f);
                yield return null;
            }

            Destroy(warningGo);
        }

        private IEnumerator DoCelebrate()
        {
            if (_mainCam == null) yield break;

            var overlayShader = FindShader(true);
            var solidShader = FindShader(false);
            if (overlayShader == null || solidShader == null) yield break;

            // 闪光
            var flashGo = new GameObject("CelebrateFlash");
            flashGo.transform.SetParent(_mainCam.transform, false);
            flashGo.transform.localPosition = new Vector3(0, 0, 0.1f);
            flashGo.transform.localScale = new Vector3(2f, 2f, 1f);

            var meshFilter = flashGo.AddComponent<MeshFilter>();
            meshFilter.mesh = CreatePlaneMesh();
            var renderer = flashGo.AddComponent<MeshRenderer>();
            var mat = new Material(overlayShader);
            mat.color = new Color(1f, 1f, 0.8f, 0f);
            renderer.material = mat;

            // 淡入闪光
            float timer = 0f;
            while (timer < 0.2f)
            {
                timer += Time.unscaledDeltaTime;
                mat.color = new Color(1f, 1f, 0.8f, timer / 0.2f * 0.6f);
                yield return null;
            }

            // 彩带粒子（简化：用小球模拟）
            for (int i = 0; i < 30; i++)
            {
                var confetti = GameObject.CreatePrimitive(PrimitiveType.Cube);
                confetti.transform.position = _mainCam.transform.position + _mainCam.transform.forward * 2f +
                    new Vector3(Random.Range(-1f, 1f), Random.Range(0f, 1f), Random.Range(-0.5f, 0.5f));
                confetti.transform.localScale = Vector3.one * Random.Range(0.02f, 0.05f);
                var confettiMat = new Material(solidShader);
                confettiMat.color = new Color(Random.value, Random.value, Random.value, 1f);
                confetti.GetComponent<Renderer>().material = confettiMat;
                Destroy(confetti.GetComponent<Collider>());

                var rb = confetti.AddComponent<Rigidbody>();
                rb.velocity = new Vector3(Random.Range(-2f, 2f), Random.Range(2f, 5f), Random.Range(-1f, 1f));
                rb.angularVelocity = Random.insideUnitSphere * 5f;
                rb.useGravity = true;

                Destroy(confetti, 3f);
            }

            // 淡出闪光
            timer = 0f;
            while (timer < 0.5f)
            {
                timer += Time.unscaledDeltaTime;
                mat.color = new Color(1f, 1f, 0.8f, 0.6f * (1f - timer / 0.5f));
                yield return null;
            }

            Destroy(flashGo);
            Shake(0.2f, 0.02f);
        }

        private IEnumerator DoReactionBurst(Vector3 position, Color color, float intensity)
        {
            // 闪光光源
            var lightGo = new GameObject("ReactionBurstLight");
            lightGo.transform.position = position;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 3f * intensity;
            light.intensity = 0f;

            // 粒子爆发（小球模拟）
            var particleShader = FindShader(false);
            if (particleShader == null)
            {
                Destroy(lightGo);
                yield break;
            }

            for (int i = 0; i < 15; i++)
            {
                var particle = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                particle.transform.position = position;
                particle.transform.localScale = Vector3.one * Random.Range(0.01f, 0.03f) * intensity;
                var pMat = new Material(particleShader);
                pMat.color = color;
                if (pMat.HasProperty("_EmissionColor"))
                {
                    pMat.SetColor("_EmissionColor", color * 2f);
                    pMat.EnableKeyword("_EMISSION");
                }
                particle.GetComponent<Renderer>().material = pMat;
                Destroy(particle.GetComponent<Collider>());

                var rb = particle.AddComponent<Rigidbody>();
                rb.velocity = Random.insideUnitSphere * Random.Range(1f, 3f) * intensity;
                rb.useGravity = false;

                StartCoroutine(FadeAndDestroy(particle, 1f));
            }

            // 光源闪烁
            float timer = 0f;
            while (timer < 0.5f)
            {
                timer += Time.unscaledDeltaTime;
                light.intensity = Mathf.Sin(timer / 0.5f * Mathf.PI) * 5f * intensity;
                yield return null;
            }

            Destroy(lightGo);
            Shake(0.15f * intensity, 0.03f * intensity);
        }

        private static Shader FindShader(bool transparent)
        {
            if (transparent)
            {
                return Shader.Find("Unlit/Transparent") ??
                       Shader.Find("Legacy Shaders/Transparent/Diffuse") ??
                       Shader.Find("Legacy Shaders/Particles/Alpha Blended") ??
                       Shader.Find("Particles/Standard Unlit") ??
                       Shader.Find("Sprites/Default") ??
                       Shader.Find("Unlit/Color") ??
                       Shader.Find("Standard");
            }

            return Shader.Find("Standard") ??
                   Shader.Find("Diffuse") ??
                   Shader.Find("Unlit/Color") ??
                   Shader.Find("Sprites/Default");
        }

        private IEnumerator FadeAndDestroy(GameObject go, float lifetime)
        {
            float timer = 0f;
            var renderer = go.GetComponent<Renderer>();
            Material mat = renderer != null ? renderer.material : null;
            Color startColor = mat != null ? mat.color : Color.white;

            while (timer < lifetime)
            {
                timer += Time.unscaledDeltaTime;
                if (mat != null)
                {
                    Color c = startColor;
                    c.a = 1f - timer / lifetime;
                    mat.color = c;
                }
                if (go != null) go.transform.localScale *= 0.98f;
                yield return null;
            }

            if (go != null) Destroy(go);
        }

        private Mesh CreatePlaneMesh()
        {
            Mesh mesh = new Mesh();
            mesh.vertices = new Vector3[] {
                new(-1f, -1f, 0f), new(1f, -1f, 0f), new(1f, 1f, 0f), new(-1f, 1f, 0f)
            };
            mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            mesh.uv = new Vector2[] { new(0, 0), new(1, 0), new(1, 1), new(0, 1) };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
