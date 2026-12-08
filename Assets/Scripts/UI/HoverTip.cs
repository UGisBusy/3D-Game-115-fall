using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// A speech bubble that pops up above this button while the mouse is over it or the controller has it selected,
    /// right-aligned with the button, its tail pointing down at the button's middle, drawn over the rest of the
    /// screen. Gone on leave / deselect / hide. Put it on the Button.
    /// The bubble is pixel art in the UI's style (one texel = 4 canvas units, like the buttons), drawn here at the
    /// first show: Fill Color body (a lighter orange than the buttons), a plain Edge Color outline with rounded
    /// corners, a soft shadow under it and under the tail; Message in the button label's font.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class HoverTip
        : MonoBehaviour,
            IPointerEnterHandler,
            IPointerExitHandler,
            ISelectHandler,
            IDeselectHandler
    {
        [SerializeField]
        [TextArea(2, 5)]
        private string message;

        [Tooltip(
            "Widest the bubble gets: the text wraps there, then the bubble shrinks to its longest line."
        )]
        [SerializeField]
        private float width = 460f;

        [SerializeField]
        private float fontSize = 30f;

        [SerializeField]
        private Color textColor = new(0.29f, 0.13f, 0.03f, 1f);

        [SerializeField]
        private Color fillColor = new(1f, 0.82f, 0.52f, 1f);

        [SerializeField]
        private Color edgeColor = new(0.45f, 0.23f, 0.07f, 1f);

        [Tooltip("Gap between the button's top edge and the tail's tip.")]
        [SerializeField]
        private float gap = 4f;

        private const float Texel = 4f; // canvas units per pixel, as the buttons
        private const float PaddingX = 20f; // text to the box's sides
        private const float PaddingY = 14f; // text to the box's top and to the shadow
        private const int ShadowRows = 2; // under the body and the tail
        private static readonly Color ShadowColor = new(0.23f, 0.1f, 0.02f, 0.43f); // as UI_Button's

        // body: 12 x 13 texels, 9-sliced (outline ring 1 texel, rounded corners, shadow rows at the bottom)
        private const int BodySize = 12;
        private const int BodyRows = 11; // without the shadow

        // tail: a triangle 13 texels wide, 7 deep; its top row lies on the body's bottom outline, covering it
        private const int TailWidth = 13;
        private const int TailRows = 7;

        private RectTransform box;
        private bool hovered;
        private bool selected;
        private bool shown = true; // Shown: off = never pops up

        // Turns the tip on or off (e.g. only for one choice of a setting); shows / hides it at once if hovered.
        public bool Shown
        {
            get => shown;
            set
            {
                shown = value;
                Refresh();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            hovered = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            Refresh();
        }

        public void OnSelect(BaseEventData eventData)
        {
            selected = true;
            Refresh();
        }

        public void OnDeselect(BaseEventData eventData)
        {
            selected = false;
            Refresh();
        }

        private void OnDisable()
        {
            hovered = false;
            selected = false;
            if (box != null)
                box.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (box != null)
                Destroy(box.gameObject); // it lives on the canvas, not under this button
        }

        private void Refresh()
        {
            if (!shown || (!hovered && !selected))
            {
                if (box != null)
                    box.gameObject.SetActive(false);
                return;
            }

            if (box == null && !Build())
                return;

            // The tail starts on the body's outline row (ShadowRows + 1 texels above the box's bottom edge)
            // and is TailRows deep, so its tip hangs this far below the box: lift the box by it.
            float below = (TailRows - 1 - ShadowRows) * Texel;
            var rect = (RectTransform)transform;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners); // 0 bottom-left, 1 top-left, 2 top-right, 3 bottom-right
            box.gameObject.SetActive(true);
            box.SetAsLastSibling();
            box.position = corners[2] + rect.up * ((gap + below) * rect.lossyScale.y);
        }

        private bool Build()
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            if (canvas == null)
                return false;

            var go = new GameObject(name + " Tip", typeof(RectTransform), typeof(Image));
            box = (RectTransform)go.transform;
            box.SetParent(canvas.rootCanvas.transform, false);
            box.pivot = new Vector2(1f, 0f);

            var image = go.GetComponent<Image>();
            image.sprite = MakeBodySprite();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 1f / Texel;
            image.raycastTarget = false; // must not take the pointer from the button (it would flicker)

            // tail: under the box, centered on the button (the box is right-aligned with it)
            var tailGo = new GameObject("Tail", typeof(RectTransform), typeof(Image));
            var tail = (RectTransform)tailGo.transform;
            tail.SetParent(box, false);
            tail.anchorMin = tail.anchorMax = new Vector2(1f, 0f);
            tail.pivot = new Vector2(0.5f, 1f);
            tail.sizeDelta = new Vector2(TailWidth, TailRows + ShadowRows) * Texel;
            float buttonWidth = ((RectTransform)transform).rect.width;
            tail.anchoredPosition = new Vector2(
                -buttonWidth / 2f,
                (ShadowRows + 1) * Texel // its top row on the body's bottom outline
            );
            var tailImage = tailGo.GetComponent<Image>();
            tailImage.sprite = MakeTailSprite();
            tailImage.raycastTarget = false;

            var textGo = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(box, false);
            var text = textGo.GetComponent<TextMeshProUGUI>();
            TMP_Text label = GetComponentInChildren<TMP_Text>(true);
            if (label != null)
                text.font = label.font; // its default material: the label's may be styled for the button
            text.text = message;
            text.fontSize = fontSize;
            text.color = textColor;
            text.textWrappingMode = TextWrappingModes.Normal;
            // 左右對齊: every line but the last stretches its spaces to reach both edges
            text.alignment = TextAlignmentOptions.TopJustified;
            text.raycastTarget = false;

            // Sized by hand from the measured text (a layout group measured it before its width was set,
            // leaving it wrapped too narrow in a too tall box): wrapped at Width, then the box shrinks
            // to the longest line, so the words fill it.
            float textWidth = width - 2f * PaddingX;
            Vector2 measured = text.GetPreferredValues(message, textWidth, 0f);
            float bottom = PaddingY + ShadowRows * Texel; // the shadow rows are part of the box
            box.sizeDelta = new Vector2(
                Mathf.Ceil(measured.x) + 2f * PaddingX,
                Mathf.Ceil(measured.y) + PaddingY + bottom
            );
            var textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(PaddingX, bottom);
            textRect.offsetMax = new Vector2(-PaddingX, -PaddingY);
            return true;
        }

        // ---------------- Pixel art ----------------

        // rows go down (y = 0 is the top); rows >= BodyRows are the shadow
        private Sprite MakeBodySprite()
        {
            const int w = BodySize,
                h = BodyRows + ShadowRows;
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool cornerX = x == 0 || x == w - 1;
                Color color;
                if (y >= BodyRows)
                    color = cornerX ? Color.clear : ShadowColor;
                else if ((y == 0 || y == BodyRows - 1) && cornerX)
                    color = Color.clear; // rounded corner
                else if (y == 0 || y == BodyRows - 1 || cornerX)
                    color = edgeColor;
                else
                    color = fillColor;
                pixels[(h - 1 - y) * w + x] = color;
            }

            // slices: 2 texels at the sides and top, the outline row + shadow at the bottom
            var border = new Vector4(2, ShadowRows + 2, 2, 2); // left, bottom, right, top
            return MakeSprite(pixels, w, h, border);
        }

        // A downward triangle: row r spans columns r .. w-1-r, its ends are the outline;
        // the last row is the tip. Its shadow is the same triangle ShadowRows lower.
        private Sprite MakeTailSprite()
        {
            const int w = TailWidth,
                h = TailRows + ShadowRows;
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color color = Color.clear;
                if (InTail(x, y))
                    color = x == y || x == w - 1 - y || y == TailRows - 1 ? edgeColor : fillColor;
                else if (InTail(x, y - ShadowRows))
                    color = ShadowColor;
                pixels[(h - 1 - y) * w + x] = color;
            }
            return MakeSprite(pixels, w, h, Vector4.zero);

            static bool InTail(int x, int y) => y >= 0 && y < TailRows && x >= y && x <= w - 1 - y;
        }

        private static Sprite MakeSprite(Color[] pixels, int w, int h, Vector4 border)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point, // crisp pixels, like the buttons
            };
            texture.SetPixels(pixels);
            texture.Apply();
            return Sprite.Create(
                texture,
                new Rect(0, 0, w, h),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border
            );
        }
    }
}
