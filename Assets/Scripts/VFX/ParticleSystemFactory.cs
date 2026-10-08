using UnityEngine;

namespace ChemistryLab.VFX
{
    /// <summary>
    /// 原生ParticleSystem粒子工厂：运行时创建高质量粒子系统，
    /// 替代简单GameObject模拟。提供气泡、蒸汽、火花、烟雾、火焰、
    /// 沉淀、爆炸闪光等预设，所有参数经过调校。
    /// </summary>
    public static class ParticleSystemFactory
    {
        // ========== 气泡 ==========
        public static ParticleSystem CreateBubbles(Transform parent, Vector3 localPos, float scale = 1f)
        {
            var go = new GameObject("PS_Bubbles");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 3f;
            main.startDelay = 0f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new Color(0.8f, 0.9f, 1f, 0.6f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 80;

            // 发射率
            var emission = ps.emission;
            emission.rateOverTime = 25f;

            // 形状：圆柱/圆盘
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;
            shape.arc = 360f;

            // 速度随生命周期（上升减速）
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.5f, new AnimationCurve(
                new Keyframe(0f, 1.2f),
                new Keyframe(0.7f, 0.6f),
                new Keyframe(1f, 0f)));
            vel.x = new ParticleSystem.MinMaxCurve(0.1f, AnimationCurve.EaseInOut(0, 0, 1, 0));

            // 大小变化
            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.3f),
                new Keyframe(0.5f, 1f),
                new Keyframe(1f, 0.1f)));

            // 颜色淡出
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.9f, 0.95f, 1f), 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.5f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = grad;

            // 渲染器
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.material.SetFloat("_Mode", 2); // Fade
            renderer.startColor = new Color(0.85f, 0.92f, 1f, 0.5f);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
            return ps;
        }

        // ========== 蒸汽 ==========
        public static ParticleSystem CreateSteam(Transform parent, Vector3 localPos, float scale = 1f)
        {
            var go = new GameObject("PS_Steam");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 4f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.startColor = new Color(0.9f, 0.92f, 0.95f, 0.4f);
            main.maxParticles = 60;
            main.gravityModifier = -0.05f; // 向上飘

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.06f;

            // 上升+扩散
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.8f, new AnimationCurve(
                new Keyframe(0f, 0.5f), new Keyframe(1f, 1.5f)));
            vel.x = new ParticleSystem.MinMaxCurve(0.15f);

            // 大小随生命周期增大（蒸汽扩散）
            var sizeOL = ps.sizeOverLifetime;
            sizeOL.enabled = true;
            sizeOL.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.3f), new Keyframe(0.7f, 1.5f), new Keyframe(1f, 2f)));

            // 颜色淡出
            var colorOL = ps.colorOverLifetime;
            colorOL.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(0.95f, 0.96f, 0.98f), 0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0.2f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOL.color = grad;

            // 噪声让蒸汽更自然
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.15f);
            noise.frequency = 2f;
            noise.scrollSpeed = 0.5f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.material.SetFloat("_Mode", 2);
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
            return ps;
        }

        // ========== 火花 ==========
        public static ParticleSystem CreateSparks(Transform parent, Vector3 localPos, Color color, float scale = 1f)
        {
            var go = new GameObject("PS_Sparks");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 2f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.01f, 0.03f);
            main.startColor = color;
            main.maxParticles = 100;
            main.gravityModifier = 1.5f; // 火花下落

            var emission = ps.emission;
            emission.rateOverTime = 30f;

            // 球形爆发
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.03f;

            // 颜色变暗
            var colorOL = ps.colorOverLifetime;
            colorOL.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(color, 0f),
                    new GradientColorKey(new Color(0.3f, 0.1f, 0f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOL.color = grad;

            // 拖尾
            var trails = ps.trails;
            trails.enabled = true;
            trails.lifetime = 0.2f;
            trails.dieWithParticles = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.5f, new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.trailMaterial = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2f;

            ps.Play();
            return ps;
        }

        // ========== 一次性爆发（爆炸/反应完成）==========
        public static ParticleSystem CreateBurst(Transform parent, Vector3 worldPos, Color color, int count = 50, float speed = 2f)
        {
            var go = new GameObject("PS_Burst");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.5f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = color;
            main.maxParticles = count * 2;
            main.gravityModifier = 0.8f;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.burstCount = 1;
            emission.SetBurst(0, new ParticleSystem.Burst(0f, count));

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;

            var colorOL = ps.colorOverLifetime;
            colorOL.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.3f), new GradientColorKey(new Color(0.1f, 0f, 0f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOL.color = grad;

            // 灯光
            var lights = ps.lights;
            lights.enabled = true;
            lights.light = new GameObject("BurstLight").AddComponent<Light>();
            lights.light.type = LightType.Point;
            lights.light.color = color;
            lights.light.intensity = 3f;
            lights.light.range = 3f;
            lights.light.gameObject.SetActive(false);
            lights.maxLights = 1;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.renderMode = ParticleSystemRenderMode.Billboard;

            ps.Play();
            Object.Destroy(go, 2f);
            return ps;
        }

        // ========== 烟雾（危险/反应）==========
        public static ParticleSystem CreateSmoke(Transform parent, Vector3 localPos, Color smokeColor, float scale = 1f)
        {
            var go = new GameObject("PS_Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 5f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
            main.startColor = new Color(smokeColor.r, smokeColor.g, smokeColor.b, 0.5f);
            main.maxParticles = 50;

            var emission = ps.emission;
            emission.rateOverTime = 8f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.05f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);

            var sizeOL = ps.sizeOverLifetime;
            sizeOL.enabled = true;
            sizeOL.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f), new Keyframe(1f, 2.5f)));

            var colorOL = ps.colorOverLifetime;
            colorOL.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(smokeColor, 0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.6f, 0f), new GradientAlphaKey(0.3f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colorOL.color = grad;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.3f;
            noise.frequency = 1.5f;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.material.SetFloat("_Mode", 2);

            ps.Play();
            return ps;
        }
    }
}
