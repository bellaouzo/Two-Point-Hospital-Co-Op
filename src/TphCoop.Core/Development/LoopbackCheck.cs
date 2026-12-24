using System;
using System.Diagnostics;
using System.Threading;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Development;

/// <summary>Proves that the network library works in the current runtime by talking to itself.</summary>
public static class LoopbackCheck
{
    /// <summary>Sends a message to a local host and waits for the reply. Blocks for up to the timeout.</summary>
    public static bool Run(TimeSpan timeout)
    {
        var question = new byte[] { 30, 8, 20, 18 };
        var answered = false;

        using var host = DirectIpTransport.Host(0, thisPcOnly: true);
        using var client = DirectIpTransport.Join("127.0.0.1", host.Port);
        host.Received += (channel, data) => host.Send(channel, data);
        client.Connected += () => client.Send(Channel.Main, new ArraySegment<byte>(question));
        client.Received += (_, data) => answered = data.Count == question.Length && data.Array![data.Offset] == question[0];

        var elapsed = Stopwatch.StartNew();
        while (!answered && elapsed.Elapsed < timeout)
        {
            host.Poll();
            client.Poll();
            Thread.Sleep(5);
        }

        return answered;
    }
}
