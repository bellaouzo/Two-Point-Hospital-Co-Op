using TH20;
using TphCoop.Core.Session;

namespace TphCoop.Plugin.People;

/// <summary>People do the same thing on both sides. The host sends what they do, and the guest plays it a moment later.</summary>
internal sealed class PeopleSync
{
    private readonly CoopSession _session;
    private Level? _level;

    public PeopleSync(CoopSession session)
    {
        _session = session;
        if (session.IsHost)
        {
            Sender = new PeopleSender(session.Link);
        }
        else
        {
            Receiver = new PeopleReceiver(session.Link);
        }
    }

    /// <summary>Null while the players are not in the same hospital.</summary>
    public static PeopleSync? Current { get; private set; }

    public PeopleSender? Sender { get; }

    public PeopleReceiver? Receiver { get; }

    /// <summary>The moment that this side shows. The same number means the same moment on both.</summary>
    public float Now => Sender?.Now ?? Receiver?.Now ?? 0;

    /// <param name="level">The hospital that both players are in, or null.</param>
    public void Enter(Level? level)
    {
        if (_level != level)
        {
            _level = level;
            Current = level == null ? null : this;
            Sender?.Restart();
            Receiver?.Restart(isInside: level != null);
        }
    }

    /// <summary>For the host, once per frame after the animations.</summary>
    public void Send()
    {
        if (_level != null)
        {
            Sender?.Update(_level);
        }
    }

    /// <summary>For the guest, once per frame after the animations.</summary>
    public void Place()
    {
        if (_level != null)
        {
            Receiver?.Place(_level);
        }
    }

    /// <summary>For the guest, in the place where the game would update its people.</summary>
    public void Play(Level level)
    {
        if (_level == level)
        {
            Receiver?.Update(level);
        }
    }
}
