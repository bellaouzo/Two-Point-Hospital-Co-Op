using System;
using System.Collections.Generic;
using TH20;
using UnityEngine;

namespace TphCoop.Plugin.Mirror;

/// <summary>People in the hospital of a guest. They look alive, but do nothing by themselves.</summary>
internal static class MirrorPeople
{
    private static readonly HashSet<string> s_simulationEvents = new(StringComparer.Ordinal)
    {
        "Modify",
        "SpawnRoomItem",
        "SpawnRandomItem",
        "DestroyInteractionObject",
        "TriggerCharacterAction",
        "AddStatusEffect",
        "RemoveStatusEffect",
    };

    private static int s_next;
    private static float s_due;

    /// <summary>True when this event of an animation changes the hospital.</summary>
    public static bool IsSimulation(string animationEvent) => s_simulationEvents.Contains(animationEvent);

    /// <summary>Takes a person out of Unity's walking system, and makes them stand instead of walking on the spot.</summary>
    public static void Hold(NavPath path, Character person)
    {
        path.RemoveFromNavWorld();
        person.MovementSpeed = 0;
    }

    /// <summary>The visible part of what the game does for every person in every frame.</summary>
    public static void Update(List<Character> people)
    {
        for (var i = 0; i < people.Count; i++)
        {
            var person = people[i];
            person.Visual.Update();
            person.Interaction?.SetActorsHidden(person.Visual.HiddenModeEnable);
        }

        ShowIcons(people);
    }

    /// <summary>Shows how people feel above their heads, as often as the game does.</summary>
    private static void ShowIcons(List<Character> people)
    {
        s_due += people.Count * Time.deltaTime / GameAlgorithms.Config.CharacterStatusIconCheckTime;
        s_due = Mathf.Min(s_due, people.Count);
        for (; s_due >= 1; s_due--)
        {
            s_next = (s_next + 1) % people.Count;
            var person = people[s_next];
            var icon = person.GetStatusIcon();
            if (icon != StatusIcon.Type.Invalid)
            {
                person.Level.StatusIconManager.ShowStatusIcon(person, icon);
            }
        }
    }
}
