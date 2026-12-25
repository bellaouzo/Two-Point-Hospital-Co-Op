using System;
using System.Collections.Generic;
using System.Linq;

namespace TphCoop.Core.Sync;

/// <summary>
/// Gives out entity IDs on a client. What the host sent gets the host's ID. Everything else that the client makes, such as a
/// blueprint, an item on the cursor or scenery, gets one from a high range that the host never reaches.
/// </summary>
public sealed class EntityIdSource
{
    /// <summary>A hospital needs some thousand IDs in an hour, so the host stays far below this.</summary>
    public const int FirstLocal = 1_000_000_000;

    private readonly Queue<int> _fromHost = new();
    private int _nextLocal = FirstLocal;

    /// <summary>Local IDs mean nothing to the other player and are never sent.</summary>
    public static bool IsLocal(int id) => id >= FirstLocal;

    /// <summary>
    /// Makes something that the host has made. One result can make several entities, and their IDs come in the same order.
    /// </summary>
    /// <exception cref="InvalidOperationException">The number of entities is not the number of IDs.</exception>
    public void Create(IEnumerable<int> hostIds, Action create)
    {
        if (_fromHost.Count > 0)
        {
            throw new InvalidOperationException("The host's entities cannot be made inside each other.");
        }

        var ids = hostIds.ToList();
        if (ids.Any(id => IsLocal(id) || id <= 0))
        {
            throw new ArgumentException("One of these IDs cannot come from a host.", nameof(hostIds));
        }

        foreach (var id in ids)
        {
            _fromHost.Enqueue(id);
        }

        var before = _nextLocal;
        int left;
        try
        {
            create();
        }
        finally
        {
            left = _fromHost.Count;
            _fromHost.Clear();
        }

        if (left > 0 || _nextLocal != before)
        {
            throw new InvalidOperationException($"The host made other entities: {left} IDs are left over, and {_nextLocal - before} are missing.");
        }
    }

    public int Next() => _fromHost.Count > 0 ? _fromHost.Dequeue() : _nextLocal++;
}
