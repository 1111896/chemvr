using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.SceneManagement;
using ChemistryLab;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// Play mode fallback: if the interactive lab table is missing, create a
    /// simple physical lab bench with grab/pour/stir equipment immediately.
    /// The editor tool can still replace this with the imported 3D prefabs later.
    /// </summary>
    public static class RuntimeLabBuilder
    {
        private const float TableTopY = 0.80f;
        private static int _lastBuiltSceneHandle = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBuild()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeSceneFallbacksEnabled) return;
            BuildInteractiveLab();
        }

        public static void BuildInteractiveLab()
        {
            int sceneHandle = SceneManager.GetActiveScene().handle;
            if (_lastBuiltSceneHandle == sceneHandle) return;
            _lastBuiltSceneHandle = sceneHandle;

            GameObject floor = GameObject.Find("Runtime Interactive Lab Floor");
            if (floor == null)
            {
                floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.name = "Runtime Interactive Lab Floor";
                floor.transform.position = Vector3.zero;
                floor.transform.localScale = new Vector3(6f, 1f, 6f);
                SetMaterial(floor, new Color(0.22f, 0.26f, 0.32f, 1f), false);
            }

            GameObject table = FindTableObject();
            if (table == null)
            {
                table = GameObject.CreatePrimitive(PrimitiveType.Cube);
                table.name = "Runtime Interactive Lab Table";
                table.transform.position = new Vector3(0f, 0.40f, 1.45f);
                table.transform.localScale = new Vector3(1.70f, 0.80f, 1.05f);
                SetMaterial(table, new Color(0.36f, 0.28f, 0.20f, 1f), false);
            }
            ApplyLabBenchMaterial(table);
            ApplyLabBenchMaterialToNamedTables();

            Vector3 top = GetTableTop(table);
            if (GameObject.Find("Water Beaker") == null)
            {
                CreateContainer("Water Beaker", top + new Vector3(-0.34f, 0f, 0f), LiquidType.Water, 0.55f, 0.22f, 0.34f);
            }

            if (GameObject.Find("Acid Beaker") == null)
            {
                CreateContainer("Acid Beaker", top + new Vector3(0.34f, 0f, 0f), LiquidType.ConcentratedSulfuricAcid, 0.30f, 0.22f, 0.34f);
            }

            if (GameObject.Find("Base Beaker") == null)
            {
                CreateContainer("Base Beaker", top + new Vector3(0f, 0f, 0.36f), LiquidType.SodiumHydroxide, 0.25f, 0.20f, 0.32f);
            }

            if (GameObject.Find("Graduated Cylinder") == null)
            {
                CreateContainer("Graduated Cylinder", top + new Vector3(-0.60f, 0f, 0.28f), LiquidType.Water, 0.30f, 0.15f, 0.44f);
            }

            if (GameObject.Find("Stirring Rod") == null)
            {
                CreateStirringRod(top + new Vector3(0.56f, 0f, -0.26f));
            }


            ConfigureExistingLabEquipment();
            AimPlayerAtTable(table);
        }

        private static GameObject CreateContainer(string objectName, Vector3 surfacePosition, LiquidType liquidType, float fillRatio, float radius, float height)
        {
            var root = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            root.name = objectName;
            root.transform.position = surfacePosition + Vector3.up * (height * 0.5f);
            root.transform.localScale = new Vector3(radius, height * 0.5f, radius);
            SetMaterial(root, new Color(0.65f, 0.82f, 1f, 0.30f), true);

            ConfigurePhysicalObject(root);

            var holder = new GameObject("LiquidHolder");
            holder.transform.SetParent(root.transform, false);
            holder.transform.localPosition = Vector3.zero;
            // The holder is already a child of the scaled container. Scaling it
            // by world dimensions a second time made the visible liquid almost
            // microscopic in the fallback laboratory.
            holder.transform.localScale = Vector3.one;

            var liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liquid.name = "Liquid";
            liquid.transform.SetParent(holder.transform, false);
            liquid.transform.localPosition = Vector3.zero;
            liquid.transform.localScale = new Vector3(0.76f, 1f, 0.76f);
            var liquidCollider = liquid.GetComponent<Collider>();
            if (liquidCollider != null)
            {
                liquidCollider.enabled = false;
                Object.Destroy(liquidCollider);
            }
            SetMaterial(liquid, LiquidContainer.GetDefaultColor(liquidType), false);

            var container = root.AddComponent<LiquidContainer>();
            container.type = liquidType;
            container.maxVolume = 500f;
            container.volume = Mathf.Clamp01(fillRatio) * container.maxVolume;
            container.liquidColor = LiquidContainer.GetDefaultColor(liquidType);
            container.liquidRenderer = liquid.GetComponent<MeshRenderer>();
            container.liquidMeshTransform = liquid.transform;
            container.minLiquidY = -0.99f;
            container.maxLiquidY = 0f;
            container.UpdateVisuals();

            var pourable = root.AddComponent<PourableLiquid>();
            var pourPoint = new GameObject("PourPoint");
            pourPoint.transform.SetParent(root.transform, false);
            pourPoint.transform.localPosition = new Vector3(0f, 0.98f, 0f);
            pourPoint.transform.localRotation = Quaternion.identity;
            pourable.pourPoint = pourPoint.transform;
            pourable.pourEffect = CreatePourEffect(pourPoint.transform, container.liquidColor);

            CreateReagentHalo(root, container.liquidColor);
            CreateEquipmentLabel(root, GetShortReagentLabel(liquidType), container.liquidColor, height);

            return root;
        }

        private static GameObject CreateStirringRod(Vector3 surfacePosition)
        {
            var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rod.name = "Stirring Rod";
            rod.transform.position = surfacePosition + Vector3.up * 0.16f;
            rod.transform.localScale = new Vector3(0.025f, 0.16f, 0.025f);
            SetMaterial(rod, new Color(0.8f, 0.8f, 0.85f, 0.95f), true);

            ConfigurePhysicalObject(rod);
            rod.AddComponent<StirringRod>();
            return rod;
        }

        private static void ConfigurePhysicalObject(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.6f;
            rb.drag = 1f;
            rb.angularDrag = 3f;
            // This runs at AfterSceneLoad, after every PhysicsStabilizer.Awake
            // already froze its rigidbody. Unfreezing here made the container
            // the only dynamic body trapped inside its own frozen child
            // colliders, so the solver ejected it and the lab collapsed right
            // after init. Equipment stays kinematic until grabbed;
            // PhysicsStabilizer is the sole owner of the dynamic state.
            rb.useGravity = false;
            rb.isKinematic = true;

            StripDescendantPhysics(go);

            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.throwOnDetach = false;
            grab.trackPosition = true;
            grab.trackRotation = true;
            grab.colliders.Clear();

            foreach (var col in go.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || !col.enabled || col.isTrigger) continue;

                var meshCol = col as MeshCollider;
                if (meshCol != null && meshCol.sharedMesh != null)
                {
                    meshCol.convex = true;
                }

                grab.colliders.Add(col);
            }

            if (go.GetComponent<PhysicsStabilizer>() == null) go.AddComponent<PhysicsStabilizer>();
        }

        private static void StripDescendantPhysics(GameObject root)
        {
            // Imported lab models sometimes ended up with a full physics kit on
            // every child mesh (taps, stands, liquid visuals). Only the root may
            // be a rigidbody: child rigidbodies overlapping their parent's own
            // collider get ejected by the solver and topple the equipment.
            // Remove dependants first: deleting a Rigidbody that an
            // XRGrabInteractable still requires is rejected by Unity.
            foreach (var childStabilizer in root.GetComponentsInChildren<PhysicsStabilizer>(true))
            {
                if (childStabilizer == null || childStabilizer.transform == root.transform) continue;
                Object.Destroy(childStabilizer);
            }
            foreach (var childGrab in root.GetComponentsInChildren<XRGrabInteractable>(true))
            {
                if (childGrab == null || childGrab.transform == root.transform) continue;
                // PourableLiquid 的 RequireComponent 会阻止直接移除，先移除依赖再移除 grab
                var childPourable = childGrab.GetComponent<PourableLiquid>();
                if (childPourable != null) Object.Destroy(childPourable);
                Object.Destroy(childGrab);
            }
            foreach (var childRb in root.GetComponentsInChildren<Rigidbody>(true))
            {
                if (childRb == null || childRb.transform == root.transform) continue;
                Object.Destroy(childRb);
            }
        }

        /// <summary>

        /// 判断目标对象的任意碰撞体是否已被场景中另一个 XRGrabInteractable 注册，

        /// 避免同一碰撞体重复注册导致 already registered 警告。

        /// </summary>

        private static bool IsColliderOwnedByAnotherGrab(GameObject go)

        {

            if (go == null) return false;

            Collider[] own = go.GetComponentsInChildren<Collider>(true);

            if (own.Length == 0) return false;

        

            UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable[] grabs =

                Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(true);

            for (int i = 0; i < grabs.Length; i++)

            {

                if (grabs[i] == null || grabs[i].gameObject == go) continue;

                Collider[] theirs = grabs[i].GetComponentsInChildren<Collider>(true);

                for (int a = 0; a < own.Length; a++)

                {

                    if (own[a] == null) continue;

                    for (int b = 0; b < theirs.Length; b++)

                    {

                        if (theirs[b] == own[a]) return true;

                    }

                }

            }

            return false;

        }


        public static void ConfigureExistingLabEquipment()
        {
            LiquidContainer[] containers = Object.FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
            {
                ConfigureExistingContainer(containers[i]);
            }

            StirringRod[] rods = Object.FindObjectsOfType<StirringRod>(true);
            for (int i = 0; i < rods.Length; i++)
            {
                if (rods[i] == null) continue;
                ConfigurePhysicalObject(rods[i].gameObject);
            }
        }

        private static void ConfigureExistingContainer(LiquidContainer container)
        {
            if (container == null) return;
            container.EnsureLiquidVisuals();

            GameObject go = container.gameObject;
            if (go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>() == null
                && !IsColliderOwnedByAnotherGrab(go))
                    go.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (go.GetComponent<PourableLiquid>() == null)
                go.AddComponent<PourableLiquid>();

            ConfigurePhysicalObject(go);

            PourableLiquid pourable = go.GetComponent<PourableLiquid>();
            if (pourable != null && pourable.pourPoint == null)
            {
                GameObject pourPoint = new GameObject("PourPoint");
                pourPoint.transform.SetParent(go.transform, false);
                pourPoint.transform.localPosition = GetLocalTopPoint(go);
                pourPoint.transform.localRotation = Quaternion.identity;
                pourable.pourPoint = pourPoint.transform;
            }
            if (pourable != null && pourable.pourEffect == null && pourable.pourPoint != null)
                pourable.pourEffect = CreatePourEffect(pourable.pourPoint, container.liquidColor);
        }

        private static ParticleSystem CreatePourEffect(Transform pourPoint, Color liquidColor)
        {
            var effect = new GameObject("Pour Stream");
            effect.transform.SetParent(pourPoint, false);
            effect.transform.localPosition = Vector3.zero;
            effect.transform.localRotation = Quaternion.identity;

            var particles = effect.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;
            main.startLifetime = 0.32f;
            main.startSpeed = 0.55f;
            main.startSize = 0.018f;
            main.startColor = liquidColor;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 3f;
            shape.radius = 0.006f;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = false;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.45f, -0.45f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.enabled = true;

            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            Shader particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader != null)
            {
                var material = new Material(particleShader) { color = liquidColor };
                renderer.sharedMaterial = material;
            }
            return particles;
        }

        private static void CreateReagentHalo(GameObject root, Color liquidColor)
        {
            var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            halo.name = "Reagent Halo";
            halo.transform.SetParent(root.transform, false);
            halo.transform.localPosition = new Vector3(0f, -1.02f, 0f);
            halo.transform.localScale = new Vector3(1.34f, 0.025f, 1.34f);
            Collider collider = halo.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            Color haloColor = liquidColor;
            haloColor.a = 0.72f;
            SetMaterial(halo, haloColor, true);
        }

        private static void CreateEquipmentLabel(GameObject root, string label, Color liquidColor, float height)
        {
            var labelRoot = new GameObject("Reagent Label");
            labelRoot.transform.SetParent(root.transform, false);
            labelRoot.transform.localPosition = new Vector3(0f, height * 1.35f, 0f);
            var text = labelRoot.AddComponent<TextMesh>();
            text.text = label;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 36;
            text.characterSize = 0.002f;
            text.color = liquidColor.a > 0.01f ? liquidColor : Color.white;
            labelRoot.AddComponent<ReagentLabelBillboard>();
        }

        private static string GetShortReagentLabel(LiquidType type)
        {
            return type switch
            {
                LiquidType.Water => "H2O  WATER",
                LiquidType.ConcentratedSulfuricAcid => "H2SO4  ACID",
                LiquidType.SodiumHydroxide => "NaOH  BASE",
                _ => LiquidContainer.GetLiquidName(type)
            };
        }

        private static Vector3 GetLocalTopPoint(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return Vector3.up * 0.2f;
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            Vector3 localTop = go.transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
            localTop.y += 0.02f;
            return localTop;
        }


        private static GameObject FindTableObject()
        {
            GameObject[] candidates = Object.FindObjectsOfType<GameObject>(true);
            for (int i = 0; i < candidates.Length; i++)
            {
                string n = candidates[i].name;
                if (string.IsNullOrEmpty(n)) continue;
                if (n.Contains("Interactive Lab Table") || n.Contains("Runtime Interactive Lab Table") || n.Equals("Table") || n.Contains("Experiment Table") || n.Contains("Lab Table"))
                {
                    return candidates[i];
                }
            }
            return GameObject.Find("Runtime Interactive Lab Table");
        }

        private static Vector3 GetTableTop(GameObject table)
        {
            if (table == null) return new Vector3(0f, TableTopY, 1.45f);
            Renderer[] renderers = table.GetComponentsInChildren<Renderer>(true);
            float topY = table.transform.position.y + 0.80f;
            if (renderers != null && renderers.Length > 0)
            {
                topY = renderers[0].bounds.max.y;
                for (int i = 1; i < renderers.Length; i++)
                {
                    if (renderers[i].bounds.max.y > topY) topY = renderers[i].bounds.max.y;
                }
            }
            return new Vector3(table.transform.position.x, topY, table.transform.position.z);
        }

        private static void AimPlayerAtTable(GameObject table)
        {
            if (Camera.main == null || table == null) return;
#if UNITY_2020_1_OR_NEWER
            if (UnityEngine.XR.XRSettings.isDeviceActive) return;
#endif

            Vector3 lookTarget = table.transform.position + Vector3.up * 0.35f;
            Vector3 tablePosition = table.transform.position;
            float distance = Vector3.Distance(Camera.main.transform.position, lookTarget);
            if (distance > 4.5f || distance < 0.8f)
            {
                Camera.main.transform.position = tablePosition + new Vector3(0f, 1.45f, -1.25f);
            }

            Vector3 direction = lookTarget - Camera.main.transform.position;
            if (direction.sqrMagnitude > 0.001f)
            {
                Camera.main.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
        }

        private static void SetMaterial(GameObject go, Color color, bool transparent)
        {
            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer == null) return;

            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader == null) return;

            Material material = new Material(shader);
            material.color = color;
            if (transparent)
            {
                material.SetFloat("_Mode", 3f);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.renderQueue = 3000;
            }

            renderer.sharedMaterial = material;
        }

        private static void ApplyLabBenchMaterial(GameObject table)
        {
            if (table == null) return;
            Texture2D diffuse = Resources.Load<Texture2D>("ChemVRAssets/LabBench/LongWhiteTiles/long_white_tiles_diff_1k");
            Texture2D normal = Resources.Load<Texture2D>("ChemVRAssets/LabBench/LongWhiteTiles/long_white_tiles_nor_gl_1k");
            Texture2D rough = Resources.Load<Texture2D>("ChemVRAssets/LabBench/LongWhiteTiles/long_white_tiles_rough_1k");
            if (diffuse == null) return;
            Shader shader = Shader.Find("Standard") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            foreach (Renderer renderer in table.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                Material material = new Material(shader);
                material.color = Color.white;
                if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", diffuse);
                if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", diffuse);
                if (normal != null && material.HasProperty("_BumpMap"))
                {
                    material.EnableKeyword("_NORMALMAP");
                    material.SetTexture("_BumpMap", normal);
                }
                if (rough != null && material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", rough);
                renderer.sharedMaterial = material;
            }
        }

        private static void ApplyLabBenchMaterialToNamedTables()
        {
            GameObject[] all = Object.FindObjectsOfType<GameObject>(true);
            for (int i = 0; i < all.Length; i++)
            {
                GameObject candidate = all[i];
                if (candidate == null) continue;
                string name = candidate.name ?? string.Empty;
                if (name.IndexOf("table", System.StringComparison.OrdinalIgnoreCase) < 0 &&
                    name.IndexOf("实验台", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                ApplyLabBenchMaterial(candidate);
            }
        }
    }
}
