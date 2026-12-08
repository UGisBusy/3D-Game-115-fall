using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UISystem
{
    /// <summary>
    /// The Settings page. Every change is saved at once (GameSettings):
    ///   Sound, Music       -> a volume slider, and a Mute button that keeps the slider's volume for Unmute
    ///   Mouse Sensitivity  -> a slider that multiplies the camera's own sensitivity
    ///   Invert Camera, HUD -> buttons that switch On / Off
    ///   Keys               -> click one, then press the new key or mouse button. Escape can't be a key: it still
    ///                         goes back, which stops the waiting. Reset Keys gives back the original keys.
    /// Opened from the Main Menu (MenuUIManager) and the Pause Screen (LevelUIManager); they own its Back Button.
    /// LevelUIManager also owns its Quick Respawn Button, hidden in the Main Menu where there is no Player.
    /// Both only show it while the Player's actions are off, as rebinding needs.
    /// This will be putted on the Settings panel.
    /// </summary>
    public class SettingsMenu : MonoBehaviour
    {
        [Serializable]
        public class KeyRow
        {
            public InputActionReference action;

            [Tooltip("Which of the action's bindings this row shows.")]
            public int bindingIndex;
            public Button button;
            public TMP_Text label;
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

        [Header("Keys")]
        [SerializeField]
        private KeyRow[] keys;

        [SerializeField]
        private Button resetKeysButton;

        [Header("Texts")]
        [SerializeField]
        private string muteText = "Mute";

        [SerializeField]
        private string unmuteText = "Unmute";

        [SerializeField]
        private string onText = "On";

        [SerializeField]
        private string offText = "Off";

        [Tooltip("Shown on a key while it waits for the new key.")]
        [SerializeField]
        private string waitingText = "Press...";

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

            soundSlider.onValueChanged.AddListener(v => Change(s => s.soundVolume = v));
            musicSlider.onValueChanged.AddListener(v => Change(s => s.musicVolume = v));
            sensitivitySlider.onValueChanged.AddListener(v => Change(s => s.mouseSensitivity = v));
            soundMuteButton.onClick.AddListener(() => Change(s => s.soundMuted = !s.soundMuted));
            musicMuteButton.onClick.AddListener(() => Change(s => s.musicMuted = !s.musicMuted));
            invertButton.onClick.AddListener(() => Change(s => s.invertY = !s.invertY));
            hudButton.onClick.AddListener(() => Change(s => s.showHud = !s.showHud));

            foreach (KeyRow row in keys)
            {
                row.button.onClick.AddListener(() => Rebind(row));
            }
            resetKeysButton.onClick.AddListener(ResetKeys);
        }

        private void OnEnable()
        {
            GameSettings.LoadBindings(Actions); // the Menu has no Player that loaded them
            Refresh();
        }

        private void OnDisable()
        {
            rebinding?.Cancel(); // e.g. Escape went back while a key was waiting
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

            foreach (KeyRow row in keys)
            {
                row.label.text = row.action.action.GetBindingDisplayString(row.bindingIndex);
            }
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

        // Waits for the next key or mouse button. Mouse moves and the scroll wheel don't count.
        private void Rebind(KeyRow row)
        {
            rebinding?.Cancel();
            row.label.text = waitingText;
            rebinding = row
                .action.action.PerformInteractiveRebinding(row.bindingIndex)
                .WithControlsExcluding("<Keyboard>/escape")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .OnMatchWaitForAnother(0.1f) // a key can match more than one control: take the best one
                .OnComplete(_ => EndRebind(saved: true))
                .OnCancel(_ => EndRebind(saved: false))
                .Start();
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
        }

        private void ResetKeys()
        {
            rebinding?.Cancel();
            Actions.RemoveAllBindingOverrides();
            GameSettings.SaveBindings(Actions);
            Refresh();
        }
    }
}
