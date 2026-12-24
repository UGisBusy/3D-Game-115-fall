using System.Collections.Generic;
using EffectSystem;
using LevelSystem;
using PlayerSystem;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObstacleLevel
{
    /// <summary>
    /// Obstacle level flow. States (event-driven through Links):
    ///   Start    --StartFinished-->     Play      spawn the Player at the start Checkpoint
    ///   Play     --PauseRequested-->    Pause     ESC
    ///   Play     --Failed-->            Dying     Player died: the screen darkens while the death effect plays
    ///   Play     --Completed-->         Completing Star collected: the screen darkens while the Star effect plays
    ///   Dying    --DeathFinished-->     Fail      fade done, or Space skips it
    ///   Completing --CompletingFinished--> Complete fade done, or Space skips it
    ///   Pause    --ContinueRequested--> Play      ESC or Continue Button
    ///                                             Respawn Button too, then in Play it respawns the Player at the
    ///                                             active Checkpoint (LevelEvents.RespawnRequested, no death)
    ///   Pause    --ExitRequested-->     Exit      Back To Menu Button
    ///   Fail     --RetryRequested-->    Play      Space or Retry Button: respawn at the active Checkpoint
    ///   Fail     --ExitRequested-->     Exit      Back To Menu Button
    ///   Complete --ExitRequested-->     Exit      Space or Back To Menu Button
    /// Pause / Fail Save Button: LevelEvents.SaveRequested (no state change). Saves the active Checkpoint,
    /// the level timer and the results' counts (damage taken, respawns), the collected Crystals, the broken Breakable Walls and
    /// which box holds each Pressure Plate down, into the current difficulty's saves (SaveSystem.Current);
    /// Load (SequenceManager.FromSave) restores them: that box is put back on its plate (so its Gate is open), every
    /// other box is at its start.
    /// Level timer: runs only in Play, so it stops while paused, dying / dead and completing / complete.
    /// It is also the time of day: the Day Night Cycle follows it (so a loaded game has the same sky).
    /// Respawning keeps it running; it starts at the time given to StartLevel (0 from the beginning, the saved time on Load).
    /// Results on the Complete Screen, each graded A to D (see the Results header): time, damage taken
    /// (from traps only: falling into the Death Zone is not damage), respawns (deaths, falls included,
    /// + Respawn Button). The counts go on like the timer: respawning keeps them, Save stores them, StartLevel starts them from
    /// the given stats (0 from the beginning, the saved ones on Load).
    /// Pause, Fail and Complete show their screen (LevelUIManager), freeze time and sound, and turn the
    /// Player's input off, which also shows the cursor (PlayerInputReader -> CursorControl).
    /// Exit raises LevelEvents.Exited: SequenceManager goes back to the Main Menu.
    /// Owns the Crystal count: the Star stays hidden until every Crystal is collected.
    /// When it appears, the sky changes to starSky, so the Player knows from anywhere in the level,
    /// and stays that way: the day and night cycle stops.
    /// Respawning is owned by SpawnManager.
    /// Where the Player starts:
    ///  - Launched from the Menu: SequenceManager calls StartLevel(x, time, stats) (ILevelManager): checkpoints[x], 0 = level start.
    ///  - Load gives the saved Checkpoint.
    ///  - Scene played directly in the editor: testCheckpoint (empty = checkpoints[0]), timer from 0.
    /// </summary>
    public class ObstacleLevelManager : MonoBehaviour, ILevelManager
    {
        [SerializeField]
        private Player player;

        [SerializeField]
        private SpawnManager spawnManager;

        [SerializeField]
        private InputActionReference pauseAction; // Level/Pause (Escape)

        [SerializeField]
        private InputActionReference confirmAction; // Level/Confirm (Space)

        [SerializeField]
        private LevelUIManager levelUI; // Pause / Fail / Complete screens

        [SerializeField]
        private Checkpoint[] checkpoints = new Checkpoint[0];

        [Tooltip(
            "Every Crystal in the level. The save keeps which ones are collected by their index here."
        )]
        [SerializeField]
        private Collectible[] crystals = new Collectible[0];

        [Tooltip(
            "Every Breakable Wall in the level. The save keeps which ones are broken by their index here."
        )]
        [SerializeField]
        private BreakableWall[] breakableWalls = new BreakableWall[0];

        [Tooltip(
            "Every Crate and Boulder in the level. The save names the box on each plate by its index here."
        )]
        [SerializeField]
        private PushableBox[] boxes = new PushableBox[0];

        [Tooltip(
            "Every Pressure Plate in the level. The save keeps, for each, which box holds it down; Load puts it back."
        )]
        [SerializeField]
        private PressurePlate[] plates = new PressurePlate[0];

        [Tooltip("The Star in the scene. Hidden until every Crystal is collected.")]
        [SerializeField]
        private GameObject star;

        [Tooltip(
            "The sky after every Crystal is collected, so the Player sees the Star has appeared."
        )]
        [SerializeField]
        private Material starSky;

        [Tooltip(
            "Plays on the Star when it appears. Its fireworks loop, so they still show when the Player gets there."
        )]
        [SerializeField]
        private Effect starAppearedEffect;

        [Header("Results (Complete Screen)")]
        [Tooltip("Level time in seconds.")]
        [SerializeField]
        private GradeScale timeGrades = new(240f, 360f, 540f);

        [Tooltip("HP lost to traps (falls don't count).")]
        [SerializeField]
        private GradeScale damageGrades = new(0f, 2f, 4f);

        [Tooltip("Deaths (falls into the Death Zone too) plus Pause Screen Respawns.")]
        [SerializeField]
        private GradeScale respawnGrades = new(0f, 1f, 3f);

        [Tooltip("The day and night cycle on the sun. It stops when the Star appears.")]
        [SerializeField]
        private DayNightCycle dayNightCycle;

        [Header("Debug")]
        [SerializeField]
        private string currentStateName;

        [SerializeField]
        private Checkpoint testCheckpoint;

        private Checkpoint spawnCheckpoint; // where this run starts
        private int activeCheckpoint; // checkpoints index of the active Checkpoint, -1 = not in the list

        private float levelTime; // level timer (seconds), only runs in Play

        // results (Complete Screen)
        private int damageTaken;
        private int respawns; // deaths + Respawn Button

        private int crystalCollected;

        private float fadeTime;
        private int fadeStartFrame;

        private StateMachine stateMachine;
        private TickState startState,
            playState,
            pauseState,
            dyingState,
            completingState,
            failState,
            completeState,
            exitState;

        private void Awake()
        {
            if (levelUI == null)
                throw new System.NullReferenceException(
                    "Obstacle Level Manager has no Level UI Manager"
                );

            if (confirmAction == null)
                throw new System.NullReferenceException(
                    "Obstacle Level Manager has no Confirm Action"
                );

            if (checkpoints.Length == 0)
                throw new System.NullReferenceException(
                    "Obstacle Level Manager has no Checkpoints"
                );

            CheckFilled(checkpoints, "Checkpoint");
            CheckFilled(crystals, "Crystal");
            CheckFilled(breakableWalls, "Breakable Wall");
            CheckFilled(boxes, "Box");
            CheckFilled(plates, "Pressure Plate");

            BuildStateMachine();
            SequenceManager.RegisterLevelManager(this);
        }

        // Save and Load go by the lists' indices, so every element must be set.
        private static void CheckFilled<T>(T[] list, string name)
            where T : Object
        {
            for (int i = 0; i < list.Length; i++)
                if (list[i] == null)
                    throw new System.NullReferenceException(
                        $"Obstacle Level Manager has no {name} at element {i}"
                    );
        }

        private void OnEnable()
        {
            pauseAction.action.Enable();
            confirmAction.action.Enable();
            LevelEvents.CheckpointActivated += OnCheckpointActivated;
            PlayerEvents.Hurt += OnPlayerHurt;
        }

        private void OnDisable()
        {
            pauseAction.action.Disable();
            confirmAction.action.Disable();
            LevelEvents.CheckpointActivated -= OnCheckpointActivated;
            PlayerEvents.Hurt -= OnPlayerHurt;
        }

        // Only traps hurt the Player here; the Death Zone kills without a hit, so falls aren't damage.
        private void OnPlayerHurt(HitInfo hit) => damageTaken += hit.Damage;

        private void OnCheckpointActivated(Checkpoint checkpoint) =>
            activeCheckpoint = System.Array.IndexOf(checkpoints, checkpoint);

        // From the Menu, SequenceManager calls StartLevel once the scene has loaded.
        // Played directly in the editor there is no SequenceManager, so start at testCheckpoint.
        // Start, not Awake: Player and Checkpoints need their Awake first.
        private void Start()
        {
            if (!SequenceManager.IsRunning)
                StartAt(testCheckpoint != null ? testCheckpoint : GetCheckpoint(0), 0f, default);
        }

        private void Update()
        {
            stateMachine.Tick(Time.deltaTime);
        }

        // Leaving the scene while paused would keep time frozen, so run the current state's exit.
        private void OnDestroy()
        {
            SequenceManager.UnregisterLevelManager(this);
            stateMachine.ExitState();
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
            completeState = new TickState(
                "Complete",
                OnCompleteEnter,
                OnCompleteExit,
                CompleteTick
            );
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

        // ------------- StartLevel -------------

        // Called by SequenceManager once the scene has loaded (spec: Start State). checkpoint = checkpoints index,
        // time / stats = the level timer and results' counts to start from (0 from the beginning, the saved ones on Load).
        public void StartLevel(int checkpoint, float time, RunStats stats)
        {
            if (SequenceManager.FromSave)
                LoadProgress();

            StartAt(GetCheckpoint(checkpoint), time, stats);
        }

        private void StartAt(Checkpoint checkpoint, float time, RunStats stats)
        {
            spawnCheckpoint = checkpoint;
            levelTime = Mathf.Max(0f, time);
            damageTaken = Mathf.Max(0, stats.damageTaken);
            respawns = Mathf.Max(0, stats.respawns);
            activeCheckpoint = System.Array.IndexOf(checkpoints, checkpoint);
            stateMachine.EnterState(startState);
        }

        // Awake made sure the list is filled, so only the number can be wrong (e.g. an old save).
        private Checkpoint GetCheckpoint(int number)
        {
            int last = checkpoints.Length - 1;
            if (number < 0 || number > last)
            {
                Debug.LogWarning(
                    $"{nameof(ObstacleLevelManager)}: no checkpoint {number} (0..{last}), clamped"
                );
                number = Mathf.Clamp(number, 0, last);
            }
            return checkpoints[number];
        }

        // ---------------- Start ----------------

        private void OnStartEnter()
        {
            HideScreens();
            levelUI.ShowTime(levelTime);
            dayNightCycle.CycleTime = levelTime; // the time of day is the level timer
            spawnManager.SetActiveCheckpoint(spawnCheckpoint);
            spawnManager.SpawnPlayer();

            star.SetActive(false);
            UpdateCrystals(); // Load may have collected some already
        }

        // ---------------- Play ----------------

        // Runs again when continuing from Pause / retrying from Fail, so it only subscribes.
        private void OnPlayEnter()
        {
            LevelEvents.Collected += OnCollected;
            PlayerEvents.Died += OnPlayerDied;
            LevelEvents.RespawnRequested += OnRespawnRequested;
        }

        private void OnPlayExit()
        {
            LevelEvents.Collected -= OnCollected;
            PlayerEvents.Died -= OnPlayerDied;
            LevelEvents.RespawnRequested -= OnRespawnRequested;
        }

        // Pause Screen's Respawn Button: back to the active Checkpoint with full HP, no death.
        private void OnRespawnRequested()
        {
            respawns++;
            ResetLooseBoxes();
            spawnManager.SpawnPlayer();
        }

        // On a respawn (Retry, Respawn Button): every box that isn't holding a Pressure Plate down goes back to its
        // start (break / respawn effects), so a half pushed puzzle starts over; a box on a plate stays,
        // as Load would keep it. Not at the level's start: a box Load put on its plate must stay there.
        private void ResetLooseBoxes()
        {
            var onPlates = new HashSet<PushableBox>();
            foreach (PressurePlate plate in plates)
            {
                PushableBox box = plate.PressingBox();
                if (box != null)
                    onPlates.Add(box);
            }

            foreach (PushableBox box in boxes)
                if (!onPlates.Contains(box))
                    box.ReturnToStart();
        }

        // Dying darkens the screen while the death effect plays, then the Fail Screen freezes the level
        // (the death Effect has Play While Paused on, in LevelEffects, so it finishes over it when skipped).
        // Counted now (not on Retry), so a save from the Fail Screen already has it.
        private void OnPlayerDied()
        {
            respawns++;
            LevelTransitions.RaiseFailed();
        }

        private void CollectCrystal()
        {
            crystalCollected++;
            UpdateCrystals();
        }

        // Shows the count; once every Crystal is collected, the Star appears.
        private void UpdateCrystals()
        {
            ObstacleLevelEvents.RaiseCrystalCountChanged(crystalCollected, crystals.Length);

            if (crystalCollected == crystals.Length)
            {
                RevealStar();
            }
        }

        // Spawns the Star and changes the sky, so the Player notices it from anywhere.
        private void RevealStar()
        {
            star.SetActive(true);
            dayNightCycle.enabled = false; // back to day lighting, under the sunset sky from now on
            RenderSettings.skybox = starSky;
            DynamicGI.UpdateEnvironment(); // the light the sky gives the level changes with it
            starAppearedEffect.Play(star.transform.position);
        }

        private void PlayTick(float dt)
        {
            levelTime += dt;
            levelUI.ShowTime(levelTime);
            dayNightCycle.CycleTime = levelTime;

            if (pauseAction.action.WasPressedThisFrame())
            {
                LevelTransitions.RaisePauseRequested();
            }
        }

        private void OnCollected(Collectible collectible)
        {
            if (collectible.Type == CollectibleType.Star)
            {
                LevelTransitions.RaiseCompleted();
            }
            else if (collectible.Type == CollectibleType.Crystal)
            {
                CollectCrystal();
            }
        }

        // ---------------- Pause ----------------

        private void OnPauseEnter()
        {
            Freeze(true);
            LevelEvents.SaveRequested += OnSaveRequested; // saving is allowed in Pause and Fail only
            levelUI.ShowPause();
        }

        private void OnPauseExit()
        {
            LevelEvents.SaveRequested -= OnSaveRequested;
            Freeze(false);
            HideScreens();
        }

        private void PauseTick(float dt) // resume the world
        {
            if (pauseAction.action.WasPressedThisFrame())
            {
                LevelTransitions.RaiseContinueRequested();
            }
        }

        // ---------------- Dying ----------------

        private void OnDyingEnter()
        {
            // The world keeps running, but the Player can't act. Input off also stops Space (jump) from
            // reaching the dead Player, whose RespawnRequested would respawn it through the SpawnManager.
            player.Input.SetEnabled(false);
            // The dead Player stops where it died instead of falling (e.g. on into the Death Zone);
            // spawning resets the Motor, so Retry unfreezes it.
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
            player.Input.SetEnabled(false);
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
            Freeze(true);

            // Only listen while in Fail, so a stray Retry can't respawn mid-run.
            // The Fail -> Play Link subscribed first, so this runs after Fail exit restored time and input.
            LevelTransitions.RetryRequested += OnRetryRequested;
            LevelEvents.SaveRequested += OnSaveRequested;
            levelUI.ShowFail();
        }

        private void OnFailExit()
        {
            LevelTransitions.RetryRequested -= OnRetryRequested;
            LevelEvents.SaveRequested -= OnSaveRequested;
            Freeze(false);
            HideScreens();
        }

        private void FailTick(float dt)
        {
            // Fail Screen: Space retries.
            if (ConfirmPressed())
                LevelTransitions.RaiseRetryRequested();
        }

        // Respawn at the active Checkpoint (the last one the Player touched).
        private void OnRetryRequested()
        {
            ResetLooseBoxes();
            spawnManager.SpawnPlayer();
        }

        // ---------------- Complete ----------------

        private void OnCompleteEnter()
        {
            Freeze(true);
            levelUI.ShowComplete(Results());
        }

        private void OnCompleteExit()
        {
            Freeze(false);
            HideScreens();
        }

        private void CompleteTick(float dt)
        {
            // Complete Screen: Space skips the results reveal, then goes back to the Main Menu.
            if (ConfirmPressed() && !levelUI.SkipCompleteResults())
                LevelTransitions.RaiseExitRequested();
        }

        // Space / the controller's South. Not when the controller has a button selected: then South presses
        // that button instead (UI Submit).
        private bool ConfirmPressed() =>
            confirmAction.action.WasPressedThisFrame()
            && !UISystem.MenuFocus.IsUiPress(confirmAction.action);

        // The Complete Screen's rows, top to bottom: time, damage taken, respawns.
        private LevelResult[] Results() =>
            new[]
            {
                timeGrades.Result(levelTime, isTime: true),
                damageGrades.Result(damageTaken),
                respawnGrades.Result(respawns),
            };

        // ---------------- Save ----------------

        // Save Button on Pause / Fail Screen. Checkpoint = the active Checkpoint's number in checkpoints,
        // with the level timer (stopped while on these screens) and the results' counts.
        // A collected Crystal and a broken Wall destroy themselves, so they are the empty elements of their lists.
        private void OnSaveRequested()
        {
            int profile = SaveSystem.SelectedProfile;
            SaveSystem.Profile data = SaveSystem.Load(profile);
            SaveSystem.Progress save = SaveSystem.Current(data); // this difficulty's saves
            save.obstacleCheckpoint = activeCheckpoint;
            save.obstacleTime = levelTime;
            save.obstacleStats = new RunStats { damageTaken = damageTaken, respawns = respawns };
            save.obstacleCrystals = DestroyedIndices(crystals);
            save.obstacleWalls = DestroyedIndices(breakableWalls);
            // the Player standing on a plate doesn't count: only a box keeps it down after Load
            save.obstaclePlates = System.Array.ConvertAll(
                plates,
                plate => System.Array.IndexOf(boxes, plate.PressingBox())
            );
            SaveSystem.Save(profile, data);
            Debug.Log(
                $"Saved obstacle level at checkpoint {activeCheckpoint}, time {LevelUIManager.FormatTime(levelTime)}, "
                    + $"damage {damageTaken}, respawns {respawns} ({GameDifficulty.Current}, profile {profile + 1})"
            );
        }

        // Indices of the elements already destroyed.
        private static int[] DestroyedIndices<T>(T[] list)
            where T : Object
        {
            List<int> destroyed = new();

            for (int i = 0; i < list.Length; i++)
                if (list[i] == null)
                    destroyed.Add(i);

            return destroyed.ToArray();
        }

        // Load: before the level starts, the saved Crystals and Walls are removed and each saved plate gets its box back
        // (from the current difficulty's saves). The sky follows the saved level timer (StartLevel's time).
        private void LoadProgress()
        {
            SaveSystem.Progress save = SaveSystem.Current(
                SaveSystem.Load(SaveSystem.SelectedProfile)
            );
            crystalCollected = DestroyAt(crystals, save.obstacleCrystals);
            DestroyAt(breakableWalls, save.obstacleWalls);

            // The other boxes stay at their starts. A save from before the level changed may name
            // plates or boxes that aren't in the lists: skipped.
            for (int i = 0; i < Mathf.Min(plates.Length, save.obstaclePlates.Length); i++)
            {
                int box = save.obstaclePlates[i];
                if (box >= 0 && box < boxes.Length)
                    boxes[box].PlaceOn(plates[i]);
            }
        }

        // Destroys the elements at these indices; returns how many. An index that is not in the list (a save
        // from before the level changed) is skipped.
        private static int DestroyAt<T>(T[] list, int[] indices)
            where T : Component
        {
            int count = 0;

            foreach (int i in indices)
            {
                if (i >= 0 && i < list.Length)
                {
                    Destroy(list[i].gameObject);
                    count++;
                }
            }

            return count;
        }

        // ---------------- Exit ----------------

        private void OnExitEnter()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Debug.Log("Exit obstacle level");

            // SequenceManager unloads this scene and goes to the Main Menu.
            LevelEvents.RaiseExited();
        }

        // ---------------- Helpers ----------------

        // Pause, Fail and Complete stop the world behind their screen. Player input off also shows the
        // cursor, input on locks it again (PlayerInputReader -> CursorControl).
        private void Freeze(bool frozen)
        {
            Time.timeScale = frozen ? 0f : 1f;
            AudioListener.pause = frozen; // sounds that are playing wait too
            player.Input.SetEnabled(!frozen);
        }

        // State exits also run from OnDestroy, where the UI may already be destroyed (scene unload).
        private void HideScreens()
        {
            if (levelUI != null)
                levelUI.HideAll();
        }
    }
}
