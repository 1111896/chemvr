using System.Collections.Generic;
using UnityEngine;
using ChemistryLab.Core;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// Grab-able cleaning cloth. Any enabled collider on a generated spill
    /// decal can be touched by the cloth and is cleaned once per spill.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class SpillCleaningCloth : MonoBehaviour
    {
        [Tooltip("When enabled, record the optional positive cleaning operation.")]
        public bool recordOperation = true;
        public float operationScore = 1f;
        public float cleanCooldown = 0.15f;

        private readonly HashSet<LiquidSpill> _cleanedThisContact = new();
        private float _lastCleanTime = float.NegativeInfinity;

        private void OnTriggerEnter(Collider other) => TryClean(other);
        private void OnCollisionEnter(Collision collision) => TryClean(collision.collider);

        private void OnTriggerStay(Collider other)
        {
            // TriggerStay keeps the interaction reliable for a cloth whose
            // thin collider tunnels through a decal during a fast sweep.
            TryClean(other);
        }

        private void TryClean(Collider other)
        {
            if (other == null || Time.time - _lastCleanTime < cleanCooldown) return;

            SpillDecal marker = other.GetComponentInParent<SpillDecal>();
            LiquidSpill spill = marker != null ? marker.Owner : other.GetComponentInParent<LiquidSpill>();
            if (spill == null || !spill.IsActive || !_cleanedThisContact.Add(spill)) return;

            _lastCleanTime = Time.time;
            spill.Clean();
            if (recordOperation)
            {
                ServiceLocator.Get<ExperimentMonitor>()?.RecordOperation(
                    "清理桌面洒落", "使用抹布清理桌面洒落", operationScore, false);
            }
        }

        private void OnDisable() => _cleanedThisContact.Clear();
    }
}
