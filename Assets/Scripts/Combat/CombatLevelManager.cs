using PlayerSystem;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Combat level flow (template, see Docs/features.md "Level Manager" and "Combat level").
///
/// States (all event-driven through Links):
///   Start    --StartFinished-->     Play      init level, spawn Player at center
///   Play     --PauseRequested-->    Pause     ESC
///   Play     --Failed-->            Dying     Player died: the screen darkens while the death effect plays
///   Play     --Completed-->         Completing Star collected: the screen darkens while the Star effect plays
///   Dying    --DeathFinished-->     Fail      fade done, or Space skips it
///   Completing --CompletingFinished--> Complete fade done, or Space skips it
///   Pause    --ContinueRequested--> Play      ESC or Continue Button
///                                             Respawn Button too, then in Play it restarts the current Wave
///                                             (LevelEvents.RespawnRequested: like Retry, without a death)
///   Pause    --ExitRequested-->     Exit      Back To Menu Button
///   Fail     --RetryRequested-->    Play      Space or Retry Button
///   Fail     --ExitRequested-->     Exit      Back To Menu Button
///   Complete --ExitRequested-->     Exit      Space or Back To Menu Button
/// Pause / Fail Save Button: LevelEvents.SaveRequested (no state change).
/// Level timer: runs only in Play, so it stops while paused, dying / dead and completing / complete.
/// Retry keeps it running; it starts at 0 from the beginning, at the saved time on Load. Save stores it.
/// Results on the Complete Screen, each graded A to D (see the Results header): time, damage taken,
/// missed shots (fireballs that hit no Enemy or shield), respawns (deaths + Respawn Button).
/// The counts go on like the timer:
/// Retry keeps them, Save stores them, Load goes on from the saved ones, Start resets them.
///
/// Waves (run in Play): read from the WaveSet (Waves File); EnemySpawner places the enemies.
/// One Wave at a time. When it is cleared (nothing alive, no group waiting), wait waveBreak sec, then start the next.
/// After the last Wave is cleared, the Star spawns.
/// Retry: clear Enemies, spawn Player at center, restart the failed Wave after firstWaveDelay sec.
/// Collectible Spots clear themselves on PlayerEvents.Spawned (level start and retry).
/// </summary>
public class CombatLevelManager : MonoBehaviour, ILevelManager
{
    [Header("References")]
    [SerializeField]
    private Player player;

    [SerializeField]
    private Transform playerSpawnPoint;

    [SerializeField]
    private EnemySpawner enemySpawner;

    [SerializeField]
    private Collectible starPrefab;

    [SerializeField]
    private Transform starSpawnPoint; // usually the center

    [SerializeField]
    private LevelUIManager levelUI; // Pause / Fail / Complete screens

    [Header("Input")]
    [SerializeField]
    private InputActionReference pauseAction; // Level/Pause (Escape)

    [SerializeField]
    private InputActionReference confirmAction; // Level/Confirm (Space)

    [Header("Waves")]
    [SerializeField]
    private WaveSet waveSet; // the Waves File

    [SerializeField]
    private float firstWaveDelay = 3f; // seconds after level start / retry before the Wave starts

    [SerializeField]
    private float waveBreak = 5f; // seconds between a cleared Wave and the next one

    [Header("Results (Complete Screen)")]
    [Tooltip("Level time in seconds.")]
    [SerializeField]
    private GradeScale timeGrades = new(150f, 210f, 300f);

    [Tooltip("HP lost to Enemies.")]
    [SerializeField]
    private GradeScale damageGrades = new(0f, 2f, 4f);

    [Tooltip("Fireballs that hit no Enemy or shield (a wall, the floor, or nothing).")]
    [SerializeField]
    private GradeScale missedShotGrades = new(2f, 5f, 10f);

    [Tooltip("Deaths plus Pause Screen Respawns.")]
    [SerializeField]
    private GradeScale respawnGrades = new(0f, 1f, 3f);

    [Header("Debug")]
    [SerializeField]
    private string currentStateName;

    [SerializeField]
    private int debugWave; // 1-based, for display

    [SerializeField]
    private int debugEnemies;

    [SerializeField]
    private int testCheckpoint; // start Wave (0-based), only used when this scene is played directly

    private StateMachine stateMachine;
    private TickState startState,
        playState,
        pauseState,
        dyingState,
        completingState,
        failState,
        completeState,
        exitState;

    // ---- Wave progress ----
    private int startWave; // 0-based; set by StartLevel from the checkpoint number
    private int currentWave; // 0-based; only goes up when a Wave is cleared
    private bool waveActive;
    private bool allWavesCleared;
    private float waveTimer;

    // ---- Level timer (seconds), only runs in Play ----
    private float levelTime;

    // ---- Results (Complete Screen) ----
    private int damageTaken;
    private int missedShots;
    private int respawns; // deaths + Respawn Button

    // ---- Dying / Completing screen fade ----
    private float fadeTime;
    private int fadeStartFrame;

    private void Awake()
    {
        if (levelUI == null)
            throw new System.NullReferenceException("Combat Level Manager has no Level UI Manager");

        BuildStateMachine();
        SequenceManager.RegisterLevelManager(this);
    }

    private void OnEnable()
    {
        SetActionEnabled(pauseAction, true);
        SetActionEnabled(confirmAction, true);
        PlayerEvents.Hurt += OnPlayerHurt;
        CombatEvents.ProjectileMissed += OnProjectileMissed;
    }

    private void OnDisable()
    {
        SetActionEnabled(pauseAction, false);
        SetActionEnabled(confirmAction, false);
        PlayerEvents.Hurt -= OnPlayerHurt;
        CombatEvents.ProjectileMissed -= OnProjectileMissed;
    }

    private void OnPlayerHurt(HitInfo hit) => damageTaken += hit.Damage;

    private void OnProjectileMissed() => missedShots++;

    private void Start()
    {
        // Normally SequenceManager calls StartLevel. Without it (scene played directly
        // in the editor) start on our own so the level can still be tested alone.
        if (!SequenceManager.IsRunning)
            StartLevel(testCheckpoint, 0f, default);
    }

    // Called by SequenceManager once the scene finished loading (spec: Start State).
    // checkpoint = Wave to start at (0-based), 0 = from the beginning.
    // time = the level timer to start from (0 from the beginning, the saved time on Load).
    // stats = the results' counts to start from (all 0 from the beginning, the saved ones on Load).
    public void StartLevel(int checkpoint, float time, RunStats stats)
    {
        startWave = ClampWave(checkpoint);
        levelTime = Mathf.Max(0f, time);
        damageTaken = Mathf.Max(0, stats.damageTaken);
        missedShots = Mathf.Max(0, stats.missedShots);
        respawns = Mathf.Max(0, stats.respawns);
        stateMachine.EnterState(startState);
    }

    private int ClampWave(int wave)
    {
        int lastWave = Mathf.Max(TotalWaves - 1, 0);
        if (wave >= 0 && wave <= lastWave)
            return wave;

        Debug.LogWarning(
            $"{nameof(CombatLevelManager)}: checkpoint {wave} is not a Wave (0..{lastWave}), clamped"
        );
        return Mathf.Clamp(wave, 0, lastWave);
    }

    private void Update()
    {
        stateMachine.Tick(Time.deltaTime);
    }

    private void OnDestroy()
    {
        SequenceManager.UnregisterLevelManager(this);
        stateMachine?.ExitState(); // runs exit actions: unsubscribes events, restores time scale and input
        Time.timeScale = 1f;
    }

    private void BuildStateMachine()
    {
        startState = new TickState(
            "Start",
            OnStartEnter,
            tick: _ => LevelTransitions.RaiseStartFinished()
        );
        playState = new TickState("Play", OnPlayEnter, OnPlayExit, PlayTick);
        pauseState = new TickState("Pause", OnPauseEnter, OnPauseExit, PauseTick);
        dyingState = new TickState("Dying", OnDyingEnter, tick: DyingTick);
        completingState = new TickState("Completing", OnCompletingEnter, tick: CompletingTick);
        failState = new TickState("Fail", OnFailEnter, OnFailExit, FailTick);
        completeState = new TickState("Complete", OnCompleteEnter, OnCompleteExit, CompleteTick);
        exitState = new TickState("Exit", OnExitEnter);

        startState.AddLink(new Link(playState, LevelTransitions.StartFinishedWrapper));

        playState.AddLink(new Link(pauseState, LevelTransitions.PauseRequestedWrapper));
        playState.AddLink(new Link(dyingState, LevelTransitions.FailedWrapper));
        playState.AddLink(new Link(completingState, LevelTransitions.CompletedWrapper));

        pauseState.AddLink(new Link(playState, LevelTransitions.ContinueRequestedWrapper));
        pauseState.AddLink(new Link(exitState, LevelTransitions.ExitRequestedWrapper));

        dyingState.AddLink(new Link(failState, LevelTransitions.DeathFinishedWrapper));
        completingState.AddLink(
            new Link(completeState, LevelTransitions.CompletingFinishedWrapper)
        );

        failState.AddLink(new Link(playState, LevelTransitions.RetryRequestedWrapper));
        failState.AddLink(new Link(exitState, LevelTransitions.ExitRequestedWrapper));

        completeState.AddLink(new Link(exitState, LevelTransitions.ExitRequestedWrapper));

        stateMachine = new StateMachine(state => currentStateName = state.Name);
    }

    // ---------------- Start ----------------

    private void OnStartEnter()
    {
        currentWave = startWave;
        waveActive = false;
        allWavesCleared = false;
        waveTimer = firstWaveDelay;
        levelUI.ShowTime(levelTime);
        SpawnPlayer();
    }

    // ---------------- Play ----------------

    private void OnPlayEnter()
    {
        // Runs again when continuing from Pause / retrying from Fail, so only subscribe here; no resets.
        PlayerEvents.Died += OnPlayerDied;
        LevelEvents.Collected += OnCollected;
        LevelEvents.RespawnRequested += OnRespawnRequested;
    }

    private void OnPlayExit()
    {
        PlayerEvents.Died -= OnPlayerDied;
        LevelEvents.Collected -= OnCollected;
        LevelEvents.RespawnRequested -= OnRespawnRequested;
    }

    // Pause Screen's Respawn Button: like Retry, without a death. Enemies cleared, Player at the center
    // with full HP and Fireballs, the current Wave starts again.
    private void OnRespawnRequested()
    {
        respawns++;
        RestartCurrentWave();
    }

    private void PlayTick(float dt)
    {
        levelTime += dt;
        levelUI.ShowTime(levelTime);

        if (PausePressed())
        {
            LevelTransitions.RaisePauseRequested();
            return;
        }

        UpdateWaves(dt);
        debugWave = currentWave + 1;
        debugEnemies = enemySpawner != null ? enemySpawner.AliveCount : 0;
    }

    // Dying darkens the screen while the death effect plays, then the Fail Screen freezes the level.
    // Counted now (not on Retry), so a save from the Fail Screen already has it.
    private void OnPlayerDied()
    {
        respawns++;
        LevelTransitions.RaiseFailed();
    }

    private void OnCollected(Collectible collectible)
    {
        if (collectible.Type == CollectibleType.Star)
            LevelTransitions.RaiseCompleted();
    }

    // ---------------- Pause ----------------

    private void OnPauseEnter()
    {
        Time.timeScale = 0f;
        SetPlayerInputEnabled(false);
        LevelEvents.SaveRequested += OnSaveRequested; // saving is allowed in Pause and Fail only
        levelUI.ShowPause();
    }

    private void OnPauseExit()
    {
        LevelEvents.SaveRequested -= OnSaveRequested;
        Time.timeScale = 1f;
        SetPlayerInputEnabled(true);
        HideScreens();
    }

    private void PauseTick(float dt)
    {
        if (PausePressed())
            LevelTransitions.RaiseContinueRequested();
    }

    // ---------------- Dying ----------------

    private void OnDyingEnter()
    {
        // The world keeps running, but the Player can't act. Input off also stops Space (jump) from
        // reaching the dead Player.
        SetPlayerInputEnabled(false);
        // The dead Player stops where it died instead of falling; spawning resets the Motor, so Retry unfreezes it.
        if (player != null)
            player.Motor.SetFrozen(true);
        StartScreenFade();
        levelUI.ShowFailFade();
    }

    private void DyingTick(float dt)
    {
        if (TickScreenFade(dt, levelUI.FailFadeDuration))
            LevelTransitions.RaiseDeathFinished();
    }

    // ---------------- Completing ----------------

    private void OnCompletingEnter()
    {
        // The world keeps running while the Star effect plays; the Player can't act anymore
        // and stops where it touched the Star.
        SetPlayerInputEnabled(false);
        if (player != null)
            player.Motor.SetFrozen(true);
        StartScreenFade();
        levelUI.ShowCompleteFade();
    }

    private void CompletingTick(float dt)
    {
        if (TickScreenFade(dt, levelUI.CompleteFadeDuration))
            LevelTransitions.RaiseCompletingFinished();
    }

    // ---------------- Screen fade (Dying / Completing) ----------------

    private void StartScreenFade()
    {
        fadeTime = 0f;
        fadeStartFrame = Time.frameCount;
    }

    // Darkens the screen being faded in. True when it is done, or Space skips it
    // (not a press from the frame the fade started in).
    private bool TickScreenFade(float dt, float duration)
    {
        fadeTime += dt;
        levelUI.SetFade(duration > 0f ? fadeTime / duration : 1f);
        bool skipped = Time.frameCount != fadeStartFrame && ConfirmPressed();
        return skipped || fadeTime >= duration;
    }

    // ---------------- Fail ----------------

    private void OnFailEnter()
    {
        Time.timeScale = 0f;
        SetPlayerInputEnabled(false);

        // Only listen while in Fail, so a stray Retry can't respawn mid-fight.
        // The Fail -> Play Link subscribed first, so this runs after Fail exit restored time and input.
        LevelTransitions.RetryRequested += OnRetryRequested;
        LevelEvents.SaveRequested += OnSaveRequested;
        levelUI.ShowFail();
        Debug.Log("Combat level failed");
    }

    private void OnFailExit()
    {
        LevelTransitions.RetryRequested -= OnRetryRequested;
        LevelEvents.SaveRequested -= OnSaveRequested;
        Time.timeScale = 1f;
        SetPlayerInputEnabled(true);
        HideScreens();
    }

    private void FailTick(float dt)
    {
        // Fail Screen: Space retries.
        if (ConfirmPressed())
            LevelTransitions.RaiseRetryRequested();
    }

    private void OnRetryRequested() => RestartCurrentWave();

    // ---------------- Complete ----------------

    private void OnCompleteEnter()
    {
        // Freeze the world (enemies, collectible spots, fireballs) behind the Level Complete Screen.
        Time.timeScale = 0f;
        SetPlayerInputEnabled(false);
        levelUI.ShowComplete(Results());
        Debug.Log("Combat level complete");
    }

    private void OnCompleteExit()
    {
        Time.timeScale = 1f;
        SetPlayerInputEnabled(true);
        HideScreens();
    }

    private void CompleteTick(float dt)
    {
        // Space: skip the results reveal, then go back to the Main Menu.
        if (ConfirmPressed() && !levelUI.SkipCompleteResults())
            LevelTransitions.RaiseExitRequested();
    }

    // The Complete Screen's rows, top to bottom: time, damage taken, missed shots, respawns.
    private LevelResult[] Results() =>
        new[]
        {
            timeGrades.Result(levelTime, isTime: true),
            damageGrades.Result(damageTaken),
            missedShotGrades.Result(missedShots),
            respawnGrades.Result(respawns),
        };

    // ---------------- Save ----------------

    // Save Button on Pause / Fail Screen. Checkpoint = current Wave (the failed one when in Fail),
    // with the level timer (stopped while on these screens) and the results' counts.
    private void OnSaveRequested()
    {
        // The Wave in progress (the one to fight again on Load); after the last Wave, the last one.
        int checkpoint = Mathf.Clamp(currentWave, 0, Mathf.Max(TotalWaves - 1, 0));
        var stats = new RunStats
        {
            damageTaken = damageTaken,
            missedShots = missedShots,
            respawns = respawns,
        };
        SaveSystem.SaveCheckpoint(LevelId.Combat, checkpoint, levelTime, stats);
        Debug.Log(
            $"Saved combat level at Wave {checkpoint + 1}, time {LevelUIManager.FormatTime(levelTime)}, "
                + $"damage {damageTaken}, missed shots {missedShots}, respawns {respawns} (profile {SaveSystem.SelectedProfile + 1})"
        );
    }

    // ---------------- Exit ----------------

    private void OnExitEnter()
    {
        Time.timeScale = 1f;
        Debug.Log("Exit combat level");

        // SequenceManager unloads this scene and goes to Main Menu.
        LevelEvents.RaiseExited();
    }

    // ---------------- Waves ----------------

    private void UpdateWaves(float dt)
    {
        if (allWavesCleared)
            return;

        if (waveActive)
        {
            if (enemySpawner != null && !enemySpawner.IsWaveDone)
                return;

            // Wave cleared.
            waveActive = false;
            CombatEvents.RaiseWaveCleared(currentWave, TotalWaves);
            currentWave++;
            if (currentWave >= TotalWaves)
            {
                allWavesCleared = true;
                SpawnStar();
                return;
            }
            waveTimer = waveBreak;
            return;
        }

        // Start the Wave the spawner's warning time early: its groups wait that long (indicator on) before they
        // appear, so they still appear when the timer runs out.
        waveTimer -= dt;
        float warning = enemySpawner != null ? enemySpawner.WarningTime : 0f;
        if (waveTimer <= warning)
            StartWave(currentWave);
    }

    private int TotalWaves => waveSet != null ? waveSet.Waves.Count : 0;

    private void StartWave(int index)
    {
        if (index >= TotalWaves)
        {
            // No Waves File (or it is empty): nothing to fight.
            Debug.LogWarning(
                $"{nameof(CombatLevelManager)}: no Wave {index + 1} in the Waves File"
            );
            allWavesCleared = true;
            SpawnStar();
            return;
        }

        waveActive = true;
        Debug.Log($"Wave {index + 1}/{TotalWaves} start");
        CombatEvents.RaiseWaveStarted(index, TotalWaves);
        if (enemySpawner != null)
            enemySpawner.SpawnWave(waveSet.Waves[index]);
    }

    private void SpawnStar()
    {
        Debug.Log("All waves cleared");
        if (starPrefab == null)
            return;

        Transform point = starSpawnPoint != null ? starSpawnPoint : playerSpawnPoint;
        Vector3 position = point != null ? point.position : transform.position;
        Instantiate(starPrefab, position, Quaternion.identity);
        CombatEvents.RaiseAllWavesCleared(position);
    }

    // ---------------- Helpers ----------------

    private void RestartCurrentWave()
    {
        if (enemySpawner != null)
            enemySpawner.ClearAll();

        // Player.Spawn raises PlayerEvents.Spawned: every CollectibleSpot removes its item and
        // restarts its timer, and every fireball (Arrow) in flight is removed.
        SpawnPlayer();

        // Same currentWave again (the failed one); it only goes up when a Wave is cleared.
        if (!allWavesCleared)
        {
            waveActive = false;
            waveTimer = firstWaveDelay;
        }
    }

    private void SpawnPlayer()
    {
        if (player == null || playerSpawnPoint == null)
        {
            Debug.LogWarning($"{nameof(CombatLevelManager)}: Player or Player Spawn Point not set");
            return;
        }
        player.Spawn(playerSpawnPoint.position, playerSpawnPoint.rotation);
    }

    private bool PausePressed() => WasPressed(pauseAction);

    // Space / the controller's South. Not when the controller has a button selected: then South presses
    // that button instead (UI Submit).
    private bool ConfirmPressed() =>
        WasPressed(confirmAction) && !UISystem.MenuFocus.IsUiPress(confirmAction.action);

    private static bool WasPressed(InputActionReference reference) =>
        reference != null && reference.action.WasPressedThisFrame();

    private static void SetActionEnabled(InputActionReference reference, bool enabled)
    {
        if (reference == null)
            return;
        if (enabled)
            reference.action.Enable();
        else
            reference.action.Disable();
    }

    private void SetPlayerInputEnabled(bool enabled)
    {
        if (player != null)
            player.Input.SetEnabled(enabled);
    }

    // State exits also run from OnDestroy, where the UI may already be destroyed (scene unload).
    private void HideScreens()
    {
        if (levelUI != null)
            levelUI.HideAll();
    }
}
