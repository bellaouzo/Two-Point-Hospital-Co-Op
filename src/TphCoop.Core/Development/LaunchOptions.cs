using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TphCoop.Core.Development;

/// <summary>Command line options for running test copies of the game.</summary>
public sealed class LaunchOptions
{
    public const string ProfileArgument = "-coop-profile";
    public const string SelfTestArgument = "-coop-selftest";

    private static readonly Regex ValidProfile = new("^[A-Za-z0-9_][A-Za-z0-9_-]{0,31}$");

    private LaunchOptions(string? profile, bool selfTest)
    {
        Profile = profile;
        SelfTest = selfTest;
    }

    /// <summary>Name of the separate save profile, or null to use the normal game data.</summary>
    public string? Profile { get; }

    public bool SelfTest { get; }

    /// <exception cref="ArgumentException">
    /// The profile is missing or invalid. Callers must stop instead of falling back to the real saves.
    /// </exception>
    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        string? profile = null;
        var selfTest = false;

        for (var i = 0; i < arguments.Count; i++)
        {
            if (Is(arguments[i], SelfTestArgument))
            {
                selfTest = true;
            }
            else if (Is(arguments[i], ProfileArgument))
            {
                var value = i + 1 < arguments.Count ? arguments[++i] : "";

                // The name becomes a folder, so it must not be able to leave the profiles folder.
                if (!ValidProfile.IsMatch(value))
                {
                    throw new ArgumentException(
                        $"{ProfileArgument} needs a name of 1 to 32 letters, digits, '-' or '_' (not starting with '-'), but got '{value}'.");
                }

                profile = value;
            }
        }

        return new LaunchOptions(profile, selfTest);
    }

    private static bool Is(string argument, string name) =>
        string.Equals(argument, name, StringComparison.OrdinalIgnoreCase);
}
