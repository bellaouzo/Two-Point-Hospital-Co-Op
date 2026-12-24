using System;
using System.IO;
using System.Security.Cryptography;

namespace TphCoop.Core;

/// <summary>
/// The one game build the mod is made for. Patches rely on private code, so on any other build co-op stays off.
/// </summary>
public static class GameBuild
{
    public const string SupportedVersion = "1.29.52+2022-06-10.1022";

    /// <summary>SHA-256 of Assembly-CSharp.dll in that build.</summary>
    public const string SupportedCodeHash = "8f9a43822ec441e629de076116025d7936a055be154a845e6d74ff22fb3145a2";

    /// <summary>Returns null when co-op can run, or the reason to show to the player.</summary>
    public static string? FindProblem(string version, string codeHash)
    {
        version = version.Trim();
        if (version != SupportedVersion)
        {
            return $"Co-op is off. It needs game version {SupportedVersion}, but this is {(version.Length == 0 ? "unknown" : version)}.";
        }

        return string.Equals(codeHash, SupportedCodeHash, StringComparison.OrdinalIgnoreCase)
            ? null
            : $"Co-op is off. The game's version is right, but its code is different from the supported one (Assembly-CSharp.dll {Shorten(codeHash)}).";
    }

    /// <summary>The hash as bytes, the way the handshake sends it.</summary>
    public static byte[] HashBytes(string hash)
    {
        var bytes = new byte[hash.Length / 2];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(hash.Substring(i * 2, 2), 16);
        }

        return bytes;
    }

    public static string HashFile(string path)
    {
        using var file = File.OpenRead(path);
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
    }

    private static string Shorten(string hash) => hash.Length > 12 ? hash.Substring(0, 12) : hash;
}
