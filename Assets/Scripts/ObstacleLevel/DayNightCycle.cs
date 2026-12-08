using UnityEngine;

namespace ObstacleLevel
{
    /// <summary>
    /// Scene effect. Day and night take turns in the obstacle level, one loop after another, from full day:
    ///   Day (Day Length) -> Transition (Transition Length) -> Night (Night Length) -> Transition -> Day ...
    ///   In a transition the sky changes to the other sky, and the sun and ambient light dim / brighten with it,
    ///   so the scene only gets dark with the sky.
    ///   Disabled -> back to day (ObstacleLevelManager does this when the Star appears and the sky turns to sunset)
    /// The level's sky must use the Skybox/Blend Cubemaps shader (DayNightSky material). Its global _Blend is which sky shows,
    /// and its global _SunDirection (this light's) is where the night sky sweeps in from the other side.
    /// Put it on the level's Directional Light (the sun).
    /// The time of day is the level timer: ObstacleLevelManager sets CycleTime from it, so the cycle stops whenever
    /// the timer does (pause, dying, the Fail / Complete screens), and a loaded game (the saved timer) is under the same sky.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class DayNightCycle : MonoBehaviour
    {
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int SunDirectionId = Shader.PropertyToID("_SunDirection");

        [Tooltip("Seconds of full day (level timer).")]
        [SerializeField]
        [Min(0f)]
        private float dayLength = 180f;

        [Tooltip("Seconds of full night.")]
        [SerializeField]
        [Min(0f)]
        private float nightLength = 180f;

        [Tooltip("Seconds the sky takes to change, from day to night and from night to day.")]
        [SerializeField]
        [Min(0.01f)]
        private float transitionLength = 20f;

        [Tooltip(
            "Seconds into a transition when the music and the lanterns switch (to night, and back to day)."
        )]
        [SerializeField]
        [Min(0f)]
        private float nightSwitchTime = 10f;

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
        private bool night = true; // what the lanterns show: on, as saved in their prefab

        // The time of day: the level timer (seconds), set by ObstacleLevelManager. 0 = full day.
        public float CycleTime { get; set; }

        // One loop: day + transition + night + transition.
        private float LoopLength => dayLength + transitionLength + nightLength + transitionLength;

        private float DuskStart => dayLength; // the transition to night starts
        private float DawnStart => dayLength + transitionLength + nightLength; // the transition to day starts

        // This will be true from Night Switch Time into the transition to night, until the same point of the transition
        // back to day. Then the EffectSystem.MusicPlayer follows it, and the lanterns (ObstacleLevelEvents.NightChanged)
        public bool IsNightSky
        {
            get
            {
                float time = LoopTime();
                float switchTime = Mathf.Min(nightSwitchTime, transitionLength);
                return time >= DuskStart + switchTime && time < DawnStart + switchTime;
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
            Show(SkyBlend()); // the sky and the light change together
            SetNight(IsNightSky);
        }

        private void OnDisable()
        {
            Show(0f);
            SetNight(false); // the Star's sky has day light
        }

        private void SetNight(bool isNight) // tells the lanterns when IsNightSky switches
        {
            if (isNight != night)
            {
                night = isNight;
                ObstacleLevelEvents.RaiseNightChanged(night);
            }
        }

        // Seconds into the current loop (0 = the start of a full day).
        private float LoopTime()
        {
            return Mathf.Repeat(CycleTime, LoopLength);
        }

        private float SkyBlend() // 0 = day sky, 1 = night sky, eased over each transition
        {
            float time = LoopTime();

            if (time < DuskStart) // day
            {
                return 0f;
            }

            if (time < DuskStart + transitionLength) // to night
            {
                return Mathf.SmoothStep(0f, 1f, (time - DuskStart) / transitionLength);
            }

            if (time < DawnStart) // night
            {
                return 1f;
            }

            return 1f - Mathf.SmoothStep(0f, 1f, (time - DawnStart) / transitionLength); // to day
        }

        // night: 0 = full day, 1 = full night (the skybox's _Blend and the light).
        private void Show(float night)
        {
            Shader.SetGlobalFloat(BlendId, night);
            sun.color = Color.Lerp(daySunColor, nightSunColor, night);
            sun.intensity = Mathf.Lerp(daySunIntensity, nightSunIntensity, night);
            RenderSettings.ambientIntensity = Mathf.Lerp(dayAmbient, nightAmbient, night);
        }
    }
}
