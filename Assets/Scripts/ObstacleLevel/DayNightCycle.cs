using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// Scene effect. Day and night take turns in the obstacle level:
    ///   Day -> Night -> the sun and ambient light dim over changeTime
    ///   Night -> Day -> the same way back, and so on
    ///   Sky          -> stays the day or the night sky, and changes Sky Change Delay after full day / full night,
    ///                   over Sky Fade Time, so the change is short.
    ///   Disabled     -> back to day (ObstacleLevelManager does this when the Star appears and the sky turns to sunset)
    /// The level's sky must use the Skybox/Blend Cubemaps shader (DayNightSky material). Its global _Blend is which sky shows,
    /// and its global _SunDirection (this light's) is where the night sky sweeps in from the other side.
    /// Put it on the level's Directional Light (the sun). The game paused stops the time of day too.
    /// Save / Load -> CycleTime, so a loaded game still under the same sky.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class DayNightCycle : MonoBehaviour
    {
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");

        [Tooltip("Seconds from full day to full night, and the same back.")]
        [SerializeField]
        private float changeTime = 210f;

        [Tooltip(
            "Seconds after full day / full night that the sky starts changing to the other sky."
        )]
        [SerializeField]
        [Min(0f)]
        private float skyChangeDelay = 180f;

        [Tooltip("Seconds the sky takes to change.")]
        [SerializeField]
        [Min(0.01f)]
        private float skyFadeTime = 20f;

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

        // This will be true once the sky has fully changed to night, until it has fully changed back to day
        // Then the EffectSystem.MusicPlayer follows it
        public bool IsNightSky
        {
            get
            {
                float time = SkyTime();
                return time >= skyFadeTime && time < changeTime + skyFadeTime;
            }
        }

        private void Awake()
        {
            sun = GetComponent<Light>();
            daySunColor = sun.color;
            daySunIntensity = sun.intensity;
            dayAmbient = RenderSettings.ambientIntensity;
            Shader.SetGlobalVector(SunDirectionId, -transform.forward); // the night sky sweeps in from the other side
        }

        private void Update()
        {
            CycleTime += Time.deltaTime;
            Show(Mathf.PingPong(CycleTime / changeTime, 1f), SkyBlend()); // light: 0 -> 1 in changeTime, then back to 0
        }

        private void OnDisable()
        {
            Show(0f, 0f);
        }

        // Seconds since the sky last started changing to night: the first changeTime of each day + night is the
        // night sky. Before the first change it is negative, which Repeat turns into the day half.
        private float SkyTime()
        {
            return Mathf.Repeat(CycleTime - skyChangeDelay, 2f * changeTime);
        }

        private float SkyBlend() // 0 = day sky, 1 = night sky, eased over Sky Fade Time
        {
            float time = SkyTime();

            if (time < changeTime) // changing to / staying the night sky
            {
                return Mathf.SmoothStep(0f, 1f, time / skyFadeTime);
            }

            return 1f - Mathf.SmoothStep(0f, 1f, (time - changeTime) / skyFadeTime);
        }

        // night: 0 = full day, 1 = full night light. sky: the skybox's _Blend.
        private void Show(float night, float sky)
        {
            Shader.SetGlobalFloat(BlendId, sky);
            sun.color = Color.Lerp(daySunColor, nightSunColor, night);
            sun.intensity = Mathf.Lerp(daySunIntensity, nightSunIntensity, night);
            RenderSettings.ambientIntensity = Mathf.Lerp(dayAmbient, nightAmbient, night);
        }
    }
}
