using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Session;
using UnityEngine;

namespace TphCoop.Plugin.Mirror;

/// <summary>
/// Turns the hospital of a guest into a picture of the host's: cameras, menus, sounds and effects run, and everything that
/// decides something stands still. The table in docs/ARCHITECTURE.md has the reasons.
/// </summary>
internal static class MirrorPatches
{
    public static readonly Type[] All =
    {
        typeof(SwitchedOffPatch),
        typeof(ComponentsPatch),
        typeof(ComponentsLatePatch),
        typeof(PeoplePatch),
        typeof(WalkingPatch),
        typeof(AdvisorPatch),
        typeof(AnimationEventPatch),
    };

    /// <summary>These only simulate, so a guest does without them.</summary>
    [HarmonyPatch]
    internal static class SwitchedOffPatch
    {
        private static readonly (Type Type, string Method)[] s_switchedOff =
        {
            (typeof(LevelScriptManager), nameof(LevelScriptManager.Update)),
            (typeof(ChallengeManager), nameof(ChallengeManager.Update)),
            (typeof(WorkLifeBalanceManager), nameof(WorkLifeBalanceManager.Update)),
            (typeof(StaffWorkScheduler), nameof(StaffWorkScheduler.Update)),
            (typeof(BehaviourTreePool), nameof(BehaviourTreePool.Tick)),
            (typeof(MonoBeast), nameof(MonoBeast.Update)),
            (typeof(TimerManager), nameof(TimerManager.Update)),
            (typeof(TimelineManager), nameof(TimelineManager.Update)),
            (typeof(JobApplicantManager), nameof(JobApplicantManager.Update)),
            (typeof(AttributesManager), nameof(AttributesManager.Update)),
            (typeof(HospitalPlot), nameof(HospitalPlot.Update)),
            (typeof(ReputationTracker), nameof(ReputationTracker.Update)),

            // An unanswered message answers itself after a while.
            (typeof(Notifications), nameof(Notifications.Update)),
            (typeof(MetagameObjectiveManager), nameof(MetagameObjectiveManager.Update)),

            // Called by animations: a new Mono Beast, and the people who get out of a vehicle.
            (typeof(MonoBeastSpawnEventListener), "SpawnBeast"),
            (typeof(VehicleAnimationEventListener), nameof(VehicleAnimationEventListener.ArrivedEvent)),
        };

        [HarmonyTargetMethods]
        private static IEnumerable<MethodBase> Targets() => s_switchedOff.Select(target =>
            (MethodBase?)AccessTools.DeclaredMethod(target.Type, target.Method)
                ?? throw new MissingMethodException(target.Type.FullName, target.Method));

        [HarmonyPrefix]
        private static bool Prefix()
        {
            try
            {
                return !VisitGuard.IsActive;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(SwitchedOffPatch), exception);
                return false;
            }
        }
    }

    /// <summary>The parts of rooms, items and people.</summary>
    [HarmonyPatch(typeof(EntityManager), nameof(EntityManager.Tick))]
    internal static class ComponentsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(List<Entity> ____tickEntities, List<Entity> ____tickEntitiesDontSave)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                MirrorComponents.Tick(____tickEntities);
                MirrorComponents.Tick(____tickEntitiesDontSave);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(ComponentsPatch), exception);
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(EntityManager), nameof(EntityManager.LateTick))]
    internal static class ComponentsLatePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(List<Entity> ____tickEntities, List<Entity> ____tickEntitiesDontSave)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                MirrorComponents.LateTick(____tickEntities);
                MirrorComponents.LateTick(____tickEntitiesDontSave);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(ComponentsLatePatch), exception);
            }

            return false;
        }
    }

    /// <summary>Arrivals, departures and everything a person does by themselves.</summary>
    [HarmonyPatch(typeof(CharacterManager), nameof(CharacterManager.Update))]
    internal static class PeoplePatch
    {
        [HarmonyPrefix]
        private static bool Prefix(CharacterManager __instance)
        {
            try
            {
                if (!VisitGuard.IsActive)
                {
                    return true;
                }

                MirrorPeople.Update(__instance.AllCharacters);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(PeoplePatch), exception);
            }

            return false;
        }
    }

    /// <summary>Unity moves a walking person without asking the game, so stopping the game's code is not enough.</summary>
    [HarmonyPatch(typeof(NavPath), nameof(NavPath.RestoreFromSave))]
    internal static class WalkingPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NavPath __instance, Character ____character)
        {
            try
            {
                if (VisitGuard.IsActive)
                {
                    MirrorPeople.Hold(__instance, ____character);
                }
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(WalkingPatch), exception);
            }
        }
    }

    /// <summary>The adviser still says what is waiting, but does not look for something to say.</summary>
    [HarmonyPatch(typeof(Advisor), nameof(Advisor.Update))]
    internal static class AdvisorPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(List<AdvisorMessageDefinition> ____urgentMessageList)
        {
            try
            {
                return !VisitGuard.IsActive || ____urgentMessageList.Count > 0;
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AdvisorPatch), exception);
                return false;
            }
        }
    }

    /// <summary>Animations also drop litter, change needs and take money at the right moment. On a guest they only look right.</summary>
    [HarmonyPatch(typeof(AnimationEventListener), nameof(AnimationEventListener.Event))]
    internal static class AnimationEventPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(AnimationEvent animationEvent)
        {
            try
            {
                return !VisitGuard.IsActive || !MirrorPeople.IsSimulation(animationEvent.stringParameter);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(AnimationEventPatch), exception);
                return false;
            }
        }
    }
}
