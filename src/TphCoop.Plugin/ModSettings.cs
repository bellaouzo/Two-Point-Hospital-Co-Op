using BepInEx.Configuration;
using TphCoop.Core.Transport;

namespace TphCoop.Plugin;

/// <summary>What players can change, in the file or in the launcher. Read once at the start of the game.</summary>
internal static class ModSettings
{
    public static bool SkipIntro { get; private set; } = true;

    /// <summary>Empty for the Steam name.</summary>
    public static string Name { get; private set; } = "";

    public static int Port { get; private set; } = DirectIpTransport.DefaultPort;

    public static string Password { get; private set; } = "";

    public static bool IsVerbose { get; private set; }

    public static void Read(ConfigFile file)
    {
        SkipIntro = file.Bind(
            "Start", "SkipIntro", true, "Go straight to loading, without the video, the logo and the legal notice.").Value;
        Name = file.Bind("Player", "Name", "", "The name your friend sees. Empty for your Steam name.").Value.Trim();
        Port = file.Bind(
            "Connection",
            "Port",
            DirectIpTransport.DefaultPort,
            new ConfigDescription("Filled in when you host or join by IP address.", new AcceptableValueRange<int>(1, 65535))).Value;
        Password = file.Bind(
            "Connection",
            "Password",
            "",
            "Filled in when you host or join by IP address. This file is not protected, so do not reuse a real password.").Value;
        IsVerbose = file.Bind(
            "Logging", "Verbose", false, "Write more into coop.log: connections, messages and traffic. Only needed to find a problem.").Value;
    }
}
