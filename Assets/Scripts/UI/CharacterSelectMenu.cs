using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// The Character Select page, between Level Select and the level: one card per character, each showing its
    /// 3D model (a preview camera's texture).
    /// The selected card grows and moves up a little, gets a pulsing Frame, and its character plays the idle;
    /// the other cards and their characters are darker, and they stand like in the game.
    /// The models use the CharacterPreview Animator Controller: its Selected bool switches standing / idle.
    /// Confirm starts the level with the selected character (MenuEvents.CharacterConfirmed, kept by SequenceManager
    /// while the game runs, not saved). Back (ESC) goes back to Level Select.
    /// Opens on the last confirmed character. The Preview Stage (the camera and the models) is on only while the
    /// page is open, so it doesn't render for nothing.
    /// Controller (MenuFocus): the page opens with the selected card focused, and moving onto a card selects it.
    /// </summary>
    public class CharacterSelectMenu : MonoBehaviour
    {
        [Serializable]
        public class Card
        {
            public Button button; // the card: its Image is tinted
            public RawImage preview; // the character, tinted with the card
            public Image frame; // shown and pulsing while selected
            public Animator model; // its character in the Preview Stage: plays the idle while selected
        }

        private static readonly int SelectedId = Animator.StringToHash("Selected");

        [Tooltip(
            "The character cards, in the Player's character order (0 = Unity-Chan, 1 = Misaki, 2 = UTC)."
        )]
        [SerializeField]
        private Card[] cards;

        [SerializeField]
        private Button confirmButton;

        [Tooltip("The preview camera and the character models.")]
        [SerializeField]
        private GameObject previewStage;

        [Header("Selected Card")]
        [Tooltip("Tint of the cards and characters that are not selected.")]
        [SerializeField]
        private Color unselectedTint = new(0.55f, 0.55f, 0.55f, 1f);

        [SerializeField]
        private float selectedScale = 1.1f;

        [Tooltip("How far the selected card moves up.")]
        [SerializeField]
        private float selectedLift = 20f;

        [Tooltip("Seconds a card takes to grow or shrink back.")]
        [SerializeField]
        [Min(0.01f)]
        private float growTime = 0.2f;

        [Tooltip("Pulses of the Frame per second.")]
        [SerializeField]
        private float pulseRate = 0.8f;

        [Tooltip("Frame alpha at the dim end of a pulse.")]
        [SerializeField]
        [Range(0f, 1f)]
        private float pulseMinAlpha = 0.35f;

        private int selected;
        private Vector2[] restPositions; // the cards' positions in the scene
        private float[] grow; // 0 = normal card, 1 = fully selected

        // Buttons live and die with this panel, so listeners are never removed.
        private void Awake()
        {
            if (cards == null || cards.Length == 0)
            {
                throw new NullReferenceException("Character Select Menu has no cards");
            }

            if (confirmButton == null)
            {
                throw new NullReferenceException("Character Select Menu has no Confirm Button");
            }

            if (previewStage == null)
            {
                throw new NullReferenceException("Character Select Menu has no Preview Stage");
            }

            restPositions = new Vector2[cards.Length];
            grow = new float[cards.Length];
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                if (
                    card.button == null
                    || card.preview == null
                    || card.frame == null
                    || card.model == null
                )
                {
                    throw new NullReferenceException(
                        "Character Select Menu has a card with an empty field"
                    );
                }

                restPositions[i] = ((RectTransform)card.button.transform).anchoredPosition;
                int index = i;
                card.button.onClick.AddListener(() => Select(index));
            }

            confirmButton.onClick.AddListener(Confirm);
        }

        private void OnEnable() // opens on the last confirmed character, already grown
        {
            previewStage.SetActive(true);
            Select(SequenceManager.Character);
            for (int i = 0; i < cards.Length; i++)
            {
                grow[i] = Target(i);
                Place(i);
            }

            if (MenuFocus.UsingGamepad && EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(cards[selected].button.gameObject);
            }
        }

        private void OnDisable()
        {
            if (previewStage != null) // already destroyed when the scene unloads
            {
                previewStage.SetActive(false);
            }
        }

        private void Update() // grow / shrink the cards, pulse the selected Frame
        {
            FollowControllerFocus();

            float step = Time.unscaledDeltaTime / growTime;
            for (int i = 0; i < cards.Length; i++)
            {
                if (grow[i] == Target(i)) // at rest: nothing to move, the canvas stays as it is
                {
                    continue;
                }

                grow[i] = Mathf.MoveTowards(grow[i], Target(i), step);
                Place(i);
            }

            float pulse = (Mathf.Sin(Time.unscaledTime * pulseRate * 2f * Mathf.PI) + 1f) / 2f; // 0..1
            Image frame = cards[selected].frame;
            Color color = frame.color;
            color.a = Mathf.Lerp(pulseMinAlpha, 1f, pulse);
            frame.color = color;
        }

        // The controller moved onto another card: that character is selected, as a click would.
        private void FollowControllerFocus()
        {
            if (!MenuFocus.UsingGamepad || EventSystem.current == null)
            {
                return;
            }

            GameObject focused = EventSystem.current.currentSelectedGameObject;
            for (int i = 0; i < cards.Length; i++)
            {
                if (i != selected && cards[i].button.gameObject == focused)
                {
                    Select(i);
                    return;
                }
            }
        }

        private float Target(int i) // 1 = the selected card, 0 = the others
        {
            if (i == selected)
            {
                return 1f;
            }

            return 0f;
        }

        private void Place(int i) // the card's size and height for how grown it is
        {
            var rect = (RectTransform)cards[i].button.transform;
            rect.localScale = Vector3.one * Mathf.Lerp(1f, selectedScale, grow[i]);
            rect.anchoredPosition = restPositions[i] + Vector2.up * (selectedLift * grow[i]);
        }

        private void Select(int index)
        {
            selected = index;
            for (int i = 0; i < cards.Length; i++)
            {
                Card card = cards[i];
                bool on = i == selected;
                card.frame.gameObject.SetActive(on);

                Color tint = unselectedTint;
                if (on)
                {
                    tint = Color.white;
                }

                card.button.image.color = tint;
                card.preview.color = tint;
                card.model.SetBool(SelectedId, on);
            }
        }

        private void Confirm() // starts the level (SequenceManager)
        {
            MenuEvents.RaiseCharacterConfirmed(selected);
        }
    }
}
