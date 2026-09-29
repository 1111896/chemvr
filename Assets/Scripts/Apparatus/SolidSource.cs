using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab.Apparatus
{
    /// <summary>
    /// 固体源（粉末瓶/试剂瓶）：标记固体种类与存量，供药勺装填。
    /// </summary>
    public class SolidSource : MonoBehaviour
    {
        public SolidSubstance substance = SolidSubstance.None;
        public float amount = 20f;
    }
}
