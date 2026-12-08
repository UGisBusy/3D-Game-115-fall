using ObstacleLevel;
using UnityEngine;

namespace EffectSystem
{
    /// <summary>
    /// The scene's music, at the Music volume of GameSettings.
    /// It ignores AudioListener.volume (the Sound volume), so the Sound and Music sliders don't change each other.
    /// While the game is paused (Pause, Fail and Complete screens) it keeps playing, quieter (Paused Volume).
    /// Obstacle Level exclusive: with a Day Night Cycle. The start clip is the day music, and the music changes with the sky:
    ///   the sky has changed to night -> Night Music
    ///   the sky has changed to day   -> Day Music
    ///   Day Night Cycle turned off   -> Star Music
    /// If no need change music: add the music clip to the AudioSource, leave Day Night Cycle, Night Music and Star Music empty.
    /// The old clip fades out and the new one fades in. Without a Day Night Cycle the one clip just loops.
    /// This will be putted on AudioSource with the music clip and Loop on, Play On Awake off: it starts the music
    /// itself once the Music volume is set (Play On Awake would play it at the AudioSource's own volume for a moment
    /// while the scene loads, even with the music muted).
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

        [Tooltip("Time for transition between music clips.")]
        [SerializeField]
        [Min(0.01f)]
        private float fadeTime = 2f;

        [Tooltip("Music volume while the game is paused (1 = as loud as playing).")]
        [SerializeField]
        [Range(0f, 1f)]
        private float pausedVolume = 0.35f;

        private AudioSource source;
        private AudioClip dayMusic;
        private float fade = 1f; // 0 = silent, 1 = full Music volume
        private bool paused; // the game was frozen (Time.timeScale 0) last frame

        private void Awake()
        {
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = 0f; // silent until Apply sets the Music volume
            source.ignoreListenerVolume = true;
            source.ignoreListenerPause = true; // keeps playing when the level pauses every sound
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

            // only now, at the right volume (a disabled AudioSource stops, so this also restarts it)
            if (!source.isPlaying && source.clip != null)
            {
                source.Play();
            }
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
        }

        // Time.deltaTime, so a clip change waits while the game is paused.
        private void Update()
        {
            bool frozen = Time.timeScale == 0f; // the level froze for its Pause, Fail or Complete screen
            if (frozen != paused) // quieter while paused
            {
                paused = frozen;
                Apply();
            }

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

        // From the cycle alone, so a loaded game gets the right music too: the saved level timer, and the Star
        // revealed again on load turns the cycle off.
        private AudioClip ClipNow()
        {
            if (!dayNightCycle.enabled) // the Star's golden sky
            {
                return starMusic;
            }

            if (dayNightCycle.IsNightSky) // changes with the sky
            {
                return nightMusic;
            }

            return dayMusic;
        }

        private void Apply() // Music volume, ignoring AudioListener.volume (Sound volume)
        {
            float volume = GameSettings.MusicLevel * fade;
            if (paused)
            {
                volume *= pausedVolume;
            }

            source.volume = volume;
        }
    }
}
