using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// Scene effect. The lantern only shines at night: once the sky is turning to night
    /// (DayNightCycle -> ObstacleLevelEvents.NightChanged) its light turns on and the lamp glows; by day the
    /// light is off and the lamp shows Day Material.
    /// The lamp's material is swapped from day material into night material.
    /// This will be putted on the Lantern prefab's root.
    /// </summary>
    public class Lantern : MonoBehaviour
    {
        [Tooltip("The lantern's point light object.")]
        [SerializeField]
        private GameObject lampLight;

        [SerializeField]
        private Renderer lamp;

        [Tooltip("The lamp's material in the day")]
        [SerializeField]
        private Material dayMaterial; // the same lamp without the glow.

        private Material nightMaterial; // the lamp's own glowing material

        private void Awake()
        {
            if (lampLight == null || lamp == null || dayMaterial == null)
            {
                throw new System.NullReferenceException(
                    "Lantern is missing its light, lamp or day material"
                );
            }

            nightMaterial = lamp.sharedMaterial;
        }

        private void OnEnable()
        {
            ObstacleLevelEvents.NightChanged += OnNightChanged;
        }

        private void OnDisable()
        {
            ObstacleLevelEvents.NightChanged -= OnNightChanged;
        }

        private void OnNightChanged(bool night) // on at night, off by day
        {
            lampLight.SetActive(night);

            if (night)
            {
                lamp.sharedMaterial = nightMaterial;
            }
            else
            {
                lamp.sharedMaterial = dayMaterial;
            }
        }
    }
}
