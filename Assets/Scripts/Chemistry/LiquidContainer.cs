using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChemistryLab
{
    public enum LiquidType
    {
        None,
        Water,
        ConcentratedSulfuricAcid,
        DiluteSulfuricAcid,
        HydrochloricAcid,
        SodiumHydroxide,
        SodiumChloride,
        CopperSulfate,
        SodiumCarbonate,
        CalciumChloride,
        Phenolphthalein,
        Litmus,
        Ethanol,
        HydrogenPeroxide,
        ManganeseDioxide,
        PotassiumPermanganate,
        SilverNitrate,
        BariumChloride,
        Ammonia,
        AceticAcid,
        SodiumBicarbonate,
        IronChloride,
        PotassiumIodide,
        LeadNitrate,
        SodiumSulfate,
        MagnesiumChloride,
        ZincSulfate,
        CobaltChloride,
        NickelSulfate,
        SodiumThiosulfate,
        IodineSolution,
        StarchSolution,
        ChlorineWater,
        BromineWater,
        SodiumMetal,
        PotassiumMetal,
        WhitePhosphorus,
        ConcentratedNitricAcid,
        DiluteNitricAcid
    }

    public class LiquidContainer : MonoBehaviour
    {
        [Header("Liquid Properties")]
        public LiquidType type = LiquidType.None;
        public float volume = 0f;
        public float maxVolume = 500f;
        public Color liquidColor = Color.clear;
        public float stirAmount = 0f;
        public float temperature = 25f;

        [Header("Visuals")]
        public MeshRenderer liquidRenderer;
        public Transform liquidMeshTransform;
        public float minLiquidY = 0f;
        public float maxLiquidY = 0.15f;
        [Tooltip("Set by the VR pour setup after the liquid mesh has been created.")]
        public bool liquidSurfaceCalibrated;

        private Material liquidMaterial;
        private Coroutine stirDecayCoroutine;
        private float liquidBaseLocalY;
        private float liquidFullLocalScaleY;
        private bool liquidBaseCaptured;
        private Color reactionTintFrom;
        private float reactionTintStartedAt;
        private float reactionTintDuration;
        private float reactionPulseStartedAt;
        private float reactionPulseStrength;

        public System.Action<LiquidContainer> onLiquidChanged;

        void Start()
        {
            if (ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled)
                EnsureLiquidVisuals();
            if (liquidRenderer != null)
            {
                liquidMaterial = liquidRenderer.material;
                UpdateVisuals();
            }
        }

        private void LateUpdate()
        {
            if (liquidRenderer == null || liquidMaterial == null ||
                liquidMeshTransform == null || volume <= 0.01f)
                return;

            // Keep the liquid plane level during a pour and continuously expose
            // temperature/stirring changes to the shader without touching state.
            if (Vector3.Angle(transform.up, Vector3.up) > 0.5f)
            {
                Vector3 forward = Vector3.ProjectOnPlane(
                    transform.forward, Vector3.up);
                if (forward.sqrMagnitude > 0.0001f)
                    liquidMeshTransform.rotation =
                        Quaternion.LookRotation(forward.normalized, Vector3.up);
            }

            UpdateLiquidShaderProperties(GetDisplayColor());
        }

        /// <summary>
        /// Makes sure there is a dedicated liquid mesh inside the container.
        /// Imported prefabs often expose the glass renderer instead of a liquid
        /// renderer, which makes pouring invisible. This method creates or repairs
        /// the liquid child so volume/colour changes are always visible.
        /// </summary>
        public void EnsureLiquidVisuals()
        {
            if (!ChemistryLab.Core.ChemVRRuntimeFreeze.RuntimeVisualBackfillsEnabled &&
                (liquidRenderer == null || liquidMeshTransform == null || !IsLiquidVisualCandidate(liquidRenderer)))
            {
                return;
            }
            if (liquidRenderer != null && liquidMeshTransform != null && IsLiquidVisualCandidate(liquidRenderer))
            {
                StripLiquidVisualPhysics();
                CaptureLiquidBasePosition();
                return;
            }

            CreateLiquidVisual();
            StripLiquidVisualPhysics();
            if (liquidRenderer != null)
            {
                liquidMaterial = liquidRenderer.material;
            }
            CaptureLiquidBasePosition();
            UpdateVisuals();
        }

        private void CaptureLiquidBasePosition()
        {
            if (liquidMeshTransform == null || liquidBaseCaptured) return;
            liquidBaseLocalY = liquidMeshTransform.localPosition.y;
            liquidFullLocalScaleY = liquidMeshTransform.localScale.y;
            liquidBaseCaptured = true;
        }

        /// <summary>
        /// Calibrates the liquid surface travel from the current liquid mesh.
        /// Explicit inspector values are retained when already valid; forcing
        /// calibration is useful for imported beakers and graduated cylinders.
        /// </summary>
        public bool CalibrateLiquidSurface(bool force = false)
        {
            EnsureLiquidVisuals();
            if (!force && HasValidLiquidSurfaceCalibration)
            {
                liquidSurfaceCalibrated = true;
                return true;
            }

            float halfTravel = 0.22f;
            if (liquidRenderer != null)
            {
                Bounds local = liquidRenderer.localBounds;
                float meshHeight = Mathf.Abs(local.size.y * Mathf.Abs(liquidMeshTransform.localScale.y));
                if (meshHeight > 0.001f)
                    halfTravel = Mathf.Clamp(meshHeight * 0.44f, 0.02f, 0.5f);
            }

            minLiquidY = -halfTravel;
            maxLiquidY = halfTravel;
            liquidSurfaceCalibrated = HasValidLiquidSurfaceCalibration;
            return liquidSurfaceCalibrated;
        }

        public bool HasValidLiquidSurfaceCalibration =>
            !float.IsNaN(minLiquidY) && !float.IsNaN(maxLiquidY) &&
            !float.IsInfinity(minLiquidY) && !float.IsInfinity(maxLiquidY) &&
            maxLiquidY > minLiquidY + 0.0001f;

        public float GetSurfaceLocalY(float normalizedFill)
        {
            CaptureLiquidBasePosition();
            return liquidBaseLocalY + Mathf.Lerp(minLiquidY, maxLiquidY, Mathf.Clamp01(normalizedFill));
        }

        public Vector3 GetSurfaceWorldPosition(float normalizedFill)
        {
            float y = GetSurfaceLocalY(normalizedFill);
            Transform parent = liquidMeshTransform != null && liquidMeshTransform.parent != null
                ? liquidMeshTransform.parent : transform;
            return parent.TransformPoint(new Vector3(0f, y, 0f));
        }

        private void StripLiquidVisualPhysics()
        {
            // Liquid visuals are pure visuals. An imported liquid mesh that
            // kept a collider/rigidbody inside its own container gets ejected
            // by the physics solver and knocks the equipment over. Disabling
            // the collider is enough at runtime: lab setup only registers
            // enabled colliders for grabbing.
            if (liquidMeshTransform == null) return;
            foreach (var col in liquidMeshTransform.GetComponentsInChildren<Collider>(true))
            {
                if (col != null) col.enabled = false;
            }
            // Dependents first: a Rigidbody required by an XRGrabInteractable
            // cannot be destroyed while that component still exists.
            foreach (var stabilizer in liquidMeshTransform.GetComponentsInChildren<ChemistryLab.Interaction.PhysicsStabilizer>(true))
            {
                if (stabilizer != null) Destroy(stabilizer);
            }
            foreach (var childGrab in liquidMeshTransform.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>(true))
            {
                if (childGrab != null) Destroy(childGrab);
            }
            foreach (var childRb in liquidMeshTransform.GetComponentsInChildren<Rigidbody>(true))
            {
                if (childRb != null) Destroy(childRb);
            }
        }

        private bool IsLiquidVisualCandidate(Renderer renderer)
        {
            if (renderer == null) return false;
            if (renderer.transform == transform) return false;
            string rendererName = renderer.name.ToLowerInvariant();
            if (rendererName.Contains("liquid") || rendererName.Contains("water")) return true;

            Material shared = renderer.sharedMaterial;
            if (shared != null)
            {
                string materialName = shared.name.ToLowerInvariant();
                if (materialName.Contains("liquid") || materialName.Contains("water")) return true;
            }

            return false;
        }

        private void CreateLiquidVisual()
        {
            Transform existingHolder = transform.Find("LiquidHolder");
            if (existingHolder != null)
            {
                Renderer existingRenderer = existingHolder.GetComponentInChildren<Renderer>(true);
                if (existingRenderer != null)
                {
                    liquidRenderer = existingRenderer as MeshRenderer;
                    liquidMeshTransform = existingRenderer.transform;
                    minLiquidY = -0.22f;
                    maxLiquidY = 0.22f;
                    return;
                }
            }

            Bounds sourceBounds = GetContainerBounds();
            float diameter = Mathf.Clamp(Mathf.Min(sourceBounds.size.x, sourceBounds.size.z) * 0.55f, 0.03f, 0.22f);
            float liquidHeight = Mathf.Clamp(sourceBounds.size.y * 0.32f, 0.04f, 0.18f);
            float centerY = sourceBounds.min.y + liquidHeight * 0.55f;

            var holder = new GameObject("LiquidHolder");
            holder.transform.SetParent(transform, false);
            holder.transform.localPosition = new Vector3(0f, centerY, 0f);
            holder.transform.localRotation = Quaternion.identity;
            holder.transform.localScale = new Vector3(diameter, liquidHeight, diameter);

            var liquid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            liquid.name = "Liquid";
            liquid.transform.SetParent(holder.transform, false);
            liquid.transform.localPosition = Vector3.zero;
            liquid.transform.localRotation = Quaternion.identity;
            liquid.transform.localScale = Vector3.one;

            Collider liquidCollider = liquid.GetComponent<Collider>();
            if (liquidCollider != null)
            {
                liquidCollider.enabled = false;
                Object.Destroy(liquidCollider);
            }

            ApplyLiquidMaterial(liquid.GetComponent<Renderer>(), liquidColor);
            liquidRenderer = liquid.GetComponent<MeshRenderer>();
            liquidMeshTransform = liquid.transform;
            minLiquidY = -0.22f;
            maxLiquidY = 0.22f;
            liquidSurfaceCalibrated = true;
        }

        private Bounds GetContainerBounds()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return new Bounds(transform.position, new Vector3(0.2f, 0.3f, 0.2f));
            }

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                combined.Encapsulate(renderers[i].bounds);
            }

            if (combined.size.sqrMagnitude <= 0.001f)
            {
                return new Bounds(transform.position, new Vector3(0.2f, 0.3f, 0.2f));
            }

            Bounds localBounds = new Bounds(transform.InverseTransformPoint(combined.center), combined.size);
            return localBounds;
        }

        private static void ApplyLiquidMaterial(Renderer renderer, Color color)
        {
            if (renderer == null) return;

            Shader shader = Shader.Find("ChemVR/Liquid");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader == null) return;

            Material material = new Material(shader);
            Color displayColor = color == Color.clear
                ? new Color(0.8f, 0.85f, 0.9f, 0.55f)
                : color;
            material.color = displayColor;
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", displayColor);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", displayColor);
            if (material.HasProperty("_MeniscusWidth"))
                material.SetFloat("_MeniscusWidth", 0.22f);
            if (material.HasProperty("_Density"))
                material.SetFloat("_Density", 2.2f);
            if (material.HasProperty("_RippleStrength"))
                material.SetFloat("_RippleStrength", 0.25f);
            material.renderQueue = 3001;
            renderer.sharedMaterial = material;
        }

        public void OnStir(float speed)
        {
            stirAmount += speed * Time.deltaTime;
            stirAmount = Mathf.Min(stirAmount, 10f);

            if (stirDecayCoroutine != null)
                StopCoroutine(stirDecayCoroutine);
            stirDecayCoroutine = StartCoroutine(DecayStirCoroutine());
        }

        private IEnumerator DecayStirCoroutine()
        {
            yield return new WaitForSeconds(0.5f);
            while (stirAmount > 0.01f)
            {
                stirAmount = Mathf.Max(0, stirAmount - 0.3f * Time.deltaTime);
                yield return null;
            }
            stirAmount = 0f;
            stirDecayCoroutine = null;
        }

        public void AddLiquid(LiquidType addedType, float addedVolume, Color color)
        {
            AddLiquid(addedType, addedVolume, color, false);
        }

        public void AddLiquid(LiquidType addedType, float addedVolume, Color color, bool suppressDangerWarning)
        {
            reactionTintDuration = 0f;
            if (type == LiquidType.None || type == addedType)
            {
                type = addedType;
                volume = Mathf.Min(volume + addedVolume, maxVolume);
                liquidColor = color;
            }
            else
            {
                HandleMixing(addedType, addedVolume, color, suppressDangerWarning);
            }
            UpdateVisuals();
            onLiquidChanged?.Invoke(this);
        }

        public float RemoveLiquid(float amount)
        {
            float removed = Mathf.Min(amount, volume);
            volume -= removed;
            if (volume <= 0.01f)
            {
                volume = 0;
                type = LiquidType.None;
                liquidColor = Color.clear;
                reactionPulseStrength = 0f;
                reactionTintDuration = 0f;
            }
            UpdateVisuals();
            onLiquidChanged?.Invoke(this);
            return removed;
        }

        private void HandleMixing(LiquidType otherType, float otherVolume, Color otherColor, bool suppressDangerWarning)
        {
            float totalVolume = volume + otherVolume;
            liquidColor = Color.Lerp(liquidColor, otherColor, otherVolume / totalVolume);
            volume = Mathf.Min(totalVolume, maxVolume);
            UpdateVisuals();
            ChemicalReaction.CheckReaction(this, otherType, otherVolume, suppressDangerWarning);
        }

        public void AnimateReactionTint(Color previousColor, float duration)
        {
            reactionTintFrom = VisibleColor(previousColor);
            reactionTintStartedAt = Time.unscaledTime;
            reactionTintDuration = Mathf.Max(0f, duration);
        }

        public void AnimateReactionSurface(float strength)
        {
            reactionPulseStartedAt = Time.unscaledTime;
            reactionPulseStrength = Mathf.Clamp01(strength);
        }

        private static Color VisibleColor(Color color) => color == Color.clear
            ? new Color(0.72f, 0.84f, 0.96f, 0.5f) : color;

        private Color GetDisplayColor()
        {
            Color target = VisibleColor(liquidColor);
            if (reactionTintDuration <= 0f) return target;
            float t = (Time.unscaledTime - reactionTintStartedAt) / reactionTintDuration;
            if (t >= 1f)
            {
                reactionTintDuration = 0f;
                return target;
            }
            return Color.Lerp(reactionTintFrom, target, Mathf.SmoothStep(0f, 1f, t));
        }

        public void UpdateVisuals()
        {
            if (liquidRenderer != null)
            {
                liquidRenderer.gameObject.SetActive(volume > 0.01f);

                if (liquidMeshTransform != null)
                {
                    float fillRatio = Mathf.Clamp01(volume / maxVolume);
                    CaptureLiquidBasePosition();
                    Vector3 pos = liquidMeshTransform.localPosition;
                    pos.y = GetSurfaceLocalY(fillRatio);
                    liquidMeshTransform.localPosition = pos;

                    Vector3 scale = liquidMeshTransform.localScale;
                    scale.y = liquidFullLocalScaleY * Mathf.Lerp(0.01f, 1f, fillRatio);
                    liquidMeshTransform.localScale = scale;

                    // Keep the liquid surface level while the container tilts for pouring.
                    if (Vector3.Angle(transform.up, Vector3.up) > 0.5f)
                    {
                        Vector3 forward = Vector3.ProjectOnPlane(
                            transform.forward, Vector3.up);
                        if (forward.sqrMagnitude > 0.0001f)
                            liquidMeshTransform.rotation =
                                Quaternion.LookRotation(forward.normalized, Vector3.up);
                    }
                }
                UpdateLiquidShaderProperties(GetDisplayColor());
            }
        }

        private void UpdateLiquidShaderProperties(Color displayColor)
        {
            if (liquidMaterial == null) return;

            bool spatialMix = liquidMaterial.HasProperty("_MixProgress");
            if (spatialMix)
            {
                float mix = reactionTintDuration > 0f
                    ? Mathf.Clamp01((Time.unscaledTime - reactionTintStartedAt) / reactionTintDuration) : 1f;
                liquidMaterial.SetFloat("_MixProgress", mix);
                liquidMaterial.SetColor("_MixFrom", reactionTintFrom);
                displayColor = VisibleColor(liquidColor);
            }
            if (liquidMaterial.HasProperty("_Color"))
                liquidMaterial.SetColor("_Color", displayColor);

            if (liquidMaterial.HasProperty("_DepthColor"))
            {
                liquidMaterial.SetColor("_DepthColor", new Color(
                    displayColor.r * 0.42f,
                    displayColor.g * 0.42f,
                    displayColor.b * 0.58f,
                    1f));
            }

            if (liquidMaterial.HasProperty("_Heat"))
                liquidMaterial.SetFloat("_Heat", Mathf.InverseLerp(25f, 100f, temperature));

            if (liquidMaterial.HasProperty("_RippleStrength"))
                liquidMaterial.SetFloat(
                    "_RippleStrength", Mathf.Clamp01(0.2f + stirAmount * 0.08f));

            if (liquidMaterial.HasProperty("_Wave"))
                liquidMaterial.SetFloat(
                    "_Wave", Mathf.Lerp(0.002f, 0.018f, Mathf.Clamp01(stirAmount * 0.08f)));

            if (liquidMaterial.HasProperty("_SurfaceLevel") &&
                liquidMeshTransform != null)
            {
                Bounds bounds = liquidRenderer.bounds;
                liquidMaterial.SetFloat("_SurfaceLevel", bounds.max.y);
                if (spatialMix)
                {
                    Vector3 center = bounds.center;
                    liquidMaterial.SetVector("_ReactionField", new Vector4(
                        center.x, center.z, Mathf.Max(0.012f, bounds.extents.x),
                        Mathf.Max(0.012f, bounds.extents.z)));
                    liquidMaterial.SetFloat("_ReactionDepth", Mathf.Max(0.02f, bounds.size.y));
                    float age = Mathf.Clamp01((Time.unscaledTime - reactionPulseStartedAt) / 2.2f);
                    liquidMaterial.SetVector("_SurfacePulse",
                        new Vector4(age, reactionPulseStrength * (1f - age) * (1f - age), 0f, 0f));
                }
            }
        }

        public string GetLiquidName()
        {
            return GetLiquidName(type);
        }

        public static string GetLiquidName(LiquidType t)
        {
            switch (t)
            {
                case LiquidType.Water: return "水 (H2O)";
                case LiquidType.ConcentratedSulfuricAcid: return "浓硫酸 (H2SO4)";
                case LiquidType.DiluteSulfuricAcid: return "稀硫酸 (H2SO4)";
                case LiquidType.HydrochloricAcid: return "盐酸 (HCl)";
                case LiquidType.SodiumHydroxide: return "氢氧化钠 (NaOH)";
                case LiquidType.SodiumChloride: return "氯化钠 (NaCl)";
                case LiquidType.CopperSulfate: return "硫酸铜 (CuSO4)";
                case LiquidType.SodiumCarbonate: return "碳酸钠 (Na2CO3)";
                case LiquidType.CalciumChloride: return "氯化钙 (CaCl2)";
                case LiquidType.Phenolphthalein: return "酚酞指示剂";
                case LiquidType.Litmus: return "石蕊指示剂";
                case LiquidType.Ethanol: return "乙醇 (C2H5OH)";
                case LiquidType.HydrogenPeroxide: return "过氧化氢 (H2O2)";
                case LiquidType.ManganeseDioxide: return "二氧化锰 (MnO2)";
                case LiquidType.PotassiumPermanganate: return "高锰酸钾 (KMnO4)";
                case LiquidType.SilverNitrate: return "硝酸银 (AgNO3)";
                case LiquidType.BariumChloride: return "氯化钡 (BaCl2)";
                case LiquidType.Ammonia: return "氨水 (NH3-H2O)";
                case LiquidType.AceticAcid: return "醋酸 (CH3COOH)";
                case LiquidType.SodiumBicarbonate: return "碳酸氢钠 (NaHCO3)";
                case LiquidType.IronChloride: return "氯化铁 (FeCl3)";
                case LiquidType.PotassiumIodide: return "碘化钾 (KI)";
                case LiquidType.LeadNitrate: return "硝酸铅 (Pb(NO3)2)";
                case LiquidType.SodiumSulfate: return "硫酸钠 (Na2SO4)";
                case LiquidType.MagnesiumChloride: return "氯化镁 (MgCl2)";
                case LiquidType.ZincSulfate: return "硫酸锌 (ZnSO4)";
                case LiquidType.CobaltChloride: return "氯化钴 (CoCl2)";
                case LiquidType.NickelSulfate: return "硫酸镍 (NiSO4)";
                case LiquidType.SodiumThiosulfate: return "硫代硫酸钠 (Na2S2O3)";
                case LiquidType.IodineSolution: return "碘水 (I2)";
                case LiquidType.StarchSolution: return "淀粉溶液";
                case LiquidType.ChlorineWater: return "氯水 (Cl2)";
                case LiquidType.BromineWater: return "溴水 (Br2)";
                case LiquidType.SodiumMetal: return "金属钠 (Na)";
                case LiquidType.PotassiumMetal: return "金属钾 (K)";
                case LiquidType.WhitePhosphorus: return "白磷 (P4)";
                case LiquidType.ConcentratedNitricAcid: return "浓硝酸 (HNO3)";
                case LiquidType.DiluteNitricAcid: return "稀硝酸 (HNO3)";
                default: return "空";
            }
        }

        public static Color GetDefaultColor(LiquidType t)
        {
            switch (t)
            {
                case LiquidType.Water: return new Color(0.7f, 0.85f, 1f, 0.5f);
                case LiquidType.ConcentratedSulfuricAcid: return new Color(0.6f, 0.6f, 0.5f, 0.8f);
                case LiquidType.DiluteSulfuricAcid: return new Color(0.75f, 0.75f, 0.7f, 0.5f);
                case LiquidType.HydrochloricAcid: return new Color(0.8f, 0.85f, 0.7f, 0.5f);
                case LiquidType.SodiumHydroxide: return new Color(0.85f, 0.85f, 0.8f, 0.5f);
                case LiquidType.SodiumChloride: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.CopperSulfate: return new Color(0.1f, 0.3f, 0.9f, 0.7f);
                case LiquidType.SodiumCarbonate: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.CalciumChloride: return new Color(0.9f, 0.88f, 0.8f, 0.4f);
                case LiquidType.Phenolphthalein: return new Color(0.95f, 0.7f, 0.8f, 0.5f);
                case LiquidType.Litmus: return new Color(0.5f, 0.2f, 0.8f, 0.6f);
                case LiquidType.Ethanol: return new Color(0.95f, 0.95f, 0.8f, 0.3f);
                case LiquidType.HydrogenPeroxide: return new Color(0.85f, 0.9f, 0.95f, 0.4f);
                case LiquidType.ManganeseDioxide: return new Color(0.2f, 0.2f, 0.2f, 0.9f);
                case LiquidType.PotassiumPermanganate: return new Color(0.5f, 0f, 0.5f, 0.8f);
                case LiquidType.SilverNitrate: return new Color(0.85f, 0.85f, 0.85f, 0.5f);
                case LiquidType.BariumChloride: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.Ammonia: return new Color(0.85f, 0.9f, 0.85f, 0.4f);
                case LiquidType.AceticAcid: return new Color(0.9f, 0.9f, 0.75f, 0.4f);
                case LiquidType.SodiumBicarbonate: return new Color(0.95f, 0.93f, 0.88f, 0.4f);
                case LiquidType.IronChloride: return new Color(0.6f, 0.4f, 0.1f, 0.7f);
                case LiquidType.PotassiumIodide: return new Color(0.9f, 0.85f, 0.5f, 0.5f);
                case LiquidType.LeadNitrate: return new Color(0.9f, 0.9f, 0.85f, 0.5f);
                case LiquidType.SodiumSulfate: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.MagnesiumChloride: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.ZincSulfate: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.CobaltChloride: return new Color(0.3f, 0.3f, 0.9f, 0.7f);
                case LiquidType.NickelSulfate: return new Color(0.2f, 0.7f, 0.2f, 0.6f);
                case LiquidType.SodiumThiosulfate: return new Color(0.9f, 0.9f, 0.85f, 0.4f);
                case LiquidType.IodineSolution: return new Color(0.5f, 0.2f, 0.1f, 0.7f);
                case LiquidType.StarchSolution: return new Color(0.95f, 0.95f, 0.9f, 0.3f);
                case LiquidType.ChlorineWater: return new Color(0.7f, 0.9f, 0.5f, 0.4f);
                case LiquidType.BromineWater: return new Color(0.7f, 0.3f, 0.1f, 0.6f);
                case LiquidType.SodiumMetal: return new Color(0.85f, 0.85f, 0.8f, 1f);
                case LiquidType.PotassiumMetal: return new Color(0.8f, 0.75f, 0.7f, 1f);
                case LiquidType.WhitePhosphorus: return new Color(0.95f, 0.95f, 0.8f, 0.9f);
                case LiquidType.ConcentratedNitricAcid: return new Color(0.8f, 0.8f, 0.5f, 0.6f);
                case LiquidType.DiluteNitricAcid: return new Color(0.85f, 0.85f, 0.7f, 0.5f);
                default: return Color.clear;
            }
        }
    }
}
