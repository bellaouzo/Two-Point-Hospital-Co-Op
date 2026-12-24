using System;
using System.Collections;
using System.IO;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Session;

namespace TphCoop.Plugin.Development;

/// <summary>The steps of a scripted test run that take snapshots and load them like normal saves.</summary>
internal sealed class DevSnapshot
{
    private readonly string _profile;

    public DevSnapshot(string profileFolder) => _profile = profileFolder;

    public void Take(App app, string name)
    {
        var snapshot = SnapshotCapture.Take(app);
        var folder = Path.Combine(_profile, "snapshots", name);
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "career.csav"), snapshot.Career);
        File.WriteAllBytes(Path.Combine(folder, snapshot.LevelId + ".sav"), snapshot.Level);
    }

    /// <summary>Puts a snapshot into slot 1 of the test profile, in place of what is there.</summary>
    public void Use(App app, string name)
    {
        var find = AccessTools.Method(typeof(SaveSystem), "SaveLocationForSlot")
            ?? throw new MissingMethodException(nameof(SaveSystem), "SaveLocationForSlot");
        var slot = Path.GetFullPath((string)find.Invoke(null, new object[] { 0 }));
        if (!slot.StartsWith(Path.GetFullPath(_profile) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"'{slot}' is not in the test profile.");
        }

        foreach (var file in Directory.GetFiles(slot))
        {
            File.Delete(file);
        }

        foreach (var file in Directory.GetFiles(Path.Combine(_profile, "snapshots", name)))
        {
            File.Copy(file, Path.Combine(slot, Path.GetFileName(file)));
        }

        app.SaveSystem.Refresh();
    }

    public IEnumerator QuitToMenu(App app)
    {
        app.QuitToMenuDontSave();
        while (!app.OpeningScreen.IsVisible || App.IsQuitting || app.Level != null)
        {
            yield return null;
        }

        // The menu fades in, and a hospital cannot be opened before that.
        yield return new UnityEngine.WaitForSecondsRealtime(2);
    }
}
