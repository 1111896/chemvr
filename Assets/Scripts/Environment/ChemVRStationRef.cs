using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab.Stations
{
    /// <summary>
    /// 导师实验站引用：站台 → 实验映射 + 高亮/聚焦点。
    /// 由 ChemVRLabStationsSetup 在场景中创建；运行时组件读取它定位导师与器材。
    /// </summary>
    public class ChemVRStationRef : MonoBehaviour
    {
        [Tooltip("站台对应的实验 id（exp_acid_dilution / exp_chlorine_preparation / exp_sodium_water）")]
        public string experimentId = "";

        [Tooltip("导师立绘投影锚点（MentorSlot）")]
        public Transform mentorSlot;

        [Tooltip("导师立绘贴图（全身）")]
        public Texture2D mentorPortrait;

        [Tooltip("导师名字")]
        public string mentorName = "实验导师·小蓝";

        [Tooltip("站台欢迎语（TTS 女声朗读）")]
        public string welcomeSpeech = "";

        [Tooltip("演示相机聚焦点（FocusPoint）")]
        public Transform focusPoint;

        [Tooltip("站台铭牌（TMP，用于高亮切换）")]
        public GameObject stationLabel;

        [Tooltip("站台上本实验的器材（用于选中时显示/隐藏）")]
        public List<GameObject> props = new List<GameObject>();

        private Renderer[] _cachedRenderers;
        private Material _platformMat;
        private Color _dimColor = new Color(0.35f, 0.40f, 0.48f, 1f);
        private Color _brightColor = new Color(0.15f, 0.85f, 0.95f, 1f);

        public void CollectProps()
        {
            props.Clear();
            foreach (Transform child in transform)
            {
                if (child == null) continue;
                if (child.name == "MentorSlot" || child.name == "FocusPoint") continue;
                props.Add(child.gameObject);
            }
        }

        public void SetHighlight(bool on)
        {
            // 铭牌与平台材质高亮/暗化
            if (stationLabel != null) stationLabel.SetActive(on);
            if (_cachedRenderers == null)
            {
                Renderer r = GetComponentInChildren<Renderer>();
                _cachedRenderers = r != null ? new[] { r } : new Renderer[0];
            }
            foreach (Renderer renderer in _cachedRenderers)
            {
                if (renderer == null) continue;
                Material mat = renderer.sharedMaterial;
                if (mat == null) continue;
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", on ? _brightColor * 0.8f : _dimColor * 0.15f);
            }
        }

        public static List<ChemVRStationRef> FindAllStations()
        {
            return new List<ChemVRStationRef>(FindObjectsOfType<ChemVRStationRef>(true));
        }

        public static ChemVRStationRef FindStation(string experimentId)
        {
            foreach (ChemVRStationRef s in FindAllStations())
            {
                if (s != null && s.experimentId == experimentId) return s;
            }
            return null;
        }
    }
}
