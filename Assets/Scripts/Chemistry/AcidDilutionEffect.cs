using UnityEngine;

namespace ChemistryLab.Chemistry
{
    // Keep the component and field references in older authored scenes.
    // ChemicalReaction owns the temperature; ReactionVisualDirector owns the cue.
    [RequireComponent(typeof(LiquidContainer))]
    public class AcidDilutionEffect : MonoBehaviour
    {
        public ParticleSystem steamParticles;
        public float heatIntensity = 1.5f;

        private void Awake()
        {
            if (steamParticles != null)
                steamParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }
}
