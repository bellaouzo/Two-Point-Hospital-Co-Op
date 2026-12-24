using System;
using System.IO;
using System.Runtime.Serialization;

namespace TphCoop.Launcher.Logic;

/// <summary>What the launcher remembers on this PC. The settings for the game are in <see cref="CoopSettings"/>.</summary>
[DataContract]
internal sealed class LauncherMemory
{
    private string _path = "";

    /// <summary>The folder the player chose, or empty to look in Steam.</summary>
    [DataMember(Name = "gameFolder")]
    public string? GameFolder { get; set; }

    [DataMember(Name = "updateCheckOff")]
    public bool IsUpdateCheckOff { get; set; }

    /// <summary>The last session was by IP address and not through Steam.</summary>
    [DataMember(Name = "byAddress")]
    public bool IsByAddress { get; set; }

    /// <summary>The address of the friend, from the last time.</summary>
    [DataMember(Name = "friendAddress")]
    public string? FriendAddress { get; set; }

    /// <summary>How long the last start took, for the progress bar.</summary>
    [DataMember(Name = "startSeconds")]
    public double StartSeconds { get; set; }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TphCoop", "launcher.json");

    /// <summary>What went wrong inside the launcher itself.</summary>
    public static string DefaultErrorLog => Path.Combine(Path.GetDirectoryName(DefaultPath)!, "launcher-errors.log");

    /// <summary>A missing or damaged file gives a fresh start.</summary>
    public static LauncherMemory Load(string path)
    {
        LauncherMemory? memory = null;
        try
        {
            memory = File.Exists(path) ? JsonFile.Read<LauncherMemory>(File.ReadAllBytes(path)) : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The launcher works without it.
        }

        memory ??= new LauncherMemory();
        memory._path = path;
        return memory;
    }

    /// <summary>Failing to remember something is never worth stopping for.</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllBytes(_path, JsonFile.Write(this));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Same as above.
        }
    }
}
