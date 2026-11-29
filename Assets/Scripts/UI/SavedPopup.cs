using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// "Saved!" feedback for a Save button: every click spawns a semi-transparent label just below the menu window
    /// (the sibling named "Window"), which pops in, drifts up and fades out on its own. Spamming the button
    /// stacks several of them. Runs on unscaled time, so it plays over the paused game. Put it on the Save button.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class SavedPopup : MonoBehaviour
    {
        [SerializeField]
        private string message = "Saved!";

        [Tooltip("Gap between the window's bottom edge and where the label starts (canvas units).")]
        [SerializeField]
        private float gapBelowWindow = 80f;

        [Tooltip(
            "Random sideways shift per label, so spammed ones don't sit exactly on top of each other."
        )]
        [SerializeField]
        private float jitter = 24f;

        [Tooltip("How far it drifts up while fading.")]
        [SerializeField]
        private float rise = 40f;

        [Tooltip("Seconds fully visible before the fade starts, and seconds the fade takes.")]
        [SerializeField]
        private float holdTime = 0.5f;

        [SerializeField]
        private float fadeTime = 0.7f;

        [SerializeField]
        private float fontSize = 38f;

        [Tooltip("Text color; its alpha is how see-through the label is at most.")]
        [SerializeField]
        private Color color = new(1f, 0.95f, 0.78f, 0.65f);

        [SerializeField]
        private Color outlineColor = new(0.23f, 0.11f, 0.03f, 1f);

        private class Popup
        {
            public TextMeshProUGUI label;
            public Vector2 start;
            public float time;
        }

        private readonly List<Popup> popups = new();

        private void Awake() => GetComponent<Button>().onClick.AddListener(Show);

        private void OnDisable() => ClearAll(); // a menu closed mid-popup starts clean next time

        public void Show()
        {
            var popup = new Popup { label = CreateLabel(), time = 0f };
            popup.start = StartPosition() + Vector2.right * Random.Range(-jitter, jitter);
            popups.Add(popup);
            Apply(popup);
        }

        private void Update()
        {
            for (int i = popups.Count - 1; i >= 0; i--)
            {
                Popup p = popups[i];
                p.time += Time.unscaledDeltaTime; // the menus show while the game is paused
                if (p.time >= holdTime + fadeTime || p.label == null)
                {
                    if (p.label != null)
                        Destroy(p.label.gameObject);
                    popups.RemoveAt(i);
                    continue;
                }
                Apply(p);
            }
        }

        private void Apply(Popup p)
        {
            float t = Mathf.Clamp01(p.time / (holdTime + fadeTime));
            // pops in slightly big, settles, drifts up with an ease out
            float pop = p.time < 0.12f ? Mathf.Lerp(1.25f, 1f, p.time / 0.12f) : 1f;
            p.label.rectTransform.localScale = Vector3.one * pop;
            p.label.rectTransform.anchoredPosition =
                p.start + Vector2.up * (rise * (1f - (1f - t) * (1f - t)));
            float fade = p.time < holdTime ? 1f : 1f - (p.time - holdTime) / fadeTime;
            p.label.alpha = color.a * Mathf.Clamp01(fade);
        }

        // just below the menu window; without one, below this button
        private Vector2 StartPosition()
        {
            var window =
                transform.parent != null ? transform.parent.Find("Window") as RectTransform : null;
            if (window != null)
                return window.anchoredPosition
                    + Vector2.down * (window.rect.height * 0.5f + gapBelowWindow);
            var button = (RectTransform)transform;
            return button.anchoredPosition
                + Vector2.down * (button.rect.height * 0.5f + gapBelowWindow);
        }

        private TextMeshProUGUI CreateLabel()
        {
            var go = new GameObject("Saved Popup", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform.parent, false);
            go.transform.SetAsLastSibling(); // drawn on top
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(260f, 60f);

            var label = go.AddComponent<TextMeshProUGUI>();
            label.text = message;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = color;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            // dark outline so it reads on the dimmed game (its own material copy)
            label.outlineWidth = 0.25f;
            label.outlineColor = outlineColor;
            return label;
        }

        private void ClearAll()
        {
            foreach (Popup p in popups)
                if (p.label != null)
                    Destroy(p.label.gameObject);
            popups.Clear();
        }
    }
}
