using System;
using System.Collections.Generic;
using System.Linq;
using Steamworks;

namespace TphCoop.SteamTest;

/// <summary>The player's friends, for the screen only.</summary>
internal static class Friends
{
    public static IReadOnlyList<CSteamID> Online() => All()
        .Where(friend => SteamFriends.GetFriendPersonaState(friend) != EPersonaState.k_EPersonaStateOffline)
        .OrderBy(SteamFriends.GetFriendPersonaName, StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    /// <summary>Friends who host with this tool right now, with their lobbies.</summary>
    public static IReadOnlyList<(CSteamID Friend, CSteamID Lobby)> Hosting()
    {
        var found = new List<(CSteamID, CSteamID)>();
        foreach (var friend in All())
        {
            if (SteamFriends.GetFriendGamePlayed(friend, out var game) && game.m_gameID.AppID() == SteamUtils.GetAppID() && game.m_steamIDLobby.IsValid())
            {
                found.Add((friend, game.m_steamIDLobby));
            }
        }

        return found;
    }

    private static IEnumerable<CSteamID> All() => Enumerable.Range(0, SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate))
        .Select(i => SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate));
}
