using System;
using UnityEngine;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 固体物质（任务书避坑：固体不再塞进 LiquidType，液体/固体转移管线分开）。
    /// </summary>
    public enum SolidSubstance
    {
        None,
        SodiumBlock,          // 金属钠块（仅可被镊子夹取）
        ManganeseDioxide,     // 二氧化锰粉末
        PotassiumPermanganate,// 高锰酸钾粉末
        SodiumCarbonate       // 碳酸钠粉末
    }

    [Serializable]
    public class ApparatusItem
    {
        public GameObject prefab;
        public Vector3 localPosition;
        public Vector3 localEuler;
        public LiquidType initialLiquid;
        [Range(0f, 1f)] public float fillRatio;
        public SolidSubstance initialSolid;
        [Range(0f, 1f)] public float solidAmount;
    }

    /// <summary>
    /// 配置化实验布局（任务书 3.1）：每个高危实验对应一套工位 prefab。
    /// experimentId 与后端 exp_xxx 对齐；stationRootPrefab 为空表示使用默认桌面布局。
    /// </summary>
    [CreateAssetMenu(menuName = "ChemVR/Apparatus Layout", fileName = "ApparatusLayout")]
    public class ApparatusLayout : ScriptableObject
    {
        [Header("与 ExperimentFlowController 的 experiment.id 对齐")]
        public string experimentId;
        public string displayName;
        [Tooltip("整套工位 prefab；为空 = 使用默认桌面布局（酸稀释等液体实验）")]
        public GameObject stationRootPrefab;
        public ApparatusItem[] items;
        [Tooltip("工位相对 LabManager 的摆放位置")]
        public Vector3 stationLocalPosition = new Vector3(0f, 0f, 1.2f);
        [Tooltip("工位相对 LabManager 的朝向")]
        public Vector3 stationLocalEuler = Vector3.zero;
    }
}
