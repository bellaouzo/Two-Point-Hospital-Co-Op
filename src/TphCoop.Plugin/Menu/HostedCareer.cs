using System;
using BepInEx.Logging;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Menu;

/// <summary>The career that the host picked for the session.</summary>
internal sealed class HostedCareer
{
    private readonly ManualLogSource _log = PluginLog.For("Menu");
    private readonly App _app;
    private readonly SaveSlotScreen _slots;
    private int _slot;
    private bool _isNew;

    public HostedCareer(App app, SaveSlotScreen slots)
    {
        _app = app;
        _slots = slots;
    }

    /// <summary>Lets the player choose in the game's own window.</summary>
    public void Ask(Action chosen) =>
        _slots.Show(_app.SaveSystem, _app.MessageBox, slot => Choose(slot, false, chosen), slot => Choose(slot, true, chosen));

    /// <summary>
    /// Takes the slot that the player chose in the launcher. The launcher only sees files, so the game has the last word: a
    /// career that is there is never replaced, and one that cannot be read is not mistaken for an empty slot.
    /// </summary>
    /// <returns>False when the player has to choose again.</returns>
    public bool TryChoose(int slot, bool isNew)
    {
        var exists = _app.SaveSystem.GetMetagameSaveHeaderForSlot(slot) != null;
        if (!exists && !isNew)
        {
            return false;
        }

        (_slot, _isNew) = (slot, !exists);
        return true;
    }

    /// <summary>Starts the career the way the main menu does. The session goes on in the hospital.</summary>
    public void Open()
    {
        _log.LogInfo(_isNew ? $"Opening a new career in slot {_slot + 1}" : $"Opening the career in slot {_slot + 1}");
        CareerStart.Open(_app, _slot, _isNew);

        // Coming back from the hospital must not start this career over again.
        _isNew = false;
    }

    private void Choose(int slot, bool isNew, Action chosen)
    {
        (_slot, _isNew) = (slot, isNew);
        chosen();
    }
}
