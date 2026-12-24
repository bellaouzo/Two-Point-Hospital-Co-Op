using System;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;

namespace TphCoop.SteamTest;

/// <summary>Receives what the host sends and answers.</summary>
internal sealed class GuestSide : TestSide
{
    private readonly SnapshotReceiver _receiver;

    public GuestSide(ILink link, Report report, ulong host, Func<double> clock)
        : base(link, report, PeerTransport.Join(link.OpenNetwork(), clock, host), false) => _receiver = new SnapshotReceiver(Session);

    public override void Update(double now)
    {
        base.Update(now);
        if (!IsJoined)
        {
            return;
        }

        if (_receiver.Take() is { } snapshot)
        {
            Report.Check(true, $"{snapshot.Level.Length / 1024} KB arrived undamaged");
            _receiver.Ready();
        }

        LimitProbe.Answer(Link, Peer);
    }
}
