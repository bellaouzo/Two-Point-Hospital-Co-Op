using System.Collections.Generic;
using HarmonyLib;
using TH20;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>Reads animations the same way on both sides.</summary>
internal static class Animations
{
    /// <summary>The person, the item, and what belongs to the interaction.</summary>
    public const int Person = 0;
    public const int Item = 1;
    public const int FirstExtra = 2;

    private const string Idle = "Idle";
    private const string WalkSpeed = "WalkSpeed";

    private static readonly AccessTools.FieldRef<ObjectInteraction, List<GameObject>?> s_extras =
        AccessTools.FieldRefAccess<ObjectInteraction, List<GameObject>?>("_additionalActors");

    private static readonly Dictionary<RuntimeAnimatorController, Setting[]> s_settings = new();

    public static int CountActors(Character person)
    {
        if (person.Interaction is not { } interaction)
        {
            return 1;
        }

        return FirstExtra + (s_extras(interaction)?.Count ?? 0);
    }

    /// <summary>Null when this one has no animations now.</summary>
    public static Animator? FindActor(Character person, int number)
    {
        var animator = number switch
        {
            Person => person.Animator,
            Item => person.Interaction?.ParentRoomItem?.Visual?.Animator,
            _ => FindExtra(person, number - FirstExtra),
        };
        return animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null ? animator : null;
    }

    /// <summary>The values that a set of animations looks at. They have the same order on both sides.</summary>
    public static Setting[] SettingsOf(Animator animator)
    {
        var graph = animator.runtimeAnimatorController;
        if (!s_settings.TryGetValue(graph, out var settings))
        {
            var all = animator.parameters;
            settings = new Setting[all.Length];
            for (var i = 0; i < all.Length; i++)
            {
                settings[i] = new Setting(all[i].nameHash, all[i].type, IsSent(all[i]));
            }

            s_settings[graph] = settings;
            if (animator.layerCount > 1)
            {
                PluginLog.For("People").LogDebug($"{graph.name} has {animator.layerCount} layers, and only the first one is followed");
            }
        }

        return settings;
    }

    /// <summary>True when these animations go faster and slower with the person, so their progress says nothing.</summary>
    public static bool IsWalking(Animator animator) => animator.HasParameter(WalkSpeed);

    public static float Read(Animator animator, in Setting setting) => setting.Type switch
    {
        AnimatorControllerParameterType.Float => animator.GetFloat(setting.Name),
        AnimatorControllerParameterType.Int => animator.GetInteger(setting.Name),
        _ => animator.GetBool(setting.Name) ? 1 : 0,
    };

    public static void Write(Animator animator, in Setting setting, float value)
    {
        switch (setting.Type)
        {
            case AnimatorControllerParameterType.Float:
                animator.SetFloat(setting.Name, value);
                break;
            case AnimatorControllerParameterType.Int:
                animator.SetInteger(setting.Name, (int)value);
                break;
            case AnimatorControllerParameterType.Bool:
                animator.SetBool(setting.Name, value > 0.5f);
                break;
        }
    }

    /// <summary>The animation that plays, or the one that it changes into right now.</summary>
    public static AnimatorStateInfo ReadState(Animator animator, out float blend)
    {
        if (!animator.IsInTransition(0))
        {
            blend = 0;
            return animator.GetCurrentAnimatorStateInfo(0);
        }

        var change = animator.GetAnimatorTransitionInfo(0);
        blend = change.durationUnit == DurationUnit.Fixed
            ? change.duration
            : change.duration * animator.GetCurrentAnimatorStateInfo(0).length;
        return animator.GetNextAnimatorStateInfo(0);
    }

    private static Animator? FindExtra(Character person, int index)
    {
        var extras = person.Interaction == null ? null : s_extras(person.Interaction);
        return extras != null && index < extras.Count && extras[index] != null ? extras[index].GetComponentInChildren<Animator>() : null;
    }

    /// <summary>
    /// What changes while people play. A trigger is gone before anybody can read it, but the animation that it starts is sent. Walking follows from the speed.
    /// </summary>
    private static bool IsSent(AnimatorControllerParameter setting) =>
        setting.type != AnimatorControllerParameterType.Trigger && setting.name is not (Idle or WalkSpeed);

    public readonly struct Setting
    {
        public Setting(int name, AnimatorControllerParameterType type, bool isSent)
        {
            Name = name;
            Type = type;
            IsSent = isSent;
        }

        public int Name { get; }

        public AnimatorControllerParameterType Type { get; }

        public bool IsSent { get; }
    }
}
