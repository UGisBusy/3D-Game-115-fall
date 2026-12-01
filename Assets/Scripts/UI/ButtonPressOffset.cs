using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// For a Sprite Swap button whose pressed sprite draws the face lower:
    ///  - The label moves down exactly while the button shows its pressed sprite, so it sinks together with it
    ///    (Unity keeps a button pressed while the mouse is held, even after the pointer leaves it).
    ///  - On release the button deselects itself. A selected button would otherwise stay in its Selected look
    ///    and never show its hover (Highlighted) look again.
    /// Put it on the Button; Label = the text (or anything) that should move.
    /// </summary>
    [RequireComponent(typeof(Selectable))]
    public class ButtonPressOffset : MonoBehaviour, IPointerUpHandler
    {
        [SerializeField]
        private RectTransform label;

        [Tooltip("How far the label moves while pressed (canvas units; down is negative).")]
        [SerializeField]
        private Vector2 pressedOffset = new(0f, -8f);

        private Selectable selectable;
        private Image image;
        private Vector2 restPosition;
        private bool shown;

        private void Awake()
        {
            selectable = GetComponent<Selectable>();
            image = selectable.targetGraphic as Image;
            if (label == null)
            {
                var text = GetComponentInChildren<TMPro.TMP_Text>(true);
                if (text != null)
                    label = text.rectTransform;
            }
            if (label != null)
                restPosition = label.anchoredPosition;
        }

        private void OnDisable() => Show(false); // a screen closed mid-press must not keep its label down

        // after the Button has set its sprite for this frame
        private void LateUpdate()
        {
            Sprite pressed = selectable.spriteState.pressedSprite;
            Show(image != null && pressed != null && image.overrideSprite == pressed);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (
                EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == gameObject
            )
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void Show(bool pressed)
        {
            if (label == null || pressed == shown)
                return;
            shown = pressed;
            label.anchoredPosition = restPosition + (pressed ? pressedOffset : Vector2.zero);
        }
    }
}
