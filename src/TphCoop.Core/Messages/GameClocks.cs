namespace TphCoop.Core.Messages;

/// <summary>The game's own counters, in seconds. Many things remember when they began by one of these.</summary>
public readonly struct GameClocks
{
    public GameClocks(float time, float unscaled, double inGame, double paused, double held)
    {
        Time = time;
        Unscaled = unscaled;
        InGame = inGame;
        Paused = paused;
        Held = held;
    }

    /// <summary>Stands still in a pause and runs faster at a higher speed.</summary>
    public float Time { get; }

    /// <summary>Always runs while the hospital is open.</summary>
    public float Unscaled { get; }

    /// <summary>The time that passed for the people in the hospital.</summary>
    public double InGame { get; }

    /// <summary>How long the players paused.</summary>
    public double Paused { get; }

    /// <summary>How long the game itself paused.</summary>
    public double Held { get; }

    internal void Write(MessageWriter writer)
    {
        writer.Single(Time);
        writer.Single(Unscaled);
        writer.Double(InGame);
        writer.Double(Paused);
        writer.Double(Held);
    }

    internal static GameClocks Read(MessageReader reader) =>
        new(reader.Single(), reader.Single(), reader.Double(), reader.Double(), reader.Double());
}
