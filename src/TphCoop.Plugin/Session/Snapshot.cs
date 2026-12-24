namespace TphCoop.Plugin.Session;

/// <summary>
/// The host's career and hospital at one moment. Both parts are complete save files, exactly as the game writes them.
/// </summary>
internal sealed class Snapshot
{
    public Snapshot(string levelId, byte[] career, byte[] level)
    {
        LevelId = levelId;
        Career = career;
        Level = level;
    }

    /// <summary>The hospital's ID, which is also the name of its save file.</summary>
    public string LevelId { get; }

    /// <summary>A .csav file.</summary>
    public byte[] Career { get; }

    /// <summary>A .sav file.</summary>
    public byte[] Level { get; }
}
