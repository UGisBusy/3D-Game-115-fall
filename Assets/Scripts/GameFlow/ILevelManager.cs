/// <summary>
/// A level scene's Level Manager. It registers itself with SequenceManager in Awake,
/// and SequenceManager calls StartLevel once the level scene finished loading (spec: Start State).
/// </summary>
public interface ILevelManager
{
    /// <param name="checkpoint">
    /// 0 = start from the beginning. Meaning of x > 0 depends on the level:
    /// Combat: start at Wave x (0-based). Obstacle: start at Checkpoint x.
    /// </param>
    /// <param name="time">
    /// The level timer to start from (seconds): 0 when starting from the beginning,
    /// the saved time when starting from a saved checkpoint (Load).
    /// </param>
    /// <param name="stats">
    /// The results' counts to start from (damage taken ...): all 0 when starting from the beginning,
    /// the saved ones on Load (Combat only for now).
    /// </param>
    void StartLevel(int checkpoint, float time, RunStats stats);
}
