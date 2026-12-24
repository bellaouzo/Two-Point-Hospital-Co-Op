using System;
using System.Linq;
using TphCoop.Core.Messages;

namespace TphCoop.Core.Session;

/// <summary>The client's side of coming into the host's hospital.</summary>
public sealed class SnapshotReceiver
{
    private readonly CoopSession _session;
    private SnapshotBegin _begin;
    private byte[] _data = Array.Empty<byte>();
    private int _received;
    private Snapshot? _snapshot;

    public SnapshotReceiver(CoopSession session)
    {
        _session = session;
        session.Link.On(MessageTypes.HospitalStatus, OnStatus);
        session.Link.On(MessageTypes.SnapshotBegin, OnBegin);
        session.Link.On(MessageTypes.SnapshotChunk, OnChunk);
        session.Ended += _ => Stop();
    }

    /// <summary>What the host said last. Null when a snapshot came after that.</summary>
    public HospitalState? Host { get; private set; } = HospitalState.Closed;

    /// <summary>From 0 to 1.</summary>
    public float Progress => _data.Length == 0 ? 0 : (float)_received / _data.Length;

    /// <summary>Returns a snapshot once, when all of it has arrived.</summary>
    public Snapshot? Take()
    {
        var snapshot = _snapshot;
        _snapshot = null;
        return snapshot;
    }

    /// <summary>Tells the host that the hospital is open here too.</summary>
    public void Ready() => _session.Link.Send(MessageTypes.Ready, new Ready(_begin.Number));

    private void OnStatus(HospitalStatus status)
    {
        Stop();
        Host = status.State;
    }

    private void OnBegin(SnapshotBegin begin)
    {
        Stop();
        Host = null;
        _begin = begin;
        _data = new byte[begin.CareerSize + begin.LevelSize];
    }

    private void OnChunk(SnapshotChunk chunk)
    {
        var size = chunk.Data.Count;
        if (size == 0 || size > _data.Length - _received)
        {
            _session.Link.Refuse("A piece of a snapshot does not fit.");
            return;
        }

        Buffer.BlockCopy(chunk.Data.Array!, chunk.Data.Offset, _data, _received, size);
        _received += size;
        if (_received == _data.Length)
        {
            if (!Snapshot.Hash(_data).SequenceEqual(_begin.Hash))
            {
                _session.Link.Refuse("A snapshot arrived damaged.");
                return;
            }

            _snapshot = Snapshot.Split(_begin.LevelId, _data, _begin.CareerSize);
        }

        _session.Link.Send(MessageTypes.SnapshotProgress, new SnapshotProgress(_begin.Number, (uint)_received));
    }

    private void Stop()
    {
        Host = HospitalState.Closed;
        _snapshot = null;
        _data = Array.Empty<byte>();
        _received = 0;
    }
}
