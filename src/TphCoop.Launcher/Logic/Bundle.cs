using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TphCoop.Core;

namespace TphCoop.Launcher.Logic;

/// <summary>One file to install, with its place in the game folder.</summary>
internal sealed class BundleFile(string path, byte[] content)
{
    public string Path { get; } = SafePath.Normalize(path);

    public byte[] Content { get; } = content;

    public string Hash { get; } = HashOf(content);

    public static string HashOf(byte[] content)
    {
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(content)).Replace("-", "").ToLowerInvariant();
    }
}

/// <summary>Everything the launcher installs. It is part of the program, so installing works offline.</summary>
internal sealed class Bundle(string version, string loaderVersion, IReadOnlyList<BundleFile> files)
{
    public const string ModFolder = @"BepInEx\plugins\TphCoop";

    private const string LoaderSettings = "doorstop_config.ini";

    public string Version { get; } = version;

    public string LoaderVersion { get; } = loaderVersion;

    public IReadOnlyList<BundleFile> Files { get; } = files;

    public static Bundle Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var names = assembly.GetManifestResourceNames();
        var loader = names.Single(name => name.StartsWith("loader/", StringComparison.Ordinal));
        using var archive = assembly.GetManifestResourceStream(loader)!;
        var files = ReadLoader(archive);
        foreach (var name in names.Where(name => name.StartsWith("mod/", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            files.Add(new BundleFile($@"{ModFolder}\{name.Substring("mod/".Length)}", ReadAll(stream)));
        }

        return new Bundle(ModInfo.Version, loader.Substring("loader/".Length), files);
    }

    /// <summary>Unpacks the mod loader and switches it off, so that the normal game stays normal.</summary>
    internal static List<BundleFile> ReadLoader(Stream stream)
    {
        var files = new List<BundleFile>();
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        foreach (var entry in archive.Entries)
        {
            // Folders have no name. The list of changes and the .xml files are only of use to developers.
            if (entry.Name.Length == 0 || entry.FullName == "changelog.txt" || entry.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            using var content = entry.Open();
            var bytes = ReadAll(content);
            files.Add(new BundleFile(entry.FullName, entry.FullName == LoaderSettings ? SwitchOff(bytes) : bytes));
        }

        return files;
    }

    internal static byte[] SwitchOff(byte[] settings)
    {
        var text = Encoding.UTF8.GetString(settings);
        var pattern = new Regex(@"^enabled[ \t]*=[ \t]*true(?=\r?$)", RegexOptions.Multiline);
        if (pattern.Matches(text).Count != 1)
        {
            throw new InvalidDataException($"{LoaderSettings} does not look as expected, so the mod loader cannot be switched off.");
        }

        return Encoding.UTF8.GetBytes(pattern.Replace(text, "enabled = false"));
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
