using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ChemistryLab;
using ChemistryLab.Core;
using ChemistryLab.AI;
using ChemistryLab.Stations;

namespace ChemistryLab.UI
{
    /// <summary>
    /// One-click demonstration that animates a temporary pourer over the
    /// target beaker, transfers liquid, and shows the reaction without moving
    /// or colliding with the original equipment.
    /// </summary>
    public class AutoPourDemo : MonoBehaviour
    {
        private Coroutine _demo;
        private bool _pourSucceeded;
        private bool _lastPourSucceeded;
        private DangerWarningController _dangerController;
        private DangerWarningEvent _pendingDangerEvent;
        private bool _waitingForDangerDecision;
        private bool _dangerExperienceApproved;
        private LiquidType _pendingDangerSource = LiquidType.None;
        private LiquidType _pendingDangerTarget = LiquidType.None;
        // Keep the transient state of the scripted pour so an interrupted
        // recording can restore the learner's scene instead of leaving the
        // beakers frozen or a half-built liquid stream behind.
        private List<RigidbodyState> _activeFrozenObjects;
        private GameObject _activePourer;
        private StreamVisual _activeStream;
        // The dangerous-response visuals are intentionally kept separate from
        // the pour state. They can be cleared on a replay without changing the
        // confirmation, reporting, or chemistry flow.
        private GameObject _activeDangerAfterglow;
        private LiquidContainer _dangerAfterglowTarget;
        private Color _dangerAfterglowBaseColor;
        private LiquidContainer _experimentReceiver;
        private string _receiverExperimentId = string.Empty;
        private LiquidContainer _captureWaterContainer;
        private LiquidContainer _captureAcidContainer;

        private const string ShowcaseWaterContainerName = "Water Beaker";
        private const string ShowcaseAcidContainerName = "Acid Beaker";

        /// <summary>
        /// Raised at the real visual boundary of an approved dangerous pour:
        /// steam, shockwave, and afterglow have just been created. The director
        /// uses this to align its evidence label and telemetry with the visible
        /// consequence rather than with the earlier confirmation click.
        /// </summary>
        public static event System.Action OnDangerConsequenceVisualStarted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInstall()
        {
            if (Object.FindObjectOfType<AutoPourDemo>() != null) return;
            var go = new GameObject("AutoPourDemo");
            go.AddComponent<AutoPourDemo>();
        }

        public static void PlaySafeAcidIntoWater()
        {
            AutoPourDemo demo = Object.FindObjectOfType<AutoPourDemo>();
            if (demo == null)
            {
                var go = new GameObject("AutoPourDemo");
                demo = go.AddComponent<AutoPourDemo>();
            }

            demo.RunDemo(true);
        }

        public static void PlayDangerWaterIntoAcid()
        {
            AutoPourDemo demo = Object.FindObjectOfType<AutoPourDemo>();
            if (demo == null)
            {
                var go = new GameObject("AutoPourDemo");
                demo = go.AddComponent<AutoPourDemo>();
            }

            demo.RequestDangerousDemo(LiquidType.Water, LiquidType.ConcentratedSulfuricAcid);
        }

        private void RequestDangerousDemo(LiquidType sourceType, LiquidType targetType)
        {
            if (_waitingForDangerDecision) return;

            _dangerController = ServiceLocator.Get<DangerWarningController>();
            if (_dangerController == null)
            {
                Debug.LogWarning("AutoPourDemo: dangerous showcase requires DangerWarningController; operation was not started.");
                return;
            }

            if (_dangerController.IsAwaitingConfirmation()) return;

            ReactionResult reaction = ChemicalReaction.GetReactionResult(
                targetType, sourceType);
            string message = reaction != null ? reaction.message : "该操作可能产生剧烈或有毒反应，需确认后在虚拟环境中体验";
            string equation = reaction != null ? reaction.equation : "危险反应：仅允许在虚拟环境中模拟";

            // Keep the warning spatially anchored to the receiver. This is
            // used by the presentation light and by the VR danger cue; using
            // the world origin makes the warning look disconnected from the
            // beaker in a headset or desktop mirror.
            LiquidContainer receiver = FindContainerForType(targetType);
            Vector3 dangerPosition = receiver != null ? receiver.transform.position : Vector3.zero;

            _waitingForDangerDecision = true;
            _pendingDangerSource = sourceType;
            _pendingDangerTarget = targetType;
            _dangerController.OnStudentProceeded += HandleDangerProceeded;
            _dangerController.OnStudentCancelled += HandleDangerCancelled;
            _dangerController.TriggerDangerWarning(
                DangerLevel.Critical,
                message,
                dangerPosition,
                equation,
                ResolveDangerType(sourceType, targetType));
            _pendingDangerEvent = _dangerController.GetCurrentDangerEvent();
        }

        private void HandleDangerProceeded(DangerWarningEvent dangerEvent)
        {
            if (!_waitingForDangerDecision || dangerEvent != _pendingDangerEvent) return;
            LiquidType approvedSource = _pendingDangerSource;
            LiquidType approvedTarget = _pendingDangerTarget;
            UnsubscribeDangerDecision();
            _dangerExperienceApproved = true;
            RunPour(approvedSource, approvedTarget);
        }

        private void HandleDangerCancelled(DangerWarningEvent dangerEvent)
        {
            if (!_waitingForDangerDecision || dangerEvent != _pendingDangerEvent) return;
            _lastPourSucceeded = false;
            UnsubscribeDangerDecision();
        }

        private void UnsubscribeDangerDecision()
        {
            if (_dangerController != null)
            {
                _dangerController.OnStudentProceeded -= HandleDangerProceeded;
                _dangerController.OnStudentCancelled -= HandleDangerCancelled;
            }
            _dangerController = null;
            _pendingDangerEvent = null;
            _pendingDangerSource = LiquidType.None;
            _pendingDangerTarget = LiquidType.None;
            _waitingForDangerDecision = false;
        }

        private void OnDestroy()
        {
            ResetForReplay();
        }

        /// <summary>
        /// Stops a partially recorded demo and clears its approval token. This
        /// is intentionally public so F8/F9 can be safely replayed after a
        /// presenter cancels or interrupts a run.
        /// </summary>
        public void ResetForReplay()
        {
            if (_demo != null)
            {
                StopCoroutine(_demo);
                _demo = null;
            }
            // PourRoutine starts short-lived flash/shockwave coroutines after
            // the main routine begins. Stop those too, otherwise an aborted
            // recording can leak a reaction effect into the next take.
            StopAllCoroutines();
            RestoreObjects(_activeFrozenObjects);
            _activeFrozenObjects = null;
            if (_activeStream != null)
            {
                DestroyStreamVisual(_activeStream);
                if (_activeStream.root != null) Object.Destroy(_activeStream.root);
                _activeStream = null;
            }
            if (_activePourer != null)
            {
                Object.Destroy(_activePourer);
                _activePourer = null;
            }
            ClearDangerAfterglow(true);
            UnsubscribeDangerDecision();
            _dangerExperienceApproved = false;
            _experimentReceiver = null;
            _receiverExperimentId = string.Empty;
            _captureWaterContainer = null;
            _captureAcidContainer = null;
            _pourSucceeded = false;
            _lastPourSucceeded = false;
        }

        public static void ResetAllForReplay()
        {
            Object.FindObjectOfType<AutoPourDemo>()?.ResetForReplay();
        }

        public static void CancelCurrentPour()
        {
            AutoPourDemo demo = Object.FindObjectOfType<AutoPourDemo>();
            if (demo != null && (demo._demo != null || demo._waitingForDangerDecision))
                demo.ResetForReplay();
        }

        public void RunDemo(bool acidIntoWater)
        {
            if (_demo != null || _waitingForDangerDecision) return;
            // The approval flag is set only by the DangerWarningController
            // callback. A direct call to RunDemo(false) can never bypass the
            // confirmation protocol.
            if (!acidIntoWater && !_dangerExperienceApproved)
            {
                RequestDangerousDemo(LiquidType.Water, LiquidType.ConcentratedSulfuricAcid);
                return;
            }
            if (acidIntoWater) _dangerExperienceApproved = false;
            _lastPourSucceeded = false;
            _demo = StartCoroutine(TrackPourRoutine(PourRoutine(acidIntoWater)));
        }

        public static void PlayPour(LiquidType sourceType, LiquidType targetType)
        {
            GetOrCreateDemo().RunPour(sourceType, targetType);
        }

        public static IEnumerator PlayPourAndWait(LiquidType sourceType, LiquidType targetType, System.Action<bool> completed)
        {
            AutoPourDemo demo = GetOrCreateDemo();
            if (demo._demo != null || demo._waitingForDangerDecision)
            {
                completed?.Invoke(false);
                yield break;
            }

            demo._lastPourSucceeded = false;
            demo.RunPour(sourceType, targetType);
            float elapsed = 0f;
            const float timeoutSeconds = 30f;
            while ((demo._demo != null || demo._waitingForDangerDecision) && elapsed < timeoutSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            bool success = elapsed < timeoutSeconds && demo._lastPourSucceeded;
            if (!success && elapsed >= timeoutSeconds) demo.ResetForReplay();
            completed?.Invoke(success);
        }

        private static AutoPourDemo GetOrCreateDemo()
        {
            AutoPourDemo demo = Object.FindObjectOfType<AutoPourDemo>();
            if (demo != null) return demo;
            var go = new GameObject("AutoPourDemo");
            return go.AddComponent<AutoPourDemo>();
        }

        private IEnumerator TrackPourRoutine(IEnumerator routine)
        {
            _pourSucceeded = false;
            yield return routine;
            _lastPourSucceeded = _pourSucceeded;
            _demo = null;
        }

        public void RunPour(LiquidType sourceType, LiquidType targetType)
        {
            if (_demo != null || _waitingForDangerDecision) return;
            _lastPourSucceeded = false;
            ReactionResult plannedReaction = ChemicalReaction.GetReactionResult(targetType, sourceType);
            if (plannedReaction != null && plannedReaction.isDangerous && !_dangerExperienceApproved)
            {
                RequestDangerousDemo(sourceType, targetType);
                return;
            }
            if (plannedReaction == null || !plannedReaction.isDangerous)
                _dangerExperienceApproved = false;
            _demo = StartCoroutine(TrackPourRoutine(PourRoutine(sourceType, targetType)));
        }

        private static string ResolveDangerType(LiquidType sourceType, LiquidType targetType)
        {
            if (sourceType == LiquidType.Water && targetType == LiquidType.ConcentratedSulfuricAcid)
                return "水倒入浓硫酸";
            if (sourceType == LiquidType.SodiumMetal && targetType == LiquidType.Water)
                return "钠与水";
            if (sourceType == LiquidType.HydrochloricAcid && targetType == LiquidType.PotassiumPermanganate)
                return "氯气制备";
            return LiquidContainer.GetLiquidName(sourceType) + " -> " + LiquidContainer.GetLiquidName(targetType);
        }

        private IEnumerator PourRoutine(bool acidIntoWater)
        {
            LiquidType sourceType = acidIntoWater ? LiquidType.ConcentratedSulfuricAcid : LiquidType.Water;
            LiquidType targetType = acidIntoWater ? LiquidType.Water : LiquidType.ConcentratedSulfuricAcid;
            yield return PourRoutine(sourceType, targetType);
        }

        private IEnumerator PourRoutine(LiquidType sourceType, LiquidType targetType)
        {
            bool approvalForThisPour = _dangerExperienceApproved;
            // Consume the approval token before resolving scene references so
            // every failure path remains locked behind a fresh confirmation.
            _dangerExperienceApproved = false;
            LiquidContainer source = FindContainerForType(sourceType);
            LiquidContainer target = targetType == LiquidType.None
                ? FindSafeTargetForPour(source, sourceType)
                : FindContainerForType(targetType, source);

            if (source == null || target == null || source == target)
            {
                Debug.LogError($"AutoPourDemo: cannot find a valid source/target pair for {sourceType} -> {targetType}");
                yield break;
            }

            Debug.Log($"[ChemVR][Demo] Pour pair: {source.name} at {source.transform.position} -> {target.name} at {target.transform.position}", this);
            if (targetType == LiquidType.None)
                _experimentReceiver = target;

            float desiredSourceVolume = sourceType == LiquidType.ConcentratedSulfuricAcid ? 150f
                : sourceType == LiquidType.Water ? 180f
                : Mathf.Clamp(source.volume > 0.01f ? source.volume : 120f, 80f, 220f);
            float desiredTargetVolume = targetType == LiquidType.Water ? 275f
                : targetType == LiquidType.ConcentratedSulfuricAcid ? 120f
                : Mathf.Clamp(target.volume > 0.01f ? target.volume : 200f, 80f, 320f);

            bool observationPour = target.GetComponent<StationObservationVessel>() != null;
            if (!observationPour)
                PrepareDemoContainer(source, sourceType, desiredSourceVolume);
            // Each scripted pass restores the receiver to its designated role.
            // Without this, the safe pass leaves Water Beaker as dilute acid and
            // the later danger pass cannot reproduce the intended reaction.
            if (!observationPour)
                PrepareDemoContainer(target, targetType == LiquidType.None ? target.type : targetType, desiredTargetVolume);
            // Remember the receiving vessel across a multi-step desktop
            // workflow. This keeps the next reagent going into the vessel
            // just filled, instead of selecting a similarly typed stock
            // bottle elsewhere in the scene.
            _experimentReceiver = target;

            if (source.volume <= 0.01f)
            {
                Debug.LogWarning("AutoPourDemo: source beaker is empty after reset, cannot pour.");
                yield break;
            }

            source.EnsureLiquidVisuals();
            target.EnsureLiquidVisuals();

            LiquidType targetInitialType = target.type;
            Color sourceColor = source.liquidColor;
            // Resolve before liquid is transferred. The receiver changes to the
            // product on its first frame, so resolving later loses the sequence
            // that distinguishes the safe and dangerous dilution paths.
            ReactionResult plannedReaction = ChemicalReaction.GetReactionResult(targetInitialType, sourceType);
            bool isAcknowledgedDangerDemo = approvalForThisPour && plannedReaction != null && plannedReaction.isDangerous;
            float volumeToPour = observationPour
                ? Mathf.Min(source.volume,
                    Mathf.Max(0f, target.maxVolume - target.volume),
                    target.maxVolume * (sourceType == LiquidType.Phenolphthalein ? 0.012f : 0.21f))
                : Mathf.Min(source.volume, 130f);
            if (volumeToPour <= 0.01f) yield break;

            List<RigidbodyState> frozen = FreezeObjects(source.gameObject, target.gameObject);
            _activeFrozenObjects = frozen;
            StabilizeTable();

            GameObject pourer = CreatePourerVisual(
                source.transform.position + Vector3.up * 0.16f,
                sourceColor);
            StreamVisual stream = CreateStreamVisual(sourceColor);
            _activePourer = pourer;
            _activeStream = stream;

            Vector3 startPosition = source.transform.position + Vector3.up * 0.16f;
            Vector3 hoverPosition = target.transform.position + Vector3.up * 0.52f;
            Quaternion startRotation = Quaternion.identity;
            Quaternion pourRotation = Quaternion.Euler(74f, 0f, 0f);

            pourer.transform.position = startPosition;
            pourer.transform.rotation = startRotation;

            float moveTime = 0f;
            float moveDuration = 0.75f;
            while (moveTime < moveDuration)
            {
                // Showcase playback must continue even when the presenter has
                // paused the simulation or a capture harness changes the
                // global time scale. All other showcase timings already use
                // realtime clocks, so keep the pour animation on that clock.
                moveTime += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(moveTime / moveDuration);
                pourer.transform.position = Vector3.Lerp(startPosition, hoverPosition, t);
                pourer.transform.rotation = Quaternion.Slerp(startRotation, pourRotation, t);
                yield return null;
            }

            float poured = 0f;
            float pourRate = 40f;
            while (poured < volumeToPour && source.volume > 0.01f)
            {
                UpdateStreamVisual(stream, GetPourNozzlePosition(pourer), GetTargetSurfacePosition(target));
                float amount = Mathf.Min(pourRate * Time.unscaledDeltaTime, volumeToPour - poured);
                if (observationPour)
                {
                    // A scripted pour is one dose. Commit it after the animation
                    // so later frames cannot wash out its first reaction.
                    poured += amount;
                    yield return null;
                    continue;
                }
                float removed = source.RemoveLiquid(amount);
                if (removed <= 0f) break;

                // A dangerous showcase reaches this code only after the learner
                // explicitly confirms the risk. We still record the operation,
                // but suppress the second in-scene confirmation from the first
                // reactive frame.
                target.AddLiquid(sourceType, removed, sourceColor, isAcknowledgedDangerDemo);
                poured += removed;
                yield return null;
            }
            if (observationPour)
            {
                poured = source.RemoveLiquid(poured);
                if (poured > 0.01f) target.AddLiquid(sourceType, poured, sourceColor, isAcknowledgedDangerDemo);
            }

            DestroyStreamVisual(stream);
            if (_activeStream == stream) _activeStream = null;

            pourer.transform.rotation = startRotation;
            pourer.transform.position = startPosition;
            Object.Destroy(pourer, 1.2f);
            if (_activePourer == pourer) _activePourer = null;

            RestoreObjects(frozen);
            if (_activeFrozenObjects == frozen) _activeFrozenObjects = null;
            StabilizeTable();

            var monitor = ServiceLocator.Get<ExperimentMonitor>();
            if (monitor != null)
            {
                if (isAcknowledgedDangerDemo)
                {
                    monitor.RecordAcknowledgedDangerOperation(sourceType, targetInitialType, target, 40f);
                }
                else
                {
                    monitor.CheckPouringAction(sourceType, targetInitialType, target, 40f);
                }
            }
            else
            {
                ServiceLocator.Get<ExperimentFlowController>()?.CheckAction("pour", sourceType, targetInitialType);
            }

            ReactionResult reaction = plannedReaction;
            string reactionTitle = reaction != null ? reaction.message : "";
            string reactionMessage = reaction != null ? reaction.message : "";
            string reactionEquation = reaction != null ? reaction.equation : "";
            if (string.IsNullOrEmpty(reactionTitle))
            {
                reactionTitle = $"{LiquidContainer.GetLiquidName(sourceType)} 转移完成";
            }
            if (string.IsNullOrEmpty(reactionMessage))
            {
                reactionMessage = $"{LiquidContainer.GetLiquidName(sourceType)} 已倒入 {target.name}";
            }
            if (string.IsNullOrEmpty(reactionEquation))
            {
                reactionEquation = "";
            }

            if (reaction == null)
            {
                monitor?.TriggerInfo(reactionMessage, target.transform.position, reactionEquation);
            }

            var vrUi = ServiceLocator.Get<VRWorldSpaceUI>();
            vrUi?.ShowInfo(reactionTitle, reactionMessage, reactionEquation);

            bool legacyShowcase = IsCaptureRun();
            if (legacyShowcase)
            {
                SpawnBurst(target.transform.position + Vector3.up * 0.18f, new Color(1f, 0.55f, 0.05f, 1f), isAcknowledgedDangerDemo ? 1.35f : 1f);
                SpawnBurst(target.transform.position + Vector3.up * 0.34f, new Color(1f, 0.78f, 0.15f, 1f), isAcknowledgedDangerDemo ? 1.2f : 0.85f);
            }
            bool showDangerConsequence = reaction != null && reaction.isDangerous && isAcknowledgedDangerDemo;
            if (showDangerConsequence)
            {
                bool toxicGas = sourceType == LiquidType.HydrochloricAcid && targetInitialType == LiquidType.PotassiumPermanganate;
                bool activeMetal = sourceType == LiquidType.SodiumMetal && targetInitialType == LiquidType.Water;
                Color consequenceColor = toxicGas
                    ? new Color(0.70f, 0.92f, 0.18f, 1f)
                    : activeMetal ? new Color(1f, 0.72f, 0.10f, 1f) : Color.red;
                Color vaporColor = toxicGas
                    ? new Color(0.68f, 0.86f, 0.20f, 0.76f)
                    : new Color(0.92f, 0.96f, 1f, 0.8f);
                SpawnBurst(target.transform.position + Vector3.up * 0.45f, consequenceColor, toxicGas ? 2.05f : 1.7f);
                ClearDangerAfterglow(true);
                _activeDangerAfterglow = CreateDangerAfterglowRoot(target);
                _dangerAfterglowTarget = target;
                _dangerAfterglowBaseColor = target.liquidColor;

                // All three layers are visual-only, own no colliders, and
                // run only after DangerWarningController has accepted the
                // learner's explicit confirmation.
                CreateSteamEffect(target.transform.position + Vector3.up * 0.20f, toxicGas ? 3.8f : 2.9f,
                    vaporColor, true, _activeDangerAfterglow.transform);
                StartCoroutine(ShockwaveRoutine(target.transform.position + Vector3.up * 0.04f,
                    consequenceColor, activeMetal ? 2.8f : 2.45f, _activeDangerAfterglow.transform));
                StartCoroutine(DangerAfterglowRoutine(target, 2.9f));
                OnDangerConsequenceVisualStarted?.Invoke();
            }
            else if (legacyShowcase && reaction != null && reaction.temperatureChange > 0f)
            {
                CreateSteamEffect(target.transform.position + Vector3.up * 0.18f, 1.25f, new Color(0.92f, 0.96f, 1f, 0.46f));
            }

            if (legacyShowcase && !showDangerConsequence)
                StartCoroutine(FlashTarget(target, targetInitialType == LiquidType.Water && sourceType == LiquidType.ConcentratedSulfuricAcid));
            _pourSucceeded = true;
        }

        private sealed class StreamVisual
        {
            public GameObject root;
            public Transform stream;
            public ParticleSystem droplets;
        }

        private static StreamVisual CreateStreamVisual(Color color)
        {
            var root = new GameObject("AutoPourLiquidStream");
            var stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            stream.name = "Continuous Liquid Stream";
            stream.transform.SetParent(root.transform, false);
            Collider collider = stream.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider);
            SetStreamMaterial(stream.GetComponent<Renderer>(), color);

            var dropletsGo = new GameObject("Stream Droplets");
            dropletsGo.transform.SetParent(root.transform, false);
            var droplets = dropletsGo.AddComponent<ParticleSystem>();
            var main = droplets.main;
            main.playOnAwake = false;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 180;
            main.startLifetime = 0.38f;
            main.startSpeed = 0.25f;
            main.startSize = 0.034f;
            main.startColor = color;
            var emission = droplets.emission;
            emission.rateOverTime = 120f;
            var shape = droplets.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.009f;
            var velocity = droplets.velocityOverLifetime;
            velocity.enabled = false;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.62f, -0.62f);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.enabled = true;

            ParticleSystemRenderer renderer = droplets.GetComponent<ParticleSystemRenderer>();
            Shader particleShader = Shader.Find("Particles/Standard Unlit");
            if (particleShader != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.sharedMaterial = CreateSoftParticleMaterial(particleShader, color);
            }

            root.SetActive(false);
            return new StreamVisual { root = root, stream = stream.transform, droplets = droplets };
        }

        private static void UpdateStreamVisual(StreamVisual visual, Vector3 start, Vector3 end)
        {
            if (visual == null || visual.root == null || visual.stream == null) return;
            if (!visual.root.activeSelf)
            {
                visual.root.SetActive(true);
                visual.droplets?.Play();
            }

            Vector3 delta = end - start;
            float length = delta.magnitude;
            if (length < 0.01f) return;

            visual.stream.position = (start + end) * 0.5f;
            visual.stream.rotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
            // The original 18 mm stream is effectively sub-pixel in a Quest
            // mirror at a two-metre station distance. Keep the effect stylized
            // but large enough to read clearly in both eyes.
            visual.stream.localScale = new Vector3(0.038f, length * 0.5f, 0.038f);
            if (visual.droplets != null) visual.droplets.transform.position = start;
        }

        private static void DestroyStreamVisual(StreamVisual visual)
        {
            if (visual == null || visual.root == null) return;
            if (visual.droplets != null) visual.droplets.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(visual.root, 0.8f);
        }

        private static Vector3 GetPourNozzlePosition(GameObject pourer)
        {
            return pourer != null
                ? pourer.transform.TransformPoint(new Vector3(0f, -0.085f, 0f))
                : Vector3.zero;
        }

        private static Vector3 GetTargetSurfacePosition(LiquidContainer target)
        {
            if (target == null) return Vector3.zero;
            Bounds bounds = GetRendererBounds(target.gameObject);
            return new Vector3(bounds.center.x, bounds.max.y + 0.015f, bounds.center.z);
        }

        private static Bounds GetRendererBounds(GameObject go)
        {
            Renderer[] renderers = go != null ? go.GetComponentsInChildren<Renderer>(true) : null;
            if (renderers == null || renderers.Length == 0)
                return new Bounds(go != null ? go.transform.position : Vector3.zero, Vector3.one * 0.2f);

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private static void SetStreamMaterial(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Diffuse");
            if (shader == null) return;

            Color streamColor = color;
            streamColor.a = Mathf.Clamp(streamColor.a + 0.22f, 0.58f, 0.92f);
            var material = new Material(shader) { color = streamColor };
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", streamColor * 0.28f);
            }
            material.SetFloat("_Mode", 3f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
            renderer.sharedMaterial = material;
        }

        private class RigidbodyState
        {
            public Rigidbody rigidbody;
            public bool wasKinematic;
            public bool usedGravity;
            public Vector3 velocity;
            public Vector3 angularVelocity;
        }

        private static List<RigidbodyState> FreezeObjects(params GameObject[] objects)
        {
            var states = new List<RigidbodyState>();
            var seen = new HashSet<Rigidbody>();

            for (int i = 0; i < objects.Length; i++)
            {
                GameObject go = objects[i];
                if (go == null) continue;

                Rigidbody[] rigidbodies = go.GetComponentsInChildren<Rigidbody>(true);
                for (int j = 0; j < rigidbodies.Length; j++)
                {
                    Rigidbody rb = rigidbodies[j];
                    if (rb == null || !seen.Add(rb)) continue;

                    states.Add(new RigidbodyState
                    {
                        rigidbody = rb,
                        wasKinematic = rb.isKinematic,
                        usedGravity = rb.useGravity,
                        velocity = rb.velocity,
                        angularVelocity = rb.angularVelocity
                    });

                    if (!rb.isKinematic)
                    {
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }

                    rb.isKinematic = true;
                    rb.useGravity = false;
                }
            }

            return states;
        }

        private static void RestoreObjects(List<RigidbodyState> states)
        {
            if (states == null) return;
            for (int i = 0; i < states.Count; i++)
            {
                RigidbodyState state = states[i];
                if (state == null || state.rigidbody == null) continue;
                state.rigidbody.isKinematic = state.wasKinematic;
                state.rigidbody.useGravity = state.usedGravity;
                if (!state.wasKinematic)
                {
                    state.rigidbody.velocity = state.velocity;
                    state.rigidbody.angularVelocity = state.angularVelocity;
                }
            }
        }

        private static GameObject CreatePourerVisual(Vector3 position, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "AutoPourPourerVisual";
            go.transform.position = position;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = new Vector3(0.11f, 0.15f, 0.11f);

            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
                Object.Destroy(collider);
            }

            Rigidbody rb = go.GetComponent<Rigidbody>();
            if (rb != null) Object.Destroy(rb);

            Renderer renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                Shader shader = Shader.Find("Standard");
                if (shader == null) shader = Shader.Find("Diffuse");
                if (shader != null)
                {
                    Material material = new Material(shader);
                    material.color = color;
                    if (material.HasProperty("_EmissionColor"))
                    {
                        material.EnableKeyword("_EMISSION");
                        material.SetColor("_EmissionColor", color * 0.55f);
                    }
                    material.SetFloat("_Mode", 3f);
                    material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    material.SetInt("_ZWrite", 0);
                    material.DisableKeyword("_ALPHATEST_ON");
                    material.EnableKeyword("_ALPHABLEND_ON");
                    material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    material.renderQueue = 3000;
                    renderer.sharedMaterial = material;
                }
            }

            return go;
        }

        private static GameObject FindTableObject()
        {
            GameObject table = GameObject.Find("Interactive Lab Table");
            if (table != null) return table;
            return GameObject.Find("Runtime Interactive Lab Table");
        }

        private static void StabilizeTable()
        {
            string[] tableNames = { "Interactive Lab Table", "Runtime Interactive Lab Table" };
            for (int i = 0; i < tableNames.Length; i++)
            {
                GameObject table = GameObject.Find(tableNames[i]);
                if (table == null) continue;

                Rigidbody rb = table.GetComponent<Rigidbody>();
                if (rb == null) continue;

                if (!rb.isKinematic)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }

                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private static List<Collider> DisablePhysicsColliders(params GameObject[] objects)
        {
            var disabledColliders = new List<Collider>();
            for (int i = 0; i < objects.Length; i++)
            {
                GameObject go = objects[i];
                if (go == null) continue;

                Rigidbody rb = go.GetComponent<Rigidbody>();
                if (rb != null && !rb.isKinematic)
                {
                    rb.isKinematic = true;
                }

                Collider[] colliders = go.GetComponentsInChildren<Collider>(true);
                for (int j = 0; j < colliders.Length; j++)
                {
                    Collider col = colliders[j];
                    if (col == null || !col.enabled) continue;
                    col.enabled = false;
                    disabledColliders.Add(col);
                }
            }

            return disabledColliders;
        }

        private static void RestoreColliders(List<Collider> disabledColliders)
        {
            if (disabledColliders == null) return;
            for (int i = 0; i < disabledColliders.Count; i++)
            {
                if (disabledColliders[i] != null) disabledColliders[i].enabled = true;
            }
        }

        private LiquidContainer FindContainerForType(LiquidType liquidType, LiquidContainer source = null)
        {
            if (IsCaptureRun())
            {
                LiquidContainer captureMatch = FindCaptureContainerForType(liquidType);
                if (captureMatch != null) return captureMatch;
            }

            // Resolve the active experiment first so a receiver cached during
            // the previous experiment cannot leak into the next station.
            Transform stationRoot = FindCurrentExperimentStationRoot();
            if (_experimentReceiver != null && _experimentReceiver != source && _experimentReceiver.gameObject.activeInHierarchy &&
                _experimentReceiver.type == liquidType)
                return _experimentReceiver;

            LiquidContainer stationMatch = FindBestContainerInRoot(stationRoot, liquidType, source);
            if (stationMatch != null) return stationMatch;

            string preferredName = liquidType == LiquidType.Water ? ShowcaseWaterContainerName :
                liquidType == LiquidType.ConcentratedSulfuricAcid ? ShowcaseAcidContainerName : string.Empty;
            if (!string.IsNullOrEmpty(preferredName))
            {
                GameObject preferredObject = GameObject.Find(preferredName);
                LiquidContainer preferred = ResolveBestContainer(preferredObject);
                if (preferred != null) return preferred;
            }

            LiquidContainer[] containers = Object.FindObjectsOfType<LiquidContainer>(true);
            LiquidContainer fallback = null;
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer container = containers[i];
                if (container == null || container.type != liquidType) continue;
                // The single-step VR director may keep authored beakers
                // inactive while creating a focused reagent. Prefer active
                // scene objects so scripted demonstrations stay in the frame
                // the learner is actually seeing.
                if (container.gameObject.activeInHierarchy && container.volume > 0.01f) return container;
                if (fallback == null && container.gameObject.activeInHierarchy) fallback = container;
                if (fallback == null && container.volume > 0.01f) fallback = container;
            }
            return fallback;
        }

        private LiquidContainer FindCaptureContainerForType(LiquidType liquidType)
        {
            bool isWater = liquidType == LiquidType.Water;
            if (!isWater && liquidType != LiquidType.ConcentratedSulfuricAcid) return null;

            LiquidContainer cached = isWater ? _captureWaterContainer : _captureAcidContainer;
            if (cached != null && cached.gameObject.activeInHierarchy) return cached;

            string preferredName = isWater ? "Reagent_Water" : "Reagent_ConcentratedSulfuricAcid";
            GameObject preferredObject = GameObject.Find(preferredName);
            LiquidContainer preferred = preferredObject != null
                ? preferredObject.GetComponentInChildren<LiquidContainer>(true)
                : null;
            if (preferred != null)
            {
                if (isWater) _captureWaterContainer = preferred;
                else _captureAcidContainer = preferred;
                return preferred;
            }

            LiquidContainer[] containers = Object.FindObjectsOfType<LiquidContainer>(true);
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer candidate = containers[i];
                if (candidate == null || !candidate.gameObject.activeInHierarchy ||
                    candidate.type != liquidType) continue;
                if (isWater) _captureWaterContainer = candidate;
                else _captureAcidContainer = candidate;
                return candidate;
            }
            return null;
        }

        private static bool IsCaptureRun()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
                if (string.Equals(args[i], "-chemvr-capture", System.StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private Transform FindCurrentExperimentStationRoot()
        {
            ExperimentFlowController flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow == null) flow = Object.FindObjectOfType<ExperimentFlowController>();
            string experimentId = flow != null && flow.CurrentExperiment != null
                ? flow.CurrentExperiment.id
                : string.Empty;
            if (!string.Equals(_receiverExperimentId, experimentId, System.StringComparison.Ordinal))
            {
                _experimentReceiver = null;
                _receiverExperimentId = experimentId;
            }
            ChemVRStationRef station = string.IsNullOrEmpty(experimentId)
                ? null
                : ChemVRStationRef.FindStation(experimentId);
            return station != null ? station.transform : null;
        }

        private static LiquidContainer FindBestContainerInRoot(Transform root, LiquidType type, LiquidContainer exclude)
        {
            if (root == null) return null;
            LiquidContainer[] candidates = root.GetComponentsInChildren<LiquidContainer>(true);
            LiquidContainer best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < candidates.Length; i++)
            {
                LiquidContainer candidate = candidates[i];
                if (candidate == null || candidate == exclude || candidate.type != type ||
                    !candidate.gameObject.activeInHierarchy) continue;

                // Prefer the vessel with liquid for reagent roles, and the
                // closest receiver for empty/product roles.
                float score = (type == LiquidType.None && exclude != null
                    ? Vector3.Distance(candidate.transform.position, exclude.transform.position)
                    : (candidate.volume > 0.01f ? 0f : 10f));
                if (exclude != null && candidate.GetComponent<StationObservationVessel>() != null)
                    score -= 100f;
                if (score < bestScore)
                {
                    best = candidate;
                    bestScore = score;
                }
            }
            return best;
        }

        private static LiquidContainer ResolveBestContainer(GameObject host)
        {
            if (host == null) return null;
            LiquidContainer best = null;
            int bestScore = int.MinValue;
            foreach (LiquidContainer candidate in host.GetComponents<LiquidContainer>())
            {
                if (candidate == null) continue;
                int score = (candidate.volume > 0.01f ? 4 : 0) +
                            (candidate.type != LiquidType.None ? 2 : 0) +
                            (candidate.liquidRenderer != null ? 1 : 0);
                if (score > bestScore) { best = candidate; bestScore = score; }
            }
            return best;
        }

        private LiquidContainer FindSafeTargetForPour(LiquidContainer source, LiquidType sourceType)
        {
            Transform stationRoot = FindCurrentExperimentStationRoot();
            LiquidContainer stationReceiver = FindBestContainerInRoot(stationRoot, LiquidType.None, source);
            if (stationReceiver != null) return stationReceiver;

            LiquidContainer[] containers = Object.FindObjectsOfType<LiquidContainer>(true);
            LiquidContainer nearestReceiver = null;
            float nearestDistance = float.MaxValue;
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer container = containers[i];
                if (container == null || container == source) continue;
                if (container.type != LiquidType.None) continue;
                if (!container.gameObject.activeInHierarchy) continue;
                float distance = Vector3.Distance(source.transform.position, container.transform.position);
                if (distance < nearestDistance)
                {
                    nearestReceiver = container;
                    nearestDistance = distance;
                }
            }
            if (nearestReceiver != null) return nearestReceiver;

            // Never animate into an inactive receiver when a visible active
            // vessel is available. If the scene has no empty vessel, use the
            // nearest active chemically compatible receiver.
            LiquidContainer compatibleReceiver = null;
            float compatibleDistance = float.MaxValue;
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer container = containers[i];
                if (container != null && container != source && container.gameObject.activeInHierarchy && container.type != sourceType)
                {
                    if (ChemicalReaction.GetReactionResult(container.type, sourceType) == null)
                    {
                        float distance = Vector3.Distance(source.transform.position, container.transform.position);
                        if (distance < compatibleDistance)
                        {
                            compatibleReceiver = container;
                            compatibleDistance = distance;
                        }
                    }
                }
            }
            return compatibleReceiver;
        }

        private LiquidContainer FindContainer(string objectName, LiquidType liquidType)
        {
            if (string.IsNullOrEmpty(objectName)) return FindContainerForType(liquidType);
            GameObject namedObject = GameObject.Find(objectName);
            if (namedObject != null)
            {
                LiquidContainer namedContainer = ResolveBestContainer(namedObject);
                if (namedContainer == null)
                {
                    return null;
                }

                if (namedContainer.type == LiquidType.None)
                {
                    namedContainer.type = liquidType;
                }

                return namedContainer;
            }

            LiquidContainer[] containers = Object.FindObjectsOfType<LiquidContainer>(true);
            LiquidContainer fallback = null;
            for (int i = 0; i < containers.Length; i++)
            {
                LiquidContainer container = containers[i];
                if (container == null || container.type != liquidType) continue;
                if (container.gameObject.activeInHierarchy && container.volume > 0.01f) return container;
                if (fallback == null && container.gameObject.activeInHierarchy) fallback = container;
                if (fallback == null && container.volume > 0.01f) fallback = container;
            }

            return fallback;
        }

        private static void PrepareDemoContainer(LiquidContainer container, LiquidType type, float desiredVolume)
        {
            if (container == null) return;

            // This method is a deterministic reset point for F8/F9. A prior
            // dilution changes type, colour, temperature, and stirring state;
            // restoring only volume lets the next take show hot or grey
            // "water", which undermines the safe-versus-danger comparison.
            container.type = type;
            container.liquidColor = LiquidContainer.GetDefaultColor(type);
            container.temperature = 25f;
            container.stirAmount = 0f;

            if (container.maxVolume <= 0.01f) container.maxVolume = 500f;
            container.volume = Mathf.Clamp(desiredVolume, 0.01f, container.maxVolume);

            container.EnsureLiquidVisuals();
            container.UpdateVisuals();
            Debug.Log($"AutoPourDemo prepared {container.name}: type={container.type}, volume={container.volume:F1}");
        }

        private static void SpawnBurst(Vector3 position, Color color, float intensity = 1f)
        {
            float scale = Mathf.Clamp(intensity, 0.6f, 1.45f);
            var burstObject = new GameObject("ReactionBurst");
            burstObject.transform.position = position;

            var particles = burstObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.46f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.16f * scale, 0.34f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.016f * scale, 0.030f * scale);
            main.startColor = color;
            main.maxParticles = 24;
            main.loop = false;
            main.playOnAwake = false;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)Mathf.Clamp(Mathf.RoundToInt(10f * scale), 6, 16))
            });

            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.035f;

            ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            if (particleRenderer != null)
            {
                particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
                Shader particleShader = Shader.Find("Sprites/Default");
                if (particleShader == null) particleShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (particleShader != null)
                    particleRenderer.sharedMaterial = CreateSoftParticleMaterial(particleShader, color);
            }

            particles.Play();
            Object.Destroy(burstObject, 1.2f);
        }

        private static void CreateSteamEffect(Vector3 position, float duration, Color color, bool sustainedDangerSteam = false, Transform parent = null)
        {
            var steamObject = new GameObject("ReactionSteam");
            steamObject.transform.position = position;
            if (parent != null) steamObject.transform.SetParent(parent, true);
            var particles = steamObject.AddComponent<ParticleSystem>();
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = sustainedDangerSteam
                ? new ParticleSystem.MinMaxCurve(1.1f, 1.65f)
                : new ParticleSystem.MinMaxCurve(0.9f, 1.4f);
            main.startSpeed = sustainedDangerSteam
                ? new ParticleSystem.MinMaxCurve(0.20f, 0.46f)
                : new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSize = sustainedDangerSteam
                ? new ParticleSystem.MinMaxCurve(0.04f, 0.085f)
                : new ParticleSystem.MinMaxCurve(0.05f, 0.11f);
            main.startColor = color;
            main.maxParticles = sustainedDangerSteam ? 120 : 100;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            if (sustainedDangerSteam)
            {
                // A staged plume is still cheap enough for a headset but is
                // legible in a desktop mirror for roughly three seconds.
                emission.SetBursts(new[]
                {
                    new ParticleSystem.Burst(0f, 18),
                    new ParticleSystem.Burst(0.48f, 12),
                    new ParticleSystem.Burst(0.96f, 10),
                    new ParticleSystem.Burst(1.44f, 8)
                });
            }
            else
            {
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 38) });
            }
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = sustainedDangerSteam ? 18f : 24f;
            shape.radius = sustainedDangerSteam ? 0.12f : 0.14f;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = false;
            var upwardVelocity = sustainedDangerSteam
                ? new ParticleSystem.MinMaxCurve(0.22f, 0.48f)
                : new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = upwardVelocity;
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.enabled = true;
            if (sustainedDangerSteam)
            {
                var sizeOverLifetime = particles.sizeOverLifetime;
                sizeOverLifetime.enabled = true;
                sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f,
                    new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.45f, 0.82f), new Keyframe(1f, 1.15f)));

                var colorOverLifetime = particles.colorOverLifetime;
                colorOverLifetime.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(
                    new[]
                    {
                        new GradientColorKey(new Color(1f, 0.74f, 0.48f), 0f),
                        new GradientColorKey(new Color(0.98f, 0.98f, 1f), 0.38f),
                        new GradientColorKey(new Color(0.72f, 0.82f, 0.9f), 1f)
                    },
                    new[]
                    {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(0.78f, 0.12f),
                        new GradientAlphaKey(0.46f, 0.62f),
                        new GradientAlphaKey(0f, 1f)
                    });
                colorOverLifetime.color = gradient;
            }
            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                Shader particleShader = Shader.Find("Sprites/Default");
                if (particleShader == null) particleShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
                if (particleShader != null) renderer.sharedMaterial = CreateSoftParticleMaterial(particleShader, color);
            }
            particles.Play();
            Object.Destroy(steamObject, sustainedDangerSteam ? duration + 0.15f : Mathf.Max(duration, 1.6f));
        }

        private static Material CreateSoftParticleMaterial(Shader shader, Color tint)
        {
            var material = new Material(shader) { color = tint };
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "ChemVR Soft Particle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float radius = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((1f - radius) / 0.18f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            material.mainTexture = texture;
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
            if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.renderQueue = 3000;
            return material;
        }

        private static IEnumerator ShockwaveRoutine(Vector3 position, Color color, float duration, Transform parent)
        {
            LineRenderer primary = CreateShockwaveRing("ReactionShockwave Primary", position, parent);
            LineRenderer secondary = CreateShockwaveRing("ReactionShockwave Secondary", position, parent);
            float elapsed = 0f;
            float safeDuration = Mathf.Max(2.1f, duration);
            while (elapsed < safeDuration && primary != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float primaryAlpha = t < 0.72f ? Mathf.Lerp(0.82f, 0.38f, t / 0.72f) : Mathf.Lerp(0.38f, 0f, (t - 0.72f) / 0.28f);
                DrawShockwaveRing(primary, position, Mathf.Lerp(0.09f, 0.64f, t), color, primaryAlpha, 0.019f);

                // A delayed, lighter ring gives the effect a visible second
                // wave without adding physics, screen shake, or camera motion.
                float delayed = Mathf.Clamp01((t - 0.22f) / 0.78f);
                float secondaryAlpha = t < 0.22f ? 0f : Mathf.Lerp(0.52f, 0f, delayed);
                DrawShockwaveRing(secondary, position + Vector3.up * 0.025f,
                    Mathf.Lerp(0.05f, 0.48f, delayed), color, secondaryAlpha, 0.012f);
                yield return null;
            }
            if (primary != null) Object.Destroy(primary.gameObject);
            if (secondary != null) Object.Destroy(secondary.gameObject);
        }

        private static LineRenderer CreateShockwaveRing(string name, Vector3 position, Transform parent)
        {
            var ring = new GameObject(name);
            ring.transform.position = position;
            if (parent != null) ring.transform.SetParent(parent, true);

            var line = ring.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.loop = true;
            line.alignment = LineAlignment.View;
            line.numCornerVertices = 2;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            Shader shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) line.material = new Material(shader);
            return line;
        }

        private static void DrawShockwaveRing(LineRenderer line, Vector3 center, float radius, Color color, float alpha, float width)
        {
            if (line == null) return;
            const int segments = 42;
            line.positionCount = segments;
            line.widthMultiplier = width;
            Color waveColor = color;
            waveColor.a = Mathf.Clamp01(alpha);
            line.startColor = waveColor;
            line.endColor = waveColor;
            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                line.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
            }
        }

        private GameObject CreateDangerAfterglowRoot(LiquidContainer target)
        {
            var root = new GameObject("DangerReactionAfterglow");
            root.transform.position = target != null ? target.transform.position + Vector3.up * 0.22f : Vector3.zero;
            var light = root.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 1.15f;
            light.intensity = 0f;
            light.color = new Color(1f, 0.25f, 0.08f, 1f);
            light.shadows = LightShadows.None;
            return root;
        }

        private IEnumerator DangerAfterglowRoutine(LiquidContainer target, float duration)
        {
            if (target == null)
            {
                ClearDangerAfterglow(false);
                yield break;
            }

            Light glowLight = _activeDangerAfterglow != null ? _activeDangerAfterglow.GetComponent<Light>() : null;
            Color baseColor = _dangerAfterglowBaseColor;
            Color hotColor = Color.Lerp(baseColor, new Color(1f, 0.20f, 0.06f, baseColor.a), 0.78f);
            float elapsed = 0f;
            float safeDuration = Mathf.Max(2.3f, duration);
            while (elapsed < safeDuration && target != null)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / safeDuration);
                float envelope = t < 0.58f ? 1f : Mathf.SmoothStep(1f, 0f, (t - 0.58f) / 0.42f);
                float flicker = 0.86f + Mathf.Sin(elapsed * 2.2f) * 0.08f;
                target.liquidColor = Color.Lerp(baseColor, hotColor, envelope * flicker);
                target.UpdateVisuals();

                if (glowLight != null)
                {
                    glowLight.intensity = (0.42f + flicker * 1.38f) * envelope;
                    glowLight.range = Mathf.Lerp(1.18f, 0.58f, t);
                }
                yield return null;
            }

            ClearDangerAfterglow(true);
        }

        private void ClearDangerAfterglow(bool restoreLiquidColor)
        {
            if (restoreLiquidColor && _dangerAfterglowTarget != null)
            {
                _dangerAfterglowTarget.liquidColor = _dangerAfterglowBaseColor;
                _dangerAfterglowTarget.UpdateVisuals();
            }
            if (_activeDangerAfterglow != null) Object.Destroy(_activeDangerAfterglow);
            _activeDangerAfterglow = null;
            _dangerAfterglowTarget = null;
        }

        private static IEnumerator FlashTarget(LiquidContainer target, bool acidIntoWater)
        {
            Color reactionColor = target.liquidColor;
            Color demoFlash = acidIntoWater ? new Color(1f, 0.55f, 0.05f, 1f) : Color.red;
            Color flashColor = Color.Lerp(reactionColor, demoFlash, 0.65f);
            target.liquidColor = flashColor;
            target.UpdateVisuals();

            yield return new WaitForSecondsRealtime(0.5f);

            target.liquidColor = reactionColor;
            target.UpdateVisuals();
        }
    }
}
