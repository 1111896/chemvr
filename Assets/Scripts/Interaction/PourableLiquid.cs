using System.Collections;
using ChemistryLab.Audio;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using ChemistryLab.Core;
using ChemistryLab.AI;

namespace ChemistryLab.Interaction
{
    [RequireComponent(typeof(LiquidContainer))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public class PourableLiquid : MonoBehaviour
    {
        public Transform pourPoint;
        public float pourThreshold = 45f;
        public float maxPourAngle = 90f;
        public float maxPourSpeed = 20f;
        public ParticleSystem pourEffect;

        private LiquidContainer _container;
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable _grabInteractable;
        private bool _isPouring;
        private XRRayInteractor _currentController;
        private LiquidContainer _lastPourTarget;
        private DangerWarningController _dangerController;
        private LiquidContainer _pendingDangerTarget;
        private DangerWarningEvent _pendingDangerEvent;
        private LiquidType _pendingDangerSourceType;
        private float _pendingDangerVolume;
        private Color _pendingDangerColor;
        private bool _dangerBlocked;
        private bool _requiresUprightReset;
        private bool _dangerPourApproved;
        private bool _desktopGrabbed;
        private readonly Collider[] _pourTargetResults = new Collider[24];
        private PourReceiver _lockedReceiver;
        private float _receiverLockTimer;
        private PourReceiver _highlightedReceiver;
        // Keep the authored receiver for the current flow step across a grab
        // release. A measurement step changes an empty receiver from None to
        // the poured liquid type, so a strict type filter would otherwise
        // reject the same vessel on the next partial pour.
        private LiquidContainer _stepTarget;
        private PourReceiver _stepTargetReceiver;
        private string _stepTargetRunId;
        private string _stepTargetExperimentId;
        private int _stepTargetIndex = -1;

        void Start()
        {
            _container = ResolvePrimaryContainer();
            _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (pourEffect != null) pourEffect.Stop();
            _grabInteractable.selectEntered.AddListener(OnGrab);
            _grabInteractable.selectExited.AddListener(OnRelease);

            _dangerController = ServiceLocator.Get<DangerWarningController>();
            if (_dangerController != null)
            {
                _dangerController.OnStudentProceeded += HandleDangerProceeded;
                _dangerController.OnStudentCancelled += HandleDangerCancelled;
            }
        }

        private LiquidContainer ResolvePrimaryContainer()
        {
            LiquidContainer[] candidates = GetComponents<LiquidContainer>();
            LiquidContainer best = null;
            int bestScore = int.MinValue;
            foreach (LiquidContainer candidate in candidates)
            {
                if (candidate == null) continue;
                int score = (candidate.volume > 0.01f ? 4 : 0) +
                            (candidate.type != LiquidType.None ? 2 : 0) +
                            (candidate.liquidRenderer != null ? 1 : 0);
                if (score > bestScore)
                {
                    best = candidate;
                    bestScore = score;
                }
            }
            return best;
        }

        private void OnGrab(SelectEnterEventArgs args)
        {
            _currentController = args.interactorObject.transform.GetComponent<XRRayInteractor>();
            if (_currentController == null && args.interactorObject.transform.parent != null)
                _currentController = args.interactorObject.transform.parent.GetComponent<XRRayInteractor>();
            ServiceLocator.Get<VRHapticsManager>()?.SendGrabHaptic(_currentController);
        }

        private void OnRelease(SelectExitEventArgs args) { _currentController = null; StopPouring(); }

        public void BeginDesktopGrab()
        {
            _desktopGrabbed = true;
            _currentController = null;
        }

        public void EndDesktopGrab()
        {
            _desktopGrabbed = false;
            StopPouring();
        }

        void Update()
        {
            if (_grabInteractable == null) _grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if ((_grabInteractable != null && _grabInteractable.isSelected) || _desktopGrabbed) CheckPouring();
            else StopPouring();
        }

        private void CheckPouring()
        {
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            if (_requiresUprightReset)
            {
                if (tilt <= pourThreshold) _requiresUprightReset = false;
                else
                {
                    StopPouring();
                    return;
                }
            }

            if (tilt > pourThreshold && _container.volume > 0)
            {
                if (_dangerBlocked)
                {
                    StopPouring();
                    return;
                }

                float normalized = Mathf.Clamp01((tilt - pourThreshold) / (maxPourAngle - pourThreshold));
                float speed = normalized * maxPourSpeed;
                StartPouring(speed);
                UpdatePouring(speed);
            }
            else
            {
                StopPouring();
                if (_pendingDangerTarget == null)
                {
                    _dangerBlocked = false;
                    _dangerPourApproved = false;
                }
            }
        }

        private void StartPouring(float speed)
        {
            if (!_isPouring)
            {
                _isPouring = true;
                if (pourEffect != null)
                {
                    var main = pourEffect.main;
                    main.startColor = _container.liquidColor;
                    // 液柱弧线：初速度随倾角（Start Speed），重力下落（Velocity over Lifetime World），
                    // 世界碰撞并忽略液体自身层（避免液柱撞击自身容器闪烁）。
                    main.startSpeed = speed * 0.18f + 0.15f;
                    var vel = pourEffect.velocityOverLifetime;
                    // Disable while replacing all axes so Unity never observes
                    // a partially mixed curve-mode state on reused prefabs.
                    vel.enabled = false;
                    vel.space = ParticleSystemSimulationSpace.World;
                    // Keep all three axis curves in Constant mode. Unity rejects
                    // mixed modes when a reused prefab has randomized X/Z curves.
                    vel.x = new ParticleSystem.MinMaxCurve(0f);
                    vel.y = new ParticleSystem.MinMaxCurve(-3.2f);
                    vel.z = new ParticleSystem.MinMaxCurve(0f);
                    vel.enabled = true;
                    var collision = pourEffect.collision;
                    collision.enabled = true;
                    collision.type = ParticleSystemCollisionType.World;
                    collision.collidesWith = ~(1 << gameObject.layer);
                    pourEffect.Play();
                }
                ServiceLocator.Get<VRHapticsManager>()?.SendPourHaptic(_currentController);
            }
            if (pourEffect != null) { var e = pourEffect.emission; e.rateOverTime = speed * 5f; }
            if (pourEffect != null && pourPoint != null) { pourEffect.transform.position = pourPoint.position; pourEffect.transform.rotation = pourPoint.rotation; }
        }

        private void UpdatePouring(float speed)
        {
            ServiceLocator.Get<AudioManager>()?.SetLoopVolume(Sfx.PourLoop, Mathf.Clamp01(speed / Mathf.Max(0.01f, maxPourSpeed)));
            // 任务 7：倾倒连续触觉（幅度=流速/maxPourSpeed×0.3）
            ServiceLocator.Get<VRHapticsManager>()?.SendPouringHaptic(_currentController, Mathf.Clamp01(speed / Mathf.Max(0.01f, maxPourSpeed)));
            float poured = speed * Time.deltaTime;
            if (pourPoint == null) return;

            LiquidContainer target = FindPourTarget();
            if (target == null)
            {
                // ④ 无接收目标 → 命中 SpillZone（桌面/地面兜底），触发洒落，不再凭空消失
                SpillLiquid(poured);
                return;
            }

            if (_dangerController == null)
            {
                _dangerController = ServiceLocator.Get<DangerWarningController>();
                if (_dangerController != null)
                {
                    _dangerController.OnStudentProceeded += HandleDangerProceeded;
                    _dangerController.OnStudentCancelled += HandleDangerCancelled;
                }
            }
            
            bool dangerousCombination = ChemicalReaction.IsDangerousCombination(target.type, _container.type);
            if (!_dangerPourApproved && dangerousCombination)
            {
                _dangerBlocked = true;
                _pendingDangerTarget = target;
                _pendingDangerSourceType = _container.type;
                _pendingDangerVolume = poured;
                _pendingDangerColor = _container.liquidColor;
                _pendingDangerEvent = null;

                var reaction = ChemicalReaction.GetReactionResult(target.type, _container.type);
                string equation = reaction != null ? reaction.equation : "";
                string message = reaction != null ? reaction.message : "该操作可能发生危险";
                string dangerType = _container.type == LiquidType.Water ? "水倒入浓硫酸" : _container.type.ToString();

                if (_dangerController == null)
                {
                    // Fail closed if the safety UI service is missing. A
                    // dangerous combination must never be mixed merely
                    // because a scene reference was not bound.
                    ServiceLocator.Get<ExperimentMonitor>()?.TriggerDanger(
                        "安全组件未就绪，危险操作已阻止。请联系教师检查场景配置。",
                        target.transform.position,
                        true);
                    _pendingDangerTarget = null;
                    _requiresUprightReset = true;
                }
                else
                {
                    DangerWarningEvent previousEvent = _dangerController.GetCurrentDangerEvent();
                    _dangerController.TriggerDangerWarning(DangerLevel.Critical, message,
                        target.transform.position, equation, dangerType);
                    DangerWarningEvent warningEvent = _dangerController.GetCurrentDangerEvent();
                    if (warningEvent != null && warningEvent != previousEvent &&
                        _dangerController.IsAwaitingConfirmation())
                    {
                        _pendingDangerEvent = warningEvent;
                    }
                    else
                    {
                        // A busy or unavailable warning UI did not accept this
                        // pour. Never attach it to another operation's event.
                        _pendingDangerTarget = null;
                        _requiresUprightReset = true;
                    }
                }
                StopPouring();
                return;
            }

            TransferLiquid(target, poured, speed);
        }

        private LiquidContainer FindPourTarget()
        {
            Vector3 pourPosition = pourPoint != null ? pourPoint.position : transform.position;
            ExperimentFlowController flow = ServiceLocator.Get<ExperimentFlowController>();
            SyncStepTargetState(flow);
            ExperimentStepData activeStep = flow?.GetCurrentStepData();

            // Authored-scene fallback: when runtime visual backfills are frozen,
            // PourReceiver may intentionally have no generated trigger. Resolve
            // the target from its calculated mouth position instead.
            PourReceiver nearestReceiver = null;
            float nearestReceiverDistance = 0.16f;
            foreach (PourReceiver receiver in FindObjectsOfType<PourReceiver>(true))
            {
                if (receiver == null || receiver.Container == null || receiver.Container == _container) continue;
                if (!receiver.gameObject.activeInHierarchy || !receiver.CanReceive(_container.type)) continue;
                if (!IsAllowedStepTarget(receiver.Container, activeStep)) continue;
                float distance = Vector3.Distance(receiver.MouthPosition, pourPosition);
                if (distance < nearestReceiverDistance)
                {
                    nearestReceiverDistance = distance;
                    nearestReceiver = receiver;
                }
            }
            if (nearestReceiver != null)
            {
                _lockedReceiver = nearestReceiver;
                _receiverLockTimer = 0.25f;
                RememberStepTarget(nearestReceiver);
                SetHighlight(nearestReceiver);
                return nearestReceiver.Container;
            }

            // ① pourPoint 位于某 PourReceiver trigger 内 → 锁定（0.25s 迟滞防抖）
            int mouthCount = Physics.OverlapSphereNonAlloc(pourPosition, 0.06f, _pourTargetResults);
            for (int i = 0; i < mouthCount; i++)
            {
                Collider collider = _pourTargetResults[i];
                _pourTargetResults[i] = null;
                if (collider == null || !collider.isTrigger) continue;
                var receiver = collider.GetComponentInParent<PourReceiver>();
                if (receiver == null || receiver.Container == null || receiver.Container == _container) continue;
                if (!receiver.CanReceive(_container.type)) continue;
                if (!IsAllowedStepTarget(receiver.Container, activeStep)) continue;
                _lockedReceiver = receiver;
                _receiverLockTimer = 0.25f;
                RememberStepTarget(receiver);
                SetHighlight(receiver);
                return receiver.Container;
            }

            // 锁定迟滞：短暂离开杯口后 0.25s 内仍保持同一接收端（防抖）
            if (_lockedReceiver != null && _receiverLockTimer > 0f &&
                Vector3.Distance(_lockedReceiver.MouthPosition, pourPosition) < 0.18f)
            {
                SetHighlight(_lockedReceiver);
                return _lockedReceiver.Container;
            }
            _lockedReceiver = null;

            // ② 沿杯口倾倒方向 SphereCast（方向 = 容器 down 与杯嘴朝向合成）
            Vector3 pourDir = Vector3.down;
            if (transform != null)
            {
                Vector3 containerDown = -transform.up;
                Vector3 spoutDir = pourPoint != null ? -pourPoint.forward : Vector3.zero;
                pourDir = (containerDown + spoutDir * 0.4f).normalized;
                if (pourDir.sqrMagnitude < 0.01f) pourDir = Vector3.down;
            }
            if (pourPoint != null && Physics.SphereCast(pourPoint.position, 0.03f, pourDir, out var spoutHit, 1.5f))
            {
                var spoutTarget = spoutHit.collider.GetComponentInParent<LiquidContainer>();
                if (spoutTarget != null && spoutTarget != _container)
                {
                    var receiver = spoutTarget.GetComponent<PourReceiver>();
                    if (receiver != null && (!receiver.CanReceive(_container.type) ||
                        !IsAllowedStepTarget(receiver.Container, activeStep)))
                        receiver = null;
                    SetHighlight(receiver);
                    if (receiver != null)
                    {
                        RememberStepTarget(receiver);
                        return receiver.Container;
                    }
                }
            }

            // ③ 现有 0.85m OverlapSphere 最近容器兜底
            LiquidContainer best = null;
            float bestDistance = 0.85f;
            int hitCount = Physics.OverlapSphereNonAlloc(pourPosition, bestDistance, _pourTargetResults);
            for (int i = 0; i < hitCount; i++)
            {
                Collider collider = _pourTargetResults[i];
                _pourTargetResults[i] = null;
                LiquidContainer candidate = collider != null ? collider.GetComponentInParent<LiquidContainer>() : null;
                if (candidate == null || candidate == _container) continue;
                PourReceiver candidateReceiver = candidate.GetComponent<PourReceiver>();
                if (candidateReceiver != null && !candidateReceiver.CanReceive(_container.type)) continue;
                if (!IsAllowedStepTarget(candidate, activeStep)) continue;

                Vector3 offset = candidate.transform.position - pourPosition;
                if (offset.y > -0.08f) continue;

                float distance = offset.magnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidate;
                }
            }
            if (best != null)
            {
                var receiver = best.GetComponent<PourReceiver>();
                RememberStepTarget(receiver);
                SetHighlight(receiver);
            }
            return best;
        }

        private void SyncStepTargetState(ExperimentFlowController flow)
        {
            string runId = flow != null ? flow.CurrentTelemetryRunId ?? string.Empty : string.Empty;
            string experimentId = flow?.CurrentExperiment?.id ?? string.Empty;
            int stepIndex = flow != null ? flow.CurrentStepIndex : -1;
            if (_stepTargetRunId == runId &&
                _stepTargetExperimentId == experimentId &&
                _stepTargetIndex == stepIndex)
                return;

            _stepTarget = null;
            _stepTargetReceiver = null;
            _stepTargetRunId = runId;
            _stepTargetExperimentId = experimentId;
            _stepTargetIndex = stepIndex;
        }

        private void RememberStepTarget(PourReceiver receiver)
        {
            if (receiver == null || receiver.Container == null) return;
            ExperimentFlowController flow = ServiceLocator.Get<ExperimentFlowController>();
            if (flow == null || !flow.IsExperimentActive) return;

            _stepTarget = receiver.Container;
            _stepTargetReceiver = receiver;
            _stepTargetRunId = flow.CurrentTelemetryRunId ?? string.Empty;
            _stepTargetExperimentId = flow.CurrentExperiment?.id ?? string.Empty;
            _stepTargetIndex = flow.CurrentStepIndex;
        }

        private bool IsAllowedStepTarget(LiquidContainer candidate, ExperimentStepData step)
        {
            if (candidate == null || step == null) return true;
            if (_stepTarget == candidate &&
                _stepTargetRunId == (ServiceLocator.Get<ExperimentFlowController>()?.CurrentTelemetryRunId ?? string.Empty) &&
                _stepTargetExperimentId == (ServiceLocator.Get<ExperimentFlowController>()?.CurrentExperiment?.id ?? string.Empty) &&
                _stepTargetIndex == (ServiceLocator.Get<ExperimentFlowController>()?.CurrentStepIndex ?? -1))
                return true;
            if (!step.requiredLiquidB.HasValue || step.requiredLiquidB.Value == LiquidType.None) return true;
            return candidate.type == step.requiredLiquidB.Value;
        }

        private void SetHighlight(PourReceiver receiver)
        {
            if (_highlightedReceiver == receiver) return;
            if (_highlightedReceiver != null) _highlightedReceiver.SetHighlighted(false);
            _highlightedReceiver = receiver;
            if (receiver != null) receiver.SetHighlighted(true);
        }

        private void ClearHighlight()
        {
            if (_highlightedReceiver != null) _highlightedReceiver.SetHighlighted(false);
            _highlightedReceiver = null;
        }

        /// <summary>
        /// 洒落：无接收目标时液体落到桌面/地面，生成 decal + 上报失误。
        /// </summary>
        private void SpillLiquid(float amount)
        {
            Vector3 fall = pourPoint != null ? pourPoint.position : transform.position;
            float removed = _container.RemoveLiquid(amount);
            if (removed > 0.001f)
            {
                LiquidSpill.Spill(fall, _container.liquidColor, removed, transform);
                ServiceLocator.Get<ExperimentMonitor>()?.RecordOperation("spill", "药品洒落到桌面", -2f, false,
                    LiquidContainer.GetLiquidName(_container.type), volume: removed);
            }
        }

        private void TransferLiquid(LiquidContainer target, float poured, float speed)
        {
            LiquidType pouredType = _container.type;
            LiquidType targetInitialType = target != null ? target.type : LiquidType.None;
            Color pouredColor = _container.liquidColor;
            float removed = _container.RemoveLiquid(poured);
            ReceiveTransferredLiquid(target, pouredType, pouredColor, removed, _dangerPourApproved);

            ExperimentFlowController flow = ServiceLocator.Get<ExperimentFlowController>();
            ExperimentStepData currentStep = flow != null ? flow.GetCurrentStepData() : null;
            bool measuredPourStep = currentStep != null && currentStep.expectedVolumeMl > 0f;
            if (_lastPourTarget != target || measuredPourStep)
            {
                if (_lastPourTarget != target) _lastPourTarget = target;
                var monitor = ServiceLocator.Get<ExperimentMonitor>();
                if (_dangerPourApproved)
                {
                    // The learner already crossed the confirmation boundary.
                    // Record the decision explicitly and suppress a second
                    // backend danger response for the same pour.
                    monitor?.RecordAcknowledgedDangerOperation(pouredType, targetInitialType, target, speed);
                }
                else
                {
                    monitor?.CheckPouringAction(pouredType, targetInitialType, target, speed);
                }
                if (ChemicalReaction.HasReaction(pouredType, targetInitialType))
                    ServiceLocator.Get<VRHapticsManager>()?.SendReactionHaptic();
            }
        }

        private void ReceiveTransferredLiquid(LiquidContainer target, LiquidType pouredType,
            Color pouredColor, float removed, bool dangerApproved)
        {
            // Both normal pours and the confirmed cached frame account for
            // all removed volume as received liquid or an explicit spill.
            var (added, overflow) = MeasurementJudge.SplitTransfer(target.volume, target.maxVolume, removed);
            if (added > 0f) target.AddLiquid(pouredType, added, pouredColor, dangerApproved);
            if (overflow > 0.001f)
            {
                LiquidSpill.Spill(target.transform.position, pouredColor, overflow, transform);
                ServiceLocator.Get<ExperimentMonitor>()?.RecordOperation("spill", "容器溢出，药品洒落", -2f, false,
                    LiquidContainer.GetLiquidName(pouredType), volume: overflow);
            }
        }

        private void HandleDangerProceeded(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent == null || _pendingDangerTarget == null || dangerEvent != _pendingDangerEvent) return;

            LiquidContainer target = _pendingDangerTarget;
            _pendingDangerTarget = null;
            _pendingDangerEvent = null;
            _dangerPourApproved = true;
            _dangerBlocked = false;
            float removed = _container.RemoveLiquid(_pendingDangerVolume);
            ReceiveTransferredLiquid(target, _pendingDangerSourceType, _pendingDangerColor, removed, true);
        }

        private void HandleDangerCancelled(DangerWarningEvent dangerEvent)
        {
            if (dangerEvent != _pendingDangerEvent) return;
            _pendingDangerTarget = null;
            _pendingDangerEvent = null;
            _dangerBlocked = false;
            _dangerPourApproved = false;
            _requiresUprightReset = true;
        }

        private void StopPouring()
        {
            if (_isPouring) { _isPouring = false; if (pourEffect != null) pourEffect.Stop(); }
            _lastPourTarget = null;
            _lockedReceiver = null;
            _receiverLockTimer = 0f;
            ClearHighlight();
        }

        void OnDestroy()
        {
            if (_dangerController != null)
            {
                _dangerController.OnStudentProceeded -= HandleDangerProceeded;
                _dangerController.OnStudentCancelled -= HandleDangerCancelled;
            }
            if (_grabInteractable != null) { _grabInteractable.selectEntered.RemoveListener(OnGrab); _grabInteractable.selectExited.RemoveListener(OnRelease); }
        }
    }
}
