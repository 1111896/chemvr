﻿using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Unity.XR.CoreUtils;
using TMPro;
using UnityEngine.UI;
using ChemistryLab.Core;
using ChemistryLab.Audio;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using XRInputDevice = UnityEngine.XR.InputDevice;
using XRCommonUsages = UnityEngine.XR.CommonUsages;

namespace ChemistryLab.UI
{
    [RequireComponent(typeof(CanvasGroup))]
    public class VRHandMenu : MonoBehaviour
    {
        [Header("Menu Panels")]
        public GameObject mainMenuPanel;
        public GameObject experimentPanel;
        public GameObject qaPanel;
        public GameObject settingsPanel;

        [Header("Positioning")]
        public Transform headTransform;
        public float menuDistance = 0.5f;
        public float menuHeight = -0.2f;
        public float followSpeed = 5f;
        public float animationSpeed = 8f;
        public bool followHeadWhenOpen = true;

        private bool _isOpen;
        private readonly List<GameObject> _allPanels = new();
        private CanvasGroup _canvasGroup;
        private bool _lastPrimaryButton;
        private Vector3 _originInitialPosition;
        private Quaternion _originInitialRotation;

        void Awake()
        {
            ServiceLocator.Register(this);
            EnsureCanvasGroup();
        }
        void OnDestroy() => ServiceLocator.Unregister<VRHandMenu>();

        void Start()
        {
            if (headTransform == null && Camera.main != null) headTransform = Camera.main.transform;
            if (mainMenuPanel == null) mainMenuPanel = transform.Find("MainMenuPanel")?.gameObject;
            if (experimentPanel == null) experimentPanel = transform.Find("ExperimentPanel")?.gameObject;
            if (qaPanel == null) qaPanel = transform.Find("QAPanel")?.gameObject;
            if (settingsPanel == null) settingsPanel = transform.Find("SettingsPanel")?.gameObject;

            AddManagedPanel(mainMenuPanel);
            AddManagedPanel(experimentPanel);
            AddManagedPanel(qaPanel);
            AddManagedPanel(settingsPanel);
            EnsureShowcaseButton();
            EnsureRecenterButton();
            XROrigin origin = FindObjectOfType<XROrigin>();
            if (origin != null)
            {
                _originInitialPosition = origin.transform.position;
                _originInitialRotation = origin.transform.rotation;
            }
            EnsureCanvasGroup();
            CloseAll();
            if (mainMenuPanel) mainMenuPanel.SetActive(true);
            transform.localScale = Vector3.zero;
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame) ToggleMenu();
#else
            if (Input.GetKeyDown(KeyCode.M) || Input.GetButtonDown("XR Left Primary Button")) ToggleMenu();
#endif
            bool primaryButton = false;
            XRInputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (leftHand.isValid) leftHand.TryGetFeatureValue(XRCommonUsages.primaryButton, out primaryButton);
            if (primaryButton && !_lastPrimaryButton) ToggleMenu();
            _lastPrimaryButton = primaryButton;
            if (_isOpen && followHeadWhenOpen && headTransform) FollowHead();
            AnimateMenu();
        }

        public void ToggleMenu()
        {
            _isOpen = !_isOpen;
            if (_isOpen)
            {
                gameObject.SetActive(true);
                PositionInFront();
            }
        }

        private void PositionInFront()
        {
            if (headTransform == null) return;
            var target = headTransform.position + headTransform.forward * menuDistance;
            target.y = headTransform.position.y + menuHeight;
            transform.position = target;
            transform.rotation = Quaternion.LookRotation(transform.position - headTransform.position);
        }

        private void FollowHead()
        {
            if (headTransform == null) return;
            var target = headTransform.position + headTransform.forward * menuDistance;
            target.y = headTransform.position.y + menuHeight;
            transform.position = Vector3.Lerp(transform.position, target, followSpeed * Time.deltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(transform.position - headTransform.position), followSpeed * Time.deltaTime);
        }

        private void AnimateMenu()
        {
            float target = _isOpen ? 1f : 0f;
            float current = transform.localScale.x;
            if (Mathf.Abs(current - target) > 0.01f)
            {
                float next = Mathf.MoveTowards(current, target, animationSpeed * Time.unscaledDeltaTime);
                transform.localScale = Vector3.one * next;
                if (_canvasGroup) _canvasGroup.alpha = next;
            }
            else if (!_isOpen && current < 0.01f && _canvasGroup)
                _canvasGroup.alpha = 0f;
        }

        private void EnsureCanvasGroup()
        {
            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        public void ShowExperimentPanel() { CloseAll(); if (experimentPanel) experimentPanel.SetActive(true); }
        public void ShowQAPanel() { CloseAll(); if (qaPanel) qaPanel.SetActive(true); }
        public void ShowSettingsPanel()
        {
            EnsureSettingsSliders();
            CloseAll();
            if (settingsPanel) settingsPanel.SetActive(true);
        }

        /// <summary>
        /// 任务 5.4：设置面板动态生成音量滑条（主音量/音效/语音），PlayerPrefs 持久化。
        /// </summary>
        private void EnsureSettingsSliders()
        {
            if (settingsPanel == null || settingsPanel.transform.Find("SliderMasterVolume") != null) return;
            if (ServiceLocator.Get<AudioManager>() == null) return;

            string[] names = { "SliderMasterVolume", "SliderSfxVolume", "SliderVoiceVolume" };
            string[] labels = { "主音量", "音效音量", "语音音量" };
            System.Action<float>[] setters =
            {
                v => ServiceLocator.Get<AudioManager>()?.SetMasterVolume(v),
                v => ServiceLocator.Get<AudioManager>()?.SetSfxVolume(v),
                v => ServiceLocator.Get<AudioManager>()?.SetVoiceVolume(v)
            };
            float[] initials =
            {
                ServiceLocator.Get<AudioManager>().MasterVolume,
                ServiceLocator.Get<AudioManager>().SfxVolume,
                ServiceLocator.Get<AudioManager>().VoiceVolume
            };

            for (int i = 0; i < names.Length; i++)
            {
                float y = 30f - i * 55f;
                GameObject row = new GameObject(names[i], typeof(RectTransform));
                row.transform.SetParent(settingsPanel.transform, false);
                RectTransform rowRect = row.GetComponent<RectTransform>();
                rowRect.anchorMin = new Vector2(0.5f, 0.5f);
                rowRect.anchorMax = new Vector2(0.5f, 0.5f);
                rowRect.anchoredPosition = new Vector2(0f, y);
                rowRect.sizeDelta = new Vector2(260f, 30f);

                GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObject.transform.SetParent(row.transform, false);
                RectTransform labelRect = labelObject.GetComponent<RectTransform>();
                labelRect.anchorMin = new Vector2(0f, 0.5f);
                labelRect.anchorMax = new Vector2(0.4f, 0.5f);
                labelRect.anchoredPosition = Vector2.zero;
                labelRect.sizeDelta = new Vector2(90f, 26f);
                TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
                label.font = VRUIStyle.GetValidFontAsset();
                label.text = labels[i];
                label.fontSize = 14f;
                label.alignment = TextAlignmentOptions.TopLeft;
                label.color = Color.white;
                label.raycastTarget = false;

                GameObject sliderObject = new GameObject("Slider", typeof(RectTransform), typeof(UnityEngine.UI.Slider));
                sliderObject.transform.SetParent(row.transform, false);
                RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
                sliderRect.anchorMin = new Vector2(0.42f, 0f);
                sliderRect.anchorMax = new Vector2(1f, 1f);
                sliderRect.anchoredPosition = Vector2.zero;
                sliderRect.sizeDelta = Vector2.zero;
                UnityEngine.UI.Slider slider = sliderObject.GetComponent<UnityEngine.UI.Slider>();
                slider.minValue = 0f;
                slider.maxValue = 1f;
                slider.value = initials[i];
                float captured = i;
                slider.onValueChanged.AddListener(v => setters[(int)captured](v));
            }
        }
        public void ShowMainMenu() { CloseAll(); if (mainMenuPanel) mainMenuPanel.SetActive(true); }

        private void CloseAll() { foreach (var p in _allPanels) if (p) p.SetActive(false); }

        public void ResetExperiment() { ServiceLocator.Get<ExperimentMonitor>()?.ResumeExperiment(); ShowMainMenu(); }

        /// <summary>
        /// Starts the same learner-driven sequence as F8. The button is created
        /// at runtime for older scenes that were saved before the showcase
        /// control was added to the editor setup tool.
        /// </summary>
        public void PlayShowcase()
        {
            VRShowcaseDirector director = ServiceLocator.Get<VRShowcaseDirector>();
            if (director == null) director = FindObjectOfType<VRShowcaseDirector>();
            if (director == null)
            {
                Debug.LogWarning("[VR Hand Menu] Showcase director is unavailable.");
                return;
            }

            director.PlayShowcase();
            if (_isOpen) ToggleMenu();
        }

        public void ToggleFlexibleMode()
        {
            var mon = ServiceLocator.Get<ExperimentMonitor>();
            if (mon) mon.isFlexibleControl = !mon.isFlexibleControl;
        }

        private void AddManagedPanel(GameObject panel)
        {
            if (panel == null || panel.transform.parent != transform) return;
            if (!_allPanels.Contains(panel)) _allPanels.Add(panel);
        }

        private void EnsureShowcaseButton()
        {
            if (mainMenuPanel == null || mainMenuPanel.transform.Find("PlayShowcaseButton") != null) return;

            // Older saved menus placed the only bottom action in the centre.
            // Move it aside before adding the showcase control so the two ray
            // targets do not overlap in the headset.
            RectTransform closeButton = mainMenuPanel.transform.Find("CloseMenuButton") as RectTransform;
            if (closeButton != null)
            {
                closeButton.anchoredPosition = new Vector2(75f, -83f);
                closeButton.sizeDelta = new Vector2(110f, 34f);
            }

            GameObject buttonObject = new GameObject("PlayShowcaseButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            buttonObject.transform.SetParent(mainMenuPanel.transform, false);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-80f, -83f);
            buttonRect.sizeDelta = new Vector2(150f, 40f);

            Image image = buttonObject.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = VRUIStyle.Accent;

            Outline outline = buttonObject.GetComponent<Outline>();
            outline.effectColor = VRUIStyle.AccentBright;
            outline.effectDistance = new Vector2(1f, -1f);

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.82f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.48f, 0.82f, 0.86f, 1f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            button.onClick.AddListener(PlayShowcase);

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = VRUIStyle.GetValidFontAsset();
            label.text = "演示模式";
            label.fontSize = 15f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
        }

        /// <summary>
        /// 视角回正 / 坐姿校准：将玩家传送回进入实验室时的初始位置与朝向。
        /// 优先走 TeleportationProvider（与传送同一套舒适机制），找不到时直接复位 XR Origin。
        /// </summary>
        public void RecenterView()
        {
            XROrigin origin = FindObjectOfType<XROrigin>();
            if (origin == null)
            {
                Debug.LogWarning("[VR Hand Menu] 未找到 XROrigin，无法回正视角。");
                return;
            }

            TeleportationProvider provider = origin.GetComponent<TeleportationProvider>();
            if (provider != null)
            {
                TeleportRequest request = new TeleportRequest
                {
                    destinationPosition = _originInitialPosition,
                    destinationRotation = _originInitialRotation,
                    matchOrientation = MatchOrientation.TargetUpAndForward
                };
                provider.QueueTeleportRequest(request);
            }
            else
            {
                origin.transform.SetPositionAndRotation(_originInitialPosition, _originInitialRotation);
            }

            if (_isOpen) ToggleMenu();
        }

        private void EnsureRecenterButton()
        {
            if (mainMenuPanel == null || mainMenuPanel.transform.Find("RecenterViewButton") != null) return;

            GameObject buttonObject = new GameObject("RecenterViewButton", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            buttonObject.transform.SetParent(mainMenuPanel.transform, false);
            RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-80f, -130f);
            buttonRect.sizeDelta = new Vector2(150f, 40f);

            Image image = buttonObject.GetComponent<Image>();
            image.sprite = VRUIStyle.RoundedRect;
            image.type = Image.Type.Sliced;
            image.color = VRUIStyle.Accent;

            Outline outline = buttonObject.GetComponent<Outline>();
            outline.effectColor = VRUIStyle.AccentBright;
            outline.effectDistance = new Vector2(1f, -1f);

            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.82f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.48f, 0.82f, 0.86f, 1f);
            colors.selectedColor = colors.highlightedColor;
            button.colors = colors;
            button.onClick.AddListener(RecenterView);

            GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(buttonObject.transform, false);
            RectTransform labelRect = labelObject.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = VRUIStyle.GetValidFontAsset();
            label.text = "视角回正";
            label.fontSize = 15f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
        }
    }
}
