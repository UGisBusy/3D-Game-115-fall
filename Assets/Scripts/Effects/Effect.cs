using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace EffectSystem
{
    /// <summary>
    /// A particle effect and a sound that play together, set in the Inspector.
    ///   Play(position) -> the particles appear there and remove themselves when done,
    ///                     and one of the sounds plays (a random one, so repeats don't sound the same)
    /// Either part can be left empty.
    /// </summary>
    [Serializable]
    public class Effect
    {
        [SerializeField]
        private GameObject particles;

        [Tooltip("One of them is picked at random each time.")]
        [SerializeField]
        private AudioClip[] sounds;

        [SerializeField]
        [Range(0f, 1f)]
        private float volume = 0.8f;

        [Tooltip(
            "Keeps playing while the game is frozen (Time.timeScale 0, AudioListener paused), "
        )]
        [SerializeField]
        private bool playWhilePaused;

        [Tooltip(
            "Plays the sound where the effect happens (3D), so far away ones are quieter. "
                + "Off: played at the camera, always at full volume."
        )]
        [SerializeField]
        private bool atPosition;

        [Tooltip("At Position: full volume up to this far from the camera (meters).")]
        [SerializeField]
        [Min(0.1f)]
        private float fullVolumeDistance = 5f;

        [Tooltip("At Position: no quieter beyond this distance (meters).")]
        [SerializeField]
        [Min(0.1f)]
        private float maxDistance = 40f;

        // volumeScale: multiplies Volume, e.g. a master volume of whoever plays it.
        public void Play(Vector3 position, float volumeScale = 1f)
        {
            float volume = this.volume * Mathf.Max(0f, volumeScale);
            if (particles != null)
            {
                GameObject instance = Object.Instantiate(particles, position, Quaternion.identity);
                if (playWhilePaused)
                {
                    foreach (
                        ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>(
                            true
                        )
                    )
                    {
                        ParticleSystem.MainModule main = system.main;
                        main.useUnscaledTime = true;
                    }
                }
            }

            if (sounds == null || sounds.Length == 0)
                return;
            AudioClip sound = sounds[Random.Range(0, sounds.Length)];
            if (sound == null)
                return;

            if (atPosition)
            {
                // Heard from where it happens; quieter the further it is from the camera (the listener).
                AudioSource source = PlayOneShot(sound, position, volume, playWhilePaused);
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = fullVolumeDistance;
                source.maxDistance = Mathf.Max(maxDistance, fullVolumeDistance);
                source.dopplerLevel = 0f;
            }
            // Played at the camera (where the listener is), so it is always heard at full volume.
            else if (Camera.main != null)
            {
                Vector3 at = Camera.main.transform.position;
                if (playWhilePaused)
                    PlayOneShot(sound, at, volume, true);
                else
                    AudioSource.PlayClipAtPoint(sound, at, volume);
            }
        }

        // Like AudioSource.PlayClipAtPoint; ignorePause keeps it playing while AudioListener.pause is on.
        private static AudioSource PlayOneShot(
            AudioClip clip,
            Vector3 position,
            float volume,
            bool ignorePause
        )
        {
            var go = new GameObject(
                ignorePause ? "One shot audio (plays while paused)" : "One shot audio"
            );
            go.transform.position = position;
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.volume = volume;
            source.spatialBlend = 1f; // 3D, same as PlayClipAtPoint
            source.ignoreListenerPause = ignorePause;
            source.Play();
            Object.Destroy(go, clip.length); // scaled time: removed once the game runs again, or with the scene
            return source;
        }
    }
}
