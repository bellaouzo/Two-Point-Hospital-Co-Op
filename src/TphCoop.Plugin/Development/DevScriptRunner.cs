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
    private string? _dumpOnLoad;
    private bool _started;

    public static void Prepare(GameObject host, IReadOnlyList<DevStep> steps, string folder, SessionRunner session)
    {
        var runner = host.AddComponent<DevScriptRunner>();
        runner._steps = steps;
        runner._folder = folder;
        runner._session = new DevSession(session);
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
            var deadline = Time.realtimeSinceStartup + StepTimeout + (step.Name == "wait" ? step.Seconds : 0);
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
        "host" or "host-with-password" => _session.Host(_app, step.Argument),
        "join" or "join-with-password" => _session.Join(_app, step.Argument),
        "wait-joined" => _session.WaitJoined(),
        "wait-ended" => _session.WaitEnded(),
        "leave" => _session.Leave(),
        _ => Instant(step),
    };

    private IEnumerator Instant(DevStep step)
    {
        switch (step.Name)
        {
            case "save":
                _app.QuickSaveInstantly();
                break;
            case "pause":
                _app.Level.GameTime.IsPausedByUser = true;
                break;
            case "resume":
                _app.Level.GameTime.IsPausedByUser = false;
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
            var start = AccessTools.Method(typeof(OpeningScreen), "StartGame")
                ?? throw new MissingMethodException(nameof(OpeningScreen), "StartGame");
            _app.OpeningScreen.StartCoroutine((IEnumerator)start.Invoke(_app.OpeningScreen, new object[] { newCareer, 0, true }));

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
        }
    }
}
