using System;
using System.Collections.Generic;
using TphCoop.Core.Tests.Simulation;
using TphCoop.Core.Transport;

namespace TphCoop.SteamTest;

/// <summary>Plays both sides in memory, to see that the test itself works. Says nothing about Steam.</summary>
internal static class DryRun
{
    private const ulong Host = 1, Guest = 2;

    public static int Run()
    {
        var hub = new PeerHub();
        var report = new Report(null);
        FakeLink hostLink = new(hub, Host), guestLink = new(hub, Guest);
        (hostLink.Other, guestLink.Other) = (guestLink, hostLink);
        double Clock() => hub.Now;
        using var host = new HostSide(hostLink, report, peer => peer == Guest, Clock);
        for (var round = 0; round < 2; round++)
        {
            using var guest = new GuestSide(guestLink, new Report(null), Host, Clock);
            Pass(hub, 65, host, guest);
            report.Check(host.IsDone, "All steps finished");
            guest.Session.Leave();
            Pass(hub, 5, host, guest);
        }

        report.Check(host.Joins == 2, "The guest came twice");
        report.Finish();
        return report.Failures;
    }

    private static void Pass(PeerHub hub, double seconds, HostSide host, GuestSide guest)
    {
        for (var end = hub.Now + seconds; hub.Now < end; hub.Now += 0.02)
        {
            host.Update(hub.Now);
            guest.Update(hub.Now);
        }
    }

    private sealed class FakeLink : ILink
    {
        private readonly PeerHub _hub;
        private readonly ulong _me;
        private readonly Queue<byte[]> _waiting = new();

        public FakeLink(PeerHub hub, ulong me)
        {
            _hub = hub;
            _me = me;
        }

        public FakeLink Other { get; set; } = null!;

        public IPeerNetwork OpenNetwork() => _hub.Add(_me);

        public bool Send(ulong peer, byte[] data, bool isReliable)
        {
            var fits = data.Length <= (isReliable ? 1024 * 1024 : 1200);
            if (fits)
            {
                Other._waiting.Enqueue((byte[])data.Clone());
            }

            return fits;
        }

        public byte[]? Receive() => _waiting.Count > 0 ? _waiting.Dequeue() : null;

        public string DescribeWay(ulong peer) => "nowhere, this is a dry run";
    }
}
