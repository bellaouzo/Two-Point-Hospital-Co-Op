using System;
using BepInEx.Logging;
using TphCoop.Core.Session;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>Keeps the current session going, once per frame, and tells the player when it ends.</summary>
internal sealed class SessionRunner : MonoBehaviour
{
    private readonly ManualLogSource _log = PluginLog.For("Session");
    private string _roleBefore = "";

    /// <summary>Null when this player neither hosts nor joins.</summary>
    public CoopSession? Current { get; private set; }

    /// <summary>Why the last connection ended. Null while there was none since the session started.</summary>
    public SessionEnd? LastEnd { get; private set; }

    public static SessionRunner Prepare(GameObject host) => host.AddComponent<SessionRunner>();

    public void Begin(CoopSession session)
    {
        if (Current != null)
        {
            throw new InvalidOperationException("There already is a session.");
        }

        _roleBefore = PluginLog.Role;
        PluginLog.Role = session.IsHost ? "host" : "client";
        LastEnd = null;
        Current = session;
        session.Joined += OnJoined;
        session.Trouble += details => _log.LogWarning($"Bad data: {details}");
        session.Ended += OnEnded;
        _log.LogInfo(session.IsHost ? "Waiting for a player" : "Connecting");
    }

    private void Update()
    {
        if (Current is not { } session)
        {
            return;
        }

        try
        {
            session.Update(Time.realtimeSinceStartupAsDouble);
        }
        catch (Exception exception)
        {
            // A mistake in the mod must not repeat every frame or stop the game.
            _log.LogError($"The session failed: {exception}");
            session.Dispose();
            PlayerNotice.Show(gameObject, "Co-op stopped because of an error in the mod. Details are in coop.log.");
        }

        if (session.State == SessionState.Closed)
        {
            Current = null;
            _log.LogInfo("Session closed");
            PluginLog.Role = _roleBefore;
        }
    }

    private void OnDestroy() => Current?.Dispose();

    private void OnJoined()
    {
        _log.LogInfo($"Joined, session {Current!.SessionId:x8}");
        PlayerNotice.Hide(gameObject);
    }

    private void OnEnded(SessionEnd end)
    {
        LastEnd = end;
        _log.LogInfo($"Ended ({end.Reason}): {end.Message}");
        if (end.Reason != EndReason.Left)
        {
            PlayerNotice.Show(gameObject, end.Message);
        }
    }
}
