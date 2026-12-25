using System;
using System.Collections.Generic;
using TphCoop.Core.Messages;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>For the host: what the guest knows about one set of animations, to find out what is new.</summary>
internal sealed class SeenActor
{
    /// <summary>An animation that began less than this long ago is sent from its beginning, so that nothing in it is left out.</summary>
    private const float JustBegun = 0.1f;

    private RuntimeAnimatorController? _graph;
    private float[] _values = Array.Empty<float>();
    private int _state;
    private float _progress;

    /// <returns>What has changed since the last call, or null.</returns>
    public PersonActed.Actor? Look(byte number, Animator animator)
    {
        List<PersonActed.Setting>? changes = null;
        var settings = Animations.SettingsOf(animator);
        var graph = animator.runtimeAnimatorController;
        var isNew = graph != _graph;
        if (isNew)
        {
            _graph = graph;
            _values = new float[settings.Length];
        }

        for (var i = 0; i < settings.Length && i < PersonActed.MaxSettings; i++)
        {
            // Walking follows from the speed, but at the beginning the guest's person was standing.
            if (!settings[i].IsSent && (!isNew || settings[i].Type == AnimatorControllerParameterType.Trigger))
            {
                continue;
            }

            var value = Animations.Read(animator, settings[i]);
            if (isNew || Math.Abs(value - _values[i]) > 0.002f)
            {
                _values[i] = value;
                (changes ??= new()).Add(new PersonActed.Setting((byte)i, value));
            }
        }

        var state = Animations.ReadState(animator, out var blend);
        PersonActed.Motion? motion = null;

        // An animation only goes back when it is started again.
        if (isNew || state.fullPathHash != _state || state.normalizedTime < _progress - 0.01f)
        {
            var progress = state.normalizedTime * state.length < JustBegun ? 0 : state.normalizedTime;
            motion = new PersonActed.Motion(state.fullPathHash, Finite(progress), Finite(state.length), Finite(blend));
        }

        _state = state.fullPathHash;
        _progress = state.normalizedTime;
        return changes == null && motion == null
            ? null
            : new PersonActed.Actor(number, (IReadOnlyList<PersonActed.Setting>?)changes ?? Array.Empty<PersonActed.Setting>(), motion);
    }

    /// <summary>For an animation that stands still, Unity says that it lasts forever.</summary>
    private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0 : value;
}
