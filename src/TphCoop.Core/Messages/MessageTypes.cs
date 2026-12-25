using System.Collections.Generic;
using TphCoop.Core.Transport;

namespace TphCoop.Core.Messages;

/// <summary>Every message there is. docs/PROTOCOL.md describes them, and a test compares the two.</summary>
public static class MessageTypes
{
    /// <summary>Goes up with every change to a message.</summary>
    public const int ProtocolVersion = 6;

    public static readonly MessageType<Hello> Hello = new(1, Sender.Client, Channel.Main, Messages.Hello.Read);
    public static readonly MessageType<Accept> Accept = new(2, Sender.Host, Channel.Main, Messages.Accept.Read);
    public static readonly MessageType<Reject> Reject = new(3, Sender.Host, Channel.Main, Messages.Reject.Read);
    public static readonly MessageType<Ready> Ready = new(4, Sender.Client, Channel.Main, Messages.Ready.Read);
    public static readonly MessageType<Goodbye> Goodbye = new(5, Sender.Both, Channel.Main, Messages.Goodbye.Read);
    public static readonly MessageType<Ping> Ping = new(6, Sender.Both, Channel.Movement, Messages.Ping.Read);
    public static readonly MessageType<Pong> Pong = new(7, Sender.Both, Channel.Movement, Messages.Pong.Read);

    public static readonly MessageType<SnapshotBegin> SnapshotBegin = new(20, Sender.Host, Channel.Bulk, Messages.SnapshotBegin.Read);
    public static readonly MessageType<SnapshotChunk> SnapshotChunk = new(21, Sender.Host, Channel.Bulk, Messages.SnapshotChunk.Read);
    public static readonly MessageType<HospitalStatus> HospitalStatus = new(22, Sender.Host, Channel.Bulk, Messages.HospitalStatus.Read);
    public static readonly MessageType<SnapshotProgress> SnapshotProgress = new(23, Sender.Client, Channel.Main, Messages.SnapshotProgress.Read);

    public static readonly MessageType<ChangeSpeed> ChangeSpeed = new(40, Sender.Client, Channel.Main, Messages.ChangeSpeed.Read);
    public static readonly MessageType<Clock> Clock = new(70, Sender.Host, Channel.Main, Messages.Clock.Read);

    public static readonly MessageType<PersonArrived> PersonArrived = new(130, Sender.Host, Channel.Main, Messages.PersonArrived.Read);
    public static readonly MessageType<PersonLeft> PersonLeft = new(131, Sender.Host, Channel.Main, Messages.PersonLeft.Read);
    public static readonly MessageType<PersonActed> PersonActed = new(132, Sender.Host, Channel.Main, Messages.PersonActed.Read);
    public static readonly MessageType<PeopleMoved> PeopleMoved = new(133, Sender.Host, Channel.Movement, Messages.PeopleMoved.Read);
    public static readonly MessageType<VehicleActed> VehicleActed = new(134, Sender.Host, Channel.Main, Messages.VehicleActed.Read);

    public static readonly IReadOnlyList<MessageType> All = new MessageType[]
    {
        Hello, Accept, Reject, Ready, Goodbye, Ping, Pong, SnapshotBegin, SnapshotChunk, HospitalStatus, SnapshotProgress,
        ChangeSpeed, Clock, PersonArrived, PersonLeft, PersonActed, PeopleMoved,
        VehicleActed,
    };
}
