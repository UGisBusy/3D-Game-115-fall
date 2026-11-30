using PlayerSystem;
using UnityEngine;

namespace EffectSystem
{
    /// <summary>
    /// Plays effects for the shared level events, so the Player and Collectible code stay as they are.
    ///   Player is hurt / dies / spawns / dashes -> an effect on the Player
    ///   A Collectible is picked up     -> its type's effect where it was
    ///   A Checkpoint is activated      -> an effect on the Checkpoint
    /// </summary>
    public class LevelEffects : MonoBehaviour
    {
        [SerializeField]
        private Player player;

        [Tooltip("Scales the volume of every effect below.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float masterVolume = 1f;

        [Header("Player")]
        [SerializeField]
        private Effect hurt;

        [SerializeField]
        private Effect died;

        [SerializeField]
        private Effect spawned;

        [SerializeField]
        private Effect dashed;

        [Header("Collectibles")]
        [SerializeField]
        private Effect heart;

        [SerializeField]
        private Effect crystal;

        [SerializeField]
        private Effect star;

        [Tooltip("Arrow / Fireball Charge pickup (Combat level).")]
        [SerializeField]
        private Effect arrow;

        [Header("Level")]
        [SerializeField]
        private Effect checkpoint;

        private void OnEnable()
        {
            PlayerEvents.Hurt += OnHurt;
            PlayerEvents.Died += OnDied;
            PlayerEvents.Spawned += OnSpawned;
            PlayerEvents.DashStarted += OnDashStarted;
            LevelEvents.Collected += OnCollected;
            LevelEvents.CheckpointActivated += OnCheckpointActivated;
        }

        private void OnDisable()
        {
            PlayerEvents.Hurt -= OnHurt;
            PlayerEvents.Died -= OnDied;
            PlayerEvents.Spawned -= OnSpawned;
            PlayerEvents.DashStarted -= OnDashStarted;
            LevelEvents.Collected -= OnCollected;
            LevelEvents.CheckpointActivated -= OnCheckpointActivated;
        }

        private void OnHurt(HitInfo hit)
        {
            hurt.Play(PlayerCenter(), masterVolume);
        }

        private void OnDied()
        {
            died.Play(PlayerCenter(), masterVolume);
        }

        private void OnSpawned()
        {
            spawned.Play(PlayerCenter(), masterVolume);
        }

        // The wind streaks blow backward, past the Player.
        private void OnDashStarted(Vector3 direction)
        {
            dashed.Play(PlayerCenter(), Quaternion.LookRotation(-direction), masterVolume);
        }

        private void OnCollected(Collectible collectible)
        {
            Vector3 position = collectible.transform.position;
            switch (collectible.Type)
            {
                case CollectibleType.Heart:
                    heart.Play(position, masterVolume);
                    break;
                case CollectibleType.Crystal:
                    crystal.Play(position, masterVolume);
                    break;
                case CollectibleType.Star:
                    star.Play(position, masterVolume);
                    break;
                case CollectibleType.Arrow:
                    arrow.Play(position, masterVolume);
                    break;
            }
        }

        private void OnCheckpointActivated(LevelSystem.Checkpoint activated)
        {
            checkpoint.Play(activated.transform.position, masterVolume);
        }

        // The middle of the Player's body, wherever its pivot is.
        private Vector3 PlayerCenter()
        {
            return player.GetComponent<Collider>().bounds.center;
        }
    }
}
