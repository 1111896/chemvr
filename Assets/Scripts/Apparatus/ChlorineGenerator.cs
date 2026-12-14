using ChemistryLab.AI;
using ChemistryLab.Core;
using ChemistryLab.UI;
using UnityEngine;

namespace ChemistryLab.Apparatus
{
    [RequireComponent(typeof(LiquidContainer))]
    public class ChlorineGenerator : MonoBehaviour
    {
        public ChlorineFumeHood hood;
        public ParticleSystem chlorineParticles;
        public Transform absorptionFlask;
        public Transform tubeEnd;
        public Transform reportPosition;
        public float reactionDuration = 10f;
        public float gasColorIntensity = 0.6f;

        private LiquidContainer _flask;
        private bool _reactionStarted;

        private void Awake()
        {
            _flask = GetComponent<LiquidContainer>();
            _flask.onLiquidChanged += OnFlaskChanged;
        }

        private void OnDestroy()
        {
            if (_flask != null) _flask.onLiquidChanged -= OnFlaskChanged;
        }

        private void OnFlaskChanged(LiquidContainer container)
        {
            if (container.type == LiquidType.None)
            {
                _reactionStarted = false;
                return;
            }
            if (container.type != LiquidType.HydrochloricAcid || container.volume < 10f) return;

            Vector3 position = reportPosition != null ? reportPosition.position : transform.position;
            if (hood == null || !hood.IsOpen)
            {
                ServiceLocator.Get<DangerWarningController>()?.TriggerDangerWarning(
                    DangerLevel.Critical, "通风橱未开启。请停止虚拟操作并检查防护状态。",
                    position, "", "氯气泄漏");
                return;
            }

            if (_reactionStarted) return;
            _reactionStarted = true;
            // The display cue stays beside the generator; it never follows a
            // straight line through the room toward a missing tube or bottle.
            if (chlorineParticles != null)
                chlorineParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            Vector3 port = chlorineParticles != null ? chlorineParticles.transform.position
                : container.liquidRenderer != null ? container.liquidRenderer.bounds.center + Vector3.up * 0.08f
                : transform.position + Vector3.up * 0.14f;
            ReactionVisualDirector.PlayContainedVapor(container, port, reactionDuration, gasColorIntensity);
            ServiceLocator.Get<ExperimentFlowController>()?.CheckAction(
                "pour", LiquidType.HydrochloricAcid, LiquidType.PotassiumPermanganate);
        }

        public void ForceReactionCheck()
        {
            if (_flask != null) OnFlaskChanged(_flask);
        }
    }
}
