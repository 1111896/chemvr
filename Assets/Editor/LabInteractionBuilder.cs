using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab;
using ChemistryLab.Interaction;
using ChemistryLab.UI;

namespace ChemistryLab.Editor
{
    public static class LabInteractionBuilder
    {
        private const string MenuPath = "Tools/VR化学实验室/一键搭建可交互实验台";
        private const string ValidateMenuPath = "Tools/VR化学实验室/检查并修复器材交互组件";
        private const string PrefabRoot = "Assets/3D Laboratory Environment with Appratus/Prefabs/";

        private static readonly string[] EquipmentKeywords =
        {
            "Beaker", "flask", "tube", "bottle", "Cylinder", "Erlenmeyer",
            "florence", "Graduated", "Lamp", "glass", "dish", "Tongs"
        };

        [MenuItem(ValidateMenuPath)]
        public static void ValidateAndFixInteractables()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("请先停止 Play 模式，再执行检查修复。");
                return;
            }

            var activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("当前没有打开有效场景。");
                return;
            }

            int strippedCount = 0;
            foreach (var container in Object.FindObjectsOfType<LiquidContainer>(true))
            {
                strippedCount += StripDescendantPhysicsEditor(container.gameObject);
            }
            foreach (var rod in Object.FindObjectsOfType<StirringRod>(true))
            {
                strippedCount += StripDescendantPhysicsEditor(rod.gameObject);
            }

            int fixedCount = 0;
            foreach (var go in Object.FindObjectsOfType<GameObject>())
            {
                if (!IsEquipmentOrInteractable(go)) continue;

                bool changed = false;
                if (go.GetComponent<Rigidbody>() == null) { go.AddComponent<Rigidbody>(); changed = true; }
                EnsureValidCollider(go);

                if (go.GetComponent<XRGrabInteractable>() == null)
                {
                    go.AddComponent<XRGrabInteractable>();
                    changed = true;
                }

                RefreshGrabColliders(go);

                if (go.GetComponent<PhysicsStabilizer>() == null)
                {
                    go.AddComponent<PhysicsStabilizer>();
                    changed = true;
                }

                var container = go.GetComponent<LiquidContainer>();
                if (container != null)
                {
                    if (container.liquidRenderer == null || container.liquidMeshTransform == null)
                    {
                        Renderer liquidRenderer = FindLiquidRenderer(go);
                        if (liquidRenderer != null)
                        {
                            container.liquidRenderer = liquidRenderer as MeshRenderer;
                            container.liquidMeshTransform = liquidRenderer.transform;
                            changed = true;
                        }
                    }

                    var pourable = go.GetComponent<PourableLiquid>();
                    if (pourable == null)
                    {
                        pourable = go.AddComponent<PourableLiquid>();
                        changed = true;
                    }

                    if (pourable.pourPoint == null)
                    {
                        pourable.pourPoint = CreatePourPoint(go);
                        changed = true;
                    }
                }

                if (changed) fixedCount++;
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log($"<color=green><b>检查完成，已修复 {fixedCount} 个器材交互组件，清理 {strippedCount} 个子网格物理组件。</b></color>");
        }

        private static int StripDescendantPhysicsEditor(GameObject root)
        {
            // Each piece of equipment must be a single rigidbody on its root.
            // Older keyword-matching runs gave every imported child mesh (taps,
            // stands, flasks, liquid visuals) its own physics kit; child
            // rigidbodies inside their parent's collider made the whole lab
            // explode at play start.
            int removed = 0;
            // Dependents first: deleting a Rigidbody that an XRGrabInteractable
            // still requires is rejected by Unity, so the order matters.
            foreach (var stabilizer in root.GetComponentsInChildren<PhysicsStabilizer>(true))
            {
                if (stabilizer == null || stabilizer.transform == root.transform) continue;
                Object.DestroyImmediate(stabilizer);
                removed++;
            }
            foreach (var childGrab in root.GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (childGrab == null || childGrab.transform == root.transform) continue;
                Object.DestroyImmediate(childGrab);
                removed++;
            }
            foreach (var childRb in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (childRb == null || childRb.transform == root.transform) continue;
                Object.DestroyImmediate(childRb);
                removed++;
            }

            // Liquid visuals must stay collider-free inside their container.
            var container = root.GetComponent<LiquidContainer>();
            if (container != null && container.liquidMeshTransform != null)
            {
                foreach (var col in container.liquidMeshTransform.GetComponentsInChildren<Collider>(true))
                {
                    if (col == null) continue;
                    Object.DestroyImmediate(col);
                    removed++;
                }
            }
            return removed;
        }

        private static bool IsEquipmentOrInteractable(GameObject go)
        {
            // A configured ancestor means this is a child part of one physical
            // object, not independent equipment: it must never receive its own
            // rigidbody or grab interactable.
            if (IsPartOfConfiguredEquipment(go)) return false;

            if (go.GetComponent<XRGrabInteractable>() != null) return true;
            if (go.GetComponent<LiquidContainer>() != null) return true;
            if (go.GetComponent<StirringRod>() != null) return true;

            string name = go.name.ToLowerInvariant();
            foreach (string keyword in EquipmentKeywords)
            {
                if (name.Contains(keyword.ToLowerInvariant())) return true;
            }

            return false;
        }

        private static bool IsPartOfConfiguredEquipment(GameObject go)
        {
            Transform ancestor = go.transform.parent;
            while (ancestor != null)
            {
                if (ancestor.GetComponent<LiquidContainer>() != null) return true;
                if (ancestor.GetComponent<StirringRod>() != null) return true;
                if (ancestor.GetComponent<XRGrabInteractable>() != null) return true;
                ancestor = ancestor.parent;
            }
            return false;
        }

        [InitializeOnLoadMethod]
        private static void AutoBuildCurrentLabScene()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                string scenePath = EditorSceneManager.GetActiveScene().path;
                bool isVrLabScene = scenePath.EndsWith("1.scene") || scenePath.Contains("ChemVRMain");
                if (!isVrLabScene) return;
                if (GameObject.Find("LabManager") == null) return;
                if (GameObject.Find("Interactive Lab Table") != null ||
                    GameObject.Find("Runtime Interactive Lab Table") != null ||
                    GameObject.Find("Water Beaker") != null) return;

                BuildInteractiveLab();
            };
        }

        [MenuItem(MenuPath)]
        public static void BuildInteractiveLab()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("请先停止 Play 模式，再执行一键搭建。");
                return;
            }

            var activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.IsValid())
            {
                Debug.LogError("当前没有打开有效场景。");
                return;
            }

            int created = 0;

            try
            {
                EnsureCoreSystems();
                GameObject table = EnsureLabTable();
                EnsureFloor();
                Vector3 tableTop = GetSurfaceY(table);
                Vector3 tableCenter = GetRenderBounds(table).center;

                created += SpawnInteractiveContainer("Beaker water.prefab", "Water Beaker",
                    tableCenter + new Vector3(-0.28f, tableTop.y, 0f), LiquidType.Water, 0.55f, false);
                created += SpawnInteractiveContainer("Beaker water.prefab", "Acid Beaker",
                    tableCenter + new Vector3(0.28f, tableTop.y, 0f), LiquidType.ConcentratedSulfuricAcid, 0.30f, false);
                created += SpawnInteractiveContainer("Erlenmeyer_flask water.prefab", "Base Flask",
                    tableCenter + new Vector3(0f, tableTop.y, 0.28f), LiquidType.SodiumHydroxide, 0.25f, false);
                created += SpawnInteractiveContainer("Graduated_Cylinder with liquid.prefab", "Graduated Cylinder",
                    tableCenter + new Vector3(-0.48f, tableTop.y, 0.26f), LiquidType.Water, 0.30f, false);
                created += SpawnInteractiveContainer("glass.prefab", "Stirring Rod",
                    tableCenter + new Vector3(0.45f, tableTop.y, -0.24f), LiquidType.None, 0f, true);

                EnsureDesktopMouseController();
                PositionPlayerForTable(table);

                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
                Selection.activeGameObject = table;

                Debug.Log($"<color=green><b>交互实验台搭建完成：新增 {created} 个器材，已配置抓取/倒液/搅拌交互。</b></color>");
                Debug.Log("<color=cyan>桌面模式：左键点击器材抓取，按住左键移动，滚轮推远/拉近，R 倾斜倒液，F 复位，Q/E 旋转。</color>");
            }
            catch (System.Exception e)
            {
                Debug.LogError($"搭建交互实验台失败：{e.Message}\n{e.StackTrace}");
            }
        }

        private static void EnsureCoreSystems()
        {
            GameObject labManager = GameObject.Find("LabManager");
            if (labManager == null) labManager = new GameObject("LabManager");
            var wizard = labManager.GetComponent<LabSetupWizard>();
            if (wizard == null) wizard = labManager.AddComponent<LabSetupWizard>();
            wizard.SetupLabSystem();

            if (Object.FindObjectOfType<XRInteractionManager>() == null)
            {
                var managerGo = GameObject.Find("XR Interaction Manager");
                if (managerGo == null) managerGo = new GameObject("XR Interaction Manager");
                managerGo.AddComponent<XRInteractionManager>();
            }

            if (Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var eventGo = new GameObject("EventSystem");
                eventGo.AddComponent<UnityEngine.EventSystems.EventSystem>();
                eventGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule>();
            }

            ChineseFontFixer.FixCurrentSceneXRControllers();
        }

        private static GameObject EnsureLabTable()
        {
            GameObject existing = GameObject.Find("Interactive Lab Table");
            if (existing != null) return existing;

            GameObject table = LoadPrefab("table with drawers.prefab", "Interactive Lab Table");
            if (table == null) return CreateFallbackTable();

            table.transform.position = Vector3.zero;
            table.transform.rotation = Quaternion.identity;

            Bounds bounds = GetRenderBounds(table);
            if (bounds.size.sqrMagnitude > 0.001f)
            {
                table.transform.position += Vector3.up * (-bounds.min.y);
            }

            EnsureStaticCollider(table);
            return table;
        }

        private static GameObject CreateFallbackTable()
        {
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube);
            table.name = "Interactive Lab Table";
            table.transform.position = new Vector3(0f, 0.55f, 1.2f);
            table.transform.localScale = new Vector3(1.5f, 1.1f, 1.0f);
            return table;
        }

        private static void EnsureFloor()
        {
            if (GameObject.Find("Interactive Lab Floor") != null) return;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Interactive Lab Floor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(8f, 1f, 8f);
        }

        private static int SpawnInteractiveContainer(string prefabName, string displayName, Vector3 surfacePosition,
            LiquidType liquidType, float fillRatio, bool isStirrer)
        {
            GameObject go = LoadPrefab(prefabName, displayName);
            if (go == null) return 0;

            go.transform.position = surfacePosition;
            go.transform.rotation = Quaternion.identity;

            ConfigurePhysics(go);
            if (liquidType != LiquidType.None)
            {
                ConfigureContainer(go, liquidType, fillRatio);
            }

            if (isStirrer)
            {
                if (go.GetComponent<StirringRod>() == null) go.AddComponent<StirringRod>();
            }

            AlignToSurface(go, surfacePosition.y);
            return 1;
        }

        private static GameObject LoadPrefab(string prefabName, string displayName)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabRoot + prefabName);
            if (prefab == null)
            {
                Debug.LogWarning($"未找到资源预制体：{prefabName}");
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = displayName;
            return instance;
        }

        private static void RefreshGrabColliders(GameObject go)
        {
            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) return;

            grab.colliders.Clear();
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || col.isTrigger || !col.enabled) continue;

                var meshCol = col as MeshCollider;
                if (meshCol != null && meshCol.sharedMesh != null)
                {
                    meshCol.convex = true;
                }

                grab.colliders.Add(col);
            }
        }

        private static void ConfigurePhysics(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.6f;
            rb.drag = 1f;
            rb.angularDrag = 3f;
            rb.useGravity = true;
            rb.isKinematic = false;

            EnsureValidCollider(go);

            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = false;
            grab.trackPosition = true;
            grab.trackRotation = true;
            grab.colliders.Clear();

            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (col != null && !col.isTrigger)
                {
                    grab.colliders.Add(col);
                }
            }

            if (go.GetComponent<PhysicsStabilizer>() == null) go.AddComponent<PhysicsStabilizer>();
        }

        private static void EnsureValidCollider(GameObject go)
        {
            Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
            bool hasValid = false;
            foreach (var col in colliders)
            {
                if (col == null) continue;
                var meshCol = col as MeshCollider;
                if (meshCol != null && meshCol.sharedMesh == null)
                {
                    Object.DestroyImmediate(meshCol);
                    continue;
                }

                if (meshCol != null)
                {
                    meshCol.convex = true;
                }

                hasValid = true;
            }

            if (hasValid) return;

            var box = go.AddComponent<BoxCollider>();
            Bounds bounds = GetRenderBounds(go);
            if (bounds.size.sqrMagnitude > 0.001f)
            {
                box.center = go.transform.InverseTransformPoint(bounds.center);
                box.size = bounds.size;
            }
            else
            {
                box.size = new Vector3(0.2f, 0.2f, 0.2f);
            }
        }

        private static void ConfigureContainer(GameObject go, LiquidType liquidType, float fillRatio)
        {
            var container = go.GetComponent<LiquidContainer>();
            if (container == null) container = go.AddComponent<LiquidContainer>();

            container.type = liquidType;
            container.maxVolume = 500f;
            container.volume = Mathf.Clamp01(fillRatio) * container.maxVolume;
            container.liquidColor = LiquidContainer.GetDefaultColor(liquidType);

            Renderer liquidRenderer = FindLiquidRenderer(go);
            if (liquidRenderer != null)
            {
                container.liquidRenderer = liquidRenderer as MeshRenderer;
                container.liquidMeshTransform = liquidRenderer.transform;

                Bounds bounds = liquidRenderer.bounds;
                Vector3 localMin = liquidRenderer.transform.InverseTransformPoint(bounds.min);
                Vector3 localMax = liquidRenderer.transform.InverseTransformPoint(bounds.max);
                container.minLiquidY = localMin.y;
                container.maxLiquidY = localMax.y;
            }

            var pourable = go.GetComponent<PourableLiquid>();
            if (pourable == null) pourable = go.AddComponent<PourableLiquid>();
            if (pourable.pourPoint == null)
            {
                pourable.pourPoint = CreatePourPoint(go);
            }
        }

        private static Renderer FindLiquidRenderer(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                string name = renderer.name.ToLowerInvariant();
                if (name.Contains("liquid") || name.Contains("water")) return renderer;
            }

            foreach (var renderer in renderers)
            {
                if (renderer.sharedMaterial != null &&
                    renderer.sharedMaterial.name.ToLowerInvariant().Contains("liquid"))
                {
                    return renderer;
                }
            }

            return renderers.FirstOrDefault();
        }

        private static Transform CreatePourPoint(GameObject go)
        {
            Bounds bounds = GetRenderBounds(go);
            Vector3 worldTop = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            Vector3 localTop = go.transform.InverseTransformPoint(worldTop);
            localTop.y += 0.02f;

            var pourPoint = new GameObject("PourPoint");
            pourPoint.transform.SetParent(go.transform, false);
            pourPoint.transform.localPosition = localTop;
            pourPoint.transform.localRotation = Quaternion.identity;
            return pourPoint.transform;
        }

        private static void AlignToSurface(GameObject go, float surfaceY)
        {
            Bounds bounds = GetRenderBounds(go);
            if (bounds.size.sqrMagnitude <= 0.001f) return;
            go.transform.position += Vector3.up * (surfaceY - bounds.min.y);
        }

        private static Vector3 GetSurfaceY(GameObject go)
        {
            Bounds bounds = GetRenderBounds(go);
            return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        }

        private static void EnsureStaticCollider(GameObject go)
        {
            bool hasValid = false;
            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                var meshCol = col as MeshCollider;
                if (meshCol != null && meshCol.sharedMesh == null)
                {
                    Object.DestroyImmediate(meshCol);
                    continue;
                }
                hasValid = true;
            }

            if (hasValid) return;

            Bounds bounds = GetRenderBounds(go);
            var box = go.AddComponent<BoxCollider>();
            box.center = go.transform.InverseTransformPoint(bounds.center);
            box.size = bounds.size;
        }

        private static Bounds GetRenderBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
                if (colliders.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
                Bounds first = colliders[0].bounds;
                for (int i = 1; i < colliders.Length; i++) first.Encapsulate(colliders[i].bounds);
                return first;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void EnsureDesktopMouseController()
        {
            if (Object.FindObjectOfType<DesktopMouseLabController>() == null)
            {
                var go = new GameObject("DesktopMouseLabController");
                go.AddComponent<DesktopMouseLabController>();
            }
        }

        private static void PositionPlayerForTable(GameObject table)
        {
            Vector3 tableCenter = GetRenderBounds(table).center;
            Transform origin = null;
            GameObject originGo = GameObject.Find("XR Origin (VR)");
            if (originGo == null) originGo = GameObject.Find("XR Origin");
            if (originGo != null) origin = originGo.transform;

            if (origin == null && Camera.main != null) origin = Camera.main.transform;
            if (origin == null) return;

            Vector3 toTable = tableCenter - origin.position;
            toTable.y = 0f;
            if (toTable.sqrMagnitude < 0.1f) toTable = Vector3.forward;
            toTable.Normalize();

            origin.rotation = Quaternion.LookRotation(toTable, Vector3.up);
            Vector3 playerPos = tableCenter - toTable * 1.5f;
            playerPos.y = origin == (Camera.main != null ? Camera.main.transform : null) ? 1.5f : 0f;
            origin.position = playerPos;
        }
    }
}
