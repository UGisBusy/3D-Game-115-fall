using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Turns Wave data into enemies. CombatLevelManager decides when a Wave starts; this decides where enemies go.
///  - Each group spawns `count` enemies of its type in its area, `delay` + warningTime sec after the Wave starts.
///    For warningTime before that, its area shows a SpawnIndicator (one per area, however many groups overlap).
///  - Positions are random on the bottom of the area's BoxCollider, at least minSpacing apart.
///    The BoxCollider can be disabled; only its size is used.
///  - Enemies face this object's position, so put it at the arena center.
///  - An enemy counts as dead when its GameObject is destroyed.
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [System.Serializable]
    private struct EnemyPrefab
    {
        public EnemyType type;
        public GameObject prefab; // TODO: change to Enemy once the Enemy class exists
    }

    private class PendingGroup
    {
        public EnemyGroup group;
        public BoxCollider area; // picked when queued (Random too), so its indicator knows where to go
        public float timeLeft; // until it spawns: the group's delay + Warning Time
    }

    [Header("Enemy Prefabs")]
    [SerializeField]
    private List<EnemyPrefab> prefabs = new();

    [Header("Spawn Areas")]
    [SerializeField]
    private BoxCollider north;

    [SerializeField]
    private BoxCollider east;

    [SerializeField]
    private BoxCollider south;

    [SerializeField]
    private BoxCollider west;

    [Header("Placement")]
    [SerializeField]
    private float minSpacing = 1.5f; // min distance between spawned enemies

    [SerializeField]
    private int maxTries = 10; // random tries to find a free spot before giving up on spacing

    [Header("Spawn Warning")]
    [Tooltip(
        "Seconds the area's indicator shows before a group appears. Every group waits this long after its delay, "
            + "so CombatLevelManager starts each Wave this much earlier."
    )]
    [SerializeField]
    [Min(0f)]
    private float warningTime = 1.5f;

    [Tooltip("Red striped ground material. Empty = Resources/SpawnIndicator.")]
    [SerializeField]
    private Material indicatorMaterial;

    [Tooltip("Meters per stripe pattern repeat (bigger = wider stripes).")]
    [SerializeField]
    [Min(0.05f)]
    private float indicatorStripeSize = 1.2f;

    [Tooltip("Seconds to fade the indicator in / out.")]
    [SerializeField]
    [Min(0.01f)]
    private float indicatorFade = 0.15f;

    [Tooltip("How fast the stripes slide (pattern repeats per second).")]
    [SerializeField]
    private float indicatorScroll = 0.6f;

    [Tooltip("How much the indicator pulses (0 = steady).")]
    [SerializeField]
    [Range(0f, 1f)]
    private float indicatorPulse = 0.35f;

    private readonly List<GameObject> alive = new();
    private readonly List<PendingGroup> pending = new();
    private readonly List<BoxCollider> areaBuffer = new();
    private readonly Dictionary<BoxCollider, SpawnIndicator> indicators = new();
    private readonly HashSet<BoxCollider> warnedAreas = new();

    public float WarningTime => warningTime;

    public int AliveCount
    {
        get
        {
            alive.RemoveAll(e => e == null);
            return alive.Count;
        }
    }

    // True when nothing is alive and no delayed group is still waiting.
    public bool IsWaveDone => pending.Count == 0 && AliveCount == 0;

    // ---------------- API for CombatLevelManager ----------------

    public void SpawnWave(Wave wave)
    {
        if (wave == null || wave.groups == null)
            return;

        // every group goes through the queue: its area's indicator shows for warningTime, then it spawns
        foreach (EnemyGroup group in wave.groups)
            pending.Add(
                new PendingGroup
                {
                    group = group,
                    area = GetArea(group.area),
                    timeLeft = group.delay + warningTime,
                }
            );
        UpdateIndicators();
    }

    // Removes all enemies and cancels groups that haven't spawned yet (Player respawn).
    public void ClearAll()
    {
        pending.Clear();
        foreach (GameObject e in alive)
            if (e != null)
                Destroy(e);
        alive.Clear();
        foreach (SpawnIndicator indicator in indicators.Values)
            if (indicator != null)
                indicator.HideNow();
    }

    // ---------------- Spawning ----------------

    private void Update()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            pending[i].timeLeft -= Time.deltaTime; // paused time (timeScale 0) doesn't count
            if (pending[i].timeLeft > 0f)
                continue;

            PendingGroup due = pending[i];
            pending.RemoveAt(i);
            SpawnGroup(due.group, due.area);
        }
        UpdateIndicators();
    }

    // One indicator per area, on while any group bound for it is within warningTime of spawning. Overlapping
    // warnings keep the same one on (no second copy, no gap); it fades out after the last of them spawns.
    private void UpdateIndicators()
    {
        warnedAreas.Clear();
        foreach (PendingGroup p in pending)
            if (p.area != null && p.timeLeft <= warningTime)
                warnedAreas.Add(p.area);

        foreach (BoxCollider area in warnedAreas)
            if (!indicators.ContainsKey(area))
                indicators[area] = MakeIndicator(area);

        foreach (KeyValuePair<BoxCollider, SpawnIndicator> pair in indicators)
            if (pair.Value != null)
                pair.Value.SetShown(warnedAreas.Contains(pair.Key));
    }

    private SpawnIndicator MakeIndicator(BoxCollider area)
    {
        if (indicatorMaterial == null)
            indicatorMaterial = Resources.Load<Material>("SpawnIndicator");
        if (indicatorMaterial == null)
        {
            Debug.LogWarning(
                $"{nameof(EnemySpawner)}: no indicator material (Resources/SpawnIndicator)"
            );
            return null;
        }
        return SpawnIndicator.Create(
            area,
            indicatorMaterial,
            transform,
            indicatorStripeSize,
            indicatorFade,
            indicatorScroll,
            indicatorPulse
        );
    }

    private void SpawnGroup(EnemyGroup group, BoxCollider area)
    {
        GameObject prefab = GetPrefab(group.type);
        if (prefab == null)
        {
            Debug.LogWarning($"{nameof(EnemySpawner)}: no prefab for {group.type}");
            return;
        }

        if (area == null)
        {
            Debug.LogWarning($"{nameof(EnemySpawner)}: spawn area {group.area} not set");
            return;
        }

        for (int i = 0; i < group.count; i++)
        {
            Vector3 position = FindFreePosition(area);
            alive.Add(Instantiate(prefab, position, FaceCenter(position)));
        }
        if (group.count > 0)
            CombatEvents.RaiseEnemiesSpawned(area.bounds.center);
    }

    private GameObject GetPrefab(EnemyType type)
    {
        foreach (EnemyPrefab p in prefabs)
            if (p.type == type)
                return p.prefab;
        return null;
    }

    private BoxCollider GetArea(SpawnArea area)
    {
        switch (area)
        {
            case SpawnArea.North:
                return north;
            case SpawnArea.East:
                return east;
            case SpawnArea.South:
                return south;
            case SpawnArea.West:
                return west;
        }

        // Random: any area that is set.
        areaBuffer.Clear();
        foreach (BoxCollider box in new[] { north, east, south, west })
            if (box != null)
                areaBuffer.Add(box);
        return areaBuffer.Count > 0 ? areaBuffer[Random.Range(0, areaBuffer.Count)] : null;
    }

    // Random point in the area, away from other enemies; after maxTries, takes the last try.
    private Vector3 FindFreePosition(BoxCollider area)
    {
        Vector3 point = RandomPointIn(area);
        for (int i = 1; i < maxTries && !IsFree(point); i++)
            point = RandomPointIn(area);
        return point;
    }

    // Random point on the bottom face of the box.
    private static Vector3 RandomPointIn(BoxCollider box)
    {
        Vector3 c = box.center;
        Vector3 s = box.size;
        Vector3 local = new(
            c.x + Random.Range(-0.5f, 0.5f) * s.x,
            c.y - s.y * 0.5f,
            c.z + Random.Range(-0.5f, 0.5f) * s.z
        );
        return box.transform.TransformPoint(local);
    }

    private bool IsFree(Vector3 point)
    {
        foreach (GameObject e in alive)
        {
            if (e == null)
                continue;
            Vector3 d = e.transform.position - point;
            d.y = 0f;
            if (d.sqrMagnitude < minSpacing * minSpacing)
                return false;
        }
        return true;
    }

    private Quaternion FaceCenter(Vector3 position)
    {
        Vector3 dir = transform.position - position;
        dir.y = 0f;
        return dir.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
    }
}
