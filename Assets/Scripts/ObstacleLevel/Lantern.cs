using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// Scene effect. The lantern only shines at night: once the sky is turning to night
    /// (DayNightCycle -> ObstacleLevelEvents.NightChanged) its light and the lamp's glow fade in over Fade Time;
    /// by day they fade out the same way (turning off is the same fade, backwards).
    /// The lamp keeps its own glowing material; only its emission is faded (a MaterialPropertyBlock), down to none by day.
    /// Switches in the level's first second are instant (the sky being set up, also on Load), so a level starting by day
    /// doesn't show the lanterns going out.
    /// This will be putted on the Lantern prefab's root.
    /// </summary>
    public class Lantern : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("The lantern's point light object.")]
        [SerializeField]
        private GameObject lampLight;

        [Tooltip("The lamp, with its glowing (emissive) material.")]
        [SerializeField]
        private Renderer lamp;

        [Tooltip("Seconds the lantern takes to light up fully at night, and to go out by day.")]
        [SerializeField]
        [Min(0f)]
        private float fadeTime = 5f;

        private Light lightSource;
        private float fullIntensity; // as set on the light
        private Color fullEmission; // as set on the lamp's material
        private MaterialPropertyBlock block;

        private float glow = 1f; // 0 = off, 1 = full: on, as saved in the prefab
        private float target = 1f;
        private const float InstantTime = 1f; // seconds after the level loads when switches are instant

        private void Awake()
        {
            if (lampLight == null || lamp == null)
            {
                throw new System.NullReferenceException("Lantern is missing its light or lamp");
            }

            lightSource = lampLight.GetComponent<Light>();
            fullIntensity = lightSource != null ? lightSource.intensity : 0f;
            fullEmission = lamp.sharedMaterial.GetColor(EmissionColorId);
            block = new MaterialPropertyBlock();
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
            target = night ? 1f : 0f;
            if (Time.timeSinceLevelLoad < InstantTime || fadeTime <= 0f)
            {
                glow = target;
                Show();
            }
        }

        // Time.deltaTime, so a fade waits while the game is paused.
        private void Update()
        {
            if (glow == target)
            {
                return;
            }

            glow = Mathf.MoveTowards(glow, target, Time.deltaTime / fadeTime);
            Show();
        }

        private void Show()
        {
            float amount = Mathf.SmoothStep(0f, 1f, glow);

            lampLight.SetActive(amount > 0f);
            if (lightSource != null)
            {
                lightSource.intensity = fullIntensity * amount;
            }

            lamp.GetPropertyBlock(block);
            block.SetColor(EmissionColorId, fullEmission * amount);
            lamp.SetPropertyBlock(block);
        }
    }
}
