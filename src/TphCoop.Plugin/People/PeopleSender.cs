using System;
using System.Collections.Generic;
using TH20;
using TphCoop.Core.Messages;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>
/// The host looks at every person after each frame and sends what is different. It looks at the result and not at what the game
/// did to get there, so nothing that moves or animates a person can be forgotten.
/// </summary>
internal sealed class PeopleSender
{
    /// <summary>Seconds between two messages about places, in real time.</summary>
    public const float Interval = 1 / 15f;

    /// <summary>A place is sent this often after somebody has stopped, because these messages can get lost.</summary>
    private const int Repeats = 3;

    /// <summary>Everybody's place is sent again after so many messages, in case the last one about them got lost.</summary>
    private const int Refresh = 75;

    /// <summary>Metres in one frame. Nobody walks that fast, so they were put there.</summary>
    private const float MaxStep = 1;

    private readonly MessageLink _link;
    private readonly Dictionary<int, SeenPerson> _seen = new();
    private readonly List<int> _gone = new();
    private readonly List<PeopleMoved.Step> _steps = new();
    private readonly List<PersonActed.Actor> _actors = new();
    private float _previous;
    private float _untilPlaces;
    private int _round;
    private int _batch;

    public PeopleSender(MessageLink link) => _link = link;

    public float Now { get; private set; }

    /// <summary>For a guest who has just come in. They know who is here, but not what everybody does at the moment.</summary>
    public void Restart()
    {
        _seen.Clear();
        _previous = 0;
        _untilPlaces = 0;
        _round = 0;
        Now = 0;
    }

    /// <summary>Call it once per frame, after the animations have moved on.</summary>
    public void Update(Level level)
    {
        Now += Time.deltaTime;
        _untilPlaces -= Time.unscaledDeltaTime;
        var sendPlaces = _untilPlaces <= 0;
        if (sendPlaces)
        {
            _untilPlaces = Math.Max(_untilPlaces + Interval, 0);
            _batch++;
        }

        _round++;
        var people = level.CharacterManager.AllCharacters;
        for (var i = 0; i < people.Count; i++)
        {
            try
            {
                Look(people[i], sendPlaces);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(PeopleSender), exception);
            }
        }

        if (_seen.Count != people.Count)
        {
            SendGone();
        }

        if (sendPlaces)
        {
            // Also without anybody in it, because the guest's clock follows it.
            SendSteps();
            _previous = Now;
        }
    }

    private void Look(Character person, bool sendPlace)
    {
        if (!_seen.TryGetValue(person.ID, out var seen))
        {
            _seen[person.ID] = seen = new SeenPerson();
            if (_round > 1)
            {
                _link.Send(MessageTypes.PersonArrived, Newcomers.Describe(person, Now));
            }
        }

        seen.Round = _round;
        SendActions(person, seen);
        var position = person.Transform.position;
        seen.HasJumped |= (position - seen.Position).sqrMagnitude > MaxStep * MaxStep;
        seen.Position = position;
        if (sendPlace)
        {
            LookAtPlace(person, seen);
        }
    }

    private void LookAtPlace(Character person, SeenPerson seen)
    {
        var place = PlaceOf(person).Round();
        var stoodStill = seen.Repeats <= 0;
        seen.Repeats = place.IsSame(seen.Place) ? seen.Repeats - 1 : Repeats;
        seen.Place = place;
        if (seen.Repeats <= 0 && (person.ID + _batch) % Refresh != 0)
        {
            return;
        }

        var kind = seen.HasJumped ? StepKind.Jump : stoodStill ? StepKind.Start : StepKind.Walk;
        seen.HasJumped = false;
        _steps.Add(new PeopleMoved.Step(person.ID, kind, place));
        if (_steps.Count == PeopleMoved.MaxCount)
        {
            SendSteps();
        }
    }

    private void SendActions(Character person, SeenPerson seen)
    {
        var interaction = person.Interaction;
        var item = interaction?.ParentRoomItem;
        var graph = person.AnimationGraph;
        var isShown = person.Visual.IsActive();
        var isNew = interaction != seen.Interaction || graph != seen.Graph || isShown != seen.IsShown || !seen.WasSent;
        if (interaction != seen.Interaction)
        {
            // The item and the extra things are others now.
            seen.Actors.RemoveRange(Math.Min(1, seen.Actors.Count), Math.Max(0, seen.Actors.Count - 1));
        }

        _actors.Clear();
        var count = Math.Min(Animations.CountActors(person), PersonActed.MaxActors);
        for (var i = 0; i < count; i++)
        {
            if (seen.Actors.Count <= i)
            {
                seen.Actors.Add(new SeenActor());
            }

            if (Animations.FindActor(person, i) is { } animator && seen.Actors[i].Look((byte)i, animator) is { } change)
            {
                _actors.Add(change);
            }
        }

        if (!isNew && _actors.Count == 0)
        {
            return;
        }

        if (graph != seen.Graph || !seen.WasSent)
        {
            seen.GraphId = GameContent.IdOf(person.Level, graph);
        }

        seen.Interaction = interaction;
        seen.Graph = graph;
        seen.IsShown = isShown;
        seen.WasSent = true;
        var number = interaction == null || item == null ? 0 : Math.Max(0, item.Interactions.IndexOf(interaction));
        _link.Send(MessageTypes.PersonActed, new PersonActed(Now, person.ID, isShown, seen.GraphId, item?.ID ?? 0, (byte)number, _actors));
    }

    private void SendSteps()
    {
        _link.Send(MessageTypes.PeopleMoved, new PeopleMoved(Now, _previous, _steps));
        _steps.Clear();
    }

    private void SendGone()
    {
        _gone.Clear();
        foreach (var pair in _seen)
        {
            if (pair.Value.Round != _round)
            {
                _gone.Add(pair.Key);
            }
        }

        foreach (var id in _gone)
        {
            _seen.Remove(id);
            _link.Send(MessageTypes.PersonLeft, new PersonLeft(Now, id));
        }
    }

    public static Place PlaceOf(Character person)
    {
        var position = person.Transform.position;
        return new Place(position.x, position.y, position.z, person.RotationY, person.MovementSpeed);
    }

    /// <summary>What the guest already knows about a person.</summary>
    private sealed class SeenPerson
    {
        public List<SeenActor> Actors { get; } = new();

        public int Round { get; set; }

        public int Repeats { get; set; }

        public Place Place { get; set; }

        public Vector3 Position { get; set; }

        /// <summary>Since the last message about places.</summary>
        public bool HasJumped { get; set; }

        public bool WasSent { get; set; }

        public bool IsShown { get; set; }

        public ObjectInteraction? Interaction { get; set; }

        public RuntimeAnimatorController? Graph { get; set; }

        public int GraphId { get; set; }
    }
}
