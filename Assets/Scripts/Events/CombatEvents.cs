using System;
using UnityEngine;

/// <summary>
/// Global Combat level events (Waves, Enemies, fireballs). Anyone can listen, e.g. CombatEffects for the sounds.
/// Subscribe in OnEnable and unsubscribe in OnDisable.
/// </summary>
public static class CombatEvents
{
    // Raised by CombatLevelManager when a Wave begins. (index 0-based, total Waves)
    public static event Action<int, int> WaveStarted;

    // Raised by CombatLevelManager when the last Wave is cleared and the Star appears. (Star position)
    public static event Action<Vector3> AllWavesCleared;

    // Raised by EnemySpawner once per group that appears. (middle of the group's spawn area)
    public static event Action<Vector3> EnemiesSpawned;

    // Raised by an Enemy when it dies. (middle of its body)
    public static event Action<Vector3> EnemyDied;

    // Raised by an EnemyShield that absorbs a fireball / is broken by a dash. (shield position)
    public static event Action<Vector3> ShieldBlocked;
    public static event Action<Vector3> ShieldBroken;

    // Raised by a fireball (Arrow) when it hits anything: Enemy, shield, wall, floor. (hit point)
    public static event Action<Vector3> ProjectileImpact;

    // ---------- Raise ----------
    public static void RaiseWaveStarted(int index, int total) => WaveStarted?.Invoke(index, total);

    public static void RaiseAllWavesCleared(Vector3 starPosition) => AllWavesCleared?.Invoke(starPosition);

    public static void RaiseEnemiesSpawned(Vector3 position) => EnemiesSpawned?.Invoke(position);

    public static void RaiseEnemyDied(Vector3 position) => EnemyDied?.Invoke(position);

    public static void RaiseShieldBlocked(Vector3 position) => ShieldBlocked?.Invoke(position);

    public static void RaiseShieldBroken(Vector3 position) => ShieldBroken?.Invoke(position);

    public static void RaiseProjectileImpact(Vector3 position) => ProjectileImpact?.Invoke(position);

    // clear old subscribers at startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        WaveStarted = null;
        AllWavesCleared = null;
        EnemiesSpawned = null;
        EnemyDied = null;
        ShieldBlocked = null;
        ShieldBroken = null;
        ProjectileImpact = null;
    }
}
