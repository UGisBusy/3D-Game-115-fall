using ObstacleLevel;
using UnityEngine;

namespace EffectSystem
{
    /// <summary>
    /// The scene's music, at the Music volume of GameSettings.
    /// It ignores AudioListener.volume (the Sound volume), so the Sound and Music sliders don't change each other.
    /// It waits while the game is paused (AudioListener.pause).
    /// Obstacle Level exclusive: with a Day Night Cycle. The start clip is the day music, and the music will change in the day/night:
    ///   Change Delay after full day   -> Night Music (the sky is getting dark)
    ///   Change Delay after full night -> Day Music (the sky is getting bright)
    ///   Day Night Cycle turned off    -> Star Music, for good (the Star's golden sky)
    /// If no need change music: add the music clip to the AudioSource, leave Day Night Cycle, Night Music and Star Music empty.
    /// The old clip fades out and the new one fades in. Without a Day Night Cycle the one clip just loops.
    /// This will be putted on AudioSource with the music clip, Loop and Play On Awake on.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class MusicPlayer : MonoBehaviour
    {
        [Header("Day and Night Music")]
        [SerializeField]
        private DayNightCycle dayNightCycle;

        [SerializeField]
        private AudioClip nightMusic;

        [Tooltip("Golden Sky music that plays when the star is revealed.")]
        [SerializeField]
        private AudioClip starMusic;

        [Tooltip("Seconds after full day / full night that the music changes.")]
        [SerializeField]
        [Min(0f)]
        private float changeDelay = 180f;

        [Tooltip("Time for transition between music clips.")]
        [SerializeField]
        [Min(0.01f)]
        private float fadeTime = 2f;

        private AudioSource source;
        private AudioClip dayMusic;
        private float fade = 1f; // 0 = silent, 1 = full Music volume

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.ignoreListenerVolume = true;
            dayMusic = source.clip;

            if (dayNightCycle != null && (nightMusic == null || starMusic == null))
            {
                throw new System.NullReferenceException(
                    "Music Player only has one background music."
                );
            }
        }

        private void OnEnable()
        {
            GameSettings.Changed += Apply;
            Apply();
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        // Time.deltaTime, so a fade waits while the game is paused, like the music.
        private void Update()
        {
            if (dayNightCycle == null)
            {
                return; // no day/night cycle
            }

            AudioClip clip = ClipNow();

            if (clip != source.clip) // change clip
            {
                fade = Mathf.MoveTowards(fade, 0f, Time.deltaTime / fadeTime);
                if (fade == 0f)
                {
                    source.clip = clip;
                    source.Play();
                }
            }
            else if (fade < 1f)
            {
                fade = Mathf.MoveTowards(fade, 1f, Time.deltaTime / fadeTime);
            }
            else
            {
                return; // nothing changes
            }

            Apply();
        }

        // From the cycle alone, so a loaded game gets the right music too: the saved CycleTime, and the Star
        // revealed again on load turns the cycle off.
        private AudioClip ClipNow()
        {
            if (!dayNightCycle.enabled) // the Star's golden sky
            {
                return starMusic;
            }

            // Time since the last change to Night Music: the first ChangeTime of each day + night is night.
            // Before the first change it is negative, which Repeat turns into the day half.
            float time = Mathf.Repeat(
                dayNightCycle.CycleTime - changeDelay,
                2f * dayNightCycle.ChangeTime
            );
            if (time < dayNightCycle.ChangeTime) // after the sky got dark
            {
                return nightMusic;
            }
            return dayMusic;
        }

        private void Apply() // Music volume, ignoring AudioListener.volume (Sound volume)
        {
            source.volume = GameSettings.MusicLevel * fade;
        }
    }
}
