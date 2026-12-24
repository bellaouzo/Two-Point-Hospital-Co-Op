using BepInEx.Logging;
using TphCoop.Core.Messages;
using TphCoop.Core.Transport;
using TphCoop.Plugin.Diagnostics;
using UnityEngine;

namespace TphCoop.Plugin.Session;

/// <summary>Writes down what a connection carries, if the player asked for a detailed log.</summary>
internal static class Traffic
{
    private static readonly ManualLogSource s_log = PluginLog.For("Traffic");

    /// <summary>Without a detailed log this is the same transport again, so it costs nothing.</summary>
    public static ITransport Follow(ITransport transport) =>
        PluginLog.IsVerbose ? new TrafficReport(transport, () => Time.realtimeSinceStartupAsDouble, text => s_log.LogDebug(text)) : transport;
}
