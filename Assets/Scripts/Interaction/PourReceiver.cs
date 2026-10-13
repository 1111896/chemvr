using UnityEngine;
using ChemistryLab;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// 任务 4：可接收容器口部（PourReceiver）。自动在容器顶部生成 trigger，
    /// 源液柱进入时高亮杯口（对准吸附提示）。
    /// </summary>
    [RequireComponent(typeof(LiquidContainer))]
    public class PourReceiver : MonoBehaviour
    {
        public LiquidContainer Container { get; private set; }

        [Tooltip("口部 trigger 半径（容器顶部）")]
        public float mouthRadius = 0.07f;
        [Tooltip("高亮颜色（对准时脉冲）")]
        public Color highlightColor = new Color(1f, 0.85f, 0.25f, 0.6f);

        private Transform _mouthTrigger;
        private MeshRenderer _highlightRenderer;
        private bool _highlighted;
        private float _pulse;

        void Awake()
        {
            Container = ResolvePrimaryContainer();
        }

        private LiquidContainer ResolvePrimaryContainer()
        {
            LiquidContainer[] candidates = GetComponents<LiquidContainer>();
            LiquidContainer best = null;
            int bestScore = int.MinValue;
            foreach (LiquidContainer candidate in candidates)
            {
                if (candidate == null) continue;
                int score = (candidate.volume > 0.01f ? 4 : 0) +
                            (candidate.type != LiquidType.None ? 2 : 0) +
                            (candidate.liquidRenderer != null ? 1 : 0);
                if (score > bestScore)
                {
                    best = candidate;
                    bestScore = score;
                }
            }
            return best;
        }

        void Start()
        {
            if (ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled)
                EnsureMouth();
        }

        void Update()
        {
            if (_highlighted && _highlightRenderer != null)
            {
                _pulse += Time.deltaTime * 4f;
                var c = highlightColor;
                c.a = 0.4f + Mathf.Sin(_pulse) * 0.18f;
                _highlightRenderer.material.color = c;
            }
        }

        /// <summary>
        /// 是否可接收该液体（空容器/同种液体/会发生反应（含危险反应由安全流程把关））。
        /// </summary>
        public bool CanReceive(LiquidType liquidType)
        {
            if (Container == null) return false;
            if (Container.volume <= 0.01f || Container.type == LiquidType.None || Container.type == liquidType) return true;
            return ChemicalReaction.HasReaction(Container.type, liquidType);
        }

        public void SetHighlighted(bool on)
        {
            if (_highlighted == on) return;
            _highlighted = on;
            if (_highlightRenderer != null) _highlightRenderer.gameObject.SetActive(on);
        }

        /// <summary>
        /// 口部 trigger 世界坐标（倾倒判定用）。
        /// </summary>
        public Vector3 MouthPosition
        {
            get
            {
                if (_mouthTrigger != null) return _mouthTrigger.position;
                if (ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled)
                {
                    EnsureMouth();
                    if (_mouthTrigger != null) return _mouthTrigger.position;
                }

                // Freeze baseline: derive the authored mouth position from
                // existing renderers without creating a trigger/highlight.
                Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0) return transform.position + Vector3.up * 0.12f;
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
                return new Vector3(bounds.center.x, bounds.max.y + 0.005f, bounds.center.z);
            }
        }

        private void EnsureMouth()
        {
            if (_mouthTrigger != null) return;

            Transform authoredMouth = transform.Find("PourMouth");
            if (authoredMouth != null)
            {
                _mouthTrigger = authoredMouth;
                _highlightRenderer = authoredMouth.GetComponentInChildren<MeshRenderer>(true);
                return;
            }
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled) return;

            var holder = new GameObject("PourMouth");
            holder.transform.SetParent(transform, false);
            var col = holder.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = mouthRadius;

            var renderers = GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(transform.position, Vector3.one * 0.2f);
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            holder.transform.position = new Vector3(bounds.center.x, bounds.max.y + 0.005f, bounds.center.z);

            var hl = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hl.name = "PourHighlight";
            hl.transform.SetParent(holder.transform, false);
            hl.transform.localScale = Vector3.one * 0.14f;
            var hlCol = hl.GetComponent<Collider>();
            if (hlCol != null)
            {
                hlCol.enabled = false;
                Destroy(hlCol);
            }
            _highlightRenderer = hl.GetComponent<MeshRenderer>();
            _highlightRenderer.sharedMaterial = MakeHighlightMaterial();
            _highlightRenderer.gameObject.SetActive(false);

            _mouthTrigger = holder.transform;
        }

        private static Material MakeHighlightMaterial()
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = new Color(1f, 0.85f, 0.25f, 0.6f);
            mat.SetFloat("_Mode", 3f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3100;
            return mat;
        }
    }
}
