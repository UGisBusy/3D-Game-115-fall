using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// Scene effect. Day and night take turns in the obstacle level:
    ///   Day -> Night -> the sky blends into the night sky over changeTime, and the sun and ambient light dim with it
    ///   Night -> Day -> the same way back, and so on
    ///   Disabled     -> back to day (ObstacleLevelManager does this when the Star appears and the sky turns to sunset)
    /// The level's sky must use the Skybox/Blend Cubemaps shader (DayNightSky material). Its global _Blend is the time of day.
    /// Put it on the level's Directional Light (the sun). The game paused stops the time of day too.
    /// Save / Load -> CycleTime, so a loaded game still under the same sky.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class DayNightCycle : MonoBehaviour
    {
        private static readonly int BlendId = Shader.PropertyToID("_Blend");

        [Tooltip("Seconds from full day to full night, and the same back.")]
        [SerializeField]
        private float changeTime = 210f;

        [SerializeField]
        private Color nightSunColor = new(0.45f, 0.55f, 0.85f);

        [SerializeField]
        private float nightSunIntensity = 0.25f;

        [Tooltip("How bright the light from the sky is at night (1 = as bright as the day).")]
        [SerializeField]
        [Range(0f, 1f)]
        private float nightAmbient = 0.4f;

        private Light sun;
        private Color daySunColor;
        private float daySunIntensity;
        private float dayAmbient;

        // Seconds since the cycle started at full day.
        public float CycleTime { get; set; }

        public float ChangeTime => changeTime;

        private void Awake()
        {
            sun = GetComponent<Light>();
            daySunColor = sun.color;
            daySunIntensity = sun.intensity;
            dayAmbient = RenderSettings.ambientIntensity;
        }

        private void Update()
        {
            CycleTime += Time.deltaTime;
            Show(Mathf.PingPong(CycleTime / changeTime, 1f)); // 0 -> 1 in changeTime, then back to 0
        }

        private void OnDisable()
        {
            Show(0f);
        }

        // night: 0 = full day, 1 = full night.
        private void Show(float night)
        {
            Shader.SetGlobalFloat(BlendId, night);
            sun.color = Color.Lerp(daySunColor, nightSunColor, night);
            sun.intensity = Mathf.Lerp(daySunIntensity, nightSunIntensity, night);
            RenderSettings.ambientIntensity = Mathf.Lerp(dayAmbient, nightAmbient, night);
        }
    }
}
