using UnityEngine;

namespace ChemistryLab.Interaction
{
    /// <summary>
    /// Marker placed on the physical decal collider so a cleaning cloth can
    /// identify a spill without relying on a project-wide tag registration.
    /// </summary>
    public sealed class SpillDecal : MonoBehaviour
    {
        [SerializeField] private LiquidSpill owner;

        public LiquidSpill Owner
        {
            get
            {
                if (owner == null) owner = GetComponentInParent<LiquidSpill>();
                return owner;
            }
            set => owner = value;
        }
    }
}
