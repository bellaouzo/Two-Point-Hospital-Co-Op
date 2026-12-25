using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Development;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.People;
using TphCoop.Plugin.Session;
using UnityEngine;

namespace TphCoop.Plugin.Development;

/// <summary>Carries out the steps of a scripted test run. Only ever used with a test profile.</summary>
internal sealed class DevScriptRunner : MonoBehaviour
{
    private const float StepTimeout = 120;

    private readonly ManualLogSource _log = PluginLog.For("Script");
    private IReadOnlyList<DevStep> _steps = Array.Empty<DevStep>();
    private string _folder = "";
    private App _app = null!;
    private DevSession _session = null!;
    private DevSnapshot _snapshots = null!;
    private string? _dumpOnLoad;
    private bool _started;

    public static void Prepare(GameObject host, IReadOnlyList<DevStep> steps, string folder, SessionRunner session, InviteFlow invites)
    {
        var runner = host.AddComponent<DevScriptRunner>();
        runner._steps = steps;
        runner._folder = folder;
        session.ThisPcOnly = true;
        runner._session = new DevSession(session, invites);
        runner._snapshots = new DevSnapshot(folder);
        MainMenuPatch.Reached += runner.OnMainMenu;
    }

    private void OnMainMenu(App app)
    {
        if (_started)
        {
            return;
        }

        _started = true;
        _app = app;
        _app.OnLevelLoaded += OnLevelLoaded;
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        foreach (var step in _steps)
        {
            _log.LogInfo($"Step: {step}");
            var work = Start(step);
            var deadline = Time.realtimeSinceStartup + StepTimeout + (step.Name == "wait" ? step.Seconds : step.Name == "film" ? int.Parse(step.Argument.Split(' ')[1]) : 0);
            while (true)
            {
                try
                {
                    if (!work.MoveNext())
                    {
                        break;
                    }

                    if (Time.realtimeSinceStartup > deadline)
                    {
                        throw new TimeoutException($"The step took longer than {StepTimeout} seconds.");
                    }
                }
                catch (Exception exception)
                {
                    GameProcess.StopNow(_log, $"Script failed at '{step}': {exception}");
                    yield break;
                }

                yield return work.Current;
            }
        }

        _log.LogInfo("Script finished");
    }

    // Steps that never yield run in the same frame as the next one, so "dump a; save" sees one single state.
    private IEnumerator Start(DevStep step) => step.Name switch
    {
        "new" => Open(step.Argument, newCareer: true),
        "load" => Open(step.Argument, newCareer: false),
        "wait" => Wait(step.Seconds),
        "screenshot" => Screenshot(step.Argument),
        "status" => Status(),
        "film" => Film(step.Argument.Split(' ')),
        "wait-text" => WaitText(step.Argument),
        "click" => Click(step.Argument),
        "quit-to-menu" => _snapshots.QuitToMenu(_app),
        "host" or "host-with-password" => _session.Host(_app, step.Argument),
        "join" or "join-with-password" => _session.Join(_app, step.Argument),
        "wait-joined" => _session.WaitJoined(),
        "wait-together" => _session.WaitTogether(),
        "wait-ended" => _session.WaitEnded(),
        "stop-joining" => _session.StopJoining(),
        "accept-invite" => _session.AcceptInvite(_app),
        "leave" => _session.Leave(),
        _ => Instant(step),
    };

    private IEnumerator Film(string[] nameAndSeconds) =>
        new DevFilm(_app, Path.Combine(_folder, "film", nameAndSeconds[0])).Run(int.Parse(nameAndSeconds[1]));

    private IEnumerator Instant(DevStep step)
    {
        switch (step.Name)
        {
            case "window":
                var size = step.Argument.Split('x');
                Screen.SetResolution(int.Parse(size[0]), int.Parse(size[1]), false);
                break;
            case "save":
                _app.QuickSaveInstantly();
                break;
            case "dump-content":
                ContentDump.Write(_app, Path.Combine(_folder, "dumps", step.Argument + ".content.txt"));
                break;
            case "give-dlc-outfit":
                DevContent.GiveDlcOutfit(_app);
                break;
            case "quit-game":
                _app.QuitGameDontSave();
                break;
            case "autosave":
                _app.AutoSaveDeferred();
                break;
            case "crash":
                System.Diagnostics.Process.GetCurrentProcess().Kill();
                break;
            case "pause":
                _app.Level.GameTime.IsPausedByUser = true;
                break;
            case "resume":
                _app.Level.GameTime.IsPausedByUser = false;
                break;
            case "hold":
                _app.SetSuperPaused(!_app.GetSuperPaused());
                break;
            case "speed":
                _app.Level.GameTime.TimeScaleIndex = int.Parse(step.Argument);
                break;
            case "dump":
                StateDump.Write(_app, Path.Combine(_folder, "dumps"), step.Argument);
                break;
            case "dump-on-load":
                _dumpOnLoad = step.Argument;
                break;
            case "type":
                DevUi.Type(step.Argument);
                break;
            case "key":
                DevUi.Key(step.Argument);
                break;
            case "dump-ui":
                UiDump.Write(Path.Combine(_folder, "dumps", step.Argument + ".ui.txt"));
                break;
            case "pause-menu":
                _app.Level.HospitalHUDManager.TogglePauseMenu();
                break;
            case "snapshot":
                _snapshots.Take(_app, step.Argument);
                break;
            case "use-snapshot":
                _snapshots.Use(_app, step.Argument);
                break;
            case "add-patients":
                AccessTools.Method(typeof(CharacterManager), "Debug_SpawnSomePatients")
                    .Invoke(_app.Level.CharacterManager, new object[] { new[] { step.Argument } });
                break;
            case "pick-up-staff":
                _app.Level.CharacterEvents.OnStaffPickup(_app.Level.CharacterManager.StaffMembers[0], null);
                break;
            case "edit-room":
                _app.Level.BuildingLogic.TransitionToEditRoomBlueprintState(
                    _app.Level.WorldState.AllRooms.First(room => !room.Definition.IsHospital));
                break;
            case "look-at-person":
                _app.Level.CameraLogic.SetFocalPoint(
                    _app.Level.CharacterManager.AllCharacters[int.Parse(step.Argument)].Transform.position, snap: false);
                break;
            case "make":
                DevPeople.Make(_app.Level, step.Argument);
                break;
            case "dump-people":
                DevPeople.Write(_app.Level, Path.Combine(_folder, "dumps", step.Argument + ".people.txt"));
                break;
            case "network":
                _session.Network = step.Argument;
                break;
            case "raise-event":
                DevEvents.Raise(_app.Level, step.Argument);
                break;
            case "dump-ids":
                DevEvents.WriteIds(_app.Level, Path.Combine(_folder, "dumps", step.Argument + ".ids.txt"));
                break;
            case "log-days":
                _app.Level.TimelineManager.OnTimelineUpdated += (day, month, year) =>
                    _log.LogInfo($"Day {day}/{month}/{year}, time {GameTime.time:0.000}");
                break;
            case "pretend":
                _session.Pretend = step.Argument;
                break;
            case "dump-assets":
                StateDump.WriteAssetTypes(_app, Path.Combine(_folder, "dumps", "asset-types.txt"));
                break;
            case "quit":
                GameProcess.StopNow(_log, "Script finished");
                break;
            default:
                throw new NotSupportedException(step.Name);
        }

        yield break;
    }

    private IEnumerator Open(string levelId, bool newCareer)
    {
        if (_app.Level != null && !newCareer)
        {
            _app.LoadLevel(_app.Level.Config, null, ignoreSave: false);
        }
        else
        {
            // The co-op menu may have opened the career already.
            if (_app.OpeningScreen.IsVisible)
            {
                var start = AccessTools.Method(typeof(OpeningScreen), "StartGame")
                    ?? throw new MissingMethodException(nameof(OpeningScreen), "StartGame");
                _app.OpeningScreen.StartCoroutine((IEnumerator)start.Invoke(_app.OpeningScreen, new object[] { newCareer, 0, true }));
            }

            MetagameStatePlayer? map;
            while ((map = _app.MetagameMap?.StateMachine?.TopState as MetagameStatePlayer) == null || _app.MetagameMap!.IsTransitioning)
            {
                yield return null;
            }

            var level = _app.Metagame.LevelList.GetLevelConfigByID(levelId)
                ?? throw new ArgumentException($"There is no hospital with the ID '{levelId}'.");
            map.LaunchHospital(level);
            yield return null;
        }

        while (_app.IsLoading || _app.Level == null || _app.MetagameMap.IsVisible || _app.MetagameMap.IsTransitioning)
        {
            yield return null;
        }

        if (_app.Level.UniqueID != levelId)
        {
            throw new InvalidOperationException($"Hospital {_app.Level.UniqueID} was opened instead.");
        }
    }

    private void OnLevelLoaded(Level level, bool fromSave)
    {
        if (_dumpOnLoad == null)
        {
            return;
        }

        StateDump.Write(_app, Path.Combine(_folder, "dumps"), _dumpOnLoad);
        _dumpOnLoad = null;
    }

    private static IEnumerator Click(string text)
    {
        // Menus slide in, and a new page gets its layout at the end of the frame.
        var deadline = Time.realtimeSinceStartup + 5;
        string? problem;
        do
        {
            yield return null;
            yield return null;
            problem = DevUi.TryClick(text);
        }
        while (problem != null && Time.realtimeSinceStartup < deadline);

        if (problem != null)
        {
            throw new InvalidOperationException(problem);
        }
    }

    private static IEnumerator WaitText(string text)
    {
        while (!DevUi.Shows(text))
        {
            yield return null;
        }
    }

    private static IEnumerator Wait(float seconds)
    {
        var end = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < end)
        {
            yield return null;
        }
    }

    private IEnumerator Screenshot(string name)
    {
        var path = Path.Combine(_folder, name + ".png");
        File.Delete(path);
        ScreenCapture.CaptureScreenshot(path);
        while (!File.Exists(path))
        {
            yield return null;
        }
    }

    private IEnumerator Status()
    {
        var frames = Time.frameCount;
        var start = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup < start + 2)
        {
            yield return null;
        }

        var fps = (Time.frameCount - frames) / (Time.realtimeSinceStartup - start);
        _log.LogInfo($"Status: {fps:0} fps, focused {Application.isFocused}, window {Screen.width}x{Screen.height}");

        var saves = _app.SaveSystem.SaveFiles.Select(save => Path.GetFileName(save.FilePath)).OrderBy(name => name);
        _log.LogInfo($"Status: saves in slot {_app.SaveSystem.CurrentSaveSlot + 1}: {string.Join(", ", saves)}");

        if (_app.Level is { } level)
        {
            var date = level.TimelineManager;
            _log.LogInfo(
                $"Status: hospital {level.UniqueID}, day {date.Day}/{date.Month}/{date.Year}, balance {level.FinanceManager.Balance}, " +
                $"game time {level.GameTime.CurrentGameTime:0}, organisation '{level.OrganisationName}'");

            var people = level.CharacterManager.AllCharacters;
            _log.LogInfo($"Status: {people.Count} people, {PeopleSync.Current?.Status}, time scale {Time.timeScale}, paused {level.GameTime.IsPausedByUser}, speed {level.GameTime.TimeScaleIndex}, camera at {level.CameraLogic.GetFocalPoint()}");
        }
    }
}
