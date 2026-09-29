using UnityEngine;

namespace ChemistryLab.Interaction
{
    /// <summary>Faces compact physical labels toward the student camera.</summary>
    public class ReagentLabelBillboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null) return;

            Vector3 direction = transform.position - camera.transform.position;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        }
    }
}
