using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TH20;
using TH20.Assets.Code.Game.Characters;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.People;

namespace TphCoop.Plugin.Mirror;

/// <summary>
/// Sorts the parts of rooms, items and people that the game runs in every frame. On a guest only those run that change
/// nothing but the picture. A part that is in no list does not run.
/// </summary>
internal static class MirrorComponents
{
    private static readonly HashSet<Type> s_visual = new()
    {
        typeof(AnimalMagnetismComponent),
        typeof(AutomaticSlidingDoorsCollision),
        typeof(BlendAnimationControllerComponent),
        typeof(ClownClinicSpotlightsComponent),
        typeof(DebrisEffectComponent),
        typeof(DebrisEffectSaveLoadFixComponent),
        typeof(ElectricShockComponent),
        typeof(FadeCharacterComponent),
        typeof(FootprintSnowComponent),
        typeof(IllnessGreyAnatomyComponent),
        typeof(IllnessLightHeadedComponent),
        typeof(IllnessRemoveParticleComponent),
        typeof(LookAtComponent),
        typeof(PixelateCharacterComponent),
        typeof(RoderickCushionCharacterComponent),
        typeof(RoomItemAnimEventMaterialSwapComponent),
        typeof(RoomItemSellInvalidComponent),
        typeof(RoomItemShrinkComponent),
        typeof(SirenCharacterComponent),
        typeof(SpecialVIPCharacterComponent),
        typeof(StaffChallengeComponent),
        typeof(UnderTheWeatherComponent),

        // Pieces of a machine that blew up. They are not saved.
        typeof(RoomEntityPhysicsComponent),

        // Hangs on this player's own cursor.
        typeof(StaffPickedUpState),
    };

    /// <summary>These show an icon and also decide something. Only the icon is left.</summary>
    private static readonly Dictionary<Type, Action<EntityTickComponent>> s_iconOnly = new()
    {
        [typeof(RoomItemUpgradeComponent)] = part =>
        {
            var item = part.GetOwner<RoomItem>();
            if (item.FloorPlan is not BlueprintFloorPlan)
            {
                item.Level.StatusIconManager.ShowStatusIcon(item, StatusIcon.Type.MachineUpgrade);
            }
        },
        [typeof(WaitForRoomToBeBuiltComponent)] = part =>
        {
            var person = part.GetOwner<Character>();
            person.Level.StatusIconManager.ShowStatusIcon(person, StatusIcon.Type.WaitForBuiltRoom);
        },
    };

    /// <summary>The same for what these do after the animations.</summary>
    private static readonly Dictionary<Type, Action<EntityTickComponent>> s_lateReplacement = new()
    {
        [typeof(GhostComponent)] = Ghosts.Fade,
    };

    private static readonly HashSet<Type> s_simulation = new()
    {
        typeof(AlienComponent),
        typeof(AnachronisticTreatmentComponent),
        typeof(CharacterHappinessComponent),
        typeof(CharacterModifiersComponent),
        typeof(EntityNavFailedComponent),
        typeof(GhostComponent),
        typeof(HordePatientComponent),
        typeof(LowHygieneComponent),
        typeof(MaintenanceTemperatureModifierComponent),
        typeof(PatientTimePortalComponent),
        typeof(RoboJanitorComponent),
        typeof(RoomItemAmbulanceComponent),
        typeof(RoomItemFlammableComponent),
        typeof(RoomItemMaintenanceChallengeComponent),
        typeof(RoomItemMaintenanceComponent),
        typeof(RoomItemRoboKitComponent),
        typeof(RoomLogic),
        typeof(RoomTimeTunnelComponent),
        typeof(SatisfyNeedsComponent),
        typeof(StaffFailedToStartJobComponent),
        typeof(TeleportCharacterComponent),
        typeof(TurnToFaceComponent),
    };

    private static readonly Dictionary<Type, Kind> s_kinds = new();

    private enum Kind
    {
        Unknown,
        Visual,
        IconOnly,
        Simulation,
    }

    public static void Tick(List<Entity> entities)
    {
        // The lists can change while a part runs, so the game counts through them as well.
        for (var i = 0; i < entities.Count; i++)
        {
            var parts = entities[i].TickComponents;
            for (var j = 0; j < parts.Count; j++)
            {
                var part = parts[j];
                var kind = KindOf(part.GetType());
                if (kind is not (Kind.Visual or Kind.IconOnly) || !part.IsComponentTickEnabled())
                {
                    continue;
                }

                try
                {
                    if (kind == Kind.Visual)
                    {
                        part.Tick();
                    }
                    else
                    {
                        s_iconOnly[part.GetType()](part);
                    }
                }
                catch (Exception exception)
                {
                    PluginLog.Caught(part.CachedTypeName, exception);
                }
            }
        }
    }

    public static void LateTick(List<Entity> entities)
    {
        for (var i = 0; i < entities.Count; i++)
        {
            var parts = entities[i].TickComponents;
            for (var j = 0; j < parts.Count; j++)
            {
                var part = parts[j];
                var replacement = s_lateReplacement.TryGetValue(part.GetType(), out var found) ? found : null;
                if ((replacement == null && KindOf(part.GetType()) != Kind.Visual) || !part.IsComponentTickEnabled())
                {
                    continue;
                }

                try
                {
                    if (replacement != null)
                    {
                        replacement(part);
                    }
                    else
                    {
                        part.LateTick();
                    }
                }
                catch (Exception exception)
                {
                    PluginLog.Caught(part.CachedTypeName, exception);
                }
            }
        }
    }

    /// <summary>Parts of this game version that nobody has sorted yet.</summary>
    public static IReadOnlyList<string> FindUnsorted() =>
        AccessTools.GetTypesFromAssembly(typeof(EntityTickComponent).Assembly)
            .Where(type => type.IsSubclassOf(typeof(EntityTickComponent)) && !type.IsAbstract && Sort(type) == Kind.Unknown)
            .Select(type => type.Name).ToList();

    private static Kind KindOf(Type type)
    {
        if (!s_kinds.TryGetValue(type, out var kind))
        {
            s_kinds[type] = kind = Sort(type);
            if (kind == Kind.Unknown)
            {
                PluginLog.For("Mirror").LogWarning($"{type.Name} is in no list, so it does not run");
            }
        }

        return kind;
    }

    /// <summary>A derived class counts as its base class. Only the exact type can have its icon replaced.</summary>
    private static Kind Sort(Type type)
    {
        if (s_iconOnly.ContainsKey(type))
        {
            return Kind.IconOnly;
        }

        for (var current = type; current != null; current = current.BaseType)
        {
            if (s_visual.Contains(current))
            {
                return Kind.Visual;
            }

            if (s_simulation.Contains(current))
            {
                return Kind.Simulation;
            }
        }

        return Kind.Unknown;
    }
}
