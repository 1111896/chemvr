using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

namespace ChemistryLab.Interaction
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable))]
    public class PhysicsStabilizer : MonoBehaviour
    {
        [Header("Stabilization Settings")]
        public float stabilizationDelay = 1.5f;
        public float velocityThreshold = 0.05f;
        public float angularVelocityThreshold = 0.05f;

        private Rigidbody rb;
        private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable grabInteractable;
        private Coroutine stabilizeCoroutine;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            grabInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();

            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            EnsureConvexMeshColliders();
            rb.isKinematic = true;
            rb.useGravity = false;

            grabInteractable.selectEntered.AddListener(OnGrabbed);
            grabInteractable.selectExited.AddListener(OnReleased);
        }

        private void OnGrabbed(SelectEnterEventArgs args)
        {
            EnsureConvexMeshColliders();
            if (stabilizeCoroutine != null)
            {
                StopCoroutine(stabilizeCoroutine);
                stabilizeCoroutine = null;
            }
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        private void OnReleased(SelectExitEventArgs args)
        {
            EnsureConvexMeshColliders();
            rb.isKinematic = false;
            rb.useGravity = true;
            stabilizeCoroutine = StartCoroutine(StabilizeAfterRest());
        }

        public void BeginDesktopGrab()
        {
            EnsureConvexMeshColliders();
            if (stabilizeCoroutine != null)
            {
                StopCoroutine(stabilizeCoroutine);
                stabilizeCoroutine = null;
            }

            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            rb.isKinematic = true;
            rb.useGravity = false;
        }

        public void EndDesktopGrab()
        {
            EnsureConvexMeshColliders();
            rb.isKinematic = false;
            rb.useGravity = true;
            stabilizeCoroutine = StartCoroutine(StabilizeAfterRest());
        }

        private void EnsureConvexMeshColliders()
        {
            MeshCollider[] meshColliders = GetComponentsInChildren<MeshCollider>(true);
            for (int i = 0; i < meshColliders.Length; i++)
            {
                MeshCollider meshCollider = meshColliders[i];
                if (meshCollider == null || meshCollider.sharedMesh == null) continue;

                // Imported lab meshes are often concave or too detailed for a
                // dynamic rigidbody. Use a stable box collider instead of relying
                // on an invalid convex mesh collider.
                meshCollider.enabled = false;
                Collider[] existing = meshCollider.GetComponents<Collider>();
                bool hasEnabledCollider = false;
                for (int j = 0; j < existing.Length; j++)
                {
                    if (existing[j] != null && existing[j] != meshCollider && existing[j].enabled)
                    {
                        hasEnabledCollider = true;
                        break;
                    }
                }

                if (!hasEnabledCollider)
                {
                    Bounds bounds = meshCollider.sharedMesh.bounds;
                    BoxCollider box = meshCollider.gameObject.AddComponent<BoxCollider>();
                    box.center = bounds.center;
                    box.size = Vector3.Max(bounds.size, new Vector3(0.01f, 0.01f, 0.01f));
                }
            }
        }

        private IEnumerator StabilizeAfterRest()
        {
            yield return new WaitForSeconds(stabilizationDelay);

            float waitTime = 0f;
            while (waitTime < 3f)
            {
                if (rb.velocity.magnitude < velocityThreshold &&
                    rb.angularVelocity.magnitude < angularVelocityThreshold)
                {
                    break;
                }
                waitTime += Time.deltaTime;
                yield return null;
            }

            if (!rb.isKinematic)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
        }

        void OnDestroy()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.RemoveListener(OnGrabbed);
                grabInteractable.selectExited.RemoveListener(OnReleased);
            }
            if (stabilizeCoroutine != null)
            {
                StopCoroutine(stabilizeCoroutine);
            }
        }
    }
}
