using System;
using System.Security.Cryptography;

namespace TphCoop.Core.Session;

/// <summary>
/// The host's career and hospital at one moment. Both parts are complete save files, exactly as the game writes them.
/// </summary>
public sealed class Snapshot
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

    internal static byte[] Hash(byte[] data)
    {
        using var sha = SHA256.Create();
        return sha.ComputeHash(data);
    }

    internal static Snapshot Split(string levelId, byte[] data, int careerSize)
    {
        var career = new byte[careerSize];
        var level = new byte[data.Length - careerSize];
        Buffer.BlockCopy(data, 0, career, 0, career.Length);
        Buffer.BlockCopy(data, careerSize, level, 0, level.Length);
        return new Snapshot(levelId, career, level);
    }

    /// <summary>The career followed by the hospital.</summary>
    internal byte[] Join()
    {
        var data = new byte[Career.Length + Level.Length];
        Buffer.BlockCopy(Career, 0, data, 0, Career.Length);
        Buffer.BlockCopy(Level, 0, data, Career.Length, Level.Length);
        return data;
    }
}
