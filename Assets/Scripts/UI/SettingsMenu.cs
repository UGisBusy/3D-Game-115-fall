using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// The Settings page. Every change is saved at once (GameSettings):
    ///   Sound, Music       -> a volume slider, and a Mute button that keeps the slider's volume for Unmute
    ///   Mouse Sensitivity  -> a slider that multiplies the camera's own sensitivity
    ///   Invert Camera, HUD -> buttons that switch On / Off
    ///   Dash Mode          -> a button that switches Camera (dash toward the camera's forward) / Character (its front)
    ///   Keys               -> click one, then press the new key or mouse button. Escape can't be a key: it still
    ///                         goes back, which stops the waiting. Reset Keys gives back the original keys.
    ///                         Device Button switches the rows between Keyboard &amp; Mouse and Controller; the view also
    ///                         follows the input mode (MenuFocus.ModeChanged). Controller view: each row shows and
    ///                         rebinds the action's controller binding (the first one on a Gamepad); Move is the left
    ///                         stick and can't be rebound. Start, the sticks and D-pad up / down (zoom) can't be
    ///                         buttons; Start stops the waiting. Reset Keys resets only the shown device's keys.
    ///                         Names follow the connected controller: PlayStation (Cross, R1 ...) or Xbox (A, RB ...).
    /// Opened from the Main Menu (MenuUIManager) and the Pause Screen (LevelUIManager); they own its Back Button.
    /// Both only show it while the Player's actions are off, as rebinding needs.
    /// This will be putted on the Settings panel.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        [Serializable]
        public class KeyRow
        {
            public InputActionReference action;

            [Tooltip("Which of the action's bindings this row shows (Keyboard & Mouse view).")]
            public int bindingIndex;
            public Button button;
            public TMP_Text label;

            [NonSerialized]
            public int gamepadIndex = -1; // the action's controller binding, -1 = none
        }

        [Header("Sound")]
        [SerializeField]
        private Slider soundSlider;

        [SerializeField]
        private Button soundMuteButton;

        [SerializeField]
        private TMP_Text soundMuteLabel;

        [Header("Music")]
        [SerializeField]
        private Slider musicSlider;

        [SerializeField]
        private Button musicMuteButton;

        [SerializeField]
        private TMP_Text musicMuteLabel;

        [Header("Camera and HUD")]
        [SerializeField]
        private Slider sensitivitySlider;

        [SerializeField]
        private Button invertButton;

        [SerializeField]
        private TMP_Text invertLabel;

        [SerializeField]
        private Button hudButton;

        [SerializeField]
        private TMP_Text hudLabel;

        [SerializeField]
        private Button dashButton;

        [SerializeField]
        private TMP_Text dashLabel;

        private HoverTip dashTip; // on the Dash Button, optional: shown only in Character mode

        [Header("Keys")]
        [SerializeField]
        private KeyRow[] keys;

        [SerializeField]
        private Button resetKeysButton;

        [Tooltip("Switches the Keys rows between Keyboard & Mouse and Controller.")]
        [SerializeField]
        private Button deviceButton;

        [SerializeField]
        private TMP_Text deviceLabel;

        [Header("Texts")]
        [SerializeField]
        private string muteText = "Mute";

        [SerializeField]
        private string unmuteText = "Unmute";

        [SerializeField]
        private string onText = "On";

        [SerializeField]
        private string offText = "Off";

        [Tooltip("Dash Mode: dash toward the camera's forward.")]
        [SerializeField]
        private string dashCameraText = "Camera";

        [Tooltip("Dash Mode: dash toward the character's front.")]
        [SerializeField]
        private string dashFacingText = "Character";

        [Tooltip("Shown on a key while it waits for the new key.")]
        [SerializeField]
        private string waitingText = "Press...";

        [Tooltip("Device Button's label in the Keyboard & Mouse view (switches to Controller).")]
        [SerializeField]
        private string showControllerText = "Show Controller";

        [Tooltip("Device Button's label in the Controller view (switches to Keyboard & Mouse).")]
        [SerializeField]
        private string showKeyboardText = "Show Keyboard";

        // Waiting for a new key / button. Back on the controller (South) must not leave then, it may be the new button.
        public static bool IsRebinding { get; private set; }

        private static readonly Dictionary<string, string> XboxNames = new()
        {
            { "buttonSouth", "A" },
            { "buttonEast", "B" },
            { "buttonWest", "X" },
            { "buttonNorth", "Y" },
            { "leftShoulder", "LB" },
            { "rightShoulder", "RB" },
            { "leftTrigger", "LT" },
            { "rightTrigger", "RT" },
            { "leftStickPress", "LS" },
            { "rightStickPress", "RS" },
            { "select", "View" },
            { "start", "Menu" },
            { "leftStick", "Left Stick" },
            { "rightStick", "Right Stick" },
            { "dpad/left", "D-Pad Left" },
            { "dpad/right", "D-Pad Right" },
            { "dpad/up", "D-Pad Up" },
            { "dpad/down", "D-Pad Down" },
        };

        private static readonly Dictionary<string, string> PlayStationNames = new()
        {
            { "buttonSouth", "Cross" },
            { "buttonEast", "Circle" },
            { "buttonWest", "Square" },
            { "buttonNorth", "Triangle" },
            { "leftShoulder", "L1" },
            { "rightShoulder", "R1" },
            { "leftTrigger", "L2" },
            { "rightTrigger", "R2" },
            { "leftStickPress", "L3" },
            { "rightStickPress", "R3" },
            { "select", "Share" },
            { "start", "Options" },
        };

        private bool controllerView; // the Keys rows show the controller's bindings

        private InputActionRebindingExtensions.RebindingOperation rebinding; // to store the rebinding operation while it waits for the new key.

        private InputActionAsset Actions => keys[0].action.asset;

        // Buttons and sliders live and die with this panel, so listeners are never removed.
        private void Awake()
        {
            // Sound and Music checks
            if (soundSlider == null || soundMuteButton == null || soundMuteLabel == null)
            {
                throw new NullReferenceException("Settings Menu is missing a Sound element");
            }

            if (musicSlider == null || musicMuteButton == null || musicMuteLabel == null)
            {
                throw new NullReferenceException("Settings Menu is missing a Music element");
            }

            // Camera and HUD checks
            if (sensitivitySlider == null)
            {
                throw new NullReferenceException("Settings Menu has no Sensitivity Slider");
            }

            if (invertButton == null || invertLabel == null)
            {
                throw new NullReferenceException("Settings Menu is missing an Invert element");
            }

            if (hudButton == null || hudLabel == null)
            {
                throw new NullReferenceException("Settings Menu is missing a HUD element");
            }

            if (dashButton == null || dashLabel == null)
            {
                throw new NullReferenceException("Settings Menu is missing a Dash Mode element");
            }

            // Keys checks (Actions reads the first row's asset)
            if (keys == null || keys.Length == 0)
            {
                throw new NullReferenceException("Settings Menu has no Keys");
            }

            foreach (KeyRow row in keys)
            {
                // action.action is null when the action was deleted from the Input Actions asset
                if (row.action == null || row.action.action == null)
                {
                    throw new NullReferenceException("Settings Menu has a Key row with no action");
                }

                if (row.button == null || row.label == null)
                {
                    throw new NullReferenceException(
                        "Settings Menu has a Key row with no Button or Label"
                    );
                }
            }

            if (resetKeysButton == null)
            {
                throw new NullReferenceException("Settings Menu has no Reset Keys Button");
            }

            if (deviceButton == null || deviceLabel == null)
            {
                throw new NullReferenceException("Settings Menu is missing a Device element");
            }

            foreach (KeyRow row in keys)
            {
                row.gamepadIndex = FindGamepadBinding(row.action.action);
            }

            soundSlider.onValueChanged.AddListener(v => Change(s => s.soundVolume = v));
            musicSlider.onValueChanged.AddListener(v => Change(s => s.musicVolume = v));
            sensitivitySlider.onValueChanged.AddListener(v => Change(s => s.mouseSensitivity = v));
            soundMuteButton.onClick.AddListener(() => Change(s => s.soundMuted = !s.soundMuted));
            musicMuteButton.onClick.AddListener(() => Change(s => s.musicMuted = !s.musicMuted));
            invertButton.onClick.AddListener(() => Change(s => s.invertY = !s.invertY));
            hudButton.onClick.AddListener(() => Change(s => s.showHud = !s.showHud));
            dashTip = dashButton.GetComponent<HoverTip>();
            dashButton.onClick.AddListener(() =>
                Change(s => s.dashTowardFacing = !s.dashTowardFacing)
            );

            foreach (KeyRow row in keys)
            {
                row.button.onClick.AddListener(() => Rebind(row));
            }
            resetKeysButton.onClick.AddListener(ResetKeys);
            deviceButton.onClick.AddListener(() => SetControllerView(!controllerView));
        }

        private void OnEnable()
        {
            GameSettings.LoadBindings(Actions); // the Menu has no Player that loaded them
            controllerView = MenuFocus.UsingGamepad;
            MenuFocus.ModeChanged += OnModeChanged;
            MenuFocus.Preferred = soundSlider; // the controller starts on the first slider (selected, not adjusting)
            Refresh();
        }

        private void OnDisable()
        {
            MenuFocus.ModeChanged -= OnModeChanged;
            if (MenuFocus.Preferred == soundSlider)
            {
                MenuFocus.Preferred = null;
            }

            rebinding?.Cancel(); // e.g. Escape went back while a key was waiting
            IsRebinding = false; // also when the next-frame end was cut short
            SetNavigation(true);
        }

        // The view follows the device just used, but not in the middle of a rebind.
        private void OnModeChanged(bool gamepad)
        {
            if (rebinding == null)
            {
                SetControllerView(gamepad);
            }
        }

        private void SetControllerView(bool on)
        {
            rebinding?.Cancel();
            controllerView = on;
            Refresh();
        }

        private static int FindGamepadBinding(InputAction action)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (!binding.isComposite && IsGamepadPath(binding.path))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsGamepadPath(string path) =>
            path != null && path.StartsWith("<Gamepad>", StringComparison.Ordinal);

        // The row's binding in the current view, -1 = none.
        private int BindingIndex(KeyRow row)
        {
            if (controllerView)
            {
                return row.gamepadIndex;
            }

            return row.bindingIndex;
        }

        // Controller view: only buttons can be rebound (Move is the stick).
        private bool CanRebind(KeyRow row)
        {
            if (BindingIndex(row) < 0)
            {
                return false;
            }

            return !controllerView || row.action.action.type == InputActionType.Button;
        }

        private string BindingName(KeyRow row)
        {
            int index = BindingIndex(row);
            if (index < 0)
            {
                return "-";
            }

            InputAction action = row.action.action;
            if (!controllerView)
            {
                return action.GetBindingDisplayString(index);
            }

            string control = action.bindings[index].effectivePath.Substring("<Gamepad>/".Length);
            if (
                Gamepad.current is DualShockGamepad
                && PlayStationNames.TryGetValue(control, out string psName)
            )
            {
                return psName;
            }

            if (XboxNames.TryGetValue(control, out string name))
            {
                return name;
            }

            return action.GetBindingDisplayString(index);
        }

        private void Change(Action<GameSettings.Values> change)
        {
            change(GameSettings.Current);
            GameSettings.Save();
            Refresh();
        }

        private void Refresh()
        {
            GameSettings.Values settings = GameSettings.Current;
            soundSlider.SetValueWithoutNotify(settings.soundVolume);
            musicSlider.SetValueWithoutNotify(settings.musicVolume);
            sensitivitySlider.SetValueWithoutNotify(settings.mouseSensitivity);
            soundMuteLabel.text = MuteText(settings.soundMuted);
            musicMuteLabel.text = MuteText(settings.musicMuted);
            invertLabel.text = OnOffText(settings.invertY);
            hudLabel.text = OnOffText(settings.showHud);
            dashLabel.text = settings.dashTowardFacing ? dashFacingText : dashCameraText;
            if (dashTip != null)
            {
                dashTip.Shown = settings.dashTowardFacing; // its warning is about Character mode
            }

            foreach (KeyRow row in keys)
            {
                row.label.text = BindingName(row);
                row.button.interactable = CanRebind(row);
            }

            deviceLabel.text = controllerView ? showKeyboardText : showControllerText;
        }

        private string MuteText(bool muted)
        {
            if (muted)
            {
                return unmuteText;
            }

            return muteText;
        }

        private string OnOffText(bool on)
        {
            if (on)
            {
                return onText;
            }

            return offText;
        }

        // Keyboard & Mouse view: waits for the next key or mouse button (mouse moves and the scroll wheel don't count).
        // Controller view: waits for the next controller button.
        private void Rebind(KeyRow row)
        {
            if (!CanRebind(row))
            {
                return;
            }

            rebinding?.Cancel();
            row.label.text = waitingText;
            InputActionRebindingExtensions.RebindingOperation operation = row
                .action.action.PerformInteractiveRebinding(BindingIndex(row))
                .OnMatchWaitForAnother(0.1f) // a key can match more than one control: take the best one
                .OnComplete(_ => EndRebind(saved: true))
                .OnCancel(_ => EndRebind(saved: false));

            if (controllerView)
            {
                operation
                    .WithControlsHavingToMatchPath("<Gamepad>")
                    .WithControlsExcluding("<Gamepad>/start")
                    .WithControlsExcluding("<Gamepad>/leftStick")
                    .WithControlsExcluding("<Gamepad>/leftStick/*")
                    .WithControlsExcluding("<Gamepad>/rightStick")
                    .WithControlsExcluding("<Gamepad>/rightStick/*")
                    .WithControlsExcluding("<Gamepad>/dpad/up") // zoom
                    .WithControlsExcluding("<Gamepad>/dpad/down")
                    .WithCancelingThrough("<Gamepad>/start");
            }
            else
            {
                operation
                    .WithControlsExcluding("<Keyboard>/escape")
                    .WithControlsExcluding("<Gamepad>")
                    .WithControlsExcluding("<Mouse>/position")
                    .WithControlsExcluding("<Mouse>/delta")
                    .WithControlsExcluding("<Mouse>/scroll");
            }

            // The new button must not also press a menu button (East) or move the selection.
            SetNavigation(false);
            IsRebinding = true;
            rebinding = operation.Start();
        }

        private void EndRebind(bool saved)
        {
            rebinding.Dispose();
            rebinding = null;

            if (saved)
            {
                GameSettings.SaveBindings(Actions);
            }

            Refresh();

            // The button that was just bound is still down this frame: let the menu listen again next frame.
            if (isActiveAndEnabled)
            {
                StartCoroutine(EndRebindNextFrame());
            }
            else
            {
                IsRebinding = false;
                SetNavigation(true);
            }
        }

        private IEnumerator EndRebindNextFrame()
        {
            yield return null;
            if (rebinding == null)
            {
                IsRebinding = false;
                SetNavigation(true);
            }
        }

        private static void SetNavigation(bool on)
        {
            if (EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = on;
            }
        }

        // Resets the shown device's keys only.
        private void ResetKeys()
        {
            rebinding?.Cancel();
            foreach (InputActionMap map in Actions.actionMaps)
            {
                foreach (InputAction action in map.actions)
                {
                    for (int i = 0; i < action.bindings.Count; i++)
                    {
                        if (IsGamepadPath(action.bindings[i].path) == controllerView)
                        {
                            action.RemoveBindingOverride(i);
                        }
                    }
                }
            }

            GameSettings.SaveBindings(Actions);
            Refresh();
        }
    }
}
