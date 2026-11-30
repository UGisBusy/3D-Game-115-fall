using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace EffectSystem
{
    /// <summary>
    /// A particle effect and a sound that play together, set in the Inspector.
    ///   Play(position) -> the particles appear there and remove themselves when done,
    ///                     and one of the sounds plays (a random one, so repeats don't sound the same)
    ///   Stop()         -> the sounds this Effect is still playing stop (the particles finish on their own)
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
            "Keeps playing while the game is frozen behind the Pause, Fail or Complete screen (Time.timeScale 0, AudioListener paused)."
        )]
        [SerializeField]
        private bool playWhilePaused;

        [Tooltip(
            "Plays the sound where the effect happens (3D), so far away ones are quieter. "
                + "Off: 2D, always at full volume wherever the camera is."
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

        // Sounds started by this Effect that may still be playing, so Stop() can end them.
        [NonSerialized]
        private List<AudioSource> playing;

        // volumeScale: multiplies Volume, e.g. a master volume of whoever plays it.
        public void Play(Vector3 position, float volumeScale = 1f)
        {
            Play(position, Quaternion.identity, volumeScale);
        }

        // rotation: for particles that have a direction, like dust kicked along a push.
        public void Play(Vector3 position, Quaternion rotation, float volumeScale = 1f)
        {
            if (particles != null)
            {
                GameObject instance = Object.Instantiate(particles, position, rotation);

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

            // Each Play gets its own source, so the same Effect played by many things at once
            // (e.g. several enemies dying together) doesn't cut itself off.
            var go = new GameObject("Sound " + sound.name);
            go.transform.position = position;
            AudioSource source = go.AddComponent<AudioSource>();
            source.clip = sound;
            source.playOnAwake = false;
            source.volume = volume * Mathf.Max(0f, volumeScale);
            source.ignoreListenerPause = playWhilePaused;

            if (atPosition)
            {
                // Heard from where it happens; quieter the further it is from the camera (the listener).
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = fullVolumeDistance;
                source.maxDistance = Mathf.Max(maxDistance, fullVolumeDistance);
                source.dopplerLevel = 0f;
            }
            else
            {
                source.spatialBlend = 0f; // 2D, so it is always heard at full volume wherever the camera is
            }

            source.Play();
            Object.Destroy(go, sound.length); // scaled time: removed once the game runs again, or with the scene

            playing ??= new List<AudioSource>();
            playing.RemoveAll(s => s == null); // already finished and destroyed
            playing.Add(source);
        }

        public void Stop()
        {
            if (playing == null)
                return;
            foreach (AudioSource source in playing)
            {
                if (source != null)
                    Object.Destroy(source.gameObject);
            }
            playing.Clear();
        }
    }
}
