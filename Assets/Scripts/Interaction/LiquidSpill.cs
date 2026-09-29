using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// 任务 4：洒落反馈（LiquidSpill）。贴地 quad decal + 液滴粒子，按洒落量增长面积。
    /// 连续洒落时合并到附近的 decal；提供 Clean()（抹布清理）。
    /// </summary>
    public class LiquidSpill : MonoBehaviour
    {
        static readonly List<LiquidSpill> _pool = new();
        static readonly List<LiquidSpill> _active = new();

        [Header("Decal")]
        public Transform decalTransform;
        public Renderer decalRenderer;
        [Header("Droplets")]
        public ParticleSystem droplets;
        [Header("State")]
        public float volume;
        public Color liquidColor = new Color(0.7f, 0.85f, 1f, 0.4f);
        public float maxAreaScale = 1.2f;

        private Material _decalMaterial;
        private bool _isActive;
        public bool IsActive => _isActive && gameObject.activeInHierarchy && volume > 0f;

        /// <summary>
        /// 预生成对象池（Editor 配置/首次洒落时调用）。
        /// </summary>
        public static void WarmPool(int count, Transform parent)
        {
            while (_pool.Count + _active.Count < count)
            {
                var spill = CreateSpillObject(parent);
                spill.gameObject.SetActive(false);
                _pool.Add(spill);
            }
        }

        /// <summary>
        /// 在指定位置洒落液体：合并到附近 decal 或新建。
        /// </summary>
        public static LiquidSpill Spill(Vector3 position, Color color, float amount, Transform parent)
        {
            WarmPool(8, parent);

            LiquidSpill best = null;
            float bestDist = 0.5f;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var s = _active[i];
                if (s == null) { _active.RemoveAt(i); continue; }
                float d = Vector3.Distance(s.transform.position, position);
                if (d < bestDist) { bestDist = d; best = s; }
            }

            if (best == null)
            {
                best = Acquire(parent);
                best.transform.position = GroundPosition(position);
                best.liquidColor = color;
                best.gameObject.SetActive(true);
                best._isActive = true;
                _active.Add(best);
            }

            best.Grow(amount);
            return best;
        }

        public void Grow(float amount)
        {
            volume += amount;
            UpdateVisuals();
        }

        public void Clean()
        {
            if (!_isActive) return;
            _isActive = false;
            volume = 0f;
            if (droplets != null)
            {
                droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (decalTransform != null) decalTransform.localScale = Vector3.zero;
            gameObject.SetActive(false);
            _active.Remove(this);
            if (!_pool.Contains(this)) _pool.Add(this);
        }

        private void UpdateVisuals()
        {
            float s = Mathf.Sqrt(volume) * 0.35f;
            s = Mathf.Clamp(s, 0.12f, maxAreaScale);
            if (decalTransform != null)
                decalTransform.localScale = new Vector3(s, 0.002f, s);
            if (droplets != null && !droplets.isPlaying) droplets.Play();
        }

        private static LiquidSpill Acquire(Transform parent)
        {
            if (_pool.Count == 0) return CreateSpillObject(parent);
            var s = _pool[_pool.Count - 1];
            _pool.RemoveAt(_pool.Count - 1);
            return s;
        }

        private static Vector3 GroundPosition(Vector3 position)
        {
            if (Physics.Raycast(position + Vector3.up * 0.3f, Vector3.down, out var hit, 1.5f))
                return new Vector3(position.x, hit.point.y + 0.002f, position.z);
            return new Vector3(position.x, 0f, position.z);
        }

        private static LiquidSpill CreateSpillObject(Transform parent)
        {
            var go = new GameObject("LiquidSpill");
            go.transform.SetParent(parent, false);
            var spill = go.AddComponent<LiquidSpill>();

            var decal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            decal.name = "Decal";
            decal.transform.SetParent(go.transform, false);
            decal.transform.localScale = new Vector3(0.3f, 0.002f, 0.3f);
            var decalCol = decal.GetComponent<Collider>();
            if (decalCol != null)
            {
                decalCol.isTrigger = true;
            }
            var marker = decal.AddComponent<SpillDecal>();
            marker.Owner = spill;
            spill.decalTransform = decal.transform;
            spill.decalRenderer = decal.GetComponent<Renderer>();
            spill._decalMaterial = MakeDecalMaterial();
            spill.decalRenderer.sharedMaterial = spill._decalMaterial;

            var psGo = new GameObject("Droplets");
            psGo.transform.SetParent(go.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startColor = new Color(0.7f, 0.85f, 1f, 0.35f);
            main.startSize = 0.015f;
            main.startLifetime = 0.6f;
            main.startSpeed = 0.05f;
            main.maxParticles = 60;
            var emission = ps.emission;
            emission.rateOverTime = 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 90f;
            shape.radius = 0.12f;
            spill.droplets = ps;

            return spill;
        }

        private static Material MakeDecalMaterial()
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(0.7f, 0.85f, 1f, 0.4f);
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3050;
            return mat;
        }

        void OnDestroy()
        {
            _pool.Remove(this);
            _active.Remove(this);
        }
    }
}
