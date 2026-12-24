using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TphCoop.Core;
using TphCoop.Launcher.Logic;
using Xunit;

namespace TphCoop.Launcher.Tests;

/// <summary>A folder that is deleted after the test.</summary>
public class TestFolder : IDisposable
{
    public TestFolder()
    {
        Root = Path.Combine(Path.GetTempPath(), "tphcoop-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string PathOf(string relative) => Path.Combine(Root, relative);

    public string Write(string relative, string text = "text")
    {
        var path = PathOf(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Every folder, and every file with its hash.</summary>
    public IReadOnlyList<string> List() =>
        Directory.EnumerateFileSystemEntries(Root, "*", SearchOption.AllDirectories)
            .Select(path => path.Substring(Root.Length) + (File.Exists(path) ? " " + GameBuild.HashFile(path) : "\\"))
            .OrderBy(line => line, StringComparer.Ordinal).ToList();

    public virtual void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(Root, true);
        GC.SuppressFinalize(this);
    }
}

/// <summary>A made-up game folder, and an installer with small files.</summary>
public class GameTest : TestFolder
{
    internal const string Plugin = @"BepInEx\plugins\TphCoop\TphCoop.Plugin.dll";

    private protected bool IsRunning { get; set; }

    public GameTest()
    {
        Write("TPH.exe", "not the real game");
        Write("version.txt", GameBuild.SupportedVersion);
        Write("UnityPlayer.dll", "engine");
        Write(@"TPH_Data\Managed\Assembly-CSharp.dll", "code");
    }

    internal static Bundle MakeBundle(string version = "1.0.0", string content = "one", params string[] extra) => new(version, "5.4", new[]
    {
        "winhttp.dll", "doorstop_config.ini", ".doorstop_version", @"BepInEx\core\BepInEx.dll", @"BepInEx\core\0Harmony.dll", Plugin,
    }.Concat(extra).Select(path => new BundleFile(path, System.Text.Encoding.UTF8.GetBytes($"{content} {path}"))).ToList());

    internal Installer Installer(Bundle? bundle = null) => new(bundle ?? MakeBundle(), _ => IsRunning);

    internal InstallState State(Bundle? bundle = null) => InstallStatus.Check(Root, bundle ?? MakeBundle()).State;

    internal static InstallException Fails(InstallProblem problem, Action action)
    {
        var exception = Assert.Throws<InstallException>(action);
        Assert.Equal(problem, exception.Problem);
        Assert.True(exception.IsRestored);
        return exception;
    }
}

/// <summary>Needs the real game code, which is never part of the repository.</summary>
public sealed class RealGameFactAttribute : FactAttribute
{
    public RealGameFactAttribute()
    {
        if (!File.Exists(GameCode))
        {
            Skip = "Needs a game folder in TphCoop.local.props.";
        }
    }

    public static string GameCode { get; } = Path.Combine(
        typeof(RealGameFactAttribute).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(data => data.Key == "GameDir").Value ?? "",
        "TPH_Data", "Managed", "Assembly-CSharp.dll");
}
