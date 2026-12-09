using PlayerSystem;
using UnityEngine;

namespace TrapSystem
{
    /// <summary>
    /// A spinning blade's hit: touching it hurts the Player and knocks them away and up.
    /// Put it on the blade itself, the object with the blade's collider (e.g. each Saw of the Spinning Blade):
    /// Unity sends a collision to the object whose collider was touched, so only touching the blade hurts,
    /// not the rods. The spinning is Spinner's job (on the Center, and on the blade for its own spin).
    /// Does not own invincibility: Player.TakeHit ignores hits during invincibility.
    /// </summary>
    public class SpinningBlade : MonoBehaviour
    {
        [Header("Damage")]
        [SerializeField]
        private int damage = 1;

        [Tooltip(
            "Sideways push away from the blade. It fades out, so the Player travels about pushSpeed / 8 meters."
        )]
        [SerializeField]
        private float pushSpeed = 8f;

        [Tooltip(
            "Upward bump, so a hit throws the Player up and the Player can recover in the air instead of sliding off."
        )]
        [SerializeField]
        private float pushUp = 6f;

        [Tooltip("How long the Player loses control after being pushed.")]
        [SerializeField]
        private float pushDuration = 0.3f;

        // Using Stay not Enter because in case the Player still touching it after invincibility ends.
        // Because Enter only runs once, while Stay runs every frame, so the Player can be hit again after invincibility ends.
        private void OnCollisionStay(Collision collision)
        {
            if (collision.collider.TryGetComponent(out Player player))
            {
                Vector3 awayFromBlade = -collision.GetContact(0).normal; // check the contact point normal, not the player's position.
                Vector3 push =
                    Vector3.ProjectOnPlane(awayFromBlade, Vector3.up).normalized * pushSpeed
                    + Vector3.up * pushUp;

                player.TakeHit( // Hit and knockback player.
                    HitInfo.Create(
                        damage,
                        gameObject,
                        knockbackVelocity: push,
                        knockbackDuration: pushDuration
                    )
                );
            }
        }
    }
}
