using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Helper for Level Managers.
/// Control the all screen UI in a level scene (Pause Screen, Fail Screen, and Complete Screen).
/// Buttons only raise LevelTransitions / LevelEvents, so this needs no ref to the Level Manager,
/// and the same prefab works in every level scene. Keyboard (ESC / Space) is handled by the Level Manager.
/// On death the Level Manager first fades in the Fail Panel's background (ShowFailFade / SetFailFade), then ShowFail.
/// </summary>
public class LevelUIManager : MonoBehaviour
{
    [Header("Pause Screen")]
    [SerializeField]
    private GameObject PausePanel;

    [SerializeField]
    private Button PauseContinueButton;

    [SerializeField]
    private Button PauseSaveButton;

    [SerializeField]
    private Button PauseMenuButton;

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

    private Graphic failBackground; // the Fail Panel's dark Image
    private float failBackgroundAlpha; // its alpha as set in the scene
    private GameObject[] failContent = System.Array.Empty<GameObject>(); // the menu on top of it

    private void Awake()
    {
        // Pause Screen UI elements checks
        if (PausePanel == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Panel");

        if (PauseContinueButton == null)
            throw new System.NullReferenceException(
                "Level UI Manager has no Pause Continue Button"
            );

        if (PauseSaveButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Save Button");

        if (PauseMenuButton == null)
            throw new System.NullReferenceException("Level UI Manager has no Pause Menu Button");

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

        BindButtons();
        CacheFailFade();

        // nothing is shown until the Level Manager asks
        HideAll();
    }

    // The Fail Panel's own Image is the dark background; its children (title, buttons) are the menu.
    private void CacheFailFade()
    {
        failBackground = FailPanel.GetComponent<Graphic>();
        if (failBackground != null)
            failBackgroundAlpha = failBackground.color.a;

        var content = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in FailPanel.transform)
            if (child.gameObject.activeSelf) // ones hidden in the scene stay hidden
                content.Add(child.gameObject);
        failContent = content.ToArray();
    }

    // Buttons live and die with this scene, so listeners are never removed.
    private void BindButtons()
    {
        // Pause Screen
        PauseContinueButton.onClick.AddListener(LevelTransitions.RaiseContinueRequested);
        PauseSaveButton.onClick.AddListener(LevelEvents.RaiseSaveRequested);
        PauseMenuButton.onClick.AddListener(LevelTransitions.RaiseExitRequested);

        // Fail Screen
        FailRetryButton.onClick.AddListener(LevelTransitions.RaiseRetryRequested);
        FailSaveButton.onClick.AddListener(LevelEvents.RaiseSaveRequested);
        FailMenuButton.onClick.AddListener(LevelTransitions.RaiseExitRequested);

        // Complete Screen
        CompleteMenuButton.onClick.AddListener(LevelTransitions.RaiseExitRequested);
    }

    public void ShowPause() => ShowOnly(PausePanel);

    public float FailFadeDuration => failFadeDuration;

    // Fail Screen without its menu, background fully clear. Then SetFailFade darkens it, ShowFail finishes.
    public void ShowFailFade()
    {
        ShowOnly(FailPanel);
        SetFailContentVisible(false);
        SetFailFade(0f);
    }

    // progress: 0 = clear, 1 = as dark as the Fail Screen.
    public void SetFailFade(float progress)
    {
        if (failBackground == null)
            return;
        Color color = failBackground.color;
        color.a = failBackgroundAlpha * Mathf.Clamp01(progress);
        failBackground.color = color;
    }

    public void ShowFail()
    {
        ShowOnly(FailPanel);
        SetFailContentVisible(true);
        SetFailFade(1f);
    }

    public void ShowComplete() => ShowOnly(CompletePanel);

    public void HideAll() => ShowOnly(null);

    private void ShowOnly(GameObject panel)
    {
        PausePanel.SetActive(PausePanel == panel);
        FailPanel.SetActive(FailPanel == panel);
        CompletePanel.SetActive(CompletePanel == panel);
    }

    private void SetFailContentVisible(bool visible)
    {
        foreach (GameObject content in failContent)
            content.SetActive(visible);
    }
}
