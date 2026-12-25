using System.Collections.Generic;
using TphCoop.Core.Messages;

namespace TphCoop.Core.Sync;

/// <summary>The last places of one person, and where they were at any moment in between.</summary>
public sealed class Walk
{
    /// <summary>Nobody walks this far between two messages, so it was a jump.</summary>
    private const float MaxStep = 1.5f;
    private const int MaxPlaces = 32;

    private readonly List<(float Time, Place Place)> _places = new();

    /// <param name="time">When they were there.</param>
    /// <param name="previous">Until when they certainly stood at their last place, if that is later than when they got there.</param>
    /// <param name="place">Where they are.</param>
    public void Add(float time, float previous, in Place place)
    {
        if (_places.Count > 0)
        {
            var last = _places[_places.Count - 1];
            if (time <= last.Time)
            {
                return;
            }

            if (previous > last.Time && previous < time)
            {
                _places.Add((previous, new Place(last.Place.X, last.Place.Y, last.Place.Z, last.Place.Heading, 0)));
            }
        }

        _places.Add((time, place));
        if (_places.Count > MaxPlaces)
        {
            _places.RemoveRange(0, _places.Count - MaxPlaces);
        }
    }

    /// <summary>Null when nothing is known about this person.</summary>
    public Place? At(float time)
    {
        while (_places.Count > 1 && _places[1].Time <= time)
        {
            _places.RemoveAt(0);
        }

        if (_places.Count == 0)
        {
            return null;
        }

        var from = _places[0];
        if (_places.Count == 1 || time <= from.Time)
        {
            return from.Place;
        }

        var to = _places[1];
        if (from.Place.DistanceTo(to.Place) > MaxStep)
        {
            return from.Place;
        }

        var part = (time - from.Time) / (to.Time - from.Time);
        return new Place(
            Between(from.Place.X, to.Place.X, part),
            Between(from.Place.Y, to.Place.Y, part),
            Between(from.Place.Z, to.Place.Z, part),
            Turn(from.Place.Heading, to.Place.Heading, part),
            Between(from.Place.Speed, to.Place.Speed, part));
    }

    private static float Between(float from, float to, float part) => from + ((to - from) * part);

    /// <summary>The short way round.</summary>
    private static float Turn(float from, float to, float part)
    {
        var way = (to - from) % 360;
        way = way > 180 ? way - 360 : way < -180 ? way + 360 : way;
        return (from + (way * part) + 360) % 360;
    }
}
