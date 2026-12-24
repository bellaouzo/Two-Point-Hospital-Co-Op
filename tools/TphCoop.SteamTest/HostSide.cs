using System;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;

namespace TphCoop.SteamTest;

/// <summary>Waits for the guest, sends something as large as a big hospital, tries the packet sizes and then stays connected.</summary>
internal sealed class HostSide : TestSide
{
    /// <summary>A medium hospital is about 400 KB.</summary>
    private const int HospitalSize = 2 * 1024 * 1024;

    private readonly SnapshotSender _sender;
    private LimitProbe? _probe;
    private double _sent = -1;
    private bool _isTransferChecked;

    public HostSide(ILink link, Report report, Func<ulong, bool> mayJoin, Func<double> clock)
        : base(link, report, PeerTransport.Host(link.OpenNetwork(), clock, mayJoin), true) => _sender = new SnapshotSender(Session);

    /// <summary>Everything that runs by itself is over for this connection.</summary>
    public bool IsDone { get; private set; }

    public override void Update(double now)
    {
        _sender.Update(now);
        base.Update(now);
        if (!IsJoined || IsDone)
        {
            return;
        }

        if (_sent < 0)
        {
            _sent = now;
            _sender.Send(new Snapshot("test", RandomBytes(1024), RandomBytes(HospitalSize)));
        }
        else if (!_isTransferChecked && _sender.State == VisitState.Inside)
        {
            _isTransferChecked = true;
            var seconds = Math.Max(0.001, now - _sent);
            Report.Check(true, $"{HospitalSize / 1024} KB arrived undamaged, in {seconds:0.0} seconds ({HospitalSize / 1024 / seconds:0} KB per second)");
            _probe = new LimitProbe(Link, Peer);
        }
        else if (_probe != null && _probe.Update(now))
        {
            _probe.Write(Report);
            _probe = null;
            IsDone = true;
            Report.Write($"The connection goes {Link.DescribeWay(Peer)}");
        }
    }

    protected override void OnJoined()
    {
        base.OnJoined();
        Report.Check(true, Joins == 1 ? "A friend can join through the lobby" : "A friend can join again after leaving");
        _sent = -1;
        _isTransferChecked = IsDone = false;
        _probe = null;
    }

    protected override void OnEnded(SessionEnd end)
    {
        base.OnEnded(end);
        if (!_isTransferChecked && _sent >= 0)
        {
            Report.Check(false, "The transfer finished before the connection ended");
        }
    }
}
