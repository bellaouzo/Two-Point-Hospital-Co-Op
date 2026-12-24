using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace TphCoop.Launcher.Logic;

[DataContract]
internal sealed class InstalledFile(string path, string hash)
{
    [DataMember(Name = "path")]
    public string? Path { get; private set; } = path;

    [DataMember(Name = "sha256")]
    public string? Hash { get; private set; } = hash;
}

/// <summary>What the launcher added to a game folder. It is stored there, so any launcher can repair or remove it.</summary>
[DataContract]
internal sealed class InstallList
{
    public const string RelativePath = @"BepInEx\tphcoop-install.json";

    [DataMember(Name = "about", Order = 0)]
    public string About { get; private set; } = "The co-op launcher added these files. It needs this list to remove them.";

    [DataMember(Name = "version", Order = 1)]
    public string Version { get; set; } = "";

    [DataMember(Name = "loaderVersion", Order = 2)]
    public string LoaderVersion { get; set; } = "";

    /// <summary>False while files are being added. It stays false if the PC goes off in the middle.</summary>
    [DataMember(Name = "complete", Order = 3)]
    public bool IsComplete { get; set; }

    [DataMember(Name = "files", Order = 4)]
    public List<InstalledFile> Files { get; set; } = new();

    /// <summary>Folders that were not there before.</summary>
    [DataMember(Name = "folders", Order = 5)]
    public List<string> Folders { get; set; } = new();

    /// <summary>Files from an earlier mod loader that ours may write to as well. They stay when co-op is removed.</summary>
    [DataMember(Name = "keep", Order = 6)]
    public List<string> Keep { get; set; } = new();

    /// <summary>With this list itself.</summary>
    public int FileCount => Files.Count + 1;

    public static bool Exists(string gameFolder) => File.Exists(Path.Combine(gameFolder, RelativePath));

    /// <summary>Returns null when there is no list, or when it is damaged.</summary>
    public static InstallList? Load(string gameFolder)
    {
        if (!Exists(gameFolder))
        {
            return null;
        }

        var list = JsonFile.Read<InstallList>(File.ReadAllBytes(Path.Combine(gameFolder, RelativePath)));
        list = list is { Files: not null } ? list.WithoutGaps() : null;
        return list != null && list.Files.All(file => file is { Path: { } path, Hash: not null } && SafePath.IsAllowed(path))
            && list.Folders.All(SafePath.IsAllowed) ? list : null;
    }

    public bool Has(string path) => Files.Any(file => string.Equals(file.Path, path, StringComparison.OrdinalIgnoreCase));

    // Reading does not run constructors, so a missing part would be null.
    private InstallList WithoutGaps()
    {
        Version ??= "";
        LoaderVersion ??= "";
        Folders ??= new List<string>();
        Keep ??= new List<string>();
        return this;
    }
}
