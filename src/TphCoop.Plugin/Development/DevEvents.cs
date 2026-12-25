using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;

namespace TphCoop.Plugin.Development;

/// <summary>
/// Tells the game that something happened, without doing it. On a guest nothing but the picture may change. Two dumps, one
/// before and one after, show every part of the game that is missing in the list of what only the host does.
/// </summary>
internal static class DevEvents
{
    /// <summary>Orders to do something, steps of the player's own building, and content that a career unlocks.</summary>
    private static readonly string[] s_notNews =
    {
        "OnEnter", "OnBegin", "OnCursor", "OnMoveRoom", "OnAcceptRoom", "OnCancelRoom", "OnBuildMode", "OnStopRoom", "OnRoomDrag",
        "OnRoomItemDestroy", "OnRoomItemCancel", "OnRoomItemPlac", "OnDestroyCharacter", "OnStaffPromote", "OnRequestStaffDrop",
        "OnStaffCancelPickup", "OnStaffPickup", "OnAdd", "OnRemove", "OnRoomEdit", "OnRoomCancelled",
    };

    private static readonly ManualLogSource s_log = PluginLog.For("Events");

    public static void Raise(Level level, string name)
    {
        var raised = 0;
        foreach (var source in new object[] { level.BuildEvents, level.CharacterEvents, level.TimelineManager })
        {
            foreach (var field in source.GetType().GetFields(AccessTools.allDeclared))
            {
                if (typeof(Delegate).IsAssignableFrom(field.FieldType) && !field.IsStatic
                    && (name == "all" ? !IsOrder(field.Name) : field.Name == name))
                {
                    raised += Raise(level, field.Name, (Delegate?)field.GetValue(source)) ? 1 : 0;
                }
            }
        }

        if (name != "all")
        {
            level.CameraLogic.SetFocalPoint(RoomToTry(level).GetMenuAnchorPosition(), snap: true);
        }

        s_log.LogInfo($"{raised} events");
    }

    public static void WriteIds(Level level, string path)
    {
        var entities = (List<Entity>)AccessTools.Field(typeof(EntityManager), "_entities").GetValue(level.EntityManager);
        var next = AccessTools.Field(typeof(EntityManager), "_currentID").GetValue(level.EntityManager);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllLines(path, entities.OrderBy(entity => entity.ID).Select(entity => $"{entity.ID} {entity.GetType().Name}").Append($"next {next}"));
    }

    private static bool IsOrder(string name) =>
        name == "OnRoomItemDestroy" || s_notNews.Any(start => name.StartsWith(start, StringComparison.Ordinal) && name != "OnRoomItemDestroyed");

    private static bool Raise(Level level, string name, Delegate? handlers)
    {
        if (handlers == null)
        {
            return false;
        }

        var types = handlers.GetType().GetMethod("Invoke")!.GetParameters().Select(parameter => parameter.ParameterType).ToList();
        var values = types.Select((type, index) => Sample(level, name, type, index)).ToArray();
        if (values.Any(value => value == null))
        {
            s_log.LogInfo($"{name}: nothing here to try it with ({string.Join(", ", types.Select(type => type.Name))})");
            return false;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                handler.DynamicInvoke(values);
            }
            catch (TargetInvocationException exception)
            {
                s_log.LogWarning($"{name}: {handler.Method.DeclaringType?.Name}.{handler.Method.Name} failed: {exception.InnerException?.Message}");
            }
        }

        return true;
    }

    private static Room RoomToTry(Level level) =>
        level.WorldState.AllRooms.First(room => !room.Definition.IsHospital && room.StaffMembers.Count > 0);

    private static object? Sample(Level level, string name, Type type, int index)
    {
        var people = level.CharacterManager;
        var room = RoomToTry(level);
        var item = room.FloorPlan.Items.FirstOrDefault(item => item.MaintenanceLevel != null) ?? room.FloorPlan.Items[0];
        return type switch
        {
            _ when type == typeof(Room) => room,
            _ when type == typeof(RoomItem) => item,
            _ when type == typeof(FloorPlan) => room.FloorPlan,
            _ when type == typeof(Patient) => people.Patients[0],
            _ when type == typeof(Staff) => room.StaffMembers[0],
            _ when type == typeof(Character) => name.Contains("Ghost") ? null : people.Patients[0],
            _ when type == typeof(List<Staff>) => room.StaffMembers.ToList(),
            _ when type == typeof(IllnessDefinition) => people.Patients[0].Illness,
            _ when type == typeof(HospitalPlot) => level.WorldState.HospitalPlots.FirstOrDefault(),
            _ when type == typeof(Job) => room.StaffMembers[0].CurrentJob,
            _ when type == typeof(CharacterAttributes.Type) => CharacterAttributes.Type.Thirst,
            _ when type == typeof(UnityEngine.Vector3) => room.StaffMembers[0].Position,

            // The first day of the year after this one, because month and year end do the most.
            _ when type == typeof(int) && name == "OnTimelineUpdated" => index == 2 ? level.TimelineManager.Year + 1 : 0,
            _ when type == typeof(int) => 5000,
            _ when type == typeof(float) => 0.5f,
            _ when type == typeof(double) => 5.0,
            _ when type == typeof(bool) => true,
            _ => null,
        };
    }
}
