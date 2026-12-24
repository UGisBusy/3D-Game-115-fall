using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// Combat level announcements: a big text pops up in the upper middle of the screen, holds, and fades out.
    ///   A Wave starts (with the spawn warning)  -> Start Format, e.g. "Wave 3 Start!" (no sound)
    ///   A Wave is cleared                       -> Clear Text + a ding (Clear Sound)
    ///   The last Wave is cleared                -> All Clear Text + the ding
    /// Builds its own overlay canvas, drawn over the HUD (sort order 0) and under the Pause / Fail / Complete screens
    /// (LevelScreens, sort order 10), so it needs nothing in the scene but this component. Clear Sound empty = Resources/WaveClear.
    /// </summary>
    public class WaveAnnouncer : MonoBehaviour
    {
        [SerializeField]
        private string startFormat = "Wave {0} Start!"; // {0} = the Wave number, {1} = the total

        [SerializeField]
        private string clearText = "Wave Clear!";

        [SerializeField]
        private string allClearText = "All Waves Clear!";

        [SerializeField]
        private AudioClip clearSound;

        [SerializeField]
        [Range(0f, 1f)]
        private float clearVolume = 0.7f;

        [Header("Look")]
        [Tooltip("Height of the text on the screen (0 = bottom, 1 = top).")]
        [SerializeField]
        [Range(0f, 1f)]
        private float screenHeight = 0.72f;

        [SerializeField]
        private float fontSize = 96f;

        [SerializeField]
        private Color startColor = new(1f, 0.95f, 0.8f, 1f);

        [SerializeField]
        private Color clearColor = new(1f, 0.83f, 0.3f, 1f);

        [SerializeField]
        private Color outlineColor = new(0.23f, 0.11f, 0.03f, 1f);

        [Tooltip("Seconds fully shown, then seconds to fade out.")]
        [SerializeField]
        private float holdTime = 1.4f;

        [SerializeField]
        private float fadeTime = 0.5f;

        [Tooltip(
            "Canvas sort order: above the HUD's (0), below the Pause / Fail / Complete screens' (LevelScreens, 10)."
        )]
        [SerializeField]
        private int sortingOrder = 5;

        private TextMeshProUGUI label;
        private AudioSource audioSource;
        private float time = -1f; // < 0: nothing showing

        private void Awake()
        {
            if (clearSound == null)
                clearSound = Resources.Load<AudioClip>("WaveClear");
            BuildLabel();
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
            audioSource.spatialBlend = 0f;
        }

        private void OnEnable()
        {
            CombatEvents.WaveStarted += OnWaveStarted;
            CombatEvents.WaveCleared += OnWaveCleared;
        }

        private void OnDisable()
        {
            CombatEvents.WaveStarted -= OnWaveStarted;
            CombatEvents.WaveCleared -= OnWaveCleared;
        }

        private void OnWaveStarted(int index, int total) =>
            Show(string.Format(startFormat, index + 1, total), startColor);

        private void OnWaveCleared(int index, int total)
        {
            Show(index + 1 >= total ? allClearText : clearText, clearColor);
            if (clearSound != null)
                audioSource.PlayOneShot(clearSound, clearVolume);
        }

        private void Show(string text, Color color)
        {
            label.text = text;
            label.color = color;
            label.gameObject.SetActive(true);
            time = 0f;
            Apply();
        }

        private void Update()
        {
            if (time < 0f)
                return;
            time += Time.deltaTime; // freezes with the game while paused
            if (time >= holdTime + fadeTime)
            {
                time = -1f;
                label.gameObject.SetActive(false);
                return;
            }
            Apply();
        }

        private void Apply()
        {
            // pops in big and settles, then fades
            float pop =
                time < 0.18f ? Mathf.Lerp(1.35f, 1f, Mathf.SmoothStep(0f, 1f, time / 0.18f)) : 1f;
            label.rectTransform.localScale = Vector3.one * pop;
            label.alpha = time < holdTime ? 1f : 1f - (time - holdTime) / fadeTime;
        }

        private void BuildLabel()
        {
            var canvasGo = new GameObject("Wave Announcer Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder; // over the HUD, under the Pause / Fail / Complete screens
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var go = new GameObject("Announcement", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, screenHeight);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1600f, 200f);

            label = go.AddComponent<TextMeshProUGUI>();
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.outlineWidth = 0.28f;
            label.outlineColor = outlineColor;
            go.SetActive(false);
        }
    }
}
