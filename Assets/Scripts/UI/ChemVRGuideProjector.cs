using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab;
using ChemistryLab.Core;
using ChemistryLab.Stations;
using ChemistryLab.Audio;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemistryLab.UI
{
    /// <summary>
    /// 导师立绘投影：每张实验桌旁一个动漫女导师（AI 生成立绘 Quad 投影），
    /// 悬浮呼吸 + 面向玩家 + 发光底座；鼠标/手柄点击 → "开启本次实验？" 交互菜单，
    /// 确认后选择实验并由女声 TTS 引导（说话时投影脉动发光）。
    /// </summary>
    public class ChemVRGuideProjector : MonoBehaviour
    {
        private const float PortraitWidth = 1.5f;
        private const float PortraitHeight = 2.25f;

        private class StationVisual
        {
            public ChemVRStationRef stationRef;
            public Transform portrait;
            public Renderer portraitRenderer;
            public Transform baseGlow;
            public Renderer baseGlowRenderer;
            public GameObject menuCanvas;
            public TMPro.TextMeshPro namePlate;
            public bool menuOpen;
        }

        private readonly List<StationVisual> _visuals = new List<StationVisual>();
        private bool _built;
        private bool _buildFailed;
        private bool _listeningTts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (FindObjectOfType<ChemVRGuideProjector>() != null) return;
            var go = new GameObject("ChemVRGuideProjector");
            go.AddComponent<ChemVRGuideProjector>();
        }

        private void Update()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.AutomaticVisualEnhancementsEnabled) return;
            if (!_built && !_buildFailed) TryBuild();
            if (_visuals.Count == 0) return;

            float now = Time.time;
            Camera cam = Camera.main;
            for (int i = 0; i < _visuals.Count; i++)
            {
                StationVisual v = _visuals[i];
                if (v == null || v.stationRef == null) continue;

                // 悬浮呼吸
                Vector3 basePos = v.stationRef.mentorSlot.position;
                v.portrait.position = basePos + Vector3.up * (0.06f + Mathf.Sin(now * 1.1f + i) * 0.05f);

                // 面向玩家（仅水平旋转）
                if (cam != null)
                {
                    Vector3 dir = cam.transform.position - v.portrait.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                    {
                        Quaternion target = Quaternion.LookRotation(dir.normalized);
                        v.portrait.rotation = Quaternion.Slerp(v.portrait.rotation, target, Time.deltaTime * 2.5f);
                    }
                }

                // 说话脉动
                float pulse = _listeningTts ? 1f + Mathf.Sin(now * 5f) * 0.08f : 1f + Mathf.Sin(now * 1.6f + i) * 0.03f;
                v.portrait.localScale = new Vector3(pulse, pulse, 1f);
                if (v.baseGlowRenderer != null)
                {
                    float glow = _listeningTts ? 1.6f : 0.55f + Mathf.Sin(now * 1.4f + i * 1.7f) * 0.15f;
                    Material mat = v.baseGlowRenderer.sharedMaterial;
                    if (mat != null && mat.HasProperty("_EmissionColor"))
                        mat.SetColor("_EmissionColor", new Color(0.1f, 0.7f, 0.9f, 1f) * glow);
                }
            }

            // 桌面鼠标点击检测（含 VR 手柄射线：XR 下用射线）
            if (Input.GetMouseButtonDown(0))
            {
                Ray ray = Camera.main != null ? Camera.main.ScreenPointToRay(Input.mousePosition) : new Ray();
                HandleRaycast(ray);
            }
        }

        private void HandleRaycast(Ray ray)
        {
            if (Physics.Raycast(ray, out RaycastHit hit, 30f))
            {
                for (int i = 0; i < _visuals.Count; i++)
                {
                    StationVisual v = _visuals[i];
                    if (v == null || v.portrait == null) continue;
                    if (hit.collider.transform.IsChildOf(v.portrait))
                    {
                        ToggleMenu(v);
                        return;
                    }
                }
            }
        }

        private void ToggleMenu(StationVisual v)
        {
            if (v.menuCanvas == null) BuildMenu(v);
            v.menuOpen = !v.menuOpen;
            v.menuCanvas.SetActive(v.menuOpen);
            if (v.menuOpen)
            {
                // 女声欢迎
                if (TTSSpeaker.Instance != null)
                {
                    string speech = string.IsNullOrEmpty(v.stationRef.welcomeSpeech)
                        ? "你好呀，我是实验导师小蓝。" + v.stationRef.stationLabel.GetComponent<TMPro.TextMeshPro>().text + "，要现在开始吗？"
                        : v.stationRef.welcomeSpeech;
                    _listeningTts = true;
                    TTSSpeaker.Instance.Speak(speech, () => _listeningTts = false);
                }
            }
        }

        private void TryBuild()
        {
            List<ChemVRStationRef> stations = ChemVRStationRef.FindAllStations();
            if (stations.Count == 0) return;
            bool captureRun = IsCaptureRun();
            try
            {
                foreach (ChemVRStationRef stationRef in stations)
                {
                    if (stationRef == null || stationRef.mentorSlot == null) continue;
                    // The capture composition focuses the acid-dilution bench.
                    // Do not let the other seven station portraits appear at
                    // the edges of the desktop mirror and duplicate the mentor.
                    if (captureRun && !string.Equals(
                            stationRef.experimentId, "exp_acid_dilution",
                            StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (_visuals.Exists(v => v.stationRef == stationRef)) continue;
                    _visuals.Add(BuildStationVisual(stationRef));
                }
                _built = true;
            }
            catch (System.Exception exception)
            {
                _buildFailed = true;
                Debug.LogError("[ChemVR][VR] Mentor projector disabled after build failure: " + exception.Message, this);
            }
        }

        private static bool IsCaptureRun()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "-chemvr-capture", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private StationVisual BuildStationVisual(ChemVRStationRef stationRef)
        {
            var v = new StationVisual { stationRef = stationRef };

            // 立绘投影 Quad
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "MentorPortrait";
            quad.transform.SetParent(stationRef.mentorSlot, false);
            quad.transform.localScale = new Vector3(PortraitWidth, PortraitHeight, 1f);
            quad.transform.localPosition = Vector3.zero;

            Renderer portraitRenderer = quad.GetComponent<Renderer>();
            Material mat = CreateMaterialWithFallback(
                new[] { "Unlit/Texture", "Sprites/Default", "Unlit/Color" },
                portraitRenderer != null ? portraitRenderer.sharedMaterial : null);
            if (stationRef.mentorPortrait != null)
            {
                if (mat != null && mat.HasProperty("_MainTex")) mat.mainTexture = stationRef.mentorPortrait;
                if (mat != null && mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(1f, 1f, 1f, 1f));
            }
            else
            {
                if (mat != null && mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.35f, 0.6f, 0.9f, 0.8f));
            }
            if (mat != null && portraitRenderer != null) portraitRenderer.sharedMaterial = mat;

            // 背面也显示（双面）
            quad.GetComponent<Renderer>().enabled = true;

            // 交互碰撞体
            var collider = quad.AddComponent<BoxCollider>();
            collider.size = new Vector3(1f, 1f, 0.02f);

            // The old mentor path only listened for desktop mouse clicks. In a
            // headset that made the portrait look alive but impossible to
            // select, so the experiment never reached a usable VR entry point.
            // Give every portrait a real XRI select target and open the same
            // menu used by the desktop raycast.
            var interactable = quad.AddComponent<XRSimpleInteractable>();
            interactable.selectEntered.AddListener(_ => ToggleMenu(v));

            v.portrait = quad.transform;
            v.portraitRenderer = quad.GetComponent<Renderer>();

            // 发光底座
            var glow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glow.name = "MentorGlow";
            glow.transform.SetParent(stationRef.mentorSlot, false);
            glow.transform.localPosition = new Vector3(0f, -1.18f, 0f);
            glow.transform.localScale = new Vector3(1.1f, 0.03f, 0.7f);
            Renderer glowRenderer = glow.GetComponent<Renderer>();
            Material glowMat = CreateMaterialWithFallback(
                new[] { "Standard", "Unlit/Color" },
                glowRenderer != null ? glowRenderer.sharedMaterial : null);
            if (glowMat != null)
            {
                if (glowMat.HasProperty("_EmissionColor"))
                {
                    glowMat.EnableKeyword("_EMISSION");
                    glowMat.SetColor("_EmissionColor", new Color(0.1f, 0.7f, 0.9f, 1f) * 0.6f);
                }
                if (glowMat.HasProperty("_Color")) glowMat.SetColor("_Color", new Color(0.1f, 0.7f, 0.9f, 0.65f));
                if (glowRenderer != null) glowRenderer.sharedMaterial = glowMat;
            }
            v.baseGlow = glow.transform;
            v.baseGlowRenderer = glow.GetComponent<Renderer>();

            // 名字铭牌
            GameObject plate = CreateWorldLabel("MentorName", stationRef.mentorName, 0.34f,
                new Vector3(0f, PortraitHeight * 0.5f + 0.18f, 0f));
            plate.transform.SetParent(stationRef.mentorSlot, false);
            v.namePlate = plate.GetComponent<TMPro.TextMeshPro>();

            return v;
        }

        private static Material CreateMaterialWithFallback(string[] shaderNames, Material existing)
        {
            if (shaderNames != null)
            {
                for (int i = 0; i < shaderNames.Length; i++)
                {
                    Shader shader = Shader.Find(shaderNames[i]);
                    if (shader != null) return new Material(shader);
                }
            }
            return existing;
        }

        private void BuildMenu(StationVisual v)
        {
            // 世界空间 Canvas：交互菜单
            var canvasGo = new GameObject("MentorMenu", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasGo.transform.SetParent(v.portrait, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvasGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster>();
            var desktopRaycaster = canvasGo.GetComponent<UnityEngine.UI.GraphicRaycaster>();
            if (desktopRaycaster != null &&
                (UnityEngine.XR.XRSettings.isDeviceActive || Application.platform == RuntimePlatform.Android))
                desktopRaycaster.enabled = false;
            canvasGo.transform.localPosition = new Vector3(0f, -PortraitHeight * 0.5f - 0.25f, 0.2f);
            canvasGo.transform.localScale = new Vector3(0.004f, 0.004f, 0.004f);
            canvasGo.transform.localRotation = Quaternion.identity;

            var rect = canvas.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(720f, 320f);

            // 背景
            var bg = new GameObject("MenuBg", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            bg.transform.SetParent(canvasGo.transform, false);
            bg.GetComponent<UnityEngine.UI.Image>().color = new Color(0.03f, 0.08f, 0.14f, 0.94f);
            bg.GetComponent<RectTransform>().sizeDelta = new Vector2(720f, 320f);

            // 标题
            var title = new GameObject("MenuTitle", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            title.transform.SetParent(canvasGo.transform, false);
            var tmpTitle = title.GetComponent<TMPro.TextMeshProUGUI>();
            tmpTitle.text = "开启本次实验？";
            tmpTitle.fontSize = 56;
            tmpTitle.color = new Color(0.75f, 0.95f, 1f, 1f);
            tmpTitle.alignment = TMPro.TextAlignmentOptions.Center;
            title.GetComponent<RectTransform>().sizeDelta = new Vector2(660f, 80f);
            title.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 60f);

            // 实验名
            var expName = new GameObject("MenuExp", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            expName.transform.SetParent(canvasGo.transform, false);
            var tmpExp = expName.GetComponent<TMPro.TextMeshProUGUI>();
            tmpExp.text = v.stationRef.stationLabel != null
                ? v.stationRef.stationLabel.GetComponent<TMPro.TextMeshPro>().text
                : v.stationRef.experimentId;
            tmpExp.fontSize = 40;
            tmpExp.color = new Color(0.85f, 1f, 0.95f, 1f);
            tmpExp.alignment = TMPro.TextAlignmentOptions.Center;
            expName.GetComponent<RectTransform>().sizeDelta = new Vector2(660f, 60f);
            expName.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -10f);

            // 开始按钮
            var startBtn = new GameObject("BtnStart", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            startBtn.transform.SetParent(canvasGo.transform, false);
            startBtn.GetComponent<UnityEngine.UI.Image>().color = new Color(0.08f, 0.45f, 0.55f, 1f);
            startBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(280f, 72f);
            startBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(-90f, -110f);
            var startLabel = new GameObject("StartLabel", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            startLabel.transform.SetParent(startBtn.transform, false);
            startLabel.GetComponent<TMPro.TextMeshProUGUI>().text = "开始实验";
            startLabel.GetComponent<TMPro.TextMeshProUGUI>().fontSize = 40;
            startLabel.GetComponent<TMPro.TextMeshProUGUI>().alignment = TMPro.TextAlignmentOptions.Center;
            startLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(280f, 72f);
            var startBtnComp = startBtn.GetComponent<UnityEngine.UI.Button>();
            var expId = v.stationRef.experimentId;
            startBtnComp.onClick.AddListener(() => OnStartConfirmed(expId, v));

            // 取消按钮
            var cancelBtn = new GameObject("BtnCancel", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            cancelBtn.transform.SetParent(canvasGo.transform, false);
            cancelBtn.GetComponent<UnityEngine.UI.Image>().color = new Color(0.22f, 0.28f, 0.36f, 1f);
            cancelBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(280f, 72f);
            cancelBtn.GetComponent<RectTransform>().anchoredPosition = new Vector2(180f, -110f);
            var cancelLabel = new GameObject("CancelLabel", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
            cancelLabel.transform.SetParent(cancelBtn.transform, false);
            cancelLabel.GetComponent<TMPro.TextMeshProUGUI>().text = "取消";
            cancelLabel.GetComponent<TMPro.TextMeshProUGUI>().fontSize = 40;
            cancelLabel.GetComponent<TMPro.TextMeshProUGUI>().alignment = TMPro.TextAlignmentOptions.Center;
            cancelLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(280f, 72f);
            cancelBtn.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
            {
                v.menuOpen = false;
                v.menuCanvas.SetActive(false);
            });

            v.menuCanvas = canvasGo;
            canvasGo.SetActive(false);
        }

        private void OnStartConfirmed(string experimentId, StationVisual v)
        {
            v.menuOpen = false;
            v.menuCanvas.SetActive(false);

            ExperimentFlowController flow = FindObjectOfType<ExperimentFlowController>();
            if (flow == null) return;

            // 选中实验（桌面 HUD 与裁剪同步）
            foreach (ExperimentDefinition def in flow.availableExperiments)
            {
                if (def != null && def.id == experimentId)
                {
                    flow.SelectExperiment(def);
                    break;
                }
            }

            // Starting from a mentor station must land directly in the active
            // VR guidance page. The old message referenced a desktop-only
            // button, leaving headset users on a single frozen-looking frame.
            string speech = "好的，已开始" + GetExperimentDisplayName(experimentId) + "，请按当前步骤抓取器材并完成操作。";
            if (TTSSpeaker.Instance != null)
            {
                _listeningTts = true;
                TTSSpeaker.Instance.Speak(speech, () => _listeningTts = false);
            }
        }

        private static string GetExperimentDisplayName(string experimentId)
        {
            switch (experimentId)
            {
                case "exp_acid_dilution": return "浓硫酸稀释实验";
                case "exp_chlorine_preparation": return "氯气制备实验";
                case "exp_sodium_water": return "钠与水反应实验";
                default: return "化学实验";
            }
        }

        private static GameObject CreateWorldLabel(string name, string text, float size, Vector3 pos)
        {
            GameObject go = new GameObject(name);
            go.transform.localPosition = pos;
            var tmp = go.AddComponent<TMPro.TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.alignment = TMPro.TextAlignmentOptions.Center;
            tmp.color = new Color(0.75f, 0.95f, 1f, 1f);
            TMPro.TMP_FontAsset font = FindUsableFont();
            if (font != null) tmp.font = font;
            return go;
        }

        private static TMPro.TMP_FontAsset FindUsableFont()
        {
            foreach (TMPro.TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>())
            {
                if (font == null || font.atlasTextures == null || font.atlasTextures.Length == 0) continue;
                if (font.name.Contains("NotoSansSC") || font.name.Contains("NotoSansCJK")) return font;
            }
            foreach (TMPro.TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMPro.TMP_FontAsset>())
            {
                if (font == null || font.atlasTextures == null || font.atlasTextures.Length == 0) continue;
                if (font.name.Contains("SDF")) return font;
            }
            return null;
        }
    }
}
