using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Session;

/// <summary>
/// Leaves only the base game in co-op, so that both players have the same content. It can hide DLC, Prime items and custom
/// items, and can never make something available. The patches that ask it are in ContentFilterPatches.
/// </summary>
/// <remarks>
/// The game reacts to missing DLC by throwing things away: outfits that staff wear and progress in DLC research. The patches
/// prevent both, because the career belongs to the host.
/// </remarks>
internal static class ContentFilter
{
    private static readonly ManualLogSource s_log = PluginLog.For("Content");
    private static bool s_isOn;

    /// <summary>True while a check has to get the real answer, because the game would change the career otherwise.</summary>
    public static bool IsSuspended { get; set; }

    public static bool IsActive => s_isOn && !IsSuspended;

    /// <summary>Also works in an open hospital: menus show the other selection when they are opened next.</summary>
    public static void Set(App app, bool isOn)
    {
        if (s_isOn == isOn)
        {
            return;
        }

        s_isOn = isOn;
        s_log.LogInfo(isOn ? "Only the base game is available" : "Everything is available again");
        Refresh(app);
    }

    /// <summary>
    /// Returns what in this hospital does not belong to the base game, as a text for the host. Null when there is nothing.
    /// </summary>
    public static string? FindProblem(App app)
    {
        var level = app.Level;
        var dlc = new HashSet<string>();
        void Add(DLCItemDefinition? pack, string kind = "")
        {
            if (pack != null)
            {
                dlc.Add(pack.Name.Translation + kind);
            }
        }

        Add(level.Config.GetRequiredDlcPack());
        var hasPrime = false;
        var hasCustom = false;
        foreach (var room in level.WorldState.AllRooms)
        {
            Add(Get(room.Definition.DlcPackRequired));
            hasCustom |= room.FloorPlanVisual.FloorVisualOverride is FloorVisualOverrideDefinitionUGC
                || room.FloorPlanVisual.WallVisualOverride is WallVisualOverrideDefinitionUGC;
            foreach (var item in room.FloorPlan.Items)
            {
                Add(Get(item.Definition.DlcPackRequired));
                hasPrime |= item.Definition.PrimeEntitlementRequired > 0;
                hasCustom |= item.Definition is RoomItemDefinitionUGC;
            }
        }

        foreach (var staff in level.CharacterManager.StaffMembers)
        {
            var outfit = staff.Visual.CustomisationOption;
            Add(outfit != null && outfit.DlcPackRequired != null ? outfit.DlcPackRequired.Instance : null, " (outfit)");
            hasPrime |= outfit != null && outfit.PrimeEntitlementRequired > 0;
        }

        foreach (var patient in level.CharacterManager.Patients)
        {
            Add(Get(patient.Illness.DLCPackRequired), " (illness)");
        }

        var found = dlc.OrderBy(name => name, StringComparer.CurrentCulture).ToList();
        if (hasPrime)
        {
            found.Add("Prime items");
        }

        if (hasCustom)
        {
            found.Add("custom items");
        }

        return found.Count == 0 ? null : string.Join(", ", found);
    }

    private static DLCItemDefinition? Get(FullInspector.SharedInstance<DLCItemDefinition>? pack) =>
        pack == null || pack.IsNull() ? null : pack.Instance;

    /// <summary>The game decides most of this once, when it loads, so it has to decide again.</summary>
    private static void Refresh(App app)
    {
        var find = AccessTools.Method(typeof(RoomTemplatesManager), "GetUniqueDLCUsedInTemplate")
            ?? throw new MissingMethodException(nameof(RoomTemplatesManager), "GetUniqueDLCUsedInTemplate");
        foreach (var template in app.RoomTemplatesManager.RoomTemplates.Values.SelectMany(templates => templates.Values))
        {
            template.TemplateFloorPlan.DLCItemsToRemove = new List<RoomTemplateItem>();
            template.UsedDLCAppIDs = (List<uint>)find.Invoke(app.RoomTemplatesManager, new object[] { template });
        }

        if (app.Level != null && app.Metagame != null && !app.IsLoading)
        {
            app.Level.WorldState.SetupAvailableItems(app.Metagame);
        }

        if (app.MetagameMap != null && app.MetagameMap.MapUI != null)
        {
            var refresh = AccessTools.Method(typeof(MetagameMapUI), "OnDLCRefreshed")
                ?? throw new MissingMethodException(nameof(MetagameMapUI), "OnDLCRefreshed");
            refresh.Invoke(app.MetagameMap.MapUI, null);
        }
    }
}
