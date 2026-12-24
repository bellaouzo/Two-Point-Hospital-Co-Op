using System;
using System.Collections.Generic;
using System.Linq;

namespace TphCoop.SteamTest;

/// <summary>
/// Finds out which packet sizes get through. The host sends packets of different sizes, and the guest answers each with the
/// size that arrived.
/// </summary>
internal sealed class LimitProbe
{
    private const int HeaderSize = 5;
    // More than 2 MB have to get through, also with a slow upload.
    private const double Patience = 90;

    private const double ShortPatience = 5;

    /// <summary>A single packet without a guarantee may get lost, so each size is tried several times.</summary>
    private const int Tries = 5;

    // The largest packet of the mod: its own limit plus the header of PeerTransport.
    public const int LargestReliable = (64 * 1024) + 5, LargestUnreliable = 1000 + 8;

    private static readonly (int Size, bool IsReliable)[] s_sizes =
    {
        (LargestUnreliable, false), (1200, false), (1201, false), (1500, false),
        (LargestReliable, true), (512 * 1024, true), (1024 * 1024, true), ((1024 * 1024) + 1, true),
    };

    private readonly ILink _link;
    private readonly ulong _peer;
    private readonly bool[] _accepted = new bool[s_sizes.Length];
    private readonly int[] _arrived = new int[s_sizes.Length];
    private double _started = -1;

    public LimitProbe(ILink link, ulong peer)
    {
        _link = link;
        _peer = peer;
    }

    /// <summary>For the host. Returns true when all answers are there or it waited long enough.</summary>
    public bool Update(double now)
    {
        if (_started < 0)
        {
            _started = now;
            while (_link.Receive() != null)
            {
                // Answers that are left over from an earlier connection.
            }

            SendAll();
        }

        while (_link.Receive() is { } answer)
        {
            var index = answer.Length == HeaderSize ? answer[0] : -1;
            if (index >= 0 && index < s_sizes.Length && BitConverter.ToInt32(answer, 1) == s_sizes[index].Size)
            {
                _arrived[index]++;
            }
        }

        // Packets without a guarantee may be lost, so nobody waits long for the last of them.
        var isReliableDone = Enumerable.Range(0, s_sizes.Length).All(i => !s_sizes[i].IsReliable || !_accepted[i] || _arrived[i] > 0);
        return now - _started > (isReliableDone ? ShortPatience : Patience);
    }

    /// <summary>For the guest: answers everything that arrived.</summary>
    public static void Answer(ILink link, ulong peer)
    {
        while (link.Receive() is { Length: > HeaderSize } packet)
        {
            var answer = new byte[HeaderSize];
            answer[0] = packet[0];
            BitConverter.GetBytes(packet.Length).CopyTo(answer, 1);
            link.Send(peer, answer, isReliable: true);
        }
    }

    public void Write(Report report)
    {
        report.Write("Packet sizes (the mod needs the first of each kind):");
        for (var i = 0; i < s_sizes.Length; i++)
        {
            var (size, isReliable) = s_sizes[i];
            report.Write($"  {(isReliable ? "reliable  " : "unreliable")} {size,8} bytes: "
                + (_accepted[i] ? $"sent, {_arrived[i]} of {(isReliable ? 1 : Tries)} arrived" : "refused by Steam"));
        }

        report.Check(_arrived[IndexOf(LargestUnreliable)] > 0, $"{LargestUnreliable} bytes unreliable, the most that the mod sends");
        report.Check(_arrived[IndexOf(LargestReliable)] > 0, $"{LargestReliable} bytes reliable, the most that the mod sends");
    }

    private void SendAll()
    {
        for (var i = 0; i < s_sizes.Length; i++)
        {
            var packet = new byte[s_sizes[i].Size];
            packet[0] = (byte)i;
            for (var n = 0; n < (s_sizes[i].IsReliable ? 1 : Tries); n++)
            {
                _accepted[i] = _link.Send(_peer, packet, s_sizes[i].IsReliable);
            }
        }
    }

    private static int IndexOf(int size) => Array.FindIndex(s_sizes, entry => entry.Size == size);
}
