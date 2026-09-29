using UnityEngine;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// 任务 4：真实读数与体积守恒判定。
    /// CheckMeasuredAmount：量取步骤完成条件（如 50±5 mL）。
    /// SplitTransfer：转移拆分（目标可接收量 + 溢出量），PourableLiquid 与自检共用，
    /// 保证体积守恒（源减少 = 目标增加 + 洒落）。
    /// </summary>
    public static class MeasurementJudge
    {
        /// <summary>
        /// 目标容器当前体积是否落在 [expected - tolerance, expected + tolerance]。
        /// </summary>
        public static bool CheckMeasuredAmount(LiquidContainer target, float expectedMl, float toleranceMl)
        {
            if (target == null) return false;
            return InRange(target.volume, expectedMl, toleranceMl);
        }

        public static bool InRange(float volume, float expectedMl, float toleranceMl)
        {
            return volume >= expectedMl - toleranceMl && volume <= expectedMl + toleranceMl;
        }

        /// <summary>
        /// 转移拆分：源移除 removed 后，目标可增加多少、溢出多少。
        /// （added + overflow == removed，守恒）
        /// </summary>
        public static (float added, float overflow) SplitTransfer(float currentTargetVolume, float targetMaxVolume, float removed)
        {
            float added = Mathf.Max(0f, Mathf.Min(removed, targetMaxVolume - currentTargetVolume));
            float overflow = removed - added;
            return (added, overflow);
        }
    }
}
