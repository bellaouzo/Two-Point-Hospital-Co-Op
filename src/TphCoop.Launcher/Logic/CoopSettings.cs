using System;
using System.Globalization;
using System.IO;
using System.Linq;
using TphCoop.Core.Transport;

namespace TphCoop.Launcher.Logic;

/// <summary>The settings that the mod reads when the game starts.</summary>
internal sealed class CoopSettings
{
    public const string RelativePath = @"BepInEx\config\tphcoop.cfg";
    public const int MaxTextLength = 32;

    private const string PasswordNote =
        "Filled in when you host or join by IP address. This file is not protected, so do not reuse a real password.";

    private const string Bool = "Boolean", Text = "String", Number = "Int32";

    public bool SkipIntro { get; set; } = true;

    /// <summary>Empty for the Steam name.</summary>
    public string Name { get; set; } = "";

    public int Port { get; set; } = DirectIpTransport.DefaultPort;

    /// <summary>Empty for none.</summary>
    public string Password { get; set; } = "";

    /// <summary>The mod and the launcher write more into their logs.</summary>
    public bool IsVerbose { get; set; }

    public static CoopSettings Load(string gameFolder)
    {
        var file = ConfigFile.Load(Path.Combine(gameFolder, RelativePath));
        return new CoopSettings
        {
            SkipIntro = !bool.TryParse(file.Get("Start", "SkipIntro"), out var skip) || skip,
            Name = file.Get("Player", "Name") ?? "",
            Port = TryReadPort(file.Get("Connection", "Port") ?? "", out var port) ? port : DirectIpTransport.DefaultPort,
            Password = file.Get("Connection", "Password") ?? "",
            IsVerbose = bool.TryParse(file.Get("Logging", "Verbose"), out var verbose) && verbose,
        };
    }

    public void Save(string gameFolder)
    {
        var path = Path.Combine(gameFolder, RelativePath);
        var file = ConfigFile.Load(path);
        file.Set("Start", "SkipIntro", SkipIntro ? "true" : "false", "Go straight to loading, without the video, the logo and the legal notice.", Bool, "true");
        file.Set("Player", "Name", Name, "The name your friend sees. Empty for your Steam name.", Text, "");
        var port = Port.ToString(CultureInfo.InvariantCulture);
        file.Set("Connection", "Port", port, "Filled in when you host or join by IP address.", Number, DirectIpTransport.DefaultPort.ToString(CultureInfo.InvariantCulture));
        file.Set("Connection", "Password", Password, PasswordNote, Text, "");
        file.Set(
            "Logging", "Verbose", IsVerbose ? "true" : "false", "Write more into coop.log: connections, messages and traffic. Only needed to find a problem.", Bool, "false");
        file.Save(path);
    }

    public static bool TryReadPort(string text, out int port) =>
        int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out port) && port is > 0 and <= 65535;

    /// <summary>
    /// Returns what is wrong with a name or password, or null. The mod loader cuts off spaces at the ends of a value, and it
    /// loses backslashes when it saves the file itself.
    /// </summary>
    public static string? FindProblem(string text) =>
        text != text.Trim() ? "Remove the space at the start or end."
        : text.Contains("\\") ? "The \\ character does not work here."
        : text.Any(char.IsControl) ? "Remove the special characters."
        : null;
}
