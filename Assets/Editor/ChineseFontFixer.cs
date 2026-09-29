using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;
using ChemistryLab.UI;

namespace ChemistryLab.Editor
{
    public static class ChineseFontFixer
    {
        private const string MenuPath = "Tools/VR化学实验室/修复中文字体";
        private const string SourceFontPath = @"C:\Windows\Fonts\simhei.ttf";
        private const string ProjectFontPath = "Assets/TextMesh Pro/Fonts/SimHei.ttf";
        private const string FontAssetPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/SimHei SDF.asset";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string SimulatorSettingsPath = "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset";
        private const string SimulatorPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.2.2-t2/XR Device Simulator/XR Device Simulator.prefab";

        [MenuItem("Tools/VR化学实验室/修复当前场景XR控制器")]
        public static void FixCurrentSceneXRControllers()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此修复菜单。");
                return;
            }

            int fixedVisuals = 0;

            // 先修复所有实际挂载 XRInteractorLineVisual 的对象，避免只修复根节点而漏掉子物体。
            XRInteractorLineVisual[] lineVisuals = Object.FindObjectsOfType<XRInteractorLineVisual>(true);
            if (lineVisuals != null)
            {
                foreach (XRInteractorLineVisual lineVisual in lineVisuals)
                {
                    if (lineVisual == null) continue;

                    GameObject visualObject = lineVisual.gameObject;
                    XRRayInteractor rayInteractor = visualObject.GetComponent<XRRayInteractor>();
                    if (rayInteractor == null)
                    {
                        rayInteractor = visualObject.AddComponent<XRRayInteractor>();
                        fixedVisuals++;
                    }

                    rayInteractor.enableUIInteraction = true;

                    if (visualObject.GetComponent<LineRenderer>() == null)
                    {
                        visualObject.AddComponent<LineRenderer>();
                    }

                    UnityEngine.Rendering.SortingGroup sortingGroup = visualObject.GetComponent<UnityEngine.Rendering.SortingGroup>();
                    if (sortingGroup == null)
                    {
                        sortingGroup = visualObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                    }

                    sortingGroup.sortingOrder = 30005;
                    EditorUtility.SetDirty(visualObject);
                }
            }

            // 再按标准控制器根节点补齐，确保左右手都有射线交互器。
            string[] controllerNames = { "Left Controller", "Right Controller" };
            foreach (string controllerName in controllerNames)
            {
                GameObject controllerObject = GameObject.Find(controllerName);
                if (controllerObject == null)
                {
                    Debug.LogWarning("当前场景中未找到：" + controllerName);
                    continue;
                }

                XRRayInteractor rayInteractor = controllerObject.GetComponent<XRRayInteractor>();
                if (rayInteractor == null)
                {
                    rayInteractor = controllerObject.AddComponent<XRRayInteractor>();
                }

                rayInteractor.enableUIInteraction = true;

                if (controllerObject.GetComponent<LineRenderer>() == null)
                {
                    controllerObject.AddComponent<LineRenderer>();
                }

                UnityEngine.Rendering.SortingGroup sortingGroup = controllerObject.GetComponent<UnityEngine.Rendering.SortingGroup>();
                if (sortingGroup == null)
                {
                    sortingGroup = controllerObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
                }

                sortingGroup.sortingOrder = 30005;

                if ((lineVisuals == null || lineVisuals.Length == 0) &&
                    controllerObject.GetComponent<XRInteractorLineVisual>() == null)
                {
                    controllerObject.AddComponent<XRInteractorLineVisual>();
                }

                EditorUtility.SetDirty(controllerObject);
            }

            if (Object.FindObjectOfType<XRInteractionManager>() == null)
            {
                GameObject managerObject = new GameObject("XR Interaction Manager");
                managerObject.AddComponent<XRInteractionManager>();
            }

            EventSystem[] eventSystems = Object.FindObjectsOfType<EventSystem>();
            foreach (EventSystem eventSystem in eventSystems)
            {
                StandaloneInputModule standaloneInputModule = eventSystem.GetComponent<StandaloneInputModule>();
                if (standaloneInputModule != null)
                {
                    Object.DestroyImmediate(standaloneInputModule);
                }

                if (eventSystem.GetComponent<XRUIInputModule>() == null)
                {
                    eventSystem.gameObject.AddComponent<XRUIInputModule>();
                }
            }

            if (eventSystems.Length == 0)
            {
                GameObject eventSystemObject = new GameObject("EventSystem");
                eventSystemObject.AddComponent<EventSystem>();
                eventSystemObject.AddComponent<XRUIInputModule>();
            }

            Debug.Log($"XR 控制器修复完成：已修复 {fixedVisuals} 个射线视觉组件，并补齐左右手 Ray Interactor 与 EventSystem。");
        }

        [MenuItem("Tools/VR化学实验室/一键修复当前报错")]
        public static void FixCurrentRuntimeErrors()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此修复菜单。");
                return;
            }

            FixCurrentSceneXRControllers();
            ConfigureEditorSimulator();
            InstallChineseFallbackFont();
        }

        [MenuItem("Tools/VR化学实验室/启用XR模拟器(鼠标测试)")]
        public static void ConfigureEditorSimulator()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此修复菜单。");
                return;
            }

            Object simulatorSettings = AssetDatabase.LoadMainAssetAtPath(SimulatorSettingsPath);
            if (simulatorSettings == null)
            {
                Debug.LogWarning("找不到模拟器设置：" + SimulatorSettingsPath);
                return;
            }

            GameObject simulatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);
            if (simulatorPrefab == null)
            {
                Debug.LogWarning("找不到 XR Interaction Simulator 示例：" + SimulatorPrefabPath);
                return;
            }

            SerializedObject serializedSettings = new SerializedObject(simulatorSettings);
            SerializedProperty autoInstantiate = serializedSettings.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab");
            SerializedProperty editorOnly = serializedSettings.FindProperty("m_AutomaticallyInstantiateInEditorOnly");
            SerializedProperty prefabProperty = serializedSettings.FindProperty("m_SimulatorPrefab");

            if (autoInstantiate != null && editorOnly != null && prefabProperty != null)
            {
                autoInstantiate.boolValue = true;
                editorOnly.boolValue = true;
                prefabProperty.objectReferenceValue = simulatorPrefab;
                serializedSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(simulatorSettings);
                AssetDatabase.SaveAssets();
                Debug.Log("已启用 XR Interaction Simulator，Game 视图可使用鼠标模拟 VR 输入。");
            }
        }

        [MenuItem("Tools/VR化学实验室/启用桌面鼠标测试")]
        public static void EnableDesktopMouseTesting()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此修复菜单。");
                return;
            }

            Object[] projectSettingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (projectSettingsAssets != null && projectSettingsAssets.Length > 0)
            {
                SerializedObject projectSettings = new SerializedObject(projectSettingsAssets[0]);
                SerializedProperty activeInputHandler = projectSettings.FindProperty("activeInputHandler");
                if (activeInputHandler != null)
                {
                    activeInputHandler.intValue = 0;
                    projectSettings.ApplyModifiedProperties();
                }
            }

            EventSystem[] eventSystems = Object.FindObjectsOfType<EventSystem>();
            foreach (EventSystem eventSystem in eventSystems)
            {
                if (eventSystem.GetComponent<StandaloneInputModule>() == null)
                {
                    eventSystem.gameObject.AddComponent<StandaloneInputModule>();
                }

                XRUIInputModule xrInputModule = eventSystem.GetComponent<XRUIInputModule>();
                if (xrInputModule != null)
                {
                    Object.DestroyImmediate(xrInputModule);
                }
            }

            string[] controllerNames = { "Left Controller", "Right Controller" };
            foreach (string controllerName in controllerNames)
            {
                GameObject controllerObject = GameObject.Find(controllerName);
                if (controllerObject == null)
                {
                    continue;
                }

                XRRayInteractor rayInteractor = controllerObject.GetComponent<XRRayInteractor>();
                if (rayInteractor != null)
                {
                    rayInteractor.enableUIInteraction = false;
                    EditorUtility.SetDirty(controllerObject);
                }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("桌面鼠标测试模式已启用。请停止 Play 后重新进入 Play；若仍无效，重启 Unity Editor。");
        }


        [MenuItem("Tools/VR化学实验室/添加桌面演示面板")]
        public static void AddDesktopDemoController()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此菜单。");
                return;
            }

            Object[] projectSettingsAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (projectSettingsAssets != null && projectSettingsAssets.Length > 0)
            {
                SerializedObject projectSettings = new SerializedObject(projectSettingsAssets[0]);
                SerializedProperty activeInputHandler = projectSettings.FindProperty("activeInputHandler");
                if (activeInputHandler != null)
                {
                    activeInputHandler.intValue = 0;
                    projectSettings.ApplyModifiedProperties();
                }
            }

            GameObject host = GameObject.Find("LabManager");
            if (host == null)
            {
                host = new GameObject("LabManager");
            }

            if (host.GetComponent<DesktopDemoController>() == null)
            {
                host.AddComponent<DesktopDemoController>();
            }

            EventSystem[] eventSystems = Object.FindObjectsOfType<EventSystem>();
            if (eventSystems.Length == 0)
            {
                GameObject eventSystemObject = new GameObject("EventSystem");
                eventSystemObject.AddComponent<EventSystem>();
                eventSystemObject.AddComponent<StandaloneInputModule>();
            }
            else
            {
                foreach (EventSystem eventSystem in eventSystems)
                {
                    if (eventSystem.GetComponent<StandaloneInputModule>() == null)
                    {
                        eventSystem.gameObject.AddComponent<StandaloneInputModule>();
                    }

                    XRUIInputModule xrInputModule = eventSystem.GetComponent<XRUIInputModule>();
                    if (xrInputModule != null)
                    {
                        Object.DestroyImmediate(xrInputModule);
                    }
                }
            }

            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                Canvas[] canvases = Object.FindObjectsOfType<Canvas>();
                foreach (Canvas canvas in canvases)
                {
                    if (canvas.renderMode == RenderMode.WorldSpace && canvas.worldCamera == null)
                    {
                        canvas.worldCamera = mainCamera;
                        EditorUtility.SetDirty(canvas);
                    }
                }
            }

            EditorUtility.SetDirty(host);
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            Debug.Log("桌面演示面板已添加到 LabManager。停止 Play 后重新进入 Play，即可在 Game 视图用鼠标点击操作。");
        }

        [MenuItem("Tools/VR化学实验室/修复TMP字体引用")]
        public static void FixTMPFontReferences()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此修复菜单。");
                return;
            }

            TMP_FontAsset validFont = VRUIStyle.GetValidFontAsset();
            if (validFont == null)
            {
                Debug.LogError("未找到有效 TMP 字体资源，请先运行“修复中文字体”。");
                return;
            }

            int fixedCount = 0;
            TMP_Text[] texts = Object.FindObjectsOfType<TMP_Text>(true);
            foreach (TMP_Text text in texts)
            {
                bool invalid = false;
                try
                {
                    invalid = text.font == null || text.font.atlasTextures == null || text.font.atlasTextures.Length == 0;
                }
                catch
                {
                    invalid = true;
                }

                if (invalid)
                {
                    text.font = validFont;
                    EditorUtility.SetDirty(text.gameObject);
                    fixedCount++;
                }
            }

            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings != null)
            {
                SerializedObject serializedSettings = new SerializedObject(settings);
                SerializedProperty fallbackFonts = serializedSettings.FindProperty("m_fallbackFontAssets");
                if (fallbackFonts != null)
                {
                    for (int i = fallbackFonts.arraySize - 1; i >= 0; i--)
                    {
                        SerializedProperty element = fallbackFonts.GetArrayElementAtIndex(i);
                        TMP_FontAsset fallbackFont = null;
                        try { fallbackFont = element.objectReferenceValue as TMP_FontAsset; }
                        catch { fallbackFont = null; }

                        bool invalid = fallbackFont == null;
                        if (!invalid)
                        {
                            try { invalid = fallbackFont.atlasTextures == null || fallbackFont.atlasTextures.Length == 0; }
                            catch { invalid = true; }
                        }

                        if (invalid) fallbackFonts.DeleteArrayElementAtIndex(i);
                    }
                    serializedSettings.ApplyModifiedProperties();
                    EditorUtility.SetDirty(settings);
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log($"TMP 字体引用修复完成，已修复 {fixedCount} 个文本组件。");
        }
        [MenuItem(MenuPath)]
        public static void InstallChineseFallbackFont()
        {
            if (Application.isPlaying)
            {
                Debug.LogError("请先停止 Play 模式，再运行此修复菜单。");
                return;
            }

            if (!File.Exists(SourceFontPath))
            {
                Debug.LogError("未找到系统字体：" + SourceFontPath);
                return;
            }

            if (!File.Exists(ProjectFontPath))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ProjectFontPath));
                File.Copy(SourceFontPath, ProjectFontPath, false);
            }

            AssetDatabase.ImportAsset(ProjectFontPath, ImportAssetOptions.ForceUpdate);

            TrueTypeFontImporter fontImporter = AssetImporter.GetAtPath(ProjectFontPath) as TrueTypeFontImporter;
            if (fontImporter != null)
            {
                fontImporter.includeFontData = true;
                fontImporter.SaveAndReimport();
            }

            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(ProjectFontPath);
            if (sourceFont == null)
            {
                Debug.LogError("Unity 未能导入字体文件：" + ProjectFontPath);
                return;
            }

            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (fontAsset == null)
            {
                string assetName = Path.GetFileNameWithoutExtension(FontAssetPath);
                string uniqueAssetPath = AssetDatabase.GenerateUniqueAssetPath(FontAssetPath);

                fontAsset = TMP_FontAsset.CreateFontAsset(sourceFont, 64, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (fontAsset == null)
                {
                    Debug.LogError("创建 TMP 中文字体资产失败：" + sourceFont.name);
                    return;
                }

                fontAsset.name = assetName;
                AssetDatabase.CreateAsset(fontAsset, uniqueAssetPath);

                if (fontAsset.atlasTextures != null && fontAsset.atlasTextures.Length > 0 && fontAsset.atlasTextures[0] != null)
                {
                    Texture2D texture = fontAsset.atlasTextures[0];
                    texture.name = assetName + " Atlas";
                    AssetDatabase.AddObjectToAsset(texture, fontAsset);
                }

                if (fontAsset.material != null)
                {
                    Material material = fontAsset.material;
                    material.name = assetName + " Atlas Material";
                    AssetDatabase.AddObjectToAsset(material, fontAsset);
                }

                EditorUtility.SetDirty(fontAsset);
            }

            TMP_Settings settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (settings == null)
            {
                Debug.LogError("找不到 TMP Settings：" + TmpSettingsPath);
                return;
            }

            SerializedObject serializedSettings = new SerializedObject(settings);
            SerializedProperty fallbackFonts = serializedSettings.FindProperty("m_fallbackFontAssets");
            if (fallbackFonts == null)
            {
                Debug.LogError("找不到 TMP Settings 中的 m_fallbackFontAssets 字段。");
                return;
            }

            bool alreadyContains = false;
            for (int i = 0; i < fallbackFonts.arraySize; i++)
            {
                if (fallbackFonts.GetArrayElementAtIndex(i).objectReferenceValue == fontAsset)
                {
                    alreadyContains = true;
                    break;
                }
            }

            if (!alreadyContains)
            {
                fallbackFonts.InsertArrayElementAtIndex(fallbackFonts.arraySize);
                fallbackFonts.GetArrayElementAtIndex(fallbackFonts.arraySize - 1).objectReferenceValue = fontAsset;
                serializedSettings.ApplyModifiedProperties();
                EditorUtility.SetDirty(settings);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("中文字体修复完成：" + AssetDatabase.GetAssetPath(fontAsset) + " 已加入 TMP 回退字体。");
        }
    }
}
