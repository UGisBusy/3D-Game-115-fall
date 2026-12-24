using PlayerSystem;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// Low HP warning: a red vignette around the screen's edges that beats like a heart
    /// (two quick pulses per beat) while the Player is at Low Hp (1) or less, but not dead.
    /// It fades in when the Player drops to Low Hp, and fades out on death or when HP goes back up (respawn).
    /// Runs on scaled time, so it freezes while the game is paused.
    /// The Image (a full-screen stretched vignette sprite) is turned off while nothing shows.
    /// Updated from PlayerEvents.HpChanged.
    /// </summary>
    [RequireComponent(typeof(Image))]
    public class LowHpVignette : MonoBehaviour
    {
        [Tooltip("The vignette shows while HP is at this or lower (and above 0).")]
        [SerializeField]
        [Min(1)]
        private int lowHp = 1;

        [Tooltip("The vignette's color; its alpha is set by the beat.")]
        [SerializeField]
        private Color color = new(0.85f, 0.04f, 0.06f);

        [Tooltip("Alpha between beats.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float restAlpha = 0.35f;

        [Tooltip("Alpha at the top of a beat.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float beatAlpha = 0.85f;

        [SerializeField]
        [Min(1f)]
        private float beatsPerMinute = 75f;

        [Tooltip("Seconds to fade fully in or out.")]
        [SerializeField]
        [Min(0.01f)]
        private float fadeTime = 0.4f;

        private Image image;
        private bool isLow;
        private float weight; // 0 = hidden, 1 = fully shown
        private float beatTime;

        private void Awake()
        {
            image = GetComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
        }

        private void OnEnable()
        {
            PlayerEvents.HpChanged += OnHpChanged;
        }

        private void OnDisable()
        {
            PlayerEvents.HpChanged -= OnHpChanged;
        }

        private void OnHpChanged(int hp, int maxHp)
        {
            bool low = hp > 0 && hp <= lowHp;
            if (low && !isLow)
                beatTime = 0f; // start on a beat
            isLow = low;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            weight = Mathf.MoveTowards(weight, isLow ? 1f : 0f, dt / fadeTime);

            if (weight <= 0f)
            {
                image.enabled = false;
                return;
            }

            beatTime += dt;
            float phase = beatTime * beatsPerMinute / 60f % 1f;

            Color c = color;
            c.a = Mathf.Lerp(restAlpha, beatAlpha, Heartbeat(phase)) * weight;
            image.color = c;
            image.enabled = true;
        }

        // 0..1 over one beat: a strong pulse, then a weaker one right after ("lub-dub").
        private static float Heartbeat(float phase) =>
            Mathf.Max(Pulse(phase, 0.06f), 0.6f * Pulse(phase, 0.26f));

        private static float Pulse(float phase, float center)
        {
            float x = (phase - center) / 0.07f;
            return Mathf.Exp(-x * x);
        }
    }
}
