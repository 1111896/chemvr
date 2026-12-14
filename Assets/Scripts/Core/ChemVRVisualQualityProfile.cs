using UnityEngine;

namespace ChemistryLab.Core
{
    /// <summary>运行时视觉质量档位。</summary>
    public enum ChemVRVisualQualityTier
    {
        Premium = 0,
        Ultimate = 1,
        DesktopCapture = 2
    }

    /// <summary>
    /// Built-in Render Pipeline 的显示策略资源，不拥有实验状态或交互数据。
    /// </summary>
    [CreateAssetMenu(
        fileName = "ChemVRVisualQualityProfile",
        menuName = "ChemVR/Visual Quality/Profile")]
    public sealed class ChemVRVisualQualityProfile : ScriptableObject
    {
        /// <summary>当前质量档位。</summary>
        public ChemVRVisualQualityTier tier = ChemVRVisualQualityTier.Premium;

        /// <summary>XR 眼纹理缩放。</summary>
        [Range(0.5f, 2f)]
        public float renderScale = 1f;

        /// <summary>MSAA 样本数，支持 0、2、4、8。</summary>
        [Range(0, 8)]
        public int msaaSamples = 2;

        /// <summary>相机是否使用 HDR。</summary>
        public bool hdr = true;

        /// <summary>是否生成相机深度纹理。</summary>
        public bool depthTexture = true;

        /// <summary>是否允许实时反射探针。</summary>
        public bool realtimeReflectionProbes;

        /// <summary>是否启用 PCVR 端低强度屏幕空间 AO。</summary>
        public bool screenSpaceAmbientOcclusion;

        /// <summary>是否启用 PCVR 体积光近似。</summary>
        public bool volumetricLight;

        /// <summary>是否启用 PCVR 焦散近似。</summary>
        public bool caustics;

        /// <summary>是否由外部 XR 插件启用固定注视点渲染。</summary>
        public bool fixedFoveatedRendering;

        /// <summary>粒子系统视觉数量倍率。</summary>
        [Range(0.1f, 1f)]
        public float particleMultiplier = 0.6f;

        /// <summary>额外逐像素灯数量上限。</summary>
        [Range(0, 8)]
        public int additionalLightLimit = 2;

        /// <summary>屏幕 Bloom 阈值。</summary>
        [Range(0f, 4f)]
        public float bloomThreshold = 1.1f;

        /// <summary>屏幕 Bloom 强度。</summary>
        [Range(0f, 1f)]
        public float bloomIntensity = 0.12f;

        /// <summary>是否在质量档位中保留内置后处理。</summary>
        public bool useBuiltinPostProcess = true;

        /// <summary>是否启用 ACES 近似色调映射。</summary>
        public bool enableAcesTonemapping = true;

        /// <summary>一体机是否保留轻量 Bloom。</summary>
        public bool bloomOnStandalone;

        /// <summary>VR 舒适暗角强度，默认保持关闭。</summary>
        [Range(0f, 1f)]
        public float vignetteIntensity;

        // Kept serialized for compatibility with assets produced by the
        // earlier visual-quality tool; Built-in ignores these fields.
        /// <summary>兼容旧资源的 URP Opaque Texture 字段。</summary>
        public bool opaqueTexture;

        /// <summary>兼容旧资源的 URP Opaque Texture 开关。</summary>
        public bool useUrpOpaqueTexture;

        /// <summary>兼容旧资源的 URP Volume 开关。</summary>
        public bool useUrpVolume;
    }
}
