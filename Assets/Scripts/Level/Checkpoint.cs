using PlayerSystem;
using UISystem;
using UnityEngine;

namespace LevelSystem
{
    /// <summary>
    /// Respawn location in the level, shown by a flag. Notices the Player's touch and shows whether it is active:
    ///   Inactive -> the flag's cloth, its fireflies and its minimap icon are inactiveColor
    ///   Active   -> all three turn activeColor (the fireflies already flying too, at once)
    /// The Player respawns at this object's position and rotation.
    /// </summary>
    [RequireComponent(typeof(BoxCollider), typeof(MinimapIcon))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField]
        private Color inactiveColor = new(0.85f, 0.15f, 0.15f); // the flag's cloth, its fireflies and its minimap icon are this color when inactive (red)

        [SerializeField]
        private Color activeColor = Color.green; // the flag's cloth, its fireflies and its minimap icon are this color when active (green)

        [Tooltip("The flag's cloth. Only it changes color, not the pole.")]
        [SerializeField]
        private Renderer cloth;

        [Tooltip(
            "Fireflies around the flag, in the flag's color. Their lights take their color too."
        )]
        [SerializeField]
        private ParticleSystem fireflies;

        private MinimapIcon mapIcon;
        private ParticleSystem.Particle[] flying; // the fireflies already out, recolored when the state changes

        private bool isActive = false;

        private void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true; // the Player walks through it
            mapIcon = GetComponent<MinimapIcon>();

            if (cloth == null || fireflies == null)
            {
                throw new System.NullReferenceException(
                    "Checkpoint is missing its cloth or fireflies"
                );
            }

            flying = new ParticleSystem.Particle[fireflies.main.maxParticles];
            isActive = false;
            ShowState();
        }

        private void OnEnable() => LevelEvents.CheckpointActivated += Activate;

        private void OnDisable() => LevelEvents.CheckpointActivated -= Activate;

        // When the player touches inactive checkpoint.
        private void OnTriggerEnter(Collider other)
        {
            if (isActive || !other.TryGetComponent(out Player _))
                return;

            LevelEvents.RaiseCheckpointActivated(this);
        }

        // Update active state
        private void Activate(Checkpoint cp)
        {
            isActive = cp == this;
            ShowState();
        }

        private void ShowState()
        {
            Color color;

            if (isActive)
            {
                color = activeColor;
            }
            else
            {
                color = inactiveColor;
            }

            cloth.material.color = color;
            mapIcon.Color = color;

            ParticleSystem.MainModule main = fireflies.main;
            main.startColor = color; // the next fireflies
            int count = fireflies.GetParticles(flying);
            
            for (int i = 0; i < count; i++) // the ones already flying
            {
                flying[i].startColor = color;
            }

            fireflies.SetParticles(flying, count);
        }
    }
}
