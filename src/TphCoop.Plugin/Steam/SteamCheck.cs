using System;
using System.Diagnostics;
using Microsoft.Win32;
using Steamworks;
using TH20;

namespace TphCoop.Plugin.Steam;

/// <summary>Finds out whether the game runs through the Steam app on this PC, with the account that is signed in there.</summary>
internal static class SteamCheck
{
    private const string ActiveProcess = @"Software\Valve\Steam\ActiveProcess";

    public static bool IsAvailable()
    {
        try
        {
            return OnlineManager.IsInitializedAndLoggedOn()
                && SteamUser.GetSteamID().GetAccountID().m_AccountID is var account && account != 0 && account == SignedInAccount();
        }
        catch (InvalidOperationException)
        {
            // Steam is not running.
            return false;
        }
    }

    private static uint SignedInAccount()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ActiveProcess);
        return key?.GetValue("pid") is int pid && pid != 0 && IsRunning(pid) && key.GetValue("ActiveUser") is int user ? (uint)user : 0;
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
