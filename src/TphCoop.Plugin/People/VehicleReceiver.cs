using System.Collections.Generic;
using TH20;
using TphCoop.Core.Messages;

namespace TphCoop.Plugin.People;

/// <summary>The guest's vehicles come and go like the host's. The people get out by themselves, see <see cref="Newcomers"/>.</summary>
internal sealed class VehicleReceiver
{
    private readonly Stage _stage;
    private readonly Dictionary<uint, (ArrivalMethodVehicle Vehicle, ActorFollower Follower)> _vehicles = new();
    private readonly HashSet<uint> _known = new();

    public VehicleReceiver(MessageLink link, Stage stage)
    {
        _stage = stage;
        link.On(MessageTypes.VehicleActed, message => stage.Wait(message.Time, level => Act(level, message)));
    }

    /// <param name="level">The hospital that the guest has just come into, or null.</param>
    public void Restart(Level? level)
    {
        _vehicles.Clear();
        _known.Clear();
        if (level == null)
        {
            return;
        }

        // The host counts in the same order, and nothing has changed since the snapshot.
        foreach (var arrival in level.CharacterManager.ArrivalsManager.Arrivals)
        {
            if (arrival is ArrivalMethodVehicle vehicle && Vehicles.Instance(vehicle) != null)
            {
                _vehicles[(uint)_vehicles.Count] = (vehicle, new ActorFollower(0));
            }
        }
    }

    public void Update(float passed)
    {
        foreach (var (vehicle, follower) in _vehicles.Values)
        {
            if (Vehicles.Animator(vehicle) is { } animator)
            {
                follower.Check(animator, _stage.Now, passed);
            }
        }
    }

    private void Act(Level level, in VehicleActed acted)
    {
        var arrivals = level.CharacterManager.ArrivalsManager.Arrivals;
        if (acted.IsGone)
        {
            if (_vehicles.TryGetValue(acted.Number, out var gone))
            {
                _vehicles.Remove(acted.Number);
                arrivals.Remove(gone.Vehicle);
                if (Vehicles.Instance(gone.Vehicle) != null)
                {
                    gone.Vehicle.TriggerDestroy();
                }

                gone.Vehicle.Destroy();
            }

            return;
        }

        var isFirst = !_vehicles.TryGetValue(acted.Number, out var known) || !_known.Contains(acted.Number);
        _known.Add(acted.Number);
        if (known.Vehicle == null)
        {
            if (GameContent.Find<ArrivalMethodVehicleDefinition>(level, acted.Definition) is not { } definition
                || Vehicles.Create(definition, acted) is not { } vehicle)
            {
                return;
            }

            arrivals.Add(vehicle);
            _vehicles[acted.Number] = known = (vehicle, new ActorFollower(0));
        }

        if (acted.Actor is { } actor && Vehicles.Animator(known.Vehicle) is { } animator)
        {
            known.Follower.Apply(animator, actor, acted.Time, isFirst);
        }
    }
}
