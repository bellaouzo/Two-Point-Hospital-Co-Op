using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace TphCoop.Core.Development;

/// <summary>Command line options for running test copies of the game.</summary>
public sealed class LaunchOptions
{
    public const string ProfileArgument = "-coop-profile";
    public const string SelfTestArgument = "-coop-selftest";
    public const string ScriptArgument = "-coop-run";

    private static readonly Regex ValidProfile = new("^[A-Za-z0-9_][A-Za-z0-9_-]{0,31}$");

    private LaunchOptions(string? profile, bool selfTest, IReadOnlyList<DevStep> script)
    {
        Profile = profile;
        SelfTest = selfTest;
        Script = script;
    }

    /// <summary>Name of the separate save profile, or null to use the normal game data.</summary>
    public string? Profile { get; }

    public bool SelfTest { get; }

    /// <summary>Steps to carry out at the main menu. Empty unless this is a scripted test run.</summary>
    public IReadOnlyList<DevStep> Script { get; }

    /// <exception cref="ArgumentException">
    /// An option is missing its value or has a bad one. Callers must stop instead of falling back to the real saves.
    /// </exception>
    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        string? profile = null;
        var selfTest = false;
        IReadOnlyList<DevStep> script = Array.Empty<DevStep>();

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
            else if (Is(arguments[i], ScriptArgument))
            {
                script = DevScript.Parse(i + 1 < arguments.Count ? arguments[++i] : "");
            }
        }

        // A script can start a new career over an old one, so it may only ever touch a test profile.
        if (script.Count > 0 && profile == null)
        {
            throw new ArgumentException($"{ScriptArgument} needs {ProfileArgument} as well.");
        }

        return new LaunchOptions(profile, selfTest, script);
    }

    private static bool Is(string argument, string name) =>
        string.Equals(argument, name, StringComparison.OrdinalIgnoreCase);
}
