using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using TphCoop.Core.Sync;
using TphCoop.Plugin.Diagnostics;
using TphCoop.Plugin.Mirror;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>The guest's people do what the host's did a moment ago.</summary>
internal sealed class PeopleReceiver
{
    private const float Blend = 0.25f;

    private static readonly FieldInfo s_stack = AccessTools.Field(typeof(Character), "_animationStack");
    private static readonly MethodInfo s_remove = AccessTools.Method(typeof(CharacterManager), "DestroyCharacterDeferred");

    private readonly ManualLogSource _log = PluginLog.For("People");
    private readonly Stage _stage;
    private readonly Dictionary<int, FollowedPerson> _people = new();
    private Vector3 _place;

    public PeopleReceiver(MessageLink link, Stage stage)
    {
        _stage = stage;
        link.On(MessageTypes.PersonArrived, message => stage.Wait(message.Time, level => Newcomers.Create(level, message)));
        link.On(MessageTypes.PersonLeft, message => stage.Wait(message.Time, level => Remove(level, message)));
        link.On(MessageTypes.PersonActed, message => stage.Wait(message.Time, level => Act(level, message)));
        link.On(MessageTypes.PeopleMoved, OnMoved);
    }

    /// <summary>How often a person did something else than on the host and was put right.</summary>
    public int Corrections { get; private set; }

    /// <summary>For the next hospital.</summary>
    public void Restart()
    {
        _people.Clear();
        Corrections = 0;
    }

    /// <summary>Call it once per frame, before the animations move on.</summary>
    public void Update(Level level, float passed)
    {
        var people = level.CharacterManager.AllCharacters;
        for (var i = 0; i < people.Count; i++)
        {
            if (_people.TryGetValue(people[i].ID, out var followed))
            {
                Move(people[i], followed);
                Check(people[i], followed, passed);
            }
        }
    }

    /// <summary>
    /// Animations also move people, for example onto a chair. The host's places already contain that, so it is taken back. It
    /// cannot be switched off, because Unity then moves the body away from the person's place instead.
    /// </summary>
    public void Place(Level level)
    {
        var people = level.CharacterManager.AllCharacters;
        for (var i = 0; i < people.Count; i++)
        {
            if (_people.TryGetValue(people[i].ID, out var followed) && followed.Place is { } place)
            {
                Put(people[i], place);
            }
        }
    }

    private void OnMoved(PeopleMoved moved)
    {
        if (!_stage.IsOpen)
        {
            return;
        }

        _stage.Receive(moved.Time);
        for (var i = 0; i < moved.Steps.Count; i++)
        {
            var step = moved.Steps[i];
            Follow(step.Id).Walk.Add(moved.Time, moved.Previous, step.Way, step.Place);
        }
    }

    private FollowedPerson Follow(int id)
    {
        if (!_people.TryGetValue(id, out var followed))
        {
            _people[id] = followed = new FollowedPerson();
        }

        return followed;
    }

    private void Move(Character person, FollowedPerson followed)
    {
        if (followed.Walk.At(_stage.Now) is not { } place)
        {
            return;
        }

        followed.Place = place;
        person.MovementSpeed = place.Speed;
        Put(person, place);
    }

    private void Put(Character person, in Place place)
    {
        _place.Set(place.X, place.Y, place.Z);
        person.Position = _place;
        person.RotationY = place.Heading;
    }

    private void Check(Character person, FollowedPerson followed, float passed)
    {
        foreach (var follower in followed.Actors)
        {
            if (Animations.FindActor(person, follower.Number) is { } animator && follower.Check(animator, _stage.Now, passed) is { } wrong)
            {
                Corrections++;
                if (PluginLog.IsVerbose)
                {
                    _log.LogDebug($"Put right at {_stage.Now:0.00}: person {person.ID}, part {follower.Number}, {animator.runtimeAnimatorController.name}: {wrong}");
                }
            }
        }
    }

    private void Act(Level level, in PersonActed acted)
    {
        if (Entities.Find<Character>(level, acted.Id) is not { } person)
        {
            return;
        }

        var followed = Follow(acted.Id);
        if (person.Visual.IsActive() != acted.IsShown)
        {
            person.Visual.SetActive(acted.IsShown);
        }

        Use(level, person, followed, acted);
        SetGraph(level, person, followed, acted.Graph);
        foreach (var actor in acted.Actors)
        {
            if (Animations.FindActor(person, actor.Number) is { } animator)
            {
                followed.Find(actor.Number).Apply(animator, actor, acted.Time, isFirst: !followed.HasActed);
            }
        }

        followed.HasActed = true;
    }

    /// <summary>Sitting down, opening a door, using a machine: the game's own code shows it on the person and on the item.</summary>
    private void Use(Level level, Character person, FollowedPerson followed, in PersonActed acted)
    {
        var item = acted.Item == 0 ? null : Entities.Find<RoomItem>(level, acted.Item);
        var wanted = item != null && acted.Interaction < item.Interactions.Count ? item.Interactions[acted.Interaction] : null;
        if (person.Interaction == wanted)
        {
            return;
        }

        foreach (var actor in followed.Actors)
        {
            if (Animations.FindActor(person, actor.Number) is { } animator)
            {
                animator.speed = 1;
            }
        }

        followed.Actors.Clear();
        if (person.Interaction is { } before)
        {
            before.EndInteraction(person);
        }

        if (wanted == null)
        {
            return;
        }

        if (wanted.Interactor is { } other)
        {
            wanted.EndInteraction(other);
        }

        wanted.ReserveInteraction(person);
        wanted.StartInteraction(person);
    }

    private static void SetGraph(Level level, Character person, FollowedPerson followed, int id)
    {
        if (GameContent.Find<RuntimeAnimatorController>(level, id) is { } graph && person.AnimationGraph != graph)
        {
            // Somebody who gets off a bus was never seen in another pose.
            person.PushAnimationGraph(graph, followed.HasActed ? Blend : 0);
            person.Animator.speed = 1;
            followed.Actors.RemoveAll(actor => actor.Number == Animations.Person);
        }

        if (person.Interaction == null)
        {
            // Every change is sent, so there is nothing to go back to.
            ((IList)s_stack.GetValue(person)).Clear();
        }
    }

    private void Remove(Level level, PersonLeft left)
    {
        _people.Remove(left.Id);
        if (Entities.Find<Character>(level, left.Id) is { } person)
        {
            s_remove.Invoke(level.CharacterManager, new object[] { person });
            _log.LogDebug($"Person {left.Id} left");
        }
    }

    private sealed class FollowedPerson
    {
        public Walk Walk { get; } = new();

        public List<ActorFollower> Actors { get; } = new();

        /// <summary>False until the host has said what they do.</summary>
        public bool HasActed { get; set; }

        /// <summary>Where the person is shown in this frame.</summary>
        public Place? Place { get; set; }

        public ActorFollower Find(byte number)
        {
            foreach (var actor in Actors)
            {
                if (actor.Number == number)
                {
                    return actor;
                }
            }

            var added = new ActorFollower(number);
            Actors.Add(added);
            return added;
        }
    }
}
