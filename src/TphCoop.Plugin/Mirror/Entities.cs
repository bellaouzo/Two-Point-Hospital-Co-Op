using System;
using System.Collections.Generic;
using HarmonyLib;
using TH20;
using TphCoop.Core.Sync;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;

namespace TphCoop.Plugin.Mirror;

/// <summary>Finds rooms, items and people by the ID that both games share, and gives a guest's own things other IDs.</summary>
internal static class Entities
{
    private static readonly AccessTools.FieldRef<EntityManager, List<Entity>> s_saved =
        AccessTools.FieldRefAccess<EntityManager, List<Entity>>("_entities");

    private static readonly Dictionary<int, Entity> s_byId = new();
    private static EntityManager? s_manager;
    private static EntityIdSource s_ids = new();
    private static EntityIdSource s_personIds = new();

    public static readonly Type[] Patches = { typeof(AddPatch), typeof(RemovePatch), typeof(PersonPatch) };

    /// <summary>For a guest, before the host's hospital opens.</summary>
    public static void StartVisit()
    {
        Forget();
        s_ids = new EntityIdSource();
        s_personIds = new EntityIdSource();
    }

    /// <summary>Lets go of the hospital. The next search starts a new table.</summary>
    public static void Forget()
    {
        s_manager = null;
        s_byId.Clear();
    }

    /// <summary>
    /// Null when there is no such thing any more. Only what is saved has a shared ID, so scenery and blueprints are never found.
    /// </summary>
    public static T? Find<T>(Level level, int id)
        where T : Entity
    {
        if (s_manager != level.EntityManager)
        {
            Forget();
            s_manager = level.EntityManager;
            foreach (var entity in s_saved(s_manager))
            {
                s_byId[entity.ID] = entity;
            }
        }

        return !EntityIdSource.IsLocal(id) && s_byId.TryGetValue(id, out var found) ? found as T : null;
    }

    /// <summary>For a guest: whatever <paramref name="create"/> makes gets these IDs of the host, in this order.</summary>
    public static void Create(IEnumerable<int> hostIds, Action create) => s_ids.Create(hostIds, create);

    [HarmonyPatch(typeof(EntityManager), nameof(EntityManager.AddEntity))]
    internal static class AddPatch
    {
        /// <summary>Leaves the game's own counter alone, so that it stays the same as on the host.</summary>
        [HarmonyPrefix]
        private static bool Prefix(Entity entity, List<Entity> ____entities, List<Entity> ____entitiesDontSave, ref int __result)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                __result = s_ids.Next();
                (entity.ShouldSave() ? ____entities : ____entitiesDontSave).Add(entity);
                return false;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AddPatch), exception);
                return true;
            }
        }

        [HarmonyPostfix]
        private static void Postfix(EntityManager __instance, Entity entity, int __result)
        {
            try
            {
                if (s_manager == __instance && entity.ShouldSave())
                {
                    s_byId[__result] = entity;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AddPatch), exception);
            }
        }
    }

    [HarmonyPatch(typeof(EntityManager), nameof(EntityManager.RemoveEntity))]
    internal static class RemovePatch
    {
        [HarmonyPostfix]
        private static void Postfix(EntityManager __instance, Entity entity)
        {
            try
            {
                if (s_manager == __instance)
                {
                    s_byId.Remove(entity.ID);
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(RemovePatch), exception);
            }
        }
    }

    /// <summary>People have a second number, and the host counts it.</summary>
    [HarmonyPatch(typeof(CharacterManager), nameof(CharacterManager.TakeNextCharacterID))]
    internal static class PersonPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(ref int __result)
        {
            try
            {
                if (VisitGuard.IsActive)
                {
                    __result = s_personIds.Next();
                    return false;
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(PersonPatch), exception);
            }

            return true;
        }
    }
}
