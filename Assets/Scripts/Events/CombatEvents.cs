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

    // Raised by CombatLevelManager when a Wave is cleared (the last one too, right before AllWavesCleared).
    // (index 0-based, total Waves)
    public static event Action<int, int> WaveCleared;

    // Raised by CombatLevelManager when the last Wave is cleared and the Star appears. (Star position)
    public static event Action<Vector3> AllWavesCleared;

    // Raised by EnemySpawner once per group that appears. (middle of the group's spawn area)
    public static event Action<Vector3> EnemiesSpawned;

    // Raised by an Enemy when it dies. (middle of its body)
    public static event Action<Vector3> EnemyDied;

    // Enemy attacks. (the enemy's position, at its feet)
    public static event Action<Vector3> HeavySlammed; // HeavyEnemy: the slam lands
    public static event Action<Vector3> ChargeStarted; // ChargeEnemy: the rush begins (end of the windup)
    public static event Action<Vector3> EnemyJumped; // JumpEnemy: takes off
    public static event Action<Vector3> EnemyLanded; // JumpEnemy: lands

    // Raised by an EnemyShield that absorbs a fireball / is broken by a dash. (shield position)
    public static event Action<Vector3> ShieldBlocked;
    public static event Action<Vector3> ShieldBroken;

    // Raised by a fireball (Arrow) when it hits anything: Enemy, shield, wall, floor. (hit point)
    public static event Action<Vector3> ProjectileImpact;

    // Raised by a fireball (Arrow) that breaks without hitting an Enemy or shield: it hit a wall, the floor,
    // a box, or timed out. (Not when it is removed because the Player spawned.)
    public static event Action ProjectileMissed;

    // ---------- Raise ----------
    public static void RaiseWaveStarted(int index, int total) => WaveStarted?.Invoke(index, total);

    public static void RaiseWaveCleared(int index, int total) => WaveCleared?.Invoke(index, total);

    public static void RaiseAllWavesCleared(Vector3 starPosition) =>
        AllWavesCleared?.Invoke(starPosition);

    public static void RaiseEnemiesSpawned(Vector3 position) => EnemiesSpawned?.Invoke(position);

    public static void RaiseEnemyDied(Vector3 position) => EnemyDied?.Invoke(position);

    public static void RaiseHeavySlammed(Vector3 position) => HeavySlammed?.Invoke(position);

    public static void RaiseChargeStarted(Vector3 position) => ChargeStarted?.Invoke(position);

    public static void RaiseEnemyJumped(Vector3 position) => EnemyJumped?.Invoke(position);

    public static void RaiseEnemyLanded(Vector3 position) => EnemyLanded?.Invoke(position);

    public static void RaiseShieldBlocked(Vector3 position) => ShieldBlocked?.Invoke(position);

    public static void RaiseShieldBroken(Vector3 position) => ShieldBroken?.Invoke(position);

    public static void RaiseProjectileImpact(Vector3 position) =>
        ProjectileImpact?.Invoke(position);

    public static void RaiseProjectileMissed() => ProjectileMissed?.Invoke();

    // clear old subscribers at startup
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        WaveStarted = null;
        WaveCleared = null;
        AllWavesCleared = null;
        EnemiesSpawned = null;
        EnemyDied = null;
        HeavySlammed = null;
        ChargeStarted = null;
        EnemyJumped = null;
        EnemyLanded = null;
        ShieldBlocked = null;
        ShieldBroken = null;
        ProjectileImpact = null;
        ProjectileMissed = null;
    }
}
