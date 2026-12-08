using System.IO;
using UnityEngine;

/// <summary>
/// The 3 save profiles. Each one is a small JSON file in Application.persistentDataPath (profile_1.json ...);
/// a profile with no file is a new game. The selected profile (profile 1 by default) is remembered in PlayerPrefs.
///
/// A level's progress is its checkpoint number, as Level Managers use it in StartLevel(checkpoint, time):
/// Obstacle level: index in its Checkpoints list; Combat level: the Wave (0-based). -1 = nothing saved.
/// With it, the level timer (seconds played) at the moment of saving; Load continues the timer from there.
/// (Each level has a timer slot, but only the Combat level saves the timer for now.)
/// The Obstacle level also saves which Crystals are collected, which Breakable Walls are broken, where the boxes are,
/// and the time of day.
/// The Combat level also saves its results' counts (RunStats: damage taken, missed shots), so a loaded run
/// is graded on the whole run.
/// TODO (Obstacle level): save the level timer (obstacleTime) and the results' counts: add obstacleStats
/// (damage taken, falls) like combatStats, set it in Progress.Set, return it in Progress.GetStats, and save / load
/// them from ObstacleLevelManager and SequenceManager.ResumeTime / ResumeStats.
///
/// Difficulty: each difficulty has its own saves (Progress) in a profile. The Normal ones are the profile's own
/// fields (as before Easy existed, so older files still load); the Easy ones are its "easy" section.
/// Every level method below works on the current difficulty's saves (GameDifficulty.Current); code that edits
/// a loaded Profile itself uses SaveSystem.Current(profile).
///
/// Used by:
///  - CombatLevelManager: the Save button (Pause / Fail screen) saves the Wave in progress, the timer and
///    the counts.
///  - ObstacleLevelManager: the Save button saves the active Checkpoint, Crystals, Breakable Walls, boxes and the
///    time of day; Load restores them.
///  - SequenceManager: Level Select's Load starts a level at the saved wave or checkpoint (Combat: time and counts too).
///  - MenuUIManager: a level's Load button is greyed out when the selected profile has no save for it.
///  - UISystem.SaveLoadMenu: the profile cards (select, reset, progress).
/// </summary>
public static class SaveSystem
{
    public const int ProfileCount = 3;
    private const string SelectedKey = "SelectedProfile";

    /// <summary>One difficulty's saves: each level's checkpoint, timer and results' counts.</summary>
    [System.Serializable]
    public class Progress
    {
        public int obstacleCheckpoint = -1;
        public int combatCheckpoint = -1;

        // level timer in seconds when saved (missing in older files: 0)
        public float obstacleTime;
        public float combatTime;

        // the results' counts when saved (missing in older files: all 0)
        public RunStats combatStats;

        // TODO (Obstacle level): public RunStats obstacleStats; (damageTaken, falls)

        // Obstacle level: indices in ObstacleLevelManager's Crystals / Breakable Walls lists,
        // and the position of each box in its Boxes list
        public int[] obstacleCrystals = new int[0];
        public int[] obstacleWalls = new int[0];
        public Vector3[] obstacleBoxes = new Vector3[0];

        // Obstacle level: DayNightCycle's time, so the sky is the same after Load (0 = full day)
        public float obstacleSkyTime;

        public int Get(LevelId level) =>
            level == LevelId.Obstacle ? obstacleCheckpoint : combatCheckpoint;

        public float GetTime(LevelId level) =>
            level == LevelId.Obstacle ? obstacleTime : combatTime;

        // Only the Combat level keeps stats for now.
        public RunStats GetStats(LevelId level) => level == LevelId.Combat ? combatStats : default; // TODO (Obstacle level): obstacleStats

        public void Set(LevelId level, int checkpoint, float time, RunStats stats)
        {
            if (level == LevelId.Obstacle)
            {
                obstacleCheckpoint = checkpoint;
                obstacleTime = time;
                // TODO (Obstacle level): obstacleStats = stats;
            }
            else
            {
                combatCheckpoint = checkpoint;
                combatTime = time;
                combatStats = stats;
            }
        }
    }

    /// <summary>
    /// A profile: its own fields are the Normal saves, "easy" holds the Easy ones (missing in older files: empty).
    /// </summary>
    [System.Serializable]
    public class Profile : Progress
    {
        public Progress easy = new();

        public Progress For(Difficulty difficulty) => difficulty == Difficulty.Easy ? easy : this;
    }

    // 0-based; profile 1 = 0
    public static int SelectedProfile
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(SelectedKey, 0), 0, ProfileCount - 1);
        set
        {
            PlayerPrefs.SetInt(SelectedKey, Mathf.Clamp(value, 0, ProfileCount - 1));
            PlayerPrefs.Save();
        }
    }

    public static bool Exists(int profile) => File.Exists(PathOf(profile));

    // The profile's data; a new (empty) one when it has no file or the file can't be read.
    public static Profile Load(int profile)
    {
        string path = PathOf(profile);
        if (!File.Exists(path))
            return new Profile();
        try
        {
            return JsonUtility.FromJson<Profile>(File.ReadAllText(path)) ?? new Profile();
        }
        catch (System.Exception e)
        {
            Debug.LogWarning(
                $"SaveSystem: profile {profile + 1} can't be read ({e.Message}); treated as a new game"
            );
            return new Profile();
        }
    }

    public static void Save(int profile, Profile data) =>
        File.WriteAllText(PathOf(profile), JsonUtility.ToJson(data, true));

    // Back to a new game: deletes the profile's file.
    public static void Reset(int profile)
    {
        string path = PathOf(profile);
        if (File.Exists(path))
            File.Delete(path);
    }

    // ---------- for the levels (the current difficulty's saves) ----------

    public static Progress Current(Profile data) => data.For(GameDifficulty.Current);

    // time: the level timer (seconds) at the moment of saving; stats: the results' counts so far
    // (only the Combat level keeps them for now)
    public static void SaveCheckpoint(LevelId level, int checkpoint, float time, RunStats stats)
    {
        int profile = SelectedProfile;
        Profile data = Load(profile);
        Current(data).Set(level, checkpoint, time, stats);
        Save(profile, data);
    }

    // -1 when the selected profile has nothing saved for this level
    public static int GetCheckpoint(LevelId level) => Current(Load(SelectedProfile)).Get(level);

    // The saved level timer (seconds); 0 when nothing is saved for this level
    public static float GetTime(LevelId level)
    {
        Progress data = Current(Load(SelectedProfile));
        return data.Get(level) < 0 ? 0f : Mathf.Max(0f, data.GetTime(level));
    }

    // The saved results' counts; all 0 when nothing is saved for this level (always for Obstacle, for now)
    public static RunStats GetStats(LevelId level)
    {
        Progress data = Current(Load(SelectedProfile));
        return data.Get(level) < 0 ? default : data.GetStats(level);
    }

    private static string PathOf(int profile) =>
        Path.Combine(
            Application.persistentDataPath,
            $"profile_{Mathf.Clamp(profile, 0, ProfileCount - 1) + 1}.json"
        );
}
