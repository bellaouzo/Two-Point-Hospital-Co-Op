using System;
using System.Security.Cryptography;
using TphCoop.Core;
using TphCoop.Core.Session;
using TphCoop.Core.Transport;

namespace TphCoop.SteamTest;

/// <summary>What host and guest have in common: a session like the mod's, and how the connection does over time.</summary>
internal abstract class TestSide : IDisposable
{
    private const double ReportInterval = 60;

    private double _joined;
    private double _nextReport;
    private double _nextSample;
    private int _samples;
    private long _sum;
    private int _best;
    private int _worst;

    protected TestSide(ILink link, Report report, PeerTransport transport, bool isHost)
    {
        Link = link;
        Report = report;
        Transport = transport;
        var me = new PlayerIdentity(ModInfo.Version, "steam test", new byte[32], new byte[32], "Tester");
        Session = isHost ? CoopSession.Host(transport, me) : CoopSession.Join(transport, me);
        Session.Trouble += details => Report.Check(false, $"Only valid data arrives ({details})");
        Session.Joined += OnJoined;
        Session.Ended += OnEnded;
    }

    public CoopSession Session { get; }

    public int Joins { get; private set; }

    /// <summary>How long the longest connection held, in seconds.</summary>
    public double Longest { get; private set; }

    public SessionEnd? LastEnd { get; private set; }

    public bool IsJoined => Session.State == SessionState.Joined;

    protected ILink Link { get; }

    protected Report Report { get; }

    protected double Now { get; private set; }

    /// <summary>The account on the other side. Never goes into the report.</summary>
    protected ulong Peer { get; private set; }

    private PeerTransport Transport { get; }

    public virtual void Update(double now)
    {
        Now = now;
        Session.Update(now);
        if (IsJoined)
        {
            Longest = Math.Max(Longest, now - _joined);
            Measure();
        }
    }

    public void Dispose() => Session.Dispose();

    protected virtual void OnJoined()
    {
        Joins++;
        Peer = ulong.Parse(Transport.PeerIdentity!);
        _joined = Now;
        _nextReport = Now + ReportInterval;
        ClearSamples();
        Report.Write($"Connected, time {Joins}");
    }

    protected virtual void OnEnded(SessionEnd end)
    {
        LastEnd = end;
        Report.Write($"Ended ({end.Reason}) after {Math.Max(0, Now - _joined):0} seconds");
        Report.Check(end.Reason is EndReason.Left or EndReason.OtherLeft, "The connection only ends when a player leaves");
    }

    /// <summary>The same bytes on both sides are not needed, because the session itself compares a checksum.</summary>
    protected static byte[] RandomBytes(int size)
    {
        var data = new byte[size];
        using var random = RandomNumberGenerator.Create();
        random.GetBytes(data);
        return data;
    }

    private void Measure()
    {
        if (Now >= _nextSample && Session.RoundTrip is { } delay)
        {
            _nextSample = Now + 1;
            _samples++;
            _sum += delay;
            _best = Math.Min(_best, delay);
            _worst = Math.Max(_worst, delay);
        }

        if (Now >= _nextReport)
        {
            _nextReport = Now + ReportInterval;
            Report.Write($"{(Now - _joined) / 60:0} min connected, {Link.DescribeWay(Peer)}, delay "
                + (_samples == 0 ? "unknown" : $"{_sum / _samples} ms on average, {_best} to {_worst} ms"));
            ClearSamples();
        }
    }

    private void ClearSamples()
    {
        _samples = _worst = 0;
        _sum = 0;
        _best = int.MaxValue;
    }
}
