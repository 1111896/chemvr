using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 器材悬浮入场动画 + 环境光尘：
    /// 1. 实验开始时器材从下方/侧面平滑滑入并轻微弹跳（Cubic EaseOut）
    /// 2. 场景中持续漂浮微小光尘粒子（空气中尘埃在灯光下的效果）
    /// 3. 选中实验台时器材有轻微呼吸浮动
    /// </summary>
    public class ApparatusMotionEnhancer : MonoBehaviour
    {
        private static ApparatusMotionEnhancer _instance;
        private readonly List<ApparatusMotion> _motions = new List<ApparatusMotion>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (_instance != null || FindObjectOfType<ApparatusMotionEnhancer>() != null) return;
            var go = new GameObject("ApparatusMotionEnhancer");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ApparatusMotionEnhancer>();
            _instance.Invoke(nameof(SetupAmbientDust), 1f);
            _instance.Invoke(nameof(AnimateApparatusEntry), 1.5f);
        }

        // ========== 器材入场动画 ==========
        private void AnimateApparatusEntry()
        {
            // 找到所有实验器材（Beaker/Cylinder/Flask等）
            string[] apparatusTags = { "ChemVR Glassware", "Beaker", "Flask", "Cylinder", "TestTube", "Burette" };
            var all = FindObjectsOfType<Transform>(true);
            int index = 0;

            foreach (var t in all)
            {
                if (t == null) continue;
                bool isApparatus = false;
                foreach (var tag in apparatusTags)
                {
                    if (t.name.Contains(tag)) { isApparatus = true; break; }
                }
                if (!isApparatus) continue;

                // 错开入场时间
                float delay = 0.05f * (index % 15);
                StartCoroutine(EntryAnimation(t, delay));
                index++;
            }

            Debug.Log($"[ChemVR][器材动画] {index}个器材入场动画已启动");
        }

        private IEnumerator EntryAnimation(Transform target, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (target == null) yield break;

            Vector3 finalPos = target.position;
            Vector3 startPos = finalPos + Vector3.down * 0.5f + Random.insideUnitSphere * 0.1f;
            Quaternion finalRot = target.rotation;
            Quaternion startRot = Quaternion.Euler(finalRot.eulerAngles + new Vector3(Random.Range(-15f, 15f), Random.Range(-30f, 30f), Random.Range(-15f, 15f)));

            float duration = 0.7f;
            float elapsed = 0f;

            target.position = startPos;
            target.rotation = startRot;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                // Cubic EaseOut + 轻微回弹
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                float bounce = Mathf.Sin(t * Mathf.PI) * 0.05f * (1f - t);

                target.position = Vector3.Lerp(startPos, finalPos, ease) + Vector3.up * bounce;
                target.rotation = Quaternion.Slerp(startRot, finalRot, ease);
                yield return null;
            }

            target.position = finalPos;
            target.rotation = finalRot;
        }

        // ========== 环境光尘 ==========
        private void SetupAmbientDust()
        {
            // 在实验室主区域创建缓慢漂浮的光尘
            var dustGo = new GameObject("PS_AmbientDust");
            dustGo.transform.position = new Vector3(0f, 1.5f, 0f);

            var ps = dustGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 20f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.015f);
            main.startColor = new Color(0.7f, 0.85f, 1f, 0.4f);
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 15f;

            // 大区域盒形发射
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(8f, 3f, 6f);

            // 缓慢漂浮
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.05f);
            vel.y = new ParticleSystem.MinMaxCurve(0.08f);
            vel.z = new ParticleSystem.MinMaxCurve(0.05f);

            // 噪声让尘埃随机漂浮
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            noise.frequency = 0.5f;
            noise.scrollSpeed = 0.1f;

            // 颜色：微弱青白色
            var colorOL = ps.colorOverLifetime;
            colorOL.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.75f, 0.88f, 1f), 0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.2f), new GradientAlphaKey(0.4f, 0.8f), new GradientAlphaKey(0f, 1f) });
            colorOL.color = grad;

            var renderer = dustGo.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.material.SetFloat("_Mode", 1); // Transparent
            renderer.startColor = new Color(0.7f, 0.85f, 1f, 0.3f);

            ps.Play();
            Debug.Log("[ChemVR][器材动画] 环境光尘已创建");
        }

        // ========== 器材呼吸浮动（选中时）==========
        public static void AddBreathingMotion(Transform target, float amplitude = 0.02f, float frequency = 1.5f)
        {
            if (target == null) return;
            var motion = target.gameObject.GetComponent<ApparatusMotion>();
            if (motion == null) motion = target.gameObject.AddComponent<ApparatusMotion>();
            motion.amplitude = amplitude;
            motion.frequency = frequency;
        }

        private class ApparatusMotion { public float amplitude; public float frequency; }
    }

    /// <summary>挂在器材上的呼吸浮动组件</summary>
    public class ApparatusMotion : MonoBehaviour
    {
        public float amplitude = 0.02f;
        public float frequency = 1.5f;
        private Vector3 _baseLocalPos;
        private float _phase;

        private void Start()
        {
            _baseLocalPos = transform.localPosition;
            _phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            float y = Mathf.Sin(Time.time * frequency + _phase) * amplitude;
            transform.localPosition = _baseLocalPos + Vector3.up * y;
        }
    }
}
