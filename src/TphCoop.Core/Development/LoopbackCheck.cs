using System;
using System.Diagnostics;
using System.Net;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;

namespace TphCoop.Core.Development;

/// <summary>Proves that the network library works in the current runtime by talking to itself.</summary>
public static class LoopbackCheck
{
    private const string Key = "tphcoop-loopback";

    /// <summary>Sends a message to a local server and waits for the reply. Blocks for up to the timeout.</summary>
    public static bool Run(TimeSpan timeout)
    {
        const int question = 20180830;
        var answered = false;

        var serverEvents = new EventBasedNetListener();
        var clientEvents = new EventBasedNetListener();
        var server = new NetManager(serverEvents);
        var client = new NetManager(clientEvents);

        serverEvents.ConnectionRequestEvent += request => request.AcceptIfKey(Key);
        serverEvents.NetworkReceiveEvent += (peer, reader, _, method) =>
        {
            var writer = new NetDataWriter();
            writer.Put(reader.GetInt() + 1);
            peer.Send(writer, method);
        };
        clientEvents.PeerConnectedEvent += peer =>
        {
            var writer = new NetDataWriter();
            writer.Put(question);
            peer.Send(writer, DeliveryMethod.ReliableOrdered);
        };
        clientEvents.NetworkReceiveEvent += (_, reader, _, _) => answered = reader.GetInt() == question + 1;

        try
        {
            if (!server.Start(IPAddress.Loopback, IPAddress.IPv6Loopback, 0) || !client.Start())
            {
                return false;
            }

            client.Connect(new IPEndPoint(IPAddress.Loopback, server.LocalPort), Key);

            var elapsed = Stopwatch.StartNew();
            while (!answered && elapsed.Elapsed < timeout)
            {
                server.PollEvents();
                client.PollEvents();
                Thread.Sleep(5);
            }

            return answered;
        }
        finally
        {
            client.Stop();
            server.Stop();
        }
    }
}
