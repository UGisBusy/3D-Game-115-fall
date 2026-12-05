using System.IO;
using UnityEngine;

/// <summary>
/// The 3 save profiles. Each one is a small JSON file in Application.persistentDataPath (profile_1.json ...);
/// a profile with no file is a new game. The selected profile (profile 1 by default) is remembered in PlayerPrefs.
///
/// A level's progress is its checkpoint number, as Level Managers use it in StartLevel(checkpoint):
/// Obstacle level: index in its Checkpoints list; Combat level: the Wave (0-based). -1 = nothing saved.
/// The Obstacle level also saves which Crystals are collected, which Breakable Walls are broken, and where the boxes are.
///
/// Used by:
///  - CombatLevelManager: the Save button (Pause / Fail screen) saves the Wave in progress.
///  - ObstacleLevelManager: the Save button saves the active Checkpoint, Crystals, Breakable Walls and boxes; Load restores them.
///  - SequenceManager: Level Select's Load starts a level at the saved wave or checkpoint.
///  - MenuUIManager: a level's Load button is greyed out when the selected profile has no save for it.
///  - UISystem.SaveLoadMenu: the profile cards (select, reset, progress).
///  - UISystem.CharacterSelectMenu: saves the chosen character; PlayerSystem.PlayerAnimator shows it in the levels.
/// </summary>
public static class SaveSystem
{
    public const int ProfileCount = 3;
    private const string SelectedKey = "SelectedProfile";

    [System.Serializable]
    public class Profile
    {
        public int obstacleCheckpoint = -1;
        public int combatCheckpoint = -1;

        // Obstacle level: indices in ObstacleLevelManager's Crystals / Breakable Walls lists,
        // and the position of each box in its Boxes list
        public int[] obstacleCrystals = new int[0];
        public int[] obstacleWalls = new int[0];
        public Vector3[] obstacleBoxes = new Vector3[0];

        // Obstacle level: DayNightCycle's time, so the sky is the same after Load (0 = full day)
        public float obstacleSkyTime;

        // The chosen character, its index in the Character Select Menu (0 = Unity-Chan, 1 = Misaki, 2 = UTC)
        public int character;

        public int Get(LevelId level) =>
            level == LevelId.Obstacle ? obstacleCheckpoint : combatCheckpoint;

        public void Set(LevelId level, int checkpoint)
        {
            if (level == LevelId.Obstacle)
                obstacleCheckpoint = checkpoint;
            else
                combatCheckpoint = checkpoint;
        }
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

    // ---------- for the levels ----------

    public static void SaveCheckpoint(LevelId level, int checkpoint)
    {
        int profile = SelectedProfile;
        Profile data = Load(profile);
        data.Set(level, checkpoint);
        Save(profile, data);
    }

    // -1 when the selected profile has nothing saved for this level
    public static int GetCheckpoint(LevelId level) => Load(SelectedProfile).Get(level);

    private static string PathOf(int profile) =>
        Path.Combine(
            Application.persistentDataPath,
            $"profile_{Mathf.Clamp(profile, 0, ProfileCount - 1) + 1}.json"
        );
}
