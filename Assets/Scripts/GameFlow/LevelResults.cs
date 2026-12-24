using System;
using UnityEngine;

/// <summary>A result's grade on the Complete Screen, A best.</summary>
public enum Grade
{
    A,
    B,
    C,
    D,
}

/// <summary>
/// One line of the Complete Screen's results: what was measured (lower is better) and its grade.
/// IsTime shows the value as the level timer (mm:ss.cc), otherwise as a whole number.
/// </summary>
public readonly struct LevelResult
{
    public readonly float Value;
    public readonly bool IsTime;
    public readonly Grade Grade;

    public LevelResult(float value, bool isTime, Grade grade)
    {
        Value = value;
        IsTime = isTime;
        Grade = grade;
    }

    public string Format(float value) =>
        IsTime ? LevelUIManager.FormatTime(value) : Mathf.FloorToInt(value + 0.001f).ToString();
}

/// <summary>
/// Turns a measured value (lower is better: time, damage, misses, respawns) into a grade:
/// at or below A -> A, at or below B -> B, at or below C -> C, more -> D.
/// Set per level in the Level Manager's Inspector.
/// </summary>
[Serializable]
public class GradeScale
{
    [Tooltip("At or below this: A.")]
    public float a;

    [Tooltip("At or below this: B.")]
    public float b;

    [Tooltip("At or below this: C. More: D.")]
    public float c;

    public GradeScale(float a, float b, float c)
    {
        this.a = a;
        this.b = b;
        this.c = c;
    }

    public Grade Rate(float value) =>
        value <= a ? Grade.A
        : value <= b ? Grade.B
        : value <= c ? Grade.C
        : Grade.D;

    public LevelResult Result(float value, bool isTime = false) => new(value, isTime, Rate(value));
}

/// <summary>
/// A run's counts for the Complete Screen's results, besides the timer. Saved with a checkpoint
/// (SaveSystem) so Load goes on counting from there; a level only uses its own counts.
/// Combat: damageTaken, missedShots, respawns. Obstacle: damageTaken, respawns.
/// respawns: each death plus each Pause Screen Respawn Button (both send the Player back).
/// </summary>
[Serializable]
public struct RunStats
{
    public int damageTaken;
    public int missedShots;
    public int respawns;
}

/// <summary>
/// The star rating (0 to 3) from the results' grades: A = 3 points, B = 2, C = 1, D = 0.
/// With n results: 3n points = 3 stars, 2n = 2 stars, n = 1 star (all A, all B, all C).
/// E.g. 3 results (Obstacle): 9 / 6 / 3 points; 4 results (Combat): 12 / 8 / 4 points.
/// </summary>
public static class LevelRating
{
    public const int MaxStars = 3;

    public static int Points(Grade grade) => 3 - (int)grade;

    public static int Stars(LevelResult[] results)
    {
        int count = results.Length;
        if (count == 0)
            return 0;

        int points = 0;
        foreach (LevelResult result in results)
            points += Points(result.Grade);

        if (points >= 3 * count)
            return 3;
        if (points >= 2 * count)
            return 2;
        return points >= count ? 1 : 0;
    }
}
