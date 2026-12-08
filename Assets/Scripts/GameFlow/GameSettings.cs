using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The player's settings. Same for every profile, kept as JSON in PlayerPrefs:
///   Sound  -> volume and mute of every sound effect (AudioListener.volume)
///   Music  -> volume and mute of the music (EffectSystem.MusicPlayer, which ignores AudioListener.volume)
///   Camera -> mouse sensitivity (multiplies OrbitCamera's own) and invert Y
///   HUD    -> shown or hidden (UISystem.HudVisibility)
///   Dash   -> dash toward the camera's forward (default) or the character's front (PlayerSystem.DashState)
///   Keys   -> the Player's rebound keys (UISystem.SettingsMenu rebinds them, PlayerInputReader loads them)
/// Change Current, then call Save: it applies the Sound volume and raises Changed.
/// </summary>
public static class GameSettings
{
    private const string Key = "Settings"; // PlayerPrefs key for the JSON of the settings.

    [Serializable]
    public class Values
    {
        public float soundVolume = 1f;
        public bool soundMuted;
        public float musicVolume = 0.6f;
        public bool musicMuted;
        public float mouseSensitivity = 1f;
        public bool invertY;
        public bool showHud = true;
        public bool dashTowardFacing; // false = toward the camera's forward, true = the character's front
        public string bindings = ""; // InputActionAsset.SaveBindingOverridesAsJson
    }

    public static event Action Changed;

    public static Values Current { get; private set; }

    // What the sliders really give: 0 while muted.
    public static float SoundLevel => Level(Current.soundVolume, Current.soundMuted);
    public static float MusicLevel => Level(Current.musicVolume, Current.musicMuted);

    private static float Level(float volume, bool muted)
    {
        if (muted)
        {
            return 0f;
        }

        return volume;
    }

    // Before the first scene, so its sounds already play at the saved volume.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load() // load the settings.
    {
        Current = JsonUtility.FromJson<Values>(PlayerPrefs.GetString(Key, "{}"));
        AudioListener.volume = SoundLevel;
    }

    public static void Save() // save the settings.
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Current));
        AudioListener.volume = SoundLevel;
        Changed?.Invoke();
    }

    // The rebound keys onto the asset's actions.
    public static void LoadBindings(InputActionAsset actions)
    {
        actions.LoadBindingOverridesFromJson(Current.bindings);
    }

    public static void SaveBindings(InputActionAsset actions)
    {
        Current.bindings = actions.SaveBindingOverridesAsJson();
        Save();
    }
}
