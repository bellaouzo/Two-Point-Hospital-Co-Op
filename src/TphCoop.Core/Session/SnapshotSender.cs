using System;
using TphCoop.Core.Messages;

namespace TphCoop.Core.Session;

public enum VisitState
{
    /// <summary>The client is not in the hospital, and nothing is on its way.</summary>
    Outside,

    /// <summary>The snapshot is on its way.</summary>
    Sending,

    /// <summary>The client has the whole snapshot and opens it.</summary>
    Opening,

    /// <summary>Both see the same hospital.</summary>
    Inside,
}

/// <summary>The host's side of bringing the client into the hospital.</summary>
public sealed class SnapshotSender
{
    /// <summary>
    /// How much may be on its way at once. Enough for a fast connection, and little enough that nothing piles up on a slow
    /// one.
    /// </summary>
    private const int Window = 256 * 1024;

    private const double SendTimeout = 30;
    private const double OpenTimeout = 120;

    private readonly CoopSession _session;
    private byte[] _data = Array.Empty<byte>();
    private HospitalState? _told;
    private uint _number;
    private int _sent;
    private int _received;
    private double _deadline;
    private double _now;

    public SnapshotSender(CoopSession session)
    {
        _session = session;
        session.Link.On(MessageTypes.SnapshotProgress, OnProgress);
        session.Link.On(MessageTypes.Ready, OnReady);
        session.Joined += Reset;
        session.Ended += _ => Reset();
    }

    public VisitState State { get; private set; }

    /// <summary>From 0 to 1, as the client confirms it.</summary>
    public float Progress => _data.Length == 0 ? 0 : (float)_received / _data.Length;

    /// <summary>Tells the client why there is no snapshot now. This cancels one that is on its way, and ends a visit.</summary>
    public void Tell(HospitalState state)
    {
        if (_session.State == SessionState.Joined && _told != state)
        {
            _told = state;
            Stop();
            _session.Link.Send(MessageTypes.HospitalStatus, new HospitalStatus(state));
        }
    }

    public void Send(Snapshot snapshot)
    {
        if (_session.State != SessionState.Joined)
        {
            throw new InvalidOperationException("Nobody is here to receive a snapshot.");
        }

        _told = null;
        _number++;
        _data = snapshot.Join();
        _sent = _received = 0;
        _deadline = _now + SendTimeout;
        State = VisitState.Sending;
        _session.Link.Send(
            MessageTypes.SnapshotBegin,
            new SnapshotBegin(_number, snapshot.LevelId, snapshot.Career.Length, snapshot.Level.Length, Snapshot.Hash(_data)));
    }

    /// <summary>Call it once per frame, before the session's own update.</summary>
    public void Update(double now)
    {
        _now = now;
        if (State is not (VisitState.Sending or VisitState.Opening))
        {
            return;
        }

        if (now >= _deadline)
        {
            _session.StopJoining();
            return;
        }

        while (_sent < _data.Length && _sent - _received < Window)
        {
            var size = Math.Min(SnapshotChunk.MaxSize, _data.Length - _sent);
            _session.Link.Send(MessageTypes.SnapshotChunk, new SnapshotChunk(new ArraySegment<byte>(_data, _sent, size)));
            _sent += size;
        }
    }

    private void OnProgress(SnapshotProgress progress)
    {
        // An answer to an older snapshot can still be on its way.
        if (State != VisitState.Sending || progress.Number != _number)
        {
            return;
        }

        if (progress.Received <= _received || progress.Received > _sent)
        {
            _session.Link.Refuse("A snapshot progress makes no sense.");
            return;
        }

        _received = (int)progress.Received;
        var finished = _received == _data.Length;
        State = finished ? VisitState.Opening : VisitState.Sending;
        _deadline = _now + (finished ? OpenTimeout : SendTimeout);
    }

    private void OnReady(Ready ready)
    {
        if (ready.Number != _number || State is VisitState.Outside or VisitState.Inside)
        {
            return;
        }

        if (State != VisitState.Opening)
        {
            _session.Link.Refuse("Ready came before the whole snapshot.");
            return;
        }

        Stop();
        State = VisitState.Inside;
    }

    private void Reset()
    {
        // A client that has just joined knows of no hospital.
        _told = HospitalState.Closed;
        Stop();
    }

    private void Stop()
    {
        State = VisitState.Outside;
        _data = Array.Empty<byte>();
    }
}
