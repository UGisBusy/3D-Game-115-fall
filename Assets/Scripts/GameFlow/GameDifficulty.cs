using UnityEngine;

/// <summary>The game's difficulty. Normal is the game as designed; Easy only makes the Player stronger.</summary>
public enum Difficulty
{
    Normal,
    Easy,
}

/// <summary>
/// The chosen difficulty: toggled on Level Select (MenuUIManager), remembered in PlayerPrefs
/// (so a level played directly in the editor uses the last one chosen).
/// Used by:
///  - Player: in Easy it uses its Easy Mode stats (faster, higher jump, shorter dash cooldown, more HP and Fireballs).
///  - SaveSystem: each difficulty has its own saves in a profile.
/// The Complete Screen's grades are the same in both.
/// </summary>
public static class GameDifficulty
{
    private const string Key = "Difficulty";

    public static Difficulty Current
    {
        get =>
            PlayerPrefs.GetInt(Key, 0) == (int)Difficulty.Easy
                ? Difficulty.Easy
                : Difficulty.Normal;
        set
        {
            PlayerPrefs.SetInt(Key, (int)value);
            PlayerPrefs.Save();
        }
    }

    public static bool IsEasy => Current == Difficulty.Easy;

    // Rich text colors for the difficulty names (Level Select's Mode button, the Save Load cards' records).
    public const string EasyColor = "#298C26";
    public const string NormalColor = "#C72929";

    // The difficulty's name in bold and its color, as TMP rich text.
    public static string ColoredName(Difficulty difficulty) =>
        $"<b><color={(difficulty == Difficulty.Easy ? EasyColor : NormalColor)}>{difficulty}</color></b>";
}
