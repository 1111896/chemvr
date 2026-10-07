using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab.Chemistry
{
    /// <summary>
    /// 酚酞指示剂颜色变化：碱性溶液中变红，酸性/中性溶液中无色。
    /// 挂到含酚酞的液体容器上，监听液体类型和pH变化。
    /// </summary>
    [RequireComponent(typeof(LiquidContainer))]
    public class PhenolphthaleinIndicator : MonoBehaviour
    {
        [Tooltip("变红的pH阈值（通常8.2）")]
        public float colorChangePH = 8.2f;
        [Tooltip("红色材质")]
        public Material pinkMaterial;
        [Tooltip("无色材质")]
        public Material clearMaterial;

        private LiquidContainer _container;
        private Renderer _renderer;
        private bool _isPink;

        void Awake()
        {
            _container = GetComponent<LiquidContainer>();
            _renderer = GetComponent<Renderer>();
            if (_container != null)
            {
                _container.onLiquidChanged += OnLiquidChanged;
            }
        }

        void OnDestroy()
        {
            if (_container != null)
            {
                _container.onLiquidChanged -= OnLiquidChanged;
            }
        }

        private void OnLiquidChanged(LiquidContainer container)
        {
            // 简化判定：含NaOH且不含酸 → 红色；含酸 → 无色
            bool hasBase = container.type == LiquidType.SodiumHydroxide ||
                           container.type == LiquidType.DiluteSulfuricAcid && container.pH > colorChangePH;
            bool hasAcid = container.type == LiquidType.HydrochloricAcid ||
                           container.type == LiquidType.DiluteSulfuricAcid ||
                           container.type == LiquidType.ConcentratedSulfuricAcid;

            bool shouldBePink = hasBase && !hasAcid;

            if (shouldBePink != _isPink)
            {
                _isPink = shouldBePink;
                UpdateColor();
                Debug.Log($"[ChemVR][酚酞] 颜色变化: {(shouldBePink ? "变红（碱性）" : "褪色（酸性/中性）")}");
            }
        }

        private void UpdateColor()
        {
            if (_renderer == null) return;

            if (_isPink && pinkMaterial != null)
            {
                _renderer.material = pinkMaterial;
            }
            else if (!_isPink && clearMaterial != null)
            {
                _renderer.material = clearMaterial;
            }
            else
            {
                // 程序化颜色
                var mat = _renderer.material;
                if (mat != null)
                {
                    mat.color = _isPink ? new Color(1f, 0.4f, 0.7f, 0.6f) : new Color(1f, 1f, 1f, 0.2f);
                }
            }
        }

        /// <summary>强制设置颜色（用于演示）</summary>
        public void SetPink(bool pink)
        {
            _isPink = pink;
            UpdateColor();
        }
    }
}
