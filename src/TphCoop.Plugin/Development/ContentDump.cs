using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TH20;
using TphCoop.Plugin.Session;

namespace TphCoop.Plugin.Development;

/// <summary>Writes down which parts of the game belong to a DLC, and what of that a career shows now.</summary>
internal static class ContentDump
{
    public static void Write(App app, string path)
    {
        var lines = new List<string> { $"Filter: {(ContentFilter.IsActive ? "on" : "off")}" };
        foreach (var dlc in app.DLCManager.AvailableItems.Where(item => !item.IsNull()).Select(item => item.Instance))
        {
            lines.Add($"DLC {dlc.AppID} {dlc.Name.Translation}: {(DLCUtils.IsDLCInstalled(dlc) ? "available" : "not available")}");
        }

        foreach (var level in app.Metagame.LevelList.Levels.Select(level => level.Instance))
        {
            var illnesses = level.GetCharacterManagerConfig()._weightedIllnesses
                .Where(illness => !illness.Definition.IsNull() && !illness.Definition.Instance.DLCPackRequired.IsNull())
                .Select(illness => illness.Definition.Instance.Name).ToList();
            lines.Add(
                $"Hospital {level.UniqueId} {level.GetDisplayName()}: {Name(level.GetRequiredDlcPack())}, " +
                $"playable {level.IsPlayable(app.Metagame)}, visible {level.IsVisible(app.Metagame)}, DLC illnesses {illnesses.Count}: {string.Join(", ", illnesses)}");
        }

        foreach (var room in app.Metagame.RoomDatabase.Instance.Rooms.Where(room => room != null && !room.Instance.DlcPackRequired.IsNull()))
        {
            lines.Add($"Room {room.Instance._type}: {Name(room.Instance.DlcPackRequired.Instance)}");
        }

        var items = app.Metagame.RoomItemDatabase.Instance.RoomItems.Where(item => item != null).Select(item => item.Instance).ToList();
        lines.Add($"Items: {items.Count}, of a DLC {items.Count(item => !item.DlcPackRequired.IsNull())}, of Prime {items.Count(item => item.PrimeEntitlementRequired > 0)}");

        if (app.Level is { } hospital)
        {
            var available = hospital.WorldState.AvailableRoomItems;
            lines.Add(
                $"In this hospital: rooms {hospital.WorldState.AvailableRooms.Count}, of a DLC {hospital.WorldState.AvailableRooms.Count(room => !room.DlcPackRequired.IsNull())}, " +
                $"items {available.Count}, of a DLC {available.Count(item => !item.DlcPackRequired.IsNull())}, of Prime {available.Count(item => item.PrimeEntitlementRequired > 0)}");
            lines.Add($"Problem: {ContentFilter.FindProblem(app) ?? "none"}");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, lines);
    }

    private static string Name(DLCItemDefinition? dlc) => dlc == null ? "base game" : dlc.Name.Translation;
}
