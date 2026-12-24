namespace TphCoop.Core.Messages;

public enum HospitalState : byte
{
    /// <summary>The host has no hospital open. A client that is inside leaves it, and a snapshot on its way is cancelled.</summary>
    Closed = 1,

    /// <summary>A hospital is open, but the host is in the middle of something. The snapshot comes afterwards.</summary>
    Busy = 2,

    /// <summary>A hospital is open, but it contains something that is not in the base game, so it cannot be shared.</summary>
    NotBaseGame = 3,
}

/// <summary>
/// Why there is no snapshot yet. It uses the same channel as the snapshot, so the two always arrive in the right order.
/// </summary>
public readonly struct HospitalStatus : IMessage
{
    public HospitalStatus(HospitalState state) => State = state;

    public HospitalState State { get; }

    public void Write(MessageWriter writer) => writer.Byte((byte)State);

    internal static HospitalStatus Read(MessageReader reader)
    {
        var state = (HospitalState)reader.Byte();
        return state is HospitalState.Closed or HospitalState.Busy or HospitalState.NotBaseGame
            ? new HospitalStatus(state)
            : throw new BadMessageException($"There is no hospital state {(byte)state}.");
    }
}
