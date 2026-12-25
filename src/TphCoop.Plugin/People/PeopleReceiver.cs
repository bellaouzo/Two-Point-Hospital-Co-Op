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

/// <summary>
/// The guest's people do what the host's did a moment ago. Everything waits until the <see cref="Playhead"/> has reached it, so
/// that somebody sits down when they stand in front of the chair, and not while they still walk there.
/// </summary>
internal sealed class PeopleReceiver
{
    /// <summary>How far to stay behind the host, in real time. A bit more than two messages about places.</summary>
    private const float Delay = PeopleSender.Interval * 2.5f;
    private const float Blend = 0.25f;

    private static readonly FieldInfo s_stack = AccessTools.Field(typeof(Character), "_animationStack");
    private static readonly MethodInfo s_remove = AccessTools.Method(typeof(CharacterManager), "DestroyCharacterDeferred");
    private static readonly MethodInfo s_levelComponents = AccessTools.Method(typeof(CharacterManager), "ApplyLevelComponents");

    private readonly ManualLogSource _log = PluginLog.For("People");
    private Playhead _playhead = new();
    private readonly Queue<(float Time, Action<Level> Do)> _waiting = new();
    private readonly Dictionary<int, FollowedPerson> _people = new();
    private Vector3 _place;
    private bool _isInside;

    public PeopleReceiver(MessageLink link)
    {
        link.On(MessageTypes.PatientArrived, message => Wait(message.Time, level => Create(level, message)));
        link.On(MessageTypes.PersonLeft, message => Wait(message.Time, level => Remove(level, message)));
        link.On(MessageTypes.PersonActed, message => Wait(message.Time, level => Act(level, message)));
        link.On(MessageTypes.PeopleMoved, OnMoved);
    }

    public float Now => _playhead.Now;

    /// <summary>How often a person did something else than on the host and was put right.</summary>
    public int Corrections { get; private set; }

    public int Jumps => _playhead.Jumps;

    /// <summary>For the next hospital. Messages that are still on the way after the end are thrown away.</summary>
    public void Restart(bool isInside)
    {
        _isInside = isInside;
        _playhead = new Playhead();
        _waiting.Clear();
        _people.Clear();
        Corrections = 0;
    }

    /// <summary>Call it once per frame, before the animations move on.</summary>
    public void Update(Level level)
    {
        var passed = Time.deltaTime;
        _playhead.Advance(passed, Delay * Time.timeScale);
        while (_waiting.Count > 0 && _waiting.Peek().Time <= _playhead.Now)
        {
            try
            {
                _waiting.Dequeue().Do(level);
            }
            catch (Exception exception)
            {
                PluginLog.Caught(nameof(PeopleReceiver), exception);
            }
        }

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

    private void Wait(float time, Action<Level> action)
    {
        if (!_isInside)
        {
            return;
        }

        _playhead.Receive(time);
        _waiting.Enqueue((time, action));
    }

    private void OnMoved(PeopleMoved moved)
    {
        if (!_isInside)
        {
            return;
        }

        _playhead.Receive(moved.Time);
        for (var i = 0; i < moved.Steps.Count; i++)
        {
            Follow(moved.Steps[i].Id).Walk.Add(moved.Time, moved.Previous, moved.Steps[i].Place);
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
        if (followed.Walk.At(_playhead.Now) is not { } place)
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
            if (Animations.FindActor(person, follower.Number) is { } animator && follower.Check(animator, _playhead.Now, passed))
            {
                Corrections++;
                _log.LogDebug($"Put the animation of person {person.ID}, part {follower.Number}, right in {animator.runtimeAnimatorController.name}");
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
        followed.HasActed = true;
        foreach (var actor in acted.Actors)
        {
            if (Animations.FindActor(person, actor.Number) is { } animator)
            {
                followed.Find(actor.Number).Apply(animator, actor, acted.Time);
            }
        }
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
            followed.Actors.RemoveAll(actor => actor.Number == Animations.Person);
        }

        if (person.Interaction == null)
        {
            // Every change is sent, so there is nothing to go back to.
            ((IList)s_stack.GetValue(person)).Clear();
        }
    }

    private void Create(Level level, PatientArrived arrived)
    {
        if (GameContent.Find<PatientDefinition>(level, arrived.Definition) is not { } definition
            || GameContent.Find<IllnessDefinition>(level, arrived.Illness) is not { } illness)
        {
            _log.LogWarning($"Patient {arrived.Id} is of a kind that this game does not know");
            return;
        }

        var name = new CharacterName { FirstName = new LocalisedString(arrived.FirstName), LastName = new LocalisedString(arrived.LastName) };
        var place = new Vector3(arrived.Place.X, arrived.Place.Y, arrived.Place.Z);
        var sex = arrived.IsFemale ? Character.Sex.Female : Character.Sex.Male;
        Entities.Create(new[] { arrived.Id }, () =>
        {
            var patient = new Patient(
                definition, illness, level, level.VisualManager, sex, name, arrived.Number, place, navDisabled: true, delayedVisualCreation: true);
            patient.RotationY = arrived.Place.Heading;
            MirrorPeople.Hold(patient.NavPath, patient);
            PatientLooks.Build(patient, arrived.Looks);
            level.CharacterManager.Patients.Add(patient);
            level.CharacterManager.AllCharacters.Add(patient);
            level.CharacterEvents.OnPatientSpawned.InvokeSafe(patient);
            s_levelComponents.Invoke(level.CharacterManager, new object[] { patient });
        });
        _log.LogDebug($"Patient {arrived.Id} arrived");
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
