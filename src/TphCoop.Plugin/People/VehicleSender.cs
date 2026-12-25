using System;
using System.Collections.Generic;
using HarmonyLib;
using TH20;
using TphCoop.Core.Messages;
using UnityEngine;

namespace TphCoop.Plugin.People;

/// <summary>The host tells the guest about the vehicles that bring people.</summary>
internal sealed class VehicleSender
{
    private readonly MessageLink _link;
    private readonly List<SeenVehicle> _seen = new();
    private uint _next;

    public VehicleSender(MessageLink link) => _link = link;

    public void Restart()
    {
        _seen.Clear();
        _next = 0;
    }

    public void Update(Level level, float now)
    {
        var arrivals = level.CharacterManager.ArrivalsManager.Arrivals;
        for (var i = 0; i < arrivals.Count; i++)
        {
            if (arrivals[i] is ArrivalMethodVehicle vehicle && Vehicles.Instance(vehicle) != null)
            {
                Look(level, vehicle, now);
            }
        }

        for (var i = _seen.Count - 1; i >= 0; i--)
        {
            if (Vehicles.Instance(_seen[i].Vehicle) == null)
            {
                _link.Send(MessageTypes.VehicleActed, new VehicleActed(now, _seen[i].Number, isGone: true, 0, 0, 0, null));
                _seen.RemoveAt(i);
            }
        }
    }

    private void Look(Level level, ArrivalMethodVehicle vehicle, float now)
    {
        var seen = Find(vehicle);
        if (Vehicles.Animator(vehicle) is { } animator && seen.Actor.Look(0, animator) is { } change)
        {
            _link.Send(MessageTypes.VehicleActed, new VehicleActed(
                now, seen.Number, isGone: false, GameContent.IdOf(level, vehicle.Definition), Vehicles.Stop(vehicle), Vehicles.ModelOf(vehicle), change));
        }
    }

    private SeenVehicle Find(ArrivalMethodVehicle vehicle)
    {
        foreach (var known in _seen)
        {
            if (known.Vehicle == vehicle)
            {
                return known;
            }
        }

        var seen = new SeenVehicle(vehicle, _next++);
        _seen.Add(seen);
        return seen;
    }

    private sealed class SeenVehicle
    {
        public SeenVehicle(ArrivalMethodVehicle vehicle, uint number)
        {
            Vehicle = vehicle;
            Number = number;
        }

        public ArrivalMethodVehicle Vehicle { get; }

        public uint Number { get; }

        public SeenActor Actor { get; } = new();
    }
}
