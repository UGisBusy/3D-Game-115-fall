using UISystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Helper for Level Managers.
/// Control the all screen UI in a level scene (Pause Screen, Settings Screen, Fail Screen, and Complete Screen),
/// and the level timer label in the HUD (the Level Manager sends the time with ShowTime).
/// The Pause Screen's Settings Button swaps it for the Settings Screen; its Back Button swaps them back.
/// The Pause Screen's Respawn Button continues the game, then raises LevelEvents.RespawnRequested.
/// The controller's Back (South): Settings Screen -> Pause Screen, Pause Screen -> continue the game.
/// The Settings Screen hides the HUD, as its window is too big to keep clear of it.
/// Buttons only raise LevelTransitions / LevelEvents, so this needs no ref to the Level Manager,
/// and the same prefab works in every level scene. Keyboard (ESC / Space) is handled by the Level Manager.
/// On death / Star pickup the Level Manager first fades in the Fail / Complete Panel's background
/// (ShowFailFade or ShowCompleteFade, then SetFade), then ShowFail / ShowComplete adds the menu.
/// ShowComplete also plays the results board (LevelResultsScreen): each result's grade, then the stars.
/// </summary>
public class LevelUIManager : MonoBehaviour
{
    [Header("Pause Screen")]
    [SerializeField]
    private GameObject PausePanel;

    [SerializeField]
    private Button PauseContinueButton;

    [SerializeField]
    private Button PauseRespawnButton;

    [SerializeField]
    private Button PauseSaveButton;

    [SerializeField]
    private Button PauseSettingsButton;

    [SerializeField]
    private Button PauseMenuButton;

    [Header("Settings Screen")]
    [SerializeField]
    private GameObject SettingsPanel;

    [SerializeField]
    private Button SettingsBackButton;

    [Tooltip("Hidden while the Settings Screen shows. Optional: a level may have no HUD.")]
    [SerializeField]
    private HudVisibility Hud;

    [Header("Fail Screen")]
    [SerializeField]
    private GameObject FailPanel;

    [SerializeField]
    private Button FailRetryButton;

    [SerializeField]
    private Button FailSaveButton;

    [SerializeField]
    private Button FailMenuButton;

    [Tooltip(
        "Seconds the Fail Screen's dark background takes to fade in while the death effect plays, "
            + "before its menu shows. Space skips it."
    )]
    [SerializeField]
    [Min(0f)]
    private float failFadeDuration = 2.5f;

    [Header("Complete Screen")]
    [SerializeField]
    private GameObject CompletePanel;

    [SerializeField]
    private Button CompleteMenuButton;

    [Tooltip(
        "Seconds the Complete Screen's dark background takes to fade in while the Star pickup effect plays, "
            + "before its menu shows. Space skips it."
    )]
    [SerializeField]
    [Min(0f)]
    private float completeFadeDuration = 2f;

    [Tooltip(
        "The results board on the Complete Screen (the level's results, their grades and the stars)."
    )]
    [SerializeField]
    private LevelResultsScreen completeResults;

    [Header("Timer")]
    [Tooltip("The HUD label that shows the level timer (mm:ss.cc).")]
    [SerializeField]
    private Text timerText;

    private ScreenFade failFade;
    private ScreenFade completeFade;
    private ScreenFade activeFade; // the one SetFade changes

    private void Awake()
    {
        // Pause Screen UI elements checks
        if (PausePanel == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Panel");

        if (PauseContinueButton == null)
            throw new System.NullReferenceException(
                "Level UI Manager has no Pause Continue Button"
            );

        if (PauseRespawnButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Respawn Button");

        if (PauseSaveButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Save Button");

        if (PauseSettingsButton == null)
            throw new System.NullReferenceException(
                "Level UI Manager has no Pause Settings Button"
            );

        if (PauseMenuButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Menu Button");

        // Settings Screen UI elements checks
        if (SettingsPanel == null)
            throw new System.NullReferenceException("Level UI Manager has no Settings Panel");

        if (SettingsBackButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Settings Back Button");

        // Fail Screen UI elements checks
        if (FailPanel == null)
            throw new System.NullReferenceException("Level UI Manager has no Fail Panel");

        if (FailRetryButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Fail Retry Button");

        if (FailSaveButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Fail Save Button");

        if (FailMenuButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Fail Menu Button");

        // Complete Screen UI elements checks
        if (CompletePanel == null)
            throw new System.NullReferenceException("Level UI Manager has no Complete Panel");

        if (CompleteMenuButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Complete Menu Button");

        if (completeResults == null)
            throw new System.NullReferenceException("Level UI Manager has no Complete Results");

        if (timerText == null)
            throw new System.NullReferenceException("Level UI Manager has no Timer Text");

        BindButtons();
        failFade = new ScreenFade(FailPanel);
        completeFade = new ScreenFade(CompletePanel);

        ShowTime(0f);

        // nothing is shown until the Level Manager asks
        HideAll();
    }

    // Buttons live and die with this scene, so listeners are never removed.
    private void BindButtons()
    {
        // Pause Screen
        PauseContinueButton.onClick.AddListener(LevelTransitions.RaiseContinueRequested);
        PauseRespawnButton.onClick.AddListener(Respawn);
        PauseSaveButton.onClick.AddListener(LevelEvents.RaiseSaveRequested);
        PauseSettingsButton.onClick.AddListener(ShowSettings);
        PauseMenuButton.onClick.AddListener(LevelTransitions.RaiseExitRequested);

        // Settings Screen (still in the Level Manager's Pause state, so ESC continues the game from here too)
        SettingsBackButton.onClick.AddListener(ShowPause);

        // Fail Screen
        FailRetryButton.onClick.AddListener(LevelTransitions.RaiseRetryRequested);
        FailSaveButton.onClick.AddListener(LevelEvents.RaiseSaveRequested);
        FailMenuButton.onClick.AddListener(LevelTransitions.RaiseExitRequested);

        // Complete Screen
        CompleteMenuButton.onClick.AddListener(LevelTransitions.RaiseExitRequested);
    }

    public void ShowPause() => ShowOnly(PausePanel);

    private void ShowSettings() => ShowOnly(SettingsPanel);

    // Back to playing first (the Level Manager only respawns in Play), then respawn.
    private void Respawn()
    {
        LevelTransitions.RaiseContinueRequested();
        LevelEvents.RaiseRespawnRequested();
    }

    public float FailFadeDuration => failFadeDuration;

    public float CompleteFadeDuration => completeFadeDuration;

    // Fail / Complete Screen without its menu, background fully clear. Then SetFade darkens it,
    // ShowFail / ShowComplete finishes.
    public void ShowFailFade() => StartFade(FailPanel, failFade);

    public void ShowCompleteFade() => StartFade(CompletePanel, completeFade);

    // progress: 0 = clear, 1 = as dark as the screen being faded in.
    public void SetFade(float progress) => activeFade?.SetProgress(progress);

    public void ShowFail() => ShowFull(FailPanel, failFade);

    // results: the level's results, top to bottom as the board's rows; their reveal starts now.
    public void ShowComplete(LevelResult[] results)
    {
        ShowFull(CompletePanel, completeFade);
        completeResults.Play(results);
    }

    // Space on the Complete Screen: true if it skipped the results reveal to its end
    // (then the same press must not also leave the screen).
    public bool SkipCompleteResults()
    {
        if (!completeResults.IsPlaying)
            return false;
        completeResults.Skip();
        return true;
    }

    public void HideAll() => ShowOnly(null);

    // Controller Back. Keyboard ESC is the Level Manager's Pause (continues from both screens).
    private void Update()
    {
        Gamepad pad = Gamepad.current;
        if (
            pad == null
            || !pad.buttonSouth.wasPressedThisFrame
            || SettingsMenu.IsRebinding
            || MenuFocus.ConsumesBack // it stopped adjusting a slider
        )
            return;
        if (SettingsPanel.activeSelf)
            ShowPause();
        else if (PausePanel.activeSelf)
            LevelTransitions.RaiseContinueRequested();
    }

    private void OnDestroy() => MenuFocus.WaitForNavigation = false; // back in the Main Menu

    // ---------------- Timer ----------------

    public void ShowTime(float seconds) => timerText.text = FormatTime(seconds);

    // mm:ss.cc, minutes keep counting past 59
    public static string FormatTime(float seconds)
    {
        int centiseconds = Mathf.FloorToInt(Mathf.Max(0f, seconds) * 100f);
        return $"{centiseconds / 6000:00}:{centiseconds / 100 % 60:00}.{centiseconds % 100:00}";
    }

    private void StartFade(GameObject panel, ScreenFade fade)
    {
        ShowOnly(panel);
        activeFade = fade;
        fade.SetContentVisible(false);
        fade.SetProgress(0f);
    }

    private void ShowFull(GameObject panel, ScreenFade fade)
    {
        ShowOnly(panel);
        activeFade = null;
        fade.SetContentVisible(true);
        fade.SetProgress(1f);
    }

    private void ShowOnly(GameObject panel)
    {
        // Controller: Fail and Complete keep South for their Confirm until the D-pad / stick picks a button.
        MenuFocus.WaitForNavigation = panel == FailPanel || panel == CompletePanel;

        PausePanel.SetActive(PausePanel == panel);
        SettingsPanel.SetActive(SettingsPanel == panel);
        FailPanel.SetActive(FailPanel == panel);
        CompletePanel.SetActive(CompletePanel == panel);

        if (Hud != null) // also when the scene unloads and the HUD is already gone
            Hud.SetCovered(SettingsPanel == panel);
    }

    /// <summary>
    /// A screen whose own Image is the dark background and whose children (title, buttons) are the menu,
    /// so the background can fade in first and the menu show after.
    /// </summary>
    private class ScreenFade
    {
        private readonly Graphic background;
        private readonly float backgroundAlpha; // as set in the scene
        private readonly GameObject[] content;

        public ScreenFade(GameObject panel)
        {
            background = panel.GetComponent<Graphic>();
            if (background != null)
                backgroundAlpha = background.color.a;

            var list = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in panel.transform)
                if (child.gameObject.activeSelf) // ones hidden in the scene stay hidden
                    list.Add(child.gameObject);
            content = list.ToArray();
        }

        public void SetProgress(float progress)
        {
            if (background == null)
                return;
            Color color = background.color;
            color.a = backgroundAlpha * Mathf.Clamp01(progress);
            background.color = color;
        }

        public void SetContentVisible(bool visible)
        {
            foreach (GameObject child in content)
                child.SetActive(visible);
        }
    }
}
