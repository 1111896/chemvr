using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Unity.XR.CoreUtils;
using TMPro;
using UnityEngine.UI;
using ChemistryLab.Core;
using ChemistryLab.Audio;
using ChemistryLab.AI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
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
        public float worldSpaceScale = 0.0008f;

        private bool _isOpen;
        private readonly List<GameObject> _allPanels = new();
        private CanvasGroup _canvasGroup;
        private Vector3 _originInitialPosition;
        private Quaternion _originInitialRotation;
        private bool _lastLeftMenuButton;
        private bool _lastRightMenuButton;
        private bool _toggledThisFrame;
        private float _menuBaseScale = 1f;

        void Awake()
        {
            ServiceLocator.Register(this);
            EnsureCanvasGroup();
        }
        void OnDestroy() => ServiceLocator.Unregister<VRHandMenu>();

        void Start()
        {
            DetachFromHudCanvas();
            Canvas menuCanvas = GetComponent<Canvas>();
            if (menuCanvas == null)
            {
                EnsureMenuCanvas();
                menuCanvas = GetComponent<Canvas>();
            }
            else if (menuCanvas.renderMode == RenderMode.WorldSpace)
            {
                ConfigureWorldSpaceCanvas(menuCanvas);
            }

            if (menuCanvas != null && menuCanvas.renderMode == RenderMode.WorldSpace &&
                (XRSettings.isDeviceActive || Application.platform == RuntimePlatform.Android) &&
                menuCanvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>() == null)
                menuCanvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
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
            EnsureSettingsPanel();
            EnsureControlButtons();
            WireMenuButtons();
            XROrigin origin = FindObjectOfType<XROrigin>();
            if (origin != null)
            {
                _originInitialPosition = origin.transform.position;
                _originInitialRotation = origin.transform.rotation;
            }
            EnsureCanvasGroup();
            CloseAll();
            if (mainMenuPanel) mainMenuPanel.SetActive(true);
            transform.localScale = Vector3.one * (IsWorldSpaceMenu() ? _menuBaseScale : 1f);
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = 0f;
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }
        }

        private void DetachFromHudCanvas()
        {
            VRWorldSpaceUI hud = GetComponentInParent<VRWorldSpaceUI>();
            if (hud == null) return;

            transform.SetParent(null, true);
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();

            RectTransform rect = GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.position = hud.transform.position;
                rect.rotation = hud.transform.rotation;
                rect.localScale = Vector3.one;
            }
            ConfigureWorldSpaceCanvas(canvas);

            GraphicRaycaster desktopRaycaster = GetComponent<GraphicRaycaster>();
            if (desktopRaycaster == null) desktopRaycaster = gameObject.AddComponent<GraphicRaycaster>();
            desktopRaycaster.enabled = false;
        }

        void Update()
        {
            EnsureXRRaycasterWhenReady();
#if ENABLE_INPUT_SYSTEM
            bool keyboardToggle = Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame;
#else
            bool keyboardToggle = Input.GetKeyDown(KeyCode.M);
#endif
            bool leftMenuButton = ReadMenuButton(XRNode.LeftHand);
            bool rightMenuButton = ReadMenuButton(XRNode.RightHand);
            bool xrToggle = (leftMenuButton && !_lastLeftMenuButton) ||
                            (rightMenuButton && !_lastRightMenuButton);
            _lastLeftMenuButton = leftMenuButton;
            _lastRightMenuButton = rightMenuButton;

            if (!_toggledThisFrame && (keyboardToggle || xrToggle))
            {
                ToggleMenu();
            }

            if (_isOpen && followHeadWhenOpen && headTransform) FollowHead();
            AnimateMenu();
        }

        private static bool ReadMenuButton(XRNode node)
        {
            XRInputDevice device = InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid &&
                device.TryGetFeatureValue(XRCommonUsages.menuButton, out bool pressed) &&
                pressed)
                return true;

            // Quest reserves the system/menu button for the platform UI. The
            // left controller's X button is available to the app and unused
            // by the lab's grab, activate, and locomotion bindings.
            if (node == XRNode.LeftHand &&
                device.isValid &&
                (device.characteristics & InputDeviceCharacteristics.Controller) != 0 &&
                device.TryGetFeatureValue(XRCommonUsages.primaryButton, out pressed) &&
                pressed)
                return true;

#if ENABLE_INPUT_SYSTEM
            string handUsage = node == XRNode.LeftHand ? "LeftHand" : "RightHand";
            for (int i = 0; i < InputSystem.devices.Count; i++)
            {
                UnityEngine.InputSystem.InputDevice inputDevice = InputSystem.devices[i];
                if (inputDevice == null || !inputDevice.added) continue;

                bool isRequestedHand = false;
                for (int usageIndex = 0; usageIndex < inputDevice.usages.Count; usageIndex++)
                {
                    if (inputDevice.usages[usageIndex] != new InternedString(handUsage)) continue;
                    isRequestedHand = true;
                    break;
                }
                if (!isRequestedHand) continue;

                ButtonControl menu = inputDevice.TryGetChildControl<ButtonControl>("menu");
                if (menu == null)
                    menu = inputDevice.TryGetChildControl<ButtonControl>("menuButton");
                if (menu == null && node == XRNode.LeftHand &&
                    inputDevice.layout.IndexOf("XRController", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    menu = inputDevice.TryGetChildControl<ButtonControl>("primaryButton");
                if (menu != null && menu.isPressed)
                    return true;
            }
#endif
            return false;
        }

        private void EnsureXRRaycasterWhenReady()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) return;
            if (canvas.renderMode != RenderMode.WorldSpace || !IsXRRuntimeReady()) return;
            if (canvas.worldCamera == null) canvas.worldCamera = Camera.main;
            bool xrReady = Application.platform == RuntimePlatform.Android || XRSettings.isDeviceActive;
            if (!xrReady) return;
            var raycaster = canvas.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            if (raycaster == null) raycaster = canvas.gameObject.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            raycaster.enabled = true;
        }

        private void EnsureMenuCanvas()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 10;
            ConfigureWorldSpaceCanvas(canvas);
            gameObject.AddComponent<GraphicRaycaster>();
        }

        private void ConfigureWorldSpaceCanvas(Canvas canvas)
        {
            if (canvas == null) return;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler != null) scaler.enabled = false;

            RectTransform rect = GetComponent<RectTransform>();
            if (rect != null) rect.sizeDelta = new Vector2(1000f, 680f);

            float parentScale = transform.parent != null
                ? Mathf.Max(Mathf.Abs(transform.parent.lossyScale.x), 0.0001f)
                : 1f;
            _menuBaseScale = GetWorldSpaceScale() / parentScale;
            transform.localScale = Vector3.one * _menuBaseScale;
        }

        private static bool IsXRRuntimeReady()
        {
            if (Application.platform == RuntimePlatform.Android) return true;
            if (!XRSettings.isDeviceActive) return false;
            var displays = new System.Collections.Generic.List<XRDisplaySubsystem>();
            SubsystemManager.GetSubsystems(displays);
            for (int i = 0; i < displays.Count; i++)
                if (displays[i] != null && displays[i].running) return true;
            return false;
        }

        public void ToggleMenu()
        {
            if (_toggledThisFrame) return;
            _toggledThisFrame = true;
            _isOpen = !_isOpen;
            Debug.Log($"[ChemVR][VR] Hand menu toggled: open={_isOpen}", this);
            if (_isOpen)
            {
                gameObject.SetActive(true);
                EnsureCanvasGroup();
                Canvas canvas = GetComponent<Canvas>();
                if (canvas != null && canvas.renderMode == RenderMode.WorldSpace)
                    transform.localScale = Vector3.one * _menuBaseScale;
                else
                    transform.localScale = Vector3.one;
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = 0f;
                    _canvasGroup.interactable = false;
                    _canvasGroup.blocksRaycasts = false;
                }
                foreach (GameObject panel in _allPanels)
                    if (panel != null) panel.transform.SetParent(transform, true);
                CloseAll();
                if (mainMenuPanel != null) mainMenuPanel.SetActive(true);
                PositionInFront();
            }
            else if (!IsWorldSpaceMenu() && _canvasGroup != null)
            {
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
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
            transform.position = Vector3.Lerp(transform.position, target, followSpeed * Time.unscaledDeltaTime);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(transform.position - headTransform.position), followSpeed * Time.unscaledDeltaTime);
        }

        private void AnimateMenu()
        {
            bool worldSpace = IsWorldSpaceMenu();
            if (worldSpace)
            {
                if (_canvasGroup != null)
                {
                    float targetAlpha = _isOpen ? 1f : 0f;
                    _canvasGroup.alpha = Mathf.MoveTowards(
                        _canvasGroup.alpha, targetAlpha, animationSpeed * Time.unscaledDeltaTime);
                    bool visible = _isOpen && _canvasGroup.alpha >= 0.95f;
                    _canvasGroup.interactable = visible;
                    _canvasGroup.blocksRaycasts = visible;
                }
                return;
            }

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
            if (_canvasGroup != null)
            {
                bool visible = _isOpen && _canvasGroup.alpha >= 0.95f;
                _canvasGroup.interactable = visible;
                _canvasGroup.blocksRaycasts = visible;
            }
        }

        private void LateUpdate()
        {
            _toggledThisFrame = false;
        }

        private bool IsWorldSpaceMenu()
        {
            Canvas canvas = GetComponent<Canvas>();
            return canvas != null && canvas.renderMode == RenderMode.WorldSpace;
        }

        private float GetWorldSpaceScale() =>
            worldSpaceScale <= 0.0001f ? 0.0008f : Mathf.Clamp(worldSpaceScale, 0.0001f, 0.01f);

        private void EnsureCanvasGroup()
        {
            if (_canvasGroup == null) _canvasGroup = GetComponent<CanvasGroup>();
            if (_canvasGroup == null) _canvasGroup = gameObject.AddComponent<CanvasGroup>();
            _canvasGroup.ignoreParentGroups = true;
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
                int capturedIndex = i;
                float y = 30f - i * 55f;
                GameObject row = new GameObject(names[i], typeof(RectTransform));
                row.transform.SetParent(settingsPanel.transform, false);
                RectTransform rowRect = row.GetComponent<RectTransform>();
                rowRect.anchorMin = new Vector2(0.5f, 0.5f);
                rowRect.anchorMax = new Vector2(0.5f, 0.5f);
                rowRect.anchoredPosition = new Vector2(0f, y);
                rowRect.sizeDelta = new Vector2(340f, 36f);

                GameObject labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelObject.transform.SetParent(row.transform, false);
                RectTransform labelRect = labelObject.GetComponent<RectTransform>();
                labelRect.anchorMin = new Vector2(0f, 0f);
                labelRect.anchorMax = new Vector2(0.28f, 1f);
                labelRect.offsetMin = Vector2.zero;
                labelRect.offsetMax = Vector2.zero;
                TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
                label.font = VRUIStyle.GetValidFontAsset();
                label.text = labels[i];
                label.fontSize = 14f;
                label.alignment = TextAlignmentOptions.MidlineLeft;
                label.color = Color.white;
                label.raycastTarget = false;

                GameObject sliderObject = new GameObject("Slider", typeof(RectTransform), typeof(UnityEngine.UI.Slider));
                sliderObject.transform.SetParent(row.transform, false);
                RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
                sliderRect.anchorMin = new Vector2(0.31f, 0.5f);
                sliderRect.anchorMax = new Vector2(0.82f, 0.5f);
                sliderRect.anchoredPosition = Vector2.zero;
                sliderRect.sizeDelta = new Vector2(0f, 24f);
                UnityEngine.UI.Slider slider = sliderObject.GetComponent<UnityEngine.UI.Slider>();
                slider.minValue = 0f;
                slider.maxValue = 1f;
                slider.value = initials[i];
                slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
                slider.navigation = new Navigation { mode = Navigation.Mode.None };

                GameObject backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(Image));
                backgroundObject.transform.SetParent(sliderObject.transform, false);
                RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
                backgroundRect.anchorMin = new Vector2(0f, 0.5f);
                backgroundRect.anchorMax = new Vector2(1f, 0.5f);
                backgroundRect.sizeDelta = new Vector2(0f, 8f);
                Image background = backgroundObject.GetComponent<Image>();
                background.color = new Color(0.12f, 0.20f, 0.22f, 1f);
                background.raycastTarget = true;

                GameObject fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
                fillAreaObject.transform.SetParent(sliderObject.transform, false);
                RectTransform fillAreaRect = fillAreaObject.GetComponent<RectTransform>();
                fillAreaRect.anchorMin = new Vector2(0f, 0.5f);
                fillAreaRect.anchorMax = new Vector2(1f, 0.5f);
                fillAreaRect.sizeDelta = new Vector2(-20f, 8f);

                GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                fillObject.transform.SetParent(fillAreaObject.transform, false);
                RectTransform fillRect = fillObject.GetComponent<RectTransform>();
                fillRect.anchorMin = new Vector2(0f, 0f);
                fillRect.anchorMax = new Vector2(0f, 1f);
                fillRect.pivot = new Vector2(0f, 0.5f);
                fillRect.sizeDelta = Vector2.zero;
                Image fill = fillObject.GetComponent<Image>();
                fill.color = VRUIStyle.AccentBright;
                fill.raycastTarget = false;

                GameObject slideAreaObject = new GameObject("Handle Slide Area", typeof(RectTransform));
                slideAreaObject.transform.SetParent(sliderObject.transform, false);
                RectTransform slideAreaRect = slideAreaObject.GetComponent<RectTransform>();
                slideAreaRect.anchorMin = new Vector2(0f, 0.5f);
                slideAreaRect.anchorMax = new Vector2(1f, 0.5f);
                slideAreaRect.sizeDelta = new Vector2(-20f, 24f);

                GameObject handleObject = new GameObject("Handle", typeof(RectTransform), typeof(Image));
                handleObject.transform.SetParent(slideAreaObject.transform, false);
                RectTransform handleRect = handleObject.GetComponent<RectTransform>();
                handleRect.anchorMin = new Vector2(0f, 0.5f);
                handleRect.anchorMax = new Vector2(0f, 0.5f);
                handleRect.sizeDelta = new Vector2(20f, 24f);
                Image handle = handleObject.GetComponent<Image>();
                handle.sprite = VRUIStyle.RoundedRect;
                handle.type = Image.Type.Sliced;
                handle.color = Color.white;
                handle.raycastTarget = true;

                slider.targetGraphic = handle;
                slider.fillRect = fillRect;
                slider.handleRect = handleRect;

                GameObject valueObject = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
                valueObject.transform.SetParent(row.transform, false);
                RectTransform valueRect = valueObject.GetComponent<RectTransform>();
                valueRect.anchorMin = new Vector2(0.86f, 0f);
                valueRect.anchorMax = new Vector2(1f, 1f);
                valueRect.offsetMin = Vector2.zero;
                valueRect.offsetMax = Vector2.zero;
                TextMeshProUGUI valueText = valueObject.GetComponent<TextMeshProUGUI>();
                valueText.font = VRUIStyle.GetValidFontAsset();
                valueText.fontSize = 13f;
                valueText.alignment = TextAlignmentOptions.MidlineRight;
                valueText.color = VRUIStyle.SecondaryText;
                valueText.raycastTarget = false;
                valueText.text = $"{slider.value * 100f:F0}%";

                slider.onValueChanged.AddListener(v =>
                {
                    setters[capturedIndex](v);
                    valueText.text = $"{v * 100f:F0}%";
                });
            }
        }
        public void ShowMainMenu() { CloseAll(); if (mainMenuPanel) mainMenuPanel.SetActive(true); }

        private void CloseAll()
        {
            for (int i = 0; i < _allPanels.Count; i++)
            {
                GameObject panel = _allPanels[i];
                if (panel == null) continue;
                if (panel.transform.parent != transform) panel.transform.SetParent(transform, true);
                panel.SetActive(false);
            }
        }

        public void ResetExperiment()
        {
            Time.timeScale = 1f;
            ServiceLocator.Get<DangerWarningController>()?.ResetForReplay();
            ServiceLocator.Get<ExperimentFlowController>()?.RestartExperiment();
            ShowMainMenu();
        }

        public void TogglePause()
        {
            bool pause = Time.timeScale > 0.01f;
            Time.timeScale = pause ? 0f : 1f;
            // Keep the menu itself fully interactive while the simulation is
            // paused. All menu animation and XR UI routing uses unscaled time.
            if (!pause) ServiceLocator.Get<ExperimentMonitor>()?.ResumeExperiment();
        }

        public void ResumeExperiment()
        {
            Time.timeScale = 1f;
            ServiceLocator.Get<ExperimentMonitor>()?.ResumeExperiment();
        }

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

        private void EnsureSettingsPanel()
        {
            bool created = false;
            if (settingsPanel == null)
            {
                Transform existing = transform.Find("SettingsPanel");
                if (existing != null)
                {
                    settingsPanel = existing.gameObject;
                }
                else
                {
                    settingsPanel = new GameObject("SettingsPanel", typeof(RectTransform), typeof(Image));
                    created = true;
                }
                if (settingsPanel.transform.parent != transform)
                    settingsPanel.transform.SetParent(transform, false);
            }

            RectTransform rect = settingsPanel.GetComponent<RectTransform>();
            if (rect == null) rect = settingsPanel.AddComponent<RectTransform>();
            if (created)
            {
                rect.sizeDelta = new Vector2(390f, 270f);
                rect.anchoredPosition = Vector2.zero;
            }
            Image background = settingsPanel.GetComponent<Image>();
            bool addedBackground = background == null;
            if (addedBackground) background = settingsPanel.AddComponent<Image>();
            if (created || addedBackground) background.color = VRUIStyle.GlassPanel;
            VRUIStyle.ApplyToPanel(background);
            AddManagedPanel(settingsPanel);

            if (settingsPanel.transform.Find("SettingsTitle") == null)
            {
                GameObject titleObject = new GameObject("SettingsTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                titleObject.transform.SetParent(settingsPanel.transform, false);
                RectTransform titleRect = titleObject.GetComponent<RectTransform>();
                titleRect.anchoredPosition = new Vector2(0f, 92f);
                titleRect.sizeDelta = new Vector2(330f, 32f);
                TextMeshProUGUI title = titleObject.GetComponent<TextMeshProUGUI>();
                title.font = VRUIStyle.GetValidFontAsset();
                title.text = "VR 设置";
                title.fontSize = 22f;
                title.alignment = TextAlignmentOptions.Center;
                title.color = Color.white;
                title.raycastTarget = false;
            }

            if (settingsPanel.transform.Find("SettingsBackButton") == null)
            {
                Button back = CreateMenuButton(settingsPanel.transform, "SettingsBackButton", "返回", new Vector2(110f, 36f), new Vector2(0f, -105f));
                back.onClick.AddListener(ShowMainMenu);
            }
        }

        private void EnsureControlButtons()
        {
            if (mainMenuPanel == null) return;
            CreateMenuButtonIfMissing("ResetExperimentButton", "重置实验", new Vector2(-80f, -42f), ResetExperiment);
            CreateMenuButtonIfMissing("SettingsButton", "设置", new Vector2(75f, -42f), ShowSettingsPanel);
            CreateMenuButtonIfMissing("PauseButton", "暂停/继续", new Vector2(-80f, -84f), TogglePause);
        }

        private void CreateMenuButtonIfMissing(string name, string label, Vector2 position, UnityEngine.Events.UnityAction action)
        {
            if (mainMenuPanel.transform.Find(name) != null) return;
            Button button = CreateMenuButton(mainMenuPanel.transform, name, label, new Vector2(150f, 36f), position);
            button.onClick.AddListener(action);
        }

        private static Button CreateMenuButton(Transform parent, string name, string label, Vector2 size, Vector2 position)
        {
            ButtonStyle style = label == "重置实验" ? ButtonStyle.Danger :
                                label == "返回" || label == "设置" || label == "暂停/继续"
                                    ? ButtonStyle.Secondary
                                    : ButtonStyle.Default;
            return VRUIStyle.CreateButton(parent, name, label, style, size, position);
        }

        private void WireMenuButtons()
        {
            if (mainMenuPanel == null) return;
            Button select = mainMenuPanel.transform.Find("SelectExperimentButton")?.GetComponent<Button>();
            if (select != null)
            {
                select.onClick.RemoveAllListeners();
                select.onClick.AddListener(() =>
                {
                    ServiceLocator.Get<ExperimentFlowController>()?.ShowSelectionPanel();
                    ToggleMenu();
                });
            }

            Button qa = mainMenuPanel.transform.Find("OpenQAButton")?.GetComponent<Button>();
            if (qa != null)
            {
                qa.onClick.RemoveAllListeners();
                qa.onClick.AddListener(() =>
                {
                    ServiceLocator.Get<ExperimentFlowController>()?.ShowQAPage();
                    ToggleMenu();
                });
            }

            Button close = mainMenuPanel.transform.Find("CloseMenuButton")?.GetComponent<Button>();
            if (close != null)
            {
                close.onClick.RemoveAllListeners();
                close.onClick.AddListener(ToggleMenu);
            }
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
                closeButton.anchoredPosition = new Vector2(75f, -100f);
                closeButton.sizeDelta = new Vector2(110f, 34f);
            }

            Button button = VRUIStyle.CreateButton(mainMenuPanel.transform, "PlayShowcaseButton", "演示模式",
                ButtonStyle.Primary, new Vector2(150f, 40f), new Vector2(-80f, -100f));
            button.onClick.AddListener(PlayShowcase);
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

            Button button = VRUIStyle.CreateButton(mainMenuPanel.transform, "RecenterViewButton", "视角回正",
                ButtonStyle.Primary, new Vector2(150f, 40f), new Vector2(-80f, -58f));
            button.onClick.AddListener(RecenterView);
        }
    }
}
