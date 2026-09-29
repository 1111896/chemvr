using UnityEngine;
using TMPro;
using ChemistryLab.Core;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 容器标签——在 VR 中为容器显示液体信息
    /// </summary>
    public class ContainerLabel : MonoBehaviour
    {
        public TMP_Text nameText;
        public TMP_Text volumeText;
        public TMP_Text tempText;
        public GameObject warningIconObj;
        public float updateInterval = 0.5f;

        private LiquidContainer _container;
        private float _updateTimer;

        void Start()
        {
            _container = GetComponentInParent<LiquidContainer>();
            if (_container == null) enabled = false;
        }

        void Update()
        {
            _updateTimer += Time.deltaTime;
            if (_updateTimer < updateInterval || _container == null) return;
            _updateTimer = 0f;

            if (nameText) nameText.text = LiquidContainer.GetLiquidName(_container.type);
            if (volumeText) volumeText.text = _container.volume > 0.01f ? $"{_container.volume:F0}ml" : "空";
            if (tempText) tempText.text = $"{_container.temperature:F0}°C";
            if (warningIconObj) warningIconObj.SetActive(_container.temperature > 50f);

            // Face camera
            var cam = Camera.main;
            if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
