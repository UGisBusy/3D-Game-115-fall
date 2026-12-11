using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Helper for Sequence Managers.
/// Control the all UI elements in Menu Scene (Main Menu, Save Load Menu, Level Select Menu, Character Select Menu, and Settings Menu).
/// Level Select's Difficulty Button toggles GameDifficulty between Normal and Easy; its label shows the current one,
/// and the Load buttons follow that difficulty's saves.
/// Each Load button shows where it loads, after its own label: the Obstacle level's Checkpoint (flag icon) and the
/// Combat level's Wave (sword icon), with the icons of the Save Load cards (TMP Sprite Asset ProfileIcons).
/// </summary>
public class MenuUIManager : MonoBehaviour
{
    [Header("Main Menu")]
    [SerializeField]
    private GameObject MainMenuPanel;

    [SerializeField]
    private Button PlayButton;

    [SerializeField]
    private Button LoadButton;

    [SerializeField]
    private Button SettingsButton;

    [SerializeField]
    private Button ExitButton;

    [Header("Level Select Menu")]
    [SerializeField]
    private GameObject LevelSelectPanel;

    [SerializeField]
    private Button ObstacleStartButton;

    [SerializeField]
    private Button ObstacleResumeButton;

    [SerializeField]
    private Button CombatStartButton;

    [SerializeField]
    private Button CombatResumeButton;

    [SerializeField]
    private Button LevelSelectBackButton;

    [Tooltip(
        "Toggles Normal / Easy. Its TMP label child is set to Difficulty Label with the difficulty's name."
    )]
    [SerializeField]
    private Button DifficultyButton;

    [Tooltip("{0} = Normal (red) or Easy (green).")]
    [SerializeField]
    private string DifficultyLabel = "Mode: {0}";

    private string obstacleLoadText;
    private string combatLoadText;

    [Header("Character Select Menu")]
    [SerializeField]
    private GameObject CharacterSelectPanel;

    [SerializeField]
    private Button CharacterSelectBackButton;

    [Header("Save Load Menu")]
    [SerializeField]
    private GameObject SaveLoadPanel;

    [SerializeField]
    private Button SaveLoadBackButton;

    // TODO: Save Load UI

    [Header("Settings Menu")]
    [SerializeField]
    private GameObject SettingsPanel;

    [SerializeField]
    private Button SettingsBackButton;

    private void Awake()
    {
        // Main Menu UI elements checks
        if (MainMenuPanel == null)
            throw new System.NullReferenceException("Menu UI Manager has no Main Menu Panel");

        if (PlayButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Play Button");

        if (LoadButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Load Button");

        if (SettingsButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Settings Button");

        if (ExitButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Exit Button");

        // Level Select Menu UI elements checks
        if (LevelSelectPanel == null)
            throw new System.NullReferenceException("Menu UI Manager has no Level Select Panel");

        if (ObstacleStartButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Obstacle Start Button");

        if (ObstacleResumeButton == null)
            throw new System.NullReferenceException(
                "Menu UI Manager has no Obstacle Resume Button"
            );

        if (CombatStartButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Combat Start Button");

        if (CombatResumeButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Combat Resume Button");

        if (LevelSelectBackButton == null)
            throw new System.NullReferenceException(
                "Menu UI Manager has no Level Select Back Button"
            );

        if (DifficultyButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Difficulty Button");

        // Save Load Menu UI elements checks
        if (SaveLoadPanel == null)
            throw new System.NullReferenceException("Menu UI Manager has no Save Load Panel");

        if (SaveLoadBackButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Save Load Back Button");

        // Character Select Menu UI elements checks
        if (CharacterSelectPanel == null)
            throw new System.NullReferenceException(
                "Menu UI Manager has no Character Select Panel"
            );

        if (CharacterSelectBackButton == null)
            throw new System.NullReferenceException(
                "Menu UI Manager has no Character Select Back Button"
            );

        // Settings Menu UI elements checks
        if (SettingsPanel == null)
            throw new System.NullReferenceException("Menu UI Manager has no Settings Panel");

        if (SettingsBackButton == null)
            throw new System.NullReferenceException("Menu UI Manager has no Settings Back Button");

        BindButtons();

        // the labels as set in the scene ("Load"); the save is added after them
        obstacleLoadText = ResumeLabel(ObstacleResumeButton).text;
        combatLoadText = ResumeLabel(CombatResumeButton).text;

        // SequenceManager outlives this scene, so it can't hold a serialized ref to us
        SequenceManager.RegisterMenuUI(this);
    }

    private void OnDestroy()
    {
        SequenceManager.UnregisterMenuUI(this);
    }

    // Buttons live and die with this scene, so listeners are never removed.
    private void BindButtons()
    {
        // Main Menu
        PlayButton.onClick.AddListener(MenuEvents.RaisePlayRequested);
        LoadButton.onClick.AddListener(MenuEvents.RaiseLoadRequested);
        SettingsButton.onClick.AddListener(MenuEvents.RaiseSettingsRequested);
        ExitButton.onClick.AddListener(MenuEvents.RaiseExitRequested);

        // Level Select Menu
        ObstacleStartButton.onClick.AddListener(OnObstacleStartClicked);
        ObstacleResumeButton.onClick.AddListener(OnObstacleResumeClicked);
        CombatStartButton.onClick.AddListener(OnCombatStartClicked);
        CombatResumeButton.onClick.AddListener(OnCombatResumeClicked);
        LevelSelectBackButton.onClick.AddListener(MenuEvents.RaiseBackRequested);
        DifficultyButton.onClick.AddListener(OnDifficultyClicked);

        // Character Select Menu (its cards and Confirm are UISystem.CharacterSelectMenu's)
        CharacterSelectBackButton.onClick.AddListener(MenuEvents.RaiseBackRequested);

        // Save Load Menu
        SaveLoadBackButton.onClick.AddListener(MenuEvents.RaiseBackRequested);

        // Settings Menu
        SettingsBackButton.onClick.AddListener(MenuEvents.RaiseBackRequested);
    }

    private void OnObstacleStartClicked() =>
        MenuEvents.RaiseLevelStartRequested(LevelId.Obstacle, fromCheckpoint: false);

    private void OnObstacleResumeClicked() =>
        MenuEvents.RaiseLevelStartRequested(LevelId.Obstacle, fromCheckpoint: true);

    private void OnCombatStartClicked() =>
        MenuEvents.RaiseLevelStartRequested(LevelId.Combat, fromCheckpoint: false);

    private void OnCombatResumeClicked() =>
        MenuEvents.RaiseLevelStartRequested(LevelId.Combat, fromCheckpoint: true);

    private void OnDifficultyClicked()
    {
        GameDifficulty.Current = GameDifficulty.IsEasy ? Difficulty.Normal : Difficulty.Easy;
        RefreshLevelSelect();
    }

    public void ShowMainMenu() => ShowOnly(MainMenuPanel);

    public void ShowLevelSelect()
    {
        RefreshLevelSelect();
        ShowOnly(LevelSelectPanel);
    }

    private void RefreshLevelSelect()
    {
        // Load needs a save in the selected profile, for the current difficulty
        int checkpoint = SaveSystem.GetCheckpoint(LevelId.Obstacle);
        int wave = SaveSystem.GetCheckpoint(LevelId.Combat); // 0-based
        ObstacleResumeButton.interactable = checkpoint >= 0;
        CombatResumeButton.interactable = wave >= 0;

        // e.g. "Load [flag] 3", "Load [sword] 4" (the Wave to fight, 1-based); nothing saved: 0 (and greyed out above)
        ResumeLabel(ObstacleResumeButton).text =
            $"{obstacleLoadText}  {Icon("Checkpoint")} {Mathf.Max(0, checkpoint)}";
        ResumeLabel(CombatResumeButton).text =
            $"{combatLoadText}  {Icon("Sword")} {(wave < 0 ? 0 : wave + 1)}";

        var label = DifficultyButton.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
            label.text = string.Format(
                DifficultyLabel,
                GameDifficulty.ColoredName(GameDifficulty.Current) // bold, Easy green, Normal red
            );
    }

    private static TMP_Text ResumeLabel(Button button) =>
        button.GetComponentInChildren<TMP_Text>(true);

    private static string Icon(string name) => $"<sprite=\"ProfileIcons\" name=\"{name}\">";

    public void ShowCharacterSelect() => ShowOnly(CharacterSelectPanel);

    public void ShowSaveLoad() => ShowOnly(SaveLoadPanel);

    public void ShowSettings() => ShowOnly(SettingsPanel);

    public void HideAll() => ShowOnly(null);

    private void ShowOnly(GameObject panel)
    {
        SetActive(MainMenuPanel, MainMenuPanel == panel);
        SetActive(LevelSelectPanel, LevelSelectPanel == panel);
        SetActive(SaveLoadPanel, SaveLoadPanel == panel);
        SetActive(CharacterSelectPanel, CharacterSelectPanel == panel);
        SetActive(SettingsPanel, SettingsPanel == panel);
    }

    private static void SetActive(GameObject panel, bool active)
    {
        if (panel != null)
            panel.SetActive(active);
    }
}
