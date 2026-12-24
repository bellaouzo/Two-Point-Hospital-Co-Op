using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using BepInEx;
using Steamworks;
using TH20;
using TphCoop.Core;
using TphCoop.Core.Session;

namespace TphCoop.Plugin.Session;

/// <summary>Collects what the handshake compares between the two PCs.</summary>
internal static class LocalPlayer
{
    private static byte[]? s_contentHash;
    private static byte[]? s_codeHash;

    public static PlayerIdentity Describe(App app) => Describe(app, FindName());

    public static PlayerIdentity Describe(App app, string playerName)
    {
        s_codeHash ??= GameBuild.HashBytes(GameBuild.HashFile(Path.Combine(Paths.ManagedPath, "Assembly-CSharp.dll")));
        s_contentHash ??= HashContent(app.AssetIDs.Keys);
        return new PlayerIdentity(
            ModInfo.Version, File.ReadAllText(Path.Combine(Paths.GameRootPath, "version.txt")).Trim(), s_codeHash, s_contentHash, playerName);
    }

    /// <summary>The name from the settings, else the Steam name, or "Player" without Steam.</summary>
    private static string FindName()
    {
        if (ModSettings.Name.Length > 0)
        {
            return ModSettings.Name;
        }

        try
        {
            return OnlineManager.IsInitializedAndLoggedOn() ? SteamFriends.GetPersonaName() : "Player";
        }
        catch (InvalidOperationException)
        {
            return "Player";
        }
    }

    /// <summary>
    /// The game gives every piece of content a fixed ID when it starts, and saves use the same IDs. Nothing is added
    /// later, not even with DLC or custom items. The order can differ, so the IDs are sorted.
    /// </summary>
    private static byte[] HashContent(IEnumerable<int> ids)
    {
        var sorted = ids.OrderBy(id => id).ToArray();
        var bytes = new byte[sorted.Length * sizeof(int)];
        Buffer.BlockCopy(sorted, 0, bytes, 0, bytes.Length);
        using var sha = SHA256.Create();
        return sha.ComputeHash(bytes);
    }
}
