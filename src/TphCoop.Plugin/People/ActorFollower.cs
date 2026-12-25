using System;
using TphCoop.Core.Messages;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>
/// For the guest: keeps one set of animations at what the host plays. The animations change by themselves as on the host, and
/// this only steps in when that led to something else, because the game picks some of them at random.
/// </summary>
internal sealed class ActorFollower
{
    /// <summary>Seconds that an animation may be ahead or behind before it is worth a change that can be seen.</summary>
    private const float MaxDrift = 0.2f;

    /// <summary>For a moment both can be right, because the guest's animation may change a frame earlier.</summary>
    private const float Patience = 0.1f;

    /// <summary>
    /// Standing and walking follow from the speed, which the guest has as well. Around the point where one becomes the other,
    /// both sides change a few frames apart, and stepping in would only make people twitch.
    /// </summary>
    private const float WalkingPatience = 0.5f;

    /// <summary>The same for the first animation after coming in, when a jump is not noticed.</summary>
    private const float MaxFirstDrift = 0.02f;

    private PersonActed.Motion? _motion;
    private RuntimeAnimatorController? _graph;
    private bool _hasOwnSpeed;
    private float _since;
    private float _wrongFor;

    public ActorFollower(byte number) => Number = number;

    public byte Number { get; }

    /// <param name="animator">What plays the animations.</param>
    /// <param name="actor">What the host has sent.</param>
    /// <param name="time">When it happened.</param>
    /// <param name="isFirst">The player has just come in, or this one has just appeared.</param>
    public void Apply(Animator animator, in PersonActed.Actor actor, float time, bool isFirst)
    {
        var settings = Animations.SettingsOf(animator);
        for (var i = 0; i < actor.Settings.Count; i++)
        {
            var change = actor.Settings[i];
            if (change.Number < settings.Length)
            {
                Animations.Write(animator, settings[change.Number], change.Value);
            }
        }

        if (actor.Motion is { } motion)
        {
            if (_graph != animator.runtimeAnimatorController)
            {
                _graph = animator.runtimeAnimatorController;
                _hasOwnSpeed = Animations.IsWalking(animator);
            }

            _motion = motion;
            _since = time;
            _wrongFor = 0;
            if (_hasOwnSpeed && !isFirst)
            {
                return;
            }

            Play(animator, motion, motion.Progress, isFirst ? MaxFirstDrift : MaxDrift);
        }
    }

    /// <summary>Call it once per frame.</summary>
    /// <returns>For the log: what was wrong and had to be put right, or null.</returns>
    public string? Check(Animator animator, float time, float passed)
    {
        if (_motion is not { } motion || animator.runtimeAnimatorController != _graph)
        {
            return null;
        }

        var state = Animations.ReadState(animator, out _);
        var progress = motion.Length > 0 && !_hasOwnSpeed ? motion.Progress + ((time - _since) / motion.Length) : motion.Progress;
        if (state.fullPathHash == motion.State)
        {
            _wrongFor = 0;
            if (!_hasOwnSpeed)
            {
                // Without this, small differences add up and the guest's animation ends before or after the host's.
                var behind = (progress - state.normalizedTime) * motion.Length;
                animator.speed = Mathf.Clamp(1 + (behind * 2), 0.8f, 1.25f);
            }

            return null;
        }

        animator.speed = 1;
        _wrongFor += passed;
        if (_wrongFor < (_hasOwnSpeed ? WalkingPatience : Patience))
        {
            return null;
        }

        _wrongFor = 0;
        Play(animator, new PersonActed.Motion(motion.State, progress, motion.Length, 0.25f), progress, MaxDrift);
        return $"{state.fullPathHash} at {state.normalizedTime:0.00} instead of {motion.State} at {progress:0.00}";
    }

    private static void Play(Animator animator, in PersonActed.Motion motion, float progress, float maxDrift)
    {
        var now = Animations.ReadState(animator, out _);
        if (now.fullPathHash == motion.State && Math.Abs(now.normalizedTime - progress) * motion.Length < maxDrift)
        {
            return;
        }

        if (!animator.HasState(0, motion.State))
        {
            return;
        }

        var length = animator.GetCurrentAnimatorStateInfo(0).length;
        if (motion.Blend > 0 && length > 0 && !float.IsInfinity(length))
        {
            animator.CrossFade(motion.State, motion.Blend / length, 0, progress);
        }
        else
        {
            animator.Play(motion.State, 0, progress);
        }
    }
}
