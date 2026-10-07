using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChemistryLab.Core
{
    /// <summary>
    /// VR 性能监控：实时帧率、帧时间、内存占用，可在大屏/HUD 显示，也可写入日志。
    /// 挂到任意常驻 GameObject 上即可。目标：Quest/PICO 72fps+，PC VR 90fps+。
    /// </summary>
    public class PerformanceMonitor : MonoBehaviour
    {
        [Header("显示")]
        public Text fpsText;
        public bool showOnScreen = true;
        public float updateInterval = 0.5f;

        [Header("日志")]
        public bool logToConsole = false;
        public float logInterval = 5f;

        private float _accumulator;
        private int _frames;
        private float _currentFps;
        private float _currentFrameTimeMs;
        private float _minFps = float.MaxValue;
        private float _maxFps;
        private readonly Queue<float> _fpsHistory = new();
        private const int HistorySize = 120;

        private float _logTimer;

        void Update()
        {
            _accumulator += Time.unscaledDeltaTime;
            _frames++;

            if (_accumulator >= updateInterval)
            {
                _currentFps = _frames / _accumulator;
                _currentFrameTimeMs = _accumulator / _frames * 1000f;
                _minFps = Mathf.Min(_minFps, _currentFps);
                _maxFps = Mathf.Max(_maxFps, _currentFps);

                _fpsHistory.Enqueue(_currentFps);
                if (_fpsHistory.Count > HistorySize) _fpsHistory.Dequeue();

                if (showOnScreen && fpsText != null)
                {
                    fpsText.text = $"FPS: {_currentFps:0.0} ({_currentFrameTimeMs:0.0}ms)\n" +
                                   $"Min: {_minFps:0.0}  Max: {_maxFps:0.0}\n" +
                                   $"Mem: {System.GC.GetTotalMemory(false) / 1024 / 1024:0}MB";
                }

                _accumulator = 0;
                _frames = 0;
            }

            if (logToConsole)
            {
                _logTimer += Time.unscaledDeltaTime;
                if (_logTimer >= logInterval)
                {
                    Debug.Log($"[Perf] FPS={_currentFps:0.0} FrameTime={_currentFrameTimeMs:0.0}ms " +
                              $"Min={_minFps:0.0} Max={_maxFps:0.0}");
                    _logTimer = 0;
                }
            }
        }

        /// <summary>获取平均帧率（最近 HistorySize 帧）</summary>
        public float GetAverageFps()
        {
            if (_fpsHistory.Count == 0) return 0;
            float sum = 0;
            foreach (var f in _fpsHistory) sum += f;
            return sum / _fpsHistory.Count;
        }

        /// <summary>获取 1% low（近似，取历史最低1%分位）</summary>
        public float GetOnePercentLow()
        {
            if (_fpsHistory.Count == 0) return 0;
            var arr = new List<float>(_fpsHistory);
            arr.Sort();
            int idx = Mathf.Max(0, (int)(arr.Count * 0.01f));
            return arr[idx];
        }

        /// <summary>重置统计</summary>
        public void Reset()
        {
            _minFps = float.MaxValue;
            _maxFps = 0;
            _fpsHistory.Clear();
        }
    }
}
