using UnityEngine;

namespace TrapSystem
{
    /// <summary>
    /// Spins this object around its own (local) Y axis at a steady speed. Its children turn with it and stay put
    /// relative to it, e.g. a Spinning Blade's Center carries its rods and saws around.
    ///  - With a Rigidbody (put one on the object whose colliders must push the Player properly, e.g. the Center):
    ///    the Rigidbody is made kinematic and interpolated and is turned with MoveRotation in the physics steps,
    ///    so physics knows how fast its colliders move.
    ///  - Without one (e.g. a saw spinning on its own axis under the Center): the Transform turns every frame,
    ///    smooth to look at; its colliders follow at the next physics step.
    /// Negative Speed spins the other way.
    /// </summary>
    public class Spinner : MonoBehaviour
    {
        [Tooltip("Degrees per second around the object's own Y axis. Negative: the other way.")]
        [SerializeField]
        private float speed = 90f;

        private Rigidbody rb;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true; // the Player can't move it, but it pushes the Player
                rb.interpolation = RigidbodyInterpolation.Interpolate; // turns in FixedUpdate, drawn smoothly
            }
        }

        private void FixedUpdate()
        {
            if (rb == null)
                return;

            rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, speed * Time.fixedDeltaTime, 0f));
        }

        private void Update()
        {
            if (rb != null)
                return;

            transform.Rotate(0f, speed * Time.deltaTime, 0f, Space.Self);
        }
    }
}
