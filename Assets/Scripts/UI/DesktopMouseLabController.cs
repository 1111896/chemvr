using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Unity.XR.CoreUtils;
using ChemistryLab.Apparatus;
using ChemistryLab.Interaction;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Desktop mouse fallback for the VR chemistry lab.
    /// Lets the user look around, grab equipment, move it, tilt it to pour,
    /// and stir without requiring a VR headset or controllers.
    /// </summary>
    public class DesktopMouseLabController : MonoBehaviour
    {
        [Header("Desktop Controls")]
        public float lookSpeed = 2.2f;
        public float moveSpeed = 1.8f;
        public float minGrabDistance = 0.35f;
        public float maxGrabDistance = 3.0f;
        public float objectMoveLerp = 14f;
        public float tiltStep = 12f;
        public KeyCode tiltPourKey = KeyCode.R;
        public KeyCode resetRotationKey = KeyCode.F;
        public KeyCode rotateLeftKey = KeyCode.Q;
        public KeyCode rotateRightKey = KeyCode.E;
        public KeyCode helpKey = KeyCode.F1;

        private Camera _cam;
        private Transform _camTransform;
        private float _pitch;
        private float _yaw;
        private bool _showHelp = false; // 默认收起操作帮助（F1 呼出），避免遮挡 3D 场景
        private bool _showcaseCaptureMode;

        private GameObject _grabbed;
        private XRGrabInteractable _grabInteractable;
        private PourableLiquid _pourable;
        private StirringRod _stir;
        private Scoopable _scoopable;
        private PhysicsStabilizer _stabilizer;
        private Rigidbody _rigidbody;
        private float _grabDistance;
        private Quaternion _grabStartRotation;
        private bool _inputEnabled = true;
        private bool _cameraMotionLocked;

        /// <summary>
        /// 演示模式接管相机：禁用键鼠的移动/旋转/抓取，退出后恢复。
        /// </summary>
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled) Drop();
        }

        public void SetCameraMotionLocked(bool locked)
        {
            _cameraMotionLocked = locked;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreateInEditorPlayMode()
        {
#if UNITY_EDITOR
            if (Object.FindObjectOfType<DesktopMouseLabController>() != null) return;
            var go = new GameObject("DesktopMouseLabController");
            go.AddComponent<DesktopMouseLabController>();
#endif
        }

        private void Awake()
        {
            _cam = Camera.main;
            if (_cam != null)
            {
                _camTransform = _cam.transform;
                Vector3 euler = _camTransform.rotation.eulerAngles;
                _pitch = euler.x > 180f ? euler.x - 360f : euler.x;
                _yaw = euler.y;
            }
        }

        private void Start()
        {
            if (IsVRDeviceActive())
            {
                enabled = false;
                return;
            }
            EnsureDesktopEventSystem();
        }

        private void Update()
        {
            if (IsVRDeviceActive())
            {
                Drop();
                return;
            }

            if (!_inputEnabled) return;

            if (_cam == null || _camTransform == null)
            {
                _cam = Camera.main;
                if (_cam != null) _camTransform = _cam.transform;
                return;
            }

            HandleCameraMovement();
            HandleObjectInteraction();

            if (GetKeyDown(helpKey)) _showHelp = !_showHelp;
        }

        public void SetShowcaseCaptureMode(bool enabled)
        {
            _showcaseCaptureMode = enabled;
            if (enabled) _showHelp = false;
        }

        private void HandleCameraMovement()
        {
            if (_cameraMotionLocked) return;

            Vector3 move = Vector3.zero;
            if (GetKey(KeyCode.W)) move += _camTransform.forward;
            if (GetKey(KeyCode.S)) move -= _camTransform.forward;
            if (GetKey(KeyCode.D)) move += _camTransform.right;
            if (GetKey(KeyCode.A)) move -= _camTransform.right;
            move.y = 0f;
            if (move.sqrMagnitude > 0.001f)
            {
                move.Normalize();
                _camTransform.position += move * (moveSpeed * Time.deltaTime);
            }

            if (IsMouseHeld(1))
            {
                Vector2 mouseDelta = GetMouseDelta();
                _yaw += mouseDelta.x * lookSpeed;
                _pitch -= mouseDelta.y * lookSpeed;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
                _camTransform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
        }

        private void HandleObjectInteraction()
        {
            if (IsMouseDown(0) && !IsPointerOverUI())
            {
                Ray ray = _cam.ScreenPointToRay(GetMousePosition());
                if (Physics.Raycast(ray, out RaycastHit hit, 30f))
                {
                    var grab = hit.collider.GetComponentInParent<XRGrabInteractable>();
                    if (grab != null && grab.isActiveAndEnabled)
                    {
                        Grab(grab.gameObject, hit.distance);
                    }
                }
            }

            if (IsMouseUp(0))
            {
                Drop();
            }

            if (_grabbed != null)
            {
                UpdateGrabbedObject();
            }
        }

        private void Grab(GameObject target, float hitDistance)
        {
            if (_grabbed == target) return;
            Drop();

            _grabbed = target;
            _grabDistance = Mathf.Clamp(hitDistance, minGrabDistance, maxGrabDistance);
            _grabStartRotation = target.transform.rotation;

            _grabInteractable = target.GetComponent<XRGrabInteractable>();
            _pourable = target.GetComponent<PourableLiquid>();
            _stir = target.GetComponent<StirringRod>();
            _scoopable = target.GetComponentInChildren<Scoopable>();
            _stabilizer = target.GetComponent<PhysicsStabilizer>();
            _rigidbody = target.GetComponent<Rigidbody>();

            _pourable?.BeginDesktopGrab();
            _stir?.BeginDesktopGrab();
            _scoopable?.BeginDesktopGrab();

            if (_stabilizer != null)
            {
                _stabilizer.BeginDesktopGrab();
            }
            else if (_rigidbody != null)
            {
                if (!_rigidbody.isKinematic)
                {
                    _rigidbody.velocity = Vector3.zero;
                    _rigidbody.angularVelocity = Vector3.zero;
                }

                _rigidbody.isKinematic = true;
                _rigidbody.useGravity = false;
            }
        }

        private void Drop()
        {
            if (_grabbed == null) return;

            _pourable?.EndDesktopGrab();
            _stir?.EndDesktopGrab();
            _scoopable?.EndDesktopGrab();

            if (_stabilizer != null)
            {
                _stabilizer.EndDesktopGrab();
            }
            else if (_rigidbody != null)
            {
                _rigidbody.isKinematic = false;
                _rigidbody.useGravity = true;
                _rigidbody.velocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }

            _grabbed = null;
            _grabInteractable = null;
            _pourable = null;
            _stir = null;
            _scoopable = null;
            _stabilizer = null;
            _rigidbody = null;
        }

        private void UpdateGrabbedObject()
        {
            float scroll = GetMouseScrollDelta();
            if (Mathf.Abs(scroll) > 0.001f)
            {
                _grabDistance = Mathf.Clamp(_grabDistance - scroll * 0.12f, minGrabDistance, maxGrabDistance);
            }

            Ray ray = _cam.ScreenPointToRay(GetMousePosition());
            Vector3 desired = ray.GetPoint(_grabDistance);
            _grabbed.transform.position = Vector3.Lerp(_grabbed.transform.position, desired, Time.deltaTime * objectMoveLerp);

            if (GetKeyDown(tiltPourKey))
            {
                _grabbed.transform.Rotate(Vector3.right, tiltStep, Space.Self);
            }

            if (GetKeyDown(resetRotationKey))
            {
                _grabbed.transform.rotation = _grabStartRotation;
            }

            if (GetKeyDown(rotateLeftKey))
            {
                _grabbed.transform.Rotate(Vector3.up, -tiltStep, Space.World);
            }

            if (GetKeyDown(rotateRightKey))
            {
                _grabbed.transform.Rotate(Vector3.up, tiltStep, Space.World);
            }
        }

        private static bool IsMouseDown(int button)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            bool inputSystemPressed = mouse != null &&
                (button == 0 ? mouse.leftButton.wasPressedThisFrame :
                 button == 1 ? mouse.rightButton.wasPressedThisFrame : false);
#if ENABLE_LEGACY_INPUT_MANAGER
            return inputSystemPressed || Input.GetMouseButtonDown(button);
#else
            return inputSystemPressed;
#endif
#else
            return Input.GetMouseButtonDown(button);
#endif
        }

        private static bool IsMouseUp(int button)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            bool inputSystemReleased = mouse != null &&
                (button == 0 ? mouse.leftButton.wasReleasedThisFrame :
                 button == 1 ? mouse.rightButton.wasReleasedThisFrame : false);
#if ENABLE_LEGACY_INPUT_MANAGER
            return inputSystemReleased || Input.GetMouseButtonUp(button);
#else
            return inputSystemReleased;
#endif
#else
            return Input.GetMouseButtonUp(button);
#endif
        }

        private static bool IsMouseHeld(int button)
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            bool inputSystemHeld = mouse != null &&
                (button == 0 ? mouse.leftButton.isPressed :
                 button == 1 ? mouse.rightButton.isPressed : false);
#if ENABLE_LEGACY_INPUT_MANAGER
            return inputSystemHeld || Input.GetMouseButton(button);
#else
            return inputSystemHeld;
#endif
#else
            return Input.GetMouseButton(button);
#endif
        }

        private static Vector2 GetMousePosition()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null) return mouse.position.ReadValue();
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.mousePosition;
#else
            return Vector2.zero;
#endif
#else
            return Input.mousePosition;
#endif
        }

        private static float GetMouseScrollDelta()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null) return mouse.scroll.ReadValue().y;
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.mouseScrollDelta.y;
#else
            return 0f;
#endif
#else
            return Input.mouseScrollDelta.y;
#endif
        }

        private static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse != null) return mouse.delta.ReadValue();
#if ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#else
            return Vector2.zero;
#endif
#else
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#endif
        }

        private static bool GetKey(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                switch (key)
                {
                    case KeyCode.W: if (keyboard.wKey.isPressed) return true; break;
                    case KeyCode.A: if (keyboard.aKey.isPressed) return true; break;
                    case KeyCode.S: if (keyboard.sKey.isPressed) return true; break;
                    case KeyCode.D: if (keyboard.dKey.isPressed) return true; break;
                    case KeyCode.R: if (keyboard.rKey.isPressed) return true; break;
                    case KeyCode.F: if (keyboard.fKey.isPressed) return true; break;
                    case KeyCode.Q: if (keyboard.qKey.isPressed) return true; break;
                    case KeyCode.E: if (keyboard.eKey.isPressed) return true; break;
                    case KeyCode.F1: if (keyboard.f1Key.isPressed) return true; break;
                }
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(key);
#else
            return false;
#endif
#else
            return Input.GetKey(key);
#endif
        }

        private static bool GetKeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                switch (key)
                {
                    case KeyCode.W: if (keyboard.wKey.wasPressedThisFrame) return true; break;
                    case KeyCode.A: if (keyboard.aKey.wasPressedThisFrame) return true; break;
                    case KeyCode.S: if (keyboard.sKey.wasPressedThisFrame) return true; break;
                    case KeyCode.D: if (keyboard.dKey.wasPressedThisFrame) return true; break;
                    case KeyCode.R: if (keyboard.rKey.wasPressedThisFrame) return true; break;
                    case KeyCode.F: if (keyboard.fKey.wasPressedThisFrame) return true; break;
                    case KeyCode.Q: if (keyboard.qKey.wasPressedThisFrame) return true; break;
                    case KeyCode.E: if (keyboard.eKey.wasPressedThisFrame) return true; break;
                    case KeyCode.F1: if (keyboard.f1Key.wasPressedThisFrame) return true; break;
                }
            }
#if ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
#else
            return Input.GetKeyDown(key);
#endif
        }

        private static bool IsPointerOverUI()
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        }

        private static bool IsVRDeviceActive()
        {
#if UNITY_2020_1_OR_NEWER
            // OpenXR 初始化失败（无头显/运行时异常）时 isDeviceActive 可能仍为 true，
            // 但没有任何可用的显示子系统在运行。此时应视为桌面模式，
            // 否则鼠标输入会被 XR 输入模块接管，窗口“点不了”。
            if (!UnityEngine.XR.XRSettings.isDeviceActive) return false;
            var displaySubsystems = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
            UnityEngine.SubsystemManager.GetSubsystems(displaySubsystems);
            for (int i = 0; i < displaySubsystems.Count; i++)
            {
                if (displaySubsystems[i] != null && displaySubsystems[i].running) return true;
            }
            return false;
#else
            return false;
#endif
        }

        private static void EnsureDesktopEventSystem()
        {
            if (IsVRDeviceActive()) return;
            if (EventSystem.current == null)
            {
                var go = new GameObject("Desktop EventSystem");
                go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                go.AddComponent<StandaloneInputModule>();
#endif
                return;
            }

#if ENABLE_INPUT_SYSTEM
            if (EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
            {
                EventSystem.current.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
            var legacy = EventSystem.current.GetComponent<StandaloneInputModule>();
            if (legacy != null) legacy.enabled = false;
#else
            if (EventSystem.current.GetComponent<StandaloneInputModule>() == null)
            {
                EventSystem.current.gameObject.AddComponent<StandaloneInputModule>();
            }
#endif

            var xr = EventSystem.current.GetComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            if (xr != null) xr.enabled = false;
        }

        private void OnGUI()
        {
            if (!_showHelp || _showcaseCaptureMode || IsVRDeviceActive()) return;

            GUIStyle box = new GUIStyle(GUI.skin.box);
            box.fontSize = 16;
            box.alignment = TextAnchor.UpperLeft;
            GUI.Box(new Rect(12f, 12f, 440f, 176f), GUIContent.none, box);
            GUIStyle label = new GUIStyle(GUI.skin.label);
            label.fontSize = 15;
            label.normal.textColor = Color.white;
            string help = "Desktop lab controls\n\nLeft click: grab equipment / click UI\nHold left + move mouse: move object\nScroll: push / pull object\nRight drag: look around\nWASD: move camera\nR: tilt to pour   F: reset   Q/E: rotate\nF1: hide this help";
            GUI.Label(new Rect(26f, 20f, 415f, 160f), help, label);
        }
    }
}
