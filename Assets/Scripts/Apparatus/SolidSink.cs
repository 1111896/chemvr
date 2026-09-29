using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 固体接收端（发生器/反应容器）：接收药勺转移的固体。
    /// </summary>
    public class SolidSink : MonoBehaviour
    {
        public SolidSubstance acceptedSubstance = SolidSubstance.None;
        [Tooltip("已接收的固体克数")]
        public float receivedAmount = 0f;

        public void AddSolid(SolidSubstance substance, float grams)
        {
            if (acceptedSubstance == SolidSubstance.None || acceptedSubstance == substance)
            {
                acceptedSubstance = substance;
                receivedAmount += grams;
            }
        }
    }
}
