using System.Collections.Generic;

namespace TphCoop.Core.Diagnostics;

/// <summary>Decides whether a repeated error should be logged, so that one fault per frame cannot fill the disk.</summary>
public sealed class RepeatLimiter
{
    private readonly Dictionary<string, int> _counts = new();
    private readonly int _maxKeys;

    public RepeatLimiter(int maxKeys = 1000) => _maxKeys = maxKeys;

    /// <summary>
    /// Counts one occurrence. Returns its number when it should be logged (1, 100, 1000, 10000 and so on), or 0 when not.
    /// </summary>
    public int Count(string key)
    {
        lock (_counts)
        {
            // Keys that contain changing text would otherwise grow without end.
            if (!_counts.TryGetValue(key, out var count) && _counts.Count >= _maxKeys)
            {
                return 0;
            }

            if (count < int.MaxValue)
            {
                _counts[key] = ++count;
            }

            return count == 1 || (count >= 100 && IsPowerOfTen(count)) ? count : 0;
        }
    }

    private static bool IsPowerOfTen(int value)
    {
        while (value % 10 == 0)
        {
            value /= 10;
        }

        return value == 1;
    }
}
