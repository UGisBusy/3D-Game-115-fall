using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// Input mode and controller support for the menus (made by itself at startup, lives in every scene).
    ///  - Input mode (UsingGamepad, ModeChanged): any controller input switches to Controller mode,
    ///    moving the mouse or pressing a key switches back to Keyboard &amp; Mouse mode.
    ///    Controller mode hides the menu cursor. Switching to Keyboard &amp; Mouse mode drops the selection,
    ///    so the mouse's hover look is not mixed with it.
    ///  - Menu buttons (the EventSystem's InputSystemUIInputModule): D-pad / left stick moves between them
    ///    (left / right changes a slider), East (B / Circle) presses, South (A / Cross) is Cancel.
    ///    Back itself is Menu/Back (Main Menu pages, SequenceManager) and LevelUIManager (Pause, Settings).
    ///  - While in Controller mode and nothing usable is selected (a screen just opened, or the selected button was
    ///    hidden), the top-left button of the front-most screen is selected.
    ///    WaitForNavigation (Fail and Complete Screens, set by LevelUIManager): only after the D-pad / stick moves,
    ///    so East still does the screen's Confirm (retry, skip, leave) like Space.
    ///  - Sliders (controller): moving onto one only selects it; the D-pad / stick moves on to the next button in any
    ///    direction. East starts adjusting it (the brackets move onto its handle): left / right then change the value,
    ///    South or East stops. That South is not also Back (ConsumesBack).
    ///  - The selected button gets 『 』 corner pieces on its top-left and bottom-right corners: L-shaped pixel art like
    ///    the button's own corner, in gold (drawn here, as the font has no such glyphs), breathing out a little.
    /// </summary>
    public class MenuFocus : MonoBehaviour
    {
        public static bool UsingGamepad { get; private set; }

        public static bool WaitForNavigation { get; set; }

        // Selected first when a screen opens with the controller (set by the screen while it is open).
        public static Selectable Preferred { get; set; }

        // true = Controller mode, false = Keyboard & Mouse mode.
        public static event Action<bool> ModeChanged;

        private const float StickThreshold = 0.5f;

        // Moving on from a slider (the EventSystem's own navigation is off then): first step, then repeats.
        private const float MoveRepeatDelay = 0.4f;
        private const float MoveRepeatRate = 0.12f;

        // Seconds to slide over the whole range with the stick pushed all the way (or the D-pad).
        private const float SliderFullTime = 1.5f;

        // A slider is being adjusted, or the South that stopped it is this frame's: Back must ignore it.
        public static bool ConsumesBack => editingSlider || sliderExitFrame == Time.frameCount;

        private static bool editingSlider;
        private static int sliderExitFrame = -1;
        private Slider controlledSlider; // the selected slider, while the controller is used
        private bool restoreNavigation; // turn the EventSystem's navigation back on once the stick is let go
        private Vector2Int heldMove;
        private int controlStartFrame; // the East that brought the focus here must not also start adjusting
        private SpriteState knobSprites; // the controlled slider's own looks, given back when it loses the focus
        private ColorBlock knobColors;
        private float moveRepeatTimer;

        // Corner brackets: outline, fill, size against the button, gap from its corner.
        // Corner pieces: pixel art in the buttons' own style (UI_Button: 1 px dark outline, light top row, darker
        // bottom), gold instead of orange. One texel is as big as the buttons' (4 canvas units), smaller on small ones.
        private const int BracketWidth = 11; // texels
        private const int BracketHeight = 10; // the face part
        private const int BracketShadow = 3; // the button's shadow rows under its face (close piece: left empty)
        private const int BracketArm = 5; // thickness, outline included
        private const float BracketMaxTexel = 4f;
        private const float BracketMinTexel = 2f;
        private const float BracketBreatheSpeed = 5f; // out by up to one texel and back
        private const float SmallTargetWidth = 100f; // narrower or lower than this: framed from outside
        private const float SmallTargetHeight = 50f;

        private static InputActionAsset uiActions; // Submit = East, Cancel = South (+ the keyboard's)

        private RectTransform openBracket; // 『 top-left
        private RectTransform closeBracket; // 』 bottom-right
        private Sprite openSprite;
        private Sprite closeSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            UsingGamepad = false;
            WaitForNavigation = false;
            var go = new GameObject(nameof(MenuFocus));
            DontDestroyOnLoad(go);
            go.AddComponent<MenuFocus>();
        }

        // A Level Manager's Confirm (Space / East) that came from the controller while a button is selected:
        // that press belongs to the button (UI Submit), so the Level Manager ignores it.
        public static bool IsUiPress(InputAction action)
        {
            if (action.activeControl == null || action.activeControl.device is not Gamepad)
                return false;
            GameObject selected = EventSystem.current?.currentSelectedGameObject;
            return selected != null && selected.activeInHierarchy;
        }

        private void Awake()
        {
            openSprite = MakeBracketSprite(close: false);
            closeSprite = MakeBracketSprite(close: true);
            SceneManager.sceneLoaded += OnSceneLoaded;
            SwapUiButtons();
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => SwapUiButtons();

        private void Update()
        {
            TrackDevice();
            if (Cursor.lockState != CursorLockMode.Locked)
                Cursor.visible = !UsingGamepad; // menus: no cursor while the controller is used

            EventSystem events = EventSystem.current;
            if (UsingGamepad && events != null && !IsUsable(events.currentSelectedGameObject))
            {
                if (!WaitForNavigation || NavigatedThisFrame())
                {
                    Selectable first = FindFirst();
                    if (first != null)
                        events.SetSelectedGameObject(first.gameObject);
                }
            }

            UpdateSlider(events);
            UpdateBrackets(events);
        }

        // ---------------- Input mode ----------------

        private static void TrackDevice()
        {
            Gamepad pad = Gamepad.current;
            if (pad != null && pad.wasUpdatedThisFrame && GamepadActuated(pad))
            {
                SetMode(true);
                return;
            }

            bool mouseUsed =
                Mouse.current != null
                && (
                    Mouse.current.delta.ReadValue().sqrMagnitude > 4f
                    || Mouse.current.leftButton.wasPressedThisFrame
                    || Mouse.current.rightButton.wasPressedThisFrame
                );
            bool keyUsed = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
            if (mouseUsed || keyUsed)
                SetMode(false);
        }

        private static void SetMode(bool gamepad)
        {
            if (UsingGamepad == gamepad)
                return;
            UsingGamepad = gamepad;
            if (!gamepad && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            ModeChanged?.Invoke(gamepad);
        }

        // Any button pressed or a stick pushed past the dead zone (not just noise).
        private static bool GamepadActuated(Gamepad pad)
        {
            foreach (InputControl control in pad.allControls)
                if (
                    control is UnityEngine.InputSystem.Controls.ButtonControl button
                    && button.isPressed
                )
                    return true;
            return pad.leftStick.ReadValue().sqrMagnitude > 0.04f
                || pad.rightStick.ReadValue().sqrMagnitude > 0.04f;
        }

        // ---------------- UI buttons: East presses, South cancels ----------------

        // Every scene's EventSystem uses the Input System's default UI actions (South presses, East cancels).
        // Swap in Submit / Cancel actions with the controller's two buttons the other way round.
        private static void SwapUiButtons()
        {
            if (uiActions == null)
            {
                uiActions = ScriptableObject.CreateInstance<InputActionAsset>();
                uiActions.name = "MenuFocus UI";
                InputActionMap map = uiActions.AddActionMap("UI");
                InputAction submit = map.AddAction("Submit", InputActionType.Button);
                submit.AddBinding("<Gamepad>/buttonEast");
                submit.AddBinding("<Keyboard>/enter");
                submit.AddBinding("<Keyboard>/numpadEnter");
                InputAction cancel = map.AddAction("Cancel", InputActionType.Button);
                cancel.AddBinding("<Gamepad>/buttonSouth");
                cancel.AddBinding("<Keyboard>/escape");
                uiActions.Enable(); // always on: only an EventSystem reads them
            }

            foreach (
                InputSystemUIInputModule module in FindObjectsByType<InputSystemUIInputModule>(
                    FindObjectsSortMode.None
                )
            )
            {
                module.submit = InputActionReference.Create(uiActions.FindAction("UI/Submit"));
                module.cancel = InputActionReference.Create(uiActions.FindAction("UI/Cancel"));
            }
        }

        // ---------------- Sliders: East to adjust, South to stop ----------------

        // The EventSystem would send left / right to a selected slider (changing it) and up / down onward.
        // While a slider is selected its navigation is off and this does both, so a slider only changes after East.
        private void UpdateSlider(EventSystem events)
        {
            Gamepad pad = Gamepad.current;
            Slider slider = null;
            if (UsingGamepad && events != null && events.currentSelectedGameObject != null)
                slider = events.currentSelectedGameObject.GetComponent<Slider>();
            if (slider != null && !slider.IsInteractable())
                slider = null;

            if (slider != controlledSlider)
            {
                if (controlledSlider != null)
                {
                    editingSlider = false;
                    restoreNavigation = true; // after the stick is let go, or the new button moves at once
                    controlledSlider.spriteState = knobSprites;
                    controlledSlider.colors = knobColors;
                }
                controlledSlider = slider;
                if (slider != null)
                {
                    knobSprites = slider.spriteState;
                    knobColors = slider.colors;
                    SetKnobSelectedLook(false);
                    controlStartFrame = Time.frameCount;
                    restoreNavigation = false;
                    events.sendNavigationEvents = false;
                    // arrived with the stick still held: go on only after the repeat delay
                    heldMove = pad != null ? MoveDirection(pad) : Vector2Int.zero;
                    moveRepeatTimer = MoveRepeatDelay;
                }
            }

            if (restoreNavigation && (pad == null || MoveDirection(pad) == Vector2Int.zero))
            {
                restoreNavigation = false;
                if (events != null)
                    events.sendNavigationEvents = true;
            }

            if (controlledSlider == null || pad == null)
            {
                editingSlider = false;
                return;
            }

            if (editingSlider)
            {
                if (pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame)
                {
                    editingSlider = false;
                    SetKnobSelectedLook(false);
                    sliderExitFrame = Time.frameCount;
                    return;
                }

                float x = pad.leftStick.x.ReadValue() + pad.dpad.x.ReadValue();
                x = Mathf.Clamp(x, -1f, 1f);
                if (Mathf.Abs(x) < 0.2f)
                    return;
                if (controlledSlider.direction == Slider.Direction.RightToLeft)
                    x = -x;
                float range = controlledSlider.maxValue - controlledSlider.minValue;
                controlledSlider.value += x * range / SliderFullTime * Time.unscaledDeltaTime;
                return;
            }

            if (pad.buttonEast.wasPressedThisFrame && Time.frameCount != controlStartFrame)
            {
                editingSlider = true;
                SetKnobSelectedLook(true);
                return;
            }

            Vector2Int move = MoveDirection(pad);
            bool step = false;
            if (move != heldMove)
            {
                step = move != Vector2Int.zero;
                moveRepeatTimer = MoveRepeatDelay;
            }
            else if (move != Vector2Int.zero)
            {
                moveRepeatTimer -= Time.unscaledDeltaTime;
                if (moveRepeatTimer <= 0f)
                {
                    step = true;
                    moveRepeatTimer = MoveRepeatRate;
                }
            }
            heldMove = move;

            if (!step)
                return;
            // FindSelectable, not FindSelectableOnLeft / Right: a slider answers those with nothing.
            Vector3 dir = controlledSlider.transform.rotation * new Vector3(move.x, move.y, 0f);
            Selectable next = controlledSlider.FindSelectable(dir);
            if (next != null)
                events.SetSelectedGameObject(next.gameObject);
        }

        // A selected slider shows its knob in the Selected look (the slider's target graphic is the knob).
        // Only while adjusting: before that only the slider as a whole has the focus (the 『 』 around it).
        private void SetKnobSelectedLook(bool on)
        {
            SpriteState sprites = knobSprites;
            ColorBlock colors = knobColors;
            if (!on)
            {
                sprites.selectedSprite = null; // the knob's normal sprite
                colors.selectedColor = colors.normalColor;
            }
            controlledSlider.spriteState = sprites;
            controlledSlider.colors = colors;
        }

        // D-pad or left stick as one of the 4 directions (the bigger axis), zero when let go.
        private static Vector2Int MoveDirection(Gamepad pad)
        {
            Vector2 v = pad.leftStick.ReadValue() + pad.dpad.ReadValue();
            if (v.magnitude < StickThreshold)
                return Vector2Int.zero;
            if (Mathf.Abs(v.x) > Mathf.Abs(v.y))
                return new Vector2Int(v.x > 0f ? 1 : -1, 0);
            return new Vector2Int(0, v.y > 0f ? 1 : -1);
        }

        // ---------------- First selection ----------------

        private static bool NavigatedThisFrame()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null)
                return false;
            return pad.dpad.up.wasPressedThisFrame
                || pad.dpad.down.wasPressedThisFrame
                || pad.dpad.left.wasPressedThisFrame
                || pad.dpad.right.wasPressedThisFrame
                || pad.leftStick.ReadValue().magnitude > StickThreshold;
        }

        private static bool IsUsable(GameObject go)
        {
            if (go == null || !go.activeInHierarchy)
                return false;
            return go.TryGetComponent(out Selectable s) && s.IsInteractable();
        }

        // The screen's own first choice (Preferred, e.g. Settings' first slider) if usable, else
        // the front-most canvas's top-left usable Selectable (rows within 20 px count as one row).
        private static Selectable FindFirst()
        {
            if (
                Preferred != null
                && Preferred.IsInteractable()
                && Preferred.gameObject.activeInHierarchy
            )
                return Preferred;

            Selectable best = null;
            int bestOrder = int.MinValue;
            Vector2 bestPos = default;
            foreach (Selectable s in Selectable.allSelectablesArray)
            {
                if (!s.IsInteractable() || !s.gameObject.activeInHierarchy)
                    continue;
                Canvas canvas = s.GetComponentInParent<Canvas>();
                if (canvas == null)
                    continue;
                int order = canvas.rootCanvas.sortingOrder;
                Vector2 pos = s.transform.position;
                bool better =
                    best == null
                    || order > bestOrder
                    || (
                        order == bestOrder
                        && (
                            pos.y > bestPos.y + 20f
                            || (Mathf.Abs(pos.y - bestPos.y) <= 20f && pos.x < bestPos.x)
                        )
                    );
                if (better)
                {
                    best = s;
                    bestOrder = order;
                    bestPos = pos;
                }
            }
            return best;
        }

        // ---------------- 『 』 brackets ----------------

        private void UpdateBrackets(EventSystem events)
        {
            GameObject selected = events != null ? events.currentSelectedGameObject : null;
            bool show = UsingGamepad && IsUsable(selected);

            if (openBracket == null) // first time, or destroyed with a button of an unloaded scene
                openBracket = MakeBracket("『", openSprite, new Vector2(0f, 1f));
            if (closeBracket == null)
                closeBracket = MakeBracket("』", closeSprite, new Vector2(1f, 0f));

            if (!show)
            {
                openBracket.gameObject.SetActive(false);
                closeBracket.gameObject.SetActive(false);
                return;
            }

            var target = (RectTransform)selected.transform;
            if (editingSlider && controlledSlider != null && controlledSlider.handleRect != null)
                target = controlledSlider.handleRect; // adjusting: around the handle
            // Buttons: the pieces lie on the button's own corners, at its pixel size.
            // Small things (sliders, the slider handle, icons): half size and just outside the corners,
            // framing it, so they never cover it.
            Rect r = target.rect;
            bool small = r.width < SmallTargetWidth || r.height < SmallTargetHeight;
            float texel = small ? BracketMinTexel : BracketMaxTexel;
            float gap = texel * (0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * BracketBreatheSpeed));
            float outside = small ? BracketArm * texel + texel : 0f; // arm thickness + 1 texel clear
            float shadowRows = BracketShadow * texel; // the close piece's empty rows under its face

            Place(
                openBracket,
                target,
                new Vector2(BracketWidth, BracketHeight) * texel,
                new Vector2(-gap - outside, gap + outside)
            );
            Place(
                closeBracket,
                target,
                new Vector2(BracketWidth, BracketHeight + BracketShadow) * texel,
                new Vector2(gap + outside, -gap - (small ? outside + shadowRows : 0f))
            );
        }

        // offset from the button corner the bracket is anchored to (its pivot is that same corner).
        private static void Place(
            RectTransform bracket,
            RectTransform target,
            Vector2 size,
            Vector2 offset
        )
        {
            if (bracket.parent != target)
            {
                bracket.SetParent(target, false);
                bracket.localScale = Vector3.one;
            }
            bracket.SetAsLastSibling(); // drawn over the button
            bracket.sizeDelta = size;
            bracket.anchoredPosition = offset;
            bracket.gameObject.SetActive(true);
        }

        private RectTransform MakeBracket(string name, Sprite sprite, Vector2 corner)
        {
            var go = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(LayoutElement)
            );
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            return rect;
        }

        // An L-shaped piece of a button's border, as pixel art in the button sprite's style:
        // dark outline with a rounded outer corner, a light row on top, gold body, a darker row along the bottom.
        // Open 『 = along the top and left. Close 』 = along the bottom and right, with the button's shadow rows
        // under it left empty, so its face lines up with the button's face and the button's own shadow shows.
        private static Sprite MakeBracketSprite(bool close)
        {
            const int w = BracketWidth,
                face = BracketHeight,
                arm = BracketArm;
            int h = close ? face + BracketShadow : face;
            var outline = new Color32(0x4a, 0x22, 0x08, 0xff); // as UI_Button
            var light = new Color32(0xff, 0xec, 0x9a, 0xff);
            var body = new Color32(0xff, 0xc8, 0x3a, 0xff);
            var dark = new Color32(0xdc, 0x96, 0x1c, 0xff);

            // rows go down (y = 0 is the top); the L in "open" coordinates, mirrored for close
            bool Inside(int x, int y)
            {
                if (x < 0 || y < 0 || x >= w || y >= face)
                    return false;
                int ox = close ? w - 1 - x : x;
                int oy = close ? face - 1 - y : y;
                if (ox == 0 && oy == 0)
                    return false; // rounded corner, like the button's
                return ox < arm || oy < arm;
            }

            bool Edge(int x, int y) =>
                !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);

            var pixels = new Color32[w * h];
            for (int y = 0; y < face; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Inside(x, y))
                    continue;
                Color32 color;
                if (Edge(x, y))
                    color = outline;
                else if (Edge(x, y - 1))
                    color = light;
                else if (Edge(x, y + 1))
                    color = dark;
                else
                    color = body;
                pixels[(h - 1 - y) * w + x] = color; // texture rows go up
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = close ? "Bracket Close" : "Bracket Open",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Point, // crisp pixels, like the button
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
