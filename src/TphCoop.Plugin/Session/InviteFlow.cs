using System;
using BepInEx.Logging;
using TH20;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Menu;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Takes a player who accepted an invite from wherever they are to the main menu, and joins from there. Asks first when that
/// ends something.
/// </summary>
internal sealed class InviteFlow : MonoBehaviour
{
    private readonly ManualLogSource _log = PluginLog.For("Invite");
    private App? _app;
    private SessionRunner _runner = null!;
    private Action? _join;
    private bool _isAsking;
    private bool _agreed;

    public static InviteFlow Prepare(GameObject host, SessionRunner runner)
    {
        var flow = host.AddComponent<InviteFlow>();
        flow._runner = runner;
        MainMenuPatch.Reached += app => flow._app = app;
        return flow;
    }

    /// <param name="join">Called in the main menu, when there is no session.</param>
    public void Accept(Action join)
    {
        _log.LogInfo("Accepted an invite");
        _join = join;
        _agreed = false;
    }

    private void Update()
    {
        if (_join == null || _isAsking || _app == null || _app.IsLoading || App.IsQuitting || CareerStart.IsBusy(_app))
        {
            return;
        }

        try
        {
            Continue(_app);
        }
        catch (Exception exception)
        {
            _join = null;
            PluginLog.Caught(nameof(InviteFlow), exception);
        }
    }

    private void Continue(App app)
    {
        if (_runner.Current == null && !_runner.IsIdle)
        {
            // On the way back from a visit.
            return;
        }

        var isInMenu = app.OpeningScreen.IsVisible;
        if (_runner.IsIdle && isInMenu)
        {
            var join = _join!;
            _join = null;
            join();
        }
        else if (!_agreed)
        {
            Ask(app, isInMenu);
        }
        else if (_runner.Current != null)
        {
            _runner.Current.Leave();
        }
        else
        {
            app.QuitToMenu();
        }
    }

    private void Ask(App app, bool isInMenu)
    {
        if (app.MessageBox.IsVisibleOrClosing)
        {
            return;
        }

        var isGuest = _runner.Current is { IsHost: false };
        var leaving = _runner.Current == null ? "" : isGuest ? "You leave the hospital you are visiting. " : "You stop hosting. ";
        var saving = isInMenu || isGuest ? ""
            : app.GameMode?.AllowGameToBeSaved() == false ? "This hospital cannot be saved, so your progress in it is lost. "
            : "Your own hospital is saved first. ";
        _isAsking = true;
        app.MessageBox.ShowAsYesNo("Co-op", $"Join your friend now? {leaving}{saving}".Trim(), "Join", "Cancel", () => Answer(true), () => Answer(false));
    }

    private void Answer(bool yes)
    {
        _isAsking = false;
        _agreed = yes;
        _join = yes ? _join : null;
    }
}
