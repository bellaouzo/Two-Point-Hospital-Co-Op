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

    private PersonActed.Motion? _motion;
    private float _since;
    private float _wrongFor;

    public ActorFollower(byte number) => Number = number;

    public byte Number { get; }

    /// <summary>The set of animations is another one now.</summary>
    public void Forget() => _motion = null;

    public void Apply(Animator animator, in PersonActed.Actor actor, float time)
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
            _motion = motion;
            _since = time;
            _wrongFor = 0;
            Play(animator, motion, motion.Progress);
        }
    }

    /// <summary>Call it once per frame.</summary>
    /// <returns>True when something was wrong and had to be put right.</returns>
    public bool Check(Animator animator, float time, float passed)
    {
        if (_motion is not { } motion || Animations.ReadState(animator, out _).fullPathHash == motion.State)
        {
            _wrongFor = 0;
            return false;
        }

        _wrongFor += passed;
        if (_wrongFor < Patience)
        {
            return false;
        }

        _wrongFor = 0;
        var progress = motion.Length > 0 ? motion.Progress + ((time - _since) / motion.Length) : motion.Progress;
        Play(animator, new PersonActed.Motion(motion.State, progress, motion.Length, 0.25f), progress);
        return true;
    }

    private static void Play(Animator animator, in PersonActed.Motion motion, float progress)
    {
        var now = Animations.ReadState(animator, out _);
        if (now.fullPathHash == motion.State && Math.Abs(now.normalizedTime - progress) * motion.Length < MaxDrift)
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
